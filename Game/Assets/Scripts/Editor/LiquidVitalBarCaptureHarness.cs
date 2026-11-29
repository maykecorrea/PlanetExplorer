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
    /// Capturas da barra líquida oficial (cheio, meio, vida baixa, sequência de dano com onda e rastro).
    /// Batch: -executeMethod PlanetDiscover.Editor.LiquidVitalBarCaptureHarness.CaptureBatch
    /// Pasta: LIQUIDBAR_CAPTURE_DIR ou /var/tmp/cc_liquidbar/captures_v2
    /// </summary>
    public static class LiquidVitalBarCaptureHarness
    {
        public const int Width = 1920;
        public const int Height = 1080;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("LIQUIDBAR_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest))
                dest = "/var/tmp/cc_liquidbar/captures_v2";
            Directory.CreateDirectory(dest);
            try
            {
                CaptureTo(dest);
                Debug.Log("[LiquidVitalBarCaptureHarness] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[LiquidVitalBarCaptureHarness] FALHA: " + ex);
                EditorApplication.Exit(1);
                return;
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        [MenuItem("Planet Discover/Captura/Barras líquidas HP-MP")]
        public static void CaptureFromMenu()
        {
            string dest = "/var/tmp/cc_liquidbar/captures_v2";
            Directory.CreateDirectory(dest);
            CaptureTo(dest);
            EditorUtility.RevealInFinder(dest);
        }

        public static void CaptureTo(string destDir)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("LiquidBarCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;

            var canvasGo = new GameObject("LiquidBarCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Vector2 barSize = LiquidVitalBarView.SizeForWidth(820f);
            float stackGap = LiquidVitalBarView.BarGapPx;
            float hpY = (barSize.y + stackGap) * 0.5f;
            float mpY = -hpY;

            var hp = LiquidVitalBarView.Build(canvasGo.transform, "HpBar",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, hpY), barSize, LiquidVitalKind.Health, font, 22);
            var mp = LiquidVitalBarView.Build(canvasGo.transform, "MpBar",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, mpY), barSize, LiquidVitalKind.Mana, font, 22);

            var hpBar = new DelayedVitalBarModel(1f);
            var mpBar = new DelayedVitalBarModel(1f);
            var hpFx = new LiquidVitalFxModel();
            var mpFx = new LiquidVitalFxModel();

            Canvas.ForceUpdateCanvases();
            hp.RefreshInsets();
            mp.RefreshInsets();

            // Também o dock compacto, no rodapé, para ver as duas barras no HUD real.
            var compactHost = new GameObject("CompactHudHost");
            var compact = compactHost.AddComponent<CompactSceneVitalsAndClassBarHud>();
            // Sem sessão: o dock ainda monta com os valores padrão; Refresh nulo é seguro.
            compact.Initialize(canvasGo.transform, session: null, font, showSkillSlots: true);

            void ApplyPair(float hpPct, float mpPct, string hpTxt, string mpTxt, bool snap, float advance)
            {
                if (snap)
                {
                    hpBar.Snap(hpPct);
                    mpBar.Snap(mpPct);
                    hpFx.Snap(hpPct);
                    mpFx.Snap(mpPct);
                }
                else
                {
                    hpBar.SetTarget(hpPct);
                    mpBar.SetTarget(mpPct);
                }
                int steps = Mathf.Max(1, Mathf.RoundToInt(advance * 60f));
                for (int i = 0; i < steps; i++)
                {
                    hpBar.Step(1f / 60f);
                    mpBar.Step(1f / 60f);
                    hpFx.Step(hpBar, 1f / 60f, cheap: false);
                    mpFx.Step(mpBar, 1f / 60f, cheap: false);
                }
                hp.Apply(hpBar, hpFx, hpTxt, cheap: false);
                mp.Apply(mpBar, mpFx, mpTxt, cheap: false);
            }

            Texture2D Render()
            {
                Canvas.ForceUpdateCanvases();
                return RenderCanvas(cam, Width, Height);
            }

            void Save(string name, Texture2D tex)
            {
                File.WriteAllBytes(Path.Combine(destDir, name), tex.EncodeToPNG());
                // Recorte central das duas barras (área ~ 960×280 no meio).
                SaveCrop(tex, Path.Combine(destDir, "crop_" + name), (Width - 1000) / 2, Height / 2 - 160, 1000, 320);
            }

            ApplyPair(1f, 1f, "1000 / 1000", "400 / 400", snap: true, advance: 0.4f);
            var tex = Render();
            Save("liquid_full.png", tex);
            // Dock compacto real (HP e MP lado a lado, folga BarGapPx entre as tampas).
            SaveCrop(tex, Path.Combine(destDir, "hud_dock.png"), (Width - 580) / 2, 44, 580, 160);
            UnityEngine.Object.DestroyImmediate(tex);

            ApplyPair(0.5f, 0.5f, "500 / 1000", "200 / 400", snap: true, advance: 0.4f);
            tex = Render();
            Save("liquid_half.png", tex);
            UnityEngine.Object.DestroyImmediate(tex);

            ApplyPair(0.18f, 0.25f, "180 / 1000", "100 / 400", snap: true, advance: 0.6f);
            tex = Render();
            Save("liquid_low.png", tex);
            UnityEngine.Object.DestroyImmediate(tex);

            // Sequência de dano: 850 → 520, rastro parado e onda na superfície.
            ApplyPair(0.85f, 0.75f, "850 / 1000", "300 / 400", snap: true, advance: 0.2f);
            hpBar.SetTarget(0.52f);
            mpBar.SetTarget(0.75f);

            float[] times = { 1f / 60f, 0.18f, 0.38f, 0.72f };
            string[] names = { "liquid_dmg_01.png", "liquid_dmg_02.png", "liquid_dmg_03.png", "liquid_dmg_04.png" };
            float spent = 0f;
            for (int i = 0; i < times.Length; i++)
            {
                float stepTo = times[i];
                int steps = Mathf.Max(1, Mathf.RoundToInt((stepTo - spent) * 60f));
                for (int s = 0; s < steps; s++)
                {
                    hpBar.Step(1f / 60f);
                    mpBar.Step(1f / 60f);
                    hpFx.Step(hpBar, 1f / 60f, cheap: false);
                    mpFx.Step(mpBar, 1f / 60f, cheap: false);
                }
                spent = stepTo;
                hp.Apply(hpBar, hpFx, "520 / 1000", cheap: false);
                mp.Apply(mpBar, mpFx, "300 / 400", cheap: false);
                tex = Render();
                Save(names[i], tex);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            // Asas do HUD Aion (posições reais: tampas internas em ±38, folga 76 px).
            hp.gameObject.SetActive(false);
            mp.gameObject.SetActive(false);
            compactHost.SetActive(false);
            // O dock/cartão são filhos do canvas, não do compactHost.
            for (int i = 0; i < canvasGo.transform.childCount; i++)
            {
                var child = canvasGo.transform.GetChild(i);
                if (child == hp.transform || child == mp.transform) continue;
                if (child.name == "AionDockPreview") continue;
                child.gameObject.SetActive(false);
            }

            var aionDock = new GameObject("AionDockPreview", typeof(RectTransform), typeof(Image));
            aionDock.transform.SetParent(canvasGo.transform, false);
            var aionRt = (RectTransform)aionDock.transform;
            aionRt.anchorMin = new Vector2(0.5f, 0f);
            aionRt.anchorMax = new Vector2(0.5f, 0f);
            aionRt.pivot = new Vector2(0.5f, 0f);
            aionRt.anchoredPosition = new Vector2(0f, 10f);
            aionRt.sizeDelta = new Vector2(760f, 168f);
            var aionBg = aionDock.GetComponent<Image>();
            aionBg.color = new Color(0.04f, 0.05f, 0.08f, 0.92f);
            aionBg.raycastTarget = false;

            Vector2 aionSize = LiquidVitalBarView.SizeForWidth(260f);
            var aionHp = LiquidVitalBarView.Build(aionDock.transform, "HeroHpWingFrame",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-38f, 91f), aionSize, LiquidVitalKind.Health, font, 11);
            var aionMp = LiquidVitalBarView.Build(aionDock.transform, "HeroMpWingFrame",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(38f, 91f), aionSize, LiquidVitalKind.Mana, font, 11);
            var aHp = new DelayedVitalBarModel(1f);
            var aMp = new DelayedVitalBarModel(1f);
            var aHpFx = new LiquidVitalFxModel();
            var aMpFx = new LiquidVitalFxModel();
            aHp.Snap(0.72f);
            aMp.Snap(0.55f);
            aHpFx.Snap(0.72f);
            aMpFx.Snap(0.55f);
            for (int i = 0; i < 24; i++)
            {
                aHp.Step(1f / 60f);
                aMp.Step(1f / 60f);
                aHpFx.Step(aHp, 1f / 60f, cheap: false);
                aMpFx.Step(aMp, 1f / 60f, cheap: false);
            }
            Canvas.ForceUpdateCanvases();
            aionHp.RefreshInsets();
            aionMp.RefreshInsets();
            aionHp.Apply(aHp, aHpFx, "720 / 1000", cheap: false);
            aionMp.Apply(aMp, aMpFx, "220 / 400", cheap: false);
            tex = Render();
            File.WriteAllBytes(Path.Combine(destDir, "hud_aion_wings.png"), tex.EncodeToPNG());
            SaveCrop(tex, Path.Combine(destDir, "crop_hud_aion_wings.png"), (Width - 800) / 2, 4, 800, 200);
            UnityEngine.Object.DestroyImmediate(tex);

            Debug.Log("[LiquidVitalBarCaptureHarness] capturas em " + destDir);
        }

        private static Texture2D RenderCanvas(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            rt.Create();
            cam.targetTexture = rt;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        private static void SaveCrop(Texture2D full, string path, int x, int yFromBottom, int w, int h)
        {
            x = Mathf.Clamp(x, 0, full.width - 1);
            yFromBottom = Mathf.Clamp(yFromBottom, 0, full.height - 1);
            w = Mathf.Clamp(w, 1, full.width - x);
            h = Mathf.Clamp(h, 1, full.height - yFromBottom);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            crop.SetPixels(full.GetPixels(x, yFromBottom, w, h));
            crop.Apply();
            File.WriteAllBytes(path, crop.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(crop);
        }
    }
}
