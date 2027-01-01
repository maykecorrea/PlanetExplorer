// =============================================================================
// Planet Discover — Deterministic Conquest Battle Loot & Rank Module (Pure JS)
// Mirrors Game/Assets/Scripts/Core/SquadBattle/SquadConquestLootCatalog.cs 1:1
// Exact 64-bit BigInt FNV-1a + SplitMix64 PRNG (zero Math.random, zero DB deps)
// =============================================================================

export const MIN_DEFEAT_SALVAGE_SECONDS = 15;

export const SUPPRESSED_NONE = 'none';
export const SUPPRESSED_DRAW = 'draw';
export const SUPPRESSED_SURRENDER = 'surrender';
export const SUPPRESSED_TOO_FAST = 'too_fast';
export const SUPPRESSED_COOLDOWN = 'cooldown';

export const RANK_SCORE_S = 820;
export const RANK_SCORE_A = 650;
export const RANK_SCORE_B = 480;
export const RANK_SCORE_C = 300;

const FNV_OFFSET_BASIS_64 = 14695981039346656037n;
const FNV_PRIME_64 = 1099511628211n;
const U64_MASK = (1n << 64n) - 1n;

const SPLITMIX_INCREMENT = 0x9E3779B97F4A7C15n;
const SPLITMIX_MUL1 = 0xBF58476D1CE4E5B9n;
const SPLITMIX_MUL2 = 0x94D049BB133111EBn;
const UNIT_SCALE = 1.0 / 9007199254740992.0; // 2^-53

// Verified 1:1 with SixTierLootAndShopCatalog.GetPlanetPrimaryTier (11 core planets)
const PLANET_PRIMARY_TIER = Object.freeze({
  planet_terra_verde: 1,
  planet_khardun: 1,
  planet_oceania: 2,
  planet_ferrum: 2,
  planet_cristal: 3,
  planet_vulcan: 3,
  planet_duna: 4,
  planet_vyr: 4,
  planet_fenda: 5,
  planet_eclipse: 5,
  planet_anu_core: 6,
});

// Verified 1:1 with GemFamily enum order (0..5) in GemSocketSystem.cs
const GEM_FAMILIES = Object.freeze([
  'rubi',
  'safira',
  'esmeralda',
  'diamante',
  'ametista',
  'opala',
]);

const RARITY_BY_TIER = Object.freeze([
  'normal',          // index 0 unused fallback
  'normal',          // T1
  'rare',            // T2
  'epic',            // T3
  'legendary',       // T4
  'ultra_legendary', // T5
  'unique',          // T6
]);

// Canonical item pools verified in ItemCatalog.cs & PotionBuffSystem.cs (1:1 with C#)
export const SALVAGE_POOL = Object.freeze([
  'res_metals',
  'ore_iron',
  'pot_heal',
]);

export const REPEAT_SUPPLY_POOL = Object.freeze([
  'res_metals',
  'res_minerals',
  'res_organic',
  'ore_iron',
  'pot_heal',
  'pot_mana_rare',
]);

export const ELIXIR_POOL = Object.freeze([
  'pot_heal_high',
  'pot_mana_rare',
  'pot_vital_regen',
  'pot_haste_t1',
  'pot_xp_boost',
  'pot_crystal_luck',
]);

export const BATTLEFIELD_SUPPLY_POOL = Object.freeze([
  'ore_iron',
  'ore_crystal',
  'ore_meteor',
  'pot_heal_high',
  'pot_mana_rare',
  'pot_vital_regen',
  'pot_haste_t1',
  'pot_xp_boost',
  'pot_crystal_luck',
]);

