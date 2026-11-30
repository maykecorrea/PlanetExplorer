using System;
using System.IO;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura os toasts de Cristal de Vida e de Mana em 1920×1080,
    /// sobre um fundo de cena do jogo + a HUD real (quando os PNGs existem).
    /// Batch: -executeMethod PlanetDiscover.Editor.VitalCrystalHintCaptureHarness.Capture
    /// Saída: /workspace/games/PlanetExplorer_CONTEXTO/dicas_cristal/
    /// </summary>
    public static class VitalCrystalHintCaptureHarness
    {
        public const string DestDir = "/workspace/games/PlanetExplorer_CONTEXTO/dicas_cristal";
        public const int Width = 1920;
        public const int Height = 1080;

        const string SceneBackdrop =
            "/workspace/games/PlanetExplorer_CONTEXTO/zoneA_v2/v22/depois/A_5_aberta_camera_jogo.png";
        const string HudOverlay =
            "/workspace/games/PlanetExplorer_CONTEXTO/atalhos_neon/depois/atalhos_fechado_1920x1080.png";

        public static void Capture()
        {
            int rc = 0;
            try
            {
                Directory.CreateDirectory(DestDir);
                RenderBoth();
                Debug.Log("[VitalCrystalHintCapture] wrote " + DestDir);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VitalCrystalHintCapture] FALHA: " + ex);
                rc = 1;
            }

            if (Application.isBatchMode)
                EditorApplication.Exit(rc);
            else if (rc != 0)
                throw new InvalidOperationException("Falha na captura das dicas de cristal.");
        }

        static void RenderBoth()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("HintCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.10f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            rt.Create();
            cam.targetTexture = rt;

            var canvasGo = new GameObject("HintCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bool hasHudPlate = PlaceBackdrop(canvasGo.transform);
            if (!hasHudPlate)
                BuildFakeVitals(canvasGo.transform, font);

            var overlay = VitalCrystalHintOverlay.Build(canvasGo.transform, font);

            overlay.HideImmediateForCapture();
            overlay.ShowImmediateForCapture(CrystalHintKind.Life, "R");
            Flush(canvasGo, cam, rt, Path.Combine(DestDir, "dica_cristal_vida.png"));

            overlay.HideImmediateForCapture();
            overlay.ShowImmediateForCapture(CrystalHintKind.Mana, "T");
            Flush(canvasGo, cam, rt, Path.Combine(DestDir, "dica_cristal_mana.png"));

            overlay.ShowImmediateForCapture(CrystalHintKind.Life, "R");
            overlay.ShowImmediateForCapture(CrystalHintKind.Mana, "T");
            Flush(canvasGo, cam, rt, Path.Combine(DestDir, "dica_cristal_ambas.png"));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static bool PlaceBackdrop(Transform root)
        {
            var tex = BuildBackdropTexture(out bool usedHud);
            if (tex == null) return false;
            var go = new GameObject("SceneBackdrop", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(root, false);
            go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            raw.color = Color.white;
            return usedHud;
        }

        static Texture2D BuildBackdropTexture(out bool usedHud)
        {
            usedHud = false;
            var scene = LoadResizedPng(SceneBackdrop, Width, Height);
            if (scene == null) return null;

            // Um pouco mais fechado para o vidro e o glow dos toasts se destacarem.
            var pix = scene.GetPixels();
            for (int i = 0; i < pix.Length; i++)
            {
                pix[i].r *= 0.86f;
                pix[i].g *= 0.86f;
                pix[i].b *= 0.86f;
            }

            var hud = LoadResizedPng(HudOverlay, Width, Height);
            if (hud != null)
            {
                var hp = hud.GetPixels();
                Color key = hp[0];
                const float thresh = 0.045f;
                for (int i = 0; i < pix.Length && i < hp.Length; i++)
                {
                    var d = hp[i];
                    float dist = Mathf.Abs(d.r - key.r) + Mathf.Abs(d.g - key.g) + Mathf.Abs(d.b - key.b);
                    if (dist <= thresh) continue;
                    float a = Mathf.Clamp01((dist - thresh) / 0.04f);
                    pix[i] = Color.Lerp(pix[i], d, a);
                }
                usedHud = true;
                UnityEngine.Object.DestroyImmediate(hud);
            }

            scene.SetPixels(pix);
            scene.Apply(false, false);
            scene.hideFlags = HideFlags.HideAndDontSave;
            return scene;
        }

        static Texture2D LoadResizedPng(string path, int w, int h)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!src.LoadImage(File.ReadAllBytes(path), false))
            {
                UnityEngine.Object.DestroyImmediate(src);
                return null;
            }

            var tmp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, tmp);
            var prev = RenderTexture.active;
            RenderTexture.active = tmp;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply(false, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);
            UnityEngine.Object.DestroyImmediate(src);
            return dst;
        }

        static void BuildFakeVitals(Transform root, Font font)
        {
            MakeBar(root, "FakeHp", new Vector2(-210f, 96f), new Color(0.72f, 0.16f, 0.22f, 0.95f), "HP  28 / 100", font);
            MakeBar(root, "FakeMp", new Vector2(210f, 96f), new Color(0.18f, 0.42f, 0.92f, 0.95f), "MP  20 / 100", font);

            var dock = new GameObject("FakeSkillDock", typeof(RectTransform), typeof(Image));
            dock.transform.SetParent(root, false);
            var drt = (RectTransform)dock.transform;
            drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0f);
            drt.anchoredPosition = new Vector2(0f, 18f);
            drt.sizeDelta = new Vector2(640f, 64f);
            dock.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.10f, 0.80f);
            dock.GetComponent<Image>().raycastTarget = false;
        }

        static void MakeBar(Transform root, string name, Vector2 pos, Color fill, string label, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(260f, 22f);
            go.GetComponent<Image>().color = fill;
            go.GetComponent<Image>().raycastTarget = false;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0.85f, 0.75f, 0.35f, 0.55f);
            ol.effectDistance = new Vector2(1f, -1f);

            var tGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            tGo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tGo.GetComponent<Text>();
            t.font = font;
            t.fontSize = 12;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = label;
            t.raycastTarget = false;
        }

        static void Flush(GameObject canvasGo, Camera cam, RenderTexture rt, string path)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasGo.GetComponent<RectTransform>());
            if (canvasGo.GetComponentInChildren<VitalCrystalHintOverlay>(true) is VitalCrystalHintOverlay ov)
            {
                ov.LifeToast?.ApplyPreferredSizes();
                ov.ManaToast?.ApplyPreferredSizes();
                ov.SampleVisuals(0.42f);
            }
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasGo.GetComponent<RectTransform>());
            Canvas.ForceUpdateCanvases();
            if (canvasGo.GetComponentInChildren<VitalCrystalHintOverlay>(true) is VitalCrystalHintOverlay ov2)
                ov2.SampleVisuals(0.42f);
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("[VitalCrystalHintCapture] " + path + " bytes=" + new FileInfo(path).Length);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
