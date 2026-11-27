using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Editor;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Runner GPU Determinístico da Etapa 4B (SEM -nographics, SEM compilar .exe):
    /// - Reconstrói `Scene_MotherShip_Base.unity` (3 Decks reais + Oficina do Anão + 3 Câmeras Fixas).
    /// - Valida 8/8 cenas oficiais no disco e em `EditorBuildSettings`.
    /// - Valida `Scene_MotherShip_Base` em runtime (Male v2 no Deck 2 com movimento real + grounding + Female v2 nos Decks 1 e 3).
    /// - Valida `PlanetDiscover` (Base Terra Nova com novos Heróis v2 + Arena 360° + Mapa Estelar com os 11 Planetas PBR 2K).
    /// - Captura 6 prints 1920×1080 GPU em `all_phases_verify/stage4_mothership_planet/` e grava `telemetry_stage4.txt`.
    /// </summary>
    public static class Stage4MotherShipAndPlanetDiscoverVerificationRunner
    {
        private const string OutputDir =
            @"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24\all_phases_verify\stage4_mothership_planet";

        public static void RunStage4VerificationBatch()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            int passed = 0;
            int failed = 0;

            void Check(string name, bool ok, string detail)
            {
                if (ok) passed++;
                else failed++;
                string tag = ok ? "[PASS]" : "[FAIL]";
                string line = $"{tag} {name}: {detail}";
                sb.AppendLine(line);
                Debug.Log("[Stage4Verify] " + line);
            }

            try
            {
                sb.AppendLine("=== STAGE 4B GPU VERIFICATION (MOTHERSHIP 3 DECKS + TERRA NOVA + ARENA 360 + 11 PLANETS) ===");
                sb.AppendLine($"Unity: {Application.unityVersion} | GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
                sb.AppendLine($"TimestampUTC: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
                sb.AppendLine();

                // 1. Garante Scene_MotherShip_Base.unity & 8/8 cenas no BuildSettings (reutiliza se já recém-salva para economizar VRAM)
                bool shipSceneExists = File.Exists(Path.Combine(Application.dataPath, "..", MotherShipSceneBuilder.ScenePath));
                if (!shipSceneExists)
                {
                    MotherShipSceneBuilder.BuildMotherShipSceneInternal();
                    shipSceneExists = File.Exists(Path.Combine(Application.dataPath, "..", MotherShipSceneBuilder.ScenePath));
                }
                PlanetDiscoverDesktopBuilder.EnsureAllPlayableScenesInBuildSettings();
                Check("MotherShip_SceneExists", shipSceneExists, MotherShipSceneBuilder.ScenePath);

                int enabledOfficialCount = 0;
                foreach (string p in PlanetDiscoverDesktopBuilder.OfficialPlayableScenePaths)
                {
                    bool onDisk = File.Exists(Path.Combine(Application.dataPath, "..", p));
                    bool inBuild = Array.Exists(EditorBuildSettings.scenes,
                        s => s.enabled && string.Equals(s.path, p, StringComparison.OrdinalIgnoreCase));
                    if (onDisk && inBuild) enabledOfficialCount++;
                }
                Check("BuildSettings_All8OfficialScenes", enabledOfficialCount == PlanetDiscoverDesktopBuilder.OfficialPlayableScenePaths.Length,
                    $"{enabledOfficialCount}/{PlanetDiscoverDesktopBuilder.OfficialPlayableScenePaths.Length} enabled & on disk");

                // 2. Validar Scene_MotherShip_Base.unity (3 Decks + Movimento + Grounding + Male & Female v2)
                EditorSceneManager.OpenScene(MotherShipSceneBuilder.ScenePath, OpenSceneMode.Single);
                AuditSceneMaterials("MotherShip_Base", out int shipRenderers, out int shipSlots, out int shipErrors);
                Check("MotherShip_MaterialAudit", shipErrors == 0 && shipRenderers > 10,
                    $"Renderers={shipRenderers}, Slots={shipSlots}, Errors={shipErrors}");

                var shipCtrl = UnityEngine.Object.FindFirstObjectByType<MotherShipInteriorRuntimeController>();
                Check("MotherShip_RuntimeControllerFound", shipCtrl != null, shipCtrl != null ? shipCtrl.name : "null");

                if (shipCtrl != null)
                {
                    var session = new GameSession(2026);
                    session.Journey.HeroCreated = true;
                    session.Journey.HeroIsFemale = false;
                    session.CenarioCBossDilemma.KorrCityAbandoned = false;
                    session.ReconcileDwarfRescueStateForMotherShip();
                    GameSettingsManager.SetActiveCharacterProfileOverride(null);
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);

                    shipCtrl.InitializeMotherShipRuntime(session, createHud: false);
                    shipCtrl.SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom);
                    Physics.SyncTransforms();

                    // Aquece 2 frames de Idle e mede grounding inicial no Deck 2
                    shipCtrl.SimulateMotherShipMovementStep(Vector2.zero, 0.05f, false);
                    shipCtrl.SimulateMotherShipMovementStep(Vector2.zero, 0.05f, false);
                    Physics.SyncTransforms();

                    bool maleHumanoid = shipCtrl.HeroAnimator != null && shipCtrl.HeroAnimator.avatar != null && shipCtrl.HeroAnimator.avatar.isHuman;
                    Check("MotherShip_Deck2_MaleHumanoid", maleHumanoid,
                        shipCtrl.HeroAnimator?.avatar != null ? shipCtrl.HeroAnimator.avatar.name : "null");

                    Vector3 startPos = shipCtrl.HeroTransform != null ? shipCtrl.HeroTransform.position : Vector3.zero;
                    float initDelta = shipCtrl.CurrentHeroGroundDelta;
                    Check("MotherShip_Deck2_InitialGrounding", Mathf.Abs(initDelta) < 0.05f,
                        $"delta={initDelta:F4}m (floorY={shipCtrl.CurrentHeroGroundY:F3}m)");

                    // Simula movimento 1.5s no corredor da Sala de Máquinas
                    float maxRunDelta = Mathf.Abs(initDelta);
                    for (int i = 0; i < 30; i++)
                    {
                        shipCtrl.SimulateMotherShipMovementStep(new Vector2(-0.35f, 1.0f), 0.05f, sprint: false);
                        float d = Mathf.Abs(shipCtrl.CurrentHeroGroundDelta);
                        if (d > maxRunDelta) maxRunDelta = d;
                    }
                    Physics.SyncTransforms();
                    Vector3 endPos = shipCtrl.HeroTransform != null ? shipCtrl.HeroTransform.position : startPos;
                    float movedMeters = Vector2.Distance(new Vector2(startPos.x, startPos.z), new Vector2(endPos.x, endPos.z));
                    float finalDelta = shipCtrl.CurrentHeroGroundDelta;

                    Check("MotherShip_Deck2_RealMovement", movedMeters > 2.0f,
                        $"start=({startPos.x:F2},{startPos.z:F2}) -> end=({endPos.x:F2},{endPos.z:F2}) dist={movedMeters:F3}m");
                    Check("MotherShip_Deck2_FinalGrounding", Mathf.Abs(finalDelta) < 0.05f,
                        $"finalDelta={finalDelta:F4}m, peakDelta={maxRunDelta:F4}m");

                    CaptureCameraPng(shipCtrl.ShipCamera, Path.Combine(OutputDir, "01_mothership_deck2_engineroom_dwarf.png"));

                    // Troca para Princesa Feminina v2 no Deck 1 (Ponte de Comando)
                    session.Journey.HeroIsFemale = true;
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Female);
                    shipCtrl.SwitchToDeck(MotherShipDeckLevel.Level1_Cockpit);
                    shipCtrl.RespawnHeroAtActiveDeck();
                    shipCtrl.SimulateMotherShipMovementStep(Vector2.zero, 0.05f, false);
                    shipCtrl.SimulateMotherShipMovementStep(Vector2.zero, 0.05f, false);
                    Physics.SyncTransforms();

                    bool femaleHumanoid = shipCtrl.HeroAnimator != null && shipCtrl.HeroAnimator.avatar != null && shipCtrl.HeroAnimator.avatar.isHuman;
                    float deck1Delta = shipCtrl.CurrentHeroGroundDelta;
                    Check("MotherShip_Deck1_FemaleHumanoid", femaleHumanoid,
                        shipCtrl.HeroAnimator?.avatar != null ? shipCtrl.HeroAnimator.avatar.name : "null");
                    Check("MotherShip_Deck1_FemaleGrounding", Mathf.Abs(deck1Delta) < 0.05f,
                        $"delta={deck1Delta:F4}m (floorY={shipCtrl.CurrentHeroGroundY:F3}m)");

                    CaptureCameraPng(shipCtrl.ShipCamera, Path.Combine(OutputDir, "02_mothership_deck1_cockpit_female.png"));

                    // Troca para Deck 3 (Cozinha & Quartos da Tripulação)
                    shipCtrl.SwitchToDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                    shipCtrl.SimulateMotherShipMovementStep(Vector2.zero, 0.05f, false);
                    shipCtrl.SimulateMotherShipMovementStep(Vector2.zero, 0.05f, false);
                    Physics.SyncTransforms();

                    float deck3Delta = shipCtrl.CurrentHeroGroundDelta;
                    Check("MotherShip_Deck3_Grounding", Mathf.Abs(deck3Delta) < 0.05f,
                        $"delta={deck3Delta:F4}m (floorY={shipCtrl.CurrentHeroGroundY:F3}m)");

                    CaptureCameraPng(shipCtrl.ShipCamera, Path.Combine(OutputDir, "03_mothership_deck3_quarters.png"));

                    DisposeAllHeroAnimatorsInActiveScene();
                }

                // 3. Validar Fase 3 — Base Terra Nova + Arena 360° (Novos Heróis v2) + 11 Planetas PBR 2K
                RunPhase3TerraNovaAndGalaxyChecks(Check);

                sb.AppendLine();
                sb.AppendLine($"SUMMARY: {passed} PASSED / {failed} FAILED");
            }
            catch (Exception ex)
            {
                failed++;
                sb.AppendLine($"[EXCEPTION] {ex}");
                Debug.LogException(ex);
            }
            finally
            {
                DisposeAllHeroAnimatorsInActiveScene();
                GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
                File.WriteAllText(Path.Combine(OutputDir, "telemetry_stage4.txt"), sb.ToString());
                Debug.Log($"[Stage4Verify] Finished: {passed} PASSED / {failed} FAILED. Telemetry written to {OutputDir}");
            }

            if (Application.isBatchMode)
                EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        private static void RunPhase3TerraNovaAndGalaxyChecks(Action<string, bool, string> Check)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Ambiente limpo URP + Luz Direcional + Câmera 16:9
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.54f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.36f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.20f, 0.24f);

            var dirGo = new GameObject("VerifySunLight");
            var sun = dirGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;
            dirGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.11f, 0.19f, 1f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 800f;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            // 3A. Base Terra Nova com Princesa Feminina v2
            CombatLogicSettings.Active.ResetToDefaults();
            GameSettingsManager.SetActiveCharacterProfileOverride(null);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Female);

            var session = new GameSession(2026);
            session.Journey.HeroCreated = true;
            session.Journey.HeroIsFemale = true;
            session.CurrentMode = GameModeState.FarmAndExplore;

            var art = new PixelArtGenerator();
            var surfGo = new GameObject("VerifyTerraNovaSurface");
            var surface = surfGo.AddComponent<PlanetSurfaceRenderer>();
            surface.Initialize(art);
            surface.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0),
                new List<TileCoord>(), new List<TileCoord>(), new List<TileCoord>());
            Physics.SyncTransforms();

            if (surface.LiveHeroAnimator != null)
            {
                surface.LiveHeroAnimator.EvaluateGraphStepForBatch(0.05f);
                surface.LiveHeroAnimator.EvaluateGraphStepForBatch(0.05f);
            }
            Physics.SyncTransforms();

            var baseHeroGo = surface.LiveHeroAnimator != null ? surface.LiveHeroAnimator.gameObject : null;
            bool baseHeroHuman = false;
            float baseHeroDelta = 999f;
            if (baseHeroGo != null)
            {
                var anim = baseHeroGo.GetComponentInChildren<Animator>(true);
                baseHeroHuman = anim != null && anim.avatar != null && anim.avatar.isHuman;
                float expectedY = surface.GetWorldSurfaceY(session.ActiveGrid, session.HeroMapTile.X, session.HeroMapTile.Z);
                baseHeroDelta = HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(baseHeroGo.transform, expectedY);
            }

            AuditSceneMaterials("TerraNova_Base", out int baseRenderers, out int baseSlots, out int baseErrors);
            Check("TerraNova_Base_MaterialAudit", baseErrors == 0 && baseRenderers > 15,
                $"Renderers={baseRenderers}, Slots={baseSlots}, Errors={baseErrors}");
            Check("TerraNova_Base_FemaleV2Humanoid", baseHeroHuman,
                baseHeroGo != null ? baseHeroGo.name : "null");
            Check("TerraNova_Base_FemaleV2Grounding", Mathf.Abs(baseHeroDelta) < 0.20f,
                $"delta={baseHeroDelta:F4}m");

            Vector3 heroBasePos = baseHeroGo != null ? baseHeroGo.transform.position : Vector3.zero;
            camGo.transform.position = heroBasePos + new Vector3(-9.5f, 8.5f, -10.5f);
            camGo.transform.LookAt(heroBasePos + Vector3.up * 1.4f, Vector3.up);
            CaptureCameraPng(cam, Path.Combine(OutputDir, "04_terranova_base_new_hero.png"));

            // 3B. Arena Livre 360° em Terra Nova com Príncipe Masculino v2 + 3 Monstros + Reticle
            DisposeAllHeroAnimatorsInActiveScene();
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
            session.Journey.HeroIsFemale = false;
            session.StartFreeRoamArenaEncounter(3, isBossEncounter: false);
            surface.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0),
                new List<TileCoord>(), new List<TileCoord>(), new List<TileCoord>());
            Physics.SyncTransforms();

            var leader = session.ArenaCombat.Get(session.ArenaLeaderUnitId);
            var enemies = session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam && c.IsAlive);
            if (leader != null && enemies.Count > 0)
                leader.EngagedTargetId = enemies[0].UnitId;
            surface.UpdateFreeRoamArenaTransforms(session, 0.033f);

            var arenaLeaderGo = surface.GetArenaCombatantObject(session.ArenaLeaderUnitId);
            bool arenaHeroHuman = false;
            if (arenaLeaderGo != null)
            {
                var anim = arenaLeaderGo.GetComponentInChildren<Animator>(true);
                arenaHeroHuman = anim != null && anim.avatar != null && anim.avatar.isHuman;
                var hCtrl = arenaLeaderGo.GetComponent<HeroAnimationController>();
                hCtrl?.EvaluateGraphStepForBatch(0.05f);
            }
            Check("TerraNova_Arena360_MaleV2Humanoid", arenaHeroHuman,
                arenaLeaderGo != null ? arenaLeaderGo.name : "null");
            Check("TerraNova_Arena360_CombatantsActive", arenaLeaderGo != null && enemies.Count == 3,
                $"Leader={(arenaLeaderGo != null ? "OK" : "null")}, Enemies={enemies.Count}");

            Vector3 center = arenaLeaderGo != null ? arenaLeaderGo.transform.position : Vector3.zero;
            if (enemies.Count > 0)
            {
                var foeGo = surface.GetArenaCombatantObject(enemies[0].UnitId);
                if (foeGo != null) center = Vector3.Lerp(center, foeGo.transform.position, 0.45f);
            }
            camGo.transform.position = center + new Vector3(-7.5f, 7.2f, -8.5f);
            camGo.transform.LookAt(center + Vector3.up * 1.0f, Vector3.up);
            CaptureCameraPng(cam, Path.Combine(OutputDir, "05_terranova_arena360_combat_v2hero.png"));

            // 3C. Mapa Estelar — Sistema Solar Local com todos os 11 Planetas PBR 2K
            DisposeAllHeroAnimatorsInActiveScene();
            surface.SetWorldVisible(false);
            UnityEngine.Object.DestroyImmediate(surfGo);

            cam.backgroundColor = new Color(0.01f, 0.015f, 0.035f, 1f);
            var starGo = new GameObject("VerifyStarMapRenderer");
            var starMap = starGo.AddComponent<StarMapRenderer>();
            starMap.Initialize(art);
            starMap.BuildOrRefresh(session.Galaxy, session.ActivePlanet?.PlanetId ?? "planet_terra_verde");
            starMap.SetVisible(true);
            starMap.SetZoomDistance(StarMapRenderer.Phase1CameraDistance);
            Physics.SyncTransforms();

            int planetCount = session.Galaxy?.Planets != null ? session.Galaxy.Planets.Count : 0;
            AuditSceneMaterials("StarMap_11Planets", out int starRenderers, out int starSlots, out int starErrors);
            Check("StarMap_11PlanetsCount", planetCount >= 11, $"Planets={planetCount}");
            Check("StarMap_MaterialAudit", starErrors == 0 && starRenderers > 12,
                $"Renderers={starRenderers}, Slots={starSlots}, Errors={starErrors}");

            camGo.transform.position = new Vector3(0f, 32f, -44f);
            camGo.transform.LookAt(Vector3.zero, Vector3.up);
            CaptureCameraPng(cam, Path.Combine(OutputDir, "06_starmap_11_planets_pbr2k.png"));

            UnityEngine.Object.DestroyImmediate(starGo);
        }

        private static void AuditSceneMaterials(string label, out int rendererCount, out int slotCount, out int errorCount)
        {
            rendererCount = 0;
            slotCount = 0;
            errorCount = 0;
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                rendererCount++;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    errorCount++;
                    continue;
                }
                foreach (var m in mats)
                {
                    slotCount++;
                    if (m == null || m.shader == null || m.shader.name.Contains("Error", StringComparison.OrdinalIgnoreCase))
                        errorCount++;
                }
            }
        }

        private static void DisposeAllHeroAnimatorsInActiveScene()
        {
            var ctrls = UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in ctrls)
            {
                if (c != null) c.DisposeGraphForBatch();
            }
        }

        private static void CaptureCameraPng(Camera cam, string outputPath)
        {
            if (cam == null) return;
            const int width = 1920;
            const int height = 1080;

            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            {
                sRGB = true,
                msaaSamples = 1
            };
            var rt = new RenderTexture(desc);
            rt.Create();

            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
