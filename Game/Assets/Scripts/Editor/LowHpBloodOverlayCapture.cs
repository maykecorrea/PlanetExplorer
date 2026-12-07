using System;
using System.IO;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura o overlay de sangue em vida crítica no pico e no vale do pulso,
    /// em 1920×1080 e ultrawide 2560×1080, sobre um fundo de “gameplay”.
    /// Batch: -executeMethod PlanetDiscover.Editor.LowHpBloodOverlayCapture.Run
    /// Pasta: LOWHP_CAPTURE_DIR ou /var/tmp/lowhp_caps
    /// </summary>
    public static class LowHpBloodOverlayCapture
    {
        public static void Run()
        {
            string dest = Environment.GetEnvironmentVariable("LOWHP_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest))
                dest = "/var/tmp/lowhp_caps";
            Directory.CreateDirectory(dest);
            try
            {
                CaptureTo(dest);
                Debug.Log("[LowHpBloodOverlayCapture] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[LowHpBloodOverlayCapture] FALHA: " + ex);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void CaptureTo(string destDir)
        {
            LowHpBloodOverlay.ResetForTests();

            var frames = new[]
            {
                new Frame("peak_1080", 1920, 1080, LowHpBloodOverlayRules.Beat1Center, 0.05f),
                new Frame("valley_1080", 1920, 1080, 0.70f, 0.05f),
                new Frame("peak_ultrawide", 2560, 1080, LowHpBloodOverlayRules.Beat1Center, 0.04f),
                new Frame("valley_ultrawide", 2560, 1080, 0.70f, 0.04f),
                new Frame("peak_neardeath_1080", 1920, 1080, LowHpBloodOverlayRules.Beat1Center, 0.01f),
                new Frame("hidden_healthy_1080", 1920, 1080, LowHpBloodOverlayRules.Beat1Center, 1f)
            };

            foreach (var f in frames)
                CaptureFrame(destDir, f);

            LowHpBloodOverlay.ResetForTests();
        }

        private readonly struct Frame
        {
            public readonly string Name;
            public readonly int Width;
            public readonly int Height;
            public readonly float CycleT;
            public readonly float Hp;
            public Frame(string name, int w, int h, float cycleT, float hp)
            {
                Name = name; Width = w; Height = h; CycleT = cycleT; Hp = hp;
            }
        }

        private static void CaptureFrame(string destDir, Frame f)
        {
            var camGo = new GameObject("LowHpCapCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.13f, 0.11f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 80f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            // Chão / “mundo” simples atrás da UI, no estilo de uma clareira de Khar-Dûn.
            BuildBackdrop();

            var worldCanvasGo = new GameObject("LowHpCapWorldCanvas", typeof(Canvas), typeof(CanvasScaler));
            var worldCanvas = worldCanvasGo.GetComponent<Canvas>();
            worldCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            worldCanvas.worldCamera = cam;
            worldCanvas.planeDistance = 1.2f;
            worldCanvas.sortingOrder = 10;
            var scaler = worldCanvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(f.Width, f.Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            BuildFakeGameplayHud(worldCanvasGo.transform, f.Hp);

            var ov = LowHpBloodOverlay.Ensure();
            float rate = LowHpBloodOverlayRules.PulseRate(f.Hp);
            float time = f.CycleT / Mathf.Max(0.01f, rate);
            bool show = f.Hp <= LowHpBloodOverlayRules.EnterThreshold;
            ov.PreviewTick(f.Hp, time, show ? LowHpBloodOverlayRules.FadeSeconds : 0f, suppress: false, snapHide: !show);
            Canvas.ForceUpdateCanvases();

            // Força o canvas de sangue a renderizar no mesmo alvo (Screen Space Overlay usa a tela;
            // em batch 1×1 isso falha). Reaponta temporariamente para a câmara da captura.
            var bloodCanvas = ov.OverlayCanvas;
            var prevMode = bloodCanvas.renderMode;
            var prevCam = bloodCanvas.worldCamera;
            var prevOrder = bloodCanvas.sortingOrder;
            bloodCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            bloodCanvas.worldCamera = cam;
            bloodCanvas.planeDistance = 0.6f;
            bloodCanvas.sortingOrder = 200;
            bloodCanvas.enabled = show || ov.Visibility > 0.001f;
            Canvas.ForceUpdateCanvases();

            var rt = new RenderTexture(f.Width, f.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear
            };
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(f.Width, f.Height, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, f.Width, f.Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;

            string path = Path.Combine(destDir, "cap_" + f.Name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("[LowHpBloodOverlayCapture] " + path +
                      $"  hp={f.Hp:0.00} pulse={ov.LastPulse:0.000} alpha={ov.LastAlpha:0.000}");

            bloodCanvas.renderMode = prevMode;
            bloodCanvas.worldCamera = prevCam;
            bloodCanvas.sortingOrder = prevOrder;

            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            LowHpBloodOverlay.ResetForTests();
            UnityEngine.Object.DestroyImmediate(worldCanvasGo);
            UnityEngine.Object.DestroyImmediate(camGo);
            var backdrop = GameObject.Find("LowHpCapBackdrop");
            if (backdrop != null) UnityEngine.Object.DestroyImmediate(backdrop);
        }

        private static void BuildBackdrop()
        {
            var root = new GameObject("LowHpCapBackdrop");
            CreateQuad(root.transform, "Ground", new Vector3(0f, -2.2f, 8f), new Vector3(24f, 6f, 1f), new Color(0.22f, 0.28f, 0.16f));
            CreateQuad(root.transform, "Hill", new Vector3(-4.5f, 0.2f, 10f), new Vector3(8f, 5f, 1f), new Color(0.18f, 0.24f, 0.15f));
            CreateQuad(root.transform, "Rock", new Vector3(5.2f, -0.4f, 9f), new Vector3(4.5f, 3.2f, 1f), new Color(0.32f, 0.26f, 0.20f));
            CreateQuad(root.transform, "Sky", new Vector3(0f, 3.6f, 14f), new Vector3(28f, 8f, 1f), new Color(0.35f, 0.42f, 0.48f));
        }

        private static void CreateQuad(Transform parent, string name, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            var rend = go.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            if (rend != null && shader != null)
            {
                var mat = new Material(shader) { color = color };
                rend.sharedMaterial = mat;
            }
        }

        private static void BuildFakeGameplayHud(Transform canvas, float hp)
        {
            var barGo = new GameObject("FakeHpBar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(canvas, false);
            var rt = barGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.04f, 0.06f);
            rt.anchorMax = new Vector2(0.28f, 0.10f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            barGo.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.85f);
            barGo.GetComponent<Image>().raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barGo.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.02f, 0.18f);
            frt.anchorMax = new Vector2(0.02f + 0.96f * Mathf.Clamp01(hp), 0.82f);
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = hp <= 0.10f
                ? new Color(0.75f, 0.12f, 0.10f, 1f)
                : new Color(0.15f, 0.78f, 0.28f, 1f);
            fillGo.GetComponent<Image>().raycastTarget = false;
        }
    }
}
