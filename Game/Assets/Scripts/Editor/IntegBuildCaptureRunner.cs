using System;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas reais da integração (build): telas UITK (login, criação do herói, ESCOLHER RETRATO, resumo do tutorial)
    /// renderizadas pelo PanelSettings num RenderTexture, depois os harnesses uGUI/cena já existentes
    /// (HUD com barras líquidas + retrato, IA do grupo, menu Atalhos, Valerius no pico, brilho dos pilares).
    /// Batch: -executeMethod PlanetDiscover.Editor.IntegBuildCaptureRunner.Run  (saída: PD_INTEG_CAPTURE_DIR)
    /// </summary>
    public static class IntegBuildCaptureRunner
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private static string _out;
        private static int _phase;
        private static double _nextAt;
        private static bool _done;
        private static RenderTexture _rt;
        private static Texture2D _read;
        private static GameObject _host;
        private static UIThemeAndPanelManager _ui;
        private static LoginAndMainMenuPanel _login;
        private static GameplayTutorialOverlay _tutorial;
        private static UIDocument _doc;
        private static readonly StringBuilder Status = new StringBuilder();

        /// <summary>Só o HUD (cartão + barra lateral da party): -executeMethod ...IntegBuildCaptureRunner.RunHudOnly</summary>
        public static void RunHudOnly()
        {
            string o = Environment.GetEnvironmentVariable("PD_INTEG_CAPTURE_DIR");
            if (string.IsNullOrEmpty(o)) o = "/var/tmp/integ_captures";
            string dir = Path.Combine(o, "05_hud");
            Directory.CreateDirectory(dir);
            int code = 0;
            try { CharacterPortraitCaptureHarness.CaptureTo(dir); }
            catch (Exception ex) { Debug.LogError("[IntegCapture] hud FAIL " + ex); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_INTEG_CAPTURE_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/integ_captures";
            Directory.CreateDirectory(_out);
            try
            {
                SetupUitk();
            }
            catch (Exception ex)
            {
                Log("uitk setup FAIL " + ex);
                RunSceneCaptures();
                Finish();
                return;
            }
            _phase = 0;
            _nextAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += Tick;
        }

        private static void SetupUitk()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.035f, 0.05f, 0.09f, 1f);
            }
            _host = new GameObject("IntegCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            if (_doc == null || _doc.panelSettings == null) throw new InvalidOperationException("UIDocument/PanelSettings ausente");
            _doc.panelSettings.referenceResolution = new Vector2Int(Width, Height);
            _doc.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _doc.panelSettings.scale = 1f;
            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "IntegCaptureRT", antiAliasing = 1 };
            _rt.Create();
            _doc.panelSettings.targetTexture = _rt;
            _doc.panelSettings.clearColor = true;
            _doc.panelSettings.colorClearValue = new Color(0.035f, 0.05f, 0.09f, 1f);
            _read = new Texture2D(Width, Height, TextureFormat.RGBA32, false);

            string db = Path.Combine(Path.GetTempPath(), "pd_integ_capture_db");
            Directory.CreateDirectory(db);
            _login = _host.AddComponent<LoginAndMainMenuPanel>();
            _login.Initialize(_ui, db);
            _ui.OpenExclusive(ExclusivePanelId.Login);
            Log("uitk ready");
        }

        private static void Tick()
        {
            if (_done) return;
            if (EditorApplication.timeSinceStartup < _nextAt)
            {
                _doc?.rootVisualElement?.MarkDirtyRepaint();
                return;
            }
            try
            {
                switch (_phase)
                {
                    case 0:
                        Capture("01_login");
                        _ui.OpenExclusive(ExclusivePanelId.HeroCreation);
                        break;
                    case 1:
                        Capture("02_criacao_heroi");
                        var open = typeof(LoginAndMainMenuPanel).GetMethod("OpenPortraitPicker", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (open != null) open.Invoke(_login, null);
                        else CharacterPortraitPicker.Show(_ui.Root, CharacterPortraitCatalog.DefaultMalePortraitId, _ => { });
                        break;
                    case 2:
                        Capture("03_escolher_retrato");
                        var overlay = _ui.Root.Q(CharacterPortraitPicker.OverlayName);
                        overlay?.RemoveFromHierarchy();
                        _ui.CloseAll();
                        var session = new GameSession(11);
                        session.ConfigureNewGameHero("Kael", false);
                        _tutorial = GameplayTutorialOverlay.Ensure(_host, _ui, session);
                        _tutorial.OpenSummaryOnly();
                        break;
                    case 3:
                        Capture("04_tutorial_resumo_atalhos");
                        Cleanup();
                        if (Environment.GetEnvironmentVariable("PD_INTEG_UITK_ONLY") != "1")
                            RunSceneCaptures();
                        Finish();
                        return;
                }
                _phase++;
                _nextAt = EditorApplication.timeSinceStartup + 1.6;
            }
            catch (Exception ex)
            {
                Log("phase " + _phase + " FAIL " + ex);
                Cleanup();
                RunSceneCaptures();
                Finish();
            }
        }

        private static void Capture(string name)
        {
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
            for (int i = 0; i < pix.Length; i += 173) { samples++; var c = pix[i]; if (c.r + c.g + c.b < 30) dark++; }
            Log($"{name} bytes={png.Length} darkPct={(samples > 0 ? 100f * dark / samples : 100f):0.0}");
        }

        private static void RunSceneCaptures()
        {
            Step("hud_retrato_barras", () => CharacterPortraitCaptureHarness.CaptureTo(Path.Combine(_out, "05_hud")));
            Step("hud_barras_liquidas", () => { Directory.CreateDirectory(Path.Combine(_out, "06_barras_liquidas")); LiquidVitalBarCaptureHarness.CaptureTo(Path.Combine(_out, "06_barras_liquidas")); });
            Step("ia_do_grupo", () => FlowMaykeArtCapture.CaptureTo(Path.Combine(_out, "07_ia_do_grupo")));
            Step("menu_atalhos", () =>
            {
                var m = typeof(HudShortcutsMenuCapture).GetMethod("RenderMenu", BindingFlags.Static | BindingFlags.NonPublic);
                m.Invoke(null, null);
                Directory.CreateDirectory(Path.Combine(_out, "08_menu_atalhos"));
                File.Copy(HudShortcutsMenuCapture.OutputPath, Path.Combine(_out, "08_menu_atalhos", "atalhos_menu_open.png"), true);
            });
            Step("valerius_pico", () =>
            {
                string dir = Path.Combine(_out, "09_valerius_pico");
                Directory.CreateDirectory(dir);
                var log = new StringBuilder();
                var m = typeof(ValeriusMeditationCaptureRunner).GetMethod("RunInternal", BindingFlags.Static | BindingFlags.NonPublic);
                try { m.Invoke(null, new object[] { dir, log }); }
                finally { File.WriteAllText(Path.Combine(dir, "report.txt"), log.ToString()); }
            });
            Step("pilares", () => { Directory.CreateDirectory(Path.Combine(_out, "10_pilares")); PlanetDiscover.EditorTools.PillarAndDarkSpawnCaptureHarness.CaptureTo(Path.Combine(_out, "10_pilares")); });
        }

        private static void Step(string name, Action a)
        {
            try { a(); Log(name + " OK"); }
            catch (Exception ex) { Log(name + " FAIL " + (ex.InnerException ?? ex)); }
        }

        private static void Log(string line)
        {
            Status.AppendLine(line);
            Debug.Log("[IntegCapture] " + line);
            try { File.WriteAllText(Path.Combine(_out, "status.txt"), Status.ToString()); } catch { }
        }

        private static void Cleanup()
        {
            if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null;
            if (_rt != null) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); _rt = null; }
            if (_read != null) { UnityEngine.Object.DestroyImmediate(_read); _read = null; }
            if (_host != null) { UnityEngine.Object.DestroyImmediate(_host); _host = null; }
        }

        private static void Finish()
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            Log("done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
