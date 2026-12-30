// =============================================================================
// Planet Discover — Backend Autoritativo de Missões Espaciais (Atos I–X & Bounties)
// SQLite WAL + Bearer Auth + Anti-Replay de Recompensa + Pool Determinístico UTC
// IDs oficiais espelhados de Game/Assets/Scripts/Core/Cosmos/CosmicStoryCampaignSystem.cs
// =============================================================================
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';
import { getUtcDayString } from './story_progression.mjs';

const MAX_BODY_BYTES = 32 * 1024;

// TODOS os 10 Atos Cósmicos oficiais (CosmicStoryCampaignSystem.cs + story_codex.mjs)
export const COSMIC_ACTS_CATALOG = Object.freeze([
  Object.freeze({
    actId: 'cosmic_act_01_orion_ambush',
    actNumber: 1,
    prevActId: null,
    revealedPlanetId: 'hub_planetary_mothership',
    rewards: Object.freeze({
      sovereigns: 1400,
      metals: 48,
      minerals: 34,
      organic: 18,
      crystalDust: 45,
      unlockedShipCatalogIds: Object.freeze(['ship_anu_astrolabe_frigate', 'ship_archon_void_scythe']),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_02_cathedral_blockade',
    actNumber: 2,
    prevActId: 'cosmic_act_01_orion_ambush',
    revealedPlanetId: 'planet_oceania',
    rewards: Object.freeze({
      sovereigns: 2200,
      metals: 74,
      minerals: 56,
      organic: 28,
      crystalDust: 70,
      unlockedShipCatalogIds: Object.freeze(['ship_anu_railgun_destroyer', 'ship_archon_lightning_lance']),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_03_aetherion_siege',
    actNumber: 3,
    prevActId: 'cosmic_act_02_cathedral_blockade',
    revealedPlanetId: 'planet_ferrum',
    rewards: Object.freeze({
      sovereigns: 3400,
      metals: 110,
      minerals: 88,
      organic: 46,
      crystalDust: 110,
      unlockedShipCatalogIds: Object.freeze(['ship_anu_missile_cruiser', 'ship_archon_siege_dreadnought']),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_04_leviathan_horizon',
    actNumber: 4,
    prevActId: 'cosmic_act_03_aetherion_siege',
    revealedPlanetId: 'planet_cristal',
    rewards: Object.freeze({
      sovereigns: 5200,
      metals: 165,
      minerals: 135,
      organic: 72,
      crystalDust: 165,
      unlockedShipCatalogIds: Object.freeze(['ship_anu_ziggurat_battlecruiser', 'ship_archon_singularity_leviathan']),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_05_planetary_ark_defense',
    actNumber: 5,
    prevActId: 'cosmic_act_04_leviathan_horizon',
    revealedPlanetId: 'planet_duna',
    rewards: Object.freeze({
      sovereigns: 8200,
      metals: 240,
      minerals: 195,
      organic: 110,
      crystalDust: 260,
      unlockedShipCatalogIds: Object.freeze(['ship_anu_ark_planetary']),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_06_world_eater_twilight',
    actNumber: 6,
    prevActId: 'cosmic_act_05_planetary_ark_defense',
    revealedPlanetId: 'planet_vyr',
    rewards: Object.freeze({
      sovereigns: 15000,
      metals: 420,
      minerals: 340,
      organic: 200,
      crystalDust: 500,
      unlockedShipCatalogIds: Object.freeze(['ship_archon_world_eater']),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_07_debris_rift_ambush',
    actNumber: 7,
    prevActId: 'cosmic_act_06_world_eater_twilight',
    revealedPlanetId: 'planet_fenda',
    rewards: Object.freeze({
      sovereigns: 6500,
      metals: 210,
      minerals: 175,
      organic: 95,
      crystalDust: 220,
      unlockedShipCatalogIds: Object.freeze([]),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_08_eclipse_fleet_clash',
    actNumber: 8,
    prevActId: 'cosmic_act_07_debris_rift_ambush',
    revealedPlanetId: 'planet_eclipse',
    rewards: Object.freeze({
      sovereigns: 8800,
      metals: 260,
      minerals: 220,
      organic: 120,
      crystalDust: 280,
      unlockedShipCatalogIds: Object.freeze([]),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_09_omega_storm_convoy',
    actNumber: 9,
    prevActId: 'cosmic_act_08_eclipse_fleet_clash',
    revealedPlanetId: 'planet_mar_nevoa',
    rewards: Object.freeze({
      sovereigns: 11200,
      metals: 320,
      minerals: 265,
      organic: 145,
      crystalDust: 340,
      unlockedShipCatalogIds: Object.freeze([]),
    }),
  }),
  Object.freeze({
    actId: 'cosmic_act_10_anu_core_convergence',
    actNumber: 10,
    prevActId: 'cosmic_act_09_omega_storm_convoy',
    revealedPlanetId: 'planet_anu_core',
    rewards: Object.freeze({
      sovereigns: 18000,
      metals: 500,
      minerals: 420,
      organic: 260,
      crystalDust: 620,
      unlockedShipCatalogIds: Object.freeze([]),
    }),
  }),
]);

const ACT_BY_ID = new Map(COSMIC_ACTS_CATALOG.map((a) => [a.actId, a]));

export const BOUNTY_BLUEPRINT_POOL = Object.freeze([
  'bp_ship_wpn_heavy_torpedo',
  'bp_ship_wpn_rail_missiles',
  'bp_ship_wpn_nova_plasma_cannon',
  'bp_ship_arm_deflector_hull',
  'bp_ship_shield_aegis_prism',
  'bp_ship_mod_marshal_radar',
  'bp_ship_warp_tachyon_core',
  'bp_ship_ai_aether_core_v2',
  'bp_ship_ai_sovereign_singularity',
]);

export const SPACE_BOUNTY_TYPES = Object.freeze([
  Object.freeze({
    type: 'corsair_hunt',
    titlePt: 'Caça aos Corsários',
    titleEn: 'Corsair Hunt',
    descriptionPt: 'Intercepte e abata o esquadrão corsário Arconte que saqueia a rota comercial.',
    descriptionEn: 'Intercept and destroy the Archon corsair squadron raiding the trade lane.',
    baseSovereigns: 320,
    basePilotXp: 140,
    baseCrystalDust: 22,
    baseTarget: 6,
  }),
  Object.freeze({
    type: 'distress_beacon',
    titlePt: 'Sinal de Socorro',
    titleEn: 'Distress Beacon',
    descriptionPt: 'Responda ao pedido de socorro e proteja a fragata civil contra os invasores.',
    descriptionEn: 'Answer the distress call and protect the civilian frigate from raiders.',
    baseSovereigns: 360,
    basePilotXp: 165,
    baseCrystalDust: 26,
    baseTarget: 4,
  }),
  Object.freeze({
    type: 'convoy_intercept',
    titlePt: 'Interceptação de Comboio',
    titleEn: 'Convoy Intercept',
    descriptionPt: 'Bloqueie o comboio blindado Arconte antes que ele alcance o salto de dobra.',
    descriptionEn: 'Intercept the armored Archon convoy before it reaches the warp jump.',
    baseSovereigns: 420,
    basePilotXp: 190,
    baseCrystalDust: 32,
    baseTarget: 5,
  }),
  Object.freeze({
    type: 'anomaly_scan',
    titlePt: 'Varredura de Anomalia',
    titleEn: 'Anomaly Scan',
    descriptionPt: 'Estabilize e escaneie pulsos de cristal no cinturão de anomalias profundas.',
    descriptionEn: 'Stabilize and scan crystal pulses inside the deep anomaly belt.',
    baseSovereigns: 300,
    basePilotXp: 175,
    baseCrystalDust: 38,
    baseTarget: 3,
  }),
]);

const SECTOR_NAMES = Object.freeze([
  'Perímetro de Terra Nova',
  'Corredor de Khar-Dûn',
  'Órbita de Oceania Prime',
  'Forja de Ferrum-IX',
  'Nebulosa de Aetherion',
  'Dunas de Miragem',
  'Fronteira de Vyr',
  'Fenda dos Destroços',
  'Faixa do Eclipse',
  'Mar de Névoa Ômega',
  'Coração de ANU',
]);

const SECTOR_PLANET_IDS = Object.freeze([
  'planet_terra_verde',
  'planet_khardun',
  'planet_oceania',
  'planet_ferrum',
  'planet_cristal',
  'planet_duna',
  'planet_vyr',
  'planet_fenda',
  'planet_eclipse',
  'planet_mar_nevoa',
  'planet_anu_core',
]);

const BOUNTY_TIME_LIMIT_BY_TYPE = Object.freeze({
  corsair_hunt: 480,
  distress_beacon: 360,
  convoy_intercept: 450,
  anomaly_scan: 540,
});

const BOUNTY_SLOT_BY_TYPE = new Map(SPACE_BOUNTY_TYPES.map((s, idx) => [s.type, idx]));
const BOUNTY_SPEC_BY_TYPE = new Map(SPACE_BOUNTY_TYPES.map((s) => [s.type, s]));

function fnv1aHash(str) {
  let h = 2166136261;
  for (let i = 0; i < str.length; i++) {
    h ^= str.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  return h >>> 0;
}

function zeroRewards() {
  return {
    sovereigns: 0,
    metals: 0,
    minerals: 0,
    organic: 0,
    crystalDust: 0,
    unlockedShipCatalogIds: [],
  };
}

function computeBountyDifficulty(safeChapter, levelTier) {
  return Math.max(1, Math.min(10, 1 + Math.floor((safeChapter + levelTier) / 2)));
}

function computeBountyTargetCount(spec, safeChapter) {
  return spec.baseTarget + Math.floor(safeChapter / 3);
}

function resolveSectorInfo(chapterOrder) {
  const safeChapter = Math.max(0, Math.min(11, Math.floor(Number(chapterOrder) || 0)));
  const maxIdx = Math.min(SECTOR_NAMES.length, SECTOR_PLANET_IDS.length) - 1;
  const idx = Math.max(0, Math.min(maxIdx, safeChapter));
  return {
    safeChapter,
    sectorKey: `sec_${safeChapter}`,
    sectorName: SECTOR_NAMES[idx],
    planetId: SECTOR_PLANET_IDS[idx],
  };
}

function isValidUtcDay(utcDay) {
  if (typeof utcDay !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(utcDay)) return false;
  const ms = Date.parse(`${utcDay}T00:00:00Z`);
  if (!Number.isFinite(ms)) return false;
  return new Date(ms).toISOString().slice(0, 10) === utcDay;
}

export function formatCanonicalBountyId(utcDay, chapterOrder, type, slotIndex) {
  const dayCompact = String(utcDay || '').replace(/-/g, '');
  const safeChapter = Math.max(0, Math.min(11, Math.floor(Number(chapterOrder) || 0)));
  const safeSlot = Math.max(0, Math.floor(Number(slotIndex) || 0));
  return `bounty_${dayCompact}_ch${safeChapter}_${type}_${safeSlot}`;
}

export function generateDailyBounties({ accountId, utcDay, pilotLevel = 1, chapterOrder = 0, legacyFormat = false }) {
  const safeLevel = Math.max(1, Math.min(120, Math.floor(Number(pilotLevel) || 1)));
  const { safeChapter, sectorKey, sectorName, planetId } = resolveSectorInfo(chapterOrder);
  const dayCompact = utcDay.replace(/-/g, '');
  const levelTier = Math.max(1, Math.min(12, Math.ceil(safeLevel / 10)));

  return SPACE_BOUNTY_TYPES.map((spec, idx) => {
    const seed = `${accountId}|${utcDay}|${sectorKey}|t${levelTier}|${spec.type}`;
    const h = fnv1aHash(seed);
    const shortHash = h.toString(16).padStart(8, '0').slice(0, 6);
    const bountyId = legacyFormat
      ? `bty_${dayCompact}_c${safeChapter}_t${levelTier}_${spec.type}_${shortHash}`
      : formatCanonicalBountyId(utcDay, safeChapter, spec.type, idx);
    const diffMult = 1 + (safeChapter * 0.14) + ((levelTier - 1) * 0.12);
    const variance = 0.9 + ((h % 25) / 100);
    const bpIndex = (h + idx * 3 + safeChapter) % BOUNTY_BLUEPRINT_POOL.length;
    // -59% (x0.41) blueprint drop chance reduction: 35%-75% -> 14%-31%.
    const blueprintChanceHit = (h % 100) < Math.round((35 + Math.min(40, safeChapter * 4)) * 0.41);
    const blueprintId = blueprintChanceHit ? BOUNTY_BLUEPRINT_POOL[bpIndex] : '';
    const targetCount = computeBountyTargetCount(spec, safeChapter);
    const difficulty = computeBountyDifficulty(safeChapter, levelTier);
    const timeLimitSeconds = BOUNTY_TIME_LIMIT_BY_TYPE[spec.type] || 420;

    const rewards = {
      sovereigns: Math.round(spec.baseSovereigns * diffMult * variance),
      pilotXp: Math.round(spec.basePilotXp * diffMult),
      crystalDust: Math.round(spec.baseCrystalDust * diffMult),
      blueprintId,
    };

    return {
      bountyId,
      type: spec.type,
      kind: spec.type,
      titlePt: spec.titlePt,
      titleEn: spec.titleEn,
      title: spec.titlePt,
      descriptionPt: spec.descriptionPt,
      descriptionEn: spec.descriptionEn,
      description: spec.descriptionPt,
      utcDay,
      sectorKey,
      sectorName,
      planetId,
      pilotLevel: safeLevel,
      levelTier,
      chapterOrder: safeChapter,
      difficulty,
      targetCount,
      progress: 0,
      timeLimitSeconds,
      recommendedPower: Math.round((800 + levelTier * 450 + safeChapter * 300) * (1 + idx * 0.08)),
      rewardSovereigns: rewards.sovereigns,
      rewardPilotXp: rewards.pilotXp,
      rewardCrystalDust: rewards.crystalDust,
      blueprintId: rewards.blueprintId,
      accepted: false,
      completed: false,
      expired: false,
      acceptedAt: '',
      completedAt: '',
      rewards,
    };
  });
}

export function parseBountyIdParams(bountyId) {
  const raw = String(bountyId || '');
  const mc = /^bounty_(\d{8})_ch(\d{1,2})_(corsair_hunt|distress_beacon|convoy_intercept|anomaly_scan)_(\d{1,2})$/.exec(raw);
  if (mc) {
    const d = mc[1];
    const utcDay = `${d.slice(0, 4)}-${d.slice(4, 6)}-${d.slice(6, 8)}`;
    if (!isValidUtcDay(utcDay)) return null;
    const type = mc[3];
    const slotIndex = Number(mc[4]);
    const expectedSlot = BOUNTY_SLOT_BY_TYPE.get(type);
    if (expectedSlot === undefined || slotIndex !== expectedSlot) return null;
    const chapterOrder = Number(mc[2]);
    if (chapterOrder < 0 || chapterOrder > 11) return null;
    return {
      format: 'canonical',
      utcDay,
      chapterOrder,
      type,
      slotIndex,
      levelTier: null,
      hash: null,
    };
  }

  // Retrocompatibilidade com formato legado bty_*
  const ml = /^bty_(\d{8})_c(\d{1,2})_t(\d{1,2})_(corsair_hunt|distress_beacon|convoy_intercept|anomaly_scan)_([0-9a-f]{6})$/.exec(raw);
  if (ml) {
    const d = ml[1];
    const utcDay = `${d.slice(0, 4)}-${d.slice(4, 6)}-${d.slice(6, 8)}`;
    if (!isValidUtcDay(utcDay)) return null;
    const chapterOrder = Number(ml[2]);
    const levelTier = Number(ml[3]);
    if (chapterOrder < 0 || chapterOrder > 11) return null;
    if (levelTier < 1 || levelTier > 12) return null;
    return {
      format: 'legacy',
      utcDay,
      chapterOrder,
      levelTier,
      type: ml[4],
      slotIndex: BOUNTY_SLOT_BY_TYPE.get(ml[4]) ?? 0,
      hash: ml[5],
    };
  }
  return null;
}

function sendJson(res, status, payload) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', ...CORS_HEADERS });
  res.end(JSON.stringify(payload));
}

async function readJsonBody(req) {
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > MAX_BODY_BYTES) {
      const err = new Error('Payload muito grande.');
      err.status = 413;
      throw err;
    }
    chunks.push(chunk);
  }
  const raw = Buffer.concat(chunks).toString('utf8').trim();
  if (!raw) return {};
  const parsed = JSON.parse(raw);
  if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
    const err = new Error('Corpo JSON inválido: esperado objeto.');
    err.status = 400;
    throw err;
  }
  return parsed;
}

export function ensureSpaceMissionsSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS player_cosmic_acts (
      account_id TEXT NOT NULL,
      act_id TEXT NOT NULL,
      act_number INTEGER NOT NULL DEFAULT 0,
      best_player_kills INTEGER NOT NULL DEFAULT 0,
      best_objective_integrity01 REAL NOT NULL DEFAULT 0,
      best_duration_seconds REAL NOT NULL DEFAULT 0,
      clears_count INTEGER NOT NULL DEFAULT 1,
      revealed_planet_id TEXT NOT NULL DEFAULT '',
      first_reward_granted INTEGER NOT NULL DEFAULT 1,
      total_sovereigns_awarded INTEGER NOT NULL DEFAULT 0,
      total_crystal_dust_awarded INTEGER NOT NULL DEFAULT 0,
      first_completed_at TEXT NOT NULL,
      last_completed_at TEXT NOT NULL,
      PRIMARY KEY (account_id, act_id)
    );
    CREATE TABLE IF NOT EXISTS player_space_bounties (
      account_id TEXT NOT NULL,
      bounty_id TEXT NOT NULL,
      bounty_type TEXT NOT NULL,
      utc_day TEXT NOT NULL,
      sector_key TEXT NOT NULL DEFAULT '',
      pilot_level INTEGER NOT NULL DEFAULT 1,
      chapter_order INTEGER NOT NULL DEFAULT 0,
      status TEXT NOT NULL DEFAULT 'active',
      reward_sovereigns INTEGER NOT NULL DEFAULT 0,
      reward_pilot_xp INTEGER NOT NULL DEFAULT 0,
      reward_crystal_dust INTEGER NOT NULL DEFAULT 0,
      reward_blueprint_id TEXT NOT NULL DEFAULT '',
      elapsed_seconds REAL NOT NULL DEFAULT 0,
      reward_granted INTEGER NOT NULL DEFAULT 0,
      accepted_at TEXT NOT NULL,
      completed_at TEXT NOT NULL DEFAULT '',
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, bounty_id)
    );
    CREATE TABLE IF NOT EXISTS player_space_bounty_quotes (
      account_id TEXT NOT NULL,
      utc_day TEXT NOT NULL,
      chapter_order INTEGER NOT NULL DEFAULT 0,
      pilot_level INTEGER NOT NULL DEFAULT 1,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, utc_day, chapter_order)
    );
  `);
}

function serializeBountyRow(row) {
  const spec = BOUNTY_SPEC_BY_TYPE.get(row.bounty_type) || SPACE_BOUNTY_TYPES[0];
  const { safeChapter, sectorName, planetId } = resolveSectorInfo(row.chapter_order);
  const safeLevel = Math.max(1, Math.min(120, Math.floor(Number(row.pilot_level) || 1)));
  const levelTier = Math.max(1, Math.min(12, Math.ceil(safeLevel / 10)));
  const targetCount = computeBountyTargetCount(spec, safeChapter);
  const difficulty = computeBountyDifficulty(safeChapter, levelTier);
  const timeLimitSeconds = BOUNTY_TIME_LIMIT_BY_TYPE[spec.type] || 420;
  const progress = row.status === 'completed' ? targetCount : 0;

  return {
    bountyId: row.bounty_id,
    type: row.bounty_type,
    kind: row.bounty_type,
    titlePt: spec.titlePt,
    titleEn: spec.titleEn,
    title: spec.titlePt,
    descriptionPt: spec.descriptionPt,
    descriptionEn: spec.descriptionEn,
    description: spec.descriptionPt,
    utcDay: row.utc_day,
    sectorKey: row.sector_key,
    sectorName,
    planetId,
    pilotLevel: safeLevel,
    levelTier,
    chapterOrder: safeChapter,
    difficulty,
    targetCount,
    progress,
    timeLimitSeconds,
    status: row.status,
    accepted: row.status === 'active',
    completed: row.status === 'completed',
    expired: row.status === 'expired',
    elapsedSeconds: row.elapsed_seconds,
    rewardGranted: row.reward_granted === 1,
    rewardSovereigns: row.reward_sovereigns,
    rewardPilotXp: row.reward_pilot_xp,
    rewardCrystalDust: row.reward_crystal_dust,
    blueprintId: row.reward_blueprint_id,
    acceptedAt: row.accepted_at || '',
    completedAt: row.completed_at || '',
    rewards: {
      sovereigns: row.reward_sovereigns,
      pilotXp: row.reward_pilot_xp,
      crystalDust: row.reward_crystal_dust,
      blueprintId: row.reward_blueprint_id,
    },
  };
}

export function createSpaceMissionsStore(db, options = {}) {
  ensureSpaceMissionsSchema(db);
  const now = options.now || (() => Date.now());
  const nowIso = () => new Date(now()).toISOString();

  function tableExists(tableName) {
    const row = db.prepare("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = ?").get(tableName);
    return Boolean(row);
  }

  function viewExists(viewName) {
    const row = db.prepare("SELECT 1 FROM sqlite_master WHERE type = 'view' AND name = ?").get(viewName);
    return Boolean(row);
  }

  function hasCompletedCosmicAct(accountId, actId) {
    if (viewExists('v_unified_cosmic_acts')) {
      return Boolean(
        db.prepare('SELECT 1 FROM v_unified_cosmic_acts WHERE account_id = ? AND act_id = ? LIMIT 1').get(accountId, actId),
      );
    }
    if (tableExists('account_cosmic_acts')) {
      return Boolean(
        db.prepare(`
          SELECT 1 FROM player_cosmic_acts WHERE account_id = ? AND act_id = ?
          UNION ALL
          SELECT 1 FROM account_cosmic_acts WHERE account_id = ? AND act_id = ?
          LIMIT 1
        `).get(accountId, actId, accountId, actId),
      );
    }
    return Boolean(
      db.prepare('SELECT 1 FROM player_cosmic_acts WHERE account_id = ? AND act_id = ? LIMIT 1').get(accountId, actId),
    );
  }

  function listUnifiedCosmicActIds(accountId) {
    if (viewExists('v_unified_cosmic_acts')) {
      return db.prepare('SELECT DISTINCT act_id FROM v_unified_cosmic_acts WHERE account_id = ?').all(accountId).map((r) => r.act_id);
    }
    if (tableExists('account_cosmic_acts')) {
      return db.prepare(`
        SELECT act_id FROM player_cosmic_acts WHERE account_id = ?
        UNION
        SELECT act_id FROM account_cosmic_acts WHERE account_id = ?
      `).all(accountId, accountId).map((r) => r.act_id);
    }
    return db.prepare('SELECT act_id FROM player_cosmic_acts WHERE account_id = ?').all(accountId).map((r) => r.act_id);
  }

  function resolveMaxAllowedChapterOrder(accountId) {
    let maxAllowed = 1; // Setor inicial acessível antes do Cap. 1 / Ato I
    try {
      const actIds = listUnifiedCosmicActIds(accountId);
      for (const actId of actIds) {
        const act = ACT_BY_ID.get(actId);
        if (act && Number.isFinite(act.actNumber)) {
          maxAllowed = Math.max(maxAllowed, Math.min(11, act.actNumber + 1));
        }
      }
      if (tableExists('account_story_progress')) {
        const r = db.prepare('SELECT current_chapter_index, chronicles_completed FROM account_story_progress WHERE account_id = ?').get(accountId);
        if (r) {
          if (r.chronicles_completed === 1) return 11;
          if (Number.isFinite(Number(r.current_chapter_index))) {
            maxAllowed = Math.max(maxAllowed, Math.min(11, Math.floor(Number(r.current_chapter_index))));
          }
        }
      }
    } catch {
      return 1;
    }
    return Math.max(0, Math.min(11, maxAllowed));
  }

  function expireStaleBounties(accountId, currentUtcDay = getUtcDayString(now())) {
    const iso = nowIso();
    db.prepare(`
      UPDATE player_space_bounties
      SET status = 'expired', updated_at = ?
      WHERE account_id = ? AND status = 'active' AND utc_day < ?
    `).run(iso, accountId, currentUtcDay);
  }

  function getState(accountId) {
    expireStaleBounties(accountId);
    const actRows = db.prepare('SELECT * FROM player_cosmic_acts WHERE account_id = ? ORDER BY act_number ASC').all(accountId);
    const bountyRows = db.prepare('SELECT * FROM player_space_bounties WHERE account_id = ? ORDER BY accepted_at DESC').all(accountId);

    const activeBounties = bountyRows.filter((r) => r.status === 'active').map(serializeBountyRow);
    const completedBountyIds = bountyRows.filter((r) => r.status === 'completed').map((r) => r.bounty_id);

    return {
      ok: true,
      completedActIds: actRows.map((r) => r.act_id),
      actRecords: actRows.map((r) => ({
        actId: r.act_id,
        actNumber: r.act_number,
        bestPlayerKills: r.best_player_kills,
        playerKills: r.best_player_kills,
        bestObjectiveIntegrity01: r.best_objective_integrity01,
        objectiveIntegrity01: r.best_objective_integrity01,
        bestDurationSeconds: r.best_duration_seconds,
        durationSeconds: r.best_duration_seconds,
        clearsCount: r.clears_count,
        completions: r.clears_count,
        revealedPlanetId: r.revealed_planet_id,
        firstCompletedAt: r.first_completed_at,
        lastCompletedAt: r.last_completed_at,
        completedAt: r.last_completed_at,
      })),
      activeBounties,
      completedBountyIds,
    };
  }

  function completeAct(accountId, body = {}) {
    const tx = db.transaction(() => {
      const act = ACT_BY_ID.get(String(body.actId || '').trim());
      if (!act) {
        return {
          status: 404,
          body: { ok: false, code: 'cosmic_act_not_found', error: 'Ato Cósmico não encontrado no catálogo oficial (I–X).' },
        };
      }

      if (act.prevActId) {
        if (!hasCompletedCosmicAct(accountId, act.prevActId)) {
          return {
            status: 409,
            body: { ok: false, code: 'previous_act_required', error: `Conclua primeiro ${act.prevActId}.` },
          };
        }
      }

      const rawKills = body.playerKills !== undefined ? body.playerKills : body.enemyShipsDestroyed;
      const playerKills = Math.max(0, Math.min(1000, Math.floor(Number(rawKills) || 0)));
      const objectiveIntegrity01 = Math.max(0, Math.min(1, Number.isFinite(Number(body.objectiveIntegrity01)) ? Number(body.objectiveIntegrity01) : 1));
      const durationSeconds = Math.max(0, Math.min(14400, Number(body.durationSeconds) || 0));
      const iso = nowIso();

      const existing = db.prepare('SELECT * FROM player_cosmic_acts WHERE account_id = ? AND act_id = ?').get(accountId, act.actId);
      if (!existing) {
        const rewards = {
          sovereigns: act.rewards.sovereigns,
          metals: act.rewards.metals,
          minerals: act.rewards.minerals,
          organic: act.rewards.organic,
          crystalDust: act.rewards.crystalDust,
          unlockedShipCatalogIds: [...act.rewards.unlockedShipCatalogIds],
        };
        db.prepare(`
          INSERT INTO player_cosmic_acts (
            account_id, act_id, act_number, best_player_kills, best_objective_integrity01,
            best_duration_seconds, clears_count, revealed_planet_id, first_reward_granted,
            total_sovereigns_awarded, total_crystal_dust_awarded, first_completed_at, last_completed_at
          ) VALUES (?, ?, ?, ?, ?, ?, 1, ?, 1, ?, ?, ?, ?)
        `).run(
          accountId,
          act.actId,
          act.actNumber,
          playerKills,
          objectiveIntegrity01,
          durationSeconds,
          act.revealedPlanetId,
          rewards.sovereigns,
          rewards.crystalDust,
          iso,
          iso,
        );

        // Atualiza saldo acumulado no resumo de campanha (mesmo ledger unico, 1 unica vez).
        if (tableExists('account_story_progress')) {
          db.prepare('INSERT OR IGNORE INTO account_story_progress (account_id, updated_at) VALUES (?, ?)').run(accountId, iso);
          db.prepare(`
            UPDATE account_story_progress
            SET crystal_dust_earned_server = crystal_dust_earned_server + ?,
                sovereigns_earned_server = sovereigns_earned_server + ?,
                updated_at = ?
            WHERE account_id = ?
          `).run(rewards.crystalDust, rewards.sovereigns, iso, accountId);
        }

        return {
          status: 200,
          body: {
            ok: true,
            firstTime: true,
            firstClear: true,
            actId: act.actId,
            revealedPlanetId: act.revealedPlanetId,
            revealedBodyId: act.revealedPlanetId,
            rewards: {
              ...rewards,
              gold: rewards.sovereigns,
              dust: rewards.crystalDust,
            },
          },
        };
      }

      // Replay idempotente: atualiza recordes pessoais, mas NÃO duplica recompensas!
      const nextBestKills = Math.max(existing.best_player_kills, playerKills);
      const nextBestIntegrity = Math.max(existing.best_objective_integrity01, objectiveIntegrity01);
      const nextBestDuration = existing.best_duration_seconds > 0 && durationSeconds > 0
        ? Math.min(existing.best_duration_seconds, durationSeconds)
        : Math.max(existing.best_duration_seconds, durationSeconds);

      db.prepare(`
        UPDATE player_cosmic_acts
        SET best_player_kills = ?,
            best_objective_integrity01 = ?,
            best_duration_seconds = ?,
            clears_count = clears_count + 1,
            last_completed_at = ?
        WHERE account_id = ? AND act_id = ?
      `).run(nextBestKills, nextBestIntegrity, nextBestDuration, iso, accountId, act.actId);

      return {
        status: 200,
        body: {
          ok: true,
          firstTime: false,
          firstClear: false,
          actId: act.actId,
          revealedPlanetId: act.revealedPlanetId,
          revealedBodyId: act.revealedPlanetId,
          rewards: { ...zeroRewards(), gold: 0, dust: 0 },
        },
      };
    });
    return tx();
  }

  const MIN_BOUNTY_COMPLETE_SECONDS = 5;
  const MAX_HERO_LEVEL_GRACE = 5;

  function readVerifiedAccountHeroLevel(accountId) {
    let maxLevel = null;
    try {
      if (tableExists('saves')) {
        const r = db.prepare('SELECT MAX(hero_level) AS lvl FROM saves WHERE account_id = ?').get(accountId);
        if (r && Number.isFinite(Number(r.lvl)) && Number(r.lvl) >= 1) {
          maxLevel = Math.max(maxLevel ?? 0, Math.floor(Number(r.lvl)));
        }
      }
      if (tableExists('account_game_profiles')) {
        const r = db.prepare('SELECT MAX(hero_level) AS lvl FROM account_game_profiles WHERE account_id = ?').get(accountId);
        if (r && Number.isFinite(Number(r.lvl)) && Number(r.lvl) >= 1) {
          maxLevel = Math.max(maxLevel ?? 0, Math.floor(Number(r.lvl)));
        }
      }
    } catch {
      return null;
    }
    return maxLevel;
  }

  function readQuotedPilotLevel(accountId, utcDay, chapterOrder) {
    const row = db.prepare(
      'SELECT pilot_level FROM player_space_bounty_quotes WHERE account_id = ? AND utc_day = ? AND chapter_order = ?',
    ).get(accountId, utcDay, chapterOrder);
    return row && Number.isFinite(Number(row.pilot_level)) ? Math.max(1, Math.min(120, Math.floor(Number(row.pilot_level)))) : null;
  }

  function saveQuotedPilotLevel(accountId, utcDay, chapterOrder, pilotLevel) {
    db.prepare(`
      INSERT INTO player_space_bounty_quotes (account_id, utc_day, chapter_order, pilot_level, updated_at)
      VALUES (?, ?, ?, ?, ?)
      ON CONFLICT(account_id, utc_day, chapter_order)
      DO UPDATE SET
        pilot_level = MAX(player_space_bounty_quotes.pilot_level, excluded.pilot_level),
        updated_at = excluded.updated_at
    `).run(accountId, utcDay, chapterOrder, pilotLevel, nowIso());
  }

  function sanitizePilotLevelConservative(accountId, rawLevel, maxFallback = 120) {
    const parsed = Number(rawLevel);
    const requested = Number.isFinite(parsed) && parsed > 0 ? Math.max(1, Math.min(120, Math.floor(parsed))) : 1;
    const verified = readVerifiedAccountHeroLevel(accountId);
    if (verified !== null) {
      return Math.min(requested, Math.max(1, Math.min(120, verified + MAX_HERO_LEVEL_GRACE)));
    }
    return Math.min(requested, Math.max(1, Math.min(120, maxFallback)));
  }

  function listBounties(accountId, query = {}) {
    const utcDay = getUtcDayString(now());
    expireStaleBounties(accountId, utcDay);
    const maxChapter = resolveMaxAllowedChapterOrder(accountId);
    const requestedChapter = Math.max(0, Math.min(11, Math.floor(Number(query.chapterOrder) || 0)));
    const chapterOrder = Math.min(requestedChapter, maxChapter);
    const sanitizedLevel = sanitizePilotLevelConservative(accountId, query.pilotLevel, 120);
    const existingQuote = readQuotedPilotLevel(accountId, utcDay, chapterOrder);
    const verifiedLevel = readVerifiedAccountHeroLevel(accountId);
    const maxQuoteAllowed = verifiedLevel !== null ? Math.max(1, Math.min(120, verifiedLevel + MAX_HERO_LEVEL_GRACE)) : 120;
    const pilotLevel = existingQuote !== null
      ? Math.max(sanitizedLevel, Math.min(existingQuote, maxQuoteAllowed))
      : sanitizedLevel;
    saveQuotedPilotLevel(accountId, utcDay, chapterOrder, pilotLevel);
    const generated = generateDailyBounties({ accountId, utcDay, pilotLevel, chapterOrder });

    const rows = db.prepare('SELECT bounty_id, status, accepted_at, completed_at, elapsed_seconds FROM player_space_bounties WHERE account_id = ?').all(accountId);
    const rowById = new Map(rows.map((r) => [r.bounty_id, r]));

    const bounties = generated.map((b) => {
      const row = rowById.get(b.bountyId);
      const status = row ? row.status : 'available';
      return {
        ...b,
        status,
        progress: status === 'completed' ? b.targetCount : 0,
        accepted: status === 'active',
        completed: status === 'completed',
        expired: status === 'expired',
        elapsedSeconds: row ? row.elapsed_seconds : 0,
        acceptedAt: row ? (row.accepted_at || '') : '',
        completedAt: row ? (row.completed_at || '') : '',
      };
    });

    return {
      ok: true,
      utcDay,
      seedDayKey: utcDay,
      pilotLevel,
      chapterOrder,
      bounties,
    };
  }

  function resolveAuthorizedBounty(accountId, bountyId, requestedPilotLevel = null) {
    const parsed = parseBountyIdParams(bountyId);
    if (!parsed) return null;

    const maxChapter = resolveMaxAllowedChapterOrder(accountId);
    if (parsed.chapterOrder > maxChapter) return null;

    const quotedLevel = readQuotedPilotLevel(accountId, parsed.utcDay, parsed.chapterOrder);
    const verifiedLevel = readVerifiedAccountHeroLevel(accountId);

    if (parsed.format === 'legacy') {
      const legacyCap = verifiedLevel !== null
        ? Math.max(1, Math.min(120, verifiedLevel + MAX_HERO_LEVEL_GRACE))
        : (quotedLevel !== null ? quotedLevel : 1);
      const clampedLegacyLevel = Math.max(1, Math.min(120, Math.min(parsed.levelTier * 10, legacyCap)));
      const pool = generateDailyBounties({
        accountId,
        utcDay: parsed.utcDay,
        pilotLevel: clampedLegacyLevel,
        chapterOrder: parsed.chapterOrder,
        legacyFormat: true,
      });
      return pool.find((b) => b.bountyId === bountyId) || null;
    }

    const verifiedCap = verifiedLevel !== null
      ? Math.max(1, Math.min(120, verifiedLevel + MAX_HERO_LEVEL_GRACE))
      : null;
    const maxAllowedLevel = quotedLevel !== null
      ? (verifiedCap !== null ? Math.min(quotedLevel, verifiedCap) : quotedLevel)
      : (verifiedCap ?? 1);

    const explicitLevel = Number(requestedPilotLevel);
    const pilotLevel = Number.isFinite(explicitLevel) && explicitLevel > 0
      ? Math.max(1, Math.min(maxAllowedLevel, Math.floor(explicitLevel)))
      : (quotedLevel !== null ? Math.min(quotedLevel, maxAllowedLevel) : maxAllowedLevel);

    const pool = generateDailyBounties({
      accountId,
      utcDay: parsed.utcDay,
      pilotLevel,
      chapterOrder: parsed.chapterOrder,
      legacyFormat: false,
    });
    return pool.find((b) => b.bountyId === bountyId) || null;
  }

  function listActiveBounties(accountId) {
    return db.prepare("SELECT * FROM player_space_bounties WHERE account_id = ? AND status = 'active' ORDER BY accepted_at DESC").all(accountId).map(serializeBountyRow);
  }

  function acceptBounty(accountId, body = {}) {
    const bountyId = String(body.bountyId || '').trim();
    const parsed = parseBountyIdParams(bountyId);
    if (!parsed) {
      return {
        status: 404,
        body: { ok: false, code: 'bounty_not_found', error: 'Bounty espacial inválido ou não pertence ao pool desta conta.' },
      };
    }

    const currentUtcDay = getUtcDayString(now());
    expireStaleBounties(accountId, currentUtcDay);

    const existing = db.prepare('SELECT * FROM player_space_bounties WHERE account_id = ? AND bounty_id = ?').get(accountId, bountyId);
    if (existing && existing.status === 'completed') {
      return { status: 409, body: { ok: false, code: 'bounty_already_completed', error: 'Esta bounty já foi concluída.' } };
    }

    if (parsed.utcDay !== currentUtcDay) {
      return {
        status: 409,
        body: { ok: false, code: 'bounty_expired', error: 'Esta bounty não pertence ao dia UTC ativo.' },
      };
    }

    const spec = resolveAuthorizedBounty(accountId, bountyId, body.pilotLevel);
    if (!spec) {
      return {
        status: 404,
        body: { ok: false, code: 'bounty_not_found', error: 'Bounty espacial inválido ou não pertence ao pool desta conta.' },
      };
    }

    if (existing) {
      if (existing.status === 'active') {
        return {
          status: 200,
          body: { ok: true, bountyId, accepted: true, alreadyActive: true, bounty: serializeBountyRow(existing), activeBounties: listActiveBounties(accountId) },
        };
      }
      // Permitir re-aceitar se falhou antes no mesmo dia UTC (reseta accepted_at para validar tempo real)
      const iso = nowIso();
      db.prepare("UPDATE player_space_bounties SET status = 'active', accepted_at = ?, updated_at = ? WHERE account_id = ? AND bounty_id = ?").run(iso, iso, accountId, bountyId);
      const updated = db.prepare('SELECT * FROM player_space_bounties WHERE account_id = ? AND bounty_id = ?').get(accountId, bountyId);
      return {
        status: 200,
        body: { ok: true, bountyId, accepted: true, alreadyActive: false, bounty: serializeBountyRow(updated), activeBounties: listActiveBounties(accountId) },
      };
    }

    const iso = nowIso();
    db.prepare(`
      INSERT INTO player_space_bounties (
        account_id, bounty_id, bounty_type, utc_day, sector_key, pilot_level, chapter_order,
        status, reward_sovereigns, reward_pilot_xp, reward_crystal_dust, reward_blueprint_id,
        elapsed_seconds, reward_granted, accepted_at, completed_at, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?, ?, 0, 0, ?, '', ?)
    `).run(
      accountId,
      spec.bountyId,
      spec.type,
      spec.utcDay,
      spec.sectorKey,
      spec.pilotLevel,
      spec.chapterOrder,
      spec.rewards.sovereigns,
      spec.rewards.pilotXp,
      spec.rewards.crystalDust,
      spec.rewards.blueprintId,
      iso,
      iso,
    );

    const row = db.prepare('SELECT * FROM player_space_bounties WHERE account_id = ? AND bounty_id = ?').get(accountId, bountyId);
    return {
      status: 200,
      body: { ok: true, bountyId, accepted: true, alreadyActive: false, bounty: serializeBountyRow(row), activeBounties: listActiveBounties(accountId) },
    };
  }

  function completeBounty(accountId, body = {}) {
    const tx = db.transaction(() => {
      const bountyId = String(body.bountyId || '').trim();
      const row = db.prepare('SELECT * FROM player_space_bounties WHERE account_id = ? AND bounty_id = ?').get(accountId, bountyId);
      if (!row) {
        return { status: 404, body: { ok: false, code: 'bounty_not_active', error: 'Bounty não está ativa para esta conta.' } };
      }
      if (row.status === 'completed' || row.reward_granted === 1) {
        return { status: 409, body: { ok: false, code: 'bounty_already_completed', alreadyClaimed: true, error: 'Recompensa desta bounty já foi concedida (anti-replay).' } };
      }
      if (row.status !== 'active') {
        return { status: 409, body: { ok: false, code: 'bounty_not_active', error: 'Aceite a bounty novamente antes de concluir.' } };
      }

      const success = Boolean(body.success);
      const nowMs = now();
      const acceptedAtMs = Date.parse(row.accepted_at || '');
      const serverElapsedRaw = Number.isFinite(acceptedAtMs) ? (nowMs - acceptedAtMs) / 1000 : 0;
      const elapsedSeconds = Math.max(0, Math.min(7200, Number(serverElapsedRaw.toFixed(2))));
      const iso = new Date(nowMs).toISOString();

      if (!success) {
        db.prepare(`
          UPDATE player_space_bounties
          SET status = 'failed', elapsed_seconds = ?, completed_at = ?, updated_at = ?
          WHERE account_id = ? AND bounty_id = ?
        `).run(elapsedSeconds, iso, iso, accountId, bountyId);
        return {
          status: 200,
          body: {
            ok: true,
            bountyId,
            success: false,
            firstTime: false,
            alreadyClaimed: false,
            elapsedSeconds,
            rewards: { sovereigns: 0, pilotXp: 0, crystalDust: 0, blueprintId: '' },
          },
        };
      }

      if (serverElapsedRaw < MIN_BOUNTY_COMPLETE_SECONDS) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'bounty_too_fast',
            minElapsedSeconds: MIN_BOUNTY_COMPLETE_SECONDS,
            serverElapsedSeconds: elapsedSeconds,
            error: `Tempo mínimo real de missão espacial não atingido (${elapsedSeconds}s < ${MIN_BOUNTY_COMPLETE_SECONDS}s).`,
          },
        };
      }

      db.prepare(`
        UPDATE player_space_bounties
        SET status = 'completed', reward_granted = 1, elapsed_seconds = ?, completed_at = ?, updated_at = ?
        WHERE account_id = ? AND bounty_id = ?
      `).run(elapsedSeconds, iso, iso, accountId, bountyId);

      // Atualiza ledger único de campanha ao concluir bounty espacial.
      if (tableExists('account_story_progress')) {
        db.prepare('INSERT OR IGNORE INTO account_story_progress (account_id, updated_at) VALUES (?, ?)').run(accountId, iso);
        db.prepare(`
          UPDATE account_story_progress
          SET crystal_dust_earned_server = crystal_dust_earned_server + ?,
              sovereigns_earned_server = sovereigns_earned_server + ?,
              updated_at = ?
          WHERE account_id = ?
        `).run(row.reward_crystal_dust, row.reward_sovereigns, iso, accountId);
      }

      return {
        status: 200,
        body: {
          ok: true,
          bountyId,
          success: true,
          firstTime: true,
          alreadyClaimed: false,
          elapsedSeconds,
          rewards: {
            sovereigns: row.reward_sovereigns,
            pilotXp: row.reward_pilot_xp,
            crystalDust: row.reward_crystal_dust,
            blueprintId: row.reward_blueprint_id,
          },
        },
      };
    });
    return tx();
  }

  return {
    getState,
    completeAct,
    listBounties,
    acceptBounty,
    completeBounty,
  };
}

export function createSpaceMissionsHttpHandler(accountStore, spaceStore, options = {}) {
  const limiter = options.limiter || createRateLimiter();

  return async function handleSpaceMissionsHttp(req, res, pathname, url) {
    if (!pathname.startsWith('/api/space')) return false;

    const mAuth = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
    const auth = mAuth ? accountStore.authenticate(mAuth[1]) : null;
    if (!auth) {
      sendJson(res, 401, { ok: false, code: 'unauthorized', error: 'Autenticação Bearer obrigatória.' });
      return true;
    }
    const rl = limiter.hit(`space:${auth.account.id}`, 120, 10_000);
    if (!rl.allowed) {
      sendJson(res, 429, { ok: false, code: 'rate_limited', error: 'Muitas requisições espaciais. Aguarde.' });
      return true;
    }

    try {
      const accountId = auth.account.id;
      if (req.method === 'GET' && pathname === '/api/space/state') {
        const requestedAccountId = url?.searchParams?.get('accountId');
        if (requestedAccountId && requestedAccountId !== accountId) {
          sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
          return true;
        }
        sendJson(res, 200, spaceStore.getState(accountId));
        return true;
      }

      if (req.method === 'GET' && pathname === '/api/space/bounties') {
        const requestedAccountId = url?.searchParams?.get('accountId');
        if (requestedAccountId && requestedAccountId !== accountId) {
          sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
          return true;
        }
        const pilotLevel = url?.searchParams?.get('pilotLevel');
        const chapterOrder = url?.searchParams?.get('chapterOrder');
        sendJson(res, 200, spaceStore.listBounties(accountId, { pilotLevel, chapterOrder }));
        return true;
      }

      const rawBody = req.method === 'POST' ? await readJsonBody(req) : {};
      const body = rawBody && typeof rawBody === 'object' && !Array.isArray(rawBody) ? rawBody : {};
      if (body.accountId && String(body.accountId) !== accountId) {
        sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
        return true;
      }

      let out = null;
      if (req.method === 'POST' && pathname === '/api/space/act/complete') {
        out = spaceStore.completeAct(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/space/bounties/accept') {
        out = spaceStore.acceptBounty(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/space/bounties/complete') {
        out = spaceStore.completeBounty(accountId, body);
      }

      if (out) {
        sendJson(res, out.status, out.body);
        return true;
      }
      sendJson(res, 404, { ok: false, error: 'Rota espacial não encontrada.' });
      return true;
    } catch (err) {
      sendJson(res, err.status || 400, { ok: false, error: err.message });
      return true;
    }
  };
}
