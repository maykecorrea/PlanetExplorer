using System;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Folha de captura das barras de HP/MP (LiquidVitalBarView) no tamanho real do dock do HUD
    /// (largura (SkillBarWidth-26)/2) em 100%, 50%, 5% e 0%, em vários instantes da animação
    /// (frames para ver o movimento) e um recorte ampliado 3×. Usa só a API pública que já existia
    /// no main, então serve também para as capturas "antes".
    /// Batch: -executeMethod PlanetDiscover.Editor.VitalBarCaptureHarness.Run (saída: PD_BAR_CAPTURE_DIR)
    /// </summary>
    public static class VitalBarCaptureHarness
    {
        private static readonly float[] Fills = { 1f, 0.5f, 0.05f, 0f };
        private static readonly int[] HpMax = { 128, 128, 128, 128 };
        private static readonly int[] MpMax = { 44, 44, 44, 44 };

        public static void Run()
        {
            int code = 0;
            var log = new StringBuilder();
            try
            {
                string outDir = Environment.GetEnvironmentVariable("PD_BAR_CAPTURE_DIR");
                if (string.IsNullOrEmpty(outDir)) outDir = "/var/tmp/vital_bar_captures";
                Directory.CreateDirectory(outDir);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSheet(outDir, 1, "folha", new[] { 0f, 0.35f, 0.7f, 1.05f, 1.4f, 1.75f, 2.1f, 2.45f, 2.8f, 3.15f, 3.5f, 3.85f }, log);
                RenderSheet(outDir, 3, "zoom3x", new[] { 0f, 1.2f }, log);
            }
            catch (Exception e)
            {
                log.AppendLine("ERRO " + e);
                code = 1;
            }
            Debug.Log("[VitalBarCapture]\n" + log);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void RenderSheet(string outDir, int zoom, string tag, float[] times, StringBuilder log)
        {
            float barW = (InventorySidebarLayout.SkillBarWidth - 20f - 6f) * 0.5f;
            Vector2 barSize = LiquidVitalBarView.SizeForWidth(barW);
            float rowH = barSize.y + 18f;
            int w = Mathf.RoundToInt((barW * 2f + 6f + 120f + 32f) * zoom);
            int h = Mathf.RoundToInt((rowH * Fills.Length + 24f) * zoom);

            var camGo = new GameObject("BarCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.08f, 0.07f, 1f);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            var canvasGo = new GameObject("BarCanvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = zoom;

            // fundo: terreno arenoso escuro, parecido com a cratera, para julgar contraste
            var bg = new GameObject("Bg", typeof(RectTransform), typeof(RawImage));
            bg.transform.SetParent(canvasGo.transform, false);
            var bgRt = (RectTransform)bg.transform;
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<RawImage>().texture = BuildBackdrop();

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var hp = new LiquidVitalBarView[Fills.Length];
            var mp = new LiquidVitalBarView[Fills.Length];
            for (int i = 0; i < Fills.Length; i++)
            {
                float y = -(12f + i * rowH + 9f);
                var lbl = new GameObject("Lbl" + i, typeof(RectTransform), typeof(Text));
                lbl.transform.SetParent(canvasGo.transform, false);
                var lrt = (RectTransform)lbl.transform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f);
                lrt.pivot = new Vector2(0f, 1f);
                lrt.anchoredPosition = new Vector2(12f, y);
                lrt.sizeDelta = new Vector2(100f, barSize.y);
                var lt = lbl.GetComponent<Text>();
                lt.font = font; lt.fontSize = 18; lt.fontStyle = FontStyle.Bold;
                lt.alignment = TextAnchor.MiddleLeft; lt.color = new Color(0.9f, 0.85f, 0.7f);
                lt.text = Mathf.RoundToInt(Fills[i] * 100f) + "%";

                float x0 = 120f + 16f;
                hp[i] = LiquidVitalBarView.Build(canvasGo.transform, "Hp" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x0, y), barSize, LiquidVitalKind.Health, font, 11);
                mp[i] = LiquidVitalBarView.Build(canvasGo.transform, "Mp" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x0 + barW + 6f, y), barSize, LiquidVitalKind.Mana, font, 11);
            }
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < Fills.Length; i++) { hp[i].RefreshInsets(); mp[i].RefreshInsets(); }

            for (int k = 0; k < times.Length; k++)
            {
                for (int i = 0; i < Fills.Length; i++)
                {
                    Push(hp[i], Fills[i], HpMax[i], times[k]);
                    Push(mp[i], Fills[i], MpMax[i], times[k] + 0.37f);
                }
                Canvas.ForceUpdateCanvases();
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var shot = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                shot.Apply();
                RenderTexture.active = prev;
                string file = $"barras_{tag}_t{k:00}.png";
                File.WriteAllBytes(Path.Combine(outDir, file), shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
                log.AppendLine($"shot {file} {w}x{h} t={times[k]:0.00}s barW={barW:0.0} barH={barSize.y:0.0}");
            }

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(canvasGo);
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void Push(LiquidVitalBarView v, float fill, int max, float t)
        {
            var bar = new DelayedVitalBarModel(fill);
            var fx = new LiquidVitalFxModel();
            fx.Snap(fill);
            fx.Step(bar, 1f / 60f, false);
            int cur = Mathf.RoundToInt(fill * max);
            v.Apply(bar, fx, cur + " / " + max, false);
            if (v.LiquidMaterial != null)
            {
                v.LiquidMaterial.SetFloat("_AnimTime", t);
                v.LiquidMaterial.SetFloat("_Flash", 0f);
                v.LiquidMaterial.SetFloat("_LowPulse", 0f);
                v.LiquidMaterial.SetFloat("_Slosh", 0f);
            }
            v.SetBasePosition(v.Root.anchoredPosition);
        }

        private static Texture2D BuildBackdrop()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float v = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.6f + Mathf.PerlinNoise(x * 0.17f, y * 0.17f) * 0.4f;
                px[y * n + x] = new Color32((byte)(60 + v * 70), (byte)(44 + v * 50), (byte)(30 + v * 30), 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
