using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class SplitCharacterModalPanel
    {
        private VisualElement _partyRosterBar;
        private VisualElement _partyRosterChipsHost;
        private Label _partyRosterSummaryLabel;
        private Button _partyActiveToggleBtn;
        private Button _autoLevelUpOpenBtn;
        private VisualElement _autoLevelUpModalBackdrop;

        public bool IsAutoLevelUpModalOpen =>
            _autoLevelUpModalBackdrop != null && _autoLevelUpModalBackdrop.style.display == DisplayStyle.Flex;

        // =========================================================================
        // 1. FAIXA DE SELEÇÃO DO GRUPO (ATÉ 5 ATIVOS + VÁRIOS EM RESERVA) + AUTO EVOLUÇÃO
        // =========================================================================
        private VisualElement BuildPartyRosterSwitcherBar()
        {
            _partyRosterBar = new VisualElement { name = "party_roster_switcher_bar" };
            _partyRosterBar.style.flexDirection = FlexDirection.Row;
            _partyRosterBar.style.alignItems = Align.Center;
            _partyRosterBar.style.justifyContent = Justify.SpaceBetween;
            _partyRosterBar.style.flexShrink = 0;
            _partyRosterBar.style.minHeight = 36;
            _partyRosterBar.style.marginBottom = 8;
            _partyRosterBar.style.paddingLeft = 10;
            _partyRosterBar.style.paddingRight = 10;
            _partyRosterBar.style.paddingTop = 4;
            _partyRosterBar.style.paddingBottom = 4;
            _partyRosterBar.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.88f);
            SetBorderWidth(_partyRosterBar.style, 1f);
            SetBorderColor(_partyRosterBar.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.34f));
            SetBorderRadius(_partyRosterBar.style, 8f);

            var leftGroup = new VisualElement();
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.alignItems = Align.Center;
            leftGroup.style.flexGrow = 1;
            leftGroup.style.flexShrink = 1;
            leftGroup.style.minWidth = 0;

            _partyRosterSummaryLabel = new Label("GRUPO (1/5 ATIVOS)") { name = "party_roster_summary_label" };
            _partyRosterSummaryLabel.style.fontSize = 11f;
            _partyRosterSummaryLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _partyRosterSummaryLabel.style.color = CosmicTheme.Cyan;
            _partyRosterSummaryLabel.style.marginRight = 8;
            _partyRosterSummaryLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _partyRosterSummaryLabel.style.flexShrink = 0;
            leftGroup.Add(_partyRosterSummaryLabel);

            var chipsScroll = new ScrollView(ScrollViewMode.Horizontal) { name = "party_roster_chips_scroll" };
            chipsScroll.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            chipsScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            chipsScroll.style.flexGrow = 1;
            chipsScroll.style.flexShrink = 1;
            chipsScroll.style.minWidth = 0;

            _partyRosterChipsHost = new VisualElement { name = "party_roster_chips_host" };
            _partyRosterChipsHost.style.flexDirection = FlexDirection.Row;
            _partyRosterChipsHost.style.alignItems = Align.Center;
            chipsScroll.Add(_partyRosterChipsHost);
            leftGroup.Add(chipsScroll);

            var rightGroup = new VisualElement();
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;
            rightGroup.style.flexShrink = 0;
            rightGroup.style.marginLeft = 8;

            _partyActiveToggleBtn = new Button(() => ToggleSelectedUnitActiveInParty())
            {
                name = "btn_party_toggle_active",
                text = "COLOCAR EM RESERVA"
            };
            PDDesignSystem.ApplyButtonStyle(_partyActiveToggleBtn, PDButtonStyle.Neutral, height: 28f);
            _partyActiveToggleBtn.style.fontSize = 10.5f;
            _partyActiveToggleBtn.style.paddingLeft = 10;
            _partyActiveToggleBtn.style.paddingRight = 10;
            _partyActiveToggleBtn.style.marginRight = 8;
            _partyActiveToggleBtn.style.display = DisplayStyle.None;
            rightGroup.Add(_partyActiveToggleBtn);

            // Ordenar o inventário por tier/raridade ou tipo+tier (só visível na aba Inventário)
            _inventorySortBtn = new Button(CycleInventorySortMode) { name = "btn_inventory_sort_tier" };
            PDDesignSystem.ApplyButtonStyle(_inventorySortBtn, PDButtonStyle.Sapphire, height: 28f);
            _inventorySortBtn.style.fontSize = 11f;
            _inventorySortBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inventorySortBtn.style.paddingLeft = 10;
            _inventorySortBtn.style.paddingRight = 10;
            _inventorySortBtn.style.marginRight = 6;
            _inventorySortBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _inventorySortBtn.style.display = DisplayStyle.None;
            UpdateInventorySortButtonLabel();
            rightGroup.Add(_inventorySortBtn);

            // Filtrar / destacar itens por tipo (Equip., Poções, Comida, Bebidas, Gemas, Minérios, Drops, Nave, Cultivo)
            _inventoryTypeFilterBtn = new Button(ToggleInventoryTypeFilterMenu) { name = "btn_inventory_filter_type" };
            PDDesignSystem.ApplyButtonStyle(_inventoryTypeFilterBtn, PDButtonStyle.Neutral, height: 28f);
            _inventoryTypeFilterBtn.style.fontSize = 11f;
            _inventoryTypeFilterBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inventoryTypeFilterBtn.style.paddingLeft = 10;
            _inventoryTypeFilterBtn.style.paddingRight = 10;
            _inventoryTypeFilterBtn.style.marginRight = 8;
            _inventoryTypeFilterBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _inventoryTypeFilterBtn.style.display = DisplayStyle.None;
            UpdateInventoryTypeFilterButtonLabel();
            rightGroup.Add(_inventoryTypeFilterBtn);

            // Alternar modo de seleção múltipla por checkbox (exclusão em lote e uso de múltiplas poções na aba Inventário)
            _inventoryMultiSelectBtn = new Button(ToggleInventoryMultiSelectMode) { name = "btn_inventory_multi_select" };
            _inventoryMultiSelectBtn.style.display = DisplayStyle.None;
            _inventoryMultiSelectBtnStyledActive = null;
            UpdateInventoryMultiSelectButtonVisual();
            rightGroup.Add(_inventoryMultiSelectBtn);

            _autoLevelUpOpenBtn = new Button(() => OpenAutoLevelUpDestinyModal())
            {
                name = "btn_open_auto_levelup_modal",
                text = "AUTO EVOLUÇÃO: MANUAL"
            };
            PDDesignSystem.ApplyButtonStyle(_autoLevelUpOpenBtn, PDButtonStyle.Gold, height: 28f);
            _autoLevelUpOpenBtn.style.fontSize = 10.5f;
            _autoLevelUpOpenBtn.style.paddingLeft = 10;
            _autoLevelUpOpenBtn.style.paddingRight = 10;
            _autoLevelUpOpenBtn.tooltip = "Configurar evolução automática deste personagem (1º Agressivo, 2º Equilibrado ou 3º Defensivo).";
            rightGroup.Add(_autoLevelUpOpenBtn);

            _partyRosterBar.Add(leftGroup);
            _partyRosterBar.Add(rightGroup);
            return _partyRosterBar;
        }

        private Button _inventorySortBtn;
        private Button _inventoryTypeFilterBtn;
        private Button _inventoryMultiSelectBtn;
        private bool? _inventoryMultiSelectBtnStyledActive;
        private VisualElement _inventoryTypeFilterMenu;
        private bool _inventorySortAppliedThisOpen;

        public Button InventorySortButton => _inventorySortBtn;
        public Button InventoryTypeFilterButton => _inventoryTypeFilterBtn;
        public Button InventoryMultiSelectButton => _inventoryMultiSelectBtn;
        public VisualElement InventoryTypeFilterMenu => _inventoryTypeFilterMenu;
        public bool IsInventoryTypeFilterMenuOpen =>
            _inventoryTypeFilterMenu != null && _inventoryTypeFilterMenu.style.display == DisplayStyle.Flex;

        public static string InventorySortLabel(InventorySortMode mode)
            => InventorySortFilterLocalization.GetSortButtonLabel(mode, GameSettingsManager.CurrentLanguage);

        public static string InventorySortLabel(InventorySortMode mode, GameLanguage lang)
            => InventorySortFilterLocalization.GetSortButtonLabel(mode, lang);

        private void UpdateInventorySortButtonLabel()
        {
            if (_inventorySortBtn == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            var mode = GameSettingsManager.InventorySort;
            _inventorySortBtn.text = InventorySortFilterLocalization.GetSortButtonLabel(mode, lang);
            _inventorySortBtn.tooltip = InventorySortFilterLocalization.GetSortTooltip(lang);
        }

        private void UpdateInventoryTypeFilterButtonLabel()
        {
            if (_inventoryTypeFilterBtn == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            var filter = GameSettingsManager.InventoryTypeFilter;
            if (filter == InventoryItemTypeFilter.Farming)
                filter = InventoryItemTypeFilter.All;
            _inventoryTypeFilterBtn.text = "▼ " + InventorySortFilterLocalization.GetTypeFilterButtonLabel(filter, lang);
            _inventoryTypeFilterBtn.tooltip = InventorySortFilterLocalization.GetTypeFilterTooltip(lang);

            bool active = filter != InventoryItemTypeFilter.All;
            PDDesignSystem.ApplyButtonStyle(_inventoryTypeFilterBtn, active ? PDButtonStyle.Sapphire : PDButtonStyle.Neutral, height: 28f);
            _inventoryTypeFilterBtn.style.fontSize = 11f;
            _inventoryTypeFilterBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inventoryTypeFilterBtn.style.paddingLeft = 10;
            _inventoryTypeFilterBtn.style.paddingRight = 10;
            _inventoryTypeFilterBtn.style.marginRight = 8;
            _inventoryTypeFilterBtn.style.whiteSpace = WhiteSpace.NoWrap;
            if (active)
            {
                SetBorderWidth(_inventoryTypeFilterBtn.style, 1.6f);
                SetBorderColor(_inventoryTypeFilterBtn.style, CosmicTheme.Cyan);
            }
        }

        /// <summary>Alterna Manual → Tier ↓ → Tier ↑ → Tipo+Tier ↓ → Tipo+Tier ↑ → Manual, aplica e persiste a escolha.</summary>
        public void CycleInventorySortMode()
        {
            CloseInventoryTypeFilterMenu();
            DisarmBatchDeleteConfirm();
            var cur = GameSettingsManager.InventorySort;
            var next = cur == InventorySortMode.Manual ? InventorySortMode.TierDescending
                : cur == InventorySortMode.TierDescending ? InventorySortMode.TierAscending
                : cur == InventorySortMode.TierAscending ? InventorySortMode.TypeThenTierDesc
                : cur == InventorySortMode.TypeThenTierDesc ? InventorySortMode.TypeThenTierAsc
                : InventorySortMode.Manual;
            GameSettingsManager.SetInventorySortMode(next);
            UpdateInventorySortButtonLabel();
            if (next != InventorySortMode.Manual && _inventory != null)
                ApplyInventorySort(next);
            _inventorySortAppliedThisOpen = true;
            if (IsOpen && _activeTab == CharacterModalTab.Inventory) RefreshActiveTabContent();
        }

        /// <summary>Seleciona diretamente um filtro de tipo de item na mochila e atualiza a visualização.</summary>
        public void SelectInventoryTypeFilter(InventoryItemTypeFilter filter)
        {
            if (filter == InventoryItemTypeFilter.Farming)
                filter = InventoryItemTypeFilter.All;
            GameSettingsManager.SetInventoryTypeFilter(filter);
            PruneBatchSelectionToTypeFilter(filter);
            DisarmBatchDeleteConfirm();
            CloseInventoryTypeFilterMenu();
            UpdateInventoryTypeFilterButtonLabel();
            if (IsOpen && _activeTab == CharacterModalTab.Inventory) RefreshActiveTabContent();
        }

        private void PruneBatchSelectionToTypeFilter(InventoryItemTypeFilter filter)
        {
            if (_selectedBatchPlacementIds.Count == 0) return;
            if (_inventory == null || _inventory.GridPlacements == null)
            {
                _selectedBatchPlacementIds.Clear();
                return;
            }
            if (filter == InventoryItemTypeFilter.All) return;

            var visibleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _inventory.GridPlacements.Count; i++)
            {
                var p = _inventory.GridPlacements[i];
                if (p == null || string.IsNullOrEmpty(p.PlacementId) || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0)
                    continue;
                if (InventorySystem.IsFarmItem(p.ItemId)
                    || InventorySystem.IsHistoricalItem(p.ItemId)
                    || InventorySystem.IsPetItem(p.ItemId))
                    continue;
                if (InventorySystem.MatchesTypeFilter(p.ItemId, filter))
                    visibleIds.Add(p.PlacementId);
            }
            _selectedBatchPlacementIds.RemoveWhere(id => string.IsNullOrWhiteSpace(id) || !visibleIds.Contains(id));
        }

        /// <summary>Alterna rapidamente para o próximo filtro de tipo de item na Mochila.</summary>
        public void CycleInventoryTypeFilter()
        {
            var all = InventorySortFilterLocalization.BagTypeFilters;
            var cur = GameSettingsManager.InventoryTypeFilter;
            int idx = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == cur) { idx = i; break; }
            }
            var next = all[(idx + 1) % all.Count];
            SelectInventoryTypeFilter(next);
        }

        /// <summary>Fecha o menu suspenso de filtro por tipo caso esteja aberto.</summary>
        public void CloseInventoryTypeFilterMenu()
        {
            if (_inventoryTypeFilterMenu != null)
            {
                _inventoryTypeFilterMenu.RemoveFromHierarchy();
                _inventoryTypeFilterMenu = null;
            }
        }

        /// <summary>Abre ou fecha o menu suspenso de filtro por tipo, ancorado logo abaixo do botão.</summary>
        public void ToggleInventoryTypeFilterMenu()
        {
            if (IsInventoryTypeFilterMenuOpen)
            {
                CloseInventoryTypeFilterMenu();
                return;
            }
            if (_overlay == null) return;
            CloseItemContextMenu();
            CloseInventoryRibbonDropdownMenus();
            HideHoverComparisonTooltip();

            var lang = GameSettingsManager.CurrentLanguage;
            var curFilter = GameSettingsManager.InventoryTypeFilter;
            if (curFilter == InventoryItemTypeFilter.Farming)
                curFilter = InventoryItemTypeFilter.All;

            var menu = new VisualElement { name = "inventory_type_filter_menu" };
            menu.style.position = Position.Absolute;
            menu.style.display = DisplayStyle.Flex;
            menu.style.width = 248f;
            menu.style.paddingLeft = 8;
            menu.style.paddingRight = 8;
            menu.style.paddingTop = 8;
            menu.style.paddingBottom = 8;
            menu.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.98f);
            SetBorderWidth(menu.style, 1.5f);
            SetBorderColor(menu.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.72f));
            SetBorderRadius(menu.style, 8f);

            var titleLbl = new Label(InventorySortFilterLocalization.GetTypeFilterDropdownTitle(lang))
            {
                name = "inventory_type_filter_menu_title",
                pickingMode = PickingMode.Ignore
            };
            titleLbl.style.fontSize = 10f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = CosmicTheme.Gold;
            titleLbl.style.marginBottom = 6;
            titleLbl.style.paddingLeft = 4;
            menu.Add(titleLbl);

            var filters = InventorySortFilterLocalization.BagTypeFilters;
            for (int i = 0; i < filters.Count; i++)
            {
                var f = filters[i];
                bool selected = f == curFilter;
                int count = CountNonFarmBagPlacements(_inventory, f);
                string labelText = InventorySortFilterLocalization.GetTypeFilterLabel(f, lang);
                var rowBtn = new Button(() => SelectInventoryTypeFilter(f))
                {
                    name = $"btn_inventory_filter_opt_{f}",
                    text = string.Empty
                };
                rowBtn.style.flexDirection = FlexDirection.Row;
                rowBtn.style.alignItems = Align.Center;
                rowBtn.style.justifyContent = Justify.SpaceBetween;
                rowBtn.style.height = 28;
                rowBtn.style.marginBottom = i == filters.Count - 1 ? 0 : 3;
                rowBtn.style.paddingLeft = 10;
                rowBtn.style.paddingRight = 10;
                rowBtn.style.backgroundColor = selected
                    ? new Color(0.09f, 0.24f, 0.40f, 0.98f)
                    : (count > 0 ? new Color(0.030f, 0.030f, 0.030f, 0.92f) : new Color(0.016f, 0.016f, 0.016f, 0.65f));
                SetBorderWidth(rowBtn.style, selected ? 1.5f : 1f);
                SetBorderColor(rowBtn.style, selected
                    ? CosmicTheme.Cyan
                    : CosmicTheme.WithAlpha(count > 0 ? CosmicTheme.Cyan : CosmicTheme.TextMuted, count > 0 ? 0.30f : 0.18f));
                SetBorderRadius(rowBtn.style, 5f);

                var nameLbl = new Label(selected ? "✓ " + labelText : labelText) { pickingMode = PickingMode.Ignore };
                nameLbl.style.fontSize = 11f;
                nameLbl.style.unityFontStyleAndWeight = selected || count > 0 ? FontStyle.Bold : FontStyle.Normal;
                nameLbl.style.color = selected ? CosmicTheme.Gold : (count > 0 ? CosmicTheme.TextTitle : CosmicTheme.TextMuted);
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;

                var countLbl = new Label(count.ToString()) { pickingMode = PickingMode.Ignore };
                countLbl.style.fontSize = 10.5f;
                countLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                countLbl.style.color = selected ? CosmicTheme.Cyan : (count > 0 ? CosmicTheme.Gold : CosmicTheme.TextMuted);
                countLbl.style.whiteSpace = WhiteSpace.NoWrap;

                rowBtn.Add(nameLbl);
                rowBtn.Add(countLbl);
                menu.Add(rowBtn);
            }

            _inventoryTypeFilterMenu = menu;
            _overlay.Add(menu);
            menu.BringToFront();

            // Posiciona logo abaixo do botão, com clamp seguro dentro dos limites do overlay
            float overlayW = _overlay.layout.width > 10f ? _overlay.layout.width : 1920f;
            float overlayH = _overlay.layout.height > 10f ? _overlay.layout.height : 1080f;
            float menuW = 248f;
            float approxH = 38f + filters.Count * 31f;

            float left = overlayW - menuW - 24f;
            float top = 112f;
            if (_inventoryTypeFilterBtn != null && _inventoryTypeFilterBtn.worldBound.width > 1f)
            {
                Vector2 localBtn = _overlay.WorldToLocal(new Vector2(_inventoryTypeFilterBtn.worldBound.xMin, _inventoryTypeFilterBtn.worldBound.yMax));
                left = localBtn.x;
                top = localBtn.y + 4f;
            }
            left = Mathf.Clamp(left, 14f, Mathf.Max(14f, overlayW - menuW - 14f));
            top = Mathf.Clamp(top, 14f, Mathf.Max(14f, overlayH - approxH - 14f));
            menu.style.left = left;
            menu.style.top = top;
        }

        private void ApplyInventorySort(InventorySortMode mode)
        {
            if (_inventory == null || mode == InventorySortMode.Manual) return;
            _inventory.SortByMode(mode);
        }

        internal void RefreshInventoryMultiSelectToggleVisual() => UpdateInventoryMultiSelectButtonVisual();

        private void UpdateInventoryMultiSelectButtonVisual()
        {
            if (_inventoryMultiSelectBtn == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            bool active = _inventoryMultiSelectMode;
            _inventoryMultiSelectBtn.text = InventorySortFilterLocalization.GetMultiSelectToggleLabel(active, lang);
            _inventoryMultiSelectBtn.tooltip = InventorySortFilterLocalization.GetMultiSelectTooltip(lang);

            if (_inventoryMultiSelectBtnStyledActive != active)
            {
                _inventoryMultiSelectBtnStyledActive = active;
                _inventoryMultiSelectBtn.RemoveFromClassList(active ? "pd-btn-neutral" : "pd-btn-sapphire");
                PDDesignSystem.ApplyButtonStyle(_inventoryMultiSelectBtn, active ? PDButtonStyle.Sapphire : PDButtonStyle.Neutral, height: 28f);
                _inventoryMultiSelectBtn.style.fontSize = 11f;
                _inventoryMultiSelectBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                _inventoryMultiSelectBtn.style.paddingLeft = 10;
                _inventoryMultiSelectBtn.style.paddingRight = 10;
                _inventoryMultiSelectBtn.style.marginRight = 8;
                _inventoryMultiSelectBtn.style.whiteSpace = WhiteSpace.NoWrap;
            }
            if (active)
            {
                SetBorderWidth(_inventoryMultiSelectBtn.style, 1.6f);
                SetBorderColor(_inventoryMultiSelectBtn.style, CosmicTheme.Gold);
            }
        }

        /// <summary>Mostra os botões de ordenação, filtro por tipo e seleção múltipla só na aba Inventário (compartimento Mochila) e reaplica a ordenação salva uma vez por abertura.</summary>
        private void SyncInventorySortForActiveTab()
        {
            bool showInvControls = _activeTab == CharacterModalTab.Inventory
                && _activeInventoryCompartment == InventoryCompartment.Bag;
            if (_inventorySortBtn != null)
                _inventorySortBtn.style.display = showInvControls ? DisplayStyle.Flex : DisplayStyle.None;
            if (_inventoryTypeFilterBtn != null)
                _inventoryTypeFilterBtn.style.display = showInvControls ? DisplayStyle.Flex : DisplayStyle.None;
            if (_inventoryMultiSelectBtn != null)
                _inventoryMultiSelectBtn.style.display = showInvControls ? DisplayStyle.Flex : DisplayStyle.None;
            if (!showInvControls)
            {
                CloseInventoryTypeFilterMenu();
                return;
            }
            if (GameSettingsManager.InventoryTypeFilter == InventoryItemTypeFilter.Farming)
                GameSettingsManager.SetInventoryTypeFilter(InventoryItemTypeFilter.All);
            UpdateInventorySortButtonLabel();
            UpdateInventoryTypeFilterButtonLabel();
            UpdateInventoryMultiSelectButtonVisual();
            if (!_inventorySortAppliedThisOpen)
            {
                _inventorySortAppliedThisOpen = true;
                ApplyInventorySort(GameSettingsManager.InventorySort);
            }
        }

        private void RefreshPartyRosterSwitcherBar()
        {
            if (_partyRosterChipsHost == null) return;

            var session = ResolveSession();
            session?.SyncStoryPartySquadForChapter01();
            var roster = session != null ? session.GetAllRosterUnits() : null;
            if (roster == null || roster.Count == 0)
            {
                roster = new List<CombatUnitState>();
                if (_unit != null) roster.Add(_unit);
            }

            if (_unit != null && !roster.Contains(_unit))
            {
                if (string.Equals(_unit.UnitId, "hero_aria", StringComparison.OrdinalIgnoreCase) && roster.Count > 0)
                {
                    _unit = roster.Find(u => u != null && string.Equals(u.UnitId, "party_valerius", StringComparison.OrdinalIgnoreCase)) ?? roster[0];
                    SyncHeroStageToCurrentUnit();
                }
                else
                {
                    roster.Insert(0, _unit);
                }
            }

            int activeCount = session != null ? session.PlayerSquad.Count : (roster.Count > 0 ? 1 : 0);
            int reserveCount = session != null ? session.ReserveSquad.Count : 0;

            if (_partyRosterSummaryLabel != null)
            {
                _partyRosterSummaryLabel.text = reserveCount > 0
                    ? $"GRUPO ({activeCount}/{GameSession.MaxActivePartySize} ATIVOS · {reserveCount} RESERVA)"
                    : $"GRUPO ({activeCount}/{GameSession.MaxActivePartySize} ATIVOS)";
            }

            _partyRosterChipsHost.Clear();
            CombatUnitState leader = session != null && session.PlayerSquad.Count > 0
                ? session.PlayerSquad[0]
                : (roster.Count > 0 ? roster[0] : null);

            for (int i = 0; i < roster.Count; i++)
            {
                var u = roster[i];
                if (u == null) continue;
                bool isSelected = ReferenceEquals(u, _unit) || (!string.IsNullOrEmpty(u.UnitId) && _unit != null && u.UnitId == _unit.UnitId);
                bool isActive = session == null || session.IsUnitActiveInParty(u.UnitId);
                bool isLeader = ReferenceEquals(u, leader);

                string prefix = isLeader ? "★ " : (isActive ? "● " : "○ ");
                string statusTag = isActive ? "" : " [RESERVA]";
                string seasonalTag = u.IsSeasonalEventMember ? " [EVENTO]" : "";
                string pendingBadge = u.UnspentAttributePoints > 0 ? $" (+{u.UnspentAttributePoints})" : "";
                string autoIcon = u.AutoLevelUpEnabled ? " [AUTO]" : "";

                var capturedUnit = u;
                // Corrige eventual typo legado "Koor" -> "Korr" (Valerius Korr) nas abas de heróis
                string displayName = string.Equals(u.Name, "Koor", StringComparison.OrdinalIgnoreCase)
                    ? "Korr"
                    : (u.Name != null && u.Name.Contains("Valerius Koor") ? u.Name.Replace("Valerius Koor", "Valerius Korr") : u.Name);
                var chipBtn = new Button(() => SelectRosterUnit(capturedUnit))
                {
                    name = $"party_roster_chip_{u.UnitId}",
                    text = $"{prefix}{displayName} · Nv.{u.Level}{seasonalTag}{statusTag}{pendingBadge}{autoIcon}"
                };
                chipBtn.style.height = 28;
                chipBtn.style.paddingTop = 0;
                chipBtn.style.paddingBottom = 0;
                chipBtn.style.paddingLeft = 10;
                chipBtn.style.paddingRight = 10;
                chipBtn.style.marginRight = 6;
                chipBtn.style.fontSize = 11f;
                chipBtn.style.unityFontStyleAndWeight = isSelected ? FontStyle.Bold : FontStyle.Normal;
                chipBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                chipBtn.style.alignItems = Align.Center;
                chipBtn.style.justifyContent = Justify.Center;
                chipBtn.style.whiteSpace = WhiteSpace.NoWrap;
                chipBtn.style.flexShrink = 0;
                SetBorderWidth(chipBtn.style, isSelected ? 1.6f : 1f);
                SetBorderRadius(chipBtn.style, 6f);

                if (isSelected)
                {
                    chipBtn.style.backgroundColor = isActive
                        ? new Color(0.11f, 0.24f, 0.38f, 0.98f)
                        : new Color(0.22f, 0.16f, 0.34f, 0.98f);
                    SetBorderColor(chipBtn.style, isActive ? CosmicTheme.Gold : CosmicTheme.Violet);
                    chipBtn.style.color = CosmicTheme.Gold;
                }
                else if (isActive)
                {
                    chipBtn.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 0.90f);
                    SetBorderColor(chipBtn.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.55f));
                    chipBtn.style.color = CosmicTheme.TextTitle;
                }
                else
                {
                    chipBtn.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.78f);
                    SetBorderColor(chipBtn.style, new Color(0.45f, 0.42f, 0.62f, 0.48f));
                    chipBtn.style.color = CosmicTheme.TextMuted;
                }

                chipBtn.tooltip = isActive
                    ? $"Editar {u.Name} (Ativo no grupo · clique para equipar, evoluir atributos e habilidades)"
                    : $"Editar {u.Name} (Em Reserva · clique para editar tudo ou ativar no grupo)";
                _partyRosterChipsHost.Add(chipBtn);
            }

            // Botão Ativar no Grupo / Colocar em Reserva (somente para aliados, líder fica sempre ativo)
            if (_partyActiveToggleBtn != null)
            {
                bool showToggle = session != null && _unit != null && !ReferenceEquals(_unit, leader);
                _partyActiveToggleBtn.style.display = showToggle ? DisplayStyle.Flex : DisplayStyle.None;
                if (showToggle)
                {
                    bool selectedIsActive = session.IsUnitActiveInParty(_unit.UnitId);
                    float remCd = 0f;
                    bool lockedByCooldown = selectedIsActive && _unit.GetLongestActiveCooldown(out _, out remCd);
                    if (lockedByCooldown)
                    {
                        string cdStr = CombatUnitState.FormatCooldownDuration(remCd);
                        _partyActiveToggleBtn.text = $"EM RECARGA ({cdStr})";
                        _partyActiveToggleBtn.tooltip = $"Não é possível retirar do grupo enquanto houver magia em recarga ({cdStr}).";
                    }
                    else
                    {
                        _partyActiveToggleBtn.text = selectedIsActive ? "COLOCAR EM RESERVA" : "ATIVAR NO GRUPO";
                        _partyActiveToggleBtn.tooltip = selectedIsActive
                            ? "Move este personagem para a reserva (OFF)."
                            : "Ativa este personagem na party.";
                    }
                    PDDesignSystem.ApplyButtonStyle(
                        _partyActiveToggleBtn,
                        selectedIsActive ? PDButtonStyle.Neutral : PDButtonStyle.Sapphire,
                        height: 28f);
                    _partyActiveToggleBtn.style.fontSize = 10.5f;
                    _partyActiveToggleBtn.style.paddingLeft = 10;
                    _partyActiveToggleBtn.style.paddingRight = 10;
                }
            }

            // Botão Auto Evolução com destino ativo
            if (_autoLevelUpOpenBtn != null && _unit != null)
            {
                if (_unit.AutoLevelUpEnabled)
                {
                    string modeShort = ExperienceSystem.GetAutoLevelUpDestinyTitle(_unit.AutoLevelUpDestiny, UiLang);
                    _autoLevelUpOpenBtn.text = $"AUTO: {modeShort}";
                    PDDesignSystem.ApplyButtonStyle(_autoLevelUpOpenBtn, PDButtonStyle.Gold, height: 28f);
                }
                else
                {
                    _autoLevelUpOpenBtn.text = LocalizationCatalog.T("AUTO EVOLUÇÃO: MANUAL", "AUTO LEVEL: MANUAL", UiLang);
                    PDDesignSystem.ApplyButtonStyle(_autoLevelUpOpenBtn, PDButtonStyle.Sapphire, height: 28f);
                }
                _autoLevelUpOpenBtn.style.fontSize = 10.5f;
                _autoLevelUpOpenBtn.style.paddingLeft = 10;
                _autoLevelUpOpenBtn.style.paddingRight = 10;
            }

            UpdateInventoryMultiSelectButtonVisual();
        }

        /// <summary>Alterna o personagem sendo editado na ficha (qualquer dos 5 ativos ou qualquer personagem em reserva).</summary>
        public bool SelectRosterUnit(CombatUnitState targetUnit)
        {
            if (targetUnit == null) return false;
            if (ReferenceEquals(targetUnit, _unit)) return true;

            // Reverte rascunho não salvo do personagem anterior antes de trocar
            if (_unit != null && _unit.HasPendingAttributeDraft)
                RevertPendingAttributeDraft(silent: true);

            _unit = targetUnit;
            _selectedSkillId = "";
            _inspectingProfessionClassId = "";
            _equipDrawerErrorMessage = "";
            _heroStagePreviewingOtherClass = false;
            if (_inventoryMultiSelectMode || _selectedBatchPlacementIds.Count > 0 || _batchDeleteConfirmArmed)
            {
                _inventoryMultiSelectMode = false;
                _selectedBatchPlacementIds.Clear();
                DisarmBatchDeleteConfirm();
                RefreshInventoryMultiSelectToggleVisual();
            }
            SyncHeroStageToCurrentUnit();

            if (IsOpen)
                RefreshActiveTabContent();
            return true;
        }

        /// <summary>Ativa no grupo (até 5 ativos) ou move para Reserva (OFF) o personagem atualmente selecionado na ficha.</summary>
        public bool ToggleSelectedUnitActiveInParty()
        {
            var session = ResolveSession();
            if (session == null || _unit == null) return false;

            bool currentlyActive = session.IsUnitActiveInParty(_unit.UnitId);
            var res = session.SetUnitActiveInParty(_unit.UnitId, !currentlyActive);
            if (!string.IsNullOrEmpty(res.Message))
            {
                _feedback?.ShowToast(
                    res.Message,
                    res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage,
                    2.6f);
            }
            if (IsOpen)
            {
                if (res.Ok && currentlyActive && session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                {
                    _unit = session.PlayerSquad[0];
                    SyncHeroStageToCurrentUnit();
                }
                RefreshPartyRosterSwitcherBar();
                if (_activeTab == CharacterModalTab.Party)
                    RefreshPartyManagementUI();
            }
            return res.Ok;
        }

        private void ResolveHeroStageTargetForCurrentUnit(out string modelPath, out string profileId, out string expectedIdleId)
        {
            var session = ResolveSession();
            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            CombatUnitState leader = session != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : _unit;
            bool hasDistinctIdentity = CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(_unit);
            bool isMainHero = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(_unit)
                || (!hasDistinctIdentity && (ReferenceEquals(_unit, leader)
                    || (!string.IsNullOrEmpty(_unit.UnitId) && leader != null && _unit.UnitId == leader.UnitId)));

            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                _unit,
                session?.Avatar,
                isMainHero: isMainHero,
                isFemaleHero: isFemale,
                out modelPath,
                out profileId);

            expectedIdleId = profileId;
            string bodyPreset = _unit != null && !string.IsNullOrWhiteSpace(_unit.BodyPresetId)
                ? _unit.BodyPresetId
                : (session?.Avatar != null && session.Avatar.IsConfigured ? session.Avatar.BodyPresetId : null);
            if (!Hero3DInspectionStage.ShowWeaponsOnStage
                && !string.IsNullOrWhiteSpace(bodyPreset)
                && !string.IsNullOrEmpty(modelPath)
                && modelPath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string avIdle = CharacterIdlePersonalityCatalog.ResolveId(bodyPreset);
                if (!string.IsNullOrEmpty(avIdle))
                    expectedIdleId = avIdle;
            }
        }

        private void EnsureHeroStageSyncedToCurrentUnitIfNeeded()
        {
            if (_heroStage == null || _unit == null || _heroStagePreviewingOtherClass) return;
            _heroStage.ResetDefaultViewportFraming();
            ResolveHeroStageTargetForCurrentUnit(out string modelPath, out string profileId, out string expectedIdleId);
            if (!_heroStage.MatchesUnitModel(modelPath, expectedIdleId))
            {
                SyncHeroStageToCurrentUnit();
            }
            else
            {
                if (_hero3DImage != null && _heroStage.StageTexture != null && _hero3DImage.image != _heroStage.StageTexture)
                    _hero3DImage.image = _heroStage.StageTexture;
                _heroStage.RefreshEquippedLoadout(_unit);
            }
        }

        private void SyncHeroStageToCurrentUnit()
        {
            if (_heroStage == null || _unit == null) return;
            _heroStage.ResetDefaultViewportFraming();
            ResolveHeroStageTargetForCurrentUnit(out string modelPath, out string profileId, out _);

            _heroStage.SpawnOrRefreshHeroModelForProfile(modelPath, profileId, _unit);
            _heroStage.RefreshEquippedLoadout(_unit);
            if (_hero3DImage != null && _heroStage.StageTexture != null)
                _hero3DImage.image = _heroStage.StageTexture;
            if (IsOpen && _activeTab == CharacterModalTab.Equipment)
            {
                _heroStage.SetStageVisible(true);
                _heroStage.RenderSingleFrame();
            }
        }

        private static StyleSheet _autoEvolutionDestinySheet;

        private static void EnsureAutoEvolutionDestinyStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_autoEvolutionDestinySheet == null)
                _autoEvolutionDestinySheet = Resources.Load<StyleSheet>("UI/AutoEvolutionDestinyModal");
            if (_autoEvolutionDestinySheet != null && !target.styleSheets.Contains(_autoEvolutionDestinySheet))
                target.styleSheets.Add(_autoEvolutionDestinySheet);
        }

        // =========================================================================
        // 2. MODAL DOS 3 DESTINOS DE AUTO EVOLUÇÃO (1º AGRESSIVO · 2º EQUILIBRADO · 3º DEFENSIVO)
        // =========================================================================
        public void OpenAutoLevelUpDestinyModal()
        {
            if (_overlay == null || _unit == null) return;
            if (_autoLevelUpModalBackdrop != null)
            {
                _autoLevelUpModalBackdrop.RemoveFromHierarchy();
                _autoLevelUpModalBackdrop = null;
            }

            var lang = UiLang;
            var backdrop = new VisualElement { name = "auto_levelup_destiny_modal" };
            EnsureAutoEvolutionDestinyStylesheet(backdrop);
            backdrop.AddToClassList("pd-destiny-backdrop");
            backdrop.AddToClassList(PDDesignSystem.TypoFixedClass);
            backdrop.style.display = DisplayStyle.Flex;
            backdrop.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == backdrop && !LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep)
                    CloseAutoLevelUpDestinyModal();
            });

            // Shell 100% transparente fora da moldura (sem caixa escura vazando atrás da crista/cantos)
            var shell = new VisualElement { name = "auto_levelup_destiny_shell" };
            shell.AddToClassList("pd-destiny-shell");
            shell.AddToClassList(PDDesignSystem.TypoFixedClass);
            shell.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            // 1. Vidro obsidiana chanfrado estritamente contido DENTRO da moldura principal
            var innerGlass = new VisualElement { name = "auto_levelup_inner_glass", pickingMode = PickingMode.Ignore };
            innerGlass.AddToClassList("pd-destiny-inner-glass");
            innerGlass.generateVisualContent += PaintDestinyShellInnerGlass;
            shell.Add(innerGlass);

            // 2. Moldura imperial dourada/ciano com coroa astrolábio alada no topo
            var frameArt = new VisualElement { name = "auto_levelup_frame_art", pickingMode = PickingMode.Ignore };
            frameArt.AddToClassList("pd-destiny-frame-art");
            shell.Add(frameArt);

            // 3. Cabeçalho limpo posicionado 100% ABAIXO da ponta inferior da crista alada
            var header = new VisualElement { name = "auto_levelup_header", pickingMode = PickingMode.Ignore };
            header.AddToClassList("pd-destiny-header");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pd-destiny-kicker-row");
            var lineL = new VisualElement { pickingMode = PickingMode.Ignore };
            lineL.AddToClassList("pd-destiny-kicker-line");
            lineL.AddToClassList("pd-destiny-kicker-line--left");
            var kickerLbl = new Label(LocalizationCatalog.T(
                "SISTEMA DE AUTO EVOLUÇÃO  ·  PILARES DE ANU",
                "AUTO EVOLUTION SYSTEM  ·  PILLARS OF ANU", lang))
            {
                name = "auto_levelup_modal_kicker",
                pickingMode = PickingMode.Ignore
            };
            kickerLbl.AddToClassList("pd-destiny-kicker");
            kickerLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            var lineR = new VisualElement { pickingMode = PickingMode.Ignore };
            lineR.AddToClassList("pd-destiny-kicker-line");
            lineR.AddToClassList("pd-destiny-kicker-line--right");
            kickerRow.Add(lineL);
            kickerRow.Add(kickerLbl);
            kickerRow.Add(lineR);

            string rawName = string.IsNullOrWhiteSpace(_unit.Name) ? "HERÓI" : _unit.Name;
            if (string.Equals(rawName, "Koor", StringComparison.OrdinalIgnoreCase))
                rawName = "Korr";
            else if (rawName.Contains("Valerius Koor"))
                rawName = rawName.Replace("Valerius Koor", "Valerius Korr");

            var titleLbl = new Label(LocalizationCatalog.T(
                $"AUTO EVOLUÇÃO — DESTINO DE {rawName.ToUpperInvariant()}",
                $"AUTO EVOLUTION — {rawName.ToUpperInvariant()}'S DESTINY", lang))
            {
                name = "auto_levelup_modal_title",
                pickingMode = PickingMode.Ignore
            };
            titleLbl.AddToClassList("pd-destiny-title");
            titleLbl.AddToClassList(PDDesignSystem.TypoFixedClass);

            var subLbl = new Label(LocalizationCatalog.T(
                "Escolha o pilar astral que guiará automaticamente atributos e habilidades ao subir de nível e nos pontos pendentes:",
                "Choose the astral pillar that automatically guides attributes and skills on level up and pending points:", lang))
            {
                name = "auto_levelup_modal_subtitle",
                pickingMode = PickingMode.Ignore
            };
            subLbl.AddToClassList("pd-destiny-subtitle");
            subLbl.AddToClassList(PDDesignSystem.TypoFixedClass);

            header.Add(kickerRow);
            header.Add(titleLbl);
            header.Add(subLbl);
            shell.Add(header);

            // 4. Três Pilares AAA lado a lado (sem bordas retangulares vazando fora do arco dourado)
            var cardsRow = new VisualElement { name = "auto_levelup_destiny_cards_row" };
            cardsRow.AddToClassList("pd-destiny-cards-row");

            cardsRow.Add(BuildAutoLevelDestinyCard(
                AutoLevelUpDestinyMode.Aggressive,
                "auto_destiny_card_aggressive",
                LocalizationCatalog.T("1º AGRESSIVO", "1ST AGGRESSIVE", lang),
                LocalizationCatalog.T("OFENSIVA & CRÍTICO", "OFFENSE & CRIT", lang),
                "Textures/UI/Destiny/crest_destiny_aggressive",
                new Color(1.00f, 0.36f, 0.34f, 1f),
                LocalizationCatalog.T("Força/Inteligência, Destreza e Darma (Crítico)", "Strength/Intelligence, Dexterity & Dharma (Crit)", lang),
                LocalizationCatalog.T("Prioriza ataques ativos de maior multiplicador e Supremas", "Prioritizes highest-multiplier active attacks & Capstones", lang),
                LocalizationCatalog.T("Explodir chefes e limpar ondas rápido", "Bursting bosses and clearing waves fast", lang),
                lang,
                marginRight: 22f));

            cardsRow.Add(BuildAutoLevelDestinyCard(
                AutoLevelUpDestinyMode.Balanced,
                "auto_destiny_card_balanced",
                LocalizationCatalog.T("2º EQUILIBRADO", "2ND BALANCED", lang),
                LocalizationCatalog.T("VERSÁTIL & COMPLETO", "VERSATILE & FULL", lang),
                "Textures/UI/Destiny/crest_destiny_balanced",
                CosmicTheme.Cyan,
                LocalizationCatalog.T("Equilíbrio entre Ataque, Vitalidade, Destreza, Sabedoria e Resistência", "Balance across Offense, Stamina, Dexterity, Wisdom & Resistance", lang),
                LocalizationCatalog.T("Evolui a constelação inteira entre ativas e passivas", "Evolves the whole constellation across actives & passives", lang),
                LocalizationCatalog.T("Exploração longa e confrontos variados", "Long exploration and varied encounters", lang),
                lang,
                marginRight: 22f));

            cardsRow.Add(BuildAutoLevelDestinyCard(
                AutoLevelUpDestinyMode.Defensive,
                "auto_destiny_card_defensive",
                LocalizationCatalog.T("3º DEFENSIVO", "3RD DEFENSIVE", lang),
                LocalizationCatalog.T("VANGUARDA & SUPORTE", "VANGUARD & SUPPORT", lang),
                "Textures/UI/Destiny/crest_destiny_defensive",
                new Color(0.24f, 0.90f, 0.62f, 1f),
                LocalizationCatalog.T("Vitalidade (HP/DEF), Resistência Elemental e Sabedoria (MP/Cura)", "Stamina (HP/DEF), Elemental Resistance & Wisdom (MP/Heal)", lang),
                LocalizationCatalog.T("Prioriza passivas, escudos, curas e proteção", "Prioritizes passives, shields, heals & protection", lang),
                LocalizationCatalog.T("Segurar linha de frente e proteger o grupo", "Holding the frontline and protecting the party", lang),
                lang,
                marginRight: 0f));

            shell.Add(cardsRow);

            // 5. Rodapé limpo dentro da cavidade (bem acima da barra dourada inferior)
            var footerRow = new VisualElement { name = "auto_levelup_footer" };
            footerRow.AddToClassList("pd-destiny-footer");

            var manualBtn = new Button(() =>
            {
                ApplyAutoLevelUpDestiny(enabled: false, _unit.AutoLevelUpDestiny, applyImmediately: false);
                if (LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep)
                    OpenAutoLevelUpDestinyModal();
                else
                    CloseAutoLevelUpDestinyModal();
            })
            {
                name = "btn_auto_levelup_disable",
                text = LocalizationCatalog.T("DESLIGAR AUTO EVOLUÇÃO (MANUAL)", "DISABLE AUTO EVOLUTION (MANUAL)", lang)
            };
            manualBtn.AddToClassList("pd-destiny-footer-btn");
            manualBtn.AddToClassList("pd-destiny-footer-btn--manual");
            manualBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
            manualBtn.AddToClassList(SolidTextBackdrop.SkipClass);
            manualBtn.SetEnabled(_unit.AutoLevelUpEnabled);

            var closeBtn = new Button(() =>
            {
                if (LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep) return;
                CloseAutoLevelUpDestinyModal();
            })
            {
                name = "btn_auto_levelup_close",
                text = LocalizationCatalog.T("FECHAR (ESC)", "CLOSE (ESC)", lang)
            };
            closeBtn.AddToClassList("pd-destiny-footer-btn");
            closeBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
            closeBtn.AddToClassList(SolidTextBackdrop.SkipClass);

            footerRow.Add(manualBtn);
            footerRow.Add(closeBtn);
            shell.Add(footerRow);

            backdrop.Add(shell);
            _overlay.Add(backdrop);
            _autoLevelUpModalBackdrop = backdrop;
        }

        private VisualElement BuildAutoLevelDestinyCard(
            AutoLevelUpDestinyMode mode,
            string cardName,
            string shortTitle,
            string tag,
            string crestResourcePath,
            Color accent,
            string attrsText,
            string skillsText,
            string idealText,
            GameLanguage lang,
            float marginRight)
        {
            bool isCurrent = _unit != null && _unit.AutoLevelUpEnabled && _unit.AutoLevelUpDestiny == mode;

            var card = new VisualElement { name = cardName };
            card.AddToClassList("pd-destiny-card");
            if (isCurrent) card.AddToClassList("pd-destiny-card--active");
            card.style.marginRight = marginRight;

            // Vidro arqueado/octogonal desenhado via Painter2D ATRÁS da moldura PNG (zero quina vazando!)
            var cardGlass = new VisualElement { name = $"{cardName}_glass", pickingMode = PickingMode.Ignore };
            cardGlass.AddToClassList("pd-destiny-card-glass");
            Color fillCol = isCurrent
                ? new Color(accent.r * 0.14f + 0.025f, accent.g * 0.14f + 0.042f, accent.b * 0.14f + 0.095f, 0.92f)
                : new Color(accent.r * 0.035f + 0.022f, accent.g * 0.035f + 0.040f, accent.b * 0.045f + 0.096f, 0.88f);
            Color rimCol = CosmicTheme.WithAlpha(accent, isCurrent ? 0.82f : 0.28f);
            cardGlass.generateVisualContent += mgc => PaintDestinyCardInnerGlass(mgc, cardGlass.contentRect, fillCol, rimCol, isCurrent);
            card.Add(cardGlass);

            // Moldura octogonal tarô AAA por cima do vidro arqueado
            var pillarFrame = new VisualElement { name = $"{cardName}_frame", pickingMode = PickingMode.Ignore };
            pillarFrame.AddToClassList("pd-destiny-card-frame");
            pillarFrame.style.unityBackgroundImageTintColor = isCurrent
                ? Color.Lerp(Color.white, accent, 0.28f)
                : new Color(0.92f, 0.94f, 0.98f, 0.96f);
            card.Add(pillarFrame);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pd-destiny-card-top");

            // Brasão flutuante com halo radial suave (sem círculo de borda sufocando a arte)
            var crestWrap = new VisualElement { name = $"{cardName}_crest_wrap", pickingMode = PickingMode.Ignore };
            crestWrap.AddToClassList("pd-destiny-crest-wrap");
            var crestGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            crestGlow.AddToClassList("pd-destiny-crest-glow");
            Color glowTint = accent;
            crestGlow.generateVisualContent += mgc => PaintDestinyCrestGlow(mgc, crestGlow.contentRect, glowTint, isCurrent);
            crestWrap.Add(crestGlow);

            var crestTex = Resources.Load<Texture2D>(crestResourcePath);
            if (crestTex != null)
            {
                var crestImg = new VisualElement { name = $"{cardName}_crest", pickingMode = PickingMode.Ignore };
                crestImg.AddToClassList("pd-destiny-crest-img");
                crestImg.style.backgroundImage = new StyleBackground(crestTex);
                crestWrap.Add(crestImg);
            }
            top.Add(crestWrap);

            // Tag nítida sem oval esmagado e sem glifo Unicode (Zero Emoji / PNG Icon rule)
            var pillWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            pillWrap.AddToClassList("pd-destiny-pill-wrap");
            pillWrap.style.backgroundColor = new Color(accent.r * 0.24f, accent.g * 0.24f, accent.b * 0.26f, isCurrent ? 0.88f : 0.36f);
            SetBorderColor(pillWrap.style, CosmicTheme.WithAlpha(accent, isCurrent ? 0.96f : 0.58f));

            var pillDot = new VisualElement { pickingMode = PickingMode.Ignore };
            pillDot.AddToClassList("pd-destiny-pill-dot");
            pillDot.style.backgroundColor = isCurrent ? Color.white : accent;
            pillWrap.Add(pillDot);

            var pillText = new Label(isCurrent ? $"{LocalizationCatalog.T("ATIVO", "ACTIVE", lang)}  ·  {tag}" : tag)
            {
                pickingMode = PickingMode.Ignore
            };
            pillText.AddToClassList("pd-destiny-pill-text");
            pillText.AddToClassList(PDDesignSystem.TypoFixedClass);
            pillText.style.color = isCurrent ? Color.white : Color.Lerp(accent, Color.white, 0.22f);
            pillWrap.Add(pillText);
            top.Add(pillWrap);

            var head = new Label(shortTitle) { pickingMode = PickingMode.Ignore };
            head.AddToClassList("pd-destiny-card-title");
            head.AddToClassList(PDDesignSystem.TypoFixedClass);
            head.style.textShadow = CosmicUi.Glow(accent, 8f, isCurrent ? 0.55f : 0.25f);
            top.Add(head);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-destiny-card-divider");
            divider.style.backgroundColor = CosmicTheme.WithAlpha(accent, isCurrent ? 0.55f : 0.28f);
            top.Add(divider);

            // 3 linhas estruturadas (Atributos / Habilidades / Ideal Para)
            var specs = new VisualElement { pickingMode = PickingMode.Ignore };
            specs.AddToClassList("pd-destiny-specs");
            specs.Add(BuildDestinySpecRow(LocalizationCatalog.T("ATRIBUTOS", "ATTRIBUTES", lang), attrsText, accent));
            specs.Add(BuildDestinySpecRow(LocalizationCatalog.T("HABILIDADES", "SKILLS", lang), skillsText, accent));
            specs.Add(BuildDestinySpecRow(LocalizationCatalog.T("IDEAL PARA", "IDEAL FOR", lang), idealText, accent));
            top.Add(specs);

            card.Add(top);

            void ActivatePillar()
            {
                if (_autoLevelUpModalBackdrop == null) return;
                ApplyAutoLevelUpDestiny(enabled: true, mode, applyImmediately: true);
                if (LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep)
                    OpenAutoLevelUpDestinyModal();
                else
                    CloseAutoLevelUpDestinyModal();
            }

            // Clicar em qualquer área do card já ativa o pilar imediatamente (mesma ação do botão interno)
            card.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                ActivatePillar();
            });

            var selectBtn = new Button(ActivatePillar)
            {
                name = $"btn_select_{cardName}",
                text = isCurrent
                    ? LocalizationCatalog.T("APLICAR NOVAMENTE", "APPLY AGAIN", lang)
                    : LocalizationCatalog.T($"ESCOLHER {shortTitle}", $"CHOOSE {shortTitle}", lang)
            };
            selectBtn.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            selectBtn.AddToClassList("pd-destiny-select-btn");
            selectBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
            selectBtn.AddToClassList(SolidTextBackdrop.SkipClass);
            selectBtn.style.backgroundColor = isCurrent
                ? new Color(accent.r * 0.44f, accent.g * 0.44f, accent.b * 0.44f, 0.96f)
                : new Color(accent.r * 0.20f + 0.04f, accent.g * 0.20f + 0.06f, accent.b * 0.22f + 0.12f, 0.95f);
            SetBorderColor(selectBtn.style, CosmicTheme.WithAlpha(accent, isCurrent ? 1f : 0.82f));
            card.Add(selectBtn);

            return card;
        }

        private static VisualElement BuildDestinySpecRow(string keyLabel, string valueText, Color accent)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("pd-destiny-spec-row");
            row.style.borderLeftColor = CosmicTheme.WithAlpha(accent, 0.68f);

            var key = new Label(keyLabel) { pickingMode = PickingMode.Ignore };
            key.AddToClassList("pd-destiny-spec-key");
            key.AddToClassList(PDDesignSystem.TypoFixedClass);
            key.style.color = Color.Lerp(accent, Color.white, 0.35f);

            var val = new Label(valueText) { pickingMode = PickingMode.Ignore };
            val.AddToClassList("pd-destiny-spec-val");
            val.AddToClassList(PDDesignSystem.TypoFixedClass);

            row.Add(key);
            row.Add(val);
            return row;
        }

        private static void PaintDestinyShellInnerGlass(MeshGenerationContext mgc)
        {
            var ve = mgc.visualElement;
            if (ve == null) return;
            float w = ve.contentRect.width;
            float h = ve.contentRect.height;
            if (w <= 40f || h <= 40f) return;

            // Contorno octogonal chanfrado exato medido em modal_destiny_frame.png (1280x720)
            float l = w * 0.047f;
            float r = w * 0.953f;
            float t = h * 0.192f;
            float b = h * 0.902f;
            float cx = w * 0.026f;
            float cy = h * 0.056f;

            var p = mgc.painter2D;
            p.fillColor = new Color(0f, 0f, 0f, 0.90f);
            p.BeginPath();
            p.MoveTo(new Vector2(l + cx, t));
            p.LineTo(new Vector2(r - cx, t));
            p.LineTo(new Vector2(r, t + cy));
            p.LineTo(new Vector2(r, b - cy));
            p.LineTo(new Vector2(r - cx, b));
            p.LineTo(new Vector2(l + cx, b));
            p.LineTo(new Vector2(l, b - cy));
            p.LineTo(new Vector2(l, t + cy));
            p.ClosePath();
            p.Fill();
        }

        private static void PaintDestinyCardInnerGlass(MeshGenerationContext mgc, Rect rect, Color fillCol, Color rimCol, bool isCurrent)
        {
            float w = rect.width;
            float h = rect.height;
            if (w <= 20f || h <= 20f) return;

            // Contorno arqueado/octogonal exato medido em card_destiny_pillar_frame.png (512x680)
            float xl = w * 0.118f;
            float xr = w * 0.882f;
            var p = mgc.painter2D;
            p.fillColor = fillCol;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.50f, h * 0.062f));
            p.QuadraticCurveTo(new Vector2(w * 0.72f, h * 0.068f), new Vector2(w * 0.81f, h * 0.140f));
            p.LineTo(new Vector2(xr, h * 0.198f));
            p.LineTo(new Vector2(xr, h * 0.808f));
            p.LineTo(new Vector2(w * 0.810f, h * 0.885f));
            p.QuadraticCurveTo(new Vector2(w * 0.70f, h * 0.934f), new Vector2(w * 0.50f, h * 0.934f));
            p.QuadraticCurveTo(new Vector2(w * 0.30f, h * 0.934f), new Vector2(w * 0.190f, h * 0.885f));
            p.LineTo(new Vector2(xl, h * 0.808f));
            p.LineTo(new Vector2(xl, h * 0.198f));
            p.LineTo(new Vector2(w * 0.19f, h * 0.140f));
            p.QuadraticCurveTo(new Vector2(w * 0.28f, h * 0.068f), new Vector2(w * 0.50f, h * 0.062f));
            p.ClosePath();
            p.Fill();

            if (isCurrent)
            {
                p.strokeColor = rimCol;
                p.lineWidth = 2.0f;
                p.Stroke();
            }
        }

        private static void PaintDestinyCrestGlow(MeshGenerationContext mgc, Rect rect, Color accent, bool isCurrent)
        {
            float w = rect.width;
            float h = rect.height;
            if (w <= 4f || h <= 4f) return;
            var p = mgc.painter2D;
            var c = new Vector2(w * 0.5f, h * 0.5f);
            float maxR = Mathf.Min(w, h) * 0.5f;
            float peak = isCurrent ? 0.22f : 0.12f;
            p.fillColor = new Color(accent.r, accent.g, accent.b, peak * 0.35f);
            p.BeginPath(); p.Arc(c, maxR, 0f, 360f); p.Fill();
            p.fillColor = new Color(accent.r, accent.g, accent.b, peak * 0.65f);
            p.BeginPath(); p.Arc(c, maxR * 0.68f, 0f, 360f); p.Fill();
            p.fillColor = new Color(accent.r, accent.g, accent.b, peak);
            p.BeginPath(); p.Arc(c, maxR * 0.42f, 0f, 360f); p.Fill();
        }

        public void CloseAutoLevelUpDestinyModal()
        {
            if (_autoLevelUpModalBackdrop == null) return;
            if (LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep) return;
            _autoLevelUpModalBackdrop.RemoveFromHierarchy();
            _autoLevelUpModalBackdrop = null;
        }

        public bool ApplyAutoLevelUpDestiny(bool enabled, AutoLevelUpDestinyMode destiny, bool applyImmediately = true)
        {
            if (_unit == null) return false;
            var session = ResolveSession();
            string msg;
            if (session != null)
            {
                var res = session.ConfigureUnitAutoLevelUp(_unit.UnitId, enabled, destiny, applyImmediately);
                msg = res.Message;
            }
            else
            {
                _unit.AutoLevelUpEnabled = enabled;
                _unit.AutoLevelUpDestiny = destiny;
                if (enabled && applyImmediately)
                {
                    ExperienceSystem.ApplyAutoLevelUp(_unit, GameSettingsManager.CurrentLanguage, out _, out _, out msg);
                    int eqCount = _inventory != null
                        ? EquipmentManager.AutoEquipBestFromInventory(_unit, _inventory, destiny, out _)
                        : 0;
                    if (eqCount > 0)
                        msg = $"{msg} (+{eqCount} equip.)";
                }
                else
                {
                    msg = enabled
                        ? $"Auto Evolução ({ExperienceSystem.GetAutoLevelUpDestinyTitle(destiny)}) ativada!"
                        : "Auto Evolução desligada (controle manual).";
                }
            }

            if (!string.IsNullOrEmpty(msg))
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 3.0f);

            _heroStage?.RefreshEquippedLoadout(_unit);
            RefreshHeroInfo();
            RefreshHeaderResourceIndicators();
            RefreshPartyRosterSwitcherBar();
            if (IsOpen)
                RefreshActiveTabContent();
            return true;
        }
    }
}
