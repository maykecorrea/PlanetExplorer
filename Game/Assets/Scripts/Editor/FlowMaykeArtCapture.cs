using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using UnityEngine;
using UnityEngine.UI;
using UIImage = UnityEngine.UI.Image;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas da arte do Flow do Mayke: painel da IA (moldura 9-slice + 4 ícones + botões)
    /// e o retrato do caranguejo de lava no bestiário e no quadro de alvo do HUD.
    /// Batch: -executeMethod PlanetDiscover.Editor.FlowMaykeArtCapture.CaptureBatch
    /// </summary>
    public static class FlowMaykeArtCapture
    {
        public const int Width = 1920;
        public const int Height = 1080;
        public const string DefaultDir = "/var/tmp/flow_mayke_captures";
        private static Camera _cam;
        private static RenderTexture _rt;
        public static Texture2D LastShot;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PD_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = DefaultDir;
            try
            {
                CaptureTo(dest);
                Debug.Log("[FlowMaykeArtCapture] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[FlowMaykeArtCapture] FALHA: " + ex);
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.Exit(0);
        }

        public static void CaptureTo(string destDir)
        {
            Directory.CreateDirectory(destDir);
            var report = new List<string>();
            PartyUiKit.ResetCacheForTests();
            OrnateUiFrames.ResetTextureCacheForTests();

            var camGo = new GameObject("FlowMaykeCaptureCam", typeof(Camera));
            _cam = camGo.GetComponent<Camera>();
            _cam.tag = "MainCamera";
            _cam.orthographic = false;
            _cam.fieldOfView = 38f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.03f, 0.025f, 0.04f, 1f);
            _cam.cullingMask = ~0;
            _cam.allowHDR = true;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 250f;
            _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _cam.targetTexture = _rt;

            var root = new GameObject("FlowMaykeCaptureRoot");
            var panel = root.AddComponent<PartnerAiControlPanel>();
            panel.Build(root.transform);
            var settings = new PartnerAiSettings { MemberId = "valerius", Mode = PartnerAiMode.Defensive };
            panel.Open(settings, new List<PartyMemberView>
            {
                new PartyMemberView { MemberId = "hero", Name = "Kael", Role = "Líder", Hp = 100, MaxHp = 100, IsLeader = true },
                new PartyMemberView { MemberId = "valerius", Name = "Valerius", Role = "Companheiro", Hp = 80, MaxHp = 80 }
            });
            panel.ApplyAnim(2f);
            Shot(destDir, "01_ai_panel_defensive.png");
            report.Add("painel IA (defensivo) " + FileBytes(destDir, "01_ai_panel_defensive.png"));

            panel.PickMode(PartnerAiMode.Aggressive);
            panel.ApplyAnim(0.5f);
            Shot(destDir, "02_ai_panel_aggressive.png");
            report.Add("painel IA (agressivo) " + FileBytes(destDir, "02_ai_panel_aggressive.png"));

            panel.Close();

            var hudCanvasGo = new GameObject("HudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var hudCanvas = hudCanvasGo.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 200;
            var hudScaler = hudCanvasGo.GetComponent<CanvasScaler>();
            hudScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hudScaler.referenceResolution = new Vector2(Width, Height);
            var hud = hudCanvasGo.AddComponent<CombatTargetHeaderHud>();
            hud.Initialize(hudCanvasGo.transform, null);
            hud.RefreshForWorldTarget("khardun_lava_crab", "Caranguejo de Lava da Crosta", 4, 280, 400, 6.2f, false, "Kael", 5, 0.82f);
            Shot(destDir, "03_hud_target_lava_crab.png");
            report.Add("HUD alvo caranguejo " + FileBytes(destDir, "03_hud_target_lava_crab.png"));

            BuildBestiaryPreview();
            Shot(destDir, "04_bestiary_lava_crab.png");
            report.Add("bestiário caranguejo " + FileBytes(destDir, "04_bestiary_lava_crab.png"));

            File.WriteAllLines(Path.Combine(destDir, "report.txt"), report);
            Debug.Log("[FlowMaykeArtCapture] " + string.Join(" | ", report));
        }

        private static void BuildBestiaryPreview()
        {
            var overlay = new GameObject("BestiaryPreviewCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);

            var bg = new GameObject("Dim", typeof(RectTransform), typeof(UIImage));
            bg.transform.SetParent(overlay.transform, false);
            var bgrt = (RectTransform)bg.transform;
            bgrt.anchorMin = Vector2.zero;
            bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero;
            bgrt.offsetMax = Vector2.zero;
            bg.GetComponent<UIImage>().color = new Color(0.02f, 0.02f, 0.04f, 0.82f);
            bg.GetComponent<UIImage>().raycastTarget = false;

            var card = new GameObject("Card", typeof(RectTransform), typeof(UIImage));
            card.transform.SetParent(overlay.transform, false);
            var crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(980, 620);
            var cardImg = card.GetComponent<UIImage>();
            var frame = PartyUiKit.SlicedSprite(PartyUiKit.TexAiPanel, PartyUiKit.BorderAiPanel);
            if (frame != null)
            {
                cardImg.sprite = frame;
                cardImg.type = UIImage.Type.Sliced;
                cardImg.pixelsPerUnitMultiplier = 1f;
                cardImg.color = Color.white;
            }
            else cardImg.color = new Color(0.05f, 0.07f, 0.1f, 0.96f);

            var portrait = Resources.Load<Texture2D>("Textures/UI/Bestiary/khardun_lava_crab");
            var picGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            picGo.transform.SetParent(card.transform, false);
            var prt = (RectTransform)picGo.transform;
            prt.anchorMin = new Vector2(0f, 1f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(150f, -150f);
            prt.sizeDelta = new Vector2(280f, 280f);
            var raw = picGo.GetComponent<RawImage>();
            raw.texture = portrait;
            raw.color = Color.white;

            var title = PartyUiKit.Label(card.transform, "Name", "Caranguejo de Lava da Crosta", PartyUiKit.TitleFont, 28,
                new Color(0.98f, 0.86f, 0.5f), TextAnchor.UpperLeft, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)title.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(450f, -150f), new Vector2(-180f, 40f));
            var sub = PartyUiKit.Label(card.transform, "Sub", "Khar-Dûn  ·  Lv. 1–5  ·  Soldado", PartyUiKit.BodyFont, 18,
                PartyUiKit.GoldDim, TextAnchor.UpperLeft);
            PartyUiKit.Place((RectTransform)sub.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(450f, -200f), new Vector2(-180f, 32f));
            var body = PartyUiKit.Label(card.transform, "Body",
                "Caranguejo de carapaça vulcânica com rachaduras de lava; anda de lado pelas galerias e ataca com as pinças.",
                PartyUiKit.BodyFont, 18, PartyUiKit.TextMain, TextAnchor.UpperLeft);
            PartyUiKit.Place((RectTransform)body.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(450f, -250f), new Vector2(-180f, 160f));
            var note = PartyUiKit.Label(card.transform, "Note", "Retrato  ·  Textures/UI/Bestiary/khardun_lava_crab",
                PartyUiKit.BodyFont, 14, PartyUiKit.TextSoft, TextAnchor.LowerLeft);
            PartyUiKit.Place((RectTransform)note.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(150f, 140f), new Vector2(-180f, 28f));
        }

        private static string FileBytes(string dir, string file)
        {
            var p = Path.Combine(dir, file);
            return file + " " + (File.Exists(p) ? new FileInfo(p).Length + " B" : "MISSING");
        }

        private static void Shot(string dir, string file)
        {
            PrepareCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            if (LastShot != null) UnityEngine.Object.DestroyImmediate(LastShot);
            LastShot = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
            LastShot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            LastShot.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, file), LastShot.EncodeToPNG());
            Debug.Log("[FlowMaykeArtCapture] " + file);
        }

        private static void PrepareCanvases()
        {
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = _cam;
                    c.planeDistance = Mathf.Max(0.32f, 1f - c.sortingOrder * 0.0002f);
                }
                var sc = c.GetComponent<CanvasScaler>();
                if (sc != null) { sc.enabled = false; sc.enabled = true; }
            }
            Canvas.ForceUpdateCanvases();
        }
    }
}
