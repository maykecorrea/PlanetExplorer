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
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(-8.1f, 1.5f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(0f, 16.0f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(0f, -16.0f, out _));
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(12.2f, 0f, out _));

            // Regressão anti-paredes invisíveis: corredores livres onde antes havia caixas infladas DEVEM ser caminháveis
            Assert.IsTrue(HangarInteriorGridData.IsPointWalkable(-2.2f, 4.8f, out _), "Passagem entre Carrinho de Energia e nariz do Caça deve estar livre.");
            Assert.IsTrue(HangarInteriorGridData.IsPointWalkable(3.2f, 4.2f, out _), "Passagem entre Console da Forja e nariz do Caça deve estar livre.");
            Assert.IsTrue(HangarInteriorGridData.IsPointWalkable(-10.0f, -7.0f, out _), "Corredor Leste (onde antes havia muro invisível EastWall_Crates) deve estar livre.");
            Assert.IsTrue(HangarInteriorGridData.IsPointWalkable(-6.8f, 2.2f, out _), "Espaço diante das telas da Mesa Tática (formato em L) deve estar livre.");

            // Regressão caixotes reais: caixotes físicos que antes não tinham colisão agora bloqueiam passagem
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(-7.0f, 5.9f, out _), "Caixotes reais à frente da Mesa Tática devem ter colisão.");
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(4.1f, 8.0f, out _), "Caixote diagonal SW deve ter colisão.");
            Assert.IsFalse(HangarInteriorGridData.IsPointWalkable(-7.0f, -12.1f, out _), "Caixote NE_01 deve ter colisão.");

            // Trava de câmera orbital 360° nunca pode escapar das paredes, do teto abobadado ou da chapa do Mezanino Sul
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

            // Regressão: pista inicial de entrada (HeroRunwaySpawnZ) é caminhável e câmera inicial nunca nasce dentro/atrás do Mezanino Sul
            Assert.IsTrue(HangarInteriorGridData.IsPointWalkable(0f, HangarInteriorGridData.HeroRunwaySpawnZ, out float runwayY));
            Assert.AreEqual(0f, runwayY, 0.001f);

            // Mesmo com o herói recuado até a Comporta Sul (Z=11.80) e distância 7.4m, a câmera nunca fica dentro da chapa de aço (Y=2.88..3.36, Z=12.65..15.25)
            HangarInteriorGridData.ResolveUnobstructedCameraPosition(
                0f, 1.55f, 11.80f,
                0f, 3.465f, 18.95f,
                out float southCamX, out float southCamY, out float southCamZ);
            Assert.IsFalse(HangarInteriorGridData.IsPointInsideCameraBlocker(southCamX, southCamY, southCamZ),
                $"Câmera próxima à Comporta Sul não pode ficar embutida no Mezanino/verga ({southCamX:F2}, {southCamY:F2}, {southCamZ:F2}).");
            Assert.Less(southCamY, HangarInteriorGridData.CatwalkUndersideY - 0.10f,
                "Câmera sob o Mezanino Sul deve ficar claramente abaixo da viga inferior (Y < 2.78m).");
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

            Vector3 initCamPos = ctrl.HangarCamera.transform.position;
            Assert.IsFalse(HangarInteriorGridData.IsPointInsideCameraBlocker(initCamPos.x, initCamPos.y, initCamPos.z),
                $"Câmera inicial do Hangar nasceu dentro de um bloqueador estrutural: {initCamPos}");
            Assert.LessOrEqual(initCamPos.z, HangarInteriorGridData.SouthMezzanineFrontZ - 0.90f,
                $"Câmera inicial do Hangar deve nascer com folga >= 0,90 m à frente da borda do Mezanino Sul (Z <= {HangarInteriorGridData.SouthMezzanineFrontZ - 0.90f:F2}, atual={initCamPos.z:F2}).");
            Assert.AreNotEqual("Socket_Hangar_ExitAirlock", ctrl.ActiveNearestInteractableId,
                "Ao entrar no Hangar, o herói deve nascer na pista central e não colado na Comporta Sul.");

            var stations = UnityEngine.Object.FindObjectsByType<HangarInteractableStation>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(stations.Length, 5, "Todas as 5 estações interativas [F] do Hangar devem estar montadas.");

            var problems = InteractableVisualGuard.AuditScene(ctrlGo.scene);
            Assert.AreEqual(0, problems.Count,
                $"InteractableVisualGuard reportou problemas no Hangar 360°:\n{string.Join("\n", problems)}");
        }

        [Test]
        public void Hangar360_TacticalConsoleLiveScreens_BuildAll6AnimatedMonitors_WithLiveFrameChanges()
        {
            var host = new GameObject("TestLiveConsoleHost");
            _created.Add(host);

            var live = host.AddComponent<HangarTacticalConsoleLiveController>();
            var session = new GameSession();
            live.Initialize(roomRoot: null, vfxParent: host.transform, session: session, tacticalCyanLight: null);

            Assert.IsTrue(live.IsBuilt);
            Assert.AreEqual(6, live.ScreenCount, "Console Tático (5 monitores) + Console da Forja (1 monitor) devem montar 6 telas vivas.");
            Assert.GreaterOrEqual(live.DeskLedCount, 10, "Bancada do Console Tático deve ter LEDs físicos pulsantes.");

            // Confere que o shader AAA dedicado existe em Resources
            var shader = Resources.Load<Shader>(HangarTacticalConsoleLiveController.ScreenShaderResourcePath);
            Assert.IsNotNull(shader, "Shader VFX_HangarTacticalLiveScreen deve carregar de Resources/Shaders/VFX/.");

            // Confere que cada tela possui malha orientada válida e gera pixels realmente animados entre t=0.2s e t=2.7s
            for (int i = 0; i < live.ScreenCount; i++)
            {
                var mesh = live.GetScreenMesh(i);
                Assert.IsNotNull(mesh);
                Assert.AreEqual(4, mesh.vertexCount);
                Assert.AreEqual(6, mesh.triangles.Length);

                var tex = live.GetScreenTexture(i);
                Assert.IsNotNull(tex);
                live.StepAllScreensImmediate(0.20f);
                var frameA = tex.GetPixels32();
                live.StepAllScreensImmediate(2.70f);
                var frameB = tex.GetPixels32();

                int changedPixels = 0;
                for (int p = 0; p < frameA.Length; p++)
                {
                    if (frameA[p].r != frameB[p].r || frameA[p].g != frameB[p].g || frameA[p].b != frameB[p].b)
                        changedPixels++;
                }
                Assert.Greater(changedPixels, 150,
                    $"Tela viva #{i} ({HangarTacticalConsoleLiveController.DefaultMounts[i].Name}) precisa ter animação real passando na tela.");
            }
        }
    }
}
