using System;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura o menu Atalhos aberto (com tooltip) em 1920×1080 e, no mesmo run,
    /// executa os EditMode tests de atalhos.
    /// Batch: -executeMethod PlanetDiscover.Editor.HudShortcutsMenuCapture.Capture
    /// Saída: /var/tmp/hud_atalhos_menu_open.png e /var/tmp/tabhotkeys_editmode.txt
    /// </summary>
    public static class HudShortcutsMenuCapture
    {
        public const string OutputPath = "/var/tmp/hud_atalhos_menu_open.png";
        public const string TestResultsPath = "/var/tmp/tabhotkeys_editmode.txt";
        public const int Width = 1920;
        public const int Height = 1080;

        public static void Capture()
        {
            int testRc = RunEditModeTests();
            int capRc = 0;
            try
            {
                RenderMenu();
                Debug.Log("[HudShortcutsMenuCapture] wrote " + OutputPath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[HudShortcutsMenuCapture] FALHA: " + ex);
                capRc = 1;
            }

            if (Application.isBatchMode)
            {
                if (capRc != 0) EditorApplication.Exit(capRc);
                else if (testRc != 0) EditorApplication.Exit(testRc);
                else EditorApplication.Exit(0);
            }
            else if (capRc != 0)
            {
                throw new InvalidOperationException("Falha na captura do menu Atalhos.");
            }
        }

        static int RunEditModeTests()
        {
            var listener = new TestListener();
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(listener);
            var filter = new Filter
            {
                testMode = TestMode.EditMode,
                testNames = new[]
                {
                    "PlanetDiscover.Tests.EditMode.GameplayShortcutAndHudMenuTests",
                    "PlanetDiscover.Tests.EditMode.InputBindingAndInteractPromptTests"
                }
            };
            var settings = new ExecutionSettings(filter)
            {
                runSynchronously = true
            };
            try
            {
                api.Execute(settings);
            }
            catch (Exception ex)
            {
                listener.Summary = "TestRunnerApi.Execute exception: " + ex;
                listener.Passed = false;
            }

            string body = listener.Finished
                ? listener.Summary
                : "TestRunner não chamou RunFinished. " + listener.Summary;
            try { File.WriteAllText(TestResultsPath, body + Environment.NewLine); }
            catch (Exception io) { Debug.LogWarning("[HudShortcutsMenuCapture] não gravou resultados: " + io.Message); }

            if (!listener.Passed)
            {
                Debug.LogError("[HudShortcutsMenuCapture] EditMode FAILED: " + body);
                return 2;
            }
            Debug.Log("[HudShortcutsMenuCapture] EditMode OK: " + body);
            return 0;
        }

        static void RenderMenu()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("AtalhosCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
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
            cam.rect = new Rect(0f, 0f, 1f, 1f);

            var canvasGo = new GameObject("AtalhosCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var menu = HudShortcutsMenu.Install(canvasGo.transform, font);
            menu.SetOpen(true);
            menu.HighlightAction(GameInputAction.Inventory);

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasGo.GetComponent<RectTransform>());
            menu.HighlightAction(GameInputAction.Inventory);
            Canvas.ForceUpdateCanvases();

            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(OutputPath, tex.EncodeToPNG());
            Debug.Log("[HudShortcutsMenuCapture] " + OutputPath + " bytes=" + new FileInfo(OutputPath).Length);
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        sealed class TestListener : ICallbacks
        {
            public bool Passed = true;
            public bool Finished;
            public string Summary = "(sem resultado)";

            public void RunStarted(ITestAdaptor testsToRun) { }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result == null || result.HasChildren) return;
                if (result.TestStatus != TestStatus.Passed && result.TestStatus != TestStatus.Skipped)
                {
                    Passed = false;
                    Summary += Environment.NewLine + "FAIL " + result.Name + ": " + result.Message;
                }
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Finished = true;
                if (result == null)
                {
                    Passed = false;
                    Summary = "RunFinished sem resultado";
                    return;
                }
                var sb = new StringBuilder();
                sb.Append("state=").Append(result.TestStatus);
                sb.Append(" pass=").Append(result.PassCount);
                sb.Append(" fail=").Append(result.FailCount);
                sb.Append(" skip=").Append(result.SkipCount);
                sb.Append(" inconclusive=").Append(result.InconclusiveCount);
                if (!string.IsNullOrEmpty(result.Message))
                    sb.Append(" message=").Append(result.Message);
                if (result.FailCount > 0 || result.TestStatus == TestStatus.Failed)
                    Passed = false;
                if (result.PassCount == 0 && result.FailCount == 0)
                {
                    // Filtro não achou testes — isso é falha, não silêncio.
                    Passed = false;
                    sb.Append(" (nenhum teste executado)");
                }
                Summary = sb.ToString() + (Summary.StartsWith("(sem") ? "" : Summary);
            }
        }
    }
}
