using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core (zero UnityEngine, zero Backend) EditMode tests covering:
    /// 1) SpaceDeathNoticeRules (cause inference, report clamping, 7-language Zero-Emoji localization);
    /// 2) SpaceFleetSimulationEngine (multiplicative story cap + skill buff, retaliation targeting,
    ///    EscortDome_F2 tether, per-class fire cones, hostile turn rate, reset hygiene, intro kill floor,
    ///    and Mothership priority with AttackerAgentIndex).
    /// Note: GameSession.TryAutoSaveOnFirstSpaceEntry and SpaceFlightSaveSnapshot reside in
    /// PlanetDiscover.Backend, so this suite stays 100% pure-Core for run_core_editmode.py.
    /// </summary>
    public sealed class SpaceDeathAutoSaveAndFleetCoreTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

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

        private static void AssertNonEmptyZeroEmoji(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Expected non-empty localized string for {context}.");
            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    $"Forbidden emoji/icon code point U+{cp:X4} found in {context}: '{value}'.");
            }
        }

        private static CosmicVec3 DirectionFromYawDegrees(float yawDeg)
        {
            double rad = yawDeg * (Math.PI / 180.0);
            return new CosmicVec3((float)Math.Cos(rad), 0f, (float)Math.Sin(rad));
        }

        // =====================================================================
        // 1. SpaceDeathNoticeRules
        // =====================================================================

        [Test]
        public void SpaceDeathNoticeRules_InferCause_MapsAllKnownTagsAndFallbacks()
        {
            Assert.AreEqual(SpaceDeathCause.Unknown, SpaceDeathNoticeRules.InferCause(null));
            Assert.AreEqual(SpaceDeathCause.Unknown, SpaceDeathNoticeRules.InferCause(""));
            Assert.AreEqual(SpaceDeathCause.Unknown, SpaceDeathNoticeRules.InferCause("   \t\r\n  "));

            Assert.AreEqual(SpaceDeathCause.BlackHoleHorizon, SpaceDeathNoticeRules.InferCause("blackhole"));
            Assert.AreEqual(SpaceDeathCause.BlackHoleHorizon, SpaceDeathNoticeRules.InferCause("Event Horizon tidal crush"));
            Assert.AreEqual(SpaceDeathCause.BlackHoleHorizon, SpaceDeathNoticeRules.InferCause("Buraco Negro de Singularidade"));

            Assert.AreEqual(SpaceDeathCause.WarpPlanetCollision, SpaceDeathNoticeRules.InferCause("warp_planet"));
            Assert.AreEqual(SpaceDeathCause.WarpPlanetCollision, SpaceDeathNoticeRules.InferCause("Fatal materialization inside planet"));
            Assert.AreEqual(SpaceDeathCause.WarpPlanetCollision, SpaceDeathNoticeRules.InferCause("Colisão planetária na dobra"));
            Assert.AreEqual(SpaceDeathCause.WarpPlanetCollision, SpaceDeathNoticeRules.InferCause("planeta"));

            Assert.AreEqual(SpaceDeathCause.CometImpact, SpaceDeathNoticeRules.InferCause("comet"));
            Assert.AreEqual(SpaceDeathCause.CometImpact, SpaceDeathNoticeRules.InferCause("Cometa Incandescente"));
            Assert.AreEqual(SpaceDeathCause.CometImpact, SpaceDeathNoticeRules.InferCause("asteroid impact"));
            Assert.AreEqual(SpaceDeathCause.CometImpact, SpaceDeathNoticeRules.InferCause("meteoro"));

            Assert.AreEqual(SpaceDeathCause.CosmicMine, SpaceDeathNoticeRules.InferCause("cosmic_mine"));
            Assert.AreEqual(SpaceDeathCause.CosmicMine, SpaceDeathNoticeRules.InferCause("gravity mine"));
            Assert.AreEqual(SpaceDeathCause.CosmicMine, SpaceDeathNoticeRules.InferCause("Mina Gravitacional"));
            Assert.AreEqual(SpaceDeathCause.CosmicMine, SpaceDeathNoticeRules.InferCause("mina-01"));
            Assert.AreEqual(SpaceDeathCause.CosmicMine, SpaceDeathNoticeRules.InferCause("Anomalia Cósmica"));

            Assert.AreEqual(SpaceDeathCause.SiegeBattery, SpaceDeathNoticeRules.InferCause("siege_battery"));
            Assert.AreEqual(SpaceDeathCause.SiegeBattery, SpaceDeathNoticeRules.InferCause("Bateria de Cerco Orbital"));
            Assert.AreEqual(SpaceDeathCause.SiegeBattery, SpaceDeathNoticeRules.InferCause("orbital turret barrage"));
            Assert.AreEqual(SpaceDeathCause.SiegeBattery, SpaceDeathNoticeRules.InferCause("artilharia"));

            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("space_monster"));
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("Monstro Espacial"));
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("Pétalas Astrais"));
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("Consumido por plasma"));
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("consumed by plasma blossom"));
            Assert.AreEqual(SpaceDeathCause.SpaceMonster, SpaceDeathNoticeRules.InferCause("voidbeast"));

            Assert.AreEqual(SpaceDeathCause.FleetBattle, SpaceDeathNoticeRules.InferCause("fleet_battle"));
            Assert.AreEqual(SpaceDeathCause.FleetBattle, SpaceDeathNoticeRules.InferCause("Frota Inimiga"));
            Assert.AreEqual(SpaceDeathCause.FleetBattle, SpaceDeathNoticeRules.InferCause("Archon Dreadnought"));
            Assert.AreEqual(SpaceDeathCause.FleetBattle, SpaceDeathNoticeRules.InferCause("esquadrão"));

            Assert.AreEqual(SpaceDeathCause.EnemyFire, SpaceDeathNoticeRules.InferCause("enemy_fire"));
            Assert.AreEqual(SpaceDeathCause.EnemyFire, SpaceDeathNoticeRules.InferCause("Guarda Arconte"));
            Assert.AreEqual(SpaceDeathCause.EnemyFire, SpaceDeathNoticeRules.InferCause("pirata interceptor"));
            Assert.AreEqual(SpaceDeathCause.EnemyFire, SpaceDeathNoticeRules.InferCause("unmapped hazard tag xyz"));
        }

        [Test]
        public void SpaceDeathNoticeRules_InferCause_DoesNotFalseMatchMineSubstrings()
        {
            string[] nonMineInputs =
            {
                "extermina",
                "exterminador orbital",
                "mineral",
                "minério raro",
                "examine protocol",
                "determine vector",
                "prominent target",
                "almirante hostil"
            };

            for (int i = 0; i < nonMineInputs.Length; i++)
            {
                string input = nonMineInputs[i];
                SpaceDeathCause cause = SpaceDeathNoticeRules.InferCause(input);
                Assert.AreNotEqual(
                    SpaceDeathCause.CosmicMine,
                    cause,
                    $"Substring false-match: '{input}' must not be classified as CosmicMine.");
                Assert.AreEqual(SpaceDeathCause.EnemyFire, cause, $"Fallback expected for '{input}'.");
            }
        }

        [Test]
        public void SpaceDeathNoticeRules_BuildReport_ClampsNegativesAndNormalizesStrings()
        {
            SpaceDeathReport report = SpaceDeathNoticeRules.BuildReport(
                cause: SpaceDeathCause.CometImpact,
                sourceName: "  Cometa Alfa  ",
                sectorLabel: "   ",
                xpLost: -450,
                levelsLost: -3,
                levelBefore: 0,
                levelAfter: -12,
                totalXpBefore: -100,
                totalXpAfter: -250,
                hasSavedCheckpoint: true,
                savedCheckpointLabel: null);

            Assert.AreEqual(SpaceDeathCause.CometImpact, report.Cause);
            Assert.AreEqual("Cometa Alfa", report.SourceName);
            Assert.AreEqual(string.Empty, report.SectorLabel);
            Assert.AreEqual(string.Empty, report.SavedCheckpointLabel);
            Assert.IsFalse(report.RestoredFromCheckpoint);
            Assert.IsTrue(report.HasSavedCheckpoint);
            Assert.AreEqual(1, report.LevelBefore);
            Assert.AreEqual(1, report.LevelAfter);
            Assert.AreEqual(0, report.TotalXpBefore);
            Assert.AreEqual(0, report.TotalXpAfter);
            Assert.AreEqual(0, report.XpLost);
            Assert.AreEqual(0, report.LevelsLost);
        }

        [Test]
        public void SpaceDeathNoticeRules_BuildReport_PreservesValidPositiveValues()
        {
            SpaceDeathReport report = SpaceDeathNoticeRules.BuildReport(
                cause: SpaceDeathCause.FleetBattle,
                sourceName: "Dreadnought Vex",
                sectorLabel: "Helios-ANU",
                xpLost: 1250,
                levelsLost: 2,
                levelBefore: 14,
                levelAfter: 12,
                totalXpBefore: 9800,
                totalXpAfter: 8550,
                hasSavedCheckpoint: true,
                savedCheckpointLabel: "Slot 1");

            Assert.AreEqual(SpaceDeathCause.FleetBattle, report.Cause);
            Assert.AreEqual("Dreadnought Vex", report.SourceName);
            Assert.AreEqual("Helios-ANU", report.SectorLabel);
            Assert.AreEqual(1250, report.XpLost);
            Assert.AreEqual(2, report.LevelsLost);
            Assert.AreEqual(14, report.LevelBefore);
            Assert.AreEqual(12, report.LevelAfter);
            Assert.AreEqual(9800, report.TotalXpBefore);
            Assert.AreEqual(8550, report.TotalXpAfter);
            Assert.IsTrue(report.HasSavedCheckpoint);
            Assert.AreEqual("Slot 1", report.SavedCheckpointLabel);
        }

        [Test]
        public void SpaceDeathNoticeRules_BuildContent_AllSevenLanguages_NonEmptyZeroEmoji_DistinctCheckpointCopy()
        {
            Assert.AreEqual(7, Enum.GetValues(typeof(GameLanguage)).Length);

            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                SpaceDeathReport withCheckpoint = SpaceDeathNoticeRules.BuildReport(
                    SpaceDeathCause.BlackHoleHorizon,
                    "Singularidade-07",
                    "Setor Umbra",
                    xpLost: 0,
                    levelsLost: 0,
                    levelBefore: 8,
                    levelAfter: 8,
                    totalXpBefore: 2400,
                    totalXpAfter: 2400,
                    hasSavedCheckpoint: true,
                    savedCheckpointLabel: "Slot 2 - Helios");

                SpaceDeathReport withoutCheckpoint = SpaceDeathNoticeRules.BuildReport(
                    SpaceDeathCause.BlackHoleHorizon,
                    "Singularidade-07",
                    "Setor Umbra",
                    xpLost: 0,
                    levelsLost: 0,
                    levelBefore: 8,
                    levelAfter: 8,
                    totalXpBefore: 2400,
                    totalXpAfter: 2400,
                    hasSavedCheckpoint: false,
                    savedCheckpointLabel: "");

                SpaceDeathReport restored = SpaceDeathNoticeRules.BuildReport(
                    SpaceDeathCause.BlackHoleHorizon,
                    "Singularidade-07",
                    "Setor Umbra",
                    xpLost: 0,
                    levelsLost: 0,
                    levelBefore: 8,
                    levelAfter: 8,
                    totalXpBefore: 2400,
                    totalXpAfter: 2400,
                    hasSavedCheckpoint: true,
                    savedCheckpointLabel: "Slot 2 - Helios");
                restored.RestoredFromCheckpoint = true;

                SpaceDeathNoticeContent cWith = SpaceDeathNoticeRules.BuildContent(withCheckpoint, lang);
                SpaceDeathNoticeContent cWithout = SpaceDeathNoticeRules.BuildContent(withoutCheckpoint, lang);
                SpaceDeathNoticeContent cRestored = SpaceDeathNoticeRules.BuildContent(restored, lang);

                AssertAllContentFieldsValid(cWith, $"WithCheckpoint({lang})");
                AssertAllContentFieldsValid(cWithout, $"WithoutCheckpoint({lang})");
                AssertAllContentFieldsValid(cRestored, $"Restored({lang})");

                Assert.IsFalse(cWith.HighlightLoss, $"HighlightLoss must be false with zero loss ({lang}).");
                Assert.IsFalse(cWithout.HighlightLoss, $"HighlightLoss must be false with zero loss ({lang}).");

                Assert.AreNotEqual(cWith.Body, cWithout.Body, $"Checkpoint vs no-checkpoint Body must differ ({lang}).");
                Assert.AreNotEqual(cWith.XpLine, cWithout.XpLine, $"Checkpoint vs no-checkpoint XpLine must differ ({lang}).");
                Assert.AreNotEqual(cWith.PrimaryButtonLabel, cWithout.PrimaryButtonLabel, $"Primary CTA must differ ({lang}).");
                Assert.AreNotEqual(cWith.KeyHint, cWithout.KeyHint, $"KeyHint must differ ({lang}).");
                Assert.AreNotEqual(cWith.Body, cRestored.Body, $"Restored vs pending Body must differ ({lang}).");
                StringAssert.Contains("Slot 2 - Helios", cWith.Body, $"Checkpoint label should appear in Body ({lang}).");
            }
        }

        [Test]
        public void SpaceDeathNoticeRules_BuildContent_AllCausesAndNullReport_SafeAcrossAllSevenLanguages()
        {
            var causes = (SpaceDeathCause[])Enum.GetValues(typeof(SpaceDeathCause));

            for (int l = 0; l < AllLanguages.Length; l++)
            {
                GameLanguage lang = AllLanguages[l];
                SpaceDeathNoticeContent nullContent = SpaceDeathNoticeRules.BuildContent(null, lang);
                AssertAllContentFieldsValid(nullContent, $"NullReport({lang})");
                Assert.IsFalse(nullContent.HighlightLoss);

                var uniqueCauseLines = new HashSet<string>();
                for (int c = 0; c < causes.Length; c++)
                {
                    SpaceDeathReport r = SpaceDeathNoticeRules.BuildReport(
                        causes[c],
                        sourceName: "",
                        sectorLabel: "",
                        xpLost: 0,
                        levelsLost: 0,
                        levelBefore: 1,
                        levelAfter: 1,
                        totalXpBefore: 0,
                        totalXpAfter: 0,
                        hasSavedCheckpoint: false,
                        savedCheckpointLabel: "");

                    SpaceDeathNoticeContent content = SpaceDeathNoticeRules.BuildContent(r, lang);
                    AssertNonEmptyZeroEmoji(content.CauseLine, $"CauseLine({lang},{causes[c]})");
                    AssertNonEmptyZeroEmoji(content.Tip, $"Tip({lang},{causes[c]})");
                    uniqueCauseLines.Add(content.CauseLine);
                }

                Assert.AreEqual(causes.Length, uniqueCauseLines.Count, $"Each SpaceDeathCause must have distinct copy in {lang}.");
            }
        }

        [Test]
        public void SpaceDeathNoticeRules_BuildContent_HighlightLossAndXpLine_ReflectLossFlags()
        {
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];

                SpaceDeathReport xpOnly = SpaceDeathNoticeRules.BuildReport(
                    SpaceDeathCause.SpaceMonster, "Leviatã Astral", "Setor 3",
                    xpLost: 1500, levelsLost: 0, levelBefore: 10, levelAfter: 10,
                    totalXpBefore: 5000, totalXpAfter: 3500, hasSavedCheckpoint: true, savedCheckpointLabel: "Slot 1");
                SpaceDeathNoticeContent cXp = SpaceDeathNoticeRules.BuildContent(xpOnly, lang);
                Assert.IsTrue(cXp.HighlightLoss, $"HighlightLoss must be true when xpLost > 0 ({lang}).");
                AssertNonEmptyZeroEmoji(cXp.XpLine, $"XpOnly({lang})");
                StringAssert.Contains("1,500", cXp.XpLine, $"Formatted XP loss expected in XpLine ({lang}).");

                SpaceDeathReport levelsOnly = SpaceDeathNoticeRules.BuildReport(
                    SpaceDeathCause.SiegeBattery, "Bateria Sul", "Setor 4",
                    xpLost: 0, levelsLost: 2, levelBefore: 10, levelAfter: 8,
                    totalXpBefore: 5000, totalXpAfter: 5000, hasSavedCheckpoint: true, savedCheckpointLabel: "Slot 1");
                SpaceDeathNoticeContent cLvl = SpaceDeathNoticeRules.BuildContent(levelsOnly, lang);
                Assert.IsTrue(cLvl.HighlightLoss, $"HighlightLoss must be true when levelsLost > 0 ({lang}).");
                AssertNonEmptyZeroEmoji(cLvl.XpLine, $"LevelsOnly({lang})");
                StringAssert.Contains("10", cLvl.XpLine);
                StringAssert.Contains("8", cLvl.XpLine);

                SpaceDeathReport both = SpaceDeathNoticeRules.BuildReport(
                    SpaceDeathCause.CosmicMine, "Mina Beta", "Setor 5",
                    xpLost: 750, levelsLost: 1, levelBefore: 9, levelAfter: 8,
                    totalXpBefore: 4000, totalXpAfter: 3250, hasSavedCheckpoint: true, savedCheckpointLabel: "Slot 1");
                SpaceDeathNoticeContent cBoth = SpaceDeathNoticeRules.BuildContent(both, lang);
                Assert.IsTrue(cBoth.HighlightLoss, $"HighlightLoss must be true when both losses > 0 ({lang}).");
                AssertNonEmptyZeroEmoji(cBoth.XpLine, $"BothLoss({lang})");
                StringAssert.Contains("750", cBoth.XpLine);
                StringAssert.Contains("9", cBoth.XpLine);
                StringAssert.Contains("8", cBoth.XpLine);
            }
        }

        private static void AssertAllContentFieldsValid(SpaceDeathNoticeContent content, string context)
        {
            Assert.IsNotNull(content, context);
            AssertNonEmptyZeroEmoji(content.Kicker, $"{context}.Kicker");
            AssertNonEmptyZeroEmoji(content.Title, $"{context}.Title");
            AssertNonEmptyZeroEmoji(content.CauseLine, $"{context}.CauseLine");
            AssertNonEmptyZeroEmoji(content.Body, $"{context}.Body");
            AssertNonEmptyZeroEmoji(content.XpLine, $"{context}.XpLine");
            AssertNonEmptyZeroEmoji(content.Tip, $"{context}.Tip");
            AssertNonEmptyZeroEmoji(content.PrimaryButtonLabel, $"{context}.PrimaryButtonLabel");
            AssertNonEmptyZeroEmoji(content.SecondaryButtonLabel, $"{context}.SecondaryButtonLabel");
            AssertNonEmptyZeroEmoji(content.KeyHint, $"{context}.KeyHint");
        }

        // =====================================================================
        // 2. SpaceFleetSimulationEngine
        // =====================================================================

        [Test]
        public void SpaceFleetSim_StoryDamageCapAndSkillBuff_ComposeMultiplicativelyAndClamp()
        {
            var engine = new SpaceFleetSimulationEngine(16, 32)
            {
                PreventHostileKillsDuringIntro = true
            };

            SpaceFleetSimulationEngine.GetClassDefaults(
                SpaceFleetShipClass.Frigate, out _, out _, out _, out _, out float baseFrigateDmg, out _);

            int ally = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate,
                new CosmicVec3(0f, 0f, 0f), new CosmicVec3(1f, 0f, 0f), 1f, 1f, 1f, 1f);
            int hostile = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate,
                new CosmicVec3(250f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f), 1f, 1f, 1f, 1f);

            // Clamping bounds
            engine.SetAlliedStoryDamageCapMult(0.01f);
            Assert.AreEqual(0.10f, engine.AlliedStoryDamageCapMult, 0.0001f);
            engine.SetAlliedStoryDamageCapMult(10.0f);
            Assert.AreEqual(3.0f, engine.AlliedStoryDamageCapMult, 0.0001f);

            engine.SetAlliedSkillDamageBuff(0.05f);
            Assert.AreEqual(0.25f, engine.AlliedSkillDamageBuffMult, 0.0001f);
            engine.SetAlliedSkillDamageBuff(9.0f);
            Assert.AreEqual(3.0f, engine.AlliedSkillDamageBuffMult, 0.0001f);

            // Story cap 0.32f * Skill buff 1.50f (skill buff MUST NOT wipe story cap!)
            engine.SetAlliedStoryDamageCapMult(0.32f);
            engine.SetAlliedSkillDamageBuff(1.50f);
            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0f);
            engine.SetAgentForward(hostile, new CosmicVec3(-1f, 0f, 0f), 0f);

            int shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            bool foundAlliedShot = false;
            bool foundHostileShot = false;
            for (int s = 0; s < shots; s++)
            {
                SpaceFleetShotEvent ev = engine.GetShotEvent(s);
                if (ev.AttackerAgentIndex == ally)
                {
                    foundAlliedShot = true;
                    Assert.AreEqual(baseFrigateDmg * 0.32f * 1.50f, ev.Damage, 0.01f,
                        "Allied shot damage must multiply story cap and skill buff.");
                }
                else if (ev.AttackerAgentIndex == hostile)
                {
                    foundHostileShot = true;
                    Assert.AreEqual(baseFrigateDmg, ev.Damage, 0.01f,
                        "Hostile shot damage must not be modified by allied cap/buff multipliers.");
                }
            }
            Assert.IsTrue(foundAlliedShot, "Expected allied shot event.");
            Assert.IsTrue(foundHostileShot, "Expected hostile shot event.");

            // Legacy SetAlliedDamageBuff must update skill buff ONLY and preserve story cap
            engine.SetAlliedDamageBuff(2.0f);
            Assert.AreEqual(0.32f, engine.AlliedStoryDamageCapMult, 0.0001f,
                "Legacy SetAlliedDamageBuff must not wipe AlliedStoryDamageCapMult.");
            Assert.AreEqual(2.0f, engine.AlliedSkillDamageBuffMult, 0.0001f);

            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0f);
            engine.SetAgentForward(hostile, new CosmicVec3(-1f, 0f, 0f), 10f);
            shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(1, shots);
            Assert.AreEqual(baseFrigateDmg * 0.32f * 2.0f, engine.GetShotEvent(0).Damage, 0.01f);

            // Clear resets both multipliers to 1f
            engine.Clear();
            Assert.AreEqual(1f, engine.AlliedStoryDamageCapMult, 0.0001f);
            Assert.AreEqual(1f, engine.AlliedSkillDamageBuffMult, 0.0001f);
        }

        [Test]
        public void SpaceFleetSim_DamageAgentWithAttacker_TriggersRetaliationOverCloserEnemy()
        {
            var engine = new SpaceFleetSimulationEngine(16, 32)
            {
                PreventHostileKillsDuringIntro = true,
                HostilesPrioritizeMothership = false
            };

            // Ally at origin facing closer hostile (at +140m). Distant hostile at +420m attacks ally.
            int ally = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.SiegeCruiser,
                new CosmicVec3(0f, 0f, 0f), new CosmicVec3(1f, 0f, 0f), 1f, 1f, 1f, 1f);
            int closerHostile = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor,
                new CosmicVec3(140f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f), 1f, 1f, 1f, 1f);
            int distantAttacker = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate,
                new CosmicVec3(420f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f), 1f, 1f, 1f, 1f);

            Assert.IsTrue(engine.DamageAgent(ally, 15f, distantAttacker));
            Assert.IsTrue(engine.TryGetAgentSnapshot(ally, out SpaceFleetAgent snap));
            Assert.AreEqual(distantAttacker, snap.LastAttackerIndex);
            Assert.AreEqual(SpaceFleetSimulationEngine.RetaliationDurationSeconds, snap.LastAttackerTimer, 0.001f);
            Assert.AreEqual(distantAttacker, snap.AssignedTargetIndex);

            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0f);
            engine.SetAgentForward(closerHostile, new CosmicVec3(-1f, 0f, 0f), 10f);
            engine.SetAgentForward(distantAttacker, new CosmicVec3(-1f, 0f, 0f), 10f);

            int shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(1, shots);
            SpaceFleetShotEvent ev = engine.GetShotEvent(0);
            Assert.AreEqual(ally, ev.AttackerAgentIndex);
            Assert.AreEqual(distantAttacker, ev.VictimAgentIndex,
                "Ship must retaliate against LastAttackerIndex even when a closer opponent exists.");
            Assert.AreNotEqual(closerHostile, ev.VictimAgentIndex);
        }

        [Test]
        public void SpaceFleetSim_DamageAgentRetaliation_IgnoresInvalidOrFriendlyOrDeadAndClearsOnDeathOrExpiry()
        {
            var engine = new SpaceFleetSimulationEngine(16, 32)
            {
                PauseCombatForIntro = true
            };

            int allyA = engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate, new CosmicVec3(0f, 0f, 0f), CosmicVec3.Forward);
            int allyB = engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(40f, 0f, 0f), CosmicVec3.Forward);
            int enemyA = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor, new CosmicVec3(200f, 0f, 0f), CosmicVec3.Forward);
            int enemyDead = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor, new CosmicVec3(250f, 0f, 0f), CosmicVec3.Forward);

            Assert.IsTrue(engine.DamageAgent(enemyDead, 99999f, out bool killedDead));
            Assert.IsTrue(killedDead);

            // Invalid, self, friendly, and dead attacker indices must NOT set retaliation
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, -1));
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, 99));
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, allyA));
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, allyB));
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, enemyDead));
            Assert.IsTrue(engine.TryGetAgentSnapshot(allyA, out SpaceFleetAgent snap));
            Assert.AreEqual(-1, snap.LastAttackerIndex);
            Assert.AreEqual(0f, snap.LastAttackerTimer, 0.0001f);

            // Valid opposing attacker sets retaliation, then clearing on attacker death during Step
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, enemyA));
            Assert.IsTrue(engine.TryGetAgentSnapshot(allyA, out snap));
            Assert.AreEqual(enemyA, snap.LastAttackerIndex);

            Assert.IsTrue(engine.DamageAgent(enemyA, 99999f, out bool killedEnemyA));
            Assert.IsTrue(killedEnemyA);
            engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.IsTrue(engine.TryGetAgentSnapshot(allyA, out snap));
            Assert.AreEqual(-1, snap.LastAttackerIndex);
            Assert.AreEqual(0f, snap.LastAttackerTimer, 0.0001f);

            // Timer expiry (> RetaliationDurationSeconds = 8.0s) clears retaliation
            int enemyB = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(300f, 0f, 0f), CosmicVec3.Forward);
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, enemyB));
            for (int tick = 0; tick < 170; tick++)
            {
                engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            }
            Assert.IsTrue(engine.TryGetAgentSnapshot(allyA, out snap));
            Assert.AreEqual(-1, snap.LastAttackerIndex);
            Assert.AreEqual(0f, snap.LastAttackerTimer, 0.0001f);

            // Victim death immediately clears retaliation
            Assert.IsTrue(engine.DamageAgent(allyA, 5f, enemyB));
            Assert.IsTrue(engine.DamageAgent(allyA, 99999f, out bool killedAlly, enemyB));
            Assert.IsTrue(killedAlly);
            Assert.IsTrue(engine.TryGetAgentSnapshot(allyA, out snap));
            Assert.AreEqual(0, snap.Alive);
            Assert.AreEqual(-1, snap.LastAttackerIndex);
            Assert.AreEqual(0f, snap.LastAttackerTimer, 0.0001f);
        }

        [Test]
        public void SpaceFleetSim_StepShotEvent_PopulatesAttackerAgentIndexAndTriggersRetaliation()
        {
            var engine = new SpaceFleetSimulationEngine(8, 16)
            {
                PreventHostileKillsDuringIntro = true
            };

            int ally = engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate, new CosmicVec3(0f, 0f, 0f), new CosmicVec3(1f, 0f, 0f));
            int hostile = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(220f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f));
            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0f);
            engine.SetAgentForward(hostile, new CosmicVec3(-1f, 0f, 0f), 10f);

            int shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(1, shots);
            SpaceFleetShotEvent ev = engine.GetShotEvent(0);
            Assert.AreEqual(ally, ev.AttackerAgentIndex);
            Assert.AreEqual(hostile, ev.VictimAgentIndex);
            Assert.AreEqual(SpaceFleetFaction.AlliedAnu, ev.Faction);

            Assert.IsTrue(engine.TryGetAgentSnapshot(hostile, out SpaceFleetAgent hostileSnap));
            Assert.AreEqual(ally, hostileSnap.LastAttackerIndex);
            Assert.AreEqual(SpaceFleetSimulationEngine.RetaliationDurationSeconds, hostileSnap.LastAttackerTimer, 0.001f);
        }

        [Test]
        public void SpaceFleetSim_TryGetAgentQueries_ReturnExactStateAndRejectInvalidIndices()
        {
            var engine = new SpaceFleetSimulationEngine(8, 16);
            Assert.IsFalse(engine.TryGetAgentPositionAndFaction(-1, out _, out _, out bool aliveNeg));
            Assert.IsFalse(aliveNeg);
            Assert.IsFalse(engine.TryGetAgentPositionAndFaction(0, out _, out _, out bool aliveEmpty));
            Assert.IsFalse(aliveEmpty);
            Assert.IsFalse(engine.TryGetAgentSnapshot(-1, out _));
            Assert.IsFalse(engine.TryGetAgentSnapshot(0, out _));

            int idx = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.SiegeCruiser, new CosmicVec3(12f, 34f, 56f), CosmicVec3.Forward);
            Assert.IsTrue(engine.TryGetAgentPositionAndFaction(idx, out CosmicVec3 pos, out SpaceFleetFaction faction, out bool alive));
            Assert.AreEqual(12f, pos.X, 0.001f);
            Assert.AreEqual(34f, pos.Y, 0.001f);
            Assert.AreEqual(56f, pos.Z, 0.001f);
            Assert.AreEqual(SpaceFleetFaction.HostileArchon, faction);
            Assert.IsTrue(alive);

            Assert.IsTrue(engine.DamageAgent(idx, 99999f, out bool killed));
            Assert.IsTrue(killed);
            Assert.IsTrue(engine.TryGetAgentPositionAndFaction(idx, out _, out faction, out alive));
            Assert.AreEqual(SpaceFleetFaction.HostileArchon, faction);
            Assert.IsFalse(alive);
            Assert.IsFalse(engine.TryGetAgentSnapshot(idx + 1, out _));
        }

        [Test]
        public void SpaceFleetSim_EscortDomeF2_EngagesEnemyInsideTetherAndPullsBackBeyondTether()
        {
            // Scenario A: Ally outside minEscort (385m) engaging hostile inside tether (385 * 1.45 = 558.25m)
            var engageEngine = new SpaceFleetSimulationEngine(16, 32)
            {
                MothershipHullRadiusMeters = 175f,
                PreventHostileKillsDuringIntro = true
            };
            engageEngine.SetTacticalOrder(SpaceFleetTacticalOrder.EscortDome_F2);

            int allyA = engageEngine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(405f, 0f, 0f), new CosmicVec3(1f, 0f, 0f));
            int hostileInside = engageEngine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(520f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f));
            engageEngine.SetAgentForward(allyA, new CosmicVec3(1f, 0f, 0f), 0f);
            engageEngine.SetAgentForward(hostileInside, new CosmicVec3(-1f, 0f, 0f), 10f);

            int shots = engageEngine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(1, shots, "EscortDome_F2 ally outside minEscort must still fire at hostile inside 1.45x tether.");
            Assert.AreEqual(allyA, engageEngine.GetShotEvent(0).AttackerAgentIndex);
            Assert.AreEqual(hostileInside, engageEngine.GetShotEvent(0).VictimAgentIndex);
            Assert.IsTrue(engageEngine.TryGetAgentSnapshot(allyA, out SpaceFleetAgent snapA));
            Assert.Greater(snapA.Forward.X, 0.95f, "EscortDome_F2 must not hijack goalPos away from an enemy inside tether.");

            // Scenario B: Hostile far outside tether (1200m > 558.25m) -> ally pulls back toward Mothership
            var pullbackEngine = new SpaceFleetSimulationEngine(16, 32)
            {
                MothershipHullRadiusMeters = 175f,
                PauseCombatForIntro = true
            };
            pullbackEngine.SetTacticalOrder(SpaceFleetTacticalOrder.EscortDome_F2);

            int allyB = pullbackEngine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(420f, 0f, 0f), new CosmicVec3(1f, 0f, 0f));
            pullbackEngine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(1200f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f));
            pullbackEngine.SetAgentForward(allyB, new CosmicVec3(1f, 0f, 0f), 10f);

            for (int tick = 0; tick < 45; tick++)
            {
                pullbackEngine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            }
            Assert.IsTrue(pullbackEngine.TryGetAgentSnapshot(allyB, out SpaceFleetAgent snapB));
            Assert.Less(snapB.Forward.X, -0.5f, "EscortDome_F2 must pull ally back toward Mothership when target exceeds 1.45x tether.");
        }

        [Test]
        public void SpaceFleetSim_PerClassFireCones_RespectClassAnglesDeterministically()
        {
            Assert.AreEqual(SpaceFleetSimulationEngine.InterceptorFireConeMinCos, SpaceFleetSimulationEngine.GetFireConeMinCos(SpaceFleetShipClass.Interceptor), 0.0001f);
            Assert.AreEqual(SpaceFleetSimulationEngine.FrigateFireConeMinCos, SpaceFleetSimulationEngine.GetFireConeMinCos(SpaceFleetShipClass.Frigate), 0.0001f);
            Assert.AreEqual(SpaceFleetSimulationEngine.SiegeCruiserFireConeMinCos, SpaceFleetSimulationEngine.GetFireConeMinCos(SpaceFleetShipClass.SiegeCruiser), 0.0001f);
            Assert.Greater(SpaceFleetSimulationEngine.InterceptorFireConeMinCos, SpaceFleetSimulationEngine.FrigateFireConeMinCos);
            Assert.Greater(SpaceFleetSimulationEngine.FrigateFireConeMinCos, SpaceFleetSimulationEngine.SiegeCruiserFireConeMinCos);

            // Tiny dt = 0.005f limits rotation to < 0.35 deg so cone checks stay strictly deterministic.
            Assert.AreEqual(1, CountAlliedShotsAtOffAxisAngle(SpaceFleetShipClass.Interceptor, 30f), "Interceptor must fire at 30 deg off-axis (cone ~40 deg).");
            Assert.AreEqual(0, CountAlliedShotsAtOffAxisAngle(SpaceFleetShipClass.Interceptor, 52f), "Interceptor must NOT fire at 52 deg off-axis.");
            Assert.AreEqual(1, CountAlliedShotsAtOffAxisAngle(SpaceFleetShipClass.Frigate, 52f), "Frigate must fire at 52 deg off-axis (cone ~62 deg).");
            Assert.AreEqual(0, CountAlliedShotsAtOffAxisAngle(SpaceFleetShipClass.Frigate, 74f), "Frigate must NOT fire at 74 deg off-axis.");
            Assert.AreEqual(1, CountAlliedShotsAtOffAxisAngle(SpaceFleetShipClass.SiegeCruiser, 74f), "SiegeCruiser must fire at 74 deg off-axis (cone ~82 deg).");
        }

        private static int CountAlliedShotsAtOffAxisAngle(SpaceFleetShipClass shipClass, float yawDeg)
        {
            var engine = new SpaceFleetSimulationEngine(8, 16)
            {
                PreventHostileKillsDuringIntro = true
            };
            int ally = engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, shipClass, new CosmicVec3(0f, 0f, 0f), DirectionFromYawDegrees(yawDeg));
            int hostile = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.SiegeCruiser, new CosmicVec3(350f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f));
            engine.SetAgentForward(ally, DirectionFromYawDegrees(yawDeg), 0f);
            engine.SetAgentForward(hostile, new CosmicVec3(-1f, 0f, 0f), 10f);

            int shots = engine.Step(0.005f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            int alliedShots = 0;
            for (int s = 0; s < shots; s++)
            {
                if (engine.GetShotEvent(s).AttackerAgentIndex == ally)
                    alliedShots++;
            }
            return alliedShots;
        }

        [Test]
        public void SpaceFleetSim_HostileTurnRateMultiplier_AndSustainedTwoWayShotExchange()
        {
            Assert.AreEqual(0.72f, SpaceFleetSimulationEngine.HostileTurnRateMultiplier, 0.0001f);

            var engine = new SpaceFleetSimulationEngine(16, 64)
            {
                PreventHostileKillsDuringIntro = true,
                HostilesPrioritizeMothership = false
            };

            int a0 = engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(0f, 0f, 0f), new CosmicVec3(1f, 0f, 0f));
            engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate, new CosmicVec3(20f, 30f, 0f), new CosmicVec3(1f, 0f, 0f));
            int h0 = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor, new CosmicVec3(220f, 0f, 350f), new CosmicVec3(-1f, 0f, 0f));
            engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(240f, -20f, 380f), new CosmicVec3(-1f, 0f, 0f));

            Assert.IsTrue(engine.TryGetAgentSnapshot(a0, out SpaceFleetAgent allySnap));
            Assert.IsTrue(engine.TryGetAgentSnapshot(h0, out SpaceFleetAgent hostileSnap));
            Assert.AreEqual(
                allySnap.TurnSpeedRad * SpaceFleetSimulationEngine.HostileTurnRateMultiplier,
                hostileSnap.TurnSpeedRad,
                0.0001f,
                "Hostile TurnSpeedRad must apply HostileTurnRateMultiplier (0.72f).");

            int alliedShots = 0;
            int hostileShots = 0;
            for (int tick = 0; tick < 160; tick++)
            {
                int shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
                for (int s = 0; s < shots; s++)
                {
                    SpaceFleetShotEvent ev = engine.GetShotEvent(s);
                    if (ev.Faction == SpaceFleetFaction.AlliedAnu) alliedShots++;
                    else hostileShots++;
                }
            }

            Assert.Greater(alliedShots, 0, "Allied ANU ships must turn cleanly and emit real shots.");
            Assert.Greater(hostileShots, 0, "Hostile Archon ships must turn cleanly with 0.72x turn rate and return fire.");
        }

        [Test]
        public void SpaceFleetSim_RegisterAndRevive_ResetTimersAiStateAndRetaliation()
        {
            var engine = new SpaceFleetSimulationEngine(8, 16);
            int ally = engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, CosmicVec3.Zero, CosmicVec3.Forward);
            int hostile = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(500f, 0f, 0f), CosmicVec3.Forward);

            Assert.IsTrue(engine.TryGetAgentSnapshot(ally, out SpaceFleetAgent regSnap));
            Assert.AreEqual(SpaceFlightAiManeuverState.ApproachStraight, regSnap.AiState);
            Assert.AreEqual(0f, regSnap.AiStateTimer, 0.0001f);
            Assert.AreEqual(-1, regSnap.LastAttackerIndex);
            Assert.AreEqual(0f, regSnap.LastAttackerTimer, 0.0001f);

            // Dirty state: retaliation, cooldown, dead flag, and maneuver state
            Assert.IsTrue(engine.DamageAgent(ally, 50f, hostile));
            Assert.IsTrue(engine.DamageAgent(hostile, 99999f, out bool killed));
            Assert.IsTrue(killed);
            engine.SetAgentForward(ally, CosmicVec3.Forward, 4.5f);

            engine.ReviveAllAround(new CosmicVec3(100f, 0f, 100f));

            Assert.AreEqual(1, engine.AliveAlliedCount);
            Assert.AreEqual(1, engine.AliveHostileCount);
            for (int i = 0; i < engine.AgentCount; i++)
            {
                Assert.IsTrue(engine.TryGetAgentSnapshot(i, out SpaceFleetAgent revived));
                Assert.AreEqual(1, revived.Alive);
                Assert.AreEqual(revived.MaxHealth, revived.Health, 0.001f);
                Assert.AreEqual(-1, revived.AssignedTargetIndex);
                Assert.AreEqual(0f, revived.FireCooldown, 0.0001f);
                Assert.AreEqual(SpaceFlightAiManeuverState.ApproachStraight, revived.AiState);
                Assert.AreEqual(0f, revived.AiStateTimer, 0.0001f);
                Assert.AreEqual(-1, revived.LastAttackerIndex);
                Assert.AreEqual(0f, revived.LastAttackerTimer, 0.0001f);
            }
        }

        [Test]
        public void SpaceFleetSim_PreventHostileKillsDuringIntro_FloorsBothFactionsAt25Percent()
        {
            var engine = new SpaceFleetSimulationEngine(8, 32)
            {
                PreventHostileKillsDuringIntro = true
            };

            int ally = engine.RegisterCustomAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.SiegeCruiser, CosmicVec3.Zero, new CosmicVec3(1f, 0f, 0f), 0.25f, 50f, 1f, 2f);
            int hostile = engine.RegisterCustomAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.SiegeCruiser, new CosmicVec3(220f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f), 0.25f, 50f, 1f, 2f);
            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0f);
            engine.SetAgentForward(hostile, new CosmicVec3(-1f, 0f, 0f), 0f);

            int shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(2, shots);

            Assert.IsTrue(engine.TryGetAgentSnapshot(ally, out SpaceFleetAgent allySnap));
            Assert.IsTrue(engine.TryGetAgentSnapshot(hostile, out SpaceFleetAgent hostileSnap));
            Assert.AreEqual(1, allySnap.Alive);
            Assert.AreEqual(1, hostileSnap.Alive);
            Assert.AreEqual(allySnap.MaxHealth * 0.25f, allySnap.Health, 0.01f);
            Assert.AreEqual(hostileSnap.MaxHealth * 0.25f, hostileSnap.Health, 0.01f);
        }

        [Test]
        public void SpaceFleetSim_HostilesPrioritizeMothership_EmitsMothershipShotsWithAttackerIndex()
        {
            var engine = new SpaceFleetSimulationEngine(16, 32)
            {
                HostilesPrioritizeMothership = true,
                MothershipHullRadiusMeters = 175f,
                PreventHostileKillsDuringIntro = true
            };

            engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(350f, 0f, 10f), CosmicVec3.Forward);
            int hostileCruiser = engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.SiegeCruiser, new CosmicVec3(450f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f));
            engine.SetAgentForward(hostileCruiser, new CosmicVec3(-1f, 0f, 0f), 0f);

            int mothershipShots = 0;
            for (int tick = 0; tick < 20; tick++)
            {
                int shots = engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
                for (int s = 0; s < shots; s++)
                {
                    SpaceFleetShotEvent ev = engine.GetShotEvent(s);
                    if (ev.VictimAgentIndex == SpaceFleetSimulationEngine.VictimPlayerMothershipCode)
                    {
                        mothershipShots++;
                        Assert.AreEqual(hostileCruiser, ev.AttackerAgentIndex);
                        Assert.Greater(ev.EndPoint.Magnitude, 80f, "Shot must impact Mothership hull surface.");
                    }
                }
            }

            Assert.Greater(mothershipShots, 0, "Hostiles must prioritize Mothership shots even with allies alive.");
            Assert.AreEqual(1, engine.AliveHostileCount);
            Assert.AreEqual(1, engine.AliveAlliedCount);
        }
    }
}
