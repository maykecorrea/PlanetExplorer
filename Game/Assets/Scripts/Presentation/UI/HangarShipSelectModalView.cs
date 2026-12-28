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
    /// - Lista vertical Ace Combat das 8 naves 3D reais (<see cref="PlayableShipCatalog"/>) com filtros de classe,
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
        public const string IconResOrganicPath = "Textures/UI/Items/res_organic";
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
                float boxW = Mathf.Clamp(r.width - 860f, 260f, 760f);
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
        private Label _lockedBayTitleLbl;
        private Label _lockedBayDescLbl;

        // Top Bar
        private Label _activeShipPillLbl;
        private Label _resGoldLbl;
        private Label _resMetalsLbl;
        private Label _resMineralsLbl;
        private Label _resOrganicLbl;
        private Label _fleetCountLbl;

        // Left Roster
        private VisualElement _filterRow;
        private ScrollView _rosterScroll;
        private Label _rosterCountLbl;
        private readonly Dictionary<ShipClassFilter, Button> _filterButtons = new Dictionary<ShipClassFilter, Button>();
        private readonly List<PlayableShipDefinition> _visibleShips = new List<PlayableShipDefinition>();

        // Right Dossier
        private Label _dosCallsignLbl;
        private Label _dosNameLbl;
        private Label _dosRoleLbl;
        private Label _dosCpLbl;
        private Label _dosBriefingLbl;
        private readonly StatBarWidgets[] _statBars = new StatBarWidgets[6];
        private Label _specAtkLbl;
        private Label _specDefLbl;
        private Label _specHullLbl;
        private Label _specShieldLbl;
        private Label _specSpeedLbl;
        private Label _specAgilityLbl;
        private Label _loadoutSummaryLbl;
        private VisualElement _unlockBox;
        private Image _unlockHdrIcon;
        private Label _unlockTitleLbl;
        private Label _unlockStatusPillLbl;
        private VisualElement _unlockColsHdr;
        private VisualElement _unlockRowsHost;
        private readonly ResourceLedgerRowWidgets[] _inlineReqRows = new ResourceLedgerRowWidgets[4];
        private Label _unlockCostsLbl;
        private Label _unlockHintLbl;
        private Button _unlockOpenModalBtn;
        private VisualElement _repairStrip;
        private Label _repairSummaryLbl;
        private Button _repairFlagshipBtn;
        private Button _repairFleetBtn;
        private VisualElement _feedbackPill;
        private Label _feedbackLbl;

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
        private VisualElement _commRowsHost;
        private readonly ResourceLedgerRowWidgets[] _modalReqRows = new ResourceLedgerRowWidgets[4];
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
            int organic = session?.ResourceMine?.OrganicMatter ?? 0;

            return new[]
            {
                new CommissionResourceEntry("sob", "Soberanos (SOB)", "Sovereigns (SOB)", IconResSovereignsPath, ship?.UnlockSovereigns ?? 0, gold),
                new CommissionResourceEntry("metals", "Metais", "Metals", IconResMetalsPath, ship?.UnlockMetals ?? 0, metals),
                new CommissionResourceEntry("minerals", "Minerais", "Minerals", IconResMineralsPath, ship?.UnlockMinerals ?? 0, minerals),
                new CommissionResourceEntry("organic", "Orgânica", "Organic", IconResOrganicPath, ship?.UnlockOrganic ?? 0, organic)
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
            SetFeedback(LocalizationCatalog.T(
                "Arraste sobre a nave para girar em 360° · Scroll para Zoom · [1–4] Câmeras · [W/S] Trocar Nave.",
                "Drag over the aircraft to orbit 360° · Scroll to Zoom · [1–4] Cameras · [W/S] Switch Aircraft."), isError: false);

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

            var lockKicker = new Label(LocalizationCatalog.T("SIGILO DA ARMADA · ACESSO RESTRITO", "ARMADA CLASSIFIED · RESTRICTED"));
            lockKicker.AddToClassList("ace-locked-bay-kicker");
            _lockedBayTitleLbl = new Label(LocalizationCatalog.T("NAVE BLOQUEADA", "LOCKED SHIP"));
            _lockedBayTitleLbl.AddToClassList("ace-locked-bay-title");
            _lockedBayDescLbl = new Label(LocalizationCatalog.T(
                "Desbloqueie esta aeronave para visualizar o chassi 3D.",
                "Unlock this aircraft to reveal its 3D chassis."));
            _lockedBayDescLbl.AddToClassList("ace-locked-bay-desc");

            lockedCard.Add(lockKicker);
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
        }

        private void BuildTopCommandBar()
        {
            var topBar = new VisualElement { name = "AceTopCommandBar" };
            topBar.AddToClassList("ace-top-bar");

            var brandWrap = new VisualElement();
            brandWrap.AddToClassList("ace-brand-wrap");

            var bar = new VisualElement();
            bar.AddToClassList("ace-brand-bar");
            brandWrap.Add(bar);

            var brandCol = new VisualElement();
            brandCol.AddToClassList("ace-brand-col");

            var kicker = new Label(LocalizationCatalog.T(
                "HANGAR ESPACIAL 360° // TERMINAL DE AERONAVES",
                "360° SPACE HANGAR // AIRCRAFT TERMINAL"));
            kicker.AddToClassList("ace-kicker");

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;

            var title = new Label(LocalizationCatalog.T("SELEÇÃO DE NAVE", "STARFIGHTER BAY"));
            title.AddToClassList("ace-title");

            _activeShipPillLbl = new Label("ATIVA: ANU-00");
            _activeShipPillLbl.AddToClassList("ace-card-badge");
            _activeShipPillLbl.AddToClassList("ace-card-badge--active");
            _activeShipPillLbl.style.marginLeft = 10;

            titleRow.Add(title);
            titleRow.Add(_activeShipPillLbl);
            brandCol.Add(kicker);
            brandCol.Add(titleRow);
            brandWrap.Add(brandCol);
            topBar.Add(brandWrap);

            // Strip de recursos do Hangar
            var resStrip = new VisualElement();
            resStrip.AddToClassList("ace-resources-strip");
            _resGoldLbl = AddResourcePill(resStrip, "SOB", "ace-res-val--gold", false);
            _resMetalsLbl = AddResourcePill(resStrip, LocalizationCatalog.T("MET", "MET"), null, false);
            _resMineralsLbl = AddResourcePill(resStrip, LocalizationCatalog.T("MIN", "MIN"), null, false);
            _resOrganicLbl = AddResourcePill(resStrip, LocalizationCatalog.T("ORG", "ORG"), null, false);
            _fleetCountLbl = AddResourcePill(resStrip, LocalizationCatalog.T("FROTA", "FLEET"), "ace-res-val--cyan", true);
            topBar.Add(resStrip);

            // Botões de navegação rápida (compactos para caber com folga de 1280px a 4K)
            var navRow = new VisualElement();
            navRow.AddToClassList("ace-top-actions");

            if (_onOpenShipEquipment != null)
            {
                var eqBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenShipEquipment?.Invoke();
                })
                {
                    name = "AceBtnOpenEquipment"
                };
                CosmicUi.SetButtonIconAndText(
                    eqBtn,
                    "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_settings_gear",
                    LocalizationCatalog.T("MÓDULOS", "MODULES"),
                    iconSizePx: 15f,
                    gapPx: 5f);
                eqBtn.AddToClassList("ace-nav-btn");
                navRow.Add(eqBtn);
            }

            if (_onOpenShipForge != null)
            {
                var fgBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenShipForge?.Invoke();
                })
                {
                    name = "AceBtnOpenForge"
                };
                CosmicUi.SetButtonIconAndText(
                    fgBtn,
                    "Textures/UI/ShipForge/icon_ship_forge_emblem",
                    LocalizationCatalog.T("FORJA", "FORGE"),
                    iconSizePx: 15f,
                    gapPx: 5f);
                fgBtn.AddToClassList("ace-nav-btn");
                fgBtn.AddToClassList("ace-nav-btn--forge");
                navRow.Add(fgBtn);
            }

            if (_onOpenFleetBuilder != null)
            {
                var flBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenFleetBuilder?.Invoke();
                })
                {
                    name = "AceBtnOpenFleetBuilder"
                };
                CosmicUi.SetButtonIconAndText(
                    flBtn,
                    "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_launch_thruster",
                    LocalizationCatalog.T("FROTA", "FLEET"),
                    iconSizePx: 15f,
                    gapPx: 5f);
                flBtn.AddToClassList("ace-nav-btn");
                navRow.Add(flBtn);
            }

            if (_onOpenCosmicStory != null)
            {
                var stBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenCosmicStory?.Invoke();
                })
                {
                    name = "AceBtnOpenCosmicStory",
                    text = LocalizationCatalog.T("✦ HISTÓRIA", "✦ STORY")
                };
                stBtn.AddToClassList("ace-nav-btn");
                stBtn.AddToClassList("ace-nav-btn--forge");
                navRow.Add(stBtn);
            }

            var closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            })
            {
                name = "AceBtnClose",
                text = LocalizationCatalog.T("✕ VOLTAR [ESC]", "✕ BACK [ESC]")
            };
            closeBtn.AddToClassList("ace-nav-btn");
            closeBtn.AddToClassList("ace-nav-btn--close");
            navRow.Add(closeBtn);

            topBar.Add(navRow);
            _backdrop.Add(topBar);
        }

        private static Label AddResourcePill(VisualElement parent, string label, string valClass, bool last)
        {
            var pill = new VisualElement();
            pill.AddToClassList("ace-res-pill");
            if (last) pill.AddToClassList("ace-res-pill--last");

            var l = new Label(label);
            l.AddToClassList("ace-res-lbl");
            var v = new Label("0");
            v.AddToClassList("ace-res-val");
            if (!string.IsNullOrEmpty(valClass)) v.AddToClassList(valClass);

            pill.Add(l);
            pill.Add(v);
            parent.Add(pill);
            return v;
        }

        private void BuildLeftRosterWing()
        {
            _activeInstance = this;
            var left = new VisualElement { name = "AceLeftRosterWing" };
            left.AddToClassList("ace-left-wing");
            // Alarga o painel esquerdo para evitar truncamento "Devorador de Mu..." e garante respiro acima da barra inferior
            left.style.width = 412;
            left.style.bottom = 100;

            int totalCatalog = PlayableShipCatalog.GetAll().Count;
            var hdr = new VisualElement();
            hdr.AddToClassList("ace-section-hdr");
            var sTitle = new Label(LocalizationCatalog.T($"HANGAR · ARMADA 3D ({totalCatalog} NAVES)", $"HANGAR · 3D ARMADA ({totalCatalog} SHIPS)"));
            sTitle.AddToClassList("ace-section-title");
            _rosterCountLbl = new Label($"3 / {totalCatalog}");
            _rosterCountLbl.AddToClassList("ace-section-meta");
            hdr.Add(sTitle);
            hdr.Add(_rosterCountLbl);
            left.Add(hdr);

            _filterRow = new VisualElement();
            _filterRow.AddToClassList("ace-filter-row");
            _filterButtons.Clear();

            (ShipClassFilter Filter, string Pt, string En)[] filters =
            {
                (ShipClassFilter.All, "TODAS", "ALL"),
                (ShipClassFilter.AnuArmada, "ANU", "ANU"),
                (ShipClassFilter.ArchonArmada, "ARCONTE", "ARCHON"),
                (ShipClassFilter.Interceptor, "CAÇA", "FIGHTER"),
                (ShipClassFilter.HeavyBomber, "PESADA", "HEAVY"),
                (ShipClassFilter.RailArtillery, "RAIL/MÍSS.", "ARTY")
            };
            for (int i = 0; i < filters.Length; i++)
            {
                var f = filters[i].Filter;
                var b = new Button(() =>
                {
                    _activeFilter = f;
                    RefreshRosterList();
                })
                {
                    name = $"AceFilter_{f}",
                    text = LocalizationCatalog.T(filters[i].Pt, filters[i].En)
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
            var right = new VisualElement { name = "AceRightDossierWing" };
            right.AddToClassList("ace-right-wing");

            var hdr = new VisualElement();
            hdr.AddToClassList("ace-dossier-hdr");

            var titleCol = new VisualElement();
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;

            _dosCallsignLbl = new Label("XF-01 · TIER I");
            _dosCallsignLbl.AddToClassList("ace-dossier-callsign");
            _dosNameLbl = new Label(LocalizationCatalog.T("Falcon · Caça Estelar Leve", "Falcon · Light Starfighter"));
            _dosNameLbl.AddToClassList("ace-dossier-name");
            _dosRoleLbl = new Label(LocalizationCatalog.T("CAÇA TÁTICO · MULTIMISSÃO", "TACTICAL FIGHTER · MULTIROLE"));
            _dosRoleLbl.AddToClassList("ace-dossier-role");

            titleCol.Add(_dosCallsignLbl);
            titleCol.Add(_dosNameLbl);
            titleCol.Add(_dosRoleLbl);

            var cpBox = new VisualElement();
            cpBox.AddToClassList("ace-cp-box");
            var cpK = new Label(LocalizationCatalog.T("PODER CP", "COMBAT PWR"));
            cpK.AddToClassList("ace-cp-kicker");
            _dosCpLbl = new Label("0");
            _dosCpLbl.AddToClassList("ace-cp-val");
            cpBox.Add(cpK);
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
            (string Pt, string En, Color Col)[] statDefs =
            {
                ("VELOCIDADE", "SPEED", new Color(0.22f, 0.90f, 1.00f)),
                ("MOBILIDADE", "MOBILITY", new Color(0.32f, 0.98f, 0.72f)),
                ("PODER DE FOGO", "FIREPOWER", new Color(1.00f, 0.42f, 0.30f)),
                ("BLINDAGEM", "ARMOR", new Color(1.00f, 0.76f, 0.28f)),
                ("ESCUDO", "SHIELDING", new Color(0.42f, 0.72f, 1.00f)),
                ("DOBRA QUÂNTICA", "QUANTUM WARP", new Color(0.76f, 0.50f, 1.00f))
            };
            for (int i = 0; i < statDefs.Length; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("ace-stat-row");

                var top = new VisualElement();
                top.AddToClassList("ace-stat-top");
                var nameLbl = new Label(LocalizationCatalog.T(statDefs[i].Pt, statDefs[i].En));
                nameLbl.AddToClassList("ace-stat-name");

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
                fill.style.backgroundColor = statDefs[i].Col;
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
            _specAtkLbl = AddSpecCell(specGrid, LocalizationCatalog.T("ATAQUE", "ATTACK"));
            _specDefLbl = AddSpecCell(specGrid, LocalizationCatalog.T("DEFESA", "DEFENSE"));
            _specHullLbl = AddSpecCell(specGrid, LocalizationCatalog.T("CASCO HP", "HULL HP"));
            _specShieldLbl = AddSpecCell(specGrid, LocalizationCatalog.T("ESCUDO", "SHIELD"));
            _specSpeedLbl = AddSpecCell(specGrid, LocalizationCatalog.T("CRUZEIRO", "CRUISE"));
            _specAgilityLbl = AddSpecCell(specGrid, LocalizationCatalog.T("AGIL. / CRÍT.", "AGIL. / CRIT"));
            dossierScroll.Add(specGrid);

            // Resumo das Habilidades Únicas + Módulos que acompanham a nave selecionada
            var loadoutBox = new VisualElement();
            loadoutBox.AddToClassList("ace-loadout-box");
            var lHdr = new Label(LocalizationCatalog.T("MÓDULOS & HABILIDADES DA NAVE", "SHIP MODULES & SKILLS"));
            lHdr.AddToClassList("ace-stat-name");
            _loadoutSummaryLbl = new Label("—");
            _loadoutSummaryLbl.AddToClassList("ace-loadout-line");
            loadoutBox.Add(lHdr);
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

            _unlockTitleLbl = new Label(LocalizationCatalog.T("COMISSIONAR NO HANGAR", "HANGAR COMMISSIONING"));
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
            var colName = new Label(LocalizationCatalog.T("RECURSO", "RESOURCE"));
            colName.AddToClassList("ace-req-col-k");
            colName.AddToClassList("ace-req-col-name");
            var colPrice = new Label(LocalizationCatalog.T("PREÇO", "PRICE"));
            colPrice.AddToClassList("ace-req-col-k");
            colPrice.AddToClassList("ace-req-col-price");
            var colOwned = new Label(LocalizationCatalog.T("VOCÊ TEM", "YOU HAVE"));
            colOwned.AddToClassList("ace-req-col-k");
            colOwned.AddToClassList("ace-req-col-owned");
            _unlockColsHdr.Add(colName);
            _unlockColsHdr.Add(colPrice);
            _unlockColsHdr.Add(colOwned);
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
            _unlockHintLbl = new Label(LocalizationCatalog.T(
                "Dica: construir a nave equivalente na Frota Orbital também libera este chassi automaticamente.",
                "Tip: building the matching vessel in the Orbital Fleet also unlocks this chassis automatically."));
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
                LocalizationCatalog.T("ABRIR MODAL DE COMISSIONAMENTO", "OPEN COMMISSIONING MODAL"),
                iconSizePx: 14f,
                gapPx: 6f);
            _unlockBox.Add(_unlockOpenModalBtn);

            dossierScroll.Add(_unlockBox);

            right.Add(dossierScroll);

            // Faixa de Reparo da Nave-Mãe & Frota (P0)
            _repairStrip = new VisualElement { name = "AceRepairStrip" };
            _repairStrip.style.flexDirection = FlexDirection.Row;
            _repairStrip.style.alignItems = Align.Center;
            _repairStrip.style.justifyContent = Justify.SpaceBetween;
            _repairStrip.style.flexWrap = Wrap.Wrap;
            _repairStrip.style.paddingLeft = 10; _repairStrip.style.paddingRight = 10;
            _repairStrip.style.paddingTop = 6; _repairStrip.style.paddingBottom = 6;
            _repairStrip.style.marginBottom = 6;
            _repairStrip.style.borderTopLeftRadius = 8; _repairStrip.style.borderTopRightRadius = 8;
            _repairStrip.style.borderBottomLeftRadius = 8; _repairStrip.style.borderBottomRightRadius = 8;
            _repairStrip.style.backgroundColor = new Color(0.18f, 0.09f, 0.04f, 0.90f);
            Color repRim = new Color(1.00f, 0.66f, 0.28f, 0.72f);
            _repairStrip.style.borderTopWidth = 1; _repairStrip.style.borderBottomWidth = 1;
            _repairStrip.style.borderLeftWidth = 1; _repairStrip.style.borderRightWidth = 1;
            _repairStrip.style.borderTopColor = repRim; _repairStrip.style.borderBottomColor = repRim;
            _repairStrip.style.borderLeftColor = repRim; _repairStrip.style.borderRightColor = repRim;
            _repairStrip.style.display = DisplayStyle.None;

            _repairSummaryLbl = new Label("");
            _repairSummaryLbl.style.fontSize = 10;
            _repairSummaryLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _repairSummaryLbl.style.color = new Color(1.00f, 0.86f, 0.62f);
            _repairSummaryLbl.style.marginRight = 6;
            _repairStrip.Add(_repairSummaryLbl);

            var repBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _repairFlagshipBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (_session == null) return;
                var res = _session.RepairFlagshipStructuralDamage();
                SetFeedback(LocalizationCatalog.TranslateText(res.Message ?? "", GameSettingsManager.CurrentLanguage), !res.Ok);
                RefreshAll(triggerSweep: false);
            }) { name = "AceRepairFlagshipBtn" };
            _repairFlagshipBtn.style.height = 26; _repairFlagshipBtn.style.fontSize = 9;
            _repairFlagshipBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _repairFlagshipBtn.style.marginRight = 4;
            _repairFlagshipBtn.style.backgroundColor = new Color(0.56f, 0.30f, 0.08f, 0.96f);
            _repairFlagshipBtn.style.color = new Color(1.00f, 0.95f, 0.80f);
            repBtns.Add(_repairFlagshipBtn);

            _repairFleetBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (_session == null) return;
                var res = _session.RepairEntireFleetInHangar();
                SetFeedback(LocalizationCatalog.TranslateText(res.Message ?? "", GameSettingsManager.CurrentLanguage), !res.Ok);
                RefreshAll(triggerSweep: false);
            }) { name = "AceRepairFleetBtn" };
            _repairFleetBtn.style.height = 26; _repairFleetBtn.style.fontSize = 9;
            _repairFleetBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _repairFleetBtn.style.backgroundColor = new Color(0.10f, 0.44f, 0.32f, 0.96f);
            _repairFleetBtn.style.color = new Color(0.84f, 1.00f, 0.94f);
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
            _commKickerLbl = new Label(LocalizationCatalog.T("COMISSIONAMENTO DE NAVE NO HANGAR", "HANGAR VESSEL COMMISSIONING"));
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
            var thRes = new Label(LocalizationCatalog.T("RECURSO", "RESOURCE"));
            thRes.AddToClassList("ace-comm-th");
            thRes.AddToClassList("ace-comm-th-res");
            var thPrice = new Label(LocalizationCatalog.T("PREÇO", "PRICE"));
            thPrice.AddToClassList("ace-comm-th");
            thPrice.AddToClassList("ace-comm-th-price");
            var thOwned = new Label(LocalizationCatalog.T("VOCÊ TEM", "YOU HAVE"));
            thOwned.AddToClassList("ace-comm-th");
            thOwned.AddToClassList("ace-comm-th-owned");
            var thStatus = new Label(LocalizationCatalog.T("SALDO", "STATUS"));
            thStatus.AddToClassList("ace-comm-th");
            thStatus.AddToClassList("ace-comm-th-status");
            _commTableHdr.Add(thRes);
            _commTableHdr.Add(thPrice);
            _commTableHdr.Add(thOwned);
            _commTableHdr.Add(thStatus);
            _commModal.Add(_commTableHdr);

            // 4 Linhas da Tabela Organizada com Ícones PNG Reais + Barras de Progresso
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
                text = LocalizationCatalog.T("FECHAR", "CLOSE")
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

        private static Label AddSpecCell(VisualElement grid, string key)
        {
            var cell = new VisualElement();
            cell.AddToClassList("ace-spec-cell");
            var k = new Label(key);
            k.AddToClassList("ace-spec-k");
            var v = new Label("0");
            v.AddToClassList("ace-spec-v");
            cell.Add(k);
            cell.Add(v);
            grid.Add(cell);
            return v;
        }

        private void BuildBottomLaunchBar()
        {
            var bottom = new VisualElement { name = "AceBottomLaunchBar" };
            bottom.AddToClassList("ace-bottom-bar");
            // Garante altura segura e respiro inferior para a barra de botões de câmera nunca cortar na borda de baixo
            bottom.style.height = 84;
            bottom.style.bottom = 4;
            bottom.style.paddingTop = 6;
            bottom.style.paddingBottom = 8;
            bottom.style.overflow = Overflow.Visible;

            var camRow = new VisualElement();
            camRow.AddToClassList("ace-cam-controls");
            _camPresetBtns.Clear();

            var camDock = new VisualElement { name = "AceCamDock" };
            camDock.AddToClassList("ace-cam-dock");

            (AceShipCameraPreset Preset, string Pt, string En)[] cams =
            {
                (AceShipCameraPreset.HeroThreeQuarter, "[1] HERO 3/4", "[1] HERO 3/4"),
                (AceShipCameraPreset.SideProfile, "[2] PERFIL", "[2] PROFILE"),
                (AceShipCameraPreset.TopTactical, "[3] TOPO", "[3] TOP"),
                (AceShipCameraPreset.AfterburnerRear, "[4] TURBINAS", "[4] ENGINES")
            };
            for (int i = 0; i < cams.Length; i++)
            {
                var p = cams[i].Preset;
                var b = new Button(() => SetCameraPreset(p))
                {
                    name = $"AceCamPreset_{p}",
                    text = LocalizationCatalog.T(cams[i].Pt, cams[i].En)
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
                LocalizationCatalog.T("GIRO [R]", "SPIN [R]"),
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
                text = LocalizationCatalog.T("✦ SELECIONAR NAVE", "✦ SELECT AIRCRAFT")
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
                LocalizationCatalog.T("DECOLAR PARA O ESPAÇO 3D", "LAUNCH INTO 3D SPACE"),
                iconSizePx: 22f,
                gapPx: 9f);
            ctaRow.Add(_primaryCtaBtn);

            bottom.Add(ctaRow);
            _backdrop.Add(bottom);
        }

        private void RefreshAll(bool triggerSweep)
        {
            if (!_built) return;
            var hangar = _session?.Hangar;
            if (hangar != null) PlayableShipCatalog.EnsureInitialized(hangar);

            var activeShip = PlayableShipCatalog.GetActiveShip(hangar);
            var inspected = PlayableShipCatalog.Get(_inspectedShipId);
            bool unlocked = PlayableShipCatalog.IsUnlocked(hangar, inspected.ShipId);

            // Top bar telemetry
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            if (_activeShipPillLbl != null)
                _activeShipPillLbl.text = isPt ? $"ATIVA: {activeShip.Callsign}" : $"ACTIVE: {activeShip.Callsign}";
            if (_resGoldLbl != null)
                _resGoldLbl.text = $"{(_session?.Inventory?.Gold ?? 0):N0}";
            if (_resMetalsLbl != null)
                _resMetalsLbl.text = $"{(_session?.ResourceMine?.Metals ?? 0):N0}";
            if (_resMineralsLbl != null)
                _resMineralsLbl.text = $"{(_session?.ResourceMine?.Minerals ?? 0):N0}";
            if (_resOrganicLbl != null)
                _resOrganicLbl.text = $"{(_session?.ResourceMine?.OrganicMatter ?? 0):N0}";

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
                    if (_lockedBayTitleLbl != null)
                        _lockedBayTitleLbl.text = $"{inspected.Callsign} · {(isPt ? "BLOQUEADA" : "LOCKED")}";
                    if (_lockedBayDescLbl != null)
                    {
                        bool storyLocked = IsShipStoryLocked(inspected);
                        _lockedBayDescLbl.text = storyLocked
                            ? (isPt
                                ? $"Complete {inspected.RequiredCosmicStoryActLabelPt} no Modo História Cósmico para revelar este chassi 3D."
                                : $"Complete {inspected.RequiredCosmicStoryActLabelEn} in Cosmic Story Mode to reveal this 3D chassis.")
                            : (isPt
                                ? "Comissione esta aeronave no Hangar para liberar e visualizar o chassi 3D."
                                : "Commission this aircraft in the Hangar to unlock and view its 3D chassis.");
                    }
                }
            }
        }

        private void RefreshRosterList()
        {
            foreach (var kv in _filterButtons)
            {
                kv.Value.EnableInClassList("ace-filter-chip--active", kv.Key == _activeFilter);
            }

            if (_rosterScroll == null) return;
            _rosterScroll.Clear();
            _visibleShips.Clear();

            var hangar = _session?.Hangar;
            var activeShip = PlayableShipCatalog.GetActiveShip(hangar);
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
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
                csBox.style.width = 54;
                csBox.style.marginRight = 8;
                var csLbl = new Label(def.Callsign);
                csLbl.AddToClassList("ace-card-callsign");
                csLbl.style.color = new Color(def.AccentR, def.AccentG, def.AccentB, 1f);
                var tierLbl = new Label(new string('★', Mathf.Clamp(def.Tier, 1, 5)));
                tierLbl.AddToClassList("ace-card-tier");
                csBox.Add(csLbl);
                csBox.Add(tierLbl);

                var body = new VisualElement();
                body.AddToClassList("ace-card-body");
                var nLbl = new Label(isPt ? def.NamePt : def.NameEn);
                nLbl.AddToClassList("ace-card-name");
                nLbl.style.fontSize = 11.5f;
                nLbl.style.whiteSpace = WhiteSpace.Normal;
                var rLbl = new Label(isPt ? def.RoleTagPt : def.RoleTagEn);
                rLbl.AddToClassList("ace-card-role");
                body.Add(nLbl);
                body.Add(rLbl);

                var badge = new Label(
                    isActive ? (isPt ? "✦ ATIVA" : "✦ ACTIVE") :
                    isUnlocked ? (isPt ? "PRONTA" : "READY") :
                    (isPt ? "BLOQ." : "LOCK"));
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
        }

        private void RefreshDossier(PlayableShipDefinition inspected, PlayableShipDefinition activeShip, bool unlocked)
        {
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string rarityTag = inspected.Rarity switch
            {
                EquipmentRarityTier.Unique => isPt ? "ÚNICA" : "UNIQUE",
                EquipmentRarityTier.UltraLegendary => isPt ? "ULTRA LENDÁRIA" : "ULTRA LEGENDARY",
                EquipmentRarityTier.Legendary => isPt ? "LENDÁRIA" : "LEGENDARY",
                EquipmentRarityTier.Epic => isPt ? "ÉPICA" : "EPIC",
                EquipmentRarityTier.Rare => isPt ? "RARA" : "RARE",
                _ => isPt ? "PADRÃO" : "STANDARD"
            };

            if (_dosCallsignLbl != null)
                _dosCallsignLbl.text = $"{inspected.Callsign} · TIER {inspected.Tier} · {rarityTag}";
            if (_dosNameLbl != null)
                _dosNameLbl.text = isPt ? inspected.NamePt : inspected.NameEn;
            if (_dosRoleLbl != null)
                _dosRoleLbl.text = isPt ? inspected.RoleTagPt : inspected.RoleTagEn;
            if (_dosBriefingLbl != null)
                _dosBriefingLbl.text = isPt ? inspected.BriefingPt : inspected.BriefingEn;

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
                    skillList += (s > 0 ? " · " : "") + $"[SHIFT+{shipSkills[s].KeySlot}] {shipSkills[s].GetName(!isPt)}";
                _loadoutSummaryLbl.text = LocalizationCatalog.T(
                    $"{shipSkills.Count} HABILIDADES ÚNICAS:\n",
                    $"{shipSkills.Count} UNIQUE SKILLS:\n",
                    GameSettingsManager.CurrentLanguage) + skillList;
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
                            ? (isPt ? "HISTÓRIA" : "STORY")
                            : (canAfford
                                ? (isPt ? "PRONTO" : "READY")
                                : (isPt ? $"FALTAM {shortCount}" : $"{shortCount} SHORT"));
                    }

                    if (storyLocked)
                    {
                        if (_unlockColsHdr != null) _unlockColsHdr.style.display = DisplayStyle.None;
                        if (_unlockRowsHost != null) _unlockRowsHost.style.display = DisplayStyle.None;
                        if (_unlockCostsLbl != null)
                        {
                            _unlockCostsLbl.style.display = DisplayStyle.Flex;
                            _unlockCostsLbl.text = isPt
                                ? $"Modo História Cósmico: Complete {inspected.RequiredCosmicStoryActLabelPt}"
                                : $"Cosmic Story Mode: Complete {inspected.RequiredCosmicStoryActLabelEn}";
                        }
                        if (_unlockHintLbl != null)
                        {
                            _unlockHintLbl.text = isPt
                                ? "Conclua este ato no Modo História Cósmico para liberar a nave no Hangar."
                                : "Complete this Cosmic Story Mode act to unlock this vessel in the Hangar.";
                        }
                    }
                    else
                    {
                        if (_unlockColsHdr != null) _unlockColsHdr.style.display = DisplayStyle.Flex;
                        if (_unlockRowsHost != null) _unlockRowsHost.style.display = DisplayStyle.Flex;
                        if (_unlockCostsLbl != null) _unlockCostsLbl.style.display = DisplayStyle.None;

                        ApplyResourceLedgerRows(_inlineReqRows, entries, isPt, isModal: false);

                        if (_unlockHintLbl != null)
                        {
                            _unlockHintLbl.text = isPt
                                ? "Dica: construir a nave equivalente na Frota Orbital também libera este chassi automaticamente."
                                : "Tip: building the matching vessel in the Orbital Fleet also unlocks this chassis automatically.";
                        }
                    }

                    if (_unlockOpenModalBtn != null)
                    {
                        string btnLabel = storyLocked
                            ? (isPt ? "VER REQUISITOS DA HISTÓRIA" : "VIEW STORY REQUIREMENTS")
                            : (canAfford
                                ? (isPt ? $"COMISSIONAR {inspected.Callsign} AGORA" : $"COMMISSION {inspected.Callsign} NOW")
                                : (isPt ? "ABRIR MODAL DE CUSTOS" : "OPEN COST BREAKDOWN"));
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
            var lang = GameSettingsManager.CurrentLanguage;
            int dmgPct = Mathf.Clamp(_session.Hangar.FlagshipStructuralDamagePercent, 0, 100);
            var (allMet, allSov, damagedCount, includesFlagship) = _session.Hangar.GetFullFleetRepairSummary();
            bool needsAny = dmgPct > 0 || damagedCount > 0;
            _repairStrip.style.display = needsAny ? DisplayStyle.Flex : DisplayStyle.None;
            if (!needsAny) return;

            string repairIcon = Resources.Load<Texture2D>("Textures/UI/SpaceCombat/Icons/icon_space_repair") != null
                ? "Textures/UI/SpaceCombat/Icons/icon_space_repair"
                : "Textures/UI/PlanetaryConquest/Icons/icon_pc_repair";

            if (_repairSummaryLbl != null)
            {
                _repairSummaryLbl.text = LocalizationCatalog.T(
                    $"Nave-Mãe: {100 - dmgPct}% · Naves danificadas: {damagedCount}",
                    $"MotherShip: {100 - dmgPct}% · Damaged ships: {damagedCount}", lang);
            }
            if (_repairFlagshipBtn != null)
            {
                if (dmgPct > 0)
                {
                    var (fMet, fSov) = _session.Hangar.GetFlagshipRepairCost();
                    _repairFlagshipBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(_repairFlagshipBtn, repairIcon,
                        LocalizationCatalog.T($"REPARAR NM ({fMet}M+{fSov:N0})", $"REPAIR MS ({fMet}M+{fSov:N0})", lang), 12f, 4f);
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
                        LocalizationCatalog.T($"REPARAR FROTA ({allMet}M+{allSov:N0})", $"REPAIR FLEET ({allMet}M+{allSov:N0})", lang), 12f, 4f);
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
                && (_session?.CosmicStory == null || !_session.CosmicStory.IsActCompleted(def.RequiredCosmicStoryActId));
        }

        private static int CountShortEntries(CommissionResourceEntry[] entries)
        {
            int count = 0;
            if (entries == null) return 0;
            for (int i = 0; i < entries.Length; i++)
                if (!entries[i].IsSufficient) count++;
            return count;
        }

        private static void ApplyResourceLedgerRows(ResourceLedgerRowWidgets[] rows, CommissionResourceEntry[] entries, bool isPt, bool isModal)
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
                {
                    row.NameLbl.text = !isModal && e.Key == "sob"
                        ? (isPt ? "Soberanos" : "Sovereigns")
                        : (isPt ? e.NamePt : e.NameEn);
                }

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
                            ? LocalizationCatalog.T($"REQUISITO DE HISTÓRIA · {inspected.Callsign}", $"STORY LOCKED · {inspected.Callsign}")
                            : LocalizationCatalog.T(
                                $"CONSTRUIR {inspected.Callsign} ({inspected.UnlockSovereigns:N0} SOB)",
                                $"COMMISSION {inspected.Callsign} ({inspected.UnlockSovereigns:N0} SOB)"),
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
                    _secondaryCtaBtn.text = LocalizationCatalog.T(
                        $"✦ SELECIONAR {inspected.Callsign}",
                        $"✦ SELECT {inspected.Callsign}");
                }
                if (_primaryCtaBtn != null)
                {
                    CosmicUi.SetButtonIconAndText(
                        _primaryCtaBtn,
                        CosmicUi.IconUiLaunchShip,
                        LocalizationCatalog.T(
                            $"EQUIPAR {inspected.Callsign} & DECOLAR",
                            $"EQUIP {inspected.Callsign} & LAUNCH"),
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
                        LocalizationCatalog.T(
                            $"DECOLAR COM {inspected.Callsign}!",
                            $"LAUNCH IN {inspected.Callsign}!"),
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
            var res = _session.SelectPilotShip(_inspectedShipId);
            SetFeedback(res.Message, isError: !res.Ok);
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
                    SetFeedback(sel.Message, isError: true);
                    return;
                }
                _onActiveShipChanged?.Invoke(_session.GetActivePilotShip());
            }

            Hide();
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

            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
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
                    ? (isPt ? "COMISSIONAMENTO BLOQUEADO POR HISTÓRIA" : "STORY-LOCKED COMMISSIONING")
                    : (canAfford
                        ? (isPt ? "PRONTO PARA COMISSIONAR NO HANGAR" : "READY FOR HANGAR COMMISSIONING")
                        : (isPt ? "RECURSOS INSUFICIENTES PARA COMISSIONAR" : "INSUFFICIENT RESOURCES TO COMMISSION"));
            }

            if (_commShipNameLbl != null)
                _commShipNameLbl.text = $"{def.Callsign} — {(isPt ? def.NamePt : def.NameEn)}";

            if (_commShipMetaLbl != null)
            {
                var loadout = _session?.GetOrCreateMothershipLoadout();
                var previewStats = PlayableShipCatalog.ApplyHullModifiers(MothershipLoadoutSystem.ComputeStats(loadout), def);
                string role = isPt ? def.RoleTagPt : def.RoleTagEn;
                _commShipMetaLbl.text = $"TIER {def.Tier} · {role} · {previewStats.CombatPower:N0} CP";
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
                {
                    _commBannerLbl.text = isPt
                        ? $"Requisito de Campanha: conclua {def.RequiredCosmicStoryActLabelPt} no Modo História Cósmico."
                        : $"Campaign Requirement: complete {def.RequiredCosmicStoryActLabelEn} in Cosmic Story Mode.";
                }
                else if (canAfford)
                {
                    _commBannerLbl.text = isPt
                        ? $"Todos os recursos estão disponíveis! Confirme para comissionar e equipar {def.Callsign} imediatamente no Hangar."
                        : $"All required resources are available! Confirm to commission and equip {def.Callsign} immediately in the Hangar.";
                }
                else
                {
                    _commBannerLbl.text = isPt
                        ? $"Faltam {shortCount} de {entries.Length} recursos para comissionar {def.Callsign}. Confira preço vs. saldo:"
                        : $"Missing {shortCount} of {entries.Length} resources to commission {def.Callsign}. Check price vs. balance:";
                }
            }

            if (_commTableHdr != null)
                _commTableHdr.style.display = storyLocked ? DisplayStyle.None : DisplayStyle.Flex;
            if (_commRowsHost != null)
                _commRowsHost.style.display = storyLocked ? DisplayStyle.None : DisplayStyle.Flex;

            if (!storyLocked)
                ApplyResourceLedgerRows(_modalReqRows, entries, isPt, isModal: true);

            if (_commTipLbl != null)
            {
                _commTipLbl.text = storyLocked
                    ? (isPt
                        ? "Dica: avance na campanha espacial no Terminal de História Cósmica para liberar os chassis lendários."
                        : "Tip: advance the space campaign at the Cosmic Story Terminal to unlock legendary hulls.")
                    : (isPt
                        ? "Dica: você pode coletar Metais, Minerais e Orgânica em missões, minas planetárias ou construir a nave equivalente na Frota Orbital."
                        : "Tip: gather Metals, Minerals, and Organic Matter from missions and planetary mines, or build the matching vessel in the Orbital Fleet.");
            }

            if (_commFleetOrStoryBtn != null)
            {
                bool showStoryBtn = storyLocked && _onOpenCosmicStory != null;
                bool showFleetBtn = !storyLocked && !canAfford && _onOpenFleetBuilder != null;
                _commFleetOrStoryBtn.style.display = (showStoryBtn || showFleetBtn) ? DisplayStyle.Flex : DisplayStyle.None;
                if (showStoryBtn)
                    _commFleetOrStoryBtn.text = isPt ? "ABRIR MODO HISTÓRIA" : "OPEN STORY MODE";
                else if (showFleetBtn)
                    _commFleetOrStoryBtn.text = isPt ? "ABRIR FROTA ORBITAL" : "OPEN ORBITAL FLEET";
            }

            if (_commCloseBtn != null)
            {
                _commCloseBtn.text = canAfford
                    ? (isPt ? "CANCELAR" : "CANCEL")
                    : (isPt ? "FECHAR" : "CLOSE");
            }

            if (_commConfirmBtn != null)
            {
                _commConfirmBtn.style.display = canAfford ? DisplayStyle.Flex : DisplayStyle.None;
                if (canAfford)
                {
                    CosmicUi.SetButtonIconAndText(
                        _commConfirmBtn,
                        IconCommissionForgePath,
                        isPt ? $"CONFIRMAR COMISSIONAMENTO ({def.Callsign})" : $"CONFIRM COMMISSIONING ({def.Callsign})",
                        iconSizePx: 18f,
                        gapPx: 8f);
                }
            }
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
            if (_session == null || string.IsNullOrEmpty(_commissionModalShipId))
                return new PlayableShipActionResult { Ok = false, Message = "No ship selected." };

            var res = _session.UnlockPilotShip(_commissionModalShipId, autoSelect: true);
            SetFeedback(res.Message, isError: !res.Ok);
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
                _standalonePs = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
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

        private void OnDestroy()
        {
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
    }
}
