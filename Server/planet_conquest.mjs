// =============================================================================
// Planet Discover — Backend Autoritativo de Conquista Planetária & Colônias
// SQLite WAL + Bearer Auth + Validação de Órbita/Nível + Anti-Replay de Tributos
// Espelho de Game/Assets/Scripts/Core/Cosmos/PlanetConquestSystem.cs
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';
import {
  rollBattleLoot,
  SUPPRESSED_NONE,
  SUPPRESSED_DRAW,
  SUPPRESSED_SURRENDER,
  SUPPRESSED_TOO_FAST,
  SUPPRESSED_COOLDOWN,
} from './planet_conquest_loot.mjs';

const MAX_BODY_BYTES = 32 * 1024;
export const PRODUCTION_CYCLE_SECONDS = 60;
export const MAX_ACCUMULATED_CYCLES = 12;
export const MAX_COLONY_LEVEL = 5;
export const COLONY_UPGRADE_CANCEL_REFUND_RATIO = 0.75;
export const COLONY_UPGRADE_DURATION_SECONDS = Object.freeze({
  2: 30,
  3: 60,
  4: 120,
  5: 180,
});
export const MIN_COLONY_LEVEL_FOR_SIEGE = 2;
export const SIEGE_TRIBUTE_MULTIPLIER = 0.5;
export const MIN_BATTLE_DURATION_SECONDS = 5;
export const MIN_DEFEAT_REWARD_SECONDS = 15;
export const DEFEAT_REWARD_COOLDOWN_MS = 30 * 1000;
export const BATTLE_NONCE_TTL_MS = 2 * 60 * 60 * 1000;
export const MAX_PENDING_BATTLES_PER_ACCOUNT = 10;
const MAX_PENDING_BATTLES = 5000;
export const IDEMPOTENCY_KEY_TTL_MS = 24 * 60 * 60 * 1000;
export const MAX_IDEMPOTENCY_KEY_LENGTH = 128;
const MAX_IDEMPOTENCY_KEYS = 10000;
export const OPEN_WORLD_HALF_TILES = 312; // 625 * 1.60m = 1000m (espelha PlanetSurfaceGenerator.OpenWorldHalfTiles)
export const REPEAT_WIN_REWARD_MULTIPLIER = 0.20;
export const REPEAT_WIN_REWARD_CAP = Object.freeze({
  sovereigns: 150,
  metals: 12,
  minerals: 12,
  organic: 10,
  crystalDust: 25,
});
export const SIEGE_COOLDOWN_MS = 1_800_000; // 30m (espelha PlanetConquestSystem.DefaultSiegeCooldownSeconds = 1800)
export const MAX_DEFENSE_SIEGE_MITIGATION = 0.60; // espelha PlanetConquestSystem.MaxDefenseSiegeMitigation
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
    biome: 'Temperate',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 1,
    availableResources: Object.freeze(['organic']),
    defaultOrbitCleared: false, // Exige limpeza orbital explícita no DB
    isRecommendedFirstBase: true,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_oceania',
    name: 'Oceania Prime',
    biome: 'Oceanic',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 12,
    availableResources: Object.freeze(['minerals']),
    defaultOrbitCleared: false, // StarGalaxySystem: IsColonized=true, OrbitalDefenseCleared=false
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_cristal',
    name: 'Aetherion',
    biome: 'Crystalline',
    rarity: 'Rare',
    dangerLevel: 2,
    requiredMinLevel: 25,
    availableResources: Object.freeze(['minerals', 'metals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_vulcan',
    name: 'Pyros IV',
    biome: 'Volcanic',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 42,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_duna',
    name: 'Kharak Duna / Miragem',
    biome: 'Arid',
    rarity: 'Legendary',
    dangerLevel: 3,
    requiredMinLevel: 54,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_khardun',
    name: 'Khar-Dûn (Cap. I)',
    biome: 'Arid',
    rarity: 'Common',
    dangerLevel: 1,
    requiredMinLevel: 1,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true, // StarGalaxySystem: IsColonized=false, OrbitalDefenseCleared=true
    isRecommendedFirstBase: false,
    isOrigin: true,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_ferrum',
    name: 'Ferrum-IX (Cap. III)',
    biome: 'Volcanic',
    rarity: 'Rare',
    dangerLevel: 2,
    requiredMinLevel: 22,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_vyr',
    name: 'Selva de Vyr (Cap. VI)',
    biome: 'Temperate',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 65,
    availableResources: Object.freeze(['organic', 'minerals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_fenda',
    name: 'Fenda dos Destroços (Cap. VII)',
    biome: 'Crystalline',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 75,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_eclipse',
    name: 'Santuário do Eclipse (Cap. VIII)',
    biome: 'Arid',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 85,
    availableResources: Object.freeze(['minerals', 'metals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'planet_anu_core',
    name: 'Coração de ANU (Endgame)',
    biome: 'Crystalline',
    rarity: 'Legendary',
    dangerLevel: 4,
    requiredMinLevel: 92,
    availableResources: Object.freeze(['metals', 'organic', 'minerals']),
    defaultOrbitCleared: false,
    isRecommendedFirstBase: false,
    isOrigin: false,
    supportsRts: true,
  }),
  // 6 Planetas Secretos Dedicados (espelhando SecretPlanetSceneCatalog.cs & StarGalaxySystem.cs — inclui cosmos_planet_18 abaixo)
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
    supportsRts: false, // Paridade com SecretPlanetSceneCatalog.cs:547 (SupportsPlanetaryConquestRts = false)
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
    supportsRts: true,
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
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_19',
    name: 'Forja de Éter',
    biome: 'Volcanic',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 72,
    availableResources: Object.freeze(['metals', 'minerals']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true,
    supportsRts: true,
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
    supportsRts: true,
  }),
  // 10 Mundos Cosmos Extras não-secretos restantes (cosmos_planet_18 promovido a secreto; espelhando SquadPlanetTheaterCatalog.cs:704-718 — total 26 conquistáveis)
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
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
  }),
  Object.freeze({
    planetId: 'cosmos_planet_18',
    name: 'Tálassa Gelada',
    biome: 'Glacial',
    rarity: 'Rare',
    dangerLevel: 3,
    requiredMinLevel: 48,
    availableResources: Object.freeze(['minerals', 'organic']),
    defaultOrbitCleared: true,
    isRecommendedFirstBase: false,
    isOrigin: false,
    isSecret: true, // Paridade com SecretPlanetSceneCatalog.cs (Scene_Secret_TalassaGelada)
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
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
    supportsRts: true,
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

export function getColonyUpgradeDurationSeconds(nextLevel) {
  const lv = Math.max(2, Math.min(MAX_COLONY_LEVEL, Math.floor(Number(nextLevel) || 2)));
  return COLONY_UPGRADE_DURATION_SECONDS[lv];
}

export function computeColonyUpgradeRefund(cost) {
  const ratio = COLONY_UPGRADE_CANCEL_REFUND_RATIO;
  return {
    sovereigns: Math.floor((Number(cost?.sovereigns) || 0) * ratio),
    metals: Math.floor((Number(cost?.metals) || 0) * ratio),
    minerals: Math.floor((Number(cost?.minerals) || 0) * ratio),
    organic: Math.floor((Number(cost?.organic) || 0) * ratio),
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

export function roundHalfToEven(value) {
  if (!Number.isFinite(value)) return 0;
  const floor = Math.floor(value);
  const diff = value - floor;
  const eps = 1e-12;
  if (Math.abs(diff - 0.5) <= eps) {
    return (Math.abs(floor) % 2 === 0) ? floor : floor + 1;
  }
  return Math.round(value);
}

export function evaluateSiegeTributeMultiplier(underSiege, fortificationMitigation = 0) {
  if (!underSiege) return 1;
  const raw = Number(fortificationMitigation);
  const clampedMitigation = Number.isFinite(raw)
    ? Math.max(0, Math.min(MAX_DEFENSE_SIEGE_MITIGATION, raw))
    : 0;
  const basePenalty = 1 - SIEGE_TRIBUTE_MULTIPLIER;
  const effectivePenalty = basePenalty * (1 - clampedMitigation);
  return Math.max(SIEGE_TRIBUTE_MULTIPLIER, Math.min(1, 1 - effectivePenalty));
}

export function computeSiegeVictoryRewards(planet, colonyLevel, siegeStrength = 1) {
  const lv = Math.max(1, Math.min(MAX_COLONY_LEVEL, Math.floor(Number(colonyLevel) || 1)));
  const r = getRarityMultiplier(planet?.rarity);
  const d = Math.max(1, Math.floor(Number(planet?.dangerLevel) || 1));
  const str = Math.max(1, Math.min(5, Math.floor(Number(siegeStrength) || 1)));
  // Espelha PlanetConquestSystem.cs (1 + (r-1)*0.35 + (d-1)*0.15) * (1 + (str-1)*0.10) com banker's rounding (Math.Round C#)
  const scale = (1 + (r - 1) * 0.35 + (d - 1) * 0.15) * (1 + (str - 1) * 0.10);
  const baseSov = 260 + lv * 140;
  const baseDust = 35 + lv * 20;
  const baseMet = 6 + lv * 4;
  const baseMin = 6 + lv * 4;
  const baseOrg = 4 + lv * 3;
  return {
    sovereigns: Math.max(baseSov, roundHalfToEven(baseSov * scale)),
    crystalDust: Math.max(baseDust, roundHalfToEven(baseDust * scale)),
    metals: Math.max(baseMet, roundHalfToEven(baseMet * scale)),
    minerals: Math.max(baseMin, roundHalfToEven(baseMin * scale)),
    organic: Math.max(baseOrg, roundHalfToEven(baseOrg * scale)),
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

function sendJson(res, status, payload, extraHeaders = {}) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', ...CORS_HEADERS, ...extraHeaders });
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

function parseTileCoord(raw, fallback, { strictBounds = false } = {}) {
  if (raw === undefined) {
    return {
      ok: true,
      value: Math.max(-OPEN_WORLD_HALF_TILES, Math.min(OPEN_WORLD_HALF_TILES, Math.trunc(Number(fallback) || 0))),
    };
  }
  if (raw === null || typeof raw === 'boolean') return { ok: false, reason: 'invalid' };
  if (typeof raw === 'string' && raw.trim() === '') return { ok: false, reason: 'invalid' };
  if (typeof raw !== 'number' && typeof raw !== 'string') return { ok: false, reason: 'invalid' };
  const num = Number(raw);
  if (!Number.isFinite(num)) return { ok: false, reason: 'invalid' };
  if (strictBounds && (num < -OPEN_WORLD_HALF_TILES || num > OPEN_WORLD_HALF_TILES)) {
    return { ok: false, reason: 'out_of_bounds' };
  }
  return {
    ok: true,
    value: Math.max(-OPEN_WORLD_HALF_TILES, Math.min(OPEN_WORLD_HALF_TILES, Math.trunc(num))),
  };
}

function clampTelemetryInt(raw, max) {
  const n = Math.trunc(Number(raw) || 0);
  if (!Number.isFinite(n) || n <= 0) return 0;
  return Math.min(max, n);
}

function buildLootTelemetry(body, planet, { battleId, durationSeconds, creepsKilled, relaysCaptured, generalsDefeated, troopsTrained }) {
  const hasRelaysHeldAtEnd = body?.relaysHeldAtEnd !== undefined && body?.relaysHeldAtEnd !== null;
  const rawRelaysHeld = hasRelaysHeldAtEnd ? body.relaysHeldAtEnd : body?.relaysHeld;
  return {
    battleId: battleId || '',
    planetId: planet?.planetId || '',
    dangerLevel: planet?.dangerLevel || 1,
    rarity: planet?.rarity || 'Common',
    durationSeconds,
    kills: clampTelemetryInt(body?.kills, 1000),
    losses: clampTelemetryInt(body?.losses, 2000),
    creepsKilled,
    campsCleared: clampTelemetryInt(body?.campsCleared, 50),
    generalsDefeated,
    relaysCaptured,
    relaysHeldAtEnd: clampTelemetryInt(rawRelaysHeld, 20),
    troopsTrained,
    structuresBuilt: clampTelemetryInt(body?.structuresBuilt, 200),
    structuresDestroyed: clampTelemetryInt(body?.structuresDestroyed, 200),
    damageDealt: clampTelemetryInt(body?.damageDealt, 10_000_000),
    peakSupply: clampTelemetryInt(body?.peakSupply, 1000),
    wavesDispatched: clampTelemetryInt(body?.wavesDispatched, 500),
    mineralsGathered: clampTelemetryInt(body?.mineralsGathered, 1_000_000),
    metalsGathered: clampTelemetryInt(body?.metalsGathered, 1_000_000),
    organicGathered: clampTelemetryInt(body?.organicGathered, 1_000_000),
    draw: body?.draw === true,
    surrendered: body?.surrendered === true,
  };
}

function emptyLootFields() {
  return {
    hasLoot: false,
    rank: 'D',
    rankScore: 0,
    stars: 0,
    xpAwarded: 0,
    jpAwarded: 0,
    loot: [],
  };
}

function parseFiniteParam(raw, fallback, min, max, { integer = false } = {}) {
  if (raw === undefined || raw === null) return { ok: true, value: fallback };
  if (typeof raw === 'boolean') return { ok: false };
  if (typeof raw === 'string' && raw.trim() === '') return { ok: false };
  if (typeof raw !== 'number' && typeof raw !== 'string') return { ok: false };
  const num = Number(raw);
  if (!Number.isFinite(num)) return { ok: false };
  if (integer && !Number.isInteger(num)) return { ok: false };
  if (num < min || num > max) return { ok: false };
  return { ok: true, value: integer ? Math.trunc(num) : num };
}

function timingSafeEqualsStr(a, b) {
  if (typeof a !== 'string' || typeof b !== 'string') return false;
  const bufA = Buffer.from(a, 'utf8');
  const bufB = Buffer.from(b, 'utf8');
  if (bufA.length !== bufB.length || bufA.length === 0) return false;
  return crypto.timingSafeEqual(bufA, bufB);
}

function scaleRepeatVictoryRewards(full) {
  return {
    sovereigns: Math.min(REPEAT_WIN_REWARD_CAP.sovereigns, Math.max(20, Math.round(full.sovereigns * REPEAT_WIN_REWARD_MULTIPLIER))),
    metals: Math.min(REPEAT_WIN_REWARD_CAP.metals, Math.max(1, Math.round(full.metals * REPEAT_WIN_REWARD_MULTIPLIER))),
    minerals: Math.min(REPEAT_WIN_REWARD_CAP.minerals, Math.max(1, Math.round(full.minerals * REPEAT_WIN_REWARD_MULTIPLIER))),
    organic: Math.min(REPEAT_WIN_REWARD_CAP.organic, Math.max(1, Math.round(full.organic * REPEAT_WIN_REWARD_MULTIPLIER))),
    crystalDust: Math.min(REPEAT_WIN_REWARD_CAP.crystalDust, Math.max(5, Math.round(full.crystalDust * REPEAT_WIN_REWARD_MULTIPLIER))),
  };
}

function zeroBattleRewards() {
  return { sovereigns: 0, metals: 0, minerals: 0, organic: 0, crystalDust: 0 };
}

function validateClientWallet(w) {
  if (!w || typeof w !== 'object' || Array.isArray(w)) return { ok: false };
  const isValidNum = (v) => typeof v === 'number' && Number.isFinite(v) && v >= 0;
  if (!isValidNum(w.sovereigns) || !isValidNum(w.metals) || !isValidNum(w.minerals)) {
    return { ok: false };
  }
  if (w.organic !== undefined && !isValidNum(w.organic)) {
    return { ok: false };
  }
  return {
    ok: true,
    value: {
      sovereigns: w.sovereigns,
      metals: w.metals,
      minerals: w.minerals,
      organic: w.organic !== undefined ? w.organic : 0,
    },
  };
}

export function ensurePlanetConquestSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS player_planet_conquests (
      account_id TEXT NOT NULL,
      planet_id TEXT NOT NULL,
      stage INTEGER NOT NULL DEFAULT 0 CHECK (stage BETWEEN 0 AND 5),
      orbit_cleared INTEGER NOT NULL DEFAULT 0,
      ground_battle_won INTEGER NOT NULL DEFAULT 0,
      ground_battles_won_count INTEGER NOT NULL DEFAULT 0,
      mothership_landed INTEGER NOT NULL DEFAULT 0,
      landing_tile_x INTEGER NOT NULL DEFAULT 9,
      landing_tile_z INTEGER NOT NULL DEFAULT -2,
      conquered_order INTEGER NOT NULL DEFAULT 0,
      conquered_timestamp_iso TEXT NOT NULL DEFAULT '',
      colony_level INTEGER NOT NULL DEFAULT 1 CHECK (colony_level BETWEEN 1 AND 5),
      production_last_collected_ms INTEGER NOT NULL DEFAULT 0,
      accumulated_sovereigns INTEGER NOT NULL DEFAULT 0,
      accumulated_metals INTEGER NOT NULL DEFAULT 0,
      accumulated_minerals INTEGER NOT NULL DEFAULT 0,
      accumulated_organic INTEGER NOT NULL DEFAULT 0,
      siege_active INTEGER NOT NULL DEFAULT 0 CHECK (siege_active IN (0, 1)),
      siege_strength INTEGER NOT NULL DEFAULT 0 CHECK (siege_strength BETWEEN 0 AND 5),
      siege_started_at_iso TEXT NOT NULL DEFAULT '',
      siege_expires_at_iso TEXT NOT NULL DEFAULT '',
      siege_last_resolved_at_iso TEXT NOT NULL DEFAULT '',
      total_battles_fought INTEGER NOT NULL DEFAULT 0,
      total_creeps_killed INTEGER NOT NULL DEFAULT 0,
      total_generals_defeated INTEGER NOT NULL DEFAULT 0,
      upgrading_target_level INTEGER CHECK (upgrading_target_level IS NULL OR upgrading_target_level BETWEEN 2 AND 5),
      upgrade_started_at_ms INTEGER,
      upgrade_completes_at_ms INTEGER,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, planet_id),
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );
    CREATE INDEX IF NOT EXISTS idx_planet_conquests_acc_stage ON player_planet_conquests(account_id, stage);
    CREATE INDEX IF NOT EXISTS idx_planet_conquests_siege_exp ON player_planet_conquests(siege_active, siege_expires_at_iso);

    CREATE TABLE IF NOT EXISTS conquest_battle_sessions (
      battle_id TEXT PRIMARY KEY,
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      planet_id TEXT NOT NULL,
      session_kind TEXT NOT NULL DEFAULT 'ground',
      started_at_ms INTEGER NOT NULL,
      expires_at_ms INTEGER NOT NULL,
      used INTEGER NOT NULL DEFAULT 0,
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_conquest_battle_sessions_acc ON conquest_battle_sessions(account_id, planet_id);
    CREATE INDEX IF NOT EXISTS idx_conquest_battle_sessions_exp ON conquest_battle_sessions(expires_at_ms);

    CREATE TABLE IF NOT EXISTS conquest_defeat_cooldowns (
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      planet_id TEXT NOT NULL,
      last_reward_at_ms INTEGER NOT NULL,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, planet_id)
    );

    -- Nota (P0 #2): conquest_wallet_ledger só é usado quando uma linha existe para a conta;
    -- hoje a carteira do jogador vive no save JSON cifrado (sem autoridade de wallet no servidor ainda).
    CREATE TABLE IF NOT EXISTS conquest_wallet_ledger (
      account_id TEXT PRIMARY KEY,
      sovereigns INTEGER NOT NULL DEFAULT 0 CHECK (sovereigns >= 0),
      metals INTEGER NOT NULL DEFAULT 0 CHECK (metals >= 0),
      minerals INTEGER NOT NULL DEFAULT 0 CHECK (minerals >= 0),
      organic INTEGER NOT NULL DEFAULT 0 CHECK (organic >= 0),
      updated_at_iso TEXT NOT NULL,
      FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
    );

    CREATE TABLE IF NOT EXISTS conquest_idempotency_keys (
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      idempotency_key TEXT NOT NULL,
      route TEXT NOT NULL,
      status_code INTEGER NOT NULL,
      response_json TEXT NOT NULL,
      created_at_ms INTEGER NOT NULL,
      PRIMARY KEY (account_id, idempotency_key, route)
    );
    CREATE INDEX IF NOT EXISTS idx_conquest_idempotency_created ON conquest_idempotency_keys(created_at_ms);
  `);

  const existingCols = new Set(
    db.prepare("PRAGMA table_info('player_planet_conquests')").all().map((r) => r.name),
  );
  if (!existingCols.has('upgrading_target_level')) {
    db.exec('ALTER TABLE player_planet_conquests ADD COLUMN upgrading_target_level INTEGER CHECK (upgrading_target_level IS NULL OR upgrading_target_level BETWEEN 2 AND 5);');
  }
  if (!existingCols.has('upgrade_started_at_ms')) {
    db.exec('ALTER TABLE player_planet_conquests ADD COLUMN upgrade_started_at_ms INTEGER;');
  }
  if (!existingCols.has('upgrade_completes_at_ms')) {
    db.exec('ALTER TABLE player_planet_conquests ADD COLUMN upgrade_completes_at_ms INTEGER;');
  }
}

function computeCycleCaps(perCycle, galacticMult = 1) {
  const safeGalacticMult = Number.isFinite(galacticMult) && galacticMult > 0 ? galacticMult : 1;
  const baseSov = perCycle.sovereigns > 0 ? Math.max(1, roundHalfToEven(perCycle.sovereigns * safeGalacticMult)) : 0;
  const baseMet = perCycle.metals > 0 ? Math.max(1, roundHalfToEven(perCycle.metals * safeGalacticMult)) : 0;
  const baseMin = perCycle.minerals > 0 ? Math.max(1, roundHalfToEven(perCycle.minerals * safeGalacticMult)) : 0;
  const baseOrg = perCycle.organic > 0 ? Math.max(1, roundHalfToEven(perCycle.organic * safeGalacticMult)) : 0;
  return {
    sovereigns: baseSov * MAX_ACCUMULATED_CYCLES,
    metals: Math.max(20, baseMet * MAX_ACCUMULATED_CYCLES),
    minerals: Math.max(20, baseMin * MAX_ACCUMULATED_CYCLES),
    organic: Math.max(20, baseOrg * MAX_ACCUMULATED_CYCLES),
  };
}

function computeScaledCycleYield(planet, colonyLevel, galacticMult = 1, underSiege = false, fortificationMitigation = 0) {
  const perCycle = computeCycleYield(planet, colonyLevel);
  const safeGalacticMult = Number.isFinite(galacticMult) && galacticMult > 0 ? galacticMult : 1;
  const siegeMult = evaluateSiegeTributeMultiplier(underSiege, fortificationMitigation);
  const mult = safeGalacticMult * siegeMult;
  const scaleCycle = (val) => (val > 0 ? Math.max(1, roundHalfToEven(val * mult)) : 0);
  return {
    perCycle,
    sovereigns: scaleCycle(perCycle.sovereigns),
    metals: scaleCycle(perCycle.metals),
    minerals: scaleCycle(perCycle.minerals),
    organic: scaleCycle(perCycle.organic),
    caps: computeCycleCaps(perCycle, safeGalacticMult),
  };
}

function computeSiegeWindowSettlement(row, planet, settleEndMs, galacticMult = 1, fortificationMitigation = 0) {
  const baseAccSov = Math.max(0, Number(row?.accumulated_sovereigns) || 0);
  const baseAccMet = Math.max(0, Number(row?.accumulated_metals) || 0);
  const baseAccMin = Math.max(0, Number(row?.accumulated_minerals) || 0);
  const baseAccOrg = Math.max(0, Number(row?.accumulated_organic) || 0);
  const fullScaled = computeScaledCycleYield(planet, row?.colony_level, galacticMult, false);
  const siegeScaled = computeScaledCycleYield(planet, row?.colony_level, galacticMult, true, fortificationMitigation);
  const caps = fullScaled.caps;
  const cycleMs = PRODUCTION_CYCLE_SECONDS * 1000;
  const t0 = Number(row?.production_last_collected_ms) || 0;
  if (!row || row.stage !== CONQUEST_STAGE.Conquered || t0 <= 0) {
    return {
      sovereigns: 0,
      metals: 0,
      minerals: 0,
      organic: 0,
      totalSovereigns: Math.min(caps.sovereigns, baseAccSov),
      totalMetals: Math.min(caps.metals, baseAccMet),
      totalMinerals: Math.min(caps.minerals, baseAccMin),
      totalOrganic: Math.min(caps.organic, baseAccOrg),
      nextLastCollectedMs: t0 > 0 ? t0 : settleEndMs,
      cycles: 0,
      cyclesSettled: 0,
      preCycles: 0,
      siegeCycles: 0,
      capped: false,
      caps,
    };
  }
  const effectiveEndMs = Math.max(t0, settleEndMs);
  const rawTotalCycles = Math.floor((effectiveEndMs - t0) / cycleMs);
  if (rawTotalCycles <= 0) {
    return {
      sovereigns: 0,
      metals: 0,
      minerals: 0,
      organic: 0,
      totalSovereigns: Math.min(caps.sovereigns, baseAccSov),
      totalMetals: Math.min(caps.metals, baseAccMet),
      totalMinerals: Math.min(caps.minerals, baseAccMin),
      totalOrganic: Math.min(caps.organic, baseAccOrg),
      nextLastCollectedMs: t0,
      cycles: 0,
      cyclesSettled: 0,
      preCycles: 0,
      siegeCycles: 0,
      capped: false,
      caps,
    };
  }
  const hasSiegeWindow = row.siege_active === 1 || Boolean(row.siege_started_at_iso);
  let preCycles = rawTotalCycles;
  let siegeCyclesRaw = 0;
  if (hasSiegeWindow) {
    const startMs = row.siege_started_at_iso ? Date.parse(row.siege_started_at_iso) : NaN;
    preCycles = Number.isFinite(startMs) && startMs > t0
      ? Math.min(rawTotalCycles, Math.floor((startMs - t0) / cycleMs))
      : 0;
    siegeCyclesRaw = Math.max(0, rawTotalCycles - preCycles);
  }
  const effPre = Math.min(MAX_ACCUMULATED_CYCLES, preCycles);
  const effSiege = Math.min(MAX_ACCUMULATED_CYCLES - effPre, siegeCyclesRaw);
  const addSov = fullScaled.sovereigns * effPre + siegeScaled.sovereigns * effSiege;
  const addMet = fullScaled.metals * effPre + siegeScaled.metals * effSiege;
  const addMin = fullScaled.minerals * effPre + siegeScaled.minerals * effSiege;
  const addOrg = fullScaled.organic * effPre + siegeScaled.organic * effSiege;
  const totalSov = Math.min(caps.sovereigns, baseAccSov + addSov);
  const totalMet = Math.min(caps.metals, baseAccMet + addMet);
  const totalMin = Math.min(caps.minerals, baseAccMin + addMin);
  const totalOrg = Math.min(caps.organic, baseAccOrg + addOrg);
  const hitCap = rawTotalCycles > MAX_ACCUMULATED_CYCLES
    || (baseAccSov + addSov > caps.sovereigns)
    || (baseAccMet + addMet > caps.metals)
    || (baseAccMin + addMin > caps.minerals)
    || (baseAccOrg + addOrg > caps.organic);
  const cycles = Math.min(MAX_ACCUMULATED_CYCLES, rawTotalCycles);
  return {
    sovereigns: Math.max(0, totalSov - baseAccSov),
    metals: Math.max(0, totalMet - baseAccMet),
    minerals: Math.max(0, totalMin - baseAccMin),
    organic: Math.max(0, totalOrg - baseAccOrg),
    totalSovereigns: totalSov,
    totalMetals: totalMet,
    totalMinerals: totalMin,
    totalOrganic: totalOrg,
    nextLastCollectedMs: hitCap ? effectiveEndMs : (t0 + rawTotalCycles * cycleMs),
    cycles,
    cyclesSettled: rawTotalCycles,
    preCycles: effPre,
    siegeCycles: effSiege,
    capped: hitCap,
    caps,
  };
}

function serializeRecord(row, nowMs, galacticMult = 1) {
  const planet = getConquestPlanetDef(row.planet_id);
  const isConquered = row.stage === CONQUEST_STAGE.Conquered;
  const preview = isConquered
    ? computeSiegeWindowSettlement(row, planet, nowMs, galacticMult)
    : { totalSovereigns: 0, totalMetals: 0, totalMinerals: 0, totalOrganic: 0, cycles: 0 };
  const lastCollectedAt = row.production_last_collected_ms ? new Date(row.production_last_collected_ms).toISOString() : '';
  const siegeLastResolved = row.siege_last_resolved_at_iso || '';
  const rawTargetLv = row.upgrading_target_level;
  const rawStartMs = row.upgrade_started_at_ms;
  const rawCompletesMs = row.upgrade_completes_at_ms;
  const hasUpgradeRow = rawTargetLv !== null && rawTargetLv !== undefined
    && Number.isFinite(Number(rawTargetLv))
    && Number(rawTargetLv) > row.colony_level
    && rawCompletesMs !== null && rawCompletesMs !== undefined
    && Number.isFinite(Number(rawCompletesMs));
  const upgradeStartMs = hasUpgradeRow && rawStartMs !== null && rawStartMs !== undefined && Number.isFinite(Number(rawStartMs))
    ? Number(rawStartMs)
    : 0;
  const upgradeCompletesMs = hasUpgradeRow ? Number(rawCompletesMs) : 0;
  const upgrading = hasUpgradeRow && nowMs < upgradeCompletesMs;
  const upgradingTargetLevel = hasUpgradeRow ? Number(rawTargetLv) : 0;
  const upgradeTotalSeconds = hasUpgradeRow
    ? (upgradeCompletesMs > upgradeStartMs && upgradeStartMs > 0
      ? Math.max(1, (upgradeCompletesMs - upgradeStartMs) / 1000)
      : getColonyUpgradeDurationSeconds(upgradingTargetLevel))
    : 0;
  const upgradeRemainingSeconds = hasUpgradeRow
    ? Math.max(0, (upgradeCompletesMs - nowMs) / 1000)
    : 0;
  const upgradeProgress01 = hasUpgradeRow
    ? (upgradeTotalSeconds > 0
      ? Math.max(0, Math.min(1, 1 - (upgradeRemainingSeconds / upgradeTotalSeconds)))
      : 1)
    : 0;
  const upgradeStartedAtIso = hasUpgradeRow && upgradeStartMs > 0 ? new Date(upgradeStartMs).toISOString() : '';
  const upgradeCompletesAtIso = hasUpgradeRow ? new Date(upgradeCompletesMs).toISOString() : '';

  return {
    planetId: row.planet_id,
    planetName: planet?.name || row.planet_id,
    biome: planet?.biome || 'Temperate',
    rarity: planet?.rarity || 'Common',
    dangerLevel: planet?.dangerLevel || 1,
    requiredMinLevel: planet?.requiredMinLevel || 1,
    isSecret: Boolean(planet?.isSecret),
    isOrigin: Boolean(planet?.isOrigin),
    supportsRts: planet?.supportsRts !== false,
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
    upgrading,
    upgradingTargetLevel,
    upgradeStartedAtIso,
    upgradeCompletesAtIso,
    upgradeTotalSeconds,
    upgradeRemainingSeconds,
    upgradeProgress01,
    productionLastCollectedMs: row.production_last_collected_ms,
    lastCollectedAtMs: row.production_last_collected_ms,
    lastCollectedAt,
    accumulatedSovereigns: preview.totalSovereigns,
    accumulatedMetals: preview.totalMetals,
    accumulatedMinerals: preview.totalMinerals,
    accumulatedOrganic: preview.totalOrganic,
    pendingSovereigns: preview.totalSovereigns,
    pendingMetals: preview.totalMetals,
    pendingMinerals: preview.totalMinerals,
    pendingOrganic: preview.totalOrganic,
    pendingCycles: preview.cycles,
    siegeActive: row.siege_active === 1,
    siegeStrength: row.siege_strength,
    siegeStartedAtIso: row.siege_started_at_iso,
    siegeExpiresAtIso: row.siege_expires_at_iso,
    siegeLastResolvedAtIso: siegeLastResolved,
    siege_last_resolved_at_iso: siegeLastResolved,
    totalBattlesFought: row.total_battles_fought,
    totalCreepsKilled: row.total_creeps_killed,
    totalGeneralsDefeated: row.total_generals_defeated,
    updatedAt: row.updated_at,
  };
}

export function createPlanetConquestStore(db, options = {}) {
  ensurePlanetConquestSchema(db);
  const now = options.now || (() => Date.now());
  const nowIso = () => new Date(now()).toISOString();
  const requireBattleNonce = options.requireBattleNonce !== undefined
    ? Boolean(options.requireBattleNonce)
    : process.env.PD_ALLOW_LEGACY_NO_NONCE !== '1';
  const siegeCooldownMs = Number.isFinite(Number(options.siegeCooldownMs)) && Number(options.siegeCooldownMs) >= 0
    ? Math.floor(Number(options.siegeCooldownMs))
    : SIEGE_COOLDOWN_MS;

  function prunePendingBattles(nowMs, targetAccountId = null, reserveSlots = 0) {
    db.prepare('DELETE FROM conquest_battle_sessions WHERE expires_at_ms < ?').run(nowMs);
    const perAccLimit = Math.max(0, MAX_PENDING_BATTLES_PER_ACCOUNT - Math.max(0, reserveSlots));
    if (targetAccountId) {
      const accCnt = db.prepare(
        'SELECT COUNT(*) AS cnt FROM conquest_battle_sessions WHERE account_id = ? AND used = 0',
      ).get(targetAccountId)?.cnt || 0;
      const accOverflow = accCnt - perAccLimit;
      if (accOverflow > 0) {
        db.prepare(`
          DELETE FROM conquest_battle_sessions
          WHERE battle_id IN (
            SELECT battle_id FROM conquest_battle_sessions
            WHERE account_id = ? AND used = 0
            ORDER BY started_at_ms ASC, rowid ASC
            LIMIT ?
          )
        `).run(targetAccountId, accOverflow);
      }
    } else {
      const overCapAccounts = db.prepare(`
        SELECT account_id, COUNT(*) AS cnt
        FROM conquest_battle_sessions
        WHERE used = 0
        GROUP BY account_id
        HAVING cnt > ?
      `).all(MAX_PENDING_BATTLES_PER_ACCOUNT);
      for (const acc of overCapAccounts) {
        const accOverflow = acc.cnt - MAX_PENDING_BATTLES_PER_ACCOUNT;
        db.prepare(`
          DELETE FROM conquest_battle_sessions
          WHERE battle_id IN (
            SELECT battle_id FROM conquest_battle_sessions
            WHERE account_id = ? AND used = 0
            ORDER BY started_at_ms ASC, rowid ASC
            LIMIT ?
          )
        `).run(acc.account_id, accOverflow);
      }
    }
    const cntRow = db.prepare('SELECT COUNT(*) AS cnt FROM conquest_battle_sessions').get();
    const globalLimit = Math.max(0, MAX_PENDING_BATTLES - Math.max(0, reserveSlots));
    const overflow = (cntRow?.cnt || 0) - globalLimit;
    if (overflow > 0) {
      db.prepare(`
        DELETE FROM conquest_battle_sessions
        WHERE battle_id IN (
          SELECT battle_id FROM conquest_battle_sessions
          ORDER BY started_at_ms ASC, rowid ASC
          LIMIT ?
        )
      `).run(overflow);
    }
  }

  function pruneDefeatCooldowns(nowMs) {
    const cntRow = db.prepare('SELECT COUNT(*) AS cnt FROM conquest_defeat_cooldowns').get();
    if ((cntRow?.cnt || 0) <= MAX_PENDING_BATTLES) return;
    db.prepare('DELETE FROM conquest_defeat_cooldowns WHERE last_reward_at_ms < ?').run(nowMs - DEFEAT_REWARD_COOLDOWN_MS);
  }

  function pruneIdempotencyKeys(nowMs = now()) {
    db.prepare('DELETE FROM conquest_idempotency_keys WHERE created_at_ms < ?').run(nowMs - IDEMPOTENCY_KEY_TTL_MS);
    const cntRow = db.prepare('SELECT COUNT(*) AS cnt FROM conquest_idempotency_keys').get();
    const overflow = (cntRow?.cnt || 0) - MAX_IDEMPOTENCY_KEYS;
    if (overflow > 0) {
      db.prepare(`
        DELETE FROM conquest_idempotency_keys
        WHERE rowid IN (
          SELECT rowid FROM conquest_idempotency_keys
          ORDER BY created_at_ms ASC, rowid ASC
          LIMIT ?
        )
      `).run(overflow);
    }
  }

  function getIdempotencyResponse(accountId, idempotencyKey, route, nowMs = now()) {
    db.prepare('DELETE FROM conquest_idempotency_keys WHERE created_at_ms < ?').run(nowMs - IDEMPOTENCY_KEY_TTL_MS);
    const row = db.prepare(`
      SELECT status_code, response_json
      FROM conquest_idempotency_keys
      WHERE account_id = ? AND idempotency_key = ? AND route = ?
    `).get(accountId, idempotencyKey, route);
    if (!row) return null;
    try {
      return {
        status: Number(row.status_code) || 200,
        body: JSON.parse(row.response_json),
      };
    } catch {
      return null;
    }
  }

  function saveIdempotencyResponse(accountId, idempotencyKey, route, statusCode, responseBody, nowMs = now()) {
    pruneIdempotencyKeys(nowMs);
    db.prepare(`
      INSERT OR IGNORE INTO conquest_idempotency_keys (
        account_id, idempotency_key, route, status_code, response_json, created_at_ms
      ) VALUES (?, ?, ?, ?, ?, ?)
    `).run(accountId, idempotencyKey, route, statusCode, JSON.stringify(responseBody), nowMs);
  }

  function clearAccountState(accountId) {
    db.prepare('DELETE FROM conquest_battle_sessions WHERE account_id = ?').run(accountId);
    db.prepare('DELETE FROM conquest_defeat_cooldowns WHERE account_id = ?').run(accountId);
    if (tableExists('conquest_wallet_ledger')) {
      db.prepare('DELETE FROM conquest_wallet_ledger WHERE account_id = ?').run(accountId);
    }
    if (tableExists('conquest_idempotency_keys')) {
      db.prepare('DELETE FROM conquest_idempotency_keys WHERE account_id = ?').run(accountId);
    }
  }

  function backfillZeroProductionTimestamps(accountId, nowMs) {
    db.prepare(`
      UPDATE player_planet_conquests
      SET production_last_collected_ms = ?, updated_at = ?
      WHERE account_id = ? AND stage = ? AND production_last_collected_ms = 0
    `).run(nowMs, new Date(nowMs).toISOString(), accountId, CONQUEST_STAGE.Conquered);
  }

  function getAccountGalacticMult(accountId) {
    const conqueredRows = db.prepare(
      'SELECT planet_id, colony_level FROM player_planet_conquests WHERE account_id = ? AND stage = ?',
    ).all(accountId, CONQUEST_STAGE.Conquered);
    return computeGalacticBonuses(conqueredRows).passiveProductionMultiplier;
  }

  function settleAndClearSiegeRow(row, galacticMult, settleEndMs, nowMs) {
    const def = getConquestPlanetDef(row.planet_id);
    const iso = new Date(nowMs).toISOString();
    const effectiveRow = row.stage === CONQUEST_STAGE.Conquered && !row.production_last_collected_ms
      ? { ...row, production_last_collected_ms: nowMs }
      : row;
    const settled = def
      ? computeSiegeWindowSettlement(effectiveRow, def, settleEndMs, galacticMult)
      : {
          totalSovereigns: effectiveRow.accumulated_sovereigns,
          totalMetals: effectiveRow.accumulated_metals,
          totalMinerals: effectiveRow.accumulated_minerals,
          totalOrganic: effectiveRow.accumulated_organic,
          nextLastCollectedMs: effectiveRow.production_last_collected_ms || nowMs,
        };
    const info = db.prepare(`
      UPDATE player_planet_conquests
      SET siege_active = 0,
          siege_strength = 0,
          siege_started_at_iso = '',
          siege_expires_at_iso = '',
          siege_last_resolved_at_iso = ?,
          accumulated_sovereigns = ?,
          accumulated_metals = ?,
          accumulated_minerals = ?,
          accumulated_organic = ?,
          production_last_collected_ms = ?,
          updated_at = ?
      WHERE account_id = ? AND planet_id = ? AND siege_active = 1
    `).run(
      iso,
      settled.totalSovereigns,
      settled.totalMetals,
      settled.totalMinerals,
      settled.totalOrganic,
      settled.nextLastCollectedMs,
      iso,
      row.account_id,
      row.planet_id,
    );
    return info.changes === 1;
  }

  function clearExpiredSieges(accountId, nowMs) {
    backfillZeroProductionTimestamps(accountId, nowMs);
    const activeRows = db.prepare(
      'SELECT * FROM player_planet_conquests WHERE account_id = ? AND siege_active = 1',
    ).all(accountId);
    const expiredPlanetIds = [];
    if (activeRows.length === 0) return expiredPlanetIds;
    const galacticMult = getAccountGalacticMult(accountId);
    for (const r of activeRows) {
      if (!r.siege_expires_at_iso) continue;
      const expMs = Date.parse(r.siege_expires_at_iso);
      if (Number.isFinite(expMs) && nowMs >= expMs) {
        if (settleAndClearSiegeRow(r, galacticMult, Math.min(nowMs, expMs), nowMs)) {
          expiredPlanetIds.push(r.planet_id);
        }
      }
    }
    return expiredPlanetIds;
  }

  function settleCompletedColonyUpgradesForAccount(accountId, nowMs = now()) {
    backfillZeroProductionTimestamps(accountId, nowMs);
    const readyRows = db.prepare(`
      SELECT * FROM player_planet_conquests
      WHERE account_id = ?
        AND upgrading_target_level IS NOT NULL
        AND upgrade_completes_at_ms IS NOT NULL
        AND upgrade_completes_at_ms <= ?
    `).all(accountId, nowMs);
    const completedPlanetIds = [];
    if (readyRows.length === 0) return completedPlanetIds;

    const iso = new Date(nowMs).toISOString();
    const galacticMult = getAccountGalacticMult(accountId);
    for (const initialRow of readyRows) {
      let row = initialRow;
      const completesMs = Number(row.upgrade_completes_at_ms);
      if (!Number.isFinite(completesMs) || completesMs > nowMs) continue;

      // Se um cerco expirou ANTES de o upgrade concluir, liquida o cerco primeiro no nível antigo.
      if (row.siege_active === 1 && row.siege_expires_at_iso) {
        const expMs = Date.parse(row.siege_expires_at_iso);
        if (Number.isFinite(expMs) && expMs < completesMs) {
          settleAndClearSiegeRow(row, galacticMult, Math.min(nowMs, expMs), nowMs);
          row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, row.planet_id);
          if (!row || row.upgrading_target_level === null || row.upgrading_target_level === undefined) continue;
        }
      }

      const rawTarget = Math.floor(Number(row.upgrading_target_level) || 0);
      const nextLevel = Math.max(row.colony_level, Math.min(MAX_COLONY_LEVEL, rawTarget));
      const def = getConquestPlanetDef(row.planet_id);
      const settleEndMs = Math.min(nowMs, completesMs);
      const settled = (def && row.stage === CONQUEST_STAGE.Conquered)
        ? computeSiegeWindowSettlement(row, def, settleEndMs, galacticMult)
        : {
            totalSovereigns: row.accumulated_sovereigns,
            totalMetals: row.accumulated_metals,
            totalMinerals: row.accumulated_minerals,
            totalOrganic: row.accumulated_organic,
            nextLastCollectedMs: row.production_last_collected_ms,
            cycles: 0,
          };
      const nextCollectedMs = settled.cycles > 0 ? settled.nextLastCollectedMs : row.production_last_collected_ms;

      const info = db.prepare(`
        UPDATE player_planet_conquests
        SET colony_level = ?,
            upgrading_target_level = NULL,
            upgrade_started_at_ms = NULL,
            upgrade_completes_at_ms = NULL,
            accumulated_sovereigns = ?,
            accumulated_metals = ?,
            accumulated_minerals = ?,
            accumulated_organic = ?,
            production_last_collected_ms = ?,
            updated_at = ?
        WHERE account_id = ?
          AND planet_id = ?
          AND upgrading_target_level IS NOT NULL
          AND upgrade_completes_at_ms <= ?
      `).run(
        nextLevel,
        settled.totalSovereigns,
        settled.totalMetals,
        settled.totalMinerals,
        settled.totalOrganic,
        nextCollectedMs,
        iso,
        accountId,
        row.planet_id,
        nowMs,
      );
      if (info.changes === 1) {
        completedPlanetIds.push(row.planet_id);
      }
    }
    return completedPlanetIds;
  }

  function sweepExpiredSieges(nowMs = now()) {
    const tx = db.transaction(() => {
      const upgradeAccounts = db.prepare(`
        SELECT DISTINCT account_id
        FROM player_planet_conquests
        WHERE upgrading_target_level IS NOT NULL
          AND upgrade_completes_at_ms IS NOT NULL
          AND upgrade_completes_at_ms <= ?
      `).all(nowMs);
      const completedUpgrades = [];
      for (const acc of upgradeAccounts) {
        const done = settleCompletedColonyUpgradesForAccount(acc.account_id, nowMs);
        for (const planetId of done) {
          completedUpgrades.push({ accountId: acc.account_id, planetId });
        }
      }

      const activeRows = db.prepare(
        "SELECT * FROM player_planet_conquests WHERE siege_active = 1 AND siege_expires_at_iso != ''",
      ).all();
      const multCache = new Map();
      const expired = [];
      for (const r of activeRows) {
        const expMs = Date.parse(r.siege_expires_at_iso);
        if (!Number.isFinite(expMs) || nowMs < expMs) continue;
        let gMult = multCache.get(r.account_id);
        if (gMult === undefined) {
          gMult = getAccountGalacticMult(r.account_id);
          multCache.set(r.account_id, gMult);
        }
        if (settleAndClearSiegeRow(r, gMult, Math.min(nowMs, expMs), nowMs)) {
          expired.push({ accountId: r.account_id, planetId: r.planet_id });
        }
      }
      prunePendingBattles(nowMs);
      pruneDefeatCooldowns(nowMs);
      pruneIdempotencyKeys(nowMs);
      return {
        clearedCount: expired.length,
        expired,
        completedUpgradesCount: completedUpgrades.length,
        completedUpgrades,
      };
    });
    return tx();
  }

  function getOrCreateRow(accountId, planetId) {
    const def = getConquestPlanetDef(planetId);
    if (!def) return null;
    const initialStage = def.isOrigin
      ? CONQUEST_STAGE.Unexplored
      : (def.defaultOrbitCleared ? CONQUEST_STAGE.ReadyForMothershipLanding : CONQUEST_STAGE.OrbitalContested);
    db.prepare(`
      INSERT OR IGNORE INTO player_planet_conquests (
        account_id, planet_id, stage, orbit_cleared, ground_battle_won, colony_level, updated_at
      ) VALUES (?, ?, ?, ?, 0, 1, ?)
    `).run(accountId, def.planetId, initialStage, def.defaultOrbitCleared ? 1 : 0, nowIso());
    return db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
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
          biome: r.biome,
          isSecret: r.isSecret,
          isOrigin: r.isOrigin,
          supportsRts: r.supportsRts,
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
      firstBasePlanetId: firstBaseRow ? firstBaseRow.planet_id : '',
      totalConquered: conqueredRows.length,
      galacticBonuses,
      records,
      activeSieges,
    };
  }

  function getState(accountId) {
    const tx = db.transaction(() => {
      const nowMs = now();
      settleCompletedColonyUpgradesForAccount(accountId, nowMs);
      const expiredPlanetIds = clearExpiredSieges(accountId, nowMs);
      return {
        ok: true,
        siegeExpired: expiredPlanetIds.length > 0,
        expiredSiegePlanetIds: expiredPlanetIds,
        state: hydrateState(accountId, nowMs),
      };
    });
    return tx();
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
      return Math.min(requested, Math.max(1, Math.min(120, verified)));
    }
    return requested;
  }

  function validateBattleNonce(accountId, planetId, expectedKind, rawBattleId, nowMs, { required = requireBattleNonce } = {}) {
    if (rawBattleId === undefined || rawBattleId === null || rawBattleId === '') {
      if (required) {
        return {
          ok: false,
          status: 422,
          body: {
            ok: false,
            code: 'battle_id_required',
            error: 'battleId obrigatório. Inicie a sessão via /api/conquest/start-battle antes de reportar.',
          },
        };
      }
      return { ok: true, session: null, battleId: null };
    }
    if (typeof rawBattleId !== 'string') {
      return { ok: false, status: 422, body: { ok: false, code: 'invalid_battle_id', error: 'battleId inválido.' } };
    }
    const cleanId = rawBattleId.trim();
    if (!cleanId) {
      if (required) {
        return {
          ok: false,
          status: 422,
          body: {
            ok: false,
            code: 'battle_id_required',
            error: 'battleId obrigatório. Inicie a sessão via /api/conquest/start-battle antes de reportar.',
          },
        };
      }
      return { ok: true, session: null, battleId: null };
    }

    prunePendingBattles(nowMs);
    const session = db.prepare('SELECT * FROM conquest_battle_sessions WHERE battle_id = ?').get(cleanId);
    if (!session || nowMs > session.expires_at_ms) {
      return { ok: false, status: 404, body: { ok: false, code: 'battle_not_found', error: 'Sessão de batalha inválida ou expirada.' } };
    }
    if (session.account_id !== accountId) {
      return { ok: false, status: 403, body: { ok: false, code: 'battle_account_mismatch', error: 'battleId não pertence a esta conta.' } };
    }
    if (session.planet_id !== planetId) {
      return { ok: false, status: 409, body: { ok: false, code: 'battle_planet_mismatch', error: 'battleId não corresponde ao planeta informado.' } };
    }
    if (session.session_kind !== expectedKind) {
      return { ok: false, status: 409, body: { ok: false, code: 'battle_kind_mismatch', error: 'battleId não corresponde ao tipo de batalha esperado.' } };
    }
    if (session.used === 1) {
      return { ok: false, status: 409, body: { ok: false, code: 'battle_already_reported', error: 'Este battleId já foi reportado.' } };
    }
    return { ok: true, session, battleId: cleanId };
  }

  function consumeBattleNonce(battleId, accountId) {
    const info = db.prepare(
      'UPDATE conquest_battle_sessions SET used = 1 WHERE battle_id = ? AND account_id = ? AND used = 0',
    ).run(battleId, accountId);
    return info.changes === 1;
  }

  function clearOrbit(accountId, planetIdOrBody) {
    const tx = db.transaction(() => {
      const isObj = typeof planetIdOrBody === 'object' && planetIdOrBody !== null;
      const rawPlanetId = isObj ? planetIdOrBody.planetId : planetIdOrBody;
      const def = getConquestPlanetDef(rawPlanetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado.' } };
      if (def.isOrigin || def.planetId === CHAPTER_01_ORIGIN_PLANET_ID) {
        return {
          status: 422,
          body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não usa limpeza orbital.' },
        };
      }
      if (def.supportsRts === false) {
        return {
          status: 422,
          body: { ok: false, code: 'rts_not_supported', error: `${def.name} não suporta batalha RTS nem conquista planetária.` },
        };
      }
      const rawHeroLevel = isObj && planetIdOrBody.heroLevel !== undefined && planetIdOrBody.heroLevel !== null
        ? planetIdOrBody.heroLevel
        : 1;
      const heroLevel = resolveEffectiveHeroLevel(accountId, rawHeroLevel);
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
      const nextStage = (row.stage === CONQUEST_STAGE.Conquered || row.stage === CONQUEST_STAGE.GroundConquestBattle)
        ? row.stage
        : CONQUEST_STAGE.ReadyForMothershipLanding;
      const nowMs = now();
      db.prepare(`
        UPDATE player_planet_conquests
        SET orbit_cleared = 1, stage = ?, updated_at = ?
        WHERE account_id = ? AND planet_id = ?
      `).run(nextStage, new Date(nowMs).toISOString(), accountId, def.planetId);
      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      const galacticMult = getAccountGalacticMult(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          orbitCleared: true,
          stage: nextStage,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function startBattle(accountId, body = {}, forcedKind = null) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      if (def.isOrigin) {
        return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não usa batalha de conquista.' } };
      }

      const rawKind = forcedKind !== null ? forcedKind : (body.kind !== undefined && body.kind !== null ? body.kind : 'ground');
      const sessionKind = String(rawKind).trim().toLowerCase();
      if (sessionKind !== 'ground' && sessionKind !== 'siege') {
        return { status: 422, body: { ok: false, code: 'invalid_battle_kind', error: 'Tipo de batalha inválido (use ground ou siege).' } };
      }

      if (sessionKind === 'ground' && def.supportsRts === false) {
        return {
          status: 422,
          body: { ok: false, code: 'rts_not_supported', error: `${def.name} não suporta batalha RTS de conquista planetária.` },
        };
      }

      const startedAtMs = now();
      let row;
      if (sessionKind === 'siege') {
        settleCompletedColonyUpgradesForAccount(accountId, startedAtMs);
        clearExpiredSieges(accountId, startedAtMs);
        row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
        if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
          return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Colônia não encontrada para iniciar defesa de cerco.' } };
        }
        if (row.siege_active !== 1) {
          return { status: 409, body: { ok: false, code: 'siege_not_active', error: `Não há cerco ativo em ${def.name}.` } };
        }
      } else {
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
        row = getOrCreateRow(accountId, def.planetId);
        if (row.orbit_cleared !== 1) {
          return {
            status: 409,
            body: {
              ok: false,
              code: 'orbit_not_cleared',
              error: `Rompa primeiro o bloqueio orbital de ${def.name} antes de iniciar a batalha terrestre.`,
            },
          };
        }
      }

      prunePendingBattles(startedAtMs, accountId, 1);
      const battleId = `btl_${crypto.randomBytes(12).toString('hex')}`;
      const expiresAtMs = startedAtMs + BATTLE_NONCE_TTL_MS;
      const startedAtIso = new Date(startedAtMs).toISOString();
      db.prepare(`
        INSERT INTO conquest_battle_sessions (
          battle_id, account_id, planet_id, session_kind, started_at_ms, expires_at_ms, used, created_at
        ) VALUES (?, ?, ?, ?, ?, ?, 0, ?)
      `).run(battleId, accountId, def.planetId, sessionKind, startedAtMs, expiresAtMs, startedAtIso);

      const galacticMult = getAccountGalacticMult(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          battleId,
          kind: sessionKind,
          planetId: def.planetId,
          startedAtMs,
          startedAtIso,
          expiresAtMs,
          minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
          record: serializeRecord(row, startedAtMs, galacticMult),
          state: hydrateState(accountId, startedAtMs),
        },
      };
    });
    return tx();
  }

  function startSiegeBattle(accountId, body = {}) {
    return startBattle(accountId, body, 'siege');
  }

  function reportBattle(accountId, body = {}) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      if (def.isOrigin) {
        return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não usa batalha de conquista.' } };
      }
      if (def.supportsRts === false) {
        return {
          status: 422,
          body: { ok: false, code: 'rts_not_supported', error: `${def.name} não suporta batalha RTS de conquista planetária.` },
        };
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
      const hasProvidedBattleId = body.battleId !== undefined && body.battleId !== null && String(body.battleId).trim() !== '';
      let battleSession = null;
      let usedBattleId = null;
      if (hasProvidedBattleId) {
        const nonceCheck = validateBattleNonce(accountId, def.planetId, 'ground', body.battleId, nowMs, { required: true });
        if (!nonceCheck.ok) {
          return { status: nonceCheck.status, body: nonceCheck.body };
        }
        battleSession = nonceCheck.session;
        usedBattleId = nonceCheck.battleId;
      }

      const row = getOrCreateRow(accountId, def.planetId);
      // Nunca aceita body.orbitCleared === true cego; usa exclusivamente estado autoritativo do DB.
      if (row.orbit_cleared !== 1) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'orbit_not_cleared',
            error: `Rompa primeiro o bloqueio orbital de ${def.name} antes de reportar a batalha terrestre.`,
          },
        };
      }

      if (!hasProvidedBattleId) {
        const nonceCheck = validateBattleNonce(accountId, def.planetId, 'ground', body.battleId, nowMs);
        if (!nonceCheck.ok) {
          return { status: nonceCheck.status, body: nonceCheck.body };
        }
      }

      const isSurrender = body.surrendered === true;
      const isDraw = !isSurrender && body.draw === true;
      const won = !isSurrender && !isDraw && body.won === true;
      const creepsKilled = Math.max(0, Math.min(500, Math.floor(Number(body.creepsKilled) || 0)));
      const relaysCaptured = Math.max(0, Math.min(20, Math.floor(Number(body.relaysCaptured) || 0)));
      const generalsDefeated = Math.max(0, Math.min(10, Math.floor(Number(body.generalsDefeated) || 0)));
      const troopsTrained = Math.max(0, Math.min(200, Math.floor(Number(body.troopsTrained) || 0)));
      const durationSeconds = battleSession
        ? Math.max(0, Math.min(7200, (nowMs - battleSession.started_at_ms) / 1000))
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

      if (usedBattleId && !consumeBattleNonce(usedBattleId, accountId)) {
        return { status: 409, body: { ok: false, code: 'battle_already_reported', error: 'Este battleId já foi reportado.' } };
      }

      const wasAlreadyConquered = row.stage === CONQUEST_STAGE.Conquered;
      const isRepeatWin = won && row.ground_battle_won === 1;
      let defeatRewardSuppressed = false;
      let suppressedReason = SUPPRESSED_NONE;
      let rewards;

      if (isSurrender || isDraw) {
        defeatRewardSuppressed = true;
        suppressedReason = isSurrender ? SUPPRESSED_SURRENDER : SUPPRESSED_DRAW;
        rewards = zeroBattleRewards();
      } else if (!won) {
        pruneDefeatCooldowns(nowMs);
        const cdRow = db.prepare(
          'SELECT last_reward_at_ms FROM conquest_defeat_cooldowns WHERE account_id = ? AND planet_id = ?',
        ).get(accountId, def.planetId);
        const lastDefeatMs = cdRow ? Number(cdRow.last_reward_at_ms) : -Infinity;
        if (durationSeconds < MIN_DEFEAT_REWARD_SECONDS) {
          defeatRewardSuppressed = true;
          suppressedReason = SUPPRESSED_TOO_FAST;
          rewards = zeroBattleRewards();
        } else if ((nowMs - lastDefeatMs) < DEFEAT_REWARD_COOLDOWN_MS) {
          defeatRewardSuppressed = true;
          suppressedReason = SUPPRESSED_COOLDOWN;
          rewards = zeroBattleRewards();
        } else {
          rewards = computeBattleRewards(def, false, {
            creepsKilled,
            relaysCaptured,
            generalsDefeated,
            troopsTrained,
            durationSeconds,
          });
          db.prepare(`
            INSERT OR REPLACE INTO conquest_defeat_cooldowns (account_id, planet_id, last_reward_at_ms, updated_at)
            VALUES (?, ?, ?, ?)
          `).run(accountId, def.planetId, nowMs, new Date(nowMs).toISOString());
        }
      } else {
        const fullRewards = computeBattleRewards(def, true, {
          creepsKilled,
          relaysCaptured,
          generalsDefeated,
          troopsTrained,
          durationSeconds,
        });
        rewards = isRepeatWin ? scaleRepeatVictoryRewards(fullRewards) : fullRewards;
      }

      const lootOutcome = won ? 'victory' : (isSurrender ? 'surrender' : (isDraw ? 'draw' : 'defeat'));
      const lootResult = rollBattleLoot({
        outcome: lootOutcome,
        telemetry: buildLootTelemetry(body, def, {
          battleId: usedBattleId || (typeof body.battleId === 'string' ? body.battleId.trim() : ''),
          durationSeconds,
          creepsKilled,
          relaysCaptured,
          generalsDefeated,
          troopsTrained,
        }),
        isFirstClear: won && !isRepeatWin,
        isRepeatSkirmish: isRepeatWin,
        isSiegeDefense: false,
        defeatSuppressed: defeatRewardSuppressed,
        suppressedReason,
      });

      const nextOrbit = 1;
      const nextGroundWon = row.ground_battle_won === 1 || won ? 1 : 0;
      const nextWins = row.ground_battles_won_count + (won ? 1 : 0);
      const nextStage = wasAlreadyConquered
        ? CONQUEST_STAGE.Conquered
        : (won ? CONQUEST_STAGE.ReadyForMothershipLanding : CONQUEST_STAGE.GroundConquestBattle);
      const countedCreeps = defeatRewardSuppressed ? 0 : creepsKilled;
      const countedGenerals = defeatRewardSuppressed ? 0 : generalsDefeated;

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
      `).run(nextOrbit, nextGroundWon, nextWins, nextStage, countedCreeps, countedGenerals, new Date(nowMs).toISOString(), accountId, def.planetId);

      const updated = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      const galacticMult = getAccountGalacticMult(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          won,
          draw: isDraw,
          surrendered: isSurrender,
          groundBattleWon: nextGroundWon === 1,
          alreadyConquered: wasAlreadyConquered,
          wasAlreadyConquered,
          repeatVictory: isRepeatWin,
          defeatRewardSuppressed,
          suppressedReason: lootResult.suppressedReason,
          minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
          durationSeconds,
          ...(usedBattleId ? { battleId: usedBattleId } : {}),
          hasReward: Boolean(
            rewards.sovereigns > 0 || rewards.metals > 0 || rewards.minerals > 0 || rewards.organic > 0 || rewards.crystalDust > 0,
          ),
          rewards,
          hasLoot: lootResult.hasLoot,
          rank: lootResult.rank,
          rankScore: lootResult.rankScore,
          stars: lootResult.stars,
          xpAwarded: lootResult.xpAwarded,
          jpAwarded: lootResult.jpAwarded,
          loot: lootResult.loot,
          seedKey: lootResult.seedKey,
          record: serializeRecord(updated, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function foundColony(accountId, body = {}) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      if (def.isOrigin || def.planetId === CHAPTER_01_ORIGIN_PLANET_ID) {
        return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn não pode ser colonizado como Base Planetária.' } };
      }
      if (def.supportsRts === false) {
        return {
          status: 422,
          body: { ok: false, code: 'rts_not_supported', error: `${def.name} não suporta batalha RTS nem fundação de colônia planetária.` },
        };
      }

      const row = getOrCreateRow(accountId, def.planetId);
      const strictBounds = body.allowRelocate === true;
      const parsedX = parseTileCoord(body.tileX, row.landing_tile_x, { strictBounds });
      const parsedZ = parseTileCoord(body.tileZ, row.landing_tile_z, { strictBounds });
      if (!parsedX.ok || !parsedZ.ok) {
        const outOfBounds = parsedX.reason === 'out_of_bounds' || parsedZ.reason === 'out_of_bounds';
        return {
          status: 422,
          body: {
            ok: false,
            code: 'invalid_tile_coords',
            error: outOfBounds
              ? `Coordenadas tileX/tileZ fora do limite permitido (-${OPEN_WORLD_HALF_TILES}..${OPEN_WORLD_HALF_TILES}).`
              : 'Coordenadas tileX/tileZ inválidas. Informe números finitos.',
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
            hasReward: false,
            reward: null,
            rewards: zeroBattleRewards(),
            record: serializeRecord(currentRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      const hasExplicitHeroLevel = body.heroLevel !== undefined && body.heroLevel !== null;
      const verifiedHeroLevel = readVerifiedAccountHeroLevel(accountId);
      const heroLevel = hasExplicitHeroLevel
        ? resolveEffectiveHeroLevel(accountId, body.heroLevel)
        : (verifiedHeroLevel !== null ? Math.max(1, Math.min(120, verifiedHeroLevel)) : 1);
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

      const ready = row.orbit_cleared === 1
        && row.ground_battle_won === 1
        && (row.stage === CONQUEST_STAGE.ReadyForMothershipLanding || row.stage === CONQUEST_STAGE.GroundConquestBattle);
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
          relocated: false,
          planetId: def.planetId,
          tileX,
          tileZ,
          isFirstBase,
          colonyLevel: 1,
          conqueredOrder,
          hasReward: true,
          reward,
          rewards: reward,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function upgradeColony(accountId, body = {}, opts = {}) {
    const allowInstant = opts?.allowInstant === true;
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      if (def.isOrigin || def.planetId === CHAPTER_01_ORIGIN_PLANET_ID) {
        return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não possui colônia RTS para evoluir.' } };
      }
      if (def.supportsRts === false) {
        return { status: 422, body: { ok: false, code: 'rts_not_supported', error: `${def.name} não suporta batalha RTS nem evolução de colônia.` } };
      }

      const nowMs = now();
      const iso = new Date(nowMs).toISOString();
      // Primeiro conclui qualquer upgrade vencido (liquidando ciclos no nível antigo) e depois cercos expirados.
      settleCompletedColonyUpgradesForAccount(accountId, nowMs);
      clearExpiredSieges(accountId, nowMs);

      const row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
        return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Conquiste este planeta primeiro para evoluir a colônia.' } };
      }

      const galacticMult = getAccountGalacticMult(accountId);
      if (
        row.upgrading_target_level !== null
        && row.upgrading_target_level !== undefined
        && Number.isFinite(Number(row.upgrade_completes_at_ms))
        && nowMs < Number(row.upgrade_completes_at_ms)
      ) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'upgrade_in_progress',
            error: 'Já existe um upgrade de colônia em andamento.',
            record: serializeRecord(row, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      if (row.colony_level >= MAX_COLONY_LEVEL) {
        return { status: 422, body: { ok: false, code: 'max_level_reached', error: `Colônia já está no nível máximo (Nv. ${MAX_COLONY_LEVEL}).` } };
      }

      const cost = computeColonyUpgradeCost(row.colony_level);
      // Nota (P0 #2): quando não há linha em conquest_wallet_ledger, body.wallet permanece
      // client-advisory porque a carteira do jogador ainda reside no save JSON cifrado.
      const ledgerRow = db.prepare('SELECT * FROM conquest_wallet_ledger WHERE account_id = ?').get(accountId);
      const hasClientWallet = body.wallet !== undefined && body.wallet !== null;
      let parsedClientWallet = null;
      if (hasClientWallet) {
        parsedClientWallet = validateClientWallet(body.wallet);
        if (!parsedClientWallet.ok) {
          return {
            status: 400,
            body: {
              ok: false,
              code: 'invalid_wallet',
              error: 'Valores inválidos em body.wallet.',
              cost,
            },
          };
        }
      }

      if (ledgerRow) {
        if (
          ledgerRow.sovereigns < cost.sovereigns
          || ledgerRow.metals < cost.metals
          || ledgerRow.minerals < cost.minerals
          || ledgerRow.organic < cost.organic
        ) {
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
      } else {
        if (!hasClientWallet) {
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
        const w = parsedClientWallet.value;
        if (
          w.sovereigns < cost.sovereigns
          || w.metals < cost.metals
          || w.minerals < cost.minerals
          || w.organic < cost.organic
        ) {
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
      }

      const nextLevel = row.colony_level + 1;
      const instant = allowInstant && body.instant === true;
      const durationSeconds = getColonyUpgradeDurationSeconds(nextLevel);
      const completesAtMs = nowMs + durationSeconds * 1000;
      const settled = computeSiegeWindowSettlement(row, def, nowMs, galacticMult);
      const nextCollectedMs = settled.cycles > 0 ? settled.nextLastCollectedMs : row.production_last_collected_ms;

      const upgradeInfo = instant
        ? db.prepare(`
          UPDATE player_planet_conquests
          SET colony_level = ?,
              upgrading_target_level = NULL,
              upgrade_started_at_ms = NULL,
              upgrade_completes_at_ms = NULL,
              accumulated_sovereigns = ?,
              accumulated_metals = ?,
              accumulated_minerals = ?,
              accumulated_organic = ?,
              production_last_collected_ms = ?,
              updated_at = ?
          WHERE account_id = ? AND planet_id = ? AND upgrading_target_level IS NULL
        `).run(
          nextLevel,
          settled.totalSovereigns,
          settled.totalMetals,
          settled.totalMinerals,
          settled.totalOrganic,
          nextCollectedMs,
          iso,
          accountId,
          def.planetId,
        )
        : db.prepare(`
          UPDATE player_planet_conquests
          SET upgrading_target_level = ?,
              upgrade_started_at_ms = ?,
              upgrade_completes_at_ms = ?,
              accumulated_sovereigns = ?,
              accumulated_metals = ?,
              accumulated_minerals = ?,
              accumulated_organic = ?,
              production_last_collected_ms = ?,
              updated_at = ?
          WHERE account_id = ? AND planet_id = ? AND upgrading_target_level IS NULL
        `).run(
          nextLevel,
          nowMs,
          completesAtMs,
          settled.totalSovereigns,
          settled.totalMetals,
          settled.totalMinerals,
          settled.totalOrganic,
          nextCollectedMs,
          iso,
          accountId,
          def.planetId,
        );

      if (upgradeInfo.changes !== 1) {
        const latestRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
        return {
          status: 409,
          body: {
            ok: false,
            code: 'upgrade_in_progress',
            error: 'Já existe um upgrade de colônia em andamento.',
            record: serializeRecord(latestRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      let newWallet = null;
      if (ledgerRow) {
        const deductInfo = db.prepare(`
          UPDATE conquest_wallet_ledger
          SET sovereigns = sovereigns - ?,
              metals = metals - ?,
              minerals = minerals - ?,
              organic = organic - ?,
              updated_at_iso = ?
          WHERE account_id = ?
            AND sovereigns >= ?
            AND metals >= ?
            AND minerals >= ?
            AND organic >= ?
        `).run(
          cost.sovereigns,
          cost.metals,
          cost.minerals,
          cost.organic,
          iso,
          accountId,
          cost.sovereigns,
          cost.metals,
          cost.minerals,
          cost.organic,
        );
        if (deductInfo.changes !== 1) {
          const rollbackErr = new Error('cannot_afford');
          rollbackErr.txResult = {
            status: 422,
            body: {
              ok: false,
              code: 'cannot_afford',
              error: `Recursos insuficientes para evoluir colônia para Nv. ${nextLevel}.`,
              cost,
            },
          };
          throw rollbackErr;
        }
        const updatedLedger = db.prepare('SELECT sovereigns, metals, minerals, organic FROM conquest_wallet_ledger WHERE account_id = ?').get(accountId);
        newWallet = {
          sovereigns: updatedLedger.sovereigns,
          metals: updatedLedger.metals,
          minerals: updatedLedger.minerals,
          organic: updatedLedger.organic,
        };
      }

      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      const hasNextUpgradeCost = nextLevel < MAX_COLONY_LEVEL;
      const startedAtIso = instant ? '' : new Date(nowMs).toISOString();
      const completesAtIso = instant ? '' : new Date(completesAtMs).toISOString();
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          colonyLevel: updatedRow.colony_level,
          upgrading: !instant,
          upgradingTargetLevel: instant ? 0 : nextLevel,
          upgradeDurationSeconds: instant ? 0 : durationSeconds,
          upgradeStartedAtIso: startedAtIso,
          upgradeCompletesAtIso: completesAtIso,
          cost,
          ...(newWallet ? { newWallet } : {}),
          hasNextUpgradeCost,
          nextUpgradeCost: hasNextUpgradeCost ? computeColonyUpgradeCost(nextLevel) : null,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    try {
      return tx();
    } catch (err) {
      if (err?.txResult) return err.txResult;
      throw err;
    }
  }

  function cancelColonyUpgrade(accountId, body = {}) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      if (def.isOrigin || def.planetId === CHAPTER_01_ORIGIN_PLANET_ID) {
        return { status: 422, body: { ok: false, code: 'origin_planet_locked', error: 'Khar-Dûn é o planeta de origem e não possui colônia RTS para cancelar upgrade.' } };
      }
      if (def.supportsRts === false) {
        return { status: 422, body: { ok: false, code: 'rts_not_supported', error: `${def.name} não suporta batalha RTS nem colônia planetária.` } };
      }

      const nowMs = now();
      const iso = new Date(nowMs).toISOString();
      settleCompletedColonyUpgradesForAccount(accountId, nowMs);
      clearExpiredSieges(accountId, nowMs);

      const row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
        return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Conquiste este planeta primeiro para cancelar o upgrade.' } };
      }

      const galacticMult = getAccountGalacticMult(accountId);
      if (
        row.upgrading_target_level === null
        || row.upgrading_target_level === undefined
        || !Number.isFinite(Number(row.upgrade_completes_at_ms))
        || nowMs >= Number(row.upgrade_completes_at_ms)
      ) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'no_upgrade_in_progress',
            error: 'Não há upgrade de colônia em andamento para cancelar.',
            record: serializeRecord(row, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      const canceledTargetLevel = Number(row.upgrading_target_level);
      const clearInfo = db.prepare(`
        UPDATE player_planet_conquests
        SET upgrading_target_level = NULL,
            upgrade_started_at_ms = NULL,
            upgrade_completes_at_ms = NULL,
            updated_at = ?
        WHERE account_id = ? AND planet_id = ? AND upgrading_target_level IS NOT NULL
      `).run(iso, accountId, def.planetId);
      if (clearInfo.changes !== 1) {
        const latestRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
        return {
          status: 409,
          body: {
            ok: false,
            code: 'no_upgrade_in_progress',
            error: 'Não há upgrade de colônia em andamento para cancelar.',
            record: serializeRecord(latestRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      const cost = computeColonyUpgradeCost(Math.max(1, canceledTargetLevel - 1));
      const refund = computeColonyUpgradeRefund(cost);
      let newWallet = null;
      const ledgerRow = db.prepare('SELECT * FROM conquest_wallet_ledger WHERE account_id = ?').get(accountId);
      if (ledgerRow) {
        db.prepare(`
          UPDATE conquest_wallet_ledger
          SET sovereigns = sovereigns + ?,
              metals = metals + ?,
              minerals = minerals + ?,
              organic = organic + ?,
              updated_at_iso = ?
          WHERE account_id = ?
        `).run(refund.sovereigns, refund.metals, refund.minerals, refund.organic, iso, accountId);
        const updatedLedger = db.prepare('SELECT sovereigns, metals, minerals, organic FROM conquest_wallet_ledger WHERE account_id = ?').get(accountId);
        newWallet = {
          sovereigns: updatedLedger.sovereigns,
          metals: updatedLedger.metals,
          minerals: updatedLedger.minerals,
          organic: updatedLedger.organic,
        };
      }

      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          canceledTargetLevel,
          refund,
          ...(newWallet ? { newWallet } : {}),
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function collectTributes(accountId, body = {}) {
    const tx = db.transaction(() => {
      const rawPlanetId = body.planetId;
      let targetPlanetId = null;
      if (rawPlanetId !== undefined && rawPlanetId !== null) {
        if (typeof rawPlanetId !== 'string' || rawPlanetId.trim() === '') {
          return {
            status: 400,
            body: { ok: false, code: 'invalid_planet_id', error: 'planetId inválido.' },
          };
        }
        targetPlanetId = rawPlanetId.trim().toLowerCase();
      }
      if (targetPlanetId && !getConquestPlanetDef(targetPlanetId)) {
        return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      }

      const nowMs = now();
      settleCompletedColonyUpgradesForAccount(accountId, nowMs);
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
        const total = computeSiegeWindowSettlement(row, def, nowMs, galacticMult);
        const sov = total.totalSovereigns;
        const met = total.totalMetals;
        const min = total.totalMinerals;
        const org = total.totalOrganic;
        const hasAny = sov > 0 || met > 0 || min > 0 || org > 0;
        if (!hasAny) continue;

        const nextLastMs = total.cycles > 0 ? total.nextLastCollectedMs : row.production_last_collected_ms;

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
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado.' } };

      const parsedStrength = parseFiniteParam(strength, 1, 1, 5, { integer: true });
      if (!parsedStrength.ok) {
        return {
          status: 422,
          body: { ok: false, code: 'invalid_siege_strength', error: 'strength deve ser um inteiro entre 1 e 5.' },
        };
      }
      const parsedDuration = parseFiniteParam(durationSeconds, 1800, 60, 7 * 24 * 3600);
      if (!parsedDuration.ok) {
        return {
          status: 422,
          body: { ok: false, code: 'invalid_siege_duration', error: 'durationSeconds deve estar entre 60 e 604800 segundos.' },
        };
      }

      const nowMs = now();
      settleCompletedColonyUpgradesForAccount(accountId, nowMs);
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
      if (siegeCooldownMs > 0 && row.siege_last_resolved_at_iso) {
        const lastResolvedMs = Date.parse(row.siege_last_resolved_at_iso);
        if (Number.isFinite(lastResolvedMs) && (nowMs - lastResolvedMs) < siegeCooldownMs) {
          const retryAfterSec = Math.max(1, Math.ceil((siegeCooldownMs - (nowMs - lastResolvedMs)) / 1000));
          return {
            status: 429,
            body: {
              ok: false,
              code: 'siege_cooldown',
              retryAfterSec,
              error: `Aguarde ${retryAfterSec}s antes de iniciar outro cerco em ${def.name}.`,
            },
          };
        }
      }

      const str = parsedStrength.value;
      const safeDurationSeconds = Math.floor(parsedDuration.value);
      const startIso = new Date(nowMs).toISOString();
      const expIso = new Date(nowMs + safeDurationSeconds * 1000).toISOString();
      const info = db.prepare(`
        UPDATE player_planet_conquests
        SET siege_active = 1, siege_strength = ?, siege_started_at_iso = ?, siege_expires_at_iso = ?, updated_at = ?
        WHERE account_id = ? AND planet_id = ? AND stage = ? AND siege_active = 0
      `).run(str, startIso, expIso, startIso, accountId, def.planetId, CONQUEST_STAGE.Conquered);
      if (info.changes !== 1) {
        return {
          status: 409,
          body: { ok: false, code: 'siege_already_active', error: `Já existe um cerco ativo em ${def.name}.` },
        };
      }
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
    });
    return tx();
  }

  function resolveSiege(accountId, body = {}) {
    const tx = db.transaction(() => {
      const def = getConquestPlanetDef(body.planetId);
      if (!def) return { status: 404, body: { ok: false, code: 'planet_not_found', error: 'Planeta não encontrado no catálogo.' } };
      const nowMs = now();
      backfillZeroProductionTimestamps(accountId, nowMs);
      const initialRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      if (
        initialRow
        && initialRow.stage === CONQUEST_STAGE.Conquered
        && initialRow.siege_active === 1
        && initialRow.siege_expires_at_iso
        && initialRow.upgrading_target_level !== null
        && initialRow.upgrading_target_level !== undefined
        && Number.isFinite(Number(initialRow.upgrade_completes_at_ms))
      ) {
        const initExpMs = Date.parse(initialRow.siege_expires_at_iso);
        const initCompletesMs = Number(initialRow.upgrade_completes_at_ms);
        if (Number.isFinite(initExpMs) && nowMs >= initExpMs && initExpMs < initCompletesMs && initCompletesMs <= nowMs) {
          const initGalacticMult = getAccountGalacticMult(accountId);
          settleAndClearSiegeRow(initialRow, initGalacticMult, Math.min(nowMs, initExpMs), nowMs);
          settleCompletedColonyUpgradesForAccount(accountId, nowMs);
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
              hasReward: false,
              minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
              rewards: zeroBattleRewards(),
              ...emptyLootFields(),
              record: serializeRecord(updatedRow, nowMs, initGalacticMult),
              state: hydrateState(accountId, nowMs),
            },
          };
        }
      }
      settleCompletedColonyUpgradesForAccount(accountId, nowMs);
      const row = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      if (!row || row.stage !== CONQUEST_STAGE.Conquered) {
        return { status: 409, body: { ok: false, code: 'colony_not_founded', error: 'Colônia não encontrada para resolver cerco.' } };
      }

      const isSurrender = body.surrendered === true;
      const isDraw = !isSurrender && body.draw === true;
      const won = !isSurrender && !isDraw && body.won === true;
      const galacticMult = getAccountGalacticMult(accountId);
      const zeroSiegeRewards = zeroBattleRewards();

      const expMs = row.siege_expires_at_iso ? Date.parse(row.siege_expires_at_iso) : NaN;
      const isExpired = row.siege_active === 1 && Number.isFinite(expMs) && nowMs >= expMs;
      if (isExpired) {
        settleAndClearSiegeRow(row, galacticMult, Math.min(nowMs, expMs), nowMs);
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
            hasReward: false,
            minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
            rewards: zeroSiegeRewards,
            ...emptyLootFields(),
            record: serializeRecord(updatedRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      if (row.siege_active !== 1) {
        if (body.battleId !== undefined && body.battleId !== null && String(body.battleId).trim() !== '') {
          const check = validateBattleNonce(accountId, def.planetId, 'siege', body.battleId, nowMs, { required: false });
          if (!check.ok && check.status === 403) {
            return { status: check.status, body: check.body };
          }
        }
        clearExpiredSieges(accountId, nowMs);
        const latestRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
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
            hasReward: false,
            minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
            rewards: zeroSiegeRewards,
            ...emptyLootFields(),
            record: serializeRecord(latestRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      const nonceCheck = validateBattleNonce(accountId, def.planetId, 'siege', body.battleId, nowMs);
      if (!nonceCheck.ok) {
        return { status: nonceCheck.status, body: nonceCheck.body };
      }
      const battleSession = nonceCheck.session;
      const usedBattleId = nonceCheck.battleId;
      const durationSeconds = battleSession
        ? Math.max(0, Math.min(7200, (nowMs - battleSession.started_at_ms) / 1000))
        : Math.max(0, Math.min(7200, Number(body.durationSeconds) || 0));
      if (won && durationSeconds < MIN_BATTLE_DURATION_SECONDS) {
        return {
          status: 422,
          body: {
            ok: false,
            code: 'battle_too_fast',
            minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
            error: `Duração mínima de defesa de cerco não atingida (${durationSeconds}s < ${MIN_BATTLE_DURATION_SECONDS}s).`,
          },
        };
      }

      if (usedBattleId && !consumeBattleNonce(usedBattleId, accountId)) {
        return { status: 409, body: { ok: false, code: 'battle_already_reported', error: 'Este battleId já foi reportado.' } };
      }

      // Atualização atômica condicional (WHERE siege_active = 1) + liquidação dos ciclos do cerco em 0.5x antes de limpar
      const cleared = settleAndClearSiegeRow(row, galacticMult, nowMs, nowMs);
      if (!cleared) {
        const latestRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
        return {
          status: 200,
          body: {
            ok: true,
            planetId: def.planetId,
            won,
            siegeCleared: false,
            siegeExpired: false,
            alreadyResolved: true,
            colonyRetained: true,
            hasReward: false,
            minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
            rewards: zeroSiegeRewards,
            ...emptyLootFields(),
            record: serializeRecord(latestRow, nowMs, galacticMult),
            state: hydrateState(accountId, nowMs),
          },
        };
      }

      const rewards = won
        ? computeSiegeVictoryRewards(def, row.colony_level, row.siege_strength)
        : zeroSiegeRewards;
      const creepsKilled = Math.max(0, Math.min(500, Math.floor(Number(body.creepsKilled) || 0)));
      const relaysCaptured = Math.max(0, Math.min(20, Math.floor(Number(body.relaysCaptured) || 0)));
      const generalsDefeated = Math.max(0, Math.min(10, Math.floor(Number(body.generalsDefeated) || 0)));
      const troopsTrained = Math.max(0, Math.min(200, Math.floor(Number(body.troopsTrained) || 0)));
      const suppressedReason = isSurrender
        ? SUPPRESSED_SURRENDER
        : (isDraw ? SUPPRESSED_DRAW : (!won && durationSeconds < MIN_DEFEAT_REWARD_SECONDS ? SUPPRESSED_TOO_FAST : SUPPRESSED_NONE));
      const defeatSuppressed = !won && (isSurrender || isDraw || durationSeconds < MIN_DEFEAT_REWARD_SECONDS);
      const lootOutcome = won ? 'victory' : (isSurrender ? 'surrender' : (isDraw ? 'draw' : 'defeat'));
      const lootResult = rollBattleLoot({
        outcome: lootOutcome,
        telemetry: buildLootTelemetry(body, def, {
          battleId: usedBattleId || (typeof body.battleId === 'string' ? body.battleId.trim() : ''),
          durationSeconds,
          creepsKilled,
          relaysCaptured,
          generalsDefeated,
          troopsTrained,
        }),
        isSiegeDefense: true,
        siegeStrength: row.siege_strength,
        defeatSuppressed,
        suppressedReason,
      });

      clearExpiredSieges(accountId, nowMs);

      const updatedRow = db.prepare('SELECT * FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?').get(accountId, def.planetId);
      return {
        status: 200,
        body: {
          ok: true,
          planetId: def.planetId,
          won,
          draw: isDraw,
          surrendered: isSurrender,
          siegeCleared: won,
          siegeExpired: false,
          alreadyResolved: false,
          colonyRetained: true,
          hasReward: Boolean(won && rewards.sovereigns > 0),
          suppressedReason: lootResult.suppressedReason,
          minDurationSeconds: MIN_BATTLE_DURATION_SECONDS,
          ...(usedBattleId ? { battleId: usedBattleId } : {}),
          rewards,
          hasLoot: lootResult.hasLoot,
          rank: lootResult.rank,
          rankScore: lootResult.rankScore,
          stars: lootResult.stars,
          xpAwarded: lootResult.xpAwarded,
          jpAwarded: lootResult.jpAwarded,
          loot: lootResult.loot,
          seedKey: lootResult.seedKey,
          record: serializeRecord(updatedRow, nowMs, galacticMult),
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  function resetAccount(accountId) {
    const tx = db.transaction(() => {
      const nowMs = now();
      const deleted = db.prepare('DELETE FROM player_planet_conquests WHERE account_id = ?').run(accountId);
      const clearedRecords = Number(deleted?.changes) || 0;
      clearAccountState(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          reset: true,
          clearedRecords,
          state: hydrateState(accountId, nowMs),
        },
      };
    });
    return tx();
  }

  return {
    getState,
    clearOrbit,
    startBattle,
    startSiegeBattle,
    reportBattle,
    foundColony,
    upgradeColony,
    cancelColonyUpgrade,
    settleCompletedColonyUpgradesForAccount,
    collectTributes,
    triggerSiege,
    resolveSiege,
    resetAccount,
    sweepExpiredSieges,
    clearAccountState,
    prunePendingBattles,
    getIdempotencyResponse,
    saveIdempotencyResponse,
    pruneIdempotencyKeys,
  };
}

const CONQUEST_ROUTE_METHODS = Object.freeze({
  '/api/conquest/state': Object.freeze(['GET']),
  '/api/conquest/clear-orbit': Object.freeze(['POST']),
  '/api/conquest/start-battle': Object.freeze(['POST']),
  '/api/conquest/start-siege-battle': Object.freeze(['POST']),
  '/api/conquest/report-battle': Object.freeze(['POST']),
  '/api/conquest/found-colony': Object.freeze(['POST']),
  '/api/conquest/upgrade-colony': Object.freeze(['POST']),
  '/api/conquest/cancel-colony-upgrade': Object.freeze(['POST']),
  '/api/conquest/collect-tributes': Object.freeze(['POST']),
  '/api/conquest/trigger-siege': Object.freeze(['POST']),
  '/api/conquest/resolve-siege': Object.freeze(['POST']),
  '/api/conquest/reset': Object.freeze(['POST']),
});

export function createPlanetConquestHttpHandler(accountStore, conquestStore, options = {}) {
  const limiter = options.limiter || createRateLimiter();

  return async function handlePlanetConquestHttp(req, res, pathname, url) {
    if (pathname !== '/api/conquest' && !pathname.startsWith('/api/conquest/')) return false;

    const isTriggerSiege = pathname === '/api/conquest/trigger-siege' && req.method === 'POST';
    const devEnabled = process.env.PD_ENABLE_DEV_ROUTES === '1';
    const expectedKey = String(options.internalKey || process.env.PD_INTERNAL_API_KEY || process.env.PD_INTERNAL_KEY || process.env.INTERNAL_API_KEY || '');
    const providedKey = typeof req.headers['x-internal-key'] === 'string' ? req.headers['x-internal-key'] : '';
    const keyValid = expectedKey.length > 0 && timingSafeEqualsStr(providedKey, expectedKey);
    const internalAuthorized = isTriggerSiege && (devEnabled || keyValid);

    const mAuth = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(req.headers.authorization || '');
    const auth = mAuth ? accountStore.authenticate(mAuth[1]) : null;
    if (!auth && !internalAuthorized) {
      sendJson(res, 401, { ok: false, code: 'unauthorized', error: 'Autenticação Bearer obrigatória.' });
      return true;
    }

    const rlKey = auth ? `conquest:${auth.account.id}` : `conquest:internal:${req.socket?.remoteAddress || 'local'}`;
    const rl = limiter.hit(rlKey, 120, 10_000);
    if (!rl.allowed) {
      const retryAfterSec = Math.max(1, Math.ceil(Number(rl.retryAfterSec) || 1));
      sendJson(
        res,
        429,
        { ok: false, code: 'rate_limited', retryAfterSec, error: 'Muitas requisições de conquista. Aguarde.' },
        { 'Retry-After': String(retryAfterSec) },
      );
      return true;
    }

    const allowedMethods = CONQUEST_ROUTE_METHODS[pathname];
    if (!allowedMethods) {
      sendJson(res, 404, { ok: false, code: 'not_found', error: 'Rota de conquista não encontrada.' });
      return true;
    }
    if (!allowedMethods.includes(req.method)) {
      sendJson(
        res,
        405,
        { ok: false, code: 'method_not_allowed', error: `Método ${req.method} não permitido para esta rota.` },
        { Allow: allowedMethods.join(', ') },
      );
      return true;
    }

    try {
      if (req.method === 'GET' && pathname === '/api/conquest/state') {
        const accountId = auth.account.id;
        const requestedAccountId = url?.searchParams?.get('accountId');
        if (requestedAccountId && requestedAccountId !== accountId) {
          sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
          return true;
        }
        sendJson(res, 200, conquestStore.getState(accountId));
        return true;
      }

      if (pathname === '/api/conquest/trigger-siege' && !internalAuthorized) {
        sendJson(res, 403, {
          ok: false,
          code: 'forbidden_internal_route',
          error: 'Rota interna de cerco restrita ao servidor/admin.',
        });
        return true;
      }

      const body = await readJsonBody(req);
      let accountId = auth ? auth.account.id : '';

      if (pathname === '/api/conquest/trigger-siege' && internalAuthorized) {
        const queryAccountId = url?.searchParams?.get('accountId')?.trim() || '';
        const bodyAccountId = body.accountId !== undefined && body.accountId !== null ? String(body.accountId).trim() : '';
        if (queryAccountId && bodyAccountId && queryAccountId !== bodyAccountId) {
          sendJson(res, 400, { ok: false, code: 'account_mismatch', error: 'accountId na query diverge do corpo.' });
          return true;
        }
        accountId = bodyAccountId || queryAccountId || accountId;
        if (!accountId) {
          sendJson(res, 400, { ok: false, code: 'account_id_required', error: 'Informe body.accountId ou query accountId para acionar cerco interno.' });
          return true;
        }
      } else if (body.accountId && String(body.accountId) !== accountId) {
        sendJson(res, 403, { ok: false, code: 'account_mismatch', error: 'accountId não corresponde à sessão autenticada.' });
        return true;
      }

      const rawIdempotencyKey = req.headers['idempotency-key'];
      let idempotencyKey = '';
      if (rawIdempotencyKey !== undefined && rawIdempotencyKey !== null) {
        if (typeof rawIdempotencyKey !== 'string') {
          sendJson(res, 400, { ok: false, code: 'invalid_idempotency_key', error: 'Header Idempotency-Key inválido.' });
          return true;
        }
        const trimmedKey = rawIdempotencyKey.trim();
        if (trimmedKey.length > MAX_IDEMPOTENCY_KEY_LENGTH || /[\x00-\x1F\x7F]/.test(trimmedKey)) {
          sendJson(res, 400, {
            ok: false,
            code: 'invalid_idempotency_key',
            error: `Header Idempotency-Key deve ter até ${MAX_IDEMPOTENCY_KEY_LENGTH} caracteres imprimíveis.`,
          });
          return true;
        }
        idempotencyKey = trimmedKey;
      }

      if (idempotencyKey && typeof conquestStore.getIdempotencyResponse === 'function') {
        const cached = conquestStore.getIdempotencyResponse(accountId, idempotencyKey, pathname);
        if (cached) {
          sendJson(res, cached.status, cached.body, { 'X-Idempotency-Replayed': 'true' });
          return true;
        }
      }

      let out = null;
      if (pathname === '/api/conquest/clear-orbit') {
        out = conquestStore.clearOrbit(accountId, body);
      } else if (pathname === '/api/conquest/start-battle') {
        out = conquestStore.startBattle(accountId, body);
      } else if (pathname === '/api/conquest/start-siege-battle') {
        out = conquestStore.startSiegeBattle(accountId, body);
      } else if (pathname === '/api/conquest/report-battle') {
        out = conquestStore.reportBattle(accountId, body);
      } else if (pathname === '/api/conquest/found-colony') {
        out = conquestStore.foundColony(accountId, body);
      } else if (pathname === '/api/conquest/upgrade-colony') {
        const sanitizedBody = { ...body };
        delete sanitizedBody.instant;
        out = conquestStore.upgradeColony(accountId, sanitizedBody);
      } else if (pathname === '/api/conquest/cancel-colony-upgrade') {
        out = conquestStore.cancelColonyUpgrade(accountId, body);
      } else if (pathname === '/api/conquest/collect-tributes') {
        out = conquestStore.collectTributes(accountId, body);
      } else if (pathname === '/api/conquest/trigger-siege') {
        out = conquestStore.triggerSiege(accountId, body.planetId, body.strength, body.durationSeconds);
      } else if (pathname === '/api/conquest/resolve-siege') {
        out = conquestStore.resolveSiege(accountId, body);
      } else if (pathname === '/api/conquest/reset') {
        out = conquestStore.resetAccount(accountId);
      }

      if (out) {
        if (
          idempotencyKey
          && typeof conquestStore.saveIdempotencyResponse === 'function'
          && out.status >= 200
          && out.status < 500
          && out.status !== 401
          && out.status !== 403
          && out.status !== 408
          && out.status !== 429
        ) {
          conquestStore.saveIdempotencyResponse(accountId, idempotencyKey, pathname, out.status, out.body);
        }
        const extraHeaders = {};
        if (out.status === 429) {
          const retryAfterSec = Math.max(1, Math.ceil(Number(out.body?.retryAfterSec) || 1));
          extraHeaders['Retry-After'] = String(retryAfterSec);
          if (out.body && typeof out.body === 'object' && out.body.retryAfterSec === undefined) {
            out.body.retryAfterSec = retryAfterSec;
          }
        }
        sendJson(res, out.status, out.body, extraHeaders);
        return true;
      }
      sendJson(res, 404, { ok: false, code: 'not_found', error: 'Rota de conquista não encontrada.' });
      return true;
    } catch (err) {
      if (err && Number.isInteger(err.status) && err.status >= 400 && err.status < 500) {
        sendJson(res, err.status, {
          ok: false,
          code: err.code || 'bad_request',
          error: err.message || 'Requisição inválida.',
        });
        return true;
      }
      sendJson(res, 500, {
        ok: false,
        code: 'internal_error',
        error: 'Erro interno no servidor de conquista.',
      });
      return true;
    }
  };
}
