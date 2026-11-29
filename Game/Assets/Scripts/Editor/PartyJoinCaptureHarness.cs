using System;
using System.Collections.Generic;
using System.IO;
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
    /// Capturas 1920×1080 do encontro com Valerius no Cenário A real: diálogo (fala dele e do herói),
    /// modal "entrou no grupo" com retrato 3D vivo, Controle da IA (+ passo do tutorial), HUD do parceiro e o seguir.
    /// Batch: -executeMethod PlanetDiscover.Editor.PartyJoinCaptureHarness.CaptureBatch
    /// Pasta: variável PARTY_CAPTURE_DIR (padrão /var/tmp/party_work/captures).
    /// </summary>
    public static class PartyJoinCaptureHarness
    {
        public const int Width = 1920;
        public const int Height = 1080;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PARTY_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = "/var/tmp/party_work/captures";
            Directory.CreateDirectory(dest);
            int code = 0;
            try
            {
                CaptureTo(dest);
                Debug.Log("[PartyJoinCaptureHarness] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[PartyJoinCaptureHarness] FALHA: " + ex);
                code = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Captura/Party: Valerius entra no grupo (1920x1080)")]
        public static void CaptureFromMenu() => CaptureTo("/var/tmp/party_work/captures");

        private static Camera _cam;
        private static RenderTexture _rt;

        public static void CaptureTo(string destDir)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            if (!scene.IsValid()) throw new Exception("Cena A não abriu");
            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (ctrl == null) throw new Exception("KharDunSceneRuntimeController não encontrado");

            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroIsFemale = false;
            session.Journey.HeroName = "Kael";
            ctrl.InitializeRuntime(session, createHudAndModals: true);
            Physics.SyncTransforms();

            var party = ctrl.Party;
            if (party == null) throw new Exception("PartyCompanionDirector não criado");
            var hudField = typeof(KharDunSceneRuntimeController).GetField("_hudCanvasRoot",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var hudRoot = hudField?.GetValue(ctrl) as Transform;
            Debug.Log($"[PartyJoinCaptureHarness] hudCanvasRoot={(hudRoot != null ? hudRoot.name : "NULL")} hudFrame={(party.HudFrame != null)}");
            if (party.HudFrame == null)
            {
                var hc = GameObject.Find("KharDunPhase1HudCanvas");
                Debug.Log("[PartyJoinCaptureHarness] HUD canvas por nome: " + (hc != null));
                if (hc != null) party.AttachHud(hc.transform);
            }
            var npc = GameObject.Find(PartyCompanionDirector.ValeriusSceneNpcName);
            if (npc == null) throw new Exception("NPC de Valerius não está na cena");

            // Herói de frente para Valerius, a ~3,2 m (onde o jogador aperta F)
            var hero = ctrl.HeroTransform;
            Vector3 n = npc.transform.position;
            Vector3 toHero = new Vector3(-1f, 0f, -0.35f).normalized;
            hero.position = new Vector3(n.x + toHero.x * 3.2f, n.y, n.z + toHero.z * 3.2f);
            ctrl.FaceHeroTowards(n);
            Physics.SyncTransforms();
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);

            _cam = ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            var urp = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _rt.Create();
            _cam.targetTexture = _rt;
            Vector3 mid = (hero.position + n) * 0.5f;
            AimCamera(mid, 13.5f, 34f, 28f);

            var report = new List<string>();
            var flowStages = new List<string>();
            party.Flow.StageChanged += s => flowStages.Add(s.ToString());

            // ===== 1) Encontro: sem vídeo no projeto → diálogo direto =====
            string video = PartyCompanionDirector.ResolveValeriusVideo();
            report.Add("video=" + (string.IsNullOrEmpty(video) ? "(nenhum arquivo: vai direto ao diálogo)" : video));
            if (!party.BeginValeriusEncounter()) throw new Exception("BeginValeriusEncounter recusou");
            if (party.Flow.Stage == PartyJoinStage.Cutscene)
            {
                report.Add("cutscene tocando (overlay); simulando fim do vídeo");
                party.ContinueAfterExternalCutscene();
            }
            Expect(party.Flow.Stage == PartyJoinStage.Dialogue, "diálogo abriu após o vídeo/sem vídeo");
            party.Dialogue.CompleteTyping();
            party.Dialogue.SnapVisible();
            Shot(party, destDir, "01_dialogue_valerius.png");

            party.OnDialogueAdvance(); // completa (já completa) → próxima fala
            if (party.Dialogue.IsTyping) party.Dialogue.CompleteTyping();
            party.Dialogue.SnapVisible();
            report.Add("fala 2: " + party.Dialogue.CurrentSpeaker);
            Shot(party, destDir, "02_dialogue_hero.png");

            // meio do typewriter na 3ª fala (efeito de digitação)
            party.OnDialogueAdvance();
            party.Dialogue.TickTypewriter(1.6f);
            Shot(party, destDir, "03_dialogue_typewriter.png");

            // ===== 2) Pular o resto → modal "entrou no grupo" no mesmo passo =====
            party.OnDialogueSkip();
            Expect(party.Flow.Stage == PartyJoinStage.JoinModal, "modal abriu ao pular o diálogo");
            Expect(session.Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr), "Valerius entrou no grupo");
            Expect(ctrl.PartnerTransform == npc.transform, "NPC adotado como parceiro");
            party.JoinModal.ApplyAnim(2f);
            Shot(party, destDir, "04_join_modal.png");

            // ===== 3) Ver Controle da IA → painel + tutorial (passo "Modos") =====
            party.CloseJoinModal(openAiPanel: true);
            Expect(party.AiPanel.IsOpen, "painel da IA abriu");
            party.AiPanel.ApplyAnim(2f);
            party.TutorialOverlay.ApplyAnim(2f);
            Shot(party, destDir, "05_ai_panel_tutorial_step.png");

            party.TutorialOverlay.Hide();
            party.AiPanel.PickMode(PartnerAiMode.Defensive);
            party.AiPanel.ApplyAnim(2f);
            Shot(party, destDir, "06_ai_panel.png");
            Expect(session.Chapter01Trilogy.PartnerAi.Mode == PartnerAiMode.Defensive, "modo gravado no save");

            party.AiPanel.Close();
            party.RefreshHud();

            // ===== 4) Seguir: herói anda, Valerius acompanha (A*, andar/correr) =====
            Vector3 startP = npc.transform.position;
            report.Add($"  início: Valerius {startP} herói {hero.position}");
            for (int i = 0; i < 36; i++)
            {
                ctrl.SimulateMovementStep(new Vector2(-1f, -0.25f), 0.05f, sprint: false);
                party.TickFollow(0.05f, frozen: false);
                Physics.SyncTransforms();
                if (i % 6 == 5)
                    report.Add($"  t={(i + 1) * 0.05f:F2}s dist={Vector2.Distance(new Vector2(hero.position.x, hero.position.z), new Vector2(npc.transform.position.x, npc.transform.position.z)):F2} gait={party.LastGait} vel={party.LastVelocity.magnitude:F1}");
            }
            // herói para: ele chega no lugar dele (atrás/ao lado)
            for (int i = 0; i < 40; i++) { party.TickFollow(0.05f, frozen: false); Physics.SyncTransforms(); }
            report.Add($"  parado 2s: dist={Vector2.Distance(new Vector2(hero.position.x, hero.position.z), new Vector2(npc.transform.position.x, npc.transform.position.z)):F2} gait={party.LastGait} andou={Vector3.Distance(startP, npc.transform.position):F1} m");
            ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.05f);
            ctrl.PartnerAnimator?.EvaluateGraphStepForBatch(0.05f);
            float sep = Vector2.Distance(new Vector2(hero.position.x, hero.position.z),
                new Vector2(npc.transform.position.x, npc.transform.position.z));
            report.Add($"seguir: dist herói↔Valerius={sep:F2} m, passo={party.LastGait}");
            report.Add(sep < 6.5f && sep > 0.9f ? "✓ acompanha sem atravessar o herói" : "⚠ distância fora do esperado durante a corrida");
            AimCamera(Vector3.Lerp(hero.position, npc.transform.position, 0.5f), 12.5f, 40f, 20f);
            Shot(party, destDir, "07_follow_hud_party_frame.png");
            DumpHudDiagnostics(party, report);
            var full = LastShot;
            SaveCrop(full, Path.Combine(destDir, "08_hud_party_frame_crop.png"), 0, Height - 250, 480, 250);

            // ===== 5) Lutando: inimigo mais próximo engajado; Valerius (Agressivo) corre até ele e golpeia =====
            session.Chapter01Trilogy.PartnerAi.Mode = PartnerAiMode.Aggressive;
            var wc = ctrl.WorldCombat;
            if (wc != null && wc.QaEngageNearestEnemy(60f, out Vector3 ePos, out string eName))
            {
                // leva o herói para perto do inimigo (como se tivesse andado até ele)
                Vector3 dir = (hero.position - ePos); dir.y = 0f; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back;
                hero.position = new Vector3(ePos.x + dir.x * 2.6f, hero.position.y, ePos.z + dir.z * 2.6f);
                ctrl.FaceHeroTowards(ePos);
                ctrl.SnapPartnerNearHero();
                Physics.SyncTransforms();
                int hp0 = wc.QaTickPartnerCombat(0f), hp = hp0;
                for (int i = 0; i < 70; i++)
                {
                    party.TickFollow(0.05f, frozen: false);
                    hp = wc.QaTickPartnerCombat(0.05f);
                    ctrl.PartnerAnimator?.EvaluateGraphStepForBatch(0.05f);
                    Physics.SyncTransforms();
                }
                float dE = Vector2.Distance(new Vector2(npc.transform.position.x, npc.transform.position.z), new Vector2(ePos.x, ePos.z));
                float dHero = Vector2.Distance(new Vector2(npc.transform.position.x, npc.transform.position.z), new Vector2(hero.position.x, hero.position.z));
                report.Add($"combate: Valerius↔herói {dHero:F2} m");
                Expect(dHero > 1.3f, "Valerius não empilha no herói ao lutar");
                report.Add($"combate: alvo={eName} HP {hp0}→{hp}, Valerius a {dE:F2} m do alvo, passo={party.LastGait}");
                Expect(dE < 4.5f, "Valerius foi até o inimigo (modo Agressivo)");
                Expect(hp < hp0, "golpes de Valerius tiraram HP do inimigo");
                // capta no meio do golpe
                wc.QaTickPartnerCombat(2.3f);
                ctrl.PartnerAnimator?.EvaluateGraphStepForBatch(0.22f);
                ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.05f);
                AimCamera((npc.transform.position + ePos + hero.position) / 3f, 10.5f, 40f, 32f);
                Shot(party, destDir, "09_valerius_fighting.png");
            }
            else report.Add("combate: nenhum inimigo vivo em 60 m (sem captura de luta)");

            report.Add("etapas: " + string.Join(" → ", flowStages));
            File.WriteAllLines(Path.Combine(destDir, "report.txt"), report);
            Debug.Log("[PartyJoinCaptureHarness] " + string.Join(" | ", report));
            _cam.targetTexture = null;
            _rt.Release();
        }

        private static Texture2D LastShot;

        private static void DumpHudDiagnostics(PartyCompanionDirector party, List<string> report)
        {
            var root = party.HudFrame != null ? party.HudFrame.Root : null;
            if (root == null) { report.Add("HUD: HudFrame/Root nulo"); return; }
            var canvas = root.GetComponentInParent<Canvas>(true);
            var corners = new Vector3[4];
            root.GetWorldCorners(corners);
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector3 a = cam != null ? cam.WorldToScreenPoint(corners[0]) : corners[0];
            Vector3 b = cam != null ? cam.WorldToScreenPoint(corners[2]) : corners[2];
            report.Add($"HUD frame: active={root.gameObject.activeInHierarchy} canvas={canvas?.name} mode={canvas?.renderMode} " +
                       $"scale={canvas?.scaleFactor:F2} size={((RectTransform)canvas.transform).rect.size} screen=({a.x:F0},{a.y:F0})-({b.x:F0},{b.y:F0})");
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isRootCanvas)
                    report.Add($"  canvas {c.name} active={c.gameObject.activeInHierarchy} order={c.sortingOrder} mode={c.renderMode} size={((RectTransform)c.transform).rect.size} scale={c.scaleFactor:F2}");
        }

        private static void Expect(bool ok, string what)
        {
            if (!ok) throw new Exception("Falhou: " + what);
            Debug.Log("[PartyJoinCaptureHarness] ✓ " + what);
        }

        private static void AimCamera(Vector3 focus, float dist, float pitch, float yaw)
        {
            _cam.fieldOfView = 38f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            _cam.transform.position = focus - (rot * Vector3.forward) * dist;
            _cam.transform.LookAt(focus + Vector3.up * 1.1f);
        }

        /// <summary>Overlay não sai no cam.Render(): passa todas as telas para ScreenSpaceCamera desta câmera.</summary>
        private static void PrepareCanvases()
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

        private static void Shot(PartyCompanionDirector party, string dir, string file)
        {
            party.ValeriusPortrait?.RenderNow(0.35f);
            party.HeroPortrait?.RenderNow(0.35f);
            party.RefreshHud();
            PrepareCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            if (LastShot != null) UnityEngine.Object.DestroyImmediate(LastShot);
            LastShot = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
            LastShot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            LastShot.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, file), LastShot.EncodeToPNG());
            Debug.Log("[PartyJoinCaptureHarness] " + file);
        }

        private static void SaveCrop(Texture2D full, string path, int x, int y, int w, int h)
        {
            w = Mathf.Clamp(w, 1, full.width - x);
            h = Mathf.Clamp(h, 1, full.height - y);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            crop.SetPixels(full.GetPixels(x, y, w, h));
            crop.Apply();
            File.WriteAllBytes(path, crop.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(crop);
        }
    }
}
