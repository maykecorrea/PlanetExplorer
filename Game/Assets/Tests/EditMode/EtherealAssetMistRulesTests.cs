using NUnit.Framework;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EtherealAssetMistRulesTests
    {
        [Test]
        public void All8Themes_StaySoftTranslucentAndWithinLightweightParticleBudgets()
        {
            var themes = new[]
            {
                EtherealMistTheme.CrimsonMonolith,
                EtherealMistTheme.MonolithSanctuary,
                EtherealMistTheme.CrystalDestiny,
                EtherealMistTheme.CosmicPortal,
                EtherealMistTheme.AncientPillar,
                EtherealMistTheme.EmeraldGrove,
                EtherealMistTheme.SolarGoldRelic,
                EtherealMistTheme.TemporalAmethyst
            };

            foreach (var theme in themes)
            {
                var p = EtherealAssetMistRules.ResolvePalette(theme);
                Assert.AreEqual(theme, p.Theme);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.LabelPt));

                // Névoas SEMPRE sedosas e translúcidas (nunca bloco opaco cobrindo o asset 3D!)
                Assert.LessOrEqual(p.PrimaryMistAlpha, EtherealAssetMistRules.MaxSoftMistAlpha);
                Assert.GreaterOrEqual(p.PrimaryMistAlpha, 0.10f);
                Assert.LessOrEqual(p.SecondaryMistAlpha, EtherealAssetMistRules.MaxSoftSecondaryAlpha);
                Assert.GreaterOrEqual(p.SecondaryMistAlpha, 0.08f);

                // Movimento lento, calmo e halo amplo ao redor do monumento
                Assert.GreaterOrEqual(p.HaloRadiusMultiplier, 1.80f);
                Assert.LessOrEqual(p.MistDriftSpeed, 0.45f);
                Assert.LessOrEqual(p.MaxMistParticles, 36);
                Assert.LessOrEqual(p.MaxFloatingPetals, 48);
                Assert.GreaterOrEqual(p.CullDistanceMeters, 30f);
            }
        }

        [Test]
        public void CrimsonMonolithPalette_BalancesWarmRoseMistWithCoolLavenderWashAndCoralPetals()
        {
            var p = EtherealAssetMistRules.ResolvePalette(EtherealMistTheme.CrimsonMonolith);
            Assert.Greater(p.PrimaryMistR, p.PrimaryMistB, "Névoa primária deve puxar para rosa-carmesim macio.");
            Assert.Greater(p.SecondaryMistB, p.SecondaryMistR, "Névoa secundária deve criar contraponto azul-lavanda suave.");
            Assert.Greater(p.PetalR, 0.90f);
            Assert.Greater(p.PetalG, 0.45f);
        }

        [Test]
        public void CreateHarmonizedPalette_SoftensHarshNeonIntoPastelMistAndComplementaryWash()
        {
            // Cor neon pura vermelha -> deve sair suavizada em pastel (G e B elevados) + névoa secundária fria!
            var warm = EtherealAssetMistRules.CreateHarmonizedPalette(1f, 0f, 0f);
            Assert.Greater(warm.PrimaryMistG, 0.35f, "Cores neon devem ser suavizadas em pastel macio.");
            Assert.Greater(warm.SecondaryMistB, warm.SecondaryMistR);
            Assert.LessOrEqual(warm.PrimaryMistAlpha, EtherealAssetMistRules.MaxSoftMistAlpha);

            // Cor neon azul pura -> deve ganhar contraponto quente suave na névoa secundária
            var cool = EtherealAssetMistRules.CreateHarmonizedPalette(0f, 0.2f, 1f);
            Assert.Greater(cool.PrimaryMistR, 0.35f);
            Assert.Greater(cool.SecondaryMistR, 0.70f);
        }

        [Test]
        public void IsAssetCompatible_AcceptsMonumentsAndRejectsGenericTerrainOrUi()
        {
            Assert.IsTrue(EtherealAssetMistRules.IsAssetCompatible("PD_CheckpointMonolith"));
            Assert.IsTrue(EtherealAssetMistRules.IsAssetCompatible("LifeCrystalAltar"));
            Assert.IsTrue(EtherealAssetMistRules.IsAssetCompatible("door_cosmic_portal_arch"));
            Assert.IsTrue(EtherealAssetMistRules.IsAssetCompatible("ART_vm_gate_lock_serpent"));
            Assert.IsTrue(EtherealAssetMistRules.IsAssetCompatible("SanctuaryPillar_01"));

            Assert.IsFalse(EtherealAssetMistRules.IsAssetCompatible("CavernFloorTile_04"));
            Assert.IsFalse(EtherealAssetMistRules.IsAssetCompatible("GrassCluster_Red"));
            Assert.IsFalse(EtherealAssetMistRules.IsAssetCompatible("WoodenCrate_02"));
            Assert.IsFalse(EtherealAssetMistRules.IsAssetCompatible("UI_ModalFrame"));
            Assert.IsFalse(EtherealAssetMistRules.IsAssetCompatible("GateArch_FloorCollider"));
        }
    }
}
