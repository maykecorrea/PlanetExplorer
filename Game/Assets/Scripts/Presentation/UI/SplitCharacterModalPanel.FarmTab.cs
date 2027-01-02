using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Visão exclusiva do Inventário da Fazenda (sementes, colheitas, produtos do celeiro e insumos)
    /// com zero consumo de peso e zero espaços da grade Tetris 10×8 da mochila de exploração.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private FarmInventoryCategoryFilter _activeFarmCategoryFilter = FarmInventoryCategoryFilter.All;
        private string _selectedFarmStackKey = string.Empty;
        private bool _farmDiscardConfirmArmed;
        private string _farmDiscardConfirmMode = string.Empty;

        private VisualElement _farmTabRoot;
        private VisualElement _farmInspectorHost;
        private readonly List<ItemStack> _farmVisibleStacks = new List<ItemStack>();
        private readonly Dictionary<string, VisualElement> _farmCardRefs =
            new Dictionary<string, VisualElement>(StringComparer.OrdinalIgnoreCase);

        public FarmInventoryCategoryFilter ActiveFarmCategoryFilter => _activeFarmCategoryFilter;

        public void SelectFarmCategoryFilter(FarmInventoryCategoryFilter filter)
        {
            _activeFarmCategoryFilter = filter;
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;
            if (IsOpen && _activeTab == CharacterModalTab.Inventory && _activeInventoryCompartment == InventoryCompartment.Farm)
            {
                if (!IsFarmInventoryMenuAvailable())
                    _activeInventoryCompartment = InventoryCompartment.Bag;
                RefreshActiveTabContent();
            }
        }

        internal void BuildFarmInventoryView(VisualElement root)
        {
            if (root == null) return;
            if (!IsFarmInventoryMenuAvailable())
            {
                _activeInventoryCompartment = InventoryCompartment.Bag;
                BuildInventoryView(root);
                return;
            }
            var lang = UiLang;

            EnsureFarmInventoryStylesheet(root);
            _inventory?.MigrateFarmItemsFromBag();
            _inventory?.MigratePetsFromBag();

            _lastRenderedInventoryRef = _inventory;
            _lastRenderedInventoryGridHash = ComputeInventoryGridSignature(_inventory, _session);
            RefreshHeaderResourceIndicators();

            CancelActiveBagDrag();
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            CloseInventoryTypeFilterMenu();

            _farmCardRefs.Clear();
            _farmVisibleStacks.Clear();
            _farmTabRoot = null;
            _farmInspectorHost = null;

            // 1. Faixa unificada de compartimentos (Mochila | Fazenda | Pets) + 5 sub-abas agrícolas
            root.Add(BuildInventoryCompartmentAndFilterRibbon(0f, out _));

            // 2. Painel exclusivo da Fazenda (obsidiana neutra + esmeralda + ouro)
            var farmRoot = new VisualElement { name = "farm_inventory_root" };
            EnsureFarmInventoryStylesheet(farmRoot);
            _farmTabRoot = farmRoot;
            root.Add(farmRoot);

            farmRoot.Add(BuildFarmHeaderBanner(lang));

            var filtered = _inventory != null
                ? _inventory.GetFilteredFarmStacks(_activeFarmCategoryFilter)
                : new List<ItemStack>();
            for (int i = 0; i < filtered.Count; i++)
            {
                if (filtered[i] != null && filtered[i].Quantity > 0)
                    _farmVisibleStacks.Add(filtered[i]);
            }

            if (_farmVisibleStacks.Count == 0)
            {
                _selectedFarmStackKey = string.Empty;
                _farmDiscardConfirmArmed = false;
                _farmDiscardConfirmMode = string.Empty;
                farmRoot.Add(BuildFarmEmptyStateCard(lang));
                return;
            }

            EnsureValidSelectedFarmStack();

            // 3. Corpo dividido: Grade de Cartões (60%) + Inspetor Agronômico & Descarte (40%)
            var split = new VisualElement { name = "farm_inventory_split" };
            farmRoot.Add(split);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "farm_grid_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            split.Add(scroll);

            var grid = new VisualElement { name = "farm_cards_grid" };
            scroll.Add(grid);

            for (int i = 0; i < _farmVisibleStacks.Count; i++)
            {
                var st = _farmVisibleStacks[i];
                var card = BuildFarmItemCard(st, lang);
                if (card != null)
                    grid.Add(card);
            }

            var inspector = new VisualElement { name = "farm_inspector_panel" };
            _farmInspectorHost = inspector;
            split.Add(inspector);

            RebuildFarmInspectorPanel(lang);
        }

        private VisualElement BuildFarmHeaderBanner(GameLanguage lang)
        {
            var banner = new VisualElement { name = "farm_header_banner" };
            banner.style.flexDirection = FlexDirection.Row;
            banner.style.flexWrap = Wrap.Wrap;
            banner.style.alignItems = Align.Center;
            banner.style.justifyContent = Justify.SpaceBetween;
            banner.style.flexShrink = 0;
            banner.style.paddingTop = 8f;
            banner.style.paddingBottom = 8f;
            banner.style.paddingLeft = 12f;
            banner.style.paddingRight = 12f;
            banner.style.backgroundColor = new Color(0.031f, 0.031f, 0.031f, 0.98f);
            SetBorderWidth(banner.style, 1f);
            SetBorderColor(banner.style, new Color(0.204f, 0.827f, 0.600f, 0.36f));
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
            SetBorderWidth(emblemWrap.style, 1.2f);
            SetBorderColor(emblemWrap.style, new Color(0.949f, 0.792f, 0.400f, 0.72f));
            SetBorderRadius(emblemWrap.style, 8f);
            var farmTex = LoadInventoryTabIcon("Textures/UI/Tabs/tab_farm_icon");
            if (farmTex != null)
            {
                var img = new Image { image = farmTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 32f;
                img.style.height = 32f;
                emblemWrap.Add(img);
            }
            left.Add(emblemWrap);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleLbl = new Label(FarmInventoryLocalization.GetHeaderTitle(lang)) { name = "farm_header_title" };
            titleLbl.style.fontSize = 16.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = new Color(0.949f, 0.855f, 0.560f, 1f);
            titleLbl.style.letterSpacing = 1f;
            titleLbl.style.marginBottom = 2f;
            titleCol.Add(titleLbl);

            var subLbl = new Label(FarmInventoryLocalization.GetHeaderSubtitle(lang)) { name = "farm_header_subtitle" };
            subLbl.style.fontSize = 11f;
            subLbl.style.color = new Color(0.75f, 0.82f, 0.80f, 0.94f);
            subLbl.style.whiteSpace = WhiteSpace.Normal;
            titleCol.Add(subLbl);

            left.Add(titleCol);
            banner.Add(left);

            // Telemetria das estruturas da Base + resumo de estoque e peso zero
            var pillsRow = new VisualElement { name = "farm_telemetry_pills" };
            pillsRow.style.flexDirection = FlexDirection.Row;
            pillsRow.style.flexWrap = Wrap.Wrap;
            pillsRow.style.alignItems = Align.Center;
            pillsRow.style.justifyContent = Justify.FlexEnd;
            pillsRow.style.flexShrink = 0;

            var session = ResolveSession();
            var upgrades = session?.Upgrades;
            int greenhouseLv = upgrades != null ? upgrades.GreenhouseLevel : 0;
            int barnLv = upgrades != null ? upgrades.BarnLevel : 1;
            int siloLv = upgrades != null ? upgrades.SiloLevel : 1;
            int distinctVarieties = _inventory != null ? _inventory.DistinctFarmVarietyCount : 0;
            int totalUnits = _inventory != null ? _inventory.TotalFarmItemQuantity : 0;

            pillsRow.Add(BuildFarmTelemetryPill(
                "farm_pill_greenhouse",
                "Textures/UI/Items/crop_crystalberry",
                FarmInventoryLocalization.GetGreenhouseLevelPill(lang, greenhouseLv),
                new Color(0.204f, 0.827f, 0.600f, 0.62f),
                new Color(0.847f, 1.000f, 0.941f, 1f)));

            pillsRow.Add(BuildFarmTelemetryPill(
                "farm_pill_barn",
                "Textures/UI/BaseBuild/thumb_barn_building",
                FarmInventoryLocalization.GetBarnLevelPill(lang, barnLv),
                new Color(0.949f, 0.792f, 0.400f, 0.56f),
                new Color(0.976f, 0.914f, 0.690f, 1f),
                fallbackIcon: "Textures/UI/Items/prod_milk"));

            pillsRow.Add(BuildFarmTelemetryPill(
                "farm_pill_silo",
                "Textures/UI/Items/crop_moonwheat",
                FarmInventoryLocalization.GetSiloLevelPill(lang, siloLv),
                new Color(0.176f, 0.831f, 0.749f, 0.56f),
                new Color(0.680f, 0.960f, 0.920f, 1f),
                fallbackIcon: "Textures/UI/Items/crop_turnip"));

            pillsRow.Add(BuildFarmTelemetryPill(
                "farm_pill_stock",
                "Textures/UI/Missions/Icons/icon_daily_harvest",
                FarmInventoryLocalization.GetStockSummaryBadge(lang, distinctVarieties, totalUnits),
                new Color(0.949f, 0.792f, 0.400f, 0.62f),
                new Color(0.969f, 0.875f, 0.580f, 1f),
                fallbackIcon: "Textures/UI/Tabs/tab_farm_icon"));

            pillsRow.Add(BuildFarmTelemetryPill(
                "farm_pill_zero_weight",
                "Textures/UI/Tabs/tab_farm_icon",
                FarmInventoryLocalization.GetExclusiveStorageBadge(lang),
                new Color(0.204f, 0.827f, 0.600f, 0.78f),
                new Color(0.482f, 0.957f, 0.769f, 1f)));

            banner.Add(pillsRow);
            return banner;
        }

        private static VisualElement BuildFarmTelemetryPill(
            string name,
            string iconPath,
            string text,
            Color borderColor,
            Color textColor,
            string fallbackIcon = null)
        {
            var pill = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            pill.AddToClassList("pd-farm-struct-pill");
            SetBorderColor(pill.style, borderColor);

            var icon = CreateRibbonIcon(iconPath, 15f, name + "_icon", fallbackIcon);
            if (icon != null)
            {
                icon.style.marginRight = 5f;
                pill.Add(icon);
            }

            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.color = textColor;
            pill.Add(lbl);
            return pill;
        }

        private VisualElement BuildFarmItemCard(ItemStack stack, GameLanguage lang)
        {
            if (stack == null || string.IsNullOrEmpty(stack.ItemId)) return null;
            var def = ItemCatalog.Get(stack.ItemId) ?? ItemCatalog.Get(stack.ItemId.ToLowerInvariant());
            if (def == null) return null;

            string stackKey = MakeFarmStackKey(stack);
            bool selected = string.Equals(stackKey, _selectedFarmStackKey, StringComparison.OrdinalIgnoreCase);
            var farmCat = InventorySystem.ClassifyFarmCategory(def);
            Color qualityAccent = ResolveFarmQualityAccent(stack.Quality, farmCat);

            var card = new Button(() => SelectFarmCardWithoutScrollReset(stackKey))
            {
                name = $"farm_card_{def.Id}_{stack.Quality}",
                text = string.Empty
            };
            card.AddToClassList("pd-farm-card");
            if (selected)
                card.AddToClassList("pd-farm-card--selected");
            card.userData = stack;
            _farmCardRefs[stackKey] = card;

            // Linha superior: etiqueta de categoria + badge de qualidade + quantidade
            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.alignItems = Align.Center;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.marginBottom = 6f;

            var tagLbl = new Label(FarmInventoryLocalization.GetFarmCategoryShortTag(farmCat, lang))
            {
                pickingMode = PickingMode.Ignore
            };
            tagLbl.AddToClassList("pd-farm-card-tag");
            topRow.Add(tagLbl);

            var qtyLbl = new Label($"x{stack.Quantity}") { pickingMode = PickingMode.Ignore };
            qtyLbl.AddToClassList("pd-farm-card-qty");
            topRow.Add(qtyLbl);
            card.Add(topRow);

            // Vitrine central 2D em obsidiana pura #000000
            var artSocket = new VisualElement { pickingMode = PickingMode.Ignore };
            artSocket.style.height = 84f;
            artSocket.style.justifyContent = Justify.Center;
            artSocket.style.alignItems = Align.Center;
            artSocket.style.backgroundColor = Color.black;
            artSocket.style.marginBottom = 6f;
            SetBorderWidth(artSocket.style, 1.2f);
            SetBorderColor(artSocket.style, new Color(qualityAccent.r, qualityAccent.g, qualityAccent.b, 0.56f));
            SetBorderRadius(artSocket.style, 7f);

            var tex = ResolveItemIconTexture(def.Id);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 74f;
                img.style.height = 74f;
                img.style.backgroundColor = Color.clear;
                artSocket.Add(img);
            }

            if (stack.Quality != ItemQuality.Normal)
            {
                var qBadge = new Label(FarmInventoryLocalization.GetQualityLabel(stack.Quality, lang))
                {
                    pickingMode = PickingMode.Ignore
                };
                qBadge.style.position = Position.Absolute;
                qBadge.style.left = 4f;
                qBadge.style.bottom = 4f;
                qBadge.style.fontSize = 9f;
                qBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                qBadge.style.color = qualityAccent;
                qBadge.style.backgroundColor = new Color(0f, 0f, 0f, 0.90f);
                qBadge.style.paddingLeft = 5f;
                qBadge.style.paddingRight = 5f;
                qBadge.style.paddingTop = 1f;
                qBadge.style.paddingBottom = 1f;
                SetBorderWidth(qBadge.style, 1f);
                SetBorderColor(qBadge.style, qualityAccent);
                SetBorderRadius(qBadge.style, 4f);
                artSocket.Add(qBadge);
            }
            card.Add(artSocket);

            // Nome localizado + selo 0 kg
            var nameLbl = new Label(GetLocalizedFarmText(def.Name, lang))
            {
                name = $"farm_card_title_{def.Id}",
                pickingMode = PickingMode.Ignore
            };
            nameLbl.style.fontSize = 12f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = stack.Quality != ItemQuality.Normal ? qualityAccent : new Color(0.95f, 0.96f, 0.96f, 1f);
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.unityTextAlign = TextAnchor.MiddleLeft;
            nameLbl.style.marginBottom = 3f;
            card.Add(nameLbl);

            var footLbl = new Label(FarmInventoryLocalization.GetZeroBagWeightLabel(lang)) { pickingMode = PickingMode.Ignore };
            footLbl.style.fontSize = 10f;
            footLbl.style.color = new Color(0.45f, 0.88f, 0.72f, 0.92f);
            card.Add(footLbl);

            ApplyFarmCardSelectionStyle(card, selected);
            return card;
        }

        private void SelectFarmCardWithoutScrollReset(string stackKey)
        {
            if (string.IsNullOrEmpty(stackKey)) return;
            string prevKey = _selectedFarmStackKey;
            _selectedFarmStackKey = stackKey;
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;

            if (!string.IsNullOrEmpty(prevKey) && _farmCardRefs.TryGetValue(prevKey, out var prevCard))
                ApplyFarmCardSelectionStyle(prevCard, selected: false);

            if (_farmCardRefs.TryGetValue(stackKey, out var curCard))
                ApplyFarmCardSelectionStyle(curCard, selected: true);

            RebuildFarmInspectorPanel(UiLang);
        }

        private static void ApplyFarmCardSelectionStyle(VisualElement card, bool selected)
        {
            if (card == null) return;
            if (selected)
                card.AddToClassList("pd-farm-card--selected");
            else
                card.RemoveFromClassList("pd-farm-card--selected");
        }

        private void RebuildFarmInspectorPanel(GameLanguage lang)
        {
            if (_farmInspectorHost == null) return;
            _farmInspectorHost.Clear();

            var selectedStack = FindSelectedFarmStack();
            if (selectedStack == null)
            {
                var emptyBox = new VisualElement();
                emptyBox.AddToClassList("pd-farm-empty-box");
                var t = new Label(FarmInventoryLocalization.GetNoSelectionTitle(lang));
                t.style.fontSize = 15f;
                t.style.unityFontStyleAndWeight = FontStyle.Bold;
                t.style.color = new Color(0.95f, 0.85f, 0.56f, 1f);
                t.style.marginBottom = 6f;
                emptyBox.Add(t);

                var h = new Label(FarmInventoryLocalization.GetNoSelectionHint(lang));
                h.style.fontSize = 12f;
                h.style.color = new Color(0.76f, 0.82f, 0.80f, 0.94f);
                h.style.whiteSpace = WhiteSpace.Normal;
                h.style.unityTextAlign = TextAnchor.MiddleCenter;
                emptyBox.Add(h);

                _farmInspectorHost.Add(emptyBox);
                return;
            }

            var def = ItemCatalog.Get(selectedStack.ItemId) ?? ItemCatalog.Get(selectedStack.ItemId.ToLowerInvariant());
            if (def == null) return;

            var farmCat = InventorySystem.ClassifyFarmCategory(def);
            Color accent = ResolveFarmQualityAccent(selectedStack.Quality, farmCat);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "farm_inspector_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minWidth = 0;
            scroll.style.minHeight = 0;
            scroll.style.paddingRight = 4f;
            _farmInspectorHost.Add(scroll);

            // 1. Cabeçalho com arte de alta resolução + título + pílulas
            var heroCard = new VisualElement { name = "farm_inspector_hero_card" };
            heroCard.AddToClassList("pd-farm-inspector-card");

            var hdrRow = new VisualElement();
            hdrRow.style.flexDirection = FlexDirection.Row;
            hdrRow.style.alignItems = Align.Center;

            var showcase = new VisualElement { name = "farm_inspector_art_socket" };
            showcase.style.width = 104f;
            showcase.style.height = 104f;
            showcase.style.flexShrink = 0;
            showcase.style.marginRight = 12f;
            showcase.style.justifyContent = Justify.Center;
            showcase.style.alignItems = Align.Center;
            showcase.style.backgroundColor = Color.black;
            SetBorderWidth(showcase.style, 1.5f);
            SetBorderColor(showcase.style, accent);
            SetBorderRadius(showcase.style, 8f);

            var tex = ResolveItemIconTexture(def.Id);
            if (tex != null)
            {
                var img = new Image { name = "farm_inspector_icon", image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 94f;
                img.style.height = 94f;
                img.style.backgroundColor = Color.clear;
                showcase.Add(img);
            }
            hdrRow.Add(showcase);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleLbl = new Label(GetLocalizedFarmText(def.Name, lang)) { name = "farm_inspector_title" };
            titleLbl.style.fontSize = 18f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = accent;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.marginBottom = 5f;
            titleCol.Add(titleLbl);

            var badgesRow = new VisualElement();
            badgesRow.style.flexDirection = FlexDirection.Row;
            badgesRow.style.flexWrap = Wrap.Wrap;
            badgesRow.style.alignItems = Align.Center;

            var catTag = new Label(FarmInventoryLocalization.GetItemCategoryLabel(def, lang))
            {
                name = "farm_inspector_category"
            };
            catTag.AddToClassList("pd-farm-card-tag");
            catTag.style.marginRight = 6f;
            catTag.style.marginBottom = 4f;
            badgesRow.Add(catTag);

            var qualBadge = new Label($"{FarmInventoryLocalization.GetQualitySectionLabel(lang)}: {FarmInventoryLocalization.GetQualityLabel(selectedStack.Quality, lang)}")
            {
                name = "farm_inspector_quality"
            };
            qualBadge.style.fontSize = 10f;
            qualBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            qualBadge.style.color = accent;
            qualBadge.style.backgroundColor = new Color(0.04f, 0.04f, 0.04f, 0.96f);
            qualBadge.style.paddingLeft = 7f;
            qualBadge.style.paddingRight = 7f;
            qualBadge.style.paddingTop = 2f;
            qualBadge.style.paddingBottom = 2f;
            qualBadge.style.marginBottom = 4f;
            SetBorderWidth(qualBadge.style, 1f);
            SetBorderColor(qualBadge.style, new Color(accent.r, accent.g, accent.b, 0.65f));
            SetBorderRadius(qualBadge.style, 5f);
            badgesRow.Add(qualBadge);

            titleCol.Add(badgesRow);
            hdrRow.Add(titleCol);
            heroCard.Add(hdrRow);
            scroll.Add(heroCard);

            // 2. Cartão de Estoque, Peso Zero & Economia em SOB
            var econCard = new VisualElement { name = "farm_inspector_economy_card" };
            econCard.AddToClassList("pd-farm-inspector-card");

            econCard.Add(BuildFarmStatRow(
                FarmInventoryLocalization.GetCurrentStockLabel(lang),
                $"x{selectedStack.Quantity}",
                new Color(0.969f, 0.875f, 0.580f, 1f)));

            econCard.Add(BuildFarmStatRow(
                FarmInventoryLocalization.GetBackpackWeightLabel(lang),
                FarmInventoryLocalization.GetZeroBagWeightLabel(lang),
                new Color(0.302f, 0.957f, 0.678f, 1f)));

            econCard.Add(BuildFarmStatRow(
                FarmInventoryLocalization.GetUnitRefWeightLabel(lang),
                $"{def.Weight:0.##} kg",
                new Color(0.76f, 0.84f, 0.86f, 1f)));

            int unitSell = ComputeFarmUnitSellPrice(def, selectedStack.Quality);
            if (def.CanSell && unitSell > 0)
            {
                long stackSell = (long)unitSell * selectedStack.Quantity;
                string sellStr = selectedStack.Quantity > 1
                    ? $"{unitSell:N0} SOB ({stackSell:N0} SOB)"
                    : $"{unitSell:N0} SOB";
                econCard.Add(BuildFarmStatRow(
                    FarmInventoryLocalization.GetSellValueLabel(lang),
                    sellStr,
                    new Color(0.949f, 0.792f, 0.400f, 1f)));
            }
            scroll.Add(econCard);

            // 3. Cartão Agronômico & Usos (Estação, Bioma, Dias, Rebrota, Receitas & Descrição)
            var astroCard = new VisualElement { name = "farm_inspector_agronomy_card" };
            astroCard.AddToClassList("pd-farm-inspector-card");

            var useRow = new VisualElement();
            useRow.style.flexDirection = FlexDirection.Column;
            useRow.style.marginBottom = 6f;
            var useTitle = new Label(FarmInventoryLocalization.GetPrimaryUseLabel(lang));
            useTitle.style.fontSize = 10.5f;
            useTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            useTitle.style.color = new Color(0.949f, 0.792f, 0.400f, 1f);
            useTitle.style.marginBottom = 2f;
            useRow.Add(useTitle);

            var useBody = new Label(FarmInventoryLocalization.GetPrimaryUseSummary(def, lang));
            useBody.style.fontSize = 11.5f;
            useBody.style.color = new Color(0.847f, 0.945f, 0.910f, 1f);
            useBody.style.whiteSpace = WhiteSpace.Normal;
            useRow.Add(useBody);
            astroCard.Add(useRow);

            var cropDef = ResolveCropDefinitionForFarmItem(def);
            if (cropDef != null)
            {
                astroCard.Add(BuildFarmStatRow(
                    FarmInventoryLocalization.GetIdealSeasonLabel(lang),
                    FarmInventoryLocalization.GetSeasonLabel(cropDef.PreferredSeason, lang),
                    new Color(0.482f, 0.957f, 0.769f, 1f)));

                astroCard.Add(BuildFarmStatRow(
                    FarmInventoryLocalization.GetPreferredBiomeLabel(lang),
                    FarmInventoryLocalization.GetBiomeLabel(cropDef.PreferredBiome, lang),
                    new Color(0.560f, 0.900f, 0.980f, 1f)));

                astroCard.Add(BuildFarmStatRow(
                    FarmInventoryLocalization.GetGrowthDurationLabel(lang),
                    FarmInventoryLocalization.FormatDaysCount(lang, cropDef.DaysToMature),
                    new Color(0.969f, 0.875f, 0.580f, 1f)));

                string yieldVal = cropDef.MinYield == cropDef.MaxYield
                    ? $"{cropDef.MinYield}x"
                    : $"{cropDef.MinYield}-{cropDef.MaxYield}x";
                astroCard.Add(BuildFarmStatRow(
                    FarmInventoryLocalization.GetYieldLabel(lang),
                    $"{yieldVal} · {(cropDef.Regrows ? FarmInventoryLocalization.GetContinuousRegrowthLabel(lang) : FarmInventoryLocalization.GetSingleHarvestLabel(lang))}",
                    new Color(0.847f, 1.000f, 0.941f, 1f)));
            }
            else if (def.Category == ItemCategory.AnimalProduct)
            {
                string animalOrigin = ResolveLivestockOriginLine(def.Id, ResolveSession(), lang);
                if (!string.IsNullOrEmpty(animalOrigin))
                {
                    astroCard.Add(BuildFarmStatRow(
                        GetLivestockOriginLabel(lang),
                        animalOrigin,
                        new Color(0.969f, 0.875f, 0.580f, 1f)));
                }
            }

            string recipeHint = BuildRelatedRecipesLine(def.Id, lang);
            if (!string.IsNullOrEmpty(recipeHint))
            {
                var recLbl = new Label(recipeHint) { name = "farm_inspector_recipes" };
                recLbl.style.fontSize = 11f;
                recLbl.style.color = new Color(0.960f, 0.850f, 0.540f, 0.96f);
                recLbl.style.whiteSpace = WhiteSpace.Normal;
                recLbl.style.marginTop = 4f;
                astroCard.Add(recLbl);
            }

            if (!string.IsNullOrWhiteSpace(def.Description))
            {
                var descLbl = new Label(GetLocalizedFarmText(def.Description, lang)) { name = "farm_inspector_description" };
                descLbl.style.fontSize = 11.5f;
                descLbl.style.color = new Color(0.76f, 0.84f, 0.82f, 0.95f);
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.marginTop = 6f;
                astroCard.Add(descLbl);
            }

            scroll.Add(astroCard);

            // 4. Rodapé de Descarte Seguro com confirmação em 2 etapas
            _farmInspectorHost.Add(BuildFarmDiscardFooter(selectedStack, def, lang));
        }

        private VisualElement BuildFarmDiscardFooter(ItemStack selectedStack, ItemDefinition def, GameLanguage lang)
        {
            var footer = new VisualElement { name = "farm_inspector_discard_footer" };
            footer.style.flexDirection = FlexDirection.Column;
            footer.style.flexShrink = 0;
            footer.style.marginTop = 8f;
            footer.style.paddingTop = 8f;
            footer.style.borderTopWidth = 1f;
            footer.style.borderTopColor = new Color(0.24f, 0.24f, 0.24f, 0.82f);

            if (!def.CanDiscard)
            {
                footer.Add(BuildHistoricalSeal(def));
                return footer;
            }

            if (!_farmDiscardConfirmArmed)
            {
                var btnRow = new VisualElement();
                btnRow.style.flexDirection = FlexDirection.Row;
                btnRow.style.flexWrap = Wrap.Wrap;
                btnRow.style.alignItems = Align.Center;

                var discardOneBtn = new Button(() =>
                {
                    _farmDiscardConfirmArmed = true;
                    _farmDiscardConfirmMode = "one";
                    RebuildFarmInspectorPanel(UiLang);
                })
                {
                    name = "btn_farm_discard_one",
                    text = FarmInventoryLocalization.GetDiscardOneLabel(lang)
                };
                discardOneBtn.AddToClassList("pd-farm-danger-btn");
                discardOneBtn.style.flexGrow = 1;
                btnRow.Add(discardOneBtn);

                if (selectedStack.Quantity > 1)
                {
                    var discardStackBtn = new Button(() =>
                    {
                        _farmDiscardConfirmArmed = true;
                        _farmDiscardConfirmMode = "stack";
                        RebuildFarmInspectorPanel(UiLang);
                    })
                    {
                        name = "btn_farm_discard_stack",
                        text = $"{FarmInventoryLocalization.GetDiscardStackLabel(lang)} (x{selectedStack.Quantity})"
                    };
                    discardStackBtn.AddToClassList("pd-farm-danger-btn");
                    discardStackBtn.style.flexGrow = 1;
                    discardStackBtn.style.marginRight = 0f;
                    btnRow.Add(discardStackBtn);
                }

                footer.Add(btnRow);
                return footer;
            }

            int removeQty = string.Equals(_farmDiscardConfirmMode, "stack", StringComparison.Ordinal)
                ? selectedStack.Quantity
                : 1;

            var confirmBox = new VisualElement { name = "farm_discard_confirm_box" };
            confirmBox.style.flexDirection = FlexDirection.Column;
            confirmBox.style.paddingTop = 8f;
            confirmBox.style.paddingBottom = 8f;
            confirmBox.style.paddingLeft = 10f;
            confirmBox.style.paddingRight = 10f;
            confirmBox.style.backgroundColor = new Color(0.14f, 0.04f, 0.04f, 0.96f);
            SetBorderWidth(confirmBox.style, 1f);
            SetBorderColor(confirmBox.style, new Color(0.95f, 0.42f, 0.42f, 0.72f));
            SetBorderRadius(confirmBox.style, 7f);

            var promptLbl = new Label($"{FarmInventoryLocalization.GetConfirmDiscardPrompt(lang)} ({removeQty}x {GetLocalizedFarmText(def.Name, lang)})");
            promptLbl.style.fontSize = 11.5f;
            promptLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            promptLbl.style.color = new Color(1.00f, 0.85f, 0.86f, 1f);
            promptLbl.style.whiteSpace = WhiteSpace.Normal;
            promptLbl.style.marginBottom = 6f;
            confirmBox.Add(promptLbl);

            var actionRow = new VisualElement();
            actionRow.style.flexDirection = FlexDirection.Row;
            actionRow.style.alignItems = Align.Center;

            string itemId = selectedStack.ItemId;
            ItemQuality quality = selectedStack.Quality;
            string localizedName = GetLocalizedFarmText(def.Name, lang);

            var confirmBtn = new Button(() =>
            {
                _farmDiscardConfirmArmed = false;
                _farmDiscardConfirmMode = string.Empty;
                if (_inventory != null && _inventory.RemoveFarmItem(itemId, removeQty, quality))
                {
                    ResolveSession()?.NotifyStateChanged();
                    RefreshHeaderResourceIndicators();
                    _feedback?.ShowToast(
                        FarmInventoryLocalization.GetDiscardSuccessToast(lang, localizedName, removeQty),
                        CombatFeedbackStyle.AchievementToast,
                        2.2f,
                        ResolveItemIconTexture(itemId));
                    RefreshActiveTabContent();
                }
            })
            {
                name = "btn_farm_discard_confirm",
                text = FarmInventoryLocalization.GetConfirmButtonLabel(lang)
            };
            confirmBtn.AddToClassList("pd-farm-danger-btn");
            confirmBtn.style.flexGrow = 1;
            actionRow.Add(confirmBtn);

            var cancelBtn = new Button(() =>
            {
                _farmDiscardConfirmArmed = false;
                _farmDiscardConfirmMode = string.Empty;
                RebuildFarmInspectorPanel(UiLang);
            })
            {
                name = "btn_farm_discard_cancel",
                text = FarmInventoryLocalization.GetCancelButtonLabel(lang)
            };
            cancelBtn.AddToClassList("pd-inv-comp-btn");
            cancelBtn.style.flexGrow = 1;
            cancelBtn.style.marginRight = 0f;
            actionRow.Add(cancelBtn);

            confirmBox.Add(actionRow);
            footer.Add(confirmBox);
            return footer;
        }

        private VisualElement BuildFarmEmptyStateCard(GameLanguage lang)
        {
            var box = new VisualElement { name = "farm_empty_state_box" };
            box.AddToClassList("pd-farm-empty-box");

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.style.width = 76f;
            emblem.style.height = 76f;
            emblem.style.backgroundColor = Color.black;
            emblem.style.justifyContent = Justify.Center;
            emblem.style.alignItems = Align.Center;
            emblem.style.marginBottom = 14f;
            SetBorderWidth(emblem.style, 1.5f);
            SetBorderColor(emblem.style, new Color(0.204f, 0.827f, 0.600f, 0.72f));
            SetBorderRadius(emblem.style, 38f);

            var tex = LoadInventoryTabIcon("Textures/UI/Tabs/tab_farm_icon");
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 50f;
                img.style.height = 50f;
                emblem.Add(img);
            }
            box.Add(emblem);

            var title = new Label(FarmInventoryLocalization.GetEmptyStateTitle(lang)) { name = "farm_empty_title" };
            title.style.fontSize = 17f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.949f, 0.855f, 0.560f, 1f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 6f;
            box.Add(title);

            var hint = new Label(FarmInventoryLocalization.GetEmptyStateHint(lang)) { name = "farm_empty_hint" };
            hint.style.fontSize = 12.5f;
            hint.style.color = new Color(0.76f, 0.84f, 0.82f, 0.94f);
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.maxWidth = 520f;
            hint.style.marginBottom = 14f;
            box.Add(hint);

            box.Add(BuildFarmTelemetryPill(
                "farm_empty_zero_pill",
                "Textures/UI/Tabs/tab_farm_icon",
                FarmInventoryLocalization.GetExclusiveStorageBadge(lang),
                new Color(0.204f, 0.827f, 0.600f, 0.78f),
                new Color(0.482f, 0.957f, 0.769f, 1f)));

            return box;
        }

        private static VisualElement BuildFarmStatRow(string labelText, string valueText, Color valueColor)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("pd-farm-stat-row");

            var lbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
            lbl.style.color = new Color(0.72f, 0.78f, 0.76f, 0.95f);
            lbl.style.marginRight = 8f;
            row.Add(lbl);

            var val = new Label(valueText) { pickingMode = PickingMode.Ignore };
            val.style.unityFontStyleAndWeight = FontStyle.Bold;
            val.style.color = valueColor;
            val.style.unityTextAlign = TextAnchor.MiddleRight;
            val.style.whiteSpace = WhiteSpace.Normal;
            val.style.flexShrink = 1;
            row.Add(val);

            return row;
        }

        private void EnsureValidSelectedFarmStack()
        {
            if (!string.IsNullOrEmpty(_selectedFarmStackKey))
            {
                for (int i = 0; i < _farmVisibleStacks.Count; i++)
                {
                    if (string.Equals(MakeFarmStackKey(_farmVisibleStacks[i]), _selectedFarmStackKey, StringComparison.OrdinalIgnoreCase))
                        return;
                }
            }
            _selectedFarmStackKey = _farmVisibleStacks.Count > 0 ? MakeFarmStackKey(_farmVisibleStacks[0]) : string.Empty;
        }

        private ItemStack FindSelectedFarmStack()
        {
            if (string.IsNullOrEmpty(_selectedFarmStackKey)) return null;
            for (int i = 0; i < _farmVisibleStacks.Count; i++)
            {
                var st = _farmVisibleStacks[i];
                if (st != null && string.Equals(MakeFarmStackKey(st), _selectedFarmStackKey, StringComparison.OrdinalIgnoreCase))
                    return st;
            }
            return null;
        }

        private static string MakeFarmStackKey(ItemStack st)
        {
            if (st == null || string.IsNullOrEmpty(st.ItemId)) return string.Empty;
            return $"{st.ItemId}|{(int)st.Quality}";
        }

        private int ComputeFarmUnitSellPrice(ItemDefinition def, ItemQuality quality)
        {
            if (def == null || !def.CanSell) return 0;
            var session = ResolveSession();
            if (session?.Trade != null && session.ActivePlanet != null)
                return session.Trade.GetSellPrice(def.Id, quality, session.ActivePlanet);

            int baseSell = NpcMerchantShop.ComputeSellValue(def.BasePrice);
            return Mathf.Max(1, Mathf.RoundToInt(baseSell * ItemCatalog.QualityPriceMultiplier(quality)));
        }

        private static CropDefinition ResolveCropDefinitionForFarmItem(ItemDefinition def)
        {
            if (def == null) return null;
            if (!string.IsNullOrEmpty(def.PlantsCropId))
                return CropCatalog.Get(def.PlantsCropId);
            if (def.Category == ItemCategory.Crop && !string.IsNullOrEmpty(def.Id) &&
                def.Id.StartsWith("crop_", StringComparison.OrdinalIgnoreCase))
            {
                return CropCatalog.Get(def.Id.Substring(5));
            }
            return null;
        }

        private static string GetLivestockOriginLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Barn Source";
                case GameLanguage.FR: return "Origine Étable";
                case GameLanguage.AL: return "Stallquelle";
                case GameLanguage.CH: return "畜棚来源";
                case GameLanguage.AR: return "مصدر الحظيرة";
                case GameLanguage.BR:
                case GameLanguage.PT:
                default:              return "Origem (Celeiro)";
            }
        }

        private static string ResolveLivestockOriginLine(string itemId, GameSession session, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(itemId)) return string.Empty;

            AnimalSpecies? matched = null;
            if (string.Equals(itemId, LivestockSystem.ProductIdFor(AnimalSpecies.Moowarp), StringComparison.OrdinalIgnoreCase))
                matched = AnimalSpecies.Moowarp;
            else if (string.Equals(itemId, LivestockSystem.ProductIdFor(AnimalSpecies.CrystalHen), StringComparison.OrdinalIgnoreCase))
                matched = AnimalSpecies.CrystalHen;
            else if (string.Equals(itemId, LivestockSystem.ProductIdFor(AnimalSpecies.NebulaSheep), StringComparison.OrdinalIgnoreCase))
                matched = AnimalSpecies.NebulaSheep;

            if (!matched.HasValue) return string.Empty;

            string speciesName;
            switch (matched.Value)
            {
                case AnimalSpecies.Moowarp:
                    speciesName = "Moowarp";
                    break;
                case AnimalSpecies.CrystalHen:
                    speciesName = lang == GameLanguage.BR || lang == GameLanguage.PT ? "Galinha-Cristal" : GetLocalizedFarmText("Galinha-Cristal", lang);
                    break;
                default:
                    speciesName = lang == GameLanguage.BR || lang == GameLanguage.PT ? "Ovelha Nebulosa" : GetLocalizedFarmText("Ovelha Nebulosa", lang);
                    break;
            }

            int ownedOfSpecies = 0;
            if (session?.Livestock?.Animals != null)
            {
                for (int i = 0; i < session.Livestock.Animals.Count; i++)
                {
                    var a = session.Livestock.Animals[i];
                    if (a != null && a.Species == matched.Value)
                        ownedOfSpecies++;
                }
            }

            return ownedOfSpecies > 0 ? $"{speciesName} ({ownedOfSpecies}x)" : speciesName;
        }

        private static string BuildRelatedRecipesLine(string itemId, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(itemId)) return string.Empty;
            var names = new List<string>(5);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var kitchenRecipes = KitchenCookingSystem.GetAllRecipes();
            if (kitchenRecipes != null)
            {
                for (int i = 0; i < kitchenRecipes.Count && names.Count < 5; i++)
                {
                    var info = kitchenRecipes[i];
                    var recipe = info?.Recipe;
                    if (recipe == null || recipe.Ingredients == null) continue;
                    bool uses = false;
                    for (int j = 0; j < recipe.Ingredients.Count; j++)
                    {
                        if (recipe.Ingredients[j] != null &&
                            string.Equals(recipe.Ingredients[j].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        {
                            uses = true;
                            break;
                        }
                    }
                    if (!uses || info.ResultDef == null || string.IsNullOrEmpty(info.ResultDef.Name)) continue;
                    if (seen.Add(info.ResultDef.Id))
                        names.Add(GetLocalizedFarmText(info.ResultDef.Name, lang));
                }
            }

            if (CraftingEngine.Recipes != null)
            {
                for (int i = 0; i < CraftingEngine.Recipes.Count && names.Count < 5; i++)
                {
                    var recipe = CraftingEngine.Recipes[i];
                    if (recipe == null || recipe.Ingredients == null) continue;
                    bool uses = false;
                    for (int j = 0; j < recipe.Ingredients.Count; j++)
                    {
                        if (recipe.Ingredients[j] != null &&
                            string.Equals(recipe.Ingredients[j].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        {
                            uses = true;
                            break;
                        }
                    }
                    if (!uses) continue;
                    var resultDef = ItemCatalog.Get(recipe.ResultItemId);
                    if (resultDef != null && !string.IsNullOrEmpty(resultDef.Name) && seen.Add(resultDef.Id))
                        names.Add(GetLocalizedFarmText(resultDef.Name, lang));
                }
            }

            if (names.Count == 0) return string.Empty;
            string prefix = LocalizationCatalog.IsPortuguese(lang)
                ? "Receitas: "
                : (lang == GameLanguage.EN ? "Recipes: "
                    : (lang == GameLanguage.FR ? "Recettes : "
                    : (lang == GameLanguage.AL ? "Rezepte: "
                    : (lang == GameLanguage.CH ? "配方: " : "الوصفات: "))));
            return prefix + string.Join(" · ", names);
        }

        private static Color ResolveFarmQualityAccent(ItemQuality quality, FarmInventoryCategoryFilter cat)
        {
            switch (quality)
            {
                case ItemQuality.Cosmic: return new Color(0.761f, 0.482f, 1.000f, 1f);
                case ItemQuality.Gold:   return new Color(0.980f, 0.820f, 0.340f, 1f);
                case ItemQuality.Silver: return new Color(0.620f, 0.860f, 0.960f, 1f);
                default:
                    switch (cat)
                    {
                        case FarmInventoryCategoryFilter.Seeds:     return new Color(0.320f, 0.920f, 0.640f, 1f);
                        case FarmInventoryCategoryFilter.Crops:     return new Color(0.240f, 0.880f, 0.720f, 1f);
                        case FarmInventoryCategoryFilter.Livestock: return new Color(0.949f, 0.792f, 0.400f, 1f);
                        case FarmInventoryCategoryFilter.Supplies:  return new Color(0.280f, 0.860f, 0.940f, 1f);
                        default:                                    return new Color(0.320f, 0.900f, 0.660f, 1f);
                    }
            }
        }

        private static string GetLocalizedFarmText(string textPtBr, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(textPtBr) || lang == GameLanguage.BR)
                return textPtBr ?? string.Empty;
            return MultiLanguageTextCatalog.Translate(textPtBr, lang);
        }
    }
}
