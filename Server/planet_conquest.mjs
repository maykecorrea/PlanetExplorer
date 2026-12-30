// =============================================================================
// Planet Discover — Backend Autoritativo de Conquista Planetária & Colônias
// SQLite WAL + Bearer Auth + Validação de Órbita/Nível + Anti-Replay de Tributos
// Espelho de Game/Assets/Scripts/Core/Cosmos/PlanetConquestSystem.cs
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';

const MAX_BODY_BYTES = 32 * 1024;
export const PRODUCTION_CYCLE_SECONDS = 60;
export const MAX_ACCUMULATED_CYCLES = 12;
export const MAX_COLONY_LEVEL = 5;
export const MIN_COLONY_LEVEL_FOR_SIEGE = 2;
export const SIEGE_TRIBUTE_MULTIPLIER = 0.5;
export const MIN_BATTLE_DURATION_SECONDS = 5;
export const MIN_DEFEAT_REWARD_SECONDS = 15;
export const DEFEAT_REWARD_COOLDOWN_MS = 30 * 1000;
export const BATTLE_NONCE_TTL_MS = 2 * 60 * 60 * 1000;
const MAX_PENDING_BATTLES = 5000;
export const OPEN_WORLD_HALF_TILES = 312; // 625 * 1.60m = 1000m (espelha PlanetSurfaceGenerator.OpenWorldHalfTiles)
export const REPEAT_WIN_REWARD_MULTIPLIER = 0.25;
export const REPEAT_WIN_REWARD_CAP = Object.freeze({
  sovereigns: 450,
  metals: 12,
  minerals: 10,
  organic: 8,
  crystalDust: 35,
});
export const MAX_HERO_LEVEL_GRACE = 5;
export const CHAPTER_01_ORIGIN_PLANET_ID = 'planet_khardun';
export const RECOMMENDED_FIRST_BASE_PLANET_ID = 'planet_terra_verde';

export const CONQUEST_STAGE = Object.freeze({
  Unexplored: 0,
  OrbitalContested: 1,
  ReadyForMothershipLanding: 3,
  Conquered: 4,
  GroundConquestBattle: 5,
});

