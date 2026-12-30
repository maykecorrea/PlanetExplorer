using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum CosmicPlasmaBarTheme
    {
        CyanIon = 0,
        SolarOverdrive = 1,
        CosmicWarp = 2,
        CriticalCrimson = 3,
        EmeraldOrbit = 4
    }

    /// <summary>
    /// Barra de energia/velocidade next-gen AAA combinando:
    /// - Moldura esculpida metálica/ciano (<c>hud_frame_space_bar_bezel</c>);
    /// - Motor Painter2D animado (60 FPS, zero GC) com camadas de plasma luminoso,
    ///   faixas diagonais holográficas correndo em fluxo contínuo, brilho incandescente na ponta,
    ///   reflexo vítreo superior e marcadores táticos de escala.
    /// </summary>
    public sealed class CosmicPlasmaBarElement : VisualElement
    {
        private readonly VisualElement _chamber;
        private readonly VisualElement _canvas;
        private readonly VisualElement _bezel;
        private readonly Label _centerLabel;

        private float _targetFill01;
        private float _displayFill01;
        private float _phase;
        private float _pulse;
        private CosmicPlasmaBarTheme _theme = CosmicPlasmaBarTheme.CyanIon;
        private bool _infiniteWarpMode;

        public CosmicPlasmaBarElement(Texture2D bezelTex, bool large = false, bool showCenterText = false)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("pd-sp-bar-shell");
            if (large) AddToClassList("pd-sp-bar-shell--large");

            _chamber = new VisualElement { pickingMode = PickingMode.Ignore };
            _chamber.AddToClassList("pd-sp-bar-chamber");
            Add(_chamber);

            _canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            _canvas.AddToClassList("pd-sp-bar-canvas");
            _canvas.generateVisualContent += OnDrawPlasma;
            _chamber.Add(_canvas);

            _bezel = new VisualElement { pickingMode = PickingMode.Ignore };
            _bezel.AddToClassList("pd-sp-bar-bezel");
            if (bezelTex != null)
                _bezel.style.backgroundImage = new StyleBackground(bezelTex);
            Add(_bezel);

            if (showCenterText)
            {
                _centerLabel = new Label("") { pickingMode = PickingMode.Ignore };
                _centerLabel.AddToClassList("pd-sp-bar-center-val");
                Add(_centerLabel);
            }
        }

        public void SetState(float fill01, CosmicPlasmaBarTheme theme, bool infiniteWarp = false, string centerText = null)
        {
            _targetFill01 = Mathf.Clamp01(fill01);
            _theme = theme;
            _infiniteWarpMode = infiniteWarp;
            if (_centerLabel != null && centerText != null)
                _centerLabel.text = centerText;
        }

        public void Tick(float dt)
        {
            float safeDt = Mathf.Clamp(dt, 0f, 0.08f);
            float rate = _infiniteWarpMode ? 12f : 9f;
            _displayFill01 = Mathf.Lerp(_displayFill01, _targetFill01, 1f - Mathf.Exp(-rate * safeDt));
            if (Mathf.Abs(_displayFill01 - _targetFill01) < 0.001f)
                _displayFill01 = _targetFill01;

            float flowSpeed = _infiniteWarpMode ? 2.8f : (_theme == CosmicPlasmaBarTheme.SolarOverdrive ? 1.85f : 1.15f);
            _phase = (_phase + safeDt * flowSpeed) % 100f;
            _pulse += safeDt * (_infiniteWarpMode ? 7.5f : 3.4f);
            _canvas.MarkDirtyRepaint();
        }

        private void OnDrawPlasma(MeshGenerationContext mgc)
        {
            Rect r = _canvas.contentRect;
            if (r.width <= 2f || r.height <= 2f) return;

            var p = mgc.painter2D;
            float w = r.width;
            float h = r.height;

            ResolveThemeColors(_theme, out Color deepBg, out Color midCol, out Color coreCol, out Color hotTip);

            // 1) Fundo interno tático com divisórias sutis (10% em 10%)
            p.fillColor = deepBg;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(w, 0f));
            p.LineTo(new Vector2(w, h));
            p.LineTo(new Vector2(0f, h));
            p.ClosePath();
            p.Fill();

            p.strokeColor = new Color(1f, 1f, 1f, 0.07f);
            p.lineWidth = 1f;
            for (int t = 1; t < 10; t++)
            {
                float tx = w * (t * 0.1f);
                p.BeginPath();
                p.MoveTo(new Vector2(tx, 1f));
                p.LineTo(new Vector2(tx, h - 1f));
                p.Stroke();
            }

            float effectiveFill = _infiniteWarpMode ? 1f : _displayFill01;
            float fillW = Mathf.Clamp(w * effectiveFill, 0f, w);
            if (fillW < 1.5f) return;

            // 2) Camada base volumétrica do plasma
            float breath = 0.90f + 0.10f * Mathf.Sin(_pulse);
            p.fillColor = new Color(midCol.r, midCol.g, midCol.b, 0.92f * breath);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(fillW, 0f));
            p.LineTo(new Vector2(fillW, h));
            p.LineTo(new Vector2(0f, h));
            p.ClosePath();
            p.Fill();

            // 3) Núcleo central incandescente (faixa interna mais clara)
            float corePad = h * 0.22f;
            p.fillColor = new Color(coreCol.r, coreCol.g, coreCol.b, 0.78f * breath);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, corePad));
            p.LineTo(new Vector2(fillW, corePad));
            p.LineTo(new Vector2(fillW, h - corePad));
            p.LineTo(new Vector2(0f, h - corePad));
            p.ClosePath();
            p.Fill();

            // 4) Faixas diagonais holográficas de plasma correndo continuamente (efeito CSS energy stream)
            float stripeSpacing = 22f;
            float stripeWidth = 7.5f;
            float slant = h * 0.72f;
            float offset = (_phase * 42f) % stripeSpacing;
            p.fillColor = new Color(hotTip.r, hotTip.g, hotTip.b, _infiniteWarpMode ? 0.36f : 0.24f);
            for (float sx = -stripeSpacing - slant + offset; sx < fillW + slant; sx += stripeSpacing)
            {
                float x0 = Mathf.Clamp(sx, 0f, fillW);
                float x1 = Mathf.Clamp(sx + stripeWidth, 0f, fillW);
                float x2 = Mathf.Clamp(sx + stripeWidth - slant, 0f, fillW);
                float x3 = Mathf.Clamp(sx - slant, 0f, fillW);
                if (x1 <= x0 + 0.2f && x2 <= x3 + 0.2f) continue;

                p.BeginPath();
                p.MoveTo(new Vector2(x0, 0f));
                p.LineTo(new Vector2(x1, 0f));
                p.LineTo(new Vector2(x2, h));
                p.LineTo(new Vector2(x3, h));
                p.ClosePath();
                p.Fill();
            }

            // 5) Pulso viajante de onda luminosa ao longo da barra
            float waveX = ((_phase * 0.65f) % 1.35f - 0.15f) * fillW;
            float waveHalf = Mathf.Max(14f, fillW * 0.14f);
            float wx0 = Mathf.Clamp(waveX - waveHalf, 0f, fillW);
            float wx1 = Mathf.Clamp(waveX + waveHalf, 0f, fillW);
            if (wx1 > wx0 + 2f)
            {
                p.fillColor = new Color(1f, 1f, 1f, 0.16f);
                p.BeginPath();
                p.MoveTo(new Vector2(wx0, 0f));
                p.LineTo(new Vector2(wx1, 0f));
                p.LineTo(new Vector2(wx1, h));
                p.LineTo(new Vector2(wx0, h));
                p.ClosePath();
                p.Fill();
            }

            // 6) Reflexo vítreo superior (acabamento cristalino AAA)
            p.fillColor = new Color(1f, 1f, 1f, 0.22f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(fillW, 0f));
            p.LineTo(new Vector2(fillW, h * 0.28f));
            p.LineTo(new Vector2(0f, h * 0.28f));
            p.ClosePath();
            p.Fill();

            // 7) Ponta incandescente (leading-edge plasma spark)
            if (fillW > 4f && fillW < w - 1f)
            {
                float tipW = Mathf.Min(10f, fillW);
                p.fillColor = new Color(hotTip.r, hotTip.g, hotTip.b, 0.92f);
                p.BeginPath();
                p.MoveTo(new Vector2(fillW - tipW, 0f));
                p.LineTo(new Vector2(fillW, 0f));
                p.LineTo(new Vector2(fillW, h));
                p.LineTo(new Vector2(fillW - tipW, h));
                p.ClosePath();
                p.Fill();

                p.fillColor = new Color(1f, 1f, 1f, 0.98f);
                p.BeginPath();
                p.MoveTo(new Vector2(fillW - 2.2f, 0f));
                p.LineTo(new Vector2(fillW, 0f));
                p.LineTo(new Vector2(fillW, h));
                p.LineTo(new Vector2(fillW - 2.2f, h));
                p.ClosePath();
                p.Fill();
            }
        }

        private static void ResolveThemeColors(CosmicPlasmaBarTheme theme, out Color deepBg, out Color midCol, out Color coreCol, out Color hotTip)
        {
            switch (theme)
            {
                case CosmicPlasmaBarTheme.SolarOverdrive:
                    deepBg = new Color(0.11f, 0.07f, 0.02f, 0.95f);
                    midCol = new Color(0.96f, 0.56f, 0.12f, 1f);
                    coreCol = new Color(1.00f, 0.84f, 0.34f, 1f);
                    hotTip = new Color(1.00f, 0.96f, 0.78f, 1f);
                    break;
                case CosmicPlasmaBarTheme.CosmicWarp:
                    deepBg = new Color(0.09f, 0.04f, 0.18f, 0.96f);
                    midCol = new Color(0.56f, 0.24f, 0.96f, 1f);
                    coreCol = new Color(0.84f, 0.54f, 1.00f, 1f);
                    hotTip = new Color(0.95f, 0.86f, 1.00f, 1f);
                    break;
                case CosmicPlasmaBarTheme.CriticalCrimson:
                    deepBg = new Color(0.16f, 0.03f, 0.05f, 0.96f);
                    midCol = new Color(0.94f, 0.20f, 0.22f, 1f);
                    coreCol = new Color(1.00f, 0.52f, 0.34f, 1f);
                    hotTip = new Color(1.00f, 0.88f, 0.74f, 1f);
                    break;
                case CosmicPlasmaBarTheme.EmeraldOrbit:
                    deepBg = new Color(0.03f, 0.12f, 0.10f, 0.95f);
                    midCol = new Color(0.12f, 0.78f, 0.56f, 1f);
                    coreCol = new Color(0.46f, 1.00f, 0.82f, 1f);
                    hotTip = new Color(0.86f, 1.00f, 0.96f, 1f);
                    break;
                default: // CyanIon
                    deepBg = new Color(0.03f, 0.09f, 0.18f, 0.96f);
                    midCol = new Color(0.08f, 0.68f, 0.94f, 1f);
                    coreCol = new Color(0.36f, 0.95f, 1.00f, 1f);
                    hotTip = new Color(0.86f, 0.99f, 1.00f, 1f);
                    break;
            }
        }
    }

    /// <summary>
    /// Conjunto Next-Gen AAA de Telemetria & Controle de Velocidade da Nave-Mãe:
    /// 1) Card compacto reposicionado acima do Chat e do botão PAINÉIS (<c>hud_frame_space_telemetry.png</c>),
    ///    com 3 barras de plasma animadas emolduradas (<c>hud_frame_space_bar_bezel.png</c>), status orbital,
    ///    atalhos [Z]/[O] e botão [U] para abrir o painel completo;
    /// 2) Modal Panorâmico de Controle de Propulsão & Velocidade (<c>modal_frame_space_propulsion.png</c>) com
    ///    medidores gigantes de plasma animado, 4 perfis de motor (Acoplagem / Tático / Cruzeiro / Sobrecarga),
    ///    Limitador de Velocidade interativo (15%–150%), Piloto Automático de Cruzeiro (0%–100%), RCS/Newtoniano,
    ///    Sincronia Orbital, Dobra Quântica [TAB] e Parada Inercial Total [X].
    /// </summary>
    public sealed class SpacePropulsionControlView
    {
        public const string StyleSheetResource = "UI/SpacePropulsionControl";
        public const string TelemetryFrameArtResource = "Textures/UI/SpaceCombat/hud_frame_space_telemetry";
        public const string CosmicWingLeftArtResource = "Textures/UI/SpaceCombat/hud_cosmic_wing_left";
        public const string CosmicWingLeftOverlayArtResource = "Textures/UI/SpaceCombat/hud_cosmic_wing_left_overlay";
        public const string CosmicBarLeftThrustCurvedResource = "Textures/UI/SpaceCombat/hud_cosmic_bar_left_thrust_curved";
        public const string CosmicBarLeftTurboCurvedResource = "Textures/UI/SpaceCombat/hud_cosmic_bar_left_turbo_curved";
        public const string CosmicBarLeftWarpCurvedResource = "Textures/UI/SpaceCombat/hud_cosmic_bar_left_warp_curved";
        public const string CosmicFxLightningLeftThrustResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_lightning_left_thrust";
        public const string CosmicFxLightningLeftTurboResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_lightning_left_turbo";
        public const string CosmicFxLightningLeftWarpResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_lightning_left_warp";
        public const string CosmicFxSparkTipResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_spark_tip";
        private const float WingBaseWidthPx = 428f;
        public const float WingBaseHeightPx = 239f;
        public const float WingFooterOverhangPx = 23f;
        public const float WingBottomScreenClearancePx = 13f;
        public const float WingChatOpenBaseBottomPx = 488f;

        private sealed class CurvedChannelFx
        {
            public VisualElement ClipWrap;
            public Image LightningImg;
            public Image SparkTipImg;
            public float PrevFill01 = -1f;
            public float FlowPhase;
            public float SmoothDelta;
            public float YStartPct;
            public float YMidPct;
            public float YEndPct;
        }
        public const string ModalFrameArtResource = "Textures/UI/SpaceCombat/modal_frame_space_propulsion";
        public const string BarBezelArtResource = "Textures/UI/SpaceCombat/hud_frame_space_bar_bezel";
        private const string ModalBlockerOwner = "SpacePropulsionControlModal";

        private readonly Func<SpaceFlightWorld3DController> _getFlightCtrl;
        private readonly Action _onStateChanged;

        private Texture2D _hudFrameTex;
        private Texture2D _hudOverlayTex;
        private Texture2D _modalFrameTex;
        private Texture2D _barBezelTex;

        // Compact HUD Telemetry Card
        public VisualElement HudCard { get; private set; }
        public VisualElement ModalScrim { get; private set; }
        public bool IsModalOpen { get; private set; }
        public bool HasWarpFuelBar => _hudWarpFuelBar != null && _hudWarpFuelCaption != null;
        public float CurrentHudScale => _currentHudScale;

        private float _currentHudScale = 1f;
        private float _lastPanelHeight;
        private bool _lastChatOpen;
        private float _lastAppliedBottomPx = -1f;

        private Label _hudSpeedLabel;
        private Label _hudGForceLabel;
        private Label _hudGravLabel;
        private Label _hudMagLabel;
        private Label _hudStagePill;
        private Label _hudLimitPill;
        private Label _hudSpeedBarVal;
        private CosmicPlasmaBarElement _hudSpeedBar;
        private Label _hudBoostBarVal;
        private CosmicPlasmaBarElement _hudBoostBar;
        private Label _hudWarpFuelCaption;
        private Label _hudWarpFuelVal;
        private CosmicPlasmaBarElement _hudWarpFuelBar;
        private CurvedChannelFx _curvedThrustFx;
        private CurvedChannelFx _curvedTurboFx;
        private CurvedChannelFx _curvedWarpFx;
        private Label _wingThrustCaption;
        private Label _wingTurboCaption;
        private Label _wingWarpCaption;
        private Label _wingThrustVal;
        private Label _wingTurboVal;
        private Label _wingWarpVal;
        private Label _wingFooterHints;
        private Font _wingHudFont;
        public const string WingHudFontResource = "Fonts/PlanetDiscoverRunic";
        private Label _hudOrbitMain;
        private Label _hudOrbitSub;
        private Label _hudKillsSub;
        private Button _hudRcsBtn;
        private Button _hudOrbitBtn;
        private Button _hudOpenModalBtn;

        // Next-Gen Panoramic Propulsion Modal
        private VisualElement _modalWindow;
        private Label _modalKickerLbl;
        private Label _modalTitleLabel;
        private Label _modalStagePill;
        private Button _modalCloseBtn;
        private Label _modalSpeedCardTitle;
        private Label _modalStatGKey;
        private Label _modalStatGravKey;
        private Label _modalStatMagKey;
        private Label _modalStatOrbitKey;
        private Label _modalStatEscapeKey;
        private Label _modalBarsCardTitle;
        private Label _modalSpeedBarCaption;
        private Label _modalBoostBarCaption;
        private Label _modalWarpBarCaption;
        private Label _modalPresetCardTitle;
        private Label _presetDockingTitle;
        private Label _presetDockingSub;
        private Label _presetTacticalTitle;
        private Label _presetTacticalSub;
        private Label _presetCruiseTitle;
        private Label _presetCruiseSub;
        private Label _presetOverdriveTitle;
        private Label _presetOverdriveSub;
        private Label _modalSlidersCardTitle;
        private Label _limiterTitleLbl;
        private Label _cruiseTitleLbl;
        private Label _modalActionsCardTitle;
        private Label _modalSpeedBig;
        private Label _modalStatG;
        private Label _modalStatGrav;
        private Label _modalStatMag;
        private Label _modalStatOrbit;
        private Label _modalStatEscape;
        private Label _modalOrbitBodyLine;

        private CosmicPlasmaBarElement _modalSpeedBar;
        private Label _modalSpeedBarVal;
        private CosmicPlasmaBarElement _modalBoostBar;
        private Label _modalBoostBarVal;
        private CosmicPlasmaBarElement _modalWarpBar;
        private Label _modalWarpBarVal;

        private Button _presetDockingBtn;
        private Button _presetTacticalBtn;
        private Button _presetCruiseBtn;
        private Button _presetOverdriveBtn;

        private Slider _limiterSlider;
        private Label _limiterReadout;
        private Slider _cruiseSlider;
        private Label _cruiseReadout;
        private bool _suppressSliderCallbacks;
        private GameLanguage _lastLocalizedLang = (GameLanguage)(-1);

        private readonly Func<GameSession> _getSession;
        private Button _modalRcsBtn;
        private Button _modalOrbitBtn;
        private Button _modalWarpBtn;
        private Button _modalStopBtn;
        private Button _modalEmergencyRecoveryBtn;
        private Label _modalEmergencyFeedbackLbl;

        public SpacePropulsionControlView(
            VisualElement rootForStyleSheet,
            VisualElement hudHost,
            Func<SpaceFlightWorld3DController> getFlightCtrl,
            Action onStateChanged,
            Func<GameSession> getSession = null)
        {
            _getFlightCtrl = getFlightCtrl;
            _onStateChanged = onStateChanged;
            _getSession = getSession;

            var sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (sheet != null && rootForStyleSheet != null)
                rootForStyleSheet.styleSheets.Add(sheet);

            var wingLeftTex = Resources.Load<Texture2D>(CosmicWingLeftArtResource);
            _hudFrameTex = wingLeftTex ?? Resources.Load<Texture2D>(TelemetryFrameArtResource);
            _hudOverlayTex = wingLeftTex != null ? Resources.Load<Texture2D>(CosmicWingLeftOverlayArtResource) : null;
            _modalFrameTex = Resources.Load<Texture2D>(ModalFrameArtResource);
            _barBezelTex = Resources.Load<Texture2D>(BarBezelArtResource);

            BuildHudCard(hudHost);
            BuildPropulsionModal(hudHost);
        }

        public void SetModalOpen(bool open)
        {
            if (IsModalOpen == open) return;
            IsModalOpen = open;
            if (ModalScrim != null)
            {
                ModalScrim.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                if (open) ModalScrim.BringToFront();
            }
            UIInputBlocker.SetModalOpen(ModalBlockerOwner, open);
            if (open)
                GameCursorTheme.SetUiPointerRequired("space-propulsion-modal", true);
            else
                GameCursorTheme.SetUiPointerRequired("space-propulsion-modal", false);
            _onStateChanged?.Invoke();
        }

        public void ToggleModal() => SetModalOpen(!IsModalOpen);

        public void Dispose()
        {
            UIInputBlocker.SetModalOpen(ModalBlockerOwner, false);
            GameCursorTheme.SetUiPointerRequired("space-propulsion-modal", false);
        }

        /// <summary>
        /// Calcula a distância bottom (em px) da asa esquerda mantendo o rodapé de atalhos
        /// acima da borda inferior (12..14px) e impedindo que o card saia do topo quando o chat está aberto.
        /// </summary>
        public static float ComputeHudBottomClearancePx(float scale, bool chatOpen, float panelHeight = 0f)
        {
            float safeScale = float.IsNaN(scale) || scale <= 0f ? 1f : Mathf.Clamp(scale, 0.5f, 1.5f);
            float closedBottom = Mathf.Round(WingFooterOverhangPx * safeScale + WingBottomScreenClearancePx);
            if (!chatOpen)
                return closedBottom;

            float chatBottom = WingChatOpenBaseBottomPx;
            if (!float.IsNaN(panelHeight) && panelHeight > 120f)
            {
                float topReserve = panelHeight <= 900f
                    ? Mathf.Round(136f * safeScale + 122f)
                    : 16f;
                float maxBottom = Mathf.Max(closedBottom, Mathf.Round(panelHeight - WingBaseHeightPx * safeScale - topReserve));
                chatBottom = Mathf.Min(chatBottom, maxBottom);
            }
            return chatBottom;
        }

        /// <summary>
        /// Aplica escala responsiva ancorada no canto inferior esquerdo (0%, 100%) com folga inferior segura.
        /// </summary>
        public void ApplyResponsiveScale(float scale, float panelHeight = 0f)
        {
            if (HudCard == null) return;
            float safeScale = float.IsNaN(scale) || scale <= 0f ? 1f : Mathf.Clamp(scale, 0.5f, 1.5f);
            _currentHudScale = safeScale;
            if (!float.IsNaN(panelHeight) && panelHeight > 120f)
                _lastPanelHeight = panelHeight;

            HudCard.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(100f));
            HudCard.style.scale = new StyleScale(new Scale(new Vector3(safeScale, safeScale, 1f)));
            ApplyHudBottomClearance(_lastChatOpen);
        }

        private void ApplyHudBottomClearance(bool chatOpen, float livePanelHeight = 0f)
        {
            if (HudCard == null) return;
            _lastChatOpen = chatOpen;
            if (!float.IsNaN(livePanelHeight) && livePanelHeight > 120f)
                _lastPanelHeight = livePanelHeight;

            float targetBottom = ComputeHudBottomClearancePx(_currentHudScale, chatOpen, _lastPanelHeight);
            if (Mathf.Abs(targetBottom - _lastAppliedBottomPx) > 0.25f)
            {
                _lastAppliedBottomPx = targetBottom;
                HudCard.style.bottom = targetBottom;
            }
        }

        private void BuildHudCard(VisualElement host)
        {
            HudCard = new VisualElement { name = "SpaceTelemetryCard", pickingMode = PickingMode.Position };
            HudCard.AddToClassList("pd-sp-hud-card");
            HudCard.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(100f));
            ApplyHudBottomClearance(chatOpen: false);
            host.Add(HudCard);

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-sp-hud-bg");
            HudCard.Add(bg);

            var frame = new VisualElement { name = "SpaceTelemetryFrameArt", pickingMode = PickingMode.Ignore };
            frame.AddToClassList("pd-sp-hud-frame");
            if (_hudFrameTex != null)
                frame.style.backgroundImage = new StyleBackground(_hudFrameTex);
            HudCard.Add(frame);

            // 3 Canais Curvos Pré-Curvados (+3px mais largos) + Raios de Plasma Orgânicos Direcionais (1:1 com hud_cosmic_wing_left.png)
            var curvedLayer = new VisualElement { name = "SpaceCosmicLeftCurvedBarsLayer", pickingMode = PickingMode.Ignore };
            curvedLayer.style.position = Position.Absolute;
            curvedLayer.style.left = 0; curvedLayer.style.right = 0;
            curvedLayer.style.top = 0; curvedLayer.style.bottom = 0;
            HudCard.Add(curvedLayer);

            var sparkTex = Resources.Load<Texture2D>(CosmicFxSparkTipResource);
            CurvedChannelFx MountCurvedChannel(
                string nameTag, float leftPct, float topPct, float widthPct, float heightPct,
                float yStartPct, float yMidPct, float yEndPct,
                string barRes, string fxRes, float fullBoxW)
            {
                var box = new VisualElement { name = nameTag, pickingMode = PickingMode.Ignore };
                box.style.position = Position.Absolute;
                box.style.left = Length.Percent(leftPct);
                box.style.top = Length.Percent(topPct);
                box.style.width = Length.Percent(widthPct);
                box.style.height = Length.Percent(heightPct);
                box.style.overflow = Overflow.Visible;
                curvedLayer.Add(box);

                var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                clip.style.position = Position.Absolute;
                clip.style.left = 0; clip.style.top = 0; clip.style.bottom = 0;
                clip.style.width = Length.Percent(100);
                clip.style.overflow = Overflow.Hidden;
                box.Add(clip);

                var barImg = new Image { image = Resources.Load<Texture2D>(barRes), scaleMode = ScaleMode.StretchToFill };
                barImg.pickingMode = PickingMode.Ignore;
                barImg.style.position = Position.Absolute;
                barImg.style.left = 0; barImg.style.top = 0; barImg.style.bottom = 0;
                barImg.style.width = fullBoxW;
                clip.Add(barImg);

                var fxImg = new Image { image = Resources.Load<Texture2D>(fxRes), scaleMode = ScaleMode.StretchToFill };
                fxImg.pickingMode = PickingMode.Ignore;
                fxImg.style.position = Position.Absolute;
                fxImg.style.left = 0; fxImg.style.top = 0; fxImg.style.bottom = 0;
                fxImg.style.width = fullBoxW;
                fxImg.style.opacity = 0.72f;
                clip.Add(fxImg);

                var spImg = new Image { image = sparkTex, scaleMode = ScaleMode.ScaleToFit };
                spImg.pickingMode = PickingMode.Ignore;
                spImg.style.position = Position.Absolute;
                spImg.style.width = 26; spImg.style.height = 26;
                spImg.style.marginLeft = -13; spImg.style.marginTop = -13;
                spImg.style.opacity = 0.85f;
                box.Add(spImg);

                return new CurvedChannelFx
                {
                    ClipWrap = clip,
                    LightningImg = fxImg,
                    SparkTipImg = spImg,
                    YStartPct = yStartPct,
                    YMidPct = yMidPct,
                    YEndPct = yEndPct
                };
            }

            _curvedThrustFx = MountCurvedChannel("SpaceCurvedThrustChannel", 18.75f, 10.34f, 64.38f, 46.51f,  9.22f, 94.44f, 89.82f, CosmicBarLeftThrustCurvedResource, CosmicFxLightningLeftThrustResource, WingBaseWidthPx * 0.6438f);
            _curvedTurboFx  = MountCurvedChannel("SpaceCurvedTurboChannel",  24.38f, 33.24f, 58.75f, 36.17f, 11.92f, 95.94f, 86.56f, CosmicBarLeftTurboCurvedResource,  CosmicFxLightningLeftTurboResource,  WingBaseWidthPx * 0.5875f);
            _curvedWarpFx   = MountCurvedChannel("SpaceCurvedWarpChannel",   20.31f, 44.69f, 62.81f, 37.29f, 12.24f, 99.45f, 85.52f, CosmicBarLeftWarpCurvedResource,   CosmicFxLightningLeftWarpResource,   WingBaseWidthPx * 0.6281f);

            // Máscara frontal com cavidades recortadas: mantém as 3 barras, raios e faíscas 100% dentro das molduras douradas curvas
            if (_hudOverlayTex != null)
            {
                var overlay = new VisualElement { name = "SpaceTelemetryFrameOverlayArt", pickingMode = PickingMode.Ignore };
                overlay.AddToClassList("pd-sp-hud-frame");
                overlay.style.backgroundImage = new StyleBackground(_hudOverlayTex);
                HudCard.Add(overlay);
            }

            // Camada de rótulos acima do overlay para que os textos permaneçam sempre nítidos sobre o metal escuro
            var labelsLayer = new VisualElement { name = "SpaceCosmicLeftLabelsLayer", pickingMode = PickingMode.Ignore };
            labelsLayer.style.position = Position.Absolute;
            labelsLayer.style.left = 0; labelsLayer.style.right = 0;
            labelsLayer.style.top = 0; labelsLayer.style.bottom = 0;
            HudCard.Add(labelsLayer);

            // Textos da asa esquerda: rótulos inclinados seguindo a tangente das barras, 100% na placa escura.
            // Coordenadas = centro do texto em % da asa (428x239), 1:1 com a prévia QA.
            _wingHudFont = Resources.Load<Font>(WingHudFontResource);
            if (_wingHudFont != null)
                HudCard.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(_wingHudFont));

            Label WingLabel(string nameTag, string text, float cxPct, float cyPct, float angleDeg, float fontPx, Color color, float spacing)
            {
                var lbl = new Label(text) { name = nameTag, pickingMode = PickingMode.Ignore };
                lbl.AddToClassList("pd-sp-wing-label");
                lbl.style.position = Position.Absolute;
                lbl.style.left = Length.Percent(cxPct);
                lbl.style.top = Length.Percent(cyPct);
                lbl.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
                lbl.style.rotate = new Rotate(new Angle(angleDeg, AngleUnit.Degree));
                lbl.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
                lbl.style.fontSize = fontPx;
                lbl.style.color = color;
                lbl.style.letterSpacing = spacing;
                lbl.style.whiteSpace = WhiteSpace.NoWrap;
                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                lbl.style.marginLeft = 0; lbl.style.marginRight = 0; lbl.style.marginTop = 0; lbl.style.marginBottom = 0;
                lbl.style.paddingTop = 0; lbl.style.paddingBottom = 0;
                lbl.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = new Color(0f, 0.01f, 0.04f, 0.96f) };
                if (_wingHudFont != null)
                    lbl.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(_wingHudFont));
                labelsLayer.Add(lbl);
                return lbl;
            }

            var ivory = new Color(1.00f, 0.965f, 0.875f, 1f);
            var goldSoft = new Color(1.00f, 0.905f, 0.665f, 1f);
            _wingThrustCaption = WingLabel("SpaceWingThrustCaption", LocalizationCatalog.T("EMPUXO", "THRUST") + " · 0.0 m/s", 43.5f, 46.5f, 18.5f, 9.5f, ivory, 0.5f);
            _wingTurboCaption = WingLabel("SpaceWingTurboCaption", LocalizationCatalog.T("TURBO", "TURBO"), 44.0f, 61.5f, 17.5f, 9.5f, ivory, 0.85f);
            _wingWarpCaption = WingLabel("SpaceWingWarpCaption", LocalizationCatalog.T("COMB. DOBRA", "WARP FUEL"), 48.0f, 77.6f, 14.5f, 9.0f, ivory, 0.65f);
            _wingThrustVal = WingLabel("SpaceWingThrustValue", "100%", 75.5f, 58.7f, 3.0f, 9.5f, goldSoft, 0.5f);
            _wingTurboVal = WingLabel("SpaceWingTurboValue", "100%", 75.5f, 71.5f, 2.5f, 9.5f, goldSoft, 0.5f);
            _wingWarpVal = WingLabel("SpaceWingWarpValue", "100/100", 75.5f, 83.6f, 2.0f, 9.0f, goldSoft, 0.5f);

            _wingFooterHints = new Label(LocalizationCatalog.T("[Z] RCS  ·  [O] ÓRBITA  ·  [U] PROPULSÃO", "[Z] RCS  ·  [O] ORBIT  ·  [U] PROPULSION")) { name = "SpaceWingFooterHints", pickingMode = PickingMode.Ignore };
            _wingFooterHints.AddToClassList("pd-sp-wing-footer");
            _wingFooterHints.style.position = Position.Absolute;
            _wingFooterHints.style.left = Length.Percent(50f);
            _wingFooterHints.style.top = Length.Percent(100f);
            _wingFooterHints.style.marginTop = 2f;
            _wingFooterHints.style.translate = new Translate(Length.Percent(-50f), 0f);
            _wingFooterHints.style.whiteSpace = WhiteSpace.NoWrap;
            _wingFooterHints.style.unityTextAlign = TextAnchor.MiddleCenter;
            _wingFooterHints.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 4f, color = new Color(0f, 0.01f, 0.04f, 0.98f) };
            if (_wingHudFont != null)
                _wingFooterHints.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(_wingHudFont));
            HudCard.Add(_wingFooterHints);

            // Topo: Velocidade + G / Gravidade
            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("pd-sp-hud-top");
            topRow.style.display = DisplayStyle.None; // Asa cósmica: layout legado empilhado oculto
            HudCard.Add(topRow);

            _hudSpeedLabel = new Label("0.0 m/s") { pickingMode = PickingMode.Ignore };
            _hudSpeedLabel.AddToClassList("pd-sp-speed-value");
            topRow.Add(_hudSpeedLabel);

            var rightMetrics = new VisualElement { pickingMode = PickingMode.Ignore };
            rightMetrics.AddToClassList("pd-sp-hud-metrics");
            topRow.Add(rightMetrics);

            _hudGForceLabel = new Label("G: 0.00") { pickingMode = PickingMode.Ignore };
            _hudGForceLabel.AddToClassList("pd-sp-gforce");
            rightMetrics.Add(_hudGForceLabel);

            _hudGravLabel = new Label("GRAV: 0.0 m/s²") { pickingMode = PickingMode.Ignore };
            _hudGravLabel.AddToClassList("pd-sp-grav");
            rightMetrics.Add(_hudGravLabel);

            _hudMagLabel = new Label("MAG: 0.0 G") { name = "SpaceMagneticFieldLabel", pickingMode = PickingMode.Ignore };
            _hudMagLabel.AddToClassList("pd-sp-mag");
            rightMetrics.Add(_hudMagLabel);

            // Badges de Estágio + Limitador
            var stageRow = new VisualElement { pickingMode = PickingMode.Ignore };
            stageRow.AddToClassList("pd-sp-stage-row");
            stageRow.style.display = DisplayStyle.None;
            HudCard.Add(stageRow);

            _hudStagePill = new Label(LocalizationCatalog.T("CRUZEIRO IÔNICO", "ION CRUISE")) { name = "SpacePropulsionStageBadge", pickingMode = PickingMode.Ignore };
            _hudStagePill.AddToClassList("pd-sp-stage-pill");
            stageRow.Add(_hudStagePill);

            _hudLimitPill = new Label(LocalizationCatalog.T("LIM 100%", "LIM 100%")) { name = "SpaceSpeedLimiterBadge", pickingMode = PickingMode.Ignore };
            _hudLimitPill.AddToClassList("pd-sp-limit-pill");
            stageRow.Add(_hudLimitPill);

            // Barra 1: Velocidade / Empuxo com moldura & plasma CSS/Painter2D
            var legacyBar1 = BuildFramedBarGroup(
                LocalizationCatalog.T("VELOCIDADE / EMPUXO", "VELOCITY / THRUST"),
                null,
                out _, out _hudSpeedBarVal, out _hudSpeedBar, large: false);
            legacyBar1.style.display = DisplayStyle.None;
            HudCard.Add(legacyBar1);

            // Barra 2: Pós-Combustor (Boost)
            var legacyBar2 = BuildFramedBarGroup(
                LocalizationCatalog.T("TURBO", "TURBO"),
                "pd-sp-bar-caption--gold",
                out _, out _hudBoostBarVal, out _hudBoostBar, large: false);
            legacyBar2.style.display = DisplayStyle.None;
            HudCard.Add(legacyBar2);

            // Barra 3: Combustível de Dobra Quântica
            var legacyBar3 = BuildFramedBarGroup(
                LocalizationCatalog.T("COMB. DOBRA", "WARP FUEL"),
                "pd-sp-bar-caption--warp",
                out _hudWarpFuelCaption, out _hudWarpFuelVal, out _hudWarpFuelBar, large: false);
            legacyBar3.style.display = DisplayStyle.None;
            HudCard.Add(legacyBar3);
            _hudWarpFuelCaption.name = "SpaceWarpFuelLabel";

            // Telemetria Orbital & Combate
            var orbitBox = new VisualElement { pickingMode = PickingMode.Ignore };
            orbitBox.AddToClassList("pd-sp-orbit-box");
            orbitBox.style.display = DisplayStyle.None;
            HudCard.Add(orbitBox);

            _hudOrbitMain = new Label(LocalizationCatalog.T("ÓRBITA: —", "ORBIT: —")) { pickingMode = PickingMode.Ignore };
            _hudOrbitMain.AddToClassList("pd-sp-orbit-main");
            orbitBox.Add(_hudOrbitMain);

            _hudOrbitSub = new Label(LocalizationCatalog.T("V.ORB 0  |  ESC 0 m/s", "ORB.V 0  |  ESC 0 m/s")) { pickingMode = PickingMode.Ignore };
            _hudOrbitSub.AddToClassList("pd-sp-orbit-sub");
            orbitBox.Add(_hudOrbitSub);

            _hudKillsSub = new Label(LocalizationCatalog.T("ALVO: [R] TROCAR  ·  COMBATE 8 FASES", "TARGET: [R] CYCLE  ·  8-PHASE COMBAT")) { pickingMode = PickingMode.Ignore };
            _hudKillsSub.AddToClassList("pd-sp-kills-sub");
            orbitBox.Add(_hudKillsSub);

            // Botões rápidos [Z] RCS e [O] ÓRBITA
            var btnRow = new VisualElement();
            btnRow.AddToClassList("pd-sp-btn-row");
            btnRow.style.display = DisplayStyle.None;
            HudCard.Add(btnRow);

            _hudRcsBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _getFlightCtrl()?.PhysicsWorld?.ToggleFlightAssist();
                _onStateChanged?.Invoke();
            })
            {
                text = "[Z] RCS ASSIST"
            };
            _hudRcsBtn.AddToClassList("pd-sp-mini-btn");
            _hudRcsBtn.AddToClassList("pd-sp-mini-btn--left");
            btnRow.Add(_hudRcsBtn);

            _hudOrbitBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _getFlightCtrl()?.PhysicsWorld?.ToggleOrbitMatch(out _);
                _onStateChanged?.Invoke();
            })
            {
                text = LocalizationCatalog.T("[O] SINC ÓRBITA", "[O] MATCH ORBIT")
            };
            _hudOrbitBtn.AddToClassList("pd-sp-mini-btn");
            btnRow.Add(_hudOrbitBtn);

            // Botão CTA AAA para abrir o Modal Next-Gen de Controle de Propulsão & Velocidade
            _hudOpenModalBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                ToggleModal();
            })
            {
                name = "SpaceBtnOpenPropulsionModal",
                text = LocalizationCatalog.T("[U] CONTROLE DE PROPULSÃO", "[U] PROPULSION CONTROL")
            };
            _hudOpenModalBtn.AddToClassList("pd-sp-open-modal-btn");
            _hudOpenModalBtn.style.display = DisplayStyle.None;
            HudCard.Add(_hudOpenModalBtn);
            UIInputBlocker.AllowFreeCursorModifierClicksInHierarchy(HudCard, disableFocusable: true);
        }

        private void BuildPropulsionModal(VisualElement host)
        {
            ModalScrim = new VisualElement { name = "SpacePropulsionModalScrim", pickingMode = PickingMode.Position };
            ModalScrim.AddToClassList("pd-sp-modal-scrim");
            ModalScrim.style.display = DisplayStyle.None;
            ModalScrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == ModalScrim) SetModalOpen(false);
            });
            host.Add(ModalScrim);

            _modalWindow = new VisualElement { name = "SpacePropulsionModalWindow", pickingMode = PickingMode.Position };
            _modalWindow.AddToClassList("pd-sp-modal-window");
            ModalScrim.Add(_modalWindow);

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-sp-modal-bg");
            _modalWindow.Add(bg);

            var frame = new VisualElement { name = "SpacePropulsionModalFrameArt", pickingMode = PickingMode.Ignore };
            frame.AddToClassList("pd-sp-modal-frame");
            if (_modalFrameTex != null)
                frame.style.backgroundImage = new StyleBackground(_modalFrameTex);
            _modalWindow.Add(frame);

            // Cabeçalho panorâmico
            var header = new VisualElement();
            header.AddToClassList("pd-sp-modal-header");
            _modalWindow.Add(header);

            var titleWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            titleWrap.AddToClassList("pd-sp-modal-title-wrap");
            header.Add(titleWrap);

            _modalKickerLbl = new Label(LocalizationCatalog.T("SISTEMA DE PROPULSÃO 6-DOF · NAVE-MÃE", "6-DOF PROPULSION DECK · MOTHERSHIP")) { pickingMode = PickingMode.Ignore };
            _modalKickerLbl.AddToClassList("pd-sp-modal-kicker");
            titleWrap.Add(_modalKickerLbl);

            _modalTitleLabel = new Label(LocalizationCatalog.T("CONTROLE DE VELOCIDADE & DOBRA", "VELOCITY & WARP CONTROL")) { pickingMode = PickingMode.Ignore };
            _modalTitleLabel.AddToClassList("pd-sp-modal-title");
            var displayFont = CosmicNameStyle.DisplayFont;
            if (displayFont != null)
                _modalTitleLabel.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(displayFont));
            titleWrap.Add(_modalTitleLabel);

            var headerRight = new VisualElement();
            headerRight.AddToClassList("pd-sp-modal-header-right");
            header.Add(headerRight);

            _modalStagePill = new Label(LocalizationCatalog.T("CRUZEIRO IÔNICO", "ION CRUISE")) { pickingMode = PickingMode.Ignore };
            _modalStagePill.AddToClassList("pd-sp-stage-pill");
            headerRight.Add(_modalStagePill);

            _modalCloseBtn = new Button(() => SetModalOpen(false));
            _modalCloseBtn.AddToClassList("pd-sp-modal-close-btn");
            CosmicUi.SetButtonIconAndText(_modalCloseBtn, "Textures/UI/PlanetaryConquest/Icons/icon_pc_close",
                LocalizationCatalog.T("FECHAR [ESC / U]", "CLOSE [ESC / U]"), 13f, 5f);
            headerRight.Add(_modalCloseBtn);

            // Corpo em 2 colunas (Esquerda: Medidores & Barras Plasma | Direita: Controles Interativos)
            var cols = new VisualElement();
            cols.AddToClassList("pd-sp-modal-columns");
            _modalWindow.Add(cols);

            // ----- COLUNA ESQUERDA: TELEMETRIA AO VIVO & 3 BARRAS EMOLDURADAS -----
            var colLeft = new VisualElement();
            colLeft.AddToClassList("pd-sp-modal-col-left");
            cols.Add(colLeft);

            var speedCard = new VisualElement();
            speedCard.AddToClassList("pd-sp-section-card");
            colLeft.Add(speedCard);

            _modalSpeedCardTitle = new Label(LocalizationCatalog.T("VELOCÍMETRO & TELEMETRIA ORBITAL", "SPEEDOMETER & ORBITAL TELEMETRY")) { pickingMode = PickingMode.Ignore };
            _modalSpeedCardTitle.AddToClassList("pd-sp-section-label");
            speedCard.Add(_modalSpeedCardTitle);

            var speedHeroRow = new VisualElement { pickingMode = PickingMode.Ignore };
            speedHeroRow.AddToClassList("pd-sp-hero-speed-row");
            speedCard.Add(speedHeroRow);

            _modalSpeedBig = new Label("0.0 m/s") { pickingMode = PickingMode.Ignore };
            _modalSpeedBig.AddToClassList("pd-sp-hero-speed");
            speedHeroRow.Add(_modalSpeedBig);

            _modalOrbitBodyLine = new Label(LocalizationCatalog.T("ÓRBITA: —", "ORBIT: —")) { pickingMode = PickingMode.Ignore };
            _modalOrbitBodyLine.AddToClassList("pd-sp-orbit-sub");
            speedHeroRow.Add(_modalOrbitBodyLine);

            var statGrid = new VisualElement { pickingMode = PickingMode.Ignore };
            statGrid.AddToClassList("pd-sp-telemetry-grid");
            speedCard.Add(statGrid);

            statGrid.Add(BuildStatChip(LocalizationCatalog.T("FORÇA G", "G-FORCE"), "0.00 G", true, out _modalStatGKey, out _modalStatG));
            statGrid.Add(BuildStatChip(LocalizationCatalog.T("GRAVIDADE", "GRAVITY"), "0.0 m/s²", false, out _modalStatGravKey, out _modalStatGrav));
            statGrid.Add(BuildStatChip(LocalizationCatalog.T("CAMPO MAG", "MAG FIELD"), "0.0 G", true, out _modalStatMagKey, out _modalStatMag));
            statGrid.Add(BuildStatChip(LocalizationCatalog.T("VEL. ORBITAL", "ORBITAL SPD"), "0 m/s", false, out _modalStatOrbitKey, out _modalStatOrbit));
            statGrid.Add(BuildStatChip(LocalizationCatalog.T("VEL. ESCAPE", "ESCAPE SPD"), "0 m/s", true, out _modalStatEscapeKey, out _modalStatEscape));

            var barsCard = new VisualElement();
            barsCard.AddToClassList("pd-sp-section-card");
            barsCard.AddToClassList("pd-sp-section-card--gold");
            colLeft.Add(barsCard);

            _modalBarsCardTitle = new Label(LocalizationCatalog.T("BARRAS DE PLASMA DOS REATORES", "REACTOR PLASMA BARS")) { pickingMode = PickingMode.Ignore };
            _modalBarsCardTitle.AddToClassList("pd-sp-section-label");
            _modalBarsCardTitle.AddToClassList("pd-sp-section-label--gold");
            barsCard.Add(_modalBarsCardTitle);

            barsCard.Add(BuildFramedBarGroup(
                LocalizationCatalog.T("EMPUXO ATUAL vs. TETO IÔNICO", "CURRENT THRUST vs. ION CAP"),
                null, out _modalSpeedBarCaption, out _modalSpeedBarVal, out _modalSpeedBar, large: true, showCenterText: true));
            barsCard.Add(BuildFramedBarGroup(
                LocalizationCatalog.T("REATOR DE PÓS-COMBUSTÃO (BOOST)", "AFTERBURNER REACTOR (BOOST)"),
                "pd-sp-bar-caption--gold", out _modalBoostBarCaption, out _modalBoostBarVal, out _modalBoostBar, large: true, showCenterText: true));
            var warpGroup = BuildFramedBarGroup(
                LocalizationCatalog.T("NÚCLEO DE COMBUSTÍVEL DE DOBRA", "QUANTUM WARP FUEL CORE"),
                "pd-sp-bar-caption--warp", out _modalWarpBarCaption, out _modalWarpBarVal, out _modalWarpBar, large: true, showCenterText: true);
            var fuelIc = CosmicUi.CreateInlineImageIcon("Textures/UI/SpaceCombat/Icons/icon_space_fuel_gauge", 14f, "prop_fuel_gauge_icon");
            if (fuelIc != null && _modalWarpBarCaption?.parent != null)
            {
                fuelIc.style.marginRight = 5;
                _modalWarpBarCaption.parent.Insert(0, fuelIc);
            }
            barsCard.Add(warpGroup);

            // ----- COLUNA DIREITA: PERFIS + SLIDERS + SISTEMAS DE VOO (ScrollView p/ telas baixas) -----
            var colRight = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            colRight.AddToClassList("pd-sp-modal-col-right");
            cols.Add(colRight);

            // 1) Perfis rápidos de motor
            var presetCard = new VisualElement();
            presetCard.AddToClassList("pd-sp-section-card");
            colRight.Add(presetCard);

            _modalPresetCardTitle = new Label(LocalizationCatalog.T("PERFIS DE POTÊNCIA DO MOTOR", "ENGINE POWER PROFILES")) { pickingMode = PickingMode.Ignore };
            _modalPresetCardTitle.AddToClassList("pd-sp-section-label");
            presetCard.Add(_modalPresetCardTitle);

            var presetGrid = new VisualElement();
            presetGrid.AddToClassList("pd-sp-preset-grid");
            presetCard.Add(presetGrid);

            _presetDockingBtn = BuildPresetButton(
                LocalizationCatalog.T("ACOPLAGEM · 25%", "DOCKING · 25%"),
                LocalizationCatalog.T("Manobra orbital de precisão", "Precision docking thrust"),
                SpacePropulsionProfile.Docking, out _presetDockingTitle, out _presetDockingSub);
            _presetTacticalBtn = BuildPresetButton(
                LocalizationCatalog.T("TÁTICO · 60%", "TACTICAL · 60%"),
                LocalizationCatalog.T("Curvas fechadas em combate", "Tight combat dogfighting"),
                SpacePropulsionProfile.Tactical, out _presetTacticalTitle, out _presetTacticalSub);
            _presetCruiseBtn = BuildPresetButton(
                LocalizationCatalog.T("CRUZEIRO · 100%", "CRUISE · 100%"),
                LocalizationCatalog.T("Velocidade nominal da Nave-Mãe", "Standard flagship cruise"),
                SpacePropulsionProfile.Cruise, out _presetCruiseTitle, out _presetCruiseSub);
            _presetOverdriveBtn = BuildPresetButton(
                LocalizationCatalog.T("SOBRECARGA · 135%", "OVERDRIVE · 135%"),
                LocalizationCatalog.T("Empuxo iônico máximo liberado", "Maximum ion overdrive"),
                SpacePropulsionProfile.Overdrive, out _presetOverdriveTitle, out _presetOverdriveSub);
            presetGrid.Add(_presetDockingBtn);
            presetGrid.Add(_presetTacticalBtn);
            presetGrid.Add(_presetCruiseBtn);
            presetGrid.Add(_presetOverdriveBtn);

            // 2) Controles Deslizantes Finos (Limitador + Piloto de Cruzeiro)
            var slidersCard = new VisualElement();
            slidersCard.AddToClassList("pd-sp-section-card");
            slidersCard.AddToClassList("pd-sp-section-card--gold");
            colRight.Add(slidersCard);

            _modalSlidersCardTitle = new Label(LocalizationCatalog.T("CONTROLE FINO DE VELOCIDADE & CRUZEIRO", "FINE VELOCITY & AUTO-CRUISE CONTROL")) { pickingMode = PickingMode.Ignore };
            _modalSlidersCardTitle.AddToClassList("pd-sp-section-label");
            _modalSlidersCardTitle.AddToClassList("pd-sp-section-label--gold");
            slidersCard.Add(_modalSlidersCardTitle);

            slidersCard.Add(BuildSliderBlock(
                LocalizationCatalog.T("LIMITADOR DE VELOCIDADE (15% – 150%)", "SPEED LIMITER (15% – 150%)"),
                15f, 150f, 100f, false,
                out _limiterTitleLbl, out _limiterSlider, out _limiterReadout,
                val =>
                {
                    _getFlightCtrl()?.PhysicsWorld?.SetSpeedLimiterRatio(val / 100f);
                    _onStateChanged?.Invoke();
                },
                stepDelta: 10f));

            slidersCard.Add(BuildSliderBlock(
                LocalizationCatalog.T("PILOTO AUTOMÁTICO DE CRUZEIRO (0% – 100%)", "AUTO-CRUISE THROTTLE (0% – 100%)"),
                0f, 100f, 0f, true,
                out _cruiseTitleLbl, out _cruiseSlider, out _cruiseReadout,
                val =>
                {
                    _getFlightCtrl()?.PhysicsWorld?.SetCruiseThrottleRatio(val / 100f);
                    _onStateChanged?.Invoke();
                },
                stepDelta: 25f));

            // 3) Sistemas de Voo & Ações Quânticas
            var actionsCard = new VisualElement();
            actionsCard.AddToClassList("pd-sp-section-card");
            colRight.Add(actionsCard);

            _modalActionsCardTitle = new Label(LocalizationCatalog.T("SISTEMAS DE ESTABILIZAÇÃO & DOBRA", "STABILIZATION & QUANTUM SYSTEMS")) { pickingMode = PickingMode.Ignore };
            _modalActionsCardTitle.AddToClassList("pd-sp-section-label");
            actionsCard.Add(_modalActionsCardTitle);

            var actionsGrid = new VisualElement();
            actionsGrid.AddToClassList("pd-sp-actions-grid");
            actionsCard.Add(actionsGrid);

            _modalRcsBtn = new Button(() => { _getFlightCtrl()?.PhysicsWorld?.ToggleFlightAssist(); _onStateChanged?.Invoke(); })
            {
                text = "[Z] RCS ASSIST"
            };
            _modalRcsBtn.AddToClassList("pd-sp-action-btn");
            actionsGrid.Add(_modalRcsBtn);

            _modalOrbitBtn = new Button(() => { _getFlightCtrl()?.PhysicsWorld?.ToggleOrbitMatch(out _); _onStateChanged?.Invoke(); })
            {
                text = LocalizationCatalog.T("[O] SINC ÓRBITA", "[O] MATCH ORBIT")
            };
            _modalOrbitBtn.AddToClassList("pd-sp-action-btn");
            actionsGrid.Add(_modalOrbitBtn);

            _modalWarpBtn = new Button(() =>
            {
                var ctrl = _getFlightCtrl();
                if (ctrl != null)
                {
                    if (ctrl.PhysicsWorld != null && ctrl.PhysicsWorld.Ship.WarpActive)
                        ctrl.PhysicsWorld.DisengageWarp();
                    else
                        ctrl.TriggerShipSkill(MothershipSkillId.QuantumWarp);
                }
                _onStateChanged?.Invoke();
            })
            {
                text = LocalizationCatalog.T("[TAB] DOBRA QUÂNTICA", "[TAB] QUANTUM WARP")
            };
            _modalWarpBtn.AddToClassList("pd-sp-action-btn");
            _modalWarpBtn.AddToClassList("pd-sp-action-btn--warp");
            actionsGrid.Add(_modalWarpBtn);

            _modalStopBtn = new Button(() =>
            {
                _getFlightCtrl()?.PhysicsWorld?.TriggerEmergencyStop();
                _onStateChanged?.Invoke();
            })
            {
                text = LocalizationCatalog.T("[X] PARADA TOTAL", "[X] FULL STOP")
            };
            _modalStopBtn.AddToClassList("pd-sp-action-btn");
            _modalStopBtn.AddToClassList("pd-sp-action-btn--brake");
            actionsGrid.Add(_modalStopBtn);

            _modalEmergencyRecoveryBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                var sess = _getSession?.Invoke();
                if (sess?.Galaxy?.Ship == null) return;
                bool ok = MotherShipEngineControlSystem.TryEmergencyWarpRecovery(
                    sess.Galaxy.Ship, sess.Inventory, sess.ResourceMine, out var res);
                if (_modalEmergencyFeedbackLbl != null)
                {
                    _modalEmergencyFeedbackLbl.style.display = DisplayStyle.Flex;
                    _modalEmergencyFeedbackLbl.text = LocalizationCatalog.TranslateText(res.MessagePt ?? "", GameSettingsManager.CurrentLanguage);
                    _modalEmergencyFeedbackLbl.style.color = ok
                        ? new Color(0.40f, 1.00f, 0.72f)
                        : new Color(1.00f, 0.62f, 0.34f);
                }
                if (ok) sess.NotifyStateChanged();
                _onStateChanged?.Invoke();
            })
            {
                name = "SpaceBtnEmergencyWarpRecovery"
            };
            _modalEmergencyRecoveryBtn.AddToClassList("pd-sp-action-btn");
            _modalEmergencyRecoveryBtn.style.marginTop = 6;
            _modalEmergencyRecoveryBtn.style.width = Length.Percent(100);
            _modalEmergencyRecoveryBtn.style.backgroundColor = new Color(0.56f, 0.16f, 0.18f, 0.96f);
            _modalEmergencyRecoveryBtn.style.display = DisplayStyle.None;
            CosmicUi.SetButtonIconAndText(_modalEmergencyRecoveryBtn,
                "Textures/UI/SpaceCombat/Icons/icon_space_warp_alert",
                LocalizationCatalog.T("RESGATE DE EMERGÊNCIA (+5 COMB.)", "EMERGENCY WARP RECOVERY (+5 FUEL)"),
                14f, 6f);
            actionsCard.Add(_modalEmergencyRecoveryBtn);

            _modalEmergencyFeedbackLbl = new Label("") { name = "SpaceEmergencyRecoveryFeedback", pickingMode = PickingMode.Ignore };
            _modalEmergencyFeedbackLbl.style.fontSize = 10;
            _modalEmergencyFeedbackLbl.style.marginTop = 4;
            _modalEmergencyFeedbackLbl.style.whiteSpace = WhiteSpace.Normal;
            _modalEmergencyFeedbackLbl.style.display = DisplayStyle.None;
            actionsCard.Add(_modalEmergencyFeedbackLbl);

            UIInputBlocker.AllowFreeCursorModifierClicksInHierarchy(ModalScrim, disableFocusable: true);
        }

        private VisualElement BuildFramedBarGroup(
            string caption,
            string captionModifierClass,
            out Label captionLbl,
            out Label valLbl,
            out CosmicPlasmaBarElement bar,
            bool large,
            bool showCenterText = false)
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.AddToClassList("pd-sp-bar-group");

            var hdr = new VisualElement { pickingMode = PickingMode.Ignore };
            hdr.AddToClassList("pd-sp-bar-header");
            group.Add(hdr);

            captionLbl = new Label(caption) { pickingMode = PickingMode.Ignore };
            captionLbl.AddToClassList("pd-sp-bar-caption");
            if (!string.IsNullOrEmpty(captionModifierClass))
                captionLbl.AddToClassList(captionModifierClass);
            hdr.Add(captionLbl);

            valLbl = new Label("100%") { pickingMode = PickingMode.Ignore };
            valLbl.AddToClassList("pd-sp-bar-value");
            hdr.Add(valLbl);

            bar = new CosmicPlasmaBarElement(_barBezelTex, large, showCenterText);
            group.Add(bar);
            return group;
        }

        private VisualElement BuildStatChip(string key, string initialVal, bool goldValue, out Label keyLbl, out Label valueLbl)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-sp-stat-chip");

            keyLbl = new Label(key) { pickingMode = PickingMode.Ignore };
            keyLbl.AddToClassList("pd-sp-stat-key");
            chip.Add(keyLbl);

            valueLbl = new Label(initialVal) { pickingMode = PickingMode.Ignore };
            valueLbl.AddToClassList("pd-sp-stat-val");
            if (goldValue) valueLbl.AddToClassList("pd-sp-stat-val--gold");
            chip.Add(valueLbl);
            return chip;
        }

        private Button BuildPresetButton(string title, string sub, SpacePropulsionProfile profile, out Label titleLbl, out Label subLbl)
        {
            var btn = new Button(() =>
            {
                _getFlightCtrl()?.PhysicsWorld?.ApplyPropulsionProfile(profile);
                _onStateChanged?.Invoke();
            }) { text = "" };
            btn.AddToClassList("pd-sp-preset-btn");

            titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-sp-preset-name");
            subLbl = new Label(sub) { pickingMode = PickingMode.Ignore };
            subLbl.AddToClassList("pd-sp-preset-sub");
            btn.Add(titleLbl);
            btn.Add(subLbl);
            return btn;
        }

        private VisualElement BuildSliderBlock(
            string title,
            float min,
            float max,
            float initial,
            bool goldStyle,
            out Label titleLbl,
            out Slider slider,
            out Label readout,
            Action<float> onValueApplied,
            float stepDelta)
        {
            var block = new VisualElement();
            block.AddToClassList("pd-sp-slider-block");

            var hdr = new VisualElement { pickingMode = PickingMode.Ignore };
            hdr.AddToClassList("pd-sp-bar-header");
            block.Add(hdr);

            titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-sp-bar-caption");
            if (goldStyle) titleLbl.AddToClassList("pd-sp-bar-caption--gold");
            hdr.Add(titleLbl);

            readout = new Label($"{initial:0}%") { pickingMode = PickingMode.Ignore };
            readout.AddToClassList("pd-sp-bar-value");
            hdr.Add(readout);

            var row = new VisualElement();
            row.AddToClassList("pd-sp-slider-row");
            block.Add(row);

            var sl = new Slider(min, max) { value = initial };
            sl.AddToClassList("pd-sp-slider");
            if (goldStyle) sl.AddToClassList("pd-sp-slider--gold");
            sl.RegisterValueChangedCallback(evt =>
            {
                if (_suppressSliderCallbacks) return;
                onValueApplied?.Invoke(evt.newValue);
            });
            slider = sl;

            var minusBtn = new Button(() =>
            {
                float nv = Mathf.Clamp(sl.value - stepDelta, min, max);
                sl.value = nv;
            }) { text = "-" };
            minusBtn.AddToClassList("pd-sp-step-btn");
            row.Add(minusBtn);

            row.Add(sl);

            var plusBtn = new Button(() =>
            {
                float nv = Mathf.Clamp(sl.value + stepDelta, min, max);
                sl.value = nv;
            }) { text = "+" };
            plusBtn.AddToClassList("pd-sp-step-btn");
            row.Add(plusBtn);

            return block;
        }

        private void RefreshLocalizedChrome(GameLanguage lang)
        {
            _lastLocalizedLang = lang;
            if (_wingTurboCaption != null)
                _wingTurboCaption.text = LocalizationCatalog.T("TURBO", "TURBO", lang);
            if (_wingWarpCaption != null)
                _wingWarpCaption.text = LocalizationCatalog.T("COMB. DOBRA", "WARP FUEL", lang);
            if (_wingFooterHints != null)
                _wingFooterHints.text = LocalizationCatalog.T("[Z] RCS  ·  [O] ÓRBITA  ·  [U] PROPULSÃO", "[Z] RCS  ·  [O] ORBIT  ·  [U] PROPULSION", lang);
            if (_hudOpenModalBtn != null)
                _hudOpenModalBtn.text = LocalizationCatalog.T("[U] CONTROLE DE PROPULSÃO", "[U] PROPULSION CONTROL", lang);

            if (_modalKickerLbl != null)
                _modalKickerLbl.text = LocalizationCatalog.T("SISTEMA DE PROPULSÃO 6-DOF · NAVE-MÃE", "6-DOF PROPULSION DECK · MOTHERSHIP", lang);
            if (_modalTitleLabel != null)
                _modalTitleLabel.text = LocalizationCatalog.T("CONTROLE DE VELOCIDADE & DOBRA", "VELOCITY & WARP CONTROL", lang);
            if (_modalCloseBtn != null)
                CosmicUi.SetButtonIconAndText(_modalCloseBtn, "Textures/UI/PlanetaryConquest/Icons/icon_pc_close",
                    LocalizationCatalog.T("FECHAR [ESC / U]", "CLOSE [ESC / U]", lang), 13f, 5f);

            if (_modalSpeedCardTitle != null)
                _modalSpeedCardTitle.text = LocalizationCatalog.T("VELOCÍMETRO & TELEMETRIA ORBITAL", "SPEEDOMETER & ORBITAL TELEMETRY", lang);
            if (_modalStatGKey != null) _modalStatGKey.text = LocalizationCatalog.T("FORÇA G", "G-FORCE", lang);
            if (_modalStatGravKey != null) _modalStatGravKey.text = LocalizationCatalog.T("GRAVIDADE", "GRAVITY", lang);
            if (_modalStatMagKey != null) _modalStatMagKey.text = LocalizationCatalog.T("CAMPO MAG", "MAG FIELD", lang);
            if (_modalStatOrbitKey != null) _modalStatOrbitKey.text = LocalizationCatalog.T("VEL. ORBITAL", "ORBITAL SPD", lang);
            if (_modalStatEscapeKey != null) _modalStatEscapeKey.text = LocalizationCatalog.T("VEL. ESCAPE", "ESCAPE SPD", lang);

            if (_modalBarsCardTitle != null)
                _modalBarsCardTitle.text = LocalizationCatalog.T("BARRAS DE PLASMA DOS REATORES", "REACTOR PLASMA BARS", lang);
            if (_modalSpeedBarCaption != null)
                _modalSpeedBarCaption.text = LocalizationCatalog.T("EMPUXO ATUAL vs. TETO IÔNICO", "CURRENT THRUST vs. ION CAP", lang);
            if (_modalBoostBarCaption != null)
                _modalBoostBarCaption.text = LocalizationCatalog.T("REATOR DE PÓS-COMBUSTÃO (BOOST)", "AFTERBURNER REACTOR (BOOST)", lang);
            if (_modalWarpBarCaption != null)
                _modalWarpBarCaption.text = LocalizationCatalog.T("NÚCLEO DE COMBUSTÍVEL DE DOBRA", "QUANTUM WARP FUEL CORE", lang);

            if (_modalPresetCardTitle != null)
                _modalPresetCardTitle.text = LocalizationCatalog.T("PERFIS DE POTÊNCIA DO MOTOR", "ENGINE POWER PROFILES", lang);
            if (_presetDockingTitle != null) _presetDockingTitle.text = LocalizationCatalog.T("ACOPLAGEM · 25%", "DOCKING · 25%", lang);
            if (_presetDockingSub != null) _presetDockingSub.text = LocalizationCatalog.T("Manobra orbital de precisão", "Precision docking thrust", lang);
            if (_presetTacticalTitle != null) _presetTacticalTitle.text = LocalizationCatalog.T("TÁTICO · 60%", "TACTICAL · 60%", lang);
            if (_presetTacticalSub != null) _presetTacticalSub.text = LocalizationCatalog.T("Curvas fechadas em combate", "Tight combat dogfighting", lang);
            if (_presetCruiseTitle != null) _presetCruiseTitle.text = LocalizationCatalog.T("CRUZEIRO · 100%", "CRUISE · 100%", lang);
            if (_presetCruiseSub != null) _presetCruiseSub.text = LocalizationCatalog.T("Velocidade nominal da Nave-Mãe", "Standard flagship cruise", lang);
            if (_presetOverdriveTitle != null) _presetOverdriveTitle.text = LocalizationCatalog.T("SOBRECARGA · 135%", "OVERDRIVE · 135%", lang);
            if (_presetOverdriveSub != null) _presetOverdriveSub.text = LocalizationCatalog.T("Empuxo iônico máximo liberado", "Maximum ion overdrive", lang);

            if (_modalSlidersCardTitle != null)
                _modalSlidersCardTitle.text = LocalizationCatalog.T("CONTROLE FINO DE VELOCIDADE & CRUZEIRO", "FINE VELOCITY & AUTO-CRUISE CONTROL", lang);
            if (_limiterTitleLbl != null)
                _limiterTitleLbl.text = LocalizationCatalog.T("LIMITADOR DE VELOCIDADE (15% – 150%)", "SPEED LIMITER (15% – 150%)", lang);
            if (_cruiseTitleLbl != null)
                _cruiseTitleLbl.text = LocalizationCatalog.T("PILOTO AUTOMÁTICO DE CRUZEIRO (0% – 100%)", "AUTO-CRUISE THROTTLE (0% – 100%)", lang);

            if (_modalActionsCardTitle != null)
                _modalActionsCardTitle.text = LocalizationCatalog.T("SISTEMAS DE ESTABILIZAÇÃO & DOBRA", "STABILIZATION & QUANTUM SYSTEMS", lang);
            if (_modalStopBtn != null)
                _modalStopBtn.text = LocalizationCatalog.T("[X] PARADA TOTAL", "[X] FULL STOP", lang);
            if (_modalEmergencyRecoveryBtn != null)
                CosmicUi.SetButtonIconAndText(_modalEmergencyRecoveryBtn,
                    "Textures/UI/SpaceCombat/Icons/icon_space_warp_alert",
                    LocalizationCatalog.T("RESGATE DE EMERGÊNCIA (+5 COMB.)", "EMERGENCY WARP RECOVERY (+5 FUEL)", lang),
                    14f, 6f);
        }

        public void TickPlasma(float dt)
        {
            // Legacy stacked HUD bars are hidden under the curved cosmic wing; only tick live modal bars.
            if (IsModalOpen)
            {
                _modalSpeedBar?.Tick(dt);
                _modalBoostBar?.Tick(dt);
                _modalWarpBar?.Tick(dt);
            }
        }

        public void Refresh(
            SpaceFlightTelemetry tel,
            SpaceFlightWorld3DController flightCtrl,
            Func<float, string> formatSpeed,
            Func<float, string> formatDistance)
        {
            if (HudCard == null || flightCtrl == null) return;
            var activeLang = GameSettingsManager.CurrentLanguage;
            if (activeLang != _lastLocalizedLang)
                RefreshLocalizedChrome(activeLang);

            // Mantém o card sempre limpo acima do Chat quando o Chat estiver aberto na zona inferior esquerda
            bool chatOpen = GlobalOnlineChatOverlay.Instance != null
                && !GlobalOnlineChatOverlay.Instance.IsCollapsed
                && GlobalOnlineChatOverlay.Instance.IsOccupyingDefaultBottomLeft;
            HudCard.EnableInClassList("pd-sp-hud-card--chat-open", chatOpen);
            float livePanelH = HudCard.panel?.visualTree != null ? HudCard.panel.visualTree.resolvedStyle.height : 0f;
            ApplyHudBottomClearance(chatOpen, livePanelH);

            var combat = flightCtrl.CombatState;
            string speedText = tel.WarpActive
                ? $"{formatSpeed(tel.SpeedMetersPerSec)} ∞"
                : formatSpeed(tel.SpeedMetersPerSec);

            _hudSpeedLabel.text = speedText;
            if (_wingThrustCaption != null)
                _wingThrustCaption.text = LocalizationCatalog.T("EMPUXO", "THRUST") + " · " + speedText;
            _hudSpeedLabel.EnableInClassList("pd-sp-speed-value--warp", tel.WarpActive);
            _hudSpeedLabel.EnableInClassList("pd-sp-speed-value--boost", !tel.WarpActive && (combat.IsWarpSurgeActive || flightCtrl.ThrusterBoostBlend01 > 0.35f));

            string stage;
            Color stageCol;
            CosmicPlasmaBarTheme speedTheme;
            if (tel.IsWarpEscapeRequired)
            {
                stage = LocalizationCatalog.T("BURACO NEGRO · DOBRA [TAB]!", "BLACK HOLE · WARP [TAB]!");
                stageCol = new Color(1.00f, 0.34f, 0.46f);
                speedTheme = CosmicPlasmaBarTheme.CriticalCrimson;
            }
            else if (tel.IsDirectionalWarp)
            {
                stage = LocalizationCatalog.T("BURACO DE MINHOCA · ∞", "WORMHOLE · ∞");
                stageCol = new Color(0.42f, 0.96f, 1.00f);
                speedTheme = CosmicPlasmaBarTheme.CosmicWarp;
            }
            else if (tel.WarpActive)
            {
                stage = LocalizationCatalog.T("DOBRA QUÂNTICA · ∞", "QUANTUM WARP · ∞");
                stageCol = new Color(0.86f, 0.56f, 1.00f);
                speedTheme = CosmicPlasmaBarTheme.CosmicWarp;
            }
            else if (combat.IsWarpSurgeActive)
            {
                stage = LocalizationCatalog.T("TURBO SUPERNOVA", "SUPERNOVA SURGE");
                stageCol = new Color(1.00f, 0.80f, 0.24f);
                speedTheme = CosmicPlasmaBarTheme.SolarOverdrive;
            }
            else if (flightCtrl.ThrusterBoostBlend01 > 0.35f)
            {
                stage = LocalizationCatalog.T("PÓS-COMBUSTOR", "AFTERBURNER");
                stageCol = new Color(1.00f, 0.72f, 0.26f);
                speedTheme = CosmicPlasmaBarTheme.SolarOverdrive;
            }
            else if (tel.CruiseThrottleRatio > 0.02f)
            {
                stage = LocalizationCatalog.T($"PILOTO CRUZEIRO {Mathf.RoundToInt(tel.CruiseThrottleRatio * 100f)}%", $"AUTO-CRUISE {Mathf.RoundToInt(tel.CruiseThrottleRatio * 100f)}%");
                stageCol = new Color(0.42f, 1.00f, 0.78f);
                speedTheme = CosmicPlasmaBarTheme.EmeraldOrbit;
            }
            else
            {
                stage = LocalizationCatalog.T("CRUZEIRO IÔNICO", "ION CRUISE");
                stageCol = new Color(0.32f, 0.94f, 1.00f);
                speedTheme = CosmicPlasmaBarTheme.CyanIon;
            }

            _hudStagePill.text = stage;
            _hudStagePill.style.color = stageCol;

            int limPct = Mathf.RoundToInt(Mathf.Max(0.15f, tel.SpeedLimiterRatio) * 100f);
            _hudLimitPill.text = $"LIM {limPct}%";

            _hudGForceLabel.text = $"G: {tel.GForce:0.00}";
            _hudGravLabel.text = $"GRAV: {tel.GravityPullMetersPerSec2:0.0} m/s²";

            string magFormatted = FormatMagneticField(tel.MagneticFieldGauss);
            if (_hudMagLabel != null)
            {
                _hudMagLabel.text = $"MAG: {magFormatted}";
                bool extremeMag = tel.IsNearBlackHole || tel.MagneticFieldGauss >= 400f;
                bool strongMag = !extremeMag && (tel.IsInSolarMagneticStorm || tel.MagneticFieldGauss >= 8f);
                _hudMagLabel.EnableInClassList("pd-sp-mag--extreme", extremeMag);
                _hudMagLabel.EnableInClassList("pd-sp-mag--strong", strongMag);
            }

            float speedFill01 = tel.WarpActive ? 1f : Mathf.Clamp01(tel.SpeedOfLimit01);
            string speedPctStr = tel.WarpActive ? "∞ MAX" : $"{Mathf.RoundToInt(speedFill01 * 100f)}%";
            _hudSpeedBarVal.text = speedPctStr;
            if (_wingThrustVal != null) _wingThrustVal.text = speedPctStr;
            _hudSpeedBar.SetState(speedFill01, speedTheme, infiniteWarp: tel.WarpActive);

            float boost01 = Mathf.Clamp01(tel.BoostEnergy01);
            var boostTheme = (tel.WarpActive || combat.IsWarpSurgeActive) ? CosmicPlasmaBarTheme.SolarOverdrive : CosmicPlasmaBarTheme.CyanIon;
            _hudBoostBarVal.text = $"{Mathf.RoundToInt(boost01 * 100f)}%";
            if (_wingTurboVal != null) _wingTurboVal.text = _hudBoostBarVal.text;
            _hudBoostBar.SetState(boost01, boostTheme, infiniteWarp: false);

            float fuel01 = Mathf.Clamp01(tel.WarpFuel01);
            string rateStr = tel.WarpActive
                ? $" (-{tel.WarpFuelBurnPerSec:0.#}/s)"
                : (tel.WarpFuelRegenPerSec > 0.05f ? $" (+{tel.WarpFuelRegenPerSec:0.#}/s)" : "");
            _hudWarpFuelCaption.text = LocalizationCatalog.T("COMB. DOBRA", "WARP FUEL");
            _hudWarpFuelVal.text = $"{tel.WarpFuel:0}/{tel.MaxWarpFuel:0}{rateStr}";
            if (_wingWarpVal != null) _wingWarpVal.text = $"{tel.WarpFuel:0}/{tel.MaxWarpFuel:0}";
            var fuelTheme = tel.IsWarpFuelDepleted
                ? CosmicPlasmaBarTheme.CriticalCrimson
                : (tel.IsWarpFuelLow ? CosmicPlasmaBarTheme.SolarOverdrive : CosmicPlasmaBarTheme.CosmicWarp);
            _hudWarpFuelBar.SetState(fuel01, fuelTheme, infiniteWarp: false);

            float fxDt = Time.unscaledDeltaTime > 0.0001f ? Time.unscaledDeltaTime : 0.016f;
            UpdateCurvedChannelFx(_curvedThrustFx, speedFill01, fxDt, new Color(0.55f, 0.96f, 1.00f), new Color(1.00f, 0.72f, 0.36f));
            UpdateCurvedChannelFx(_curvedTurboFx,  boost01,     fxDt, new Color(0.48f, 0.96f, 1.00f), new Color(1.00f, 0.58f, 0.32f));
            UpdateCurvedChannelFx(_curvedWarpFx,   fuel01,      fxDt, new Color(0.84f, 0.64f, 1.00f), new Color(1.00f, 0.44f, 0.24f));

            string massSuffix = FormatBodyMassTag(tel.DominantBodyMassEarthUnits, tel.DominantGravityClass);
            _hudOrbitMain.text = tel.IsNearBlackHole
                ? LocalizationCatalog.T(
                    $"SINGULARIDADE: {tel.DominantBodyName} ({formatDistance(tel.AltitudeAboveDominantBody)})",
                    $"SINGULARITY: {tel.DominantBodyName} ({formatDistance(tel.AltitudeAboveDominantBody)})")
                : LocalizationCatalog.T(
                    $"ÓRBITA: {tel.DominantBodyName} ({formatDistance(tel.AltitudeAboveDominantBody)}){massSuffix}",
                    $"ORBIT: {tel.DominantBodyName} ({formatDistance(tel.AltitudeAboveDominantBody)}){massSuffix}");
            string rotOrbSuffix = "";
            if (!tel.IsNearBlackHole && !string.IsNullOrEmpty(tel.DominantBodyId) && flightCtrl.PhysicsWorld != null)
            {
                var domBody = flightCtrl.PhysicsWorld.GetBody(tel.DominantBodyId);
                if (domBody != null && !domBody.IsStar)
                {
                    bool en = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
                    double absDayH = Math.Abs((double)domBody.RotationPeriodHours);
                    string dayStr = Mathf.Abs(domBody.RotationPeriodHours).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    if (!en) dayStr = dayStr.Replace('.', ',');
                    string retroTag = domBody.IsRetrograde ? " (R)" : "";
                    double orbKmS = domBody.RealOrbitalVelocityKmPerSec;
                    if (orbKmS > 0.05)
                    {
                        string vKmStr = orbKmS.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                        if (!en) vKmStr = vKmStr.Replace('.', ',');
                        rotOrbSuffix = $" | {vKmStr} km/s · {dayStr}h{retroTag}";
                    }
                    else if (absDayH > 0.05)
                    {
                        rotOrbSuffix = $" | {dayStr}h{retroTag}";
                    }
                }
            }
            _hudOrbitSub.text = tel.IsWarpEscapeRequired
                ? LocalizationCatalog.T($"ESCAPE IMPOSSÍVEL SEM DOBRA  |  MAG {magFormatted}", $"WARP ESCAPE ONLY  |  MAG {magFormatted}")
                : (string.IsNullOrEmpty(rotOrbSuffix)
                    ? $"V.ORB {tel.CircularOrbitalVelocity:0} · ESC {tel.EscapeVelocity:0} m/s"
                    : $"V.ORB {tel.CircularOrbitalVelocity:0} · ESC {tel.EscapeVelocity:0}{rotOrbSuffix}");
            _hudKillsSub.text = flightCtrl.TotalSpaceKills > 0
                ? LocalizationCatalog.T($"ABATES: {flightCtrl.TotalSpaceKills}  ·  SEQ ×{flightCtrl.CurrentKillStreak}", $"KILLS: {flightCtrl.TotalSpaceKills}  ·  STREAK ×{flightCtrl.CurrentKillStreak}")
                : LocalizationCatalog.T("ALVO: [R] TROCAR  ·  COMBATE 8 FASES", "TARGET: [R] CYCLE  ·  8-PHASE COMBAT");

            string rcsText = tel.FlightAssistOn
                ? LocalizationCatalog.T("[Z] RCS ASSIST", "[Z] RCS ASSIST")
                : LocalizationCatalog.T("[Z] NEWTON PURO", "[Z] PURE NEWTON");
            string orbText = tel.OrbitMatchActive
                ? LocalizationCatalog.T("[O] ÓRBITA ON", "[O] ORBIT ON")
                : LocalizationCatalog.T("[O] SINC ÓRBITA", "[O] MATCH ORBIT");

            _hudRcsBtn.text = rcsText;
            _hudRcsBtn.EnableInClassList("pd-sp-mini-btn--newton", !tel.FlightAssistOn);
            _hudOrbitBtn.text = orbText;
            _hudOrbitBtn.EnableInClassList("pd-sp-mini-btn--orbit-on", tel.OrbitMatchActive);

            if (!IsModalOpen) return;

            // Atualiza Modal Panorâmico ao vivo
            _modalStagePill.text = stage;
            _modalStagePill.style.color = stageCol;
            _modalSpeedBig.text = speedText;
            _modalOrbitBodyLine.text = _hudOrbitMain.text;
            _modalStatG.text = $"{tel.GForce:0.00} G";
            _modalStatGrav.text = $"{tel.GravityPullMetersPerSec2:0.0} m/s²";
            if (_modalStatMag != null) _modalStatMag.text = magFormatted;
            _modalStatOrbit.text = $"{tel.CircularOrbitalVelocity:0} m/s";
            _modalStatEscape.text = tel.IsNearBlackHole
                ? LocalizationCatalog.T("DOBRA [TAB]", "WARP [TAB]")
                : $"{tel.EscapeVelocity:0} m/s";

            string capInfo = tel.WarpActive
                ? "∞ m/s"
                : $"{tel.SpeedMetersPerSec:0.0} / {tel.EffectiveMaxNormalSpeed:0} m/s";
            _modalSpeedBarVal.text = speedPctStr;
            _modalSpeedBar.SetState(speedFill01, speedTheme, infiniteWarp: tel.WarpActive, centerText: capInfo);

            _modalBoostBarVal.text = $"{Mathf.RoundToInt(boost01 * 100f)}%";
            _modalBoostBar.SetState(boost01, boostTheme, infiniteWarp: false, centerText: $"BOOST {Mathf.RoundToInt(boost01 * 100f)}%");

            _modalWarpBarVal.text = _hudWarpFuelVal.text;
            _modalWarpBar.SetState(fuel01, fuelTheme, infiniteWarp: false, centerText: $"{Mathf.RoundToInt(fuel01 * 100f)}%  ·  {tel.WarpFuel:0}/{tel.MaxWarpFuel:0}");

            _presetDockingBtn.EnableInClassList("pd-sp-preset-btn--active", tel.PropulsionProfile == SpacePropulsionProfile.Docking);
            _presetTacticalBtn.EnableInClassList("pd-sp-preset-btn--active", tel.PropulsionProfile == SpacePropulsionProfile.Tactical);
            _presetCruiseBtn.EnableInClassList("pd-sp-preset-btn--active", tel.PropulsionProfile == SpacePropulsionProfile.Cruise);
            _presetOverdriveBtn.EnableInClassList("pd-sp-preset-btn--overdrive-active", tel.PropulsionProfile == SpacePropulsionProfile.Overdrive);

            _suppressSliderCallbacks = true;
            _limiterSlider.SetValueWithoutNotify(limPct);
            _limiterReadout.text = $"{limPct}%  ({tel.EffectiveMaxNormalSpeed:0} m/s)";
            int cruisePct = Mathf.RoundToInt(Mathf.Clamp01(tel.CruiseThrottleRatio) * 100f);
            _cruiseSlider.SetValueWithoutNotify(cruisePct);
            _cruiseReadout.text = cruisePct > 0
                ? LocalizationCatalog.T($"{cruisePct}% ATIVO", $"{cruisePct}% ACTIVE")
                : LocalizationCatalog.T("DESLIGADO", "OFF");
            _suppressSliderCallbacks = false;

            _modalRcsBtn.text = rcsText;
            _modalRcsBtn.EnableInClassList("pd-sp-mini-btn--newton", !tel.FlightAssistOn);
            _modalOrbitBtn.text = orbText;
            _modalOrbitBtn.EnableInClassList("pd-sp-mini-btn--orbit-on", tel.OrbitMatchActive);
            _modalWarpBtn.text = tel.WarpActive
                ? LocalizationCatalog.T("[TAB] SAIR DA DOBRA", "[TAB] EXIT WARP")
                : (tel.IsWarpEscapeRequired
                    ? LocalizationCatalog.T("[TAB] FUGIR POR DOBRA!", "[TAB] WARP ESCAPE!")
                    : LocalizationCatalog.T("[TAB] ENGATAR DOBRA", "[TAB] ENGAGE WARP"));

            if (_modalEmergencyRecoveryBtn != null)
            {
                var sess = _getSession?.Invoke();
                bool galacticEmpty = sess?.Galaxy?.Ship != null && sess.Galaxy.Ship.Fuel <= 0;
                bool showRescue = galacticEmpty || tel.IsWarpFuelDepleted;
                _modalEmergencyRecoveryBtn.style.display = showRescue ? DisplayStyle.Flex : DisplayStyle.None;
                if (showRescue)
                {
                    bool canFree = sess?.Galaxy?.Ship != null
                        && MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(sess.Galaxy.Ship, sess.Inventory, sess.ResourceMine);
                    _modalEmergencyRecoveryBtn.SetEnabled(canFree || galacticEmpty);
                    _modalEmergencyRecoveryBtn.style.opacity = canFree ? 1f : 0.72f;
                }
            }
        }

        private static void UpdateCurvedChannelFx(CurvedChannelFx fx, float fill01, float dt, Color growTint, Color drainTint)
        {
            if (fx == null || fx.ClipWrap == null) return;
            fill01 = Mathf.Clamp01(fill01);
            fx.ClipWrap.style.width = Length.Percent(fill01 * 100f);

            float rawDelta = fx.PrevFill01 >= 0f ? (fill01 - fx.PrevFill01) / Mathf.Max(0.004f, dt) : 0f;
            fx.PrevFill01 = fill01;
            fx.SmoothDelta = Mathf.Lerp(fx.SmoothDelta, rawDelta, Mathf.Clamp01(dt * 10f));

            bool growing = fx.SmoothDelta > 0.018f;
            bool draining = fx.SmoothDelta < -0.018f;

            float speed = growing ? 2.15f : (draining ? -2.65f : 0.48f);
            fx.FlowPhase = (fx.FlowPhase + dt * speed) % 100f;

            float crackle = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (draining ? 24f : (growing ? 16f : 7f)));
            if (fx.LightningImg != null)
            {
                float shiftPx = Mathf.Sin(fx.FlowPhase * 6.2831f) * (draining ? -9f : (growing ? 9f : 3.5f));
                fx.LightningImg.style.translate = new Translate(shiftPx, 0f);
                fx.LightningImg.style.opacity = fill01 <= 0.02f ? 0f : (draining ? Mathf.Lerp(0.74f, 1.00f, crackle) : (growing ? Mathf.Lerp(0.70f, 0.98f, crackle) : Mathf.Lerp(0.42f, 0.68f, crackle)));
                fx.LightningImg.tintColor = draining
                    ? Color.Lerp(drainTint, Color.white, crackle * 0.45f)
                    : (growing ? Color.Lerp(growTint, Color.white, crackle * 0.40f) : Color.white);
            }

            if (fx.SparkTipImg != null)
            {
                bool showTip = fill01 > 0.03f && (growing || draining || fill01 < 0.995f);
                fx.SparkTipImg.style.display = showTip ? DisplayStyle.Flex : DisplayStyle.None;
                if (showTip)
                {
                    float t = fill01;
                    float omt = 1f - t;
                    float yPct = omt * omt * fx.YStartPct + 2f * omt * t * fx.YMidPct + t * t * fx.YEndPct;
                    fx.SparkTipImg.style.left = Length.Percent(t * 100f);
                    fx.SparkTipImg.style.top = Length.Percent(yPct);
                    float s = draining ? Mathf.Lerp(1.05f, 1.38f, crackle) : (growing ? Mathf.Lerp(0.95f, 1.24f, crackle) : Mathf.Lerp(0.72f, 0.92f, crackle));
                    fx.SparkTipImg.style.scale = new Scale(new Vector3(s, s, 1f));
                    fx.SparkTipImg.tintColor = draining ? drainTint : growTint;
                }
            }
        }

        public static string FormatMagneticField(float gauss)
        {
            if (gauss >= 1_000_000f) return $"{gauss / 1_000_000f:0.00} MG";
            if (gauss >= 1_000f) return $"{gauss / 1_000f:0.00} kG";
            if (gauss >= 10f) return $"{gauss:0.0} G";
            if (gauss >= 0.1f) return $"{gauss:0.00} G";
            return $"{gauss * 1000f:0} mG";
        }

        private static string FormatBodyMassTag(float massEarth, CelestialGravityClass gClass)
        {
            if (massEarth <= 0.01f) return "";
            bool en = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string earthUnit = en ? "M Earth" : "M Terra";
            string sunUnit = en ? "M Sun" : "M Sol";
            if (gClass == CelestialGravityClass.SolarStar)
                return en ? $" · 1.0 {sunUnit}" : $" · 1,0 {sunUnit}";
            if (gClass == CelestialGravityClass.BlackHoleSingularity)
            {
                string s = (massEarth / PlanetOrbitalPhysicsCatalog.SunMassEarthUnits).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                if (!en) s = s.Replace('.', ',');
                return $" · {s} {sunUnit}";
            }
            string fmt = massEarth >= 10f ? "0" : "0.0";
            string mStr = massEarth.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
            if (!en) mStr = mStr.Replace('.', ',');
            return $" · {mStr} {earthUnit}";
        }
    }
}
