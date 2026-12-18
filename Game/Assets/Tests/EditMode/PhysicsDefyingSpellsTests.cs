using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class PhysicsDefyingSpellsTests
    {
        private static readonly Regex EnglishUiWords = new Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        private static readonly string[] All56NewSkillIds =
        {
            "cro_gravity_inversion", "cav_singularity_fold", "hol_prism_refraction", "ora_chrono_rewind_strike",
            "esp_wormhole_ambush", "ati_orbital_rail_prism", "arc_antimatter_collapse", "ter_zero_g_crystal_bloom",
            "anu_convergencia_prismatica", "anu_singularidade_soberana",
            "suc_magnet_barricade", "suc_scrap_nova_burst", "alq_cryo_catalyst", "alq_mutagen_geyser",
            "van_aegis_fortress", "van_seismic_cataclysm", "ati_ricochet_salvo", "saq_mirage_feint",
            "saq_vault_breaker", "psi_resonance_shatter", "psi_astral_singularity", "cro_time_barrier",
            "ter_magma_vent", "lan_sonic_dive", "lan_hypervelocity_lance", "emi_harmonic_decree",
            "emi_sovereign_aegis", "ron_cryo_iaido", "ron_phantom_zanshin", "esp_phase_decoy_slash",
            "sin_sonic_crescendo", "sin_celestial_choir", "tec_prism_pirouette", "tec_tidal_veil",
            "hol_hardlight_bulwark", "cav_abyssal_crescent", "nuc_celestial_ascension", "nuc_antimatter_orbit",
            "leg_pal_solar_bastion", "leg_pal_seraph_ascension", "leg_orl_phantom_iaido", "leg_orl_rift_dominion",
            "leg_mus_sonic_snare", "leg_mus_rail_prism", "leg_beo_hex_nullifier", "leg_beo_void_verdict",
            "leg_rei_tidal_surge", "leg_rei_magma_ascent", "leg_mel_cryo_fracture", "leg_mel_gravity_crush",
            "leg_cld_sonic_climhazzard", "leg_cld_portal_finisher", "leg_gem_prism_harmony", "leg_gem_antimatter_twin",
            "leg_bal_tidal_grapeshot", "leg_bal_sky_broadside"
        };

        [Test]
        public void CanonicalEightPhysicsDefyingSpells_RegisteredInCatalogSkillTreeCastRulesAndPhysicsSpecs()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            var allSpecs = PhysicsDefyingSpellRules.AllSpecs;
            Assert.AreEqual(8, allSpecs.Count);
            Assert.IsFalse(allSpecs is List<PhysicsDefyingSpellSpec>, "AllSpecs must be read-only, not a mutable List.");

            for (int i = 0; i < allSpecs.Count; i++)
            {
                var p = allSpecs[i];
                Assert.IsTrue(PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(p.SkillId));
                Assert.IsTrue(PhysicsDefyingSpellRules.TryGetSpec(p.SkillId, out var fetched));
                Assert.AreNotSame(p, fetched, "TryGetSpec must return a defensive clone.");
                Assert.AreEqual(p.SkillId, fetched.SkillId);
                Assert.AreEqual(p.BaseCastSeconds, fetched.BaseCastSeconds, 0.0001f);
                Assert.AreEqual(p.LiftHeightMeters, fetched.LiftHeightMeters, 0.0001f);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.PhysicsPrinciplePt));

                // Mutating clones from TryGetSpec or AllSpecs must NEVER corrupt global catalog
                float originalCast = p.BaseCastSeconds;
                float originalLift = p.LiftHeightMeters;
                fetched.BaseCastSeconds = -999f;
                fetched.LiftHeightMeters = float.NaN;
                p.BaseCastSeconds = -123f;
                Assert.IsTrue(PhysicsDefyingSpellRules.TryGetSpec(p.SkillId, out var fresh));
                Assert.AreEqual(originalCast, fresh.BaseCastSeconds, 0.0001f, "TryGetSpec mutation leaked: " + p.SkillId);
                Assert.AreEqual(originalLift, fresh.LiftHeightMeters, 0.0001f, "AllSpecs mutation leaked: " + p.SkillId);

                Assert.IsTrue(AetherChroniclesCatalog.TryFindSkillEntry(p.SkillId, out var entry),
                    "Missing from AetherChroniclesCatalog: " + p.SkillId);
                Assert.IsNotNull(entry);
                Assert.GreaterOrEqual(entry.MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost);
                Assert.GreaterOrEqual(entry.CooldownSeconds, 5f);

                var node = SkillTreeSystem.GetNode(p.SkillId);
                Assert.IsNotNull(node, "Missing from SkillTreeSystem: " + p.SkillId);
                Assert.AreEqual(p.OwnerClassId, node.ArcanaClassId, p.SkillId);

                var castSpec = SkillCastRules.ResolveSpec(p.SkillId, entry.RequiredLevel, entry.MpCost, "AreaAtTarget");
                Assert.AreEqual(fresh.BaseCastSeconds, castSpec.BaseCastSeconds, 0.0001f, p.SkillId);
                Assert.AreEqual(fresh.CastAnimationSchool, castSpec.CastAnimationSchool, p.SkillId);
            }
        }

        [Test]
        public void GravityInversion_LiftsToPeak3Point2m_AndAlwaysRestoresGroundToZero()
        {
            const float dur = 1.65f;
            Assert.AreEqual(0f, PhysicsDefyingSpellRules.ComputeGravityInversionHeight(0f, dur), 0.0001f);
            Assert.AreEqual(0f, PhysicsDefyingSpellRules.ComputeGravityInversionHeight(-0.5f, dur), 0.0001f);
            Assert.AreEqual(0f, PhysicsDefyingSpellRules.ComputeGravityInversionHeight(float.NaN, dur), 0.0001f);
            Assert.AreEqual(0f, PhysicsDefyingSpellRules.ComputeGravityInversionHeight(dur, dur), 0.0001f);
            Assert.AreEqual(0f, PhysicsDefyingSpellRules.ComputeGravityInversionHeight(dur + 5f, dur), 0.0001f);

            float rising = PhysicsDefyingSpellRules.ComputeGravityInversionHeight(dur * 0.20f, dur, 3.2f);
            float apex = PhysicsDefyingSpellRules.ComputeGravityInversionHeight(dur * 0.55f, dur, 3.2f);
            float falling = PhysicsDefyingSpellRules.ComputeGravityInversionHeight(dur * 0.86f, dur, 3.2f);

            Assert.Greater(rising, 0.5f);
            Assert.Less(rising, 3.2f);
            Assert.AreEqual(3.2f, apex, 0.0001f);
            Assert.Greater(falling, 0f);
            Assert.Less(falling, 3.2f);
        }

        [Test]
        public void SingularityFold_PullClampsStrictlyInsideWalkableArena_AndNeverOvershootsCenter()
        {
            // Normal pull clamped before overshooting center
            PhysicsDefyingSpellRules.ComputeSingularityClampedPull(
                enemyX: 10f, enemyZ: 0f, centerX: 8f, centerZ: 0f, pullDistance: 5f,
                minX: -20f, maxX: 20f, minZ: -20f, maxZ: 20f, out float x1, out float z1);
            Assert.AreEqual(8f, x1, 0.0001f, "Must stop at singularity core instead of overshooting.");
            Assert.AreEqual(0f, z1, 0.0001f);

            // Singularity outside arena bounds -> pulled enemy stays strictly inside walkable bounds
            PhysicsDefyingSpellRules.ComputeSingularityClampedPull(
                enemyX: 18f, enemyZ: 19f, centerX: 40f, centerZ: 40f, pullDistance: 12f,
                minX: -15f, maxX: 20f, minZ: -15f, maxZ: 20f, out float x2, out float z2);
            Assert.GreaterOrEqual(x2, -15f);
            Assert.LessOrEqual(x2, 20f);
            Assert.GreaterOrEqual(z2, -15f);
            Assert.LessOrEqual(z2, 20f);

            // NaN/reversed-bounds safety
            PhysicsDefyingSpellRules.ComputeSingularityClampedPull(
                float.NaN, float.PositiveInfinity, 0f, 0f, -4f,
                10f, -10f, 10f, -10f, out float x3, out float z3);
            Assert.IsFalse(float.IsNaN(x3) || float.IsNaN(z3));
            Assert.GreaterOrEqual(x3, -10f);
            Assert.LessOrEqual(x3, 10f);
        }

        [Test]
        public void PrismRefraction_ChronoRewind_Wormhole_OrbitalRail_Antimatter_AndCrystalBloom_MathInvariants()
        {
            // 1. Prism Refraction: exact 3-bounce damage sum preservation
            int[] totals = { 0, 1, 7, 100, 333, 1337 };
            for (int i = 0; i < totals.Length; i++)
            {
                var split = PhysicsDefyingSpellRules.ComputePrismBounceDamageSplit(totals[i], 3);
                Assert.AreEqual(3, split.Length);
                int sum = split[0] + split[1] + split[2];
                Assert.AreEqual(totals[i], sum, "Prism bounce split must preserve exact total damage.");
            }
            var negSplit = PhysicsDefyingSpellRules.ComputePrismBounceDamageSplit(-50, 3);
            Assert.AreEqual(0, negSplit[0] + negSplit[1] + negSplit[2]);

            // 2. Chrono Rewind Strike: 0.18x time dilation & 2.2s echo detonation
            Assert.IsTrue(PhysicsDefyingSpellRules.TryGetSpec("ora_chrono_rewind_strike", out var oraSpec));
            Assert.AreEqual(0.18f, oraSpec.TimeDilationScale, 0.0001f);
            Assert.AreEqual(2.20f, oraSpec.DurationSeconds, 0.0001f);
            Assert.AreEqual(650, PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(1000, 0.65f));
            Assert.AreEqual(0, PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(-20, 0.65f));
            Assert.AreEqual(0, PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(100, float.NaN));

            // 3. Wormhole Ambush: exit strictly behind target facing vector
            float[][] facings = { new[] { 1f, 0f }, new[] { 0f, 1f }, new[] { -1f, -1f }, new[] { 0f, 0f } };
            for (int i = 0; i < facings.Length; i++)
            {
                float fx = facings[i][0];
                float fz = facings[i][1];
                PhysicsDefyingSpellRules.ComputeWormholeExitPosition(10f, 5f, fx, fz, 1.6f, out float ex, out float ez);
                float dx = ex - 10f;
                float dz = ez - 5f;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                Assert.AreEqual(1.6f, dist, 0.001f);
                float checkFx = (fx == 0f && fz == 0f) ? 0f : fx;
                float checkFz = (fx == 0f && fz == 0f) ? 1f : fz;
                Assert.Less(dx * checkFx + dz * checkFz, 0f, "Wormhole exit must lie strictly behind target for back-crit.");
            }

            // 4. Orbital Rail Prism: strictly non-increasing chain falloff with floor
            int j0 = PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(1000, 0);
            int j1 = PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(1000, 1);
            int j2 = PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(1000, 2);
            int j9 = PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(1000, 9);
            Assert.AreEqual(1000, j0);
            Assert.Greater(j0, j1);
            Assert.Greater(j1, j2);
            Assert.AreEqual(350, j9);

            // 5. Antimatter Collapse: 3-stage burst exact sum preservation
            var burst = PhysicsDefyingSpellRules.ComputeAntimatterTripleBurst(999);
            Assert.AreEqual(3, burst.Length);
            Assert.AreEqual(999, burst[0] + burst[1] + burst[2]);

            // 6. Zero-G Crystal Bloom: 28% ally heal & negative/NaN safety
            Assert.AreEqual(280, PhysicsDefyingSpellRules.ComputeCrystalBloomAllyHeal(1000, 0.28f));
            Assert.AreEqual(0, PhysicsDefyingSpellRules.ComputeCrystalBloomAllyHeal(0, 0.28f));
            Assert.AreEqual(0, PhysicsDefyingSpellRules.ComputeCrystalBloomAllyHeal(1000, float.NaN));
        }

        [Test]
        public void UnlockDroughtClosure_All22Arcana_Protagonist_And9Legendaries_ZeroLargeGapsAndValidConstellations()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            // 1. All 22 Arcana Classes
            Assert.AreEqual(22, AetherChroniclesCatalog.AllClasses.Count);
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                Assert.GreaterOrEqual(cls.ActiveSkills.Count, 7, cls.Id + " should have >= 7 skills.");
                if (!string.Equals(cls.Id, "luminar", StringComparison.OrdinalIgnoreCase))
                    Assert.AreEqual(8, cls.ActiveSkills.Count, cls.Id + " should have exact 8 skills after drought closure.");

                int prevLv = 0;
                for (int i = 0; i < cls.ActiveSkills.Count; i++)
                {
                    var sk = cls.ActiveSkills[i];
                    Assert.Greater(sk.RequiredLevel, prevLv, cls.Id + " levels must be strictly ascending: " + sk.Id);
                    if (i > 0)
                        Assert.Less(sk.RequiredLevel - prevLv, 25, cls.Id + " still has a >= 25 level unlock drought before " + sk.Id);
                    Assert.GreaterOrEqual(sk.MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.Id);
                    Assert.GreaterOrEqual(sk.CooldownSeconds, ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(sk.Id) ? 1f : 5f, sk.Id);
                    prevLv = sk.RequiredLevel;
                }
                Assert.GreaterOrEqual(prevLv, 85, cls.Id + " final ultimate must unlock >= Lv.85.");
            }

            // 2. All 9 Legendaries
            Assert.AreEqual(9, AetherChroniclesCatalog.AllLegendaries.Count);
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                Assert.GreaterOrEqual(leg.UniqueSkills.Count, 6, leg.Id + " should have >= 6 skills.");
                int prevLv = 0;
                for (int i = 0; i < leg.UniqueSkills.Count; i++)
                {
                    var sk = leg.UniqueSkills[i];
                    Assert.Greater(sk.RequiredLevel, prevLv, leg.Id + " levels must be strictly ascending: " + sk.Id);
                    if (i > 0)
                        Assert.Less(sk.RequiredLevel - prevLv, 25, leg.Id + " still has a >= 25 level unlock drought before " + sk.Id);
                    Assert.GreaterOrEqual(sk.MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.Id);
                    Assert.GreaterOrEqual(sk.CooldownSeconds, 5f, sk.Id);
                    prevLv = sk.RequiredLevel;
                }
                Assert.GreaterOrEqual(prevLv, 85, leg.Id + " final ultimate must unlock >= Lv.85.");
            }

            // 3. Protagonist Constellation: 10 skills, no overlaps, top-to-bottom DAG, anu_espiral_borboleta stays capstone, 0 EnglishUiWords
            var protNodes = SkillTreeSystem.GetNodesForArcanaClass(ClassSkillBarAndCooldownSystem.ProtagonistClassId);
            Assert.AreEqual(10, protNodes.Count);
            Assert.AreEqual(SkillNodeVisualShape.DiamondCapstone,
                SkillTreeSystem.GetNodeVisualShape(SkillTreeSystem.GetNode("anu_espiral_borboleta")));
            Assert.AreEqual(SkillNodeVisualShape.DiamondCapstone,
                SkillTreeSystem.GetNodeVisualShape(SkillTreeSystem.GetNode("anu_singularidade_soberana")));

            AssertConstellationDagValid(protNodes, "herdeiro_anu");
            foreach (var pn in protNodes)
            {
                if (pn.SkillId == "anu_convergencia_prismatica" || pn.SkillId == "anu_singularidade_soberana")
                {
                    Assert.IsFalse(EnglishUiWords.IsMatch(pn.TitlePt ?? ""), "English UI word in PT title: " + pn.TitlePt);
                    Assert.IsFalse(EnglishUiWords.IsMatch(pn.DescriptionPt ?? ""), "English UI word in PT desc: " + pn.DescriptionPt);
                }
            }

            // 4. Quantum Oracle Constellation: 8 skills, (3,2) filled cleanly, no overlaps, top-to-bottom DAG
            var oraNodes = SkillTreeSystem.GetNodesForArcanaClass("oraculo_quantico");
            Assert.AreEqual(8, oraNodes.Count);
            var rewindNode = SkillTreeSystem.GetNode("ora_chrono_rewind_strike");
            Assert.IsNotNull(rewindNode);
            Assert.AreEqual(3, rewindNode.TreeRow);
            Assert.AreEqual(2, rewindNode.TreeCol);
            AssertConstellationDagValid(oraNodes, "oraculo_quantico");
        }

        private static void AssertConstellationDagValid(List<SkillTreeNodeDefinition> nodes, string branchName)
        {
            var coords = new HashSet<(int, int)>();
            var byId = new Dictionary<string, SkillTreeNodeDefinition>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                Assert.IsTrue(coords.Add((n.TreeRow, n.TreeCol)),
                    $"Coordinate collision ({n.TreeRow},{n.TreeCol}) in {branchName} for {n.SkillId}");
                byId[n.SkillId] = n;
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                var child = nodes[i];
                if (child.PrerequisiteSkillIds == null) continue;
                for (int p = 0; p < child.PrerequisiteSkillIds.Count; p++)
                {
                    if (byId.TryGetValue(child.PrerequisiteSkillIds[p], out var parent))
                    {
                        Assert.Greater(child.TreeRow, parent.TreeRow,
                            $"Inverted DAG edge in {branchName}: {parent.SkillId}({parent.TreeRow}) -> {child.SkillId}({child.TreeRow})");
                    }
                }
            }
        }

        [Test]
        public void FunctionalClassPassives_All24Specs_IdempotentSwitchSafe_AndIntegratedWithCastAndDamage()
        {
            AetherChroniclesCatalog.EnsureInitialized();

            // Every Arcana class + Protagonist + Secret Class has a real non-trivial passive
            var requiredIds = new List<string>
            {
                ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                SpecialCosmicMageClassSystem.ClassId
            };
            foreach (var cls in AetherChroniclesCatalog.AllClasses) requiredIds.Add(cls.Id);

            foreach (var classId in requiredIds)
            {
                var spec = AetherChroniclesCatalog.GetClassPassiveSpec(classId);
                Assert.IsNotNull(spec, "Missing functional passive for " + classId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.SummaryPt), classId);
                bool hasRealEffect = spec.BaseAtkBonus > 0 || spec.BaseMagBonus > 0 || spec.BaseDefBonus > 0 ||
                                     spec.FastCastBonusPercent > 0f || spec.MpCostReductionPercent > 0f ||
                                     spec.DamageDealtBonusPercent > 0f || Math.Abs(spec.DamageTakenMultiplier - 1f) > 0.001f;
                Assert.IsTrue(hasRealEffect, "Passive must have genuine numerical effect: " + classId);
            }

            // External bonuses preservation + 100x idempotency + A -> B -> A restoration
            var hero = new CombatUnitState
            {
                UnitId = "passive_hero",
                Name = "Kael",
                Level = 50,
                BaseMaxHp = 1000,
                CurrentHp = 1000,
                BaseMaxMp = 200,
                CurrentMp = 200,
                BonusFlatAtk = 15,
                BonusFlatMag = 10,
                BonusFlatDef = 8,
                BonusJump = 1
            };

            AetherChroniclesCatalog.ApplyArcanaClassPassives(hero, "vanguarda", 50);
            int vanAtk = hero.BonusFlatAtk;
            int vanMag = hero.BonusFlatMag;
            int vanDef = hero.BonusFlatDef;
            int vanJump = hero.BonusJump;
            Assert.Greater(vanDef, 8, "Vanguarda passive must raise BonusFlatDef.");

            for (int k = 0; k < 100; k++)
            {
                AetherChroniclesCatalog.ApplyArcanaClassPassives(hero, "vanguarda", 50);
            }
            Assert.AreEqual(vanAtk, hero.BonusFlatAtk, "100x ApplyArcanaClassPassives must be 100% idempotent.");
            Assert.AreEqual(vanMag, hero.BonusFlatMag);
            Assert.AreEqual(vanDef, hero.BonusFlatDef);
            Assert.AreEqual(vanJump, hero.BonusJump);

            // Switch A -> B -> A
            AetherChroniclesCatalog.ApplyArcanaClassPassives(hero, "arcanista_plasma", 50);
            Assert.Greater(hero.BonusFlatMag, vanMag);
            Assert.AreEqual(8, hero.BonusFlatDef);
            AetherChroniclesCatalog.ApplyArcanaClassPassives(hero, "vanguarda", 50);
            Assert.AreEqual(vanAtk, hero.BonusFlatAtk);
            Assert.AreEqual(vanMag, hero.BonusFlatMag);
            Assert.AreEqual(vanDef, hero.BonusFlatDef);
            Assert.AreEqual(vanJump, hero.BonusJump);

            // Remove restores exact external baseline
            AetherChroniclesCatalog.RemoveArcanaClassPassives(hero);
            Assert.AreEqual(15, hero.BonusFlatAtk);
            Assert.AreEqual(10, hero.BonusFlatMag);
            Assert.AreEqual(8, hero.BonusFlatDef);
            Assert.AreEqual(1, hero.BonusJump);

            // Runtime modifiers: MP cost reduction, damage dealt/taken, reaction on hit, Fast Cast
            hero.ArcanaClassId = "invocador_cosmico";
            Assert.AreEqual(35, AetherChroniclesCatalog.ComputePassiveEffectiveMpCost(hero, 50));

            hero.ArcanaClassId = "cavaleiro_vazio";
            Assert.AreEqual(1.25f, AetherChroniclesCatalog.ComputePassiveDamageDealtMultiplier(hero), 0.001f);
            Assert.AreEqual(1.20f, AetherChroniclesCatalog.ComputePassiveDamageTakenMultiplier(hero), 0.001f);

            hero.ArcanaClassId = "vanguarda";
            Assert.AreEqual(0.88f, AetherChroniclesCatalog.ComputePassiveDamageTakenMultiplier(hero), 0.001f);

            hero.ArcanaClassId = "cibermonge";
            var counterHit = AetherChroniclesCatalog.EvaluatePassiveReactionOnHit(hero, 100, 0.05f);
            Assert.IsTrue(counterHit.TriggeredCounter);
            Assert.Greater(counterHit.CounterDamage, 0);

            hero.ArcanaClassId = "psionico";
            var mpRestoreHit = AetherChroniclesCatalog.EvaluatePassiveReactionOnHit(hero, 100, 0.99f);
            Assert.Greater(mpRestoreHit.RestoredMp, 0);

            hero.ArcanaClassId = "bio_alquimista";
            hero.CurrentHp = 300;
            var lowHpHit = AetherChroniclesCatalog.EvaluatePassiveReactionOnHit(hero, 100, 0.99f);
            Assert.Greater(lowHpHit.AutoHealedHp, 0);

            var baseline = new CombatUnitState { UnitId = "base", ArcanaClassId = "" };
            hero.ArcanaClassId = "cronomante_estelar";
            Assert.Less(
                SkillCastRules.ComputeEffectiveCastSeconds(hero, 1.45f),
                SkillCastRules.ComputeEffectiveCastSeconds(baseline, 1.45f));
        }

        [Test]
        public void CrossCatalogCompatibility_AnimationsUniqueIconsCinematicsAndAliases_All56NewSkillsValid()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            // 1. All 22 Arcana Classes old+new skills resolve valid 3-phase non-forbidden animations
            int checkedAnimCount = 0;
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                foreach (var sk in cls.ActiveSkills)
                {
                    var anim = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(sk.Id, cls.Id);
                    Assert.IsNotNull(anim, $"Null animation for {cls.Id}/{sk.Id}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(anim.ClipName), sk.Id);
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(anim.ClipName),
                        $"Forbidden clip {anim.ClipName} for {sk.Id}");
                    Assert.IsTrue(anim.Timing.IsValidThreePhase, $"Invalid 3-phase timing for {sk.Id}");
                    checkedAnimCount++;
                }
            }
            Assert.GreaterOrEqual(checkedAnimCount, 175);

            // 2. Global icon path uniqueness across ALL SkillTreeSystem.AllNodes
            var seenIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                string thumb = SkillTreeSystem.ResolveThumbnailResourcePath(node.SkillId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(thumb), node.SkillId);
                Assert.AreNotEqual(SkillTreeSystem.DefaultWhiteMockPath, thumb, "Mock icon used for " + node.SkillId);
                Assert.IsFalse(seenIcons.ContainsKey(thumb),
                    $"Duplicate thumbnail path '{thumb}' shared by {node.SkillId} and {(seenIcons.ContainsKey(thumb) ? seenIcons[thumb] : "")}");
                seenIcons[thumb] = node.SkillId;
            }

            // 3. All 56 new skill IDs have explicit 5..7 stage cinematic profiles with valid MasterArtKeys & alias registrations
            var validArt = new HashSet<string>(SkillCinematicsAndUxCatalog.MasterArtKeys, StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(56, All56NewSkillIds.Length);
            for (int i = 0; i < All56NewSkillIds.Length; i++)
            {
                string id = All56NewSkillIds[i];
                Assert.IsNotNull(SkillTreeSystem.GetNode(id), "Missing SkillTree node: " + id);
                Assert.IsTrue(ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases.ContainsKey(id),
                    "Missing choreography/amulet alias for " + id);
                Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(id),
                    "Missing explicit SkillCinematicsAndUxCatalog profile for " + id);

                var prof = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.GreaterOrEqual(prof.StageCount, 5, id);
                Assert.LessOrEqual(prof.StageCount, 7, id);
                Assert.IsTrue(validArt.Contains(prof.Ground.GroundArtKey), $"Invalid GroundArtKey on {id}: {prof.Ground.GroundArtKey}");
                Assert.IsTrue(validArt.Contains(prof.Environment.SkyVeilArtKey), $"Invalid SkyVeilArtKey on {id}: {prof.Environment.SkyVeilArtKey}");
                for (int s = 0; s < prof.Stages.Length; s++)
                {
                    Assert.IsTrue(validArt.Contains(prof.Stages[s].StageArtKey),
                        $"Invalid StageArtKey on {id}[{s}]: {prof.Stages[s].StageArtKey}");
                }
            }
        }

        [Test]
        public void PhysicsDefyingSpellRules_OverflowProofIntegerAndSpatialMath_ZeroWraparoundZeroOverhealZeroNaN()
        {
            // 1. Chrono Echo Detonation: double precision clamped to [1, int.MaxValue]
            Assert.AreEqual(2147483646, PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(int.MaxValue / 2, 2.0f));
            Assert.AreEqual(int.MaxValue, PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(int.MaxValue, 1.0f));
            Assert.AreEqual(int.MaxValue, PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(int.MaxValue, 3.0f));

            // 2. Orbital Rail Chain Falloff: int.MaxValue never wraps to 1
            Assert.AreEqual(int.MaxValue, PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(int.MaxValue, 0));
            int highJump = PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(int.MaxValue, int.MaxValue);
            Assert.Greater(highJump, 700000000);
            Assert.LessOrEqual(highJump, int.MaxValue);

            // 3. Crystal Bloom Ally Heal: zero precision overheal and int.MaxValue safe
            Assert.AreEqual(536870911, PhysicsDefyingSpellRules.ComputeCrystalBloomAllyHeal(536870911, 1.0f));
            Assert.AreEqual(int.MaxValue, PhysicsDefyingSpellRules.ComputeCrystalBloomAllyHeal(int.MaxValue, 1.0f));

            // 4. Singularity Clamped Pull: 1e38f / float.MaxValue never yields NaN or escapes walkable bounds
            PhysicsDefyingSpellRules.ComputeSingularityClampedPull(
                -1e38f, -1e38f, float.MaxValue, -float.MaxValue, 5f,
                -20f, 20f, -20f, 20f, out float ox, out float oz);
            Assert.IsFalse(float.IsNaN(ox) || float.IsInfinity(ox));
            Assert.IsFalse(float.IsNaN(oz) || float.IsInfinity(oz));
            Assert.GreaterOrEqual(ox, -20f);
            Assert.LessOrEqual(ox, 20f);
            Assert.GreaterOrEqual(oz, -20f);
            Assert.LessOrEqual(oz, 20f);

            // 5. Wormhole Exit: huge coordinates stay finite, and (1e25f, 1e25f) preserves direction without collapse
            PhysicsDefyingSpellRules.ComputeWormholeExitPosition(
                1e38f, 1e38f, -100f, 0f, float.MaxValue, out float ex1, out float ez1);
            Assert.IsFalse(float.IsNaN(ex1) || float.IsInfinity(ex1));
            Assert.IsFalse(float.IsNaN(ez1) || float.IsInfinity(ez1));

            PhysicsDefyingSpellRules.ComputeWormholeExitPosition(
                10f, 5f, 1e25f, 1e25f, 1.6f, out float ex2, out float ez2);
            Assert.IsFalse(float.IsNaN(ex2) || float.IsInfinity(ex2));
            Assert.IsFalse(float.IsNaN(ez2) || float.IsInfinity(ez2));
            float dx = ex2 - 10f;
            float dz = ez2 - 5f;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            Assert.AreEqual(1.6f, dist, 0.002f, "Large facing vector (1e25f, 1e25f) must normalize cleanly without collapsing.");
            Assert.Less(dx, 0f);
            Assert.Less(dz, 0f);
        }

        [Test]
        public void FunctionalClassPassives_CloneIsolation_ExternalOverwritePreservation_Saturation_AndDeadUnitGuard()
        {
            AetherChroniclesCatalog.EnsureInitialized();

            // 1. Defensive cloning on GetClassPassiveSpec, ApplyArcanaClassPassives, and AllClassPassiveSpecs
            Assert.IsFalse(AetherChroniclesCatalog.AllClassPassiveSpecs is Dictionary<string, ArcanaClassPassiveSpec>);
            var ps1 = AetherChroniclesCatalog.GetClassPassiveSpec("cronomante_estelar");
            float origFastCast = ps1.FastCastBonusPercent;
            int origMag = ps1.BaseMagBonus;
            ps1.FastCastBonusPercent = float.NaN;
            ps1.BaseMagBonus = -500;

            var ps2 = AetherChroniclesCatalog.GetClassPassiveSpec("cronomante_estelar");
            Assert.AreNotSame(ps1, ps2);
            Assert.AreEqual(origFastCast, ps2.FastCastBonusPercent, 0.0001f);
            Assert.AreEqual(origMag, ps2.BaseMagBonus);

            var tmpHero = new CombatUnitState { UnitId = "clone_test", BaseMaxHp = 500, CurrentHp = 500 };
            var appliedSpec = AetherChroniclesCatalog.ApplyArcanaClassPassives(tmpHero, "cronomante_estelar", 50);
            appliedSpec.FastCastBonusPercent = -99f;
            var ps3 = AetherChroniclesCatalog.GetClassPassiveSpec("cronomante_estelar");
            Assert.AreEqual(origFastCast, ps3.FastCastBonusPercent, 0.0001f);

            // 2. Preserve GameSession external overwrites (lower AND exact baseline) and external additions
            var uLower = new CombatUnitState { UnitId = "gs_lower", BonusFlatAtk = 20 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uLower, "vanguarda", 50); // 20 -> 31
            Assert.AreEqual(31, uLower.BonusFlatAtk);
            uLower.BonusFlatAtk = 5; // GameSession overwrites with armoryBonus = 5
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uLower, "arcanista_plasma", 50); // dAtk = 0
            Assert.AreEqual(5, uLower.BonusFlatAtk, "External GameSession overwrite (lower) must not be wiped.");
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uLower);
            Assert.AreEqual(5, uLower.BonusFlatAtk);

            var uExact = new CombatUnitState { UnitId = "gs_exact", BonusFlatAtk = 20 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uExact, "vanguarda", 50); // 20 -> 31
            uExact.BonusFlatAtk = 20; // GameSession resets to armoryBonus = 20
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uExact, "arcanista_plasma", 50);
            Assert.AreEqual(20, uExact.BonusFlatAtk, "External GameSession reset (exact) must not lose armory bonus.");
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uExact);
            Assert.AreEqual(20, uExact.BonusFlatAtk);

            var uAdd = new CombatUnitState { UnitId = "ext_add", BonusFlatAtk = 20 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uAdd, "vanguarda", 50); // 20 -> 31
            uAdd.BonusFlatAtk += 5; // external +5 -> 36
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uAdd);
            Assert.AreEqual(25, uAdd.BonusFlatAtk, "External +5 addition must be preserved after removing passive.");

            // 3. int.MaxValue saturation (zero negative wraparound) and partial saturation restoration
            var uSat = new CombatUnitState { UnitId = "sat_max", BonusFlatAtk = int.MaxValue };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uSat, "vanguarda", 50);
            Assert.AreEqual(int.MaxValue, uSat.BonusFlatAtk);
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uSat);
            Assert.AreEqual(int.MaxValue, uSat.BonusFlatAtk);

            var uPartialSat = new CombatUnitState { UnitId = "sat_partial", BonusFlatAtk = int.MaxValue - 4 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uPartialSat, "vanguarda", 50);
            Assert.AreEqual(int.MaxValue, uPartialSat.BonusFlatAtk);
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uPartialSat);
            Assert.AreEqual(int.MaxValue - 4, uPartialSat.BonusFlatAtk);

            // 4. Dead-unit and lethal-hit guard in EvaluatePassiveReactionOnHit
            string[] reactionClasses = { "cibermonge", "psionico", "invocador_cosmico", "bio_alquimista" };
            for (int i = 0; i < reactionClasses.Length; i++)
            {
                var corpse = new CombatUnitState
                {
                    UnitId = "dead_" + i,
                    ArcanaClassId = reactionClasses[i],
                    BaseMaxHp = 1000,
                    CurrentHp = 0,
                    BaseMaxMp = 200,
                    CurrentMp = 100
                };
                var corpseRes = AetherChroniclesCatalog.EvaluatePassiveReactionOnHit(corpse, 100, 0.0f);
                Assert.IsFalse(corpseRes.TriggeredCounter, "Corpse must never counterattack: " + reactionClasses[i]);
                Assert.AreEqual(0, corpseRes.CounterDamage, reactionClasses[i]);
                Assert.AreEqual(0, corpseRes.RestoredMp, reactionClasses[i]);
                Assert.AreEqual(0, corpseRes.AutoHealedHp, reactionClasses[i]);

                var dying = new CombatUnitState
                {
                    UnitId = "lethal_" + i,
                    ArcanaClassId = reactionClasses[i],
                    BaseMaxHp = 1000,
                    CurrentHp = 100,
                    BaseMaxMp = 200,
                    CurrentMp = 100
                };
                var lethalRes = AetherChroniclesCatalog.EvaluatePassiveReactionOnHit(dying, 100, 0.0f);
                Assert.IsFalse(lethalRes.TriggeredCounter, "Lethal hit must not trigger corpse counterattack: " + reactionClasses[i]);
                Assert.AreEqual(0, lethalRes.CounterDamage, reactionClasses[i]);
                Assert.AreEqual(0, lethalRes.RestoredMp, reactionClasses[i]);
                Assert.AreEqual(0, lethalRes.AutoHealedHp, reactionClasses[i]);
            }
        }

        [Test]
        public void FunctionalClassPassives_NegativePreExistingAndExternalOverwrite_IdempotentAndExactRestore()
        {
            AetherChroniclesCatalog.EnsureInitialized();

            // 1. Negative pre-existing BonusFlatAtk = -10, BonusFlatDef = -10:
            //    Apply #1 == Apply #2 (100% idempotent, zero +10 exploit) and Remove restores exact -10 / -10
            var uNegIdemp = new CombatUnitState { UnitId = "neg_idemp", BonusFlatAtk = -10, BonusFlatDef = -10 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uNegIdemp, "vanguarda", 50);
            int atkAfter1 = uNegIdemp.BonusFlatAtk;
            int defAfter1 = uNegIdemp.BonusFlatDef;
            Assert.AreEqual(1, atkAfter1, "vanguarda Lv.50 adds +11 ATK over -10 baseline.");
            Assert.AreEqual(11, defAfter1, "vanguarda Lv.50 adds +21 DEF over -10 baseline.");

            AetherChroniclesCatalog.ApplyArcanaClassPassives(uNegIdemp, "vanguarda", 50);
            Assert.AreEqual(atkAfter1, uNegIdemp.BonusFlatAtk, "2nd Apply must be 100% idempotent for negative pre-existing BonusFlatAtk.");
            Assert.AreEqual(defAfter1, uNegIdemp.BonusFlatDef, "2nd Apply must be 100% idempotent for negative pre-existing BonusFlatDef.");

            AetherChroniclesCatalog.RemoveArcanaClassPassives(uNegIdemp);
            Assert.AreEqual(-10, uNegIdemp.BonusFlatAtk, "Remove must restore exact negative BonusFlatAtk = -10.");
            Assert.AreEqual(-10, uNegIdemp.BonusFlatDef, "Remove must restore exact negative BonusFlatDef = -10.");

            // 2. Negative pre-existing BonusFlatMag = -10 (arcanista_plasma), BonusJump = -2 (tecela_neon),
            //    and BonusFlatAtk = int.MinValue (vanguarda): idempotent Apply and exact Remove restore
            var uNegMag = new CombatUnitState { UnitId = "neg_mag", BonusFlatMag = -10 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uNegMag, "arcanista_plasma", 50);
            int magAfter1 = uNegMag.BonusFlatMag;
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uNegMag, "arcanista_plasma", 50);
            Assert.AreEqual(magAfter1, uNegMag.BonusFlatMag, "Negative pre-existing BonusFlatMag must stay idempotent.");
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uNegMag);
            Assert.AreEqual(-10, uNegMag.BonusFlatMag, "Remove must restore exact BonusFlatMag = -10.");

            var uNegJump = new CombatUnitState { UnitId = "neg_jump", BonusJump = -2 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uNegJump, "tecela_neon", 50);
            int jumpAfter1 = uNegJump.BonusJump;
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uNegJump, "tecela_neon", 50);
            Assert.AreEqual(jumpAfter1, uNegJump.BonusJump, "Negative pre-existing BonusJump must stay idempotent.");
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uNegJump);
            Assert.AreEqual(-2, uNegJump.BonusJump, "Remove must restore exact BonusJump = -2.");

            var uMinInt = new CombatUnitState { UnitId = "neg_min_int", BonusFlatAtk = int.MinValue };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uMinInt, "vanguarda", 50);
            Assert.AreEqual(int.MinValue + 11, uMinInt.BonusFlatAtk);
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uMinInt, "vanguarda", 50);
            Assert.AreEqual(int.MinValue + 11, uMinInt.BonusFlatAtk, "int.MinValue pre-existing BonusFlatAtk must stay idempotent.");
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uMinInt);
            Assert.AreEqual(int.MinValue, uMinInt.BonusFlatAtk, "Remove must restore exact int.MinValue without clobbering to 0.");

            // 3. External negative overwrite (20 -> Apply(+11) = 31 -> external sets -5 -> Remove): preserves exact -5
            var uExtNeg = new CombatUnitState { UnitId = "ext_neg_overwrite", BonusFlatAtk = 20 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uExtNeg, "vanguarda", 50);
            Assert.AreEqual(31, uExtNeg.BonusFlatAtk);
            uExtNeg.BonusFlatAtk = -5;
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uExtNeg);
            Assert.AreEqual(-5, uExtNeg.BonusFlatAtk, "External negative overwrite (-5) must be preserved when removable == 0.");

            // 4. Positive partial saturation check (int.MaxValue - 3) remains exact
            var uSat3 = new CombatUnitState { UnitId = "sat_max_minus_3", BonusFlatAtk = int.MaxValue - 3 };
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uSat3, "vanguarda", 50);
            Assert.AreEqual(int.MaxValue, uSat3.BonusFlatAtk);
            AetherChroniclesCatalog.ApplyArcanaClassPassives(uSat3, "vanguarda", 50);
            Assert.AreEqual(int.MaxValue, uSat3.BonusFlatAtk);
            AetherChroniclesCatalog.RemoveArcanaClassPassives(uSat3);
            Assert.AreEqual(int.MaxValue - 3, uSat3.BonusFlatAtk);
        }

        [Test]
        public void All56NewM3b1Skills_PurePortugueseDescriptions_ZeroEnglishUiWords()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            Assert.AreEqual(56, All56NewSkillIds.Length);
            for (int i = 0; i < All56NewSkillIds.Length; i++)
            {
                string id = All56NewSkillIds[i];
                Assert.IsTrue(AetherChroniclesCatalog.TryFindSkillEntry(id, out var entry), "Missing catalog skill: " + id);
                Assert.IsFalse(EnglishUiWords.IsMatch(entry.Name ?? ""), $"EnglishUiWord in catalog Name ({id}): {entry.Name}");
                Assert.IsFalse(EnglishUiWords.IsMatch(entry.Mechanics ?? ""), $"EnglishUiWord in catalog Mechanics ({id}): {entry.Mechanics}");

                var node = SkillTreeSystem.GetNode(id);
                Assert.IsNotNull(node, "Missing SkillTree node: " + id);
                Assert.IsFalse(EnglishUiWords.IsMatch(node.TitlePt ?? ""), $"EnglishUiWord in SkillTree TitlePt ({id}): {node.TitlePt}");
                Assert.IsFalse(EnglishUiWords.IsMatch(node.DescriptionPt ?? ""), $"EnglishUiWord in SkillTree DescriptionPt ({id}): {node.DescriptionPt}");
            }
        }
    }
}
