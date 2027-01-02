using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA centralizado de saque do Baú do Tesouro (Comum 1x e Super Baú 3x):
    /// - Estilizado via USS dedicado (<c>Resources/UI/TreasureChestLootModal.uss</c>) em obsidiana/ouro neutro.
    /// - Gerenciado por <see cref="TreasureChestModalState"/> (fila FIFO com deduplicação, Esc/Enter/Espaço e
    ///   clique no scrim com período de carência de 0,40s para evitar fechamento acidental).
    /// - Localizado nos 7 idiomas oficiais via <see cref="TreasureChestModalTextCatalog"/> e
    ///   <see cref="TreasureChestDisplayCatalog"/>, com marcação <see cref="PreLocalizedText.Marker"/>.
    /// - Exibe emblema PNG real, moedas (Soberanos e Pó de Estrela transparente), linhas de itens limpas com
    ///   miniaturas reais e tooltip flutuante de comparação via <see cref="ItemHoverComparisonEngine"/>.
    /// </summary>
    public sealed class TreasureChestLootModalPanel : MonoBehaviour
    {
        public const string UssResourcePath = "UI/TreasureChestLootModal";
        public const string IconCommonChest = "Textures/UI/Missions/icon_missions_vault_chest";
        public const string IconSuperChest = "Textures/UI/Hud/icon_jackpot_collector_emblem";
        public const string IconCloseX = "Textures/UI/Tutorial/btn_tut_close_x_aaa";
        public const string IconCheckOk = "Textures/UI/Tutorial/icon_tut_check_ok";
        public const string IconOverflowWarning = "Textures/UI/Icons/icon_ui_warning_overload";
        public const string IconSovereignCoin = "Textures/UI/panels/icon_sovereign_coin_3d";
        public const string IconStarDust = "Textures/UI/GemSanctuary/icon_stardust";
        public const string IconOurosFallback = CosmicTheme.IconCosmicOurosEmblem;

        public const float CardWidth = 680f;
        public const float ItemIconSize = 72f;
        public const float ResourceIconSize = 30f;
        public const int MaxVisibleRows = 4;
        public const float NarrowViewportWidth = 1000f;
        public const float ShortViewportHeight = 680f;

        private static readonly Color ColorBackdropScrim = new Color(0f, 0f, 0f, 0.52f);
        private static readonly Color ColorTitleDefault = HexColor(0xF5E6BC);
        private static readonly Color ColorTitleSuper = HexColor(0xFFE494);
        private static readonly Color ColorTitleJackpot = HexColor(0xFFF0BC);
        private static readonly Color ColorGoldText = HexColor(0xF8DC88);
        private static readonly Color ColorDustText = HexColor(0x8CEBFF);
        private static readonly Color ColorMutedText = HexColor(0xC2BCB0);
        private static readonly Color ColorSubtleText = HexColor(0x8A8680);
        private static readonly Color ColorEffectText = HexColor(0x9DE6B8);
        private static readonly Color ColorDescText = HexColor(0xC2BEB6);
        private static readonly Color ColorCategoryText = HexColor(0xB4B0A8);
        private static readonly Color ColorOverflowText = HexColor(0xFFCF9C);
        private static readonly Color ColorInkOnGold = HexColor(0x160E02);
        private static readonly Color ColorDeltaUp = HexColor(0x7AE8A8);
        private static readonly Color ColorDeltaDown = HexColor(0xF28B82);
        private static readonly Color ColorDeltaEq = HexColor(0xFFD24A);
        private static readonly Color ColorVerdictEmpty = HexColor(0x4CEBFF);
        private static readonly Color ColorTooltipMeta = HexColor(0xA6A096);

        private readonly TreasureChestModalState _state = new TreasureChestModalState();
        private readonly Dictionary<string, Texture2D> _itemIconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<KeyCode> _heldAckKeys = new HashSet<KeyCode>();

        private UIThemeAndPanelManager _theme;
        private StyleSheet _styleSheet;
        private Func<CombatUnitState> _heroUnitProvider;
        private CombatUnitState _currentHeroUnit;
        private bool _settingsSubscribed;
        private bool _initialized;
        private bool _scrimPointerDown;
        private Vector2 _lastPointerScreenPos;
        private bool _hasLastPointerPos;
        private GameLanguage _lastRenderedLanguage = GameLanguage.BR;
        private bool _hasRenderedResult;

        private VisualElement _panelRoot;
        private VisualElement _modalCard;
        private VisualElement _headerEmblem;
        private Label _kickerPillLabel;
        private Label _bracketPillLabel;
        private Label _sourcePillLabel;
        private Label _titleLabel;
        private Button _closeButton;
        private Label _subtitleLabel;
        private VisualElement _goldChip;
        private Label _sovereignsLabel;
        private VisualElement _dustChip;
        private Label _dustLabel;
        private Label _itemsMetaLabel;
        private Label _queuePillLabel;
        private ScrollView _itemsContainer;
        private VisualElement _overflowBanner;
        private Label _overflowTextLabel;
        private Button _collectButton;
        private Label _collectLabel;
        private Label _footerHintLabel;
        private VisualElement _tooltip;
        private IVisualElementScheduledItem _enterAnimSchedule;

        public VisualElement ModalCard => _modalCard;
        public VisualElement PanelRoot => _panelRoot;
        public TreasureChestOpenResult LastShownResult { get; private set; }
        public bool IsOpen => _theme != null && _theme.ActivePanel == ExclusivePanelId.TreasureChestLootModal;
        /// <summary>Aberto ou ainda fazendo a animação de saída: use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _theme != null && _theme.IsPanelVisibleOrClosing(ExclusivePanelId.TreasureChestLootModal);

        public event Action<TreasureChestOpenResult> OnChestAcknowledged;

        public void Initialize(UIThemeAndPanelManager theme, bool deferBuild = false)
        {
            _theme = theme;
            if (_theme == null) return;
            _theme.EnsureInitialized();
            EnsureSettingsSubscription();
            if (!deferBuild)
            {
                if (_panelRoot == null)
                    EnsurePanelBuilt();
                else
                    _theme.RegisterPanel(ExclusivePanelId.TreasureChestLootModal, _panelRoot);
            }
            _initialized = true;
        }

        public void EnsurePanelBuilt()
        {
            if (_panelRoot != null || _theme == null) return;
            _theme.EnsureInitialized();
            BuildModal();
        }

        public void SetActiveHeroUnitProvider(Func<CombatUnitState> provider)
        {
            _heroUnitProvider = provider;
        }

        public void ShowLoot(TreasureChestOpenResult result)
        {
            ShowLoot(result, _heroUnitProvider?.Invoke());
        }

        public void ShowLoot(TreasureChestOpenResult result, CombatUnitState activeHeroUnit)
        {
            if (result == null) return;
            SyncExternalCloseState();
            if (!result.Ok) return;

            EnsurePanelBuilt();
            if (_panelRoot == null) return;

            bool openImmediately = _state.OpenOrEnqueue(result);
            if (openImmediately)
            {
                _scrimPointerDown = false;
                _heldAckKeys.Clear();
                _currentHeroUnit = activeHeroUnit ?? _heroUnitProvider?.Invoke();
                LastShownResult = result;
                BindResult(result, playEnterAnim: true);
                _theme?.OpenExclusive(ExclusivePanelId.TreasureChestLootModal);
                UpdateResponsiveClasses();
                FocusPanelSafely();
                PlayRevealAudio(result);
            }
            else if (_state.IsOpen && _state.Current != null)
            {
                // Novo baú enfileirado (ou deduplicado): atualiza apenas contador de fila e texto do botão CTA.
                RefreshQueueChrome(GetActiveLanguage());
            }
        }

        public bool TryHandleEscape()
        {
            SyncExternalCloseState();
            if (!_state.IsOpen)
                return false;

            var acknowledged = _state.Current;
            if (!_state.TryHandleEscape(out var next))
                return false;

            HandleAcknowledgeOutcome(acknowledged, next);
            return true;
        }

        public void Close()
        {
            _scrimPointerDown = false;
            _heldAckKeys.Clear();
            CancelEnterAnimation();
            HideTooltip();
            var unacknowledged = _state.IsOpen && _state.Current != null && !_state.Current.IsClaimed
                ? _state.Current
                : null;
            _state.ForceCloseAll();
            ClearTransitionClasses();
            if (_theme != null && _theme.ActivePanel == ExclusivePanelId.TreasureChestLootModal)
                _theme.CloseAll();
            if (unacknowledged != null)
                OnChestAcknowledged?.Invoke(unacknowledged);
        }

        private void OnEnable()
        {
            if (_initialized)
            {
                EnsureSettingsSubscription();
                if (IsOpen && _state.Current != null && (!_hasRenderedResult || _lastRenderedLanguage != GetActiveLanguage()))
                    BindResult(_state.Current, playEnterAnim: false);
            }
        }

        private void OnDisable()
        {
            RemoveSettingsSubscription();
            _scrimPointerDown = false;
            _heldAckKeys.Clear();
            CancelEnterAnimation();
            HideTooltip();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _heldAckKeys.Clear();
                _scrimPointerDown = false;
            }
        }

        private void OnDestroy()
        {
            RemoveSettingsSubscription();
            _scrimPointerDown = false;
            _heldAckKeys.Clear();
            _hasRenderedResult = false;
            CancelEnterAnimation();
            UnregisterRootCallbacks();
            HideTooltip();
            _state.Reset();
            _itemIconCache.Clear();
        }

        private void Update()
        {
            SyncExternalCloseState();
            if (!IsOpen && !_state.IsOpen)
                return;

            _state.Tick(Time.unscaledDeltaTime);
            UpdateResponsiveClasses();
        }

        private void EnsureSettingsSubscription()
        {
            if (_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            _settingsSubscribed = true;
        }

        private void RemoveSettingsSubscription()
        {
            if (!_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            _settingsSubscribed = false;
        }

        private void HandleSettingsChanged()
        {
            if (!IsOpen || _state.Current == null) return;
            HideTooltip();
            BindResult(_state.Current, playEnterAnim: false);
        }

        private void SyncExternalCloseState()
        {
            if (_theme != null && _state.IsOpen && _theme.ActivePanel != ExclusivePanelId.TreasureChestLootModal)
            {
                _scrimPointerDown = false;
                _heldAckKeys.Clear();
                CancelEnterAnimation();
                HideTooltip();
                var unacknowledged = _state.Current != null && !_state.Current.IsClaimed
                    ? _state.Current
                    : null;
                if (unacknowledged != null)
                    unacknowledged.IsClaimed = true;
                _state.Reset();
                if (unacknowledged != null)
                    OnChestAcknowledged?.Invoke(unacknowledged);
            }
        }

        private void BuildModal()
        {
            _styleSheet = Resources.Load<StyleSheet>(UssResourcePath);

            _panelRoot = new VisualElement { name = "TreasureChestLootModal" };
            _panelRoot.AddToClassList("tc-backdrop");
            _panelRoot.pickingMode = PickingMode.Position;
            _panelRoot.focusable = true;

            if (_styleSheet != null)
                _panelRoot.styleSheets.Add(_styleSheet);

            // Valores inline de fallback neutro para garantir contraste/scrim mesmo antes da resolução de USS (ou em EditMode).
            _panelRoot.style.position = Position.Absolute;
            _panelRoot.style.left = 0;
            _panelRoot.style.right = 0;
            _panelRoot.style.top = 0;
            _panelRoot.style.bottom = 0;
            _panelRoot.style.justifyContent = Justify.Center;
            _panelRoot.style.alignItems = Align.Center;
            _panelRoot.style.backgroundColor = ColorBackdropScrim;
            _panelRoot.style.paddingTop = 20;
            _panelRoot.style.paddingBottom = 20;
            _panelRoot.style.paddingLeft = 20;
            _panelRoot.style.paddingRight = 20;

            _modalCard = new VisualElement { name = "TreasureChestCard" };
            _modalCard.AddToClassList("tc-card");
            _modalCard.AddToClassList(CosmicThemeApplier.SkipClass);
            _modalCard.AddToClassList(SolidTextBackdrop.SkipClass);
            _modalCard.pickingMode = PickingMode.Position;
            if (_styleSheet == null)
            {
                _modalCard.style.width = CardWidth;
                _modalCard.style.maxWidth = Length.Percent(92);
                _modalCard.style.maxHeight = Length.Percent(86);
                _modalCard.style.backgroundColor = HexColor(0x060606);
                _modalCard.style.paddingTop = 18;
                _modalCard.style.paddingBottom = 16;
                _modalCard.style.paddingLeft = 22;
                _modalCard.style.paddingRight = 22;
                _modalCard.style.overflow = Overflow.Hidden;
                _modalCard.style.flexDirection = FlexDirection.Column;
                _modalCard.style.alignItems = Align.Stretch;
            }

            // 1. Cabeçalho: Emblema + Kicker/Faixa/Fonte/Título + Botão Fechar (X)
            var header = new VisualElement { name = "ChestHeader" };
            header.AddToClassList("tc-header");
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;

            var emblemWrap = new VisualElement { name = "ChestEmblemWrap", pickingMode = PickingMode.Ignore };
            emblemWrap.AddToClassList("tc-header-emblem-wrap");
            _headerEmblem = new VisualElement { name = "ChestEmblem", pickingMode = PickingMode.Ignore };
            _headerEmblem.AddToClassList("tc-header-emblem");
            _headerEmblem.style.width = 40;
            _headerEmblem.style.height = 40;
            _headerEmblem.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            emblemWrap.Add(_headerEmblem);
            header.Add(emblemWrap);

            var textCol = new VisualElement { name = "ChestHeaderTextCol", pickingMode = PickingMode.Ignore };
            textCol.AddToClassList("tc-header-text-col");
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;

            var kickerRow = new VisualElement { name = "ChestKickerRow", pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("tc-kicker-row");
            kickerRow.style.flexDirection = FlexDirection.Row;
            kickerRow.style.flexWrap = Wrap.Wrap;
            kickerRow.style.alignItems = Align.Center;

            _kickerPillLabel = CreateStyledLabel("ChestKickerPill", "tc-kicker-pill", HexColor(0x8AE8FF), fixedTypo: true);
            _bracketPillLabel = CreateStyledLabel("ChestBracketPill", "tc-bracket-pill", ColorTitleDefault, fixedTypo: true);
            _sourcePillLabel = CreateStyledLabel("ChestSourcePill", "tc-source-pill", ColorMutedText, fixedTypo: true);
            kickerRow.Add(_kickerPillLabel);
            kickerRow.Add(_bracketPillLabel);
            kickerRow.Add(_sourcePillLabel);
            textCol.Add(kickerRow);

            _titleLabel = CreateStyledLabel("ChestTitle", "tc-title", ColorTitleDefault, fixedTypo: true);
            _titleLabel.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(_titleLabel);
            header.Add(textCol);

            _closeButton = new Button(OnCloseButtonClicked) { name = "ChestCloseBtn", text = "", userData = PreLocalizedText.Marker };
            _closeButton.AddToClassList("tc-close-btn");
            _closeButton.AddToClassList(CosmicThemeApplier.SkipClass);
            _closeButton.AddToClassList(SolidTextBackdrop.SkipClass);
            _closeButton.style.color = HexColor(0xE8E2D6);
            var closeIcon = new VisualElement { name = "ChestCloseIcon", pickingMode = PickingMode.Ignore };
            closeIcon.AddToClassList("tc-close-icon");
            if (_styleSheet == null)
            {
                closeIcon.style.width = 24;
                closeIcon.style.height = 24;
            }
            ApplyIconTexture(closeIcon, IconCloseX);
            _closeButton.Add(closeIcon);
            header.Add(_closeButton);
            _modalCard.Add(header);

            // 2. Divisor Ornamental
            var divider = new VisualElement { name = "ChestDivider", pickingMode = PickingMode.Ignore };
            divider.AddToClassList("tc-divider");
            var divLineLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            divLineLeft.AddToClassList("tc-divider-line");
            var divGem = new VisualElement { pickingMode = PickingMode.Ignore };
            divGem.AddToClassList("tc-divider-gem");
            var divLineRight = new VisualElement { pickingMode = PickingMode.Ignore };
            divLineRight.AddToClassList("tc-divider-line");
            divider.Add(divLineLeft);
            divider.Add(divGem);
            divider.Add(divLineRight);
            _modalCard.Add(divider);

            // 3. Subtítulo
            _subtitleLabel = CreateStyledLabel("ChestSubtitle", "tc-subtitle", ColorMutedText, fixedTypo: true);
            _subtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _modalCard.Add(_subtitleLabel);

            // 4. Linha de Moedas (Soberanos + Pó de Estrela transparente)
            var currencyRow = new VisualElement { name = "ChestCurrencies" };
            currencyRow.AddToClassList("tc-currencies");
            currencyRow.style.flexDirection = FlexDirection.Row;
            currencyRow.style.flexWrap = Wrap.Wrap;
            currencyRow.style.justifyContent = Justify.Center;
            currencyRow.style.alignItems = Align.Center;

            _goldChip = BuildCurrencyChip(IconSovereignCoin, "tc-currency-chip--gold", ColorGoldText, out _sovereignsLabel);
            _dustChip = BuildCurrencyChip(IconStarDust, "tc-currency-chip--dust", ColorDustText, out _dustLabel);
            currencyRow.Add(_goldChip);
            currencyRow.Add(_dustChip);
            _modalCard.Add(currencyRow);

            // 5. Meta-linha (contagem de itens + indicador de fila)
            var metaRow = new VisualElement { name = "ChestItemsMetaRow", pickingMode = PickingMode.Ignore };
            metaRow.AddToClassList("tc-items-meta-row");
            _itemsMetaLabel = CreateStyledLabel("ChestItemsMetaLabel", "tc-items-meta-label", ColorMutedText, fixedTypo: true);
            _queuePillLabel = CreateStyledLabel("ChestQueuePill", "tc-queue-pill", HexColor(0xF5D982), fixedTypo: true);
            _queuePillLabel.style.display = DisplayStyle.None;
            metaRow.Add(_itemsMetaLabel);
            metaRow.Add(_queuePillLabel);
            _modalCard.Add(metaRow);

            // 6. Lista de Itens com recorte estrito no viewport
            _itemsContainer = new ScrollView(ScrollViewMode.Vertical) { name = "ChestItems" };
            _itemsContainer.AddToClassList("tc-items-scroll");
            _itemsContainer.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _itemsContainer.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _itemsContainer.style.overflow = Overflow.Hidden;
            _itemsContainer.contentViewport.style.overflow = Overflow.Hidden;
            _itemsContainer.contentContainer.AddToClassList("tc-items-list");
            _modalCard.Add(_itemsContainer);

            // 7. Banner de Excedente (visível somente quando result.HasOverflow)
            _overflowBanner = new VisualElement { name = "ChestOverflowBanner" };
            _overflowBanner.AddToClassList("tc-overflow-banner");
            _overflowBanner.style.display = DisplayStyle.None;
            var overflowIcon = new VisualElement { name = "ChestOverflowIcon", pickingMode = PickingMode.Ignore };
            overflowIcon.AddToClassList("tc-overflow-icon");
            overflowIcon.style.width = 20;
            overflowIcon.style.height = 20;
            ApplyIconTexture(overflowIcon, IconOverflowWarning);
            _overflowTextLabel = CreateStyledLabel("ChestOverflowText", "tc-overflow-text", ColorOverflowText, fixedTypo: true);
            _overflowTextLabel.style.whiteSpace = WhiteSpace.Normal;
            _overflowBanner.Add(overflowIcon);
            _overflowBanner.Add(_overflowTextLabel);
            _modalCard.Add(_overflowBanner);

            // 8. Rodapé com CTA dourado e dica de atalhos
            var footer = new VisualElement { name = "ChestFooter" };
            footer.AddToClassList("tc-footer");

            _collectButton = new Button(OnCollectButtonClicked) { name = "ChestCollect", text = "" };
            _collectButton.AddToClassList("tc-collect-btn");
            _collectButton.AddToClassList(CosmicThemeApplier.SkipClass);
            _collectButton.AddToClassList(SolidTextBackdrop.SkipClass);
            _collectButton.style.color = ColorInkOnGold;

            var collectIcon = new VisualElement { name = "ChestCollectIcon", pickingMode = PickingMode.Ignore };
            collectIcon.AddToClassList("tc-collect-icon");
            collectIcon.style.width = 18;
            collectIcon.style.height = 18;
            ApplyIconTexture(collectIcon, IconCheckOk);
            _collectButton.Add(collectIcon);

            _collectLabel = new Label(TreasureChestModalTextCatalog.CollectCta(GetActiveLanguage()))
            {
                name = "BtnLabel",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _collectLabel.AddToClassList("tc-collect-label");
            _collectLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            _collectLabel.style.color = ColorInkOnGold;
            _collectButton.Add(_collectLabel);
            footer.Add(_collectButton);

            _footerHintLabel = CreateStyledLabel("ChestFooterHint", "tc-footer-hint", ColorSubtleText, fixedTypo: true);
            footer.Add(_footerHintLabel);
            _modalCard.Add(footer);

            _panelRoot.Add(_modalCard);

            // 9. Tooltip flutuante fora do ScrollView (sem recorte e sem bloquear cliques)
            _tooltip = new VisualElement { name = "ChestItemTooltip", pickingMode = PickingMode.Ignore };
            _tooltip.AddToClassList("tc-tooltip");
            _tooltip.AddToClassList(CosmicThemeApplier.SkipClass);
            _tooltip.AddToClassList(SolidTextBackdrop.SkipClass);
            _tooltip.style.display = DisplayStyle.None;
            _panelRoot.Add(_tooltip);

            RegisterRootCallbacks();
            _theme.RegisterPanel(ExclusivePanelId.TreasureChestLootModal, _panelRoot);
        }

        private VisualElement BuildCurrencyChip(string iconPath, string variantClass, Color valueColor, out Label valueLabel)
        {
            var chip = new VisualElement { name = "ResChip", userData = PreLocalizedText.Marker };
            chip.AddToClassList("tc-currency-chip");
            chip.AddToClassList(variantClass);
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;

            var icon = new VisualElement { name = "ResIcon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("tc-res-icon");
            icon.style.width = ResourceIconSize;
            icon.style.height = ResourceIconSize;
            icon.style.flexShrink = 0;
            icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            ApplyIconTexture(icon, iconPath);
            chip.Add(icon);

            valueLabel = CreateStyledLabel(null, "tc-currency-value", valueColor, fixedTypo: true);
            chip.Add(valueLabel);
            return chip;
        }

        private void BindResult(TreasureChestOpenResult result, bool playEnterAnim)
        {
            if (result == null || _panelRoot == null) return;

            HideTooltip();

            GameLanguage lang = GetActiveLanguage();
            _lastRenderedLanguage = lang;
            _hasRenderedResult = true;
            bool isSuper = result.IsSuperChest;
            bool isJackpot = result.IsJackpot;
            Color bracketCol = GetBracketColor(result.RolledBracket);
            ChestSourcePresentation headerPres = TreasureChestDisplayCatalog.FormatChestHeader(result, lang);
            List<RolledDropResult> validOverflowItems = CollectNonNullOverflowItems(result.OverflowItems);
            bool hasOverflow = validOverflowItems.Count > 0;

            _modalCard.EnableInClassList("tc-card--super", isSuper);
            _modalCard.EnableInClassList("tc-card--jackpot", isJackpot);

            // Emblema PNG real (baú comum ou emblema dourado do Super Baú)
            ApplyIconTexture(_headerEmblem, isSuper ? IconSuperChest : IconCommonChest);

            // Kicker, faixa + chance e origem
            SetPreLocalizedText(_kickerPillLabel, isSuper
                ? TreasureChestModalTextCatalog.SuperChestTag(lang)
                : TreasureChestModalTextCatalog.CommonChestTag(lang));
            _kickerPillLabel.EnableInClassList("tc-kicker-pill--super", isSuper);
            _kickerPillLabel.EnableInClassList("tc-kicker-pill--jackpot", isJackpot);
            _kickerPillLabel.style.color = isJackpot ? HexColor(0xFFF0B8) : (isSuper ? HexColor(0xFFE38A) : HexColor(0x8AE8FF));

            double chancePct = result.BracketChancePercent > 0.0
                ? result.BracketChancePercent
                : TreasureChestCatalog.GetBracketChancePercent(result.RolledBracket, result.ChestKind);
            string bracketText = TreasureChestModalTextCatalog.BracketLabel(result.RolledBracket, isSuper, lang);
            string chanceText = TreasureChestModalTextCatalog.ChanceChip(lang, chancePct, isSuper);
            SetPreLocalizedText(_bracketPillLabel, string.IsNullOrEmpty(chanceText)
                ? bracketText
                : $"{bracketText} · {chanceText}");
            _bracketPillLabel.style.color = Color.Lerp(bracketCol, Color.white, 0.24f);
            SetUniformBorderColor(_bracketPillLabel, CosmicTheme.WithAlpha(bracketCol, 0.62f));

            if (!string.IsNullOrWhiteSpace(headerPres.SourceTag))
            {
                SetPreLocalizedText(_sourcePillLabel, headerPres.SourceTag);
                _sourcePillLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                _sourcePillLabel.style.display = DisplayStyle.None;
            }

            SetPreLocalizedText(_titleLabel, headerPres.Title);
            _titleLabel.style.color = isJackpot ? ColorTitleJackpot : (isSuper ? ColorTitleSuper : ColorTitleDefault);

            _closeButton.tooltip = TreasureChestModalTextCatalog.CloseTooltip(lang);

            // Subtítulo contextual
            string subtitle = hasOverflow
                ? TreasureChestModalTextCatalog.SubtitleOverflow(lang, validOverflowItems.Count)
                : (isSuper
                    ? TreasureChestModalTextCatalog.SubtitleSuper(lang)
                    : TreasureChestModalTextCatalog.SubtitleCommon(lang));
            SetPreLocalizedText(_subtitleLabel, subtitle);
            _subtitleLabel.style.color = hasOverflow ? ColorOverflowText : ColorMutedText;

            // Moedas
            string sobName = TreasureChestModalTextCatalog.CurrencySobName(lang);
            string dustName = TreasureChestModalTextCatalog.CurrencyDustName(lang);
            string goldFmt = TreasureChestDisplayCatalog.FormatInteger(Math.Max(0, result.GoldEarned), lang);
            string dustFmt = TreasureChestDisplayCatalog.FormatInteger(Math.Max(0, result.CrystalDustEarned), lang);
            SetPreLocalizedText(_sovereignsLabel, $"+{goldFmt} {sobName}");
            SetPreLocalizedText(_dustLabel, $"+{dustFmt} {dustName}");
            _goldChip.tooltip = sobName;
            _dustChip.tooltip = dustName;

            // Meta-linha + lista de itens
            int itemCount = result.DroppedItems != null ? result.DroppedItems.Count : 0;
            SetPreLocalizedText(_itemsMetaLabel, TreasureChestModalTextCatalog.ItemsCountLabel(lang, itemCount));
            RebuildItemCards(result.DroppedItems, lang);

            // Banner de excedente (mochila cheia)
            if (hasOverflow)
            {
                _overflowBanner.style.display = DisplayStyle.Flex;
                string title = TreasureChestModalTextCatalog.OverflowWarningTitle(lang, validOverflowItems.Count);
                string body = TreasureChestModalTextCatalog.OverflowWarningBody(lang);
                string names = BuildOverflowNamesList(validOverflowItems, lang);
                string full = string.IsNullOrEmpty(names) ? $"{title}\n{body}" : $"{title}\n{body} ({names})";
                SetPreLocalizedText(_overflowTextLabel, full);
            }
            else
            {
                _overflowBanner.style.display = DisplayStyle.None;
            }

            RefreshQueueChrome(lang);

            string hint = hasOverflow
                ? TreasureChestModalTextCatalog.FooterHintKeys(lang)
                : $"{TreasureChestModalTextCatalog.FooterHintSentToBag(lang)} · {TreasureChestModalTextCatalog.FooterHintKeys(lang)}";
            SetPreLocalizedText(_footerHintLabel, hint);

            if (playEnterAnim)
                PlayEnterAnimation();
        }

        private void RefreshQueueChrome(GameLanguage lang)
        {
            if (_queuePillLabel != null)
            {
                if (_state.HasQueuedNext)
                {
                    SetPreLocalizedText(_queuePillLabel, TreasureChestModalTextCatalog.QueuedCountLabel(lang, _state.QueuedCount));
                    _queuePillLabel.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _queuePillLabel.style.display = DisplayStyle.None;
                }
            }

            if (_collectLabel != null)
            {
                string cta = _state.HasQueuedNext
                    ? TreasureChestModalTextCatalog.CollectAndNextCta(lang, _state.QueuedCount)
                    : TreasureChestModalTextCatalog.CollectCta(lang);
                SetPreLocalizedText(_collectLabel, cta);
                _collectLabel.style.color = ColorInkOnGold;
            }
        }

        private void RebuildItemCards(List<RolledDropResult> drops, GameLanguage lang)
        {
            if (_itemsContainer == null) return;
            _itemsContainer.Clear();
            _itemsContainer.scrollOffset = Vector2.zero;
            _itemsContainer.style.display = DisplayStyle.Flex;
            _itemsContainer.style.overflow = Overflow.Hidden;
            _itemsContainer.contentViewport.style.overflow = Overflow.Hidden;
            _itemsContainer.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _itemsContainer.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            if (drops == null || drops.Count == 0)
            {
                var emptyLbl = CreateStyledLabel("ChestEmptyLabel", "tc-empty-label", ColorSubtleText, fixedTypo: true);
                SetPreLocalizedText(emptyLbl, TreasureChestModalTextCatalog.EmptyChestMessage(lang));
                _itemsContainer.Add(emptyLbl);
                return;
            }

            var compareHero = _currentHeroUnit ?? _heroUnitProvider?.Invoke();
            for (int i = 0; i < drops.Count; i++)
            {
                var drop = drops[i];
                if (drop == null) continue;

                var def = ResolveCatalogItem(drop.ItemId);
                string rawName = def != null && HistoricalItemRules.IsPet(def)
                    ? PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang)
                    : (def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (drop.ItemId ?? string.Empty));
                if (string.IsNullOrWhiteSpace(rawName))
                    rawName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (drop.ItemId ?? string.Empty);
                string cleanName = TreasureChestDisplayCatalog.CleanItemDisplayName(rawName, def);
                ResolveItemDescriptionAndEffect(drop.ItemId, def, lang, out string cleanDesc, out string cleanEffect);

                bool isHistorical = def != null && def.IsHistorical;
                bool isBoss = !isHistorical && (drop.RarityTier == EquipmentRarityTier.BossUnique || (def != null && BossUniqueItemRules.IsBossExclusive(def)));
                EquipmentRarityTier effectiveTier = isBoss ? EquipmentRarityTier.BossUnique : drop.RarityTier;
                Color rarityCol = ResolveItemRarityColor(def, effectiveTier);
                int tierNum = ResolveDisplayTierNumber(def, effectiveTier);
                string rarityName = TreasureChestModalTextCatalog.RarityName(effectiveTier, lang);
                string tierPillText = isHistorical
                    ? HistoricalItemRules.TierLabel(lang)
                    : TreasureChestModalTextCatalog.TierLabel(tierNum, rarityName, lang);
                string catKey = TreasureChestDisplayCatalog.FormatCategoryKey(def);
                string catText = TreasureChestModalTextCatalog.CategoryLabel(catKey, lang);

                var card = new VisualElement { name = "ChestItemRow" };
                card.AddToClassList("tc-item-card");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.borderLeftColor = rarityCol;

                // Slot de 72x72 com arte real, selo de comparação 3-tipos e badge de quantidade no canto
                var slot = new VisualElement { name = "CosmicItemSlot", pickingMode = PickingMode.Ignore };
                slot.AddToClassList("tc-item-slot");
                slot.style.position = Position.Relative;
                slot.style.width = ItemIconSize;
                slot.style.height = ItemIconSize;
                slot.style.flexShrink = 0;
                slot.style.justifyContent = Justify.Center;
                slot.style.alignItems = Align.Center;
                SetUniformBorderColor(slot, CosmicTheme.WithAlpha(rarityCol, 0.78f));

                var art = new VisualElement { name = "SlotIcon", pickingMode = PickingMode.Ignore };
                art.AddToClassList("tc-item-art");
                art.style.width = 62;
                art.style.height = 62;
                art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                var tex = LoadItemThumbnail(def, drop.ItemId);
                if (tex != null)
                    art.style.backgroundImage = new StyleBackground(tex);
                slot.Add(art);

                if (def != null && compareHero != null)
                {
                    var compType = ItemHoverComparisonEngine.ResolveInventoryComparisonType(def, compareHero);
                    if (compType != ItemComparisonType.None)
                        AttachComparisonBadge(slot, compType, lang);
                }

                if (drop.Quantity > 1)
                {
                    var qtyLbl = CreateStyledLabel("ChestItemQty", "tc-qty-badge", ColorTitleDefault, fixedTypo: true);
                    qtyLbl.pickingMode = PickingMode.Ignore;
                    SetPreLocalizedText(qtyLbl, "x" + TreasureChestDisplayCatalog.FormatInteger(drop.Quantity, lang));
                    slot.Add(qtyLbl);
                }
                card.Add(slot);

                // Coluna textual limpa (sem overflow, sem colchetes, sem badge duplicada)
                var infoCol = new VisualElement { pickingMode = PickingMode.Ignore };
                infoCol.AddToClassList("tc-item-info");
                infoCol.style.flexGrow = 1;
                infoCol.style.flexShrink = 1;
                infoCol.style.minWidth = 0;

                var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
                topLine.AddToClassList("tc-item-top");
                topLine.style.flexDirection = FlexDirection.Row;
                topLine.style.flexWrap = Wrap.Wrap;
                topLine.style.alignItems = Align.Center;

                var nameLbl = CreateStyledLabel("ChestItemName", "tc-item-name", Color.Lerp(rarityCol, Color.white, 0.28f), fixedTypo: true);
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                SetPreLocalizedText(nameLbl, cleanName);
                topLine.Add(nameLbl);

                var tierPill = CreateStyledLabel("ChestItemTier", "tc-tier-pill", Color.Lerp(rarityCol, Color.white, 0.20f), fixedTypo: true);
                SetUniformBorderColor(tierPill, CosmicTheme.WithAlpha(rarityCol, isHistorical ? 0.72f : 0.60f));
                SetPreLocalizedText(tierPill, tierPillText);
                topLine.Add(tierPill);

                if (!string.IsNullOrWhiteSpace(catText))
                {
                    var catPill = CreateStyledLabel("ChestItemCat", "tc-cat-pill", ColorCategoryText, fixedTypo: true);
                    SetPreLocalizedText(catPill, catText);
                    topLine.Add(catPill);
                }
                if (HistoricalItemRules.IsPet(def))
                {
                    var petZeroChip = CreateStyledLabel("ChestItemPetZeroSpace", "tc-cat-pill", ColorDustText, fixedTypo: true);
                    petZeroChip.style.marginLeft = 5f;
                    SetUniformBorderColor(petZeroChip, CosmicTheme.WithAlpha(ColorDustText, 0.55f));
                    SetPreLocalizedText(petZeroChip, PetsTabLocalization.GetZeroWeightSpaceBadge(lang));
                    if (lang != GameLanguage.BR)
                        petZeroChip.userData = PreLocalizedText.Marker;
                    topLine.Add(petZeroChip);
                }
                infoCol.Add(topLine);

                if (!string.IsNullOrEmpty(cleanEffect))
                {
                    var effectLbl = CreateStyledLabel("ChestItemEffect", "tc-item-effect", ColorEffectText, fixedTypo: true);
                    effectLbl.style.whiteSpace = WhiteSpace.Normal;
                    SetPreLocalizedText(effectLbl, cleanEffect);
                    infoCol.Add(effectLbl);
                }

                var descLbl = CreateStyledLabel("ChestItemDesc", "tc-item-desc", ColorDescText, fixedTypo: true);
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                SetPreLocalizedText(descLbl, cleanDesc);
                infoCol.Add(descLbl);

                card.Add(infoCol);

                // Hover tooltip flutuante com comparação contra o equipamento atual do herói
                var capturedDrop = drop;
                var capturedDef = def;
                card.RegisterCallback<PointerEnterEvent>(evt => ShowItemTooltip(capturedDrop, capturedDef, evt.position));
                card.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    _lastPointerScreenPos = evt.position;
                    _hasLastPointerPos = true;
                    PositionTooltip(evt.position);
                });
                card.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());

                _itemsContainer.Add(card);
            }
        }

        private void ShowItemTooltip(RolledDropResult drop, ItemDefinition def, Vector2 pointerPanelPos)
        {
            if (_tooltip == null || _panelRoot == null || drop == null) return;

            _lastPointerScreenPos = pointerPanelPos;
            _hasLastPointerPos = true;

            GameLanguage lang = GetActiveLanguage();
            _tooltip.Clear();

            def = def ?? ResolveCatalogItem(drop.ItemId);
            bool isHistorical = def != null && def.IsHistorical;
            bool isPet = !isHistorical && HistoricalItemRules.IsPet(def);
            bool isBoss = !isHistorical && (drop.RarityTier == EquipmentRarityTier.BossUnique || (def != null && BossUniqueItemRules.IsBossExclusive(def)));
            EquipmentRarityTier effectiveTier = isBoss ? EquipmentRarityTier.BossUnique : drop.RarityTier;
            Color rarityCol = ResolveItemRarityColor(def, effectiveTier);
            SetUniformBorderColor(_tooltip, CosmicTheme.WithAlpha(rarityCol, 0.72f));

            string rawName = isPet
                ? PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang)
                : (def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (drop.ItemId ?? string.Empty));
            if (string.IsNullOrWhiteSpace(rawName))
                rawName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (drop.ItemId ?? string.Empty);
            string cleanName = TreasureChestDisplayCatalog.CleanItemDisplayName(rawName, def);
            var titleLbl = CreateStyledLabel(null, "tc-tooltip-title", Color.Lerp(rarityCol, Color.white, 0.28f), fixedTypo: true);
            SetPreLocalizedText(titleLbl, drop.Quantity > 1
                ? $"{cleanName} (x{TreasureChestDisplayCatalog.FormatInteger(drop.Quantity, lang)})"
                : cleanName);
            _tooltip.Add(titleLbl);

            int tierNum = ResolveDisplayTierNumber(def, effectiveTier);
            string tierText = isHistorical
                ? HistoricalItemRules.TierLabel(lang)
                : TreasureChestModalTextCatalog.TierLabel(tierNum, TreasureChestModalTextCatalog.RarityName(effectiveTier, lang), lang);
            string catText = TreasureChestModalTextCatalog.CategoryLabel(TreasureChestDisplayCatalog.FormatCategoryKey(def), lang);
            var metaParts = new List<string>(4) { tierText };
            if (!string.IsNullOrWhiteSpace(catText)) metaParts.Add(catText);

            var compareHero = _currentHeroUnit ?? _heroUnitProvider?.Invoke();
            EquipmentSlot effectiveCompareSlot = EquipmentSlot.None;
            if (def != null && compareHero != null && EquipmentManager.IsOneHandWeapon(def))
                effectiveCompareSlot = EquipmentManager.ResolveQuickEquipTargetSlot(compareHero, def);
            ItemHoverComparisonReport report = def != null
                ? ItemHoverComparisonEngine.BuildComparison(def, compareHero, drop.Quantity, effectiveCompareSlot)
                : null;

            if (report != null)
            {
                bool sellProtected = def != null && (def.IsHistorical || def.IsSellProtected);
                if (!sellProtected && report.SellPriceSovereigns > 0)
                    metaParts.Add(TreasureChestModalTextCatalog.SellValueLabel(lang, TreasureChestDisplayCatalog.FormatInteger(report.SellPriceSovereigns, lang)));
                if (isHistorical)
                    metaParts.Add(HistoricalInventoryLocalization.GetTooltipMetaWeightSpaceSuffix(lang));
                else if (isPet)
                    metaParts.Add(PetsTabLocalization.GetZeroWeightSpaceBadge(lang));
                else if (report.TotalWeightKg > 0.001f)
                    metaParts.Add(TreasureChestModalTextCatalog.WeightLabel(lang, TreasureChestDisplayCatalog.FormatDecimal(report.TotalWeightKg, 2, lang)));
            }
            else if (isHistorical)
            {
                metaParts.Add(HistoricalInventoryLocalization.GetTooltipMetaWeightSpaceSuffix(lang));
            }
            else if (isPet)
            {
                metaParts.Add(PetsTabLocalization.GetZeroWeightSpaceBadge(lang));
            }

            var metaLbl = CreateStyledLabel(null, "tc-tooltip-meta", ColorTooltipMeta, fixedTypo: true);
            SetPreLocalizedText(metaLbl, string.Join(" · ", metaParts));
            if (lang != GameLanguage.BR)
                metaLbl.userData = PreLocalizedText.Marker;
            _tooltip.Add(metaLbl);

            if (report != null && report.IsEquippable)
            {
                _tooltip.Add(CreateTooltipDivider());

                ItemDefinition eqDef = report.HasEquippedItem && !string.IsNullOrEmpty(report.EquippedItemId)
                    ? ResolveCatalogItem(report.EquippedItemId)
                    : null;
                string eqDisplayName = report.HasEquippedItem
                    ? ResolveLocalizedEquippedItemName(report.EquippedName, eqDef, lang)
                    : string.Empty;
                string eqHeader = report.HasEquippedItem && !string.IsNullOrEmpty(eqDisplayName)
                    ? $"{TreasureChestModalTextCatalog.EquippedComparisonHeader(lang)}: {eqDisplayName}"
                    : TreasureChestModalTextCatalog.EquippedComparisonHeader(lang);
                var eqLbl = CreateStyledLabel(null, "tc-tooltip-meta", ColorMutedText, fixedTypo: true);
                SetPreLocalizedText(eqLbl, eqHeader);
                _tooltip.Add(eqLbl);

                string verdictText = ItemComparisonLocalization.GetVerdictBannerLabel(report, lang);
                if (!string.IsNullOrEmpty(verdictText))
                {
                    bool isEmptySlot = report.Verdict == ItemComparisonVerdict.EmptySlotEquip;
                    Color verdictColor = isEmptySlot
                        ? ColorVerdictEmpty
                        : (report.ComparisonType == ItemComparisonType.Better
                            ? ColorDeltaUp
                            : (report.ComparisonType == ItemComparisonType.Worse ? ColorDeltaDown : ColorDeltaEq));
                    Color verdictBg = isEmptySlot
                        ? new Color(0.04f, 0.05f, 0.045f, 0.94f)
                        : (report.ComparisonType == ItemComparisonType.Better
                            ? new Color(0.03f, 0.09f, 0.035f, 0.94f)
                            : (report.ComparisonType == ItemComparisonType.Worse
                                ? new Color(0.10f, 0.03f, 0.04f, 0.94f)
                                : new Color(0.10f, 0.08f, 0.02f, 0.94f)));

                    var verdictPill = new VisualElement { name = "ChestTooltipVerdictBanner", pickingMode = PickingMode.Ignore };
                    verdictPill.AddToClassList("tc-tooltip-verdict-banner");
                    verdictPill.style.flexDirection = FlexDirection.Row;
                    verdictPill.style.alignItems = Align.Center;
                    verdictPill.style.paddingLeft = 7f;
                    verdictPill.style.paddingRight = 7f;
                    verdictPill.style.paddingTop = 4f;
                    verdictPill.style.paddingBottom = 4f;
                    verdictPill.style.marginTop = 2f;
                    verdictPill.style.marginBottom = 6f;
                    verdictPill.style.backgroundColor = verdictBg;
                    verdictPill.style.borderTopWidth = 1f;
                    verdictPill.style.borderBottomWidth = 1f;
                    verdictPill.style.borderRightWidth = 1f;
                    verdictPill.style.borderLeftWidth = 2.5f;
                    SetUniformBorderColor(verdictPill, CosmicTheme.WithAlpha(verdictColor, 0.58f));
                    verdictPill.style.borderLeftColor = verdictColor;
                    verdictPill.style.borderTopLeftRadius = 5f;
                    verdictPill.style.borderTopRightRadius = 5f;
                    verdictPill.style.borderBottomLeftRadius = 5f;
                    verdictPill.style.borderBottomRightRadius = 5f;

                    var verdictIconTex = LoadComparisonBadgeTexture(report.ComparisonType);
                    if (verdictIconTex != null)
                    {
                        var verdictIcon = new Image
                        {
                            name = "ChestTooltipVerdictIcon",
                            image = verdictIconTex,
                            scaleMode = ScaleMode.ScaleToFit,
                            pickingMode = PickingMode.Ignore
                        };
                        verdictIcon.style.width = 13f;
                        verdictIcon.style.height = 13f;
                        verdictIcon.style.flexShrink = 0f;
                        verdictIcon.style.marginRight = 6f;
                        verdictIcon.style.backgroundColor = Color.clear;
                        verdictPill.Add(verdictIcon);
                    }

                    var verdictLbl = CreateStyledLabel("ChestTooltipVerdictLabel", "tc-tooltip-verdict-label", verdictColor, fixedTypo: true);
                    verdictLbl.style.fontSize = 11f;
                    verdictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    verdictLbl.style.whiteSpace = WhiteSpace.Normal;
                    verdictLbl.style.flexGrow = 1f;
                    verdictLbl.style.flexShrink = 1f;
                    verdictLbl.style.minWidth = 0f;
                    SetPreLocalizedText(verdictLbl, verdictText);
                    verdictPill.Add(verdictLbl);
                    _tooltip.Add(verdictPill);
                }

                if (report.StatLines != null && report.StatLines.Count > 0)
                {
                    for (int i = 0; i < report.StatLines.Count; i++)
                    {
                        var line = report.StatLines[i];
                        if (line == null) continue;
                        var row = new VisualElement { pickingMode = PickingMode.Ignore };
                        row.AddToClassList("tc-tooltip-stat-row");

                        var lbl = CreateStyledLabel(null, "tc-tooltip-stat-label", ColorMutedText, fixedTypo: true);
                        SetPreLocalizedText(lbl, LocalizeStatLabel(line.StatLabel, lang));

                        string valText = FormatStatLineText(line, lang);
                        Color valColor = line.Direction == ItemStatComparisonDirection.Upgrade
                            ? ColorDeltaUp
                            : (line.Direction == ItemStatComparisonDirection.Downgrade ? ColorDeltaDown : ColorDeltaEq);
                        string deltaClass = line.Direction == ItemStatComparisonDirection.Upgrade
                            ? "tc-tooltip-stat-delta--up"
                            : (line.Direction == ItemStatComparisonDirection.Downgrade ? "tc-tooltip-stat-delta--down" : "tc-tooltip-stat-delta--eq");
                        var val = CreateStyledLabel(null, "tc-tooltip-stat-value", valColor, fixedTypo: true);
                        val.AddToClassList(deltaClass);
                        SetPreLocalizedText(val, valText);

                        row.Add(lbl);
                        row.Add(val);
                        _tooltip.Add(row);
                    }
                }
            }

            ResolveItemDescriptionAndEffect(drop.ItemId, def, lang, out string cleanDesc, out string cleanEffect);
            if (!string.IsNullOrEmpty(cleanEffect))
            {
                _tooltip.Add(CreateTooltipDivider());
                var effLbl = CreateStyledLabel(null, "tc-tooltip-effect", ColorEffectText, fixedTypo: true);
                SetPreLocalizedText(effLbl, cleanEffect);
                _tooltip.Add(effLbl);
            }
            else if (report == null || !report.IsEquippable)
            {
                _tooltip.Add(CreateTooltipDivider());
            }

            if (!string.IsNullOrEmpty(cleanDesc))
            {
                var descLbl = CreateStyledLabel(null, "tc-tooltip-desc", ColorDescText, fixedTypo: true);
                SetPreLocalizedText(descLbl, cleanDesc);
                _tooltip.Add(descLbl);
            }

            _tooltip.style.display = DisplayStyle.Flex;
            PositionTooltip(pointerPanelPos);
        }

        private void PositionTooltip(Vector2 pointerPanelPos)
        {
            if (_tooltip == null || _panelRoot == null || _tooltip.style.display.value == DisplayStyle.None)
                return;

            Vector2 local = _panelRoot.WorldToLocal(pointerPanelPos);
            float panelW = _panelRoot.layout.width;
            float panelH = _panelRoot.layout.height;
            if (float.IsNaN(panelW) || panelW < 10f) panelW = Screen.width;
            if (float.IsNaN(panelH) || panelH < 10f) panelH = Screen.height;

            float tipW = _tooltip.layout.width;
            float tipH = _tooltip.layout.height;
            if (float.IsNaN(tipW) || tipW < 10f) tipW = Mathf.Min(290f, panelW * 0.44f);
            if (float.IsNaN(tipH) || tipH < 10f) tipH = 180f;

            const float offset = 18f;
            const float margin = 12f;

            float x = local.x + offset;
            if (x + tipW + margin > panelW)
                x = local.x - tipW - offset;
            x = Mathf.Clamp(x, margin, Mathf.Max(margin, panelW - tipW - margin));

            float y = local.y + offset;
            if (y + tipH + margin > panelH)
                y = local.y - tipH - offset;
            y = Mathf.Clamp(y, margin, Mathf.Max(margin, panelH - tipH - margin));

            _tooltip.style.left = x;
            _tooltip.style.top = y;
        }

        private void HideTooltip()
        {
            _hasLastPointerPos = false;
            if (_tooltip != null)
                _tooltip.style.display = DisplayStyle.None;
        }

        private VisualElement CreateTooltipDivider()
        {
            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("tc-tooltip-divider");
            return div;
        }

        private static string FormatStatLineText(ItemStatDiffLine line, GameLanguage lang)
        {
            string suffix = line.IsPercent ? "%" : string.Empty;
            float val = line.IsPercent ? line.CandidateValue * 100f : line.CandidateValue;
            float delta = line.IsPercent ? line.Delta * 100f : line.Delta;
            int decimals = line.IsPercent ? 0 : (Mathf.Abs(val - Mathf.Round(val)) > 0.01f ? 1 : 0);

            string candStr = TreasureChestDisplayCatalog.FormatDecimal(val, decimals, lang) + suffix;
            if (Mathf.Abs(delta) < 0.01f)
                return candStr;

            string sign = delta > 0f ? "+" : "-";
            string absDeltaStr = TreasureChestDisplayCatalog.FormatDecimal(Mathf.Abs(delta), decimals, lang) + suffix;
            return $"{candStr} ({sign}{absDeltaStr})";
        }

        private void OnCollectButtonClicked()
        {
            SyncExternalCloseState();
            if (!_state.IsOpen)
            {
                Close();
                return;
            }

            var acknowledged = _state.Current;
            if (_state.TryHandleConfirm(out var next))
                HandleAcknowledgeOutcome(acknowledged, next);
        }

        private void OnCloseButtonClicked()
        {
            TryHandleEscape();
        }

        private void HandleScrimPointerDown(PointerDownEvent evt)
        {
            _scrimPointerDown = evt != null && evt.button == 0 && evt.target == _panelRoot;
        }

        private void HandleScrimPointerUp(PointerUpEvent evt)
        {
            // Mantém _scrimPointerDown quando o release ocorre no próprio scrim porque ClickEvent dispara logo após PointerUpEvent.
            if (evt == null || evt.button != 0 || evt.target != _panelRoot)
                _scrimPointerDown = false;
        }

        private void HandleScrimPointerCancel(PointerCancelEvent evt)
        {
            _scrimPointerDown = false;
        }

        private void HandleScrimClick(ClickEvent evt)
        {
            bool startedOnScrim = _scrimPointerDown;
            _scrimPointerDown = false;
            if (!startedOnScrim || evt == null || evt.button != 0 || evt.target != _panelRoot)
                return;

            SyncExternalCloseState();
            if (!_state.IsOpen)
                return;

            var acknowledged = _state.Current;
            if (_state.TryHandleScrimClick(out var next))
            {
                evt.StopPropagation();
                HandleAcknowledgeOutcome(acknowledged, next);
            }
        }

        private void HandleKeyDownTrickle(KeyDownEvent evt)
        {
            if (evt == null)
                return;

            SyncExternalCloseState();
            if (!IsOpen && !_state.IsOpen)
                return;

            if (TreasureChestModalState.ParseKey(evt.keyCode.ToString()) != TreasureChestModalKey.Escape)
                return;

            // Unity 6000.7 KeyDownEvent não expõe isRepeat; bloqueia repetição enquanto a tecla segue pressionada.
            if (!_heldAckKeys.Add(evt.keyCode))
            {
                evt.StopPropagation();
                return;
            }

            if (TryHandleEscape())
                evt.StopPropagation();
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (evt == null)
                return;

            SyncExternalCloseState();
            if (!IsOpen && !_state.IsOpen)
                return;

            TreasureChestModalKey key = TreasureChestModalState.ParseKey(evt.keyCode.ToString());
            if (key == TreasureChestModalKey.None || key == TreasureChestModalKey.Escape)
                return;

            var targetEl = evt.target as VisualElement;
            if (IsInsideButton(targetEl))
                return;

            if (key == TreasureChestModalKey.Space && IsInsideElement(targetEl, _itemsContainer))
                return;

            if (!_heldAckKeys.Add(evt.keyCode))
            {
                evt.StopPropagation();
                return;
            }

            var acknowledged = _state.Current;
            if (TreasureChestModalState.TryAcknowledgeByKey(_state, key, out _, out var next))
            {
                evt.StopPropagation();
                HandleAcknowledgeOutcome(acknowledged, next);
            }
        }

        private void HandleKeyUp(KeyUpEvent evt)
        {
            if (evt == null)
                return;
            _heldAckKeys.Remove(evt.keyCode);
        }

        private void HandleGeometryChanged(GeometryChangedEvent evt)
        {
            UpdateResponsiveClasses();
        }

        private void HandleTooltipGeometryChanged(GeometryChangedEvent evt)
        {
            if (!_hasLastPointerPos || _tooltip == null || _tooltip.style.display.value == DisplayStyle.None)
                return;

            if (Mathf.Abs(evt.newRect.width - evt.oldRect.width) <= 0.5f &&
                Mathf.Abs(evt.newRect.height - evt.oldRect.height) <= 0.5f)
                return;

            PositionTooltip(_lastPointerScreenPos);
        }

        private bool IsInsideButton(VisualElement el)
        {
            for (var cur = el; cur != null && cur != _panelRoot; cur = cur.parent)
            {
                if (cur is Button)
                    return true;
            }
            return false;
        }

        private bool IsInsideElement(VisualElement el, VisualElement ancestor)
        {
            if (ancestor == null) return false;
            for (var cur = el; cur != null && cur != _panelRoot; cur = cur.parent)
            {
                if (cur == ancestor)
                    return true;
            }
            return false;
        }

        private void HandleAcknowledgeOutcome(TreasureChestOpenResult acknowledged, TreasureChestOpenResult next)
        {
            _scrimPointerDown = false;
            HideTooltip();

            if (acknowledged != null)
                OnChestAcknowledged?.Invoke(acknowledged);

            if (next != null)
            {
                _currentHeroUnit = _heroUnitProvider?.Invoke() ?? _currentHeroUnit;
                LastShownResult = next;
                BindResult(next, playEnterAnim: true);
                FocusPanelSafely();
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiClick, 0.7f);
                if (next.IsSuperChest || next.RolledBracket >= TreasureChestRewardTier.Rare)
                    PlayOptionalMysticReveal(next);
                return;
            }

            _heldAckKeys.Clear();
            CancelEnterAnimation();
            ClearTransitionClasses();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.7f);
            if (_theme != null && _theme.ActivePanel == ExclusivePanelId.TreasureChestLootModal)
                _theme.CloseAll();
        }

        private void RegisterRootCallbacks()
        {
            if (_panelRoot == null) return;
            _panelRoot.RegisterCallback<PointerDownEvent>(HandleScrimPointerDown);
            _panelRoot.RegisterCallback<PointerUpEvent>(HandleScrimPointerUp);
            _panelRoot.RegisterCallback<PointerCancelEvent>(HandleScrimPointerCancel);
            _panelRoot.RegisterCallback<ClickEvent>(HandleScrimClick);
            _panelRoot.RegisterCallback<KeyDownEvent>(HandleKeyDownTrickle, TrickleDown.TrickleDown);
            _panelRoot.RegisterCallback<KeyDownEvent>(HandleKeyDown);
            _panelRoot.RegisterCallback<KeyUpEvent>(HandleKeyUp, TrickleDown.TrickleDown);
            _panelRoot.RegisterCallback<GeometryChangedEvent>(HandleGeometryChanged);
            if (_tooltip != null)
                _tooltip.RegisterCallback<GeometryChangedEvent>(HandleTooltipGeometryChanged);
        }

        private void UnregisterRootCallbacks()
        {
            if (_panelRoot == null) return;
            _panelRoot.UnregisterCallback<PointerDownEvent>(HandleScrimPointerDown);
            _panelRoot.UnregisterCallback<PointerUpEvent>(HandleScrimPointerUp);
            _panelRoot.UnregisterCallback<PointerCancelEvent>(HandleScrimPointerCancel);
            _panelRoot.UnregisterCallback<ClickEvent>(HandleScrimClick);
            _panelRoot.UnregisterCallback<KeyDownEvent>(HandleKeyDownTrickle, TrickleDown.TrickleDown);
            _panelRoot.UnregisterCallback<KeyDownEvent>(HandleKeyDown);
            _panelRoot.UnregisterCallback<KeyUpEvent>(HandleKeyUp, TrickleDown.TrickleDown);
            _panelRoot.UnregisterCallback<GeometryChangedEvent>(HandleGeometryChanged);
            if (_tooltip != null)
                _tooltip.UnregisterCallback<GeometryChangedEvent>(HandleTooltipGeometryChanged);
        }

        private void UpdateResponsiveClasses()
        {
            if (_panelRoot == null) return;
            float w = _panelRoot.layout.width;
            float h = _panelRoot.layout.height;
            if (float.IsNaN(w) || w < 10f) w = Screen.width;
            if (float.IsNaN(h) || h < 10f) h = Screen.height;

            _panelRoot.EnableInClassList("tc-narrow", w > 0f && w < NarrowViewportWidth);
            _panelRoot.EnableInClassList("tc-short", h > 0f && h < ShortViewportHeight);
        }

        private void PlayEnterAnimation()
        {
            if (_panelRoot == null) return;
            CancelEnterAnimation();
            _panelRoot.RemoveFromClassList("tc-closing");
            _panelRoot.AddToClassList("tc-entering");
            _enterAnimSchedule = _panelRoot.schedule.Execute(() =>
            {
                _panelRoot?.RemoveFromClassList("tc-entering");
                _enterAnimSchedule = null;
            }).StartingIn(16);
        }

        private void CancelEnterAnimation()
        {
            _enterAnimSchedule?.Pause();
            _enterAnimSchedule = null;
        }

        private void ClearTransitionClasses()
        {
            if (_panelRoot == null) return;
            _panelRoot.RemoveFromClassList("tc-entering");
            _panelRoot.RemoveFromClassList("tc-closing");
        }

        private void FocusPanelSafely()
        {
            if (_panelRoot == null) return;
            if (_panelRoot.panel != null)
                _panelRoot.Focus();
        }

        private void PlayRevealAudio(TreasureChestOpenResult result)
        {
            if (result == null) return;
            bool isHigh = result.IsSuperChest || result.RolledBracket >= TreasureChestRewardTier.Epic;
            GameAudioManager.Instance?.PlaySfx(isHigh ? GameSfxKind.LevelUp : GameSfxKind.UiOpenModal, 0.8f);
            PlayOptionalMysticReveal(result);
        }

        private static void PlayOptionalMysticReveal(TreasureChestOpenResult result)
        {
            if (!Application.isPlaying || result == null) return;
            if (!result.IsSuperChest && result.RolledBracket < TreasureChestRewardTier.Rare) return;
            try
            {
                string key = result.IsSuperChest || result.IsJackpot ? "crit_harmonic_ring" : "ui_coin_shimmer";
                float vol = result.IsSuperChest || result.IsJackpot ? 0.55f : 0.42f;
                MysticAudioRuntimeService.PlayGeneral(key, Vector3.zero, vol, is2D: true);
            }
            catch
            {
                // Áudio místico é opcional: nunca interrompe exibição do modal.
            }
        }

        private Texture2D LoadItemThumbnail(ItemDefinition def, string itemId)
        {
            Texture2D tex = null;
            if (def != null && !string.IsNullOrWhiteSpace(def.ThumbnailResourcePath))
                tex = TryLoadCachedResourceTexture(def.ThumbnailResourcePath);

            string id = !string.IsNullOrWhiteSpace(itemId) ? itemId.Trim() : (def?.Id?.Trim() ?? string.Empty);
            if (tex == null && id.Length > 0)
            {
                tex = TryLoadCachedResourceTexture($"Textures/UI/Items/{id}")
                    ?? TryLoadCachedResourceTexture($"Textures/UI/Items/Amulets/{id}")
                    ?? TryLoadCachedResourceTexture($"Textures/HUD/icon_{id}");
            }

            if (tex == null && def != null && !string.IsNullOrWhiteSpace(def.ResourceModelPath))
            {
                string modelPath = def.ResourceModelPath.Replace('\\', '/');
                int slash = modelPath.LastIndexOf('/');
                string baseName = slash >= 0 ? modelPath.Substring(slash + 1) : modelPath;
                if (baseName.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    baseName = baseName.Substring(0, baseName.Length - 4);
                if (!string.IsNullOrEmpty(baseName))
                    tex = TryLoadCachedResourceTexture($"Textures/UI/Items/{baseName}");
            }

            if (tex == null && def != null)
            {
                string fallbackPath = TreasureChestDisplayCatalog.ResolveIconFallbackResourcePath(def);
                if (!string.IsNullOrWhiteSpace(fallbackPath))
                    tex = TryLoadCachedResourceTexture(fallbackPath);
            }

            if (tex == null)
                tex = TryLoadCachedResourceTexture(IconOurosFallback, tryCosmicTheme: true);

            return tex;
        }

        private Texture2D TryLoadCachedResourceTexture(string resourcePath, bool tryCosmicTheme = false)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
                return null;

            string key = resourcePath.Trim().Replace('\\', '/');
            if (_itemIconCache.TryGetValue(key, out var cached) && (ReferenceEquals(cached, null) || cached != null))
                return cached;

            Texture2D tex = tryCosmicTheme
                ? (CosmicTheme.LoadIcon(key) ?? Resources.Load<Texture2D>(key))
                : Resources.Load<Texture2D>(key);
            _itemIconCache[key] = tex;
            return tex;
        }

        private void AttachComparisonBadge(VisualElement slot, ItemComparisonType compType, GameLanguage lang)
        {
            if (slot == null || compType == ItemComparisonType.None) return;

            string badgeName = compType == ItemComparisonType.Better
                ? "equip_compare_arrow_up"
                : (compType == ItemComparisonType.Worse ? "equip_compare_arrow_down" : "equip_compare_arrow_equal");
            string variantClass = compType == ItemComparisonType.Better
                ? "pd-equip-compare-badge--better"
                : (compType == ItemComparisonType.Worse ? "pd-equip-compare-badge--worse" : "pd-equip-compare-badge--equal");
            Color borderColor = compType == ItemComparisonType.Better
                ? CosmicTheme.WithAlpha(ColorDeltaUp, 0.85f)
                : (compType == ItemComparisonType.Worse
                    ? CosmicTheme.WithAlpha(ColorDeltaDown, 0.85f)
                    : CosmicTheme.WithAlpha(ColorDeltaEq, 0.88f));

            var badge = new VisualElement
            {
                name = badgeName,
                pickingMode = PickingMode.Ignore,
                tooltip = ItemComparisonLocalization.GetBadgeTooltip(compType, lang) ?? string.Empty
            };
            badge.AddToClassList("pd-equip-compare-badge");
            badge.AddToClassList(variantClass);
            badge.style.position = Position.Absolute;
            badge.style.top = 3f;
            badge.style.right = 3f;
            badge.style.width = 18f;
            badge.style.height = 18f;
            badge.style.justifyContent = Justify.Center;
            badge.style.alignItems = Align.Center;
            badge.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.86f);
            badge.style.borderTopWidth = 1.2f;
            badge.style.borderBottomWidth = 1.2f;
            badge.style.borderLeftWidth = 1.2f;
            badge.style.borderRightWidth = 1.2f;
            SetUniformBorderColor(badge, borderColor);
            badge.style.borderTopLeftRadius = 9f;
            badge.style.borderTopRightRadius = 9f;
            badge.style.borderBottomLeftRadius = 9f;
            badge.style.borderBottomRightRadius = 9f;

            var badgeTex = LoadComparisonBadgeTexture(compType);
            if (badgeTex != null)
            {
                var iconImg = new Image
                {
                    image = badgeTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.style.width = 12f;
                iconImg.style.height = 12f;
                iconImg.style.backgroundColor = Color.clear;
                badge.Add(iconImg);
            }

            slot.Add(badge);
        }

        private Texture2D LoadComparisonBadgeTexture(ItemComparisonType compType)
        {
            string path = ItemComparisonLocalization.ResolveComparisonIconResourcePath(compType);
            return TryLoadCachedResourceTexture(path, tryCosmicTheme: true);
        }

        private static List<RolledDropResult> CollectNonNullOverflowItems(List<RolledDropResult> overflowItems)
        {
            var valid = new List<RolledDropResult>();
            if (overflowItems == null || overflowItems.Count == 0)
                return valid;

            for (int i = 0; i < overflowItems.Count; i++)
            {
                var item = overflowItems[i];
                if (item != null)
                    valid.Add(item);
            }
            return valid;
        }

        private static string BuildOverflowNamesList(List<RolledDropResult> overflowItems, GameLanguage lang)
        {
            if (overflowItems == null || overflowItems.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < overflowItems.Count; i++)
            {
                var item = overflowItems[i];
                if (item == null) continue;
                var def = ResolveCatalogItem(item.ItemId);
                string raw = def != null && HistoricalItemRules.IsPet(def)
                    ? PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang)
                    : (def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (item.ItemId ?? string.Empty));
                if (string.IsNullOrWhiteSpace(raw))
                    raw = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (item.ItemId ?? string.Empty);
                string clean = TreasureChestDisplayCatalog.CleanItemDisplayName(raw, def);
                if (string.IsNullOrWhiteSpace(clean)) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(clean);
                if (item.Quantity > 1)
                    sb.Append(" x").Append(TreasureChestDisplayCatalog.FormatInteger(item.Quantity, lang));
            }
            return sb.ToString();
        }

        internal static void ResolveItemDescriptionAndEffect(
            string itemId,
            ItemDefinition def,
            GameLanguage lang,
            out string cleanDesc,
            out string cleanEffect)
        {
            cleanDesc = TreasureChestDisplayCatalog.ResolveItemDescription(itemId, def, lang);
            cleanEffect = TreasureChestDisplayCatalog.CleanEffectLine(def?.SpecialEffect, def, lang);

            if (def != null && HistoricalItemRules.IsPet(def) && lang != GameLanguage.BR)
            {
                if (!string.IsNullOrWhiteSpace(def.Description))
                {
                    string rawDesc = def.Description.Trim();
                    string translatedDesc = MultiLanguageTextCatalog.Translate(rawDesc, lang);
                    if (lang != GameLanguage.PT && string.Equals(translatedDesc, rawDesc, StringComparison.Ordinal))
                    {
                        string fallbackTranslated = MultiLanguageTextCatalog.Translate(cleanDesc, lang);
                        if (!string.IsNullOrWhiteSpace(fallbackTranslated) && !string.Equals(fallbackTranslated, cleanDesc, StringComparison.Ordinal))
                            translatedDesc = fallbackTranslated;
                    }
                    if (!string.IsNullOrWhiteSpace(translatedDesc))
                        cleanDesc = CleanPetTextBracketsAndSpaces(translatedDesc);
                }

                PetPassiveDefinition passive = PetPassiveEffectsSystem.GetForPet(def.Id);
                if (!string.IsNullOrWhiteSpace(cleanEffect))
                {
                    string localizedEffect = ResolveLocalizedPetEffectLine(def, passive, cleanEffect, lang);
                    if (!string.IsNullOrWhiteSpace(localizedEffect))
                        cleanEffect = localizedEffect;
                }
                else if (string.IsNullOrWhiteSpace(def.Description) && passive != null)
                {
                    string passiveLine = FormatLocalizedPetPassiveLine(def.Id, passive, lang);
                    if (!string.IsNullOrWhiteSpace(passiveLine))
                        cleanEffect = passiveLine;
                }

                if (!string.IsNullOrEmpty(cleanEffect) && IsPetEffectAlreadyCoveredByDescription(cleanEffect, cleanDesc))
                    cleanEffect = string.Empty;
                return;
            }

            if (!string.IsNullOrEmpty(cleanEffect) && string.Equals(cleanEffect.Trim(), cleanDesc.Trim(), StringComparison.OrdinalIgnoreCase))
                cleanEffect = string.Empty;
        }

        private static string ResolveLocalizedPetEffectLine(
            ItemDefinition def,
            PetPassiveDefinition passive,
            string fallbackCleanEffect,
            GameLanguage lang)
        {
            string rawEffect = def != null && !string.IsNullOrWhiteSpace(def.SpecialEffect)
                ? def.SpecialEffect.Trim()
                : (fallbackCleanEffect ?? string.Empty).Trim();

            if (passive != null && IsEffectMatchingPassive(rawEffect, passive))
            {
                string formatted = FormatLocalizedPetPassiveLine(def.Id, passive, lang);
                if (!string.IsNullOrWhiteSpace(formatted))
                    return formatted;
            }

            if (!string.IsNullOrWhiteSpace(rawEffect))
            {
                string translated = MultiLanguageTextCatalog.Translate(rawEffect, lang);
                if (lang != GameLanguage.PT && string.Equals(translated, rawEffect, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(fallbackCleanEffect))
                {
                    string fallbackTrim = fallbackCleanEffect.Trim();
                    string fallbackTranslated = MultiLanguageTextCatalog.Translate(fallbackTrim, lang);
                    if (!string.IsNullOrWhiteSpace(fallbackTranslated) && !string.Equals(fallbackTranslated, fallbackTrim, StringComparison.Ordinal))
                        translated = fallbackTranslated;
                }
                if (!string.IsNullOrWhiteSpace(translated))
                    return CleanPetTextBracketsAndSpaces(translated).TrimEnd('.', '。');
            }

            return fallbackCleanEffect;
        }

        private static bool IsEffectMatchingPassive(string rawEffect, PetPassiveDefinition passive)
        {
            if (passive == null || string.IsNullOrWhiteSpace(rawEffect))
                return false;

            if (!string.IsNullOrWhiteSpace(passive.NamePt)
                && rawEffect.IndexOf(passive.NamePt.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(passive.DescriptionPt))
            {
                string trimmedPassiveDesc = passive.DescriptionPt.Trim().TrimEnd('.');
                if (!string.IsNullOrWhiteSpace(trimmedPassiveDesc)
                    && rawEffect.IndexOf(trimmedPassiveDesc, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static string FormatLocalizedPetPassiveLine(string petId, PetPassiveDefinition passive, GameLanguage lang)
        {
            if (passive == null) return string.Empty;
            string pName = PetsTabLocalization.GetPassiveName(petId, lang, passive.NamePt);
            string pDesc = PetsTabLocalization.GetPassiveDescription(petId, lang, passive.DescriptionPt);
            string cleanName = string.IsNullOrWhiteSpace(pName) ? string.Empty : pName.Trim();
            string cleanDesc = string.IsNullOrWhiteSpace(pDesc) ? string.Empty : pDesc.Trim();

            if (string.IsNullOrEmpty(cleanName))
                return cleanDesc;
            if (string.IsNullOrEmpty(cleanDesc))
                return cleanName;

            if (lang == GameLanguage.FR)
                return $"{cleanName} : {cleanDesc}";
            if (lang == GameLanguage.CH)
                return $"{cleanName}：{cleanDesc}";
            return $"{cleanName}: {cleanDesc}";
        }

        private static bool IsPetEffectAlreadyCoveredByDescription(string cleanEffect, string cleanDesc)
        {
            if (string.IsNullOrWhiteSpace(cleanEffect) || string.IsNullOrWhiteSpace(cleanDesc))
                return false;

            string effTrim = cleanEffect.Trim();
            string descTrim = cleanDesc.Trim();
            if (string.Equals(effTrim, descTrim, StringComparison.OrdinalIgnoreCase))
                return true;

            string effCore = effTrim.TrimEnd('.', '。');
            return !string.IsNullOrEmpty(effCore)
                && descTrim.IndexOf(effCore, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string CleanPetTextBracketsAndSpaces(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            string noBrackets = text.Replace("[", string.Empty).Replace("]", string.Empty);
            var sb = new StringBuilder(noBrackets.Length);
            bool prevSpace = false;
            for (int i = 0; i < noBrackets.Length; i++)
            {
                char c = noBrackets[i];
                if (char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0 && !prevSpace)
                    {
                        sb.Append(' ');
                        prevSpace = true;
                    }
                }
                else
                {
                    if ((c == '.' || c == ',') && sb.Length > 0 && sb[sb.Length - 1] == ' ')
                        sb.Length--;
                    sb.Append(c);
                    prevSpace = false;
                }
            }

            return sb.ToString().Trim();
        }

        internal static string ResolveLocalizedEquippedItemName(string rawEquippedName, ItemDefinition eqDef, GameLanguage lang)
        {
            if (eqDef != null && eqDef.IsHistorical)
            {
                string histName = HistoricalInventoryLocalization.GetItemName(eqDef, lang);
                if (!string.IsNullOrWhiteSpace(histName))
                    return histName;
            }

            if (eqDef != null && HistoricalItemRules.IsPet(eqDef))
            {
                string petName = PetsTabLocalization.ResolveLocalizedPetDisplayName(eqDef, lang);
                if (!string.IsNullOrWhiteSpace(petName))
                    return TreasureChestDisplayCatalog.CleanItemDisplayName(petName, eqDef);
            }

            string cleanedPt = TreasureChestDisplayCatalog.CleanItemDisplayName(rawEquippedName, eqDef);
            if (string.IsNullOrWhiteSpace(cleanedPt) || lang == GameLanguage.BR)
                return cleanedPt;

            if (lang == GameLanguage.EN)
            {
                string sourceRaw = !string.IsNullOrWhiteSpace(rawEquippedName)
                    ? rawEquippedName
                    : (eqDef != null && !string.IsNullOrWhiteSpace(eqDef.Name) ? eqDef.Name : string.Empty);
                if (!string.IsNullOrWhiteSpace(sourceRaw))
                {
                    string translatedRaw = MultiLanguageTextCatalog.Translate(sourceRaw, lang);
                    string cleanedTranslated = TreasureChestDisplayCatalog.CleanItemDisplayName(translatedRaw, eqDef);
                    if (!string.IsNullOrWhiteSpace(cleanedTranslated)
                        && !string.Equals(cleanedTranslated, cleanedPt, StringComparison.Ordinal))
                    {
                        return cleanedTranslated;
                    }
                }
            }

            string translated = MultiLanguageTextCatalog.Translate(cleanedPt, lang);
            return !string.IsNullOrWhiteSpace(translated) ? translated : cleanedPt;
        }

        private static string LocalizeStatLabel(string rawLabel, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(rawLabel))
                return string.Empty;
            if (lang == GameLanguage.BR || lang == GameLanguage.PT)
                return rawLabel;

            return rawLabel switch
            {
                "ATQ" => lang switch
                {
                    GameLanguage.FR => "ATQ",
                    GameLanguage.AL => "ANG",
                    GameLanguage.CH => "攻击",
                    GameLanguage.AR => "هجوم",
                    _ => "ATK"
                },
                "MAG" => lang switch
                {
                    GameLanguage.CH => "魔攻",
                    GameLanguage.AR => "سحر",
                    _ => "MAG"
                },
                "DEF" => lang switch
                {
                    GameLanguage.FR => "DÉF",
                    GameLanguage.AL => "VER",
                    GameLanguage.CH => "防御",
                    GameLanguage.AR => "دفاع",
                    _ => "DEF"
                },
                "DEF.M" => lang switch
                {
                    GameLanguage.FR => "DÉF.M",
                    GameLanguage.AL => "M.VER",
                    GameLanguage.CH => "魔防",
                    GameLanguage.AR => "دفاع سحري",
                    _ => "M.DEF"
                },
                "HP" => lang switch
                {
                    GameLanguage.FR => "PV",
                    GameLanguage.AL => "LP",
                    GameLanguage.CH => "生命",
                    GameLanguage.AR => "صحة",
                    _ => "HP"
                },
                "MP" => lang switch
                {
                    GameLanguage.FR => "PM",
                    GameLanguage.AL => "MP",
                    GameLanguage.CH => "法力",
                    GameLanguage.AR => "طاقة",
                    _ => "MP"
                },
                "VEL" => lang switch
                {
                    GameLanguage.FR => "VIT",
                    GameLanguage.AL => "GES",
                    GameLanguage.CH => "速度",
                    GameLanguage.AR => "سرعة",
                    _ => "SPD"
                },
                "FOR" => lang switch
                {
                    GameLanguage.FR => "FOR",
                    GameLanguage.AL => "STR",
                    GameLanguage.CH => "力量",
                    GameLanguage.AR => "قوة",
                    _ => "STR"
                },
                "INT" => lang switch
                {
                    GameLanguage.CH => "智力",
                    GameLanguage.AR => "ذكاء",
                    _ => "INT"
                },
                "DES" => lang switch
                {
                    GameLanguage.FR => "DEX",
                    GameLanguage.AL => "GESCH",
                    GameLanguage.CH => "敏捷",
                    GameLanguage.AR => "براعة",
                    _ => "DEX"
                },
                "VIT" => lang switch
                {
                    GameLanguage.FR => "END",
                    GameLanguage.AL => "KON",
                    GameLanguage.CH => "体力",
                    GameLanguage.AR => "حيوية",
                    _ => "VIT"
                },
                "CRÍT" => lang switch
                {
                    GameLanguage.FR => "CRIT",
                    GameLanguage.AL => "KRIT",
                    GameLanguage.CH => "暴击",
                    GameLanguage.AR => "حرجة",
                    _ => "CRIT"
                },
                "VEL.ATQ" => lang switch
                {
                    GameLanguage.FR => "VIT.ATQ",
                    GameLanguage.AL => "ANG.TMP",
                    GameLanguage.CH => "攻速",
                    GameLanguage.AR => "سرعة الهجوم",
                    _ => "ATK SPD"
                },
                "Res.Elem" => lang switch
                {
                    GameLanguage.FR => "Rés. Élém",
                    GameLanguage.AL => "Elem.-Res.",
                    GameLanguage.CH => "元素抗性",
                    GameLanguage.AR => "مقاومة عنصرية",
                    _ => "Elem. Res"
                },
                "Res.Efeitos" => lang switch
                {
                    GameLanguage.FR => "Rés. Effets",
                    GameLanguage.AL => "Effekt-Res.",
                    GameLanguage.CH => "异常抗性",
                    GameLanguage.AR => "مقاومة التأثيرات",
                    _ => "Effect Res"
                },
                "Habilidade+" => lang switch
                {
                    GameLanguage.FR => "Compétence+",
                    GameLanguage.AL => "Fähigkeit+",
                    GameLanguage.CH => "技能+",
                    GameLanguage.AR => "مهارة+",
                    _ => "Skill+"
                },
                _ => rawLabel
            };
        }

        private static int ResolveDisplayTierNumber(ItemDefinition def, EquipmentRarityTier rarity)
        {
            if (def != null && def.IsHistorical)
                return 0;
            if (rarity == EquipmentRarityTier.BossUnique || (def != null && BossUniqueItemRules.IsBossExclusive(def)))
                return 0;
            bool isEquipmentOrGem = def == null
                || def.Category == ItemCategory.Equipment
                || (!string.IsNullOrEmpty(def.Id) && def.Id.StartsWith("gem_", StringComparison.OrdinalIgnoreCase))
                || rarity >= EquipmentRarityTier.Rare;
            return isEquipmentOrGem ? Mathf.Clamp((int)rarity, 1, 6) : 0;
        }

        private static Color ResolveItemRarityColor(ItemDefinition def, EquipmentRarityTier rarity)
        {
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (rarity == EquipmentRarityTier.BossUnique || (def != null && BossUniqueItemRules.IsBossExclusive(def)))
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
            return CosmicTheme.RarityColor(rarity);
        }

        private static ItemDefinition ResolveCatalogItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            return ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
        }

        private static GameLanguage GetActiveLanguage()
        {
            return LocalizationCatalog.ActiveLanguage;
        }

        private static void ApplyIconTexture(VisualElement target, string resourcePath)
        {
            if (target == null || string.IsNullOrEmpty(resourcePath)) return;
            var tex = CosmicTheme.LoadIcon(resourcePath);
            if (tex == null) return;
            target.style.backgroundImage = new StyleBackground(tex);
            target.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }

        private static Label CreateStyledLabel(string name, string className, Color color, bool fixedTypo)
        {
            var lbl = new Label { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            if (!string.IsNullOrEmpty(name)) lbl.name = name;
            if (!string.IsNullOrEmpty(className)) lbl.AddToClassList(className);
            if (fixedTypo) lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            lbl.style.color = color;
            return lbl;
        }

        private static void SetPreLocalizedText(Label lbl, string text)
        {
            if (lbl == null) return;
            lbl.userData = PreLocalizedText.Marker;
            lbl.text = text ?? string.Empty;
        }

        private static void SetUniformBorderColor(VisualElement el, Color color)
        {
            if (el == null) return;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        private static Color HexColor(int rgb, float alpha = 1f)
        {
            return new Color(
                ((rgb >> 16) & 0xFF) / 255f,
                ((rgb >> 8) & 0xFF) / 255f,
                (rgb & 0xFF) / 255f,
                alpha);
        }

        /// <summary>Texto do selo sem o símbolo de texto inicial (★ ✦ ◆ ● ○): o selo já tem cor/brilho da faixa.</summary>
        public static string BadgeDisplayText(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.TrimStart('★', '✦', '◆', '●', '○', ' ');
        }

        public static string FormatBracketBadge(TreasureChestRewardTier bracket, bool isSuper)
        {
            return bracket switch
            {
                TreasureChestRewardTier.LegendaryJackpot => isSuper ? "★ JACKPOT LENDÁRIO (0,3% · 3× SUPER)" : "★ JACKPOT LENDÁRIO (0,1%)",
                TreasureChestRewardTier.Epic             => isSuper ? "✦ TESOURO ÉPICO (3% · 3× SUPER)" : "✦ TESOURO ÉPICO (1%)",
                TreasureChestRewardTier.Rare             => isSuper ? "◆ TESOURO RARO (15% · 3× SUPER)" : "◆ TESOURO RARO (5%)",
                TreasureChestRewardTier.Normal           => isSuper ? "● TESOURO NORMAL (75% · 3× SUPER)" : "● TESOURO NORMAL (25%)",
                _                                        => isSuper ? "○ LOOT COMUM (6,7% · SUPER)" : "○ LOOT COMUM (68,9%)"
            };
        }

        private static Color GetBracketColor(TreasureChestRewardTier bracket)
        {
            return bracket switch
            {
                TreasureChestRewardTier.LegendaryJackpot => new Color(1.00f, 0.84f, 0.24f),
                TreasureChestRewardTier.Epic             => new Color(0.78f, 0.46f, 1.00f),
                TreasureChestRewardTier.Rare             => new Color(0.32f, 0.78f, 1.00f),
                TreasureChestRewardTier.Normal           => new Color(0.38f, 0.94f, 0.62f),
                _                                        => new Color(0.80f, 0.86f, 0.92f)
            };
        }
    }
}
