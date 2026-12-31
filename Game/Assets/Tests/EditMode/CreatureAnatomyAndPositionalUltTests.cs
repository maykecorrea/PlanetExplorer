using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode NUnit tests and shader disk guard for Wave 3:
    /// 1) CreatureAnatomyCatalog iconic profiles, slender vs brute multipliers, clawless kite, stat scaling;
    /// 2) BossPositionalUltimateRules clamping, hit geometry, BossTierStats integration, NaN safety, 3.5s vulnerability;
    /// 3) DriveBossFaltandoCatalog counts (20 + 16 = 36, 168 skills), duplicate skips, zero icons, single HP scaling;
    /// 4) DriveBossPackCatalog promotion (19 x 6 = 114), disabled thumbnails, slot-5 ult clamping;
    /// 5) PlanetaryMonsterCatalog selective Apex promotion (51 x 3 + 9 x 6 = 207), empty s4..s6 icons;
    /// 6) SpaceMonsterCatalog strict unpromoted guard (11 x 3 = 33);
    /// 7) VFX_EnemyTelegraphSDF.shader disk guard (Mode 4 ExpandingShockRing, UnityPerMaterial CBUFFER, URP only);
    /// 8) PlanetaryMonsterAnimRules.ResolveClipAlias, ShouldLoopClip, and GetRecommendedAttackDurationSec.
    /// Runs in both Unity EditMode and PureCoreEditMode.dll (zero engine dependencies).
    /// </summary>
    public sealed class CreatureAnatomyAndPositionalUltTests
    {
        private static readonly string[] ExpectedApexSpeciesIds =
        {
            "pm_leviata_areia",
            "pm_tita_exoesqueleto",
            "pm_serafim_coral",
            "pm_sentinela_plasma",
            "pm_fole_duna_vidro_sussurrante",
            "pm_altar_corola_bicefalo",
            "pm_fenda_mandibula_tricefala",
            "pm_coluna_cerebro_incandescente",
            "pm_vela_ossea_tempestade"
        };

        private static readonly string[] CanonicalUltPatternKeys =
        {
            "SafePocketCircles",
            "SweepingStraightLines",
            "ClockRays360",
            "ExpandingShockRings",
            "MultiBeatSequence"
        };

        private static readonly string[] ForbiddenLegacyShaderTokens =
        {
            "UnityCG.cginc",
            "CGPROGRAM",
            "ENDCG",
            "AutoLight.cginc",
            "Lighting.cginc",
            "tex2D("
        };

        private static string FindGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string current = seeds[s];
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(current); depth++)
                {
                    string direct = Path.Combine(current, "Game", "Assets");
                    if (Directory.Exists(direct))
                        return direct;

                    if (string.Equals(Path.GetFileName(current), "Assets", StringComparison.OrdinalIgnoreCase))
                    {
                        string parent = Path.GetDirectoryName(current);
                        if (!string.IsNullOrEmpty(parent) &&
                            string.Equals(Path.GetFileName(parent), "Game", StringComparison.OrdinalIgnoreCase))
                        {
                            return current;
                        }
                    }

                    string next = Path.GetDirectoryName(current);
                    if (string.Equals(next, current, StringComparison.Ordinal))
                        break;
                    current = next;
                }
            }

            Assert.Fail($"Could not locate Game/Assets root from CWD='{Directory.GetCurrentDirectory()}' or BaseDirectory='{AppContext.BaseDirectory}'.");
            return string.Empty;
        }

        private static bool ContainsStringIgnoreCase(IReadOnlyList<string> list, string target)
        {
            if (list == null)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], target, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsCanonicalUltPatternKey(string key)
        {
            for (int i = 0; i < CanonicalUltPatternKeys.Length; i++)
            {
                if (string.Equals(CanonicalUltPatternKeys[i], key, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // 1. CreatureAnatomyCatalog
        // ------------------------------------------------------------------

        [Test]
        public void CreatureAnatomy_IconicCreatures_MatchDocumentedAnatomyAndBoneBudgets()
        {
            CreatureAnatomyProfile bf39 = CreatureAnatomyCatalog.GetProfile("bf_39");
            Assert.IsNotNull(bf39);
            Assert.AreEqual(18, bf39.TentacleChainCount, "bf_39 must have 18 dedicated tentacle chains.");
            Assert.GreaterOrEqual(bf39.RecommendedBoneCount, 131, "bf_39 must recommend at least 131 bones.");
            Assert.AreEqual(CreatureLocomotionMode.TentacleGlide, bf39.Locomotion);
            Assert.AreEqual(CreatureAttackStyle.TentacleLash, bf39.AttackStyle);
            Assert.GreaterOrEqual(
                CreatureAnatomyCatalog.DeriveRecommendedBones(bf39),
                bf39.TentacleChainCount * CreatureAnatomyCatalog.MinBonesPerTentacleChain);

            CreatureAnatomyProfile bf20 = CreatureAnatomyCatalog.GetProfile("bf_20");
            Assert.IsNotNull(bf20);
            Assert.AreEqual(CreatureLocomotionMode.AerialWinged, bf20.Locomotion, "bf_20 must be aerial winged.");
            Assert.AreEqual(CreatureAttackStyle.WingBeatAndBeak, bf20.AttackStyle);
            Assert.AreEqual(2, bf20.WingCount);
            Assert.IsTrue(ContainsStringIgnoreCase(bf20.RecommendedActionKeys, "wing_beat"), "bf_20 must expose wing_beat.");
            Assert.IsTrue(ContainsStringIgnoreCase(bf20.RecommendedActionKeys, "beak_lunge"), "bf_20 must expose beak_lunge.");
            Assert.IsTrue(ContainsStringIgnoreCase(bf20.RecommendedActionKeys, "talon_dive"), "bf_20 must expose talon_dive.");

            CreatureAnatomyProfile bf27 = CreatureAnatomyCatalog.GetProfile("bf_27");
            Assert.IsNotNull(bf27);
            Assert.AreEqual(4, bf27.ArmCount, "bf_27 must have 4 arms.");
            Assert.AreEqual(CreatureAttackStyle.MultiArmFlurry, bf27.AttackStyle);
            Assert.AreEqual(62, bf27.RecommendedBoneCount);

            CreatureAnatomyProfile carapaca = CreatureAnatomyCatalog.GetProfile("monster_f2_general_carapaca");
            Assert.IsNotNull(carapaca);
            Assert.AreEqual(4, carapaca.ArmCount, "monster_f2_general_carapaca must have 4 arms.");
            Assert.AreEqual(CreatureAttackStyle.MultiArmFlurry, carapaca.AttackStyle);

            CreatureAnatomyProfile bf38 = CreatureAnatomyCatalog.GetProfile("bf_38");
            Assert.IsNotNull(bf38);
            Assert.AreEqual(4, bf38.WingCount, "bf_38 must have 4 wings.");
            Assert.AreEqual(6, bf38.LegCount, "bf_38 must have 6 insect legs.");
            Assert.AreEqual(50, bf38.RecommendedBoneCount);

            CreatureAnatomyProfile hydra = CreatureAnatomyCatalog.GetProfile("khardun_general_dragao_tres_cabecas");
            Assert.IsNotNull(hydra);
            Assert.AreEqual(3, hydra.HeadCount, "khardun_general_dragao_tres_cabecas must have 3 heads.");
            Assert.AreEqual(CreatureAttackStyle.MultiHeadBarrage, hydra.AttackStyle);

            // Alias canonicalization should resolve identically.
            CreatureAnatomyProfile hydraAlias = CreatureAnatomyCatalog.GetProfile("dragao_tres_cabecas");
            Assert.AreEqual(hydra.CanonicalId, hydraAlias.CanonicalId);
            Assert.AreEqual(3, hydraAlias.HeadCount);

            // Null / empty input falls back safely without returning null.
            Assert.IsNotNull(CreatureAnatomyCatalog.GetProfile(null));
            Assert.IsNotNull(CreatureAnatomyCatalog.GetProfile("   "));
        }

        [Test]
        public void CreatureAnatomy_SlenderVsBrute_AndClawlessRangedKite_HoldInvariants()
        {
            CreatureAnatomyProfile slenderBird = CreatureAnatomyCatalog.GetProfile("bf_20");
            CreatureAnatomyProfile slenderMoth = CreatureAnatomyCatalog.GetProfile("bf_38");
            CreatureAnatomyProfile bruteAlchemist = CreatureAnatomyCatalog.GetProfile("bf_27");
            CreatureAnatomyProfile bruteToad = CreatureAnatomyCatalog.GetProfile("bf_32");

            Assert.AreEqual(CreatureBodyClass.SlenderAgile, slenderBird.BodyClass);
            Assert.AreEqual(CreatureBodyClass.SlenderAgile, slenderMoth.BodyClass);
            Assert.AreEqual(CreatureBodyClass.BruteHeavy, bruteAlchemist.BodyClass);
            Assert.AreEqual(CreatureBodyClass.BruteHeavy, bruteToad.BodyClass);

            Assert.Greater(slenderBird.MoveSpeedMultiplier, bruteAlchemist.MoveSpeedMultiplier);
            Assert.Less(slenderBird.AttackIntervalMultiplier, bruteAlchemist.AttackIntervalMultiplier);
            Assert.Less(slenderBird.HpMultiplier, bruteAlchemist.HpMultiplier);
            Assert.Less(slenderBird.DamageMultiplier, bruteAlchemist.DamageMultiplier);

            Assert.Greater(slenderMoth.MoveSpeedMultiplier, bruteToad.MoveSpeedMultiplier);
            Assert.Less(slenderMoth.HpMultiplier, bruteToad.HpMultiplier);
            Assert.Less(slenderMoth.DamageMultiplier, bruteToad.DamageMultiplier);

            // Clawless creature uses ranged kite with positive backoff distance.
            Assert.IsFalse(slenderMoth.HasClaws, "bf_38 is clawless.");
            Assert.AreEqual(CreatureAttackStyle.RangedKite, slenderMoth.AttackStyle, "Clawless bf_38 must use RangedKite.");
            Assert.Greater(slenderMoth.KiteBackoffRangeMeters, 0f);
            Assert.Greater(slenderMoth.PreferredEngageRangeMeters, slenderMoth.KiteBackoffRangeMeters);

            CreatureAnatomyProfile serpent = CreatureAnatomyCatalog.GetProfile("vaelmora_boss_serpent");
            Assert.IsFalse(serpent.HasClaws);
            Assert.Greater(serpent.KiteBackoffRangeMeters, 0f);

            // Stat factor scaling helper and NaN safety.
            float hp = 1000f;
            float atk = 100f;
            float speed = 5f;
            float interval = 1.5f;
            CreatureAnatomyCatalog.ApplyAnatomyStatFactors(ref hp, ref atk, ref speed, ref interval, slenderBird);
            Assert.AreEqual(1000f * slenderBird.HpMultiplier, hp, 0.01);
            Assert.AreEqual(100f * slenderBird.DamageMultiplier, atk, 0.01);
            Assert.AreEqual(5f * slenderBird.MoveSpeedMultiplier, speed, 0.01);
            Assert.AreEqual(1.5f * slenderBird.AttackIntervalMultiplier, interval, 0.01);

            float nanHp = float.NaN;
            float negAtk = -50f;
            float infSpeed = float.PositiveInfinity;
            float zeroInterval = 0f;
            CreatureAnatomyCatalog.ApplyAnatomyStatFactors(ref nanHp, ref negAtk, ref infSpeed, ref zeroInterval, bruteToad);
            Assert.IsFalse(float.IsNaN(nanHp));
            Assert.AreEqual(0f, nanHp, 1e-5);
            Assert.AreEqual(0f, negAtk, 1e-5);
            Assert.AreEqual(0f, infSpeed, 1e-5);
            Assert.AreEqual(0.1f, zeroInterval, 1e-5);
        }

        // ------------------------------------------------------------------
        // 2. BossPositionalUltimateRules
        // ------------------------------------------------------------------

        [Test]
        public void BossPositionalUltimate_ClampUltimateDamageFraction_StaysStrictlyIn75To95Percent()
        {
            float[] inputs =
            {
                -10f,
                -0.25f,
                0f,
                0.01f,
                0.50f,
                0.749f,
                0.75f,
                0.85f,
                0.90f,
                0.95f,
                0.951f,
                1.20f,
                5.0f,
                float.NaN,
                float.PositiveInfinity,
                float.NegativeInfinity
            };

            for (int i = 0; i < inputs.Length; i++)
            {
                float clamped = BossPositionalUltimateRules.ClampUltimateDamageFraction(inputs[i]);
                Assert.IsFalse(float.IsNaN(clamped), $"Clamped result must never be NaN for raw={inputs[i]}.");
                Assert.GreaterOrEqual(clamped, 0.75f, $"Raw={inputs[i]} clamped below 0.75f.");
                Assert.LessOrEqual(clamped, 0.95f, $"Raw={inputs[i]} clamped above 0.95f.");
            }

            Assert.AreEqual(0.75f, BossPositionalUltimateRules.ClampUltimateDamageFraction(0.10f), 1e-5);
            Assert.AreEqual(0.95f, BossPositionalUltimateRules.ClampUltimateDamageFraction(1.40f), 1e-5);
            Assert.AreEqual(0.85f, BossPositionalUltimateRules.ClampUltimateDamageFraction(float.NaN), 1e-5);
            Assert.AreEqual(0.85f, BossPositionalUltimateRules.ClampUltimateDamageFraction(0f), 1e-5);
            Assert.AreEqual(0.88f, BossPositionalUltimateRules.ClampUltimateDamageFraction(0.88f), 1e-5);
        }

        [Test]
        public void BossPositionalUltimate_GeometryEvaluators_HandleHitsMissesAndBlinkGap()
        {
            // Safe pockets
            var pockets = new[] { new SafePocketZone(6f, 0f, 2.5f) };
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateSafePocketHit(0f, 0f, 0f, 0f, 15f, pockets));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSafePocketHit(6.5f, 0.5f, 0f, 0f, 15f, pockets));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSafePocketHit(20f, 0f, 0f, 0f, 15f, pockets));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSafePocketHit(float.NaN, 0f, 0f, 0f, 15f, pockets));

            // Sweeping line
            var line = new SweepingLineZone(0f, 0f, 1f, 0f, 20f, 1.5f);
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateSweepingLineHit(10f, 0.5f, line));
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateSweepingLineHit(10f, 1.5f, line));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSweepingLineHit(10f, 1.6f, line));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSweepingLineHit(25f, 0f, line));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSweepingLineHit(-2f, 0f, line));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateSweepingLineHit(0f, 0f, new SweepingLineZone(0f, 0f, 0f, 0f, 10f, 1f)));

            // Clock rays 360 (with blink gap)
            var activeRays = new ClockRayConfig(0f, 0f, 20f, 4, 0.12f, 0f, blinkGapActive: false);
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateClockRayHit(10f, 0f, activeRays), "Angle 0 hits ray 0.");
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateClockRayHit(0f, 10f, activeRays), "Angle PI/2 hits ray 1.");
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateClockRayHit(7f, 7f, activeRays), "Angle PI/4 is between 4 rays.");
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateClockRayHit(25f, 0f, activeRays), "Outside outer radius must miss.");

            var rotatedRays = new ClockRayConfig(0f, 0f, 20f, 4, 0.12f, (float)(Math.PI * 0.25), blinkGapActive: false);
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateClockRayHit(7f, 7f, rotatedRays), "Rotated phase hits PI/4.");

            var blinkRays = new ClockRayConfig(0f, 0f, 20f, 4, 0.12f, 0f, blinkGapActive: true);
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateClockRayHit(10f, 0f, blinkRays), "Blink gap must make rays safe.");

            // Expanding shock ring
            var ring = new ShockRingZone(0f, 0f, 6f, 9f);
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateExpandingRingHit(7.5f, 0f, ring));
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateExpandingRingHit(6f, 0f, ring));
            Assert.IsTrue(BossPositionalUltimateRules.EvaluateExpandingRingHit(9f, 0f, ring));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateExpandingRingHit(4f, 0f, ring));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateExpandingRingHit(10f, 0f, ring));
            Assert.IsFalse(BossPositionalUltimateRules.EvaluateExpandingRingHit(5f, 0f, new ShockRingZone(0f, 0f, 9f, 6f)));
        }

        [Test]
        public void BossPositionalUltimate_ComputeFinalDamage_IntegratesBossTierStatsAndGuard()
        {
            BossTierStats tier1x = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Encounter1x);
            BossTierStats tier2x = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Rematch2x);
            Assert.IsNotNull(tier1x);
            Assert.IsNotNull(tier2x);
            Assert.Greater(tier2x.DamageMultiplier, tier1x.DamageMultiplier);

            const float maxHp = 1000f;
            float dmg1x = BossPositionalUltimateRules.ComputeFinalDamage(maxHp, 0.85f, tier1x.DamageMultiplier, playerInGuard: false);
            float dmg2x = BossPositionalUltimateRules.ComputeFinalDamage(maxHp, 0.85f, tier2x.DamageMultiplier, playerInGuard: false);
            float dmgGuard = BossPositionalUltimateRules.ComputeFinalDamage(maxHp, 0.85f, tier1x.DamageMultiplier, playerInGuard: true);

            Assert.AreEqual(maxHp * 0.85f * tier1x.DamageMultiplier, dmg1x, 0.05);
            Assert.AreEqual(maxHp * 0.85f * tier2x.DamageMultiplier, dmg2x, 0.05);
            Assert.Greater(dmg2x, dmg1x);
            Assert.AreEqual(dmg1x * BossPositionalUltimateRules.GuardMitigationMultiplier, dmgGuard, 0.05);

            // Clamping applies even to extreme fractions passed to ComputeFinalDamage.
            Assert.AreEqual(maxHp * 0.75f, BossPositionalUltimateRules.ComputeFinalDamage(maxHp, 0.10f, 1f, false), 0.05);
            Assert.AreEqual(maxHp * 0.95f, BossPositionalUltimateRules.ComputeFinalDamage(maxHp, 2.50f, 1f, false), 0.05);
            Assert.AreEqual(0f, BossPositionalUltimateRules.ComputeFinalDamage(0f, 0.85f, 1f, false), 1e-5);
            Assert.AreEqual(0f, BossPositionalUltimateRules.ComputeFinalDamage(float.NaN, 0.85f, 1f, false), 1e-5);
            Assert.AreEqual(maxHp * 0.85f, BossPositionalUltimateRules.ComputeFinalDamage(maxHp, 0.85f, float.NaN, false), 0.05);
        }

        [Test]
        public void BossPositionalUltimate_StepState_RejectsNaN_AndTriggers35SecVulnerableWindow()
        {
            var beats = new[]
            {
                new BossUltimateBeatDef(
                    PositionalUltimatePattern.ExpandingShockRings,
                    beatDelaySec: 0f,
                    castSec: 1.0f,
                    activeSec: 1.0f,
                    damageFractionMaxHp: 0.85f,
                    outerRadius: 18f,
                    innerRadius: 4f)
            };
            var def = new BossPositionalUltimateDef(
                "test_ult",
                "test_boss",
                PositionalUltimatePattern.ExpandingShockRings,
                totalCastSec: 1.0f,
                totalActiveSec: 1.0f,
                damageFractionMaxHp: 1.50f,
                arenaRadiusMeters: 20f,
                beats: beats);

            Assert.AreEqual(0.95f, def.DamageFractionMaxHp, 1e-5);
            Assert.AreEqual(3.5f, def.PostUltVulnerableSec, 1e-5);

            var state = new BossPositionalUltimateState();
            BossPositionalUltimateRules.BeginState(state, def);
            Assert.IsTrue(state.IsActive);
            Assert.AreEqual(BossUltimatePhase.Telegraph, state.Phase);

            // Reject invalid dt deltas without corrupting state.
            Assert.IsFalse(BossPositionalUltimateRules.StepState(state, def, float.NaN));
            Assert.IsFalse(BossPositionalUltimateRules.StepState(state, def, 0f));
            Assert.IsFalse(BossPositionalUltimateRules.StepState(state, def, -0.5f));
            Assert.IsFalse(BossPositionalUltimateRules.StepState(state, def, float.PositiveInfinity));
            Assert.IsFalse(BossPositionalUltimateRules.StepState(state, def, float.NegativeInfinity));
            Assert.AreEqual(0f, state.ElapsedSec, 1e-5);

            // Poisoned NaN state recovers cleanly on valid positive step.
            state.ElapsedSec = float.NaN;
            Assert.IsTrue(BossPositionalUltimateRules.StepState(state, def, 0.5f));
            Assert.IsFalse(float.IsNaN(state.ElapsedSec));
            Assert.AreEqual(0.5f, state.ElapsedSec, 1e-5);
            Assert.AreEqual(BossUltimatePhase.Telegraph, state.Phase);

            // Enter Active phase (t = 1.2s).
            Assert.IsTrue(BossPositionalUltimateRules.StepState(state, def, 0.7f));
            Assert.AreEqual(BossUltimatePhase.Active, state.Phase);

            // Cross beat end (t = 2.1s) -> triggers 3.5s post-ult vulnerable window.
            Assert.IsTrue(BossPositionalUltimateRules.StepState(state, def, 0.9f));
            Assert.AreEqual(BossUltimatePhase.Vulnerable, state.Phase);
            Assert.IsTrue(state.IsVulnerableWindow);
            Assert.AreEqual(3.5f, state.VulnerableRemainingSec, 1e-4);
            Assert.AreEqual(BossPositionalUltimateRules.PostUltVulnerableDamageTakenMult, state.DamageTakenMultiplier, 1e-4);

            // Advance partway through vulnerability.
            Assert.IsTrue(BossPositionalUltimateRules.StepState(state, def, 2.0f));
            Assert.IsTrue(state.IsVulnerableWindow);
            Assert.AreEqual(1.5f, state.VulnerableRemainingSec, 1e-4);

            // Finish vulnerability window.
            Assert.IsTrue(BossPositionalUltimateRules.StepState(state, def, 1.6f));
            Assert.IsFalse(state.IsVulnerableWindow);
            Assert.IsFalse(state.IsActive);
            Assert.AreEqual(BossUltimatePhase.Completed, state.Phase);
            Assert.AreEqual(0f, state.VulnerableRemainingSec, 1e-5);

            // Presets exist for showcase bosses and all obey [0.75, 0.95].
            Assert.IsNotNull(BossPositionalUltimateRules.TryGetPresetForSkill("bf_38_s6"));
            Assert.IsNotNull(BossPositionalUltimateRules.TryGetPresetForSkill("bf_27_s6"));
            Assert.IsNotNull(BossPositionalUltimateRules.TryGetPresetForSkill("bf_32_s6"));
            Assert.IsNotNull(BossPositionalUltimateRules.TryGetPresetForSkill("bf_39_s6"));
            Assert.Greater(BossPositionalUltimateRules.AllPresets.Count, 0);
            for (int i = 0; i < BossPositionalUltimateRules.AllPresets.Count; i++)
            {
                BossPositionalUltimateDef preset = BossPositionalUltimateRules.AllPresets[i];
                Assert.GreaterOrEqual(preset.DamageFractionMaxHp, 0.75f, preset.SkillId);
                Assert.LessOrEqual(preset.DamageFractionMaxHp, 0.95f, preset.SkillId);
            }
        }

        // ------------------------------------------------------------------
        // 3. DriveBossFaltandoCatalog
        // ------------------------------------------------------------------

        [Test]
        public void DriveBossFaltandoCatalog_CountsDuplicatesIconsUltimatesAndSingleHpScaling()
        {
            Assert.IsFalse(DriveBossFaltandoCatalog.DriveBossSkillThumbnailsEnabled);
            Assert.AreEqual(20, DriveBossFaltandoCatalog.Bosses.Count);
            Assert.AreEqual(16, DriveBossFaltandoCatalog.MiniBosses.Count);
            Assert.AreEqual(36, DriveBossFaltandoCatalog.All.Count);
            Assert.AreEqual(168, DriveBossFaltandoCatalog.AllSkills.Count);

            // Deduplicated skipped IDs must never exist.
            Assert.IsNull(DriveBossFaltandoCatalog.FindById("bf_06"));
            Assert.IsNull(DriveBossFaltandoCatalog.FindById("bf_08"));
            Assert.IsNull(DriveBossFaltandoCatalog.FindById("bf_13"));

            var seenEntryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < DriveBossFaltandoCatalog.All.Count; i++)
            {
                DriveBossFaltandoDef entry = DriveBossFaltandoCatalog.All[i];
                Assert.IsNotNull(entry);
                Assert.IsTrue(seenEntryIds.Add(entry.Id), $"Duplicate entry ID '{entry.Id}'.");
                Assert.AreNotEqual("bf_06", entry.Id);
                Assert.AreNotEqual("bf_08", entry.Id);
                Assert.AreNotEqual("bf_13", entry.Id);

                int expectedSkillCount = entry.Rank == DriveBossFaltandoRank.Boss ? 6 : 3;
                Assert.AreEqual(expectedSkillCount, entry.Skills.Count, $"Unexpected skill count for '{entry.Id}'.");

                int ultCount = 0;
                for (int s = 0; s < entry.Skills.Count; s++)
                {
                    DriveBossFaltandoSkillDef sk = entry.Skills[s];
                    Assert.IsNotNull(sk);
                    Assert.IsTrue(seenSkillIds.Add(sk.SkillId), $"Duplicate skill ID '{sk.SkillId}'.");
                    Assert.AreEqual(s, sk.SlotIndex, $"Slot index mismatch on '{sk.SkillId}'.");
                    Assert.AreEqual(string.Empty, sk.IconResourcePath, $"IconResourcePath must be empty on '{sk.SkillId}'.");

                    if (sk.IsUltimate)
                    {
                        ultCount++;
                        Assert.AreEqual(expectedSkillCount - 1, sk.SlotIndex, $"Ultimate must sit on last slot for '{entry.Id}'.");
                        if (entry.Rank == DriveBossFaltandoRank.Boss)
                        {
                            Assert.GreaterOrEqual(sk.DamageFractionMaxHp, 0.75f, $"Boss ult too low on '{sk.SkillId}'.");
                            Assert.LessOrEqual(sk.DamageFractionMaxHp, 0.95f, $"Boss ult too high on '{sk.SkillId}'.");
                            Assert.IsTrue(IsCanonicalUltPatternKey(sk.UltPatternKey), $"Invalid UltPatternKey '{sk.UltPatternKey}' on '{sk.SkillId}'.");
                        }
                        else
                        {
                            Assert.GreaterOrEqual(sk.DamageFractionMaxHp, 0.25f, $"MiniBoss ult too low on '{sk.SkillId}'.");
                            Assert.LessOrEqual(sk.DamageFractionMaxHp, 0.50f, $"MiniBoss ult too high on '{sk.SkillId}'.");
                        }
                    }
                }
                Assert.AreEqual(1, ultCount, $"Expected exactly 1 ultimate on '{entry.Id}'.");
            }

            Assert.AreEqual(36, seenEntryIds.Count);
            Assert.AreEqual(168, seenSkillIds.Count);

            // Key SelvaVyr bosses & single-scaled HP check (ProgressionBalanceCurve.MonsterHpScaleMultiplier == 3.0f).
            Assert.AreEqual(3.0f, ProgressionBalanceCurve.MonsterHpScaleMultiplier, 1e-4);

            DriveBossFaltandoDef bf38 = DriveBossFaltandoCatalog.FindById("bf_38");
            Assert.IsNotNull(bf38);
            Assert.AreEqual(DriveBossPhaseId.SelvaVyr, bf38.Phase);
            Assert.AreEqual("NurseryCenter", bf38.HabitatAnchorHint);
            Assert.AreEqual(168000f, bf38.MaxHp, 0.5);
            Assert.AreEqual(22500f, bf38.MaxWard, 0.5);
            Assert.AreEqual(DriveBossFaltandoRigArchetype.InsectoidWingedQueen, bf38.RigArchetype);
            Assert.AreEqual(50, bf38.PlannedBones);

            DriveBossFaltandoDef bf27 = DriveBossFaltandoCatalog.FindById("bf_27");
            Assert.IsNotNull(bf27);
            Assert.IsTrue(bf27.IsPhaseFinalBoss, "bf_27 must be flagged IsPhaseFinalBoss == true.");
            Assert.AreEqual(DriveBossPhaseId.SelvaVyr, bf27.Phase);
            Assert.AreEqual("ArenaCenter", bf27.HabitatAnchorHint);
            Assert.AreEqual(165000f, bf27.MaxHp, 0.5);
            Assert.AreEqual(DriveBossFaltandoRigArchetype.BipedFourArm, bf27.RigArchetype);
            Assert.AreEqual(62, bf27.PlannedBones);

            DriveBossFaltandoDef bf39 = DriveBossFaltandoCatalog.FindById("bf_39");
            Assert.IsNotNull(bf39);
            Assert.AreEqual(252000f, bf39.MaxHp, 0.5);
            Assert.AreEqual(131, bf39.PlannedBones);
        }

        // ------------------------------------------------------------------
        // 4. DriveBossPackCatalog
        // ------------------------------------------------------------------

        [Test]
        public void DriveBossPackCatalog_Has12BossesBy6Skills_NoThumbnails_AndClampedSlot5Ult()
        {
            Assert.IsFalse(DriveBossPackCatalog.DriveBossSkillThumbnailsEnabled);
            Assert.AreEqual(19, DriveBossPackCatalog.BossCount);
            Assert.AreEqual(6, DriveBossPackCatalog.SkillsPerBoss);
            Assert.AreEqual(19, DriveBossPackCatalog.AllBosses.Count);
            Assert.AreEqual(114, DriveBossPackCatalog.AllSkills.Count);

            var seenBossIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < DriveBossPackCatalog.AllBosses.Count; i++)
            {
                DriveBossDef boss = DriveBossPackCatalog.AllBosses[i];
                Assert.IsNotNull(boss);
                Assert.IsTrue(seenBossIds.Add(boss.BossId), $"Duplicate DriveBoss ID '{boss.BossId}'.");
                Assert.AreEqual(6, boss.Skills.Count, $"Boss '{boss.BossId}' must have 6 skills.");

                int ultCount = 0;
                for (int s = 0; s < boss.Skills.Count; s++)
                {
                    DriveBossSkillDef sk = boss.Skills[s];
                    Assert.IsNotNull(sk);
                    Assert.IsTrue(seenSkillIds.Add(sk.SkillId), $"Duplicate skill ID '{sk.SkillId}'.");
                    Assert.AreEqual(s, sk.SlotIndex);
                    Assert.AreEqual(string.Empty, sk.IconResourcePath, $"IconResourcePath must remain empty on '{sk.SkillId}'.");

                    if (sk.IsUltimate)
                    {
                        ultCount++;
                        Assert.AreEqual(5, sk.SlotIndex, $"Boss '{boss.BossId}' ultimate must be in slot 5.");
                        Assert.GreaterOrEqual(sk.DamageFractionMaxHp, 0.75f, $"Boss ult below 0.75f on '{sk.SkillId}'.");
                        Assert.LessOrEqual(sk.DamageFractionMaxHp, 0.95f, $"Boss ult above 0.95f on '{sk.SkillId}'.");
                        Assert.IsTrue(IsCanonicalUltPatternKey(sk.UltPatternKey), $"Invalid UltPatternKey '{sk.UltPatternKey}' on '{sk.SkillId}'.");
                    }
                }
                Assert.AreEqual(1, ultCount, $"Boss '{boss.BossId}' must have exactly 1 ultimate.");
            }
        }

        // ------------------------------------------------------------------
        // 5. PlanetaryMonsterCatalog
        // ------------------------------------------------------------------

        [Test]
        public void PlanetaryMonsterCatalog_PromotesOnly9ApexTo6Skills_WithEmptyS4ToS6Icons()
        {
            Assert.AreEqual(60, PlanetaryMonsterCatalog.AllSpecies.Count);
            Assert.AreEqual(207, PlanetaryMonsterCatalog.AllSkills.Count, "Expected 51 * 3 + 9 * 6 = 207 planetary monster skills.");

            var expectedApexSet = new HashSet<string>(ExpectedApexSpeciesIds, StringComparer.OrdinalIgnoreCase);
            int normalOrEliteCount = 0;
            int apexCount = 0;

            for (int i = 0; i < PlanetaryMonsterCatalog.AllSpecies.Count; i++)
            {
                PlanetaryMonsterSpeciesDef sp = PlanetaryMonsterCatalog.AllSpecies[i];
                Assert.IsNotNull(sp);

                if (sp.ThreatTier == PlanetaryMonsterThreatTier.Apex)
                {
                    apexCount++;
                    Assert.IsTrue(expectedApexSet.Contains(sp.SpeciesId), $"Unexpected Apex species '{sp.SpeciesId}'.");
                    Assert.AreEqual(6, sp.Skills.Count, $"Apex '{sp.SpeciesId}' must have 6 skills.");

                    for (int s = 0; s < 3; s++)
                    {
                        Assert.IsFalse(string.IsNullOrEmpty(sp.Skills[s].IconResourcePath), $"Apex '{sp.SpeciesId}' slot {s} should retain its existing PNG icon path.");
                        Assert.IsFalse(sp.Skills[s].IsUltimate, $"Apex '{sp.SpeciesId}' slot {s} must not be marked ultimate.");
                    }

                    for (int s = 3; s < 6; s++)
                    {
                        Assert.AreEqual(string.Empty, sp.Skills[s].IconResourcePath, $"Apex '{sp.SpeciesId}' slot {s} (s{s + 1}) must have empty IconResourcePath.");
                        Assert.AreEqual(string.Empty, PlanetaryMonsterCatalog.GetSkillIconResourcePath(sp.SpeciesId, s));
                    }

                    Assert.IsFalse(sp.Skills[3].IsUltimate);
                    Assert.IsFalse(sp.Skills[4].IsUltimate);
                    Assert.IsTrue(sp.Skills[5].IsUltimate, $"Apex '{sp.SpeciesId}' slot 5 must be the positional ultimate.");
                }
                else
                {
                    normalOrEliteCount++;
                    Assert.AreEqual(3, sp.Skills.Count, $"Non-Apex '{sp.SpeciesId}' ({sp.ThreatTier}) must remain at 3 skills.");
                }
            }

            Assert.AreEqual(51, normalOrEliteCount, "Expected exactly 51 Normal/Elite planetary species.");
            Assert.AreEqual(9, apexCount, "Expected exactly 9 Apex planetary species.");
        }

        // ------------------------------------------------------------------
        // 6. SpaceMonsterCatalog strict unpromoted guard
        // ------------------------------------------------------------------

        [Test]
        public void SpaceMonsterCatalog_RemainsStrictlyUnpromoted_11SpeciesBy3Skills()
        {
            Assert.AreEqual(11, SpaceMonsterCatalog.AllSpecies.Count, "SpaceMonsterCatalog must keep 11 species.");
            Assert.AreEqual(33, SpaceMonsterCatalog.AllSkills.Count, "SpaceMonsterCatalog must remain strictly unpromoted at 33 skills (11 x 3).");

            for (int i = 0; i < SpaceMonsterCatalog.AllSpecies.Count; i++)
            {
                SpaceMonsterSpeciesDef sp = SpaceMonsterCatalog.AllSpecies[i];
                Assert.IsNotNull(sp);
                Assert.AreEqual(3, sp.Skills.Count, $"Space monster '{sp.SpeciesId}' must stay at 3 skills.");
                for (int s = 0; s < sp.Skills.Count; s++)
                {
                    Assert.Less(sp.Skills[s].SlotIndex, 3, $"Space monster '{sp.SpeciesId}' must not gain slot >= 3.");
                }
            }
        }

        // ------------------------------------------------------------------
        // 7. Disk guard: VFX_EnemyTelegraphSDF.shader
        // ------------------------------------------------------------------

        [Test]
        public void TelegraphSdfShader_ExposesMode4AndUniformsInUnityPerMaterial_UrpOnly()
        {
            string assetsRoot = FindGameAssetsRoot();
            string shaderPath = Path.Combine(assetsRoot, "Resources", "Shaders", "VFX", "VFX_EnemyTelegraphSDF.shader");
            Assert.IsTrue(File.Exists(shaderPath), $"Missing shader file: {shaderPath}");

            string src = File.ReadAllText(shaderPath);

            Assert.IsTrue(src.Contains("\"RenderPipeline\" = \"UniversalPipeline\""), "Shader must target UniversalPipeline.");
            Assert.IsTrue(src.Contains("Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"), "Shader must include URP Core.hlsl.");
            Assert.IsTrue(src.Contains("HLSLPROGRAM"), "Shader must use HLSLPROGRAM.");
            Assert.IsTrue(src.Contains("ENDHLSL"), "Shader must close ENDHLSL.");
            Assert.IsTrue(src.Contains("FallBack Off"), "Shader must specify FallBack Off.");
            Assert.IsTrue(src.Contains("ExpandingShockRing,4"), "Shader _PatternMode must expose ExpandingShockRing,4.");

            for (int i = 0; i < ForbiddenLegacyShaderTokens.Length; i++)
            {
                Assert.IsFalse(
                    src.Contains(ForbiddenLegacyShaderTokens[i]),
                    $"Forbidden Built-In shader token '{ForbiddenLegacyShaderTokens[i]}' found in VFX_EnemyTelegraphSDF.shader.");
            }

            Match cbufferMatch = Regex.Match(
                src,
                @"CBUFFER_START\s*\(\s*UnityPerMaterial\s*\)(.*?)CBUFFER_END",
                RegexOptions.Singleline);
            Assert.IsTrue(cbufferMatch.Success, "Shader must declare CBUFFER_START(UnityPerMaterial) ... CBUFFER_END.");
            string cbufferBody = cbufferMatch.Groups[1].Value;

            int propertiesEnd = src.IndexOf("SubShader", StringComparison.Ordinal);
            Assert.Greater(propertiesEnd, 0, "Shader must declare SubShader block.");
            string propertiesBlock = src.Substring(0, propertiesEnd);

            string[] requiredUniforms =
            {
                "_InnerRadius",
                "_RayCount",
                "_RayWidth",
                "_PhaseRad",
                "_SafeTint"
            };

            for (int i = 0; i < requiredUniforms.Length; i++)
            {
                string uniform = requiredUniforms[i];
                Assert.IsTrue(
                    Regex.IsMatch(propertiesBlock, @"\b" + Regex.Escape(uniform) + @"\b"),
                    $"Uniform '{uniform}' missing from Properties block.");
                Assert.IsTrue(
                    Regex.IsMatch(cbufferBody, @"\b" + Regex.Escape(uniform) + @"\b"),
                    $"Uniform '{uniform}' missing inside CBUFFER_START(UnityPerMaterial).");
            }
        }

        // ------------------------------------------------------------------
        // 8. PlanetaryMonsterAnimRules.ResolveClipAlias
        // ------------------------------------------------------------------

        [Test]
        public void PlanetaryMonsterAnimRules_ResolveClipAlias_MapsAnatomyAliasesAndGuardsInputs()
        {
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("wing_beat"));
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("wingbeat"));
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("flap"));
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("hover"));
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("slither"));
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("crawl"));

            Assert.AreEqual("Idle", PlanetaryMonsterAnimRules.ResolveClipAlias("fly_idle"));
            Assert.AreEqual("Idle", PlanetaryMonsterAnimRules.ResolveClipAlias("boss_idle_loop"));

            Assert.AreEqual("Attack", PlanetaryMonsterAnimRules.ResolveClipAlias("beak_lunge"));
            Assert.AreEqual("Attack", PlanetaryMonsterAnimRules.ResolveClipAlias("talon_dive"));
            Assert.AreEqual("Attack", PlanetaryMonsterAnimRules.ResolveClipAlias("tentacle_sweep"));
            Assert.AreEqual("Attack", PlanetaryMonsterAnimRules.ResolveClipAlias("tentacle_lash"));
            Assert.AreEqual("Attack", PlanetaryMonsterAnimRules.ResolveClipAlias("multi_arm_flurry"));

            Assert.AreEqual("Skill", PlanetaryMonsterAnimRules.ResolveClipAlias("breath_sweep"));
            Assert.AreEqual("Skill", PlanetaryMonsterAnimRules.ResolveClipAlias("roar"));

            Assert.AreEqual("Defend", PlanetaryMonsterAnimRules.ResolveClipAlias("burrow"));
            Assert.AreEqual("Defend", PlanetaryMonsterAnimRules.ResolveClipAlias("stagger"));
            Assert.AreEqual("Defend", PlanetaryMonsterAnimRules.ResolveClipAlias("vulnerable"));

            Assert.AreEqual("CastMagic", PlanetaryMonsterAnimRules.ResolveClipAlias("ultimate_cast"));
            Assert.AreEqual("CastMagic", PlanetaryMonsterAnimRules.ResolveClipAlias("cast_ult"));

            Assert.AreEqual("Spawn", PlanetaryMonsterAnimRules.ResolveClipAlias("emerge"));
            Assert.AreEqual("Spawn", PlanetaryMonsterAnimRules.ResolveClipAlias("rebirth"));
            Assert.AreEqual("Spawn", PlanetaryMonsterAnimRules.ResolveClipAlias("respawn"));

            Assert.AreEqual("Death", PlanetaryMonsterAnimRules.ResolveClipAlias("die"));
            Assert.AreEqual("Death", PlanetaryMonsterAnimRules.ResolveClipAlias("dead"));

            // Prefix/suffix normalization and invalid inputs
            Assert.AreEqual("Walk", PlanetaryMonsterAnimRules.ResolveClipAlias("Armature|wing_beat.001"));
            Assert.AreEqual("Attack", PlanetaryMonsterAnimRules.ResolveClipAlias("tentacle-sweep"));
            Assert.AreEqual(string.Empty, PlanetaryMonsterAnimRules.ResolveClipAlias("__preview__Take 001"));
            Assert.AreEqual(string.Empty, PlanetaryMonsterAnimRules.ResolveClipAlias(null));
            Assert.AreEqual(string.Empty, PlanetaryMonsterAnimRules.ResolveClipAlias("   "));
            Assert.AreEqual(string.Empty, PlanetaryMonsterAnimRules.ResolveClipAlias("not_a_real_clip_xyz"));

            // Looping and duration helpers
            Assert.IsTrue(PlanetaryMonsterAnimRules.ShouldLoopClip("wing_beat"));
            Assert.IsTrue(PlanetaryMonsterAnimRules.ShouldLoopClip("fly_idle"));
            Assert.IsFalse(PlanetaryMonsterAnimRules.ShouldLoopClip("beak_lunge"));
            Assert.IsFalse(PlanetaryMonsterAnimRules.ShouldLoopClip("rebirth"));
            Assert.IsFalse(PlanetaryMonsterAnimRules.ShouldLoopClip("dead"));

            Assert.AreEqual(3.50f, PlanetaryMonsterAnimRules.GetRecommendedAttackDurationSec("vulnerable"), 1e-4);
            Assert.Greater(PlanetaryMonsterAnimRules.GetRecommendedAttackDurationSec("tentacle_sweep"), 0f);
            Assert.Greater(PlanetaryMonsterAnimRules.GetRecommendedAttackDurationSec("multi_arm_flurry"), 0f);
        }
    }
}
