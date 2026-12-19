using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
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
            public VisualElement BuffBarFill;
            public VisualElement[] PhasePips;
            public Label KeyLbl;
            public Label NameLbl;
            public Label CostOrCdLbl;
        }

        private static readonly Dictionary<string, Texture2D> SpaceArtCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _standalonePs;
        private VisualElement _container;

        // Full-Screen AAA CSS/USS Wormhole Spacetime Distortion Overlay (pickingMode = Ignore)
        private StyleSheet _wormholeStyleSheet;
        private VisualElement _wormholeFxRoot;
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

        // Top-Center Orbital Dreadnought Boss Bar + Hardcore Kill+XP Modal + Grouped Kill Popups
        private VisualElement _bossTopWrap;
        private VisualElement _bossBarCard;
        private Label _bossNameLbl;
        private Label _bossMetaLbl;
        private VisualElement _bossShieldFill;
        private VisualElement _bossHpFill;
        private SpaceHardcoreKillHudView _hardcoreKillHud;

        // Center Tactical Overlay (Crosshair, Hit-Marker, 3D Lock-On Reticle, Lead Pip & Floating Damage Popups)
        private VisualElement _tacticalLayer;
        private Image _crosshairImg;
        private VisualElement _hitMarkerRoot;
        private readonly List<VisualElement> _hitMarkerTicks = new List<VisualElement>(4);
        private VisualElement _lockBoxRoot;
        private Image _lockReticleImg;
        private Label _lockRoleBadge;
        private Label _lockNameDistLbl;
        private VisualElement _lockShieldBg;
        private VisualElement _lockShieldFill;
        private AnunnakiPlasmaBarElement _lockHpPlasmaBar;
        private string _lastLockTargetName;
        private int _lastLockDistInt = -1;
        private VisualElement _leadPip;
        private readonly List<Label> _damagePopupPool = new List<Label>(14);

        // Top-Right Open-World-Style Shortcuts + Radar
        private VisualElement _shortcutsBar;
        private Button _shipMenuBtn;
        private Button _toggleRadarBtn;
        private Button _tutorialBtn;
        private Button _settingsBtn;
        private Button _returnBtn;

        private VisualElement _radarCard;
        private Label _radarTitle;
        private ScrollView _radarList;
        private Button _warpBtn;
        private bool _radarExpanded = true;
        // Mapa do Universo holográfico (compacto sempre ligado + vista expandida [M]) + Estúdio 3D do Sol compartilhado
        private SpaceStarMapSun3DStage _starMapSun3DStage;
        private SpaceUniverseStarMapView _compactMap;
        private SpaceUniverseStarMapView _expandedMap;
        private VisualElement _expandedMapOverlay;
        private VisualElement _expandedMapPanel;
        private Label _mapInfoLabel;
        private Label _expandedInfoLabel;
        private Label _autopilotPill;
        private Button _expandedAutopilotBtn;
        private Button _expandedWarpBtn;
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
        private CosmicStoryCampaignModalView _cosmicStoryModal;
        private Button _cosmicStoryShortcutBtn;
        private VisualElement _telCard;

        // Bottom-Center Dock: Alert + Orbit Prompt + Live 8-Phase Skill Ribbon + Hover Tooltip + Remote Mine Dock + Vitals + 7 AAA Art Skills
        private Label _warningPill;
        private VisualElement _dockCard;
        private Label _dockTitle;
        private Label _dockSub;
        private Button _dockLandBtn;

        public const string CosmicSandBarUssResource = "UI/SpaceCosmicSandBar";
        public const string CosmicSandBarFrameTextureResource = "Textures/UI/SpaceCombat/hud_frame_cosmic_sand_bar";
        public const string SacredPhasePanelFrameTextureResource = "Textures/UI/SpaceCombat/hud_frame_sacred_phase_panel";

        private StyleSheet _cosmicSandStyleSheet;
        private VisualElement _phaseRibbonCard;
        private VisualElement _phaseRibbonPanelFrame;
        private SacredFieldSigilBadgeElement _phaseRibbonSigilBadge;
        private Label _phaseRibbonHotkeyChip;
        private Label _phaseRibbonTitle;
        private Label _phaseRibbonPhasePill;
        private Label _phaseRibbonTimerChip;
        private Label _phaseRibbonStepLbl;
        private Label _phaseRibbonPctPill;
        private CosmicSandProgressBarElement _cosmicSandBar;
        private Label _cosmicSandCenterLbl;
        private VisualElement _cosmicSandFrameOverlay;
        private VisualElement[] _phaseRibbonSegments;
        private int _lastCosmicSandCastSeq = -1;

        private VisualElement _skillTooltipCard;
        private Image _tooltipIconImg;
        private Label _tooltipTitleLbl;
        private Label _tooltipMetaLbl;
        private Label _tooltipDescLbl;
        private Label _tooltipPhasesLbl;
        private MothershipSkillId? _hoveredSkill;

        private VisualElement _combatDock;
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
        private Label _statsStripLbl;
        private int _lastHullInt = -1, _lastMaxHullInt = -1, _lastHullRegenTenths = -1;
        private int _lastShieldInt = -1, _lastMaxShieldInt = -1;
        private bool _lastShieldOvercharged;
        private int _lastEnergyInt = -1, _lastMaxEnergyInt = -1, _lastEnergyRegenTenths = -1;
        private int _lastStatsSignature = int.MinValue;
        private readonly int[] _lastSkillCdTenths = { -1, -1, -1, -1, -1, -1, -1 };
        private readonly List<SkillSlotWidgets> _skillWidgets = new List<SkillSlotWidgets>(7);

        private GameSession _session;
        private SpaceFlightWorld3DController _flightCtrl;
        private Action _onReturnToMotherShip;
        private Action _onOpenShipMenu;
        private Action _onOpenSettings;
        private bool _isBuilt;
        private bool _isVisible;
        private float _radarRefreshAccum;

        public bool IsBuilt => _isBuilt;
        public bool IsVisible => _isVisible;
        public bool HasWormholeOverlayBuilt => _wormholeFxRoot != null && _wormholeStyleSheet != null;
        public bool HasSolarCssOverlayBuilt => _solarCssRoot != null && _solarStyleSheet != null;
        public bool HasMineExplosionOverlayBuilt => _mineBlastFxRoot != null && _mineStyleSheet != null && _mineRemoteDock != null;
        public bool HasCosmicSandBarBuilt => _cosmicSandBar != null && _cosmicSandStyleSheet != null && _phaseRibbonPctPill != null;
        public bool HasSacredSigilBadgeBuilt => _phaseRibbonSigilBadge != null && _phaseRibbonPanelFrame != null;
        public bool HasHardcoreKillHudBuilt => _hardcoreKillHud != null && _hardcoreKillHud.LoadedStyleSheet != null && _hardcoreKillHud.LoadedFrameTexture != null;
        public bool IsHardcoreKillModalVisible => _hardcoreKillHud != null && _hardcoreKillHud.IsModalVisible;
        public int HardcoreKillActivePopupCount => _hardcoreKillHud != null ? _hardcoreKillHud.ActivePopupCount : 0;
        public SpaceHardcoreKillHudView HardcoreKillHud => _hardcoreKillHud;
        public float CosmicSandDisplayedPercent => _cosmicSandBar != null ? _cosmicSandBar.DisplayedProgress01 * 100f : 0f;
        public float CosmicSandTargetPercent => _cosmicSandBar != null ? _cosmicSandBar.TargetProgress01 * 100f : 0f;
        public bool HasWarpFuelHudBar => _propulsionControl != null && _propulsionControl.HasWarpFuelBar;
        public SpacePropulsionControlView PropulsionControl => _propulsionControl;
        public int ClickableSkillButtonCount => _skillWidgets.Count;
        public int PhaseRibbonSegmentCount => _phaseRibbonSegments != null ? _phaseRibbonSegments.Length : 0;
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
            }

            _session = session;
            _flightCtrl = flightCtrl;
            _onReturnToMotherShip = onReturnToMotherShip;
            _onOpenShipMenu = onOpenShipMenu;
            _onOpenSettings = onOpenSettings;
            _uiTheme = uiTheme;
            EnsureBuilt();
            if (_flightCtrl != null)
            {
                _flightCtrl.OnHardcoreKillEvent += HandleHardcoreKillEvent;
                _flightCtrl.OnCosmicStoryModalRequested += OpenCosmicStoryModal;
            }
            RebuildRadarList();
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
            Vector2? projected = null;
            Camera cam = _flightCtrl?.FlightCamera;
            if (cam != null && TryProjectWorldToPanel(cam, evt.ExplosionWorldPos, out Vector2 px))
                projected = px;
            _hardcoreKillHud.ShowHardcoreKill(evt, projected);
        }

        public void SetCallbacks(Action onOpenShipMenu, Action onOpenSettings)
        {
            if (onOpenShipMenu != null) _onOpenShipMenu = onOpenShipMenu;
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
                _hardcoreKillHud?.HideImmediate();
                _propulsionControl?.SetModalOpen(false);
                _tutorialOverlay?.Close(markSeen: false);
                _starMapExpandedOpen = false;
                if (_expandedMapOverlay != null) _expandedMapOverlay.style.display = DisplayStyle.None;
                if (_flightCtrl != null) _flightCtrl.StarMapWantsCursor = false;
            }
            SyncPickAreas(visible);
            if (visible)
            {
                RebuildRadarList();
                RefreshNow();
                if (Application.isPlaying)
                    _tutorialOverlay?.ShowIfFirstTime();
            }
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
            if (_expandedMapOverlay != null)
                _expandedMapOverlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (_flightCtrl != null)
                _flightCtrl.StarMapWantsCursor = open;
            if (open)
            {
                RebuildRadarList();
                _expandedMap?.ResetView();
            }
            SyncPickAreas(_isVisible);
            RefreshNow();
        }

        public void RefreshNow()
        {
            if (!_isBuilt || !_isVisible || _flightCtrl?.PhysicsWorld == null) return;

            var pw = _flightCtrl.PhysicsWorld;
            var tel = pw.Telemetry;
            var stats = _flightCtrl.CurrentStats;
            var combat = _flightCtrl.CombatState;

            // --- Telemetria Física AAA, Barras de Plasma Animadas & Modal de Propulsão ([U]) ---
            _propulsionControl?.Refresh(tel, _flightCtrl, FormatSpaceSpeed, FormatSpaceDistance);

            // --- Barras de Casco, Campo de Força & Energia de Ataque (Plasma Anunnaki + GhostFill + Cache Zero-GC) ---
            float hudDt = Time.unscaledDeltaTime > 0.0001f ? Time.unscaledDeltaTime : 0.016f;
            float hullPct = stats.MaxHullHp > 0.1f ? Mathf.Clamp01(combat.CurrentHullHp / stats.MaxHullHp) : 1f;
            float shieldPct = stats.MaxShieldHp > 0.1f ? Mathf.Clamp01(combat.CurrentShieldHp / stats.MaxShieldHp) : 1f;
            float energyPct = stats.MaxAttackEnergy > 0.1f ? Mathf.Clamp01(combat.CurrentAttackEnergy / stats.MaxAttackEnergy) : 1f;
            float regenMult = combat.IsRegenPulseActive ? 2.2f : 1.0f;

            _hullPlasmaBar?.SetValue(hullPct, hudDt, overcharge01: combat.IsRegenPulseActive ? 0.90f : 0f);
            _shieldPlasmaBar?.SetValue(shieldPct, hudDt, overcharge01: combat.IsForceFieldOvercharged ? 1.00f : 0f);
            _energyPlasmaBar?.SetValue(energyPct, hudDt, overcharge01: combat.IsRegenPulseActive ? 0.75f : 0f);

            int curHullI = Mathf.RoundToInt(combat.CurrentHullHp);
            int maxHullI = Mathf.RoundToInt(stats.MaxHullHp);
            int hullRegT = Mathf.RoundToInt(stats.HullRegenPerSec * regenMult * 10f);
            if (curHullI != _lastHullInt || maxHullI != _lastMaxHullInt || hullRegT != _lastHullRegenTenths)
            {
                _lastHullInt = curHullI; _lastMaxHullInt = maxHullI; _lastHullRegenTenths = hullRegT;
                _hullLbl.text = LocalizationCatalog.T(
                    $"CASCO {curHullI}/{maxHullI} (+{hullRegT * 0.1f:0.#}/s)",
                    $"HULL {curHullI}/{maxHullI} (+{hullRegT * 0.1f:0.#}/s)");
            }

            int curShieldI = Mathf.RoundToInt(combat.CurrentShieldHp);
            int maxShieldI = Mathf.RoundToInt(stats.MaxShieldHp);
            bool shOver = combat.IsForceFieldOvercharged;
            if (curShieldI != _lastShieldInt || maxShieldI != _lastMaxShieldInt || shOver != _lastShieldOvercharged)
            {
                _lastShieldInt = curShieldI; _lastMaxShieldInt = maxShieldI; _lastShieldOvercharged = shOver;
                _shieldLbl.text = LocalizationCatalog.T(
                    $"CAMPO FORÇA {curShieldI}/{maxShieldI}{(shOver ? " [50% RED]" : "")}",
                    $"FORCE FIELD {curShieldI}/{maxShieldI}{(shOver ? " [50% RED]" : "")}");
            }

            int curEnI = Mathf.RoundToInt(combat.CurrentAttackEnergy);
            int maxEnI = Mathf.RoundToInt(stats.MaxAttackEnergy);
            int enRegT = Mathf.RoundToInt(stats.EnergyRegenPerSec * regenMult * 10f);
            if (curEnI != _lastEnergyInt || maxEnI != _lastMaxEnergyInt || enRegT != _lastEnergyRegenTenths)
            {
                _lastEnergyInt = curEnI; _lastMaxEnergyInt = maxEnI; _lastEnergyRegenTenths = enRegT;
                _energyLbl.text = LocalizationCatalog.T(
                    $"ENERGIA {curEnI}/{maxEnI} (+{enRegT * 0.1f:0.#}/s)",
                    $"ENERGY {curEnI}/{maxEnI} (+{enRegT * 0.1f:0.#}/s)");
            }

            int atkI = Mathf.RoundToInt(stats.Attack);
            int defI = Mathf.RoundToInt(stats.Defense);
            int spdI = Mathf.RoundToInt(stats.CruiseSpeed);
            int pwrI = Mathf.RoundToInt(stats.CombatPower);
            int statsSig = (atkI * 397) ^ (defI * 31) ^ (spdI * 17) ^ pwrI;
            if (statsSig != _lastStatsSignature)
            {
                _lastStatsSignature = statsSig;
                _statsStripLbl.text = LocalizationCatalog.T(
                    $"ATQ {atkI}  ·  DEF {defI}  ·  VEL {spdI} m/s  ·  PODER {pwrI:N0}",
                    $"ATK {atkI}  ·  DEF {defI}  ·  SPD {spdI} m/s  ·  PWR {pwrI:N0}");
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
                if (supSig != _lastSupremacySignature && _fleetSupremacyLbl != null)
                {
                    _lastSupremacySignature = supSig;
                    _fleetSupremacyLbl.text = LocalizationCatalog.T(
                        $"SUPREMACIA ORBITAL {supPct}%  ·  ANU {aliveA} vs {aliveH}",
                        $"ORBITAL SUPREMACY {supPct}%  ·  ANU {aliveA} vs {aliveH}");
                }
            }
            var curOrder = _flightCtrl.CurrentFleetOrder;
            if ((int)curOrder != _lastFleetOrderInt)
            {
                _lastFleetOrderInt = (int)curOrder;
                for (int f = 0; f < _fleetOrderBtns.Length; f++)
                {
                    var fb = _fleetOrderBtns[f];
                    if (fb == null) continue;
                    bool active = f == (int)curOrder;
                    Color bg = active ? new Color(0.10f, 0.42f, 0.56f, 0.98f) : new Color(0.05f, 0.12f, 0.24f, 0.88f);
                    Color rim = active ? new Color(1.00f, 0.84f, 0.30f, 0.98f) : new Color(0.24f, 0.68f, 0.90f, 0.48f);
                    fb.style.backgroundColor = bg;
                    fb.style.borderTopColor = rim; fb.style.borderBottomColor = rim;
                    fb.style.borderLeftColor = rim; fb.style.borderRightColor = rim;
                    fb.style.color = active ? new Color(1.00f, 0.96f, 0.76f) : new Color(0.76f, 0.90f, 0.98f);
                }
            }

            // --- 7 Slots AAA com Arte 512x512, Cortina de Cooldown, Buff Ativo & 8 Pips de Fase ---
            for (int i = 0; i < _skillWidgets.Count; i++)
            {
                var sw = _skillWidgets[i];
                var def = MothershipLoadoutSystem.GetSkill(sw.Id);
                if (def == null) continue;

                float cd = combat.GetCooldownRemaining(sw.Id);
                float cdFrac = combat.GetCooldownProgress01(sw.Id);
                int activeMines = _flightCtrl.ActiveCosmicMineCount;
                bool minesAlert = _flightCtrl.AnyCosmicMineInProximityAlert;
                float buffFrac = sw.Id == MothershipSkillId.QuantumWarp
                    ? Mathf.Clamp01(tel.WarpFuel01)
                    : (sw.Id == MothershipSkillId.CosmicMine
                        ? Mathf.Clamp01(activeMines / (float)SpaceFlightWorld3DController.MaxActiveCosmicMines)
                        : combat.GetActiveBuffProgress01(sw.Id));
                int phaseIdx = combat.GetCurrentPhaseIndex(sw.Id);
                bool warpBlockedNoFuel = sw.Id == MothershipSkillId.QuantumWarp && !tel.WarpActive && tel.IsWarpFuelDepleted;
                bool enoughEnergy = !warpBlockedNoFuel && (def.EnergyCost <= 0f || combat.CurrentAttackEnergy + 0.01f >= def.EnergyCost);
                bool activeNow = sw.Id == MothershipSkillId.QuantumWarp ? tel.WarpActive : (buffFrac > 0.01f);

                if (string.IsNullOrEmpty(sw.NameLbl.text))
                    sw.NameLbl.text = LocalizationCatalog.T(def.ShortTagPt, def.ShortTagEn);

                if (sw.CdCurtain != null)
                {
                    bool showCd = cd > 0.04f && !(sw.Id == MothershipSkillId.CosmicMine && activeMines >= SpaceFlightWorld3DController.MaxActiveCosmicMines);
                    sw.CdCurtain.style.display = showCd ? DisplayStyle.Flex : DisplayStyle.None;
                    sw.CdCurtain.style.height = Length.Percent(cdFrac * 100f);
                }
                if (sw.CdBigLbl != null)
                {
                    bool showCd = cd > 0.04f && !(sw.Id == MothershipSkillId.CosmicMine && activeMines >= SpaceFlightWorld3DController.MaxActiveCosmicMines);
                    sw.CdBigLbl.style.display = showCd ? DisplayStyle.Flex : DisplayStyle.None;
                    if (showCd)
                    {
                        int cdTenths = Mathf.RoundToInt(cd * 10f);
                        if (i < _lastSkillCdTenths.Length && cdTenths != _lastSkillCdTenths[i])
                        {
                            _lastSkillCdTenths[i] = cdTenths;
                            sw.CdBigLbl.text = $"{cdTenths * 0.1f:0.0}s";
                        }
                    }
                    else if (i < _lastSkillCdTenths.Length)
                    {
                        _lastSkillCdTenths[i] = -1;
                    }
                }
                if (sw.BuffBarFill != null)
                {
                    sw.BuffBarFill.style.width = Length.Percent(buffFrac * 100f);
                    sw.BuffBarFill.style.backgroundColor = sw.Id == MothershipSkillId.RegenAiPulse
                        ? new Color(0.24f, 1.00f, 0.68f)
                        : (sw.Id == MothershipSkillId.CosmicMine
                            ? (minesAlert ? new Color(1.00f, 0.24f, 0.20f) : new Color(0.76f, 0.28f, 1.00f))
                            : (sw.Id == MothershipSkillId.QuantumWarp
                                ? (tel.IsWarpFuelDepleted
                                    ? new Color(1.00f, 0.24f, 0.22f)
                                    : (tel.IsWarpFuelLow ? new Color(1.00f, 0.64f, 0.16f) : new Color(0.76f, 0.44f, 1.00f)))
                                : (sw.Id == MothershipSkillId.WarpSurge
                                    ? new Color(1.00f, 0.80f, 0.26f)
                                    : new Color(0.22f, 0.92f, 1.00f))));
                }
                if (sw.IconImg != null)
                {
                    bool mineReadyRemote = sw.Id == MothershipSkillId.CosmicMine && activeMines >= SpaceFlightWorld3DController.MaxActiveCosmicMines;
                    sw.IconImg.tintColor = (!mineReadyRemote && cd > 0.04f)
                        ? new Color(0.45f, 0.50f, 0.60f, 0.92f)
                        : ((!mineReadyRemote && !enoughEnergy) ? new Color(0.65f, 0.42f, 0.46f, 0.92f) : Color.white);
                }

                // 8 pips de fase no topo do slot acendem em sequência enquanto a skill executa!
                if (sw.PhasePips != null)
                {
                    Color pipLit = activeNow
                        ? new Color(0.28f, 1.00f, 0.74f)
                        : (sw.Id == MothershipSkillId.MissileSalvo || sw.Id == MothershipSkillId.WarpSurge
                            ? new Color(1.00f, 0.82f, 0.26f)
                            : new Color(0.22f, 0.94f, 1.00f));
                    for (int p = 0; p < sw.PhasePips.Length; p++)
                    {
                        bool lit = phaseIdx >= 0 && p <= phaseIdx;
                        Color c = pipLit;
                        if (sw.Id == MothershipSkillId.CosmicMine && lit)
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
                            : new Color(0.18f, 0.28f, 0.42f, 0.45f);
                    }
                }

                if (sw.Id == MothershipSkillId.CosmicMine && activeMines >= SpaceFlightWorld3DController.MaxActiveCosmicMines)
                {
                    sw.CostOrCdLbl.text = LocalizationCatalog.T("[H] DETONAR", "[H] DETONATE");
                    sw.CostOrCdLbl.style.color = new Color(1.00f, 0.36f, 0.32f);
                }
                else if (cd > 0.04f)
                {
                    sw.CostOrCdLbl.text = $"{cd:0.0}s";
                    sw.CostOrCdLbl.style.color = new Color(1.00f, 0.58f, 0.64f);
                }
                else if (sw.Id == MothershipSkillId.CosmicMine && activeMines > 0)
                {
                    sw.CostOrCdLbl.text = $"{activeMines}/{SpaceFlightWorld3DController.MaxActiveCosmicMines} · {def.EnergyCost:0} EN";
                    sw.CostOrCdLbl.style.color = minesAlert ? new Color(1.00f, 0.38f, 0.28f) : new Color(0.78f, 0.52f, 1.00f);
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

                Color rim = (sw.Id == MothershipSkillId.CosmicMine && minesAlert)
                    ? new Color(1.00f, 0.26f, 0.22f, 1.00f)
                    : (sw.Id == MothershipSkillId.CosmicMine && activeMines > 0)
                        ? new Color(0.76f, 0.32f, 1.00f, 0.98f)
                        : activeNow
                            ? new Color(0.28f, 1.00f, 0.74f, 1.00f)
                            : (phaseIdx >= 0 && phaseIdx < 7)
                                ? new Color(1.00f, 0.86f, 0.34f, 0.98f)
                                : (cd > 0.04f || !enoughEnergy)
                                    ? new Color(0.32f, 0.42f, 0.56f, 0.55f)
                                    : (sw.Id == MothershipSkillId.MissileSalvo || sw.Id == MothershipSkillId.QuantumWarp
                                        ? new Color(0.98f, 0.76f, 0.24f, 0.95f)
                                        : (sw.Id == MothershipSkillId.CosmicMine
                                            ? new Color(0.74f, 0.34f, 1.00f, 0.94f)
                                            : new Color(0.22f, 0.88f, 1.00f, 0.92f)));

                sw.Btn.style.borderTopColor = rim;
                sw.Btn.style.borderBottomColor = rim;
                sw.Btn.style.borderLeftColor = rim;
                sw.Btn.style.borderRightColor = rim;
            }

            // --- Faixa ao vivo das 8 Fases da Habilidade em Execução ---
            RefreshLivePhaseRibbon(combat);
            RefreshSkillTooltip(stats);
            RefreshTacticalCombatOverlay();
            RefreshWormholeOverlay(tel);
            RefreshSolarCssOverlay(tel);
            RefreshBlackHoleAndMagneticOverlay(tel);
            RefreshCosmicMineAndExplosionUi();

            // --- Botão Dobra no Radar ---
            _warpBtn.text = tel.IsDirectionalWarp
                ? LocalizationCatalog.T($"[TAB] SAIR DA DOBRA ({tel.WarpFuel01 * 100f:0}% COMB)", $"[TAB] EXIT WARP ({tel.WarpFuel01 * 100f:0}% FUEL)")
                : (tel.WarpActive
                    ? LocalizationCatalog.T($"[TAB] CANCELAR DOBRA ({FormatSpaceDistance(tel.DistanceToTargetPlanet)})", $"[TAB] CANCEL WARP ({FormatSpaceDistance(tel.DistanceToTargetPlanet)})")
                    : LocalizationCatalog.T($"[TAB] DOBRA -> {tel.TargetPlanetName.ToUpperInvariant()} ({tel.WarpFuel01 * 100f:0}%)", $"[TAB] WARP -> {tel.TargetPlanetName.ToUpperInvariant()} ({tel.WarpFuel01 * 100f:0}%)"));
            _warpBtn.style.backgroundColor = tel.WarpActive
                ? new Color(0.62f, 0.22f, 0.22f, 0.96f)
                : (tel.IsWarpFuelDepleted
                    ? new Color(0.32f, 0.14f, 0.18f, 0.92f)
                    : new Color(0.74f, 0.52f, 0.10f, 0.96f));

            // --- Alerta prioritário: Buraco Negro (Zona Sem Retorno) / Cometa / Tempestade Magnética / Combustível / Térmico / Atmosférico ---
            if (_flightCtrl.BlackHoleHorizonFlashTimer > 0.05f)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                _warningPill.text = LocalizationCatalog.T(
                    "HORIZONTE DE EVENTOS! FORÇA DE MARÉ EXTREMA — USE DOBRA ESPACIAL [TAB] AGORA!",
                    "EVENT HORIZON! EXTREME TIDAL CRUSH — ENGAGE QUANTUM WARP [TAB] NOW!");
                _warningPill.style.color = new Color(1.00f, 0.24f, 0.48f);
            }
            else if (tel.IsWarpEscapeRequired)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                _warningPill.text = LocalizationCatalog.T(
                    $"ARMADILHA GRAVITACIONAL ({tel.NearestBlackHoleName.ToUpperInvariant()} · MAG {magTxt}) — FUGA APENAS COM DOBRA [TAB]!",
                    $"GRAVITY WELL TRAP ({tel.NearestBlackHoleName.ToUpperInvariant()} · MAG {magTxt}) — ESCAPE ONLY VIA WARP [TAB]!");
                _warningPill.style.color = new Color(1.00f, 0.30f, 0.52f);
            }
            else if (tel.IsNearBlackHole && !tel.WarpActive)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                _warningPill.text = LocalizationCatalog.T(
                    $"ALERTA SINGULARIDADE: {tel.NearestBlackHoleName.ToUpperInvariant()} ({FormatSpaceDistance(tel.NearestBlackHoleDistance)} · MAG {magTxt})!",
                    $"SINGULARITY ALERT: {tel.NearestBlackHoleName.ToUpperInvariant()} ({FormatSpaceDistance(tel.NearestBlackHoleDistance)} · MAG {magTxt})!");
                _warningPill.style.color = new Color(0.88f, 0.44f, 1.00f);
            }
            else if (_flightCtrl.CometImpactFlashTimer > 0.05f)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                _warningPill.text = LocalizationCatalog.T(
                    "IMPACTO DE COMETA DETECTADO! (-25% ESCUDO / CASCO)",
                    "COMET IMPACT DETECTED! (-25% SHIELD / HULL)");
                _warningPill.style.color = new Color(1.00f, 0.28f, 0.22f);
            }
            else if (tel.IsCometProximityDanger)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                string cometLabel = string.IsNullOrEmpty(tel.NearestCometName)
                    ? LocalizationCatalog.T("COMETA", "COMET")
                    : tel.NearestCometName.ToUpperInvariant();
                _warningPill.text = LocalizationCatalog.T(
                    $"PERIGO: COMETA EM ROTA DE COLISÃO ({cometLabel} · {tel.NearestCometDistance:0} m)!",
                    $"DANGER: COMET ON COLLISION COURSE ({cometLabel} · {tel.NearestCometDistance:0} m)!");
                _warningPill.style.color = new Color(1.00f, 0.56f, 0.18f);
            }
            else if (tel.WarpActive && tel.WarpFuel01 <= 0.22f)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                _warningPill.text = LocalizationCatalog.T(
                    $"ALERTA: COMBUSTÍVEL DE DOBRA CRÍTICO ({tel.WarpFuel01 * 100f:0}%) — COLAPSO IMINENTE!",
                    $"ALERT: CRITICAL WARP FUEL ({tel.WarpFuel01 * 100f:0}%) — COLLAPSE IMMINENT!");
                _warningPill.style.color = new Color(1.00f, 0.34f, 0.28f);
            }
            else if (tel.IsInSolarHeatZone)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                _warningPill.text = LocalizationCatalog.T(
                    $"ALERTA TÉRMICO & MAGNÉTICO SOLAR (MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0.0} m/s²) — CAMPO DE FORÇA ATIVO!",
                    $"SOLAR THERMAL & MAGNETIC STORM (MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0.0} m/s²) — FORCE FIELD ACTIVE!");
                _warningPill.style.color = new Color(1.00f, 0.46f, 0.24f);
            }
            else if (tel.IsInSolarMagneticStorm && !tel.WarpActive)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                string magTxt = SpacePropulsionControlView.FormatMagneticField(tel.MagneticFieldGauss);
                _warningPill.text = LocalizationCatalog.T(
                    $"TEMPESTADE MAGNÉTICA SOLAR ATIVA · CAMPO {magTxt} (SOL HÉLIOS-ANU)",
                    $"SOLAR MAGNETIC STORM ACTIVE · FIELD {magTxt} (SUN HELIOS-ANU)");
                _warningPill.style.color = new Color(1.00f, 0.76f, 0.26f);
            }
            else if (tel.IsInAtmosphereWarning)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                _warningPill.text = LocalizationCatalog.T($"LIMITE ATMOSFÉRICO DE {tel.DominantBodyName.ToUpperInvariant()} — REPULSOR ATIVO", $"ATMOSPHERE LIMIT: {tel.DominantBodyName.ToUpperInvariant()}");
                _warningPill.style.color = new Color(1.00f, 0.82f, 0.32f);
            }
            else
            {
                _warningPill.style.display = DisplayStyle.None;
            }

            long leaderPendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(_session.PlayerSquad[0])
                : 0L;

            if (_returnBtn != null)
            {
                bool dockedAtBase = _flightCtrl.IsDockedAtPlanetaryMothership;
                if (dockedAtBase)
                {
                    _returnBtn.text = leaderPendingXp > 0L
                        ? LocalizationCatalog.T($"★ RETORNAR (+{leaderPendingXp:N0} XP)", $"★ DOCK (+{leaderPendingXp:N0} XP)")
                        : LocalizationCatalog.T("★ RETORNAR À BASE", "★ BOARD BASE");
                    _returnBtn.style.backgroundColor = new Color(0.06f, 0.48f, 0.36f, 0.98f);
                    _returnBtn.style.color = new Color(1.00f, 0.94f, 0.62f);
                }
                else
                {
                    _returnBtn.text = leaderPendingXp > 0L
                        ? LocalizationCatalog.T($"NAVE-MÃE (+{leaderPendingXp:N0} XP)", $"MOTHERSHIP (+{leaderPendingXp:N0} XP)")
                        : LocalizationCatalog.T("NAVE-MÃE · BASE", "MOTHERSHIP · BASE");
                    _returnBtn.style.backgroundColor = new Color(0.14f, 0.24f, 0.42f, 0.95f);
                    _returnBtn.style.color = Color.white;
                }
            }

            // --- Prompt de Pouso / Entrada em Planeta ou Nave-Mãe Planetária ([F]) ---
            bool canDock = !_flightCtrl.IsInsideMockPlanet && tel.IsInDockingOrbit && !string.IsNullOrEmpty(tel.DominantBodyId) &&
                           !string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase);
            _dockCard.style.display = canDock ? DisplayStyle.Flex : DisplayStyle.None;
            if (canDock)
            {
                bool isPlanetaryMothership = string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                bool isConfederatedCapital = StarMapAtlasRules.IsConfederatedCapitalPlanet(tel.DominantBodyId);
                if (isPlanetaryMothership)
                {
                    _dockTitle.text = LocalizationCatalog.T("NAVE-MÃE PLANETÁRIA · BASE CENTRAL", "PLANETARY MOTHERSHIP · CENTRAL BASE");
                    _dockSub.text = leaderPendingXp > 0L
                        ? LocalizationCatalog.T(
                            $"XP em risco: +{leaderPendingXp:N0} XP · Acoplagem liberada ({tel.AltitudeAboveDominantBody:0} m)",
                            $"Unsaved XP at risk: +{leaderPendingXp:N0} XP · Docking clear ({tel.AltitudeAboveDominantBody:0} m)")
                        : LocalizationCatalog.T(
                            $"Base Central segura · Checkpoint pronto ({tel.AltitudeAboveDominantBody:0} m)",
                            $"Central Base safe · Checkpoint ready ({tel.AltitudeAboveDominantBody:0} m)");
                    _dockLandBtn.SetEnabled(true);
                    _dockLandBtn.text = leaderPendingXp > 0L
                        ? LocalizationCatalog.T($"[F] RETORNAR · SALVAR +{leaderPendingXp:N0} XP", $"[F] RETURN · BANK +{leaderPendingXp:N0} XP")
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
                    _dockTitle.text = LocalizationCatalog.T($"ÓRBITA DE {tel.DominantBodyName.ToUpperInvariant()}", $"ORBIT OF {tel.DominantBodyName.ToUpperInvariant()}");
                    _dockSub.text = conquered
                        ? LocalizationCatalog.T($"Colônia ativa · Altitude: {tel.AltitudeAboveDominantBody:0} m", $"Active colony · Altitude: {tel.AltitudeAboveDominantBody:0} m")
                        : (guards > 0
                            ? LocalizationCatalog.T($"Guardiãs inimigas: {guards} · Altitude: {tel.AltitudeAboveDominantBody:0} m", $"Hostile guards: {guards} · Altitude: {tel.AltitudeAboveDominantBody:0} m")
                            : LocalizationCatalog.T($"Órbita livre · Altitude: {tel.AltitudeAboveDominantBody:0} m", $"Clear orbit · Altitude: {tel.AltitudeAboveDominantBody:0} m"));
                    _dockLandBtn.text = LocalizationCatalog.T($"[F] ENTRAR EM {tel.DominantBodyName.ToUpperInvariant()}", $"[F] LAND ON {tel.DominantBodyName.ToUpperInvariant()}");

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

        private void RefreshLivePhaseRibbon(MothershipCombatState combat)
        {
            if (_phaseRibbonCard == null) return;

            var snap = combat.GetFeaturedSkillRechargeSnapshot();
            bool show = snap.IsVisible;
            _phaseRibbonCard.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            var feat = snap.SkillId;
            int pIdx = Mathf.Clamp(snap.PhaseIndex, 0, MothershipLoadoutSystem.PhasesPerSkill - 1);
            var def = MothershipLoadoutSystem.GetSkill(feat);
            bool isEn = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            var phases = MothershipLoadoutSystem.GetSkillPhaseNames(feat, isEn);
            string phaseTxt = (phases != null && pIdx < phases.Count) ? phases[pIdx] : $"Fase {pIdx + 1}/8";

            bool isShield = feat == MothershipSkillId.ForceFieldOvercharge;
            bool isHealing = feat == MothershipSkillId.RegenAiPulse;
            bool isWarp = feat == MothershipSkillId.QuantumWarp;

            _phaseRibbonCard.style.opacity = Mathf.Clamp01(snap.BannerOpacity01);
            _phaseRibbonCard.EnableInClassList("cosmic-sand-ribbon--recharging", snap.IsRecharging);
            _phaseRibbonCard.EnableInClassList("cosmic-sand-ribbon--ready", snap.IsReady);
            _phaseRibbonCard.EnableInClassList("cosmic-sand-ribbon--shield", isShield);
            _phaseRibbonCard.EnableInClassList("cosmic-sand-ribbon--healing", isHealing);
            _phaseRibbonCard.EnableInClassList("cosmic-sand-ribbon--warp", isWarp);

            if (_phaseRibbonHotkeyChip != null)
            {
                _phaseRibbonHotkeyChip.text = def != null ? $"[{def.HotkeyLabel}]" : "[★]";
            }

            if (_phaseRibbonTitle != null)
            {
                _phaseRibbonTitle.text = def != null
                    ? (isEn ? def.NameEn : def.NamePt).ToUpperInvariant()
                    : LocalizationCatalog.T("SISTEMA CÓSMICO", "COSMIC SYSTEM");
            }

            if (_phaseRibbonPhasePill != null)
            {
                _phaseRibbonPhasePill.text = LocalizationCatalog.T($"FASE {pIdx + 1}/8", $"PHASE {pIdx + 1}/8");
                _phaseRibbonPhasePill.EnableInClassList("cosmic-sand-phase-pill--healing", isHealing);
            }

            int pctInt = Mathf.Clamp(Mathf.RoundToInt(snap.RechargeProgress01 * 100f), 0, 100);
            if (_phaseRibbonTimerChip != null)
            {
                if (snap.IsReady)
                {
                    _phaseRibbonTimerChip.text = LocalizationCatalog.T("PRONTO", "READY");
                }
                else if (snap.IsRecharging)
                {
                    _phaseRibbonTimerChip.text = $"{snap.CooldownRemaining:0.0}s";
                }
                else
                {
                    _phaseRibbonTimerChip.text = LocalizationCatalog.T("ATIVO", "ACTIVE");
                }
            }

            if (_phaseRibbonStepLbl != null)
            {
                string glyph = isShield ? "◆" : "✦";
                _phaseRibbonStepLbl.text = snap.IsReady
                    ? LocalizationCatalog.T($"{glyph}  RECARGA HARMONIZADA · PRONTO PARA DISPARO", $"{glyph}  HARMONIZED & READY TO ENGAGE")
                    : $"{glyph}  {phaseTxt}";
                _phaseRibbonStepLbl.EnableInClassList("cosmic-sand-step--healing", isHealing);
            }

            if (_phaseRibbonPctPill != null)
            {
                _phaseRibbonPctPill.text = $"{pctInt}%";
                _phaseRibbonPctPill.EnableInClassList("cosmic-sand-pct-pill--ready", snap.IsReady);
            }

            if (_cosmicSandCenterLbl != null)
            {
                if (snap.IsReady)
                {
                    _cosmicSandCenterLbl.text = LocalizationCatalog.T("✦  100%  ·  PRONTO!", "✦  100%  ·  READY!");
                }
                else if (snap.IsRecharging)
                {
                    _cosmicSandCenterLbl.text = LocalizationCatalog.T(
                        $"{pctInt}%  ·  RECARREGANDO ({snap.CooldownRemaining:0.0}s)",
                        $"{pctInt}%  ·  RECHARGING ({snap.CooldownRemaining:0.0}s)");
                }
                else
                {
                    _cosmicSandCenterLbl.text = $"{pctInt}%  ·  {phaseTxt}";
                }
            }

            CosmicSandPalette palette = ResolveCosmicSandPalette(feat, pIdx);
            float dt = Time.unscaledDeltaTime > 0.0001f ? Time.unscaledDeltaTime : 0.016f;
            if (_phaseRibbonSigilBadge != null)
            {
                _phaseRibbonSigilBadge.SetSigilState(feat, palette, snap.HarmonicProgress01, snap.IsReady, dt);
            }

            if (_cosmicSandBar != null)
            {
                bool forceReset = snap.CastSequence != _lastCosmicSandCastSeq;
                _lastCosmicSandCastSeq = snap.CastSequence;
                _cosmicSandBar.SetRechargeState(
                    snap.HarmonicProgress01,
                    snap.IsRecharging,
                    snap.IsReady,
                    palette,
                    dt,
                    forceReset);
            }

            if (_phaseRibbonSegments != null)
            {
                Color activeCol = snap.IsReady ? palette.ReadyBloom : palette.BrightSand;
                for (int i = 0; i < _phaseRibbonSegments.Length; i++)
                {
                    float pipThreshold = (i + 1) / (float)_phaseRibbonSegments.Length;
                    bool lit = snap.IsReady || i <= pIdx || snap.RechargeProgress01 >= pipThreshold - 0.02f;
                    _phaseRibbonSegments[i].style.backgroundColor = lit
                        ? new Color(activeCol.r, activeCol.g, activeCol.b, snap.IsReady ? 0.96f : 0.78f)
                        : new Color(0.42f, 0.64f, 0.86f, 0.20f);
                }
            }
        }

        private static CosmicSandPalette ResolveCosmicSandPalette(MothershipSkillId skillId, int phaseIndex)
        {
            switch (skillId)
            {
                case MothershipSkillId.RegenAiPulse:
                    return CosmicSandPalette.BioEmerald;
                case MothershipSkillId.MissileSalvo:
                case MothershipSkillId.WarpSurge:
                    return CosmicSandPalette.SolarGold;
                case MothershipSkillId.QuantumWarp:
                    return CosmicSandPalette.NebulaAmethyst;
                case MothershipSkillId.CosmicMine:
                    return CosmicSandPalette.FromChromaticAccent(
                        SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(
                            Mathf.Clamp01(Mathf.Max(0f, phaseIndex - 2) / 5f)));
                default:
                    return CosmicSandPalette.CelestialCyan;
            }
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
            if (_tooltipIconImg != null) _tooltipIconImg.image = LoadSpaceArt(def.IconResourcePath);
            _tooltipTitleLbl.text = $"[{def.HotkeyLabel}] {(isEn ? def.NameEn : def.NamePt)}";
            _tooltipMetaLbl.text = def.EnergyCost > 0f
                ? LocalizationCatalog.T($"Custo: {def.EnergyCost:0} EN  ·  Recarga: {def.CooldownSeconds:0.##}s  ·  8 Fases VFX/UI",
                                        $"Cost: {def.EnergyCost:0} EN  ·  Cooldown: {def.CooldownSeconds:0.##}s  ·  8 VFX/UI Phases")
                : LocalizationCatalog.T($"Custo: 0 EN  ·  Recarga: {def.CooldownSeconds:0.##}s  ·  8 Fases VFX/UI",
                                        $"Cost: 0 EN  ·  Cooldown: {def.CooldownSeconds:0.##}s  ·  8 VFX/UI Phases");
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

            // 0. Retícula Central reativa ao Feixe Sabre de Luz HDR (expande e brilha durante disparo/carga!)
            if (_crosshairImg != null)
            {
                bool laserActive = _flightCtrl.IsDualLaserBeamActive;
                bool laserCrit = laserActive && _flightCtrl.DualLaserVfx != null && _flightCtrl.DualLaserVfx.IsCritSurge;
                float pulseScale = laserActive
                    ? (1.06f + Mathf.Clamp01(_flightCtrl.DualLaserVfx.CurrentWidthMultiplier) * 0.08f)
                    : 1.0f;
                _crosshairImg.style.scale = new Scale(new Vector3(pulseScale, pulseScale, 1f));
                _crosshairImg.tintColor = laserCrit
                    ? new Color(1.00f, 0.88f, 0.36f, 0.98f)
                    : (laserActive
                        ? new Color(0.76f, 0.99f, 1.00f, 0.98f)
                        : new Color(0.56f, 0.96f, 1.00f, 0.88f));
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

            // 2. Barra de Boss Orbital (Dreadnought Capitânia) no topo-centro (desloca abaixo se Banner Superior de Abate estiver ativo!)
            if (_bossTopWrap != null)
            {
                bool killActive = _hardcoreKillHud != null && _hardcoreKillHud.IsModalVisible;
                _bossTopWrap.style.top = killActive ? 88 : 14;
            }
            if (_bossBarCard != null)
            {
                bool showBoss = lockInfo.HasTarget && lockInfo.IsBoss;
                _bossBarCard.style.display = showBoss ? DisplayStyle.Flex : DisplayStyle.None;
                if (showBoss)
                {
                    _bossNameLbl.text = $"{lockInfo.RoleTag}  {lockInfo.TargetName.ToUpperInvariant()}";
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

            // 3. Retícula 3D de Lock-On + Lead Pip preditivo sobre a nave inimiga travada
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
                    if (_lockReticleImg != null) _lockReticleImg.tintColor = lockTint;
                    int lockDistInt = Mathf.RoundToInt(lockInfo.DistanceMeters);
                    bool targetSwitched = !string.Equals(_lastLockTargetName, lockInfo.TargetName, StringComparison.Ordinal);
                    if (targetSwitched)
                    {
                        _lastLockTargetName = lockInfo.TargetName;
                        _lockRoleBadge.text = lockInfo.RoleTag;
                        _lockRoleBadge.style.color = lockInfo.IsBoss ? new Color(1.00f, 0.84f, 0.32f) : new Color(1.00f, 0.62f, 0.52f);
                    }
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
                        _leadPip.style.display = DisplayStyle.Flex;
                        _leadPip.style.left = leadPx.x - 10f;
                        _leadPip.style.top = leadPx.y - 10f;
                    }
                    else
                    {
                        _leadPip.style.display = DisplayStyle.None;
                    }
                }
                else
                {
                    _lockBoxRoot.style.display = DisplayStyle.None;
                    _leadPip.style.display = DisplayStyle.None;
                }
            }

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
            if (kb != null && kb.uKey.wasPressedThisFrame && !GameInputBindings.IsTextInputFocused())
            {
                if (IsPropulsionModalOpen || !UIInputBlocker.IsModalOpen)
                    TogglePropulsionModal();
            }

            RefreshNow();
            _propulsionControl?.TickPlasma(Time.unscaledDeltaTime);
            _uniqueSkillUxOverlay?.Sync(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (_flightCtrl != null)
            {
                _flightCtrl.OnHardcoreKillEvent -= HandleHardcoreKillEvent;
                _flightCtrl.OnCosmicStoryModalRequested -= OpenCosmicStoryModal;
            }
            _uniqueSkillUxOverlay?.Dispose();
            _uniqueSkillUxOverlay = null;
            CloseCosmicStoryModal();
            _hardcoreKillHud?.HideImmediate();
            _hardcoreKillHud = null;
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

        private void SyncPickAreas(bool register)
        {
            VisualElement[] panels = { _shortcutsBar, _radarCard, _telCard, _mineRemoteDock, _combatDock, _dockCard, _expandedMapOverlay };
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
            rowBtn.style.backgroundColor = canEnter
                ? new Color(0.06f, 0.30f, 0.18f, 0.96f)
                : new Color(0.26f, 0.05f, 0.07f, 0.94f);

            Color rim = canEnter
                ? (selected ? new Color(1.00f, 0.86f, 0.30f, 1f) : new Color(0.36f, 1.00f, 0.62f, 0.95f))
                : new Color(1.00f, 0.26f, 0.30f, selected ? 1f : 0.85f);
            float bw = selected ? 2.0f : 1.4f;
            rowBtn.style.borderTopWidth = bw; rowBtn.style.borderBottomWidth = bw;
            rowBtn.style.borderLeftWidth = bw; rowBtn.style.borderRightWidth = bw;
            rowBtn.style.borderTopColor = rim; rowBtn.style.borderBottomColor = rim;
            rowBtn.style.borderLeftColor = rim; rowBtn.style.borderRightColor = rim;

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

            _propulsionControl?.Dispose();
            _propulsionControl = null;
            _tutorialOverlay?.Dispose();
            _tutorialOverlay = null;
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
            _cosmicSandStyleSheet = Resources.Load<StyleSheet>(CosmicSandBarUssResource);
            if (_cosmicSandStyleSheet != null)
                _container.styleSheets.Add(_cosmicSandStyleSheet);
            hostRoot.Add(_container);

            // ==================== CAMADA CSS/USS DE BURACO DE MINHOCA, COROA SOLAR, BURACO NEGRO/MAGNETOSFERA & EXPLOSÃO DAS MINAS ====================
            BuildWormholeCssOverlay();
            BuildSolarCssOverlay();
            BuildBlackHoleAndMagneticOverlay();
            BuildMineBlastCssOverlay();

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
                image = LoadSpaceArt(MothershipLoadoutSystem.CrosshairResourcePath),
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = new Color(0.56f, 0.96f, 1.00f, 0.88f)
            };
            _crosshairImg.pickingMode = PickingMode.Ignore;
            _crosshairImg.style.width = 66;
            _crosshairImg.style.height = 66;
            centerReticleWrap.Add(_crosshairImg);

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
                image = LoadSpaceArt(MothershipLoadoutSystem.LockReticleResourcePath),
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = new Color(1.00f, 0.36f, 0.28f, 0.94f)
            };
            _lockReticleImg.pickingMode = PickingMode.Ignore;
            _lockReticleImg.style.width = 112;
            _lockReticleImg.style.height = 112;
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

            var lockMetaStack = new VisualElement();
            lockMetaStack.pickingMode = PickingMode.Ignore;
            lockMetaStack.style.position = Position.Absolute;
            lockMetaStack.style.top = 114;
            lockMetaStack.style.left = -48;
            lockMetaStack.style.width = 208;
            lockMetaStack.style.alignItems = Align.Center;
            _lockBoxRoot.Add(lockMetaStack);

            _lockNameDistLbl = new Label("INTERCEPTOR · 120 m");
            _lockNameDistLbl.pickingMode = PickingMode.Ignore;
            _lockNameDistLbl.style.fontSize = 10;
            _lockNameDistLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lockNameDistLbl.style.color = Color.white;
            _lockNameDistLbl.style.backgroundColor = new Color(0.03f, 0.06f, 0.14f, 0.80f);
            _lockNameDistLbl.style.paddingLeft = 6; _lockNameDistLbl.style.paddingRight = 6;
            _lockNameDistLbl.style.paddingTop = 1; _lockNameDistLbl.style.paddingBottom = 1;
            _lockNameDistLbl.style.borderTopLeftRadius = 4; _lockNameDistLbl.style.borderTopRightRadius = 4;
            _lockNameDistLbl.style.borderBottomLeftRadius = 4; _lockNameDistLbl.style.borderBottomRightRadius = 4;
            _lockNameDistLbl.style.marginBottom = 3;
            lockMetaStack.Add(_lockNameDistLbl);

            _lockShieldBg = new VisualElement();
            _lockShieldBg.pickingMode = PickingMode.Ignore;
            _lockShieldBg.style.width = 132;
            _lockShieldBg.style.height = 4;
            _lockShieldBg.style.marginBottom = 2;
            _lockShieldBg.style.backgroundColor = new Color(0.05f, 0.10f, 0.22f, 0.92f);
            _lockShieldBg.style.borderTopLeftRadius = 2; _lockShieldBg.style.borderTopRightRadius = 2;
            _lockShieldBg.style.borderBottomLeftRadius = 2; _lockShieldBg.style.borderBottomRightRadius = 2;
            _lockShieldBg.style.overflow = Overflow.Hidden;
            lockMetaStack.Add(_lockShieldBg);

            _lockShieldFill = new VisualElement();
            _lockShieldFill.pickingMode = PickingMode.Ignore;
            _lockShieldFill.style.height = 4;
            _lockShieldFill.style.width = Length.Percent(100);
            _lockShieldFill.style.backgroundColor = new Color(0.24f, 0.86f, 1.00f);
            _lockShieldBg.Add(_lockShieldFill);

            var lockHpBg = new VisualElement();
            lockHpBg.pickingMode = PickingMode.Ignore;
            lockHpBg.style.width = 132;
            lockHpBg.style.height = 5;
            lockHpBg.style.backgroundColor = new Color(0.18f, 0.04f, 0.06f, 0.92f);
            lockHpBg.style.borderTopLeftRadius = 2; lockHpBg.style.borderTopRightRadius = 2;
            lockHpBg.style.borderBottomLeftRadius = 2; lockHpBg.style.borderBottomRightRadius = 2;
            lockHpBg.style.overflow = Overflow.Hidden;
            lockMetaStack.Add(lockHpBg);

            _lockHpPlasmaBar = new AnunnakiPlasmaBarElement(
                new Color(0.96f, 0.22f, 0.28f),
                new Color(1.00f, 0.64f, 0.42f),
                segments: 0,
                slantPx: 2.5f);
            lockHpBg.Add(_lockHpPlasmaBar);

            // Lead Pip balístico preditivo (ponto futuro de interceptação do alvo)
            _leadPip = new VisualElement { name = "SpaceBallisticLeadPip" };
            _leadPip.pickingMode = PickingMode.Ignore;
            _leadPip.style.position = Position.Absolute;
            _leadPip.style.width = 20;
            _leadPip.style.height = 20;
            _leadPip.style.alignItems = Align.Center;
            _leadPip.style.justifyContent = Justify.Center;
            _leadPip.style.backgroundColor = new Color(0.24f, 0.94f, 1.00f, 0.14f);
            Color leadRim = new Color(1.00f, 0.86f, 0.28f, 0.95f);
            _leadPip.style.borderTopWidth = 1.8f; _leadPip.style.borderBottomWidth = 1.8f;
            _leadPip.style.borderLeftWidth = 1.8f; _leadPip.style.borderRightWidth = 1.8f;
            _leadPip.style.borderTopColor = leadRim; _leadPip.style.borderBottomColor = leadRim;
            _leadPip.style.borderLeftColor = leadRim; _leadPip.style.borderRightColor = leadRim;
            _leadPip.style.borderTopLeftRadius = 10; _leadPip.style.borderTopRightRadius = 10;
            _leadPip.style.borderBottomLeftRadius = 10; _leadPip.style.borderBottomRightRadius = 10;
            _leadPip.style.display = DisplayStyle.None;
            _tacticalLayer.Add(_leadPip);

            var leadDot = new VisualElement();
            leadDot.pickingMode = PickingMode.Ignore;
            leadDot.style.width = 4;
            leadDot.style.height = 4;
            leadDot.style.borderTopLeftRadius = 2; leadDot.style.borderTopRightRadius = 2;
            leadDot.style.borderBottomLeftRadius = 2; leadDot.style.borderBottomRightRadius = 2;
            leadDot.style.backgroundColor = new Color(1.00f, 0.92f, 0.45f, 0.98f);
            _leadPip.Add(leadDot);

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

            _bossNameLbl = new Label("[DREADNOUGHT] CAPITÂNIA ORBITAL");
            _bossNameLbl.pickingMode = PickingMode.Ignore;
            _bossNameLbl.style.fontSize = 12;
            _bossNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bossNameLbl.style.color = new Color(1.00f, 0.84f, 0.34f);
            bossHdrRow.Add(_bossNameLbl);

            _bossMetaLbl = new Label("ESCUDO 0/0 · CASCO 0/0");
            _bossMetaLbl.pickingMode = PickingMode.Ignore;
            _bossMetaLbl.style.fontSize = 10;
            _bossMetaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bossMetaLbl.style.color = new Color(0.86f, 0.94f, 1.00f);
            bossHdrRow.Add(_bossMetaLbl);

            var bossShieldBg = new VisualElement();
            bossShieldBg.pickingMode = PickingMode.Ignore;
            bossShieldBg.style.height = 6;
            bossShieldBg.style.marginBottom = 4;
            bossShieldBg.style.backgroundColor = new Color(0.06f, 0.10f, 0.22f, 0.96f);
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

            // ==================== TOP-RIGHT: BARRA DE ATALHOS (ESTILO MUNDO ABERTO) ====================
            _shortcutsBar = new VisualElement { name = "SpaceShortcutsBar" };
            _shortcutsBar.style.position = Position.Absolute;
            _shortcutsBar.style.top = 14;
            _shortcutsBar.style.right = 18;
            _shortcutsBar.style.flexDirection = FlexDirection.Row;
            _shortcutsBar.style.alignItems = Align.Center;
            _container.Add(_shortcutsBar);

            _shipMenuBtn = CreateHudButton(LocalizationCatalog.T("[C] NAVE & EQUIPS", "[C] SHIP & GEAR"), new Color(0.54f, 0.36f, 0.08f, 0.96f));
            _shipMenuBtn.name = "SpaceBtnShipMenu";
            _shipMenuBtn.style.height = 34;
            _shipMenuBtn.style.marginRight = 6;
            Color goldRim = new Color(1.00f, 0.80f, 0.28f, 0.95f);
            _shipMenuBtn.style.borderTopColor = goldRim; _shipMenuBtn.style.borderBottomColor = goldRim;
            _shipMenuBtn.style.borderLeftColor = goldRim; _shipMenuBtn.style.borderRightColor = goldRim;
            _shipMenuBtn.clicked += () => _onOpenShipMenu?.Invoke();
            _shortcutsBar.Add(_shipMenuBtn);

            _cosmicStoryShortcutBtn = CreateHudButton(LocalizationCatalog.T("✦ [K] HISTÓRIA", "✦ [K] STORY"), new Color(0.46f, 0.14f, 0.34f, 0.96f));
            _cosmicStoryShortcutBtn.name = "SpaceBtnCosmicStory";
            _cosmicStoryShortcutBtn.style.height = 34;
            _cosmicStoryShortcutBtn.style.marginRight = 6;
            Color storyRim = new Color(1.00f, 0.72f, 0.28f, 0.96f);
            _cosmicStoryShortcutBtn.style.borderTopColor = storyRim; _cosmicStoryShortcutBtn.style.borderBottomColor = storyRim;
            _cosmicStoryShortcutBtn.style.borderLeftColor = storyRim; _cosmicStoryShortcutBtn.style.borderRightColor = storyRim;
            _cosmicStoryShortcutBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                OpenCosmicStoryModal();
            };
            _shortcutsBar.Add(_cosmicStoryShortcutBtn);

            _toggleRadarBtn = CreateHudButton(LocalizationCatalog.T("[M] MAPA", "[M] MAP"), new Color(0.08f, 0.26f, 0.44f, 0.94f));
            _toggleRadarBtn.name = "SpaceBtnToggleRadar";
            _toggleRadarBtn.style.height = 34;
            _toggleRadarBtn.style.marginRight = 6;
            _toggleRadarBtn.clicked += ToggleRadarCollapsed;
            _shortcutsBar.Add(_toggleRadarBtn);

            _tutorialBtn = CreateHudButton("?", new Color(0.10f, 0.28f, 0.42f, 0.95f));
            _tutorialBtn.name = "SpaceBtnFlightTutorial";
            _tutorialBtn.tooltip = LocalizationCatalog.T(
                "Tutorial de Controles & Sensibilidade da Nave",
                "Ship Controls & Sensitivity Tutorial");
            _tutorialBtn.style.height = 34;
            _tutorialBtn.style.width = 34;
            _tutorialBtn.style.marginRight = 6;
            Color tutRim = new Color(0.32f, 0.90f, 1.00f, 0.92f);
            _tutorialBtn.style.borderTopColor = tutRim; _tutorialBtn.style.borderBottomColor = tutRim;
            _tutorialBtn.style.borderLeftColor = tutRim; _tutorialBtn.style.borderRightColor = tutRim;
            _tutorialBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                OpenSpaceFlightTutorial();
            };
            _shortcutsBar.Add(_tutorialBtn);

            _settingsBtn = CreateHudButton(string.Empty, new Color(0.12f, 0.20f, 0.36f, 0.94f));
            _settingsBtn.name = "SpaceBtnSettings";
            _settingsBtn.style.height = 34;
            _settingsBtn.style.width = 36;
            _settingsBtn.style.marginRight = 6;
            _settingsBtn.style.alignItems = Align.Center;
            _settingsBtn.style.justifyContent = Justify.Center;
            var gearTex = SpaceFlightTutorialOverlay.LoadTutorialTexture(SpaceFlightTutorialOverlay.IconSettingsGear);
            if (gearTex != null)
            {
                var gearIcon = new VisualElement();
                gearIcon.pickingMode = PickingMode.Ignore;
                gearIcon.style.width = 22;
                gearIcon.style.height = 22;
                gearIcon.style.backgroundImage = new StyleBackground(gearTex);
                gearIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                _settingsBtn.Add(gearIcon);
            }
            else
            {
                _settingsBtn.text = "CFG";
            }
            _settingsBtn.clicked += () => _onOpenSettings?.Invoke();
            _shortcutsBar.Add(_settingsBtn);

            _returnBtn = CreateHudButton(LocalizationCatalog.T("NAVE-MÃE · BASE", "MOTHERSHIP · BASE"), new Color(0.14f, 0.24f, 0.42f, 0.95f));
            _returnBtn.name = "SpaceBtnReturnInterior";
            _returnBtn.style.height = 34;
            _returnBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                if (_flightCtrl != null && _flightCtrl.IsActive)
                {
                    if (_flightCtrl.IsDockedAtPlanetaryMothership)
                    {
                        _flightCtrl.TryRequestDockOrConquer();
                    }
                    else
                    {
                        ActivateStarMapBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
                    }
                    return;
                }
                _onReturnToMotherShip?.Invoke();
            };
            _shortcutsBar.Add(_returnBtn);

            // ==================== RIGHT: MAPA DO UNIVERSO COMPACTO (SEMPRE LIGADO) ====================
            _radarCard = CreateGlassPanel();
            _radarCard.name = "SpaceRadarCard";
            _radarCard.style.position = Position.Absolute;
            _radarCard.style.top = 56;
            _radarCard.style.right = 18;
            _radarCard.style.width = 320;
            _radarCard.style.flexDirection = FlexDirection.Column;
            _radarCard.style.overflow = Overflow.Hidden;
            _radarCard.style.paddingLeft = 9;
            _radarCard.style.paddingRight = 9;
            _radarCard.style.paddingTop = 8;
            _radarCard.style.paddingBottom = 9;
            _container.Add(_radarCard);

            var mapHeader = new VisualElement();
            mapHeader.style.flexDirection = FlexDirection.Row;
            mapHeader.style.alignItems = Align.Center;
            mapHeader.style.marginBottom = 6;
            mapHeader.style.flexShrink = 0;
            _radarCard.Add(mapHeader);

            _radarTitle = new Label("MAPA DO UNIVERSO");
            _radarTitle.pickingMode = PickingMode.Ignore;
            _radarTitle.style.fontSize = 11;
            _radarTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _radarTitle.style.color = new Color(0.32f, 0.92f, 1.00f);
            _radarTitle.style.flexGrow = 1;
            _radarTitle.style.flexShrink = 1;
            _radarTitle.style.overflow = Overflow.Hidden;
            mapHeader.Add(_radarTitle);

            if (_starMapSun3DStage == null)
                _starMapSun3DStage = new SpaceStarMapSun3DStage();
            _compactMap = new SpaceUniverseStarMapView(() => _flightCtrl, () => _session, expanded: false, sharedSunStage: _starMapSun3DStage);
            _compactMap.Root.style.height = 292;
            _compactMap.Root.style.minHeight = 292;
            _compactMap.Root.style.flexGrow = 0;
            _compactMap.Root.style.flexShrink = 0;
            WireStarMapEvents(_compactMap);

            mapHeader.Add(CreateMapIconButton("-", LocalizationCatalog.T("Afastar", "Zoom out"), () => _compactMap.ZoomBy(1f / 1.35f)));
            mapHeader.Add(CreateMapIconButton("+", LocalizationCatalog.T("Aproximar", "Zoom in"), () => _compactMap.ZoomBy(1.35f)));
            mapHeader.Add(CreateMapIconButton("NAVE", LocalizationCatalog.T("Centralizar na Nave-Mãe", "Center on mothership"), () => _compactMap.CenterOnShip()));
            mapHeader.Add(CreateMapIconButton("[M]", LocalizationCatalog.T("[M] Abrir mapa expandido", "[M] Open expanded map"), () => SetStarMapExpanded(true)));

            _radarCard.Add(_compactMap.Root);

            _mapInfoLabel = new Label();
            _mapInfoLabel.pickingMode = PickingMode.Ignore;
            _mapInfoLabel.enableRichText = true;
            _mapInfoLabel.style.fontSize = 10;
            _mapInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            _mapInfoLabel.style.color = new Color(0.84f, 0.93f, 1.00f);
            _mapInfoLabel.style.marginTop = 6;
            _mapInfoLabel.style.flexShrink = 0;
            _radarCard.Add(_mapInfoLabel);

            _warpBtn = CreateHudButton("[TAB] DOBRA QUÂNTICA", new Color(0.74f, 0.52f, 0.10f, 0.96f));
            _warpBtn.name = "SpaceBtnWarp";
            _warpBtn.style.height = 34;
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
            _propulsionControl = new SpacePropulsionControlView(_container, _container, () => _flightCtrl, RefreshNow);
            _telCard = _propulsionControl.HudCard;

            // ==================== BOTTOM-CENTER: ALERTA + ÓRBITA + TOOLTIP 8 FASES + FAIXA AO VIVO 8 FASES + DOCK AAA ====================
            var centerWrap = new VisualElement();
            centerWrap.pickingMode = PickingMode.Ignore;
            centerWrap.style.position = Position.Absolute;
            centerWrap.style.bottom = 14;
            centerWrap.style.left = 0;
            centerWrap.style.right = 0;
            centerWrap.style.alignItems = Align.Center;
            _container.Add(centerWrap);

            _warningPill = new Label();
            _warningPill.pickingMode = PickingMode.Ignore;
            _warningPill.style.fontSize = 12;
            _warningPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            _warningPill.style.backgroundColor = new Color(0.22f, 0.05f, 0.06f, 0.92f);
            _warningPill.style.paddingLeft = 14; _warningPill.style.paddingRight = 14;
            _warningPill.style.paddingTop = 5; _warningPill.style.paddingBottom = 5;
            _warningPill.style.marginBottom = 6;
            _warningPill.style.borderTopLeftRadius = 8; _warningPill.style.borderTopRightRadius = 8;
            _warningPill.style.borderBottomLeftRadius = 8; _warningPill.style.borderBottomRightRadius = 8;
            _warningPill.style.display = DisplayStyle.None;
            centerWrap.Add(_warningPill);

            // ==================== BOTTOM-RIGHT LATERAL: AVISO DE ÓRBITA / ENTRAR NO PLANETA ([F]) ====================
            // Alinhado à coluna direita do Mapa do Universo (right: 18, width: 320), logo acima da Rádio Cósmica,
            // deixando o centro da tela e a nave 3D 100% livres.
            _dockCard = CreateGlassPanel();
            _dockCard.name = "SpaceOrbitDockCard";
            _dockCard.style.position = Position.Absolute;
            _dockCard.style.right = 18;
            _dockCard.style.bottom = 84;
            _dockCard.style.width = 320;
            _dockCard.style.paddingLeft = 14; _dockCard.style.paddingRight = 14;
            _dockCard.style.paddingTop = 10; _dockCard.style.paddingBottom = 10;
            _dockCard.style.alignItems = Align.Center;
            Color gold = new Color(1.00f, 0.80f, 0.26f, 0.96f);
            _dockCard.style.borderTopColor = gold; _dockCard.style.borderBottomColor = gold;
            _dockCard.style.borderLeftColor = gold; _dockCard.style.borderRightColor = gold;
            _dockCard.style.display = DisplayStyle.None;
            _container.Add(_dockCard);

            _dockTitle = new Label("ÓRBITA PLANETÁRIA");
            _dockTitle.pickingMode = PickingMode.Ignore;
            _dockTitle.style.fontSize = 13;
            _dockTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dockTitle.style.whiteSpace = WhiteSpace.Normal;
            _dockTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            _dockTitle.style.color = new Color(1.00f, 0.88f, 0.42f);
            _dockCard.Add(_dockTitle);

            _dockSub = new Label();
            _dockSub.pickingMode = PickingMode.Ignore;
            _dockSub.style.fontSize = 11;
            _dockSub.style.marginTop = 3;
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

            _tooltipIconImg = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            _tooltipIconImg.pickingMode = PickingMode.Ignore;
            _tooltipIconImg.style.width = 58;
            _tooltipIconImg.style.height = 58;
            _tooltipIconImg.style.flexShrink = 0;
            _tooltipIconImg.style.marginRight = 11;
            _tooltipIconImg.style.borderTopLeftRadius = 8; _tooltipIconImg.style.borderTopRightRadius = 8;
            _tooltipIconImg.style.borderBottomLeftRadius = 8; _tooltipIconImg.style.borderBottomRightRadius = 8;
            _tooltipIconImg.style.borderTopWidth = 1.5f; _tooltipIconImg.style.borderBottomWidth = 1.5f;
            _tooltipIconImg.style.borderLeftWidth = 1.5f; _tooltipIconImg.style.borderRightWidth = 1.5f;
            Color tipRim = new Color(0.32f, 0.92f, 1.00f, 0.85f);
            _tooltipIconImg.style.borderTopColor = tipRim; _tooltipIconImg.style.borderBottomColor = tipRim;
            _tooltipIconImg.style.borderLeftColor = tipRim; _tooltipIconImg.style.borderRightColor = tipRim;
            _skillTooltipCard.Add(_tooltipIconImg);

            var tooltipBody = new VisualElement();
            tooltipBody.pickingMode = PickingMode.Ignore;
            tooltipBody.style.flexGrow = 1;
            tooltipBody.style.flexShrink = 1;
            _skillTooltipCard.Add(tooltipBody);

            _tooltipTitleLbl = new Label();
            _tooltipTitleLbl.pickingMode = PickingMode.Ignore;
            _tooltipTitleLbl.style.fontSize = 12;
            _tooltipTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tooltipTitleLbl.style.color = new Color(1.00f, 0.88f, 0.40f);
            tooltipBody.Add(_tooltipTitleLbl);

            _tooltipMetaLbl = new Label();
            _tooltipMetaLbl.pickingMode = PickingMode.Ignore;
            _tooltipMetaLbl.style.fontSize = 10;
            _tooltipMetaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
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

            // Faixa AAA Sagrada de Recarga Suave & Harmoniosa + Telemetria 8 Fases com Areia Cósmica Fluídica (%)
            _phaseRibbonCard = new VisualElement { name = "SpaceLive8PhaseRibbon" };
            _phaseRibbonCard.pickingMode = PickingMode.Ignore;
            _phaseRibbonCard.AddToClassList("cosmic-sand-ribbon");
            _phaseRibbonCard.style.display = DisplayStyle.None;
            centerWrap.Add(_phaseRibbonCard);

            // Moldura externa AAA 9-slice com cantoneiras de diamante sagrado (hud_frame_sacred_phase_panel)
            _phaseRibbonPanelFrame = new VisualElement { name = "SpaceSacredPhasePanelFrame" };
            _phaseRibbonPanelFrame.pickingMode = PickingMode.Ignore;
            _phaseRibbonPanelFrame.AddToClassList("cosmic-sand-panel-frame");
            var panelFrameTex = LoadSpaceArt(SacredPhasePanelFrameTextureResource);
            if (panelFrameTex != null)
            {
                _phaseRibbonPanelFrame.style.backgroundImage = new StyleBackground(panelFrameTex);
                _phaseRibbonPanelFrame.style.unitySliceLeft = 124;
                _phaseRibbonPanelFrame.style.unitySliceRight = 124;
                _phaseRibbonPanelFrame.style.unitySliceTop = 88;
                _phaseRibbonPanelFrame.style.unitySliceBottom = 88;
                _phaseRibbonPanelFrame.style.unitySliceScale = 0.25f;
            }
            _phaseRibbonCard.Add(_phaseRibbonPanelFrame);

            var bodyRow = new VisualElement { name = "SpaceCosmicSandBodyRow" };
            bodyRow.pickingMode = PickingMode.Ignore;
            bodyRow.AddToClassList("cosmic-sand-body-row");
            _phaseRibbonCard.Add(bodyRow);

            // Medalhão vetorial 60fps com Geometria Sagrada específica (Metatron/Merkaba no Escudo, Flor da Vida na Cura)
            _phaseRibbonSigilBadge = new SacredFieldSigilBadgeElement();
            bodyRow.Add(_phaseRibbonSigilBadge);

            var contentCol = new VisualElement { name = "SpaceCosmicSandContentCol" };
            contentCol.pickingMode = PickingMode.Ignore;
            contentCol.AddToClassList("cosmic-sand-content-col");
            bodyRow.Add(contentCol);

            // Linha 1: [Hotkey] NOME + FASE X/8 à esquerda | TIMER + % à direita (zero quebra/sobreposição!)
            var phaseHdrRow = new VisualElement { name = "SpaceCosmicSandHeader" };
            phaseHdrRow.pickingMode = PickingMode.Ignore;
            phaseHdrRow.AddToClassList("cosmic-sand-header");
            contentCol.Add(phaseHdrRow);

            var phaseHdrLeft = new VisualElement { name = "SpaceCosmicSandHeaderLeft" };
            phaseHdrLeft.pickingMode = PickingMode.Ignore;
            phaseHdrLeft.AddToClassList("cosmic-sand-header-left");
            phaseHdrRow.Add(phaseHdrLeft);

            _phaseRibbonHotkeyChip = new Label("[3]") { name = "SpaceCosmicSandHotkeyChip" };
            _phaseRibbonHotkeyChip.pickingMode = PickingMode.Ignore;
            _phaseRibbonHotkeyChip.AddToClassList("cosmic-sand-hotkey-chip");
            phaseHdrLeft.Add(_phaseRibbonHotkeyChip);

            _phaseRibbonTitle = new Label("CAMPO FORÇA") { name = "SpaceCosmicSandTitle" };
            _phaseRibbonTitle.pickingMode = PickingMode.Ignore;
            _phaseRibbonTitle.AddToClassList("cosmic-sand-title");
            phaseHdrLeft.Add(_phaseRibbonTitle);

            _phaseRibbonPhasePill = new Label("FASE 1/8") { name = "SpaceCosmicSandPhasePill" };
            _phaseRibbonPhasePill.pickingMode = PickingMode.Ignore;
            _phaseRibbonPhasePill.AddToClassList("cosmic-sand-phase-pill");
            phaseHdrLeft.Add(_phaseRibbonPhasePill);

            var phaseHdrRight = new VisualElement { name = "SpaceCosmicSandHeaderRight" };
            phaseHdrRight.pickingMode = PickingMode.Ignore;
            phaseHdrRight.AddToClassList("cosmic-sand-header-right");
            phaseHdrRow.Add(phaseHdrRight);

            _phaseRibbonTimerChip = new Label("0.0s") { name = "SpaceCosmicSandTimerChip" };
            _phaseRibbonTimerChip.pickingMode = PickingMode.Ignore;
            _phaseRibbonTimerChip.AddToClassList("cosmic-sand-timer-chip");
            phaseHdrRight.Add(_phaseRibbonTimerChip);

            _phaseRibbonPctPill = new Label("0%") { name = "SpaceCosmicSandPctPill" };
            _phaseRibbonPctPill.pickingMode = PickingMode.Ignore;
            _phaseRibbonPctPill.AddToClassList("cosmic-sand-pct-pill");
            phaseHdrRight.Add(_phaseRibbonPctPill);

            // Linha 2 dedicada ao nome/efeito da fase atual (totalmente livre de colisão!)
            var subtitleRow = new VisualElement { name = "SpaceCosmicSandSubtitleRow" };
            subtitleRow.pickingMode = PickingMode.Ignore;
            subtitleRow.AddToClassList("cosmic-sand-subtitle-row");
            contentCol.Add(subtitleRow);

            _phaseRibbonStepLbl = new Label { name = "SpaceCosmicSandStep" };
            _phaseRibbonStepLbl.pickingMode = PickingMode.Ignore;
            _phaseRibbonStepLbl.AddToClassList("cosmic-sand-step");
            subtitleRow.Add(_phaseRibbonStepLbl);

            // Canaleta AAA: Moldura Metálica 9-Slice + Câmara de Vidro com Areia Cósmica Fluídica (Painter2D)
            var sandBarShell = new VisualElement { name = "SpaceCosmicSandBarShell" };
            sandBarShell.pickingMode = PickingMode.Ignore;
            sandBarShell.AddToClassList("cosmic-sand-bar-shell");
            contentCol.Add(sandBarShell);

            var sandChamber = new VisualElement { name = "SpaceCosmicSandChamber" };
            sandChamber.pickingMode = PickingMode.Ignore;
            sandChamber.AddToClassList("cosmic-sand-chamber");
            sandBarShell.Add(sandChamber);

            _cosmicSandBar = new CosmicSandProgressBarElement();
            sandChamber.Add(_cosmicSandBar);

            // 8 micro-nós harmônicos discretos das fases ao longo da base interna da câmara
            var phaseRail = new VisualElement { name = "SpaceCosmicSandPhaseRail" };
            phaseRail.pickingMode = PickingMode.Ignore;
            phaseRail.AddToClassList("cosmic-sand-phase-rail");
            sandChamber.Add(phaseRail);

            _phaseRibbonSegments = new VisualElement[MothershipLoadoutSystem.PhasesPerSkill];
            for (int seg = 0; seg < _phaseRibbonSegments.Length; seg++)
            {
                var el = new VisualElement { name = $"SpaceCosmicSandPhasePip_{seg}" };
                el.pickingMode = PickingMode.Ignore;
                el.AddToClassList("cosmic-sand-phase-pip");
                if (seg == _phaseRibbonSegments.Length - 1)
                    el.AddToClassList("cosmic-sand-phase-pip--last");
                phaseRail.Add(el);
                _phaseRibbonSegments[seg] = el;
            }

            _cosmicSandCenterLbl = new Label("0%") { name = "SpaceCosmicSandCenterReadout" };
            _cosmicSandCenterLbl.pickingMode = PickingMode.Ignore;
            _cosmicSandCenterLbl.AddToClassList("cosmic-sand-center-label");
            sandChamber.Add(_cosmicSandCenterLbl);

            _cosmicSandFrameOverlay = new VisualElement { name = "SpaceCosmicSandFrameBezel" };
            _cosmicSandFrameOverlay.pickingMode = PickingMode.Ignore;
            _cosmicSandFrameOverlay.AddToClassList("cosmic-sand-frame-overlay");
            var sandFrameTex = LoadSpaceArt(CosmicSandBarFrameTextureResource);
            if (sandFrameTex != null)
            {
                _cosmicSandFrameOverlay.style.backgroundImage = new StyleBackground(sandFrameTex);
                _cosmicSandFrameOverlay.style.unitySliceLeft = 250;
                _cosmicSandFrameOverlay.style.unitySliceRight = 250;
                _cosmicSandFrameOverlay.style.unitySliceTop = 38;
                _cosmicSandFrameOverlay.style.unitySliceBottom = 38;
                _cosmicSandFrameOverlay.style.unitySliceScale = 0.22f;
            }
            sandBarShell.Add(_cosmicSandFrameOverlay);

            // --- Controle Flutuante Contextual de Detonação Remota [H] para Minas Cósmicas Flutuantes ---
            _mineRemoteDock = new VisualElement { name = "SpaceMineRemoteDock" };
            _mineRemoteDock.AddToClassList("mine-remote-dock");
            _mineRemoteDock.style.display = DisplayStyle.None;
            centerWrap.Add(_mineRemoteDock);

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

            _mineRemoteStatusLbl = new Label(LocalizationCatalog.T("MINAS FLUTUANTES: 0/3", "FLOATING MINES: 0/3"));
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

            // --- Dock Principal Inferior da Nave (Vitais + 7 Botões AAA com Arte 512x512 + 8 Pips + Cortina CD) ---
            _combatDock = CreateGlassPanel();
            _combatDock.name = "SpaceShipSkillsAndVitalsDock";
            _combatDock.style.width = 780;
            _combatDock.style.paddingLeft = 14; _combatDock.style.paddingRight = 14;
            _combatDock.style.paddingTop = 10; _combatDock.style.paddingBottom = 10;
            _combatDock.style.flexDirection = FlexDirection.Column;
            centerWrap.Add(_combatDock);

            // Faixa compacta de Frota Orbital ([F1]/[F2]/[F3]) + Barra de Supremacia Orbital (Cabo de Guerra)
            var fleetRow = new VisualElement { name = "SpaceFleetSupremacyStrip" };
            fleetRow.style.flexDirection = FlexDirection.Row;
            fleetRow.style.alignItems = Align.Center;
            fleetRow.style.marginBottom = 5;
            _combatDock.Add(fleetRow);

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
                var fb = CreateHudButton(orderLabels[f], new Color(0.05f, 0.12f, 0.24f, 0.92f));
                fb.name = "SpaceFleetOrderBtn_" + capturedOrder;
                fb.style.height = 18;
                fb.style.fontSize = 9;
                fb.style.paddingLeft = 7;
                fb.style.paddingRight = 7;
                fb.style.marginRight = 4;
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
            supWrap.style.flexGrow = 1;
            supWrap.style.height = 16;
            supWrap.style.marginLeft = 4;
            supWrap.style.backgroundColor = new Color(0.03f, 0.05f, 0.10f, 0.94f);
            supWrap.style.borderTopWidth = 1f; supWrap.style.borderBottomWidth = 1f;
            supWrap.style.borderLeftWidth = 1f; supWrap.style.borderRightWidth = 1f;
            Color supRim = new Color(0.32f, 0.86f, 1.00f, 0.45f);
            supWrap.style.borderTopColor = supRim; supWrap.style.borderBottomColor = supRim;
            supWrap.style.borderLeftColor = supRim; supWrap.style.borderRightColor = supRim;
            supWrap.style.borderTopLeftRadius = 4; supWrap.style.borderTopRightRadius = 4;
            supWrap.style.borderBottomLeftRadius = 4; supWrap.style.borderBottomRightRadius = 4;
            supWrap.style.overflow = Overflow.Hidden;
            supWrap.style.justifyContent = Justify.Center;
            fleetRow.Add(supWrap);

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
            _fleetSupremacyLbl.style.fontSize = 8;
            _fleetSupremacyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _fleetSupremacyLbl.style.color = Color.white;
            _fleetSupremacyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            supWrap.Add(_fleetSupremacyLbl);

            // Linha de Vitais: Casco / Campo de Força / Energia (Barras de Plasma Anunnaki com GhostFill)
            var vitalsRow = new VisualElement();
            vitalsRow.pickingMode = PickingMode.Ignore;
            vitalsRow.style.flexDirection = FlexDirection.Row;
            vitalsRow.style.justifyContent = Justify.SpaceBetween;
            vitalsRow.style.marginBottom = 6;
            _combatDock.Add(vitalsRow);

            BuildVitalBar(vitalsRow, new Color(0.12f, 0.78f, 0.48f), new Color(0.56f, 1.00f, 0.78f), out _hullPlasmaBar, out _hullLbl);
            BuildVitalBar(vitalsRow, new Color(0.12f, 0.74f, 0.98f), new Color(0.62f, 0.98f, 1.00f), out _shieldPlasmaBar, out _shieldLbl);
            BuildVitalBar(vitalsRow, new Color(0.94f, 0.62f, 0.14f), new Color(1.00f, 0.92f, 0.48f), out _energyPlasmaBar, out _energyLbl, isLast: true);

            // Faixa de atributos + botão rápido Menu da Nave
            var infoRow = new VisualElement();
            infoRow.style.flexDirection = FlexDirection.Row;
            infoRow.style.justifyContent = Justify.SpaceBetween;
            infoRow.style.alignItems = Align.Center;
            infoRow.style.marginBottom = 7;
            _combatDock.Add(infoRow);

            _statsStripLbl = new Label("ATQ 28 · DEF 14 · VEL 85 m/s");
            _statsStripLbl.pickingMode = PickingMode.Ignore;
            _statsStripLbl.style.fontSize = 10;
            _statsStripLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _statsStripLbl.style.color = new Color(0.68f, 0.88f, 1.00f);
            infoRow.Add(_statsStripLbl);

            var quickGearBtn = CreateHudButton(LocalizationCatalog.T("EQUIPAR NAVE [C]", "SHIP GEAR [C]"), new Color(0.36f, 0.24f, 0.08f, 0.94f));
            quickGearBtn.style.height = 22;
            quickGearBtn.style.fontSize = 10;
            quickGearBtn.style.paddingLeft = 8; quickGearBtn.style.paddingRight = 8;
            quickGearBtn.clicked += () => _onOpenShipMenu?.Invoke();
            infoRow.Add(quickGearBtn);

            // Barra de 7 Botões AAA Clicáveis de Skills da Nave (Arte 512x512 + 8 Pips de Fase + Cortina CD + Buff Bar)
            var skillsRow = new VisualElement { name = "SpaceShipSkillBar" };
            skillsRow.style.flexDirection = FlexDirection.Row;
            skillsRow.style.justifyContent = Justify.SpaceBetween;
            _combatDock.Add(skillsRow);

            var allSkills = MothershipLoadoutSystem.GetAllSkills();
            for (int i = 0; i < allSkills.Count; i++)
            {
                var sk = allSkills[i];
                var capturedId = sk.Id;

                var btn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    _flightCtrl?.TriggerShipSkill(capturedId);
                    RefreshNow();
                }) { name = "SpaceSkillBtn_" + sk.Id, focusable = false };
                UIInputBlocker.AllowFreeCursorModifierClicks(btn);
                btn.style.flexGrow = 1;
                btn.style.flexBasis = 0;
                btn.style.height = 78;
                btn.style.marginTop = 0;
                btn.style.marginBottom = 0;
                btn.style.marginLeft = 0;
                btn.style.marginRight = i < allSkills.Count - 1 ? 6 : 0;
                btn.style.paddingTop = 0;
                btn.style.paddingBottom = 0;
                btn.style.paddingLeft = 0;
                btn.style.paddingRight = 0;
                btn.style.overflow = Overflow.Hidden;
                btn.style.flexDirection = FlexDirection.Column;
                btn.style.justifyContent = Justify.SpaceBetween;
                btn.style.backgroundColor = new Color(0.04f, 0.08f, 0.16f, 0.98f);
                btn.style.borderTopWidth = 1.8f; btn.style.borderBottomWidth = 1.8f;
                btn.style.borderLeftWidth = 1.8f; btn.style.borderRightWidth = 1.8f;
                btn.style.borderTopLeftRadius = 8; btn.style.borderTopRightRadius = 8;
                btn.style.borderBottomLeftRadius = 8; btn.style.borderBottomRightRadius = 8;

                btn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _hoveredSkill = capturedId;
                    RefreshNow();
                });
                btn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (_hoveredSkill == capturedId)
                    {
                        _hoveredSkill = null;
                        RefreshNow();
                    }
                });

                // Arte AAA 512x512 em tela cheia do slot
                var iconImg = new Image
                {
                    name = "SpaceSkillArt_" + sk.Id,
                    image = LoadSpaceArt(sk.IconResourcePath),
                    scaleMode = ScaleMode.ScaleAndCrop
                };
                iconImg.pickingMode = PickingMode.Ignore;
                iconImg.style.position = Position.Absolute;
                iconImg.style.left = 0;
                iconImg.style.right = 0;
                iconImg.style.top = 0;
                iconImg.style.bottom = 0;
                btn.Add(iconImg);

                // Topo: 8 pips de fase + badge de hotkey
                var topOverlay = new VisualElement();
                topOverlay.pickingMode = PickingMode.Ignore;
                topOverlay.style.paddingLeft = 4; topOverlay.style.paddingRight = 4;
                topOverlay.style.paddingTop = 3; topOverlay.style.paddingBottom = 2;
                topOverlay.style.backgroundColor = new Color(0.02f, 0.05f, 0.12f, 0.62f);
                btn.Add(topOverlay);

                var pipsRow = new VisualElement();
                pipsRow.pickingMode = PickingMode.Ignore;
                pipsRow.style.flexDirection = FlexDirection.Row;
                pipsRow.style.height = 3;
                pipsRow.style.marginBottom = 2;
                topOverlay.Add(pipsRow);

                var pips = new VisualElement[MothershipLoadoutSystem.PhasesPerSkill];
                for (int p = 0; p < pips.Length; p++)
                {
                    var pip = new VisualElement();
                    pip.pickingMode = PickingMode.Ignore;
                    pip.style.flexGrow = 1;
                    pip.style.height = 3;
                    pip.style.marginRight = p < pips.Length - 1 ? 2 : 0;
                    pip.style.borderTopLeftRadius = 1; pip.style.borderTopRightRadius = 1;
                    pip.style.borderBottomLeftRadius = 1; pip.style.borderBottomRightRadius = 1;
                    pip.style.backgroundColor = new Color(0.18f, 0.28f, 0.42f, 0.45f);
                    pipsRow.Add(pip);
                    pips[p] = pip;
                }

                var keyLbl = new Label($"[{sk.HotkeyLabel}]");
                keyLbl.pickingMode = PickingMode.Ignore;
                keyLbl.style.fontSize = 9;
                keyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                keyLbl.style.color = new Color(0.70f, 0.94f, 1.00f);
                keyLbl.style.alignSelf = Align.FlexStart;
                keyLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2f, color = Color.black };
                topOverlay.Add(keyLbl);

                // Base: scrim translúcido para legibilidade AAA do nome + custo/recarga + barra de buff ativa
                var bottomOverlay = new VisualElement();
                bottomOverlay.pickingMode = PickingMode.Ignore;
                bottomOverlay.style.paddingLeft = 4; bottomOverlay.style.paddingRight = 4;
                bottomOverlay.style.paddingTop = 2; bottomOverlay.style.paddingBottom = 4;
                bottomOverlay.style.alignItems = Align.Center;
                bottomOverlay.style.backgroundColor = new Color(0.02f, 0.05f, 0.12f, 0.80f);
                btn.Add(bottomOverlay);

                var nameLbl = new Label(LocalizationCatalog.T(sk.ShortTagPt, sk.ShortTagEn));
                nameLbl.pickingMode = PickingMode.Ignore;
                nameLbl.style.fontSize = 10;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = Color.white;
                nameLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2f, color = Color.black };
                bottomOverlay.Add(nameLbl);

                var costLbl = new Label(sk.EnergyCost > 0f ? $"{sk.EnergyCost:0} EN" : "+HP/EN");
                costLbl.pickingMode = PickingMode.Ignore;
                costLbl.style.fontSize = 9;
                costLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                costLbl.style.color = new Color(0.56f, 0.92f, 1.00f);
                bottomOverlay.Add(costLbl);

                // Barra de duração de buff ativo na borda inferior do slot
                var buffBarFill = new VisualElement();
                buffBarFill.pickingMode = PickingMode.Ignore;
                buffBarFill.style.position = Position.Absolute;
                buffBarFill.style.left = 0;
                buffBarFill.style.bottom = 0;
                buffBarFill.style.height = 3;
                buffBarFill.style.width = Length.Percent(0);
                buffBarFill.style.backgroundColor = new Color(0.22f, 0.92f, 1.00f);
                btn.Add(buffBarFill);

                // Cortina animada de cooldown + contador centralizado em destaque
                var cdCurtain = new VisualElement();
                cdCurtain.pickingMode = PickingMode.Ignore;
                cdCurtain.style.position = Position.Absolute;
                cdCurtain.style.left = 0;
                cdCurtain.style.right = 0;
                cdCurtain.style.bottom = 0;
                cdCurtain.style.height = Length.Percent(0);
                cdCurtain.style.backgroundColor = new Color(0.02f, 0.04f, 0.10f, 0.78f);
                cdCurtain.style.display = DisplayStyle.None;
                btn.Add(cdCurtain);

                var cdBigLbl = new Label();
                cdBigLbl.pickingMode = PickingMode.Ignore;
                cdBigLbl.style.position = Position.Absolute;
                cdBigLbl.style.left = 0;
                cdBigLbl.style.right = 0;
                cdBigLbl.style.top = 0;
                cdBigLbl.style.bottom = 0;
                cdBigLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                cdBigLbl.style.fontSize = 18;
                cdBigLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                cdBigLbl.style.color = Color.white;
                cdBigLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 4f, color = Color.black };
                cdBigLbl.style.display = DisplayStyle.None;
                btn.Add(cdBigLbl);

                skillsRow.Add(btn);

                _skillWidgets.Add(new SkillSlotWidgets
                {
                    Id = sk.Id,
                    Btn = btn,
                    IconImg = iconImg,
                    CdCurtain = cdCurtain,
                    CdBigLbl = cdBigLbl,
                    BuffBarFill = buffBarFill,
                    PhasePips = pips,
                    KeyLbl = keyLbl,
                    NameLbl = nameLbl,
                    CostOrCdLbl = costLbl
                });
            }

            _propulsionControl?.ModalScrim?.BringToFront();
            _uniqueSkillUxOverlay = new SpaceShipSkillUxOverlay();
            _uniqueSkillUxOverlay.Mount(_container, _flightCtrl, _session, OpenCosmicStoryModal);
            _tutorialOverlay = new SpaceFlightTutorialOverlay(
                _container,
                onOpenSettings: () => _onOpenSettings?.Invoke());
            _isBuilt = true;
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
            wrap.style.marginRight = isLast ? 0 : 8;
            wrap.style.height = 20;
            wrap.style.backgroundColor = new Color(0.035f, 0.055f, 0.11f, 0.96f);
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
            lblOut.style.unityTextAlign = TextAnchor.MiddleCenter;
            wrap.Add(lblOut);

            parent.Add(wrap);
        }

        private Button CreateMapIconButton(string glyph, string tooltip, Action onClick)
        {
            var b = CreateHudButton(glyph, new Color(0.05f, 0.16f, 0.30f, 0.94f));
            b.tooltip = tooltip;
            b.style.minWidth = 24;
            b.style.height = 22;
            b.style.paddingLeft = glyph.Length > 1 ? 6 : 0;
            b.style.paddingRight = glyph.Length > 1 ? 6 : 0;
            b.style.marginLeft = 3;
            b.style.fontSize = glyph.Length > 1 ? 10 : 13;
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
            _expandedMapOverlay.style.position = Position.Absolute;
            _expandedMapOverlay.style.left = 0; _expandedMapOverlay.style.right = 0;
            _expandedMapOverlay.style.top = 0; _expandedMapOverlay.style.bottom = 0;
            _expandedMapOverlay.style.backgroundColor = new Color(0.0f, 0.01f, 0.04f, 0.55f);
            _expandedMapOverlay.style.alignItems = Align.Center;
            _expandedMapOverlay.style.justifyContent = Justify.Center;
            _expandedMapOverlay.style.display = DisplayStyle.None;
            _expandedMapOverlay.RegisterCallback<PointerDownEvent>(evt =>
            {
                UIInputBlocker.SwallowPointer();
                if (evt.target == _expandedMapOverlay) SetStarMapExpanded(false);
            });
            _container.Add(_expandedMapOverlay);

            _expandedMapPanel = CreateGlassPanel();
            _expandedMapPanel.name = "SpaceUniverseMapPanel";
            _expandedMapPanel.style.width = Length.Percent(84);
            _expandedMapPanel.style.height = Length.Percent(84);
            _expandedMapPanel.style.maxWidth = 1500;
            _expandedMapPanel.style.flexDirection = FlexDirection.Column;
            _expandedMapPanel.style.paddingLeft = 12; _expandedMapPanel.style.paddingRight = 12;
            _expandedMapPanel.style.paddingTop = 10; _expandedMapPanel.style.paddingBottom = 12;
            Color gold = new Color(1.00f, 0.80f, 0.26f, 0.90f);
            _expandedMapPanel.style.borderTopColor = gold; _expandedMapPanel.style.borderBottomColor = gold;
            _expandedMapPanel.style.borderLeftColor = gold; _expandedMapPanel.style.borderRightColor = gold;
            _expandedMapPanel.style.borderTopWidth = 2f; _expandedMapPanel.style.borderBottomWidth = 2f;
            _expandedMapPanel.style.overflow = Overflow.Hidden;
            _expandedMapOverlay.Add(_expandedMapPanel);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0;
            header.style.marginBottom = 8;
            _expandedMapPanel.Add(header);

            var title = new Label(LocalizationCatalog.T("ATLAS ESTELAR · SISTEMA HÉLIOS-ANU", "STAR ATLAS · HELIOS-ANU SYSTEM"));
            title.pickingMode = PickingMode.Ignore;
            title.style.fontSize = 17;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1.00f, 0.86f, 0.42f);
            header.Add(title);

            var sub = new Label(LocalizationCatalog.T(
                "Roda: zoom no cursor · Arrastar: mover · Clique: focar · Duplo clique: viajar · Botão direito: selecionar",
                "Wheel: zoom to cursor · Drag: pan · Click: focus · Double-click: travel · Right-click: select"));
            sub.pickingMode = PickingMode.Ignore;
            sub.style.fontSize = 10;
            sub.style.color = new Color(0.66f, 0.86f, 1.00f);
            sub.style.marginLeft = 14;
            sub.style.flexGrow = 1;
            sub.style.flexShrink = 1;
            sub.style.overflow = Overflow.Hidden;
            header.Add(sub);

            if (_starMapSun3DStage == null)
                _starMapSun3DStage = new SpaceStarMapSun3DStage();
            _expandedMap = new SpaceUniverseStarMapView(() => _flightCtrl, () => _session, expanded: true, sharedSunStage: _starMapSun3DStage);
            WireStarMapEvents(_expandedMap);

            header.Add(CreateMapIconButton("-", LocalizationCatalog.T("Afastar", "Zoom out"), () => _expandedMap.ZoomBy(1f / 1.35f)));
            header.Add(CreateMapIconButton("+", LocalizationCatalog.T("Aproximar", "Zoom in"), () => _expandedMap.ZoomBy(1.35f)));
            header.Add(CreateMapIconButton("NAVE", LocalizationCatalog.T("Centralizar na Nave-Mãe", "Center on mothership"), () => _expandedMap.CenterOnShip()));
            header.Add(CreateMapIconButton("TUDO", LocalizationCatalog.T("Enquadrar sistema", "Fit system"), () => _expandedMap.ResetView()));
            _atlasScaleBtn = CreateMapIconButton("REAL", LocalizationCatalog.T("Alternar escala real / esquema legível", "Toggle real scale / readable schema"), OnAtlasScaleToggle);
            header.Add(_atlasScaleBtn);
            var closeBtn = CreateMapIconButton("X", LocalizationCatalog.T("[M] Fechar", "[M] Close"), () => SetStarMapExpanded(false));
            closeBtn.style.marginLeft = 10;
            closeBtn.style.backgroundColor = new Color(0.42f, 0.10f, 0.12f, 0.96f);
            header.Add(closeBtn);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            _expandedMapPanel.Add(body);

            _expandedMap.Root.style.flexGrow = 1;
            _expandedMap.Root.style.marginRight = 10;
            body.Add(_expandedMap.Root);

            var side = new VisualElement();
            side.style.width = 340;
            side.style.flexShrink = 0;
            side.style.flexDirection = FlexDirection.Column;
            side.style.minHeight = 0;
            body.Add(side);

            BuildAtlasSideControls(side);

            var listHdr = new Label(LocalizationCatalog.T("DESTINOS · DISTÂNCIA · ETA", "DESTINATIONS · DISTANCE · ETA"));
            listHdr.pickingMode = PickingMode.Ignore;
            listHdr.style.fontSize = 10;
            listHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            listHdr.style.color = new Color(0.32f, 0.92f, 1.00f);
            listHdr.style.marginTop = 8;
            listHdr.style.marginBottom = 4;
            listHdr.style.flexShrink = 0;
            side.Add(listHdr);

            // CRÍTICO Unity 6 Flexbox: minHeight=0 + flexShrink=1 + overflow=Hidden impede os 26 planetas de vazarem do painel!
            _radarList = new ScrollView(ScrollViewMode.Vertical) { name = "SpaceRadarScrollView" };
            _radarList.style.flexGrow = 1;
            _radarList.style.flexShrink = 1;
            _radarList.style.minHeight = 0;
            _radarList.style.overflow = Overflow.Hidden;
            side.Add(_radarList);

            _expandedInfoLabel = new Label();
            _expandedInfoLabel.pickingMode = PickingMode.Ignore;
            _expandedInfoLabel.enableRichText = true;
            _expandedInfoLabel.style.fontSize = 11;
            _expandedInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            _expandedInfoLabel.style.color = new Color(0.90f, 0.95f, 1.00f);
            _expandedInfoLabel.style.marginTop = 8;
            _expandedInfoLabel.style.flexShrink = 0;
            side.Add(_expandedInfoLabel);

            _expandedAutopilotBtn = CreateHudButton(LocalizationCatalog.T("PILOTO AUTOMÁTICO", "AUTOPILOT"), new Color(0.10f, 0.40f, 0.56f, 0.96f));
            _expandedAutopilotBtn.style.height = 32;
            _expandedAutopilotBtn.style.marginTop = 6;
            _expandedAutopilotBtn.style.flexShrink = 0;
            _expandedAutopilotBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                if (_flightCtrl == null || _flightCtrl.PhysicsWorld == null) return;
                if (_flightCtrl.IsAutopilotEngaged) _flightCtrl.CancelAutopilot();
                else if (_flightCtrl.EngageAutopilotToBody(_flightCtrl.PhysicsWorld.SelectedTargetBodyId) && _starMapExpandedOpen)
                    SetStarMapExpanded(false);
                RefreshNow();
            };
            side.Add(_expandedAutopilotBtn);

            _expandedWarpBtn = CreateHudButton("[TAB] DOBRA", new Color(0.74f, 0.52f, 0.10f, 0.96f));
            _expandedWarpBtn.style.height = 32;
            _expandedWarpBtn.style.marginTop = 6;
            _expandedWarpBtn.style.flexShrink = 0;
            _expandedWarpBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                _flightCtrl?.TriggerShipSkill(MothershipSkillId.QuantumWarp);
                RefreshNow();
            };
            side.Add(_expandedWarpBtn);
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
            float dist = CosmicVec3.Distance(pw.Ship.Position, body.Position);
            int enemies = ctrl != null ? ctrl.CountAliveEnemiesNearPlanet(body.BodyId) : 0;
            string enemyTxt = enemies > 0 ? (en ? $" · <color=#FF5A64>{enemies} enemies!</color>" : $" · <color=#FF5A64>{enemies} inimigos!</color>") : "";
            if (ctrl != null && ctrl.IsAutopilotEngaged)
            {
                string eta = UniverseStarMapRules.FormatEta(ctrl.AutopilotEtaSeconds);
                string dTxt = UniverseStarMapRules.FormatDistance(ctrl.AutopilotDistanceToArrival, en);
                bool warp = ctrl.AutopilotPhase == SpaceAutopilotPhase.WarpTransit;
                pillText = en
                    ? $"{(warp ? "WARP" : "AUTOPILOT")} -> {name.ToUpperInvariant()}{chTxt} · {dTxt} · ETA {eta}  <color=#9FD8FF><size=85%>[WASD/mouse] take over</size></color>"
                    : $"{(warp ? "DOBRA" : "PILOTO AUTOMÁTICO")} -> {name.ToUpperInvariant()}{chTxt} · {dTxt} · ETA {eta}  <color=#9FD8FF><size=85%>[WASD/mouse] assumir</size></color>";
                return en
                    ? $"<color=#FFD866>AUTOPILOT</color> -> <b>{name}</b>{chTxt}\n{dTxt} · ETA {eta}{enemyTxt} · lands on arrival"
                    : $"<color=#FFD866>PILOTO AUTOMÁTICO</color> -> <b>{name}</b>{chTxt}\n{dTxt} · ETA {eta}{enemyTxt} · pousa ao chegar";
            }
            float cruise = Mathf.Max(1f, pw.Ship.MaxNormalSpeed * Mathf.Max(0.15f, pw.Ship.SpeedLimiterRatio));
            string etaIdle = UniverseStarMapRules.FormatEta(dist / cruise);
            return en
                ? $"TARGET <b>{name}</b>{chTxt} · {UniverseStarMapRules.FormatDistance(dist, true)} · ETA {etaIdle}{enemyTxt}\n<color=#9FD8FF>[SHIFT] cursor · click = autopilot · [M] map · [B] turbo</color>"
                : $"ALVO <b>{name}</b>{chTxt} · {UniverseStarMapRules.FormatDistance(dist, false)} · ETA {etaIdle}{enemyTxt}\n<color=#9FD8FF>[SHIFT] cursor · clique = piloto auto · [M] mapa · [B] turbo</color>";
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
                _autopilotPill.style.display = string.IsNullOrEmpty(pill) ? DisplayStyle.None : DisplayStyle.Flex;
                if (!string.IsNullOrEmpty(pill))
                {
                    _autopilotPill.text = pill;
                    _autopilotPill.style.opacity = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 3.2f);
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
                _expandedWarpBtn.text = _warpBtn.text;
                _expandedWarpBtn.style.backgroundColor = _warpBtn.style.backgroundColor;
            }
        }

        private static VisualElement CreateGlassPanel()
        {
            var el = new VisualElement();
            el.style.backgroundColor = new Color(0.03f, 0.06f, 0.14f, 0.90f);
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

        private void BuildWormholeCssOverlay()
        {
            var streaksTex = LoadSpaceArt(SpaceFlightWorld3DController.WormholeStreaksTexResource);
            var horizonTex = LoadSpaceArt(SpaceFlightWorld3DController.WormholeHorizonTexResource);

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

            _wormholeBannerKicker = new Label("BURACO DE MINHOCA · DISTORÇÃO ESPAÇO-TEMPO");
            _wormholeBannerKicker.pickingMode = PickingMode.Ignore;
            _wormholeBannerKicker.AddToClassList("wormhole-banner-kicker");
            _wormholeBannerCard.Add(_wormholeBannerKicker);

            _wormholeBannerTitle = new Label("DOBRA DIRECIONAL LIVRE");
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
            bool active = tel.WarpActive || intensity > 0.01f || flash > 0.01f;

            _wormholeFxRoot.EnableInClassList("wormhole-fx-root--active", active);
            _wormholeStreaksPrimary?.EnableInClassList("wormhole-streaks-layer--active", tel.WarpActive || intensity > 0.12f);
            _wormholeStreaksSecondary?.EnableInClassList("wormhole-streaks-layer-secondary--active", tel.WarpActive || intensity > 0.18f);
            _wormholeChromaticCyan?.EnableInClassList("wormhole-chromatic-frame--active", tel.WarpActive || intensity > 0.10f);
            _wormholeChromaticViolet?.EnableInClassList("wormhole-chromatic-frame-violet--active", tel.WarpActive || intensity > 0.10f);
            _wormholeBannerWrap?.EnableInClassList("wormhole-banner-wrap--active", tel.WarpActive);

            if (!active)
            {
                if (_wormholeLightFlashEl != null) _wormholeLightFlashEl.style.opacity = 0f;
                if (_wormholePortalPulseEl != null) _wormholePortalPulseEl.style.opacity = 0f;
                return;
            }

            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 14f);

            // Feixes radiais de hipervelocidade girando e pulsando em paralaxe contra-rotativa
            if (_wormholeStreaksPrimary != null)
            {
                float s1 = Mathf.Lerp(0.84f, 1.14f, intensity) + Mathf.Sin(t * 11f) * 0.045f * intensity + flash * 0.22f;
                _wormholeStreaksPrimary.style.scale = new Scale(new Vector3(s1, s1, 1f));
                _wormholeStreaksPrimary.style.rotate = new Rotate(Angle.Degrees((t * 18f) % 360f));
                _wormholeStreaksPrimary.style.opacity = Mathf.Clamp01(intensity * 0.88f + flash * 0.28f);
            }
            if (_wormholeStreaksSecondary != null)
            {
                float s2 = Mathf.Lerp(0.95f, 1.24f, intensity) + Mathf.Cos(t * 9f) * 0.055f * intensity;
                _wormholeStreaksSecondary.style.scale = new Scale(new Vector3(s2, s2, 1f));
                _wormholeStreaksSecondary.style.rotate = new Rotate(Angle.Degrees((-t * 26f) % 360f));
                _wormholeStreaksSecondary.style.opacity = Mathf.Clamp01(intensity * 0.64f);
            }

            // Cisalhamento cromático dinâmico nas bordas da tela
            if (_wormholeChromaticCyan != null)
            {
                float shearX = Mathf.Sin(t * 21f) * 4.5f * intensity;
                float shearY = Mathf.Cos(t * 17f) * 3.5f * intensity;
                _wormholeChromaticCyan.style.translate = new Translate(shearX, shearY, 0f);
                _wormholeChromaticCyan.style.opacity = Mathf.Clamp01(intensity * (0.48f + pulse * 0.35f) + flash * 0.45f);
            }
            if (_wormholeChromaticViolet != null)
            {
                float shearX = -Mathf.Sin(t * 23f) * 5.0f * intensity;
                float shearY = -Mathf.Cos(t * 19f) * 4.0f * intensity;
                _wormholeChromaticViolet.style.translate = new Translate(shearX, shearY, 0f);
                _wormholeChromaticViolet.style.opacity = Mathf.Clamp01(intensity * (0.42f + (1f - pulse) * 0.35f) + flash * 0.35f);
            }

            // Anel central de horizonte de eventos expandindo na entrada/saída
            if (_wormholePortalPulseEl != null)
            {
                float pScale = Mathf.Lerp(2.35f, 0.38f, Mathf.Clamp01(portalPulse));
                _wormholePortalPulseEl.style.scale = new Scale(new Vector3(pScale, pScale, 1f));
                _wormholePortalPulseEl.style.rotate = new Rotate(Angle.Degrees((t * 115f) % 360f));
                _wormholePortalPulseEl.style.opacity = Mathf.Clamp01(portalPulse * 0.78f);
            }

            // "O mundo vira luz": clarão branco-ciano-dourado na travessia do horizonte de eventos
            if (_wormholeLightFlashEl != null)
            {
                float flashOpacity = Mathf.Pow(Mathf.Clamp01(flash), 1.45f) * 0.86f;
                _wormholeLightFlashEl.style.opacity = flashOpacity;
                Color flashCol = Color.Lerp(
                    new Color(0.66f, 0.94f, 1.00f, 1f),
                    new Color(1.00f, 0.98f, 0.92f, 1f),
                    Mathf.Clamp01(flash * 1.25f));
                _wormholeLightFlashEl.style.backgroundColor = flashCol;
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
                        _wormholeBannerTitle.text = LocalizationCatalog.T($"RETORNO QUÂNTICO · PLANETA BASE ({tel.TargetPlanetName.ToUpperInvariant()})", $"QUANTUM RETURN · BASE PLANET ({tel.TargetPlanetName.ToUpperInvariant()})");
                    else
                        _wormholeBannerTitle.text = LocalizationCatalog.T($"SALTO QUÂNTICO · {tel.TargetPlanetName.ToUpperInvariant()}", $"QUANTUM JUMP · {tel.TargetPlanetName.ToUpperInvariant()}");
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
                    _bhEscapeBannerTitle.text = LocalizationCatalog.T(
                        $"{tel.NearestBlackHoleName.ToUpperInvariant()} · MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0} m/s²",
                        $"{tel.NearestBlackHoleName.ToUpperInvariant()} · MAG {magTxt} · GRAV {tel.GravityPullMetersPerSec2:0} m/s²");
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

            _mineBlastBannerPill = new Label("DETONAÇÃO DE MINA CÓSMICA");
            _mineBlastBannerPill.pickingMode = PickingMode.Ignore;
            _mineBlastBannerPill.AddToClassList("mine-blast-banner-pill");
            _mineBlastBanner.Add(_mineBlastBannerPill);
        }

        private void RefreshCosmicMineAndExplosionUi()
        {
            if (_flightCtrl == null) return;

            // 1. Controle contextual de Detonação Remota [H] acima da barra de skills
            int activeCount = _flightCtrl.ActiveCosmicMineCount;
            bool anyAlert = _flightCtrl.AnyCosmicMineInProximityAlert;
            bool showRemote = activeCount > 0;
            if (_mineRemoteDock != null)
            {
                _mineRemoteDock.style.display = showRemote ? DisplayStyle.Flex : DisplayStyle.None;
                _mineRemoteDock.EnableInClassList("mine-remote-dock--alert", anyAlert);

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
                        bool armed = i < activeCount;
                        pip.EnableInClassList("mine-pip--armed", armed && !anyAlert);
                        pip.EnableInClassList("mine-pip--alert", armed && anyAlert);
                    }

                    if (_mineRemoteStatusLbl != null)
                    {
                        _mineRemoteStatusLbl.text = anyAlert
                            ? LocalizationCatalog.T($"ALERTA DE PROXIMIDADE · {activeCount}/{SpaceFlightWorld3DController.MaxActiveCosmicMines} MINAS",
                                                    $"PROXIMITY ALERT · {activeCount}/{SpaceFlightWorld3DController.MaxActiveCosmicMines} MINES")
                            : LocalizationCatalog.T($"MINAS FLUTUANTES: {activeCount}/{SpaceFlightWorld3DController.MaxActiveCosmicMines}",
                                                    $"FLOATING MINES: {activeCount}/{SpaceFlightWorld3DController.MaxActiveCosmicMines}");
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
                    _mineBlastBannerPill.text = _flightCtrl.LastMineExplosionBannerText;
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
