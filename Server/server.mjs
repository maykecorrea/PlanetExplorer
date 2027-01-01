import http from 'node:http';
import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import crypto from 'node:crypto';
import { AETHER_STATUS_EFFECTS, ARCANA_CLASSES, LEGENDARY_ARCHETYPES } from './aether_codex.mjs';
import {
  CHARACTER_VOICE_PROFILES,
  isElevenLabsConfigured,
  listElevenLabsVoices,
  synthesizeCharacterSpeech,
} from './elevenlabs_voice.mjs';
import {
  OFFICIAL_CHECKPOINT_DISCS,
  createCompleteGameDatabase,
  generateOfficialActivationKey,
  loadEncryptedVaultFromDisk,
  verifyActivationKeySignature,
} from './game_database.mjs';
import { CORS_HEADERS, createAccountHttpHandler, createAccountStore, createRateLimiter, openAccountDatabase } from './account_store.mjs';
import { createSocialHttpHandler, createSocialStore } from './social_chat_clans.mjs';
import { createFactionConflictHttpHandler, createFactionConflictStore } from './faction_conflict.mjs';
import { createPortalStore, createPortalStoreHttpHandler } from './portal_store.mjs';
import { evaluateGemWorkbenchAccess, getDefaultGemRules, isPremiumActive } from './gem_sockets.mjs';
import { evaluateBaseAction, getPublicBaseCatalogSummary, simulateBaseAction } from './terra_nova_base.mjs';
import { createGroundDropsHttpHandler, createGroundDropsStore } from './world_ground_drops.mjs';
import { createStoryProgressionHttpHandler, createStoryProgressionStore } from './story_progression.mjs';
import { createPlanetConquestHttpHandler, createPlanetConquestStore } from './planet_conquest.mjs';
import { createSpaceMissionsHttpHandler, createSpaceMissionsStore } from './space_missions.mjs';
import { createGlobalMarketHttpHandler, createGlobalMarketStore } from './global_market.mjs';
import { attachPvPWebSocketServer } from './pvp_websocket.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DEFAULT_PORT = Number(process.env.PORT || 4180);
const DB_PATH = path.join(__dirname, 'data', 'db.json');
const ENCRYPTED_VAULT_PATH = path.join(__dirname, 'data', 'encrypted_game_db.vault');
const ACCOUNTS_DB_PATH = process.env.PD_ACCOUNTS_DB_PATH || path.join(__dirname, 'data', 'accounts.sqlite');

export function createPvPServerState(initialData = null, initialEncryptedVault = null) {
  return {
    profiles: initialData?.profiles || {}, // playerId -> { playerId, displayName, elo, wins, losses }
    cloudSaves: initialData?.cloudSaves || {}, // playerId -> snapshot
    queue: [], // [{ playerId, displayName, squadJson, elo }]
    matches: {}, // matchId -> { matchId, seed, status, player1, player2, actions: [], winnerId }
    gameDb: createCompleteGameDatabase(initialEncryptedVault),
  };
}

export function computeEloUpdate(ratingA, ratingB, scoreA, kFactor = 32) {
  const expectedA = 1 / (1 + Math.pow(10, (ratingB - ratingA) / 400));
  const deltaA = Math.round(kFactor * (scoreA - expectedA));
  return {
    newRatingA: Math.max(100, ratingA + deltaA),
    newRatingB: Math.max(100, ratingB - deltaA),
    deltaA,
  };
}

function ensureProfile(state, playerId, displayName) {
  if (!state.profiles[playerId]) {
    state.profiles[playerId] = {
      playerId,
      displayName: displayName || playerId,
      elo: 1000,
      wins: 0,
      losses: 0,
    };
  } else if (displayName) {
    state.profiles[playerId].displayName = displayName;
  }
  return state.profiles[playerId];
}

const MAX_BODY_BYTES = 64 * 1024;
const VALID_PVP_ACTIONS = new Set(['move', 'skill', 'wait', 'finish']);
const SAFE_ROOM_CODE_RE = /^[A-Za-z0-9_\-]{3,40}$/;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);
const BASE_ROUTE_METHODS = Object.freeze({
  '/api/base/catalog': Object.freeze(['GET']),
  '/api/base/validate': Object.freeze(['POST']),
  '/api/base/simulate': Object.freeze(['POST']),
});

function getClientIp(req, trustProxy = false) {
  const remote = req.socket?.remoteAddress || 'unknown';
  if (LOOPBACK.has(remote)) {
    const real = String(req.headers['x-real-ip'] || '').trim();
    if (real && real.length <= 64) return real;
  }
  if (trustProxy) {
    const xff = String(req.headers['x-forwarded-for'] || '').split(',')[0].trim();
    if (xff) return xff;
  }
  return remote;
}

function isSafeObjectKey(key) {
  return typeof key === 'string' && key.trim().length > 0 && key !== '__proto__' && key !== 'constructor' && key !== 'prototype';
}

