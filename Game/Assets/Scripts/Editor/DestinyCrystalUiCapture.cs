using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas UITK dos Cristais do Destino na tela ✦ GEMAS (fileira dos 7 encaixes sob a Espada do Destino, silhuetas
    /// bloqueadas, janela de engaste do destino, despertar completo, estado vazio). PT e EN.
    /// Env: PD_GEMCAP_DIR (padrão /var/tmp/gems_caps/destiny), PD_GEMCAP_RES (padrão 1920x1080), PD_GEMCAP_LANGS (padrão pt,en).
    /// Batch: -executeMethod PlanetDiscover.Editor.DestinyCrystalUiCapture.Run
    /// </summary>
    public static class DestinyCrystalUiCapture
    {
        private struct Scenario { public string Name; public Action Do; public Action Late; public bool Overlay; }
        private struct Pass { public Vector2Int Res; public GameLanguage Lang; public string Tag; }
        private static string _out;
        private static readonly List<Pass> Passes = new List<Pass>();
        private static List<Scenario> _scenarios;
        private static int _passIndex, _scIndex, _step;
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
        private static CombatUnitState _hero;
        private static readonly StringBuilder Report = new StringBuilder();
        private static float _scale = 1f;
        private static int _failures;
        private static GameLanguage _originalLang;
        private const string Sword = DestinyCrystalGems.SwordOfDestinyItemId;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_GEMCAP_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/gems_caps/destiny";
            Directory.CreateDirectory(_out);
            string res = Environment.GetEnvironmentVariable("PD_GEMCAP_RES");
            if (string.IsNullOrEmpty(res)) res = "1920x1080";
            string langs = Environment.GetEnvironmentVariable("PD_GEMCAP_LANGS");
            if (string.IsNullOrEmpty(langs)) langs = "pt,en";
            foreach (var l in langs.Split(','))
            foreach (var part in res.Split(','))
            {
                var wh = part.Trim().Split('x');
                if (wh.Length != 2 || !int.TryParse(wh[0], out int w) || !int.TryParse(wh[1], out int h)) continue;
                bool en = l.Trim().Equals("en", StringComparison.OrdinalIgnoreCase);
                Passes.Add(new Pass { Res = new Vector2Int(w, h), Lang = en ? GameLanguage.EN : GameLanguage.BR, Tag = en ? "en" : "pt" });
            }
            _originalLang = GameSettingsManager.CurrentLanguage;
            try { Setup(); } catch (Exception ex) { Log("setup FAIL " + ex); Finish(1); return; }
            BuildScenarios();
            ApplyPass(Passes[0]);
            _nextAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += Tick;
        }

        private static void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.10f, 0.08f, 1f); }
            _host = new GameObject("DestinyCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            _session = new GameSession(4242);
            _session.ConfigureNewGameHero("Kael", false);
            _hero = _session.PlayerSquad[0];
            _hero.Level = 40;
            _session.Inventory.MaxWeight = 9999f;
            if (EquipmentManager.GetEquippedItemId(_hero, EquipmentSlot.Weapon) != Sword)
            {
                _session.Inventory.AddItem(Sword, 1);
                Log($"equip sword: {EquipmentManager.EquipItem(_hero, Sword, _session.Inventory, out string m)} {m}");
            }
            _stage = _host.AddComponent<Hero3DInspectionStage>();
            _stage.EnsureBuilt();
            _modal = _host.AddComponent<SplitCharacterModalPanel>();
            _modal.Initialize(_ui, _stage, null, null, _hero, _session.Inventory, _session.MedicalBackpack);
        }

        /// <summary>Estado do herói: N primeiros fragmentos obtidos, S deles engastados; gemas comuns opcionais.</summary>
        private static void SetState(int obtained, int socketed, bool normalGems)
        {
            var inv = _session.Inventory;
            _hero.SocketedGems.RemoveAll(e => e != null && DestinyCrystalGems.IsDestinySocketIndex(e.SocketIndex));
            foreach (var cd in DestinyCrystalCatalog.All) { int c = inv.GetCount(cd.CrystalId); if (c > 0) inv.RemoveItem(cd.CrystalId, c); }
            foreach (var g in new[] { "gem_rubi_t3", "gem_safira_t4", "gem_diamante_t5" }) { int c = inv.GetCount(g); if (c > 0) inv.RemoveItem(g, c); }
            _session.MainStory.SwordFragmentsCollected = obtained;
            _session.MainStory.CollectedSwordFragmentNames.Clear();
            _session.SyncDestinyCrystalGems();
            for (int n = 1; n <= socketed; n++)
            {
                var cd = DestinyCrystalCatalog.GetByNumber(n);
                var r = GemSocketRules.TrySocket(_hero, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(cd), cd.CrystalId, inv);
                if (!r.Success) { Log($"socket {cd.CrystalId} FAIL {r.Code}"); _failures++; }
            }
            if (normalGems) { inv.AddItem("gem_rubi_t3", 2); inv.AddItem("gem_safira_t4", 1); inv.AddItem("gem_diamante_t5", 1); }
            _hero.CurrentHp = _hero.MaxHp;
        }

        private static void SetPrivate(string field, object value)
        {
            var f = typeof(SplitCharacterModalPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            f?.SetValue(_modal, value);
        }

        private static void Refresh()
        {
            typeof(SplitCharacterModalPanel).GetMethod("RefreshActiveTabContent", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(_modal, null);
        }

        private static void OpenGems()
        {
            Reset();
            _modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);
            SetPrivate("_equipShowGemsSubView", true);
            Refresh();
        }

        private static void BuildScenarios()
        {
            _scenarios = new List<Scenario>
            {
                new Scenario { Name = "01_empty_state_locked_silhouettes", Do = () => { SetState(0, 0, false); OpenGems(); } },
                new Scenario { Name = "02_gems_screen_partial", Do = () => { SetState(3, 2, true); OpenGems(); } },
                new Scenario { Name = "03_destiny_overlay_pick_preview", Overlay = true, Do = () =>
                {
                    SetState(3, 2, true); OpenGems();
                    _modal.OpenDestinySocketOverlay(2);
                } },
                new Scenario { Name = "04_destiny_overlay_locked", Overlay = true, Do = () =>
                {
                    SetState(3, 2, true); OpenGems();
                    _modal.OpenDestinySocketOverlay(5);
                } },
                new Scenario { Name = "05_destiny_overlay_after_confirm", Overlay = true, Do = () =>
                {
                    SetState(3, 2, true); OpenGems();
                    _modal.OpenDestinySocketOverlay(2);
                    bool ok = _modal.ConfirmGemSocketOverlay();
                    Log($"confirm ok={ok} status='{_modal.GemSocketOverlayStatusText}' active={DestinyCrystalGems.EvaluateActive(_hero).ActiveCount}");
                    if (!ok) _failures++;
                } },
                new Scenario { Name = "06_destiny_overlay_remove", Overlay = true, Do = () =>
                {
                    SetState(3, 2, true); OpenGems();
                    _modal.OpenDestinySocketOverlay(0);
                } },
                new Scenario { Name = "07_full_awakening", Do = () => { SetState(7, 7, false); OpenGems(); } },
                new Scenario { Name = "08_tooltip_historical_genesis", Do = () => OpenInventoryWith("relic_cristal_genese_viva"), Late = () => HoverTooltip("relic_cristal_genese_viva") },
                new Scenario { Name = "09_tooltip_historical_crystal", Do = () => OpenInventoryWith("crystal_01_materia"), Late = () => HoverTooltip("crystal_01_materia") },
                new Scenario { Name = "10_tooltip_pet_protected", Do = () => OpenInventoryWith("pet_spacesgip"), Late = () => HoverTooltip("pet_spacesgip") },
            };
        }

        private static void OpenInventoryWith(string itemId)
        {
            SetState(1, 0, false);
            if (_session.Inventory.GetCount(itemId) <= 0) _session.Inventory.AddItem(itemId, 1);
            Reset();
            _modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
        }

        private static void HoverTooltip(string itemId)
        {
            var m = typeof(SplitCharacterModalPanel).GetMethod("ShowHoverComparisonTooltip", BindingFlags.Instance | BindingFlags.NonPublic);
            var r = Passes[_passIndex].Res;
            m?.Invoke(_modal, new object[] { ItemCatalog.Get(itemId), 1, new Vector2(r.x / _scale * 0.30f, r.y / _scale * 0.35f) });
            var seal = _doc.rootVisualElement.Q<VisualElement>("item_historical_seal");
            Log($"tooltip {itemId} seal={(seal != null)} tier={(_doc.rootVisualElement.Q<Label>("item_historical_tier")?.text ?? "-")} note={(_doc.rootVisualElement.Q<Label>("item_historical_note")?.text ?? "-")} meta='{_doc.rootVisualElement.Q<Label>("hover_tooltip_meta")?.text}'");
            if (seal == null) _failures++;
        }

        private static void Reset()
        {
            try { _modal.CloseGemSocketOverlay(); } catch { }
            try { _modal.CloseItemContextMenu(); } catch { }
            SetPrivate("_equipShowGemsSubView", false);
        }

        private static void ApplyPass(Pass p)
        {
            GameSettingsManager.SetLanguage(p.Lang);
            var r = p.Res;
            if (_rt != null) { _doc.panelSettings.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
            if (_read != null) UnityEngine.Object.DestroyImmediate(_read);
            _rt = new RenderTexture(r.x, r.y, 24, RenderTextureFormat.ARGB32) { name = "DestinyCaptureRT", antiAliasing = 1 };
            _rt.Create();
            _read = new Texture2D(r.x, r.y, TextureFormat.RGBA32, false);
            var ps = _doc.panelSettings;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            _scale = GemSocketUiCapture.GameScaleFor(r.x, r.y);
            ps.scale = _scale;
            ps.targetTexture = _rt;
            ps.clearColor = true;
            ps.colorClearValue = new Color(0.12f, 0.10f, 0.08f, 1f);
            Log($"pass {p.Tag} {r.x}x{r.y} scale={_scale:0.000}");
        }

        private static void Tick()
        {
            if (_done) return;
            _doc?.rootVisualElement?.MarkDirtyRepaint();
            if (EditorApplication.timeSinceStartup < _nextAt) return;
            try
            {
                var pass = Passes[_passIndex];
                var sc = _scenarios[_scIndex];
                if (_step == 0)
                {
                    sc.Do();
                    _stage?.RenderSingleFrame();
                    _step = 1;
                    _nextAt = EditorApplication.timeSinceStartup + 1.2;
                    return;
                }
                if (_step == 1 && sc.Late != null)
                {
                    sc.Late();
                    _step = 2;
                    _nextAt = EditorApplication.timeSinceStartup + 1.2;
                    return;
                }
                _stage?.RenderSingleFrame();
                string name = $"{pass.Tag}_{pass.Res.x}x{pass.Res.y}_{sc.Name}";
                Capture(name, pass.Res);
                Analyze(name, sc.Overlay, pass.Res);
                _step = 0;
                _scIndex++;
                if (_scIndex >= _scenarios.Count)
                {
                    _scIndex = 0; _passIndex++;
                    if (_passIndex >= Passes.Count) { Finish(_failures > 0 ? 2 : 0); return; }
                    Reset(); _modal.Close();
                    ApplyPass(Passes[_passIndex]);
                }
                _nextAt = EditorApplication.timeSinceStartup + 0.8;
            }
            catch (Exception ex) { Log("tick FAIL " + ex); Finish(1); }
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

        private static void Analyze(string name, bool overlay, Vector2Int r)
        {
            var sb = new StringBuilder(name);
            var root = _doc.rootVisualElement;
            bool row = root.Q<VisualElement>("destiny_sockets_row") != null;
            int pips = root.Query<VisualElement>().Where(e => e.name != null && e.name.StartsWith("destiny_socket_") && e.name.Length <= 16).ToList().Count;
            sb.Append($" destinyRow={row} destinyPips={pips} empty={root.Q<VisualElement>("equip_gems_empty_state") != null}");
            if (!overlay && !name.Contains("_tooltip_") && (!row || pips < 7)) _failures++;
            if (overlay)
            {
                var panel = _modal.GemSocketOverlayElement;
                if (panel == null || !_modal.IsGemSocketOverlayOpen) { Log(name + " OVERLAY NOT OPEN"); _failures++; return; }
                Rect p = panel.worldBound;
                Rect screen = new Rect(0, 0, r.x / _scale, r.y / _scale);
                bool inside = p.xMin >= -1 && p.yMin >= -1 && p.xMax <= screen.width + 1 && p.yMax <= screen.height + 1;
                sb.Append($" panel=({p.x:0},{p.y:0},{p.width:0}x{p.height:0}) inside={inside}");
                if (!inside) _failures++;
                int outside = 0;
                foreach (var el in panel.Query<VisualElement>().ToList())
                {
                    if (el == panel || el.resolvedStyle.display == DisplayStyle.None) continue;
                    Rect b = el.worldBound; if (b.width < 1 || b.height < 1) continue;
                    bool inScroll = false; var a = el.parent;
                    while (a != null && a != panel) { if (a is ScrollView) { inScroll = true; break; } a = a.parent; }
                    if (inScroll) continue;
                    if (b.xMax > p.xMax + 1 || b.xMin < p.xMin - 1 || b.yMax > p.yMax + 1 || b.yMin < p.yMin - 1) outside++;
                }
                sb.Append($" childrenOutside={outside}");
                if (outside > 0) _failures++;
                sb.Append($" destiny={_modal.GemSocketOverlayIsDestiny} socket={_modal.GemSocketOverlaySocketIndex} gem={_modal.GemSocketOverlaySelectedGemId}");
                var conf = panel.Q<Button>("gem_overlay_confirm");
                var rem = panel.Q<Button>("gem_overlay_remove");
                sb.Append($" confirmEnabled={conf?.enabledSelf} removeEnabled={rem?.enabledSelf}");
            }
            var m = DestinyCrystalGems.EvaluateActive(_hero);
            sb.Append($" active={m.ActiveCount} awakening={m.FullAwakening}");
            Log(sb.ToString());
        }

        private static void Log(string line)
        {
            Report.AppendLine(line);
            Debug.Log("[DestinyUiCap] " + line);
            try { File.WriteAllText(Path.Combine(_out, "report.txt"), Report.ToString()); } catch { }
        }

        private static void Finish(int code)
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            try
            {
                GameSettingsManager.SetLanguage(_originalLang);
                if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null;
                if (_rt != null) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
                if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
                _session?.Dispose();
            }
            catch { }
            Log($"done code={code} failures={_failures}");
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
