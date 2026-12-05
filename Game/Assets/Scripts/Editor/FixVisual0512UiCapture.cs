using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>Capturas UITK (pedestal da seleção de classe, modal de item, tooltip da armadura) em várias resoluções.
    /// Env: PD_FIXCAP_DIR, PD_FIXCAP_TAG (BEFORE/AFTER), PD_FIXCAP_RES. Batch: -executeMethod PlanetDiscover.Editor.FixVisual0512UiCapture.Run</summary>
    public static class FixVisual0512UiCapture
    {
        private struct Scenario { public string Name; public Action Do; public string Kind; }
        private static string _out, _tag;
        private static readonly List<Vector2Int> Resolutions = new List<Vector2Int>();
        private static List<Scenario> _scenarios;
        private static int _resIndex, _scIndex, _step;
        private static double _nextAt;
        private static bool _done;
        private static GameObject _host;
        private static UIThemeAndPanelManager _ui;
        private static SplitCharacterModalPanel _modal;
        private static Hero3DInspectionStage _stage;
        private static UIDocument _doc;
        private static RenderTexture _rt;
        private static Texture2D _read;
        private static GameSession _session;
        private static readonly StringBuilder Report = new StringBuilder();
        private static float _scale = 1f;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_FIXCAP_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/fix_0512_caps/ui";
            _tag = Environment.GetEnvironmentVariable("PD_FIXCAP_TAG");
            if (string.IsNullOrEmpty(_tag)) _tag = "AFTER";
            Directory.CreateDirectory(_out);
            string res = Environment.GetEnvironmentVariable("PD_FIXCAP_RES");
            if (string.IsNullOrEmpty(res)) res = "1280x720,1920x1080,3840x2160,1024x768,2560x1080";
            foreach (var part in res.Split(','))
            {
                var wh = part.Trim().Split('x');
                if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h)) Resolutions.Add(new Vector2Int(w, h));
            }
            try { Setup(); } catch (Exception ex) { Log("setup FAIL " + ex); Finish(1); return; }
            BuildScenarios();
            ApplyResolution(Resolutions[0]);
            _nextAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += Tick;
        }

        private static void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.10f, 0.08f, 1f); }
            _host = new GameObject("FixCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            _session = new GameSession(4242);
            _session.ConfigureNewGameHero("Kael", false);
            _session.Inventory.AddItem("pot_heal_high", 3);
            _session.Inventory.AddItem("eq_exoarmor", 1);
            var longest = ItemCatalog.All.Where(d => d != null && d.Category != ItemCategory.Equipment && d.Id != "pot_heal_high")
                .OrderByDescending(d => (d.Description ?? "").Length).First();
            Log("longest-desc item: " + longest.Id + " len=" + (longest.Description ?? "").Length);
            _session.Inventory.AddItem(longest.Id, 1);
            _longId = longest.Id;
            _stage = _host.AddComponent<Hero3DInspectionStage>();
            _stage.EnsureBuilt();
            var hero = _session.PlayerSquad[0];
            _modal = _host.AddComponent<SplitCharacterModalPanel>();
            _modal.Initialize(_ui, _stage, null, null, hero, _session.Inventory, _session.MedicalBackpack);
        }
        private static string _longId;

        private static void BuildScenarios()
        {
            _scenarios = new List<Scenario>();
            var profiles = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.AllProfiles;
            int[] pick = { 0, 5, 11, profiles.Count - 1 };
            foreach (int i in pick)
            {
                string id = profiles[i].ClassId;
                _scenarios.Add(new Scenario { Name = "class_" + id, Kind = "stage", Do = () => { CloseCtx(); _modal.CloseProfessionDetail(); _modal.Open(CharacterModalTab.Professions); _modal.OpenProfessionDetail(id); } });
            }
            _scenarios.Add(new Scenario { Name = "ctx_megapotion", Kind = "ctx", Do = () => OpenCtx("pot_heal_high") });
            _scenarios.Add(new Scenario { Name = "ctx_longtext_" + _longId, Kind = "ctx", Do = () => OpenCtx(_longId) });
            _scenarios.Add(new Scenario { Name = "tooltip_exoarmor", Kind = "tip", Do = () =>
            {
                CloseCtx(); _modal.CloseProfessionDetail(); _modal.Open(CharacterModalTab.Inventory);
                _modal.ShowHoverComparisonForItem(ItemCatalog.Get("eq_exoarmor"), 1, new Vector2(960f / _scale * 0.5f, 540f / _scale * 0.5f));
            } });
        }

        private static void CloseCtx() { try { _modal.CloseItemContextMenu(); } catch { } }

        private static void OpenCtx(string itemId)
        {
            _modal.CloseProfessionDetail();
            _modal.Open(CharacterModalTab.Inventory);
            var pl = _session.Inventory.GridPlacements.First(p => p.ItemId == itemId);
            var r = Resolutions[_resIndex];
            _modal.OpenItemContextMenuForPlacement(pl, new Vector2(r.x / _scale * 0.5f, r.y / _scale * 0.45f));
        }

        public static float GameScaleFor(int w, int h)
        {
            float lw = Mathf.Log(w / 1920f, 2f), lh = Mathf.Log(h / 1080f, 2f);
            return Mathf.Pow(2f, Mathf.Lerp(lw, lh, 0.5f));
        }

        private static void ApplyResolution(Vector2Int r)
        {
            if (_rt != null) { _doc.panelSettings.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
            if (_read != null) UnityEngine.Object.DestroyImmediate(_read);
            _rt = new RenderTexture(r.x, r.y, 24, RenderTextureFormat.ARGB32) { name = "FixCaptureRT", antiAliasing = 1 };
            _rt.Create();
            _read = new Texture2D(r.x, r.y, TextureFormat.RGBA32, false);
            var ps = _doc.panelSettings;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            _scale = GameScaleFor(r.x, r.y);
            ps.scale = _scale;
            ps.targetTexture = _rt;
            ps.clearColor = true;
            ps.colorClearValue = new Color(0.12f, 0.10f, 0.08f, 1f);
            Log($"res {r.x}x{r.y} scale={_scale:0.000}");
        }

        private static void Tick()
        {
            if (_done) return;
            _doc?.rootVisualElement?.MarkDirtyRepaint();
            if (EditorApplication.timeSinceStartup < _nextAt) return;
            try
            {
                var r = Resolutions[_resIndex];
                var sc = _scenarios[_scIndex];
                if (_step == 0)
                {
                    sc.Do();
                    PoseAndRenderHero();
                    _step = 1;
                    _nextAt = EditorApplication.timeSinceStartup + 1.3;
                    return;
                }
                PoseAndRenderHero();
                string name = $"{_tag}_{r.x}x{r.y}_{sc.Name}";
                Capture(name, r);
                Analyze(name, sc.Kind, r);
                _step = 0;
                _scIndex++;
                if (_scIndex >= _scenarios.Count)
                {
                    _scIndex = 0; _resIndex++;
                    if (_resIndex >= Resolutions.Count) { Finish(0); return; }
                    CloseCtx(); _modal.Close();
                    ApplyResolution(Resolutions[_resIndex]);
                }
                _nextAt = EditorApplication.timeSinceStartup + 0.8;
            }
            catch (Exception ex) { Log("tick FAIL " + ex); Finish(1); }
        }

        private static void PoseAndRenderHero()
        {
            foreach (var go in UnityEngine.Object.FindObjectsByType<PlanetDiscover.Presentation.HeroAnimationController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                try { go.EvaluateGraphStepForBatch(0.5f); } catch (Exception ex) { Log("pose FAIL " + ex.Message); }
            }
            _stage?.RenderSingleFrame();
        }

        private static void Capture(string name, Vector2Int r)
        {
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, r.x, r.y), 0, 0);
            _read.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_out, name + ".png"), _read.EncodeToPNG());
        }

        private static void Analyze(string name, string kind, Vector2Int r)
        {
            var sb = new StringBuilder(name);
            if (kind == "ctx")
            {
                var menu = _modal.ItemContextMenuElement;
                if (menu == null || menu.resolvedStyle.display == DisplayStyle.None) { Log(name + " MENU NOT OPEN"); return; }
                Rect m = menu.worldBound;
                Rect screen = new Rect(0, 0, r.x / _scale, r.y / _scale);
                sb.Append($" menu=({m.x:0},{m.y:0},{m.width:0}x{m.height:0}) screenUI=({screen.width:0}x{screen.height:0})");
                bool inScreen = m.xMin >= -1 && m.yMin >= -1 && m.xMax <= screen.width + 1 && m.yMax <= screen.height + 1;
                sb.Append($" menuInsideScreen={inScreen}");
                int outside = 0; var samples = new List<string>();
                foreach (var el in menu.Query<VisualElement>().ToList())
                {
                    if (el == menu || el.resolvedStyle.display == DisplayStyle.None) continue;
                    Rect b = el.worldBound; if (b.width < 1 || b.height < 1) continue;
                    // recorte por ancestral (ScrollView viewport/overflow hidden) dentro do menu
                    Rect clip = m; var a = el.parent;
                    while (a != null && a != menu)
                    {
                        if (a.ClassListContains("unity-scroll-view__content-viewport") || a.style.overflow.value == Overflow.Hidden) clip = Isect(clip, a.worldBound);
                        a = a.parent;
                    }
                    if (b.xMax > clip.xMax + 1 || b.xMin < clip.xMin - 1 || b.yMax > clip.yMax + 1 || b.yMin < clip.yMin - 1)
                    {
                        if (clip != m && (b.yMax > clip.yMax + 1 || b.yMin < clip.yMin - 1) && b.xMax <= clip.xMax + 1 && b.xMin >= clip.xMin - 1) continue; // rolagem vertical: ok
                        outside++;
                        if (samples.Count < 6) samples.Add($"{el.GetType().Name}:{(el is TextElement te ? te.text : el.name)}@({b.x:0},{b.y:0},{b.width:0}x{b.height:0})");
                    }
                }
                sb.Append($" childrenOutsideMenu={outside}");
                if (samples.Count > 0) sb.Append(" [" + string.Join("; ", samples) + "]");
                foreach (var btn in menu.Query<Button>().ToList())
                    sb.Append($" btn[{btn.text}]=({btn.worldBound.x:0},{btn.worldBound.y:0},{btn.worldBound.width:0}x{btn.worldBound.height:0})");
            }
            Log(sb.ToString());
        }

        private static Rect Isect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return new Rect(x0, y0, Mathf.Max(0, x1 - x0), Mathf.Max(0, y1 - y0));
        }

        private static void Log(string line)
        {
            Report.AppendLine(line);
            Debug.Log("[FixUiCap] " + line);
            try { File.WriteAllText(Path.Combine(_out, "report_" + _tag + "_" + Resolutions[0].x + "x" + Resolutions[0].y + ".txt"), Report.ToString()); } catch { }
        }

        private static void Finish(int code)
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            try
            {
                if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null;
                if (_rt != null) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
                if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            }
            catch { }
            Log("done code=" + code);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
