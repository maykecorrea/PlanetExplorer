using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// QA em batch do Morro da Meditação de Valerius Korr (Cenário A): monta a cena como no jogo, faz o herói subir a escada
    /// pelo A*, confere o gatilho de 5 m e a pose (malha assada x platô) e salva capturas antes/depois.
    /// Linha de comando (um Unity por vez, sem build):
    ///   xvfb-run -a -s "-screen 0 1920x1080x24" Unity -batchmode -quit -projectPath &lt;copia&gt; \
    ///     -executeMethod PlanetDiscover.Editor.ValeriusMeditationCaptureRunner.Run -logFile &lt;log&gt;
    /// Saída: pasta da variável PD_MEDITATE_OUT (padrão /var/tmp/pe_med_out).
    /// </summary>
    public static class ValeriusMeditationCaptureRunner
    {
        public static void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_MEDITATE_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = "/var/tmp/pe_med_out";
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            int exit = 0;
            try
            {
                RunInternal(outDir, log);
            }
            catch (Exception e)
            {
                log.AppendLine("EXCEPTION " + e);
                exit = 1;
            }
            File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(exit);
        }

        private static void RunInternal(string outDir, StringBuilder log)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            var cam = ctrl != null && ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            Vector3 seat = ValeriusMeditationHill.CellCenter(66, 27, ValeriusMeditationHill.PlateauY);

            // ANTES (cena salva, sem o morro)
            Physics.SyncTransforms();
            CaptureTactical(cam, new Vector3(107.0f - 1.0f, 2.6f, 25.2f - 1.2f), 24f, 38f, -35f, Path.Combine(outDir, "00_before_game_camera.png"));

            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroName = "Kael";
            ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();

            var hill = ctrl.MeditationHill;
            log.AppendLine($"hill={(hill != null && hill.Root != null)} props={hill?.PropCount} colliders={hill?.ColliderCount} mentor={(hill?.Mentor != null)} poseReady={(hill?.Pose != null && hill.Pose.IsReady)}");
            if (hill?.Pose != null)
            {
                hill.Pose.EvaluateAt(1.2f);
                log.AppendLine($"mentor pos={hill.Mentor.position} standingH={hill.Pose.StandingHeightMeters:F2} leg={hill.Pose.LegLengthMeters:F2} animatorEnabled={hill.Pose.TargetAnimator.enabled}");
                ReportBones(hill.Pose.TargetAnimator, log);
                ReportClipping(hill.Mentor, ValeriusMeditationHill.PlateauY, log);
            }

            // Herói sobe do corredor (62,30) até o platô seguindo o A* do jogo
            var nav = ctrl.NavGraph;
            var path = new List<PlanetDiscover.Core.Navigation.NavPoint>();
            bool ok = nav.FindPath(60, 21, 67, 27, path);
            log.AppendLine($"A* junction->plateau ok={ok} cells={path.Count}");
            Teleport(ctrl, nav.CellCenterX(60), nav.CellCenterZ(21));
            float maxY = 0f;
            int idx = 1, steps = 0;
            while (ok && idx < path.Count && steps < 4000)
            {
                Vector3 p = ctrl.CameraFocusPoint;
                Vector3 target = new Vector3(path[idx].X, 0f, path[idx].Z);
                Vector3 d = target - new Vector3(p.x, 0f, p.z);
                if (d.magnitude < 0.3f) { idx++; continue; }
                d.Normalize();
                Quaternion yaw = Quaternion.Euler(0f, -35f, 0f);
                Vector2 input = new Vector2(Vector3.Dot(d, yaw * Vector3.right), Vector3.Dot(d, yaw * Vector3.forward));
                ctrl.SimulateMovementStep(input, 1f / 30f);
                maxY = Mathf.Max(maxY, ctrl.CurrentHeroGroundY);
                steps++;
                if (steps % 30 == 0) log.AppendLine($"  step {steps} pos={ctrl.CameraFocusPoint} groundY={ctrl.CurrentHeroGroundY:F2} wp={idx}/{path.Count}");
            }
            Vector3 end = ctrl.CameraFocusPoint;
            log.AppendLine($"climb end={end} groundY={ctrl.CurrentHeroGroundY:F2} maxY={maxY:F2} steps={steps} reachedPlateau={(ctrl.CurrentHeroGroundY > ValeriusMeditationHill.PlateauY - 0.2f)}");
            bool within = MeditatingMentorCutsceneRules.IsWithinTrigger(end.x, ctrl.CurrentHeroGroundY, end.z, seat.x, seat.y, seat.z);
            log.AppendLine($"trigger within at end={within} dist={Vector3.Distance(new Vector3(end.x, ctrl.CurrentHeroGroundY, end.z), seat):F2}");

            // Cada célula andável do pico: o 1º collider de cima para baixo tem de ser o piso andável (nenhuma rocha invadindo)
            int blocked = 0;
            var walkCells = new List<(int x, int y)>();
            foreach (var c in KharDunCenarioAGridData.MeditationStairCells) walkCells.Add((c.x, c.y));
            walkCells.AddRange(KharDunCenarioAGridData.MeditationPlateauCells);
            foreach (var c in walkCells)
            {
                Vector3 cc = ValeriusMeditationHill.CellCenter(c.x, c.y, 0f);
                float wy = ValeriusMeditationHill.WalkSurfaceY(cc.x, cc.z);
                if (Physics.Raycast(new Vector3(cc.x, wy + 2.2f, cc.z), Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool good = hit.collider.name.Contains("WalkSurface") && Mathf.Abs(hit.point.y - wy) < 0.05f;
                    if (!good) { blocked++; log.AppendLine($"  cell ({c.x},{c.y}) first hit {hit.collider.name} y={hit.point.y:F2} walk={wy:F2}"); }
                }
                else { blocked++; log.AppendLine($"  cell ({c.x},{c.y}) sem piso"); }
            }
            log.AppendLine($"walk cells={walkCells.Count} blockedOrWrong={blocked}");

            // Capturas: câmera do jogo (pitch 38, yaw -35, 24 m) com o herói na trilha, mais perto, girada e larga
            Vector3 peak = new Vector3(107.0f, 0f, 25.2f);
            Teleport(ctrl, nav.CellCenterX(65), nav.CellCenterZ(32));
            ctrl.FaceHeroTowards(ValeriusMeditationHill.CellCenter(67, 32, 2.5f));
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            hill?.Pose?.EvaluateAt(0.4f);
            Physics.SyncTransforms();
            CaptureTactical(cam, new Vector3(peak.x - 1.0f, 2.6f, peak.z - 1.2f), 24f, 38f, -35f, Path.Combine(outDir, "01_game_camera_hero_on_trail.png"));
            CaptureTactical(cam, new Vector3(seat.x - 0.2f, 4.6f, seat.z - 0.8f), 15f, 38f, -35f, Path.Combine(outDir, "02_game_camera_zoom.png"));
            CaptureTactical(cam, new Vector3(peak.x, 3.4f, peak.z), 21f, 34f, 55f, Path.Combine(outDir, "03_rotated_camera_Q.png"));

            Teleport(ctrl, nav.CellCenterX(68), nav.CellCenterZ(28));
            ctrl.FaceHeroTowards(seat);
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            Physics.SyncTransforms();
            CaptureTactical(cam, new Vector3(seat.x + 0.8f, seat.y, seat.z - 0.6f), 12f, 36f, -35f, Path.Combine(outDir, "04_hero_on_plateau.png"));

            // Plano geral: o pico no contexto da clareira (arco da caverna ao norte, junção a oeste)
            Teleport(ctrl, nav.CellCenterX(62), nav.CellCenterZ(28));
            ctrl.FaceHeroTowards(seat);
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            Physics.SyncTransforms();
            CaptureTactical(cam, new Vector3(peak.x - 3.0f, 2.0f, peak.z + 1.5f), 40f, 40f, -35f, Path.Combine(outDir, "04b_wide_game_camera.png"));

            // Diálogo em balões logo após o vídeo (aqui: arquivo ausente → pula o vídeo e abre o diálogo no mesmo frame)
            bool sceneDone = false, joinAsked = false, dlgSkipped = false;
            StoryCutsceneOutcome sceneOutcome = StoryCutsceneOutcome.Played;
            System.Action<KharDunSceneRuntimeController, StoryCutsceneOutcome, bool> onScene = (c, o, sk) => { sceneDone = true; sceneOutcome = o; dlgSkipped = sk; };
            System.Action<KharDunSceneRuntimeController> onJoin = c => joinAsked = true;
            KharDunSceneRuntimeController.ValeriusEncounterSceneCompleted += onScene;
            KharDunSceneRuntimeController.ValeriusPartyJoinRequested += onJoin;
            try
            {
                Vector3 dlgFocus = new Vector3(seat.x + 0.9f, seat.y, seat.z - 0.4f);
                Quaternion drot = Quaternion.Euler(36f, -35f, 0f);
                Vector3 dlgCamPos = dlgFocus - (drot * Vector3.forward) * 13f;
                Vector3 dlgLook = dlgFocus + Vector3.up * 1.1f;
                hill?.Pose?.EvaluateAt(2.0f);
                ctrl.PlayValeriusIntroCutscene();
                var dlg = ctrl.BalloonDialogue;
                log.AppendLine($"dialogue after video: active={(dlg != null && dlg.IsActive)} lines={dlg?.Sequence?.Count} videoOutcome(missing file expected)");
                if (dlg != null && dlg.IsActive)
                {
                    string[] names = { "08_dialogue_valerius_balloon.png", "09_dialogue_hero_balloon.png", "10_dialogue_valerius_reply.png" };
                    for (int li = 0; li < names.Length && dlg.IsActive; li++)
                    {
                        CaptureFrom(cam, dlgCamPos, dlgLook, 38f, Path.Combine(outDir, names[li]), () =>
                        {
                            dlg.Simulate(0.4f);
                            dlg.ForceLayoutForCapture();
                            dlg.Simulate(12f); // linha inteira datilografada
                            dlg.ForceLayoutForCapture();
                        }, dlg);
                        log.AppendLine($"  balloon {li}: speaker={dlg.Sequence.Current?.Speaker} chars={dlg.Sequence.VisibleChars}");
                        dlg.AdvanceLine();
                    }
                    // pula o resto com Esc → cena completa → pedido de entrada na party
                    dlg.SkipAll();
                }
                var prog = session.Chapter01Trilogy;
                log.AppendLine($"scene completed={sceneDone} outcome={sceneOutcome} dialogueSkipped={dlgSkipped} joinRequested={joinAsked} " +
                               $"videoFlag={prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId)} dialogueFlag={prog.HasWatchedCutscene(ValeriusEncounterDialogue.DialogueSeenId)}");
            }
            finally
            {
                KharDunSceneRuntimeController.ValeriusEncounterSceneCompleted -= onScene;
                KharDunSceneRuntimeController.ValeriusPartyJoinRequested -= onJoin;
            }

            if (hill?.Mentor != null)
            {
                Transform m = hill.Mentor;
                Vector3 fwd = m.forward; fwd.y = 0f; fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Teleport(ctrl, nav.CellCenterX(62), nav.CellCenterZ(22)); // tira o herói do close
                Physics.SyncTransforms();
                CaptureFrom(cam, seat + fwd * 3.4f + right * 1.1f + Vector3.up * 1.5f, seat + Vector3.up * 0.75f, 34f, Path.Combine(outDir, "05_closeup_front.png"));
                CaptureFrom(cam, seat - fwd * 2.6f + right * 2.2f + Vector3.up * 1.3f, seat + Vector3.up * 0.7f, 38f, Path.Combine(outDir, "06_closeup_back_cape.png"));
                CaptureFrom(cam, seat + right * 3.2f + Vector3.up * 0.55f, seat + Vector3.up * 0.55f, 34f, Path.Combine(outDir, "07_closeup_side_profile.png"));
                LogPoseMetrics("base", hill.Pose.TargetAnimator, log);

                // Variantes de quadril/coxa (virilha menos esticada) — só captura, a pose do jogo não muda aqui
                var variants = new[]
                {
                    ("p1", new Dictionary<string, float> { ["Left Upper Leg In-Out"] = 0.62f, ["Right Upper Leg In-Out"] = 0.58f, ["Left Upper Leg Twist In-Out"] = 0.55f, ["Right Upper Leg Twist In-Out"] = 0.55f, ["Left Upper Leg Front-Back"] = -0.66f, ["Right Upper Leg Front-Back"] = -0.72f }),
                    ("p2", new Dictionary<string, float> { ["Left Upper Leg In-Out"] = 0.75f, ["Right Upper Leg In-Out"] = 0.70f, ["Left Upper Leg Twist In-Out"] = 0.75f, ["Right Upper Leg Twist In-Out"] = 0.75f, ["Left Upper Leg Front-Back"] = -0.55f, ["Right Upper Leg Front-Back"] = -0.62f }),
                    ("p3", new Dictionary<string, float> { ["Left Upper Leg In-Out"] = 0.55f, ["Right Upper Leg In-Out"] = 0.52f, ["Left Upper Leg Twist In-Out"] = 1f, ["Right Upper Leg Twist In-Out"] = 1f, ["Left Upper Leg Front-Back"] = -0.78f, ["Right Upper Leg Front-Back"] = -0.82f }),
                };
                foreach (var (tag, ov) in variants)
                {
                    hill.Pose.SetPoseOverrides(ov);
                    hill.Pose.EvaluateAt(0.4f);
                    Physics.SyncTransforms();
                    CaptureFrom(cam, seat + fwd * 3.4f + right * 1.1f + Vector3.up * 1.5f, seat + Vector3.up * 0.75f, 34f, Path.Combine(outDir, $"pose_{tag}_front.png"));
                    CaptureFrom(cam, seat + fwd * 2.2f + Vector3.up * 0.45f, seat + Vector3.up * 0.4f, 40f, Path.Combine(outDir, $"pose_{tag}_low.png"));
                    LogPoseMetrics(tag, hill.Pose.TargetAnimator, log);
                }
                hill.Pose.SetPoseOverrides(null);
                hill.Pose.EvaluateAt(0.4f);
                CaptureFrom(cam, seat + fwd * 2.2f + Vector3.up * 0.45f, seat + Vector3.up * 0.4f, 40f, Path.Combine(outDir, "pose_base_low.png"));
            }
            log.AppendLine("DONE");
        }

        private static void Teleport(KharDunSceneRuntimeController ctrl, float x, float z)
        {
            // Usa o próprio passo de movimento (zero input) para reassentar: posiciona o foco e o herói direto
            ctrl.CameraFocusPoint = new Vector3(x, ctrl.NavGraph.CellWorldY(ctrl.NavGraph.WorldToCell(x, z, out int gx, out int gy) ? gx : 0, gy), z);
            var hero = ctrl.HeroTransform;
            float g = HeroRuntimeSpawnAndLocomotion.SampleGroundY(ctrl.CameraFocusPoint, ctrl.CameraFocusPoint.y, hero, ctrl.PartnerTransform);
            ctrl.CameraFocusPoint = new Vector3(x, g, z);
            if (hero != null) hero.position = new Vector3(x, g + 0.0f, z);
            ctrl.SimulateMovementStep(Vector2.zero, 1f / 30f);
        }

        private static void LogPoseMetrics(string tag, Animator a, StringBuilder log)
        {
            if (a == null) return;
            Vector3 P(HumanBodyBones b) { var t = a.GetBoneTransform(b); return t != null ? t.position : Vector3.zero; }
            float lh = Vector3.Distance(P(HumanBodyBones.LeftHand), P(HumanBodyBones.LeftLowerLeg));
            float rh = Vector3.Distance(P(HumanBodyBones.RightHand), P(HumanBodyBones.RightLowerLeg));
            float knees = Vector3.Distance(P(HumanBodyBones.LeftLowerLeg), P(HumanBodyBones.RightLowerLeg));
            float hipY = P(HumanBodyBones.Hips).y;
            log.AppendLine($"pose {tag}: handToKnee L={lh:F2} R={rh:F2} kneeSpan={knees:F2} kneeY L={P(HumanBodyBones.LeftLowerLeg).y - hipY:F2} R={P(HumanBodyBones.RightLowerLeg).y - hipY:F2} footY L={P(HumanBodyBones.LeftFoot).y - hipY:F2} R={P(HumanBodyBones.RightFoot).y - hipY:F2}");
        }

        private static void ReportBones(Animator a, StringBuilder log)
        {
            if (a == null) return;
            foreach (var hb in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                         HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
            {
                var t = a.GetBoneTransform(hb);
                if (t != null) log.AppendLine($"  bone {hb} {t.position}");
            }
        }

        private static void ReportClipping(Transform mentor, float groundY, StringBuilder log)
        {
            int below = 0, total = 0;
            float minY = float.PositiveInfinity;
            foreach (var smr in mentor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var vs = baked.vertices;
                var m = smr.transform.localToWorldMatrix;
                for (int i = 0; i < vs.Length; i++)
                {
                    var w = m.MultiplyPoint3x4(vs[i]);
                    total++;
                    minY = Mathf.Min(minY, w.y);
                    if (w.y < groundY - 0.03f) below++;
                }
                UnityEngine.Object.DestroyImmediate(baked);
            }
            log.AppendLine($"clipping: verts={total} belowPlateau(>3cm)={below} ({(total > 0 ? below * 100f / total : 0f):F2}%) minY={minY:F3} plateauY={groundY:F3}");
        }

        private static void CaptureTactical(Camera cam, Vector3 focus, float dist, float pitch, float yaw, string path)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            CaptureFrom(cam, focus - (rot * Vector3.forward) * dist, focus + Vector3.up * 1.1f, 38f, path);
        }

        private static void CaptureFrom(Camera cam, Vector3 pos, Vector3 look, float fov, string path,
            System.Action beforeRender = null, SpeechBalloonDialogueOverlay balloons = null)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;
            cam.fieldOfView = fov;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            if (balloons != null && balloons.IsActive)
            {
                // canvas no espaço da câmera para entrar no RenderTexture
                var c = balloons.GetComponentInChildren<Canvas>(true);
                if (c != null) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            }
            beforeRender?.Invoke();
            // a pose de meditação é reaplicada a cada LateUpdate no jogo; em batch reaplica antes de cada foto
            var med = UnityEngine.Object.FindFirstObjectByType<MeditationPoseDriver>();
            if (med != null && med.IsReady) med.EvaluateAt(1.3f);
            // Em batch (sem player loop) o skinning da GPU não roda de novo após mexer nos ossos: a foto mostraria a
            // pose de bind. Para a captura, troca o SMR do mestre por um proxy com a malha "assada" na pose atual.
            var proxies = new List<GameObject>();
            var hidden = new List<SkinnedMeshRenderer>();
            if (med != null && med.IsReady)
            {
                foreach (var smr in med.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var px = new GameObject("CaptureProxy_" + smr.name);
                    px.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    px.AddComponent<MeshFilter>().sharedMesh = baked;
                    var mr = px.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = smr.sharedMaterials;
                    var mpb = new MaterialPropertyBlock();
                    smr.GetPropertyBlock(mpb);
                    mr.SetPropertyBlock(mpb);
                    smr.enabled = false;
                    hidden.Add(smr);
                    proxies.Add(px);
                }
            }
            cam.Render();
            foreach (var smr in hidden) smr.enabled = true;
            foreach (var px in proxies) { UnityEngine.Object.DestroyImmediate(px.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.DestroyImmediate(px); }
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            cam.fieldOfView = oldFov;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }
    }
}