// Exact verified ItemCatalog metadata for non-equipment pool entries
const ITEM_META = Object.freeze({
  res_metals: Object.freeze({ category: 'material', rarity: 'normal' }),
  res_minerals: Object.freeze({ category: 'material', rarity: 'normal' }),
  res_organic: Object.freeze({ category: 'material', rarity: 'normal' }),
  ore_iron: Object.freeze({ category: 'material', rarity: 'normal' }),
  ore_crystal: Object.freeze({ category: 'material', rarity: 'normal' }),
  ore_meteor: Object.freeze({ category: 'material', rarity: 'normal' }),
  pot_heal: Object.freeze({ category: 'consumable', rarity: 'normal' }),
  pot_heal_high: Object.freeze({ category: 'consumable', rarity: 'epic' }),
  pot_mana_rare: Object.freeze({ category: 'consumable', rarity: 'normal' }),
  pot_vital_regen: Object.freeze({ category: 'consumable', rarity: 'normal' }),
  pot_haste_t1: Object.freeze({ category: 'consumable', rarity: 'normal' }),
  pot_xp_boost: Object.freeze({ category: 'consumable', rarity: 'normal' }),
  pot_crystal_luck: Object.freeze({ category: 'consumable', rarity: 'normal' }),
});

const FORBIDDEN_ITEM_IDS = new Set([
  'wpn_espada_do_destino',
  'relic_cristal_genese_viva',
  'relic_dimensional_ring',
]);

const FORBIDDEN_ITEM_PREFIXES = Object.freeze([
  'pet_',
  'boss_unique',
  'crystal_0',
  'relic_',
  'key_vaelmora_',
]);

function clampInt(value, min, max) {
  const n = Math.trunc(Number(value));
  if (!Number.isFinite(n)) return min;
  if (n < min) return min;
  if (n > max) return max;
  return n;
}

function toNonNegInt(value) {
  const n = Math.trunc(Number(value));
  if (!Number.isFinite(n) || n <= 0) return 0;
  return n;
}

function toNonNegNumber(value) {
  const n = Number(value);
  if (!Number.isFinite(n) || n <= 0) return 0;
  return n;
}

function normalizeOutcome(outcome) {
  if (typeof outcome === 'number') {
    if (outcome === 0) return 'victory';
    if (outcome === 1) return 'defeat';
    if (outcome === 2) return 'draw';
    if (outcome === 3) return 'surrender';
  }
  const slug = String(outcome ?? '').trim().toLowerCase();
  if (slug === 'victory' || slug === 'win' || slug === 'won') return 'victory';
  if (slug === 'draw' || slug === 'tie') return 'draw';
  if (slug === 'surrender' || slug === 'forfeit') return 'surrender';
  return 'defeat';
}

function getRarityMultiplier(rarity) {
  if (rarity === 2) return 3; // PlanetRarity.Legendary
  if (rarity === 1) return 2; // PlanetRarity.Rare
  const slug = String(rarity ?? '').trim().toLowerCase();
  if (slug === 'legendary') return 3;
  if (slug === 'rare') return 2;
  return 1;
}

function rankOrder(rank) {
  switch (rank) {
    case 'S': return 4;
    case 'A': return 3;
    case 'B': return 2;
    case 'C': return 1;
    default: return 0;
  }
}

function getRankXpPercent(rank) {
  switch (rank) {
    case 'S': return 130;
    case 'A': return 115;
    case 'B': return 105;
    case 'C': return 100;
    default: return 95;
  }
}

function getSkirmishGearChance(rank) {
  switch (rank) {
    case 'S': return 0.55;
    case 'A': return 0.40;
    case 'B': return 0.25;
    case 'C': return 0.15;
    default: return 0.10;
  }
}

function tierToRaritySlug(tier) {
  return RARITY_BY_TIER[clampInt(tier, 1, 6)];
}

function isResourceOrOre(itemId) {
  if (!itemId) return false;
  const lower = String(itemId).toLowerCase();
  return lower.startsWith('res_') || lower.startsWith('ore_');
}

function isForbiddenItemId(itemId) {
  if (!itemId) return false;
  const lower = String(itemId).trim().toLowerCase();
  if (FORBIDDEN_ITEM_IDS.has(lower)) return true;
  if (lower.includes('boss_unique') || lower.includes('historical')) return true;
  for (let i = 0; i < FORBIDDEN_ITEM_PREFIXES.length; i += 1) {
    if (lower.startsWith(FORBIDDEN_ITEM_PREFIXES[i])) return true;
  }
  return false;
}

