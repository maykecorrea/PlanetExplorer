using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>Capturas Editor-only das superfícies de item (gemas, ferreiro, loja, baú, feed, banner, tooltip da relíquia).
    /// Env: PD_SURFCAP_DIR, PD_SURFCAP_TAG, PD_SURFCAP_RES, PD_SURFCAP_ONLY (nomes de cenário, vírgula).
    /// Batch: -executeMethod PlanetDiscover.Editor.ItemUiSurfacesCapture.Run</summary>
    public static class ItemUiSurfacesCapture
    {
        private struct Scenario { public string Name; public Action Do; public Action AfterLayout; }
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
        private static CombatUnitState _hero;
        private static DwarfMerchantAndBlacksmithModal _dwarf;
        private static TreasureChestLootModalPanel _chest;
        private static EquipmentEquipBannerOverlay _banner;
        private static readonly StringBuilder Report = new StringBuilder();
        private static float _scale = 1f;
        private static string _armorId;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_SURFCAP_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/item_tooltip_caps";
            _tag = Environment.GetEnvironmentVariable("PD_SURFCAP_TAG");
            if (string.IsNullOrEmpty(_tag)) _tag = "AFTER";
            Directory.CreateDirectory(_out);
            string res = Environment.GetEnvironmentVariable("PD_SURFCAP_RES");
            if (string.IsNullOrEmpty(res)) res = "1920x1080,1280x720";
            foreach (var part in res.Split(','))
            {
                var wh = part.Trim().Split('x');
                if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h))
                    Resolutions.Add(new Vector2Int(w, h));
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
            _host = new GameObject("SurfCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            _session = new GameSession(4242);
            _session.ConfigureNewGameHero("Kael", false);
            _hero = _session.PlayerSquad[0];
            _hero.Level = 40;
            _session.Inventory.MaxWeight = 9999f;
            _session.Inventory.Gold = 8000;

            var armor = ItemCatalog.All.Where(d => d != null && d.Category == ItemCategory.Equipment && d.EquipSlot == EquipmentSlot.Armor
                                                   && d.GemSlots >= 3 && d.RarityTier < EquipmentRarityTier.Unique)
                .OrderBy(d => d.GemSlots).ThenBy(d => d.Id, StringComparer.Ordinal).First();
            _armorId = armor.Id;
            _session.Inventory.AddItem(armor.Id, 1);
            _session.Inventory.AddItem("wpn_espada_do_destino", 1);
            _session.Inventory.AddItem("eq_sword_iron", 1);
            _session.Inventory.AddItem("eq_exoarmor", 1);
            _session.Inventory.AddItem("relic_cristal_genese_viva", 1);
            foreach (var g in new[] { "gem_rubi_t3", "gem_safira_t4", "gem_esmeralda_t2", "gem_diamante_t5", "gem_ametista_t1", "gem_opala_t6" })
                _session.Inventory.AddItem(g, 2);
            EquipmentManager.EquipItem(_hero, armor.Id, _session.Inventory, out _);
            EquipmentManager.EquipItem(_hero, "wpn_espada_do_destino", _session.Inventory, out _);
            try { GemSocketRules.TrySocket(_hero, EquipmentSlot.Armor, 0, "gem_diamante_t5", _session.Inventory); } catch { }
            try { GemSocketRules.TrySocket(_hero, EquipmentSlot.Weapon, 0, "gem_rubi_t3", _session.Inventory); } catch { }

            _session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
            _session.SyncDwarfShipEquipmentStock();

            _stage = _host.AddComponent<Hero3DInspectionStage>();
            _stage.EnsureBuilt();
            _modal = _host.AddComponent<SplitCharacterModalPanel>();
            _modal.Initialize(_ui, _stage, null, null, _hero, _session.Inventory, _session.MedicalBackpack);
            _dwarf = _host.AddComponent<DwarfMerchantAndBlacksmithModal>();
            _dwarf.Initialize(_ui, _session);
            _chest = _host.AddComponent<TreasureChestLootModalPanel>();
            _chest.Initialize(_ui);
            _banner = _host.AddComponent<EquipmentEquipBannerOverlay>();
            _host.AddComponent<LootFeedOverlay>();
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

        private static void CloseAll()
        {
            try { _modal.CloseGemSocketOverlay(); } catch { }
            try { SetPrivate("_equipShowGemsSubView", false); } catch { }
            try { _modal.Close(); } catch { }
            try { _dwarf.Close(); } catch { }
            try { _chest.Close(); } catch { }
            try { _ui.CloseAll(); } catch { }
            try { LootFeedOverlay.ResetForTests(); } catch { }
            try
            {
                var inst = typeof(LootFeedOverlay).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as LootFeedOverlay;
                var stack = typeof(LootFeedOverlay).GetField("_stack", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(inst) as VisualElement;
                if (stack != null) stack.style.display = DisplayStyle.None;
            }
            catch { }
        }

        private static void ShowBannerFullyVisible(ItemDefinition def, EquipStatDelta[] deltas)
        {
            EquipmentEquipBannerOverlay.ShowEquipped(def, deltas);
            var inst = _banner != null ? _banner : EquipmentEquipBannerOverlay.Ensure();
            typeof(EquipmentEquipBannerOverlay).GetMethod("ApplyAnimState", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(inst, new object[] { EquipmentEquipBannerOverlay.EnterDuration });
        }


        private static Vector2 TooltipPointer()
        {
            var r = Resolutions[Math.Min(_resIndex, Math.Max(0, Resolutions.Count - 1))];
            float sx = _scale > 0.01f ? _scale : 1f;
            return new Vector2((r.x / sx) * 0.42f, (r.y / sx) * 0.42f);
        }

        private static void ShowGenesisCrystalTooltip()
        {
            var def = ItemCatalog.Get("relic_cristal_genese_viva");
            if (def == null) { Log("tooltip: ItemCatalog missed relic_cristal_genese_viva"); return; }
            if (_modal.HoverCompareTooltipElement == null || _modal.HoverCompareTooltipElement.panel == null)
                Log("tooltip: overlay/tooltip still unbound before ShowHover (will retry after layout)");
            _modal.ShowHoverComparisonForItem(def, 1, TooltipPointer());
            var tip = _modal.HoverCompareTooltipElement;
            if (tip == null) Log("tooltip: still null after ShowHover");
            else Log($"tooltip: display={tip.resolvedStyle.display} w={tip.layout.width:0} h={tip.layout.height:0} left={tip.resolvedStyle.left:0} top={tip.resolvedStyle.top:0}");
        }

        private static void BuildScenarios()
        {
            _scenarios = new List<Scenario>
            {

                new Scenario { Name = "gems_and_runes", Do = () =>
                {
                    CloseAll();
                    _modal.Open(CharacterModalTab.Equipment);
                    SetPrivate("_equipShowGemsSubView", true);
                    Refresh();
                }},
                new Scenario { Name = "gem_socket_overlay", Do = () =>
                {
                    CloseAll();
                    _modal.Open(CharacterModalTab.Equipment);
                    _modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 1);
                    try { _modal.SelectGemInOverlay("gem_opala_t6"); } catch { }
                }},
                new Scenario { Name = "blacksmith_forge", Do = () =>
                {
                    CloseAll();
                    _dwarf.Open(DwarfModalView.BlacksmithForge);
                }},
                new Scenario { Name = "shop_merchant", Do = () =>
                {
                    CloseAll();
                    _dwarf.Open(DwarfModalView.MerchantShop);
                }},
                new Scenario { Name = "loot_chest", Do = () =>
                {
                    CloseAll();
                    var r = new TreasureChestOpenResult
                    {
                        Ok = true,
                        ChestKind = TreasureChestKind.Super,
                        RolledBracket = TreasureChestRewardTier.Epic,
                        GoldEarned = 200,
                        CrystalDustEarned = 50
                    };
                    r.DroppedItems.Add(new RolledDropResult { ItemId = "eq_exoarmor", Quantity = 1, RarityTier = EquipmentRarityTier.Rare });
                    r.DroppedItems.Add(new RolledDropResult { ItemId = "wpn_espada_do_destino", Quantity = 1, RarityTier = EquipmentRarityTier.Legendary });
                    r.DroppedItems.Add(new RolledDropResult { ItemId = "gem_rubi_t5", Quantity = 1, RarityTier = EquipmentRarityTier.Epic });
                    r.DroppedItems.Add(new RolledDropResult { ItemId = "pot_heal_high", Quantity = 2, RarityTier = EquipmentRarityTier.Normal });
                    _chest.ShowLoot(r);
                }},
                new Scenario { Name = "loot_feed", Do = () =>
                {
                    CloseAll();
                    LootFeedOverlay.Present(new List<LootFeedEntry>
                    {
                        LootFeedFactory.FromItem("wpn_espada_do_destino", 1, EquipmentRarityTier.Legendary),
                        LootFeedFactory.FromItem("eq_exoarmor", 1, EquipmentRarityTier.Rare),
                        LootFeedFactory.FromItem("gem_opala_t6", 1, EquipmentRarityTier.Epic),
                        LootFeedFactory.Experience(24),
                        LootFeedFactory.Sovereigns(12)
                    });
                }},
                new Scenario { Name = "tooltip_genesis_crystal", Do = () =>
                {
                    // Abre o inventário primeiro; o tooltip só depois do layout (AfterLayout).
                    // Sem esse atraso, o GeometryChanged do Open pode reconstruir o overlay e
                    // engolir o tooltip — o harness de arte usa um cenário "warmup" pelo mesmo motivo.
                    CloseAll();
                    _modal.Open(CharacterModalTab.Inventory);
                }, AfterLayout = ShowGenesisCrystalTooltip },
                new Scenario { Name = "equip_banner", Do = () =>
                {
                    CloseAll();
                    var def = ItemCatalog.Get("wpn_espada_do_destino") ?? ItemCatalog.Get("eq_exoarmor");
                    ShowBannerFullyVisible(def, new[]
                    {
                        new EquipStatDelta { Label = "ATQ", Delta = 14f },
                        new EquipStatDelta { Label = "DEF", Delta = 4f },
                        new EquipStatDelta { Label = "Poder Habilidade", Delta = 0.08f, IsPercent = true }
                    });
                }}
            };
            string only = Environment.GetEnvironmentVariable("PD_SURFCAP_ONLY");
            if (!string.IsNullOrEmpty(only))
            {
                var allow = new HashSet<string>(only.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
                _scenarios = _scenarios.Where(sc => allow.Contains(sc.Name)).ToList();
            }
        }

        public static float GameScaleFor(int w, int h)
        {
            float lw = Mathf.Log(w / 1920f, 2f), lh = Mathf.Log(h / 1080f, 2f);
            return Mathf.Pow(2f, Mathf.Lerp(lw, lh, 0.5f));
        }

        private static void ApplyResolution(Vector2Int r)
        {
            if (_rt != null) { if (_doc != null) _doc.panelSettings.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
            if (_read != null) UnityEngine.Object.DestroyImmediate(_read);
            _rt = new RenderTexture(r.x, r.y, 24, RenderTextureFormat.ARGB32) { name = "SurfCaptureRT", antiAliasing = 1 };
            _rt.Create();
            _read = new Texture2D(r.x, r.y, TextureFormat.RGBA32, false);
            _scale = GameScaleFor(r.x, r.y);
            foreach (var doc in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (doc == null || doc.panelSettings == null) continue;
                var ps = doc.panelSettings;
                ps.scaleMode = PanelScaleMode.ConstantPixelSize;
                ps.scale = _scale;
                ps.targetTexture = _rt;
                // Só o documento principal limpa o RT; overlays (banner/feed) compostam por cima.
                bool isMain = doc == _doc;
                ps.clearColor = isMain;
                if (isMain) ps.colorClearValue = new Color(0.12f, 0.10f, 0.08f, 1f);
            }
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
                    _step = 1;
                    _nextAt = EditorApplication.timeSinceStartup + 1.4;
                    return;
                }
                if (_step == 1 && sc.AfterLayout != null)
                {
                    sc.AfterLayout();
                    _step = 2;
                    _nextAt = EditorApplication.timeSinceStartup + 0.5;
                    return;
                }
                string name = $"{_tag}_{r.x}x{r.y}_{sc.Name}";
                Capture(name, r);
                Analyze(name, sc.Name);
                _step = 0;
                _scIndex++;
                if (_scIndex >= _scenarios.Count)
                {
                    _scIndex = 0; _resIndex++;
                    if (_resIndex >= Resolutions.Count) { Finish(0); return; }
                    CloseAll();
                    ApplyResolution(Resolutions[_resIndex]);
                }
                _nextAt = EditorApplication.timeSinceStartup + 0.6;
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

        private static void Analyze(string name, string kind)
        {
            var sb = new StringBuilder(name);
            foreach (var doc in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var root = doc != null ? doc.rootVisualElement : null;
                if (root == null) continue;
                int imgs = 0, circles = 0;
                foreach (var el in root.Query<VisualElement>().ToList())
                {
                    if (el.resolvedStyle.display == DisplayStyle.None) continue;
                    string n = el.name ?? "";
                    bool isArt = n.Contains("icon", StringComparison.OrdinalIgnoreCase)
                                 || n.Contains("slot", StringComparison.OrdinalIgnoreCase)
                                 || n.Contains("art", StringComparison.OrdinalIgnoreCase)
                                 || el is Image;
                    if (!isArt) continue;
                    imgs++;
                    var st = el.resolvedStyle;
                    // Disco: radius cobre o menor lado (≥ 45% de cada lado ≈ círculo).
                    float min = Mathf.Min(st.width, st.height);
                    if (min >= 24f)
                    {
                        float tl = st.borderTopLeftRadius;
                        float tr = st.borderTopRightRadius;
                        float bl = st.borderBottomLeftRadius;
                        float br = st.borderBottomRightRadius;
                        if (tl >= min * 0.45f && tr >= min * 0.45f && bl >= min * 0.45f && br >= min * 0.45f)
                            circles++;
                    }
                }
                sb.Append($" doc={doc.gameObject.name} artish={imgs} circularBoxes={circles}");
            }
            Log(sb.ToString());
        }

        private static void Log(string m)
        {
            Report.AppendLine(m);
            Debug.Log("[ItemUiSurfacesCapture] " + m);
        }

        private static void Finish(int code)
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            try { File.WriteAllText(Path.Combine(_out, $"report_surfaces_{_tag}.txt"), Report.ToString()); } catch { }
            if (_rt != null) { if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null; _rt.Release(); }
            EditorApplication.Exit(code);
        }
    }
}
