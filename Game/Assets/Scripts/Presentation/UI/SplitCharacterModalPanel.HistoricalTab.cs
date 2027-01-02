using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Visão exclusiva do compartimento de Itens Históricos / Únicos de Missão
    /// (Cristais do Destino, Chaves, Relíquias, Fragmentos e Equipamentos Históricos)
    /// com zero peso, zero consumo de espaços da grade 10×8 e proteção inalienável contra venda/descarte.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private const string HistoricalTabIconPrimaryResource = "Textures/UI/Tabs/tab_historical_icon";
        private const string HistoricalTabIconFallbackResource = "Textures/UI/Items/relic_cristal_genese_viva";
        private const string HistoricalCrystalIconResource = "Textures/UI/Items/crystal_01_materia";
        private const string HistoricalFragmentIconResource = "Textures/UI/Items/frag_01_materia";
        private const string HistoricalLockIconResource = "Textures/UI/Login/icon_login_lock";
        private const float HistoricalCardDoubleClickSeconds = 0.42f;

        // Paleta oficial Histórica: Obsidiana Neutra (#080808 / #0C090C) + Rosa Astral Imperial (#FF78C8) + Ouro Soberano (#FFE285)
        private static readonly Color HistRoseColor =
            new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1.00f);
        private static readonly Color HistGoldColor =
            new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1.00f);
        private static readonly Color HistRoseSoft = new Color(1.00f, 0.82f, 0.93f, 1.00f);
        private static readonly Color HistTextPrimary = new Color(0.96f, 0.94f, 0.95f, 1.00f);
        private static readonly Color HistTextBody = new Color(0.88f, 0.83f, 0.87f, 0.96f);
        private static readonly Color HistTextMuted = new Color(0.76f, 0.68f, 0.74f, 0.94f);
        private static readonly Color HistObsidianShell = new Color(0.031f, 0.031f, 0.031f, 0.98f);
        private static readonly Color HistObsidianCard = new Color(0.047f, 0.035f, 0.047f, 0.98f);
        private static readonly Color HistObsidianPill = new Color(0.040f, 0.032f, 0.040f, 0.98f);
        private static readonly Color HistEquippedGreen = new Color(0.45f, 0.95f, 0.72f, 1.00f);
        private static readonly Color HistCompareBetterColor = new Color(0.26f, 0.96f, 0.58f, 1.00f);
        private static readonly Color HistCompareBetterBg = new Color(0.04f, 0.10f, 0.04f, 0.96f);
        private static readonly Color HistCompareEqualColor = new Color(1.00f, 0.82f, 0.30f, 1.00f);
        private static readonly Color HistCompareEqualBg = new Color(0.09f, 0.07f, 0.02f, 0.96f);
        private static readonly Color HistCompareWorseColor = new Color(1.00f, 0.42f, 0.48f, 1.00f);
        private static readonly Color HistCompareWorseBg = new Color(0.10f, 0.03f, 0.04f, 0.96f);
        private static readonly Color HistCompareEquippedBg = new Color(0.04f, 0.09f, 0.04f, 0.96f);

        private HistoricalInventoryCategoryFilter _activeHistoricalCategoryFilter = HistoricalInventoryCategoryFilter.All;
        private string _selectedHistoricalItemId = string.Empty;
        private string _selectedHistoricalStackKey = string.Empty;

        private VisualElement _historicalTabRoot;
        private VisualElement _historicalInspectorHost;
        private readonly List<ItemStack> _historicalVisibleStacks = new List<ItemStack>();
        private readonly Dictionary<string, VisualElement> _historicalCardRefs =
            new Dictionary<string, VisualElement>(StringComparer.OrdinalIgnoreCase);
        private float _lastHistoricalCardClickTime = -10f;
        private string _lastHistoricalCardClickedKey = string.Empty;

        public HistoricalInventoryCategoryFilter ActiveHistoricalCategoryFilter => _activeHistoricalCategoryFilter;
        public string SelectedHistoricalItemId => _selectedHistoricalItemId;

        private void BuildHistoricalInventoryView(VisualElement root)
        {
            if (root == null) return;
            var lang = UiLang;

            EnsureFarmInventoryStylesheet(root);
            _inventory?.MigratePetsFromBag();
            _inventory?.MigrateFarmItemsFromBag();
            _inventory?.MigrateHistoricalItemsFromBag();

            _lastRenderedInventoryRef = _inventory;
            _lastRenderedInventoryGridHash = ComputeInventoryGridSignature(_inventory, _session);
            RefreshHeaderResourceIndicators();

            CancelActiveBagDrag();
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            CloseInventoryTypeFilterMenu();

            _historicalCardRefs.Clear();
            _historicalVisibleStacks.Clear();
            _historicalTabRoot = null;
            _historicalInspectorHost = null;

            // 1. Faixa exclusiva das 5 sub-abas históricas (renderizada dentro de MISSÕES -> HISTÓRICOS)
            root.Add(BuildHistoricalCategoryFilterRibbon());

            // 2. Painel exclusivo Histórico (obsidiana neutra + Rosa Astral #FF78C8 + Ouro Soberano #FFE285)
            var histRoot = new VisualElement { name = "historical_inventory_root" };
            EnsureFarmInventoryStylesheet(histRoot);
            _historicalTabRoot = histRoot;
            root.Add(histRoot);

            histRoot.Add(BuildHistoricalHeaderBanner(lang));

            var stacks = _inventory != null
                ? _inventory.GetFilteredHistoricalStacks(_activeHistoricalCategoryFilter)
                : new List<ItemStack>();
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i] != null && stacks[i].Quantity > 0 && !string.IsNullOrEmpty(stacks[i].ItemId))
                    _historicalVisibleStacks.Add(stacks[i]);
            }

            if (_historicalVisibleStacks.Count == 0)
            {
                _selectedHistoricalItemId = string.Empty;
                _selectedHistoricalStackKey = string.Empty;
                histRoot.Add(BuildHistoricalEmptyStateCard(lang));
                return;
            }

            EnsureValidSelectedHistoricalItem();

            // 3. Corpo dividido 60/40: Grade de Relíquias à esquerda + Inspetor Detalhado à direita
            var split = new VisualElement { name = "historical_inventory_split" };
            histRoot.Add(split);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "historical_grid_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            split.Add(scroll);

            var grid = new VisualElement { name = "historical_cards_grid" };
            scroll.Add(grid);

            for (int i = 0; i < _historicalVisibleStacks.Count; i++)
            {
                var st = _historicalVisibleStacks[i];
                var card = BuildHistoricalItemCard(st, lang);
                if (card != null)
                    grid.Add(card);
            }

            var inspector = new VisualElement { name = "historical_inspector_panel" };
            _historicalInspectorHost = inspector;
            split.Add(inspector);

            RebuildHistoricalInspectorPanel(lang);
        }

        private VisualElement BuildHistoricalHeaderBanner(GameLanguage lang)
        {
            var banner = new VisualElement { name = "historical_header_banner" };
            banner.style.flexDirection = FlexDirection.Row;
            banner.style.flexWrap = Wrap.Wrap;
            banner.style.alignItems = Align.Center;
            banner.style.justifyContent = Justify.SpaceBetween;
            banner.style.flexShrink = 0;
            banner.style.paddingTop = 8f;
            banner.style.paddingBottom = 8f;
            banner.style.paddingLeft = 12f;
            banner.style.paddingRight = 12f;
            banner.style.backgroundColor = HistObsidianCard;
            SetBorderWidth(banner.style, 1f);
            SetBorderColor(banner.style, new Color(HistRoseColor.r, HistRoseColor.g, HistRoseColor.b, 0.42f));
            banner.style.borderTopColor = new Color(HistGoldColor.r, HistGoldColor.g, HistGoldColor.b, 0.50f);
            SetBorderRadius(banner.style, 8f);

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.marginRight = 12f;

            var emblemWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemWrap.style.width = 40f;
            emblemWrap.style.height = 40f;
            emblemWrap.style.flexShrink = 0;
            emblemWrap.style.marginRight = 10f;
            emblemWrap.style.justifyContent = Justify.Center;
            emblemWrap.style.alignItems = Align.Center;
            emblemWrap.style.backgroundColor = Color.black;
            SetBorderWidth(emblemWrap.style, 1.3f);
            SetBorderColor(emblemWrap.style, new Color(HistRoseColor.r, HistRoseColor.g, HistRoseColor.b, 0.80f));
            emblemWrap.style.borderBottomColor = HistGoldColor;
            SetBorderRadius(emblemWrap.style, 8f);
            var emblemTex = LoadInventoryTabIcon(HistoricalTabIconPrimaryResource, HistoricalTabIconFallbackResource);
            if (emblemTex != null)
            {
                var img = new Image { image = emblemTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 32f;
                img.style.height = 32f;
                img.style.backgroundColor = Color.clear;
                emblemWrap.Add(img);
            }
            left.Add(emblemWrap);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleLbl = new Label(HistoricalInventoryLocalization.GetHistoricalHeaderTitle(lang))
            {
                name = "historical_header_title",
                userData = PreLocalizedText.Marker
            };
            titleLbl.style.fontSize = 16.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = HistGoldColor;
            titleLbl.style.letterSpacing = 1f;
            titleLbl.style.marginBottom = 2f;
            titleCol.Add(titleLbl);

            var subLbl = new Label(HistoricalInventoryLocalization.GetHistoricalHeaderSubtitle(lang))
            {
                name = "historical_header_subtitle",
                userData = PreLocalizedText.Marker
            };
            subLbl.style.fontSize = 11f;
            subLbl.style.color = HistTextBody;
            subLbl.style.whiteSpace = WhiteSpace.Normal;
            titleCol.Add(subLbl);

            left.Add(titleCol);
            banner.Add(left);

            // 4 pílulas de telemetria: Contagem Total, 0 kg na mochila, 0 espaços na mochila, Proteção Inalienável
            var pillsRow = new VisualElement { name = "historical_telemetry_pills" };
            pillsRow.style.flexDirection = FlexDirection.Row;
            pillsRow.style.flexWrap = Wrap.Wrap;
            pillsRow.style.alignItems = Align.Center;
            pillsRow.style.justifyContent = Justify.FlexEnd;
            pillsRow.style.flexShrink = 0;
            pillsRow.style.maxWidth = Length.Percent(100);

            int distinctCount = _inventory != null ? _inventory.DistinctHistoricalItemCount : 0;
            int totalQty = _inventory != null ? _inventory.TotalHistoricalItemQuantity : 0;

            pillsRow.Add(BuildHistoricalTelemetryPill(
                "hist_pill_count",
                HistoricalTabIconPrimaryResource,
                HistoricalInventoryLocalization.GetTelemetryCountPill(lang, distinctCount, totalQty),
                new Color(HistGoldColor.r, HistGoldColor.g, HistGoldColor.b, 0.72f),
                HistGoldColor,
                fallbackIcon: HistoricalTabIconFallbackResource));

            pillsRow.Add(BuildHistoricalTelemetryPill(
                "hist_pill_weight",
                HistoricalCrystalIconResource,
                HistoricalInventoryLocalization.GetTelemetryWeightPill(lang),
                new Color(HistRoseColor.r, HistRoseColor.g, HistRoseColor.b, 0.74f),
                HistRoseSoft));

            pillsRow.Add(BuildHistoricalTelemetryPill(
                "hist_pill_space",
                HistoricalFragmentIconResource,
                HistoricalInventoryLocalization.GetTelemetrySpacePill(lang),
                new Color(HistRoseColor.r, HistRoseColor.g, HistRoseColor.b, 0.74f),
                HistRoseColor));

            pillsRow.Add(BuildHistoricalTelemetryPill(
                "hist_pill_protection",
                HistoricalLockIconResource,
                HistoricalInventoryLocalization.GetTelemetryProtectionPill(lang),
                new Color(HistGoldColor.r, HistGoldColor.g, HistGoldColor.b, 0.78f),
                HistGoldColor));

            banner.Add(pillsRow);
            return banner;
        }

        private static VisualElement BuildHistoricalTelemetryPill(
            string name,
            string iconPath,
            string text,
            Color borderColor,
            Color textColor,
            string fallbackIcon = null)
        {
            var pill = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            pill.AddToClassList("pd-hist-struct-pill");
            SetBorderColor(pill.style, borderColor);

            var icon = CreateRibbonIcon(iconPath, 15f, name + "_icon", fallbackIcon);
            if (icon != null)
            {
                icon.style.marginRight = 5f;
                pill.Add(icon);
            }

            var lbl = new Label(text)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            lbl.style.color = textColor;
            pill.Add(lbl);
            return pill;
        }

        private VisualElement BuildHistoricalItemCard(ItemStack stack, GameLanguage lang)
        {
            if (stack == null || string.IsNullOrEmpty(stack.ItemId)) return null;
            var def = ItemCatalog.Get(stack.ItemId) ?? ItemCatalog.Get(stack.ItemId.ToLowerInvariant());
            if (def == null) return null;

            string stackKey = MakeHistoricalStackKey(def.Id, stack.Quality);
            bool selected = string.Equals(stackKey, _selectedHistoricalStackKey, StringComparison.OrdinalIgnoreCase);
            var histCat = InventorySystem.ClassifyHistoricalCategory(def);
            string capturedId = def.Id;
            ItemQuality capturedQuality = stack.Quality;

            var card = new Button(() => OnHistoricalCardClicked(capturedId, capturedQuality))
            {
                name = stack.Quality == ItemQuality.Normal
                    ? $"historical_card_{def.Id}"
                    : $"historical_card_{def.Id}_{stack.Quality}",
                text = string.Empty
            };
            card.AddToClassList("pd-hist-card");
            if (selected)
                card.AddToClassList("pd-hist-card--selected");
            card.userData = stack;
            if (!_historicalCardRefs.ContainsKey(stackKey))
                _historicalCardRefs[stackKey] = card;

            // Linha superior: categoria + badge "◆ ÚNICO" em Rosa Astral (#FF78C8) e Ouro Soberano (#FFE285)
            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.flexWrap = Wrap.Wrap;
            topRow.style.alignItems = Align.Center;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.marginBottom = 6f;

            var tagLbl = new Label(GetShortHistoricalCardTag(def, histCat, lang))
            {
                name = $"historical_card_tag_{def.Id}",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            tagLbl.AddToClassList("pd-hist-card-tag");
            tagLbl.style.marginRight = 4f;
            tagLbl.style.marginBottom = 2f;
            topRow.Add(tagLbl);

            var uniqueBadge = new Label(GetShortUniqueBadge(lang))
            {
                name = $"historical_card_unique_{def.Id}",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            uniqueBadge.style.fontSize = 9.5f;
            uniqueBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            uniqueBadge.style.color = HistGoldColor;
            uniqueBadge.style.backgroundColor = HistObsidianPill;
            uniqueBadge.style.paddingLeft = 5f;
            uniqueBadge.style.paddingRight = 5f;
            uniqueBadge.style.paddingTop = 1f;
            uniqueBadge.style.paddingBottom = 1f;
            uniqueBadge.style.marginBottom = 2f;
            uniqueBadge.style.whiteSpace = WhiteSpace.NoWrap;
            SetBorderWidth(uniqueBadge.style, 1f);
            SetBorderColor(uniqueBadge.style, HistRoseColor);
            SetBorderRadius(uniqueBadge.style, 4f);
            topRow.Add(uniqueBadge);
            card.Add(topRow);

            // Vitrine central quadrada em preto puro #000000
            var artSocket = new VisualElement { pickingMode = PickingMode.Ignore };
            artSocket.AddToClassList("pd-hist-card-icon-wrap");
            artSocket.style.position = Position.Relative;
            artSocket.style.overflow = Overflow.Hidden;

            var tex = ResolveItemIconTexture(stack.ItemId) ?? ResolveItemIconTexture(def.Id);
            if (tex != null)
            {
                var img = new Image
                {
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = 74f;
                img.style.height = 74f;
                img.style.backgroundColor = Color.clear;
                artSocket.Add(img);
            }

            if (IsEquippableHistoricalItem(def) && _unit != null)
            {
                TryAttachEquipComparisonArrow(
                    artSocket,
                    def,
                    _unit,
                    isLargeTile: false,
                    compareSlot: EquipmentSlot.None,
                    compactOverlay: false);
            }
            card.Add(artSocket);

            // Título localizado
            var nameLbl = new Label(HistoricalInventoryLocalization.GetItemName(def, lang))
            {
                name = $"historical_card_title_{def.Id}",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            nameLbl.AddToClassList("pd-hist-card-title");
            nameLbl.style.minHeight = 30f;
            nameLbl.style.color = selected ? HistGoldColor : HistRoseSoft;
            card.Add(nameLbl);

            // Rodapé: quantidade ("◆" ou "×N") + peso/espaço zero ("0 kg · 0 esp.")
            var footerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            footerRow.AddToClassList("pd-hist-card-footer");

            string qtyText = stack.Quantity > 1 ? $"×{stack.Quantity}" : "◆";
            var qtyLbl = new Label(qtyText)
            {
                name = $"historical_card_qty_{def.Id}",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            qtyLbl.AddToClassList("pd-hist-card-qty");
            footerRow.Add(qtyLbl);

            string weightText = LocalizationCatalog.IsPortuguese(lang)
                ? "0 kg · 0 esp."
                : HistoricalInventoryLocalization.GetZeroWeightZeroSpaceBadge(lang);
            var weightLbl = new Label(weightText)
            {
                name = $"historical_card_weight_{def.Id}",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            weightLbl.AddToClassList("pd-hist-card-weight");
            footerRow.Add(weightLbl);

            card.Add(footerRow);
            ApplyHistoricalCardSelectionStyle(card, selected);
            return card;
        }

        private void OnHistoricalCardClicked(string itemId, ItemQuality quality)
        {
            if (string.IsNullOrEmpty(itemId)) return;

            string stackKey = MakeHistoricalStackKey(itemId, quality);
            float now = Time.realtimeSinceStartup;
            bool isDoubleClick = string.Equals(_lastHistoricalCardClickedKey, stackKey, StringComparison.OrdinalIgnoreCase)
                && _lastHistoricalCardClickTime >= 0f
                && (now - _lastHistoricalCardClickTime) <= HistoricalCardDoubleClickSeconds;

            _lastHistoricalCardClickedKey = stackKey;
            _lastHistoricalCardClickTime = isDoubleClick ? -10f : now;

            SelectHistoricalCardWithoutScrollReset(itemId, quality);

            if (isDoubleClick)
            {
                var def = ItemCatalog.Get(itemId) ?? ItemCatalog.Get(itemId.ToLowerInvariant());
                if (IsEquippableHistoricalItem(def))
                    EquipHistoricalItemFromTab(def.Id);
            }
        }

        private void SelectHistoricalCardWithoutScrollReset(string itemId, ItemQuality quality)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            string prevKey = _selectedHistoricalStackKey;
            string nextKey = MakeHistoricalStackKey(itemId, quality);
            _selectedHistoricalItemId = itemId;
            _selectedHistoricalStackKey = nextKey;

            if (!string.IsNullOrEmpty(prevKey) && _historicalCardRefs.TryGetValue(prevKey, out var prevCard))
                ApplyHistoricalCardSelectionStyle(prevCard, selected: false);

            if (_historicalCardRefs.TryGetValue(nextKey, out var curCard))
                ApplyHistoricalCardSelectionStyle(curCard, selected: true);

            RebuildHistoricalInspectorPanel(UiLang);
        }

        private static void ApplyHistoricalCardSelectionStyle(VisualElement card, bool selected)
        {
            if (card == null) return;
            if (selected)
                card.AddToClassList("pd-hist-card--selected");
            else
                card.RemoveFromClassList("pd-hist-card--selected");

            var title = card.Q<Label>(className: "pd-hist-card-title");
            if (title != null)
                title.style.color = selected ? HistGoldColor : HistRoseSoft;
        }

        private void RebuildHistoricalInspectorPanel(GameLanguage lang)
        {
            if (_historicalInspectorHost == null) return;
            _historicalInspectorHost.Clear();

            var selStack = FindSelectedHistoricalStack();
            var selDef = selStack != null
                ? (ItemCatalog.Get(selStack.ItemId) ?? ItemCatalog.Get(selStack.ItemId.ToLowerInvariant()))
                : null;

            if (selStack == null || selDef == null)
            {
                var emptyBox = new VisualElement();
                emptyBox.AddToClassList("pd-hist-empty-box");

                var title = new Label(HistoricalInventoryLocalization.GetEmptyStateTitle(lang))
                {
                    userData = PreLocalizedText.Marker
                };
                title.style.fontSize = 15f;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.color = HistGoldColor;
                title.style.unityTextAlign = TextAnchor.MiddleCenter;
                title.style.marginBottom = 6f;
                emptyBox.Add(title);

                var body = new Label(HistoricalInventoryLocalization.GetEmptyStateBody(lang))
                {
                    userData = PreLocalizedText.Marker
                };
                body.style.fontSize = 12f;
                body.style.color = HistTextBody;
                body.style.whiteSpace = WhiteSpace.Normal;
                body.style.unityTextAlign = TextAnchor.MiddleCenter;
                emptyBox.Add(body);

                _historicalInspectorHost.Add(emptyBox);
                PDDesignSystem.BoostMenuTypography(_historicalInspectorHost);
                return;
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "historical_inspector_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minWidth = 0;
            scroll.style.minHeight = 0;
            scroll.style.paddingRight = 4f;
            _historicalInspectorHost.Add(scroll);

            // 1. Cartão Hero com ícone 96x96 emoldurado em #FF78C8 + #FFE285, nome, selo de raridade, categoria, descrição e peso zero
            scroll.Add(BuildHistoricalHeroInspectorCard(selStack, selDef, lang));

            // 2. Cartão de Proteção Inalienável + Peso/Espaço Zero
            scroll.Add(BuildHistoricalProtectionInspectorCard(selStack, selDef, lang));

            // 3. Cartão de Efeitos / Atributos / Papel Narrativo
            scroll.Add(BuildHistoricalEffectsInspectorCard(selDef, lang));

            // 4. Barra de Ação (apenas Equipar para equipamentos ou Encaixar para Cristais do Destino; NUNCA descarte/venda)
            var actionBar = BuildHistoricalActionFooter(selDef, lang);
            if (actionBar != null)
                _historicalInspectorHost.Add(actionBar);

            PDDesignSystem.BoostMenuTypography(_historicalInspectorHost);
        }

        private VisualElement BuildHistoricalHeroInspectorCard(ItemStack selStack, ItemDefinition selDef, GameLanguage lang)
        {
            var heroCard = new VisualElement { name = "historical_inspector_hero_card" };
            heroCard.AddToClassList("pd-hist-inspector-card");

            var hdrRow = new VisualElement();
            hdrRow.style.flexDirection = FlexDirection.Row;
            hdrRow.style.alignItems = Align.Center;

            var showcase = new VisualElement { name = "historical_inspector_art_socket", pickingMode = PickingMode.Ignore };
            showcase.style.width = 96f;
            showcase.style.height = 96f;
            showcase.style.flexShrink = 0;
            showcase.style.position = Position.Relative;
            showcase.style.overflow = Overflow.Hidden;
            showcase.style.marginRight = 12f;
            showcase.style.justifyContent = Justify.Center;
            showcase.style.alignItems = Align.Center;
            showcase.style.backgroundColor = Color.black;
            SetBorderWidth(showcase.style, 2f);
            SetBorderColor(showcase.style, HistRoseColor);
            showcase.style.borderTopColor = HistGoldColor;
            showcase.style.borderBottomColor = HistGoldColor;
            SetBorderRadius(showcase.style, 8f);

            var tex = ResolveItemIconTexture(selStack.ItemId) ?? ResolveItemIconTexture(selDef.Id);
            if (tex != null)
            {
                var img = new Image
                {
                    name = "historical_inspector_icon",
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = 84f;
                img.style.height = 84f;
                img.style.backgroundColor = Color.clear;
                showcase.Add(img);
            }
            if (IsEquippableHistoricalItem(selDef) && _unit != null && !IsHistoricalItemEquippedOnUnit(_unit, selDef.Id))
            {
                TryAttachEquipComparisonArrow(
                    showcase,
                    selDef,
                    _unit,
                    isLargeTile: true,
                    compareSlot: EquipmentSlot.None,
                    compactOverlay: false);
            }
            hdrRow.Add(showcase);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleLbl = new Label(HistoricalInventoryLocalization.GetItemName(selDef, lang))
            {
                name = "historical_inspector_title",
                userData = PreLocalizedText.Marker
            };
            titleLbl.style.fontSize = 17.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = HistRoseColor;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.marginBottom = 5f;
            titleCol.Add(titleLbl);

            var badgesRow = new VisualElement();
            badgesRow.style.flexDirection = FlexDirection.Row;
            badgesRow.style.flexWrap = Wrap.Wrap;
            badgesRow.style.alignItems = Align.Center;
            badgesRow.style.minWidth = 0;

            var tierPill = new Label("◆ " + HistoricalItemRules.TierLabel(lang))
            {
                name = "historical_inspector_tier_pill",
                userData = PreLocalizedText.Marker
            };
            tierPill.style.fontSize = 10f;
            tierPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            tierPill.style.color = HistGoldColor;
            tierPill.style.backgroundColor = HistObsidianPill;
            tierPill.style.paddingLeft = 7f;
            tierPill.style.paddingRight = 7f;
            tierPill.style.paddingTop = 2f;
            tierPill.style.paddingBottom = 2f;
            tierPill.style.marginRight = 6f;
            tierPill.style.marginBottom = 4f;
            tierPill.style.flexShrink = 1;
            tierPill.style.whiteSpace = WhiteSpace.Normal;
            tierPill.style.maxWidth = Length.Percent(100);
            SetBorderWidth(tierPill.style, 1f);
            SetBorderColor(tierPill.style, HistRoseColor);
            SetBorderRadius(tierPill.style, 4f);
            badgesRow.Add(tierPill);

            var catTag = new Label(HistoricalInventoryLocalization.FormatEquipmentCategoryLabel(selDef, lang))
            {
                name = "historical_inspector_category",
                userData = PreLocalizedText.Marker
            };
            catTag.AddToClassList("pd-hist-card-tag");
            catTag.style.flexShrink = 1;
            catTag.style.whiteSpace = WhiteSpace.Normal;
            catTag.style.maxWidth = Length.Percent(100);
            catTag.style.marginBottom = 4f;
            badgesRow.Add(catTag);

            if (IsEquippableHistoricalItem(selDef) && _unit != null)
            {
                var heroComparePill = BuildHistoricalComparisonPill(
                    selDef,
                    _unit,
                    lang,
                    "historical_inspector_hero_compare_pill");
                if (heroComparePill != null)
                {
                    heroComparePill.style.marginLeft = 6f;
                    heroComparePill.style.marginBottom = 4f;
                    badgesRow.Add(heroComparePill);
                }
            }

            titleCol.Add(badgesRow);

            var weightLine = new Label(HistoricalInventoryLocalization.GetInspectorWeightSpaceLine(lang))
            {
                name = "historical_inspector_weight_space",
                userData = PreLocalizedText.Marker
            };
            weightLine.style.fontSize = 11f;
            weightLine.style.unityFontStyleAndWeight = FontStyle.Bold;
            weightLine.style.color = HistGoldColor;
            weightLine.style.whiteSpace = WhiteSpace.Normal;
            weightLine.style.marginTop = 2f;
            titleCol.Add(weightLine);

            hdrRow.Add(titleCol);
            heroCard.Add(hdrRow);

            string itemDesc = HistoricalInventoryLocalization.GetItemDescription(selDef, lang);
            if (!string.IsNullOrWhiteSpace(itemDesc))
            {
                var descLbl = new Label(itemDesc)
                {
                    name = "historical_inspector_description",
                    userData = PreLocalizedText.Marker
                };
                descLbl.style.fontSize = 12f;
                descLbl.style.color = HistTextBody;
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.marginTop = 8f;
                heroCard.Add(descLbl);
            }

            return heroCard;
        }

        private VisualElement BuildHistoricalProtectionInspectorCard(ItemStack selStack, ItemDefinition selDef, GameLanguage lang)
        {
            var card = new VisualElement { name = "historical_inspector_protection_card" };
            card.AddToClassList("pd-hist-inspector-card");

            var hdr = new Label(HistoricalInventoryLocalization.GetInspectorProtectionTitle(lang))
            {
                userData = PreLocalizedText.Marker
            };
            hdr.AddToClassList("pd-hist-inspector-card-title");
            card.Add(hdr);

            var seal = BuildHistoricalSeal(selDef);
            if (seal != null)
            {
                seal.style.marginBottom = 6f;
                card.Add(seal);
            }

            card.Add(BuildHistoricalStatRow(
                HistoricalInventoryLocalization.GetInspectorSectionWeightSpaceTitle(lang),
                HistoricalInventoryLocalization.GetZeroWeightZeroSpaceBadge(lang),
                HistRoseSoft));

            card.Add(BuildHistoricalStatRow(
                GetWeightRuleLabel(lang),
                HistoricalInventoryLocalization.GetTelemetryWeightPill(lang),
                HistGoldColor));

            card.Add(BuildHistoricalStatRow(
                GetSpaceRuleLabel(lang),
                HistoricalInventoryLocalization.GetTelemetrySpacePill(lang),
                HistRoseColor));

            if (selStack.Quantity > 1)
            {
                card.Add(BuildHistoricalStatRow(
                    GetQuantityLabel(lang),
                    $"×{selStack.Quantity}",
                    HistGoldColor));
            }

            string storyOrigin = HistoricalInventoryLocalization.FormatStoryOriginLabel(selDef.Id, lang);
            if (!string.IsNullOrEmpty(storyOrigin))
            {
                card.Add(BuildHistoricalStatRow(
                    HistoricalInventoryLocalization.GetInspectorStoryOriginLabel(lang),
                    storyOrigin,
                    HistTextPrimary));
            }

            return card;
        }

        private VisualElement BuildHistoricalEffectsInspectorCard(ItemDefinition selDef, GameLanguage lang)
        {
            var card = new VisualElement { name = "historical_inspector_effects_card" };
            card.AddToClassList("pd-hist-inspector-card");

            var hdr = new Label(HistoricalInventoryLocalization.GetInspectorEffectsTitle(lang))
            {
                userData = PreLocalizedText.Marker
            };
            hdr.AddToClassList("pd-hist-inspector-card-title");
            card.Add(hdr);

            if (DestinyCrystalGems.IsDestinyCrystal(selDef.Id))
            {
                string[] localizedEffects = HistoricalInventoryLocalization.GetCrystalEffectLines(selDef.Id, lang);
                IReadOnlyList<string> effectLines = (localizedEffects != null && localizedEffects.Length > 0)
                    ? (IReadOnlyList<string>)localizedEffects
                    : DestinyCrystalGems.EffectLines(selDef.Id, lang == GameLanguage.BR || lang == GameLanguage.PT);

                var crystalDef = DestinyCrystalCatalog.GetById(selDef.Id);
                if (crystalDef != null)
                {
                    card.Add(BuildHistoricalStatRow(
                        GetDestinySocketLabel(lang),
                        $"{crystalDef.SwordSocketSlotIndex + 1} / {DestinyCrystalGems.SocketCount}",
                        HistGoldColor));
                }

                for (int i = 0; i < effectLines.Count; i++)
                {
                    string displayLine = effectLines[i];
                    if (string.IsNullOrWhiteSpace(displayLine)) continue;

                    var effRow = new VisualElement { pickingMode = PickingMode.Ignore };
                    effRow.AddToClassList("pd-hist-stat-row");

                    var effLbl = new Label("✦ " + displayLine)
                    {
                        pickingMode = PickingMode.Ignore,
                        userData = PreLocalizedText.Marker
                    };
                    effLbl.style.fontSize = 11.5f;
                    effLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    effLbl.style.color = HistGoldColor;
                    effLbl.style.whiteSpace = WhiteSpace.Normal;
                    effRow.Add(effLbl);
                    card.Add(effRow);
                }

                string loreSummary = HistoricalInventoryLocalization.GetCrystalLoreSummary(selDef.Id, lang);
                if (!string.IsNullOrWhiteSpace(loreSummary))
                {
                    var loreBox = BuildHistoricalHighlightNoteBox("◆ " + loreSummary, HistRoseColor, HistRoseSoft);
                    loreBox.name = "historical_inspector_crystal_lore";
                    card.Add(loreBox);
                }

                return card;
            }

            if (selDef.Category == ItemCategory.Equipment)
            {
                if (IsEquippableHistoricalItem(selDef) && _unit != null)
                {
                    var compareBox = BuildHistoricalEquipmentComparisonBox(selDef, _unit, lang);
                    if (compareBox != null)
                        card.Add(compareBox);
                }

                var pillsWrap = new VisualElement { name = "historical_inspector_stat_pills" };
                pillsWrap.style.flexDirection = FlexDirection.Row;
                pillsWrap.style.flexWrap = Wrap.Wrap;
                pillsWrap.style.alignItems = Align.Center;
                pillsWrap.style.marginBottom = 4f;

                int addedPills = 0;
                void TryAddStatPill(string label, string valText, Color borderCol, Color valueCol)
                {
                    if (string.IsNullOrEmpty(valText)) return;
                    pillsWrap.Add(BuildEquipmentStatPill(label, valText, borderCol, valueCol));
                    addedPills++;
                }

                int holderLevel = _unit != null ? _unit.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
                int bonusAtk = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusAtk, holderLevel);
                int bonusMag = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusMag, holderLevel);
                int bonusDef = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusDef, holderLevel);
                int bonusMDef = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusMDef, holderLevel);
                int bonusMaxHp = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusMaxHp, holderLevel);
                int bonusMaxMp = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusMaxMp, holderLevel);
                float bonusCrit = UniqueWeaponScalingSystem.ScaleFloatBonus(selDef, selDef.BonusCritChance, holderLevel);
                int bonusSpeed = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusSpeed, holderLevel);
                int bonusStr = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusStr, holderLevel);
                int bonusInt = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusInt, holderLevel);
                int bonusDex = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusDex, holderLevel);
                int bonusSta = UniqueWeaponScalingSystem.ScaleIntBonus(selDef, selDef.BonusSta, holderLevel);
                float bonusHit = UniqueWeaponScalingSystem.ScaleFloatBonus(selDef, selDef.BonusHitChance, holderLevel);
                float bonusAtkSpd = UniqueWeaponScalingSystem.ScaleFloatBonus(selDef, selDef.BonusAttackSpeedPercent, holderLevel);
                float bonusDebuffRes = UniqueWeaponScalingSystem.ScaleFloatBonus(selDef, selDef.BonusDebuffResistPercent, holderLevel);
                float bonusElemRes = UniqueWeaponScalingSystem.ScaleFloatBonus(selDef, selDef.BonusElementalResistPercent, holderLevel);

                if (bonusAtk != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("ATK", lang), FormatSignedInt(bonusAtk), HistRoseColor, HistGoldColor);
                if (bonusMag != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("MAG", lang), FormatSignedInt(bonusMag), HistRoseColor, HistRoseSoft);
                if (bonusDef != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("DEF", lang), FormatSignedInt(bonusDef), HistGoldColor, HistTextPrimary);
                if (bonusMDef != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("MDEF", lang), FormatSignedInt(bonusMDef), HistGoldColor, HistTextPrimary);
                if (bonusMaxHp != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("HP", lang), FormatSignedInt(bonusMaxHp), HistEquippedGreen, HistEquippedGreen);
                if (bonusMaxMp != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("MP", lang), FormatSignedInt(bonusMaxMp), HistRoseSoft, HistRoseSoft);
                if (Math.Abs(bonusCrit) > 0.0001f)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("CRIT", lang), FormatSignedPercent(bonusCrit * 100f), HistGoldColor, HistGoldColor);
                if (bonusSpeed != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("SPD", lang), FormatSignedInt(bonusSpeed), HistRoseColor, HistRoseSoft);
                if (bonusStr != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("STR", lang), FormatSignedInt(bonusStr), HistGoldColor, HistTextPrimary);
                if (bonusInt != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("INT", lang), FormatSignedInt(bonusInt), HistRoseColor, HistTextPrimary);
                if (bonusDex != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("DEX", lang), FormatSignedInt(bonusDex), HistRoseColor, HistTextPrimary);
                if (bonusSta != 0)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("VIT", lang), FormatSignedInt(bonusSta), HistGoldColor, HistTextPrimary);
                if (Math.Abs(bonusHit) > 0.0001f)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("HIT", lang), FormatSignedPercent(bonusHit * 100f), HistGoldColor, HistTextPrimary);
                if (Math.Abs(bonusAtkSpd) > 0.0001f)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("ASPD", lang), FormatSignedPercent(bonusAtkSpd * 100f), HistRoseColor, HistRoseSoft);
                if (Math.Abs(bonusDebuffRes) > 0.0001f)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("DEBUFF_RES", lang), FormatSignedPercent(bonusDebuffRes * 100f), HistGoldColor, HistTextPrimary);
                if (Math.Abs(bonusElemRes) > 0.0001f)
                    TryAddStatPill(HistoricalInventoryLocalization.GetStatPillShortLabel("ELEM_RES", lang), FormatSignedPercent(bonusElemRes * 100f), HistEquippedGreen, HistEquippedGreen);
                if (selDef.GemSlots > 0)
                    TryAddStatPill(GetGemSlotsPillLabel(lang), selDef.GemSlots.ToString(), HistRoseColor, HistGoldColor);

                if (addedPills > 0)
                    card.Add(pillsWrap);

                string specialEffect = HistoricalInventoryLocalization.GetItemSpecialEffect(selDef, lang);
                if (!string.IsNullOrWhiteSpace(specialEffect))
                {
                    var spBox = BuildHistoricalHighlightNoteBox(
                        "★ " + specialEffect,
                        HistGoldColor,
                        HistGoldColor);
                    spBox.name = "historical_inspector_special_effect";
                    card.Add(spBox);
                }
                else if (addedPills == 0)
                {
                    string fallbackDesc = HistoricalInventoryLocalization.GetItemDescription(selDef, lang);
                    if (!string.IsNullOrWhiteSpace(fallbackDesc))
                    {
                        var descBox = BuildHistoricalHighlightNoteBox(
                            fallbackDesc,
                            HistRoseColor,
                            HistTextBody);
                        card.Add(descBox);
                    }
                }

                if (DestinyCrystalGems.IsSwordOfDestiny(selDef.Id))
                {
                    card.Add(BuildHistoricalStatRow(
                        GetDestinySocketLabel(lang),
                        $"{DestinyCrystalGems.SocketCount} + {selDef.GemSlots}",
                        HistGoldColor));
                }

                return card;
            }

            // Chaves, Fragmentos e Relíquias Narrativas: papel na história, descrição e efeito especial
            string storyDesc = HistoricalInventoryLocalization.GetItemDescription(selDef, lang);
            if (!string.IsNullOrWhiteSpace(storyDesc))
            {
                var loreBox = BuildHistoricalHighlightNoteBox(
                    storyDesc,
                    HistRoseColor,
                    HistTextBody);
                loreBox.name = "historical_inspector_story_role";
                card.Add(loreBox);
            }

            string storySpecial = HistoricalInventoryLocalization.GetItemSpecialEffect(selDef, lang);
            if (!string.IsNullOrWhiteSpace(storySpecial))
            {
                var spBox = BuildHistoricalHighlightNoteBox(
                    "★ " + storySpecial,
                    HistGoldColor,
                    HistGoldColor);
                spBox.name = "historical_inspector_special_effect";
                card.Add(spBox);
            }

            string missionRole = BuildHistoricalMissionRoleNote(selDef, lang);
            if (!string.IsNullOrEmpty(missionRole))
            {
                card.Add(BuildHistoricalStatRow(
                    GetMissionRoleRowLabel(lang),
                    missionRole,
                    HistRoseSoft));
            }

            return card;
        }

        private VisualElement BuildHistoricalActionFooter(ItemDefinition selDef, GameLanguage lang)
        {
            if (selDef == null) return null;

            bool canEquip = IsEquippableHistoricalItem(selDef);
            bool isDestinyCrystal = DestinyCrystalGems.IsDestinyCrystal(selDef.Id);
            if (!canEquip && !isDestinyCrystal)
                return null;

            var footer = new VisualElement { name = "historical_inspector_action_footer" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.flexWrap = Wrap.Wrap;
            footer.style.alignItems = Align.Center;
            footer.style.flexShrink = 0;
            footer.style.marginTop = 8f;
            footer.style.paddingTop = 8f;
            footer.style.borderTopWidth = 1f;
            footer.style.borderTopColor = new Color(HistRoseColor.r, HistRoseColor.g, HistRoseColor.b, 0.28f);

            if (canEquip)
            {
                string capturedId = selDef.Id;
                bool alreadyEquipped = IsHistoricalItemEquippedOnUnit(_unit, capturedId);
                var equipBtn = new Button(() => EquipHistoricalItemFromTab(capturedId))
                {
                    name = "btn_hist_equip_item",
                    text = HistoricalInventoryLocalization.GetEquipActionLabel(lang, alreadyEquipped),
                    userData = PreLocalizedText.Marker
                };
                equipBtn.AddToClassList("pd-hist-action-btn");
                equipBtn.style.flexGrow = 1f;
                equipBtn.style.flexShrink = 1f;
                equipBtn.style.minWidth = 0f;
                equipBtn.style.maxWidth = Length.Percent(100);
                equipBtn.style.whiteSpace = WhiteSpace.Normal;
                equipBtn.style.marginRight = isDestinyCrystal ? 6f : 0f;
                footer.Add(equipBtn);
            }

            if (isDestinyCrystal)
            {
                string capturedCrystalId = selDef.Id;
                var socketBtn = new Button(() =>
                {
                    _selectedGemIdForSocket = capturedCrystalId;
                    _equipShowGemsSubView = true;
                    SelectTab(CharacterModalTab.Equipment);
                })
                {
                    name = "btn_hist_open_gem_sockets",
                    text = HistoricalInventoryLocalization.GetOpenDestinySocketsActionLabel(lang),
                    userData = PreLocalizedText.Marker
                };
                socketBtn.AddToClassList("pd-hist-action-btn");
                socketBtn.style.flexGrow = 1f;
                socketBtn.style.flexShrink = 1f;
                socketBtn.style.minWidth = 0f;
                socketBtn.style.maxWidth = Length.Percent(100);
                socketBtn.style.whiteSpace = WhiteSpace.Normal;
                socketBtn.style.marginRight = 0f;
                footer.Add(socketBtn);
            }

            return footer;
        }

        private void EquipHistoricalItemFromTab(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            var def = ItemCatalog.Get(itemId) ?? ItemCatalog.Get(itemId.ToLowerInvariant());
            if (!IsEquippableHistoricalItem(def)) return;

            if (_unit == null)
            {
                var session = ResolveSession();
                if (session?.PlayerSquad != null && session.PlayerSquad.Count > 0)
                    _unit = session.PlayerSquad[0];
            }
            if (_unit == null) return;

            if (TryEquipItemWithStatBanner(def.Id, out string reason))
            {
                ResolveSession()?.NotifyStateChanged();
                _heroStage?.RefreshEquippedLoadout(_unit);
                RefreshHeaderResourceIndicators();
                RefreshActiveTabContent();
            }
            else
            {
                string errMsg = string.IsNullOrEmpty(reason)
                    ? GetCannotEquipItemFallback(UiLang)
                    : reason;
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.2f, ResolveItemIconTexture(def.Id));
            }
        }

        private VisualElement BuildHistoricalEmptyStateCard(GameLanguage lang)
        {
            var box = new VisualElement { name = "historical_empty_state_box" };
            box.AddToClassList("pd-hist-empty-box");

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.style.width = 76f;
            emblem.style.height = 76f;
            emblem.style.backgroundColor = Color.black;
            emblem.style.justifyContent = Justify.Center;
            emblem.style.alignItems = Align.Center;
            emblem.style.marginBottom = 14f;
            SetBorderWidth(emblem.style, 1.6f);
            SetBorderColor(emblem.style, HistRoseColor);
            emblem.style.borderBottomColor = HistGoldColor;
            SetBorderRadius(emblem.style, 38f);

            var tex = LoadInventoryTabIcon(HistoricalTabIconPrimaryResource, HistoricalTabIconFallbackResource);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 50f;
                img.style.height = 50f;
                img.style.backgroundColor = Color.clear;
                emblem.Add(img);
            }
            box.Add(emblem);

            var title = new Label(HistoricalInventoryLocalization.GetEmptyStateTitle(lang))
            {
                name = "historical_empty_title",
                userData = PreLocalizedText.Marker
            };
            title.style.fontSize = 17f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HistGoldColor;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 6f;
            box.Add(title);

            var body = new Label(HistoricalInventoryLocalization.GetEmptyStateBody(lang))
            {
                name = "historical_empty_body",
                userData = PreLocalizedText.Marker
            };
            body.style.fontSize = 12.5f;
            body.style.color = HistTextBody;
            body.style.whiteSpace = WhiteSpace.Normal;
            body.style.unityTextAlign = TextAnchor.MiddleCenter;
            body.style.maxWidth = 540f;
            body.style.marginBottom = 14f;
            box.Add(body);

            box.Add(BuildHistoricalTelemetryPill(
                "historical_empty_zero_badge",
                HistoricalTabIconPrimaryResource,
                HistoricalInventoryLocalization.GetZeroWeightZeroSpaceBadge(lang),
                HistRoseColor,
                HistRoseSoft,
                fallbackIcon: HistoricalTabIconFallbackResource));

            return box;
        }

        private static VisualElement BuildHistoricalStatRow(string keyText, string valueText, Color valueColor)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("pd-hist-stat-row");

            var keyLbl = new Label(keyText)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            keyLbl.AddToClassList("pd-hist-stat-key");
            row.Add(keyLbl);

            var valLbl = new Label(valueText)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            valLbl.AddToClassList("pd-hist-stat-val");
            valLbl.style.color = valueColor;
            row.Add(valLbl);

            return row;
        }

        private static VisualElement BuildEquipmentStatPill(string label, string valueText, Color borderColor, Color valueColor)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.backgroundColor = HistObsidianPill;
            pill.style.paddingLeft = 8f;
            pill.style.paddingRight = 8f;
            pill.style.paddingTop = 4f;
            pill.style.paddingBottom = 4f;
            pill.style.marginRight = 6f;
            pill.style.marginBottom = 6f;
            SetBorderWidth(pill.style, 1f);
            SetBorderColor(pill.style, new Color(borderColor.r, borderColor.g, borderColor.b, 0.65f));
            SetBorderRadius(pill.style, 5f);

            var kLbl = new Label(label)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            kLbl.style.fontSize = 10.5f;
            kLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            kLbl.style.color = HistTextMuted;
            kLbl.style.marginRight = 5f;
            kLbl.style.whiteSpace = WhiteSpace.NoWrap;
            pill.Add(kLbl);

            var vLbl = new Label(valueText)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            vLbl.style.fontSize = 11.5f;
            vLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            vLbl.style.color = valueColor;
            vLbl.style.whiteSpace = WhiteSpace.NoWrap;
            pill.Add(vLbl);

            return pill;
        }

        private static VisualElement BuildHistoricalHighlightNoteBox(string text, Color leftBorderColor, Color textColor)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.backgroundColor = HistObsidianCard;
            box.style.paddingTop = 7f;
            box.style.paddingBottom = 7f;
            box.style.paddingLeft = 10f;
            box.style.paddingRight = 9f;
            box.style.marginTop = 5f;
            box.style.marginBottom = 4f;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, new Color(leftBorderColor.r, leftBorderColor.g, leftBorderColor.b, 0.34f));
            box.style.borderLeftWidth = 3f;
            box.style.borderLeftColor = leftBorderColor;
            SetBorderRadius(box.style, 6f);

            var lbl = new Label(text)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            lbl.style.fontSize = 11.5f;
            lbl.style.color = textColor;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            box.Add(lbl);
            return box;
        }

        private void EnsureValidSelectedHistoricalItem()
        {
            if (string.IsNullOrEmpty(_selectedHistoricalItemId))
            {
                _selectedHistoricalStackKey = string.Empty;
            }
            else
            {
                if (!string.IsNullOrEmpty(_selectedHistoricalStackKey))
                {
                    for (int i = 0; i < _historicalVisibleStacks.Count; i++)
                    {
                        var st = _historicalVisibleStacks[i];
                        if (st != null && string.Equals(MakeHistoricalStackKey(st), _selectedHistoricalStackKey, StringComparison.OrdinalIgnoreCase))
                            return;
                    }
                }

                for (int i = 0; i < _historicalVisibleStacks.Count; i++)
                {
                    var st = _historicalVisibleStacks[i];
                    if (st != null && string.Equals(st.ItemId, _selectedHistoricalItemId, StringComparison.OrdinalIgnoreCase))
                    {
                        _selectedHistoricalStackKey = MakeHistoricalStackKey(st);
                        return;
                    }
                }
            }

            if (_historicalVisibleStacks.Count > 0 && _historicalVisibleStacks[0] != null)
            {
                _selectedHistoricalItemId = _historicalVisibleStacks[0].ItemId;
                _selectedHistoricalStackKey = MakeHistoricalStackKey(_historicalVisibleStacks[0]);
            }
            else
            {
                _selectedHistoricalItemId = string.Empty;
                _selectedHistoricalStackKey = string.Empty;
            }
        }

        private ItemStack FindSelectedHistoricalStack()
        {
            if (string.IsNullOrEmpty(_selectedHistoricalItemId)) return null;
            if (!string.IsNullOrEmpty(_selectedHistoricalStackKey))
            {
                for (int i = 0; i < _historicalVisibleStacks.Count; i++)
                {
                    var st = _historicalVisibleStacks[i];
                    if (st != null && string.Equals(MakeHistoricalStackKey(st), _selectedHistoricalStackKey, StringComparison.OrdinalIgnoreCase))
                        return st;
                }
            }
            for (int i = 0; i < _historicalVisibleStacks.Count; i++)
            {
                var st = _historicalVisibleStacks[i];
                if (st != null && string.Equals(st.ItemId, _selectedHistoricalItemId, StringComparison.OrdinalIgnoreCase))
                    return st;
            }
            return null;
        }

        private static string MakeHistoricalStackKey(ItemStack stack)
        {
            if (stack == null || string.IsNullOrEmpty(stack.ItemId)) return string.Empty;
            return MakeHistoricalStackKey(stack.ItemId, stack.Quality);
        }

        private static string MakeHistoricalStackKey(string itemId, ItemQuality quality)
        {
            if (string.IsNullOrEmpty(itemId)) return string.Empty;
            return $"{itemId}|{(int)quality}";
        }

        private static bool IsEquippableHistoricalItem(ItemDefinition def)
        {
            return def != null
                && def.Category == ItemCategory.Equipment
                && def.EquipSlot != EquipmentSlot.None
                && def.EquipSlot != EquipmentSlot.Backpack;
        }

        private static bool IsHistoricalItemEquippedOnUnit(CombatUnitState unit, string itemId)
        {
            if (unit == null || string.IsNullOrEmpty(itemId)) return false;
            var slots = EquipmentManager.CharacterArmorAndAccessorySlots;
            for (int i = 0; i < slots.Length; i++)
            {
                string eq = EquipmentManager.GetEquippedItemId(unit, slots[i]);
                if (!string.IsNullOrEmpty(eq) && string.Equals(eq, itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string GetShortUniqueBadge(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN:
                case GameLanguage.FR: return "◆ UNIQUE";
                case GameLanguage.AL: return "◆ UNIKAT";
                case GameLanguage.CH: return "◆ 唯一";
                case GameLanguage.AR: return "◆ فريد";
                case GameLanguage.BR:
                case GameLanguage.PT:
                default:              return "◆ ÚNICO";
            }
        }

        private static string GetShortHistoricalCardTag(ItemDefinition def, HistoricalInventoryCategoryFilter cat, GameLanguage lang)
        {
            switch (cat)
            {
                case HistoricalInventoryCategoryFilter.Crystals:
                    switch (lang)
                    {
                        case GameLanguage.EN: return "CRYSTAL";
                        case GameLanguage.FR: return "CRISTAL";
                        case GameLanguage.AL: return "KRISTALL";
                        case GameLanguage.CH: return "水晶";
                        case GameLanguage.AR: return "بلورة";
                        case GameLanguage.BR:
                        case GameLanguage.PT:
                        default:              return "CRISTAL";
                    }
                case HistoricalInventoryCategoryFilter.Fragments:
                    switch (lang)
                    {
                        case GameLanguage.EN:
                        case GameLanguage.FR: return "FRAGMENT";
                        case GameLanguage.AL: return "FRAGMENT";
                        case GameLanguage.CH: return "碎片";
                        case GameLanguage.AR: return "شظية";
                        case GameLanguage.BR:
                        case GameLanguage.PT:
                        default:              return "FRAGMENTO";
                    }
                case HistoricalInventoryCategoryFilter.Equipment:
                    switch (lang)
                    {
                        case GameLanguage.EN: return "EQUIP.";
                        case GameLanguage.FR: return "ÉQUIP.";
                        case GameLanguage.AL: return "AUSR.";
                        case GameLanguage.CH: return "装备";
                        case GameLanguage.AR: return "عتاد";
                        case GameLanguage.BR:
                        case GameLanguage.PT:
                        default:              return "EQUIP.";
                    }
                case HistoricalInventoryCategoryFilter.KeysAndRelics:
                default:
                    bool isKey = def != null && !string.IsNullOrEmpty(def.Id)
                        && def.Id.StartsWith("key_", StringComparison.OrdinalIgnoreCase);
                    if (isKey)
                    {
                        switch (lang)
                        {
                            case GameLanguage.EN: return "KEY";
                            case GameLanguage.FR: return "CLÉ";
                            case GameLanguage.AL: return "SCHLÜSSEL";
                            case GameLanguage.CH: return "钥匙";
                            case GameLanguage.AR: return "مفتاح";
                            case GameLanguage.BR:
                            case GameLanguage.PT:
                            default:              return "CHAVE";
                        }
                    }
                    switch (lang)
                    {
                        case GameLanguage.EN: return "RELIC";
                        case GameLanguage.FR: return "RELIQUE";
                        case GameLanguage.AL: return "RELIKT";
                        case GameLanguage.CH: return "圣物";
                        case GameLanguage.AR: return "أثر";
                        case GameLanguage.BR:
                        case GameLanguage.PT:
                        default:              return "RELÍQUIA";
                    }
            }
        }

        private static string BuildHistoricalMissionRoleNote(ItemDefinition def, GameLanguage lang)
        {
            if (def == null || string.IsNullOrEmpty(def.Id)) return string.Empty;

            if (def.Id.StartsWith("key_", StringComparison.OrdinalIgnoreCase))
            {
                switch (lang)
                {
                    case GameLanguage.EN: return "Unlocks story gates and sanctuary mechanisms.";
                    case GameLanguage.FR: return "Déverrouille les portails et mécanismes de l'histoire.";
                    case GameLanguage.AL: return "Öffnet Story-Tore und Sanktuariums-Mechanismen.";
                    case GameLanguage.CH: return "用于开启主线大门与圣殿机关。";
                    case GameLanguage.AR: return "يفتح بوابات القصة وآليات الملاذ.";
                    default:              return "Abre portões narrativos e mecanismos de santuários.";
                }
            }

            if (def.Id.StartsWith("frag_0", StringComparison.OrdinalIgnoreCase))
            {
                switch (lang)
                {
                    case GameLanguage.EN: return "Ancient Destiny Sword fragment linked to campaign progression.";
                    case GameLanguage.FR: return "Fragment ancien de l'Épée du Destin lié à la campagne.";
                    case GameLanguage.AL: return "Uraltes Fragment des Schicksalsschwerts für den Kampagnenfortschritt.";
                    case GameLanguage.CH: return "与战役进度绑定的命运之剑远古碎片。";
                    case GameLanguage.AR: return "شظية قديمة لسيف القدر مرتبطة بتقدم الحملة.";
                    default:              return "Fragmento ancestral da Espada do Destino ligado à progressão da campanha.";
                }
            }

            switch (lang)
            {
                case GameLanguage.EN: return "Unique campaign relic permanently bound to your expedition.";
                case GameLanguage.FR: return "Relique unique de campagne liée en permanence à l'expédition.";
                case GameLanguage.AL: return "Einzigartiges Kampagnen-Relikt, dauerhaft an deine Expedition gebunden.";
                case GameLanguage.CH: return "与你的远征永久绑定的唯一战役圣物。";
                case GameLanguage.AR: return "أثر حملة فريد مرتبط بشكل دائم برحلتك الاستكشافية.";
                default:              return "Relíquia única da campanha vinculada permanentemente à expedição.";
            }
        }

        private static string GetWeightRuleLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Backpack Weight";
                case GameLanguage.FR: return "Poids dans le sac";
                case GameLanguage.AL: return "Rucksackgewicht";
                case GameLanguage.CH: return "背包负重";
                case GameLanguage.AR: return "الوزن في الحقيبة";
                default:              return "Peso na Mochila";
            }
        }

        private static string GetSpaceRuleLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Grid Space";
                case GameLanguage.FR: return "Emplacements";
                case GameLanguage.AL: return "Taschenplätze";
                case GameLanguage.CH: return "占用格位";
                case GameLanguage.AR: return "خانات الحقيبة";
                default:              return "Espaços na Grade";
            }
        }

        private static string GetQuantityLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Quantity";
                case GameLanguage.FR: return "Quantité";
                case GameLanguage.AL: return "Menge";
                case GameLanguage.CH: return "数量";
                case GameLanguage.AR: return "الكمية";
                default:              return "Quantidade";
            }
        }

        private static string GetDestinySocketLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Destiny Socket";
                case GameLanguage.FR: return "Châsse du Destin";
                case GameLanguage.AL: return "Schicksals-Sockel";
                case GameLanguage.CH: return "命运镶嵌槽";
                case GameLanguage.AR: return "مقبس القدر";
                default:              return "Encaixe do Destino";
            }
        }

        private static string GetGemSlotsPillLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "GEMS";
                case GameLanguage.FR: return "GEMMES";
                case GameLanguage.AL: return "EDELST.";
                case GameLanguage.CH: return "宝石槽";
                case GameLanguage.AR: return "أحجار";
                default:              return "GEMAS";
            }
        }

        private static string GetMissionRoleRowLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Mission Role";
                case GameLanguage.FR: return "Rôle de Mission";
                case GameLanguage.AL: return "Missionsrolle";
                case GameLanguage.CH: return "任务作用";
                case GameLanguage.AR: return "دور المهمة";
                default:              return "Papel na Missão";
            }
        }

        private static string FormatSignedInt(int value) => value >= 0 ? $"+{value}" : value.ToString();

        private static string FormatSignedPercent(float pct)
        {
            int rounded = Mathf.RoundToInt(pct);
            return rounded >= 0 ? $"+{rounded}%" : $"{rounded}%";
        }

        private static string GetCannotEquipItemFallback(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Could not equip this item.";
                case GameLanguage.FR: return "Impossible d'équiper cet objet.";
                case GameLanguage.AL: return "Dieser Gegenstand konnte nicht ausgerüstet werden.";
                case GameLanguage.CH: return "无法装备此物品。";
                case GameLanguage.AR: return "تعذر تجهيز هذا العنصر.";
                case GameLanguage.BR:
                case GameLanguage.PT:
                default:              return "Não foi possível equipar este item.";
            }
        }

        private static void ResolveHistoricalComparisonColors(
            ItemComparisonType compType,
            out Color accentColor,
            out Color bgColor)
        {
            switch (compType)
            {
                case ItemComparisonType.Better:
                    accentColor = HistCompareBetterColor;
                    bgColor = HistCompareBetterBg;
                    return;
                case ItemComparisonType.Worse:
                    accentColor = HistCompareWorseColor;
                    bgColor = HistCompareWorseBg;
                    return;
                case ItemComparisonType.Equal:
                default:
                    accentColor = HistCompareEqualColor;
                    bgColor = HistCompareEqualBg;
                    return;
            }
        }

        private static VisualElement BuildHistoricalComparisonPill(
            ItemDefinition def,
            CombatUnitState unit,
            GameLanguage lang,
            string elementName,
            EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            if (def == null || unit == null || !IsEquippableHistoricalItem(def))
                return null;

            bool alreadyEquipped = IsHistoricalItemEquippedOnUnit(unit, def.Id);
            if (alreadyEquipped)
            {
                var eqPill = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
                eqPill.style.flexDirection = FlexDirection.Row;
                eqPill.style.alignItems = Align.Center;
                eqPill.style.flexShrink = 0;
                eqPill.style.backgroundColor = HistCompareEquippedBg;
                eqPill.style.paddingLeft = 7f;
                eqPill.style.paddingRight = 7f;
                eqPill.style.paddingTop = 2f;
                eqPill.style.paddingBottom = 2f;
                SetBorderWidth(eqPill.style, 1f);
                SetBorderColor(eqPill.style, new Color(HistEquippedGreen.r, HistEquippedGreen.g, HistEquippedGreen.b, 0.78f));
                SetBorderRadius(eqPill.style, 4f);

                var eqLbl = new Label(HistoricalInventoryLocalization.GetEquipActionLabel(lang, alreadyEquipped: true))
                {
                    pickingMode = PickingMode.Ignore,
                    userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null
                };
                eqLbl.style.fontSize = 10f;
                eqLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                eqLbl.style.color = HistEquippedGreen;
                eqLbl.style.whiteSpace = WhiteSpace.NoWrap;
                eqPill.Add(eqLbl);
                return eqPill;
            }

            var compType = ItemHoverComparisonEngine.ResolveInventoryComparisonType(def, unit, forcedCompareSlot);
            if (compType == ItemComparisonType.None)
                return null;

            string shortLabel = ItemComparisonLocalization.GetComparisonTypeShortLabel(compType, lang);
            if (string.IsNullOrEmpty(shortLabel))
                return null;

            ResolveHistoricalComparisonColors(compType, out Color accentColor, out Color bgColor);

            var pill = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.flexShrink = 0;
            pill.style.backgroundColor = bgColor;
            pill.style.paddingLeft = 7f;
            pill.style.paddingRight = 7f;
            pill.style.paddingTop = 2f;
            pill.style.paddingBottom = 2f;
            SetBorderWidth(pill.style, 1f);
            SetBorderColor(pill.style, new Color(accentColor.r, accentColor.g, accentColor.b, 0.78f));
            SetBorderRadius(pill.style, 4f);

            var iconTex = GetEquipCompareBadgeTexture(compType);
            if (iconTex != null)
            {
                var iconImg = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.style.width = 12f;
                iconImg.style.height = 12f;
                iconImg.style.marginRight = 4f;
                iconImg.style.flexShrink = 0;
                iconImg.style.backgroundColor = Color.clear;
                pill.Add(iconImg);
            }

            var lbl = new Label(shortLabel)
            {
                pickingMode = PickingMode.Ignore,
                userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null
            };
            lbl.style.fontSize = 10f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = accentColor;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            pill.Add(lbl);
            return pill;
        }

        private VisualElement BuildHistoricalEquipmentComparisonBox(
            ItemDefinition selDef,
            CombatUnitState unit,
            GameLanguage lang)
        {
            if (selDef == null || unit == null || !IsEquippableHistoricalItem(selDef))
                return null;

            bool alreadyEquipped = IsHistoricalItemEquippedOnUnit(unit, selDef.Id);
            EquipmentSlot effectiveCompareSlot = EquipmentSlot.None;
            if (EquipmentManager.IsOneHandWeapon(selDef))
                effectiveCompareSlot = EquipmentManager.ResolveQuickEquipTargetSlot(unit, selDef);
            var report = ItemHoverComparisonEngine.BuildComparison(selDef, unit, 1, effectiveCompareSlot);
            var compType = ItemHoverComparisonEngine.ResolveInventoryComparisonType(selDef, unit, effectiveCompareSlot);
            if (!alreadyEquipped && compType == ItemComparisonType.None && report == null)
                return null;

            Color accentColor;
            Color bgColor;
            if (alreadyEquipped)
            {
                accentColor = HistEquippedGreen;
                bgColor = HistCompareEquippedBg;
            }
            else
            {
                ResolveHistoricalComparisonColors(compType, out accentColor, out bgColor);
            }

            var box = new VisualElement { name = "historical_inspector_comparison_box", pickingMode = PickingMode.Ignore };
            box.style.flexDirection = FlexDirection.Column;
            box.style.backgroundColor = bgColor;
            box.style.paddingTop = 7f;
            box.style.paddingBottom = 7f;
            box.style.paddingLeft = 10f;
            box.style.paddingRight = 9f;
            box.style.marginBottom = 8f;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, new Color(accentColor.r, accentColor.g, accentColor.b, 0.42f));
            box.style.borderLeftWidth = 3f;
            box.style.borderLeftColor = accentColor;
            SetBorderRadius(box.style, 6f);

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.flexWrap = Wrap.Wrap;
            topRow.style.alignItems = Align.Center;

            var pill = BuildHistoricalComparisonPill(
                selDef,
                unit,
                lang,
                "historical_inspector_effects_compare_pill",
                effectiveCompareSlot);
            if (pill != null)
            {
                pill.style.marginRight = 7f;
                pill.style.marginBottom = 2f;
                topRow.Add(pill);
            }

            string verdictText = alreadyEquipped
                ? GetHistoricalAlreadyEquippedStatusText(lang)
                : (report != null
                    ? ItemComparisonLocalization.GetVerdictBannerLabel(report, lang)
                    : ItemComparisonLocalization.GetBadgeTooltip(compType, lang));

            if (!string.IsNullOrWhiteSpace(verdictText))
            {
                var verdictLbl = new Label(verdictText)
                {
                    name = "historical_inspector_comparison_verdict",
                    pickingMode = PickingMode.Ignore,
                    userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null
                };
                verdictLbl.style.fontSize = 11f;
                verdictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                verdictLbl.style.color = accentColor;
                verdictLbl.style.whiteSpace = WhiteSpace.Normal;
                verdictLbl.style.flexShrink = 1;
                verdictLbl.style.minWidth = 0;
                topRow.Add(verdictLbl);
            }
            box.Add(topRow);

            if (!alreadyEquipped && report != null)
            {
                ItemDefinition eqDef = report.HasEquippedItem && !string.IsNullOrEmpty(report.EquippedItemId)
                    ? ItemCatalog.Get(report.EquippedItemId)
                    : null;
                string eqDisplayName = null;
                if (report.HasEquippedItem)
                {
                    if (eqDef != null && eqDef.IsHistorical)
                    {
                        eqDisplayName = HistoricalInventoryLocalization.GetItemName(eqDef, lang);
                    }
                    else
                    {
                        string rawEqName = eqDef != null && !string.IsNullOrEmpty(eqDef.Name)
                            ? eqDef.Name
                            : report.EquippedName;
                        if (!string.IsNullOrEmpty(rawEqName))
                        {
                            eqDisplayName = lang == GameLanguage.BR
                                ? rawEqName
                                : MultiLanguageTextCatalog.Translate(rawEqName, lang);
                            if (string.IsNullOrEmpty(eqDisplayName))
                                eqDisplayName = LocalizationCatalog.TranslateText(rawEqName, lang);
                        }
                    }
                    if (string.IsNullOrEmpty(eqDisplayName))
                        eqDisplayName = report.EquippedName;
                    eqDisplayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(
                        eqDisplayName,
                        ResolveSession()?.WeaponEnchants,
                        eqDef);
                }

                string equippedLine = ItemComparisonLocalization.GetCurrentlyEquippedLine(report, eqDisplayName, lang);
                if (!string.IsNullOrWhiteSpace(equippedLine))
                {
                    var eqLineLbl = new Label(equippedLine)
                    {
                        name = "historical_inspector_equipped_compare_line",
                        pickingMode = PickingMode.Ignore,
                        userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null
                    };
                    eqLineLbl.style.fontSize = 10.5f;
                    eqLineLbl.style.color = HistTextBody;
                    eqLineLbl.style.whiteSpace = WhiteSpace.Normal;
                    eqLineLbl.style.marginTop = 4f;
                    box.Add(eqLineLbl);
                }
            }

            return box;
        }

        private static string GetHistoricalAlreadyEquippedStatusText(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Currently equipped on this hero";
                case GameLanguage.FR: return "Actuellement équipé sur ce héros";
                case GameLanguage.AL: return "Derzeit bei diesem Helden ausgerüstet";
                case GameLanguage.CH: return "当前已装备于此英雄";
                case GameLanguage.AR: return "مجهز حاليا على هذا البطل";
                case GameLanguage.BR:
                case GameLanguage.PT:
                default:              return "Equipado atualmente neste herói";
            }
        }
    }
}
