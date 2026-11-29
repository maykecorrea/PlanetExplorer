using System;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas do alinhamento das auras (t418u): golpe básico em 8 direções (vista isométrica do jogo,
    /// pitch 48° / yaw 45°) e efeitos de chão numa rampa de 18°. Só usa API pública que já existia em main,
    /// para rodar igual no "antes" e no "depois".
    /// Unity -batchmode -executeMethod PlanetDiscover.Editor.VfxAuraAlignmentCapture.Run (PD_AURA_CAPTURE_DIR=...)
    /// </summary>
    public static class VfxAuraAlignmentCapture
    {
        private const int W = 960, H = 720;
        private static readonly string[] DirNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        public static void Run()
        {
            string dest = Environment.GetEnvironmentVariable("PD_AURA_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = "/workspace/games/PlanetExplorer_CONTEXTO/auras_alinhamento/tmp";
            Directory.CreateDirectory(dest);
            int code = 0;
            try { CaptureTo(dest); Debug.Log("[AuraCapture] OK → " + dest); }
            catch (Exception ex) { Debug.LogError("[AuraCapture] FALHA: " + ex); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static Material Lit(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            return m;
        }

        private static GameObject Ground(Vector3 at, float tiltDeg, float yaw, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "CaptureGround";
            g.transform.position = at;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tiltDeg, 0f, 0f);
            g.transform.localScale = new Vector3(24f, 0.2f, 24f);
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        private static GameObject Hero(Material fallback)
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            GameObject h;
            if (prefab != null)
            {
                h = UnityEngine.Object.Instantiate(prefab);
                foreach (var a in h.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            }
            else
            {
                h = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                h.GetComponent<Renderer>().sharedMaterial = fallback;
                UnityEngine.Object.DestroyImmediate(h.GetComponent<Collider>());
            }
            foreach (var c in h.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            h.name = "CaptureHero";
            return h;
        }

        private static void CaptureTo(string dest)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.30f, 0.34f);
            var lightGo = new GameObject("Sun", typeof(Light));
            var sun = lightGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.93f, 0.82f);
            lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            var groundMat = Lit(new Color(0.36f, 0.27f, 0.19f));
            var heroMat = Lit(new Color(0.25f, 0.32f, 0.48f));
            var flat = Ground(new Vector3(0f, -0.1f, 0f), 0f, 0f, groundMat);
            var slope = Ground(new Vector3(60f, -0.1f, 0f), 18f, 30f, groundMat);
            var hero = Hero(heroMat);
            Physics.SyncTransforms();

            var camGo = new GameObject("AuraCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
            cam.allowHDR = true;

            var strike = CharacterActionProfileCatalog.GetSkillChoreography("skill_basic_strike");
            var rush = CharacterActionProfileCatalog.GetSkillChoreography("suc_rush");
            if (strike == null) throw new Exception("skill_basic_strike sem coreografia");

            // ── 8 direções no chão plano ──
            for (int i = 0; i < 8; i++)
            {
                float yaw = i * 45f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 feet = Vector3.zero;
                hero.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(dir));
                var fx = AetherMagicArtEffect3DController.SpawnNow(strike, feet, feet + dir * 1.6f);
                var runner = fx.GetComponent<MagicArtEffectRunner>();
                runner.TickForTests(0.17f);
                Shot(cam, feet, dest, $"dir{i}_{DirNames[i]}.png");
                UnityEngine.Object.DestroyImmediate(fx);
            }

            // ── rampa de 18°: golpe + anel de chão (suc_rush) + telegraph de área ──
            Vector3 sp = slope.transform.position + slope.transform.up * 0.1f;
            for (int i = 0; i < 8; i += 2)
            {
                float yaw = i * 45f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 feet = sp;
                if (Physics.Raycast(sp + Vector3.up * 3f, Vector3.down, out var hit, 10f)) feet = hit.point;
                hero.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(dir));
                Vector3 tgt = feet + dir * 1.6f;
                if (Physics.Raycast(tgt + Vector3.up * 3f, Vector3.down, out var th, 10f)) tgt = th.point;
                var fx = AetherMagicArtEffect3DController.SpawnNow(strike, feet, tgt);
                fx.GetComponent<MagicArtEffectRunner>().TickForTests(0.17f);
                GameObject fx2 = null;
                if (rush != null)
                {
                    fx2 = AetherMagicArtEffect3DController.SpawnNow(rush, feet, tgt);
                    fx2.GetComponent<MagicArtEffectRunner>().TickForTests(0.32f);
                }
                SkillWorldVfx.GroundTelegraph(feet - dir * 1.2f, 1.3f, new Color(1f, 0.55f, 0.15f), new Color(1f, 0.85f, 0.4f), 1.2f);
                Shot(cam, feet, dest, $"rampa_dir{i}_{DirNames[i]}.png");
                UnityEngine.Object.DestroyImmediate(fx);
                if (fx2 != null) UnityEngine.Object.DestroyImmediate(fx2);
                foreach (var d in UnityEngine.Object.FindObjectsByType<SkillVfxGroundDecal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(d.gameObject);
                foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(ps.gameObject);
            }
        }

        private static void Shot(Camera cam, Vector3 feet, string dest, string file)
        {
            Vector3 focus = feet + Vector3.up * 0.9f;
            Quaternion view = Quaternion.Euler(48f, 45f, 0f);
            cam.transform.position = focus - view * Vector3.forward * 9.5f;
            cam.transform.rotation = view;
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
            Debug.Log("[AuraCapture] " + file);
        }
    }
}
