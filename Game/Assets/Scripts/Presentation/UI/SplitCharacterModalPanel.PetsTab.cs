using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba exclusiva PETS (10ª aba da Ficha do Personagem):
    /// - Armazenamento dedicado de zero peso e zero espaços (InventorySystem.OwnedPetIds + pets equipados no grupo);
    /// - Paleta obsidiana neutra (zero dominante azulada), dourado champanhe escovado e acentos ciano glacial;
    /// - Filtros por tier (T1–T6), busca por nome/passiva, grade responsiva com preview 2D e duplo-clique para equipar/desequipar;
    /// - Inspetor direito com palco 3D interativo (fallback 2D nítido), comparação de atributos vs pet equipado,
    ///   passiva única via <see cref="PetPassiveEffectsSystem.GetForPet"/>, engastes de gemas e botão de ação primário.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private const string PetsTab3DOwnerKey = "PetsTab3DPreview";
        private const string PetsIconPrimaryResource = "Textures/UI/Tabs/tab_pets_icon";
        private const string PetsFallbackIconResource = "Textures/UI/Equipment/silhouette_pet";
        private const float PetCardDoubleClickSeconds = 0.38f;

        // Paleta obsidiana neutra (|b - r| <= 0.01f em todos os tons escuros) + ouro champanhe + ciano glacial
        private static readonly Color PetsObsidianShell = new Color(0.025f, 0.025f, 0.025f, 0.98f);
        private static readonly Color PetsObsidianBar = new Color(0.042f, 0.042f, 0.042f, 0.98f);
        private static readonly Color PetsObsidianCard = new Color(0.055f, 0.055f, 0.055f, 0.98f);
        private static readonly Color PetsObsidianElevated = new Color(0.082f, 0.082f, 0.082f, 1.00f);
        private static readonly Color PetsObsidianSelected = new Color(0.095f, 0.090f, 0.085f, 1.00f);
        private static readonly Color PetsObsidianPill = new Color(0.068f, 0.068f, 0.068f, 0.98f);
        private static readonly Color PetsPureBlackStage = new Color(0.000f, 0.000f, 0.000f, 1.00f);

        private static readonly Color PetsBorderNeutral = new Color(0.24f, 0.24f, 0.24f, 0.88f);
        private static readonly Color PetsBorderSubtle = new Color(0.18f, 0.18f, 0.18f, 0.85f);
        private static readonly Color PetsBorderGold = new Color(0.88f, 0.74f, 0.38f, 0.94f);
        private static readonly Color PetsBorderGoldMuted = new Color(0.62f, 0.50f, 0.24f, 0.82f);
        private static readonly Color PetsGoldText = new Color(0.96f, 0.86f, 0.54f, 1.00f);
        private static readonly Color PetsGoldButtonFill = new Color(0.84f, 0.68f, 0.30f, 1.00f);
        private static readonly Color PetsGoldButtonHover = new Color(0.93f, 0.79f, 0.42f, 1.00f);
        private static readonly Color PetsGoldButtonText = new Color(0.055f, 0.048f, 0.032f, 1.00f);

        private static readonly Color PetsCyanAccent = new Color(0.28f, 0.90f, 0.96f, 1.00f);
        private static readonly Color PetsCyanSoft = new Color(0.64f, 0.92f, 0.96f, 0.96f);
        private static readonly Color PetsTextPrimary = new Color(0.95f, 0.95f, 0.95f, 1.00f);
        private static readonly Color PetsTextSecondary = new Color(0.76f, 0.76f, 0.76f, 0.95f);
        private static readonly Color PetsTextMuted = new Color(0.56f, 0.56f, 0.56f, 0.94f);
        private static readonly Color PetsPositiveGreen = new Color(0.28f, 0.92f, 0.58f, 1.00f);
        private static readonly Color PetsNegativeRed = new Color(0.96f, 0.40f, 0.46f, 1.00f);
        private static readonly Color PetsUnequipBorder = new Color(0.86f, 0.42f, 0.44f, 0.88f);
        private static readonly Color PetsUnequipText = new Color(0.98f, 0.72f, 0.72f, 1.00f);
        private static readonly Color PetsErrorBg = new Color(0.14f, 0.04f, 0.04f, 0.96f);
        private static readonly Color PetsErrorText = new Color(1.00f, 0.76f, 0.76f, 1.00f);

        private string _selectedPetTabId;
        private int _petsTabTierFilter;
        private string _petsTabSearchQuery = "";

        private VisualElement _petsTabGridContainer;
        private ScrollView _petsTabGridScrollView;
        private VisualElement _petsTabInspectorHost;
        private Label _petsTabFilterCountLabel;
        private Button[] _petsTabTierButtons;
        private TextField _petsTabSearchField;
        private Label _petsTabSearchPlaceholder;
        private Button _petsTabSearchClearBtn;
        private float _savedPetsTabGridScrollY;
        private string _petsTabTransferError = "";
        private string _petsTabTransferErrorPetId = "";
        private string _petsTabLastUnitId = "";
        private float _lastPetCardClickTime = -10f;
        private string _lastPetCardClickedId = "";

        private readonly List<PetTabEntry> _petsTabAllEntries = new List<PetTabEntry>();
        private readonly List<PetTabEntry> _petsTabFilteredEntries = new List<PetTabEntry>();
        private readonly Dictionary<string, VisualElement> _petsTabCardRefs =
            new Dictionary<string, VisualElement>(StringComparer.OrdinalIgnoreCase);

        private sealed class PetTabEntry
        {
            public ItemDefinition Def;
            public PetPassiveDefinition Passive;
            public int Tier;
            public bool IsEquippedOnSelectedHero;
            public int OtherOwnerCount;
            public string OtherOwnerName;
            public CombatUnitState OtherOwnerUnit;
            public int StoredCount;
            public int TotalOwnedCount => (IsEquippedOnSelectedHero ? 1 : 0) + OtherOwnerCount + StoredCount;
        }

        private readonly struct PetStatRowSpec
        {
            public readonly string Label;
            public readonly float Value;
            public readonly float EquippedValue;
            public readonly bool IsPercent;

            public PetStatRowSpec(string label, float value, float equippedValue, bool isPercent)
            {
                Label = label;
                Value = value;
                EquippedValue = equippedValue;
                IsPercent = isPercent;
            }
        }

        private static void MarkIfPreLocalized(VisualElement element, GameLanguage lang)
        {
            if (element == null) return;
            if (lang != GameLanguage.BR)
                element.userData = PreLocalizedText.Marker;
            else if (element.userData is PreLocalizedText)
                element.userData = null;
        }

        private static void EnsurePetsMigratedIfNeeded(InventorySystem inv)
        {
            if (inv == null) return;
            bool hasUnmigrated = false;

            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var st = inv.Stacks[i];
                    if (st != null && !string.IsNullOrEmpty(st.ItemId)
                        && (InventorySystem.IsPetItem(st.ItemId) || ResolvePetDefinition(st.ItemId) != null))
                    {
                        hasUnmigrated = true;
                        break;
                    }
                }
            }

            if (!hasUnmigrated && inv.GridPlacements != null)
            {
                for (int i = 0; i < inv.GridPlacements.Count; i++)
                {
                    var pl = inv.GridPlacements[i];
                    if (pl != null && !string.IsNullOrEmpty(pl.ItemId)
                        && (InventorySystem.IsPetItem(pl.ItemId) || ResolvePetDefinition(pl.ItemId) != null))
                    {
                        hasUnmigrated = true;
                        break;
                    }
                }
            }

            if (!hasUnmigrated && inv.OverflowMailbox != null)
            {
                for (int i = 0; i < inv.OverflowMailbox.Count; i++)
                {
                    var ob = inv.OverflowMailbox[i];
                    if (ob != null && !string.IsNullOrEmpty(ob.ItemId)
                        && (InventorySystem.IsPetItem(ob.ItemId) || ResolvePetDefinition(ob.ItemId) != null))
                    {
                        hasUnmigrated = true;
                        break;
                    }
                }
            }

            if (hasUnmigrated)
                inv.MigratePetsFromBag();
        }

        private void SavePetsTabGridScrollPosition()
        {
            if (_petsTabGridScrollView != null)
                _savedPetsTabGridScrollY = _petsTabGridScrollView.verticalScroller.value;
        }

        private void ResetPetsTabGridScrollPosition()
        {
            _savedPetsTabGridScrollY = 0f;
            if (_petsTabGridScrollView != null)
            {
                _petsTabGridScrollView.verticalScroller.value = 0f;
                _petsTabGridScrollView.scrollOffset = Vector2.zero;
            }
        }

        // =========================================================================
        // Contrato chamado por SplitCharacterModalPanel.cs
        // =========================================================================
        private int ComputeTotalOwnedPetsCountForUi()
        {
            var distinct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var inv = _inventory ?? ResolveSession()?.Inventory;
            if (inv != null)
            {
                EnsurePetsMigratedIfNeeded(inv);
                if (inv.OwnedPetIds != null)
                {
                    for (int i = 0; i < inv.OwnedPetIds.Count; i++)
                    {
                        string canonical = ResolveCanonicalPetId(inv.OwnedPetIds[i]);
                        if (!string.IsNullOrEmpty(canonical))
                            distinct.Add(canonical);
                    }
                }
                if (inv.Stacks != null)
                {
                    for (int i = 0; i < inv.Stacks.Count; i++)
                    {
                        var st = inv.Stacks[i];
                        if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                        string canonical = ResolveCanonicalPetId(st.ItemId);
                        if (!string.IsNullOrEmpty(canonical))
                            distinct.Add(canonical);
                    }
                }
                if (inv.GridPlacements != null)
                {
                    for (int i = 0; i < inv.GridPlacements.Count; i++)
                    {
                        var pl = inv.GridPlacements[i];
                        if (pl == null || pl.Quantity <= 0 || string.IsNullOrEmpty(pl.ItemId)) continue;
                        string canonical = ResolveCanonicalPetId(pl.ItemId);
                        if (!string.IsNullOrEmpty(canonical))
                            distinct.Add(canonical);
                    }
                }
                if (inv.OverflowMailbox != null)
                {
                    for (int i = 0; i < inv.OverflowMailbox.Count; i++)
                    {
                        var ob = inv.OverflowMailbox[i];
                        if (ob == null || ob.Quantity <= 0 || string.IsNullOrEmpty(ob.ItemId)) continue;
                        string canonical = ResolveCanonicalPetId(ob.ItemId);
                        if (!string.IsNullOrEmpty(canonical))
                            distinct.Add(canonical);
                    }
                }
            }

            var units = CollectPetsTabPartyUnits();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;
                string canonical = ResolveCanonicalPetId(u.EquippedPetId);
                if (!string.IsNullOrEmpty(canonical))
                    distinct.Add(canonical);
            }

            return distinct.Count;
        }

        private void UpdatePetsTabSubtitleIfPresent()
        {
            Button btn = null;
            if (_tabButtons != null)
                _tabButtons.TryGetValue(CharacterModalTab.Pets, out btn);
            if (btn == null && _overlay != null)
                btn = _overlay.Q<Button>("char_tab_pets");
            if (btn == null)
                return;

            var lang = UiLang;
            string tabLabel = PetsTabLocalization.GetTabLabel(lang);
            object marker = lang != GameLanguage.BR ? PreLocalizedText.Marker : null;

            btn.tooltip = tabLabel;
            btn.userData = marker;

            var lbl = btn.Q<Label>("character_tab_label");
            if (lbl != null)
            {
                lbl.text = tabLabel;
                lbl.userData = marker;
            }

            var sub = btn.Q<Label>("character_tab_subtitle");
            if (sub != null)
            {
                sub.text = PetsTabLocalization.GetTabSubtitle(lang, ComputeTotalOwnedPetsCountForUi());
                sub.userData = marker;
            }
        }

        private void BuildPetsTabView(VisualElement body)
        {
            if (body == null) return;

            var lang = UiLang;
            string curUnitId = _unit != null ? (_unit.UnitId ?? _unit.Name ?? "") : "";
            if (!string.Equals(_petsTabLastUnitId, curUnitId, StringComparison.Ordinal))
            {
                _petsTabLastUnitId = curUnitId;
                _petsTabTransferError = "";
                _petsTabTransferErrorPetId = "";
            }

            _petsTabCardRefs.Clear();
            _petsTabTierButtons = null;
            _petsTabGridContainer = null;
            _petsTabGridScrollView = null;
            _petsTabInspectorHost = null;
            _petsTabFilterCountLabel = null;
            _petsTabSearchField = null;
            _petsTabSearchPlaceholder = null;
            _petsTabSearchClearBtn = null;

            CollectOwnedPetEntries();
            int totalCatalog = CountTotalCatalogPets();
            int distinctOwned = _petsTabAllEntries.Count;
            UpdatePetsTabSubtitleIfPresent();

            var root = new VisualElement { name = "pets_tab_root" };
            root.style.flexDirection = FlexDirection.Column;
            root.style.flexGrow = 1;
            root.style.flexShrink = 1;
            root.style.minWidth = 0;
            root.style.minHeight = 0;
            root.style.backgroundColor = PetsObsidianShell;
            SetBorderWidth(root.style, 1f);
            SetBorderColor(root.style, PetsBorderGoldMuted);
            SetBorderRadius(root.style, 10f);
            SetPadding(root.style, 10f);
            body.Add(root);

            if (distinctOwned == 0)
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
                root.Add(BuildPetsEmptyState(lang));
                return;
            }

            root.Add(BuildPetsFilterBar(lang, distinctOwned, totalCatalog));

            ApplyPetsTabFiltersAndEnsureSelection();

            // Corpo 2 colunas: Grade (~47%) + Inspetor 3D (~53%)
            var split = new VisualElement { name = "pets_tab_split_body" };
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.minWidth = 0;
            split.style.minHeight = 0;
            split.style.marginTop = 8f;
            root.Add(split);

            var leftCol = new VisualElement { name = "pets_tab_grid_column" };
            leftCol.style.flexDirection = FlexDirection.Column;
            leftCol.style.flexGrow = 47f;
            leftCol.style.flexShrink = 1;
            leftCol.style.flexBasis = 0;
            leftCol.style.minWidth = 0;
            leftCol.style.minHeight = 0;
            leftCol.style.marginRight = 10f;
            leftCol.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(leftCol.style, 1f);
            SetBorderColor(leftCol.style, PetsBorderSubtle);
            SetBorderRadius(leftCol.style, 8f);
            SetPadding(leftCol.style, 8f);
            split.Add(leftCol);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "pets_tab_grid_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minWidth = 0;
            scroll.style.minHeight = 0;
            _petsTabGridScrollView = scroll;
            leftCol.Add(scroll);

            var grid = new VisualElement { name = "pets_tab_cards_grid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.alignContent = Align.FlexStart;
            grid.style.alignItems = Align.Stretch;
            grid.style.paddingRight = 4f;
            _petsTabGridContainer = grid;
            scroll.Add(grid);

            var rightCol = new VisualElement { name = "pets_tab_inspector_host" };
            rightCol.style.flexDirection = FlexDirection.Column;
            rightCol.style.flexGrow = 53f;
            rightCol.style.flexShrink = 1;
            rightCol.style.flexBasis = 0;
            rightCol.style.minWidth = 380f;
            rightCol.style.minHeight = 0;
            rightCol.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(rightCol.style, 1f);
            SetBorderColor(rightCol.style, PetsBorderGoldMuted);
            SetBorderRadius(rightCol.style, 8f);
            SetPadding(rightCol.style, 10f);
            _petsTabInspectorHost = rightCol;
            split.Add(rightCol);

            RebuildPetsCardGrid(lang);
            RebuildPetsInspector(lang);

            bool scrollDetached = false;
            scroll.RegisterCallback<DetachFromPanelEvent>(_ => scrollDetached = true);
            float restoreScrollY = _savedPetsTabGridScrollY;
            bool pendingRestore = restoreScrollY > 0.5f;
            scroll.verticalScroller.valueChanged += v =>
            {
                if (!pendingRestore && !scrollDetached)
                    _savedPetsTabGridScrollY = v;
            };
            if (pendingRestore)
            {
                void ApplyScrollRestore()
                {
                    if (!pendingRestore || scrollDetached) return;
                    if (scroll.panel != null && scroll.contentContainer.layout.height <= 1f && scroll.layout.height <= 1f) return;
                    pendingRestore = false;
                    float maxScroll = Mathf.Max(0f, scroll.verticalScroller.highValue);
                    float targetY = maxScroll > 0f ? Mathf.Min(restoreScrollY, maxScroll) : restoreScrollY;
                    scroll.verticalScroller.value = targetY;
                    scroll.scrollOffset = new Vector2(0f, targetY);
                    _savedPetsTabGridScrollY = scroll.verticalScroller.value;
                }
                scroll.RegisterCallback<GeometryChangedEvent>(_ => ApplyScrollRestore());
                scroll.schedule.Execute(() =>
                {
                    if (!pendingRestore || scrollDetached) return;
                    pendingRestore = false;
                    float maxScroll = Mathf.Max(0f, scroll.verticalScroller.highValue);
                    float targetY = maxScroll > 0f ? Mathf.Min(restoreScrollY, maxScroll) : restoreScrollY;
                    scroll.verticalScroller.value = targetY;
                    scroll.scrollOffset = new Vector2(0f, targetY);
                    _savedPetsTabGridScrollY = scroll.verticalScroller.value;
                });
            }
        }

        // =========================================================================
        // 1) Chips compactos de status (reutilizados na barra de filtros e estado vazio)
        // =========================================================================
        private static VisualElement BuildPetsHeaderPill(
            string name,
            string text,
            Color borderCol,
            Color textCol,
            GameLanguage lang,
            out Label labelRef)
        {
            var pill = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            pill.style.backgroundColor = PetsObsidianPill;
            SetBorderWidth(pill.style, 1f);
            SetBorderColor(pill.style, borderCol);
            SetBorderRadius(pill.style, 14f);
            pill.style.paddingLeft = 10f;
            pill.style.paddingRight = 10f;
            pill.style.paddingTop = 4f;
            pill.style.paddingBottom = 4f;
            pill.style.justifyContent = Justify.Center;
            pill.style.alignItems = Align.Center;

            labelRef = new Label(text) { pickingMode = PickingMode.Ignore };
            labelRef.style.fontSize = 11f;
            labelRef.style.unityFontStyleAndWeight = FontStyle.Bold;
            labelRef.style.color = textCol;
            labelRef.style.whiteSpace = WhiteSpace.NoWrap;
            MarkIfPreLocalized(labelRef, lang);
            pill.Add(labelRef);
            return pill;
        }

        // =========================================================================
        // 2) Barra de Filtros (T1–T6 + Chips de Status + Busca)
        // =========================================================================
        private VisualElement BuildPetsFilterBar(GameLanguage lang, int distinctOwned, int totalCatalog)
        {
            var bar = new VisualElement { name = "pets_tab_filter_bar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.marginTop = 0f;
            bar.style.paddingLeft = 10f;
            bar.style.paddingRight = 10f;
            bar.style.paddingTop = 6f;
            bar.style.paddingBottom = 6f;
            bar.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(bar.style, 1f);
            SetBorderColor(bar.style, PetsBorderSubtle);
            bar.style.borderBottomWidth = 1f;
            bar.style.borderBottomColor = PetsBorderGoldMuted;
            SetBorderRadius(bar.style, 8f);
            bar.style.flexShrink = 0;

            var pillsRow = new VisualElement { name = "pets_tab_tier_pills" };
            pillsRow.style.flexDirection = FlexDirection.Row;
            pillsRow.style.flexWrap = Wrap.Wrap;
            pillsRow.style.alignItems = Align.Center;
            pillsRow.style.marginRight = 8f;
            bar.Add(pillsRow);

            _petsTabTierButtons = new Button[7];
            for (int tier = 0; tier <= 6; tier++)
            {
                int capturedTier = tier;
                string label = tier == 0
                    ? PetsTabLocalization.GetFilterAllLabel(lang)
                    : PetsTabLocalization.GetFilterTierLabel(lang, tier);

                var btn = new Button(() =>
                {
                    if (_petsTabTierFilter == capturedTier) return;
                    _petsTabTierFilter = capturedTier;
                    _petsTabTransferError = "";
                    _petsTabTransferErrorPetId = "";
                    ResetPetsTabGridScrollPosition();
                    ApplyPetsTabFilterButtonVisuals();
                    ApplyPetsTabFiltersAndEnsureSelection();
                    RebuildPetsCardGrid(UiLang);
                    RebuildPetsInspector(UiLang);
                })
                {
                    name = tier == 0 ? "pets_filter_all" : $"pets_filter_t{tier}",
                    text = label
                };
                btn.style.height = 28f;
                btn.style.minHeight = 28f;
                btn.style.paddingTop = 0f;
                btn.style.paddingBottom = 0f;
                btn.style.paddingLeft = tier == 0 ? 12f : 10f;
                btn.style.paddingRight = tier == 0 ? 12f : 10f;
                btn.style.marginTop = 2f;
                btn.style.marginBottom = 2f;
                btn.style.marginRight = 5f;
                btn.style.fontSize = 11f;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.unityTextAlign = TextAnchor.MiddleCenter;
                SetBorderWidth(btn.style, 1f);
                SetBorderRadius(btn.style, 6f);
                MarkIfPreLocalized(btn, lang);
                _petsTabTierButtons[tier] = btn;
                pillsRow.Add(btn);
            }
            ApplyPetsTabFilterButtonVisuals();

            var rightCluster = new VisualElement { name = "pets_tab_search_cluster" };
            rightCluster.style.flexDirection = FlexDirection.Row;
            rightCluster.style.flexWrap = Wrap.Wrap;
            rightCluster.style.alignItems = Align.Center;
            rightCluster.style.justifyContent = Justify.FlexEnd;
            rightCluster.style.flexShrink = 1;
            rightCluster.style.minWidth = 0;
            bar.Add(rightCluster);

            var ownedBadge = BuildPetsHeaderPill(
                "pets_tab_owned_badge",
                PetsTabLocalization.GetOwnedSummaryBadge(lang, distinctOwned, totalCatalog),
                PetsBorderNeutral,
                PetsTextPrimary,
                lang,
                out var ownedBadgeLbl);
            ownedBadge.pickingMode = PickingMode.Position;
            ownedBadge.tooltip = PetsTabLocalization.GetAllCatalogStatsHint(lang);
            ownedBadge.style.paddingTop = 2f;
            ownedBadge.style.paddingBottom = 2f;
            ownedBadge.style.paddingLeft = 8f;
            ownedBadge.style.paddingRight = 8f;
            ownedBadge.style.marginTop = 2f;
            ownedBadge.style.marginBottom = 2f;
            ownedBadge.style.marginRight = 6f;
            ownedBadgeLbl.style.fontSize = 10f;
            MarkIfPreLocalized(ownedBadge, lang);
            rightCluster.Add(ownedBadge);

            var zeroCostBadge = BuildPetsHeaderPill(
                "pets_tab_zero_cost_badge",
                PetsTabLocalization.GetZeroWeightSpaceBadge(lang),
                PetsCyanAccent,
                PetsCyanAccent,
                lang,
                out var zeroCostBadgeLbl);
            zeroCostBadge.style.paddingTop = 2f;
            zeroCostBadge.style.paddingBottom = 2f;
            zeroCostBadge.style.paddingLeft = 8f;
            zeroCostBadge.style.paddingRight = 8f;
            zeroCostBadge.style.marginTop = 2f;
            zeroCostBadge.style.marginBottom = 2f;
            zeroCostBadge.style.marginRight = 6f;
            zeroCostBadgeLbl.style.fontSize = 10f;
            rightCluster.Add(zeroCostBadge);

            var heroChip = BuildPetsHeaderPill(
                "pets_tab_active_hero_chip",
                PetsTabLocalization.GetEquippingForLabel(lang, GetPetTabHeroDisplayName(_unit)),
                PetsBorderGold,
                PetsGoldText,
                lang,
                out var heroChipLbl);
            heroChip.style.paddingTop = 2f;
            heroChip.style.paddingBottom = 2f;
            heroChip.style.paddingLeft = 8f;
            heroChip.style.paddingRight = 8f;
            heroChip.style.marginTop = 2f;
            heroChip.style.marginBottom = 2f;
            heroChip.style.marginRight = 6f;
            heroChipLbl.style.fontSize = 10f;
            rightCluster.Add(heroChip);

            var countLbl = new Label("") { name = "pets_tab_filtered_count" };
            countLbl.style.fontSize = 11f;
            countLbl.style.color = PetsTextMuted;
            countLbl.style.marginRight = 8f;
            countLbl.style.whiteSpace = WhiteSpace.NoWrap;
            MarkIfPreLocalized(countLbl, lang);
            _petsTabFilterCountLabel = countLbl;
            rightCluster.Add(countLbl);

            var searchWrap = new VisualElement { name = "pets_tab_search_wrap" };
            searchWrap.style.position = Position.Relative;
            searchWrap.style.flexDirection = FlexDirection.Row;
            searchWrap.style.alignItems = Align.Center;
            searchWrap.style.width = 224f;
            searchWrap.style.height = 28f;
            searchWrap.style.overflow = Overflow.Hidden;
            searchWrap.style.backgroundColor = PetsPureBlackStage;
            SetBorderWidth(searchWrap.style, 1f);
            SetBorderColor(searchWrap.style, PetsBorderNeutral);
            SetBorderRadius(searchWrap.style, 6f);
            searchWrap.style.paddingLeft = 8f;
            searchWrap.style.paddingRight = 4f;
            rightCluster.Add(searchWrap);

            var searchField = new TextField { name = "pets_tab_search_field" };
            searchField.isDelayed = false;
            searchField.style.flexGrow = 1;
            searchField.style.flexShrink = 1;
            searchField.style.minWidth = 0;
            searchField.style.minHeight = 0f;
            searchField.style.height = Length.Percent(100);
            searchField.style.marginLeft = 0;
            searchField.style.marginRight = 0;
            searchField.style.marginTop = 0;
            searchField.style.marginBottom = 0;
            searchField.style.paddingLeft = 0;
            searchField.style.paddingRight = 0;
            searchField.style.paddingTop = 0;
            searchField.style.paddingBottom = 0;
            searchField.style.backgroundColor = Color.clear;
            SetBorderWidth(searchField.style, 0f);
            searchField.SetValueWithoutNotify(_petsTabSearchQuery ?? "");
            _petsTabSearchField = searchField;

            var textInput = searchField.Q(className: "unity-base-text-field__input")
                ?? searchField.Q(className: "unity-text-field__input");
            if (textInput != null)
            {
                textInput.style.backgroundColor = Color.clear;
                SetBorderWidth(textInput.style, 0f);
                SetPadding(textInput.style, 0f);
                textInput.style.minHeight = 0f;
                textInput.style.height = Length.Percent(100);
                textInput.style.marginTop = 0f;
                textInput.style.marginBottom = 0f;
                textInput.style.unityTextAlign = TextAnchor.MiddleLeft;
                textInput.style.color = PetsTextPrimary;
                textInput.style.fontSize = 11.5f;
            }
            searchWrap.Add(searchField);

            var placeholder = new Label(PetsTabLocalization.GetSearchPlaceholder(lang))
            {
                name = "pets_tab_search_placeholder",
                pickingMode = PickingMode.Ignore
            };
            placeholder.style.position = Position.Absolute;
            placeholder.style.left = 10f;
            placeholder.style.right = 28f;
            placeholder.style.top = 0f;
            placeholder.style.bottom = 0f;
            placeholder.style.unityTextAlign = TextAnchor.MiddleLeft;
            placeholder.style.fontSize = 11f;
            placeholder.style.color = PetsTextMuted;
            placeholder.style.overflow = Overflow.Hidden;
            placeholder.style.display = string.IsNullOrEmpty(_petsTabSearchQuery) ? DisplayStyle.Flex : DisplayStyle.None;
            MarkIfPreLocalized(placeholder, lang);
            _petsTabSearchPlaceholder = placeholder;
            searchWrap.Add(placeholder);

            Button clearBtn = null;
            clearBtn = new Button(() =>
            {
                _petsTabSearchQuery = "";
                _petsTabTransferError = "";
                _petsTabTransferErrorPetId = "";
                searchField.SetValueWithoutNotify("");
                placeholder.style.display = DisplayStyle.Flex;
                clearBtn.style.display = DisplayStyle.None;
                ResetPetsTabGridScrollPosition();
                ApplyPetsTabFiltersAndEnsureSelection();
                RebuildPetsCardGrid(UiLang);
                RebuildPetsInspector(UiLang);
            })
            {
                name = "pets_tab_search_clear_btn",
                text = "✕"
            };
            clearBtn.style.width = 22f;
            clearBtn.style.height = 22f;
            clearBtn.style.minHeight = 22f;
            clearBtn.style.paddingLeft = 0f;
            clearBtn.style.paddingRight = 0f;
            clearBtn.style.paddingTop = 0f;
            clearBtn.style.paddingBottom = 0f;
            clearBtn.style.marginTop = 0f;
            clearBtn.style.marginBottom = 0f;
            clearBtn.style.backgroundColor = PetsObsidianElevated;
            clearBtn.style.color = PetsTextSecondary;
            clearBtn.style.fontSize = 10f;
            clearBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetBorderWidth(clearBtn.style, 1f);
            SetBorderColor(clearBtn.style, PetsBorderNeutral);
            SetBorderRadius(clearBtn.style, 4f);
            clearBtn.style.display = string.IsNullOrEmpty(_petsTabSearchQuery) ? DisplayStyle.None : DisplayStyle.Flex;
            MarkIfPreLocalized(clearBtn, lang);
            _petsTabSearchClearBtn = clearBtn;
            searchWrap.Add(clearBtn);

            searchField.RegisterCallback<FocusInEvent>(_ => SetBorderColor(searchWrap.style, PetsCyanAccent));
            searchField.RegisterCallback<FocusOutEvent>(_ => SetBorderColor(searchWrap.style, PetsBorderNeutral));
            searchField.RegisterValueChangedCallback(evt =>
            {
                _petsTabSearchQuery = evt.newValue ?? "";
                _petsTabTransferError = "";
                _petsTabTransferErrorPetId = "";
                bool empty = string.IsNullOrEmpty(_petsTabSearchQuery);
                placeholder.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
                clearBtn.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
                ResetPetsTabGridScrollPosition();
                ApplyPetsTabFiltersAndEnsureSelection();
                RebuildPetsCardGrid(UiLang);
                RebuildPetsInspector(UiLang);
            });

            return bar;
        }

        private void ClearPetsTabFilters()
        {
            _petsTabTierFilter = 0;
            _petsTabSearchQuery = "";
            _petsTabTransferError = "";
            _petsTabTransferErrorPetId = "";
            _petsTabSearchField?.SetValueWithoutNotify("");
            if (_petsTabSearchPlaceholder != null)
                _petsTabSearchPlaceholder.style.display = DisplayStyle.Flex;
            if (_petsTabSearchClearBtn != null)
                _petsTabSearchClearBtn.style.display = DisplayStyle.None;
            ResetPetsTabGridScrollPosition();
            ApplyPetsTabFilterButtonVisuals();
            ApplyPetsTabFiltersAndEnsureSelection();
            RebuildPetsCardGrid(UiLang);
            RebuildPetsInspector(UiLang);
        }

        private void ApplyPetsTabFilterButtonVisuals()
        {
            if (_petsTabTierButtons == null) return;
            for (int tier = 0; tier < _petsTabTierButtons.Length; tier++)
            {
                var btn = _petsTabTierButtons[tier];
                if (btn == null) continue;
                bool active = _petsTabTierFilter == tier;
                Color tierAccent = tier == 0 ? PetsBorderGold : GetTierHighlightColor(TierIntToRarity(tier));

                if (active)
                {
                    btn.style.backgroundColor = PetsObsidianElevated;
                    btn.style.color = tier == 0 ? PetsGoldText : tierAccent;
                    SetBorderColor(btn.style, tierAccent);
                    btn.style.borderBottomWidth = 2f;
                }
                else
                {
                    btn.style.backgroundColor = PetsObsidianCard;
                    btn.style.color = PetsTextSecondary;
                    SetBorderColor(btn.style, PetsBorderNeutral);
                    btn.style.borderBottomWidth = 1f;
                }
            }
        }

        // =========================================================================
        // 3) Grade de Pets (Coluna Esquerda)
        // =========================================================================
        private void RebuildPetsCardGrid(GameLanguage lang)
        {
            if (_petsTabGridContainer == null) return;
            _petsTabGridContainer.Clear();
            _petsTabCardRefs.Clear();

            if (_petsTabFilterCountLabel != null)
            {
                _petsTabFilterCountLabel.text = $"{_petsTabFilteredEntries.Count} / {_petsTabAllEntries.Count}";
                MarkIfPreLocalized(_petsTabFilterCountLabel, lang);
            }

            if (_petsTabFilteredEntries.Count == 0)
            {
                bool isFilterEmpty = _petsTabAllEntries.Count > 0;
                var emptyWrap = new VisualElement { name = "pets_tab_filter_empty" };
                emptyWrap.style.width = Length.Percent(100);
                emptyWrap.style.paddingTop = 44f;
                emptyWrap.style.paddingBottom = 44f;
                emptyWrap.style.paddingLeft = 20f;
                emptyWrap.style.paddingRight = 20f;
                emptyWrap.style.alignItems = Align.Center;
                emptyWrap.style.justifyContent = Justify.Center;

                var title = new Label(isFilterEmpty
                    ? PetsTabLocalization.GetFilterEmptyTitle(lang)
                    : PetsTabLocalization.GetEmptyStateTitle(lang));
                title.style.fontSize = 15f;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.color = PetsGoldText;
                title.style.marginBottom = 6f;
                MarkIfPreLocalized(title, lang);
                emptyWrap.Add(title);

                var hint = new Label(isFilterEmpty
                    ? PetsTabLocalization.GetFilterEmptyHint(lang)
                    : PetsTabLocalization.GetEmptyStateHint(lang));
                hint.style.fontSize = 11.5f;
                hint.style.color = PetsTextMuted;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.unityTextAlign = TextAnchor.MiddleCenter;
                hint.style.maxWidth = 420f;
                MarkIfPreLocalized(hint, lang);
                emptyWrap.Add(hint);

                if (isFilterEmpty)
                {
                    var clearFiltersBtn = new Button(ClearPetsTabFilters)
                    {
                        name = "btn_pets_clear_filters",
                        text = PetsTabLocalization.GetClearFiltersLabel(lang)
                    };
                    clearFiltersBtn.style.marginTop = 14f;
                    clearFiltersBtn.style.height = 32f;
                    clearFiltersBtn.style.minHeight = 32f;
                    clearFiltersBtn.style.paddingTop = 0f;
                    clearFiltersBtn.style.paddingBottom = 0f;
                    clearFiltersBtn.style.paddingLeft = 16f;
                    clearFiltersBtn.style.paddingRight = 16f;
                    clearFiltersBtn.style.backgroundColor = PetsObsidianElevated;
                    clearFiltersBtn.style.color = PetsGoldText;
                    clearFiltersBtn.style.fontSize = 11.5f;
                    clearFiltersBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                    clearFiltersBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                    SetBorderWidth(clearFiltersBtn.style, 1f);
                    SetBorderColor(clearFiltersBtn.style, PetsBorderGold);
                    SetBorderRadius(clearFiltersBtn.style, 6f);
                    clearFiltersBtn.RegisterCallback<PointerEnterEvent>(_ => clearFiltersBtn.style.backgroundColor = PetsObsidianSelected);
                    clearFiltersBtn.RegisterCallback<PointerLeaveEvent>(_ => clearFiltersBtn.style.backgroundColor = PetsObsidianElevated);
                    MarkIfPreLocalized(clearFiltersBtn, lang);
                    emptyWrap.Add(clearFiltersBtn);
                }

                _petsTabGridContainer.Add(emptyWrap);
                PDDesignSystem.BoostMenuTypography(_petsTabGridContainer);
                return;
            }

            for (int i = 0; i < _petsTabFilteredEntries.Count; i++)
            {
                var entry = _petsTabFilteredEntries[i];
                var card = BuildPetGridCard(entry, lang);
                _petsTabCardRefs[entry.Def.Id] = card;
                _petsTabGridContainer.Add(card);
            }

            PDDesignSystem.BoostMenuTypography(_petsTabGridContainer);
        }

        private VisualElement BuildPetGridCard(PetTabEntry entry, GameLanguage lang)
        {
            var def = entry.Def;
            bool isSelected = string.Equals(def.Id, _selectedPetTabId, StringComparison.OrdinalIgnoreCase);
            Color rarityCol = GetPetAccentColor(def);

            var card = new VisualElement { name = $"pet_card_{def.Id}" };
            card.style.flexDirection = FlexDirection.Column;
            card.style.flexGrow = 1f;
            card.style.flexShrink = 0f;
            card.style.flexBasis = 172f;
            card.style.minWidth = 152f;
            card.style.maxWidth = 220f;
            card.style.marginRight = 8f;
            card.style.marginBottom = 8f;
            card.style.overflow = Overflow.Hidden;
            SetBorderRadius(card.style, 8f);
            card.style.paddingLeft = 8f;
            card.style.paddingRight = 8f;
            card.style.paddingTop = 7f;
            card.style.paddingBottom = 8f;
            card.userData = entry;

            ApplyPetCardVisualState(card, entry, isSelected, hovered: false);

            // Filete luminoso superior pela raridade (ou ouro se equipado)
            var topAccent = new VisualElement { name = "pet_card_top_accent", pickingMode = PickingMode.Ignore };
            topAccent.style.position = Position.Absolute;
            topAccent.style.left = 0f;
            topAccent.style.right = 0f;
            topAccent.style.top = 0f;
            topAccent.style.height = entry.IsEquippedOnSelectedHero ? 3f : 2f;
            topAccent.style.backgroundColor = entry.IsEquippedOnSelectedHero ? PetsBorderGold : rarityCol;
            card.Add(topAccent);

            // Linha superior: Tier + Status / Duplicata
            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginTop = 2f;
            topRow.style.marginBottom = 6f;
            card.Add(topRow);

            var tierPill = BuildMiniBadge($"T{entry.Tier}", rarityCol, rarityCol, lang);
            tierPill.name = $"pet_card_tier_{def.Id}";
            tierPill.style.flexShrink = 0;
            topRow.Add(tierPill);

            var statusGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            statusGroup.style.flexDirection = FlexDirection.Row;
            statusGroup.style.alignItems = Align.Center;
            statusGroup.style.flexShrink = 1;
            statusGroup.style.minWidth = 0;
            topRow.Add(statusGroup);

            if (entry.TotalOwnedCount > 1)
            {
                var dupChip = BuildMiniBadge(
                    PetsTabLocalization.GetDuplicateCountLabel(lang, entry.TotalOwnedCount),
                    PetsBorderNeutral,
                    PetsTextPrimary,
                    lang);
                dupChip.style.flexShrink = 0;
                dupChip.style.marginRight = (entry.IsEquippedOnSelectedHero || entry.OtherOwnerCount > 0 || !string.IsNullOrEmpty(entry.OtherOwnerName)) ? 3f : 0f;
                statusGroup.Add(dupChip);
            }

            if (entry.IsEquippedOnSelectedHero)
            {
                var eqChip = BuildMiniBadge(
                    "✓ " + PetsTabLocalization.GetEquippedBadge(lang),
                    PetsBorderGold,
                    PetsGoldText,
                    lang);
                eqChip.name = $"pet_card_equipped_{def.Id}";
                statusGroup.Add(eqChip);
            }
            else if (entry.OtherOwnerCount > 0 && entry.StoredCount > 0)
            {
                var spareChip = BuildMiniBadge(
                    PetsTabLocalization.GetSpareCopyAvailableBadge(
                        lang,
                        entry.StoredCount,
                        ShortenHeroNameForPetBadge(entry.OtherOwnerName, 8)),
                    PetsPositiveGreen,
                    PetsPositiveGreen,
                    lang);
                spareChip.name = $"pet_card_spare_{def.Id}";
                spareChip.style.maxWidth = 104f;
                spareChip.style.flexShrink = 1;
                statusGroup.Add(spareChip);
            }
            else if (!string.IsNullOrEmpty(entry.OtherOwnerName))
            {
                var otherChip = BuildMiniBadge(
                    PetsTabLocalization.GetEquippedOnOtherBadge(lang, ShortenHeroNameForPetBadge(entry.OtherOwnerName, 10)),
                    PetsCyanAccent,
                    PetsCyanSoft,
                    lang);
                otherChip.name = $"pet_card_other_owner_{def.Id}";
                otherChip.style.maxWidth = 96f;
                otherChip.style.flexShrink = 1;
                statusGroup.Add(otherChip);
            }

            // Palco 2D preto puro para ícone transparente do pet
            var iconWell = new VisualElement { name = $"pet_card_icon_well_{def.Id}", pickingMode = PickingMode.Ignore };
            iconWell.style.height = 104f;
            iconWell.style.width = Length.Percent(100);
            iconWell.style.backgroundColor = PetsPureBlackStage;
            SetBorderWidth(iconWell.style, 1f);
            SetBorderColor(iconWell.style, entry.IsEquippedOnSelectedHero ? PetsBorderGoldMuted : PetsBorderSubtle);
            SetBorderRadius(iconWell.style, 6f);
            SetPadding(iconWell.style, 4f);
            iconWell.style.justifyContent = Justify.Center;
            iconWell.style.alignItems = Align.Center;
            iconWell.style.marginBottom = 7f;
            card.Add(iconWell);

            var petTex = ResolvePetIconTexture(def.Id);
            if (petTex != null)
            {
                var img = new Image
                {
                    image = petTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                iconWell.Add(img);
            }

            // Nome do pet localizado
            string petDisplayName = PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang);
            var nameLbl = new Label(petDisplayName) { name = $"pet_card_name_{def.Id}", pickingMode = PickingMode.Ignore };
            nameLbl.style.fontSize = 12f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = entry.IsEquippedOnSelectedHero ? PetsGoldText : PetsTextPrimary;
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.minHeight = 31f;
            nameLbl.style.marginBottom = 5f;
            nameLbl.style.overflow = Overflow.Hidden;
            MarkIfPreLocalized(nameLbl, lang);
            card.Add(nameLbl);

            // Rodapé: 0 kg + pontos de engaste de gemas (VisualElement dots — zero glifo Unicode!)
            var bottomRow = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomRow.style.flexDirection = FlexDirection.Row;
            bottomRow.style.justifyContent = Justify.SpaceBetween;
            bottomRow.style.alignItems = Align.Center;
            bottomRow.style.marginTop = StyleKeyword.Auto;
            card.Add(bottomRow);

            var weightLbl = new Label("0 kg") { pickingMode = PickingMode.Ignore };
            weightLbl.style.fontSize = 10f;
            weightLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            weightLbl.style.color = PetsCyanSoft;
            MarkIfPreLocalized(weightLbl, lang);
            bottomRow.Add(weightLbl);

            if (def.GemSlots > 0)
            {
                var socketViews = entry.IsEquippedOnSelectedHero && _unit != null
                    ? GemSocketRules.GetSocketViews(_unit, EquipmentSlot.Pet)
                    : null;
                var dots = BuildGemSocketDotsRow(def.GemSlots, socketViews, dotSize: 7f, gap: 3f);
                bottomRow.Add(dots);
            }

            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                bool sel = string.Equals(def.Id, _selectedPetTabId, StringComparison.OrdinalIgnoreCase);
                ApplyPetCardVisualState(card, entry, sel, hovered: true);
            });
            card.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                bool sel = string.Equals(def.Id, _selectedPetTabId, StringComparison.OrdinalIgnoreCase);
                ApplyPetCardVisualState(card, entry, sel, hovered: false);
            });
            card.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                evt.StopPropagation();

                float now = Time.realtimeSinceStartup;
                bool isDoubleClick = string.Equals(_lastPetCardClickedId, def.Id, StringComparison.OrdinalIgnoreCase)
                    && (now - _lastPetCardClickTime) <= PetCardDoubleClickSeconds;
                _lastPetCardClickedId = def.Id;
                _lastPetCardClickTime = now;

                SelectPetCardWithoutScrollReset(def.Id);

                if (isDoubleClick)
                {
                    if (entry.IsEquippedOnSelectedHero)
                        UnequipPetFromPetsTab();
                    else if (entry.StoredCount > 0)
                        EquipPetFromPetsTab(entry);
                    else if (entry.OtherOwnerCount > 0 && entry.OtherOwnerUnit != null)
                        TransferPetFromOtherUnit(entry);
                    else if (!string.IsNullOrEmpty(entry.OtherOwnerName))
                        _feedback?.ShowToast(PetsTabLocalization.GetEquippedOnOtherHint(UiLang, entry.OtherOwnerName), CombatFeedbackStyle.NormalDamage, 2.0f);
                }
            });

            return card;
        }

        private void ApplyPetCardVisualState(VisualElement card, PetTabEntry entry, bool isSelected, bool hovered)
        {
            if (card == null || entry == null || entry.Def == null) return;
            Color rarityCol = GetPetAccentColor(entry.Def);

            if (isSelected)
            {
                card.style.backgroundColor = PetsObsidianSelected;
                SetBorderWidth(card.style, 2f);
                SetBorderColor(card.style, entry.IsEquippedOnSelectedHero ? PetsBorderGold : PetsCyanAccent);
            }
            else if (entry.IsEquippedOnSelectedHero)
            {
                card.style.backgroundColor = hovered ? PetsObsidianElevated : PetsObsidianCard;
                SetBorderWidth(card.style, 1.5f);
                SetBorderColor(card.style, PetsBorderGold);
            }
            else
            {
                card.style.backgroundColor = hovered ? PetsObsidianElevated : PetsObsidianCard;
                SetBorderWidth(card.style, hovered ? 1.5f : 1f);
                SetBorderColor(card.style, hovered ? rarityCol : new Color(rarityCol.r, rarityCol.g, rarityCol.b, 0.58f));
            }
        }

        private void SelectPetCardWithoutScrollReset(string petId)
        {
            if (string.IsNullOrEmpty(petId)) return;
            string prevId = _selectedPetTabId;
            if (!string.Equals(prevId, petId, StringComparison.OrdinalIgnoreCase))
            {
                _petsTabTransferError = "";
                _petsTabTransferErrorPetId = "";
            }
            _selectedPetTabId = petId;

            if (!string.IsNullOrEmpty(prevId) && _petsTabCardRefs.TryGetValue(prevId, out var prevCard) && prevCard.userData is PetTabEntry prevEntry)
                ApplyPetCardVisualState(prevCard, prevEntry, isSelected: false, hovered: false);

            if (_petsTabCardRefs.TryGetValue(petId, out var curCard) && curCard.userData is PetTabEntry curEntry)
                ApplyPetCardVisualState(curCard, curEntry, isSelected: true, hovered: false);

            RebuildPetsInspector(UiLang);
        }

        // =========================================================================
        // 4) Inspetor Direito & Palco 3D / Equipar
        // =========================================================================
        private void RebuildPetsInspector(GameLanguage lang)
        {
            if (_petsTabInspectorHost == null) return;
            _petsTabInspectorHost.Clear();

            var entry = FindSelectedPetEntry();
            if (entry == null || entry.Def == null)
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
                string emptyText = _petsTabAllEntries.Count > 0
                    ? PetsTabLocalization.GetFilterEmptyTitle(lang)
                    : PetsTabLocalization.GetEmptyStateTitle(lang);
                var emptyLbl = new Label(emptyText);
                emptyLbl.style.fontSize = 14f;
                emptyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                emptyLbl.style.color = PetsTextMuted;
                emptyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                emptyLbl.style.marginTop = 48f;
                emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                MarkIfPreLocalized(emptyLbl, lang);
                _petsTabInspectorHost.Add(emptyLbl);
                PDDesignSystem.BoostMenuTypography(_petsTabInspectorHost);
                return;
            }

            var def = entry.Def;
            Color accent = GetPetAccentColor(def);
            var equippedDef = ResolveSelectedHeroEquippedPetDef();
            bool viewingEquipped = equippedDef != null && string.Equals(equippedDef.Id, def.Id, StringComparison.OrdinalIgnoreCase);

            // Palco 3D interativo fixo no topo do inspetor (fora do ScrollView)
            _petsTabInspectorHost.Add(BuildPetInspectorStage(entry, accent, lang));

            // Barra compacta de identidade, raridade, peso zero e selo protegido (fora do ScrollView)
            _petsTabInspectorHost.Add(BuildPetInspectorIdentityBar(entry, accent, lang));

            // Dashboard rolável em 2 colunas lado a lado: Atributos vs Passiva + Engastes
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "pets_tab_inspector_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 0.85f;
            scroll.style.flexShrink = 1f;
            scroll.style.minWidth = 0;
            scroll.style.minHeight = 148f;
            scroll.style.marginTop = 8f;
            scroll.style.paddingRight = 4f;
            _petsTabInspectorHost.Add(scroll);

            var detailsCols = new VisualElement { name = "pets_inspector_details_columns" };
            detailsCols.style.flexDirection = FlexDirection.Row;
            detailsCols.style.flexWrap = Wrap.Wrap;
            detailsCols.style.alignItems = Align.FlexStart;
            detailsCols.style.minWidth = 0;
            scroll.Add(detailsCols);

            var statsCol = new VisualElement { name = "pets_inspector_stats_col" };
            statsCol.style.flexGrow = 54f;
            statsCol.style.flexShrink = 1f;
            statsCol.style.flexBasis = 240f;
            statsCol.style.minWidth = 220f;
            statsCol.style.marginRight = 8f;
            statsCol.style.marginBottom = 4f;
            statsCol.Add(BuildPetStatsComparisonSection(def, equippedDef, viewingEquipped, lang));
            detailsCols.Add(statsCol);

            var traitsCol = new VisualElement { name = "pets_inspector_traits_col" };
            traitsCol.style.flexGrow = 44f;
            traitsCol.style.flexShrink = 1f;
            traitsCol.style.flexBasis = 210f;
            traitsCol.style.minWidth = 200f;
            traitsCol.style.flexDirection = FlexDirection.Column;
            traitsCol.Add(BuildPetUniquePassiveCard(entry, lang));
            traitsCol.Add(BuildPetGemSocketsSection(entry, lang));
            detailsCols.Add(traitsCol);

            // Botão de ação primário fixado na base do inspetor
            _petsTabInspectorHost.Add(BuildPetPrimaryActionFooter(entry, lang));

            PDDesignSystem.BoostMenuTypography(_petsTabInspectorHost);
        }

        private VisualElement BuildPetInspectorIdentityBar(PetTabEntry entry, Color accent, GameLanguage lang)
        {
            var def = entry.Def;
            var bar = new VisualElement { name = "pets_inspector_identity_bar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.marginTop = 8f;
            bar.style.paddingLeft = 10f;
            bar.style.paddingRight = 10f;
            bar.style.paddingTop = 6f;
            bar.style.paddingBottom = 6f;
            bar.style.backgroundColor = PetsObsidianCard;
            SetBorderWidth(bar.style, 1f);
            SetBorderColor(bar.style, PetsBorderSubtle);
            bar.style.borderBottomWidth = 1f;
            bar.style.borderBottomColor = PetsBorderGoldMuted;
            SetBorderRadius(bar.style, 7f);
            bar.style.flexShrink = 0;

            var leftBlock = new VisualElement { pickingMode = PickingMode.Ignore };
            leftBlock.style.flexDirection = FlexDirection.Column;
            leftBlock.style.flexShrink = 1;
            leftBlock.style.minWidth = 0;
            leftBlock.style.marginRight = 10f;
            bar.Add(leftBlock);

            string petDisplayName = PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang);
            var titleLbl = new Label(petDisplayName) { name = "pets_inspector_title" };
            titleLbl.style.fontSize = 18f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = entry.IsEquippedOnSelectedHero ? PetsGoldText : PetsTextPrimary;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            MarkIfPreLocalized(titleLbl, lang);
            leftBlock.Add(titleLbl);

            var metaLbl = new Label(PetsTabLocalization.GetMetaWeightSpaceLine(lang)) { name = "pets_inspector_meta" };
            metaLbl.style.fontSize = 10.5f;
            metaLbl.style.color = PetsCyanSoft;
            metaLbl.style.marginTop = 1f;
            metaLbl.style.whiteSpace = WhiteSpace.Normal;
            MarkIfPreLocalized(metaLbl, lang);
            leftBlock.Add(metaLbl);

            var pillsRow = new VisualElement { name = "pets_inspector_badges" };
            pillsRow.style.flexDirection = FlexDirection.Row;
            pillsRow.style.flexWrap = Wrap.Wrap;
            pillsRow.style.alignItems = Align.Center;
            pillsRow.style.justifyContent = Justify.FlexEnd;
            pillsRow.style.flexShrink = 1;
            bar.Add(pillsRow);

            var rarityChip = BuildMiniBadge(FormatPetRarityLocalized(def.RarityTier, lang).ToUpperInvariant(), accent, accent, lang);
            rarityChip.style.marginRight = 5f;
            rarityChip.style.marginTop = 2f;
            rarityChip.style.marginBottom = 2f;
            pillsRow.Add(rarityChip);

            var tierChip = BuildMiniBadge($"T{entry.Tier}", PetsBorderGoldMuted, PetsGoldText, lang);
            tierChip.style.marginRight = 5f;
            tierChip.style.marginTop = 2f;
            tierChip.style.marginBottom = 2f;
            pillsRow.Add(tierChip);

            if (def.RequiredLevel > 1)
            {
                var lvChip = BuildMiniBadge(PetsTabLocalization.GetLevelShortBadge(lang, def.RequiredLevel), PetsBorderNeutral, PetsTextSecondary, lang);
                lvChip.style.marginRight = 5f;
                lvChip.style.marginTop = 2f;
                lvChip.style.marginBottom = 2f;
                pillsRow.Add(lvChip);
            }

            if (entry.TotalOwnedCount > 1)
            {
                var dupChip = BuildMiniBadge(
                    PetsTabLocalization.GetDuplicateCountLabel(lang, entry.TotalOwnedCount),
                    PetsCyanAccent,
                    PetsCyanSoft,
                    lang);
                dupChip.style.marginRight = 5f;
                dupChip.style.marginTop = 2f;
                dupChip.style.marginBottom = 2f;
                pillsRow.Add(dupChip);
            }

            if (entry.OtherOwnerCount > 0 && entry.StoredCount > 0)
            {
                var sparePill = BuildMiniBadge(
                    PetsTabLocalization.GetSpareCopyAvailableBadge(lang, entry.StoredCount, entry.OtherOwnerName),
                    PetsPositiveGreen,
                    PetsPositiveGreen,
                    lang);
                sparePill.name = "pets_inspector_spare_badge";
                sparePill.style.marginRight = 5f;
                sparePill.style.marginTop = 2f;
                sparePill.style.marginBottom = 2f;
                pillsRow.Add(sparePill);
            }

            var sealWrap = new VisualElement { name = "pets_inspector_protected_seal", pickingMode = PickingMode.Ignore };
            sealWrap.style.flexDirection = FlexDirection.Row;
            sealWrap.style.alignItems = Align.Center;
            sealWrap.style.marginTop = 2f;
            sealWrap.style.marginBottom = 2f;
            sealWrap.style.paddingLeft = 7f;
            sealWrap.style.paddingRight = 7f;
            sealWrap.style.paddingTop = 2f;
            sealWrap.style.paddingBottom = 2f;
            sealWrap.style.backgroundColor = PetsObsidianPill;
            SetBorderWidth(sealWrap.style, 1f);
            SetBorderColor(sealWrap.style, PetsBorderGoldMuted);
            SetBorderRadius(sealWrap.style, 4f);
            var sealLbl = new Label("✦ " + PetsTabLocalization.GetProtectedSealLabel(lang)) { pickingMode = PickingMode.Ignore };
            sealLbl.style.fontSize = 9.5f;
            sealLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            sealLbl.style.color = PetsGoldText;
            sealLbl.style.whiteSpace = WhiteSpace.NoWrap;
            MarkIfPreLocalized(sealLbl, lang);
            sealWrap.Add(sealLbl);
            pillsRow.Add(sealWrap);

            return bar;
        }

        private VisualElement BuildPetInspectorStage(PetTabEntry entry, Color accent, GameLanguage lang)
        {
            var def = entry.Def;
            var stage = new VisualElement { name = "pets_inspector_stage" };
            stage.style.position = Position.Relative;
            stage.style.flexGrow = 1.25f;
            stage.style.flexShrink = 1f;
            stage.style.minHeight = 280f;
            stage.style.maxHeight = 440f;
            stage.style.width = Length.Percent(100);
            stage.style.backgroundColor = PetsPureBlackStage;
            SetBorderWidth(stage.style, 1.5f);
            SetBorderColor(stage.style, entry.IsEquippedOnSelectedHero ? PetsBorderGold : accent);
            SetBorderRadius(stage.style, 8f);
            stage.style.overflow = Overflow.Hidden;
            stage.style.justifyContent = Justify.Center;
            stage.style.alignItems = Align.Center;

            // Ornamento sutil de pedestal obsidiana + anel dourado (sem dominante azulada)
            var pedestalPainter = new VisualElement { pickingMode = PickingMode.Ignore };
            pedestalPainter.style.position = Position.Absolute;
            pedestalPainter.style.left = 0f;
            pedestalPainter.style.right = 0f;
            pedestalPainter.style.top = 0f;
            pedestalPainter.style.bottom = 0f;
            Color ringColor = entry.IsEquippedOnSelectedHero ? PetsBorderGold : accent;
            pedestalPainter.generateVisualContent += ctx => PaintObsidianPetStageRings(ctx.painter2D, pedestalPainter.contentRect, ringColor);
            stage.Add(pedestalPainter);

            bool has3D = false;
            VisualElement viewport = null;
            try
            {
                var opts = Item3DViewportOptions.CreateDefault(PetsTab3DOwnerKey, ringColor);
                opts.LightingPreset = Item3DLightingPreset.StudioNeutral;
                opts.Interactive = true;
                opts.ShowCompactToolbar = true;
                opts.ShowBadge = false;
                opts.ShowStudioBackdrop = false; // mantém fundo preto puro #000000 sem tom azulado
                opts.FillViewportCrop = false;
                opts.InitialZoomMultiplier = 0.78f;
                opts.ImageElementName = "pets_tab_3d_viewport_image";
                opts.OnExpandRequested = () => Item3DFullInspectorModal.OpenItem(def, ringColor);
                viewport = Item3DViewportFactory.TryCreateInteractive3DViewport(def, opts);
            }
            catch
            {
                viewport = null;
            }

            if (viewport != null)
            {
                has3D = true;
                stage.Add(viewport);
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
                var tex = ResolvePetIconTexture(def.Id);
                if (tex != null)
                {
                    var fallbackImg = new Image
                    {
                        name = "pets_inspector_2d_fallback",
                        image = tex,
                        scaleMode = ScaleMode.ScaleToFit,
                        pickingMode = PickingMode.Ignore
                    };
                    fallbackImg.style.width = 240f;
                    fallbackImg.style.height = 240f;
                    stage.Add(fallbackImg);
                }
            }

            // Selo de status no canto inferior esquerdo do palco
            if (entry.IsEquippedOnSelectedHero || entry.OtherOwnerCount > 0 || !string.IsNullOrEmpty(entry.OtherOwnerName))
            {
                string statusText;
                Color stBorder;
                Color stText;
                if (entry.IsEquippedOnSelectedHero)
                {
                    statusText = "✓ " + PetsTabLocalization.GetEquippedBadge(lang);
                    stBorder = PetsBorderGold;
                    stText = PetsGoldText;
                }
                else if (entry.OtherOwnerCount > 0 && entry.StoredCount > 0)
                {
                    statusText = PetsTabLocalization.GetSpareCopyAvailableBadge(lang, entry.StoredCount, entry.OtherOwnerName);
                    stBorder = PetsPositiveGreen;
                    stText = PetsPositiveGreen;
                }
                else
                {
                    statusText = PetsTabLocalization.GetEquippedOnOtherBadge(lang, entry.OtherOwnerName);
                    stBorder = PetsCyanAccent;
                    stText = PetsCyanSoft;
                }

                var stBadge = BuildMiniBadge(statusText, stBorder, stText, lang);
                stBadge.name = "pets_inspector_stage_status_badge";
                stBadge.style.position = Position.Absolute;
                stBadge.style.left = 8f;
                stBadge.style.bottom = 8f;
                stBadge.style.maxWidth = 260f;
                stage.Add(stBadge);
            }

            // Botão [360°] para abrir o estúdio completo
            bool canExpand3D = has3D || Item3DModelResolver.HasUi3DPreview(def);
            if (canExpand3D)
            {
                var expandBtn = new Button(() => Item3DFullInspectorModal.OpenItem(def, ringColor))
                {
                    name = "pets_inspector_360_btn",
                    text = "360°",
                    tooltip = PetsTabLocalization.GetInspect3DButtonLabel(lang)
                };
                expandBtn.style.position = Position.Absolute;
                expandBtn.style.right = 8f;
                expandBtn.style.top = 8f;
                expandBtn.style.height = 26f;
                expandBtn.style.minHeight = 26f;
                expandBtn.style.paddingTop = 0f;
                expandBtn.style.paddingBottom = 0f;
                expandBtn.style.paddingLeft = 10f;
                expandBtn.style.paddingRight = 10f;
                expandBtn.style.marginTop = 0f;
                expandBtn.style.marginBottom = 0f;
                expandBtn.style.backgroundColor = PetsObsidianElevated;
                expandBtn.style.color = PetsCyanAccent;
                expandBtn.style.fontSize = 11f;
                expandBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                expandBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                SetBorderWidth(expandBtn.style, 1f);
                SetBorderColor(expandBtn.style, PetsCyanAccent);
                SetBorderRadius(expandBtn.style, 5f);
                MarkIfPreLocalized(expandBtn, lang);
                stage.Add(expandBtn);
            }

            return stage;
        }

        private VisualElement BuildPetStatsComparisonSection(
            ItemDefinition candidate,
            ItemDefinition equipped,
            bool viewingEquipped,
            GameLanguage lang)
        {
            var section = new VisualElement { name = "pets_inspector_stats_section" };
            section.style.marginTop = 0f;
            section.style.paddingTop = 8f;
            section.style.paddingBottom = 8f;
            section.style.paddingLeft = 10f;
            section.style.paddingRight = 10f;
            section.style.backgroundColor = PetsObsidianCard;
            SetBorderWidth(section.style, 1f);
            SetBorderColor(section.style, PetsBorderSubtle);
            SetBorderRadius(section.style, 7f);

            var hdr = new VisualElement { pickingMode = PickingMode.Ignore };
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 6f;
            section.Add(hdr);

            var title = new Label(PetsTabLocalization.GetStatsSectionTitle(lang));
            title.style.fontSize = 11f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = PetsGoldText;
            title.style.letterSpacing = 0.6f;
            MarkIfPreLocalized(title, lang);
            hdr.Add(title);

            if (!viewingEquipped && equipped != null)
            {
                string equippedLocName = PetsTabLocalization.ResolveLocalizedPetDisplayName(equipped, lang);
                var cmpLbl = new Label($"vs {TruncateShort(equippedLocName, 20)}");
                cmpLbl.style.fontSize = 10f;
                cmpLbl.style.color = PetsTextMuted;
                MarkIfPreLocalized(cmpLbl, lang);
                hdr.Add(cmpLbl);
            }

            var eq = equipped;
            var allSpecs = new[]
            {
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "ATK"), candidate.BonusAtk, eq != null ? eq.BonusAtk : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "MAG"), candidate.BonusMag, eq != null ? eq.BonusMag : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "DEF"), candidate.BonusDef, eq != null ? eq.BonusDef : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "MDEF"), candidate.BonusMDef, eq != null ? eq.BonusMDef : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "HP"), candidate.BonusMaxHp, eq != null ? eq.BonusMaxHp : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "MP"), candidate.BonusMaxMp, eq != null ? eq.BonusMaxMp : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "VEL"), candidate.BonusSpeed, eq != null ? eq.BonusSpeed : 0f, false),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "CRIT"), candidate.BonusCritChance * 100f, eq != null ? eq.BonusCritChance * 100f : 0f, true),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "ACC"), candidate.BonusHitChance * 100f, eq != null ? eq.BonusHitChance * 100f : 0f, true),
                new PetStatRowSpec(PetsTabLocalization.GetStatShortLabel(lang, "RANGE"), candidate.BonusRange, eq != null ? eq.BonusRange : 0f, false)
            };

            var grid = new VisualElement { name = "pets_inspector_stats_grid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.SpaceBetween;
            section.Add(grid);

            int shown = 0;
            for (int i = 0; i < allSpecs.Length; i++)
            {
                var spec = allSpecs[i];
                bool relevant = Math.Abs(spec.Value) > 0.01f || (!viewingEquipped && Math.Abs(spec.EquippedValue) > 0.01f);
                if (!relevant) continue;
                grid.Add(BuildPetStatCell(spec, showDelta: !viewingEquipped, lang));
                shown++;
            }

            if (shown == 0)
            {
                for (int i = 0; i < 3; i++)
                    grid.Add(BuildPetStatCell(allSpecs[i], showDelta: false, lang));
            }

            return section;
        }

        private static VisualElement BuildPetStatCell(PetStatRowSpec spec, bool showDelta, GameLanguage lang)
        {
            var cell = new VisualElement { pickingMode = PickingMode.Ignore };
            cell.style.width = Length.Percent(48.8f);
            cell.style.flexDirection = FlexDirection.Row;
            cell.style.justifyContent = Justify.SpaceBetween;
            cell.style.alignItems = Align.Center;
            cell.style.backgroundColor = PetsObsidianPill;
            SetBorderWidth(cell.style, 1f);
            SetBorderColor(cell.style, PetsBorderSubtle);
            SetBorderRadius(cell.style, 5f);
            cell.style.paddingLeft = 8f;
            cell.style.paddingRight = 7f;
            cell.style.paddingTop = 4f;
            cell.style.paddingBottom = 4f;
            cell.style.marginBottom = 4f;

            var lbl = new Label(spec.Label) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 10.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = PetsTextSecondary;
            MarkIfPreLocalized(lbl, lang);
            cell.Add(lbl);

            var vals = new VisualElement { pickingMode = PickingMode.Ignore };
            vals.style.flexDirection = FlexDirection.Row;
            vals.style.alignItems = Align.Center;

            string valStr = spec.IsPercent
                ? $"+{spec.Value:0.#}%"
                : (spec.Value >= 0f ? $"+{Mathf.RoundToInt(spec.Value)}" : Mathf.RoundToInt(spec.Value).ToString(CultureInfo.InvariantCulture));
            if (Math.Abs(spec.Value) <= 0.01f)
                valStr = spec.IsPercent ? "0%" : "0";

            var valLbl = new Label(valStr) { pickingMode = PickingMode.Ignore };
            valLbl.style.fontSize = 11.5f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = Math.Abs(spec.Value) > 0.01f ? PetsTextPrimary : PetsTextMuted;
            MarkIfPreLocalized(valLbl, lang);
            vals.Add(valLbl);

            if (showDelta)
            {
                float delta = spec.Value - spec.EquippedValue;
                if (Math.Abs(delta) > (spec.IsPercent ? 0.05f : 0.4f))
                {
                    bool pos = delta > 0f;
                    string deltaText = spec.IsPercent
                        ? (pos ? $" (+{delta:0.#}%)" : $" ({delta:0.#}%)")
                        : (pos ? $" (+{Mathf.RoundToInt(delta)})" : $" ({Mathf.RoundToInt(delta)})");
                    var dLbl = new Label(deltaText) { pickingMode = PickingMode.Ignore };
                    dLbl.style.fontSize = 10f;
                    dLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    dLbl.style.color = pos ? PetsPositiveGreen : PetsNegativeRed;
                    MarkIfPreLocalized(dLbl, lang);
                    vals.Add(dLbl);
                }
            }

            cell.Add(vals);
            return cell;
        }

        private static VisualElement BuildPetUniquePassiveCard(PetTabEntry entry, GameLanguage lang)
        {
            var passive = entry.Passive ?? PetPassiveEffectsSystem.GetForPet(entry.Def.Id);

            var card = new VisualElement { name = "pets_inspector_passive_card" };
            card.style.marginTop = 0f;
            card.style.paddingLeft = 11f;
            card.style.paddingRight = 10f;
            card.style.paddingTop = 8f;
            card.style.paddingBottom = 8f;
            card.style.backgroundColor = PetsObsidianCard;
            SetBorderWidth(card.style, 1f);
            SetBorderColor(card.style, PetsBorderGoldMuted);
            card.style.borderLeftWidth = 3f;
            card.style.borderLeftColor = PetsBorderGold;
            SetBorderRadius(card.style, 6f);

            var hdr = new Label("✦ " + PetsTabLocalization.GetPassiveSectionTitle(lang));
            hdr.style.fontSize = 10.5f;
            hdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            hdr.style.color = PetsGoldText;
            hdr.style.letterSpacing = 0.6f;
            hdr.style.marginBottom = 3f;
            MarkIfPreLocalized(hdr, lang);
            card.Add(hdr);

            if (passive != null)
            {
                string passiveName = PetsTabLocalization.GetPassiveName(entry.Def.Id, lang, passive.NamePt);
                var pName = new Label(passiveName) { name = "pets_inspector_passive_name" };
                pName.style.fontSize = 12.5f;
                pName.style.unityFontStyleAndWeight = FontStyle.Bold;
                pName.style.color = PetsTextPrimary;
                pName.style.whiteSpace = WhiteSpace.Normal;
                MarkIfPreLocalized(pName, lang);
                card.Add(pName);

                string passiveDesc = PetsTabLocalization.GetPassiveDescription(entry.Def.Id, lang, passive.DescriptionPt);
                var pDesc = new Label(passiveDesc) { name = "pets_inspector_passive_desc" };
                pDesc.style.fontSize = 11f;
                pDesc.style.color = PetsCyanSoft;
                pDesc.style.marginTop = 2f;
                pDesc.style.whiteSpace = WhiteSpace.Normal;
                MarkIfPreLocalized(pDesc, lang);
                card.Add(pDesc);
            }
            else
            {
                var noneLbl = new Label(PetsTabLocalization.GetNoPassiveLabel(lang));
                noneLbl.style.fontSize = 11f;
                noneLbl.style.color = PetsTextMuted;
                noneLbl.style.whiteSpace = WhiteSpace.Normal;
                MarkIfPreLocalized(noneLbl, lang);
                card.Add(noneLbl);
            }

            return card;
        }

        private VisualElement BuildPetGemSocketsSection(PetTabEntry entry, GameLanguage lang)
        {
            var def = entry.Def;
            var card = new VisualElement { name = "pets_inspector_gems_card" };
            card.style.marginTop = 8f;
            card.style.marginBottom = 0f;
            card.style.paddingLeft = 10f;
            card.style.paddingRight = 10f;
            card.style.paddingTop = 8f;
            card.style.paddingBottom = 8f;
            card.style.backgroundColor = PetsObsidianCard;
            SetBorderWidth(card.style, 1f);
            SetBorderColor(card.style, PetsBorderSubtle);
            SetBorderRadius(card.style, 6f);

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.flexWrap = Wrap.Wrap;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            card.Add(topRow);

            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.style.marginRight = 6f;
            left.style.marginTop = 2f;
            left.style.marginBottom = 2f;
            topRow.Add(left);

            var title = new Label(PetsTabLocalization.GetGemsSectionTitle(lang));
            title.style.fontSize = 10.5f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = PetsGoldText;
            title.style.letterSpacing = 0.6f;
            title.style.marginRight = 8f;
            MarkIfPreLocalized(title, lang);
            left.Add(title);

            var socketViews = entry.IsEquippedOnSelectedHero && _unit != null
                ? GemSocketRules.GetSocketViews(_unit, EquipmentSlot.Pet)
                : null;

            if (def.GemSlots > 0)
            {
                left.Add(BuildGemSocketDotsRow(def.GemSlots, socketViews, dotSize: 11f, gap: 5f));

                int filled = 0;
                if (socketViews != null)
                {
                    for (int i = 0; i < socketViews.Count; i++)
                    {
                        if (socketViews[i] != null && !socketViews[i].IsEmpty) filled++;
                    }
                }

                string summary = entry.IsEquippedOnSelectedHero
                    ? $"{filled}/{def.GemSlots}"
                    : PetsTabLocalization.GetSlotSummaryTag(lang, def.GemSlots);
                var sumLbl = new Label(summary);
                sumLbl.style.fontSize = 10.5f;
                sumLbl.style.color = PetsTextSecondary;
                sumLbl.style.marginLeft = 8f;
                MarkIfPreLocalized(sumLbl, lang);
                left.Add(sumLbl);
            }
            else
            {
                var noGemLbl = new Label(PetsTabLocalization.GetSlotSummaryTag(lang, 0));
                noGemLbl.style.fontSize = 10.5f;
                noGemLbl.style.color = PetsTextMuted;
                MarkIfPreLocalized(noGemLbl, lang);
                left.Add(noGemLbl);
            }

            if (entry.IsEquippedOnSelectedHero && def.GemSlots > 0)
            {
                var openGemsBtn = new Button(() => OpenGemSocketOverlay(EquipmentSlot.Pet))
                {
                    name = "pets_inspector_open_gems_btn",
                    text = "✦ " + PetsTabLocalization.GetOpenGemSocketsButtonLabel(lang)
                };
                openGemsBtn.style.height = 26f;
                openGemsBtn.style.minHeight = 26f;
                openGemsBtn.style.paddingTop = 0f;
                openGemsBtn.style.paddingBottom = 0f;
                openGemsBtn.style.paddingLeft = 10f;
                openGemsBtn.style.paddingRight = 10f;
                openGemsBtn.style.marginTop = 2f;
                openGemsBtn.style.marginBottom = 2f;
                openGemsBtn.style.backgroundColor = PetsObsidianElevated;
                openGemsBtn.style.color = PetsCyanAccent;
                openGemsBtn.style.fontSize = 10.5f;
                openGemsBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                openGemsBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                SetBorderWidth(openGemsBtn.style, 1f);
                SetBorderColor(openGemsBtn.style, PetsCyanAccent);
                SetBorderRadius(openGemsBtn.style, 5f);
                MarkIfPreLocalized(openGemsBtn, lang);
                topRow.Add(openGemsBtn);
            }

            return card;
        }

        private VisualElement BuildPetPrimaryActionFooter(PetTabEntry entry, GameLanguage lang)
        {
            var footer = new VisualElement { name = "pets_inspector_action_footer" };
            footer.style.marginTop = 8f;
            footer.style.paddingTop = 8f;
            footer.style.borderTopWidth = 1f;
            footer.style.borderTopColor = PetsBorderSubtle;
            footer.style.flexShrink = 0;

            bool showError = !string.IsNullOrEmpty(_petsTabTransferError)
                && (string.IsNullOrEmpty(_petsTabTransferErrorPetId)
                    || string.Equals(_petsTabTransferErrorPetId, entry.Def.Id, StringComparison.OrdinalIgnoreCase));
            if (showError)
            {
                var errBanner = new VisualElement { name = "pets_inspector_transfer_error_banner", pickingMode = PickingMode.Ignore };
                errBanner.style.backgroundColor = PetsErrorBg;
                errBanner.style.paddingLeft = 9f;
                errBanner.style.paddingRight = 9f;
                errBanner.style.paddingTop = 6f;
                errBanner.style.paddingBottom = 6f;
                errBanner.style.marginBottom = 7f;
                SetBorderWidth(errBanner.style, 1f);
                SetBorderColor(errBanner.style, PetsNegativeRed);
                SetBorderRadius(errBanner.style, 5f);

                var errLbl = new Label(_petsTabTransferError)
                {
                    name = "pets_inspector_transfer_error_label",
                    pickingMode = PickingMode.Ignore
                };
                errLbl.style.fontSize = 11f;
                errLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                errLbl.style.color = PetsErrorText;
                errLbl.style.whiteSpace = WhiteSpace.Normal;
                MarkIfPreLocalized(errLbl, lang);
                errBanner.Add(errLbl);
                footer.Add(errBanner);
            }

            if (entry.IsEquippedOnSelectedHero)
            {
                var unequipBtn = new Button(UnequipPetFromPetsTab)
                {
                    name = "pets_inspector_unequip_btn",
                    text = PetsTabLocalization.GetUnequipButtonLabel(lang)
                };
                unequipBtn.style.height = 38f;
                unequipBtn.style.minHeight = 38f;
                unequipBtn.style.backgroundColor = PetsObsidianElevated;
                unequipBtn.style.color = PetsUnequipText;
                unequipBtn.style.fontSize = 13f;
                unequipBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                unequipBtn.style.letterSpacing = 0.8f;
                SetBorderWidth(unequipBtn.style, 1.5f);
                SetBorderColor(unequipBtn.style, PetsUnequipBorder);
                SetBorderRadius(unequipBtn.style, 7f);
                unequipBtn.RegisterCallback<PointerEnterEvent>(_ => unequipBtn.style.backgroundColor = PetsObsidianSelected);
                unequipBtn.RegisterCallback<PointerLeaveEvent>(_ => unequipBtn.style.backgroundColor = PetsObsidianElevated);
                MarkIfPreLocalized(unequipBtn, lang);
                footer.Add(unequipBtn);
            }
            else if (entry.StoredCount > 0)
            {
                var equipBtn = new Button(() => EquipPetFromPetsTab(entry))
                {
                    name = "pets_inspector_equip_btn",
                    text = "★ " + PetsTabLocalization.GetEquipButtonLabel(lang)
                };
                equipBtn.style.height = 38f;
                equipBtn.style.minHeight = 38f;
                equipBtn.style.backgroundColor = PetsGoldButtonFill;
                equipBtn.style.color = PetsGoldButtonText;
                equipBtn.style.fontSize = 13f;
                equipBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                equipBtn.style.letterSpacing = 0.8f;
                SetBorderWidth(equipBtn.style, 1.5f);
                SetBorderColor(equipBtn.style, PetsGoldText);
                SetBorderRadius(equipBtn.style, 7f);
                equipBtn.RegisterCallback<PointerEnterEvent>(_ => equipBtn.style.backgroundColor = PetsGoldButtonHover);
                equipBtn.RegisterCallback<PointerLeaveEvent>(_ => equipBtn.style.backgroundColor = PetsGoldButtonFill);
                MarkIfPreLocalized(equipBtn, lang);
                footer.Add(equipBtn);
            }
            else if (entry.OtherOwnerCount > 0 && entry.OtherOwnerUnit != null)
            {
                string ownerName = string.IsNullOrWhiteSpace(entry.OtherOwnerName)
                    ? GetPetTabHeroDisplayName(entry.OtherOwnerUnit)
                    : entry.OtherOwnerName;
                var transferBtn = new Button(() => TransferPetFromOtherUnit(entry))
                {
                    name = "pets_inspector_transfer_btn",
                    text = "★ " + PetsTabLocalization.GetTransferFromOtherButtonLabel(lang, ownerName)
                };
                transferBtn.style.minHeight = 38f;
                transferBtn.style.paddingLeft = 10f;
                transferBtn.style.paddingRight = 10f;
                transferBtn.style.paddingTop = 6f;
                transferBtn.style.paddingBottom = 6f;
                transferBtn.style.backgroundColor = PetsGoldButtonFill;
                transferBtn.style.color = PetsGoldButtonText;
                transferBtn.style.fontSize = 12f;
                transferBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                transferBtn.style.letterSpacing = 0.4f;
                transferBtn.style.whiteSpace = WhiteSpace.Normal;
                transferBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                SetBorderWidth(transferBtn.style, 1.5f);
                SetBorderColor(transferBtn.style, PetsGoldText);
                SetBorderRadius(transferBtn.style, 7f);
                transferBtn.RegisterCallback<PointerEnterEvent>(_ => transferBtn.style.backgroundColor = PetsGoldButtonHover);
                transferBtn.RegisterCallback<PointerLeaveEvent>(_ => transferBtn.style.backgroundColor = PetsGoldButtonFill);
                MarkIfPreLocalized(transferBtn, lang);
                footer.Add(transferBtn);
            }
            else
            {
                var lockedBtn = new Button()
                {
                    name = "pets_inspector_locked_btn",
                    text = PetsTabLocalization.GetEquippedOnOtherHint(lang, entry.OtherOwnerName)
                };
                lockedBtn.SetEnabled(false);
                lockedBtn.style.minHeight = 38f;
                lockedBtn.style.paddingLeft = 10f;
                lockedBtn.style.paddingRight = 10f;
                lockedBtn.style.backgroundColor = PetsObsidianPill;
                lockedBtn.style.color = PetsTextMuted;
                lockedBtn.style.fontSize = 11f;
                lockedBtn.style.whiteSpace = WhiteSpace.Normal;
                SetBorderWidth(lockedBtn.style, 1f);
                SetBorderColor(lockedBtn.style, PetsBorderNeutral);
                SetBorderRadius(lockedBtn.style, 7f);
                MarkIfPreLocalized(lockedBtn, lang);
                footer.Add(lockedBtn);
            }

            return footer;
        }

        // =========================================================================
        // 5) Estado Vazio (0 pets)
        // =========================================================================
        private VisualElement BuildPetsEmptyState(GameLanguage lang)
        {
            var wrap = new VisualElement { name = "pets_tab_empty_state" };
            wrap.style.flexGrow = 1;
            wrap.style.justifyContent = Justify.Center;
            wrap.style.alignItems = Align.Center;
            wrap.style.marginTop = 0f;
            wrap.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(wrap.style, 1f);
            SetBorderColor(wrap.style, PetsBorderSubtle);
            SetBorderRadius(wrap.style, 8f);
            SetPadding(wrap.style, 32f);

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.style.width = 76f;
            emblem.style.height = 76f;
            emblem.style.backgroundColor = PetsPureBlackStage;
            SetBorderWidth(emblem.style, 1.5f);
            SetBorderColor(emblem.style, PetsBorderGoldMuted);
            SetBorderRadius(emblem.style, 38f);
            SetPadding(emblem.style, 14f);
            emblem.style.justifyContent = Justify.Center;
            emblem.style.alignItems = Align.Center;
            emblem.style.marginBottom = 14f;

            var tex = Resources.Load<Texture2D>(PetsFallbackIconResource) ?? LoadPetsTabIconTexture();
            if (tex != null)
            {
                var img = new Image
                {
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    tintColor = PetsGoldText,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                emblem.Add(img);
            }
            wrap.Add(emblem);

            var title = new Label(PetsTabLocalization.GetEmptyStateTitle(lang));
            title.style.fontSize = 18f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = PetsGoldText;
            title.style.marginBottom = 6f;
            MarkIfPreLocalized(title, lang);
            wrap.Add(title);

            var hint = new Label(PetsTabLocalization.GetEmptyStateHint(lang));
            hint.style.fontSize = 12.5f;
            hint.style.color = PetsTextSecondary;
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.maxWidth = 460f;
            hint.style.marginBottom = 14f;
            MarkIfPreLocalized(hint, lang);
            wrap.Add(hint);

            wrap.Add(BuildPetsHeaderPill(
                "pets_empty_zero_cost_pill",
                PetsTabLocalization.GetZeroWeightSpaceBadge(lang),
                PetsCyanAccent,
                PetsCyanAccent,
                lang,
                out _));

            return wrap;
        }

        // =========================================================================
        // 6) Ações Equipar / Desequipar / Transferir
        // =========================================================================
        private static readonly string[] GemOrBagFullKeywords =
        {
            "gema",
            "gem",
            "engast",
            "mochila",
            "bolsa",
            "espaço",
            "espaco",
            "space",
            "full",
            "cheia",
            "grid",
            "peso",
            "weight"
        };

        private void EquipPetFromPetsTab(PetTabEntry entry)
        {
            if (entry == null || entry.Def == null || _unit == null) return;
            var def = entry.Def;
            var lang = UiLang;
            var inv = _inventory ?? ResolveSession()?.Inventory;
            _petsTabTransferError = "";
            _petsTabTransferErrorPetId = "";
            SavePetsTabGridScrollPosition();

            bool preCheckFailed = false;
            if (inv != null && inv.GetCount(def.Id) > 0 && !string.IsNullOrWhiteSpace(_unit.EquippedPetId))
            {
                var unitGemIds = new List<string>();
                CollectSocketedPetGemIds(_unit, unitGemIds);
                if (unitGemIds.Count > 0 && !GemSocketRules.CanFitItemsInInventory(inv, unitGemIds))
                    preCheckFailed = true;
            }

            string reason = string.Empty;
            if (!preCheckFailed && TryEquipItemWithStatBanner(def.Id, out reason, EquipmentSlot.Pet))
            {
                _equipDrawerErrorMessage = "";
                _selectedPetTabId = def.Id;
                _heroStage?.RefreshEquippedLoadout(_unit);
                UpdatePetsTabSubtitleIfPresent();
                RefreshActiveTabContent();
            }
            else
            {
                bool gemBlocked = preCheckFailed || IsGemOrBagFullBlockedReason(reason);
                string errMsg = gemBlocked
                    ? PetsTabLocalization.GetTransferBlockedGemsFull(lang)
                    : (string.IsNullOrEmpty(reason)
                        ? LocalizationCatalog.T("Não foi possível equipar este pet.", "Could not equip this pet.", lang)
                        : (lang != GameLanguage.BR ? LocalizationCatalog.TranslateText(reason, lang) : reason));
                _petsTabTransferError = errMsg;
                _petsTabTransferErrorPetId = def.Id;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(
                    def, _unit, inv, errMsg, isUnequip: false);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.2f);
                RebuildPetsInspector(lang);
            }
        }

        private void UnequipPetFromPetsTab()
        {
            if (_unit == null) return;
            var lang = UiLang;
            var inv = _inventory ?? ResolveSession()?.Inventory;
            _petsTabTransferError = "";
            _petsTabTransferErrorPetId = "";
            SavePetsTabGridScrollPosition();

            string currentPetId = EquipmentManager.GetEquippedItemId(_unit, EquipmentSlot.Pet);
            var currentDef = ResolvePetDefinition(currentPetId);
            if (currentDef == null && !string.IsNullOrWhiteSpace(currentPetId))
            {
                string clean = currentPetId.Trim();
                currentDef = ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
            }
            string selectedPetId = currentDef != null && !string.IsNullOrEmpty(currentDef.Id)
                ? currentDef.Id
                : (currentPetId ?? string.Empty);
            if (!string.IsNullOrEmpty(selectedPetId))
                _selectedPetTabId = selectedPetId;

            if (EquipmentManager.UnequipSlot(_unit, EquipmentSlot.Pet, inv, out string reason))
            {
                _equipDrawerErrorMessage = "";
                ResolveSession()?.SyncSquadWeaponMasteryBonuses();
                _selectedEquipCandidateId = "";
                _hoveredEquipCandidateId = "";
                _heroStage?.RefreshEquippedLoadout(_unit);
                NotifyUnitEquipmentChanged();
                TriggerPedestalEnergyPulse(EquipmentSlot.Pet);
                if (!string.IsNullOrEmpty(reason))
                {
                    string toastMsg = lang != GameLanguage.BR
                        ? LocalizationCatalog.TranslateText(reason, lang)
                        : reason;
                    _feedback?.ShowToast(toastMsg, CombatFeedbackStyle.AchievementToast, 1.8f);
                }
                UpdatePetsTabSubtitleIfPresent();
                RefreshActiveTabContent();
            }
            else
            {
                bool gemBlocked = IsGemOrBagFullBlockedReason(reason);
                string errMsg = gemBlocked
                    ? PetsTabLocalization.GetTransferBlockedGemsFull(lang)
                    : (string.IsNullOrEmpty(reason)
                        ? LocalizationCatalog.T("Não foi possível desequipar este pet.", "Could not unequip this pet.", lang)
                        : (lang != GameLanguage.BR ? LocalizationCatalog.TranslateText(reason, lang) : reason));
                _equipDrawerErrorMessage = errMsg;
                _petsTabTransferError = errMsg;
                _petsTabTransferErrorPetId = selectedPetId;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(
                    currentDef, _unit, inv, errMsg, isUnequip: true);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.4f);
                UpdatePetsTabSubtitleIfPresent();
                RebuildPetsInspector(lang);
            }
        }

        private void TransferPetFromOtherUnit(PetTabEntry entry)
        {
            if (entry == null || entry.Def == null || _unit == null || entry.OtherOwnerUnit == null) return;
            var def = entry.Def;
            var fromUnit = entry.OtherOwnerUnit;
            if (ReferenceEquals(fromUnit, _unit)) return;
            var inv = _inventory ?? ResolveSession()?.Inventory;
            if (inv == null) return;

            var lang = UiLang;
            _petsTabTransferError = "";
            _petsTabTransferErrorPetId = "";
            SavePetsTabGridScrollPosition();

            // Pré-checagem atômica ANTES de qualquer mutação: garante que TODAS as gemas
            // engastadas tanto em fromUnit quanto em _unit cabem simultaneamente em inv
            // (zero UnequipSlot/EquipItem e zero EquipmentChanged se a mochila não comportar).
            var allGemIds = new List<string>();
            CollectSocketedPetGemIds(fromUnit, allGemIds);
            if (!string.IsNullOrWhiteSpace(_unit.EquippedPetId))
                CollectSocketedPetGemIds(_unit, allGemIds);

            if (allGemIds.Count > 0 && !GemSocketRules.CanFitItemsInInventory(inv, allGemIds))
            {
                string blockedMsg = PetsTabLocalization.GetTransferBlockedGemsFull(lang);
                _petsTabTransferError = blockedMsg;
                _petsTabTransferErrorPetId = def.Id;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, inv, blockedMsg, isUnequip: false);
                _feedback?.ShowToast(blockedMsg, CombatFeedbackStyle.NormalDamage, 2.6f);
                RebuildPetsInspector(lang);
                return;
            }

            string originalFromPetId = EquipmentManager.GetEquippedItemId(fromUnit, EquipmentSlot.Pet);
            if (string.IsNullOrWhiteSpace(originalFromPetId))
                return;
            int fromHpBefore = fromUnit.CurrentHp;
            int fromMpBefore = fromUnit.CurrentMp;

            if (!GemSocketRules.TryReturnAllGemsFromSlots(fromUnit, inv, new[] { EquipmentSlot.Pet }, out var returnedFromGems))
            {
                string blockedMsg = PetsTabLocalization.GetTransferBlockedGemsFull(lang);
                _petsTabTransferError = blockedMsg;
                _petsTabTransferErrorPetId = def.Id;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, inv, blockedMsg, isUnequip: false);
                _feedback?.ShowToast(blockedMsg, CombatFeedbackStyle.NormalDamage, 2.6f);
                RebuildPetsInspector(lang);
                return;
            }

            if (!EquipmentManager.UnequipSlot(fromUnit, EquipmentSlot.Pet, inv, out string unequipReason))
            {
                GemSocketRules.RestoreReturnedGems(fromUnit, inv, returnedFromGems);
                fromUnit.CurrentHp = Math.Min(fromHpBefore, fromUnit.MaxHp);
                fromUnit.CurrentMp = Math.Min(fromMpBefore, fromUnit.MaxMp);
                bool unequipGemBlocked = IsGemOrBagFullBlockedReason(unequipReason);
                string blockedMsg = unequipGemBlocked
                    ? PetsTabLocalization.GetTransferBlockedGemsFull(lang)
                    : (string.IsNullOrEmpty(unequipReason)
                        ? LocalizationCatalog.T("Não foi possível transferir este pet.", "Could not transfer this pet.", lang)
                        : (lang != GameLanguage.BR ? LocalizationCatalog.TranslateText(unequipReason, lang) : unequipReason));
                _petsTabTransferError = blockedMsg;
                _petsTabTransferErrorPetId = def.Id;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, inv, blockedMsg, isUnequip: false);
                _feedback?.ShowToast(blockedMsg, CombatFeedbackStyle.NormalDamage, 2.6f);
                RebuildPetsInspector(lang);
                return;
            }

            var before = EquipStatSnapshot.Capture(_unit);
            if (EquipmentManager.EquipItem(_unit, def.Id, inv, out string equipReason))
            {
                _equipDrawerErrorMessage = "";
                ResolveSession()?.SyncSquadWeaponMasteryBonuses();
                var after = EquipStatSnapshot.Capture(_unit);
                var deltas = EquipStatSnapshot.ComputeDeltas(before, after);
                EquipmentEquipBannerOverlay.ShowEquipped(def, deltas);
                TriggerPedestalEnergyPulse(EquipmentSlot.Pet);
                _selectedPetTabId = def.Id;
                _heroStage?.RefreshEquippedLoadout(_unit);
                _partyFormationStage?.RefreshSlotEquipment(fromUnit);
                NotifyUnitEquipmentChanged();
                UpdatePetsTabSubtitleIfPresent();

                string locPetName = PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang);
                string fromName = GetPetTabHeroDisplayName(fromUnit);
                string toName = GetPetTabHeroDisplayName(_unit);
                _feedback?.ShowToast(
                    PetsTabLocalization.GetTransferFromOtherSuccess(lang, locPetName, fromName, toName),
                    CombatFeedbackStyle.AchievementToast,
                    2.4f);

                RefreshActiveTabContent();
            }
            else
            {
                if (!EquipmentManager.EquipItem(fromUnit, def.Id, inv, out _))
                {
                    if (string.IsNullOrEmpty(EquipmentManager.GetEquippedItemId(fromUnit, EquipmentSlot.Pet))
                        && inv.RemoveItem(def.Id, 1))
                    {
                        EquipmentManager.SetEquippedItemId(
                            fromUnit,
                            EquipmentSlot.Pet,
                            !string.IsNullOrEmpty(originalFromPetId) ? originalFromPetId : def.Id);
                    }
                }
                GemSocketRules.RestoreReturnedGems(fromUnit, inv, returnedFromGems);
                fromUnit.CurrentHp = Math.Min(fromHpBefore, fromUnit.MaxHp);
                fromUnit.CurrentMp = Math.Min(fromMpBefore, fromUnit.MaxMp);

                bool gemBlocked = IsGemOrBagFullBlockedReason(equipReason);
                string blockedMsg = gemBlocked
                    ? PetsTabLocalization.GetTransferBlockedGemsFull(lang)
                    : (string.IsNullOrEmpty(equipReason)
                        ? LocalizationCatalog.T("Não foi possível transferir este pet.", "Could not transfer this pet.", lang)
                        : (lang != GameLanguage.BR ? LocalizationCatalog.TranslateText(equipReason, lang) : equipReason));
                _petsTabTransferError = blockedMsg;
                _petsTabTransferErrorPetId = def.Id;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, inv, blockedMsg, isUnequip: false);
                _feedback?.ShowToast(blockedMsg, CombatFeedbackStyle.NormalDamage, 2.6f);
                RebuildPetsInspector(lang);
            }
        }

        private static void CollectSocketedPetGemIds(CombatUnitState unit, List<string> output)
        {
            if (unit?.SocketedGems == null || output == null) return;
            for (int i = 0; i < unit.SocketedGems.Count; i++)
            {
                var g = unit.SocketedGems[i];
                if (g == null || g.Slot != EquipmentSlot.Pet || string.IsNullOrWhiteSpace(g.GemItemId))
                    continue;
                string cleanGemId = g.GemItemId.Trim();
                if (GemSocketRules.IsSocketableId(cleanGemId))
                    output.Add(cleanGemId);
            }
        }

        private static bool IsGemOrBagFullBlockedReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return false;
            for (int k = 0; k < GemOrBagFullKeywords.Length; k++)
            {
                string kw = GemOrBagFullKeywords[k];
                int searchFrom = 0;
                while (searchFrom < reason.Length)
                {
                    int idx = reason.IndexOf(kw, searchFrom, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) break;
                    bool leftBoundaryOk = idx == 0 || !char.IsLetter(reason[idx - 1]);
                    if (leftBoundaryOk)
                        return true;
                    searchFrom = idx + 1;
                }
            }
            return false;
        }

        // =========================================================================
        // 7) Coleta, Filtragem & Utilitários
        // =========================================================================
        private void CollectOwnedPetEntries()
        {
            _petsTabAllEntries.Clear();
            var map = new Dictionary<string, PetTabEntry>(StringComparer.OrdinalIgnoreCase);

            PetTabEntry GetOrCreate(ItemDefinition def)
            {
                if (!map.TryGetValue(def.Id, out var e))
                {
                    e = new PetTabEntry
                    {
                        Def = def,
                        Passive = PetPassiveEffectsSystem.GetForPet(def.Id),
                        Tier = ResolvePetTier(def)
                    };
                    map[def.Id] = e;
                }
                return e;
            }

            // 1. Pet equipado no herói selecionado
            if (_unit != null && !string.IsNullOrEmpty(_unit.EquippedPetId))
            {
                var def = ResolvePetDefinition(_unit.EquippedPetId);
                if (def != null)
                {
                    var e = GetOrCreate(def);
                    e.IsEquippedOnSelectedHero = true;
                }
            }

            // 2. Pets equipados em outros membros do PlayerSquad / ReserveSquad
            var units = CollectPetsTabPartyUnits();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || ReferenceEquals(u, _unit) || string.IsNullOrEmpty(u.EquippedPetId)) continue;
                var def = ResolvePetDefinition(u.EquippedPetId);
                if (def == null) continue;
                var e = GetOrCreate(def);
                e.OtherOwnerCount++;
                if (e.OtherOwnerUnit == null)
                    e.OtherOwnerUnit = u;
                if (string.IsNullOrEmpty(e.OtherOwnerName))
                    e.OtherOwnerName = GetPetTabHeroDisplayName(u);
            }

            // 3. Pets guardados em InventorySystem.OwnedPetIds (migra pendentes e mantém fallback seguro)
            var inv = _inventory ?? ResolveSession()?.Inventory;
            if (inv != null)
            {
                EnsurePetsMigratedIfNeeded(inv);
                if (inv.OwnedPetIds != null)
                {
                    for (int i = 0; i < inv.OwnedPetIds.Count; i++)
                    {
                        var def = ResolvePetDefinition(inv.OwnedPetIds[i]);
                        if (def == null) continue;
                        GetOrCreate(def).StoredCount++;
                    }
                }
                var seenInStacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (inv.Stacks != null)
                {
                    for (int i = 0; i < inv.Stacks.Count; i++)
                    {
                        var st = inv.Stacks[i];
                        if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                        var def = ResolvePetDefinition(st.ItemId);
                        if (def == null) continue;
                        seenInStacks.Add(def.Id);
                        GetOrCreate(def).StoredCount += st.Quantity;
                    }
                }
                if (inv.GridPlacements != null)
                {
                    for (int i = 0; i < inv.GridPlacements.Count; i++)
                    {
                        var pl = inv.GridPlacements[i];
                        if (pl == null || pl.Quantity <= 0 || string.IsNullOrEmpty(pl.ItemId)) continue;
                        var def = ResolvePetDefinition(pl.ItemId);
                        if (def == null || seenInStacks.Contains(def.Id)) continue;
                        GetOrCreate(def).StoredCount += pl.Quantity;
                    }
                }
                if (inv.OverflowMailbox != null)
                {
                    for (int i = 0; i < inv.OverflowMailbox.Count; i++)
                    {
                        var ob = inv.OverflowMailbox[i];
                        if (ob == null || ob.Quantity <= 0 || string.IsNullOrEmpty(ob.ItemId)) continue;
                        var def = ResolvePetDefinition(ob.ItemId);
                        if (def == null) continue;
                        GetOrCreate(def).StoredCount += ob.Quantity;
                    }
                }
            }

            foreach (var kv in map)
                _petsTabAllEntries.Add(kv.Value);

            var lang = UiLang;
            _petsTabAllEntries.Sort((a, b) => ComparePetEntries(a, b, lang));
        }

        private void ApplyPetsTabFiltersAndEnsureSelection()
        {
            _petsTabFilteredEntries.Clear();
            string normQuery = NormalizeSearchText(_petsTabSearchQuery);
            var lang = UiLang;

            for (int i = 0; i < _petsTabAllEntries.Count; i++)
            {
                var e = _petsTabAllEntries[i];
                if (_petsTabTierFilter > 0 && e.Tier != _petsTabTierFilter) continue;

                if (!string.IsNullOrEmpty(normQuery))
                {
                    string locPetName = PetsTabLocalization.ResolveLocalizedPetDisplayName(e.Def, lang);
                    string locPassiveName = PetsTabLocalization.GetPassiveName(e.Def.Id, lang, e.Passive?.NamePt);
                    string locPassiveDesc = PetsTabLocalization.GetPassiveDescription(e.Def.Id, lang, e.Passive?.DescriptionPt);

                    bool matched = NormalizeSearchText(e.Def.Name).Contains(normQuery)
                        || NormalizeSearchText(locPetName).Contains(normQuery)
                        || NormalizeSearchText(e.Def.Id).Contains(normQuery)
                        || (e.Passive != null && (
                            NormalizeSearchText(e.Passive.NamePt).Contains(normQuery)
                            || NormalizeSearchText(e.Passive.DescriptionPt).Contains(normQuery)))
                        || NormalizeSearchText(locPassiveName).Contains(normQuery)
                        || NormalizeSearchText(locPassiveDesc).Contains(normQuery);
                    if (!matched) continue;
                }

                _petsTabFilteredEntries.Add(e);
            }

            // Garante seleção válida (preferência: seleção atual -> equipado no herói -> primeiro filtrado)
            if (!string.IsNullOrEmpty(_selectedPetTabId))
            {
                for (int i = 0; i < _petsTabFilteredEntries.Count; i++)
                {
                    if (string.Equals(_petsTabFilteredEntries[i].Def.Id, _selectedPetTabId, StringComparison.OrdinalIgnoreCase))
                        return;
                }
            }

            for (int i = 0; i < _petsTabFilteredEntries.Count; i++)
            {
                if (_petsTabFilteredEntries[i].IsEquippedOnSelectedHero)
                {
                    _selectedPetTabId = _petsTabFilteredEntries[i].Def.Id;
                    return;
                }
            }

            _selectedPetTabId = _petsTabFilteredEntries.Count > 0 ? _petsTabFilteredEntries[0].Def.Id : null;
        }

        private PetTabEntry FindSelectedPetEntry()
        {
            if (string.IsNullOrEmpty(_selectedPetTabId)) return null;
            for (int i = 0; i < _petsTabFilteredEntries.Count; i++)
            {
                if (string.Equals(_petsTabFilteredEntries[i].Def.Id, _selectedPetTabId, StringComparison.OrdinalIgnoreCase))
                    return _petsTabFilteredEntries[i];
            }
            return null;
        }

        private ItemDefinition ResolveSelectedHeroEquippedPetDef()
        {
            if (_unit == null || string.IsNullOrEmpty(_unit.EquippedPetId)) return null;
            return ResolvePetDefinition(_unit.EquippedPetId);
        }

        private List<CombatUnitState> CollectPetsTabPartyUnits()
        {
            var result = new List<CombatUnitState>();
            var ses = ResolveSession();
            if (ses != null)
            {
                if (ses.PlayerSquad != null)
                {
                    for (int i = 0; i < ses.PlayerSquad.Count; i++)
                    {
                        var u = ses.PlayerSquad[i];
                        if (u != null && !result.Contains(u)) result.Add(u);
                    }
                }
                if (ses.ReserveSquad != null)
                {
                    for (int i = 0; i < ses.ReserveSquad.Count; i++)
                    {
                        var u = ses.ReserveSquad[i];
                        if (u != null && !result.Contains(u)) result.Add(u);
                    }
                }
            }
            if (_unit != null && !result.Contains(_unit))
                result.Add(_unit);
            return result;
        }

        private static int ComparePetEntries(PetTabEntry a, PetTabEntry b, GameLanguage lang)
        {
            if (a.IsEquippedOnSelectedHero != b.IsEquippedOnSelectedHero)
                return a.IsEquippedOnSelectedHero ? -1 : 1;

            int tierCmp = b.Tier.CompareTo(a.Tier);
            if (tierCmp != 0) return tierCmp;

            string aName = PetsTabLocalization.ResolveLocalizedPetDisplayName(a.Def, lang);
            string bName = PetsTabLocalization.ResolveLocalizedPetDisplayName(b.Def, lang);
            if (string.IsNullOrEmpty(aName)) aName = a.Def.Name ?? a.Def.Id;
            if (string.IsNullOrEmpty(bName)) bName = b.Def.Name ?? b.Def.Id;
            return string.Compare(aName, bName, StringComparison.OrdinalIgnoreCase);
        }

        private static int CountTotalCatalogPets()
        {
            int count = 0;
            foreach (var def in ItemCatalog.All)
            {
                if (HistoricalItemRules.IsPet(def))
                    count++;
            }
            return count;
        }

        private static ItemDefinition ResolvePetDefinition(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            var def = ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
            return HistoricalItemRules.IsPet(def) ? def : null;
        }

        private static string ResolveCanonicalPetId(string itemId)
        {
            var def = ResolvePetDefinition(itemId);
            return def != null ? def.Id : null;
        }

        private static int ResolvePetTier(ItemDefinition def)
        {
            if (def == null) return 1;
            int raw = (int)def.RarityTier;
            if (raw < 1) return 1;
            if (raw > 6) return 6;
            return raw;
        }

        private static EquipmentRarityTier TierIntToRarity(int tier)
        {
            switch (tier)
            {
                case 2: return EquipmentRarityTier.Rare;
                case 3: return EquipmentRarityTier.Epic;
                case 4: return EquipmentRarityTier.Legendary;
                case 5: return EquipmentRarityTier.UltraLegendary;
                case 6: return EquipmentRarityTier.Unique;
                default: return EquipmentRarityTier.Normal;
            }
        }

        private static Color GetPetAccentColor(ItemDefinition def)
        {
            if (def == null) return PetsBorderGold;
            if (def.RarityTier == EquipmentRarityTier.Normal)
                return new Color(0.76f, 0.78f, 0.82f, 0.92f);
            return GetTierHighlightColor(def.RarityTier);
        }

        private static string FormatPetRarityLocalized(EquipmentRarityTier tier, GameLanguage lang)
        {
            return PetsTabLocalization.GetRarityLabel(lang, tier.ToString());
        }

        private static Texture2D LoadPetsTabIconTexture()
        {
            return Resources.Load<Texture2D>(PetsIconPrimaryResource)
                ?? Resources.Load<Texture2D>(PetsFallbackIconResource);
        }

        private static Texture2D ResolvePetIconTexture(string petId)
        {
            if (!string.IsNullOrEmpty(petId))
            {
                var direct = Resources.Load<Texture2D>($"Textures/UI/Items/{petId}");
                if (direct != null) return direct;
                var resolved = ResolveItemIconTexture(petId);
                if (resolved != null) return resolved;
            }
            return Resources.Load<Texture2D>(PetsFallbackIconResource);
        }

        private static VisualElement BuildMiniBadge(string text, Color borderCol, Color textCol, GameLanguage lang)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.style.backgroundColor = PetsObsidianPill;
            SetBorderWidth(pill.style, 1f);
            SetBorderColor(pill.style, borderCol);
            SetBorderRadius(pill.style, 4f);
            pill.style.paddingLeft = 5f;
            pill.style.paddingRight = 5f;
            pill.style.paddingTop = 1f;
            pill.style.paddingBottom = 1f;
            pill.style.justifyContent = Justify.Center;
            pill.style.alignItems = Align.Center;
            pill.style.overflow = Overflow.Hidden;

            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 9f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textCol;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.overflow = Overflow.Hidden;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            MarkIfPreLocalized(lbl, lang);
            pill.Add(lbl);
            return pill;
        }

        private static VisualElement BuildGemSocketDotsRow(
            int totalSockets,
            List<GemSocketView> views,
            float dotSize,
            float gap)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;

            for (int i = 0; i < totalSockets; i++)
            {
                bool filled = views != null && i < views.Count && views[i] != null && !views[i].IsEmpty;
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.style.width = dotSize;
                dot.style.height = dotSize;
                SetBorderRadius(dot.style, dotSize * 0.5f);
                SetBorderWidth(dot.style, 1.5f);
                dot.style.backgroundColor = filled ? PetsCyanAccent : PetsObsidianBar;
                SetBorderColor(dot.style, filled ? PetsGoldText : PetsBorderGoldMuted);
                if (i < totalSockets - 1)
                    dot.style.marginRight = gap;
                row.Add(dot);
            }

            return row;
        }

        private static void PaintObsidianPetStageRings(Painter2D p, Rect r, Color accent)
        {
            if (r.width < 20f || r.height < 20f) return;
            float cx = r.width * 0.5f;
            float floorY = r.height * 0.82f;

            // Elipse sutil de pedestal metálico em dourado/raridade sobre fundo preto absoluto
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.30f);
            p.lineWidth = 1.25f;
            DrawEllipseStroke(p, cx, floorY, r.width * 0.30f, r.height * 0.08f, 36);

            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.14f);
            p.lineWidth = 1f;
            DrawEllipseStroke(p, cx, floorY, r.width * 0.40f, r.height * 0.11f, 36);

            // Cantoneiras de precisão nos 4 cantos (champagne-gold / rarity hairline)
            float len = 14f;
            float inset = 9f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.55f);
            p.lineWidth = 1.5f;

            // Superior esquerdo
            p.BeginPath();
            p.MoveTo(new Vector2(inset, inset + len));
            p.LineTo(new Vector2(inset, inset));
            p.LineTo(new Vector2(inset + len, inset));
            p.Stroke();

            // Superior direito
            p.BeginPath();
            p.MoveTo(new Vector2(r.width - inset - len, inset));
            p.LineTo(new Vector2(r.width - inset, inset));
            p.LineTo(new Vector2(r.width - inset, inset + len));
            p.Stroke();

            // Inferior esquerdo
            p.BeginPath();
            p.MoveTo(new Vector2(inset, r.height - inset - len));
            p.LineTo(new Vector2(inset, r.height - inset));
            p.LineTo(new Vector2(inset + len, r.height - inset));
            p.Stroke();

            // Inferior direito
            p.BeginPath();
            p.MoveTo(new Vector2(r.width - inset - len, r.height - inset));
            p.LineTo(new Vector2(r.width - inset, r.height - inset));
            p.LineTo(new Vector2(r.width - inset, r.height - inset - len));
            p.Stroke();
        }

        private static void DrawEllipseStroke(Painter2D p, float cx, float cy, float rx, float ry, int segments)
        {
            p.BeginPath();
            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                var pt = new Vector2(cx + Mathf.Cos(angle) * rx, cy + Mathf.Sin(angle) * ry);
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }

        private static string GetPetTabHeroDisplayName(CombatUnitState unit)
        {
            if (unit == null) return "-";
            string raw = !string.IsNullOrWhiteSpace(unit.Name) ? unit.Name.Trim() : unit.UnitId;
            return string.IsNullOrWhiteSpace(raw) ? "-" : raw;
        }

        private static string TruncateShort(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text ?? "";
            return text.Substring(0, Math.Max(1, maxLen - 1)).TrimEnd() + ".";
        }

        private static string ShortenHeroNameForPetBadge(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return "-";
            string cleaned = text.Trim();
            int parenIdx = cleaned.IndexOf('(');
            if (parenIdx > 1)
                cleaned = cleaned.Substring(0, parenIdx).TrimEnd();
            return TruncateShort(cleaned, maxLen);
        }

        private static string NormalizeSearchText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string formD = raw.Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            for (int i = 0; i < formD.Length; i++)
            {
                var uc = CharUnicodeInfo.GetUnicodeCategory(formD[i]);
                if (uc != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(formD[i]));
            }
            return sb.ToString();
        }
    }
}
