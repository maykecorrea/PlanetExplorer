using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas da FICHA / INVENTÁRIO (SplitCharacterModalPanel) em várias resoluções, todas as abas,
    /// com o painel UITK renderizado num RenderTexture do tamanho da tela e a mesma escala do jogo
    /// (ScaleWithScreenSize 1920x1080, match 0.5). Também grava um relatório de layout
    /// (linhas da barra de abas, elementos fora do painel, retângulo do preview do herói).
    /// Batch: -executeMethod PlanetDiscover.Editor.FichaInventarioCaptureHarness.Run
    /// Env: PD_FICHA_CAPTURE_DIR (destino), PD_FICHA_RES ("1920x1080,2560x1440,...").
    /// </summary>
    public static class FichaInventarioCaptureHarness
    {
        private static readonly (CharacterModalTab tab, string name)[] Tabs =
        {
            (CharacterModalTab.Inventory, "inventario"),
            (CharacterModalTab.Equipment, "equip"),
            (CharacterModalTab.Consumables, "itens"),
            (CharacterModalTab.SkillTree, "magias"),
            (CharacterModalTab.Attributes, "levelup"),
        };

        private static string _out;
        private static readonly List<Vector2Int> Resolutions = new List<Vector2Int>();
        private static int _resIndex;
        private static int _tabIndex;
        private static int _step;
        private static double _nextAt;
        private static bool _done;
        private static GameObject _host;
        private static UIThemeAndPanelManager _ui;
        private static SplitCharacterModalPanel _modal;
        private static Hero3DInspectionStage _stage;
        private static UIDocument _doc;
        private static RenderTexture _rt;
        private static Texture2D _read;
        private static readonly StringBuilder Report = new StringBuilder();

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_FICHA_CAPTURE_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/pd_ficha_captures";
            Directory.CreateDirectory(_out);
            string res = Environment.GetEnvironmentVariable("PD_FICHA_RES");
            if (string.IsNullOrEmpty(res)) res = "1920x1080,2560x1440,1366x768,1280x1024";
            foreach (var part in res.Split(','))
            {
                var wh = part.Trim().Split('x');
                if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h))
                    Resolutions.Add(new Vector2Int(w, h));
            }
            try
            {
                Setup();
            }
            catch (Exception ex)
            {
                Log("setup FAIL " + ex);
                Finish(1);
                return;
            }
            _resIndex = 0; _tabIndex = 0; _step = 0;
            ApplyResolution(Resolutions[0]);
            _nextAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += Tick;
        }

        private static void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.36f, 0.29f, 0.19f, 1f);
            }
            _host = new GameObject("FichaCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            if (_doc == null || _doc.panelSettings == null) throw new InvalidOperationException("UIDocument/PanelSettings ausente");

            var session = new GameSession(4242);
            session.ConfigureNewGameHero("Kael", false);
            _stage = _host.AddComponent<Hero3DInspectionStage>();
            _stage.EnsureBuilt();
            var hero = session.PlayerSquad != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null;
            _modal = _host.AddComponent<SplitCharacterModalPanel>();
            _modal.Initialize(_ui, _stage, null, null, hero, session.Inventory, session.MedicalBackpack);
            Log("setup ok hero=" + (hero != null ? hero.Name : "null"));
        }

        /// <summary>Mesma escala que o PanelSettings do jogo (ScaleWithScreenSize 1920x1080, match 0.5).</summary>
        public static float GameScaleFor(int w, int h)
        {
            float lw = Mathf.Log(w / 1920f, 2f);
            float lh = Mathf.Log(h / 1080f, 2f);
            return Mathf.Pow(2f, Mathf.Lerp(lw, lh, 0.5f));
        }

        private static void ApplyResolution(Vector2Int r)
        {
            if (_rt != null)
            {
                _doc.panelSettings.targetTexture = null;
                _rt.Release();
                UnityEngine.Object.DestroyImmediate(_rt);
            }
            if (_read != null) UnityEngine.Object.DestroyImmediate(_read);
            _rt = new RenderTexture(r.x, r.y, 24, RenderTextureFormat.ARGB32) { name = "FichaCaptureRT", antiAliasing = 1 };
            _rt.Create();
            _read = new Texture2D(r.x, r.y, TextureFormat.RGBA32, false);
            var ps = _doc.panelSettings;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            ps.scale = GameScaleFor(r.x, r.y);
            ps.targetTexture = _rt;
            ps.clearColor = true;
            ps.colorClearValue = new Color(0.36f, 0.29f, 0.19f, 1f);
            Log($"res {r.x}x{r.y} scale={ps.scale:0.000}");
        }

        private static void Tick()
        {
            if (_done) return;
            _doc?.rootVisualElement?.MarkDirtyRepaint();
            if (EditorApplication.timeSinceStartup < _nextAt) return;
            try
            {
                var r = Resolutions[_resIndex];
                var t = Tabs[_tabIndex];
                if (_step == 0)
                {
                    if (_modal.IsOpen) _modal.SelectTab(t.tab);
                    else _modal.Open(t.tab);
                    PoseAndRenderHero();
                    _step = 1;
                    _nextAt = EditorApplication.timeSinceStartup + 1.2;
                    return;
                }

                PoseAndRenderHero();
                string name = $"{r.x}x{r.y}_{_tabIndex + 1}_{t.name}";
                Capture(name, r);
                AnalyzeLayout(name);
                _step = 0;
                _tabIndex++;
                if (_tabIndex >= Tabs.Length)
                {
                    _tabIndex = 0;
                    _resIndex++;
                    if (_resIndex >= Resolutions.Count)
                    {
                        Finish(0);
                        return;
                    }
                    _modal.Close();
                    ApplyResolution(Resolutions[_resIndex]);
                }
                _nextAt = EditorApplication.timeSinceStartup + 0.8;
            }
            catch (Exception ex)
            {
                Log("tick FAIL " + ex);
                Finish(1);
            }
        }

        private static void PoseAndRenderHero()
        {
            // No editor o Animator não avança sozinho: avança a pose idle para não capturar T-pose.
            var hero = GameObject.Find("StageHero3D");
            var anim = hero != null ? hero.GetComponent<PlanetDiscover.Presentation.HeroAnimationController>() : null;
            if (anim != null)
            {
                try { anim.EvaluateGraphStepForBatch(0.5f); }
                catch (Exception ex) { Log("pose FAIL " + ex.Message); }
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

        private static void AnalyzeLayout(string name)
        {
            var root = _ui.Root;
            var panel = root.Q("character_sidebar_panel");
            if (panel == null) { Log(name + " panel=null"); return; }
            Rect p = panel.worldBound;
            var sb = new StringBuilder();
            sb.Append($"{name} panel=({p.x:0},{p.y:0},{p.width:0}x{p.height:0})");

            var tabsBar = panel.Q(className: "pd-tabs-bar");
            if (tabsBar != null)
            {
                var ys = new HashSet<int>();
                foreach (var c in tabsBar.Children()) ys.Add(Mathf.RoundToInt(c.worldBound.y));
                sb.Append($" tabRows={ys.Count} tabsBar=({tabsBar.worldBound.width:0}x{tabsBar.worldBound.height:0})");
            }

            var preview = panel.Q("hero_preview_box") ?? panel.Q(className: "pd-split-right");
            if (preview != null)
            {
                Rect pv = preview.worldBound;
                sb.Append($" preview=({pv.x:0},{pv.y:0},{pv.width:0}x{pv.height:0})");
            }
            var content = panel.Q(className: "pd-split-left");
            if (content != null)
            {
                Rect c = content.worldBound;
                sb.Append($" content=({c.x:0},{c.y:0},{c.width:0}x{c.height:0}) children={content.childCount}");
            }

            // Elementos visíveis que escapam do painel e não estão recortados por um ancestral (overflow hidden).
            int outside = 0;
            var samples = new List<string>();
            foreach (var el in panel.Query<VisualElement>().ToList())
            {
                if (el == panel || el.resolvedStyle.display == DisplayStyle.None) continue;
                Rect b = el.worldBound;
                if (b.width < 1f || b.height < 1f) continue;
                Rect clip = p;
                var anc = el.parent;
                while (anc != null && anc != panel)
                {
                    if (IsClipping(anc)) clip = Intersect(clip, anc.worldBound);
                    anc = anc.parent;
                }
                bool clipped = clip.width <= 0f || clip.height <= 0f
                               || b.xMin >= clip.xMax || b.xMax <= clip.xMin || b.yMin >= clip.yMax || b.yMax <= clip.yMin;
                if (clipped && clip == p) clipped = false;
                if (clipped) continue;
                if (b.xMax > p.xMax + 1f || b.xMin < p.xMin - 1f || b.yMax > p.yMax + 1f || b.yMin < p.yMin - 1f)
                {
                    bool visiblePartClipped = clip != p && b.xMax <= clip.xMax + 1f && b.xMin >= clip.xMin - 1f
                                              && b.yMax <= clip.yMax + 1f && b.yMin >= clip.yMin - 1f;
                    if (visiblePartClipped) continue;
                    if (clip != p) continue; // um ancestral recorta: o excesso não aparece
                    outside++;
                    if (samples.Count < 6)
                        samples.Add($"{el.GetType().Name}:{(el is TextElement te ? te.text : el.name)}@({b.x:0},{b.y:0},{b.width:0}x{b.height:0})");
                }
            }
            sb.Append($" outside={outside}");
            if (samples.Count > 0) sb.Append(" [" + string.Join("; ", samples) + "]");
            Log(sb.ToString());
        }

        private static bool IsClipping(VisualElement e)
        {
            return (e.style.overflow.keyword == StyleKeyword.Undefined && e.style.overflow.value == Overflow.Hidden)
                   || e.ClassListContains("unity-scroll-view__content-viewport");
        }

        private static Rect Intersect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin);
            float x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return new Rect(x0, y0, Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
        }

        private static void Log(string line)
        {
            Report.AppendLine(line);
            Debug.Log("[FichaCapture] " + line);
            try { File.WriteAllText(Path.Combine(_out, "report.txt"), Report.ToString()); } catch { }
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