function resolveConcreteItemMeta(itemId) {
  const id = String(itemId ?? '').trim().toLowerCase();
  if (!id || isForbiddenItemId(id)) return null;
  if (Object.prototype.hasOwnProperty.call(ITEM_META, id)) {
    return { itemId: id, ...ITEM_META[id] };
  }
  const gemMatch = /^gem_(rubi|safira|esmeralda|diamante|ametista|opala)_t([1-6])$/.exec(id);
  if (gemMatch) {
    return {
      itemId: id,
      category: 'gem',
      rarity: tierToRaritySlug(Number(gemMatch[2])),
    };
  }
  return null;
}

function pickGemId(tier, rng) {
  const clamped = clampInt(tier, 1, 6);
  const family = GEM_FAMILIES[rng.nextInt(GEM_FAMILIES.length)];
  return `gem_${family}_t${clamped}`;
}

function pushValidatedItem(loot, itemId, quantity, sourceTag) {
  const qty = toNonNegInt(quantity);
  if (qty <= 0) return false;
  const meta = resolveConcreteItemMeta(itemId);
  if (!meta) return false;

  for (let i = 0; i < loot.length; i += 1) {
    const existing = loot[i];
    if (existing && !existing.pendingEquipmentRoll && existing.itemId === meta.itemId) {
      existing.quantity = Math.min(2147483647, existing.quantity + qty);
      return true;
    }
  }

  loot.push({
    itemId: meta.itemId,
    quantity: qty,
    rarity: meta.rarity,
    category: meta.category,
    sourceTag: String(sourceTag ?? ''),
    pendingEquipmentRoll: false,
    equipmentTier: 0,
  });
  return true;
}

function pushPendingEquipmentRoll(loot, equipmentTier, sourceTag, maxRaritySlug = null) {
  const tier = clampInt(equipmentTier, 1, 6);
  let rarity = tierToRaritySlug(tier);
  if (maxRaritySlug === 'rare' && tier > 2) rarity = 'rare';
  loot.push({
    itemId: null,
    quantity: 1,
    rarity,
    category: 'equipment',
    sourceTag: String(sourceTag ?? ''),
    pendingEquipmentRoll: true,
    equipmentTier: tier,
  });
}

// =============================================================================
// Public API
// =============================================================================

/**
 * Exact 64-bit unsigned FNV-1a hash matching C# SquadConquestLootCatalog.Fnv1a64.
 * @param {string} text
 * @returns {bigint}
 */
export function fnv1a64(text) {
  const bytes = Buffer.from(String(text ?? ''), 'utf8');
  let hash = FNV_OFFSET_BASIS_64;
  for (let i = 0; i < bytes.length; i += 1) {
    hash ^= BigInt(bytes[i]);
    hash = (hash * FNV_PRIME_64) & U64_MASK;
  }
  return hash;
}

/**
 * Exact 64-bit SplitMix64 PRNG matching C# DeterministicSplitMix64.
 * @param {bigint|number|string} seedBigInt
 */
export function createSplitMix64(seedBigInt) {
  let state = BigInt(seedBigInt ?? 0n) & U64_MASK;

  function nextU64() {
    state = (state + SPLITMIX_INCREMENT) & U64_MASK;
    let z = state;
    z = ((z ^ (z >> 30n)) * SPLITMIX_MUL1) & U64_MASK;
    z = ((z ^ (z >> 27n)) * SPLITMIX_MUL2) & U64_MASK;
    return (z ^ (z >> 31n)) & U64_MASK;
  }

  function nextUnit() {
    return Number(nextU64() >> 11n) * UNIT_SCALE;
  }

  function nextInt(maxExclusive) {
    const max = Math.trunc(Number(maxExclusive));
    if (!Number.isFinite(max) || max <= 1) return 0;
    return Number(nextU64() % BigInt(max));
  }

  return { nextU64, nextUnit, nextInt };
}

/**
 * Builds canonical seed string matching C# SquadConquestLootCatalog.BuildSeedKey.
 */
