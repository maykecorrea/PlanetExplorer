using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas UITK do Engaste de Gemas (linhas com encaixes, janela de engaste, prévia, confirmação, encaixe bloqueado,
    /// sub-visão ✦ GEMAS e detalhes do item). Env: PD_GEMCAP_DIR (padrão /var/tmp/gems_caps), PD_GEMCAP_RES.
    /// Batch: -executeMethod PlanetDiscover.Editor.GemSocketUiCapture.Run
    /// </summary>
    public static class GemSocketUiCapture
    {
        private struct Scenario { public string Name; public Action Do; public Action Late; public bool Overlay; }
        private static string _out;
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
        private static CombatUnitState _hero;
        private static string _armorId;
        private static string _bagArmorId;
        private static readonly StringBuilder Report = new StringBuilder();
        private static float _scale = 1f;
        private static int _failures;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_GEMCAP_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/gems_caps";
            Directory.CreateDirectory(_out);
            string res = Environment.GetEnvironmentVariable("PD_GEMCAP_RES");
            if (string.IsNullOrEmpty(res)) res = "1920x1080,1280x720,1024x768";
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
            _host = new GameObject("GemCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            _session = new GameSession(4242);
            _session.ConfigureNewGameHero("Kael", false);
            _hero = _session.PlayerSquad[0];
            _hero.Level = 40;
            var inv = _session.Inventory;
            inv.MaxWeight = 9999f;

            var armor = ItemCatalog.All.Where(d => d != null && d.Category == ItemCategory.Equipment && d.EquipSlot == EquipmentSlot.Armor
                                                   && d.GemSlots >= 3 && d.RarityTier < EquipmentRarityTier.Unique)
                .OrderBy(d => d.GemSlots).ThenBy(d => d.Id, StringComparer.Ordinal).First();
            _armorId = armor.Id;
            var bagArmor = ItemCatalog.All.First(d => d != null && d.Category == ItemCategory.Equipment && d.EquipSlot == EquipmentSlot.Armor
                                                       && d.GemSlots >= 2 && d.Id != armor.Id && d.RarityTier < EquipmentRarityTier.Unique);
            _bagArmorId = bagArmor.Id;
            inv.AddItem(armor.Id, 1);
            inv.AddItem(bagArmor.Id, 1);
            inv.AddItem("wpn_leg_paladina_solar", 1);
            Log($"equip: {EquipmentManager.EquipItem(_hero, armor.Id, inv, out string m1)} {m1}");
            Log($"equip: {EquipmentManager.EquipItem(_hero, "wpn_leg_paladina_solar", inv, out string m2)} {m2}");
            foreach (var g in new[] { "gem_rubi_t3", "gem_safira_t4", "gem_esmeralda_t2", "gem_diamante_t5", "gem_ametista_t1", "gem_opala_t6" })
                inv.AddItem(g, 2);
            var r1 = GemSocketRules.TrySocket(_hero, EquipmentSlot.Armor, 0, "gem_diamante_t5", inv);
            var r2 = GemSocketRules.TrySocket(_hero, EquipmentSlot.Weapon, 0, "gem_rubi_t3", inv);
            Log($"pre-socket armor={r1.Code} weapon={r2.Code} armor={armor.Id}({armor.GemSlots}) bagArmor={bagArmor.Id}");

            _stage = _host.AddComponent<Hero3DInspectionStage>();
            _stage.EnsureBuilt();
            _modal = _host.AddComponent<SplitCharacterModalPanel>();
            _modal.Initialize(_ui, _stage, null, null, _hero, inv, _session.MedicalBackpack);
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

        private static void BuildScenarios()
        {
            _scenarios = new List<Scenario>
            {
                new Scenario { Name = "01_equip_tab_sockets", Do = () => { Reset(); _modal.Open(CharacterModalTab.Equipment); } },
                new Scenario { Name = "02_overlay_pick_gem_preview", Overlay = true, Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Equipment);
                    _modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 1);
                    _modal.SelectGemInOverlay("gem_opala_t6");
                } },
                new Scenario { Name = "03_overlay_after_confirm", Overlay = true, Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Equipment);
                    _modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 1);
                    _modal.SelectGemInOverlay("gem_esmeralda_t2");
                    bool ok = _modal.ConfirmGemSocketOverlay();
                    Log($"confirm ok={ok} status='{_modal.GemSocketOverlayStatusText}' bagEsm={_session.Inventory.GetCount("gem_esmeralda_t2")}");
                    if (!ok) _failures++;
                } },
                new Scenario { Name = "04_overlay_replace_filled", Overlay = true, Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Equipment);
                    _modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 0);
                    _modal.SelectGemInOverlay("gem_safira_t4");
                } },
                new Scenario { Name = "05_overlay_unique_weapon_locked", Overlay = true, Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Equipment);
                    _modal.OpenGemSocketOverlay(EquipmentSlot.Weapon, 3);
                } },
                new Scenario { Name = "06_overlay_remove", Overlay = true, Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Equipment);
                    _modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 1);
                    bool ok = _modal.RemoveGemInOverlay();
                    Log($"remove ok={ok} status='{_modal.GemSocketOverlayStatusText}' bagEsm={_session.Inventory.GetCount("gem_esmeralda_t2")}");
                } },
                new Scenario { Name = "07_gems_subview", Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Equipment);
                    SetPrivate("_equipShowGemsSubView", true); Refresh();
                } },
                new Scenario { Name = "08_ctx_bag_armor_sockets", Do = () =>
                {
                    Reset(); _modal.Open(CharacterModalTab.Inventory);
                }, Late = () =>
                {
                    // aberto num tick depois da troca de aba (a troca reconstrói a grade e fecha menus abertos)
                    var pl = _session.Inventory.GridPlacements.First(p => p.ItemId == _bagArmorId);
                    var r = Resolutions[_resIndex];
                    _modal.OpenItemContextMenuForPlacement(pl, new Vector2(r.x / _scale * 0.5f, r.y / _scale * 0.45f));
                } },
            };
        }

        private static void Reset()
        {
            try { _modal.CloseGemSocketOverlay(); } catch { }
            try { _modal.CloseItemContextMenu(); } catch { }
            SetPrivate("_equipShowGemsSubView", false);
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
            _rt = new RenderTexture(r.x, r.y, 24, RenderTextureFormat.ARGB32) { name = "GemCaptureRT", antiAliasing = 1 };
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
                string name = $"{r.x}x{r.y}_{sc.Name}";
                Capture(name, r);
                Analyze(name, sc.Overlay, r);
                _step = 0;
                _scIndex++;
                if (_scIndex >= _scenarios.Count)
                {
                    _scIndex = 0; _resIndex++;
                    if (_resIndex >= Resolutions.Count) { Finish(_failures > 0 ? 2 : 0); return; }
                    Reset(); _modal.Close();
                    ApplyResolution(Resolutions[_resIndex]);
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
            int pips = root.Query<VisualElement>().Where(e => e.name != null && e.name.StartsWith("equip_gem_socket_")).ToList().Count;
            sb.Append($" rowPips={pips}");
            if (overlay)
            {
                var panel = _modal.GemSocketOverlayElement;
                if (panel == null || !_modal.IsGemSocketOverlayOpen) { Log(name + " OVERLAY NOT OPEN"); _failures++; return; }
                Rect p = panel.worldBound;
                Rect screen = new Rect(0, 0, r.x / _scale, r.y / _scale);
                bool inside = p.xMin >= -1 && p.yMin >= -1 && p.xMax <= screen.width + 1 && p.yMax <= screen.height + 1;
                sb.Append($" panel=({p.x:0},{p.y:0},{p.width:0}x{p.height:0}) screenUI=({screen.width:0}x{screen.height:0}) inside={inside}");
                if (!inside) _failures++;
                int outside = 0; var samples = new List<string>();
                foreach (var el in panel.Query<VisualElement>().ToList())
                {
                    if (el == panel || el.resolvedStyle.display == DisplayStyle.None) continue;
                    Rect b = el.worldBound; if (b.width < 1 || b.height < 1) continue;
                    bool inScroll = false; var a = el.parent;
                    while (a != null && a != panel) { if (a is ScrollView) { inScroll = true; break; } a = a.parent; }
                    if (inScroll) continue;
                    if (b.xMax > p.xMax + 1 || b.xMin < p.xMin - 1 || b.yMax > p.yMax + 1 || b.yMin < p.yMin - 1)
                    {
                        outside++;
                        if (samples.Count < 5) samples.Add($"{el.GetType().Name}:{(el is TextElement te ? te.text : el.name)}");
                    }
                }
                sb.Append($" childrenOutside={outside}");
                if (samples.Count > 0) sb.Append(" [" + string.Join("; ", samples) + "]");
                if (outside > 0) _failures++;
                sb.Append($" slot={_modal.GemSocketOverlaySlot} socket={_modal.GemSocketOverlaySocketIndex} gem={_modal.GemSocketOverlaySelectedGemId}");
                var conf = panel.Q<Button>("gem_overlay_confirm");
                var rem = panel.Q<Button>("gem_overlay_remove");
                sb.Append($" confirmEnabled={conf?.enabledSelf} removeEnabled={rem?.enabledSelf}");
                var prevRows = panel.Q("gem_overlay_preview_table")?.childCount ?? 0;
                sb.Append($" previewRows={prevRows}");
            }
            sb.Append($" heroAtk={_hero.EffectiveAtk} heroHp={_hero.MaxHp} sockets={_hero.SocketedGems.Count}");
            Log(sb.ToString());
        }

        private static void Log(string line)
        {
            Report.AppendLine(line);
            Debug.Log("[GemUiCap] " + line);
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
                _session?.Dispose();
            }
            catch { }
            Log($"done code={code} failures={_failures}");
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
