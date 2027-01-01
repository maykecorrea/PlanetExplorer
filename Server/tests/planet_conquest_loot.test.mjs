import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  MIN_DEFEAT_SALVAGE_SECONDS,
  SUPPRESSED_NONE,
  SUPPRESSED_DRAW,
  SUPPRESSED_SURRENDER,
  SUPPRESSED_TOO_FAST,
  SUPPRESSED_COOLDOWN,
  SALVAGE_POOL,
  REPEAT_SUPPLY_POOL,
  ELIXIR_POOL,
  BATTLEFIELD_SUPPLY_POOL,
  fnv1a64,
  createSplitMix64,
  buildSeedKey,
  resolveLootTier,
  computeBattleRank,
  rollBattleLoot,
} from '../planet_conquest_loot.mjs';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const REPO_ROOT = path.resolve(__dirname, '../..');

const GOLDEN_VECTORS = Object.freeze([
  Object.freeze({
    seedKey: 'battle-001|planet_terra_verde|victory|320|18|14|1|3',
    fnv64: 0xdf7efef747280adcn,
    firstU64: 0xb9429e9f543b13f0n,
    secondU64: 0xc45e03fc7b831330n,
    thirdUnit: 0.2390661648644040,
  }),
  Object.freeze({
    seedKey: 'battle-002|planet_anu_core|victory|410|32|25|2|4',
    fnv64: 0x9dff307e516e0e4cn,
    firstU64: 0xbdfe97d92303f9e1n,
    secondU64: 0xa9bcf6154cfa8ca7n,
    thirdUnit: 0.5571761762127490,
  }),
  Object.freeze({
    seedKey: 'battle-003|planet_vulcan|defeat|95|4|6|0|1',
    fnv64: 0x26533ad86dbdb7c5n,
    firstU64: 0x0d5d0b7a4331c8f4n,
    secondU64: 0x74f3af958524d514n,
    thirdUnit: 0.5241713934389290,
  }),
]);

// Cross-language golden vectors compiled & emitted directly by C# SquadConquestLootCatalog (#2180).
const CSHARP_PARITY_VECTORS = Object.freeze([
  Object.freeze({
    seedKey: 'b1|planet_terra_verde|victory|300|10|5|1|1',
    fnv64: 12271422278136121261n,
    u1: 16747104677141625989n,
    unit2: '0.9336229600808035',
  }),
  Object.freeze({
    seedKey: 'battle-42|planet_anu_core|victory|420|30|18|2|2',
    fnv64: 13638768960533515387n,
    u1: 10615560129210746344n,
    unit2: '0.9728994030261202',
  }),
  Object.freeze({
    seedKey: 'defeat-9|planet_oceania|defeat|90|4|2|0|0',
    fnv64: 10064960019952418151n,
    u1: 3665566799864575646n,
    unit2: '0.5071273952038166',
  }),
]);

function isForbiddenItemId(itemId) {
  if (!itemId) return false;
  const lower = String(itemId).toLowerCase();
  return lower.includes('boss_unique')
    || lower.includes('historical')
    || lower.startsWith('pet_')
    || lower.startsWith('crystal_0')
    || lower.startsWith('relic_')
    || lower.startsWith('key_vaelmora_')
    || lower === 'wpn_espada_do_destino';
}

function isVerifiedNonEquipmentId(itemId) {
  const staticSet = new Set([
    ...SALVAGE_POOL,
    ...REPEAT_SUPPLY_POOL,
    ...ELIXIR_POOL,
    ...BATTLEFIELD_SUPPLY_POOL,
  ]);
  if (staticSet.has(itemId)) return true;
  return /^gem_(rubi|safira|esmeralda|diamante|ametista|opala)_t[1-6]$/.test(itemId);
}

test('constants match C# SquadConquestLootCatalog contract', () => {
  assert.equal(MIN_DEFEAT_SALVAGE_SECONDS, 15);
  assert.equal(SUPPRESSED_NONE, 'none');
  assert.equal(SUPPRESSED_DRAW, 'draw');
  assert.equal(SUPPRESSED_SURRENDER, 'surrender');
  assert.equal(SUPPRESSED_TOO_FAST, 'too_fast');
  assert.equal(SUPPRESSED_COOLDOWN, 'cooldown');
});

