using System;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Captura em batchmode 3 passos do tutorial e o cartão de atalhos (RenderTexture do PanelSettings).
    /// Uso: Unity -batchmode -projectPath &lt;cópia importada&gt; -executeMethod PlanetDiscover.EditorTools.GameplayTutorialCaptureRunner.Run
    /// Saída: PD_TUT_CAPTURE_OUT (padrão /var/tmp/pe_tutorial_captures).
    /// Não entra no build de player; só Editor.
    /// </summary>
    public static class GameplayTutorialCaptureRunner
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private static string _out;
        private static int _warm;
        private static int _phase;
        private static bool _done;
        private static RenderTexture _rt;
        private static Texture2D _read;
        private static GameObject _host;
        private static UIThemeAndPanelManager _ui;
        private static GameplayTutorialOverlay _overlay;
        private static UIDocument _doc;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_TUT_CAPTURE_OUT");
            if (string.IsNullOrEmpty(_out))
                _out = "/var/tmp/pe_tutorial_captures";
            Directory.CreateDirectory(_out);
            Debug.Log("[TutorialCapture] out=" + _out);

            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.035f, 0.05f, 0.09f, 1f);
                cam.orthographic = true;
            }

            _host = new GameObject("TutorialCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            if (_doc != null && _doc.panelSettings != null)
            {
                _doc.panelSettings.referenceResolution = new Vector2Int(Width, Height);
                _doc.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
                _doc.panelSettings.scale = 1f;
                _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
                {
                    name = "TutorialCaptureRT",
                    antiAliasing = 1,
                    filterMode = FilterMode.Bilinear
                };
                _rt.Create();
                _doc.panelSettings.targetTexture = _rt;
                _doc.panelSettings.clearColor = true;
                _doc.panelSettings.colorClearValue = new Color(0.035f, 0.05f, 0.09f, 1f);
            }

            var session = new GameSession(11);
            session.ConfigureNewGameHero("Kael", false);
            _overlay = GameplayTutorialOverlay.Ensure(_host, _ui, session);
            _overlay.TryAutoStart(session.Journey, true, false, false);

            _read = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            _warm = 0;
            _phase = 0;
            _done = false;
            Debug.Log("[TutorialCapture] host ready, warming up");
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (_done) return;
            _warm++;
            if (_warm < 8) return;

            try
            {
                if (_phase == 0)
                {
                    Capture("01_andar");
                    AdvanceTo(GameplayTutorialStep.Skills);
                    _phase = 1;
                    _warm = 4;
                    return;
                }
                if (_phase == 1)
                {
                    Capture("02_habilidades");
                    AdvanceTo(GameplayTutorialStep.Interact);
                    _phase = 2;
                    _warm = 4;
                    return;
                }
                if (_phase == 2)
                {
                    Capture("03_bau");
                    AdvanceTo(GameplayTutorialStep.Summary);
                    _phase = 3;
                    _warm = 4;
                    return;
                }
                Capture("04_resumo");
                File.AppendAllText(Path.Combine(_out, "status.txt"), "ok\n");
                Debug.Log("[TutorialCapture] done");
                Finish(0);
            }
            catch (Exception ex)
            {
                File.AppendAllText(Path.Combine(_out, "status.txt"), "fail: " + ex + "\n");
                Debug.LogError("[TutorialCapture] " + ex);
                Finish(1);
            }
        }

        private static void Finish(int code)
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            Cleanup();
            EditorApplication.Exit(code);
        }

        private static void AdvanceTo(GameplayTutorialStep target)
        {
            int guard = 0;
            while (_overlay.Flow.CurrentStep != target && guard++ < 20)
                _overlay.Notify(GameplayTutorialAction.NextButton);
        }

        private static void Capture(string name)
        {
            if (_rt == null || _read == null)
                throw new InvalidOperationException("RenderTexture do painel não foi criada.");

            // Força um ciclo de layout/repaint do UI Toolkit no Editor.
            _doc?.rootVisualElement?.MarkDirtyRepaint();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();

            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            _read.Apply();
            RenderTexture.active = prev;

            byte[] png = _read.EncodeToPNG();
            string path = Path.Combine(_out, name + ".png");
            File.WriteAllBytes(path, png);

            int samples = 0, dark = 0;
            var pix = _read.GetPixels32();
            for (int i = 0; i < pix.Length; i += 173)
            {
                samples++;
                var c = pix[i];
                if (c.r + c.g + c.b < 30) dark++;
            }
            float darkPct = samples > 0 ? 100f * dark / samples : 100f;
            Debug.Log($"[TutorialCapture] wrote {path} bytes={png.Length} samples={samples} dark={dark} darkPct={darkPct:0.0}");
            File.AppendAllText(Path.Combine(_out, "status.txt"), $"{name} bytes={png.Length} darkPct={darkPct:0.0}\n");
            if (png.Length < 8000 || darkPct > 96f)
                throw new InvalidOperationException(name + " parece vazio (tela preta).");
        }

        private static void Cleanup()
        {
            if (_doc != null && _doc.panelSettings != null)
                _doc.panelSettings.targetTexture = null;
            if (_rt != null)
            {
                _rt.Release();
                UnityEngine.Object.DestroyImmediate(_rt);
            }
            if (_read != null) UnityEngine.Object.DestroyImmediate(_read);
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
        }
    }
}
