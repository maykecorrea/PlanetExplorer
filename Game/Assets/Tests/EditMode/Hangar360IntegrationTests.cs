using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o Hangar Espacial 360° completo:
    /// 1) Modelo 3D fechado em 360° (<c>Models/Hangar/hangar_360_interior.fbx</c>) + 9 props modulares;
    /// 2) Manifesto PBR (<c>Textures/Hangar/hangar_360_interior_materials.json</c>) com todas as texturas reais
    ///    (albedo, normal, metallic, emissive) + UI Kit &amp; 10 ícones de peças de nave;
    /// 3) Planta caminhável, colisões, cota da plataforma octogonal e trava de câmera 360° dentro da abóbada fechada;
    /// 4) Inicialização do <see cref="HangarInteriorRuntimeController"/> e 0 erros no <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public class Hangar360IntegrationTests
    {
        [Serializable]
        private sealed class ManifestEntry
        {
            public string name;
            public string albedo;
            public string normal;
            public string metallicMap;
            public string emissive;
        }

        [Serializable]
        private sealed class ManifestDoc
        {
            public string roomKey;
            public int materialCount;
            public int totalTriangles;
            public ManifestEntry[] items;
        }

        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();

            foreach (string name in new[]
            {
                "hangar_360_interior_Room3D",
                "Hangar360_LightsAndVfx",
                "Hangar360_InteractableStations",
                "Hangar360_HeroActor"
            })
            {
                var go = GameObject.Find(name);
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Hangar360_MainModelAndAll9ModularProps_ExistAndLoadInResources()
        {
            var mainModel = Resources.Load<GameObject>(HangarInteriorGridData.ModelResourcePath);
            Assert.IsNotNull(mainModel, $"Modelo principal 360° ausente em Resources/{HangarInteriorGridData.ModelResourcePath}");

            string[] props =
            {
                "Models/Hangar/Props/hangar_starfighter_light",
                "Models/Hangar/Props/hangar_blast_door",
                "Models/Hangar/Props/hangar_gantry_crane",
                "Models/Hangar/Props/hangar_robot_arms",
                "Models/Hangar/Props/hangar_power_cart",
                "Models/Hangar/Props/hangar_forge_console",
                "Models/Hangar/Props/hangar_tactical_desk",
                "Models/Hangar/Props/hangar_ship_forge",
                "Models/Hangar/Props/hangar_cargo_crate",
            };
            foreach (string p in props)
            {
                var go = Resources.Load<GameObject>(p);
                Assert.IsNotNull(go, $"Prop modular do Hangar ausente em Resources/{p}");
            }
        }

        [Test]
        public void Hangar360_MaterialsManifestAndUiTextures_AllResolveWithoutMissingMaps()
        {
            var manifestAsset = Resources.Load<TextAsset>(HangarInteriorGridData.MaterialsManifestResourcePath);
            Assert.IsNotNull(manifestAsset, $"Manifesto PBR ausente em Resources/{HangarInteriorGridData.MaterialsManifestResourcePath}");

            var doc = JsonUtility.FromJson<ManifestDoc>(manifestAsset.text);
            Assert.IsNotNull(doc);
            Assert.AreEqual("hangar_360_interior", doc.roomKey);
            Assert.GreaterOrEqual(doc.materialCount, 20, "Esperado >= 20 materiais PBR limpos no manifesto do Hangar 360°.");
            Assert.Greater(doc.totalTriangles, 50000, "Hangar 360° completo deve conter geometria detalhada.");
            Assert.IsNotNull(doc.items);
            Assert.AreEqual(doc.materialCount, doc.items.Length);

            foreach (var item in doc.items)
            {
                if (!string.IsNullOrEmpty(item.albedo))
                    Assert.IsNotNull(Resources.Load<Texture2D>(item.albedo), $"Albedo ausente: {item.albedo}");
                if (!string.IsNullOrEmpty(item.normal))
                    Assert.IsNotNull(Resources.Load<Texture2D>(item.normal), $"Normal ausente: {item.normal}");
                if (!string.IsNullOrEmpty(item.metallicMap))
                    Assert.IsNotNull(Resources.Load<Texture2D>(item.metallicMap), $"MetallicMap ausente: {item.metallicMap}");
                if (!string.IsNullOrEmpty(item.emissive))
                    Assert.IsNotNull(Resources.Load<Texture2D>(item.emissive), $"Emissive ausente: {item.emissive}");
            }

            string[] uiTextures =
            {
                "Textures/UI/Hangar/hangar_360_banner_art",
                "Textures/UI/Hangar/hangar_ui_modal_frame",
                "Textures/UI/Hangar/hangar_ui_slots_and_arrow",
                "Textures/UI/Hangar/hangar_ui_card_frames",
                "Textures/UI/Hangar/hangar_ui_reactor_dial",
                "Textures/UI/Hangar/hangar_ui_cta_buttons",
                "Textures/UI/Hangar/hangar_ui_header_and_bars",
                "Textures/UI/Hangar/ShipParts/ship_part_plasma_laser_turret",
                "Textures/UI/Hangar/ShipParts/ship_part_shield_generator",
                "Textures/UI/Hangar/ShipParts/ship_part_ion_thruster_pod",
                "Textures/UI/Hangar/ShipParts/ship_part_hull_armor_plating",
                "Textures/UI/Hangar/ShipParts/ship_part_rocket_launcher_pod",
                "Textures/UI/Hangar/ShipParts/ship_part_satellite_radar_dish",
                "Textures/UI/Hangar/ShipParts/ship_part_ether_reactor_cell",
                "Textures/UI/Hangar/ShipParts/ship_part_plasma_core_matrix",
                "Textures/UI/Hangar/ShipParts/ship_part_artillery_turret",
                "Textures/UI/Hangar/ShipParts/ship_part_arcane_crystal_turret",
            };
            foreach (string tex in uiTextures)
            {
                Assert.IsNotNull(Resources.Load<Texture2D>(tex), $"Sprite/ícone do Hangar ausente: Resources/{tex}");
            }
        }

        [Test]
        public void Hangar360_CoreGridWalkabilityAndCamera360Enclosure_RespectVaultBounds()
        {
            // Spawn diante da Comporta Sul deve ser caminhável
            Assert.IsTrue(HangarInteriorGridData.IsPointWalkable(0f, 11.80f, out float spawnY));
            Assert.AreEqual(0f, spawnY, 0.001f);

            // Centro sob o Caça Estelar deve estar bloqueado pelo casco, e cota da plataforma octogonal = 0.045m
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(0f, 1.85f, out float daisY));
            Assert.AreEqual(HangarInteriorGridData.FlightDaisFloorY, daisY, 0.001f);

            // Forja fundida (+X), Mesa Tática (-X) e paredes externas bloqueiam passagem
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(8.9f, -0.8f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(-7.7f, 1.5f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(0f, 16.0f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(0f, -16.0f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(12.2f, 0f, out _));

            // Trava de câmera orbital 360° nunca pode escapar das paredes ou do teto abobadado
            for (int yaw = 0; yaw < 360; yaw += 15)
            {
                float rad = yaw * Mathf.Deg2Rad;
                float rawX = Mathf.Cos(rad) * 25f;
                float rawZ = Mathf.Sin(rad) * 25f;
                HangarInteriorGridData.ClampCameraInsideEnclosure(rawX, 18f, rawZ, out float cx, out float cy, out float cz);
                Assert.LessOrEqual(Mathf.Abs(cx), HangarInteriorGridData.InteriorHalfWidthMeters - 0.60f);
                Assert.GreaterOrEqual(cz, HangarInteriorGridData.InteriorNorthWallZ + 0.60f);
                Assert.LessOrEqual(cz, HangarInteriorGridData.InteriorSouthWallZ - 0.60f);
                Assert.LessOrEqual(cy, HangarInteriorGridData.ResolveVaultCeilingYAtX(cx, cz) + 0.01f);
                Assert.GreaterOrEqual(cy, 0.50f);
            }
        }

        [Test]
        public void Hangar360_RuntimeController_InitializesAndPassesInteractableVisualGuard()
        {
            var camGo = new GameObject("TestHangarCam");
            var cam = camGo.AddComponent<Camera>();
            _created.Add(camGo);

            var ctrlGo = new GameObject("TestHangarCtrl");
            var ctrl = ctrlGo.AddComponent<HangarInteriorRuntimeController>();
            ctrl.HangarCamera = cam;
            _created.Add(ctrlGo);

            var session = new GameSession();
            ctrl.InitializeHangarRuntime(session, createHud: false);

            Assert.IsTrue(ctrl.IsInitialized);
            Assert.IsTrue(ctrl.IsFree360OrbitCamera);
            Assert.IsNotNull(ctrl.HangarRoomRoot, "Modelo 3D do Hangar 360° deve ser instanciado no runtime.");
            Assert.IsNotNull(ctrl.HeroTransform, "Herói deve ser instanciado dentro do Hangar 360°.");

            var stations = UnityEngine.Object.FindObjectsByType<HangarInteractableStation>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(stations.Length, 5, "Todas as 5 estações interativas [F] do Hangar devem estar montadas.");

            var problems = InteractableVisualGuard.AuditScene(ctrlGo.scene);
            Assert.AreEqual(0, problems.Count,
                $"InteractableVisualGuard reportou problemas no Hangar 360°:\n{string.Join("\n", problems)}");
        }
    }
}
