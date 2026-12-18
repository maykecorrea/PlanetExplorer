using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class SkillCastRulesTests
    {
        private static CombatUnitState MakeBaselineUnit(string id = "cast_unit")
        {
            return new CombatUnitState
            {
                UnitId = id,
                Name = "Test Caster",
                IsPlayerTeam = true,
                Level = 50,
                ActiveJob = JobType.Colonist,
                ArcanaClassId = "",
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseMaxMp = 200,
                CurrentMp = 200,
                Dexterity = CombatUnitState.BaseAttributeBaseline,
                SpeedStat = CombatUnitState.BaseAttributeBaseline
            };
        }

        [Test]
        public void ResolveSpec_CanonicalEightPhysicsDefyingSpells_HaveExactFrozenValuesAndCloneIsolation()
        {
            var expected = new[]
            {
                (id: "cro_gravity_inversion",    sec: 1.45f, mode: CastMovementMode.Rooted,           moveCancel: true,  school: "ChronoAstrolabe"),
                (id: "cav_singularity_fold",     sec: 1.85f, mode: CastMovementMode.SuperArmorRooted, moveCancel: true,  school: "PlasmaNova"),
                (id: "hol_prism_refraction",     sec: 1.30f, mode: CastMovementMode.SlowWalk35,       moveCancel: false, school: "PsionicDominion"),
                (id: "ora_chrono_rewind_strike", sec: 1.55f, mode: CastMovementMode.SlowWalk35,       moveCancel: false, school: "ChronoAstrolabe"),
                (id: "esp_wormhole_ambush",      sec: 1.10f, mode: CastMovementMode.SlowWalk35,       moveCancel: false, school: "NeonPhantomDance"),
                (id: "ati_orbital_rail_prism",   sec: 1.75f, mode: CastMovementMode.Rooted,           moveCancel: true,  school: "PhotonPrecision"),
                (id: "arc_antimatter_collapse",  sec: 2.00f, mode: CastMovementMode.Rooted,           moveCancel: true,  school: "PlasmaNova"),
                (id: "ter_zero_g_crystal_bloom", sec: 1.40f, mode: CastMovementMode.SlowWalk35,       moveCancel: false, school: "SolarSanctuary")
            };

            for (int i = 0; i < expected.Length; i++)
            {
                var e = expected[i];
                var spec = SkillCastRules.ResolveSpec(e.id, 70, 30, "AreaAtTarget");
                Assert.IsNotNull(spec, e.id);
                Assert.AreEqual(e.id, spec.SkillId);
                Assert.AreEqual(e.sec, spec.BaseCastSeconds, 0.0001f, e.id);
                Assert.AreEqual(e.mode, spec.MovementMode, e.id);
                Assert.AreEqual(e.moveCancel, spec.CancelOnMove, e.id);
                Assert.IsTrue(spec.InterruptibleByHardCc, e.id);
                Assert.AreEqual(0.15f, spec.PushbackPerHitSeconds, 0.0001f, e.id);
                Assert.AreEqual(2, spec.MaxPushbacks, e.id);
                Assert.AreEqual(e.school, spec.CastAnimationSchool, e.id);

                // Mutating returned spec must NEVER corrupt cached catalog spec
                spec.BaseCastSeconds = 99f;
                spec.MaxPushbacks = 99;
                var fresh = SkillCastRules.ResolveSpec(e.id, 70, 30, "AreaAtTarget");
                Assert.AreEqual(e.sec, fresh.BaseCastSeconds, 0.0001f, "Spec mutation leaked: " + e.id);
                Assert.AreEqual(2, fresh.MaxPushbacks);
            }
        }

        [Test]
        public void ResolveSpec_TieredFallbacks_AndExplicitSignatures_ScaleCleanly()
        {
            var basic = SkillCastRules.ResolveSpec("anu_corte_soberano", 1, 5, "Single");
            Assert.AreEqual(0f, basic.BaseCastSeconds, 0.0001f);
            Assert.AreEqual(CastMovementMode.Full, basic.MovementMode);

            var dash = SkillCastRules.ResolveSpec("custom_dash_skill", 25, 16, "Dash");
            Assert.AreEqual(0f, dash.BaseCastSeconds, 0.0001f);

            var mid = SkillCastRules.ResolveSpec("custom_mid_aoe", 22, 18, "AreaAtTarget");
            Assert.GreaterOrEqual(mid.BaseCastSeconds, 0.55f);
            Assert.LessOrEqual(mid.BaseCastSeconds, 0.95f);
            Assert.AreEqual(CastMovementMode.SlowWalk35, mid.MovementMode);

            var heavy = SkillCastRules.ResolveSpec("custom_heavy_spell", 55, 28, "AreaAtTarget");
            Assert.GreaterOrEqual(heavy.BaseCastSeconds, 1.10f);
            Assert.LessOrEqual(heavy.BaseCastSeconds, 1.65f);

            var ult = SkillCastRules.ResolveSpec("custom_ult_spell", 85, 42, "AreaAtTarget");
            Assert.GreaterOrEqual(ult.BaseCastSeconds, 1.75f);
            Assert.LessOrEqual(ult.BaseCastSeconds, 2.40f);
            Assert.IsTrue(ult.CancelOnMove);

            Assert.AreEqual(2.40f, SkillCastRules.ResolveSpec("eter_meteoro_dual", 60, 50, "Single").BaseCastSeconds, 0.0001f);
            Assert.AreEqual(1.50f, SkillCastRules.ResolveSpec("anu_espiral_borboleta", 35, 38, "AreaAroundSelf").BaseCastSeconds, 0.0001f);
            Assert.AreEqual(1.25f, SkillCastRules.ResolveSpec("anu_convergencia_prismatica", 55, 30, "LineBeam").BaseCastSeconds, 0.0001f);
            Assert.AreEqual(1.75f, SkillCastRules.ResolveSpec("anu_singularidade_soberana", 80, 44, "AreaAroundSelf").BaseCastSeconds, 0.0001f);
        }

        [Test]
        public void ComputeEffectiveCastSeconds_InvalidZeroAndBaseline_AreSafeAndAccurate()
        {
            var u = MakeBaselineUnit();
            Assert.AreEqual(0f, SkillCastRules.ComputeEffectiveCastSeconds(u, 0f), 0.0001f);
            Assert.AreEqual(0f, SkillCastRules.ComputeEffectiveCastSeconds(u, -1.5f), 0.0001f);
            Assert.AreEqual(0f, SkillCastRules.ComputeEffectiveCastSeconds(u, float.NaN), 0.0001f);
            Assert.AreEqual(0f, SkillCastRules.ComputeEffectiveCastSeconds(u, float.PositiveInfinity), 0.0001f);
            Assert.AreEqual(0f, SkillCastRules.ComputeEffectiveCastSeconds(u, float.NegativeInfinity), 0.0001f);

            Assert.AreEqual(1.50f, SkillCastRules.ComputeEffectiveCastSeconds(null, 1.50f), 0.0001f);
            Assert.AreEqual(1.50f, SkillCastRules.ComputeEffectiveCastSeconds(u, 1.50f), 0.0001f);
            Assert.AreEqual(0.20f, SkillCastRules.ComputeEffectiveCastSeconds(u, 0.08f), 0.0001f);
        }

        [Test]
        public void ComputeEffectiveCastSeconds_AllModifiersClampsAndFloor_MatchReconciledFormula()
        {
            const float baseCast = 2.00f;

            // DEX (+0.4%/pt above 10, cap 20%)
            var dexUnit = MakeBaselineUnit();
            dexUnit.Dexterity = 60; // delta = 50 -> +20%
            Assert.AreEqual(baseCast * 0.80f, SkillCastRules.ComputeEffectiveCastSeconds(dexUnit, baseCast), 0.001f);
            dexUnit.Dexterity = 250; // still capped at 20%
            Assert.AreEqual(baseCast * 0.80f, SkillCastRules.ComputeEffectiveCastSeconds(dexUnit, baseCast), 0.001f);

            // SpeedStat (+0.3%/pt above 10, cap 15%)
            var spdUnit = MakeBaselineUnit();
            spdUnit.SpeedStat = 60; // delta = 50 -> +15%
            Assert.AreEqual(baseCast * 0.85f, SkillCastRules.ComputeEffectiveCastSeconds(spdUnit, baseCast), 0.001f);
            spdUnit.SpeedStat = 250; // still capped at 15%
            Assert.AreEqual(baseCast * 0.85f, SkillCastRules.ComputeEffectiveCastSeconds(spdUnit, baseCast), 0.001f);

            // Haste (+25%)
            var hasteUnit = MakeBaselineUnit();
            hasteUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 15f });
            Assert.AreEqual(baseCast * 0.75f, SkillCastRules.ComputeEffectiveCastSeconds(hasteUnit, baseCast), 0.001f);

            // Slow (-35%)
            var slowUnit = MakeBaselineUnit();
            slowUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 15f });
            Assert.AreEqual(baseCast * 1.35f, SkillCastRules.ComputeEffectiveCastSeconds(slowUnit, baseCast), 0.001f);

            // Haste + Slow (+25% - 35% = -10% -> 1.10x)
            slowUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 15f });
            Assert.AreEqual(baseCast * 1.10f, SkillCastRules.ComputeEffectiveCastSeconds(slowUnit, baseCast), 0.001f);

            // Potion Haste (* 0.50)
            var potUnit = MakeBaselineUnit();
            potUnit.ActivePotionBuffs.Add(new ActivePotionBuff { PotionId = "pot_haste_t1", BonusHastePct = 0.20f, RemainingSeconds = 60f });
            Assert.AreEqual(baseCast * 0.90f, SkillCastRules.ComputeEffectiveCastSeconds(potUnit, baseCast), 0.001f);

            // Class Passive Fast Cast (Cronomante Estelar = +18% -> 0.82x)
            var croUnit = MakeBaselineUnit();
            croUnit.ArcanaClassId = "cronomante_estelar";
            Assert.AreEqual(baseCast * 0.82f, SkillCastRules.ComputeEffectiveCastSeconds(croUnit, baseCast), 0.001f);

            // Gear Fast Cast (e.g. eq_t6_md_borboleta grants +20% attack speed -> +10% fast cast)
            var gearUnit = MakeBaselineUnit();
            gearUnit.EquippedArmorId = "eq_t6_md_borboleta";
            float gearEff = SkillCastRules.ComputeEffectiveCastSeconds(gearUnit, baseCast);
            Assert.Less(gearEff, baseCast, "High-tier haste armor must speed up casting.");

            // Upper speedMod clamp (+70% -> 0.30x)
            var turbo = MakeBaselineUnit();
            turbo.ArcanaClassId = "cronomante_estelar";
            turbo.Dexterity = 120;
            turbo.SpeedStat = 120;
            turbo.EquippedArmorId = "eq_t6_md_borboleta";
            turbo.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 20f });
            turbo.ActivePotionBuffs.Add(new ActivePotionBuff { PotionId = "pot_haste_t1", BonusHastePct = 0.40f, RemainingSeconds = 60f });
            Assert.AreEqual(baseCast * 0.30f, SkillCastRules.ComputeEffectiveCastSeconds(turbo, baseCast, 0.50f), 0.001f);

            // Lower speedMod clamp (-40% -> 1.40x)
            var snail = MakeBaselineUnit();
            snail.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 20f });
            Assert.AreEqual(baseCast * 1.40f, SkillCastRules.ComputeEffectiveCastSeconds(snail, baseCast, -0.50f), 0.001f);

            // Strict 0.20s minimum floor even under max +70% speedup
            Assert.AreEqual(0.20f, SkillCastRules.ComputeEffectiveCastSeconds(turbo, 0.40f, 0.50f), 0.0001f);

            // Null statuses safety
            var nullStatusUnit = MakeBaselineUnit();
            nullStatusUnit.Statuses = null;
            Assert.AreEqual(baseCast, SkillCastRules.ComputeEffectiveCastSeconds(nullStatusUnit, baseCast), 0.0001f);
        }

        [Test]
        public void TryAdvanceCast_SmoothCompletion_AndReleasingPhase_ProgressProperly()
        {
            var caster = MakeBaselineUnit();
            var spec = SkillCastRules.ResolveSpec("cro_gravity_inversion", 70, 34, "AreaAtTarget");
            var state = SkillCastRules.BeginCast(spec, caster, 0f);

            Assert.AreEqual(CastStatePhase.Channeling, state.Phase);
            Assert.IsTrue(state.IsActive);
            Assert.IsFalse(state.ShouldDeductResources);
            Assert.AreEqual(1.45f, state.RemainingSeconds, 0.001f);

            Assert.IsTrue(SkillCastRules.TryAdvanceCast(state, 0.725f, false, false, false, out var p1));
            Assert.AreEqual(CastStatePhase.Channeling, p1);
            Assert.AreEqual(0.50f, state.Progress01, 0.01f);

            Assert.IsTrue(SkillCastRules.TryAdvanceCast(state, 0.80f, false, false, false, out var p2));
            Assert.AreEqual(CastStatePhase.Completed, p2);
            Assert.IsFalse(state.IsActive);
            Assert.IsTrue(state.ShouldDeductResources);
            Assert.AreEqual(1.0f, state.Progress01, 0.0001f);

            // With non-zero release phase
            var relState = SkillCastRules.BeginCast(spec, caster, 0.30f);
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(relState, 1.50f, false, false, false, out var r1));
            Assert.AreEqual(CastStatePhase.Releasing, r1);
            Assert.IsTrue(relState.IsActive);
            Assert.IsFalse(relState.ShouldDeductResources);
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(relState, 0.30f, false, false, false, out var r2));
            Assert.AreEqual(CastStatePhase.Completed, r2);
        }

        [Test]
        public void TryAdvanceCast_MoveCancelAndHardCcInterrupt_RespectSpecFlags()
        {
            var caster = MakeBaselineUnit();

            // Rooted spell cancels on movement
            var rootedSpec = SkillCastRules.ResolveSpec("cro_gravity_inversion", 70, 34, "AreaAtTarget");
            var s1 = SkillCastRules.BeginCast(rootedSpec, caster);
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(s1, 0.25f, moved: true, hardCc: false, tookHit: false, out var p1));
            Assert.AreEqual(CastStatePhase.Interrupted, p1);
            Assert.AreEqual("moved", s1.CancelReason);

            // SlowWalk35 spell does NOT cancel on movement
            var walkSpec = SkillCastRules.ResolveSpec("hol_prism_refraction", 70, 30, "LineBeam");
            var s2 = SkillCastRules.BeginCast(walkSpec, caster);
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(s2, 0.50f, moved: true, hardCc: false, tookHit: false, out var p2));
            Assert.AreEqual(CastStatePhase.Channeling, p2);
            Assert.AreEqual(0.50f, s2.ElapsedSeconds, 0.001f);

            // Hard-CC interrupts when InterruptibleByHardCc == true
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(s2, 0.20f, moved: false, hardCc: true, tookHit: false, out var p3));
            Assert.AreEqual(CastStatePhase.Interrupted, p3);
            Assert.AreEqual("hard_cc", s2.CancelReason);

            // Hard-CC ignored when InterruptibleByHardCc == false
            var immuneSpec = walkSpec.Clone();
            immuneSpec.InterruptibleByHardCc = false;
            var s3 = SkillCastRules.BeginCast(immuneSpec, caster);
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(s3, 0.50f, moved: false, hardCc: true, tookHit: false, out var p4));
            Assert.AreEqual(CastStatePhase.Channeling, p4);

            // Verify exact Hard-CC status set and null safety
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Stun));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Stop));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Sleep));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Petrify));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Silence));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Disable));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Confuse));
            Assert.IsTrue(SkillCastRules.IsHardCcStatus(StatusEffectType.Charm));
            Assert.IsFalse(SkillCastRules.IsHardCcStatus(StatusEffectType.Slow));
            Assert.IsFalse(SkillCastRules.IsHardCcStatus(StatusEffectType.Immobilize));
            Assert.IsFalse(SkillCastRules.IsHardCcStatus(StatusEffectType.Haste));

            Assert.IsFalse(SkillCastRules.HasHardCcInterruptingCast(null));
            caster.Statuses = null;
            Assert.IsFalse(SkillCastRules.HasHardCcInterruptingCast(caster));
            caster.Statuses = new List<ActiveStatusEffect> { new ActiveStatusEffect { Type = StatusEffectType.Stun, RemainingSeconds = 2f } };
            Assert.IsTrue(SkillCastRules.HasHardCcInterruptingCast(caster));
        }

        [Test]
        public void TryAdvanceCast_Pushback_CapsStrictlyAtTwoHits_BothAtStartAndMidCast()
        {
            var caster = MakeBaselineUnit();
            var spec = SkillCastRules.ResolveSpec("arc_antimatter_collapse", 78, 44, "AreaAtTarget"); // 2.00s

            // Case A: 4 hits arrive right at t = 0s -> hybrid pushback guarantees exact 2 * 0.15 = 0.30s delay!
            var atStart = SkillCastRules.BeginCast(spec, caster);
            for (int hit = 0; hit < 4; hit++)
            {
                SkillCastRules.TryAdvanceCast(atStart, 0f, false, false, tookHit: true, out _);
            }
            Assert.AreEqual(2, atStart.PushbacksApplied);
            Assert.AreEqual(0.30f, atStart.TotalPushbackAppliedSeconds, 0.0001f);
            Assert.GreaterOrEqual(atStart.ElapsedSeconds, 0f);
            Assert.AreEqual(2.30f, atStart.RemainingSeconds, 0.001f);
            SkillCastRules.TryAdvanceCast(atStart, 2.25f, false, false, false, out var stillChan);
            Assert.AreEqual(CastStatePhase.Channeling, stillChan);
            SkillCastRules.TryAdvanceCast(atStart, 0.06f, false, false, false, out var doneStart);
            Assert.AreEqual(CastStatePhase.Completed, doneStart);

            // Case B: 10 hits arrive mid-cast at t = 0.60s -> visibly pushes elapsed back by exact 0.30s and caps at 2!
            var midCast = SkillCastRules.BeginCast(spec, caster);
            SkillCastRules.TryAdvanceCast(midCast, 0.60f, false, false, false, out _);
            Assert.AreEqual(0.60f, midCast.ElapsedSeconds, 0.001f);
            for (int hit = 0; hit < 10; hit++)
            {
                SkillCastRules.TryAdvanceCast(midCast, 0f, false, false, tookHit: true, out _);
            }
            Assert.AreEqual(2, midCast.PushbacksApplied);
            Assert.AreEqual(0.30f, midCast.TotalPushbackAppliedSeconds, 0.0001f);
            Assert.AreEqual(0.30f, midCast.ElapsedSeconds, 0.001f);
            Assert.AreEqual(1.70f, midCast.RemainingSeconds, 0.001f);
        }

        [Test]
        public void TryAdvanceCast_TerminalStatesAreImmutable_AndInvalidInputsNeverProduceNaN()
        {
            Assert.IsFalse(SkillCastRules.TryAdvanceCast(null, 0.5f, false, false, false, out var nullPhase));
            Assert.AreEqual(CastStatePhase.Idle, nullPhase);

            var idle = new ActiveCastState();
            Assert.IsFalse(SkillCastRules.TryAdvanceCast(idle, 0.5f, false, false, false, out var idlePhase));
            Assert.AreEqual(CastStatePhase.Idle, idlePhase);

            var caster = MakeBaselineUnit();
            var spec = SkillCastRules.ResolveSpec("esp_wormhole_ambush", 70, 28, "BlinkStrike");
            var state = SkillCastRules.BeginCast(spec, caster);

            // NaN / Inf / negative deltaTime
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(state, float.NaN, false, false, false, out _));
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(state, float.PositiveInfinity, false, false, false, out _));
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(state, float.NegativeInfinity, false, false, false, out _));
            Assert.IsTrue(SkillCastRules.TryAdvanceCast(state, -3.5f, false, false, false, out _));
            Assert.IsFalse(float.IsNaN(state.ElapsedSeconds));
            Assert.IsFalse(float.IsNaN(state.Progress01));
            Assert.AreEqual(0f, state.ElapsedSeconds, 0.0001f);

            // Complete then ensure terminal state never mutates
            SkillCastRules.TryAdvanceCast(state, 2.0f, false, false, false, out var done);
            Assert.AreEqual(CastStatePhase.Completed, done);
            Assert.IsFalse(SkillCastRules.TryAdvanceCast(state, 1.0f, moved: true, hardCc: true, tookHit: true, out var stillDone));
            Assert.AreEqual(CastStatePhase.Completed, stillDone);
            Assert.IsFalse(SkillCastRules.TryCancelCast(state, "dodge", out var cancelAfterDone));
            Assert.AreEqual(CastStatePhase.Completed, cancelAfterDone);
        }

        [Test]
        public void ResourceDeduction_OccursStrictlyOnCompleted_ZeroMpOrCooldownLostOnCancelOrInterrupt()
        {
            var caster = MakeBaselineUnit();
            caster.CurrentMp = 120;
            var spec = SkillCastRules.ResolveSpec("cro_gravity_inversion", 70, 34, "AreaAtTarget");

            // 1. Channeling -> must NOT deduct
            var s1 = SkillCastRules.BeginCast(spec, caster);
            Assert.IsFalse(SkillCastRules.TryCommitCastCompletionResources(caster, s1, 34, 48f));
            Assert.AreEqual(120, caster.CurrentMp);
            Assert.AreEqual(0f, caster.GetSkillCooldown(spec.SkillId), 0.0001f);
            Assert.IsFalse(caster.IsOnGlobalCooldown);

            // 2. Cancelled via Dodge -> must NOT deduct
            Assert.IsTrue(SkillCastRules.TryCancelCast(s1, "dodge", out var dodgePhase));
            Assert.AreEqual(CastStatePhase.Interrupted, dodgePhase);
            Assert.IsFalse(SkillCastRules.TryCommitCastCompletionResources(caster, s1, 34, 48f));
            Assert.AreEqual(120, caster.CurrentMp);
            Assert.AreEqual(0f, caster.GetSkillCooldown(spec.SkillId), 0.0001f);

            // 3. Interrupted via Hard-CC -> must NOT deduct
            var s2 = SkillCastRules.BeginCast(spec, caster);
            SkillCastRules.TryAdvanceCast(s2, 0.30f, false, hardCc: true, false, out var ccPhase);
            Assert.AreEqual(CastStatePhase.Interrupted, ccPhase);
            Assert.IsFalse(SkillCastRules.TryCommitCastCompletionResources(caster, s2, 34, 48f));
            Assert.AreEqual(120, caster.CurrentMp);
            Assert.AreEqual(0f, caster.GetSkillCooldown(spec.SkillId), 0.0001f);

            // 4. Completed -> deducts exact MP, sets CD & GCD once (no double-charge!)
            var s3 = SkillCastRules.BeginCast(spec, caster);
            SkillCastRules.TryAdvanceCast(s3, 2.0f, false, false, false, out var donePhase);
            Assert.AreEqual(CastStatePhase.Completed, donePhase);
            Assert.IsTrue(SkillCastRules.TryCommitCastCompletionResources(caster, s3, 34, 48f));
            Assert.AreEqual(86, caster.CurrentMp);
            Assert.AreEqual(48f, caster.GetSkillCooldown(spec.SkillId), 0.001f);
            Assert.IsTrue(caster.IsOnGlobalCooldown);

            // Second call on same completed state must be ignored (anti-double-charge)
            Assert.IsFalse(SkillCastRules.TryCommitCastCompletionResources(caster, s3, 34, 48f));
            Assert.AreEqual(86, caster.CurrentMp);
        }

        [Test]
        public void ClassSkillBar_PopulatesCastFields_ZeroTpCost_SyncedPowerMultiplier_AndProtagonist10Skills()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            // 1. Protagonist slots 0..7 untouched + indices 8 & 9 appended with strictly ascending Level & CD
            var prot = AetherChroniclesCatalog.ProtagonistClass;
            Assert.IsNotNull(prot);
            Assert.AreEqual(10, prot.ActiveSkills.Count);
            Assert.AreEqual("anu_corte_soberano", prot.ActiveSkills[0].Id);
            Assert.AreEqual("anu_espiral_borboleta", prot.ActiveSkills[7].Id);
            Assert.AreEqual("anu_convergencia_prismatica", prot.ActiveSkills[8].Id);
            Assert.AreEqual("anu_singularidade_soberana", prot.ActiveSkills[9].Id);
            Assert.AreEqual(55, prot.ActiveSkills[8].RequiredLevel);
            Assert.AreEqual(80, prot.ActiveSkills[9].RequiredLevel);
            for (int i = 1; i < prot.ActiveSkills.Count; i++)
            {
                Assert.Greater(prot.ActiveSkills[i].CooldownSeconds, prot.ActiveSkills[i - 1].CooldownSeconds,
                    "Protagonist CDs must be strictly monotonic across all 10 skills.");
                Assert.GreaterOrEqual(prot.ActiveSkills[i].RequiredLevel, prot.ActiveSkills[i - 1].RequiredLevel);
            }

            // 2. Across ALL 22 Arcana Classes, Protagonist, Special Mage, and 9 Legendaries:
            //    TpCost == 0, Cast fields valid, and ResolveCombatPowerMultiplier == slot.PowerMultiplier!
            var owners = new List<string> { ClassSkillBarAndCooldownSystem.ProtagonistClassId, SpecialCosmicMageClassSystem.ClassId };
            foreach (var cls in AetherChroniclesCatalog.AllClasses) owners.Add(cls.Id);
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries) owners.Add(leg.Id);

            foreach (var ownerId in owners)
            {
                var unit = MakeBaselineUnit("u_" + ownerId);
                unit.Level = 95;
                unit.ArcanaClassId = ownerId;
                var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(null, ownerId, null, 95);
                Assert.AreEqual(ClassSkillBarAndCooldownSystem.MaxBarSlots, slots.Count, ownerId);
                foreach (var s in slots)
                {
                    if (!s.HasSkill) continue;
                    Assert.AreEqual(0, s.TpCost, "Dead TpCost must be 0 on " + s.SkillId);
                    Assert.GreaterOrEqual(s.BaseCastSeconds, 0f, s.SkillId);
                    Assert.GreaterOrEqual(s.CastTimeSeconds, 0f, s.SkillId);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(s.CastAnimationSchool), s.SkillId);
                    float resolvedPower = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(s.SkillId);
                    Assert.AreEqual(resolvedPower, s.PowerMultiplier, 0.001f,
                        "ResolveCombatPowerMultiplier drifted from slot.PowerMultiplier for " + s.SkillId);
                }
            }

            // 3. Role & Cast-Time differentiation check: heavy Cast-Time spell > instant skill
            float antimatterPow = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier("arc_antimatter_collapse");
            float instantDashPow = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier("saq_mirage_feint");
            Assert.Greater(antimatterPow, instantDashPow, "2.00s Cast-Time antimatter spell must hit significantly harder than instant dash.");

            // 4. Unified deliveryKind parity between SkillBar and SkillTreeTooltip (e.g., cibermonge/mon_doom at index 7)
            var monkUnit = MakeBaselineUnit("monk_parity");
            monkUnit.Level = 95;
            monkUnit.ArcanaClassId = "cibermonge";
            monkUnit.SetSkillRank("mon_doom", 1);
            var monkUnlocked = ClassSkillBarAndCooldownSystem.ResolveUnlockedSkills(monkUnit, null, 95);
            var doomSlot = monkUnlocked.Find(s => s.HasSkill && s.SkillId == "mon_doom");
            Assert.IsNotNull(doomSlot, "mon_doom must appear in cibermonge unlocked skills.");
            var doomTooltip = SkillTreeSystem.GetTooltipData(monkUnit, "mon_doom", GameLanguage.BR);
            Assert.IsNotNull(doomTooltip);
            Assert.AreEqual(doomTooltip.CastTimeSeconds, doomSlot.CastTimeSeconds, 0.001f);
            Assert.AreEqual(doomTooltip.CastMovementMode, doomSlot.CastMovementMode);
            Assert.AreEqual(CastMovementMode.Rooted, doomSlot.CastMovementMode);
        }

        [Test]
        public void TryAdvanceCast_SuperArmorRooted_GrantsHitPushbackImmunity_WhileRootedCapsAtTwoHits()
        {
            var caster = MakeBaselineUnit();
            string[] superArmorIds =
            {
                "cav_singularity_fold",
                "anu_singularidade_soberana",
                "eter_meteoro_dual",
                "van_aegis_fortress",
                "van_seismic_cataclysm"
            };

            for (int i = 0; i < superArmorIds.Length; i++)
            {
                var saSpec = SkillCastRules.ResolveSpec(superArmorIds[i], 80, 35, "AreaAroundSelf");
                Assert.AreEqual(CastMovementMode.SuperArmorRooted, saSpec.MovementMode, superArmorIds[i]);
                Assert.AreEqual(0.15f, saSpec.PushbackPerHitSeconds, 0.0001f, superArmorIds[i]);
                Assert.AreEqual(2, saSpec.MaxPushbacks, superArmorIds[i]);

                // Hits at t = 0s produce 0f pushback and 0 PushbacksApplied
                var atZero = SkillCastRules.BeginCast(saSpec, caster);
                for (int h = 0; h < 4; h++)
                {
                    SkillCastRules.TryAdvanceCast(atZero, 0f, moved: false, hardCc: false, tookHit: true, out var ph);
                    Assert.AreEqual(CastStatePhase.Channeling, ph, superArmorIds[i]);
                }
                Assert.AreEqual(0, atZero.PushbacksApplied, superArmorIds[i]);
                Assert.AreEqual(0f, atZero.TotalPushbackAppliedSeconds, 0.0001f, superArmorIds[i]);
                Assert.AreEqual(saSpec.BaseCastSeconds, atZero.TotalCastSeconds, 0.0001f, superArmorIds[i]);
                Assert.AreEqual(saSpec.BaseCastSeconds, atZero.RemainingSeconds, 0.0001f, superArmorIds[i]);

                // Hits mid-cast produce 0f pushback and 0 PushbacksApplied
                var mid = SkillCastRules.BeginCast(saSpec, caster);
                SkillCastRules.TryAdvanceCast(mid, 0.40f, moved: false, hardCc: false, tookHit: false, out _);
                for (int h = 0; h < 6; h++)
                {
                    SkillCastRules.TryAdvanceCast(mid, 0f, moved: false, hardCc: false, tookHit: true, out _);
                }
                Assert.AreEqual(0, mid.PushbacksApplied, superArmorIds[i]);
                Assert.AreEqual(0f, mid.TotalPushbackAppliedSeconds, 0.0001f, superArmorIds[i]);
                Assert.AreEqual(0.40f, mid.ElapsedSeconds, 0.001f, superArmorIds[i]);
                Assert.AreEqual(saSpec.BaseCastSeconds - 0.40f, mid.RemainingSeconds, 0.001f, superArmorIds[i]);
            }

            // Rooted spell (arc_antimatter_collapse) stays Rooted and caps 4 hits strictly at 2 * 0.15 = 0.30s
            var rootedSpec = SkillCastRules.ResolveSpec("arc_antimatter_collapse", 78, 44, "AreaAtTarget");
            Assert.AreEqual(CastMovementMode.Rooted, rootedSpec.MovementMode);
            var rootedState = SkillCastRules.BeginCast(rootedSpec, caster);
            for (int h = 0; h < 4; h++)
            {
                SkillCastRules.TryAdvanceCast(rootedState, 0f, moved: false, hardCc: false, tookHit: true, out _);
            }
            Assert.AreEqual(2, rootedState.PushbacksApplied);
            Assert.AreEqual(0.30f, rootedState.TotalPushbackAppliedSeconds, 0.0001f);
            Assert.AreEqual(2.30f, rootedState.RemainingSeconds, 0.001f);
        }

        [Test]
        public void ResolveSpec_AndSkillTreeTooltip_PassiveSkillsAlwaysResolveZeroCastAndFullMovement()
        {
            SkillTreeSystem.EnsureInitialized();
            int passiveCount = 0;

            foreach (var node in SkillTreeSystem.AllNodes)
            {
                if (node.Kind != SkillKind.Passive) continue;
                passiveCount++;

                var tip = SkillTreeSystem.GetTooltipData(null, node.SkillId, GameLanguage.BR);
                Assert.IsNotNull(tip, node.SkillId);
                Assert.AreEqual(0f, tip.CastTimeSeconds, 0.0001f, "Passive tooltip must have 0s cast: " + node.SkillId);
                Assert.AreEqual(CastMovementMode.Full, tip.CastMovementMode, "Passive tooltip must be Full movement: " + node.SkillId);

                var spec = SkillCastRules.ResolveSpec(node.SkillId, node.RequiredLevel, node.MpCost, "AreaAtTarget");
                Assert.AreEqual(0f, spec.BaseCastSeconds, 0.0001f, "ResolveSpec must return 0s for passive: " + node.SkillId);
                Assert.AreEqual(CastMovementMode.Full, spec.MovementMode, node.SkillId);
                Assert.IsFalse(spec.CancelOnMove, node.SkillId);
                Assert.IsFalse(spec.InterruptibleByHardCc, node.SkillId);
            }

            Assert.GreaterOrEqual(passiveCount, 6, "Expected Core passive skill nodes to be checked.");

            // DeliveryKind == "Passive" guard even without passive_ prefix
            var byDelivery = SkillCastRules.ResolveSpec("custom_trait_node", 85, 40, "Passive");
            Assert.AreEqual(0f, byDelivery.BaseCastSeconds, 0.0001f);
            Assert.AreEqual(CastMovementMode.Full, byDelivery.MovementMode);
            Assert.IsFalse(byDelivery.CancelOnMove);
            Assert.IsFalse(byDelivery.InterruptibleByHardCc);
        }

        [Test]
        public void ResourceDeduction_DeniesInsufficientMpWithZeroMutations()
        {
            var spec = SkillCastRules.ResolveSpec("arc_antimatter_collapse", 78, 44, "AreaAtTarget");

            // Case 1: CurrentMp = 5 < 44
            var lowMpCaster = MakeBaselineUnit("low_mp");
            lowMpCaster.CurrentMp = 5;
            var s1 = SkillCastRules.BeginCast(spec, lowMpCaster);
            SkillCastRules.TryAdvanceCast(s1, 3.0f, false, false, false, out var p1);
            Assert.AreEqual(CastStatePhase.Completed, p1);
            Assert.IsFalse(SkillCastRules.TryCommitCastCompletionResources(lowMpCaster, s1, 44, 58f));
            Assert.AreEqual(5, lowMpCaster.CurrentMp);
            Assert.AreEqual(0f, lowMpCaster.GetSkillCooldown(spec.SkillId), 0.0001f);
            Assert.IsFalse(lowMpCaster.IsOnGlobalCooldown);
            Assert.IsFalse(s1.ResourcesCommitted);

            // Case 2: CurrentMp = 0 < 44
            var zeroMpCaster = MakeBaselineUnit("zero_mp");
            zeroMpCaster.CurrentMp = 0;
            var s2 = SkillCastRules.BeginCast(spec, zeroMpCaster);
            SkillCastRules.TryAdvanceCast(s2, 3.0f, false, false, false, out _);
            Assert.IsFalse(SkillCastRules.TryCommitCastCompletionResources(zeroMpCaster, s2, 44, 58f));
            Assert.AreEqual(0, zeroMpCaster.CurrentMp);
            Assert.AreEqual(0f, zeroMpCaster.GetSkillCooldown(spec.SkillId), 0.0001f);
            Assert.IsFalse(zeroMpCaster.IsOnGlobalCooldown);
            Assert.IsFalse(s2.ResourcesCommitted);

            // Exact boundary CurrentMp == 44 succeeds cleanly
            zeroMpCaster.CurrentMp = 44;
            Assert.IsTrue(SkillCastRules.TryCommitCastCompletionResources(zeroMpCaster, s2, 44, 58f));
            Assert.AreEqual(0, zeroMpCaster.CurrentMp);
            Assert.AreEqual(58f, zeroMpCaster.GetSkillCooldown(spec.SkillId), 0.001f);
            Assert.IsTrue(zeroMpCaster.IsOnGlobalCooldown);
            Assert.IsTrue(s2.ResourcesCommitted);
        }

        [Test]
        public void ComputeEffectiveCastSeconds_HardenedAgainstIntMinValueNullStatusFloatMaxAndLedgerFastCast()
        {
            // 1. 64-bit safe DEX & SpeedStat deltas (no int.MinValue wraparound exploit)
            var underflowUnit = MakeBaselineUnit("underflow");
            int[] minValues = { int.MinValue, int.MinValue + 1, int.MinValue + 9 };
            for (int i = 0; i < minValues.Length; i++)
            {
                underflowUnit.Dexterity = minValues[i];
                underflowUnit.SpeedStat = CombatUnitState.BaseAttributeBaseline;
                Assert.AreEqual(2.00f, SkillCastRules.ComputeEffectiveCastSeconds(underflowUnit, 2.00f), 0.0001f);

                underflowUnit.Dexterity = CombatUnitState.BaseAttributeBaseline;
                underflowUnit.SpeedStat = minValues[i];
                Assert.AreEqual(2.00f, SkillCastRules.ComputeEffectiveCastSeconds(underflowUnit, 2.00f), 0.0001f);
            }

            // 2. Null entries inside caster.Statuses never throw NullReferenceException
            var nullEntryUnit = MakeBaselineUnit("null_status_elem");
            nullEntryUnit.Statuses = new List<ActiveStatusEffect>
            {
                null,
                new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 12f },
                null
            };
            Assert.AreEqual(1.50f, SkillCastRules.ComputeEffectiveCastSeconds(nullEntryUnit, 2.00f), 0.001f);

            // 3. float.MaxValue / 3e38f under Slow or negative external fast cast stays finite (never +Infinity)
            var slowUnit = MakeBaselineUnit("slow_huge");
            slowUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 10f });
            float huge1 = SkillCastRules.ComputeEffectiveCastSeconds(slowUnit, float.MaxValue);
            float huge2 = SkillCastRules.ComputeEffectiveCastSeconds(slowUnit, 3e38f, -0.50f);
            float hugeNull = SkillCastRules.ComputeEffectiveCastSeconds(null, float.MaxValue, -0.50f);
            Assert.IsFalse(float.IsNaN(huge1) || float.IsInfinity(huge1));
            Assert.IsFalse(float.IsNaN(huge2) || float.IsInfinity(huge2));
            Assert.IsFalse(float.IsNaN(hugeNull) || float.IsInfinity(hugeNull));
            Assert.AreEqual(float.MaxValue, huge1);
            Assert.AreEqual(float.MaxValue, huge2);
            Assert.AreEqual(float.MaxValue, hugeNull);

            // 4. Ledger-only ApplyArcanaClassPassives accelerates casting even when ArcanaClassId is empty
            var ledgerUnit = MakeBaselineUnit("ledger_fast_cast");
            ledgerUnit.ArcanaClassId = "";
            AetherChroniclesCatalog.ApplyArcanaClassPassives(ledgerUnit, "cronomante_estelar", 50);
            Assert.AreEqual(2.00f * 0.82f, SkillCastRules.ComputeEffectiveCastSeconds(ledgerUnit, 2.00f), 0.001f);
            AetherChroniclesCatalog.RemoveArcanaClassPassives(ledgerUnit);
            Assert.AreEqual(2.00f, SkillCastRules.ComputeEffectiveCastSeconds(ledgerUnit, 2.00f), 0.001f);
        }

        [Test]
        public void TryAdvanceCast_SanitizesCorruptedPushbackCountersAndPreventsFloatMaxOverflow()
        {
            var caster = MakeBaselineUnit();
            var spec = SkillCastRules.ResolveSpec("arc_antimatter_collapse", 78, 44, "AreaAtTarget");

            // Case 1: Corrupted negative PushbacksApplied and NaN TotalPushbackAppliedSeconds
            var corrupted = SkillCastRules.BeginCast(spec, caster);
            corrupted.PushbacksApplied = -5;
            corrupted.TotalPushbackAppliedSeconds = float.NaN;
            for (int h = 0; h < 10; h++)
            {
                SkillCastRules.TryAdvanceCast(corrupted, 0f, false, false, tookHit: true, out _);
            }
            Assert.AreEqual(2, corrupted.PushbacksApplied);
            Assert.IsFalse(float.IsNaN(corrupted.TotalPushbackAppliedSeconds));
            Assert.AreEqual(0.30f, corrupted.TotalPushbackAppliedSeconds, 0.0001f);
            Assert.AreEqual(2.30f, corrupted.RemainingSeconds, 0.001f);

            // Case 2: float.MaxValue PushbackPerHitSeconds never overflows to +Infinity or completes instantly
            var hugePushSpec = spec.Clone();
            hugePushSpec.PushbackPerHitSeconds = float.MaxValue;
            var hugeState = SkillCastRules.BeginCast(hugePushSpec, caster);
            SkillCastRules.TryAdvanceCast(hugeState, 0f, false, false, tookHit: true, out _);
            SkillCastRules.TryAdvanceCast(hugeState, 0f, false, false, tookHit: true, out _);
            Assert.IsFalse(float.IsInfinity(hugeState.TotalCastSeconds) || float.IsNaN(hugeState.TotalCastSeconds));
            Assert.IsFalse(float.IsInfinity(hugeState.TotalPushbackAppliedSeconds) || float.IsNaN(hugeState.TotalPushbackAppliedSeconds));
            Assert.AreEqual(float.MaxValue, hugeState.TotalCastSeconds);

            SkillCastRules.TryAdvanceCast(hugeState, 0.01f, false, false, tookHit: false, out var nextPhase);
            Assert.AreEqual(CastStatePhase.Channeling, nextPhase, "Huge pushback must NOT overflow into instant cast completion.");
            Assert.IsFalse(float.IsNaN(hugeState.RemainingSeconds) || float.IsInfinity(hugeState.RemainingSeconds));
            Assert.Greater(hugeState.RemainingSeconds, 0f);
            Assert.IsFalse(float.IsNaN(hugeState.Progress01) || float.IsInfinity(hugeState.Progress01));
            Assert.GreaterOrEqual(hugeState.Progress01, 0f);
            Assert.LessOrEqual(hugeState.Progress01, 1f);
        }
    }
}
