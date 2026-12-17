using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoHubTests
    {
        [Test]
        public void OrbitalMacroSlots_MatchExact5UserAssetsAnd28Instances()
        {
            var slots = AureaNexoWorldData.GetOrbitalMacroAssetSlots();
            Assert.AreEqual(28, slots.Count, "Vista Cósmica deve conter exatamente 28 instâncias Macro (1+1+6+8+12).");

            Assert.AreEqual(1, slots.Count(s => s.AssetFileName == "building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire"));
            Assert.AreEqual(1, slots.Count(s => s.AssetFileName == "building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome"));
            Assert.AreEqual(6, slots.Count(s => s.AssetFileName == "building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof"));
            Assert.AreEqual(8, slots.Count(s => s.AssetFileName == "prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire"));
            Assert.AreEqual(12, slots.Count(s => s.AssetFileName == "vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters"));

            foreach (var s in slots)
                Assert.IsNotNull(Resources.Load<GameObject>(s.ResourcePath), $"Macro FBX real faltando em Resources: {s.ResourcePath}");
        }

        [Test]
        public void CityDropInSlots_CoverAllCategories_UniqueIds_AndAllRealModelsExist()
        {
            var slots = AureaNexoWorldData.GetCityAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 180, "A Capital Circular Estelar deve conter todos os prédios, entradas, casas, arquitetura, naves, veículos, NPCs, props e fauna.");

            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.ResourcePath) ?? Resources.Load<GameObject>(s.FlatFallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.ResourcePath}");
            }

            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Building), 35);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Architecture), 50);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Ship), 5);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Vehicle), 7);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Tech), 18);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Npc), 14);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Fauna), 16);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Prop), 55);
            Assert.GreaterOrEqual(slots.Count(s => s.IsInteractable), 35);
            Assert.GreaterOrEqual(slots.Count(s => s.SlotId.StartsWith("Door_") && s.IsInteractable), 14,
                "Todos os prédios funcionais e píeres devem possuir entradas 3D interativas dedicadas [F].");
        }

        [Test]
        public void WalkableFloor_ConnectsCentralPlazaSmoothlyToAllFourCardinalDistricts()
        {
            // Spawn na Praça Central
            float ySpawn = AureaNexoWorldData.SampleWalkableFloorY(AureaNexoWorldData.DefaultSpawnX, AureaNexoWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn);
            Assert.AreEqual(0f, ySpawn, 0.01f);

            // Caminho contínuo Norte (Praça -> Ponte -> Rampa -> Cidadela +4.5m)
            for (float z = 12f; z <= 104f; z += 4f)
            {
                AureaNexoWorldData.SampleWalkableFloorY(0f, z, out bool ok);
                Assert.IsTrue(ok, $"Caminho Norte interrompido em z={z}");
            }
            Assert.AreEqual(4.5f, AureaNexoWorldData.SampleWalkableFloorY(0f, 100f, out _), 0.05f);

            // Caminho contínuo Leste (Docas +1.5m), Oeste (Liceu +2.5m), Sul (Contratos +2.5m)
            for (float x = 12f; x <= 176f; x += 4f)
                Assert.IsTrue(AureaNexoWorldData.SampleWalkableFloorY(x, 0f, out bool okE) >= 0f && okE, $"Caminho Leste interrompido em x={x}");
            for (float x = -12f; x >= -166f; x -= 4f)
            {
                if (Mathf.Abs(x - (-118f)) < 7.5f) continue; // plinto central da Esfera Celeste
                AureaNexoWorldData.SampleWalkableFloorY(x, 0f, out bool okW);
                Assert.IsTrue(okW, $"Caminho Oeste interrompido em x={x}");
            }
            for (float z = -12f; z >= -112f; z -= 4f)
            {
                AureaNexoWorldData.SampleWalkableFloorY(0f, z, out bool okS);
                Assert.IsTrue(okS, $"Caminho Sul interrompido em z={z}");
            }
        }

        [Test]
        public void WalkableFloor_ConnectsAllFourDiagonalStarDistrictsAndOuterCircularPromenade()
        {
            // 4 Avenidas Radiais Diagonais da Estrela (NE 45°, NW 135°, SW 225°, SE 315°)
            float[] diagAngles = { 45f, 135f, 225f, 315f };
            foreach (float deg in diagAngles)
            {
                float rad = deg * Mathf.Deg2Rad;
                for (float r = 14f; r <= 172f; r += 6f)
                {
                    float x = r * Mathf.Cos(rad);
                    float z = r * Mathf.Sin(rad);
                    float y = AureaNexoWorldData.SampleWalkableFloorY(x, z, out bool ok);
                    Assert.IsTrue(ok, $"Avenida Estelar {deg}° interrompida em r={r}");
                    Assert.GreaterOrEqual(y, 0f);
                }
            }

            // Grande Avenida Circular Externa (R = 172m, fora das aberturas dos píeres Leste e Observatório Oeste)
            for (int deg = 20; deg <= 165; deg += 15)
            {
                float rad = deg * Mathf.Deg2Rad;
                AureaNexoWorldData.SampleWalkableFloorY(172f * Mathf.Cos(rad), 172f * Mathf.Sin(rad), out bool okN);
                Assert.IsTrue(okN, $"Avenida Circular Norte interrompida em {deg}°");
                AureaNexoWorldData.SampleWalkableFloorY(172f * Mathf.Cos(-rad), 172f * Mathf.Sin(-rad), out bool okS);
                Assert.IsTrue(okS, $"Avenida Circular Sul interrompida em -{deg}°");
            }

            // Classificação correta dos 4 novos distritos estelares diagonais
            Assert.AreEqual(AureaNexoDistrict.BancoCofreQuantico, AureaNexoWorldData.ClassifyDistrict(83.4f, 83.4f));
            Assert.AreEqual(AureaNexoDistrict.BoticaReliquiasCosmicas, AureaNexoWorldData.ClassifyDistrict(-83.4f, 83.4f));
            Assert.AreEqual(AureaNexoDistrict.TavernaTermasImperiais, AureaNexoWorldData.ClassifyDistrict(-83.4f, -83.4f));
            Assert.AreEqual(AureaNexoDistrict.ForjaEstaleiroAether, AureaNexoWorldData.ClassifyDistrict(83.4f, -83.4f));
        }

        [Test]
        public void HubServices_BankApothecaryAndContracts_UseValidCatalogItems()
        {
            var bankRates = AureaNexoHubRules.BuildQuantumBankRates();
            Assert.AreEqual(4, bankRates.Count);
            foreach (var r in bankRates)
            {
                Assert.Greater(r.BundleAmount, 0);
                Assert.Greater(r.SellToBankSob, 0);
                Assert.Greater(r.BuyFromBankSob, r.SellToBankSob);
            }

            var apoth = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            Assert.GreaterOrEqual(apoth.Count, 8);
            foreach (var offer in apoth)
            {
                Assert.IsNotNull(ItemCatalog.Get(offer.ItemId), $"Item da Botica ausente no ItemCatalog: {offer.ItemId}");
                Assert.Greater(offer.PriceSob, 0);
            }

            var contracts = AureaNexoHubRules.BuildDefaultContracts();
            Assert.GreaterOrEqual(contracts.Count, 6);
        }

        [Test]
        public void SpaceFlightPhysics_ExposesAureaNexoOrbitalHubWithoutBreaking27BodiesCount()
        {
            var galaxy = new StarGalaxySystem(7742);
            var world = new SpaceFlightPhysicsWorld(galaxy, 7742);

            Assert.AreEqual(27, world.Bodies.Count, "Contagem canônica de 27 corpos planetários/estelar preservada.");
            Assert.GreaterOrEqual(world.OrbitalHubs.Count, 2, "Hubs orbitais incluem Planeta Confederado Galáctico (Áurea-Nexo) e a Nave-Mãe Planetária (Base Central).");
            var hub = world.GetBody(AureaNexoWorldData.HubBodyId);
            Assert.IsNotNull(hub);
            Assert.AreEqual(AureaNexoWorldData.HubBodyId, hub.BodyId);
            Assert.AreEqual(AureaNexoWorldData.ConfederatedPlanetNamePt, hub.Name);
            Assert.GreaterOrEqual(hub.SurfaceRadius, 800f, "Planeta Confederado Galáctico deve estar em escala planetária real (Super-Terra Ecumenópole ~873,6m).");
            Assert.Greater(hub.AtmosphereRadius, hub.SurfaceRadius);
            Assert.Greater(hub.DockingOrbitRadius, hub.AtmosphereRadius);
            Assert.IsTrue(StarMapAtlasRules.IsConfederatedCapitalPlanet(hub.BodyId));
            var descPt = StarMapAtlasRules.Describe(hub.BodyId, hub.Name, english: false);
            Assert.AreEqual(AureaNexoWorldData.ConfederatedPlanetNamePt, descPt.DisplayName);
            Assert.AreEqual("CAPITAL", descPt.ChapterLabel);
            Assert.IsTrue(world.TryFindBodyContainingPoint(hub.Position, out var solidHit) && solidHit.BodyId == hub.BodyId,
                "Rematerializar dentro do Planeta Confederado Galáctico deve ser detectado como corpo planetário sólido.");

            world.SpawnShipNearPlanet(AureaNexoWorldData.HubBodyId);
            Assert.AreEqual(AureaNexoWorldData.HubBodyId, world.SelectedTargetBodyId);
        }

        [Test]
        public void Resources_ContainAll6MasterTextures_BothBaseFbxs_Manifests_AndLoadingBanner()
        {
            string[] textures =
            {
                "Textures/AureaNexo/tex_floor_obsidian_gold_inlay",
                "Textures/AureaNexo/tex_wall_dark_imperial_stone",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree",
                "Textures/AureaNexo/tex_energy_crystal_cyan_veins",
                "Textures/AureaNexo/tex_dome_cosmic_stained_glass",
                "Textures/AureaNexo/tex_floor_dock_heavy_metal",
                "Textures/AureaNexo/tex_floor_obsidian_gold_inlay_normal",
                "Textures/AureaNexo/tex_wall_dark_imperial_stone_normal",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree_normal",
                "Textures/AureaNexo/tex_energy_crystal_cyan_veins_normal",
                "Textures/AureaNexo/tex_dome_cosmic_stained_glass_normal",
                "Textures/AureaNexo/tex_floor_dock_heavy_metal_normal",
                "Textures/UI/Loading/loading_aurea_nexo",
                "Textures/Planets/planet_confederado_galactico_albedo",
                "Textures/Planets/planet_confederado_galactico_emissive",
                "Textures/Planets/planet_confederado_galactico_normal",
                "Textures/Planets/planet_confederado_galactico_tex"
            };
            foreach (string t in textures)
                Assert.IsNotNull(Resources.Load<Texture2D>(t), $"Textura faltando em Resources: {t}");

            Assert.IsNotNull(Resources.Load<GameObject>(AureaNexoWorldData.OrbitalMacroModelPath), "FBX orbital macro faltando.");
            Assert.IsNotNull(Resources.Load<GameObject>(AureaNexoWorldData.CityBaseModelPath), "FBX cidade base faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.OrbitalMacroManifestPath), "Manifesto PBR orbital faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.CityBaseManifestPath), "Manifesto PBR cidade faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.AssetsMaterialManifestPath), "Manifesto PBR dos 62 assets 3D reais faltando.");
        }

        [Test]
        public void AssetLoader_PopulatesAllSlotsWithRealModelsAndPassesInteractableVisualGuard()
        {
            var host = new GameObject("TestAureaSlotsHost");
            try
            {
                var loader = new AureaNexoAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, AureaNexoWorldData.GetCityAssetSlots(), addColliders: false);
                Assert.AreEqual(AureaNexoWorldData.GetCityAssetSlots().Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProxyActiveCount, "Todos os slots da capital devem carregar modelos 3D reais (zero proxies).");

                foreach (var s in report.Slots)
                {
                    if (!s.Spec.IsInteractable) continue;
                    var renderers = s.RootObject.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Slot interativo sem Renderer 3D: {s.Spec.SlotId}");
                    Assert.Less(s.Spec.ExpectedSizeX, 30f, $"Slot interativo excede limite horizontal de 30m do InteractableVisualGuard: {s.Spec.SlotId}");
                    Assert.Less(s.Spec.ExpectedSizeZ, 30f, $"Slot interativo excede limite horizontal de 30m do InteractableVisualGuard: {s.Spec.SlotId}");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
