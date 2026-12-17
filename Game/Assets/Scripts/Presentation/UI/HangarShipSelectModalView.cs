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
        private Label _unlockCostsLbl;
        private Label _unlockHintLbl;
        private Label _feedbackLbl;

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
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public string InspectedShipId => _inspectedShipId;
        public HangarShipSelect3DStage Stage3D => _stage3D;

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

            if (_session != null)
            {
                if (_session.Hangar == null) _session.Hangar = new HangarFleetManager();
                PlayableShipCatalog.EnsureInitialized(_session.Hangar);
            }

            string initialId = !string.IsNullOrEmpty(preselectShipId) && PlayableShipCatalog.TryGetExact(preselectShipId) != null
                ? preselectShipId
                : (_session != null ? _session.GetActivePilotShip().ShipId : PlayableShipCatalog.DefaultShipId);

            _activeFilter = ShipClassFilter.All;
            _inspectedShipId = initialId;
            SetFeedback(LocalizationCatalog.T(
                "Arraste sobre a nave para girar em 360° · Scroll para Zoom · [1–4] Câmeras · [↑/↓] Trocar Nave.",
                "Drag over the aircraft to orbit 360° · Scroll to Zoom · [1–4] Cameras · [↑/↓] Switch Aircraft."), isError: false);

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

            // 3. Vinhetas laterais sutis + Retícula vetorial Ace Combat Painter2D
            var vigL = new VisualElement { pickingMode = PickingMode.Ignore };
            vigL.AddToClassList("ace-vignette-left");
            _backdrop.Add(vigL);

            var vigR = new VisualElement { pickingMode = PickingMode.Ignore };
            vigR.AddToClassList("ace-vignette-right");
            _backdrop.Add(vigR);

            _reticleOverlay = new AceTacticalReticleElement { name = "AceTacticalReticle" };
            _reticleOverlay.AddToClassList("ace-reticle-layer");
            _backdrop.Add(_reticleOverlay);

            // 4. Barra Superior de Comando
            BuildTopCommandBar();

            // 5. Asa Esquerda: Lista Ace Combat das 8 Naves
            BuildLeftRosterWing();

            // 6. Asa Direita: Dossiê Técnico + Barras Comparativas Ace Combat
            BuildRightDossierWing();

            // 7. Barra Inferior: Câmeras 3D + CTAs de Seleção & Decolagem
            BuildBottomLaunchBar();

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

            var title = new Label(LocalizationCatalog.T("SELEÇÃO DE NAVE ESTELAR", "STARFIGHTER SELECTION"));
            title.AddToClassList("ace-title");

            _activeShipPillLbl = new Label("ATIVA: XF-01");
            _activeShipPillLbl.AddToClassList("ace-card-badge");
            _activeShipPillLbl.AddToClassList("ace-card-badge--active");
            _activeShipPillLbl.style.marginLeft = 12;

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
            _resMetalsLbl = AddResourcePill(resStrip, LocalizationCatalog.T("METAIS", "METALS"), null, false);
            _resMineralsLbl = AddResourcePill(resStrip, LocalizationCatalog.T("MINERAIS", "MINERALS"), null, false);
            _resOrganicLbl = AddResourcePill(resStrip, LocalizationCatalog.T("ORGÂNICA", "ORGANIC"), null, false);
            _fleetCountLbl = AddResourcePill(resStrip, LocalizationCatalog.T("FROTA", "FLEET"), "ace-res-val--cyan", true);
            topBar.Add(resStrip);

            // Botões de navegação rápida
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
                    name = "AceBtnOpenEquipment",
                    text = LocalizationCatalog.T("⚙ EQUIPAR MÓDULOS", "⚙ SHIP MODULES")
                };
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
                    name = "AceBtnOpenForge",
                    text = LocalizationCatalog.T("🔥 FORJA ESPACIAL", "🔥 SHIP FORGE")
                };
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
                    name = "AceBtnOpenFleetBuilder",
                    text = LocalizationCatalog.T("🚀 ESTALEIRO / FROTA", "🚀 FLEET BUILDER")
                };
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
                    text = LocalizationCatalog.T("✦ MODO HISTÓRIA", "✦ COSMIC STORY")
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
            var left = new VisualElement { name = "AceLeftRosterWing" };
            left.AddToClassList("ace-left-wing");

            var hdr = new VisualElement();
            hdr.AddToClassList("ace-section-hdr");
            var sTitle = new Label(LocalizationCatalog.T("HANGAR · ARMADA 3D (19 NAVES)", "HANGAR · 3D ARMADA (19 SHIPS)"));
            sTitle.AddToClassList("ace-section-title");
            _rosterCountLbl = new Label("3 / 19");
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
            _dosNameLbl = new Label("Falcon · Caça Estelar Leve");
            _dosNameLbl.AddToClassList("ace-dossier-name");
            _dosRoleLbl = new Label("CAÇA TÁTICO · MULTIMISSÃO");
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

            _dosBriefingLbl = new Label("");
            _dosBriefingLbl.AddToClassList("ace-briefing");
            right.Add(_dosBriefingLbl);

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
            right.Add(statsPanel);

            // Grade de Especificações Reais no Espaço 3D (Chassi + 4 Módulos Equipados)
            var specGrid = new VisualElement();
            specGrid.AddToClassList("ace-specs-grid");
            _specAtkLbl = AddSpecCell(specGrid, LocalizationCatalog.T("ATAQUE", "ATTACK"));
            _specDefLbl = AddSpecCell(specGrid, LocalizationCatalog.T("DEFESA", "DEFENSE"));
            _specHullLbl = AddSpecCell(specGrid, LocalizationCatalog.T("CASCO HP", "HULL HP"));
            _specShieldLbl = AddSpecCell(specGrid, LocalizationCatalog.T("ESCUDO", "SHIELD"));
            _specSpeedLbl = AddSpecCell(specGrid, LocalizationCatalog.T("CRUZEIRO", "CRUISE"));
            _specAgilityLbl = AddSpecCell(specGrid, LocalizationCatalog.T("AGIL. / CRÍT.", "AGIL. / CRIT"));
            right.Add(specGrid);

            // Resumo dos 4 Módulos instalados que acompanham a nave selecionada
            var loadoutBox = new VisualElement();
            loadoutBox.AddToClassList("ace-loadout-box");
            var lHdr = new Label(LocalizationCatalog.T("MÓDULOS INSTALADOS (TRANSFEREM PARA A NAVE ATIVA)", "INSTALLED MODULES (CARRY OVER TO ACTIVE SHIP)"));
            lHdr.AddToClassList("ace-stat-name");
            _loadoutSummaryLbl = new Label("—");
            _loadoutSummaryLbl.AddToClassList("ace-loadout-line");
            loadoutBox.Add(lHdr);
            loadoutBox.Add(_loadoutSummaryLbl);
            right.Add(loadoutBox);

            // Caixa de Requisitos de Desbloqueio (visível apenas para naves bloqueadas)
            _unlockBox = new VisualElement { name = "AceUnlockRequirementsBox" };
            _unlockBox.AddToClassList("ace-unlock-box");
            var uTitle = new Label(LocalizationCatalog.T("🔒 REQUISITOS PARA COMISSIONAR NO HANGAR", "🔒 HANGAR COMMISSIONING REQUIREMENTS"));
            uTitle.AddToClassList("ace-unlock-title");
            _unlockCostsLbl = new Label("");
            _unlockCostsLbl.AddToClassList("ace-unlock-costs");
            _unlockHintLbl = new Label(LocalizationCatalog.T(
                "Dica: construir a nave equivalente na Frota Orbital também libera este chassi automaticamente.",
                "Tip: building the matching vessel in the Orbital Fleet also unlocks this chassis automatically."));
            _unlockHintLbl.AddToClassList("ace-unlock-hint");
            _unlockBox.Add(uTitle);
            _unlockBox.Add(_unlockCostsLbl);
            _unlockBox.Add(_unlockHintLbl);
            right.Add(_unlockBox);

            _feedbackLbl = new Label("");
            _feedbackLbl.AddToClassList("ace-feedback-lbl");
            right.Add(_feedbackLbl);

            _backdrop.Add(right);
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

            var camRow = new VisualElement();
            camRow.AddToClassList("ace-cam-controls");
            _camPresetBtns.Clear();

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
                camRow.Add(b);
            }

            _autoSpinBtn = new Button(ToggleAutoSpin)
            {
                name = "AceCamAutoSpinBtn",
                text = LocalizationCatalog.T("⟳ GIRO [R]", "⟳ SPIN [R]")
            };
            _autoSpinBtn.AddToClassList("ace-cam-btn");
            camRow.Add(_autoSpinBtn);

            _camTelemetryLbl = new Label("HDG 326° · PITCH +13° · ZOOM 1.0×");
            _camTelemetryLbl.AddToClassList("ace-cam-telemetry");
            camRow.Add(_camTelemetryLbl);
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
                name = "AceBtnPrimaryLaunchOrUnlock",
                text = LocalizationCatalog.T("🚀 DECOLAR PARA O ESPAÇO 3D", "🚀 LAUNCH INTO 3D SPACE")
            };
            _primaryCtaBtn.AddToClassList("ace-cta-launch");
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
                var rLbl = new Label(isPt ? def.RoleTagPt : def.RoleTagEn);
                rLbl.AddToClassList("ace-card-role");
                body.Add(nLbl);
                body.Add(rLbl);

                var badge = new Label(
                    isActive ? (isPt ? "✦ ATIVA" : "✦ ACTIVE") :
                    isUnlocked ? (isPt ? "PRONTA" : "READY") :
                    (isPt ? "🔒 BLOQ." : "🔒 LOCK"));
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
                    skillList += (s > 0 ? " · " : "") + $"[{shipSkills[s].KeySlot}] {shipSkills[s].GetName(!isPt)}";
                _loadoutSummaryLbl.text = (isPt ? $"✦ {shipSkills.Count} HABILIDADES ÚNICAS:\n" : $"✦ {shipSkills.Count} UNIQUE SKILLS:\n") + skillList;
            }

            if (_unlockBox != null)
            {
                _unlockBox.style.display = unlocked ? DisplayStyle.None : DisplayStyle.Flex;
                if (!unlocked && _unlockCostsLbl != null)
                {
                    bool storyLocked = !string.IsNullOrEmpty(inspected.RequiredCosmicStoryActId)
                        && (_session?.CosmicStory == null || !_session.CosmicStory.IsActCompleted(inspected.RequiredCosmicStoryActId));
                    if (storyLocked)
                    {
                        _unlockCostsLbl.text = isPt
                            ? $"🔒 Modo História Cósmico: Complete {inspected.RequiredCosmicStoryActLabelPt}"
                            : $"🔒 Cosmic Story Mode: Complete {inspected.RequiredCosmicStoryActLabelEn}";
                        _unlockCostsLbl.style.color = new Color(1.00f, 0.72f, 0.42f);
                    }
                    else
                    {
                        bool canAfford = PlayableShipCatalog.CanAffordUnlock(inspected, _session?.ResourceMine, _session?.Inventory);
                        _unlockCostsLbl.text = isPt
                            ? $"{inspected.UnlockSovereigns:N0} SOB  ·  {inspected.UnlockMetals} Metais  ·  {inspected.UnlockMinerals} Minerais  ·  {inspected.UnlockOrganic} Orgânica"
                            : $"{inspected.UnlockSovereigns:N0} SOB  ·  {inspected.UnlockMetals} Metals  ·  {inspected.UnlockMinerals} Minerals  ·  {inspected.UnlockOrganic} Organic";
                        _unlockCostsLbl.style.color = canAfford
                            ? new Color(0.56f, 1.00f, 0.72f)
                            : new Color(1.00f, 0.70f, 0.56f);
                    }
                }
            }
        }

        private void RefreshActionButtons(PlayableShipDefinition inspected, PlayableShipDefinition activeShip, bool unlocked)
        {
            bool isActive = string.Equals(inspected.ShipId, activeShip.ShipId, StringComparison.OrdinalIgnoreCase);

            if (!unlocked)
            {
                bool canAfford = PlayableShipCatalog.CanAffordUnlock(inspected, _session?.ResourceMine, _session?.Inventory);
                if (_secondaryCtaBtn != null) _secondaryCtaBtn.style.display = DisplayStyle.None;
                if (_primaryCtaBtn != null)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T(
                        $"🔓 CONSTRUIR {inspected.Callsign} ({inspected.UnlockSovereigns:N0} SOB)",
                        $"🔓 COMMISSION {inspected.Callsign} ({inspected.UnlockSovereigns:N0} SOB)");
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
                    _primaryCtaBtn.text = LocalizationCatalog.T(
                        $"🚀 EQUIPAR {inspected.Callsign} & DECOLAR",
                        $"🚀 EQUIP {inspected.Callsign} & LAUNCH");
                    _primaryCtaBtn.RemoveFromClassList("ace-cta-launch--disabled");
                }
            }
            else
            {
                if (_secondaryCtaBtn != null) _secondaryCtaBtn.style.display = DisplayStyle.None;
                if (_primaryCtaBtn != null)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T(
                        $"🚀 DECOLAR COM {inspected.Callsign}!",
                        $"🚀 LAUNCH IN {inspected.Callsign}!");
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
                _autoSpinBtn.EnableInClassList("ace-cam-btn--active", _stage3D.AutoSpinEnabled);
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
                var res = _session.UnlockPilotShip(inspected.ShipId, autoSelect: true);
                SetFeedback(res.Message, isError: !res.Ok);
                if (res.Ok)
                {
                    _stage3D?.TriggerIgnitionPulse();
                    _onActiveShipChanged?.Invoke(_session.GetActivePilotShip());
                    RefreshAll(triggerSweep: false);
                }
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

        private void SetFeedback(string message, bool isError)
        {
            if (_feedbackLbl == null) return;
            _feedbackLbl.text = message ?? "";
            _feedbackLbl.EnableInClassList("ace-feedback-lbl--err", isError);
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
