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
        public const string CapsDir = "/var/tmp/vaelmora_caps";

        [MenuItem("Planet Discover/Vael-Mora/Criar ou atualizar Scene_VaelMora")]
        public static void CreateOrUpdateScene()
        {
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
            ctrl.DebugAbyssLook(false); // mapa inteiro: sem névoa de profundidade (vista de depuração do greybox)
            Shot("09d_labirinto_mapa_inteiro", o + W(128f, -30f, -230f), o + W(128f, -30f, 0f), 40f);
            ctrl.DebugAbyssLook(true);
            Shot("10_camara_slime_cosmico", w.BossChamberCenter + W(0f, 2f, -40f), w.BossChamberCenter, 40f);
            ctrl.DebugAbyssLook(false);
            w.GuardianArenaRoot.gameObject.SetActive(true);
            Shot("11_arena_guardiao_cristal_placeholder", w.GuardianArenaCenter + W(0f, 10f, -30f), w.GuardianArenaCenter + W(0f, 3f, 10f));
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