export function buildSeedKey({
  battleId,
  planetId,
  outcome,
  durationSeconds,
  kills,
  creepsKilled,
  generalsDefeated,
  relaysHeld,
} = {}) {
  const rawBid = String(battleId ?? '').trim();
  const bid = rawBid.length > 0 ? rawBid : 'local';
  const rawPid = String(planetId ?? '').trim();
  const pid = rawPid.length > 0 ? rawPid.toLowerCase() : 'unknown';
  const outSlug = normalizeOutcome(outcome);
  return `${bid}|${pid}|${outSlug}|${toNonNegInt(durationSeconds)}|${toNonNegInt(kills)}|${toNonNegInt(creepsKilled)}|${toNonNegInt(generalsDefeated)}|${toNonNegInt(relaysHeld)}`;
}

/**
 * Resolves loot tier (1..6) matching C# SquadConquestLootCatalog.ResolveLootTier
 * and SixTierLootAndShopCatalog.GetPlanetPrimaryTier for all 11 core planets.
 */
export function resolveLootTier(planetId, planetTier, dangerLevel) {
  const pid = String(planetId ?? '').trim().toLowerCase();
  const primary = Object.prototype.hasOwnProperty.call(PLANET_PRIMARY_TIER, pid)
    ? PLANET_PRIMARY_TIER[pid]
    : 1;
  const rawPlanetTier = Math.trunc(Number(planetTier));
  const explicitTier = Number.isFinite(rawPlanetTier) && rawPlanetTier > 0
    ? clampInt(rawPlanetTier, 1, 6)
    : 1;
  const safeDanger = Math.max(1, clampInt(dangerLevel ?? 1, 1, 1000));
  const dangerTier = clampInt(Math.trunc((safeDanger + 1) / 2), 1, 6);
  return clampInt(Math.max(primary, Math.max(explicitTier, dangerTier)), 1, 6);
}

/**
 * Computes battle rank (S/A/B/C/D), score (0..1000), and stars (0..3).
 * Matches C# SquadConquestLootCatalog.ComputeBattleRank 1:1.
 */
export function computeBattleRank(outcome, telemetry = {}) {
  const outSlug = normalizeOutcome(outcome);
  if (outSlug === 'draw' || outSlug === 'surrender') {
    return { rank: 'D', rankScore: 0, stars: 0 };
  }

  const t = telemetry && typeof telemetry === 'object' ? telemetry : {};
  const won = outSlug === 'victory';
  const dur = toNonNegNumber(t.durationSeconds);
  const kills = toNonNegInt(t.kills);
  const losses = toNonNegInt(t.losses);
  const creeps = toNonNegInt(t.creepsKilled);
  const camps = toNonNegInt(t.campsCleared);
  const generals = toNonNegInt(t.generalsDefeated);
  const relaysCap = toNonNegInt(t.relaysCaptured);
  const relaysHeld = toNonNegInt(t.relaysHeldAtEnd ?? t.relaysHeld);
  const troops = toNonNegInt(t.troopsTrained);
  const structures = toNonNegInt(t.structuresBuilt);
  const econ = toNonNegInt(t.mineralsGathered)
    + toNonNegInt(t.metalsGathered)
    + toNonNegInt(t.organicGathered);

  const baseWin = won ? 280 : 0;
  const combatScore = Math.min(180, kills * 6);
  const safeLosses = Math.max(1, losses);
  const kdBonus = (kills >= safeLosses * 2 && kills >= 4)
    ? 60
    : ((kills >= safeLosses && kills >= 2) ? 35 : (kills > 0 ? 15 : 0));
  const generalScore = Math.min(120, generals * 60);
  const relayScore = Math.min(120, relaysCap * 35 + relaysHeld * 25);
  const creepScore = Math.min(90, creeps * 5 + camps * 20);
  const macroEcon = Math.min(90, Math.trunc(econ / 100));
  const macroScore = Math.min(90, troops * 4 + structures * 10 + macroEcon);

  let speedScore = 0;
  if (won && dur > 0) {
    if (dur <= 360) speedScore = 60;
    else if (dur <= 600) speedScore = 40;
    else if (dur <= 900) speedScore = 20;
  }

  const raw = clampInt(
    baseWin + combatScore + kdBonus + generalScore + relayScore + creepScore + macroScore + speedScore,
    0,
    1000,
  );

  if (won) {
    if (raw >= RANK_SCORE_S) return { rank: 'S', rankScore: raw, stars: 3 };
    if (raw >= RANK_SCORE_A) return { rank: 'A', rankScore: raw, stars: 3 };
    if (raw >= RANK_SCORE_B) return { rank: 'B', rankScore: raw, stars: 2 };
    if (raw >= RANK_SCORE_C) return { rank: 'C', rankScore: raw, stars: 1 };
    return { rank: 'D', rankScore: raw, stars: 1 };
  }

  // Non-victory: stars always 0 and rank capped at C (fierce defense) or D (short/low).
  if (dur < MIN_DEFEAT_SALVAGE_SECONDS) {
    return { rank: 'D', rankScore: Math.min(120, raw), stars: 0 };
  }

  const capped = Math.min(420, raw);
  return {
    rank: capped >= RANK_SCORE_C ? 'C' : 'D',
    rankScore: capped,
    stars: 0,
  };
}

