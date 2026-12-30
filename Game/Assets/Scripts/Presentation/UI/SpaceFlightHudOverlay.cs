using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cockpit HUD Aeroespacial Cósmico Neon para o Mapa Espacial 3D (<see cref="GameModeState.SpaceFlight3D"/>):
    /// - Arquitetura segura Unity 6 UI Toolkit (montado na raiz de UIThemeAndPanelManager, zero UIDocument aninhado).
    /// - Barra inferior estilo mundo aberto com Casco (Vida), Campo de Força (Escudo), Energia de Ataque (IA Regenerativa)
    ///   e 7 botões clicáveis de Skills da Nave ([1] Laser · [2] Mísseis · [3] Escudo · [4] Impulso · [5] IA Regen · [6/TAB] Dobra · [7] Mina Cósmica).
    /// - Barra superior de atalhos rápidos igual ao mundo aberto ([C] Nave · [M] Radar · [⚙] Config · [ESC] Interior).
    /// - Radar Estelar com scroll contido (zero vazamento visual fora do card) e contagem dinâmica de planetas.
    /// - Telemetria física 6-DOF compacta no canto inferior esquerdo + Prompt de órbita/pouso ([F]).
    /// </summary>
    public sealed partial class SpaceFlightHudOverlay : MonoBehaviour
    {
        private sealed class SkillSlotWidgets
        {
            public MothershipSkillId Id;
            public Button Btn;
            public Image IconImg;
            public VisualElement CdCurtain;
            public Label CdBigLbl;
            public VisualElement BuffBarTrack;
            public VisualElement BuffBarFill;
            public VisualElement PipsRow;
            public VisualElement[] PhasePips;
            public Label KeyLbl;
            public Label NameLbl;
            public Label CostOrCdLbl;
            public SlotOverloadVfxWidgets OverloadVfx;
            public bool LastWasOverloaded;
        }

        private static readonly Dictionary<string, Texture2D> SpaceArtCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public const string CosmicTopBarLeftArtResource = "Textures/UI/SpaceCombat/hud_cosmic_topbar_left";
        public const string CosmicVitalsCenterArtResource = "Textures/UI/SpaceCombat/hud_cosmic_vitals_center";
        public const string CosmicVitalsCenterOverlayArtResource = "Textures/UI/SpaceCombat/hud_cosmic_vitals_center_overlay";
        public const string CosmicLeftTacticalPanelArtResource = "Textures/UI/SpaceCombat/hud_cosmic_left_tactical_panel";
        public const string CosmicWingRightArtResource = "Textures/UI/SpaceCombat/hud_cosmic_wing_right";
        public const string CosmicAtlasFrameArtResource = "Textures/UI/SpaceCombat/hud_cosmic_atlas_frame";
        public const string CosmicStarAtlasOuterFrameResource = "Textures/UI/SpaceCombat/StarAtlas/star_atlas_outer_frame";
        public const string CosmicStarAtlasPanelFrameResource = "Textures/UI/SpaceCombat/StarAtlas/star_atlas_panel_frame";
        public const string CosmicStarAtlasCrestEmblemResource = "Textures/UI/SpaceCombat/StarAtlas/star_atlas_crest_emblem";
        public const string CosmicBarEmeraldArtResource = "Textures/UI/SpaceCombat/hud_cosmic_bar_emerald";
        public const string CosmicBarCyanArtResource = "Textures/UI/SpaceCombat/hud_cosmic_bar_cyan";
        public const string CosmicBarEnergyArtResource = "Textures/UI/SpaceCombat/hud_cosmic_bar_energy";
        public const string CosmicThrustRulerArtResource = "Textures/UI/SpaceCombat/hud_cosmic_thrust_ruler";
        public const string CosmicBtnGoldArtResource = "Textures/UI/SpaceCombat/hud_cosmic_btn_gold";
        public const string CosmicBtnDarkArtResource = "Textures/UI/SpaceCombat/hud_cosmic_btn_dark";
        public const string CosmicPillAimArtResource = "Textures/UI/SpaceCombat/hud_cosmic_pill_aim";
        public const string CosmicCrosshairArtResource = "Textures/UI/SpaceCombat/hud_cosmic_crosshair";
        public const string CosmicRadarRingArtResource = "Textures/UI/SpaceCombat/hud_cosmic_radar_ring";
        public const string CosmicLockAllyArtResource = "Textures/UI/SpaceCombat/hud_cosmic_lock_ally";
        public const string CosmicLockHostileArtResource = "Textures/UI/SpaceCombat/hud_cosmic_lock_hostile";
        public const string CosmicSunArtResource = "Textures/UI/SpaceCombat/hud_cosmic_sun";
        public const string CosmicOctSlotEmptyArtResource = "Textures/UI/SpaceCombat/hud_cosmic_oct_slot_empty";
        public const string CosmicFxLightningEmeraldResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_lightning_emerald";
        public const string CosmicFxLightningCyanResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_lightning_cyan";
        public const string CosmicFxLightningEnergyResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_lightning_energy";
        public const string CosmicFxSparkTipResource = "Textures/UI/SpaceCombat/hud_cosmic_fx_spark_tip";
        public const string MissileLockOverlayUssResource = "UI/SpaceMissileLockOverlay";
        public const string MissileLockAcquiringArtResource = "Textures/UI/SpaceCombat/hud_missile_lock_acquiring";
        public const string MissileLockConfirmedArtResource = "Textures/UI/SpaceCombat/hud_missile_lock_confirmed";
        public const string MissileLeadPipArtResource = "Textures/UI/SpaceCombat/hud_missile_lead_pip";
        public const string RwrWarningVignetteArtResource = "Textures/UI/SpaceCombat/hud_rwr_warning_vignette";
        public const string RwrWarningIconResource = "Textures/UI/SpaceCombat/Icons/icon_space_missile_lock_warning";

        public static string ResolveOctagonalSkillIconPath(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.LaserTwin: return "Textures/UI/SpaceCombat/skill_space_laser_twin_oct";
                case MothershipSkillId.MissileSalvo: return "Textures/UI/SpaceCombat/skill_space_missile_salvo_oct";
                case MothershipSkillId.ForceFieldOvercharge: return "Textures/UI/SpaceCombat/skill_space_force_field_oct";
                case MothershipSkillId.WarpSurge: return "Textures/UI/SpaceCombat/skill_space_warp_surge_oct";
                case MothershipSkillId.RegenAiPulse: return "Textures/UI/SpaceCombat/skill_space_regen_ai_oct";
                case MothershipSkillId.QuantumWarp: return "Textures/UI/SpaceCombat/skill_space_quantum_warp_oct";
                case MothershipSkillId.CosmicMine: return "Textures/UI/SpaceCombat/skill_space_cosmic_mine_oct";
                default: return CosmicOctSlotEmptyArtResource;
            }
        }

        private static Color GetSkillSignatureTone(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.LaserTwin: return new Color(0.84f, 0.36f, 1.00f, 1f);
                case MothershipSkillId.MissileSalvo: return new Color(0.30f, 0.70f, 1.00f, 1f);
                case MothershipSkillId.ForceFieldOvercharge: return new Color(0.22f, 0.94f, 1.00f, 1f);
                case MothershipSkillId.WarpSurge: return new Color(0.94f, 0.36f, 0.98f, 1f);
                case MothershipSkillId.RegenAiPulse: return new Color(0.20f, 0.96f, 0.74f, 1f);
                case MothershipSkillId.QuantumWarp: return new Color(0.56f, 0.42f, 1.00f, 1f);
                case MothershipSkillId.CosmicMine: return new Color(1.00f, 0.64f, 0.20f, 1f);
                default: return Color.white;
            }
        }

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _standalonePs;
        private VisualElement _container;

        // Full-Screen AAA CSS/USS Wormhole Spacetime Distortion Overlay (pickingMode = Ignore)
        private StyleSheet _wormholeStyleSheet;
        private VisualElement _wormholeFxRoot;
        private TurboTimeDistortionElement _turboTimeCanvas;
        private VisualElement _wormholeStreaksPrimary;
        private VisualElement _wormholeStreaksSecondary;
        private VisualElement _wormholeChromaticCyan;
        private VisualElement _wormholeChromaticViolet;
        private VisualElement _wormholePortalPulseEl;
        private VisualElement _wormholeLightFlashEl;
        private VisualElement _wormholeBannerWrap;
        private VisualElement _wormholeBannerCard;
        private Label _wormholeBannerKicker;
        private Label _wormholeBannerTitle;
        private Label _wormholeBannerMetric;
        private Label _wormholeBannerHint;
        private VisualElement _wormholeCurvatureFill;

        // Full-Screen AAA CSS/USS Solar Radiance & Thermal Corona Overlay (pickingMode = Ignore)
        private StyleSheet _solarStyleSheet;
        private VisualElement _solarCssRoot;
        private VisualElement _solarLensFlareEl;
        private VisualElement _solarHeatRimOuter;
        private VisualElement _solarHeatRimInner;

        // Full-Screen AAA CSS/USS Black Hole Singularity & Magnetic Storm Overlay (pickingMode = Ignore)
        private StyleSheet _blackHoleOverlayStyleSheet;
        private VisualElement _bhMagOverlayRoot;
        private VisualElement _magStormRimOuter;
        private VisualElement _magStormRimInner;
        private VisualElement _bhLensVignetteOuter;
        private VisualElement _bhLensVignetteInner;
        private VisualElement _bhEscapeBannerWrap;
        private Label _bhEscapeBannerTitle;
        private Label _bhEscapeBannerSub;

        // Full-Screen AAA CSS/USS Cosmic Mine Chromatic Explosion Overlay & Remote Detonation [H] Dock
        private StyleSheet _mineStyleSheet;
        private VisualElement _mineBlastFxRoot;
        private VisualElement _mineBlastVignette;
        private VisualElement _mineBlastRingOuter;
        private VisualElement _mineBlastRingInner;
        private VisualElement _mineBlastBanner;
        private Label _mineBlastBannerPill;
        private VisualElement _mineRemoteDock;
        private readonly VisualElement[] _mineStatusPips = new VisualElement[SpaceFlightWorld3DController.MaxActiveCosmicMines];
        private Label _mineRemoteStatusLbl;
        private Button _mineRemoteDetonateBtn;
        private bool _wasMineRemoteDockVisible;

        // Full-Screen AAA CSS/USS Incoming Missile RWR Warning Overlay (pickingMode = Ignore)
        private StyleSheet _missileLockStyleSheet;
        private VisualElement _rwrFxRoot;
        private Image _rwrVignetteImg;
        private VisualElement _rwrBanner;
        private Image _rwrBannerIcon;
        private Label _rwrBannerLbl;
        private Texture2D _rwrVignetteTex;
        private Texture2D _rwrIconTex;

        // Full-Screen Head-On Ship Collision Screen-Edge Flash (pickingMode = Ignore)
        private VisualElement _shipCollisionFlashBorder;
        private bool _shipCollisionFlashActive;

        // Top-Center Orbital Dreadnought Boss Bar + Hardcore Kill+XP Modal + Grouped Kill Popups
        private VisualElement _bossTopWrap;
        private VisualElement _bossBarCard;
        private Label _bossNameLbl;
        private Label _bossMetaLbl;
        private VisualElement _bossShieldFill;
        private VisualElement _bossHpFill;
        private SpaceHardcoreKillHudView _hardcoreKillHud;

        // Center Tactical Overlay (Crosshair, Hit-Marker, 3D Lock-On Reticle, Missile Lock Stage, Lead Pip & Floating Damage Popups)
        private VisualElement _tacticalLayer;
        private Image _crosshairImg;
        private SpaceReticleWeaponGaugeView _reticleWeaponGauge;
        private VisualElement _hitMarkerRoot;
        private readonly List<VisualElement> _hitMarkerTicks = new List<VisualElement>(4);
        private VisualElement _lockBoxRoot;
        private Image _lockReticleImg;
        private VisualElement _lockMetaStack;
        private Label _lockRoleBadge;
        private Label _lockNameDistLbl;
        private VisualElement _lockShieldBg;
        private VisualElement _lockShieldFill;
        private AnunnakiPlasmaBarElement _lockHpPlasmaBar;
        private string _lastLockTargetName;
        private int _lastLockDistInt = -1;
        private VisualElement _missileLockStageRoot;
        private Image _missileLockReticleImg;
        private MissileLockRingElement _missileLockRingCanvas;
        private Label _missileLockBadgeLbl;
        private VisualElement _missileLockHoldTrack;
        private VisualElement _missileLockHoldFill;
        private Texture2D _missileAcquiringTex;
        private Texture2D _missileConfirmedTex;
        private VisualElement _leadPip;
        private Image _leadPipImg;
        private Texture2D _leadPipTex;
        private int _missileBtnPointerId = -1;
        private int _laserBtnPointerId = -1;
        private bool _laserPointerHoldUsed;
        private readonly List<Label> _damagePopupPool = new List<Label>(14);

        // Top-Right Radar
        private VisualElement _radarCard;
        private Label _radarTitle;
        private ScrollView _radarList;
        private Button _warpBtn;
        private bool _radarExpanded = true;
        // Mapa do Universo holográfico (compacto sempre ligado + vista expandida [M]) + Estúdio 3D do Sol compartilhado
        private SpaceStarMapSun3DStage _starMapSun3DStage;
        private SpaceUniverseStarMapView _compactMap;
        private SpaceUniverseStarMapView _expandedMap;
        private StyleSheet _starAtlasModalStyleSheet;
        private VisualElement _expandedMapOverlay;
        private VisualElement _expandedMapPanel;
        private VisualElement _expandedContentHost;
        private VisualElement _expandedHeader;
        private VisualElement _expandedSidePanel;
        private Label _mapInfoLabel;
        private Label _expandedInfoLabel;
        private Label _autopilotPill;
        private Button _expandedAutopilotBtn;
        private Button _expandedWarpBtn;
        private int _lastExpandedWarpVisualState = -1;
        private bool _starMapExpandedOpen;
        public bool IsStarMapExpanded => _starMapExpandedOpen;
        public VisualElement ExpandedStarMapElement => _expandedMapOverlay;
        private readonly Dictionary<string, (Button RowBtn, Label NameLbl, Label DistLbl)> _radarRows =
            new Dictionary<string, (Button, Label, Label)>();
        private int _lastTerraNovaGateGuards = -1;
        private readonly Dictionary<string, (Button RowBtn, Label DistLbl)> _blackHoleRadarRows =
            new Dictionary<string, (Button, Label)>();

        // Bottom-Left Telemetry & Next-Gen Propulsion Control Modal ([U]) + Tutorial de Primeiro Voo
        private SpacePropulsionControlView _propulsionControl;
        private SpaceFlightTutorialOverlay _tutorialOverlay;
        private SpaceShipSkillUxOverlay _uniqueSkillUxOverlay;
        private SpaceMonsterSkillUxOverlay _spaceMonsterSkillUxOverlay;
        private VisualElement _smDebuffScreenFx;
        private CosmicStoryCampaignModalView _cosmicStoryModal;
        private VisualElement _shipSwapDrawer;
        private Label _shipSwapTitleLbl;
        private ScrollView _shipSwapListScroll;
        private bool _shipSwapDrawerOpen;
        private VisualElement _bountiesDrawer;
        private Label _bountiesTitleLbl;
        private Button _bountiesRefreshBtn;
        private Label _bountiesEventBannerLbl;
        private ScrollView _bountiesListScroll;
        private bool _bountiesDrawerOpen;
        private float _bountyTimerTickAccum;
        private readonly List<(SpaceBountyContract Contract, Label TimerLbl)> _activeBountyTimerLabels =
            new List<(SpaceBountyContract, Label)>(8);
        private readonly Dictionary<string, SpaceBountyContract> _cachedBountiesById =
            new Dictionary<string, SpaceBountyContract>(StringComparer.OrdinalIgnoreCase);

        // Direct-to-Backpack Space Loot Strip (Obsidian + Real PNGs, right rail y:430..570, PickingMode.Ignore)
        private sealed class SpaceLootToastItem
        {
            public VisualElement Root;
            public Image IconImg;
            public Label NameLbl;
            public Label StatusLbl;
            public VisualElement OverflowBadge;
            public Label OverflowLbl;
            public SpaceLootGrantEntry Entry;
            public float RemainingSeconds;
            public GameLanguage BuiltLang;
        }
        private const int MaxVisibleSpaceLootToasts = 4;
        private const float SpaceLootToastDurationSeconds = 4.2f;
        private const float SpaceLootToastFadeSeconds = 0.85f;
        private VisualElement _lootToastStrip;
        private Label _lootToastHeaderLbl;
        private VisualElement _lootToastItemsRoot;
        private readonly List<SpaceLootToastItem> _lootToastItems = new List<SpaceLootToastItem>(6);
        private string _lastLootSourceName = string.Empty;
        private GameLanguage _lastLootHeaderLang = (GameLanguage)(-1);

        // Faixa Tática dos Atos Cósmicos II–X + Modal de Vitória/Derrota
        private VisualElement _cosmicTacticalStrip;
        private Label _cosmicTacticalBadgeLbl;
        private Label _cosmicTacticalObjLbl;
        private Label _cosmicTacticalAlertLbl;
        private float _lastCosmicTacticalStripTop = 56f;
        private VisualElement _cosmicActSummaryBackdrop;
        private bool _cosmicActSummaryOpen;
        private Label _cosmicActSummaryTitleLbl;
        private Label _cosmicActSummarySubLbl;
        private Label _cosmicActSummaryBodyLbl;
        private Button _cosmicActSummaryFlyBtn;
        private Button _cosmicActSummaryRetryBtn;
        private Button _cosmicActSummaryMothershipBtn;
        private CosmicActCompletionSummary _lastCosmicActSummary;
        private CosmicMissionCompletionEvent _pendingCaptainCompletionEvt;

        private VisualElement _telCard;

        // Bottom-Center Dock: Alert + Orbit Prompt + Hover Tooltip + Remote Mine Dock + Vitals + 7 AAA Art Skills
        private VisualElement _warningPillWrap;
        private VisualElement _warningPill;
        private Label _warningPillLbl;
        private Color _lastWarningBorderColor;
        private bool _hasLastWarningBorder;
        private float _lastWarningMaxWidth = -1f;
        private VisualElement _dockCard;
        private Label _dockTitle;
        private Label _dockSub;
        private Button _dockLandBtn;

        private VisualElement _skillTooltipCard;
        private Image _tooltipIconImg;
        private Label _tooltipTitleLbl;
        private Label _tooltipMetaLbl;
        private Label _tooltipDescLbl;
        private Label _tooltipPhasesLbl;
        private MothershipSkillId? _hoveredSkill;

        // Top-Left Controls Strip + Aim Assist Pill ([V])
        private VisualElement _topLeftCluster;
        private VisualElement _cachedXpDock;
        private Button _aimAssistBtn;
        private bool _lastAimAssistEnabled;

        // Top-Left Invulnerability Status Pill (directly under .space-xp-dock y:8..111)
        private VisualElement _invulnBadge;
        private Label _invulnLabel;
        private bool _lastInvulnVisible;
        private bool _lastInvulnFromTutorial;
        private bool _lastInvulnFromVideo;
        private GameLanguage _lastInvulnLang = (GameLanguage)(-1);

        // Bottom-Center Vitals Cradle + Left Tactical Dock + Bottom-Right Ornate Hex Skills Wing
        private const float LeftTacticalDockHeightPx = 136f;
        private VisualElement _centerWrap;
        private VisualElement _combatDock;
        private VisualElement _leftTacticalDock;
        private VisualElement _storyHudCard;
        private bool _lastLeftTacticalChatOpen;
        private float _lastLeftTacticalBottom = -1f;
        private float _lastRightRailRadioTop = -1f;
        private float _lastBottomScalePanelW = -1f;
        private float _lastBottomScalePanelH = -1f;
        private float _lastBottomScale = 1f;
        private VisualElement _skillsRightDock;
        private readonly Button[] _fleetOrderBtns = new Button[3];
        private AnunnakiPlasmaBarElement _fleetSupremacyBar;
        private Label _fleetSupremacyLbl;
        private int _lastFleetOrderInt = -1;
        private int _lastSupremacySignature = int.MinValue;
        private AnunnakiPlasmaBarElement _hullPlasmaBar;
        private Label _hullLbl;
        private AnunnakiPlasmaBarElement _shieldPlasmaBar;
        private Label _shieldLbl;
        private AnunnakiPlasmaBarElement _energyPlasmaBar;
        private Label _energyLbl;
        private VisualElement _hullCrystalFill;
        private VisualElement _shieldCrystalFill;
        private VisualElement _energyCrystalFill;
        private Image _hullLightningImg;
        private Image _shieldLightningImg;
        private Image _energyLightningImg;
        private Image _hullSparkTip;
        private Image _shieldSparkTip;
        private Image _energySparkTip;
        private float _prevHullPct = -1f, _prevShieldPct = -1f, _prevEnergyPct = -1f;
        private float _hullFlowPhase, _shieldFlowPhase, _energyFlowPhase;
        private Texture2D _crosshairCyanTex;
        private Texture2D _crosshairHostileTex;
        private Label _statsStripLbl;
        private int _lastHullInt = -1, _lastMaxHullInt = -1, _lastHullRegenTenths = -1;
        private int _lastShieldInt = -1, _lastMaxShieldInt = -1;
        private bool _lastShieldOvercharged;
        private int _lastEnergyInt = -1, _lastMaxEnergyInt = -1, _lastEnergyRegenTenths = -1;
        private int _lastStatsSignature = int.MinValue;
        private readonly int[] _lastSkillCdTenths = { -1, -1, -1, -1, -1, -1, -1 };
        private GameLanguage _lastSkillLang = (GameLanguage)(-1);
        private GameLanguage _lastHudLang = (GameLanguage)(-1);
        private float _lastDockVfxUnscaledTime = -1f;
        private readonly List<SkillSlotWidgets> _skillWidgets = new List<SkillSlotWidgets>(7);

        private GameSession _session;
        private SpaceFlightWorld3DController _flightCtrl;
        private Action _onReturnToMotherShip;
        private Action _onOpenSettings;
        private bool _isBuilt;
        private bool _isVisible;
        private float _radarRefreshAccum;

        public bool IsBuilt => _isBuilt;
        public bool IsVisible => _isVisible;
        public bool HasWormholeOverlayBuilt => _wormholeFxRoot != null && _wormholeStyleSheet != null;
        public bool HasSolarCssOverlayBuilt => _solarCssRoot != null && _solarStyleSheet != null;
        public bool HasMineExplosionOverlayBuilt => _mineBlastFxRoot != null && _mineStyleSheet != null && _mineRemoteDock != null;
        public bool HasHardcoreKillHudBuilt => _hardcoreKillHud != null && _hardcoreKillHud.LoadedStyleSheet != null && _hardcoreKillHud.LoadedFrameTexture != null;
        public bool IsHardcoreKillModalVisible => _hardcoreKillHud != null && _hardcoreKillHud.IsModalVisible;
        public int HardcoreKillActivePopupCount => _hardcoreKillHud != null ? _hardcoreKillHud.ActivePopupCount : 0;
        public SpaceHardcoreKillHudView HardcoreKillHud => _hardcoreKillHud;
        public bool HasWarpFuelHudBar => _propulsionControl != null && _propulsionControl.HasWarpFuelBar;
        public SpacePropulsionControlView PropulsionControl => _propulsionControl;
        public int ClickableSkillButtonCount => _skillWidgets.Count;
        public int DamagePopupPoolCount => _damagePopupPool.Count;
        public bool HasCrosshairArt => _crosshairImg != null && _crosshairImg.image != null;
        public int SkillSlotsWithArtCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _skillWidgets.Count; i++)
                    if (_skillWidgets[i].IconImg != null && _skillWidgets[i].IconImg.image != null) c++;
                return c;
            }
        }
        public VisualElement RadarCardElement => _radarCard;
        public ScrollView RadarScrollView => _radarList;

        public void Initialize(
            GameSession session,
            SpaceFlightWorld3DController flightCtrl,
            Action onReturnToMotherShip,
            Action onOpenShipMenu = null,
            Action onOpenSettings = null,
            UIThemeAndPanelManager uiTheme = null)
        {
            if (_flightCtrl != null)
            {
                _flightCtrl.OnHardcoreKillEvent -= HandleHardcoreKillEvent;
                _flightCtrl.OnCosmicStoryModalRequested -= OpenCosmicStoryModal;
                _flightCtrl.OnCosmicActSummaryReady -= HandleCosmicActSummaryReady;
                _flightCtrl.OnCosmicStoryMissionCompleted -= HandleCosmicStoryMissionCompleted;
                _flightCtrl.OnSpaceBountiesChanged -= RefreshBountiesDrawer;
                _flightCtrl.OnRadarDiscoveryChanged -= RebuildRadarList;
            }
            _pendingCaptainCompletionEvt = null;

            _session = session;
            _flightCtrl = flightCtrl;
            _onReturnToMotherShip = onReturnToMotherShip;
            _onOpenSettings = onOpenSettings;
            _uiTheme = uiTheme;
            EnsureBuilt();
            if (_flightCtrl != null)
            {
                _flightCtrl.OnHardcoreKillEvent += HandleHardcoreKillEvent;
                _flightCtrl.OnCosmicStoryModalRequested += OpenCosmicStoryModal;
                _flightCtrl.OnCosmicActSummaryReady += HandleCosmicActSummaryReady;
                _flightCtrl.OnCosmicStoryMissionCompleted += HandleCosmicStoryMissionCompleted;
                _flightCtrl.OnSpaceBountiesChanged += RefreshBountiesDrawer;
                _flightCtrl.OnRadarDiscoveryChanged += RebuildRadarList;
            }
            RebuildRadarList();
            RefreshBountiesDrawer();
            SetVisible(false);
            if (Application.isPlaying && _session != null)
                GlobalOnlineChatOverlay.EnsureActive(_session);
        }

        public bool IsCosmicStoryModalOpen => _cosmicStoryModal != null && _cosmicStoryModal.IsOpen;

        public void OpenCosmicStoryModal()
        {
            if (!_isVisible || _session == null) return;
            EnsureBuilt();
            if (_cosmicStoryModal == null)
            {
                _cosmicStoryModal = GetComponent<CosmicStoryCampaignModalView>() ?? gameObject.AddComponent<CosmicStoryCampaignModalView>();
                _cosmicStoryModal.Initialize(
                    _uiTheme,
                    onClose: CloseCosmicStoryModal,
                    onLaunchStoryAct: actId =>
                    {
                        CloseCosmicStoryModal();
                        _flightCtrl?.StartCosmicStoryAct(actId);
                    });
            }
            _cosmicStoryModal.Open(_session);
            if (_cosmicStoryModal.IsOpen)
            {
                UIInputBlocker.SetModalOpen("SpaceCosmicStoryModal", true);
                GameCursorTheme.SetUiPointerRequired("SpaceCosmicStoryModal", true);
            }
        }

        public void CloseCosmicStoryModal()
        {
            _cosmicStoryModal?.Hide();
            UIInputBlocker.SetModalOpen("SpaceCosmicStoryModal", false);
            GameCursorTheme.SetUiPointerRequired("SpaceCosmicStoryModal", false);
        }

        private void HandleHardcoreKillEvent(SpaceHardcoreKillEvent evt)
        {
            if (!_isBuilt || _hardcoreKillHud == null) return;
            // On fatal player death, SpaceDeathModalOverlay owns the full death & respawn choice UI;
            // keep direct non-fatal TriggerPlayerShipExplosionDebris tests intact (IsSpaceShipDead == false).
            if (evt.IsPlayerShipBreakup && _flightCtrl != null && _flightCtrl.IsSpaceShipDead)
            {
                _hardcoreKillHud.HideImmediate();
                _pendingCaptainCompletionEvt = null;
                if (CaptainMissionModalOverlay.IsAnyOpen)
                    CaptainMissionModalOverlay.EnsureInstance().Close();
                if (_cosmicActSummaryBackdrop != null && _cosmicActSummaryBackdrop.style.display == DisplayStyle.Flex)
                    CloseCosmicActSummaryModal();
                return;
            }
            Vector2? projected = null;
            Camera cam = _flightCtrl?.FlightCamera;
            if (cam != null && TryProjectWorldToPanel(cam, evt.ExplosionWorldPos, out Vector2 px))
                projected = px;
            _hardcoreKillHud.ShowHardcoreKill(evt, projected);
        }

        public void SetCallbacks(Action onOpenShipMenu, Action onOpenSettings)
        {
            if (onOpenSettings != null) _onOpenSettings = onOpenSettings;
        }

        public bool IsPropulsionModalOpen => _propulsionControl != null && _propulsionControl.IsModalOpen;
        public bool IsTutorialOpen => _tutorialOverlay != null && _tutorialOverlay.IsOpen;
        public SpaceFlightTutorialOverlay TutorialOverlay => _tutorialOverlay;

        public void OpenSpaceFlightTutorial()
        {
            if (!_isVisible) return;
            EnsureBuilt();
            _tutorialOverlay?.Open();
        }

        public void CloseSpaceFlightTutorial(bool markSeen = true)
        {
            _tutorialOverlay?.Close(markSeen);
        }

        public void SetPropulsionModalOpen(bool open)
        {
            if (open && !_isVisible) return;
            EnsureBuilt();
            _propulsionControl?.SetModalOpen(open);
        }

        public void TogglePropulsionModal()
        {
            if (!_isVisible) return;
            EnsureBuilt();
            _propulsionControl?.ToggleModal();
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            _hoveredSkill = null;
            EnsureBuilt();
            if (_container != null)
                _container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _starMapSun3DStage?.SetStageVisible(visible);
            if (!visible)
            {
                _missileBtnPointerId = -1;
                _laserBtnPointerId = -1;
                _laserPointerHoldUsed = false;
                _flightCtrl?.SetHudMissileHeld(false);
                _flightCtrl?.SetHudContinuousLaserHold(false);
                _rwrFxRoot?.EnableInClassList("rwr-lock-overlay-root--active", false);
                if (_rwrFxRoot != null) _rwrFxRoot.style.display = DisplayStyle.None;
                _rwrBanner?.EnableInClassList("rwr-lock-banner--active", false);
                _rwrBanner?.EnableInClassList("rwr-lock-banner--launched", false);
                if (_rwrBanner != null) _rwrBanner.style.opacity = 0f;
                if (_rwrVignetteImg != null) _rwrVignetteImg.style.opacity = 0f;
                if (_shipCollisionFlashBorder != null)
                {
                    _shipCollisionFlashBorder.style.opacity = 0f;
                    _shipCollisionFlashBorder.style.display = DisplayStyle.None;
                }
                _shipCollisionFlashActive = false;
                if (_missileLockStageRoot != null) _missileLockStageRoot.style.display = DisplayStyle.None;
                ClearSpaceLootToasts();
                _hardcoreKillHud?.HideImmediate();
                _propulsionControl?.SetModalOpen(false);
                _tutorialOverlay?.Close(markSeen: false);
                _starMapExpandedOpen = false;
                UIInputBlocker.SetModalOpen("SpaceStarAtlasModal", false);
                if (_expandedMapOverlay != null) _expandedMapOverlay.style.display = DisplayStyle.None;
                if (_flightCtrl != null) _flightCtrl.StarMapWantsCursor = false;
                _uniqueSkillUxOverlay?.SetVisible(false);
                _spaceMonsterSkillUxOverlay?.SetVisible(false);
                if (_smDebuffScreenFx != null) _smDebuffScreenFx.style.display = DisplayStyle.None;
                BgmMusicPlayerOverlay.SetSpaceStarMapSuppressed(false);
                BgmMusicPlayerOverlay.SetSpaceFlightRightRailMode(false);
                _lastRightRailRadioTop = -1f;
            }
            else
            {
                _uniqueSkillUxOverlay?.SetVisible(!_starMapExpandedOpen);
                _spaceMonsterSkillUxOverlay?.SetVisible(!ShouldSuppressSpaceMonsterOverlay());
                float radioTop = ComputeRightRailRadioTopPx();
                _lastRightRailRadioTop = radioTop;
                BgmMusicPlayerOverlay.SetSpaceFlightRightRailMode(true, radioTop, 326f);
            }
            RefreshInvulnerableBadge();
            SyncPickAreas(visible);
            if (visible)
            {
                RebuildRadarList();
                RefreshNow();
                if (Application.isPlaying && !CutsceneVideoOverlayController.AnyPlaying)
                    _tutorialOverlay?.ShowIfFirstTime();
            }
        }

        private float ComputeRightRailRadioTopPx()
        {
            if (_radarCard != null && _radarCard.layout.height > 100f && !float.IsNaN(_radarCard.layout.yMax))
                return Mathf.Max(478f, _radarCard.layout.yMax + 10f);
            return 478f;
        }

        private void ApplyBottomResponsiveScale(float panelW, float panelH)
        {
            if (float.IsNaN(panelW) || panelW <= 10f) panelW = 1920f;
            if (float.IsNaN(panelH) || panelH <= 10f) panelH = 1080f;
            if (Mathf.Abs(panelW - _lastBottomScalePanelW) <= 0.5f
                && Mathf.Abs(panelH - _lastBottomScalePanelH) <= 0.5f)
                return;
            _lastBottomScalePanelW = panelW;
            _lastBottomScalePanelH = panelH;
            float rightBoundScale = (panelW * 0.5f - 24f) / (390f + 546f);
            float leftBoundScale = (panelW * 0.5f - 26f) / (390f + 428f);
            float scale = Mathf.Clamp(Mathf.Min(rightBoundScale, leftBoundScale), 0.55f, 1f);
            _lastBottomScale = scale;
            var styleScale = new StyleScale(new Scale(new Vector3(scale, scale, 1f)));
            var bottomLeftOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(100f));
            if (_combatDock != null)
            {
                _combatDock.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(100f));
                _combatDock.style.scale = styleScale;
            }
            if (_skillsRightDock != null)
            {
                _skillsRightDock.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(100f));
                _skillsRightDock.style.scale = styleScale;
            }
            if (_leftTacticalDock != null)
            {
                _leftTacticalDock.style.transformOrigin = bottomLeftOrigin;
                _leftTacticalDock.style.scale = styleScale;
            }
            _propulsionControl?.ApplyResponsiveScale(scale, panelH);
            bool chatOpen = _telCard != null && _telCard.ClassListContains("pd-sp-hud-card--chat-open");
            UpdateLeftTacticalDockBottom(panelH, scale, chatOpen, force: true);
        }

        private VisualElement GetXpDock()
        {
            if (_cachedXpDock == null || _cachedXpDock.panel == null)
                _cachedXpDock = _container?.Q<VisualElement>("SpaceXpTopLeftCrystalDock");
            return _cachedXpDock;
        }

        private void UpdateLeftTacticalDockBottom(float panelH, float scale, bool chatOpen, bool force = false)
        {
            if (_leftTacticalDock == null) return;
            if (float.IsNaN(panelH) || panelH <= 10f) panelH = 1080f;
            float propBottom = SpacePropulsionControlView.ComputeHudBottomClearancePx(scale, chatOpen, panelH);
            float desiredBottom = propBottom + (chatOpen ? SpacePropulsionControlView.WingBaseHeightPx : 228f) * scale;
            var xpDock = GetXpDock();
            float topClearPx = 58f;
            if (xpDock != null && xpDock.style.display != DisplayStyle.None)
            {
                float rt = xpDock.resolvedStyle.top;
                float rh = xpDock.resolvedStyle.height;
                float xpBottom = (!float.IsNaN(rt) && !float.IsNaN(rh) && rh > 20f) ? (rt + rh) : 133f;
                topClearPx = Mathf.Max(topClearPx, xpBottom + 6f);
            }
            float effectiveScale = scale;
            if (chatOpen && panelH <= 900f)
            {
                float availH = panelH - topClearPx - (propBottom + SpacePropulsionControlView.WingBaseHeightPx * scale + 4f);
                if (availH < LeftTacticalDockHeightPx * scale)
                    effectiveScale = Mathf.Clamp(availH / LeftTacticalDockHeightPx, 0.50f, scale);
            }
            float maxSafeBottom = Mathf.Max(28f, panelH - LeftTacticalDockHeightPx * effectiveScale - topClearPx);
            float clampedBottom = Mathf.Clamp(desiredBottom, 28f, maxSafeBottom);
            if (!force && chatOpen == _lastLeftTacticalChatOpen && Mathf.Abs(clampedBottom - _lastLeftTacticalBottom) <= 0.5f)
                return;
            _lastLeftTacticalChatOpen = chatOpen;
            _lastLeftTacticalBottom = clampedBottom;
            _leftTacticalDock.style.scale = new StyleScale(new Scale(new Vector3(effectiveScale, effectiveScale, 1f)));
            _leftTacticalDock.style.bottom = clampedBottom;
        }

        private bool ShouldSuppressSpaceMonsterOverlay()
        {
            return !_isVisible
                || _starMapExpandedOpen
                || UIInputBlocker.IsModalOpen
                || IsPropulsionModalOpen
                || IsTutorialOpen
                || CaptainMissionModalOverlay.IsAnyOpen
                || (_cosmicActSummaryBackdrop != null && _cosmicActSummaryBackdrop.style.display == DisplayStyle.Flex)
                || (_flightCtrl != null && (_flightCtrl.IsCosmicAct1IntroPaused || _flightCtrl.IsAct1CutscenePlaying));
        }

        /// <summary>[M] abre/fecha o Mapa do Universo expandido (o compacto continua sempre ligado no canto).</summary>
        public void ToggleRadarCollapsed()
        {
            SetStarMapExpanded(!_starMapExpandedOpen);
        }

        public void SetStarMapExpanded(bool open)
        {
            if (open && !_isVisible) return;
            EnsureBuilt();
            _starMapExpandedOpen = open;
            UIInputBlocker.SetModalOpen("SpaceStarAtlasModal", open);
            if (_expandedMapOverlay != null)
            {
                _expandedMapOverlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                if (open) _expandedMapOverlay.BringToFront();
            }
            // Suprime HUD inferior/lateral/topo enquanto o Mapa Galáctico está aberto para nunca invadir a legenda
            var hudDisp = open ? DisplayStyle.None : DisplayStyle.Flex;
            if (_topLeftCluster != null) _topLeftCluster.style.display = DisplayStyle.None;
            if (_centerWrap != null) _centerWrap.style.display = hudDisp;
            if (_leftTacticalDock != null) _leftTacticalDock.style.display = hudDisp;
            if (_warningPillWrap != null) _warningPillWrap.style.display = hudDisp;
            if (_skillsRightDock != null) _skillsRightDock.style.display = hudDisp;
            if (_telCard != null) _telCard.style.display = hudDisp;
            if (_radarCard != null) _radarCard.style.display = hudDisp;
            if (_tacticalLayer != null) _tacticalLayer.style.display = hudDisp;
            if (_hardcoreKillHud?.XpBottomLeftDock != null)
                _hardcoreKillHud.XpBottomLeftDock.style.display = hudDisp;
            if (_lootToastStrip != null)
                _lootToastStrip.style.display = (!open && _lootToastItems.Count > 0) ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshInvulnerableBadge();
            BgmMusicPlayerOverlay.SetSpaceStarMapSuppressed(open);
            _uniqueSkillUxOverlay?.SetVisible(_isVisible && !open);
            bool suppressSm = ShouldSuppressSpaceMonsterOverlay();
            _spaceMonsterSkillUxOverlay?.SetVisible(!suppressSm);
            if (suppressSm && _smDebuffScreenFx != null)
                _smDebuffScreenFx.style.display = DisplayStyle.None;
            if (open && _shipCollisionFlashBorder != null)
            {
                _shipCollisionFlashActive = false;
                _shipCollisionFlashBorder.style.opacity = 0f;
                _shipCollisionFlashBorder.style.display = DisplayStyle.None;
            }
            if (open)
            {
                if (_dockCard != null) _dockCard.style.display = DisplayStyle.None;
                if (_bossTopWrap != null) _bossTopWrap.style.display = DisplayStyle.None;
                if (_autopilotPill != null) _autopilotPill.style.display = DisplayStyle.None;
                if (_mineRemoteDock != null) _mineRemoteDock.style.display = DisplayStyle.None;
                if (_cosmicTacticalStrip != null) _cosmicTacticalStrip.style.display = DisplayStyle.None;
                if (_bountiesDrawer != null) _bountiesDrawer.style.display = DisplayStyle.None;
                if (_shipSwapDrawer != null) _shipSwapDrawer.style.display = DisplayStyle.None;
                if (_rwrFxRoot != null) _rwrFxRoot.style.display = DisplayStyle.None;
                if (_cosmicActSummaryBackdrop != null) _cosmicActSummaryBackdrop.style.display = DisplayStyle.None;
            }
            else
            {
                if (_bossTopWrap != null) _bossTopWrap.style.display = _isVisible ? DisplayStyle.Flex : DisplayStyle.None;
                if (_bountiesDrawer != null) _bountiesDrawer.style.display = _bountiesDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
                if (_shipSwapDrawer != null) _shipSwapDrawer.style.display = _shipSwapDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
                if (_cosmicActSummaryBackdrop != null && _cosmicActSummaryOpen)
                {
                    _cosmicActSummaryBackdrop.style.display = DisplayStyle.Flex;
                    _cosmicActSummaryBackdrop.BringToFront();
                }
            }
            if (_flightCtrl != null)
                _flightCtrl.StarMapWantsCursor = open;
            if (open)
            {
                RebuildRadarList();
                ApplyExpandedModalResponsiveLayout();
                _expandedMap?.ResetView();
            }
            SyncPickAreas(_isVisible);
            RefreshNow();
        }

        public void RefreshNow()
        {
            if (!_isBuilt || !_isVisible) return;
            float panelW = _container != null ? _container.resolvedStyle.width : 1920f;
            float panelH = _container != null ? _container.resolvedStyle.height : 1080f;
            ApplyBottomResponsiveScale(panelW, panelH);
            RefreshInvulnerableBadge();
            if (_flightCtrl != null && _flightCtrl.IsSpaceShipDead)
            {
                _pendingCaptainCompletionEvt = null;
                if (CaptainMissionModalOverlay.IsAnyOpen)
                    CaptainMissionModalOverlay.EnsureInstance().Close();
                if (_cosmicActSummaryBackdrop != null
                    && _cosmicActSummaryBackdrop.style.display == DisplayStyle.Flex)
                {
                    CloseCosmicActSummaryModal();
                }
            }
            else
            {
                TryFlushPendingCaptainCompletionModal();
            }
            if (_flightCtrl?.PhysicsWorld == null) return;

            var pw = _flightCtrl.PhysicsWorld;
            var tel = pw.Telemetry;
            var stats = _flightCtrl.CurrentStats;
            var combat = _flightCtrl.CombatState;

            // --- Telemetria Física AAA, Barras de Plasma Animadas & Modal de Propulsão ([U]) ---
            _propulsionControl?.Refresh(tel, _flightCtrl, FormatSpaceSpeed, FormatSpaceDistance);
            if (_leftTacticalDock != null)
            {
                bool chatOpen = _telCard != null && _telCard.ClassListContains("pd-sp-hud-card--chat-open");
                UpdateLeftTacticalDockBottom(panelH, _lastBottomScale, chatOpen);
            }
            if (!_starMapExpandedOpen)
            {
                float radioTop = ComputeRightRailRadioTopPx();
                if (Mathf.Abs(radioTop - _lastRightRailRadioTop) > 1f)
                {
                    _lastRightRailRadioTop = radioTop;
                    BgmMusicPlayerOverlay.UpdateSpaceFlightRightRailAnchor(radioTop, 326f);
                }
            }

            var activeHudLang = GameSettingsManager.CurrentLanguage;
            bool hudLangChanged = activeHudLang != _lastHudLang;
            if (hudLangChanged)
            {
                _lastHudLang = activeHudLang;
                RefreshDynamicLanguageChrome(activeHudLang);
            }

            // --- Pill Top-Left: Mira IA ([V]) ---
            if (_aimAssistBtn != null)
            {
                bool aiOn = _flightCtrl.AiAimAssistEnabled;
                if (hudLangChanged || aiOn != _lastAimAssistEnabled || string.IsNullOrEmpty(_aimAssistBtn.text))
                {
                    _lastAimAssistEnabled = aiOn;
                    _aimAssistBtn.text = aiOn
                        ? LocalizationCatalog.T("MIRA IA ATIVA [V]", "AI AIM ACTIVE [V]", activeHudLang)
                        : LocalizationCatalog.T("ATIVAR MIRA IA [V]", "ENABLE AI AIM [V]", activeHudLang);
                    _aimAssistBtn.style.unityBackgroundImageTintColor = aiOn
                        ? new Color(0.86f, 1.00f, 0.96f, 1.00f)
                        : Color.white;
                    Color rim = aiOn
                        ? new Color(0.32f, 0.98f, 0.92f, 0.96f)
                        : new Color(0.40f, 0.72f, 0.96f, 0.72f);
                    _aimAssistBtn.style.borderTopColor = rim; _aimAssistBtn.style.borderBottomColor = rim;
                    _aimAssistBtn.style.borderLeftColor = rim; _aimAssistBtn.style.borderRightColor = rim;
                    _aimAssistBtn.style.color = aiOn
                        ? new Color(0.76f, 1.00f, 0.98f)
                        : new Color(0.86f, 0.94f, 1.00f);
                }
            }

            // --- Barras de Casco, Campo de Força & Energia de Ataque (Plasma Anunnaki + GhostFill + Cache Zero-GC) ---
            float hudDt = Time.unscaledDeltaTime > 0.0001f ? Time.unscaledDeltaTime : 0.016f;
            float hullPct = stats.MaxHullHp > 0.1f ? Mathf.Clamp01(combat.CurrentHullHp / stats.MaxHullHp) : 1f;
            float shieldPct = stats.MaxShieldHp > 0.1f ? Mathf.Clamp01(combat.CurrentShieldHp / stats.MaxShieldHp) : 1f;
            float energyPct = stats.MaxAttackEnergy > 0.1f ? Mathf.Clamp01(combat.CurrentAttackEnergy / stats.MaxAttackEnergy) : 1f;
            float regenMult = combat.IsRegenPulseActive ? 2.2f : 1.0f;

            _hullPlasmaBar?.SetValue(hullPct, hudDt, overcharge01: combat.IsRegenPulseActive ? 0.90f : 0f);
            _shieldPlasmaBar?.SetValue(shieldPct, hudDt, overcharge01: combat.IsForceFieldOvercharged ? 1.00f : 0f);
            _energyPlasmaBar?.SetValue(energyPct, hudDt, overcharge01: combat.IsRegenPulseActive ? 0.75f : 0f);
            if (_hullCrystalFill != null) _hullCrystalFill.style.width = Length.Percent(hullPct * 100f);
            if (_shieldCrystalFill != null) _shieldCrystalFill.style.width = Length.Percent(shieldPct * 100f);
            if (_energyCrystalFill != null) _energyCrystalFill.style.width = Length.Percent(energyPct * 100f);
            UpdateCenterBarLightningFx(_hullLightningImg, _hullSparkTip, hullPct, ref _prevHullPct, ref _hullFlowPhase, hudDt, new Color(0.42f, 1.00f, 0.72f), new Color(1.00f, 0.34f, 0.28f));
            UpdateCenterBarLightningFx(_shieldLightningImg, _shieldSparkTip, shieldPct, ref _prevShieldPct, ref _shieldFlowPhase, hudDt, new Color(0.44f, 0.96f, 1.00f), new Color(1.00f, 0.42f, 0.30f));
            UpdateCenterBarLightningFx(_energyLightningImg, _energySparkTip, energyPct, ref _prevEnergyPct, ref _energyFlowPhase, hudDt, new Color(0.96f, 0.78f, 1.00f), new Color(1.00f, 0.56f, 0.22f));

            int curHullI = Mathf.RoundToInt(combat.CurrentHullHp);
            int maxHullI = Mathf.RoundToInt(stats.MaxHullHp);
            int hullRegT = Mathf.RoundToInt(stats.HullRegenPerSec * regenMult * 10f);
            if (hudLangChanged || curHullI != _lastHullInt || maxHullI != _lastMaxHullInt || hullRegT != _lastHullRegenTenths)
            {
                _lastHullInt = curHullI; _lastMaxHullInt = maxHullI; _lastHullRegenTenths = hullRegT;
                _hullLbl.text = LocalizationCatalog.T(
                    string.Format(CultureInfo.InvariantCulture, "CASCO {0:N0}/{1:N0}  +{2:0.#}/s", curHullI, maxHullI, hullRegT * 0.1f),
                    string.Format(CultureInfo.InvariantCulture, "HULL {0:N0}/{1:N0}  +{2:0.#}/s", curHullI, maxHullI, hullRegT * 0.1f),
                    activeHudLang);
            }

            int curShieldI = Mathf.RoundToInt(combat.CurrentShieldHp);
            int maxShieldI = Mathf.RoundToInt(stats.MaxShieldHp);
            bool shOver = combat.IsForceFieldOvercharged;
            if (hudLangChanged || curShieldI != _lastShieldInt || maxShieldI != _lastMaxShieldInt || shOver != _lastShieldOvercharged)
            {
                _lastShieldInt = curShieldI; _lastMaxShieldInt = maxShieldI; _lastShieldOvercharged = shOver;
                _shieldLbl.text = LocalizationCatalog.T(
                    string.Format(CultureInfo.InvariantCulture, "CAMPO DE FORÇA {0:N0}/{1:N0}{2}", curShieldI, maxShieldI, shOver ? " · 50% RED" : ""),
                    string.Format(CultureInfo.InvariantCulture, "FORCE FIELD {0:N0}/{1:N0}{2}", curShieldI, maxShieldI, shOver ? " · 50% RED" : ""),
                    activeHudLang);
            }

            int curEnI = Mathf.RoundToInt(combat.CurrentAttackEnergy);
            int maxEnI = Mathf.RoundToInt(stats.MaxAttackEnergy);
            int enRegT = Mathf.RoundToInt(stats.EnergyRegenPerSec * regenMult * 10f);
            if (hudLangChanged || curEnI != _lastEnergyInt || maxEnI != _lastMaxEnergyInt || enRegT != _lastEnergyRegenTenths)
            {
                _lastEnergyInt = curEnI; _lastMaxEnergyInt = maxEnI; _lastEnergyRegenTenths = enRegT;
                _energyLbl.text = LocalizationCatalog.T(
                    string.Format(CultureInfo.InvariantCulture, "ENERGIA {0:N0}/{1:N0}  +{2:0.#}/s", curEnI, maxEnI, enRegT * 0.1f),
                    string.Format(CultureInfo.InvariantCulture, "ENERGY {0:N0}/{1:N0}  +{2:0.#}/s", curEnI, maxEnI, enRegT * 0.1f),
                    activeHudLang);
            }

            int atkI = Mathf.RoundToInt(stats.Attack);
            int defI = Mathf.RoundToInt(stats.Defense);
            int spdI = Mathf.RoundToInt(stats.CruiseSpeed);
            int pwrI = Mathf.RoundToInt(stats.CombatPower);
            int statsSig = (atkI * 397) ^ (defI * 31) ^ (spdI * 17) ^ pwrI;
            if (hudLangChanged || statsSig != _lastStatsSignature)
            {
                _lastStatsSignature = statsSig;
                _statsStripLbl.text = LocalizationCatalog.T(
                    string.Format(CultureInfo.InvariantCulture, "ATQ {0:N0}  ·  DEF {1:N0}  ·  VEL {2:N0} m/s  ·  PODER {3:N0}", atkI, defI, spdI, pwrI),
                    string.Format(CultureInfo.InvariantCulture, "ATK {0:N0}  ·  DEF {1:N0}  ·  SPD {2:N0} m/s  ·  PWR {3:N0}", atkI, defI, spdI, pwrI),
                    activeHudLang);
            }

            // --- Faixa de Frota Orbital ([F1]/[F2]/[F3]) + Barra de Supremacia Orbital ---
            if (_fleetSupremacyBar != null)
            {
                float supRatio = _flightCtrl.OrbitalSupremacyRatio;
                _fleetSupremacyBar.SetValue(supRatio, hudDt);
                int supPct = Mathf.RoundToInt(supRatio * 100f);
                int aliveA = _flightCtrl.AliveAlliedFleetCount;
                int aliveH = _flightCtrl.AliveHostileFleetCount;
                int supSig = (supPct << 16) ^ (aliveA << 8) ^ aliveH;
                if ((hudLangChanged || supSig != _lastSupremacySignature) && _fleetSupremacyLbl != null)
                {
                    _lastSupremacySignature = supSig;
                    _fleetSupremacyLbl.text = LocalizationCatalog.T(
                        $"SUPREMACIA ORBITAL {supPct}%  ·  ANU {aliveA} vs {aliveH}",
                        $"ORBITAL SUPREMACY {supPct}%  ·  ANU {aliveA} vs {aliveH}",
                        activeHudLang);
                }
            }
            var curOrder = _flightCtrl.CurrentFleetOrder;
            if (hudLangChanged || (int)curOrder != _lastFleetOrderInt)
            {
                _lastFleetOrderInt = (int)curOrder;
                for (int f = 0; f < _fleetOrderBtns.Length; f++)
                {
                    var fb = _fleetOrderBtns[f];
                    if (fb == null) continue;
                    bool active = f == (int)curOrder;
                    Color bg = active ? new Color(0.10f, 0.42f, 0.56f, 0.98f) : new Color(0.055f, 0.055f, 0.062f, 0.90f);
                    Color rim = active ? new Color(1.00f, 0.84f, 0.30f, 0.98f) : new Color(0.24f, 0.68f, 0.90f, 0.48f);
                    fb.style.backgroundColor = bg;
                    fb.style.borderTopColor = rim; fb.style.borderBottomColor = rim;
                    fb.style.borderLeftColor = rim; fb.style.borderRightColor = rim;
                    fb.style.color = active ? new Color(1.00f, 0.96f, 0.76f) : new Color(0.76f, 0.90f, 0.98f);
                }
            }

            // --- 7 Slots AAA com Arte 512x512, Carga % + Sobrecarga Termica ([1]/[2]/[7]), VFX Octogonal & 8 Pips ---
            float vfxTime = Time.unscaledTime;
            float vfxDt = _lastDockVfxUnscaledTime < 0f
                ? Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f)
                : Mathf.Clamp(vfxTime - _lastDockVfxUnscaledTime, 0f, 0.1f);
            _lastDockVfxUnscaledTime = vfxTime;

            var currentSkillLang = GameSettingsManager.CurrentLanguage;
            bool skillLangChanged = currentSkillLang != _lastSkillLang;
            bool anyWeaponOverloaded = false;
            bool anyWeaponFiring = false;
            float maxOverloadRemaining01 = 0f;

            for (int i = 0; i < _skillWidgets.Count; i++)
            {
                var sw = _skillWidgets[i];
                var def = MothershipLoadoutSystem.GetSkill(sw.Id);
                if (def == null) continue;

                bool isChargeWeapon = SpaceWeaponChargeBank.IsChargeManagedWeapon(sw.Id);
                var chargeCh = isChargeWeapon ? combat.WeaponCharges.GetChannel(sw.Id) : null;
                bool isOverloaded = chargeCh != null && chargeCh.IsOverloaded;
                float charge01 = chargeCh != null ? chargeCh.Charge01 : 1f;
                float chargePct = chargeCh != null ? chargeCh.ChargePercent : 100f;
                bool isLaserStreaming = sw.Id == MothershipSkillId.LaserTwin && _flightCtrl.IsDualLaserBeamActive && !isOverloaded;
                float overloadPulse = isOverloaded ? (0.5f + 0.5f * Mathf.Sin(vfxTime * SpaceDockOverloadVfxRules.OverloadPulseAngularSpeed)) : 0f;
                bool overloadChanged = sw.LastWasOverloaded != isOverloaded;

                if (isChargeWeapon)
                {
                    if (isOverloaded)
                    {
                        anyWeaponOverloaded = true;
                        float rem01 = Mathf.Clamp01(1f - charge01);
                        if (rem01 > maxOverloadRemaining01) maxOverloadRemaining01 = rem01;
                    }
                    else if (chargeCh != null && (chargeCh.IsActivelyFiring || isLaserStreaming))
                    {
                        anyWeaponFiring = true;
                    }
                }

                float cd = combat.GetCooldownRemaining(sw.Id);
                float cdFrac = combat.GetCooldownProgress01(sw.Id);
                int activeMines = _flightCtrl != null ? _flightCtrl.ActiveCosmicMineCount : 0;
                int playerCapMines = _flightCtrl != null ? _flightCtrl.PlayerCapMineCount : 0;
                bool minesAlert = _flightCtrl.AnyCosmicMineInProximityAlert;
                float buffFrac = isChargeWeapon
                    ? charge01
                    : (sw.Id == MothershipSkillId.QuantumWarp
                        ? Mathf.Clamp01(tel.WarpFuel01)
                        : combat.GetActiveBuffProgress01(sw.Id));
                int phaseIdx = combat.GetCurrentPhaseIndex(sw.Id);
                bool warpBlockedNoFuel = sw.Id == MothershipSkillId.QuantumWarp && !tel.WarpActive && tel.IsWarpFuelDepleted;
                bool enoughEnergy = isChargeWeapon
                    ? (!isOverloaded && (chargeCh.IsContinuousStream ? chargePct > SpaceWeaponChargeBank.OverloadZeroEpsilon : chargeCh.ReadyShots > 0))
                    : (!warpBlockedNoFuel && (def.EnergyCost <= 0f || combat.CurrentAttackEnergy + 0.01f >= def.EnergyCost));
                bool activeNow = isChargeWeapon
                    ? isLaserStreaming
                    : (sw.Id == MothershipSkillId.QuantumWarp ? tel.WarpActive : (buffFrac > 0.01f));

                UpdateSlotOverloadVfx(sw.OverloadVfx, sw.Id, vfxTime, vfxDt, isChargeWeapon, isOverloaded, chargePct, activeNow);

                string baseTag = LocalizationCatalog.T(def.ShortTagPt, def.ShortTagEn, currentSkillLang);
                if (sw.NameLbl != null)
                    ApplySlotNamePillState(sw.NameLbl, sw.Id, baseTag, isChargeWeapon && isOverloaded, overloadPulse);

                if (sw.CdCurtain != null)
                {
                    if (isChargeWeapon)
                    {
                        if (isOverloaded)
                        {
                            sw.CdCurtain.style.display = DisplayStyle.None;
                        }
                        else
                        {
                            bool showChargeCurtain = chargePct < 99.5f;
                            sw.CdCurtain.style.display = showChargeCurtain ? DisplayStyle.Flex : DisplayStyle.None;
                            sw.CdCurtain.style.height = Length.Percent((1f - charge01) * 100f);
                            sw.CdCurtain.style.backgroundColor = new Color(0f, 0f, 0f, 0.28f);
                        }
                    }
                    else
                    {
                        bool showCd = cd > 0.04f;
                        sw.CdCurtain.style.display = showCd ? DisplayStyle.Flex : DisplayStyle.None;
                        sw.CdCurtain.style.height = Length.Percent(cdFrac * 100f);
                        sw.CdCurtain.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
                    }
                }
                if (sw.CdBigLbl != null)
                {
                    if (isChargeWeapon)
                    {
                        sw.CdBigLbl.style.display = isOverloaded ? DisplayStyle.Flex : DisplayStyle.None;
                        if (isOverloaded)
                        {
                            sw.CdBigLbl.style.fontSize = 15f;
                            sw.CdBigLbl.style.color = Color.Lerp(new Color(1.00f, 0.72f, 0.54f), new Color(1.00f, 0.96f, 0.86f), overloadPulse);
                            int pctInt = Mathf.Clamp(Mathf.RoundToInt(chargePct), 0, 100);
                            if (i >= _lastSkillCdTenths.Length || pctInt != _lastSkillCdTenths[i] || overloadChanged || skillLangChanged)
                            {
                                if (i < _lastSkillCdTenths.Length) _lastSkillCdTenths[i] = pctInt;
                                sw.CdBigLbl.text = SpaceDockOverloadVfxRules.FormatOverloadPercentText(chargePct);
                            }
                        }
                        else if (i < _lastSkillCdTenths.Length)
                        {
                            _lastSkillCdTenths[i] = -1;
                        }
                    }
                    else
                    {
                        bool showCd = cd > 0.04f;
                        sw.CdBigLbl.style.display = showCd ? DisplayStyle.Flex : DisplayStyle.None;
                        if (showCd)
                        {
                            sw.CdBigLbl.style.fontSize = 18;
                            sw.CdBigLbl.style.color = Color.white;
                            int cdTenths = Mathf.RoundToInt(cd * 10f);
                            if (i >= _lastSkillCdTenths.Length || cdTenths != _lastSkillCdTenths[i] || overloadChanged || skillLangChanged)
                            {
                                if (i < _lastSkillCdTenths.Length) _lastSkillCdTenths[i] = cdTenths;
                                sw.CdBigLbl.text = $"{cdTenths * 0.1f:0.0}s";
                            }
                        }
                        else if (i < _lastSkillCdTenths.Length)
                        {
                            _lastSkillCdTenths[i] = -1;
                        }
                    }
                }
                if (sw.BuffBarTrack != null)
                    sw.BuffBarTrack.style.display = (isChargeWeapon && isOverloaded) ? DisplayStyle.None : DisplayStyle.Flex;

                if (sw.BuffBarFill != null)
                {
                    sw.BuffBarFill.style.width = Length.Percent(buffFrac * 100f);
                    if (isChargeWeapon)
                    {
                        sw.BuffBarFill.style.backgroundColor = isOverloaded
                            ? Color.Lerp(new Color(0.96f, 0.14f, 0.12f), new Color(1.00f, 0.52f, 0.14f), overloadPulse)
                            : (chargePct < 25f
                                ? new Color(1.00f, 0.56f, 0.14f)
                                : (sw.Id == MothershipSkillId.LaserTwin
                                    ? (isLaserStreaming ? new Color(0.74f, 1.00f, 1.00f) : new Color(0.22f, 0.94f, 1.00f))
                                    : (sw.Id == MothershipSkillId.MissileSalvo
                                        ? new Color(1.00f, 0.80f, 0.24f)
                                        : (minesAlert ? new Color(1.00f, 0.24f, 0.20f) : new Color(0.76f, 0.30f, 1.00f)))));
                    }
                    else
                    {
                        sw.BuffBarFill.style.backgroundColor = sw.Id == MothershipSkillId.RegenAiPulse
                            ? new Color(0.24f, 1.00f, 0.68f)
                            : (sw.Id == MothershipSkillId.QuantumWarp
                                ? (tel.IsWarpFuelDepleted
                                    ? new Color(1.00f, 0.24f, 0.22f)
                                    : (tel.IsWarpFuelLow ? new Color(1.00f, 0.64f, 0.16f) : new Color(0.76f, 0.44f, 1.00f)))
                                : (sw.Id == MothershipSkillId.WarpSurge
                                    ? new Color(1.00f, 0.80f, 0.26f)
                                    : new Color(0.22f, 0.92f, 1.00f)));
                    }
                }
                // 3 Estados de Cor nos 7 Botões Octogonais (Mayke):
                // (1) ATIVO/PRONTO: colorido vibrante original (+ destaque/escala quando ativo)
                // (2) CARREGANDO (cooldown / sem carga): mais escuro, dessaturado e sem brilho
                // (3) SOBRECARREGADO: pulsando vermelho combinado com o tom próprio do botão
                if (sw.IconImg != null)
                {
                    Color skillTone = GetSkillSignatureTone(sw.Id);
                    bool mineReadyRemote = isChargeWeapon && sw.Id == MothershipSkillId.CosmicMine && playerCapMines >= SpaceFlightWorld3DController.MaxActiveCosmicMines;
                    bool isMineEmpty = isChargeWeapon && sw.Id == MothershipSkillId.CosmicMine && chargeCh != null && chargeCh.ReadyShots <= 0 && !mineReadyRemote;
                    bool isRecharging = isChargeWeapon
                        ? (!isOverloaded && (isMineEmpty || (!mineReadyRemote && (!enoughEnergy || (chargePct < 99.5f && !isLaserStreaming && cd > 0.04f)))))
                        : (cd > 0.04f || !enoughEnergy);

                    if (isOverloaded)
                    {
                        Color heatedLow = Color.Lerp(skillTone, new Color(1.00f, 0.34f, 0.22f, 1.00f), 0.36f);
                        Color heatedHigh = Color.Lerp(skillTone, new Color(1.00f, 0.56f, 0.24f, 1.00f), 0.52f);
                        sw.IconImg.tintColor = Color.Lerp(heatedLow, heatedHigh, overloadPulse);
                        if (sw.Btn != null)
                            sw.Btn.style.scale = new Scale(Vector3.one * Mathf.Lerp(0.985f, 1.035f, overloadPulse));
                    }
                    else if (isRecharging)
                    {
                        // Mais escuro e sem brilho enquanto recarrega
                        sw.IconImg.tintColor = new Color(0.30f, 0.33f, 0.40f, 0.86f);
                        if (sw.Btn != null)
                            sw.Btn.style.scale = new Scale(Vector3.one * 0.97f);
                    }
                    else
                    {
                        // Ativo / Pronto: colorido vibrante original
                        sw.IconImg.tintColor = Color.white;
                        if (sw.Btn != null)
                            sw.Btn.style.scale = new Scale(Vector3.one * (activeNow ? 1.06f : 1.00f));
                    }
                }

                // 8 pips de fase / carga no topo do slot
                if (sw.PipsRow != null)
                    sw.PipsRow.style.opacity = (isChargeWeapon && isOverloaded) ? 0.58f : 1f;

                if (sw.PhasePips != null)
                {
                    Color pipLit = isOverloaded
                        ? Color.Lerp(new Color(1.00f, 0.22f, 0.14f), new Color(1.00f, 0.60f, 0.18f), overloadPulse)
                        : (activeNow
                            ? new Color(0.28f, 1.00f, 0.74f)
                            : (sw.Id == MothershipSkillId.MissileSalvo || sw.Id == MothershipSkillId.WarpSurge
                                ? new Color(1.00f, 0.82f, 0.26f)
                                : (sw.Id == MothershipSkillId.CosmicMine
                                    ? new Color(0.78f, 0.38f, 1.00f)
                                    : new Color(0.22f, 0.94f, 1.00f))));
                    for (int p = 0; p < sw.PhasePips.Length; p++)
                    {
                        bool lit;
                        if (isChargeWeapon && (isOverloaded || phaseIdx < 0 || phaseIdx >= 7))
                        {
                            float thresh = (p + 1) / (float)sw.PhasePips.Length;
                            lit = charge01 >= thresh - 0.04f;
                        }
                        else
                        {
                            lit = phaseIdx >= 0 && p <= phaseIdx;
                        }
                        Color c = pipLit;
                        if (sw.Id == MothershipSkillId.CosmicMine && lit && !isOverloaded && phaseIdx >= 0 && phaseIdx < 7)
                        {
                            // Fases 4..7 refletem a progressão cromática Vermelho -> Verde -> Roxo -> Roxo Escuro
                            c = p <= 2 ? new Color(0.22f, 0.94f, 1.00f)
                              : (p == 3 ? new Color(1.00f, 0.22f, 0.16f)
                              : (p == 4 ? new Color(0.22f, 0.98f, 0.46f)
                              : (p == 5 ? new Color(0.74f, 0.24f, 1.00f)
                              : new Color(0.36f, 0.10f, 0.58f))));
                        }
                        sw.PhasePips[p].style.backgroundColor = lit
                            ? c
                            : (isOverloaded ? new Color(0.34f, 0.08f, 0.08f, 0.52f) : new Color(0.18f, 0.28f, 0.42f, 0.45f));
                    }
                }

                if (sw.CostOrCdLbl != null)
                {
                    if (isChargeWeapon && isOverloaded)
                    {
                        sw.CostOrCdLbl.style.display = DisplayStyle.None;
                        sw.CostOrCdLbl.text = string.Empty;
                    }
                    else
                    {
                        sw.CostOrCdLbl.style.display = DisplayStyle.Flex;
                        if (isChargeWeapon)
                        {
                            if (sw.Id == MothershipSkillId.CosmicMine && playerCapMines >= SpaceFlightWorld3DController.MaxActiveCosmicMines)
                            {
                                sw.CostOrCdLbl.text = LocalizationCatalog.T("[H] DETONAR", "[H] DETONATE");
                                sw.CostOrCdLbl.style.color = new Color(1.00f, 0.36f, 0.32f);
                            }
                            else if (sw.Id == MothershipSkillId.LaserTwin)
                            {
                                sw.CostOrCdLbl.text = isLaserStreaming
                                    ? LocalizationCatalog.T($"{chargePct:0}% · FOGO", $"{chargePct:0}% · FIRE")
                                    : $"{chargePct:0}%";
                                sw.CostOrCdLbl.style.color = chargePct < 25f
                                    ? new Color(1.00f, 0.62f, 0.22f)
                                    : (isLaserStreaming ? new Color(0.84f, 1.00f, 1.00f) : new Color(0.46f, 0.96f, 1.00f));
                            }
                            else if (sw.Id == MothershipSkillId.MissileSalvo)
                            {
                                sw.CostOrCdLbl.text = $"{chargePct:0}% · {chargeCh.ReadyShots}/{SpaceWeaponChargeBank.MissileMaxConsecutiveShots}";
                                sw.CostOrCdLbl.style.color = chargeCh.ReadyShots <= 0
                                    ? new Color(1.00f, 0.54f, 0.26f)
                                    : new Color(1.00f, 0.86f, 0.36f);
                            }
                            else
                            {
                                sw.CostOrCdLbl.text = $"{chargePct:0}% · {chargeCh.ReadyShots}/{SpaceWeaponChargeBank.MineMaxConsecutiveShots}";
                                sw.CostOrCdLbl.style.color = minesAlert
                                    ? new Color(1.00f, 0.38f, 0.28f)
                                    : (chargeCh.ReadyShots <= 0 ? new Color(1.00f, 0.52f, 0.44f) : new Color(0.84f, 0.60f, 1.00f));
                            }
                        }
                        else if (cd > 0.04f)
                        {
                            sw.CostOrCdLbl.text = $"{cd:0.0}s";
                            sw.CostOrCdLbl.style.color = new Color(1.00f, 0.58f, 0.64f);
                        }
                        else if (sw.Id == MothershipSkillId.QuantumWarp)
                        {
                            sw.CostOrCdLbl.text = tel.WarpActive
                                ? $"∞ · {tel.WarpFuel01 * 100f:0}%"
                                : (tel.IsWarpFuelDepleted
                                    ? LocalizationCatalog.T("SEM COMB.", "NO FUEL")
                                    : $"{tel.WarpFuel01 * 100f:0}% COMB");
                            sw.CostOrCdLbl.style.color = tel.IsWarpFuelDepleted
                                ? new Color(1.00f, 0.36f, 0.34f)
                                : (tel.IsWarpFuelLow ? new Color(1.00f, 0.72f, 0.24f) : new Color(1.00f, 0.86f, 0.36f));
                        }
                        else if (def.EnergyCost <= 0f)
                        {
                            sw.CostOrCdLbl.text = "+HP/EN";
                            sw.CostOrCdLbl.style.color = new Color(0.42f, 0.98f, 0.78f);
                        }
                        else
                        {
                            sw.CostOrCdLbl.text = $"{def.EnergyCost:0} EN";
                            sw.CostOrCdLbl.style.color = enoughEnergy
                                ? new Color(0.56f, 0.92f, 1.00f)
                                : new Color(1.00f, 0.44f, 0.52f);
                        }
                    }
                }

                Color rim = isOverloaded
                    ? Color.Lerp(new Color(0.98f, 0.16f, 0.14f, 1.00f), new Color(1.00f, 0.64f, 0.22f, 1.00f), overloadPulse)
                    : (isLaserStreaming
                        ? new Color(0.68f, 1.00f, 1.00f, 1.00f)
                        : ((sw.Id == MothershipSkillId.CosmicMine && minesAlert)
                            ? new Color(1.00f, 0.26f, 0.22f, 1.00f)
                            : (sw.Id == MothershipSkillId.CosmicMine && activeMines > 0)
                                ? new Color(0.76f, 0.32f, 1.00f, 0.98f)
                                : activeNow
                                    ? new Color(0.28f, 1.00f, 0.74f, 1.00f)
                                    : (phaseIdx >= 0 && phaseIdx < 7)
                                        ? new Color(1.00f, 0.86f, 0.34f, 0.98f)
                                        : ((!isChargeWeapon && cd > 0.04f) || !enoughEnergy)
                                            ? new Color(0.32f, 0.42f, 0.56f, 0.55f)
                                            : (sw.Id == MothershipSkillId.MissileSalvo || sw.Id == MothershipSkillId.QuantumWarp
                                                ? new Color(0.98f, 0.76f, 0.24f, 0.95f)
                                                : (sw.Id == MothershipSkillId.CosmicMine
                                                    ? new Color(0.74f, 0.34f, 1.00f, 0.94f)
                                                    : new Color(0.22f, 0.88f, 1.00f, 0.92f)))));

                sw.Btn.style.borderTopColor = rim;
                sw.Btn.style.borderBottomColor = rim;
                sw.Btn.style.borderLeftColor = rim;
                sw.Btn.style.borderRightColor = rim;
                sw.LastWasOverloaded = isOverloaded;
            }
            _lastSkillLang = currentSkillLang;
            UpdateDockCrystalLightVfx(vfxTime, anyWeaponOverloaded, anyWeaponFiring, tel.WarpActive, maxOverloadRemaining01);

            RefreshSkillTooltip(stats);
            RefreshTacticalCombatOverlay();
            RefreshWormholeOverlay(tel);
            RefreshSolarCssOverlay(tel);
            RefreshBlackHoleAndMagneticOverlay(tel);
            RefreshCosmicMineAndExplosionUi();
            RefreshRwrIncomingLockOverlay();
            RefreshShipCollisionFlashOverlay();

            // --- Botão Dobra no Radar ---
            _warpBtn.text = tel.IsDirectionalWarp
                ? LocalizationCatalog.T($"[TAB] SAIR DA DOBRA ({tel.WarpFuel01 * 100f:0}% COMB)", $"[TAB] EXIT WARP ({tel.WarpFuel01 * 100f:0}% FUEL)")
                : (tel.WarpActive
                    ? LocalizationCatalog.T($"[TAB] CANCELAR DOBRA ({FormatSpaceDistance(tel.DistanceToTargetPlanet)})", $"[TAB] CANCEL WARP ({FormatSpaceDistance(tel.DistanceToTargetPlanet)})")
                    : LocalizationCatalog.T(
                        $"[TAB] DOBRA → {(tel.TargetPlanetName ?? "").ToUpperInvariant()} ({tel.WarpFuel01 * 100f:0}%)",
                        $"[TAB] WARP → {(tel.TargetPlanetName ?? "").ToUpperInvariant()} ({tel.WarpFuel01 * 100f:0}%)"));
            if (_warpBtn.style.backgroundImage.value.texture != null)
            {
                _warpBtn.style.backgroundColor = Color.clear;
                _warpBtn.style.unityBackgroundImageTintColor = tel.WarpActive
                    ? new Color(1.00f, 0.45f, 0.45f, 1.00f)
                    : (tel.IsWarpFuelDepleted
                        ? new Color(0.55f, 0.35f, 0.38f, 0.92f)
                        : Color.white);
            }
            else
            {
                _warpBtn.style.backgroundColor = GetWarpFallbackColor(tel.WarpActive, tel.IsWarpFuelDepleted);
                _warpBtn.style.unityBackgroundImageTintColor = Color.white;
            }

            // --- Alerta prioritário: Buraco Negro / Cometa / Sobrecarga de Arma / Combustível / Térmico / Atmosférico ---
            var warnLang = GameSettingsManager.CurrentLanguage;
            if (_warningPillWrap != null)
                _warningPillWrap.style.display = _starMapExpandedOpen ? DisplayStyle.None : DisplayStyle.Flex;
            if (_warningPill != null && _container != null)
            {
                float cw = _container.resolvedStyle.width;
                if (!float.IsNaN(cw) && cw > 120f)
                {
                    float radarSafeW = cw - 708f;
                    float maxWarnW = Mathf.Clamp(Mathf.Min(cw - 48f, radarSafeW > 320f ? radarSafeW : cw - 48f), 320f, 1040f);
                    if (Mathf.Abs(maxWarnW - _lastWarningMaxWidth) > 0.5f)
                    {
                        _lastWarningMaxWidth = maxWarnW;
                        _warningPill.style.maxWidth = maxWarnW;
                    }
                }
            }
            if (_flightCtrl.BlackHoleHorizonFlashTimer > 0.05f)
            {
                Color wc = new Color(1.00f, 0.24f, 0.48f);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    "HORIZONTE DE EVENTOS! FORÇA DE MARÉ EXTREMA — USE DOBRA ESPACIAL [TAB] AGORA!",
                    warnLang,
                    "EVENT HORIZON! EXTREME TIDAL CRUSH — ENGAGE QUANTUM WARP [TAB] NOW!"));
            }
            else if (tel.IsWarpEscapeRequired)
            {
                Color wc = new Color(1.00f, 0.30f, 0.52f);
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                string bhUpper = (tel.NearestBlackHoleName ?? "").ToUpperInvariant();
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"ARMADILHA GRAVITACIONAL ({bhUpper} · MAG {magTxt}) — FUGA APENAS COM DOBRA [TAB]!",
                    warnLang,
                    $"GRAVITY WELL TRAP ({bhUpper} · MAG {magTxt}) — ESCAPE ONLY VIA WARP [TAB]!"));
            }
            else if (tel.IsNearBlackHole && !tel.WarpActive)
            {
                Color wc = new Color(0.88f, 0.44f, 1.00f);
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                string bhUpper = (tel.NearestBlackHoleName ?? "").ToUpperInvariant();
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"ALERTA SINGULARIDADE: {bhUpper} ({UniverseStarMapRules.FormatDistance(tel.NearestBlackHoleDistance, !LocalizationCatalog.IsPortuguese(warnLang))} · MAG {magTxt})!",
                    warnLang,
                    $"SINGULARITY ALERT: {bhUpper} ({UniverseStarMapRules.FormatDistance(tel.NearestBlackHoleDistance, true)} · MAG {magTxt})!"));
            }
            else if (_flightCtrl != null && !_flightCtrl.IsSpaceShipDead && _flightCtrl.ShipCollisionFlashTimer > 0.01f)
            {
                float colPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
                Color wc = Color.Lerp(new Color(0.95f, 0.24f, 0.20f), new Color(1.00f, 0.78f, 0.26f), colPulse * 0.42f);
                int pct = _flightCtrl.CurrentStats.MaxHullHp > 0.01f
                    ? Mathf.Clamp(Mathf.RoundToInt((_flightCtrl.CombatState.CurrentHullHp / _flightCtrl.CurrentStats.MaxHullHp) * 100f), 0, 100)
                    : 0;
                ApplyWarningPillStyle(
                    wc,
                    0.88f,
                    SpaceShipCollisionRules.GetHeadOnWarningBannerText(
                        warnLang,
                        _flightCtrl.LastShipCollisionDamageHp,
                        pct));
            }
            else if (_flightCtrl.CometImpactFlashTimer > 0.05f)
            {
                Color wc = new Color(1.00f, 0.28f, 0.22f);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    "IMPACTO DE COMETA DETECTADO! (-25% ESCUDO / CASCO)",
                    warnLang,
                    "COMET IMPACT DETECTED! (-25% SHIELD / HULL)"));
            }
            else if (tel.IsCometProximityDanger)
            {
                Color wc = new Color(1.00f, 0.56f, 0.18f);
                string cometLabel = string.IsNullOrEmpty(tel.NearestCometName)
                    ? MultiLanguageTextCatalog.Translate("COMETA", warnLang, "COMET")
                    : tel.NearestCometName.ToUpperInvariant();
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"PERIGO: COMETA EM ROTA DE COLISÃO ({cometLabel} · {tel.NearestCometDistance:0} m)!",
                    warnLang,
                    $"DANGER: COMET ON COLLISION COURSE ({cometLabel} · {tel.NearestCometDistance:0} m)!"));
            }
            else if (combat.WeaponCharges.TryGetMostUrgentOverload(out var overloadedCh))
            {
                string ovTag = SpaceDockOverloadVfxRules.ResolveOverloadShortTag(warnLang.ToString());
                float ovPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f);
                Color wc = Color.Lerp(new Color(1.00f, 0.24f, 0.18f), new Color(1.00f, 0.72f, 0.26f), ovPulse);
                ApplyWarningPillStyle(wc, 0.80f, MultiLanguageTextCatalog.Translate(
                    $"{ovTag} NA ARMA: {SpaceWeaponChargeBank.WeaponNamePt(overloadedCh.SkillId).ToUpperInvariant()} ({overloadedCh.ChargePercent:0}%) — RESFRIAMENTO LENTO ATÉ 100%!",
                    warnLang,
                    $"WEAPON {ovTag}: {SpaceWeaponChargeBank.WeaponNameEn(overloadedCh.SkillId).ToUpperInvariant()} ({overloadedCh.ChargePercent:0}%) — SLOW THERMAL COOLDOWN TO 100%!"));
            }
            else if (tel.IsWarpFuelDepleted)
            {
                Color wc = new Color(1.00f, 0.24f, 0.28f);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    "COMBUSTÍVEL DE DOBRA ZERADO (0%) — AGUARDE RECARGA OU USE RESGATE DE EMERGÊNCIA!",
                    warnLang,
                    "WARP FUEL DEPLETED (0%) — WAIT FOR RECHARGE OR USE EMERGENCY RECOVERY!"));
            }
            else if (tel.WarpActive && tel.WarpFuel01 <= 0.22f)
            {
                Color wc = new Color(1.00f, 0.34f, 0.28f);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"ALERTA: COMBUSTÍVEL DE DOBRA CRÍTICO ({tel.WarpFuel01 * 100f:0}%) — COLAPSO IMINENTE!",
                    warnLang,
                    $"ALERT: CRITICAL WARP FUEL ({tel.WarpFuel01 * 100f:0}%) — COLLAPSE IMMINENT!"));
            }
            else if (!tel.WarpActive && tel.WarpFuel01 <= 0.22f)
            {
                Color wc = new Color(1.00f, 0.72f, 0.24f);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"AVISO PREVENTIVO: COMBUSTÍVEL DE DOBRA BAIXO ({tel.WarpFuel01 * 100f:0}%) — RECARREGUE ANTES DE VIAJAR!",
                    warnLang,
                    $"PREVENTIVE ALERT: LOW WARP FUEL ({tel.WarpFuel01 * 100f:0}%) — REFUEL BEFORE JUMPING!"));
            }
            else if (tel.IsInSolarHeatZone)
            {
                Color wc = new Color(1.00f, 0.46f, 0.24f);
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"TEMPESTADE TÉRMICA & MAGNÉTICA SOLAR (MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0.0} m/s²) — CAMPO DE FORÇA ATIVO!",
                    warnLang,
                    $"SOLAR THERMAL & MAGNETIC STORM (MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0.0} m/s²) — FORCE FIELD ACTIVE!"));
            }
            else if (tel.IsInSolarMagneticStorm && !tel.WarpActive)
            {
                Color wc = new Color(1.00f, 0.76f, 0.26f);
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"TEMPESTADE MAGNÉTICA SOLAR ATIVA · CAMPO {magTxt} (SOL HÉLIOS-ANU)",
                    warnLang,
                    $"SOLAR MAGNETIC STORM ACTIVE · FIELD {magTxt} (SUN HELIOS-ANU)"));
            }
            else if (tel.IsInAtmosphereWarning)
            {
                Color wc = new Color(1.00f, 0.82f, 0.32f);
                string domUpper = (tel.DominantBodyName ?? "").ToUpperInvariant();
                ApplyWarningPillStyle(wc, 0.78f, MultiLanguageTextCatalog.Translate(
                    $"LIMITE ATMOSFÉRICO DE {domUpper} — REPULSOR ATIVO",
                    warnLang,
                    $"ATMOSPHERE LIMIT: {domUpper} — REPULSOR ACTIVE"));
            }
            else if (_warningPill != null)
            {
                _warningPill.style.display = DisplayStyle.None;
            }

            long leaderPendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(_session.PlayerSquad[0])
                : 0L;

            // --- Faixa Tática dos Atos Cósmicos II–X (Pilones, Baterias, Comboio, Polaridade, EMP, Estase) ---
            RefreshCosmicTacticalStrip();

            // Geometria do SpaceXpTopLeftCrystalDock (x:16..576, y:8..133) para zerar colisão vertical em 1280x720, 1440x900 e 1920x1080
            var xpDock = GetXpDock();
            bool xpDockVis = xpDock != null && xpDock.style.display != DisplayStyle.None;
            float xpBottom = 133f;
            if (xpDockVis)
            {
                float rh = xpDock.resolvedStyle.height;
                float rt = xpDock.resolvedStyle.top;
                if (!float.IsNaN(rt) && !float.IsNaN(rh) && rh > 20f) xpBottom = Mathf.Max(xpBottom, rt + rh);
            }
            ApplyAutopilotPillClearance();

            if (_warningPillWrap != null)
            {
                bool killActive = _hardcoreKillHud != null && _hardcoreKillHud.IsModalVisible;
                bool storyVis = _uniqueSkillUxOverlay != null && _uniqueSkillUxOverlay.IsStoryHudVisible;
                bool stripVis = _cosmicTacticalStrip != null && _cosmicTacticalStrip.style.display == DisplayStyle.Flex;
                bool autoVis = _autopilotPill != null && _autopilotPill.style.display == DisplayStyle.Flex;
                bool bossVis = _bossBarCard != null && _bossBarCard.style.display == DisplayStyle.Flex;
                float warnTop = 60f;
                if (xpDockVis)
                    warnTop = Mathf.Max(warnTop, xpBottom + 8f);
                if (killActive)
                    // SpaceHardcoreKillHudView sets _hudHost.style.top = 268 inline (+70px height => y:268..338).
                    warnTop = Mathf.Max(warnTop, 346f);
                if (autoVis)
                {
                    float autoTop = _autopilotPill.resolvedStyle.top;
                    float autoH = _autopilotPill.resolvedStyle.height;
                    float autoClear = (!float.IsNaN(autoTop) && !float.IsNaN(autoH) && autoH > 12f)
                        ? (autoTop + autoH + 8f)
                        : 92f;
                    warnTop = Mathf.Max(warnTop, autoClear);
                }
                if (stripVis)
                {
                    float stripH = _cosmicTacticalStrip.resolvedStyle.height;
                    bool hasAlert = _cosmicTacticalAlertLbl != null && _cosmicTacticalAlertLbl.style.display == DisplayStyle.Flex;
                    float stripClear = (!float.IsNaN(stripH) && stripH > 20f)
                        ? (_lastCosmicTacticalStripTop + stripH + 8f)
                        : (_lastCosmicTacticalStripTop + (hasAlert ? 80f : 60f));
                    warnTop = Mathf.Max(warnTop, stripClear);
                }
                if (bossVis)
                {
                    float bossTop = killActive ? 202f : 118f;
                    if (stripVis)
                    {
                        float stripH = _cosmicTacticalStrip.resolvedStyle.height;
                        float stripClear = (!float.IsNaN(stripH) && stripH > 20f) ? (_lastCosmicTacticalStripTop + stripH + 8f) : (_lastCosmicTacticalStripTop + 68f);
                        bossTop = Mathf.Max(bossTop, stripClear);
                    }
                    float bossH = _bossTopWrap != null ? _bossTopWrap.resolvedStyle.height : float.NaN;
                    float bossClear = (!float.IsNaN(bossH) && bossH > 20f)
                        ? (bossTop + bossH + 8f)
                        : (bossTop + 68f + 8f);
                    warnTop = Mathf.Max(warnTop, bossClear);
                }
                if (storyVis)
                {
                    if (_storyHudCard == null || _storyHudCard.panel == null)
                        _storyHudCard = _container?.Q<VisualElement>(className: "story-hud-card");
                    float storyH = _storyHudCard != null ? _storyHudCard.resolvedStyle.height : float.NaN;
                    float storyClear = (!float.IsNaN(storyH) && storyH > 20f)
                        ? (54f + storyH + 8f)
                        : 268f;
                    warnTop = Mathf.Max(warnTop, storyClear);
                }
                _warningPillWrap.style.top = warnTop;
            }

            // --- Prompt de Pouso / Entrada em Planeta ou Nave-Mãe Planetária ([F]) ---
            bool canDock = !_flightCtrl.IsInsideMockPlanet && tel.IsInDockingOrbit && !string.IsNullOrEmpty(tel.DominantBodyId) &&
                           !string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase);
            _dockCard.style.display = (!_starMapExpandedOpen && canDock) ? DisplayStyle.Flex : DisplayStyle.None;
            if (canDock)
            {
                bool isPlanetaryMothership = string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                bool isConfederatedCapital = StarMapAtlasRules.IsConfederatedCapitalPlanet(tel.DominantBodyId);
                if (isPlanetaryMothership)
                {
                    string leaderXpFmt = SpaceUniverseStarMapView.FormatLocaleInteger(leaderPendingXp, warnLang);
                    _dockTitle.text = LocalizationCatalog.T("NAVE-MÃE PLANETÁRIA · BASE CENTRAL", "PLANETARY MOTHERSHIP · CENTRAL BASE");
                    _dockSub.text = leaderPendingXp > 0L
                        ? LocalizationCatalog.T(
                            $"XP em risco: +{leaderXpFmt} XP · Acoplagem liberada ({tel.AltitudeAboveDominantBody:0} m)",
                            $"Unsaved XP at risk: +{leaderXpFmt} XP · Docking clear ({tel.AltitudeAboveDominantBody:0} m)")
                        : LocalizationCatalog.T(
                            $"Base Central segura · Checkpoint pronto ({tel.AltitudeAboveDominantBody:0} m)",
                            $"Central Base safe · Checkpoint ready ({tel.AltitudeAboveDominantBody:0} m)");
                    _dockLandBtn.SetEnabled(true);
                    _dockLandBtn.text = leaderPendingXp > 0L
                        ? LocalizationCatalog.T($"[F] RETORNAR · SALVAR +{leaderXpFmt} XP", $"[F] RETURN · BANK +{leaderXpFmt} XP")
                        : LocalizationCatalog.T("[F] RETORNAR À NAVE-MÃE (CHECKPOINT)", "[F] RETURN TO MOTHERSHIP (CHECKPOINT)");
                    _dockLandBtn.style.backgroundColor = new Color(0.06f, 0.50f, 0.36f, 0.98f);
                    _dockLandBtn.style.color = new Color(1.00f, 0.95f, 0.64f);
                }
                else if (isConfederatedCapital)
                {
                    _dockTitle.text = LocalizationCatalog.T("PLANETA CONFEDERADO GALÁCTICO", "GALACTIC CONFEDERATED PLANET");
                    _dockSub.text = LocalizationCatalog.T(
                        $"Áurea-Nexo · Cidade Principal (Porto Seguro) · Altitude: {tel.AltitudeAboveDominantBody:0} m",
                        $"Aurea-Nexo · Capital City (Safe Harbor) · Altitude: {tel.AltitudeAboveDominantBody:0} m");
                    _dockLandBtn.SetEnabled(true);
                    _dockLandBtn.text = LocalizationCatalog.T(
                        "[F] POUSAR EM PLANETA CONFEDERADO GALÁCTICO",
                        "[F] LAND ON GALACTIC CONFEDERATED PLANET");
                    _dockLandBtn.style.backgroundColor = new Color(0.10f, 0.42f, 0.62f, 0.98f);
                    _dockLandBtn.style.color = new Color(1.00f, 0.90f, 0.52f);
                }
                else
                {
                    bool conquered = _flightCtrl.IsPlanetColonized(tel.DominantBodyId);
                    int guards = _flightCtrl.CountAliveEnemiesNearPlanet(tel.DominantBodyId);
                    string domBodyUpper = (tel.DominantBodyName ?? "").ToUpperInvariant();
                    _dockTitle.text = LocalizationCatalog.T($"ÓRBITA DE {domBodyUpper}", $"ORBIT OF {domBodyUpper}");
                    _dockSub.text = conquered
                        ? LocalizationCatalog.T($"Colônia ativa · Altitude: {tel.AltitudeAboveDominantBody:0} m", $"Active colony · Altitude: {tel.AltitudeAboveDominantBody:0} m")
                        : (guards > 0
                            ? LocalizationCatalog.T($"Guardiãs inimigas: {guards} · Altitude: {tel.AltitudeAboveDominantBody:0} m", $"Hostile guards: {guards} · Altitude: {tel.AltitudeAboveDominantBody:0} m")
                            : LocalizationCatalog.T($"Órbita livre · Altitude: {tel.AltitudeAboveDominantBody:0} m", $"Clear orbit · Altitude: {tel.AltitudeAboveDominantBody:0} m"));
                    _dockLandBtn.text = LocalizationCatalog.T($"[F] ENTRAR EM {domBodyUpper}", $"[F] LAND ON {domBodyUpper}");

                    // Portão orbital de Terra Nova: botão travado até destruir TODAS as naves em órbita
                    bool canEnter = _flightCtrl.CanEnterPlanetNow(tel.DominantBodyId, out int remGuards);
                    bool isEnDock = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
                    bool gated = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(tel.DominantBodyId);
                    _dockLandBtn.SetEnabled(canEnter);
                    if (gated)
                    {
                        _dockLandBtn.text = TerraNovaOrbitalEntryRules.FormatDockButtonLabel(tel.DominantBodyName, remGuards, canEnter, isEnDock);
                        _dockLandBtn.style.backgroundColor = canEnter
                            ? new Color(0.08f, 0.46f, 0.26f, 0.98f)
                            : new Color(0.40f, 0.06f, 0.08f, 0.96f);
                        _dockLandBtn.style.color = canEnter ? new Color(1.00f, 0.94f, 0.62f) : new Color(1.00f, 0.72f, 0.72f);
                        if (canEnter)
                            _dockSub.text = LocalizationCatalog.T(
                                $"Órbita limpa! Planeta inicial liberado · Altitude: {tel.AltitudeAboveDominantBody:0} m",
                                $"Orbit cleared! Starter planet unlocked · Altitude: {tel.AltitudeAboveDominantBody:0} m");
                    }
                    else
                    {
                        _dockLandBtn.style.backgroundColor = new Color(0.76f, 0.54f, 0.10f, 0.96f);
                        _dockLandBtn.style.color = Color.white;
                    }
                }
            }

            // Atualiza a linha de Terra Nova no Radar no MESMO frame em que a contagem de naves orbitais muda
            if (_flightCtrl != null)
            {
                int tnGuards = _flightCtrl.CountAliveEnemiesNearPlanet(TerraNovaOrbitalEntryRules.TerraNovaPlanetId);
                if (tnGuards != _lastTerraNovaGateGuards)
                {
                    _lastTerraNovaGateGuards = tnGuards;
                    _radarRefreshAccum = 0.18f;
                }
            }

            _radarRefreshAccum += Time.unscaledDeltaTime;
            if (_radarRefreshAccum >= 0.18f)
            {
                _radarRefreshAccum = 0f;
                if (_starMapExpandedOpen) UpdateRadarDistances();
            }
            RefreshStarMaps(pw);
        }

        private void RefreshSkillTooltip(MothershipComputedStats stats)
        {
            if (_skillTooltipCard == null) return;
            if (!_hoveredSkill.HasValue)
            {
                _skillTooltipCard.style.display = DisplayStyle.None;
                return;
            }
            var def = MothershipLoadoutSystem.GetSkill(_hoveredSkill.Value);
            if (def == null)
            {
                _skillTooltipCard.style.display = DisplayStyle.None;
                return;
            }
            bool isEn = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            _skillTooltipCard.style.display = DisplayStyle.Flex;
            if (_tooltipIconImg != null) _tooltipIconImg.image = LoadSpaceArt(ResolveOctagonalSkillIconPath(def.Id)) ?? LoadSpaceArt(def.IconResourcePath);
            _tooltipTitleLbl.text = $"[{def.HotkeyLabel}] {(isEn ? def.NameEn : def.NamePt)}";
            var chargeCh = _flightCtrl != null && SpaceWeaponChargeBank.IsChargeManagedWeapon(def.Id)
                ? _flightCtrl.CombatState.WeaponCharges.GetChannel(def.Id)
                : null;
            if (chargeCh != null)
            {
                string ovTag = chargeCh.IsOverloaded
                    ? $" · {SpaceDockOverloadVfxRules.ResolveOverloadShortTag(GameSettingsManager.CurrentLanguage.ToString())}!"
                    : "";
                if (def.Id == MothershipSkillId.LaserTwin)
                {
                    float sustainSec = 100f / Math.Max(0.1f, SpaceWeaponChargeBank.ComputeLaserDrainPerSec(stats));
                    _tooltipMetaLbl.text = LocalizationCatalog.T(
                        $"Carga: {chargeCh.ChargePercent:0}%{ovTag}  ·  Contínuo: {sustainSec:0.#}s  ·  Recarga: {chargeCh.NormalRechargePerSec:0.#}%/s (Sobrecarga {chargeCh.OverloadRechargePerSec:0.#}%/s)",
                        $"Charge: {chargeCh.ChargePercent:0}%{ovTag}  ·  Stream: {sustainSec:0.#}s  ·  Recharge: {chargeCh.NormalRechargePerSec:0.#}%/s (Overload {chargeCh.OverloadRechargePerSec:0.#}%/s)");
                }
                else if (def.Id == MothershipSkillId.MissileSalvo)
                {
                    _tooltipMetaLbl.text = LocalizationCatalog.T(
                        $"Carga: {chargeCh.ChargePercent:0}% ({chargeCh.ReadyShots}/5){ovTag}  ·  20%/míssil  ·  Recarga: 10%/s (Sobrecarga 5%/s)",
                        $"Charge: {chargeCh.ChargePercent:0}% ({chargeCh.ReadyShots}/5){ovTag}  ·  20%/missile  ·  Recharge: 10%/s (Overload 5%/s)");
                }
                else
                {
                    _tooltipMetaLbl.text = LocalizationCatalog.T(
                        $"Carga: {chargeCh.ChargePercent:0}% ({chargeCh.ReadyShots}/7){ovTag}  ·  ~14,3%/mina  ·  Recarga: 8%/s (Sobrecarga 4%/s)",
                        $"Charge: {chargeCh.ChargePercent:0}% ({chargeCh.ReadyShots}/7){ovTag}  ·  ~14.3%/mine  ·  Recharge: 8%/s (Overload 4%/s)");
                }
            }
            else
            {
                _tooltipMetaLbl.text = def.EnergyCost > 0f
                    ? LocalizationCatalog.T($"Custo: {def.EnergyCost:0} EN  ·  Recarga: {def.CooldownSeconds:0.##}s  ·  8 Fases VFX/UI",
                                            $"Cost: {def.EnergyCost:0} EN  ·  Cooldown: {def.CooldownSeconds:0.##}s  ·  8 VFX/UI Phases")
                    : LocalizationCatalog.T($"Custo: 0 EN  ·  Recarga: {def.CooldownSeconds:0.##}s  ·  8 Fases VFX/UI",
                                            $"Cost: 0 EN  ·  Cooldown: {def.CooldownSeconds:0.##}s  ·  8 VFX/UI Phases");
            }
            _tooltipDescLbl.text = isEn ? def.DescriptionEn : def.DescriptionPt;

            var phases = MothershipLoadoutSystem.GetSkillPhaseNames(def.Id, isEn);
            if (phases != null && phases.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < phases.Count; i++)
                {
                    if (i > 0) sb.Append(i % 2 == 0 ? "\n" : "   |   ");
                    sb.Append(phases[i]);
                }
                _tooltipPhasesLbl.text = sb.ToString();
            }
        }

        private void RefreshTacticalCombatOverlay()
        {
            if (_tacticalLayer == null || _flightCtrl == null) return;
            Camera cam = _flightCtrl.FlightCamera;
            var lockInfo = _flightCtrl.CurrentTargetLock;

            // 0. Mira Central Única (Mayke): ciano normal; troca diretamente para a mira vermelha/roxa quando alvo entra na mira!
            Vector2 lockProjPx = default;
            bool hasLockProj = lockInfo.HasTarget && cam != null && TryProjectWorldToPanel(cam, lockInfo.WorldPos, out lockProjPx);
            float panelCenterX = (_container != null && !float.IsNaN(_container.resolvedStyle.width) && _container.resolvedStyle.width > 10f) ? _container.resolvedStyle.width * 0.5f : 960f;
            float panelCenterY = (_container != null && !float.IsNaN(_container.resolvedStyle.height) && _container.resolvedStyle.height > 10f) ? _container.resolvedStyle.height * 0.5f : 540f;
            bool targetInReticle = hasLockProj && (lockInfo.TargetSource == SpaceTargetSource.CrosshairAim || Vector2.Distance(lockProjPx, new Vector2(panelCenterX, panelCenterY)) <= 145f);

            if (_crosshairImg != null)
            {
                if (_crosshairCyanTex == null) _crosshairCyanTex = LoadSpaceArt(CosmicCrosshairArtResource) ?? LoadSpaceArt(MothershipLoadoutSystem.CrosshairResourcePath);
                if (_crosshairHostileTex == null) _crosshairHostileTex = LoadSpaceArt(CosmicLockHostileArtResource) ?? LoadSpaceArt(MothershipLoadoutSystem.LockReticleResourcePath);

                bool laserActive = _flightCtrl.IsDualLaserBeamActive;
                bool laserCrit = laserActive && _flightCtrl.DualLaserVfx != null && _flightCtrl.DualLaserVfx.IsCritSurge;
                if (targetInReticle && _crosshairHostileTex != null)
                {
                    if (_crosshairImg.image != _crosshairHostileTex)
                        _crosshairImg.image = _crosshairHostileTex;
                    float lockPulse = 1.06f + 0.06f * Mathf.Sin(Time.unscaledTime * 7.5f);
                    _crosshairImg.style.scale = new Scale(new Vector3(lockPulse, lockPulse, 1f));
                    _crosshairImg.tintColor = laserCrit ? new Color(1.00f, 0.88f, 0.42f, 1f) : Color.white;
                }
                else
                {
                    if (_crosshairCyanTex != null && _crosshairImg.image != _crosshairCyanTex)
                        _crosshairImg.image = _crosshairCyanTex;
                    float pulseScale = laserActive
                        ? (1.06f + Mathf.Clamp01(_flightCtrl.DualLaserVfx.CurrentWidthMultiplier) * 0.08f)
                        : 1.0f;
                    _crosshairImg.style.scale = new Scale(new Vector3(pulseScale, pulseScale, 1f));
                    _crosshairImg.tintColor = laserCrit
                        ? new Color(1.00f, 0.88f, 0.36f, 0.98f)
                        : (laserActive ? new Color(0.86f, 1.00f, 1.00f, 0.98f) : Color.white);
                }
            }

            if (_reticleWeaponGauge != null)
            {
                var charges = _flightCtrl.CombatState?.WeaponCharges;
                if (charges == null)
                {
                    _reticleWeaponGauge.Reset();
                }
                else
                {
                    var style = _flightCtrl.DualLaserVfx?.ActiveStyle;
                    bool hasStyle = style != null;
                    var mLock = _flightCtrl.CurrentMissileLockSnapshot;
                    var gaugeInput = new SpaceReticleGaugeInput
                    {
                        LaserChargePercent = charges.Laser.ChargePercent,
                        LaserOverloaded = charges.Laser.IsOverloaded,
                        LaserFiring = _flightCtrl.IsDualLaserBeamActive,
                        LaserFireCadenceRemaining = charges.Laser.FireCadenceRemaining,
                        HasCustomLaserStyle = hasStyle,
                        LaserStyleR = hasStyle ? style.PrimaryR : 0f,
                        LaserStyleG = hasStyle ? style.PrimaryG : 0f,
                        LaserStyleB = hasStyle ? style.PrimaryB : 0f,
                        MissileChargePercent = charges.Missiles.ChargePercent,
                        MissileReadyShots = charges.Missiles.ReadyShots,
                        MissileMaxShots = charges.Missiles.MaxConsecutiveShots,
                        MissileOverloaded = charges.Missiles.IsOverloaded,
                        MissileFireCadenceRemaining = charges.Missiles.FireCadenceRemaining,
                        MissileLockActive = mLock.IsAcquiring || mLock.IsLocked,
                        MineChargePercent = charges.Mines.ChargePercent,
                        MineReadyShots = charges.Mines.ReadyShots,
                        MineMaxShots = charges.Mines.MaxConsecutiveShots,
                        MineOverloaded = charges.Mines.IsOverloaded,
                        MineFireCadenceRemaining = charges.Mines.FireCadenceRemaining,
                        MineProximityAlert = _flightCtrl.AnyCosmicMineInProximityAlert
                    };
                    _reticleWeaponGauge.UpdateFrom(Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f), in gaugeInput);
                }
            }

            // 1. Hit-Marker reativo no centro da mira
            if (_hitMarkerRoot != null)
            {
                bool hm = _flightCtrl.HitMarkerTimer > 0.01f && _flightCtrl.HitMarkerKind != SpaceHitMarkerKind.None;
                _hitMarkerRoot.style.display = hm ? DisplayStyle.Flex : DisplayStyle.None;
                if (hm)
                {
                    Color hmCol = _flightCtrl.HitMarkerKind == SpaceHitMarkerKind.Kill
                        ? new Color(1.00f, 0.28f, 0.34f, 0.98f)
                        : (_flightCtrl.HitMarkerKind == SpaceHitMarkerKind.Crit
                            ? new Color(1.00f, 0.86f, 0.24f, 0.98f)
                            : new Color(0.28f, 0.96f, 1.00f, 0.95f));
                    for (int i = 0; i < _hitMarkerTicks.Count; i++)
                        _hitMarkerTicks[i].style.backgroundColor = hmCol;
                }
            }

            // 2. Barra de Boss Orbital (Dreadnought Capitânia) no topo-centro (desloca abaixo se Banner Superior de Abate ou Faixa Tática estiver ativo!)
            if (_bossTopWrap != null)
            {
                bool killActive = _hardcoreKillHud != null && _hardcoreKillHud.IsModalVisible;
                float bossTop = killActive ? 202f : 118f;
                if (_cosmicTacticalStrip != null && _cosmicTacticalStrip.style.display == DisplayStyle.Flex)
                {
                    float stripH = _cosmicTacticalStrip.resolvedStyle.height;
                    float stripClear = (!float.IsNaN(stripH) && stripH > 20f)
                        ? (_lastCosmicTacticalStripTop + stripH + 8f)
                        : (_lastCosmicTacticalStripTop + 68f);
                    bossTop = Mathf.Max(bossTop, stripClear);
                }
                _bossTopWrap.style.top = bossTop;
            }
            if (_bossBarCard != null)
            {
                bool showBoss = lockInfo.HasTarget && lockInfo.IsBoss && !lockInfo.IsSpaceMonster;
                _bossBarCard.style.display = showBoss ? DisplayStyle.Flex : DisplayStyle.None;
                if (showBoss)
                {
                    _bossNameLbl.text = $"{lockInfo.RoleTag}  {(lockInfo.TargetName ?? "").ToUpperInvariant()}";
                    _bossMetaLbl.text = LocalizationCatalog.T(
                        $"ESCUDO {lockInfo.Shield:0}/{lockInfo.MaxShield:0}  ·  CASCO {lockInfo.Hp:0}/{lockInfo.MaxHp:0}  ·  {lockInfo.DistanceMeters:0} m",
                        $"SHIELD {lockInfo.Shield:0}/{lockInfo.MaxShield:0}  ·  HULL {lockInfo.Hp:0}/{lockInfo.MaxHp:0}  ·  {lockInfo.DistanceMeters:0} m");
                    _bossShieldFill.style.width = Length.Percent(lockInfo.MaxShield > 0.1f ? Mathf.Clamp01(lockInfo.Shield / lockInfo.MaxShield) * 100f : 0f);
                    _bossHpFill.style.width = Length.Percent(lockInfo.MaxHp > 0.1f ? Mathf.Clamp01(lockInfo.Hp / lockInfo.MaxHp) * 100f : 0f);
                }
            }

            // 2B. Atualiza Banner Superior de Abate + Barra de XP Permanente no Canto Inferior Esquerdo + Popups Flutuantes Agrupados
            if (_hardcoreKillHud != null)
            {
                if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                {
                    var leader = _session.PlayerSquad[0];
                    int heroLv = Mathf.Max(1, leader.Level);
                    int maxXp = Mathf.Max(1, PlanetDiscover.Core.Combat.ExperienceSystem.XpForNextLevel(heroLv));
                    var xpSeg = PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.ComputeBarSegments(leader);
                    _hardcoreKillHud.SyncLiveHeroXp(heroLv, leader.Experience, maxXp, xpSeg.ConsolidatedFill01, xpSeg.UnconsolidatedXp);
                }
                float panelW = _container != null ? _container.resolvedStyle.width : 1920f;
                if (float.IsNaN(panelW) || panelW <= 10f) panelW = 1920f;
                float unscaledDt = Time.unscaledDeltaTime > 0.0001f ? Time.unscaledDeltaTime : 0.016f;
                _hardcoreKillHud.Tick(unscaledDt, panelW, worldPos =>
                {
                    if (cam != null && TryProjectWorldToPanel(cam, worldPos, out Vector2 pt))
                        return (true, pt);
                    return (false, Vector2.zero);
                });
            }

            // 3. Retícula 3D de Lock-On ([R]) + Retícula Convergente de Míssil ([2]) + Lead Pip PNG preditivo
            var mSnap = _flightCtrl.CurrentMissileLockSnapshot;
            Vector2 mPx = default;
            bool hasMissileProj = mSnap.HasTarget
                && (mSnap.IsAcquiring || mSnap.IsLocked)
                && cam != null
                && TryProjectWorldToPanel(cam, mSnap.TargetWorldPos, out mPx);
            bool hasEitherTargetId = !string.IsNullOrEmpty(mSnap.TargetId) || !string.IsNullOrEmpty(lockInfo.TargetId);
            bool sameTypedTarget = mSnap.TargetKind == lockInfo.TargetKind
                && (hasEitherTargetId
                    ? string.Equals(mSnap.TargetId, lockInfo.TargetId, StringComparison.Ordinal)
                    : mSnap.TargetIndex == lockInfo.TargetIndex);
            bool missileCoversSameTarget = hasMissileProj
                && lockInfo.HasTarget
                && ((mSnap.TargetKind != SpaceMissileTargetKind.None && lockInfo.TargetKind != SpaceMissileTargetKind.None)
                    ? sameTypedTarget
                    : Vector3.Distance(mSnap.TargetWorldPos, lockInfo.WorldPos) < 6f);

            if (_lockBoxRoot != null && _leadPip != null)
            {
                if (lockInfo.HasTarget && cam != null && TryProjectWorldToPanel(cam, lockInfo.WorldPos, out Vector2 lockPx))
                {
                    _lockBoxRoot.style.display = DisplayStyle.Flex;
                    _lockBoxRoot.style.left = lockPx.x - 56f;
                    _lockBoxRoot.style.top = lockPx.y - 56f;

                    Color lockTint = lockInfo.IsBoss
                        ? new Color(1.00f, 0.34f, 0.72f, 0.96f)
                        : new Color(1.00f, 0.36f, 0.28f, 0.94f);
                    if (_lockReticleImg != null)
                    {
                        _lockReticleImg.style.display = missileCoversSameTarget ? DisplayStyle.None : DisplayStyle.Flex;
                        _lockReticleImg.tintColor = lockTint;
                    }
                    if (_lockRolePillHost != null)
                        _lockRolePillHost.style.top = missileCoversSameTarget ? -44 : -24;
                    if (_lockMetaStack != null)
                        _lockMetaStack.style.top = missileCoversSameTarget ? 150 : 114;

                    int lockDistInt = Mathf.RoundToInt(lockInfo.DistanceMeters);
                    bool targetSwitched = EvaluateTargetLockSwitched(lockInfo);
                    RefreshEnhancedTargetLockBadgeAndHp(lockInfo, targetSwitched);
                    if (targetSwitched || lockDistInt != _lastLockDistInt)
                    {
                        _lastLockDistInt = lockDistInt;
                        _lockNameDistLbl.text = $"{lockInfo.TargetName}  ·  {lockDistInt} m";
                    }

                    bool hasSh = lockInfo.MaxShield > 0.1f;
                    _lockShieldBg.style.display = hasSh ? DisplayStyle.Flex : DisplayStyle.None;
                    if (hasSh)
                        _lockShieldFill.style.width = Length.Percent(Mathf.Clamp01(lockInfo.Shield / lockInfo.MaxShield) * 100f);
                    float lockHpNorm = lockInfo.MaxHp > 0.1f ? Mathf.Clamp01(lockInfo.Hp / lockInfo.MaxHp) : 0f;
                    if (_lockHpPlasmaBar != null)
                    {
                        float dtLock = Time.unscaledDeltaTime > 0.0001f ? Time.unscaledDeltaTime : 0.016f;
                        if (targetSwitched) _lockHpPlasmaBar.SnapValue(lockHpNorm);
                        else _lockHpPlasmaBar.SetValue(lockHpNorm, dtLock);
                    }

                    if (TryProjectWorldToPanel(cam, lockInfo.LeadWorldPos, out Vector2 leadPx))
                    {
                        if (_leadPipTex == null)
                        {
                            _leadPipTex = LoadSpaceArt(MissileLeadPipArtResource);
                            if (_leadPipImg != null && _leadPipTex != null)
                                _leadPipImg.image = _leadPipTex;
                        }
                        _leadPip.style.display = DisplayStyle.Flex;
                        _leadPip.style.left = leadPx.x - 12f;
                        _leadPip.style.top = leadPx.y - 12f;
                    }
                    else
                    {
                        _leadPip.style.display = DisplayStyle.None;
                    }
                }
                else
                {
                    ResetTargetLockDisplayState();
                    _lockBoxRoot.style.display = DisplayStyle.None;
                    _leadPip.style.display = DisplayStyle.None;
                }
            }

            if (_missileLockStageRoot != null)
            {
                if (!hasMissileProj)
                {
                    _missileLockStageRoot.style.display = DisplayStyle.None;
                }
                else
                {
                    _missileLockStageRoot.style.display = DisplayStyle.Flex;
                    _missileLockStageRoot.style.left = mPx.x;
                    _missileLockStageRoot.style.top = mPx.y;

                    if (mSnap.IsAcquiring)
                    {
                        if (_missileAcquiringTex == null) _missileAcquiringTex = LoadSpaceArt(MissileLockAcquiringArtResource);
                        if (_missileLockReticleImg != null)
                        {
                            if (_missileLockReticleImg.image != _missileAcquiringTex)
                                _missileLockReticleImg.image = _missileAcquiringTex;
                            float prog = Mathf.Clamp01(mSnap.Progress01);
                            float acqScale = Mathf.Lerp(1.75f, 1.00f, prog);
                            _missileLockReticleImg.style.scale = new Scale(new Vector3(acqScale, acqScale, 1f));
                            _missileLockReticleImg.style.rotate = new Rotate(Angle.Degrees((Time.unscaledTime * 110f) % 360f));
                            _missileLockReticleImg.tintColor = Color.Lerp(
                                new Color(1.00f, 0.86f, 0.42f, 0.96f),
                                new Color(1.00f, 0.96f, 0.72f, 1.00f),
                                prog);
                        }
                        if (_missileLockRingCanvas != null)
                        {
                            _missileLockRingCanvas.style.display = DisplayStyle.Flex;
                            _missileLockRingCanvas.Progress01 = Mathf.Clamp01(mSnap.Progress01);
                            _missileLockRingCanvas.MarkDirtyRepaint();
                        }
                        if (_missileLockBadgeLbl != null)
                        {
                            _missileLockBadgeLbl.EnableInClassList("missile-lock-badge--acquiring", true);
                            _missileLockBadgeLbl.EnableInClassList("missile-lock-badge--locked", false);
                            int pct = Mathf.RoundToInt(Mathf.Clamp01(mSnap.Progress01) * 100f);
                            _missileLockBadgeLbl.text = LocalizationCatalog.T($"TRAVANDO {pct}%", $"LOCKING {pct}%");
                        }
                        if (_missileLockHoldTrack != null)
                            _missileLockHoldTrack.style.display = DisplayStyle.None;
                    }
                    else
                    {
                        if (_missileConfirmedTex == null) _missileConfirmedTex = LoadSpaceArt(MissileLockConfirmedArtResource);
                        if (_missileLockReticleImg != null)
                        {
                            if (_missileLockReticleImg.image != _missileConfirmedTex)
                                _missileLockReticleImg.image = _missileConfirmedTex;
                            float lkScale = 1.035f + 0.035f * Mathf.Sin(Time.unscaledTime * 12f);
                            _missileLockReticleImg.style.scale = new Scale(new Vector3(lkScale, lkScale, 1f));
                            _missileLockReticleImg.style.rotate = new Rotate(Angle.Degrees(0f));
                            _missileLockReticleImg.tintColor = Color.white;
                        }
                        if (_missileLockRingCanvas != null)
                            _missileLockRingCanvas.style.display = DisplayStyle.None;
                        if (_missileLockBadgeLbl != null)
                        {
                            _missileLockBadgeLbl.EnableInClassList("missile-lock-badge--acquiring", false);
                            _missileLockBadgeLbl.EnableInClassList("missile-lock-badge--locked", true);
                            _missileLockBadgeLbl.text = LocalizationCatalog.T("TRAVADO · [2] DISPARAR", "LOCKED · [2] FIRE");
                        }
                        if (_missileLockHoldTrack != null)
                            _missileLockHoldTrack.style.display = DisplayStyle.Flex;
                        if (_missileLockHoldFill != null)
                            _missileLockHoldFill.style.width = Length.Percent(Mathf.Clamp01(mSnap.HoldRemaining01) * 100f);
                    }
                }
            }

            RefreshMissionMarkersLayer(cam, lockInfo);

            // 4. Pool de Números de Dano / Cura / Recompensa Flutuantes (3D -> 2D)
            var popups = _flightCtrl.ActiveDamagePopups;
            int used = 0;
            if (cam != null && popups != null)
            {
                for (int i = 0; i < popups.Count && used < _damagePopupPool.Count; i++)
                {
                    var p = popups[i];
                    if (!TryProjectWorldToPanel(cam, p.WorldPos, out Vector2 px)) continue;
                    var lbl = _damagePopupPool[used++];
                    float alpha = Mathf.Clamp01(1f - Mathf.Pow(p.Age / Mathf.Max(0.1f, p.Duration), 2.2f));
                    lbl.style.display = DisplayStyle.Flex;
                    lbl.text = p.Text;
                    lbl.style.fontSize = p.IsBig ? 17 : (p.IsCrit ? 15 : 13);
                    lbl.style.color = new Color(p.Color.r, p.Color.g, p.Color.b, alpha);
                    lbl.style.left = px.x - 90f;
                    lbl.style.top = px.y - 14f;
                }
            }
            for (int i = used; i < _damagePopupPool.Count; i++)
                _damagePopupPool[i].style.display = DisplayStyle.None;
        }

        private bool TryProjectWorldToPanel(Camera cam, Vector3 worldPos, out Vector2 panelPos)
        {
            panelPos = Vector2.zero;
            if (cam == null || _container == null || _container.panel == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.1f) return false;
            // Converte coordenadas de tela Unity (y=0 embaixo) para UI Toolkit Panel (y=0 em cima)
            Vector2 screenTopLeft = new Vector2(sp.x, Screen.height - sp.y);
            panelPos = RuntimePanelUtils.ScreenToPanel(_container.panel, screenTopLeft);
            float w = _container.resolvedStyle.width;
            float h = _container.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 1f) w = 1920f;
            if (float.IsNaN(h) || h <= 1f) h = 1080f;
            return panelPos.x >= -120f && panelPos.x <= w + 120f && panelPos.y >= -80f && panelPos.y <= h + 80f;
        }

        private static Texture2D LoadSpaceArt(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (SpaceArtCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resourcePath);
                if (sp != null) tex = sp.texture;
            }
            SpaceArtCache[resourcePath] = tex;
            return tex;
        }

        private void Update()
        {
            if (!_isBuilt || !_isVisible) return;

            var kb = Keyboard.current;
            if (kb != null && kb.uKey.wasPressedThisFrame && !_starMapExpandedOpen && !GameInputBindings.IsTextInputFocused())
            {
                if (IsPropulsionModalOpen || !UIInputBlocker.IsModalOpen)
                    TogglePropulsionModal();
            }
            if (kb != null && kb.jKey.wasPressedThisFrame && !_starMapExpandedOpen && !GameInputBindings.IsTextInputFocused())
            {
                if (_bountiesDrawerOpen || !UIInputBlocker.IsModalOpen)
                    ToggleBountiesDrawer();
            }

            RefreshNow();
            float unscaledDt = Time.unscaledDeltaTime;
            _propulsionControl?.TickPlasma(unscaledDt);
            _uniqueSkillUxOverlay?.Sync(unscaledDt);
            bool suppressSm = ShouldSuppressSpaceMonsterOverlay();
            _spaceMonsterSkillUxOverlay?.SetVisible(!suppressSm);
            if (!suppressSm)
                _spaceMonsterSkillUxOverlay?.Sync(unscaledDt, _hardcoreKillHud != null && _hardcoreKillHud.IsModalVisible);
            RefreshSpaceMonsterDebuffScreenFx(suppressSm);
            TickSpaceLootToasts(unscaledDt);
            if (_bountiesDrawerOpen && !_starMapExpandedOpen)
            {
                _bountyTimerTickAccum += unscaledDt;
                if (_bountyTimerTickAccum >= 0.5f)
                {
                    _bountyTimerTickAccum = 0f;
                    RefreshActiveBountyCountdownLabels();
                }
            }
        }

        private void RefreshSpaceMonsterDebuffScreenFx(bool suppressed)
        {
            if (_smDebuffScreenFx == null) return;
            if (suppressed || _flightCtrl == null)
            {
                if (_smDebuffScreenFx.style.display != DisplayStyle.None)
                    _smDebuffScreenFx.style.display = DisplayStyle.None;
                return;
            }

            var debuffs = _flightCtrl.ActiveSpaceMonsterDebuffs;
            bool hasInkBlind = false;
            bool hasEmpDisrupt = false;
            float inkStrength = 0f;
            float empStrength = 0f;
            if (debuffs != null)
            {
                for (int i = 0; i < debuffs.Count; i++)
                {
                    var d = debuffs[i];
                    float frac = d.DurationSeconds > 0.01f ? Mathf.Clamp01(d.RemainingSeconds / d.DurationSeconds) : 0f;
                    if (d.Effect == SpaceMonsterStatusEffect.InkBlind && d.RemainingSeconds > 0f)
                    {
                        hasInkBlind = true;
                        inkStrength = Mathf.Max(inkStrength, Mathf.Clamp01(0.45f + frac * 0.55f));
                    }
                    else if (d.Effect == SpaceMonsterStatusEffect.EmpDisrupt && d.RemainingSeconds > 0f)
                    {
                        hasEmpDisrupt = true;
                        empStrength = Mathf.Max(empStrength, Mathf.Clamp01(0.40f + frac * 0.60f));
                    }
                }
            }

            if (!hasInkBlind && !hasEmpDisrupt)
            {
                if (_smDebuffScreenFx.style.display != DisplayStyle.None)
                    _smDebuffScreenFx.style.display = DisplayStyle.None;
                return;
            }

            _smDebuffScreenFx.style.display = DisplayStyle.Flex;
            float t = Mathf.Repeat(Time.unscaledTime, 60f);
            if (hasInkBlind)
            {
                float pulse = 0.86f + 0.14f * Mathf.Sin(t * 4.5f);
                _smDebuffScreenFx.style.backgroundColor = new Color(0.03f, 0.01f, 0.10f, 0.30f * inkStrength * pulse);
                float bw = 82f * inkStrength;
                _smDebuffScreenFx.style.borderTopWidth = bw;
                _smDebuffScreenFx.style.borderBottomWidth = bw;
                _smDebuffScreenFx.style.borderLeftWidth = bw;
                _smDebuffScreenFx.style.borderRightWidth = bw;
                Color rim = new Color(0.05f, 0.02f, 0.16f, 0.66f * inkStrength * pulse);
                _smDebuffScreenFx.style.borderTopColor = rim;
                _smDebuffScreenFx.style.borderBottomColor = rim;
                _smDebuffScreenFx.style.borderLeftColor = rim;
                _smDebuffScreenFx.style.borderRightColor = rim;
            }
            else
            {
                float flicker = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 17f));
                _smDebuffScreenFx.style.backgroundColor = new Color(0.18f, 0.06f, 0.34f, 0.09f * empStrength * flicker);
                float bw = 5f;
                _smDebuffScreenFx.style.borderTopWidth = bw;
                _smDebuffScreenFx.style.borderBottomWidth = bw;
                _smDebuffScreenFx.style.borderLeftWidth = bw;
                _smDebuffScreenFx.style.borderRightWidth = bw;
                Color rim = Color.Lerp(
                    new Color(0.22f, 0.90f, 1.00f, 0.62f * empStrength * flicker),
                    new Color(0.86f, 0.28f, 1.00f, 0.58f * empStrength * flicker),
                    0.5f + 0.5f * Mathf.Sin(t * 11f));
                _smDebuffScreenFx.style.borderTopColor = rim;
                _smDebuffScreenFx.style.borderBottomColor = rim;
                _smDebuffScreenFx.style.borderLeftColor = rim;
                _smDebuffScreenFx.style.borderRightColor = rim;
            }
        }

        private void OnDestroy()
        {
            _missileBtnPointerId = -1;
            _laserBtnPointerId = -1;
            _laserPointerHoldUsed = false;
            _flightCtrl?.SetHudMissileHeld(false);
            _flightCtrl?.SetHudContinuousLaserHold(false);
            UIInputBlocker.SetModalOpen("SpaceStarAtlasModal", false);
            ClearSpaceLootToasts();
            _lootToastStrip = null;
            _lootToastHeaderLbl = null;
            _lootToastItemsRoot = null;
            _activeBountyTimerLabels.Clear();
            _cachedBountiesById.Clear();
            _cachedXpDock = null;
            _rwrFxRoot = null;
            _storyHudCard = null;
            _missileLockStageRoot = null;
            InvulnerabilityGuard.Changed -= HandleInvulnerabilityChanged;
            GameSettingsManager.OnSettingsChanged -= HandleInvulnSettingsChanged;
            _invulnBadge = null;
            _invulnLabel = null;
            _lastInvulnVisible = false;
            _lastInvulnLang = (GameLanguage)(-1);
            if (_flightCtrl != null)
            {
                _flightCtrl.OnHardcoreKillEvent -= HandleHardcoreKillEvent;
                _flightCtrl.OnCosmicStoryModalRequested -= OpenCosmicStoryModal;
                _flightCtrl.OnCosmicActSummaryReady -= HandleCosmicActSummaryReady;
                _flightCtrl.OnCosmicStoryMissionCompleted -= HandleCosmicStoryMissionCompleted;
                _flightCtrl.OnSpaceBountiesChanged -= RefreshBountiesDrawer;
                _flightCtrl.OnRadarDiscoveryChanged -= RebuildRadarList;
            }
            _pendingCaptainCompletionEvt = null;
            _uniqueSkillUxOverlay?.Dispose();
            _uniqueSkillUxOverlay = null;
            _spaceMonsterSkillUxOverlay?.Dispose();
            _spaceMonsterSkillUxOverlay = null;
            if (_smDebuffScreenFx != null)
            {
                _smDebuffScreenFx.RemoveFromHierarchy();
                _smDebuffScreenFx = null;
            }
            if (_shipCollisionFlashBorder != null)
            {
                _shipCollisionFlashBorder.RemoveFromHierarchy();
                _shipCollisionFlashBorder = null;
            }
            _shipCollisionFlashActive = false;
            CloseCosmicStoryModal();
            CloseCosmicActSummaryModal();
            CloseBountiesDrawer();
            _hardcoreKillHud?.HideImmediate();
            _hardcoreKillHud = null;
            _reticleWeaponGauge?.Reset();
            _reticleWeaponGauge = null;
            _propulsionControl?.Dispose();
            _propulsionControl = null;
            _tutorialOverlay?.Dispose();
            _tutorialOverlay = null;
            _compactMap?.Dispose();
            _compactMap = null;
            _expandedMap?.Dispose();
            _expandedMap = null;
            _starMapSun3DStage?.Dispose();
            _starMapSun3DStage = null;
            BgmMusicPlayerOverlay.SetSpaceStarMapSuppressed(false);
            BgmMusicPlayerOverlay.SetSpaceFlightRightRailMode(false);

            SyncPickAreas(false);
            if (_container != null)
            {
                _container.RemoveFromHierarchy();
                _container = null;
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
            _isBuilt = false;
        }

        private void HandleInvulnerabilityChanged(bool _)
        {
            RefreshInvulnerableBadge();
        }

        private void HandleInvulnSettingsChanged()
        {
            _lastHudLang = (GameLanguage)(-1);
            RefreshInvulnerableBadge();
        }

        private void RefreshInvulnerableBadge()
        {
            if (_invulnBadge == null) return;
            bool show = _isVisible && !_starMapExpandedOpen && InvulnerabilityGuard.IsInvulnerable
                && (_flightCtrl == null || !_flightCtrl.IsSpaceShipDead);
            var display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (_invulnBadge.style.display != display)
                _invulnBadge.style.display = display;

            if (!show)
            {
                _lastInvulnVisible = false;
                return;
            }

            var lang = GameSettingsManager.CurrentLanguage;
            bool fromTutorial = InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.Tutorial)
                || InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.IntroDialogue);
            bool fromVideo = InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.VideoCutscene);

            if (!_lastInvulnVisible || lang != _lastInvulnLang)
            {
                if (_invulnLabel != null)
                    _invulnLabel.text = LocalizationCatalog.GetInvulnerableBadgeLabel(lang);
            }

            if (!_lastInvulnVisible || lang != _lastInvulnLang || fromTutorial != _lastInvulnFromTutorial || fromVideo != _lastInvulnFromVideo)
            {
                _invulnBadge.tooltip = LocalizationCatalog.GetInvulnerableTooltip(lang, fromTutorial, fromVideo);
                _lastInvulnLang = lang;
                _lastInvulnFromTutorial = fromTutorial;
                _lastInvulnFromVideo = fromVideo;
            }

            _lastInvulnVisible = true;
        }

        private void SyncPickAreas(bool register)
        {
            VisualElement[] panels = { _aimAssistBtn, _radarCard, _telCard, _leftTacticalDock, _mineRemoteDock, _combatDock, _skillsRightDock, _dockCard, _expandedMapOverlay, _bountiesDrawer, _shipSwapDrawer, _cosmicActSummaryBackdrop };
            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] == null) continue;
                if (register && panels[i].style.display != DisplayStyle.None)
                    UIInputBlocker.RegisterPickArea(panels[i]);
                else
                    UIInputBlocker.UnregisterPickArea(panels[i]);
            }
        }

        private void ApplyTerraNovaRadarGate(Button rowBtn, Label nameLbl, string bodyId, string bodyName, bool selected)
        {
            if (rowBtn == null || _flightCtrl == null) return;
            bool canEnter = _flightCtrl.CanEnterPlanetNow(bodyId, out int remGuards);
            bool isEn = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

            rowBtn.SetEnabled(canEnter);
            rowBtn.style.opacity = canEnter ? 1f : 0.92f;
            rowBtn.tooltip = canEnter
                ? (isEn ? "Click to land on the starter planet" : "Clique para entrar no planeta inicial")
                : TerraNovaOrbitalEntryRules.FormatBlockedToast(bodyName, remGuards, isEn);
            if (_starAtlasModalStyleSheet != null)
            {
                ClearInlineButtonBoxColors(rowBtn);
                rowBtn.EnableInClassList("sa-row--gate-open", canEnter);
                rowBtn.EnableInClassList("sa-row--gate-locked", !canEnter);
                rowBtn.EnableInClassList("sa-row--selected", selected);
            }
            else
            {
                rowBtn.style.backgroundColor = canEnter
                    ? new Color(0.039f, 0.055f, 0.043f, 0.96f)
                    : new Color(0.063f, 0.039f, 0.039f, 0.94f);

                Color rim = canEnter
                    ? (selected ? new Color(1.00f, 0.86f, 0.30f, 1f) : new Color(0.36f, 1.00f, 0.62f, 0.95f))
                    : new Color(1.00f, 0.26f, 0.30f, selected ? 1f : 0.85f);
                float bw = selected ? 2.0f : 1.4f;
                rowBtn.style.borderTopWidth = bw; rowBtn.style.borderBottomWidth = bw;
                rowBtn.style.borderLeftWidth = bw; rowBtn.style.borderRightWidth = bw;
                rowBtn.style.borderTopColor = rim; rowBtn.style.borderBottomColor = rim;
                rowBtn.style.borderLeftColor = rim; rowBtn.style.borderRightColor = rim;
            }

            if (nameLbl != null)
            {
                nameLbl.text = TerraNovaOrbitalEntryRules.FormatRadarLabel(bodyName, remGuards, canEnter, isEn);
                nameLbl.style.color = canEnter ? new Color(0.62f, 1.00f, 0.74f) : new Color(1.00f, 0.58f, 0.58f);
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

            // Fallback seguro sem UIThemeAndPanelManager: GameObject raiz fora de qualquer hierarquia UIDocument pai!
            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("SpaceFlightHud_UIDoc");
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
                _standalonePs.sortingOrder = 250;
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

        private void EnsureBuilt()
        {
            if (_isBuilt && _container != null && _container.parent != null) return;

            var hostRoot = ResolveHostRoot();
            if (hostRoot == null) return;

            InvulnerabilityGuard.Changed -= HandleInvulnerabilityChanged;
            GameSettingsManager.OnSettingsChanged -= HandleInvulnSettingsChanged;
            _invulnBadge = null;
            _invulnLabel = null;
            _lastInvulnVisible = false;
            _lastInvulnLang = (GameLanguage)(-1);
            _lastSkillLang = (GameLanguage)(-1);
            _lastDockVfxUnscaledTime = -1f;
            _dockCrystalVfx = null;
            _storyHudCard = null;
            _missileBtnPointerId = -1;
            _flightCtrl?.SetHudMissileHeld(false);
            _lastBottomScalePanelW = -1f;
            _lastBottomScalePanelH = -1f;
            _lastLeftTacticalBottom = -1f;
            _lastBottomScale = 1f;
            _reticleWeaponGauge?.Reset();
            _reticleWeaponGauge = null;
            _propulsionControl?.Dispose();
            _propulsionControl = null;
            _tutorialOverlay?.Dispose();
            _tutorialOverlay = null;
            _compactMap?.Dispose();
            _compactMap = null;
            _expandedMap?.Dispose();
            _expandedMap = null;
            _starMapSun3DStage?.Dispose();
            _starMapSun3DStage = null;
            if (_container != null)
            {
                _container.RemoveFromHierarchy();
                _container = null;
            }
            _skillWidgets.Clear();
            _hitMarkerTicks.Clear();
            _damagePopupPool.Clear();

            _container = new VisualElement { name = "space_flight_hud_root" };
            _container.AddToClassList(CosmicThemeApplier.SkipClass);
            _container.AddToClassList(SolidTextBackdrop.SkipClass);
            _container.pickingMode = PickingMode.Ignore;
            _container.style.position = Position.Absolute;
            _container.style.left = 0;
            _container.style.right = 0;
            _container.style.top = 0;
            _container.style.bottom = 0;
            // Fonte personalizada do projeto (Planet Discover Modern UI) em toda a HUD cósmica
            var hudFont = Resources.Load<Font>("Fonts/PlanetDiscoverRunic");
            if (hudFont != null)
                _container.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(hudFont));
            _container.style.display = DisplayStyle.None;
            _wormholeStyleSheet = Resources.Load<StyleSheet>(SpaceFlightWorld3DController.WormholeOverlayUssResource);
            if (_wormholeStyleSheet != null)
                _container.styleSheets.Add(_wormholeStyleSheet);
            _solarStyleSheet = Resources.Load<StyleSheet>(SpaceFlightWorld3DController.SolarCssUssResource);
            if (_solarStyleSheet != null)
                _container.styleSheets.Add(_solarStyleSheet);
            _blackHoleOverlayStyleSheet = Resources.Load<StyleSheet>(SpaceFlightWorld3DController.BlackHoleOverlayUssResource);
            if (_blackHoleOverlayStyleSheet != null)
                _container.styleSheets.Add(_blackHoleOverlayStyleSheet);
            _mineStyleSheet = Resources.Load<StyleSheet>(SpaceFlightWorld3DController.MineOverlayUssResource);
            if (_mineStyleSheet != null)
                _container.styleSheets.Add(_mineStyleSheet);
            _missileLockStyleSheet = Resources.Load<StyleSheet>(MissileLockOverlayUssResource);
            if (_missileLockStyleSheet != null)
                _container.styleSheets.Add(_missileLockStyleSheet);
            hostRoot.Add(_container);

            // ==================== CAMADA CSS/USS DE BURACO DE MINHOCA, COROA SOLAR, BURACO NEGRO/MAGNETOSFERA, EXPLOSÃO DAS MINAS & ALARME RWR ====================
            BuildWormholeCssOverlay();
            BuildSolarCssOverlay();
            BuildBlackHoleAndMagneticOverlay();
            BuildMineBlastCssOverlay();
            BuildRwrIncomingLockOverlay();
            BuildShipCollisionFlashOverlay();

            // ==================== CAMADA TÁTICA 3D->2D (MIRA, HIT-MARKER, LOCK-ON, LEAD PIP, POPUPS DE DANO) ====================
            _tacticalLayer = new VisualElement { name = "SpaceTacticalOverlayLayer" };
            _tacticalLayer.pickingMode = PickingMode.Ignore;
            _tacticalLayer.style.position = Position.Absolute;
            _tacticalLayer.style.left = 0;
            _tacticalLayer.style.right = 0;
            _tacticalLayer.style.top = 0;
            _tacticalLayer.style.bottom = 0;
            _tacticalLayer.style.overflow = Overflow.Hidden;
            _container.Add(_tacticalLayer);

            // Mira Central AAA (256x256 RGBA supersampled) + Hit-Marker reativo
            var centerReticleWrap = new VisualElement { name = "SpaceCenterReticleWrap" };
            centerReticleWrap.pickingMode = PickingMode.Ignore;
            centerReticleWrap.style.position = Position.Absolute;
            centerReticleWrap.style.left = 0;
            centerReticleWrap.style.right = 0;
            centerReticleWrap.style.top = 0;
            centerReticleWrap.style.bottom = 0;
            centerReticleWrap.style.alignItems = Align.Center;
            centerReticleWrap.style.justifyContent = Justify.Center;
            _tacticalLayer.Add(centerReticleWrap);

            _crosshairImg = new Image
            {
                name = "SpaceCrosshairArt",
                image = LoadSpaceArt(CosmicCrosshairArtResource) ?? LoadSpaceArt(MothershipLoadoutSystem.CrosshairResourcePath),
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = new Color(0.88f, 0.98f, 1.00f, 0.92f)
            };
            _crosshairImg.pickingMode = PickingMode.Ignore;
            _crosshairImg.style.width = 76;
            _crosshairImg.style.height = 76;
            centerReticleWrap.Add(_crosshairImg);

            _reticleWeaponGauge = new SpaceReticleWeaponGaugeView();
            centerReticleWrap.Add(_reticleWeaponGauge.Root);

            _hitMarkerRoot = new VisualElement { name = "SpaceHitMarkerRoot" };
            _hitMarkerRoot.pickingMode = PickingMode.Ignore;
            _hitMarkerRoot.style.position = Position.Absolute;
            _hitMarkerRoot.style.width = 48;
            _hitMarkerRoot.style.height = 48;
            _hitMarkerRoot.style.display = DisplayStyle.None;
            centerReticleWrap.Add(_hitMarkerRoot);

            float[] tickX = { 6f, 30f, 6f, 30f };
            float[] tickY = { 12f, 12f, 34f, 34f };
            float[] tickAng = { 45f, -45f, -45f, 45f };
            for (int t = 0; t < 4; t++)
            {
                var tick = new VisualElement();
                tick.pickingMode = PickingMode.Ignore;
                tick.style.position = Position.Absolute;
                tick.style.left = tickX[t];
                tick.style.top = tickY[t];
                tick.style.width = 12;
                tick.style.height = 2.5f;
                tick.style.borderTopLeftRadius = 2; tick.style.borderTopRightRadius = 2;
                tick.style.borderBottomLeftRadius = 2; tick.style.borderBottomRightRadius = 2;
                tick.style.backgroundColor = new Color(0.28f, 0.96f, 1.00f, 0.95f);
                tick.style.rotate = new Rotate(Angle.Degrees(tickAng[t]));
                _hitMarkerRoot.Add(tick);
                _hitMarkerTicks.Add(tick);
            }

            BuildMissionMarkersLayer();

            // Retícula 3D de Lock-On sobre nave inimiga travada ([R])
            _lockBoxRoot = new VisualElement { name = "SpaceTargetLockReticleBox" };
            _lockBoxRoot.pickingMode = PickingMode.Ignore;
            _lockBoxRoot.style.position = Position.Absolute;
            _lockBoxRoot.style.width = 112;
            _lockBoxRoot.style.height = 112;
            _lockBoxRoot.style.overflow = Overflow.Visible;
            _lockBoxRoot.style.display = DisplayStyle.None;
            _tacticalLayer.Add(_lockBoxRoot);

            _lockReticleImg = new Image
            {
                name = "SpaceTargetLockArt",
                image = LoadSpaceArt(CosmicLockHostileArtResource) ?? LoadSpaceArt(MothershipLoadoutSystem.LockReticleResourcePath),
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = Color.white
            };
            _lockReticleImg.pickingMode = PickingMode.Ignore;
            _lockReticleImg.style.width = 112;
            _lockReticleImg.style.height = 112;
            _lockReticleImg.style.display = DisplayStyle.Flex;
            _lockBoxRoot.Add(_lockReticleImg);

            _lockRoleBadge = new Label("[ALVO]");
            _lockRoleBadge.pickingMode = PickingMode.Ignore;
            _lockRoleBadge.style.position = Position.Absolute;
            _lockRoleBadge.style.top = -20;
            _lockRoleBadge.style.left = -44;
            _lockRoleBadge.style.width = 200;
            _lockRoleBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
            _lockRoleBadge.style.fontSize = 10;
            _lockRoleBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lockRoleBadge.style.color = new Color(1.00f, 0.62f, 0.52f);
            _lockRoleBadge.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 3f, color = new Color(0, 0, 0, 0.95f) };
            _lockBoxRoot.Add(_lockRoleBadge);

            _lockMetaStack = new VisualElement();
            _lockMetaStack.pickingMode = PickingMode.Ignore;
            _lockMetaStack.style.position = Position.Absolute;
            _lockMetaStack.style.top = 114;
            _lockMetaStack.style.left = -86;
            _lockMetaStack.style.width = 284;
            _lockMetaStack.style.alignItems = Align.Center;
            _lockBoxRoot.Add(_lockMetaStack);

            _lockNameDistLbl = new Label("INTERCEPTOR · 120 m");
            _lockNameDistLbl.pickingMode = PickingMode.Ignore;
            _lockNameDistLbl.style.width = 268;
            _lockNameDistLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _lockNameDistLbl.style.overflow = Overflow.Hidden;
            _lockNameDistLbl.style.textOverflow = TextOverflow.Ellipsis;
            _lockNameDistLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _lockNameDistLbl.style.fontSize = 10;
            _lockNameDistLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lockNameDistLbl.style.color = Color.white;
            _lockNameDistLbl.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.80f);
            _lockNameDistLbl.style.paddingLeft = 6; _lockNameDistLbl.style.paddingRight = 6;
            _lockNameDistLbl.style.paddingTop = 1; _lockNameDistLbl.style.paddingBottom = 1;
            _lockNameDistLbl.style.borderTopLeftRadius = 4; _lockNameDistLbl.style.borderTopRightRadius = 4;
            _lockNameDistLbl.style.borderBottomLeftRadius = 4; _lockNameDistLbl.style.borderBottomRightRadius = 4;
            _lockNameDistLbl.style.marginBottom = 3;
            _lockMetaStack.Add(_lockNameDistLbl);

            _lockShieldBg = new VisualElement();
            _lockShieldBg.pickingMode = PickingMode.Ignore;
            _lockShieldBg.style.width = 148;
            _lockShieldBg.style.height = 4;
            _lockShieldBg.style.marginBottom = 2;
            _lockShieldBg.style.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 0.92f);
            _lockShieldBg.style.borderTopLeftRadius = 2; _lockShieldBg.style.borderTopRightRadius = 2;
            _lockShieldBg.style.borderBottomLeftRadius = 2; _lockShieldBg.style.borderBottomRightRadius = 2;
            _lockShieldBg.style.overflow = Overflow.Hidden;
            _lockMetaStack.Add(_lockShieldBg);

            _lockShieldFill = new VisualElement();
            _lockShieldFill.pickingMode = PickingMode.Ignore;
            _lockShieldFill.style.height = 4;
            _lockShieldFill.style.width = Length.Percent(100);
            _lockShieldFill.style.backgroundColor = new Color(0.24f, 0.86f, 1.00f);
            _lockShieldBg.Add(_lockShieldFill);

            var lockHpBg = new VisualElement();
            lockHpBg.pickingMode = PickingMode.Ignore;
            lockHpBg.style.width = 148;
            lockHpBg.style.height = 5;
            lockHpBg.style.backgroundColor = new Color(0.18f, 0.04f, 0.06f, 0.92f);
            lockHpBg.style.borderTopLeftRadius = 2; lockHpBg.style.borderTopRightRadius = 2;
            lockHpBg.style.borderBottomLeftRadius = 2; lockHpBg.style.borderBottomRightRadius = 2;
            lockHpBg.style.overflow = Overflow.Hidden;
            _lockMetaStack.Add(lockHpBg);

            _lockHpPlasmaBar = new AnunnakiPlasmaBarElement(
                new Color(0.96f, 0.22f, 0.28f),
                new Color(1.00f, 0.64f, 0.42f),
                segments: 0,
                slantPx: 2.5f);
            lockHpBg.Add(_lockHpPlasmaBar);

            BuildEnhancedTargetLockElements();

            // Retícula projetada de Travamento de Míssil [2] (Acquiring contraindo + anel Painter2D / Locked pulsante sobre o alvo)
            _missileAcquiringTex = LoadSpaceArt(MissileLockAcquiringArtResource);
            _missileConfirmedTex = LoadSpaceArt(MissileLockConfirmedArtResource);

            _missileLockStageRoot = new VisualElement { name = "SpaceMissileLockStageRoot" };
            _missileLockStageRoot.pickingMode = PickingMode.Ignore;
            _missileLockStageRoot.AddToClassList("missile-lock-stage-root");
            _missileLockStageRoot.style.display = DisplayStyle.None;
            _tacticalLayer.Add(_missileLockStageRoot);

            _missileLockReticleImg = new Image
            {
                name = "SpaceMissileLockReticleArt",
                image = _missileAcquiringTex,
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = Color.white
            };
            _missileLockReticleImg.pickingMode = PickingMode.Ignore;
            _missileLockReticleImg.AddToClassList("missile-lock-reticle-img");
            _missileLockStageRoot.Add(_missileLockReticleImg);

            _missileLockRingCanvas = new MissileLockRingElement();
            _missileLockRingCanvas.style.display = DisplayStyle.None;
            _missileLockStageRoot.Add(_missileLockRingCanvas);

            _missileLockBadgeLbl = new Label(LocalizationCatalog.T("TRAVANDO 0%", "LOCKING 0%"))
            {
                name = "SpaceMissileLockBadge",
                pickingMode = PickingMode.Ignore
            };
            _missileLockBadgeLbl.AddToClassList("missile-lock-badge");
            _missileLockBadgeLbl.AddToClassList("missile-lock-badge--acquiring");
            _missileLockStageRoot.Add(_missileLockBadgeLbl);

            _missileLockHoldTrack = new VisualElement { name = "SpaceMissileLockHoldBar" };
            _missileLockHoldTrack.pickingMode = PickingMode.Ignore;
            _missileLockHoldTrack.AddToClassList("missile-lock-hold-bar");
            _missileLockHoldTrack.style.display = DisplayStyle.None;
            _missileLockStageRoot.Add(_missileLockHoldTrack);

            _missileLockHoldFill = new VisualElement { name = "SpaceMissileLockHoldFill" };
            _missileLockHoldFill.pickingMode = PickingMode.Ignore;
            _missileLockHoldFill.AddToClassList("missile-lock-hold-fill");
            _missileLockHoldTrack.Add(_missileLockHoldFill);

            // Lead Pip balístico preditivo em PNG transparente real (substitui o antigo círculo CSS)
            _leadPipTex = LoadSpaceArt(MissileLeadPipArtResource);
            _leadPip = new VisualElement { name = "SpaceBallisticLeadPip" };
            _leadPip.pickingMode = PickingMode.Ignore;
            _leadPip.style.position = Position.Absolute;
            _leadPip.style.width = 24;
            _leadPip.style.height = 24;
            _leadPip.style.alignItems = Align.Center;
            _leadPip.style.justifyContent = Justify.Center;
            _leadPip.style.display = DisplayStyle.None;
            _tacticalLayer.Add(_leadPip);

            _leadPipImg = new Image
            {
                name = "SpaceBallisticLeadPipArt",
                image = _leadPipTex,
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = Color.white
            };
            _leadPipImg.pickingMode = PickingMode.Ignore;
            _leadPipImg.style.width = 24;
            _leadPipImg.style.height = 24;
            _leadPip.Add(_leadPipImg);

            // Pool de 14 Labels flutuantes para números de dano / crítico / cura / recompensa
            for (int p = 0; p < 14; p++)
            {
                var pop = new Label();
                pop.pickingMode = PickingMode.Ignore;
                pop.style.position = Position.Absolute;
                pop.style.width = 180;
                pop.style.unityTextAlign = TextAnchor.MiddleCenter;
                pop.style.unityFontStyleAndWeight = FontStyle.Bold;
                pop.style.fontSize = 13;
                pop.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 4f, color = new Color(0, 0, 0, 0.95f) };
                pop.style.display = DisplayStyle.None;
                _tacticalLayer.Add(pop);
                _damagePopupPool.Add(pop);
            }

            // ==================== MODAL HARDCORE DE ABATE + BARRA DE XP EM PLASMA + POPUPS AGRUPADOS ====================
            _hardcoreKillHud = new SpaceHardcoreKillHudView(_container);

            // ==================== TOP-CENTER: BARRA DE BOSS ORBITAL (DREADNOUGHT CAPITÂNIA) ====================
            _bossTopWrap = new VisualElement();
            _bossTopWrap.pickingMode = PickingMode.Ignore;
            _bossTopWrap.style.position = Position.Absolute;
            _bossTopWrap.style.top = 14;
            _bossTopWrap.style.left = 0;
            _bossTopWrap.style.right = 0;
            _bossTopWrap.style.alignItems = Align.Center;
            _container.Add(_bossTopWrap);

            _bossBarCard = CreateGlassPanel();
            _bossBarCard.name = "SpaceOrbitalBossBar";
            _bossBarCard.pickingMode = PickingMode.Ignore;
            _bossBarCard.style.width = 470;
            _bossBarCard.style.paddingLeft = 14; _bossBarCard.style.paddingRight = 14;
            _bossBarCard.style.paddingTop = 8; _bossBarCard.style.paddingBottom = 9;
            Color bossRim = new Color(1.00f, 0.28f, 0.56f, 0.92f);
            _bossBarCard.style.borderTopColor = bossRim; _bossBarCard.style.borderBottomColor = bossRim;
            _bossBarCard.style.borderLeftColor = bossRim; _bossBarCard.style.borderRightColor = bossRim;
            _bossBarCard.style.display = DisplayStyle.None;
            _bossTopWrap.Add(_bossBarCard);

            var bossHdrRow = new VisualElement();
            bossHdrRow.pickingMode = PickingMode.Ignore;
            bossHdrRow.style.flexDirection = FlexDirection.Row;
            bossHdrRow.style.justifyContent = Justify.SpaceBetween;
            bossHdrRow.style.alignItems = Align.Center;
            bossHdrRow.style.marginBottom = 5;
            _bossBarCard.Add(bossHdrRow);

            _bossNameLbl = new Label(LocalizationCatalog.T("[DREADNOUGHT] CAPITÂNIA ORBITAL", "[DREADNOUGHT] ORBITAL FLAGSHIP"));
            _bossNameLbl.pickingMode = PickingMode.Ignore;
            _bossNameLbl.style.fontSize = 12;
            _bossNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bossNameLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _bossNameLbl.style.overflow = Overflow.Hidden;
            _bossNameLbl.style.textOverflow = TextOverflow.Ellipsis;
            _bossNameLbl.style.flexShrink = 1;
            _bossNameLbl.style.minWidth = 0;
            _bossNameLbl.style.marginRight = 8;
            _bossNameLbl.style.color = new Color(1.00f, 0.84f, 0.34f);
            bossHdrRow.Add(_bossNameLbl);

            _bossMetaLbl = new Label(LocalizationCatalog.T("ESCUDO 0/0 · CASCO 0/0", "SHIELD 0/0 · HULL 0/0"));
            _bossMetaLbl.pickingMode = PickingMode.Ignore;
            _bossMetaLbl.style.fontSize = 10;
            _bossMetaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bossMetaLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _bossMetaLbl.style.flexShrink = 0;
            _bossMetaLbl.style.color = new Color(0.86f, 0.94f, 1.00f);
            bossHdrRow.Add(_bossMetaLbl);

            var bossShieldBg = new VisualElement();
            bossShieldBg.pickingMode = PickingMode.Ignore;
            bossShieldBg.style.height = 6;
            bossShieldBg.style.marginBottom = 4;
            bossShieldBg.style.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 0.96f);
            bossShieldBg.style.borderTopLeftRadius = 3; bossShieldBg.style.borderTopRightRadius = 3;
            bossShieldBg.style.borderBottomLeftRadius = 3; bossShieldBg.style.borderBottomRightRadius = 3;
            bossShieldBg.style.overflow = Overflow.Hidden;
            _bossBarCard.Add(bossShieldBg);

            _bossShieldFill = new VisualElement();
            _bossShieldFill.pickingMode = PickingMode.Ignore;
            _bossShieldFill.style.height = 6;
            _bossShieldFill.style.width = Length.Percent(100);
            _bossShieldFill.style.backgroundColor = new Color(0.42f, 0.82f, 1.00f);
            bossShieldBg.Add(_bossShieldFill);

            var bossHpBg = new VisualElement();
            bossHpBg.pickingMode = PickingMode.Ignore;
            bossHpBg.style.height = 10;
            bossHpBg.style.backgroundColor = new Color(0.20f, 0.04f, 0.08f, 0.96f);
            bossHpBg.style.borderTopLeftRadius = 4; bossHpBg.style.borderTopRightRadius = 4;
            bossHpBg.style.borderBottomLeftRadius = 4; bossHpBg.style.borderBottomRightRadius = 4;
            bossHpBg.style.overflow = Overflow.Hidden;
            _bossBarCard.Add(bossHpBg);

            _bossHpFill = new VisualElement();
            _bossHpFill.pickingMode = PickingMode.Ignore;
            _bossHpFill.style.height = 10;
            _bossHpFill.style.width = Length.Percent(100);
            _bossHpFill.style.backgroundColor = new Color(1.00f, 0.26f, 0.36f);
            bossHpBg.Add(_bossHpFill);

            // ==================== TOP-LEFT: RESERVADO PARA A BARRA DE XP EM CRISTAL (SpaceHardcoreKillHudView) ====================
            // A antiga caixa de controles 6-DOF e o botão de Mira IA foram removidos a pedido do jogador;
            // o atalho de teclado [V] continua funcionando diretamente no SpaceFlightWorld3DController.
            _topLeftCluster = new VisualElement { name = "SpaceTopLeftCluster" };
            _topLeftCluster.pickingMode = PickingMode.Ignore;
            _topLeftCluster.style.display = DisplayStyle.None;
            _container.Add(_topLeftCluster);
            _aimAssistBtn = null;
            _lastAimAssistEnabled = false;

            // Badge de status INVULNERÁVEL (não-bloqueante) logo abaixo da barra de XP (.space-xp-dock y:8..111)
            // Mantido visível inclusive sob o SpaceFlightTutorialOverlay quando o HUD está ativo.
            _invulnBadge = new VisualElement { name = "SpaceInvulnerableBadge" };
            _invulnBadge.pickingMode = PickingMode.Ignore;
            _invulnBadge.style.position = Position.Absolute;
            _invulnBadge.style.left = 16f;
            _invulnBadge.style.top = 140f;
            _invulnBadge.style.flexDirection = FlexDirection.Row;
            _invulnBadge.style.alignItems = Align.Center;
            _invulnBadge.style.justifyContent = Justify.Center;
            _invulnBadge.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.94f);
            SetBorder(_invulnBadge, 1.3f, new Color(0.96f, 0.80f, 0.34f, 0.82f));
            SetRadius(_invulnBadge, 10f);
            _invulnBadge.style.paddingTop = 5f;
            _invulnBadge.style.paddingRight = 12f;
            _invulnBadge.style.paddingBottom = 5f;
            _invulnBadge.style.paddingLeft = 8f;
            _invulnBadge.style.display = DisplayStyle.None;

            var invulnIcon = CosmicUi.CreateInlineImageIcon(
                "Textures/UI/SpaceCombat/Icons/icon_orbit_posture_protect",
                20f,
                "SpaceInvulnerableIcon");
            if (invulnIcon != null)
            {
                invulnIcon.pickingMode = PickingMode.Ignore;
                invulnIcon.style.marginRight = 6f;
                _invulnBadge.Add(invulnIcon);
            }

            var initLang = GameSettingsManager.CurrentLanguage;
            bool initFromTutorial = InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.Tutorial)
                || InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.IntroDialogue);
            bool initFromVideo = InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.VideoCutscene);
            _invulnLabel = new Label(LocalizationCatalog.GetInvulnerableBadgeLabel(initLang))
            {
                name = "SpaceInvulnerableLabel",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _invulnLabel.style.fontSize = 11.5f;
            _invulnLabel.style.letterSpacing = 1.2f;
            _invulnLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _invulnLabel.style.color = new Color(0.98f, 0.86f, 0.48f);
            _invulnLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _invulnLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _invulnLabel.style.marginTop = 0f;
            _invulnLabel.style.marginBottom = 0f;
            _invulnLabel.style.marginLeft = 0f;
            _invulnLabel.style.marginRight = 0f;
            _invulnLabel.style.paddingTop = 0f;
            _invulnLabel.style.paddingBottom = 0f;
            _invulnLabel.style.paddingLeft = 0f;
            _invulnLabel.style.paddingRight = 0f;
            _invulnBadge.Add(_invulnLabel);
            _invulnBadge.tooltip = LocalizationCatalog.GetInvulnerableTooltip(initLang, initFromTutorial, initFromVideo);
            _container.Add(_invulnBadge);

            InvulnerabilityGuard.Changed -= HandleInvulnerabilityChanged;
            InvulnerabilityGuard.Changed += HandleInvulnerabilityChanged;
            GameSettingsManager.OnSettingsChanged -= HandleInvulnSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleInvulnSettingsChanged;
            RefreshInvulnerableBadge();

            // ==================== RIGHT: ATLAS ESTELAR COMPACTO (MOLDURA DOURADA/OBSIDIANA) ====================
            _radarCard = CreateGlassPanel();
            _radarCard.name = "SpaceRadarCard";
            _radarCard.style.position = Position.Absolute;
            _radarCard.style.top = 54;
            _radarCard.style.right = 16;
            _radarCard.style.width = 326;
            _radarCard.style.flexDirection = FlexDirection.Column;
            _radarCard.style.overflow = Overflow.Hidden;
            _radarCard.style.paddingLeft = 16;
            _radarCard.style.paddingRight = 16;
            _radarCard.style.paddingTop = 16;
            _radarCard.style.paddingBottom = 16;
            var atlasFrameTex = LoadSpaceArt(CosmicAtlasFrameArtResource);
            if (atlasFrameTex != null)
            {
                _radarCard.style.backgroundColor = Color.clear;
                _radarCard.style.borderTopWidth = 0; _radarCard.style.borderBottomWidth = 0;
                _radarCard.style.borderLeftWidth = 0; _radarCard.style.borderRightWidth = 0;
                _radarCard.style.backgroundImage = new StyleBackground(atlasFrameTex);
                _radarCard.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            _container.Add(_radarCard);

            var mapHeader = new VisualElement();
            mapHeader.style.flexDirection = FlexDirection.Row;
            mapHeader.style.alignItems = Align.Center;
            mapHeader.style.minHeight = 26;
            mapHeader.style.paddingTop = 2;
            mapHeader.style.paddingBottom = 2;
            mapHeader.style.marginBottom = 6;
            mapHeader.style.flexShrink = 0;
            _radarCard.Add(mapHeader);

            _radarTitle = new Label("MAPA DO UNIVERSO");
            _radarTitle.pickingMode = PickingMode.Ignore;
            _radarTitle.style.fontSize = 10;
            _radarTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _radarTitle.style.color = new Color(0.32f, 0.92f, 1.00f);
            _radarTitle.style.flexGrow = 1;
            _radarTitle.style.flexShrink = 1;
            _radarTitle.style.minWidth = 0;
            _radarTitle.style.marginRight = 4;
            _radarTitle.style.whiteSpace = WhiteSpace.NoWrap;
            _radarTitle.style.overflow = Overflow.Hidden;
            _radarTitle.style.textOverflow = TextOverflow.Ellipsis;
            _radarTitle.style.unityTextAlign = TextAnchor.MiddleLeft;
            mapHeader.Add(_radarTitle);

            if (_starMapSun3DStage == null)
                _starMapSun3DStage = new SpaceStarMapSun3DStage();
            _compactMap = new SpaceUniverseStarMapView(() => _flightCtrl, () => _session, expanded: false, sharedSunStage: _starMapSun3DStage);
            _compactMap.Root.style.height = 266;
            _compactMap.Root.style.minHeight = 266;
            _compactMap.Root.style.flexGrow = 0;
            _compactMap.Root.style.flexShrink = 0;
            WireStarMapEvents(_compactMap);

            mapHeader.Add(CreateMapIconButton("-", LocalizationCatalog.T("Afastar", "Zoom out"), () => _compactMap.ZoomBy(1f / 1.35f)));
            mapHeader.Add(CreateMapIconButton("+", LocalizationCatalog.T("Aproximar", "Zoom in"), () => _compactMap.ZoomBy(1.35f)));
            mapHeader.Add(CreateMapIconButton(LocalizationCatalog.T("NAVE", "SHIP"), LocalizationCatalog.T("Centralizar na Nave-Mãe", "Center on mothership"), () => _compactMap.CenterOnShip()));
            mapHeader.Add(CreateMapIconButton("[M]", LocalizationCatalog.T("[M] Abrir mapa expandido", "[M] Open expanded map"), () => SetStarMapExpanded(true)));

            _radarCard.Add(_compactMap.Root);

            _mapInfoLabel = new Label();
            _mapInfoLabel.pickingMode = PickingMode.Ignore;
            _mapInfoLabel.enableRichText = true;
            _mapInfoLabel.style.fontSize = 10;
            _mapInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            _mapInfoLabel.style.overflow = Overflow.Hidden;
            _mapInfoLabel.style.maxHeight = 36;
            _mapInfoLabel.style.color = new Color(0.84f, 0.93f, 1.00f);
            _mapInfoLabel.style.marginTop = 6;
            _mapInfoLabel.style.flexShrink = 0;
            _radarCard.Add(_mapInfoLabel);

            _warpBtn = CreateHudButton("[TAB] DOBRA QUÂNTICA", new Color(0.74f, 0.52f, 0.10f, 0.96f));
            _warpBtn.name = "SpaceBtnWarp";
            _warpBtn.style.height = 38;
            _warpBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _warpBtn.style.overflow = Overflow.Hidden;
            _warpBtn.style.textOverflow = TextOverflow.Ellipsis;
            _warpBtn.style.paddingLeft = 18;
            _warpBtn.style.paddingRight = 18;
            var btnGoldTex = LoadSpaceArt(CosmicBtnGoldArtResource);
            if (btnGoldTex != null)
            {
                _warpBtn.style.backgroundColor = Color.clear;
                _warpBtn.style.borderTopWidth = 0; _warpBtn.style.borderBottomWidth = 0;
                _warpBtn.style.borderLeftWidth = 0; _warpBtn.style.borderRightWidth = 0;
                _warpBtn.style.backgroundImage = new StyleBackground(btnGoldTex);
                _warpBtn.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            _warpBtn.style.flexShrink = 0;
            _warpBtn.style.marginTop = 6;
            _warpBtn.clicked += () =>
            {
                _flightCtrl?.TriggerShipSkill(MothershipSkillId.QuantumWarp);
                RefreshNow();
            };
            _radarCard.Add(_warpBtn);

            // ==================== TOP-CENTER: INDICADOR DO PILOTO AUTOMÁTICO ====================
            _autopilotPill = new Label();
            _autopilotPill.name = "SpaceAutopilotPill";
            _autopilotPill.pickingMode = PickingMode.Ignore;
            _autopilotPill.enableRichText = true;
            _autopilotPill.style.position = Position.Absolute;
            _autopilotPill.style.top = 52;
            _autopilotPill.style.left = Length.Percent(50);
            _autopilotPill.style.translate = new Translate(Length.Percent(-50f), Length.Percent(0f));
            _autopilotPill.style.fontSize = 12;
            _autopilotPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            _autopilotPill.style.whiteSpace = WhiteSpace.NoWrap;
            _autopilotPill.style.minWidth = 220;
            _autopilotPill.style.maxWidth = 900;
            _autopilotPill.style.overflow = Overflow.Hidden;
            _autopilotPill.style.textOverflow = TextOverflow.Ellipsis;
            _autopilotPill.style.unityTextAlign = TextAnchor.MiddleCenter;
            _autopilotPill.style.color = new Color(1.00f, 0.90f, 0.56f);
            _autopilotPill.style.backgroundColor = new Color(0.10f, 0.07f, 0.01f, 0.88f);
            _autopilotPill.style.paddingLeft = 16; _autopilotPill.style.paddingRight = 16;
            _autopilotPill.style.paddingTop = 5; _autopilotPill.style.paddingBottom = 5;
            _autopilotPill.style.borderTopLeftRadius = 14; _autopilotPill.style.borderTopRightRadius = 14;
            _autopilotPill.style.borderBottomLeftRadius = 14; _autopilotPill.style.borderBottomRightRadius = 14;
            _autopilotPill.style.borderTopWidth = 1.4f; _autopilotPill.style.borderBottomWidth = 1.4f;
            _autopilotPill.style.borderLeftWidth = 1.4f; _autopilotPill.style.borderRightWidth = 1.4f;
            Color apRim = new Color(1.00f, 0.80f, 0.26f, 0.95f);
            _autopilotPill.style.borderTopColor = apRim; _autopilotPill.style.borderBottomColor = apRim;
            _autopilotPill.style.borderLeftColor = apRim; _autopilotPill.style.borderRightColor = apRim;
            _autopilotPill.style.display = DisplayStyle.None;
            _container.Add(_autopilotPill);

            BuildExpandedStarMap();

            // ==================== BOTTOM-LEFT: TELEMETRIA AAA EMOLDURADA & CONTROLE DE PROPULSÃO ([U]) ====================
            _propulsionControl = new SpacePropulsionControlView(_container, _container, () => _flightCtrl, RefreshNow, () => _session);
            _telCard = _propulsionControl.HudCard;

            // ==================== BOTTOM-CENTER: ÓRBITA + TOOLTIP 8 FASES + DOCK AAA ====================
            _centerWrap = new VisualElement();
            _centerWrap.pickingMode = PickingMode.Ignore;
            _centerWrap.style.position = Position.Absolute;
            _centerWrap.style.bottom = 2;
            _centerWrap.style.left = 0;
            _centerWrap.style.right = 0;
            _centerWrap.style.alignItems = Align.Center;
            _container.Add(_centerWrap);
            var centerWrap = _centerWrap;

            // ==================== TOP-CENTER: PILL HORIZONTAL DE ALERTA (ZERO COLISÃO COM PROPULSORES) ====================
            _warningPillWrap = new VisualElement { name = "SpaceWarningPillWrap" };
            _warningPillWrap.pickingMode = PickingMode.Ignore;
            _warningPillWrap.style.position = Position.Absolute;
            _warningPillWrap.style.top = 60;
            _warningPillWrap.style.left = 0;
            _warningPillWrap.style.right = 0;
            _warningPillWrap.style.alignItems = Align.Center;
            _container.Add(_warningPillWrap);

            _warningPill = new VisualElement { name = "SpaceWarningPill" };
            _warningPill.pickingMode = PickingMode.Ignore;
            _warningPill.style.flexDirection = FlexDirection.Row;
            _warningPill.style.alignItems = Align.Center;
            _warningPill.style.justifyContent = Justify.Center;
            _warningPill.style.alignSelf = Align.Center;
            _warningPill.style.flexShrink = 0;
            _warningPill.style.width = StyleKeyword.Auto;
            _warningPill.style.minWidth = 280;
            _warningPill.style.maxWidth = 1040;
            _warningPill.style.overflow = Overflow.Hidden;
            _warningPill.style.paddingLeft = 14;
            _warningPill.style.paddingRight = 14;
            _warningPill.style.paddingTop = 5;
            _warningPill.style.paddingBottom = 5;
            _warningPill.style.marginBottom = 6;
            _warningPill.style.backgroundColor = new Color(0.14f, 0.03f, 0.05f, 0.94f);
            SetBorder(_warningPill, 1.2f, new Color(1.00f, 0.56f, 0.24f, 0.78f));
            SetRadius(_warningPill, 10f);
            _warningPill.style.display = DisplayStyle.None;
            _warningPillWrap.Add(_warningPill);

            var warnIcon = CosmicUi.CreateInlineImageIcon(CosmicUi.IconUiWarningOverload, 16f, "SpaceWarningPillIcon");
            if (warnIcon != null)
            {
                warnIcon.pickingMode = PickingMode.Ignore;
                warnIcon.style.marginRight = 8;
                warnIcon.style.flexShrink = 0;
                _warningPill.Add(warnIcon);
            }

            _warningPillLbl = new Label { name = "SpaceWarningPillLabel" };
            _warningPillLbl.pickingMode = PickingMode.Ignore;
            _warningPillLbl.style.fontSize = 11.5f;
            _warningPillLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _warningPillLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _warningPillLbl.style.flexShrink = 1;
            _warningPillLbl.style.minWidth = 120;
            _warningPillLbl.style.overflow = Overflow.Hidden;
            _warningPillLbl.style.textOverflow = TextOverflow.Ellipsis;
            _warningPillLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _warningPillLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = Color.black };
            _warningPill.Add(_warningPillLbl);

            // ==================== RIGHT RAIL: AVISO DE ÓRBITA / ENTRAR NO PLANETA ([F]) ====================
            // Alinhado à coluna direita abaixo do Atlas e da Rádio Cósmica (top: 584, right: 18),
            // deixando tanto o centro da tela quanto a asa de armas (top: 756) 100% livres.
            _dockCard = CreateGlassPanel();
            _dockCard.name = "SpaceOrbitDockCard";
            _dockCard.style.position = Position.Absolute;
            _dockCard.style.right = 18;
            _dockCard.style.top = 584;
            _dockCard.style.bottom = StyleKeyword.Auto;
            _dockCard.style.width = 320;
            _dockCard.style.paddingLeft = 14; _dockCard.style.paddingRight = 14;
            _dockCard.style.paddingTop = 10; _dockCard.style.paddingBottom = 10;
            _dockCard.style.alignItems = Align.Center;
            Color gold = new Color(1.00f, 0.80f, 0.26f, 0.96f);
            _dockCard.style.borderTopColor = gold; _dockCard.style.borderBottomColor = gold;
            _dockCard.style.borderLeftColor = gold; _dockCard.style.borderRightColor = gold;
            _dockCard.style.display = DisplayStyle.None;
            _container.Add(_dockCard);

            var dockHdrRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center, width = Length.Percent(100f) } };
            dockHdrRow.pickingMode = PickingMode.Ignore;
            var dockIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/SpaceCombat/Icons/icon_space_docking", 18f, "dock_card_png_icon");
            if (dockIcon != null) { dockIcon.style.marginRight = 6; dockHdrRow.Add(dockIcon); }
            _dockTitle = new Label(LocalizationCatalog.T("ÓRBITA PLANETÁRIA", "PLANETARY ORBIT"));
            _dockTitle.pickingMode = PickingMode.Ignore;
            _dockTitle.style.fontSize = 13;
            _dockTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dockTitle.style.whiteSpace = WhiteSpace.Normal;
            _dockTitle.style.flexShrink = 1;
            _dockTitle.style.minWidth = 0;
            _dockTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            _dockTitle.style.color = new Color(1.00f, 0.88f, 0.42f);
            dockHdrRow.Add(_dockTitle);
            _dockCard.Add(dockHdrRow);

            _dockSub = new Label();
            _dockSub.pickingMode = PickingMode.Ignore;
            _dockSub.style.fontSize = 11;
            _dockSub.style.marginTop = 3;
            _dockSub.style.alignSelf = Align.Stretch;
            _dockSub.style.whiteSpace = WhiteSpace.Normal;
            _dockSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            _dockSub.style.color = new Color(0.82f, 0.94f, 1.00f);
            _dockCard.Add(_dockSub);

            _dockLandBtn = CreateHudButton("[F] ENTRAR NO PLANETA", new Color(0.76f, 0.54f, 0.10f, 0.96f));
            _dockLandBtn.style.alignSelf = Align.Stretch;
            _dockLandBtn.style.height = 32;
            _dockLandBtn.style.marginTop = 7;
            _dockLandBtn.clicked += () => _flightCtrl?.TryRequestDockOrConquer();
            _dockCard.Add(_dockLandBtn);

            // Tooltip AAA de Hover das Habilidades (Arte 512x512 + Descrição + Todas as 8 Fases VFX/UI)
            _skillTooltipCard = CreateGlassPanel();
            _skillTooltipCard.name = "SpaceSkillHoverTooltip";
            _skillTooltipCard.pickingMode = PickingMode.Ignore;
            _skillTooltipCard.style.width = 580;
            _skillTooltipCard.style.paddingLeft = 12; _skillTooltipCard.style.paddingRight = 12;
            _skillTooltipCard.style.paddingTop = 10; _skillTooltipCard.style.paddingBottom = 10;
            _skillTooltipCard.style.marginBottom = 6;
            _skillTooltipCard.style.flexDirection = FlexDirection.Row;
            _skillTooltipCard.style.alignItems = Align.FlexStart;
            _skillTooltipCard.style.display = DisplayStyle.None;
            centerWrap.Add(_skillTooltipCard);

            _tooltipIconImg = new Image { scaleMode = ScaleMode.ScaleToFit };
            _tooltipIconImg.pickingMode = PickingMode.Ignore;
            _tooltipIconImg.style.width = 58;
            _tooltipIconImg.style.height = 61;
            _tooltipIconImg.style.flexShrink = 0;
            _tooltipIconImg.style.marginRight = 11;
            _tooltipIconImg.style.backgroundColor = Color.clear;
            _tooltipIconImg.style.borderTopLeftRadius = 0; _tooltipIconImg.style.borderTopRightRadius = 0;
            _tooltipIconImg.style.borderBottomLeftRadius = 0; _tooltipIconImg.style.borderBottomRightRadius = 0;
            _tooltipIconImg.style.borderTopWidth = 0; _tooltipIconImg.style.borderBottomWidth = 0;
            _tooltipIconImg.style.borderLeftWidth = 0; _tooltipIconImg.style.borderRightWidth = 0;
            _tooltipIconImg.style.borderTopColor = Color.clear; _tooltipIconImg.style.borderBottomColor = Color.clear;
            _tooltipIconImg.style.borderLeftColor = Color.clear; _tooltipIconImg.style.borderRightColor = Color.clear;
            _skillTooltipCard.Add(_tooltipIconImg);

            var tooltipBody = new VisualElement();
            tooltipBody.pickingMode = PickingMode.Ignore;
            tooltipBody.style.flexGrow = 1;
            tooltipBody.style.flexShrink = 1;
            tooltipBody.style.minWidth = 0;
            _skillTooltipCard.Add(tooltipBody);

            _tooltipTitleLbl = new Label();
            _tooltipTitleLbl.pickingMode = PickingMode.Ignore;
            _tooltipTitleLbl.style.fontSize = 12;
            _tooltipTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tooltipTitleLbl.style.whiteSpace = WhiteSpace.Normal;
            _tooltipTitleLbl.style.flexShrink = 1;
            _tooltipTitleLbl.style.minWidth = 0;
            _tooltipTitleLbl.style.color = new Color(1.00f, 0.88f, 0.40f);
            tooltipBody.Add(_tooltipTitleLbl);

            _tooltipMetaLbl = new Label();
            _tooltipMetaLbl.pickingMode = PickingMode.Ignore;
            _tooltipMetaLbl.style.fontSize = 10;
            _tooltipMetaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tooltipMetaLbl.style.whiteSpace = WhiteSpace.Normal;
            _tooltipMetaLbl.style.color = new Color(0.42f, 0.94f, 1.00f);
            _tooltipMetaLbl.style.marginTop = 1;
            tooltipBody.Add(_tooltipMetaLbl);

            _tooltipDescLbl = new Label();
            _tooltipDescLbl.pickingMode = PickingMode.Ignore;
            _tooltipDescLbl.style.fontSize = 10;
            _tooltipDescLbl.style.color = new Color(0.86f, 0.93f, 1.00f);
            _tooltipDescLbl.style.whiteSpace = WhiteSpace.Normal;
            _tooltipDescLbl.style.marginTop = 3;
            tooltipBody.Add(_tooltipDescLbl);

            _tooltipPhasesLbl = new Label();
            _tooltipPhasesLbl.pickingMode = PickingMode.Ignore;
            _tooltipPhasesLbl.style.fontSize = 9;
            _tooltipPhasesLbl.style.color = new Color(0.68f, 0.88f, 0.98f);
            _tooltipPhasesLbl.style.whiteSpace = WhiteSpace.Normal;
            _tooltipPhasesLbl.style.marginTop = 5;
            _tooltipPhasesLbl.style.paddingTop = 4;
            _tooltipPhasesLbl.style.borderTopWidth = 1f;
            _tooltipPhasesLbl.style.borderTopColor = new Color(0.24f, 0.66f, 0.88f, 0.38f);
            tooltipBody.Add(_tooltipPhasesLbl);

            // --- Controle Flutuante Contextual de Detonação Remota [H] ancorado à esquerda acima do painel de propulsão ---
            _mineRemoteDock = new VisualElement { name = "SpaceMineRemoteDock" };
            _mineRemoteDock.AddToClassList("mine-remote-dock");
            _mineRemoteDock.style.display = DisplayStyle.None;
            _container.Add(_mineRemoteDock);

            var minePipsRow = new VisualElement { name = "SpaceMinePipsRow" };
            minePipsRow.pickingMode = PickingMode.Ignore;
            minePipsRow.AddToClassList("mine-pips-row");
            _mineRemoteDock.Add(minePipsRow);

            for (int mp = 0; mp < _mineStatusPips.Length; mp++)
            {
                var pip = new VisualElement { name = $"SpaceMinePip_{mp}" };
                pip.pickingMode = PickingMode.Ignore;
                pip.AddToClassList("mine-pip");
                minePipsRow.Add(pip);
                _mineStatusPips[mp] = pip;
            }

            _mineRemoteStatusLbl = new Label(LocalizationCatalog.T(
                $"MINAS FLUTUANTES: 0/{SpaceFlightWorld3DController.MaxActiveCosmicMines}",
                $"FLOATING MINES: 0/{SpaceFlightWorld3DController.MaxActiveCosmicMines}"));
            _mineRemoteStatusLbl.pickingMode = PickingMode.Ignore;
            _mineRemoteStatusLbl.AddToClassList("mine-remote-status");
            _mineRemoteDock.Add(_mineRemoteStatusLbl);

            _mineRemoteDetonateBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _flightCtrl?.DetonateAllActiveMinesRemotely();
                RefreshNow();
            })
            {
                name = "SpaceBtnDetonateMinesRemote",
                text = LocalizationCatalog.T("[H] DETONAR (0)", "[H] DETONATE (0)"),
                focusable = false
            };
            UIInputBlocker.AllowFreeCursorModifierClicks(_mineRemoteDetonateBtn);
            _mineRemoteDetonateBtn.AddToClassList("mine-remote-btn");
            _mineRemoteDock.Add(_mineRemoteDetonateBtn);
            _wasMineRemoteDockVisible = false;

            // --- Dock Inferior Central (Tri-Barra Simétrica Ornamentada 780x191 com Máscara Física 3 Camadas) ---
            _combatDock = new VisualElement { name = "SpaceShipSkillsAndVitalsDock" };
            _combatDock.pickingMode = PickingMode.Ignore;
            _combatDock.style.width = 780;
            _combatDock.style.flexDirection = FlexDirection.Column;
            _combatDock.style.alignItems = Align.Center;
            _combatDock.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(100f));
            centerWrap.Add(_combatDock);

            // Moldura Real Tri-Barra com Cristal Azul (hud_cosmic_vitals_center.png 1584x388 -> 780x191 sem achatar!)
            var vitalsCradle = new VisualElement { name = "SpaceCosmicVitalsCradle" };
            vitalsCradle.pickingMode = PickingMode.Ignore;
            vitalsCradle.style.width = 780;
            vitalsCradle.style.height = 191;
            vitalsCradle.style.position = Position.Relative;
            var vitalsTex = LoadSpaceArt(CosmicVitalsCenterArtResource);
            if (vitalsTex != null)
            {
                vitalsCradle.style.backgroundImage = new StyleBackground(vitalsTex);
                vitalsCradle.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            _combatDock.Add(vitalsCradle);

            // 3 Canais Cristalinos rotacionados e mascarados exatamente sob as cavidades de hud_cosmic_vitals_center_overlay.png:
            // Layer 1: slots + sparkHolders (Overflow.Hidden) · Layer 2: overlay dourado opaco · Layer 3: pills de texto
            var centerSparkTex = LoadSpaceArt(CosmicFxSparkTipResource);
            var vitalLabelAnchors = new List<VisualElement>(3);
            void MountCrystalVitalChannel(
                float cxPx, float cyPx, float slotW, float slotH, float angleDeg,
                string barTexRes, string fxTexRes, Color fillCol, Color accentCol,
                out AnunnakiPlasmaBarElement plasmaOut, out VisualElement crystalFillOut,
                out Image lightningImgOut, out Image sparkTipOut, out Label lblOut)
            {
                float slotLeft = cxPx - slotW * 0.5f;
                float slotTop = cyPx - slotH * 0.5f;

                var slot = new VisualElement();
                slot.pickingMode = PickingMode.Ignore;
                slot.style.position = Position.Absolute;
                slot.style.left = slotLeft;
                slot.style.top = slotTop;
                slot.style.width = slotW;
                slot.style.height = slotH;
                slot.style.rotate = new Rotate(Angle.Degrees(angleDeg));
                slot.style.justifyContent = Justify.Center;
                slot.style.overflow = Overflow.Hidden;
                SetRadius(slot, 10f);
                vitalsCradle.Add(slot);

                plasmaOut = new AnunnakiPlasmaBarElement(fillCol, accentCol, segments: 0, slantPx: 3f);
                plasmaOut.style.opacity = 0.28f;
                SetRadius(plasmaOut, 9f);
                slot.Add(plasmaOut);

                crystalFillOut = new VisualElement();
                crystalFillOut.pickingMode = PickingMode.Ignore;
                crystalFillOut.style.position = Position.Absolute;
                crystalFillOut.style.left = 0; crystalFillOut.style.top = 0; crystalFillOut.style.bottom = 0;
                crystalFillOut.style.width = Length.Percent(100);
                crystalFillOut.style.overflow = Overflow.Hidden;
                SetRadius(crystalFillOut, 9f);
                var barTex = LoadSpaceArt(barTexRes);
                if (barTex != null)
                {
                    var barImg = new Image { image = barTex, scaleMode = ScaleMode.StretchToFill };
                    barImg.pickingMode = PickingMode.Ignore;
                    barImg.style.position = Position.Absolute;
                    barImg.style.left = 0; barImg.style.top = 0; barImg.style.bottom = 0;
                    barImg.style.width = slotW;
                    crystalFillOut.Add(barImg);
                }
                else
                {
                    crystalFillOut.style.backgroundColor = fillCol;
                }
                lightningImgOut = new Image { image = LoadSpaceArt(fxTexRes), scaleMode = ScaleMode.StretchToFill };
                lightningImgOut.pickingMode = PickingMode.Ignore;
                lightningImgOut.style.position = Position.Absolute;
                lightningImgOut.style.left = -12; lightningImgOut.style.top = 0; lightningImgOut.style.bottom = 0;
                lightningImgOut.style.width = slotW + 24f;
                lightningImgOut.style.opacity = 0.72f;
                crystalFillOut.Add(lightningImgOut);

                slot.Add(crystalFillOut);

                // SparkTip em sibling mascarado com mesmo transform/bounds para manter Overflow.Hidden intacto no slot
                var sparkHolder = new VisualElement();
                sparkHolder.pickingMode = PickingMode.Ignore;
                sparkHolder.style.position = Position.Absolute;
                sparkHolder.style.left = slotLeft;
                sparkHolder.style.top = slotTop;
                sparkHolder.style.width = slotW;
                sparkHolder.style.height = slotH;
                sparkHolder.style.rotate = new Rotate(Angle.Degrees(angleDeg));
                sparkHolder.style.overflow = Overflow.Hidden;
                SetRadius(sparkHolder, 10f);
                vitalsCradle.Add(sparkHolder);

                sparkTipOut = new Image { image = centerSparkTex, scaleMode = ScaleMode.ScaleToFit };
                sparkTipOut.pickingMode = PickingMode.Ignore;
                sparkTipOut.style.position = Position.Absolute;
                sparkTipOut.style.width = 24; sparkTipOut.style.height = 24;
                sparkTipOut.style.marginLeft = -12; sparkTipOut.style.top = (slotH - 24f) * 0.5f;
                sparkTipOut.style.left = Length.Percent(100);
                sparkTipOut.style.opacity = 0.80f;
                sparkHolder.Add(sparkTipOut);

                // Layer 3: pill escuro de alto contraste montado ACIMA da máscara dourada
                var lblAnchor = new VisualElement();
                lblAnchor.pickingMode = PickingMode.Ignore;
                lblAnchor.style.position = Position.Absolute;
                lblAnchor.style.left = slotLeft;
                lblAnchor.style.top = slotTop;
                lblAnchor.style.width = slotW;
                lblAnchor.style.height = slotH;
                lblAnchor.style.rotate = new Rotate(Angle.Degrees(angleDeg));
                lblAnchor.style.alignItems = Align.Center;
                lblAnchor.style.overflow = Overflow.Visible;

                lblOut = new Label();
                lblOut.pickingMode = PickingMode.Ignore;
                lblOut.style.position = Position.Absolute;
                lblOut.style.left = Length.Percent(50f);
                lblOut.style.translate = new Translate(Length.Percent(-50f), 0f);
                lblOut.style.top = -26;
                lblOut.style.height = 18;
                lblOut.style.paddingLeft = 9;
                lblOut.style.paddingRight = 9;
                lblOut.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.90f);
                SetBorder(lblOut, 1f, new Color(fillCol.r, fillCol.g, fillCol.b, 0.82f));
                SetRadius(lblOut, 9f);
                lblOut.style.fontSize = 10f;
                lblOut.style.unityFontStyleAndWeight = FontStyle.Bold;
                lblOut.style.color = Color.white;
                lblOut.style.whiteSpace = WhiteSpace.NoWrap;
                lblOut.style.maxWidth = slotW + 24f;
                lblOut.style.overflow = Overflow.Hidden;
                lblOut.style.textOverflow = TextOverflow.Ellipsis;
                lblOut.style.unityTextAlign = TextAnchor.MiddleCenter;
                lblOut.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = Color.black };
                lblAnchor.Add(lblOut);
                vitalLabelAnchors.Add(lblAnchor);
            }

            MountCrystalVitalChannel(135.0f, 50.5f, 207.4f, 34.0f, 12.26f, CosmicBarEmeraldArtResource, CosmicFxLightningEmeraldResource,
                new Color(0.14f, 0.84f, 0.50f), new Color(0.58f, 1.00f, 0.78f),
                out _hullPlasmaBar, out _hullCrystalFill, out _hullLightningImg, out _hullSparkTip, out _hullLbl);

            MountCrystalVitalChannel(390.2f, 86.4f, 218.6f, 33.5f, 0.12f, CosmicBarCyanArtResource, CosmicFxLightningCyanResource,
                new Color(0.16f, 0.78f, 1.00f), new Color(0.66f, 0.98f, 1.00f),
                out _shieldPlasmaBar, out _shieldCrystalFill, out _shieldLightningImg, out _shieldSparkTip, out _shieldLbl);

            MountCrystalVitalChannel(645.1f, 50.5f, 207.8f, 34.1f, -12.30f, CosmicBarEnergyArtResource, CosmicFxLightningEnergyResource,
                new Color(0.72f, 0.34f, 0.96f), new Color(1.00f, 0.82f, 0.38f),
                out _energyPlasmaBar, out _energyCrystalFill, out _energyLightningImg, out _energySparkTip, out _energyLbl);

            // Layer 2: Máscara física frontal dourada/chanfrada (1584x388) sobre as 3 barras
            var vitalsOverlayTex = LoadSpaceArt(CosmicVitalsCenterOverlayArtResource);
            if (vitalsOverlayTex != null)
            {
                var vitalsOverlay = new VisualElement { name = "SpaceCosmicVitalsOverlayMask" };
                vitalsOverlay.pickingMode = PickingMode.Ignore;
                vitalsOverlay.style.position = Position.Absolute;
                vitalsOverlay.style.left = 0; vitalsOverlay.style.right = 0;
                vitalsOverlay.style.top = 0; vitalsOverlay.style.bottom = 0;
                vitalsOverlay.style.backgroundImage = new StyleBackground(vitalsOverlayTex);
                vitalsOverlay.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                vitalsCradle.Add(vitalsOverlay);
            }

            for (int vi = 0; vi < vitalLabelAnchors.Count; vi++)
                vitalsCradle.Add(vitalLabelAnchors[vi]);

            // ==================== LEFT TACTICAL DOCK: ATRIBUTOS + ORDENS DE FROTA + SUPREMACIA ORBITAL ====================
            // Reposicionado à esquerda acima da asa de propulsão (bottom: 264, height: 136 -> top: 400) e abaixo de .mine-remote-dock (bottom: 400).
            _leftTacticalDock = new VisualElement { name = "SpaceLeftTacticalDock" };
            _leftTacticalDock.style.position = Position.Absolute;
            _leftTacticalDock.style.left = 14;
            _leftTacticalDock.style.bottom = 264;
            _leftTacticalDock.style.width = 428;
            _leftTacticalDock.style.height = LeftTacticalDockHeightPx;
            _leftTacticalDock.style.flexDirection = FlexDirection.Column;
            _leftTacticalDock.style.justifyContent = Justify.SpaceBetween;
            _leftTacticalDock.style.paddingLeft = 30;
            _leftTacticalDock.style.paddingRight = 30;
            _leftTacticalDock.style.paddingTop = 18;
            _leftTacticalDock.style.paddingBottom = 18;
            _leftTacticalDock.style.overflow = Overflow.Hidden;
            _leftTacticalDock.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(100f));
            _leftTacticalDock.style.transitionProperty = new List<StylePropertyName>
            {
                new StylePropertyName("bottom"),
                new StylePropertyName("scale")
            };
            _leftTacticalDock.style.transitionDuration = new List<TimeValue>
            {
                new TimeValue(0.22f, TimeUnit.Second),
                new TimeValue(0.18f, TimeUnit.Second)
            };
            _leftTacticalDock.style.transitionTimingFunction = new List<EasingFunction>
            {
                new EasingFunction(EasingMode.EaseOut),
                new EasingFunction(EasingMode.EaseOut)
            };
            var leftTacTex = LoadSpaceArt(CosmicLeftTacticalPanelArtResource);
            if (leftTacTex != null)
            {
                _leftTacticalDock.style.backgroundColor = Color.clear;
                _leftTacticalDock.style.backgroundImage = new StyleBackground(leftTacTex);
                _leftTacticalDock.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            else
            {
                _leftTacticalDock.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.90f);
                SetBorder(_leftTacticalDock, 1.2f, new Color(0.86f, 0.70f, 0.32f, 0.56f));
                SetRadius(_leftTacticalDock, 10f);
            }
            _container.Add(_leftTacticalDock);
            _lastLeftTacticalChatOpen = false;
            _lastLeftTacticalBottom = 264f;

            _statsStripLbl = new Label("ATQ 28  ·  DEF 14  ·  VEL 85 m/s");
            _statsStripLbl.pickingMode = PickingMode.Ignore;
            _statsStripLbl.style.fontSize = 10.5f;
            _statsStripLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _statsStripLbl.style.color = new Color(0.98f, 0.92f, 0.74f);
            _statsStripLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _statsStripLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _statsStripLbl.style.overflow = Overflow.Hidden;
            _statsStripLbl.style.textOverflow = TextOverflow.Ellipsis;
            _statsStripLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = Color.black };
            _leftTacticalDock.Add(_statsStripLbl);

            var fleetRow = new VisualElement { name = "SpaceFleetSupremacyStrip" };
            fleetRow.style.flexDirection = FlexDirection.Row;
            fleetRow.style.alignItems = Align.Center;
            _leftTacticalDock.Add(fleetRow);

            SpaceFleetTacticalOrder[] orderEnums =
            {
                SpaceFleetTacticalOrder.FocusTarget_F1,
                SpaceFleetTacticalOrder.EscortDome_F2,
                SpaceFleetTacticalOrder.FreeBreakOrbit_F3
            };
            string[] orderLabels =
            {
                LocalizationCatalog.T("[F1] FOGO", "[F1] FOCUS"),
                LocalizationCatalog.T("[F2] ESCOLTA", "[F2] ESCORT"),
                LocalizationCatalog.T("[F3] ATAQUE", "[F3] ATTACK")
            };
            for (int f = 0; f < 3; f++)
            {
                var capturedOrder = orderEnums[f];
                var fb = CreateHudButton(orderLabels[f], new Color(0.055f, 0.055f, 0.062f, 0.92f));
                fb.name = "SpaceFleetOrderBtn_" + capturedOrder;
                fb.style.flexGrow = 1;
                fb.style.flexBasis = 0;
                fb.style.height = 25;
                fb.style.fontSize = 9.5f;
                fb.style.paddingLeft = 4;
                fb.style.paddingRight = 4;
                fb.style.marginRight = f < 2 ? 4 : 0;
                fb.style.whiteSpace = WhiteSpace.NoWrap;
                fb.clicked += () =>
                {
                    UIInputBlocker.SwallowPointer();
                    _flightCtrl?.SetFleetTacticalOrder(capturedOrder);
                    RefreshNow();
                };
                fleetRow.Add(fb);
                _fleetOrderBtns[f] = fb;
            }

            var supWrap = new VisualElement { name = "SpaceOrbitalSupremacyWrap" };
            supWrap.pickingMode = PickingMode.Ignore;
            supWrap.style.height = 20;
            supWrap.style.backgroundColor = new Color(0f, 0f, 0f, 0.94f);
            SetBorder(supWrap, 1f, new Color(120f / 255f, 200f / 255f, 240f / 255f, 0.45f));
            SetRadius(supWrap, 9f);
            supWrap.style.overflow = Overflow.Hidden;
            supWrap.style.justifyContent = Justify.Center;
            _leftTacticalDock.Add(supWrap);

            _fleetSupremacyBar = new AnunnakiPlasmaBarElement(
                new Color(0.16f, 0.78f, 0.96f),
                new Color(0.72f, 0.98f, 1.00f),
                segments: 0,
                slantPx: 5f);
            _fleetSupremacyBar.SetTugOfWarMode(
                new Color(0.16f, 0.78f, 0.96f),
                new Color(0.84f, 0.98f, 1.00f),
                new Color(0.92f, 0.18f, 0.36f));
            supWrap.Add(_fleetSupremacyBar);

            _fleetSupremacyLbl = new Label();
            _fleetSupremacyLbl.pickingMode = PickingMode.Ignore;
            _fleetSupremacyLbl.style.fontSize = 9f;
            _fleetSupremacyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _fleetSupremacyLbl.style.color = Color.white;
            _fleetSupremacyLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _fleetSupremacyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _fleetSupremacyLbl.style.alignSelf = Align.Center;
            _fleetSupremacyLbl.style.backgroundColor = new Color(0f, 0f, 0f, 0.74f);
            _fleetSupremacyLbl.style.paddingLeft = 8;
            _fleetSupremacyLbl.style.paddingRight = 8;
            _fleetSupremacyLbl.style.paddingTop = 1;
            _fleetSupremacyLbl.style.paddingBottom = 1;
            SetRadius(_fleetSupremacyLbl, 6f);
            _fleetSupremacyLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = Color.black };
            supWrap.Add(_fleetSupremacyLbl);

            // ==================== BOTTOM-RIGHT: ASA REAL ORNAMENTADA (546x316) COM OS 7 ÍCONES OCTOGONAIS CRISTALINOS ====================
            _skillsRightDock = new VisualElement { name = "SpaceShipRightSkillsWing" };
            _skillsRightDock.pickingMode = PickingMode.Position;
            _skillsRightDock.style.position = Position.Absolute;
            _skillsRightDock.style.right = 12;
            _skillsRightDock.style.bottom = 8;
            _skillsRightDock.style.width = 546;
            _skillsRightDock.style.height = 316;
            _skillsRightDock.style.overflow = Overflow.Visible;
            _skillsRightDock.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(100f));
            var rightWingTex = LoadSpaceArt(CosmicWingRightArtResource);
            if (rightWingTex != null)
            {
                _skillsRightDock.style.backgroundImage = new StyleBackground(rightWingTex);
                _skillsRightDock.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            _container.Add(_skillsRightDock);

            var skillsBarRoot = new VisualElement { name = "SpaceShipSkillBar" };
            skillsBarRoot.pickingMode = PickingMode.Ignore;
            skillsBarRoot.style.position = Position.Absolute;
            skillsBarRoot.style.left = 0; skillsBarRoot.style.right = 0;
            skillsBarRoot.style.top = 0; skillsBarRoot.style.bottom = 0;
            _skillsRightDock.Add(skillsBarRoot);
            AttachDockCrystalLightVfx(_skillsRightDock);

            // Coordenadas exatas (cx%, cy%) centradas nos 7 encaixes octogonais em hud_cosmic_wing_right.png (1280x740 -> 546x316)
            Vector2[] socketCentersPct =
            {
                new Vector2(23.62f, 49.60f), // [1] LaserTwin
                new Vector2(38.51f, 39.19f), // [2] MissileSalvo
                new Vector2(52.97f, 29.66f), // [3] ForceFieldOvercharge
                new Vector2(75.91f, 36.16f), // [4] WarpSurge
                new Vector2(33.90f, 76.69f), // [5] RegenAiPulse
                new Vector2(48.85f, 66.81f), // [TAB] QuantumWarp
                new Vector2(63.21f, 54.42f)  // [7] CosmicMine
            };
            const float octW = 60f;
            const float octH = 62f;

            var allSkills = MothershipLoadoutSystem.GetAllSkills();
            for (int i = 0; i < allSkills.Count; i++)
            {
                var sk = allSkills[i];
                var capturedId = sk.Id;
                Vector2 sc = i < socketCentersPct.Length ? socketCentersPct[i] : new Vector2(50f, 50f);

                var slotAnchor = new VisualElement();
                slotAnchor.pickingMode = PickingMode.Ignore;
                slotAnchor.style.position = Position.Absolute;
                slotAnchor.style.left = Length.Percent(sc.x);
                slotAnchor.style.top = Length.Percent(sc.y);
                slotAnchor.style.width = octW;
                slotAnchor.style.height = octH;
                slotAnchor.style.marginLeft = -octW * 0.5f;
                slotAnchor.style.marginTop = -octH * 0.5f;
                slotAnchor.style.overflow = Overflow.Visible;
                skillsBarRoot.Add(slotAnchor);

                var btn = new Button(() =>
                {
                    if (capturedId == MothershipSkillId.MissileSalvo)
                    {
                        RefreshNow();
                        return;
                    }
                    UIInputBlocker.SwallowPointer();
                    if (capturedId == MothershipSkillId.LaserTwin)
                    {
                        if (_laserPointerHoldUsed || (_flightCtrl != null && _flightCtrl.IsDualLaserBeamActive))
                        {
                            _laserPointerHoldUsed = false;
                            RefreshNow();
                            return;
                        }
                    }
                    _flightCtrl?.TriggerShipSkill(capturedId);
                    RefreshNow();
                }) { name = "SpaceSkillBtn_" + sk.Id, focusable = false };
                UIInputBlocker.AllowFreeCursorModifierClicks(btn);
                NeutralizeDockButtonGlobalTransition(btn);
                btn.style.position = Position.Absolute;
                btn.style.left = 0; btn.style.top = 0;
                btn.style.width = octW;
                btn.style.height = octH;
                btn.style.marginTop = 0; btn.style.marginBottom = 0;
                btn.style.marginLeft = 0; btn.style.marginRight = 0;
                btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
                btn.style.paddingLeft = 0; btn.style.paddingRight = 0;
                btn.style.backgroundColor = Color.clear;
                btn.style.borderTopWidth = 0; btn.style.borderBottomWidth = 0;
                btn.style.borderLeftWidth = 0; btn.style.borderRightWidth = 0;
                btn.style.overflow = Overflow.Hidden;
                btn.style.borderTopLeftRadius = 16; btn.style.borderTopRightRadius = 16;
                btn.style.borderBottomLeftRadius = 16; btn.style.borderBottomRightRadius = 16;

                if (capturedId == MothershipSkillId.LaserTwin)
                {
                    btn.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (evt.button == 0)
                        {
                            UIInputBlocker.SwallowPointer();
                            _laserBtnPointerId = evt.pointerId;
                            _laserPointerHoldUsed = true;
                            btn.CapturePointer(evt.pointerId);
                            _flightCtrl?.SetHudContinuousLaserHold(true);
                        }
                    }, TrickleDown.TrickleDown);
                    btn.RegisterCallback<PointerUpEvent>(evt =>
                    {
                        if (_laserBtnPointerId == evt.pointerId && evt.button == 0)
                        {
                            if (btn.HasPointerCapture(evt.pointerId))
                                btn.ReleasePointer(evt.pointerId);
                            _laserBtnPointerId = -1;
                            _flightCtrl?.SetHudContinuousLaserHold(false);
                        }
                    }, TrickleDown.TrickleDown);
                    btn.RegisterCallback<PointerCancelEvent>(evt =>
                    {
                        if (btn.HasPointerCapture(evt.pointerId))
                            btn.ReleasePointer(evt.pointerId);
                        _laserBtnPointerId = -1;
                        _flightCtrl?.SetHudContinuousLaserHold(false);
                    }, TrickleDown.TrickleDown);
                    btn.RegisterCallback<PointerCaptureOutEvent>(evt =>
                    {
                        if (_laserBtnPointerId == evt.pointerId)
                        {
                            _laserBtnPointerId = -1;
                            _flightCtrl?.SetHudContinuousLaserHold(false);
                        }
                    });
                }
                else if (capturedId == MothershipSkillId.MissileSalvo)
                {
                    btn.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (evt.button == 0)
                        {
                            UIInputBlocker.SwallowPointer();
                            _missileBtnPointerId = evt.pointerId;
                            btn.CapturePointer(evt.pointerId);
                            _flightCtrl?.SetHudMissileHeld(true);
                        }
                    }, TrickleDown.TrickleDown);
                    btn.RegisterCallback<PointerUpEvent>(evt =>
                    {
                        if (_missileBtnPointerId == evt.pointerId && evt.button == 0)
                        {
                            if (btn.HasPointerCapture(evt.pointerId))
                                btn.ReleasePointer(evt.pointerId);
                            _missileBtnPointerId = -1;
                            _flightCtrl?.SetHudMissileHeld(false);
                        }
                    }, TrickleDown.TrickleDown);
                    btn.RegisterCallback<PointerCancelEvent>(evt =>
                    {
                        if (btn.HasPointerCapture(evt.pointerId))
                            btn.ReleasePointer(evt.pointerId);
                        _missileBtnPointerId = -1;
                        _flightCtrl?.SetHudMissileHeld(false);
                    }, TrickleDown.TrickleDown);
                    btn.RegisterCallback<PointerCaptureOutEvent>(evt =>
                    {
                        if (_missileBtnPointerId == evt.pointerId)
                        {
                            _missileBtnPointerId = -1;
                            _flightCtrl?.SetHudMissileHeld(false);
                        }
                    });
                }

                btn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _hoveredSkill = capturedId;
                    RefreshNow();
                });
                btn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (capturedId == MothershipSkillId.LaserTwin
                        && (_laserBtnPointerId < 0 || !btn.HasPointerCapture(_laserBtnPointerId)))
                    {
                        _laserBtnPointerId = -1;
                        _flightCtrl?.SetHudContinuousLaserHold(false);
                    }
                    else if (capturedId == MothershipSkillId.MissileSalvo
                        && (_missileBtnPointerId < 0 || !btn.HasPointerCapture(_missileBtnPointerId)))
                    {
                        _missileBtnPointerId = -1;
                        _flightCtrl?.SetHudMissileHeld(false);
                    }
                    if (_hoveredSkill == capturedId)
                    {
                        _hoveredSkill = null;
                        RefreshNow();
                    }
                });

                // Ícone Octogonal Cristalino Real (Folha #7) com 3 estados dinâmicos de cor (Ativo / Carregando / Sobrecarregado)
                var iconImg = new Image
                {
                    name = "SpaceSkillArt_" + sk.Id,
                    image = LoadSpaceArt(ResolveOctagonalSkillIconPath(sk.Id)) ?? LoadSpaceArt(sk.IconResourcePath),
                    scaleMode = ScaleMode.ScaleToFit
                };
                iconImg.pickingMode = PickingMode.Ignore;
                iconImg.style.position = Position.Absolute;
                iconImg.style.left = 0; iconImg.style.right = 0;
                iconImg.style.top = 0; iconImg.style.bottom = 0;
                btn.Add(iconImg);

                // 8 pips de fase / carga contidos dentro do chanfro reto superior do octógono
                var pipsRow = new VisualElement();
                pipsRow.pickingMode = PickingMode.Ignore;
                pipsRow.style.position = Position.Absolute;
                pipsRow.style.left = 10; pipsRow.style.right = 10;
                pipsRow.style.top = 8;
                pipsRow.style.flexDirection = FlexDirection.Row;
                pipsRow.style.height = 2.5f;
                btn.Add(pipsRow);

                var pips = new VisualElement[MothershipLoadoutSystem.PhasesPerSkill];
                for (int p = 0; p < pips.Length; p++)
                {
                    var pip = new VisualElement();
                    pip.pickingMode = PickingMode.Ignore;
                    pip.style.flexGrow = 1;
                    pip.style.height = 2.5f;
                    pip.style.marginRight = p < pips.Length - 1 ? 1 : 0;
                    pip.style.backgroundColor = new Color(0.20f, 0.34f, 0.50f, 0.35f);
                    pipsRow.Add(pip);
                    pips[p] = pip;
                }

                // Badge cápsula compacto de hotkey real no topo do octógono
                var keyLbl = new Label(sk.HotkeyLabel);
                keyLbl.pickingMode = PickingMode.Ignore;
                keyLbl.style.position = Position.Absolute;
                keyLbl.style.left = Length.Percent(50f);
                keyLbl.style.translate = new Translate(Length.Percent(-50f), 0f);
                keyLbl.style.marginLeft = 0;
                keyLbl.style.marginRight = 0;
                keyLbl.style.top = 11.5f;
                keyLbl.style.paddingLeft = 4;
                keyLbl.style.paddingRight = 4;
                keyLbl.style.paddingTop = 0;
                keyLbl.style.paddingBottom = 0;
                keyLbl.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.86f);
                SetRadius(keyLbl, 5f);
                keyLbl.style.fontSize = 8f;
                keyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                keyLbl.style.color = new Color(1.00f, 0.92f, 0.56f);
                keyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                keyLbl.style.whiteSpace = WhiteSpace.NoWrap;
                keyLbl.style.flexShrink = 0;
                keyLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.95f) };
                btn.Add(keyLbl);

                string initialCostTxt = sk.Id == MothershipSkillId.LaserTwin
                    ? "100%"
                    : (sk.Id == MothershipSkillId.MissileSalvo
                        ? $"100% · {SpaceWeaponChargeBank.MissileMaxConsecutiveShots}/{SpaceWeaponChargeBank.MissileMaxConsecutiveShots}"
                        : (sk.Id == MothershipSkillId.CosmicMine
                            ? $"100% · {SpaceWeaponChargeBank.MineMaxConsecutiveShots}/{SpaceWeaponChargeBank.MineMaxConsecutiveShots}"
                            : (sk.EnergyCost > 0.1f ? $"{sk.EnergyCost:0} EN" : LocalizationCatalog.T("LIVRE", "FREE"))));

                var costLbl = new Label(initialCostTxt);
                costLbl.pickingMode = PickingMode.Ignore;
                costLbl.style.position = Position.Absolute;
                costLbl.style.left = Length.Percent(50f);
                costLbl.style.translate = new Translate(Length.Percent(-50f), 0f);
                costLbl.style.marginLeft = 0;
                costLbl.style.marginRight = 0;
                costLbl.style.bottom = 9f;
                costLbl.style.maxWidth = 76;
                costLbl.style.paddingLeft = 2;
                costLbl.style.paddingRight = 2;
                costLbl.style.paddingTop = 0;
                costLbl.style.paddingBottom = 0;
                costLbl.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.88f);
                SetRadius(costLbl, 4f);
                costLbl.style.fontSize = 8f;
                costLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                costLbl.style.color = new Color(0.84f, 0.96f, 1.00f);
                costLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                costLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = new Color(0f, 0f, 0f, 0.95f) };
                costLbl.style.whiteSpace = WhiteSpace.NoWrap;
                costLbl.style.overflow = Overflow.Hidden;
                costLbl.style.textOverflow = TextOverflow.Ellipsis;

                // Trilha contida da barra de carga/buff na base do octógono (zero vazamento lateral!)
                var buffBarTrack = new VisualElement();
                buffBarTrack.pickingMode = PickingMode.Ignore;
                buffBarTrack.style.position = Position.Absolute;
                buffBarTrack.style.left = 10;
                buffBarTrack.style.right = 10;
                buffBarTrack.style.bottom = 5.5f;
                buffBarTrack.style.height = 3;
                buffBarTrack.style.backgroundColor = new Color(0f, 0f, 0f, 0.65f);
                buffBarTrack.style.overflow = Overflow.Hidden;
                SetRadius(buffBarTrack, 2f);
                btn.Add(buffBarTrack);

                var buffBarFill = new VisualElement();
                buffBarFill.pickingMode = PickingMode.Ignore;
                buffBarFill.style.position = Position.Absolute;
                buffBarFill.style.left = 0;
                buffBarFill.style.top = 0;
                buffBarFill.style.bottom = 0;
                buffBarFill.style.width = Length.Percent(SpaceWeaponChargeBank.IsChargeManagedWeapon(sk.Id) ? 100 : 0);
                buffBarFill.style.backgroundColor = GetSkillSignatureTone(sk.Id);
                buffBarTrack.Add(buffBarFill);

                // Cortina de cooldown / sobrecarga + contador centralizado
                var cdCurtain = new VisualElement();
                cdCurtain.pickingMode = PickingMode.Ignore;
                cdCurtain.style.position = Position.Absolute;
                cdCurtain.style.left = 4; cdCurtain.style.right = 4;
                cdCurtain.style.bottom = 4;
                cdCurtain.style.height = Length.Percent(0);
                cdCurtain.style.backgroundColor = new Color(0f, 0f, 0f, 0.72f);
                cdCurtain.style.borderBottomLeftRadius = 14; cdCurtain.style.borderBottomRightRadius = 14;
                cdCurtain.style.display = DisplayStyle.None;
                btn.Add(cdCurtain);

                var cdBigLbl = new Label();
                cdBigLbl.pickingMode = PickingMode.Ignore;
                cdBigLbl.style.position = Position.Absolute;
                cdBigLbl.style.left = 0; cdBigLbl.style.right = 0;
                cdBigLbl.style.top = 0; cdBigLbl.style.bottom = 0;
                cdBigLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                cdBigLbl.style.fontSize = 14;
                cdBigLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                cdBigLbl.style.color = Color.white;
                cdBigLbl.style.whiteSpace = WhiteSpace.NoWrap;
                cdBigLbl.style.overflow = Overflow.Hidden;
                cdBigLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 4f, color = Color.black };
                cdBigLbl.style.display = DisplayStyle.None;
                btn.Add(cdBigLbl);

                slotAnchor.Add(btn);

                var overloadVfx = AttachSlotOverloadVfx(slotAnchor, btn, sk.Id);
                cdBigLbl.BringToFront();
                // Montado no slotAnchor (Overflow.Visible) para que maxWidth=76 nunca seja recortado pelo btn 60x62
                slotAnchor.Add(costLbl);

                // Rótulo curto em cápsula escura dourada logo abaixo do octógono (zero sobreposição entre slots!)
                var nameLbl = new Label(LocalizationCatalog.T(sk.ShortTagPt, sk.ShortTagEn, GameSettingsManager.CurrentLanguage));
                nameLbl.pickingMode = PickingMode.Ignore;
                nameLbl.style.position = Position.Absolute;
                nameLbl.style.left = Length.Percent(50f);
                nameLbl.style.translate = new Translate(Length.Percent(-50f), 0f);
                nameLbl.style.marginLeft = 0;
                nameLbl.style.marginRight = 0;
                nameLbl.style.top = octH - 3;
                nameLbl.style.paddingLeft = 5;
                nameLbl.style.paddingRight = 5;
                nameLbl.style.paddingTop = 1;
                nameLbl.style.paddingBottom = 1;
                nameLbl.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
                SetBorder(nameLbl, 1f, new Color(0.84f, 0.68f, 0.34f, 0.45f));
                SetRadius(nameLbl, 5f);
                nameLbl.style.fontSize = 8f;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = new Color(0.98f, 0.94f, 0.82f);
                nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
                nameLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = Color.black };
                slotAnchor.Add(nameLbl);

                _skillWidgets.Add(new SkillSlotWidgets
                {
                    Id = sk.Id,
                    Btn = btn,
                    IconImg = iconImg,
                    CdCurtain = cdCurtain,
                    CdBigLbl = cdBigLbl,
                    BuffBarTrack = buffBarTrack,
                    BuffBarFill = buffBarFill,
                    PipsRow = pipsRow,
                    PhasePips = pips,
                    KeyLbl = keyLbl,
                    NameLbl = nameLbl,
                    CostOrCdLbl = costLbl,
                    OverloadVfx = overloadVfx
                });
            }

            _uniqueSkillUxOverlay = new SpaceShipSkillUxOverlay();
            _uniqueSkillUxOverlay.Mount(_container, _flightCtrl, _session, OpenCosmicStoryModal);
            _spaceMonsterSkillUxOverlay = new SpaceMonsterSkillUxOverlay();
            _spaceMonsterSkillUxOverlay.Mount(_container, _flightCtrl);
            var smRoot = _container.Q<VisualElement>("SpaceMonsterSkillUxRoot");
            if (smRoot != null && _tacticalLayer != null && smRoot.parent == _container && _tacticalLayer.parent == _container)
                smRoot.PlaceBehind(_tacticalLayer);
            _smDebuffScreenFx = new VisualElement { name = "SpaceMonsterDebuffScreenFx", pickingMode = PickingMode.Ignore };
            _smDebuffScreenFx.style.position = Position.Absolute;
            _smDebuffScreenFx.style.left = 0;
            _smDebuffScreenFx.style.right = 0;
            _smDebuffScreenFx.style.top = 0;
            _smDebuffScreenFx.style.bottom = 0;
            _smDebuffScreenFx.style.display = DisplayStyle.None;
            _container.Add(_smDebuffScreenFx);
            if (smRoot != null && smRoot.parent == _container)
                _smDebuffScreenFx.PlaceBehind(smRoot);
            else if (_tacticalLayer != null && _smDebuffScreenFx.parent == _container && _tacticalLayer.parent == _container)
                _smDebuffScreenFx.PlaceBehind(_tacticalLayer);
            _tutorialOverlay = new SpaceFlightTutorialOverlay(
                _container,
                onOpenSettings: () => _onOpenSettings?.Invoke(),
                onClosed: () => _flightCtrl?.NotifySpaceFlightTutorialClosed());
            BuildCosmicTacticalStripAndModals();
            BuildSpaceLootToastStrip();
            // Mantém o alarme RWR acima da camada tática, warning pill, radar e doca de habilidades
            _rwrFxRoot?.BringToFront();
            _propulsionControl?.ModalScrim?.BringToFront();
            _isBuilt = true;
        }

        private void BuildCosmicTacticalStripAndModals()
        {
            // 1. Faixa Tática dos Atos Cósmicos (topo-centro)
            _cosmicTacticalStrip = CreateGlassPanel();
            _cosmicTacticalStrip.name = "CosmicActTacticalStrip";
            _cosmicTacticalStrip.pickingMode = PickingMode.Ignore;
            _cosmicTacticalStrip.style.position = Position.Absolute;
            _cosmicTacticalStrip.style.top = 56;
            _cosmicTacticalStrip.style.left = Length.Percent(50);
            _cosmicTacticalStrip.style.translate = new Translate(Length.Percent(-50), 0);
            _cosmicTacticalStrip.style.minWidth = 360;
            _cosmicTacticalStrip.style.maxWidth = 680;
            _cosmicTacticalStrip.style.paddingLeft = 14; _cosmicTacticalStrip.style.paddingRight = 14;
            _cosmicTacticalStrip.style.paddingTop = 7; _cosmicTacticalStrip.style.paddingBottom = 7;
            _cosmicTacticalStrip.style.alignItems = Align.Center;
            Color stripRim = new Color(1.00f, 0.80f, 0.30f, 0.86f);
            SetBorder(_cosmicTacticalStrip, 1.3f, stripRim);
            _cosmicTacticalStrip.style.display = DisplayStyle.None;
            _container.Add(_cosmicTacticalStrip);

            _cosmicTacticalBadgeLbl = new Label("");
            _cosmicTacticalBadgeLbl.pickingMode = PickingMode.Ignore;
            _cosmicTacticalBadgeLbl.style.fontSize = 10;
            _cosmicTacticalBadgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cosmicTacticalBadgeLbl.style.color = new Color(1.00f, 0.88f, 0.40f);
            _cosmicTacticalBadgeLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _cosmicTacticalBadgeLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _cosmicTacticalBadgeLbl.style.flexShrink = 0;
            _cosmicTacticalBadgeLbl.style.maxWidth = 648;
            _cosmicTacticalBadgeLbl.style.overflow = Overflow.Hidden;
            _cosmicTacticalBadgeLbl.style.textOverflow = TextOverflow.Ellipsis;
            _cosmicTacticalStrip.Add(_cosmicTacticalBadgeLbl);

            _cosmicTacticalObjLbl = new Label("");
            _cosmicTacticalObjLbl.pickingMode = PickingMode.Ignore;
            _cosmicTacticalObjLbl.style.fontSize = 12;
            _cosmicTacticalObjLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cosmicTacticalObjLbl.style.color = new Color(0.90f, 0.96f, 1.00f);
            _cosmicTacticalObjLbl.style.whiteSpace = WhiteSpace.Normal;
            _cosmicTacticalObjLbl.style.width = Length.Percent(100f);
            _cosmicTacticalObjLbl.style.flexShrink = 0;
            _cosmicTacticalObjLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _cosmicTacticalStrip.Add(_cosmicTacticalObjLbl);

            _cosmicTacticalAlertLbl = new Label("");
            _cosmicTacticalAlertLbl.pickingMode = PickingMode.Ignore;
            _cosmicTacticalAlertLbl.style.fontSize = 11;
            _cosmicTacticalAlertLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cosmicTacticalAlertLbl.style.color = new Color(1.00f, 0.46f, 0.36f);
            _cosmicTacticalAlertLbl.style.whiteSpace = WhiteSpace.Normal;
            _cosmicTacticalAlertLbl.style.width = Length.Percent(100f);
            _cosmicTacticalAlertLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _cosmicTacticalAlertLbl.style.flexShrink = 0;
            _cosmicTacticalAlertLbl.style.marginTop = 2;
            _cosmicTacticalAlertLbl.style.display = DisplayStyle.None;
            _cosmicTacticalStrip.Add(_cosmicTacticalAlertLbl);

            // 2. Gaveta compacta de Contratos Espaciais ([J]) — abaixo do XP dock + badge de invulnerabilidade (y:8..160)
            _bountiesDrawer = CreateGlassPanel();
            _bountiesDrawer.name = "SpaceBountiesDrawer";
            _bountiesDrawer.style.position = Position.Absolute;
            _bountiesDrawer.style.top = 162;
            _bountiesDrawer.style.left = 18;
            _bountiesDrawer.style.width = 352;
            _bountiesDrawer.style.maxHeight = 472;
            _bountiesDrawer.style.paddingLeft = 18; _bountiesDrawer.style.paddingRight = 18;
            _bountiesDrawer.style.paddingTop = 16; _bountiesDrawer.style.paddingBottom = 16;
            _bountiesDrawer.style.overflow = Overflow.Hidden;
            SetBorder(_bountiesDrawer, 1.3f, new Color(0.28f, 0.94f, 0.80f, 0.84f));
            _bountiesDrawer.style.display = DisplayStyle.None;
            _container.Add(_bountiesDrawer);

            var bntHdr = new VisualElement();
            bntHdr.style.flexDirection = FlexDirection.Row;
            bntHdr.style.justifyContent = Justify.SpaceBetween;
            bntHdr.style.alignItems = Align.Center;
            bntHdr.style.marginBottom = 6;
            var bntTitleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var bntIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/SpaceCombat/Icons/icon_space_mission_bounty", 16f, "bnt_hdr_icon");
            if (bntIcon != null) { bntIcon.style.marginRight = 5; bntTitleRow.Add(bntIcon); }
            _bountiesTitleLbl = new Label(LocalizationCatalog.T("CONTRATOS ESPACIAIS [J]", "SPACE BOUNTIES [J]"));
            _bountiesTitleLbl.style.fontSize = 12;
            _bountiesTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bountiesTitleLbl.style.color = new Color(0.46f, 0.98f, 0.86f);
            bntTitleRow.Add(_bountiesTitleLbl);
            bntHdr.Add(bntTitleRow);
            var bntActions = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _bountiesRefreshBtn = CreateHudButton(LocalizationCatalog.T("ATUALIZAR", "REFRESH"), new Color(0.08f, 0.28f, 0.36f, 0.95f));
            _bountiesRefreshBtn.style.height = 22;
            _bountiesRefreshBtn.style.fontSize = 9;
            _bountiesRefreshBtn.style.marginRight = 4;
            _bountiesRefreshBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                _flightCtrl?.RefreshSpaceBounties(syncRemote: true);
                RefreshBountiesDrawer();
            };
            var closeBntBtn = CreateHudButton("", new Color(0.26f, 0.10f, 0.14f, 0.95f));
            closeBntBtn.style.height = 22;
            closeBntBtn.style.width = 24;
            closeBntBtn.style.paddingLeft = 2; closeBntBtn.style.paddingRight = 2;
            var closeBntIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/PlanetaryConquest/Icons/icon_pc_close", 13f, "bnt_close_icon");
            if (closeBntIcon != null) closeBntBtn.Add(closeBntIcon);
            else closeBntBtn.text = "X";
            closeBntBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                CloseBountiesDrawer();
            };
            bntActions.Add(_bountiesRefreshBtn);
            bntActions.Add(closeBntBtn);
            bntHdr.Add(bntActions);
            _bountiesDrawer.Add(bntHdr);

            _bountiesEventBannerLbl = new Label("");
            _bountiesEventBannerLbl.style.fontSize = 10;
            _bountiesEventBannerLbl.style.color = new Color(1.00f, 0.88f, 0.44f);
            _bountiesEventBannerLbl.style.whiteSpace = WhiteSpace.Normal;
            _bountiesEventBannerLbl.style.marginBottom = 6;
            _bountiesDrawer.Add(_bountiesEventBannerLbl);

            _bountiesListScroll = new ScrollView(ScrollViewMode.Vertical);
            _bountiesListScroll.style.flexGrow = 1;
            _bountiesListScroll.style.minHeight = 0;
            _bountiesListScroll.style.maxHeight = 360;
            _bountiesDrawer.Add(_bountiesListScroll);

            var bntFrameTex = LoadSpaceArt("Textures/UI/SpaceCombat/frame_space_bounties_drawer");
            if (bntFrameTex != null)
            {
                var bFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                bFrame.style.position = Position.Absolute;
                bFrame.style.left = 0; bFrame.style.right = 0; bFrame.style.top = 0; bFrame.style.bottom = 0;
                bFrame.style.backgroundImage = new StyleBackground(bntFrameTex);
                bFrame.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                bFrame.style.unitySliceLeft = 148; bFrame.style.unitySliceRight = 148;
                bFrame.style.unitySliceTop = 128; bFrame.style.unitySliceBottom = 128;
                bFrame.style.unitySliceScale = 0.12f;
                _bountiesDrawer.Insert(0, bFrame);
            }

            // 2b. Gaveta rápida de Troca de Nave no Espaço — abaixo do XP dock + badge de invulnerabilidade (y:8..160)
            _shipSwapDrawer = CreateGlassPanel();
            _shipSwapDrawer.name = "SpaceQuickShipSwapDrawer";
            _shipSwapDrawer.style.position = Position.Absolute;
            _shipSwapDrawer.style.top = 162;
            _shipSwapDrawer.style.left = 18;
            _shipSwapDrawer.style.width = 340;
            _shipSwapDrawer.style.maxHeight = 420;
            _shipSwapDrawer.style.paddingLeft = 18; _shipSwapDrawer.style.paddingRight = 18;
            _shipSwapDrawer.style.paddingTop = 16; _shipSwapDrawer.style.paddingBottom = 16;
            _shipSwapDrawer.style.overflow = Overflow.Hidden;
            SetBorder(_shipSwapDrawer, 1.3f, new Color(0.42f, 0.82f, 1.00f, 0.86f));
            _shipSwapDrawer.style.display = DisplayStyle.None;
            _container.Add(_shipSwapDrawer);

            var swHdr = new VisualElement();
            swHdr.style.flexDirection = FlexDirection.Row;
            swHdr.style.justifyContent = Justify.SpaceBetween;
            swHdr.style.alignItems = Align.Center;
            swHdr.style.marginBottom = 8;
            var swTitleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var swIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/SpaceCombat/Icons/icon_space_ship_swap", 16f, "sw_hdr_icon");
            if (swIcon != null) { swIcon.style.marginRight = 5; swTitleRow.Add(swIcon); }
            _shipSwapTitleLbl = new Label(LocalizationCatalog.T("TROCA RÁPIDA DE NAVE", "QUICK SHIP SWAP"));
            _shipSwapTitleLbl.style.fontSize = 12;
            _shipSwapTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _shipSwapTitleLbl.style.color = new Color(0.56f, 0.90f, 1.00f);
            swTitleRow.Add(_shipSwapTitleLbl);
            swHdr.Add(swTitleRow);
            var closeSwBtn = CreateHudButton("", new Color(0.26f, 0.10f, 0.14f, 0.95f));
            closeSwBtn.style.height = 22;
            closeSwBtn.style.width = 24;
            closeSwBtn.style.paddingLeft = 2; closeSwBtn.style.paddingRight = 2;
            var closeSwIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/PlanetaryConquest/Icons/icon_pc_close", 13f, "sw_close_icon");
            if (closeSwIcon != null) closeSwBtn.Add(closeSwIcon);
            else closeSwBtn.text = "X";
            closeSwBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                CloseShipSwapDrawer();
            };
            swHdr.Add(closeSwBtn);
            _shipSwapDrawer.Add(swHdr);

            _shipSwapListScroll = new ScrollView(ScrollViewMode.Vertical);
            _shipSwapListScroll.style.flexGrow = 1;
            _shipSwapListScroll.style.minHeight = 0;
            _shipSwapListScroll.style.maxHeight = 340;
            _shipSwapDrawer.Add(_shipSwapListScroll);

            if (bntFrameTex != null)
            {
                var swFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                swFrame.style.position = Position.Absolute;
                swFrame.style.left = 0; swFrame.style.right = 0; swFrame.style.top = 0; swFrame.style.bottom = 0;
                swFrame.style.backgroundImage = new StyleBackground(bntFrameTex);
                swFrame.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                swFrame.style.unitySliceLeft = 148; swFrame.style.unitySliceRight = 148;
                swFrame.style.unitySliceTop = 128; swFrame.style.unitySliceBottom = 128;
                swFrame.style.unitySliceScale = 0.12f;
                _shipSwapDrawer.Insert(0, swFrame);
            }

            // 3. Modal de Vitória / Derrota dos Atos Cósmicos II–X
            _cosmicActSummaryBackdrop = new VisualElement { name = "CosmicActSummaryBackdrop", pickingMode = PickingMode.Position };
            _cosmicActSummaryBackdrop.style.position = Position.Absolute;
            _cosmicActSummaryBackdrop.style.left = 0; _cosmicActSummaryBackdrop.style.right = 0;
            _cosmicActSummaryBackdrop.style.top = 0; _cosmicActSummaryBackdrop.style.bottom = 0;
            _cosmicActSummaryBackdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.82f);
            _cosmicActSummaryBackdrop.style.alignItems = Align.Center;
            _cosmicActSummaryBackdrop.style.justifyContent = Justify.Center;
            _cosmicActSummaryBackdrop.style.display = DisplayStyle.None;
            _container.Add(_cosmicActSummaryBackdrop);

            var card = CreateGlassPanel();
            card.style.width = 580;
            card.style.paddingLeft = 38; card.style.paddingRight = 38;
            card.style.paddingTop = 32; card.style.paddingBottom = 28;
            card.style.alignItems = Align.Center;
            card.style.overflow = Overflow.Hidden;
            SetBorder(card, 2f, new Color(1.00f, 0.80f, 0.30f, 0.94f));

            var resBgTex = LoadSpaceArt("Textures/UI/CosmicStory/bg_cosmic_story_result")
                           ?? LoadSpaceArt("Textures/UI/CosmicStory/bg_cosmic_story_campaign");
            if (resBgTex != null)
            {
                var rBg = new VisualElement { pickingMode = PickingMode.Ignore };
                rBg.style.position = Position.Absolute;
                rBg.style.left = 0; rBg.style.right = 0; rBg.style.top = 0; rBg.style.bottom = 0;
                rBg.style.backgroundImage = new StyleBackground(resBgTex);
                rBg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                rBg.style.opacity = 0.36f;
                card.Add(rBg);
            }

            var resFrameTex = LoadSpaceArt("Textures/UI/CosmicStory/frame_cosmic_story_modal");
            if (resFrameTex != null)
            {
                var rFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                rFrame.style.position = Position.Absolute;
                rFrame.style.left = 0; rFrame.style.right = 0; rFrame.style.top = 0; rFrame.style.bottom = 0;
                rFrame.style.backgroundImage = new StyleBackground(resFrameTex);
                rFrame.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                rFrame.style.unitySliceLeft = 286; rFrame.style.unitySliceRight = 286;
                rFrame.style.unitySliceTop = 240; rFrame.style.unitySliceBottom = 240;
                rFrame.style.unitySliceScale = 0.12f;
                card.Add(rFrame);
            }

            _cosmicActSummaryBackdrop.Add(card);

            _cosmicActSummaryTitleLbl = new Label("");
            _cosmicActSummaryTitleLbl.style.fontSize = 22;
            _cosmicActSummaryTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cosmicActSummaryTitleLbl.style.color = new Color(1.00f, 0.88f, 0.42f);
            _cosmicActSummaryTitleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(_cosmicActSummaryTitleLbl);

            _cosmicActSummarySubLbl = new Label("");
            _cosmicActSummarySubLbl.style.fontSize = 12;
            _cosmicActSummarySubLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cosmicActSummarySubLbl.style.color = new Color(0.42f, 0.94f, 1.00f);
            _cosmicActSummarySubLbl.style.marginTop = 4;
            _cosmicActSummarySubLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(_cosmicActSummarySubLbl);

            _cosmicActSummaryBodyLbl = new Label("");
            _cosmicActSummaryBodyLbl.style.fontSize = 12;
            _cosmicActSummaryBodyLbl.style.color = new Color(0.92f, 0.96f, 1.00f);
            _cosmicActSummaryBodyLbl.style.whiteSpace = WhiteSpace.Normal;
            _cosmicActSummaryBodyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _cosmicActSummaryBodyLbl.style.marginTop = 10;
            _cosmicActSummaryBodyLbl.style.marginBottom = 16;
            card.Add(_cosmicActSummaryBodyLbl);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            btnRow.style.flexWrap = Wrap.Wrap;
            card.Add(btnRow);

            _cosmicActSummaryFlyBtn = CreateHudButton(LocalizationCatalog.T("VOAR PARA PLANETA", "FLY TO PLANET"), new Color(0.56f, 0.36f, 0.08f, 0.98f));
            _cosmicActSummaryFlyBtn.name = "CosmicSummaryBtnFlyPlanet";
            _cosmicActSummaryFlyBtn.style.height = 38;
            _cosmicActSummaryFlyBtn.style.marginRight = 8;
            _cosmicActSummaryFlyBtn.style.marginBottom = 6;
            _cosmicActSummaryFlyBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                var s = _lastCosmicActSummary;
                CloseCosmicActSummaryModal();
                _flightCtrl?.AbortCosmicStoryBattle();
                if (s != null && !string.IsNullOrEmpty(s.RevealedPlanetId))
                {
                    if (StarMapAtlasRules.TryGetCampaignWaypoint(s.RevealedPlanetId, out var wp))
                        ActivateStarMapBody(wp.AnchorBodyId);
                    else
                        ActivateStarMapBody(s.RevealedPlanetId);
                }
            };
            btnRow.Add(_cosmicActSummaryFlyBtn);

            _cosmicActSummaryRetryBtn = CreateHudButton(LocalizationCatalog.T("TENTAR NOVAMENTE", "RETRY ACT"), new Color(0.46f, 0.14f, 0.22f, 0.98f));
            _cosmicActSummaryRetryBtn.name = "CosmicSummaryBtnRetry";
            _cosmicActSummaryRetryBtn.style.height = 38;
            _cosmicActSummaryRetryBtn.style.marginRight = 8;
            _cosmicActSummaryRetryBtn.style.marginBottom = 6;
            _cosmicActSummaryRetryBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                var s = _lastCosmicActSummary;
                CloseCosmicActSummaryModal();
                if (s != null && !string.IsNullOrEmpty(s.ActId))
                    _flightCtrl?.StartCosmicStoryAct(s.ActId);
            };
            btnRow.Add(_cosmicActSummaryRetryBtn);

            _cosmicActSummaryMothershipBtn = CreateHudButton(LocalizationCatalog.T("VOLTAR À NAVE-MÃE", "RETURN TO MOTHERSHIP"), new Color(0.08f, 0.30f, 0.44f, 0.98f));
            _cosmicActSummaryMothershipBtn.name = "CosmicSummaryBtnMotherShip";
            _cosmicActSummaryMothershipBtn.style.height = 38;
            _cosmicActSummaryMothershipBtn.style.marginBottom = 6;
            _cosmicActSummaryMothershipBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                CloseCosmicActSummaryModal();
                _flightCtrl?.DockAndBoardMotherShipNow();
            };
            btnRow.Add(_cosmicActSummaryMothershipBtn);
        }

        private void RefreshCosmicTacticalStrip()
        {
            if (_cosmicTacticalStrip == null || _flightCtrl == null) return;
            bool storyHudVisible = _uniqueSkillUxOverlay != null && _uniqueSkillUxOverlay.IsStoryHudVisible;
            bool show = _flightCtrl.IsCosmicStoryBattleActive
                && _flightCtrl.ActiveCosmicStoryAct != null
                && !_flightCtrl.IsCosmicAct1IntroPaused
                && !_flightCtrl.IsAct1CutscenePlaying
                && !_starMapExpandedOpen
                && !storyHudVisible;
            _cosmicTacticalStrip.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            float stripTop = 56f;
            if (_autopilotPill != null && _autopilotPill.style.display == DisplayStyle.Flex)
            {
                float autoTop = _autopilotPill.resolvedStyle.top;
                float autoH = _autopilotPill.resolvedStyle.height;
                float autoClear = (!float.IsNaN(autoTop) && !float.IsNaN(autoH) && autoH > 12f)
                    ? (autoTop + autoH + 8f)
                    : 92f;
                stripTop = Mathf.Max(stripTop, autoClear);
            }
            _lastCosmicTacticalStripTop = stripTop;
            _cosmicTacticalStrip.style.top = stripTop;

            bool en = AtlasEnglish;
            var act = _flightCtrl.ActiveCosmicStoryAct;
            string mechBadge = _flightCtrl.ActiveCosmicMechanicBadge;
            if (string.IsNullOrEmpty(mechBadge))
                mechBadge = CosmicActMechanicsRules.GetBadgeLabel(act.ActId, !en);

            _cosmicTacticalBadgeLbl.text = $"{act.CodeLabel} · {mechBadge} · {(en ? "WAVE" : "ONDA")} {_flightCtrl.CosmicStoryCurrentWave}/{Math.Max(1, _flightCtrl.CosmicStoryTotalWaves)}";
            string objText = _flightCtrl.ActiveCosmicMechanicObjectiveText;
            if (string.IsNullOrEmpty(objText))
                objText = en ? act.TitleEn : act.TitlePt;
            _cosmicTacticalObjLbl.text = objText;

            string alert = _flightCtrl.ActiveCosmicMechanicHazardAlert;
            if (_flightCtrl.IsCosmicEmpWarningActive)
                alert = en ? "IONIC EMP ALERT! Shields and energy draining!" : "ALERTA EMP IÔNICO! Escudos e energia sob drenagem!";
            else if (_flightCtrl.IsCosmicChronoPulseWarningActive)
                alert = en ? "CHRONO PULSE ALERT! Engage TURBO now!" : "ALERTA PULSO CRONO! Acione o TURBO agora!";

            bool hasAlert = !string.IsNullOrEmpty(alert);
            _cosmicTacticalAlertLbl.style.display = hasAlert ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasAlert)
            {
                _cosmicTacticalAlertLbl.text = alert;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                _cosmicTacticalAlertLbl.style.color = Color.Lerp(new Color(1.00f, 0.34f, 0.28f), new Color(1.00f, 0.86f, 0.34f), pulse);
            }
        }

        private void HandleCosmicStoryMissionCompleted(CosmicMissionCompletionEvent evt)
        {
            if (evt == null) return;
            if (_flightCtrl != null && _flightCtrl.IsSpaceShipDead)
            {
                _pendingCaptainCompletionEvt = null;
                return;
            }
            CloseCosmicActSummaryModal();
            if (_flightCtrl != null && _flightCtrl.IsAct1CutscenePlaying)
            {
                _pendingCaptainCompletionEvt = evt;
                return;
            }
            _pendingCaptainCompletionEvt = null;
            OpenCaptainMissionModal(evt);
        }

        private void TryFlushPendingCaptainCompletionModal()
        {
            if (_pendingCaptainCompletionEvt == null) return;
            if (_flightCtrl != null && _flightCtrl.IsSpaceShipDead)
            {
                _pendingCaptainCompletionEvt = null;
                return;
            }
            if (_flightCtrl != null && _flightCtrl.IsAct1CutscenePlaying)
                return;
            var evt = _pendingCaptainCompletionEvt;
            _pendingCaptainCompletionEvt = null;
            OpenCaptainMissionModal(evt);
        }

        private void OpenCaptainMissionModal(CosmicMissionCompletionEvent evt)
        {
            if (evt == null) return;
            CloseCosmicActSummaryModal();
            Action onBoardMothership = (_flightCtrl != null || _onReturnToMotherShip != null)
                ? (Action)HandleCaptainBoardMothershipRequested
                : null;
            Action onNextAct = (evt.IsVictory && _session != null)
                ? (Action)HandleCaptainNextActRequested
                : null;
            Action onRetry = (!evt.IsVictory && _flightCtrl != null && !string.IsNullOrEmpty(evt.ActId))
                ? (Action)(() =>
                {
                    if (CaptainMissionModalOverlay.IsAnyOpen)
                        CaptainMissionModalOverlay.EnsureInstance().Close();
                    _flightCtrl?.StartCosmicStoryAct(evt.ActId);
                })
                : null;
            bool hasMothershipBody = _flightCtrl?.PhysicsWorld?.GetBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId) != null;
            Action onFlyToMothership = (_flightCtrl != null && !_flightCtrl.IsDockedAtPlanetaryMothership && hasMothershipBody)
                ? (Action)(() =>
                {
                    if (CaptainMissionModalOverlay.IsAnyOpen)
                        CaptainMissionModalOverlay.EnsureInstance().Close();
                    ActivateStarMapBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
                })
                : null;
            Action onAbortOnClose = () => _flightCtrl?.AbortCosmicStoryBattle();
            CaptainMissionModalOverlay.EnsureInstance().Open(
                evt,
                onBoardMothership,
                onNextAct,
                () => SyncPickAreas(_isVisible),
                onRetry: onRetry,
                onFlyToMothership: onFlyToMothership,
                onAbortOnClose: onAbortOnClose);
        }

        private void HandleCaptainBoardMothershipRequested()
        {
            if (CaptainMissionModalOverlay.IsAnyOpen)
                CaptainMissionModalOverlay.EnsureInstance().Close();
            if (_flightCtrl == null)
            {
                _onReturnToMotherShip?.Invoke();
                return;
            }
            bool hasMothershipBody = _flightCtrl.PhysicsWorld?.GetBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId) != null;
            if (_flightCtrl.IsDockedAtPlanetaryMothership || !hasMothershipBody)
            {
                _flightCtrl.DockAndBoardMotherShipNow();
            }
            else
            {
                ActivateStarMapBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
            }
        }

        private void HandleCaptainNextActRequested()
        {
            if (CaptainMissionModalOverlay.IsAnyOpen)
                CaptainMissionModalOverlay.EnsureInstance().Close();
            if (_session == null) return;
            OpenCosmicStoryModal();
        }

        private void HandleCosmicActSummaryReady(CosmicActCompletionSummary summary)
        {
            if (_flightCtrl != null && _flightCtrl.IsSpaceShipDead) return;
            if (CaptainMissionModalOverlay.IsAnyOpen || _pendingCaptainCompletionEvt != null) return;
            if (summary == null || !_isBuilt || _cosmicActSummaryBackdrop == null) return;
            _lastCosmicActSummary = summary;
            _cosmicActSummaryOpen = true;
            bool en = AtlasEnglish;

            _cosmicActSummaryTitleLbl.text = summary.Victory
                ? (en ? $"VICTORY — {summary.CodeLabel}" : $"VITÓRIA — {summary.CodeLabel}")
                : (en ? $"DEFEAT — {summary.CodeLabel}" : $"DERROTA — {summary.CodeLabel}");
            _cosmicActSummaryTitleLbl.style.color = summary.Victory
                ? new Color(1.00f, 0.88f, 0.42f)
                : new Color(1.00f, 0.42f, 0.48f);

            _cosmicActSummarySubLbl.text = $"{(en ? summary.TitleEn : summary.TitlePt)} · [{summary.MechanicBadge}]";

            string rewTxt = "";
            if (summary.Victory && summary.CompletionResult.Ok)
            {
                var r = summary.CompletionResult;
                rewTxt = en
                    ? $"\n+{r.SovereignsAwarded:N0} SOB · +{r.MetalsAwarded} Met · +{r.MineralsAwarded} Min · +{r.OrganicAwarded} Org · +{r.CrystalDustAwarded} Dust"
                    : $"\n+{r.SovereignsAwarded:N0} SOB · +{r.MetalsAwarded} Met · +{r.MineralsAwarded} Min · +{r.OrganicAwarded} Org · +{r.CrystalDustAwarded} Pó";
            }
            string destName = en ? summary.RevealedPlanetNameEn : summary.RevealedPlanetNamePt;
            _cosmicActSummaryBodyLbl.text = $"{summary.Message}{rewTxt}\n{(en ? "Kills" : "Abates")}: {summary.PlayerKills} · {(en ? "Integrity" : "Integridade")}: {Mathf.RoundToInt(summary.ObjectiveIntegrity01 * 100f)}% · {summary.DurationSeconds:0}s";

            bool hasDest = summary.Victory && !string.IsNullOrEmpty(summary.RevealedPlanetId);
            _cosmicActSummaryFlyBtn.style.display = hasDest ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasDest)
            {
                string labelDest = string.IsNullOrEmpty(destName) ? summary.RevealedPlanetId : destName.ToUpperInvariant();
                _cosmicActSummaryFlyBtn.text = en ? $"FLY TO {labelDest}" : $"VOAR PARA {labelDest}";
            }
            _cosmicActSummaryRetryBtn.style.display = summary.Victory ? DisplayStyle.None : DisplayStyle.Flex;

            if (!_starMapExpandedOpen)
            {
                _cosmicActSummaryBackdrop.style.display = DisplayStyle.Flex;
                _cosmicActSummaryBackdrop.BringToFront();
            }
            UIInputBlocker.SetModalOpen("SpaceCosmicActSummaryModal", true);
            GameCursorTheme.SetUiPointerRequired("SpaceCosmicActSummaryModal", true);
            SyncPickAreas(true);
        }

        private void CloseCosmicActSummaryModal()
        {
            _cosmicActSummaryOpen = false;
            if (_cosmicActSummaryBackdrop != null)
                _cosmicActSummaryBackdrop.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen("SpaceCosmicActSummaryModal", false);
            GameCursorTheme.SetUiPointerRequired("SpaceCosmicActSummaryModal", false);
            SyncPickAreas(_isVisible);
        }

        private void ToggleBountiesDrawer()
        {
            _bountiesDrawerOpen = !_bountiesDrawerOpen;
            if (_bountiesDrawerOpen && _shipSwapDrawerOpen)
                CloseShipSwapDrawer();
            if (_bountiesDrawer != null)
                _bountiesDrawer.style.display = _bountiesDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (_bountiesDrawerOpen)
            {
                _flightCtrl?.EnsureSpaceBountiesInitialized(syncRemote: true);
                RefreshBountiesDrawer();
                _bountiesDrawer?.BringToFront();
            }
            GameCursorTheme.SetUiPointerRequired("SpaceBountiesDrawer", _bountiesDrawerOpen);
            SyncPickAreas(_isVisible);
        }

        private void CloseBountiesDrawer()
        {
            _bountiesDrawerOpen = false;
            _activeBountyTimerLabels.Clear();
            if (_bountiesDrawer != null)
                _bountiesDrawer.style.display = DisplayStyle.None;
            GameCursorTheme.SetUiPointerRequired("SpaceBountiesDrawer", false);
            SyncPickAreas(_isVisible);
        }

        private void ToggleShipSwapDrawer()
        {
            _shipSwapDrawerOpen = !_shipSwapDrawerOpen;
            if (_shipSwapDrawerOpen && _bountiesDrawerOpen)
                CloseBountiesDrawer();
            if (_shipSwapDrawer != null)
                _shipSwapDrawer.style.display = _shipSwapDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (_shipSwapDrawerOpen)
            {
                RefreshShipSwapDrawer();
                _shipSwapDrawer?.BringToFront();
            }
            GameCursorTheme.SetUiPointerRequired("SpaceQuickShipSwapDrawer", _shipSwapDrawerOpen);
            SyncPickAreas(_isVisible);
        }

        private void CloseShipSwapDrawer()
        {
            _shipSwapDrawerOpen = false;
            if (_shipSwapDrawer != null)
                _shipSwapDrawer.style.display = DisplayStyle.None;
            GameCursorTheme.SetUiPointerRequired("SpaceQuickShipSwapDrawer", false);
            SyncPickAreas(_isVisible);
        }

        private void RefreshShipSwapDrawer()
        {
            if (_shipSwapListScroll == null || _session == null) return;
            _shipSwapListScroll.Clear();
            var lang = GameSettingsManager.CurrentLanguage;
            var allShips = PlayableShipCatalog.GetAll();
            string activeShipId = _session.GetActivePilotShip()?.ShipId ?? "";
            int unlockedShown = 0;
            for (int i = 0; i < allShips.Count; i++)
            {
                var def = allShips[i];
                if (def == null || !PlayableShipCatalog.IsUnlocked(_session.Hangar, def.ShipId)) continue;
                unlockedShown++;
                bool isCurrent = string.Equals(def.ShipId, activeShipId, StringComparison.OrdinalIgnoreCase);
                string shipId = def.ShipId;

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.paddingLeft = 8; row.style.paddingRight = 8;
                row.style.paddingTop = 6; row.style.paddingBottom = 6;
                row.style.marginBottom = 5;
                row.style.backgroundColor = isCurrent ? new Color(0.10f, 0.30f, 0.42f, 0.96f) : new Color(0.028f, 0.028f, 0.028f, 0.92f);
                SetRadius(row, 6);
                SetBorder(row, isCurrent ? 1.5f : 1f, isCurrent ? new Color(0.42f, 0.94f, 1.00f, 0.92f) : new Color(0.28f, 0.56f, 0.80f, 0.45f));

                var pTex = LoadSpaceArt(def.PortraitResourcePath);
                if (pTex != null)
                {
                    var pEl = new VisualElement { pickingMode = PickingMode.Ignore };
                    pEl.style.width = 36; pEl.style.height = 36; pEl.style.marginRight = 8; pEl.style.flexShrink = 0;
                    pEl.style.backgroundImage = new StyleBackground(pTex);
                    pEl.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    SetRadius(pEl, 5);
                    row.Add(pEl);
                }

                var meta = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
                var nLbl = new Label($"{def.Callsign} · {LocalizationCatalog.T(def.NamePt, def.NameEn, lang)}");
                nLbl.style.fontSize = 10; nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nLbl.style.color = isCurrent ? new Color(0.68f, 0.98f, 1.00f) : Color.white;
                var rLbl = new Label(LocalizationCatalog.T(def.RoleTagPt, def.RoleTagEn, lang));
                rLbl.style.fontSize = 9; rLbl.style.color = new Color(0.72f, 0.86f, 0.96f);
                meta.Add(nLbl); meta.Add(rLbl);
                row.Add(meta);

                var actBtn = CreateHudButton("", isCurrent ? new Color(0.14f, 0.48f, 0.36f, 0.96f) : new Color(0.14f, 0.32f, 0.54f, 0.96f));
                actBtn.style.height = 24; actBtn.style.fontSize = 9; actBtn.style.flexShrink = 0; actBtn.style.marginLeft = 6;
                if (isCurrent)
                {
                    CosmicUi.SetButtonIconAndText(actBtn, "Textures/UI/PlanetaryConquest/Icons/icon_pc_check",
                        LocalizationCatalog.T("ATIVA", "ACTIVE", lang), 12f, 4f);
                    actBtn.SetEnabled(false);
                }
                else
                {
                    actBtn.text = LocalizationCatalog.T("EQUIPAR", "PILOT", lang);
                    actBtn.clicked += () =>
                    {
                        UIInputBlocker.SwallowPointer();
                        var res = _session.SelectPilotShip(shipId);
                        _flightCtrl?.PushCommanderRadio(
                            LocalizationCatalog.T("TROCA DE NAVE", "SHIP SWAP", lang),
                            LocalizationCatalog.TranslateText(res.Message ?? "", lang),
                            res.Ok ? "#5CE8FF" : "#FF9858", 4.5f);
                        RefreshShipSwapDrawer();
                    };
                }
                row.Add(actBtn);
                _shipSwapListScroll.Add(row);
            }
            if (unlockedShown == 0)
            {
                var empty = new Label(LocalizationCatalog.T("Nenhuma nave desbloqueada.", "No unlocked ships.", lang));
                empty.style.fontSize = 10; empty.style.color = new Color(0.75f, 0.85f, 0.95f);
                _shipSwapListScroll.Add(empty);
            }
        }

        private static string FormatBountyCountdown(SpaceBountyContract c, out bool urgent)
        {
            float rem = c != null && c.TimeLimitSeconds > 0f
                ? Mathf.Max(0f, c.TimeLimitSeconds - c.ElapsedSeconds)
                : 0f;
            urgent = c != null && c.TimeLimitSeconds > 0f && rem < 60f;
            int totalSec = Mathf.CeilToInt(rem);
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"{mins:00}:{secs:00}";
        }

        private void RefreshActiveBountyCountdownLabels()
        {
            for (int i = 0; i < _activeBountyTimerLabels.Count; i++)
            {
                var entry = _activeBountyTimerLabels[i];
                if (entry.Contract == null || entry.TimerLbl == null) continue;
                entry.TimerLbl.text = FormatBountyCountdown(entry.Contract, out bool urgent);
                entry.TimerLbl.style.color = urgent
                    ? new Color(1.00f, 0.42f, 0.36f)
                    : new Color(0.56f, 0.92f, 1.00f);
            }
        }

        private void RefreshBountiesDrawer()
        {
            if (_bountiesListScroll == null || _flightCtrl == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            bool en = AtlasEnglish;
            var board = _flightCtrl.ActiveBountyBoard;
            var evt = _flightCtrl.ActiveSectorEvent;

            if (_bountiesEventBannerLbl != null)
            {
                _bountiesEventBannerLbl.text = evt != null
                    ? $"{(en ? evt.TitleEn : evt.TitlePt)}: {(en ? evt.DescriptionEn : evt.DescriptionPt)}"
                    : LocalizationCatalog.T("Nenhum evento de setor ativo.", "No active sector event.", lang);
            }

            _bountiesListScroll.Clear();
            _activeBountyTimerLabels.Clear();
            if (board == null) return;
            board.EnsureInitialized();

            var shownCompletedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < board.ActiveBounties.Count; i++)
            {
                var c = board.ActiveBounties[i];
                if (c != null && !string.IsNullOrEmpty(c.BountyId))
                    _cachedBountiesById[c.BountyId] = c;
                _bountiesListScroll.Add(BuildBountyRowCard(c, isActive: true, en));
            }
            for (int i = 0; i < board.AvailableBounties.Count; i++)
            {
                var c = board.AvailableBounties[i];
                if (c == null) continue;
                if (!string.IsNullOrEmpty(c.BountyId))
                    _cachedBountiesById[c.BountyId] = c;
                if (c.Status == SpaceBountyStatus.Completed && !string.IsNullOrEmpty(c.BountyId))
                    shownCompletedIds.Add(c.BountyId);
                _bountiesListScroll.Add(BuildBountyRowCard(c, isActive: false, en));
            }

            // Include today's completed bounties even after removal from ActiveBounties
            if (board.CompletedBountyIds != null && board.CompletedBountyIds.Count > 0)
            {
                var todayCompleted = new List<SpaceBountyContract>();
                int pilotLv = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                    ? Mathf.Max(1, _session.PlayerSquad[0].Level)
                    : 1;
                var generatedToday = board.SeedDayKey != 0
                    ? SpaceBountyAndEventSystem.GenerateSectorBounties(pilotLv, board.ChapterOrder, board.SeedDayKey)
                    : null;
                if (generatedToday != null)
                {
                    for (int g = 0; g < generatedToday.Count; g++)
                    {
                        var gc = generatedToday[g];
                        if (gc != null && !string.IsNullOrEmpty(gc.BountyId) && !_cachedBountiesById.ContainsKey(gc.BountyId))
                            _cachedBountiesById[gc.BountyId] = gc;
                    }
                }
                for (int k = 0; k < board.CompletedBountyIds.Count; k++)
                {
                    string cid = board.CompletedBountyIds[k];
                    if (string.IsNullOrEmpty(cid) || shownCompletedIds.Contains(cid)) continue;
                    if (_cachedBountiesById.TryGetValue(cid, out var cached) && cached != null)
                    {
                        cached.Status = SpaceBountyStatus.Completed;
                        if (board.SeedDayKey == 0 || cached.SeedDayKey == 0 || cached.SeedDayKey == board.SeedDayKey)
                        {
                            todayCompleted.Add(cached);
                            shownCompletedIds.Add(cid);
                        }
                    }
                }
                if (todayCompleted.Count > 0)
                {
                    var doneHdrRow = new VisualElement();
                    doneHdrRow.style.flexDirection = FlexDirection.Row;
                    doneHdrRow.style.alignItems = Align.Center;
                    doneHdrRow.style.marginTop = 6;
                    doneHdrRow.style.marginBottom = 4;
                    var ck = CosmicUi.CreateInlineImageIcon("Textures/UI/PlanetaryConquest/Icons/icon_pc_check", 12f, "bnt_done_hdr_icon");
                    if (ck != null) { ck.style.marginRight = 4; doneHdrRow.Add(ck); }
                    var doneHdrLbl = new Label(LocalizationCatalog.T("CONCLUÍDOS HOJE", "COMPLETED TODAY", lang));
                    doneHdrLbl.style.fontSize = 9.5f;
                    doneHdrLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    doneHdrLbl.style.color = new Color(0.46f, 0.98f, 0.72f);
                    doneHdrRow.Add(doneHdrLbl);
                    _bountiesListScroll.Add(doneHdrRow);

                    for (int t = 0; t < todayCompleted.Count; t++)
                        _bountiesListScroll.Add(BuildBountyRowCard(todayCompleted[t], isActive: false, en));
                }
            }
        }

        private VisualElement BuildBountyRowCard(SpaceBountyContract c, bool isActive, bool en)
        {
            var card = new VisualElement();
            card.style.paddingLeft = 8; card.style.paddingRight = 8;
            card.style.paddingTop = 6; card.style.paddingBottom = 6;
            card.style.marginBottom = 6;
            card.style.backgroundColor = isActive ? new Color(0.06f, 0.22f, 0.26f, 0.94f) : new Color(0.028f, 0.028f, 0.028f, 0.90f);
            SetRadius(card, 6);
            SetBorder(card, 1f, isActive ? new Color(0.28f, 0.96f, 0.78f, 0.85f) : new Color(0.28f, 0.62f, 0.86f, 0.45f));

            string kindLabel = SpaceBountyAndEventSystem.GetKindLabel(c.Kind, !en);
            var hdrRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, justifyContent = Justify.SpaceBetween } };
            var hdr = new Label($"[{kindLabel}] {(en ? c.TitleEn : c.TitlePt)}");
            hdr.style.fontSize = 10;
            hdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            hdr.style.color = isActive ? new Color(0.56f, 1.00f, 0.86f) : Color.white;
            hdr.style.whiteSpace = WhiteSpace.Normal;
            hdr.style.flexGrow = 1;
            hdr.style.flexShrink = 1;
            hdr.style.minWidth = 0;
            hdrRow.Add(hdr);

            if (isActive && c.Status == SpaceBountyStatus.Accepted && c.TimeLimitSeconds > 0f)
            {
                var timerLbl = new Label(FormatBountyCountdown(c, out bool urgent));
                timerLbl.style.fontSize = 9.5f;
                timerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                timerLbl.style.color = urgent
                    ? new Color(1.00f, 0.42f, 0.36f)
                    : new Color(0.56f, 0.92f, 1.00f);
                timerLbl.style.flexShrink = 0;
                timerLbl.style.marginLeft = 6;
                timerLbl.style.whiteSpace = WhiteSpace.NoWrap;
                hdrRow.Add(timerLbl);
                _activeBountyTimerLabels.Add((c, timerLbl));
            }
            card.Add(hdrRow);

            var desc = new Label(en ? c.DescriptionEn : c.DescriptionPt);
            desc.style.fontSize = 9;
            desc.style.color = new Color(0.76f, 0.88f, 0.98f);
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginTop = 2;
            card.Add(desc);

            string prog = isActive
                ? $" | {c.CurrentProgress}/{Math.Max(1, c.TargetCount)}"
                : "";
            var rew = new Label($"+{c.RewardSovereigns:N0} SOB · +{c.RewardPilotXp:N0} XP · +{c.RewardCrystalDust} {(en ? "Dust" : "Pó")}{prog}");
            rew.style.fontSize = 9;
            rew.style.unityFontStyleAndWeight = FontStyle.Bold;
            rew.style.color = new Color(1.00f, 0.86f, 0.42f);
            rew.style.marginTop = 2;
            card.Add(rew);

            string bountyId = c.BountyId;
            if (c.Status == SpaceBountyStatus.Completed)
            {
                var doneRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4 } };
                var ckIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/PlanetaryConquest/Icons/icon_pc_check", 12f, "bnt_done_icon");
                if (ckIcon != null) { ckIcon.style.marginRight = 4; doneRow.Add(ckIcon); }
                var doneLbl = new Label(en ? "COMPLETED" : "CONCLUÍDO");
                doneLbl.style.fontSize = 9;
                doneLbl.style.color = new Color(0.46f, 0.98f, 0.72f);
                doneRow.Add(doneLbl);
                card.Add(doneRow);
            }
            else if (c.Status == SpaceBountyStatus.Expired)
            {
                var expLbl = new Label(en ? "EXPIRED" : "EXPIRADO");
                expLbl.style.fontSize = 9;
                expLbl.style.color = new Color(1.00f, 0.44f, 0.44f);
                expLbl.style.marginTop = 4;
                card.Add(expLbl);
            }
            else if (isActive)
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
                bool ready = c.CurrentProgress >= Math.Max(1, c.TargetCount);
                if (ready)
                {
                    var claimBtn = CreateHudButton(en ? "CLAIM" : "RESGATAR", new Color(0.10f, 0.48f, 0.30f, 0.96f));
                    claimBtn.style.height = 22; claimBtn.style.fontSize = 9; claimBtn.style.flexGrow = 1;
                    claimBtn.clicked += () =>
                    {
                        UIInputBlocker.SwallowPointer();
                        _flightCtrl?.ClaimOrCompleteBounty(bountyId, out _);
                        RefreshBountiesDrawer();
                    };
                    row.Add(claimBtn);
                }
                else
                {
                    var goBtn = CreateHudButton(en ? "NAVIGATE" : "IR AO ALVO", new Color(0.10f, 0.32f, 0.48f, 0.96f));
                    goBtn.style.height = 22; goBtn.style.fontSize = 9; goBtn.style.flexGrow = 1;
                    goBtn.clicked += () =>
                    {
                        UIInputBlocker.SwallowPointer();
                        _flightCtrl?.TryNavigateToBounty(bountyId);
                    };
                    row.Add(goBtn);
                }
                card.Add(row);
            }
            else
            {
                var accBtn = CreateHudButton(en ? "ACCEPT" : "ACEITAR", new Color(0.10f, 0.36f, 0.42f, 0.96f));
                accBtn.style.height = 22; accBtn.style.fontSize = 9; accBtn.style.marginTop = 4;
                accBtn.clicked += () =>
                {
                    UIInputBlocker.SwallowPointer();
                    _flightCtrl?.AcceptSpaceBounty(bountyId, out _);
                    RefreshBountiesDrawer();
                };
                card.Add(accBtn);
            }
            return card;
        }

        private static void UpdateCenterBarLightningFx(
            Image lightningImg, Image sparkTip, float fill01, ref float prevFill01, ref float flowPhase,
            float dt, Color growTint, Color drainTint)
        {
            if (lightningImg == null) return;
            fill01 = Mathf.Clamp01(fill01);
            float rate = prevFill01 >= 0f ? (fill01 - prevFill01) / Mathf.Max(0.004f, dt) : 0f;
            prevFill01 = fill01;
            bool growing = rate > 0.015f;
            bool draining = rate < -0.015f;

            float speed = growing ? 2.1f : (draining ? -2.6f : 0.45f);
            flowPhase = (flowPhase + dt * speed) % 100f;
            float crackle = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (draining ? 24f : (growing ? 16f : 7f)));
            float shiftX = Mathf.Sin(flowPhase * 6.2831f) * (draining ? -10f : (growing ? 10f : 4f));

            lightningImg.style.translate = new Translate(shiftX, 0f);
            lightningImg.style.opacity = fill01 <= 0.02f ? 0f : (draining ? Mathf.Lerp(0.78f, 1.00f, crackle) : (growing ? Mathf.Lerp(0.72f, 0.98f, crackle) : Mathf.Lerp(0.45f, 0.70f, crackle)));
            lightningImg.tintColor = draining
                ? Color.Lerp(drainTint, Color.white, crackle * 0.45f)
                : (growing ? Color.Lerp(growTint, Color.white, crackle * 0.40f) : Color.white);

            if (sparkTip != null)
            {
                bool showTip = fill01 > 0.03f && (growing || draining || fill01 < 0.995f);
                sparkTip.style.display = showTip ? DisplayStyle.Flex : DisplayStyle.None;
                if (showTip)
                {
                    sparkTip.style.left = Length.Percent(fill01 * 100f);
                    float s = draining ? Mathf.Lerp(1.05f, 1.38f, crackle) : (growing ? Mathf.Lerp(0.95f, 1.24f, crackle) : Mathf.Lerp(0.72f, 0.92f, crackle));
                    sparkTip.style.scale = new Scale(new Vector3(s, s, 1f));
                    sparkTip.tintColor = draining ? drainTint : growTint;
                }
            }
        }

        private static void BuildVitalBar(
            VisualElement parent,
            Color fillCol,
            Color accentCol,
            out AnunnakiPlasmaBarElement barOut,
            out Label lblOut,
            bool isLast = false)
        {
            var wrap = new VisualElement();
            wrap.pickingMode = PickingMode.Ignore;
            wrap.style.flexGrow = 1;
            wrap.style.flexBasis = 0;
            wrap.style.marginRight = isLast ? 0 : 8;
            wrap.style.height = 20;
            wrap.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            wrap.style.borderTopWidth = 1f; wrap.style.borderBottomWidth = 1f;
            wrap.style.borderLeftWidth = 1f; wrap.style.borderRightWidth = 1f;
            Color rim = new Color(fillCol.r, fillCol.g, fillCol.b, 0.62f);
            wrap.style.borderTopColor = rim; wrap.style.borderBottomColor = rim;
            wrap.style.borderLeftColor = rim; wrap.style.borderRightColor = rim;
            wrap.style.borderTopLeftRadius = 5; wrap.style.borderTopRightRadius = 5;
            wrap.style.borderBottomLeftRadius = 5; wrap.style.borderBottomRightRadius = 5;
            wrap.style.overflow = Overflow.Hidden;
            wrap.style.justifyContent = Justify.Center;

            barOut = new AnunnakiPlasmaBarElement(fillCol, accentCol, segments: 12, slantPx: 4.5f);
            wrap.Add(barOut);

            lblOut = new Label();
            lblOut.pickingMode = PickingMode.Ignore;
            lblOut.style.fontSize = 9;
            lblOut.style.unityFontStyleAndWeight = FontStyle.Bold;
            lblOut.style.color = Color.white;
            lblOut.style.whiteSpace = WhiteSpace.NoWrap;
            lblOut.style.overflow = Overflow.Hidden;
            lblOut.style.unityTextAlign = TextAnchor.MiddleCenter;
            wrap.Add(lblOut);

            parent.Add(wrap);
        }

        private Button CreateMapIconButton(string glyph, string tooltip, Action onClick)
        {
            var b = CreateHudButton(glyph, new Color(0.047f, 0.047f, 0.055f, 0.94f));
            b.tooltip = tooltip;
            b.style.minWidth = 24;
            b.style.height = 24;
            b.style.paddingTop = 0;
            b.style.paddingBottom = 0;
            b.style.paddingLeft = glyph.Length > 1 ? 6 : 0;
            b.style.paddingRight = glyph.Length > 1 ? 6 : 0;
            b.style.marginLeft = 3;
            b.style.fontSize = glyph.Length > 1 ? 10 : 13;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.flexShrink = 0;
            b.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                onClick?.Invoke();
            };
            return b;
        }

        private void WireStarMapEvents(SpaceUniverseStarMapView map)
        {
            map.OnBodyActivated += ActivateStarMapBody;
            map.OnSecretDiscovered += _ => RebuildRadarList();
            map.OnBodySelected += id =>
            {
                _flightCtrl?.SelectStarMapTarget(id);
                UpdateRadarDistances();
                RefreshNow();
            };
            map.OnBlackHoleActivated += id =>
            {
                _flightCtrl?.CancelAutopilot(silent: true);
                _flightCtrl?.TryWarpToBlackHoleFromRadar(id);
                if (_starMapExpandedOpen) SetStarMapExpanded(false);
                RefreshNow();
            };
        }

        /// <summary>Clique num planeta (mapa compacto/lista) ou duplo clique no mapa expandido: piloto automático até ele + entrada automática na chegada.</summary>
        private void ActivateStarMapBody(string bodyId)
        {
            if (_flightCtrl == null || string.IsNullOrEmpty(bodyId)) return;
            bool engaged = _flightCtrl.EngageAutopilotToBody(bodyId);
            if (engaged && _starMapExpandedOpen)
                SetStarMapExpanded(false);
            UpdateRadarDistances();
            RefreshNow();
        }

        private void BuildExpandedStarMap()
        {
            _expandedMapOverlay = new VisualElement { name = "SpaceUniverseMapOverlay" };
            _expandedMapOverlay.AddToClassList("sa-overlay");
            _starAtlasModalStyleSheet = Resources.Load<StyleSheet>("UI/SpaceStarAtlasModal");
            if (_starAtlasModalStyleSheet != null)
                _expandedMapOverlay.styleSheets.Add(_starAtlasModalStyleSheet);
            _expandedMapOverlay.style.position = Position.Absolute;
            _expandedMapOverlay.style.left = 0; _expandedMapOverlay.style.right = 0;
            _expandedMapOverlay.style.top = 0; _expandedMapOverlay.style.bottom = 0;
            if (_starAtlasModalStyleSheet == null)
                _expandedMapOverlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            _expandedMapOverlay.style.alignItems = Align.Center;
            _expandedMapOverlay.style.justifyContent = Justify.Center;
            _expandedMapOverlay.style.display = DisplayStyle.None;
            _expandedMapOverlay.RegisterCallback<PointerDownEvent>(evt =>
            {
                UIInputBlocker.SwallowPointer();
                if (evt.target == _expandedMapOverlay) SetStarMapExpanded(false);
            });
            _container.Add(_expandedMapOverlay);

            var crestEmblemTex = LoadSpaceArt(CosmicStarAtlasCrestEmblemResource);

            _expandedMapPanel = new VisualElement { name = "SpaceUniverseMapPanel" };
            _expandedMapPanel.AddToClassList("sa-panel");
            _expandedMapPanel.style.position = Position.Relative;
            _expandedMapPanel.style.width = Length.Percent(96);
            _expandedMapPanel.style.height = Length.Percent(94);
            _expandedMapPanel.style.maxWidth = 2040;
            _expandedMapPanel.style.maxHeight = 1020;
            _expandedMapPanel.style.minWidth = 920;
            _expandedMapPanel.style.minHeight = 540;
            _expandedMapPanel.style.overflow = Overflow.Hidden;
            if (_starAtlasModalStyleSheet == null)
            {
                _expandedMapPanel.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.96f);
                SetRadius(_expandedMapPanel, 10f);
                SetBorder(_expandedMapPanel, 1.5f, new Color(0.84f, 0.69f, 0.36f, 0.80f));
            }
            _expandedMapPanel.RegisterCallback<GeometryChangedEvent>(_ => ApplyExpandedModalResponsiveLayout());
            _expandedMapOverlay.Add(_expandedMapPanel);

            // Filete interno ciano fino (substitui o antigo backdrop recuado pela moldura PNG espessa)
            var innerRim = new VisualElement { name = "StarAtlasInnerBackdrop" };
            innerRim.AddToClassList("sa-inner-rim");
            innerRim.pickingMode = PickingMode.Ignore;
            innerRim.style.position = Position.Absolute;
            innerRim.style.left = 4;
            innerRim.style.right = 4;
            innerRim.style.top = 4;
            innerRim.style.bottom = 4;
            innerRim.style.backgroundColor = Color.clear;
            if (_starAtlasModalStyleSheet == null)
            {
                SetRadius(innerRim, 7f);
                SetBorder(innerRim, 1f, new Color(0.28f, 0.80f, 0.96f, 0.24f));
            }
            _expandedMapPanel.Add(innerRim);

            // Área útil de conteúdo expandida com margem fina e responsiva
            _expandedContentHost = new VisualElement { name = "StarAtlasContentHost" };
            _expandedContentHost.AddToClassList("sa-content");
            _expandedContentHost.style.position = Position.Absolute;
            _expandedContentHost.style.flexDirection = FlexDirection.Column;
            _expandedContentHost.style.overflow = Overflow.Hidden;
            if (_starAtlasModalStyleSheet == null)
            {
                _expandedContentHost.style.left = 16;
                _expandedContentHost.style.right = 16;
                _expandedContentHost.style.top = 12;
                _expandedContentHost.style.bottom = 12;
            }
            _expandedMapPanel.Add(_expandedContentHost);

            _expandedHeader = new VisualElement { name = "StarAtlasHeader" };
            _expandedHeader.AddToClassList("sa-header");
            _expandedHeader.style.flexDirection = FlexDirection.Row;
            _expandedHeader.style.alignItems = Align.Center;
            _expandedHeader.style.flexShrink = 0;
            if (_starAtlasModalStyleSheet == null)
            {
                _expandedHeader.style.minHeight = 44;
                _expandedHeader.style.marginBottom = 8;
                _expandedHeader.style.paddingBottom = 6;
                _expandedHeader.style.paddingLeft = 4;
                _expandedHeader.style.paddingRight = 4;
                _expandedHeader.style.borderBottomWidth = 1f;
                _expandedHeader.style.borderBottomColor = new Color(0.32f, 0.76f, 0.93f, 0.28f);
            }
            _expandedContentHost.Add(_expandedHeader);

            // Bloco esquerdo: medalhão astrolábio + título compacto e legível
            var titleGroup = new VisualElement();
            titleGroup.style.flexDirection = FlexDirection.Row;
            titleGroup.style.alignItems = Align.Center;
            titleGroup.style.flexShrink = 1;
            titleGroup.style.minWidth = 0;
            titleGroup.style.maxWidth = Length.Percent(52f);
            _expandedHeader.Add(titleGroup);

            if (crestEmblemTex != null)
            {
                var emblem = new VisualElement { name = "StarAtlasCrestEmblem" };
                emblem.pickingMode = PickingMode.Ignore;
                emblem.style.width = 36;
                emblem.style.height = 36;
                emblem.style.flexShrink = 0;
                emblem.style.marginRight = 10;
                emblem.style.backgroundImage = new StyleBackground(crestEmblemTex);
                emblem.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                titleGroup.Add(emblem);
            }

            var titleStack = new VisualElement();
            titleStack.style.flexDirection = FlexDirection.Column;
            titleStack.style.flexShrink = 1;
            titleStack.style.minWidth = 0;
            titleGroup.Add(titleStack);

            var title = new Label(LocalizationCatalog.T("ATLAS ESTELAR", "STAR ATLAS"));
            title.pickingMode = PickingMode.Ignore;
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1.00f, 0.878f, 0.459f);
            title.style.whiteSpace = WhiteSpace.NoWrap;
            title.style.paddingLeft = 0; title.style.paddingBottom = 0; title.style.marginBottom = 0;
            titleStack.Add(title);

            var sysLabel = new Label(LocalizationCatalog.T("SISTEMA HÉLIOS-ANU", "HELIOS-ANU SYSTEM"));
            sysLabel.pickingMode = PickingMode.Ignore;
            sysLabel.style.fontSize = 11.5f;
            sysLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            sysLabel.style.color = new Color(0.471f, 0.910f, 1.00f);
            sysLabel.style.whiteSpace = WhiteSpace.NoWrap;
            sysLabel.style.paddingLeft = 0; sysLabel.style.paddingTop = 0; sysLabel.style.paddingBottom = 0;
            sysLabel.style.marginTop = 0; sysLabel.style.marginBottom = 1;
            titleStack.Add(sysLabel);

            var sub = new Label(LocalizationCatalog.T(
                "Roda: zoom · Arrastar · Clique · Duplo: viajar",
                "Wheel: zoom · Drag · Click · Double: travel"));
            sub.pickingMode = PickingMode.Ignore;
            sub.style.fontSize = 10.5f;
            sub.style.color = new Color(0.70f, 0.88f, 1.00f, 0.90f);
            sub.style.marginTop = 0;
            sub.style.paddingLeft = 0;
            sub.style.overflow = Overflow.Hidden;
            sub.style.textOverflow = TextOverflow.Ellipsis;
            sub.style.whiteSpace = WhiteSpace.NoWrap;
            titleStack.Add(sub);

            var headerSpacer = new VisualElement();
            headerSpacer.pickingMode = PickingMode.Ignore;
            headerSpacer.style.flexGrow = 1;
            headerSpacer.style.minWidth = 12;
            _expandedHeader.Add(headerSpacer);

            if (_starMapSun3DStage == null)
                _starMapSun3DStage = new SpaceStarMapSun3DStage();
            _expandedMap = new SpaceUniverseStarMapView(() => _flightCtrl, () => _session, expanded: true, sharedSunStage: _starMapSun3DStage);
            WireStarMapEvents(_expandedMap);

            Button StyledToolBtn(string glyph, string tip, Action onClick)
            {
                var btn = CreateMapIconButton(glyph, tip, onClick);
                btn.AddToClassList("sa-tool-btn");
                btn.AddToClassList("pd-has-art-bg");
                btn.style.unityTextAlign = TextAnchor.MiddleCenter;
                btn.style.whiteSpace = WhiteSpace.NoWrap;
                btn.style.overflow = Overflow.Hidden;
                btn.style.textOverflow = TextOverflow.Ellipsis;
                btn.style.flexShrink = 0;
                if (_starAtlasModalStyleSheet != null)
                {
                    ClearInlineButtonBoxColors(btn);
                    ClearInlineButtonSizingAndSpacing(btn);
                }
                else
                {
                    btn.style.height = 30;
                    btn.style.minWidth = glyph.Length > 1 ? 48 : 32;
                    btn.style.paddingTop = 0;
                    btn.style.paddingBottom = 0;
                    btn.style.paddingLeft = glyph.Length > 1 ? 11 : 0;
                    btn.style.paddingRight = glyph.Length > 1 ? 11 : 0;
                    btn.style.marginLeft = 4;
                    btn.style.fontSize = 11;
                    btn.style.backgroundColor = new Color(0.047f, 0.047f, 0.055f, 0.94f);
                    btn.style.color = new Color(0.886f, 0.949f, 1.00f);
                    SetBorder(btn, 1f, new Color(0.463f, 0.682f, 0.878f, 0.44f));
                    SetRadius(btn, 5f);
                }
                return btn;
            }

            _expandedHeader.Add(StyledToolBtn("-", LocalizationCatalog.T("Afastar", "Zoom out"), () => _expandedMap.ZoomBy(1f / 1.35f)));
            _expandedHeader.Add(StyledToolBtn("+", LocalizationCatalog.T("Aproximar", "Zoom in"), () => _expandedMap.ZoomBy(1.35f)));
            _expandedHeader.Add(StyledToolBtn(LocalizationCatalog.T("NAVE", "SHIP"), LocalizationCatalog.T("Centralizar na Nave-Mãe", "Center on mothership"), () => _expandedMap.CenterOnShip()));
            _expandedHeader.Add(StyledToolBtn(LocalizationCatalog.T("TUDO", "ALL"), LocalizationCatalog.T("Enquadrar sistema", "Fit system"), () => _expandedMap.ResetView()));
            _atlasScaleBtn = StyledToolBtn(LocalizationCatalog.T("REAL", "REAL"), LocalizationCatalog.T("Alternar escala real / esquema legível", "Toggle real scale / readable schema"), OnAtlasScaleToggle);
            _expandedHeader.Add(_atlasScaleBtn);

            var closeBtn = CreateMapIconButton("X", LocalizationCatalog.T("[M] Fechar", "[M] Close"), () => SetStarMapExpanded(false));
            closeBtn.AddToClassList("sa-close-btn");
            closeBtn.AddToClassList("pd-has-art-bg");
            closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            closeBtn.style.whiteSpace = WhiteSpace.NoWrap;
            closeBtn.style.flexShrink = 0;
            if (_starAtlasModalStyleSheet != null)
            {
                ClearInlineButtonBoxColors(closeBtn);
                ClearInlineButtonSizingAndSpacing(closeBtn);
            }
            else
            {
                closeBtn.style.marginLeft = 8;
                closeBtn.style.width = 32;
                closeBtn.style.height = 30;
                closeBtn.style.minWidth = 32;
                closeBtn.style.fontSize = 13;
                closeBtn.style.paddingTop = 0;
                closeBtn.style.paddingBottom = 0;
                closeBtn.style.paddingLeft = 0;
                closeBtn.style.paddingRight = 0;
                closeBtn.style.backgroundColor = new Color(0.424f, 0.078f, 0.118f, 0.94f);
                closeBtn.style.color = new Color(1.00f, 0.941f, 0.933f);
                SetBorder(closeBtn, 1f, new Color(0.922f, 0.722f, 0.361f, 0.80f));
                SetRadius(closeBtn, 5f);
            }
            _expandedHeader.Add(closeBtn);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            _expandedContentHost.Add(body);

            // Viewport interativa do mapa estelar com borda ciano limpa do próprio _expandedMap.Root
            var mapWrap = new VisualElement { name = "StarAtlasViewportWrap" };
            mapWrap.style.position = Position.Relative;
            mapWrap.style.flexGrow = 1;
            mapWrap.style.flexShrink = 1;
            mapWrap.style.minWidth = 0;
            mapWrap.style.marginRight = 12;
            mapWrap.style.paddingLeft = 0; mapWrap.style.paddingRight = 0; mapWrap.style.paddingTop = 0; mapWrap.style.paddingBottom = 0;
            mapWrap.style.overflow = Overflow.Hidden;
            SetRadius(mapWrap, 8);
            _expandedMap.Root.style.flexGrow = 1;
            mapWrap.Add(_expandedMap.Root);
            body.Add(mapWrap);

            _expandedSidePanel = new VisualElement();
            _expandedSidePanel.AddToClassList("sa-side");
            _expandedSidePanel.style.width = 456;
            _expandedSidePanel.style.flexShrink = 0;
            _expandedSidePanel.style.flexDirection = FlexDirection.Column;
            _expandedSidePanel.style.minHeight = 0;
            body.Add(_expandedSidePanel);

            BuildAtlasSideControls(_expandedSidePanel);

            var listHdr = new Label(LocalizationCatalog.T("DESTINOS · DISTÂNCIA · ETA", "DESTINATIONS · DISTANCE · ETA"));
            listHdr.pickingMode = PickingMode.Ignore;
            listHdr.style.fontSize = 10.5f;
            listHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            listHdr.style.color = new Color(0.32f, 0.92f, 1.00f);
            listHdr.style.marginTop = 8;
            listHdr.style.marginBottom = 5;
            listHdr.style.flexShrink = 0;
            _expandedSidePanel.Add(listHdr);

            // CRÍTICO Unity 6 Flexbox: minHeight=0 + flexShrink=1 + overflow=Hidden impede os 26 planetas de vazarem do painel!
            _radarList = new ScrollView(ScrollViewMode.Vertical) { name = "SpaceRadarScrollView" };
            _radarList.style.flexGrow = 1;
            _radarList.style.flexShrink = 1;
            _radarList.style.minHeight = 0;
            _radarList.style.overflow = Overflow.Hidden;
            _expandedSidePanel.Add(_radarList);

            var sideFooter = new VisualElement();
            sideFooter.style.flexShrink = 0;
            sideFooter.style.flexDirection = FlexDirection.Column;
            sideFooter.style.paddingRight = 0;
            sideFooter.style.paddingTop = 6;
            sideFooter.style.paddingBottom = 0;
            _expandedSidePanel.Add(sideFooter);

            _expandedInfoLabel = new Label();
            _expandedInfoLabel.pickingMode = PickingMode.Ignore;
            _expandedInfoLabel.enableRichText = true;
            _expandedInfoLabel.style.fontSize = 11;
            _expandedInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            _expandedInfoLabel.style.color = new Color(0.90f, 0.95f, 1.00f);
            _expandedInfoLabel.style.marginTop = 0;
            _expandedInfoLabel.style.marginBottom = 6;
            _expandedInfoLabel.style.flexShrink = 0;
            sideFooter.Add(_expandedInfoLabel);

            _expandedAutopilotBtn = CreateHudButton(LocalizationCatalog.T("PILOTO AUTOMÁTICO", "AUTOPILOT"), new Color(0.047f, 0.047f, 0.055f, 0.95f));
            _expandedAutopilotBtn.AddToClassList("sa-btn-dark");
            _expandedAutopilotBtn.AddToClassList("pd-has-art-bg");
            _expandedAutopilotBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            _expandedAutopilotBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _expandedAutopilotBtn.style.overflow = Overflow.Hidden;
            _expandedAutopilotBtn.style.textOverflow = TextOverflow.Ellipsis;
            _expandedAutopilotBtn.style.flexShrink = 0;
            if (_starAtlasModalStyleSheet != null)
            {
                ClearInlineButtonBoxColors(_expandedAutopilotBtn);
                ClearInlineButtonSizingAndSpacing(_expandedAutopilotBtn);
                _expandedAutopilotBtn.style.marginTop = 5;
            }
            else
            {
                _expandedAutopilotBtn.style.height = 34;
                _expandedAutopilotBtn.style.marginTop = 5;
                _expandedAutopilotBtn.style.paddingTop = 0;
                _expandedAutopilotBtn.style.paddingBottom = 0;
                _expandedAutopilotBtn.style.paddingLeft = 12;
                _expandedAutopilotBtn.style.paddingRight = 12;
                _expandedAutopilotBtn.style.fontSize = 11.5f;
                _expandedAutopilotBtn.style.color = new Color(0.867f, 0.957f, 1.00f);
                SetBorder(_expandedAutopilotBtn, 1.2f, new Color(0.361f, 0.776f, 0.961f, 0.64f));
                SetRadius(_expandedAutopilotBtn, 6f);
            }
            _expandedAutopilotBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                if (_flightCtrl == null || _flightCtrl.PhysicsWorld == null) return;
                if (_flightCtrl.IsAutopilotEngaged) _flightCtrl.CancelAutopilot();
                else if (_flightCtrl.EngageAutopilotToBody(_flightCtrl.PhysicsWorld.SelectedTargetBodyId) && _starMapExpandedOpen)
                    SetStarMapExpanded(false);
                RefreshNow();
            };
            sideFooter.Add(_expandedAutopilotBtn);

            _expandedWarpBtn = CreateHudButton(LocalizationCatalog.T("[TAB] DOBRA", "[TAB] WARP"), new Color(0.306f, 0.212f, 0.063f, 0.96f));
            _expandedWarpBtn.AddToClassList("sa-btn-gold");
            _expandedWarpBtn.AddToClassList("pd-has-art-bg");
            _expandedWarpBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            _expandedWarpBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _expandedWarpBtn.style.overflow = Overflow.Hidden;
            _expandedWarpBtn.style.textOverflow = TextOverflow.Ellipsis;
            _expandedWarpBtn.style.flexShrink = 0;
            if (_starAtlasModalStyleSheet != null)
            {
                ClearInlineButtonBoxColors(_expandedWarpBtn);
                ClearInlineButtonSizingAndSpacing(_expandedWarpBtn);
                _expandedWarpBtn.style.marginTop = 5;
                _expandedWarpBtn.AddToClassList("sa-warp-ready");
            }
            else
            {
                _expandedWarpBtn.style.height = 38;
                _expandedWarpBtn.style.marginTop = 5;
                _expandedWarpBtn.style.paddingTop = 0;
                _expandedWarpBtn.style.paddingBottom = 0;
                _expandedWarpBtn.style.paddingLeft = 14;
                _expandedWarpBtn.style.paddingRight = 14;
                _expandedWarpBtn.style.fontSize = 12f;
                _expandedWarpBtn.style.color = new Color(1.00f, 0.953f, 0.784f);
                SetBorder(_expandedWarpBtn, 1.5f, new Color(0.980f, 0.839f, 0.463f, 0.94f));
                SetRadius(_expandedWarpBtn, 6f);
            }
            _lastExpandedWarpVisualState = -1;
            _expandedWarpBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                _flightCtrl?.TriggerShipSkill(MothershipSkillId.QuantumWarp);
                RefreshNow();
            };
            sideFooter.Add(_expandedWarpBtn);

            // Moldura fina com cantoneiras douradas em L e filete superior centralizado (sem PNG distorcido)
            var outerFrame = new VisualElement { name = "StarAtlasOuterFrame" };
            outerFrame.pickingMode = PickingMode.Ignore;
            outerFrame.style.position = Position.Absolute;
            outerFrame.style.left = 0;
            outerFrame.style.right = 0;
            outerFrame.style.top = 0;
            outerFrame.style.bottom = 0;

            Color cornerGold = new Color(0.965f, 0.816f, 0.447f, 0.95f);
            VisualElement MakeCorner(string cls, bool left, bool top)
            {
                var c = new VisualElement();
                c.pickingMode = PickingMode.Ignore;
                c.AddToClassList("sa-corner");
                c.AddToClassList(cls);
                if (_starAtlasModalStyleSheet == null)
                {
                    c.style.position = Position.Absolute;
                    c.style.width = 16;
                    c.style.height = 16;
                    if (left) { c.style.left = 0; c.style.borderLeftWidth = 2.5f; c.style.borderLeftColor = cornerGold; }
                    else { c.style.right = 0; c.style.borderRightWidth = 2.5f; c.style.borderRightColor = cornerGold; }
                    if (top) { c.style.top = 0; c.style.borderTopWidth = 2.5f; c.style.borderTopColor = cornerGold; }
                    else { c.style.bottom = 0; c.style.borderBottomWidth = 2.5f; c.style.borderBottomColor = cornerGold; }
                }
                return c;
            }
            outerFrame.Add(MakeCorner("sa-corner-tl", left: true, top: true));
            outerFrame.Add(MakeCorner("sa-corner-tr", left: false, top: true));
            outerFrame.Add(MakeCorner("sa-corner-bl", left: true, top: false));
            outerFrame.Add(MakeCorner("sa-corner-br", left: false, top: false));

            var topAccent = new VisualElement();
            topAccent.pickingMode = PickingMode.Ignore;
            topAccent.AddToClassList("sa-top-accent");
            if (_starAtlasModalStyleSheet == null)
            {
                topAccent.style.position = Position.Absolute;
                topAccent.style.top = 0;
                topAccent.style.left = Length.Percent(50);
                topAccent.style.marginLeft = -120;
                topAccent.style.width = 240;
                topAccent.style.height = 2;
                topAccent.style.backgroundColor = cornerGold;
            }
            outerFrame.Add(topAccent);

            _expandedMapPanel.Add(outerFrame);
            outerFrame.BringToFront();

            ApplyExpandedModalResponsiveLayout();
        }

        private static void ClearInlineButtonBoxColors(Button btn)
        {
            btn.style.backgroundColor = StyleKeyword.Null;
            btn.style.color = StyleKeyword.Null;
            btn.style.borderTopWidth = StyleKeyword.Null;
            btn.style.borderBottomWidth = StyleKeyword.Null;
            btn.style.borderLeftWidth = StyleKeyword.Null;
            btn.style.borderRightWidth = StyleKeyword.Null;
            btn.style.borderTopColor = StyleKeyword.Null;
            btn.style.borderBottomColor = StyleKeyword.Null;
            btn.style.borderLeftColor = StyleKeyword.Null;
            btn.style.borderRightColor = StyleKeyword.Null;
            btn.style.borderTopLeftRadius = StyleKeyword.Null;
            btn.style.borderTopRightRadius = StyleKeyword.Null;
            btn.style.borderBottomLeftRadius = StyleKeyword.Null;
            btn.style.borderBottomRightRadius = StyleKeyword.Null;
        }

        private static void ClearInlineButtonSizingAndSpacing(Button btn)
        {
            btn.style.width = StyleKeyword.Null;
            btn.style.height = StyleKeyword.Null;
            btn.style.minWidth = StyleKeyword.Null;
            btn.style.minHeight = StyleKeyword.Null;
            btn.style.paddingTop = StyleKeyword.Null;
            btn.style.paddingBottom = StyleKeyword.Null;
            btn.style.paddingLeft = StyleKeyword.Null;
            btn.style.paddingRight = StyleKeyword.Null;
            btn.style.marginTop = StyleKeyword.Null;
            btn.style.marginBottom = StyleKeyword.Null;
            btn.style.marginLeft = StyleKeyword.Null;
            btn.style.marginRight = StyleKeyword.Null;
            btn.style.fontSize = StyleKeyword.Null;
        }

        private void ApplyExpandedModalResponsiveLayout()
        {
            if (_expandedMapPanel == null || _expandedSidePanel == null) return;
            float w = _expandedMapPanel.resolvedStyle.width;
            float h = _expandedMapPanel.resolvedStyle.height;
            if (float.IsNaN(w) || w < 100f) w = 1843f;
            if (float.IsNaN(h) || h < 100f) h = 1015f;

            float sideW = Mathf.Clamp(Mathf.Round(w * 0.245f), 348f, 468f);
            _expandedSidePanel.style.width = sideW;

            bool compact = h < 760f || w < 1260f;
            _expandedMapPanel.EnableInClassList("sa-compact", compact);
            if (_starAtlasModalStyleSheet == null)
            {
                if (_expandedContentHost != null)
                {
                    float padX = compact ? 12f : 16f;
                    float padY = compact ? 8f : 12f;
                    _expandedContentHost.style.left = padX;
                    _expandedContentHost.style.right = padX;
                    _expandedContentHost.style.top = padY;
                    _expandedContentHost.style.bottom = padY;
                }
                if (_expandedHeader != null)
                {
                    _expandedHeader.style.minHeight = compact ? 38f : 44f;
                    _expandedHeader.style.marginBottom = compact ? 6f : 8f;
                    _expandedHeader.style.paddingBottom = compact ? 4f : 6f;
                }
            }
        }

        private static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r;
        }

        private static void SetBorder(VisualElement e, float w, Color c)
        {
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
        }

        private void ApplyWarningPillStyle(Color wc, float borderAlpha, string text)
        {
            if (_warningPill == null || _warningPillLbl == null) return;
            if (_warningPill.style.display != DisplayStyle.Flex)
                _warningPill.style.display = DisplayStyle.Flex;
            Color bc = new Color(wc.r, wc.g, wc.b, borderAlpha);
            if (!_hasLastWarningBorder || bc != _lastWarningBorderColor)
            {
                _lastWarningBorderColor = bc;
                _hasLastWarningBorder = true;
                SetBorder(_warningPill, 1.2f, bc);
            }
            if (_warningPillLbl.text != text)
                _warningPillLbl.text = text;
            _warningPillLbl.style.color = wc;
        }

        private string BuildStarMapTargetInfo(SpaceFlightPhysicsWorld pw, bool en, out string pillText)
        {
            pillText = null;
            if (pw == null) return "";
            var ctrl = _flightCtrl;
            string selId = ctrl != null && ctrl.IsAutopilotEngaged ? ctrl.AutopilotTargetBodyId : pw.SelectedTargetBodyId;
            var body = pw.GetBody(selId);
            if (body == null)
                return en ? "<color=#9FD8FF>[SHIFT] hold for cursor · click a planet to fly there</color>"
                          : "<color=#9FD8FF>[SHIFT] segure p/ cursor · clique num planeta para voar até ele</color>";
            string name = AtlasDisplayName(body, en, out string ch);
            string chTxt = string.IsNullOrEmpty(ch) ? "" : $" <color=#FFCC55>{ch}</color>";
            float dist3D = CosmicVec3.Distance(pw.Ship.Position, body.Position);
            float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(dist3D, body.SurfaceRadius));
            int enemies = ctrl != null ? ctrl.CountAliveEnemiesNearPlanet(body.BodyId) : 0;
            string enemyTxt = enemies > 0
                ? (en
                    ? (enemies == 1 ? " · <color=#FF7A82>1 ship in orbit</color>" : $" · <color=#FF7A82>{enemies} ships in orbit</color>")
                    : (enemies == 1 ? " · <color=#FF7A82>1 nave em órbita</color>" : $" · <color=#FF7A82>{enemies} naves em órbita</color>"))
                : "";
            if (ctrl != null && ctrl.IsAutopilotEngaged)
            {
                string eta = FormatEtaSafe(ctrl.AutopilotEtaSeconds);
                string dTxt = UniverseStarMapRules.FormatDistance(ctrl.AutopilotDistanceToArrival, en);
                bool warp = ctrl.AutopilotPhase == SpaceAutopilotPhase.WarpTransit;
                pillText = en
                    ? $"{(warp ? "WARP" : "AUTOPILOT")} → {name.ToUpperInvariant()}{chTxt} · {dTxt} · ETA {eta}  <color=#9FD8FF><size=85%>[WASD/mouse] take over</size></color>"
                    : $"{(warp ? "DOBRA" : "PILOTO AUTOMÁTICO")} → {name.ToUpperInvariant()}{chTxt} · {dTxt} · ETA {eta}  <color=#9FD8FF><size=85%>[WASD/mouse] assumir</size></color>";
                return en
                    ? $"<color=#FFD866>AUTOPILOT</color> → <b>{name}</b>{chTxt}\n{dTxt} · ETA {eta}{enemyTxt} · lands on arrival"
                    : $"<color=#FFD866>PILOTO AUTOMÁTICO</color> → <b>{name}</b>{chTxt}\n{dTxt} · ETA {eta}{enemyTxt} · pousa ao chegar";
            }
            float cruise = Mathf.Max(1f, pw.Ship.MaxNormalSpeed * Mathf.Max(0.15f, pw.Ship.SpeedLimiterRatio));
            string etaIdle = FormatEtaSafe(ComputeAtlasEtaSeconds(pw, body, dist3D, cruise));
            return en
                ? $"TARGET <b>{name}</b>{chTxt} · {UniverseStarMapRules.FormatDistance(alt, true)} · ETA {etaIdle}{enemyTxt}\n<color=#9FD8FF>[SHIFT] cursor · click = autopilot · [M] map · [B] turbo</color>"
                : $"ALVO <b>{name}</b>{chTxt} · {UniverseStarMapRules.FormatDistance(alt, false)} · ETA {etaIdle}{enemyTxt}\n<color=#9FD8FF>[SHIFT] cursor · clique = piloto auto · [M] mapa · [B] turbo</color>";
        }

        private void ApplyAutopilotPillClearance()
        {
            if (_autopilotPill == null || _autopilotPill.style.display != DisplayStyle.Flex || _container == null)
                return;

            float cw = _container.resolvedStyle.width;
            if (float.IsNaN(cw) || cw < 120f) cw = 1920f;
            float radarLeft = cw - 342f;
            var xpDock = GetXpDock();
            bool xpDockVis = xpDock != null && xpDock.style.display != DisplayStyle.None;
            if (xpDockVis)
            {
                float xpRight = 576f;
                float xpBottom = 133f;
                float rw = xpDock.resolvedStyle.width;
                float rh = xpDock.resolvedStyle.height;
                float rl = xpDock.resolvedStyle.left;
                float rt = xpDock.resolvedStyle.top;
                if (!float.IsNaN(rl) && !float.IsNaN(rw) && rw > 20f) xpRight = Mathf.Max(xpRight, rl + rw);
                if (!float.IsNaN(rt) && !float.IsNaN(rh) && rh > 20f) xpBottom = Mathf.Max(xpBottom, rt + rh);

                float safeL = xpRight + 12f;
                float safeR = radarLeft - 12f;
                float safeW = safeR - safeL;
                if (safeW >= 420f)
                {
                    float cappedW = Mathf.Clamp(safeW, 240f, 900f);
                    float autoW = _autopilotPill.resolvedStyle.width;
                    bool fitsCentered = !float.IsNaN(autoW) && autoW > 20f
                        && (cw * 0.5f - autoW * 0.5f >= safeL)
                        && (cw * 0.5f + autoW * 0.5f <= safeR);
                    _autopilotPill.style.top = 52f;
                    _autopilotPill.style.maxWidth = cappedW;
                    _autopilotPill.style.left = fitsCentered
                        ? Length.Percent(50f)
                        : new Length((safeL + safeR) * 0.5f, LengthUnit.Pixel);
                }
                else
                {
                    _autopilotPill.style.top = xpBottom + 8f;
                    _autopilotPill.style.left = Length.Percent(50f);
                    _autopilotPill.style.maxWidth = Mathf.Clamp(cw - 48f, 240f, 900f);
                }
            }
            else
            {
                _autopilotPill.style.top = 52f;
                _autopilotPill.style.left = Length.Percent(50f);
                _autopilotPill.style.maxWidth = Mathf.Clamp(cw - 48f, 240f, 900f);
            }
        }

        private void RefreshStarMaps(SpaceFlightPhysicsWorld pw)
        {
            float dt = Time.unscaledDeltaTime;
            _starMapSun3DStage?.Tick(dt, Time.unscaledTime);
            _compactMap?.Tick(dt);
            if (_starMapExpandedOpen) _expandedMap?.Tick(dt);

            bool en = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string info = BuildStarMapTargetInfo(pw, en, out string pill);
            if (_mapInfoLabel != null) _mapInfoLabel.text = info;
            if (_expandedInfoLabel != null && _starMapExpandedOpen) _expandedInfoLabel.text = info;
            if (_autopilotPill != null)
            {
                bool showPill = !_starMapExpandedOpen && !string.IsNullOrEmpty(pill);
                _autopilotPill.style.display = showPill ? DisplayStyle.Flex : DisplayStyle.None;
                if (showPill)
                {
                    _autopilotPill.text = pill;
                    _autopilotPill.style.opacity = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 3.2f);
                    ApplyAutopilotPillClearance();
                }
            }
            if (_starMapExpandedOpen) RefreshAtlasDetails(pw);
            if (_expandedAutopilotBtn != null && _starMapExpandedOpen && _flightCtrl != null)
            {
                _expandedAutopilotBtn.style.display = _flightCtrl.IsAutopilotEngaged ? DisplayStyle.Flex : DisplayStyle.None;
                _expandedAutopilotBtn.text = _flightCtrl.IsAutopilotEngaged
                    ? LocalizationCatalog.T("DESLIGAR PILOTO AUTOMÁTICO", "DISENGAGE AUTOPILOT")
                    : LocalizationCatalog.T("PILOTO AUTOMÁTICO ATÉ O ALVO", "AUTOPILOT TO TARGET");
            }
            if (_expandedWarpBtn != null && _warpBtn != null && _starMapExpandedOpen)
            {
                if (_expandedWarpBtn.text != _warpBtn.text)
                    _expandedWarpBtn.text = _warpBtn.text;
                var tel = pw != null ? pw.Telemetry : default;
                int warpState = tel.IsDirectionalWarp ? 2 : (tel.WarpActive ? 1 : (tel.IsWarpFuelDepleted ? 3 : 0));
                if (warpState != _lastExpandedWarpVisualState)
                {
                    _lastExpandedWarpVisualState = warpState;
                    if (_starAtlasModalStyleSheet != null)
                    {
                        _expandedWarpBtn.style.unityBackgroundImageTintColor = StyleKeyword.Null;
                        ClearInlineButtonBoxColors(_expandedWarpBtn);
                        _expandedWarpBtn.EnableInClassList("sa-warp-ready", warpState == 0);
                        _expandedWarpBtn.EnableInClassList("sa-warp-active", warpState == 1);
                        _expandedWarpBtn.EnableInClassList("sa-warp-dir", warpState == 2);
                        _expandedWarpBtn.EnableInClassList("sa-warp-depleted", warpState == 3);
                    }
                    else
                    {
                        _expandedWarpBtn.style.unityBackgroundImageTintColor = Color.white;
                        if (warpState == 0)
                        {
                            _expandedWarpBtn.style.backgroundColor = new Color(0.306f, 0.212f, 0.063f, 0.96f);
                            _expandedWarpBtn.style.color = new Color(1.00f, 0.953f, 0.784f);
                            SetBorder(_expandedWarpBtn, 1.5f, new Color(0.980f, 0.839f, 0.463f, 0.94f));
                            SetRadius(_expandedWarpBtn, 6f);
                        }
                        else if (warpState == 2)
                        {
                            _expandedWarpBtn.style.backgroundColor = new Color(0.047f, 0.047f, 0.055f, 0.96f);
                            _expandedWarpBtn.style.color = new Color(0.84f, 0.98f, 1.00f);
                            SetBorder(_expandedWarpBtn, 1.5f, new Color(0.32f, 0.88f, 0.98f, 0.92f));
                            SetRadius(_expandedWarpBtn, 6f);
                        }
                        else if (warpState == 1)
                        {
                            _expandedWarpBtn.style.backgroundColor = new Color(0.490f, 0.118f, 0.141f, 0.96f);
                            _expandedWarpBtn.style.color = new Color(1.00f, 0.90f, 0.88f);
                            SetBorder(_expandedWarpBtn, 1.5f, new Color(1.00f, 0.46f, 0.44f, 0.92f));
                            SetRadius(_expandedWarpBtn, 6f);
                        }
                        else
                        {
                            _expandedWarpBtn.style.backgroundColor = new Color(0.24f, 0.13f, 0.15f, 0.92f);
                            _expandedWarpBtn.style.color = new Color(0.86f, 0.72f, 0.74f);
                            SetBorder(_expandedWarpBtn, 1.5f, new Color(0.62f, 0.34f, 0.36f, 0.72f));
                            SetRadius(_expandedWarpBtn, 6f);
                        }
                    }
                }
            }
        }

        private static Color GetWarpFallbackColor(bool warpActive, bool fuelDepleted)
        {
            return warpActive
                ? new Color(0.72f, 0.18f, 0.20f, 0.96f)
                : (fuelDepleted
                    ? new Color(0.40f, 0.22f, 0.24f, 0.92f)
                    : new Color(0.74f, 0.52f, 0.10f, 0.96f));
        }

        private static VisualElement CreateGlassPanel()
        {
            var el = new VisualElement();
            el.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.90f);
            el.style.borderTopWidth = 1.5f;
            el.style.borderBottomWidth = 1.5f;
            el.style.borderLeftWidth = 1.5f;
            el.style.borderRightWidth = 1.5f;
            Color rim = new Color(0.24f, 0.76f, 0.96f, 0.76f);
            el.style.borderTopColor = rim;
            el.style.borderBottomColor = rim;
            el.style.borderLeftColor = rim;
            el.style.borderRightColor = rim;
            el.style.borderTopLeftRadius = 10;
            el.style.borderTopRightRadius = 10;
            el.style.borderBottomLeftRadius = 10;
            el.style.borderBottomRightRadius = 10;
            return el;
        }

        private static Button CreateHudButton(string text, Color bg)
        {
            var btn = new Button { text = text, focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(btn);
            btn.style.height = 30;
            btn.style.marginTop = 0;
            btn.style.marginBottom = 0;
            btn.style.marginLeft = 0;
            btn.style.marginRight = 0;
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = Color.white;
            btn.style.backgroundColor = bg;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
            btn.style.borderTopWidth = 1f;
            btn.style.borderBottomWidth = 1f;
            btn.style.borderLeftWidth = 1f;
            btn.style.borderRightWidth = 1f;
            Color bCol = new Color(0.42f, 0.86f, 1.00f, 0.72f);
            btn.style.borderTopColor = bCol;
            btn.style.borderBottomColor = bCol;
            btn.style.borderLeftColor = bCol;
            btn.style.borderRightColor = bCol;
            return btn;
        }

        private sealed class TurboTimeDistortionElement : VisualElement
        {
            public float Intensity;
            public float Phase;

            public TurboTimeDistortionElement()
            {
                name = "TurboTimeDistortionCanvas";
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0;
                style.right = 0;
                style.top = 0;
                style.bottom = 0;
                style.display = DisplayStyle.None;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                if (Intensity <= 0.02f) return;
                float w = contentRect.width;
                float h = contentRect.height;
                if (w < 80f || h < 80f) return;

                var p = ctx.painter2D;
                float cx = w * 0.5f;
                float cy = h * 0.46f; // ligeiramente centrado na nave
                float minDim = Mathf.Min(w, h);
                float k = Mathf.Clamp01(Intensity);
                float t = Phase;

                Color cyan = new Color(0.28f, 0.94f, 1.00f, k * 0.24f);
                Color violet = new Color(0.68f, 0.36f, 1.00f, k * 0.19f);
                Color gold = new Color(1.00f, 0.82f, 0.34f, k * 0.16f);

                // 1. Arcos temporais contra-rotativos sutis ao redor da nave (centro 100% livre!)
                float rInner = minDim * (0.20f + 0.015f * Mathf.Sin(t * 2.2f));
                float rOuter = minDim * (0.31f + 0.025f * Mathf.Cos(t * 1.6f));
                for (int i = 0; i < 3; i++)
                {
                    float a0 = i * 120f + t * 34f;
                    p.lineWidth = 1.6f;
                    p.strokeColor = i == 0 ? cyan : violet;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), rInner, a0, a0 + 52f);
                    p.Stroke();

                    float b0 = -t * 22f + i * 120f + 35f;
                    p.lineWidth = 1.2f;
                    p.strokeColor = i == 2 ? gold : cyan;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), rOuter, b0, b0 + 38f);
                    p.Stroke();
                }

                // 2. 12 marcações discretas de relógio/astrolábio temporal na órbita média
                for (int tick = 0; tick < 12; tick++)
                {
                    float a = (tick / 12f) * Mathf.PI * 2f + t * 0.22f;
                    float pulse = 0.55f + 0.45f * Mathf.Sin(t * 4.5f + tick * 0.85f);
                    float r0 = rOuter + 6f;
                    float r1 = r0 + (tick % 3 == 0 ? 14f : 7f);
                    p.lineWidth = tick % 3 == 0 ? 1.5f : 1.0f;
                    p.strokeColor = new Color(
                        tick % 3 == 0 ? gold.r : cyan.r,
                        tick % 3 == 0 ? gold.g : cyan.g,
                        tick % 3 == 0 ? gold.b : cyan.b,
                        k * (tick % 3 == 0 ? 0.22f : 0.12f) * pulse);
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx + Mathf.Cos(a) * r0, cy + Mathf.Sin(a) * r0));
                    p.LineTo(new Vector2(cx + Mathf.Cos(a) * r1, cy + Mathf.Sin(a) * r1));
                    p.Stroke();
                }

                // 3. Linhas finas periféricas de cisalhamento tempo-velocidade saindo das bordas
                float diag = Mathf.Sqrt(w * w + h * h) * 0.5f;
                for (int s = 0; s < 14; s++)
                {
                    float a = (s / 14f) * Mathf.PI * 2f + Mathf.Sin(t * 0.7f + s) * 0.08f;
                    float prog = Mathf.Repeat(t * 1.45f + s * 0.27f, 1f);
                    float startR = Mathf.Lerp(diag * 0.54f, diag * 0.94f, prog);
                    float len = Mathf.Lerp(18f, 64f, prog) * k;
                    float sa = Mathf.Sin(prog * Mathf.PI) * k * 0.22f;
                    p.lineWidth = 1.4f;
                    p.strokeColor = (s % 2 == 0)
                        ? new Color(0.45f, 0.94f, 1.00f, sa)
                        : new Color(0.76f, 0.48f, 1.00f, sa * 0.85f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx + Mathf.Cos(a) * startR, cy + Mathf.Sin(a) * startR));
                    p.LineTo(new Vector2(cx + Mathf.Cos(a) * (startR + len), cy + Mathf.Sin(a) * (startR + len)));
                    p.Stroke();
                }
            }
        }

        private void BuildWormholeCssOverlay()
        {
            var streaksTex = LoadSpaceArt(SpaceFlightWorld3DController.WormholeStreaksTexResource);
            var horizonTex = LoadSpaceArt(SpaceFlightWorld3DController.WormholeHorizonTexResource);

            _turboTimeCanvas = new TurboTimeDistortionElement();
            _container.Add(_turboTimeCanvas);

            _wormholeFxRoot = new VisualElement { name = "SpaceWormholeFxLayer" };
            _wormholeFxRoot.pickingMode = PickingMode.Ignore;
            _wormholeFxRoot.AddToClassList("wormhole-fx-root");
            _container.Add(_wormholeFxRoot);

            _wormholeStreaksPrimary = new VisualElement { name = "WormholeStreaksPrimary" };
            _wormholeStreaksPrimary.pickingMode = PickingMode.Ignore;
            _wormholeStreaksPrimary.AddToClassList("wormhole-streaks-layer");
            if (streaksTex != null)
                _wormholeStreaksPrimary.style.backgroundImage = new StyleBackground(streaksTex);
            _wormholeFxRoot.Add(_wormholeStreaksPrimary);

            _wormholeStreaksSecondary = new VisualElement { name = "WormholeStreaksSecondary" };
            _wormholeStreaksSecondary.pickingMode = PickingMode.Ignore;
            _wormholeStreaksSecondary.AddToClassList("wormhole-streaks-layer-secondary");
            if (streaksTex != null)
                _wormholeStreaksSecondary.style.backgroundImage = new StyleBackground(streaksTex);
            _wormholeFxRoot.Add(_wormholeStreaksSecondary);

            _wormholeChromaticCyan = new VisualElement { name = "WormholeChromaticCyan" };
            _wormholeChromaticCyan.pickingMode = PickingMode.Ignore;
            _wormholeChromaticCyan.AddToClassList("wormhole-chromatic-frame");
            _wormholeFxRoot.Add(_wormholeChromaticCyan);

            _wormholeChromaticViolet = new VisualElement { name = "WormholeChromaticViolet" };
            _wormholeChromaticViolet.pickingMode = PickingMode.Ignore;
            _wormholeChromaticViolet.AddToClassList("wormhole-chromatic-frame-violet");
            _wormholeFxRoot.Add(_wormholeChromaticViolet);

            _wormholePortalPulseEl = new VisualElement { name = "WormholePortalPulse" };
            _wormholePortalPulseEl.pickingMode = PickingMode.Ignore;
            _wormholePortalPulseEl.AddToClassList("wormhole-portal-pulse");
            if (horizonTex != null)
                _wormholePortalPulseEl.style.backgroundImage = new StyleBackground(horizonTex);
            _wormholeFxRoot.Add(_wormholePortalPulseEl);

            _wormholeLightFlashEl = new VisualElement { name = "WormholeLightFlash" };
            _wormholeLightFlashEl.pickingMode = PickingMode.Ignore;
            _wormholeLightFlashEl.AddToClassList("wormhole-light-flash");
            _wormholeFxRoot.Add(_wormholeLightFlashEl);

            _wormholeBannerWrap = new VisualElement { name = "WormholeTelemetryBannerWrap" };
            _wormholeBannerWrap.pickingMode = PickingMode.Ignore;
            _wormholeBannerWrap.AddToClassList("wormhole-banner-wrap");
            _wormholeFxRoot.Add(_wormholeBannerWrap);

            _wormholeBannerCard = new VisualElement { name = "WormholeTelemetryBannerCard" };
            _wormholeBannerCard.pickingMode = PickingMode.Ignore;
            _wormholeBannerCard.AddToClassList("wormhole-banner-card");
            _wormholeBannerWrap.Add(_wormholeBannerCard);

            _wormholeBannerKicker = new Label(LocalizationCatalog.T("BURACO DE MINHOCA · DISTORÇÃO ESPAÇO-TEMPO", "WORMHOLE · SPACETIME DISTORTION"));
            _wormholeBannerKicker.pickingMode = PickingMode.Ignore;
            _wormholeBannerKicker.AddToClassList("wormhole-banner-kicker");
            _wormholeBannerCard.Add(_wormholeBannerKicker);

            _wormholeBannerTitle = new Label(LocalizationCatalog.T("DOBRA DIRECIONAL LIVRE", "FREE DIRECTIONAL WARP"));
            _wormholeBannerTitle.pickingMode = PickingMode.Ignore;
            _wormholeBannerTitle.AddToClassList("wormhole-banner-title");
            _wormholeBannerCard.Add(_wormholeBannerTitle);

            var metaRow = new VisualElement();
            metaRow.pickingMode = PickingMode.Ignore;
            metaRow.AddToClassList("wormhole-banner-meta-row");
            _wormholeBannerCard.Add(metaRow);

            _wormholeBannerMetric = new Label("4.8c · CURVATURA 99.2%");
            _wormholeBannerMetric.pickingMode = PickingMode.Ignore;
            _wormholeBannerMetric.AddToClassList("wormhole-banner-metric");
            metaRow.Add(_wormholeBannerMetric);

            _wormholeBannerHint = new Label("[TAB] ou [X] SAIR");
            _wormholeBannerHint.pickingMode = PickingMode.Ignore;
            _wormholeBannerHint.AddToClassList("wormhole-banner-hint");
            metaRow.Add(_wormholeBannerHint);

            var track = new VisualElement();
            track.pickingMode = PickingMode.Ignore;
            track.AddToClassList("wormhole-curvature-track");
            _wormholeBannerCard.Add(track);

            _wormholeCurvatureFill = new VisualElement { name = "WormholeCurvatureFill" };
            _wormholeCurvatureFill.pickingMode = PickingMode.Ignore;
            _wormholeCurvatureFill.AddToClassList("wormhole-curvature-fill");
            track.Add(_wormholeCurvatureFill);
        }

        private void RefreshWormholeOverlay(SpaceFlightTelemetry tel)
        {
            if (_wormholeFxRoot == null || _flightCtrl == null) return;

            float intensity = _flightCtrl.WormholeVisualIntensity01;
            float flash = _flightCtrl.WormholeLightFlash01;
            float portalPulse = _flightCtrl.WormholePortalPulse01;
            float turbo = _flightCtrl.TurboVisualIntensity01;
            bool active = tel.WarpActive || intensity > 0.01f || flash > 0.01f;

            // Camada periférica sutil de distorção do tempo na visão do usuário durante Turbo (oculta em Dobra total e em repouso)
            if (_turboTimeCanvas != null)
            {
                bool showTurboLens = !active && turbo > 0.02f;
                _turboTimeCanvas.style.display = showTurboLens ? DisplayStyle.Flex : DisplayStyle.None;
                if (showTurboLens)
                {
                    _turboTimeCanvas.Intensity = turbo;
                    _turboTimeCanvas.Phase = Time.unscaledTime;
                    _turboTimeCanvas.MarkDirtyRepaint();
                }
            }

            // Borda cromática ultra-leve durante Turbo mesmo sem Dobra completa
            if (!active)
            {
                if (_wormholeLightFlashEl != null) _wormholeLightFlashEl.style.opacity = 0f;
                if (_wormholePortalPulseEl != null) _wormholePortalPulseEl.style.opacity = 0f;

                bool showTurboEdge = turbo > 0.08f;
                _wormholeFxRoot.EnableInClassList("wormhole-fx-root--active", showTurboEdge);
                _wormholeStreaksPrimary?.EnableInClassList("wormhole-streaks-layer--active", false);
                _wormholeStreaksSecondary?.EnableInClassList("wormhole-streaks-layer-secondary--active", false);
                _wormholeChromaticCyan?.EnableInClassList("wormhole-chromatic-frame--active", showTurboEdge);
                _wormholeChromaticViolet?.EnableInClassList("wormhole-chromatic-frame-violet--active", showTurboEdge);
                _wormholeBannerWrap?.EnableInClassList("wormhole-banner-wrap--active", false);

                if (showTurboEdge)
                {
                    float tt = Time.unscaledTime;
                    if (_wormholeStreaksPrimary != null) _wormholeStreaksPrimary.style.opacity = 0f;
                    if (_wormholeStreaksSecondary != null) _wormholeStreaksSecondary.style.opacity = 0f;
                    if (_wormholeChromaticCyan != null)
                    {
                        _wormholeChromaticCyan.style.translate = new Translate(Mathf.Sin(tt * 14f) * 2.2f * turbo, Mathf.Cos(tt * 11f) * 1.6f * turbo, 0f);
                        _wormholeChromaticCyan.style.opacity = turbo * 0.28f;
                    }
                    if (_wormholeChromaticViolet != null)
                    {
                        _wormholeChromaticViolet.style.translate = new Translate(-Mathf.Sin(tt * 16f) * 2.6f * turbo, -Mathf.Cos(tt * 13f) * 1.8f * turbo, 0f);
                        _wormholeChromaticViolet.style.opacity = turbo * 0.22f;
                    }
                }
                return;
            }

            _wormholeFxRoot.EnableInClassList("wormhole-fx-root--active", active);
            _wormholeStreaksPrimary?.EnableInClassList("wormhole-streaks-layer--active", tel.WarpActive || intensity > 0.12f);
            _wormholeStreaksSecondary?.EnableInClassList("wormhole-streaks-layer-secondary--active", tel.WarpActive || intensity > 0.18f);
            _wormholeChromaticCyan?.EnableInClassList("wormhole-chromatic-frame--active", tel.WarpActive || intensity > 0.10f);
            _wormholeChromaticViolet?.EnableInClassList("wormhole-chromatic-frame-violet--active", tel.WarpActive || intensity > 0.10f);
            _wormholeBannerWrap?.EnableInClassList("wormhole-banner-wrap--active", tel.WarpActive);

            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 14f);

            // Feixes radiais de hipervelocidade girando e pulsando em paralaxe contra-rotativa
            if (_wormholeStreaksPrimary != null)
            {
                float s1 = Mathf.Lerp(0.84f, 1.14f, intensity) + Mathf.Sin(t * 11f) * 0.045f * intensity + flash * 0.22f;
                _wormholeStreaksPrimary.style.scale = new Scale(new Vector3(s1, s1, 1f));
                _wormholeStreaksPrimary.style.rotate = new Rotate(Angle.Degrees((t * 18f) % 360f));
                _wormholeStreaksPrimary.style.opacity = Mathf.Clamp01(intensity * 0.92f + flash * 0.22f);
            }
            if (_wormholeStreaksSecondary != null)
            {
                float s2 = Mathf.Lerp(0.95f, 1.24f, intensity) + Mathf.Cos(t * 9f) * 0.055f * intensity;
                _wormholeStreaksSecondary.style.scale = new Scale(new Vector3(s2, s2, 1f));
                _wormholeStreaksSecondary.style.rotate = new Rotate(Angle.Degrees((-t * 26f) % 360f));
                _wormholeStreaksSecondary.style.opacity = Mathf.Clamp01(intensity * 0.68f);
            }

            // Cisalhamento cromático dinâmico nas bordas da tela
            if (_wormholeChromaticCyan != null)
            {
                float shearX = Mathf.Sin(t * 21f) * 4.5f * intensity;
                float shearY = Mathf.Cos(t * 17f) * 3.5f * intensity;
                _wormholeChromaticCyan.style.translate = new Translate(shearX, shearY, 0f);
                _wormholeChromaticCyan.style.opacity = Mathf.Clamp01(intensity * (0.48f + pulse * 0.35f) + flash * 0.38f);
            }
            if (_wormholeChromaticViolet != null)
            {
                float shearX = -Mathf.Sin(t * 23f) * 5.0f * intensity;
                float shearY = -Mathf.Cos(t * 19f) * 4.0f * intensity;
                _wormholeChromaticViolet.style.translate = new Translate(shearX, shearY, 0f);
                _wormholeChromaticViolet.style.opacity = Mathf.Clamp01(intensity * (0.42f + (1f - pulse) * 0.35f) + flash * 0.30f);
            }

            // Anel central de horizonte de eventos expandindo na entrada/saída
            if (_wormholePortalPulseEl != null)
            {
                float pScale = Mathf.Lerp(2.35f, 0.38f, Mathf.Clamp01(portalPulse));
                _wormholePortalPulseEl.style.scale = new Scale(new Vector3(pScale, pScale, 1f));
                _wormholePortalPulseEl.style.rotate = new Rotate(Angle.Degrees((t * 115f) % 360f));
                _wormholePortalPulseEl.style.opacity = Mathf.Clamp01(portalPulse * 0.78f);
            }

            // "O mundo vira luz": clarão ciano-dourado curto e impactante sem lavar a tela em branco
            if (_wormholeLightFlashEl != null)
            {
                float flashOpacity = Mathf.Pow(Mathf.Clamp01(flash), 1.65f) * 0.52f;
                _wormholeLightFlashEl.style.opacity = flashOpacity;
                bool isBase = !tel.IsDirectionalWarp && _flightCtrl.IsWormholeBaseReturn;
                Color flashTintA = isBase
                    ? new Color(1.00f, 0.86f, 0.44f, 1f)
                    : new Color(0.56f, 0.94f, 1.00f, 1f);
                Color flashTintB = isBase
                    ? new Color(1.00f, 0.97f, 0.84f, 1f)
                    : new Color(0.96f, 0.99f, 1.00f, 1f);
                _wormholeLightFlashEl.style.backgroundColor = Color.Lerp(flashTintA, flashTintB, Mathf.Clamp01(flash * 1.15f));
            }

            // Banner de telemetria relativística (velocidade crescente ao infinito + Combustível de Dobra finito)
            if (tel.WarpActive && _wormholeBannerCard != null)
            {
                bool isDir = tel.IsDirectionalWarp;
                bool isBase = !isDir && _flightCtrl.IsWormholeBaseReturn;
                _wormholeBannerCard.EnableInClassList("wormhole-banner-card--base-return", isBase && !tel.IsWarpFuelLow);
                _wormholeBannerCard.EnableInClassList("wormhole-banner-card--low-fuel", tel.IsWarpFuelLow);

                if (_wormholeBannerKicker != null)
                {
                    _wormholeBannerKicker.text = tel.IsWarpFuelLow
                        ? LocalizationCatalog.T(
                            "ALERTA: COMBUSTÍVEL DE DOBRA BAIXO · COLAPSO IMINENTE",
                            "WARNING: LOW WARP FUEL · WORMHOLE COLLAPSE IMMINENT")
                        : LocalizationCatalog.T(
                            "BURACO DE MINHOCA ATIVO · ACELERAÇÃO INFINITA (∞)",
                            "WORMHOLE ENGAGED · INFINITE ACCELERATION (∞)");
                }
                if (_wormholeBannerTitle != null)
                {
                    if (isDir)
                        _wormholeBannerTitle.text = LocalizationCatalog.T("DOBRA DIRECIONAL LIVRE · RUMO DO PILOTO", "FREE VECTOR WORMHOLE · PILOT HEADING");
                    else if (isBase)
                    {
                        string targetUpper = (tel.TargetPlanetName ?? "").ToUpperInvariant();
                        _wormholeBannerTitle.text = LocalizationCatalog.T($"RETORNO QUÂNTICO · PLANETA BASE ({targetUpper})", $"QUANTUM RETURN · BASE PLANET ({targetUpper})");
                    }
                    else
                        _wormholeBannerTitle.text = LocalizationCatalog.T($"SALTO QUÂNTICO · {(tel.TargetPlanetName ?? "").ToUpperInvariant()}", $"QUANTUM JUMP · {(tel.TargetPlanetName ?? "").ToUpperInvariant()}");
                }
                if (_wormholeBannerMetric != null)
                {
                    float factorC = _flightCtrl.WormholeRelativisticFactorC;
                    string spd = FormatSpaceSpeed(tel.SpeedMetersPerSec);
                    float fuelPct = Mathf.Clamp01(tel.WarpFuel01) * 100f;
                    _wormholeBannerMetric.text = isDir
                        ? $"{spd} ({factorC:0.0}c · ∞)  ·  {LocalizationCatalog.T("COMB.", "FUEL")} {fuelPct:0}%"
                        : $"{spd} ({factorC:0.0}c · ∞)  ·  {FormatSpaceDistance(tel.DistanceToTargetPlanet)}  ·  {LocalizationCatalog.T("COMB.", "FUEL")} {fuelPct:0}%";
                }
                if (_wormholeBannerHint != null)
                {
                    _wormholeBannerHint.text = isDir
                        ? LocalizationCatalog.T("MOUSE/AD: Curvar  ·  [TAB / X] Sair", "MOUSE/AD: Bend  ·  [TAB / X] Exit")
                        : LocalizationCatalog.T("[TAB / X] Interromper Dobra", "[TAB / X] Abort Warp");
                }
                if (_wormholeCurvatureFill != null)
                {
                    float fuelPct = Mathf.Clamp01(tel.WarpFuel01) * 100f;
                    _wormholeCurvatureFill.style.width = Length.Percent(fuelPct);
                    _wormholeCurvatureFill.style.backgroundColor = tel.IsWarpFuelLow
                        ? Color.Lerp(new Color(1.00f, 0.24f, 0.20f, 0.98f), new Color(1.00f, 0.68f, 0.18f, 0.98f), pulse)
                        : Color.Lerp(
                            new Color(0.24f, 0.92f, 1.00f, 0.98f),
                            isBase ? new Color(1.00f, 0.82f, 0.28f, 0.98f) : new Color(0.76f, 0.44f, 1.00f, 0.98f),
                            pulse);
                }
            }
        }

        private void BuildSolarCssOverlay()
        {
            var flareTex = LoadSpaceArt(SpaceFlightWorld3DController.SunCoronaFlareTexResource);

            _solarCssRoot = new VisualElement { name = "SpaceSolarCssLayer" };
            _solarCssRoot.pickingMode = PickingMode.Ignore;
            _solarCssRoot.AddToClassList("solar-css-root");
            _container.Add(_solarCssRoot);

            _solarLensFlareEl = new VisualElement { name = "SolarLensFlareBloom" };
            _solarLensFlareEl.pickingMode = PickingMode.Ignore;
            _solarLensFlareEl.AddToClassList("solar-lens-flare-bloom");
            if (flareTex != null)
                _solarLensFlareEl.style.backgroundImage = new StyleBackground(flareTex);
            _solarCssRoot.Add(_solarLensFlareEl);

            _solarHeatRimOuter = new VisualElement { name = "SolarHeatRimOuter" };
            _solarHeatRimOuter.pickingMode = PickingMode.Ignore;
            _solarHeatRimOuter.AddToClassList("solar-heat-rim-outer");
            _solarCssRoot.Add(_solarHeatRimOuter);

            _solarHeatRimInner = new VisualElement { name = "SolarHeatRimInner" };
            _solarHeatRimInner.pickingMode = PickingMode.Ignore;
            _solarHeatRimInner.AddToClassList("solar-heat-rim-inner");
            _solarCssRoot.Add(_solarHeatRimInner);
        }

        private void RefreshSolarCssOverlay(SpaceFlightTelemetry tel)
        {
            if (_solarCssRoot == null || _flightCtrl == null || _flightCtrl.PhysicsWorld == null) return;

            // Durante o Buraco de Minhoca suprime o brilho solar para não competir com o túnel espaço-tempo
            float wormholeSuppress = 1f - Mathf.Clamp01(_flightCtrl.WormholeVisualIntensity01 * 1.4f);
            if (wormholeSuppress <= 0.02f)
            {
                _solarCssRoot.EnableInClassList("solar-css-root--active", false);
                return;
            }

            var pw = _flightCtrl.PhysicsWorld;
            var sun = pw.Bodies.Count > 0 ? pw.Bodies[0] : null;
            float distSun = sun != null ? CosmicVec3.Distance(pw.Ship.Position, sun.Position) : 9999f;

            // 1. Proximidade térmica do Sol gigante (acende aura âmbar/dourada abaixo de 320 m, intensifica na corona)
            float heatProx = Mathf.Clamp01(1f - (distSun - 95f) / 225f);
            if (tel.IsInSolarHeatZone) heatProx = Mathf.Max(heatProx, 0.85f);

            // 2. Projeção do Sol na tela para brilho anamórfico suave quando olhando na direção da estrela
            float lookGlow = 0f;
            Camera cam = _flightCtrl.FlightCamera;
            if (cam != null && _solarLensFlareEl != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(_flightCtrl.CentralSunWorldPosition);
                if (vp.z > 1f)
                {
                    float dx = vp.x - 0.5f;
                    float dy = vp.y - 0.5f;
                    float edgeDist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (edgeDist < 0.82f)
                    {
                        float centerWeight = Mathf.Clamp01(1f - edgeDist / 0.82f);
                        float distWeight = Mathf.Lerp(0.22f, 0.92f, Mathf.Clamp01(1f - (distSun - 140f) / 2800f));
                        lookGlow = centerWeight * distWeight * wormholeSuppress;

                        float panelW = _container.resolvedStyle.width > 10f ? _container.resolvedStyle.width : 1920f;
                        float panelH = _container.resolvedStyle.height > 10f ? _container.resolvedStyle.height : 1080f;
                        _solarLensFlareEl.style.left = vp.x * panelW;
                        _solarLensFlareEl.style.top = (1f - vp.y) * panelH;
                        float flareScale = Mathf.Lerp(0.68f, 1.55f, Mathf.Clamp01(1f - (distSun - 120f) / 2200f));
                        _solarLensFlareEl.style.scale = new Scale(new Vector3(flareScale, flareScale, 1f));
                        _solarLensFlareEl.style.rotate = new Rotate(Angle.Degrees((Time.unscaledTime * 6.5f) % 360f));
                    }
                }
            }

            bool showAny = (heatProx * wormholeSuppress > 0.02f) || (lookGlow > 0.02f);
            _solarCssRoot.EnableInClassList("solar-css-root--active", showAny);

            float t = Time.unscaledTime;
            float shimmer = 0.86f + 0.14f * Mathf.Sin(t * 4.2f);

            if (_solarLensFlareEl != null)
                _solarLensFlareEl.style.opacity = Mathf.Clamp01(lookGlow * 0.36f * shimmer);

            if (_solarHeatRimOuter != null)
            {
                _solarHeatRimOuter.EnableInClassList("solar-heat-rim-outer--hot", tel.IsInSolarHeatZone);
                _solarHeatRimOuter.style.opacity = Mathf.Clamp01((heatProx * 0.72f + lookGlow * 0.18f) * wormholeSuppress * shimmer);
            }

            if (_solarHeatRimInner != null)
                _solarHeatRimInner.style.opacity = Mathf.Clamp01((heatProx * 0.58f + lookGlow * 0.14f) * wormholeSuppress * (1.0f - (shimmer - 0.86f)));
        }

        private void BuildBlackHoleAndMagneticOverlay()
        {
            _bhMagOverlayRoot = new VisualElement { name = "SpaceBlackHoleAndMagneticLayer" };
            _bhMagOverlayRoot.pickingMode = PickingMode.Ignore;
            _bhMagOverlayRoot.AddToClassList("bh-mag-overlay-root");
            _container.Add(_bhMagOverlayRoot);

            _magStormRimOuter = new VisualElement { name = "SpaceMagneticStormRimOuter" };
            _magStormRimOuter.pickingMode = PickingMode.Ignore;
            _magStormRimOuter.AddToClassList("mag-storm-rim-outer");
            _bhMagOverlayRoot.Add(_magStormRimOuter);

            _magStormRimInner = new VisualElement { name = "SpaceMagneticStormRimInner" };
            _magStormRimInner.pickingMode = PickingMode.Ignore;
            _magStormRimInner.AddToClassList("mag-storm-rim-inner");
            _bhMagOverlayRoot.Add(_magStormRimInner);

            _bhLensVignetteOuter = new VisualElement { name = "SpaceBlackHoleLensOuter" };
            _bhLensVignetteOuter.pickingMode = PickingMode.Ignore;
            _bhLensVignetteOuter.AddToClassList("bh-lens-vignette-outer");
            _bhMagOverlayRoot.Add(_bhLensVignetteOuter);

            _bhLensVignetteInner = new VisualElement { name = "SpaceBlackHoleLensInner" };
            _bhLensVignetteInner.pickingMode = PickingMode.Ignore;
            _bhLensVignetteInner.AddToClassList("bh-lens-vignette-inner");
            _bhMagOverlayRoot.Add(_bhLensVignetteInner);

            _bhEscapeBannerWrap = new VisualElement { name = "SpaceBlackHoleEscapeBanner" };
            _bhEscapeBannerWrap.pickingMode = PickingMode.Ignore;
            _bhEscapeBannerWrap.AddToClassList("bh-escape-banner-wrap");
            _bhMagOverlayRoot.Add(_bhEscapeBannerWrap);

            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("bh-escape-banner-card");
            _bhEscapeBannerWrap.Add(card);

            var kicker = new Label(LocalizationCatalog.T("SINGULARIDADE DETECTADA · ZONA SEM RETORNO", "SINGULARITY DETECTED · POINT OF NO RETURN"))
            {
                pickingMode = PickingMode.Ignore
            };
            kicker.AddToClassList("bh-escape-banner-kicker");
            card.Add(kicker);

            _bhEscapeBannerTitle = new Label(LocalizationCatalog.T("CAMPO GRAVITACIONAL & MAGNÉTICO EXTREMO", "EXTREME GRAVITY & MAGNETIC FIELD"))
            {
                pickingMode = PickingMode.Ignore
            };
            _bhEscapeBannerTitle.AddToClassList("bh-escape-banner-title");
            card.Add(_bhEscapeBannerTitle);

            _bhEscapeBannerSub = new Label(LocalizationCatalog.T("FUGA IMPOSSÍVEL POR MOTORES — ACIONE A DOBRA ESPACIAL [TAB]!", "ENGINES CANNOT ESCAPE — ENGAGE SPACE WARP [TAB]!"))
            {
                pickingMode = PickingMode.Ignore
            };
            _bhEscapeBannerSub.AddToClassList("bh-escape-banner-sub");
            card.Add(_bhEscapeBannerSub);
        }

        private void RefreshBlackHoleAndMagneticOverlay(SpaceFlightTelemetry tel)
        {
            if (_bhMagOverlayRoot == null || _flightCtrl == null) return;

            float wormholeSuppress = 1f - Mathf.Clamp01(_flightCtrl.WormholeVisualIntensity01 * 1.35f);
            bool showMagStorm = !tel.WarpActive && (tel.IsInStrongMagneticField || tel.IsInSolarMagneticStorm);
            bool showBhLens = !tel.WarpActive && tel.IsNearBlackHole;
            bool showEscapeBanner = tel.IsWarpEscapeRequired;

            bool anyVisible = (showMagStorm || showBhLens || showEscapeBanner) && wormholeSuppress > 0.02f;
            _bhMagOverlayRoot.EnableInClassList("bh-mag-overlay-root--active", anyVisible);
            if (!anyVisible)
            {
                _bhEscapeBannerWrap?.EnableInClassList("bh-escape-banner-wrap--visible", false);
                return;
            }

            float t = Time.unscaledTime;
            float magPulse = 0.78f + 0.22f * Mathf.Sin(t * 7.2f);
            float magOp = showMagStorm ? Mathf.Clamp01(tel.MagneticFieldNormalized01 * 0.85f) * wormholeSuppress * magPulse : 0f;

            if (_magStormRimOuter != null)
            {
                _magStormRimOuter.EnableInClassList("mag-storm-rim-outer--solar", tel.IsInSolarMagneticStorm && !tel.IsNearBlackHole);
                _magStormRimOuter.style.opacity = magOp;
            }
            if (_magStormRimInner != null)
                _magStormRimInner.style.opacity = magOp * 0.72f;

            float bhPulse = 0.80f + 0.20f * Mathf.Sin(t * (tel.IsTrappedInBlackHole ? 11.5f : 5.2f));
            float bhOp = showBhLens ? Mathf.Clamp01(tel.BlackHoleCaptureIntensity01) * wormholeSuppress * bhPulse : 0f;
            if (_bhLensVignetteOuter != null)
            {
                _bhLensVignetteOuter.EnableInClassList("bh-lens-vignette-outer--trapped", tel.IsTrappedInBlackHole);
                _bhLensVignetteOuter.style.opacity = bhOp;
            }
            if (_bhLensVignetteInner != null)
                _bhLensVignetteInner.style.opacity = bhOp * (tel.IsTrappedInBlackHole ? 0.88f : 0.42f);

            if (_bhEscapeBannerWrap != null)
            {
                _bhEscapeBannerWrap.EnableInClassList("bh-escape-banner-wrap--visible", showEscapeBanner);
                if (showEscapeBanner)
                {
                    string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                    string bhTitleUpper = (tel.NearestBlackHoleName ?? "").ToUpperInvariant();
                    _bhEscapeBannerTitle.text = LocalizationCatalog.T(
                        $"{bhTitleUpper} · MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0} m/s²",
                        $"{bhTitleUpper} · MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0} m/s²");
                    _bhEscapeBannerSub.text = LocalizationCatalog.T(
                        "FUGA IMPOSSÍVEL POR MOTORES — APERTE [TAB] (DOBRA ESPACIAL) PARA ROMPER A SINGULARIDADE!",
                        "CONVENTIONAL ENGINES TRAPPED — PRESS [TAB] (SPACE WARP) TO BREAK FREE!");
                }
            }
        }

        private void BuildMineBlastCssOverlay()
        {
            _mineBlastFxRoot = new VisualElement { name = "SpaceMineBlastFxLayer" };
            _mineBlastFxRoot.pickingMode = PickingMode.Ignore;
            _mineBlastFxRoot.AddToClassList("mine-blast-fx-root");
            _container.Add(_mineBlastFxRoot);

            _mineBlastVignette = new VisualElement { name = "SpaceMineBlastVignette" };
            _mineBlastVignette.pickingMode = PickingMode.Ignore;
            _mineBlastVignette.AddToClassList("mine-blast-vignette");
            _mineBlastFxRoot.Add(_mineBlastVignette);

            _mineBlastRingOuter = new VisualElement { name = "SpaceMineBlastRingOuter" };
            _mineBlastRingOuter.pickingMode = PickingMode.Ignore;
            _mineBlastRingOuter.AddToClassList("mine-blast-ring-outer");
            _mineBlastFxRoot.Add(_mineBlastRingOuter);

            _mineBlastRingInner = new VisualElement { name = "SpaceMineBlastRingInner" };
            _mineBlastRingInner.pickingMode = PickingMode.Ignore;
            _mineBlastRingInner.AddToClassList("mine-blast-ring-inner");
            _mineBlastFxRoot.Add(_mineBlastRingInner);

            _mineBlastBanner = new VisualElement { name = "SpaceMineBlastBanner" };
            _mineBlastBanner.pickingMode = PickingMode.Ignore;
            _mineBlastBanner.AddToClassList("mine-blast-banner");
            _mineBlastFxRoot.Add(_mineBlastBanner);

            _mineBlastBannerPill = new Label(MultiLanguageTextCatalog.Translate("DETONAÇÃO DE MINA CÓSMICA", GameSettingsManager.CurrentLanguage, "COSMIC MINE DETONATION"));
            _mineBlastBannerPill.pickingMode = PickingMode.Ignore;
            _mineBlastBannerPill.AddToClassList("mine-blast-banner-pill");
            _mineBlastBanner.Add(_mineBlastBannerPill);
        }

        private void RefreshCosmicMineAndExplosionUi()
        {
            if (_flightCtrl == null) return;

            // 1. Controle contextual de Detonação Remota [H] ancorado à esquerda acima do painel de propulsão
            int activeCount = _flightCtrl.ActiveCosmicMineCount;
            int capCount = _flightCtrl.PlayerCapMineCount;
            bool anyAlert = _flightCtrl.AnyCosmicMineInProximityAlert;
            bool showRemote = activeCount > 0;
            if (_mineRemoteDock != null)
            {
                _mineRemoteDock.style.display = showRemote ? DisplayStyle.Flex : DisplayStyle.None;
                _mineRemoteDock.EnableInClassList("mine-remote-dock--alert", anyAlert);
                bool chatOpen = _telCard != null && _telCard.ClassListContains("pd-sp-hud-card--chat-open");
                _mineRemoteDock.EnableInClassList("mine-remote-dock--chat-open", chatOpen);

                if (showRemote != _wasMineRemoteDockVisible)
                {
                    _wasMineRemoteDockVisible = showRemote;
                    SyncPickAreas(_isVisible);
                }

                if (showRemote)
                {
                    for (int i = 0; i < _mineStatusPips.Length; i++)
                    {
                        var pip = _mineStatusPips[i];
                        if (pip == null) continue;
                        bool armed = i < capCount;
                        pip.EnableInClassList("mine-pip--armed", armed && !anyAlert);
                        pip.EnableInClassList("mine-pip--alert", armed && anyAlert);
                    }

                    if (_mineRemoteStatusLbl != null)
                    {
                        int maxMines = SpaceFlightWorld3DController.MaxActiveCosmicMines;
                        string extraSuffix = activeCount > capCount ? $" (+{activeCount - capCount})" : string.Empty;
                        _mineRemoteStatusLbl.text = anyAlert
                            ? LocalizationCatalog.T($"ALERTA DE PROXIMIDADE · {capCount}/{maxMines}{extraSuffix} MINAS",
                                                    $"PROXIMITY ALERT · {capCount}/{maxMines}{extraSuffix} MINES")
                            : LocalizationCatalog.T($"MINAS FLUTUANTES: {capCount}/{maxMines}{extraSuffix}",
                                                    $"FLOATING MINES: {capCount}/{maxMines}{extraSuffix}");
                        _mineRemoteStatusLbl.style.color = anyAlert
                            ? new Color(1.00f, 0.52f, 0.42f, 1f)
                            : new Color(0.58f, 0.92f, 1.00f, 0.96f);
                    }

                    if (_mineRemoteDetonateBtn != null)
                    {
                        _mineRemoteDetonateBtn.text = LocalizationCatalog.T(
                            $"[H] DETONAR ({activeCount})",
                            $"[H] DETONATE ({activeCount})");
                    }
                }
            }

            // 2. Camada CSS/USS orgânica da Explosão Cromática (Vermelho -> Verde -> Roxo -> Roxo Escuro -> Preto Pequeno -> Some)
            if (_mineBlastFxRoot == null) return;
            bool hasExplosion = _flightCtrl.HasActiveMineExplosion;
            bool showBanner = _flightCtrl.LastMineExplosionBannerTimer > 0.01f && !string.IsNullOrEmpty(_flightCtrl.LastMineExplosionBannerText);
            bool anyFx = hasExplosion || showBanner;
            _mineBlastFxRoot.EnableInClassList("mine-blast-fx-root--active", anyFx);

            if (_mineBlastBanner != null)
            {
                _mineBlastBanner.EnableInClassList("mine-blast-banner--active", showBanner);
                if (showBanner && _mineBlastBannerPill != null)
                {
                    _mineBlastBannerPill.text = MultiLanguageTextCatalog.Translate(_flightCtrl.LastMineExplosionBannerText, GameSettingsManager.CurrentLanguage);
                    Color bannerCol = hasExplosion
                        ? SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(_flightCtrl.LatestMineExplosionProgress01)
                        : new Color(0.74f, 0.25f, 1.00f, 1f);
                    Color pillRim = Color.Lerp(bannerCol, new Color(0.78f, 0.34f, 1.00f, 1f), 0.35f);
                    pillRim.a = 0.95f;
                    _mineBlastBannerPill.style.borderTopColor = pillRim;
                    _mineBlastBannerPill.style.borderBottomColor = pillRim;
                    _mineBlastBannerPill.style.borderLeftColor = pillRim;
                    _mineBlastBannerPill.style.borderRightColor = pillRim;
                }
            }

            if (!hasExplosion)
            {
                if (_mineBlastVignette != null) _mineBlastVignette.style.opacity = 0f;
                if (_mineBlastRingOuter != null) _mineBlastRingOuter.style.opacity = 0f;
                if (_mineBlastRingInner != null) _mineBlastRingInner.style.opacity = 0f;
                return;
            }

            float p = Mathf.Clamp01(_flightCtrl.LatestMineExplosionProgress01);
            float t = Time.unscaledTime;
            Color colNow = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(p);
            Color colLead = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(Mathf.Clamp01(p + 0.14f));

            // Projeta o ponto da explosão 3D na tela (fallback seguro para o centro do cockpit)
            float panelW = _container.resolvedStyle.width > 10f ? _container.resolvedStyle.width : 1920f;
            float panelH = _container.resolvedStyle.height > 10f ? _container.resolvedStyle.height : 1080f;
            Vector2 blastCenter = new Vector2(panelW * 0.5f, panelH * 0.46f);
            Camera cam = _flightCtrl.FlightCamera;
            if (cam != null && TryProjectWorldToPanel(cam, _flightCtrl.LatestMineExplosionWorldPos, out Vector2 projected))
                blastCenter = projected;

            // Oscilação orgânica suave (evita sensação mecânica/robótica!)
            float organicWave = 1f + Mathf.Sin(t * 21f + p * 14f) * 0.045f + Mathf.Cos(t * 13f) * 0.03f;

            // Vinheta periférica cromática (pulsa forte em Vermelho/Verde/Roxo e dissolve suavemente no Roxo Escuro -> Preto)
            if (_mineBlastVignette != null)
            {
                float vigAlpha = p < 0.72f
                    ? Mathf.Sin(Mathf.Clamp01(p / 0.72f) * Mathf.PI) * 0.56f
                    : Mathf.Lerp(0.18f, 0f, (p - 0.72f) / 0.28f);
                Color vigCol = new Color(colNow.r, colNow.g, colNow.b, Mathf.Clamp01(vigAlpha * 1.15f));
                _mineBlastVignette.style.borderTopColor = vigCol;
                _mineBlastVignette.style.borderBottomColor = vigCol;
                _mineBlastVignette.style.borderLeftColor = vigCol;
                _mineBlastVignette.style.borderRightColor = vigCol;
                _mineBlastVignette.style.opacity = Mathf.Clamp01(vigAlpha * organicWave);
            }

            // Onda externa expansiva: Vermelho -> Verde -> Roxo -> dissipa no Roxo Escuro
            if (_mineBlastRingOuter != null)
            {
                float outerExpand = Mathf.Lerp(0.20f, 1.92f, 1f - Mathf.Pow(1f - p, 2.3f)) * organicWave;
                float outerOpacity = p < 0.78f
                    ? Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(p / 0.78f) * Mathf.PI) * 0.74f)
                    : 0f;
                Color outerRim = new Color(colNow.r, colNow.g, colNow.b, 0.90f);
                _mineBlastRingOuter.style.left = blastCenter.x;
                _mineBlastRingOuter.style.top = blastCenter.y;
                _mineBlastRingOuter.style.scale = new Scale(new Vector3(outerExpand, outerExpand * (0.94f + 0.06f * Mathf.Sin(t * 16f)), 1f));
                _mineBlastRingOuter.style.rotate = new Rotate(Angle.Degrees((p * 110f + t * 28f) % 360f));
                _mineBlastRingOuter.style.borderTopColor = outerRim;
                _mineBlastRingOuter.style.borderBottomColor = outerRim;
                _mineBlastRingOuter.style.borderLeftColor = outerRim;
                _mineBlastRingOuter.style.borderRightColor = outerRim;
                _mineBlastRingOuter.style.opacity = outerOpacity;
            }

            // Núcleo interno orgânico: expande (Vermelho -> Verde -> Roxo), contrai (Roxo Escuro) em bolinha PRETA pequena e some!
            if (_mineBlastRingInner != null)
            {
                float innerScale;
                if (p < 0.44f)
                {
                    float u = p / 0.44f;
                    innerScale = Mathf.Lerp(0.16f, 1.18f, Mathf.Sin(u * Mathf.PI * 0.5f));
                }
                else if (p < 0.84f)
                {
                    float u = (p - 0.44f) / 0.40f;
                    innerScale = Mathf.Lerp(1.18f, 0.14f, u * u);
                }
                else
                {
                    float u = (p - 0.84f) / 0.16f;
                    innerScale = Mathf.Lerp(0.14f, 0.03f, u);
                }

                float innerOpacity = p < 0.88f
                    ? Mathf.Clamp01(Mathf.SmoothStep(0f, 0.10f, p) * 0.84f)
                    : Mathf.Lerp(0.84f, 0f, (p - 0.88f) / 0.12f);

                // No colapso (Roxo Escuro -> Preto Pequeno), o miolo enche de preto profundo antes de evaporar
                float blackFillA = p < 0.60f
                    ? 0.06f
                    : (p < 0.90f
                        ? Mathf.Lerp(0.18f, 0.94f, (p - 0.60f) / 0.30f)
                        : Mathf.Lerp(0.94f, 0f, (p - 0.90f) / 0.10f));
                Color innerFill = Color.Lerp(
                    new Color(colLead.r * 0.25f, colLead.g * 0.25f, colLead.b * 0.25f, blackFillA),
                    new Color(0.015f, 0.005f, 0.025f, blackFillA),
                    Mathf.SmoothStep(0.55f, 0.85f, p));

                Color innerRim = new Color(colLead.r, colLead.g, colLead.b, Mathf.Lerp(0.92f, 0.45f, Mathf.SmoothStep(0.75f, 1.0f, p)));
                _mineBlastRingInner.style.left = blastCenter.x;
                _mineBlastRingInner.style.top = blastCenter.y;
                _mineBlastRingInner.style.scale = new Scale(new Vector3(innerScale * organicWave, innerScale / organicWave, 1f));
                _mineBlastRingInner.style.rotate = new Rotate(Angle.Degrees((-p * 140f - t * 36f) % 360f));
                _mineBlastRingInner.style.backgroundColor = innerFill;
                _mineBlastRingInner.style.borderTopColor = innerRim;
                _mineBlastRingInner.style.borderBottomColor = innerRim;
                _mineBlastRingInner.style.borderLeftColor = innerRim;
                _mineBlastRingInner.style.borderRightColor = innerRim;
                _mineBlastRingInner.style.opacity = innerOpacity;
            }
        }

        private sealed class MissileLockRingElement : VisualElement
        {
            public float Progress01;

            public MissileLockRingElement()
            {
                name = "SpaceMissileLockProgressRing";
                pickingMode = PickingMode.Ignore;
                AddToClassList("missile-lock-ring-canvas");
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                if (w < 24f || h < 24f) return;

                float k = Mathf.Clamp01(Progress01);
                var p = ctx.painter2D;
                float cx = w * 0.5f;
                float cy = h * 0.5f;
                float r = Mathf.Min(w, h) * 0.41f;

                p.lineCap = LineCap.Round;
                p.lineWidth = 2.0f;
                p.strokeColor = new Color(1.00f, 0.78f, 0.28f, 0.22f);
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), r, 0f, 360f);
                p.Stroke();

                if (k <= 0.01f) return;
                p.lineWidth = 3.2f;
                p.strokeColor = Color.Lerp(
                    new Color(1.00f, 0.76f, 0.24f, 0.94f),
                    new Color(1.00f, 0.94f, 0.56f, 1.00f),
                    k);
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), r, -90f, -90f + 360f * k);
                p.Stroke();
            }
        }

        private void BuildRwrIncomingLockOverlay()
        {
            _rwrVignetteTex = LoadSpaceArt(RwrWarningVignetteArtResource);
            _rwrIconTex = LoadSpaceArt(RwrWarningIconResource);

            _rwrFxRoot = new VisualElement { name = "SpaceRwrLockWarningLayer" };
            _rwrFxRoot.pickingMode = PickingMode.Ignore;
            _rwrFxRoot.AddToClassList("rwr-lock-overlay-root");
            _rwrFxRoot.style.display = DisplayStyle.None;
            _container.Add(_rwrFxRoot);

            _rwrVignetteImg = new Image
            {
                name = "SpaceRwrWarningVignette",
                image = _rwrVignetteTex,
                scaleMode = ScaleMode.StretchToFill
            };
            _rwrVignetteImg.pickingMode = PickingMode.Ignore;
            _rwrVignetteImg.AddToClassList("rwr-lock-vignette");
            _rwrFxRoot.Add(_rwrVignetteImg);

            _rwrBanner = new VisualElement { name = "SpaceRwrWarningBanner" };
            _rwrBanner.pickingMode = PickingMode.Ignore;
            _rwrBanner.AddToClassList("rwr-lock-banner");
            _rwrFxRoot.Add(_rwrBanner);

            _rwrBannerIcon = new Image
            {
                name = "SpaceRwrWarningIcon",
                image = _rwrIconTex,
                scaleMode = ScaleMode.ScaleToFit
            };
            _rwrBannerIcon.pickingMode = PickingMode.Ignore;
            _rwrBannerIcon.AddToClassList("rwr-lock-banner-icon");
            _rwrBanner.Add(_rwrBannerIcon);

            _rwrBannerLbl = new Label(LocalizationCatalog.T("ALERTA: VOCÊ ESTÁ NA MIRA!", "LOCK-ON WARNING!", GameSettingsManager.CurrentLanguage))
            {
                name = "SpaceRwrWarningLabel",
                pickingMode = PickingMode.Ignore
            };
            _rwrBannerLbl.AddToClassList("rwr-lock-banner-text");
            _rwrBanner.Add(_rwrBannerLbl);
        }

        private void RefreshRwrIncomingLockOverlay()
        {
            if (_rwrFxRoot == null) return;

            bool rwrActive = _flightCtrl != null
                && _isVisible
                && !_starMapExpandedOpen
                && !_flightCtrl.IsSpaceShipDead
                && _flightCtrl.IsIncomingRemotePlayerLockActive;

            _rwrFxRoot.EnableInClassList("rwr-lock-overlay-root--active", rwrActive);
            if (!rwrActive)
            {
                if (_rwrVignetteImg != null) _rwrVignetteImg.style.opacity = 0f;
                if (_rwrBanner != null) _rwrBanner.style.opacity = 0f;
                _rwrBanner?.EnableInClassList("rwr-lock-banner--active", false);
                _rwrBanner?.EnableInClassList("rwr-lock-banner--launched", false);
                _rwrFxRoot.style.display = DisplayStyle.None;
                return;
            }
            _rwrFxRoot.style.display = DisplayStyle.Flex;

            if (_rwrVignetteTex == null)
            {
                _rwrVignetteTex = LoadSpaceArt(RwrWarningVignetteArtResource);
                if (_rwrVignetteImg != null && _rwrVignetteTex != null)
                    _rwrVignetteImg.image = _rwrVignetteTex;
            }
            if (_rwrIconTex == null)
            {
                _rwrIconTex = LoadSpaceArt(RwrWarningIconResource);
                if (_rwrBannerIcon != null && _rwrIconTex != null)
                    _rwrBannerIcon.image = _rwrIconTex;
            }

            bool launched = _flightCtrl.IncomingRemotePlayerMissileLaunched;
            float pulseSpeed = launched ? 10.0f : 5.2f;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);

            if (_rwrVignetteImg != null)
                _rwrVignetteImg.style.opacity = Mathf.Lerp(0.14f, 0.56f, wave);

            if (_rwrBanner != null)
            {
                _rwrBanner.EnableInClassList("rwr-lock-banner--active", true);
                _rwrBanner.EnableInClassList("rwr-lock-banner--launched", launched);
                _rwrBanner.style.opacity = Mathf.Lerp(0.76f, 1.00f, wave);
            }
            if (_rwrBannerLbl != null)
            {
                var rwrLang = GameSettingsManager.CurrentLanguage;
                _rwrBannerLbl.text = launched
                    ? LocalizationCatalog.T("MÍSSIL INIMIGO A CAMINHO!", "MISSILE INCOMING!", rwrLang)
                    : LocalizationCatalog.T("ALERTA: VOCÊ ESTÁ NA MIRA!", "LOCK-ON WARNING!", rwrLang);
            }
        }

        private void BuildShipCollisionFlashOverlay()
        {
            _shipCollisionFlashBorder = new VisualElement
            {
                name = "SpaceShipCollisionFlashBorder",
                pickingMode = PickingMode.Ignore
            };
            _shipCollisionFlashBorder.style.position = Position.Absolute;
            _shipCollisionFlashBorder.style.left = 0;
            _shipCollisionFlashBorder.style.right = 0;
            _shipCollisionFlashBorder.style.top = 0;
            _shipCollisionFlashBorder.style.bottom = 0;
            _shipCollisionFlashBorder.style.opacity = 0f;
            _shipCollisionFlashBorder.style.display = DisplayStyle.None;
            _shipCollisionFlashBorder.style.backgroundColor = new Color(220f / 255f, 42f / 255f, 34f / 255f, 0.11f);
            SetBorder(_shipCollisionFlashBorder, 0f, Color.clear);
            _container.Add(_shipCollisionFlashBorder);
        }

        private void RefreshShipCollisionFlashOverlay()
        {
            if (_shipCollisionFlashBorder == null) return;
            float timer = (_flightCtrl != null && _isVisible && !_starMapExpandedOpen && !_flightCtrl.IsSpaceShipDead)
                ? _flightCtrl.ShipCollisionFlashTimer
                : 0f;
            if (timer <= 0f)
            {
                if (_shipCollisionFlashActive)
                {
                    _shipCollisionFlashActive = false;
                    _shipCollisionFlashBorder.style.opacity = 0f;
                    _shipCollisionFlashBorder.style.display = DisplayStyle.None;
                }
                return;
            }

            _shipCollisionFlashActive = true;
            if (_shipCollisionFlashBorder.style.display != DisplayStyle.Flex)
                _shipCollisionFlashBorder.style.display = DisplayStyle.Flex;

            float t01 = Mathf.Clamp01(timer / 1.15f);
            float fade = Mathf.Pow(t01, 0.85f);
            float pulse = 0.84f + 0.16f * Mathf.Sin(Time.unscaledTime * 18f);
            float intensity = Mathf.Clamp01(fade * pulse);
            float borderWidth = Mathf.Lerp(5f, 22f, fade);

            Color crimson = new Color(220f / 255f, 42f / 255f, 34f / 255f, 0.80f);
            Color amber = new Color(1.00f, 0.56f, 0.20f, 0.88f);
            Color rim = Color.Lerp(crimson, amber, t01 * 0.28f);
            SetBorder(_shipCollisionFlashBorder, borderWidth, rim);
            _shipCollisionFlashBorder.style.opacity = intensity;
        }

        private void RefreshDynamicLanguageChrome(GameLanguage lang)
        {
            if (_fleetOrderBtns != null && _fleetOrderBtns.Length >= 3)
            {
                if (_fleetOrderBtns[0] != null)
                    _fleetOrderBtns[0].text = LocalizationCatalog.T("[F1] FOGO", "[F1] FOCUS", lang);
                if (_fleetOrderBtns[1] != null)
                    _fleetOrderBtns[1].text = LocalizationCatalog.T("[F2] ESCOLTA", "[F2] ESCORT", lang);
                if (_fleetOrderBtns[2] != null)
                    _fleetOrderBtns[2].text = LocalizationCatalog.T("[F3] ATAQUE", "[F3] ATTACK", lang);
            }
            if (_bountiesTitleLbl != null)
                _bountiesTitleLbl.text = LocalizationCatalog.T("CONTRATOS ESPACIAIS [J]", "SPACE BOUNTIES [J]", lang);
            if (_bountiesRefreshBtn != null)
                _bountiesRefreshBtn.text = LocalizationCatalog.T("ATUALIZAR", "REFRESH", lang);
            if (_shipSwapTitleLbl != null)
                _shipSwapTitleLbl.text = LocalizationCatalog.T("TROCA RÁPIDA DE NAVE", "QUICK SHIP SWAP", lang);
            if (_cosmicActSummaryRetryBtn != null)
                _cosmicActSummaryRetryBtn.text = LocalizationCatalog.T("TENTAR NOVAMENTE", "RETRY ACT", lang);
            if (_cosmicActSummaryMothershipBtn != null)
                _cosmicActSummaryMothershipBtn.text = LocalizationCatalog.T("VOLTAR À NAVE-MÃE", "RETURN TO MOTHERSHIP", lang);
            if (_cosmicActSummaryFlyBtn != null)
            {
                bool en = !LocalizationCatalog.IsPortuguese(lang);
                if (_lastCosmicActSummary != null && _lastCosmicActSummary.Victory && !string.IsNullOrEmpty(_lastCosmicActSummary.RevealedPlanetId))
                {
                    string destName = en ? _lastCosmicActSummary.RevealedPlanetNameEn : _lastCosmicActSummary.RevealedPlanetNamePt;
                    string labelDest = string.IsNullOrEmpty(destName) ? _lastCosmicActSummary.RevealedPlanetId : destName.ToUpperInvariant();
                    _cosmicActSummaryFlyBtn.text = en ? $"FLY TO {labelDest}" : $"VOAR PARA {labelDest}";
                }
                else
                {
                    _cosmicActSummaryFlyBtn.text = LocalizationCatalog.T("VOAR PARA PLANETA", "FLY TO PLANET", lang);
                }
            }
            if (_cosmicActSummaryOpen && _lastCosmicActSummary != null)
                HandleCosmicActSummaryReady(_lastCosmicActSummary);
            if (_bountiesDrawerOpen)
                RefreshBountiesDrawer();
            if (_shipSwapDrawerOpen)
                RefreshShipSwapDrawer();
            RefreshLootToastLanguage(lang);
        }

        private void BuildSpaceLootToastStrip()
        {
            if (_container == null) return;
            _lootToastStrip = new VisualElement { name = "SpaceLootToBagStrip", pickingMode = PickingMode.Ignore };
            _lootToastStrip.style.position = Position.Absolute;
            _lootToastStrip.style.right = 18;
            _lootToastStrip.style.top = 430;
            _lootToastStrip.style.width = 296;
            _lootToastStrip.style.maxHeight = 140;
            _lootToastStrip.style.flexDirection = FlexDirection.Column;
            _lootToastStrip.style.overflow = Overflow.Hidden;
            _lootToastStrip.style.paddingLeft = 8;
            _lootToastStrip.style.paddingRight = 8;
            _lootToastStrip.style.paddingTop = 5;
            _lootToastStrip.style.paddingBottom = 5;
            _lootToastStrip.style.backgroundColor = new Color(0.032f, 0.032f, 0.038f, 0.90f);
            SetRadius(_lootToastStrip, 7f);
            SetBorder(_lootToastStrip, 1f, new Color(0.86f, 0.72f, 0.34f, 0.45f));
            _lootToastStrip.style.display = DisplayStyle.None;
            _container.Add(_lootToastStrip);

            var hdrRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hdrRow.style.flexDirection = FlexDirection.Row;
            hdrRow.style.alignItems = Align.Center;
            hdrRow.style.marginBottom = 3;
            hdrRow.style.flexShrink = 0;

            var bagIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/Tabs/tab_inventory_icon", 12f, "loot_strip_bag_icon");
            if (bagIcon != null)
            {
                bagIcon.pickingMode = PickingMode.Ignore;
                bagIcon.style.marginRight = 5;
                bagIcon.style.flexShrink = 0;
                hdrRow.Add(bagIcon);
            }

            _lootToastHeaderLbl = new Label(SpaceLootLocalizationCatalog.FormatDirectToBagHeader(GameSettingsManager.CurrentLanguage))
            {
                name = "SpaceLootStripHeader",
                pickingMode = PickingMode.Ignore
            };
            _lootToastHeaderLbl.style.fontSize = 8.5f;
            _lootToastHeaderLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lootToastHeaderLbl.style.color = new Color(0.98f, 0.86f, 0.48f);
            _lootToastHeaderLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _lootToastHeaderLbl.style.overflow = Overflow.Hidden;
            _lootToastHeaderLbl.style.textOverflow = TextOverflow.Ellipsis;
            _lootToastHeaderLbl.style.flexGrow = 1;
            _lootToastHeaderLbl.style.minWidth = 0;
            hdrRow.Add(_lootToastHeaderLbl);
            _lootToastStrip.Add(hdrRow);

            _lootToastItemsRoot = new VisualElement { name = "SpaceLootStripItems", pickingMode = PickingMode.Ignore };
            _lootToastItemsRoot.style.flexDirection = FlexDirection.Column;
            _lootToastItemsRoot.style.flexShrink = 0;
            _lootToastStrip.Add(_lootToastItemsRoot);
        }

        /// <summary>
        /// Exibe cartões compactos de saque espacial enviado direto para a mochila (canto direito y:430..570,
        /// PickingMode.Ignore, até 4 itens empilhados, fade em ~4.2s, PNGs reais sem Unicode e suporte a 7 idiomas).
        /// </summary>
        public void NotifySpaceLootToBag(IReadOnlyList<SpaceLootGrantEntry> entries, string sourceDisplayName)
        {
            if (!_isVisible || entries == null || entries.Count == 0) return;
            EnsureBuilt();
            if (_lootToastStrip == null || _lootToastItemsRoot == null) return;

            var lang = GameSettingsManager.CurrentLanguage;
            _lastLootSourceName = string.IsNullOrWhiteSpace(sourceDisplayName) ? string.Empty : sourceDisplayName.Trim();
            UpdateLootToastHeader(lang);

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId)) continue;
                if (entry.AddedToBackpack <= 0 && entry.RoutedToOverflow <= 0) continue;

                while (_lootToastItems.Count >= MaxVisibleSpaceLootToasts)
                {
                    var oldest = _lootToastItems[0];
                    oldest.Root?.RemoveFromHierarchy();
                    _lootToastItems.RemoveAt(0);
                }

                var toast = CreateSpaceLootToastItem(entry, lang);
                _lootToastItems.Add(toast);
                _lootToastItemsRoot.Insert(0, toast.Root);
            }

            if (_lootToastItems.Count > 0 && !_starMapExpandedOpen)
                _lootToastStrip.style.display = DisplayStyle.Flex;
        }

        private void UpdateLootToastHeader(GameLanguage lang)
        {
            _lastLootHeaderLang = lang;
            if (_lootToastHeaderLbl == null) return;
            string header = SpaceLootLocalizationCatalog.FormatDirectToBagHeader(lang);
            _lootToastHeaderLbl.text = string.IsNullOrEmpty(_lastLootSourceName)
                ? header
                : $"{header} · {_lastLootSourceName}";
        }

        private void RefreshLootToastLanguage(GameLanguage lang)
        {
            if (_lootToastHeaderLbl != null && lang != _lastLootHeaderLang)
                UpdateLootToastHeader(lang);
            for (int i = 0; i < _lootToastItems.Count; i++)
            {
                var t = _lootToastItems[i];
                if (t == null || t.BuiltLang == lang || t.Entry == null) continue;
                t.BuiltLang = lang;
                PopulateSpaceLootToastLabels(t, lang);
            }
        }

        private SpaceLootToastItem CreateSpaceLootToastItem(SpaceLootGrantEntry entry, GameLanguage lang)
        {
            bool hasOverflow = entry.RoutedToOverflow > 0;
            Color accent = hasOverflow
                ? new Color(0.95f, 0.64f, 0.22f, 0.90f)
                : (entry.IsBossUnique
                    ? new Color(0.98f, 0.80f, 0.30f, 0.92f)
                    : (entry.IsBlueprint
                        ? new Color(0.32f, 0.86f, 0.98f, 0.90f)
                        : ResolveSpaceLootQualityColor(entry.Quality)));

            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 26;
            row.style.marginBottom = 2;
            row.style.paddingLeft = 5;
            row.style.paddingRight = 5;
            row.style.backgroundColor = new Color(0.055f, 0.055f, 0.062f, 0.94f);
            row.style.flexShrink = 0;
            SetRadius(row, 4f);
            SetBorder(row, 1f, new Color(accent.r, accent.g, accent.b, 0.65f));

            var iconTex = ResolveSpaceLootIcon(entry);
            var iconImg = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            iconImg.style.width = 18;
            iconImg.style.height = 18;
            iconImg.style.marginRight = 6;
            iconImg.style.flexShrink = 0;
            row.Add(iconImg);

            var nameLbl = new Label { pickingMode = PickingMode.Ignore };
            nameLbl.style.fontSize = 9.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = hasOverflow
                ? new Color(1.00f, 0.90f, 0.72f)
                : (entry.IsBossUnique
                    ? new Color(1.00f, 0.90f, 0.46f)
                    : (entry.IsBlueprint ? new Color(0.68f, 0.96f, 1.00f) : new Color(0.92f, 0.95f, 0.98f)));
            nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
            nameLbl.style.overflow = Overflow.Hidden;
            nameLbl.style.textOverflow = TextOverflow.Ellipsis;
            nameLbl.style.flexGrow = 1;
            nameLbl.style.flexShrink = 1;
            nameLbl.style.minWidth = 0;
            row.Add(nameLbl);

            var statusLbl = new Label { pickingMode = PickingMode.Ignore };
            statusLbl.style.fontSize = 9f;
            statusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusLbl.style.color = new Color(0.48f, 0.96f, 0.72f);
            statusLbl.style.flexShrink = 0;
            statusLbl.style.marginLeft = 5;
            statusLbl.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(statusLbl);

            var overflowBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            overflowBadge.style.flexDirection = FlexDirection.Row;
            overflowBadge.style.alignItems = Align.Center;
            overflowBadge.style.flexShrink = 0;
            overflowBadge.style.marginLeft = 5;
            overflowBadge.style.paddingLeft = 4;
            overflowBadge.style.paddingRight = 4;
            overflowBadge.style.height = 17;
            overflowBadge.style.backgroundColor = new Color(0.068f, 0.055f, 0.030f, 0.96f);
            SetRadius(overflowBadge, 3f);
            SetBorder(overflowBadge, 1f, new Color(0.96f, 0.64f, 0.20f, 0.85f));
            var warnIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/SpaceCombat/Icons/icon_space_warp_alert", 11f, "loot_overflow_icon");
            if (warnIcon != null)
            {
                warnIcon.pickingMode = PickingMode.Ignore;
                warnIcon.style.marginRight = 3;
                overflowBadge.Add(warnIcon);
            }
            var overflowLbl = new Label { pickingMode = PickingMode.Ignore };
            overflowLbl.style.fontSize = 8.5f;
            overflowLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            overflowLbl.style.color = new Color(1.00f, 0.78f, 0.34f);
            overflowLbl.style.whiteSpace = WhiteSpace.NoWrap;
            overflowBadge.Add(overflowLbl);
            overflowBadge.style.display = hasOverflow ? DisplayStyle.Flex : DisplayStyle.None;
            row.Add(overflowBadge);

            var item = new SpaceLootToastItem
            {
                Root = row,
                IconImg = iconImg,
                NameLbl = nameLbl,
                StatusLbl = statusLbl,
                OverflowBadge = overflowBadge,
                OverflowLbl = overflowLbl,
                Entry = entry,
                RemainingSeconds = SpaceLootToastDurationSeconds,
                BuiltLang = lang
            };
            PopulateSpaceLootToastLabels(item, lang);
            return item;
        }

        private static void PopulateSpaceLootToastLabels(SpaceLootToastItem item, GameLanguage lang)
        {
            var e = item.Entry;
            string itemName = FormatSpaceLootItemName(e, lang);
            item.NameLbl.text = itemName;

            if (e.AddedToBackpack > 0)
            {
                item.StatusLbl.style.display = DisplayStyle.Flex;
                item.StatusLbl.text = $"+{e.AddedToBackpack}";
            }
            else
            {
                item.StatusLbl.style.display = DisplayStyle.None;
            }

            if (e.RoutedToOverflow > 0)
            {
                item.OverflowBadge.style.display = DisplayStyle.Flex;
                item.OverflowLbl.text = $"+{e.RoutedToOverflow}";
                item.Root.tooltip = SpaceLootLocalizationCatalog.FormatOverflowWarning(lang, e.RoutedToOverflow);
            }
            else
            {
                item.OverflowBadge.style.display = DisplayStyle.None;
                item.Root.tooltip = string.Empty;
            }
        }

        private static string FormatSpaceLootItemName(SpaceLootGrantEntry entry, GameLanguage lang)
        {
            if (entry.IsBlueprint)
            {
                var defBp = ItemCatalog.Get(entry.ItemId);
                string bpName = defBp != null && !string.IsNullOrWhiteSpace(defBp.Name)
                    ? LocalizationCatalog.TranslateText(defBp.Name, lang)
                    : entry.ItemId;
                return SpaceLootLocalizationCatalog.FormatBlueprintObtained(
                    lang, bpName, unlockedNow: false, overflowed: entry.RoutedToOverflow > 0);
            }
            var def = ItemCatalog.Get(entry.ItemId);
            if (def != null && !string.IsNullOrWhiteSpace(def.Name))
                return LocalizationCatalog.TranslateText(def.Name, lang);
            return entry.ItemId;
        }

        private static Texture2D ResolveSpaceLootIcon(SpaceLootGrantEntry entry)
        {
            if (entry.IsBlueprint)
            {
                var recipe = ShipForgeBlueprintSystem.GetRecipeByBlueprintId(entry.ItemId);
                if (recipe != null)
                {
                    var bpTex = LoadSpaceArt(ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity));
                    if (bpTex != null) return bpTex;
                }
                var rareBp = LoadSpaceArt("Textures/UI/ShipForge/icon_blueprint_rare");
                if (rareBp != null) return rareBp;
            }
            var itemTex = SplitCharacterModalPanel.ResolveItemIconTexture(entry.ItemId);
            if (itemTex != null) return itemTex;
            return LoadSpaceArt("Textures/UI/Tabs/tab_inventory_icon");
        }

        private static Color ResolveSpaceLootQualityColor(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Cosmic: return new Color(0.76f, 0.44f, 1.00f);
                case ItemQuality.Gold:   return new Color(1.00f, 0.82f, 0.30f);
                case ItemQuality.Silver: return new Color(0.76f, 0.86f, 0.96f);
                default:                 return new Color(0.32f, 0.78f, 0.56f);
            }
        }

        private void TickSpaceLootToasts(float unscaledDt)
        {
            if (_lootToastStrip == null || _lootToastItems.Count == 0) return;
            if (!_isVisible || _starMapExpandedOpen)
            {
                _lootToastStrip.style.display = DisplayStyle.None;
                return;
            }
            float dt = Mathf.Clamp(unscaledDt, 0f, 0.1f);
            for (int i = _lootToastItems.Count - 1; i >= 0; i--)
            {
                var t = _lootToastItems[i];
                t.RemainingSeconds -= dt;
                if (t.RemainingSeconds <= 0f)
                {
                    t.Root?.RemoveFromHierarchy();
                    _lootToastItems.RemoveAt(i);
                    continue;
                }
                float alpha = t.RemainingSeconds < SpaceLootToastFadeSeconds
                    ? Mathf.Clamp01(t.RemainingSeconds / SpaceLootToastFadeSeconds)
                    : 1f;
                t.Root.style.opacity = alpha;
            }
            _lootToastStrip.style.display = _lootToastItems.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ClearSpaceLootToasts()
        {
            for (int i = 0; i < _lootToastItems.Count; i++)
                _lootToastItems[i].Root?.RemoveFromHierarchy();
            _lootToastItems.Clear();
            _lootToastItemsRoot?.Clear();
            if (_lootToastStrip != null)
                _lootToastStrip.style.display = DisplayStyle.None;
        }

        private static string FormatSpaceDistance(float meters)
        {
            if (meters >= 1_000_000f)
                return $"{meters / 1_000_000f:0.00} Mm";
            if (meters >= 1000f)
                return $"{meters / 1000f:0.00} km";
            return $"{meters:0} m";
        }

        private static string FormatSpaceSpeed(float metersPerSec)
        {
            if (metersPerSec >= 1_000_000f)
                return $"{metersPerSec / 1_000_000f:0.00} Mm/s";
            if (metersPerSec >= 1000f)
                return $"{metersPerSec / 1000f:0.00} km/s";
            return $"{metersPerSec:0.0} m/s";
        }
    }
}