export async function applyPvPMatchAction(state, persistFn, matchId, body, authInfo = null) {
  if (!isSafeObjectKey(matchId)) {
    return { ok: false, status: 400, code: 'invalid_match_id', error: 'matchId inválido.' };
  }
  const match = Object.prototype.hasOwnProperty.call(state.matches, matchId) ? state.matches[matchId] : null;
  if (!match) {
    return { ok: false, status: 404, code: 'match_not_found', error: 'Partida não encontrada' };
  }
  if (match.status !== 'active') {
    return { ok: false, status: 400, code: 'match_not_active', error: 'Partida não está ativa' };
  }

  const safeBody = body && typeof body === 'object' && !Array.isArray(body) ? body : {};
  const { playerId, actionType, unitId, skillId, targetX, targetZ, declaredWinnerId } = safeBody;
  if (!isSafeObjectKey(playerId)) {
    return { ok: false, status: 400, code: 'missing_player_id', error: 'playerId obrigatório' };
  }
  if (authInfo?.account?.id && String(playerId) !== authInfo.account.id) {
    return { ok: false, status: 403, code: 'account_mismatch', error: 'playerId não corresponde à sessão autenticada.' };
  }
  const isParticipant = match.player1?.playerId === playerId || match.player2?.playerId === playerId;
  if (!isParticipant) {
    return { ok: false, status: 403, code: 'not_participant', error: 'Jogador não participa desta partida' };
  }
  if (!VALID_PVP_ACTIONS.has(actionType)) {
    return { ok: false, status: 400, code: 'invalid_action', error: 'actionType inválido.' };
  }
  if (actionType === 'finish' && declaredWinnerId) {
    const validWinner = declaredWinnerId === match.player1?.playerId || declaredWinnerId === match.player2?.playerId;
    if (!validWinner) {
      return { ok: false, status: 400, code: 'invalid_winner', error: 'declaredWinnerId deve ser um participante da partida.' };
    }
  }

  const seq = match.actions.length + 1;
  const actionRecord = {
    seq,
    playerId,
    actionType, // 'move' | 'skill' | 'wait' | 'finish'
    unitId: typeof unitId === 'string' ? unitId : '',
    skillId: typeof skillId === 'string' ? skillId : '',
    targetX: Number.isFinite(Number(targetX)) ? Number(targetX) : 0,
    targetZ: Number.isFinite(Number(targetZ)) ? Number(targetZ) : 0,
    timestamp: Date.now(),
  };
  match.actions.push(actionRecord);

  let eloDelta = null;
  if (actionType === 'finish' && declaredWinnerId) {
    match.status = 'finished';
    match.winnerId = declaredWinnerId;
    const p1 = ensureProfile(state, match.player1.playerId);
    const p2 = ensureProfile(state, match.player2.playerId);
    const p1Prev = p1.elo;
    const p2Prev = p2.elo;
    const p1Won = declaredWinnerId === p1.playerId ? 1 : 0;
    const eloRes = computeEloUpdate(p1.elo, p2.elo, p1Won);
    p1.elo = eloRes.newRatingA;
    p2.elo = eloRes.newRatingB;
    if (p1Won) { p1.wins++; p2.losses++; }
    else { p2.wins++; p1.losses++; }
    const player1Delta = p1.elo - p1Prev;
    const player2Delta = p2.elo - p2Prev;
    eloDelta = {
      player1Id: p1.playerId,
      player1Delta,
      player1Elo: p1.elo,
      player2Id: p2.playerId,
      player2Delta,
      player2Elo: p2.elo,
      winnerDelta: p1Won ? player1Delta : player2Delta,
      loserDelta: p1Won ? player2Delta : player1Delta,
    };
  }

  if (typeof persistFn === 'function') {
    await persistFn();
  }

  return {
    ok: true,
    status: 200,
    seq,
    event: actionRecord,
    match,
    matchStatus: match.status,
    winnerId: match.winnerId,
    eloDelta,
  };
}

