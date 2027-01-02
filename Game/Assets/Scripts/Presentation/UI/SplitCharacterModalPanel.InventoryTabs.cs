using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum InventoryCompartment
    {
        Bag = 0,
        Farm = 1,
        Historical = 2
    }

    /// <summary>
    /// Sistema de compartimentos e sub-abas rápidas do Inventário (Mochila / Fazenda / Pets)
    /// e filtros rápidos em 1 clique por categoria dentro da aba INVENTÁRIO.
    /// Os itens Históricos vivem na sub-aba dedicada dentro de MISSÕES.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string FarmInventoryStylesheetResource = "UI/FarmInventoryTab";

        private static SplitCharacterModalPanel _instance;
        private static StyleSheet _farmInventorySheet;
        private static readonly Dictionary<string, Texture2D> InventoryTabsTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private InventoryCompartment _activeInventoryCompartment = InventoryCompartment.Bag;

        public static SplitCharacterModalPanel Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindFirstObjectByType<SplitCharacterModalPanel>(FindObjectsInactive.Include);
                return _instance;
            }
        }

        public InventoryCompartment ActiveInventoryCompartment => _activeInventoryCompartment;

        public void EnsureInitialized()
        {
            _instance = this;
            if (_ui != null && _overlay != null)
                return;

            var uiMgr = _ui
                ?? GetComponent<UIThemeAndPanelManager>()
                ?? FindFirstObjectByType<UIThemeAndPanelManager>(FindObjectsInactive.Include);
            if (uiMgr == null)
                uiMgr = gameObject.AddComponent<UIThemeAndPanelManager>();

            var heroStage = _heroStage
                ?? GetComponent<Hero3DInspectionStage>()
                ?? FindFirstObjectByType<Hero3DInspectionStage>(FindObjectsInactive.Include);
            var feedback = _feedback
                ?? GetComponent<CombatFloatingFeedbackController>()
                ?? FindFirstObjectByType<CombatFloatingFeedbackController>(FindObjectsInactive.Include);
            var voice = _voiceService
                ?? GetComponent<VoiceLineService>()
                ?? FindFirstObjectByType<VoiceLineService>(FindObjectsInactive.Include);

            var session = ResolveSession();
            var unit = _unit ?? (session?.PlayerSquad != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null);
            var inv = _inventory ?? session?.Inventory;
            var backpack = _backpack ?? session?.MedicalBackpack;

            Initialize(uiMgr, heroStage, feedback, voice, unit, inv, backpack);
        }

        public void SelectInventoryCompartment(InventoryCompartment compartment)
        {
            if (compartment == InventoryCompartment.Historical)
            {
                OpenHistoricalInventory();
                return;
            }

            HideHoverComparisonTooltip(force: true);
            if (compartment != InventoryCompartment.Bag)
            {
                CancelActiveBagDrag();
                CloseItemContextMenu();
                CloseInventoryTypeFilterMenu();
                _inventoryMultiSelectMode = false;
                _selectedBatchPlacementIds?.Clear();
                DisarmBatchDeleteConfirm();
                RefreshInventoryMultiSelectToggleVisual();
                _selectedBagPlacementId = string.Empty;
            }
            if (compartment != InventoryCompartment.Farm)
            {
                _farmDiscardConfirmArmed = false;
                _farmDiscardConfirmMode = string.Empty;
            }

            if (_inventory != null)
                _inventory.MigratePetsFromBag();

            _activeInventoryCompartment = compartment;
            if (_activeTab != CharacterModalTab.Inventory)
                SelectTab(CharacterModalTab.Inventory);
            else
                RefreshActiveTabContent();
        }

        public void OpenFarmInventory()
        {
            _instance = this;
            EnsureInitialized();
            _inventoryMultiSelectMode = false;
            _selectedBatchPlacementIds?.Clear();
            _selectedBagPlacementId = string.Empty;
            DisarmBatchDeleteConfirm();
            RefreshInventoryMultiSelectToggleVisual();
            HideHoverComparisonTooltip(force: true);
            _activeInventoryCompartment = InventoryCompartment.Farm;
            Open(CharacterModalTab.Inventory);
        }

        public void OpenHistoricalInventory()
        {
            _instance = this;
            EnsureInitialized();
            _inventoryMultiSelectMode = false;
            _selectedBatchPlacementIds?.Clear();
            _selectedBagPlacementId = string.Empty;
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;
            DisarmBatchDeleteConfirm();
            RefreshInventoryMultiSelectToggleVisual();
            HideHoverComparisonTooltip(force: true);
            _activeInventoryCompartment = InventoryCompartment.Bag;
            _missionsSubTabIndex = MissionsHistoricalSubTabIndex;
            Open(CharacterModalTab.Missions);
        }

        private void SelectHistoricalCategoryFilter(HistoricalInventoryCategoryFilter filter)
        {
            _activeHistoricalCategoryFilter = filter;
            HideHoverComparisonTooltip(force: true);
            if (IsOpen && _activeTab == CharacterModalTab.Missions && _missionsSubTabIndex == MissionsHistoricalSubTabIndex)
                RefreshActiveTabContent();
        }

        internal static void EnsureFarmInventoryStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_farmInventorySheet == null)
                _farmInventorySheet = Resources.Load<StyleSheet>(FarmInventoryStylesheetResource);
            if (_farmInventorySheet != null && !target.styleSheets.Contains(_farmInventorySheet))
                target.styleSheets.Add(_farmInventorySheet);
        }

        private static Texture2D LoadInventoryTabIcon(string resourcePath, string fallbackPath = null)
        {
            Texture2D LoadCached(string path)
            {
                if (string.IsNullOrEmpty(path)) return null;
                if (InventoryTabsTexCache.TryGetValue(path, out var cached))
                    return cached;
                var loaded = Resources.Load<Texture2D>(path);
                InventoryTabsTexCache[path] = loaded;
                return loaded;
            }

            return LoadCached(resourcePath) ?? LoadCached(fallbackPath);
        }

        private static VisualElement CreateRibbonIcon(string resourcePath, float sizePx, string elementName, string fallbackPath = null)
        {
            var tex = LoadInventoryTabIcon(resourcePath, fallbackPath);
            if (tex == null) return null;
            var img = new Image
            {
                name = elementName,
                image = tex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.style.width = sizePx;
            img.style.height = sizePx;
            img.style.flexShrink = 0;
            img.style.marginRight = 6f;
            img.style.backgroundColor = Color.clear;
            return img;
        }

        internal static int CountNonFarmBagPlacements(InventorySystem inv, InventoryItemTypeFilter filter)
        {
            if (inv == null || inv.GridPlacements == null) return 0;
            int count = 0;
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (p == null || p.Quantity <= 0 || string.IsNullOrEmpty(p.ItemId)) continue;
                if (InventorySystem.IsFarmItem(p.ItemId)) continue;
                if (InventorySystem.IsHistoricalItem(p.ItemId)) continue;
                if (InventorySystem.IsPetItem(p.ItemId)) continue;
                if (filter == InventoryItemTypeFilter.All || InventorySystem.MatchesTypeFilter(p.ItemId, filter))
                    count++;
            }
            return count;
        }

        private static string ResolveBagTypePillIconPath(InventoryItemTypeFilter filter, out string fallbackPath)
        {
            fallbackPath = null;
            switch (filter)
            {
                case InventoryItemTypeFilter.Equipment:
                    return "Textures/UI/Tabs/tab_equipment_icon";
                case InventoryItemTypeFilter.Potions:
                    return "Textures/UI/Items/pot_heal";
                case InventoryItemTypeFilter.Food:
                    return "Textures/UI/Items/food_reactor_biscuit";
                case InventoryItemTypeFilter.Drinks:
                    return "Textures/UI/Items/drink_purified_water";
                case InventoryItemTypeFilter.Gems:
                    fallbackPath = "Textures/UI/Items/crystal_01_materia";
                    return "Textures/UI/Items/gem_rubi_t1";
                case InventoryItemTypeFilter.Ores:
                    return "Textures/UI/Items/res_metals";
                case InventoryItemTypeFilter.Drops:
                    return "Textures/UI/Items/drop_void";
                case InventoryItemTypeFilter.ShipParts:
                    return "Textures/UI/Items/item_warp_fuel";
                case InventoryItemTypeFilter.All:
                default:
                    return "Textures/UI/Tutorial/icon_tut_manual_grid";
            }
        }

        private static string ResolveFarmCategoryIconPath(FarmInventoryCategoryFilter filter)
        {
            switch (filter)
            {
                case FarmInventoryCategoryFilter.Seeds:
                    return "Textures/UI/Items/seed_turnip";
                case FarmInventoryCategoryFilter.Crops:
                    return "Textures/UI/Items/crop_moonwheat";
                case FarmInventoryCategoryFilter.Livestock:
                    return "Textures/UI/Items/prod_milk";
                case FarmInventoryCategoryFilter.Supplies:
                    return "Textures/UI/Items/item_fertilizer";
                case FarmInventoryCategoryFilter.All:
                default:
                    return "Textures/UI/Tabs/tab_farm_icon";
            }
        }

        private static string ResolveHistoricalCategoryIconPath(HistoricalInventoryCategoryFilter filter)
        {
            switch (filter)
            {
                case HistoricalInventoryCategoryFilter.Crystals:
                    return "Textures/UI/Items/crystal_01_materia";
                case HistoricalInventoryCategoryFilter.KeysAndRelics:
                    return "Textures/UI/Items/relic_cristal_genese_viva";
                case HistoricalInventoryCategoryFilter.Equipment:
                    return "Textures/UI/Items/wpn_espada_do_destino";
                case HistoricalInventoryCategoryFilter.Fragments:
                    return "Textures/UI/Items/frag_01_materia";
                case HistoricalInventoryCategoryFilter.All:
                default:
                    return "Textures/UI/Tabs/tab_historical_icon";
            }
        }

        private static readonly InventoryComparisonFilter[] BagComparisonFilters =
        {
            InventoryComparisonFilter.All,
            InventoryComparisonFilter.Better,
            InventoryComparisonFilter.Equal,
            InventoryComparisonFilter.Worse
        };

        internal VisualElement BuildInventoryCompartmentAndFilterRibbon(float maxWidth, out float ribbonReserveHeight)
        {
            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            bool isPetsMode = _activeTab == CharacterModalTab.Pets;
            bool isFarmMode = !isPetsMode && _activeInventoryCompartment == InventoryCompartment.Farm;
            bool isBagMode = !isPetsMode && !isFarmMode;
            float w = maxWidth > 100f ? maxWidth : 1860f;
            float compH = w >= 1080f ? 42f : (w >= 640f ? 74f : 104f);
            float subH = isPetsMode
                ? 0f
                : (isFarmMode
                    ? (w >= 640f ? 40f : 70f)
                    : (w >= 1120f ? 40f : (w >= 640f ? 70f : 100f)));
            float cmpH = isBagMode ? (w >= 860f ? 34f : 60f) : 0f;
            ribbonReserveHeight = compH + subH + cmpH + (isPetsMode ? 4f : 12f);

            var host = new VisualElement { name = "inventory_compartment_and_subtabs_host" };
            EnsureFarmInventoryStylesheet(host);
            host.style.flexDirection = FlexDirection.Column;
            host.style.flexShrink = 0;
            host.style.width = Length.Percent(100);
            host.style.alignSelf = Align.Center;
            host.style.marginBottom = 4f;
            if (maxWidth > 120f)
                host.style.maxWidth = maxWidth;

            // ── 1. Faixa Superior de Compartimentos: [MOCHILA] | [FAZENDA] | [PETS] + chip de status ──
            var compBar = new VisualElement { name = "inventory_compartment_bar" };
            host.Add(compBar);

            var leftCluster = new VisualElement { name = "inventory_compartment_left" };
            leftCluster.style.flexDirection = FlexDirection.Row;
            leftCluster.style.flexWrap = Wrap.Wrap;
            leftCluster.style.alignItems = Align.Center;
            leftCluster.style.flexGrow = 1;
            leftCluster.style.flexShrink = 1;
            leftCluster.style.minWidth = 0;
            compBar.Add(leftCluster);

            int bagItemCount = CountNonFarmBagPlacements(_inventory, InventoryItemTypeFilter.All);
            float curWeight = _inventory != null ? _inventory.CurrentWeight : 0f;
            float maxWeight = _inventory != null ? _inventory.MaxWeight : InventorySystem.BaseMaxWeight;
            bool isInfinite = _inventory != null && _inventory.InfiniteBackpack;

            var bagBtn = new Button(() => SelectInventoryCompartment(InventoryCompartment.Bag))
            {
                name = "btn_inv_compartment_bag",
                text = string.Empty,
                tooltip = $"{FarmInventoryLocalization.GetBagCompartmentTooltip(lang)} ({FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, curWeight, maxWeight, isInfinite)})"
            };
            if (markPreLocalized) bagBtn.userData = PreLocalizedText.Marker;
            bagBtn.AddToClassList("pd-inv-comp-btn");
            if (isBagMode)
                bagBtn.AddToClassList("pd-inv-comp-btn--active");

            var bagIcon = CreateRibbonIcon("Textures/UI/Tabs/tab_inventory_icon", 18f, "inv_comp_bag_icon");
            if (bagIcon != null) bagBtn.Add(bagIcon);
            var bagLbl = new Label(FarmInventoryLocalization.GetBagCompartmentLabel(lang)) { pickingMode = PickingMode.Ignore };
            if (markPreLocalized) bagLbl.userData = PreLocalizedText.Marker;
            bagBtn.Add(bagLbl);
            var bagBadge = new Label(FarmInventoryLocalization.GetBagCompartmentSubtitle(lang, bagItemCount))
            {
                name = "inv_comp_bag_badge",
                pickingMode = PickingMode.Ignore
            };
            if (markPreLocalized) bagBadge.userData = PreLocalizedText.Marker;
            bagBadge.AddToClassList("pd-inv-comp-badge");
            bagBtn.Add(bagBadge);
            leftCluster.Add(bagBtn);

            int farmTotalUnits = _inventory != null ? _inventory.TotalFarmItemQuantity : 0;
            var farmBtn = new Button(() => SelectInventoryCompartment(InventoryCompartment.Farm))
            {
                name = "btn_inv_compartment_farm",
                text = string.Empty,
                tooltip = FarmInventoryLocalization.GetFarmCompartmentTooltip(lang)
            };
            if (markPreLocalized) farmBtn.userData = PreLocalizedText.Marker;
            farmBtn.AddToClassList("pd-inv-comp-btn");
            if (isFarmMode)
                farmBtn.AddToClassList("pd-inv-comp-btn--farm-active");

            var farmIcon = CreateRibbonIcon("Textures/UI/Tabs/tab_farm_icon", 18f, "inv_comp_farm_icon");
            if (farmIcon != null) farmBtn.Add(farmIcon);
            var farmLbl = new Label(FarmInventoryLocalization.GetFarmCompartmentLabel(lang)) { pickingMode = PickingMode.Ignore };
            if (markPreLocalized) farmLbl.userData = PreLocalizedText.Marker;
            farmBtn.Add(farmLbl);
            var farmBadge = new Label(FarmInventoryLocalization.GetFarmCompartmentSubtitle(lang, farmTotalUnits))
            {
                name = "inv_comp_farm_badge",
                pickingMode = PickingMode.Ignore
            };
            if (markPreLocalized) farmBadge.userData = PreLocalizedText.Marker;
            farmBadge.AddToClassList("pd-inv-comp-badge");
            farmBtn.Add(farmBadge);
            leftCluster.Add(farmBtn);

            int ownedPets = ComputeTotalOwnedPetsCountForUi();
            var petsBtn = new Button(() => SelectTab(CharacterModalTab.Pets))
            {
                name = "btn_inv_compartment_pets",
                text = string.Empty,
                tooltip = FarmInventoryLocalization.GetPetsCompartmentTooltip(lang)
            };
            if (markPreLocalized) petsBtn.userData = PreLocalizedText.Marker;
            petsBtn.AddToClassList("pd-inv-comp-btn");
            if (isPetsMode)
                petsBtn.AddToClassList("pd-inv-comp-btn--pets-active");
            var petsIcon = CreateRibbonIcon("Textures/UI/Tabs/tab_pets_icon", 18f, "inv_comp_pets_icon");
            if (petsIcon != null) petsBtn.Add(petsIcon);
            var petsLbl = new Label(FarmInventoryLocalization.GetPetsCompartmentLabel(lang)) { pickingMode = PickingMode.Ignore };
            if (markPreLocalized) petsLbl.userData = PreLocalizedText.Marker;
            petsBtn.Add(petsLbl);
            var petsBadge = new Label(FarmInventoryLocalization.GetPetsCompartmentSubtitle(lang, ownedPets))
            {
                name = "inv_comp_pets_badge",
                pickingMode = PickingMode.Ignore
            };
            if (markPreLocalized) petsBadge.userData = PreLocalizedText.Marker;
            petsBadge.AddToClassList("pd-inv-comp-badge");
            petsBtn.Add(petsBadge);
            leftCluster.Add(petsBtn);

            // Chip de status à direita
            var statusChip = new VisualElement { name = "inv_compartment_status_chip", pickingMode = PickingMode.Ignore };
            if (markPreLocalized) statusChip.userData = PreLocalizedText.Marker;
            statusChip.style.flexDirection = FlexDirection.Row;
            statusChip.style.alignItems = Align.Center;
            statusChip.style.flexShrink = 0;
            statusChip.style.paddingTop = 3f;
            statusChip.style.paddingBottom = 3f;
            statusChip.style.paddingLeft = 9f;
            statusChip.style.paddingRight = 9f;
            statusChip.style.marginLeft = 8f;
            statusChip.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.96f);
            SetBorderWidth(statusChip.style, 1f);
            SetBorderColor(statusChip.style, isFarmMode
                ? new Color(0.204f, 0.827f, 0.600f, 0.62f)
                : (isPetsMode
                    ? new Color(0.949f, 0.792f, 0.400f, 0.78f)
                    : new Color(0.220f, 0.871f, 0.988f, 0.45f)));
            SetBorderRadius(statusChip.style, 6f);

            string statusIconPath = isFarmMode
                ? "Textures/UI/Tabs/tab_farm_icon"
                : (isPetsMode
                    ? "Textures/UI/Tabs/tab_pets_icon"
                    : "Textures/UI/Tutorial/icon_tut_manual_grid");
            var statusIcon = CreateRibbonIcon(statusIconPath, 14f, "inv_compartment_status_icon");
            if (statusIcon != null)
            {
                statusIcon.style.marginRight = 6f;
                statusChip.Add(statusIcon);
            }

            string statusText = isFarmMode
                ? FarmInventoryLocalization.GetExclusiveStorageBadge(lang)
                : (isPetsMode
                    ? PetsTabLocalization.GetZeroWeightSpaceBadge(lang)
                    : $"{FarmInventoryLocalization.GetBagStatusChipLabel(lang)} · {FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, curWeight, maxWeight, isInfinite)}");
            var statusLbl = new Label(statusText) { name = "inv_compartment_status_label", pickingMode = PickingMode.Ignore };
            if (markPreLocalized) statusLbl.userData = PreLocalizedText.Marker;
            statusLbl.style.fontSize = 10.5f;
            statusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusLbl.style.whiteSpace = WhiteSpace.NoWrap;
            statusLbl.style.marginTop = statusLbl.style.marginBottom = 0f;
            statusLbl.style.color = isFarmMode
                ? new Color(0.482f, 0.957f, 0.769f, 1f)
                : (isPetsMode
                    ? new Color(0.949f, 0.792f, 0.400f, 1f)
                    : new Color(0.62f, 0.90f, 0.98f, 1f));
            statusChip.Add(statusLbl);
            compBar.Add(statusChip);

            // ── 2. Faixa de Sub-Abas / Filtros Rápidos em 1 Clique ──
            if (!isPetsMode)
            {
                var subRibbon = new VisualElement { name = "inventory_subtabs_ribbon" };
                host.Add(subRibbon);

                if (isBagMode)
                {
                    var curBagFilter = GameSettingsManager.InventoryTypeFilter;
                    if (curBagFilter == InventoryItemTypeFilter.Farming)
                        curBagFilter = InventoryItemTypeFilter.All;

                    bool compactBagPills = w < 1340f;
                    float pillPadH = compactBagPills ? 5f : 8f;
                    float pillGap = compactBagPills ? 3f : 4f;
                    float pillFont = compactBagPills ? 10.5f : 11f;
                    float pillIconSize = compactBagPills ? 14f : 16f;
                    float pillIconGap = compactBagPills ? 3f : 4f;

                    var bagFilters = InventorySortFilterLocalization.BagTypeFilters;
                    for (int i = 0; i < bagFilters.Count; i++)
                    {
                        var f = bagFilters[i];
                        bool active = f == curBagFilter;
                        int matchCount = CountNonFarmBagPlacements(_inventory, f);

                        var pillBtn = new Button(() => SelectInventoryTypeFilter(f))
                        {
                            name = $"btn_inv_subtab_bag_{f}",
                            text = string.Empty,
                            tooltip = $"{InventorySortFilterLocalization.GetTypeFilterLabel(f, lang)} ({matchCount})"
                        };
                        if (markPreLocalized) pillBtn.userData = PreLocalizedText.Marker;
                        pillBtn.AddToClassList("pd-inv-pill-tab");
                        pillBtn.style.paddingTop = 3f;
                        pillBtn.style.paddingBottom = 3f;
                        pillBtn.style.paddingLeft = pillPadH;
                        pillBtn.style.paddingRight = pillPadH;
                        pillBtn.style.marginRight = (compactBagPills && i == bagFilters.Count - 1) ? 0f : pillGap;
                        pillBtn.style.fontSize = pillFont;
                        if (compactBagPills)
                            pillBtn.style.letterSpacing = 0f;
                        if (active)
                            pillBtn.AddToClassList("pd-inv-pill-tab--active");
                        if (!active && matchCount == 0 && f != InventoryItemTypeFilter.All)
                            pillBtn.style.opacity = 0.62f;

                        string iconPath = ResolveBagTypePillIconPath(f, out string fallbackIcon);
                        var pillIcon = CreateRibbonIcon(iconPath, pillIconSize, $"inv_subtab_bag_icon_{f}", fallbackIcon);
                        if (pillIcon != null)
                        {
                            pillIcon.style.marginRight = pillIconGap;
                            pillBtn.Add(pillIcon);
                        }

                        var pillLbl = new Label(FarmInventoryLocalization.GetBagCategoryShortLabel(f, lang))
                        {
                            pickingMode = PickingMode.Ignore
                        };
                        if (markPreLocalized) pillLbl.userData = PreLocalizedText.Marker;
                        pillLbl.style.fontSize = pillFont;
                        if (compactBagPills)
                            pillLbl.style.letterSpacing = 0f;
                        pillBtn.Add(pillLbl);

                        var countLbl = new Label(matchCount.ToString())
                        {
                            name = $"inv_subtab_bag_count_{f}",
                            pickingMode = PickingMode.Ignore
                        };
                        if (markPreLocalized) countLbl.userData = PreLocalizedText.Marker;
                        countLbl.AddToClassList("pd-inv-pill-count");
                        if (compactBagPills)
                        {
                            countLbl.style.marginLeft = 3f;
                            countLbl.style.paddingLeft = 4f;
                            countLbl.style.paddingRight = 4f;
                        }
                        pillBtn.Add(countLbl);

                        subRibbon.Add(pillBtn);
                    }
                }
                else
                {
                    var farmFilters = FarmInventoryLocalization.AllFarmCategories;
                    for (int i = 0; i < farmFilters.Count; i++)
                    {
                        var f = farmFilters[i];
                        bool active = f == _activeFarmCategoryFilter;
                        var matchingStacks = _inventory != null ? _inventory.GetFilteredFarmStacks(f) : null;
                        int stackCount = matchingStacks != null ? matchingStacks.Count : 0;

                        var pillBtn = new Button(() => SelectFarmCategoryFilter(f))
                        {
                            name = $"btn_inv_subtab_farm_{f}",
                            text = string.Empty,
                            tooltip = $"{FarmInventoryLocalization.GetFarmCategoryLabel(f, lang)} ({stackCount})"
                        };
                        if (markPreLocalized) pillBtn.userData = PreLocalizedText.Marker;
                        pillBtn.AddToClassList("pd-inv-pill-tab");
                        pillBtn.style.paddingTop = 3f;
                        pillBtn.style.paddingBottom = 3f;
                        pillBtn.style.paddingLeft = 8f;
                        pillBtn.style.paddingRight = 8f;
                        pillBtn.style.marginRight = 4f;
                        pillBtn.style.fontSize = 11f;
                        if (active)
                        {
                            pillBtn.AddToClassList("pd-inv-pill-tab--active");
                            pillBtn.style.backgroundColor = new Color(0.063f, 0.118f, 0.071f, 0.96f);
                            SetBorderColor(pillBtn.style, new Color(0.204f, 0.827f, 0.600f, 0.92f));
                            pillBtn.style.borderBottomColor = new Color(0.949f, 0.792f, 0.400f, 1f);
                        }
                        else if (stackCount == 0 && f != FarmInventoryCategoryFilter.All)
                        {
                            pillBtn.style.opacity = 0.62f;
                        }

                        var pillIcon = CreateRibbonIcon(ResolveFarmCategoryIconPath(f), 16f, $"inv_subtab_farm_icon_{f}");
                        if (pillIcon != null)
                        {
                            pillIcon.style.marginRight = 4f;
                            pillBtn.Add(pillIcon);
                        }

                        var pillLbl = new Label(FarmInventoryLocalization.GetFarmCategoryLabel(f, lang))
                        {
                            pickingMode = PickingMode.Ignore
                        };
                        if (markPreLocalized) pillLbl.userData = PreLocalizedText.Marker;
                        pillLbl.style.fontSize = 11f;
                        if (active)
                            pillLbl.style.color = new Color(0.863f, 1.000f, 0.941f, 1f);
                        pillBtn.Add(pillLbl);

                        var countLbl = new Label(stackCount.ToString())
                        {
                            name = $"inv_subtab_farm_count_{f}",
                            pickingMode = PickingMode.Ignore
                        };
                        if (markPreLocalized) countLbl.userData = PreLocalizedText.Marker;
                        countLbl.AddToClassList("pd-inv-pill-count");
                        if (active)
                        {
                            countLbl.style.backgroundColor = new Color(0.031f, 0.071f, 0.035f, 1f);
                            SetBorderColor(countLbl.style, new Color(0.204f, 0.827f, 0.600f, 0.65f));
                            countLbl.style.color = new Color(0.482f, 0.957f, 0.769f, 1f);
                        }
                        pillBtn.Add(countLbl);

                        subRibbon.Add(pillBtn);
                    }
                }
            }

            // ── 3. Faixa Compacta de Filtro e Legenda de Comparação (Mochila: Todos / Melhor / Igual / Pior) ──
            if (isBagMode)
            {
                var cmpRibbon = new VisualElement { name = "inventory_compare_filter_ribbon" };
                host.Add(cmpRibbon);

                bool compactCmpPills = w < 1180f;
                float cmpPadH = compactCmpPills ? 7f : 9f;
                float cmpGap = compactCmpPills ? 4f : 6f;
                float cmpFont = compactCmpPills ? 10f : 10.5f;
                float cmpIconSize = compactCmpPills ? 13f : 14f;
                float cmpIconGap = compactCmpPills ? 3f : 5f;

                var cmpTitleLbl = new Label(ItemComparisonLocalization.GetComparisonBarTitle(lang))
                {
                    name = "inv_compare_ribbon_title",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) cmpTitleLbl.userData = PreLocalizedText.Marker;
                cmpTitleLbl.AddToClassList("pd-inv-cmp-title");
                if (compactCmpPills)
                {
                    cmpTitleLbl.style.fontSize = 10f;
                    cmpTitleLbl.style.marginRight = 6f;
                }
                cmpRibbon.Add(cmpTitleLbl);

                var cmpCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(_inventory, _unit);
                var curCmpFilter = _activeInventoryComparisonFilter;

                for (int i = 0; i < BagComparisonFilters.Length; i++)
                {
                    var f = BagComparisonFilters[i];
                    bool active = f == curCmpFilter;
                    int count;
                    string variantSuffix;
                    switch (f)
                    {
                        case InventoryComparisonFilter.Better:
                            count = cmpCounts.Better;
                            variantSuffix = "better";
                            break;
                        case InventoryComparisonFilter.Equal:
                            count = cmpCounts.Equal;
                            variantSuffix = "equal";
                            break;
                        case InventoryComparisonFilter.Worse:
                            count = cmpCounts.Worse;
                            variantSuffix = "worse";
                            break;
                        case InventoryComparisonFilter.All:
                        default:
                            count = cmpCounts.EquipTotal;
                            variantSuffix = "all";
                            break;
                    }

                    var pillBtn = new Button(() => SelectInventoryComparisonFilter(f))
                    {
                        name = $"btn_inv_cmp_filter_{f}",
                        text = string.Empty,
                        tooltip = ItemComparisonLocalization.GetComparisonFilterTooltip(f, count, lang)
                    };
                    if (markPreLocalized) pillBtn.userData = PreLocalizedText.Marker;
                    pillBtn.AddToClassList("pd-inv-cmp-pill");
                    pillBtn.AddToClassList($"pd-inv-cmp-pill--{variantSuffix}");
                    if (active)
                        pillBtn.AddToClassList($"pd-inv-cmp-pill--active-{variantSuffix}");

                    pillBtn.style.paddingTop = 2f;
                    pillBtn.style.paddingBottom = 2f;
                    pillBtn.style.paddingLeft = cmpPadH;
                    pillBtn.style.paddingRight = cmpPadH;
                    pillBtn.style.marginRight = i == BagComparisonFilters.Length - 1 ? 0f : cmpGap;
                    pillBtn.style.fontSize = cmpFont;
                    if (compactCmpPills)
                        pillBtn.style.letterSpacing = 0.1f;
                    if (!active && count == 0 && f != InventoryComparisonFilter.All)
                        pillBtn.style.opacity = 0.60f;

                    string iconPath = ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(f);
                    var pillIcon = CreateRibbonIcon(iconPath, cmpIconSize, $"inv_cmp_filter_icon_{f}");
                    if (pillIcon != null)
                    {
                        pillIcon.style.marginRight = cmpIconGap;
                        pillBtn.Add(pillIcon);
                    }

                    var pillLbl = new Label(ItemComparisonLocalization.GetComparisonFilterLabel(f, lang))
                    {
                        pickingMode = PickingMode.Ignore
                    };
                    if (markPreLocalized) pillLbl.userData = PreLocalizedText.Marker;
                    pillLbl.style.fontSize = cmpFont;
                    if (compactCmpPills)
                        pillLbl.style.letterSpacing = 0.1f;
                    pillBtn.Add(pillLbl);

                    var countLbl = new Label(count.ToString())
                    {
                        name = $"inv_cmp_filter_count_{f}",
                        pickingMode = PickingMode.Ignore
                    };
                    if (markPreLocalized) countLbl.userData = PreLocalizedText.Marker;
                    countLbl.AddToClassList("pd-inv-cmp-count");
                    if (compactCmpPills)
                    {
                        countLbl.style.marginLeft = 4f;
                        countLbl.style.paddingLeft = 4f;
                        countLbl.style.paddingRight = 4f;
                    }
                    pillBtn.Add(countLbl);

                    cmpRibbon.Add(pillBtn);
                }
            }

            return host;
        }

        internal VisualElement BuildHistoricalCategoryFilterRibbon()
        {
            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;

            var host = new VisualElement { name = "historical_category_ribbon_host" };
            EnsureFarmInventoryStylesheet(host);
            host.style.flexDirection = FlexDirection.Column;
            host.style.flexShrink = 0;
            host.style.width = Length.Percent(100);
            host.style.marginBottom = 4f;

            var subRibbon = new VisualElement { name = "inventory_subtabs_ribbon" };
            subRibbon.style.justifyContent = Justify.SpaceBetween;
            host.Add(subRibbon);

            var pillsCluster = new VisualElement { name = "historical_subtabs_pills_cluster" };
            pillsCluster.style.flexDirection = FlexDirection.Row;
            pillsCluster.style.flexWrap = Wrap.Wrap;
            pillsCluster.style.alignItems = Align.Center;
            pillsCluster.style.flexGrow = 1;
            pillsCluster.style.flexShrink = 1;
            pillsCluster.style.minWidth = 0;
            subRibbon.Add(pillsCluster);

            var histFilters = HistoricalInventoryLocalization.AllHistoricalCategories;
            for (int i = 0; i < histFilters.Count; i++)
            {
                var f = histFilters[i];
                bool active = f == _activeHistoricalCategoryFilter;
                var matchingStacks = _inventory != null ? _inventory.GetFilteredHistoricalStacks(f) : null;
                int stackCount = matchingStacks != null ? matchingStacks.Count : 0;

                var pillBtn = new Button(() => SelectHistoricalCategoryFilter(f))
                {
                    name = $"btn_inv_subtab_historical_{f}",
                    text = string.Empty,
                    tooltip = $"{HistoricalInventoryLocalization.GetHistoricalCategoryLabel(lang, f)} ({stackCount})"
                };
                if (markPreLocalized) pillBtn.userData = PreLocalizedText.Marker;
                pillBtn.AddToClassList("pd-inv-pill-tab");
                pillBtn.style.paddingTop = 3f;
                pillBtn.style.paddingBottom = 3f;
                pillBtn.style.paddingLeft = 8f;
                pillBtn.style.paddingRight = 8f;
                pillBtn.style.marginRight = 4f;
                pillBtn.style.fontSize = 11f;
                if (active)
                {
                    pillBtn.AddToClassList("pd-inv-pill-tab--active");
                    pillBtn.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.96f);
                    SetBorderColor(pillBtn.style, new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 0.92f));
                    pillBtn.style.borderBottomColor = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);
                }
                else if (stackCount == 0 && f != HistoricalInventoryCategoryFilter.All)
                {
                    pillBtn.style.opacity = 0.62f;
                }

                var pillIcon = CreateRibbonIcon(ResolveHistoricalCategoryIconPath(f), 16f, $"inv_subtab_historical_icon_{f}");
                if (pillIcon != null)
                {
                    pillIcon.style.marginRight = 4f;
                    pillBtn.Add(pillIcon);
                }

                var pillLbl = new Label(HistoricalInventoryLocalization.GetHistoricalCategoryLabel(lang, f))
                {
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) pillLbl.userData = PreLocalizedText.Marker;
                pillLbl.style.fontSize = 11f;
                if (active)
                    pillLbl.style.color = new Color(1.000f, 0.855f, 0.941f, 1f);
                pillBtn.Add(pillLbl);

                var countLbl = new Label(stackCount.ToString())
                {
                    name = $"inv_subtab_historical_count_{f}",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) countLbl.userData = PreLocalizedText.Marker;
                countLbl.AddToClassList("pd-inv-pill-count");
                if (active)
                {
                    countLbl.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 1f);
                    SetBorderColor(countLbl.style, new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 0.68f));
                    countLbl.style.color = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);
                }
                pillBtn.Add(countLbl);

                pillsCluster.Add(pillBtn);
            }

            var statusChip = new VisualElement { name = "inv_compartment_status_chip", pickingMode = PickingMode.Ignore };
            if (markPreLocalized) statusChip.userData = PreLocalizedText.Marker;
            statusChip.style.flexDirection = FlexDirection.Row;
            statusChip.style.alignItems = Align.Center;
            statusChip.style.flexShrink = 0;
            statusChip.style.paddingTop = 3f;
            statusChip.style.paddingBottom = 3f;
            statusChip.style.paddingLeft = 9f;
            statusChip.style.paddingRight = 9f;
            statusChip.style.marginLeft = 8f;
            statusChip.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.96f);
            SetBorderWidth(statusChip.style, 1f);
            SetBorderColor(statusChip.style, new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 0.72f));
            SetBorderRadius(statusChip.style, 6f);

            var statusIcon = CreateRibbonIcon("Textures/UI/Tabs/tab_historical_icon", 14f, "inv_compartment_status_icon");
            if (statusIcon != null)
            {
                statusIcon.style.marginRight = 6f;
                statusChip.Add(statusIcon);
            }

            var statusLbl = new Label(HistoricalInventoryLocalization.GetHistoricalStatusChipLabel(lang))
            {
                name = "inv_compartment_status_label",
                pickingMode = PickingMode.Ignore
            };
            if (markPreLocalized) statusLbl.userData = PreLocalizedText.Marker;
            statusLbl.style.fontSize = 10.5f;
            statusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusLbl.style.whiteSpace = WhiteSpace.NoWrap;
            statusLbl.style.marginTop = statusLbl.style.marginBottom = 0f;
            statusLbl.style.color = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            statusChip.Add(statusLbl);
            subRibbon.Add(statusChip);

            return host;
        }

        internal static bool TryFormatSpecializedItemCategoryPtBr(ItemDefinition def, out string categoryLabel)
        {
            categoryLabel = string.Empty;
            if (def == null || string.IsNullOrEmpty(def.Id))
                return false;

            if (string.Equals(def.Id, "item_fertilizer", StringComparison.OrdinalIgnoreCase))
            {
                categoryLabel = "Insumo Agrícola";
                return true;
            }
            if (string.Equals(def.Id, "item_medkit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(def.Id, "item_animal_feed", StringComparison.OrdinalIgnoreCase))
            {
                categoryLabel = "Insumo Pecuário";
                return true;
            }
            if (string.Equals(def.Id, "item_warp_fuel", StringComparison.OrdinalIgnoreCase))
            {
                categoryLabel = "Combustível de Nave";
                return true;
            }
            return false;
        }

        internal static bool TryBuildSpecializedNonUsableHint(ItemDefinition def, out string hint)
        {
            if (def != null && (InventorySystem.IsFarmSupplyConsumable(def.Id) || InventorySystem.IsShipFuelItem(def.Id)))
            {
                hint = FarmInventoryLocalization.GetSpecializedNonUsableHint(def, GameSettingsManager.CurrentLanguage);
                return true;
            }
            hint = string.Empty;
            return false;
        }

        internal static string ResolveCropItemId(string plantsCropId)
        {
            if (string.IsNullOrWhiteSpace(plantsCropId))
                return string.Empty;

            string trimmed = plantsCropId.Trim();
            var cropDef = CropCatalog.Get(trimmed);
            if (cropDef != null && !string.IsNullOrEmpty(cropDef.HarvestItemId))
                return cropDef.HarvestItemId;

            if (trimmed.StartsWith("crop_", StringComparison.OrdinalIgnoreCase))
                return trimmed;

            return "crop_" + trimmed;
        }
    }
}
