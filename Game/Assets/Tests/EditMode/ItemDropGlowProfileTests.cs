using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes puros Core/EditMode do perfil radiante de brilho de itens dropados no chao
    /// (<see cref="ItemDropGlowProfile"/> / <see cref="ItemDropGlowRules"/>) e travas
    /// estruturais garantindo que <c>WorldLootDrop3D</c> e <c>WorldGroundDropPickup3D</c>
    /// usem as 5 camadas luminosas sem hardcodes fracos.
    /// </summary>
    public sealed class ItemDropGlowProfileTests
    {
        private const string WorldLootDropPath = "Game/Assets/Scripts/Presentation/World/WorldLootDrop3D.cs";
        private const string GroundDropsControllerPath = "Game/Assets/Scripts/Presentation/WorldGroundDroppedItemsController.cs";

        private static readonly EquipmentRarityTier[] OrderedTiers =
        {
            EquipmentRarityTier.Normal,
            EquipmentRarityTier.Rare,
            EquipmentRarityTier.Epic,
            EquipmentRarityTier.Legendary,
            EquipmentRarityTier.UltraLegendary,
            EquipmentRarityTier.Unique,
            EquipmentRarityTier.BossUnique
        };

        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Nao foi possivel localizar a raiz do repositorio.");
            return null;
        }

        private static string Read(string relPath)
            => File.ReadAllText(Path.Combine(FindRepoRoot(), relPath));

        private static string StripCommentsPreservingStrings(string src)
        {
            return Regex.Replace(
                src,
                @"@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""|//[^\r\n]*|/\*[\s\S]*?\*/",
                match => match.Value.StartsWith("/", StringComparison.Ordinal) ? string.Empty : match.Value);
        }

        private static string ExtractBraceBody(string src, string signature)
        {
            int start = src.IndexOf(signature, StringComparison.Ordinal);
            Assert.Greater(start, -1, $"Assinatura nao encontrada: {signature}");
            int braceOpen = src.IndexOf('{', start);
            Assert.Greater(braceOpen, -1, $"Chave de abertura nao encontrada para: {signature}");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            for (int i = braceOpen; i < src.Length; i++)
            {
                char ch = src[i];
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"')
                        {
                            if (i + 1 < src.Length && src[i + 1] == '"') i++;
                            else { inString = false; inVerbatim = false; }
                        }
                    }
                    else if (ch == '\\')
                    {
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = i > 0 && src[i - 1] == '@';
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return src.Substring(braceOpen, i - braceOpen + 1);
                }
            }

            Assert.Fail($"Chaves desbalanceadas para: {signature}");
            return string.Empty;
        }

        private static void AssertProfilesEqual(ItemDropGlowProfile expected, ItemDropGlowProfile actual, string label)
        {
            Assert.AreEqual(expected.GroundHaloDiameterMeters, actual.GroundHaloDiameterMeters, 1e-5f, $"{label}: GroundHaloDiameterMeters");
            Assert.AreEqual(expected.GroundHaloIntensity, actual.GroundHaloIntensity, 1e-5f, $"{label}: GroundHaloIntensity");
            Assert.AreEqual(expected.InnerVeilRadiusMeters, actual.InnerVeilRadiusMeters, 1e-5f, $"{label}: InnerVeilRadiusMeters");
            Assert.AreEqual(expected.InnerVeilHeightMeters, actual.InnerVeilHeightMeters, 1e-5f, $"{label}: InnerVeilHeightMeters");
            Assert.AreEqual(expected.InnerVeilIntensity, actual.InnerVeilIntensity, 1e-5f, $"{label}: InnerVeilIntensity");
            Assert.AreEqual(expected.OuterVeilRadiusMultiplier, actual.OuterVeilRadiusMultiplier, 1e-5f, $"{label}: OuterVeilRadiusMultiplier");
            Assert.AreEqual(expected.OuterVeilHeightMultiplier, actual.OuterVeilHeightMultiplier, 1e-5f, $"{label}: OuterVeilHeightMultiplier");
            Assert.AreEqual(expected.OuterVeilIntensity, actual.OuterVeilIntensity, 1e-5f, $"{label}: OuterVeilIntensity");
            Assert.AreEqual(expected.SparkSizeMinMeters, actual.SparkSizeMinMeters, 1e-5f, $"{label}: SparkSizeMinMeters");
            Assert.AreEqual(expected.SparkSizeMaxMeters, actual.SparkSizeMaxMeters, 1e-5f, $"{label}: SparkSizeMaxMeters");
            Assert.AreEqual(expected.SparkRiseSpeedMin, actual.SparkRiseSpeedMin, 1e-5f, $"{label}: SparkRiseSpeedMin");
            Assert.AreEqual(expected.SparkRiseSpeedMax, actual.SparkRiseSpeedMax, 1e-5f, $"{label}: SparkRiseSpeedMax");
            Assert.AreEqual(expected.SparkLifetimeMin, actual.SparkLifetimeMin, 1e-5f, $"{label}: SparkLifetimeMin");
            Assert.AreEqual(expected.SparkLifetimeMax, actual.SparkLifetimeMax, 1e-5f, $"{label}: SparkLifetimeMax");
            Assert.AreEqual(expected.SparkEmissionRate, actual.SparkEmissionRate, 1e-5f, $"{label}: SparkEmissionRate");
            Assert.AreEqual(expected.SparkMaxParticles, actual.SparkMaxParticles, $"{label}: SparkMaxParticles");
            Assert.AreEqual(expected.SparkShaderIntensity, actual.SparkShaderIntensity, 1e-5f, $"{label}: SparkShaderIntensity");
            Assert.AreEqual(expected.LightIntensity, actual.LightIntensity, 1e-5f, $"{label}: LightIntensity");
            Assert.AreEqual(expected.LightRangeMeters, actual.LightRangeMeters, 1e-5f, $"{label}: LightRangeMeters");
            Assert.AreEqual(expected.LightHeightMeters, actual.LightHeightMeters, 1e-5f, $"{label}: LightHeightMeters");
            Assert.AreEqual(expected.CoreColorBoost, actual.CoreColorBoost, 1e-5f, $"{label}: CoreColorBoost");
            Assert.AreEqual(expected.MainColorBoost, actual.MainColorBoost, 1e-5f, $"{label}: MainColorBoost");
            Assert.AreEqual(expected.RimColorBoost, actual.RimColorBoost, 1e-5f, $"{label}: RimColorBoost");
        }

        [Test]
        public void AllRarityTiers_ScaleMonotonically_WithStrongMinimumVisibilityFloors()
        {
            ItemDropGlowProfile normal = ItemDropGlowRules.Resolve(EquipmentRarityTier.Normal);
            Assert.GreaterOrEqual(normal.GroundHaloDiameterMeters, 1.40f, "Normal halo diameter floor.");
            Assert.GreaterOrEqual(normal.InnerVeilHeightMeters, 1.80f, "Normal inner veil height floor.");
            Assert.GreaterOrEqual(normal.InnerVeilIntensity, 0.70f, "Normal inner veil intensity floor.");
            Assert.GreaterOrEqual(normal.OuterVeilIntensity, 0.40f, "Normal outer veil intensity floor.");
            Assert.GreaterOrEqual(normal.SparkSizeMinMeters, 0.13f, "Normal spark min size floor.");
            Assert.GreaterOrEqual(normal.SparkEmissionRate, 12f, "Normal spark emission rate floor.");
            Assert.GreaterOrEqual(normal.LightIntensity, 1.20f, "Normal light intensity floor.");
            Assert.GreaterOrEqual(normal.LightRangeMeters, 3.00f, "Normal light range floor.");
            Assert.GreaterOrEqual(normal.CoreColorBoost, 1.30f, "Normal HDR core color boost floor.");

            for (int i = 0; i < OrderedTiers.Length; i++)
            {
                EquipmentRarityTier tier = OrderedTiers[i];
                ItemDropGlowProfile curr = ItemDropGlowRules.Resolve(tier);

                Assert.Greater(curr.OuterVeilRadiusMultiplier, 1.0f, $"{tier}: OuterVeilRadiusMultiplier must exceed 1.");
                Assert.Greater(curr.OuterVeilHeightMultiplier, 1.0f, $"{tier}: OuterVeilHeightMultiplier must exceed 1.");
                Assert.Greater(curr.SparkSizeMaxMeters, curr.SparkSizeMinMeters, $"{tier}: SparkSizeMax > Min.");
                Assert.Greater(curr.SparkRiseSpeedMax, curr.SparkRiseSpeedMin, $"{tier}: SparkRiseSpeedMax > Min.");
                Assert.Greater(curr.SparkLifetimeMax, curr.SparkLifetimeMin, $"{tier}: SparkLifetimeMax > Min.");

                if (i == 0) continue;

                EquipmentRarityTier prevTier = OrderedTiers[i - 1];
                ItemDropGlowProfile prev = ItemDropGlowRules.Resolve(prevTier);
                string pair = $"{prevTier} -> {tier}";

                Assert.Less(prev.GroundHaloDiameterMeters, curr.GroundHaloDiameterMeters, $"{pair}: GroundHaloDiameterMeters");
                Assert.Less(prev.GroundHaloIntensity, curr.GroundHaloIntensity, $"{pair}: GroundHaloIntensity");
                Assert.Less(prev.InnerVeilRadiusMeters, curr.InnerVeilRadiusMeters, $"{pair}: InnerVeilRadiusMeters");
                Assert.Less(prev.InnerVeilHeightMeters, curr.InnerVeilHeightMeters, $"{pair}: InnerVeilHeightMeters");
                Assert.Less(prev.InnerVeilIntensity, curr.InnerVeilIntensity, $"{pair}: InnerVeilIntensity");
                Assert.Less(prev.OuterVeilIntensity, curr.OuterVeilIntensity, $"{pair}: OuterVeilIntensity");
                Assert.Less(prev.SparkSizeMinMeters, curr.SparkSizeMinMeters, $"{pair}: SparkSizeMinMeters");
                Assert.Less(prev.SparkSizeMaxMeters, curr.SparkSizeMaxMeters, $"{pair}: SparkSizeMaxMeters");
                Assert.Less(prev.SparkRiseSpeedMin, curr.SparkRiseSpeedMin, $"{pair}: SparkRiseSpeedMin");
                Assert.Less(prev.SparkRiseSpeedMax, curr.SparkRiseSpeedMax, $"{pair}: SparkRiseSpeedMax");
                Assert.Less(prev.SparkLifetimeMin, curr.SparkLifetimeMin, $"{pair}: SparkLifetimeMin");
                Assert.Less(prev.SparkLifetimeMax, curr.SparkLifetimeMax, $"{pair}: SparkLifetimeMax");
                Assert.Less(prev.SparkEmissionRate, curr.SparkEmissionRate, $"{pair}: SparkEmissionRate");
                Assert.Less(prev.SparkMaxParticles, curr.SparkMaxParticles, $"{pair}: SparkMaxParticles");
                Assert.Less(prev.SparkShaderIntensity, curr.SparkShaderIntensity, $"{pair}: SparkShaderIntensity");
                Assert.Less(prev.LightIntensity, curr.LightIntensity, $"{pair}: LightIntensity");
                Assert.Less(prev.LightRangeMeters, curr.LightRangeMeters, $"{pair}: LightRangeMeters");
                Assert.Less(prev.LightHeightMeters, curr.LightHeightMeters, $"{pair}: LightHeightMeters");
                Assert.Less(prev.CoreColorBoost, curr.CoreColorBoost, $"{pair}: CoreColorBoost");
                Assert.Less(prev.MainColorBoost, curr.MainColorBoost, $"{pair}: MainColorBoost");
                Assert.Less(prev.RimColorBoost, curr.RimColorBoost, $"{pair}: RimColorBoost");
            }
        }

        [Test]
        public void HistoricalAndBossExclusiveItems_ReceivePeakGlowProfile()
        {
            ItemDropGlowProfile peak = ItemDropGlowRules.Resolve(EquipmentRarityTier.BossUnique);

            ItemDefinition historical = ItemCatalog.Get("relic_cristal_genese_viva")
                ?? new ItemDefinition { Id = "test_historical_relic", IsStoryBound = true };
            Assert.IsTrue(historical.IsHistorical, "Item historico precisa ter IsHistorical == true.");
            ItemDropGlowProfile historicalProfile = ItemDropGlowRules.ResolveForItem(EquipmentRarityTier.Normal, historical);
            AssertProfilesEqual(peak, historicalProfile, "HistoricalItem");

            ItemDefinition bossExclusive = ItemCatalog.All.FirstOrDefault(d => d != null && BossUniqueItemRules.IsBossExclusive(d))
                ?? new ItemDefinition
                {
                    Id = "test_boss_unique",
                    IsBossExclusive = true,
                    RarityTier = EquipmentRarityTier.BossUnique
                };
            Assert.IsTrue(
                BossUniqueItemRules.IsBossExclusive(bossExclusive) || bossExclusive.RarityTier == EquipmentRarityTier.BossUnique,
                "Item exclusivo de chefe precisa ser reconhecido por BossUniqueItemRules ou ter tier BossUnique.");
            ItemDropGlowProfile bossProfile = ItemDropGlowRules.ResolveForItem(EquipmentRarityTier.Normal, bossExclusive);
            AssertProfilesEqual(peak, bossProfile, "BossExclusiveItem");

            AssertProfilesEqual(peak, ItemDropGlowRules.Resolve(EquipmentRarityTier.Normal, isHistorical: true), "FlagHistorical");
            AssertProfilesEqual(peak, ItemDropGlowRules.Resolve(EquipmentRarityTier.Normal, isBossExclusive: true), "FlagBossExclusive");
        }

        [Test]
        public void EffectiveGeometryHelpers_ExpandForLargeWeaponsWithoutShrinkingSmallItems()
        {
            foreach (EquipmentRarityTier tier in OrderedTiers)
            {
                ItemDropGlowProfile profile = ItemDropGlowRules.Resolve(tier);

                float smallHalo = ItemDropGlowRules.ComputeEffectiveGroundHaloDiameter(profile, 0.2f);
                float smallVeil = ItemDropGlowRules.ComputeEffectiveInnerVeilRadius(profile, 0.2f);
                Assert.AreEqual(profile.GroundHaloDiameterMeters, smallHalo, 1e-5f, $"{tier}: small item halo must not shrink.");
                Assert.AreEqual(profile.InnerVeilRadiusMeters, smallVeil, 1e-5f, $"{tier}: small item veil must not shrink.");

                float largeHalo = ItemDropGlowRules.ComputeEffectiveGroundHaloDiameter(profile, 1.2f);
                float largeVeil = ItemDropGlowRules.ComputeEffectiveInnerVeilRadius(profile, 1.2f);
                float expectedHalo = Math.Max(profile.GroundHaloDiameterMeters, 1.2f * ItemDropGlowRules.GroundHaloExtentMultiplier);
                float expectedVeil = Math.Max(profile.InnerVeilRadiusMeters, 1.2f * ItemDropGlowRules.InnerVeilExtentMultiplier);

                Assert.AreEqual(expectedHalo, largeHalo, 1e-5f, $"{tier}: large weapon halo diameter.");
                Assert.AreEqual(expectedVeil, largeVeil, 1e-5f, $"{tier}: large weapon inner veil radius.");
                Assert.Greater(largeHalo, profile.GroundHaloDiameterMeters, $"{tier}: 1.2m weapon should expand halo.");
                Assert.Greater(largeVeil, profile.InnerVeilRadiusMeters, $"{tier}: 1.2m weapon should expand inner veil.");
            }
        }

        [Test]
        public void WorldLootDrop3D_And_WorldGroundDropPickup3D_UseRadiantItemGlow_WithoutWeakHardcodes()
        {
            string lootSrc = StripCommentsPreservingStrings(Read(WorldLootDropPath));
            string groundControllerSrc = StripCommentsPreservingStrings(Read(GroundDropsControllerPath));
            string groundPickupSrc = ExtractBraceBody(groundControllerSrc, "public sealed class WorldGroundDropPickup3D");

            // Ambos usam ItemDropGlowRules.ResolveForItem e CreateItemRarityAuraMaterial
            StringAssert.Contains("ItemDropGlowRules.ResolveForItem", lootSrc, "WorldLootDrop3D deve usar ItemDropGlowRules.ResolveForItem.");
            StringAssert.Contains("CreateItemRarityAuraMaterial", lootSrc, "WorldLootDrop3D deve usar CreateItemRarityAuraMaterial.");
            StringAssert.Contains("ItemDropGlowRules.ResolveForItem", groundPickupSrc, "WorldGroundDropPickup3D deve usar ItemDropGlowRules.ResolveForItem.");
            StringAssert.Contains("CreateItemRarityAuraMaterial", groundPickupSrc, "WorldGroundDropPickup3D deve usar CreateItemRarityAuraMaterial.");

            // WorldLootDrop3D: 5 camadas, propriedade, sem hardcodes fracos
            string[] lootLayers =
            {
                "\"LootGroundRing\"",
                "\"LootRarityAuraVeil\"",
                "\"LootRarityOuterAura\"",
                "\"LootRaritySoftMotes\"",
                "\"LootGlowLight\""
            };
            foreach (string layer in lootLayers)
                StringAssert.Contains(layer, lootSrc, $"WorldLootDrop3D deve criar camada {layer}.");

            StringAssert.Contains("HasItemRadiantGlow", lootSrc, "WorldLootDrop3D deve definir HasItemRadiantGlow.");
            StringAssert.DoesNotContain("0.84f * pulse", lootSrc, "WorldLootDrop3D nao deve manter 0.84f * pulse.");
            Assert.IsFalse(
                Regex.IsMatch(lootSrc, @"if\s*\(\s*intensity\s*>=\s*0\.60f\s*\)"),
                "WorldLootDrop3D nao deve limitar criacao de luz com 'if (intensity >= 0.60f)'.");

            string lootUpdateBody = ExtractBraceBody(lootSrc, "private void Update()");
            Assert.IsFalse(
                Regex.IsMatch(lootUpdateBody, @"(?:_glowLight\.intensity|baseInt)\s*=\s*[^;]*\b0\.92f\b"),
                "WorldLootDrop3D.Update nao deve usar 0.92f hardcoded em _glowLight.intensity.");

            string lootDestroyBody = ExtractBraceBody(lootSrc, "private void OnDestroy()");
            StringAssert.Contains("_ownedBeamMat", lootDestroyBody, "WorldLootDrop3D.OnDestroy deve destruir _ownedBeamMat.");
            StringAssert.Contains("_ownedOuterAuraMat", lootDestroyBody, "WorldLootDrop3D.OnDestroy deve destruir _ownedOuterAuraMat.");

            string lootCollectBody = ExtractBraceBody(lootSrc, "public void BeginCollectFlight(");
            Assert.IsTrue(
                Regex.IsMatch(lootCollectBody, @"_beamGo\s*\.SetActive\(\s*false\s*\)"),
                "WorldLootDrop3D.BeginCollectFlight deve desativar _beamGo.");
            Assert.IsTrue(
                Regex.IsMatch(lootCollectBody, @"_outerAuraGo\s*\.SetActive\(\s*false\s*\)"),
                "WorldLootDrop3D.BeginCollectFlight deve desativar _outerAuraGo.");

            // WorldGroundDropPickup3D: 5 camadas, propriedade, sem hardcodes fracos
            string[] groundLayers =
            {
                "\"GroundDropRarityRing\"",
                "\"GroundDropRarityAuraVeil\"",
                "\"GroundDropRarityOuterAura\"",
                "\"GroundDropRaritySoftMotes\"",
                "\"GroundDropGlowLight\""
            };
            foreach (string layer in groundLayers)
                StringAssert.Contains(layer, groundPickupSrc, $"WorldGroundDropPickup3D deve criar camada {layer}.");

            StringAssert.Contains("HasRadiantGlow", groundPickupSrc, "WorldGroundDropPickup3D deve definir HasRadiantGlow.");
            StringAssert.DoesNotContain("CreatePrimitive(PrimitiveType.Quad)", groundPickupSrc, "WorldGroundDropPickup3D nao deve usar CreatePrimitive(PrimitiveType.Quad).");
            Assert.IsFalse(
                Regex.IsMatch(groundPickupSrc, @"if\s*\(\s*intensity\s*>=\s*0\.60f\s*\)"),
                "WorldGroundDropPickup3D nao deve limitar criacao de luz com 'if (intensity >= 0.60f)'.");

            string groundUpdateBody = ExtractBraceBody(groundPickupSrc, "private void Update()");
            Assert.IsFalse(
                Regex.IsMatch(groundUpdateBody, @"_glowLight\.intensity\s*=\s*[^;]*\b0\.95f\b"),
                "WorldGroundDropPickup3D.Update nao deve usar 0.95f hardcoded em _glowLight.intensity.");

            string groundDestroyBody = ExtractBraceBody(groundPickupSrc, "private void OnDestroy()");
            StringAssert.Contains("_ownedBeamMat", groundDestroyBody, "WorldGroundDropPickup3D.OnDestroy deve destruir _ownedBeamMat.");
            StringAssert.Contains("_ownedOuterAuraMat", groundDestroyBody, "WorldGroundDropPickup3D.OnDestroy deve destruir _ownedOuterAuraMat.");

            string groundCollectBody = ExtractBraceBody(groundPickupSrc, "public void BeginCollectFlight(");
            Assert.IsTrue(
                Regex.IsMatch(groundCollectBody, @"_beamGo\s*\.SetActive\(\s*false\s*\)"),
                "WorldGroundDropPickup3D.BeginCollectFlight deve desativar _beamGo.");
            Assert.IsTrue(
                Regex.IsMatch(groundCollectBody, @"_outerAuraGo\s*\.SetActive\(\s*false\s*\)"),
                "WorldGroundDropPickup3D.BeginCollectFlight deve desativar _outerAuraGo.");
        }
    }
}