test('fnv1a64 matches IETF standard vectors and UTF-8 bytes', () => {
  assert.equal(fnv1a64(''), 0xcbf29ce484222325n);
  assert.equal(fnv1a64(null), 0xcbf29ce484222325n);
  assert.equal(fnv1a64(undefined), 0xcbf29ce484222325n);
  assert.equal(fnv1a64('foobar'), 0x85944171f73967e8n);
  // UTF-8 multi-byte vector differs from raw UTF-16 code units
  assert.notEqual(fnv1a64('café'), fnv1a64('cafe'));
  assert.equal(typeof fnv1a64('planet_terra_verde'), 'bigint');
});

test('deterministic golden vectors for fnv1a64 and SplitMix64 (C# parity)', () => {
  for (const vec of GOLDEN_VECTORS) {
    const hash = fnv1a64(vec.seedKey);
    assert.equal(hash, vec.fnv64, `fnv1a64 mismatch for ${vec.seedKey}`);

    const rng = createSplitMix64(hash);
    assert.equal(rng.nextU64(), vec.firstU64, `u0 mismatch for ${vec.seedKey}`);
    assert.equal(rng.nextU64(), vec.secondU64, `u1 mismatch for ${vec.seedKey}`);
    const unit = rng.nextUnit();
    assert.ok(unit >= 0 && unit < 1, `unit out of range: ${unit}`);
    assert.equal(Number(unit.toFixed(16)), vec.thirdUnit, `unit2 mismatch for ${vec.seedKey}`);
  }

  for (const vec of CSHARP_PARITY_VECTORS) {
    const hash = fnv1a64(vec.seedKey);
    assert.equal(hash, vec.fnv64, `C# fnv1a64 mismatch for ${vec.seedKey}`);
    const rng = createSplitMix64(hash);
    assert.equal(rng.nextU64(), vec.u1, `C# u1 mismatch for ${vec.seedKey}`);
    assert.equal(rng.nextUnit().toFixed(16), vec.unit2, `C# unit2 mismatch for ${vec.seedKey}`);
  }
});

test('SplitMix64 nextInt handles edge bounds safely', () => {
  const rng = createSplitMix64(42n);
  assert.equal(rng.nextInt(0), 0);
  assert.equal(rng.nextInt(1), 0);
  assert.equal(rng.nextInt(-5), 0);
  for (let i = 0; i < 64; i += 1) {
    const v = rng.nextInt(6);
    assert.ok(Number.isInteger(v) && v >= 0 && v < 6);
  }
});

test('buildSeedKey matches canonical C# format and sanitizes blanks/negatives', () => {
  const k1 = buildSeedKey({
    battleId: '  battle-001  ',
    planetId: '  Planet_Terra_Verde ',
    outcome: 'Victory',
    durationSeconds: 320.9,
    kills: 18,
    creepsKilled: 14,
    generalsDefeated: 1,
    relaysHeld: 3,
  });
  assert.equal(k1, GOLDEN_VECTORS[0].seedKey);

  const k2 = buildSeedKey({
    battleId: '',
    planetId: '',
    outcome: 'surrender',
    durationSeconds: -10,
    kills: -3,
    creepsKilled: NaN,
    generalsDefeated: undefined,
    relaysHeld: -1,
  });
  assert.equal(k2, 'local|unknown|surrender|0|0|0|0|0');
});

