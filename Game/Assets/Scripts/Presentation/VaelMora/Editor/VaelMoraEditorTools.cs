using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetDiscover.Core.VaelMora;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>
    /// Ferramentas de editor da Fase 3 (Vael-Mora): cria a cena, registra no Build Settings, gera ASSET_SLOTS_VAEL_MORA.md
    /// e tira capturas por zona em /var/tmp/vaelmora_caps/ (batchmode: -executeMethod ...VaelMoraEditorTools.BatchBuildAndCapture).
    /// </summary>
    public static class VaelMoraEditorTools
    {
        public static string CapsDir = "/var/tmp/vaelmora_caps/round2";

        [MenuItem("Planet Discover/Vael-Mora/Criar ou atualizar Scene_VaelMora")]
        public static void CreateOrUpdateScene()
        {
            // Determinístico: a cena só guarda Câmera + VaelMora_Runtime (o mundo é gerado em runtime com semente fixa).
            // Se já existe e é válida, NÃO regrava (regravar cria fileIDs novos → diff a cada build). Só garante o Build Settings.
            var full = Path.Combine(ProjectRoot, VaelMoraIds.ScenePath);
            if (File.Exists(full) && File.ReadAllText(full).Contains("AutoInitialize: 1"))
            {
                EnsureInBuildSettings(VaelMoraIds.ScenePath);
                Debug.Log("[VaelMora] Cena já existe e é válida — mantida sem regravar: " + VaelMoraIds.ScenePath);
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            cam.transform.position = new Vector3(250f, 12f, 40f);
            cam.farClipPlane = 1500f;
            var rt = new GameObject("VaelMora_Runtime");
            var ctrl = rt.AddComponent<VaelMoraSceneRuntimeController>();
            ctrl.AutoInitialize = true;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(ProjectRoot, VaelMoraIds.ScenePath)));
            EditorSceneManager.SaveScene(scene, VaelMoraIds.ScenePath);
            EnsureInBuildSettings(VaelMoraIds.ScenePath);
            Debug.Log("[VaelMora] Cena salva: " + VaelMoraIds.ScenePath);
        }

        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        public static string RepoRoot => Directory.GetParent(ProjectRoot).FullName;

        public static void EnsureInBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("Planet Discover/Vael-Mora/Abrir cena (dev)")]
        public static void OpenDevScene()
        {
            if (!EditorApplication.isPlaying) EditorSceneManager.OpenScene(VaelMoraIds.ScenePath, OpenSceneMode.Single);
            else VaelMoraFeature.TryLaunch();
        }

        [MenuItem("Planet Discover/Vael-Mora/Gerar ASSET_SLOTS_VAEL_MORA.md")]
        public static string WriteAssetSlotsDoc()
        {
            var md = VaelMoraAssetSlots.ToMarkdown();
            var path = Path.Combine(RepoRoot, "docs", "ASSET_SLOTS_VAEL_MORA.md");
            File.WriteAllText(path, md);
            Debug.Log("[VaelMora] " + path);
            return path;
        }

        // ------------------------------------------------------------------ capturas
        public static void BatchBuildAndCapture()
        {
            int code = 0;
            try
            {
                CreateOrUpdateScene();
                WriteAssetSlotsDoc();
                CaptureAll();
            }
            catch (Exception e) { Debug.LogError("[VaelMora] FALHA: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Vael-Mora/Capturas por zona")]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(CapsDir);
            EditorSceneManager.OpenScene(VaelMoraIds.ScenePath, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
            ctrl.PlayArrivalCutscene = false;
            ctrl.DebugAssumeGenesisCrystal = true;
            ctrl.InitializeRuntime();
            var cam = Camera.main;
            var brain = cam.GetComponent<CinemachineBrain>(); if (brain != null) brain.enabled = false;
            foreach (var v in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None)) v.enabled = false;
            var log = new List<string>();
            var w = ctrl.World;

            void Shot(string name, Vector3 pos, Vector3 lookAt, float fov = 55f)
            {
                cam.transform.position = pos; cam.transform.LookAt(lookAt); cam.fieldOfView = fov;
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(CapsDir, name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex); rt.Release();
                log.Add(name);
            }

            Vector3 W(float x, float y, float z) => new Vector3(x, y, z);
            ctrl.RefreshWorldFromProgress();
            Shot("00_overview_map", W(250f, 330f, -60f), W(250f, 0f, 270f), 60f);
            Shot("01_margem_destrocos", W(232f, 14f, 18f), W(258f, 2f, 80f));
            Shot("02_bosque_de_vidro", W(196f, 16f, 214f), W(150f, 4f, 262f));
            Shot("03_ruinas_afundadas", W(318f, 16f, 206f), W(356f, 2f, 252f));
            // Templo: Presente vs Passado (camadas)
            ctrl.Temple.Time.ForceLayer(TimeLayer.Presente); ctrl.ApplyLayerVisuals();
            Shot("04a_templo_presente", W(250f, 26f, 384f), W(250f, -1f, 428f));
            Shot("04d_templo_presente_interior", W(236f, 3.5f, 412f), W(252f, 2f, 436f), 62f);
            ctrl.Temple.Time.ForceLayer(TimeLayer.Passado); ctrl.ApplyLayerVisuals();
            Shot("04b_templo_passado", W(250f, 26f, 384f), W(250f, -1f, 428f));
            Shot("04c_templo_passado_interior", W(236f, 3.5f, 412f), W(252f, 2f, 436f), 62f);
            ctrl.Temple.Time.ForceLayer(TimeLayer.Presente); ctrl.ApplyLayerVisuals();
            Shot("05_clareira_gigante_arvore", W(100f, 26f, 228f), W(55f, 10f, 262f));
            Shot("06_covil_serpente_colosso", W(366f, 22f, 318f), W(450f, 60f, 440f), 62f);
            Shot("06b_covil_caminho_silencioso", W(366f, 6f, 282f), W(406f, 4f, 352f));
            // rodada 2: cabeça esculpida (mandíbula articulada, olhos em fenda emissivos, barbatanas, chifres) e placas do corpo
            var rig = w.SerpentRoot != null ? w.SerpentRoot.GetComponent<VaelMoraSerpentRig>() : null;
            if (rig != null)
            {
                var hp = rig.Heads[1].position; var hf = rig.Heads[1].forward; var hs = rig.Heads[1].right;
                Shot("06c_serpente_cabeca_close", hp + hf * 24f + hs * 12f + Vector3.up * 3f, hp, 45f);
                Shot("06d_serpente_tres_cabecas", hp + hf * 70f + Vector3.up * -18f, hp + Vector3.down * 10f, 55f);
                var bb = VaelMoraLayout.SerpentBodyBase;
                Shot("06e_serpente_corpo_placas", W(bb.X, 14f, bb.Z) + (W(VaelMoraLayout.SerpentAltar.X, 0f, VaelMoraLayout.SerpentAltar.Z) - W(bb.X, 0f, bb.Z)).normalized * 52f, W(bb.X, 18f, bb.Z), 50f);
            }
            Shot("07_abismo_superficie_pier", W(320f, 14f, 96f), W(380f, 0f, 120f));
            // Portão com linhas douradas reveladas e 2 chaves acesas (estado de demonstração só para a captura)
            ctrl.Progress.ApplyTempleSolved();
            ctrl.Progress.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.ConvencidoEmPaz);
            ctrl.Progress.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.VencidoEmCombate);
            ctrl.Progress.TryInsertKey(VaelMoraGuardian.GiganteArvore);
            ctrl.RefreshWorldFromProgress();
            Shot("08_portao_de_luz_linhas_douradas", W(250f, 40f, 170f), W(250f, 0f, 250f), 60f);
            // Labirinto 2.5D (vista lateral FOV 34, dist 16,5) e câmara do boss (~26)
            var o = w.LabyrinthOrigin;
            var hud0 = UnityEngine.Object.FindFirstObjectByType<VaelMoraHud>(); if (hud0 != null) hud0.Toast("", 0f);
            ctrl.DebugAbyssLook(true);
            Shot("09a_labirinto_entrada", o + W(22f, -46f, -26f), o + W(22f, -46f, 0f), 40f);
            Shot("09b_labirinto_meio_arcos", o + W(140f, -34f, -20f), o + W(140f, -34f, 0f), 36f);
            Shot("09c_labirinto_parede_secreta", o + W(196f, -16f, -16.5f), o + W(196f, -16f, 0f), 34f);
            // rodada 2: leitura no nível do chão com o grupo nadando (braçada procedural, corpo deitado)
            // corredor horizontal aberto (≥ 8 células livres seguidas) para o grupo nadar sem atravessar rocha
            float ex = 0f, ey = 0f; bool found = false;
            for (int r = 3; r < VaelMoraAbyssLabyrinth.Height - 1 && !found; r++)
                for (int c = 1; c + 8 < VaelMoraAbyssLabyrinth.Width && !found; c++)
                {
                    bool open = true;
                    for (int k = 0; k < 8 && open; k++) open = !VaelMoraWorldBuilder.IsBuiltRock(c + k, r) && VaelMoraAbyssLabyrinth.CharAt(c + k, r) != 'W';
                    if (open) { VaelMoraAbyssLabyrinth.CellCenter(c, r, out ex, out ey); found = true; }
                }
            ctrl.DebugSwimPartyAt(ex, ey, 5.5f, 0f, 60);
            var hpos = ctrl.Hero.position;
            Shot("09e_labirinto_nado_grupo", hpos + W(-3f, 1.2f, -13f), hpos + W(-3.5f, 0f, 0f), 42f);
            Shot("09f_nado_bracada_close", hpos + W(0.5f, 0.6f, -4.2f), hpos + W(0f, 0.2f, 0f), 38f);
            ctrl.DebugSwimPartyAt(ctrl.SwimX, ctrl.SwimY, 5.5f, 0f, 10); // outra fase da braçada
            hpos = ctrl.Hero.position;
            Shot("09g_nado_bracada_fase2", hpos + W(0.5f, 0.6f, -4.2f), hpos + W(0f, 0.2f, 0f), 38f);
            ctrl.DebugAbyssLook(false); // mapa inteiro: sem névoa de profundidade (vista de depuração do greybox)
            Shot("09d_labirinto_mapa_inteiro", o + W(128f, -30f, -230f), o + W(128f, -30f, 0f), 40f);
            ctrl.DebugAbyssLook(true);
            Shot("10_camara_slime_cosmico", w.BossChamberCenter + W(0f, 2f, -40f), w.BossChamberCenter, 40f);
            ctrl.DebugAbyssLook(false);
            w.GuardianArenaRoot.gameObject.SetActive(true);
            foreach (var rc in w.ArenaRootCovers) rc.gameObject.SetActive(true); // estado "Gigante em paz" para a captura
            var ac = w.GuardianArenaCenter;
            Shot("11a_arena_guardiao_layout", ac + W(0f, 52f, -46f), ac + W(0f, 0f, 2f), 60f);
            Shot("11b_arena_guardiao_chegada_portal", ac + W(0f, 3.2f, -26f), ac + W(0f, 4f, 0f), 58f);
            Shot("11c_arena_pilar_cobertura", ac + W(-12f, 2.5f, -16f), ac + W(0f, 5f, 0f), 55f);
            // HUD de diálogo (Tribunal) sobre o covil
            var hud = UnityEngine.Object.FindFirstObjectByType<VaelMoraHud>();
            if (hud != null)
            {
                ctrl.Tribunal.Begin(true, 2);
                var r = ctrl.Tribunal.CurrentRound;
                hud.ShowDialogue("Cabeça do Passado", "Tribunal das Três Cabeças — rodada 1/5", r.QuestionPt, ctrl.Tribunal.VisibleOptions().Select(x => x.TextPt).ToList(), 0.7f);
                Shot("12_hud_tribunal", W(400f, 8f, 350f), W(430f, 30f, 400f));
                hud.HideDialogue();
            }
            File.WriteAllText(Path.Combine(CapsDir, "placeholder_log.txt"), string.Join("\n", w.PlaceholderLog.Distinct()));
            File.WriteAllText(Path.Combine(CapsDir, "captures.txt"), string.Join("\n", log));
            Debug.Log("[VaelMora] capturas: " + log.Count);
        }
    }
}
