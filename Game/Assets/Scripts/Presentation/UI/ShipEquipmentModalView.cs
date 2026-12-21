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
    /// Menu Exclusivo da Nave-Mãe no Espaço 3D (UI Toolkit + ShipEquipmentModal.uss):
    /// - Esquerda: 4 Slots Exclusivos da Nave (Armas, Campo de Força, Motor de Dobra, IA Regenerativa),
    ///   Atributos ao vivo e Estoque/Arsenal exclusivamente filtrado para <see cref="ItemCategory.ShipPart"/>.
    /// - Direita: Nave-Mãe 3D flutuando em palco dedicado (<see cref="Ship3DInspectionStage"/>) com rotação livre por mouse
    ///   e resumo das 6 Skills espaciais com custo de energia.
    /// </summary>
    public sealed class ShipEquipmentModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/ShipEquipmentModal";
        public const string PowerFrameResourcePath = "Textures/UI/SpaceCombat/hud_frame_space_power";
        public const string PowerIconResourcePath = "Textures/UI/SpaceCombat/icon_space_power_core";
        public const string SovereignsFrameResourcePath = "Textures/UI/SpaceCombat/hud_frame_space_sovereigns";
        public const string SovereignsIconResourcePath = CosmicTheme.IconSovereignCoin3D;

        private static readonly Dictionary<string, Texture2D> IconCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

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
        private Label _titleLbl;
        private Label _powerKickerLbl;
        private Label _powerPillLbl;
        private Label _goldKickerLbl;
        private Label _goldPillLbl;

        private VisualElement _slotsGridHost;
        private VisualElement _statsGridHost;
        private Button _tabOwnedBtn;
        private Button _filterClearBtn;
        private ScrollView _invScroll;

        private Label _stageHintLbl;
        private VisualElement _stageViewport;
        private Image _stageImg;
        private VisualElement _skillsPanelHost;

        private VisualElement _feedbackToastHost;
        private Label _feedbackLbl;

        private MothershipSlotType? _selectedSlotFilter;
        private MothershipSkillId _selectedSkillId = MothershipSkillId.LaserTwin;
        private bool _draggingStage;
        private Vector2 _lastPointerPos;
        private string _feedbackMsg = "";
        private bool _feedbackIsError;
        private IVisualElementScheduledItem _feedbackHideSchedule;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        private static ShipEquipmentModalView _activeInstance;
        public static bool IsAnyOpen => _activeInstance != null && _activeInstance.IsOpen;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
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

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("ship_menu", true);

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
            Hide();
            _onClose?.Invoke();
        }

        private void OnDestroy()
        {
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

            // Feixe laser superior
            var beam = new VisualElement();
            beam.AddToClassList("shipmenu-top-beam");
            beam.pickingMode = PickingMode.Ignore;
            var bc = new VisualElement(); bc.AddToClassList("shipmenu-beam-cyan");
            var bv = new VisualElement(); bv.AddToClassList("shipmenu-beam-violet");
            var bg = new VisualElement(); bg.AddToClassList("shipmenu-beam-gold");
            beam.Add(bc); beam.Add(bv); beam.Add(bg);
            _window.Add(beam);

            BuildHeader();
            BuildBody();
            BuildFeedbackToast();

            _shell.Add(_window);
            _backdrop.Add(_shell);
            hostRoot.Add(_backdrop);
            _built = true;
        }

        private void BuildHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("shipmenu-header");

            var left = new VisualElement();
            left.AddToClassList("shipmenu-header-left");
            _kickerLbl = new Label(); _kickerLbl.AddToClassList("shipmenu-kicker");
            _titleLbl = new Label(); _titleLbl.AddToClassList("shipmenu-title");
            left.Add(_kickerLbl);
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

            var closeBtn = new Button(RequestClose) { name = "ShipMenuCloseButton", text = "✕" };
            closeBtn.AddToClassList("shipmenu-close-btn");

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

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("shipmenu-body");

            // ---- ESQUERDA: 4 SLOTS + ATRIBUTOS + ESTOQUE EXCLUSIVO DA NAVE ----
            var leftCol = new VisualElement();
            leftCol.AddToClassList("shipmenu-left-col");

            var slotsHeader = new Label(LocalizationCatalog.T(
                "EQUIPAMENTOS EXCLUSIVOS DA NAVE-MÃE (4 SISTEMAS)",
                "EXCLUSIVE MOTHERSHIP EQUIPMENT (4 SYSTEMS)"));
            slotsHeader.AddToClassList("shipmenu-section-lbl");
            leftCol.Add(slotsHeader);

            _slotsGridHost = new VisualElement();
            _slotsGridHost.AddToClassList("shipmenu-slots-grid");
            leftCol.Add(_slotsGridHost);

            var statsHeader = new Label(LocalizationCatalog.T(
                "ATRIBUTOS TÁTICOS DA NAVE (BASE + EQUIPAMENTOS)",
                "SHIP TACTICAL ATTRIBUTES (BASE + EQUIPMENT)"));
            statsHeader.AddToClassList("shipmenu-section-lbl");
            leftCol.Add(statsHeader);

            _statsGridHost = new VisualElement();
            _statsGridHost.AddToClassList("shipmenu-stats-grid");
            leftCol.Add(_statsGridHost);

            var invBox = new VisualElement();
            invBox.AddToClassList("shipmenu-inv-box");

            var toolbar = new VisualElement();
            toolbar.AddToClassList("shipmenu-inv-toolbar");
            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("shipmenu-tabs-row");

            _tabOwnedBtn = new Button(() => RefreshAll()) { name = "ShipTabOwned" };
            _tabOwnedBtn.AddToClassList("shipmenu-tab-btn");
            tabsRow.Add(_tabOwnedBtn);

            _filterClearBtn = new Button(() => { _selectedSlotFilter = null; RefreshAll(); }) { name = "ShipFilterClearBtn" };
            _filterClearBtn.AddToClassList("shipmenu-filter-clear");

            toolbar.Add(tabsRow);
            toolbar.Add(_filterClearBtn);
            invBox.Add(toolbar);

            _invScroll = new ScrollView(ScrollViewMode.Vertical) { name = "ShipInventoryScroll" };
            _invScroll.AddToClassList("shipmenu-inv-scroll");
            invBox.Add(_invScroll);

            leftCol.Add(invBox);

            // ---- DIREITA: NAVE 3D FLUTUANDO FULL-BLEED + ADMINISTRAÇÃO DAS SKILLS ----
            var rightCol = new VisualElement();
            rightCol.AddToClassList("shipmenu-right-col");

            _stageViewport = new VisualElement { name = "Ship3DStageViewport" };
            _stageViewport.AddToClassList("shipmenu-stage-viewport");
            _stageImg = new Image
            {
                scaleMode = ScaleMode.StretchToFill,
                image = _shipStage != null ? _shipStage.StageTexture : null
            };
            _stageImg.AddToClassList("shipmenu-stage-img");
            _stageImg.pickingMode = PickingMode.Ignore;
            _stageViewport.Add(_stageImg);

            _stageHintLbl = new Label { name = "Ship3DStageHint", pickingMode = PickingMode.Ignore };
            _stageHintLbl.AddToClassList("shipmenu-stage-hint");
            _stageViewport.Add(_stageHintLbl);

            _stageViewport.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                SyncStageViewportResolution(evt.newRect.width, evt.newRect.height);
            });

            _stageViewport.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.clickCount >= 2)
                {
                    _shipStage?.ResetOrbit();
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
            });
            _stageViewport.RegisterCallback<PointerUpEvent>(evt =>
            {
                _draggingStage = false;
                if (_stageViewport.HasPointerCapture(evt.pointerId))
                    _stageViewport.ReleasePointer(evt.pointerId);
            });
            _stageViewport.RegisterCallback<WheelEvent>(evt =>
            {
                _shipStage?.AddZoomDelta(evt.delta.y);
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
            // Ancora no _backdrop (acima das bordas dos subpainéis) dentro da área segura para nunca vazar/cortar embaixo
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
            var loadout = _session != null ? _session.GetOrCreateMothershipLoadout() : new MothershipLoadoutState();
            var stats = _session != null ? _session.GetMothershipStats() : MothershipLoadoutSystem.ComputeStats(loadout);
            var activeShip = _session != null ? _session.GetActivePilotShip() : PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;

            _kickerLbl.text = LocalizationCatalog.T(
                "ADMINISTRAÇÃO DA NAVE // EQUIPAMENTOS & SKILLS",
                "SHIP ADMINISTRATION // EQUIPMENT & SKILLS");
            _titleLbl.text = LocalizationCatalog.T(
                $"GESTÃO DA NAVE — {activeShip.Callsign} · ITENS & SKILLS",
                $"SHIP MANAGEMENT — {activeShip.Callsign} · ITEMS & SKILLS");
            _powerKickerLbl.text = LocalizationCatalog.T("PODER ESPACIAL", "SHIP POWER");
            _powerPillLbl.text = $"{stats.CombatPower:N0}";
            _goldKickerLbl.text = LocalizationCatalog.T("SOB", "SOB");
            _goldPillLbl.text = $"{gold:N0}";

            RebuildSlotsGrid(loadout);
            RebuildStatsGrid(stats);
            RebuildInventorySection(loadout);
            RebuildRightSkillsSummary(loadout, stats);

            _stageHintLbl.text = LocalizationCatalog.T("Arraste para girar · Scroll Zoom · 2× Resetar", "Drag to rotate · Scroll Zoom · 2× Reset");

            RefreshFeedback();
        }

        private void RebuildSlotsGrid(MothershipLoadoutState loadout)
        {
            _slotsGridHost.Clear();
            MothershipSlotType[] slots =
            {
                MothershipSlotType.Weapon,
                MothershipSlotType.ForceField,
                MothershipSlotType.WarpDrive,
                MothershipSlotType.RegenAi
            };
            string[] modClasses =
            {
                "shipmenu-slot-card--weapon",
                "shipmenu-slot-card--shield",
                "shipmenu-slot-card--warp",
                "shipmenu-slot-card--ai"
            };
            string[] emptyGlyphs = { "✦", "D", "V", "+" };

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                string eqId = loadout.GetEquippedId(slot);
                var def = !string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId) : null;

                var card = new VisualElement { name = "ShipSlot_" + slot };
                card.AddToClassList("shipmenu-slot-card");
                card.AddToClassList(modClasses[i]);
                if (_selectedSlotFilter.HasValue && _selectedSlotFilter.Value == slot)
                    card.AddToClassList("shipmenu-slot-card--selected");

                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target is Button) return;
                    _selectedSlotFilter = (_selectedSlotFilter.HasValue && _selectedSlotFilter.Value == slot) ? (MothershipSlotType?)null : slot;
                    RefreshAll();
                });

                var iconBox = new VisualElement();
                iconBox.AddToClassList("shipmenu-slot-icon-box");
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
                        var ghostImg = new Image { image = placeholderTex, scaleMode = ScaleMode.ScaleAndCrop, tintColor = new Color(0.55f, 0.72f, 0.88f, 0.36f) };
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
                var typeLbl = new Label(LocalizationCatalog.T(
                    MothershipLoadoutSystem.GetSlotName(slot, false),
                    MothershipLoadoutSystem.GetSlotName(slot, true)));
                typeLbl.AddToClassList("shipmenu-slot-type");

                var nameLbl = new Label(def != null
                    ? LocalizationCatalog.TranslateText(def.Name)
                    : LocalizationCatalog.T("[Vazio — Clique para filtrar]", "[Empty — Click to filter]"));
                nameLbl.AddToClassList("shipmenu-slot-item-name");

                var statsLbl = new Label(def != null
                    ? LocalizationCatalog.T(
                        MothershipLoadoutSystem.FormatPartBonusSummary(def, false),
                        MothershipLoadoutSystem.FormatPartBonusSummary(def, true))
                    : LocalizationCatalog.T(
                        MothershipLoadoutSystem.GetSlotRoleHint(slot, false),
                        MothershipLoadoutSystem.GetSlotRoleHint(slot, true)));
                statsLbl.AddToClassList("shipmenu-slot-item-stats");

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

                _slotsGridHost.Add(card);
            }
        }

        private void RebuildStatsGrid(MothershipComputedStats s)
        {
            _statsGridHost.Clear();
            AddStatCell(LocalizationCatalog.T("ATAQUE (ARMAS)", "ATTACK (WEAPONS)"), $"{s.Attack:0}", s.BonusAttack > 0 ? $"+{s.BonusAttack:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("DEFESA (CAMPO)", "DEFENSE (FIELD)"), $"{s.Defense:0}", s.BonusDefense > 0 ? $"+{s.BonusDefense:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("VELOCIDADE VOO", "FLIGHT SPEED"), $"{s.CruiseSpeed:0} m/s", s.BonusSpeedMetersPerSec > 0 ? $"+{s.BonusSpeedMetersPerSec:0} m/s" : "base");
            AddStatCell(LocalizationCatalog.T("VEL. DOBRA", "WARP SPEED"), $"{s.WarpSpeed:0} m/s", $"Boost {s.BoostSpeed:0}");

            AddStatCell(LocalizationCatalog.T("CASCO (VIDA)", "HULL (HP)"), $"{s.MaxHullHp:0}", s.BonusHullHp > 0 ? $"+{s.BonusHullHp:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("ESCUDO MÁX", "MAX SHIELD"), $"{s.MaxShieldHp:0}", s.BonusShieldHp > 0 ? $"+{s.BonusShieldHp:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("IA REGEN VIDA", "AI HULL REGEN"), $"+{s.HullRegenPerSec:0.#}/s", s.BonusHullRegenPerSec > 0 ? $"+{s.BonusHullRegenPerSec:0.#}/s IA" : "passivo");
            AddStatCell(LocalizationCatalog.T("IA REGEN FORÇA", "AI ENERGY REGEN"), $"+{s.EnergyRegenPerSec:0.#}/s", $"EN Máx {s.MaxAttackEnergy:0}");
        }

        private void AddStatCell(string key, string val, string bonus)
        {
            var cell = new VisualElement();
            cell.AddToClassList("shipmenu-stat-cell");
            var k = new Label(key); k.AddToClassList("shipmenu-stat-k");
            var v = new Label(val); v.AddToClassList("shipmenu-stat-v");
            var b = new Label(bonus); b.AddToClassList("shipmenu-stat-b");
            cell.Add(k); cell.Add(v); cell.Add(b);
            _statsGridHost.Add(cell);
        }

        private void RebuildInventorySection(MothershipLoadoutState loadout)
        {
            var ownedList = MothershipLoadoutSystem.GetExclusiveShipItemsInInventory(_session?.Inventory, _selectedSlotFilter);

            _tabOwnedBtn.text = LocalizationCatalog.T($"ESTOQUE DA NAVE ({ownedList.Count})", $"SHIP STORAGE ({ownedList.Count})");
            _tabOwnedBtn.EnableInClassList("shipmenu-tab-btn--active", true);

            _filterClearBtn.style.display = _selectedSlotFilter.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (_selectedSlotFilter.HasValue)
            {
                _filterClearBtn.text = LocalizationCatalog.T(
                    $"✕ Filtro: {MothershipLoadoutSystem.GetSlotName(_selectedSlotFilter.Value, false)}",
                    $"✕ Filter: {MothershipLoadoutSystem.GetSlotName(_selectedSlotFilter.Value, true)}");
            }

            _invScroll.Clear();

            if (ownedList.Count == 0)
            {
                var empty = new Label(LocalizationCatalog.T(
                    "Nenhum módulo de nave no estoque para este filtro. Forje novos módulos e decodifique Blueprints na Forja Espacial do Hangar — depois eles aparecerão aqui para equipar.",
                    "No ship modules in storage for this filter. Craft new modules and decode Blueprints in the Hangar Ship Forge — they will then appear here to equip."));
                empty.style.color = new Color(0.66f, 0.80f, 0.94f);
                empty.style.fontSize = 13.5f;
                empty.style.whiteSpace = WhiteSpace.Normal;
                empty.style.marginTop = 14;
                _invScroll.Add(empty);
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
        }

        private VisualElement BuildModuleRow(ItemDefinition def, string badgeText, Action onClick)
        {
            var row = new VisualElement();
            row.AddToClassList("shipmenu-item-row");

            var left = new VisualElement();
            left.AddToClassList("shipmenu-item-left");
            var icon = new Image { image = LoadIcon(def.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleAndCrop };
            icon.AddToClassList("shipmenu-item-icon");

            var meta = new VisualElement();
            meta.AddToClassList("shipmenu-item-meta");
            string nameStr = string.IsNullOrEmpty(badgeText)
                ? LocalizationCatalog.TranslateText(def.Name)
                : $"{LocalizationCatalog.TranslateText(def.Name)}  {badgeText}";
            var nm = new Label(nameStr);
            nm.AddToClassList("shipmenu-item-name");
            var bonus = new Label(LocalizationCatalog.T(
                MothershipLoadoutSystem.FormatPartBonusSummary(def, false),
                MothershipLoadoutSystem.FormatPartBonusSummary(def, true)));
            bonus.AddToClassList("shipmenu-item-bonus");
            meta.Add(nm);
            meta.Add(bonus);

            left.Add(icon);
            left.Add(meta);

            var btn = new Button(onClick)
            {
                text = LocalizationCatalog.T("EQUIPAR", "EQUIP")
            };
            btn.AddToClassList("shipmenu-action-equip");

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
                        $"100% Carga · {sustainSec:0.#}s Contínuo · Rec. 12,5%/s",
                        $"100% Charge · {sustainSec:0.#}s Stream · 12.5%/s");
                }
                case MothershipSkillId.MissileSalvo:
                    return LocalizationCatalog.T(
                        "5×20% Carga · Recarga 10%/s",
                        "5×20% Charge · 10%/s Recharge");
                case MothershipSkillId.CosmicMine:
                    return LocalizationCatalog.T(
                        "7×14,3% Carga · Recarga 8%/s",
                        "7×14.3% Charge · 8%/s Recharge");
                case MothershipSkillId.RegenAiPulse:
                    return LocalizationCatalog.T(
                        $"+{22f + stats.EnergyRegenPerSec * 1.2f:0} EN · 1,65× Armas · CD {sk.CooldownSeconds:0}s",
                        $"+{22f + stats.EnergyRegenPerSec * 1.2f:0} EN · 1.65× Weapons · CD {sk.CooldownSeconds:0}s");
                case MothershipSkillId.QuantumWarp:
                    return LocalizationCatalog.T(
                        "0 EN · Salto Quântico · 8 Fases",
                        "0 EN · Quantum Warp · 8 Phases");
                default:
                    return LocalizationCatalog.T(
                        $"{sk.EnergyCost:0} EN · CD {sk.CooldownSeconds:0.#}s · 8 Fases",
                        $"{sk.EnergyCost:0} EN · CD {sk.CooldownSeconds:0.#}s · 8 Phases");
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
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

            var hdr = new Label(LocalizationCatalog.T(
                "SKILLS DA NAVE (CLIQUE PARA INSPECIONAR & FILTRAR MÓDULO)",
                "SHIP SKILLS (CLICK TO INSPECT & FILTER LINKED MODULE)"));
            hdr.AddToClassList("shipmenu-section-lbl");
            _skillsPanelHost.Add(hdr);

            var grid = new VisualElement();
            grid.AddToClassList("shipmenu-skills-grid");
            _skillsPanelHost.Add(grid);

            var skills = MothershipLoadoutSystem.GetAllSkills();
            MothershipSkillDefinition selectedDef = null;

            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                bool isSel = sk.Id == _selectedSkillId;
                if (isSel) selectedDef = sk;

                var card = new VisualElement { name = $"ShipSkillCard_{sk.Id}" };
                card.AddToClassList("shipmenu-skill-card");
                if (isSel)
                {
                    Color hi = new Color(0.28f, 0.90f, 1.00f, 0.92f);
                    card.style.borderTopColor = hi; card.style.borderBottomColor = hi;
                    card.style.borderLeftColor = hi; card.style.borderRightColor = hi;
                    card.style.backgroundColor = new Color(0.08f, 0.20f, 0.34f, 0.95f);
                }

                var capturedId = sk.Id;
                card.RegisterCallback<ClickEvent>(evt =>
                {
                    _selectedSkillId = capturedId;
                    RefreshAll();
                    evt.StopPropagation();
                });

                var iconBox = new VisualElement();
                iconBox.AddToClassList("shipmenu-skill-icon-box");
                var skTex = LoadIcon(sk.IconResourcePath);
                if (skTex != null)
                {
                    var skImg = new Image { image = skTex, scaleMode = ScaleMode.ScaleAndCrop };
                    skImg.AddToClassList("shipmenu-skill-icon");
                    iconBox.Add(skImg);
                }
                card.Add(iconBox);

                var meta = new VisualElement();
                meta.AddToClassList("shipmenu-skill-meta");

                var nm = new Label($"[{sk.HotkeyLabel}] {LocalizationCatalog.T(sk.NamePt, sk.NameEn)}");
                nm.AddToClassList("shipmenu-skill-mini-name");
                meta.Add(nm);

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
                string synSlotName = MothershipLoadoutSystem.GetSlotName(synSlot, !isPt);
                string equippedId = loadout != null ? loadout.GetEquippedId(synSlot) : "";
                var equippedDef = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;

                var detailBox = new VisualElement { name = "ShipSelectedSkillInspector" };
                detailBox.AddToClassList("shipmenu-skill-inspector");

                var topRow = new VisualElement();
                topRow.AddToClassList("shipmenu-skill-inspector-top");

                var head = new VisualElement();
                head.AddToClassList("shipmenu-skill-inspector-head");

                var selIconBox = new VisualElement();
                selIconBox.AddToClassList("shipmenu-skill-inspector-icon-box");
                var selTex = LoadIcon(selectedDef.IconResourcePath);
                if (selTex != null)
                {
                    var selImg = new Image { image = selTex, scaleMode = ScaleMode.ScaleAndCrop };
                    selImg.AddToClassList("shipmenu-skill-icon");
                    selIconBox.Add(selImg);
                }
                head.Add(selIconBox);

                var titles = new VisualElement();
                titles.AddToClassList("shipmenu-skill-inspector-titles");

                var dKicker = new Label(isPt
                    ? $"SISTEMA VINCULADO: {synSlotName}"
                    : $"LINKED SYSTEM: {synSlotName}");
                dKicker.AddToClassList("shipmenu-skill-inspector-kicker");

                var dTitle = new Label($"[{selectedDef.HotkeyLabel}] {(isPt ? selectedDef.NamePt : selectedDef.NameEn)}");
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
                    text = isPt ? $"Filtrar {synSlotName}" : $"Filter {synSlotName}"
                };
                filterSlotBtn.AddToClassList("shipmenu-skill-filter-btn");

                topRow.Add(head);
                topRow.Add(filterSlotBtn);
                detailBox.Add(topRow);

                var chipsRow = new VisualElement();
                chipsRow.AddToClassList("shipmenu-skill-chips-row");
                chipsRow.Add(CreateSkillTelemetryChip(FormatSkillCostSummary(selectedDef, stats), "shipmenu-skill-chip--gold"));

                if (SpaceWeaponChargeBank.IsChargeManagedWeapon(selectedDef.Id))
                {
                    chipsRow.Add(CreateSkillTelemetryChip(LocalizationCatalog.T(
                        "SOBRECARGA EM 0%: RECARGA LENTA ATÉ 100%",
                        "OVERLOAD AT 0%: SLOW COOLING TO 100%")));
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
                        LocalizationCatalog.T($"MÓDULO ATIVO: {modName}", $"ACTIVE MODULE: {modName}"),
                        "shipmenu-skill-chip--emerald"));
                }
                else
                {
                    chipsRow.Add(CreateSkillTelemetryChip(
                        LocalizationCatalog.T("SLOT VAZIO — EQUIPE NO ESTOQUE À ESQUERDA", "EMPTY SLOT — EQUIP FROM LEFT STOCK")));
                }
                detailBox.Add(chipsRow);

                var dDesc = new Label(isPt ? selectedDef.DescriptionPt : selectedDef.DescriptionEn);
                dDesc.AddToClassList("shipmenu-skill-inspector-desc");
                detailBox.Add(dDesc);

                _skillsPanelHost.Add(detailBox);
            }
        }

        private void OnEquipItem(string itemId)
        {
            if (_session == null) return;
            var res = _session.EquipMothershipPart(itemId);
            SetFeedback(res.Message, !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                _shipStage?.TriggerEquipPulse();
                _onLoadoutChanged?.Invoke();
            }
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
            RefreshAll();
        }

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