test('resolveLootTier matches SixTierLootAndShopCatalog.GetPlanetPrimaryTier for all 11 core planets', () => {
  const expected = [
    ['planet_terra_verde', 1],
    ['planet_khardun', 1],
    ['planet_oceania', 2],
    ['planet_ferrum', 2],
    ['planet_cristal', 3],
    ['planet_vulcan', 3],
    ['planet_duna', 4],
    ['planet_vyr', 4],
    ['planet_fenda', 5],
    ['planet_eclipse', 5],
    ['planet_anu_core', 6],
  ];
  for (const [planetId, tier] of expected) {
    assert.equal(resolveLootTier(planetId, 0, 1), tier, `planet ${planetId}`);
    assert.equal(resolveLootTier(planetId.toUpperCase(), 0, 1), tier, `upper ${planetId}`);
  }
  assert.equal(resolveLootTier('unknown_world', 0, 1), 1);
  assert.equal(resolveLootTier('planet_terra_verde', 4, 1), 4);
  assert.equal(resolveLootTier('planet_terra_verde', 99, 99), 6);
  assert.equal(resolveLootTier('planet_terra_verde', 0, 5), 3); // (5+1)/2 = 3
  assert.equal(resolveLootTier('planet_anu_core', 1, 1), 6);
});

test('computeBattleRank covers S, A, B, C, D and victory stars', () => {
  // S >= 820 (3 stars)
  const s = computeBattleRank('victory', {
    durationSeconds: 300,
    kills: 30,
    losses: 4,
    creepsKilled: 18,
    campsCleared: 2,
    generalsDefeated: 2,
    relaysCaptured: 3,
    relaysHeldAtEnd: 3,
    troopsTrained: 20,
    structuresBuilt: 4,
    mineralsGathered: 1000,
    metalsGathered: 800,
    organicGathered: 600,
  });
  assert.equal(s.rank, 'S');
  assert.ok(s.rankScore >= 820 && s.rankScore <= 1000);
  assert.equal(s.stars, 3);

  // A: 650..819 (3 stars) -> 280 + 120(20k) + 60(kd) + 60(1g) + 85(1c,1h? 35+25=60) + 50(10cr) + 40(10tr) + 40(dur 500) = 710
  const a = computeBattleRank('victory', {
    durationSeconds: 500,
    kills: 20,
    losses: 4,
    creepsKilled: 10,
    campsCleared: 0,
    generalsDefeated: 1,
    relaysCaptured: 1,
    relaysHeldAtEnd: 1,
    troopsTrained: 10,
    structuresBuilt: 0,
  });
  assert.equal(a.rank, 'A');
  assert.ok(a.rankScore >= 650 && a.rankScore < 820);
  assert.equal(a.stars, 3);

  // B: 480..649 (2 stars) -> 280 + 60(10k) + 35(kd) + 60(1g) + 60(1c,1h) + 20(dur 700) = 515
  const b = computeBattleRank('victory', {
    durationSeconds: 700,
    kills: 10,
    losses: 5,
    generalsDefeated: 1,
    relaysCaptured: 1,
    relaysHeldAtEnd: 1,
  });
  assert.equal(b.rank, 'B');
  assert.ok(b.rankScore >= 480 && b.rankScore < 650);
  assert.equal(b.stars, 2);

  // C: 300..479 (1 star) -> 280 + 12(2k) + 35(kd) = 327
  const c = computeBattleRank('victory', {
    durationSeconds: 1200,
    kills: 2,
    losses: 2,
  });
  assert.equal(c.rank, 'C');
  assert.ok(c.rankScore >= 300 && c.rankScore < 480);
  assert.equal(c.stars, 1);

  // D: < 300 (1 star on victory) -> 280
  const d = computeBattleRank('victory', {
    durationSeconds: 1200,
    kills: 0,
    losses: 0,
  });
  assert.equal(d.rank, 'D');
  assert.equal(d.rankScore, 280);
  assert.equal(d.stars, 1);
});

