using System.IO;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura o menu Atalhos aberto, com tooltip, para revisão. Não gera player build.
    /// </summary>
    public static class HudShortcutsMenuCapture
    {
        public const string OutputPath = "/var/tmp/hud_atalhos_menu_open.png";

        public static void Capture()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("AtalhosCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var bg = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvasGo.transform, false);
            var bgRt = (RectTransform)bg.transform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = HudUiKit.WhiteSprite;
            bgImg.color = new Color(0.05f, 0.07f, 0.10f, 1f);
            bgImg.raycastTarget = false;

            var menu = HudShortcutsMenu.Install(canvasGo.transform, font);
            menu.SetOpen(true);
            menu.HighlightAction(GameInputAction.Inventory);
            Canvas.ForceUpdateCanvases();

            var camGo = new GameObject("AtalhosCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
            cam.orthographic = true;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            File.WriteAllBytes(OutputPath, tex.EncodeToPNG());
            Debug.Log("[HudShortcutsMenuCapture] wrote " + OutputPath);

            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(canvasGo);
            Object.DestroyImmediate(camGo);
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }
    }
}