// Catálogo oficial espelhando StarGalaxySystem.cs (11 planetas)
export const PLANET_CONQUEST_CATALOG = Object.freeze([
  Object.freeze({
    planetId: 'planet_terra_verde',
    name: 'Terra Nova',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 1,
    availableResources: Object.freeze(['organic']),
    defaultOrbitCleared: false, // Exige limpeza orbital explícita (ou orbitCleared: true após vitória orbital)
    isRecommendedFirstBase: true,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_oceania',
    name: 'Oceania Prime',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 12,
    availableResources: Object.freeze(['minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_cristal',
    name: 'Aetherion',
    rarity: 'Rare',
    dangerLevel: 2,
    requiredMinLevel: 25,
    availableResources: Object.freeze(['minerals', 'metals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_vulcan',
    name: 'Pyros IV',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 42,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_duna',
    name: 'Kharak Duna / Miragem',
    rarity: 'Legendary',
    dangerLevel: 3,
    requiredMinLevel: 54,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_khardun',
    name: 'Khar-Dûn (Cap. I)',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 1,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: true,
  }),
  Object.freeze({
    planetId: 'planet_ferrum',
    name: 'Ferrum-IX (Cap. III)',
    rarity: 'Rare',
    dangerLevel: 2,
    requiredMinLevel: 22,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_vyr',
    name: 'Selva de Vyr (Cap. VI)',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 65,
    availableResources: Object.freeze(['organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_fenda',
    name: 'Fenda dos Destroços (Cap. VII)',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 75,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_eclipse',
    name: 'Santuário do Eclipse (Cap. VIII)',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 85,
    availableResources: Object.freeze(['minerals', 'metals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  Object.freeze({
    planetId: 'planet_anu_core',
    name: 'Coração de ANU (Endgame)',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 92,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
  }),
  // 5 Planetas Secretos Dedicados (espelhando SecretPlanetSceneCatalog.cs & StarGalaxySystem.cs)
  Object.freeze({
    planetId: 'planet_secret_aether',
    name: 'Santuário do Éter',
    biome: 'Crystalline',
    rarity: 'Legendary',
    dangerLevel: 4,
    // Paridade com SecretPlanetBiomeRegistry.cs:87 (desbloqueado por 5/5 pedaços do Mapa Cósmico)
    requiredMinLevel: 1,
    availableResources: Object.freeze(['minerals', 'metals', 'organic']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_14',
    name: 'Orbe de Obsidiana',
    biome: 'Volcanic',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 45,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_17',
    name: 'Nébula Draconis',
    biome: 'Volcanic',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 68,
    availableResources: Object.freeze(['metals', 'minerals', 'organic']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_19',
    name: 'Forja de Éter',
    biome: 'Volcanic',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 72,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_25',
    name: 'Trono das Estrelas',
    biome: 'Crystalline',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 88,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true,
  }),
  // 11 Mundos Cosmos Extras restantes (espelhando SquadPlanetTheaterCatalog.cs:704-718 — total 26 conquistáveis)
  Object.freeze({
    planetId: 'cosmos_planet_12',
    name: 'Vespera Prime',
    biome: 'Temperate',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 10,
    availableResources: Object.freeze(['organic']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_13',
    name: 'Kaelor Abissal',
    biome: 'Oceanic',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 40,
    availableResources: Object.freeze(['minerals', 'organic']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_15',
    name: 'Zefíria IV',
    biome: 'Temperate',
    rarity: 'Rare',
    dangerLevel: 2,
    requiredMinLevel: 25,
    availableResources: Object.freeze(['organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_16',
    name: 'Cinturão de Ágata',
    biome: 'Crystalline',
    rarity: 'Common',
    dangerLevel: 2,
    requiredMinLevel: 20,
    availableResources: Object.freeze(['minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_18',
    name: 'Tálassa Gelada',
    biome: 'Oceanic',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 48,
    availableResources: Object.freeze(['minerals', 'organic']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_20',
    name: 'Santuário de Jade',
    biome: 'Temperate',
    rarity: 'Rare',
    dangerLevel: 2,
    requiredMinLevel: 30,
    availableResources: Object.freeze(['organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_21',
    name: 'Escarpa Carmesim',
    biome: 'Arid',
    rarity: 'Common',
    dangerLevel: 2,
    requiredMinLevel: 22,
    availableResources: Object.freeze(['metals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_22',
    name: 'Aurelia Nova',
    biome: 'Crystalline',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 52,
    availableResources: Object.freeze(['minerals', 'metals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_23',
    name: 'Bastião de Quartzo',
    biome: 'Crystalline',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 56,
    availableResources: Object.freeze(['minerals', 'metals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_24',
    name: 'Horizonte Cinza',
    biome: 'Arid',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 78,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_jupiter',
    name: 'Júpiter Titã',
    biome: 'Oceanic',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 90,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: false,
  }),
]);

const PLANET_BY_ID = new Map(PLANET_CONQUEST_CATALOG.map((p) => [p.planetId, p]));

export function getConquestPlanetDef(planetId) {
  if (!planetId) return null;
  return PLANET_BY_ID.get(String(planetId).trim().toLowerCase()) || null;
}

export function getRarityMultiplier(rarity) {
  if (rarity === 'Legendary') return 3;
  if (rarity === 'Rare') return 2;
  return 1;
}

export function computeCycleYield(planet, colonyLevel) {
  const lv = Math.max(1, Math.min(MAX_COLONY_LEVEL, Math.floor(Number(colonyLevel) || 1)));
  const rarityMult = getRarityMultiplier(planet?.rarity);
  const sovereigns = (35 + rarityMult * 20) * lv;
  let metals = 0;
  let minerals = 0;
  let organic = 0;

  const resources = planet?.availableResources || [];
  if (resources.length > 0) {
    for (const r of resources) {
      if (r === 'metals') metals += (3 + rarityMult) * lv;
      else if (r === 'minerals') minerals += (3 + rarityMult) * lv;
      else if (r === 'organic') organic += (3 + rarityMult) * lv;
    }
  } else {
    organic = 3 * lv;
  }

  if (planet?.planetId === RECOMMENDED_FIRST_BASE_PLANET_ID) {
    metals = Math.max(metals, 2 * lv);
    minerals = Math.max(minerals, 2 * lv);
  }

  return { sovereigns, metals, minerals, organic };
}

export function computeColonyUpgradeCost(currentLevel) {
  const lv = Math.max(1, Math.floor(Number(currentLevel) || 1));
  return {
    sovereigns: 380 * lv,
    metals: 14 * lv,
    minerals: 10 * lv,
    organic: 0,
  };
}

export function computeFoundingReward(planet, isFirstBase) {
  const rarityBonus = getRarityMultiplier(planet?.rarity);
  const danger = Math.max(1, Number(planet?.dangerLevel) || 1);
  return {
    planetId: planet.planetId,
    planetName: planet.name,
    isFirstBase: Boolean(isFirstBase),
    sovereigns: (isFirstBase ? 500 : 350) + rarityBonus * 220 + danger * 90,
    metals: 16 + rarityBonus * 10,
    minerals: 14 + rarityBonus * 8,
    organic: 12 + rarityBonus * 8,
    crystalDust: 45 + rarityBonus * 30,
  };
}

// Formula unica oficial de recompensas de batalha RTS (Conquista Planetaria).
// Espelhada 1:1 em PlanetConquestManager.ComputeBattleRewards (PlanetConquestSystem.cs),
// GameSession.CompletePlanetaryConquestBattle e SquadBattleSim.BuildMatchReport.
export function computeBattleRewards(planet, won, stats = {}) {
  const rarityMult = getRarityMultiplier(planet?.rarity);
  const danger = Math.max(1, Number(planet?.dangerLevel) || 1);
  const creepsKilled = Math.max(0, Math.min(500, Math.floor(Number(stats.creepsKilled) || 0)));
  const relaysCaptured = Math.max(0, Math.min(20, Math.floor(Number(stats.relaysCaptured) || 0)));
  const generalsDefeated = Math.max(0, Math.min(10, Math.floor(Number(stats.generalsDefeated) || 0)));
  const troopsTrained = Math.max(0, Math.min(200, Math.floor(Number(stats.troopsTrained) || 0)));

  if (!won) {
    return {
      sovereigns: 40 * danger + Math.min(60, Math.floor(creepsKilled / 2)),
      metals: 2,
      minerals: 2,
      organic: 1,
      crystalDust: 5,
    };
  }

  return {
    sovereigns: 180 * rarityMult + 120 * danger + Math.min(200, creepsKilled) * 4 + relaysCaptured * 35 + generalsDefeated * 120,
    metals: 10 + rarityMult * 6 + Math.floor(creepsKilled / 8) + generalsDefeated * 4,
    minerals: 8 + rarityMult * 5 + relaysCaptured * 3 + generalsDefeated * 3,
    organic: 6 + rarityMult * 4 + Math.floor(troopsTrained / 10),
    crystalDust: 25 + rarityMult * 20 + danger * 10 + generalsDefeated * 25,
  };
}

export function computeSiegeVictoryRewards(planet, colonyLevel, siegeStrength = 1) {
  const lv = Math.max(1, Math.min(MAX_COLONY_LEVEL, Math.floor(Number(colonyLevel) || 1)));
  return {
    sovereigns: 260 + lv * 140,
    crystalDust: 35 + lv * 20,
    metals: 6 + lv * 4,
    minerals: 6 + lv * 4,
    organic: 4 + lv * 3,
  };
}

export function computeGalacticBonuses(conqueredRows) {
  let totalConquered = 0;
  let totalColonyLevels = 0;
  let conqueredCommon = 0;
  let conqueredRare = 0;
  let conqueredLegendary = 0;

  for (const row of conqueredRows) {
    totalConquered++;
    const lv = Math.max(1, Math.min(MAX_COLONY_LEVEL, row.colony_level || 1));
    totalColonyLevels += lv;
    const def = getConquestPlanetDef(row.planet_id);
    if (def?.rarity === 'Legendary') conqueredLegendary++;
    else if (def?.rarity === 'Rare') conqueredRare++;
    else conqueredCommon++;
  }

  // Fórmulas oficiais espelhando PlanetConquestSystem.cs:625-639
  const passiveProductionBonusPct = totalConquered * 4;
  const passiveProductionMultiplier = 1 + totalConquered * 0.04;
  const warpFuelDiscountPct = Math.min(25, totalConquered * 5);
  const warpFuelCostMultiplier = Math.max(0.75, 1 - warpFuelDiscountPct / 100);
  const initialRtsSupplyBonus = totalConquered * 2;

  // Aliases legados preservados para compatibilidade
  const xpBonusPercent = Math.min(50, totalConquered * 4 + totalColonyLevels);
  const tributeBonusPercent = Math.min(100, totalConquered * 5 + conqueredRare * 8 + conqueredLegendary * 15);
  const attackBonusPercent = Math.min(35, totalConquered * 2 + conqueredLegendary * 5);
  const miningBonusPercent = Math.min(60, totalConquered * 4 + totalColonyLevels * 2);
  const fleetPowerBonusPercent = Math.min(40, totalConquered * 3 + conqueredLegendary * 4);

  return {
    totalConquered,
    conqueredColonyCount: totalConquered,
    totalColonyLevels,
    conqueredCommon,
    conqueredRare,
    conqueredLegendary,
    passiveProductionBonusPct,
    passiveProductionMultiplier,
    warpFuelDiscountPct,
    warpFuelCostMultiplier,
    initialRtsSupplyBonus,
    xpBonusPercent,
    tributeBonusPercent,
    attackBonusPercent,
    miningBonusPercent,
    fleetPowerBonusPercent,
    atkPercent: attackBonusPercent,
    defPercent: 0,
    magPercent: 0,
    hpPercent: 0,
    xpPercent: xpBonusPercent,
    goldPercent: tributeBonusPercent,
    dustPercent: 0,
    miningPercent: miningBonusPercent,
    summary: totalConquered > 0
      ? `Colônias: ${totalConquered} | +${passiveProductionBonusPct}% Prod | -${warpFuelDiscountPct}% Warp | +${initialRtsSupplyBonus} Supply`
      : 'Nenhuma colônia ativa.',
  };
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
  return JSON.parse(raw);
}

function parseTileCoord(raw, fallback) {
  if (raw === undefined) {
    return {
      ok: true,
      value: Math.max(-OPEN_WORLD_HALF_TILES, Math.min(OPEN_WORLD_HALF_TILES, Math.trunc(Number(fallback) || 0))),
    };
  }
  if (raw === null || typeof raw === 'boolean') return { ok: false };
  if (typeof raw === 'string' && raw.trim() === '') return { ok: false };
  if (typeof raw !== 'number' && typeof raw !== 'string') return { ok: false };
  const num = Number(raw);
  if (!Number.isFinite(num)) return { ok: false };
  return {
    ok: true,
    value: Math.max(-OPEN_WORLD_HALF_TILES, Math.min(OPEN_WORLD_HALF_TILES, Math.trunc(num))),
  };
}

function scaleRepeatVictoryRewards(full) {
  return {
    sovereigns: Math.min(REPEAT_WIN_REWARD_CAP.sovereigns, Math.max(0, Math.round(full.sovereigns * REPEAT_WIN_REWARD_MULTIPLIER))),
    metals: Math.min(REPEAT_WIN_REWARD_CAP.metals, Math.max(0, Math.round(full.metals * REPEAT_WIN_REWARD_MULTIPLIER))),
    minerals: Math.min(REPEAT_WIN_REWARD_CAP.minerals, Math.max(0, Math.round(full.minerals * REPEAT_WIN_REWARD_MULTIPLIER))),
    organic: Math.min(REPEAT_WIN_REWARD_CAP.organic, Math.max(0, Math.round(full.organic * REPEAT_WIN_REWARD_MULTIPLIER))),
    crystalDust: Math.min(REPEAT_WIN_REWARD_CAP.crystalDust, Math.max(0, Math.round(full.crystalDust * REPEAT_WIN_REWARD_MULTIPLIER))),
  };
}

function zeroBattleRewards() {
  return { sovereigns: 0, metals: 0, minerals: 0, organic: 0, crystalDust: 0 };
}

export function ensurePlanetConquestSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS player_planet_conquests (
      account_id TEXT NOT NULL,
      planet_id TEXT NOT NULL,
      stage INTEGER NOT NULL DEFAULT 0,
      orbit_cleared INTEGER NOT NULL DEFAULT 0,
      ground_battle_won INTEGER NOT NULL DEFAULT 0,
      ground_battles_won_count INTEGER NOT NULL DEFAULT 0,
      mothership_landed INTEGER NOT NULL DEFAULT 0,
      landing_tile_x INTEGER NOT NULL DEFAULT 9,
      landing_tile_z INTEGER NOT NULL DEFAULT -2,
      conquered_order INTEGER NOT NULL DEFAULT 0,
      conquered_timestamp_iso TEXT NOT NULL DEFAULT '',
      colony_level INTEGER NOT NULL DEFAULT 1,
      production_last_collected_ms INTEGER NOT NULL DEFAULT 0,
      accumulated_sovereigns INTEGER NOT NULL DEFAULT 0,
      accumulated_metals INTEGER NOT NULL DEFAULT 0,
      accumulated_minerals INTEGER NOT NULL DEFAULT 0,
      accumulated_organic INTEGER NOT NULL DEFAULT 0,
      siege_active INTEGER NOT NULL DEFAULT 0,
      siege_strength INTEGER NOT NULL DEFAULT 0,
      siege_started_at_iso TEXT NOT NULL DEFAULT '',
      siege_expires_at_iso TEXT NOT NULL DEFAULT '',
      siege_last_resolved_at_iso TEXT NOT NULL DEFAULT '',
      total_battles_fought INTEGER NOT NULL DEFAULT 0,
      total_creeps_killed INTEGER NOT NULL DEFAULT 0,
      total_generals_defeated INTEGER NOT NULL DEFAULT 0,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, planet_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE INDEX IF NOT EXISTS idx_planet_conquests_acc_stage ON player_planet_conquests(account_id, stage);
  `);
}

function serializeRecord(row, nowMs, galacticMult = 1) {
  const planet = getConquestPlanetDef(row.planet_id);
  const isConquered = row.stage === CONQUEST_STAGE.Conquered;
  const elapsedPreview = isConquered
    ? computePendingYieldFromRow(row, planet, nowMs, galacticMult)
    : { sovereigns: 0, metals: 0, minerals: 0, organic: 0, cycles: 0 };
  const accSov = row.accumulated_sovereigns + elapsedPreview.sovereigns;
  const accMet = row.accumulated_metals + elapsedPreview.metals;
  const accMin = row.accumulated_minerals + elapsedPreview.minerals;
  const accOrg = row.accumulated_organic + elapsedPreview.organic;
  const lastCollectedAt = row.production_last_collected_ms ? new Date(row.production_last_collected_ms).toISOString() : '';

  return {
    planetId: row.planet_id,
    planetName: planet?.name || row.planet_id,
    rarity: planet?.rarity || 'Common',
    dangerLevel: planet?.dangerLevel || 1,
    requiredMinLevel: planet?.requiredMinLevel || 1,
    stage: row.stage,
    orbitCleared: row.orbit_cleared === 1,
    groundBattleWon: row.ground_battle_won === 1,
    groundBattlesWonCount: row.ground_battles_won_count,
    mothershipLanded: row.mothership_landed === 1,
    landingTileX: row.landing_tile_x,
    landingTileZ: row.landing_tile_z,
    conqueredOrder: row.conquered_order,
    conqueredTimestampIso: row.conquered_timestamp_iso,
    colonyLevel: row.colony_level,
    productionLastCollectedMs: row.production_last_collected_ms,
    lastCollectedAtMs: row.production_last_collected_ms,
    lastCollectedAt,
    accumulatedSovereigns: accSov,
    accumulatedMetals: accMet,
    accumulatedMinerals: accMin,
    accumulatedOrganic: accOrg,
    pendingSovereigns: accSov,
    pendingMetals: accMet,
    pendingMinerals: accMin,
    pendingOrganic: accOrg,
    pendingCycles: elapsedPreview.cycles,
    siegeActive: row.siege_active === 1,
    siegeStrength: row.siege_strength,
    siegeStartedAtIso: row.siege_started_at_iso,
    siegeExpiresAtIso: row.siege_expires_at_iso,
    totalBattlesFought: row.total_battles_fought,
    totalCreepsKilled: row.total_creeps_killed,
    totalGeneralsDefeated: row.total_generals_defeated,
    updatedAt: row.updated_at,
  };
}

function computePendingYieldFromRow(row, planet, nowMs, galacticMult = 1) {
  if (!row || row.stage !== CONQUEST_STAGE.Conquered || !row.production_last_collected_ms) {
    return { sovereigns: 0, metals: 0, minerals: 0, organic: 0, cycles: 0, capped: false };
  }
  const elapsedMs = Math.max(0, nowMs - row.production_last_collected_ms);
  const rawCycles = Math.floor(elapsedMs / (PRODUCTION_CYCLE_SECONDS * 1000));
  if (rawCycles <= 0) {
    return { sovereigns: 0, metals: 0, minerals: 0, organic: 0, cycles: 0, capped: false };
  }
  const capped = rawCycles > MAX_ACCUMULATED_CYCLES;
  const cycles = Math.min(MAX_ACCUMULATED_CYCLES, rawCycles);
  const perCycle = computeCycleYield(planet, row.colony_level);
  const safeGalacticMult = Number.isFinite(galacticMult) && galacticMult > 0 ? galacticMult : 1;
  const siegeMult = row.siege_active === 1 ? SIEGE_TRIBUTE_MULTIPLIER : 1;
  const mult = safeGalacticMult * siegeMult;
  const scaleCycle = (val) => (val > 0 ? Math.max(1, Math.round(val * mult)) : 0);
  const sov = scaleCycle(perCycle.sovereigns);
  const met = scaleCycle(perCycle.metals);
  const min = scaleCycle(perCycle.minerals);
  const org = scaleCycle(perCycle.organic);
  const sovCap = Math.max(sov, Math.round(perCycle.sovereigns * safeGalacticMult)) * MAX_ACCUMULATED_CYCLES;
  const metCap = Math.max(20, Math.round(perCycle.metals * safeGalacticMult) * MAX_ACCUMULATED_CYCLES);
  const minCap = Math.max(20, Math.round(perCycle.minerals * safeGalacticMult) * MAX_ACCUMULATED_CYCLES);
  const orgCap = Math.max(20, Math.round(perCycle.organic * safeGalacticMult) * MAX_ACCUMULATED_CYCLES);
  return {
    sovereigns: Math.min(sovCap, sov * cycles),
    metals: Math.min(metCap, met * cycles),
    minerals: Math.min(minCap, min * cycles),
    organic: Math.min(orgCap, org * cycles),
    cycles,
    capped,
  };
}

export function createPlanetConquestStore(db, options = {}) {
  ensurePlanetConquestSchema(db);
  const now = options.now || (() => Date.now());
  const nowIso = () => new Date(now()).toISOString();
  const pendingBattles = new Map();
  const lastDefeatRewardAtMs = new Map();

  function prunePendingBattles(nowMs) {
    for (const [id, entry] of pendingBattles) {
      if (nowMs - entry.startedAtMs > BATTLE_NONCE_TTL_MS) {
        pendingBattles.delete(id);
      }
    }
    while (pendingBattles.size > MAX_PENDING_BATTLES) {
      const oldestKey = pendingBattles.keys().next().value;
      if (oldestKey === undefined) break;
      pendingBattles.delete(oldestKey);
    }
  }

  function pruneDefeatCooldowns(nowMs) {
    if (lastDefeatRewardAtMs.size <= MAX_PENDING_BATTLES) return;
    for (const [key, ts] of lastDefeatRewardAtMs) {
      if (nowMs - ts > DEFEAT_REWARD_COOLDOWN_MS) {
        lastDefeatRewardAtMs.delete(key);
      }
    }
  }

  function clearExpiredSieges(accountId, nowMs) {
    const activeRows = db.prepare(
      'SELECT planet_id, siege_expires_at_iso FROM player_planet_conquests WHERE account_id = ? AND siege_active = 1',
    ).all(accountId);
    const expiredPlanetIds = [];
    if (activeRows.length === 0) return expiredPlanetIds;
    const clearStmt = db.prepare(`
      UPDATE player_planet_conquests
      SET siege_active = 0,
          siege_strength = 0,
          updated_at = ?
      WHERE account_id = ? AND planet_id = ?
    `);
    const iso = new Date(nowMs).toISOString();
    for (const r of activeRows) {
      if (!r.siege_expires_at_iso) continue;
      const expMs = Date.parse(r.siege_expires_at_iso);
      if (Number.isFinite(expMs) && nowMs >= expMs) {
        clearStmt.run(iso, accountId, r.planet_id);
        expiredPlanetIds.push(r.planet_id);
      }
    }
    return expiredPlanetIds;
  }

  function getAccountGalacticMult(accountId) {
    const conqueredRows = db.prepare(
      'SELECT planet_id, colony_level FROM player_planet_conquests WHERE account_id = ? AND stage = ?',
    ).all(accountId, CONQUEST_STAGE.Conquered);
    return computeGalacticBonuses(conqueredRows).passiveProductionMultiplier;
  }

  function getOrCreateRow(accountId, planetId) {
    const def = getConquestPlanetDef(planetId);
    if (!def) return null;
    let row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    if (!row) {
      const initialStage = def.isOrigin
        ? CONQUEST_STAGE.Unexplored
        : (def.defaultOrbitCleared ? CONQUEST_STAGE.ReadyForMothershipLanding : CONQUEST_STAGE.OrbitalContested);
      db.prepare(`
        INSERT INTO player_planet_conquests (
          account_id, planet_id, stage, orbit_cleared, ground_battle_won, colony_level, updated_at
        ) VALUES (?, ?, ?, ?, 0, 1, ?)
      `).run(accountId, def.planetId, initialStage, def.defaultOrbitCleared ? 1 : 0, nowIso());
      row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    }
    return row;
  }

  function hydrateState(accountId, nowMs = now()) {
    const rows = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? ORDER BY conquered_order ASC, planet_id ASC').all(accountId);
    const conqueredRows = rows.filter((r) => r.stage === CONQUEST_STAGE.Conquered);
    const galacticBonuses = computeGalacticBonuses(conqueredRows);
    const galacticMult = galacticBonuses.passiveProductionMultiplier;
    const firstBaseRow = conqueredRows.find((r) => r.conquered_order === 1) || conqueredRows[0] || null;
    const records = rows.map((r) => serializeRecord(r, nowMs, galacticMult));
    const activeSieges = records
      .filter((r) => r.siegeActive)
      .map((r) => {
        const def = getConquestPlanetDef(r.planetId);
        const estRewards = computeSiegeVictoryRewards(def, r.colonyLevel, r.siegeStrength);
        return {
          planetId: r.planetId,
          planetName: r.planetName,
          siegeId: `siege_${r.planetId}`,
          active: true,
          colonyLevel: r.colonyLevel,
          siegeStrength: r.siegeStrength,
          enemyPower: Math.max(1000, r.siegeStrength * 1200 + r.colonyLevel * 400),
          startedAtIso: r.siegeStartedAtIso,
          expiresAtIso: r.siegeExpiresAtIso,
          startedAt: r.siegeStartedAtIso,
          expiresAt: r.siegeExpiresAtIso,
          rewardSovereigns: estRewards.sovereigns,
          rewardCrystalDust: estRewards.crystalDust,
          rewardMetals: estRewards.metals,
          rewardMinerals: estRewards.minerals,
          rewardOrganic: estRewards.organic,
        };
      });

    return {
      firstBasePlanetId: firstBaseRow ? firstBaseRow.planetId || firstBaseRow.planet_id : '',
      totalConquered: conqueredRows.length,
      galacticBonuses,
      records,
      activeSieges,
    };
  }

  function getState(accountId) {
    const nowMs = now();
    const expiredPlanetIds = clearExpiredSieges(accountId, nowMs);
    return {
      ok: true,
      siegeExpired: expiredPlanetIds.length > 0,
      expiredSiegePlanetIds: expiredPlanetIds,
      state: hydrateState(accountId, nowMs),
    };
  }

  function tableExists(tableName) {
    const row = db.prepare("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = ?").get(tableName);
    return Boolean(row);
  }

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

  function resolveEffectiveHeroLevel(accountId, rawLevel) {
    const parsed = Number(rawLevel);
    const requested = Number.isFinite(parsed) && parsed > 0 ? Math.max(1, Math.min(120, Math.floor(parsed))) : 1;
    const verified = readVerifiedAccountHeroLevel(accountId);
    if (verified !== null) {
      return Math.min(requested, Math.max(1, Math.min(120, verified + MAX_HERO_LEVEL_GRACE)));
    }
    return requested;
  }

  function clearOrbit(accountId, planetIdOrBody) {
    const isObj = typeof planetIdOrBody === 'object' && planetIdOrBody !== null;
    const rawPlanetId = isObj ? planetIdOrBody.planetId : planetIdOrBody;
    const def = getConquestPlanetDef(rawPlanetId);
    if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado.' } };
    if (isObj && planetIdOrBody.heroLevel !== undefined && planetIdOrBody.heroLevel !== null) {
      const heroLevel = resolveEffectiveHeroLevel(accountId, planetIdOrBody.heroLevel);
      if (heroLevel < def.requiredMinLevel) {
        return {
          status: 403,
          body: {
            ok: false,
            code: 'level_required',
            error: `${def.name} exige Herói Nível ${def.requiredMinLevel} (atual: Nv. ${heroLevel}).`,
            requiredMinLevel: def.requiredMinLevel,
          },
        };
      }
    }
    const row = getOrCreateRow(accountId, def.planetId);
    const nextStage = row.stage === CONQUEST_STAGE.Conquered ? CONQUEST_STAGE.Conquered : CONQUEST_STAGE.ReadyForMothershipLanding;
    const nowMs = now();
    db.prepare(`
      UPDATE player_planet_conquests
      SET orbit_cleared = 1, stage = ?, updated_at = ?
      WHERE account_id = ? AND planet_id = ?
    `).run(nextStage, new Date(nowMs).toISOString(), accountId, def.planetId);
    const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    const galacticMult = getAccountGalacticMult(accountId);
    return { status: 200, body: { ok: true, planetId: def.planetId, orbitCleared: true, stage: nextStage, record: serializeRecord(updatedRow, nowMs, galacticMult), state: hydrateState(accountId) } };
  }

  function startBattle(accountId, body = {}) {
    const def = getConquestPlanetDef(body.planetId);
    if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
    if (def.isOrigin) {
      return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não usa batalha de conquista.' } };
    }

    const heroLevel = resolveEffectiveHeroLevel(
      accountId,
      body.heroLevel !== undefined && body.heroLevel !== null ? body.heroLevel : 1,
    );
    if (heroLevel < def.requiredMinLevel) {
      return {
        status: 403,
        body: {
          ok: false,
          code: 'level_required',
          error: `${def.name} exige Herói Nível ${def.requiredMinLevel} (atual: Nv. ${heroLevel}).`,
          requiredMinLevel: def.requiredMinLevel,
        },
      };
    }

    const row = getOrCreateRow(accountId, def.planetId);
    const orbitOk = row.orbit_cleared === 1 || (def.defaultOrbitCleared === true && body.orbitCleared === true);
    if (!orbitOk) {
      return {
        status: 409,
        body: {
          ok: false,
          code: 'orbit_not_cleared',
          error: `Rompa primeiro o bloqueio orbital de ${def.name} antes de iniciar a batalha terrestre.`,
        },
      };
    }

    const startedAtMs = now();
    prunePendingBattles(startedAtMs);
    const battleId = `btl_${crypto.randomBytes(12).toString('hex')}`;
    pendingBattles.set(battleId, {
      battleId,
      accountId,
      planetId: def.planetId,
      startedAtMs,
      used: false,
    });

    return {
      status: 200,
      body: {
        ok: true,
        battleId,
        planetId: def.planetId,
        startedAtMs,
        expiresAtMs: startedAtMs + BATTLE_NONCE_TTL_MS,
      },
    };
  }

  function reportBattle(accountId, body = {}) {
    const def = getConquestPlanetDef(body.planetId);
    if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
    if (def.isOrigin) {
      return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não usa batalha de conquista.' } };
    }

    const heroLevel = resolveEffectiveHeroLevel(
      accountId,
      body.heroLevel !== undefined && body.heroLevel !== null ? body.heroLevel : 1,
    );
    if (heroLevel < def.requiredMinLevel) {
      return {
        status: 403,
        body: {
          ok: false,
          code: 'level_required',
          error: `${def.name} exige Herói Nível ${def.requiredMinLevel} (atual: Nv. ${heroLevel}).`,
          requiredMinLevel: def.requiredMinLevel,
        },
      };
    }

    const nowMs = now();
    let battleSession = null;
    let usedBattleId = null;
    const rawBattleId = body.battleId;
    if (rawBattleId !== undefined && rawBattleId !== null && rawBattleId !== '') {
      if (typeof rawBattleId !== 'string') {
        return { status: 422, body: { ok: false, code: 'invalid_battle_id', error: 'battleId inválido.' } };
      }
      const cleanId = rawBattleId.trim();
      if (cleanId.length > 0) {
        prunePendingBattles(nowMs);
        battleSession = pendingBattles.get(cleanId) || null;
        if (!battleSession) {
          return { status: 404, body: { ok: false, code: 'battle_not_found', error: 'Sessão de batalha inválida ou expirada.' } };
        }
        if (battleSession.accountId !== accountId) {
          return { status: 403, body: { ok: false, code: 'battle_account_mismatch', error: 'battleId não pertence a esta conta.' } };
        }
        if (battleSession.planetId !== def.planetId) {
          return { status: 409, body: { ok: false, code: 'battle_planet_mismatch', error: 'battleId não corresponde ao planeta informado.' } };
        }
        if (battleSession.used) {
          return { status: 409, body: { ok: false, code: 'battle_already_reported', error: 'Este battleId já foi reportado.' } };
        }
        usedBattleId = cleanId;
      }
    }

    const row = getOrCreateRow(accountId, def.planetId);
    // Não aceita body.orbitCleared === true cego quando o planeta exige limpeza orbital prévia no DB.
    const orbitOk = row.orbit_cleared === 1 || (def.defaultOrbitCleared === true && body.orbitCleared === true);
    if (!orbitOk) {
      return {
        status: 409,
        body: {
          ok: false,
          code: 'orbit_not_cleared',
          error: `Rompa primeiro o bloqueio orbital de ${def.name} antes de reportar a batalha terrestre.`,
        },
      };
    }

    const won = Boolean(body.won);
    const creepsKilled = Math.max(0, Math.min(500, Math.floor(Number(body.creepsKilled) || 0)));
    const generalsDefeated = Math.max(0, Math.min(10, Math.floor(Number(body.generalsDefeated) || 0)));
    const durationSeconds = battleSession
      ? Math.max(0, Math.min(7200, (nowMs - battleSession.startedAtMs) / 1000))
      : Math.max(0, Math.min(7200, Number(body.durationSeconds) || 0));
    if (won && durationSeconds < MIN_BATTLE_DURATION_SECONDS) {
      return {
        status: 422,
        body: {
          ok: false,
          code: 'battle_too_fast',
          minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
          error: `Duração mínima de batalha não atingida (${durationSeconds}s < ${MIN_BATTLE_DURATION_SECONDS}s).`,
        },
      };
    }

    const alreadyConquered = row.stage === CONQUEST_STAGE.Conquered;
    const isRepeatWin = won && (alreadyConquered || row.ground_battle_won === 1);
    const defeatKey = `${accountId}:${def.planetId}`;
    let defeatRewardSuppressed = false;
    let rewards;

    if (!won) {
      pruneDefeatCooldowns(nowMs);
      const lastDefeatMs = lastDefeatRewardAtMs.get(defeatKey) ?? -Infinity;
      if (durationSeconds < MIN_DEFEAT_REWARD_SECONDS || (nowMs - lastDefeatMs) < DEFEAT_REWARD_COOLDOWN_MS) {
        defeatRewardSuppressed = true;
        rewards = zeroBattleRewards();
      } else {
        rewards = computeBattleRewards(def, false, {
          creepsKilled,
          relaysCaptured: body.relaysCaptured,
          generalsDefeated,
          troopsTrained: body.troopsTrained,
          durationSeconds,
        });
        lastDefeatRewardAtMs.set(defeatKey, nowMs);
      }
    } else {
      const fullRewards = computeBattleRewards(def, true, {
        creepsKilled,
        relaysCaptured: body.relaysCaptured,
        generalsDefeated,
        troopsTrained: body.troopsTrained,
        durationSeconds,
      });
      rewards = isRepeatWin ? scaleRepeatVictoryRewards(fullRewards) : fullRewards;
    }

    const nextOrbit = 1;
    const nextGroundWon = row.ground_battle_won === 1 || won ? 1 : 0;
    const nextWins = row.ground_battles_won_count + (won ? 1 : 0);
    const nextStage = alreadyConquered
      ? CONQUEST_STAGE.Conquered
      : (won ? CONQUEST_STAGE.ReadyForMothershipLanding : CONQUEST_STAGE.GroundConquestBattle);

    if (battleSession) battleSession.used = true;

    db.prepare(`
      UPDATE player_planet_conquests
      SET orbit_cleared = ?,
          ground_battle_won = ?,
          ground_battles_won_count = ?,
          stage = ?,
          total_battles_fought = total_battles_fought + 1,
          total_creeps_killed = total_creeps_killed + ?,
          total_generals_defeated = total_generals_defeated + ?,
          updated_at = ?
      WHERE account_id = ? AND planet_id = ?
    `).run(nextOrbit, nextGroundWon, nextWins, nextStage, creepsKilled, generalsDefeated, new Date(nowMs).toISOString(), accountId, def.planetId);

    const updated = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    const galacticMult = getAccountGalacticMult(accountId);
    return {
      status: 200,
      body: {
        ok: true,
        planetId: def.planetId,
        won,
        groundBattleWon: nextGroundWon === 1,
        alreadyConquered,
        repeatVictory: isRepeatWin,
        defeatRewardSuppressed,
        durationSeconds,
        ...(usedBattleId ? { battleId: usedBattleId } : {}),
        rewards,
        record: serializeRecord(updated, nowMs, galacticMult),
        state: hydrateState(accountId, nowMs),
      },
    };
  }

  function foundColony(accountId, body = {}) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      if (def.isOrigin) {
        return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn não pode ser colonizado como Base Planetária.' } };
      }

      const row = getOrCreateRow(accountId, def.planetId);
      const parsedX = parseTileCoord(body.tileX, row.landing_tile_x);
      const parsedZ = parseTileCoord(body.tileZ, row.landing_tile_z);
      if (!parsedX.ok || !parsedZ.ok) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'invalid_tile_coords',
            error: 'Coordenadas tileX/tileZ inválidas. Informe números finitos.',
          },
        };
      }
      const tileX = parsedX.value;
      const tileZ = parsedZ.value;

      if (row.stage === CONQUEST_STAGE.Conquered) {
        const allowRelocate = body.allowRelocate === true;
        const nowMs = now();
        const galacticMult = getAccountGalacticMult(accountId);
        if (allowRelocate) {
          db.prepare(`
            UPDATE player_planet_conquests
            SET landing_tile_x = ?, landing_tile_z = ?, mothership_landed = 1, updated_at = ?
            WHERE account_id = ? AND planet_id = ?
          `).run(tileX, tileZ, new Date(nowMs).toISOString(), accountId, def.planetId);
        }
        const currentRow = allowRelocate
          ? db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId)
          : row;
        return {
          status: 200,
          body: {
            ok: true,
            alreadyConquered: true,
            relocated: allowRelocate,
            planetId: def.planetId,
            tileX: currentRow.landing_tile_x,
            tileZ: currentRow.landing_tile_z,
            colonyLevel: currentRow.colony_level,
            reward: null,
            rewards: zeroBattleRewards(),
            record: serializeRecord(currentRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      const ready = row.stage === CONQUEST_STAGE.ReadyForMothershipLanding
        || (row.stage === CONQUEST_STAGE.GroundConquestBattle && row.ground_battle_won === 1);
      if (!ready) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'conquest_not_ready',
            error: `Conclua a órbita e a batalha de conquista em ${def.name} antes de fundar a colônia.`,
          },
        };
      }

      const existingCount = db.prepare(
        'SELECT COUNT(*) AS cnt FROM player_planet_conquests WHERE account_id = ? AND stage = ?',
      ).get(accountId, CONQUEST_STAGE.Conquered).cnt;
      const isFirstBase = existingCount === 0;
      const conqueredOrder = existingCount + 1;
      const nowMs = now();
      const iso = new Date(nowMs).toISOString();

      db.prepare(`
        UPDATE player_planet_conquests
        SET stage = ?,
            orbit_cleared = 1,
            ground_battle_won = 1,
            mothership_landed = 1,
            landing_tile_x = ?,
            landing_tile_z = ?,
            conquered_order = ?,
            conquered_timestamp_iso = ?,
            colony_level = 1,
            production_last_collected_ms = ?,
            updated_at = ?
        WHERE account_id = ? AND planet_id = ?
      `).run(CONQUEST_STAGE.Conquered, tileX, tileZ, conqueredOrder, iso, nowMs, iso, accountId, def.planetId);

      const reward = {
        ...computeFoundingReward(def, isFirstBase),
        conqueredOrder,
      };
      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      const galacticMult = getAccountGalacticMult(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          alreadyConquered: false,
          planetId: def.planetId,
          tileX,
          tileZ,
          isFirstBase,
          colonyLevel: 1,
          conqueredOrder,
          reward,
          rewards: reward,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId),
        },
      };
    });
    return tx();
  }

  function upgradeColony(accountId, body = {}) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      const row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
        return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Conquiste este planeta primeiro para evoluir a colônia.' } };
      }
      if (row.colony_level >= MAX_COLONY_LEVEL) {
        return { status: 422, body: { ok: false, code: 'max_level_reached', error: `Colônia já está no nível máximo (Nv. ${MAX_COLONY_LEVEL}).` } };
      }

      const cost = computeColonyUpgradeCost(row.colony_level);
      if (!body.wallet || typeof body.wallet !== 'object' || Array.isArray(body.wallet)) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'wallet_required',
            error: 'Informe body.wallet com os saldos atuais para validar o upgrade da colônia.',
            cost,
          },
        };
      }
      const w = body.wallet;
      const wSov = Number(w.sovereigns);
      const wMet = Number(w.metals);
      const wMin = Number(w.minerals);
      const walletValid =
        Number.isFinite(wSov) && wSov >= 0 &&
        Number.isFinite(wMet) && wMet >= 0 &&
        Number.isFinite(wMin) && wMin >= 0;
      if (!walletValid) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'invalid_wallet',
            error: 'Valores inválidos em body.wallet.',
            cost,
          },
        };
      }
      const canAfford =
        wSov >= cost.sovereigns &&
        wMet >= cost.metals &&
        wMin >= cost.minerals;
      if (!canAfford) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'cannot_afford',
            error: `Recursos insuficientes para evoluir colônia para Nv. ${row.colony_level + 1}.`,
            cost,
          },
        };
      }

      const nextLevel = row.colony_level + 1;
      // Materializa yield acumulado no nível antigo antes de subir o nível (anti-exploit)
      const nowMs = now();
      const expiredIds = clearExpiredSieges(accountId, nowMs);
      const effectiveRow = expiredIds.includes(def.planetId) ? { ...row, siege_active: 0, siege_strength: 0 } : row;
      const galacticMult = getAccountGalacticMult(accountId);
      const pending = computePendingYieldFromRow(effectiveRow, def, nowMs, galacticMult);
      const nextCollectedMs = pending.cycles > 0
        ? (pending.capped ? nowMs : effectiveRow.production_last_collected_ms + pending.cycles * PRODUCTION_CYCLE_SECONDS * 1000)
        : effectiveRow.production_last_collected_ms;

      db.prepare(`
        UPDATE player_planet_conquests
        SET colony_level = ?,
            accumulated_sovereigns = accumulated_sovereigns + ?,
            accumulated_metals = accumulated_metals + ?,
            accumulated_minerals = accumulated_minerals + ?,
            accumulated_organic = accumulated_organic + ?,
            production_last_collected_ms = ?,
            updated_at = ?
        WHERE account_id = ? AND planet_id = ?
      `).run(nextLevel, pending.sovereigns, pending.metals, pending.minerals, pending.organic, nextCollectedMs, new Date(nowMs).toISOString(), accountId, def.planetId);

      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          colonyLevel: nextLevel,
          cost,
          nextUpgradeCost: nextLevel < MAX_COLONY_LEVEL ? computeColonyUpgradeCost(nextLevel) : null,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function collectTributes(accountId, body = {}) {
    const tx = db.transaction(() => {
      const targetPlanetId = body.planetId ? String(body.planetId).trim().toLowerCase() : null;
      if (targetPlanetId && !getConquestPlanetDef(targetPlanetId)) {
        return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      }

      const nowMs = now();
      clearExpiredSieges(accountId, nowMs);
      const galacticMult = getAccountGalacticMult(accountId);
      const rows = targetPlanetId
        ? db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ? AND stage = ?').all(accountId, targetPlanetId, CONQUEST_STAGE.Conquered)
        : db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND stage = ?').all(accountId, CONQUEST_STAGE.Conquered);

      const iso = new Date(nowMs).toISOString();
      const collected = {
        planetsCollected: 0,
        sovereigns: 0,
        metals: 0,
        minerals: 0,
        organic: 0,
        planetIds: [],
      };

      const updateStmt = db.prepare(`
        UPDATE player_planet_conquests
        SET accumulated_sovereigns = 0,
            accumulated_metals = 0,
            accumulated_minerals = 0,
            accumulated_organic = 0,
            production_last_collected_ms = ?,
            updated_at = ?
        WHERE account_id = ? AND planet_id = ?
      `);

      for (const row of rows) {
        const def = getConquestPlanetDef(row.planet_id);
        const pending = computePendingYieldFromRow(row, def, nowMs, galacticMult);
        const sov = row.accumulated_sovereigns + pending.sovereigns;
        const met = row.accumulated_metals + pending.metals;
        const min = row.accumulated_minerals + pending.minerals;
        const org = row.accumulated_organic + pending.organic;
        const hasAny = sov > 0 || met > 0 || min > 0 || org > 0;
        if (!hasAny) continue;

        const nextLastMs = pending.cycles > 0
          ? (pending.capped ? nowMs : row.production_last_collected_ms + pending.cycles * PRODUCTION_CYCLE_SECONDS * 1000)
          : row.production_last_collected_ms;

        updateStmt.run(nextLastMs, iso, accountId, row.planet_id);
        collected.planetsCollected++;
        collected.sovereigns += sov;
        collected.metals += met;
        collected.minerals += min;
        collected.organic += org;
        collected.planetIds.push(row.planet_id);
      }

      return {
        status: 200,
        body: {
          ok: true,
          planetsCollected: collected.planetsCollected,
          collected,
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function triggerSiege(accountId, planetId, strength = 1, durationSeconds = 1800) {
    const def = getConquestPlanetDef(planetId);
    if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado.' } };
    const nowMs = now();
    clearExpiredSieges(accountId, nowMs);
    const row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
      return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Apenas colônias conquistadas podem sofrer cerco.' } };
    }
    if ((Number(row.colony_level) || 1) < MIN_COLONY_LEVEL_FOR_SIEGE) {
      return {
        status: 409,
        body: {
          ok: false,
          code: 'colony_level_too_low',
          error: `Apenas colônias Nv. ${MIN_COLONY_LEVEL_FOR_SIEGE}+ podem sofrer cerco (atual: Nv. ${row.colony_level}).`,
        },
      };
    }
    if (row.siege_active === 1) {
      return {
        status: 409,
        body: {
          ok: false,
          code: 'siege_already_active',
          error: `Já existe um cerco ativo em ${def.name}.`,
          expiresAtIso: row.siege_expires_at_iso,
        },
      };
    }
    const str = Math.max(1, Math.min(5, Math.floor(Number(strength) || 1)));
    const rawDuration = Number(durationSeconds);
    const safeDurationSeconds = Number.isFinite(rawDuration)
      ? Math.max(60, Math.min(7 * 24 * 3600, Math.floor(rawDuration)))
      : 1800;
    const startIso = new Date(nowMs).toISOString();
    const expIso = new Date(nowMs + safeDurationSeconds * 1000).toISOString();
    db.prepare(`
      UPDATE player_planet_conquests
      SET siege_active = 1, siege_strength = ?, siege_started_at_iso = ?, siege_expires_at_iso = ?, updated_at = ?
      WHERE account_id = ? AND planet_id = ?
    `).run(str, startIso, expIso, startIso, accountId, def.planetId);
    return {
      status: 200,
      body: {
        ok: true,
        planetId: def.planetId,
        siegeActive: true,
        siegeStrength: str,
        startedAtIso: startIso,
        expiresAtIso: expIso,
        state: hydrateState(accountId, nowMs),
      },
    };
  }

  function resolveSiege(accountId, body = {}) {
    const def = getConquestPlanetDef(body.planetId);
    if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
    const row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
      return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Colônia não encontrada para resolver cerco.' } };
    }

    const won = Boolean(body.won);
    const nowMs = now();
    const iso = new Date(nowMs).toISOString();
    const galacticMult = getAccountGalacticMult(accountId);
    const zeroSiegeRewards = zeroBattleRewards();

    const expMs = row.siege_expires_at_iso ? Date.parse(row.siege_expires_at_iso) : NaN;
    const isExpired = row.siege_active === 1 && Number.isFinite(expMs) && nowMs >= expMs;
    if (isExpired) {
      db.prepare(`
        UPDATE player_planet_conquests
        SET siege_active = 0,
            siege_strength = 0,
            siege_last_resolved_at_iso = ?,
            updated_at = ?
        WHERE account_id = ? AND planet_id = ?
      `).run(iso, iso, accountId, def.planetId);
      clearExpiredSieges(accountId, nowMs);
      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          won: false,
          siegeCleared: false,
          siegeExpired: true,
          alreadyResolved: false,
          colonyRetained: true,
          rewards: zeroSiegeRewards,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    }

    if (row.siege_active !== 1) {
      clearExpiredSieges(accountId, nowMs);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          won,
          siegeCleared: false,
          siegeExpired: false,
          alreadyResolved: true,
          colonyRetained: true, // Regra obrigatória: nunca deleta colônia!
          rewards: zeroSiegeRewards,
          record: serializeRecord(row, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    }

    const rewards = won
      ? computeSiegeVictoryRewards(def, row.colony_level, row.siege_strength)
      : zeroSiegeRewards;

    // Regra obrigatória: jamais deletar ou rebaixar a colônia em caso de derrota!
    db.prepare(`
      UPDATE player_planet_conquests
      SET siege_active = 0,
          siege_strength = 0,
          siege_last_resolved_at_iso = ?,
          updated_at = ?
      WHERE account_id = ? AND planet_id = ?
    `).run(iso, iso, accountId, def.planetId);
    clearExpiredSieges(accountId, nowMs);

    const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
    return {
      status: 200,
      body: {
        ok: true,
        planetId: def.planetId,
        won,
        siegeCleared: won,
        siegeExpired: false,
        alreadyResolved: false,
        colonyRetained: true,
        rewards,
        record: serializeRecord(updatedRow, nowMs, galacticMult),
        state: hydrateState(accountId, nowMs),
      },
    };
  }

  return {
    getState,
    clearOrbit,
    startBattle,
    reportBattle,
    foundColony,
    upgradeColony,
    collectTributes,
    triggerSiege,
    resolveSiege,
  };
}

export function createPlanetConquestHttpHandler(accountStore, conquestStore, options = {}) {
  const limiter = options.limiter || createRateLimiter();

  return async function handlePlanetConquestHttp(req, res, pathname, url) {
    if (!pathname.startsWith('/api/conquest')) return false;

    const mAuth = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
    const auth = mAuth ? accountStore.authenticate(mAuth[1]) : null;
    if (!auth) {
      sendJson(res, 401, { ok: false, code: 'unauthorized', error: 'Autenticação Bearer obrigatória.' });
      return true;
    }
    const rl = limiter.hit(`conquest:${auth.account.id}`, 120, 10_000);
    if (!rl.allowed) {
      sendJson(res, 429, { ok: false, code: 'rate_limited', error: 'Muitas requisições de conquista. Aguarde.' });
      return true;
    }

    try {
      const accountId = auth.account.id;
      if (req.method === 'GET' && pathname === '/api/conquest/state') {
        const requestedAccountId = url?.searchParams?.get('accountId');
        if (requestedAccountId && requestedAccountId !== accountId) {
          sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
          return true;
        }
        sendJson(res, 200, conquestStore.getState(accountId));
        return true;
      }

      const body = req.method === 'POST' ? await readJsonBody(req) : {};
      if (body.accountId && String(body.accountId) !== accountId) {
        sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
        return true;
      }

      let out = null;
      if (req.method === 'POST' && pathname === '/api/conquest/clear-orbit') {
        out = conquestStore.clearOrbit(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/conquest/start-battle') {
        out = conquestStore.startBattle(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/conquest/report-battle') {
        out = conquestStore.reportBattle(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/conquest/found-colony') {
        out = conquestStore.foundColony(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/conquest/upgrade-colony') {
        out = conquestStore.upgradeColony(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/conquest/collect-tributes') {
        out = conquestStore.collectTributes(accountId, body);
      } else if (req.method === 'POST' && pathname === '/api/conquest/trigger-siege') {
        out = conquestStore.triggerSiege(accountId, body.planetId, body.strength, body.durationSeconds);
      } else if (req.method === 'POST' && pathname === '/api/conquest/resolve-siege') {
        out = conquestStore.resolveSiege(accountId, body);
      }

      if (out) {
        sendJson(res, out.status, out.body);
        return true;
      }
      sendJson(res, 404, { ok: false, error: 'Rota de conquista não encontrada.' });
      return true;
    } catch (err) {
      sendJson(res, err.status || 400, { ok: false, error: err.message });
      return true;
    }
  };
}