test('computeBattleRank enforces non-win star=0 and C/D caps', () => {
  const intenseTelemetry = {
    durationSeconds: 400,
    kills: 40,
    losses: 5,
    creepsKilled: 25,
    campsCleared: 3,
    generalsDefeated: 2,
    relaysCaptured: 4,
    relaysHeldAtEnd: 2,
    troopsTrained: 20,
    structuresBuilt: 5,
    mineralsGathered: 3000,
  };

  const drawRank = computeBattleRank('draw', intenseTelemetry);
  assert.deepEqual(drawRank, { rank: 'D', rankScore: 0, stars: 0 });

  const surrenderRank = computeBattleRank('surrender', intenseTelemetry);
  assert.deepEqual(surrenderRank, { rank: 'D', rankScore: 0, stars: 0 });

  const fierceDefeat = computeBattleRank('defeat', intenseTelemetry);
  assert.equal(fierceDefeat.rank, 'C');
  assert.equal(fierceDefeat.rankScore, 420);
  assert.equal(fierceDefeat.stars, 0);

  const shortDefeat = computeBattleRank('defeat', { ...intenseTelemetry, durationSeconds: 10 });
  assert.equal(shortDefeat.rank, 'D');
  assert.equal(shortDefeat.rankScore, 120);
  assert.equal(shortDefeat.stars, 0);
});

test('strict anti-farm: draw, surrender, too_fast, and cooldown yield zero loot and zero XP/JP', () => {
  const baseTel = {
    planetId: 'planet_anu_core',
    dangerLevel: 4,
    rarity: 'Legendary',
    durationSeconds: 240,
    kills: 20,
    creepsKilled: 12,
    generalsDefeated: 2,
    relaysCaptured: 3,
    relaysHeldAtEnd: 2,
  };

  const drawRes = rollBattleLoot({ outcome: 'draw', telemetry: baseTel, isFirstClear: true, seedKey: 'k-draw' });
  assert.equal(drawRes.hasLoot, false);
  assert.equal(drawRes.suppressedReason, SUPPRESSED_DRAW);
  assert.equal(drawRes.xpAwarded, 0);
  assert.equal(drawRes.jpAwarded, 0);
  assert.deepEqual(drawRes.loot, []);
  assert.equal(drawRes.stars, 0);

  const surrenderRes = rollBattleLoot({ outcome: 'surrender', telemetry: baseTel, isFirstClear: true, seedKey: 'k-surrender' });
  assert.equal(surrenderRes.hasLoot, false);
  assert.equal(surrenderRes.suppressedReason, SUPPRESSED_SURRENDER);
  assert.equal(surrenderRes.xpAwarded, 0);
  assert.equal(surrenderRes.jpAwarded, 0);
  assert.deepEqual(surrenderRes.loot, []);

  const tooFastRes = rollBattleLoot({
    outcome: 'defeat',
    telemetry: { ...baseTel, durationSeconds: 14.9 },
    seedKey: 'k-fast',
  });
  assert.equal(tooFastRes.hasLoot, false);
  assert.equal(tooFastRes.suppressedReason, SUPPRESSED_TOO_FAST);
  assert.equal(tooFastRes.xpAwarded, 0);
  assert.equal(tooFastRes.jpAwarded, 0);
  assert.deepEqual(tooFastRes.loot, []);

  const cooldownRes = rollBattleLoot({
    outcome: 'defeat',
    telemetry: baseTel,
    defeatSuppressed: true,
    suppressedReason: SUPPRESSED_COOLDOWN,
    seedKey: 'k-cool',
  });
  assert.equal(cooldownRes.hasLoot, false);
  assert.equal(cooldownRes.suppressedReason, SUPPRESSED_COOLDOWN);
  assert.equal(cooldownRes.xpAwarded, 0);
  assert.equal(cooldownRes.jpAwarded, 0);
  assert.deepEqual(cooldownRes.loot, []);
});

