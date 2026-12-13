using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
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
        }

        [Test]
        public void CityDropInSlots_CoverAllCategories_UniqueIds_AndValidDistricts()
        {
            var slots = AureaNexoWorldData.GetCityAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 50);

            var ids = new HashSet<string>();
            foreach (var s in slots)
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado: {s.SlotId}");

            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Building), 10);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Ship), 3);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Tech), 12);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Npc), 10);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Prop), 12);
            Assert.GreaterOrEqual(slots.Count(s => s.IsInteractable), 15);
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
        public void SpaceFlightPhysics_ExposesAureaNexoOrbitalHubWithoutBreaking27BodiesCount()
        {
            var galaxy = new StarGalaxySystem(7742);
            var world = new SpaceFlightPhysicsWorld(galaxy, 7742);

            Assert.AreEqual(27, world.Bodies.Count, "Contagem canônica de 27 corpos planetários/estelar preservada.");
            Assert.AreEqual(1, world.OrbitalHubs.Count);
            var hub = world.GetBody(AureaNexoWorldData.HubBodyId);
            Assert.IsNotNull(hub);
            Assert.AreEqual(AureaNexoWorldData.HubBodyId, hub.BodyId);
            Assert.Greater(hub.DockingOrbitRadius, 30f);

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
                "Textures/UI/Loading/loading_aurea_nexo"
            };
            foreach (string t in textures)
                Assert.IsNotNull(Resources.Load<Texture2D>(t), $"Textura faltando em Resources: {t}");

            Assert.IsNotNull(Resources.Load<GameObject>(AureaNexoWorldData.OrbitalMacroModelPath), "FBX orbital macro faltando.");
            Assert.IsNotNull(Resources.Load<GameObject>(AureaNexoWorldData.CityBaseModelPath), "FBX cidade base faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.OrbitalMacroManifestPath), "Manifesto PBR orbital faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.CityBaseManifestPath), "Manifesto PBR cidade faltando.");
        }

        [Test]
        public void AssetLoader_PopulatesAllSlotsWithRenderableVisualsForInteractableVisualGuard()
        {
            var host = new GameObject("TestAureaSlotsHost");
            try
            {
                var loader = new AureaNexoAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, AureaNexoWorldData.GetCityAssetSlots(), addColliders: false);
                Assert.AreEqual(AureaNexoWorldData.GetCityAssetSlots().Count, report.Slots.Count);
                foreach (var s in report.Slots)
                {
                    if (!s.Spec.IsInteractable) continue;
                    var renderers = s.RootObject.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Slot interativo sem Renderer 3D: {s.Spec.SlotId}");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
