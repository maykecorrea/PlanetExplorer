using System;
using System.IO;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// fix/chest-scale-goldmist: capturas do Baú M (Cenário A) ao lado do herói, no ângulo da câmera do jogo
    /// (pitch 38°, yaw -35°): fechado, abrindo (burst) e aberto (névoa dourada em loop).
    /// Unity -batchmode -executeMethod PlanetDiscover.EditorTools.ChestGoldMistCaptureHarness.CaptureBatch
    /// Saída: $PD_CHEST_CAPTURE_DIR (padrão /workspace/games/PlanetExplorer_CONTEXTO/bau_3d).
    /// </summary>
    public static class ChestGoldMistCaptureHarness
    {
        private const int W = 1600, H = 900;
        private const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioA.unity";
        private const string SocketName = "Socket_Chest_M";

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PD_CHEST_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = "/workspace/games/PlanetExplorer_CONTEXTO/bau_3d";
            Directory.CreateDirectory(dest);
            int code = 0;
            try { CaptureTo(dest); Debug.Log("[ChestCapture] OK → " + dest); }
            catch (Exception ex) { Debug.LogError("[ChestCapture] FALHA: " + ex); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Captura/Baú fechado x aberto + névoa dourada")]
        public static void CaptureFromMenu() => CaptureTo("/workspace/games/PlanetExplorer_CONTEXTO/bau_3d");

        public static void CaptureTo(string dest)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Camera cam = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (cam == null && c.name == "Main Camera") cam = c;
                else c.enabled = false;
            }
            if (cam == null) cam = new GameObject("ChestCaptureCam", typeof(Camera)).GetComponent<Camera>();
            cam.allowHDR = true;
            var urp = cam.GetUniversalAdditionalCameraData();
            if (urp != null) urp.renderPostProcessing = true;

            var socket = GameObject.Find(SocketName);
            if (socket == null) throw new Exception(SocketName + " não encontrado");

            // Mesmo hookup do KharDunSceneRuntimeController (colisor + interativo + luz convidativa + modelo aberto).
            var t = socket.transform;
            var col = socket.GetComponent<BoxCollider>();
            if (col == null) col = socket.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(1.6f, 1.3f, 1.4f);
            var inter = socket.GetComponent<TreasureChestInteractable3D>();
            if (inter == null) inter = socket.AddComponent<TreasureChestInteractable3D>();
            var lg = new GameObject("ChestGlowLight");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.55f, 0.90f, 1.00f);
            glow.intensity = 3.2f;
            glow.range = 6.5f;
            inter.Configure(SocketName, TreasureChestKind.Common, "Baú do Tesouro", t, null, glow, null);
            TreasureChestWorldController.TryAttachOpenModel(inter);
            if (inter.ClosedModelRoot == null || inter.OpenModelRoot == null)
                throw new Exception("fechado/aberto não ligados ao socket");

            TreasureChestModelFit.TryGetMeshBoundsIn(inter.ClosedModelRoot, null, out var cb);
            TreasureChestModelFit.TryGetMeshBoundsIn(inter.OpenModelRoot, null, out var ob);
            File.WriteAllText(Path.Combine(dest, "bounds.txt"),
                $"fechado: size {cb.size} min {cb.min} escala-mundo {inter.ClosedModelRoot.lossyScale.x:F3}\n" +
                $"aberto : size {ob.size} min {ob.min} escala-mundo {inter.OpenModelRoot.lossyScale.x:F3}\n" +
                $"colisor: center {col.center} size {col.size}\n");

            // Herói ao lado do baú (à direita da câmera), pousado no chão.
            float yaw = -35f, pitch = 38f;
            Quaternion camRot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 right = camRot * Vector3.right; right.y = 0f; right.Normalize();
            Vector3 fwd = camRot * Vector3.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 chestPos = t.position;
            Vector3 heroPos = chestPos + right * 2.3f - fwd * 0.4f;
            heroPos.y = GroundY(heroPos, chestPos.y);
            GameObject hero = SpawnHero(heroPos, Quaternion.LookRotation(-right + fwd * -0.6f, Vector3.up));

            Vector3 focus = (chestPos + heroPos) * 0.5f;
            // fechado
            inter.SetOpenedVisual(false);
            Shot(cam, focus, yaw, pitch, 13f, dest, "bau_fechado_heroi.png");

            // abrindo: troca + sopro de névoa (0,9 s depois)
            inter.IsOpened = true;
            inter.ApplyOpenedModelSwap(true, playImpactFx: true);
            var mist = inter.GoldMist;
            if (mist == null) throw new Exception("névoa não criada");
            if (inter.GlowLight != null) inter.GlowLight.enabled = false;
            var hinge = inter.OpenModelRoot.GetComponent<ChestLidHinge>();
            Advance(mist, hinge, 0.2f);
            Shot(cam, chestPos, yaw, pitch, 8.5f, dest, "bau_abrindo_tampa_close.png");
            Advance(mist, hinge, 0.7f);
            Shot(cam, focus, yaw, pitch, 13f, dest, "bau_aberto_burst_heroi.png");

            // aberto em regime (loop suave)
            Advance(mist, hinge, 5.5f);
            Shot(cam, focus, yaw, pitch, 13f, dest, "bau_aberto_nevoa_heroi.png");
            Advance(mist, hinge, 1.3f);
            Shot(cam, chestPos, yaw, pitch, 8.5f, dest, "bau_aberto_nevoa_close.png");

            // fechado em close no mesmo enquadramento (comparação de tamanho)
            inter.SetOpenedVisual(false);
            Shot(cam, chestPos, yaw, pitch, 8.5f, dest, "bau_fechado_close.png");

            if (hero != null) UnityEngine.Object.DestroyImmediate(hero);
        }

        private static void Advance(ChestGoldMistVfx mist, ChestLidHinge hinge, float seconds)
        {
            const float dt = 1f / 30f;
            int n = Mathf.CeilToInt(seconds / dt);
            for (int i = 0; i < n; i++)
            {
                mist.Step(dt, simulateParticles: true);
                hinge?.Step(dt);
            }
        }

        private static float GroundY(Vector3 p, float fallback)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 60f)) return hit.point.y;
            return fallback;
        }

        private static GameObject SpawnHero(Vector3 pos, Quaternion rot)
        {
            try
            {
                var prefab = Resources.Load<GameObject>(GameSettingsManager.GetHeroModelResourcePath());
                if (prefab == null) return null;
                var go = UnityEngine.Object.Instantiate(prefab);
                go.transform.SetPositionAndRotation(pos, rot);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                var idle = HeroAnimationController.LoadClipByResourceName("parado");
                if (idle != null) idle.SampleAnimation(go, 0.3f);
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b))
                    go.transform.position += Vector3.up * (pos.y - b.min.y);
                return go;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ChestCapture] herói não instanciado: " + ex.Message);
                return null;
            }
        }

        private static void Shot(Camera cam, Vector3 focus, float yaw, float pitch, float dist, string dest, string file)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.position = focus - (rot * Vector3.forward) * dist;
            cam.transform.LookAt(focus + Vector3.up * 1.1f);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(dest, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[ChestCapture] " + file);
        }
    }
}