export function createMatchApp(state, persistFn = async () => {}, options = {}) {
  const accountHandler = options.accountHandler || null;
  const portalStoreHandler = options.portalStoreHandler || null;
  const socialHandler = options.socialHandler || null;
  const factionConflictHandler = options.factionConflictHandler || null;
  const groundDropsHandler = options.groundDropsHandler || null;
  const storyProgressionHandler = options.storyProgressionHandler || null;
  const planetConquestHandler = options.planetConquestHandler || null;
  const spaceMissionsHandler = options.spaceMissionsHandler || null;
  const globalMarketHandler = options.globalMarketHandler || null;
  const baseLimiter = options.baseLimiter || options.limiter || createRateLimiter();
  const trustProxy = options.trustProxy === true || process.env.PD_TRUST_PROXY === '1';
  function sendJson(res, statusCode, payload, extraHeaders = {}) {
    res.writeHead(statusCode, {
      'Content-Type': 'application/json; charset=utf-8',
      ...CORS_HEADERS,
      ...extraHeaders,
    });
    res.end(JSON.stringify(payload));
  }

  async function readBody(req, maxBytes = MAX_BODY_BYTES) {
    const chunks = [];
    let total = 0;
    for await (const chunk of req) {
      total += chunk.length;
      if (total > maxBytes) {
        const err = new Error('Payload excede o limite de 64KB.');
        err.status = 413;
        err.code = 'payload_too_large';
        throw err;
      }
      chunks.push(chunk);
    }
    const raw = Buffer.concat(chunks).toString('utf8');
    if (!raw.trim()) return {};
    let parsed;
    try {
      parsed = JSON.parse(raw);
    } catch {
      const err = new Error('JSON inválido.');
      err.status = 400;
      err.code = 'invalid_json';
      throw err;
    }
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
      const err = new Error('Corpo JSON deve ser um objeto.');
      err.status = 400;
      err.code = 'invalid_body';
      throw err;
    }
    return parsed;
  }

  function authorizeLegacyRoute(req, res, targetAccountId = null, { devOnly = false } = {}) {
    if (process.env.PD_ENABLE_DEV_ROUTES === '1') {
      return { allowed: true, auth: null };
    }
    if (devOnly) {
      sendJson(res, 403, { ok: false, code: 'dev_route_disabled', error: 'Rota administrativa desabilitada neste ambiente.' });
      return { allowed: false, auth: null };
    }
    const authHdr = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
    const auth = authHdr && options.accountStore ? options.accountStore.authenticate(authHdr[1]) : null;
    if (!auth) {
      sendJson(res, 401, { ok: false, code: 'unauthorized', error: 'Autenticação Bearer obrigatória para esta rota legada.' });
      return { allowed: false, auth: null };
    }
    if (targetAccountId !== null && targetAccountId !== undefined && String(targetAccountId) !== auth.account.id) {
      sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
      return { allowed: false, auth: null };
    }
    return { allowed: true, auth };
  }

  const server = http.createServer(async (req, res) => {
    if (req.method === 'OPTIONS') {
      res.writeHead(204, {
        ...CORS_HEADERS,
      });
      res.end();
      return;
    }

    try {
      let url;
      try {
        url = new URL(req.url || '/', 'http://localhost');
      } catch {
        return sendJson(res, 400, { ok: false, code: 'invalid_url', error: 'URL inválida.' });
      }
      const pathname = url.pathname;

      if (portalStoreHandler && (pathname.startsWith('/api/store') || pathname.startsWith('/api/account'))) {
        const handled = await portalStoreHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (accountHandler && pathname.startsWith('/api/account')) {
        await accountHandler(req, res, pathname);
        return;
      }

      if (factionConflictHandler && (pathname.startsWith('/api/factions') || pathname.startsWith('/api/clans'))) {
        const handled = await factionConflictHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (socialHandler && (pathname.startsWith('/api/chat') || pathname.startsWith('/api/clans'))) {
        const handled = await socialHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (groundDropsHandler && pathname.startsWith('/api/world/zones')) {
        const handled = await groundDropsHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (storyProgressionHandler && (
        pathname === '/api/codex/story' ||
        pathname.startsWith('/api/story') ||
        pathname.startsWith('/api/quests') ||
        pathname.startsWith('/api/dailies') ||
        pathname.startsWith('/api/cosmic') ||
        pathname.startsWith('/api/phases/') ||
        pathname.startsWith('/api/world/habitats') ||
        pathname.startsWith('/api/world/shrines')
      )) {
        const handled = await storyProgressionHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (planetConquestHandler && (pathname === '/api/conquest' || pathname.startsWith('/api/conquest/'))) {
        const handled = await planetConquestHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (spaceMissionsHandler && pathname.startsWith('/api/space')) {
        const handled = await spaceMissionsHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (globalMarketHandler && (pathname === '/api/market' || pathname.startsWith('/api/market/'))) {
        const handled = await globalMarketHandler(req, res, pathname, url);
        if (handled) return;
      }

      if (req.method === 'GET' && pathname === '/api/health') {
        return sendJson(res, 200, {
          ok: true,
          service: 'PlanetDiscover-PvP-And-EncryptedVault',
          matches: Object.keys(state.matches).length,
          accountsCount: Object.keys(state.gameDb?.rawState?.accounts || {}).length,
          checkpointDiscsCount: OFFICIAL_CHECKPOINT_DISCS.length,
        });
      }

      if (req.method === 'GET' && pathname === '/api/client/version') {
        return sendJson(res, 200, {
          ok: true,
          latestVersion: '1.0.0',
          distribution: 'steam-and-desktop',
          platforms: {
            windows_x64: {
              supported: true,
              graphicsApi: 'DirectX 11 / DirectX 12',
              installerFile: 'PlanetDiscover_Setup_1.0.0_Win64.exe',
              portableZip: 'PlanetDiscover_1.0.0_Win64_Portable.zip',
            },
            linux_x64: {
              supported: true,
              graphicsApi: 'Vulkan / Steam Deck Proton',
              packageFile: 'PlanetDiscover_1.0.0_Linux64.tar.gz',
            },
          },
          releaseNotes: 'Planet Discover v1.0.0 Desktop Nativo AAA (URP HDR FP16, Sombras 4K, SSAO DepthNormals, Skybox 360°, Mapa Base renovado e Capítulo I Khar-Dûn).',
        });
      }

      // ===== BANCO DE DADOS CRIPTOGRAFADO: LOGIN, SENHA, KEY DE ATIVAÇÃO (AES-256-GCM + HMAC) & CHECKPOINT DISCS =====
      if (req.method === 'GET' && pathname === '/api/auth/sample-keys') {
        // Rota de desenvolvimento: devolvia publicamente as keys oficiais ainda não usadas (+ uma key gerada).
        // Nenhum cliente usa. Só responde com PD_ENABLE_DEV_ROUTES=1 (nunca na VPS pública).
        if (process.env.PD_ENABLE_DEV_ROUTES !== '1') {
          return sendJson(res, 404, { ok: false, error: 'not_found' });
        }
        return sendJson(res, 200, {
          ok: true,
          availableKeys: state.gameDb.getAvailableOfficialKeys(),
          sampleGeneratedKey: generateOfficialActivationKey('SOVR', 1001),
        });
      }

      if (req.method === 'POST' && pathname === '/api/auth/verify-key') {
        const body = await readBody(req);
        const valid = verifyActivationKeySignature(body.activationKey);
        return sendJson(res, valid ? 200 : 400, { ok: valid, valid });
      }

      if (req.method === 'POST' && pathname === '/api/auth/register') {
        const body = await readBody(req);
        const result = state.gameDb.registerAccount(body);
        if (result.ok) await persistFn();
        return sendJson(res, result.ok ? 200 : 400, result);
      }

      if (req.method === 'POST' && pathname === '/api/auth/login') {
        const body = await readBody(req);
        const result = state.gameDb.loginAccount(body);
        if (result.ok) await persistFn();
        return sendJson(res, result.ok ? 200 : 401, result);
      }

      if (req.method === 'GET' && pathname === '/api/checkpoint/discs') {
        return sendJson(res, 200, { ok: true, discs: OFFICIAL_CHECKPOINT_DISCS });
      }

      if (req.method === 'POST' && pathname === '/api/checkpoint/save') {
        const body = await readBody(req);
        if (!authorizeLegacyRoute(req, res, body?.accountId ?? '').allowed) return;
        const result = state.gameDb.saveAtCheckpointDisc(body);
        if (result.ok) await persistFn();
        return sendJson(res, result.ok ? 200 : 403, result);
      }

      if (req.method === 'POST' && pathname === '/api/checkpoint/respawn') {
        const body = await readBody(req);
        if (!authorizeLegacyRoute(req, res, body?.accountId ?? '').allowed) return;
        const result = state.gameDb.respawnAtLastCheckpoint(body);
        return sendJson(res, result.ok ? 200 : (result.code === 'campaign_mismatch' ? 409 : 403), result);
      }

      if (req.method === 'GET' && pathname.startsWith('/api/db/account/')) {
        const accountId = decodeURIComponent(pathname.slice('/api/db/account/'.length));
        if (!authorizeLegacyRoute(req, res, accountId).allowed) return;
        const result = state.gameDb.getFullAccountDatabaseRecord(accountId);
        return sendJson(res, result.ok ? 200 : 404, result);
      }

      if (req.method === 'GET' && pathname === '/api/security/audit') {
        if (!authorizeLegacyRoute(req, res, null, { devOnly: true }).allowed) return;
        return sendJson(res, 200, {
          ok: true,
          encryption: 'AES-256-GCM + HMAC-SHA256 + scrypt',
          checkpointRule: 'STRICT_CHECKPOINT_DISC_ONLY',
          totalAuditEvents: state.gameDb.rawState.securityAuditLog.length,
          recentEvents: state.gameDb.rawState.securityAuditLog.slice(-25),
        });
      }

      // ===== CODEX: CRÔNICAS DO ÉTER PARTIDO (22 Classes Arcanas, 9 Lendários, 25 Status 3D) =====
      if (req.method === 'GET' && pathname === '/api/codex/summary') {
        return sendJson(res, 200, {
          ok: true,
          title: 'Crônicas do Éter Partido',
          counts: {
            buffs: AETHER_STATUS_EFFECTS.buffs.length,
            debuffs: AETHER_STATUS_EFFECTS.debuffs.length,
            arcanaClasses: ARCANA_CLASSES.length,
            legendaries: LEGENDARY_ARCHETYPES.length,
          },
          statusEffects: AETHER_STATUS_EFFECTS,
          classes: ARCANA_CLASSES,
          legendaries: LEGENDARY_ARCHETYPES,
        });
      }

      // Engaste de Gemas: regras públicas + validação/simulação pura de um manifesto (sem tocar no banco).
      if (pathname === '/api/gems/rules' || pathname === '/api/gems/validate' || pathname === '/api/gems/simulate' || pathname === '/api/items/check') {
        const gemRules = options.gemRules === undefined ? getDefaultGemRules() : options.gemRules;
        if (!gemRules) return sendJson(res, 503, { ok: false, code: 'gems_unavailable', error: 'Catálogo de gemas indisponível.' });
        if (req.method === 'GET' && pathname === '/api/gems/rules') {
          return sendJson(res, 200, { ok: true, ...gemRules.publicSummary() });
        }
        if (req.method === 'POST' && pathname === '/api/gems/validate') {
          const body = await readBody(req);
          const report = gemRules.validateManifest(body?.gems ?? body);
          return sendJson(res, report.ok ? 200 : 422, { ok: report.ok, ...report });
        }
        if (req.method === 'POST' && pathname === '/api/items/check') {
          // { action: 'sell'|'discard'|'list'|'trade', itemId } → 422 item_protected para históricos/Pets
          const body = await readBody(req);
          const out = gemRules.validateItemAction({ action: body?.action, itemId: body?.itemId });
          return sendJson(res, out.ok ? 200 : (out.code === 'item_protected' ? 422 : 400), out);
        }
        if (req.method === 'POST' && pathname === '/api/gems/simulate') {
          // { state: { level, equipped, sockets, bag }, action: 'socket'|'unsocket'|'unequip', slot, index, gem }
          const body = await readBody(req);
          const st = body?.state;
          if (!st || typeof st !== 'object') return sendJson(res, 400, { ok: false, code: 'invalid_state' });
          const state = { level: Number(st.level) || 1, equipped: st.equipped || {}, sockets: Array.isArray(st.sockets) ? st.sockets : [], bag: st.bag || {} };
          // Regra Premium: venue 'menu' exige conta Premium (Bearer); 'dwarf_workshop' é livre. Sem venue = cliente antigo.
          if (body.venue !== undefined && body.venue !== null && body.action !== 'unequip') {
            let isPremium = false;
            const authHdr = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
            if (authHdr && options.accountStore) {
              const auth = options.accountStore.authenticate(authHdr[1]);
              isPremium = !!auth && isPremiumActive(auth.account);
            }
            const access = evaluateGemWorkbenchAccess({ isPremium, venue: body.venue });
            if (!access.ok) return sendJson(res, 403, access);
          }
          let out;
          if (body.action === 'socket') out = gemRules.socket(state, { slot: body.slot, index: Number(body.index), gem: String(body.gem || '').toLowerCase() });
          else if (body.action === 'unsocket') out = gemRules.unsocket(state, { slot: body.slot, index: Number(body.index) });
          else if (body.action === 'unequip') out = gemRules.returnAllFromSlot(state, body.slot);
          else return sendJson(res, 400, { ok: false, code: 'invalid_action' });
          const totals = gemRules.aggregate(out.state.sockets);
          return sendJson(res, out.ok ? 200 : 422, { ...out, totals });
        }
      }

      // Base Planetária Terra Nova: catálogo oficial + validação e simulação autoritativa (construir/mover/demolir).
      if (pathname === '/api/base' || pathname.startsWith('/api/base/')) {
        const authHdr = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
        const auth = authHdr && options.accountStore ? options.accountStore.authenticate(authHdr[1]) : null;
        const rlKey = auth ? `base:${auth.account.id}` : `base-ip:${getClientIp(req, trustProxy)}`;
        const rl = baseLimiter.hit(rlKey, 120, 10_000);
        if (!rl.allowed) {
          const retryAfterSec = Math.max(1, Number(rl.retryAfterSec) || 1);
          return sendJson(
            res,
            429,
            { ok: false, code: 'rate_limited', error: 'Muitas requisições de base. Aguarde.', retryAfterSec },
            { 'Retry-After': String(retryAfterSec) },
          );
        }

        const allowedMethods = Object.prototype.hasOwnProperty.call(BASE_ROUTE_METHODS, pathname)
          ? BASE_ROUTE_METHODS[pathname]
          : null;
        if (!allowedMethods) {
          return sendJson(res, 404, { ok: false, code: 'not_found', error: 'Rota de base não encontrada.' });
        }
        if (!allowedMethods.includes(req.method)) {
          return sendJson(
            res,
            405,
            { ok: false, code: 'method_not_allowed', error: `Método ${req.method} não permitido para esta rota.` },
            { Allow: allowedMethods.join(', ') },
          );
        }

        if (req.method === 'GET' && pathname === '/api/base/catalog') {
          return sendJson(res, 200, { ok: true, ...getPublicBaseCatalogSummary() });
        }
        if (req.method === 'POST' && pathname === '/api/base/validate') {
          const body = await readBody(req);
          const out = evaluateBaseAction(body || {});
          return sendJson(res, out.ok ? 200 : 422, out);
        }
        if (req.method === 'POST' && pathname === '/api/base/simulate') {
          const body = await readBody(req);
          const out = simulateBaseAction(body || {});
          return sendJson(res, out.ok ? 200 : 422, out);
        }
      }

      if (req.method === 'GET' && pathname === '/api/codex/status-effects') {
        return sendJson(res, 200, { ok: true, statusEffects: AETHER_STATUS_EFFECTS });
      }

      if (req.method === 'GET' && pathname === '/api/codex/classes') {
        return sendJson(res, 200, { ok: true, total: ARCANA_CLASSES.length, classes: ARCANA_CLASSES });
      }

      if (req.method === 'GET' && pathname.startsWith('/api/codex/classes/')) {
        const classId = pathname.slice('/api/codex/classes/'.length).trim();
        const found = ARCANA_CLASSES.find(c => c.id === classId);
        if (!found) return sendJson(res, 404, { ok: false, error: 'Arcana class not found' });
        return sendJson(res, 200, { ok: true, arcanaClass: found });
      }

      if (req.method === 'GET' && pathname === '/api/codex/legendaries') {
        return sendJson(res, 200, { ok: true, total: LEGENDARY_ARCHETYPES.length, legendaries: LEGENDARY_ARCHETYPES });
      }

      if (req.method === 'GET' && pathname === '/api/pvp/leaderboard') {
        const list = Object.values(state.profiles)
          .sort((a, b) => b.elo - a.elo)
          .slice(0, 20);
        return sendJson(res, 200, { ok: true, leaderboard: list });
      }

      // Entrar na fila de matchmaking ou criar/entrar em sala PvP
      if (req.method === 'POST' && pathname === '/api/pvp/matchmake') {
        const authCheck = options.accountStore ? authorizeLegacyRoute(req, res, null) : { allowed: true, auth: null };
        if (!authCheck.allowed) return;
        const body = await readBody(req);
        const { playerId, displayName, squadJson, roomCode } = body;
        if (!isSafeObjectKey(playerId)) return sendJson(res, 400, { ok: false, error: 'playerId obrigatório' });
        if (authCheck.auth && String(playerId) !== authCheck.auth.account.id) {
          return sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'playerId não corresponde à sessão autenticada.' });
        }

        const profile = ensureProfile(state, playerId, displayName);

        // Sala privada por código
        if (roomCode !== undefined && roomCode !== null && roomCode !== '') {
          if (typeof roomCode !== 'string' || !SAFE_ROOM_CODE_RE.test(roomCode) || !isSafeObjectKey(roomCode)) {
            return sendJson(res, 400, { ok: false, code: 'invalid_room_code', error: 'Código de sala inválido.' });
          }
          const existingMatch = Object.prototype.hasOwnProperty.call(state.matches, roomCode) ? state.matches[roomCode] : null;
          if (existingMatch && existingMatch.status === 'waiting' && existingMatch.player1.playerId !== playerId) {
            existingMatch.player2 = { playerId, displayName: profile.displayName, elo: profile.elo, squadJson: squadJson || '[]' };
            existingMatch.status = 'active';
            await persistFn();
            return sendJson(res, 200, { ok: true, status: 'matched', match: existingMatch });
          }
          if (existingMatch && existingMatch.status !== 'finished') {
            if (existingMatch.status === 'waiting' && existingMatch.player1.playerId === playerId) {
              return sendJson(res, 200, { ok: true, status: 'waiting', match: existingMatch });
            }
            return sendJson(res, 409, { ok: false, code: 'room_in_use', error: 'Sala privada já está em uso.' });
          }

          const newRoom = {
            matchId: roomCode,
            seed: Math.floor(Math.random() * 100000),
            status: 'waiting',
            player1: { playerId, displayName: profile.displayName, elo: profile.elo, squadJson: squadJson || '[]' },
            player2: null,
            actions: [],
            winnerId: null,
          };
          state.matches[roomCode] = newRoom;
          await persistFn();
          return sendJson(res, 200, { ok: true, status: 'waiting', match: newRoom });
        }

        // Matchmaking público por fila
        const alreadyWaitingIdx = state.queue.findIndex((q) => q.playerId === playerId);
        if (alreadyWaitingIdx >= 0) {
          return sendJson(res, 200, { ok: true, status: 'queued', queuePosition: alreadyWaitingIdx + 1 });
        }

        // Verifica se já tem uma partida ativa esperando
        const opponent = state.queue.shift();
        if (opponent) {
          const matchId = 'm_' + crypto.randomBytes(4).toString('hex');
          const match = {
            matchId,
            seed: Math.floor(Math.random() * 100000),
            status: 'active',
            player1: opponent,
            player2: { playerId, displayName: profile.displayName, elo: profile.elo, squadJson: squadJson || '[]' },
            actions: [],
            winnerId: null,
          };
          state.matches[matchId] = match;
          await persistFn();
          return sendJson(res, 200, { ok: true, status: 'matched', match });
        }

        state.queue.push({ playerId, displayName: profile.displayName, elo: profile.elo, squadJson: squadJson || '[]' });
        await persistFn();
        return sendJson(res, 200, { ok: true, status: 'queued', queuePosition: state.queue.length });
      }

      // Buscar estado da fila / partida do jogador (somente leitura, protegido por Bearer)
      if (req.method === 'GET' && pathname.startsWith('/api/pvp/player/')) {
        const playerId = decodeURIComponent(pathname.replace('/api/pvp/player/', ''));
        if (!isSafeObjectKey(playerId)) return sendJson(res, 400, { ok: false, error: 'playerId obrigatório' });
        if (!authorizeLegacyRoute(req, res, playerId).allowed) return;
        const activeMatch = Object.values(state.matches).find(
          (m) => m.status !== 'finished' && (m.player1?.playerId === playerId || m.player2?.playerId === playerId),
        );
        const profile = Object.prototype.hasOwnProperty.call(state.profiles, playerId)
          ? state.profiles[playerId]
          : null;
        return sendJson(res, 200, { ok: true, profile, activeMatch: activeMatch || null });
      }

      // Obter partida e novas ações desde sinceSeq
      if (req.method === 'GET' && pathname.startsWith('/api/pvp/match/')) {
        const authCheck = options.accountStore ? authorizeLegacyRoute(req, res, null) : { allowed: true, auth: null };
        if (!authCheck.allowed) return;
        const matchId = decodeURIComponent(pathname.replace('/api/pvp/match/', ''));
        if (!isSafeObjectKey(matchId)) return sendJson(res, 400, { ok: false, error: 'matchId obrigatório' });
        const match = Object.prototype.hasOwnProperty.call(state.matches, matchId) ? state.matches[matchId] : null;
        if (!match) return sendJson(res, 404, { ok: false, error: 'Partida não encontrada' });
        if (authCheck.auth?.account?.id && match.player1?.playerId !== authCheck.auth.account.id && match.player2?.playerId !== authCheck.auth.account.id) {
          return sendJson(res, 403, { ok: false, code: 'not_participant', error: 'Jogador não participa desta partida' });
        }

        const sinceSeq = Number(url.searchParams.get('sinceSeq') || 0);
        const newActions = match.actions.filter((a) => a.seq > sinceSeq);
        return sendJson(res, 200, { ok: true, match: { ...match, actions: newActions }, totalActions: match.actions.length });
      }

      // Enviar ação PvP ou declarar resultado
      if (req.method === 'POST' && pathname.endsWith('/action') && pathname.startsWith('/api/pvp/match/')) {
        const authCheck = options.accountStore ? authorizeLegacyRoute(req, res, null) : { allowed: true, auth: null };
        if (!authCheck.allowed) return;
        const matchId = decodeURIComponent(pathname.replace('/api/pvp/match/', '').replace(/\/action$/, ''));
        const existingMatch = Object.prototype.hasOwnProperty.call(state.matches, matchId) ? state.matches[matchId] : null;
        if (!existingMatch) return sendJson(res, 404, { ok: false, error: 'Partida não encontrada' });
        if (existingMatch.status !== 'active') return sendJson(res, 400, { ok: false, error: 'Partida não está ativa' });

        const body = await readBody(req);
        const result = await applyPvPMatchAction(state, persistFn, matchId, body, authCheck.auth);
        if (!result.ok) {
          const errPayload = { ok: false, error: result.error };
          if (result.code === 'account_mismatch' || result.code === 'invalid_action' || result.code === 'invalid_winner') {
            errPayload.code = result.code;
          }
          return sendJson(res, result.status, errPayload);
        }

        pvpWs.broadcastMatchUpdate(matchId, result);
        return sendJson(res, 200, {
          ok: true,
          seq: result.seq,
          matchStatus: result.matchStatus,
          winnerId: result.winnerId,
        });
      }

      // Cloud Save da História / Fazenda / Classes
      if (pathname.startsWith('/api/cloud/save/')) {
        const playerId = decodeURIComponent(pathname.replace('/api/cloud/save/', ''));
        if (!playerId) return sendJson(res, 400, { ok: false, error: 'playerId obrigatório' });
        if (!authorizeLegacyRoute(req, res, playerId).allowed) return;

        if (req.method === 'POST') {
          const body = await readBody(req);
          state.cloudSaves[playerId] = { savedAt: new Date().toISOString(), snapshot: body.snapshot || body };
          await persistFn();
          return sendJson(res, 200, { ok: true, savedAt: state.cloudSaves[playerId].savedAt });
        }
        if (req.method === 'GET') {
          const entry = state.cloudSaves[playerId];
          if (!entry) return sendJson(res, 404, { ok: false, error: 'Nenhum save na nuvem' });
          return sendJson(res, 200, { ok: true, ...entry });
        }
      }

      // ElevenLabs Voice Synthesis — Falas dos Personagens (com cache em disco)
      if (pathname.startsWith('/api/voice/')) {
        try {
          if (req.method === 'GET' && pathname === '/api/voice/profiles') {
            return sendJson(res, 200, {
              ok: true,
              configured: isElevenLabsConfigured(),
              profiles: Object.values(CHARACTER_VOICE_PROFILES),
            });
          }

          if (req.method === 'GET' && pathname === '/api/voice/voices') {
            const voices = await listElevenLabsVoices();
            return sendJson(res, 200, { ok: true, voices });
          }

          if (req.method === 'POST' && pathname === '/api/voice/speak') {
            const body = await readBody(req);
            const safeBody = { ...body };
            delete safeBody.saveAsUnityAssetName;
            const result = await synthesizeCharacterSpeech(safeBody, { allowAssetWrite: false });
            res.writeHead(200, {
              'Content-Type': result.mimeType || 'audio/mpeg',
              'Content-Length': result.audioBuffer.length,
              'Cache-Control': 'private, max-age=3600',
              'X-Voice-Cache': result.fromCache ? 'HIT' : 'MISS',
              'X-Voice-Id': result.voiceId,
              ...CORS_HEADERS,
            });
            res.end(result.audioBuffer);
            return;
          }
        } catch (err) {
          if (res.headersSent || res.writableEnded) {
            try { res.end(); } catch { /* ignore */ }
            return;
          }
          const status = Number.isInteger(err?.status) && err.status >= 400 && err.status < 600 ? err.status : 500;
          const code = String(err?.code || (status === 500 ? 'internal' : 'voice_error'));
          const rawMsg = String(err?.message || '');
          const envKey = String(process.env.ELEVENLABS_API_KEY || '').trim();
          const logMsg = envKey ? rawMsg.split(envKey).join('[REDACTED]') : rawMsg;
          const safeMessage = status === 500 ? 'Erro interno no serviço de voz.' : (logMsg || 'Erro no serviço de voz.');
          console.error('[voice]', req.method, req.url, status, code, logMsg);
          return sendJson(res, status, {
            ok: false,
            code,
            error: safeMessage,
          });
        }
      }

      return sendJson(res, 404, { ok: false, error: 'Rota não encontrada' });
    } catch (err) {
      if (res.headersSent || res.writableEnded) {
        try { res.end(); } catch { /* ignore */ }
        return;
      }
      const status = err instanceof URIError ? 400 : (Number.isInteger(err?.status) && err.status >= 400 && err.status < 600 ? err.status : 500);
      const code = err instanceof URIError ? 'invalid_uri' : (err?.code || (status === 500 ? 'internal' : 'bad_request'));
      return sendJson(res, status, {
        ok: false,
        code,
        error: status < 500 ? err.message : 'Erro interno do servidor.',
      });
    }
  });

  const pvpWs = attachPvPWebSocketServer(server, {
    state,
    persistFn,
    accountStore: options.accountStore || null,
    applyMatchAction: applyPvPMatchAction,
    path: options.pvpWsPath || '/ws/pvp',
    heartbeatMs: options.pvpWsHeartbeatMs,
    maxPayloadBytes: options.pvpWsMaxPayloadBytes,
    maxConnectionsPerKey: options.pvpWsMaxConnectionsPerKey,
    trustProxy,
  });
  server.pvpWs = pvpWs;
  server.on('close', () => pvpWs.close());

  return server;
}

async function writeFileAtomic(filePath, content, encoding = 'utf8') {
  await fs.mkdir(path.dirname(filePath), { recursive: true });
  const tmpPath = `${filePath}.${process.pid}.${Date.now()}.${crypto.randomBytes(6).toString('hex')}.tmp`;
  let handle = null;
  try {
    handle = await fs.open(tmpPath, 'w');
    await handle.writeFile(content, encoding);
    await handle.sync();
    await handle.close();
    handle = null;
    await fs.rename(tmpPath, filePath);
  } catch (err) {
    if (handle) {
      await handle.close().catch(() => {});
    }
    await fs.unlink(tmpPath).catch(() => {});
    throw err;
  }
}

export function createSerializedAtomicPersister(state, dbPath = DB_PATH, vaultPath = ENCRYPTED_VAULT_PATH) {
  let chain = Promise.resolve();
  return () => {
    const run = async () => {
      await writeFileAtomic(
        dbPath,
        JSON.stringify({ profiles: state.profiles, cloudSaves: state.cloudSaves }, null, 2),
        'utf8',
      );
      if (state.gameDb) {
        await fs.mkdir(path.dirname(vaultPath), { recursive: true });
        const tmpVaultPath = `${vaultPath}.${process.pid}.${Date.now()}.${crypto.randomBytes(6).toString('hex')}.tmp`;
        try {
          await state.gameDb.saveEncryptedVaultToDisk(tmpVaultPath);
          await fs.rename(tmpVaultPath, vaultPath);
        } catch (err) {
          await fs.unlink(tmpVaultPath).catch(() => {});
          throw err;
        }
      }
    };
    const next = chain.then(run, run);
    chain = next.catch(() => {});
    return next;
  };
}

async function startStandalone() {
  let loaded = null;
  try {
    const raw = await fs.readFile(DB_PATH, 'utf8');
    loaded = JSON.parse(raw);
  } catch {
    loaded = null;
  }

  const loadedVault = await loadEncryptedVaultFromDisk(ENCRYPTED_VAULT_PATH);
  const state = createPvPServerState(loaded, loadedVault);
  const persist = createSerializedAtomicPersister(state, DB_PATH, ENCRYPTED_VAULT_PATH);

  const accountsDb = openAccountDatabase(ACCOUNTS_DB_PATH);
  const portalStore = createPortalStore(accountsDb);
  const accountStore = createAccountStore(accountsDb, {
    onSaveStored: (accountId, slot, gameProfile) => portalStore.upsertGameProfileForAccount(accountId, gameProfile, slot),
  });
  accountStore.purgeExpiredSessions();
  const sessionPurgeTimer = setInterval(() => { try { accountStore.purgeExpiredSessions(); } catch { /* ignore */ } }, 60 * 60 * 1000);
  sessionPurgeTimer.unref();
  const trustProxy = process.env.PD_TRUST_PROXY === '1';
  const accountHandler = createAccountHttpHandler(accountStore, { trustProxy });
  const portalStoreHandler = createPortalStoreHttpHandler(accountStore, portalStore, { trustProxy });
  const socialStore = createSocialStore(accountsDb, { seedStarterClans: true });
  const socialHandler = createSocialHttpHandler(accountStore, socialStore, { trustProxy });
  const factionConflictStore = createFactionConflictStore(accountsDb);
  const warResolveTimer = setInterval(() => { try { factionConflictStore.resolveExpiredWars(); } catch { /* ignore */ } }, 5 * 60 * 1000);
  warResolveTimer.unref();
  const factionConflictHandler = createFactionConflictHttpHandler(accountStore, factionConflictStore, { trustProxy });
  const groundDropsStore = createGroundDropsStore(accountsDb);
  const dropsPurgeTimer = setInterval(() => { try { groundDropsStore.purgeExpiredDrops(); } catch { /* ignore */ } }, 60 * 1000);
  dropsPurgeTimer.unref();
  const groundDropsHandler = createGroundDropsHttpHandler(accountStore, groundDropsStore, { trustProxy });
  const spaceMissionsStore = createSpaceMissionsStore(accountsDb);
  const spaceMissionsHandler = createSpaceMissionsHttpHandler(accountStore, spaceMissionsStore, { trustProxy });
  const planetConquestStore = createPlanetConquestStore(accountsDb);
  const siegeSweepTimer = setInterval(() => { try { planetConquestStore.sweepExpiredSieges(); } catch { /* ignore */ } }, 60 * 1000);
  siegeSweepTimer.unref();
  const planetConquestHandler = createPlanetConquestHttpHandler(accountStore, planetConquestStore);
  const storyProgressionStore = createStoryProgressionStore(accountsDb, { spaceMissionsStore, planetConquestStore });
  const storyProgressionHandler = createStoryProgressionHttpHandler(accountStore, storyProgressionStore, { trustProxy });
  const gemRules = getDefaultGemRules();
  const globalMarketStore = createGlobalMarketStore(accountsDb, { gemRules });
  const globalMarketHandler = createGlobalMarketHttpHandler(accountStore, globalMarketStore, { trustProxy });

  const server = createMatchApp(state, persist, {
    accountHandler,
    portalStoreHandler,
    socialHandler,
    factionConflictHandler,
    groundDropsHandler,
    storyProgressionHandler,
    planetConquestHandler,
    spaceMissionsHandler,
    globalMarketHandler,
    accountStore,
    trustProxy,
  });

  let shuttingDown = false;
  let finalized = false;
  const shutdown = (sig) => {
    if (shuttingDown) return;
    shuttingDown = true;
    console.log(`Recebido ${sig}; encerrando servidor Planet Discover...`);
    clearInterval(sessionPurgeTimer);
    clearInterval(warResolveTimer);
    clearInterval(dropsPurgeTimer);
    clearInterval(siegeSweepTimer);
    const finalize = () => {
      if (finalized) return;
      finalized = true;
      clearTimeout(forceExitTimer);
      try { accountsDb.close(); } catch { /* ignore */ }
      process.exit(0);
    };
    const forceExitTimer = setTimeout(finalize, 5000);
    forceExitTimer.unref();
    try { globalMarketStore.close(); } catch { /* ignore */ }
    try { server.pvpWs?.close(); } catch { /* ignore */ }
    server.closeIdleConnections?.();
    server.close(finalize);
  };
  process.on('SIGTERM', () => shutdown('SIGTERM'));
  process.on('SIGINT', () => shutdown('SIGINT'));

  const host = process.env.HOST || '0.0.0.0';
  server.listen(DEFAULT_PORT, host, () => {
    console.log(`Planet Discover PvP, Loja & Dashboard Portal, Chat Global, Clãs, Conflito de Facções, Codex, Voice & Cloud Server ativo em http://${host}:${DEFAULT_PORT}`);
  });
}

if (process.env.pm_id !== undefined || (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url))) {
  startStandalone();
}
