using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite covering Space direct-to-backpack loot delivery,
    /// overflow mailbox limits, deterministic loot rolling across all 11 space monster species,
    /// death notice classification, steering/collision/mine invariants, fleet pool recycling &amp; AI,
    /// cosmic act mechanics, TacticalWarpRecoil shield grant, mothership quality preservation,
    /// and Ch.11 bounty sector clamping. Zero UnityEngine dependency.
    /// </summary>
    public sealed class SpaceLootToBackpackAndConflictTests
    {
        private static int CountItemTotal(InventorySystem inv, string itemId, ItemQuality quality)
        {
            int total = 0;
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var s = inv.Stacks[i];
                    if (s != null && s.ItemId == itemId && s.Quality == quality)
                        total += s.Quantity;
                }
            }
            if (inv.OverflowMailbox != null)
            {
                for (int i = 0; i < inv.OverflowMailbox.Count; i++)
                {
                    var s = inv.OverflowMailbox[i];
                    if (s != null && s.ItemId == itemId && s.Quality == quality)
                        total += s.Quantity;
                }
            }
            return total;
        }

        private static string FindUnstackableStandardItem(float maxWeight = 2f)
        {
            foreach (var def in ItemCatalog.All)
            {
                if (def == null || string.IsNullOrEmpty(def.Id)) continue;
                if (def.MaxStack != 1) continue;
                if (def.Weight <= 0f || def.Weight > maxWeight) continue;
                if (def.GridWidth != 1 || def.GridHeight != 1) continue;
                if (HistoricalItemRules.IsPet(def) || HistoricalItemRules.IsHistorical(def)) continue;
                if (InventorySystem.IsFarmItem(def)) continue;
                return def.Id;
            }
            Assert.Fail("No suitable 1x1 unstackable standard item found in ItemCatalog.");
            return null;
        }

        // ================================================================ 1. Direct-to-backpack & Overflow

        [Test]
        public void GrantItemsDirectToBackpack_DirectAdd_AddsWithoutOverflow()
        {
            var inv = new InventorySystem(maxWeight: 100f);
            var drops = new[]
            {
                new SpaceLootCandidate("res_metals", 4, ItemQuality.Normal),
                new SpaceLootCandidate("ore_meteor", 2, ItemQuality.Silver)
            };

            var result = SpaceLootDropSystem.GrantItemsDirectToBackpack(inv, drops);

            Assert.AreEqual(6, result.TotalAddedToBackpack);
            Assert.AreEqual(0, result.TotalRoutedToOverflow);
            Assert.IsFalse(result.AnyCapacityIssue);
            Assert.AreEqual(4, CountItemTotal(inv, "res_metals", ItemQuality.Normal));
            Assert.AreEqual(2, CountItemTotal(inv, "ore_meteor", ItemQuality.Silver));
            Assert.AreEqual(0, inv.OverflowMailbox.Count);
        }

        [Test]
        public void GrantItemsDirectToBackpack_WeightExceeded_PartialFitsAndPreservesQualityInOverflow()
        {
            // res_metals weighs 0.20f each -> MaxWeight 0.45f fits 2 units, overflows 3 units.
            var inv = new InventorySystem(maxWeight: 0.45f);
            var result = SpaceLootDropSystem.GrantItemsDirectToBackpack(
                inv,
                new[] { new SpaceLootCandidate("res_metals", 5, ItemQuality.Gold) });

            Assert.AreEqual(1, result.Entries.Count);
            var entry = result.Entries[0];
            Assert.AreEqual(2, entry.AddedToBackpack);
            Assert.AreEqual(3, entry.RoutedToOverflow);
            Assert.AreEqual(InventoryRejectReason.WeightExceeded, entry.RejectReason);
            Assert.AreEqual(ItemQuality.Gold, entry.Quality);
            Assert.AreEqual(2, result.TotalAddedToBackpack);
            Assert.AreEqual(3, result.TotalRoutedToOverflow);
            Assert.IsTrue(result.AnyCapacityIssue);

            Assert.AreEqual(5, CountItemTotal(inv, "res_metals", ItemQuality.Gold));
            Assert.AreEqual(1, inv.Stacks.Count);
            Assert.AreEqual(ItemQuality.Gold, inv.Stacks[0].Quality);
            Assert.AreEqual(2, inv.Stacks[0].Quantity);
            Assert.AreEqual(1, inv.OverflowMailbox.Count);
            Assert.AreEqual("res_metals", inv.OverflowMailbox[0].ItemId);
            Assert.AreEqual(ItemQuality.Gold, inv.OverflowMailbox[0].Quality);
            Assert.AreEqual(3, inv.OverflowMailbox[0].Quantity);
        }

        [Test]
        public void GrantItemsDirectToBackpack_GridFull_PartialFitsAndPreservesQualityInOverflow()
        {
            string itemId = FindUnstackableStandardItem(maxWeight: 2f);
            var inv = new InventorySystem(maxWeight: 500f) { MaxSlots = 2 };
            Assert.IsTrue(inv.TryAddItemWithReason(itemId, 1, out _, ItemQuality.Normal));

            // 1 slot left out of MaxSlots = 2: granting qty = 3 must place 1 in backpack and 2 in overflow.
            var result = SpaceLootDropSystem.GrantItemsDirectToBackpack(
                inv,
                new[] { new SpaceLootCandidate(itemId, 3, ItemQuality.Cosmic) });

            Assert.AreEqual(1, result.Entries.Count);
            var entry = result.Entries[0];
            Assert.AreEqual(1, entry.AddedToBackpack);
            Assert.AreEqual(2, entry.RoutedToOverflow);
            Assert.AreEqual(InventoryRejectReason.GridFull, entry.RejectReason);
            Assert.AreEqual(ItemQuality.Cosmic, entry.Quality);
            Assert.AreEqual(3, CountItemTotal(inv, itemId, ItemQuality.Cosmic));
            Assert.AreEqual(1, inv.OverflowMailbox.Count);
            Assert.AreEqual(ItemQuality.Cosmic, inv.OverflowMailbox[0].Quality);
            Assert.AreEqual(2, inv.OverflowMailbox[0].Quantity);
        }

        // ================================================================ 2. TryClaimOverflowMailbox

        [Test]
        public void TryClaimOverflowMailbox_EnforcesMaxWeightAndMaxSlots_UnlessInfiniteBackpack()
        {
            string itemId = FindUnstackableStandardItem(maxWeight: 2f);
            var def = ItemCatalog.Get(itemId);
            float unitW = def.Weight;

            // Weight limit test
            var invWeight = new InventorySystem(maxWeight: unitW * 1.1f) { MaxSlots = 10 };
            invWeight.OverflowMailbox.Add(new ItemStack { ItemId = itemId, Quality = ItemQuality.Silver, Quantity = 3 });

            int firstClaim = invWeight.TryClaimOverflowMailbox();
            Assert.AreEqual(1, firstClaim);
            Assert.AreEqual(1, invWeight.Stacks.Count);
            Assert.AreEqual(ItemQuality.Silver, invWeight.Stacks[0].Quality);
            Assert.AreEqual(2, invWeight.OverflowMailbox[0].Quantity);

            // Second claim with same tight weight must claim 0
            Assert.AreEqual(0, invWeight.TryClaimOverflowMailbox());

            // Raising MaxSlots only (still tight weight) still claims 0
            invWeight.MaxSlots = 20;
            Assert.AreEqual(0, invWeight.TryClaimOverflowMailbox());

            // Slot limit test
            var invSlots = new InventorySystem(maxWeight: 500f) { MaxSlots = 1 };
            invSlots.OverflowMailbox.Add(new ItemStack { ItemId = itemId, Quality = ItemQuality.Gold, Quantity = 3 });
            Assert.AreEqual(1, invSlots.TryClaimOverflowMailbox());
            Assert.AreEqual(1, invSlots.Stacks.Count);
            Assert.AreEqual(0, invSlots.TryClaimOverflowMailbox());

            // InfiniteBackpack bypasses BOTH MaxWeight and MaxSlots
            invWeight.InfiniteBackpack = true;
            Assert.AreEqual(2, invWeight.TryClaimOverflowMailbox());
            Assert.AreEqual(0, invWeight.OverflowMailbox.Count);
            Assert.AreEqual(3, CountItemTotal(invWeight, itemId, ItemQuality.Silver));

            invSlots.InfiniteBackpack = true;
            Assert.AreEqual(2, invSlots.TryClaimOverflowMailbox());
            Assert.AreEqual(0, invSlots.OverflowMailbox.Count);
            Assert.AreEqual(3, CountItemTotal(invSlots, itemId, ItemQuality.Gold));
        }

        // ================================================================ 3. RollSpaceKillLoot

        [Test]
        public void RollSpaceKillLoot_AllSourcesAndAll11Species_ValidIdsDeterministicAndBossUniqueGated()
        {
            var allSpecies = SpaceMonsterCatalog.AllSpecies;
            Assert.AreEqual(11, allSpecies.Count, "Expected exactly 11 SpaceMonster species.");

            // Check all 11 space monster species
            for (int i = 0; i < allSpecies.Count; i++)
            {
                var sp = allSpecies[i];
                bool isSpeciesBoss = sp.ThreatTier == SpaceMonsterThreatTier.ApexBoss;
                int seed = 1000 + i * 37;

                var runA = SpaceLootDropSystem.RollSpaceKillLoot(
                    SpaceLootSourceKind.SpaceMonster, sp.SpeciesId, "planet_khardun",
                    sp.MinLevel, isElite: sp.ThreatTier == SpaceMonsterThreatTier.Elite,
                    isBoss: false, rng: new Random(seed));
                var runB = SpaceLootDropSystem.RollSpaceKillLoot(
                    SpaceLootSourceKind.SpaceMonster, sp.SpeciesId, "planet_khardun",
                    sp.MinLevel, isElite: sp.ThreatTier == SpaceMonsterThreatTier.Elite,
                    isBoss: false, rng: new Random(seed));

                Assert.IsNotEmpty(runA, $"Empty loot for species {sp.SpeciesId}");
                Assert.AreEqual(runA.Count, runB.Count, $"Non-deterministic count for {sp.SpeciesId}");
                for (int d = 0; d < runA.Count; d++)
                {
                    Assert.AreEqual(runA[d].ItemId, runB[d].ItemId, $"Non-deterministic item for {sp.SpeciesId}");
                    Assert.AreEqual(runA[d].Quantity, runB[d].Quantity, $"Non-deterministic qty for {sp.SpeciesId}");
                    Assert.AreEqual(runA[d].Quality, runB[d].Quality, $"Non-deterministic quality for {sp.SpeciesId}");

                    var def = ItemCatalog.Get(runA[d].ItemId);
                    Assert.IsNotNull(def, $"Invalid ItemCatalog ID '{runA[d].ItemId}' from {sp.SpeciesId}");
                    Assert.Greater(runA[d].Quantity, 0);

                    if (!isSpeciesBoss)
                    {
                        Assert.IsFalse(runA[d].IsBossUnique || BossUniqueItemRules.IsBossExclusive(def),
                            $"Non-boss {sp.SpeciesId} dropped BossUnique item '{runA[d].ItemId}'");
                    }
                }
            }

            // Check other required sources across normal / elite / boss variants
            SpaceLootSourceKind[] otherSources =
            {
                SpaceLootSourceKind.EnemyGuardShip,
                SpaceLootSourceKind.HostileFleetAgent,
                SpaceLootSourceKind.CosmicGravityMine,
                SpaceLootSourceKind.SanctuaryGuardian
            };

            foreach (var src in otherSources)
            {
                for (int trial = 0; trial < 20; trial++)
                {
                    bool isElite = (trial % 2 == 1) && src != SpaceLootSourceKind.CosmicGravityMine;
                    bool isBoss = false;
                    int seed = 5000 + (int)src * 100 + trial;
                    var a = SpaceLootDropSystem.RollSpaceKillLoot(src, null, "planet_ferrum_ix", 35, isElite, isBoss, new Random(seed));
                    var b = SpaceLootDropSystem.RollSpaceKillLoot(src, null, "planet_ferrum_ix", 35, isElite, isBoss, new Random(seed));

                    Assert.IsNotEmpty(a, $"Empty loot for {src} trial {trial}");
                    Assert.AreEqual(a.Count, b.Count, $"Non-deterministic count for {src}");
                    for (int d = 0; d < a.Count; d++)
                    {
                        Assert.AreEqual(a[d].ItemId, b[d].ItemId);
                        Assert.AreEqual(a[d].Quantity, b[d].Quantity);
                        var def = ItemCatalog.Get(a[d].ItemId);
                        Assert.IsNotNull(def, $"Invalid ItemCatalog ID '{a[d].ItemId}' from {src}");
                        Assert.IsFalse(a[d].IsBossUnique || BossUniqueItemRules.IsBossExclusive(def),
                            $"Non-boss {src} dropped BossUnique item '{a[d].ItemId}'");
                    }
                }
            }
        }

        // ================================================================ 4. SpaceDeathNoticeRules

        [Test]
        public void SpaceDeathNoticeRules_All11Species_ClassifyAsSpaceMonster()
        {
            var allSpecies = SpaceMonsterCatalog.AllSpecies;
            Assert.AreEqual(11, allSpecies.Count);

            for (int i = 0; i < allSpecies.Count; i++)
            {
                var sp = allSpecies[i];
                Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause(sp.SpeciesId),
                    $"SpeciesId {sp.SpeciesId} should be SpaceMonster");
                Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause(sp.NameEn),
                    $"NameEn '{sp.NameEn}' ({sp.SpeciesId}) should be SpaceMonster");
                Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause(sp.NamePt),
                    $"NamePt '{sp.NamePt}' ({sp.SpeciesId}) should be SpaceMonster");
            }

            // Explicit regression for Chrono-Abyssal Leviathan (must NOT match FleetBattle)
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("CHRONO-ABYSSAL LEVIATHAN"));
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("sm_leviathan_evo"));
        }

        // ================================================================ 5. SpaceShipSteeringRules

        [Test]
        public void SpaceShipSteeringRules_SanitizesNaNAndInfinity()
        {
            float[] badValues = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float bad in badValues)
            {
                Assert.AreEqual(0f, SpaceShipSteeringRules.Deflection(bad, 0.016f, 1f));
                Assert.AreEqual(0f, SpaceShipSteeringRules.Deflection(10f, bad, 1f));
                Assert.IsFalse(float.IsNaN(SpaceShipSteeringRules.Deflection(10f, 0.016f, bad)));
                Assert.IsFalse(float.IsInfinity(SpaceShipSteeringRules.Deflection(10f, 0.016f, bad)));

                Assert.AreEqual(0f, SpaceShipSteeringRules.Smooth(bad, bad, 0.016f));
                Assert.AreEqual(0.5f, SpaceShipSteeringRules.Smooth(bad, 0.5f, 0.016f));
                Assert.AreEqual(0.5f, SpaceShipSteeringRules.Smooth(0.5f, bad, 0.016f));
                Assert.AreEqual(0.5f, SpaceShipSteeringRules.Smooth(0.5f, 1f, bad));
            }
        }

        // ================================================================ 6. SpaceShipCollisionRules

        [Test]
        public void SpaceShipCollisionRules_SeparatingShips_DoNotInjectMinBounceSpeed()
        {
            var prevPlayer = new CosmicVec3(0f, 0f, 5f);
            var currPlayer = new CosmicVec3(0f, 0f, 6f);
            var playerVel = new CosmicVec3(0f, 0f, 3f); // moving away (+Z) with vn = +3 < MinBounceSpeed (28)
            var otherPos = CosmicVec3.Zero;

            bool collided = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                prevPlayer, currPlayer, playerVel, CosmicVec3.Forward, 4f,
                otherPos, CosmicVec3.Zero, CosmicVec3.Forward, 4f,
                out var eval);

            Assert.IsTrue(collided);
            float outVn = CosmicQuat.Dot(eval.ResolvedPlayerVelocity, eval.ContactNormal);
            Assert.Less(outVn, SpaceShipCollisionRules.MinBounceSpeed,
                "Separating ships (vn >= 0) must not receive artificial MinBounceSpeed injection.");
            Assert.AreEqual(3f, outVn, 0.01f);

            // Closing slowly (vn = -2) MUST still inject MinBounceSpeed (28f)
            bool closingCollided = SpaceShipCollisionRules.EvaluateSweptShipCollision(
                prevPlayer, new CosmicVec3(0f, 0f, 4.5f), new CosmicVec3(0f, 0f, -2f), CosmicVec3.Forward * -1f, 4f,
                otherPos, CosmicVec3.Zero, CosmicVec3.Forward, 4f,
                out var closingEval);
            Assert.IsTrue(closingCollided);
            float closingOutVn = CosmicQuat.Dot(closingEval.ResolvedPlayerVelocity, closingEval.ContactNormal);
            Assert.AreEqual(SpaceShipCollisionRules.MinBounceSpeed, closingOutVn, 0.01f);
        }

        // ================================================================ 7. SpaceCosmicMineRules

        [Test]
        public void SpaceCosmicMineRules_MagneticOwnerClearance_IsAtLeastLiveOwnerClearance()
        {
            // Sweep owner distance around 8.0m..10.5m: whenever a mine magnetically latches on an enemy
            // inside LiveTriggerRadius, live proximity detonation must also be allowed (no dead zone).
            for (int step = 70; step <= 110; step++)
            {
                float playerDist = step * 0.1f;
                bool latched = SpaceCosmicMineRules.ShouldMineMagneticLatch(true, nearestEnemyDistance: 10f, playerDistance: playerDist);
                bool canDetonate = SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, nearestEnemyDistance: 10f, playerDistance: playerDist);
                if (latched)
                {
                    Assert.IsTrue(canDetonate,
                        $"Dead zone detected at playerDistance={playerDist:0.0}m: MagneticLatch=true but ProximityDetonateLive=false.");
                }
            }
        }

        // ================================================================ 8. SpaceFleetSimulationRules

        [Test]
        public void SpaceFleetSimulationRules_RecyclesDeadSlots_EnforcesIntroFloor_AndRetaliates()
        {
            // a) Dead slot recycling in 120-slot pool
            var engine = new SpaceFleetSimulationEngine(maxAgents: 120);
            for (int i = 0; i < 120; i++)
            {
                int id = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor,
                    new CosmicVec3(i * 10f, 0f, 500f), CosmicVec3.Forward);
                Assert.AreEqual(i, id);
            }
            Assert.AreEqual(-1, engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor,
                CosmicVec3.Zero, CosmicVec3.Forward, 1f, 1f, 1f, 1f, 0, out bool fullRecycled));
            Assert.IsFalse(fullRecycled);

            Assert.IsTrue(engine.DamageAgent(7, 999999f, out bool killed));
            Assert.IsTrue(killed);
            int reused = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate,
                new CosmicVec3(100f, 50f, 100f), CosmicVec3.Forward, 1f, 1f, 1f, 1f, 42, out bool didRecycle);
            Assert.IsTrue(didRecycle);
            Assert.AreEqual(7, reused);
            Assert.IsTrue(engine.TryGetAgentSnapshot(reused, out var snap));
            Assert.AreEqual(1, snap.Alive);
            Assert.AreEqual(snap.MaxHealth, snap.Health, 0.01f);
            Assert.AreEqual(SpaceFleetFaction.AlliedAnu, snap.Faction);
            Assert.AreEqual(42, snap.TagId);
            Assert.AreEqual(-1, snap.LastAttackerIndex);

            // b) PreventHostileKillsDuringIntro 25% floor in DamageAgent
            var introEng = new SpaceFleetSimulationEngine(maxAgents: 16) { PreventHostileKillsDuringIntro = true };
            int hIdx = introEng.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor,
                new CosmicVec3(0f, 0f, 200f), CosmicVec3.Forward);
            Assert.IsTrue(introEng.TryGetAgentSnapshot(hIdx, out var before));
            Assert.IsTrue(introEng.DamageAgent(hIdx, 999999f, out bool introKilled));
            Assert.IsFalse(introKilled);
            Assert.IsTrue(introEng.TryGetAgentSnapshot(hIdx, out var after));
            Assert.AreEqual(1, after.Alive);
            Assert.AreEqual(before.MaxHealth * 0.25f, after.Health, 0.01f);

            // c) HostilesPrioritizeMothership retaliates against live attacker
            var retEng = new SpaceFleetSimulationEngine(maxAgents: 16) { HostilesPrioritizeMothership = true };
            int hostile = retEng.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate,
                new CosmicVec3(0f, 0f, 250f), CosmicVec3.Forward);
            int ally = retEng.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate,
                new CosmicVec3(0f, 0f, 450f), CosmicVec3.Forward * -1f);
            retEng.SetAgentForward(hostile, CosmicVec3.Forward, initialFireCooldown: 0f);
            retEng.SetAgentForward(ally, CosmicVec3.Forward * -1f, initialFireCooldown: 99f);
            Assert.IsTrue(retEng.DamageAgent(hostile, 1f, out _, ally));

            int shots = retEng.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 100f, false, CosmicVec3.Zero);
            Assert.Greater(shots, 0, "Expected hostile frigate to retaliate at live ally attacker.");
            bool hitAlly = false;
            for (int s = 0; s < shots; s++)
            {
                var ev = retEng.GetShotEvent(s);
                if (ev.AttackerAgentIndex == hostile)
                {
                    Assert.AreEqual(ally, ev.VictimAgentIndex, "Hostile with live attacker must retaliate instead of shooting Mothership.");
                    hitAlly = true;
                }
            }
            Assert.IsTrue(hitAlly);
        }

        // ================================================================ 9. CosmicActMechanicsRules

        [Test]
        public void CosmicActMechanicsRules_Act6ShieldDrainAndPreDamageDr()
        {
            var act6 = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act6Id);
            act6.BossRegenShieldRatio = 1f;
            const float bossMaxHp = 10000f;
            float shieldMax = bossMaxHp * CosmicActMechanicsRules.BossRegenShieldMaxHpFraction;

            // Pre-damage DR active while shield > 0.05
            Assert.AreEqual(0.60f, CosmicActMechanicsRules.GetIncomingDamageMultiplier(act6), 0.001f);

            // Half drain
            float bleed1 = CosmicActMechanicsRules.DamageBossRegenShield(act6, shieldMax * 0.5f, bossMaxHp);
            Assert.AreEqual(0f, bleed1, 0.01f);
            Assert.AreEqual(0.5f, act6.BossRegenShieldRatio, 0.01f);

            // Over-drain drops ratio to 0 and returns exact excess
            float bleed2 = CosmicActMechanicsRules.DamageBossRegenShield(act6, shieldMax * 0.5f + 350f, bossMaxHp);
            Assert.AreEqual(0f, act6.BossRegenShieldRatio, 0.0001f);
            Assert.AreEqual(350f, bleed2, 0.1f);
            Assert.AreEqual(1.0f, CosmicActMechanicsRules.GetIncomingDamageMultiplier(act6), 0.001f);

            // Act II relay pylons pre-damage DR
            var act2 = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act2Id);
            Assert.Greater(act2.SubObjectivesAlive, 0);
            Assert.Less(CosmicActMechanicsRules.GetIncomingDamageMultiplier(act2), 1f);
        }

        // ================================================================ 10. ShipUniqueSkillCatalog

        [Test]
        public void ShipUniqueSkillCatalog_TacticalWarpRecoil_Grants35PercentShield()
        {
            var state = new ShipUniqueSkillCombatState();
            state.BindShip("ship_anu_railgun_destroyer");

            int slot1Based = -1;
            for (int i = 0; i < state.ActiveSkills.Count; i++)
            {
                if (state.ActiveSkills[i].EffectKind == ShipUniqueSkillEffectKind.TacticalWarpRecoil)
                {
                    slot1Based = i + 1;
                    break;
                }
            }
            Assert.Greater(slot1Based, 0, "TacticalWarpRecoil not found on ship_anu_railgun_destroyer.");

            var stats = new MothershipComputedStats { MaxHullHp = 1000f, MaxShieldHp = 1000f, MaxAttackEnergy = 200f };
            var combat = new MothershipCombatState { CurrentHullHp = 1000f, CurrentShieldHp = 200f, CurrentAttackEnergy = 200f };

            var trigger = state.TryActivateSlot(slot1Based, combat, stats);
            Assert.IsTrue(trigger.Ok, trigger.Reason);
            Assert.AreEqual(550f, combat.CurrentShieldHp, 0.1f, "Expected +35% MaxShieldHp (+350) from TacticalWarpRecoil.");
        }

        // ================================================================ 11. MothershipLoadoutSystem

        [Test]
        public void MothershipLoadoutSystem_SwapAndUnequip_PreserveNonNormalQuality()
        {
            var inv = new InventorySystem(maxWeight: 500f);
            var loadout = new MothershipLoadoutState();

            Assert.IsTrue(inv.AddItem("ship_wpn_twin_laser", 1, ItemQuality.Gold));
            Assert.IsTrue(inv.AddItem("ship_wpn_heavy_torpedo", 1, ItemQuality.Cosmic));

            Assert.IsTrue(MothershipLoadoutSystem.Equip(loadout, "ship_wpn_twin_laser", inv, out string eq1Msg), eq1Msg);
            Assert.AreEqual("ship_wpn_twin_laser", loadout.GetEquippedId(MothershipSlotType.Weapon));
            Assert.AreEqual(ItemQuality.Gold, loadout.GetEquippedQuality(MothershipSlotType.Weapon));

            // Swap: twin_laser (Gold) must return to inventory with Gold quality
            Assert.IsTrue(MothershipLoadoutSystem.Equip(loadout, "ship_wpn_heavy_torpedo", inv, out string eq2Msg), eq2Msg);
            Assert.AreEqual("ship_wpn_heavy_torpedo", loadout.GetEquippedId(MothershipSlotType.Weapon));
            Assert.AreEqual(ItemQuality.Cosmic, loadout.GetEquippedQuality(MothershipSlotType.Weapon));
            Assert.AreEqual(1, CountItemTotal(inv, "ship_wpn_twin_laser", ItemQuality.Gold));
            Assert.AreEqual(0, CountItemTotal(inv, "ship_wpn_twin_laser", ItemQuality.Normal));

            // Unequip: heavy_torpedo (Cosmic) must return to inventory with Cosmic quality
            Assert.IsTrue(MothershipLoadoutSystem.Unequip(loadout, MothershipSlotType.Weapon, inv, out string unMsg), unMsg);
            Assert.AreEqual("", loadout.GetEquippedId(MothershipSlotType.Weapon));
            Assert.AreEqual(1, CountItemTotal(inv, "ship_wpn_heavy_torpedo", ItemQuality.Cosmic));
            Assert.AreEqual(0, CountItemTotal(inv, "ship_wpn_heavy_torpedo", ItemQuality.Normal));
        }

        // ================================================================ 12. SpaceBountyAndEventSystem

        [Test]
        public void SpaceBountyAndEventSystem_Chapter11_NeverWrapsToTerraNova()
        {
            var ch0 = SpaceBountyAndEventSystem.GenerateSectorBounties(60, 0, 20261230);
            var ch10 = SpaceBountyAndEventSystem.GenerateSectorBounties(60, 10, 20261230);
            var ch11 = SpaceBountyAndEventSystem.GenerateSectorBounties(60, 11, 20261230);

            Assert.IsNotEmpty(ch0);
            Assert.IsNotEmpty(ch10);
            Assert.IsNotEmpty(ch11);

            string terraNovaId = ch0[0].SectorPlanetId;
            for (int i = 0; i < ch11.Count; i++)
            {
                Assert.AreNotEqual(terraNovaId, ch11[i].SectorPlanetId, "Chapter 11 bounty wrapped back to Terra Nova!");
                Assert.AreEqual(ch10[0].SectorPlanetId, ch11[i].SectorPlanetId, "Chapter 11 bounty must clamp to final sector.");
            }

            var evt10 = SpaceBountyAndEventSystem.GetActiveSectorEvent(10, 20261230);
            var evt11 = SpaceBountyAndEventSystem.GetActiveSectorEvent(11, 20261230);
            Assert.AreNotEqual(terraNovaId, evt11.SectorPlanetId, "Chapter 11 sector event wrapped back to Terra Nova!");
            Assert.AreEqual(evt10.SectorPlanetId, evt11.SectorPlanetId);
        }
    }
}
