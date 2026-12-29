using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay guiado de 5 passos do Nucleo Quantico / Propulsao da Nave-Mae conduzido por **SYRON**
    /// (IA Primordial masculina de ANU, retratos em <see cref="AnuAiGuideTutorialCatalog.GetPortraitPath"/>).
    /// Destaca cada area real do modal com holofote ciano-dourado pulsante, protege o jogador via
    /// <see cref="InvulnerabilityGuard"/> e respeita modo obrigatorio (sem Fechar/Pular) vs replay.
    /// Zero emojis Unicode ou glifos-icone proibidos (NoBrokenUnicodeIconsInUiTests).
    /// </summary>
    public sealed class MotherShipPropulsionTutorialOverlay
    {
        private const string StyleSheetResourcePath = "UI/MotherShipPropulsionTutorial";
        private const string TutorialTexRoot = "Textures/UI/Tutorial/";
        private const string CardBgPath = TutorialTexRoot + "aura_syron_card_bg";
        private const string AuraNebulaPath = TutorialTexRoot + "aura_syron_nebula_glow";
        private const string AuraAstroOuterPath = TutorialTexRoot + "aura_syron_astrolabe_outer";
        private const string AuraAstroInnerPath = TutorialTexRoot + "aura_syron_astrolabe_inner";

        private const string ReactorTexRoot = "Textures/UI/MotherShipReactor/";
        private const string StepIconOrbPath = ReactorTexRoot + "anu_reactor_core_orb";
        private const string StepIconFuelPath = ReactorTexRoot + "anu_tab_fuel";
        private const string StepIconModePath = ReactorTexRoot + "anu_tab_engine";
        private const string StepIconConduitPath = ReactorTexRoot + "anu_chan_thrust";
        private const string StepIconUpgradePath = ReactorTexRoot + "anu_tab_upgrades";

        private const int StepCount = 5;
        private const int VoiceBarCount = 5;
        private const float SyronPortraitAspect = 640f / 853f;
        private const float TypewriterCharsPerSec = 82f;
        private const float StepInputGraceSec = 0.25f;
        private const long TickIntervalMs = 33L;
        private const float SpotlightPadPx = 6f;
        private const float CardMarginPx = 18f;
        private const float CardGapPx = 18f;
        private const float PreferredCardWidth = 520f;
        private const float MinCardWidth = 380f;

        private readonly struct StepSpec
        {
            public readonly string TargetKey;
            public readonly int TabIndex;
            public readonly AnuAiGuideExpression Expression;
            public readonly string IconPath;
            public readonly string TitlePt;
            public readonly string TitleEn;
            public readonly string BodyPt;
            public readonly string BodyEn;

            public StepSpec(
                string targetKey,
                int tabIndex,
                AnuAiGuideExpression expression,
                string iconPath,
                string titlePt,
                string titleEn,
                string bodyPt,
                string bodyEn)
            {
                TargetKey = targetKey;
                TabIndex = tabIndex;
                Expression = expression;
                IconPath = iconPath;
                TitlePt = titlePt;
                TitleEn = titleEn;
                BodyPt = bodyPt;
                BodyEn = bodyEn;
            }
        }

        // Exact localization keys synced with MultiLanguageTextCatalog / EnglishTextCatalog (mr-loc-7lang).
        private static readonly StepSpec[] Steps =
        {
            new StepSpec(
                "holo_card",
                -1,
                AnuAiGuideExpression.Idle,
                StepIconOrbPath,
                "1. Painel do Reator",
                "1. Reactor Panel",
                "Aqui você vê quanto combustível a nave tem, a temperatura do motor, o alcance de salto em anos-luz (ly) e o modo ativo. Quanto mais rápido o giro do núcleo, mais potência o motor está entregando.",
                "Here you can see how much fuel the ship has, engine temperature, jump range in light-years (ly), and the active mode. The faster the core spins, the more power the engine is delivering."),
            new StepSpec(
                "fuel_sources",
                0,
                AnuAiGuideExpression.Tactical,
                StepIconFuelPath,
                "2. Aba Combustível",
                "2. Fuel Tab",
                "Reabasteça a nave trocando Células de Dobra, Minerais ou Soberanos por energia. Se ficar sem combustível no espaço, use a Recuperação de Emergência para voltar com segurança.",
                "Refuel the ship by trading Warp Cells, Minerals, or Sovereigns for energy. If you run out of fuel in space, use Emergency Recovery to return safely."),
            new StepSpec(
                "mode_cards",
                1,
                AnuAiGuideExpression.Tactical,
                StepIconModePath,
                "3. Modos do Motor",
                "3. Engine Modes",
                "Escolha como a nave gasta energia: Econômico gasta bem menos e mantém o núcleo frio; Equilibrado serve para a maioria das viagens; Sobrecarga dá velocidade máxima, mas consome e aquece mais.",
                "Choose how the ship spends energy: Economical uses much less and keeps the core cool; Balanced fits most journeys; Overdrive gives maximum speed, but consumes more and runs hotter."),
            new StepSpec(
                "conduit_rows",
                1,
                AnuAiGuideExpression.Tactical,
                StepIconConduitPath,
                "4. Conduítes de Energia (12 Pips)",
                "4. Power Conduits (12 Pips)",
                "Você tem 12 pontos para distribuir entre Impulso (mais velocidade), Eficiência (menos gasto) e Resfriamento (motor mais frio). Clique em - / + ou direto nas barras luminosas.",
                "You have 12 points to split between Thrust (more speed), Efficiency (lower burn), and Cooling (cooler engine). Click - / + or directly on the glowing bars."),
            new StepSpec(
                "subsys_grid",
                2,
                AnuAiGuideExpression.Proud,
                StepIconUpgradePath,
                "5. Subsistemas (Upgrades)",
                "5. Subsystems (Upgrades)",
                "Evolua Motor Warp, Tanque, Estabilizador e Escudo Planetário para ir mais longe e entrar em planetas perigosos. Cada evolução abre um comparativo mostrando o Antes e o Depois.",
                "Upgrade Warp Engine, Tank, Stabilizer, and Planetary Shield to reach farther and enter dangerous planets. Each upgrade opens a comparison showing Before and After.")
        };

        private static readonly Dictionary<string, Texture2D> TextureCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private readonly VisualElement _hostRoot;
        private readonly Func<string, VisualElement> _targetResolver;
        private readonly Func<int, bool> _onFocusTab;
        private readonly Action _onCompleted;
        private readonly string _ownerId;

        private VisualElement _overlay;
        private VisualElement _scrimTop;
        private VisualElement _scrimBottom;
        private VisualElement _scrimLeft;
        private VisualElement _scrimRight;
        private VisualElement _spotGlow;
        private VisualElement _spotRing;

        private VisualElement _card;
        private Label _kickerLbl;
        private Label _stepCounterLbl;
        private VisualElement _syronStage;
        private Image _auraNebula;
        private Image _auraAstroOuter;
        private Image _auraAstroInner;
        private VisualElement _syronPortraitImg;
        private Label _syronNameLbl;
        private Label _syronRoleLbl;
        private readonly VisualElement[] _voiceBars = new VisualElement[VoiceBarCount];
        private VisualElement _stepIconImg;
        private Label _stepTitleLbl;
        private ScrollView _speechScroll;
        private Label _speechLbl;
        private readonly Button[] _pillButtons = new Button[StepCount];
        private Button _closeBtn;
        private Button _nextBtn;

        private IVisualElementScheduledItem _tickItem;
        private IVisualElementScheduledItem _relayoutItem;
        private EventCallback<GeometryChangedEvent> _hostGeomCb;
        private EventCallback<GeometryChangedEvent> _cardGeomCb;
        private EventCallback<DetachFromPanelEvent> _detachCb;
        private bool _isActive;
        private bool _isDisposed;
        private bool _isMandatoryFirstRun;
        private int _currentStep;
        private GameLanguage _builtLanguage;
        private string _fullSpeechText = string.Empty;
        private float _typedChars;
        private float _lastTickTime;
        private float _stepEnterTime;
        private bool _hasSmoothSpot;
        private Rect _smoothSpotRect;
        private bool _prevEnterDown;
        private bool _prevEscapeDown;
        private VisualElement _resolvedTarget;

        public bool IsActive => _isActive && !_isDisposed && _overlay != null && _overlay.style.display == DisplayStyle.Flex;

        private MotherShipPropulsionTutorialOverlay(
            VisualElement hostRoot,
            Func<string, VisualElement> targetResolver,
            Func<int, bool> onFocusTab,
            Action onCompleted)
        {
            _hostRoot = hostRoot;
            _targetResolver = targetResolver;
            _onFocusTab = onFocusTab;
            _onCompleted = onCompleted;
            _ownerId = "mothership-propulsion-tutorial-" + Guid.NewGuid().ToString("N");
            _builtLanguage = LocalizationCatalog.ActiveLanguage;
            BuildUi();
        }

        public static MotherShipPropulsionTutorialOverlay Attach(
            VisualElement hostRoot,
            Func<string, VisualElement> targetResolver,
            Func<int, bool> onFocusTab,
            Action onCompleted)
        {
            if (hostRoot == null)
                throw new ArgumentNullException(nameof(hostRoot));

            return new MotherShipPropulsionTutorialOverlay(hostRoot, targetResolver, onFocusTab, onCompleted);
        }

        public void StartTutorial(bool isMandatoryFirstRun)
        {
            if (_isDisposed || _overlay == null) return;

            _isMandatoryFirstRun = isMandatoryFirstRun;
            _builtLanguage = LocalizationCatalog.ActiveLanguage;
            _currentStep = 0;
            _hasSmoothSpot = false;
            _resolvedTarget = null;

            bool activated = false;
            try
            {
                InvulnerabilityGuard.SetActive(_ownerId, true, InvulnerabilityReason.Tutorial);
                UIInputBlocker.SetModalOpen(_ownerId, true);
                UIInputBlocker.RegisterPickArea(_overlay);
                GameCursorTheme.SetUiPointerRequired(_ownerId, true);

                _isActive = true;
                _overlay.style.display = DisplayStyle.Flex;
                _overlay.BringToFront();

                RefreshStaticLabels();
                ApplyStep(0);
                LatchKeyboardState();

                _lastTickTime = Time.unscaledTime;
                StartTickLoop();
                UpdateSpotlightAndCard(snap: true);
                SfxBus.RaisePanel("mothership_propulsion_tutorial", true);
                activated = true;
            }
            finally
            {
                if (!activated)
                {
                    _isActive = false;
                    _tickItem?.Pause();
                    if (_relayoutItem != null)
                    {
                        _relayoutItem.Pause();
                        _relayoutItem = null;
                    }
                    if (_overlay != null)
                        _overlay.style.display = DisplayStyle.None;
                    ReleaseGuards();
                }
            }
        }

        public void Hide()
        {
            bool wasActive = _isActive;
            _isActive = false;
            try
            {
                _tickItem?.Pause();
                if (_relayoutItem != null)
                {
                    _relayoutItem.Pause();
                    _relayoutItem = null;
                }
                _resolvedTarget = null;
                _hasSmoothSpot = false;
                if (_overlay != null)
                {
                    _overlay.style.display = DisplayStyle.None;
                    UIInputBlocker.UnregisterPickArea(_overlay);
                }
                if (wasActive)
                    SfxBus.RaisePanel("mothership_propulsion_tutorial", false);
            }
            finally
            {
                ReleaseGuards();
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            try
            {
                Hide();
            }
            finally
            {
                _isDisposed = true;
                ReleaseGuards();
                if (_relayoutItem != null)
                {
                    _relayoutItem.Pause();
                    _relayoutItem = null;
                }
                if (_tickItem != null)
                {
                    _tickItem.Pause();
                    _tickItem = null;
                }
                if (_hostRoot != null && _hostGeomCb != null)
                    _hostRoot.UnregisterCallback(_hostGeomCb);
                if (_card != null && _cardGeomCb != null)
                    _card.UnregisterCallback(_cardGeomCb);
                if (_overlay != null)
                {
                    if (_detachCb != null)
                        _overlay.UnregisterCallback(_detachCb);
                    _overlay.RemoveFromHierarchy();
                    _overlay = null;
                }
                _hostGeomCb = null;
                _cardGeomCb = null;
                _detachCb = null;
            }
        }

        private void ReleaseGuards()
        {
            InvulnerabilityGuard.Release(_ownerId);
            UIInputBlocker.SetModalOpen(_ownerId, false);
            GameCursorTheme.SetUiPointerRequired(_ownerId, false);
            if (_overlay != null)
                UIInputBlocker.UnregisterPickArea(_overlay);
        }

        // ---------------------------------------------------------------- UI Construction

        private void BuildUi()
        {
            _overlay = new VisualElement { name = "MotherShipPropulsionTutorialOverlay" };
            _overlay.AddToClassList(CosmicThemeApplier.SkipClass);
            _overlay.AddToClassList(SolidTextBackdrop.SkipClass);
            _overlay.AddToClassList("pd-rctut-overlay");
            _overlay.pickingMode = PickingMode.Ignore;
            _overlay.style.display = DisplayStyle.None;

            var sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (sheet != null && !_overlay.styleSheets.Contains(sheet))
                _overlay.styleSheets.Add(sheet);

            _detachCb = _ => ReleaseGuards();
            _overlay.RegisterCallback(_detachCb);

            _scrimTop = CreateScrimPane("ReactorTutScrimTop");
            _scrimBottom = CreateScrimPane("ReactorTutScrimBottom");
            _scrimLeft = CreateScrimPane("ReactorTutScrimLeft");
            _scrimRight = CreateScrimPane("ReactorTutScrimRight");
            _overlay.Add(_scrimTop);
            _overlay.Add(_scrimBottom);
            _overlay.Add(_scrimLeft);
            _overlay.Add(_scrimRight);

            _spotGlow = new VisualElement { name = "ReactorTutSpotlightGlow", pickingMode = PickingMode.Ignore };
            _spotGlow.AddToClassList("pd-rctut-spot-glow");
            _spotGlow.style.display = DisplayStyle.None;
            _overlay.Add(_spotGlow);

            _spotRing = new VisualElement { name = "ReactorTutSpotlightRing", pickingMode = PickingMode.Ignore };
            _spotRing.AddToClassList("pd-rctut-spot-ring");
            _spotRing.style.display = DisplayStyle.None;
            _spotRing.Add(CreateCorner("pd-rctut-spot-corner--tl"));
            _spotRing.Add(CreateCorner("pd-rctut-spot-corner--tr"));
            _spotRing.Add(CreateCorner("pd-rctut-spot-corner--bl"));
            _spotRing.Add(CreateCorner("pd-rctut-spot-corner--br"));
            _overlay.Add(_spotRing);

            BuildCoachCard();
            _overlay.Add(_card);

            _hostGeomCb = _ =>
            {
                if (_isActive)
                {
                    UpdateSyronAuraGeometry();
                    UpdateSpotlightAndCard(snap: false);
                }
            };
            _hostRoot.RegisterCallback(_hostGeomCb);

            _hostRoot.Add(_overlay);
        }

        private void BuildCoachCard()
        {
            _card = new VisualElement { name = "ReactorTutCoachCard", pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-rctut-card");
            _card.RegisterCallback<MouseDownEvent>(evt => evt.StopPropagation());
            _card.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

            _cardGeomCb = _ =>
            {
                if (_isActive)
                {
                    UpdateSyronAuraGeometry();
                    UpdateSpotlightAndCard(snap: false);
                }
            };
            _card.RegisterCallback(_cardGeomCb);

            var accent = new VisualElement { pickingMode = PickingMode.Ignore };
            accent.AddToClassList("pd-rctut-card-accent-line");
            _card.Add(accent);

            // Header bar
            var topBar = new VisualElement { name = "ReactorTutTopBar" };
            topBar.AddToClassList("pd-rctut-topbar");

            _kickerLbl = CreatePreLocalizedLabel("ReactorTutKicker", "pd-rctut-kicker");
            _stepCounterLbl = CreatePreLocalizedLabel("ReactorTutStepCounter", "pd-rctut-step-counter");
            topBar.Add(_kickerLbl);
            topBar.Add(_stepCounterLbl);
            _card.Add(topBar);

            // Body: SYRON portrait pedestal + step copy
            var body = new VisualElement { name = "ReactorTutBody" };
            body.AddToClassList("pd-rctut-body");

            var syronCol = new VisualElement { name = "ReactorTutSyronColumn" };
            syronCol.AddToClassList("pd-rctut-syron-col");

            var cardBgTex = LoadTexture(CardBgPath);
            if (cardBgTex != null)
            {
                var cardBg = new Image
                {
                    name = "ReactorTutSyronCardBg",
                    image = cardBgTex,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                cardBg.AddToClassList("pd-rctut-syron-card-bg");
                syronCol.Add(cardBg);
            }

            _syronStage = new VisualElement { name = "ReactorTutSyronStage", pickingMode = PickingMode.Ignore };
            _syronStage.AddToClassList("pd-rctut-syron-stage");
            _syronStage.RegisterCallback<GeometryChangedEvent>(_ => UpdateSyronAuraGeometry());

            _auraNebula = CreateAuraLayer("ReactorTutAuraNebula", AuraNebulaPath);
            _auraAstroOuter = CreateAuraLayer("ReactorTutAuraAstroOuter", AuraAstroOuterPath);
            _auraAstroInner = CreateAuraLayer("ReactorTutAuraAstroInner", AuraAstroInnerPath);
            _syronStage.Add(_auraNebula);
            _syronStage.Add(_auraAstroOuter);
            _syronStage.Add(_auraAstroInner);

            _syronPortraitImg = new VisualElement { name = "ReactorTutSyronPortrait", pickingMode = PickingMode.Ignore };
            _syronPortraitImg.AddToClassList("pd-rctut-syron-portrait");
            _syronStage.Add(_syronPortraitImg);
            syronCol.Add(_syronStage);

            var nameplate = new VisualElement { name = "ReactorTutSyronNameplate", pickingMode = PickingMode.Ignore };
            nameplate.AddToClassList("pd-rctut-nameplate");

            var nameStack = new VisualElement { pickingMode = PickingMode.Ignore };
            nameStack.AddToClassList("pd-rctut-name-stack");

            _syronNameLbl = CreatePreLocalizedLabel("ReactorTutSyronName", "pd-rctut-syron-name");
            _syronNameLbl.text = AnuAiGuideTutorialCatalog.GuideName;
            _syronRoleLbl = CreatePreLocalizedLabel("ReactorTutSyronRole", "pd-rctut-syron-role");
            nameStack.Add(_syronNameLbl);
            nameStack.Add(_syronRoleLbl);

            var eqRow = new VisualElement { name = "ReactorTutVoiceEq", pickingMode = PickingMode.Ignore };
            eqRow.AddToClassList("pd-rctut-eq-row");
            for (int i = 0; i < _voiceBars.Length; i++)
            {
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList("pd-rctut-eq-bar");
                _voiceBars[i] = bar;
                eqRow.Add(bar);
            }

            nameplate.Add(nameStack);
            nameplate.Add(eqRow);
            syronCol.Add(nameplate);
            body.Add(syronCol);

            // Right copy column
            var copyCol = new VisualElement { name = "ReactorTutCopyColumn" };
            copyCol.AddToClassList("pd-rctut-copy-col");

            var titleRow = new VisualElement { name = "ReactorTutTitleRow" };
            titleRow.AddToClassList("pd-rctut-title-row");

            var iconWrap = new VisualElement { name = "ReactorTutStepIconWrap", pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("pd-rctut-step-icon-wrap");
            _stepIconImg = new VisualElement { name = "ReactorTutStepIcon", pickingMode = PickingMode.Ignore };
            _stepIconImg.AddToClassList("pd-rctut-step-icon");
            iconWrap.Add(_stepIconImg);

            _stepTitleLbl = CreatePreLocalizedLabel("ReactorTutStepTitle", "pd-rctut-step-title");
            titleRow.Add(iconWrap);
            titleRow.Add(_stepTitleLbl);
            copyCol.Add(titleRow);

            var speechBox = new VisualElement { name = "ReactorTutSpeechBox", pickingMode = PickingMode.Position };
            speechBox.AddToClassList("pd-rctut-speech-box");
            speechBox.RegisterCallback<PointerDownEvent>(evt =>
            {
                FinishTypewriter();
                evt.StopPropagation();
            });

            _speechScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "ReactorTutSpeechScroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto,
                touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped,
                pickingMode = PickingMode.Position
            };
            _speechScroll.userData = PreLocalizedText.Marker;
            _speechScroll.AddToClassList("pd-rctut-speech-scroll");
            _speechScroll.contentContainer.AddToClassList("pd-rctut-speech-scroll-content");
            _speechScroll.RegisterCallback<WheelEvent>(evt => evt.StopPropagation());

            _speechLbl = CreatePreLocalizedLabel("ReactorTutSpeechText", "pd-rctut-speech-text");
            _speechLbl.enableRichText = true;
            _speechScroll.Add(_speechLbl);
            speechBox.Add(_speechScroll);
            copyCol.Add(speechBox);

            body.Add(copyCol);
            _card.Add(body);

            // Progress pills 1..5
            var pillsRow = new VisualElement { name = "ReactorTutProgressPills" };
            pillsRow.AddToClassList("pd-rctut-pills-row");
            for (int i = 0; i < StepCount; i++)
            {
                int idx = i;
                var pill = new Button(() => OnPillClicked(idx))
                {
                    name = $"ReactorTutPill_{i + 1}",
                    text = (i + 1).ToString(),
                    focusable = false
                };
                pill.userData = PreLocalizedText.Marker;
                pill.AddToClassList("pd-rctut-pill");
                if (i == 0) pill.AddToClassList("pd-rctut-pill--first");
                if (i == StepCount - 1) pill.AddToClassList("pd-rctut-pill--last");
                _pillButtons[i] = pill;
                pillsRow.Add(pill);
            }
            _card.Add(pillsRow);

            // Footer actions
            var footer = new VisualElement { name = "ReactorTutFooter" };
            footer.AddToClassList("pd-rctut-footer");

            var leftGroup = new VisualElement();
            leftGroup.AddToClassList("pd-rctut-footer-left");

            _closeBtn = new Button(OnCloseClicked)
            {
                name = "ReactorTutCloseBtn",
                text = string.Empty,
                focusable = false
            };
            _closeBtn.userData = PreLocalizedText.Marker;
            _closeBtn.AddToClassList("pd-rctut-btn-close");
            leftGroup.Add(_closeBtn);

            var rightGroup = new VisualElement();
            rightGroup.AddToClassList("pd-rctut-footer-right");

            _nextBtn = new Button(OnNextClicked)
            {
                name = "ReactorTutNextBtn",
                text = string.Empty,
                focusable = false
            };
            _nextBtn.userData = PreLocalizedText.Marker;
            _nextBtn.AddToClassList("pd-rctut-btn-next");
            rightGroup.Add(_nextBtn);

            footer.Add(leftGroup);
            footer.Add(rightGroup);
            _card.Add(footer);
        }

        // ---------------------------------------------------------------- Step & Button Flow

        private void OnPillClicked(int index)
        {
            if (!_isActive) return;
            if (_isMandatoryFirstRun && index > _currentStep) return;
            ApplyStep(index);
        }

        private void OnCloseClicked()
        {
            if (!_isActive || _isMandatoryFirstRun) return;
            Hide();
        }

        private void OnNextClicked()
        {
            if (!_isActive) return;
            if (_currentStep < StepCount - 1)
                ApplyStep(_currentStep + 1);
            else
                CompleteTutorial();
        }

        private void CompleteTutorial()
        {
            Action callback = _onCompleted;
            try
            {
                Hide();
            }
            finally
            {
                callback?.Invoke();
            }
        }

        private void ApplyStep(int index)
        {
            _currentStep = Mathf.Clamp(index, 0, StepCount - 1);
            StepSpec step = Steps[_currentStep];

            if (step.TabIndex >= 0 && _onFocusTab != null)
            {
                try
                {
                    _onFocusTab(step.TabIndex);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[MotherShipPropulsionTutorialOverlay] onFocusTab({step.TabIndex}) failed: {ex.Message}");
                }
            }

            RefreshStaticLabels();
            UpdateStepVisuals(step, restartTypewriter: true);

            _resolvedTarget = ResolveTarget(step.TargetKey);
            _stepEnterTime = Time.unscaledTime;
            UpdateSyronAuraGeometry();
            UpdateSpotlightAndCard(snap: false);
            _relayoutItem?.Pause();
            _relayoutItem = _overlay?.schedule.Execute(() =>
            {
                _relayoutItem = null;
                if (_isActive && !_isDisposed)
                {
                    _resolvedTarget = ResolveTarget(Steps[_currentStep].TargetKey);
                    UpdateSpotlightAndCard(snap: false);
                }
            }).StartingIn(60L);
        }

        private void RefreshStaticLabels()
        {
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            if (_kickerLbl != null)
                _kickerLbl.text = LocalizationCatalog.T("Guia do Núcleo Quântico", "Quantum Core Guide");
            if (_syronNameLbl != null)
                _syronNameLbl.text = AnuAiGuideTutorialCatalog.GuideName;
            if (_syronRoleLbl != null)
                _syronRoleLbl.text = AnuAiGuideTutorialCatalog.GetGuideRoleTitle(lang);
            if (_stepCounterLbl != null)
                _stepCounterLbl.text = string.Format(LocalizationCatalog.T("Passo {0} de {1}", "Step {0} of {1}"), _currentStep + 1, StepCount);

            if (_closeBtn != null)
            {
                _closeBtn.text = LocalizationCatalog.T("FECHAR", "CLOSE");
                _closeBtn.style.display = _isMandatoryFirstRun ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (_nextBtn != null)
            {
                bool isLast = _currentStep >= StepCount - 1;
                _nextBtn.text = isLast
                    ? LocalizationCatalog.T("CONCLUIR", "FINISH")
                    : LocalizationCatalog.T("PRÓXIMO", "NEXT");
                if (isLast)
                    _nextBtn.AddToClassList("pd-rctut-btn-next--finish");
                else
                    _nextBtn.RemoveFromClassList("pd-rctut-btn-next--finish");
            }

            for (int i = 0; i < _pillButtons.Length; i++)
            {
                Button pill = _pillButtons[i];
                if (pill == null) continue;
                pill.RemoveFromClassList("pd-rctut-pill--active");
                pill.RemoveFromClassList("pd-rctut-pill--done");
                if (i == _currentStep)
                    pill.AddToClassList("pd-rctut-pill--active");
                else if (i < _currentStep)
                    pill.AddToClassList("pd-rctut-pill--done");
                pill.SetEnabled(!_isMandatoryFirstRun || i <= _currentStep);
            }
        }

        private void UpdateStepVisuals(StepSpec step, bool restartTypewriter)
        {
            if (_syronPortraitImg != null)
            {
                Texture2D portrait = LoadTexture(AnuAiGuideTutorialCatalog.GetPortraitPath(step.Expression));
                _syronPortraitImg.style.backgroundImage = portrait != null
                    ? new StyleBackground(portrait)
                    : StyleKeyword.Null;
            }

            if (_stepIconImg != null)
            {
                Texture2D icon = LoadTexture(step.IconPath);
                _stepIconImg.style.backgroundImage = icon != null
                    ? new StyleBackground(icon)
                    : StyleKeyword.Null;
            }

            if (_stepTitleLbl != null)
                _stepTitleLbl.text = LocalizationCatalog.T(step.TitlePt, step.TitleEn);

            _fullSpeechText = LocalizationCatalog.T(step.BodyPt, step.BodyEn) ?? string.Empty;
            if (restartTypewriter)
            {
                _typedChars = 0f;
                if (_speechScroll != null)
                    _speechScroll.scrollOffset = Vector2.zero;
            }
            else
            {
                _typedChars = _fullSpeechText.Length;
            }
            ApplySpeechText();
        }

        private void FinishTypewriter()
        {
            _typedChars = _fullSpeechText.Length;
            ApplySpeechText();
        }

        private void ApplySpeechText()
        {
            if (_speechLbl == null) return;
            _speechLbl.userData = PreLocalizedText.Marker;
            int n = Mathf.Clamp(Mathf.FloorToInt(_typedChars), 0, _fullSpeechText.Length);
            _speechLbl.text = n >= _fullSpeechText.Length
                ? _fullSpeechText
                : _fullSpeechText.Substring(0, n) + "<color=#00000000>" + _fullSpeechText.Substring(n) + "</color>";
        }

        private VisualElement ResolveTarget(string targetKey)
        {
            if (string.IsNullOrEmpty(targetKey) || _targetResolver == null) return null;
            try
            {
                return _targetResolver(targetKey);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MotherShipPropulsionTutorialOverlay] targetResolver('{targetKey}') failed: {ex.Message}");
                return null;
            }
        }

        // ---------------------------------------------------------------- Tick & Animations

        private void StartTickLoop()
        {
            if (_overlay == null) return;
            if (_tickItem == null)
                _tickItem = _overlay.schedule.Execute(Tick).Every(TickIntervalMs);
            else
                _tickItem.Resume();
        }

        private void LatchKeyboardState()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                _prevEnterDown = false;
                _prevEscapeDown = false;
                return;
            }
            _prevEnterDown = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            _prevEscapeDown = kb.escapeKey.isPressed;
        }

        private void Tick()
        {
            if (!_isActive || _isDisposed) return;

            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _lastTickTime, 0f, 0.25f);
            _lastTickTime = now;

            if (LocalizationCatalog.ActiveLanguage != _builtLanguage)
            {
                _builtLanguage = LocalizationCatalog.ActiveLanguage;
                RefreshStaticLabels();
                UpdateStepVisuals(Steps[_currentStep], restartTypewriter: false);
            }

            if (_typedChars < _fullSpeechText.Length)
            {
                _typedChars = Mathf.Min(_fullSpeechText.Length, _typedChars + TypewriterCharsPerSec * dt);
                ApplySpeechText();
            }

            AnimateSyronAndVoice(now, speaking: _typedChars < _fullSpeechText.Length);
            AnimateSpotlightPulse(now);
            UpdateSpotlightAndCard(snap: false, dt: dt);

            Keyboard kb = Keyboard.current;
            bool escDown = kb != null && kb.escapeKey.isPressed;
            bool escPressed = DesktopInputRouter.WasCloseModalPressed()
                              || (kb != null && kb.escapeKey.wasPressedThisFrame)
                              || (escDown && !_prevEscapeDown);
            if (!_isMandatoryFirstRun && now - _stepEnterTime >= StepInputGraceSec && escPressed)
            {
                OnCloseClicked();
                LatchKeyboardState();
                return;
            }

            if (kb != null)
            {
                bool enterDown = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
                if (now - _stepEnterTime >= StepInputGraceSec && enterDown && !_prevEnterDown)
                {
                    if (_typedChars < _fullSpeechText.Length)
                        FinishTypewriter();
                    else
                        OnNextClicked();
                    LatchKeyboardState();
                    return;
                }
                _prevEnterDown = enterDown;
            }
            else
            {
                _prevEnterDown = false;
            }
            _prevEscapeDown = escDown;
        }

        private void AnimateSyronAndVoice(float now, bool speaking)
        {
            if (_syronPortraitImg != null)
            {
                float bobY = (0.5f + 0.5f * Mathf.Sin(now * 1.6f)) * 2.8f;
                _syronPortraitImg.style.translate = new Translate(0f, bobY);
            }

            float boost = speaking ? 0.08f : 0f;
            if (_auraAstroOuter != null)
            {
                _auraAstroOuter.style.rotate = new Rotate(Angle.Degrees((now * 5.0f) % 360f));
                _auraAstroOuter.style.opacity = Mathf.Clamp01(0.62f + 0.20f * (0.5f + 0.5f * Mathf.Sin(now * 1.2f)) + boost);
            }
            if (_auraAstroInner != null)
            {
                _auraAstroInner.style.rotate = new Rotate(Angle.Degrees((-now * 8.5f) % 360f));
                _auraAstroInner.style.opacity = Mathf.Clamp01(0.56f + 0.26f * (0.5f + 0.5f * Mathf.Sin(now * 1.8f + 1.1f)) + boost);
            }
            if (_auraNebula != null)
            {
                float wave = Mathf.Sin(now * 1.4f);
                float scale = 1.0f + wave * 0.045f + (speaking ? 0.02f * Mathf.Abs(Mathf.Sin(now * 6.0f)) : 0f);
                _auraNebula.style.scale = new Scale(new Vector3(scale, scale, 1f));
                _auraNebula.style.opacity = Mathf.Clamp01(0.66f + 0.22f * (0.5f + 0.5f * wave) + boost);
            }

            for (int i = 0; i < _voiceBars.Length; i++)
            {
                VisualElement bar = _voiceBars[i];
                if (bar == null) continue;
                float weight = 1f - Mathf.Abs(i - 2f) / 2.6f;
                float h = speaking
                    ? (4f + 11f * weight * (0.3f + 0.7f * Mathf.Abs(Mathf.Sin(now * (7.5f + i * 1.7f) + i))))
                    : (3.5f + 3.5f * weight * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(now * 2.0f + i * 0.7f))));
                bar.style.height = h;
                bar.style.backgroundColor = speaking
                    ? new Color(0.32f, 0.94f, 1.00f, 0.94f)
                    : new Color(0.92f, 0.78f, 0.36f, 0.58f);
            }
        }

        private void AnimateSpotlightPulse(float now)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.8f);
            if (_spotGlow != null)
            {
                Color glow = Color.Lerp(
                    new Color(0.24f, 0.86f, 1.00f, 0.24f),
                    new Color(1.00f, 0.84f, 0.38f, 0.54f),
                    pulse);
                SetBorderColor(_spotGlow, glow);
            }
            if (_spotRing != null)
            {
                Color ring = Color.Lerp(
                    new Color(0.36f, 0.92f, 1.00f, 0.82f),
                    new Color(1.00f, 0.87f, 0.46f, 0.98f),
                    pulse);
                SetBorderColor(_spotRing, ring);
            }
        }

        // ---------------------------------------------------------------- Spotlight & Smart Card Placement

        private void UpdateSpotlightAndCard(bool snap, float dt = 0.033f)
        {
            if (_overlay == null || _card == null) return;

            float ovW = _overlay.resolvedStyle.width;
            float ovH = _overlay.resolvedStyle.height;
            if (float.IsNaN(ovW) || float.IsNaN(ovH) || ovW < 64f || ovH < 64f)
            {
                Rect hr = _hostRoot.contentRect;
                ovW = hr.width;
                ovH = hr.height;
            }
            if (float.IsNaN(ovW) || float.IsNaN(ovH) || ovW < 64f || ovH < 64f) return;

            float targetCardW = Mathf.Clamp(ovW * 0.41f, MinCardWidth, PreferredCardWidth);
            _card.style.width = Mathf.Min(targetCardW, Mathf.Max(260f, ovW - CardMarginPx * 2f));

            VisualElement target = _resolvedTarget ?? ResolveTarget(Steps[_currentStep].TargetKey);
            _resolvedTarget = target;

            Rect? localSpot = TryGetLocalTargetRect(target, ovW, ovH);
            if (localSpot.HasValue)
            {
                Rect desired = localSpot.Value;
                if (snap || !_hasSmoothSpot)
                {
                    _smoothSpotRect = desired;
                    _hasSmoothSpot = true;
                }
                else
                {
                    float t = 1f - Mathf.Exp(-14f * Mathf.Clamp(dt, 0.001f, 0.2f));
                    _smoothSpotRect = new Rect(
                        Mathf.Lerp(_smoothSpotRect.x, desired.x, t),
                        Mathf.Lerp(_smoothSpotRect.y, desired.y, t),
                        Mathf.Lerp(_smoothSpotRect.width, desired.width, t),
                        Mathf.Lerp(_smoothSpotRect.height, desired.height, t));
                }

                ApplyCutoutScrim(_smoothSpotRect, ovW, ovH);
                ApplySpotlightFrames(_smoothSpotRect);
                PositionCardAvoidingSpot(desired, ovW, ovH);
            }
            else
            {
                _hasSmoothSpot = false;
                ApplyFullScrim(ovW, ovH);
                if (_spotGlow != null) _spotGlow.style.display = DisplayStyle.None;
                if (_spotRing != null) _spotRing.style.display = DisplayStyle.None;
                CenterCard(ovW, ovH);
            }
        }

        private Rect? TryGetLocalTargetRect(VisualElement target, float ovW, float ovH)
        {
            if (target == null || target.panel == null || _overlay.panel == null) return null;
            if (target.resolvedStyle.display == DisplayStyle.None) return null;

            Rect wb = target.worldBound;
            if (float.IsNaN(wb.x) || float.IsNaN(wb.y) || float.IsNaN(wb.width) || float.IsNaN(wb.height))
                return null;
            if (wb.width < 8f || wb.height < 8f) return null;

            Vector2 min = _overlay.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Vector2 max = _overlay.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
            float xMin = Mathf.Clamp(Mathf.Min(min.x, max.x) - SpotlightPadPx, 0f, ovW);
            float yMin = Mathf.Clamp(Mathf.Min(min.y, max.y) - SpotlightPadPx, 0f, ovH);
            float xMax = Mathf.Clamp(Mathf.Max(min.x, max.x) + SpotlightPadPx, 0f, ovW);
            float yMax = Mathf.Clamp(Mathf.Max(min.y, max.y) + SpotlightPadPx, 0f, ovH);

            float w = xMax - xMin;
            float h = yMax - yMin;
            if (w < 12f || h < 12f) return null;
            return new Rect(xMin, yMin, w, h);
        }

        private void ApplyCutoutScrim(Rect r, float ovW, float ovH)
        {
            SetRect(_scrimTop, 0f, 0f, ovW, Mathf.Max(0f, r.yMin));
            SetRect(_scrimBottom, 0f, r.yMax, ovW, Mathf.Max(0f, ovH - r.yMax));
            SetRect(_scrimLeft, 0f, r.yMin, Mathf.Max(0f, r.xMin), r.height);
            SetRect(_scrimRight, r.xMax, r.yMin, Mathf.Max(0f, ovW - r.xMax), r.height);
            SetVisible(_scrimTop, r.yMin > 0.5f);
            SetVisible(_scrimBottom, ovH - r.yMax > 0.5f);
            SetVisible(_scrimLeft, r.xMin > 0.5f);
            SetVisible(_scrimRight, ovW - r.xMax > 0.5f);
        }

        private void ApplyFullScrim(float ovW, float ovH)
        {
            SetRect(_scrimTop, 0f, 0f, ovW, ovH);
            SetVisible(_scrimTop, true);
            SetVisible(_scrimBottom, false);
            SetVisible(_scrimLeft, false);
            SetVisible(_scrimRight, false);
        }

        private void ApplySpotlightFrames(Rect r)
        {
            if (_spotGlow != null)
            {
                SetRect(_spotGlow, r.xMin - 4f, r.yMin - 4f, r.width + 8f, r.height + 8f);
                _spotGlow.style.display = DisplayStyle.Flex;
            }
            if (_spotRing != null)
            {
                SetRect(_spotRing, r.xMin - 1f, r.yMin - 1f, r.width + 2f, r.height + 2f);
                _spotRing.style.display = DisplayStyle.Flex;
            }
        }

        private void PositionCardAvoidingSpot(Rect spot, float ovW, float ovH)
        {
            float cardW = _card.resolvedStyle.width;
            float cardH = _card.resolvedStyle.height;
            if (float.IsNaN(cardW) || cardW < 100f) cardW = Mathf.Clamp(ovW * 0.41f, MinCardWidth, PreferredCardWidth);
            if (float.IsNaN(cardH) || cardH < 100f) cardH = 310f;

            float rightSpace = ovW - spot.xMax - CardMarginPx - CardGapPx;
            float leftSpace = spot.xMin - CardMarginPx - CardGapPx;
            float bottomSpace = ovH - spot.yMax - CardMarginPx - CardGapPx;
            float topSpace = spot.yMin - CardMarginPx - CardGapPx;

            float x;
            float y;

            if (rightSpace >= cardW)
            {
                x = spot.xMax + CardGapPx;
                y = spot.center.y - cardH * 0.5f;
            }
            else if (leftSpace >= cardW)
            {
                x = spot.xMin - CardGapPx - cardW;
                y = spot.center.y - cardH * 0.5f;
            }
            else if (bottomSpace >= cardH)
            {
                x = spot.center.x - cardW * 0.5f;
                y = spot.yMax + CardGapPx;
            }
            else if (topSpace >= cardH)
            {
                x = spot.center.x - cardW * 0.5f;
                y = spot.yMin - CardGapPx - cardH;
            }
            else if (spot.center.x > ovW * 0.5f)
            {
                x = CardMarginPx;
                y = ovH * 0.5f - cardH * 0.5f;
            }
            else
            {
                x = ovW - cardW - CardMarginPx;
                y = ovH * 0.5f - cardH * 0.5f;
            }

            float maxX = Mathf.Max(CardMarginPx, ovW - cardW - CardMarginPx);
            float maxY = Mathf.Max(CardMarginPx, ovH - cardH - CardMarginPx);
            _card.style.left = Mathf.Clamp(x, CardMarginPx, maxX);
            _card.style.top = Mathf.Clamp(y, CardMarginPx, maxY);
        }

        private void CenterCard(float ovW, float ovH)
        {
            float cardW = _card.resolvedStyle.width;
            float cardH = _card.resolvedStyle.height;
            if (float.IsNaN(cardW) || cardW < 100f) cardW = Mathf.Clamp(ovW * 0.41f, MinCardWidth, PreferredCardWidth);
            if (float.IsNaN(cardH) || cardH < 100f) cardH = 310f;
            _card.style.left = Mathf.Max(CardMarginPx, (ovW - cardW) * 0.5f);
            _card.style.top = Mathf.Max(CardMarginPx, (ovH - cardH) * 0.5f);
        }

        private void UpdateSyronAuraGeometry()
        {
            if (_syronStage == null) return;
            Rect cr = _syronStage.contentRect;
            float contentW = cr.width;
            float contentH = cr.height;
            if (float.IsNaN(contentW) || float.IsNaN(contentH) || contentW <= 1f || contentH <= 1f) return;

            float fitW;
            float fitH;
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

            float fitX = cr.x + (contentW - fitW) * 0.5f;
            float fitY = cr.y + (contentH - fitH);

            if (_syronPortraitImg != null)
            {
                _syronPortraitImg.style.left = fitX;
                _syronPortraitImg.style.top = fitY;
                _syronPortraitImg.style.right = StyleKeyword.Auto;
                _syronPortraitImg.style.bottom = StyleKeyword.Auto;
                _syronPortraitImg.style.width = fitW;
                _syronPortraitImg.style.height = fitH;
            }

            float haloX = fitX + fitW * 0.499f;
            float haloY = fitY + fitH * 0.257f;
            PlaceCenteredSquare(_auraNebula, haloX, haloY, fitW * 1.24f);
            PlaceCenteredSquare(_auraAstroOuter, haloX, haloY, fitW * 1.06f);
            PlaceCenteredSquare(_auraAstroInner, haloX, haloY, fitW * 0.90f);
        }

        // ---------------------------------------------------------------- Helpers

        private static VisualElement CreateScrimPane(string name)
        {
            var pane = new VisualElement { name = name, pickingMode = PickingMode.Position };
            pane.AddToClassList("pd-rctut-scrim");
            pane.RegisterCallback<MouseDownEvent>(evt => evt.StopPropagation());
            pane.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
            return pane;
        }

        private static VisualElement CreateCorner(string cornerClass)
        {
            var corner = new VisualElement { pickingMode = PickingMode.Ignore };
            corner.AddToClassList("pd-rctut-spot-corner");
            corner.AddToClassList(cornerClass);
            return corner;
        }

        private static Label CreatePreLocalizedLabel(string name, string className)
        {
            var lbl = new Label { name = name, pickingMode = PickingMode.Ignore };
            lbl.userData = PreLocalizedText.Marker;
            lbl.AddToClassList(className);
            return lbl;
        }

        private static Image CreateAuraLayer(string name, string texPath)
        {
            var img = new Image
            {
                name = name,
                image = LoadTexture(texPath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.AddToClassList("pd-rctut-aura-layer");
            img.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            return img;
        }

        private static void PlaceCenteredSquare(VisualElement el, float cx, float cy, float size)
        {
            if (el == null) return;
            float half = size * 0.5f;
            el.style.left = cx - half;
            el.style.top = cy - half;
            el.style.width = size;
            el.style.height = size;
            el.style.display = DisplayStyle.Flex;
        }

        private static void SetRect(VisualElement el, float x, float y, float w, float h)
        {
            if (el == null) return;
            el.style.left = x;
            el.style.top = y;
            el.style.width = Mathf.Max(0f, w);
            el.style.height = Mathf.Max(0f, h);
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el != null)
                el.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void SetBorderColor(VisualElement el, Color color)
        {
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        private static Texture2D LoadTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (TextureCache.TryGetValue(resourcePath, out Texture2D cached) && cached != null)
                return cached;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
                TextureCache[resourcePath] = tex;
            return tex;
        }
    }
}