/**
 * Deterministic conquest battle loot roller matching C# SquadConquestLootCatalog.RollBattleLoot.
 * Equipment drops are emitted as `{ itemId: null, pendingEquipmentRoll: true, equipmentTier }`.
 * Gems, consumables, and materials use exact verified ItemCatalog IDs.
 */
export function rollBattleLoot({
  outcome,
  telemetry = {},
  isFirstClear = false,
  isRepeatSkirmish = false,
  isSiegeDefense = false,
  isSkirmishOnly = false,
  defeatSuppressed = false,
  suppressedReason = SUPPRESSED_NONE,
  seedKey = '',
  siegeStrength = 1,
} = {}) {
  const t = telemetry && typeof telemetry === 'object' ? telemetry : {};
  const outSlug = normalizeOutcome(outcome);
  const won = outSlug === 'victory';

  const planetId = String(t.planetId ?? '').trim();
  const durationSec = toNonNegNumber(t.durationSeconds);
  const durationInt = Math.trunc(durationSec);
  const kills = toNonNegInt(t.kills);
  const creeps = toNonNegInt(t.creepsKilled);
  const generals = toNonNegInt(t.generalsDefeated);
  const relaysCap = toNonNegInt(t.relaysCaptured);
  const relaysHeld = toNonNegInt(t.relaysHeldAtEnd ?? t.relaysHeld);
  const camps = toNonNegInt(t.campsCleared);
  const danger = Math.max(1, clampInt(t.dangerLevel ?? 1, 1, 1000));
  const lootTier = resolveLootTier(planetId, t.planetTier, danger);

  const rawSeedKey = String(seedKey ?? '').trim();
  const resolvedSeedKey = rawSeedKey.length > 0
    ? rawSeedKey
    : buildSeedKey({
      battleId: t.battleId ?? 'local',
      planetId,
      outcome: outSlug,
      durationSeconds: durationInt,
      kills,
      creepsKilled: creeps,
      generalsDefeated: generals,
      relaysHeld,
    });

  const seed = fnv1a64(resolvedSeedKey);
  const rng = createSplitMix64(seed);
  const { rank, rankScore, stars } = computeBattleRank(outSlug, t);
  const rankOrd = rankOrder(rank);

  if (outSlug === 'draw') {
    return {
      hasLoot: false,
      suppressedReason: SUPPRESSED_DRAW,
      rank,
      rankScore,
      stars,
      xpAwarded: 0,
      jpAwarded: 0,
      seedKey: resolvedSeedKey,
      loot: [],
    };
  }

  if (outSlug === 'surrender') {
    return {
      hasLoot: false,
      suppressedReason: SUPPRESSED_SURRENDER,
      rank,
      rankScore,
      stars,
      xpAwarded: 0,
      jpAwarded: 0,
      seedKey: resolvedSeedKey,
      loot: [],
    };
  }

  const loot = [];

  if (!won) {
    const tooFast = durationSec < MIN_DEFEAT_SALVAGE_SECONDS;
    if (Boolean(defeatSuppressed) || tooFast) {
      const rawReason = String(suppressedReason ?? '').trim();
      const reason = rawReason.length > 0 && rawReason !== SUPPRESSED_NONE
        ? rawReason
        : (tooFast ? SUPPRESSED_TOO_FAST : SUPPRESSED_COOLDOWN);
      return {
        hasLoot: false,
        suppressedReason: reason,
        rank,
        rankScore,
        stars,
        xpAwarded: 0,
        jpAwarded: 0,
        seedKey: resolvedSeedKey,
        loot: [],
      };
    }

    // Eligible defeat salvage (>= 15s and not on cooldown): 1 modest material/potion only.
    const xpAwarded = Math.max(30, 25 * danger + Math.min(40, creeps * 2));
    const jpAwarded = Math.max(15, 12 * danger + Math.min(20, creeps));
    const salvageId = SALVAGE_POOL[rng.nextInt(SALVAGE_POOL.length)];
    const salvageQty = salvageId === 'res_metals'
      ? Math.min(4, 1 + Math.trunc(danger / 2))
      : (salvageId === 'ore_iron' ? Math.min(3, 1 + Math.trunc(danger / 3)) : 1);
    pushValidatedItem(loot, salvageId, salvageQty, 'salvage');

    return {
      hasLoot: loot.length > 0,
      suppressedReason: SUPPRESSED_NONE,
      rank,
      rankScore,
      stars,
      xpAwarded,
      jpAwarded,
      seedKey: resolvedSeedKey,
      loot,
    };
  }

  // Anti-farm precedence: repeat skirmish wins over first clear / siege if both flags are set.
  const effectiveRepeat = won && Boolean(isRepeatSkirmish);
  const effectiveSiege = won && !effectiveRepeat && Boolean(isSiegeDefense);
  const effectiveFirstClear = won && !effectiveRepeat && !effectiveSiege && Boolean(isFirstClear);
  const _effectiveSkirmish = won && !effectiveRepeat && !effectiveSiege && !effectiveFirstClear
    && (Boolean(isSkirmishOnly) || true);
  void _effectiveSkirmish;

  const rarityMult = getRarityMultiplier(t.rarity);
  const rankPct = getRankXpPercent(rank);
  const baseXp = 120 * rarityMult + 95 * danger + Math.min(200, creeps) * 4 + generals * 110 + relaysCap * 35;
  const baseJp = 55 * rarityMult + 40 * danger + Math.min(200, creeps) * 2 + generals * 45 + relaysCap * 15;
  const fullXp = Math.trunc((baseXp * rankPct) / 100);
  const fullJp = Math.trunc((baseJp * rankPct) / 100);

  if (effectiveRepeat) {
    const xpAwarded = Math.max(20, Math.trunc(fullXp / 4));
    const jpAwarded = Math.max(10, Math.trunc(fullJp / 4));

    const supplyId = REPEAT_SUPPLY_POOL[rng.nextInt(REPEAT_SUPPLY_POOL.length)];
    const supplyQty = isResourceOrOre(supplyId) ? (1 + rng.nextInt(2)) : 1;
    pushValidatedItem(loot, supplyId, supplyQty, 'repeat');

    if (rng.nextUnit() < 0.15) {
      const capTier = Math.min(2, lootTier);
      // Advance 1 step to mirror C# PickEligibleEquipmentId's NextInt draw.
      rng.nextU64();
      pushPendingEquipmentRoll(loot, capTier, 'repeat', 'rare');
    }

    if (rng.nextUnit() < 0.05) {
      const gemTier = Math.min(2, lootTier);
      pushValidatedItem(loot, pickGemId(gemTier, rng), 1, 'repeat');
    }

    return {
      hasLoot: loot.length > 0,
      suppressedReason: SUPPRESSED_NONE,
      rank,
      rankScore,
      stars,
      xpAwarded,
      jpAwarded,
      seedKey: resolvedSeedKey,
      loot,
    };
  }

  if (effectiveSiege) {
    const clampedSiege = clampInt(siegeStrength ?? 1, 1, 5);
    const multPct = 70 + clampedSiege * 10;
    const xpAwarded = Math.max(60, Math.trunc((fullXp * multPct) / 100));
    const jpAwarded = Math.max(30, Math.trunc((fullJp * multPct) / 100));

    const supplyId = BATTLEFIELD_SUPPLY_POOL[rng.nextInt(BATTLEFIELD_SUPPLY_POOL.length)];
    const supplyQty = isResourceOrOre(supplyId) ? Math.min(3, 1 + Math.trunc(clampedSiege / 2)) : 1;
    pushValidatedItem(loot, supplyId, supplyQty, 'siege');

    const gemTier = clampInt(Math.max(lootTier - 1, clampedSiege), 1, 5);
    pushValidatedItem(loot, pickGemId(gemTier, rng), 1, 'siege');

    if (clampedSiege >= 2 || rankOrd >= 3) {
      let eqTier = Math.min(5, lootTier);
      if (clampedSiege >= 4 && rank === 'S') {
        eqTier = Math.min(5, eqTier + 1);
      }
      rng.nextU64();
      pushPendingEquipmentRoll(loot, eqTier, 'siege');
    }

    return {
      hasLoot: loot.length > 0,
      suppressedReason: SUPPRESSED_NONE,
      rank,
      rankScore,
      stars,
      xpAwarded,
      jpAwarded,
      seedKey: resolvedSeedKey,
      loot,
    };
  }

  if (effectiveFirstClear) {
    const xpAwarded = Math.max(100, fullXp);
    const jpAwarded = Math.max(50, fullJp);

    let eqTier = lootTier;
    const upgradeRoll = rng.nextUnit();
    if (rank === 'S' && upgradeRoll < 0.45) eqTier = Math.min(6, eqTier + 1);
    else if (rank === 'A' && upgradeRoll < 0.25) eqTier = Math.min(6, eqTier + 1);

    rng.nextU64();
    pushPendingEquipmentRoll(loot, eqTier, 'first_clear');

    const grantGem = lootTier >= 2 || rankOrd >= 3 || rng.nextUnit() < 0.50;
    if (grantGem) {
      pushValidatedItem(loot, pickGemId(lootTier, rng), 1, 'first_clear');
    }

    const genDropCount = Math.min(2, generals);
    for (let i = 0; i < genDropCount; i += 1) {
      const genRoll = rng.nextUnit();
      if (genRoll < 0.40) {
        rng.nextU64();
        pushPendingEquipmentRoll(loot, lootTier, 'general');
      } else if (genRoll < 0.72) {
        pushValidatedItem(loot, pickGemId(lootTier, rng), 1, 'general');
      } else {
        const elixirId = ELIXIR_POOL[rng.nextInt(ELIXIR_POOL.length)];
        pushValidatedItem(loot, elixirId, 1, 'general');
      }
    }

    const supplyCount = (camps >= 2 || rankOrd >= 2) ? 2 : 1;
    for (let i = 0; i < supplyCount; i += 1) {
      const supplyId = BATTLEFIELD_SUPPLY_POOL[rng.nextInt(BATTLEFIELD_SUPPLY_POOL.length)];
      const qty = isResourceOrOre(supplyId) ? Math.min(3, 1 + Math.trunc(danger / 3)) : 1;
      pushValidatedItem(loot, supplyId, qty, i === 0 ? 'first_clear' : 'camp');
    }

    return {
      hasLoot: loot.length > 0,
      suppressedReason: SUPPRESSED_NONE,
      rank,
      rankScore,
      stars,
      xpAwarded,
      jpAwarded,
      seedKey: resolvedSeedKey,
      loot,
    };
  }

  // Skirmish-only victory (outside conquest campaign).
  const xpAwarded = Math.max(40, Math.trunc((fullXp * 45) / 100));
  const jpAwarded = Math.max(20, Math.trunc((fullJp * 45) / 100));

  const skirmishSupply = REPEAT_SUPPLY_POOL[rng.nextInt(REPEAT_SUPPLY_POOL.length)];
  const skirmishQty = isResourceOrOre(skirmishSupply) ? (1 + rng.nextInt(2)) : 1;
  pushValidatedItem(loot, skirmishSupply, skirmishQty, 'skirmish');

  if (rng.nextUnit() < getSkirmishGearChance(rank)) {
    rng.nextU64();
    pushPendingEquipmentRoll(loot, lootTier, 'skirmish');
  }

  return {
    hasLoot: loot.length > 0,
    suppressedReason: SUPPRESSED_NONE,
    rank,
    rankScore,
    stars,
    xpAwarded,
    jpAwarded,
    seedKey: resolvedSeedKey,
    loot,
  };
}
