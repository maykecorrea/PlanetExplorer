using System;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas do menu Atalhos (uGUI, com o HUD compacto real) e do Códice Bestiário (UI Toolkit, PanelSettings → RT)
    /// em 1920×1080, 2560×1440 e 1366×768, sobre um print do jogo como fundo.
    /// Funciona no código antigo e no novo (APIs novas só por reflexão) → mesmas capturas "antes" e "depois".
    /// Batch: -executeMethod PlanetDiscover.Editor.CosmicNeonPanelsCapture.Run
    /// Env: PD_NEON_OUT (pasta de saída), PD_NEON_BG (png de fundo opcional).
    /// </summary>
    public static class CosmicNeonPanelsCapture
    {
        static readonly Vector2Int[] Resolutions = { new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(1366, 768) };
        static readonly StringBuilder Status = new StringBuilder();
        static string _out;
        static Texture2D _bg;

        // estado da parte UITK
        static int _phase;
        static int _resIdx;
        static double _nextAt;
        static bool _done;
        static GameObject _host;
        static UIThemeAndPanelManager _ui;
        static BestiaryCodexPanel _bestiary;
        static UIDocument _doc;
        static RenderTexture _rt;
        static Texture2D _read;
        static BestiaryDiscoveryState _state;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_NEON_OUT");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/neon_captures";
            Directory.CreateDirectory(_out);
            string bgPath = Environment.GetEnvironmentVariable("PD_NEON_BG");
            if (!string.IsNullOrEmpty(bgPath) && File.Exists(bgPath))
            {
                _bg = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                _bg.LoadImage(File.ReadAllBytes(bgPath));
            }

            foreach (var r in Resolutions)
                Step("atalhos_" + r.x, () => CaptureAtalhos(r.x, r.y));
            foreach (var r in Resolutions)
                Step("mundo_aberto_" + r.x, () => CaptureAtalhos(r.x, r.y, openWorld: true));
            Step("icones", CaptureIconSheet);

            try { SetupUitk(); }
            catch (Exception ex) { Log("uitk setup FAIL " + ex); Finish(); return; }
            _phase = 0;
            _resIdx = 0;
            _nextAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += Tick;
        }

        // ------------------------------------------------------------------ uGUI: Atalhos

        static void CaptureAtalhos(int w, int h, bool openWorld = false)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Kael", false);

            var camGo = new GameObject("NeonCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = h / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;

            var canvasGo = new GameObject("NeonCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (_bg != null)
            {
                var bgGo = new GameObject("GameBackdrop", typeof(RectTransform), typeof(RawImage));
                bgGo.transform.SetParent(canvasGo.transform, false);
                var brt = (RectTransform)bgGo.transform;
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
                var raw = bgGo.GetComponent<RawImage>();
                raw.texture = _bg;
                raw.raycastTarget = false;
            }

            var hudHost = new GameObject(openWorld ? "OpenWorldHudHost" : "CompactHudHost");
            HudShortcutsMenu menu;
            if (openWorld)
            {
                // mesma ordem do GameHUDController.BuildCanvasHierarchy: doca Aion → Install → encaixe no fim da barra
                var aion = hudHost.AddComponent<AionStyleGameHudOverlay>();
                aion.Initialize(null, null, canvasGo.transform, null);
                menu = HudShortcutsMenu.Install(canvasGo.transform, null);
                var dockM = typeof(GameHUDController).GetMethod("DockShortcutsToggleOnSkillBar", BindingFlags.Public | BindingFlags.Static);
                if (dockM != null) dockM.Invoke(null, new object[] { canvasGo.transform, menu });
            }
            else
            {
                var compact = hudHost.AddComponent<CompactSceneVitalsAndClassBarHud>();
                compact.Initialize(canvasGo.transform, session, showSkillSlots: true);
                menu = HudShortcutsMenu.Instance != null ? HudShortcutsMenu.Instance : UnityEngine.Object.FindFirstObjectByType<HudShortcutsMenu>();
            }
            if (menu == null) throw new InvalidOperationException("HudShortcutsMenu ausente");
            string prefix = openWorld ? "mundo_aberto_atalhos" : "atalhos";

            Canvas.ForceUpdateCanvases();
            Save(cam, rt, w, h, $"{prefix}_fechado_{w}x{h}.png");

            menu.SetOpen(true);
            menu.HighlightAction(GameInputAction.Inventory);
            Invoke(menu, "CompleteAnimation");
            Canvas.ForceUpdateCanvases();
            Save(cam, rt, w, h, $"{prefix}_aberto_{w}x{h}.png");

            if (Invoke(menu, "DebugSetAnimationTime", 0.20f))
            {
                Canvas.ForceUpdateCanvases();
                Save(cam, rt, w, h, $"{prefix}_animacao_t020_{w}x{h}.png");
                Invoke(menu, "CompleteAnimation");
            }
            menu.SetOpen(false);
            Invoke(menu, "CompleteAnimation");

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(hudHost);
            UnityEngine.Object.DestroyImmediate(canvasGo);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        static bool Invoke(object target, string method, params object[] args)
        {
            var m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) return false;
            m.Invoke(target, args.Length == 0 ? null : args);
            return true;
        }

        static void Save(Camera cam, RenderTexture rt, int w, int h, string name)
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_out, name), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Log(name + " OK");
        }

        /// <summary>Folha com todos os ícones neon procedurais (só existe no código novo).</summary>
        static void CaptureIconSheet()
        {
            var type = typeof(HudShortcutsMenu).Assembly.GetType("PlanetDiscover.Presentation.UI.CosmicNeonIcons");
            if (type == null) { Log("icones: n/a"); return; }
            var all = (string[])type.GetField("All").GetValue(null);
            var get = type.GetMethod("Get");
            int size = (int)type.GetField("Size").GetValue(null);
            int cols = 8, rows = Mathf.CeilToInt(all.Length / (float)cols);
            var sheet = new Texture2D(cols * size, rows * size, TextureFormat.RGBA32, false);
            var clear = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < clear.Length; i++) clear[i] = new Color32(6, 10, 26, 255);
            sheet.SetPixels32(clear);
            for (int i = 0; i < all.Length; i++)
            {
                var t = (Texture2D)get.Invoke(null, new object[] { all[i] });
                var px = t.GetPixels();
                int ox = (i % cols) * size, oy = (rows - 1 - i / cols) * size;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = px[y * size + x];
                    var b = sheet.GetPixel(ox + x, oy + y);
                    sheet.SetPixel(ox + x, oy + y, Color.Lerp(b, new Color(c.r, c.g, c.b, 1f), c.a));
                }
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(_out, "icones_neon.png"), sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            Log("icones_neon.png OK");
        }

        // ------------------------------------------------------------------ UI Toolkit: Bestiário

        static void SetupUitk()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            _host = new GameObject("NeonUitkHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            if (_doc == null || _doc.panelSettings == null) throw new InvalidOperationException("UIDocument/PanelSettings ausente");
            _doc.panelSettings.clearColor = true;
            _doc.panelSettings.colorClearValue = new Color(0.035f, 0.05f, 0.09f, 1f);
            SetRes(Resolutions[0]);

            if (_bg != null)
            {
                var bg = new UnityEngine.UIElements.Image { image = _bg, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                bg.style.position = Position.Absolute;
                bg.style.left = 0; bg.style.top = 0; bg.style.right = 0; bg.style.bottom = 0;
                _ui.Root.Insert(0, bg);
            }

            MonsterBestiaryCodex.EnsureInitialized();
            _state = new BestiaryDiscoveryState();
            _bestiary = _host.AddComponent<BestiaryCodexPanel>();
            _bestiary.Initialize(_ui, _state);
            _ui.OpenExclusive(ExclusivePanelId.BestiaryCodex);
            Log("uitk ready");
        }

        static void SetRes(Vector2Int r)
        {
            if (_rt != null) { _doc.panelSettings.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
            if (_read != null) UnityEngine.Object.DestroyImmediate(_read);
            _rt = new RenderTexture(r.x, r.y, 24, RenderTextureFormat.ARGB32) { name = "NeonUitkRT", antiAliasing = 1 };
            _rt.Create();
            _read = new Texture2D(r.x, r.y, TextureFormat.RGBA32, false);
            _doc.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _doc.panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _doc.panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _doc.panelSettings.match = 0.5f;
            _doc.panelSettings.targetTexture = _rt;
        }

        static void Tick()
        {
            if (_done) return;
            if (EditorApplication.timeSinceStartup < _nextAt)
            {
                _doc?.rootVisualElement?.MarkDirtyRepaint();
                return;
            }
            try
            {
                var r = Resolutions[_resIdx];
                switch (_phase)
                {
                    case 0:
                        CaptureUitk($"bestiario_vazio_{r.x}x{r.y}.png", r);
                        // segunda variante: algumas criaturas descobertas e uma selecionada (ficha completa)
                        DiscoverSome();
                        _bestiary.BindDiscoveryState(_state);
                        _phase = 1;
                        break;
                    case 1:
                        CaptureUitk($"bestiario_descobertos_{r.x}x{r.y}.png", r);
                        if (r.x == 1920) CaptureUitk($"bestiario_detalhe_aberto_pt_{r.x}x{r.y}.png", r);
                        _resIdx++;
                        if (_resIdx >= Resolutions.Length) { Cleanup(); Finish(); return; }
                        _state = new BestiaryDiscoveryState();
                        _bestiary.BindDiscoveryState(_state);
                        SetRes(Resolutions[_resIdx]);
                        _phase = 0;
                        break;
                }
                _nextAt = EditorApplication.timeSinceStartup + 1.6;
            }
            catch (Exception ex)
            {
                Log("uitk phase " + _phase + " FAIL " + ex);
                Cleanup();
                Finish();
            }
        }

        static void DiscoverSome()
        {
            var all = MonsterBestiaryCodex.AllMonsters;
            for (int i = 0; i < all.Count && i < 7; i++) _state.RecordKill(all[i].SpeciesId, 1 + i);
        }

        static void CaptureUitk(string name, Vector2Int r)
        {
            _doc.rootVisualElement.MarkDirtyRepaint();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, r.x, r.y), 0, 0);
            _read.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_out, name), _read.EncodeToPNG());
            Log(name + " OK");
        }

        static void Step(string name, Action a)
        {
            try { a(); }
            catch (Exception ex) { Log(name + " FAIL " + (ex.InnerException ?? ex)); }
        }

        static void Log(string line)
        {
            Status.AppendLine(line);
            Debug.Log("[NeonCapture] " + line);
            try { File.WriteAllText(Path.Combine(_out, "status.txt"), Status.ToString()); } catch { }
        }

        static void Cleanup()
        {
            if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null;
            if (_rt != null) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); _rt = null; }
            if (_read != null) { UnityEngine.Object.DestroyImmediate(_read); _read = null; }
            if (_host != null) { UnityEngine.Object.DestroyImmediate(_host); _host = null; }
        }

        static void Finish()
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            Log("done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
