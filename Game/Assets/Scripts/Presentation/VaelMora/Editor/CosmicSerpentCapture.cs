using System;
using System.IO;
using PlanetDiscover.Core.VaelMora;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>Captura da luta da Serpente Cósmica (batch: -executeMethod ...CosmicSerpentCapture.Run; saída em $VG_CAP_DIR).</summary>
    public static class CosmicSerpentCapture
    {
        public static void Run()
        {
            int code = 0;
            try { Capture(System.Environment.GetEnvironmentVariable("VG_CAP_DIR") ?? "/var/tmp/phase3_assets/caps/serpent"); }
            catch (Exception e) { Debug.LogError("[SerpCap] FALHA: " + e); code = 1; }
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
            var al = VaelMoraLayout.SerpentAltar;
            ctrl.DebugTeleport(new Vector3(al.X, 60f, al.Z));
            ctrl.SerpentFight.BeginFight(false);
            ctrl.DebugTickSerpent(0.02f);
            // herói entra andando pela praça e sobe os degraus do altar pela mesma regra do jogo (TryMove), sem teleporte para dentro do altar
            Physics.SyncTransforms();
            ctrl.DebugTeleport(ctrl.DebugSerpentLocalToWorld(2f, -14f) + Vector3.up * 3f);
            var walkFrom = ctrl.DebugHeroFeet; var walkDir = ctrl.DebugSerpentLocalToWorld(2f, -5f) - ctrl.DebugSerpentLocalToWorld(2f, -14f); walkDir.y = 0f;
            for (int i = 0; i < 36; i++) ctrl.DebugWalk(walkDir / 36f);
            float gy = VaelMoraWorldBuilder.TerrainHeight(VaelMoraLayout.SerpentAltar.X, VaelMoraLayout.SerpentAltar.Z);
            Debug.Log($"[SerpCap] walk from={walkFrom} to={ctrl.DebugHeroFeet} aboveTerrain={ctrl.DebugHeroFeet.y - gy:0.00} expectedStep={VaelMoraSceneRuntimeController.SerpentAltarTop(5.4f):0.00}");
            var F = ctrl.SerpentCombat;

            void Tick(float s) { for (float t = 0f; t < s; t += 1f / 30f) ctrl.DebugTickSerpent(1f / 30f); }
            void Shot(string name, float back = 13f, float up = 28f)
            {
                var feet = ctrl.DebugHeroFeet; var fwd = ctrl.DebugSerpentLocalToWorld(0f, 1f) - ctrl.DebugSerpentLocalToWorld(0f, 0f); fwd.y = 0f; fwd.Normalize();
                cam.transform.position = back < 0f ? ctrl.DebugSerpentLocalToWorld(0f, 0f, 90f) : ctrl.DebugSerpentLocalToWorld(-30f, 2f - back * 0.3f, up * 0.6f); cam.transform.LookAt(back < 0f ? ctrl.DebugSerpentLocalToWorld(0f, 0.5f, 0f) : ctrl.DebugSerpentLocalToWorld(0f, 4f, 8f)); cam.fieldOfView = 62f;
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Debug.Log($"[SerpCap] {name} feet={ctrl.DebugHeroFeet} hp={F.Hp}/{F.MaxHp} skill={F.Current} stage={F.SpecialStage} fx={TreeVfx.ActiveCount} :: {TreeVfx.DebugDump()}");
                UnityEngine.Object.DestroyImmediate(tex); rt.Release();
            }
            // câmera do jogo (mesma regra do runtime): recua/sobe até herói + cabeças + corpo caberem no quadro
            var pts = new System.Collections.Generic.List<Vector3>();
            void ShotGame(string name)
            {
                var feet = ctrl.DebugHeroFeet; var sm = ctrl.SerpentModel; pts.Clear(); sm.FramingPoints(pts); pts.Add(feet + Vector3.up * 2f);
                var to = sm.transform.position - feet; float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float s = VaelMoraSceneRuntimeController.SerpentFrameFit(feet, yaw, pts, 16f / 9f);
                VaelMoraSceneRuntimeController.SerpentCamPose(feet, yaw, s, out var pos, out var rot);
                cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = VaelMoraSceneRuntimeController.SerpentCamFov;
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, "cam_" + name + ".png"), tex.EncodeToPNG());
                Debug.Log($"[SerpCap] cam_{name} fit={s:0.00} pos={pos}");
                UnityEngine.Object.DestroyImmediate(tex); rt.Release();
            }
            void Wait() { for (int i = 0; i < 300 && F.Current != CosmicSerpentSkill.Nenhuma; i++) Tick(1f / 30f); }

            Shot("00_visao_geral", 45f, 35f); ShotGame("00_repouso"); Shot("00b_topo", -1f, 0f); Tick(0.5f);
            ctrl.DebugForceSerpentSkill(CosmicSerpentSkill.BoteSeco); Tick(0.6f); Shot("01a_bote_finta"); Tick(0.45f); Shot("01b_bote"); ShotGame("01b_bote"); Wait();
            ctrl.DebugForceSerpentSkill(CosmicSerpentSkill.MarteloDePedra); Tick(1.35f); Shot("02_martelo_cabeca_baixa"); ShotGame("02_martelo_cabeca_baixa"); Wait();
            ctrl.DebugForceSerpentSkill(CosmicSerpentSkill.GotejoCorrosivo); Tick(0.9f); Shot("03_gotejo"); Wait();
            ctrl.DebugForceSerpentSkill(CosmicSerpentSkill.SoproDeOzonio); Tick(1.3f); Shot("04_sopro"); ShotGame("04_sopro"); Wait();
            ctrl.DebugForceSerpentSkill(CosmicSerpentSkill.CercoTresLinguas); Tick(0.9f); Shot("05a_cerco_aviso"); Tick(0.45f); Shot("05b_cerco"); ShotGame("05b_cerco"); Wait();
            F.Damage(SerpentSide.Esquerda, Mathf.CeilToInt(F.MaxHp * 0.36f / CosmicSerpentFight.ScaleArmor));
            for (int i = 0; i < 600 && F.SpecialStage < 2; i++) Tick(1f / 30f);
            Tick(0.5f); Shot("06a_juizo_inundacao"); ShotGame("06a_juizo_inundacao");
            for (int i = 0; i < 600 && !F.MidDownIsSpecialWindow; i++) Tick(1f / 30f);
            Tick(0.3f); Shot("06b_juizo_cabeca_caida");
            Debug.Log("[SerpCap] grade=" + ctrl.SerpentGradeActive); Debug.Log("[SerpCap] ok " + dir);
        }
    }
}
