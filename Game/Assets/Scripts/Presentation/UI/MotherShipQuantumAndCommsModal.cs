using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum ReactorConsoleTab
    {
        Fuel = 0,
        EngineConfig = 1,
        Upgrades = 2
    }

    /// <summary>
    /// Console Alienígena ANU do Núcleo Quântico &amp; Controle do Motor da Nave-Mãe (Sala de Máquinas · Deck 02).
    /// Layout visual-first em UI Toolkit + USS + Painter2D com artes exclusivas ANU:
    /// - Holoscópio vivo com halo suave, anéis concêntricos, turbina quântica giratória de alto contraste e arcos feathered;
    /// - Aba 1 (Combustível): reservatório animado + 3 cards ilustrados de fonte + 3 cards ilustrados de injeção (+5/+10/MAX);
    /// - Aba 2 (Motor): 3 modos hero ilustrados (ECONÔMICO / EQUILIBRADO / SOBRECARGA) + 3 conduítes de energia (12 pips);
    /// - Aba 3 (Subsistemas): galeria 2x2 de relíquias ANU + Modal AAA de Comparação Antes -&gt; Depois ao evoluir.
    /// </summary>
    public sealed class MotherShipQuantumAndCommsModal
    {
        public const string StyleSheetResourcePath = "UI/MotherShipReactorControl";
        public const string BackgroundArtResourcePath = "Textures/UI/MotherShipReactor/bg_reactor_console_chamber";
        public const string ShellFrameArtResourcePath = "Textures/UI/MotherShipReactor/frame_reactor_console_shell";
        public const string FuelBarBezelResourcePath = "Textures/UI/SpaceCombat/hud_frame_space_bar_bezel";
        public const string WarpCellIconResourcePath = "Textures/UI/Items/item_warp_fuel";
        public const string WarpDriveIconResourcePath = "Textures/UI/SpaceCombat/gear_ship_warp_drive";
        public const string StabilizerIconResourcePath = "Textures/UI/SpaceCombat/icon_space_power_core";
        public const string ShieldIconResourcePath = "Textures/UI/SpaceCombat/gear_ship_shield_aegis";

        // Artes ANU exclusivas (Textures/UI/MotherShipReactor/)
        private const string ArtDir = "Textures/UI/MotherShipReactor/";
        private const string CoreOrbArtPath = ArtDir + "anu_reactor_core_orb";
        private const string OrbHaloSoftArtPath = ArtDir + "anu_orb_halo_soft";
        private const string OrbRingOuterArtPath = ArtDir + "anu_orb_ring_outer";
        private const string OrbRingInnerArtPath = ArtDir + "anu_orb_ring_inner";
        private const string OrbCoreGlowArtPath = ArtDir + "anu_orb_core_glow";
        private const string UpgradeCrestGlowArtPath = ArtDir + "anu_upgrade_crest_glow";
        private const string HelpIconArtPath = ArtDir + "icon_reactor_help";
        private const string CloseXArtPath = ArtDir + "anu_close_x";

        private const string TabFuelIconPath = ArtDir + "anu_tab_fuel";
        private const string TabEngineIconPath = ArtDir + "anu_tab_engine";
        private const string TabUpgradesIconPath = ArtDir + "anu_tab_upgrades";

        private const string SrcCellsArtPath = ArtDir + "anu_fuel_src_cells";
        private const string SrcMineralsArtPath = ArtDir + "anu_fuel_src_minerals";
        private const string SrcSovereignsArtPath = ArtDir + "anu_fuel_src_sovereigns";

        private const string Inject5ArtPath = ArtDir + "anu_inject_5";
        private const string Inject10ArtPath = ArtDir + "anu_inject_10";
        private const string InjectMaxArtPath = ArtDir + "anu_inject_max";

        private const string ModeEcoArtPath = ArtDir + "anu_mode_eco";
        private const string ModeBalancedArtPath = ArtDir + "anu_mode_balanced";
        private const string ModeOverdriveArtPath = ArtDir + "anu_mode_overdrive";

        private const string ChanThrustIconPath = ArtDir + "anu_chan_thrust";
        private const string ChanEffIconPath = ArtDir + "anu_chan_eff";
        private const string ChanCoolIconPath = ArtDir + "anu_chan_cool";

        private const string SubsysWarpArtPath = ArtDir + "anu_subsys_warp";
        private const string SubsysTankArtPath = ArtDir + "anu_subsys_tank";
        private const string SubsysStabilizerArtPath = ArtDir + "anu_subsys_stabilizer";
        private const string SubsysShieldArtPath = ArtDir + "anu_subsys_shield";

        // Velocidades dramáticas da turbina / anel externo (graus/s) por modo
        private const float EcoInnerSpinDegPerSec = 14f;
        private const float EcoOuterSpinDegPerSec = -7f;
        private const float EcoBreathAmp = 0.02f;

        private const float BalancedInnerSpinDegPerSec = 48f;
        private const float BalancedOuterSpinDegPerSec = -24f;
        private const float BalancedBreathAmp = 0.03f;

        private const float OverdriveInnerSpinDegPerSec = 168f;
        private const float OverdriveOuterSpinDegPerSec = -84f;
        private const float OverdriveBreathAmp = 0.048f;

        private const float InlineNoticeDurationSec = 4.2f;

        private readonly UIThemeAndPanelManager _uiTheme;
        private readonly Action _onClosed;
        private StyleSheet _sheet;
        private VisualElement _backdrop;
        private IVisualElementScheduledItem _animSchedule;
        private float _lastRealtimeTick;
        private float _innerOrbAngleDeg;
        private float _outerRingAngleDeg;
        private float _orbBreathTime;

        // Estado vinculado da sessão (ou snapshot transitório no overload legado)
        private GameSession _session;
        private StarshipState _ship;
        private BaseUpgradeManager _upgrades;
        private InventorySystem _inventory;
        private ResourceMineSystem _resourceMine;
        private string _customTitle;
        private Action<string> _onToast;
        private Action _onStateMutated;

        private ReactorConsoleTab _activeTab = ReactorConsoleTab.Fuel;
        private FuelRefuelSource _selectedSource = FuelRefuelSource.WarpCells;

        // Referências da UI para atualização ao vivo sem reconstrução completa
        private Label _resGoldVal;
        private Label _resCellsVal;
        private Label _resMetalsVal;
        private Label _resMineralsVal;

        private VisualElement _holoCard;
        private VisualElement _holoHalo;
        private VisualElement _holoRingOuter;
        private VisualElement _holoRingInner;
        private VisualElement _holoOrbImg;
        private VisualElement _holoCoreGlow;
        private ReactorCoreTelemetryCanvas _coreCanvas;
        private Label _holoModePill;
        private Label _holoFuelBig;
        private Label _holoFuelSub;
        private Label _holoCornerTemp;
        private Label _holoCornerRange;
        private Label _holoCornerTank;

        private VisualElement _statusBanner;
        private Label _statusText;

        private MultCardRefs _multCruise;
        private MultCardRefs _multWarp;
        private MultCardRefs _multBurn;
        private MultCardRefs _multRecharge;

        // Faixa compacta de níveis instalados na coluna esquerda
        private Label _tierWarpPill;
        private Label _tierShieldPill;
        private Label _tierStabPill;

        // Aviso transitório discreto dentro do corpo do console (sem barra fixa de rodapé)
        private VisualElement _inlineNotice;
        private Label _inlineNoticeLbl;
        private float _inlineNoticeTimer;

        private Button _tabFuelBtn;
        private Button _tabEngineBtn;
        private Button _tabUpgradesBtn;

        private VisualElement _panelFuel;
        private VisualElement _panelEngine;
        private VisualElement _panelUpgrades;

        // Âncoras de destaque do tutorial guiado (SYRON)
        private VisualElement _fuelSourcesSec;
        private VisualElement _modeCardsSec;
        private VisualElement _conduitRowsSec;
        private VisualElement _subsysGrid;

        // Tab 1: Combustível
        private Label _fuelHeroValueLbl;
        private ReactorPlasmaGaugeBar _fuelPlasmaBar;
        private Label _fuelTankLvChip;
        private Label _fuelSpaceCapChip;
        private Label _fuelBurnChip;

        private Button _srcCellsCard;
        private Button _srcMineralsCard;
        private Button _srcSovereignsCard;
        private Label _srcCellsStockLbl;
        private Label _srcMineralsStockLbl;
        private Label _srcSovereignsStockLbl;

        private BatchCardRefs _batchPlus5;
        private BatchCardRefs _batchPlus10;
        private BatchCardRefs _batchFull;
        private VisualElement _emergencyRecoveryCard;
        private Label _emergencyRecoveryLbl;
        private Button _emergencyRecoveryBtn;

        // Tab 2: Motor & Calibração
        private ModeCardRefs _modeEco;
        private ModeCardRefs _modeBalanced;
        private ModeCardRefs _modeOverdrive;
        private ChannelRowRefs _chanThrusters;
        private ChannelRowRefs _chanEfficiency;
        private ChannelRowRefs _chanCooling;
        private Label _engineSpaceSyncLbl;

        // Tab 3: Upgrades
        private UpgradeCardRefs _upgWarp;
        private UpgradeCardRefs _upgTank;
        private UpgradeCardRefs _upgStabilizer;
        private UpgradeCardRefs _upgShield;

        // Reparo da Nave-Mãe & Frota (realocado na coluna esquerda)
        private VisualElement _hullRepairStrip;
        private Label _hullRepairSummaryLbl;
        private Button _hullRepairFlagshipBtn;
        private Button _hullRepairFleetBtn;

        // Modal AAA de Comparação Antes -> Depois
        private VisualElement _upgModalBackdrop;
        private VisualElement _upgModalCard;
        private VisualElement _upgModalGlow;
        private float _upgModalAnimTime;
        private float _upgModalGlowAngle;

        // Tutorial obrigatório / replay conduzido por SYRON
        private MotherShipPropulsionTutorialOverlay _tutorial;
        private bool _tutorialIsMandatory;

        private sealed class MultCardRefs
        {
            public Label Value;
            public Label Sub;
            public VisualElement Fill;
        }

        private sealed class BatchCardRefs
        {
            public Button Root;
            public Label Title;
            public Label GainDelta;
            public VisualElement GainArrow;
            public Label GainResult;
            public Label Cost;
            public Label ActionTag;
        }

        private sealed class ModeCardRefs
        {
            public Button Root;
            public Label Tag;
        }

        private sealed class ChannelRowRefs
        {
            public Label Impact;
            public Label Value;
            public Button[] Pips;
            public string FilledClass;
        }

        private sealed class UpgradeCardRefs
        {
            public Label LevelPill;
            public VisualElement[] Pips;
            public Label PrimaryBefore;
            public Label PrimaryAfter;
            public VisualElement PrimaryArrow;
            public Label SecondaryBefore;
            public Label SecondaryAfter;
            public VisualElement SecondaryArrow;
            public Label DeltaLbl;
            public VisualElement CostRow;
            public Button ActionBtn;
        }

        public bool IsOpen => _backdrop != null && _backdrop.parent != null;
        public VisualElement RootBackdrop => _backdrop;
        public ReactorConsoleTab ActiveTab => _activeTab;
        public FuelRefuelSource SelectedRefuelSource => _selectedSource;
        public bool IsUpgradeModalOpen => _upgModalBackdrop != null && _upgModalBackdrop.parent != null;
        public bool IsTutorialActive => _tutorial != null && _tutorial.IsActive;
        public bool IsMandatoryTutorialActive => IsTutorialActive && _tutorialIsMandatory;

        public MotherShipQuantumAndCommsModal(UIThemeAndPanelManager uiTheme, Action onClosed = null)
        {
            _uiTheme = uiTheme;
            _onClosed = onClosed;
            _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
        }

        /// <summary>
        /// Trata requisição de fechamento iniciada pelo jogador (ESC, clique no fundo ou botão X).
        /// Bloqueia fechamento enquanto o tutorial obrigatório de primeiro uso estiver ativo.
        /// </summary>
        public bool TryRequestClose()
        {
            if (IsMandatoryTutorialActive)
                return false;

            if (IsTutorialActive)
            {
                _tutorial.Hide();
                return false;
            }

            if (IsUpgradeModalOpen)
            {
                CloseUpgradeComparisonModal();
                return false;
            }

            Close();
            return true;
        }

        public void Close()
        {
            CloseUpgradeComparisonModal();
            if (_tutorial != null)
            {
                _tutorial.Dispose();
                _tutorial = null;
            }
            _tutorialIsMandatory = false;
            _inlineNoticeTimer = 0f;

            if (_animSchedule != null)
            {
                _animSchedule.Pause();
                _animSchedule = null;
            }
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            _coreCanvas = null;
            _fuelPlasmaBar = null;
            _holoCard = null;
            _holoHalo = null;
            _holoRingOuter = null;
            _holoRingInner = null;
            _holoOrbImg = null;
            _holoCoreGlow = null;
            _inlineNotice = null;
            _inlineNoticeLbl = null;
            _fuelSourcesSec = null;
            _modeCardsSec = null;
            _conduitRowsSec = null;
            _subsysGrid = null;
            _session = null;
            _ship = null;
            _upgrades = null;
            _inventory = null;
            _resourceMine = null;
            _onToast = null;
            _onStateMutated = null;
            _onClosed?.Invoke();
        }

        /// <summary>
        /// Abertura completa vinculada à sessão viva (<see cref="GameSession"/>), permitindo reabastecer,
        /// configurar o motor e evoluir os subsistemas com persistência imediata.
        /// </summary>
        public void OpenReactorConsole(
            GameSession session,
            Texture2D portraitTex,
            string commanderName,
            Action<string> onToast = null,
            Action onStateMutated = null)
        {
            _session = session;
            _ship = session?.Galaxy?.Ship ?? new StarshipState();
            _upgrades = session?.Upgrades ?? new BaseUpgradeManager();
            _inventory = session?.Inventory ?? new InventorySystem();
            _resourceMine = session?.ResourceMine;
            _customTitle = null;
            _onToast = onToast;
            _onStateMutated = onStateMutated;

            MotherShipEngineControlSystem.EnsureConfig(_ship);
            _activeTab = ReactorConsoleTab.Fuel;
            _selectedSource = ChooseDefaultRefuelSource();

            BuildConsoleUi();
            RefreshAll();
            MaybeStartFirstTimeTutorial();
        }

        /// <summary>
        /// Sobrecarga retrocompatível abrindo o Console ANU pré-preenchido com os parâmetros informados.
        /// </summary>
        public void OpenReactorCore(
            string title,
            string reactorStatus,
            int fuel,
            int maxFuel,
            int warpTier,
            int shieldTier,
            string orbitPlanetName,
            long sovereigns,
            Texture2D portraitTex,
            string commanderName)
        {
            _session = null;
            int safeMax = Mathf.Max(1, maxFuel);
            _ship = new StarshipState
            {
                Fuel = Mathf.Clamp(fuel, 0, safeMax),
                MaxFuel = safeMax
            };
            _upgrades = new BaseUpgradeManager
            {
                WarpDockLevel = warpTier >= 3 ? 4 : (warpTier >= 2 ? 2 : 1),
                PlanetaryShieldLevel = shieldTier >= 2 ? 3 : (shieldTier >= 1 ? 1 : 0)
            };
            _inventory = new InventorySystem
            {
                Gold = (int)Math.Min(int.MaxValue, Math.Max(0L, sovereigns))
            };
            _resourceMine = null;
            _customTitle = string.IsNullOrWhiteSpace(title) ? null : title;
            _onToast = null;
            _onStateMutated = null;

            MotherShipEngineControlSystem.EnsureConfig(_ship);
            _activeTab = ReactorConsoleTab.Fuel;
            _selectedSource = ChooseDefaultRefuelSource();

            BuildConsoleUi();
            RefreshAll();
            if (!string.IsNullOrWhiteSpace(reactorStatus))
                SetFeedback(reactorStatus, isSuccess: false, isError: false);
            MaybeStartFirstTimeTutorial();
        }

        public void Tick(float dt)
        {
            if (!IsOpen) return;
            float safeDt = Mathf.Clamp(dt, 0f, 0.08f);
            _coreCanvas?.Tick(safeDt);
            _fuelPlasmaBar?.Tick(safeDt);

            if (_inlineNoticeTimer > 0f)
            {
                _inlineNoticeTimer -= safeDt;
                if (_inlineNoticeTimer <= 0f && _inlineNotice != null)
                    _inlineNotice.style.display = DisplayStyle.None;
            }

            MotherShipDriveMode mode = _ship != null
                ? MotherShipEngineControlSystem.EnsureConfig(_ship).DriveMode
                : MotherShipDriveMode.Balanced;

            float innerSpeed = mode == MotherShipDriveMode.Overdrive
                ? OverdriveInnerSpinDegPerSec
                : (mode == MotherShipDriveMode.Eco ? EcoInnerSpinDegPerSec : BalancedInnerSpinDegPerSec);
            float outerSpeed = mode == MotherShipDriveMode.Overdrive
                ? OverdriveOuterSpinDegPerSec
                : (mode == MotherShipDriveMode.Eco ? EcoOuterSpinDegPerSec : BalancedOuterSpinDegPerSec);
            float breathAmp = mode == MotherShipDriveMode.Overdrive
                ? OverdriveBreathAmp
                : (mode == MotherShipDriveMode.Eco ? EcoBreathAmp : BalancedBreathAmp);

            _innerOrbAngleDeg = (_innerOrbAngleDeg + safeDt * innerSpeed) % 360f;
            _outerRingAngleDeg = (_outerRingAngleDeg + safeDt * outerSpeed) % 360f;
            _orbBreathTime += safeDt * (mode == MotherShipDriveMode.Overdrive ? 4.4f : (mode == MotherShipDriveMode.Eco ? 1.5f : 2.6f));
            float breath = 1f + breathAmp * Mathf.Sin(_orbBreathTime);
            float haloBreath = 1f + breathAmp * 1.25f * Mathf.Sin(_orbBreathTime * 0.85f);

            if (_holoRingInner != null)
            {
                _holoRingInner.style.rotate = new Rotate(new Angle(_innerOrbAngleDeg, AngleUnit.Degree));
                _holoRingInner.style.scale = new Scale(new Vector2(breath, breath));
            }
            if (_holoRingOuter != null)
            {
                _holoRingOuter.style.rotate = new Rotate(new Angle(_outerRingAngleDeg, AngleUnit.Degree));
            }
            if (_holoOrbImg != null)
            {
                _holoOrbImg.style.rotate = new Rotate(new Angle(_innerOrbAngleDeg * 0.45f, AngleUnit.Degree));
                _holoOrbImg.style.scale = new Scale(new Vector2(breath, breath));
            }
            if (_holoCoreGlow != null)
            {
                _holoCoreGlow.style.scale = new Scale(new Vector2(haloBreath, haloBreath));
            }
            if (_holoHalo != null)
            {
                _holoHalo.style.scale = new Scale(new Vector2(haloBreath, haloBreath));
            }

            if (IsUpgradeModalOpen)
            {
                _upgModalAnimTime += safeDt;
                _upgModalGlowAngle = (_upgModalGlowAngle + safeDt * 12f) % 360f;
                if (_upgModalCard != null)
                {
                    float t = Mathf.Clamp01(_upgModalAnimTime / 0.24f);
                    float c1 = 1.70158f;
                    float c3 = c1 + 1f;
                    float easeBack = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                    float s = t < 1f ? Mathf.LerpUnclamped(0.88f, 1.0f, easeBack) : 1f + 0.008f * Mathf.Sin(_upgModalAnimTime * 2.4f);
                    _upgModalCard.style.scale = new Scale(new Vector2(s, s));
                    _upgModalCard.style.opacity = Mathf.Clamp01(t * 2.4f);
                }
                if (_upgModalGlow != null)
                {
                    float gs = 1f + 0.045f * Mathf.Sin(_upgModalAnimTime * 2.8f);
                    _upgModalGlow.style.rotate = new Rotate(new Angle(_upgModalGlowAngle, AngleUnit.Degree));
                    _upgModalGlow.style.scale = new Scale(new Vector2(gs, gs));
                }
            }
        }

        public void SelectTab(ReactorConsoleTab tab)
        {
            _activeTab = tab;
            UpdateTabVisibility();
        }

        private bool SwitchTab(int tabIndex)
        {
            int clamped = Mathf.Clamp(tabIndex, 0, 2);
            SelectTab((ReactorConsoleTab)clamped);
            return true;
        }

        private void MaybeStartFirstTimeTutorial()
        {
            if (_tutorial == null || GameSettingsManager.HasSeenMotherShipPropulsionTutorial)
                return;
            _tutorialIsMandatory = true;
            _tutorial.StartTutorial(isMandatoryFirstRun: true);
        }

        private void StartReplayTutorial()
        {
            if (_tutorial == null || IsMandatoryTutorialActive)
                return;
            _tutorialIsMandatory = false;
            _tutorial.StartTutorial(isMandatoryFirstRun: false);
        }

        private void OnTutorialCompleted()
        {
            _tutorialIsMandatory = false;
            GameSettingsManager.HasSeenMotherShipPropulsionTutorial = true;
        }

        private VisualElement ResolveTutorialTarget(string key)
        {
            switch (key)
            {
                case "holo_card": return _holoCard;
                case "tab_fuel": return _tabFuelBtn;
                case "tab_engine": return _tabEngineBtn;
                case "tab_upgrades": return _tabUpgradesBtn;
                case "fuel_sources": return _fuelSourcesSec;
                case "mode_cards": return _modeCardsSec;
                case "conduit_rows": return _conduitRowsSec;
                case "subsys_grid": return _subsysGrid;
                default: return null;
            }
        }

        public void SelectRefuelSource(FuelRefuelSource source)
        {
            _selectedSource = source;
            RefreshFuelTab(MotherShipEngineControlSystem.ComputeTelemetry(_ship, _upgrades));
        }

        private static GameLanguage ActiveLang => GameSettingsManager.CurrentLanguage;
        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en, ActiveLang);
        private static string TrCore(string text) => LocalizationCatalog.TranslateText(text ?? "", ActiveLang);

        public void ExecuteRefuel(FuelRefuelBatch batch)
        {
            if (_ship == null || _inventory == null) return;
            bool ok = MotherShipEngineControlSystem.TryRefuel(
                _ship, _inventory, _resourceMine, _selectedSource, batch, out var res);

            RefreshAll();
            string msg = TrCore(res.MessagePt);
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.28f, 0.94f, 1.0f, 1f));
                _fuelPlasmaBar?.TriggerSurge();
                SetFeedback(msg, isSuccess: true, isError: false);
                NotifySessionChanged(msg);
            }
            else
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.34f, 0.42f, 1f));
                SetFeedback(msg, isSuccess: false, isError: true);
            }
        }

        public void ExecuteEmergencyWarpRecovery()
        {
            if (_ship == null || _inventory == null) return;
            bool ok = MotherShipEngineControlSystem.TryEmergencyWarpRecovery(
                _ship, _inventory, _resourceMine, out var res);
            RefreshAll();
            string msg = TrCore(res.MessagePt);
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.32f, 1.00f, 0.72f, 1f));
                _fuelPlasmaBar?.TriggerSurge();
                SetFeedback(msg, isSuccess: true, isError: false);
                NotifySessionChanged(msg);
            }
            else
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.38f, 0.28f, 1f));
                SetFeedback(msg, isSuccess: false, isError: true);
            }
        }

        public void ExecuteRepairFlagship()
        {
            if (_session == null) return;
            var res = _session.RepairFlagshipStructuralDamage();
            if (!res.Ok && _session.IsInsideMotherShip && _session.Hangar != null)
            {
                string planetId = _session.ActivePlanet != null ? _session.ActivePlanet.PlanetId : BarracksAndFleetSystem.MainBasePlanetId;
                if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(planetId, _session.PlanetConquest))
                {
                    if (_session.Hangar.RepairFlagshipHull(BarracksAndFleetSystem.MainBasePlanetId, _session.ResourceMine, _session.Inventory, out string msMsg))
                    {
                        _session.NotifyStateChanged();
                        _session.TryAutoPersistActiveCampaignSlot();
                        res = ActionResult.Success(msMsg);
                    }
                    else if (!string.IsNullOrEmpty(msMsg))
                    {
                        res = ActionResult.Fail(msMsg);
                    }
                }
            }
            RefreshAll();
            string msg = TrCore(res.Message);
            SetFeedback(msg, isSuccess: res.Ok, isError: !res.Ok);
            if (res.Ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.32f, 1.00f, 0.72f, 1f));
                NotifySessionChanged(msg);
            }
        }

        public void ExecuteRepairEntireFleet()
        {
            if (_session == null) return;
            var res = _session.RepairEntireFleetInHangar();
            if (!res.Ok && _session.IsInsideMotherShip && _session.Hangar != null)
            {
                string planetId = _session.ActivePlanet != null ? _session.ActivePlanet.PlanetId : BarracksAndFleetSystem.MainBasePlanetId;
                if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(planetId, _session.PlanetConquest))
                {
                    if (_session.Hangar.RepairEntireFleet(BarracksAndFleetSystem.MainBasePlanetId, _session.ResourceMine, _session.Inventory, out string msMsg))
                    {
                        _session.NotifyStateChanged();
                        _session.TryAutoPersistActiveCampaignSlot();
                        res = ActionResult.Success(msMsg);
                    }
                    else if (!string.IsNullOrEmpty(msMsg))
                    {
                        res = ActionResult.Fail(msMsg);
                    }
                }
            }
            RefreshAll();
            string msg = TrCore(res.Message);
            SetFeedback(msg, isSuccess: res.Ok, isError: !res.Ok);
            if (res.Ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.32f, 1.00f, 0.72f, 1f));
                NotifySessionChanged(msg);
            }
        }

        public void ApplyDriveMode(MotherShipDriveMode mode)
        {
            if (_ship == null) return;
            MotherShipEngineControlSystem.SetDriveMode(_ship, mode, applyRecommendedAllocation: false);
            RefreshAll();
            Color wave = mode == MotherShipDriveMode.Eco
                ? new Color(0.28f, 0.96f, 0.72f, 1f)
                : (mode == MotherShipDriveMode.Overdrive
                    ? new Color(1.0f, 0.56f, 0.22f, 1f)
                    : new Color(0.32f, 0.88f, 1.0f, 1f));
            _coreCanvas?.TriggerShockwave(wave);
            string modeName = TrCore(MotherShipEngineControlSystem.GetDriveModeNamePt(mode));
            string modeSum = TrCore(MotherShipEngineControlSystem.GetDriveModeSummaryPt(mode));
            string msg = T($"MODO {modeName} ATIVADO ({modeSum})", $"{modeName} MODE ACTIVATED ({modeSum})");
            SetFeedback(msg, isSuccess: true, isError: false);
            NotifySessionChanged(msg);
        }

        public void ApplyRecommendedModeCalibration()
        {
            if (_ship == null) return;
            var cfg = MotherShipEngineControlSystem.EnsureConfig(_ship);
            MotherShipEngineControlSystem.ApplyRecommendedAllocation(_ship, cfg.DriveMode);
            RefreshAll();
            _coreCanvas?.TriggerShockwave(new Color(0.98f, 0.82f, 0.32f, 1f));
            string msg = $"PRESET {TrCore(MotherShipEngineControlSystem.GetDriveModeNamePt(cfg.DriveMode))} · {cfg.ThrusterPips}-{cfg.EfficiencyPips}-{cfg.CoolingPips}";
            SetFeedback(msg, isSuccess: true, isError: false);
            NotifySessionChanged(msg);
        }

        public void ResetCalibrationBalanced()
        {
            if (_ship == null) return;
            MotherShipEngineControlSystem.ResetAllocationBalanced(_ship);
            RefreshAll();
            _coreCanvas?.TriggerShockwave(new Color(0.36f, 0.90f, 1.0f, 1f));
            string msg = T("ENERGIA EQUILIBRADA · 4 · 4 · 4", "BALANCED POWER · 4 · 4 · 4");
            SetFeedback(msg, isSuccess: true, isError: false);
            NotifySessionChanged(msg);
        }

        public void AdjustPowerChannel(EnginePowerChannel channel, int delta)
        {
            if (_ship == null) return;
            bool ok = MotherShipEngineControlSystem.TryAdjustAllocation(_ship, channel, delta, out string msg);
            RefreshAll();
            string loc = TrCore(msg);
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.42f, 0.90f, 1.0f, 1f));
                SetFeedback(loc, isSuccess: true, isError: false);
                NotifySessionChanged(loc);
            }
            else
            {
                SetFeedback(loc, isSuccess: false, isError: true);
            }
        }

        public void SetPowerChannelPips(EnginePowerChannel channel, int targetPips)
        {
            if (_ship == null) return;
            bool ok = MotherShipEngineControlSystem.TrySetChannelPips(_ship, channel, targetPips, out string msg);
            RefreshAll();
            string loc = TrCore(msg);
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.42f, 0.90f, 1.0f, 1f));
                SetFeedback(loc, isSuccess: true, isError: false);
                NotifySessionChanged(loc);
            }
            else
            {
                SetFeedback(loc, isSuccess: false, isError: false);
            }
        }

        public void ExecuteSubsystemUpgrade(ShipSubsystemType subsystem)
        {
            if (_ship == null || _inventory == null) return;
            int fromLevel = GetCurrentSubsystemLevel(subsystem);
            bool ok = MotherShipEngineControlSystem.TryUpgradeSubsystem(
                _ship, _upgrades, _inventory, _resourceMine, subsystem, out var res);

            RefreshAll();
            string msg = TrCore(res.MessagePt);
            if (ok)
            {
                int toLevel = res.NewLevel > fromLevel ? res.NewLevel : GetCurrentSubsystemLevel(subsystem);
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.84f, 0.30f, 1f));
                if (subsystem == ShipSubsystemType.FuelTank)
                    _fuelPlasmaBar?.TriggerSurge();
                SetFeedback(msg, isSuccess: true, isError: false);
                NotifySessionChanged(msg);

                var snapshot = MotherShipEngineControlSystem.BuildUpgradeComparison(
                    _ship, _upgrades, subsystem, fromLevel, toLevel);
                ShowUpgradeComparisonModal(snapshot);
            }
            else
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.34f, 0.42f, 1f));
                SetFeedback(msg, isSuccess: false, isError: true);
            }
        }

        private int GetCurrentSubsystemLevel(ShipSubsystemType subsystem)
        {
            var cfg = MotherShipEngineControlSystem.EnsureConfig(_ship);
            switch (subsystem)
            {
                case ShipSubsystemType.WarpDrive:
                    return _upgrades != null ? _upgrades.WarpDockLevel : 1;
                case ShipSubsystemType.PlanetaryShield:
                    return _upgrades != null ? _upgrades.PlanetaryShieldLevel : 0;
                case ShipSubsystemType.FuelTank:
                    return cfg.FuelTankLevel;
                default:
                    return cfg.ReactorStabilizerLevel;
            }
        }

        private FuelRefuelSource ChooseDefaultRefuelSource()
        {
            if (MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.WarpCells) > 0)
                return FuelRefuelSource.WarpCells;
            if (MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.Minerals) >= 2)
                return FuelRefuelSource.Minerals;
            return FuelRefuelSource.Sovereigns;
        }

        private void NotifySessionChanged(string toastMsg)
        {
            _session?.NotifyStateChanged();
            _onStateMutated?.Invoke();
            if (!string.IsNullOrWhiteSpace(toastMsg))
                _onToast?.Invoke(toastMsg);
        }

        // =========================================================================
        // CONSTRUÇÃO DO CONSOLE ALIENÍGENA ANU EM UI TOOLKIT
        // =========================================================================
        private void BuildConsoleUi()
        {
            CloseUpgradeComparisonModal();
            if (_tutorial != null)
            {
                _tutorial.Dispose();
                _tutorial = null;
            }
            _tutorialIsMandatory = false;

            if (_animSchedule != null)
            {
                _animSchedule.Pause();
                _animSchedule = null;
            }
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }

            if (_uiTheme == null) return;
            _uiTheme.EnsureInitialized();
            var root = _uiTheme.Root;
            if (root == null) return;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !root.styleSheets.Contains(_sheet))
                root.styleSheets.Add(_sheet);

            var backdrop = new VisualElement { name = "mothership_aaa_modal_backdrop" };
            backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            backdrop.AddToClassList("pd-rc-backdrop");
            backdrop.pickingMode = PickingMode.Position;
            backdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    TryRequestClose();
                    evt.StopPropagation();
                }
            });

            var window = new VisualElement { name = "mothership_aaa_modal_window" };
            window.AddToClassList(CosmicThemeApplier.SkipClass);
            window.AddToClassList("pd-rc-window");

            // Câmara de fundo + vidro obsidiana fosco
            var bgArt = new VisualElement { pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("pd-rc-bg-art");
            SetBg(bgArt, BackgroundArtResourcePath);
            window.Add(bgArt);

            var bgGlass = new VisualElement { pickingMode = PickingMode.Ignore };
            bgGlass.AddToClassList("pd-rc-bg-glass");
            window.Add(bgGlass);

            var safe = new VisualElement { name = "reactor_console_safe_content" };
            safe.AddToClassList("pd-rc-safe-content");
            window.Add(safe);

            safe.Add(BuildHeader());

            var workspace = new VisualElement();
            workspace.AddToClassList("pd-rc-workspace");
            workspace.Add(BuildLeftTelemetryColumn());
            workspace.Add(BuildRightManagementColumn());
            safe.Add(workspace);

            // Moldura esculpida ANU no topo (interior transparente, sem interceptar cliques)
            var shellFrame = new VisualElement { name = "reactor_console_shell_frame", pickingMode = PickingMode.Ignore };
            shellFrame.AddToClassList("pd-rc-shell-frame");
            SetBg(shellFrame, ShellFrameArtResourcePath);
            window.Add(shellFrame);

            backdrop.Add(window);
            _backdrop = backdrop;
            root.Add(backdrop);
            backdrop.BringToFront();

            _tutorial = MotherShipPropulsionTutorialOverlay.Attach(
                _backdrop,
                ResolveTutorialTarget,
                SwitchTab,
                OnTutorialCompleted);

            _lastRealtimeTick = Time.realtimeSinceStartup;
            if (Application.isPlaying)
            {
                _animSchedule = backdrop.schedule.Execute(() =>
                {
                    if (!IsOpen) return;
                    float now = Time.realtimeSinceStartup;
                    float dt = Mathf.Clamp(now - _lastRealtimeTick, 0.004f, 0.05f);
                    _lastRealtimeTick = now;
                    Tick(dt);
                }).Every(16);
            }
        }

        private VisualElement BuildHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("pd-rc-header");

            var left = new VisualElement();
            left.AddToClassList("pd-rc-header-left");

            var emblemWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemWrap.AddToClassList("pd-rc-emblem-wrap");
            emblemWrap.Add(CosmicUi.CosmicOurosIcon(42f, "ship_ouros_emblem"));
            left.Add(emblemWrap);

            var titleStack = new VisualElement();
            titleStack.AddToClassList("pd-rc-title-stack");

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("pd-rc-kicker-row");
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("pd-rc-kicker-dot");
            var kicker = new Label(T("DECK 02 · ENGENHARIA ANU", "DECK 02 · ANU ENGINEERING"));
            kicker.AddToClassList("pd-rc-kicker");
            kickerRow.Add(dot);
            kickerRow.Add(kicker);

            var title = new Label(string.IsNullOrWhiteSpace(_customTitle)
                ? T("NÚCLEO QUÂNTICO", "QUANTUM CORE")
                : TrCore(_customTitle));
            title.AddToClassList("pd-rc-title");

            titleStack.Add(kickerRow);
            titleStack.Add(title);
            left.Add(titleStack);
            header.Add(left);

            var right = new VisualElement();
            right.AddToClassList("pd-rc-header-right");

            var strip = new VisualElement();
            strip.AddToClassList("pd-rc-res-strip");
            strip.Add(BuildResourcePlaque("ReactorRes_Gold", CosmicTheme.IconSovereignCoin3D, T("Soberanos", "Sovereigns"), "pd-rc-res-plaque--gold", "pd-rc-res-val--gold", out _resGoldVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Cells", WarpCellIconResourcePath, T("Células de Dobra", "Warp Cells"), "pd-rc-res-plaque--warp", "pd-rc-res-val--warp", out _resCellsVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Metals", CosmicTheme.IconMetals, T("Metais", "Metals"), null, null, out _resMetalsVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Minerals", CosmicTheme.IconMinerals, T("Minerais", "Minerals"), null, null, out _resMineralsVal));
            right.Add(strip);

            var helpBtn = new Button(StartReplayTutorial)
            {
                text = "",
                name = "ReactorReplayTutorialBtn",
                tooltip = T("Rever tutorial guiado do Núcleo Quântico", "Replay guided Quantum Core tutorial")
            };
            helpBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            helpBtn.AddToClassList("pd-rc-help-btn");
            var helpTex = TryLoadTex(HelpIconArtPath);
            if (helpTex != null)
            {
                var helpImg = new Image { image = helpTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                helpImg.AddToClassList("pd-rc-help-icon");
                helpBtn.Add(helpImg);
            }
            var helpLbl = new Label(T("REVER TUTORIAL", "REPLAY TUTORIAL")) { pickingMode = PickingMode.Ignore };
            helpLbl.style.marginLeft = 0;
            helpLbl.style.marginRight = 0;
            helpLbl.style.paddingLeft = 0;
            helpLbl.style.paddingRight = 0;
            helpLbl.style.fontSize = 10;
            helpLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            helpLbl.style.color = new Color(0.91f, 0.96f, 1.0f, 1f);
            helpBtn.Add(helpLbl);
            right.Add(helpBtn);

            var closeBtn = new Button(() => TryRequestClose())
            {
                text = "",
                name = "mothership_modal_close_btn",
                tooltip = T("Fechar [ESC]", "Close [ESC]")
            };
            closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            closeBtn.AddToClassList("pd-rc-close-x-btn");
            var closeTex = TryLoadTex(CloseXArtPath) ?? TryLoadTex("Textures/UI/PlanetaryConquest/Icons/icon_pc_close");
            if (closeTex != null)
                closeBtn.style.backgroundImage = new StyleBackground(closeTex);
            else
                closeBtn.text = "X";
            right.Add(closeBtn);

            header.Add(right);
            return header;
        }

        private static VisualElement BuildResourcePlaque(
            string name,
            string iconPath,
            string tooltip,
            string plaqueModClass,
            string valModClass,
            out Label valLabel)
        {
            var plaque = new VisualElement { name = name, tooltip = tooltip };
            plaque.AddToClassList("pd-rc-res-plaque");
            if (!string.IsNullOrEmpty(plaqueModClass))
                plaque.AddToClassList(plaqueModClass);

            var tex = Resources.Load<Texture2D>(iconPath) ?? CosmicTheme.LoadIcon(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-rc-res-icon");
                plaque.Add(img);
            }

            valLabel = new Label("0") { pickingMode = PickingMode.Ignore };
            valLabel.AddToClassList("pd-rc-res-val");
            if (!string.IsNullOrEmpty(valModClass))
                valLabel.AddToClassList(valModClass);
            plaque.Add(valLabel);
            return plaque;
        }

        private VisualElement BuildLeftTelemetryColumn()
        {
            var col = new VisualElement();
            col.AddToClassList("pd-rc-left-col");

            _holoCard = new VisualElement { name = "ReactorHoloTelemetryCard" };
            _holoCard.AddToClassList("pd-rc-holo-card");

            // Camadas transparentes empilhadas do Orbe Quântico (halo suave tintável, anel externo, turbina 12 pás, núcleo e brilho)
            _holoHalo = new VisualElement { name = "ReactorCoreHaloSoft", pickingMode = PickingMode.Ignore };
            _holoHalo.AddToClassList("pd-rc-holo-halo");
            SetBg(_holoHalo, OrbHaloSoftArtPath);
            _holoCard.Add(_holoHalo);

            _holoRingOuter = new VisualElement { name = "ReactorCoreRingOuter", pickingMode = PickingMode.Ignore };
            _holoRingOuter.AddToClassList("pd-rc-holo-ring-outer");
            SetBg(_holoRingOuter, OrbRingOuterArtPath);
            _holoCard.Add(_holoRingOuter);

            _holoRingInner = new VisualElement { name = "ReactorCoreTurbineInner", pickingMode = PickingMode.Ignore };
            _holoRingInner.AddToClassList("pd-rc-holo-ring-inner");
            SetBg(_holoRingInner, OrbRingInnerArtPath);
            _holoCard.Add(_holoRingInner);

            _holoOrbImg = new VisualElement { name = "ReactorCoreOrbArt", pickingMode = PickingMode.Ignore };
            _holoOrbImg.AddToClassList("pd-rc-holo-orb");
            SetBg(_holoOrbImg, CoreOrbArtPath);
            _holoCard.Add(_holoOrbImg);

            _holoCoreGlow = new VisualElement { name = "ReactorCoreGlowFlare", pickingMode = PickingMode.Ignore };
            _holoCoreGlow.AddToClassList("pd-rc-holo-core-glow");
            SetBg(_holoCoreGlow, OrbCoreGlowArtPath);
            _holoCard.Add(_holoCoreGlow);

            _coreCanvas = new ReactorCoreTelemetryCanvas { name = "ReactorCorePainter2D" };
            _coreCanvas.AddToClassList("pd-rc-holo-canvas");
            _holoCard.Add(_coreCanvas);

            var cornerTl = new Label(T("NÚCLEO ANU", "ANU CORE")) { pickingMode = PickingMode.Ignore };
            cornerTl.AddToClassList("pd-rc-holo-chip");
            cornerTl.AddToClassList("pd-rc-holo-corner-tl");
            _holoCard.Add(cornerTl);

            _holoCornerTemp = new Label("720 K") { name = "ReactorTempLabel", pickingMode = PickingMode.Ignore };
            _holoCornerTemp.AddToClassList("pd-rc-holo-chip");
            _holoCornerTemp.AddToClassList("pd-rc-holo-corner-tr");
            _holoCard.Add(_holoCornerTemp);

            _holoCornerRange = new Label("22 ly") { pickingMode = PickingMode.Ignore };
            _holoCornerRange.AddToClassList("pd-rc-holo-chip");
            _holoCornerRange.AddToClassList("pd-rc-holo-corner-bl");
            _holoCard.Add(_holoCornerRange);

            _holoCornerTank = new Label(T("NV. 1", "LV. 1")) { pickingMode = PickingMode.Ignore };
            _holoCornerTank.AddToClassList("pd-rc-holo-chip");
            _holoCornerTank.AddToClassList("pd-rc-holo-corner-br");
            _holoCard.Add(_holoCornerTank);

            // Leitura central compacta e translúcida sem ocultar as pás giratórias da turbina
            var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
            medallion.AddToClassList("pd-rc-holo-medallion");
            _holoModePill = new Label(T("EQUILIBRADO", "BALANCED")) { name = "ReactorHoloModePill", pickingMode = PickingMode.Ignore };
            _holoModePill.AddToClassList("pd-rc-holo-mode-pill");
            medallion.Add(_holoModePill);

            var fuelPillRow = new VisualElement { pickingMode = PickingMode.Ignore };
            fuelPillRow.AddToClassList("pd-rc-holo-fuel-pill");
            fuelPillRow.style.flexDirection = FlexDirection.Row;
            fuelPillRow.style.alignItems = Align.Center;
            fuelPillRow.style.justifyContent = Justify.Center;

            _holoFuelBig = new Label("12 / 20") { name = "ReactorHoloFuelLabel", pickingMode = PickingMode.Ignore };
            _holoFuelBig.style.fontSize = 11;
            _holoFuelBig.style.unityFontStyleAndWeight = FontStyle.Bold;
            _holoFuelBig.style.color = new Color(0.96f, 0.99f, 1f, 1f);
            _holoFuelBig.style.marginLeft = 0;
            _holoFuelBig.style.marginRight = 0;
            _holoFuelBig.style.paddingLeft = 0;
            _holoFuelBig.style.paddingRight = 0;
            _holoFuelBig.style.whiteSpace = WhiteSpace.NoWrap;

            _holoFuelSub = new Label("· 60%") { pickingMode = PickingMode.Ignore };
            _holoFuelSub.style.fontSize = 10;
            _holoFuelSub.style.unityFontStyleAndWeight = FontStyle.Bold;
            _holoFuelSub.style.color = new Color(0.99f, 0.87f, 0.53f, 1f);
            _holoFuelSub.style.marginLeft = 4;
            _holoFuelSub.style.marginRight = 0;
            _holoFuelSub.style.paddingLeft = 0;
            _holoFuelSub.style.paddingRight = 0;
            _holoFuelSub.style.whiteSpace = WhiteSpace.NoWrap;

            fuelPillRow.Add(_holoFuelBig);
            fuelPillRow.Add(_holoFuelSub);
            medallion.Add(fuelPillRow);
            _holoCard.Add(medallion);
            col.Add(_holoCard);

            _statusBanner = new VisualElement { name = "ReactorStatusBanner" };
            _statusBanner.AddToClassList("pd-rc-status-banner");
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("pd-rc-status-dot");
            _statusBanner.Add(dot);
            _statusText = new Label(T("ESTÁVEL", "STABLE")) { name = "ReactorStatusText" };
            _statusText.AddToClassList("pd-rc-status-text");
            _statusBanner.Add(_statusText);
            col.Add(_statusBanner);

            var multGrid = new VisualElement();
            multGrid.AddToClassList("pd-rc-mult-grid");
            multGrid.Add(BuildMultCard(T("CRUZEIRO", "CRUISE"), ChanThrustIconPath, null, null, "ReactorMult_Cruise", out _multCruise));
            multGrid.Add(BuildMultCard(T("DOBRA", "WARP"), TabEngineIconPath, "pd-rc-mult-card--gold", "pd-rc-mult-bar-fill--cyan", "ReactorMult_Warp", out _multWarp));
            multGrid.Add(BuildMultCard(T("CONSUMO", "BURN"), ChanEffIconPath, "pd-rc-mult-card--violet", "pd-rc-mult-bar-fill--violet", "ReactorMult_Burn", out _multBurn));
            multGrid.Add(BuildMultCard(T("RECARGA", "RECHARGE"), ChanCoolIconPath, "pd-rc-mult-card--emerald", "pd-rc-mult-bar-fill--emerald", "ReactorMult_Recharge", out _multRecharge));
            col.Add(multGrid);

            // Faixa compacta de tiers instalados da Nave-Mãe
            var tierStrip = new VisualElement { name = "ReactorTierStrip" };
            tierStrip.AddToClassList("pd-rc-tier-strip");
            _tierWarpPill = MakeTierPill("WARP T1", "pd-rc-tier-pill--warp");
            _tierShieldPill = MakeTierPill(T("ESC T0", "SHD T0"), "pd-rc-tier-pill--shield");
            _tierStabPill = MakeTierPill(T("ESTAB 1", "STAB 1"), "pd-rc-tier-pill--stab");
            tierStrip.Add(_tierWarpPill);
            tierStrip.Add(_tierShieldPill);
            tierStrip.Add(_tierStabPill);
            col.Add(tierStrip);

            // Alerta compacto de reparo estrutural (visível apenas quando há dano no casco ou frota)
            _hullRepairStrip = new VisualElement { name = "ReactorHullRepairStrip" };
            _hullRepairStrip.AddToClassList("pd-rc-hull-repair-strip");
            _hullRepairStrip.style.display = DisplayStyle.None;

            _hullRepairSummaryLbl = new Label("");
            _hullRepairSummaryLbl.AddToClassList("pd-rc-hull-repair-label");
            _hullRepairStrip.Add(_hullRepairSummaryLbl);

            var repairActions = new VisualElement();
            repairActions.AddToClassList("pd-rc-hull-repair-actions");

            _hullRepairFlagshipBtn = new Button(ExecuteRepairFlagship) { name = "ReactorRepairFlagshipBtn" };
            _hullRepairFlagshipBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            _hullRepairFlagshipBtn.AddToClassList("pd-rc-hull-repair-btn");
            repairActions.Add(_hullRepairFlagshipBtn);

            _hullRepairFleetBtn = new Button(ExecuteRepairEntireFleet) { name = "ReactorRepairFleetBtn" };
            _hullRepairFleetBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            _hullRepairFleetBtn.AddToClassList("pd-rc-hull-repair-btn");
            repairActions.Add(_hullRepairFleetBtn);

            _hullRepairStrip.Add(repairActions);
            col.Add(_hullRepairStrip);

            return col;
        }

        private static Label MakeTierPill(string text, string modClass)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("pd-rc-tier-pill");
            if (!string.IsNullOrEmpty(modClass))
                l.AddToClassList(modClass);
            return l;
        }

        private static VisualElement BuildMultCard(
            string title,
            string iconPath,
            string modClass,
            string fillModClass,
            string valName,
            out MultCardRefs refs)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-rc-mult-card");
            if (!string.IsNullOrEmpty(modClass))
                card.AddToClassList(modClass);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pd-rc-mult-top");
            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-rc-mult-icon");
                top.Add(img);
            }

            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("pd-rc-mult-meta");
            var k = new Label(title) { pickingMode = PickingMode.Ignore };
            k.AddToClassList("pd-rc-mult-k");
            var v = new Label("×1.00") { name = valName, pickingMode = PickingMode.Ignore };
            v.AddToClassList("pd-rc-mult-v");
            meta.Add(k);
            meta.Add(v);
            top.Add(meta);
            card.Add(top);

            var barBg = new VisualElement { pickingMode = PickingMode.Ignore };
            barBg.AddToClassList("pd-rc-mult-bar-bg");
            var barFill = new VisualElement { pickingMode = PickingMode.Ignore };
            barFill.AddToClassList("pd-rc-mult-bar-fill");
            if (!string.IsNullOrEmpty(fillModClass))
                barFill.AddToClassList(fillModClass);
            barFill.style.width = Length.Percent(50);
            barBg.Add(barFill);
            card.Add(barBg);

            var sub = new Label("") { pickingMode = PickingMode.Ignore };
            sub.AddToClassList("pd-rc-mult-sub");
            card.Add(sub);

            refs = new MultCardRefs { Value = v, Sub = sub, Fill = barFill };
            return card;
        }

        private VisualElement BuildRightManagementColumn()
        {
            var col = new VisualElement();
            col.AddToClassList("pd-rc-right-col");

            var tabBar = new VisualElement();
            tabBar.AddToClassList("pd-rc-tab-bar");

            _tabFuelBtn = BuildTabButton("ReactorTab_Fuel", TabFuelIconPath, T("COMBUSTÍVEL", "FUEL"), "1", () => SelectTab(ReactorConsoleTab.Fuel), last: false);
            _tabEngineBtn = BuildTabButton("ReactorTab_Engine", TabEngineIconPath, T("MOTOR", "ENGINE"), "2", () => SelectTab(ReactorConsoleTab.EngineConfig), last: false);
            _tabUpgradesBtn = BuildTabButton("ReactorTab_Upgrades", TabUpgradesIconPath, T("SUBSISTEMAS", "SUBSYSTEMS"), "3", () => SelectTab(ReactorConsoleTab.Upgrades), last: true);
            tabBar.Add(_tabFuelBtn);
            tabBar.Add(_tabEngineBtn);
            tabBar.Add(_tabUpgradesBtn);
            col.Add(tabBar);

            // Aviso inline transitório (oculta automaticamente após alguns segundos; zero barra fixa de rodapé)
            _inlineNotice = new VisualElement { name = "ReactorInlineNotice", pickingMode = PickingMode.Ignore };
            _inlineNotice.style.display = DisplayStyle.None;
            _inlineNotice.style.marginBottom = 6;
            _inlineNotice.style.paddingLeft = 10;
            _inlineNotice.style.paddingRight = 10;
            _inlineNotice.style.paddingTop = 5;
            _inlineNotice.style.paddingBottom = 5;
            _inlineNotice.style.borderTopLeftRadius = 7;
            _inlineNotice.style.borderTopRightRadius = 7;
            _inlineNotice.style.borderBottomLeftRadius = 7;
            _inlineNotice.style.borderBottomRightRadius = 7;
            _inlineNotice.style.borderTopWidth = 1;
            _inlineNotice.style.borderBottomWidth = 1;
            _inlineNotice.style.borderLeftWidth = 1;
            _inlineNotice.style.borderRightWidth = 1;
            _inlineNotice.style.flexShrink = 0;

            _inlineNoticeLbl = new Label("") { name = "ReactorInlineNoticeLabel", pickingMode = PickingMode.Ignore };
            _inlineNoticeLbl.style.fontSize = 10.5f;
            _inlineNoticeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inlineNoticeLbl.style.whiteSpace = WhiteSpace.Normal;
            _inlineNoticeLbl.style.marginLeft = 0;
            _inlineNoticeLbl.style.marginRight = 0;
            _inlineNoticeLbl.style.paddingLeft = 0;
            _inlineNoticeLbl.style.paddingRight = 0;
            _inlineNotice.Add(_inlineNoticeLbl);
            col.Add(_inlineNotice);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-rc-scroll");

            _panelFuel = BuildFuelManagementPanel();
            _panelEngine = BuildEngineConfigPanel();
            _panelUpgrades = BuildSubsystemsUpgradePanel();

            scroll.Add(_panelFuel);
            scroll.Add(_panelEngine);
            scroll.Add(_panelUpgrades);
            col.Add(scroll);

            UpdateTabVisibility();
            return col;
        }

        private static Button BuildTabButton(string name, string iconPath, string text, string hotkey, Action onClick, bool last)
        {
            var btn = new Button(onClick) { text = "", name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-tab-btn");
            if (last) btn.AddToClassList("pd-rc-tab-btn--last");

            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-rc-tab-icon");
                btn.Add(img);
            }
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-rc-tab-label");
            btn.Add(lbl);

            var key = new Label(hotkey) { pickingMode = PickingMode.Ignore };
            key.AddToClassList("pd-rc-tab-key");
            btn.Add(key);
            return btn;
        }

        // ---- TAB 1: COMBUSTÍVEL (ARQUITETURA DE CARDS ILUSTRADOS ANU) ----
        private VisualElement BuildFuelManagementPanel()
        {
            var panel = new VisualElement { name = "ReactorPanel_Fuel" };

            var hint = new Label(T(
                "Troque Células de Dobra, Minerais ou Soberanos para manter o tanque carregado e poder saltar entre planetas.",
                "Trade Warp Cells, Minerals, or Sovereigns to keep your tank fueled for planetary jumps."));
            hint.AddToClassList("pd-rc-section-hint");
            panel.Add(hint);

            // 1. Reservatório Animado de Plasma
            var gaugeSec = new VisualElement();
            gaugeSec.AddToClassList("pd-rc-section");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("pd-rc-fuel-hero-row");
            var leftHdr = new VisualElement();
            leftHdr.AddToClassList("pd-rc-fuel-hero-left");
            var secTitle = new Label(T("RESERVATÓRIO", "RESERVOIR"));
            secTitle.AddToClassList("pd-rc-section-title");
            _fuelHeroValueLbl = new Label("12 / 20") { name = "ReactorFuelGaugeValue" };
            _fuelHeroValueLbl.AddToClassList("pd-rc-fuel-hero-val");
            leftHdr.Add(secTitle);
            leftHdr.Add(_fuelHeroValueLbl);
            heroRow.Add(leftHdr);

            var expandBtn = new Button(() => SelectTab(ReactorConsoleTab.Upgrades))
            {
                text = "",
                name = "ReactorQuickExpandTankBtn"
            };
            expandBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            expandBtn.AddToClassList("pd-rc-mini-link-btn");
            var expLbl = new Label(T("EXPANDIR", "EXPAND")) { pickingMode = PickingMode.Ignore };
            expLbl.style.marginRight = 5;
            expandBtn.Add(expLbl);
            expandBtn.Add(new AnuChevronArrow(10f, 10f, new Color(1f, 0.88f, 0.44f, 1f)));
            heroRow.Add(expandBtn);
            gaugeSec.Add(heroRow);

            var bezelTex = Resources.Load<Texture2D>(FuelBarBezelResourcePath);
            _fuelPlasmaBar = new ReactorPlasmaGaugeBar(bezelTex) { name = "ReactorPlasmaFuelGauge" };
            gaugeSec.Add(_fuelPlasmaBar);

            var subStrip = new VisualElement();
            subStrip.AddToClassList("pd-rc-fuel-sub-strip");
            _fuelTankLvChip = new Label(T("TANQUE 1/5", "TANK 1/5"));
            _fuelTankLvChip.AddToClassList("pd-rc-fuel-sub-chip");
            _fuelSpaceCapChip = new Label("3D · 100 un.");
            _fuelSpaceCapChip.AddToClassList("pd-rc-fuel-sub-chip");
            _fuelBurnChip = new Label(T("QUEIMA ×1.00", "BURN ×1.00"));
            _fuelBurnChip.AddToClassList("pd-rc-fuel-sub-chip");
            subStrip.Add(_fuelTankLvChip);
            subStrip.Add(_fuelSpaceCapChip);
            subStrip.Add(_fuelBurnChip);
            gaugeSec.Add(subStrip);
            panel.Add(gaugeSec);

            var srcSec = new VisualElement { name = "ReactorFuelSourcesSection" };
            srcSec.AddToClassList("pd-rc-section");
            _fuelSourcesSec = srcSec;
            srcSec.Add(BuildSectionHeader(T("1 · FONTE DE SÍNTESE", "1 · SYNTHESIS SOURCE"), T("TOQUE PARA SELECIONAR", "CLICK TO SELECT")));

            var srcRow = new VisualElement();
            srcRow.AddToClassList("pd-rc-source-row");
            _srcCellsCard = BuildSourceCard("RefuelSource_WarpCells", SrcCellsArtPath, T("CÉLULAS", "CELLS"), "1 = +5", last: false,
                () => SelectRefuelSource(FuelRefuelSource.WarpCells), out _srcCellsStockLbl);
            _srcMineralsCard = BuildSourceCard("RefuelSource_Minerals", SrcMineralsArtPath, T("MINERAIS", "MINERALS"), "2 = +5", last: false,
                () => SelectRefuelSource(FuelRefuelSource.Minerals), out _srcMineralsStockLbl);
            _srcSovereignsCard = BuildSourceCard("RefuelSource_Sovereigns", SrcSovereignsArtPath, T("SOBERANOS", "SOVEREIGNS"), "18 = +1", last: true,
                () => SelectRefuelSource(FuelRefuelSource.Sovereigns), out _srcSovereignsStockLbl);
            srcRow.Add(_srcCellsCard);
            srcRow.Add(_srcMineralsCard);
            srcRow.Add(_srcSovereignsCard);
            srcSec.Add(srcRow);
            panel.Add(srcSec);

            var actSec = new VisualElement();
            actSec.AddToClassList("pd-rc-section");
            actSec.Add(BuildSectionHeader(T("2 · INJETOR QUÂNTICO", "2 · QUANTUM INJECTOR"), T("CARGA DIRETA", "DIRECT CHARGE")));

            var batchRow = new VisualElement();
            batchRow.AddToClassList("pd-rc-batch-row");
            _batchPlus5 = BuildBatchCard("RefuelBtn_Plus5", Inject5ArtPath, "+5", T("INJETAR", "INJECT"), isFull: false, last: false, () => ExecuteRefuel(FuelRefuelBatch.Plus5));
            _batchPlus10 = BuildBatchCard("RefuelBtn_Plus10", Inject10ArtPath, "+10", T("INJETAR", "INJECT"), isFull: false, last: false, () => ExecuteRefuel(FuelRefuelBatch.Plus10));
            _batchFull = BuildBatchCard("RefuelBtn_Full", InjectMaxArtPath, "MAX", "100%", isFull: true, last: true, () => ExecuteRefuel(FuelRefuelBatch.Full));
            batchRow.Add(_batchPlus5.Root);
            batchRow.Add(_batchPlus10.Root);
            batchRow.Add(_batchFull.Root);
            actSec.Add(batchRow);
            panel.Add(actSec);

            // Recuperação de Emergência de Combustível (evita softlock quando Fuel <= 0 e sem recursos)
            _emergencyRecoveryCard = new VisualElement { name = "ReactorEmergencyRecoveryCard" };
            _emergencyRecoveryCard.style.flexDirection = FlexDirection.Row;
            _emergencyRecoveryCard.style.alignItems = Align.Center;
            _emergencyRecoveryCard.style.justifyContent = Justify.SpaceBetween;
            _emergencyRecoveryCard.style.paddingLeft = 12; _emergencyRecoveryCard.style.paddingRight = 12;
            _emergencyRecoveryCard.style.paddingTop = 8; _emergencyRecoveryCard.style.paddingBottom = 8;
            _emergencyRecoveryCard.style.marginTop = 8;
            _emergencyRecoveryCard.style.borderTopLeftRadius = 8; _emergencyRecoveryCard.style.borderTopRightRadius = 8;
            _emergencyRecoveryCard.style.borderBottomLeftRadius = 8; _emergencyRecoveryCard.style.borderBottomRightRadius = 8;
            _emergencyRecoveryCard.style.backgroundColor = new Color(0.28f, 0.08f, 0.10f, 0.92f);
            Color emRim = new Color(1.00f, 0.36f, 0.36f, 0.85f);
            _emergencyRecoveryCard.style.borderTopWidth = 1.2f; _emergencyRecoveryCard.style.borderBottomWidth = 1.2f;
            _emergencyRecoveryCard.style.borderLeftWidth = 1.2f; _emergencyRecoveryCard.style.borderRightWidth = 1.2f;
            _emergencyRecoveryCard.style.borderTopColor = emRim; _emergencyRecoveryCard.style.borderBottomColor = emRim;
            _emergencyRecoveryCard.style.borderLeftColor = emRim; _emergencyRecoveryCard.style.borderRightColor = emRim;
            _emergencyRecoveryCard.style.display = DisplayStyle.None;

            _emergencyRecoveryLbl = new Label(T(
                "Tanque zerado sem recursos! Ative o protocolo de emergência (+5 combustível).",
                "Tank empty with no resources! Trigger emergency recovery (+5 fuel)."));
            _emergencyRecoveryLbl.style.fontSize = 11;
            _emergencyRecoveryLbl.style.color = new Color(1.00f, 0.86f, 0.82f);
            _emergencyRecoveryLbl.style.whiteSpace = WhiteSpace.Normal;
            _emergencyRecoveryLbl.style.flexShrink = 1;
            _emergencyRecoveryLbl.style.marginRight = 8;
            _emergencyRecoveryCard.Add(_emergencyRecoveryLbl);

            _emergencyRecoveryBtn = new Button(ExecuteEmergencyWarpRecovery) { name = "ReactorEmergencyRecoveryBtn" };
            _emergencyRecoveryBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            _emergencyRecoveryBtn.style.height = 30;
            _emergencyRecoveryBtn.style.paddingLeft = 12; _emergencyRecoveryBtn.style.paddingRight = 12;
            _emergencyRecoveryBtn.style.backgroundColor = new Color(0.72f, 0.18f, 0.20f, 0.98f);
            _emergencyRecoveryBtn.style.color = Color.white;
            _emergencyRecoveryBtn.style.fontSize = 11;
            _emergencyRecoveryBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            CosmicUi.SetButtonIconAndText(_emergencyRecoveryBtn,
                "Textures/UI/SpaceCombat/Icons/icon_space_warp_alert",
                T("RESGATE +5", "RESCUE +5"), 14f, 5f);
            _emergencyRecoveryCard.Add(_emergencyRecoveryBtn);
            panel.Add(_emergencyRecoveryCard);

            return panel;
        }

        private static VisualElement BuildSectionHeader(string title, string meta)
        {
            var hdr = new VisualElement();
            hdr.AddToClassList("pd-rc-section-header");
            var t = new Label(title);
            t.AddToClassList("pd-rc-section-title");
            var m = new Label(meta);
            m.AddToClassList("pd-rc-section-meta");
            hdr.Add(t);
            hdr.Add(m);
            return hdr;
        }

        private static Button BuildSourceCard(
            string name,
            string artPath,
            string title,
            string rateText,
            bool last,
            Action onClick,
            out Label stockLbl)
        {
            var btn = new Button(onClick) { text = "", name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-source-card");
            if (last) btn.AddToClassList("pd-rc-source-card--last");

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-rc-card-bg-art");
            SetBg(bg, artPath);
            btn.Add(bg);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pd-rc-card-scrim-top");
            var selDot = new VisualElement { pickingMode = PickingMode.Ignore };
            selDot.AddToClassList("pd-rc-select-badge");
            var rate = new Label(rateText) { pickingMode = PickingMode.Ignore };
            rate.AddToClassList("pd-rc-rate-pill");
            top.Add(selDot);
            top.Add(rate);
            btn.Add(top);

            var bot = new VisualElement { pickingMode = PickingMode.Ignore };
            bot.AddToClassList("pd-rc-card-scrim-bot");
            var t = new Label(title) { pickingMode = PickingMode.Ignore };
            t.AddToClassList("pd-rc-source-title");
            stockLbl = new Label("0") { pickingMode = PickingMode.Ignore };
            stockLbl.AddToClassList("pd-rc-source-stock");
            bot.Add(t);
            bot.Add(stockLbl);
            btn.Add(bot);
            return btn;
        }

        private static BatchCardRefs BuildBatchCard(
            string name,
            string artPath,
            string title,
            string actionTag,
            bool isFull,
            bool last,
            Action onClick)
        {
            var btn = new Button(onClick) { text = "", name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-batch-card");
            if (isFull) btn.AddToClassList("pd-rc-batch-card--full");
            if (last) btn.AddToClassList("pd-rc-batch-card--last");

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-rc-card-bg-art");
            SetBg(bg, artPath);
            btn.Add(bg);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pd-rc-batch-top");
            var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-rc-batch-title");

            var gainRow = new VisualElement { pickingMode = PickingMode.Ignore };
            gainRow.AddToClassList("pd-rc-batch-gain-row");
            var gainDelta = new Label("") { pickingMode = PickingMode.Ignore };
            gainDelta.AddToClassList("pd-rc-batch-gain");
            var gainArrow = new AnuChevronArrow(9f, 9f, new Color(0.98f, 0.84f, 0.36f, 1f));
            gainArrow.style.marginLeft = 4;
            gainArrow.style.marginRight = 4;
            var gainResult = new Label("") { pickingMode = PickingMode.Ignore };
            gainResult.AddToClassList("pd-rc-batch-gain");
            gainResult.style.color = new Color(0.45f, 0.98f, 0.78f, 1f);
            gainRow.Add(gainDelta);
            gainRow.Add(gainArrow);
            gainRow.Add(gainResult);

            top.Add(titleLbl);
            top.Add(gainRow);
            btn.Add(top);

            var bot = new VisualElement { pickingMode = PickingMode.Ignore };
            bot.AddToClassList("pd-rc-batch-bot");
            var tagLbl = new Label(actionTag) { pickingMode = PickingMode.Ignore };
            tagLbl.AddToClassList("pd-rc-batch-action-tag");
            var costLbl = new Label("") { pickingMode = PickingMode.Ignore };
            costLbl.AddToClassList("pd-rc-batch-cost");
            bot.Add(tagLbl);
            bot.Add(costLbl);
            btn.Add(bot);

            return new BatchCardRefs
            {
                Root = btn,
                Title = titleLbl,
                GainDelta = gainDelta,
                GainArrow = gainArrow,
                GainResult = gainResult,
                Cost = costLbl,
                ActionTag = tagLbl
            };
        }

        // ---- TAB 2: MOTOR & CONDUÍTES DE ENERGIA ----
        private VisualElement BuildEngineConfigPanel()
        {
            var panel = new VisualElement { name = "ReactorPanel_Engine" };

            var modeSec = new VisualElement { name = "ReactorModeCardsSection" };
            modeSec.AddToClassList("pd-rc-section");
            _modeCardsSec = modeSec;
            modeSec.Add(BuildSectionHeader(T("PERFIL DE PROPULSÃO ANU", "ANU PROPULSION PROFILE"), T("SINCRONIZADO EM VOO 3D", "SYNCED IN 3D FLIGHT")));

            var modeHint = new Label(T(
                "Escolha o perfil do motor: Econômico poupa combustível, Equilibrado serve para viagens comuns e Sobrecarga libera velocidade máxima.",
                "Choose an engine profile: Economical saves fuel, Balanced fits daily travel, and Overdrive unlocks peak speed."));
            modeHint.AddToClassList("pd-rc-section-hint");
            modeSec.Add(modeHint);

            var modesRow = new VisualElement();
            modesRow.AddToClassList("pd-rc-modes-row");
            _modeEco = BuildDriveModeCard(
                "DriveModeBtn_Eco", ModeEcoArtPath, T("ECONÔMICO", "ECONOMICAL"),
                T("Economiza combustível · giro calmo", "Saves fuel · calm spin"),
                new[] { (T("VEL ×0.85", "SPD ×0.85"), ""), (T("DOBRA -32%", "WARP -32%"), "good"), (T("REC +28%", "REC +28%"), "good"), (T("FRIO", "COOL"), "good") },
                last: false, () => ApplyDriveMode(MotherShipDriveMode.Eco));
            _modeBalanced = BuildDriveModeCard(
                "DriveModeBtn_Balanced", ModeBalancedArtPath, T("EQUILIBRADO", "BALANCED"),
                T("Uso diário equilibrado", "Balanced daily travel"),
                new[] { (T("VEL ×1.00", "SPD ×1.00"), ""), (T("DOBRA ×1.00", "WARP ×1.00"), ""), (T("HARMONIA", "HARMONY"), "good"), ("ANU", "") },
                last: false, () => ApplyDriveMode(MotherShipDriveMode.Balanced));
            _modeOverdrive = BuildDriveModeCard(
                "DriveModeBtn_Overdrive", ModeOverdriveArtPath, T("SOBRECARGA", "OVERDRIVE"),
                T("Máxima velocidade · aquece mais", "Maximum speed · runs hotter"),
                new[] { (T("VEL ×1.32", "SPD ×1.32"), "hot"), (T("DOBRA ×1.28", "WARP ×1.28"), "good"), (T("CONS +42%", "BURN +42%"), "hot"), (T("ALTO", "HIGH"), "hot") },
                last: true, () => ApplyDriveMode(MotherShipDriveMode.Overdrive));
            modesRow.Add(_modeEco.Root);
            modesRow.Add(_modeBalanced.Root);
            modesRow.Add(_modeOverdrive.Root);
            modeSec.Add(modesRow);
            panel.Add(modeSec);

            var calSec = new VisualElement { name = "ReactorConduitRowsSection" };
            calSec.AddToClassList("pd-rc-section");
            _conduitRowsSec = calSec;
            var calHdr = new VisualElement();
            calHdr.AddToClassList("pd-rc-section-header");
            var calTitle = new Label(T("CONDUÍTES DE ENERGIA · 12 PIPS", "POWER CONDUITS · 12 PIPS"));
            calTitle.AddToClassList("pd-rc-section-title");

            var calActions = new VisualElement();
            calActions.AddToClassList("pd-rc-cal-actions");
            var presetBtn = new Button(ApplyRecommendedModeCalibration) { text = T("PRESET", "PRESET"), name = "ReactorPresetCalBtn" };
            presetBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            presetBtn.AddToClassList("pd-rc-cal-action-btn");
            var resetBtn = new Button(ResetCalibrationBalanced) { text = "4 · 4 · 4", name = "ReactorResetCalBtn" };
            resetBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            resetBtn.AddToClassList("pd-rc-cal-action-btn");
            calActions.Add(presetBtn);
            calActions.Add(resetBtn);
            calHdr.Add(calTitle);
            calHdr.Add(calActions);
            calSec.Add(calHdr);

            var calHint = new Label(T(
                "Distribua 12 pontos entre Impulso, Eficiência e Resfriamento. Clique em - / + ou direto nas barras.",
                "Split 12 points across Thrust, Efficiency, and Cooling. Click - / + or directly on the bars."));
            calHint.AddToClassList("pd-rc-section-hint");
            calSec.Add(calHint);

            calSec.Add(BuildChannelRow("Thrusters", ChanThrustIconPath, T("IMPULSO", "THRUST"), null, EnginePowerChannel.Thrusters, "pd-rc-pip--filled-thrust", out _chanThrusters));
            calSec.Add(BuildChannelRow("FuelEfficiency", ChanEffIconPath, T("EFICIÊNCIA", "EFFICIENCY"), "pd-rc-channel-row--eff", EnginePowerChannel.FuelEfficiency, "pd-rc-pip--filled-eff", out _chanEfficiency));
            calSec.Add(BuildChannelRow("ReactorCooling", ChanCoolIconPath, T("RESFRIAMENTO", "COOLING"), "pd-rc-channel-row--cool", EnginePowerChannel.ReactorCooling, "pd-rc-pip--filled-cool", out _chanCooling));

            _engineSpaceSyncLbl = new Label("") { name = "ReactorEngineSyncSummary" };
            _engineSpaceSyncLbl.AddToClassList("pd-rc-fuel-sub-chip");
            _engineSpaceSyncLbl.style.marginTop = 2;
            _engineSpaceSyncLbl.style.alignSelf = Align.FlexStart;
            _engineSpaceSyncLbl.style.whiteSpace = WhiteSpace.Normal;
            calSec.Add(_engineSpaceSyncLbl);

            panel.Add(calSec);
            return panel;
        }

        private static ModeCardRefs BuildDriveModeCard(
            string name,
            string artPath,
            string title,
            string description,
            (string txt, string kind)[] chips,
            bool last,
            Action onClick)
        {
            var btn = new Button(onClick) { text = "", name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-mode-card");
            if (last) btn.AddToClassList("pd-rc-mode-card--last");

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-rc-card-bg-art");
            SetBg(bg, artPath);
            btn.Add(bg);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pd-rc-mode-top");
            var tag = new Label(T("ATIVAR", "ACTIVATE")) { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("pd-rc-mode-tag");
            top.Add(tag);
            btn.Add(top);

            var bot = new VisualElement { pickingMode = PickingMode.Ignore };
            bot.AddToClassList("pd-rc-mode-scrim");
            bot.AddToClassList("pd-rc-mode-bot");
            var n = new Label(title) { pickingMode = PickingMode.Ignore };
            n.AddToClassList("pd-rc-mode-name");
            var desc = new Label(description) { pickingMode = PickingMode.Ignore };
            desc.AddToClassList("pd-rc-mode-desc");
            var chipWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            chipWrap.AddToClassList("pd-rc-mode-chips");
            for (int i = 0; i < chips.Length; i++)
            {
                var c = new Label(chips[i].txt) { pickingMode = PickingMode.Ignore };
                c.AddToClassList("pd-rc-mode-chip");
                if (chips[i].kind == "good") c.AddToClassList("pd-rc-mode-chip--good");
                else if (chips[i].kind == "hot") c.AddToClassList("pd-rc-mode-chip--hot");
                chipWrap.Add(c);
            }
            bot.Add(n);
            bot.Add(desc);
            bot.Add(chipWrap);
            btn.Add(bot);

            return new ModeCardRefs { Root = btn, Tag = tag };
        }

        private VisualElement BuildChannelRow(
            string key,
            string iconPath,
            string label,
            string modClass,
            EnginePowerChannel channel,
            string filledClass,
            out ChannelRowRefs refs)
        {
            var row = new VisualElement { name = $"ReactorChannel_{key}" };
            row.AddToClassList("pd-rc-channel-row");
            if (!string.IsNullOrEmpty(modClass))
                row.AddToClassList(modClass);

            var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
            iconBox.AddToClassList("pd-rc-channel-icon-box");
            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-rc-channel-icon-img");
                iconBox.Add(img);
            }
            row.Add(iconBox);

            var body = new VisualElement();
            body.AddToClassList("pd-rc-channel-body");

            var top = new VisualElement();
            top.AddToClassList("pd-rc-channel-top");
            var nameLbl = new Label(label);
            nameLbl.AddToClassList("pd-rc-channel-name");
            var impactLbl = new Label("");
            impactLbl.AddToClassList("pd-rc-channel-impact");
            top.Add(nameLbl);
            top.Add(impactLbl);
            body.Add(top);

            var ctrl = new VisualElement();
            ctrl.AddToClassList("pd-rc-channel-ctrl");

            var minusBtn = new Button(() => AdjustPowerChannel(channel, -1))
            {
                text = "-",
                name = $"CalBtn_{key}_Minus"
            };
            minusBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            minusBtn.AddToClassList("pd-rc-step-btn");
            ctrl.Add(minusBtn);

            var track = new VisualElement();
            track.AddToClassList("pd-rc-pips-track");
            var pips = new Button[MotherShipEngineControlSystem.MaxChannelPips];
            for (int i = 0; i < pips.Length; i++)
            {
                int target = i + 1;
                var pip = new Button(() => SetPowerChannelPips(channel, target))
                {
                    text = "",
                    name = $"CalPip_{key}_{target}"
                };
                pip.AddToClassList(CosmicThemeApplier.SkipClass);
                pip.AddToClassList("pd-rc-pip");
                if (i == pips.Length - 1) pip.AddToClassList("pd-rc-pip--last");
                track.Add(pip);
                pips[i] = pip;
            }
            ctrl.Add(track);

            var plusBtn = new Button(() => AdjustPowerChannel(channel, +1))
            {
                text = "+",
                name = $"CalBtn_{key}_Plus"
            };
            plusBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            plusBtn.AddToClassList("pd-rc-step-btn");
            ctrl.Add(plusBtn);

            var valLbl = new Label("4 / 8") { name = $"CalVal_{key}" };
            valLbl.AddToClassList("pd-rc-channel-val");
            ctrl.Add(valLbl);

            body.Add(ctrl);
            row.Add(body);

            refs = new ChannelRowRefs
            {
                Impact = impactLbl,
                Value = valLbl,
                Pips = pips,
                FilledClass = filledClass
            };
            return row;
        }

        // ---- TAB 3: SUBSISTEMAS — GALERIA 2x2 DE RELÍQUIAS ANU ----
        private VisualElement BuildSubsystemsUpgradePanel()
        {
            var panel = new VisualElement { name = "ReactorPanel_Upgrades" };

            var hint = new Label(T(
                "Evolua cada subsistema para saltar mais longe, carregar mais combustível e desbloquear planetas perigosos.",
                "Upgrade each subsystem to jump farther, hold more fuel, and unlock hazardous planets."));
            hint.AddToClassList("pd-rc-section-hint");
            panel.Add(hint);

            var grid = new VisualElement { name = "ReactorSubsystemsGrid" };
            grid.AddToClassList("pd-rc-upg-grid");
            _subsysGrid = grid;

            grid.Add(BuildUpgradeCard(ShipSubsystemType.WarpDrive, "WarpDrive", SubsysWarpArtPath, null, out _upgWarp));
            grid.Add(BuildUpgradeCard(ShipSubsystemType.FuelTank, "FuelTank", SubsysTankArtPath, "pd-rc-upg-card--tank", out _upgTank));
            grid.Add(BuildUpgradeCard(ShipSubsystemType.ReactorStabilizer, "ReactorStabilizer", SubsysStabilizerArtPath, "pd-rc-upg-card--stab", out _upgStabilizer));
            grid.Add(BuildUpgradeCard(ShipSubsystemType.PlanetaryShield, "PlanetaryShield", SubsysShieldArtPath, "pd-rc-upg-card--shield", out _upgShield));

            panel.Add(grid);
            return panel;
        }

        private VisualElement BuildUpgradeCard(
            ShipSubsystemType subsystem,
            string key,
            string heroArtPath,
            string modClass,
            out UpgradeCardRefs refs)
        {
            var previewInit = MotherShipEngineControlSystem.GetSubsystemPreview(_ship, _upgrades, _inventory, _resourceMine, subsystem);

            var card = new VisualElement { name = $"ReactorUpgCard_{key}" };
            card.AddToClassList("pd-rc-upg-card");
            if (!string.IsNullOrEmpty(modClass))
                card.AddToClassList(modClass);

            // Topo visual full-bleed com título + nível + 5 pips segmentados
            var hero = new VisualElement { pickingMode = PickingMode.Ignore };
            hero.AddToClassList("pd-rc-upg-hero");
            var heroArt = new VisualElement { pickingMode = PickingMode.Ignore };
            heroArt.AddToClassList("pd-rc-upg-hero-art");
            SetBg(heroArt, heroArtPath);
            hero.Add(heroArt);

            var heroTop = new VisualElement { pickingMode = PickingMode.Ignore };
            heroTop.AddToClassList("pd-rc-upg-hero-top");
            var titleLbl = new Label(TrCore(previewInit.TitlePt)) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-rc-upg-title");
            var lvPill = new Label(T("NV. 1 / 5", "LV. 1 / 5")) { name = $"UpgradeLv_{key}", pickingMode = PickingMode.Ignore };
            lvPill.AddToClassList("pd-rc-upg-lv-pill");
            heroTop.Add(titleLbl);
            heroTop.Add(lvPill);
            hero.Add(heroTop);

            var pipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            pipsRow.AddToClassList("pd-rc-upg-pips");
            var pips = new VisualElement[5];
            for (int i = 0; i < 5; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.AddToClassList("pd-rc-upg-pip");
                if (i == 4) p.AddToClassList("pd-rc-upg-pip--last");
                pipsRow.Add(p);
                pips[i] = p;
            }
            hero.Add(pipsRow);
            card.Add(hero);

            var body = new VisualElement();
            body.AddToClassList("pd-rc-upg-body");

            var prevBox = new VisualElement();
            prevBox.AddToClassList("pd-rc-upg-preview");

            var r1 = new VisualElement();
            r1.AddToClassList("pd-rc-upg-stat-row");
            var pBefore = CreateUpgradeStatCell("pd-rc-upg-stat-before");
            var arrow1 = new AnuChevronArrow(10f, 10f, new Color(0.98f, 0.82f, 0.34f, 1f));
            var pAfter = CreateUpgradeStatCell("pd-rc-upg-stat-after");
            r1.Add(pBefore);
            r1.Add(arrow1);
            r1.Add(pAfter);
            prevBox.Add(r1);

            var r2 = new VisualElement();
            r2.AddToClassList("pd-rc-upg-stat-row");
            var sBefore = CreateUpgradeStatCell("pd-rc-upg-stat-before");
            var arrow2 = new AnuChevronArrow(10f, 10f, new Color(0.98f, 0.82f, 0.34f, 1f));
            var sAfter = CreateUpgradeStatCell("pd-rc-upg-stat-after");
            r2.Add(sBefore);
            r2.Add(arrow2);
            r2.Add(sAfter);
            prevBox.Add(r2);

            var deltaLbl = new Label("");
            deltaLbl.AddToClassList("pd-rc-upg-delta");
            prevBox.Add(deltaLbl);
            body.Add(prevBox);

            var costRow = new VisualElement();
            costRow.AddToClassList("pd-rc-cost-row");
            body.Add(costRow);

            var btn = new Button(() => ExecuteSubsystemUpgrade(subsystem))
            {
                text = T("EVOLUIR", "UPGRADE"),
                name = $"UpgradeBtn_{key}"
            };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-upg-btn");
            body.Add(btn);

            card.Add(body);

            refs = new UpgradeCardRefs
            {
                LevelPill = lvPill,
                Pips = pips,
                PrimaryBefore = pBefore,
                PrimaryAfter = pAfter,
                PrimaryArrow = arrow1,
                SecondaryBefore = sBefore,
                SecondaryAfter = sAfter,
                SecondaryArrow = arrow2,
                DeltaLbl = deltaLbl,
                CostRow = costRow,
                ActionBtn = btn
            };
            return card;
        }

        private static Label CreateUpgradeStatCell(string cssClass)
        {
            var lbl = new Label("");
            lbl.AddToClassList(cssClass);
            lbl.style.minWidth = 0;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.flexGrow = 1;
            lbl.style.flexShrink = 1;
            lbl.style.flexBasis = 0;
            return lbl;
        }

        private static Texture2D TryLoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            return Resources.Load<Texture2D>(resourcePath);
        }

        private static void SetBg(VisualElement el, string resourcePath)
        {
            if (el == null) return;
            var tex = TryLoadTex(resourcePath);
            if (tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
        }

        // =========================================================================
        // ATUALIZAÇÃO AO VIVO DE TODOS OS INDICADORES E CONTROLES
        // =========================================================================
        public void RefreshAll()
        {
            if (!IsOpen || _ship == null) return;
            var tel = MotherShipEngineControlSystem.ComputeTelemetry(_ship, _upgrades);

            long gold = _inventory != null ? _inventory.Gold : 0;
            int cells = _inventory != null ? _inventory.GetCount(MotherShipEngineControlSystem.WarpCellItemId) : 0;
            int metals = MotherShipEngineControlSystem.GetAvailableResource(_inventory, _resourceMine, PlanetResourceType.Metals);
            int minerals = MotherShipEngineControlSystem.GetAvailableResource(_inventory, _resourceMine, PlanetResourceType.Minerals);

            if (_resGoldVal != null) _resGoldVal.text = $"{gold:N0}";
            if (_resCellsVal != null) _resCellsVal.text = $"{cells}";
            if (_resMetalsVal != null) _resMetalsVal.text = $"{metals}";
            if (_resMineralsVal != null) _resMineralsVal.text = $"{minerals}";

            _coreCanvas?.SetTelemetry(tel);

            // Tinge o halo radial, anéis e brilho central conforme o modo ativo do motor
            Color modeTint = tel.DriveMode == MotherShipDriveMode.Eco
                ? new Color(0.173f, 0.878f, 0.722f, 1f)   // #2CE0B8
                : (tel.DriveMode == MotherShipDriveMode.Overdrive
                    ? new Color(1.000f, 0.478f, 0.184f, 1f) // #FF7A2F
                    : new Color(0.357f, 0.616f, 1.000f, 1f)); // #5B9DFF
            Color ringTint = Color.Lerp(Color.white, modeTint, 0.55f);
            Color coreTint = Color.Lerp(Color.white, modeTint, 0.35f);

            if (_holoHalo != null)
            {
                _holoHalo.style.unityBackgroundImageTintColor = modeTint;
                _holoHalo.EnableInClassList("pd-rc-holo-halo--eco", tel.DriveMode == MotherShipDriveMode.Eco);
                _holoHalo.EnableInClassList("pd-rc-holo-halo--overdrive", tel.DriveMode == MotherShipDriveMode.Overdrive);
            }
            if (_holoRingOuter != null)
                _holoRingOuter.style.unityBackgroundImageTintColor = ringTint;
            if (_holoRingInner != null)
                _holoRingInner.style.unityBackgroundImageTintColor = modeTint;
            if (_holoCoreGlow != null)
                _holoCoreGlow.style.unityBackgroundImageTintColor = coreTint;

            if (_holoModePill != null)
            {
                _holoModePill.text = TrCore(MotherShipEngineControlSystem.GetDriveModeNamePt(tel.DriveMode));
                _holoModePill.EnableInClassList("pd-rc-holo-mode-pill--eco", tel.DriveMode == MotherShipDriveMode.Eco);
                _holoModePill.EnableInClassList("pd-rc-holo-mode-pill--overdrive", tel.DriveMode == MotherShipDriveMode.Overdrive);
            }
            if (_holoFuelBig != null) _holoFuelBig.text = $"{tel.Fuel} / {tel.MaxFuel}";
            if (_holoFuelSub != null) _holoFuelSub.text = $"· {tel.FuelPercentInt}%";
            if (_holoCornerTemp != null) _holoCornerTemp.text = $"{tel.CoreTemperatureKelvin} K";
            if (_holoCornerRange != null) _holoCornerRange.text = $"{tel.MaxWarpDistanceLy:0} ly";
            if (_holoCornerTank != null) _holoCornerTank.text = T($"NV. {tel.FuelTankLevel}", $"LV. {tel.FuelTankLevel}");

            if (_statusBanner != null && _statusText != null)
            {
                _statusText.text = TrCore(MotherShipEngineControlSystem.GetOperationalStatusTextPt(tel.OperationalState));
                bool isWarn = tel.OperationalState == ReactorOperationalState.FuelDepleted
                    || tel.OperationalState == ReactorOperationalState.LowFuel
                    || tel.OperationalState == ReactorOperationalState.ThermalWarning;
                _statusBanner.EnableInClassList("pd-rc-status-banner--warn", isWarn);
                _statusBanner.EnableInClassList("pd-rc-status-banner--eco", !isWarn && tel.OperationalState == ReactorOperationalState.EcoOptimal);
                _statusBanner.EnableInClassList("pd-rc-status-banner--overdrive", !isWarn && tel.OperationalState == ReactorOperationalState.OverdriveActive);
            }

            UpdateMultCard(_multCruise, $"×{tel.CruiseSpeedMultiplier:0.00}", $"{T("IMP", "THR")} {tel.ThrusterPips}/8 · W{tel.WarpDockLevel}",
                tel.CruiseSpeedMultiplier / 1.7f, tel.CruiseSpeedMultiplier >= 1.12f, tel.CruiseSpeedMultiplier < 0.92f);
            UpdateMultCard(_multWarp, $"×{tel.WarpSpeedMultiplier:0.00}", $"T{tel.WarpTier} · {tel.MaxWarpDistanceLy:0} ly",
                tel.WarpSpeedMultiplier / 1.8f, tel.WarpSpeedMultiplier >= 1.15f, false);
            UpdateMultCard(_multBurn, $"×{tel.FuelBurnRateMultiplier:0.00}", $"{T("EFI", "EFF")} {tel.EfficiencyPips}/8 · E{tel.ReactorStabilizerLevel}",
                tel.FuelBurnRateMultiplier / 1.6f, tel.FuelBurnRateMultiplier <= 0.90f, tel.FuelBurnRateMultiplier >= 1.18f);
            UpdateMultCard(_multRecharge, $"×{tel.RechargeRateMultiplier:0.00}", $"{T("RES", "COL")} {tel.CoolingPips}/8 · {tel.CoreTemperatureKelvin}K",
                tel.RechargeRateMultiplier / 1.6f, tel.RechargeRateMultiplier >= 1.12f, tel.RechargeRateMultiplier < 0.88f);

            if (_tierWarpPill != null) _tierWarpPill.text = $"WARP T{tel.WarpTier}";
            if (_tierShieldPill != null) _tierShieldPill.text = $"{T("ESC", "SHD")} T{tel.ShieldTier}";
            if (_tierStabPill != null) _tierStabPill.text = $"{T("ESTAB", "STAB")} {tel.ReactorStabilizerLevel}";

            RefreshFuelTab(tel);
            RefreshEngineTab(tel);
            RefreshUpgradesTab();
            RefreshHullRepairStrip();
            UpdateTabVisibility();
        }

        private void RefreshHullRepairStrip()
        {
            if (_hullRepairStrip == null) return;
            var hangar = _session?.Hangar;
            if (hangar == null)
            {
                _hullRepairStrip.style.display = DisplayStyle.None;
                return;
            }
            int dmgPct = Mathf.Clamp(hangar.FlagshipStructuralDamagePercent, 0, 100);
            var (allMet, allSov, damagedCount, includesFlagship) = hangar.GetFullFleetRepairSummary();
            bool needsAny = dmgPct > 0 || damagedCount > 0;
            _hullRepairStrip.style.display = needsAny ? DisplayStyle.Flex : DisplayStyle.None;
            if (!needsAny) return;

            string repairIcon = Resources.Load<Texture2D>("Textures/UI/SpaceCombat/Icons/icon_space_repair") != null
                ? "Textures/UI/SpaceCombat/Icons/icon_space_repair"
                : "Textures/UI/PlanetaryConquest/Icons/icon_pc_repair";

            if (_hullRepairSummaryLbl != null)
                _hullRepairSummaryLbl.text = T($"Casco {100 - dmgPct}% · Danif.: {damagedCount}", $"Hull {100 - dmgPct}% · Dmg: {damagedCount}");
            if (_hullRepairFlagshipBtn != null)
            {
                if (dmgPct > 0)
                {
                    var (fm, fs) = hangar.GetFlagshipRepairCost();
                    _hullRepairFlagshipBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(_hullRepairFlagshipBtn, repairIcon,
                        T($"NM ({fm}M+{fs:N0})", $"MS ({fm}M+{fs:N0})"), 11f, 3f);
                }
                else
                {
                    _hullRepairFlagshipBtn.style.display = DisplayStyle.None;
                }
            }
            if (_hullRepairFleetBtn != null)
            {
                if (includesFlagship || damagedCount > 0)
                {
                    _hullRepairFleetBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(_hullRepairFleetBtn, repairIcon,
                        T($"FROTA ({allMet}M+{allSov:N0})", $"FLEET ({allMet}M+{allSov:N0})"), 11f, 3f);
                }
                else
                {
                    _hullRepairFleetBtn.style.display = DisplayStyle.None;
                }
            }
        }

        private static void UpdateMultCard(MultCardRefs card, string value, string sub, float bar01, bool good, bool hot)
        {
            if (card == null) return;
            if (card.Value != null)
            {
                card.Value.text = value;
                card.Value.EnableInClassList("pd-rc-mult-v--good", good);
                card.Value.EnableInClassList("pd-rc-mult-v--hot", hot);
            }
            if (card.Sub != null) card.Sub.text = sub;
            if (card.Fill != null) card.Fill.style.width = Length.Percent(Mathf.Clamp(bar01, 0.10f, 1f) * 100f);
        }

        private void RefreshFuelTab(MotherShipEngineTelemetry tel)
        {
            if (_fuelHeroValueLbl != null)
                _fuelHeroValueLbl.text = $"{tel.Fuel} / {tel.MaxFuel}";

            if (_fuelPlasmaBar != null)
            {
                var barTheme = tel.Fuel <= 0
                    ? CosmicPlasmaBarTheme.CriticalCrimson
                    : (tel.FuelRatio01 <= 0.25f
                        ? CosmicPlasmaBarTheme.SolarOverdrive
                        : (tel.DriveMode == MotherShipDriveMode.Eco
                            ? CosmicPlasmaBarTheme.EmeraldOrbit
                            : CosmicPlasmaBarTheme.CyanIon));
                _fuelPlasmaBar.SetState(tel.FuelRatio01, barTheme, $"{tel.FuelPercentInt}%  ·  {tel.Fuel} / {tel.MaxFuel}");
            }

            if (_fuelTankLvChip != null) _fuelTankLvChip.text = T($"TANQUE {tel.FuelTankLevel}/{MotherShipEngineControlSystem.MaxFuelTankLevel}", $"TANK {tel.FuelTankLevel}/{MotherShipEngineControlSystem.MaxFuelTankLevel}");
            if (_fuelSpaceCapChip != null) _fuelSpaceCapChip.text = $"3D · {tel.SpaceFlightMaxWarpFuel:0} un.";
            if (_fuelBurnChip != null) _fuelBurnChip.text = T($"QUEIMA ×{tel.FuelBurnRateMultiplier:0.00}", $"BURN ×{tel.FuelBurnRateMultiplier:0.00}");

            long cells = MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.WarpCells);
            long mins = MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.Minerals);
            long sob = MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.Sovereigns);

            if (_srcCellsStockLbl != null) _srcCellsStockLbl.text = $"{cells} un.";
            if (_srcMineralsStockLbl != null) _srcMineralsStockLbl.text = $"{mins} un.";
            if (_srcSovereignsStockLbl != null) _srcSovereignsStockLbl.text = $"{sob:N0}";

            _srcCellsCard?.EnableInClassList("pd-rc-source-card--selected", _selectedSource == FuelRefuelSource.WarpCells);
            _srcMineralsCard?.EnableInClassList("pd-rc-source-card--selected", _selectedSource == FuelRefuelSource.Minerals);
            _srcSovereignsCard?.EnableInClassList("pd-rc-source-card--selected", _selectedSource == FuelRefuelSource.Sovereigns);

            UpdateBatchCard(_batchPlus5, FuelRefuelBatch.Plus5);
            UpdateBatchCard(_batchPlus10, FuelRefuelBatch.Plus10);
            UpdateBatchCard(_batchFull, FuelRefuelBatch.Full);

            if (_emergencyRecoveryCard != null)
            {
                bool isEmpty = tel.Fuel <= 0;
                bool canRescue = MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(_ship, _inventory, _resourceMine);
                _emergencyRecoveryCard.style.display = isEmpty ? DisplayStyle.Flex : DisplayStyle.None;
                if (isEmpty && _emergencyRecoveryBtn != null)
                {
                    _emergencyRecoveryBtn.SetEnabled(canRescue);
                    _emergencyRecoveryBtn.style.opacity = canRescue ? 1f : 0.65f;
                }
            }
        }

        private void UpdateBatchCard(BatchCardRefs card, FuelRefuelBatch batch)
        {
            if (card == null || card.Root == null) return;
            var q = MotherShipEngineControlSystem.QuoteRefuel(_ship, _inventory, _resourceMine, _selectedSource, batch);

            if (q.IsTankFull)
            {
                card.GainDelta.text = "100%";
                card.GainArrow.style.display = DisplayStyle.None;
                card.GainResult.text = T("CHEIO", "FULL");
                card.Cost.text = "OK";
                card.ActionTag.text = T("COMPLETO", "COMPLETE");
            }
            else
            {
                card.GainDelta.text = $"+{q.FuelGain}";
                card.GainArrow.style.display = DisplayStyle.Flex;
                card.GainResult.text = $"{q.ResultFuel}/{q.MaxFuel}";
                string unitShort = ShortCostUnit(q.CostUnitPt);
                card.Cost.text = $"{q.CostAmount:N0} {unitShort}";
                card.ActionTag.text = batch == FuelRefuelBatch.Full ? T("COMPLETAR", "FILL") : T("INJETAR", "INJECT");
            }

            card.Root.EnableInClassList("pd-rc-batch-card--disabled", !q.CanRefuel);
            card.Cost.EnableInClassList("pd-rc-batch-cost--blocked", !q.CanRefuel && !q.IsTankFull);
            card.Root.tooltip = q.CanRefuel
                ? T($"Injetar +{q.FuelGain} ({q.CostAmount:N0} {q.CostUnitPt})", $"Inject +{q.FuelGain} ({q.CostAmount:N0} {TrCore(q.CostUnitPt)})")
                : TrCore(q.BlockedReasonPt);
        }

        private static string ShortCostUnit(string unitPt)
        {
            if (string.IsNullOrEmpty(unitPt)) return "";
            if (unitPt.StartsWith("Célula", StringComparison.OrdinalIgnoreCase)) return T("CÉL", "CEL");
            if (unitPt.StartsWith("Minera", StringComparison.OrdinalIgnoreCase)) return "MIN";
            return "SOB";
        }

        private void RefreshEngineTab(MotherShipEngineTelemetry tel)
        {
            UpdateModeCard(_modeEco, tel.DriveMode == MotherShipDriveMode.Eco, "pd-rc-mode-card--active-eco");
            UpdateModeCard(_modeBalanced, tel.DriveMode == MotherShipDriveMode.Balanced, "pd-rc-mode-card--active-balanced");
            UpdateModeCard(_modeOverdrive, tel.DriveMode == MotherShipDriveMode.Overdrive, "pd-rc-mode-card--active-overdrive");

            UpdateChannelRow(_chanThrusters, tel.ThrusterPips, $"{T("CRU", "CRU")} ×{tel.CruiseSpeedMultiplier:0.00} · {T("DOB", "WRP")} ×{tel.WarpSpeedMultiplier:0.00}");
            UpdateChannelRow(_chanEfficiency, tel.EfficiencyPips, $"{T("QUEIMA", "BURN")} ×{tel.FuelBurnRateMultiplier:0.00}");
            UpdateChannelRow(_chanCooling, tel.CoolingPips, $"{T("REC", "REC")} ×{tel.RechargeRateMultiplier:0.00} · {tel.CoreTemperatureKelvin} K");

            if (_engineSpaceSyncLbl != null)
            {
                string profName = tel.EquivalentSpaceProfile == SpacePropulsionProfile.Overdrive
                    ? T("SOBRECARGA", "OVERDRIVE")
                    : (tel.EquivalentSpaceProfile == SpacePropulsionProfile.Tactical ? T("TÁTICO / ECONÔMICO", "TACTICAL / ECONOMICAL") : T("CRUZEIRO", "CRUISE"));
                _engineSpaceSyncLbl.text = T(
                    $"VOO 3D: {profName} · CALOR {Mathf.RoundToInt(tel.ThermalLoad01 * 100f)}% · {tel.SpaceFlightMaxWarpFuel:0} un.",
                    $"3D FLIGHT: {profName} · HEAT {Mathf.RoundToInt(tel.ThermalLoad01 * 100f)}% · {tel.SpaceFlightMaxWarpFuel:0} u.");
            }
        }

        private static void UpdateModeCard(ModeCardRefs card, bool active, string activeClass)
        {
            if (card == null || card.Root == null) return;
            card.Root.EnableInClassList(activeClass, active);
            if (card.Tag != null)
            {
                card.Tag.text = active ? T("ATIVO", "ACTIVE") : T("ATIVAR", "ACTIVATE");
                card.Tag.EnableInClassList("pd-rc-mode-tag--active", active);
            }
        }

        private static void UpdateChannelRow(ChannelRowRefs row, int pips, string impactText)
        {
            if (row == null) return;
            if (row.Impact != null) row.Impact.text = impactText;
            if (row.Value != null) row.Value.text = $"{pips} / {MotherShipEngineControlSystem.MaxChannelPips}";
            if (row.Pips == null) return;
            for (int i = 0; i < row.Pips.Length; i++)
                row.Pips[i].EnableInClassList(row.FilledClass, i < pips);
        }

        private void RefreshUpgradesTab()
        {
            UpdateUpgradeCard(_upgWarp, ShipSubsystemType.WarpDrive);
            UpdateUpgradeCard(_upgTank, ShipSubsystemType.FuelTank);
            UpdateUpgradeCard(_upgStabilizer, ShipSubsystemType.ReactorStabilizer);
            UpdateUpgradeCard(_upgShield, ShipSubsystemType.PlanetaryShield);
        }

        private void UpdateUpgradeCard(UpgradeCardRefs card, ShipSubsystemType subsystem)
        {
            if (card == null) return;
            var p = MotherShipEngineControlSystem.GetSubsystemPreview(_ship, _upgrades, _inventory, _resourceMine, subsystem);

            card.LevelPill.text = T($"NV. {p.CurrentLevel} / {p.MaxLevel}", $"LV. {p.CurrentLevel} / {p.MaxLevel}");
            for (int i = 0; i < card.Pips.Length; i++)
                card.Pips[i].EnableInClassList("pd-rc-upg-pip--on", i < p.CurrentLevel);

            card.PrimaryBefore.text = TrCore(p.CurrentPrimaryStatPt);
            card.PrimaryAfter.text = p.IsMaxLevel ? "MAX" : TrCore(p.NextPrimaryStatPt);
            card.PrimaryArrow.style.opacity = p.IsMaxLevel ? 0.35f : 1f;

            if (subsystem == ShipSubsystemType.PlanetaryShield)
            {
                bool isEn = !LocalizationCatalog.IsPortuguese(ActiveLang);
                string beforeAccess = isEn
                    ? MotherShipEngineControlSystem.GetShieldAccessSummaryEn(p.CurrentTier)
                    : TrCore(MotherShipEngineControlSystem.GetShieldAccessSummaryPt(p.CurrentTier));
                string afterAccess = p.IsMaxLevel
                    ? "MAX"
                    : (isEn
                        ? MotherShipEngineControlSystem.GetShieldAccessSummaryEn(p.NextTier)
                        : TrCore(MotherShipEngineControlSystem.GetShieldAccessSummaryPt(p.NextTier)));
                card.SecondaryBefore.text = beforeAccess;
                card.SecondaryAfter.text = afterAccess;
            }
            else
            {
                card.SecondaryBefore.text = TrCore(p.CurrentSecondaryStatPt);
                card.SecondaryAfter.text = p.IsMaxLevel ? "MAX" : TrCore(p.NextSecondaryStatPt);
            }
            card.SecondaryArrow.style.opacity = p.IsMaxLevel ? 0.35f : 1f;

            card.DeltaLbl.text = TrCore(p.DeltaSummaryPt);

            card.CostRow.Clear();
            if (!p.IsMaxLevel)
            {
                AddCostChip(card.CostRow, CosmicTheme.IconSovereignCoin3D, $"{p.GoldCost:N0}", "SOB", p.HaveGold >= p.GoldCost);
                AddCostChip(card.CostRow, CosmicTheme.IconMetals, $"{p.MetalsCost}", T("Metais", "Metals"), p.HaveMetals >= p.MetalsCost);
                AddCostChip(card.CostRow, CosmicTheme.IconMinerals, $"{p.MineralsCost}", T("Minerais", "Minerals"), p.HaveMinerals >= p.MineralsCost);
            }
            else
            {
                AddCostChip(card.CostRow, CosmicTheme.IconCosmicOurosEmblem, T("COMPLETO", "COMPLETE"), T("Nível Máximo", "Max Level"), true);
            }

            if (p.IsMaxLevel)
            {
                card.ActionBtn.text = T("MÁXIMO", "MAX");
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--max", true);
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--disabled", false);
                card.ActionBtn.tooltip = TrCore(p.BlockedReasonPt);
            }
            else
            {
                card.ActionBtn.text = p.CanAfford
                    ? T($"EVOLUIR  NV. {p.CurrentLevel + 1}", $"UPGRADE  LV. {p.CurrentLevel + 1}")
                    : T($"INSUFICIENTE · NV. {p.CurrentLevel + 1}", $"INSUFFICIENT · LV. {p.CurrentLevel + 1}");
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--max", false);
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--disabled", !p.CanAfford);
                card.ActionBtn.tooltip = p.CanAfford ? TrCore(p.DeltaSummaryPt) : TrCore(p.BlockedReasonPt);
            }
        }

        private static void AddCostChip(VisualElement host, string iconPath, string text, string tooltip, bool enough)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore, tooltip = tooltip };
            chip.AddToClassList("pd-rc-cost-chip");
            if (!enough) chip.AddToClassList("pd-rc-cost-chip--missing");

            var tex = Resources.Load<Texture2D>(iconPath) ?? CosmicTheme.LoadIcon(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-rc-cost-icon");
                chip.Add(img);
            }
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-rc-cost-txt");
            chip.Add(lbl);
            host.Add(chip);
        }

        private void UpdateTabVisibility()
        {
            if (_panelFuel != null) _panelFuel.style.display = _activeTab == ReactorConsoleTab.Fuel ? DisplayStyle.Flex : DisplayStyle.None;
            if (_panelEngine != null) _panelEngine.style.display = _activeTab == ReactorConsoleTab.EngineConfig ? DisplayStyle.Flex : DisplayStyle.None;
            if (_panelUpgrades != null) _panelUpgrades.style.display = _activeTab == ReactorConsoleTab.Upgrades ? DisplayStyle.Flex : DisplayStyle.None;

            _tabFuelBtn?.EnableInClassList("pd-rc-tab-btn--active", _activeTab == ReactorConsoleTab.Fuel);
            _tabEngineBtn?.EnableInClassList("pd-rc-tab-btn--active", _activeTab == ReactorConsoleTab.EngineConfig);
            _tabUpgradesBtn?.EnableInClassList("pd-rc-tab-btn--active", _activeTab == ReactorConsoleTab.Upgrades);
        }

        private void SetFeedback(string message, bool isSuccess, bool isError)
        {
            if (_inlineNotice == null || _inlineNoticeLbl == null) return;
            if (string.IsNullOrWhiteSpace(message))
            {
                _inlineNotice.style.display = DisplayStyle.None;
                _inlineNoticeTimer = 0f;
                return;
            }

            _inlineNoticeLbl.text = message;
            Color bg = isError
                ? new Color(0.24f, 0.06f, 0.09f, 0.94f)
                : (isSuccess ? new Color(0.04f, 0.16f, 0.14f, 0.94f) : new Color(0.04f, 0.04f, 0.04f, 0.94f));
            Color border = isError
                ? new Color(0.98f, 0.36f, 0.42f, 0.72f)
                : (isSuccess ? new Color(0.22f, 0.90f, 0.72f, 0.72f) : new Color(0.36f, 0.76f, 0.98f, 0.54f));
            Color textCol = isError
                ? new Color(1.00f, 0.84f, 0.86f, 1f)
                : (isSuccess ? new Color(0.76f, 1.00f, 0.92f, 1f) : new Color(0.86f, 0.94f, 1.00f, 1f));

            _inlineNotice.style.backgroundColor = bg;
            _inlineNotice.style.borderTopColor = border;
            _inlineNotice.style.borderBottomColor = border;
            _inlineNotice.style.borderLeftColor = border;
            _inlineNotice.style.borderRightColor = border;
            _inlineNoticeLbl.style.color = textCol;
            _inlineNotice.style.display = DisplayStyle.Flex;
            _inlineNoticeTimer = InlineNoticeDurationSec;
        }

        private void ShowUpgradeComparisonModal(SubsystemUpgradeComparisonSnapshot snap)
        {
            CloseUpgradeComparisonModal();
            if (_backdrop == null || snap == null) return;

            bool isEn = !LocalizationCatalog.IsPortuguese(ActiveLang);
            string title = isEn ? snap.TitleEn : TrCore(snap.TitlePt);
            string before1 = isEn ? snap.BeforeLine1En : TrCore(snap.BeforeLine1Pt);
            string after1 = isEn ? snap.AfterLine1En : TrCore(snap.AfterLine1Pt);
            string before2 = isEn ? snap.BeforeLine2En : TrCore(snap.BeforeLine2Pt);
            string after2 = isEn ? snap.AfterLine2En : TrCore(snap.AfterLine2Pt);
            string delta = isEn ? snap.DeltaHeadlineEn : TrCore(snap.DeltaHeadlinePt);

            var modalBackdrop = new VisualElement { name = "ReactorUpgradeComparisonBackdrop" };
            modalBackdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            modalBackdrop.AddToClassList("pd-rc-upgmodal-backdrop");
            modalBackdrop.pickingMode = PickingMode.Position;
            modalBackdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == modalBackdrop)
                {
                    CloseUpgradeComparisonModal();
                    evt.StopPropagation();
                }
            });

            var card = new VisualElement { name = "ReactorUpgradeComparisonCard" };
            card.AddToClassList("pd-rc-upgmodal-card");

            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            glow.AddToClassList("pd-rc-upgmodal-glow");
            SetBg(glow, UpgradeCrestGlowArtPath);
            card.Add(glow);

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("pd-rc-upgmodal-icon");
            SetBg(icon, GetSubsystemArtPath(snap.Subsystem));
            card.Add(icon);

            var badge = new Label(T("MELHORIA CONCLUÍDA", "UPGRADE COMPLETE")) { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("pd-rc-upgmodal-badge");
            card.Add(badge);

            var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-rc-upgmodal-title");
            card.Add(titleLbl);

            var subRow = new VisualElement { pickingMode = PickingMode.Ignore };
            subRow.AddToClassList("pd-rc-upgmodal-sub");
            subRow.style.flexDirection = FlexDirection.Row;
            subRow.style.alignItems = Align.Center;
            subRow.style.justifyContent = Justify.Center;
            var fromTierLbl = new Label(T($"NV. {snap.FromTier}", $"LV. {snap.FromTier}")) { pickingMode = PickingMode.Ignore };
            fromTierLbl.AddToClassList("pd-rc-upgmodal-sub");
            fromTierLbl.style.marginBottom = 0;
            fromTierLbl.style.whiteSpace = WhiteSpace.NoWrap;
            var subArrow = new AnuChevronArrow(9f, 9f, new Color(0.965f, 0.831f, 0.424f, 1f));
            subArrow.style.marginLeft = 6;
            subArrow.style.marginRight = 6;
            var toTierLbl = new Label(T($"NV. {snap.ToTier}", $"LV. {snap.ToTier}")) { pickingMode = PickingMode.Ignore };
            toTierLbl.AddToClassList("pd-rc-upgmodal-sub");
            toTierLbl.style.marginBottom = 0;
            toTierLbl.style.whiteSpace = WhiteSpace.NoWrap;
            subRow.Add(fromTierLbl);
            subRow.Add(subArrow);
            subRow.Add(toTierLbl);
            card.Add(subRow);

            var rows = new VisualElement { pickingMode = PickingMode.Ignore };
            rows.AddToClassList("pd-rc-upgmodal-rows");
            rows.Add(BuildUpgradeModalStatRow(before1, after1));
            rows.Add(BuildUpgradeModalStatRow(before2, after2));
            card.Add(rows);

            var deltaLbl = new Label(delta) { pickingMode = PickingMode.Ignore };
            deltaLbl.AddToClassList("pd-rc-upgmodal-delta");
            card.Add(deltaLbl);

            var cta = new Button(CloseUpgradeComparisonModal)
            {
                text = T("CONTINUAR", "CONTINUE"),
                name = "ReactorUpgradeComparisonContinueBtn"
            };
            cta.AddToClassList(CosmicThemeApplier.SkipClass);
            cta.AddToClassList("pd-rc-upgmodal-cta");
            card.Add(cta);

            modalBackdrop.Add(card);
            _backdrop.Add(modalBackdrop);
            modalBackdrop.BringToFront();

            _upgModalBackdrop = modalBackdrop;
            _upgModalCard = card;
            _upgModalGlow = glow;
            _upgModalAnimTime = 0f;
            _upgModalGlowAngle = 0f;
            card.style.scale = new Scale(new Vector2(Application.isPlaying ? 0.88f : 1f, Application.isPlaying ? 0.88f : 1f));
            card.style.opacity = Application.isPlaying ? 0f : 1f;
        }

        private static VisualElement BuildUpgradeModalStatRow(string beforeText, string afterText)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("pd-rc-upgmodal-row");

            var beforeLbl = new Label(beforeText ?? "") { pickingMode = PickingMode.Ignore };
            beforeLbl.AddToClassList("pd-rc-upgmodal-before");

            var arrow = new AnuChevronArrow(10f, 10f, new Color(0.965f, 0.831f, 0.424f, 1f));
            arrow.AddToClassList("pd-rc-upgmodal-arrow");

            var afterLbl = new Label(afterText ?? "") { pickingMode = PickingMode.Ignore };
            afterLbl.AddToClassList("pd-rc-upgmodal-after");

            row.Add(beforeLbl);
            row.Add(arrow);
            row.Add(afterLbl);
            return row;
        }

        private static string GetSubsystemArtPath(ShipSubsystemType subsystem)
        {
            switch (subsystem)
            {
                case ShipSubsystemType.WarpDrive: return SubsysWarpArtPath;
                case ShipSubsystemType.FuelTank: return SubsysTankArtPath;
                case ShipSubsystemType.ReactorStabilizer: return SubsysStabilizerArtPath;
                default: return SubsysShieldArtPath;
            }
        }

        public void CloseUpgradeComparisonModal()
        {
            if (_upgModalBackdrop != null)
            {
                _upgModalBackdrop.RemoveFromHierarchy();
                _upgModalBackdrop = null;
            }
            _upgModalCard = null;
            _upgModalGlow = null;
            _upgModalAnimTime = 0f;
        }

        // =========================================================================
        // PAINTER2D: SETA CHEVRON ANU (substitui ASCII "->" com nitidez vetorial)
        // =========================================================================
        private sealed class AnuChevronArrow : VisualElement
        {
            private readonly Color _color;

            public AnuChevronArrow(float width, float height, Color color)
            {
                _color = color;
                pickingMode = PickingMode.Ignore;
                style.width = width;
                style.height = height;
                style.flexShrink = 0;
                generateVisualContent += OnDraw;
            }

            private void OnDraw(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 1f || r.height <= 1f) return;
                var p = mgc.painter2D;
                float mx = r.width * 0.5f;
                float my = r.height * 0.5f;
                p.strokeColor = _color;
                p.lineWidth = 1.8f;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(mx - r.width * 0.24f, my - r.height * 0.34f));
                p.LineTo(new Vector2(mx + r.width * 0.22f, my));
                p.LineTo(new Vector2(mx - r.width * 0.24f, my + r.height * 0.34f));
                p.Stroke();
            }
        }

        // =========================================================================
        // PAINTER2D: TELEMETRIA VIVA DO NÚCLEO QUÂNTICO ANU
        // =========================================================================
        private sealed class ReactorCoreTelemetryCanvas : VisualElement
        {
            private float _fuelTarget01 = 0.6f;
            private float _fuelDisplay01 = 0.6f;
            private float _thermalTarget01 = 0.6f;
            private float _thermalDisplay01 = 0.6f;
            private float _spinRateRad = 0.84f;
            private MotherShipDriveMode _mode = MotherShipDriveMode.Balanced;

            private float _angleOuter;
            private float _angleSparks;
            private float _pulseTime;
            private float _shockwave01 = 1f;
            private Color _shockwaveColor = new Color(0.28f, 0.94f, 1f, 1f);

            public ReactorCoreTelemetryCanvas()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnDraw;
            }

            public void SetTelemetry(MotherShipEngineTelemetry tel)
            {
                _fuelTarget01 = Mathf.Clamp01(tel.FuelRatio01);
                _thermalTarget01 = Mathf.Clamp01(tel.ThermalLoad01);
                _mode = tel.DriveMode;
                float degPerSec = _mode == MotherShipDriveMode.Overdrive
                    ? OverdriveInnerSpinDegPerSec
                    : (_mode == MotherShipDriveMode.Eco ? EcoInnerSpinDegPerSec : BalancedInnerSpinDegPerSec);
                _spinRateRad = degPerSec * Mathf.Deg2Rad;
                MarkDirtyRepaint();
            }

            public void TriggerShockwave(Color col)
            {
                _shockwaveColor = col;
                _shockwave01 = 0f;
                MarkDirtyRepaint();
            }

            public void Tick(float dt)
            {
                float k = 1f - Mathf.Exp(-8f * dt);
                _fuelDisplay01 = Mathf.Lerp(_fuelDisplay01, _fuelTarget01, k);
                _thermalDisplay01 = Mathf.Lerp(_thermalDisplay01, _thermalTarget01, k);
                _angleOuter = (_angleOuter - dt * _spinRateRad * 0.28f) % (Mathf.PI * 2f);
                _angleSparks = (_angleSparks + dt * _spinRateRad * 0.90f) % (Mathf.PI * 2f);
                _pulseTime += dt * (_mode == MotherShipDriveMode.Overdrive ? 4.2f : (_mode == MotherShipDriveMode.Eco ? 1.5f : 2.6f));
                if (_shockwave01 < 1f)
                    _shockwave01 = Mathf.Min(1f, _shockwave01 + dt * 1.9f);
                MarkDirtyRepaint();
            }

            private void OnDraw(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 10f || r.height <= 10f) return;

                var p = mgc.painter2D;
                Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.50f);
                float maxR = Mathf.Min(r.width, r.height) * 0.45f;

                Color primary = _mode == MotherShipDriveMode.Eco
                    ? new Color(0.17f, 0.88f, 0.72f, 1f)
                    : (_mode == MotherShipDriveMode.Overdrive
                        ? new Color(1.00f, 0.48f, 0.18f, 1f)
                        : new Color(0.36f, 0.62f, 1.00f, 1f));
                Color gold = new Color(0.98f, 0.86f, 0.52f, 1f);
                Color fuelCol = _fuelDisplay01 <= 0.25f
                    ? new Color(1.00f, 0.36f, 0.38f, 1f)
                    : new Color(0.26f, 0.92f, 1.00f, 1f);
                Color heatCol = _thermalDisplay01 >= 0.85f
                    ? new Color(1.00f, 0.34f, 0.36f, 1f)
                    : (_thermalDisplay01 >= 0.65f
                        ? new Color(1.00f, 0.68f, 0.24f, 1f)
                        : new Color(0.22f, 0.92f, 0.74f, 1f));

                float breath = 0.84f + 0.16f * Mathf.Sin(_pulseTime);

                // Contornos externos ultrafinos + 48 marcações delicadas
                DrawCircleStroke(p, c, maxR * 0.99f, 0.9f, new Color(primary.r, primary.g, primary.b, 0.20f));
                DrawCircleStroke(p, c, maxR * 0.91f, 0.7f, new Color(gold.r, gold.g, gold.b, 0.16f));

                for (int i = 0; i < 48; i++)
                {
                    float a = _angleOuter + i * (Mathf.PI * 2f / 48f);
                    bool major = (i % 12) == 0;
                    bool mid = (i % 4) == 0;
                    float r0 = maxR * (major ? 0.92f : (mid ? 0.95f : 0.97f));
                    float r1 = maxR * (major ? 1.015f : 0.995f);
                    p.lineWidth = major ? 1.3f : 0.85f;
                    p.strokeColor = major
                        ? new Color(gold.r, gold.g, gold.b, 0.62f)
                        : new Color(primary.r, primary.g, primary.b, mid ? 0.30f : 0.13f);
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0));
                    p.LineTo(c + new Vector2(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1));
                    p.Stroke();
                }

                // Arco Esquerdo (Combustível): trilha fina + brilho feathered em múltiplas passagens
                float arcR = maxR * 0.84f;
                DrawArc(p, c, arcR, 126f, 234f, 32, 3.6f, new Color(0.08f, 0.18f, 0.32f, 0.34f));
                DrawArc(p, c, arcR, 126f, 234f, 32, 1.0f, new Color(0.45f, 0.78f, 0.98f, 0.22f));
                if (_fuelDisplay01 > 0.005f)
                {
                    float fuelEnd = Mathf.Lerp(126f, 234f, _fuelDisplay01);
                    DrawFeatheredArc(p, c, arcR, 126f, fuelEnd, 32, fuelCol, breath);
                }

                // Arco Direito (Carga Térmica): trilha fina + brilho feathered em múltiplas passagens
                DrawArc(p, c, arcR, -54f, 54f, 32, 3.6f, new Color(0.18f, 0.12f, 0.24f, 0.34f));
                DrawArc(p, c, arcR, -54f, 54f, 32, 1.0f, new Color(0.92f, 0.74f, 0.56f, 0.20f));
                if (_thermalDisplay01 > 0.005f)
                {
                    float heatStart = 54f - 108f * _thermalDisplay01;
                    DrawFeatheredArc(p, c, arcR, heatStart, 54f, 32, heatCol, breath);
                }

                // 6 pequenas centelhas orbitais de energia luminosa
                for (int i = 0; i < 6; i++)
                {
                    float a = _angleSparks + i * (Mathf.PI / 3f);
                    float orbitR = maxR * (i % 2 == 0 ? 0.76f : 0.93f);
                    Vector2 mp = c + new Vector2(Mathf.Cos(a) * orbitR, Mathf.Sin(a) * orbitR);
                    Color mc = i % 2 == 0 ? primary : gold;
                    float twinkle = 0.72f + 0.28f * Mathf.Sin(_pulseTime * 1.4f + i * 1.1f);
                    DrawDisc(p, mp, i % 2 == 0 ? 5.2f : 4.2f, new Color(mc.r, mc.g, mc.b, 0.16f * twinkle));
                    DrawDisc(p, mp, i % 2 == 0 ? 2.1f : 1.7f, new Color(mc.r, mc.g, mc.b, 0.78f * twinkle));
                    DrawDisc(p, mp, 0.9f, new Color(1f, 1f, 1f, 0.92f * twinkle));
                }

                // Onda de choque energética dupla e suave ao interagir
                if (_shockwave01 < 1f)
                {
                    float ease = 1f - Mathf.Pow(1f - _shockwave01, 2.5f);
                    float waveR = Mathf.Lerp(maxR * 0.34f, maxR * 1.16f, ease);
                    float alpha = (1f - _shockwave01) * 0.78f;
                    DrawCircleStroke(p, c, waveR, Mathf.Lerp(7.5f, 2.2f, ease), new Color(_shockwaveColor.r, _shockwaveColor.g, _shockwaveColor.b, alpha * 0.25f));
                    DrawCircleStroke(p, c, waveR, Mathf.Lerp(2.4f, 0.8f, ease), new Color(_shockwaveColor.r, _shockwaveColor.g, _shockwaveColor.b, alpha));
                }
            }

            private static void DrawFeatheredArc(Painter2D p, Vector2 center, float radius, float startDeg, float endDeg, int segs, Color col, float pulse)
            {
                DrawArc(p, center, radius, startDeg, endDeg, segs, 10.5f, new Color(col.r, col.g, col.b, 0.11f * pulse));
                DrawArc(p, center, radius, startDeg, endDeg, segs, 5.6f, new Color(col.r, col.g, col.b, 0.24f * pulse));
                DrawArc(p, center, radius, startDeg, endDeg, segs, 2.6f, new Color(col.r, col.g, col.b, 0.90f));
                Color filament = Color.Lerp(col, Color.white, 0.72f);
                DrawArc(p, center, radius, startDeg, endDeg, segs, 1.15f, new Color(filament.r, filament.g, filament.b, 0.92f));
            }

            private static void DrawDisc(Painter2D p, Vector2 center, float radius, Color col)
            {
                p.fillColor = col;
                p.BeginPath();
                p.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.Fill();
            }

            private static void DrawCircleStroke(Painter2D p, Vector2 center, float radius, float width, Color col)
            {
                p.strokeColor = col;
                p.lineWidth = width;
                p.BeginPath();
                p.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.Stroke();
            }

            private static void DrawArc(Painter2D p, Vector2 center, float radius, float startDeg, float endDeg, int segs, float width, Color col)
            {
                p.strokeColor = col;
                p.lineWidth = width;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float rad = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                    Vector2 pt = center + new Vector2(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius);
                    if (i == 0) p.MoveTo(pt);
                    else p.LineTo(pt);
                }
                p.Stroke();
            }
        }

        // =========================================================================
        // PAINTER2D: BARRA DE PLASMA ANIMADA COM PILL DE ALTO CONTRASTE
        // =========================================================================
        private sealed class ReactorPlasmaGaugeBar : VisualElement
        {
            private readonly VisualElement _canvas;
            private readonly Label _centerLbl;
            private float _target01;
            private float _display01;
            private float _phase;
            private float _surge01 = 1f;
            private CosmicPlasmaBarTheme _theme = CosmicPlasmaBarTheme.CyanIon;

            public ReactorPlasmaGaugeBar(Texture2D bezelTex)
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("pd-rc-bar-shell");

                var chamber = new VisualElement { pickingMode = PickingMode.Ignore };
                chamber.AddToClassList("pd-rc-bar-chamber");
                Add(chamber);

                _canvas = new VisualElement { pickingMode = PickingMode.Ignore };
                _canvas.AddToClassList("pd-rc-bar-canvas");
                _canvas.generateVisualContent += OnDraw;
                chamber.Add(_canvas);

                var bezel = new VisualElement { pickingMode = PickingMode.Ignore };
                bezel.AddToClassList("pd-rc-bar-bezel");
                if (bezelTex != null)
                    bezel.style.backgroundImage = new StyleBackground(bezelTex);
                Add(bezel);

                var valPill = new VisualElement { pickingMode = PickingMode.Ignore };
                valPill.AddToClassList("pd-rc-bar-val-pill");
                _centerLbl = new Label("") { pickingMode = PickingMode.Ignore };
                _centerLbl.AddToClassList("pd-rc-bar-center-val");
                valPill.Add(_centerLbl);
                Add(valPill);
            }

            public void SetState(float fill01, CosmicPlasmaBarTheme theme, string centerText)
            {
                _target01 = Mathf.Clamp01(fill01);
                if (!Application.isPlaying)
                    _display01 = _target01;
                _theme = theme;
                _centerLbl.text = centerText ?? "";
                _canvas.MarkDirtyRepaint();
            }

            public void TriggerSurge()
            {
                _surge01 = 0f;
                _canvas.MarkDirtyRepaint();
            }

            public void Tick(float dt)
            {
                _display01 = Mathf.Lerp(_display01, _target01, 1f - Mathf.Exp(-10f * dt));
                if (Mathf.Abs(_display01 - _target01) < 0.001f) _display01 = _target01;
                _phase = (_phase + dt * 1.45f) % 100f;
                if (_surge01 < 1f) _surge01 = Mathf.Min(1f, _surge01 + dt * 2.2f);
                _canvas.MarkDirtyRepaint();
            }

            private void OnDraw(MeshGenerationContext mgc)
            {
                Rect r = _canvas.contentRect;
                if (r.width <= 4f || r.height <= 4f) return;
                var p = mgc.painter2D;
                float w = r.width, h = r.height;

                ResolveColors(_theme, out Color bg, out Color mid, out Color core, out Color tip);
                FillRect(p, 0f, 0f, w, h, bg);

                p.strokeColor = new Color(1f, 1f, 1f, 0.08f);
                p.lineWidth = 1f;
                for (int i = 1; i < 10; i++)
                {
                    float tx = w * (i * 0.1f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(tx, 1f));
                    p.LineTo(new Vector2(tx, h - 1f));
                    p.Stroke();
                }

                float fillW = Mathf.Clamp(w * _display01, 0f, w);
                if (fillW < 1.5f) return;

                FillRect(p, 0f, 0f, fillW, h, mid);
                FillRect(p, 0f, h * 0.22f, fillW, h * 0.56f, core);

                float spacing = 26f;
                float stripeW = 9f;
                float slant = h * 0.65f;
                float offset = (_phase * 48f) % spacing;
                p.fillColor = new Color(tip.r, tip.g, tip.b, 0.24f);
                for (float sx = -spacing - slant + offset; sx < fillW + slant; sx += spacing)
                {
                    float x0 = Mathf.Clamp(sx, 0f, fillW);
                    float x1 = Mathf.Clamp(sx + stripeW, 0f, fillW);
                    float x2 = Mathf.Clamp(sx + stripeW - slant, 0f, fillW);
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

                FillRect(p, 0f, 0f, fillW, h * 0.24f, new Color(1f, 1f, 1f, 0.18f));
                if (fillW > 5f && fillW < w - 1f)
                    FillRect(p, fillW - 3f, 0f, 3f, h, new Color(1f, 1f, 1f, 0.94f));

                if (_surge01 < 1f)
                    FillRect(p, 0f, 0f, fillW, h, new Color(0.86f, 0.99f, 1f, (1f - _surge01) * 0.48f));
            }

            private static void FillRect(Painter2D p, float x, float y, float w, float h, Color c)
            {
                p.fillColor = c;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y));
                p.LineTo(new Vector2(x + w, y));
                p.LineTo(new Vector2(x + w, y + h));
                p.LineTo(new Vector2(x, y + h));
                p.ClosePath();
                p.Fill();
            }

            private static void ResolveColors(CosmicPlasmaBarTheme theme, out Color bg, out Color mid, out Color core, out Color tip)
            {
                switch (theme)
                {
                    case CosmicPlasmaBarTheme.EmeraldOrbit:
                        bg = new Color(0.03f, 0.12f, 0.10f, 0.95f);
                        mid = new Color(0.10f, 0.74f, 0.54f, 0.95f);
                        core = new Color(0.42f, 0.98f, 0.80f, 0.84f);
                        tip = new Color(0.86f, 1.00f, 0.96f, 1f);
                        break;
                    case CosmicPlasmaBarTheme.SolarOverdrive:
                        bg = new Color(0.14f, 0.08f, 0.02f, 0.96f);
                        mid = new Color(0.94f, 0.52f, 0.12f, 0.95f);
                        core = new Color(1.00f, 0.82f, 0.34f, 0.84f);
                        tip = new Color(1.00f, 0.96f, 0.78f, 1f);
                        break;
                    case CosmicPlasmaBarTheme.CriticalCrimson:
                        bg = new Color(0.16f, 0.03f, 0.05f, 0.96f);
                        mid = new Color(0.92f, 0.18f, 0.24f, 0.95f);
                        core = new Color(1.00f, 0.50f, 0.38f, 0.84f);
                        tip = new Color(1.00f, 0.88f, 0.82f, 1f);
                        break;
                    default:
                        bg = new Color(0.03f, 0.09f, 0.18f, 0.96f);
                        mid = new Color(0.08f, 0.66f, 0.94f, 0.95f);
                        core = new Color(0.36f, 0.94f, 1.00f, 0.84f);
                        tip = new Color(0.88f, 0.99f, 1.00f, 1f);
                        break;
                }
            }
        }
    }
}
