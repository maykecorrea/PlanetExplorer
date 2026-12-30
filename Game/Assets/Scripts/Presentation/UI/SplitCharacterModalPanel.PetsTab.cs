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

        private string _selectedPetTabId;
        private int _petsTabTierFilter;
        private string _petsTabSearchQuery = "";

        private VisualElement _petsTabGridContainer;
        private VisualElement _petsTabInspectorHost;
        private Label _petsTabFilterCountLabel;
        private Button[] _petsTabTierButtons;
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

        // =========================================================================
        // Contrato chamado por SplitCharacterModalPanel.cs
        // =========================================================================
        private int ComputeTotalOwnedPetsCountForUi()
        {
            var distinct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var inv = _inventory ?? ResolveSession()?.Inventory;
            if (inv != null)
            {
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
            var lbl = btn.Q<Label>("character_tab_label");
            if (lbl != null)
                lbl.text = PetsTabLocalization.GetTabLabel(lang);

            var sub = btn.Q<Label>("character_tab_subtitle");
            if (sub != null)
                sub.text = PetsTabLocalization.GetTabSubtitle(lang, ComputeTotalOwnedPetsCountForUi());
        }

        private void BuildPetsTabView(VisualElement body)
        {
            if (body == null) return;

            var lang = UiLang;
            _petsTabCardRefs.Clear();
            _petsTabTierButtons = null;
            _petsTabGridContainer = null;
            _petsTabInspectorHost = null;
            _petsTabFilterCountLabel = null;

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
            SetPadding(root.style, 14f);
            body.Add(root);

            root.Add(BuildPetsHeaderStrip(lang, distinctOwned, totalCatalog));

            if (distinctOwned == 0)
            {
                root.Add(BuildPetsEmptyState(lang));
                return;
            }

            root.Add(BuildPetsFilterBar(lang));

            ApplyPetsTabFiltersAndEnsureSelection();

            // Corpo 2 colunas: Grade (~58%) + Inspetor 3D (~42%)
            var split = new VisualElement { name = "pets_tab_split_body" };
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.minWidth = 0;
            split.style.minHeight = 0;
            split.style.marginTop = 10f;
            root.Add(split);

            var leftCol = new VisualElement { name = "pets_tab_grid_column" };
            leftCol.style.flexDirection = FlexDirection.Column;
            leftCol.style.flexGrow = 58f;
            leftCol.style.flexShrink = 1;
            leftCol.style.flexBasis = 0;
            leftCol.style.minWidth = 0;
            leftCol.style.minHeight = 0;
            leftCol.style.marginRight = 12f;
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
            rightCol.style.flexGrow = 42f;
            rightCol.style.flexShrink = 1;
            rightCol.style.flexBasis = 0;
            rightCol.style.minWidth = 310f;
            rightCol.style.minHeight = 0;
            rightCol.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(rightCol.style, 1f);
            SetBorderColor(rightCol.style, PetsBorderGoldMuted);
            SetBorderRadius(rightCol.style, 8f);
            SetPadding(rightCol.style, 12f);
            _petsTabInspectorHost = rightCol;
            split.Add(rightCol);

            RebuildPetsCardGrid(lang);
            RebuildPetsInspector(lang);
        }

        // =========================================================================
        // 1) Cabeçalho
        // =========================================================================
        private VisualElement BuildPetsHeaderStrip(GameLanguage lang, int distinctOwned, int totalCatalog)
        {
            var header = new VisualElement { name = "pets_tab_header_strip" };
            header.style.flexDirection = FlexDirection.Row;
            header.style.flexWrap = Wrap.Wrap;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(header.style, 1f);
            SetBorderColor(header.style, PetsBorderSubtle);
            header.style.borderBottomWidth = 1.5f;
            header.style.borderBottomColor = PetsBorderGoldMuted;
            SetBorderRadius(header.style, 8f);
            header.style.paddingLeft = 12f;
            header.style.paddingRight = 12f;
            header.style.paddingTop = 9f;
            header.style.paddingBottom = 9f;
            header.style.flexShrink = 0;

            var left = new VisualElement { name = "pets_tab_header_left" };
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.marginRight = 12f;
            header.Add(left);

            var iconFrame = new VisualElement { name = "pets_tab_header_icon_frame", pickingMode = PickingMode.Ignore };
            iconFrame.style.width = 44f;
            iconFrame.style.height = 44f;
            iconFrame.style.flexShrink = 0;
            iconFrame.style.marginRight = 11f;
            iconFrame.style.backgroundColor = PetsPureBlackStage;
            SetBorderWidth(iconFrame.style, 1.5f);
            SetBorderColor(iconFrame.style, PetsBorderGold);
            SetBorderRadius(iconFrame.style, 10f);
            SetPadding(iconFrame.style, 3f);
            iconFrame.style.justifyContent = Justify.Center;
            iconFrame.style.alignItems = Align.Center;

            var headerTex = LoadPetsTabIconTexture();
            if (headerTex != null)
            {
                var iconImg = new Image
                {
                    image = headerTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.style.width = Length.Percent(100);
                iconImg.style.height = Length.Percent(100);
                iconFrame.Add(iconImg);
            }
            left.Add(iconFrame);

            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleLbl = new Label(PetsTabLocalization.GetHeaderTitle(lang)) { name = "pets_tab_header_title" };
            titleLbl.style.fontSize = 17f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = PetsGoldText;
            titleLbl.style.letterSpacing = 0.8f;
            titleCol.Add(titleLbl);

            var hintLbl = new Label(PetsTabLocalization.GetAllCatalogStatsHint(lang)) { name = "pets_tab_header_hint" };
            hintLbl.style.fontSize = 11f;
            hintLbl.style.color = PetsTextSecondary;
            hintLbl.style.marginTop = 2f;
            hintLbl.style.whiteSpace = WhiteSpace.Normal;
            titleCol.Add(hintLbl);
            left.Add(titleCol);

            var chips = new VisualElement { name = "pets_tab_header_chips" };
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.flexWrap = Wrap.Wrap;
            chips.style.alignItems = Align.Center;
            chips.style.flexShrink = 0;
            header.Add(chips);

            var ownedBadge = BuildPetsHeaderPill(
                "pets_tab_owned_badge",
                PetsTabLocalization.GetOwnedSummaryBadge(lang, distinctOwned, totalCatalog),
                PetsBorderNeutral,
                PetsTextPrimary,
                out _);
            ownedBadge.style.marginRight = 8f;
            chips.Add(ownedBadge);

            var zeroCostBadge = BuildPetsHeaderPill(
                "pets_tab_zero_cost_badge",
                PetsTabLocalization.GetZeroWeightSpaceBadge(lang),
                PetsCyanAccent,
                PetsCyanAccent,
                out _);
            zeroCostBadge.style.marginRight = 8f;
            chips.Add(zeroCostBadge);

            string heroName = GetPetTabHeroDisplayName(_unit);
            var heroBadge = BuildPetsHeaderPill(
                "pets_tab_active_hero_chip",
                PetsTabLocalization.GetEquippingForLabel(lang, heroName),
                PetsBorderGold,
                PetsGoldText,
                out _);
            chips.Add(heroBadge);

            return header;
        }

        private static VisualElement BuildPetsHeaderPill(
            string name,
            string text,
            Color borderCol,
            Color textCol,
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
            pill.Add(labelRef);
            return pill;
        }

        // =========================================================================
        // 2) Barra de Filtros (T1–T6 + Busca)
        // =========================================================================
        private VisualElement BuildPetsFilterBar(GameLanguage lang)
        {
            var bar = new VisualElement { name = "pets_tab_filter_bar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.marginTop = 10f;
            bar.style.paddingLeft = 10f;
            bar.style.paddingRight = 10f;
            bar.style.paddingTop = 7f;
            bar.style.paddingBottom = 7f;
            bar.style.backgroundColor = PetsObsidianBar;
            SetBorderWidth(bar.style, 1f);
            SetBorderColor(bar.style, PetsBorderSubtle);
            SetBorderRadius(bar.style, 8f);
            bar.style.flexShrink = 0;

            var pillsRow = new VisualElement { name = "pets_tab_tier_pills" };
            pillsRow.style.flexDirection = FlexDirection.Row;
            pillsRow.style.flexWrap = Wrap.Wrap;
            pillsRow.style.alignItems = Align.Center;
            pillsRow.style.marginRight = 10f;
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
                btn.style.paddingLeft = tier == 0 ? 12f : 10f;
                btn.style.paddingRight = tier == 0 ? 12f : 10f;
                btn.style.marginRight = 5f;
                btn.style.fontSize = 11f;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                SetBorderWidth(btn.style, 1f);
                SetBorderRadius(btn.style, 6f);
                _petsTabTierButtons[tier] = btn;
                pillsRow.Add(btn);
            }
            ApplyPetsTabFilterButtonVisuals();

            var rightCluster = new VisualElement { name = "pets_tab_search_cluster" };
            rightCluster.style.flexDirection = FlexDirection.Row;
            rightCluster.style.alignItems = Align.Center;
            rightCluster.style.flexShrink = 1;
            rightCluster.style.minWidth = 0;
            bar.Add(rightCluster);

            var countLbl = new Label("") { name = "pets_tab_filtered_count" };
            countLbl.style.fontSize = 11f;
            countLbl.style.color = PetsTextMuted;
            countLbl.style.marginRight = 10f;
            countLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _petsTabFilterCountLabel = countLbl;
            rightCluster.Add(countLbl);

            var searchWrap = new VisualElement { name = "pets_tab_search_wrap" };
            searchWrap.style.position = Position.Relative;
            searchWrap.style.flexDirection = FlexDirection.Row;
            searchWrap.style.alignItems = Align.Center;
            searchWrap.style.width = 246f;
            searchWrap.style.height = 30f;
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
            searchField.style.marginLeft = 0;
            searchField.style.marginRight = 0;
            searchField.style.marginTop = 0;
            searchField.style.marginBottom = 0;
            searchField.style.backgroundColor = Color.clear;
            SetBorderWidth(searchField.style, 0f);
            searchField.SetValueWithoutNotify(_petsTabSearchQuery ?? "");

            var textInput = searchField.Q(className: "unity-base-text-field__input");
            if (textInput != null)
            {
                textInput.style.backgroundColor = Color.clear;
                SetBorderWidth(textInput.style, 0f);
                SetPadding(textInput.style, 0f);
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
            searchWrap.Add(placeholder);

            Button clearBtn = null;
            clearBtn = new Button(() =>
            {
                _petsTabSearchQuery = "";
                searchField.SetValueWithoutNotify("");
                placeholder.style.display = DisplayStyle.Flex;
                clearBtn.style.display = DisplayStyle.None;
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
            clearBtn.style.paddingLeft = 0f;
            clearBtn.style.paddingRight = 0f;
            clearBtn.style.paddingTop = 0f;
            clearBtn.style.paddingBottom = 0f;
            clearBtn.style.backgroundColor = PetsObsidianElevated;
            clearBtn.style.color = PetsTextSecondary;
            clearBtn.style.fontSize = 10f;
            SetBorderWidth(clearBtn.style, 1f);
            SetBorderColor(clearBtn.style, PetsBorderNeutral);
            SetBorderRadius(clearBtn.style, 4f);
            clearBtn.style.display = string.IsNullOrEmpty(_petsTabSearchQuery) ? DisplayStyle.None : DisplayStyle.Flex;
            searchWrap.Add(clearBtn);

            searchField.RegisterCallback<FocusInEvent>(_ => SetBorderColor(searchWrap.style, PetsCyanAccent));
            searchField.RegisterCallback<FocusOutEvent>(_ => SetBorderColor(searchWrap.style, PetsBorderNeutral));
            searchField.RegisterValueChangedCallback(evt =>
            {
                _petsTabSearchQuery = evt.newValue ?? "";
                bool empty = string.IsNullOrEmpty(_petsTabSearchQuery);
                placeholder.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
                clearBtn.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
                ApplyPetsTabFiltersAndEnsureSelection();
                RebuildPetsCardGrid(UiLang);
                RebuildPetsInspector(UiLang);
            });

            return bar;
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
            }

            if (_petsTabFilteredEntries.Count == 0)
            {
                var emptyWrap = new VisualElement { name = "pets_tab_filter_empty" };
                emptyWrap.style.width = Length.Percent(100);
                emptyWrap.style.paddingTop = 44f;
                emptyWrap.style.paddingBottom = 44f;
                emptyWrap.style.paddingLeft = 20f;
                emptyWrap.style.paddingRight = 20f;
                emptyWrap.style.alignItems = Align.Center;
                emptyWrap.style.justifyContent = Justify.Center;

                var title = new Label(PetsTabLocalization.GetEmptyStateTitle(lang));
                title.style.fontSize = 15f;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.color = PetsGoldText;
                title.style.marginBottom = 6f;
                emptyWrap.Add(title);

                var hint = new Label(PetsTabLocalization.GetEmptyStateHint(lang));
                hint.style.fontSize = 11.5f;
                hint.style.color = PetsTextMuted;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.unityTextAlign = TextAnchor.MiddleCenter;
                hint.style.maxWidth = 420f;
                emptyWrap.Add(hint);

                _petsTabGridContainer.Add(emptyWrap);
                return;
            }

            for (int i = 0; i < _petsTabFilteredEntries.Count; i++)
            {
                var entry = _petsTabFilteredEntries[i];
                var card = BuildPetGridCard(entry, lang);
                _petsTabCardRefs[entry.Def.Id] = card;
                _petsTabGridContainer.Add(card);
            }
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
            card.style.flexBasis = 160f;
            card.style.minWidth = 148f;
            card.style.maxWidth = 212f;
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

            var tierPill = BuildMiniBadge($"T{entry.Tier}", rarityCol, rarityCol);
            tierPill.name = $"pet_card_tier_{def.Id}";
            topRow.Add(tierPill);

            var statusGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            statusGroup.style.flexDirection = FlexDirection.Row;
            statusGroup.style.alignItems = Align.Center;
            topRow.Add(statusGroup);

            if (entry.TotalOwnedCount > 1)
            {
                var dupChip = BuildMiniBadge(
                    PetsTabLocalization.GetDuplicateCountLabel(lang, entry.TotalOwnedCount),
                    PetsBorderNeutral,
                    PetsTextPrimary);
                dupChip.style.marginRight = (entry.IsEquippedOnSelectedHero || !string.IsNullOrEmpty(entry.OtherOwnerName)) ? 3f : 0f;
                statusGroup.Add(dupChip);
            }

            if (entry.IsEquippedOnSelectedHero)
            {
                var eqChip = BuildMiniBadge(
                    "✓ " + PetsTabLocalization.GetEquippedBadge(lang),
                    PetsBorderGold,
                    PetsGoldText);
                eqChip.name = $"pet_card_equipped_{def.Id}";
                statusGroup.Add(eqChip);
            }
            else if (!string.IsNullOrEmpty(entry.OtherOwnerName))
            {
                var otherChip = BuildMiniBadge(
                    PetsTabLocalization.GetEquippedOnOtherBadge(lang, ShortenHeroNameForPetBadge(entry.OtherOwnerName, 10)),
                    PetsCyanAccent,
                    PetsCyanSoft);
                otherChip.name = $"pet_card_other_owner_{def.Id}";
                otherChip.style.maxWidth = 96f;
                statusGroup.Add(otherChip);
            }

            // Palco 2D preto puro para ícone transparente do pet
            var iconWell = new VisualElement { name = $"pet_card_icon_well_{def.Id}", pickingMode = PickingMode.Ignore };
            iconWell.style.height = 90f;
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

            // Nome do pet
            var nameLbl = new Label(def.Name) { name = $"pet_card_name_{def.Id}", pickingMode = PickingMode.Ignore };
            nameLbl.style.fontSize = 12f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = entry.IsEquippedOnSelectedHero ? PetsGoldText : PetsTextPrimary;
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.minHeight = 31f;
            nameLbl.style.marginBottom = 5f;
            nameLbl.style.overflow = Overflow.Hidden;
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
                var emptyLbl = new Label(PetsTabLocalization.GetEmptyStateTitle(lang));
                emptyLbl.style.fontSize = 14f;
                emptyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                emptyLbl.style.color = PetsTextMuted;
                emptyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                emptyLbl.style.marginTop = 48f;
                _petsTabInspectorHost.Add(emptyLbl);
                return;
            }

            var def = entry.Def;
            Color accent = GetPetAccentColor(def);
            var equippedDef = ResolveSelectedHeroEquippedPetDef();
            bool viewingEquipped = equippedDef != null && string.Equals(equippedDef.Id, def.Id, StringComparison.OrdinalIgnoreCase);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "pets_tab_inspector_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minWidth = 0;
            scroll.style.minHeight = 0;
            scroll.style.paddingRight = 4f;
            _petsTabInspectorHost.Add(scroll);

            // Palco 3D interativo (fallback 2D nítido em fundo preto puro #000000)
            scroll.Add(BuildPetInspectorStage(entry, accent, lang));

            // Identidade, raridade, tier, peso zero e selo protegido
            var titleLbl = new Label(def.Name) { name = "pets_inspector_title" };
            titleLbl.style.fontSize = 19f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = entry.IsEquippedOnSelectedHero ? PetsGoldText : PetsTextPrimary;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.marginTop = 10f;
            scroll.Add(titleLbl);

            var pillsRow = new VisualElement { name = "pets_inspector_badges" };
            pillsRow.style.flexDirection = FlexDirection.Row;
            pillsRow.style.flexWrap = Wrap.Wrap;
            pillsRow.style.alignItems = Align.Center;
            pillsRow.style.marginTop = 5f;
            scroll.Add(pillsRow);

            var rarityChip = BuildMiniBadge(FormatPetRarityLocalized(def.RarityTier, lang).ToUpperInvariant(), accent, accent);
            rarityChip.style.marginRight = 6f;
            rarityChip.style.marginBottom = 3f;
            pillsRow.Add(rarityChip);

            var tierChip = BuildMiniBadge($"T{entry.Tier}", PetsBorderGoldMuted, PetsGoldText);
            tierChip.style.marginRight = 6f;
            tierChip.style.marginBottom = 3f;
            pillsRow.Add(tierChip);

            if (def.RequiredLevel > 1)
            {
                var lvChip = BuildMiniBadge($"NV. {def.RequiredLevel}", PetsBorderNeutral, PetsTextSecondary);
                lvChip.style.marginRight = 6f;
                lvChip.style.marginBottom = 3f;
                pillsRow.Add(lvChip);
            }

            if (entry.TotalOwnedCount > 1)
            {
                var dupChip = BuildMiniBadge(
                    PetsTabLocalization.GetDuplicateCountLabel(lang, entry.TotalOwnedCount),
                    PetsCyanAccent,
                    PetsCyanSoft);
                dupChip.style.marginBottom = 3f;
                pillsRow.Add(dupChip);
            }

            var metaLbl = new Label(PetsTabLocalization.GetMetaWeightSpaceLine(lang)) { name = "pets_inspector_meta" };
            metaLbl.style.fontSize = 11f;
            metaLbl.style.color = PetsCyanSoft;
            metaLbl.style.marginTop = 4f;
            metaLbl.style.whiteSpace = WhiteSpace.Normal;
            scroll.Add(metaLbl);

            var sealWrap = new VisualElement { name = "pets_inspector_protected_seal", pickingMode = PickingMode.Ignore };
            sealWrap.style.flexDirection = FlexDirection.Row;
            sealWrap.style.alignItems = Align.Center;
            sealWrap.style.alignSelf = Align.FlexStart;
            sealWrap.style.marginTop = 5f;
            sealWrap.style.paddingLeft = 8f;
            sealWrap.style.paddingRight = 8f;
            sealWrap.style.paddingTop = 2f;
            sealWrap.style.paddingBottom = 2f;
            sealWrap.style.backgroundColor = PetsObsidianPill;
            SetBorderWidth(sealWrap.style, 1f);
            SetBorderColor(sealWrap.style, PetsBorderGoldMuted);
            SetBorderRadius(sealWrap.style, 4f);
            var sealLbl = new Label("✦ " + PetsTabLocalization.GetProtectedSealLabel(lang)) { pickingMode = PickingMode.Ignore };
            sealLbl.style.fontSize = 10f;
            sealLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            sealLbl.style.color = PetsGoldText;
            sealWrap.Add(sealLbl);
            scroll.Add(sealWrap);

            // Grade de Atributos Base + Comparação vs Pet atualmente equipado no herói
            scroll.Add(BuildPetStatsComparisonSection(def, equippedDef, viewingEquipped, lang));

            // Card da Passiva Única (sempre consulta PetPassiveEffectsSystem.GetForPet!)
            scroll.Add(BuildPetUniquePassiveCard(entry, lang));

            // Engastes de Gemas
            scroll.Add(BuildPetGemSocketsSection(entry, lang));

            // Botão de ação primário fixado na base do inspetor
            _petsTabInspectorHost.Add(BuildPetPrimaryActionFooter(entry, lang));
        }

        private VisualElement BuildPetInspectorStage(PetTabEntry entry, Color accent, GameLanguage lang)
        {
            var def = entry.Def;
            var stage = new VisualElement { name = "pets_inspector_stage" };
            stage.style.position = Position.Relative;
            stage.style.height = 216f;
            stage.style.minHeight = 180f;
            stage.style.width = Length.Percent(100);
            stage.style.backgroundColor = PetsPureBlackStage;
            SetBorderWidth(stage.style, 1.5f);
            SetBorderColor(stage.style, entry.IsEquippedOnSelectedHero ? PetsBorderGold : accent);
            SetBorderRadius(stage.style, 8f);
            stage.style.overflow = Overflow.Hidden;
            stage.style.justifyContent = Justify.Center;
            stage.style.alignItems = Align.Center;
            stage.style.flexShrink = 0;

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
                opts.InitialZoomMultiplier = 0.94f;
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
                    fallbackImg.style.width = 164f;
                    fallbackImg.style.height = 164f;
                    stage.Add(fallbackImg);
                }
            }

            // Selo de status no canto inferior esquerdo do palco
            if (entry.IsEquippedOnSelectedHero || !string.IsNullOrEmpty(entry.OtherOwnerName))
            {
                string statusText = entry.IsEquippedOnSelectedHero
                    ? "✓ " + PetsTabLocalization.GetEquippedBadge(lang)
                    : PetsTabLocalization.GetEquippedOnOtherBadge(lang, entry.OtherOwnerName);
                Color stCol = entry.IsEquippedOnSelectedHero ? PetsBorderGold : PetsCyanAccent;
                var stBadge = BuildMiniBadge(statusText, stCol, entry.IsEquippedOnSelectedHero ? PetsGoldText : PetsCyanSoft);
                stBadge.style.position = Position.Absolute;
                stBadge.style.left = 8f;
                stBadge.style.bottom = 8f;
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
                expandBtn.style.paddingLeft = 10f;
                expandBtn.style.paddingRight = 10f;
                expandBtn.style.backgroundColor = PetsObsidianElevated;
                expandBtn.style.color = PetsCyanAccent;
                expandBtn.style.fontSize = 11f;
                expandBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                SetBorderWidth(expandBtn.style, 1f);
                SetBorderColor(expandBtn.style, PetsCyanAccent);
                SetBorderRadius(expandBtn.style, 5f);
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
            section.style.marginTop = 10f;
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
            hdr.Add(title);

            if (!viewingEquipped && equipped != null)
            {
                var cmpLbl = new Label($"vs {TruncateShort(equipped.Name, 20)}");
                cmpLbl.style.fontSize = 10f;
                cmpLbl.style.color = PetsTextMuted;
                hdr.Add(cmpLbl);
            }

            var eq = equipped;
            var allSpecs = new[]
            {
                new PetStatRowSpec("ATK", candidate.BonusAtk, eq != null ? eq.BonusAtk : 0f, false),
                new PetStatRowSpec("MAG", candidate.BonusMag, eq != null ? eq.BonusMag : 0f, false),
                new PetStatRowSpec("DEF", candidate.BonusDef, eq != null ? eq.BonusDef : 0f, false),
                new PetStatRowSpec("MDEF", candidate.BonusMDef, eq != null ? eq.BonusMDef : 0f, false),
                new PetStatRowSpec("HP", candidate.BonusMaxHp, eq != null ? eq.BonusMaxHp : 0f, false),
                new PetStatRowSpec("MP", candidate.BonusMaxMp, eq != null ? eq.BonusMaxMp : 0f, false),
                new PetStatRowSpec("VEL", candidate.BonusSpeed, eq != null ? eq.BonusSpeed : 0f, false),
                new PetStatRowSpec("CRÍT", candidate.BonusCritChance * 100f, eq != null ? eq.BonusCritChance * 100f : 0f, true),
                new PetStatRowSpec("ACERTO", candidate.BonusHitChance * 100f, eq != null ? eq.BonusHitChance * 100f : 0f, true),
                new PetStatRowSpec("ALCANCE", candidate.BonusRange, eq != null ? eq.BonusRange : 0f, false)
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
                grid.Add(BuildPetStatCell(spec, showDelta: !viewingEquipped));
                shown++;
            }

            if (shown == 0)
            {
                for (int i = 0; i < 3; i++)
                    grid.Add(BuildPetStatCell(allSpecs[i], showDelta: false));
            }

            return section;
        }

        private static VisualElement BuildPetStatCell(PetStatRowSpec spec, bool showDelta)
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
            card.style.marginTop = 9f;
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
            card.Add(hdr);

            if (passive != null)
            {
                var pName = new Label(passive.NamePt) { name = "pets_inspector_passive_name" };
                pName.style.fontSize = 12.5f;
                pName.style.unityFontStyleAndWeight = FontStyle.Bold;
                pName.style.color = PetsTextPrimary;
                pName.style.whiteSpace = WhiteSpace.Normal;
                card.Add(pName);

                var pDesc = new Label(passive.DescriptionPt) { name = "pets_inspector_passive_desc" };
                pDesc.style.fontSize = 11f;
                pDesc.style.color = PetsCyanSoft;
                pDesc.style.marginTop = 2f;
                pDesc.style.whiteSpace = WhiteSpace.Normal;
                card.Add(pDesc);
            }
            else
            {
                var noneLbl = new Label(PetsTabLocalization.GetNoPassiveLabel(lang));
                noneLbl.style.fontSize = 11f;
                noneLbl.style.color = PetsTextMuted;
                noneLbl.style.whiteSpace = WhiteSpace.Normal;
                card.Add(noneLbl);
            }

            return card;
        }

        private VisualElement BuildPetGemSocketsSection(PetTabEntry entry, GameLanguage lang)
        {
            var def = entry.Def;
            var card = new VisualElement { name = "pets_inspector_gems_card" };
            card.style.marginTop = 9f;
            card.style.marginBottom = 8f;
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
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            card.Add(topRow);

            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            topRow.Add(left);

            var title = new Label(PetsTabLocalization.GetGemsSectionTitle(lang));
            title.style.fontSize = 10.5f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = PetsGoldText;
            title.style.letterSpacing = 0.6f;
            title.style.marginRight = 8f;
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
                left.Add(sumLbl);
            }
            else
            {
                var noGemLbl = new Label(PetsTabLocalization.GetSlotSummaryTag(lang, 0));
                noGemLbl.style.fontSize = 10.5f;
                noGemLbl.style.color = PetsTextMuted;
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
                openGemsBtn.style.paddingLeft = 10f;
                openGemsBtn.style.paddingRight = 10f;
                openGemsBtn.style.backgroundColor = PetsObsidianElevated;
                openGemsBtn.style.color = PetsCyanAccent;
                openGemsBtn.style.fontSize = 10.5f;
                openGemsBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                SetBorderWidth(openGemsBtn.style, 1f);
                SetBorderColor(openGemsBtn.style, PetsCyanAccent);
                SetBorderRadius(openGemsBtn.style, 5f);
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

            if (entry.IsEquippedOnSelectedHero)
            {
                var unequipBtn = new Button(UnequipPetFromPetsTab)
                {
                    name = "pets_inspector_unequip_btn",
                    text = PetsTabLocalization.GetUnequipButtonLabel(lang)
                };
                unequipBtn.style.height = 42f;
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
                footer.Add(unequipBtn);
            }
            else if (entry.StoredCount > 0)
            {
                var equipBtn = new Button(() => EquipPetFromPetsTab(entry))
                {
                    name = "pets_inspector_equip_btn",
                    text = "★ " + PetsTabLocalization.GetEquipButtonLabel(lang)
                };
                equipBtn.style.height = 42f;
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
                footer.Add(equipBtn);
            }
            else
            {
                var lockedBtn = new Button()
                {
                    name = "pets_inspector_locked_btn",
                    text = PetsTabLocalization.GetEquippedOnOtherHint(lang, entry.OtherOwnerName)
                };
                lockedBtn.SetEnabled(false);
                lockedBtn.style.minHeight = 42f;
                lockedBtn.style.paddingLeft = 10f;
                lockedBtn.style.paddingRight = 10f;
                lockedBtn.style.backgroundColor = PetsObsidianPill;
                lockedBtn.style.color = PetsTextMuted;
                lockedBtn.style.fontSize = 11f;
                lockedBtn.style.whiteSpace = WhiteSpace.Normal;
                SetBorderWidth(lockedBtn.style, 1f);
                SetBorderColor(lockedBtn.style, PetsBorderNeutral);
                SetBorderRadius(lockedBtn.style, 7f);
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
            wrap.style.marginTop = 14f;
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
            wrap.Add(title);

            var hint = new Label(PetsTabLocalization.GetEmptyStateHint(lang));
            hint.style.fontSize = 12.5f;
            hint.style.color = PetsTextSecondary;
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.maxWidth = 460f;
            hint.style.marginBottom = 14f;
            wrap.Add(hint);

            wrap.Add(BuildPetsHeaderPill(
                "pets_empty_zero_cost_pill",
                PetsTabLocalization.GetZeroWeightSpaceBadge(lang),
                PetsCyanAccent,
                PetsCyanAccent,
                out _));

            return wrap;
        }

        // =========================================================================
        // 6) Ações Equipar / Desequipar
        // =========================================================================
        private void EquipPetFromPetsTab(PetTabEntry entry)
        {
            if (entry == null || entry.Def == null || _unit == null) return;
            var def = entry.Def;
            if (TryEquipItemWithStatBanner(def.Id, out string reason, EquipmentSlot.Pet))
            {
                _selectedPetTabId = def.Id;
                _heroStage?.RefreshEquippedLoadout(_unit);
                UpdatePetsTabSubtitleIfPresent();
                RefreshActiveTabContent();
            }
            else
            {
                string errMsg = string.IsNullOrEmpty(reason)
                    ? LocalizationCatalog.T("Não foi possível equipar este pet.", "Could not equip this pet.")
                    : reason;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(
                    def, _unit, _inventory ?? ResolveSession()?.Inventory, errMsg, isUnequip: false);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.2f);
            }
        }

        private void UnequipPetFromPetsTab()
        {
            if (_unit == null) return;
            string currentPetId = EquipmentManager.GetEquippedItemId(_unit, EquipmentSlot.Pet);
            if (!string.IsNullOrEmpty(currentPetId))
                _selectedPetTabId = currentPetId;
            UnequipSlotWithOrbitalFeedback(EquipmentSlot.Pet);
            UpdatePetsTabSubtitleIfPresent();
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
                if (string.IsNullOrEmpty(e.OtherOwnerName))
                    e.OtherOwnerName = GetPetTabHeroDisplayName(u);
            }

            // 3. Pets guardados em InventorySystem.OwnedPetIds (e fallback para eventuais pets ainda não migrados em Stacks)
            var inv = _inventory ?? ResolveSession()?.Inventory;
            if (inv != null)
            {
                if (inv.OwnedPetIds != null)
                {
                    for (int i = 0; i < inv.OwnedPetIds.Count; i++)
                    {
                        var def = ResolvePetDefinition(inv.OwnedPetIds[i]);
                        if (def == null) continue;
                        GetOrCreate(def).StoredCount++;
                    }
                }
                if (inv.Stacks != null)
                {
                    for (int i = 0; i < inv.Stacks.Count; i++)
                    {
                        var st = inv.Stacks[i];
                        if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                        var def = ResolvePetDefinition(st.ItemId);
                        if (def == null) continue;
                        GetOrCreate(def).StoredCount += st.Quantity;
                    }
                }
            }

            foreach (var kv in map)
                _petsTabAllEntries.Add(kv.Value);

            _petsTabAllEntries.Sort(ComparePetEntries);
        }

        private void ApplyPetsTabFiltersAndEnsureSelection()
        {
            _petsTabFilteredEntries.Clear();
            string normQuery = NormalizeSearchText(_petsTabSearchQuery);

            for (int i = 0; i < _petsTabAllEntries.Count; i++)
            {
                var e = _petsTabAllEntries[i];
                if (_petsTabTierFilter > 0 && e.Tier != _petsTabTierFilter) continue;

                if (!string.IsNullOrEmpty(normQuery))
                {
                    bool matched = NormalizeSearchText(e.Def.Name).Contains(normQuery)
                        || NormalizeSearchText(e.Def.Id).Contains(normQuery)
                        || (e.Passive != null && (
                            NormalizeSearchText(e.Passive.NamePt).Contains(normQuery)
                            || NormalizeSearchText(e.Passive.DescriptionPt).Contains(normQuery)));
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

        private static int ComparePetEntries(PetTabEntry a, PetTabEntry b)
        {
            if (a.IsEquippedOnSelectedHero != b.IsEquippedOnSelectedHero)
                return a.IsEquippedOnSelectedHero ? -1 : 1;

            int tierCmp = b.Tier.CompareTo(a.Tier);
            if (tierCmp != 0) return tierCmp;

            return string.Compare(a.Def.Name ?? a.Def.Id, b.Def.Name ?? b.Def.Id, StringComparison.OrdinalIgnoreCase);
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
            var def = ItemCatalog.Get(itemId.Trim());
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
            if (LocalizationCatalog.IsPortuguese(lang))
                return FormatRarityPtBr(tier);
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return "Rare";
                case EquipmentRarityTier.Epic: return "Epic";
                case EquipmentRarityTier.Legendary: return "Legendary";
                case EquipmentRarityTier.UltraLegendary: return "Ultra Legendary";
                case EquipmentRarityTier.Unique: return "Unique";
                case EquipmentRarityTier.BossUnique: return "Boss Unique";
                default: return "Common";
            }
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

        private static VisualElement BuildMiniBadge(string text, Color borderCol, Color textCol)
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
            float floorY = r.height * 0.80f;

            // Elipse sutil de pedestal metálico em dourado/raridade sobre fundo preto absoluto
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.30f);
            p.lineWidth = 1.25f;
            DrawEllipseStroke(p, cx, floorY, r.width * 0.30f, r.height * 0.08f, 36);

            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.14f);
            p.lineWidth = 1f;
            DrawEllipseStroke(p, cx, floorY, r.width * 0.40f, r.height * 0.11f, 36);

            // Cantoneiras de precisão (champagne-gold / rarity hairline)
            float len = 12f;
            float inset = 8f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.55f);
            p.lineWidth = 1.5f;

            // Superior esquerdo
            p.BeginPath();
            p.MoveTo(new Vector2(inset, inset + len));
            p.LineTo(new Vector2(inset, inset));
            p.LineTo(new Vector2(inset + len, inset));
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
