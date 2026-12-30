using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel **Full-Screen 3D de Seleção de Naves estilo Ace Combat AAA** do Hangar Espacial 360°:
    /// - Palco 3D Full-HD ao vivo (<see cref="HangarShipSelect3DStage"/>) sobre fundo aeroespacial dedicado
    ///   (<c>Textures/UI/Hangar/bg_ace_hangar_stage.png</c>) + HUD vetorial tático (<c>Painter2D</c>) com bússola azimute.
    /// - Lista vertical Ace Combat das 13 naves 3D reais (<see cref="PlayableShipCatalog"/>) com filtros de classe,
    ///   navegação por teclado (`↑/↓`, `←/→`, `1–4`, `R`, `Enter`, `Esc`) e prévia 360° com zoom.
    /// - Dossiê técnico à direita com 6 barras comparativas (`+Δ` / `-Δ` vs nave ativa), poder de combate real,
    ///   estatísticas computadas com os 4 módulos equipados, desbloqueio direto no Hangar e botão imediato de **DECOLAR**.
    /// </summary>
    public sealed class HangarShipSelectModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/HangarShipSelectModal";
        public const string BackdropArtResourcePath = "Textures/UI/Hangar/bg_ace_hangar_stage";
        public const string IconResSovereignsPath = "Textures/UI/SpaceCombat/icon_space_sovereign_coin";
        public const string IconResMetalsPath = "Textures/UI/Items/res_metals";
        public const string IconResMineralsPath = "Textures/UI/Items/res_minerals";
        public const string IconCommissionLockPath = "Textures/UI/Login/icon_login_lock";
        public const string IconCommissionForgePath = "Textures/UI/ShipForge/icon_ship_forge_emblem";
        public const string IconCommissionWarningPath = "Textures/UI/Icons/icon_ui_warning_overload";

        public readonly struct CommissionResourceEntry
        {
            public readonly string Key;
            public readonly string NamePt;
            public readonly string NameEn;
            public readonly string IconPath;
            public readonly int Cost;
            public readonly int Owned;
            public int Missing => Mathf.Max(0, Cost - Owned);
            public bool IsSufficient => Owned >= Cost;
            public float Coverage01 => Cost <= 0 ? 1f : Mathf.Clamp01(Owned / (float)Cost);

            public CommissionResourceEntry(string key, string namePt, string nameEn, string iconPath, int cost, int owned)
            {
                Key = key;
                NamePt = namePt;
                NameEn = nameEn;
                IconPath = iconPath;
                Cost = Mathf.Max(0, cost);
                Owned = Mathf.Max(0, owned);
            }
        }

        private sealed class ResourceLedgerRowWidgets
        {
            public VisualElement Root;
            public Image Icon;
            public Label NameLbl;
            public Label PriceLbl;
            public Label OwnedLbl;
            public Label StatusBadgeLbl;
            public VisualElement ProgFill;
        }

        private enum ShipClassFilter
        {
            All = 0,
            AnuArmada = 1,
            ArchonArmada = 2,
            LightFighter = 3,
            CosmicFlagship = 4,
            Interceptor = 5,
            HeavyBomber = 6,
            RailArtillery = 7
        }

        private sealed class StatBarWidgets
        {
            public Label ValLbl;
            public Label DeltaLbl;
            public VisualElement Fill;
            public VisualElement ActiveMarker;
        }

        /// <summary>Overlay vetorial Painter2D estilo HUD militar Ace Combat (bússola azimute + cantoneiras + mira lateral).</summary>
        private sealed class AceTacticalReticleElement : VisualElement
        {
            private float _headingDeg;
            private Color _accent = new Color(0.22f, 0.88f, 1.00f, 1f);

            public AceTacticalReticleElement()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnGenerateVisualContent;
            }

            public void UpdateTelemetry(float yawDegrees, Color accent)
            {
                float h = ((yawDegrees % 360f) + 360f) % 360f;
                if (Mathf.Abs(h - _headingDeg) > 0.25f || accent != _accent)
                {
                    _headingDeg = h;
                    _accent = accent;
                    MarkDirtyRepaint();
                }
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                Rect r = contentRect;
                if (r.width < 200f || r.height < 200f) return;
                var p = ctx.painter2D;

                float cx = r.width * 0.5f;
                float cy = r.height * 0.5f;

                // 1. Bússola azimute superior central (estilo HUD de caça Ace Combat)
                float tapeW = Mathf.Clamp(r.width * 0.26f, 240f, 440f);
                float tapeY = 82f;
                p.lineWidth = 1.1f;
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.34f);
                p.BeginPath();
                p.MoveTo(new Vector2(cx - tapeW * 0.5f, tapeY));
                p.LineTo(new Vector2(cx + tapeW * 0.5f, tapeY));
                p.Stroke();

                const float degPerPx = 0.25f;
                int startDeg = Mathf.FloorToInt(_headingDeg - (tapeW * 0.5f) * degPerPx);
                int endDeg = Mathf.CeilToInt(_headingDeg + (tapeW * 0.5f) * degPerPx);
                for (int d = startDeg; d <= endDeg; d++)
                {
                    if (d % 5 != 0) continue;
                    float dx = (d - _headingDeg) / degPerPx;
                    float x = cx + dx;
                    bool major = (d % 15 == 0);
                    float tickH = major ? 9f : 4.5f;
                    p.lineWidth = major ? 1.4f : 1.0f;
                    p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, major ? 0.62f : 0.32f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, tapeY));
                    p.LineTo(new Vector2(x, tapeY - tickH));
                    p.Stroke();
                }

                // Triângulo indicador de proa no centro da bússola
                p.fillColor = new Color(1.00f, 0.78f, 0.28f, 0.90f);
                p.BeginPath();
                p.MoveTo(new Vector2(cx, tapeY + 2f));
                p.LineTo(new Vector2(cx - 5f, tapeY + 9f));
                p.LineTo(new Vector2(cx + 5f, tapeY + 9f));
                p.ClosePath();
                p.Fill();

                // 2. Cantoneiras táticas enquadrando o palco central 3D
                float boxW = Mathf.Clamp(r.width - 930f, 260f, 760f);
                float boxH = Mathf.Clamp(r.height - 230f, 220f, 640f);
                float x0 = cx - boxW * 0.5f;
                float x1 = cx + boxW * 0.5f;
                float y0 = cy - boxH * 0.5f;
                float y1 = cy + boxH * 0.5f;
                float leg = 26f;

                p.lineWidth = 1.6f;
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.48f);

                // Top-Left
                p.BeginPath(); p.MoveTo(new Vector2(x0, y0 + leg)); p.LineTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x0 + leg, y0)); p.Stroke();
                // Top-Right
                p.BeginPath(); p.MoveTo(new Vector2(x1 - leg, y0)); p.LineTo(new Vector2(x1, y0)); p.LineTo(new Vector2(x1, y0 + leg)); p.Stroke();
                // Bottom-Left
                p.BeginPath(); p.MoveTo(new Vector2(x0, y1 - leg)); p.LineTo(new Vector2(x0, y1)); p.LineTo(new Vector2(x0 + leg, y1)); p.Stroke();
                // Bottom-Right
                p.BeginPath(); p.MoveTo(new Vector2(x1 - leg, y1)); p.LineTo(new Vector2(x1, y1)); p.LineTo(new Vector2(x1, y1 - leg)); p.Stroke();

                // 3. Escala de arfagem sutil nos flancos internos
                p.lineWidth = 1.0f;
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.24f);
                for (int i = -2; i <= 2; i++)
                {
                    float py = cy + i * 38f;
                    float w = i == 0 ? 18f : 10f;
                    p.BeginPath(); p.MoveTo(new Vector2(x0 + 8f, py)); p.LineTo(new Vector2(x0 + 8f + w, py)); p.Stroke();
                    p.BeginPath(); p.MoveTo(new Vector2(x1 - 8f, py)); p.LineTo(new Vector2(x1 - 8f - w, py)); p.Stroke();
                }
            }
        }

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _standalonePs;
        private StyleSheet _sheet;

        private HangarShipSelect3DStage _stage3D;
        private GameSession _session;
        private Action _onClose;
        private Action _onLaunchSpaceFlight;
        private Action _onOpenShipEquipment;
        private Action _onOpenShipForge;
        private Action _onOpenFleetBuilder;
        private Action _onOpenCosmicStory;
        private Action<PlayableShipDefinition> _onActiveShipChanged;

        private VisualElement _backdrop;
        private Image _stageImage;
        private AceTacticalReticleElement _reticleOverlay;
        private VisualElement _lockedBayOverlay;
        private Label _lockedBayKickerLbl;
        private Label _lockedBayTitleLbl;
        private Label _lockedBayDescLbl;

        // Top Bar
        private Label _topKickerLbl;
        private Label _topTitleLbl;
        private Label _activeShipPillLbl;
        private Label _resGoldNameLbl;
        private Label _resMetalsNameLbl;
        private Label _resMineralsNameLbl;
        private Label _resFleetNameLbl;
        private Label _resGoldLbl;
        private Label _resMetalsLbl;
        private Label _resMineralsLbl;
        private Label _fleetCountLbl;
        private Button _navEquipBtn;
        private Button _navForgeBtn;
        private Button _navFleetBtn;
        private Button _navStoryBtn;
        private Button _navCloseBtn;

        // Left Roster
        private Label _rosterTitleLbl;
        private VisualElement _filterRow;
        private ScrollView _rosterScroll;
        private Label _rosterCountLbl;
        private readonly Dictionary<ShipClassFilter, Button> _filterButtons = new Dictionary<ShipClassFilter, Button>();
        private readonly List<PlayableShipDefinition> _visibleShips = new List<PlayableShipDefinition>();

        // Right Dossier
        private Label _dosCallsignLbl;
        private Label _dosNameLbl;
        private Label _dosRoleLbl;
        private Label _cpKickerLbl;
        private Label _dosCpLbl;
        private Label _dosBriefingLbl;
        private readonly Label[] _statNameLbls = new Label[6];
        private readonly StatBarWidgets[] _statBars = new StatBarWidgets[6];
        private readonly Label[] _specKeyLbls = new Label[6];
        private Label _specAtkLbl;
        private Label _specDefLbl;
        private Label _specHullLbl;
        private Label _specShieldLbl;
        private Label _specSpeedLbl;
        private Label _specAgilityLbl;
        private Label _loadoutHeaderLbl;
        private Label _loadoutSummaryLbl;
        private VisualElement _unlockBox;
        private Image _unlockHdrIcon;
        private Label _unlockTitleLbl;
        private Label _unlockStatusPillLbl;
        private VisualElement _unlockColsHdr;
        private Label _unlockColNameLbl;
        private Label _unlockColPriceLbl;
        private Label _unlockColOwnedLbl;
        private VisualElement _unlockRowsHost;
        private readonly ResourceLedgerRowWidgets[] _inlineReqRows = new ResourceLedgerRowWidgets[3];
        private Label _unlockCostsLbl;
        private Label _unlockHintLbl;
        private Button _unlockOpenModalBtn;
        private VisualElement _repairStrip;
        private Label _repairSummaryLbl;
        private Button _repairFlagshipBtn;
        private Button _repairFleetBtn;
        private VisualElement _feedbackPill;
        private Label _feedbackLbl;
        private bool _feedbackIsDefaultHint = true;

        // Centered AAA Commissioning Modal Overlay
        private VisualElement _commOverlay;
        private VisualElement _commModal;
        private VisualElement _commPortraitFrame;
        private Image _commPortraitImg;
        private Label _commKickerLbl;
        private Label _commShipNameLbl;
        private Label _commShipMetaLbl;
        private Image _commStatusEmblem;
        private VisualElement _commBanner;
        private Label _commBannerLbl;
        private VisualElement _commTableHdr;
        private Label _commThResLbl;
        private Label _commThPriceLbl;
        private Label _commThOwnedLbl;
        private Label _commThStatusLbl;
        private VisualElement _commRowsHost;
        private readonly ResourceLedgerRowWidgets[] _modalReqRows = new ResourceLedgerRowWidgets[3];
        private Label _commTipLbl;
        private Button _commFleetOrStoryBtn;
        private Button _commCloseBtn;
        private Button _commConfirmBtn;
        private string _commissionModalShipId;

        // Bottom Bar
        private readonly Dictionary<AceShipCameraPreset, Button> _camPresetBtns = new Dictionary<AceShipCameraPreset, Button>();
        private Button _autoSpinBtn;
        private Label _camTelemetryLbl;
        private Button _secondaryCtaBtn;
        private Button _primaryCtaBtn;

        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;
        private GameLanguage _lastAppliedTypographyLang = (GameLanguage)(-1);

        private ShipClassFilter _activeFilter = ShipClassFilter.All;
        private string _inspectedShipId = PlayableShipCatalog.DefaultShipId;
        private bool _draggingStage;
        private Vector2 _lastPointerPos;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        private static HangarShipSelectModalView _activeInstance;
        public static bool IsAnyOpen => _activeInstance != null && _activeInstance.IsOpen;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public bool IsCommissionModalOpen => IsReady && _commOverlay != null && _commOverlay.style.display == DisplayStyle.Flex;
        public string InspectedShipId => _inspectedShipId;
        public HangarShipSelect3DStage Stage3D => _stage3D;

        /// <summary>Calcula a tabela organizada (Preço vs. Você Tem) usando exatamente os mesmos saldos validados em PlayableShipCatalog.CanAffordUnlock.</summary>
        public static CommissionResourceEntry[] BuildResourceRequirements(PlayableShipDefinition ship, GameSession session)
        {
            int gold = session?.Inventory?.Gold ?? 0;
            int metals = session?.ResourceMine?.Metals ?? 0;
            int minerals = session?.ResourceMine?.Minerals ?? 0;

            return new[]
            {
                new CommissionResourceEntry("sob", "Soberanos (SOB)", "Sovereigns (SOB)", IconResSovereignsPath, ship?.UnlockSovereigns ?? 0, gold),
                new CommissionResourceEntry("metals", "Metais", "Metals", IconResMetalsPath, ship?.UnlockMetals ?? 0, metals),
                new CommissionResourceEntry("minerals", "Minerais", "Minerals", IconResMineralsPath, ship?.UnlockMinerals ?? 0, minerals)
            };
        }

        public void Initialize(
            UIThemeAndPanelManager uiTheme,
            Action onClose,
            Action onLaunchSpaceFlight,
            Action onOpenShipEquipment = null,
            Action onOpenShipForge = null,
            Action<PlayableShipDefinition> onActiveShipChanged = null,
            Action onOpenFleetBuilder = null,
            Action onOpenCosmicStory = null)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onLaunchSpaceFlight = onLaunchSpaceFlight;
            _onOpenShipEquipment = onOpenShipEquipment;
            _onOpenShipForge = onOpenShipForge;
            _onActiveShipChanged = onActiveShipChanged;
            _onOpenFleetBuilder = onOpenFleetBuilder;
            _onOpenCosmicStory = onOpenCosmicStory;

            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session, string preselectShipId = null)
        {
            _session = session;
            EnsureBuilt();
            if (_backdrop == null) return;

            if (_session != null && _session.Hangar != null)
            {
                PlayableShipCatalog.EnsureInitialized(_session.Hangar);
            }

            string initialId = !string.IsNullOrEmpty(preselectShipId) && PlayableShipCatalog.TryGetExact(preselectShipId) != null
                ? preselectShipId
                : (_session != null ? _session.GetActivePilotShip().ShipId : PlayableShipCatalog.DefaultShipId);

            _activeFilter = ShipClassFilter.All;
            _inspectedShipId = initialId;
            _feedbackIsDefaultHint = true;
            SetFeedback(LocDefaultHint(GetLang()), isError: false);

            _stage3D?.SetStageVisible(true);
            _stage3D?.ApplyCameraPreset(AceShipCameraPreset.HeroThreeQuarter, instant: !Application.isPlaying);
            RefreshAll(triggerSweep: false);

            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("hangar_ship_select", true);

            if (Application.isPlaying)
            {
                _backdrop.AddToClassList("ace-entering");
                _backdrop.schedule.Execute(() => _backdrop?.RemoveFromClassList("ace-entering")).ExecuteLater(16);
            }
            else
            {
                _backdrop.RemoveFromClassList("ace-entering");
            }
        }

        public void Hide()
        {
            TryCloseCommissionModal();
            bool wasOpen = IsOpen;
            _draggingStage = false;
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
            }
            _stage3D?.SetStageVisible(false);
            if (wasOpen)
                SfxBus.RaisePanel("hangar_ship_select", false);
        }

        public void SelectInspectedShip(string shipId, bool triggerSweep = true)
        {
            var def = PlayableShipCatalog.TryGetExact(shipId);
            if (def == null) return;
            _inspectedShipId = def.ShipId;
            RefreshAll(triggerSweep);
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (_stage3D != null)
            {
                var def = PlayableShipCatalog.Get(_inspectedShipId);
                Color acc = new Color(def.AccentR, def.AccentG, def.AccentB, 1f);
                _reticleOverlay?.UpdateTelemetry(_stage3D.CurrentYawDegrees, acc);
                if (_camTelemetryLbl != null)
                {
                    float hdg = ((_stage3D.CurrentYawDegrees % 360f) + 360f) % 360f;
                    float zoom = 0.70f + _stage3D.CurrentZoomNormalized * 0.90f;
                    _camTelemetryLbl.text = $"HDG {hdg:000}° · PITCH {_stage3D.CurrentPitchDegrees:+00;-00}° · ZOOM {zoom:0.0}×";
                }
            }

            if (GameInputBindings.IsTextInputFocused()) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (IsCommissionModalOpen)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    var defModal = PlayableShipCatalog.TryGetExact(_commissionModalShipId);
                    bool storyLockedModal = IsShipStoryLocked(defModal);
                    bool canAffordModal = defModal != null && !storyLockedModal
                        && PlayableShipCatalog.CanAffordUnlock(defModal, _session?.ResourceMine, _session?.Inventory);
                    if (canAffordModal)
                        ConfirmCommissionFromModal();
                    else
                        TryCloseCommissionModal();
                }
                return;
            }

            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                StepRosterSelection(+1);
            else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                StepRosterSelection(-1);

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed)
                _stage3D?.AddOrbitDelta(-140f * dt, 0f);
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed)
                _stage3D?.AddOrbitDelta(+140f * dt, 0f);

            if (kb.digit1Key.wasPressedThisFrame) SetCameraPreset(AceShipCameraPreset.HeroThreeQuarter);
            else if (kb.digit2Key.wasPressedThisFrame) SetCameraPreset(AceShipCameraPreset.SideProfile);
            else if (kb.digit3Key.wasPressedThisFrame) SetCameraPreset(AceShipCameraPreset.TopTactical);
            else if (kb.digit4Key.wasPressedThisFrame) SetCameraPreset(AceShipCameraPreset.AfterburnerRear);
            else if (kb.rKey.wasPressedThisFrame) ToggleAutoSpin();
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                HandlePrimaryCtaClicked();
        }

        private void StepRosterSelection(int delta)
        {
            if (_visibleShips.Count == 0) return;
            int idx = _visibleShips.FindIndex(s => string.Equals(s.ShipId, _inspectedShipId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            else idx = (idx + delta + _visibleShips.Count) % _visibleShips.Count;
            SelectInspectedShip(_visibleShips[idx].ShipId, triggerSweep: true);
        }

        private void SetCameraPreset(AceShipCameraPreset preset)
        {
            _stage3D?.ApplyCameraPreset(preset);
            RefreshCameraButtons();
        }

        private void ToggleAutoSpin()
        {
            _stage3D?.ToggleAutoSpin();
            RefreshCameraButtons();
        }

        private void EnsureBuilt()
        {
            if (_built && _backdrop != null && _backdrop.parent != null) return;

            var hostRoot = ResolveHostRoot();
            if (hostRoot == null) return;

            if (_stage3D == null)
                _stage3D = GetComponent<HangarShipSelect3DStage>() ?? gameObject.AddComponent<HangarShipSelect3DStage>();
            _stage3D.EnsureBuilt();

            _backdrop = new VisualElement { name = "AceShipSelectBackdrop" };
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.display = DisplayStyle.None;

            _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null)
                _backdrop.styleSheets.Add(_sheet);

            // 1. Fundo Aeroespacial Ace Combat 16:9
            var bgTex = Resources.Load<Texture2D>(BackdropArtResourcePath);
            var bgImg = new Image
            {
                name = "AceHangarBackdropArt",
                image = bgTex,
                scaleMode = ScaleMode.ScaleAndCrop
            };
            bgImg.AddToClassList("ace-bg-layer");
            bgImg.pickingMode = PickingMode.Ignore;
            _backdrop.Add(bgImg);

            // 2. Palco 3D Live em Tela Cheia (Interativo 360° Drag + Scroll Zoom)
            var stageWrap = new VisualElement { name = "Ace3DStageViewport" };
            stageWrap.AddToClassList("ace-stage-viewport");
            stageWrap.pickingMode = PickingMode.Position;
            _stageImage = new Image
            {
                name = "AceShip3DRenderImage",
                image = _stage3D.StageTexture,
                scaleMode = ScaleMode.ScaleToFit
            };
            _stageImage.AddToClassList("ace-stage-image");
            _stageImage.pickingMode = PickingMode.Position;
            _stageImage.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0 || evt.button == 1)
                {
                    _draggingStage = true;
                    _lastPointerPos = evt.position;
                    _stageImage.CapturePointer(evt.pointerId);
                    evt.StopPropagation();
                }
            });
            _stageImage.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_draggingStage) return;
                Vector2 cur = evt.position;
                Vector2 delta = cur - _lastPointerPos;
                _lastPointerPos = cur;
                _stage3D?.AddOrbitDelta(delta.x, delta.y);
                evt.StopPropagation();
            });
            _stageImage.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (_draggingStage)
                {
                    _draggingStage = false;
                    if (_stageImage.HasPointerCapture(evt.pointerId))
                        _stageImage.ReleasePointer(evt.pointerId);
                }
            });
            _stageImage.RegisterCallback<WheelEvent>(evt =>
            {
                _stage3D?.AddZoomDelta(evt.delta.y);
                evt.StopPropagation();
            });
            stageWrap.Add(_stageImage);
            _backdrop.Add(stageWrap);

            // 3. Retícula vetorial tática Ace Combat Painter2D sobre o palco 3D aberto
            _reticleOverlay = new AceTacticalReticleElement { name = "AceTacticalReticle" };
            _reticleOverlay.AddToClassList("ace-reticle-layer");
            _backdrop.Add(_reticleOverlay);

            // 3b. Selo de Sigilo da Armada exibido quando uma nave bloqueada está selecionada (zero malha 3D visível!)
            _lockedBayOverlay = new VisualElement { name = "AceLockedBayOverlay", pickingMode = PickingMode.Ignore };
            _lockedBayOverlay.AddToClassList("ace-locked-bay-overlay");
            _lockedBayOverlay.style.display = DisplayStyle.None;

            var lockedCard = new VisualElement { pickingMode = PickingMode.Ignore };
            lockedCard.AddToClassList("ace-locked-bay-card");
            var lockIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            lockIconWrap.AddToClassList("ace-locked-bay-icon-wrap");
            var lockIcon = new Image
            {
                image = Resources.Load<Texture2D>(IconCommissionLockPath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            lockIcon.AddToClassList("ace-locked-bay-icon");
            lockIconWrap.Add(lockIcon);
            lockedCard.Add(lockIconWrap);

            var lang = GetLang();
            _lockedBayKickerLbl = new Label(LocLockedBayKicker(lang));
            _lockedBayKickerLbl.AddToClassList("ace-locked-bay-kicker");
            _lockedBayTitleLbl = new Label(LocLockedBayDefaultTitle(lang));
            _lockedBayTitleLbl.AddToClassList("ace-locked-bay-title");
            _lockedBayDescLbl = new Label(LocLockedBayDefaultDesc(lang));
            _lockedBayDescLbl.AddToClassList("ace-locked-bay-desc");

            lockedCard.Add(_lockedBayKickerLbl);
            lockedCard.Add(_lockedBayTitleLbl);
            lockedCard.Add(_lockedBayDescLbl);
            _lockedBayOverlay.Add(lockedCard);
            _backdrop.Add(_lockedBayOverlay);

            // 4. Barra Superior de Comando
            BuildTopCommandBar();

            // 5. Asa Esquerda: Lista Ace Combat das Naves 3D
            BuildLeftRosterWing();

            // 6. Asa Direita: Dossiê Técnico + Barras Comparativas Ace Combat (com scroll anti-corte)
            BuildRightDossierWing();

            // 7. Barra Inferior: Câmeras 3D + CTAs de Seleção & Decolagem
            BuildBottomLaunchBar();

            // 8. Modal AAA Centralizado de Comissionamento (Preço vs. Você Tem + Confirmação)
            BuildCommissioningModalOverlay();

            hostRoot.Add(_backdrop);
            _built = true;
            ApplyTypographyAndPreLocalizedMarker(lang);
        }

        private void BuildTopCommandBar()
        {
            var lang = GetLang();
            var topBar = new VisualElement { name = "AceTopCommandBar" };
            topBar.AddToClassList("ace-top-bar");

            var brandWrap = new VisualElement();
            brandWrap.AddToClassList("ace-brand-wrap");

            var bar = new VisualElement();
            bar.AddToClassList("ace-brand-bar");
            brandWrap.Add(bar);

            var brandCol = new VisualElement();
            brandCol.AddToClassList("ace-brand-col");

            _topKickerLbl = new Label(LocTopKicker(lang));
            _topKickerLbl.AddToClassList("ace-kicker");

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;

            _topTitleLbl = new Label(LocTopTitle(lang));
            _topTitleLbl.AddToClassList("ace-title");

            _activeShipPillLbl = new Label(LocActivePill(lang, "ANU-00"));
            _activeShipPillLbl.AddToClassList("ace-card-badge");
            _activeShipPillLbl.AddToClassList("ace-card-badge--active");
            _activeShipPillLbl.style.marginLeft = 10;

            titleRow.Add(_topTitleLbl);
            titleRow.Add(_activeShipPillLbl);
            brandCol.Add(_topKickerLbl);
            brandCol.Add(titleRow);
            brandWrap.Add(brandCol);
            topBar.Add(brandWrap);

            // Strip de recursos do Hangar
            var resStrip = new VisualElement();
            resStrip.AddToClassList("ace-resources-strip");
            _resGoldLbl = AddResourcePill(resStrip, "SOB", "ace-res-val--gold", false, out _resGoldNameLbl);
            _resMetalsLbl = AddResourcePill(resStrip, LocResShort(lang, "metals"), null, false, out _resMetalsNameLbl);
            _resMineralsLbl = AddResourcePill(resStrip, LocResShort(lang, "minerals"), null, false, out _resMineralsNameLbl);
            _fleetCountLbl = AddResourcePill(resStrip, LocResShort(lang, "fleet"), "ace-res-val--cyan", true, out _resFleetNameLbl);
            topBar.Add(resStrip);

            // Botões de navegação rápida (compactos para caber com folga de 1280px a 4K)
            var navRow = new VisualElement();
            navRow.AddToClassList("ace-top-actions");

            if (_onOpenShipEquipment != null)
            {
                _navEquipBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenShipEquipment?.Invoke();
                })
                {
                    name = "AceBtnOpenEquipment"
                };
                CosmicUi.SetButtonIconAndText(
                    _navEquipBtn,
                    "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_settings_gear",
                    LocNavModules(lang),
                    iconSizePx: 15f,
                    gapPx: 5f);
                _navEquipBtn.AddToClassList("ace-nav-btn");
                navRow.Add(_navEquipBtn);
            }

            if (_onOpenShipForge != null)
            {
                _navForgeBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenShipForge?.Invoke();
                })
                {
                    name = "AceBtnOpenForge"
                };
                CosmicUi.SetButtonIconAndText(
                    _navForgeBtn,
                    "Textures/UI/ShipForge/icon_ship_forge_emblem",
                    LocNavForge(lang),
                    iconSizePx: 15f,
                    gapPx: 5f);
                _navForgeBtn.AddToClassList("ace-nav-btn");
                _navForgeBtn.AddToClassList("ace-nav-btn--forge");
                navRow.Add(_navForgeBtn);
            }

            if (_onOpenFleetBuilder != null)
            {
                _navFleetBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenFleetBuilder?.Invoke();
                })
                {
                    name = "AceBtnOpenFleetBuilder"
                };
                CosmicUi.SetButtonIconAndText(
                    _navFleetBtn,
                    "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_launch_thruster",
                    LocNavFleet(lang),
                    iconSizePx: 15f,
                    gapPx: 5f);
                _navFleetBtn.AddToClassList("ace-nav-btn");
                navRow.Add(_navFleetBtn);
            }

            if (_onOpenCosmicStory != null)
            {
                _navStoryBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenCosmicStory?.Invoke();
                })
                {
                    name = "AceBtnOpenCosmicStory",
                    text = LocNavStory(lang)
                };
                _navStoryBtn.AddToClassList("ace-nav-btn");
                _navStoryBtn.AddToClassList("ace-nav-btn--forge");
                navRow.Add(_navStoryBtn);
            }

            _navCloseBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            })
            {
                name = "AceBtnClose",
                text = LocNavBack(lang)
            };
            _navCloseBtn.AddToClassList("ace-nav-btn");
            _navCloseBtn.AddToClassList("ace-nav-btn--close");
            navRow.Add(_navCloseBtn);

            topBar.Add(navRow);
            _backdrop.Add(topBar);
        }

        private static Label AddResourcePill(VisualElement parent, string label, string valClass, bool last, out Label keyLbl)
        {
            var pill = new VisualElement();
            pill.AddToClassList("ace-res-pill");
            if (last) pill.AddToClassList("ace-res-pill--last");

            keyLbl = new Label(label);
            keyLbl.AddToClassList("ace-res-lbl");
            var v = new Label("0");
            v.AddToClassList("ace-res-val");
            if (!string.IsNullOrEmpty(valClass)) v.AddToClassList(valClass);

            pill.Add(keyLbl);
            pill.Add(v);
            parent.Add(pill);
            return v;
        }

        private void BuildLeftRosterWing()
        {
            var lang = GetLang();
            _activeInstance = this;
            var left = new VisualElement { name = "AceLeftRosterWing" };
            left.AddToClassList("ace-left-wing");

            int totalCatalog = PlayableShipCatalog.GetAll().Count;
            var hdr = new VisualElement();
            hdr.AddToClassList("ace-section-hdr");
            _rosterTitleLbl = new Label(LocRosterTitle(lang, totalCatalog));
            _rosterTitleLbl.AddToClassList("ace-section-title");
            _rosterCountLbl = new Label($"3 / {totalCatalog}");
            _rosterCountLbl.AddToClassList("ace-section-meta");
            hdr.Add(_rosterTitleLbl);
            hdr.Add(_rosterCountLbl);
            left.Add(hdr);

            _filterRow = new VisualElement();
            _filterRow.AddToClassList("ace-filter-row");
            _filterButtons.Clear();

            ShipClassFilter[] filters =
            {
                ShipClassFilter.All,
                ShipClassFilter.AnuArmada,
                ShipClassFilter.ArchonArmada,
                ShipClassFilter.Interceptor,
                ShipClassFilter.HeavyBomber,
                ShipClassFilter.RailArtillery
            };
            for (int i = 0; i < filters.Length; i++)
            {
                var f = filters[i];
                var b = new Button(() =>
                {
                    _activeFilter = f;
                    RefreshRosterList();
                })
                {
                    name = $"AceFilter_{f}",
                    text = LocFilterLabel(lang, f)
                };
                b.AddToClassList("ace-filter-chip");
                _filterButtons[f] = b;
                _filterRow.Add(b);
            }
            left.Add(_filterRow);

            _rosterScroll = new ScrollView(ScrollViewMode.Vertical) { name = "AceRosterScroll" };
            _rosterScroll.AddToClassList("ace-roster-scroll");
            left.Add(_rosterScroll);

            _backdrop.Add(left);
        }

        private void BuildRightDossierWing()
        {
            var lang = GetLang();
            var right = new VisualElement { name = "AceRightDossierWing" };
            right.AddToClassList("ace-right-wing");

            var hdr = new VisualElement();
            hdr.AddToClassList("ace-dossier-hdr");

            var titleCol = new VisualElement();
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;

            _dosCallsignLbl = new Label("XF-01 · TIER I");
            _dosCallsignLbl.AddToClassList("ace-dossier-callsign");
            _dosNameLbl = new Label(LocShipName(PlayableShipCatalog.Get(PlayableShipCatalog.FalconShipId), lang));
            _dosNameLbl.AddToClassList("ace-dossier-name");
            _dosRoleLbl = new Label(LocShipRole(PlayableShipCatalog.Get(PlayableShipCatalog.FalconShipId), lang));
            _dosRoleLbl.AddToClassList("ace-dossier-role");

            titleCol.Add(_dosCallsignLbl);
            titleCol.Add(_dosNameLbl);
            titleCol.Add(_dosRoleLbl);

            var cpBox = new VisualElement();
            cpBox.AddToClassList("ace-cp-box");
            _cpKickerLbl = new Label(LocCpKicker(lang));
            _cpKickerLbl.AddToClassList("ace-cp-kicker");
            _dosCpLbl = new Label("0");
            _dosCpLbl.AddToClassList("ace-cp-val");
            cpBox.Add(_cpKickerLbl);
            cpBox.Add(_dosCpLbl);

            hdr.Add(titleCol);
            hdr.Add(cpBox);
            right.Add(hdr);

            var dossierScroll = new ScrollView(ScrollViewMode.Vertical) { name = "AceDossierScroll" };
            dossierScroll.AddToClassList("ace-dossier-scroll");

            _dosBriefingLbl = new Label("");
            _dosBriefingLbl.AddToClassList("ace-briefing");
            dossierScroll.Add(_dosBriefingLbl);

            // 6 Barras de Performance Ace Combat (com marcador da nave ativa + delta colorido)
            var statsPanel = new VisualElement();
            statsPanel.AddToClassList("ace-stats-panel");
            Color[] statColors =
            {
                new Color(0.22f, 0.90f, 1.00f),
                new Color(0.32f, 0.98f, 0.72f),
                new Color(1.00f, 0.42f, 0.30f),
                new Color(1.00f, 0.76f, 0.28f),
                new Color(0.42f, 0.72f, 1.00f),
                new Color(0.76f, 0.50f, 1.00f)
            };
            for (int i = 0; i < statColors.Length; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("ace-stat-row");

                var top = new VisualElement();
                top.AddToClassList("ace-stat-top");
                var nameLbl = new Label(LocStatName(lang, i));
                nameLbl.AddToClassList("ace-stat-name");
                _statNameLbls[i] = nameLbl;

                var nums = new VisualElement();
                nums.AddToClassList("ace-stat-nums");
                var valLbl = new Label("0");
                valLbl.AddToClassList("ace-stat-val");
                var deltaLbl = new Label("");
                deltaLbl.AddToClassList("ace-stat-delta");
                nums.Add(valLbl);
                nums.Add(deltaLbl);

                top.Add(nameLbl);
                top.Add(nums);

                var track = new VisualElement();
                track.AddToClassList("ace-stat-track");
                var fill = new VisualElement();
                fill.AddToClassList("ace-stat-fill");
                fill.style.backgroundColor = statColors[i];
                var marker = new VisualElement();
                marker.AddToClassList("ace-stat-marker");
                track.Add(fill);
                track.Add(marker);

                row.Add(top);
                row.Add(track);
                statsPanel.Add(row);

                _statBars[i] = new StatBarWidgets
                {
                    ValLbl = valLbl,
                    DeltaLbl = deltaLbl,
                    Fill = fill,
                    ActiveMarker = marker
                };
            }
            dossierScroll.Add(statsPanel);

            // Grade de Especificações Reais no Espaço 3D (Chassi + 4 Módulos Equipados)
            var specGrid = new VisualElement();
            specGrid.AddToClassList("ace-specs-grid");
            _specAtkLbl = AddSpecCell(specGrid, LocSpecKey(lang, 0), out _specKeyLbls[0]);
            _specDefLbl = AddSpecCell(specGrid, LocSpecKey(lang, 1), out _specKeyLbls[1]);
            _specHullLbl = AddSpecCell(specGrid, LocSpecKey(lang, 2), out _specKeyLbls[2]);
            _specShieldLbl = AddSpecCell(specGrid, LocSpecKey(lang, 3), out _specKeyLbls[3]);
            _specSpeedLbl = AddSpecCell(specGrid, LocSpecKey(lang, 4), out _specKeyLbls[4]);
            _specAgilityLbl = AddSpecCell(specGrid, LocSpecKey(lang, 5), out _specKeyLbls[5]);
            dossierScroll.Add(specGrid);

            // Resumo das Habilidades Únicas + Módulos que acompanham a nave selecionada
            var loadoutBox = new VisualElement();
            loadoutBox.AddToClassList("ace-loadout-box");
            _loadoutHeaderLbl = new Label(LocLoadoutHeader(lang));
            _loadoutHeaderLbl.AddToClassList("ace-stat-name");
            _loadoutSummaryLbl = new Label("—");
            _loadoutSummaryLbl.AddToClassList("ace-loadout-line");
            loadoutBox.Add(_loadoutHeaderLbl);
            loadoutBox.Add(_loadoutSummaryLbl);
            dossierScroll.Add(loadoutBox);

            // Cartão Organizado de Requisitos de Comissionamento (Preço vs. Você Tem — visível para naves bloqueadas)
            _unlockBox = new VisualElement { name = "AceUnlockRequirementsBox" };
            _unlockBox.AddToClassList("ace-unlock-box");

            var uHdr = new VisualElement();
            uHdr.AddToClassList("ace-unlock-hdr");
            var uHdrLeft = new VisualElement();
            uHdrLeft.AddToClassList("ace-unlock-hdr-left");

            _unlockHdrIcon = new Image
            {
                name = "AceUnlockHeaderIcon",
                image = Resources.Load<Texture2D>(IconCommissionLockPath),
                scaleMode = ScaleMode.ScaleToFit
            };
            _unlockHdrIcon.AddToClassList("ace-unlock-hdr-icon");

            _unlockTitleLbl = new Label(LocUnlockTitle(lang));
            _unlockTitleLbl.AddToClassList("ace-unlock-title");
            uHdrLeft.Add(_unlockHdrIcon);
            uHdrLeft.Add(_unlockTitleLbl);

            _unlockStatusPillLbl = new Label("");
            _unlockStatusPillLbl.AddToClassList("ace-unlock-status-pill");
            uHdr.Add(uHdrLeft);
            uHdr.Add(_unlockStatusPillLbl);
            _unlockBox.Add(uHdr);

            _unlockColsHdr = new VisualElement();
            _unlockColsHdr.AddToClassList("ace-req-cols-hdr");
            _unlockColNameLbl = new Label(LocColResource(lang));
            _unlockColNameLbl.AddToClassList("ace-req-col-k");
            _unlockColNameLbl.AddToClassList("ace-req-col-name");
            _unlockColPriceLbl = new Label(LocColPrice(lang));
            _unlockColPriceLbl.AddToClassList("ace-req-col-k");
            _unlockColPriceLbl.AddToClassList("ace-req-col-price");
            _unlockColOwnedLbl = new Label(LocColOwned(lang));
            _unlockColOwnedLbl.AddToClassList("ace-req-col-k");
            _unlockColOwnedLbl.AddToClassList("ace-req-col-owned");
            _unlockColsHdr.Add(_unlockColNameLbl);
            _unlockColsHdr.Add(_unlockColPriceLbl);
            _unlockColsHdr.Add(_unlockColOwnedLbl);
            _unlockBox.Add(_unlockColsHdr);

            _unlockRowsHost = new VisualElement { name = "AceUnlockResourceRows" };
            _unlockRowsHost.AddToClassList("ace-req-list");
            for (int i = 0; i < _inlineReqRows.Length; i++)
            {
                _inlineReqRows[i] = BuildResourceLedgerRow(isModal: false, index: i);
                _unlockRowsHost.Add(_inlineReqRows[i].Root);
            }
            _unlockBox.Add(_unlockRowsHost);

            _unlockCostsLbl = new Label("");
            _unlockCostsLbl.AddToClassList("ace-unlock-costs");
            _unlockCostsLbl.style.display = DisplayStyle.None;
            _unlockBox.Add(_unlockCostsLbl);

            var tipBox = new VisualElement();
            tipBox.AddToClassList("ace-unlock-tip-box");
            _unlockHintLbl = new Label(LocUnlockTipNormal(lang));
            _unlockHintLbl.AddToClassList("ace-unlock-hint");
            tipBox.Add(_unlockHintLbl);
            _unlockBox.Add(tipBox);

            _unlockOpenModalBtn = new Button(() => OpenCommissionModal(_inspectedShipId))
            {
                name = "AceBtnOpenCommissionModal"
            };
            _unlockOpenModalBtn.AddToClassList("ace-unlock-open-modal-btn");
            CosmicUi.SetButtonIconAndText(
                _unlockOpenModalBtn,
                IconCommissionForgePath,
                LocUnlockOpenModalDefault(lang),
                iconSizePx: 14f,
                gapPx: 6f);
            _unlockBox.Add(_unlockOpenModalBtn);

            dossierScroll.Add(_unlockBox);

            right.Add(dossierScroll);

            // Faixa de Reparo da Nave-Mãe & Frota (blindada via USS #AceShipSelectBackdrop .ace-repair-*)
            _repairStrip = new VisualElement { name = "AceRepairStrip" };
            _repairStrip.AddToClassList("ace-repair-strip");
            _repairStrip.style.display = DisplayStyle.None;

            _repairSummaryLbl = new Label("");
            _repairSummaryLbl.AddToClassList("ace-repair-summary");
            _repairStrip.Add(_repairSummaryLbl);

            var repBtns = new VisualElement();
            repBtns.AddToClassList("ace-repair-btns");
            _repairFlagshipBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (_session == null) return;
                var res = _session.RepairFlagshipStructuralDamage();
                _feedbackIsDefaultHint = false;
                SetFeedback(LocRepairFeedback(GetLang(), isFleet: false, res.Ok, res.Message), !res.Ok);
                RefreshAll(triggerSweep: false);
            }) { name = "AceRepairFlagshipBtn" };
            _repairFlagshipBtn.AddToClassList("ace-repair-btn");
            _repairFlagshipBtn.AddToClassList("ace-repair-btn--flagship");
            repBtns.Add(_repairFlagshipBtn);

            _repairFleetBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (_session == null) return;
                var res = _session.RepairEntireFleetInHangar();
                _feedbackIsDefaultHint = false;
                SetFeedback(LocRepairFeedback(GetLang(), isFleet: true, res.Ok, res.Message), !res.Ok);
                RefreshAll(triggerSweep: false);
            }) { name = "AceRepairFleetBtn" };
            _repairFleetBtn.AddToClassList("ace-repair-btn");
            _repairFleetBtn.AddToClassList("ace-repair-btn--fleet");
            repBtns.Add(_repairFleetBtn);
            _repairStrip.Add(repBtns);
            right.Add(_repairStrip);

            _feedbackPill = new VisualElement { name = "AceFeedbackPill" };
            _feedbackPill.AddToClassList("ace-feedback-pill");
            _feedbackLbl = new Label("");
            _feedbackLbl.AddToClassList("ace-feedback-lbl");
            _feedbackPill.Add(_feedbackLbl);
            right.Add(_feedbackPill);

            _backdrop.Add(right);
        }

        private static ResourceLedgerRowWidgets BuildResourceLedgerRow(bool isModal, int index)
        {
            var root = new VisualElement { name = isModal ? $"AceCommRow_{index}" : $"AceReqRow_{index}" };
            root.AddToClassList(isModal ? "ace-comm-row" : "ace-req-row");

            var mainRow = new VisualElement();
            mainRow.AddToClassList(isModal ? "ace-comm-row-main" : "ace-req-row-top");

            var icon = new Image { scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList(isModal ? "ace-comm-row-icon" : "ace-req-icon");

            var nameLbl = new Label("");
            nameLbl.AddToClassList(isModal ? "ace-comm-row-name" : "ace-req-name");

            var priceLbl = new Label("0");
            priceLbl.AddToClassList(isModal ? "ace-comm-row-price" : "ace-req-price");

            var ownedLbl = new Label("0");
            ownedLbl.AddToClassList(isModal ? "ace-comm-row-owned" : "ace-req-owned");

            mainRow.Add(icon);
            mainRow.Add(nameLbl);
            mainRow.Add(priceLbl);
            mainRow.Add(ownedLbl);

            Label badgeLbl = null;
            if (isModal)
            {
                var badgeWrap = new VisualElement();
                badgeWrap.AddToClassList("ace-comm-row-badge-wrap");
                badgeLbl = new Label("OK");
                badgeLbl.AddToClassList("ace-comm-row-badge");
                badgeWrap.Add(badgeLbl);
                mainRow.Add(badgeWrap);
            }

            var progTrack = new VisualElement();
            progTrack.AddToClassList(isModal ? "ace-comm-prog-track" : "ace-req-prog-track");
            var progFill = new VisualElement();
            progFill.AddToClassList(isModal ? "ace-comm-prog-fill" : "ace-req-prog-fill");
            progTrack.Add(progFill);

            root.Add(mainRow);
            root.Add(progTrack);

            return new ResourceLedgerRowWidgets
            {
                Root = root,
                Icon = icon,
                NameLbl = nameLbl,
                PriceLbl = priceLbl,
                OwnedLbl = ownedLbl,
                StatusBadgeLbl = badgeLbl,
                ProgFill = progFill
            };
        }

        private void BuildCommissioningModalOverlay()
        {
            var lang = GetLang();
            _commOverlay = new VisualElement { name = "AceCommissionModalOverlay" };
            _commOverlay.style.display = DisplayStyle.None;
            _commOverlay.pickingMode = PickingMode.Position;
            _commOverlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _commOverlay)
                {
                    TryCloseCommissionModal();
                    evt.StopPropagation();
                }
            });

            _commModal = new VisualElement { name = "AceCommissionModalCard" };
            _commModal.AddToClassList("ace-comm-modal");
            _commModal.pickingMode = PickingMode.Position;
            _commModal.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            // Cabeçalho: Retrato da Nave + Título + Emblema de Status + Fechar (X)
            var hdr = new VisualElement();
            hdr.AddToClassList("ace-comm-hdr");

            _commPortraitFrame = new VisualElement();
            _commPortraitFrame.AddToClassList("ace-comm-portrait-frame");
            _commPortraitImg = new Image { scaleMode = ScaleMode.ScaleToFit };
            _commPortraitImg.AddToClassList("ace-comm-portrait-img");
            _commPortraitFrame.Add(_commPortraitImg);

            var titleCol = new VisualElement();
            titleCol.AddToClassList("ace-comm-title-col");
            _commKickerLbl = new Label(LocCommKickerDefault(lang));
            _commKickerLbl.AddToClassList("ace-comm-kicker");
            _commShipNameLbl = new Label("");
            _commShipNameLbl.AddToClassList("ace-comm-ship-name");
            _commShipMetaLbl = new Label("");
            _commShipMetaLbl.AddToClassList("ace-comm-ship-meta");
            titleCol.Add(_commKickerLbl);
            titleCol.Add(_commShipNameLbl);
            titleCol.Add(_commShipMetaLbl);

            _commStatusEmblem = new Image { scaleMode = ScaleMode.ScaleToFit };
            _commStatusEmblem.AddToClassList("ace-comm-status-emblem");

            var closeX = new Button(() => TryCloseCommissionModal())
            {
                name = "AceCommCloseXBtn",
                text = "✕"
            };
            closeX.AddToClassList("ace-comm-close-x");

            hdr.Add(_commPortraitFrame);
            hdr.Add(titleCol);
            hdr.Add(_commStatusEmblem);
            hdr.Add(closeX);
            _commModal.Add(hdr);

            // Faixa de Status Dinâmica (Pronto / Recursos Insuficientes / Bloqueio de História)
            _commBanner = new VisualElement { name = "AceCommStatusBanner" };
            _commBanner.AddToClassList("ace-comm-banner");
            _commBannerLbl = new Label("");
            _commBannerLbl.AddToClassList("ace-comm-banner-lbl");
            _commBanner.Add(_commBannerLbl);
            _commModal.Add(_commBanner);

            // Cabeçalho da Tabela Organizada de Recursos (Recurso | Preço | Você Tem | Saldo)
            _commTableHdr = new VisualElement();
            _commTableHdr.AddToClassList("ace-comm-table-hdr");
            _commThResLbl = new Label(LocColResource(lang));
            _commThResLbl.AddToClassList("ace-comm-th");
            _commThResLbl.AddToClassList("ace-comm-th-res");
            _commThPriceLbl = new Label(LocColPrice(lang));
            _commThPriceLbl.AddToClassList("ace-comm-th");
            _commThPriceLbl.AddToClassList("ace-comm-th-price");
            _commThOwnedLbl = new Label(LocColOwned(lang));
            _commThOwnedLbl.AddToClassList("ace-comm-th");
            _commThOwnedLbl.AddToClassList("ace-comm-th-owned");
            _commThStatusLbl = new Label(LocColStatus(lang));
            _commThStatusLbl.AddToClassList("ace-comm-th");
            _commThStatusLbl.AddToClassList("ace-comm-th-status");
            _commTableHdr.Add(_commThResLbl);
            _commTableHdr.Add(_commThPriceLbl);
            _commTableHdr.Add(_commThOwnedLbl);
            _commTableHdr.Add(_commThStatusLbl);
            _commModal.Add(_commTableHdr);

            // 3 Linhas da Tabela Organizada com Ícones PNG Reais + Barras de Progresso
            _commRowsHost = new VisualElement { name = "AceCommResourceRows" };
            _commRowsHost.AddToClassList("ace-comm-rows");
            for (int i = 0; i < _modalReqRows.Length; i++)
            {
                _modalReqRows[i] = BuildResourceLedgerRow(isModal: true, index: i);
                _commRowsHost.Add(_modalReqRows[i].Root);
            }
            _commModal.Add(_commRowsHost);

            // Faixa de Dica Tática
            var tipStrip = new VisualElement();
            tipStrip.AddToClassList("ace-comm-tip-strip");
            _commTipLbl = new Label("");
            _commTipLbl.AddToClassList("ace-comm-tip-lbl");
            tipStrip.Add(_commTipLbl);
            _commModal.Add(tipStrip);

            // Barra de Ações do Modal
            var actions = new VisualElement();
            actions.AddToClassList("ace-comm-actions");

            _commFleetOrStoryBtn = new Button(HandleCommissionModalShortcutClicked)
            {
                name = "AceCommSecondaryActionBtn"
            };
            _commFleetOrStoryBtn.AddToClassList("ace-comm-btn-ghost");

            _commCloseBtn = new Button(() => TryCloseCommissionModal())
            {
                name = "AceCommCloseBtn",
                text = LocClose(lang)
            };
            _commCloseBtn.AddToClassList("ace-comm-btn-ghost");

            _commConfirmBtn = new Button(() => ConfirmCommissionFromModal())
            {
                name = "AceCommConfirmBtn"
            };
            _commConfirmBtn.AddToClassList("ace-comm-btn-confirm");

            actions.Add(_commFleetOrStoryBtn);
            actions.Add(_commCloseBtn);
            actions.Add(_commConfirmBtn);
            _commModal.Add(actions);

            _commOverlay.Add(_commModal);
            _backdrop.Add(_commOverlay);
        }

        private static Label AddSpecCell(VisualElement grid, string key, out Label keyLbl)
        {
            var cell = new VisualElement();
            cell.AddToClassList("ace-spec-cell");
            keyLbl = new Label(key);
            keyLbl.AddToClassList("ace-spec-k");
            var v = new Label("0");
            v.AddToClassList("ace-spec-v");
            cell.Add(keyLbl);
            cell.Add(v);
            grid.Add(cell);
            return v;
        }

        private void BuildBottomLaunchBar()
        {
            var lang = GetLang();
            var bottom = new VisualElement { name = "AceBottomLaunchBar" };
            bottom.AddToClassList("ace-bottom-bar");

            var camRow = new VisualElement();
            camRow.AddToClassList("ace-cam-controls");
            _camPresetBtns.Clear();

            var camDock = new VisualElement { name = "AceCamDock" };
            camDock.AddToClassList("ace-cam-dock");

            AceShipCameraPreset[] camPresets =
            {
                AceShipCameraPreset.HeroThreeQuarter,
                AceShipCameraPreset.SideProfile,
                AceShipCameraPreset.TopTactical,
                AceShipCameraPreset.AfterburnerRear
            };
            for (int i = 0; i < camPresets.Length; i++)
            {
                var p = camPresets[i];
                var b = new Button(() => SetCameraPreset(p))
                {
                    name = $"AceCamPreset_{p}",
                    text = LocCameraLabel(lang, p)
                };
                b.AddToClassList("ace-cam-btn");
                _camPresetBtns[p] = b;
                camDock.Add(b);
            }

            var divider = new VisualElement();
            divider.AddToClassList("ace-cam-divider");
            camDock.Add(divider);

            _autoSpinBtn = new Button(ToggleAutoSpin)
            {
                name = "AceCamAutoSpinBtn"
            };
            _autoSpinBtn.AddToClassList("ace-cam-btn");
            _autoSpinBtn.AddToClassList("ace-cam-btn--last");
            CosmicUi.SetButtonIconAndText(
                _autoSpinBtn,
                CosmicUi.IconUiOrbitSpin,
                LocSpinLabel(lang),
                iconSizePx: 16f,
                gapPx: 6f);
            camDock.Add(_autoSpinBtn);

            camRow.Add(camDock);

            var telemetryPill = new VisualElement { name = "AceCamTelemetryPill" };
            telemetryPill.AddToClassList("ace-telemetry-pill");
            _camTelemetryLbl = new Label("HDG 326° · PITCH +13° · ZOOM 1.0×");
            _camTelemetryLbl.AddToClassList("ace-cam-telemetry");
            telemetryPill.Add(_camTelemetryLbl);
            camRow.Add(telemetryPill);
            bottom.Add(camRow);

            var ctaRow = new VisualElement();
            ctaRow.AddToClassList("ace-cta-row");

            _secondaryCtaBtn = new Button(HandleSecondaryCtaClicked)
            {
                name = "AceBtnSelectActiveShip",
                text = LocSelectAircraftDefault(lang)
            };
            _secondaryCtaBtn.AddToClassList("ace-cta-secondary");
            ctaRow.Add(_secondaryCtaBtn);

            _primaryCtaBtn = new Button(HandlePrimaryCtaClicked)
            {
                name = "AceBtnPrimaryLaunchOrUnlock"
            };
            _primaryCtaBtn.AddToClassList("ace-cta-launch");
            CosmicUi.SetButtonIconAndText(
                _primaryCtaBtn,
                CosmicUi.IconUiLaunchShip,
                LocLaunchDefault(lang),
                iconSizePx: 22f,
                gapPx: 9f);
            ctaRow.Add(_primaryCtaBtn);

            bottom.Add(ctaRow);
            _backdrop.Add(bottom);
        }

        private void RefreshAll(bool triggerSweep)
        {
            if (!_built) return;
            var lang = GetLang();
            var hangar = _session?.Hangar;
            if (hangar != null) PlayableShipCatalog.EnsureInitialized(hangar);

            var activeShip = PlayableShipCatalog.GetActiveShip(hangar);
            var inspected = PlayableShipCatalog.Get(_inspectedShipId);
            bool unlocked = PlayableShipCatalog.IsUnlocked(hangar, inspected.ShipId);

            RefreshLocalizedStaticLabels(lang);

            // Top bar telemetry
            if (_activeShipPillLbl != null)
                _activeShipPillLbl.text = LocActivePill(lang, activeShip.Callsign);
            if (_resGoldLbl != null)
                _resGoldLbl.text = $"{(_session?.Inventory?.Gold ?? 0):N0}";
            if (_resMetalsLbl != null)
                _resMetalsLbl.text = $"{(_session?.ResourceMine?.Metals ?? 0):N0}";
            if (_resMineralsLbl != null)
                _resMineralsLbl.text = $"{(_session?.ResourceMine?.Minerals ?? 0):N0}";

            int unlockedCount = PlayableShipCatalog.GetUnlockedCount(hangar);
            int totalCount = PlayableShipCatalog.GetAll().Count;
            if (_fleetCountLbl != null) _fleetCountLbl.text = $"{unlockedCount}/{totalCount}";
            if (_rosterCountLbl != null) _rosterCountLbl.text = $"{unlockedCount} / {totalCount}";

            RefreshRosterList();
            RefreshDossier(inspected, activeShip, unlocked);
            RefreshActionButtons(inspected, activeShip, unlocked);
            RefreshCameraButtons();

            _stage3D?.ShowShip(inspected, isLocked: !unlocked, triggerSweep: triggerSweep);
            if (_stageImage != null && _stage3D != null)
                _stageImage.image = _stage3D.StageTexture;

            if (_lockedBayOverlay != null)
            {
                _lockedBayOverlay.style.display = unlocked ? DisplayStyle.None : DisplayStyle.Flex;
                if (!unlocked)
                {
                    if (_lockedBayKickerLbl != null)
                        _lockedBayKickerLbl.text = LocLockedBayKicker(lang);
                    if (_lockedBayTitleLbl != null)
                        _lockedBayTitleLbl.text = $"{inspected.Callsign} · {LocLockedTag(lang)}";
                    if (_lockedBayDescLbl != null)
                    {
                        bool storyLocked = IsShipStoryLocked(inspected);
                        _lockedBayDescLbl.text = storyLocked
                            ? LocLockedBayStoryDesc(lang, LocStoryAct(inspected, lang))
                            : LocLockedBayCommissionDesc(lang);
                    }
                }
            }

            if (_feedbackIsDefaultHint && _feedbackLbl != null)
                SetFeedback(LocDefaultHint(lang), isError: false);

            ApplyTypographyAndPreLocalizedMarker(lang);
        }

        private void RefreshLocalizedStaticLabels(GameLanguage lang)
        {
            int totalCatalog = PlayableShipCatalog.GetAll().Count;
            if (_topKickerLbl != null) _topKickerLbl.text = LocTopKicker(lang);
            if (_topTitleLbl != null) _topTitleLbl.text = LocTopTitle(lang);
            if (_resGoldNameLbl != null) _resGoldNameLbl.text = "SOB";
            if (_resMetalsNameLbl != null) _resMetalsNameLbl.text = LocResShort(lang, "metals");
            if (_resMineralsNameLbl != null) _resMineralsNameLbl.text = LocResShort(lang, "minerals");
            if (_resFleetNameLbl != null) _resFleetNameLbl.text = LocResShort(lang, "fleet");

            if (_navEquipBtn != null)
                CosmicUi.SetButtonIconAndText(_navEquipBtn, "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_settings_gear", LocNavModules(lang), 15f, 5f);
            if (_navForgeBtn != null)
                CosmicUi.SetButtonIconAndText(_navForgeBtn, "Textures/UI/ShipForge/icon_ship_forge_emblem", LocNavForge(lang), 15f, 5f);
            if (_navFleetBtn != null)
                CosmicUi.SetButtonIconAndText(_navFleetBtn, "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_launch_thruster", LocNavFleet(lang), 15f, 5f);
            if (_navStoryBtn != null) _navStoryBtn.text = LocNavStory(lang);
            if (_navCloseBtn != null) _navCloseBtn.text = LocNavBack(lang);

            if (_rosterTitleLbl != null) _rosterTitleLbl.text = LocRosterTitle(lang, totalCatalog);
            foreach (var kv in _filterButtons)
                kv.Value.text = LocFilterLabel(lang, kv.Key);

            if (_cpKickerLbl != null) _cpKickerLbl.text = LocCpKicker(lang);
            for (int i = 0; i < _statNameLbls.Length; i++)
                if (_statNameLbls[i] != null) _statNameLbls[i].text = LocStatName(lang, i);
            for (int i = 0; i < _specKeyLbls.Length; i++)
                if (_specKeyLbls[i] != null) _specKeyLbls[i].text = LocSpecKey(lang, i);
            if (_loadoutHeaderLbl != null) _loadoutHeaderLbl.text = LocLoadoutHeader(lang);

            if (_unlockTitleLbl != null) _unlockTitleLbl.text = LocUnlockTitle(lang);
            if (_unlockColNameLbl != null) _unlockColNameLbl.text = LocColResource(lang);
            if (_unlockColPriceLbl != null) _unlockColPriceLbl.text = LocColPrice(lang);
            if (_unlockColOwnedLbl != null) _unlockColOwnedLbl.text = LocColOwned(lang);

            if (_commThResLbl != null) _commThResLbl.text = LocColResource(lang);
            if (_commThPriceLbl != null) _commThPriceLbl.text = LocColPrice(lang);
            if (_commThOwnedLbl != null) _commThOwnedLbl.text = LocColOwned(lang);
            if (_commThStatusLbl != null) _commThStatusLbl.text = LocColStatus(lang);

            foreach (var kv in _camPresetBtns)
                kv.Value.text = LocCameraLabel(lang, kv.Key);
            if (_autoSpinBtn != null)
                CosmicUi.SetButtonIconAndText(_autoSpinBtn, CosmicUi.IconUiOrbitSpin, LocSpinLabel(lang), 16f, 6f);
        }

        private void RefreshRosterList()
        {
            var lang = GetLang();
            foreach (var kv in _filterButtons)
            {
                kv.Value.EnableInClassList("ace-filter-chip--active", kv.Key == _activeFilter);
            }

            if (_rosterScroll == null) return;
            _rosterScroll.Clear();
            _visibleShips.Clear();

            var hangar = _session?.Hangar;
            var activeShip = PlayableShipCatalog.GetActiveShip(hangar);
            var all = PlayableShipCatalog.GetAll();

            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                if (!MatchesFilter(def, _activeFilter)) continue;
                _visibleShips.Add(def);

                bool isUnlocked = PlayableShipCatalog.IsUnlocked(hangar, def.ShipId);
                bool isActive = string.Equals(activeShip.ShipId, def.ShipId, StringComparison.OrdinalIgnoreCase);
                bool isSelected = string.Equals(_inspectedShipId, def.ShipId, StringComparison.OrdinalIgnoreCase);

                var card = new VisualElement { name = $"AceShipCard_{def.ShipId}" };
                card.AddToClassList("ace-ship-card");
                if (isSelected) card.AddToClassList("ace-ship-card--selected");
                if (isActive) card.AddToClassList("ace-ship-card--active");
                if (!isUnlocked) card.AddToClassList("ace-ship-card--locked");

                string capturedId = def.ShipId;
                card.RegisterCallback<ClickEvent>(evt =>
                {
                    SelectInspectedShip(capturedId, triggerSweep: true);
                    evt.StopPropagation();
                });

                var csBox = new VisualElement();
                csBox.AddToClassList("ace-card-callsign-box");
                var csLbl = new Label(def.Callsign);
                csLbl.AddToClassList("ace-card-callsign");
                csLbl.style.color = new Color(def.AccentR, def.AccentG, def.AccentB, 1f);
                var tierLbl = new Label(new string('★', Mathf.Clamp(def.Tier, 1, 5)));
                tierLbl.AddToClassList("ace-card-tier");
                csBox.Add(csLbl);
                csBox.Add(tierLbl);

                var body = new VisualElement();
                body.AddToClassList("ace-card-body");
                var nLbl = new Label(LocShipName(def, lang));
                nLbl.AddToClassList("ace-card-name");
                var rLbl = new Label(LocShipRole(def, lang));
                rLbl.AddToClassList("ace-card-role");
                body.Add(nLbl);
                body.Add(rLbl);

                var badge = new Label(
                    isActive ? LocBadgeActive(lang) :
                    isUnlocked ? LocBadgeReady(lang) :
                    LocBadgeLocked(lang));
                badge.AddToClassList("ace-card-badge");
                badge.AddToClassList(
                    isActive ? "ace-card-badge--active" :
                    isUnlocked ? "ace-card-badge--ready" :
                    "ace-card-badge--locked");

                card.Add(csBox);
                card.Add(body);
                card.Add(badge);
                _rosterScroll.Add(card);
            }

            ApplyTypographyAndPreLocalizedMarker(lang);
        }

        private void RefreshDossier(PlayableShipDefinition inspected, PlayableShipDefinition activeShip, bool unlocked)
        {
            var lang = GetLang();
            string rarityTag = LocRarityTag(lang, inspected.Rarity);

            if (_dosCallsignLbl != null)
                _dosCallsignLbl.text = $"{inspected.Callsign} · TIER {inspected.Tier} · {rarityTag}";
            if (_dosNameLbl != null)
                _dosNameLbl.text = LocShipName(inspected, lang);
            if (_dosRoleLbl != null)
                _dosRoleLbl.text = LocShipRole(inspected, lang);
            if (_dosBriefingLbl != null)
                _dosBriefingLbl.text = LocShipBriefing(inspected, lang);

            var loadout = _session?.GetOrCreateMothershipLoadout();
            var baseLoadoutStats = MothershipLoadoutSystem.ComputeStats(loadout);
            var previewStats = PlayableShipCatalog.ApplyHullModifiers(baseLoadoutStats, inspected);

            if (_dosCpLbl != null)
                _dosCpLbl.text = $"{previewStats.CombatPower:N0}";

            int[] curRatings =
            {
                inspected.RatingSpeed, inspected.RatingMobility, inspected.RatingFirepower,
                inspected.RatingArmor, inspected.RatingShield, inspected.RatingWarp
            };
            int[] refRatings =
            {
                activeShip.RatingSpeed, activeShip.RatingMobility, activeShip.RatingFirepower,
                activeShip.RatingArmor, activeShip.RatingShield, activeShip.RatingWarp
            };

            for (int i = 0; i < _statBars.Length; i++)
            {
                var w = _statBars[i];
                if (w == null) continue;
                int v = Mathf.Clamp(curRatings[i], 0, 100);
                int r = Mathf.Clamp(refRatings[i], 0, 100);
                int delta = v - r;

                w.ValLbl.text = v.ToString();
                w.Fill.style.width = Length.Percent(v);
                w.ActiveMarker.style.left = Length.Percent(r);
                w.ActiveMarker.style.display = string.Equals(inspected.ShipId, activeShip.ShipId, StringComparison.OrdinalIgnoreCase)
                    ? DisplayStyle.None
                    : DisplayStyle.Flex;

                w.DeltaLbl.RemoveFromClassList("ace-stat-delta--up");
                w.DeltaLbl.RemoveFromClassList("ace-stat-delta--down");
                w.DeltaLbl.RemoveFromClassList("ace-stat-delta--eq");
                if (string.Equals(inspected.ShipId, activeShip.ShipId, StringComparison.OrdinalIgnoreCase) || delta == 0)
                {
                    w.DeltaLbl.text = "=";
                    w.DeltaLbl.AddToClassList("ace-stat-delta--eq");
                }
                else if (delta > 0)
                {
                    w.DeltaLbl.text = $"+{delta}";
                    w.DeltaLbl.AddToClassList("ace-stat-delta--up");
                }
                else
                {
                    w.DeltaLbl.text = $"{delta}";
                    w.DeltaLbl.AddToClassList("ace-stat-delta--down");
                }
            }

            if (_specAtkLbl != null) _specAtkLbl.text = $"{previewStats.Attack:0}";
            if (_specDefLbl != null) _specDefLbl.text = $"{previewStats.Defense:0}";
            if (_specHullLbl != null) _specHullLbl.text = $"{previewStats.MaxHullHp:0}";
            if (_specShieldLbl != null) _specShieldLbl.text = $"{previewStats.MaxShieldHp:0}";
            if (_specSpeedLbl != null) _specSpeedLbl.text = $"{previewStats.CruiseSpeed:0} m/s";
            if (_specAgilityLbl != null) _specAgilityLbl.text = $"{inspected.AgilityMult:0.00}× · {previewStats.CritChance * 100f:0}%";

            if (_loadoutSummaryLbl != null)
            {
                var shipSkills = ShipUniqueSkillCatalog.GetSkillsForShip(inspected.ShipId);
                string skillList = "";
                for (int s = 0; s < shipSkills.Count; s++)
                    skillList += (s > 0 ? " · " : "") + $"[SHIFT+{shipSkills[s].KeySlot}] {LocSkillName(shipSkills[s], lang)}";
                _loadoutSummaryLbl.text = LocUniqueSkillsHeader(lang, shipSkills.Count) + skillList;
            }

            RefreshRepairStrip();

            if (_unlockBox != null)
            {
                _unlockBox.style.display = unlocked ? DisplayStyle.None : DisplayStyle.Flex;
                if (!unlocked)
                {
                    bool storyLocked = IsShipStoryLocked(inspected);
                    var entries = BuildResourceRequirements(inspected, _session);
                    int shortCount = CountShortEntries(entries);
                    bool canAfford = !storyLocked && shortCount == 0;

                    _unlockBox.EnableInClassList("ace-unlock-box--ready", canAfford);
                    _unlockBox.EnableInClassList("ace-unlock-box--story", storyLocked);

                    if (_unlockHdrIcon != null)
                    {
                        string hdrIconPath = storyLocked
                            ? IconCommissionLockPath
                            : (canAfford ? IconCommissionForgePath : IconCommissionWarningPath);
                        _unlockHdrIcon.image = Resources.Load<Texture2D>(hdrIconPath);
                    }

                    if (_unlockStatusPillLbl != null)
                    {
                        _unlockStatusPillLbl.EnableInClassList("ace-unlock-status-pill--ok", canAfford);
                        _unlockStatusPillLbl.EnableInClassList("ace-unlock-status-pill--short", !storyLocked && !canAfford);
                        _unlockStatusPillLbl.EnableInClassList("ace-unlock-status-pill--story", storyLocked);
                        _unlockStatusPillLbl.text = storyLocked
                            ? LocUnlockPillStory(lang)
                            : (canAfford ? LocBadgeReady(lang) : LocUnlockPillShort(lang, shortCount));
                    }

                    if (storyLocked)
                    {
                        if (_unlockColsHdr != null) _unlockColsHdr.style.display = DisplayStyle.None;
                        if (_unlockRowsHost != null) _unlockRowsHost.style.display = DisplayStyle.None;
                        if (_unlockCostsLbl != null)
                        {
                            _unlockCostsLbl.style.display = DisplayStyle.Flex;
                            _unlockCostsLbl.text = LocUnlockStoryReq(lang, LocStoryAct(inspected, lang));
                        }
                        if (_unlockHintLbl != null)
                            _unlockHintLbl.text = LocUnlockTipStory(lang);
                    }
                    else
                    {
                        if (_unlockColsHdr != null) _unlockColsHdr.style.display = DisplayStyle.Flex;
                        if (_unlockRowsHost != null) _unlockRowsHost.style.display = DisplayStyle.Flex;
                        if (_unlockCostsLbl != null) _unlockCostsLbl.style.display = DisplayStyle.None;

                        ApplyResourceLedgerRows(_inlineReqRows, entries, lang, isModal: false);

                        if (_unlockHintLbl != null)
                            _unlockHintLbl.text = LocUnlockTipNormal(lang);
                    }

                    if (_unlockOpenModalBtn != null)
                    {
                        string btnLabel = storyLocked
                            ? LocUnlockViewStoryReqs(lang)
                            : (canAfford
                                ? LocUnlockCommissionNow(lang, inspected.Callsign)
                                : LocUnlockOpenCostBreakdown(lang));
                        CosmicUi.SetButtonIconAndText(
                            _unlockOpenModalBtn,
                            storyLocked ? IconCommissionLockPath : IconCommissionForgePath,
                            btnLabel,
                            iconSizePx: 14f,
                            gapPx: 6f);
                    }
                }
            }

            if (IsCommissionModalOpen && string.Equals(_commissionModalShipId, inspected.ShipId, StringComparison.OrdinalIgnoreCase))
            {
                if (unlocked)
                    TryCloseCommissionModal();
                else
                    RefreshCommissionModal();
            }
        }

        private void RefreshRepairStrip()
        {
            if (_repairStrip == null || _session?.Hangar == null) return;
            var lang = GetLang();
            int dmgPct = Mathf.Clamp(_session.Hangar.FlagshipStructuralDamagePercent, 0, 100);
            var (allMet, allSov, damagedCount, includesFlagship) = _session.Hangar.GetFullFleetRepairSummary();
            bool needsAny = dmgPct > 0 || damagedCount > 0;
            _repairStrip.style.display = needsAny ? DisplayStyle.Flex : DisplayStyle.None;
            if (!needsAny) return;

            string repairIcon = Resources.Load<Texture2D>("Textures/UI/SpaceCombat/Icons/icon_space_repair") != null
                ? "Textures/UI/SpaceCombat/Icons/icon_space_repair"
                : "Textures/UI/PlanetaryConquest/Icons/icon_pc_repair";

            if (_repairSummaryLbl != null)
                _repairSummaryLbl.text = LocRepairSummary(lang, 100 - dmgPct, damagedCount);
            if (_repairFlagshipBtn != null)
            {
                if (dmgPct > 0)
                {
                    var (fMet, fSov) = _session.Hangar.GetFlagshipRepairCost();
                    _repairFlagshipBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(_repairFlagshipBtn, repairIcon,
                        LocRepairFlagshipBtn(lang, fMet, fSov), 12f, 4f);
                }
                else
                {
                    _repairFlagshipBtn.style.display = DisplayStyle.None;
                }
            }
            if (_repairFleetBtn != null)
            {
                if (includesFlagship || damagedCount > 0)
                {
                    _repairFleetBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(_repairFleetBtn, repairIcon,
                        LocRepairFleetBtn(lang, allMet, allSov), 12f, 4f);
                }
                else
                {
                    _repairFleetBtn.style.display = DisplayStyle.None;
                }
            }
        }

        private bool IsShipStoryLocked(PlayableShipDefinition def)
        {
            return def != null
                && !string.IsNullOrEmpty(def.RequiredCosmicStoryActId)
                && (_session?.CosmicStory == null || !_session.CosmicStory.IsActCompleted(def.RequiredCosmicStoryActId))
                && !PlayableShipCatalog.IsUnlocked(_session?.Hangar, def.ShipId);
        }

        private static int CountShortEntries(CommissionResourceEntry[] entries)
        {
            int count = 0;
            if (entries == null) return 0;
            for (int i = 0; i < entries.Length; i++)
                if (!entries[i].IsSufficient) count++;
            return count;
        }

        private static void ApplyResourceLedgerRows(ResourceLedgerRowWidgets[] rows, CommissionResourceEntry[] entries, GameLanguage lang, bool isModal)
        {
            if (rows == null || entries == null) return;
            int n = Mathf.Min(rows.Length, entries.Length);
            string rowPrefix = isModal ? "ace-comm-row" : "ace-req-row";
            string ownedPrefix = isModal ? "ace-comm-row-owned" : "ace-req-owned";
            string fillPrefix = isModal ? "ace-comm-prog-fill" : "ace-req-prog-fill";

            for (int i = 0; i < n; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                var e = entries[i];
                bool ok = e.IsSufficient;

                if (row.Icon != null)
                    row.Icon.image = Resources.Load<Texture2D>(e.IconPath);

                if (row.NameLbl != null)
                    row.NameLbl.text = LocResourceName(lang, e.Key, shortForm: !isModal && e.Key == "sob");

                if (row.PriceLbl != null)
                    row.PriceLbl.text = $"{e.Cost:N0}";

                if (row.OwnedLbl != null)
                {
                    row.OwnedLbl.text = $"{e.Owned:N0}";
                    row.OwnedLbl.EnableInClassList(ownedPrefix + "--ok", ok);
                    row.OwnedLbl.EnableInClassList(ownedPrefix + "--short", !ok);
                }

                if (row.Root != null)
                {
                    row.Root.EnableInClassList(rowPrefix + "--ok", ok);
                    row.Root.EnableInClassList(rowPrefix + "--short", !ok);
                }

                if (row.ProgFill != null)
                {
                    row.ProgFill.style.width = Length.Percent(e.Coverage01 * 100f);
                    row.ProgFill.EnableInClassList(fillPrefix + "--ok", ok);
                    row.ProgFill.EnableInClassList(fillPrefix + "--short", !ok);
                }

                if (row.StatusBadgeLbl != null)
                {
                    row.StatusBadgeLbl.text = ok ? "OK" : $"-{e.Missing:N0}";
                    row.StatusBadgeLbl.EnableInClassList("ace-comm-row-badge--ok", ok);
                    row.StatusBadgeLbl.EnableInClassList("ace-comm-row-badge--short", !ok);
                }
            }
        }

        private void RefreshActionButtons(PlayableShipDefinition inspected, PlayableShipDefinition activeShip, bool unlocked)
        {
            var lang = GetLang();
            bool isActive = string.Equals(inspected.ShipId, activeShip.ShipId, StringComparison.OrdinalIgnoreCase);

            if (!unlocked)
            {
                bool storyLocked = IsShipStoryLocked(inspected);
                bool canAfford = !storyLocked && PlayableShipCatalog.CanAffordUnlock(inspected, _session?.ResourceMine, _session?.Inventory);
                if (_secondaryCtaBtn != null) _secondaryCtaBtn.style.display = DisplayStyle.None;
                if (_primaryCtaBtn != null)
                {
                    CosmicUi.SetButtonIconAndText(
                        _primaryCtaBtn,
                        storyLocked ? IconCommissionLockPath : IconCommissionForgePath,
                        storyLocked
                            ? LocPrimaryStoryLocked(lang, inspected.Callsign)
                            : LocPrimaryBuild(lang, inspected.Callsign, inspected.UnlockSovereigns),
                        iconSizePx: 18f,
                        gapPx: 8f);
                    _primaryCtaBtn.EnableInClassList("ace-cta-launch--disabled", !canAfford);
                }
            }
            else if (!isActive)
            {
                if (_secondaryCtaBtn != null)
                {
                    _secondaryCtaBtn.style.display = DisplayStyle.Flex;
                    _secondaryCtaBtn.text = LocSelectAircraft(lang, inspected.Callsign);
                }
                if (_primaryCtaBtn != null)
                {
                    CosmicUi.SetButtonIconAndText(
                        _primaryCtaBtn,
                        CosmicUi.IconUiLaunchShip,
                        LocPrimaryEquipLaunch(lang, inspected.Callsign),
                        iconSizePx: 22f,
                        gapPx: 9f);
                    _primaryCtaBtn.RemoveFromClassList("ace-cta-launch--disabled");
                }
            }
            else
            {
                if (_secondaryCtaBtn != null) _secondaryCtaBtn.style.display = DisplayStyle.None;
                if (_primaryCtaBtn != null)
                {
                    CosmicUi.SetButtonIconAndText(
                        _primaryCtaBtn,
                        CosmicUi.IconUiLaunchShip,
                        LocPrimaryLaunchActive(lang, inspected.Callsign),
                        iconSizePx: 22f,
                        gapPx: 9f);
                    _primaryCtaBtn.RemoveFromClassList("ace-cta-launch--disabled");
                }
            }
        }

        private void RefreshCameraButtons()
        {
            var cur = _stage3D != null ? _stage3D.ActivePreset : AceShipCameraPreset.HeroThreeQuarter;
            foreach (var kv in _camPresetBtns)
                kv.Value.EnableInClassList("ace-cam-btn--active", kv.Key == cur);
            if (_autoSpinBtn != null && _stage3D != null)
            {
                _autoSpinBtn.EnableInClassList("ace-cam-btn--spin-on", _stage3D.AutoSpinEnabled);
                _autoSpinBtn.EnableInClassList("ace-cam-btn--active", false);
            }
        }

        private void HandleSecondaryCtaClicked()
        {
            UIInputBlocker.SwallowPointer();
            if (_session == null) return;
            var lang = GetLang();
            var inspected = PlayableShipCatalog.Get(_inspectedShipId);
            var res = _session.SelectPilotShip(_inspectedShipId);
            _feedbackIsDefaultHint = false;
            SetFeedback(LocSelectFeedback(lang, inspected, res.Ok), isError: !res.Ok);
            if (res.Ok)
            {
                _stage3D?.TriggerIgnitionPulse();
                _onActiveShipChanged?.Invoke(_session.GetActivePilotShip());
                RefreshAll(triggerSweep: false);
            }
        }

        private void HandlePrimaryCtaClicked()
        {
            UIInputBlocker.SwallowPointer();
            if (_session == null) return;

            var lang = GetLang();
            var hangar = _session.Hangar;
            var inspected = PlayableShipCatalog.Get(_inspectedShipId);
            bool unlocked = PlayableShipCatalog.IsUnlocked(hangar, inspected.ShipId);

            if (!unlocked)
            {
                OpenCommissionModal(inspected.ShipId);
                return;
            }

            var active = _session.GetActivePilotShip();
            if (!string.Equals(active.ShipId, inspected.ShipId, StringComparison.OrdinalIgnoreCase))
            {
                var sel = _session.SelectPilotShip(inspected.ShipId);
                if (!sel.Ok)
                {
                    _feedbackIsDefaultHint = false;
                    SetFeedback(LocSelectFeedback(lang, inspected, ok: false), isError: true);
                    return;
                }
                _onActiveShipChanged?.Invoke(_session.GetActivePilotShip());
            }

            _onLaunchSpaceFlight?.Invoke();
        }

        /// <summary>Abre o modal AAA centralizado de Comissionamento exibindo Preço vs. Você Tem de forma organizada.</summary>
        public void OpenCommissionModal(string shipId = null)
        {
            EnsureBuilt();
            if (_commOverlay == null) return;

            string targetId = !string.IsNullOrEmpty(shipId) ? shipId : _inspectedShipId;
            var def = PlayableShipCatalog.TryGetExact(targetId) ?? PlayableShipCatalog.Get(_inspectedShipId);
            if (def == null) return;

            if (_session?.Hangar != null && PlayableShipCatalog.IsUnlocked(_session.Hangar, def.ShipId))
            {
                TryCloseCommissionModal();
                return;
            }

            _commissionModalShipId = def.ShipId;
            RefreshCommissionModal();
            _commOverlay.style.display = DisplayStyle.Flex;
            _commOverlay.BringToFront();
            SfxBus.RaisePanel("hangar_ship_commission", true);
        }

        /// <summary>Fecha o modal AAA de Comissionamento se estiver aberto. Retorna true se consumiu o fechamento.</summary>
        public bool TryCloseCommissionModal()
        {
            if (_commOverlay == null || _commOverlay.style.display != DisplayStyle.Flex)
                return false;

            _commOverlay.style.display = DisplayStyle.None;
            _commissionModalShipId = null;
            SfxBus.RaisePanel("hangar_ship_commission", false);
            return true;
        }

        private void RefreshCommissionModal()
        {
            if (_commModal == null) return;
            var def = PlayableShipCatalog.TryGetExact(_commissionModalShipId) ?? PlayableShipCatalog.Get(_inspectedShipId);
            if (def == null) return;

            var lang = GetLang();
            bool storyLocked = IsShipStoryLocked(def);
            var entries = BuildResourceRequirements(def, _session);
            int shortCount = CountShortEntries(entries);
            bool canAfford = !storyLocked && shortCount == 0;

            _commModal.EnableInClassList("ace-comm-modal--ready", canAfford);
            _commModal.EnableInClassList("ace-comm-modal--insufficient", !storyLocked && !canAfford);
            _commModal.EnableInClassList("ace-comm-modal--story", storyLocked);

            if (_commPortraitFrame != null)
            {
                var accent = new Color(def.AccentR, def.AccentG, def.AccentB, 0.72f);
                _commPortraitFrame.style.borderTopColor = accent;
                _commPortraitFrame.style.borderBottomColor = accent;
                _commPortraitFrame.style.borderLeftColor = accent;
                _commPortraitFrame.style.borderRightColor = accent;
            }

            if (_commPortraitImg != null)
            {
                bool isUnlockedForPortrait = _session?.Hangar != null && PlayableShipCatalog.IsUnlocked(_session.Hangar, def.ShipId);
                if (!isUnlockedForPortrait)
                {
                    _commPortraitImg.image = Resources.Load<Texture2D>(IconCommissionLockPath);
                    _commPortraitImg.scaleMode = ScaleMode.ScaleToFit;
                    _commPortraitImg.style.paddingLeft = 18;
                    _commPortraitImg.style.paddingRight = 18;
                    _commPortraitImg.style.paddingTop = 18;
                    _commPortraitImg.style.paddingBottom = 18;
                }
                else
                {
                    Texture2D portrait = !string.IsNullOrEmpty(def.PortraitResourcePath)
                        ? Resources.Load<Texture2D>(def.PortraitResourcePath)
                        : null;
                    _commPortraitImg.image = portrait != null ? portrait : Resources.Load<Texture2D>(IconCommissionForgePath);
                    _commPortraitImg.style.paddingLeft = 0;
                    _commPortraitImg.style.paddingRight = 0;
                    _commPortraitImg.style.paddingTop = 0;
                    _commPortraitImg.style.paddingBottom = 0;
                }
            }

            if (_commKickerLbl != null)
            {
                _commKickerLbl.EnableInClassList("ace-comm-kicker--ok", canAfford);
                _commKickerLbl.EnableInClassList("ace-comm-kicker--short", !storyLocked && !canAfford);
                _commKickerLbl.EnableInClassList("ace-comm-kicker--story", storyLocked);
                _commKickerLbl.text = storyLocked
                    ? LocCommKickerStory(lang)
                    : (canAfford ? LocCommKickerReady(lang) : LocCommKickerShort(lang));
            }

            if (_commShipNameLbl != null)
                _commShipNameLbl.text = $"{def.Callsign} — {LocShipName(def, lang)}";

            if (_commShipMetaLbl != null)
            {
                var loadout = _session?.GetOrCreateMothershipLoadout();
                var previewStats = PlayableShipCatalog.ApplyHullModifiers(MothershipLoadoutSystem.ComputeStats(loadout), def);
                _commShipMetaLbl.text = $"TIER {def.Tier} · {LocShipRole(def, lang)} · {previewStats.CombatPower:N0} CP";
            }

            if (_commStatusEmblem != null)
            {
                string emblemPath = storyLocked
                    ? IconCommissionLockPath
                    : (canAfford ? IconCommissionForgePath : IconCommissionWarningPath);
                _commStatusEmblem.image = Resources.Load<Texture2D>(emblemPath);
            }

            if (_commBanner != null && _commBannerLbl != null)
            {
                _commBanner.EnableInClassList("ace-comm-banner--ready", canAfford);
                _commBanner.EnableInClassList("ace-comm-banner--short", !storyLocked && !canAfford);
                _commBanner.EnableInClassList("ace-comm-banner--story", storyLocked);

                if (storyLocked)
                    _commBannerLbl.text = LocCommBannerStory(lang, LocStoryAct(def, lang));
                else if (canAfford)
                    _commBannerLbl.text = LocCommBannerReady(lang, def.Callsign);
                else
                    _commBannerLbl.text = LocCommBannerShort(lang, shortCount, entries.Length, def.Callsign);
            }

            if (_commTableHdr != null)
                _commTableHdr.style.display = storyLocked ? DisplayStyle.None : DisplayStyle.Flex;
            if (_commRowsHost != null)
                _commRowsHost.style.display = storyLocked ? DisplayStyle.None : DisplayStyle.Flex;

            if (!storyLocked)
                ApplyResourceLedgerRows(_modalReqRows, entries, lang, isModal: true);

            if (_commTipLbl != null)
                _commTipLbl.text = storyLocked ? LocCommTipStory(lang) : LocCommTipNormal(lang);

            if (_commFleetOrStoryBtn != null)
            {
                bool showStoryBtn = storyLocked && _onOpenCosmicStory != null;
                bool showFleetBtn = !storyLocked && !canAfford && _onOpenFleetBuilder != null;
                _commFleetOrStoryBtn.style.display = (showStoryBtn || showFleetBtn) ? DisplayStyle.Flex : DisplayStyle.None;
                if (showStoryBtn)
                    _commFleetOrStoryBtn.text = LocOpenStoryMode(lang);
                else if (showFleetBtn)
                    _commFleetOrStoryBtn.text = LocOpenOrbitalFleet(lang);
            }

            if (_commCloseBtn != null)
                _commCloseBtn.text = canAfford ? LocCancel(lang) : LocClose(lang);

            if (_commConfirmBtn != null)
            {
                _commConfirmBtn.style.display = canAfford ? DisplayStyle.Flex : DisplayStyle.None;
                if (canAfford)
                {
                    CosmicUi.SetButtonIconAndText(
                        _commConfirmBtn,
                        IconCommissionForgePath,
                        LocConfirmCommission(lang, def.Callsign),
                        iconSizePx: 18f,
                        gapPx: 8f);
                }
            }

            ApplyTypographyAndPreLocalizedMarker(lang);
        }

        private void HandleCommissionModalShortcutClicked()
        {
            UIInputBlocker.SwallowPointer();
            var def = PlayableShipCatalog.TryGetExact(_commissionModalShipId);
            bool storyLocked = IsShipStoryLocked(def);
            TryCloseCommissionModal();
            Hide();
            if (storyLocked)
                _onOpenCosmicStory?.Invoke();
            else
                _onOpenFleetBuilder?.Invoke();
        }

        /// <summary>Executa a compra/comissionamento da nave atualmente aberta no modal de Comissionamento.</summary>
        public PlayableShipActionResult ConfirmCommissionFromModal()
        {
            UIInputBlocker.SwallowPointer();
            var lang = GetLang();
            if (_session == null || string.IsNullOrEmpty(_commissionModalShipId))
                return new PlayableShipActionResult { Ok = false, Message = LocNoShipSelected(lang) };

            var def = PlayableShipCatalog.TryGetExact(_commissionModalShipId);
            bool storyLocked = IsShipStoryLocked(def);
            var res = _session.UnlockPilotShip(_commissionModalShipId, autoSelect: true);
            _feedbackIsDefaultHint = false;
            SetFeedback(LocUnlockFeedback(lang, def, res.Ok, storyLocked), isError: !res.Ok);
            if (res.Ok)
            {
                TryCloseCommissionModal();
                _stage3D?.TriggerIgnitionPulse();
                _onActiveShipChanged?.Invoke(_session.GetActivePilotShip());
                RefreshAll(triggerSweep: false);
            }
            else
            {
                RefreshCommissionModal();
            }
            return res;
        }

        private void SetFeedback(string message, bool isError)
        {
            if (_feedbackLbl == null) return;
            _feedbackLbl.text = message ?? "";
            _feedbackLbl.EnableInClassList("ace-feedback-lbl--err", isError);
            _feedbackPill?.EnableInClassList("ace-feedback-pill--err", isError);
        }

        private static string ResolveModuleName(string itemId, string fallback)
        {
            if (string.IsNullOrEmpty(itemId)) return fallback;
            var def = ItemCatalog.Get(itemId);
            return def != null ? def.Name : fallback;
        }

        private static bool MatchesFilter(PlayableShipDefinition def, ShipClassFilter filter)
        {
            if (def == null) return false;
            switch (filter)
            {
                case ShipClassFilter.AnuArmada: return def.Faction == ShipFaction.AnuAlliance;
                case ShipClassFilter.ArchonArmada: return def.Faction == ShipFaction.ArchonArmada;
                case ShipClassFilter.LightFighter: return def.ShipClass == PlayableShipClass.LightFighter;
                case ShipClassFilter.CosmicFlagship: return def.ShipClass == PlayableShipClass.CosmicFlagship || def.ShipClass == PlayableShipClass.PlanetaryCapital;
                case ShipClassFilter.Interceptor: return def.ShipClass == PlayableShipClass.Interceptor || def.ShipClass == PlayableShipClass.LightFighter;
                case ShipClassFilter.HeavyBomber: return def.ShipClass == PlayableShipClass.HeavyBomber || def.ShipClass == PlayableShipClass.Battlecruiser || def.ShipClass == PlayableShipClass.SiegeDreadnought || def.ShipClass == PlayableShipClass.PlanetaryCapital;
                case ShipClassFilter.RailArtillery: return def.ShipClass == PlayableShipClass.RailArtillery || def.ShipClass == PlayableShipClass.MissileCruiser || def.ShipClass == PlayableShipClass.SupportFrigate;
                default: return true;
            }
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
                _standaloneDocGo = new GameObject("HangarShipSelect_UIDoc");
                if (gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(_standaloneDocGo, gameObject.scene);
                _standaloneDocGo.SetActive(false);
                _standaloneDoc = _standaloneDocGo.AddComponent<UIDocument>();
                var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
                if (sharedPs != null)
                {
                    _standalonePs = Instantiate(sharedPs);
                }
                else
                {
                    Debug.LogWarning("[HangarShipSelectModalView] Resources/UI/RuntimePanelSettings not found; creating fallback PanelSettings.");
                    _standalonePs = ScriptableObject.CreateInstance<PanelSettings>();
                }
                if (_standalonePs != null)
                {
                    if (_standalonePs.themeStyleSheet == null)
                    {
                        var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                        if (defTheme != null) _standalonePs.themeStyleSheet = defTheme;
                    }
                    _standalonePs.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    _standalonePs.referenceResolution = new Vector2Int(1920, 1080);
                    _standalonePs.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    _standalonePs.match = 0.5f;
                    _standalonePs.sortingOrder = 320;
                    _standaloneDoc.panelSettings = _standalonePs;
                }
                _standaloneDocGo.SetActive(true);
            }

            var root = _standaloneDoc != null ? _standaloneDoc.rootVisualElement : null;
            if (root != null)
            {
                root.pickingMode = PickingMode.Ignore;
                root.style.position = Position.Absolute;
                root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;
                UIInputBlocker.RegisterPanelRoot(root);
            }
            return root;
        }

        private void OnEnable()
        {
            GameSettingsManager.OnSettingsChanged -= HandleLanguageSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleLanguageSettingsChanged;
        }

        private void OnDisable()
        {
            GameSettingsManager.OnSettingsChanged -= HandleLanguageSettingsChanged;
        }

        private void HandleLanguageSettingsChanged()
        {
            if (!_built || !IsOpen) return;
            RefreshAll(triggerSweep: false);
            if (IsCommissionModalOpen)
                RefreshCommissionModal();
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= HandleLanguageSettingsChanged;
            Hide();
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_standaloneDoc != null && _standaloneDoc.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneDoc.rootVisualElement);
            if (_standaloneDocGo != null)
            {
                if (Application.isPlaying) Destroy(_standaloneDocGo);
                else DestroyImmediate(_standaloneDocGo);
                _standaloneDocGo = null;
                _standaloneDoc = null;
            }
            if (_standalonePs != null)
            {
                if (Application.isPlaying) Destroy(_standalonePs);
                else DestroyImmediate(_standalonePs);
                _standalonePs = null;
            }
            _built = false;
        }

        // ==================== 7-LANGUAGE LOCALIZATION (BR / PT / EN / FR / AL / CH / AR) ====================

        private static GameLanguage GetLang()
        {
            return GameSettingsManager.CurrentLanguage;
        }

        private static string L7(GameLanguage lang, string br, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        private void ApplyTypographyAndPreLocalizedMarker(GameLanguage lang)
        {
            if (_backdrop == null) return;
            bool needsFallback = lang == GameLanguage.CH || lang == GameLanguage.AR;
            bool isArabic = lang == GameLanguage.AR;
            bool langChanged = _lastAppliedTypographyLang != lang;
            Font fallbackFont = needsFallback ? GetOrCreateOsFallbackFont(lang) : null;

            _backdrop.Query<Button>().ForEach(btn =>
            {
                if (btn == null) return;
                btn.userData = PreLocalizedText.Marker;
                if (needsFallback || langChanged)
                    ApplyFontToElement(btn, needsFallback, isArabic, fallbackFont);
            });

            _backdrop.Query<Label>().ForEach(lbl =>
            {
                if (lbl == null) return;
                lbl.userData = PreLocalizedText.Marker;
                if (needsFallback || langChanged)
                    ApplyFontToElement(lbl, needsFallback, isArabic, fallbackFont);
            });

            _lastAppliedTypographyLang = lang;
        }

        private static void ApplyFontToElement(VisualElement el, bool needsFallback, bool isArabic, Font fallbackFont)
        {
            if (needsFallback)
            {
                if (fallbackFont != null)
                {
                    el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(fallbackFont));
                    el.style.unityFont = new StyleFont(fallbackFont);
                }
                else
                {
                    el.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                    el.style.unityFont = new StyleFont(StyleKeyword.Null);
                }
                el.style.letterSpacing = isArabic ? 0f : 0.4f;
            }
            else
            {
                el.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                el.style.unityFont = new StyleFont(StyleKeyword.Null);
                el.style.letterSpacing = new StyleLength(StyleKeyword.Null);
            }
        }

        private static Font GetOrCreateOsFallbackFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkFont;
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
                return _cachedArabicFont;
            }
            return null;
        }

        private static Font TryCreateOsFont(string[] candidates)
        {
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(candidates, 16);
                if (font != null) return font;
            }
            catch
            {
                // Headless / no system font available: StyleKeyword.Null falls back cleanly.
            }
            return null;
        }

        private static string LocDefaultHint(GameLanguage lang) => L7(lang,
            "Arraste sobre a nave para girar em 360° · Scroll para Zoom · [1–4] Câmeras · [W/S] Trocar Nave.",
            "Arraste sobre a nave para rodar em 360° · Scroll para Zoom · [1–4] Câmaras · [W/S] Trocar Nave.",
            "Drag over the aircraft to orbit 360° · Scroll to Zoom · [1–4] Cameras · [W/S] Switch Aircraft.",
            "Faites glisser pour orbiter à 360° · Molette pour Zoom · [1–4] Caméras · [W/S] Changer.",
            "Ziehen für 360°-Drehung · Scrollen für Zoom · [1–4] Kameras · [W/S] Schiff wechseln.",
            "拖动战机 360° 旋转 · 滚轮缩放 · [1–4] 视角 · [W/S] 切换战机。",
            "اسحب فوق المركبة للدوران 360° · مرر للتكبير · [1–4] الكاميرات · [W/S] لتبديل المركبة.");

        private static string LocLockedBayKicker(GameLanguage lang) => L7(lang,
            "SIGILO DA ARMADA · ACESSO RESTRITO",
            "SIGILO DA ARMADA · ACESSO RESTRITO",
            "ARMADA CLASSIFIED · RESTRICTED",
            "CLASSÉ ARMADA · ACCÈS RESTREINT",
            "ARMADA GEHEIM · ZUGANG GESPERRT",
            "舰队机密 · 访问受限",
            "سري للأسطول · وصول مقيد");

        private static string LocLockedBayDefaultTitle(GameLanguage lang) => L7(lang,
            "NAVE BLOQUEADA",
            "NAVE BLOQUEADA",
            "LOCKED SHIP",
            "VAISSEAU VERROUILLÉ",
            "GESPERRTES SCHIFF",
            "战机未解锁",
            "مركبة مقفلة");

        private static string LocLockedTag(GameLanguage lang) => L7(lang,
            "BLOQUEADA", "BLOQUEADA", "LOCKED", "VERROUILLÉ", "GESPERRT", "未解锁", "مقفلة");

        private static string LocLockedBayDefaultDesc(GameLanguage lang) => L7(lang,
            "Desbloqueie esta aeronave para visualizar o chassi 3D.",
            "Desbloqueie esta aeronave para visualizar o chassi 3D.",
            "Unlock this aircraft to reveal its 3D chassis.",
            "Débloquez cet appareil pour révéler son châssis 3D.",
            "Schalte dieses Schiff frei, um das 3D-Chassis zu sehen.",
            "解锁该战机即可查看其 3D 机身。",
            "افتح هذه المركبة لعرض هيكلها ثلاثي الأبعاد.");

        private static string LocLockedBayStoryDesc(GameLanguage lang, string actLabel) => L7(lang,
            $"Complete {actLabel} no Modo História Cósmico para revelar este chassi 3D.",
            $"Conclua {actLabel} no Modo História Cósmico para revelar este chassi 3D.",
            $"Complete {actLabel} in Cosmic Story Mode to reveal this 3D chassis.",
            $"Terminez {actLabel} dans le Mode Histoire Cosmique pour révéler ce châssis 3D.",
            $"Schließe {actLabel} im Kosmischen Story-Modus ab, um dieses 3D-Chassis zu enthüllen.",
            $"在宇宙剧情模式中完成 {actLabel} 即可解锁并查看此 3D 机身。",
            $"أكمل {actLabel} في طور القصة الكونية لكشف هذا الهيكل ثلاثي الأبعاد.");

        private static string LocLockedBayCommissionDesc(GameLanguage lang) => L7(lang,
            "Comissione esta aeronave no Hangar para liberar e visualizar o chassi 3D.",
            "Comissione esta aeronave no Hangar para libertar e visualizar o chassi 3D.",
            "Commission this aircraft in the Hangar to unlock and view its 3D chassis.",
            "Mettez cet appareil en service dans le Hangar pour voir son châssis 3D.",
            "Indienststellung im Hangar schaltet das 3D-Chassis frei.",
            "在机库中列装该战机即可解锁并查看其 3D 机身。",
            "اعتمد هذه المركبة في الحظيرة لفتح هيكلها ثلاثي الأبعاد وعرضه.");

        private static string LocTopKicker(GameLanguage lang) => L7(lang,
            "HANGAR ESPACIAL 360° // TERMINAL DE AERONAVES",
            "HANGAR ESPACIAL 360° // TERMINAL DE AERONAVES",
            "360° SPACE HANGAR // AIRCRAFT TERMINAL",
            "HANGAR SPATIAL 360° // TERMINAL D'APPAREILS",
            "360°-RAUMHANGAR // SCHIFFSTERMINAL",
            "360° 太空机库 // 战机终端",
            "حظيرة الفضاء 360° // محطة المركبات");

        private static string LocTopTitle(GameLanguage lang) => L7(lang,
            "SELEÇÃO DE NAVE",
            "SELEÇÃO DE NAVE",
            "STARFIGHTER BAY",
            "SÉLECTION DE VAISSEAU",
            "SCHIFFSAUSWAHL",
            "战机选择",
            "اختيار المركبة");

        private static string LocActivePill(GameLanguage lang, string callsign) => L7(lang,
            $"ATIVA: {callsign}",
            $"ATIVA: {callsign}",
            $"ACTIVE: {callsign}",
            $"ACTIF : {callsign}",
            $"AKTIV: {callsign}",
            $"当前: {callsign}",
            $"النشطة: {callsign}");

        private static string LocResShort(GameLanguage lang, string key)
        {
            switch (key)
            {
                case "metals": return L7(lang, "MET", "MET", "MET", "MÉT", "MET", "金属", "معدن");
                case "minerals": return L7(lang, "MIN", "MIN", "MIN", "MIN", "MIN", "矿物", "معادن");
                case "fleet": return L7(lang, "FROTA", "FROTA", "FLEET", "FLOTTE", "FLOTTE", "舰队", "أسطول");
                default: return "SOB";
            }
        }

        private static string LocNavModules(GameLanguage lang) => L7(lang, "MÓDULOS", "MÓDULOS", "MODULES", "MODULES", "MODULE", "模块", "وحدات");
        private static string LocNavForge(GameLanguage lang) => L7(lang, "FORJA", "FORJA", "FORGE", "FORGE", "SCHMIEDE", "锻造", "الحدادة");
        private static string LocNavFleet(GameLanguage lang) => L7(lang, "FROTA", "FROTA", "FLEET", "FLOTTE", "FLOTTE", "舰队", "الأسطول");
        private static string LocNavStory(GameLanguage lang) => L7(lang, "✦ HISTÓRIA", "✦ HISTÓRIA", "✦ STORY", "✦ HISTOIRE", "✦ STORY", "✦ 剧情", "✦ القصة");
        private static string LocNavBack(GameLanguage lang) => L7(lang, "✕ VOLTAR [ESC]", "✕ VOLTAR [ESC]", "✕ BACK [ESC]", "✕ RETOUR [ESC]", "✕ ZURÜCK [ESC]", "✕ 返回 [ESC]", "✕ رجوع [ESC]");

        private static string LocRosterTitle(GameLanguage lang, int total) => L7(lang,
            $"HANGAR · ARMADA 3D ({total} NAVES)",
            $"HANGAR · ARMADA 3D ({total} NAVES)",
            $"HANGAR · 3D ARMADA ({total} SHIPS)",
            $"HANGAR · ARMADA 3D ({total} VAISSEAUX)",
            $"HANGAR · 3D-ARMADA ({total} SCHIFFE)",
            $"机库 · 3D 舰队 ({total} 艘战机)",
            $"الحظيرة · الأسطول ثلاثي الأبعاد ({total})");

        private static string LocFilterLabel(GameLanguage lang, ShipClassFilter f)
        {
            switch (f)
            {
                case ShipClassFilter.All: return L7(lang, "TODAS", "TODAS", "ALL", "TOUTES", "ALLE", "全部", "الكل");
                case ShipClassFilter.AnuArmada: return "ANU";
                case ShipClassFilter.ArchonArmada: return L7(lang, "ARCONTE", "ARCONTE", "ARCHON", "ARCHON", "ARCHON", "执政官", "الأركون");
                case ShipClassFilter.Interceptor: return L7(lang, "CAÇA", "CAÇA", "FIGHTER", "CHASS.", "JÄGER", "战机", "مقاتلة");
                case ShipClassFilter.HeavyBomber: return L7(lang, "PESADA", "PESADA", "HEAVY", "LOURD", "SCHWER", "重型", "ثقيلة");
                case ShipClassFilter.RailArtillery: return L7(lang, "RAIL/MÍSS.", "RAIL/MÍSS.", "ARTY", "ARTILL.", "ARTILL.", "炮舰", "مدفعية");
                default: return "ALL";
            }
        }

        private static string LocBadgeActive(GameLanguage lang) => L7(lang, "✦ ATIVA", "✦ ATIVA", "✦ ACTIVE", "✦ ACTIF", "✦ AKTIV", "✦ 当前", "✦ نشطة");
        private static string LocBadgeReady(GameLanguage lang) => L7(lang, "PRONTA", "PRONTA", "READY", "PRÊT", "BEREIT", "就绪", "جاهزة");
        private static string LocBadgeLocked(GameLanguage lang) => L7(lang, "BLOQ.", "BLOQ.", "LOCK", "VERR.", "GESP.", "未解锁", "مقفل");

        private static string LocRarityTag(GameLanguage lang, EquipmentRarityTier rarity)
        {
            switch (rarity)
            {
                case EquipmentRarityTier.Unique: return L7(lang, "ÚNICA", "ÚNICA", "UNIQUE", "UNIQUE", "EINZIGARTIG", "独特", "فريدة");
                case EquipmentRarityTier.UltraLegendary: return L7(lang, "ULTRA LENDÁRIA", "ULTRA LENDÁRIA", "ULTRA LEGENDARY", "ULTRA LÉGENDAIRE", "ULTRA-LEGENDÄR", "超传说", "أسطورية فائقة");
                case EquipmentRarityTier.Legendary: return L7(lang, "LENDÁRIA", "LENDÁRIA", "LEGENDARY", "LÉGENDAIRE", "LEGENDÄR", "传说", "أسطورية");
                case EquipmentRarityTier.Epic: return L7(lang, "ÉPICA", "ÉPICA", "EPIC", "ÉPIQUE", "EPISCH", "史诗", "ملحمية");
                case EquipmentRarityTier.Rare: return L7(lang, "RARA", "RARA", "RARE", "RARE", "SELTEN", "稀有", "نادرة");
                default: return L7(lang, "PADRÃO", "PADRÃO", "STANDARD", "STANDARD", "STANDARD", "标准", "قياسية");
            }
        }

        private static string LocCpKicker(GameLanguage lang) => L7(lang, "PODER CP", "PODER CP", "COMBAT PWR", "PUISS. CP", "KAMPFKRAFT", "战力 CP", "قوة القتال");

        private static string LocStatName(GameLanguage lang, int index)
        {
            switch (index)
            {
                case 0: return L7(lang, "VELOCIDADE", "VELOCIDADE", "SPEED", "VITESSE", "TEMPO", "速度", "السرعة");
                case 1: return L7(lang, "MOBILIDADE", "MOBILIDADE", "MOBILITY", "MOBILITÉ", "WENDIGKEIT", "机动", "المناورة");
                case 2: return L7(lang, "PODER DE FOGO", "PODER DE FOGO", "FIREPOWER", "PUISS. DE FEU", "FEUERKRAFT", "火力", "القوة النارية");
                case 3: return L7(lang, "BLINDAGEM", "BLINDAGEM", "ARMOR", "BLINDAGE", "PANZERUNG", "装甲", "الدرع");
                case 4: return L7(lang, "ESCUDO", "ESCUDO", "SHIELDING", "BOUCLIER", "SCHILD", "护盾", "الحاجز");
                default: return L7(lang, "DOBRA QUÂNTICA", "DOBRA QUÂNTICA", "QUANTUM WARP", "SAUT QUANTIQUE", "QUANTENSPRUNG", "量子跃迁", "القفز الكمي");
            }
        }

        private static string LocSpecKey(GameLanguage lang, int index)
        {
            switch (index)
            {
                case 0: return L7(lang, "ATAQUE", "ATAQUE", "ATTACK", "ATTAQUE", "ANGRIFF", "攻击", "الهجوم");
                case 1: return L7(lang, "DEFESA", "DEFESA", "DEFENSE", "DÉFENSE", "ABWEHR", "防御", "الدفاع");
                case 2: return L7(lang, "CASCO HP", "CASCO HP", "HULL HP", "COQUE PV", "RUMPF HP", "船体 HP", "الهيكل HP");
                case 3: return L7(lang, "ESCUDO", "ESCUDO", "SHIELD", "BOUCLIER", "SCHILD", "护盾", "الدرع");
                case 4: return L7(lang, "CRUZEIRO", "CRUZEIRO", "CRUISE", "CROISIÈRE", "REISE", "巡航", "السرعة");
                default: return L7(lang, "AGIL. / CRÍT.", "AGIL. / CRÍT.", "AGIL. / CRIT", "AGIL. / CRIT.", "AGIL. / KRIT.", "敏捷 / 暴击", "خفة / حرج");
            }
        }

        private static string LocLoadoutHeader(GameLanguage lang) => L7(lang,
            "MÓDULOS & HABILIDADES DA NAVE",
            "MÓDULOS & HABILIDADES DA NAVE",
            "SHIP MODULES & SKILLS",
            "MODULES & COMPÉTENCES DU VAISSEAU",
            "SCHIFFSMODULE & FÄHIGKEITEN",
            "战机模块与专属技能",
            "وحدات ومهارات المركبة");

        private static string LocUniqueSkillsHeader(GameLanguage lang, int count) => L7(lang,
            $"{count} HABILIDADES ÚNICAS:\n",
            $"{count} HABILIDADES ÚNICAS:\n",
            $"{count} UNIQUE SKILLS:\n",
            $"{count} COMPÉTENCES UNIQUES :\n",
            $"{count} EINZIGARTIGE FÄHIGKEITEN:\n",
            $"{count} 项专属技能：\n",
            $"{count} مهارات فريدة:\n");

        private static string LocUnlockTitle(GameLanguage lang) => L7(lang,
            "COMISSIONAR NO HANGAR",
            "COMISSIONAR NO HANGAR",
            "HANGAR COMMISSIONING",
            "MISE EN SERVICE AU HANGAR",
            "INDIENSTSTELLUNG IM HANGAR",
            "机库列装",
            "الاعتماد في الحظيرة");

        private static string LocColResource(GameLanguage lang) => L7(lang, "RECURSO", "RECURSO", "RESOURCE", "RESSOURCE", "RESSOURCE", "资源", "المورد");
        private static string LocColPrice(GameLanguage lang) => L7(lang, "PREÇO", "PREÇO", "PRICE", "PRIX", "PREIS", "价格", "السعر");
        private static string LocColOwned(GameLanguage lang) => L7(lang, "VOCÊ TEM", "TEM", "YOU HAVE", "VOUS AVEZ", "VORHANDEN", "拥有", "لديك");
        private static string LocColStatus(GameLanguage lang) => L7(lang, "SALDO", "SALDO", "STATUS", "STATUT", "STATUS", "状态", "الحالة");

        private static string LocUnlockPillStory(GameLanguage lang) => L7(lang, "HISTÓRIA", "HISTÓRIA", "STORY", "HISTOIRE", "STORY", "剧情", "القصة");
        private static string LocUnlockPillShort(GameLanguage lang, int n) => L7(lang,
            $"FALTAM {n}", $"FALTAM {n}", $"{n} SHORT", $"MANQUE {n}", $"FEHLT {n}", $"缺少 {n}", $"نقص {n}");

        private static string LocUnlockStoryReq(GameLanguage lang, string actLabel) => L7(lang,
            $"Modo História Cósmico: Complete {actLabel}",
            $"Modo História Cósmico: Conclua {actLabel}",
            $"Cosmic Story Mode: Complete {actLabel}",
            $"Mode Histoire Cosmique : Terminez {actLabel}",
            $"Kosmischer Story-Modus: Schließe {actLabel} ab",
            $"宇宙剧情模式：完成 {actLabel}",
            $"طور القصة الكونية: أكمل {actLabel}");

        private static string LocUnlockTipStory(GameLanguage lang) => L7(lang,
            "Conclua este ato no Modo História Cósmico para liberar a nave no Hangar.",
            "Conclua este ato no Modo História Cósmico para libertar a nave no Hangar.",
            "Complete this Cosmic Story Mode act to unlock this vessel in the Hangar.",
            "Terminez cet acte du Mode Histoire Cosmique pour débloquer ce vaisseau.",
            "Schließe diesen Akt im Kosmischen Story-Modus ab, um das Schiff freizuschalten.",
            "完成宇宙剧情模式的该章节即可在机库解锁此战机。",
            "أكمل هذا الفصل في طور القصة الكونية لفتح هذه المركبة في الحظيرة.");

        private static string LocUnlockTipNormal(GameLanguage lang) => L7(lang,
            "Dica: construir a nave equivalente na Frota Orbital também libera este chassi automaticamente.",
            "Dica: construir a nave equivalente na Frota Orbital também liberta este chassi automaticamente.",
            "Tip: building the matching vessel in the Orbital Fleet also unlocks this chassis automatically.",
            "Astuce : construire le vaisseau équivalent dans la Flotte Orbitale débloque aussi ce châssis.",
            "Tipp: Der Bau des passenden Schiffs in der Orbitalflotte schaltet dieses Chassis ebenfalls frei.",
            "提示：在轨道舰队中建造对应舰船也会自动解锁此机身。",
            "تلميح: بناء المركبة المماثلة في الأسطول المداري يفتح هذا الهيكل تلقائياً أيضاً.");

        private static string LocUnlockOpenModalDefault(GameLanguage lang) => L7(lang,
            "ABRIR MODAL DE COMISSIONAMENTO",
            "ABRIR MODAL DE COMISSIONAMENTO",
            "OPEN COMMISSIONING MODAL",
            "OUVRIR LA MISE EN SERVICE",
            "INDIENSTSTELLUNG ÖFFNEN",
            "打开列装窗口",
            "فتح نافذة الاعتماد");

        private static string LocUnlockViewStoryReqs(GameLanguage lang) => L7(lang,
            "VER REQUISITOS DA HISTÓRIA",
            "VER REQUISITOS DA HISTÓRIA",
            "VIEW STORY REQUIREMENTS",
            "VOIR LES REQUIS D'HISTOIRE",
            "STORY-ANFORDERUNGEN",
            "查看剧情要求",
            "عرض متطلبات القصة");

        private static string LocUnlockCommissionNow(GameLanguage lang, string callsign) => L7(lang,
            $"COMISSIONAR {callsign} AGORA",
            $"COMISSIONAR {callsign} AGORA",
            $"COMMISSION {callsign} NOW",
            $"METTRE EN SERVICE {callsign}",
            $"{callsign} JETZT INDIENSTST.",
            $"立即列装 {callsign}",
            $"اعتماد {callsign} الآن");

        private static string LocUnlockOpenCostBreakdown(GameLanguage lang) => L7(lang,
            "ABRIR MODAL DE CUSTOS",
            "ABRIR MODAL DE CUSTOS",
            "OPEN COST BREAKDOWN",
            "VOIR LE DÉTAIL DES COÛTS",
            "KOSTENÜBERSICHT ÖFFNEN",
            "查看费用明细",
            "عرض تفاصيل التكلفة");

        private static string LocRepairSummary(GameLanguage lang, int hpPct, int damagedCount) => L7(lang,
            $"Nave-Mãe: {hpPct}% · Naves danificadas: {damagedCount}",
            $"Nave-Mãe: {hpPct}% · Naves danificadas: {damagedCount}",
            $"MotherShip: {hpPct}% · Damaged ships: {damagedCount}",
            $"Vaisseau-Mère : {hpPct}% · Endommagés : {damagedCount}",
            $"Mutterschiff: {hpPct}% · Beschädigt: {damagedCount}",
            $"母舰：{hpPct}% · 受损舰船：{damagedCount}",
            $"السفينة الأم: {hpPct}% · المتضررة: {damagedCount}");

        private static string LocRepairFlagshipBtn(GameLanguage lang, int metals, int sob) => L7(lang,
            $"REPARAR NM ({metals}M+{sob:N0})",
            $"REPARAR NM ({metals}M+{sob:N0})",
            $"REPAIR MS ({metals}M+{sob:N0})",
            $"RÉP. VM ({metals}M+{sob:N0})",
            $"MS REPARIEREN ({metals}M+{sob:N0})",
            $"修复母舰 ({metals}金属+{sob:N0})",
            $"إصلاح الأم ({metals}+{sob:N0})");

        private static string LocRepairFleetBtn(GameLanguage lang, int metals, int sob) => L7(lang,
            $"REPARAR FROTA ({metals}M+{sob:N0})",
            $"REPARAR FROTA ({metals}M+{sob:N0})",
            $"REPAIR FLEET ({metals}M+{sob:N0})",
            $"RÉP. FLOTTE ({metals}M+{sob:N0})",
            $"FLOTTE REPAR. ({metals}M+{sob:N0})",
            $"修复舰队 ({metals}金属+{sob:N0})",
            $"إصلاح الأسطول ({metals}+{sob:N0})");

        private static string LocRepairFeedback(GameLanguage lang, bool isFleet, bool ok, string rawMessage)
        {
            if (ok)
            {
                return isFleet
                    ? L7(lang,
                        "Frota inteira reparada com sucesso no Hangar!",
                        "Frota inteira reparada com sucesso no Hangar!",
                        "Entire fleet repaired successfully in the Hangar!",
                        "Toute la flotte a été réparée dans le Hangar !",
                        "Gesamte Flotte erfolgreich im Hangar repariert!",
                        "整个舰队已在机库修复完成！",
                        "تم إصلاح الأسطول بالكامل بنجاح في الحظيرة!")
                    : L7(lang,
                        "Dano estrutural da Nave-Mãe reparado com sucesso!",
                        "Dano estrutural da Nave-Mãe reparado com sucesso!",
                        "MotherShip structural damage repaired successfully!",
                        "Dégâts structurels du Vaisseau-Mère réparés !",
                        "Strukturschäden des Mutterschiffs repariert!",
                        "母舰结构损伤已修复完成！",
                        "تم إصلاح أضرار هيكل السفينة الأم بنجاح!");
            }
            if (lang == GameLanguage.BR || lang == GameLanguage.PT)
                return string.IsNullOrEmpty(rawMessage)
                    ? (isFleet ? "Não foi possível reparar a frota." : "Não foi possível reparar a Nave-Mãe.")
                    : rawMessage;
            return isFleet
                ? L7(lang,
                    "Não foi possível reparar a frota. Verifique os recursos.",
                    "Não foi possível reparar a frota. Verifique os recursos.",
                    "Could not repair fleet. Check available resources.",
                    "Impossible de réparer la flotte. Vérifiez vos ressources.",
                    "Flotte konnte nicht repariert werden. Ressourcen prüfen.",
                    "无法修复舰队，请检查可用资源。",
                    "تعذر إصلاح الأسطول. تحقق من الموارد المتاحة.")
                : L7(lang,
                    "Não foi possível reparar a Nave-Mãe. Verifique os recursos.",
                    "Não foi possível reparar a Nave-Mãe. Verifique os recursos.",
                    "Could not repair MotherShip. Check available resources.",
                    "Impossible de réparer le Vaisseau-Mère. Vérifiez vos ressources.",
                    "Mutterschiff konnte nicht repariert werden. Ressourcen prüfen.",
                    "无法修复母舰，请检查可用资源。",
                    "تعذر إصلاح السفينة الأم. تحقق من الموارد المتاحة.");
        }

        private static string LocResourceName(GameLanguage lang, string key, bool shortForm)
        {
            switch (key)
            {
                case "sob":
                    return shortForm
                        ? L7(lang, "Soberanos", "Soberanos", "Sovereigns", "Souverains", "Souveräne", "主权币", "عملات")
                        : L7(lang, "Soberanos (SOB)", "Soberanos (SOB)", "Sovereigns (SOB)", "Souverains (SOB)", "Souveräne (SOB)", "主权币 (SOB)", "عملات سيادية (SOB)");
                case "metals":
                    return L7(lang, "Metais", "Metais", "Metals", "Métaux", "Metalle", "金属", "المعادن");
                case "minerals":
                    return L7(lang, "Minerais", "Minerais", "Minerals", "Minéraux", "Minerale", "矿物", "الخامات");
                default:
                    return key;
            }
        }

        private static string LocCommKickerDefault(GameLanguage lang) => L7(lang,
            "COMISSIONAMENTO DE NAVE NO HANGAR",
            "COMISSIONAMENTO DE NAVE NO HANGAR",
            "HANGAR VESSEL COMMISSIONING",
            "MISE EN SERVICE AU HANGAR",
            "SCHIFFS-INDIENSTSTELLUNG",
            "机库战机列装",
            "اعتماد المركبة في الحظيرة");

        private static string LocCommKickerStory(GameLanguage lang) => L7(lang,
            "COMISSIONAMENTO BLOQUEADO POR HISTÓRIA",
            "COMISSIONAMENTO BLOQUEADO POR HISTÓRIA",
            "STORY-LOCKED COMMISSIONING",
            "VERROUILLÉ PAR L'HISTOIRE",
            "DURCH STORY GESPERRT",
            "剧情未解锁列装",
            "الاعتماد مقفل بالقصة");

        private static string LocCommKickerReady(GameLanguage lang) => L7(lang,
            "PRONTO PARA COMISSIONAR NO HANGAR",
            "PRONTO PARA COMISSIONAR NO HANGAR",
            "READY FOR HANGAR COMMISSIONING",
            "PRÊT POUR MISE EN SERVICE",
            "BEREIT ZUR INDIENSTSTELLUNG",
            "可立即在机库列装",
            "جاهز للاعتماد في الحظيرة");

        private static string LocCommKickerShort(GameLanguage lang) => L7(lang,
            "RECURSOS INSUFICIENTES PARA COMISSIONAR",
            "RECURSOS INSUFICIENTES PARA COMISSIONAR",
            "INSUFFICIENT RESOURCES TO COMMISSION",
            "RESSOURCES INSUFFISANTES",
            "UNZUREICHENDE RESSOURCEN",
            "列装资源不足",
            "الموارد غير كافية للاعتماد");

        private static string LocCommBannerStory(GameLanguage lang, string actLabel) => L7(lang,
            $"Requisito de Campanha: conclua {actLabel} no Modo História Cósmico.",
            $"Requisito de Campanha: conclua {actLabel} no Modo História Cósmico.",
            $"Campaign Requirement: complete {actLabel} in Cosmic Story Mode.",
            $"Condition de Campagne : terminez {actLabel} dans le Mode Histoire Cosmique.",
            $"Kampagnenziel: Schließe {actLabel} im Kosmischen Story-Modus ab.",
            $"战役要求：在宇宙剧情模式中完成 {actLabel}。",
            $"شرط الحملة: أكمل {actLabel} في طور القصة الكونية.");

        private static string LocCommBannerReady(GameLanguage lang, string callsign) => L7(lang,
            $"Todos os recursos estão disponíveis! Confirme para comissionar e equipar {callsign} imediatamente no Hangar.",
            $"Todos os recursos estão disponíveis! Confirme para comissionar e equipar {callsign} imediatamente no Hangar.",
            $"All required resources are available! Confirm to commission and equip {callsign} immediately in the Hangar.",
            $"Toutes les ressources sont disponibles ! Confirmez pour mettre en service et équiper {callsign}.",
            $"Alle Ressourcen vorhanden! Bestätige, um {callsign} sofort in Dienst zu stellen und auszurüsten.",
            $"所需资源已齐备！确认即可立即列装并装备 {callsign}。",
            $"جميع الموارد متوفرة! أكّد لاعتماد {callsign} وتجهيزها فوراً في الحظيرة.");

        private static string LocCommBannerShort(GameLanguage lang, int shortCount, int total, string callsign) => L7(lang,
            $"Faltam {shortCount} de {total} recursos para comissionar {callsign}. Confira preço vs. saldo:",
            $"Faltam {shortCount} de {total} recursos para comissionar {callsign}. Confira preço vs. saldo:",
            $"Missing {shortCount} of {total} resources to commission {callsign}. Check price vs. balance:",
            $"Il manque {shortCount} ressource(s) sur {total} pour {callsign}. Prix vs. solde :",
            $"Es fehlen {shortCount} von {total} Ressourcen für {callsign}. Preis vs. Bestand:",
            $"列装 {callsign} 还缺少 {shortCount}/{total} 项资源。价格与库存对比：",
            $"ينقص {shortCount} من {total} من الموارد لاعتماد {callsign}. السعر مقابل الرصيد:");

        private static string LocCommTipStory(GameLanguage lang) => L7(lang,
            "Dica: avance na campanha espacial no Terminal de História Cósmica para liberar os chassis lendários.",
            "Dica: avance na campanha espacial no Terminal de História Cósmica para libertar os chassis lendários.",
            "Tip: advance the space campaign at the Cosmic Story Terminal to unlock legendary hulls.",
            "Astuce : avancez la campagne au Terminal d'Histoire Cosmique pour débloquer les coques légendaires.",
            "Tipp: Schreite im Kosmischen Story-Terminal voran, um legendäre Schiffe freizuschalten.",
            "提示：前往宇宙剧情终端推进太空战役，解锁传说级机身。",
            "تلميح: تقدّم في الحملة الفضائية بمحطة القصة الكونية لفتح الهياكل الأسطورية.");

        private static string LocCommTipNormal(GameLanguage lang) => L7(lang,
            "Dica: você pode coletar Metais e Minerais em missões, minas planetárias ou construir a nave equivalente na Frota Orbital.",
            "Dica: pode recolher Metais e Minerais em missões, minas planetárias ou construir a nave equivalente na Frota Orbital.",
            "Tip: gather Metals and Minerals from missions and planetary mines, or build the matching vessel in the Orbital Fleet.",
            "Astuce : récoltez Métaux et Minéraux via missions et mines, ou construisez le vaisseau dans la Flotte Orbitale.",
            "Tipp: Sammle Metalle und Minerale in Missionen/Minen oder baue das Schiff in der Orbitalflotte.",
            "提示：可通过任务与行星矿场收集金属和矿物，或在轨道舰队建造对应舰船。",
            "تلميح: اجمع المعادن والخامات من المهام والمناجم الكوكبية، أو ابنِ المركبة في الأسطول المداري.");

        private static string LocOpenStoryMode(GameLanguage lang) => L7(lang,
            "ABRIR MODO HISTÓRIA", "ABRIR MODO HISTÓRIA", "OPEN STORY MODE", "OUVRIR L'HISTOIRE", "STORY-MODUS ÖFFNEN", "打开剧情模式", "فتح طور القصة");

        private static string LocOpenOrbitalFleet(GameLanguage lang) => L7(lang,
            "ABRIR FROTA ORBITAL", "ABRIR FROTA ORBITAL", "OPEN ORBITAL FLEET", "OUVRIR LA FLOTTE", "ORBITALFLOTTE ÖFFNEN", "打开轨道舰队", "فتح الأسطول المداري");

        private static string LocCancel(GameLanguage lang) => L7(lang,
            "CANCELAR", "CANCELAR", "CANCEL", "ANNULER", "ABBRECHEN", "取消", "إلغاء");

        private static string LocClose(GameLanguage lang) => L7(lang,
            "FECHAR", "FECHAR", "CLOSE", "FERMER", "SCHLIESSEN", "关闭", "إغلاق");

        private static string LocConfirmCommission(GameLanguage lang, string callsign) => L7(lang,
            $"CONFIRMAR COMISSIONAMENTO ({callsign})",
            $"CONFIRMAR COMISSIONAMENTO ({callsign})",
            $"CONFIRM COMMISSIONING ({callsign})",
            $"CONFIRMER LA MISE EN SERVICE ({callsign})",
            $"INDIENSTSTELLUNG BESTÄTIGEN ({callsign})",
            $"确认列装 ({callsign})",
            $"تأكيد الاعتماد ({callsign})");

        private static string LocCameraLabel(GameLanguage lang, AceShipCameraPreset p)
        {
            switch (p)
            {
                case AceShipCameraPreset.HeroThreeQuarter:
                    return L7(lang, "[1] HERO 3/4", "[1] HERO 3/4", "[1] HERO 3/4", "[1] HÉROS 3/4", "[1] HELD 3/4", "[1] 英雄视角", "[1] أمامي 3/4");
                case AceShipCameraPreset.SideProfile:
                    return L7(lang, "[2] PERFIL", "[2] PERFIL", "[2] PROFILE", "[2] PROFIL", "[2] PROFIL", "[2] 侧面", "[2] جانبي");
                case AceShipCameraPreset.TopTactical:
                    return L7(lang, "[3] TOPO", "[3] TOPO", "[3] TOP", "[3] DESSUS", "[3] OBEN", "[3] 俯视", "[3] علوي");
                default:
                    return L7(lang, "[4] TURBINAS", "[4] TURBINAS", "[4] ENGINES", "[4] MOTEURS", "[4] TRIEBWERKE", "[4] 引擎", "[4] المحركات");
            }
        }

        private static string LocSpinLabel(GameLanguage lang) => L7(lang,
            "GIRO [R]", "ROTAÇÃO [R]", "SPIN [R]", "ROTATION [R]", "DREHEN [R]", "旋转 [R]", "دوران [R]");

        private static string LocSelectAircraftDefault(GameLanguage lang) => L7(lang,
            "✦ SELECIONAR NAVE", "✦ SELECIONAR NAVE", "✦ SELECT AIRCRAFT", "✦ CHOISIR VAISSEAU", "✦ SCHIFF WÄHLEN", "✦ 选择战机", "✦ اختيار المركبة");

        private static string LocSelectAircraft(GameLanguage lang, string callsign) => L7(lang,
            $"✦ SELECIONAR {callsign}", $"✦ SELECIONAR {callsign}", $"✦ SELECT {callsign}", $"✦ CHOISIR {callsign}", $"✦ {callsign} WÄHLEN", $"✦ 选择 {callsign}", $"✦ اختيار {callsign}");

        private static string LocLaunchDefault(GameLanguage lang) => L7(lang,
            "DECOLAR PARA O ESPAÇO 3D",
            "DESCOLAR PARA O ESPAÇO 3D",
            "LAUNCH INTO 3D SPACE",
            "DÉCOLLER DANS L'ESPACE 3D",
            "INS 3D-ALL STARTEN",
            "起飞进入 3D 太空",
            "الانطلاق إلى الفضاء 3D");

        private static string LocPrimaryStoryLocked(GameLanguage lang, string callsign) => L7(lang,
            $"REQUISITO DE HISTÓRIA · {callsign}",
            $"REQUISITO DE HISTÓRIA · {callsign}",
            $"STORY LOCKED · {callsign}",
            $"HISTOIRE REQUISE · {callsign}",
            $"STORY GESPERRT · {callsign}",
            $"剧情解锁 · {callsign}",
            $"مقفل بالقصة · {callsign}");

        private static string LocPrimaryBuild(GameLanguage lang, string callsign, int sob) => L7(lang,
            $"CONSTRUIR {callsign} ({sob:N0} SOB)",
            $"CONSTRUIR {callsign} ({sob:N0} SOB)",
            $"COMMISSION {callsign} ({sob:N0} SOB)",
            $"CONSTRUIRE {callsign} ({sob:N0} SOB)",
            $"{callsign} BAUEN ({sob:N0} SOB)",
            $"建造 {callsign} ({sob:N0} SOB)",
            $"بناء {callsign} ({sob:N0} SOB)");

        private static string LocPrimaryEquipLaunch(GameLanguage lang, string callsign) => L7(lang,
            $"EQUIPAR {callsign} & DECOLAR",
            $"EQUIPAR {callsign} & DESCOLAR",
            $"EQUIP {callsign} & LAUNCH",
            $"ÉQUIPER {callsign} & DÉCOLLER",
            $"{callsign} AUSRÜSTEN & STARTEN",
            $"装备 {callsign} 并起飞",
            $"تجهيز {callsign} والانطلاق");

        private static string LocPrimaryLaunchActive(GameLanguage lang, string callsign) => L7(lang,
            $"DECOLAR COM {callsign}!",
            $"DESCOLAR COM {callsign}!",
            $"LAUNCH IN {callsign}!",
            $"DÉCOLLER AVEC {callsign} !",
            $"MIT {callsign} STARTEN!",
            $"驾驶 {callsign} 起飞！",
            $"انطلق بمركبة {callsign}!");

        private static string LocNoShipSelected(GameLanguage lang) => L7(lang,
            "Nenhuma nave selecionada.", "Nenhuma nave selecionada.", "No ship selected.",
            "Aucun vaisseau sélectionné.", "Kein Schiff ausgewählt.", "未选择战机。", "لم يتم اختيار مركبة.");

        private static string LocSelectFeedback(GameLanguage lang, PlayableShipDefinition def, bool ok)
        {
            string cs = def?.Callsign ?? "";
            string name = def != null ? LocShipName(def, lang) : "";
            if (ok)
                return L7(lang,
                    $"NAVE ATIVA SELECIONADA: {cs} · {name} pronta na pista de lançamento!",
                    $"NAVE ATIVA SELECIONADA: {cs} · {name} pronta na plataforma!",
                    $"ACTIVE AIRCRAFT SELECTED: {cs} · {name} ready on launch pad!",
                    $"VAISSEAU ACTIF : {cs} · {name} prêt sur la piste !",
                    $"AKTIVES SCHIFF: {cs} · {name} startbereit auf der Rampe!",
                    $"已切换战机：{cs} · {name} 已在发射台就绪！",
                    $"تم اختيار المركبة النشطة: {cs} · {name} جاهزة على المنصة!");
            return L7(lang,
                $"{cs} ({name}) ainda está bloqueada. Construa-a no Hangar primeiro.",
                $"{cs} ({name}) ainda está bloqueada. Construa-a no Hangar primeiro.",
                $"{cs} ({name}) is still locked. Build it in the Hangar first.",
                $"{cs} ({name}) est encore verrouillé. Construisez-le d'abord.",
                $"{cs} ({name}) ist noch gesperrt. Zuerst im Hangar bauen.",
                $"{cs}（{name}）尚未解锁，请先在机库建造。",
                $"{cs} ({name}) ما زالت مقفلة. ابنِها في الحظيرة أولاً.");
        }

        private static string LocUnlockFeedback(GameLanguage lang, PlayableShipDefinition def, bool ok, bool storyLocked)
        {
            string cs = def?.Callsign ?? "";
            string name = def != null ? LocShipName(def, lang) : "";
            if (ok)
                return L7(lang,
                    $"✦ NOVA NAVE COMISSIONADA: {cs} · {name} liberada e equipada para decolagem!",
                    $"✦ NOVA NAVE COMISSIONADA: {cs} · {name} libertada e equipada para descolagem!",
                    $"✦ NEW AIRCRAFT COMMISSIONED: {cs} · {name} unlocked and ready for takeoff!",
                    $"✦ NOUVEAU VAISSEAU MIS EN SERVICE : {cs} · {name} prêt au décollage !",
                    $"✦ NEUES SCHIFF IN DIENST: {cs} · {name} freigeschaltet und startbereit!",
                    $"✦ 新战机已列装：{cs} · {name} 已解锁并就绪！",
                    $"✦ تم اعتماد مركبة جديدة: {cs} · {name} جاهزة للإقلاع!");
            if (storyLocked)
            {
                string act = def != null ? LocStoryAct(def, lang) : "";
                return L7(lang,
                    $"Chassi trancado! Complete {act} no Modo História Cósmico para liberar {name}.",
                    $"Chassi trancado! Conclua {act} no Modo História Cósmico para libertar {name}.",
                    $"Chassis locked! Complete {act} in Cosmic Story Mode to unlock {name}.",
                    $"Châssis verrouillé ! Terminez {act} dans le Mode Histoire Cosmique.",
                    $"Chassis gesperrt! Schließe {act} im Kosmischen Story-Modus ab.",
                    $"机身未解锁！请在宇宙剧情模式中完成 {act}。",
                    $"الهيكل مقفل! أكمل {act} في طور القصة الكونية.");
            }
            int sob = def?.UnlockSovereigns ?? 0;
            int met = def?.UnlockMetals ?? 0;
            int min = def?.UnlockMinerals ?? 0;
            return L7(lang,
                $"Recursos insuficientes para {cs}: requer {sob:N0} SOB, {met} Metais e {min} Minerais.",
                $"Recursos insuficientes para {cs}: requer {sob:N0} SOB, {met} Metais e {min} Minerais.",
                $"Insufficient resources for {cs}: requires {sob:N0} SOB, {met} Metals and {min} Minerals.",
                $"Ressources insuffisantes pour {cs} : {sob:N0} SOB, {met} Métaux et {min} Minéraux requis.",
                $"Unzureichende Ressourcen für {cs}: benötigt {sob:N0} SOB, {met} Metalle und {min} Minerale.",
                $"建造 {cs} 资源不足：需要 {sob:N0} SOB、{met} 金属和 {min} 矿物。",
                $"الموارد غير كافية لـ {cs}: يتطلب {sob:N0} SOB و{met} معادن و{min} خامات.");
        }

        private static string LocStoryAct(PlayableShipDefinition def, GameLanguage lang)
        {
            if (def == null) return "";
            if (lang == GameLanguage.BR || lang == GameLanguage.PT) return def.RequiredCosmicStoryActLabelPt ?? "";
            if (lang == GameLanguage.EN) return def.RequiredCosmicStoryActLabelEn ?? def.RequiredCosmicStoryActLabelPt ?? "";
            switch (def.RequiredCosmicStoryActId)
            {
                case CosmicStoryCampaignCatalog.Act1Id:
                    return L7(lang,
                        def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelEn,
                        "ACTE I — Embuscade dans la Ceinture d'Orion",
                        "AKT I — Hinterhalt im Orion-Gürtel",
                        "第一章 — 猎户座小行星带伏击",
                        "الفصل الأول — كمين في حزام أوريون");
                case CosmicStoryCampaignCatalog.Act2Id:
                    return L7(lang,
                        def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelEn,
                        "ACTE II — Blocus de la Cathédrale de Foudre",
                        "AKT II — Blockade der Blitzkathedrale",
                        "第二章 — 闪电大教堂封锁线",
                        "الفصل الثاني — حصار كاتدرائية البرق");
                case CosmicStoryCampaignCatalog.Act3Id:
                    return L7(lang,
                        def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelEn,
                        "ACTE III — Assaut sur Aetherion",
                        "AKT III — Angriff auf Aetherion",
                        "第三章 — 突袭以太之星",
                        "الفصل الثالث — الهجوم على إيثيريون");
                case CosmicStoryCampaignCatalog.Act4Id:
                    return L7(lang,
                        def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelEn,
                        "ACTE IV — Horizon du Léviathan",
                        "AKT IV — Horizont des Leviathans",
                        "第四章 — 利维坦视界",
                        "الفصل الرابع — أفق لوياثان");
                case CosmicStoryCampaignCatalog.Act5Id:
                    return L7(lang,
                        def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelEn,
                        "ACTE V — Défense de l'Arche Planétaire",
                        "AKT V — Verteidigung der Planetenarche",
                        "第五章 — 保卫行星方舟",
                        "الفصل الخامس — الدفاع عن الفلك الكوكبي");
                case CosmicStoryCampaignCatalog.Act6Id:
                    return L7(lang,
                        def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelPt, def.RequiredCosmicStoryActLabelEn,
                        "ACTE VI — Crépuscule du Dévoreur de Mondes",
                        "AKT VI — Dämmerung des Weltenfressers",
                        "第六章 — 噬界者黄昏",
                        "الفصل السادس — غسق آكل العوالم");
                default:
                    return def.RequiredCosmicStoryActLabelEn ?? def.RequiredCosmicStoryActLabelPt ?? "";
            }
        }

        private static string LocShipName(PlayableShipDefinition def, GameLanguage lang)
        {
            if (def == null) return "";
            if (lang == GameLanguage.BR || lang == GameLanguage.PT) return def.NamePt;
            if (lang == GameLanguage.EN) return def.NameEn;
            switch (def.ShipId)
            {
                case PlayableShipCatalog.SovereignShipId:
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Chasseur ANU-00 · Faucon Stellaire", "ANU-00 Jäger · Sternenfalke", "ANU-00 战机 · 星辰猎鹰", "مقاتلة ANU-00 · صقر النجوم");
                case PlayableShipCatalog.FalconShipId:
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Falcon · Chasseur Léger", "Falcon · Leichter Sternenjäger", "猎鹰 · 轻型星际战机", "فالكون · مقاتلة نجمية خفيفة");
                case "ship_anu_solar_interceptor":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Aigle Solaire ANU", "ANU Sonnenadler", "ANU 太阳之鹰", "نسر أنو الشمسي");
                case "ship_anu_astrolabe_frigate":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Astrolabe Aegis", "Astrolabium Aegis", "星盘神盾护卫舰", "أسطرلاب إيجيس");
                case "ship_anu_railgun_destroyer":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Lance-Rail Hélios", "Helios Rail-Lanze", "赫利俄斯磁轨炮驱逐舰", "رمح هيليوس الكهرومغناطيسي");
                case "ship_anu_missile_cruiser":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Tempête d'Orion", "Orion-Sturm", "猎户座风暴", "عاصفة أوريون");
                case "ship_anu_ziggurat_battlecruiser":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Ziggourat du Noyau", "Kern-Ziggurat", "核心神庙战列巡洋舰", "زقورة النواة");
                case "ship_anu_ark_planetary":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Arche Planétaire ANU", "ANU Planetenarche", "ANU 行星方舟", "فلك أنو الكوكبي");
                case "ship_archon_void_scythe":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Faux du Néant", "Leerensense", "虚空之镰", "منجل الفراغ");
                case "ship_archon_lightning_lance":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Lance-Foudre Cathédrale", "Kathedralen-Blitzlanze", "圣堂雷霆长矛", "رمح برق الكاتدرائية");
                case "ship_archon_siege_dreadnought":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Cuirassé de Siège Cathédrale", "Kathedralen-Belagerungsschiff", "圣堂攻城无畏舰", "مدرعة حصار الكاتدرائية");
                case "ship_archon_singularity_leviathan":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Léviathan de Singularité", "Singularitäts-Leviathan", "奇点利维坦", "لوياثان التفرد");
                case "ship_archon_world_eater":
                    return L7(lang, def.NamePt, def.NamePt, def.NameEn,
                        "Dévoreur de Mondes Archonte", "Archon Weltenfresser", "执政官噬界者", "آكل العوالم الأركوني");
                default:
                    return def.NameEn;
            }
        }

        private static string LocShipRole(PlayableShipDefinition def, GameLanguage lang)
        {
            if (def == null) return "";
            if (lang == GameLanguage.BR || lang == GameLanguage.PT) return def.RoleTagPt;
            if (lang == GameLanguage.EN) return def.RoleTagEn;
            switch (def.ShipId)
            {
                case PlayableShipCatalog.SovereignShipId:
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "CHASSEUR DE BATAILLE · AVANT-GARDE ANU", "KAMPFJÄGER · ANU-VORHUT", "战斗战机 · ANU 先锋", "مقاتلة قتال · طليعة أنو");
                case PlayableShipCatalog.FalconShipId:
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "CHASSEUR TACTIQUE · POLYVALENT", "TAKTISCHER JÄGER · MEHRZWECK", "战术战机 · 多用途", "مقاتلة تكتيكية · متعددة المهام");
                case "ship_anu_solar_interceptor":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "INTERCEPTEUR SOLAIRE · 3 COMP.", "SONNEN-ABFANGJÄGER · 3 SKILLS", "太阳截击机 · 3 技能", "اعتراضية شمسية · 3 مهارات");
                case "ship_anu_astrolabe_frigate":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "FRÉGATE DE SOUTIEN · 4 COMP.", "UNTERSTÜTZUNGSFREGATTE · 4 SKILLS", "支援护卫舰 · 4 技能", "فرقاطة دعم · 4 مهارات");
                case "ship_anu_railgun_destroyer":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "DESTROYER RAILGUN · 4 COMP.", "RAILGUN-ZERSTÖRER · 4 SKILLS", "磁轨炮驱逐舰 · 4 技能", "مدمرة كهرومغناطيسية · 4 مهارات");
                case "ship_anu_missile_cruiser":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "CROISEUR LANCE-MISSILES · 4 COMP.", "RAKETENKREUZER · 4 SKILLS", "导弹巡洋舰 · 4 技能", "طراد صواريخ · 4 مهارات");
                case "ship_anu_ziggurat_battlecruiser":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "CROISEUR DE BATAILLE · 5 COMP.", "SCHLACHTKREUZER · 5 SKILLS", "战列巡洋舰 · 5 技能", "طراد معركة · 5 مهارات");
                case "ship_anu_ark_planetary":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "ARCHE PLANÉTAIRE · 6 COMP.", "PLANETENARCHE · 6 SKILLS", "轨道行星方舟 · 6 技能", "فلك كوكبي مداري · 6 مهارات");
                case "ship_archon_void_scythe":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "CHASSEUR ARCHON · 2 COMP.", "ARCHON-JÄGER · 2 SKILLS", "执政官战机 · 2 技能", "مقاتلة أركونية · مهارتان");
                case "ship_archon_lightning_lance":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "DESTROYER TESLA · 3 COMP.", "TESLA-ZERSTÖRER · 3 SKILLS", "特斯拉驱逐舰 · 3 技能", "مدمرة تسلا · 3 مهارات");
                case "ship_archon_siege_dreadnought":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "CUIRASSÉ DE SIÈGE · 4 COMP.", "BELAGERUNGS-DREADNOUGHT · 4 SKILLS", "攻城无畏舰 · 4 技能", "مدرعة حصار · 4 مهارات");
                case "ship_archon_singularity_leviathan":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "LÉVIATHAN ABYSSAL · 5 COMP.", "ABYSS-LEVIATHAN · 5 SKILLS", "深渊利维坦 · 5 技能", "لوياثان الهاوية · 5 مهارات");
                case "ship_archon_world_eater":
                    return L7(lang, def.RoleTagPt, def.RoleTagPt, def.RoleTagEn,
                        "PLANÉTOÏDE SUPRÊME · 6 COMP.", "OBERSTER PLANETOID · 6 SKILLS", "至尊行星体 · 6 技能", "كويكب أعلى · 6 مهارات");
                default:
                    return def.RoleTagEn;
            }
        }

        private static string LocShipBriefing(PlayableShipDefinition def, GameLanguage lang)
        {
            if (def == null) return "";
            if (lang == GameLanguage.BR || lang == GameLanguage.PT) return def.BriefingPt;
            if (lang == GameLanguage.EN) return def.BriefingEn;
            switch (def.ShipId)
            {
                case PlayableShipCatalog.SovereignShipId:
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Chasseur agile de l'Alliance ANU doté de 4 propulseurs ioniques, boucliers prismatiques renforcés et réacteur de saut quantique.",
                        "Wendiger Kampfflieger der ANU-Allianz mit vier Vektor-Ionentriebwerken, prismatischen Schilden und Quantensprung-Kern.",
                        "ANU 联盟敏捷战机，配备四台矢量离子推进器、强化棱镜护盾、经典七系统武器及量子跃迁核心。",
                        "مقاتلة رشيقة من تحالف أنو مزودة بأربعة محركات أيونية ودروع منشورية معززة ونواة قفز كمي.");
                case PlayableShipCatalog.FalconShipId:
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Chasseur orbital agile amarré au Hangar. Excellente maniabilité, postcombustion réactive et silhouette basse pour les duels serrés.",
                        "Agiler Orbitaljäger im Hangar. Hohe Wendigkeit, schneller Nachbrenner und flaches Profil für enge Luftkämpfe.",
                        "停靠在机库的敏捷轨道制空战机，转向迅捷、加力响应快，适合近距离缠斗。",
                        "مقاتلة تفوق مداري رشيقة راسية في الحظيرة، بمناورة حادة وحارق لاحق سريع للقتال القريب.");
                case "ship_anu_solar_interceptor":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Chasseur prismatique doré de l'Alliance ANU aux ailes delta, poussée photonique et saut de phase pour contourner les Archontes.",
                        "Goldener Prisma-Jäger der ANU-Allianz mit Deltaflügeln, Photonenschub und Phasensprung zum Flankieren.",
                        "ANU 联盟金色棱镜战机，后掠三角翼、光子矢量推力与瞬时相位闪现，擅长侧翼包抄。",
                        "مقاتلة أنو الذهبية المنشورية بأجنحة دلتا ودفع فوتوني وومضة طورية للالتفاف على الأركون.");
                case "ship_anu_astrolabe_frigate":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Frégate sacrée à anneau armillaire projetant dômes de boucliers collectifs, nanites réparateurs et lentilles de stase.",
                        "Heilige Fregatte mit rotierendem Armillarring für Flottenschilde, Naniten-Reparatur und Stase-Linsen.",
                        "神圣护卫舰，旋转浑仪环可投射舰队护盾穹顶、纳米修复脉冲与引力停滞透镜。",
                        "فرقاطة مقدسة بحلقة دوّارة تسقط قباب حماية للأسطول ونبضات إصلاح نانوية وعدسات ركود.");
                case "ship_anu_railgun_destroyer":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Destroyer longue portée bâti autour de trois anneaux accélérateurs dorés. Perce les boucliers de cuirassés par éclairs hypersoniques.",
                        "Langstrecken-Zerstörer mit drei goldenen Beschleunigerringen. Durchbricht Schilde mit hypersonischen Railgun-Blitzen.",
                        "围绕三重金色加速环建造的远程驱逐舰，以高超音速磁轨闪电贯穿无畏舰护盾。",
                        "مدمرة بعيدة المدى مبنية حول ثلاث حلقات تسريع ذهبية تخترق دروع المدرعات بحزم فرط صوتية.");
                case "ship_anu_missile_cruiser":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Croiseur tactique armé de 24 silos verticaux de missiles guidés, écran antimissile et mines orbitales à fragmentation.",
                        "Taktischer Kreuzer mit 24 Raketensilos, Laser-Abwehrschirm und orbitalen Splitterminen.",
                        "战术巡洋舰，搭载 24 具垂直制导导弹发射井、反导激光幕与破片轨道水雷。",
                        "طراد تكتيكي يحمل 24 منصة صواريخ موجهة عمودية وستاراً دفاعياً ليزرياً وألغاماً مدارية.");
                case "ship_anu_ziggurat_battlecruiser":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Colosse pyramidal avec réacteur annulaire doré exposé. Combine lance du noyau, champ de gravité et saut d'assaut.",
                        "Pyramidaler Schlachtkreuzer mit goldenem Ringreaktor. Vereint Kernlanze, Gravitationsfeld und Sturmsprung.",
                        "金字塔形战列巡洋舰，核心环形反应堆外露，结合核心长矛、金色重力场与突击跃迁。",
                        "طراد معركة هرمي بمفاعل حلقي ذهبي مكشوف يجمع رمح النواة وكبح الجاذبية وقفز الاقتحام.");
                case "ship_anu_ark_planetary":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Colossal Vaisseau-Mère Planétaire servant de base centrale mobile à la civilisation ANU. Puissance souveraine et portée immense.",
                        "Kolossales Planeten-Mutterschiff als mobile Hauptbasis der ANU-Zivilisation mit überragender Feuerkraft.",
                        "宏伟的行星级母舰，作为 ANU 文明移动中央基地在轨道巡航，拥有至高火力。",
                        "سفينة أم كوكبية هائلة تجوب المدار كقاعدة مركزية متنقلة لحضارة أنو بقوة نارية سيادية.");
                case "ship_archon_void_scythe":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Intercepteur à lames inversées forgé en titane violet. Cadence éclair avec lame plasma abyssale et saut de faille.",
                        "Abfangjäger mit vorgezogenen Klingen aus violettem Titan. Hohe Feuerrate, Abyss-Plasmahieb und Risssprung.",
                        "紫钛锻造的前掠翼截击机，以深渊等离子斩击和裂隙闪现闻名。",
                        "معترضة بأجنحة نصلية معكوسة من التيتانيوم البنفسجي ذات ضربات بلازما سريعة وومضة صدع.");
                case "ship_archon_lightning_lance":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Coque gothique fendue équipée de bobines voltaïques libérant des éclairs en chaîne et des impulsions IEM anti-bouclier.",
                        "Gespaltenes Gotik-Chassis mit Voltaspulen für Kettenblitze und EMP-Schildstörungen.",
                        "分叉哥特式舰体配备高压线圈，释放连锁闪电并引发电磁脉冲瓦解敌方护盾。",
                        "هيكل قوطي منشطر مزود بملفات فولتية تطلق صواعق متسلسلة وتعطيل كهرومغناطيسي للدروع.");
                case "ship_archon_siege_dreadnought":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Forteresse gothique armée de deux canons de siège pourpres et d'une gueule plasma dévoreuse. Résiste aux pilonnages lourds.",
                        "Gotische Festung mit Zwillings-Belagerungskanonen und Plasma-Schlund. Trotzt schwerstem Dauerfeuer.",
                        "哥特堡垒级无畏舰，配备双联绯红攻城炮与吞噬等离子巨口，抗打击能力极强。",
                        "قلعة مدرعة قوطية بمدفعي حصار قرمزيين وفك بلازما مدمر تصمد أمام القصف العنيف.");
                case "ship_archon_singularity_leviathan":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Croiseur apocalyptique bâti autour d'un micro trou noir en cage. Aspire les escadrons entiers et draine leurs boucliers.",
                        "Apokalyptischer Kreuzer um ein gefangenes Mikro-Schwarzes-Loch. Zieht ganze Staffeln an und saugt Schilde ab.",
                        "围绕囚禁微型黑洞建造的末日巡洋舰，将敌方编队拉入事件视界并虹吸护盾。",
                        "طراد مروع مبني حول ثقب أسود دقيق مقفص يسحب الأسراب لأفق الحدث ويمتص دروعها.");
                case "ship_archon_world_eater":
                    return L7(lang, def.BriefingPt, def.BriefingPt, def.BriefingEn,
                        "Forteresse planétaire sombre couronnée de cinq lances abyssales et d'un noyau d'antimatière. Déclenche l'Effondrement Oméga.",
                        "Dunkle Planetenfestung mit fünf Abyss-Speeren und Antimaterie-Kern. Löst den Omega-Kollaps aus.",
                        "黑暗行星要塞，五根深渊雷矛环绕反物质核心，可召唤虚空镰群并引发欧米伽恒星坍缩。",
                        "حصن كوكبي مظلم متوج بخمسة رماح هاوية ونواة مادة مضادة يطلق انهيار أوميغا النجمي.");
                default:
                    return def.BriefingEn;
            }
        }

        private static string LocSkillName(ShipUniqueSkillDefinition skill, GameLanguage lang)
        {
            if (skill == null) return "";
            if (lang == GameLanguage.BR || lang == GameLanguage.PT) return skill.NamePt;
            if (lang == GameLanguage.EN) return skill.NameEn;
            switch (skill.SkillId)
            {
                case "cl_fl_burst": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Canons Jumeaux Falcon", "Falcon-Zwillingskanonen", "猎鹰双联炮", "مدافع فالكون المزدوجة");
                case "cl_fl_dash": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Propulsion Évasive", "Ausweichschub", "规避推进", "دفع مراوغ");
                case "cl_sv_laser": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Laser Double ANU", "ANU-Zwillingslaser", "ANU 双联激光", "ليزر أنو المزدوج");
                case "cl_sv_missile": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Salve de Missiles Tactiques", "Taktische Raketensalve", "战术导弹齐射", "رشقة صواريخ تكتيكية");
                case "cl_sv_shield": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Champ de Force Merkaba", "Merkaba-Kraftfeld", "梅尔卡巴力场", "مجال ميركابا");
                case "cl_sv_regen": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Impulsion IA Régénérative", "Regenerations-KI-Puls", "再生 AI 脉冲", "نبضة ذكاء للتجديد");
                case "cl_sv_mine": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Mines Cosmiques", "Kosmische Minen", "宇宙水雷", "ألغام كونية");
                case "anu_si_burst": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Rafale Solaire Jumelle", "Sonnen-Zwillingsstoß", "太阳双联连射", "دفقة شمسية مزدوجة");
                case "anu_si_blink": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Esquive de Phase", "Phasenblink", "相位闪避", "ومضة طورية");
                case "anu_si_overdrive": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Postcombustion Solaire", "Sonnen-Nachbrenner", "太阳加力", "حارق شمسي لاحق");
                case "anu_af_prism": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Rayons Prismatiques", "Prismastrahlen", "棱镜射线", "أشعة منشورية");
                case "anu_af_aegis": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Sphère Armillaire Aegis", "Armillar-Aegis-Sphäre", "浑仪神盾球", "كرة إيجيس الفلكية");
                case "anu_af_nanite": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Impulsion Nanite de Flotte", "Flotten-Nanitenpuls", "舰队纳米脉冲", "نبضة نانوية للأسطول");
                case "anu_af_stasis": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Lentille de Stase", "Stase-Linse", "停滞透镜", "عدسة الركود");
                case "anu_rg_lance": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Railgun Supernova", "Supernova-Railgun", "超新星磁轨炮", "مدفع سوبرنوفا");
                case "anu_rg_overcharge": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Anneaux de Surcharge", "Überladungsringe", "过载加速环", "حلقات الشحن الفائق");
                case "anu_rg_pierce": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Visée Quantique Perforante", "Quanten-Panzerbrecher", "量子破甲瞄准", "تصويب كمي خارق");
                case "anu_rg_recoil": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Recul de Saut Tactique", "Taktischer Sprungrückstoß", "战术跃迁后坐", "ارتداد قفز تكتيكي");
                case "anu_mc_storm": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Salve Apocalyptique (18)", "Apokalypse-18-Salve", "末日 18 连发齐射", "رشقة 18 صاروخاً");
                case "anu_mc_breaker": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Torpilles Brise-Coque", "Rumpfbrecher-Torpedos", "破舰鱼雷", "طوربيدات خارقة للهيكل");
                case "anu_mc_pds": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Écran Antimissile", "Raketenabwehrschirm", "反导拦截幕", "ستار مضاد للصواريخ");
                case "anu_mc_mines": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Champ de Mines Cosmiques", "Kosmische Minencluster", "宇宙雷阵", "حقل ألغام كوني");
                case "anu_zg_spear": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Faisceau Lance du Noyau", "Kernspeer-Strahl", "核心长矛光束", "شعاع رمح النواة");
                case "anu_zg_grav": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Anneau Gravitationnel Doré", "Goldener Gravitationsring", "金色引力环", "حلقة الجاذبية الذهبية");
                case "anu_zg_wall": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Bastion Ziggourat", "Ziggurat-Bollwerk", "神庙壁垒", "حصن الزقورة");
                case "anu_zg_torp": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Torpilles Solaires", "Sonnentorpedos", "太阳鱼雷", "طوربيدات شمسية");
                case "anu_zg_assault": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Saut d'Assaut", "Sturmsprung", "突击跃迁", "قفز اقتحامي");
                case "anu_ark_cannon": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Canon Solaire Primordial", "Ur-Sonnenkanone", "原初太阳主炮", "مدفع الشمس البدائي");
                case "anu_ark_wing": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Déployer Escadrille ANU", "ANU-Staffel starten", "部署 ANU 战机中队", "نشر سرب مقاتلات أنو");
                case "anu_ark_dome": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Dôme Genèse Planétaire", "Planeten-Genesis-Kuppel", "行星创世穹顶", "قبة التكوين الكوكبي");
                case "anu_ark_storm": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Tempête de Missiles Orbitale", "Orbitaler Raketensturm", "轨道导弹风暴", "عاصفة صواريخ مدارية");
                case "anu_ark_resonance": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Résonance Souveraine", "Souveräne Flottenresonanz", "舰队主权共鸣", "رنين الأسطول السيادي");
                case "anu_ark_surge": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Saut Quantique d'Armada", "Armada-Quantenschub", "舰队量子突进", "اندفاع الأسطول الكمي");
                case "arc_vs_slash": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Entaille Pourpre", "Purpur-Sensenhieb", "绯红镰斩", "ضربة المنجل القرمزي");
                case "arc_vs_blink": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Saut de Faille Abyssale", "Abyss-Risssprung", "深渊裂隙闪现", "ومضة صدع الهاوية");
                case "arc_ll_chain": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Éclair Cathodique en Chaîne", "Kathoden-Kettenblitz", "阴极连锁闪电", "برق كاثودي متسلسل");
                case "arc_ll_emp": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Pince Surcharge IEM", "EMP-Störzange", "电磁脉冲钳", "معطل كهرومغناطيسي");
                case "arc_ll_veil": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Voile Statique Gothique", "Gotischer Statikschleier", "哥特静电帷幕", "حجاب سكوني قوطي");
                case "arc_sd_artillery": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Artillerie Double Pourpre", "Purpur-Zwillingsgeschütz", "双联绯红火炮", "مدفعية قرمزية مزدوجة");
                case "arc_sd_jaw": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Rayon Gueule Dévoreuse", "Verschlinger-Kieferstrahl", "吞噬巨口射线", "شعاع الفك الملتهم");
                case "arc_sd_bastion": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Armure Bastion Gothique", "Gotische Bastionspanzerung", "哥特壁垒装甲", "درع الحصن القوطي");
                case "arc_sd_barrage": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Barrage Incendiaire", "Brandsperrfeuer", "燃烧弹幕", "وابل حارق");
                case "arc_sl_vortex": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Vortex de Singularité", "Singularitäts-Wirbel", "奇点漩涡", "دوامة التفرد");
                case "arc_sl_jaw": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Canon Gueule des Abysses", "Abyss-Kieferkanone", "深渊巨口主炮", "مدفع فك الهاوية");
                case "arc_sl_siphon": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Siphon Gravitationnel", "Gravitations-Schildsiphon", "引力护盾虹吸", "امتصاص درع الجاذبية");
                case "arc_sl_shock": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Onde de Choc Entropique", "Entropische Schockwelle", "熵能冲击波", "موجة صدمة إنتروبية");
                case "arc_sl_warp": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Saut Abyssal", "Abyss-Warpsprung", "深渊跃迁", "قفز الهاوية");
                case "arc_we_spears": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "5 Lances d'Éclair Abyssal", "5 Abyss-Blitzspeere", "5 根深渊雷矛", "5 رماح برق هاوية");
                case "arc_we_rupture": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Rupture Tectonique", "Tektonischer Bruch", "行星构造撕裂", "تمزق تكتوني كوكبي");
                case "arc_we_rings": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Anneaux Écraseurs", "Zermalmende Gravitationsringe", "粉碎引力环", "حلقات جاذبية ساحقة");
                case "arc_we_swarm": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Essaim de Faux du Néant", "Leerensensen-Schwarm", "召唤虚空镰群", "استدعاء سرب المناجل");
                case "arc_we_core": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Bouclier Antimatière", "Antimaterie-Kernschild", "反物质核心护盾", "درع نواة المادة المضادة");
                case "arc_we_omega": return L7(lang, skill.NamePt, skill.NamePt, skill.NameEn, "Effondrement Stellaire Oméga", "Omega-Sternenkollaps", "欧米伽恒星坍缩", "انهيار أوميغا النجمي");
                default: return skill.NameEn;
            }
        }
    }
}
