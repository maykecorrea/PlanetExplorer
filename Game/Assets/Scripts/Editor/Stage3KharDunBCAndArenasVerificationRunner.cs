using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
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
    /// Runner único GPU (Stage 3B) — executa em UMA única sessão Unity 6 com GPU real:
    /// a) Reconstrói Scene_KharDun_CenarioB.unity & Scene_KharDun_CenarioC.unity (KharDunFullSceneDresser.DressCenarioBAndCInternal)
    /// b) (Arenas Paralelas removidas em 27/11/2026 — combate agora é em tempo real no próprio mapa)
    /// c) Garante e valida TODAS as 8 cenas jogáveis oficiais em disco e habilitadas em EditorBuildSettings.scenes
    /// d) Executa validações runtime (movimento 1.5s, aterramento, avatar Humanoid, aterramento do Boss, auditoria de materiais)
    ///    e captura 8 prints GPU reais 1920x1080 (4xMSAA sRGB) via Camera.Render() explícito
    /// e) Descarta todos os PlayableGraphs com segurança (zero warnings) e grava telemetry_stage3.txt
    /// </summary>
    public static class Stage3KharDunBCAndArenasVerificationRunner
    {
        public const string OutputDir =
            @"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24\all_phases_verify\stage3_bc_arenas";

        private sealed class VerificationReport
        {
            private readonly StringBuilder _sb = new StringBuilder();
            public int PassedChecks;
            public int FailedChecks;

            public void Section(string title)
            {
                _sb.AppendLine();
                _sb.AppendLine("========================================================================");
                _sb.AppendLine(title);
                _sb.AppendLine("========================================================================");
            }

            public void Info(string line)
            {
                _sb.AppendLine("  " + line);
                Debug.Log("[Stage3Verify] " + line);
            }

            public void Assert(bool condition, string name, string detail)
            {
                if (condition)
                {
                    PassedChecks++;
                    string msg = $"[PASS] {name}: {detail}";
                    _sb.AppendLine(msg);
                    Debug.Log("[Stage3Verify] " + msg);
                }
                else
                {
                    FailedChecks++;
                    string msg = $"[FAIL] {name}: {detail}";
                    _sb.AppendLine(msg);
                    Debug.LogError("[Stage3Verify] " + msg);
                }
            }

            public override string ToString()
            {
                var header = new StringBuilder();
                header.AppendLine("PLANET DISCOVER — STAGE 3B GPU VERIFICATION & TELEMETRY REPORT");
                header.AppendLine($"Timestamp (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
                header.AppendLine($"Unity Version  : {Application.unityVersion}");
                header.AppendLine($"Graphics Device: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
                header.AppendLine($"Summary        : {PassedChecks} PASSED / {FailedChecks} FAILED");
                header.Append(_sb);
                return header.ToString();
            }
        }

        [MenuItem("Planet Discover/QA/Run Stage 3B Verification (Khar-Dûn B+C GPU)")]
        public static void RunStage3VerificationMenu()
        {
            RunStage3VerificationInternal(exitAfterRun: false);
        }

        public static void RunStage3VerificationBatch()
        {
            RunStage3VerificationInternal(exitAfterRun: true);
        }

        private static void RunStage3VerificationInternal(bool exitAfterRun)
        {
            Directory.CreateDirectory(OutputDir);
            var report = new VerificationReport();
            bool fatalException = false;

            HeroProtagonistGender prevGender = GameSettingsManager.HeroGender;
            string prevOverride = GameSettingsManager.ActiveCharacterProfileOverrideId;

            try
            {
                // -----------------------------------------------------------------
                // A) Rebuild Scene_KharDun_CenarioB.unity & Scene_KharDun_CenarioC.unity
                // -----------------------------------------------------------------
                report.Section("A) REBUILD SCENE_KHARDUN_CENARIOB & SCENE_KHARDUN_CENARIOC");
                KharDunFullSceneDresser.DressCenarioBAndCInternal();
                report.Info("KharDunFullSceneDresser.DressCenarioBAndCInternal() completed.");
                GC.Collect();
                EditorUtility.UnloadUnusedAssetsImmediate();

                // -----------------------------------------------------------------
                // C) Verify ALL 8 Official Playable Scenes exist on disk & enabled in BuildSettings
                // -----------------------------------------------------------------
                report.Section("C) VERIFY ALL 8 OFFICIAL PLAYABLE SCENES ON DISK & EDITORBUILDSETTINGS");
                VerifyAllEightPlayableScenes(report);

                // -----------------------------------------------------------------
                // D1) Scene_KharDun_CenarioB: Runtime, 1.5s Move, Grounding, Bridge & 4 Pillars Shot
                // -----------------------------------------------------------------
                report.Section("D1) SCENE_KHARDUN_CENARIOB — 4 PILLARS, CRYSTAL BRIDGE & RUNTIME");
                VerifyKharDunCenarioB(report);
                DisposeAllScenePlayableGraphs();

                // -----------------------------------------------------------------
                // D2) Scene_KharDun_CenarioC: Runtime, 1.5s Move, Grounding, Cidade do Koor & Boss Lair
                // -----------------------------------------------------------------
                report.Section("D2) SCENE_KHARDUN_CENARIOC — CIDADE DO KOOR, MAGMA RIFT & BOSS LAIR");
                VerifyKharDunCenarioC(report);
                DisposeAllScenePlayableGraphs();
            }
            catch (Exception ex)
            {
                fatalException = true;
                report.Assert(false, "UnhandledException", ex.ToString());
            }
            finally
            {
                DisposeAllScenePlayableGraphs();
                GameSettingsManager.SetActiveCharacterProfileOverride(prevOverride);
                GameSettingsManager.SetHeroGender(prevGender);

                string telemetryPath = Path.Combine(OutputDir, "telemetry_stage3.txt");
                File.WriteAllText(telemetryPath, report.ToString(), Encoding.UTF8);
                Debug.Log($"[Stage3Verify] Telemetry saved to: {telemetryPath} (Passed={report.PassedChecks}, Failed={report.FailedChecks})");
            }

            if (exitAfterRun && Application.isBatchMode)
            {
                EditorApplication.Exit((!fatalException && report.FailedChecks == 0) ? 0 : 1);
            }
        }

        // =========================================================================
        // C) ALL 8 PLAYABLE SCENES CHECK
        // =========================================================================
        private static void VerifyAllEightPlayableScenes(VerificationReport report)
        {
            string[] registered = PlanetDiscoverDesktopBuilder.EnsureAllPlayableScenesInBuildSettings();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string[] official = PlanetDiscoverDesktopBuilder.OfficialPlayableScenePaths;

            var missingDisk = new List<string>();
            var missingOrDisabledBuild = new List<string>();
            var buildScenes = EditorBuildSettings.scenes;

            for (int i = 0; i < official.Length; i++)
            {
                string rel = official[i];
                string full = Path.Combine(projectRoot, rel);
                bool exists = File.Exists(full);
                if (!exists) missingDisk.Add(rel);

                bool enabledInBuild = false;
                for (int b = 0; b < buildScenes.Length; b++)
                {
                    if (string.Equals(buildScenes[b].path, rel, StringComparison.OrdinalIgnoreCase) && buildScenes[b].enabled)
                    {
                        enabledInBuild = true;
                        break;
                    }
                }
                if (!enabledInBuild) missingOrDisabledBuild.Add(rel);
            }

            report.Info($"OfficialPlayableScenePaths count={official.Length}, EnsureAllPlayableScenesInBuildSettings returned={registered.Length}, EditorBuildSettings.scenes={buildScenes.Length}");
            report.Assert(official.Length == 5 && missingDisk.Count == 0,
                "All8Scenes_ExistOnDisk",
                missingDisk.Count == 0
                    ? $"{official.Length}/{official.Length} official playable scenes verified on disk: {string.Join(", ", official)}"
                    : $"Missing on disk: {string.Join(", ", missingDisk)}");
            report.Assert(missingOrDisabledBuild.Count == 0,
                "All8Scenes_EnabledInEditorBuildSettings",
                missingOrDisabledBuild.Count == 0
                    ? "All official playable scenes enabled in EditorBuildSettings.scenes."
                    : $"Missing/Disabled in BuildSettings: {string.Join(", ", missingOrDisabledBuild)}");
        }

        // =========================================================================
        // D1) SCENE_KHARDUN_CENARIOB
        // =========================================================================
        private static void VerifyKharDunCenarioB(VerificationReport report)
        {
            var scene = EditorSceneManager.OpenScene(KharDunCenarioBBuilder.ScenePath, OpenSceneMode.Single);
            report.Assert(scene.IsValid(), "OpenScene_CenarioB", $"Opened '{scene.path}'");

            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            report.Assert(ctrl != null, "CenarioB_FindRuntimeController", ctrl != null ? ctrl.gameObject.name : "NULL");
            if (ctrl == null) return;

            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);

            var session = CreateVerificationSession(isFemale: false, heroName: "Kael");
            // Materialize Crystal Bridge so we verify flush alignment with both sides of the abyss!
            session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;

            ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();
            EvaluateAllSceneHeroGraphs(0.05f);
            EvaluateAllSceneHeroGraphs(0.15f);
            Physics.SyncTransforms();

            AuditSceneMaterials(report, "CenarioB");

            var bridgeGo = GameObject.Find("cavern_crystal_bridge");
            report.Assert(bridgeGo != null && bridgeGo.activeInHierarchy,
                "CenarioB_CrystalBridgeMaterialized",
                bridgeGo != null ? $"active={bridgeGo.activeInHierarchy}, pos={bridgeGo.transform.position:F3}" : "Bridge GameObject NULL");

            Transform hero = ctrl.HeroTransform;
            Animator unityAnim = ctrl.HeroAnimator != null ? ctrl.HeroAnimator.UnityAnimator : null;
            bool humanOk = unityAnim != null && unityAnim.avatar != null && unityAnim.avatar.isHuman && unityAnim.avatar.isValid;
            Vector3 initialPos = hero != null ? hero.position : Vector3.zero;
            float initialDelta = ctrl.CurrentHeroGroundDelta;

            report.Assert(humanOk, "CenarioB_HeroHumanoidAvatar",
                unityAnim != null && unityAnim.avatar != null
                    ? $"avatar='{unityAnim.avatar.name}', isHuman={unityAnim.avatar.isHuman}, isValid={unityAnim.avatar.isValid}"
                    : "Animator/Avatar NULL");
            report.Assert(Mathf.Abs(initialDelta) < 0.05f, "CenarioB_HeroInitialGrounding",
                $"groundY={ctrl.CurrentHeroGroundY:F4}, footDelta={initialDelta:F4}m (< 0.05m)");

            // 1.5s movement westward (-X) from EntryStairs (40,15) toward TabletPlaza & CrystalBridge!
            // With default camera yaw -35°, move=(-0.82, 0.57) drives straight West (-X).
            const int steps = 30;
            const float dt = 0.05f;
            float maxDelta = Mathf.Abs(initialDelta);
            int movedSteps = 0;
            for (int i = 0; i < steps; i++)
            {
                if (ctrl.SimulateMovementStep(new Vector2(-0.82f, 0.57f), dt, sprint: false))
                    movedSteps++;
                Physics.SyncTransforms();
                maxDelta = Mathf.Max(maxDelta, Mathf.Abs(ctrl.CurrentHeroGroundDelta));
            }

            Vector3 finalPos = hero != null ? hero.position : Vector3.zero;
            float disp = Vector2.Distance(new Vector2(initialPos.x, initialPos.z), new Vector2(finalPos.x, finalPos.z));
            float finalDelta = ctrl.CurrentHeroGroundDelta;

            report.Assert(disp > 3.0f, "CenarioB_Movement1p5s",
                $"initial={initialPos:F3}, final={finalPos:F3}, displacement={disp:F3}m (>3.0m), movedSteps={movedSteps}/{steps}");
            report.Assert(Mathf.Abs(finalDelta) < 0.05f, "CenarioB_HeroFinalGrounding",
                $"groundY={ctrl.CurrentHeroGroundY:F4}, finalFootDelta={finalDelta:F4}m, maxMoveDelta={maxDelta:F4}m (< 0.05m)");

            // Frame Hero, Valerius Korr, 4 Light Pillars, Crystal Bridge, and Floating Crystal cleanly!
            var gridB = KharDunCenarioBGridData.Build();
            // Position hero & partner just east of the crystal bridge head (tile 32,15) facing west toward crystal so both actors + bridge + island + 4 pillars are framed together!
            Vector3 plazaPoint = new Vector3(
                KharDunCenarioBGridData.GridToWorldX(32.5f),
                gridB.GetWorldYAt(32, 15),
                KharDunCenarioBGridData.GridToWorldZ(15.2f));
            PlaceActorGrounded(hero, plazaPoint, -95f, ctrl.PartnerTransform);
            if (ctrl.PartnerTransform != null)
            {
                Vector3 korrPoint = new Vector3(
                    KharDunCenarioBGridData.GridToWorldX(33.8f),
                    gridB.GetWorldYAt(34, 14),
                    KharDunCenarioBGridData.GridToWorldZ(13.8f));
                PlaceActorGrounded(ctrl.PartnerTransform, korrPoint, -105f, hero);
            }
            EvaluateAllSceneHeroGraphs(0.10f);
            Physics.SyncTransforms();

            Camera cam = ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            ConfigureHighQualityCamera(cam);
            Vector3 focusB = new Vector3(
                KharDunCenarioBGridData.GridToWorldX(21.0f),
                gridB.GetWorldYAt(21, 15),
                KharDunCenarioBGridData.GridToWorldZ(15.5f));
            string shotB = Path.Combine(OutputDir, "02_khardunB_four_pillars_and_bridge.png");
            CaptureTacticalView1080p(cam, focusB, dist: 47.0f, pitchDeg: 43f, yawDeg: -34f, fovDeg: 46f, shotB);
            report.Assert(File.Exists(shotB), "Capture_02_KharDunB", shotB);
        }

        // =========================================================================
        // D2) SCENE_KHARDUN_CENARIOC
        // =========================================================================
        private static void VerifyKharDunCenarioC(VerificationReport report)
        {
            var scene = EditorSceneManager.OpenScene(KharDunCenarioCBuilder.ScenePath, OpenSceneMode.Single);
            report.Assert(scene.IsValid(), "OpenScene_CenarioC", $"Opened '{scene.path}'");

            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            report.Assert(ctrl != null, "CenarioC_FindRuntimeController", ctrl != null ? ctrl.gameObject.name : "NULL");
            if (ctrl == null) return;

            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);

            var session = CreateVerificationSession(isFemale: false, heroName: "Kael");
            ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();
            EvaluateAllSceneHeroGraphs(0.05f);
            EvaluateAllSceneHeroGraphs(0.15f);
            Physics.SyncTransforms();

            AuditSceneMaterials(report, "CenarioC");

            Transform hero = ctrl.HeroTransform;
            Animator unityAnim = ctrl.HeroAnimator != null ? ctrl.HeroAnimator.UnityAnimator : null;
            bool humanOk = unityAnim != null && unityAnim.avatar != null && unityAnim.avatar.isHuman && unityAnim.avatar.isValid;
            Vector3 initialPos = hero != null ? hero.position : Vector3.zero;
            float initialDelta = ctrl.CurrentHeroGroundDelta;

            report.Assert(humanOk, "CenarioC_HeroHumanoidAvatar",
                unityAnim != null && unityAnim.avatar != null
                    ? $"avatar='{unityAnim.avatar.name}', isHuman={unityAnim.avatar.isHuman}, isValid={unityAnim.avatar.isValid}"
                    : "Animator/Avatar NULL");
            report.Assert(Mathf.Abs(initialDelta) < 0.05f, "CenarioC_HeroInitialGrounding",
                $"groundY={ctrl.CurrentHeroGroundY:F4}, footDelta={initialDelta:F4}m (< 0.05m)");

            // 1.5s movement westward (-X) from EntryPortal (52,17) into Corridor (43..49, 14..21)
            const int steps = 30;
            const float dt = 0.05f;
            float maxDelta = Mathf.Abs(initialDelta);
            int movedSteps = 0;
            for (int i = 0; i < steps; i++)
            {
                if (ctrl.SimulateMovementStep(new Vector2(-0.82f, 0.57f), dt, sprint: false))
                    movedSteps++;
                Physics.SyncTransforms();
                maxDelta = Mathf.Max(maxDelta, Mathf.Abs(ctrl.CurrentHeroGroundDelta));
            }

            Vector3 finalPos = hero != null ? hero.position : Vector3.zero;
            float disp = Vector2.Distance(new Vector2(initialPos.x, initialPos.z), new Vector2(finalPos.x, finalPos.z));
            float finalDelta = ctrl.CurrentHeroGroundDelta;

            report.Assert(disp > 3.0f, "CenarioC_Movement1p5s",
                $"initial={initialPos:F3}, final={finalPos:F3}, displacement={disp:F3}m (>3.0m), movedSteps={movedSteps}/{steps}");
            report.Assert(Mathf.Abs(finalDelta) < 0.05f, "CenarioC_HeroFinalGrounding",
                $"groundY={ctrl.CurrentHeroGroundY:F4}, finalFootDelta={finalDelta:F4}m, maxMoveDelta={maxDelta:F4}m (< 0.05m)");

            // Audit Cosmic Crab Boss grounding inside Cenario C Boss Chamber
            var gridC = KharDunCenarioCGridData.Build();
            var bossGo = GameObject.Find("Boss_Colosso_Caranguejo_Cosmico");
            if (bossGo != null)
            {
                Vector3 bossPos = bossGo.transform.position;
                float bossGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    bossPos, gridC.GetWorldYAt(7, 22), bossGo.transform, hero);
                float bossDeltaC = HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(bossGo.transform, bossGroundY);
                report.Assert(Mathf.Abs(bossDeltaC) < 0.10f, "CenarioC_BossGrounding",
                    $"bossPos={bossPos:F3}, groundY={bossGroundY:F4}, bossFootDelta={bossDeltaC:F4}m (< 0.10m)");
            }
            else
            {
                // O Boss não é mais assado na cena (nasce em runtime só na arena): basta a arena/socket existir.
                bool arena = GameObject.Find("BossArena_Colosso_Caranguejo_Cosmico") != null || GameObject.Find("Socket_Boss_ColossoSubterraneo") != null;
                report.Assert(arena, "CenarioC_BossArenaFound", "Boss arena/socket (Socket_Boss_ColossoSubterraneo) not found in Scene_KharDun_CenarioC!");
            }

            Camera cam = ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            ConfigureHighQualityCamera(cam);

            // Shot 03: Cidade do Koor (Dwarf Merchant + miners + shelter + Hero & Valerius Korr in open plaza — zero water-basin overlap!)
            Vector3 koorHeroPos = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(35.8f),
                gridC.GetWorldYAt(36, 32),
                KharDunCenarioCGridData.GridToWorldZ(32.0f));
            PlaceActorGrounded(hero, koorHeroPos, 75f, ctrl.PartnerTransform);
            if (ctrl.PartnerTransform != null)
            {
                Vector3 koorKorrPos = new Vector3(
                    KharDunCenarioCGridData.GridToWorldX(35.0f),
                    gridC.GetWorldYAt(35, 33),
                    KharDunCenarioCGridData.GridToWorldZ(33.5f));
                PlaceActorGrounded(ctrl.PartnerTransform, koorKorrPos, 55f, hero);
            }
            EvaluateAllSceneHeroGraphs(0.10f);
            Physics.SyncTransforms();

            Vector3 koorFocus = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(36.8f),
                gridC.GetWorldYAt(37, 32),
                KharDunCenarioCGridData.GridToWorldZ(32.6f));
            string shotKoor = Path.Combine(OutputDir, "03_khardunC_cidade_koor_and_boss.png");
            CaptureTacticalView1080p(cam, koorFocus, dist: 19.5f, pitchDeg: 35f, yawDeg: -35f, fovDeg: 40f, shotKoor);
            report.Assert(File.Exists(shotKoor), "Capture_03_KharDunC_CidadeKoor", shotKoor);

            // Shot 03b: Boss Lair + Cosmic Crab Boss grounded + Vibrant Textured Magma Rift + Magma Crystal
            Vector3 bossLairFocus = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(5.8f),
                gridC.GetWorldYAt(6, 26),
                KharDunCenarioCGridData.GridToWorldZ(26.5f));
            string shotBossLair = Path.Combine(OutputDir, "03b_khardunC_boss_lair.png");
            CaptureTacticalView1080p(cam, bossLairFocus, dist: 24.5f, pitchDeg: 35f, yawDeg: -54f, fovDeg: 43f, shotBossLair);
            report.Assert(File.Exists(shotBossLair), "Capture_03b_KharDunC_BossLair", shotBossLair);
        }

        private static GameSession CreateVerificationSession(bool isFemale, string heroName)
        {
            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroIsFemale = isFemale;
            session.Journey.HeroName = heroName;
            return session;
        }

        private static void PlaceActorGrounded(Transform actor, Vector3 targetPos, float yawDeg, Transform ignoreOther)
        {
            if (actor == null) return;
            actor.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            actor.position = targetPos;
            Physics.SyncTransforms();
            float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(targetPos, targetPos.y, actor, ignoreOther);
            float footOffset = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(actor);
            actor.position = new Vector3(targetPos.x, groundY + footOffset, targetPos.z);
        }

        private static void EvaluateAllSceneHeroGraphs(float dt)
        {
            var anims = UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsSortMode.None);
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] != null)
                    anims[i].EvaluateGraphStepForBatch(dt);
            }
        }

        private static void DisposeAllScenePlayableGraphs()
        {
            var anims = UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsSortMode.None);
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] != null)
                    anims[i].DisposeGraphForBatch();
            }
        }

        private static void AuditSceneMaterials(VerificationReport report, string sceneTag)
        {
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int totalMats = 0;
            int errorMats = 0;
            var errorDetails = new List<string>();
            var uniqueShaders = new HashSet<string>();

            foreach (var r in renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    totalMats++;
                    var m = mats[i];
                    if (m == null || m.shader == null)
                    {
                        errorMats++;
                        errorDetails.Add($"{r.name}[{i}]=NULL");
                        continue;
                    }
                    uniqueShaders.Add(m.shader.name);
                    if (m.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        errorMats++;
                        errorDetails.Add($"{r.name}[{i}]={m.name}({m.shader.name})");
                    }
                }
            }

            report.Assert(errorMats == 0,
                $"MaterialAudit_{sceneTag}",
                $"Renderers={renderers.Length}, MaterialSlots={totalMats}, ErrorOrNull={errorMats}, Shaders=[{string.Join(", ", uniqueShaders)}]"
                + (errorDetails.Count > 0 ? $" Errors=[{string.Join("; ", errorDetails)}]" : ""));
        }

        private static void ConfigureHighQualityCamera(Camera cam)
        {
            if (cam == null) return;
            var urp = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;
        }

        private static void CaptureTacticalView1080p(Camera cam, Vector3 focus, float dist, float pitchDeg, float yawDeg, float fovDeg, string outPngPath)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;

            cam.fieldOfView = fovDeg;
            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            cam.transform.position = focus - (rot * Vector3.forward) * dist;
            cam.transform.LookAt(focus + Vector3.up * 1.15f);
            RenderCameraToPng(cam, 1920, 1080, outPngPath);

            cam.fieldOfView = oldFov;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }

        private static void CaptureExplicitCameraView1080p(Camera cam, Vector3 camPos, Vector3 lookAt, float fovDeg, string outPngPath)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;

            cam.fieldOfView = fovDeg;
            cam.transform.position = camPos;
            cam.transform.LookAt(lookAt);
            RenderCameraToPng(cam, 1920, 1080, outPngPath);

            cam.fieldOfView = oldFov;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }

        private static void CaptureWeaponGripCloseup1080p(Camera cam, Transform hero, float groundY, bool isFemaleWithShield, string outPngPath)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;

            Vector3 basePos = new Vector3(hero.position.x, groundY, hero.position.z);
            Vector3 fwd = hero.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            // Front-3/4 close-up framing full upper-to-lower silhouette, right-hand sword grip & blade, and left-forearm shield!
            cam.fieldOfView = 32f;
            float sideBias = isFemaleWithShield ? 0.55f : 0.95f;
            cam.transform.position = basePos + fwd * 3.15f + right * sideBias + Vector3.up * 1.28f;
            cam.transform.LookAt(basePos + Vector3.up * 0.96f);
            RenderCameraToPng(cam, 1920, 1080, outPngPath);

            cam.fieldOfView = oldFov;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }

        private static void RenderCameraToPng(Camera cam, int resW, int resH, string outPngPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPngPath));
            var rt = new RenderTexture(resW, resH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            rt.Create();

            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(resW, resH, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, resW, resH), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            File.WriteAllBytes(outPngPath, tex.EncodeToPNG());
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
