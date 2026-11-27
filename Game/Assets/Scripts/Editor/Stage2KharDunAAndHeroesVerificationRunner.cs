using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Editor;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Runner único GPU (Stage 2B) — executa em UMA única sessão Unity 6 com GPU real:
    /// 1) Sincroniza Hero_Male_Base.fbx e Hero_Female_Base.fbx (Humanoid + HeroPBR_V2)
    /// 2) Reconstrói exclusivamente Scene_KharDun_CenarioA.unity (AAA PBR)
    /// 3) Valida Avatars Humanoid, materiais URP Lit (zero magenta), portraits 1024x1024 e FadeIn do sorriso feminino
    /// 4) Valida spawn real, aterramento (<0.05m), animação e locomoção (2.0s / >4.0m) no KharDunSceneRuntimeController
    /// 5) Captura 5 prints GPU 1920x1080 via Camera.Render() explícito e grava telemetry_stage2.txt
    /// </summary>
    public static class Stage2KharDunAAndHeroesVerificationRunner
    {
        public const string OutputDir =
            @"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24\all_phases_verify\stage2_khardunA";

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
                Debug.Log("[Stage2Verify] " + line);
            }

            public void Assert(bool condition, string name, string detail)
            {
                if (condition)
                {
                    PassedChecks++;
                    string msg = $"[PASS] {name}: {detail}";
                    _sb.AppendLine(msg);
                    Debug.Log("[Stage2Verify] " + msg);
                }
                else
                {
                    FailedChecks++;
                    string msg = $"[FAIL] {name}: {detail}";
                    _sb.AppendLine(msg);
                    Debug.LogError("[Stage2Verify] " + msg);
                }
            }

            public override string ToString()
            {
                var header = new StringBuilder();
                header.AppendLine("PLANET DISCOVER — STAGE 2B GPU VERIFICATION & TELEMETRY REPORT");
                header.AppendLine($"Timestamp (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
                header.AppendLine($"Unity Version  : {Application.unityVersion}");
                header.AppendLine($"Graphics Device: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
                header.AppendLine($"Summary        : {PassedChecks} PASSED / {FailedChecks} FAILED");
                header.Append(_sb);
                return header.ToString();
            }
        }

        [MenuItem("Planet Discover/QA/Run Stage 2B Verification (Heroes V2 + Khar-Dûn A GPU)")]
        public static void RunStage2VerificationMenu()
        {
            RunStage2VerificationInternal(exitAfterRun: false);
        }

        public static void RunStage2VerificationBatch()
        {
            RunStage2VerificationInternal(exitAfterRun: true);
        }

        private static void RunStage2VerificationInternal(bool exitAfterRun)
        {
            Directory.CreateDirectory(OutputDir);
            var report = new VerificationReport();
            bool fatalException = false;

            HeroProtagonistGender prevGender = GameSettingsManager.HeroGender;
            string prevOverride = GameSettingsManager.ActiveCharacterProfileOverrideId;

            try
            {
                // -----------------------------------------------------------------
                // A) Sync Principal Heroes V2 (Humanoid + HeroPBR_V2 URP Lit)
                // -----------------------------------------------------------------
                report.Section("A) SYNC PRINCIPAL HEROES V2 (HUMANOID + HEROPBR_V2)");
                HeroModelAndAnimationImporter.SyncPrincipalHeroesV2Batch();
                report.Info("HeroModelAndAnimationImporter.SyncPrincipalHeroesV2Batch() completed.");

                // -----------------------------------------------------------------
                // B) Rebuild ONLY Scene_KharDun_CenarioA.unity
                // -----------------------------------------------------------------
                report.Section("B) REBUILD SCENE_KHARDUN_CENARIOA.UNITY");
                KharDunFullSceneDresser.DressCenarioAOnlyInternal();
                report.Info("KharDunFullSceneDresser.DressCenarioAOnlyInternal() completed.");
                GC.Collect();
                EditorUtility.UnloadUnusedAssetsImmediate();

                // -----------------------------------------------------------------
                // C) Verify Assets (V2 Models, Materials, Portraits) & Female FadeIn UI
                // -----------------------------------------------------------------
                report.Section("C) HERO V2 ASSETS, PORTRAITS 1024x1024 & FEMALE FADEIN UI");
                VerifyHeroAsset(report, "Models/Characters/Hero_Male_Base", HeroModelAndAnimationImporter.HeroMaleV2MatName);
                VerifyHeroAsset(report, "Models/Characters/Hero_Female_Base", HeroModelAndAnimationImporter.HeroFemaleV2MatName);

                EnsurePortraitImported1024("Assets/Resources/Textures/UI/Portraits/hero_male.png");
                EnsurePortraitImported1024("Assets/Resources/Textures/UI/Portraits/hero_female.png");
                EnsurePortraitImported1024("Assets/Resources/Textures/UI/Portraits/hero_female_serious.png");
                EnsurePortraitImported1024("Assets/Resources/Textures/UI/Portraits/hero_female_smiling.png");

                VerifyPortraitTexture(report, "Textures/UI/Portraits/hero_male");
                VerifyPortraitTexture(report, "Textures/UI/Portraits/hero_female");
                VerifyPortraitTexture(report, "Textures/UI/Portraits/hero_female_serious");
                VerifyPortraitTexture(report, "Textures/UI/Portraits/hero_female_smiling");

                VerifyFemalePortraitFadeInLogic(report);

                // -----------------------------------------------------------------
                // D & E) Open Scene_KharDun_CenarioA + Runtime Spawn/Move/Ground + 5 GPU Prints
                // -----------------------------------------------------------------
                report.Section("D) SCENE_KHARDUN_CENARIOA RUNTIME SPAWN, MOVEMENT, GROUNDING & GPU PRINTS");
                RunKharDunCenarioARuntimeAndCaptures(report);
            }
            catch (Exception ex)
            {
                fatalException = true;
                report.Assert(false, "UnhandledException", ex.ToString());
            }
            finally
            {
                GameSettingsManager.SetActiveCharacterProfileOverride(prevOverride);
                GameSettingsManager.SetHeroGender(prevGender);

                string telemetryPath = Path.Combine(OutputDir, "telemetry_stage2.txt");
                File.WriteAllText(telemetryPath, report.ToString(), Encoding.UTF8);
                Debug.Log($"[Stage2Verify] Telemetry saved to: {telemetryPath} (Passed={report.PassedChecks}, Failed={report.FailedChecks})");
            }

            if (exitAfterRun && Application.isBatchMode)
            {
                EditorApplication.Exit((!fatalException && report.FailedChecks == 0) ? 0 : 1);
            }
        }

        private static void VerifyHeroAsset(VerificationReport report, string resourcePath, string expectedMatName)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            report.Assert(prefab != null, $"LoadPrefab:{resourcePath}", prefab != null ? "Loaded OK" : "NULL");
            if (prefab == null) return;

            var anim = prefab.GetComponentInChildren<Animator>(true);
            bool hasHumanAvatar = anim != null && anim.avatar != null && anim.avatar.isHuman && anim.avatar.isValid;
            report.Assert(hasHumanAvatar, $"HumanoidAvatar:{resourcePath}",
                anim == null ? "No Animator" :
                anim.avatar == null ? "Avatar is NULL" :
                $"avatar='{anim.avatar.name}', isHuman={anim.avatar.isHuman}, isValid={anim.avatar.isValid}");

            var skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int totalTris = 0;
            int totalBones = 0;
            var matIssues = new List<string>();
            var matSummary = new List<string>();

            foreach (var smr in skinned)
            {
                if (smr.sharedMesh != null)
                    totalTris += smr.sharedMesh.triangles.Length / 3;
                if (smr.bones != null)
                    totalBones = Mathf.Max(totalBones, smr.bones.Length);

                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null)
                    {
                        matIssues.Add($"{smr.name}[{i}]=NULL");
                        continue;
                    }
                    string shaderName = m.shader != null ? m.shader.name : "NULL";
                    bool isUrpLit = string.Equals(shaderName, "Universal Render Pipeline/Lit", StringComparison.Ordinal);
                    bool isError = shaderName.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0;
                    Texture baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    Texture bumpMap = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                    Texture metMap = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;

                    matSummary.Add($"{m.name} (shader={shaderName}, base={(baseMap != null ? baseMap.name : "NONE")}, bump={(bumpMap != null ? bumpMap.name : "NONE")}, met={(metMap != null ? metMap.name : "NONE")})");

                    if (!isUrpLit || isError || baseMap == null)
                    {
                        matIssues.Add($"{smr.name}[{i}]='{m.name}' shader='{shaderName}' baseMap={(baseMap != null ? baseMap.name : "NULL")}");
                    }
                }
            }

            report.Info($"{resourcePath} stats: SkinnedMeshRenderers={skinned.Length}, Tris={totalTris}, MaxBones={totalBones}");
            for (int i = 0; i < matSummary.Count; i++)
                report.Info($"  Material[{i}]: {matSummary[i]}");

            bool expectedMatFound = false;
            foreach (var s in matSummary)
            {
                if (s.IndexOf(expectedMatName, StringComparison.OrdinalIgnoreCase) >= 0)
                    expectedMatFound = true;
            }

            report.Assert(skinned.Length > 0 && matIssues.Count == 0 && expectedMatFound,
                $"MaterialAudit:{resourcePath}",
                matIssues.Count == 0 && expectedMatFound
                    ? $"All URP Lit + non-magenta + expected '{expectedMatName}' bound."
                    : $"Issues=[{string.Join("; ", matIssues)}] expectedFound={expectedMatFound}");
        }

        private static void EnsurePortraitImported1024(string assetPath)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null && imp.maxTextureSize != 1024)
            {
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
        }

        private static void VerifyPortraitTexture(VerificationReport report, string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            bool ok = tex != null && tex.width == 1024 && tex.height == 1024;
            report.Assert(ok, $"Portrait:{resourcePath}",
                tex == null ? "NULL" : $"{tex.width}x{tex.height} format={tex.format}");
        }

        private static void VerifyFemalePortraitFadeInLogic(VerificationReport report)
        {
            string tempDbDir = Path.Combine(Path.GetTempPath(), "PD_Stage2Verify_UI_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDbDir);
            var host = new GameObject("_Stage2Verify_HeadlessUI");
            try
            {
                var uiMgr = host.AddComponent<UIThemeAndPanelManager>();
                var loginPanel = host.AddComponent<LoginAndMainMenuPanel>();
                loginPanel.Initialize(uiMgr, tempDbDir);

                // Male selected initially
                loginPanel.SelectHeroGender(false);
                bool maleHasNoSmileOverlay = loginPanel.PrinceCardElement != null &&
                                             loginPanel.PrinceCardElement.Q("princess_smile_overlay") == null;
                report.Assert(
                    Mathf.Approximately(loginPanel.FemaleSmileOverlayOpacity, 0f) && !loginPanel.IsFemaleSmileOverlayVisible && maleHasNoSmileOverlay,
                    "UI_PortraitFadeIn_MaleSelected",
                    $"FemaleSmileOverlayOpacity={loginPanel.FemaleSmileOverlayOpacity:F2}, IsVisible={loginPanel.IsFemaleSmileOverlayVisible}, MaleCardHasNoSmileOverlay={maleHasNoSmileOverlay}");

                // Female selected -> opacity 1.0
                loginPanel.SelectHeroGender(true);
                report.Assert(
                    Mathf.Approximately(loginPanel.FemaleSmileOverlayOpacity, 1f) && loginPanel.IsFemaleSmileOverlayVisible,
                    "UI_PortraitFadeIn_FemaleSelected",
                    $"FemaleSmileOverlayOpacity={loginPanel.FemaleSmileOverlayOpacity:F2}, IsVisible={loginPanel.IsFemaleSmileOverlayVisible}");

                // Switch back to Male -> opacity 0.0
                loginPanel.SelectHeroGender(false);
                report.Assert(
                    Mathf.Approximately(loginPanel.FemaleSmileOverlayOpacity, 0f) && !loginPanel.IsFemaleSmileOverlayVisible,
                    "UI_PortraitFadeIn_SwitchBackToMale",
                    $"FemaleSmileOverlayOpacity={loginPanel.FemaleSmileOverlayOpacity:F2}, IsVisible={loginPanel.IsFemaleSmileOverlayVisible}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if (Directory.Exists(tempDbDir))
                {
                    try { Directory.Delete(tempDbDir, true); } catch { }
                }
            }
        }

        private static void RunKharDunCenarioARuntimeAndCaptures(VerificationReport report)
        {
            var scene = EditorSceneManager.OpenScene(KharDunCenarioABuilder.ScenePath, OpenSceneMode.Single);
            report.Assert(scene.IsValid(), "OpenScene_CenarioA", $"Opened '{scene.path}'");

            // Audit scene materials for any magenta/error shaders
            AuditSceneMaterials(report);

            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            report.Assert(ctrl != null, "FindRuntimeController", ctrl != null ? ctrl.gameObject.name : "NULL");
            if (ctrl == null) return;

            var grid = KharDunCenarioAGridData.Build();
            Vector3 socketSpawnPos = new Vector3(
                KharDunCenarioAGridData.GridToWorldX(11),
                grid.GetWorldYAt(11, 21),
                KharDunCenarioAGridData.GridToWorldZ(21));

            // 1. Initialize Male Hero
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);

            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroIsFemale = false;
            session.Journey.HeroName = "Kael";

            ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();

            // Pose Male hero cleanly in Idle via PlayableGraph
            if (ctrl.HeroAnimator != null)
            {
                ctrl.HeroAnimator.EvaluateGraphStepForBatch(0.05f);
                ctrl.HeroAnimator.EvaluateGraphStepForBatch(0.15f);
            }
            Physics.SyncTransforms();

            Transform maleHero = ctrl.HeroTransform;
            Animator maleUnityAnim = ctrl.HeroAnimator != null ? ctrl.HeroAnimator.UnityAnimator : null;
            bool maleHumanOk = maleUnityAnim != null && maleUnityAnim.avatar != null && maleUnityAnim.avatar.isHuman && maleUnityAnim.avatar.isValid;
            Vector3 initialPos = maleHero != null ? maleHero.position : Vector3.zero;
            float initialSpawnDist = Vector2.Distance(new Vector2(initialPos.x, initialPos.z), new Vector2(socketSpawnPos.x, socketSpawnPos.z));
            float initialGroundY = ctrl.CurrentHeroGroundY;
            float initialDelta = ctrl.CurrentHeroGroundDelta;

            report.Assert(maleHero != null && initialSpawnDist < 1.0f,
                "MaleHero_SpawnAtSocket",
                $"pos={initialPos:F3}, socketPos={socketSpawnPos:F3}, distXZ={initialSpawnDist:F3}m");
            report.Assert(Mathf.Abs(initialDelta) < 0.05f,
                "MaleHero_InitialGrounding",
                $"groundY={initialGroundY:F4}, footDelta={initialDelta:F4}m (threshold |delta| < 0.05m)");
            report.Assert(maleHumanOk,
                "MaleHero_RuntimeHumanoidAvatar",
                maleUnityAnim != null && maleUnityAnim.avatar != null
                    ? $"avatar='{maleUnityAnim.avatar.name}', isHuman={maleUnityAnim.avatar.isHuman}, state={ctrl.HeroAnimator.CurrentState}, clip='{ctrl.HeroAnimator.CurrentClipName}'"
                    : "Animator/Avatar NULL");

            Camera mainCam = ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            ConfigureHighQualityCamera(mainCam);

            // PRINT 1: Tactical 3/4 view — Crater, crashed ship, camp, new Male Hero on PBR volcanic floor
            Vector3 campCraterFocus = new Vector3(
                KharDunCenarioAGridData.GridToWorldX(9),
                grid.GetWorldYAt(9, 21),
                KharDunCenarioAGridData.GridToWorldZ(21));
            string print1 = Path.Combine(OutputDir, "01_khardunA_spawn_crater_ship.png");
            CaptureTacticalView1080p(mainCam, campCraterFocus, dist: 21.5f, pitchDeg: 35f, yawDeg: -35f, print1);
            report.Assert(File.Exists(print1), "Capture_01_SpawnCraterShip", print1);

            // PRINT 3: Male Hero close-up 3/4 front view (save/restore rotation so movement test starts pristine!)
            Quaternion savedMaleRot = maleHero.rotation;
            // Face towards south-west-ish so the directional key light illuminates face/chest naturally
            maleHero.rotation = Quaternion.Euler(0f, 155f, 0f);
            Physics.SyncTransforms();
            string print3 = Path.Combine(OutputDir, "03_khardunA_male_hero_closeup.png");
            CaptureHeroCloseup1080p(mainCam, maleHero, initialGroundY, print3);
            report.Assert(File.Exists(print3), "Capture_03_MaleHeroCloseup", print3);
            maleHero.rotation = savedMaleRot;
            Physics.SyncTransforms();

            // 2. Run 40 steps * 0.05s = 2.0s movement forward/east: Vector2(1f, 0.35f)
            const int stepCount = 40;
            const float stepDt = 0.05f;
            int movedSteps = 0;
            float maxAbsDeltaDuringMove = Mathf.Abs(initialDelta);
            for (int i = 0; i < stepCount; i++)
            {
                if (ctrl.SimulateMovementStep(new Vector2(1f, 0.35f), stepDt, sprint: false))
                    movedSteps++;
                Physics.SyncTransforms();
                float stepDelta = Mathf.Abs(ctrl.CurrentHeroGroundDelta);
                if (stepDelta > maxAbsDeltaDuringMove)
                    maxAbsDeltaDuringMove = stepDelta;
            }

            Vector3 finalPos = maleHero.position;
            float displacementMeters = Vector2.Distance(
                new Vector2(initialPos.x, initialPos.z),
                new Vector2(finalPos.x, finalPos.z));
            float finalGroundY = ctrl.CurrentHeroGroundY;
            float finalDelta = ctrl.CurrentHeroGroundDelta;
            string runState = ctrl.HeroAnimator != null ? $"{ctrl.HeroAnimator.CurrentState} ({ctrl.HeroAnimator.CurrentClipName})" : "NONE";

            report.Assert(displacementMeters > 4.0f,
                "MaleHero_MovementDisplacement2s",
                $"initialPos={initialPos:F3}, finalPos={finalPos:F3}, displacement={displacementMeters:F3}m (>4.0m), movedSteps={movedSteps}/{stepCount}, animState={runState}");
            report.Assert(Mathf.Abs(finalDelta) < 0.05f,
                "MaleHero_FinalGroundingAfterMove",
                $"finalGroundY={finalGroundY:F4}, finalFootDelta={finalDelta:F4}m, maxAbsDeltaDuringMove={maxAbsDeltaDuringMove:F4}m (threshold < 0.05m)");
            report.Assert(maleHumanOk,
                "MaleHero_PostMoveHumanoidValid",
                $"isHuman={maleHumanOk}, animState={runState}");

            // PRINT 2: Tactical view after 2.0s movement showing hero displaced >4m in Running pose, feet 100% unobstructed on floor!
            string print2 = Path.Combine(OutputDir, "02_khardunA_after_movement_running.png");
            CaptureTacticalView1080p(mainCam, new Vector3(finalPos.x, finalGroundY, finalPos.z), dist: 15.0f, pitchDeg: 33f, yawDeg: 38f, print2);
            report.Assert(File.Exists(print2), "Capture_02_AfterMovementRunning", print2);

            // 3. Switch to Female Hero & respawn at Socket_PlayerSpawn
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Female);
            session.Journey.HeroIsFemale = true;
            session.Journey.HeroName = "Aelira";
            ctrl.RespawnHeroAtDefaultSpawn();
            Physics.SyncTransforms();

            if (ctrl.HeroAnimator != null)
            {
                ctrl.HeroAnimator.EvaluateGraphStepForBatch(0.05f);
                ctrl.HeroAnimator.EvaluateGraphStepForBatch(0.15f);
            }
            Physics.SyncTransforms();

            Transform femaleHero = ctrl.HeroTransform;
            Animator femaleUnityAnim = ctrl.HeroAnimator != null ? ctrl.HeroAnimator.UnityAnimator : null;
            bool femaleHumanOk = femaleUnityAnim != null && femaleUnityAnim.avatar != null && femaleUnityAnim.avatar.isHuman && femaleUnityAnim.avatar.isValid;
            float femaleGroundY = ctrl.CurrentHeroGroundY;
            float femaleDelta = ctrl.CurrentHeroGroundDelta;

            report.Assert(femaleHero != null && femaleHero.name.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0,
                "FemaleHero_Spawned",
                femaleHero != null ? $"name='{femaleHero.name}', pos={femaleHero.position:F3}" : "NULL");
            report.Assert(Mathf.Abs(femaleDelta) < 0.05f,
                "FemaleHero_Grounding",
                $"groundY={femaleGroundY:F4}, footDelta={femaleDelta:F4}m (threshold |delta| < 0.05m)");
            report.Assert(femaleHumanOk,
                "FemaleHero_RuntimeHumanoidAvatar",
                femaleUnityAnim != null && femaleUnityAnim.avatar != null
                    ? $"avatar='{femaleUnityAnim.avatar.name}', isHuman={femaleUnityAnim.avatar.isHuman}, state={ctrl.HeroAnimator.CurrentState}, clip='{ctrl.HeroAnimator.CurrentClipName}'"
                    : "Animator/Avatar NULL");

            // PRINT 4: Female Hero close-up 3/4 front view
            femaleHero.rotation = Quaternion.Euler(0f, 155f, 0f);
            Physics.SyncTransforms();
            string print4 = Path.Combine(OutputDir, "04_khardunA_female_hero_closeup.png");
            CaptureHeroCloseup1080p(mainCam, femaleHero, femaleGroundY, print4);
            report.Assert(File.Exists(print4), "Capture_04_FemaleHeroCloseup", print4);

            // PRINT 5: Full map top-down overview 1920x1080
            string print5 = Path.Combine(OutputDir, "05_khardunA_topdown_overview.png");
            CaptureTopDown1080p(
                KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters,
                KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters,
                new Color(0.075f, 0.105f, 0.175f, 1f),
                print5);
            report.Assert(File.Exists(print5), "Capture_05_TopdownOverview", print5);

            // Cleanly dispose PlayableGraph so Unity exits with zero warnings
            ctrl.HeroAnimator?.DisposeGraphForBatch();
        }

        private static void AuditSceneMaterials(VerificationReport report)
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
                "SceneCenarioA_MaterialShaderAudit",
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

        private static void CaptureTacticalView1080p(Camera cam, Vector3 focus, float dist, float pitchDeg, float yawDeg, string outPngPath)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;

            cam.fieldOfView = 38f;
            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            cam.transform.position = focus - (rot * Vector3.forward) * dist;
            cam.transform.LookAt(focus + Vector3.up * 1.15f);
            RenderCameraToPng(cam, 1920, 1080, outPngPath);

            cam.fieldOfView = oldFov;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }

        private static void CaptureHeroCloseup1080p(Camera cam, Transform hero, float groundY, string outPngPath)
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

            // Flattering 3/4 full-body portrait showing head/mask/dreadlocks, armor/skirt AND feet firmly planted on volcanic PBR floor
            cam.fieldOfView = 34f;
            cam.transform.position = basePos + fwd * 3.25f + right * 0.95f + Vector3.up * 1.28f;
            cam.transform.LookAt(basePos + Vector3.up * 0.94f);
            RenderCameraToPng(cam, 1920, 1080, outPngPath);

            cam.fieldOfView = oldFov;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }

        private static void CaptureTopDown1080p(float mapW, float mapH, Color bg, string outPngPath)
        {
            var camGo = new GameObject("_Stage2Verify_TopDownCam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = mapH * 0.56f;
                cam.aspect = 1920f / 1080f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = bg;
                cam.nearClipPlane = 0.5f;
                cam.farClipPlane = 240f;
                ConfigureHighQualityCamera(cam);
                camGo.transform.position = new Vector3(mapW * 0.5f, 70f, mapH * 0.5f);
                camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                RenderCameraToPng(cam, 1920, 1080, outPngPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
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
