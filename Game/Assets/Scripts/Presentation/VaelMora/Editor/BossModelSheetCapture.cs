using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>Folha de clipes de cada modelo real (batch: -executeMethod ...BossModelSheetCapture.Run; saída em $VG_CAP_DIR):
    /// cada clipe em 3 quadros (início, ~impacto, fim) com o material URP real, LOD0, luz de três pontos e chão de referência.</summary>
    public static class BossModelSheetCapture
    {
        public static void Run()
        {
            int code = 0;
            try { Capture(System.Environment.GetEnvironmentVariable("VG_CAP_DIR") ?? "/var/tmp/phase3_assets/caps/models"); }
            catch (Exception e) { Debug.LogError("[ModelSheet] FALHA: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Capture(string dir)
        {
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
            var key = new GameObject("Key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.6f; key.transform.rotation = Quaternion.Euler(40f, -35f, 0f); key.shadows = LightShadows.Soft;
            var rim = new GameObject("Rim").AddComponent<Light>(); rim.type = LightType.Directional; rim.intensity = 0.8f; rim.color = new Color(0.6f, 0.8f, 1f); rim.transform.rotation = Quaternion.Euler(20f, 160f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.35f, 0.36f, 0.42f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 40f;
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit")); fm.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.32f)); floor.GetComponent<Renderer>().sharedMaterial = fm;
            const int W = 360, H = 400;
            foreach (var spec in VaelMoraBossModels.All)
            {
                var m = VaelMoraBossModel.Spawn(spec, null, Vector3.zero, Quaternion.Euler(0f, 200f, 0f));
                if (m == null) { Debug.LogError("[ModelSheet] sem modelo " + spec.Id); continue; }
                float h = spec.DesignHeight; floor.transform.localScale = Vector3.one * h * 0.6f;
                cam.orthographic = true; cam.orthographicSize = h * (spec.Id == "boss_serpente_cosmica" || spec.Id == "boss_rei_glob" ? 0.75f : 0.68f);
                cam.transform.position = new Vector3(h * 0.9f, h * 0.75f, -h * 2.2f); cam.transform.LookAt(new Vector3(0f, h * 0.48f, 0f)); cam.nearClipPlane = 0.05f; cam.farClipPlane = h * 20f;
                int cols = 3, rows = spec.Clips.Length;
                var sheet = new Texture2D(W * cols, H * rows, TextureFormat.RGB24, false);
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                for (int r = 0; r < rows; r++)
                {
                    string c = spec.Clips[r]; float len = m.ClipLength(c);
                    float imp = VaelMoraBossModels.ImpactSeconds(c);
                    float[] ts = { 0f, imp > 0f ? imp : len * 0.4f, len * 0.75f };
                    for (int k = 0; k < cols; k++)
                    {
                        foreach (AnimationState s in m.Anim) { s.enabled = s.name == c; s.weight = s.name == c ? 1f : 0f; }
                        m.Anim[c].time = ts[k]; m.Anim.Sample();
                        if (m.HasSoftBody) { m.SetInflate(c == "JatoBolhas" || c == "TudoQueAfunda" ? 1f : 0f); for (int i = 0; i < 40; i++) m.StepSoftBody(1f / 30f); }
                        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, W, H), k * W, (rows - 1 - r) * H);
                    }
                    Debug.Log($"[ModelSheet] {spec.Id} {c} len={len:0.00}s impact={imp:0.00}s");
                }
                cam.targetTexture = null; RenderTexture.active = null; sheet.Apply();
                File.WriteAllBytes(Path.Combine(dir, spec.Id + "_clips.png"), sheet.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sheet); rt.Release(); UnityEngine.Object.DestroyImmediate(m.gameObject);
            }
            Debug.Log("[ModelSheet] ok " + dir);
        }
    }
}
