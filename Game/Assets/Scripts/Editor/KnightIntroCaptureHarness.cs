using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Party;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas 1920×1080 do 1º encontro com Valerius Korr (cavaleiro da espada de lava) no Cenário A real:
    /// 01 pose de chegada (ajoelhado no monte de pedras, espada atravessada nas mãos), 02 visão do jogo,
    /// 03 em pé ao lado do herói com a espada na mão (logo após o vídeo), 04/05 diálogo (falas canônicas).
    /// Batch: -executeMethod PlanetDiscover.Editor.KnightIntroCaptureHarness.Run (pasta: PD_KNIGHT_OUT).
    /// </summary>
    public static class KnightIntroCaptureHarness
    {
        private const int W = 1920, H = 1080;
        private static Camera _cam;
        private static RenderTexture _rt;

        public static void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_KNIGHT_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = "/var/tmp/pe_knight_out";
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            int code = 0;
            try { RunInternal(outDir, log); }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); code = 1; }
            File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString());
            Debug.Log("[KnightIntroCapture]\n" + log);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void RunInternal(string outDir, StringBuilder log)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroIsFemale = false;
            session.Journey.HeroName = "Kael";
            ctrl.InitializeRuntime(session, createHudAndModals: true);
            Physics.SyncTransforms();

            var hill = ctrl.MeditationHill;
            var mentor = hill.Mentor;
            var kneel = hill.Kneel;
            var dir = ctrl.KnightIntro;
            log.AppendLine($"video={File.Exists(Path.Combine(Application.streamingAssetsPath, MeditatingMentorCutsceneRules.ValeriusIntroVideoRelativePath))}");
            log.AppendLine($"mentor={(mentor != null)} kneelReady={(kneel != null && kneel.IsReady)} blade={(kneel?.Blade != null)} stoneY={hill.KneelStoneY:F2} plateauY={ValeriusMeditationHill.PlateauY:F2} props={hill.PropCount} stage={dir?.Sequence.Stage}");
            if (kneel != null && kneel.IsReady)
            {
                kneel.EvaluateAt(1.1f);
                var a = kneel.TargetAnimator;
                foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
                             HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                    log.AppendLine($"  bone {b} {(a.GetBoneTransform(b) != null ? a.GetBoneTransform(b).position.ToString("F2") : "-")}");
                log.AppendLine($"  blade pos={kneel.Blade.transform.position:F2} up={kneel.Blade.transform.up:F2} standingH={kneel.StandingHeightMeters:F2}");
            }
            var socket = GameObject.Find(ValeriusMeditationHill.SocketName);
            if (socket != null && mentor != null)
                log.AppendLine($"socket→mentor XZ={Vector2.Distance(new Vector2(socket.transform.position.x, socket.transform.position.z), new Vector2(mentor.position.x, mentor.position.z)):F2} m");

            _cam = ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            var urp = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _rt.Create();
            _cam.targetTexture = _rt;

            // herói chega ao platô (o A* da trilha não é garantido no lote): pousa 3 m à frente dele, dentro do raio do gatilho
            Vector3 seatP = hill.MentorSeatPoint;
            Vector3 mf = mentor.forward; mf.y = 0f; mf.Normalize();
            Vector3 arrive = seatP + mf * 3.0f;
            foreach (float ang in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f })
            {
                Vector3 c = seatP + Quaternion.Euler(0f, ang, 0f) * mf * 3.0f;
                if (ctrl.CanHeroStandAt(new Vector3(c.x, ValeriusMeditationHill.PlateauY, c.z))) { arrive = c; break; }
            }
            ctrl.FaceHeroTowards(mentor.position);
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            Physics.SyncTransforms();

            Vector3 seat = hill.MentorSeatPoint;
            Vector3 f = mentor.forward; f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            float sy = hill.KneelStoneY;
            // 01: como o print do vídeo (de frente, levemente abaixo da linha dos olhos)
            DiagnosePurple(log, seat + f * 4.3f + r * 0.25f + Vector3.up * (sy - seat.y + 1.15f), new Vector3(seat.x, sy + 0.58f, seat.z), 40f, outDir);
            Shot(outDir, "01_pose_chegada_ajoelhado.png", seat + f * 4.3f + r * 0.25f + Vector3.up * (sy - seat.y + 1.15f), new Vector3(seat.x, sy + 0.58f, seat.z), 40f, hideUi: true,
                () => kneel?.EvaluateAt(1.1f), mentor, ctrl.HeroTransform);
            Shot(outDir, "01b_pose_chegada_aberta.png", seat + f * 6.4f - r * 1.6f + Vector3.up * (sy - seat.y + 2.1f), new Vector3(seat.x, sy + 0.55f, seat.z), 40f, hideUi: true,
                () => kneel?.EvaluateAt(2.3f), mentor, ctrl.HeroTransform);
            // herói entra no platô só depois dos closes 01/01b (senão tapa a lente)
            PlaceHeroOnPlateau(ctrl, arrive);
            ctrl.FaceHeroTowards(mentor.position);
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            Physics.SyncTransforms();
            bool within = MeditatingMentorCutsceneRules.IsWithinTrigger(ctrl.CameraFocusPoint.x, ctrl.CurrentHeroGroundY, ctrl.CameraFocusPoint.z, seatP.x, seatP.y, seatP.z);
            log.AppendLine($"hero arrive pos={ctrl.HeroTransform.position:F2} groundY={ctrl.CurrentHeroGroundY:F2} withinTrigger={within}");
            // 02: câmera do jogo (pitch 38, yaw -35) com o herói chegando
            Quaternion rot = Quaternion.Euler(38f, -35f, 0f);
            Vector3 focus = new Vector3(seat.x, ValeriusMeditationHill.PlateauY, seat.z) + new Vector3(0.6f, 0f, -0.4f);
            Shot(outDir, "02_camera_do_jogo_chegando.png", focus - (rot * Vector3.forward) * 15f, focus + Vector3.up * 1.1f, 38f, hideUi: false,
                () => kneel?.EvaluateAt(0.6f), mentor, ctrl.HeroTransform);

            // ===== fim do vídeo (tocado até o fim) → em pé ao lado do herói → falas =====
            var flowStages = new List<string>();
            ctrl.Party.Flow.StageChanged += s => flowStages.Add(s.ToString());
            dir.NotifyVideoStarted();
            typeof(KharDunSceneRuntimeController).GetMethod("OnValeriusIntroCompleted", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ctrl, new object[] { StoryCutsceneOutcome.Played });
            Physics.SyncTransforms();
            var hero = ctrl.HeroTransform;
            var weapons = mentor.GetComponent<CharacterWeaponAttachmentController>();
            Vector3 d = mentor.position - hero.position; d.y = 0f;
            log.AppendLine($"after video: stageHistory=[{string.Join(",", dir.Sequence.History)}] party=[{string.Join(",", flowStages)}] kneelReady={(kneel != null && kneel.IsReady)} weapon={(weapons?.RightHandWeapon != null)} lava={(weapons?.RightHandWeapon?.GetComponent<LavaBladeLook>() != null)}");
            log.AppendLine($"  dist hero↔valerius={d.magnitude:F2} faceVal={Vector3.Dot(mentor.forward, -d.normalized):F2} faceHero={Vector3.Dot(hero.forward, d.normalized):F2} twoShot={dir.TwoShotActive} cam={dir.TwoShotCameraPosition:F2} look={dir.TwoShotLookPoint:F2}");
            log.AppendLine($"  flags: intro={session.Chapter01Trilogy.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId)} dialogOpen={(ctrl.Party.Dialogue != null && ctrl.Party.Dialogue.IsOpen)} line0={ctrl.Party.Dialogue?.CurrentSpeaker}");

            mentor.GetComponent<HeroAnimationController>()?.EvaluateGraphStepForBatch(0.4f);
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            Vector3 cpos = dir.TwoShotCameraPosition, clook = dir.TwoShotLookPoint;
            // 03: logo depois do fade, antes da 1ª fala aparecer (caixa escondida)
            SetPartyUiVisible(ctrl.Party, false);
            Shot(outDir, "03_em_pe_ao_lado_do_heroi.png", cpos, clook, 38f, hideUi: true, null, mentor, hero);
            SetPartyUiVisible(ctrl.Party, true);
            // 04/05: diálogo
            ctrl.Party.Dialogue.CompleteTyping();
            ctrl.Party.Dialogue.SnapVisible();
            Shot(outDir, "04_dialogo_valerius.png", cpos, clook, 38f, hideUi: false, null, mentor, hero, ctrl.Party);
            var vr = ctrl.Party.ValeriusDialoguePortrait;
            if (vr != null && vr.Model != null)
            {
                var srcMats = new HashSet<Material>();
                if (vr.SceneSource != null) foreach (var rr in vr.SceneSource.GetComponentsInChildren<Renderer>(true)) foreach (var mm in rr.sharedMaterials) if (mm != null) srcMats.Add(mm);
                int same = 0, tot = 0;
                foreach (var rr in vr.Model.GetComponentsInChildren<Renderer>(true)) foreach (var mm in rr.sharedMaterials) { tot++; if (mm != null && srcMats.Contains(mm)) same++; }
                var prevA = RenderTexture.active; RenderTexture.active = vr.Texture;
                var rt = new Texture2D(vr.Texture.width, vr.Texture.height, TextureFormat.RGBA32, false); rt.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); rt.Apply();
                RenderTexture.active = prevA;
                Color sum = Color.clear; int solid = 0; foreach (var c in rt.GetPixels()) if (c.a > 0.5f) { sum += c; solid++; }
                File.WriteAllBytes(Path.Combine(outDir, "04b_retrato_valerius_rt.png"), rt.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(rt);
                log.AppendLine($"  retrato: fonte={(vr.SceneSource != null ? vr.SceneSource.name : "prefab")} materiaisIguais={same}/{tot} corMedia={(solid > 0 ? sum / solid : Color.clear)} solid={solid}");
            }
            ctrl.Party.OnDialogueAdvance();
            if (ctrl.Party.Dialogue.IsTyping) ctrl.Party.Dialogue.CompleteTyping();
            ctrl.Party.Dialogue.SnapVisible();
            log.AppendLine($"  line1={ctrl.Party.Dialogue.CurrentSpeaker}");
            Shot(outDir, "05_dialogo_heroi.png", cpos, clook, 38f, hideUi: false, null, mentor, hero, ctrl.Party);

            var lines = Chapter01KharDunState.BuildValeriusEncounterDialogue("Kael");
            foreach (var l in lines) log.AppendLine($"  FALA [{l.Speaker}] {l.Text}");
        }

        private static void SetPartyUiVisible(PartyCompanionDirector party, bool on)
        {
            foreach (var c in party.GetComponentsInChildren<Canvas>(true)) if (c.isRootCanvas) c.enabled = on;
        }

        private static void PlaceHeroOnPlateau(KharDunSceneRuntimeController ctrl, Vector3 at)
        {
            var hero = ctrl.HeroTransform;
            float g = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(at.x, ValeriusMeditationHill.PlateauY, at.z), ValeriusMeditationHill.PlateauY, hero, ctrl.PartnerTransform);
            var t = typeof(KharDunSceneRuntimeController);
            t.GetField("_currentHeroGroundY", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ctrl, g);
            float foot = (float)(t.GetField("_heroFootOffsetY", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ctrl) ?? 0f);
            ctrl.CameraFocusPoint = new Vector3(at.x, g, at.z);
            if (hero != null) hero.position = new Vector3(at.x, g + foot, at.z);
            ctrl.SnapPartnerNearHero();
            Physics.SyncTransforms();
        }

        private static void Teleport(KharDunSceneRuntimeController ctrl, float x, float z, float expectedY)
        {
            ctrl.CameraFocusPoint = new Vector3(x, expectedY, z);
            var hero = ctrl.HeroTransform;
            float g = HeroRuntimeSpawnAndLocomotion.SampleGroundY(ctrl.CameraFocusPoint, expectedY, hero, ctrl.PartnerTransform);
            ctrl.CameraFocusPoint = new Vector3(x, g, z);
            if (hero != null) hero.position = new Vector3(x, g, z);
            ctrl.SimulateMovementStep(Vector2.zero, 1f / 30f);
        }

        private static void PrepareCanvases(bool hideUi)
        {
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = _cam;
                    c.planeDistance = Mathf.Max(0.32f, 1f - c.sortingOrder * 0.0002f);
                }
                var sc = c.GetComponent<CanvasScaler>();
                if (sc != null) { sc.enabled = false; sc.enabled = true; }
            }
            Canvas.ForceUpdateCanvases();
        }

        private static readonly List<Canvas> _hidden = new List<Canvas>();

        private static void Shot(string dir, string file, Vector3 pos, Vector3 look, float fov, bool hideUi, Action before,
            Transform actorA, Transform actorB, PartyCompanionDirector party = null)
        {
            _cam.fieldOfView = fov;
            _cam.transform.position = pos;
            _cam.transform.LookAt(look);
            before?.Invoke();
            if (party != null) { party.ValeriusPortrait?.RenderNow(0.35f); party.RenderDialoguePortraitsNow(0.35f); }
            PrepareCanvases(hideUi);
            _hidden.Clear();
            if (hideUi)
                foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.isRootCanvas && c.enabled) { c.enabled = false; _hidden.Add(c); }
            // GPU skinning não roda de novo em batch depois de mexer nos ossos: malha "assada" na pose atual
            var proxies = new List<GameObject>();
            var hiddenSmr = new List<SkinnedMeshRenderer>();
            foreach (var actor in new[] { actorA, actorB })
            {
                if (actor == null) continue;
                foreach (var smr in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled || smr.sharedMesh == null) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var p = new GameObject("_bake_" + smr.name);
                    p.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    p.AddComponent<MeshFilter>().sharedMesh = baked;
                    p.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    proxies.Add(p);
                    smr.enabled = false;
                    hiddenSmr.Add(smr);
                }
            }
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            foreach (var p in proxies) { UnityEngine.Object.DestroyImmediate(p.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.DestroyImmediate(p); }
            foreach (var s in hiddenSmr) s.enabled = true;
            foreach (var c in _hidden) if (c != null) c.enabled = true;
            Debug.Log("[KnightIntroCapture] " + file);
        }

        // ------------------------------------------------------------------ diagnóstico do chão roxo
        private static int CountPurple(Vector3 pos, Vector3 look, float fov, out Texture2D tex)
        {
            _cam.fieldOfView = fov; _cam.transform.position = pos; _cam.transform.LookAt(look);
            _cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = _rt;
            tex = new Texture2D(W / 4, H / 4, TextureFormat.RGB24, false, false);
            var full = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            full.ReadPixels(new Rect(0, 0, W, H), 0, 0); full.Apply();
            RenderTexture.active = prev;
            int n = 0;
            for (int y = 0; y < H / 4; y++)
            for (int x = 0; x < W / 4; x++)
            {
                var c = full.GetPixel(x * 4, y * 4);
                tex.SetPixel(x, y, c);
                if (IsPurple(c)) n++;
            }
            UnityEngine.Object.DestroyImmediate(full);
            return n;
        }

        private static bool IsPurple(Color c) => c.r > c.g + 0.015f && c.b > c.g + 0.01f && c.g < 0.06f && c.r < 0.45f;

        private static void DiagnosePurple(StringBuilder log, Vector3 pos, Vector3 look, float fov, string outDir)
        {
            try
            {
                var sh = RenderSettings.ambientProbe;
                var shOut = new Color[1];
                sh.Evaluate(new[] { Vector3.up }, shOut);
                log.AppendLine($"PURPLE pre: ambientProbe(up)={shOut[0]} sun={(RenderSettings.sun != null ? RenderSettings.sun.name + " " + RenderSettings.sun.intensity : "null")} shadows={QualitySettings.shadows}");
                // A/B: compilação assíncrona de shader no editor (placeholder até o variant ficar pronto)
                log.AppendLine($"PURPLE async={EditorSettings.asyncShaderCompilation} allowAsync={ShaderUtil.allowAsyncCompilation} compiling={ShaderUtil.anythingCompiling} mipStreaming={QualitySettings.streamingMipmapsActive}");
                bool forceSync = Environment.GetEnvironmentVariable("PD_KNIGHT_SYNC_SHADERS") != "0";
                if (forceSync) ShaderUtil.allowAsyncCompilation = false;
                log.AppendLine($"PURPLE forceSync={forceSync}");
                int n1 = CountPurple(pos, look, fov, out var t1);
                log.AppendLine($"PURPLE compilingDepois={ShaderUtil.anythingCompiling}");
                Color sample = Color.clear;
                for (int i = 0; i < t1.width * t1.height && sample == Color.clear; i += 97) { var c = t1.GetPixel(i % t1.width, i / t1.width); if (IsPurple(c)) sample = c; }
                File.WriteAllBytes(Path.Combine(outDir, "00_diag_primeiro_render.png"), t1.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t1);
                int n2 = CountPurple(pos, look, fov, out var t2); UnityEngine.Object.DestroyImmediate(t2);
                sh = RenderSettings.ambientProbe; sh.Evaluate(new[] { Vector3.up }, shOut);
                log.AppendLine($"PURPLE render1={n1} render2={n2} (de {(W / 4) * (H / 4)}) amostra={sample} ambientProbe(up) depois={shOut[0]}");

                // é por câmera (histórico da 1ª renderização de cada câmera) ou global? câmera nova idêntica:
                string Fresh(string tag, Action<Camera, UniversalAdditionalCameraData> tweak)
                {
                    var go = UnityEngine.Object.Instantiate(_cam.gameObject);
                    foreach (var mb in go.GetComponents<MonoBehaviour>()) if (!(mb is UniversalAdditionalCameraData)) UnityEngine.Object.DestroyImmediate(mb);
                    var cam = go.GetComponent<Camera>();
                    var data = go.GetComponent<UniversalAdditionalCameraData>();
                    cam.targetTexture = _rt;
                    tweak?.Invoke(cam, data);
                    var keep = _cam; _cam = cam;
                    int a1 = CountPurple(pos, look, fov, out var x1); UnityEngine.Object.DestroyImmediate(x1);
                    int a2 = CountPurple(pos, look, fov, out var x2); UnityEngine.Object.DestroyImmediate(x2);
                    _cam = keep;
                    UnityEngine.Object.DestroyImmediate(go);
                    return $"  fresh[{tag}] r1={a1} r2={a2}";
                }
                log.AppendLine(Fresh("igual", null));
                log.AppendLine(Fresh("semPost", (c, d) => { if (d != null) d.renderPostProcessing = false; }));
                log.AppendLine(Fresh("semAA", (c, d) => { if (d != null) d.antialiasing = AntialiasingMode.None; }));
                log.AppendLine(Fresh("semSombra", (c, d) => { if (d != null) d.renderShadows = false; }));
                log.AppendLine(Fresh("semOpaqueTex", (c, d) => { if (d != null) { d.requiresDepthOption = CameraOverrideOption.Off; d.requiresColorOption = CameraOverrideOption.Off; } }));
                log.AppendLine($"  fog={RenderSettings.fog} fogColor={RenderSettings.fogColor} ambient={RenderSettings.ambientMode} skybox={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")}");
            }
            catch (Exception e) { log.AppendLine("PURPLE diag erro " + e); }
        }
    }
}
