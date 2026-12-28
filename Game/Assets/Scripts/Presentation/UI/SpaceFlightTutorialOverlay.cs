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

        private const float SyronPortraitAspect = 640f / 853f;
        private const float PortraitPadTop = 10f;
        private const float PortraitPadSide = 6f;
        private const float PortraitPadBottom = 0f;
        private const int VoiceBarCount = 9;

        private static readonly Color SlateTextColor = new Color(0xE2 / 255f, 0xF2 / 255f, 1.00f);
        private static readonly Color SubtleSlateTextColor = new Color(0xC8 / 255f, 0xDC / 255f, 0xF2 / 255f);
        private static readonly Color GoldPlateInkColor = new Color(0x18 / 255f, 0x0F / 255f, 0x02 / 255f);
        private static readonly Color PresetActiveBg = new Color(24f / 255f, 104f / 255f, 152f / 255f, 0.95f);
        private static readonly Color PresetActiveBorder = new Color(239f / 255f, 200f / 255f, 107f / 255f, 0.88f);
        private static readonly Color PresetInactiveBg = new Color(10f / 255f, 22f / 255f, 42f / 255f, 0.90f);
        private static readonly Color PresetInactiveHoverBg = new Color(16f / 255f, 42f / 255f, 74f / 255f, 0.94f);
        private static readonly Color PresetInactiveBorder = new Color(68f / 255f, 118f / 255f, 168f / 255f, 0.38f);
        private static readonly Color PresetInactiveHoverBorder = new Color(108f / 255f, 196f / 255f, 240f / 255f, 0.68f);

        private static readonly Dictionary<string, Texture2D> _texCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private readonly VisualElement _hostRoot;
        private readonly Action _onOpenSettings;
        private readonly Action _onClosed;

        private VisualElement _backdrop;
        private TutorialSpotlightCoach _blurCoach;
        private VisualElement _card;

        // Header
        private Label _hdrKickerLbl;
        private Label _hdrTitleLbl;
        private Label _stepCounterLbl;
        private Button _manualToggleBtn;
        private Label _manualToggleLbl;
        private readonly VisualElement[] _progressSegs = new VisualElement[AnuAiGuideTutorialCatalog.SpaceFlightStepCount];

        // View modes
        private VisualElement _guidedStage;
        private ScrollView _manualScroll;

        // SYRON Column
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
        private Label _voiceHintLbl;
        private Button _skipBtn;
        private Button _settingsBtn;
        private Label _settingsBtnLbl;
        private Button _prevBtn;
        private Button _nextBtn;
        private Label _nextBtnLbl;

        // State
        private bool _isOpen;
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
        private bool _prevEscDown;
        private bool _prevLeftDown;
        private bool _prevRightDown;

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

            RefreshLocalizedChrome();
            ApplyViewMode();
            SyncSensitivityWidgets();

            _isOpen = true;
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            _blurCoach?.SetBackdropBlurOnly(true);
            TutorialAaaTheme.PlayCardEntranceAnimation(_card);

            ShowStep(0, playVoice: true);
            LatchKeyState();
            _lastTickTime = Time.unscaledTime;
            StartTickLoop();

            UIInputBlocker.RegisterPickArea(_backdrop);
            UIInputBlocker.SetModalOpen(ModalOwnerId, true);
            InvulnerabilityGuard.SetActive(ModalOwnerId, true, InvulnerabilityReason.Tutorial);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, true);
            SfxBus.RaisePanel("space_flight_tutorial", true);
        }

        public void Close(bool markSeen = true)
        {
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
            UIInputBlocker.SetModalOpen(ModalOwnerId, false);
            InvulnerabilityGuard.Release(ModalOwnerId);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
            if (wasOpen)
            {
                SfxBus.RaisePanel("space_flight_tutorial", false);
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
            _backdrop.style.backgroundColor = new Color(0.006f, 0.014f, 0.036f, 0.56f);
            _backdrop.style.alignItems = Align.Center;
            _backdrop.style.justifyContent = Justify.Center;
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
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

            _card = new VisualElement { name = "SpaceFlightTutorialCard" };
            _card.style.width = 1480;
            _card.style.maxWidth = Length.Percent(95);
            _card.style.maxHeight = Length.Percent(94);
            _card.style.minHeight = 420;
            _card.style.flexDirection = FlexDirection.Column;
            TutorialAaaTheme.ApplyModalFrame(_card, TutorialAaaTheme.CyanGlow, compact: false);

            BuildHeader();
            BuildProgressBar();
            BuildGuidedStage();
            BuildManualOverview();
            BuildFooter();

            _backdrop.Add(_card);
            _hostRoot.Add(_backdrop);

            RefreshLocalizedChrome();
            ApplyViewMode();
            SyncSensitivityWidgets();
        }

        private void BuildHeader()
        {
            var hdr = new VisualElement { name = "SpaceTutorialHeader" };
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 10;
            hdr.style.paddingBottom = 10;
            hdr.style.borderBottomWidth = 1f;
            hdr.style.borderBottomColor = new Color(0.92f, 0.76f, 0.36f, 0.34f);
            hdr.style.flexShrink = 0;

            var titleWrap = new VisualElement();
            titleWrap.style.flexDirection = FlexDirection.Row;
            titleWrap.style.alignItems = Align.Center;
            titleWrap.style.flexShrink = 1;
            titleWrap.style.minWidth = 0;

            var crestWrap = CreateIconMedallion(IconFlight6Dof, 46f, TutorialAaaTheme.CyanGlow, "SpaceTutorialHeaderCrest");
            crestWrap.style.marginRight = 12;
            crestWrap.style.flexShrink = 0;
            titleWrap.Add(crestWrap);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.minWidth = 0;

            _hdrKickerLbl = new Label { name = "SpaceTutorialHeaderKicker" };
            _hdrKickerLbl.userData = PreLocalizedText.Marker;
            _hdrKickerLbl.style.fontSize = 10.5f;
            _hdrKickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hdrKickerLbl.style.letterSpacing = 1.5f;
            _hdrKickerLbl.style.color = TutorialAaaTheme.CyanGlow;

            _hdrTitleLbl = new Label { name = "SpaceTutorialHeaderTitle" };
            _hdrTitleLbl.userData = PreLocalizedText.Marker;
            _hdrTitleLbl.style.fontSize = 21.5f;
            _hdrTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hdrTitleLbl.style.color = TutorialAaaTheme.GoldBright;
            _hdrTitleLbl.style.marginTop = 1;

            titleCol.Add(_hdrKickerLbl);
            titleCol.Add(_hdrTitleLbl);
            titleWrap.Add(titleCol);

            var rightCluster = new VisualElement();
            rightCluster.style.flexDirection = FlexDirection.Row;
            rightCluster.style.alignItems = Align.Center;
            rightCluster.style.flexShrink = 0;

            _manualToggleBtn = new Button(ToggleManualMode) { name = "SpaceTutorialManualToggleBtn", text = string.Empty, focusable = false };
            ApplyCleanSlatePlateButton(_manualToggleBtn, height: 40f, minWidth: 238f, padLR: 22f, sliceScale: 0.36f);
            _manualToggleBtn.style.marginRight = 10;
            _manualToggleBtn.userData = PreLocalizedText.Marker;
            _manualToggleLbl = PopulateIconButtonContent(
                _manualToggleBtn, IconManualGridPath, 18f, string.Empty, 11.5f, SlateTextColor);
            _manualToggleLbl.style.whiteSpace = WhiteSpace.NoWrap;
            rightCluster.Add(_manualToggleBtn);

            _stepCounterLbl = new Label { name = "SpaceTutorialStepCounter" };
            _stepCounterLbl.userData = PreLocalizedText.Marker;
            _stepCounterLbl.style.height = 36f;
            _stepCounterLbl.style.fontSize = 12f;
            _stepCounterLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepCounterLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _stepCounterLbl.style.color = TutorialAaaTheme.GoldBright;
            _stepCounterLbl.style.backgroundColor = new Color(8f / 255f, 18f / 255f, 38f / 255f, 0.92f);
            _stepCounterLbl.style.paddingLeft = 13; _stepCounterLbl.style.paddingRight = 13;
            _stepCounterLbl.style.paddingTop = 0; _stepCounterLbl.style.paddingBottom = 0;
            SetBorder(_stepCounterLbl, 1f, new Color(0.94f, 0.78f, 0.34f, 0.48f), 7f);
            _stepCounterLbl.style.marginRight = 10;
            _stepCounterLbl.style.flexShrink = 0;
            rightCluster.Add(_stepCounterLbl);

            var closeX = new Button(() => Close(markSeen: true)) { name = "SpaceTutorialCloseX", text = string.Empty, focusable = false };
            closeX.style.width = 40; closeX.style.height = 40;
            closeX.style.minWidth = 40; closeX.style.minHeight = 40;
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
                closeX.style.color = new Color(0.94f, 0.97f, 1.00f);
                closeX.style.backgroundColor = new Color(0.10f, 0.16f, 0.28f, 0.94f);
                SetBorder(closeX, 1.2f, new Color(0.92f, 0.76f, 0.36f, 0.56f), 10f);
            }
            rightCluster.Add(closeX);

            hdr.Add(titleWrap);
            hdr.Add(rightCluster);
            _card.Add(hdr);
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
                seg.style.backgroundColor = new Color(0.18f, 0.28f, 0.44f, 0.56f);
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
            var syraaCol = new VisualElement { name = "SpaceTutorialSyraaColumn" };
            syraaCol.style.width = 396;
            syraaCol.style.maxWidth = Length.Percent(34);
            syraaCol.style.flexShrink = 0;
            syraaCol.style.marginRight = 18;
            syraaCol.style.flexDirection = FlexDirection.Column;
            syraaCol.style.justifyContent = Justify.FlexEnd;
            syraaCol.style.backgroundColor = new Color(0.015f, 0.036f, 0.088f, 0.96f);
            SetBorder(syraaCol, 1.2f, new Color(0.88f, 0.72f, 0.36f, 0.46f), 14f);
            syraaCol.style.overflow = Overflow.Hidden;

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
                syraaCol.Add(cardBg);
            }

            string replayTooltip = LocalizationCatalog.T("Clique para ouvir novamente", "Click to replay voice");
            _syraaPortraitFrame = new VisualElement
            {
                name = "SpaceTutorialSyraaPortraitFrame",
                pickingMode = PickingMode.Position,
                tooltip = replayTooltip
            };
            _syraaPortraitFrame.style.flexGrow = 1;
            _syraaPortraitFrame.style.minHeight = 290;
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
            syraaCol.Add(_syraaPortraitFrame);

            // Sculpted nameplate docked at foot of portrait pedestal
            var nameplate = new VisualElement { name = "SpaceTutorialSyraaNameplate" };
            nameplate.style.flexShrink = 0;
            nameplate.style.flexDirection = FlexDirection.Row;
            nameplate.style.alignItems = Align.Center;
            nameplate.style.justifyContent = Justify.SpaceBetween;
            nameplate.style.paddingLeft = 16; nameplate.style.paddingRight = 16;
            nameplate.style.paddingTop = 10; nameplate.style.paddingBottom = 11;
            nameplate.style.backgroundColor = new Color(5f / 255f, 11f / 255f, 24f / 255f, 0.95f);
            nameplate.style.borderTopWidth = 1.4f;
            nameplate.style.borderTopColor = new Color(0.92f, 0.76f, 0.34f, 0.58f);

            var npText = new VisualElement();
            npText.style.flexShrink = 1;
            npText.style.minWidth = 0;
            npText.style.marginRight = 8;

            _syraaNameLbl = new Label(AnuAiGuideTutorialCatalog.GuideName) { name = "SpaceTutorialSyraaName" };
            _syraaNameLbl.userData = PreLocalizedText.Marker;
            _syraaNameLbl.style.fontSize = 18.5f;
            _syraaNameLbl.style.letterSpacing = 2.8f;
            _syraaNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _syraaNameLbl.style.color = TutorialAaaTheme.GoldBright;

            _syraaRoleLbl = new Label { name = "SpaceTutorialSyraaRole" };
            _syraaRoleLbl.userData = PreLocalizedText.Marker;
            _syraaRoleLbl.style.fontSize = 10f;
            _syraaRoleLbl.style.letterSpacing = 1.3f;
            _syraaRoleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _syraaRoleLbl.style.color = new Color(0x6C / 255f, 0xE4 / 255f, 0xFF / 255f);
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
            _replayVoiceBtn.style.width = 26;
            _replayVoiceBtn.style.height = 26;
            _replayVoiceBtn.style.minWidth = 26;
            _replayVoiceBtn.style.minHeight = 26;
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
                replayImg.style.width = 20;
                replayImg.style.height = 20;
                replayImg.tintColor = Color.white;
                _replayVoiceBtn.Add(replayImg);
            }
            bool replayHovered = false;
            _replayVoiceBtn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                replayHovered = true;
                _replayVoiceBtn.style.scale = new Scale(new Vector3(1.10f, 1.10f, 1f));
                if (replayImg != null) replayImg.tintColor = new Color(1.16f, 1.18f, 1.22f, 1f);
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
                if (replayImg != null) replayImg.tintColor = new Color(0.84f, 0.92f, 1.00f, 1f);
            });
            _replayVoiceBtn.RegisterCallback<PointerUpEvent>(_ =>
            {
                _replayVoiceBtn.style.scale = replayHovered ? new Scale(new Vector3(1.10f, 1.10f, 1f)) : new Scale(Vector3.one);
                if (replayImg != null) replayImg.tintColor = replayHovered ? new Color(1.16f, 1.18f, 1.22f, 1f) : Color.white;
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
                b.style.backgroundColor = new Color(0.92f, 0.78f, 0.36f, 0.56f);
                _voiceBars[i] = b;
                eqRow.Add(b);
            }
            voiceCluster.Add(eqRow);
            nameplate.Add(voiceCluster);
            syraaCol.Add(nameplate);

            _guidedStage.Add(syraaCol);

            // ---- Right column: Tactical visual + SYRON spoken briefing + Live Practice + Step 0 Sensitivity ----
            var rightScroll = new ScrollView(ScrollViewMode.Vertical) { name = "SpaceTutorialStepScroll" };
            rightScroll.style.flexGrow = 1;
            rightScroll.style.flexShrink = 1;
            rightScroll.style.minWidth = 0;
            rightScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _stepIllusFrame = new VisualElement { name = "SpaceTutorialStepIllus", pickingMode = PickingMode.Ignore };
            _stepIllusFrame.style.height = 184;
            _stepIllusFrame.style.marginBottom = 12;
            _stepIllusFrame.style.overflow = Overflow.Hidden;
            _stepIllusFrame.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            SetBorder(_stepIllusFrame, 1f, new Color(0.58f, 0.80f, 0.72f, 0.42f), 10f);
            rightScroll.Add(_stepIllusFrame);

            var stepHdr = new VisualElement();
            stepHdr.style.flexDirection = FlexDirection.Row;
            stepHdr.style.alignItems = Align.Center;
            stepHdr.style.marginBottom = 10;

            _stepIconWrap = CreateIconMedallion(IconQuickTune, 48f, TutorialAaaTheme.CyanGlow, "SpaceTutorialStepIconWrap");
            _stepIconWrap.style.marginRight = 12;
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
            _stepBadgeLbl.style.fontSize = 10.5f;
            _stepBadgeLbl.style.letterSpacing = 1.0f;
            _stepBadgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepBadgeLbl.style.color = new Color(0.32f, 0.94f, 1.00f);
            _stepBadgeLbl.style.backgroundColor = new Color(0.05f, 0.16f, 0.28f, 0.95f);
            _stepBadgeLbl.style.paddingLeft = 10; _stepBadgeLbl.style.paddingRight = 10;
            _stepBadgeLbl.style.paddingTop = 3; _stepBadgeLbl.style.paddingBottom = 3;
            SetBorder(_stepBadgeLbl, 1f, new Color(0.32f, 0.88f, 1.00f, 0.40f), 5f);
            _stepBadgeLbl.style.marginBottom = 4;

            _stepTitleLbl = new Label { name = "SpaceTutorialStepTitle" };
            _stepTitleLbl.userData = PreLocalizedText.Marker;
            _stepTitleLbl.style.fontSize = 21f;
            _stepTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepTitleLbl.style.color = new Color(0xFC / 255f, 0xF6 / 255f, 0xE3 / 255f);
            _stepTitleLbl.style.marginTop = 2;
            _stepTitleLbl.style.whiteSpace = WhiteSpace.Normal;

            stepTitleCol.Add(_stepBadgeLbl);
            stepTitleCol.Add(_stepTitleLbl);
            stepHdr.Add(stepTitleCol);
            rightScroll.Add(stepHdr);

            // Speech panel (SYRON monologue with rich-text invisible tail typewriter)
            var speechBox = new VisualElement { name = "SpaceTutorialSpeechBox" };
            speechBox.style.backgroundColor = new Color(9f / 255f, 20f / 255f, 44f / 255f, 0.90f);
            SetBorder(speechBox, 1f, new Color(110f / 255f, 200f / 255f, 255f / 255f, 0.16f), 8f);
            speechBox.style.borderLeftWidth = 3.5f;
            speechBox.style.borderLeftColor = TutorialAaaTheme.GoldWarm;
            speechBox.style.paddingLeft = 20; speechBox.style.paddingRight = 20;
            speechBox.style.paddingTop = 16; speechBox.style.paddingBottom = 16;
            speechBox.style.marginBottom = 12;
            speechBox.RegisterCallback<PointerDownEvent>(_ => FinishTypewriter());

            _stepSpeechLbl = new Label { name = "SpaceTutorialStepSpeech" };
            _stepSpeechLbl.userData = PreLocalizedText.Marker;
            _stepSpeechLbl.enableRichText = true;
            _stepSpeechLbl.style.fontSize = 15f;
            _stepSpeechLbl.style.color = new Color(0xEB / 255f, 0xF4 / 255f, 1.00f);
            _stepSpeechLbl.style.whiteSpace = WhiteSpace.Normal;
            speechBox.Add(_stepSpeechLbl);
            rightScroll.Add(speechBox);

            // Live practice feedback status pill
            _practiceBar = new VisualElement { name = "SpaceTutorialPracticeBar" };
            _practiceBar.style.alignSelf = Align.FlexStart;
            _practiceBar.style.maxWidth = Length.Percent(100);
            _practiceBar.style.flexDirection = FlexDirection.Row;
            _practiceBar.style.alignItems = Align.Center;
            _practiceBar.style.paddingLeft = 12; _practiceBar.style.paddingRight = 14;
            _practiceBar.style.paddingTop = 8; _practiceBar.style.paddingBottom = 8;
            _practiceBar.style.marginBottom = 12;
            _practiceBar.style.backgroundColor = new Color(10f / 255f, 26f / 255f, 52f / 255f, 0.78f);
            SetBorder(_practiceBar, 1f, new Color(0.32f, 0.86f, 1.00f, 0.28f), 7f);

            _practiceIcon = new VisualElement { name = "SpaceTutorialPracticeIcon", pickingMode = PickingMode.Ignore };
            _practiceIcon.style.width = 16;
            _practiceIcon.style.height = 16;
            _practiceIcon.style.marginRight = 8;
            _practiceIcon.style.flexShrink = 0;
            _practiceIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            _practiceBar.Add(_practiceIcon);

            _practiceLbl = new Label { name = "SpaceTutorialPracticeLbl" };
            _practiceLbl.userData = PreLocalizedText.Marker;
            _practiceLbl.style.fontSize = 13f;
            _practiceLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _practiceLbl.style.color = new Color(0.68f, 0.94f, 1.00f);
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
            _manualScroll.style.marginBottom = 12;
            _manualScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            var gridRow1 = CreateRow(14);
            gridRow1.Add(CreateTipCard(
                0,
                badge: "MOUSE · WASD · SPACE/CTRL · Q/E · B · X",
                badgeColor: new Color(0.22f, 0.88f, 1.00f),
                iconPath: IconFlight6Dof,
                illustrationPath: IllusFlight6Dof,
                marginRight: 14));
            gridRow1.Add(CreateTipCard(
                1,
                badge: "[SHIFT] / [ALT]",
                badgeColor: new Color(1.00f, 0.80f, 0.28f),
                iconPath: IconCursorUnlock,
                illustrationPath: IllusCursorCombat,
                marginRight: 0));
            _manualScroll.Add(gridRow1);

            var gridRow2 = CreateRow(14);
            gridRow2.Add(CreateTipCard(
                2,
                badge: "1-7 · H · R · V · TAB · F1-F3 · F",
                badgeColor: new Color(1.00f, 0.46f, 0.34f),
                iconPath: IconCombatWarp,
                illustrationPath: IllusWeaponsWarp,
                marginRight: 14));
            gridRow2.Add(CreateTipCard(
                3,
                badge: "[ESC]",
                badgeColor: new Color(0.44f, 0.96f, 0.66f),
                iconPath: IconSettingsGear,
                illustrationPath: IllusSensitivityCurve,
                marginRight: 0));
            _manualScroll.Add(gridRow2);

            _sensHostManual = new VisualElement { name = "SpaceTutorialSensHostManual" };
            _manualScroll.Add(_sensHostManual);
            _card.Add(_manualScroll);
        }

        private void BuildSensitivityBox()
        {
            _sensBox = new VisualElement { name = "SpaceTutorialSensitivityBox" };
            _sensBox.style.backgroundColor = new Color(9f / 255f, 22f / 255f, 48f / 255f, 0.88f);
            SetBorder(_sensBox, 1f, new Color(235f / 255f, 198f / 255f, 108f / 255f, 0.34f), 10f);
            _sensBox.style.paddingLeft = 18; _sensBox.style.paddingRight = 18;
            _sensBox.style.paddingTop = 14; _sensBox.style.paddingBottom = 14;

            var sensTop = new VisualElement();
            sensTop.style.flexDirection = FlexDirection.Row;
            sensTop.style.justifyContent = Justify.SpaceBetween;
            sensTop.style.alignItems = Align.Center;
            sensTop.style.marginBottom = 8;

            var sensTitleWrap = new VisualElement();
            sensTitleWrap.style.flexDirection = FlexDirection.Row;
            sensTitleWrap.style.alignItems = Align.Center;

            var quickTuneIcon = CreateInlineIcon(IconQuickTune, 24f, "SpaceTutorialQuickTuneIcon");
            if (quickTuneIcon != null)
            {
                quickTuneIcon.style.marginRight = 9;
                sensTitleWrap.Add(quickTuneIcon);
            }

            _sensTitleLbl = new Label { name = "SpaceTutorialSensTitle" };
            _sensTitleLbl.userData = PreLocalizedText.Marker;
            _sensTitleLbl.style.fontSize = 13.5f;
            _sensTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sensTitleLbl.style.color = new Color(1.00f, 0.88f, 0.48f);
            sensTitleWrap.Add(_sensTitleLbl);

            _sensValLbl = new Label("1.00×") { name = "SpaceTutorialSensValue" };
            _sensValLbl.userData = PreLocalizedText.Marker;
            _sensValLbl.style.fontSize = 18f;
            _sensValLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sensValLbl.style.color = new Color(0.32f, 0.96f, 1.00f);

            sensTop.Add(sensTitleWrap);
            sensTop.Add(_sensValLbl);
            _sensBox.Add(sensTop);

            _sensSlider = new Slider(SpaceShipSteeringRules.MinSensitivity, SpaceShipSteeringRules.MaxSensitivity)
            {
                name = "SpaceTutorialSensSlider",
                value = GameSettingsManager.SpaceShipSensitivity,
                focusable = false
            };
            _sensSlider.style.marginBottom = 10;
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
                pb.style.height = 38;
                pb.style.fontSize = 12f;
                pb.style.unityFontStyleAndWeight = FontStyle.Bold;
                SetBorder(pb, 1f, PresetInactiveBorder, 7f);
                pb.RegisterCallback<MouseEnterEvent>(_ =>
                {
                    if (Mathf.Abs(GameSettingsManager.SpaceShipSensitivity - pv) < 0.08f) return;
                    pb.style.backgroundColor = PresetInactiveHoverBg;
                    SetBorder(pb, 1f, PresetInactiveHoverBorder, 7f);
                    pb.style.color = new Color(0.92f, 0.97f, 1.00f);
                });
                pb.RegisterCallback<MouseLeaveEvent>(_ => SyncSensitivityWidgets());
                if (i < values.Length - 1) pb.style.marginRight = 9;
                _presetBtns.Add((pv, pb));
                presetRow.Add(pb);
            }
            _sensBox.Add(presetRow);
        }

        private void BuildFooter()
        {
            var footer = new VisualElement { name = "SpaceTutorialFooter" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.alignItems = Align.Center;
            footer.style.flexShrink = 0;
            footer.style.paddingTop = 10;
            footer.style.borderTopWidth = 1f;
            footer.style.borderTopColor = new Color(0.68f, 0.80f, 0.62f, 0.22f);

            var leftGroup = new VisualElement();
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.alignItems = Align.Center;
            leftGroup.style.flexShrink = 1;
            leftGroup.style.minWidth = 0;

            _skipBtn = new Button(() => Close(markSeen: true)) { name = "SpaceTutorialSkipBtn", text = string.Empty, focusable = false };
            _skipBtn.userData = PreLocalizedText.Marker;
            ApplyCleanSlatePlateButton(_skipBtn, height: 42f, minWidth: 118f, padLR: 22f, sliceScale: 0.38f, subtle: true);
            _skipBtn.style.fontSize = 12f;
            _skipBtn.style.marginRight = 12;
            leftGroup.Add(_skipBtn);

            _voiceHintLbl = new Label { name = "SpaceTutorialVoiceHint" };
            _voiceHintLbl.userData = PreLocalizedText.Marker;
            _voiceHintLbl.style.fontSize = 11f;
            _voiceHintLbl.style.color = new Color(168f / 255f, 198f / 255f, 228f / 255f, 0.78f);
            _voiceHintLbl.style.whiteSpace = WhiteSpace.Normal;
            leftGroup.Add(_voiceHintLbl);

            var rightGroup = new VisualElement();
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;
            rightGroup.style.flexShrink = 0;

            if (_onOpenSettings != null)
            {
                _settingsBtn = new Button(() =>
                {
                    Close(markSeen: true);
                    _onOpenSettings?.Invoke();
                })
                {
                    name = "SpaceTutorialOpenSettingsBtn",
                    text = string.Empty,
                    focusable = false
                };
                ApplyCleanSlatePlateButton(_settingsBtn, height: 44f, minWidth: 236f, padLR: 22f, sliceScale: 0.40f);
                _settingsBtn.style.marginRight = 10;
                _settingsBtnLbl = PopulateIconButtonContent(
                    _settingsBtn, IconSettingsGear, 18f, string.Empty, 12f, SlateTextColor);
                rightGroup.Add(_settingsBtn);
            }

            _prevBtn = new Button(() => GoToStep(_currentStep - 1)) { name = "SpaceTutorialPrevBtn", text = string.Empty, focusable = false };
            _prevBtn.userData = PreLocalizedText.Marker;
            ApplyCleanSlatePlateButton(_prevBtn, height: 44f, minWidth: 138f, padLR: 22f, sliceScale: 0.40f);
            _prevBtn.style.fontSize = 12f;
            _prevBtn.style.marginRight = 10;
            rightGroup.Add(_prevBtn);

            _nextBtn = new Button(OnPrimaryButtonClicked) { name = "SpaceTutorialConfirmBtn", text = string.Empty, focusable = false };
            ApplyCleanGoldPlateButton(_nextBtn, height: 46f, minWidth: 228f, padLR: 26f, sliceScale: 0.42f);
            _nextBtnLbl = PopulateIconButtonContent(
                _nextBtn, IconLaunchThruster, 20f, string.Empty, 13f, GoldPlateInkColor);
            rightGroup.Add(_nextBtn);

            footer.Add(leftGroup);
            footer.Add(rightGroup);
            _card.Add(footer);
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
                SfxBus.RaisePanel("space_flight_tutorial_step_ok", true);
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
                SetBorder(_practiceBar, 1f, new Color(0.28f, 0.96f, 0.62f, 0.62f), 7f);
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
                _practiceLbl.style.color = new Color(0.68f, 0.94f, 1.00f);
                _practiceBar.style.backgroundColor = new Color(10f / 255f, 26f / 255f, 52f / 255f, 0.78f);
                SetBorder(_practiceBar, 1f, new Color(0.32f, 0.86f, 1.00f, 0.28f), 7f);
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
                    seg.style.backgroundColor = TutorialAaaTheme.CyanGlow;
                    seg.style.height = 4;
                }
                else
                {
                    seg.style.backgroundColor = new Color(0.18f, 0.28f, 0.44f, 0.56f);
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
            if (!_isOpen || _manualMode) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Time.unscaledTime - _stepEnterTime < StepInputGraceSec) return;
            PollLiveManeuver(kb, checkWasPressed: true);
        }

        private void LatchKeyState()
        {
            var kb = Keyboard.current;
            if (kb == null)
            {
                _prevEnterDown = _prevEscDown = _prevLeftDown = _prevRightDown = false;
                return;
            }
            _prevEnterDown = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            _prevEscDown = kb.escapeKey.isPressed;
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
                    ? new Color(0.32f, 0.96f, 1.00f, 0.94f)
                    : new Color(0.92f, 0.78f, 0.36f, 0.56f);
            }

            // Keyboard navigation + live maneuver checks
            var kb = Keyboard.current;
            if (kb == null) return;

            bool enterDown = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            bool escDown = kb.escapeKey.isPressed;
            bool leftDown = kb.leftArrowKey.isPressed;
            bool rightDown = kb.rightArrowKey.isPressed;

            if (now - _stepEnterTime >= StepInputGraceSec)
            {
                if (escDown && !_prevEscDown)
                {
                    Close(markSeen: true);
                    return;
                }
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
            _prevEscDown = escDown;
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
                    hit = IsKeyTriggered(kb.digit1Key, checkWasPressed) || IsKeyTriggered(kb.numpad1Key, checkWasPressed) || IsKeyTriggered(kb.gKey, checkWasPressed)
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
                btn.style.color = active ? Color.white : new Color(0.76f, 0.88f, 0.98f);
                SetBorder(btn, active ? 1.2f : 1f, active ? PresetActiveBorder : PresetInactiveBorder, 7f);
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
                tracker.style.backgroundColor = new Color(0.03f, 0.08f, 0.18f, 0.96f);
                SetBorder(tracker, 1f, new Color(0.32f, 0.72f, 0.96f, 0.36f), 3f);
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
                dragger.style.backgroundColor = TutorialAaaTheme.GoldBright;
                SetBorder(dragger, 1.5f, new Color(0.98f, 0.96f, 0.86f, 0.92f), 5f);
            }
        }

        private static void ApplyCleanSlatePlateButton(Button btn, float height, float minWidth, float padLR, float sliceScale, bool subtle = false)
        {
            if (btn == null) return;
            const float sliceLR = 46f;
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
            btn.style.color = subtle ? SubtleSlateTextColor : SlateTextColor;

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
                Color idleTint = subtle ? new Color(0.84f, 0.88f, 0.94f, 0.88f) : Color.white;
                Color hoverTint = subtle ? new Color(1.04f, 1.08f, 1.14f, 1f) : new Color(1.12f, 1.18f, 1.24f, 1f);
                Color downTint = subtle ? new Color(0.76f, 0.82f, 0.88f, 0.96f) : new Color(0.84f, 0.90f, 0.96f, 1f);
                btn.style.unityBackgroundImageTintColor = idleTint;
                AttachCleanHoverFx(btn, idleTint, hoverTint, downTint, hoverScale: 1.02f, downScale: 0.975f);
            }
            else
            {
                btn.style.backgroundColor = subtle
                    ? new Color(0.06f, 0.11f, 0.20f, 0.90f)
                    : new Color(0.07f, 0.14f, 0.26f, 0.94f);
                SetBorder(btn, 1f, new Color(0.88f, 0.72f, 0.36f, subtle ? 0.36f : 0.56f), 7f);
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
                AttachCleanHoverFx(btn, idleTint, hoverTint, downTint, hoverScale: 1.02f, downScale: 0.975f);
            }
            else
            {
                btn.style.backgroundColor = new Color(0.92f, 0.72f, 0.24f, 0.98f);
                SetBorder(btn, 1.2f, TutorialAaaTheme.GoldBright, 7f);
            }
        }

        private static void AttachCleanHoverFx(
            Button btn,
            Color idleTint,
            Color hoverTint,
            Color downTint,
            float hoverScale = 1.02f,
            float downScale = 0.975f)
        {
            if (btn == null || btn.ClassListContains("pd-tut-clean-hover-wired")) return;
            btn.AddToClassList("pd-tut-clean-hover-wired");
            bool hovered = false;
            btn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                hovered = true;
                btn.style.unityBackgroundImageTintColor = hoverTint;
                btn.style.scale = new Scale(new Vector3(hoverScale, hoverScale, 1f));
            });
            btn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                hovered = false;
                btn.style.unityBackgroundImageTintColor = idleTint;
                btn.style.scale = new Scale(Vector3.one);
            });
            btn.RegisterCallback<PointerDownEvent>(_ =>
            {
                btn.style.unityBackgroundImageTintColor = downTint;
                btn.style.scale = new Scale(new Vector3(downScale, downScale, 1f));
            });
            btn.RegisterCallback<PointerUpEvent>(_ =>
            {
                btn.style.unityBackgroundImageTintColor = hovered ? hoverTint : idleTint;
                btn.style.scale = hovered ? new Scale(new Vector3(hoverScale, hoverScale, 1f)) : new Scale(Vector3.one);
            });
        }

        private VisualElement CreateTipCard(int cardIdx, string badge, Color badgeColor, string iconPath, string illustrationPath, float marginRight)
        {
            var card = new VisualElement();
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.marginRight = marginRight;
            card.style.backgroundColor = new Color(0.042f, 0.088f, 0.185f, 0.94f);
            SetBorder(card, 1f, new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.32f), 10f);
            card.style.paddingLeft = 14; card.style.paddingRight = 14;
            card.style.paddingTop = 12; card.style.paddingBottom = 14;

            var illusTex = LoadTutorialTexture(illustrationPath);
            if (illusTex != null)
            {
                var illusFrame = new VisualElement { name = "SpaceTutCardIllus", pickingMode = PickingMode.Ignore };
                illusFrame.style.height = 156;
                illusFrame.style.marginBottom = 10;
                illusFrame.style.overflow = Overflow.Hidden;
                illusFrame.style.backgroundImage = new StyleBackground(illusTex);
                illusFrame.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                SetBorder(illusFrame, 1f, new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.42f), 8f);
                card.Add(illusFrame);
            }

            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 8;

            var iconMedallion = CreateIconMedallion(iconPath, 38f, badgeColor, "SpaceTutCardIcon");
            iconMedallion.style.marginRight = 10;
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
            pill.style.paddingLeft = 8; pill.style.paddingRight = 8;
            pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
            pill.style.borderTopLeftRadius = pill.style.borderTopRightRadius =
                pill.style.borderBottomLeftRadius = pill.style.borderBottomRightRadius = 5;
            pill.style.marginBottom = 4;

            var tLbl = new Label();
            tLbl.userData = PreLocalizedText.Marker;
            tLbl.style.fontSize = 16f;
            tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tLbl.style.color = new Color(0.96f, 0.98f, 1.00f);
            tLbl.style.whiteSpace = WhiteSpace.Normal;
            _manualCardTitles[cardIdx] = tLbl;

            titleStack.Add(pill);
            titleStack.Add(tLbl);
            headerRow.Add(titleStack);
            card.Add(headerRow);

            var bLbl = new Label();
            bLbl.userData = PreLocalizedText.Marker;
            bLbl.style.fontSize = 13f;
            bLbl.style.color = new Color(0.82f, 0.90f, 0.98f);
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
            box.style.backgroundColor = new Color(0.06f, 0.12f, 0.24f, 0.94f);
            SetBorder(box, 1.2f, new Color(accent.r, accent.g, accent.b, 0.65f), sizePx * 0.24f);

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
