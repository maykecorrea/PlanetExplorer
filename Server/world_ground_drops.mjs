// =============================================================================
// Planet Discover — Sistema Autoritativo Online de Itens Descartados no Chão
// SQLite WAL (compartilha o banco de contas) + Bearer Auth + Anti-Dupe Atômico
// Rotas:
//   GET  /api/world/zones/:zoneId/drops
//   POST /api/world/zones/:zoneId/drops
//   POST /api/world/zones/:zoneId/drops/:dropId/claim
//   POST /api/world/zones/:zoneId/leave
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';
import { getDefaultGemRules } from './gem_sockets.mjs';

export const DEFAULT_OWNER_PROTECTION_SECONDS = 45;
export const DEFAULT_SHARED_MAX_TTL_SECONDS = 300;
export const DEFAULT_PRIVATE_MAX_TTL_SECONDS = 0; // 0 = permanece até o jogador sair do mapa privado
export const MAX_DROPS_PER_ZONE = 96;
export const MAX_DROPS_PER_PLAYER_PER_ZONE = 24;
export const MAX_CLAIM_DISTANCE_METERS = 8.0;
export const PRESENCE_STALE_MS = 120 * 1000;

const MAX_BODY_BYTES = 16 * 1024;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);
const ZONE_ID_RE = /^[A-Za-z0-9:_\-]{2,96}$/;
const ITEM_ID_RE = /^[A-Za-z0-9_\-]{2,64}$/;
const DROP_ID_RE = /^[A-Za-z0-9_\-]{4,80}$/;

function sanitizeText(raw, maxLen) {
  return String(raw ?? '')
    .replace(/[\r\n\t]+/g, ' ')
    .replace(/[\x00-\x1F\x7F]/g, '')
    .trim()
    .slice(0, maxLen);
}

function finiteNumber(v, fallback = 0) {
  const n = Number(v);
  return Number.isFinite(n) ? n : fallback;
}

function parseBool(v, fallback = false) {
  if (typeof v === 'boolean') return v;
  if (typeof v === 'number') return v !== 0;
  if (typeof v === 'string') {
    const s = v.trim().toLowerCase();
    if (s === '1' || s === 'true' || s === 'yes') return true;
    if (s === '0' || s === 'false' || s === 'no') return false;
  }
  return fallback;
}

function parsePrivateZoneOwner(zoneId) {
  if (!zoneId || !zoneId.startsWith('priv:')) return null;
  const parts = zoneId.split(':');
  return parts.length >= 2 && parts[1] ? parts[1] : null;
}

function clientIp(req, trustProxy) {
  if (trustProxy && LOOPBACK.has(req.socket?.remoteAddress || '')) {
    const xff = String(req.headers['x-forwarded-for'] || '').split(',')[0].trim();
    if (xff) return xff;
  }
  return req.socket?.remoteAddress || 'unknown';
}

function sendJson(res, status, body, extraHeaders = null) {
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    ...CORS_HEADERS,
    ...(extraHeaders || {}),
  });
  res.end(JSON.stringify(body));
}

async function readJsonBody(req, maxBytes = MAX_BODY_BYTES) {
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > maxBytes) {
      const err = new Error('Payload muito grande.');
      err.status = 413;
      err.code = 'payload_too_large';
      throw err;
    }
    chunks.push(chunk);
  }
  const raw = Buffer.concat(chunks).toString('utf8').trim();
  if (!raw) return {};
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

