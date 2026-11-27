using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Tests
{
    public class DesktopBuildAndSettingsTests
    {
        [Test]
        public void BackendEndpointConfig_ResolvesOfficialProductionVpsByDefault()
        {
            string url = BackendEndpointConfig.ResolveApiBaseUrl(forceRefresh: true);
            Assert.IsFalse(string.IsNullOrWhiteSpace(url));
            Assert.AreEqual(BackendEndpointConfig.DefaultProductionApiUrl, url);
            Assert.AreEqual("1.0.0", BackendEndpointConfig.CurrentClientVersion);
            Assert.IsFalse(string.IsNullOrWhiteSpace(BackendEndpointConfig.GetBuildPlatformLabel()));
        }

        [Test]
        public void GameSettingsManager_PersistsDesktopFullscreenVSyncAndFps()
        {
            GameSettingsManager.EnsureLoaded();

            GameSettingsManager.SetFullscreenEnabled(false);
            Assert.IsFalse(GameSettingsManager.FullscreenEnabled);
            GameSettingsManager.SetFullscreenEnabled(true);
            Assert.IsTrue(GameSettingsManager.FullscreenEnabled);

            GameSettingsManager.SetVSyncEnabled(false);
            Assert.IsFalse(GameSettingsManager.VSyncEnabled);
            Assert.AreEqual(0, QualitySettings.vSyncCount);

            GameSettingsManager.SetTargetFrameRate(144);
            Assert.AreEqual(144, GameSettingsManager.TargetFrameRate);
            Assert.AreEqual(144, Application.targetFrameRate);

            GameSettingsManager.SetVSyncEnabled(true);
            Assert.IsTrue(GameSettingsManager.VSyncEnabled);
            Assert.AreEqual(1, QualitySettings.vSyncCount);
        }

        [Test]
        public void HD2DEnvironmentController_ConfiguresDesktopSkyboxAndReflectionProbeSafely()
        {
            var go = new GameObject("TestDesktopEnv");
            var env = go.AddComponent<HD2DEnvironmentController>();
            try
            {
                env.EnsureSetup();
                Assert.IsNotNull(env.SunLight);
                Assert.IsNotNull(env.GlobalReflectionProbe);

                env.UpdateAtmosphere(0.50f, PlanetBiome.Temperate, false, false, false);
                Assert.AreEqual(DefaultReflectionMode.Skybox, RenderSettings.defaultReflectionMode);
            }
            finally
            {
                if (env.GlobalReflectionProbe != null)
                    Object.DestroyImmediate(env.GlobalReflectionProbe.gameObject);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HD2DEnvironmentController_ActivatesDarkEternalAbyssInCavernsAndDarkPlanets()
        {
            Assert.IsTrue(HD2DEnvironmentController.IsEternalDarknessPlanet("planet_eclipse"));
            Assert.IsTrue(HD2DEnvironmentController.IsEternalDarknessPlanet("planet_fenda"));
            Assert.IsTrue(HD2DEnvironmentController.IsEternalDarknessPlanet("planet_anu_core"));
            Assert.IsTrue(HD2DEnvironmentController.IsEternalDarknessPlanet("planet_mar_nevoa_omega"));
            Assert.IsFalse(HD2DEnvironmentController.IsEternalDarknessPlanet("planet_terra_verde"));
            Assert.IsFalse(HD2DEnvironmentController.IsEternalDarknessPlanet("planet_khardun"));

            var softTex = HD2DEnvironmentController.CreateSoftRadialMistTexture(32);
            try
            {
                Assert.IsNotNull(softTex);
                Assert.Greater(softTex.GetPixel(16, 16).a, 0.9f, "Centro da textura de névoa radial deve ser opaco.");
                Assert.Less(softTex.GetPixel(0, 0).a, 0.05f, "Borda da textura de névoa radial deve ser transparente.");
            }
            finally
            {
                Object.DestroyImmediate(softTex);
            }

            var go = new GameObject("TestDarkAbyssEnv");
            var env = go.AddComponent<HD2DEnvironmentController>();
            var kdGo = new GameObject("TestKharDunDarkRuntime");
            var kdCtrl = kdGo.AddComponent<KharDunSceneRuntimeController>();
            try
            {
                env.EnsureSetup();
                Assert.IsTrue(env.HasDarkAbyssRig, "Rig completo da Energia Escura (lanterna dupla + névoa + esporos) deve existir.");

                // 1. Caverna escura ativa Energia Escura (Dark Eternal Abyss)
                env.UpdateAtmosphere(0.50f, PlanetBiome.Arid, false, false, false,
                    isDarkCavern: true, planetId: "planet_khardun", heroFocusWorldPos: new Vector3(4f, 0f, 8f));
                Assert.IsTrue(env.IsDarkAtmosphereActive, "Caverna deve ativar Energia Escura.");
                Assert.LessOrEqual(env.SunLight.intensity, 0.45f, "Luz direcional da caverna deve ser baixa/opressiva.");
                Assert.IsTrue(RenderSettings.fog, "Neblina densa deve estar ativa na caverna.");
                Assert.GreaterOrEqual(RenderSettings.fogDensity, 0.015f);

                // 2. Planeta da Escuridão Eterna ativa Energia Escura mesmo fora de caverna
                env.UpdateAtmosphere(0.50f, PlanetBiome.Volcanic, false, false, false,
                    isDarkCavern: false, planetId: "planet_eclipse", heroFocusWorldPos: Vector3.zero);
                Assert.IsTrue(env.IsDarkAtmosphereActive, "Planeta Eclipse deve ativar Energia Escura.");
                Assert.LessOrEqual(env.SunLight.intensity, 0.50f);

                // 3. Planeta diurno normal restaura iluminação limpa
                env.UpdateAtmosphere(0.50f, PlanetBiome.Temperate, false, false, false,
                    isDarkCavern: false, planetId: "planet_terra_verde");
                Assert.IsFalse(env.IsDarkAtmosphereActive, "Planeta diurno deve desligar Energia Escura.");
                Assert.Greater(env.SunLight.intensity, 0.80f);

                // 4. Controlador autônomo de Khar-Dûn: A = superfície (false), B e C = cavernas escuras (true)
                kdCtrl.SceneKind = KharDunSceneKind.CenarioA_CrateraDaNave;
                Assert.IsFalse(kdCtrl.IsDarkCavernScene);
                kdCtrl.SceneKind = KharDunSceneKind.CenarioB_CavernaDos4Pilares;
                Assert.IsTrue(kdCtrl.IsDarkCavernScene);
                kdCtrl.EnsureDarkCavernRuntimeAtmosphere();
                kdCtrl.SceneKind = KharDunSceneKind.CenarioC_CidadeDoKoorEColosso;
                Assert.IsTrue(kdCtrl.IsDarkCavernScene);
            }
            finally
            {
                if (env.GlobalReflectionProbe != null)
                    Object.DestroyImmediate(env.GlobalReflectionProbe.gameObject);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(kdGo);
            }
        }

        [Test]
        public void All15MapLoadingScreens_AndAll11Planets_ResolveValidTexture2D()
        {
            string[] expectedMaps =
            {
                "planet_terra_verde", "planet_khardun", "chapter01_khardun_surface", "chapter01_khardun_cavern",
                "planet_oceania", "planet_ferrum", "planet_cristal", "planet_vulcan", "planet_duna",
                "planet_vyr", "planet_fenda", "planet_eclipse", "planet_mar_nevoa_omega", "planet_anu_core",
                "cosmic_universe_map", "arena_whitebox_combat", "prologue_anu_citadel"
            };

            foreach (string mapId in expectedMaps)
            {
                var meta = MapTransitionLoadingController.GetMetadataForMap(mapId);
                Assert.IsNotNull(meta, $"Metadata ausente para mapa: {mapId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(meta.Title), $"Título vazio para mapa: {mapId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(meta.LoreOrTip), $"Lore/Dica vazia para mapa: {mapId}");
                var tex = Resources.Load<Texture2D>(meta.BackgroundResourcePath);
                Assert.IsNotNull(tex, $"Arte de loading ausente para {mapId}: {meta.BackgroundResourcePath}");
            }

            // Também valida todos os 11 planetas do StarGalaxySystem
            var galaxy = new StarGalaxySystem(7742);
            foreach (var p in galaxy.Planets)
            {
                var meta = MapTransitionLoadingController.GetMetadataForMap(p.PlanetId);
                Assert.IsNotNull(Resources.Load<Texture2D>(meta.BackgroundResourcePath),
                    $"Planeta {p.PlanetId} sem imagem de loading em {meta.BackgroundResourcePath}");
            }
        }
    }
}
