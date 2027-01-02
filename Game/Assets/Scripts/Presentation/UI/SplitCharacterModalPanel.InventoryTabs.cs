using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using UnityEngine;
using UnityEngine.SceneManagement;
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
    /// Faixa compacta de 1 linha do Inventário (Mochila + dropdowns de categoria/comparação),
    /// sub-abas da Fazenda (quando aberta diretamente) e ribbon de filtros Históricos em MISSÕES.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string FarmInventoryStylesheetResource = "UI/FarmInventoryTab";

        private static SplitCharacterModalPanel _instance;
        private static StyleSheet _farmInventorySheet;
        private static readonly Dictionary<string, Texture2D> InventoryTabsTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private InventoryCompartment _activeInventoryCompartment = InventoryCompartment.Bag;
        private VisualElement _invRibbonDropdownBackdrop;
        private VisualElement _invRibbonDropdownMenu;
        private string _invRibbonDropdownKey = string.Empty;

        public bool IsInventoryRibbonDropdownOpen => _invRibbonDropdownMenu != null;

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

        public bool IsFarmInventoryMenuAvailable()
        {
            var session = ResolveSession();
            if (session == null)
                return false;
            string activeScene = SceneManager.GetActiveScene().name;
            bool squadActive = PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.IsActive;
            var surface = FindFirstObjectByType<PlanetSurfaceRenderer>(FindObjectsInactive.Include);
            bool surfaceVisible = surface != null && surface.IsWorldVisible;
            return FarmMenuAvailabilityRules.IsFarmMenuAvailable(
                session.CurrentMode == GameModeState.FarmAndExplore,
                session.IsInChapter01KharDun,
                session.IsActivePlanetConquered,
                activeScene,
                squadActive,
                surfaceVisible);
        }

        public void SelectInventoryCompartment(InventoryCompartment compartment)
        {
            CloseInventoryRibbonDropdownMenus();
            if (compartment == InventoryCompartment.Historical)
            {
                OpenHistoricalInventory();
                return;
            }
            if (compartment == InventoryCompartment.Farm && !IsFarmInventoryMenuAvailable())
                compartment = InventoryCompartment.Bag;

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
            CloseInventoryRibbonDropdownMenus();
            if (!IsFarmInventoryMenuAvailable())
            {
                _activeInventoryCompartment = InventoryCompartment.Bag;
                return;
            }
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
            CloseInventoryRibbonDropdownMenus();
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

        private static int ResolveComparisonFilterCountAndVariant(
            InventoryComparisonCounts counts,
            InventoryComparisonFilter filter,
            out string variantSuffix)
        {
            switch (filter)
            {
                case InventoryComparisonFilter.Better:
                    variantSuffix = "better";
                    return counts.Better;
                case InventoryComparisonFilter.Equal:
                    variantSuffix = "equal";
                    return counts.Equal;
                case InventoryComparisonFilter.Worse:
                    variantSuffix = "worse";
                    return counts.Worse;
                case InventoryComparisonFilter.All:
                default:
                    variantSuffix = "all";
                    return counts.EquipTotal;
            }
        }

        internal VisualElement BuildInventoryCompartmentAndFilterRibbon(float maxWidth, out float ribbonReserveHeight)
        {
            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            bool farmMenuAvailable = IsFarmInventoryMenuAvailable();
            if (!farmMenuAvailable && _activeInventoryCompartment == InventoryCompartment.Farm)
                _activeInventoryCompartment = InventoryCompartment.Bag;
            bool isPetsMode = _activeTab == CharacterModalTab.Pets;
            bool isFarmMode = !isPetsMode && farmMenuAvailable && _activeInventoryCompartment == InventoryCompartment.Farm;
            bool isBagMode = !isPetsMode && !isFarmMode;
            float w = maxWidth > 100f ? maxWidth : 1860f;
            float bagWrapThreshold = (!isPetsMode && farmMenuAvailable) ? 1080f : 900f;
            float compH = isFarmMode
                ? (w >= 1080f ? 42f : (w >= 640f ? 74f : 104f))
                : (w >= bagWrapThreshold ? 42f : 74f);
            float subH = isFarmMode ? (w >= 640f ? 40f : 70f) : 0f;
            ribbonReserveHeight = compH + subH + (isFarmMode ? 8f : 4f);

            var host = new VisualElement { name = "inventory_compartment_and_subtabs_host" };
            EnsureFarmInventoryStylesheet(host);
            host.style.flexDirection = FlexDirection.Column;
            host.style.flexShrink = 0;
            host.style.width = Length.Percent(100);
            host.style.alignSelf = Align.Center;
            host.style.marginBottom = 4f;
            if (maxWidth > 120f)
                host.style.maxWidth = maxWidth;

            // ── 1. Faixa unica compacta: [MOCHILA] + ([FAZENDA] pos-conquista) + [Categoria v] + [Comparacao v] + [Limpar] + chip de status ──
            var compBar = new VisualElement { name = "inventory_compartment_bar" };
            if (!isFarmMode)
                compBar.style.marginBottom = 0f;
            host.Add(compBar);

            var leftCluster = new VisualElement { name = "inventory_compartment_left" };
            leftCluster.style.flexDirection = FlexDirection.Row;
            leftCluster.style.flexWrap = (isBagMode && w >= bagWrapThreshold) ? Wrap.NoWrap : Wrap.Wrap;
            leftCluster.style.alignItems = Align.Center;
            leftCluster.style.flexGrow = 1;
            leftCluster.style.flexShrink = 1;
            leftCluster.style.minWidth = 0;
            compBar.Add(leftCluster);

            int bagItemCount = CountNonFarmBagPlacements(_inventory, InventoryItemTypeFilter.All);
            float curWeight = _inventory != null ? _inventory.CurrentWeight : 0f;
            float maxWeight = _inventory != null ? _inventory.MaxWeight : InventorySystem.BaseMaxWeight;
            bool isInfinite = _inventory != null && _inventory.InfiniteBackpack;
            string weightText = FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, curWeight, maxWeight, isInfinite);

            var bagBtn = new Button(() => SelectInventoryCompartment(InventoryCompartment.Bag))
            {
                name = "btn_inv_compartment_bag",
                text = string.Empty,
                tooltip = $"{FarmInventoryLocalization.GetBagCompartmentTooltip(lang)} ({weightText})"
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

            if (!isPetsMode && farmMenuAvailable)
            {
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
            }

            if (isBagMode)
            {
                var curBagFilter = GameSettingsManager.InventoryTypeFilter;
                if (curBagFilter == InventoryItemTypeFilter.Farming)
                    curBagFilter = InventoryItemTypeFilter.All;
                int curBagCount = CountNonFarmBagPlacements(_inventory, curBagFilter);

                VisualElement catAnchor = null;
                var catBtn = new Button(() => ToggleInventoryBagCategoryMenu(catAnchor))
                {
                    name = "btn_inv_dropdown_category",
                    text = string.Empty,
                    tooltip = $"{InventorySortFilterLocalization.GetTypeFilterLabel(curBagFilter, lang)} ({curBagCount})"
                };
                catAnchor = catBtn;
                if (markPreLocalized) catBtn.userData = PreLocalizedText.Marker;
                catBtn.AddToClassList("pd-inv-dropdown-trigger");
                if (curBagFilter != InventoryItemTypeFilter.All)
                    catBtn.AddToClassList("pd-inv-dropdown-trigger--active");

                string catIconPath = ResolveBagTypePillIconPath(curBagFilter, out string catFallbackIcon);
                var catIcon = CreateRibbonIcon(catIconPath, 15f, "inv_dropdown_category_icon", catFallbackIcon);
                if (catIcon != null)
                {
                    catIcon.style.marginRight = 5f;
                    catBtn.Add(catIcon);
                }

                var catLbl = new Label(FarmInventoryLocalization.GetBagCategoryShortLabel(curBagFilter, lang))
                {
                    name = "inv_dropdown_category_label",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) catLbl.userData = PreLocalizedText.Marker;
                catLbl.style.fontSize = 11f;
                catLbl.style.whiteSpace = WhiteSpace.NoWrap;
                catBtn.Add(catLbl);

                var catCountLbl = new Label(curBagCount.ToString())
                {
                    name = "inv_dropdown_category_count",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) catCountLbl.userData = PreLocalizedText.Marker;
                catCountLbl.AddToClassList("pd-inv-pill-count");
                catCountLbl.style.marginLeft = 5f;
                catBtn.Add(catCountLbl);

                var catChevron = CreateRibbonIcon("Textures/UI/Equipment/SetPanel/icon_set_arrow_down", 12f, "inv_dropdown_category_chevron");
                if (catChevron != null)
                {
                    catChevron.AddToClassList("pd-inv-dropdown-chevron");
                    catChevron.style.marginLeft = 5f;
                    catChevron.style.marginRight = 0f;
                    catBtn.Add(catChevron);
                }
                leftCluster.Add(catBtn);

                var cmpCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(_inventory, _unit);
                var curCmpFilter = _activeInventoryComparisonFilter;
                int curCmpCount = ResolveComparisonFilterCountAndVariant(cmpCounts, curCmpFilter, out string cmpVariant);
                string cmpShortLabel = ItemComparisonLocalization.GetComparisonFilterLabel(curCmpFilter, lang);
                string cmpLabelText = w >= 1120f
                    ? $"{ItemComparisonLocalization.GetComparisonBarTitle(lang)} {cmpShortLabel}"
                    : cmpShortLabel;

                VisualElement cmpAnchor = null;
                var cmpBtn = new Button(() => ToggleInventoryComparisonMenu(cmpAnchor))
                {
                    name = "btn_inv_dropdown_compare",
                    text = string.Empty,
                    tooltip = ItemComparisonLocalization.GetComparisonFilterTooltip(curCmpFilter, curCmpCount, lang)
                };
                cmpAnchor = cmpBtn;
                if (markPreLocalized) cmpBtn.userData = PreLocalizedText.Marker;
                cmpBtn.AddToClassList("pd-inv-dropdown-trigger");
                cmpBtn.AddToClassList($"pd-inv-dropdown-trigger--{cmpVariant}");
                if (curCmpFilter != InventoryComparisonFilter.All)
                    cmpBtn.AddToClassList($"pd-inv-dropdown-trigger--active-{cmpVariant}");

                var cmpIcon = CreateRibbonIcon(
                    ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(curCmpFilter),
                    14f,
                    "inv_dropdown_compare_icon");
                if (cmpIcon != null)
                {
                    cmpIcon.style.marginRight = 5f;
                    cmpBtn.Add(cmpIcon);
                }

                var cmpLbl = new Label(cmpLabelText)
                {
                    name = "inv_dropdown_compare_label",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) cmpLbl.userData = PreLocalizedText.Marker;
                cmpLbl.style.fontSize = 11f;
                cmpLbl.style.whiteSpace = WhiteSpace.NoWrap;
                cmpBtn.Add(cmpLbl);

                var cmpCountLbl = new Label(curCmpCount.ToString())
                {
                    name = "inv_dropdown_compare_count",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) cmpCountLbl.userData = PreLocalizedText.Marker;
                cmpCountLbl.AddToClassList("pd-inv-cmp-count");
                cmpCountLbl.style.marginLeft = 5f;
                cmpBtn.Add(cmpCountLbl);

                var cmpChevron = CreateRibbonIcon("Textures/UI/Equipment/SetPanel/icon_set_arrow_down", 12f, "inv_dropdown_compare_chevron");
                if (cmpChevron != null)
                {
                    cmpChevron.AddToClassList("pd-inv-dropdown-chevron");
                    cmpChevron.style.marginLeft = 5f;
                    cmpChevron.style.marginRight = 0f;
                    cmpBtn.Add(cmpChevron);
                }
                leftCluster.Add(cmpBtn);

                if (curBagFilter != InventoryItemTypeFilter.All || curCmpFilter != InventoryComparisonFilter.All)
                {
                    string clearText = GetInventoryClearFilterButtonLabel(lang);
                    var clearBtn = new Button(ClearAllInventoryFilters)
                    {
                        name = "btn_inv_clear_filters_inline",
                        text = string.Empty,
                        tooltip = clearText
                    };
                    if (markPreLocalized) clearBtn.userData = PreLocalizedText.Marker;
                    clearBtn.AddToClassList("pd-inv-clear-chip");

                    var clearIcon = CreateRibbonIcon("Textures/UI/AureaNexo/icon_aurea_close", 12f, "inv_clear_filters_icon");
                    if (clearIcon != null)
                    {
                        clearIcon.style.marginRight = 5f;
                        clearBtn.Add(clearIcon);
                    }

                    var clearLbl = new Label(clearText)
                    {
                        name = "inv_clear_filters_label",
                        pickingMode = PickingMode.Ignore
                    };
                    if (markPreLocalized) clearLbl.userData = PreLocalizedText.Marker;
                    clearLbl.style.fontSize = 10.5f;
                    clearLbl.style.whiteSpace = WhiteSpace.NoWrap;
                    clearBtn.Add(clearLbl);
                    leftCluster.Add(clearBtn);
                }
            }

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
                    : (w < 960f
                        ? weightText
                        : $"{FarmInventoryLocalization.GetBagStatusChipLabel(lang)} · {weightText}"));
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

            // ── 2. Sub-Abas da Fazenda (mantidas apenas quando FarmTab e renderizada diretamente) ──
            if (isFarmMode)
            {
                var subRibbon = new VisualElement { name = "inventory_subtabs_ribbon" };
                host.Add(subRibbon);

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

            return host;
        }

        public void CloseInventoryRibbonDropdownMenus()
        {
            if (_invRibbonDropdownMenu != null)
            {
                _invRibbonDropdownMenu.RemoveFromHierarchy();
                _invRibbonDropdownMenu = null;
            }
            if (_invRibbonDropdownBackdrop != null)
            {
                _invRibbonDropdownBackdrop.RemoveFromHierarchy();
                _invRibbonDropdownBackdrop = null;
            }
            _invRibbonDropdownKey = string.Empty;
        }

        private VisualElement OpenInventoryRibbonDropdown(
            string dropdownKey,
            string menuName,
            string titleText,
            float menuWidth,
            int rowCount,
            VisualElement anchor,
            bool markPreLocalized)
        {
            var backdrop = new VisualElement
            {
                name = "inventory_ribbon_dropdown_backdrop",
                pickingMode = PickingMode.Position
            };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0f;
            backdrop.style.top = 0f;
            backdrop.style.right = 0f;
            backdrop.style.bottom = 0f;
            backdrop.style.backgroundColor = Color.clear;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                evt.StopPropagation();
                CloseInventoryRibbonDropdownMenus();
            });

            var menu = new VisualElement { name = menuName };
            EnsureFarmInventoryStylesheet(menu);
            menu.AddToClassList("pd-inv-dropdown-popover");
            menu.style.position = Position.Absolute;
            menu.style.display = DisplayStyle.Flex;
            menu.style.width = menuWidth;
            menu.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

            var titleLbl = new Label(titleText)
            {
                name = $"{menuName}_title",
                pickingMode = PickingMode.Ignore
            };
            if (markPreLocalized) titleLbl.userData = PreLocalizedText.Marker;
            titleLbl.AddToClassList("pd-inv-dropdown-popover-title");
            menu.Add(titleLbl);

            _invRibbonDropdownBackdrop = backdrop;
            _invRibbonDropdownMenu = menu;
            _invRibbonDropdownKey = dropdownKey;
            _overlay.Add(backdrop);
            _overlay.Add(menu);
            backdrop.BringToFront();
            menu.BringToFront();

            float overlayW = _overlay.layout.width > 10f ? _overlay.layout.width : 1920f;
            float overlayH = _overlay.layout.height > 10f ? _overlay.layout.height : 1080f;
            float approxH = 40f + rowCount * 33f;
            float left = 18f;
            float top = 60f;
            if (anchor != null && anchor.worldBound.width > 1f)
            {
                Vector2 localAnchor = _overlay.WorldToLocal(new Vector2(anchor.worldBound.xMin, anchor.worldBound.yMax));
                left = localAnchor.x;
                top = localAnchor.y + 4f;
            }
            left = Mathf.Clamp(left, 12f, Mathf.Max(12f, overlayW - menuWidth - 12f));
            top = Mathf.Clamp(top, 12f, Mathf.Max(12f, overlayH - approxH - 12f));
            menu.style.left = left;
            menu.style.top = top;

            return menu;
        }

        private static void PopulateDropdownOptionRow(
            Button rowBtn,
            string iconPath,
            string iconFallback,
            string iconName,
            float iconSize,
            string labelText,
            int count,
            string countName,
            bool selected,
            string checkIconName,
            bool markPreLocalized,
            bool isLast)
        {
            if (markPreLocalized) rowBtn.userData = PreLocalizedText.Marker;
            rowBtn.AddToClassList("pd-inv-dropdown-opt");
            rowBtn.style.marginBottom = isLast ? 0f : 3f;

            var rowLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            rowLeft.style.flexDirection = FlexDirection.Row;
            rowLeft.style.alignItems = Align.Center;
            rowLeft.style.flexGrow = 1;
            rowLeft.style.flexShrink = 1;
            rowLeft.style.minWidth = 0;

            var icon = CreateRibbonIcon(iconPath, iconSize, iconName, iconFallback);
            if (icon != null)
            {
                icon.style.marginRight = 6f;
                rowLeft.Add(icon);
            }

            var lbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
            if (markPreLocalized) lbl.userData = PreLocalizedText.Marker;
            lbl.AddToClassList("pd-inv-dropdown-opt-label");
            rowLeft.Add(lbl);
            rowBtn.Add(rowLeft);

            var rowRight = new VisualElement { pickingMode = PickingMode.Ignore };
            rowRight.style.flexDirection = FlexDirection.Row;
            rowRight.style.alignItems = Align.Center;
            rowRight.style.flexShrink = 0;

            var countLbl = new Label(count.ToString())
            {
                name = countName,
                pickingMode = PickingMode.Ignore
            };
            if (markPreLocalized) countLbl.userData = PreLocalizedText.Marker;
            countLbl.AddToClassList("pd-inv-dropdown-opt-count");
            rowRight.Add(countLbl);

            if (selected)
            {
                var checkIcon = CreateRibbonIcon("Textures/UI/AureaNexo/icon_aurea_check", 13f, checkIconName);
                if (checkIcon != null)
                {
                    checkIcon.AddToClassList("pd-inv-dropdown-check");
                    checkIcon.style.marginLeft = 6f;
                    checkIcon.style.marginRight = 0f;
                    rowRight.Add(checkIcon);
                }
            }

            rowBtn.Add(rowRight);
        }

        public void ToggleInventoryBagCategoryMenu(VisualElement anchor)
        {
            const string key = "bag_category";
            if (_invRibbonDropdownMenu != null && string.Equals(_invRibbonDropdownKey, key, StringComparison.Ordinal))
            {
                CloseInventoryRibbonDropdownMenus();
                return;
            }
            if (_overlay == null) return;

            CloseInventoryRibbonDropdownMenus();
            CloseInventoryTypeFilterMenu();
            CloseItemContextMenu();
            HideHoverComparisonTooltip(force: true);

            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            var curBagFilter = GameSettingsManager.InventoryTypeFilter;
            if (curBagFilter == InventoryItemTypeFilter.Farming)
                curBagFilter = InventoryItemTypeFilter.All;

            var bagFilters = InventorySortFilterLocalization.BagTypeFilters;
            var menu = OpenInventoryRibbonDropdown(
                key,
                "inventory_bag_category_menu",
                InventorySortFilterLocalization.GetTypeFilterDropdownTitle(lang),
                258f,
                bagFilters.Count,
                anchor,
                markPreLocalized);

            for (int i = 0; i < bagFilters.Count; i++)
            {
                var f = bagFilters[i];
                bool selected = f == curBagFilter;
                int count = CountNonFarmBagPlacements(_inventory, f);
                string labelText = InventorySortFilterLocalization.GetTypeFilterLabel(f, lang);

                var rowBtn = new Button(() =>
                {
                    CloseInventoryRibbonDropdownMenus();
                    SelectInventoryTypeFilter(f);
                })
                {
                    name = $"btn_inv_subtab_bag_{f}",
                    text = string.Empty,
                    tooltip = $"{labelText} ({count})"
                };

                string iconPath = ResolveBagTypePillIconPath(f, out string fallbackIcon);
                PopulateDropdownOptionRow(
                    rowBtn,
                    iconPath,
                    fallbackIcon,
                    $"inv_subtab_bag_icon_{f}",
                    16f,
                    labelText,
                    count,
                    $"inv_subtab_bag_count_{f}",
                    selected,
                    $"inv_subtab_bag_check_{f}",
                    markPreLocalized,
                    i == bagFilters.Count - 1);

                if (selected)
                    rowBtn.AddToClassList("pd-inv-dropdown-opt--active");
                else if (count == 0 && f != InventoryItemTypeFilter.All)
                    rowBtn.AddToClassList("pd-inv-dropdown-opt--empty");

                menu.Add(rowBtn);
            }
        }

        public void ToggleInventoryComparisonMenu(VisualElement anchor)
        {
            const string key = "bag_compare";
            if (_invRibbonDropdownMenu != null && string.Equals(_invRibbonDropdownKey, key, StringComparison.Ordinal))
            {
                CloseInventoryRibbonDropdownMenus();
                return;
            }
            if (_overlay == null) return;

            CloseInventoryRibbonDropdownMenus();
            CloseInventoryTypeFilterMenu();
            CloseItemContextMenu();
            HideHoverComparisonTooltip(force: true);

            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            var cmpCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(_inventory, _unit);
            var curCmpFilter = _activeInventoryComparisonFilter;

            var menu = OpenInventoryRibbonDropdown(
                key,
                "inventory_comparison_filter_menu",
                ItemComparisonLocalization.GetComparisonBarTitle(lang),
                244f,
                BagComparisonFilters.Length,
                anchor,
                markPreLocalized);

            for (int i = 0; i < BagComparisonFilters.Length; i++)
            {
                var f = BagComparisonFilters[i];
                bool selected = f == curCmpFilter;
                int count = ResolveComparisonFilterCountAndVariant(cmpCounts, f, out string variantSuffix);
                string labelText = ItemComparisonLocalization.GetComparisonFilterLabel(f, lang);

                var rowBtn = new Button(() =>
                {
                    CloseInventoryRibbonDropdownMenus();
                    SelectInventoryComparisonFilter(f);
                })
                {
                    name = $"btn_inv_cmp_filter_{f}",
                    text = string.Empty,
                    tooltip = ItemComparisonLocalization.GetComparisonFilterTooltip(f, count, lang)
                };

                PopulateDropdownOptionRow(
                    rowBtn,
                    ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(f),
                    null,
                    $"inv_cmp_filter_icon_{f}",
                    15f,
                    labelText,
                    count,
                    $"inv_cmp_filter_count_{f}",
                    selected,
                    $"inv_cmp_filter_check_{f}",
                    markPreLocalized,
                    i == BagComparisonFilters.Length - 1);

                rowBtn.AddToClassList($"pd-inv-dropdown-opt--{variantSuffix}");
                if (selected)
                    rowBtn.AddToClassList("pd-inv-dropdown-opt--active");
                else if (count == 0 && f != InventoryComparisonFilter.All)
                    rowBtn.AddToClassList("pd-inv-dropdown-opt--empty");

                menu.Add(rowBtn);
            }
        }

        public void ClearAllInventoryFilters()
        {
            GameSettingsManager.SetInventoryTypeFilter(InventoryItemTypeFilter.All);
            PruneBatchSelectionToTypeFilter(InventoryItemTypeFilter.All);
            DisarmBatchDeleteConfirm();
            _activeInventoryComparisonFilter = InventoryComparisonFilter.All;
            CloseInventoryTypeFilterMenu();
            CloseInventoryRibbonDropdownMenus();
            UpdateInventoryTypeFilterButtonLabel();
            HideHoverComparisonTooltip(force: true);
            if (IsOpen && _activeTab == CharacterModalTab.Inventory)
                RefreshActiveTabContent();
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
