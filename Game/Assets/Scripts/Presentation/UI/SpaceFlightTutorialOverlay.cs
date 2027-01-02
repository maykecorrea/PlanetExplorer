using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tutorial AAA interativo completo do Modo Nave (Avião) conduzido por **SYRON — IA Primordial de ANU**:
    /// - Exibe o retrato transparente de alta definição de SYRON com 3 expressões (<c>Idle</c>, <c>Tactical</c>, <c>Proud</c>),
    ///   animação sutil de respiração, efeito de fala em tempo real e gancho de voz (<see cref="VoiceLineService"/>);
    /// - 8 passos interativos totalmente traduzidos nos 7 idiomas oficiais via <see cref="AnuAiGuideTutorialCatalog"/>:
    ///   1) Boas-vindas &amp; calibração de sensibilidade ao vivo, 2) Voo 6-DOF, 3) Soltar cursor ([SHIFT]/[ALT]),
    ///   4) Propulsão progressiva (240/420 m/s), Turbo [B], Freio [X] &amp; Console [U], 5) Arsenal (1–7/H),
    ///   6) Atlas [M], Trava [R], Mira IA [V] &amp; Dobra [TAB], 7) Frota [F1–F3] &amp; Atracagem [F], 8) Alerta Ato I;
    /// - Detecta ao vivo a execução de cada manobra (sem prender o jogador: PRÓXIMO/[ENTER] sempre avançam);
    /// - Mantém o Manual Completo 2×2 acessível a qualquer momento pelo botão no topo;
    /// - Ao fechar na primeira vez, dispara <c>onClosed</c> para iniciar o Ato I (Proteger a Nave-Mãe + vídeo introdutório).
    /// </summary>
    public sealed class SpaceFlightTutorialOverlay
    {
        private const string ModalOwnerId = "space-flight-tutorial";
        private const string CursorOwnerId = "space-flight-tutorial-cursor";
        private const float TypewriterCharsPerSec = 68f;
        private const long TickIntervalMs = 33L;
        private const float StepInputGraceSec = 0.28f;

        public const string TexRoot = "Textures/UI/SpaceCombat/Tutorial/";
        public const string IconFlight6Dof = TexRoot + "icon_space_tut_flight6dof";
        public const string IconCursorUnlock = TexRoot + "icon_space_tut_cursor_unlock";
        public const string IconCombatWarp = TexRoot + "icon_space_tut_combat_warp";
        public const string IconSettingsGear = TexRoot + "icon_space_tut_settings_gear";
        public const string IconQuickTune = TexRoot + "icon_space_tut_quick_tune";
        public const string IconLaunchThruster = TexRoot + "icon_space_tut_launch_thruster";

        public const string IllusFlight6Dof = TexRoot + "illus_space_tut_6dof_flight";
        public const string IllusCursorCombat = TexRoot + "illus_space_tut_cursor_combat";
        public const string IllusWeaponsWarp = TexRoot + "illus_space_tut_weapons_warp";
        public const string IllusSensitivityCurve = TexRoot + "illus_space_tut_sensitivity_curve";

        public const string TutorialTexRoot = "Textures/UI/Tutorial/";
        public const string CleanModalFramePath = TutorialTexRoot + "frame_tut_modal_clean_9s";
        public const string ModalCrestPath = TutorialTexRoot + "crest_tut_modal_wing";
        public const string CardBgPath = TutorialTexRoot + "aura_syron_card_bg";
        public const string AuraNebulaPath = TutorialTexRoot + "aura_syron_nebula_glow";
        public const string AuraAstroOuterPath = TutorialTexRoot + "aura_syron_astrolabe_outer";
        public const string AuraAstroInnerPath = TutorialTexRoot + "aura_syron_astrolabe_inner";
        public const string BtnSlatePlatePath = TutorialTexRoot + "btn_tut_plate_slate_aaa";
        public const string BtnGoldPlatePath = TutorialTexRoot + "btn_tut_plate_gold_aaa";
        public const string BtnCloseXPath = TutorialTexRoot + "btn_tut_close_x_aaa";
        public const string IconManualGridPath = TutorialTexRoot + "icon_tut_manual_grid";
        public const string IconCheckOkPath = TutorialTexRoot + "icon_tut_check_ok";
        public const string IconAudioReplayPath = TutorialTexRoot + "icon_tut_audio_replay";

        private const float DefaultCardWidth = 1840f;
        private const float DefaultCardHeight = 966f;
        private const float DefaultCrestAspect = 431f / 150f;
        private const float SyronPortraitAspect = 640f / 853f;
        private const float PortraitPadTop = 10f;
        private const float PortraitPadSide = 6f;
        private const float PortraitPadBottom = 0f;
        private const int VoiceBarCount = 9;

        private static readonly Color ObsidianDeepBg = new Color(9f / 255f, 9f / 255f, 9f / 255f, 0.94f);
        private static readonly Color ObsidianSurfaceBg = new Color(13f / 255f, 13f / 255f, 13f / 255f, 0.92f);
        private static readonly Color ObsidianBorderGold = new Color(0.84f, 0.68f, 0.34f, 0.52f);
        private static readonly Color InactiveProgressSegColor = new Color(0.24f, 0.20f, 0.14f, 0.72f);
        private static readonly Color SlateTextColor = new Color(0.95f, 0.93f, 0.88f);
        private static readonly Color SlateHoverTextColor = Color.white;
        private static readonly Color SubtleSlateTextColor = new Color(0.84f, 0.80f, 0.72f);
        private static readonly Color SubtleSlateHoverTextColor = new Color(0.98f, 0.95f, 0.88f);
        private static readonly Color GoldPlateInkColor = new Color(0x18 / 255f, 0x0F / 255f, 0x02 / 255f);
        private static readonly Color HairlineGoldColor = ObsidianBorderGold;
        private static readonly Color PresetActiveBg = new Color(0.24f, 0.18f, 0.07f, 0.96f);
        private static readonly Color PresetActiveBorder = new Color(239f / 255f, 200f / 255f, 107f / 255f, 0.92f);
        private static readonly Color PresetInactiveBg = ObsidianSurfaceBg;
        private static readonly Color PresetInactiveHoverBg = new Color(0.11f, 0.095f, 0.065f, 0.96f);
        private static readonly Color PresetInactiveBorder = new Color(0.84f, 0.68f, 0.34f, 0.42f);
        private static readonly Color PresetInactiveHoverBorder = new Color(0.96f, 0.80f, 0.42f, 0.78f);

        private static readonly Dictionary<string, Texture2D> _texCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private readonly VisualElement _hostRoot;
        private readonly Action _onOpenSettings;
        private readonly Action _onClosed;

        private VisualElement _backdrop;
        private TutorialSpotlightCoach _blurCoach;
        private VisualElement _cardShell;
        private VisualElement _card;
        private Image _modalCrest;
        private float _crestAspect = DefaultCrestAspect;

        // Header
        private VisualElement _hdr;
        private VisualElement _hdrRightCluster;
        private Label _hdrKickerLbl;
        private Label _hdrTitleLbl;
        private Label _stepCounterLbl;
        private Button _manualToggleBtn;
        private Label _manualToggleLbl;
        private readonly VisualElement[] _progressSegs = new VisualElement[AnuAiGuideTutorialCatalog.SpaceFlightStepCount];

        // View modes
        private VisualElement _guidedStage;
        private ScrollView _manualScroll;
        private VisualElement _manualGridRow1;
        private VisualElement _manualGridRow2;
        private readonly List<VisualElement> _manualCards = new List<VisualElement>(4);
        private readonly List<VisualElement> _manualCardIllusFrames = new List<VisualElement>(4);

        // SYRON Column
        private VisualElement _syraaCol;
        private VisualElement _syraaPortraitFrame;
        private VisualElement _auraStage;
        private Image _auraNebula;
        private Image _auraAstroOuter;
        private Image _auraAstroInner;
        private VisualElement _syraaPortraitImg;
        private Label _syraaNameLbl;
        private Label _syraaRoleLbl;
        private Button _replayVoiceBtn;
        private readonly VisualElement[] _voiceBars = new VisualElement[VoiceBarCount];

        // Right Step Column
        private VisualElement _stepIllusFrame;
        private VisualElement _stepIconWrap;
        private VisualElement _stepIconImg;
        private Label _stepBadgeLbl;
        private Label _stepTitleLbl;
        private VisualElement _speechBox;
        private Label _stepSpeechLbl;
        private VisualElement _practiceBar;
        private VisualElement _practiceIcon;
        private Label _practiceLbl;
        private VisualElement _sensHostGuided;
        private VisualElement _sensHostManual;

        // Shared live Sensitivity Console
        private VisualElement _sensBox;
        private Label _sensTitleLbl;
        private Slider _sensSlider;
        private Label _sensValLbl;
        private readonly List<(float Value, Button Btn)> _presetBtns = new List<(float, Button)>();

        // Manual 2x2 localized labels
        private readonly Label[] _manualCardTitles = new Label[4];
        private readonly Label[] _manualCardBodies = new Label[4];

        // Footer
        private VisualElement _footer;
        private VisualElement _footerLeftGroup;
        private VisualElement _footerRightGroup;
        private Label _voiceHintLbl;
        private Button _skipBtn;
        private Button _settingsBtn;
        private Label _settingsBtnLbl;
        private Button _prevBtn;
        private Button _nextBtn;
        private Label _nextBtnLbl;

        // State
        private bool _isOpen;
        private bool _holdsInputLocks;
        private bool _manualMode;
        private int _currentStep;
        private readonly bool[] _stepConfirmed = new bool[AnuAiGuideTutorialCatalog.SpaceFlightStepCount];
        private GameLanguage _builtLanguage;
        private string _fullSpeechText = string.Empty;
        private float _typedChars;
        private float _lastTickTime;
        private float _stepEnterTime;
        private bool _startedVoiceLine;
        private GameLanguage _lastSpokenLang;
        private bool _hasSpokenLang;
        private IVisualElementScheduledItem _tickItem;
        private IVisualElementScheduledItem _keyPollItem;
        private bool _prevEnterDown;
        private bool _prevLeftDown;
        private bool _prevRightDown;
        private bool _suppressOnClosed;

        public bool IsOpen => _isOpen && _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;
        public VisualElement BackdropElement => _backdrop;
        public int CurrentStep => _currentStep;
        public bool IsManualOverviewVisible => _manualMode;

        public SpaceFlightTutorialOverlay(VisualElement hostRoot, Action onOpenSettings = null, Action onClosed = null)
        {
            _hostRoot = hostRoot;
            _onOpenSettings = onOpenSettings;
            _onClosed = onClosed;
            _builtLanguage = LocalizationCatalog.ActiveLanguage;
            BuildUi();
        }

        public static Texture2D LoadTutorialTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_texCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) _texCache[resourcePath] = tex;
            return tex;
        }

        /// <summary>Exibe automaticamente somente se o jogador ainda nunca viu o tutorial do Modo Nave.</summary>
        public bool ShowIfFirstTime()
        {
            GameSettingsManager.EnsureLoaded();
            if (GameSettingsManager.HasSeenSpaceFlightTutorial)
                return false;
            Open();
            GameSettingsManager.MarkSpaceFlightTutorialSeen();
            return true;
        }

        public void Open()
        {
            if (_backdrop == null) return;
            GameSettingsManager.EnsureLoaded();
            _builtLanguage = LocalizationCatalog.ActiveLanguage;
            Array.Clear(_stepConfirmed, 0, _stepConfirmed.Length);
            _manualMode = false;
            _currentStep = 0;
            _suppressOnClosed = false;

            RefreshLocalizedChrome();
            ApplyViewMode();
            SyncSensitivityWidgets();

            _isOpen = true;
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UpdateResponsiveLayout();
            _blurCoach?.SetBackdropBlurOnly(true);
            TutorialAaaTheme.PlayCardEntranceAnimation(_cardShell ?? _card);

            ShowStep(0, playVoice: true);
            LatchKeyState();
            _lastTickTime = Time.unscaledTime;
            StartTickLoop();

            _holdsInputLocks = true;
            UIInputBlocker.RegisterPickArea(_backdrop);
            UIInputBlocker.SetModalOpen(ModalOwnerId, true);
            InvulnerabilityGuard.SetActive(ModalOwnerId, true, InvulnerabilityReason.Tutorial);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, true);
            SfxBus.RaisePanel("space_flight_tutorial", true);
        }

        public void Close(bool markSeen = true)
        {
            bool suppressClosed = _suppressOnClosed;
            _suppressOnClosed = false;
            bool wasOpen = _isOpen;
            _isOpen = false;
            _tickItem?.Pause();
            _keyPollItem?.Pause();
            if (_startedVoiceLine)
            {
                _startedVoiceLine = false;
                VoiceLineService.Instance?.Stop();
            }
            _hasSpokenLang = false;

            if (markSeen)
                GameSettingsManager.MarkSpaceFlightTutorialSeen();

            _blurCoach?.ClearFocus();
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
            }
            if (_holdsInputLocks)
            {
                _holdsInputLocks = false;
                UIInputBlocker.SetModalOpen(ModalOwnerId, false);
                GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
            }
            InvulnerabilityGuard.Release(ModalOwnerId);
            if (wasOpen)
            {
                SfxBus.RaisePanel("space_flight_tutorial", false);
                if (!suppressClosed)
                    _onClosed?.Invoke();
            }
        }

        public void GoToStep(int stepIndex)
        {
            if (!_isOpen) return;
            _manualMode = false;
            ApplyViewMode();
            ShowStep(Mathf.Clamp(stepIndex, 0, AnuAiGuideTutorialCatalog.SpaceFlightStepCount - 1), playVoice: true);
        }

        public void Dispose()
        {
            Close(markSeen: false);
            InvulnerabilityGuard.Release(ModalOwnerId);
            _tickItem?.Pause();
            _tickItem = null;
            _keyPollItem?.Pause();
            _keyPollItem = null;
            _blurCoach?.DisposeBlurResources();
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            _presetBtns.Clear();
            _manualCards.Clear();
            _manualCardIllusFrames.Clear();
        }

        // ---------------------------------------------------------------- UI Build

        private void BuildUi()
        {
            if (_hostRoot == null) return;

            _backdrop = new VisualElement { name = "SpaceFlightTutorialBackdrop" };
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.position = Position.Absolute;
            _backdrop.style.left = 0; _backdrop.style.right = 0;
            _backdrop.style.top = 0; _backdrop.style.bottom = 0;
            _backdrop.style.backgroundColor = Color.clear;
            _backdrop.style.alignItems = Align.Center;
            _backdrop.style.justifyContent = Justify.Center;
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                _isOpen = false;
                _tickItem?.Pause();
                _keyPollItem?.Pause();
                _blurCoach?.ClearFocus();
                if (_backdrop != null)
                    UIInputBlocker.UnregisterPickArea(_backdrop);
                if (_holdsInputLocks)
                {
                    _holdsInputLocks = false;
                    UIInputBlocker.SetModalOpen(ModalOwnerId, false);
                    GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
                }
                InvulnerabilityGuard.Release(ModalOwnerId);
                if (_startedVoiceLine)
                {
                    _startedVoiceLine = false;
                    VoiceLineService.Instance?.Stop();
                }
                _hasSpokenLang = false;
            });

            _blurCoach = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.66f);
            _backdrop.Add(_blurCoach);

            _cardShell = new VisualElement { name = "SpaceFlightTutorialCardShell" };
            _cardShell.pickingMode = PickingMode.Ignore;
            _cardShell.style.position = Position.Relative;
            _cardShell.style.flexDirection = FlexDirection.Column;
            _cardShell.style.width = Length.Percent(96);
            _cardShell.style.height = Length.Percent(92);
            _cardShell.style.maxWidth = 1840;
            _cardShell.style.maxHeight = 990;
            _cardShell.style.minWidth = 320;
            _cardShell.style.minHeight = 420;
            _cardShell.style.overflow = Overflow.Visible;
            _cardShell.style.alignItems = Align.Center;
            _cardShell.style.justifyContent = Justify.Center;
            _cardShell.RegisterCallback<GeometryChangedEvent>(_ => UpdateResponsiveLayout());

            _card = new VisualElement { name = "SpaceFlightTutorialCard" };
            _card.style.width = Length.Percent(100);
            _card.style.flexGrow = 1;
            _card.style.flexShrink = 1;
            _card.style.minHeight = 0;
            _card.style.flexDirection = FlexDirection.Column;
            TutorialAaaTheme.ApplyModalFrame(_card, TutorialAaaTheme.GoldWarm, compact: false);

            bool hasCleanFrame = LoadTutorialTexture(CleanModalFramePath) != null;
            bool hasLegacyFrame = !hasCleanFrame && LoadTutorialTexture(TutorialAaaTheme.ModalFramePath) != null;
            _card.style.paddingLeft = 36;
            _card.style.paddingRight = 36;
            _card.style.paddingTop = hasLegacyFrame ? 76 : 34;
            _card.style.paddingBottom = 26;

            BuildHeader();
            BuildProgressBar();
            BuildGuidedStage();
            BuildManualOverview();
            BuildFooter();

            _cardShell.Add(_card);

            var crestTex = LoadTutorialTexture(ModalCrestPath);
            if (crestTex != null && crestTex.height > 0)
                _crestAspect = Mathf.Clamp((float)crestTex.width / crestTex.height, 1.5f, 5.0f);
            _modalCrest = new Image
            {
                name = "SpaceFlightTutorialModalCrest",
                image = crestTex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _modalCrest.style.position = Position.Absolute;
            _modalCrest.style.top = -2;
            _modalCrest.style.left = StyleKeyword.Auto;
            _modalCrest.style.right = StyleKeyword.Auto;
            _modalCrest.style.alignSelf = Align.Center;
            _modalCrest.style.height = 76;
            _modalCrest.style.width = 76f * _crestAspect;
            bool showCrest = hasCleanFrame && crestTex != null;
            _modalCrest.style.display = showCrest ? DisplayStyle.Flex : DisplayStyle.None;
            _cardShell.style.paddingTop = showCrest ? 24 : 0;
            _cardShell.Add(_modalCrest);

            _backdrop.Add(_cardShell);
            _hostRoot.Add(_backdrop);

            RefreshLocalizedChrome();
            ApplyViewMode();
            SyncSensitivityWidgets();
            UpdateResponsiveLayout();
        }

        private void BuildHeader()
        {
            _hdr = new VisualElement { name = "SpaceTutorialHeader" };
            _hdr.style.flexDirection = FlexDirection.Row;
            _hdr.style.justifyContent = Justify.SpaceBetween;
            _hdr.style.alignItems = Align.Center;
            _hdr.style.marginBottom = 12;
            _hdr.style.paddingBottom = 12;
            _hdr.style.borderBottomWidth = 1f;
            _hdr.style.borderBottomColor = HairlineGoldColor;
            _hdr.style.flexShrink = 0;

            var titleWrap = new VisualElement();
            titleWrap.style.flexDirection = FlexDirection.Row;
            titleWrap.style.alignItems = Align.Center;
            titleWrap.style.flexShrink = 1;
            titleWrap.style.minWidth = 0;
            titleWrap.style.marginRight = 14;

            var crestWrap = CreateIconMedallion(IconFlight6Dof, 48f, TutorialAaaTheme.GoldWarm, "SpaceTutorialHeaderCrest");
            crestWrap.style.marginRight = 14;
            crestWrap.style.flexShrink = 0;
            titleWrap.Add(crestWrap);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            _hdrKickerLbl = new Label { name = "SpaceTutorialHeaderKicker" };
            _hdrKickerLbl.userData = PreLocalizedText.Marker;
            _hdrKickerLbl.style.fontSize = 11f;
            _hdrKickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hdrKickerLbl.style.letterSpacing = 1.6f;
            _hdrKickerLbl.style.color = new Color(0.88f, 0.74f, 0.42f);
            _hdrKickerLbl.style.whiteSpace = WhiteSpace.Normal;

            _hdrTitleLbl = new Label { name = "SpaceTutorialHeaderTitle" };
            _hdrTitleLbl.userData = PreLocalizedText.Marker;
            _hdrTitleLbl.style.fontSize = 26f;
            _hdrTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hdrTitleLbl.style.color = TutorialAaaTheme.GoldBright;
            _hdrTitleLbl.style.marginTop = 1;
            _hdrTitleLbl.style.whiteSpace = WhiteSpace.Normal;

            titleCol.Add(_hdrKickerLbl);
            titleCol.Add(_hdrTitleLbl);
            titleWrap.Add(titleCol);

            _hdrRightCluster = new VisualElement();
            _hdrRightCluster.style.flexDirection = FlexDirection.Row;
            _hdrRightCluster.style.alignItems = Align.Center;
            _hdrRightCluster.style.flexShrink = 0;

            _manualToggleBtn = new Button(ToggleManualMode) { name = "SpaceTutorialManualToggleBtn", text = string.Empty, focusable = false };
            _manualToggleBtn.style.marginRight = 10;
            _manualToggleBtn.userData = PreLocalizedText.Marker;
            _manualToggleLbl = PopulateIconButtonContent(
                _manualToggleBtn, IconManualGridPath, 18f, string.Empty, 12f, SlateTextColor);
            _manualToggleLbl.style.whiteSpace = WhiteSpace.NoWrap;
            ApplyCleanSlatePlateButton(_manualToggleBtn, height: 44f, minWidth: 228f, padLR: 22f, sliceScale: 0.40f, labelTarget: _manualToggleLbl);
            _hdrRightCluster.Add(_manualToggleBtn);

            _stepCounterLbl = new Label { name = "SpaceTutorialStepCounter" };
            _stepCounterLbl.userData = PreLocalizedText.Marker;
            _stepCounterLbl.style.height = 44f;
            _stepCounterLbl.style.fontSize = 12.5f;
            _stepCounterLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepCounterLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _stepCounterLbl.style.color = TutorialAaaTheme.GoldBright;
            _stepCounterLbl.style.backgroundColor = ObsidianSurfaceBg;
            _stepCounterLbl.style.paddingLeft = 14; _stepCounterLbl.style.paddingRight = 14;
            _stepCounterLbl.style.paddingTop = 0; _stepCounterLbl.style.paddingBottom = 0;
            SetBorder(_stepCounterLbl, 1f, ObsidianBorderGold, 8f);
            _stepCounterLbl.style.marginRight = 10;
            _stepCounterLbl.style.flexShrink = 0;
            _hdrRightCluster.Add(_stepCounterLbl);

            var closeX = new Button(() => Close(markSeen: true)) { name = "SpaceTutorialCloseX", text = string.Empty, focusable = false };
            closeX.style.width = 44; closeX.style.height = 44;
            closeX.style.minWidth = 44; closeX.style.minHeight = 44;
            closeX.style.paddingLeft = 0; closeX.style.paddingRight = 0;
            closeX.style.paddingTop = 0; closeX.style.paddingBottom = 0;
            closeX.style.flexShrink = 0;
            var closeTex = LoadTutorialTexture(BtnCloseXPath);
            if (closeTex != null)
            {
                closeX.AddToClassList("pd-has-art-bg");
                closeX.style.backgroundImage = new StyleBackground(closeTex);
                closeX.style.backgroundColor = Color.clear;
                closeX.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                closeX.style.unityBackgroundImageTintColor = Color.white;
                SetBorder(closeX, 0f, Color.clear, 0f);
                AttachCleanHoverFx(
                    closeX,
                    Color.white,
                    new Color(1.12f, 1.12f, 1.12f, 1f),
                    new Color(0.86f, 0.86f, 0.86f, 1f),
                    hoverScale: 1.07f,
                    downScale: 0.94f);
            }
            else
            {
                closeX.text = "X";
                closeX.style.fontSize = 16; closeX.style.unityFontStyleAndWeight = FontStyle.Bold;
                closeX.style.color = new Color(0.96f, 0.94f, 0.88f);
                closeX.style.backgroundColor = ObsidianSurfaceBg;
                SetBorder(closeX, 1f, HairlineGoldColor, 10f);
            }
            _hdrRightCluster.Add(closeX);

            _hdr.Add(titleWrap);
            _hdr.Add(_hdrRightCluster);
            _card.Add(_hdr);
        }

        private void BuildProgressBar()
        {
            var bar = new VisualElement { name = "SpaceTutorialProgressBar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.height = 8;
            bar.style.marginBottom = 14;
            bar.style.flexShrink = 0;

            for (int i = 0; i < _progressSegs.Length; i++)
            {
                int idx = i;
                var seg = new VisualElement { name = $"SpaceTutorialSeg_{i}" };
                seg.style.flexGrow = 1;
                seg.style.height = 4;
                seg.style.marginRight = i < _progressSegs.Length - 1 ? 6 : 0;
                seg.style.borderTopLeftRadius = seg.style.borderTopRightRadius =
                    seg.style.borderBottomLeftRadius = seg.style.borderBottomRightRadius = 3;
                seg.style.backgroundColor = InactiveProgressSegColor;
                seg.RegisterCallback<PointerDownEvent>(_ => GoToStep(idx));
                _progressSegs[i] = seg;
                bar.Add(seg);
            }
            _card.Add(bar);
        }

        private void BuildGuidedStage()
        {
            _guidedStage = new VisualElement { name = "SpaceTutorialGuidedStage" };
            _guidedStage.style.flexDirection = FlexDirection.Row;
            _guidedStage.style.flexGrow = 1;
            _guidedStage.style.flexShrink = 1;
            _guidedStage.style.minHeight = 0;
            _guidedStage.style.marginBottom = 12;

            // ---- Left column: SYRON AI Guide Portrait Stage ----
            _syraaCol = new VisualElement { name = "SpaceTutorialSyraaColumn" };
            _syraaCol.style.width = 480;
            _syraaCol.style.maxWidth = Length.Percent(36);
            _syraaCol.style.flexShrink = 0;
            _syraaCol.style.marginRight = 24;
            _syraaCol.style.flexDirection = FlexDirection.Column;
            _syraaCol.style.justifyContent = Justify.FlexEnd;
            _syraaCol.style.backgroundColor = ObsidianDeepBg;
            SetBorder(_syraaCol, 1f, HairlineGoldColor, 12f);
            _syraaCol.style.overflow = Overflow.Hidden;

            var cardBgTex = LoadTutorialTexture(CardBgPath);
            if (cardBgTex != null)
            {
                var cardBg = new Image
                {
                    name = "SpaceTutorialSyronCardBg",
                    image = cardBgTex,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                cardBg.style.position = Position.Absolute;
                cardBg.style.left = 0; cardBg.style.right = 0;
                cardBg.style.top = 0; cardBg.style.bottom = 0;
                _syraaCol.Add(cardBg);
            }

            string replayTooltip = LocalizationCatalog.T("Clique para ouvir novamente", "Click to replay voice");
            _syraaPortraitFrame = new VisualElement
            {
                name = "SpaceTutorialSyraaPortraitFrame",
                pickingMode = PickingMode.Position,
                tooltip = replayTooltip
            };
            _syraaPortraitFrame.style.flexGrow = 1;
            _syraaPortraitFrame.style.minHeight = 220;
            _syraaPortraitFrame.style.alignItems = Align.Center;
            _syraaPortraitFrame.style.justifyContent = Justify.FlexEnd;
            _syraaPortraitFrame.style.paddingTop = PortraitPadTop;
            _syraaPortraitFrame.style.paddingLeft = PortraitPadSide;
            _syraaPortraitFrame.style.paddingRight = PortraitPadSide;
            _syraaPortraitFrame.style.paddingBottom = PortraitPadBottom;
            _syraaPortraitFrame.style.overflow = Overflow.Hidden;
            _syraaPortraitFrame.RegisterCallback<PointerDownEvent>(_ => ReplayCurrentStepVoice());
            _syraaPortraitFrame.RegisterCallback<GeometryChangedEvent>(_ => UpdateSyronAuraGeometry());

            // Rotating astrolabe + breathing nebula aura locked behind SYRON's golden halo
            _auraStage = new VisualElement { name = "SpaceTutorialSyronAuraStage", pickingMode = PickingMode.Ignore };
            _auraStage.style.position = Position.Absolute;
            _auraStage.style.left = 0; _auraStage.style.right = 0;
            _auraStage.style.top = 0; _auraStage.style.bottom = 0;
            _auraStage.style.overflow = Overflow.Hidden;

            _auraNebula = CreateAuraLayer("SpaceTutorialAuraNebula", AuraNebulaPath);
            _auraAstroOuter = CreateAuraLayer("SpaceTutorialAuraAstroOuter", AuraAstroOuterPath);
            _auraAstroInner = CreateAuraLayer("SpaceTutorialAuraAstroInner", AuraAstroInnerPath);
            _auraStage.Add(_auraNebula);
            _auraStage.Add(_auraAstroOuter);
            _auraStage.Add(_auraAstroInner);
            _syraaPortraitFrame.Add(_auraStage);

            _syraaPortraitImg = new VisualElement { name = "SpaceTutorialSyraaPortrait", pickingMode = PickingMode.Ignore };
            _syraaPortraitImg.style.position = Position.Absolute;
            _syraaPortraitImg.style.left = PortraitPadSide;
            _syraaPortraitImg.style.right = PortraitPadSide;
            _syraaPortraitImg.style.top = PortraitPadTop;
            _syraaPortraitImg.style.bottom = PortraitPadBottom;
            _syraaPortraitImg.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            _syraaPortraitFrame.Add(_syraaPortraitImg);
            _syraaCol.Add(_syraaPortraitFrame);

            // Sculpted nameplate docked at foot of portrait pedestal
            var nameplate = new VisualElement { name = "SpaceTutorialSyraaNameplate" };
            nameplate.style.flexShrink = 0;
            nameplate.style.flexDirection = FlexDirection.Row;
            nameplate.style.alignItems = Align.Center;
            nameplate.style.justifyContent = Justify.SpaceBetween;
            nameplate.style.paddingLeft = 18; nameplate.style.paddingRight = 18;
            nameplate.style.paddingTop = 12; nameplate.style.paddingBottom = 13;
            nameplate.style.backgroundColor = ObsidianDeepBg;
            nameplate.style.borderTopWidth = 1f;
            nameplate.style.borderTopColor = ObsidianBorderGold;

            var npText = new VisualElement();
            npText.style.flexShrink = 1;
            npText.style.minWidth = 0;
            npText.style.marginRight = 8;

            _syraaNameLbl = new Label(AnuAiGuideTutorialCatalog.GuideName) { name = "SpaceTutorialSyraaName" };
            _syraaNameLbl.userData = PreLocalizedText.Marker;
            _syraaNameLbl.style.fontSize = 20f;
            _syraaNameLbl.style.letterSpacing = 3.0f;
            _syraaNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _syraaNameLbl.style.color = TutorialAaaTheme.GoldBright;

            _syraaRoleLbl = new Label { name = "SpaceTutorialSyraaRole" };
            _syraaRoleLbl.userData = PreLocalizedText.Marker;
            _syraaRoleLbl.style.fontSize = 10.5f;
            _syraaRoleLbl.style.letterSpacing = 1.3f;
            _syraaRoleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _syraaRoleLbl.style.color = new Color(0.88f, 0.74f, 0.42f);
            _syraaRoleLbl.style.marginTop = 2;

            npText.Add(_syraaNameLbl);
            npText.Add(_syraaRoleLbl);
            nameplate.Add(npText);

            var voiceCluster = new VisualElement();
            voiceCluster.style.flexDirection = FlexDirection.Row;
            voiceCluster.style.alignItems = Align.Center;
            voiceCluster.style.flexShrink = 0;

            _replayVoiceBtn = new Button(ReplayCurrentStepVoice)
            {
                name = "SpaceTutorialReplayVoiceBtn",
                text = string.Empty,
                focusable = false,
                tooltip = replayTooltip
            };
            _replayVoiceBtn.AddToClassList("pd-has-art-bg");
            _replayVoiceBtn.style.width = 28;
            _replayVoiceBtn.style.height = 28;
            _replayVoiceBtn.style.minWidth = 28;
            _replayVoiceBtn.style.minHeight = 28;
            _replayVoiceBtn.style.paddingLeft = 0; _replayVoiceBtn.style.paddingRight = 0;
            _replayVoiceBtn.style.paddingTop = 0; _replayVoiceBtn.style.paddingBottom = 0;
            _replayVoiceBtn.style.marginRight = 6;
            _replayVoiceBtn.style.backgroundColor = Color.clear;
            _replayVoiceBtn.style.alignItems = Align.Center;
            _replayVoiceBtn.style.justifyContent = Justify.Center;
            SetBorder(_replayVoiceBtn, 0f, Color.clear, 0f);
            var replayTex = LoadTutorialTexture(IconAudioReplayPath);
            Image replayImg = null;
            if (replayTex != null)
            {
                replayImg = new Image
                {
                    name = "SpaceTutorialReplayVoiceIcon",
                    image = replayTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                replayImg.style.width = 22;
                replayImg.style.height = 22;
                replayImg.tintColor = Color.white;
                _replayVoiceBtn.Add(replayImg);
            }
            bool replayHovered = false;
            _replayVoiceBtn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                replayHovered = true;
                _replayVoiceBtn.style.scale = new Scale(new Vector3(1.10f, 1.10f, 1f));
                if (replayImg != null) replayImg.tintColor = new Color(1.16f, 1.12f, 1.04f, 1f);
            });
            _replayVoiceBtn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                replayHovered = false;
                _replayVoiceBtn.style.scale = new Scale(Vector3.one);
                if (replayImg != null) replayImg.tintColor = Color.white;
            });
            _replayVoiceBtn.RegisterCallback<PointerDownEvent>(_ =>
            {
                _replayVoiceBtn.style.scale = new Scale(new Vector3(0.92f, 0.92f, 1f));
                if (replayImg != null) replayImg.tintColor = new Color(0.88f, 0.84f, 0.76f, 1f);
            });
            _replayVoiceBtn.RegisterCallback<PointerUpEvent>(_ =>
            {
                _replayVoiceBtn.style.scale = replayHovered ? new Scale(new Vector3(1.10f, 1.10f, 1f)) : new Scale(Vector3.one);
                if (replayImg != null) replayImg.tintColor = replayHovered ? new Color(1.16f, 1.12f, 1.04f, 1f) : Color.white;
            });
            voiceCluster.Add(_replayVoiceBtn);

            var eqRow = new VisualElement { name = "SpaceTutorialVoiceEqualizer", pickingMode = PickingMode.Ignore };
            eqRow.style.flexDirection = FlexDirection.Row;
            eqRow.style.alignItems = Align.Center;
            eqRow.style.height = 24;
            for (int i = 0; i < _voiceBars.Length; i++)
            {
                var b = new VisualElement { pickingMode = PickingMode.Ignore };
                b.style.width = 3f;
                b.style.height = 6f;
                b.style.marginLeft = i == 0 ? 0f : 2.5f;
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius =
                    b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 1.5f;
                b.style.backgroundColor = new Color(0.84f, 0.68f, 0.34f, 0.48f);
                _voiceBars[i] = b;
                eqRow.Add(b);
            }
            voiceCluster.Add(eqRow);
            nameplate.Add(voiceCluster);
            _syraaCol.Add(nameplate);

            _guidedStage.Add(_syraaCol);

            // ---- Right column: Tactical visual + SYRON spoken briefing + Live Practice + Step 0 Sensitivity ----
            var rightScroll = new ScrollView(ScrollViewMode.Vertical) { name = "SpaceTutorialStepScroll" };
            rightScroll.style.flexGrow = 1;
            rightScroll.style.flexShrink = 1;
            rightScroll.style.minWidth = 0;
            rightScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _stepIllusFrame = new VisualElement { name = "SpaceTutorialStepIllus", pickingMode = PickingMode.Ignore };
            _stepIllusFrame.style.height = 300;
            _stepIllusFrame.style.marginBottom = 16;
            _stepIllusFrame.style.overflow = Overflow.Hidden;
            _stepIllusFrame.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            SetBorder(_stepIllusFrame, 1f, ObsidianBorderGold, 12f);
            rightScroll.Add(_stepIllusFrame);

            var stepHdr = new VisualElement();
            stepHdr.style.flexDirection = FlexDirection.Row;
            stepHdr.style.alignItems = Align.Center;
            stepHdr.style.marginBottom = 12;

            _stepIconWrap = CreateIconMedallion(IconQuickTune, 52f, TutorialAaaTheme.GoldWarm, "SpaceTutorialStepIconWrap");
            _stepIconWrap.style.marginRight = 14;
            _stepIconWrap.style.flexShrink = 0;
            _stepIconImg = _stepIconWrap.childCount > 0 ? _stepIconWrap[0] : null;
            stepHdr.Add(_stepIconWrap);

            var stepTitleCol = new VisualElement();
            stepTitleCol.style.flexDirection = FlexDirection.Column;
            stepTitleCol.style.flexGrow = 1;
            stepTitleCol.style.minWidth = 0;

            _stepBadgeLbl = new Label { name = "SpaceTutorialStepBadge" };
            _stepBadgeLbl.userData = PreLocalizedText.Marker;
            _stepBadgeLbl.style.alignSelf = Align.FlexStart;
            _stepBadgeLbl.style.fontSize = 11f;
            _stepBadgeLbl.style.letterSpacing = 1.0f;
            _stepBadgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepBadgeLbl.style.color = TutorialAaaTheme.GoldBright;
            _stepBadgeLbl.style.backgroundColor = ObsidianSurfaceBg;
            _stepBadgeLbl.style.paddingLeft = 11; _stepBadgeLbl.style.paddingRight = 11;
            _stepBadgeLbl.style.paddingTop = 3; _stepBadgeLbl.style.paddingBottom = 3;
            SetBorder(_stepBadgeLbl, 1f, ObsidianBorderGold, 6f);
            _stepBadgeLbl.style.marginBottom = 4;

            _stepTitleLbl = new Label { name = "SpaceTutorialStepTitle" };
            _stepTitleLbl.userData = PreLocalizedText.Marker;
            _stepTitleLbl.style.fontSize = 26f;
            _stepTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepTitleLbl.style.color = new Color(0xFC / 255f, 0xF6 / 255f, 0xE3 / 255f);
            _stepTitleLbl.style.marginTop = 2;
            _stepTitleLbl.style.whiteSpace = WhiteSpace.Normal;

            stepTitleCol.Add(_stepBadgeLbl);
            stepTitleCol.Add(_stepTitleLbl);
            stepHdr.Add(stepTitleCol);
            rightScroll.Add(stepHdr);

            // Speech panel (SYRON monologue with rich-text invisible tail typewriter)
            _speechBox = new VisualElement { name = "SpaceTutorialSpeechBox" };
            _speechBox.style.backgroundColor = ObsidianDeepBg;
            SetBorder(_speechBox, 1f, ObsidianBorderGold, 12f);
            _speechBox.style.borderLeftWidth = 3f;
            _speechBox.style.borderLeftColor = TutorialAaaTheme.GoldWarm;
            _speechBox.style.paddingLeft = 26; _speechBox.style.paddingRight = 26;
            _speechBox.style.paddingTop = 22; _speechBox.style.paddingBottom = 22;
            _speechBox.style.marginBottom = 16;
            _speechBox.RegisterCallback<PointerDownEvent>(_ => FinishTypewriter());

            _stepSpeechLbl = new Label { name = "SpaceTutorialStepSpeech" };
            _stepSpeechLbl.userData = PreLocalizedText.Marker;
            _stepSpeechLbl.enableRichText = true;
            _stepSpeechLbl.style.fontSize = 18f;
            _stepSpeechLbl.style.color = new Color(0.94f, 0.92f, 0.87f);
            _stepSpeechLbl.style.whiteSpace = WhiteSpace.Normal;
            _speechBox.Add(_stepSpeechLbl);
            rightScroll.Add(_speechBox);

            // Live practice feedback status pill
            _practiceBar = new VisualElement { name = "SpaceTutorialPracticeBar" };
            _practiceBar.style.alignSelf = Align.FlexStart;
            _practiceBar.style.maxWidth = Length.Percent(100);
            _practiceBar.style.flexDirection = FlexDirection.Row;
            _practiceBar.style.alignItems = Align.Center;
            _practiceBar.style.paddingLeft = 16; _practiceBar.style.paddingRight = 18;
            _practiceBar.style.paddingTop = 10; _practiceBar.style.paddingBottom = 10;
            _practiceBar.style.marginBottom = 16;
            _practiceBar.style.backgroundColor = ObsidianSurfaceBg;
            SetBorder(_practiceBar, 1f, ObsidianBorderGold, 10f);

            _practiceIcon = new VisualElement { name = "SpaceTutorialPracticeIcon", pickingMode = PickingMode.Ignore };
            _practiceIcon.style.width = 18;
            _practiceIcon.style.height = 18;
            _practiceIcon.style.marginRight = 10;
            _practiceIcon.style.flexShrink = 0;
            _practiceIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            _practiceBar.Add(_practiceIcon);

            _practiceLbl = new Label { name = "SpaceTutorialPracticeLbl" };
            _practiceLbl.userData = PreLocalizedText.Marker;
            _practiceLbl.style.fontSize = 14f;
            _practiceLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _practiceLbl.style.color = new Color(0.95f, 0.86f, 0.62f);
            _practiceLbl.style.whiteSpace = WhiteSpace.Normal;
            _practiceLbl.style.flexShrink = 1;
            _practiceBar.Add(_practiceLbl);
            rightScroll.Add(_practiceBar);

            // Sensitivity box host for Step 0
            _sensHostGuided = new VisualElement { name = "SpaceTutorialSensHostGuided" };
            BuildSensitivityBox();
            _sensHostGuided.Add(_sensBox);
            rightScroll.Add(_sensHostGuided);

            _guidedStage.Add(rightScroll);
            _card.Add(_guidedStage);
        }

        private void BuildManualOverview()
        {
            _manualScroll = new ScrollView(ScrollViewMode.Vertical) { name = "SpaceTutorialBodyScroll" };
            _manualScroll.style.flexGrow = 1;
            _manualScroll.style.flexShrink = 1;
            _manualScroll.style.minHeight = 0;
            _manualScroll.style.marginBottom = 12;
            _manualScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _manualCards.Clear();
            _manualCardIllusFrames.Clear();

            _manualGridRow1 = CreateRow(16);
            _manualGridRow1.Add(CreateTipCard(
                0,
                badge: "MOUSE · WASD · SPACE/CTRL · Q/E · B · X",
                badgeColor: new Color(0.22f, 0.88f, 1.00f),
                iconPath: IconFlight6Dof,
                illustrationPath: IllusFlight6Dof,
                marginRight: 16));
            _manualGridRow1.Add(CreateTipCard(
                1,
                badge: "[SHIFT] / [ALT]",
                badgeColor: new Color(1.00f, 0.80f, 0.28f),
                iconPath: IconCursorUnlock,
                illustrationPath: IllusCursorCombat,
                marginRight: 0));
            _manualScroll.Add(_manualGridRow1);

            _manualGridRow2 = CreateRow(16);
            _manualGridRow2.Add(CreateTipCard(
                2,
                badge: "1-7 · H · R · V · TAB · F1-F3 · F",
                badgeColor: new Color(1.00f, 0.46f, 0.34f),
                iconPath: IconCombatWarp,
                illustrationPath: IllusWeaponsWarp,
                marginRight: 16));
            _manualGridRow2.Add(CreateTipCard(
                3,
                badge: "[ESC]",
                badgeColor: new Color(0.44f, 0.96f, 0.66f),
                iconPath: IconSettingsGear,
                illustrationPath: IllusSensitivityCurve,
                marginRight: 0));
            _manualScroll.Add(_manualGridRow2);

            _sensHostManual = new VisualElement { name = "SpaceTutorialSensHostManual" };
            _manualScroll.Add(_sensHostManual);
            _card.Add(_manualScroll);
        }

        private void BuildSensitivityBox()
        {
            _sensBox = new VisualElement { name = "SpaceTutorialSensitivityBox" };
            _sensBox.style.backgroundColor = ObsidianDeepBg;
            SetBorder(_sensBox, 1f, HairlineGoldColor, 12f);
            _sensBox.style.paddingLeft = 24; _sensBox.style.paddingRight = 24;
            _sensBox.style.paddingTop = 18; _sensBox.style.paddingBottom = 18;

            var sensTop = new VisualElement();
            sensTop.style.flexDirection = FlexDirection.Row;
            sensTop.style.justifyContent = Justify.SpaceBetween;
            sensTop.style.alignItems = Align.Center;
            sensTop.style.marginBottom = 10;

            var sensTitleWrap = new VisualElement();
            sensTitleWrap.style.flexDirection = FlexDirection.Row;
            sensTitleWrap.style.alignItems = Align.Center;
            sensTitleWrap.style.flexShrink = 1;
            sensTitleWrap.style.minWidth = 0;

            var quickTuneIcon = CreateInlineIcon(IconQuickTune, 24f, "SpaceTutorialQuickTuneIcon");
            if (quickTuneIcon != null)
            {
                quickTuneIcon.style.marginRight = 9;
                sensTitleWrap.Add(quickTuneIcon);
            }

            _sensTitleLbl = new Label { name = "SpaceTutorialSensTitle" };
            _sensTitleLbl.userData = PreLocalizedText.Marker;
            _sensTitleLbl.style.fontSize = 14f;
            _sensTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sensTitleLbl.style.color = new Color(1.00f, 0.88f, 0.48f);
            sensTitleWrap.Add(_sensTitleLbl);

            _sensValLbl = new Label("1.00×") { name = "SpaceTutorialSensValue" };
            _sensValLbl.userData = PreLocalizedText.Marker;
            _sensValLbl.style.fontSize = 19f;
            _sensValLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sensValLbl.style.color = TutorialAaaTheme.GoldBright;

            sensTop.Add(sensTitleWrap);
            sensTop.Add(_sensValLbl);
            _sensBox.Add(sensTop);

            _sensSlider = new Slider(SpaceShipSteeringRules.MinSensitivity, SpaceShipSteeringRules.MaxSensitivity)
            {
                name = "SpaceTutorialSensSlider",
                value = GameSettingsManager.SpaceShipSensitivity,
                focusable = false
            };
            _sensSlider.style.marginBottom = 12;
            StyleSensitivitySlider();
            _sensSlider.RegisterCallback<AttachToPanelEvent>(_ => StyleSensitivitySlider());
            _sensSlider.RegisterValueChangedCallback(evt =>
            {
                GameSettingsManager.SetSpaceShipSensitivity(evt.newValue);
                SyncSensitivityWidgets();
                if (_isOpen && !_manualMode && _currentStep == 0 && !_stepConfirmed[0])
                    MarkStepConfirmed(0);
            });
            _sensBox.Add(_sensSlider);

            var presetRow = new VisualElement();
            presetRow.style.flexDirection = FlexDirection.Row;
            presetRow.style.justifyContent = Justify.SpaceBetween;
            float[] values = { 0.70f, 1.00f, 1.60f, 2.30f };
            for (int i = 0; i < values.Length; i++)
            {
                float pv = values[i];
                var pb = new Button(() =>
                {
                    GameSettingsManager.SetSpaceShipSensitivity(pv);
                    SyncSensitivityWidgets();
                    if (_isOpen && !_manualMode && _currentStep == 0 && !_stepConfirmed[0])
                        MarkStepConfirmed(0);
                })
                {
                    name = $"SpaceTutorialSensPreset_{i}",
                    text = string.Empty,
                    focusable = false
                };
                pb.userData = PreLocalizedText.Marker;
                pb.style.flexGrow = 1;
                pb.style.flexBasis = 0;
                pb.style.minWidth = 0;
                pb.style.height = 38;
                pb.style.minHeight = 38;
                pb.style.paddingTop = 0;
                pb.style.paddingBottom = 0;
                pb.style.paddingLeft = 10;
                pb.style.paddingRight = 10;
                pb.style.fontSize = 12.5f;
                pb.style.unityFontStyleAndWeight = FontStyle.Bold;
                pb.style.unityTextAlign = TextAnchor.MiddleCenter;
                pb.style.whiteSpace = WhiteSpace.NoWrap;
                SetBorder(pb, 1f, PresetInactiveBorder, 8f);
                pb.RegisterCallback<MouseEnterEvent>(_ =>
                {
                    if (Mathf.Abs(GameSettingsManager.SpaceShipSensitivity - pv) < 0.08f) return;
                    pb.style.backgroundColor = PresetInactiveHoverBg;
                    SetBorder(pb, 1f, PresetInactiveHoverBorder, 8f);
                    pb.style.color = new Color(0.98f, 0.95f, 0.88f);
                });
                pb.RegisterCallback<MouseLeaveEvent>(_ => SyncSensitivityWidgets());
                if (i < values.Length - 1) pb.style.marginRight = 10;
                _presetBtns.Add((pv, pb));
                presetRow.Add(pb);
            }
            _sensBox.Add(presetRow);
        }

        private void BuildFooter()
        {
            _footer = new VisualElement { name = "SpaceTutorialFooter" };
            _footer.style.flexDirection = FlexDirection.Row;
            _footer.style.justifyContent = Justify.SpaceBetween;
            _footer.style.alignItems = Align.Center;
            _footer.style.flexShrink = 0;
            _footer.style.paddingTop = 12;
            _footer.style.borderTopWidth = 1f;
            _footer.style.borderTopColor = new Color(0.84f, 0.68f, 0.34f, 0.34f);

            _footerLeftGroup = new VisualElement();
            _footerLeftGroup.style.flexDirection = FlexDirection.Row;
            _footerLeftGroup.style.alignItems = Align.Center;
            _footerLeftGroup.style.flexShrink = 1;
            _footerLeftGroup.style.minWidth = 0;
            _footerLeftGroup.style.marginRight = 16;

            _skipBtn = new Button(() => Close(markSeen: true)) { name = "SpaceTutorialSkipBtn", text = string.Empty, focusable = false };
            _skipBtn.userData = PreLocalizedText.Marker;
            ApplyCleanSlatePlateButton(_skipBtn, height: 44f, minWidth: 118f, padLR: 22f, sliceScale: 0.40f, subtle: true);
            _skipBtn.style.fontSize = 12.5f;
            _skipBtn.style.marginRight = 14;
            _footerLeftGroup.Add(_skipBtn);

            _voiceHintLbl = new Label { name = "SpaceTutorialVoiceHint" };
            _voiceHintLbl.userData = PreLocalizedText.Marker;
            _voiceHintLbl.style.fontSize = 11.5f;
            _voiceHintLbl.style.color = new Color(0.76f, 0.72f, 0.64f, 0.88f);
            _voiceHintLbl.style.whiteSpace = WhiteSpace.Normal;
            _voiceHintLbl.style.flexShrink = 1;
            _footerLeftGroup.Add(_voiceHintLbl);

            _footerRightGroup = new VisualElement();
            _footerRightGroup.style.flexDirection = FlexDirection.Row;
            _footerRightGroup.style.alignItems = Align.Center;
            _footerRightGroup.style.flexShrink = 0;

            if (_onOpenSettings != null)
            {
                _settingsBtn = new Button(() =>
                {
                    _suppressOnClosed = true;
                    try
                    {
                        Close(markSeen: true);
                        _onOpenSettings?.Invoke();
                    }
                    finally
                    {
                        _suppressOnClosed = false;
                    }
                })
                {
                    name = "SpaceTutorialOpenSettingsBtn",
                    text = string.Empty,
                    focusable = false
                };
                _settingsBtn.style.marginRight = 10;
                _settingsBtnLbl = PopulateIconButtonContent(
                    _settingsBtn, IconSettingsGear, 18f, string.Empty, 12.5f, SlateTextColor);
                ApplyCleanSlatePlateButton(_settingsBtn, height: 46f, minWidth: 236f, padLR: 24f, sliceScale: 0.42f, labelTarget: _settingsBtnLbl);
                _footerRightGroup.Add(_settingsBtn);
            }

            _prevBtn = new Button(() => GoToStep(_currentStep - 1)) { name = "SpaceTutorialPrevBtn", text = string.Empty, focusable = false };
            _prevBtn.userData = PreLocalizedText.Marker;
            ApplyCleanSlatePlateButton(_prevBtn, height: 44f, minWidth: 132f, padLR: 22f, sliceScale: 0.40f);
            _prevBtn.style.fontSize = 12.5f;
            _prevBtn.style.marginRight = 10;
            _footerRightGroup.Add(_prevBtn);

            _nextBtn = new Button(OnPrimaryButtonClicked) { name = "SpaceTutorialConfirmBtn", text = string.Empty, focusable = false };
            ApplyCleanGoldPlateButton(_nextBtn, height: 48f, minWidth: 238f, padLR: 28f, sliceScale: 0.44f);
            _nextBtnLbl = PopulateIconButtonContent(
                _nextBtn, IconLaunchThruster, 20f, string.Empty, 13.5f, GoldPlateInkColor);
            _footerRightGroup.Add(_nextBtn);

            _footer.Add(_footerLeftGroup);
            _footer.Add(_footerRightGroup);
            _card.Add(_footer);
        }

        // ---------------------------------------------------------------- Dynamic Step Logic

        private void OnPrimaryButtonClicked()
        {
            if (_manualMode)
            {
                Close(markSeen: true);
                return;
            }
            if (_currentStep < AnuAiGuideTutorialCatalog.SpaceFlightStepCount - 1)
                GoToStep(_currentStep + 1);
            else
                Close(markSeen: true);
        }

        private void ToggleManualMode()
        {
            _manualMode = !_manualMode;
            ApplyViewMode();
            bool willReplay = _isOpen && !_manualMode && (!_hasSpokenLang || _lastSpokenLang != LocalizationCatalog.ActiveLanguage);
            RefreshLocalizedChrome();
            if (!_manualMode && !willReplay)
                ShowStep(_currentStep, playVoice: false);
        }

        private void ApplyViewMode()
        {
            if (_guidedStage != null)
                _guidedStage.style.display = _manualMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (_manualScroll != null)
                _manualScroll.style.display = _manualMode ? DisplayStyle.Flex : DisplayStyle.None;

            if (_sensBox != null)
            {
                if (_manualMode && _sensHostManual != null && _sensBox.parent != _sensHostManual)
                    _sensHostManual.Add(_sensBox);
                else if (!_manualMode && _sensHostGuided != null && _sensBox.parent != _sensHostGuided)
                    _sensHostGuided.Add(_sensBox);
                _sensBox.style.display = (_manualMode || _currentStep == 0) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            UpdateResponsiveLayout();
            if (!_manualMode)
                UpdateSyronAuraGeometry();
            UpdateFooterButtons();
        }

        private void ShowStep(int index, bool playVoice)
        {
            _currentStep = Mathf.Clamp(index, 0, AnuAiGuideTutorialCatalog.SpaceFlightStepCount - 1);
            var lang = LocalizationCatalog.ActiveLanguage;
            var ui = AnuAiGuideTutorialCatalog.GetSpaceFlightUiText(lang);
            var step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(_currentStep, lang);

            if (_stepCounterLbl != null)
                _stepCounterLbl.text = $"{ui.StepWord} {_currentStep + 1} / {AnuAiGuideTutorialCatalog.SpaceFlightStepCount}";

            var expr = _stepConfirmed[_currentStep] ? AnuAiGuideExpression.Proud : step.Expression;
            SetSyraaPortrait(expr);
            UpdateSyronAuraGeometry();

            if (_stepIllusFrame != null)
            {
                var illus = LoadTutorialTexture(step.IllustrationResourcePath);
                _stepIllusFrame.style.backgroundImage = illus != null ? new StyleBackground(illus) : StyleKeyword.Null;
            }
            if (_stepIconImg != null)
            {
                var icon = LoadTutorialTexture(step.IconResourcePath);
                _stepIconImg.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.Null;
            }
            if (_stepBadgeLbl != null) _stepBadgeLbl.text = step.KeyBadge;
            if (_stepTitleLbl != null) _stepTitleLbl.text = step.Title;

            _fullSpeechText = step.SpokenLine ?? string.Empty;
            _typedChars = playVoice ? 0f : _fullSpeechText.Length;
            ApplySpeechText();

            if (_sensBox != null)
                _sensBox.style.display = (_manualMode || _currentStep == 0) ? DisplayStyle.Flex : DisplayStyle.None;

            UpdatePracticeBar(step, ui);
            UpdateProgressSegments();
            UpdateFooterButtons();
            _stepEnterTime = Time.unscaledTime;

            if (playVoice)
            {
                var voiceSvc = VoiceLineService.EnsureGlobal();
                if (voiceSvc != null)
                {
                    _startedVoiceLine = true;
                    _lastSpokenLang = lang;
                    _hasSpokenLang = true;
                    voiceSvc.PlayLine(AnuAiGuideTutorialCatalog.GuideId, _fullSpeechText, step.AudioId);
                }
            }
        }

        private void SetSyraaPortrait(AnuAiGuideExpression expr)
        {
            if (_syraaPortraitImg == null) return;
            var tex = LoadTutorialTexture(AnuAiGuideTutorialCatalog.GetPortraitPath(expr));
            if (tex != null)
                _syraaPortraitImg.style.backgroundImage = new StyleBackground(tex);
        }

        private void MarkStepConfirmed(int index)
        {
            if (index < 0 || index >= _stepConfirmed.Length || _stepConfirmed[index]) return;
            _stepConfirmed[index] = true;
            if (index == _currentStep)
            {
                var lang = LocalizationCatalog.ActiveLanguage;
                var ui = AnuAiGuideTutorialCatalog.GetSpaceFlightUiText(lang);
                var step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(index, lang);
                SetSyraaPortrait(AnuAiGuideExpression.Proud);
                UpdatePracticeBar(step, ui);
                UpdateProgressSegments();
                _blurCoach?.FlashSuccess();
                MysticAudioRuntimeService.PlayGeneral("ui_confirm_chime", Vector3.zero, 0.7f, true);
            }
        }

        private void UpdatePracticeBar(SpaceFlightTutorialStepCopy step, SpaceFlightTutorialUiText ui)
        {
            if (_practiceBar == null || _practiceLbl == null) return;
            bool done = _stepConfirmed[step.Index];
            if (done)
            {
                string praise = string.IsNullOrEmpty(step.CompletePraise) ? ui.ManeuverDoneLabel : step.CompletePraise;
                praise = praise != null ? praise.TrimStart() : string.Empty;
                if (praise.StartsWith("\u2713 ", StringComparison.Ordinal))
                    praise = praise.Substring(2).TrimStart();
                else if (praise.StartsWith("\u2713", StringComparison.Ordinal))
                    praise = praise.Substring(1).TrimStart();

                if (_practiceIcon != null)
                {
                    var okTex = LoadTutorialTexture(IconCheckOkPath);
                    _practiceIcon.style.backgroundImage = okTex != null ? new StyleBackground(okTex) : StyleKeyword.Null;
                    _practiceIcon.style.width = 18;
                    _practiceIcon.style.height = 18;
                    _practiceIcon.style.opacity = 1f;
                    _practiceIcon.style.display = okTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
                _practiceLbl.text = praise;
                _practiceLbl.style.color = new Color(0.60f, 1.00f, 0.78f);
                _practiceBar.style.backgroundColor = new Color(10f / 255f, 42f / 255f, 28f / 255f, 0.92f);
                SetBorder(_practiceBar, 1f, new Color(0.28f, 0.96f, 0.62f, 0.56f), 10f);
            }
            else
            {
                if (_practiceIcon != null)
                {
                    var pendingTex = LoadTutorialTexture(IconQuickTune);
                    _practiceIcon.style.backgroundImage = pendingTex != null ? new StyleBackground(pendingTex) : StyleKeyword.Null;
                    _practiceIcon.style.width = 16;
                    _practiceIcon.style.height = 16;
                    _practiceIcon.style.opacity = 0.65f;
                    _practiceIcon.style.display = pendingTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
                string prefix = step.TriggerKind == SpaceFlightTutorialTriggerKind.None ? string.Empty : ui.ManeuverPendingLabel;
                _practiceLbl.text = prefix + step.PracticeHint;
                _practiceLbl.style.color = new Color(0.95f, 0.86f, 0.62f);
                _practiceBar.style.backgroundColor = ObsidianSurfaceBg;
                SetBorder(_practiceBar, 1f, ObsidianBorderGold, 10f);
            }
        }

        private void UpdateProgressSegments()
        {
            for (int i = 0; i < _progressSegs.Length; i++)
            {
                var seg = _progressSegs[i];
                if (seg == null) continue;
                if (i == _currentStep)
                {
                    seg.style.backgroundColor = TutorialAaaTheme.GoldBright;
                    seg.style.height = 6;
                }
                else if (_stepConfirmed[i])
                {
                    seg.style.backgroundColor = new Color(0.26f, 0.94f, 0.66f, 0.94f);
                    seg.style.height = 4;
                }
                else if (i < _currentStep)
                {
                    seg.style.backgroundColor = new Color(0.84f, 0.68f, 0.34f, 0.78f);
                    seg.style.height = 4;
                }
                else
                {
                    seg.style.backgroundColor = InactiveProgressSegColor;
                    seg.style.height = 4;
                }
            }
        }

        private void UpdateFooterButtons()
        {
            var ui = AnuAiGuideTutorialCatalog.GetSpaceFlightUiText(LocalizationCatalog.ActiveLanguage);
            string manualLabel = _manualMode ? ui.ManualToggleHide : ui.ManualToggleShow;
            if (_manualToggleLbl != null)
                _manualToggleLbl.text = manualLabel;
            else if (_manualToggleBtn != null)
                _manualToggleBtn.text = manualLabel;
            if (_prevBtn != null)
            {
                _prevBtn.text = ui.PrevLabel;
                _prevBtn.style.display = (!_manualMode && _currentStep > 0) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_nextBtnLbl != null)
            {
                bool isLast = _manualMode || _currentStep >= AnuAiGuideTutorialCatalog.SpaceFlightStepCount - 1;
                _nextBtnLbl.text = isLast ? ui.LaunchLabel : ui.NextLabel;
            }
        }

        private void RefreshLocalizedChrome()
        {
            var lang = LocalizationCatalog.ActiveLanguage;
            var ui = AnuAiGuideTutorialCatalog.GetSpaceFlightUiText(lang);
            if (_hdrKickerLbl != null) _hdrKickerLbl.text = ui.HeaderKicker;
            if (_hdrTitleLbl != null) _hdrTitleLbl.text = ui.HeaderTitle;
            if (_syraaRoleLbl != null) _syraaRoleLbl.text = AnuAiGuideTutorialCatalog.GetGuideRoleTitle(lang);
            if (_sensTitleLbl != null) _sensTitleLbl.text = ui.SensHeader;
            if (_voiceHintLbl != null) _voiceHintLbl.text = ui.VoiceHint;
            if (_skipBtn != null) _skipBtn.text = ui.SkipLabel;
            if (_settingsBtnLbl != null) _settingsBtnLbl.text = ui.OpenSettingsLabel;

            string replayTooltip = LocalizationCatalog.T("Clique para ouvir novamente", "Click to replay voice");
            if (_syraaPortraitFrame != null) _syraaPortraitFrame.tooltip = replayTooltip;
            if (_replayVoiceBtn != null) _replayVoiceBtn.tooltip = replayTooltip;

            string[] presetLabels = { ui.PresetSmooth, ui.PresetDefault, ui.PresetAgile, ui.PresetFighter };
            for (int i = 0; i < _presetBtns.Count && i < presetLabels.Length; i++)
                _presetBtns[i].Btn.text = presetLabels[i];

            string[] cTitles = { ui.Card1Title, ui.Card2Title, ui.Card3Title, ui.Card4Title };
            string[] cBodies = { ui.Card1Body, ui.Card2Body, ui.Card3Body, ui.Card4Body };
            for (int i = 0; i < 4; i++)
            {
                if (_manualCardTitles[i] != null) _manualCardTitles[i].text = cTitles[i];
                if (_manualCardBodies[i] != null) _manualCardBodies[i].text = cBodies[i];
            }
            UpdateFooterButtons();
            if (_isOpen && !_manualMode && (!_hasSpokenLang || _lastSpokenLang != lang))
            {
                ShowStep(_currentStep, playVoice: true);
            }
        }

        private void FinishTypewriter()
        {
            _typedChars = _fullSpeechText.Length;
            ApplySpeechText();
        }

        private void ApplySpeechText()
        {
            if (_stepSpeechLbl == null) return;
            _stepSpeechLbl.userData = PreLocalizedText.Marker;
            int n = Mathf.Clamp(Mathf.FloorToInt(_typedChars), 0, _fullSpeechText.Length);
            _stepSpeechLbl.text = n >= _fullSpeechText.Length
                ? _fullSpeechText
                : _fullSpeechText.Substring(0, n) + "<color=#00000000>" + _fullSpeechText.Substring(n) + "</color>";
        }

        // ---------------------------------------------------------------- Tick Loop & Live Practice

        private void StartTickLoop()
        {
            if (_backdrop == null) return;
            if (_tickItem == null)
                _tickItem = _backdrop.schedule.Execute(Tick).Every(TickIntervalMs);
            else
                _tickItem.Resume();
            if (_keyPollItem == null)
                _keyPollItem = _backdrop.schedule.Execute(PollKeyLatches).Every(0);
            else
                _keyPollItem.Resume();
        }

        private void PollKeyLatches()
        {
            if (!_isOpen) return;
            if (Time.unscaledTime - _stepEnterTime < StepInputGraceSec) return;
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close(markSeen: true);
                return;
            }
            if (_manualMode) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            PollLiveManeuver(kb, checkWasPressed: true);
        }

        private void LatchKeyState()
        {
            var kb = Keyboard.current;
            if (kb == null)
            {
                _prevEnterDown = _prevLeftDown = _prevRightDown = false;
                return;
            }
            _prevEnterDown = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            _prevLeftDown = kb.leftArrowKey.isPressed;
            _prevRightDown = kb.rightArrowKey.isPressed;
        }

        private void Tick()
        {
            if (!_isOpen) return;

            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _lastTickTime, 0f, 0.25f);
            _lastTickTime = now;

            // Language hot-switch safety
            if (LocalizationCatalog.ActiveLanguage != _builtLanguage)
            {
                _builtLanguage = LocalizationCatalog.ActiveLanguage;
                bool willReplay = _isOpen && !_manualMode && (!_hasSpokenLang || _lastSpokenLang != _builtLanguage);
                RefreshLocalizedChrome();
                if (!willReplay)
                    ShowStep(_currentStep, playVoice: false);
            }

            // Typewriter
            if (!_manualMode && _typedChars < _fullSpeechText.Length)
            {
                _typedChars = Mathf.Min(_fullSpeechText.Length, _typedChars + TypewriterCharsPerSec * dt);
                ApplySpeechText();
            }

            // Gentle breathing bob for SYRON portrait + rotating astrolabe aura + 9-bar neural equalizer
            bool speaking = !_manualMode && (_typedChars < _fullSpeechText.Length || (VoiceLineService.Instance != null && VoiceLineService.Instance.IsPlaying));
            if (!_manualMode)
            {
                if (_syraaPortraitImg != null)
                {
                    // Range 0..+3.5px keeps SYRON's torso tucked cleanly behind the gold nameplate bar with zero gap.
                    float bobY = (0.5f + 0.5f * Mathf.Sin(now * 1.55f)) * 3.5f;
                    _syraaPortraitImg.style.translate = new Translate(0f, bobY);
                }

                float speakBoost = speaking ? 1f : 0f;
                if (_auraAstroOuter != null)
                {
                    _auraAstroOuter.style.rotate = new Rotate(Angle.Degrees((now * 4.5f) % 360f));
                    float outerWave = 0.5f + 0.5f * Mathf.Sin(now * 1.1f);
                    _auraAstroOuter.style.opacity = Mathf.Clamp01(Mathf.Lerp(0.60f, 0.84f, outerWave) + speakBoost * 0.08f);
                }
                if (_auraAstroInner != null)
                {
                    _auraAstroInner.style.rotate = new Rotate(Angle.Degrees((-now * 7.5f) % 360f));
                    float innerWave = 0.5f + 0.5f * Mathf.Sin(now * 1.7f + 1.2f);
                    _auraAstroInner.style.opacity = Mathf.Clamp01(Mathf.Lerp(0.50f, 0.88f, innerWave) + speakBoost * 0.06f);
                }
                if (_auraNebula != null)
                {
                    float nebWave = Mathf.Sin(now * 1.35f);
                    float nebScale = 1.0f + nebWave * 0.045f + (speaking ? 0.025f * (0.5f + 0.5f * Mathf.Sin(now * 6.0f)) : 0f);
                    _auraNebula.style.scale = new Scale(new Vector3(nebScale, nebScale, 1f));
                    float nebAlphaWave = 0.5f + 0.5f * nebWave;
                    _auraNebula.style.opacity = Mathf.Clamp01(Mathf.Lerp(0.64f, 0.90f, nebAlphaWave) + speakBoost * 0.08f);
                }
            }
            for (int i = 0; i < _voiceBars.Length; i++)
            {
                var bar = _voiceBars[i];
                if (bar == null) continue;
                float centerWeight = 1f - Mathf.Abs(i - 4f) / 4.8f;
                float amp = speaking
                    ? (4.5f + (18f * centerWeight) * (0.28f + 0.72f * Mathf.Abs(Mathf.Sin(now * (7.2f + i * 1.65f) + i * 0.95f))))
                    : (3.5f + (4.5f * centerWeight) * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(now * 2.1f + i * 0.65f))));
                bar.style.height = amp;
                bar.style.backgroundColor = speaking
                    ? new Color(0.98f, 0.86f, 0.48f, 0.96f)
                    : new Color(0.84f, 0.68f, 0.34f, 0.48f);
            }

            // Keyboard navigation + live maneuver checks (close modal/ESC handled per-frame in PollKeyLatches)
            var kb = Keyboard.current;
            if (kb == null) return;

            bool enterDown = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            bool leftDown = kb.leftArrowKey.isPressed;
            bool rightDown = kb.rightArrowKey.isPressed;

            if (now - _stepEnterTime >= StepInputGraceSec)
            {
                if (enterDown && !_prevEnterDown)
                {
                    if (!_manualMode && _typedChars < _fullSpeechText.Length)
                        FinishTypewriter();
                    else
                        OnPrimaryButtonClicked();
                    LatchKeyState();
                    return;
                }
                if (!_manualMode)
                {
                    if (rightDown && !_prevRightDown && _currentStep < AnuAiGuideTutorialCatalog.SpaceFlightStepCount - 1)
                        GoToStep(_currentStep + 1);
                    else if (leftDown && !_prevLeftDown && _currentStep > 0)
                        GoToStep(_currentStep - 1);

                    PollLiveManeuver(kb, checkWasPressed: false);
                }
            }

            _prevEnterDown = enterDown;
            _prevLeftDown = leftDown;
            _prevRightDown = rightDown;
        }

        private static bool IsKeyTriggered(KeyControl key, bool checkWasPressed)
        {
            return key != null && (key.isPressed || (checkWasPressed && key.wasPressedThisFrame));
        }

        private void PollLiveManeuver(Keyboard kb, bool checkWasPressed = false)
        {
            if (_stepConfirmed[_currentStep]) return;
            var step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(_currentStep, LocalizationCatalog.ActiveLanguage);
            bool hit = false;
            switch (step.TriggerKind)
            {
                case SpaceFlightTutorialTriggerKind.Flight6Dof:
                    hit = IsKeyTriggered(kb.wKey, checkWasPressed)
                        || IsKeyTriggered(kb.aKey, checkWasPressed)
                        || IsKeyTriggered(kb.sKey, checkWasPressed)
                        || IsKeyTriggered(kb.dKey, checkWasPressed)
                        || IsKeyTriggered(kb.qKey, checkWasPressed)
                        || IsKeyTriggered(kb.eKey, checkWasPressed)
                        || IsKeyTriggered(kb.spaceKey, checkWasPressed)
                        || IsKeyTriggered(kb.leftCtrlKey, checkWasPressed)
                        || IsKeyTriggered(kb.rightCtrlKey, checkWasPressed);
                    break;
                case SpaceFlightTutorialTriggerKind.FreeCursor:
                    hit = IsKeyTriggered(kb.leftShiftKey, checkWasPressed)
                        || IsKeyTriggered(kb.rightShiftKey, checkWasPressed)
                        || IsKeyTriggered(kb.leftAltKey, checkWasPressed)
                        || IsKeyTriggered(kb.rightAltKey, checkWasPressed);
                    break;
                case SpaceFlightTutorialTriggerKind.Propulsion:
                    hit = IsKeyTriggered(kb.bKey, checkWasPressed)
                        || IsKeyTriggered(kb.xKey, checkWasPressed)
                        || IsKeyTriggered(kb.uKey, checkWasPressed);
                    break;
                case SpaceFlightTutorialTriggerKind.Arsenal:
                    hit = IsKeyTriggered(kb.digit1Key, checkWasPressed) || IsKeyTriggered(kb.numpad1Key, checkWasPressed)
                        || IsKeyTriggered(kb.digit2Key, checkWasPressed) || IsKeyTriggered(kb.numpad2Key, checkWasPressed)
                        || IsKeyTriggered(kb.digit3Key, checkWasPressed) || IsKeyTriggered(kb.numpad3Key, checkWasPressed)
                        || IsKeyTriggered(kb.digit4Key, checkWasPressed) || IsKeyTriggered(kb.numpad4Key, checkWasPressed)
                        || IsKeyTriggered(kb.digit5Key, checkWasPressed) || IsKeyTriggered(kb.numpad5Key, checkWasPressed)
                        || IsKeyTriggered(kb.digit6Key, checkWasPressed) || IsKeyTriggered(kb.numpad6Key, checkWasPressed)
                        || IsKeyTriggered(kb.digit7Key, checkWasPressed) || IsKeyTriggered(kb.numpad7Key, checkWasPressed)
                        || IsKeyTriggered(kb.hKey, checkWasPressed);
                    break;
                case SpaceFlightTutorialTriggerKind.Navigation:
                    hit = IsKeyTriggered(kb.mKey, checkWasPressed)
                        || IsKeyTriggered(kb.rKey, checkWasPressed)
                        || IsKeyTriggered(kb.vKey, checkWasPressed)
                        || IsKeyTriggered(kb.tabKey, checkWasPressed);
                    break;
                case SpaceFlightTutorialTriggerKind.FleetDock:
                    hit = IsKeyTriggered(kb.f1Key, checkWasPressed)
                        || IsKeyTriggered(kb.f2Key, checkWasPressed)
                        || IsKeyTriggered(kb.f3Key, checkWasPressed)
                        || IsKeyTriggered(kb.fKey, checkWasPressed);
                    break;
            }
            if (hit)
                MarkStepConfirmed(_currentStep);
        }

        // ---------------------------------------------------------------- Helpers

        private void UpdateResponsiveLayout()
        {
            if (_card == null) return;

            float w = 0f;
            float h = 0f;
            if (_cardShell != null)
            {
                var sr = _cardShell.contentRect;
                if (!float.IsNaN(sr.width) && sr.width > 100f) w = sr.width;
                if (!float.IsNaN(sr.height) && sr.height > 100f) h = sr.height;
            }
            var cr = _card.contentRect;
            float rw = _card.resolvedStyle.width;
            float rh = _card.resolvedStyle.height;
            if (!float.IsNaN(rw) && rw > 100f) w = rw;
            else if (w <= 100f && !float.IsNaN(cr.width) && cr.width > 100f) w = cr.width;
            if (!float.IsNaN(rh) && rh > 100f) h = rh;
            else if (h <= 100f && !float.IsNaN(cr.height) && cr.height > 100f) h = cr.height;

            if (w <= 100f || float.IsNaN(w)) w = DefaultCardWidth;
            if (h <= 100f || float.IsNaN(h)) h = DefaultCardHeight;

            bool isNarrow = w < 1180f;
            bool isCompactH = h < 660f;
            bool stackManual = w < 900f;

            float padX = Mathf.Clamp(w * 0.022f, 18f, 40f);
            float padTop = Mathf.Clamp(h * 0.036f, 26f, 40f);
            float padBottom = Mathf.Clamp(h * 0.026f, 18f, 28f);

            bool hasCleanFrame = LoadTutorialTexture(CleanModalFramePath) != null;
            bool hasLegacyFrame = !hasCleanFrame && LoadTutorialTexture(TutorialAaaTheme.ModalFramePath) != null;
            float effectivePadTop = hasLegacyFrame ? Mathf.Max(padTop, 76f) : padTop;

            _card.style.paddingLeft = padX;
            _card.style.paddingRight = padX;
            _card.style.paddingTop = effectivePadTop;
            _card.style.paddingBottom = padBottom;

            // Keep golden winged crest unstretched and astride the top border rail.
            bool showCrest = false;
            if (_modalCrest != null)
            {
                var crestTex = _modalCrest.image as Texture2D ?? LoadTutorialTexture(ModalCrestPath);
                if (hasCleanFrame && crestTex != null)
                {
                    if (_modalCrest.image == null) _modalCrest.image = crestTex;
                    if (crestTex.height > 0)
                        _crestAspect = Mathf.Clamp((float)crestTex.width / crestTex.height, 1.5f, 5.0f);
                    float crestH = Mathf.Clamp(h * 0.082f, 54f, 82f);
                    float crestW = crestH * _crestAspect;
                    _modalCrest.style.height = crestH;
                    _modalCrest.style.width = crestW;
                    _modalCrest.style.top = -2f;
                    _modalCrest.style.display = DisplayStyle.Flex;
                    showCrest = true;
                }
                else
                {
                    _modalCrest.style.display = DisplayStyle.None;
                }
            }
            if (_cardShell != null)
                _cardShell.style.paddingTop = showCrest ? 24 : 0;

            float usedChromeH = effectivePadTop + padBottom + (isCompactH ? 132f : 178f);
            float stageH = Mathf.Max(260f, h - usedChromeH);

            if (_syraaCol != null)
            {
                float colW = Mathf.Clamp(w * 0.265f, 260f, 480f);
                _syraaCol.style.width = colW;
                _syraaCol.style.marginRight = isNarrow ? 14f : 24f;
            }

            if (_stepIllusFrame != null)
            {
                _stepIllusFrame.style.height = Mathf.Clamp(stageH * 0.43f, 160f, 320f);
                _stepIllusFrame.style.marginBottom = isCompactH ? 12f : 16f;
            }

            if (_speechBox != null)
            {
                float spPadV = isCompactH ? 16f : 22f;
                float spPadH = isNarrow ? 20f : 26f;
                _speechBox.style.paddingTop = spPadV;
                _speechBox.style.paddingBottom = spPadV;
                _speechBox.style.paddingLeft = spPadH;
                _speechBox.style.paddingRight = spPadH;
                _speechBox.style.marginBottom = isCompactH ? 12f : 16f;
            }
            if (_practiceBar != null)
                _practiceBar.style.marginBottom = isCompactH ? 10f : 16f;

            float manualIllusH = Mathf.Clamp(stageH * 0.28f, 130f, 230f);
            for (int i = 0; i < _manualCardIllusFrames.Count; i++)
            {
                var illus = _manualCardIllusFrames[i];
                if (illus != null) illus.style.height = manualIllusH;
            }
            ApplyManualRowLayout(_manualGridRow1, stackManual);
            ApplyManualRowLayout(_manualGridRow2, stackManual);
            for (int i = 0; i < _manualCards.Count; i++)
            {
                var mc = _manualCards[i];
                if (mc == null) continue;
                bool isLeftCol = (i % 2) == 0;
                if (stackManual)
                {
                    mc.style.flexBasis = StyleKeyword.Auto;
                    mc.style.flexGrow = 0;
                    mc.style.width = Length.Percent(100);
                    mc.style.marginRight = 0f;
                    mc.style.marginBottom = 12f;
                }
                else
                {
                    mc.style.flexBasis = 0;
                    mc.style.flexGrow = 1;
                    mc.style.width = StyleKeyword.Auto;
                    mc.style.marginRight = isLeftCol ? 16f : 0f;
                    mc.style.marginBottom = 0f;
                }
            }

            float hdrTitleSize = isNarrow ? 19f : Mathf.Clamp(w * 0.015f, 22f, 27f);
            float stepTitleSize = isNarrow ? 19f : Mathf.Clamp(w * 0.015f, 22f, 27f);
            float speechSize = isCompactH ? 15f : Mathf.Clamp(w * 0.010f, 16f, 18.5f);
            float practiceSize = isCompactH ? 12.5f : 14f;
            float cardTitleSize = Mathf.Clamp(w * 0.010f, 15f, 18f);
            float cardBodySize = Mathf.Clamp(w * 0.008f, 13f, 14.5f);

            if (_hdrTitleLbl != null) _hdrTitleLbl.style.fontSize = hdrTitleSize;
            if (_stepTitleLbl != null) _stepTitleLbl.style.fontSize = stepTitleSize;
            if (_stepSpeechLbl != null) _stepSpeechLbl.style.fontSize = speechSize;
            if (_practiceLbl != null) _practiceLbl.style.fontSize = practiceSize;
            for (int i = 0; i < _manualCardTitles.Length; i++)
                if (_manualCardTitles[i] != null) _manualCardTitles[i].style.fontSize = cardTitleSize;
            for (int i = 0; i < _manualCardBodies.Length; i++)
                if (_manualCardBodies[i] != null) _manualCardBodies[i].style.fontSize = cardBodySize;

            if (_hdr != null)
            {
                bool wrapHdr = w < 860f;
                _hdr.style.flexWrap = wrapHdr ? Wrap.Wrap : Wrap.NoWrap;
                _hdr.style.marginBottom = isCompactH ? 8f : 12f;
                _hdr.style.paddingBottom = isCompactH ? 8f : 12f;
                if (_hdrRightCluster != null)
                {
                    _hdrRightCluster.style.marginTop = wrapHdr ? 8f : 0f;
                    _hdrRightCluster.style.flexWrap = w < 640f ? Wrap.Wrap : Wrap.NoWrap;
                }
            }
            if (_manualToggleBtn != null)
                _manualToggleBtn.style.minWidth = isNarrow ? 172f : 228f;

            if (_footer != null)
            {
                bool wrapFooter = w < 1100f;
                _footer.style.flexWrap = wrapFooter ? Wrap.Wrap : Wrap.NoWrap;
                _footer.style.paddingTop = isCompactH ? 8f : 12f;
                if (_footerLeftGroup != null)
                {
                    _footerLeftGroup.style.marginBottom = wrapFooter ? 8f : 0f;
                    _footerLeftGroup.style.marginRight = wrapFooter ? 0f : 16f;
                }
                if (_footerRightGroup != null)
                {
                    _footerRightGroup.style.flexWrap = w < 780f ? Wrap.Wrap : Wrap.NoWrap;
                    _footerRightGroup.style.justifyContent = wrapFooter ? Justify.FlexEnd : Justify.FlexStart;
                    _footerRightGroup.style.width = wrapFooter ? Length.Percent(100) : StyleKeyword.Auto;
                }
            }
            if (_settingsBtn != null)
                _settingsBtn.style.minWidth = isNarrow ? 186f : 236f;
            if (_prevBtn != null)
                _prevBtn.style.minWidth = isNarrow ? 112f : 132f;
            if (_nextBtn != null)
                _nextBtn.style.minWidth = isNarrow ? 180f : 238f;

            if (!_manualMode)
                UpdateSyronAuraGeometry();
        }

        private static void ApplyManualRowLayout(VisualElement row, bool stack)
        {
            if (row == null) return;
            row.style.flexDirection = stack ? FlexDirection.Column : FlexDirection.Row;
            row.style.marginBottom = stack ? 0f : 16f;
        }

        private void SyncSensitivityWidgets()
        {
            float s = GameSettingsManager.SpaceShipSensitivity;
            if (_sensSlider != null) _sensSlider.SetValueWithoutNotify(s);
            if (_sensValLbl != null) _sensValLbl.text = $"{s:0.00}×";
            for (int i = 0; i < _presetBtns.Count; i++)
            {
                var (pv, btn) = _presetBtns[i];
                bool active = Mathf.Abs(s - pv) < 0.08f;
                btn.style.backgroundColor = active ? PresetActiveBg : PresetInactiveBg;
                btn.style.color = active ? new Color(1.00f, 0.94f, 0.76f) : new Color(0.84f, 0.80f, 0.72f);
                SetBorder(btn, 1f, active ? PresetActiveBorder : PresetInactiveBorder, 8f);
            }
        }

        private void ReplayCurrentStepVoice()
        {
            if (!_isOpen || _manualMode) return;
            var lang = LocalizationCatalog.ActiveLanguage;
            var step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(_currentStep, lang);
            var voiceSvc = VoiceLineService.EnsureGlobal();
            if (voiceSvc != null)
            {
                _startedVoiceLine = true;
                _lastSpokenLang = lang;
                _hasSpokenLang = true;
                voiceSvc.PlayLine(AnuAiGuideTutorialCatalog.GuideId, step.SpokenLine ?? string.Empty, step.AudioId);
            }
            _lastTickTime = Time.unscaledTime;
        }

        private void UpdateSyronAuraGeometry()
        {
            if (_syraaPortraitFrame == null) return;
            var cr = _syraaPortraitFrame.contentRect;
            float contentW = cr.width;
            float contentH = cr.height;
            if (float.IsNaN(contentW) || float.IsNaN(contentH) || contentW <= 1f || contentH <= 1f) return;

            float fitW, fitH;
            if (contentW / contentH > SyronPortraitAspect)
            {
                fitH = contentH;
                fitW = contentH * SyronPortraitAspect;
            }
            else
            {
                fitW = contentW;
                fitH = contentW / SyronPortraitAspect;
            }

            // _auraStage fills the padding box; contentRect is relative to the border box.
            float borderL = float.IsNaN(_syraaPortraitFrame.resolvedStyle.borderLeftWidth) ? 0f : _syraaPortraitFrame.resolvedStyle.borderLeftWidth;
            float borderT = float.IsNaN(_syraaPortraitFrame.resolvedStyle.borderTopWidth) ? 0f : _syraaPortraitFrame.resolvedStyle.borderTopWidth;
            float originX = cr.x - borderL;
            float originY = cr.y - borderT;
            float fitX = originX + (contentW - fitW) * 0.5f;
            // Dock SYRON flush onto the nameplate pedestal so tall viewports never leave him floating.
            float fitY = originY + (contentH - fitH);

            if (_syraaPortraitImg != null)
            {
                _syraaPortraitImg.style.left = fitX;
                _syraaPortraitImg.style.top = fitY;
                _syraaPortraitImg.style.right = StyleKeyword.Auto;
                _syraaPortraitImg.style.bottom = StyleKeyword.Auto;
                _syraaPortraitImg.style.width = fitW;
                _syraaPortraitImg.style.height = fitH;
            }

            float haloCenterX = fitX + fitW * 0.499f;
            float haloCenterY = fitY + fitH * 0.257f;

            PlaceCenteredSquare(_auraNebula, haloCenterX, haloCenterY, fitW * 1.24f);
            PlaceCenteredSquare(_auraAstroOuter, haloCenterX, haloCenterY, fitW * 1.06f);
            PlaceCenteredSquare(_auraAstroInner, haloCenterX, haloCenterY, fitW * 0.90f);
        }

        private static void PlaceCenteredSquare(VisualElement el, float cx, float cy, float size)
        {
            if (el == null) return;
            float half = size * 0.5f;
            el.style.width = size;
            el.style.height = size;
            el.style.left = cx - half;
            el.style.top = cy - half;
            el.style.display = DisplayStyle.Flex;
        }

        private static Image CreateAuraLayer(string name, string texPath)
        {
            var img = new Image
            {
                name = name,
                image = LoadTutorialTexture(texPath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.style.position = Position.Absolute;
            img.style.width = 0;
            img.style.height = 0;
            img.style.display = DisplayStyle.None;
            img.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            return img;
        }

        private void StyleSensitivitySlider()
        {
            if (_sensSlider == null) return;
            var tracker = _sensSlider.Q("unity-tracker");
            if (tracker != null)
            {
                tracker.style.height = 6;
                tracker.style.top = Length.Percent(50);
                tracker.style.marginTop = -3;
                tracker.style.backgroundColor = ObsidianDeepBg;
                SetBorder(tracker, 1f, ObsidianBorderGold, 3f);
            }

            var draggerBorder = _sensSlider.Q("unity-dragger-border");
            if (draggerBorder != null)
            {
                draggerBorder.style.backgroundColor = Color.clear;
                SetBorder(draggerBorder, 0f, Color.clear, 0f);
            }

            var dragger = _sensSlider.Q("unity-dragger");
            if (dragger != null)
            {
                dragger.style.width = 16;
                dragger.style.height = 16;
                dragger.style.top = Length.Percent(50);
                dragger.style.marginTop = -8;
                dragger.style.rotate = new Rotate(Angle.Degrees(0));
                dragger.style.backgroundColor = TutorialAaaTheme.GoldBright;
                SetBorder(dragger, 1f, new Color(0.98f, 0.96f, 0.86f, 0.92f), 8f);
            }
        }

        private static void ApplyCleanSlatePlateButton(Button btn, float height, float minWidth, float padLR, float sliceScale, bool subtle = false, Label labelTarget = null)
        {
            if (btn == null) return;
            const float sliceLR = 46f;
            const float sliceTB = 30f;
            float safePadLR = Mathf.Max(padLR, Mathf.Ceil(sliceLR * sliceScale + 6f));
            Color idleText = subtle ? SubtleSlateTextColor : SlateTextColor;
            Color hoverText = subtle ? SubtleSlateHoverTextColor : SlateHoverTextColor;

            btn.AddToClassList("pd-has-art-bg");
            btn.style.width = StyleKeyword.Auto;
            btn.style.flexShrink = 0;
            btn.style.height = height;
            btn.style.minHeight = height;
            btn.style.minWidth = minWidth;
            btn.style.paddingLeft = safePadLR;
            btn.style.paddingRight = safePadLR;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.color = idleText;

            var tex = LoadTutorialTexture(BtnSlatePlatePath);
            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.backgroundColor = Color.clear;
                btn.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                btn.style.unitySliceLeft = (int)sliceLR;
                btn.style.unitySliceRight = (int)sliceLR;
                btn.style.unitySliceTop = (int)sliceTB;
                btn.style.unitySliceBottom = (int)sliceTB;
                btn.style.unitySliceScale = sliceScale;
                SetBorder(btn, 0f, Color.clear, 0f);
                Color idleTint = subtle ? new Color(0.86f, 0.84f, 0.80f, 0.88f) : Color.white;
                Color hoverTint = subtle ? new Color(1.06f, 1.04f, 1.00f, 1f) : new Color(1.12f, 1.10f, 1.04f, 1f);
                Color downTint = subtle ? new Color(0.78f, 0.76f, 0.72f, 0.96f) : new Color(0.86f, 0.84f, 0.80f, 1f);
                btn.style.unityBackgroundImageTintColor = idleTint;
                AttachCleanHoverFx(btn, idleTint, hoverTint, downTint, hoverScale: 1.02f, downScale: 0.975f, idleTextColor: idleText, hoverTextColor: hoverText, labelTarget: labelTarget);
            }
            else
            {
                btn.style.backgroundColor = subtle
                    ? ObsidianDeepBg
                    : ObsidianSurfaceBg;
                SetBorder(btn, 1f, new Color(0.84f, 0.68f, 0.34f, subtle ? 0.34f : 0.52f), 8f);
                AttachCleanHoverFx(btn, Color.white, Color.white, Color.white, hoverScale: 1.02f, downScale: 0.975f, idleTextColor: idleText, hoverTextColor: hoverText, labelTarget: labelTarget);
            }
        }

        private static void ApplyCleanGoldPlateButton(Button btn, float height, float minWidth, float padLR, float sliceScale)
        {
            if (btn == null) return;
            const float sliceLR = 50f;
            const float sliceTB = 30f;
            float safePadLR = Mathf.Max(padLR, Mathf.Ceil(sliceLR * sliceScale + 6f));

            btn.AddToClassList("pd-has-art-bg");
            btn.style.width = StyleKeyword.Auto;
            btn.style.flexShrink = 0;
            btn.style.height = height;
            btn.style.minHeight = height;
            btn.style.minWidth = minWidth;
            btn.style.paddingLeft = safePadLR;
            btn.style.paddingRight = safePadLR;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.color = GoldPlateInkColor;

            var tex = LoadTutorialTexture(BtnGoldPlatePath);
            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.backgroundColor = Color.clear;
                btn.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                btn.style.unitySliceLeft = (int)sliceLR;
                btn.style.unitySliceRight = (int)sliceLR;
                btn.style.unitySliceTop = (int)sliceTB;
                btn.style.unitySliceBottom = (int)sliceTB;
                btn.style.unitySliceScale = sliceScale;
                SetBorder(btn, 0f, Color.clear, 0f);
                Color idleTint = Color.white;
                Color hoverTint = new Color(1.09f, 1.06f, 0.98f, 1f);
                Color downTint = new Color(0.88f, 0.84f, 0.76f, 1f);
                btn.style.unityBackgroundImageTintColor = idleTint;
                AttachCleanHoverFx(btn, idleTint, hoverTint, downTint, hoverScale: 1.02f, downScale: 0.975f, idleTextColor: GoldPlateInkColor, hoverTextColor: GoldPlateInkColor);
            }
            else
            {
                btn.style.backgroundColor = new Color(0.92f, 0.72f, 0.24f, 0.98f);
                SetBorder(btn, 1f, TutorialAaaTheme.GoldBright, 8f);
                AttachCleanHoverFx(btn, Color.white, Color.white, Color.white, hoverScale: 1.02f, downScale: 0.975f, idleTextColor: GoldPlateInkColor, hoverTextColor: GoldPlateInkColor);
            }
        }

        private static void AttachCleanHoverFx(
            Button btn,
            Color idleTint,
            Color hoverTint,
            Color downTint,
            float hoverScale = 1.02f,
            float downScale = 0.975f,
            Color? idleTextColor = null,
            Color? hoverTextColor = null,
            Label labelTarget = null)
        {
            if (btn == null || btn.ClassListContains("pd-tut-clean-hover-wired")) return;
            btn.AddToClassList("pd-tut-clean-hover-wired");
            bool hovered = false;
            btn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                hovered = true;
                btn.style.unityBackgroundImageTintColor = hoverTint;
                btn.style.scale = new Scale(new Vector3(hoverScale, hoverScale, 1f));
                if (hoverTextColor.HasValue)
                {
                    btn.style.color = hoverTextColor.Value;
                    if (labelTarget != null) labelTarget.style.color = hoverTextColor.Value;
                }
            });
            btn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                hovered = false;
                btn.style.unityBackgroundImageTintColor = idleTint;
                btn.style.scale = new Scale(Vector3.one);
                if (idleTextColor.HasValue)
                {
                    btn.style.color = idleTextColor.Value;
                    if (labelTarget != null) labelTarget.style.color = idleTextColor.Value;
                }
            });
            btn.RegisterCallback<PointerDownEvent>(_ =>
            {
                btn.style.unityBackgroundImageTintColor = downTint;
                btn.style.scale = new Scale(new Vector3(downScale, downScale, 1f));
                if (idleTextColor.HasValue)
                {
                    btn.style.color = idleTextColor.Value;
                    if (labelTarget != null) labelTarget.style.color = idleTextColor.Value;
                }
            });
            btn.RegisterCallback<PointerUpEvent>(_ =>
            {
                btn.style.unityBackgroundImageTintColor = hovered ? hoverTint : idleTint;
                btn.style.scale = hovered ? new Scale(new Vector3(hoverScale, hoverScale, 1f)) : new Scale(Vector3.one);
                if (hovered && hoverTextColor.HasValue)
                {
                    btn.style.color = hoverTextColor.Value;
                    if (labelTarget != null) labelTarget.style.color = hoverTextColor.Value;
                }
                else if (!hovered && idleTextColor.HasValue)
                {
                    btn.style.color = idleTextColor.Value;
                    if (labelTarget != null) labelTarget.style.color = idleTextColor.Value;
                }
            });
            void ResetToIdle()
            {
                hovered = false;
                btn.style.unityBackgroundImageTintColor = idleTint;
                btn.style.scale = new Scale(Vector3.one);
                if (idleTextColor.HasValue)
                {
                    btn.style.color = idleTextColor.Value;
                    if (labelTarget != null) labelTarget.style.color = idleTextColor.Value;
                }
            }
            btn.RegisterCallback<PointerCancelEvent>(_ => ResetToIdle());
            btn.RegisterCallback<PointerCaptureOutEvent>(_ => ResetToIdle());
        }

        private VisualElement CreateTipCard(int cardIdx, string badge, Color badgeColor, string iconPath, string illustrationPath, float marginRight)
        {
            var card = new VisualElement();
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.marginRight = marginRight;
            card.style.backgroundColor = ObsidianSurfaceBg;
            SetBorder(card, 1f, ObsidianBorderGold, 12f);
            card.style.paddingLeft = 18; card.style.paddingRight = 18;
            card.style.paddingTop = 16; card.style.paddingBottom = 18;
            _manualCards.Add(card);

            var illusTex = LoadTutorialTexture(illustrationPath);
            if (illusTex != null)
            {
                var illusFrame = new VisualElement { name = "SpaceTutCardIllus", pickingMode = PickingMode.Ignore };
                illusFrame.style.height = 200;
                illusFrame.style.marginBottom = 12;
                illusFrame.style.overflow = Overflow.Hidden;
                illusFrame.style.backgroundImage = new StyleBackground(illusTex);
                illusFrame.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                SetBorder(illusFrame, 1f, new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.34f), 10f);
                card.Add(illusFrame);
                _manualCardIllusFrames.Add(illusFrame);
            }

            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 10;

            var iconMedallion = CreateIconMedallion(iconPath, 42f, badgeColor, "SpaceTutCardIcon");
            iconMedallion.style.marginRight = 12;
            iconMedallion.style.flexShrink = 0;
            headerRow.Add(iconMedallion);

            var titleStack = new VisualElement();
            titleStack.style.flexDirection = FlexDirection.Column;
            titleStack.style.flexGrow = 1;
            titleStack.style.minWidth = 0;

            var pill = new Label(badge);
            pill.userData = PreLocalizedText.Marker;
            pill.style.alignSelf = Align.FlexStart;
            pill.style.fontSize = 10.5f;
            pill.style.unityFontStyleAndWeight = FontStyle.Bold;
            pill.style.letterSpacing = 0.8f;
            pill.style.color = badgeColor;
            pill.style.backgroundColor = new Color(badgeColor.r * 0.16f, badgeColor.g * 0.16f, badgeColor.b * 0.16f, 0.94f);
            pill.style.paddingLeft = 9; pill.style.paddingRight = 9;
            pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
            pill.style.borderTopLeftRadius = pill.style.borderTopRightRadius =
                pill.style.borderBottomLeftRadius = pill.style.borderBottomRightRadius = 5;
            pill.style.marginBottom = 4;

            var tLbl = new Label();
            tLbl.userData = PreLocalizedText.Marker;
            tLbl.style.fontSize = 17.5f;
            tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tLbl.style.color = new Color(0.98f, 0.95f, 0.88f);
            tLbl.style.whiteSpace = WhiteSpace.Normal;
            _manualCardTitles[cardIdx] = tLbl;

            titleStack.Add(pill);
            titleStack.Add(tLbl);
            headerRow.Add(titleStack);
            card.Add(headerRow);

            var bLbl = new Label();
            bLbl.userData = PreLocalizedText.Marker;
            bLbl.style.fontSize = 14f;
            bLbl.style.color = new Color(0.86f, 0.83f, 0.76f);
            bLbl.style.whiteSpace = WhiteSpace.Normal;
            _manualCardBodies[cardIdx] = bLbl;
            card.Add(bLbl);

            return card;
        }

        private static VisualElement CreateRow(float marginBottom)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Stretch;
            r.style.marginBottom = marginBottom;
            return r;
        }

        private static void SetBorder(VisualElement el, float width, Color color, float radius)
        {
            el.style.borderTopWidth = el.style.borderBottomWidth =
                el.style.borderLeftWidth = el.style.borderRightWidth = width;
            el.style.borderTopColor = el.style.borderBottomColor =
                el.style.borderLeftColor = el.style.borderRightColor = color;
            el.style.borderTopLeftRadius = el.style.borderTopRightRadius =
                el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = radius;
        }

        private static VisualElement CreateIconMedallion(string iconPath, float sizePx, Color accent, string name)
        {
            var box = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            box.style.width = sizePx;
            box.style.height = sizePx;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = ObsidianDeepBg;
            SetBorder(box, 1f, new Color(accent.r, accent.g, accent.b, 0.52f), sizePx * 0.24f);

            var img = new VisualElement { pickingMode = PickingMode.Ignore };
            float inner = sizePx * 0.80f;
            img.style.width = inner;
            img.style.height = inner;
            img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            var tex = LoadTutorialTexture(iconPath);
            if (tex != null)
                img.style.backgroundImage = new StyleBackground(tex);
            box.Add(img);
            return box;
        }

        private static VisualElement CreateInlineIcon(string iconPath, float sizePx, string name)
        {
            var tex = LoadTutorialTexture(iconPath);
            if (tex == null) return null;
            var img = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            img.style.width = sizePx;
            img.style.height = sizePx;
            img.style.flexShrink = 0;
            img.style.backgroundImage = new StyleBackground(tex);
            img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            return img;
        }

        private static Label PopulateIconButtonContent(
            Button btn,
            string iconPath,
            float iconSizePx,
            string labelText,
            float fontSize,
            Color textColor)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.style.flexGrow = 1;
            row.style.flexShrink = 0;

            var icon = CreateInlineIcon(iconPath, iconSizePx, btn.name + "_Icon");
            if (icon != null)
            {
                icon.style.marginRight = 8;
                row.Add(icon);
            }

            var lbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
            lbl.userData = PreLocalizedText.Marker;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textColor;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(lbl);

            btn.Add(row);
            return lbl;
        }
    }
}
