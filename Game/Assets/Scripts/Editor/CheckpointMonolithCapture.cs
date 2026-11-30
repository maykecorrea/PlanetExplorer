using System;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Capturas do Monólito de Checkpoint ao lado do herói, no ângulo da câmera tática do jogo (pitch/yaw/FOV da cena).
    /// Batch: -executeMethod PlanetDiscover.EditorTools.CheckpointMonolithCapture.CaptureBatch  (env PD_CHKVIS_OUT)
    /// </summary>
    public static class CheckpointMonolithCapture
    {
        private const int W = 1600, H = 900;
        private const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioA.unity";

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PD_CHKVIS_OUT");
            if (string.IsNullOrEmpty(dest)) dest = "/workspace/games/PlanetExplorer_CONTEXTO/checkpoint_3d";
            string sock = Environment.GetEnvironmentVariable("PD_CHKVIS_SOCKET");
            if (string.IsNullOrEmpty(sock)) sock = "Socket_Checkpoint_B";
            Directory.CreateDirectory(dest);
            int code = 0;
            try { CaptureTo(dest, sock); Debug.Log("[CheckpointCapture] OK → " + dest); }
            catch (Exception e) { Debug.LogError("[CheckpointCapture] FALHA: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void CaptureTo(string dest, string socketName)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sockGo = GameObject.Find(socketName) ?? throw new Exception("socket não encontrado: " + socketName);
            var mono = CheckpointMonolithVisual.FindOn(sockGo.transform) ?? throw new Exception("sem monólito em " + socketName);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            Camera cam = ctrl != null && ctrl.TacticalCamera != null ? ctrl.TacticalCamera : Camera.main;
            if (cam == null) throw new Exception("sem câmera tática");
            foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != cam) c.enabled = false;
            float pitch = ctrl != null ? ctrl.CameraPitchDegrees : 38f;
            float yaw = -35f;

            // herói ao lado (mesmo modelo/altura do jogo), virado para o monólito
            Vector3 basePos = mono.transform.position;
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = yawRot * Vector3.right, fwd = yawRot * Vector3.forward;
            Vector3 heroPos = basePos - right * 2.3f - fwd * 0.6f;
            heroPos.y = CheckpointMonolithBaker.GroundYUnder(heroPos, 0.01f, mono.gameObject);
            var hero = SpawnHero(heroPos, basePos);

            Debug.Log($"[CheckpointCapture] {socketName} monólito em {basePos}, herói em {heroPos}, pitch {pitch} fov {cam.fieldOfView}");
            Vector3 focus = (basePos + heroPos) * 0.5f;

            Physics.SyncTransforms();
            foreach (var a in mono.GetComponentsInChildren<VfxGroundAnchor>(true))
            {
                a.Snap();
                Debug.Log($"[CheckpointCapture] anel ancorado em {a.transform.position} normal {a.GroundNormal}");
            }
            mono.SetActivated(false, instant: true);
            Step(mono, 2.0f);
            Shot(cam, focus, pitch, yaw, 14f, dest, "00_aquecimento.png"); // 1º render sai escuro (sombras/exposição): descartado
            File.Delete(Path.Combine(dest, "00_aquecimento.png"));
            Shot(cam, focus, pitch, yaw, 14f, dest, "01_inativo_zoom_jogo.png");
            Shot(cam, focus, pitch, yaw, 24f, dest, "02_inativo_camera_padrao.png");
            Shot(cam, basePos + Vector3.up * 0.2f, 24f, yaw + 20f, 7.5f, dest, "03_inativo_perto.png");

            mono.SetActivated(true, instant: false);
            Step(mono, 0.35f);
            Shot(cam, focus, pitch, yaw, 14f, dest, "04_ativando_clarao.png");
            Step(mono, 2.6f);
            Shot(cam, focus, pitch, yaw, 14f, dest, "05_ativado_zoom_jogo.png");
            Shot(cam, focus, pitch, yaw, 24f, dest, "06_ativado_camera_padrao.png");
            Shot(cam, basePos + Vector3.up * 0.2f, 24f, yaw + 20f, 7.5f, dest, "07_ativado_perto.png");
            Step(mono, 0.75f);
            Shot(cam, focus, pitch, yaw, 14f, dest, "08_ativado_pulso_b.png");

            if (hero != null) UnityEngine.Object.DestroyImmediate(hero);
        }

        private static GameObject SpawnHero(Vector3 pos, Vector3 lookAt)
        {
            var p = CharacterActionProfileCatalog.GetProfile("hero_prince_anu");
            string path = p != null && !string.IsNullOrEmpty(p.ModelResourcePath) ? p.ModelResourcePath : "Models/Characters/Hero_Male_Base";
            var prefab = Resources.Load<GameObject>(path) ?? Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            if (prefab == null) { Debug.LogWarning("[CheckpointCapture] herói não encontrado"); return null; }
            var go = UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters);
            var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile("hero_prince_anu", false);
            anim.EvaluateGraphStepForBatch(0.05f);
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            go.transform.position = new Vector3(pos.x, pos.y + foot, pos.z);
            Vector3 d = lookAt - pos; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(0f, -35f, 0f);
            return go;
        }

        private static void Step(CheckpointMonolithVisual m, float seconds)
        {
            const float dt = 1f / 30f;
            for (float t = 0f; t < seconds; t += dt) m.StepForCapture(dt);
        }

        private static void Shot(Camera cam, Vector3 focus, float pitch, float yaw, float dist, string dest, string file)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.position = focus - (rot * Vector3.forward) * dist;
            cam.transform.LookAt(focus + Vector3.up * 1.1f);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            var prevT = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = prevT;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(dest, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[CheckpointCapture] " + file);
        }
    }
}