test('first clear vs repeat cap vs siege defense scaling vs defeat salvage', () => {
  const highTelemetry = {
    planetId: 'planet_vulcan',
    dangerLevel: 3,
    rarity: 'Rare',
    durationSeconds: 320,
    kills: 24,
    losses: 4,
    creepsKilled: 16,
    campsCleared: 2,
    generalsDefeated: 2,
    relaysCaptured: 3,
    relaysHeldAtEnd: 3,
    troopsTrained: 18,
    structuresBuilt: 3,
    mineralsGathered: 900,
    metalsGathered: 700,
  };

  const firstClear = rollBattleLoot({
    outcome: 'victory',
    telemetry: highTelemetry,
    isFirstClear: true,
    seedKey: 'parity-mode-test|first',
  });
  assert.equal(firstClear.hasLoot, true);
  assert.equal(firstClear.suppressedReason, SUPPRESSED_NONE);
  assert.ok(firstClear.xpAwarded >= 100);
  assert.ok(firstClear.jpAwarded >= 50);
  assert.ok(firstClear.loot.some((x) => x.pendingEquipmentRoll && x.itemId === null && x.sourceTag === 'first_clear'));
  assert.ok(firstClear.loot.some((x) => x.category === 'gem' && x.sourceTag === 'first_clear'));
  assert.ok(firstClear.loot.length >= 4);

  // Repeat wins over firstClear if both flags are passed (anti-farm precedence)
  const repeat = rollBattleLoot({
    outcome: 'victory',
    telemetry: highTelemetry,
    isFirstClear: true,
    isRepeatSkirmish: true,
    seedKey: 'parity-mode-test|first',
  });
  assert.equal(repeat.hasLoot, true);
  assert.equal(repeat.xpAwarded, Math.max(20, Math.trunc(firstClear.xpAwarded / 4)));
  assert.equal(repeat.jpAwarded, Math.max(10, Math.trunc(firstClear.jpAwarded / 4)));
  for (const entry of repeat.loot) {
    assert.equal(entry.sourceTag, 'repeat');
    if (entry.pendingEquipmentRoll) {
      assert.ok(entry.equipmentTier <= 2);
      assert.ok(entry.rarity === 'normal' || entry.rarity === 'rare');
    } else if (entry.category === 'gem') {
      assert.match(entry.itemId, /_t[12]$/);
    }
  }

  // Siege defense scales XP/JP and gem tier with siegeStrength (1..5)
  const siegeLow = rollBattleLoot({
    outcome: 'victory',
    telemetry: highTelemetry,
    isSiegeDefense: true,
    siegeStrength: 1,
    seedKey: 'parity-mode-test|siege',
  });
  const siegeHigh = rollBattleLoot({
    outcome: 'victory',
    telemetry: highTelemetry,
    isSiegeDefense: true,
    siegeStrength: 5,
    seedKey: 'parity-mode-test|siege',
  });
  assert.ok(siegeHigh.xpAwarded > siegeLow.xpAwarded);
  assert.ok(siegeHigh.jpAwarded > siegeLow.jpAwarded);
  const lowGem = siegeLow.loot.find((x) => x.category === 'gem');
  const highGem = siegeHigh.loot.find((x) => x.category === 'gem');
  assert.ok(lowGem && highGem);
  assert.match(highGem.itemId, /_t5$/);
  assert.ok(siegeHigh.loot.some((x) => x.pendingEquipmentRoll && x.sourceTag === 'siege' && x.equipmentTier <= 5));

  // Eligible defeat salvage emits exactly 1 modest material/potion
  const salvage = rollBattleLoot({
    outcome: 'defeat',
    telemetry: { ...highTelemetry, durationSeconds: 15 },
    seedKey: 'parity-mode-test|salvage',
  });
  assert.equal(salvage.hasLoot, true);
  assert.equal(salvage.suppressedReason, SUPPRESSED_NONE);
  assert.equal(salvage.stars, 0);
  assert.equal(salvage.loot.length, 1);
  assert.equal(salvage.loot[0].sourceTag, 'salvage');
  assert.equal(salvage.loot[0].pendingEquipmentRoll, false);
  assert.ok(SALVAGE_POOL.includes(salvage.loot[0].itemId));
});

