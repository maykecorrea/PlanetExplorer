using System;
using System.IO;
using PlanetDiscover.Core.VaelMora;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>Captura da luta do Rei Glob (batch: -executeMethod ...GlobKingCapture.Run; saída em $VG_CAP_DIR).</summary>
    public static class GlobKingCapture
    {
        public static void Run()
        {
            int code = 0;
            try { Capture(System.Environment.GetEnvironmentVariable("VG_CAP_DIR") ?? "/var/tmp/phase3_assets/caps/glob"); }
            catch (Exception e) { Debug.LogError("[GlobCap] FALHA: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        private static string GlobDbg(VaelMoraSceneRuntimeController ctrl)
        {
            var m = ctrl.GlobModel; if (m == null) return "model=null";
            var b = new Bounds(); bool first = true;
            foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            var mpb = new MaterialPropertyBlock(); var r0 = m.GetComponentInChildren<SkinnedMeshRenderer>(); r0.GetPropertyBlock(mpb);
            return $"rim={m.Rim:0.00} hasRim={m.HasRim} mpbRim={mpb.GetFloat("_RimStrength"):0.00} mats={r0.sharedMaterials.Length} bounds={b.center} size={b.size} anim={m.Current}";
        }

        public static void Capture(string dir)
        {
            Directory.CreateDirectory(dir);
            VaelMoraEditorTools.CreateOrUpdateScene();
            EditorSceneManager.OpenScene(VaelMoraIds.ScenePath, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
            ctrl.PlayArrivalCutscene = false;
            ctrl.InitializeRuntime();
            ctrl.DebugGodMode = true;
            var cam = Camera.main;
            var brain = cam.GetComponent<CinemachineBrain>(); if (brain != null) brain.enabled = false;
            foreach (var v in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None)) v.enabled = false;
            ctrl.DebugEnterGlobArena(-12f, -9f);
            ctrl.DebugTickGlob(0.02f);
            var F = ctrl.GlobCombat;

            void Tick(float s) { for (float t = 0f; t < s; t += 1f / 30f) ctrl.DebugTickGlob(1f / 30f); }
            void Shot(string name, float dist = 44f)
            {   // câmera lateral 2.5D como a VCam da câmara (olha +Z), centrada como a referência
                var c = ctrl.DebugGlobWorld(1f, 0f); var hero = ctrl.DebugGlobWorld(ctrl.DebugGlobArenaPos.x, ctrl.DebugGlobArenaPos.y);
                cam.transform.position = Vector3.Lerp(hero, c, 0.7f) - Vector3.forward * dist; cam.transform.rotation = Quaternion.identity; cam.fieldOfView = 36f;
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Debug.Log($"[GlobCap] {name} hero={ctrl.DebugGlobArenaPos} form={F.Form} hp={F.Hp}/{F.MaxHp} skill={F.Current} boss=({F.BossX:0.0},{F.BossY:0.0}) fx={TreeVfx.ActiveCount} {GlobDbg(ctrl)}");
                UnityEngine.Object.DestroyImmediate(tex); rt.Release();
            }
            void Wait() { for (int i = 0; i < 400 && F.Current != GlobSkill.Nenhuma; i++) Tick(1f / 30f); }

            Shot("00_arena");
            ctrl.DebugForceGlobSkill(GlobSkill.ChuvaSucata); Tick(0.7f); Shot("01a_chuva_aviso"); Tick(0.5f); Shot("01b_chuva_queda"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.Arrancada); Tick(1.3f); Shot("02_arrancada"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.Vortice); Tick(1.5f); Shot("03_vortice"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.JatoBolhas); Tick(2f); Shot("04_jato_bolhas"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.Esmagamento); Tick(0.7f); Shot("05a_esmagamento_silhueta"); Tick(0.9f); Shot("05b_esmagamento_ondas"); Wait();
            F.Damage(Mathf.CeilToInt(F.MaxHp * 0.52f / GlobKingFight.ArmorMultiplier));
            for (int i = 0; i < 600 && F.Current != GlobSkill.TudoQueAfunda; i++) Tick(1f / 30f);
            Tick(2.2f); Shot("06a_especial_vigas"); 
            for (int i = 0; i < 600 && !F.CoreExposed; i++) Tick(1f / 30f);
            Tick(0.3f); Shot("06b_nucleo_exposto");
            F.Damage(999999); for (int i = 0; i < 400 && F.Form == 1; i++) Tick(1f / 30f);
            Tick(1.5f); Shot("07_forma_12x");
            ctrl.DebugForceGlobSkill(GlobSkill.ChuvaSucata); Tick(0.7f); Shot("07b_12x_chuva_carmesim"); Wait();
            // titã 12x fora do quadro: cada ataque precisa continuar legível pelos avisos/efeitos
            ctrl.DebugForceGlobSkill(GlobSkill.Arrancada); Tick(0.2f); Shot("08a_12x_arrancada_aviso"); Tick(0.8f); Shot("08a2_12x_arrancada_aviso_0.3s_antes"); Tick(0.8f); Shot("08b_12x_arrancada"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.Vortice); Tick(1.5f); Shot("09_12x_vortice"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.JatoBolhas); Tick(2f); Shot("10_12x_jato_bolhas"); Wait();
            ctrl.DebugForceGlobSkill(GlobSkill.Esmagamento); Tick(0.7f); Shot("11a_12x_esmagamento_silhueta"); Tick(0.9f); Shot("11b_12x_esmagamento_ondas"); Wait();
            Debug.Log("[GlobCap] ok " + dir);
        }
    }
}
