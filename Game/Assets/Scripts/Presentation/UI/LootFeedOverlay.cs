using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cores de raridade iguais às do modal do baú / inventário, mais XP (laranja) e moedas (verde).
    /// </summary>
    public static class LootFeedPalette
    {
        public static readonly Color RowBackground = new Color(0.05f, 0.06f, 0.09f, 0.82f);
        public static readonly Color AmountMuted = new Color(0.88f, 0.90f, 0.94f, 0.96f);
        public static readonly Color Experience = new Color(1.00f, 0.62f, 0.18f, 1f);
        public static readonly Color Sovereigns = new Color(0.38f, 0.92f, 0.46f, 1f);
        public static readonly Color CrystalDust = new Color(0.45f, 0.86f, 1.00f, 1f);
        public static readonly Color NormalName = new Color(0.84f, 0.90f, 0.96f, 1f);

        public static Color ForRarity(EquipmentRarityTier tier)
        {
            return tier switch
            {
                EquipmentRarityTier.Unique         => new Color(1.00f, 0.82f, 0.22f, 1f),
                EquipmentRarityTier.UltraLegendary => new Color(1.00f, 0.56f, 0.24f, 1f),
                EquipmentRarityTier.Legendary      => new Color(0.98f, 0.76f, 0.28f, 1f),
                EquipmentRarityTier.Epic           => new Color(0.78f, 0.46f, 1.00f, 1f),
                EquipmentRarityTier.Rare           => new Color(0.32f, 0.78f, 1.00f, 1f),
                _                                  => NormalName
            };
        }
    }

    /// <summary>
    /// Feed vertical de loot (estilo Ravendawn) em UI Toolkit, com pool de linhas e tempo unscaled.
    /// Trilho direito, abaixo do minimapa, com a aba neon « / » (recolhe/expande; recolhido mostra +N novos).
    /// Linhas de vidro cósmico com faixa de raridade; miniatura em <c>loot_slot_tier*</c> com glow de raridade.
    /// Mouse em cima de uma linha segura o feed (LootFeedModel.SetHoverHold).
    /// </summary>
    public sealed class LootFeedOverlay : MonoBehaviour
    {
        private const int PoolSize = 12;
        private const float SlideLerpSpeed = 14f;
        private const float PulseDuration = 0.22f;

        private static LootFeedOverlay _instance;
        private static readonly List<LootFeedEntry> Scratch = new List<LootFeedEntry>(16);

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _stack;
        private readonly LootFeedModel _model = new LootFeedModel();
        private readonly RowView[] _pool = new RowView[PoolSize];
        private bool _built;
        private VisualElement _tab;
        private Label _tabLabel;
        private Label _tabGlyph;
        private Label _badge;
        private bool _collapsed;
        private int _unseen;
        private int _hoverCount;
        private int _rowsVisible = (int)LootFeedLayout.MaxRows;
        private float _tabPulse;

        /// <summary>Topo do feed (px lógicos a partir do topo). Khar-Dûn: abaixo do minimapa do trilho direito.</summary>
        public static float RightColumnTop { get; private set; } = LootFeedLayout.Top;
        /// <summary>Espaço reservado embaixo (dock de itens / coluna de consumíveis).</summary>
        public static float RightColumnBottomReserve { get; private set; } = LootFeedLayout.DefaultBottomReserve;
        public const string PrefKeyCollapsed = "pd.hud.lootFeed.collapsed";

        public bool IsCollapsed => _collapsed;
        public int UnseenCount => _unseen;
        public int RowsVisible => _rowsVisible;
        public string TabText => _tabGlyph != null ? _tabGlyph.text : "";

        /// <summary>Cada cena diz onde o trilho direito começa e quanto reservar embaixo.</summary>
        public static void ConfigureRightColumn(float top, float bottomReserve)
        {
            RightColumnTop = top;
            RightColumnBottomReserve = bottomReserve;
            if (_instance != null && _instance._built) _instance.ApplyStackLayout();
        }

        public LootFeedModel Model => _model;
        public static LootFeedOverlay Instance => _instance;
        public static bool IsReady => _instance != null && _instance._built;

        private sealed class RowView
        {
            public VisualElement Root;
            public VisualElement Slot;
            public VisualElement Glow;
            public VisualElement Icon;
            public Label Fallback;
            public Label Name;
            public Label Amount;
            public LootFeedEntry Bound;
            public float DisplayY;
            public float PulseT;
            public bool InUse;
        }

        public static LootFeedOverlay Ensure()
        {
            if (_instance != null)
            {
                _instance.EnsureBuilt();
                return _instance;
            }

            var existing = FindFirstObjectByType<LootFeedOverlay>();
            if (existing != null)
            {
                _instance = existing;
                existing.EnsureBuilt();
                return existing;
            }

            var go = new GameObject("LootFeedOverlay");
            _instance = go.AddComponent<LootFeedOverlay>();
            _instance.EnsureBuilt();
            return _instance;
        }

        public static void ResetForTests()
        {
            if (_instance == null) return;
            _instance._model.Clear();
            _instance._unseen = 0;
            _instance._hoverCount = 0;
            if (_instance._built) { _instance.RecycleAllRows(); _instance.RefreshTab(); }
        }

        public void SetCollapsed(bool collapsed)
        {
            _collapsed = collapsed;
            PlayerPrefs.SetInt(PrefKeyCollapsed, collapsed ? 1 : 0);
            if (!collapsed) _unseen = 0;
            if (collapsed && _hoverCount > 0) { _hoverCount = 0; _model.SetHoverHold(false); }
            RefreshTab();
            ApplyPositions(0f, true);
        }

        public void ToggleCollapsed() => SetCollapsed(!_collapsed);

        public static void Present(IList<LootFeedEntry> entries)
        {
            var ov = Ensure();
            bool wasEmpty = ov._model.Count == 0;
            ov._model.Push(entries);
            if (ov._collapsed && entries != null)
            {
                ov._unseen += entries.Count;
                ov._tabPulse = 1f;
                ov.RefreshTab();
            }
            ov.ReconcileRows(snap: wasEmpty);
        }

        public static void PresentKill(IList<RolledDropResult> drops, int xp, int gold, int crystalDust = 0)
        {
            Scratch.Clear();
            LootFeedFactory.CollectKillRewards(Scratch, drops, xp, gold, crystalDust);
            Present(Scratch);
            Scratch.Clear();
        }

        public static void PresentChest(TreasureChestOpenResult result)
        {
            Scratch.Clear();
            LootFeedFactory.CollectChestRewards(Scratch, result);
            Present(Scratch);
            Scratch.Clear();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            HudSafeArea.Changed -= ApplyStackLayout;
        }

        private void Update()
        {
            if (!_built) return;
            if (_yielding) return; // inventário aberto: o feed pausa (as linhas aparecem ao fechar)
            int before = _model.Count;
            _model.Tick(Time.unscaledDeltaTime);
            if (_model.Count != before)
                ReconcileRows(snap: false);
            ApplyPositions(Time.unscaledDeltaTime, snap: false);
            if (_tabPulse > 0f && _tab != null)
            {
                _tabPulse = Mathf.Max(0f, _tabPulse - Time.unscaledDeltaTime / 0.9f);
                float k = Mathf.Sin(_tabPulse * Mathf.PI);
                _tab.style.borderTopColor = _tab.style.borderBottomColor = _tab.style.borderLeftColor = _tab.style.borderRightColor =
                    Color.Lerp(TabRim, Color.white, k * 0.6f);
            }
        }

        private bool _yielding;
        public bool IsYieldingToSidebar => _yielding;

        private static readonly Color TabRim = new Color(0.36f, 0.90f, 1f, 0.85f);
        private static readonly Color GlassBg = new Color(0.020f, 0.032f, 0.075f, 0.84f);

        private void EnsureBuilt()
        {
            if (_built) return;

            _document = GetComponent<UIDocument>();
            if (_document == null) _document = gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                var ps = ScriptableObject.CreateInstance<PanelSettings>();
                var theme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (theme != null) ps.themeStyleSheet = theme;
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                // Acima do HUD (10–100), abaixo dos modais exclusivos (200), para não cobrir o baú.
                ps.sortingOrder = 150;
                _document.panelSettings = ps;
            }

            _root = _document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.top = 0;
            _root.style.right = 0;
            _root.style.bottom = 0;
            var common = Resources.Load<StyleSheet>("UI/CommonPanels");
            if (common != null && !_root.styleSheets.Contains(common))
                _root.styleSheets.Add(common);
            var design = Resources.Load<StyleSheet>("UI/PlanetDiscoverDesignSystem");
            if (design != null && !_root.styleSheets.Contains(design))
                _root.styleSheets.Add(design);

            _stack = new VisualElement { name = "loot_feed_stack", pickingMode = PickingMode.Ignore };
            _stack.style.position = Position.Absolute;
            _stack.style.width = LootFeedLayout.Width;
            _stack.style.overflow = Overflow.Visible;
            _root.Add(_stack);
            BuildTab();
            _collapsed = PlayerPrefs.GetInt(PrefKeyCollapsed, 0) == 1;
            ApplyStackLayout();
            HudSafeArea.Changed -= ApplyStackLayout;
            HudSafeArea.Changed += ApplyStackLayout;

            for (int i = 0; i < PoolSize; i++)
                _pool[i] = CreateRow(i);

            _built = true;
            RefreshTab();
        }

        private void ApplyStackLayout()
        {
            if (this == null) { HudSafeArea.Changed -= ApplyStackLayout; return; }
            if (_stack == null) return;
            _rowsVisible = LootFeedLayout.RowsThatFit(LootFeedLayout.ReferenceHeight, RightColumnTop, RightColumnBottomReserve);
            _yielding = HudRightRailStyle.YieldsToSidebar(HudSafeArea.RightInset);
            _stack.style.display = _yielding ? DisplayStyle.None : DisplayStyle.Flex;
            _stack.style.right = LootFeedLayout.RightMargin + HudSafeArea.RightInset;
            _stack.style.top = RightColumnTop;
            _stack.style.height = LootFeedLayout.StackHeight(_rowsVisible);
            if (_built) ReconcileRows(snap: false);
        }

        private void BuildTab()
        {
            _tab = new VisualElement { name = "loot_feed_tab", pickingMode = PickingMode.Position };
            _tab.style.position = Position.Absolute;
            _tab.style.right = 0;
            _tab.style.top = 0;
            _tab.style.height = LootFeedLayout.TabHeight;
            _tab.style.flexDirection = FlexDirection.Row;
            _tab.style.alignItems = Align.Center;
            _tab.style.paddingLeft = 12;
            _tab.style.paddingRight = 12;
            _tab.style.backgroundColor = GlassBg;
            SetBorder(_tab, 1f, TabRim, 8f);
            _tab.RegisterCallback<ClickEvent>(_ => ToggleCollapsed());
            _tab.RegisterCallback<PointerEnterEvent>(_ => _tab.style.backgroundColor = new Color(0.05f, 0.10f, 0.18f, 0.92f));
            _tab.RegisterCallback<PointerLeaveEvent>(_ => _tab.style.backgroundColor = GlassBg);
            _stack.Add(_tab);

            _tabGlyph = new Label("»") { name = "glyph", pickingMode = PickingMode.Ignore };
            _tabGlyph.style.fontSize = 18;
            _tabGlyph.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tabGlyph.style.color = new Color(0.55f, 0.94f, 1f, 1f);
            _tabGlyph.style.unityTextAlign = TextAnchor.MiddleCenter;
            _tabGlyph.style.marginRight = 6;
            _tabGlyph.style.paddingLeft = 0; _tabGlyph.style.paddingRight = 0;
            _tab.Add(_tabGlyph);

            _tabLabel = new Label("SAQUE") { name = "label", pickingMode = PickingMode.Ignore };
            _tabLabel.style.fontSize = 12;
            _tabLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tabLabel.style.color = new Color(0.86f, 0.94f, 1f, 0.95f);
            _tabLabel.style.letterSpacing = 1.5f;
            _tabLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _tabLabel.style.paddingLeft = 0; _tabLabel.style.paddingRight = 0;
            _tab.Add(_tabLabel);

            _badge = new Label("") { name = "badge", pickingMode = PickingMode.Ignore };
            _badge.style.fontSize = 11;
            _badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _badge.style.color = new Color(0.02f, 0.05f, 0.10f, 1f);
            _badge.style.backgroundColor = new Color(0.45f, 0.94f, 1f, 1f);
            _badge.style.marginLeft = 8;
            _badge.style.paddingLeft = 6; _badge.style.paddingRight = 6;
            _badge.style.height = 16;
            _badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetBorder(_badge, 0f, Color.clear, 8f);
            _badge.style.display = DisplayStyle.None;
            _tab.Add(_badge);
        }

        private void RefreshTab()
        {
            if (_tab == null) return;
            // Recolhido: « puxa o feed de volta. Aberto: » empurra para a borda.
            _tabGlyph.text = _collapsed ? "«" : "»";
            bool showBadge = _collapsed && _unseen > 0;
            _badge.text = showBadge ? "+" + Mathf.Min(_unseen, 99) : "";
            _badge.style.display = showBadge ? DisplayStyle.Flex : DisplayStyle.None;
            _tab.style.opacity = (!_collapsed && _model.Count == 0) ? 0.72f : 1f;
        }

        private static void SetBorder(VisualElement e, float w, Color c, float radius)
        {
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
            e.style.borderTopLeftRadius = radius; e.style.borderTopRightRadius = radius;
            e.style.borderBottomLeftRadius = radius; e.style.borderBottomRightRadius = radius;
        }

        private void OnRowHover(bool enter)
        {
            _hoverCount = Mathf.Max(0, _hoverCount + (enter ? 1 : -1));
            _model.SetHoverHold(_hoverCount > 0);
        }

        private RowView CreateRow(int index)
        {
            var root = new VisualElement { name = "loot_feed_row_" + index, pickingMode = PickingMode.Position };
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.height = LootFeedLayout.RowHeight;
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Center;
            root.style.display = DisplayStyle.None;
            root.style.backgroundColor = GlassBg;
            SetBorder(root, 1f, new Color(0.36f, 0.90f, 1f, 0.30f), 6f);
            root.style.borderLeftWidth = 3f;
            root.style.paddingLeft = 8;
            root.style.paddingRight = 12;
            root.RegisterCallback<PointerEnterEvent>(_ => OnRowHover(true));
            root.RegisterCallback<PointerLeaveEvent>(_ => OnRowHover(false));
            _stack.Add(root);

            var slot = new VisualElement { name = "slot", pickingMode = PickingMode.Ignore };
            slot.style.position = Position.Relative;
            slot.style.width = OrnateUiFrames.ItemSlotSize;
            slot.style.height = OrnateUiFrames.ItemSlotSize;
            slot.style.flexShrink = 0;
            slot.style.marginRight = 8;
            slot.style.overflow = Overflow.Hidden;
            root.Add(slot);

            var glow = new VisualElement { name = "glow", pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            glow.style.left = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.right = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.top = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.bottom = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.borderTopWidth = 1;
            glow.style.borderBottomWidth = 1;
            glow.style.borderLeftWidth = 1;
            glow.style.borderRightWidth = 1;
            glow.style.borderTopLeftRadius = 2;
            glow.style.borderTopRightRadius = 2;
            glow.style.borderBottomLeftRadius = 2;
            glow.style.borderBottomRightRadius = 2;
            slot.Add(glow);

            var icon = new VisualElement { name = "icon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("pd-loot-feed-icon");
            icon.style.position = Position.Absolute;
            icon.style.left = OrnateUiFrames.ItemSlotIconInset;
            icon.style.right = OrnateUiFrames.ItemSlotIconInset;
            icon.style.top = OrnateUiFrames.ItemSlotIconInset;
            icon.style.bottom = OrnateUiFrames.ItemSlotIconInset;
            icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            icon.style.backgroundColor = Color.clear;
            slot.Add(icon);

            var fallback = new Label { name = "fallback", pickingMode = PickingMode.Ignore, text = "" };
            fallback.style.position = Position.Absolute;
            fallback.style.left = 0;
            fallback.style.right = 0;
            fallback.style.top = 0;
            fallback.style.bottom = 0;
            fallback.style.fontSize = 10;
            fallback.style.unityFontStyleAndWeight = FontStyle.Bold;
            fallback.style.unityTextAlign = TextAnchor.MiddleCenter;
            fallback.style.display = DisplayStyle.None;
            slot.Add(fallback);

            var name = new Label { name = "name", pickingMode = PickingMode.Ignore };
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            name.style.fontSize = 15;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            root.Add(name);

            var amount = new Label { name = "amount", pickingMode = PickingMode.Ignore };
            amount.style.flexShrink = 0;
            amount.style.marginLeft = 8;
            amount.style.fontSize = 15;
            amount.style.unityFontStyleAndWeight = FontStyle.Bold;
            amount.style.unityTextAlign = TextAnchor.MiddleRight;
            root.Add(amount);

            return new RowView
            {
                Root = root,
                Slot = slot,
                Glow = glow,
                Icon = icon,
                Fallback = fallback,
                Name = name,
                Amount = amount,
                DisplayY = 0f,
                InUse = false
            };
        }

        private void ReconcileRows(bool snap)
        {
            if (!_built) return;
            float step = LootFeedLayout.RowHeight + LootFeedLayout.RowGap;
            int n = _model.Count;

            for (int p = 0; p < PoolSize; p++)
            {
                var view = _pool[p];
                if (!view.InUse) continue;
                if (!ContainsModel(view.Bound))
                    RecycleView(view);
            }

            int shown = Mathf.Min(n, _rowsVisible);
            for (int i = 0; i < shown; i++)
            {
                var entry = _model[i];
                var view = FindBound(entry);
                if (view == null)
                {
                    view = Rent();
                    if (view == null) continue;
                    Bind(view, entry);
                    view.DisplayY = LootFeedLayout.RowTop(i);
                    if (!snap) view.DisplayY += step * 0.35f;
                }
                else if (entry.WantsPulse)
                {
                    view.Amount.text = entry.FormatAmount();
                    view.PulseT = PulseDuration;
                    entry.WantsPulse = false;
                }
            }

            // linhas além do que cabe voltam ao pool (reaparecem quando as de cima saírem)
            for (int p = 0; p < PoolSize; p++)
            {
                var view = _pool[p];
                if (!view.InUse) continue;
                int idx = IndexOfModel(view.Bound);
                if (idx < 0 || idx >= _rowsVisible) RecycleView(view);
            }
            RefreshTab();
            if (snap) ApplyPositions(0f, true);
        }

        private int IndexOfModel(LootFeedEntry entry)
        {
            for (int i = 0; i < _model.Count; i++)
                if (ReferenceEquals(_model[i], entry)) return i;
            return -1;
        }

        private bool ContainsModel(LootFeedEntry entry)
        {
            if (entry == null) return false;
            for (int i = 0; i < _model.Count; i++)
                if (ReferenceEquals(_model[i], entry)) return true;
            return false;
        }

        private RowView FindBound(LootFeedEntry entry)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var v = _pool[i];
                if (v.InUse && ReferenceEquals(v.Bound, entry)) return v;
            }
            return null;
        }

        private void ApplyPositions(float dt, bool snap)
        {
            if (!_built) return;
            float step = LootFeedLayout.RowHeight + LootFeedLayout.RowGap;
            int n = _model.Count;
            float t = snap ? 1f : 1f - Mathf.Exp(-SlideLerpSpeed * Mathf.Max(0f, dt));

            for (int i = 0; i < n; i++)
            {
                var entry = _model[i];
                var view = FindBound(entry);
                if (view == null) continue;
                if (_collapsed) { view.Root.style.display = DisplayStyle.None; continue; }

                float target = LootFeedLayout.RowTop(i);
                view.DisplayY = snap ? target : Mathf.Lerp(view.DisplayY, target, t);

                float alpha = entry.IsFading ? Mathf.Clamp01(1f - entry.Fade01) : 1f;
                float slide = entry.IsFading ? LootFeedLayout.SlidePixels * entry.Fade01 : 0f;

                float scale = 1f;
                if (view.PulseT > 0f)
                {
                    view.PulseT -= dt;
                    if (view.PulseT < 0f) view.PulseT = 0f;
                    float p = 1f - (view.PulseT / PulseDuration);
                    scale = p < 0.45f
                        ? Mathf.Lerp(1f, 1.08f, p / 0.45f)
                        : Mathf.Lerp(1.08f, 1f, (p - 0.45f) / 0.55f);
                }

                var root = view.Root;
                root.style.display = DisplayStyle.Flex;
                root.style.top = view.DisplayY;
                root.style.translate = new Translate(slide, 0f);
                root.style.opacity = alpha;
                root.style.scale = new Scale(new Vector3(scale, scale, 1f));
            }
        }

        private void Bind(RowView view, LootFeedEntry entry)
        {
            view.Bound = entry;
            view.InUse = true;
            view.PulseT = 0f;
            view.Root.style.display = DisplayStyle.Flex;
            view.Root.style.opacity = 1f;
            view.Root.style.translate = new Translate(0f, 0f);
            view.Root.style.scale = new Scale(Vector3.one);

            Color accent = AccentOf(entry);
            view.Root.style.borderLeftColor = accent;
            var rimC = new Color(accent.r, accent.g, accent.b, 0.34f);
            view.Root.style.borderTopColor = rimC; view.Root.style.borderBottomColor = rimC; view.Root.style.borderRightColor = rimC;
            EquipmentRarityTier slotTier = entry.Kind == LootFeedEntryKind.Item
                ? entry.Rarity
                : EquipmentRarityTier.Normal;
            OrnateUiFrames.ApplyItemSlotFrame(view.Slot, view.Glow, slotTier, accent);

            var tex = LoadIcon(entry);
            if (tex != null)
            {
                view.Icon.style.backgroundImage = new StyleBackground(tex);
                view.Icon.style.backgroundColor = Color.clear;
                view.Fallback.style.display = DisplayStyle.None;
                view.Fallback.text = "";
            }
            else
            {
                view.Icon.style.backgroundImage = StyleKeyword.None;
                view.Icon.style.backgroundColor = Color.clear;
                bool placeholder = entry.Kind == LootFeedEntryKind.Experience;
                view.Fallback.style.display = placeholder ? DisplayStyle.Flex : DisplayStyle.None;
                view.Fallback.text = placeholder ? "XP" : "";
                view.Fallback.style.color = accent;
            }

            if (entry.Kind == LootFeedEntryKind.Item)
            {
                view.Name.text = entry.DisplayName ?? "";
                view.Name.style.color = accent;
                view.Name.style.display = DisplayStyle.Flex;
                view.Amount.style.flexGrow = 0;
                view.Amount.text = entry.FormatAmount();
                view.Amount.style.color = LootFeedPalette.AmountMuted;
            }
            else
            {
                view.Name.text = "";
                view.Name.style.display = DisplayStyle.None;
                view.Amount.style.flexGrow = 1;
                view.Amount.text = entry.FormatAmount();
                view.Amount.style.color = accent;
            }
        }

        private static Color AccentOf(LootFeedEntry entry)
        {
            if (entry.Kind == LootFeedEntryKind.Experience) return LootFeedPalette.Experience;
            if (entry.Kind == LootFeedEntryKind.Currency)
                return entry.Key == LootFeedKeys.CrystalDust ? LootFeedPalette.CrystalDust : LootFeedPalette.Sovereigns;
            return LootFeedPalette.ForRarity(entry.Rarity);
        }

        private Texture2D LoadIcon(LootFeedEntry entry)
        {
            if (entry == null) return null;
            string path = entry.IconResourcePath;
            if (entry.Kind == LootFeedEntryKind.Experience || path == LootFeedKeys.ExperienceIconPath)
                return OrnateUiFrames.Load(OrnateUiFrames.ExperienceIconResourcePath);
            if (string.IsNullOrEmpty(path)) return null;
            return Resources.Load<Texture2D>(path);
        }

        private RowView Rent()
        {
            for (int i = 0; i < PoolSize; i++)
                if (!_pool[i].InUse) return _pool[i];
            return null;
        }

        private void RecycleView(RowView view)
        {
            view.Bound = null;
            view.InUse = false;
            view.PulseT = 0f;
            view.Root.style.display = DisplayStyle.None;
            view.Root.style.opacity = 1f;
            view.Root.style.translate = new Translate(0f, 0f);
            view.Root.style.scale = new Scale(Vector3.one);
            view.Name.style.display = DisplayStyle.Flex;
            view.Amount.style.flexGrow = 0;
            view.Icon.style.backgroundImage = StyleKeyword.None;
            view.Fallback.style.display = DisplayStyle.None;
            view.Fallback.text = "";
        }

        private void RecycleAllRows()
        {
            for (int i = 0; i < PoolSize; i++)
                if (_pool[i] != null) RecycleView(_pool[i]);
        }

    }
}