test('reproducibility with identical battleId and distinct rolls across different battleIds', () => {
  const telemetry = {
    planetId: 'planet_cristal',
    dangerLevel: 2,
    rarity: 'Rare',
    durationSeconds: 300,
    kills: 15,
    losses: 3,
    creepsKilled: 10,
    campsCleared: 2,
    generalsDefeated: 2,
    relaysCaptured: 2,
    relaysHeldAtEnd: 2,
  };

  const makeRoll = (battleId) => rollBattleLoot({
    outcome: 'victory',
    telemetry,
    isFirstClear: true,
    seedKey: buildSeedKey({
      battleId,
      planetId: telemetry.planetId,
      outcome: 'victory',
      durationSeconds: telemetry.durationSeconds,
      kills: telemetry.kills,
      creepsKilled: telemetry.creepsKilled,
      generalsDefeated: telemetry.generalsDefeated,
      relaysHeld: telemetry.relaysHeldAtEnd,
    }),
  });

  const runA1 = makeRoll('match-alpha');
  const runA2 = makeRoll('match-alpha');
  assert.deepEqual(runA1, runA2);

  const distinctSignatures = new Set();
  for (let i = 0; i < 40; i += 1) {
    distinctSignatures.add(JSON.stringify(makeRoll(`match-${i}`).loot));
  }
  assert.ok(distinctSignatures.size > 15, `expected varied rolls, got ${distinctSignatures.size}`);
});

test('never emits boss_unique, pet_, or historical items across 600 seeded rolls', () => {
  const planets = [
    'planet_terra_verde',
    'planet_oceania',
    'planet_ferrum',
    'planet_cristal',
    'planet_vulcan',
    'planet_duna',
    'planet_vyr',
    'planet_fenda',
    'planet_eclipse',
    'planet_anu_core',
  ];

  for (let i = 0; i < 600; i += 1) {
    const planetId = planets[i % planets.length];
    const mode = i % 5;
    const outcome = mode === 4 ? 'defeat' : 'victory';
    const res = rollBattleLoot({
      outcome,
      telemetry: {
        planetId,
        dangerLevel: 1 + (i % 4),
        rarity: i % 3 === 0 ? 'Legendary' : (i % 2 === 0 ? 'Rare' : 'Common'),
        durationSeconds: 180 + (i % 400),
        kills: 5 + (i % 30),
        losses: 2 + (i % 6),
        creepsKilled: 4 + (i % 20),
        campsCleared: i % 4,
        generalsDefeated: i % 3,
        relaysCaptured: i % 4,
        relaysHeldAtEnd: i % 3,
        troopsTrained: 6 + (i % 20),
        structuresBuilt: i % 5,
      },
      isFirstClear: mode === 0,
      isRepeatSkirmish: mode === 1,
      isSiegeDefense: mode === 2,
      isSkirmishOnly: mode === 3,
      siegeStrength: 1 + (i % 5),
      seedKey: `audit-seed-${i}|${planetId}`,
    });

    for (const item of res.loot) {
      assert.ok(!isForbiddenItemId(item.itemId), `forbidden itemId emitted: ${item.itemId}`);
      assert.notEqual(item.rarity, 'boss_unique');
      assert.ok(item.quantity >= 1);
      if (item.pendingEquipmentRoll) {
        assert.equal(item.itemId, null);
        assert.equal(item.category, 'equipment');
        assert.ok(item.equipmentTier >= 1 && item.equipmentTier <= 6);
      } else {
        assert.equal(typeof item.itemId, 'string');
        assert.equal(item.equipmentTier, 0);
        assert.ok(isVerifiedNonEquipmentId(item.itemId), `unverified itemId: ${item.itemId}`);
      }
    }
  }
});

test('all static item pools exist in C# ItemCatalog.cs / PotionBuffSystem.cs', () => {
  const itemCatalog = fs.readFileSync(
    path.join(REPO_ROOT, 'Game/Assets/Scripts/Core/Items/ItemCatalog.cs'),
    'utf8',
  );
  const potionBuff = fs.readFileSync(
    path.join(REPO_ROOT, 'Game/Assets/Scripts/Core/Items/PotionBuffSystem.cs'),
    'utf8',
  );
  const combined = itemCatalog + '\n' + potionBuff;
  const allPoolIds = new Set([
    ...SALVAGE_POOL,
    ...REPEAT_SUPPLY_POOL,
    ...ELIXIR_POOL,
    ...BATTLEFIELD_SUPPLY_POOL,
  ]);
  for (const id of allPoolIds) {
    assert.ok(combined.includes(`"${id}"`), `pool ID "${id}" missing from C# item catalogs`);
    assert.ok(!isForbiddenItemId(id), `pool ID "${id}" is forbidden`);
  }
});
