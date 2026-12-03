using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Especificação visual e de identidade de cada vendedor para o motor universal de loja
    /// (<see cref="UniversalNpcShopView"/>).
    /// TODAS as lojas do Planet Discover usam exatamente a mesma lógica e ergonomia;
    /// basta trocar o <see cref="UniversalShopThemeSpec"/> (retrato, fundo, molduras, medalhões,
    /// cores, falas e Buy Back) para adaptar visualmente a qualquer NPC comerciante do universo.
    /// </summary>
    public sealed class UniversalShopThemeSpec
    {
        public string VendorDisplayName = "GURIM KORR";
        public string VendorSubtitle = "Anão Mercador";

        // Retrato e fundo exclusivos do vendedor (podem ser trocados por cada loja/planeta)
        public string VendorPortraitResourcePath = "Textures/UI/Shop/shop_portrait_gurim_korr";
        public string FallbackPortraitKey = "koor_dwarf";
        public string BackdropResourcePath = "Textures/UI/Shop/shop_bg_dwarf_workshop";
        public string PerimeterFrameResourcePath = "Textures/UI/Shop/shop_frame_perimeter";
        public string PortraitRingResourcePath = "Textures/UI/Shop/shop_frame_portrait_ring";

        // Artes oficiais do kit universal da Loja (substituíveis por vendedor sem tocar na lógica)
        public string TabBannerActivePath = "Textures/UI/Shop/shop_tab_banner_active";
        public string TabBannerInactivePath = "Textures/UI/Shop/shop_tab_banner_inactive";
        public string MedallionRingActivePath = "Textures/UI/Shop/shop_medallion_ring_active";
        public string MedallionRingInactivePath = "Textures/UI/Shop/shop_medallion_ring_inactive";
        public string BuyMedallionIconPath = "Textures/UI/Shop/shop_icon_buy_potion";
        public string SellMedallionIconPath = "Textures/UI/Shop/shop_icon_sell_pouch";
        public string BuyBackMedallionIconPath = "Textures/UI/panels/icon_tab_buyback";
        public string CloseMedallionIconPath = "Textures/UI/Shop/shop_icon_close_x";

        public string ListPanelFramePath = "Textures/UI/Shop/shop_panel_list_frame";
        public string ItemCardSelectedPath = "Textures/UI/Shop/shop_item_card_selected";
        public string ItemCardNormalPath = "Textures/UI/Shop/shop_item_card_normal";
        public string ActionButtonChamferPath = "Textures/UI/Shop/shop_btn_action_chamfer";
        public string SquareButtonFramePath = "Textures/UI/Shop/shop_btn_square_frame";
        public string InputRectFramePath = "Textures/UI/Shop/shop_input_rect_frame";
        public string AffinityBarFramePath = "Textures/UI/Shop/shop_affinity_bar_frame";
        public string AffinityBarFillPath = "Textures/UI/Shop/shop_affinity_bar_fill";
        public string InspectorBoxFramePath = "Textures/UI/Shop/shop_inspector_box";

        // Paleta de destaque personalizável por vendedor (padrão = bronze antigo + ciano cósmico)
        public Color AccentCyan = new Color(0.32f, 0.94f, 0.98f, 1f);
        public Color AccentGold = new Color(0.96f, 0.81f, 0.42f, 1f);
        public Color BronzeBorder = new Color(0.57f, 0.48f, 0.31f, 1f);
        public Color BronzeBorderDark = new Color(0.30f, 0.25f, 0.16f, 1f);
        public Color BackdropTint = new Color(0.04f, 0.055f, 0.075f, 0.96f);
        public Color CardBg = new Color(0.07f, 0.085f, 0.105f, 0.90f);
        public Color CardSelectedBg = new Color(0.09f, 0.17f, 0.20f, 0.92f);

        public string MarkupReasonText = "Juros de Escassez";
        public string ZeroMarkupReasonText = "0% Juros · Nave-Mãe";
        public bool ShowBuyBackTab;
        public bool ShowJunkSellButton = true;
        public bool ShowBackToHubLabel;

        public string[] IdleQuotes =
        {
            "\"Suprimentos raros custam caro por aqui.\""
        };

        public string[] BuyQuotes =
        {
            "\"Boa escolha, viajante! Vai salvar sua pele lá embaixo.\"",
            "\"Qualidade de forja anã — pode confiar.\""
        };

        public string[] SellQuotes =
        {
            "\"Soberanos na mão e mochila mais leve. Negócio justo!\"",
            "\"Compro tudo o que brilha ou presta para derreter.\""
        };

        public string[] ErrorQuotes =
        {
            "\"Soberanos curtos ou mochila lotada, viajante.\"",
            "\"Sem negócio enquanto não houver espaço ou ouro.\""
        };

        public static UniversalShopThemeSpec CreateKoorCavernDwarf()
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = "GURIM KORR",
                VendorSubtitle = "Anão Mercador",
                VendorPortraitResourcePath = "Textures/UI/Shop/shop_portrait_gurim_korr",
                FallbackPortraitKey = "koor_dwarf",
                BackdropResourcePath = "Textures/UI/Shop/shop_bg_dwarf_workshop",
                MarkupReasonText = "Juros de Escassez",
                ZeroMarkupReasonText = "0% Juros · Nave-Mãe",
                ShowBuyBackTab = false,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false,
                IdleQuotes = new[]
                {
                    "\"Suprimentos raros custam caro por aqui.\"",
                    "\"Subterrâneo perigoso... +50% nas poções e pago 25% no que você trouxer.\""
                },
                BuyQuotes = new[]
                {
                    "\"Guarde bem esse frasco — o subterrâneo não perdoa!\"",
                    "\"Excelente escolha. Soberanos bem gastos, viajante!\""
                },
                SellQuotes = new[]
                {
                    "\"Pago 25% limpo em Soberanos. Traz mais quando achar!\"",
                    "\"Boa peça! Já entrou no meu baú de comércio.\""
                }
            };
        }

        public static UniversalShopThemeSpec CreateMotherShipDwarf()
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = "GURIM KORR",
                VendorSubtitle = "Mercador da Nave-Mãe",
                VendorPortraitResourcePath = "Textures/UI/Shop/shop_portrait_gurim_korr",
                FallbackPortraitKey = "koor_dwarf",
                BackdropResourcePath = "Textures/UI/Shop/shop_bg_dwarf_workshop",
                MarkupReasonText = "Juros Locais",
                ZeroMarkupReasonText = "0% Juros · Sala de Máquinas",
                ShowBuyBackTab = true,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = true,
                IdleQuotes = new[]
                {
                    "\"Na Sala de Máquinas é 0% de juros e estoque liberado!\"",
                    "\"Vendeu algo por engano? Eu seguro no Buy Back (+5%) até a Nave decolar.\""
                },
                BuyQuotes = new[]
                {
                    "\"Equipamento de primeira direto da oficina da Nave-Mãe!\"",
                    "\"Negócio fechado sem juros — parceria de tripulação!\""
                },
                SellQuotes = new[]
                {
                    "\"Soberanos creditados! Se mudar de ideia, confira a aba Buy Back.\"",
                    "\"Ótima venda! Mochila leve para a próxima expedição.\""
                }
            };
        }

        public static UniversalShopThemeSpec CreatePlanetaryMerchant(
            string vendorName,
            string vendorSubtitle,
            string portraitResourcePath = null,
            string backdropResourcePath = null,
            bool showBuyBack = true)
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = string.IsNullOrWhiteSpace(vendorName) ? "MERCADOR" : vendorName.ToUpperInvariant(),
                VendorSubtitle = string.IsNullOrWhiteSpace(vendorSubtitle) ? "Comerciante Estelar" : vendorSubtitle,
                VendorPortraitResourcePath = string.IsNullOrWhiteSpace(portraitResourcePath)
                    ? "Textures/UI/Shop/shop_portrait_gurim_korr"
                    : portraitResourcePath,
                BackdropResourcePath = string.IsNullOrWhiteSpace(backdropResourcePath)
                    ? "Textures/UI/Shop/shop_bg_dwarf_workshop"
                    : backdropResourcePath,
                ShowBuyBackTab = showBuyBack,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false
            };
        }
    }

    /// <summary>
    /// Interface AAA Universal de Loja NPC de Planet Discover (padrão oficial 3 colunas com artes Google Flow):
    /// - Coluna Esquerda: Medalhões circulares com banners pontiagudos (COMPRAR / VENDER / BUY BACK / FECHAR [ESC])
    /// - Coluna Central: Busca + 5 abas com sublinhado dourado + Ordenação + Painel com cards neon/bronze,
    ///   preço original riscado em vermelho, stepper [- 01 + / MÁX], botão chanfrado e rodapé (Mochila + VENDER SUCATA)
    /// - Coluna Direita: Vendedor + Retrato circular com moldura ornamentada, fala reativa,
    ///   Saldo em Soberanos, barra energética de Afinidade e Inspetor detalhado do item em foco.
    /// </summary>
    public sealed class UniversalNpcShopView
    {
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private readonly VisualElement _host;
        private readonly Func<GameSession> _sessionProvider;
        private readonly Func<NpcMerchantShop> _shopProvider;
        private readonly UniversalShopThemeSpec _theme;
        private readonly Action _onCloseOrBack;
        private readonly Action _onTradeCompleted;
        private readonly Action<string, bool> _onStatusToast;

        // Estado interativo persistido entre refreshes
        private ShopModeTab _activeMode = ShopModeTab.Buy;
        private ShopCategoryFilter _activeCategory = ShopCategoryFilter.All;
        private ShopSortMode _sortMode = ShopSortMode.Name;
        private string _searchQuery = string.Empty;
        private string _selectedRowKey = string.Empty;
        private readonly Dictionary<string, int> _rowQuantities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private string _currentQuote;
        private int _quoteCounter;

        // Referências internas para atualização sem destruir o TextField de busca
        private VisualElement _rootContainer;
        private VisualElement _leftColumn;
        private VisualElement _categoryTabsRow;
        private Label _sortButtonLabel;
        private ScrollView _listScroll;
        private Label _backpackLabel;
        private VisualElement _sellJunkBtn;
        private Label _sellJunkLabel;
        private Label _quoteLabel;
        private Label _goldNumberLabel;
        private Label _affinityLabel;
        private VisualElement _affinityFillClip;
        private VisualElement _inspectorContent;
        private TextField _searchField;

        private readonly List<UniversalShopRowModel> _visibleRows = new List<UniversalShopRowModel>();
        private UniversalShopRowModel _inspectedRow;

        public ShopModeTab ActiveMode => _activeMode;
        public ShopCategoryFilter ActiveCategory => _activeCategory;
        public ShopSortMode ActiveSortMode => _sortMode;

        public bool IsSearchFocused =>
            _searchField != null && _searchField.panel?.focusController?.focusedElement == _searchField;

        public UniversalNpcShopView(
            VisualElement host,
            Func<GameSession> sessionProvider,
            Func<NpcMerchantShop> shopProvider,
            UniversalShopThemeSpec theme,
            Action onCloseOrBack,
            Action onTradeCompleted = null,
            Action<string, bool> onStatusToast = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _sessionProvider = sessionProvider ?? throw new ArgumentNullException(nameof(sessionProvider));
            _shopProvider = shopProvider;
            _theme = theme ?? UniversalShopThemeSpec.CreateKoorCavernDwarf();
            _onCloseOrBack = onCloseOrBack;
            _onTradeCompleted = onTradeCompleted;
            _onStatusToast = onStatusToast;
            _currentQuote = PickQuote(_theme.IdleQuotes, "\"Suprimentos raros custam caro por aqui.\"");

            BuildSkeleton();
            RefreshAll();
        }

        public void SetMode(ShopModeTab mode)
        {
            if (mode == ShopModeTab.BuyBack && !_theme.ShowBuyBackTab)
                mode = ShopModeTab.Buy;
            _activeMode = mode;
            _selectedRowKey = string.Empty;
            _rowQuantities.Clear();
            RefreshAll();
        }

        public void CycleMode(int direction)
        {
            int count = _theme.ShowBuyBackTab ? 3 : 2;
            int next = ((int)_activeMode + (direction >= 0 ? 1 : count - 1)) % count;
            SetMode((ShopModeTab)next);
        }

        public void ResetToDefaultOpenState()
        {
            _activeMode = ShopModeTab.Buy;
            _activeCategory = ShopCategoryFilter.All;
            _sortMode = ShopSortMode.Name;
            _searchQuery = string.Empty;
            _selectedRowKey = string.Empty;
            _rowQuantities.Clear();
            _currentQuote = PickQuote(_theme.IdleQuotes, "\"Suprimentos raros custam caro por aqui.\"");
            if (_searchField != null)
                _searchField.SetValueWithoutNotify(string.Empty);
            RefreshAll();
        }

        public void RefreshAll()
        {
            RebuildLeftMedallions();
            RebuildCategoryTabs();
            UpdateSortButtonText();
            RebuildItemList();
            RefreshRightSummary();
            RefreshFooter();
            RefreshInspector(_inspectedRow);
        }

        // =========================================================================
        // 1. ESQUELETO DE 3 COLUNAS COM ARTES OFICIAIS GOOGLE FLOW
        // =========================================================================
        private void BuildSkeleton()
        {
            _host.Clear();

            _rootContainer = new VisualElement();
            _rootContainer.name = "UniversalShopRoot";
            _rootContainer.AddToClassList("pd-shop-clean");
            _rootContainer.style.flexGrow = 1;
            _rootContainer.style.width = Length.Percent(100);
            _rootContainer.style.height = Length.Percent(100);
            _rootContainer.style.flexDirection = FlexDirection.Row;
            _rootContainer.style.alignItems = Align.Stretch;
            _rootContainer.style.paddingLeft = 22;
            _rootContainer.style.paddingRight = 24;
            _rootContainer.style.paddingTop = 22;
            _rootContainer.style.paddingBottom = 22;
            _rootContainer.style.backgroundColor = _theme.BackdropTint;
            _rootContainer.style.overflow = Overflow.Hidden;
            SetRadius(_rootContainer, 10f);

            // Camada 0: Fundo atmosférico da Oficina do Anão (full-bleed)
            var bgTex = LoadTex(_theme.BackdropResourcePath);
            if (bgTex != null)
            {
                var bgImg = new Image { image = bgTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                StretchFill(bgImg);
                _rootContainer.Add(bgImg);

                // Véu escuro suave para máxima legibilidade de textos, abas e saldo
                var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
                StretchFill(scrim);
                scrim.style.backgroundColor = new Color(0.02f, 0.035f, 0.05f, 0.50f);
                _rootContainer.Add(scrim);
            }

            // Camada 1: Moldura perimetral dourada ornamentada com losango inferior
            var perimTex = LoadTex(_theme.PerimeterFrameResourcePath);
            if (perimTex != null)
            {
                var perimImg = new Image { image = perimTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(perimImg);
                perimImg.style.left = 4; perimImg.style.right = 4;
                perimImg.style.top = 4; perimImg.style.bottom = 4;
                _rootContainer.Add(perimImg);
            }

            // ---- COLUNA ESQUERDA: MEDALHÕES CIRCULARES + BANNERS PONTIAGUDOS (responsiva) ----
            _leftColumn = new VisualElement();
            _leftColumn.name = "ShopLeftColumn";
            _leftColumn.style.width = Length.Percent(19);
            _leftColumn.style.minWidth = 200;
            _leftColumn.style.maxWidth = 256;
            _leftColumn.style.flexShrink = 0;
            _leftColumn.style.flexDirection = FlexDirection.Column;
            _leftColumn.style.justifyContent = Justify.Center;
            _leftColumn.style.alignItems = Align.Stretch;
            _leftColumn.style.marginRight = 14;
            _rootContainer.Add(_leftColumn);

            // ---- COLUNA CENTRAL: 5 ABAS + BUSCA/ORDENAÇÃO + PAINEL DE CARDS + RODAPÉ (100% responsiva, ZERO corte) ----
            var centerCol = new VisualElement();
            centerCol.name = "ShopCenterColumn";
            centerCol.style.flexGrow = 1;
            centerCol.style.flexShrink = 1;
            centerCol.style.minWidth = 0;
            centerCol.style.minHeight = 0;
            centerCol.style.flexDirection = FlexDirection.Column;
            centerCol.style.marginRight = 14;
            centerCol.style.overflow = Overflow.Hidden;

            // Linha 1: 5 Abas de Categoria (altura travada com flexShrink = 0 para nunca esmagar!)
            _categoryTabsRow = new VisualElement();
            _categoryTabsRow.style.flexDirection = FlexDirection.Row;
            _categoryTabsRow.style.justifyContent = Justify.SpaceBetween;
            _categoryTabsRow.style.alignItems = Align.Center;
            _categoryTabsRow.style.flexShrink = 0;
            _categoryTabsRow.style.minHeight = 32;
            _categoryTabsRow.style.paddingLeft = 4;
            _categoryTabsRow.style.paddingRight = 4;
            _categoryTabsRow.style.marginBottom = 6;
            _categoryTabsRow.style.borderBottomWidth = 1;
            _categoryTabsRow.style.borderBottomColor = new Color(0.56f, 0.46f, 0.28f, 0.52f);
            centerCol.Add(_categoryTabsRow);

            // Linha 2: Busca (esquerda) + Ordenar (direita) lado a lado sem sobreposição!
            var toolsRow = new VisualElement();
            toolsRow.style.flexDirection = FlexDirection.Row;
            toolsRow.style.justifyContent = Justify.SpaceBetween;
            toolsRow.style.alignItems = Align.Center;
            toolsRow.style.flexShrink = 0;
            toolsRow.style.height = 32;
            toolsRow.style.marginBottom = 8;

            var searchWrap = new VisualElement();
            searchWrap.style.flexDirection = FlexDirection.Row;
            searchWrap.style.alignItems = Align.Center;
            searchWrap.style.flexGrow = 1;
            searchWrap.style.flexShrink = 1;
            searchWrap.style.minWidth = 140;
            searchWrap.style.maxWidth = 300;
            searchWrap.style.height = 30;
            searchWrap.style.marginRight = 10;
            searchWrap.style.paddingLeft = 10;
            searchWrap.style.paddingRight = 10;
            searchWrap.style.backgroundColor = new Color(0.045f, 0.055f, 0.075f, 0.94f);
            SetBorder(searchWrap, 1.3f, _theme.BronzeBorderDark);
            SetRadius(searchWrap, 5f);

            var searchIcon = new Label("⌕");
            searchIcon.pickingMode = PickingMode.Ignore;
            searchIcon.style.fontSize = 14;
            searchIcon.style.color = new Color(0.76f, 0.72f, 0.62f);
            searchIcon.style.marginRight = 5;
            searchWrap.Add(searchIcon);

            _searchField = new TextField();
            _searchField.name = "ShopSearchField";
            _searchField.style.flexGrow = 1;
            _searchField.style.height = 24;
            _searchField.style.marginLeft = 0; _searchField.style.marginRight = 0;
            _searchField.style.marginTop = 0; _searchField.style.marginBottom = 0;
            var textInput = _searchField.Q(TextField.textInputUssName);
            if (textInput != null)
            {
                textInput.style.backgroundColor = Color.clear;
                SetBorder(textInput, 0f, Color.clear);
                textInput.style.color = new Color(0.94f, 0.92f, 0.86f);
                textInput.style.fontSize = 12f;
                textInput.style.paddingLeft = 2;
                textInput.style.paddingTop = 2;
            }

            var placeholder = new Label("Buscar item...");
            placeholder.pickingMode = PickingMode.Ignore;
            placeholder.style.position = Position.Absolute;
            placeholder.style.left = 28;
            placeholder.style.top = 6;
            placeholder.style.fontSize = 11.5f;
            placeholder.style.color = new Color(0.58f, 0.56f, 0.52f);
            searchWrap.Add(_searchField);
            searchWrap.Add(placeholder);

            _searchField.RegisterValueChangedCallback(evt =>
            {
                _searchQuery = evt.newValue ?? string.Empty;
                placeholder.style.display = string.IsNullOrEmpty(_searchQuery) ? DisplayStyle.Flex : DisplayStyle.None;
                RebuildItemList();
                RefreshInspector(_inspectedRow);
            });

            toolsRow.Add(searchWrap);

            var sortBtn = new VisualElement();
            sortBtn.style.height = 30;
            sortBtn.style.minWidth = 142;
            sortBtn.style.flexShrink = 0;
            sortBtn.style.paddingLeft = 12;
            sortBtn.style.paddingRight = 12;
            sortBtn.style.alignItems = Align.Center;
            sortBtn.style.justifyContent = Justify.Center;
            sortBtn.style.backgroundColor = new Color(0.07f, 0.08f, 0.10f, 0.95f);
            SetBorder(sortBtn, 1.3f, _theme.BronzeBorderDark);
            SetRadius(sortBtn, 5f);

            _sortButtonLabel = new Label("▼ Ordenar: Nome");
            _sortButtonLabel.pickingMode = PickingMode.Ignore;
            _sortButtonLabel.style.fontSize = 11.5f;
            _sortButtonLabel.style.color = new Color(0.88f, 0.84f, 0.76f);
            sortBtn.Add(_sortButtonLabel);

            sortBtn.RegisterCallback<ClickEvent>(_ =>
            {
                _sortMode = (ShopSortMode)(((int)_sortMode + 1) % 4);
                UpdateSortButtonText();
                RebuildItemList();
            });
            toolsRow.Add(sortBtn);
            centerCol.Add(toolsRow);

            // Painel Principal da Lista de Itens (moldura obsidiana limpa com minHeight = 0 p/ scroll real sem empurrar o rodapé!)
            var listFrame = new VisualElement();
            listFrame.style.flexGrow = 1;
            listFrame.style.flexShrink = 1;
            listFrame.style.minHeight = 0;
            listFrame.style.paddingLeft = 10;
            listFrame.style.paddingRight = 10;
            listFrame.style.paddingTop = 10;
            listFrame.style.paddingBottom = 10;
            listFrame.style.backgroundColor = new Color(0.036f, 0.044f, 0.060f, 0.93f);
            listFrame.style.overflow = Overflow.Hidden;
            SetBorder(listFrame, 1.8f, _theme.BronzeBorder);
            SetRadius(listFrame, 7f);

            _listScroll = new ScrollView(ScrollViewMode.Vertical);
            _listScroll.style.flexGrow = 1;
            _listScroll.style.flexShrink = 1;
            _listScroll.style.minHeight = 0;
            _listScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _listScroll.contentContainer.style.paddingRight = 6;
            _listScroll.contentContainer.style.paddingBottom = 8;
            listFrame.Add(_listScroll);
            centerCol.Add(listFrame);

            // Rodapé central fixo dentro da moldura (flexShrink = 0): Mochila X/80 + VENDER SUCATA
            var footerRow = new VisualElement();
            footerRow.style.flexDirection = FlexDirection.Row;
            footerRow.style.justifyContent = Justify.FlexEnd;
            footerRow.style.alignItems = Align.Center;
            footerRow.style.flexShrink = 0;
            footerRow.style.height = 36;
            footerRow.style.marginTop = 8;

            _backpackLabel = new Label("Mochila: 0/80");
            _backpackLabel.style.fontSize = 14f;
            _backpackLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _backpackLabel.style.color = new Color(0.88f, 0.84f, 0.74f);
            _backpackLabel.style.marginRight = 14;
            footerRow.Add(_backpackLabel);

            if (_theme.ShowJunkSellButton)
            {
                _sellJunkBtn = new VisualElement();
                _sellJunkBtn.style.height = 32;
                _sellJunkBtn.style.minWidth = 166;
                _sellJunkBtn.style.paddingLeft = 14;
                _sellJunkBtn.style.paddingRight = 14;
                _sellJunkBtn.style.alignItems = Align.Center;
                _sellJunkBtn.style.justifyContent = Justify.Center;
                _sellJunkBtn.style.backgroundColor = new Color(0.11f, 0.10f, 0.09f, 0.96f);
                SetBorder(_sellJunkBtn, 1.4f, _theme.BronzeBorder);
                SetRadius(_sellJunkBtn, 5f);

                _sellJunkLabel = new Label("⚙ VENDER SUCATA");
                _sellJunkLabel.pickingMode = PickingMode.Ignore;
                _sellJunkLabel.style.fontSize = 12f;
                _sellJunkLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                _sellJunkLabel.style.color = new Color(0.94f, 0.88f, 0.74f);
                _sellJunkBtn.Add(_sellJunkLabel);

                _sellJunkBtn.RegisterCallback<ClickEvent>(_ => OnSellAllJunkClicked());
                footerRow.Add(_sellJunkBtn);
            }

            centerCol.Add(footerRow);
            _rootContainer.Add(centerCol);

            // ---- COLUNA DIREITA: VENDEDOR + RETRATO CIRCULAR + SALDO + AFINIDADE + INSPETOR FULL-SPACE ----
            var rightCol = new VisualElement();
            rightCol.name = "ShopRightColumn";
            rightCol.style.width = Length.Percent(25);
            rightCol.style.minWidth = 270;
            rightCol.style.maxWidth = 356;
            rightCol.style.flexShrink = 0;
            rightCol.style.minHeight = 0;
            rightCol.style.flexDirection = FlexDirection.Column;
            rightCol.style.alignItems = Align.Stretch;

            // Título do Vendedor
            var vendorHeader = new Label($"{_theme.VendorDisplayName} — {_theme.VendorSubtitle}");
            vendorHeader.style.flexShrink = 0;
            vendorHeader.style.fontSize = 14f;
            vendorHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            vendorHeader.style.color = new Color(0.95f, 0.88f, 0.68f);
            vendorHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            vendorHeader.style.marginBottom = 2;
            vendorHeader.style.whiteSpace = WhiteSpace.Normal;
            rightCol.Add(vendorHeader);

            // Retrato Circular centralizado com Moldura Oficial Google Flow (proporcional p/ dar amplo espaço ao Inspetor)
            var portraitWrap = new VisualElement();
            portraitWrap.style.flexShrink = 0;
            portraitWrap.style.alignItems = Align.Center;
            portraitWrap.Add(BuildOrnateCircularPortrait());
            rightCol.Add(portraitWrap);

            // Fala reativa em itálico
            _quoteLabel = new Label(_currentQuote);
            _quoteLabel.style.flexShrink = 0;
            _quoteLabel.style.fontSize = 11.5f;
            _quoteLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            _quoteLabel.style.color = new Color(0.86f, 0.82f, 0.74f);
            _quoteLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _quoteLabel.style.whiteSpace = WhiteSpace.Normal;
            _quoteLabel.style.marginTop = 2;
            _quoteLabel.style.marginBottom = 6;
            _quoteLabel.style.minHeight = 28;
            rightCol.Add(_quoteLabel);

            // Bloco SEU SALDO
            var balanceTitle = new Label("SEU SALDO");
            balanceTitle.style.flexShrink = 0;
            balanceTitle.style.fontSize = 11.5f;
            balanceTitle.style.color = new Color(0.82f, 0.78f, 0.70f);
            balanceTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            rightCol.Add(balanceTitle);

            var goldRow = new VisualElement();
            goldRow.style.flexShrink = 0;
            goldRow.style.flexDirection = FlexDirection.Row;
            goldRow.style.alignItems = Align.FlexEnd;
            goldRow.style.justifyContent = Justify.Center;
            goldRow.style.marginTop = 1;
            goldRow.style.marginBottom = 4;

            _goldNumberLabel = new Label("0");
            _goldNumberLabel.style.fontSize = 25;
            _goldNumberLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _goldNumberLabel.style.color = _theme.AccentGold;
            _goldNumberLabel.style.marginRight = 6;

            var goldUnit = new Label("SOBERANOS");
            goldUnit.style.fontSize = 13.5f;
            goldUnit.style.unityFontStyleAndWeight = FontStyle.Bold;
            goldUnit.style.color = new Color(0.96f, 0.85f, 0.56f);
            goldUnit.style.marginBottom = 3;

            goldRow.Add(_goldNumberLabel);
            goldRow.Add(goldUnit);
            rightCol.Add(goldRow);

            // Bloco AFINIDADE + Barra Energética Oficial
            _affinityLabel = new Label("AFINIDADE: Nv. 1 — (+5% Desconto no Nv. 2)");
            _affinityLabel.style.flexShrink = 0;
            _affinityLabel.style.fontSize = 11f;
            _affinityLabel.style.color = new Color(0.84f, 0.78f, 0.66f);
            _affinityLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _affinityLabel.style.marginBottom = 4;
            rightCol.Add(_affinityLabel);

            var affinityTrack = new VisualElement();
            affinityTrack.style.flexShrink = 0;
            affinityTrack.style.width = Length.Percent(100);
            affinityTrack.style.height = 22;
            affinityTrack.style.marginBottom = 8;
            affinityTrack.style.position = Position.Relative;
            affinityTrack.style.justifyContent = Justify.Center;

            var barFrameTex = LoadTex(_theme.AffinityBarFramePath);
            if (barFrameTex != null)
            {
                var frameImg = new Image { image = barFrameTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(frameImg);
                affinityTrack.Add(frameImg);
            }
            else
            {
                affinityTrack.style.backgroundColor = new Color(0.08f, 0.09f, 0.11f, 0.96f);
                SetBorder(affinityTrack, 1.5f, _theme.BronzeBorder);
                SetRadius(affinityTrack, 6f);
            }

            var fillWell = new VisualElement { pickingMode = PickingMode.Ignore };
            fillWell.style.position = Position.Absolute;
            fillWell.style.left = 12; fillWell.style.right = 12;
            fillWell.style.top = 4; fillWell.style.bottom = 4;
            fillWell.style.overflow = Overflow.Hidden;

            _affinityFillClip = new VisualElement { pickingMode = PickingMode.Ignore };
            _affinityFillClip.style.height = Length.Percent(100);
            _affinityFillClip.style.width = Length.Percent(14);
            _affinityFillClip.style.overflow = Overflow.Hidden;

            var barFillTex = LoadTex(_theme.AffinityBarFillPath);
            if (barFillTex != null)
            {
                var fillImg = new Image { image = barFillTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(fillImg);
                _affinityFillClip.Add(fillImg);
            }
            else
            {
                _affinityFillClip.style.backgroundColor = _theme.AccentCyan;
            }
            fillWell.Add(_affinityFillClip);
            affinityTrack.Add(fillWell);
            rightCol.Add(affinityTrack);

            // Caixa do Inspetor de Item — moldura limpa sem retângulo deformado embutido, aproveitando 100% do espaço!
            var inspectorWrap = new VisualElement();
            inspectorWrap.style.width = Length.Percent(100);
            inspectorWrap.style.flexGrow = 1;
            inspectorWrap.style.flexShrink = 1;
            inspectorWrap.style.minHeight = 0;
            inspectorWrap.style.paddingLeft = 14;
            inspectorWrap.style.paddingRight = 14;
            inspectorWrap.style.paddingTop = 12;
            inspectorWrap.style.paddingBottom = 12;
            inspectorWrap.style.backgroundColor = new Color(0.042f, 0.052f, 0.072f, 0.96f);
            inspectorWrap.style.overflow = Overflow.Hidden;
            SetBorder(inspectorWrap, 1.8f, _theme.BronzeBorder);
            SetRadius(inspectorWrap, 7f);

            var inspectorScroll = new ScrollView(ScrollViewMode.Vertical);
            inspectorScroll.style.flexGrow = 1;
            inspectorScroll.style.flexShrink = 1;
            inspectorScroll.style.minHeight = 0;
            inspectorScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            inspectorScroll.contentContainer.style.flexGrow = 1;
            _inspectorContent = new VisualElement();
            _inspectorContent.style.flexGrow = 1;
            _inspectorContent.style.flexDirection = FlexDirection.Column;
            _inspectorContent.style.justifyContent = Justify.SpaceBetween;
            inspectorScroll.Add(_inspectorContent);
            inspectorWrap.Add(inspectorScroll);
            rightCol.Add(inspectorWrap);

            _rootContainer.Add(rightCol);
            _host.Add(_rootContainer);
        }

        // =========================================================================
        // 2. COLUNA ESQUERDA — MEDALHÕES + BANNERS PONTIAGUDOS (ARTES FLOW)
        // =========================================================================
        private void RebuildLeftMedallions()
        {
            if (_leftColumn == null) return;
            _leftColumn.Clear();

            var shop = ResolveShop();
            bool hasMarkup = shop != null && shop.BuyMarkupMultiplier > 1.001f;
            int rawMarkupPct = shop != null ? Mathf.RoundToInt((shop.BuyMarkupMultiplier - 1f) * 100f) : 0;
            int discountPct = shop != null ? shop.AffinityDiscountPercent : 0;

            string buyBadge;
            if (hasMarkup)
            {
                int netMarkup = Math.Max(0, rawMarkupPct - discountPct);
                buyBadge = netMarkup > 0 ? $"[+{netMarkup}%]" : "[0%]";
            }
            else
            {
                buyBadge = discountPct > 0 ? $"[-{discountPct}%]" : "[0% JUROS]";
            }

            _leftColumn.Add(BuildMedallionBannerButton(
                title: "COMPRAR",
                subBadge: buyBadge,
                iconResourcePath: _theme.BuyMedallionIconPath,
                isCloseKeycap: false,
                isActive: _activeMode == ShopModeTab.Buy,
                compactHeight: _theme.ShowBuyBackTab,
                onClick: () => SetMode(ShopModeTab.Buy)));

            _leftColumn.Add(BuildMedallionBannerButton(
                title: "VENDER",
                subBadge: "[25%]",
                iconResourcePath: _theme.SellMedallionIconPath,
                isCloseKeycap: false,
                isActive: _activeMode == ShopModeTab.Sell,
                compactHeight: _theme.ShowBuyBackTab,
                onClick: () => SetMode(ShopModeTab.Sell)));

            if (_theme.ShowBuyBackTab)
            {
                int bbCount = shop?.BuybackItems != null ? shop.BuybackItems.Count : 0;
                _leftColumn.Add(BuildMedallionBannerButton(
                    title: "BUY BACK",
                    subBadge: bbCount > 0 ? $"[+5% · {bbCount}]" : "[+5%]",
                    iconResourcePath: _theme.BuyBackMedallionIconPath,
                    isCloseKeycap: false,
                    isActive: _activeMode == ShopModeTab.BuyBack,
                    compactHeight: true,
                    onClick: () => SetMode(ShopModeTab.BuyBack)));
            }

            _leftColumn.Add(BuildMedallionBannerButton(
                title: _theme.ShowBackToHubLabel ? "VOLTAR" : "FECHAR",
                subBadge: "ESC",
                iconResourcePath: _theme.CloseMedallionIconPath,
                isCloseKeycap: true,
                isActive: false,
                compactHeight: _theme.ShowBuyBackTab,
                onClick: () => _onCloseOrBack?.Invoke()));
        }

        private VisualElement BuildMedallionBannerButton(
            string title,
            string subBadge,
            string iconResourcePath,
            bool isCloseKeycap,
            bool isActive,
            bool compactHeight,
            Action onClick)
        {
            float totalH = compactHeight ? 84f : 98f;
            float medallionSize = compactHeight ? 76f : 88f;

            var btn = new VisualElement();
            btn.style.height = totalH;
            btn.style.flexShrink = 0;
            btn.style.marginBottom = compactHeight ? 8 : 12;
            btn.style.position = Position.Relative;
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;

            // 1. Banner Pontiagudo à direita (arte real shop_tab_banner_active / inactive)
            var bannerWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            bannerWrap.style.position = Position.Absolute;
            bannerWrap.style.left = medallionSize * 0.48f;
            bannerWrap.style.right = 0;
            bannerWrap.style.top = compactHeight ? 8 : 11;
            bannerWrap.style.bottom = compactHeight ? 8 : 11;

            var bannerTex = LoadTex(isActive ? _theme.TabBannerActivePath : _theme.TabBannerInactivePath);
            Image bannerImg = null;
            if (bannerTex != null)
            {
                bannerImg = new Image { image = bannerTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(bannerImg);
                bannerWrap.Add(bannerImg);
            }
            else
            {
                bannerWrap.style.backgroundColor = isActive
                    ? new Color(0.11f, 0.25f, 0.27f, 0.96f)
                    : new Color(0.08f, 0.085f, 0.095f, 0.94f);
                SetBorder(bannerWrap, 1.8f, isActive ? _theme.AccentCyan : _theme.BronzeBorder);
                SetRadius(bannerWrap, 8f);
            }
            btn.Add(bannerWrap);

            // 2. Medalhão Circular sobreposto à esquerda (fundo escuro + ícone + anel oficial por cima)
            var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
            medallion.style.width = medallionSize;
            medallion.style.height = medallionSize;
            medallion.style.flexShrink = 0;
            medallion.style.alignItems = Align.Center;
            medallion.style.justifyContent = Justify.Center;
            medallion.style.position = Position.Relative;

            var innerDisk = new VisualElement { pickingMode = PickingMode.Ignore };
            float diskSize = medallionSize * 0.78f;
            innerDisk.style.width = diskSize;
            innerDisk.style.height = diskSize;
            innerDisk.style.backgroundColor = isActive
                ? new Color(0.05f, 0.14f, 0.17f, 0.96f)
                : new Color(0.06f, 0.07f, 0.08f, 0.96f);
            innerDisk.style.alignItems = Align.Center;
            innerDisk.style.justifyContent = Justify.Center;
            SetRadius(innerDisk, diskSize * 0.5f);

            var iconTex = LoadTex(iconResourcePath);
            if (iconTex != null)
            {
                var iconImg = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                float iconScale = iconResourcePath != null && iconResourcePath.Contains("sell_pouch") ? 0.94f : 0.74f;
                iconImg.style.width = diskSize * iconScale;
                iconImg.style.height = diskSize * iconScale;
                innerDisk.Add(iconImg);
            }
            medallion.Add(innerDisk);

            var ringTex = LoadTex(isActive ? _theme.MedallionRingActivePath : _theme.MedallionRingInactivePath);
            Image ringImg = null;
            if (ringTex != null)
            {
                ringImg = new Image { image = ringTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                StretchFill(ringImg);
                medallion.Add(ringImg);
            }
            else
            {
                SetBorder(innerDisk, 3f, isActive ? _theme.AccentCyan : _theme.BronzeBorder);
            }
            btn.Add(medallion);

            // 3. Textos centralizados no corpo do banner
            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexGrow = 1;
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.alignItems = Align.Center;
            textCol.style.justifyContent = Justify.Center;
            textCol.style.paddingLeft = 2;
            textCol.style.paddingRight = 22;

            var titleLbl = new Label(title);
            titleLbl.pickingMode = PickingMode.Ignore;
            titleLbl.style.fontSize = compactHeight ? 15.5f : 17.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = isActive ? new Color(0.99f, 0.95f, 0.82f) : new Color(0.90f, 0.84f, 0.70f);
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            textCol.Add(titleLbl);

            if (isCloseKeycap)
            {
                var keycap = new VisualElement { pickingMode = PickingMode.Ignore };
                keycap.style.marginTop = 4;
                keycap.style.width = 48;
                keycap.style.height = 28;
                keycap.style.alignItems = Align.Center;
                keycap.style.justifyContent = Justify.Center;
                ApplyStretchedBackdrop(keycap, _theme.SquareButtonFramePath, new Color(0.18f, 0.17f, 0.15f, 0.95f), _theme.BronzeBorder);

                var escLbl = new Label(subBadge);
                escLbl.pickingMode = PickingMode.Ignore;
                escLbl.style.fontSize = 13;
                escLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                escLbl.style.color = new Color(0.92f, 0.88f, 0.78f);
                keycap.Add(escLbl);
                textCol.Add(keycap);
            }
            else
            {
                var subLbl = new Label(subBadge);
                subLbl.pickingMode = PickingMode.Ignore;
                subLbl.style.marginTop = 2;
                subLbl.style.fontSize = compactHeight ? 14 : 15.5f;
                subLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                subLbl.style.color = isActive ? new Color(0.96f, 0.90f, 0.72f) : new Color(0.84f, 0.76f, 0.58f);
                subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                textCol.Add(subLbl);
            }

            btn.Add(textCol);

            btn.RegisterCallback<ClickEvent>(_ => onClick?.Invoke());

            return btn;
        }

        // =========================================================================
        // 3. ABAS DE CATEGORIA + ORDENAÇÃO + LISTA DE CARDS COM ARTES FLOW
        // =========================================================================
        private void RebuildCategoryTabs()
        {
            if (_categoryTabsRow == null) return;
            _categoryTabsRow.Clear();

            AddCategoryTab("TODOS", ShopCategoryFilter.All);
            AddCategoryTab("CONSUMÍVEIS", ShopCategoryFilter.Consumables);
            AddCategoryTab("MATERIAIS", ShopCategoryFilter.Materials);
            AddCategoryTab("EQUIPAMENTOS", ShopCategoryFilter.Equipment);
            AddCategoryTab("OUTROS", ShopCategoryFilter.Other);
        }

        private void AddCategoryTab(string label, ShopCategoryFilter filter)
        {
            bool active = _activeCategory == filter;
            var tab = new Button(() =>
            {
                _activeCategory = filter;
                RebuildCategoryTabs();
                RebuildItemList();
                RefreshInspector(_inspectedRow);
            }) { text = label };

            tab.style.backgroundColor = active ? new Color(0.95f, 0.78f, 0.36f, 0.11f) : Color.clear;
            SetBorder(tab, 0f, Color.clear);
            tab.style.borderBottomWidth = active ? 3f : 0f;
            tab.style.borderBottomColor = active ? _theme.AccentGold : Color.clear;
            tab.style.color = active ? new Color(0.99f, 0.90f, 0.60f) : new Color(0.76f, 0.74f, 0.70f);
            tab.style.fontSize = 13;
            tab.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
            tab.style.paddingLeft = 8;
            tab.style.paddingRight = 8;
            tab.style.paddingTop = 4;
            tab.style.paddingBottom = 6;
            tab.style.marginBottom = -1;
            _categoryTabsRow.Add(tab);
        }

        private void UpdateSortButtonText()
        {
            if (_sortButtonLabel == null) return;
            string modeLabel;
            switch (_sortMode)
            {
                case ShopSortMode.PriceAsc: modeLabel = "Preço ↑"; break;
                case ShopSortMode.PriceDesc: modeLabel = "Preço ↓"; break;
                case ShopSortMode.RarityDesc: modeLabel = "Raridade"; break;
                default: modeLabel = "Nome"; break;
            }
            _sortButtonLabel.text = $"▼ Ordenar: {modeLabel}";
        }

        private void RebuildItemList()
        {
            if (_listScroll == null) return;
            _listScroll.Clear();
            _visibleRows.Clear();

            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            var inv = session?.Inventory;

            var built = UniversalShopLogic.BuildRows(shop, inv, _activeMode, _activeCategory, _sortMode, _searchQuery);
            _visibleRows.AddRange(built);

            if (_visibleRows.Count == 0)
            {
                _inspectedRow = null;
                var emptyBox = new VisualElement();
                emptyBox.style.paddingTop = 48;
                emptyBox.style.alignItems = Align.Center;
                string emptyMsg = _activeMode == ShopModeTab.Sell
                    ? "Nenhum item correspondente na mochila para vender."
                    : (_activeMode == ShopModeTab.BuyBack
                        ? "Nenhum item em Buy Back nesta visita."
                        : "Nenhum item encontrado neste filtro.");
                var emptyLbl = new Label(emptyMsg);
                emptyLbl.style.fontSize = 14;
                emptyLbl.style.color = new Color(0.68f, 0.70f, 0.74f);
                emptyBox.Add(emptyLbl);
                _listScroll.Add(emptyBox);
                return;
            }

            UniversalShopRowModel resolvedSelected = null;
            for (int i = 0; i < _visibleRows.Count; i++)
            {
                if (string.Equals(GetRowKey(_visibleRows[i]), _selectedRowKey, StringComparison.OrdinalIgnoreCase))
                {
                    resolvedSelected = _visibleRows[i];
                    break;
                }
            }
            if (resolvedSelected == null)
            {
                resolvedSelected = _visibleRows[0];
                _selectedRowKey = GetRowKey(resolvedSelected);
            }
            _inspectedRow = resolvedSelected;

            for (int i = 0; i < _visibleRows.Count; i++)
                _listScroll.Add(BuildShopItemCard(_visibleRows[i], inv, shop));
        }

        private VisualElement BuildShopItemCard(UniversalShopRowModel row, InventorySystem inv, NpcMerchantShop shop)
        {
            string rowKey = GetRowKey(row);
            bool isSelected = string.Equals(rowKey, _selectedRowKey, StringComparison.OrdinalIgnoreCase);

            int maxAllowed = UniversalShopLogic.ComputeMaxActionQuantity(row, inv);
            int currentQty = _rowQuantities.TryGetValue(rowKey, out int savedQty) ? savedQty : 1;
            currentQty = Mathf.Clamp(currentQty, 1, Math.Max(1, maxAllowed));
            _rowQuantities[rowKey] = currentQty;

            bool outOfStock = row.Mode == ShopModeTab.Buy && row.MaxStock > 0 && row.AvailableQuantity <= 0;
            bool canAfford = row.Mode == ShopModeTab.Sell || (inv != null && inv.Gold >= row.EffectiveUnitPrice * currentQty);
            bool actionEnabled = !outOfStock && canAfford && row.AvailableQuantity > 0;

            var card = new VisualElement();
            card.style.minHeight = 96;
            card.style.flexShrink = 0;
            card.style.marginBottom = 7;
            card.style.paddingLeft = 12;
            card.style.paddingRight = 12;
            card.style.paddingTop = 9;
            card.style.paddingBottom = 9;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.position = Position.Relative;
            card.style.backgroundColor = isSelected
                ? new Color(0.055f, 0.145f, 0.175f, 0.96f)
                : new Color(0.050f, 0.060f, 0.082f, 0.95f);
            SetBorder(card, isSelected ? 2.2f : 1.3f, isSelected ? _theme.AccentCyan : _theme.BronzeBorder);
            SetRadius(card, 6f);

            // 1. Ícone do item com BORDA PRÓPRIA CERTINHA EM TORNO DO ITEM (zero caixa esticada desalinhada!)
            var iconBox = BuildShopItemIconElement(row.ItemId, row.Rarity, 68f, hasBuiltInSlotFrame: false, highlightCyan: isSelected);
            iconBox.style.marginRight = 12;
            card.Add(iconBox);

            // 2. Bloco Centro-Esquerda: Nome + Estoque + Preço Base
            var infoCol = new VisualElement();
            infoCol.style.flexGrow = 1;
            infoCol.style.flexShrink = 1;
            infoCol.style.minWidth = 0;
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.justifyContent = Justify.Center;
            infoCol.style.marginRight = 8;

            var nameLbl = new Label(row.DisplayName);
            nameLbl.style.fontSize = 15.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = new Color(0.96f, 0.93f, 0.86f);
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            infoCol.Add(nameLbl);

            string stockText;
            if (row.Mode == ShopModeTab.Buy)
                stockText = row.MaxStock > 0 ? $"Estoque: {row.AvailableQuantity}/{row.MaxStock}" : "Estoque: Ilimitado";
            else if (row.Mode == ShopModeTab.Sell)
                stockText = $"Na mochila: ×{row.AvailableQuantity}";
            else
                stockText = $"Disponível: ×{row.AvailableQuantity}";

            var stockLbl = new Label(stockText);
            stockLbl.style.fontSize = 13.5f;
            stockLbl.style.color = outOfStock ? new Color(0.96f, 0.44f, 0.44f) : new Color(0.78f, 0.74f, 0.66f);
            stockLbl.style.marginTop = 2;
            infoCol.Add(stockLbl);

            var oldPriceRow = new VisualElement();
            oldPriceRow.style.flexDirection = FlexDirection.Row;
            oldPriceRow.style.alignItems = Align.Center;
            oldPriceRow.style.marginTop = 2;

            if (row.Mode == ShopModeTab.Buy && (row.HasPriceMarkup || row.HasPriceDiscount))
            {
                var preLbl = new Label("Preço ");
                preLbl.style.fontSize = 13.5f;
                preLbl.style.color = new Color(0.74f, 0.70f, 0.62f);
                oldPriceRow.Add(preLbl);
                oldPriceRow.Add(BuildStrikethroughPriceLabel($"{row.NormalBasePrice:N0} Sob.", row.HasPriceMarkup));
            }
            else if (row.Mode == ShopModeTab.Sell)
            {
                var baseLbl = new Label($"Valor base: {row.NormalBasePrice:N0} Sob.");
                baseLbl.style.fontSize = 12.5f;
                baseLbl.style.color = new Color(0.66f, 0.64f, 0.58f);
                oldPriceRow.Add(baseLbl);
            }
            else if (row.Mode == ShopModeTab.BuyBack)
            {
                var soldLbl = new Label($"Vendido por: {row.NormalBasePrice:N0} Sob.");
                soldLbl.style.fontSize = 12.5f;
                soldLbl.style.color = new Color(0.74f, 0.70f, 0.62f);
                oldPriceRow.Add(soldLbl);
            }
            else
            {
                var baseLbl = new Label($"Preço base: {row.NormalBasePrice:N0} Sob.");
                baseLbl.style.fontSize = 12.5f;
                baseLbl.style.color = new Color(0.66f, 0.64f, 0.58f);
                oldPriceRow.Add(baseLbl);
            }
            infoCol.Add(oldPriceRow);
            card.Add(infoCol);

            // 3. Divisor vertical dourado fino
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.style.width = 1;
            divider.style.height = 68;
            divider.style.backgroundColor = new Color(0.72f, 0.60f, 0.38f, 0.38f);
            divider.style.marginRight = 10;
            card.Add(divider);

            // 4. Bloco Centro-Direita: Preço Atual + Sublabel
            var priceCol = new VisualElement();
            priceCol.style.width = 122;
            priceCol.style.flexShrink = 0;
            priceCol.style.flexDirection = FlexDirection.Column;
            priceCol.style.justifyContent = Justify.Center;
            priceCol.style.marginRight = 8;

            string priceHeader = row.Mode == ShopModeTab.Sell
                ? "Você recebe"
                : (row.Mode == ShopModeTab.BuyBack ? "Recompra" : "Preço atual");
            var priceHeadLbl = new Label(priceHeader);
            priceHeadLbl.style.fontSize = 11.5f;
            priceHeadLbl.style.color = new Color(0.78f, 0.74f, 0.66f);
            priceCol.Add(priceHeadLbl);

            var currentPriceLbl = new Label($"{row.EffectiveUnitPrice:N0} Sob.");
            currentPriceLbl.style.fontSize = 16.5f;
            currentPriceLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            currentPriceLbl.style.color = row.Mode == ShopModeTab.Sell
                ? new Color(0.42f, 0.94f, 0.64f)
                : new Color(0.98f, 0.92f, 0.76f);
            priceCol.Add(currentPriceLbl);

            var reasonLbl = new Label(BuildPriceSublabel(row, shop));
            reasonLbl.style.fontSize = 10f;
            reasonLbl.style.color = row.HasPriceDiscount
                ? _theme.AccentCyan
                : (row.HasPriceMarkup ? new Color(0.94f, 0.76f, 0.44f) : new Color(0.70f, 0.76f, 0.80f));
            reasonLbl.style.whiteSpace = WhiteSpace.Normal;
            priceCol.Add(reasonLbl);
            card.Add(priceCol);

            // 5. Bloco Direita: Linha 1 [- 01 + MÁX] lado a lado + Linha 2 Botão COMPRAR limpo (ZERO corte vertical!)
            var controlsCol = new VisualElement();
            controlsCol.style.width = 148;
            controlsCol.style.flexShrink = 0;
            controlsCol.style.flexDirection = FlexDirection.Column;
            controlsCol.style.alignItems = Align.Stretch;
            controlsCol.style.justifyContent = Justify.Center;

            var stepperRow = new VisualElement();
            stepperRow.style.flexDirection = FlexDirection.Row;
            stepperRow.style.alignItems = Align.Center;
            stepperRow.style.justifyContent = Justify.SpaceBetween;
            stepperRow.style.height = 26;
            stepperRow.style.marginBottom = 6;

            var minusBtn = BuildMicroStepperButton("-", () =>
            {
                int q = Math.Max(1, (_rowQuantities.TryGetValue(rowKey, out int cur) ? cur : 1) - 1);
                _rowQuantities[rowKey] = q;
                _selectedRowKey = rowKey;
                RebuildItemList();
            });

            var qtyLbl = new Label(currentQty.ToString("00"));
            qtyLbl.style.fontSize = 13.5f;
            qtyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            qtyLbl.style.color = new Color(0.96f, 0.93f, 0.86f);
            qtyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            qtyLbl.style.minWidth = 26;

            var plusBtn = BuildMicroStepperButton("+", () =>
            {
                int cap = Math.Max(1, UniversalShopLogic.ComputeMaxActionQuantity(row, inv));
                int q = Math.Min(cap, (_rowQuantities.TryGetValue(rowKey, out int cur) ? cur : 1) + 1);
                _rowQuantities[rowKey] = q;
                _selectedRowKey = rowKey;
                RebuildItemList();
            });

            var maxBtn = new Button(() =>
            {
                _rowQuantities[rowKey] = Math.Max(1, UniversalShopLogic.ComputeMaxActionQuantity(row, inv));
                _selectedRowKey = rowKey;
                RebuildItemList();
            }) { text = "MÁX" };
            maxBtn.style.height = 24;
            maxBtn.style.minWidth = 40;
            maxBtn.style.paddingLeft = 6;
            maxBtn.style.paddingRight = 6;
            maxBtn.style.paddingTop = 0;
            maxBtn.style.paddingBottom = 0;
            maxBtn.style.marginLeft = 4;
            maxBtn.style.marginRight = 0;
            maxBtn.style.marginTop = 0;
            maxBtn.style.marginBottom = 0;
            maxBtn.style.backgroundColor = new Color(0.09f, 0.14f, 0.18f, 0.96f);
            SetBorder(maxBtn, 1.2f, _theme.BronzeBorderDark);
            SetRadius(maxBtn, 4f);
            maxBtn.style.color = new Color(0.88f, 0.92f, 0.96f);
            maxBtn.style.fontSize = 10f;
            maxBtn.style.unityFontStyleAndWeight = FontStyle.Bold;

            stepperRow.Add(minusBtn);
            stepperRow.Add(qtyLbl);
            stepperRow.Add(plusBtn);
            stepperRow.Add(maxBtn);
            controlsCol.Add(stepperRow);

            int totalCost = row.EffectiveUnitPrice * currentQty;
            string actVerb = row.Mode == ShopModeTab.Sell
                ? "VENDER"
                : (row.Mode == ShopModeTab.BuyBack ? "RECOMPRAR" : "COMPRAR");
            string actDelta = row.Mode == ShopModeTab.Sell
                ? $"+ {totalCost:N0} Sob."
                : $"- {totalCost:N0} Sob.";

            var actionBtn = new VisualElement();
            actionBtn.style.height = 42;
            actionBtn.style.flexDirection = FlexDirection.Column;
            actionBtn.style.alignItems = Align.Center;
            actionBtn.style.justifyContent = Justify.Center;
            actionBtn.style.paddingTop = 3;
            actionBtn.style.paddingBottom = 3;
            actionBtn.style.opacity = actionEnabled ? 1f : 0.48f;
            actionBtn.style.backgroundColor = row.Mode == ShopModeTab.Sell
                ? new Color(0.09f, 0.22f, 0.16f, 0.96f)
                : new Color(0.09f, 0.19f, 0.22f, 0.96f);
            SetBorder(actionBtn, 1.5f, isSelected ? _theme.AccentCyan : _theme.BronzeBorder);
            SetRadius(actionBtn, 5f);

            var actTitle = new Label(outOfStock ? "ESGOTADO" : actVerb);
            actTitle.pickingMode = PickingMode.Ignore;
            actTitle.style.fontSize = 11.5f;
            actTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            actTitle.style.color = new Color(0.98f, 0.95f, 0.86f);
            actTitle.style.marginBottom = 1;

            var actSub = new Label(actDelta);
            actSub.pickingMode = PickingMode.Ignore;
            actSub.style.fontSize = 10f;
            actSub.style.color = row.Mode == ShopModeTab.Sell
                ? new Color(0.62f, 0.98f, 0.74f)
                : new Color(0.94f, 0.88f, 0.72f);

            actionBtn.Add(actTitle);
            actionBtn.Add(actSub);

            actionBtn.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                _selectedRowKey = rowKey;
                ExecuteRowAction(row, currentQty);
            });

            controlsCol.Add(actionBtn);
            card.Add(controlsCol);

            // Hover alimenta o Inspetor da direita sem flash neon agressivo; clique seleciona o card
            card.RegisterCallback<MouseEnterEvent>(_ => RefreshInspector(row));
            card.RegisterCallback<MouseLeaveEvent>(_ => RefreshInspector(_inspectedRow));
            card.RegisterCallback<ClickEvent>(_ =>
            {
                if (!string.Equals(_selectedRowKey, rowKey, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedRowKey = rowKey;
                    _inspectedRow = row;
                    RebuildItemList();
                    RefreshInspector(row);
                }
            });

            return card;
        }

        private string BuildPriceSublabel(UniversalShopRowModel row, NpcMerchantShop shop)
        {
            if (row.Mode == ShopModeTab.Sell)
                return "(Venda 25%)";
            if (row.Mode == ShopModeTab.BuyBack)
                return "(+5% Taxa Buy Back)";

            int affDiscount = shop != null ? shop.AffinityDiscountPercent : 0;
            int affSurcharge = shop != null ? shop.AffinitySurchargePercent : 0;
            if (affSurcharge > 0 && shop != null && shop.BuyMarkupMultiplier <= 1.001f)
                return $"(+{affSurcharge}% Hostil Nv. {shop.AffinityLevel})";
            if (row.HasPriceMarkup)
                return $"(+{row.MarkupOrDiscountPercent}% {_theme.MarkupReasonText})";
            if (row.HasPriceDiscount)
                return $"(-{Math.Abs(row.MarkupOrDiscountPercent)}% Afinidade Nv. {shop?.AffinityLevel ?? 2})";
            if (shop != null && shop.BuyMarkupMultiplier <= 1.001f)
                return $"({_theme.ZeroMarkupReasonText})";
            if (affDiscount > 0)
                return $"(-{affDiscount}% Afinidade)";
            return "(Preço Base)";
        }

        // =========================================================================
        // 4. EXECUÇÃO DAS TRANSAÇÕES (COMPRAR / VENDER / BUY BACK / SUCATA)
        // =========================================================================
        private void ExecuteRowAction(UniversalShopRowModel row, int quantity)
        {
            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            if (session == null || shop == null || row == null) return;

            bool ok = false;
            string msg = string.Empty;

            if (row.Mode == ShopModeTab.Buy)
            {
                if (ReferenceEquals(shop, session.KoorDwarfMerchant))
                {
                    var res = session.TryBuyFromKoorDwarf(row.ItemId, quantity);
                    ok = res.Ok;
                    msg = res.Message;
                }
                else
                {
                    ok = shop.TryBuyItem(session.Inventory, row.ItemId, quantity, out _, out msg);
                }
            }
            else if (row.Mode == ShopModeTab.Sell)
            {
                if (ReferenceEquals(shop, session.KoorDwarfMerchant))
                {
                    var res = session.TrySellToKoorDwarf(row.ItemId, quantity);
                    ok = res.Ok;
                    msg = res.Message;
                }
                else
                {
                    ok = shop.TrySellItem(session.Inventory, row.ItemId, quantity, out _, out msg);
                }
            }
            else if (row.Mode == ShopModeTab.BuyBack)
            {
                if (ReferenceEquals(shop, session.KoorDwarfMerchant))
                {
                    var res = session.TryBuybackFromKoorDwarf(row.BuybackIndex, quantity);
                    ok = res.Ok;
                    msg = res.Message;
                }
                else
                {
                    ok = shop.TryBuybackItem(session.Inventory, row.BuybackIndex, quantity, out _, out msg);
                }
            }

            if (ok)
            {
                _currentQuote = row.Mode == ShopModeTab.Sell
                    ? PickQuote(_theme.SellQuotes, "\"Negócio fechado!\"")
                    : PickQuote(_theme.BuyQuotes, "\"Excelente escolha, viajante!\"");
                _onTradeCompleted?.Invoke();
            }
            else
            {
                _currentQuote = !string.IsNullOrEmpty(msg)
                    ? $"\"{msg}\""
                    : PickQuote(_theme.ErrorQuotes, "\"Sem negócio por enquanto.\"");
            }

            _onStatusToast?.Invoke(msg, ok);
            RefreshAll();
        }

        private void OnSellAllJunkClicked()
        {
            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            if (session == null || shop == null) return;

            bool ok = UniversalShopLogic.TrySellAllJunk(shop, session.Inventory, out int count, out int earned, out string msg);
            if (ok)
            {
                _currentQuote = $"\"Recolhi {count}x peças de sucata por +{earned:N0} Soberanos!\"";
                _onTradeCompleted?.Invoke();
            }
            else
            {
                _currentQuote = $"\"{msg}\"";
            }

            _onStatusToast?.Invoke(msg, ok);
            RefreshAll();
        }

        // =========================================================================
        // 5. COLUNA DIREITA — RETRATO CIRCULAR FLOW, SALDO, AFINIDADE & INSPETOR
        // =========================================================================
        private VisualElement BuildOrnateCircularPortrait()
        {
            const float outerSize = 146f;
            const float innerSize = 100f;

            var container = new VisualElement();
            container.style.width = outerSize;
            container.style.height = outerSize;
            container.style.alignItems = Align.Center;
            container.style.justifyContent = Justify.Center;
            container.style.position = Position.Relative;

            // Retrato circular mascarado atrás do anel vazado
            var mask = new VisualElement { pickingMode = PickingMode.Ignore };
            mask.style.width = innerSize;
            mask.style.height = innerSize;
            mask.style.overflow = Overflow.Hidden;
            mask.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
            SetRadius(mask, innerSize * 0.5f);

            var portraitTex = LoadTex(_theme.VendorPortraitResourcePath)
                              ?? LoadTex("Textures/UI/panels/npc_dwarf_blacksmith_portrait")
                              ?? CharacterPortraitView.LoadForCharacter(_theme.FallbackPortraitKey);
            if (portraitTex != null)
            {
                var img = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                mask.Add(img);
            }
            container.Add(mask);

            // Anel ornamental oficial Google Flow (com centro furado!) sobreposto ao retrato
            var ringTex = LoadTex(_theme.PortraitRingResourcePath);
            if (ringTex != null)
            {
                var ringImg = new Image { image = ringTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                StretchFill(ringImg);
                container.Add(ringImg);
            }
            else
            {
                SetBorder(mask, 4f, _theme.AccentGold);
            }

            return container;
        }

        private void RefreshRightSummary()
        {
            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            int gold = session?.Inventory != null ? session.Inventory.Gold : 0;

            if (_quoteLabel != null)
                _quoteLabel.text = _currentQuote;

            if (_goldNumberLabel != null)
                _goldNumberLabel.text = gold.ToString("N0").Replace(',', '.');

            if (_affinityLabel != null && _affinityFillClip != null)
            {
                int lv = shop != null ? shop.AffinityLevel : 1;
                int curDisc = shop != null ? shop.AffinityDiscountPercent : 0;
                int surcharge = shop != null ? shop.AffinitySurchargePercent : 0;
                int nextDisc = shop != null ? shop.NextAffinityDiscountPercent : 5;
                float pct = shop != null ? shop.GetAffinityProgress01() : 0f;

                if (lv < 0)
                {
                    _affinityLabel.text = $"AFINIDADE HOSTIL: Nv. {lv} (+{surcharge}% Mais Caro)";
                    _affinityLabel.style.color = new Color(0.98f, 0.38f, 0.38f);
                    _affinityFillClip.style.width = Length.Percent(0f);
                }
                else if (lv >= NpcMerchantShop.MaxAffinityLevel)
                {
                    _affinityLabel.text = $"AFINIDADE MÁXIMA: Nv. {lv} (-{curDisc}% Desconto)";
                    _affinityLabel.style.color = _theme.AccentGold;
                    _affinityFillClip.style.width = Length.Percent(100f);
                }
                else
                {
                    _affinityLabel.text = $"AFINIDADE: Nv. {lv} — (+{nextDisc}% Desconto no Nv. {lv + 1})";
                    _affinityLabel.style.color = new Color(0.82f, 0.87f, 0.94f);
                    _affinityFillClip.style.width = Length.Percent(pct > 0.001f ? Mathf.Clamp(pct * 100f, 6f, 100f) : 0f);
                }
            }
        }

        private void RefreshFooter()
        {
            var inv = _sessionProvider?.Invoke()?.Inventory;
            UniversalShopLogic.ComputeBackpackCellUsage(inv, out int used, out int total);
            if (_backpackLabel != null)
                _backpackLabel.text = $"Mochila: {used}/{total}";

            if (_sellJunkLabel != null && _sellJunkBtn != null)
            {
                int junkQty = UniversalShopLogic.CountQuickSellJunkItems(inv, out int estGold);
                _sellJunkLabel.text = junkQty > 0
                    ? $"⚙ VENDER SUCATA ({junkQty} · +{estGold:N0})"
                    : "⚙ VENDER SUCATA";
                _sellJunkBtn.style.opacity = junkQty > 0 ? 1f : 0.78f;
            }
        }

        private void RefreshInspector(UniversalShopRowModel row)
        {
            if (_inspectorContent == null) return;
            _inspectorContent.Clear();

            if (row == null)
            {
                var hint = new Label("Passe o mouse ou clique em um item para inspecionar detalhes, atributos, peso e efeitos.");
                hint.style.fontSize = 12.5f;
                hint.style.color = new Color(0.66f, 0.70f, 0.74f);
                hint.style.whiteSpace = WhiteSpace.Normal;
                _inspectorContent.Add(hint);
                return;
            }

            var topSection = new VisualElement();
            topSection.style.flexDirection = FlexDirection.Column;
            topSection.style.flexGrow = 1;

            // 1. Cabeçalho: Ícone 76×76 com borda certinha na cor da raridade + Nome + Raridade + Peso/Categoria
            var headRow = new VisualElement();
            headRow.style.flexDirection = FlexDirection.Row;
            headRow.style.alignItems = Align.Center;
            headRow.style.marginBottom = 10;

            var icon = BuildShopItemIconElement(row.ItemId, row.Rarity, 74f, hasBuiltInSlotFrame: false, highlightCyan: false);
            icon.style.marginRight = 12;
            headRow.Add(icon);

            var titleCol = new VisualElement();
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var nameLbl = new Label(row.DisplayName);
            nameLbl.style.fontSize = 15.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = new Color(0.97f, 0.94f, 0.87f);
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            titleCol.Add(nameLbl);

            var badgeRow = new VisualElement();
            badgeRow.style.flexDirection = FlexDirection.Row;
            badgeRow.style.alignItems = Align.Center;
            badgeRow.style.flexWrap = Wrap.Wrap;
            badgeRow.style.marginTop = 4;

            var rarityBadge = new Label(UniversalShopLogic.FormatRarityLabel(row.Rarity));
            rarityBadge.style.fontSize = 10.5f;
            rarityBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            rarityBadge.style.color = GetRarityColor(row.Rarity);
            rarityBadge.style.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.95f);
            rarityBadge.style.paddingLeft = 7; rarityBadge.style.paddingRight = 7;
            rarityBadge.style.paddingTop = 2; rarityBadge.style.paddingBottom = 2;
            SetBorder(rarityBadge, 1f, GetRarityBorderColor(row.Rarity));
            SetRadius(rarityBadge, 4f);
            rarityBadge.style.marginRight = 6;
            badgeRow.Add(rarityBadge);

            var def = row.Definition;
            if (def != null)
            {
                var weightLbl = new Label($"Peso {def.Weight:0.0}kg");
                weightLbl.style.fontSize = 10.5f;
                weightLbl.style.color = new Color(0.72f, 0.76f, 0.82f);
                badgeRow.Add(weightLbl);
            }
            titleCol.Add(badgeRow);
            headRow.Add(titleCol);
            topSection.Add(headRow);

            // 2. Cartão dedicado de Atributos & Efeitos (preenche o corpo do inspetor com leitura AAA!)
            string effectHeadline = BuildItemEffectSummary(def);
            if (!string.IsNullOrEmpty(effectHeadline))
            {
                var statsCard = new VisualElement();
                statsCard.style.backgroundColor = new Color(0.03f, 0.045f, 0.07f, 0.94f);
                statsCard.style.paddingLeft = 10; statsCard.style.paddingRight = 10;
                statsCard.style.paddingTop = 8; statsCard.style.paddingBottom = 8;
                statsCard.style.marginBottom = 10;
                SetBorder(statsCard, 1.2f, new Color(0.32f, 0.62f, 0.72f, 0.55f));
                SetRadius(statsCard, 5f);

                var statsTitle = new Label("ATRIBUTOS & EFEITOS");
                statsTitle.style.fontSize = 10f;
                statsTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                statsTitle.style.color = _theme.AccentGold;
                statsTitle.style.marginBottom = 4;
                statsCard.Add(statsTitle);

                var effLbl = new Label(effectHeadline);
                effLbl.style.fontSize = 12.5f;
                effLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                effLbl.style.color = new Color(0.90f, 0.96f, 1.0f);
                effLbl.style.whiteSpace = WhiteSpace.Normal;
                statsCard.Add(effLbl);
                topSection.Add(statsCard);
            }

            // 3. Bloco de Descrição Completa (ocupa confortavelmente o restante do espaço)
            if (!string.IsNullOrEmpty(row.Description))
            {
                var descLbl = new Label(row.Description);
                descLbl.style.fontSize = 12f;
                descLbl.style.color = new Color(0.80f, 0.82f, 0.85f);
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.marginBottom = 10;
                topSection.Add(descLbl);
            }

            _inspectorContent.Add(topSection);

            // 4. Rodapé fixo do Inspetor (Valor Base · Preço Atual · Na Mochila — zero espaço vazio!)
            var inv = _sessionProvider?.Invoke()?.Inventory;
            int ownedQty = inv != null ? inv.GetCount(row.ItemId) : 0;

            var bottomStrip = new VisualElement();
            bottomStrip.style.flexShrink = 0;
            bottomStrip.style.flexDirection = FlexDirection.Row;
            bottomStrip.style.justifyContent = Justify.SpaceBetween;
            bottomStrip.style.alignItems = Align.Center;
            bottomStrip.style.paddingTop = 8;
            bottomStrip.style.marginTop = 6;
            bottomStrip.style.borderTopWidth = 1;
            bottomStrip.style.borderTopColor = new Color(0.62f, 0.50f, 0.30f, 0.48f);

            bottomStrip.Add(BuildInspectorStatChip("VALOR BASE", $"{row.NormalBasePrice:N0} Sob.", new Color(0.84f, 0.80f, 0.72f)));
            bottomStrip.Add(BuildInspectorStatChip("PREÇO ATUAL", $"{row.EffectiveUnitPrice:N0} Sob.", _theme.AccentGold));
            bottomStrip.Add(BuildInspectorStatChip("NA MOCHILA", $"×{ownedQty}", new Color(0.45f, 0.92f, 1.0f)));
            _inspectorContent.Add(bottomStrip);
        }

        private static VisualElement BuildInspectorStatChip(string label, string value, Color valueColor)
        {
            var col = new VisualElement();
            col.style.flexDirection = FlexDirection.Column;
            col.style.alignItems = Align.Center;
            var k = new Label(label);
            k.style.fontSize = 9.5f;
            k.style.color = new Color(0.62f, 0.65f, 0.70f);
            var v = new Label(value);
            v.style.fontSize = 12f;
            v.style.unityFontStyleAndWeight = FontStyle.Bold;
            v.style.color = valueColor;
            col.Add(k);
            col.Add(v);
            return col;
        }

        private static string BuildItemEffectSummary(ItemDefinition def)
        {
            if (def == null) return string.Empty;
            var parts = new List<string>();
            if (def.HealHp > 0) parts.Add($"Recupera {def.HealHp} PV instantaneamente.");
            if (def.RestoreMp > 0) parts.Add($"Restaura {def.RestoreMp} PM.");
            if (def.CtBoost > 0.01f)
            {
                int ctPct = def.CtBoost > 1f ? Mathf.RoundToInt(def.CtBoost) : Mathf.RoundToInt(def.CtBoost * 100f);
                parts.Add($"Acelera Turno (+{ctPct}% CT).");
            }
            if (def.BonusAtk != 0) parts.Add($"ATQ +{def.BonusAtk}");
            if (def.BonusMag != 0) parts.Add($"MAG +{def.BonusMag}");
            if (def.BonusDef != 0) parts.Add($"DEF +{def.BonusDef}");
            if (def.BonusMDef != 0) parts.Add($"DEFM +{def.BonusMDef}");
            if (def.GemSlots > 0) parts.Add($"{def.GemSlots} Slot(s) de Gema");
            if (!string.IsNullOrEmpty(def.SpecialEffect)) parts.Add(def.SpecialEffect);
            return string.Join(" · ", parts);
        }

        // =========================================================================
        // 6. HELPERS DE UI, CACHE DE TEXTURAS & ÍCONES AAA DA LOJA
        // =========================================================================
        private VisualElement BuildShopItemIconElement(
            string itemId,
            EquipmentRarityTier rarity,
            float size,
            bool hasBuiltInSlotFrame,
            bool highlightCyan = false)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.width = size;
            box.style.height = size;
            box.style.flexShrink = 0;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = Color.black;
            box.style.overflow = Overflow.Hidden;
            box.style.paddingLeft = 4;
            box.style.paddingRight = 4;
            box.style.paddingTop = 4;
            box.style.paddingBottom = 4;
            SetRadius(box, 6f);
            if (!hasBuiltInSlotFrame)
                SetBorder(box, highlightCyan ? 2.2f : 1.8f, highlightCyan ? _theme.AccentCyan : GetRarityBorderColor(rarity));

            var tex = ResolveShopItemTexture(itemId);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                img.style.backgroundColor = Color.black;
                box.Add(img);
            }
            return box;
        }

        private static Texture2D ResolveShopItemTexture(string itemId)
        {
            return SplitCharacterModalPanel.ResolveItemIconTexture(itemId);
        }

        private VisualElement BuildStrikethroughPriceLabel(string text, bool redSlash)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.style.position = Position.Relative;
            wrap.style.justifyContent = Justify.Center;

            var lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = 13.5f;
            lbl.style.color = new Color(0.76f, 0.72f, 0.65f);
            wrap.Add(lbl);

            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = -2; line.style.right = -2;
            line.style.top = 0; line.style.bottom = 0;
            line.generateVisualContent += ctx =>
            {
                var r = line.contentRect;
                if (r.width <= 2f || r.height <= 2f) return;
                var p = ctx.painter2D;
                p.strokeColor = redSlash ? new Color(0.95f, 0.22f, 0.20f, 0.96f) : new Color(0.75f, 0.75f, 0.75f, 0.8f);
                p.lineWidth = 2.1f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, r.height * 0.60f));
                p.LineTo(new Vector2(r.width, r.height * 0.40f));
                p.Stroke();
            };
            wrap.Add(line);
            return wrap;
        }

        private VisualElement BuildMicroStepperButton(string glyph, Action onClick)
        {
            var b = new VisualElement();
            b.style.width = 24;
            b.style.height = 24;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.position = Position.Relative;
            ApplyStretchedBackdrop(b, _theme.SquareButtonFramePath, new Color(0.11f, 0.12f, 0.15f, 0.95f), _theme.BronzeBorderDark);

            var lbl = new Label(glyph);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = 14;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = new Color(0.94f, 0.90f, 0.80f);
            b.Add(lbl);

            b.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                onClick?.Invoke();
            });
            return b;
        }

        private void ApplyStretchedBackdrop(VisualElement target, string texPath, Color fallbackFill, Color fallbackBorder)
        {
            var tex = LoadTex(texPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(img);
                target.Add(img);
            }
            else
            {
                target.style.backgroundColor = fallbackFill;
                SetBorder(target, 1.4f, fallbackBorder);
                SetRadius(target, 5f);
            }
        }

        private static Texture2D LoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (TextureCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null)
                TextureCache[resourcePath] = loaded;
            return loaded;
        }

        private NpcMerchantShop ResolveShop()
        {
            if (_shopProvider != null)
            {
                var provided = _shopProvider();
                if (provided != null) return provided;
            }
            return _sessionProvider?.Invoke()?.KoorDwarfMerchant;
        }

        private string PickQuote(string[] pool, string fallback)
        {
            if (pool == null || pool.Length == 0) return fallback;
            string line = pool[_quoteCounter % pool.Length];
            _quoteCounter++;
            return string.IsNullOrEmpty(line) ? fallback : line;
        }

        private static string GetRowKey(UniversalShopRowModel row)
        {
            if (row == null) return string.Empty;
            return row.Mode == ShopModeTab.BuyBack
                ? $"bb_{row.BuybackIndex}_{row.ItemId}"
                : $"{(int)row.Mode}_{row.ItemId}";
        }

        private static Color GetRarityColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return new Color(0.42f, 0.78f, 1f);
                case EquipmentRarityTier.Epic: return new Color(0.78f, 0.52f, 1f);
                case EquipmentRarityTier.Legendary: return new Color(1f, 0.78f, 0.30f);
                case EquipmentRarityTier.UltraLegendary: return new Color(1f, 0.46f, 0.34f);
                case EquipmentRarityTier.Unique: return new Color(0.32f, 0.96f, 0.90f);
                default: return new Color(0.78f, 0.76f, 0.72f);
            }
        }

        private static Color GetRarityBorderColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return new Color(0.30f, 0.60f, 0.88f, 0.95f);
                case EquipmentRarityTier.Epic: return new Color(0.64f, 0.34f, 0.84f, 0.95f);
                case EquipmentRarityTier.Legendary: return new Color(0.92f, 0.68f, 0.24f, 0.95f);
                case EquipmentRarityTier.UltraLegendary: return new Color(0.94f, 0.36f, 0.26f, 0.95f);
                case EquipmentRarityTier.Unique: return new Color(0.28f, 0.88f, 0.86f, 0.95f);
                default: return new Color(0.54f, 0.46f, 0.34f, 0.92f);
            }
        }

        private static void StretchFill(VisualElement el)
        {
            el.style.position = Position.Absolute;
            el.style.left = 0; el.style.top = 0; el.style.right = 0; el.style.bottom = 0;
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width; el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width; el.style.borderRightWidth = width;
            el.style.borderTopColor = color; el.style.borderBottomColor = color;
            el.style.borderLeftColor = color; el.style.borderRightColor = color;
        }

        private static void SetRadius(VisualElement el, float radius)
        {
            el.style.borderTopLeftRadius = radius; el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius; el.style.borderBottomRightRadius = radius;
        }
    }
}
