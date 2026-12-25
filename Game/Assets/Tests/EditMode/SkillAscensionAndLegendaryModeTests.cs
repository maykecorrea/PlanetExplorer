using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class SkillAscensionAndLegendaryModeTests
    {
        private static CombatUnitState MakeMaxedUnit(string skillId, int jp)
        {
            SkillTreeSystem.EnsureInitialized();
            var node = SkillTreeSystem.GetNode(skillId);
            Assert.IsNotNull(node, $"Missing skill node {skillId}");
            var unit = new CombatUnitState
            {
                UnitId = "hero_test_asc",
                Name = "Valéria",
                Level = 99,
                ActiveJob = node.JobOwner,
                JobPoints = jp,
                IsPlayerTeam = true,
                UnlockedSkillIds = new List<string> { skillId },
                SkillRanks = new List<SkillRankEntry> { new SkillRankEntry { SkillId = skillId, Rank = node.MaxRank } },
                JobProgress = new List<JobProgressEntry> { new JobProgressEntry { Job = node.JobOwner, AvailableJp = jp } }
            };
            return unit;
        }

        [Test]
        public void Ascension_RequiresMaxRank_100kJp_And_25MSovereigns_AndIsIdempotent()
        {
            string sid = ClonePathCatalog.EtePulsoAceleracao;
            var node = SkillTreeSystem.GetNode(sid);
            Assert.IsNotNull(node);

            var unit = MakeMaxedUnit(sid, 120_000);
            unit.SetSkillRank(sid, node.MaxRank - 1);
            var inv = new InventorySystem { Gold = 30_000_000 };

            // Not maxed -> blocked
            Assert.IsFalse(SkillTreeSystem.CanAscendSkill(unit, inv, sid, GameLanguage.BR, out string r1));
            Assert.IsFalse(SkillTreeSystem.TryAscendSkill(unit, inv, sid, GameLanguage.BR, out _));

            // Maxed but low JP -> blocked
            unit.SetSkillRank(sid, node.MaxRank);
            unit.JobPoints = 99_999;
            unit.GetOrCreateJobProgress(node.JobOwner).AvailableJp = 99_999;
            Assert.IsFalse(SkillTreeSystem.CanAscendSkill(unit, inv, sid, GameLanguage.BR, out string r2));
            StringAssert.Contains("JP", r2);

            // Enough JP but low SOB -> blocked
            unit.JobPoints = 120_000;
            unit.GetOrCreateJobProgress(node.JobOwner).AvailableJp = 120_000;
            inv.Gold = 24_999_999;
            Assert.IsFalse(SkillTreeSystem.CanAscendSkill(unit, inv, sid, GameLanguage.BR, out string r3));
            StringAssert.Contains("Soberanos", r3);

            // Exact deduction succeeds
            inv.Gold = 30_000_000;
            Assert.IsTrue(SkillTreeSystem.TryAscendSkill(unit, inv, sid, GameLanguage.BR, out string okMsg));
            Assert.IsTrue(unit.IsSkillTranscended(sid));
            Assert.AreEqual(20_000, unit.JobPoints);
            Assert.AreEqual(20_000, unit.GetOrCreateJobProgress(node.JobOwner).AvailableJp);
            Assert.AreEqual(5_000_000, inv.Gold);
            StringAssert.Contains("Ascendida", okMsg);

            // Idempotent -> cannot ascend twice or double-charge
            Assert.IsFalse(SkillTreeSystem.TryAscendSkill(unit, inv, sid, GameLanguage.BR, out _));
            Assert.AreEqual(20_000, unit.JobPoints);
            Assert.AreEqual(5_000_000, inv.Gold);
        }

        [Test]
        public void Ascension_Multipliers_Cooldown_MpCost_AndJsonRoundTrip_WorkCorrectly()
        {
            string sid = ClonePathCatalog.EteCampoEstase;
            var unit = MakeMaxedUnit(sid, 100_000);
            var inv = new InventorySystem { Gold = 25_000_000 };

            float baseRankMult = SkillTreeSystem.GetRankPowerMultiplier(unit.GetSkillRank(sid));
            Assert.AreEqual(baseRankMult, SkillTreeSystem.GetEffectiveSkillPowerMultiplier(unit, sid), 0.0001f);
            Assert.AreEqual(10f, SkillTreeSystem.GetEffectiveCooldown(unit, sid, 10f), 0.0001f);
            Assert.AreEqual(20, SkillTreeSystem.GetEffectiveMpCost(unit, sid, 20));

            Assert.IsTrue(SkillTreeSystem.TryAscendSkill(unit, inv, sid, GameLanguage.BR, out _));
            Assert.AreEqual(baseRankMult * SkillAscensionConstants.LegendaryPowerMultiplier,
                SkillTreeSystem.GetEffectiveSkillPowerMultiplier(unit, sid), 0.001f);
            Assert.AreEqual(8.2f, SkillTreeSystem.GetEffectiveCooldown(unit, sid, 10f), 0.01f);
            Assert.AreEqual(17, SkillTreeSystem.GetEffectiveMpCost(unit, sid, 20));

            // Backwards-compatible JsonUtility round-trip
            string json = JsonUtility.ToJson(unit);
            var loaded = JsonUtility.FromJson<CombatUnitState>(json);
            Assert.IsNotNull(loaded);
            Assert.IsTrue(loaded.IsSkillTranscended(sid));
        }

        [Test]
        public void LegendaryAscensionCatalog_CoversAllSkillTreeNodes_AndExtendsStages()
        {
            SkillTreeSystem.EnsureInitialized();
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                if (node == null || string.IsNullOrEmpty(node.SkillId)) continue;
                var leg = SkillLegendaryAscensionCatalog.GetProfile(node.SkillId);
                Assert.IsNotNull(leg, $"Missing legendary profile for {node.SkillId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(leg.LegendaryTitlePt), node.SkillId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(leg.ExtraStage1ArtKey), node.SkillId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(leg.ExtraStage2ArtKey), node.SkillId);
            }

            var baseProf = SkillCinematicsAndUxCatalog.GetProfile(ClonePathCatalog.EtePulsoAceleracao);
            Assert.AreEqual(7, baseProf.StageCount, "ClonePath Eterno skill must have 7 bespoke stages");
            var ext = SkillLegendaryAscensionCatalog.BuildExtendedProfile(baseProf);
            Assert.AreEqual(baseProf.StageCount + 2, ext.StageCount, "Legendary extension must add 2 climax/echo stages");
        }

        [Test]
        public void CinematicsCatalog_Has29MasterArtKeys_AndAllExpandedAssetsExist()
        {
            Assert.AreEqual(29, SkillCinematicsAndUxCatalog.MasterArtKeys.Length);
            string stagesDir = Path.Combine(Application.dataPath, "Resources/Textures/VFX/SkillStages");
            foreach (var key in SkillCinematicsAndUxCatalog.MasterArtKeys)
            {
                string file = Path.Combine(stagesDir, key + ".png");
                Assert.IsTrue(File.Exists(file), $"Missing stage texture file: {file}");
            }

            string crownPath = Path.Combine(Application.dataPath, "Resources/Textures/UI/SkillTree/icon_skill_ascension_crown.png");
            Assert.IsTrue(File.Exists(crownPath), $"Missing ascension crown PNG: {crownPath}");
        }

        [Test]
        public void Expanded50Profiles_AllHaveAtLeast6Stages_AndNoGenericCelestialFallback()
        {
            string[] sampleIds =
            {
                "suc_magnet_barricade", "alq_cryo_catalyst", "van_aegis_fortress", "ati_orbital_rail_prism",
                "saq_mirage_feint", "arc_antimatter_collapse", "psi_astral_singularity", "cro_gravity_inversion",
                "ter_zero_g_crystal_bloom", "lan_hypervelocity_lance", "emi_sovereign_aegis", "esp_wormhole_ambush",
                "ora_chrono_rewind_strike", "sin_celestial_choir", "tec_prism_pirouette", "hol_prism_refraction",
                "cav_singularity_fold", "nuc_antimatter_orbit", "leg_pal_seraph_ascension", "leg_mus_rail_prism",
                "leg_beo_void_verdict", "leg_rei_magma_ascent", "leg_mel_gravity_crush", "leg_cld_portal_finisher",
                "leg_gem_antimatter_twin", "leg_bal_sky_broadside"
            };
            foreach (var id in sampleIds)
            {
                Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(id), $"Missing explicit profile for {id}");
                var prof = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.GreaterOrEqual(prof.StageCount, 6, $"{id} must have >= 6 bespoke stages");
                Assert.AreNotEqual("stage_weather_celestial_rays", prof.Environment.SkyVeilArtKey,
                    $"{id} must not use generic stage_weather_celestial_rays fallback");
            }
        }

        [Test]
        public void SkillStageBanner_StaysBelowCombatTargetHeader_AndUsesCompactTopWhenHidden()
        {
            float hiddenBottom = PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.ComputeHeaderBottomReferenceY(
                isVisible: false, isBoss: false, hasCastBar: false, debuffCount: 0, hasStatusSummary: false);
            Assert.AreEqual(0f, hiddenBottom, 0.01f);
            Assert.AreEqual(18f, PlanetDiscover.Presentation.UI.SkillStageLegendaryHudOverlay.ComputeBannerTopPx(false, hiddenBottom), 0.01f);

            float normalBottom = PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.ComputeHeaderBottomReferenceY(
                isVisible: true, isBoss: false, hasCastBar: false, debuffCount: 0, hasStatusSummary: false);
            Assert.GreaterOrEqual(normalBottom, 87f);
            float normalBannerTop = PlanetDiscover.Presentation.UI.SkillStageLegendaryHudOverlay.ComputeBannerTopPx(true, normalBottom);
            Assert.GreaterOrEqual(normalBannerTop, normalBottom + 8f);
            Assert.GreaterOrEqual(normalBannerTop, 92f);

            float bossBottom = PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.ComputeHeaderBottomReferenceY(
                isVisible: true, isBoss: true, hasCastBar: true, debuffCount: 3, hasStatusSummary: true);
            Assert.Greater(bossBottom, normalBottom);
            float bossBannerTop = PlanetDiscover.Presentation.UI.SkillStageLegendaryHudOverlay.ComputeBannerTopPx(true, bossBottom);
            Assert.GreaterOrEqual(bossBannerTop, bossBottom + 8f);
        }
    }
}
