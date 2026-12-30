using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Arsenal Orbital AAA da Nave-Mãe (UI Toolkit + ShipEquipmentModal.uss):
    /// - Fundo orbital cinematográfico em tela cheia (bg_ship_armory_sanctum) com painéis obsidiana translúcidos.
    /// - Esquerda: 4 Sistemas (SYS-01..04) com L-brackets, status ONLINE/OFFLINE e destaque de sinergia ao vivo;
    ///   8 Medidores Táticos com preview dinâmico de delta ao passar o mouse nos módulos do estoque;
    ///   Estoque filtrado exclusivamente para <see cref="ItemCategory.ShipPart"/> com filtros 1-clique e botões
    ///   <see cref="QuantumLiquidMetalButtonFx"/> (tema Aqua).
    /// - Direita: Doca seca 3D full-bleed (bg_ship_drydock_bay + <see cref="Ship3DInspectionStage"/>),
    ///   telemetria AZM/ELV/ZOOM ao vivo e Matriz das 7 Skills (6 em grade 2x3 + 7a assinatura em largura total).
    /// </summary>
    public sealed class ShipEquipmentModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/ShipEquipmentModal";
        public const string ArmoryBackdropResourcePath = "Textures/UI/SpaceCombat/Armory/bg_ship_armory_sanctum";
        public const string DrydockBayResourcePath = "Textures/UI/SpaceCombat/Armory/bg_ship_drydock_bay";
        public const string CloseButtonIconResourcePath = "Textures/UI/SpaceCombat/Armory/btn_armory_close_x";
        public const string PowerFrameResourcePath = "Textures/UI/SpaceCombat/hud_frame_space_power";
        public const string PowerIconResourcePath = "Textures/UI/SpaceCombat/icon_space_power_core";
        public const string SovereignsFrameResourcePath = "Textures/UI/SpaceCombat/hud_frame_space_sovereigns";
        public const string SovereignsIconResourcePath = CosmicTheme.IconSovereignCoin3D;
        public const string EquipAlertFrameResourcePath = "Textures/UI/SaveSlots/frame_saveload_alert_success";
        public const string EquipAlertAuraResourcePath = "Textures/UI/SaveSlots/vfx_saveload_aura_success";
        public const string EquipAlertBurstResourcePath = "Textures/UI/ShipForge/vfx_ship_forge_result_burst";
        public const string EquipAlertOrbResourcePath = "Textures/UI/SaveSlots/vfx_saveload_particle_orb";
        public const string EquipAlertStarResourcePath = "Textures/UI/SaveSlots/vfx_saveload_particle_star";
        public const string EquipAlertStreakResourcePath = "Textures/UI/SaveSlots/vfx_saveload_particle_streak";
        public const float EquipAlertAutoDismissSeconds = 2.4f;
        private const float EquipAlertCloseDuration = 0.26f;
        private const int EquipAlertParticleCount = 24;

        private sealed class EquipBurstParticle
        {
            public VisualElement El;
            public float Angle;
            public float Radius;
            public float Travel;
            public float Speed;
            public float Phase;
            public float Spin;
            public float BaseAlpha;
            public bool IsStreak;
        }

        private static readonly Dictionary<string, Texture2D> IconCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private sealed class StatCellRef
        {
            public VisualElement Cell;
            public Label ValueLbl;
            public Label BonusLbl;
            public VisualElement FillBar;
            public VisualElement DeltaBar;
            public float CurrentValue;
            public float MaxScale;
            public string BaseBonusText;
            public string UnitSuffix;
            public string FormatString;
            public string Prefix;
        }

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private StyleSheet _sheet;

        private Ship3DInspectionStage _shipStage;
        private GameSession _session;
        private Action _onClose;
        private Action _onLoadoutChanged;

        private VisualElement _backdrop;
        private VisualElement _shell;
        private VisualElement _window;
        private Label _kickerLbl;
        private Label _shipRolePillLbl;
        private Label _titleLbl;
        private Label _powerKickerLbl;
        private Label _powerPillLbl;
        private Label _goldKickerLbl;
        private Label _goldPillLbl;

        private Label _slotsSectionLbl;
        private Label _slotsCountBadgeLbl;
        private Label _statsSectionLbl;
        private VisualElement _slotsGridHost;
        private VisualElement _statsGridHost;
        private readonly Dictionary<MothershipSlotType, VisualElement> _slotCards =
            new Dictionary<MothershipSlotType, VisualElement>(4);
        private readonly List<StatCellRef> _statCells = new List<StatCellRef>(8);

        private Button _tabOwnedBtn;
        private Button _filterClearBtn;
        private readonly List<(MothershipSlotType? Filter, string LabelPt, string LabelEn, Button Btn)> _filterPillButtons =
            new List<(MothershipSlotType?, string, string, Button)>(5);
        private ScrollView _invScroll;
        private readonly List<QuantumLiquidMetalButtonFx> _qlmButtons = new List<QuantumLiquidMetalButtonFx>();
        private IVisualElementScheduledItem _animSchedule;
        private float _animClock;

        private Label _stageHintLbl;
        private Label _stageAzmLbl;
        private Label _stageZoomLbl;
        private VisualElement _stageViewport;
        private Image _stageImg;
        private VisualElement _skillsPanelHost;
        private int _lastTelemetryAzm = int.MinValue;
        private int _lastTelemetryElv = int.MinValue;
        private int _lastTelemetryZoom = int.MinValue;

        private VisualElement _feedbackToastHost;
        private Label _feedbackLbl;

        // ---- Modal de Confirmação AAA ao Equipar Módulo na Nave ----
        private VisualElement _equipAlertScrim;
        private VisualElement _equipAlertAura;
        private VisualElement _equipAlertBurst;
        private VisualElement _equipAlertParticleField;
        private VisualElement _equipAlertWindow;
        private VisualElement _equipAlertMedallionAura;
        private VisualElement _equipAlertMedallionRing;
        private Image _equipAlertItemImg;
        private Label _equipAlertSealLbl;
        private Label _equipAlertTitleLbl;
        private Label _equipAlertItemNameLbl;
        private Label _equipAlertSubtitleLbl;
        private Label _equipAlertSysPillLbl;
        private Label _equipAlertPowerPillLbl;
        private VisualElement _equipAlertChipsRow;
        private Label _equipAlertFootLbl;
        private VisualElement _equipAlertTimerFill;
        private readonly List<EquipBurstParticle> _equipAlertParticles = new List<EquipBurstParticle>(EquipAlertParticleCount);
        private bool _equipAlertOpen;
        private bool _equipAlertClosing;
        private float _equipAlertElapsed;
        private float _equipAlertCloseTimer;
        private float _equipAlertDuration = EquipAlertAutoDismissSeconds;

        private MothershipSlotType? _selectedSlotFilter;
        private MothershipSkillId _selectedSkillId = MothershipSkillId.LaserTwin;
        private MothershipSlotType? _hoveredItemSlot;
        private MothershipLoadoutState _currentLoadout;
        private MothershipComputedStats _currentStats;
        private bool _draggingStage;
        private Vector2 _lastPointerPos;
        private string _feedbackMsg = "";
        private bool _feedbackIsError;
        private IVisualElementScheduledItem _feedbackHideSchedule;
        private GameLanguage _lastBuiltLanguage = GameLanguage.BR;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        private static ShipEquipmentModalView _activeInstance;
        public static bool IsAnyOpen => _activeInstance != null && _activeInstance.IsOpen;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public bool IsEquipAlertOpen => _equipAlertOpen;
        public bool IsArsenalCatalogAllowed => false;
        public Ship3DInspectionStage ShipStage => _shipStage;

        public void Initialize(
            UIThemeAndPanelManager uiTheme,
            Action onClose,
            Action onLoadoutChanged = null,
            Action onOpenShipForge = null)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onLoadoutChanged = onLoadoutChanged;
            // A Forja Espacial fica exclusivamente do outro lado do Hangar — não exibir atalho de forja neste painel.
            _ = onOpenShipForge;
            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session, bool allowArsenalCatalog = false, bool startOnArsenalTab = false)
        {
            _session = session;
            EnsureBuilt();
            if (_backdrop == null) return;

            if (_session != null)
                MothershipLoadoutSystem.EnsureStarterModulesIfEmpty(_session.GetOrCreateMothershipLoadout(), _session.Inventory);

            if (_shipStage != null)
            {
                if (_session != null)
                    _shipStage.SetDisplayedShip(_session.GetActivePilotShip());
                _shipStage.ResetOrbit();
                _shipStage.SetStageVisible(true);
                if (_stageViewport != null)
                    SyncStageViewportResolution(_stageViewport.resolvedStyle.width, _stageViewport.resolvedStyle.height);
                if (_stageImg != null) _stageImg.image = _shipStage.StageTexture;
            }

            _feedbackMsg = "";
            _feedbackIsError = false;
            _hoveredItemSlot = null;
            _lastTelemetryAzm = int.MinValue;
            _lastTelemetryElv = int.MinValue;
            _lastTelemetryZoom = int.MinValue;

            RefreshAll();
            UpdateStageTelemetry(true);

            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("ship_menu", true);

            StartAnimationLoop();

            if (_shell != null)
            {
                if (Application.isPlaying)
                {
                    _shell.AddToClassList("shipmenu-shell--entering");
                    _shell.schedule.Execute(() => _shell?.RemoveFromClassList("shipmenu-shell--entering")).ExecuteLater(16);
                }
                else
                {
                    _shell.RemoveFromClassList("shipmenu-shell--entering");
                }
            }
        }

        public void Hide()
        {
            _draggingStage = false;
            _hoveredItemSlot = null;
            ResetEquipAlertImmediate();
            StopAnimationLoop();
            _feedbackHideSchedule?.Pause();
            _feedbackHideSchedule = null;
            _feedbackMsg = "";
            _feedbackIsError = false;
            if (_feedbackToastHost != null) _feedbackToastHost.style.display = DisplayStyle.None;
            if (_shipStage != null) _shipStage.SetStageVisible(false);
            if (_backdrop != null)
            {
                bool wasOpen = _backdrop.style.display == DisplayStyle.Flex;
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
                if (wasOpen) SfxBus.RaisePanel("ship_menu", false);
            }
        }

        public void RequestClose()
        {
            if (TryDismissEquipAlert()) return;
            Hide();
            _onClose?.Invoke();
        }

        private void StartAnimationLoop()
        {
            if (!Application.isPlaying || _window == null) return;
            _animSchedule?.Pause();
            _animClock = 0f;
            _animSchedule = _window.schedule.Execute(TickLiveEffects).Every(33);
        }

        private void StopAnimationLoop()
        {
            _animSchedule?.Pause();
            _animSchedule = null;
        }

        private void TickLiveEffects()
        {
            if (!IsOpen) return;
            if (LocalizationCatalog.ActiveLanguage != _lastBuiltLanguage)
                RefreshAll();
            const float dt = 0.033f;
            _animClock += dt;
            for (int i = 0; i < _qlmButtons.Count; i++)
                _qlmButtons[i]?.Tick(_animClock);
            UpdateStageTelemetry(false);
            TickEquipAlert(dt);
        }

        private void OnDestroy()
        {
            if (_activeInstance == this)
                _activeInstance = null;
            StopAnimationLoop();
            _qlmButtons.Clear();
            _equipAlertParticles.Clear();
            _feedbackHideSchedule?.Pause();
            _feedbackHideSchedule = null;
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_standaloneDocument != null && _standaloneDocument.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneDocument.rootVisualElement);
            if (_standaloneDocGo != null)
            {
                if (Application.isPlaying) Destroy(_standaloneDocGo);
                else DestroyImmediate(_standaloneDocGo);
                _standaloneDocGo = null;
                _standaloneDocument = null;
            }
            if (_standalonePanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_standalonePanelSettings);
                else DestroyImmediate(_standalonePanelSettings);
                _standalonePanelSettings = null;
            }
            _built = false;
        }

        private VisualElement ResolveHostRoot()
        {
            if (_uiTheme == null)
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();

            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null)
                    return _uiTheme.Root;
            }

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("ShipEquipmentModal_UIDoc");
                if (gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(_standaloneDocGo, gameObject.scene);
                _standaloneDocGo.SetActive(false);
                _standaloneDocument = _standaloneDocGo.AddComponent<UIDocument>();

                var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
                _standalonePanelSettings = sharedPs != null
                    ? Instantiate(sharedPs)
                    : ScriptableObject.CreateInstance<PanelSettings>();
                if (_standalonePanelSettings.themeStyleSheet == null)
                {
                    var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                    if (defaultTheme != null) _standalonePanelSettings.themeStyleSheet = defaultTheme;
                }
                _standalonePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePanelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _standalonePanelSettings.match = 0.5f;
                _standalonePanelSettings.sortingOrder = 266;
                _standaloneDocument.panelSettings = _standalonePanelSettings;
                _standaloneDocGo.SetActive(true);
            }

            var root = _standaloneDocument != null ? _standaloneDocument.rootVisualElement : null;
            if (root != null)
            {
                root.pickingMode = PickingMode.Ignore;
                root.style.position = Position.Relative;
                root.style.flexGrow = 1;
                root.style.width = Length.Percent(100);
                root.style.height = Length.Percent(100);
                UIInputBlocker.RegisterPanelRoot(root);
            }
            return root;
        }

        private void EnsureBuilt()
        {
            if (_shipStage == null)
            {
                _shipStage = GetComponent<Ship3DInspectionStage>() ?? gameObject.AddComponent<Ship3DInspectionStage>();
                _shipStage.EnsureBuilt();
            }

            if (_built && _backdrop != null && _backdrop.parent != null)
                return;

            var hostRoot = ResolveHostRoot();
            if (hostRoot == null) return;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !hostRoot.styleSheets.Contains(_sheet))
                hostRoot.styleSheets.Add(_sheet);

            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }

            _backdrop = new VisualElement { name = "ShipEquipmentModalBackdrop" };
            _backdrop.AddToClassList("shipmenu-backdrop");
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.display = DisplayStyle.None;
            if (_sheet != null) _backdrop.styleSheets.Add(_sheet);

            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop) RequestClose();
            });

            _shell = new VisualElement { name = "ShipMenuShell" };
            _shell.AddToClassList("shipmenu-shell");

            _window = new VisualElement { name = "ShipMenuWindow" };
            _window.AddToClassList("shipmenu-window");

            // Fundo orbital cinematográfico full-bleed (pórtico espacial + nebulosa + horizonte planetário)
            var sanctumTex = LoadIcon(ArmoryBackdropResourcePath);
            if (sanctumTex != null)
            {
                var bgImg = new Image
                {
                    name = "ShipArmorySanctumBg",
                    image = sanctumTex,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                bgImg.AddToClassList("shipmenu-sanctum-bg");
                _window.Add(bgImg);
            }

            var sanctumScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            sanctumScrim.AddToClassList("shipmenu-sanctum-scrim");
            _window.Add(sanctumScrim);

            // Filete energético superior ultrafino (obsidiana-ciano-ouro com diamante central)
            var beam = new VisualElement { pickingMode = PickingMode.Ignore };
            beam.AddToClassList("shipmenu-top-beam");
            var bWingL = new VisualElement { pickingMode = PickingMode.Ignore }; bWingL.AddToClassList("shipmenu-beam-wing");
            var bCoreL = new VisualElement { pickingMode = PickingMode.Ignore }; bCoreL.AddToClassList("shipmenu-beam-core");
            var bCenterGem = new VisualElement { pickingMode = PickingMode.Ignore }; bCenterGem.AddToClassList("shipmenu-beam-gem");
            var bCoreR = new VisualElement { pickingMode = PickingMode.Ignore }; bCoreR.AddToClassList("shipmenu-beam-core");
            var bWingR = new VisualElement { pickingMode = PickingMode.Ignore }; bWingR.AddToClassList("shipmenu-beam-wing");
            beam.Add(bWingL);
            beam.Add(bCoreL);
            beam.Add(bCenterGem);
            beam.Add(bCoreR);
            beam.Add(bWingR);
            _window.Add(beam);

            BuildHeader();
            BuildBody();
            BuildFeedbackToast();
            BuildEquipSuccessModal();

            _shell.Add(_window);
            _backdrop.Add(_shell);
            if (_equipAlertScrim != null) _backdrop.Add(_equipAlertScrim);
            hostRoot.Add(_backdrop);
            _built = true;
        }

        private void BuildHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("shipmenu-header");

            var left = new VisualElement();
            left.AddToClassList("shipmenu-header-left");

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("shipmenu-kicker-row");
            var liveDot = new VisualElement { pickingMode = PickingMode.Ignore };
            liveDot.AddToClassList("shipmenu-live-dot");
            _kickerLbl = new Label();
            _kickerLbl.AddToClassList("shipmenu-kicker");
            _shipRolePillLbl = new Label();
            _shipRolePillLbl.AddToClassList("shipmenu-role-pill");
            kickerRow.Add(liveDot);
            kickerRow.Add(_kickerLbl);
            kickerRow.Add(_shipRolePillLbl);

            _titleLbl = new Label();
            _titleLbl.AddToClassList("shipmenu-title");

            left.Add(kickerRow);
            left.Add(_titleLbl);

            var right = new VisualElement();
            right.AddToClassList("shipmenu-header-right");

            var powerBadge = BuildCosmicHeaderBadge(
                "ShipPowerCosmicBadge",
                PowerFrameResourcePath,
                PowerIconResourcePath,
                isGold: false,
                out _powerKickerLbl,
                out _powerPillLbl);

            var goldBadge = BuildCosmicHeaderBadge(
                "ShipGoldCosmicBadge",
                SovereignsFrameResourcePath,
                SovereignsIconResourcePath,
                isGold: true,
                out _goldKickerLbl,
                out _goldPillLbl);

            // Botão fechar esculpido PNG transparente (zero glifo Unicode deslocado)
            var closeBtn = new Button(RequestClose) { name = "ShipMenuCloseButton", text = "" };
            closeBtn.AddToClassList("shipmenu-close-btn");
            var closeTex = LoadIcon(CloseButtonIconResourcePath);
            if (closeTex != null)
            {
                var closeImg = new Image
                {
                    name = "ShipMenuCloseIcon",
                    image = closeTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                closeImg.AddToClassList("shipmenu-close-btn-img");
                closeBtn.Add(closeImg);
            }
            else
            {
                closeBtn.text = "✕";
            }

            right.Add(powerBadge);
            right.Add(goldBadge);
            right.Add(closeBtn);

            header.Add(left);
            header.Add(right);
            _window.Add(header);
        }

        private VisualElement BuildCosmicHeaderBadge(
            string badgeName,
            string framePath,
            string iconPath,
            bool isGold,
            out Label kickerOut,
            out Label valueOut)
        {
            var badge = new VisualElement { name = badgeName };
            badge.AddToClassList("shipmenu-cosmic-badge");
            badge.AddToClassList(isGold ? "shipmenu-cosmic-badge--gold" : "shipmenu-cosmic-badge--power");
            badge.pickingMode = PickingMode.Ignore;

            var bgTex = LoadIcon(framePath);
            if (bgTex != null)
            {
                var bgImg = new Image
                {
                    image = bgTex,
                    scaleMode = ScaleMode.StretchToFill
                };
                bgImg.AddToClassList("shipmenu-cosmic-badge-bg");
                bgImg.pickingMode = PickingMode.Ignore;
                badge.Add(bgImg);
            }

            var content = new VisualElement();
            content.AddToClassList("shipmenu-cosmic-badge-content");
            content.pickingMode = PickingMode.Ignore;

            var iconTex = LoadIcon(iconPath);
            if (iconTex != null)
            {
                var iconImg = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit
                };
                iconImg.AddToClassList("shipmenu-cosmic-badge-icon");
                iconImg.pickingMode = PickingMode.Ignore;
                content.Add(iconImg);
            }

            var textStack = new VisualElement();
            textStack.AddToClassList("shipmenu-cosmic-badge-text");
            textStack.pickingMode = PickingMode.Ignore;

            kickerOut = new Label();
            kickerOut.AddToClassList("shipmenu-cosmic-badge-kicker");
            if (isGold) kickerOut.AddToClassList("shipmenu-cosmic-badge-kicker--gold");
            kickerOut.pickingMode = PickingMode.Ignore;

            valueOut = new Label();
            valueOut.AddToClassList("shipmenu-cosmic-badge-value");
            if (isGold) valueOut.AddToClassList("shipmenu-cosmic-badge-value--gold");
            valueOut.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1.5f),
                blurRadius = 3f,
                color = new Color(0f, 0f, 0f, 0.92f)
            };
            valueOut.pickingMode = PickingMode.Ignore;

            textStack.Add(kickerOut);
            textStack.Add(valueOut);
            content.Add(textStack);
            badge.Add(content);
            return badge;
        }

        private static void AddCornerBrackets(VisualElement host, string variantClass)
        {
            string[] posClasses =
            {
                "shipmenu-bracket--tl",
                "shipmenu-bracket--tr",
                "shipmenu-bracket--bl",
                "shipmenu-bracket--br"
            };
            for (int i = 0; i < posClasses.Length; i++)
            {
                var b = new VisualElement { pickingMode = PickingMode.Ignore };
                b.AddToClassList("shipmenu-bracket");
                b.AddToClassList(posClasses[i]);
                if (!string.IsNullOrEmpty(variantClass))
                    b.AddToClassList(variantClass);
                host.Add(b);
            }
        }

        private VisualElement BuildSectionHeader(string labelText, out Label titleLblOut, out Label rightBadgeOut)
        {
            var row = new VisualElement();
            row.AddToClassList("shipmenu-section-row");
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("shipmenu-section-accent");
            titleLblOut = new Label(labelText);
            titleLblOut.AddToClassList("shipmenu-section-lbl");
            row.Add(bar);
            row.Add(titleLblOut);

            rightBadgeOut = new Label();
            rightBadgeOut.AddToClassList("shipmenu-section-badge");
            rightBadgeOut.style.display = DisplayStyle.None;
            row.Add(rightBadgeOut);
            return row;
        }

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("shipmenu-body");

            // ---- ESQUERDA (53%): 4 SISTEMAS + 8 MEDIDORES TÁTICOS + ARMAZÉM EXCLUSIVO ----
            var leftCol = new VisualElement();
            leftCol.AddToClassList("shipmenu-left-col");

            leftCol.Add(BuildSectionHeader(
                LocalizationCatalog.T(
                    "SISTEMAS DA NAVE-MÃE (4 SLOTS)",
                    "MOTHERSHIP SYSTEMS (4 SLOTS)"),
                out _slotsSectionLbl,
                out _slotsCountBadgeLbl));
            _slotsCountBadgeLbl.style.display = DisplayStyle.Flex;

            _slotsGridHost = new VisualElement();
            _slotsGridHost.AddToClassList("shipmenu-slots-grid");
            leftCol.Add(_slotsGridHost);

            leftCol.Add(BuildSectionHeader(
                LocalizationCatalog.T(
                    "TELEMETRIA & ATRIBUTOS TÁTICOS",
                    "TACTICAL TELEMETRY & ATTRIBUTES"),
                out _statsSectionLbl,
                out _));

            _statsGridHost = new VisualElement();
            _statsGridHost.AddToClassList("shipmenu-stats-grid");
            leftCol.Add(_statsGridHost);

            var invBox = new VisualElement();
            invBox.AddToClassList("shipmenu-inv-box");
            AddCornerBrackets(invBox, "shipmenu-bracket--cyan");

            var toolbar = new VisualElement();
            toolbar.AddToClassList("shipmenu-inv-toolbar");

            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("shipmenu-tabs-row");

            _tabOwnedBtn = new Button(() => { _selectedSlotFilter = null; RefreshAll(); }) { name = "ShipTabOwned" };
            _tabOwnedBtn.AddToClassList("shipmenu-tab-btn");
            tabsRow.Add(_tabOwnedBtn);

            _filterPillButtons.Clear();
            var pills = new (MothershipSlotType? Filter, string LabelPt, string LabelEn, string ModClass)[]
            {
                (null, "TODOS", "ALL", "shipmenu-pill--all"),
                (MothershipSlotType.Weapon, "ARMAS", "WEAPONS", "shipmenu-pill--weapon"),
                (MothershipSlotType.ForceField, "ESCUDO", "SHIELD", "shipmenu-pill--shield"),
                (MothershipSlotType.WarpDrive, "DOBRA", "WARP", "shipmenu-pill--warp"),
                (MothershipSlotType.RegenAi, "IA", "AI", "shipmenu-pill--ai")
            };
            for (int i = 0; i < pills.Length; i++)
            {
                var p = pills[i];
                var pillBtn = new Button(() =>
                {
                    _selectedSlotFilter = p.Filter;
                    RefreshAll();
                })
                {
                    name = p.Filter.HasValue ? "ShipFilterPill_" + p.Filter.Value : "ShipFilterPill_All",
                    text = LocalizationCatalog.T(p.LabelPt, p.LabelEn)
                };
                pillBtn.AddToClassList("shipmenu-filter-pill");
                pillBtn.AddToClassList(p.ModClass);
                tabsRow.Add(pillBtn);
                _filterPillButtons.Add((p.Filter, p.LabelPt, p.LabelEn, pillBtn));
            }

            _filterClearBtn = new Button(() => { _selectedSlotFilter = null; RefreshAll(); }) { name = "ShipFilterClearBtn" };
            _filterClearBtn.AddToClassList("shipmenu-filter-clear");

            toolbar.Add(tabsRow);
            toolbar.Add(_filterClearBtn);
            invBox.Add(toolbar);

            _invScroll = new ScrollView(ScrollViewMode.Vertical) { name = "ShipInventoryScroll" };
            _invScroll.AddToClassList("shipmenu-inv-scroll");
            invBox.Add(_invScroll);

            leftCol.Add(invBox);

            // ---- DIREITA (47%): DOCA SECA 3D FULL-BLEED + MATRIZ 7 SKILLS + INSPETOR ----
            var rightCol = new VisualElement();
            rightCol.AddToClassList("shipmenu-right-col");

            _stageViewport = new VisualElement { name = "Ship3DStageViewport" };
            _stageViewport.AddToClassList("shipmenu-stage-viewport");

            var drydockTex = LoadIcon(DrydockBayResourcePath);
            if (drydockTex != null)
            {
                var drydockBg = new Image
                {
                    name = "ShipDrydockBayBg",
                    image = drydockTex,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                drydockBg.AddToClassList("shipmenu-stage-drydock-bg");
                _stageViewport.Add(drydockBg);
            }

            _stageImg = new Image
            {
                scaleMode = ScaleMode.StretchToFill,
                image = _shipStage != null ? _shipStage.StageTexture : null
            };
            _stageImg.AddToClassList("shipmenu-stage-img");
            _stageImg.pickingMode = PickingMode.Ignore;
            _stageViewport.Add(_stageImg);

            AddCornerBrackets(_stageViewport, "shipmenu-bracket--reticle");

            _stageHintLbl = new Label { name = "Ship3DStageHint", pickingMode = PickingMode.Ignore };
            _stageHintLbl.AddToClassList("shipmenu-stage-hint");
            _stageViewport.Add(_stageHintLbl);

            // Micro-telemetria nas quinas inferiores do palco 3D
            var bottomTelem = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomTelem.AddToClassList("shipmenu-stage-telemetry-bar");

            _stageAzmLbl = new Label { name = "ShipStageAzmTelemetry", pickingMode = PickingMode.Ignore };
            _stageAzmLbl.AddToClassList("shipmenu-stage-telemetry-txt");

            var rightTelemWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            rightTelemWrap.AddToClassList("shipmenu-stage-telemetry-right");
            var holoDot = new VisualElement { pickingMode = PickingMode.Ignore };
            holoDot.AddToClassList("shipmenu-holo-dot");
            _stageZoomLbl = new Label { name = "ShipStageZoomTelemetry", pickingMode = PickingMode.Ignore };
            _stageZoomLbl.AddToClassList("shipmenu-stage-telemetry-txt");
            _stageZoomLbl.AddToClassList("shipmenu-stage-telemetry-txt--cyan");
            rightTelemWrap.Add(holoDot);
            rightTelemWrap.Add(_stageZoomLbl);

            bottomTelem.Add(_stageAzmLbl);
            bottomTelem.Add(rightTelemWrap);
            _stageViewport.Add(bottomTelem);

            _stageViewport.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                SyncStageViewportResolution(evt.newRect.width, evt.newRect.height);
            });

            _stageViewport.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.clickCount >= 2)
                {
                    _shipStage?.ResetOrbit();
                    UpdateStageTelemetry(true);
                    return;
                }
                _draggingStage = true;
                _lastPointerPos = evt.position;
                _stageViewport.CapturePointer(evt.pointerId);
            });
            _stageViewport.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_draggingStage) return;
                Vector2 cur = evt.position;
                Vector2 delta = cur - _lastPointerPos;
                _lastPointerPos = cur;
                _shipStage?.AddOrbitDelta(delta.x, delta.y);
                UpdateStageTelemetry(false);
            });
            _stageViewport.RegisterCallback<PointerUpEvent>(evt =>
            {
                _draggingStage = false;
                if (_stageViewport.HasPointerCapture(evt.pointerId))
                    _stageViewport.ReleasePointer(evt.pointerId);
            });
            _stageViewport.RegisterCallback<PointerCancelEvent>(evt =>
            {
                _draggingStage = false;
                if (_stageViewport.HasPointerCapture(evt.pointerId))
                    _stageViewport.ReleasePointer(evt.pointerId);
            });
            _stageViewport.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                _draggingStage = false;
            });
            _stageViewport.RegisterCallback<WheelEvent>(evt =>
            {
                _shipStage?.AddZoomDelta(evt.delta.y);
                UpdateStageTelemetry(false);
                evt.StopPropagation();
            });
            rightCol.Add(_stageViewport);

            _skillsPanelHost = new VisualElement();
            _skillsPanelHost.AddToClassList("shipmenu-skills-panel");
            rightCol.Add(_skillsPanelHost);

            body.Add(leftCol);
            body.Add(rightCol);
            _window.Add(body);
        }

        private void UpdateStageTelemetry(bool force)
        {
            if (_shipStage == null || _stageAzmLbl == null || _stageZoomLbl == null) return;
            float normYaw = Mathf.Repeat(_shipStage.CurrentYawDegrees + 180f, 360f) - 180f;
            int azm = Mathf.RoundToInt(normYaw);
            int elv = Mathf.RoundToInt(_shipStage.CurrentPitchDegrees);
            int zoom = _shipStage.CurrentZoomPercent;

            if (force || azm != _lastTelemetryAzm || elv != _lastTelemetryElv)
            {
                _lastTelemetryAzm = azm;
                _lastTelemetryElv = elv;
                string elvSign = elv >= 0 ? "+" : "";
                _stageAzmLbl.text = $"AZM {azm}° · ELV {elvSign}{elv}°";
            }
            if (force || zoom != _lastTelemetryZoom)
            {
                _lastTelemetryZoom = zoom;
                _stageZoomLbl.text = $"ZOOM {zoom}% · HOLO ONLINE";
            }
        }

        private void SyncStageViewportResolution(float widthPx, float heightPx)
        {
            if (_shipStage == null) return;
            if (_shipStage.ResizeToViewport(widthPx, heightPx) && _stageImg != null && _shipStage.StageTexture != null)
                _stageImg.image = _shipStage.StageTexture;
        }

        private void BuildFeedbackToast()
        {
            _activeInstance = this;
            _feedbackToastHost = new VisualElement { name = "ShipFeedbackToast" };
            _feedbackToastHost.AddToClassList("shipmenu-feedback-toast");
            _feedbackToastHost.pickingMode = PickingMode.Ignore;
            _feedbackToastHost.style.display = DisplayStyle.None;
            _feedbackToastHost.style.position = Position.Absolute;
            _feedbackToastHost.style.bottom = 32;
            _feedbackToastHost.style.left = Length.Percent(50);
            _feedbackToastHost.style.translate = new Translate(Length.Percent(-50f), 0);
            _feedbackToastHost.style.maxWidth = 620;
            _feedbackToastHost.style.paddingLeft = 18;
            _feedbackToastHost.style.paddingRight = 18;
            _feedbackToastHost.style.paddingTop = 9;
            _feedbackToastHost.style.paddingBottom = 9;
            _feedbackToastHost.style.borderTopLeftRadius = 10;
            _feedbackToastHost.style.borderTopRightRadius = 10;
            _feedbackToastHost.style.borderBottomLeftRadius = 10;
            _feedbackToastHost.style.borderBottomRightRadius = 10;
            _feedbackToastHost.style.borderTopWidth = 1.5f;
            _feedbackToastHost.style.borderBottomWidth = 1.5f;
            _feedbackToastHost.style.borderLeftWidth = 1.5f;
            _feedbackToastHost.style.borderRightWidth = 1.5f;
            _feedbackToastHost.style.backgroundColor = new Color(0.03f, 0.16f, 0.10f, 0.96f);

            _feedbackLbl = new Label();
            _feedbackLbl.AddToClassList("shipmenu-feedback-txt");
            _feedbackLbl.pickingMode = PickingMode.Ignore;
            _feedbackLbl.style.whiteSpace = WhiteSpace.Normal;
            _feedbackLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _feedbackToastHost.Add(_feedbackLbl);

            _backdrop.Add(_feedbackToastHost);
        }

        public void RefreshAll()
        {
            if (!_built) return;
            _lastBuiltLanguage = LocalizationCatalog.ActiveLanguage;
            var loadout = _session != null ? _session.GetOrCreateMothershipLoadout() : new MothershipLoadoutState();
            var stats = _session != null ? _session.GetMothershipStats() : MothershipLoadoutSystem.ComputeStats(loadout);
            var activeShip = _session != null ? _session.GetActivePilotShip() : PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;

            _currentLoadout = loadout;
            _currentStats = stats;

            _kickerLbl.text = LocalizationCatalog.T(
                "ARSENAL ORBITAL // EQUIPAMENTOS & SKILLS",
                "ORBITAL ARMORY // EQUIPMENT & SKILLS");
            _shipRolePillLbl.text = LocalizationCatalog.T(
                activeShip.RoleTagPt ?? "CAÇA DE BATALHA",
                activeShip.RoleTagEn ?? "BATTLE FIGHTER");
            _titleLbl.text = LocalizationCatalog.T(
                $"GESTÃO DA NAVE — {activeShip.Callsign} · ITENS & SKILLS",
                $"SHIP MANAGEMENT — {activeShip.Callsign} · ITEMS & SKILLS");
            _powerKickerLbl.text = LocalizationCatalog.T("PODER ESPACIAL", "SHIP POWER");
            _powerPillLbl.text = $"{stats.CombatPower:N0}";
            _goldKickerLbl.text = LocalizationCatalog.T("SOB", "SOB");
            _goldPillLbl.text = $"{gold:N0}";
            if (_slotsSectionLbl != null)
            {
                _slotsSectionLbl.text = LocalizationCatalog.T(
                    "SISTEMAS DA NAVE-MÃE (4 SLOTS)",
                    "MOTHERSHIP SYSTEMS (4 SLOTS)");
            }
            if (_statsSectionLbl != null)
            {
                _statsSectionLbl.text = LocalizationCatalog.T(
                    "TELEMETRIA & ATRIBUTOS TÁTICOS",
                    "TACTICAL TELEMETRY & ATTRIBUTES");
            }

            RebuildSlotsGrid(loadout);
            RebuildStatsGrid(stats);
            RebuildInventorySection(loadout);
            RebuildRightSkillsSummary(loadout, stats);
            SyncSlotSynergyClasses();

            _stageHintLbl.text = LocalizationCatalog.T("Arraste para girar · Scroll Zoom · 2× Resetar", "Drag to rotate · Scroll Zoom · 2× Reset");
            UpdateStageTelemetry(false);
            RefreshFeedback();
        }

        private static string GetSlotModifierClass(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon: return "weapon";
                case MothershipSlotType.ForceField: return "shield";
                case MothershipSlotType.WarpDrive: return "warp";
                case MothershipSlotType.RegenAi: return "ai";
                default: return "shield";
            }
        }

        private static string GetSlotCode(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon: return "SYS-01";
                case MothershipSlotType.ForceField: return "SYS-02";
                case MothershipSlotType.WarpDrive: return "SYS-03";
                case MothershipSlotType.RegenAi: return "SYS-04";
                default: return "SYS-00";
            }
        }

        private static string GetSlotShortLabel(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon: return LocalizationCatalog.T("ARMAS", "WEAPONS");
                case MothershipSlotType.ForceField: return LocalizationCatalog.T("ESCUDO", "SHIELD");
                case MothershipSlotType.WarpDrive: return LocalizationCatalog.T("DOBRA", "WARP");
                case MothershipSlotType.RegenAi: return LocalizationCatalog.T("IA", "AI");
                default: return "";
            }
        }

        private void RebuildSlotsGrid(MothershipLoadoutState loadout)
        {
            _slotsGridHost.Clear();
            _slotCards.Clear();

            MothershipSlotType[] slots =
            {
                MothershipSlotType.Weapon,
                MothershipSlotType.ForceField,
                MothershipSlotType.WarpDrive,
                MothershipSlotType.RegenAi
            };
            string[] emptyGlyphs = { "✦", "D", "V", "+" };

            int onlineCount = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                string mod = GetSlotModifierClass(slot);
                string eqId = loadout.GetEquippedId(slot);
                var def = !string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId) : null;
                bool isOnline = def != null;
                if (isOnline) onlineCount++;

                var card = new VisualElement { name = "ShipSlot_" + slot };
                card.AddToClassList("shipmenu-slot-card");
                card.AddToClassList("shipmenu-slot-card--" + mod);
                if (_selectedSlotFilter.HasValue && _selectedSlotFilter.Value == slot)
                    card.AddToClassList("shipmenu-slot-card--selected");
                AddCornerBrackets(card, "shipmenu-bracket--" + mod);

                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target is Button) return;
                    _selectedSlotFilter = (_selectedSlotFilter.HasValue && _selectedSlotFilter.Value == slot)
                        ? (MothershipSlotType?)null
                        : slot;
                    RefreshAll();
                });

                var iconBox = new VisualElement();
                iconBox.AddToClassList("shipmenu-slot-icon-box");
                iconBox.AddToClassList("shipmenu-slot-icon-box--" + mod);
                if (def != null)
                {
                    var img = new Image { image = LoadIcon(def.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleAndCrop };
                    img.AddToClassList("shipmenu-slot-icon");
                    iconBox.Add(img);
                }
                else
                {
                    var placeholderTex = LoadIcon(MothershipLoadoutSystem.GetSlotDefaultIconPath(slot));
                    if (placeholderTex != null)
                    {
                        var ghostImg = new Image
                        {
                            image = placeholderTex,
                            scaleMode = ScaleMode.ScaleAndCrop,
                            tintColor = new Color(0.55f, 0.72f, 0.88f, 0.34f)
                        };
                        ghostImg.AddToClassList("shipmenu-slot-icon");
                        iconBox.Add(ghostImg);
                    }
                    else
                    {
                        var g = new Label(emptyGlyphs[i]);
                        g.AddToClassList("shipmenu-slot-empty-glyph");
                        iconBox.Add(g);
                    }
                }

                var meta = new VisualElement();
                meta.AddToClassList("shipmenu-slot-meta");

                var topMeta = new VisualElement();
                topMeta.AddToClassList("shipmenu-slot-top-meta");

                var sysBadge = new Label(GetSlotCode(slot));
                sysBadge.AddToClassList("shipmenu-sys-code");
                sysBadge.AddToClassList("shipmenu-sys-code--" + mod);

                var statusPill = new VisualElement();
                statusPill.AddToClassList("shipmenu-status-pill");
                statusPill.AddToClassList(isOnline ? "shipmenu-status-pill--online" : "shipmenu-status-pill--offline");
                var statusDot = new VisualElement { pickingMode = PickingMode.Ignore };
                statusDot.AddToClassList("shipmenu-status-dot");
                statusDot.AddToClassList(isOnline ? "shipmenu-status-dot--online" : "shipmenu-status-dot--offline");
                var statusTxt = new Label(isOnline ? "ONLINE" : "OFFLINE");
                statusTxt.AddToClassList("shipmenu-status-txt");
                statusPill.Add(statusDot);
                statusPill.Add(statusTxt);

                topMeta.Add(sysBadge);
                topMeta.Add(statusPill);

                var typeLbl = new Label(LocalizationCatalog.T(
                    MothershipLoadoutSystem.GetSlotName(slot, false),
                    MothershipLoadoutSystem.GetSlotName(slot, true)));
                typeLbl.AddToClassList("shipmenu-slot-type");

                var nameLbl = new Label(def != null
                    ? LocalizationCatalog.TranslateText(def.Name)
                    : LocalizationCatalog.T("[Vazio — Clique para filtrar]", "[Empty — Click to filter]"));
                nameLbl.AddToClassList("shipmenu-slot-item-name");
                if (!isOnline) nameLbl.AddToClassList("shipmenu-slot-item-name--empty");

                var statsLbl = new Label(def != null
                    ? LocalizationCatalog.T(
                        MothershipLoadoutSystem.FormatPartBonusSummary(def, false),
                        MothershipLoadoutSystem.FormatPartBonusSummary(def, true))
                    : LocalizationCatalog.T(
                        MothershipLoadoutSystem.GetSlotRoleHint(slot, false),
                        MothershipLoadoutSystem.GetSlotRoleHint(slot, true)));
                statsLbl.AddToClassList("shipmenu-slot-item-stats");

                meta.Add(topMeta);
                meta.Add(typeLbl);
                meta.Add(nameLbl);
                meta.Add(statsLbl);

                card.Add(iconBox);
                card.Add(meta);

                if (def != null)
                {
                    var capturedSlot = slot;
                    var unequipBtn = new Button(() => OnUnequipSlot(capturedSlot))
                    {
                        text = LocalizationCatalog.T("Remover", "Remove")
                    };
                    unequipBtn.AddToClassList("shipmenu-slot-unequip");
                    card.Add(unequipBtn);
                }

                _slotCards[slot] = card;
                _slotsGridHost.Add(card);
            }

            if (_slotsCountBadgeLbl != null)
            {
                _slotsCountBadgeLbl.text = $"{onlineCount}/4 ONLINE";
                _slotsCountBadgeLbl.EnableInClassList("shipmenu-section-badge--full", onlineCount == 4);
            }
        }

        private void SyncSlotSynergyClasses()
        {
            var skillSlot = ResolveSynergySlotForSkill(_selectedSkillId);
            foreach (var kv in _slotCards)
            {
                bool isSynergy = kv.Key == skillSlot;
                bool isHoverTarget = _hoveredItemSlot.HasValue && kv.Key == _hoveredItemSlot.Value;
                kv.Value.EnableInClassList("shipmenu-slot-card--synergy", isSynergy && !isHoverTarget);
                kv.Value.EnableInClassList("shipmenu-slot-card--target", isHoverTarget);
            }
        }

        private void RebuildStatsGrid(MothershipComputedStats s)
        {
            _statsGridHost.Clear();
            _statCells.Clear();

            string baseTxt = LocalizationCatalog.T("base", "base");
            AddStatCell(
                LocalizationCatalog.T("ATAQUE (ARMAS)", "ATTACK (WEAPONS)"),
                s.Attack, Mathf.Max(180f, s.Attack * 1.45f), "0", "", "",
                s.BonusAttack > 0 ? LocalizationCatalog.T($"+{s.BonusAttack:0} equip", $"+{s.BonusAttack:0} gear") : baseTxt, "coral");
            AddStatCell(
                LocalizationCatalog.T("DEFESA (CAMPO)", "DEFENSE (FIELD)"),
                s.Defense, Mathf.Max(120f, s.Defense * 1.45f), "0", "", "",
                s.BonusDefense > 0 ? LocalizationCatalog.T($"+{s.BonusDefense:0} equip", $"+{s.BonusDefense:0} gear") : baseTxt, "cyan");
            AddStatCell(
                LocalizationCatalog.T("VELOCIDADE VOO", "FLIGHT SPEED"),
                s.CruiseSpeed, Mathf.Max(220f, s.CruiseSpeed * 1.45f), "0", "", " m/s",
                s.BonusSpeedMetersPerSec > 0 ? $"+{s.BonusSpeedMetersPerSec:0} m/s" : baseTxt, "gold");
            AddStatCell(
                LocalizationCatalog.T("VEL. DOBRA", "WARP SPEED"),
                s.WarpSpeed, Mathf.Max(800f, s.WarpSpeed * 1.45f), "0", "", " m/s",
                LocalizationCatalog.T($"Boost {s.BoostSpeed:0}", $"Boost {s.BoostSpeed:0}"), "amber");

            AddStatCell(
                LocalizationCatalog.T("CASCO (VIDA)", "HULL (HP)"),
                s.MaxHullHp, Mathf.Max(2200f, s.MaxHullHp * 1.35f), "0", "", "",
                s.BonusHullHp > 0 ? LocalizationCatalog.T($"+{s.BonusHullHp:0} equip", $"+{s.BonusHullHp:0} gear") : baseTxt, "emerald");
            AddStatCell(
                LocalizationCatalog.T("ESCUDO MÁX", "MAX SHIELD"),
                s.MaxShieldHp, Mathf.Max(1400f, s.MaxShieldHp * 1.35f), "0", "", "",
                s.BonusShieldHp > 0 ? LocalizationCatalog.T($"+{s.BonusShieldHp:0} equip", $"+{s.BonusShieldHp:0} gear") : baseTxt, "cyan");
            AddStatCell(
                LocalizationCatalog.T("IA REGEN VIDA", "AI HULL REGEN"),
                s.HullRegenPerSec, Mathf.Max(25f, s.HullRegenPerSec * 1.50f), "0.#", "+", "/s",
                s.BonusHullRegenPerSec > 0
                    ? LocalizationCatalog.T($"+{s.BonusHullRegenPerSec:0.#}/s IA", $"+{s.BonusHullRegenPerSec:0.#}/s AI")
                    : LocalizationCatalog.T("passivo", "passive"), "emerald");
            AddStatCell(
                LocalizationCatalog.T("IA REGEN FORÇA", "AI ENERGY REGEN"),
                s.EnergyRegenPerSec, Mathf.Max(30f, s.EnergyRegenPerSec * 1.50f), "0.#", "+", "/s",
                LocalizationCatalog.T($"EN Máx {s.MaxAttackEnergy:0}", $"Max EN {s.MaxAttackEnergy:0}"), "violet");
        }

        private void AddStatCell(
            string key,
            float currentVal,
            float maxScale,
            string format,
            string prefix,
            string suffix,
            string bonus,
            string accent)
        {
            var cell = new VisualElement();
            cell.AddToClassList("shipmenu-stat-cell");
            cell.AddToClassList("shipmenu-stat-cell--" + accent);

            var k = new Label(key);
            k.AddToClassList("shipmenu-stat-k");

            var v = new Label($"{prefix}{currentVal.ToString(format)}{suffix}");
            v.AddToClassList("shipmenu-stat-v");

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("shipmenu-stat-track");

            float pct = Mathf.Clamp01(currentVal / Mathf.Max(1f, maxScale)) * 100f;
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("shipmenu-stat-fill");
            fill.AddToClassList("shipmenu-stat-fill--" + accent);
            fill.style.width = Length.Percent(pct);

            var delta = new VisualElement { pickingMode = PickingMode.Ignore };
            delta.AddToClassList("shipmenu-stat-delta");
            delta.style.width = Length.Percent(0f);
            delta.style.display = DisplayStyle.None;

            track.Add(fill);
            track.Add(delta);

            var b = new Label(bonus);
            b.AddToClassList("shipmenu-stat-b");

            cell.Add(k);
            cell.Add(v);
            cell.Add(track);
            cell.Add(b);
            _statsGridHost.Add(cell);

            _statCells.Add(new StatCellRef
            {
                Cell = cell,
                ValueLbl = v,
                BonusLbl = b,
                FillBar = fill,
                DeltaBar = delta,
                CurrentValue = currentVal,
                MaxScale = Mathf.Max(1f, maxScale),
                BaseBonusText = bonus,
                FormatString = format,
                Prefix = prefix,
                UnitSuffix = suffix
            });
        }

        private void ApplyHoverPreview(ItemDefinition hoveredDef)
        {
            if (hoveredDef == null || _currentLoadout == null || !MothershipLoadoutSystem.TryMapSlot(hoveredDef.EquipSlot, out var targetSlot))
            {
                _hoveredItemSlot = null;
                SyncSlotSynergyClasses();
                for (int i = 0; i < _statCells.Count; i++)
                {
                    var c = _statCells[i];
                    c.BonusLbl.text = c.BaseBonusText;
                    c.BonusLbl.RemoveFromClassList("shipmenu-stat-b--up");
                    c.BonusLbl.RemoveFromClassList("shipmenu-stat-b--down");
                    c.Cell.RemoveFromClassList("shipmenu-stat-cell--up");
                    c.Cell.RemoveFromClassList("shipmenu-stat-cell--down");
                    c.DeltaBar.style.display = DisplayStyle.None;
                    c.FillBar.style.width = Length.Percent(Mathf.Clamp01(c.CurrentValue / c.MaxScale) * 100f);
                }
                return;
            }

            _hoveredItemSlot = targetSlot;
            SyncSlotSynergyClasses();

            var preview = new MothershipLoadoutState
            {
                WeaponItemId = _currentLoadout.WeaponItemId,
                ForceFieldItemId = _currentLoadout.ForceFieldItemId,
                WarpDriveItemId = _currentLoadout.WarpDriveItemId,
                RegenAiItemId = _currentLoadout.RegenAiItemId,
                StarterModulesGranted = _currentLoadout.StarterModulesGranted
            };
            preview.SetEquippedId(targetSlot, hoveredDef.Id);
            var nextStats = MothershipLoadoutSystem.ComputeStats(preview);

            float[] nextVals =
            {
                nextStats.Attack,
                nextStats.Defense,
                nextStats.CruiseSpeed,
                nextStats.WarpSpeed,
                nextStats.MaxHullHp,
                nextStats.MaxShieldHp,
                nextStats.HullRegenPerSec,
                nextStats.EnergyRegenPerSec
            };

            for (int i = 0; i < _statCells.Count && i < nextVals.Length; i++)
            {
                var c = _statCells[i];
                float diff = nextVals[i] - c.CurrentValue;
                if (Mathf.Abs(diff) < 0.05f)
                {
                    c.BonusLbl.text = c.BaseBonusText;
                    c.BonusLbl.RemoveFromClassList("shipmenu-stat-b--up");
                    c.BonusLbl.RemoveFromClassList("shipmenu-stat-b--down");
                    c.Cell.RemoveFromClassList("shipmenu-stat-cell--up");
                    c.Cell.RemoveFromClassList("shipmenu-stat-cell--down");
                    c.DeltaBar.style.display = DisplayStyle.None;
                    continue;
                }

                bool up = diff > 0f;
                string sign = up ? "+" : "";
                c.BonusLbl.text = $"{sign}{diff.ToString(c.FormatString)} → {nextVals[i].ToString(c.FormatString)}";
                c.BonusLbl.EnableInClassList("shipmenu-stat-b--up", up);
                c.BonusLbl.EnableInClassList("shipmenu-stat-b--down", !up);
                c.Cell.EnableInClassList("shipmenu-stat-cell--up", up);
                c.Cell.EnableInClassList("shipmenu-stat-cell--down", !up);

                float lo = Mathf.Clamp01(Mathf.Min(c.CurrentValue, nextVals[i]) / c.MaxScale) * 100f;
                float hi = Mathf.Clamp01(Mathf.Max(c.CurrentValue, nextVals[i]) / c.MaxScale) * 100f;
                c.FillBar.style.width = Length.Percent(lo);
                c.DeltaBar.style.display = DisplayStyle.Flex;
                c.DeltaBar.style.left = Length.Percent(lo);
                c.DeltaBar.style.width = Length.Percent(Mathf.Max(2f, hi - lo));
                c.DeltaBar.EnableInClassList("shipmenu-stat-delta--up", up);
                c.DeltaBar.EnableInClassList("shipmenu-stat-delta--down", !up);
            }
        }

        private void RebuildInventorySection(MothershipLoadoutState loadout)
        {
            var ownedList = MothershipLoadoutSystem.GetExclusiveShipItemsInInventory(_session?.Inventory, _selectedSlotFilter);

            _tabOwnedBtn.text = LocalizationCatalog.T($"ESTOQUE ({ownedList.Count})", $"STOCK ({ownedList.Count})");
            _tabOwnedBtn.EnableInClassList("shipmenu-tab-btn--active", true);

            for (int i = 0; i < _filterPillButtons.Count; i++)
            {
                var p = _filterPillButtons[i];
                bool active = (!_selectedSlotFilter.HasValue && !p.Filter.HasValue)
                    || (_selectedSlotFilter.HasValue && p.Filter.HasValue && _selectedSlotFilter.Value == p.Filter.Value);
                p.Btn.text = LocalizationCatalog.T(p.LabelPt, p.LabelEn);
                p.Btn.EnableInClassList("shipmenu-filter-pill--active", active);
            }

            _filterClearBtn.style.display = _selectedSlotFilter.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (_selectedSlotFilter.HasValue)
            {
                _filterClearBtn.text = LocalizationCatalog.T(
                    $"✕ {GetSlotShortLabel(_selectedSlotFilter.Value)}",
                    $"✕ {GetSlotShortLabel(_selectedSlotFilter.Value)}");
            }

            _qlmButtons.Clear();
            _invScroll.Clear();

            if (ownedList.Count == 0)
            {
                var emptyCard = new VisualElement();
                emptyCard.AddToClassList("shipmenu-empty-schematic");
                AddCornerBrackets(emptyCard, "shipmenu-bracket--cyan");
                var emptyKicker = new Label(LocalizationCatalog.T(
                    "SETOR DE ARMAZENAMENTO // VAZIO PARA ESTE FILTRO",
                    "STORAGE BAY // EMPTY FOR THIS FILTER"));
                emptyKicker.AddToClassList("shipmenu-empty-kicker");
                var emptyTxt = new Label(LocalizationCatalog.T(
                    "Nenhum módulo disponível nesta categoria. Novos módulos obtidos em expedições ou na Forja Espacial do Hangar aparecerão automaticamente aqui para instalação.",
                    "No modules available in this category. New modules obtained from expeditions or the Hangar Ship Forge will appear here automatically for installation."));
                emptyTxt.AddToClassList("shipmenu-empty-txt");
                emptyCard.Add(emptyKicker);
                emptyCard.Add(emptyTxt);
                _invScroll.Add(emptyCard);
                return;
            }

            for (int i = 0; i < ownedList.Count; i++)
            {
                var st = ownedList[i];
                var def = ItemCatalog.Get(st.ItemId);
                if (def == null) continue;
                string capturedId = def.Id;

                var row = BuildModuleRow(def, $"×{st.Quantity}", () => OnEquipItem(capturedId));
                _invScroll.Add(row);
            }

            // Placeholder esquemático discreto quando há poucos módulos (preenche o espaço com leitura AAA)
            if (ownedList.Count < 3)
            {
                var ghost = new VisualElement();
                ghost.AddToClassList("shipmenu-bay-placeholder");
                var gLbl = new Label(LocalizationCatalog.T(
                    "DOCA LIVRE // PRONTO PARA NOVOS MÓDULOS DE EXPEDIÇÃO",
                    "OPEN BAY // READY FOR NEW EXPEDITION MODULES"));
                gLbl.AddToClassList("shipmenu-bay-placeholder-txt");
                ghost.Add(gLbl);
                _invScroll.Add(ghost);
            }
        }

        private VisualElement BuildModuleRow(ItemDefinition def, string badgeText, Action onClick)
        {
            string mod = "shield";
            string slotTag = "";
            if (MothershipLoadoutSystem.TryMapSlot(def.EquipSlot, out var mappedSlot))
            {
                mod = GetSlotModifierClass(mappedSlot);
                slotTag = GetSlotShortLabel(mappedSlot);
            }

            var row = new VisualElement();
            row.AddToClassList("shipmenu-item-row");
            row.AddToClassList("shipmenu-item-row--" + mod);

            var capturedDef = def;
            row.RegisterCallback<PointerEnterEvent>(_ => ApplyHoverPreview(capturedDef));
            row.RegisterCallback<PointerLeaveEvent>(_ => ApplyHoverPreview(null));

            var left = new VisualElement();
            left.AddToClassList("shipmenu-item-left");

            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("shipmenu-item-icon-frame");
            iconFrame.AddToClassList("shipmenu-item-icon-frame--" + mod);
            var icon = new Image { image = LoadIcon(def.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleAndCrop };
            icon.AddToClassList("shipmenu-item-icon");
            iconFrame.Add(icon);

            var meta = new VisualElement();
            meta.AddToClassList("shipmenu-item-meta");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("shipmenu-item-title-row");
            var nm = new Label(LocalizationCatalog.TranslateText(def.Name));
            nm.AddToClassList("shipmenu-item-name");
            titleRow.Add(nm);

            if (!string.IsNullOrEmpty(badgeText))
            {
                var qty = new Label(badgeText);
                qty.AddToClassList("shipmenu-item-qty");
                titleRow.Add(qty);
            }
            if (!string.IsNullOrEmpty(slotTag))
            {
                var tag = new Label(slotTag);
                tag.AddToClassList("shipmenu-item-slot-tag");
                tag.AddToClassList("shipmenu-item-slot-tag--" + mod);
                titleRow.Add(tag);
            }

            var bonus = new Label(LocalizationCatalog.T(
                MothershipLoadoutSystem.FormatPartBonusSummary(def, false),
                MothershipLoadoutSystem.FormatPartBonusSummary(def, true)));
            bonus.AddToClassList("shipmenu-item-bonus");

            meta.Add(titleRow);
            meta.Add(bonus);

            left.Add(iconFrame);
            left.Add(meta);

            var btn = new Button(onClick)
            {
                text = LocalizationCatalog.T("EQUIPAR", "EQUIP")
            };
            btn.AddToClassList("shipmenu-action-equip");

            if (_qlmButtons.Count < 24)
            {
                var qlm = QuantumLiquidMetalButtonFx.Attach(btn, QuantumLiquidMetalTheme.Aqua);
                if (qlm != null)
                {
                    qlm.SetActive(true);
                    _qlmButtons.Add(qlm);
                }
            }

            row.Add(left);
            row.Add(btn);
            return row;
        }

        private static MothershipSlotType ResolveSynergySlotForSkill(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.ForceFieldOvercharge:
                    return MothershipSlotType.ForceField;
                case MothershipSkillId.WarpSurge:
                case MothershipSkillId.QuantumWarp:
                    return MothershipSlotType.WarpDrive;
                case MothershipSkillId.RegenAiPulse:
                    return MothershipSlotType.RegenAi;
                case MothershipSkillId.LaserTwin:
                case MothershipSkillId.MissileSalvo:
                case MothershipSkillId.CosmicMine:
                default:
                    return MothershipSlotType.Weapon;
            }
        }

        private static string FormatSkillCostSummary(MothershipSkillDefinition sk, MothershipComputedStats stats)
        {
            switch (sk.Id)
            {
                case MothershipSkillId.LaserTwin:
                {
                    float drain = SpaceWeaponChargeBank.ComputeLaserDrainPerSec(stats);
                    float sustainSec = drain > 0.01f ? 100f / drain : SpaceWeaponChargeBank.LaserBaseDurationSeconds;
                    return LocalizationCatalog.T(
                        $"100% Carga · {sustainSec:0.#}s · Rec. 12,5%/s",
                        $"100% Charge · {sustainSec:0.#}s · 12.5%/s");
                }
                case MothershipSkillId.MissileSalvo:
                    return LocalizationCatalog.T(
                        "5×20% Carga · Rec. 10%/s",
                        "5×20% Charge · 10%/s");
                case MothershipSkillId.CosmicMine:
                    return LocalizationCatalog.T(
                        "7×14,3% Carga · Rec. 8%/s · Detonação [H]",
                        "7×14.3% Charge · 8%/s · Remote [H]");
                case MothershipSkillId.RegenAiPulse:
                    return LocalizationCatalog.T(
                        $"+{22f + stats.EnergyRegenPerSec * 1.2f:0} EN · 1,65× · CD {sk.CooldownSeconds:0}s",
                        $"+{22f + stats.EnergyRegenPerSec * 1.2f:0} EN · 1.65× · CD {sk.CooldownSeconds:0}s");
                case MothershipSkillId.QuantumWarp:
                    return LocalizationCatalog.T(
                        "0 EN · Salto Quântico · 8 Fases",
                        "0 EN · Quantum Warp · 8 Phases");
                default:
                    return LocalizationCatalog.T(
                        $"{sk.EnergyCost:0} EN · CD {sk.CooldownSeconds:0.#}s",
                        $"{sk.EnergyCost:0.#} EN · CD {sk.CooldownSeconds:0.#}s");
            }
        }

        private static Label CreateSkillTelemetryChip(string text, string variantClass = null)
        {
            var chip = new Label(text);
            chip.AddToClassList("shipmenu-skill-chip");
            if (!string.IsNullOrEmpty(variantClass))
                chip.AddToClassList(variantClass);
            return chip;
        }

        private void RebuildRightSkillsSummary(MothershipLoadoutState loadout, MothershipComputedStats stats)
        {
            _skillsPanelHost.Clear();

            _skillsPanelHost.Add(BuildSectionHeader(
                LocalizationCatalog.T(
                    "MATRIZ DE SKILLS (CLIQUE PARA SINERGIA)",
                    "SKILL MATRIX (CLICK FOR SYNERGY)"),
                out _,
                out _));

            var grid = new VisualElement();
            grid.AddToClassList("shipmenu-skills-grid");
            _skillsPanelHost.Add(grid);

            var skills = MothershipLoadoutSystem.GetAllSkills();
            MothershipSkillDefinition selectedDef = null;

            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                bool isSel = sk.Id == _selectedSkillId;
                bool isCapstone = i == skills.Count - 1 && (skills.Count % 2) == 1;
                if (isSel) selectedDef = sk;

                var synSlot = ResolveSynergySlotForSkill(sk.Id);
                string mod = GetSlotModifierClass(synSlot);

                var card = new VisualElement { name = $"ShipSkillCard_{sk.Id}" };
                card.AddToClassList("shipmenu-skill-card");
                card.AddToClassList("shipmenu-skill-card--" + mod);
                if (isCapstone) card.AddToClassList("shipmenu-skill-card--capstone");
                if (isSel) card.AddToClassList("shipmenu-skill-card--selected");

                var capturedId = sk.Id;
                card.RegisterCallback<ClickEvent>(evt =>
                {
                    _selectedSkillId = capturedId;
                    RefreshAll();
                    evt.StopPropagation();
                });

                var keycap = new Label(sk.HotkeyLabel);
                keycap.AddToClassList("shipmenu-keycap");
                keycap.AddToClassList("shipmenu-keycap--" + mod);
                if (sk.HotkeyLabel != null && sk.HotkeyLabel.Length > 2)
                    keycap.AddToClassList("shipmenu-keycap--wide");
                card.Add(keycap);

                var iconBox = new VisualElement();
                iconBox.AddToClassList("shipmenu-skill-icon-box");
                iconBox.AddToClassList("shipmenu-skill-icon-box--" + mod);
                var skTex = LoadIcon(sk.IconResourcePath);
                if (skTex != null)
                {
                    var skImg = new Image { image = skTex, scaleMode = ScaleMode.ScaleToFit };
                    skImg.AddToClassList("shipmenu-skill-icon");
                    iconBox.Add(skImg);
                }
                card.Add(iconBox);

                var meta = new VisualElement();
                meta.AddToClassList("shipmenu-skill-meta");

                var nameRow = new VisualElement();
                nameRow.AddToClassList("shipmenu-skill-name-row");
                var nm = new Label(LocalizationCatalog.T(sk.NamePt, sk.NameEn));
                nm.AddToClassList("shipmenu-skill-mini-name");
                nameRow.Add(nm);

                if (isCapstone)
                {
                    var sigBadge = new Label(LocalizationCatalog.T("ASSINATURA", "SIGNATURE"));
                    sigBadge.AddToClassList("shipmenu-capstone-pill");
                    nameRow.Add(sigBadge);
                }
                meta.Add(nameRow);

                var cost = new Label(FormatSkillCostSummary(sk, stats));
                cost.AddToClassList("shipmenu-skill-mini-cost");
                meta.Add(cost);

                card.Add(meta);
                grid.Add(card);
            }

            if (selectedDef == null && skills.Count > 0)
                selectedDef = skills[0];

            if (selectedDef != null)
            {
                var synSlot = ResolveSynergySlotForSkill(selectedDef.Id);
                string mod = GetSlotModifierClass(synSlot);
                string synSlotName = LocalizationCatalog.T(
                    MothershipLoadoutSystem.GetSlotName(synSlot, false),
                    MothershipLoadoutSystem.GetSlotName(synSlot, true));
                string equippedId = loadout != null ? loadout.GetEquippedId(synSlot) : "";
                var equippedDef = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;

                var detailBox = new VisualElement { name = "ShipSelectedSkillInspector" };
                detailBox.AddToClassList("shipmenu-skill-inspector");
                detailBox.AddToClassList("shipmenu-skill-inspector--" + mod);
                AddCornerBrackets(detailBox, "shipmenu-bracket--" + mod);

                var topRow = new VisualElement();
                topRow.AddToClassList("shipmenu-skill-inspector-top");

                var head = new VisualElement();
                head.AddToClassList("shipmenu-skill-inspector-head");

                var selIconBox = new VisualElement();
                selIconBox.AddToClassList("shipmenu-skill-inspector-icon-box");
                selIconBox.AddToClassList("shipmenu-skill-icon-box--" + mod);
                var selTex = LoadIcon(selectedDef.IconResourcePath);
                if (selTex != null)
                {
                    var selImg = new Image { image = selTex, scaleMode = ScaleMode.ScaleToFit };
                    selImg.AddToClassList("shipmenu-skill-icon");
                    selIconBox.Add(selImg);
                }
                head.Add(selIconBox);

                var titles = new VisualElement();
                titles.AddToClassList("shipmenu-skill-inspector-titles");

                var dKicker = new Label(LocalizationCatalog.T(
                    $"SISTEMA VINCULADO: {synSlotName}",
                    $"LINKED SYSTEM: {synSlotName}"));
                dKicker.AddToClassList("shipmenu-skill-inspector-kicker");

                var dTitle = new Label($"[{selectedDef.HotkeyLabel}] {LocalizationCatalog.T(selectedDef.NamePt, selectedDef.NameEn)}");
                dTitle.AddToClassList("shipmenu-skill-inspector-title");

                titles.Add(dKicker);
                titles.Add(dTitle);
                head.Add(titles);

                var filterSlotBtn = new Button(() =>
                {
                    _selectedSlotFilter = synSlot;
                    RefreshAll();
                })
                {
                    name = "ShipSkillFilterSynergyBtn",
                    text = LocalizationCatalog.T(
                        $"Filtrar {GetSlotShortLabel(synSlot)}",
                        $"Filter {GetSlotShortLabel(synSlot)}")
                };
                filterSlotBtn.AddToClassList("shipmenu-skill-filter-btn");
                filterSlotBtn.AddToClassList("shipmenu-skill-filter-btn--" + mod);

                topRow.Add(head);
                topRow.Add(filterSlotBtn);
                detailBox.Add(topRow);

                var chipsRow = new VisualElement();
                chipsRow.AddToClassList("shipmenu-skill-chips-row");
                chipsRow.Add(CreateSkillTelemetryChip(FormatSkillCostSummary(selectedDef, stats), "shipmenu-skill-chip--gold"));

                if (SpaceWeaponChargeBank.IsChargeManagedWeapon(selectedDef.Id))
                {
                    chipsRow.Add(CreateSkillTelemetryChip(LocalizationCatalog.T(
                        "SOBRECARGA 0% · RECARGA ATÉ 100%",
                        "OVERLOAD 0% · COOLING TO 100%")));
                }
                else
                {
                    chipsRow.Add(CreateSkillTelemetryChip(LocalizationCatalog.T(
                        $"RECARGA BASE: {selectedDef.CooldownSeconds:0.#}s",
                        $"BASE COOLDOWN: {selectedDef.CooldownSeconds:0.#}s")));
                }

                if (equippedDef != null)
                {
                    string modName = LocalizationCatalog.TranslateText(equippedDef.Name);
                    chipsRow.Add(CreateSkillTelemetryChip(
                        LocalizationCatalog.T($"ATIVO: {modName}", $"ACTIVE: {modName}"),
                        "shipmenu-skill-chip--emerald"));
                }
                else
                {
                    chipsRow.Add(CreateSkillTelemetryChip(
                        LocalizationCatalog.T("SLOT VAZIO — EQUIPE À ESQUERDA", "EMPTY SLOT — EQUIP ON LEFT")));
                }
                detailBox.Add(chipsRow);

                var dDesc = new Label(LocalizationCatalog.T(selectedDef.DescriptionPt, selectedDef.DescriptionEn));
                dDesc.AddToClassList("shipmenu-skill-inspector-desc");
                detailBox.Add(dDesc);

                _skillsPanelHost.Add(detailBox);
            }
        }

        private void OnEquipItem(string itemId)
        {
            if (_session == null) return;
            var def = ItemCatalog.Get(itemId);
            var loadout = _session.GetOrCreateMothershipLoadout();
            var prevStats = _session.GetMothershipStats();
            MothershipSlotType targetSlot = MothershipSlotType.Weapon;
            bool hasSlot = def != null && MothershipLoadoutSystem.TryMapSlot(def.EquipSlot, out targetSlot);
            string prevId = hasSlot && loadout != null ? loadout.GetEquippedId(targetSlot) : "";
            var prevDef = !string.IsNullOrEmpty(prevId) ? ItemCatalog.Get(prevId) : null;
            var activeShip = _session.GetActivePilotShip();

            var res = _session.EquipMothershipPart(itemId);
            if (res.Ok)
            {
                _feedbackMsg = "";
                _feedbackIsError = false;
                if (_feedbackToastHost != null) _feedbackToastHost.style.display = DisplayStyle.None;
                SfxBus.RaisePickup();
                _shipStage?.TriggerEquipPulse();
                _onLoadoutChanged?.Invoke();
                _hoveredItemSlot = null;
                RefreshAll();

                var nextStats = _session.GetMothershipStats();
                if (def != null && hasSlot)
                {
                    ShowEquipSuccessModal(
                        def,
                        targetSlot,
                        prevDef,
                        prevStats,
                        nextStats,
                        activeShip != null ? activeShip.Callsign : "ANU-00");
                }
                else
                {
                    SetFeedback(res.Message, false);
                }
                return;
            }

            SetFeedback(res.Message, true);
            _hoveredItemSlot = null;
            RefreshAll();
        }

        private void OnUnequipSlot(MothershipSlotType slot)
        {
            if (_session == null) return;
            var res = _session.UnequipMothershipPart(slot);
            SetFeedback(res.Message, !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                _onLoadoutChanged?.Invoke();
            }
            _hoveredItemSlot = null;
            RefreshAll();
        }

        #region Ship Equip Confirmation Modal (AAA Orbital Frame + VFX + 2.4s Auto-Dismiss)

        private static Color GetSlotAccentColor(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon: return new Color(1.00f, 0.45f, 0.36f, 1f);
                case MothershipSlotType.ForceField: return new Color(0.22f, 0.88f, 1.00f, 1f);
                case MothershipSlotType.WarpDrive: return new Color(0.96f, 0.73f, 0.26f, 1f);
                case MothershipSlotType.RegenAi: return new Color(0.18f, 0.92f, 0.71f, 1f);
                default: return new Color(0.22f, 0.88f, 1.00f, 1f);
            }
        }

        private void BuildEquipSuccessModal()
        {
            _equipAlertScrim = new VisualElement { name = "ShipEquipAlertScrim" };
            _equipAlertScrim.AddToClassList("shipmenu-eqalert-scrim");
            _equipAlertScrim.style.display = DisplayStyle.None;
            _equipAlertScrim.pickingMode = PickingMode.Position;
            _equipAlertScrim.RegisterCallback<PointerDownEvent>(_ => TryDismissEquipAlert());

            var vfxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            vfxLayer.AddToClassList("shipmenu-eqalert-vfx");

            var auraTex = LoadIcon(EquipAlertAuraResourcePath);
            _equipAlertAura = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertAura.AddToClassList("shipmenu-eqalert-aura");
            if (auraTex != null) _equipAlertAura.style.backgroundImage = new StyleBackground(auraTex);
            vfxLayer.Add(_equipAlertAura);

            var burstTex = LoadIcon(EquipAlertBurstResourcePath);
            _equipAlertBurst = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertBurst.AddToClassList("shipmenu-eqalert-burst");
            if (burstTex != null) _equipAlertBurst.style.backgroundImage = new StyleBackground(burstTex);
            vfxLayer.Add(_equipAlertBurst);

            _equipAlertParticleField = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertParticleField.AddToClassList("shipmenu-eqalert-particles");
            var orbTex = LoadIcon(EquipAlertOrbResourcePath);
            var starTex = LoadIcon(EquipAlertStarResourcePath);
            var streakTex = LoadIcon(EquipAlertStreakResourcePath);
            _equipAlertParticles.Clear();
            for (int i = 0; i < EquipAlertParticleCount; i++)
            {
                bool isStreak = i < 8;
                bool isStar = !isStreak && (i % 3 == 0);
                var pTex = isStreak ? streakTex : (isStar ? starTex : orbTex);
                var pEl = new VisualElement { pickingMode = PickingMode.Ignore };
                pEl.AddToClassList("shipmenu-eqalert-particle");
                float sz = isStreak ? 38f : (isStar ? 18f : 10f + (i % 4) * 3f);
                pEl.style.width = sz;
                pEl.style.height = isStreak ? 10f : sz;
                if (pTex != null) pEl.style.backgroundImage = new StyleBackground(pTex);
                _equipAlertParticleField.Add(pEl);

                float frac = i / (float)EquipAlertParticleCount;
                _equipAlertParticles.Add(new EquipBurstParticle
                {
                    El = pEl,
                    Angle = frac * Mathf.PI * 2f + (i % 5) * 0.14f,
                    Radius = isStreak ? 90f : 110f + (i % 4) * 38f,
                    Travel = isStreak ? 250f + (i % 3) * 45f : 115f + (i % 5) * 26f,
                    Speed = 0.55f + (i % 4) * 0.18f,
                    Phase = (i * 0.37f) % 1f,
                    Spin = (i % 2 == 0 ? 1f : -1f) * (25f + (i % 4) * 14f),
                    BaseAlpha = isStreak ? 0.85f : (isStar ? 0.90f : 0.72f),
                    IsStreak = isStreak
                });
            }
            vfxLayer.Add(_equipAlertParticleField);
            _equipAlertScrim.Add(vfxLayer);

            _equipAlertWindow = new VisualElement { name = "ShipEquipAlertWindow" };
            _equipAlertWindow.AddToClassList("shipmenu-eqalert-window");
            _equipAlertWindow.pickingMode = PickingMode.Position;
            _equipAlertWindow.RegisterCallback<PointerDownEvent>(evt =>
            {
                TryDismissEquipAlert();
                evt.StopPropagation();
            });

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("shipmenu-eqalert-bg");
            _equipAlertWindow.Add(bg);

            var frameTex = LoadIcon(EquipAlertFrameResourcePath);
            if (frameTex != null)
            {
                var frameArt = new VisualElement { pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("shipmenu-eqalert-frame");
                frameArt.style.backgroundImage = new StyleBackground(frameTex);
                _equipAlertWindow.Add(frameArt);
            }

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("shipmenu-eqalert-content");

            // Medalhão orbital com ícone real do módulo equipado
            var medWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            medWrap.AddToClassList("shipmenu-eqalert-medallion");
            _equipAlertMedallionAura = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertMedallionAura.AddToClassList("shipmenu-eqalert-medallion-aura");
            if (auraTex != null) _equipAlertMedallionAura.style.backgroundImage = new StyleBackground(auraTex);
            _equipAlertMedallionRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertMedallionRing.AddToClassList("shipmenu-eqalert-medallion-ring");
            var medClip = new VisualElement { pickingMode = PickingMode.Ignore };
            medClip.AddToClassList("shipmenu-eqalert-medallion-clip");
            _equipAlertItemImg = new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            _equipAlertItemImg.AddToClassList("shipmenu-eqalert-item-img");
            medClip.Add(_equipAlertItemImg);
            _equipAlertSealLbl = new Label { name = "ShipEquipAlertSeal", pickingMode = PickingMode.Ignore };
            _equipAlertSealLbl.AddToClassList("shipmenu-eqalert-seal");
            medWrap.Add(_equipAlertMedallionAura);
            medWrap.Add(_equipAlertMedallionRing);
            medWrap.Add(medClip);
            medWrap.Add(_equipAlertSealLbl);
            content.Add(medWrap);

            _equipAlertTitleLbl = new Label { name = "ShipEquipAlertTitle", pickingMode = PickingMode.Ignore };
            _equipAlertTitleLbl.AddToClassList("shipmenu-eqalert-title");
            content.Add(_equipAlertTitleLbl);

            _equipAlertItemNameLbl = new Label { name = "ShipEquipAlertItemName", pickingMode = PickingMode.Ignore };
            _equipAlertItemNameLbl.AddToClassList("shipmenu-eqalert-item-name");
            content.Add(_equipAlertItemNameLbl);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("shipmenu-eqalert-divider");
            var dWingL = new VisualElement { pickingMode = PickingMode.Ignore }; dWingL.AddToClassList("shipmenu-eqalert-div-wing");
            var dGem = new VisualElement { pickingMode = PickingMode.Ignore }; dGem.AddToClassList("shipmenu-eqalert-div-gem");
            var dWingR = new VisualElement { pickingMode = PickingMode.Ignore }; dWingR.AddToClassList("shipmenu-eqalert-div-wing");
            divider.Add(dWingL); divider.Add(dGem); divider.Add(dWingR);
            content.Add(divider);

            _equipAlertSubtitleLbl = new Label { name = "ShipEquipAlertSubtitle", pickingMode = PickingMode.Ignore };
            _equipAlertSubtitleLbl.AddToClassList("shipmenu-eqalert-subtitle");
            content.Add(_equipAlertSubtitleLbl);

            // Cartão de telemetria com código do sistema, ganho de Poder e deltas reais
            var telemBox = new VisualElement { pickingMode = PickingMode.Ignore };
            telemBox.AddToClassList("shipmenu-eqalert-telemetry");

            var telemTop = new VisualElement { pickingMode = PickingMode.Ignore };
            telemTop.AddToClassList("shipmenu-eqalert-telemetry-top");
            _equipAlertSysPillLbl = new Label { pickingMode = PickingMode.Ignore };
            _equipAlertSysPillLbl.AddToClassList("shipmenu-eqalert-sys-pill");
            _equipAlertPowerPillLbl = new Label { pickingMode = PickingMode.Ignore };
            _equipAlertPowerPillLbl.AddToClassList("shipmenu-eqalert-power-pill");
            telemTop.Add(_equipAlertSysPillLbl);
            telemTop.Add(_equipAlertPowerPillLbl);
            telemBox.Add(telemTop);

            _equipAlertChipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertChipsRow.AddToClassList("shipmenu-eqalert-chips-row");
            telemBox.Add(_equipAlertChipsRow);

            _equipAlertFootLbl = new Label { pickingMode = PickingMode.Ignore };
            _equipAlertFootLbl.AddToClassList("shipmenu-eqalert-foot");
            telemBox.Add(_equipAlertFootLbl);

            var timerTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            timerTrack.AddToClassList("shipmenu-eqalert-timer-track");
            _equipAlertTimerFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _equipAlertTimerFill.AddToClassList("shipmenu-eqalert-timer-fill");
            timerTrack.Add(_equipAlertTimerFill);
            telemBox.Add(timerTrack);

            content.Add(telemBox);
            _equipAlertWindow.Add(content);
            _equipAlertScrim.Add(_equipAlertWindow);
        }

        public void ShowEquipSuccessModal(
            ItemDefinition equippedDef,
            MothershipSlotType slot,
            ItemDefinition previousDef,
            MothershipComputedStats prevStats,
            MothershipComputedStats nextStats,
            string shipCallsign)
        {
            if (_equipAlertScrim == null || _equipAlertWindow == null || equippedDef == null) return;

            string mod = GetSlotModifierClass(slot);
            Color accent = GetSlotAccentColor(slot);
            string slotFull = LocalizationCatalog.T(
                MothershipLoadoutSystem.GetSlotName(slot, false),
                MothershipLoadoutSystem.GetSlotName(slot, true));

            string[] allMods = { "weapon", "shield", "warp", "ai" };
            for (int i = 0; i < allMods.Length; i++)
                _equipAlertWindow.EnableInClassList("shipmenu-eqalert-window--" + allMods[i], allMods[i] == mod);

            _equipAlertItemImg.image = LoadIcon(equippedDef.GetThumbnailResourcePath());
            _equipAlertSealLbl.text = LocalizationCatalog.T("✦ INSTALADO", "✦ EQUIPPED");
            _equipAlertTitleLbl.text = LocalizationCatalog.T("MÓDULO EQUIPADO", "MODULE EQUIPPED");
            _equipAlertItemNameLbl.text = LocalizationCatalog.TranslateText(equippedDef.Name);
            _equipAlertSubtitleLbl.text = LocalizationCatalog.T(
                $"Instalado em {slotFull}  ·  Nave {shipCallsign}",
                $"Installed in {slotFull}  ·  Ship {shipCallsign}");
            _equipAlertSysPillLbl.text = $"{GetSlotCode(slot)} · {GetSlotShortLabel(slot)}";

            int powerDelta = Mathf.RoundToInt(nextStats.CombatPower - prevStats.CombatPower);
            if (powerDelta > 0)
            {
                _equipAlertPowerPillLbl.text = LocalizationCatalog.T(
                    $"PODER +{powerDelta:N0} → {nextStats.CombatPower:N0}",
                    $"POWER +{powerDelta:N0} → {nextStats.CombatPower:N0}");
            }
            else if (powerDelta < 0)
            {
                _equipAlertPowerPillLbl.text = LocalizationCatalog.T(
                    $"PODER {powerDelta:N0} → {nextStats.CombatPower:N0}",
                    $"POWER {powerDelta:N0} → {nextStats.CombatPower:N0}");
            }
            else
            {
                _equipAlertPowerPillLbl.text = LocalizationCatalog.T(
                    $"PODER {nextStats.CombatPower:N0}",
                    $"POWER {nextStats.CombatPower:N0}");
            }
            _equipAlertPowerPillLbl.EnableInClassList("shipmenu-eqalert-power-pill--down", powerDelta < 0);

            _equipAlertChipsRow.Clear();
            int addedChips = 0;
            addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("ATQ", "ATK"), nextStats.Attack - prevStats.Attack, "0", "");
            addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("DEF", "DEF"), nextStats.Defense - prevStats.Defense, "0", "");
            addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("VEL", "SPD"), nextStats.CruiseSpeed - prevStats.CruiseSpeed, "0", " m/s");
            addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("CASCO", "HULL"), nextStats.MaxHullHp - prevStats.MaxHullHp, "0", "");
            addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("ESCUDO", "SHD"), nextStats.MaxShieldHp - prevStats.MaxShieldHp, "0", "");
            if (addedChips < 5)
                addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("HP/s", "HP/s"), nextStats.HullRegenPerSec - prevStats.HullRegenPerSec, "0.#", "");
            if (addedChips < 5)
                addedChips += TryAddEquipDeltaChip(LocalizationCatalog.T("EN/s", "EN/s"), nextStats.EnergyRegenPerSec - prevStats.EnergyRegenPerSec, "0.#", "");
            if (addedChips == 0)
            {
                string summary = LocalizationCatalog.T(
                    MothershipLoadoutSystem.FormatPartBonusSummary(equippedDef, false),
                    MothershipLoadoutSystem.FormatPartBonusSummary(equippedDef, true));
                var chip = new Label(summary);
                chip.AddToClassList("shipmenu-eqalert-chip");
                _equipAlertChipsRow.Add(chip);
            }

            if (previousDef != null && !string.Equals(previousDef.Id, equippedDef.Id, StringComparison.OrdinalIgnoreCase))
            {
                string prevName = LocalizationCatalog.TranslateText(previousDef.Name);
                _equipAlertFootLbl.text = LocalizationCatalog.T(
                    $"Substituiu: {prevName} (retornou ao estoque)",
                    $"Replaced: {prevName} (returned to stock)");
            }
            else
            {
                _equipAlertFootLbl.text = LocalizationCatalog.T(
                    "Sistema online e sincronizado na doca seca  ·  Clique ou [ESC] para fechar",
                    "System online and synced in drydock  ·  Click or [ESC] to close");
            }

            _equipAlertAura.style.unityBackgroundImageTintColor = accent;
            _equipAlertMedallionAura.style.unityBackgroundImageTintColor = accent;
            _equipAlertMedallionRing.style.borderTopColor = accent;
            _equipAlertMedallionRing.style.borderBottomColor = accent;
            _equipAlertMedallionRing.style.borderLeftColor = accent;
            _equipAlertMedallionRing.style.borderRightColor = accent;
            for (int i = 0; i < _equipAlertParticles.Count; i++)
            {
                _equipAlertParticles[i].El.style.unityBackgroundImageTintColor =
                    (i % 3 == 0) ? new Color(1.00f, 0.90f, 0.56f, 1f) : accent;
            }

            _equipAlertOpen = true;
            _equipAlertClosing = false;
            _equipAlertElapsed = 0f;
            _equipAlertCloseTimer = 0f;
            _equipAlertDuration = EquipAlertAutoDismissSeconds;
            _equipAlertTimerFill.style.width = Length.Percent(100f);

            _equipAlertScrim.RemoveFromClassList("shipmenu-eqalert-scrim--closing");
            _equipAlertWindow.RemoveFromClassList("shipmenu-eqalert-window--closing");
            _equipAlertScrim.style.display = DisplayStyle.Flex;
            _equipAlertScrim.BringToFront();

            if (Application.isPlaying)
            {
                _equipAlertScrim.AddToClassList("shipmenu-eqalert-scrim--entering");
                _equipAlertWindow.AddToClassList("shipmenu-eqalert-window--entering");
                _equipAlertScrim.schedule.Execute(() =>
                {
                    _equipAlertScrim?.RemoveFromClassList("shipmenu-eqalert-scrim--entering");
                    _equipAlertWindow?.RemoveFromClassList("shipmenu-eqalert-window--entering");
                }).ExecuteLater(16);
                TickEquipAlert(0f);
            }
            else
            {
                _equipAlertScrim.RemoveFromClassList("shipmenu-eqalert-scrim--entering");
                _equipAlertWindow.RemoveFromClassList("shipmenu-eqalert-window--entering");
            }
        }

        private int TryAddEquipDeltaChip(string label, float delta, string format, string suffix)
        {
            if (Mathf.Abs(delta) < 0.05f) return 0;
            bool up = delta > 0f;
            string sign = up ? "+" : "";
            var chip = new Label($"{sign}{delta.ToString(format)}{suffix} {label}");
            chip.AddToClassList("shipmenu-eqalert-chip");
            chip.AddToClassList(up ? "shipmenu-eqalert-chip--up" : "shipmenu-eqalert-chip--down");
            _equipAlertChipsRow.Add(chip);
            return 1;
        }

        public bool TryDismissEquipAlert()
        {
            if (!_equipAlertOpen) return false;
            _equipAlertOpen = false;
            _equipAlertClosing = true;
            _equipAlertCloseTimer = 0f;
            if (_equipAlertScrim != null) _equipAlertScrim.AddToClassList("shipmenu-eqalert-scrim--closing");
            if (_equipAlertWindow != null) _equipAlertWindow.AddToClassList("shipmenu-eqalert-window--closing");
            if (!Application.isPlaying) ResetEquipAlertImmediate();
            return true;
        }

        private void ResetEquipAlertImmediate()
        {
            _equipAlertOpen = false;
            _equipAlertClosing = false;
            _equipAlertElapsed = 0f;
            _equipAlertCloseTimer = 0f;
            if (_equipAlertScrim != null)
            {
                _equipAlertScrim.RemoveFromClassList("shipmenu-eqalert-scrim--entering");
                _equipAlertScrim.RemoveFromClassList("shipmenu-eqalert-scrim--closing");
                _equipAlertScrim.style.display = DisplayStyle.None;
            }
            if (_equipAlertWindow != null)
            {
                _equipAlertWindow.RemoveFromClassList("shipmenu-eqalert-window--entering");
                _equipAlertWindow.RemoveFromClassList("shipmenu-eqalert-window--closing");
            }
        }

        private void TickEquipAlert(float dt)
        {
            if (!_equipAlertOpen && !_equipAlertClosing) return;

            if (_equipAlertClosing)
            {
                _equipAlertCloseTimer += dt;
                if (_equipAlertCloseTimer >= EquipAlertCloseDuration)
                    ResetEquipAlertImmediate();
                return;
            }

            _equipAlertElapsed += dt;
            float remain = Mathf.Clamp01(1f - _equipAlertElapsed / Mathf.Max(0.1f, _equipAlertDuration));
            if (_equipAlertTimerFill != null)
                _equipAlertTimerFill.style.width = Length.Percent(remain * 100f);

            // Explosão luminosa de entrada + aura viva
            float burstT = Mathf.Clamp01(_equipAlertElapsed / 1.05f);
            float burstAlpha = (1f - burstT) * (1f - burstT) * 0.78f;
            float burstScale = 0.72f + burstT * 1.15f;
            if (_equipAlertBurst != null)
            {
                _equipAlertBurst.style.opacity = burstAlpha;
                _equipAlertBurst.style.scale = new Scale(new Vector3(burstScale, burstScale, 1f));
                _equipAlertBurst.style.rotate = new Rotate(Angle.Degrees(_equipAlertElapsed * 24f));
            }
            if (_equipAlertAura != null)
            {
                float auraPulse = 0.42f + 0.14f * Mathf.Sin(_equipAlertElapsed * 4.5f);
                _equipAlertAura.style.opacity = auraPulse;
                _equipAlertAura.style.rotate = new Rotate(Angle.Degrees(-_equipAlertElapsed * 14f));
            }
            if (_equipAlertMedallionAura != null)
            {
                float mScale = 1.0f + 0.12f * Mathf.Sin(_equipAlertElapsed * 5.2f);
                _equipAlertMedallionAura.style.scale = new Scale(new Vector3(mScale, mScale, 1f));
                _equipAlertMedallionAura.style.opacity = 0.70f + 0.25f * Mathf.Sin(_equipAlertElapsed * 5.2f);
            }

            for (int i = 0; i < _equipAlertParticles.Count; i++)
            {
                var p = _equipAlertParticles[i];
                float life = Mathf.Repeat(_equipAlertElapsed * p.Speed + p.Phase, 1f);
                float r = p.IsStreak ? Mathf.Lerp(p.Radius, p.Radius + p.Travel, Mathf.Clamp01(_equipAlertElapsed / 0.85f)) : (p.Radius + life * p.Travel);
                float x = Mathf.Cos(p.Angle) * r;
                float y = Mathf.Sin(p.Angle) * r - (p.IsStreak ? 0f : life * 38f);
                float alpha = p.IsStreak
                    ? p.BaseAlpha * Mathf.Clamp01(1f - _equipAlertElapsed / 0.85f)
                    : p.BaseAlpha * Mathf.Sin(life * Mathf.PI);
                p.El.style.translate = new Translate(x, y, 0f);
                p.El.style.opacity = alpha;
                p.El.style.rotate = new Rotate(Angle.Degrees(p.IsStreak ? p.Angle * Mathf.Rad2Deg : _equipAlertElapsed * p.Spin));
            }

            if (_equipAlertElapsed >= _equipAlertDuration)
                TryDismissEquipAlert();
        }

        #endregion

        private void SetFeedback(string msg, bool isErr)
        {
            _feedbackMsg = msg ?? "";
            _feedbackIsError = isErr;
            _feedbackHideSchedule?.Pause();
            _feedbackHideSchedule = null;
            RefreshFeedback();

            if (!string.IsNullOrEmpty(_feedbackMsg) && Application.isPlaying && _feedbackToastHost != null)
            {
                _feedbackHideSchedule = _feedbackToastHost.schedule.Execute(() =>
                {
                    _feedbackMsg = "";
                    _feedbackIsError = false;
                    _feedbackHideSchedule = null;
                    RefreshFeedback();
                }).StartingIn(2600);
            }
        }

        private void RefreshFeedback()
        {
            if (_feedbackLbl == null) return;
            bool hasMsg = !string.IsNullOrEmpty(_feedbackMsg);
            _feedbackLbl.text = !hasMsg
                ? ""
                : (_feedbackIsError ? "[!] " + _feedbackMsg : "✓ " + _feedbackMsg);
            _feedbackLbl.EnableInClassList("shipmenu-feedback-txt--ok", !_feedbackIsError && hasMsg);
            _feedbackLbl.EnableInClassList("shipmenu-feedback-txt--err", _feedbackIsError && hasMsg);
            if (_feedbackToastHost != null)
            {
                _feedbackToastHost.style.display = hasMsg ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasMsg)
                {
                    Color bg = _feedbackIsError
                        ? new Color(0.22f, 0.05f, 0.07f, 0.96f)
                        : new Color(0.03f, 0.16f, 0.10f, 0.96f);
                    Color bd = _feedbackIsError
                        ? new Color(1.00f, 0.36f, 0.40f, 0.90f)
                        : new Color(0.24f, 0.94f, 0.62f, 0.92f);
                    _feedbackToastHost.style.backgroundColor = bg;
                    _feedbackToastHost.style.borderTopColor = bd;
                    _feedbackToastHost.style.borderBottomColor = bd;
                    _feedbackToastHost.style.borderLeftColor = bd;
                    _feedbackToastHost.style.borderRightColor = bd;
                    _feedbackToastHost.BringToFront();
                }
            }
        }

        private static Texture2D LoadIcon(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (IconCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resourcePath);
                if (sp != null) tex = sp.texture;
            }
            IconCache[resourcePath] = tex;
            return tex;
        }
    }
}
