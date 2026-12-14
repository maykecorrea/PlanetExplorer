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
            public VisualElement Texts;
            public ChamferRowGraphic Graphic;
            public LootFeedEntry Bound;
            public float EstHeight = LootFeedLayout.RowHeight;
            public float SweepT = -1f;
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
            int beforeGen = ov._model.BatchGeneration;
            ov._model.Push(entries);
            if (ov._collapsed && entries != null)
            {
                ov._unseen += entries.Count;
                ov._tabPulse = 1f;
                ov.RefreshTab();
            }
            else if (ov._model.QueuedCount > 0)
            {
                ov._tabPulse = Mathf.Max(ov._tabPulse, 0.7f);
                ov.RefreshTab();
            }
            if (wasEmpty || ov._model.BatchGeneration != beforeGen)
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
            int beforeCount = _model.Count;
            int beforeGen = _model.BatchGeneration;
            int beforeQueued = _model.QueuedCount;
            _model.Tick(Time.unscaledDeltaTime);
            if (_model.Count != beforeCount || _model.BatchGeneration != beforeGen)
                ReconcileRows(snap: _model.BatchGeneration != beforeGen);
            else if (_model.QueuedCount != beforeQueued)
                RefreshTab();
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
            _tab.style.paddingLeft = 16;
            _tab.style.paddingRight = 16;
            _tab.style.backgroundColor = GlassBg;
            SetBorder(_tab, 1.5f, TabRim, 10f);
            _tab.RegisterCallback<ClickEvent>(_ => ToggleCollapsed());
            _tab.RegisterCallback<PointerEnterEvent>(_ => _tab.style.backgroundColor = new Color(0.05f, 0.10f, 0.18f, 0.92f));
            _tab.RegisterCallback<PointerLeaveEvent>(_ => _tab.style.backgroundColor = GlassBg);
            _stack.Add(_tab);

            _tabGlyph = new Label("»") { name = "glyph", pickingMode = PickingMode.Ignore };
            _tabGlyph.style.fontSize = 22;
            _tabGlyph.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tabGlyph.style.color = new Color(0.55f, 0.94f, 1f, 1f);
            _tabGlyph.style.unityTextAlign = TextAnchor.MiddleCenter;
            _tabGlyph.style.marginRight = 8;
            _tabGlyph.style.paddingLeft = 0; _tabGlyph.style.paddingRight = 0;
            _tab.Add(_tabGlyph);

            _tabLabel = new Label("SAQUE") { name = "label", pickingMode = PickingMode.Ignore };
            _tabLabel.style.fontSize = 15;
            _tabLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tabLabel.style.color = new Color(0.86f, 0.94f, 1f, 0.95f);
            _tabLabel.style.letterSpacing = 1.8f;
            _tabLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _tabLabel.style.paddingLeft = 0; _tabLabel.style.paddingRight = 0;
            _tab.Add(_tabLabel);

            _badge = new Label("") { name = "badge", pickingMode = PickingMode.Ignore };
            _badge.style.fontSize = 13;
            _badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _badge.style.color = new Color(0.02f, 0.05f, 0.10f, 1f);
            _badge.style.backgroundColor = new Color(0.45f, 0.94f, 1f, 1f);
            _badge.style.marginLeft = 10;
            _badge.style.paddingLeft = 8; _badge.style.paddingRight = 8;
            _badge.style.height = 20;
            _badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetBorder(_badge, 0f, Color.clear, 10f);
            _badge.style.display = DisplayStyle.None;
            _tab.Add(_badge);
        }

        private void RefreshTab()
        {
            if (_tab == null) return;
            // Recolhido: « puxa o feed de volta. Aberto: » empurra para a borda.
            _tabGlyph.text = _collapsed ? "«" : "»";
            int badgeCount = _collapsed ? _unseen : _model.QueuedCount;
            bool showBadge = badgeCount > 0;
            _badge.text = showBadge ? "+" + Mathf.Min(badgeCount, 99) : "";
            _badge.style.display = showBadge ? DisplayStyle.Flex : DisplayStyle.None;
            _tab.style.opacity = (!_collapsed && _model.Count == 0 && _model.QueuedCount == 0) ? 0.72f : 1f;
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
            // Linha sob medida: ancorada à direita, largura = conteúdo (máx. 380), altura cresce se o nome quebrar.
            root.style.position = Position.Absolute;
            root.style.left = StyleKeyword.Auto;
            root.style.right = 0;
            root.style.minWidth = LootFeedLayout.MinRowWidth;
            root.style.maxWidth = LootFeedLayout.MaxRowWidth;
            root.style.minHeight = LootFeedLayout.RowHeight;
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Center;
            root.style.display = DisplayStyle.None;
            root.style.backgroundColor = Color.clear;
            root.style.overflow = Overflow.Visible;
            root.style.paddingLeft = LootFeedLayout.RowPadLeft;
            root.style.paddingRight = LootFeedLayout.RowPadRight;
            root.style.paddingTop = LootFeedLayout.RowPadY;
            root.style.paddingBottom = LootFeedLayout.RowPadY;
            root.RegisterCallback<PointerEnterEvent>(_ => OnRowHover(true));
            root.RegisterCallback<PointerLeaveEvent>(_ => OnRowHover(false));
            _stack.Add(root);

            // vidro escuro chanfrado + borda fina com glow na cor da raridade + varredura de brilho na entrada
            var graphic = new ChamferRowGraphic();
            root.Add(graphic);

            var slot = new VisualElement { name = "slot", pickingMode = PickingMode.Ignore };
            slot.style.position = Position.Relative;
            slot.style.width = LootFeedLayout.SlotSize;
            slot.style.height = LootFeedLayout.SlotSize;
            slot.style.flexShrink = 0;
            slot.style.marginRight = LootFeedLayout.SlotGap;
            slot.style.overflow = Overflow.Hidden;
            root.Add(slot);

            var glow = new VisualElement { name = "glow", pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            glow.style.left = LootFeedLayout.SlotGlowInset;
            glow.style.right = LootFeedLayout.SlotGlowInset;
            glow.style.top = LootFeedLayout.SlotGlowInset;
            glow.style.bottom = LootFeedLayout.SlotGlowInset;
            glow.style.borderTopWidth = 1.5f;
            glow.style.borderBottomWidth = 1.5f;
            glow.style.borderLeftWidth = 1.5f;
            glow.style.borderRightWidth = 1.5f;
            glow.style.borderTopLeftRadius = 3;
            glow.style.borderTopRightRadius = 3;
            glow.style.borderBottomLeftRadius = 3;
            glow.style.borderBottomRightRadius = 3;
            slot.Add(glow);

            var icon = new VisualElement { name = "icon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("pd-loot-feed-icon");
            icon.style.position = Position.Absolute;
            icon.style.left = LootFeedLayout.SlotIconInset;
            icon.style.right = LootFeedLayout.SlotIconInset;
            icon.style.top = LootFeedLayout.SlotIconInset;
            icon.style.bottom = LootFeedLayout.SlotIconInset;
            icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            icon.style.backgroundColor = Color.clear;
            slot.Add(icon);

            var fallback = new Label { name = "fallback", pickingMode = PickingMode.Ignore, text = "" };
            fallback.style.position = Position.Absolute;
            fallback.style.left = 0;
            fallback.style.right = 0;
            fallback.style.top = 0;
            fallback.style.bottom = 0;
            fallback.style.fontSize = 15;
            fallback.style.unityFontStyleAndWeight = FontStyle.Bold;
            fallback.style.unityTextAlign = TextAnchor.MiddleCenter;
            fallback.style.display = DisplayStyle.None;
            slot.Add(fallback);

            var name = new Label { name = "name", pickingMode = PickingMode.Ignore };
            name.style.flexGrow = 0;
            name.style.flexShrink = 0;
            name.style.fontSize = LootFeedLayout.NameFontSize;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.overflow = Overflow.Visible;
            name.style.textOverflow = TextOverflow.Clip;      // nunca reticências
            name.style.whiteSpace = WhiteSpace.Normal;        // passou da largura máxima: quebra em 2 linhas
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            name.style.marginLeft = 0; name.style.marginRight = 0;
            name.style.paddingLeft = 0; name.style.paddingRight = 0;
            name.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.90f) };
            var texts = new VisualElement { name = "texts", pickingMode = PickingMode.Ignore };
            texts.style.flexDirection = FlexDirection.Row;
            texts.style.alignItems = Align.Center;
            texts.style.flexShrink = 0;
            texts.style.flexGrow = 0;
            texts.Add(name);
            root.Add(texts);

            var amount = new Label { name = "amount", pickingMode = PickingMode.Ignore };
            amount.style.flexShrink = 0;
            amount.style.marginLeft = LootFeedLayout.AmountGap;
            amount.style.paddingLeft = 0; amount.style.paddingRight = 0;
            amount.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.90f) };
            amount.style.fontSize = LootFeedLayout.AmountFontSize;
            amount.style.unityFontStyleAndWeight = FontStyle.Bold;
            amount.style.unityTextAlign = TextAnchor.MiddleRight;
            texts.Add(amount);

            return new RowView
            {
                Root = root,
                Graphic = graphic,
                Slot = slot,
                Glow = glow,
                Icon = icon,
                Fallback = fallback,
                Name = name,
                Amount = amount,
                Texts = texts,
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
            float budget = LootFeedLayout.StackHeight(_rowsVisible) - LootFeedLayout.TabHeight - LootFeedLayout.TabGap;
            float y = LootFeedLayout.TabHeight + LootFeedLayout.TabGap;
            int fit = 0;
            for (int i = 0; i < shown; i++)
            {
                var entry = _model[i];
                var view = FindBound(entry);
                float h = view != null ? RowHeightOf(view) : LootFeedLayout.RowHeightForLines(LinesFor(entry));
                if (i > 0 && y + h - (LootFeedLayout.TabHeight + LootFeedLayout.TabGap) > budget + 0.5f) break; // nomes em 2 linhas ocupam mais
                fit = i + 1;
                if (view == null)
                {
                    view = Rent();
                    if (view == null) { y += h + LootFeedLayout.RowGap; continue; }
                    Bind(view, entry);
                    view.DisplayY = y;
                    if (!snap) view.DisplayY += step * 0.35f;
                }
                else if (entry.WantsPulse)
                {
                    view.Amount.text = entry.FormatFeedAmount();
                    view.PulseT = PulseDuration;
                    entry.WantsPulse = false;
                }
                y += h + LootFeedLayout.RowGap;
            }
            _rowsFit = fit;

            // linhas além do que cabe voltam ao pool (reaparecem quando as de cima saírem)
            for (int p = 0; p < PoolSize; p++)
            {
                var view = _pool[p];
                if (!view.InUse) continue;
                int idx = IndexOfModel(view.Bound);
                if (idx < 0 || idx >= _rowsFit) RecycleView(view);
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

            float yTop = LootFeedLayout.TabHeight + LootFeedLayout.TabGap;
            for (int i = 0; i < n; i++)
            {
                var entry = _model[i];
                var view = FindBound(entry);
                if (view == null) continue;
                if (_collapsed) { view.Root.style.display = DisplayStyle.None; continue; }

                float target = yTop;
                yTop += RowHeightOf(view) + LootFeedLayout.RowGap;

                if (view.SweepT >= 0f)
                {
                    if (entry.EnterDelay > 0f)
                    {
                        view.Graphic.Sweep01 = -1f;
                    }
                    else
                    {
                        view.SweepT += snap ? 0f : dt;
                        float k = view.SweepT / SweepDuration;
                        view.Graphic.Sweep01 = k >= 1f ? -1f : k;
                        if (k >= 1f) view.SweepT = -1f;
                        view.Graphic.MarkDirtyRepaint();
                    }
                }
                view.DisplayY = snap ? target : Mathf.Lerp(view.DisplayY, target, t);

                float alpha;
                float slide;
                if (entry.IsFading)
                {
                    alpha = Mathf.Clamp01(1f - entry.Fade01);
                    slide = LootFeedLayout.SlidePixels * entry.Fade01;
                }
                else
                {
                    float in01 = Mathf.Clamp01(entry.FadeIn01);
                    float easeIn = 1f - (1f - in01) * (1f - in01);
                    alpha = easeIn;
                    slide = LootFeedLayout.SlidePixels * 0.85f * (1f - easeIn);
                }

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
            float initAlpha = Mathf.Clamp01(entry.EffectiveAlpha);
            float initEase = entry.IsFading ? initAlpha : 1f - (1f - initAlpha) * (1f - initAlpha);
            float initSlide = entry.IsFading
                ? LootFeedLayout.SlidePixels * entry.Fade01
                : LootFeedLayout.SlidePixels * 0.85f * (1f - initEase);
            view.Root.style.display = DisplayStyle.Flex;
            view.Root.style.opacity = initEase;
            view.Root.style.translate = new Translate(initSlide, 0f);
            view.Root.style.scale = new Scale(Vector3.one);

            Color accent = AccentOf(entry);
            view.Graphic.Accent = accent;
            view.Graphic.Sweep01 = entry.EnterDelay > 0f ? -1f : 0f;
            view.SweepT = 0f;
            view.Graphic.MarkDirtyRepaint();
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
                SetTextColumnStacked(view, false);
                view.Name.text = entry.DisplayName ?? "";
                view.Name.style.color = accent;
                view.Name.style.display = DisplayStyle.Flex;
                view.Amount.style.flexGrow = 0;
                view.Amount.text = entry.FormatAmount();
                view.Amount.style.color = LootFeedPalette.AmountMuted;
                float amountW = LootFeedLayout.EstimateTextWidth(view.Amount.text, LootFeedLayout.AmountFontSize);
                view.Name.style.maxWidth = LootFeedLayout.NameMaxWidth(amountW);
                view.EstHeight = LootFeedLayout.RowHeightForLines(LootFeedLayout.NameLines(view.Name.text, amountW));
            }
            else
            {
                // XP / moedas: título pequeno em cima ("EXPERIÊNCIA") e valor com unidade embaixo ("+80 XP").
                SetTextColumnStacked(view, true);
                view.Name.text = entry.RewardTitle() ?? "";
                view.Name.style.color = new Color(accent.r, accent.g, accent.b, 0.82f);
                view.Name.style.display = DisplayStyle.Flex;
                view.Name.style.maxWidth = LootFeedLayout.NameMaxWidth(0f);
                view.Amount.style.flexGrow = 0;
                view.EstHeight = LootFeedLayout.RowHeight;
                view.Amount.text = entry.FormatFeedAmount();
                view.Amount.style.color = accent;
            }
        }

        /// <summary>Empilha título (linha pequena) sobre o valor para XP/moedas; itens voltam ao layout lado a lado.</summary>
        private static void SetTextColumnStacked(RowView view, bool stacked)
        {
            if (view.Texts == null) return;
            view.Texts.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
            view.Texts.style.alignItems = stacked ? Align.FlexStart : Align.Center;
            view.Texts.style.justifyContent = Justify.Center;
            if (stacked)
            {
                view.Name.style.fontSize = LootFeedLayout.RewardTitleFontSize;
                view.Name.style.letterSpacing = 1.6f;
                view.Name.style.whiteSpace = WhiteSpace.NoWrap;
                view.Name.style.marginBottom = 1f;
                view.Amount.style.marginLeft = 0;
                view.Amount.style.unityTextAlign = TextAnchor.MiddleLeft;
            }
            else
            {
                view.Name.style.fontSize = LootFeedLayout.NameFontSize;
                view.Name.style.letterSpacing = 0f;
                view.Name.style.whiteSpace = WhiteSpace.Normal;
                view.Name.style.marginBottom = 0f;
                view.Amount.style.marginLeft = LootFeedLayout.AmountGap;
                view.Amount.style.unityTextAlign = TextAnchor.MiddleRight;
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

        private const float SweepDuration = 0.75f;
        private int _rowsFit;

        private static int LinesFor(LootFeedEntry entry)
        {
            if (entry == null || entry.Kind != LootFeedEntryKind.Item) return 1;
            return LootFeedLayout.NameLines(entry.DisplayName ?? "", LootFeedLayout.EstimateTextWidth(entry.FormatAmount(), LootFeedLayout.AmountFontSize));
        }

        /// <summary>Altura real após o layout (nome em 2 linhas cresce); antes disso, a estimativa.</summary>
        private static float RowHeightOf(RowView view)
        {
            float h = view.Root.resolvedStyle.height;
            return float.IsNaN(h) || h < 1f ? view.EstHeight : Mathf.Max(LootFeedLayout.RowHeight, h);
        }

        /// <summary>Para testes/inspeção: linha visível i (na ordem do feed).</summary>
        public VisualElement RowRootAt(int index)
        {
            if (index < 0 || index >= _model.Count) return null;
            var v = FindBound(_model[index]);
            return v?.Root;
        }

        public Label RowNameAt(int index)
        {
            if (index < 0 || index >= _model.Count) return null;
            return FindBound(_model[index])?.Name;
        }

        public float RowEstimatedHeightAt(int index)
        {
            if (index < 0 || index >= _model.Count) return 0f;
            var v = FindBound(_model[index]);
            return v != null ? v.EstHeight : 0f;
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
            view.SweepT = -1f;
            if (view.Graphic != null) view.Graphic.Sweep01 = -1f;
            view.Icon.style.backgroundImage = StyleKeyword.None;
            view.Fallback.style.display = DisplayStyle.None;
            view.Fallback.text = "";
        }

        /// <summary>
        /// Fundo da linha do feed desenhado com Painter2D: polígono de cantos chanfrados (vidro escuro + reflexo
        /// no topo + leve tinta da raridade à esquerda), glow em 2 passadas e filete de 1 px na cor da raridade,
        /// e uma faixa de brilho inclinada que varre a linha quando ela entra (recortada no chanfro).
        /// </summary>
        public sealed class ChamferRowGraphic : VisualElement
        {
            public Color Accent = new Color(0.36f, 0.90f, 1f, 1f);
            public float Sweep01 = -1f;
            private static readonly Color Glass = new Color(0.016f, 0.026f, 0.064f, 1f);
            private readonly List<Vector2> _poly = new List<Vector2>(8);
            private readonly List<Vector2> _tmp = new List<Vector2>(16);
            private readonly List<Vector2> _out = new List<Vector2>(16);

            public ChamferRowGraphic()
            {
                name = "chamfer_bg";
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
                generateVisualContent += Draw;
            }

            public static void ChamferPoly(List<Vector2> pts, float w, float h, float c, float d)
            {
                pts.Clear();
                pts.Add(new Vector2(d, c)); pts.Add(new Vector2(c, d));
                pts.Add(new Vector2(w - c, d)); pts.Add(new Vector2(w - d, c));
                pts.Add(new Vector2(w - d, h - c)); pts.Add(new Vector2(w - c, h - d));
                pts.Add(new Vector2(c, h - d)); pts.Add(new Vector2(d, h - c));
            }

            private static void PathOf(Painter2D p, List<Vector2> pts)
            {
                p.BeginPath();
                p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
                p.ClosePath();
            }

            /// <summary>Recorta um polígono convexo por outro convexo (Sutherland–Hodgman), ambos no sentido horário.</summary>
            public static void Clip(List<Vector2> subject, List<Vector2> clip, List<Vector2> result, List<Vector2> scratch)
            {
                result.Clear(); result.AddRange(subject);
                for (int e = 0; e < clip.Count && result.Count > 0; e++)
                {
                    Vector2 a = clip[e], b = clip[(e + 1) % clip.Count];
                    scratch.Clear(); scratch.AddRange(result); result.Clear();
                    for (int i = 0; i < scratch.Count; i++)
                    {
                        Vector2 p = scratch[i], q = scratch[(i + 1) % scratch.Count];
                        float sp = Side(a, b, p), sq = Side(a, b, q);
                        if (sp >= 0f) result.Add(p);
                        if ((sp >= 0f) != (sq >= 0f))
                        {
                            float t = sp / (sp - sq);
                            result.Add(p + (q - p) * t);
                        }
                    }
                }
            }

            // y para baixo: "dentro" do polígono horário fica à direita da aresta → cruz >= 0
            private static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

            private void FillClipped(Painter2D p, List<Vector2> shape, Color c)
            {
                Clip(shape, _poly, _out, _tmp);
                if (_out.Count < 3) return;
                p.fillColor = c;
                PathOf(p, _out);
                p.Fill();
            }

            private void Draw(MeshGenerationContext mgc)
            {
                float w = contentRect.width, h = contentRect.height;
                if (w < 4f || h < 4f) return;
                var p = mgc.painter2D;
                float c = LootFeedLayout.Chamfer;
                var a = Accent;

                // glow externo (2 passadas largas e translúcidas)
                ChamferPoly(_poly, w, h, c, -1.5f);
                PathOf(p, _poly); p.lineJoin = LineJoin.Miter;
                p.strokeColor = new Color(a.r, a.g, a.b, 0.12f); p.lineWidth = 7f; p.Stroke();
                ChamferPoly(_poly, w, h, c, -0.5f);
                PathOf(p, _poly);
                p.strokeColor = new Color(a.r, a.g, a.b, 0.26f); p.lineWidth = 3.5f; p.Stroke();

                // vidro escuro
                ChamferPoly(_poly, w, h, c, 0f);
                p.fillColor = Glass;
                PathOf(p, _poly); p.Fill();

                // reflexo no topo e tinta da raridade à esquerda
                _tmp.Clear();
                var sheen = new List<Vector2> { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h * 0.46f), new Vector2(0, h * 0.46f) };
                FillClipped(p, sheen, new Color(0.62f, 0.80f, 1f, 0.08f));
                var tint = new List<Vector2> { new Vector2(0, 0), new Vector2(Mathf.Min(92f, w * 0.4f), 0), new Vector2(Mathf.Min(58f, w * 0.3f), h), new Vector2(0, h) };
                FillClipped(p, tint, new Color(a.r, a.g, a.b, 0.12f));

                // varredura de brilho na entrada
                if (Sweep01 >= 0f && Sweep01 < 1f)
                {
                    float e = Sweep01 * Sweep01 * (3f - 2f * Sweep01);
                    float cx = Mathf.Lerp(-0.2f * w - 36f, 1.2f * w + 36f, e);
                    float fade = Mathf.Sin(Mathf.PI * Sweep01);
                    Color sc = Color.Lerp(a, Color.white, 0.55f);
                    float[] widths = { 84f, 44f, 16f };
                    float[] alphas = { 0.07f, 0.11f, 0.20f };
                    for (int k = 0; k < 3; k++)
                    {
                        float hw = widths[k] * 0.5f, sk = h * 0.45f;
                        var band = new List<Vector2> { new Vector2(cx - hw + sk, 0), new Vector2(cx + hw + sk, 0), new Vector2(cx + hw - sk, h), new Vector2(cx - hw - sk, h) };
                        FillClipped(p, band, new Color(sc.r, sc.g, sc.b, alphas[k] * fade));
                    }
                }

                // filete de 1,5 px na cor da raridade + marca de 4 px à esquerda
                ChamferPoly(_poly, w, h, c, 0.75f);
                PathOf(p, _poly);
                p.strokeColor = new Color(a.r, a.g, a.b, 0.92f); p.lineWidth = 1.5f; p.Stroke();
                var notch = new List<Vector2> { new Vector2(0, c + 2f), new Vector2(4f, c + 2f), new Vector2(4f, h - c - 2f), new Vector2(0, h - c - 2f) };
                ChamferPoly(_poly, w, h, c, 0f);
                FillClipped(p, notch, new Color(a.r, a.g, a.b, 0.96f));
            }
        }

        private void RecycleAllRows()
        {
            for (int i = 0; i < PoolSize; i++)
                if (_pool[i] != null) RecycleView(_pool[i]);
        }

    }
}