export function ensureGroundDropsSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS world_ground_drops (
      drop_id TEXT PRIMARY KEY,
      idempotency_key TEXT,
      zone_instance_id TEXT NOT NULL,
      scene_name TEXT NOT NULL,
      is_private_instance INTEGER NOT NULL DEFAULT 1,
      owner_account_id TEXT NOT NULL,
      owner_display_name TEXT NOT NULL DEFAULT '',
      item_id TEXT NOT NULL,
      quantity INTEGER NOT NULL,
      quality INTEGER NOT NULL DEFAULT 0,
      rarity_tier INTEGER NOT NULL DEFAULT 1,
      source_kind TEXT NOT NULL DEFAULT 'player_discard',
      pos_x REAL NOT NULL DEFAULT 0,
      pos_y REAL NOT NULL DEFAULT 0,
      pos_z REAL NOT NULL DEFAULT 0,
      created_at_ms INTEGER NOT NULL,
      owner_protection_sec REAL NOT NULL DEFAULT 45,
      owner_protected_until_ms INTEGER NOT NULL,
      max_ttl_sec REAL NOT NULL DEFAULT 300,
      expires_at_ms INTEGER NOT NULL DEFAULT 0,
      status TEXT NOT NULL DEFAULT 'active',
      claimed_by_account_id TEXT,
      claimed_at_ms INTEGER,
      revision INTEGER NOT NULL DEFAULT 1
    );
    CREATE INDEX IF NOT EXISTS idx_wgd_zone_status
      ON world_ground_drops(zone_instance_id, status, expires_at_ms);
    CREATE INDEX IF NOT EXISTS idx_wgd_owner_zone_status
      ON world_ground_drops(owner_account_id, zone_instance_id, status);

    CREATE TABLE IF NOT EXISTS world_zone_presence (
      zone_instance_id TEXT NOT NULL,
      account_id TEXT NOT NULL,
      is_private_instance INTEGER NOT NULL DEFAULT 1,
      last_seen_ms INTEGER NOT NULL,
      PRIMARY KEY (zone_instance_id, account_id)
    );
    CREATE INDEX IF NOT EXISTS idx_wzp_last_seen
      ON world_zone_presence(last_seen_ms);

    CREATE TABLE IF NOT EXISTS world_zone_revisions (
      zone_instance_id TEXT PRIMARY KEY,
      is_private_instance INTEGER NOT NULL DEFAULT 1,
      owner_account_id TEXT,
      revision INTEGER NOT NULL DEFAULT 1,
      updated_at_ms INTEGER NOT NULL
    );
  `);

  const idxCols = db.prepare(`PRAGMA index_info('idx_wgd_idem')`).all();
  if (idxCols.length > 0 && !idxCols.some((c) => c.name === 'zone_instance_id')) {
    db.exec(`DROP INDEX IF EXISTS idx_wgd_idem;`);
  }
  db.exec(`
    CREATE UNIQUE INDEX IF NOT EXISTS idx_wgd_idem
      ON world_ground_drops(owner_account_id, zone_instance_id, idempotency_key)
      WHERE idempotency_key IS NOT NULL AND idempotency_key != '';
  `);
}

export function createGroundDropsStore(db, options = {}) {
  const now = typeof options.now === 'function' ? options.now : () => Date.now();
  const gemRules = options.gemRules === undefined ? getDefaultGemRules() : options.gemRules;
  const maxDropsPerZone = Math.max(1, Number(options.maxDropsPerZone) || MAX_DROPS_PER_ZONE);
  const maxDropsPerPlayer = Math.max(1, Number(options.maxDropsPerPlayerPerZone) || MAX_DROPS_PER_PLAYER_PER_ZONE);

  ensureGroundDropsSchema(db);

  const st = {
    getZoneMeta: db.prepare(`SELECT * FROM world_zone_revisions WHERE zone_instance_id = ?`),
    upsertZoneMeta: db.prepare(`
      INSERT INTO world_zone_revisions (zone_instance_id, is_private_instance, owner_account_id, revision, updated_at_ms)
      VALUES (?, ?, ?, 1, ?)
      ON CONFLICT(zone_instance_id) DO UPDATE SET
        is_private_instance = excluded.is_private_instance,
        owner_account_id = excluded.owner_account_id,
        revision = world_zone_revisions.revision + 1,
        updated_at_ms = excluded.updated_at_ms
    `),
    touchPresence: db.prepare(`
      INSERT INTO world_zone_presence (zone_instance_id, account_id, is_private_instance, last_seen_ms)
      VALUES (?, ?, ?, ?)
      ON CONFLICT(zone_instance_id, account_id) DO UPDATE SET
        is_private_instance = excluded.is_private_instance,
        last_seen_ms = excluded.last_seen_ms
    `),
    removePresence: db.prepare(`DELETE FROM world_zone_presence WHERE zone_instance_id = ? AND account_id = ?`),
    pruneStalePresence: db.prepare(`DELETE FROM world_zone_presence WHERE last_seen_ms < ?`),
    countActivePlayers: db.prepare(`SELECT COUNT(*) AS cnt FROM world_zone_presence WHERE zone_instance_id = ?`),

    findByIdempotency: db.prepare(`
      SELECT * FROM world_ground_drops
      WHERE owner_account_id = ? AND zone_instance_id = ? AND idempotency_key = ?
      LIMIT 1
    `),
    findByIdInZone: db.prepare(`
      SELECT * FROM world_ground_drops
      WHERE drop_id = ? AND zone_instance_id = ?
      LIMIT 1
    `),
    listActiveInZone: db.prepare(`
      SELECT * FROM world_ground_drops
      WHERE zone_instance_id = ?
        AND status = 'active'
        AND (expires_at_ms <= 0 OR expires_at_ms > ?)
      ORDER BY created_at_ms ASC
    `),
    countActiveInZone: db.prepare(`
      SELECT COUNT(*) AS cnt FROM world_ground_drops
      WHERE zone_instance_id = ? AND status = 'active'
    `),
    countActiveByOwnerInZone: db.prepare(`
      SELECT COUNT(*) AS cnt FROM world_ground_drops
      WHERE zone_instance_id = ? AND owner_account_id = ? AND status = 'active'
    `),
    oldestActiveInZone: db.prepare(`
      SELECT drop_id FROM world_ground_drops
      WHERE zone_instance_id = ? AND status = 'active'
      ORDER BY created_at_ms ASC LIMIT 1
    `),
    oldestEvictableInZone: db.prepare(`
      SELECT drop_id FROM world_ground_drops
      WHERE zone_instance_id = ?
        AND status = 'active'
        AND owner_protected_until_ms <= ?
      ORDER BY created_at_ms ASC LIMIT ?
    `),
    oldestActiveByOwnerInZone: db.prepare(`
      SELECT drop_id FROM world_ground_drops
      WHERE zone_instance_id = ? AND owner_account_id = ? AND status = 'active'
      ORDER BY created_at_ms ASC LIMIT ?
    `),
    insertDrop: db.prepare(`
      INSERT INTO world_ground_drops (
        drop_id, idempotency_key, zone_instance_id, scene_name, is_private_instance,
        owner_account_id, owner_display_name, item_id, quantity, quality, rarity_tier,
        source_kind, pos_x, pos_y, pos_z, created_at_ms, owner_protection_sec,
        owner_protected_until_ms, max_ttl_sec, expires_at_ms, status, revision
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?)
    `),
    atomicClaim: db.prepare(`
      UPDATE world_ground_drops
      SET status = 'claimed',
          claimed_by_account_id = ?,
          claimed_at_ms = ?,
          revision = ?
      WHERE drop_id = ?
        AND zone_instance_id = ?
        AND status = 'active'
        AND (expires_at_ms <= 0 OR expires_at_ms > ?)
    `),
    markExpiredInZone: db.prepare(`
      UPDATE world_ground_drops
      SET status = 'expired'
      WHERE zone_instance_id = ?
        AND status = 'active'
        AND expires_at_ms > 0
        AND expires_at_ms <= ?
    `),
    markExpiredGlobal: db.prepare(`
      UPDATE world_ground_drops
      SET status = 'expired'
      WHERE status = 'active'
        AND expires_at_ms > 0
        AND expires_at_ms <= ?
    `),
    markSingleExpired: db.prepare(`
      UPDATE world_ground_drops SET status = 'expired' WHERE drop_id = ? AND status = 'active'
    `),
    clearSingleDrop: db.prepare(`
      UPDATE world_ground_drops SET status = 'cleared' WHERE drop_id = ? AND status = 'active'
    `),
    clearAllInZone: db.prepare(`
      UPDATE world_ground_drops
      SET status = 'cleared', revision = ?
      WHERE zone_instance_id = ? AND status = 'active'
    `),
    clearAllUnprotectedOrOwnedInZone: db.prepare(`
      UPDATE world_ground_drops
      SET status = 'cleared', revision = ?
      WHERE zone_instance_id = ?
        AND status = 'active'
        AND (owner_account_id = ? OR owner_protected_until_ms <= ?)
    `),
    clearOwnerInZone: db.prepare(`
      UPDATE world_ground_drops
      SET status = 'cleared', revision = ?
      WHERE zone_instance_id = ? AND owner_account_id = ? AND status = 'active'
    `),
    releaseOwnerLockInZone: db.prepare(`
      UPDATE world_ground_drops
      SET owner_protected_until_ms = ?, revision = ?
      WHERE zone_instance_id = ?
        AND owner_account_id = ?
        AND status = 'active'
        AND owner_protected_until_ms > ?
    `),
  };

  function resolveZonePolicy(zoneId) {
    const parsedOwner = parsePrivateZoneOwner(zoneId);
    if (parsedOwner !== null) {
      return { isPrivate: true, ownerAccountId: parsedOwner };
    }
    return { isPrivate: false, ownerAccountId: null };
  }

  function bumpRevision(zoneId, _isPrivate, _ownerAccountId, nowMs) {
    const policy = resolveZonePolicy(zoneId);
    st.upsertZoneMeta.run(zoneId, policy.isPrivate ? 1 : 0, policy.ownerAccountId, nowMs);
    return Number(st.getZoneMeta.get(zoneId)?.revision || 1);
  }

  function formatDrop(row, viewerAccountId, nowMs) {
    if (!row) return null;
    const isPrivate = row.is_private_instance === 1;
    const isOwner = Boolean(viewerAccountId && row.owner_account_id === viewerAccountId);
    const remMs = isPrivate
      ? (isOwner ? 0 : Number.POSITIVE_INFINITY)
      : Math.max(0, Number(row.owner_protected_until_ms || 0) - nowMs);
    const remSec = Number.isFinite(remMs) ? Math.ceil(remMs / 1000) : null;
    const ownerProtected = !isOwner && (isPrivate || remMs > 0);
    return {
      dropId: row.drop_id,
      idempotencyKey: row.idempotency_key || '',
      zoneInstanceId: row.zone_instance_id,
      sceneName: row.scene_name,
      isPrivateInstance: isPrivate,
      ownerAccountId: row.owner_account_id,
      ownerDisplayName: row.owner_display_name || '',
      itemId: row.item_id,
      quantity: row.quantity,
      quality: row.quality,
      rarityTier: row.rarity_tier,
      sourceKind: row.source_kind,
      pos: { x: row.pos_x, y: row.pos_y, z: row.pos_z },
      createdAtMs: row.created_at_ms,
      ownerProtectionSeconds: row.owner_protection_sec,
      ownerProtectedUntilMs: row.owner_protected_until_ms,
      remainingOwnerProtectionSec: isOwner ? 0 : remSec,
      ownerProtected,
      maxTtlSeconds: row.max_ttl_sec,
      expiresAtMs: row.expires_at_ms,
      status: row.status,
      claimedByAccountId: row.claimed_by_account_id || '',
      claimedAtMs: row.claimed_at_ms || 0,
      revision: row.revision,
    };
  }

  function validatePrivateZoneAccess(zoneId, accountId) {
    if (zoneId.startsWith('priv:')) {
      const parsedOwner = parsePrivateZoneOwner(zoneId);
      if (!parsedOwner) {
        return {
          ok: false,
          status: 400,
          body: {
            ok: false,
            code: 'invalid_zone',
            error: 'ZoneInstanceId privado inválido.',
          },
        };
      }
      if (parsedOwner !== accountId) {
        return {
          ok: false,
          status: 403,
          body: {
            ok: false,
            code: 'private_zone_forbidden',
            error: 'Esta instância de mapa é privada e pertence a outro jogador.',
          },
        };
      }
      return { ok: true, isPrivate: true, ownerAccountId: parsedOwner };
    }
    return { ok: true, isPrivate: false, ownerAccountId: null };
  }

  function purgeExpiredDrops(zoneId = null) {
    const nowMs = now();
    st.pruneStalePresence.run(nowMs - PRESENCE_STALE_MS);
    if (zoneId) {
      return st.markExpiredInZone.run(zoneId, nowMs).changes;
    }
    return st.markExpiredGlobal.run(nowMs).changes;
  }

  function listZoneDrops(auth, zoneId, query = {}) {
    if (!ZONE_ID_RE.test(zoneId)) {
      return { status: 400, body: { ok: false, code: 'invalid_zone', error: 'ZoneInstanceId inválido.' } };
    }
    const nowMs = now();
    const access = validatePrivateZoneAccess(zoneId, auth.account.id);
    if (!access.ok) return { status: access.status, body: access.body };

    const tx = db.transaction(() => {
      st.pruneStalePresence.run(nowMs - PRESENCE_STALE_MS);
      const expired = st.markExpiredInZone.run(zoneId, nowMs).changes;
      if (expired > 0) bumpRevision(zoneId, access.isPrivate, access.ownerAccountId, nowMs);

      st.touchPresence.run(zoneId, auth.account.id, access.isPrivate ? 1 : 0, nowMs);
      const meta = st.getZoneMeta.get(zoneId);
      const revision = Number(meta?.revision || 0);
      const activePlayersCount = Number(st.countActivePlayers.get(zoneId)?.cnt || 1);
      const rows = st.listActiveInZone.all(zoneId, nowMs);
      const visible = rows
        .filter((r) => r.is_private_instance !== 1 || r.owner_account_id === auth.account.id)
        .map((r) => formatDrop(r, auth.account.id, nowMs));
      return { revision, activePlayersCount, drops: visible };
    });

    const snap = tx();
    return {
      status: 200,
      body: {
        ok: true,
        zoneInstanceId: zoneId,
        isPrivateInstance: access.isPrivate,
        revision: snap.revision,
        serverTimeMs: nowMs,
        activePlayersCount: snap.activePlayersCount,
        drops: snap.drops,
      },
    };
  }

  function createDrop(auth, zoneId, body = {}) {
    if (!ZONE_ID_RE.test(zoneId)) {
      return { status: 400, body: { ok: false, code: 'invalid_zone', error: 'ZoneInstanceId inválido.' } };
    }
    const itemId = sanitizeText(body.itemId, 64);
    if (!ITEM_ID_RE.test(itemId)) {
      return { status: 400, body: { ok: false, code: 'invalid_item_id', error: 'ItemId inválido.' } };
    }

    // Bloqueia descarte de itens históricos / Pets com a mesma regra oficial do servidor
    if (gemRules && typeof gemRules.validateItemAction === 'function') {
      const check = gemRules.validateItemAction({ action: 'discard', itemId });
      if (!check.ok) {
        return {
          status: check.code === 'item_protected' ? 422 : 400,
          body: {
            ok: false,
            code: check.code,
            reason: check.reason || 'protected',
            error: 'Itens históricos e Pets companheiros não podem ser descartados.',
          },
        };
      }
    }

    const quantity = Math.floor(Number(body.quantity ?? 1));
    if (!Number.isFinite(quantity) || quantity < 1 || quantity > 9999) {
      return { status: 400, body: { ok: false, code: 'invalid_quantity', error: 'Quantidade inválida (1..9999).' } };
    }

    const access = validatePrivateZoneAccess(zoneId, auth.account.id);
    if (!access.ok) return { status: access.status, body: access.body };

    const nowMs = now();
    const idempotencyKey = sanitizeText(body.idempotencyKey, 96);
    const quality = Math.max(0, Math.min(10, Math.floor(finiteNumber(body.quality, 0))));
    const rarityTier = Math.max(1, Math.min(10, Math.floor(finiteNumber(body.rarityTier, 1))));
    const sceneName = sanitizeText(body.sceneName || zoneId, 64);
    const ownerDisplayName = sanitizeText(body.ownerDisplayName || auth.account.displayName || auth.account.username, 32);
    const sourceKind = ['player_discard', 'monster_loot', 'overflow'].includes(String(body.sourceKind || ''))
      ? String(body.sourceKind)
      : 'player_discard';
    const pos = body.pos && typeof body.pos === 'object' ? body.pos : {};
    const posX = finiteNumber(pos.x ?? body.posX, 0);
    const posY = finiteNumber(pos.y ?? body.posY, 0);
    const posZ = finiteNumber(pos.z ?? body.posZ, 0);

    const ownerProtectionSec = body.ownerProtectionSeconds !== undefined && body.ownerProtectionSeconds !== null
      ? Math.max(0, Math.min(600, finiteNumber(body.ownerProtectionSeconds, DEFAULT_OWNER_PROTECTION_SECONDS)))
      : (access.isPrivate ? 0 : DEFAULT_OWNER_PROTECTION_SECONDS);

    const maxTtlSec = body.maxTtlSeconds !== undefined && body.maxTtlSeconds !== null
      ? Math.max(0, Math.min(3600, finiteNumber(body.maxTtlSeconds, DEFAULT_SHARED_MAX_TTL_SECONDS)))
      : (access.isPrivate ? DEFAULT_PRIVATE_MAX_TTL_SECONDS : DEFAULT_SHARED_MAX_TTL_SECONDS);

    const tx = db.transaction(() => {
      st.pruneStalePresence.run(nowMs - PRESENCE_STALE_MS);
      st.markExpiredInZone.run(zoneId, nowMs);

      if (idempotencyKey) {
        const existing = st.findByIdempotency.get(auth.account.id, zoneId, idempotencyKey);
        if (existing) {
          const effectiveStatus = (existing.status === 'active' && existing.expires_at_ms > 0 && nowMs >= existing.expires_at_ms)
            ? 'expired'
            : existing.status;
          if (effectiveStatus === 'active') {
            return {
              status: 200,
              body: {
                ok: true,
                idempotentReplay: true,
                status: 'active',
                revision: existing.revision,
                drop: formatDrop(existing, auth.account.id, nowMs),
              },
            };
          }
          const replayStatusMap = {
            claimed: { http: 409, code: 'already_claimed', error: 'Este item descartado já foi coletado.' },
            cleared: { http: 410, code: 'zone_cleared', error: 'Este item descartado já foi limpo da zona.' },
            expired: { http: 410, code: 'expired', error: 'Este item descartado já expirou.' },
          };
          const info = replayStatusMap[effectiveStatus] || { http: 409, code: `drop_${effectiveStatus}`, error: 'Item descartado não está mais ativo.' };
          return {
            status: info.http,
            body: {
              ok: false,
              idempotentReplay: true,
              code: info.code,
              status: effectiveStatus,
              error: info.error,
              revision: existing.revision,
              drop: formatDrop(existing, auth.account.id, nowMs),
            },
          };
        }
      }

      const ownerOverflow = Math.max(0, Number(st.countActiveByOwnerInZone.get(zoneId, auth.account.id)?.cnt || 0) - maxDropsPerPlayer + 1);
      const ownerEvictRows = ownerOverflow > 0
        ? st.oldestActiveByOwnerInZone.all(zoneId, auth.account.id, ownerOverflow)
        : [];
      const ownerEvictSet = new Set(ownerEvictRows.map((r) => r.drop_id));
      const zoneCountAfterOwner = Number(st.countActiveInZone.get(zoneId)?.cnt || 0) - ownerEvictRows.length;
      const globalOverflow = Math.max(0, zoneCountAfterOwner - maxDropsPerZone + 1);
      let globalEvictRows = [];
      if (globalOverflow > 0) {
        const candidates = st.oldestEvictableInZone.all(zoneId, nowMs, globalOverflow + ownerEvictRows.length);
        globalEvictRows = candidates.filter((r) => !ownerEvictSet.has(r.drop_id)).slice(0, globalOverflow);
        if (globalEvictRows.length < globalOverflow) {
          return {
            status: 429,
            body: {
              ok: false,
              code: 'zone_full_protected',
              error: 'A zona atingiu o limite de itens ativos protegidos. Aguarde alguns instantes.',
            },
          };
        }
      }

      st.touchPresence.run(zoneId, auth.account.id, access.isPrivate ? 1 : 0, nowMs);

      let evictedCount = 0;
      for (const row of ownerEvictRows) {
        evictedCount += st.clearSingleDrop.run(row.drop_id).changes;
      }
      for (const row of globalEvictRows) {
        evictedCount += st.clearSingleDrop.run(row.drop_id).changes;
      }

      const revision = bumpRevision(zoneId, access.isPrivate, access.ownerAccountId, nowMs);
      const dropId = crypto.randomUUID();
      const ownerProtectedUntilMs = access.isPrivate || ownerProtectionSec <= 0
        ? nowMs
        : nowMs + Math.round(ownerProtectionSec * 1000);
      const expiresAtMs = maxTtlSec > 0 ? nowMs + Math.round(maxTtlSec * 1000) : 0;

      st.insertDrop.run(
        dropId,
        idempotencyKey || null,
        zoneId,
        sceneName,
        access.isPrivate ? 1 : 0,
        auth.account.id,
        ownerDisplayName,
        itemId,
        quantity,
        quality,
        rarityTier,
        sourceKind,
        posX,
        posY,
        posZ,
        nowMs,
        ownerProtectionSec,
        ownerProtectedUntilMs,
        maxTtlSec,
        expiresAtMs,
        revision,
      );

      const createdRow = st.findByIdInZone.get(dropId, zoneId);
      return {
        status: 201,
        body: {
          ok: true,
          idempotentReplay: false,
          revision,
          evictedCount,
          serverTimeMs: nowMs,
          drop: formatDrop(createdRow, auth.account.id, nowMs),
        },
      };
    });

    return tx();
  }

  function claimDrop(auth, zoneId, dropId, body = {}) {
    if (!ZONE_ID_RE.test(zoneId) || !DROP_ID_RE.test(dropId)) {
      return { status: 400, body: { ok: false, code: 'invalid_request', error: 'ZoneId ou DropId inválido.' } };
    }

    const nowMs = now();
    const policy = resolveZonePolicy(zoneId);
    const claimerPos = body.claimerPos && typeof body.claimerPos === 'object' ? body.claimerPos : null;
    const requestedRange = body.maxRangeMeters !== undefined && body.maxRangeMeters !== null
      ? Math.max(0.5, Math.min(MAX_CLAIM_DISTANCE_METERS, finiteNumber(body.maxRangeMeters, MAX_CLAIM_DISTANCE_METERS)))
      : MAX_CLAIM_DISTANCE_METERS;

    const tx = db.transaction(() => {
      const row = st.findByIdInZone.get(dropId, zoneId);
      if (!row) {
        return { status: 404, body: { ok: false, code: 'not_found', error: 'Item não encontrado no chão.' } };
      }

      if (row.status === 'claimed') {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'already_claimed',
            claimedByAccountId: row.claimed_by_account_id || '',
            error: 'Este item já foi coletado por outro jogador.',
          },
        };
      }

      if (row.status === 'cleared') {
        return { status: 410, body: { ok: false, code: 'zone_cleared', error: 'Os itens desta zona foram limpos.' } };
      }

      if (row.status === 'expired' || (row.expires_at_ms > 0 && nowMs >= row.expires_at_ms)) {
        if (row.status === 'active') st.markSingleExpired.run(row.drop_id);
        return { status: 410, body: { ok: false, code: 'expired', error: 'O item expirou e desapareceu do chão.' } };
      }

      const isOwner = row.owner_account_id === auth.account.id;
      const isPrivate = policy.isPrivate || row.is_private_instance === 1;

      if (isPrivate && !isOwner) {
        return {
          status: 403,
          body: {
            ok: false,
            code: 'owner_protected',
            retryAfterSec: null,
            error: 'Este item pertence a uma instância privada de outro jogador.',
          },
        };
      }

      if (!isPrivate && !isOwner && row.owner_protected_until_ms > nowMs) {
        const retryAfterSec = Math.max(1, Math.ceil((row.owner_protected_until_ms - nowMs) / 1000));
        return {
          status: 403,
          body: {
            ok: false,
            code: 'owner_protected',
            retryAfterSec,
            error: `Item protegido pelo dono por mais ${retryAfterSec}s.`,
          },
        };
      }

      const hasValidClaimerPos =
        claimerPos !== null &&
        Number.isFinite(Number(claimerPos.x)) &&
        Number.isFinite(Number(claimerPos.z)) &&
        (claimerPos.y === undefined || claimerPos.y === null || Number.isFinite(Number(claimerPos.y)));
      if (!hasValidClaimerPos) {
        return {
          status: 400,
          body: {
            ok: false,
            code: 'claimer_pos_required',
            error: 'Posição do jogador (claimerPos.x, claimerPos.z) obrigatória para coletar o item.',
          },
        };
      }

      const dx = Number(claimerPos.x) - row.pos_x;
      const dz = Number(claimerPos.z) - row.pos_z;
      const dist = Math.hypot(dx, dz);
      if (dist > requestedRange + 0.05) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'out_of_range',
            distanceMeters: Number(dist.toFixed(2)),
            maxRangeMeters: requestedRange,
            error: 'Você está longe demais para coletar este item.',
          },
        };
      }

      // Commit atômico single-winner: WHERE status = 'active' impede 100% qualquer race/dupe!
      const revision = bumpRevision(zoneId, policy.isPrivate, policy.ownerAccountId, nowMs);
      const upd = st.atomicClaim.run(auth.account.id, nowMs, revision, dropId, zoneId, nowMs);
      if (upd.changes !== 1) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'already_claimed',
            error: 'Este item já foi coletado.',
          },
        };
      }

      const claimedRow = st.findByIdInZone.get(dropId, zoneId);
      return {
        status: 200,
        body: {
          ok: true,
          revision,
          serverTimeMs: nowMs,
          drop: formatDrop(claimedRow, auth.account.id, nowMs),
        },
      };
    });

    return tx();
  }

  function leaveZone(auth, zoneId, body = {}) {
    if (!ZONE_ID_RE.test(zoneId)) {
      return { status: 400, body: { ok: false, code: 'invalid_zone', error: 'ZoneInstanceId inválido.' } };
    }
    const nowMs = now();
    const clearOwnerDrops = parseBool(body.clearOwnerDrops, false);

    const access = validatePrivateZoneAccess(zoneId, auth.account.id);
    if (!access.ok) return { status: access.status, body: access.body };

    const tx = db.transaction(() => {
      st.removePresence.run(zoneId, auth.account.id);
      st.pruneStalePresence.run(nowMs - PRESENCE_STALE_MS);
      st.markExpiredInZone.run(zoneId, nowMs);

      const remainingPlayers = Number(st.countActivePlayers.get(zoneId)?.cnt || 0);
      const shouldWipeAll = access.isPrivate || remainingPlayers === 0;
      const revision = bumpRevision(zoneId, access.isPrivate, access.ownerAccountId, nowMs);

      let clearedCount = 0;
      let releasedOwnershipCount = 0;

      if (access.isPrivate) {
        clearedCount = st.clearAllInZone.run(revision, zoneId).changes;
      } else if (remainingPlayers === 0) {
        clearedCount = st.clearAllUnprotectedOrOwnedInZone.run(revision, zoneId, auth.account.id, nowMs).changes;
      } else if (clearOwnerDrops) {
        clearedCount = st.clearOwnerInZone.run(revision, zoneId, auth.account.id).changes;
      } else {
        releasedOwnershipCount = st.releaseOwnerLockInZone.run(nowMs, revision, zoneId, auth.account.id, nowMs).changes;
      }

      const remainingActiveCount = shouldWipeAll ? Number(st.countActiveInZone.get(zoneId)?.cnt || 0) : 0;
      const zoneCleared = shouldWipeAll && remainingActiveCount === 0;

      return {
        status: 200,
        body: {
          ok: true,
          zoneInstanceId: zoneId,
          isPrivateInstance: access.isPrivate,
          zoneCleared,
          clearedCount,
          releasedOwnershipCount,
          remainingProtectedCount: remainingActiveCount,
          remainingPlayers,
          revision,
          serverTimeMs: nowMs,
        },
      };
    });

    return tx();
  }

  return {
    listZoneDrops,
    createDrop,
    claimDrop,
    leaveZone,
    purgeExpiredDrops,
  };
}

export function createGroundDropsHttpHandler(accountStore, groundDropsStore, options = {}) {
  const trustProxy = Boolean(options.trustProxy);
  const limiter = options.limiter || createRateLimiter();

  return async function handleGroundDropsHttp(req, res, pathname, url) {
    if (!pathname.startsWith('/api/world/zones')) return false;

    const mAuth = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
    const auth = mAuth ? accountStore.authenticate(mAuth[1]) : null;
    if (!auth) {
      sendJson(res, 401, { ok: false, code: 'unauthorized', error: 'Autenticação Bearer obrigatória.' });
      return true;
    }

    const ip = clientIp(req, trustProxy);

    try {
      let m;
      // GET /api/world/zones/:zoneId/drops
      if (req.method === 'GET' && (m = /^\/api\/world\/zones\/([^/]+)\/drops$/.exec(pathname))) {
        const zoneId = decodeURIComponent(m[1]);
        const out = groundDropsStore.listZoneDrops(auth, zoneId, {
          sinceRevision: url.searchParams.get('sinceRevision') || 0,
          sceneName: url.searchParams.get('sceneName') || '',
          isPrivate: url.searchParams.has('isPrivate') ? url.searchParams.get('isPrivate') : undefined,
        });
        sendJson(res, out.status, out.body);
        return true;
      }

      // POST /api/world/zones/:zoneId/drops
      if (req.method === 'POST' && (m = /^\/api\/world\/zones\/([^/]+)\/drops$/.exec(pathname))) {
        const rl = limiter.hit(`wgd:drop:${auth.account.id}:${ip}`, 40, 10_000);
        if (!rl.allowed) {
          sendJson(
            res,
            429,
            { ok: false, code: 'rate_limited', error: 'Muitos itens descartados rapidamente. Aguarde alguns segundos.', retryAfterSec: rl.retryAfterSec },
            { 'Retry-After': String(rl.retryAfterSec) },
          );
          return true;
        }
        const zoneId = decodeURIComponent(m[1]);
        const body = await readJsonBody(req);
        const out = groundDropsStore.createDrop(auth, zoneId, body);
        sendJson(res, out.status, out.body);
        return true;
      }

      // POST /api/world/zones/:zoneId/drops/:dropId/claim
      if (req.method === 'POST' && (m = /^\/api\/world\/zones\/([^/]+)\/drops\/([^/]+)\/claim$/.exec(pathname))) {
        const rl = limiter.hit(`wgd:claim:${auth.account.id}:${ip}`, 60, 10_000);
        if (!rl.allowed) {
          sendJson(
            res,
            429,
            { ok: false, code: 'rate_limited', error: 'Muitas tentativas de coleta. Aguarde.', retryAfterSec: rl.retryAfterSec },
            { 'Retry-After': String(rl.retryAfterSec) },
          );
          return true;
        }
        const zoneId = decodeURIComponent(m[1]);
        const dropId = decodeURIComponent(m[2]);
        const body = await readJsonBody(req);
        const out = groundDropsStore.claimDrop(auth, zoneId, dropId, body);
        sendJson(res, out.status, out.body);
        return true;
      }

      // POST /api/world/zones/:zoneId/leave
      if (req.method === 'POST' && (m = /^\/api\/world\/zones\/([^/]+)\/leave$/.exec(pathname))) {
        const zoneId = decodeURIComponent(m[1]);
        const body = await readJsonBody(req);
        const out = groundDropsStore.leaveZone(auth, zoneId, body);
        sendJson(res, out.status, out.body);
        return true;
      }

      sendJson(res, 404, { ok: false, code: 'not_found', error: 'Rota de drops de zona não encontrada.' });
      return true;
    } catch (err) {
      const status = err?.status || 500;
      sendJson(res, status, {
        ok: false,
        code: err?.code || 'internal',
        error: status < 500 ? err.message : 'Erro interno ao processar drops da zona.',
      });
      return true;
    }
  };
}
