using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests and disk asset guards for Wave 2:
    /// 1) EnemyShipSkillCatalog coverage, alias normalization, Archon pass-throughs, icon paths, and Zero-Emoji guard;
    /// 2) SpaceFleetSimulationEngine hostile SpecialSkillCooldown tick and Telegraph -> Release cast events;
    /// 3) OrbitalBattleSimulation enemy squad SpecialChargeProgress ticks and 3-skill orbital_boss rotation;
    /// 4) Next-Gen VFX texture kit (11 PNGs + .meta) and URP shaders (Core.hlsl, UnityPerMaterial, zero Built-In refs).
    /// Runs in both Unity EditMode and PureCoreEditMode.dll.
    /// </summary>
    public sealed class EnemyShipSkillAndNextGenVfxTests
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex GuidLineRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly string[] RequiredEnemyShipIds =
        {
            "enemy_space_fighter",
            "enemy_space_heavy",
            "enemy_space_sniper",
            "enemy_dreadnought",
            "enemy_void_interceptor",
            "enemy_archon_cruiser",
            "enemy_leviathan_dreadnought",
            "orbital_boss",
            "quantum_siphon",
            "Interceptor",
            "Frigate",
            "SiegeCruiser",
            "enemy_ship_01",
            "enemy_ship_02",
            "enemy_ship_03"
        };

        private static readonly string[] ArchonShipIds =
        {
            "ship_archon_void_scythe",
            "ship_archon_lightning_lance",
            "ship_archon_siege_dreadnought",
            "ship_archon_singularity_leviathan",
            "ship_archon_world_eater"
        };

        private static readonly string[] RequiredNextGenPngs =
        {
            "tex_vfx_noise_pack_a.png",
            "tex_vfx_noise_pack_b.png",
            "tex_vfx_radial_gradients.png",
            "lut_vfx_thermal_magma_gold.png",
            "lut_vfx_cosmic_void_cyan.png",
            "lut_vfx_bio_acid_emerald.png",
            "mask_sigil_safe_pocket.png",
            "mask_sigil_clock_ray_360.png",
            "mask_sigil_sweeping_beam.png",
            "mask_ui_rwr_lock_chevron.png",
            "mask_ui_impact_star_lens.png"
        };

        private static readonly string[] RequiredNextGenShaders =
        {
            "VFX_EnemyTelegraphSDF.shader",
            "VFX_VolumetricExplosion.shader"
        };

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            Assert.Fail($"Could not locate Game/Assets root from CWD='{Directory.GetCurrentDirectory()}' or BaseDirectory='{AppContext.BaseDirectory}'.");
            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static void AssertZeroForbiddenUnicode(string value, string context)
        {
            if (string.IsNullOrEmpty(value)) return;
            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    $"Forbidden Unicode/emoji code point U+{cp:X4} in {context}: '{value}'.");
            }
        }

        private static string StripShaderComments(string src)
        {
            string noBlock = Regex.Replace(src, @"/\*[\s\S]*?\*/", " ");
            return Regex.Replace(noBlock, @"//[^\r\n]*", string.Empty);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static string AssertValidMetaGuid(string metaPath, string label)
        {
            Assert.IsTrue(File.Exists(metaPath), $"Missing .meta file for {label}: '{metaPath}'.");
            string metaText = File.ReadAllText(metaPath);
            Match m = GuidLineRegex.Match(metaText);
            Assert.IsTrue(m.Success, $".meta file for {label} must contain a valid lowercase 32-hex guid: '{metaPath}'.");
            return m.Groups[1].Value;
        }

        // =====================================================================
        // 1. EnemyShipSkillCatalog coverage, rotation & Archon pass-throughs
        // =====================================================================

        [Test]
        public void EnemyShipSkillCatalog_CoversAllEnemyShipIdsAndArchonPassThroughs()
        {
            Assert.IsNotNull(EnemyShipSkillCatalog.All);
            Assert.Greater(EnemyShipSkillCatalog.All.Count, 30);

            var uniqueSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < EnemyShipSkillCatalog.All.Count; i++)
            {
                EnemyShipSkillDef def = EnemyShipSkillCatalog.All[i];
                Assert.IsNotNull(def, $"Null entry at index {i} in EnemyShipSkillCatalog.All.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.SkillId), $"Empty SkillId at index {i}.");
                Assert.IsTrue(uniqueSkillIds.Add(def.SkillId), $"Duplicate SkillId '{def.SkillId}' in EnemyShipSkillCatalog.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ShipArchetypeId), $"Empty ShipArchetypeId on '{def.SkillId}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.DisplayNamePt), $"Empty DisplayNamePt on '{def.SkillId}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.DisplayNameEn), $"Empty DisplayNameEn on '{def.SkillId}'.");
                Assert.Greater(def.CooldownSec, 0f, $"CooldownSec must be > 0 on '{def.SkillId}'.");
                Assert.Greater(def.TelegraphSec, 0f, $"TelegraphSec must be > 0 on '{def.SkillId}'.");
                Assert.Greater(def.DurationSec, 0f, $"DurationSec must be > 0 on '{def.SkillId}'.");
                Assert.GreaterOrEqual(def.ShieldDrainFraction, 0f, $"ShieldDrainFraction < 0 on '{def.SkillId}'.");
                Assert.LessOrEqual(def.ShieldDrainFraction, 1f, $"ShieldDrainFraction > 1 on '{def.SkillId}'.");
                Assert.IsTrue(EnemyShipSkillCatalog.TryGetById(def.SkillId, out EnemyShipSkillDef lookedUp));
                Assert.AreSame(def, lookedUp, $"TryGetById returned wrong instance for '{def.SkillId}'.");
            }

            Assert.IsFalse(EnemyShipSkillCatalog.TryGetById(null, out _));
            Assert.IsFalse(EnemyShipSkillCatalog.TryGetById("", out _));
            Assert.IsFalse(EnemyShipSkillCatalog.TryGetById("nonexistent_enemy_skill_xyz", out _));

            // All 15 base enemy ship / class / patrol archetypes
            for (int i = 0; i < RequiredEnemyShipIds.Length; i++)
            {
                string id = RequiredEnemyShipIds[i];
                var skills = EnemyShipSkillCatalog.GetSkillsForShip(id);
                Assert.IsNotNull(skills, $"GetSkillsForShip returned null for '{id}'.");
                Assert.GreaterOrEqual(skills.Count, 2, $"Expected at least 2 skills for '{id}', got {skills.Count}.");

                EnemyShipSkillDef selected = EnemyShipSkillCatalog.SelectNextSkill(id, i, 250f, isBoss: true);
                Assert.IsNotNull(selected, $"SelectNextSkill returned null for '{id}'.");
            }

            // orbital_boss must have 3 distinct rotating skills
            var bossSkills = EnemyShipSkillCatalog.GetSkillsForShip("orbital_boss");
            Assert.AreEqual(3, bossSkills.Count, "orbital_boss must define exactly 3 rotating skills.");
            var bossCycleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int cycle = 0; cycle < 3; cycle++)
            {
                EnemyShipSkillDef picked = EnemyShipSkillCatalog.SelectNextSkill("orbital_boss", cycle, 400f, isBoss: true);
                Assert.IsNotNull(picked);
                Assert.IsTrue(bossCycleIds.Add(picked.SkillId),
                    $"orbital_boss cycle {cycle} repeated skill '{picked.SkillId}' instead of rotating all 3.");
            }
            Assert.AreEqual(3, bossCycleIds.Count);
            Assert.AreEqual(
                EnemyShipSkillCatalog.SelectNextSkill("orbital_boss", 0, 400f, isBoss: true).SkillId,
                EnemyShipSkillCatalog.SelectNextSkill("orbital_boss", 3, 400f, isBoss: true).SkillId,
                "orbital_boss rotation must wrap cleanly at index 3.");

            // Negative cycle index and normalization aliases
            Assert.IsNotNull(EnemyShipSkillCatalog.SelectNextSkill("orbital_boss", -1, 400f, isBoss: true));
            Assert.AreEqual(3, EnemyShipSkillCatalog.GetSkillsForShip("e_orbital_boss").Count);
            Assert.GreaterOrEqual(EnemyShipSkillCatalog.GetSkillsForShip("e_siphon_1").Count, 2);
            Assert.GreaterOrEqual(EnemyShipSkillCatalog.GetSkillsForShip("Enemies/enemy_void_interceptor").Count, 2);

            // Non-boss selection skips ultimates when non-ultimate skills exist
            for (int cycle = 0; cycle < 6; cycle++)
            {
                EnemyShipSkillDef normalPick = EnemyShipSkillCatalog.SelectNextSkill("SiegeCruiser", cycle, 500f, isBoss: false);
                Assert.IsNotNull(normalPick);
                Assert.IsFalse(normalPick.IsUltimate, "Non-boss SiegeCruiser must not pick ultimate when regular skills exist.");
            }

            // All 5 ship_archon_* pass-throughs match ShipUniqueSkillCatalog signature at slot 0
            for (int i = 0; i < ArchonShipIds.Length; i++)
            {
                string archonId = ArchonShipIds[i];
                var sig = ShipUniqueSkillCatalog.GetSignatureFleetAiSkill(archonId);
                Assert.IsNotNull(sig, $"Missing signature fleet AI skill for '{archonId}'.");

                var mapped = EnemyShipSkillCatalog.GetSkillsForShip(archonId);
                Assert.IsNotNull(mapped);
                Assert.GreaterOrEqual(mapped.Count, 1, $"Archon ship '{archonId}' must expose pass-through skills.");
                Assert.AreEqual(sig.SkillId, mapped[0].SkillId,
                    $"Slot 0 for '{archonId}' must match ShipUniqueSkillCatalog.GetSignatureFleetAiSkill.");

                var expectedUnique = ShipUniqueSkillCatalog.GetSkillsForShip(archonId);
                Assert.AreEqual(expectedUnique.Count, mapped.Count,
                    $"Archon ship '{archonId}' must pass through all {expectedUnique.Count} skills from ShipUniqueSkillCatalog.");
            }
        }

        // =====================================================================
        // 2. Icon PNG resolution & Zero-Emoji / forbidden Unicode guards
        // =====================================================================

        [Test]
        public void EnemyShipSkillCatalog_IconsResolveToNonEmptyPngs_AndZeroForbiddenUnicode()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            for (int i = 0; i < EnemyShipSkillCatalog.All.Count; i++)
            {
                EnemyShipSkillDef def = EnemyShipSkillCatalog.All[i];
                AssertZeroForbiddenUnicode(def.SkillId, $"SkillId[{i}]");
                AssertZeroForbiddenUnicode(def.ShipArchetypeId, $"ShipArchetypeId[{def.SkillId}]");
                AssertZeroForbiddenUnicode(def.DisplayNamePt, $"DisplayNamePt[{def.SkillId}]");
                AssertZeroForbiddenUnicode(def.DisplayNameEn, $"DisplayNameEn[{def.SkillId}]");
                AssertZeroForbiddenUnicode(def.PrimaryColorHex, $"PrimaryColorHex[{def.SkillId}]");
                AssertZeroForbiddenUnicode(def.SecondaryColorHex, $"SecondaryColorHex[{def.SkillId}]");
                AssertZeroForbiddenUnicode(def.IconResourcePath, $"IconResourcePath[{def.SkillId}]");

                if (!string.IsNullOrWhiteSpace(def.IconResourcePath))
                {
                    string rel = def.IconResourcePath.Trim().Replace('/', Path.DirectorySeparatorChar);
                    if (!rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        rel += ".png";
                    string fullPng = Path.Combine(resourcesRoot, rel);
                    Assert.IsTrue(File.Exists(fullPng),
                        $"Missing icon PNG for skill '{def.SkillId}': '{fullPng}' (IconResourcePath='{def.IconResourcePath}').");
                    Assert.Greater(new FileInfo(fullPng).Length, 0L,
                        $"Empty icon PNG for skill '{def.SkillId}': '{fullPng}'.");
                    AssertValidMetaGuid(fullPng + ".meta", $"icon of '{def.SkillId}'");
                }
            }

            string catalogSourcePath = Path.Combine(assetsRoot, "Scripts", "Core", "Cosmos", "EnemyShipSkillCatalog.cs");
            Assert.IsTrue(File.Exists(catalogSourcePath), $"Missing source file: '{catalogSourcePath}'.");
            string[] lines = File.ReadAllLines(catalogSourcePath);
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                AssertZeroForbiddenUnicode(lines[lineIdx], $"EnemyShipSkillCatalog.cs:{lineIdx + 1}");
        }

        // =====================================================================
        // 3. SpaceFleetSimulationEngine hostile skill cooldown + Telegraph -> Release
        // =====================================================================

        [Test]
        public void SpaceFleetSimulationEngine_HostileArchon_TicksCooldownAndEmitsTelegraphThenRelease()
        {
            var engine = new SpaceFleetSimulationEngine(16, 64)
            {
                PreventHostileKillsDuringIntro = true
            };

            int ally = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu,
                SpaceFleetShipClass.Frigate,
                new CosmicVec3(0f, 0f, 0f),
                new CosmicVec3(1f, 0f, 0f),
                hpScale: 25f, dmgScale: 0.25f, speedScale: 0.5f, rangeScale: 1f);

            int hostile = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon,
                SpaceFleetShipClass.SiegeCruiser,
                new CosmicVec3(450f, 0f, 0f),
                new CosmicVec3(-1f, 0f, 0f),
                hpScale: 25f, dmgScale: 1f, speedScale: 0.35f, rangeScale: 1f,
                tagId: SpaceFleetSimulationEngine.TagBossShip);

            Assert.GreaterOrEqual(ally, 0);
            Assert.GreaterOrEqual(hostile, 0);
            Assert.IsNotNull(engine.LastStepSkillEvents);

            Assert.IsTrue(engine.TryGetAgentSnapshot(hostile, out SpaceFleetAgent initialSnap));
            float initialCd = initialSnap.SpecialSkillCooldown;
            Assert.Greater(initialCd, 0f, "Hostile Archon should start with positive SpecialSkillCooldown.");

            // Single 0.05s step must strictly decrement SpecialSkillCooldown
            engine.Step(
                dt: 0.05f,
                mothershipPos: CosmicVec3.Zero,
                nearestPlanetCenter: new CosmicVec3(0f, -5000f, 0f),
                planetKeepOutRadius: 500f,
                hasPlayerLockedTarget: false,
                playerLockedTargetPos: CosmicVec3.Zero);

            Assert.IsTrue(engine.TryGetAgentSnapshot(hostile, out SpaceFleetAgent afterOneStep));
            Assert.Less(afterOneStep.SpecialSkillCooldown, initialCd,
                "Stepping SpaceFleetSimulationEngine must tick SpecialSkillCooldown down on HostileArchon.");

            bool sawTelegraph = false;
            int telegraphStep = -1;
            FleetSkillCastEvent telegraphEv = default;
            bool sawRelease = false;
            int releaseStep = -1;
            FleetSkillCastEvent releaseEv = default;
            int prevStepEventCount = engine.LastStepSkillEvents.Count;

            for (int step = 1; step <= 360; step++)
            {
                engine.Step(
                    dt: 0.05f,
                    mothershipPos: CosmicVec3.Zero,
                    nearestPlanetCenter: new CosmicVec3(0f, -5000f, 0f),
                    planetKeepOutRadius: 500f,
                    hasPlayerLockedTarget: false,
                    playerLockedTargetPos: CosmicVec3.Zero);

                var events = engine.LastStepSkillEvents;
                if (prevStepEventCount > 0 && sawTelegraph && step == telegraphStep + 1)
                {
                    for (int e = 0; e < events.Count; e++)
                    {
                        bool exactDuplicate = events[e].AgentIndex == telegraphEv.AgentIndex
                            && events[e].Phase == FleetSkillCastPhase.Telegraph
                            && events[e].SkillId == telegraphEv.SkillId;
                        Assert.IsFalse(exactDuplicate, "LastStepSkillEvents must be cleared at start of each Step().");
                    }
                }
                prevStepEventCount = events.Count;

                for (int e = 0; e < events.Count; e++)
                {
                    FleetSkillCastEvent ev = events[e];
                    Assert.IsTrue(IsFinite(ev.WorldX) && IsFinite(ev.WorldY) && IsFinite(ev.WorldZ));
                    Assert.IsTrue(IsFinite(ev.TargetX) && IsFinite(ev.TargetY) && IsFinite(ev.TargetZ));
                    Assert.IsTrue(IsFinite(ev.RadiusMeters) && ev.RadiusMeters > 0f);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(ev.SkillId));
                    Assert.IsTrue(EnemyShipSkillCatalog.TryGetById(ev.SkillId, out _),
                        $"Emitted skill '{ev.SkillId}' is missing from EnemyShipSkillCatalog.");

                    bool validTarget = ev.TargetIndex == SpaceFleetSimulationEngine.VictimPlayerMothershipCode
                        || (ev.TargetIndex >= 0 && ev.TargetIndex < engine.AgentCount);
                    Assert.IsTrue(validTarget, $"Invalid TargetIndex {ev.TargetIndex} on skill '{ev.SkillId}'.");

                    if (ev.AgentIndex == hostile && ev.Phase == FleetSkillCastPhase.Telegraph && !sawTelegraph)
                    {
                        sawTelegraph = true;
                        telegraphStep = step;
                        telegraphEv = ev;
                        Assert.AreEqual(0f, ev.Damage, 0.0001f, "Telegraph phase must deal 0 damage.");
                    }
                    else if (sawTelegraph
                             && !sawRelease
                             && ev.AgentIndex == hostile
                             && ev.Phase == FleetSkillCastPhase.Release
                             && ev.SkillId == telegraphEv.SkillId)
                    {
                        sawRelease = true;
                        releaseStep = step;
                        releaseEv = ev;
                        break;
                    }
                }

                if (sawRelease) break;
            }

            Assert.IsTrue(sawTelegraph, "Hostile Archon did not emit a FleetSkillCastEvent Telegraph within 18s.");
            Assert.IsTrue(sawRelease, $"Hostile Archon did not emit Release after Telegraph for '{telegraphEv.SkillId}'.");
            Assert.Greater(releaseStep, telegraphStep, "Release must occur on a strictly later Step() than Telegraph.");
            Assert.Greater(releaseEv.Damage, 0f,
                $"Expected positive damage on hostile SiegeCruiser skill Release '{releaseEv.SkillId}'.");
            Assert.IsTrue(
                releaseEv.TargetIndex == SpaceFleetSimulationEngine.VictimPlayerMothershipCode
                || (releaseEv.TargetIndex >= 0 && releaseEv.TargetIndex < engine.AgentCount),
                "Release event must carry a valid target index.");
        }

        // =====================================================================
        // 4. OrbitalFleetCombatSystem enemy SpecialChargeProgress & boss rotation
        // =====================================================================

        [Test]
        public void OrbitalFleetCombatSystem_EnemySquadTicksSpecialCharge_AndBossRotatesThreeSkills()
        {
            var galaxy = new StarGalaxySystem(7742);
            var hangar = new HangarFleetManager();
            PlanetNode rarePlanet = galaxy.GetPlanet("planet_cristal");
            Assert.IsNotNull(rarePlanet, "Expected 'planet_cristal' in StarGalaxySystem.");

            var sim = new OrbitalBattleSimulation(new Random(42));
            sim.PrepareBriefing(rarePlanet, hangar.CombatShips, fuelSpent: 0, valeriusCommanderRank: 3);
            Assert.IsTrue(sim.StartSimulation());

            // Inflate HP so actors survive long enough to observe regular enemy skills and 3 full boss rotations
            for (int i = 0; i < sim.Actors.Count; i++)
            {
                sim.Actors[i].MaxHp = 50000;
                sim.Actors[i].CurrentHp = 50000;
                sim.Actors[i].MaxShield = 2500;
                sim.Actors[i].CurrentShield = 2500;
            }

            var boss = sim.EnemyBoss;
            Assert.IsNotNull(boss, "Rare planet must spawn e_orbital_boss.");
            Assert.AreEqual("e_orbital_boss", boss.ActorId);

            var regularEnemies = sim.Actors.FindAll(a => !a.IsPlayerFleet && !a.IsOrbitalBoss && !a.IsQuantumSiphon);
            Assert.GreaterOrEqual(regularEnemies.Count, 2, "Expected regular enemy squad e_1..e_N.");

            // Tick briefly and confirm SpecialChargeProgress strictly increases on regular enemies
            sim.Tick(0.5f);
            for (int i = 0; i < regularEnemies.Count; i++)
            {
                Assert.Greater(regularEnemies[i].SpecialChargeProgress, 0f,
                    $"Regular enemy '{regularEnemies[i].ActorId}' did not tick SpecialChargeProgress.");
            }

            // Expected 3 orbital boss skills from catalog
            var expectedBossSkills = EnemyShipSkillCatalog.GetSkillsForShip("orbital_boss");
            Assert.AreEqual(3, expectedBossSkills.Count);
            var expectedBossSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < expectedBossSkills.Count; i++)
                expectedBossSkillIds.Add(expectedBossSkills[i].SkillId);

            var observedBossSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var observedRegularEnemySkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int regularSpecialCastEvents = 0;
            int bossSpecialCastEvents = 0;

            for (int step = 0; step < 260 && (observedBossSkills.Count < 3 || regularSpecialCastEvents == 0); step++)
            {
                sim.Tick(0.25f);
                for (int i = 0; i < sim.RecentShotEvents.Count; i++)
                {
                    OrbitalShotEvent ev = sim.RecentShotEvents[i];
                    if (!ev.IsSpecialSkill) continue;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(ev.SkillId), "Special skill shot event must carry SkillId.");
                    Assert.IsTrue(EnemyShipSkillCatalog.TryGetById(ev.SkillId, out _),
                        $"Orbital shot event skill '{ev.SkillId}' missing from EnemyShipSkillCatalog.");

                    if (string.Equals(ev.AttackerActorId, boss.ActorId, StringComparison.OrdinalIgnoreCase))
                    {
                        bossSpecialCastEvents++;
                        observedBossSkills.Add(ev.SkillId);
                    }
                    else
                    {
                        var actor = sim.Actors.Find(a => string.Equals(a.ActorId, ev.AttackerActorId, StringComparison.OrdinalIgnoreCase));
                        if (actor != null && !actor.IsPlayerFleet && !actor.IsQuantumSiphon)
                        {
                            regularSpecialCastEvents++;
                            observedRegularEnemySkills.Add(ev.SkillId);
                        }
                    }
                }
            }

            Assert.Greater(regularSpecialCastEvents, 0,
                "At least one regular enemy ship (e_1..e_N) must cast a catalog role skill during orbital combat.");
            Assert.Greater(observedRegularEnemySkills.Count, 0,
                "Expected distinct catalog skill IDs emitted by regular enemy actors.");
            Assert.GreaterOrEqual(bossSpecialCastEvents, 3,
                $"Expected e_orbital_boss to cast at least 3 special skill salvos, saw {bossSpecialCastEvents}.");
            Assert.AreEqual(3, observedBossSkills.Count,
                "e_orbital_boss must rotate through all 3 distinct skills from EnemyShipSkillCatalog. " +
                "Observed: " + string.Join(", ", observedBossSkills));
            foreach (string id in observedBossSkills)
            {
                Assert.IsTrue(expectedBossSkillIds.Contains(id),
                    $"Unexpected orbital_boss skill '{id}' outside EnemyShipSkillCatalog orbital_boss kit.");
            }
        }

        // =====================================================================
        // 5. Next-Gen VFX Kit disk guards (11 PNGs + 2 URP shaders)
        // =====================================================================

        [Test]
        public void NextGenVfxKit_AllElevenPngsAndMetas_ExistAndHaveValidPngHeader()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string nextGenDir = Path.Combine(assetsRoot, "Resources", "Textures", "VFX", "NextGen");
            Assert.IsTrue(Directory.Exists(nextGenDir), $"Missing NextGen VFX directory: '{nextGenDir}'.");
            AssertValidMetaGuid(nextGenDir + ".meta", "NextGen folder");

            var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < RequiredNextGenPngs.Length; i++)
            {
                string fileName = RequiredNextGenPngs[i];
                string pngPath = Path.Combine(nextGenDir, fileName);
                Assert.IsTrue(File.Exists(pngPath), $"Missing Next-Gen VFX PNG: '{pngPath}'.");

                var fi = new FileInfo(pngPath);
                Assert.Greater(fi.Length, 16L, $"Next-Gen VFX PNG is empty or truncated: '{pngPath}' ({fi.Length} bytes).");

                byte[] header = new byte[PngSignature.Length];
                using (FileStream fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(PngSignature.Length, read, $"Could not read PNG header of '{fileName}'.");
                }
                for (int b = 0; b < PngSignature.Length; b++)
                    Assert.AreEqual(PngSignature[b], header[b], $"Invalid PNG magic byte {b} in '{fileName}'.");

                string guid = AssertValidMetaGuid(pngPath + ".meta", fileName);
                Assert.IsTrue(seenGuids.Add(guid), $"Duplicate GUID '{guid}' inside NextGen VFX kit on '{fileName}'.");
            }
        }

        [Test]
        public void NextGenVfxShaders_ExistUseUrpCoreHlslAndCbuffer_ZeroBuiltInRefs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string shadersDir = Path.Combine(assetsRoot, "Resources", "Shaders", "VFX");
            Assert.IsTrue(Directory.Exists(shadersDir), $"Missing VFX shaders directory: '{shadersDir}'.");

            string[] forbiddenRefs =
            {
                "UnityCG.cginc",
                "Lighting.cginc",
                "AutoLight.cginc",
                "UnityStandardBRDF.cginc",
                "Shader \"Standard\"",
                "\"Sprites/Default\"",
                "\"Particles/Standard Unlit\"",
                "\"Unlit/Texture\"",
                "\"Unlit/Transparent\""
            };

            var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < RequiredNextGenShaders.Length; i++)
            {
                string shaderName = RequiredNextGenShaders[i];
                string shaderPath = Path.Combine(shadersDir, shaderName);
                Assert.IsTrue(File.Exists(shaderPath), $"Missing Next-Gen VFX shader: '{shaderPath}'.");
                Assert.Greater(new FileInfo(shaderPath).Length, 0L, $"Empty shader file: '{shaderPath}'.");

                string guid = AssertValidMetaGuid(shaderPath + ".meta", shaderName);
                Assert.IsTrue(seenGuids.Add(guid), $"Duplicate GUID '{guid}' on shader '{shaderName}'.");

                string raw = File.ReadAllText(shaderPath);
                string codeOnly = StripShaderComments(raw);

                Assert.IsTrue(
                    codeOnly.Contains("Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"),
                    $"Shader '{shaderName}' must include URP Core.hlsl.");
                Assert.IsTrue(
                    codeOnly.Contains("CBUFFER_START(UnityPerMaterial)") && codeOnly.Contains("CBUFFER_END"),
                    $"Shader '{shaderName}' must declare CBUFFER_START(UnityPerMaterial) .. CBUFFER_END.");
                Assert.IsTrue(
                    Regex.IsMatch(codeOnly, "\"RenderPipeline\"\\s*=\\s*\"UniversalPipeline\""),
                    $"Shader '{shaderName}' must tag RenderPipeline = UniversalPipeline.");

                for (int f = 0; f < forbiddenRefs.Length; f++)
                {
                    Assert.IsFalse(
                        codeOnly.IndexOf(forbiddenRefs[f], StringComparison.OrdinalIgnoreCase) >= 0,
                        $"Shader '{shaderName}' contains forbidden Built-In reference: '{forbiddenRefs[f]}'.");
                }
            }
        }
    }
}
