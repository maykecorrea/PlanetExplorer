using System;
using System.IO;
using PlanetDiscover.Core.VaelMora;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>Captura da luta da Árvore Ancestral (batch: -executeMethod ...AncestralTreeCapture.Run; saída em $VG_CAP_DIR).</summary>
    public static class AncestralTreeCapture
    {
        public static void Run()
        {
            int code = 0;
            try { Capture(System.Environment.GetEnvironmentVariable("VG_CAP_DIR") ?? "/var/tmp/phase3_assets/caps/tree"); }
            catch (Exception e) { Debug.LogError("[TreeCap] FALHA: " + e); code = 1; }
            EditorApplication.Exit(code);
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
            var a = VaelMoraLayout.GiantTreeArena;
            ctrl.DebugTeleport(new Vector3(a.X + 5f, 30f, a.Z - 6.5f));
            ctrl.ChooseAttackTree();
            for (int i = 0; i < 120 && (ctrl.BossVideo == null || ctrl.BossVideo.Playing); i++) ctrl.DebugTickTreeBoss(1f / 30f); // intro em vídeo (placeholder em editor) até o crossfade
            Debug.Log($"[TreeCap] intro video placeholder={ctrl.BossVideo?.IsPlaceholder} len={ctrl.BossVideo?.Length} fight={(ctrl.TreeFight != null)}");
            ctrl.DebugTickTreeBoss(0.02f);
            var tree = new Vector3(a.X, ctrl.DebugHeroFeet.y, a.Z);

            void Tick(float s) { for (float t = 0f; t < s; t += 1f / 30f) ctrl.DebugTickTreeBoss(1f / 30f); }
            void Shot(string name, float back = 19f, float up = 11f)
            {
                var feet = ctrl.DebugHeroFeet; var away = (feet - tree); away.y = 0f; away.Normalize();
                cam.transform.position = feet + away * back + Vector3.up * up; cam.transform.LookAt(Vector3.Lerp(feet, tree, 0.35f) + Vector3.up * 3f); cam.fieldOfView = 62f;
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Debug.Log($"[TreeCap] {name} feet={ctrl.DebugHeroFeet} tree={tree} fx={TreeVfx.ActiveCount} budget={TreeVfx.LastBudgetScale:0.00} :: {TreeVfx.DebugDump()} gy={(Physics.Raycast(ctrl.DebugHeroFeet + Vector3.up * 5f, Vector3.down, out var hh, 20f) ? hh.point.y + " " + hh.collider.name : "none")}");
                UnityEngine.Object.DestroyImmediate(tex); rt.Release();
            }

            ctrl.DebugForceTreeSkill(TreeSkill.ErupcaoRaizes); Tick(1.2f); Shot("01_erupcao"); Shot("00_treant_placeholder", 34f, 14f);
            ctrl.DebugForceTreeSkill(TreeSkill.ChuvaFolhas); Tick(0.6f); Shot("02a_folhas_aviso"); Tick(1f); Shot("02b_folhas_estilhacos");
            ctrl.DebugForceTreeSkill(TreeSkill.ChamadoClareira); Tick(0.8f); Shot("03_chamado_soldados");
            ctrl.DebugForceTreeSkill(TreeSkill.MareRio); Tick(1.4f); Shot("04_mare", 20f, 12f);
            foreach (var s in ctrl.TreeFight.Soldiers) ctrl.TreeFight.DamageSoldier(s, 99999, null);
            ctrl.DebugForceTreeSkill(TreeSkill.AcoiteGalhos); Tick(1.75f); Shot("05_acoite_galho_preso");
            ctrl.Tree.ApplyDamageToBody(Mathf.CeilToInt(ctrl.Tree.MaxHp * 0.41f)); Tick(4f);
            Tick(1.5f); Shot("06a_especial_pulsos_lancas", 22f, 14f);
            for (int i = 0; i < 400 && !ctrl.TreeFight.CoreOpen; i++) Tick(1f / 30f);
            Tick(0.3f); Shot("06b_cerne_aberto");
            Debug.Log("[TreeCap] ok " + dir);
        }
    }
}
