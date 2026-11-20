import http from 'node:http';
import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import crypto from 'node:crypto';
import { AETHER_STATUS_EFFECTS, ARCANA_CLASSES, LEGENDARY_ARCHETYPES } from './aether_codex.mjs';
import { CHARACTER_VOICE_PROFILES, listElevenLabsVoices, synthesizeCharacterSpeech } from './elevenlabs_voice.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DEFAULT_PORT = Number(process.env.PORT || 4180);
const DB_PATH = path.join(__dirname, 'data', 'db.json');

export function createPvPServerState(initialData = null) {
  return {
    profiles: initialData?.profiles || {}, // playerId -> { playerId, displayName, elo, wins, losses }
    cloudSaves: initialData?.cloudSaves || {}, // playerId -> snapshot
    queue: [], // [{ playerId, displayName, squadJson, elo }]
    matches: {}, // matchId -> { matchId, seed, status, player1, player2, actions: [], winnerId }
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

export function createMatchApp(state, persistFn = async () => {}) {
  function sendJson(res, statusCode, payload) {
    res.writeHead(statusCode, {
      'Content-Type': 'application/json; charset=utf-8',
      'Access-Control-Allow-Origin': '*',
      'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
      'Access-Control-Allow-Headers': 'Content-Type',
    });
    res.end(JSON.stringify(payload));
  }

  async function readBody(req) {
    const chunks = [];
    for await (const chunk of req) chunks.push(chunk);
    const raw = Buffer.concat(chunks).toString('utf8');
    if (!raw) return {};
    return JSON.parse(raw);
  }

  return http.createServer(async (req, res) => {
    if (req.method === 'OPTIONS') {
      res.writeHead(204, {
        'Access-Control-Allow-Origin': '*',
        'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
        'Access-Control-Allow-Headers': 'Content-Type',
      });
      res.end();
      return;
    }

    const url = new URL(req.url || '/', 'http://localhost');
    const pathname = url.pathname;

    try {
      if (req.method === 'GET' && pathname === '/api/health') {
        return sendJson(res, 200, { ok: true, service: 'PlanetDiscover-PvP', matches: Object.keys(state.matches).length });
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
        const body = await readBody(req);
        const { playerId, displayName, squadJson, roomCode } = body;
        if (!playerId) return sendJson(res, 400, { ok: false, error: 'playerId obrigatório' });

        const profile = ensureProfile(state, playerId, displayName);

        // Sala privada por código
        if (roomCode) {
          const existingMatch = state.matches[roomCode];
          if (existingMatch && existingMatch.status === 'waiting' && existingMatch.player1.playerId !== playerId) {
            existingMatch.player2 = { playerId, displayName: profile.displayName, elo: profile.elo, squadJson: squadJson || '[]' };
            existingMatch.status = 'active';
            await persistFn();
            return sendJson(res, 200, { ok: true, status: 'matched', match: existingMatch });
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

      // Buscar estado da fila / partida do jogador
      if (req.method === 'GET' && pathname.startsWith('/api/pvp/player/')) {
        const playerId = decodeURIComponent(pathname.replace('/api/pvp/player/', ''));
        const activeMatch = Object.values(state.matches).find(
          (m) => m.status !== 'finished' && (m.player1?.playerId === playerId || m.player2?.playerId === playerId),
        );
        const profile = ensureProfile(state, playerId);
        return sendJson(res, 200, { ok: true, profile, activeMatch: activeMatch || null });
      }

      // Obter partida e novas ações desde sinceSeq
      if (req.method === 'GET' && pathname.startsWith('/api/pvp/match/')) {
        const matchId = decodeURIComponent(pathname.replace('/api/pvp/match/', ''));
        const match = state.matches[matchId];
        if (!match) return sendJson(res, 404, { ok: false, error: 'Partida não encontrada' });

        const sinceSeq = Number(url.searchParams.get('sinceSeq') || 0);
        const newActions = match.actions.filter((a) => a.seq > sinceSeq);
        return sendJson(res, 200, { ok: true, match: { ...match, actions: newActions }, totalActions: match.actions.length });
      }

      // Enviar ação PvP ou declarar resultado
      if (req.method === 'POST' && pathname.endsWith('/action') && pathname.startsWith('/api/pvp/match/')) {
        const matchId = decodeURIComponent(pathname.replace('/api/pvp/match/', '').replace('/action', ''));
        const match = state.matches[matchId];
        if (!match) return sendJson(res, 404, { ok: false, error: 'Partida não encontrada' });
        if (match.status !== 'active') return sendJson(res, 400, { ok: false, error: 'Partida não está ativa' });

        const body = await readBody(req);
        const { playerId, actionType, unitId, skillId, targetX, targetZ, declaredWinnerId } = body;
        const isParticipant = match.player1?.playerId === playerId || match.player2?.playerId === playerId;
        if (!isParticipant) return sendJson(res, 403, { ok: false, error: 'Jogador não participa desta partida' });

        const seq = match.actions.length + 1;
        const actionRecord = {
          seq,
          playerId,
          actionType, // 'move' | 'skill' | 'wait' | 'finish'
          unitId: unitId || '',
          skillId: skillId || '',
          targetX: Number(targetX || 0),
          targetZ: Number(targetZ || 0),
          timestamp: Date.now(),
        };
        match.actions.push(actionRecord);

        if (actionType === 'finish' && declaredWinnerId) {
          match.status = 'finished';
          match.winnerId = declaredWinnerId;
          const p1 = ensureProfile(state, match.player1.playerId);
          const p2 = ensureProfile(state, match.player2.playerId);
          const p1Won = declaredWinnerId === p1.playerId ? 1 : 0;
          const eloRes = computeEloUpdate(p1.elo, p2.elo, p1Won);
          p1.elo = eloRes.newRatingA;
          p2.elo = eloRes.newRatingB;
          if (p1Won) { p1.wins++; p2.losses++; }
          else { p2.wins++; p1.losses++; }
        }

        await persistFn();
        return sendJson(res, 200, { ok: true, seq, matchStatus: match.status, winnerId: match.winnerId });
      }

      // Cloud Save da História / Fazenda / Classes
      if (pathname.startsWith('/api/cloud/save/')) {
        const playerId = decodeURIComponent(pathname.replace('/api/cloud/save/', ''));
        if (!playerId) return sendJson(res, 400, { ok: false, error: 'playerId obrigatório' });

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
      if (req.method === 'GET' && pathname === '/api/voice/profiles') {
        return sendJson(res, 200, { ok: true, profiles: Object.values(CHARACTER_VOICE_PROFILES) });
      }

      if (req.method === 'GET' && pathname === '/api/voice/voices') {
        const voices = await listElevenLabsVoices();
        return sendJson(res, 200, { ok: true, voices });
      }

      if (req.method === 'POST' && pathname === '/api/voice/speak') {
        const body = await readBody(req);
        const result = await synthesizeCharacterSpeech(body);
        res.writeHead(200, {
          'Content-Type': 'audio/mpeg',
          'Content-Length': result.audioBuffer.length,
          'X-Voice-Cache': result.fromCache ? 'HIT' : 'MISS',
          'X-Voice-Id': result.voiceId,
          'Access-Control-Allow-Origin': '*',
          'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
          'Access-Control-Allow-Headers': 'Content-Type',
        });
        res.end(result.audioBuffer);
        return;
      }

      return sendJson(res, 404, { ok: false, error: 'Rota não encontrada' });
    } catch (err) {
      return sendJson(res, 500, { ok: false, error: err.message });
    }
  });
}

async function startStandalone() {
  let loaded = null;
  try {
    const raw = await fs.readFile(DB_PATH, 'utf8');
    loaded = JSON.parse(raw);
  } catch {
    loaded = null;
  }

  const state = createPvPServerState(loaded);
  const persist = async () => {
    await fs.mkdir(path.dirname(DB_PATH), { recursive: true });
    await fs.writeFile(DB_PATH, JSON.stringify({ profiles: state.profiles, cloudSaves: state.cloudSaves }, null, 2));
  };

  const server = createMatchApp(state, persist);
  const host = process.env.HOST || '0.0.0.0';
  server.listen(DEFAULT_PORT, host, () => {
    console.log(`Planet Discover PvP, Codex, Voice & Cloud Server ativo em http://${host}:${DEFAULT_PORT}`);
  });
}

if (process.env.pm_id !== undefined || (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url))) {
  startStandalone();
}
