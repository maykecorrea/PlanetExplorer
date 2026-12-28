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
    /// - Holoscópio vivo com orbe quântico giratório, anéis astrolábio duplos, estrela sagrada, arcos de combustível/calor e ondas de choque;
    /// - Aba 1 (Combustível): reservatório animado com contraste alto + 3 cards ilustrados de fonte + 3 cards ilustrados de injeção (+5/+10/MAX);
    /// - Aba 2 (Motor): 3 modos hero ilustrados (ECO / EQUILIBRADO / SOBRECARGA) com chips compactos + 3 conduítes de energia (12 pips);
    /// - Aba 3 (Subsistemas): galeria 2x2 de relíquias ANU (Warp, Tanque, Estabilizador, Escudo) com setas Painter2D Antes-&gt;Depois e custos por ícone.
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

        // Novas artes ANU exclusivas (Textures/UI/MotherShipReactor/)
        private const string ArtDir = "Textures/UI/MotherShipReactor/";
        private const string CoreOrbArtPath = ArtDir + "anu_reactor_core_orb";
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

        private readonly UIThemeAndPanelManager _uiTheme;
        private readonly Action _onClosed;
        private StyleSheet _sheet;
        private VisualElement _backdrop;
        private IVisualElementScheduledItem _animSchedule;
        private float _lastRealtimeTick;
        private float _orbAngleDeg;
        private float _orbBreathTime;

        // Estado vinculado da sessão (ou snapshot transitório no overload legado)
        private GameSession _session;
        private StarshipState _ship;
        private BaseUpgradeManager _upgrades;
        private InventorySystem _inventory;
        private ResourceMineSystem _resourceMine;
        private string _orbitPlanetName = "Terra Nova";
        private string _commanderName = "Comandante";
        private Texture2D _portraitTex;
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
        private Label _resOrganicVal;

        private VisualElement _holoGlowBack;
        private VisualElement _holoOrbImg;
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

        private Label _orbitCommanderLbl;
        private Label _orbitPlanetLbl;
        private Label _orbitWarpPill;
        private Label _orbitShieldPill;
        private Label _orbitStabPill;

        private Button _tabFuelBtn;
        private Button _tabEngineBtn;
        private Button _tabUpgradesBtn;

        private VisualElement _panelFuel;
        private VisualElement _panelEngine;
        private VisualElement _panelUpgrades;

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

        // Reparo da Nave-Mãe & Frota (P0)
        private VisualElement _hullRepairStrip;
        private Label _hullRepairSummaryLbl;
        private Button _hullRepairFlagshipBtn;
        private Button _hullRepairFleetBtn;

        // Rodapé
        private VisualElement _feedbackPill;
        private Label _feedbackLbl;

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

        public MotherShipQuantumAndCommsModal(UIThemeAndPanelManager uiTheme, Action onClosed = null)
        {
            _uiTheme = uiTheme;
            _onClosed = onClosed;
            _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
        }

        public void Close()
        {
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
            _holoOrbImg = null;
            _holoGlowBack = null;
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
            _orbitPlanetName = session?.ActivePlanet != null ? session.ActivePlanet.Name : "Órbita Segura";
            _commanderName = string.IsNullOrWhiteSpace(commanderName) ? "COMANDANTE" : commanderName;
            _portraitTex = portraitTex;
            _customTitle = null;
            _onToast = onToast;
            _onStateMutated = onStateMutated;

            MotherShipEngineControlSystem.EnsureConfig(_ship);
            _activeTab = ReactorConsoleTab.Fuel;
            _selectedSource = ChooseDefaultRefuelSource();

            BuildConsoleUi();
            RefreshAll();
            SetFeedback("ANU-OS · NÚCLEO QUÂNTICO ONLINE", isSuccess: false, isError: false);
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
            _orbitPlanetName = string.IsNullOrWhiteSpace(orbitPlanetName) ? "Órbita Segura" : orbitPlanetName;
            _commanderName = string.IsNullOrWhiteSpace(commanderName) ? "COMANDANTE" : commanderName;
            _portraitTex = portraitTex;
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
        }

        public void Tick(float dt)
        {
            if (!IsOpen) return;
            float safeDt = Mathf.Clamp(dt, 0f, 0.08f);
            _coreCanvas?.Tick(safeDt);
            _fuelPlasmaBar?.Tick(safeDt);

            if (_holoOrbImg != null)
            {
                float speed = 10f;
                if (_ship != null)
                {
                    var mode = MotherShipEngineControlSystem.EnsureConfig(_ship).DriveMode;
                    speed = mode == MotherShipDriveMode.Overdrive ? 26f : (mode == MotherShipDriveMode.Eco ? 6f : 12f);
                }
                _orbAngleDeg = (_orbAngleDeg + safeDt * speed) % 360f;
                _orbBreathTime += safeDt * (speed * 0.14f);
                float breath = 1f + 0.025f * Mathf.Sin(_orbBreathTime);
                _holoOrbImg.style.rotate = new Rotate(new Angle(_orbAngleDeg, AngleUnit.Degree));
                _holoOrbImg.style.scale = new Scale(new Vector2(breath, breath));
            }
        }

        public void SelectTab(ReactorConsoleTab tab)
        {
            _activeTab = tab;
            UpdateTabVisibility();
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
            bool ok = MotherShipEngineControlSystem.TryUpgradeSubsystem(
                _ship, _upgrades, _inventory, _resourceMine, subsystem, out var res);

            RefreshAll();
            string msg = TrCore(res.MessagePt);
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.84f, 0.30f, 1f));
                if (subsystem == ShipSubsystemType.FuelTank)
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
                    Close();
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

            safe.Add(BuildFooter());

            // Moldura esculpida ANU no topo (interior transparente, sem interceptar cliques)
            var shellFrame = new VisualElement { name = "reactor_console_shell_frame", pickingMode = PickingMode.Ignore };
            shellFrame.AddToClassList("pd-rc-shell-frame");
            SetBg(shellFrame, ShellFrameArtResourcePath);
            window.Add(shellFrame);

            backdrop.Add(window);
            _backdrop = backdrop;
            root.Add(backdrop);
            backdrop.BringToFront();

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
            strip.Add(BuildResourcePlaque("ReactorRes_Organic", CosmicTheme.IconOrganic, T("Matéria Orgânica", "Organic Matter"), null, null, out _resOrganicVal));
            right.Add(strip);

            var closeBtn = new Button(Close)
            {
                text = "",
                name = "mothership_modal_close_btn",
                tooltip = T("Fechar [ESC]", "Close [ESC]")
            };
            closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            closeBtn.AddToClassList("pd-rc-close-x-btn");
            var closeTex = Resources.Load<Texture2D>(CloseXArtPath) ?? Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/Icons/icon_pc_close");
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

            var holoCard = new VisualElement { name = "ReactorHoloTelemetryCard" };
            holoCard.AddToClassList("pd-rc-holo-card");

            _holoGlowBack = new VisualElement { pickingMode = PickingMode.Ignore };
            _holoGlowBack.AddToClassList("pd-rc-holo-glow-back");
            holoCard.Add(_holoGlowBack);

            _holoOrbImg = new VisualElement { name = "ReactorCoreOrbArt", pickingMode = PickingMode.Ignore };
            _holoOrbImg.AddToClassList("pd-rc-holo-orb-img");
            SetBg(_holoOrbImg, CoreOrbArtPath);
            holoCard.Add(_holoOrbImg);

            _coreCanvas = new ReactorCoreTelemetryCanvas { name = "ReactorCorePainter2D" };
            _coreCanvas.AddToClassList("pd-rc-holo-canvas");
            holoCard.Add(_coreCanvas);

            var cornerTl = new Label(T("NÚCLEO ANU", "ANU CORE")) { pickingMode = PickingMode.Ignore };
            cornerTl.AddToClassList("pd-rc-holo-chip");
            cornerTl.AddToClassList("pd-rc-holo-corner-tl");
            holoCard.Add(cornerTl);

            _holoCornerTemp = new Label("720 K") { name = "ReactorTempLabel", pickingMode = PickingMode.Ignore };
            _holoCornerTemp.AddToClassList("pd-rc-holo-chip");
            _holoCornerTemp.AddToClassList("pd-rc-holo-corner-tr");
            holoCard.Add(_holoCornerTemp);

            _holoCornerRange = new Label("22 ly") { pickingMode = PickingMode.Ignore };
            _holoCornerRange.AddToClassList("pd-rc-holo-chip");
            _holoCornerRange.AddToClassList("pd-rc-holo-corner-bl");
            holoCard.Add(_holoCornerRange);

            _holoCornerTank = new Label(T("NV. 1", "LV. 1")) { pickingMode = PickingMode.Ignore };
            _holoCornerTank.AddToClassList("pd-rc-holo-chip");
            _holoCornerTank.AddToClassList("pd-rc-holo-corner-br");
            holoCard.Add(_holoCornerTank);

            var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
            medallion.AddToClassList("pd-rc-holo-medallion");
            _holoModePill = new Label(T("EQUILIBRADO", "BALANCED")) { name = "ReactorHoloModePill", pickingMode = PickingMode.Ignore };
            _holoModePill.AddToClassList("pd-rc-holo-mode-pill");
            _holoFuelBig = new Label("12 / 20") { name = "ReactorHoloFuelLabel", pickingMode = PickingMode.Ignore };
            _holoFuelBig.AddToClassList("pd-rc-holo-fuel-big");
            _holoFuelSub = new Label("60%") { pickingMode = PickingMode.Ignore };
            _holoFuelSub.AddToClassList("pd-rc-holo-fuel-sub");
            medallion.Add(_holoModePill);
            medallion.Add(_holoFuelBig);
            medallion.Add(_holoFuelSub);
            holoCard.Add(medallion);
            col.Add(holoCard);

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

            // 4. Medallão de Comando & Órbita
            var orbitCard = new VisualElement();
            orbitCard.AddToClassList("pd-rc-orbit-card");
            if (_portraitTex != null)
            {
                var pFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                pFrame.AddToClassList("pd-rc-portrait-frame");
                var pImg = new Image { image = _portraitTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                pImg.AddToClassList("pd-rc-portrait-img");
                pFrame.Add(pImg);
                orbitCard.Add(pFrame);
            }
            var oInfo = new VisualElement();
            oInfo.AddToClassList("pd-rc-orbit-info");

            var oTop = new VisualElement();
            oTop.AddToClassList("pd-rc-orbit-top");
            _orbitCommanderLbl = new Label(_commanderName);
            _orbitCommanderLbl.AddToClassList("pd-rc-orbit-commander");
            _orbitPlanetLbl = new Label(_orbitPlanetName);
            _orbitPlanetLbl.AddToClassList("pd-rc-orbit-planet-pill");
            oTop.Add(_orbitCommanderLbl);
            oTop.Add(_orbitPlanetLbl);

            var badges = new VisualElement();
            badges.AddToClassList("pd-rc-orbit-badges");
            _orbitWarpPill = MakeTierPill("WARP T1");
            _orbitShieldPill = MakeTierPill("ESC T0");
            _orbitStabPill = MakeTierPill("ESTAB 1");
            badges.Add(_orbitWarpPill);
            badges.Add(_orbitShieldPill);
            badges.Add(_orbitStabPill);

            oInfo.Add(oTop);
            oInfo.Add(badges);
            orbitCard.Add(oInfo);
            col.Add(orbitCard);

            return col;
        }

        private static Label MakeTierPill(string text)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("pd-rc-mini-tier-pill");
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

            var srcSec = new VisualElement();
            srcSec.AddToClassList("pd-rc-section");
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

            var modeSec = new VisualElement();
            modeSec.AddToClassList("pd-rc-section");
            modeSec.Add(BuildSectionHeader(T("PERFIL DE PROPULSÃO ANU", "ANU PROPULSION PROFILE"), T("SINCRONIZADO EM VOO 3D", "SYNCED IN 3D FLIGHT")));

            var modesRow = new VisualElement();
            modesRow.AddToClassList("pd-rc-modes-row");
            _modeEco = BuildDriveModeCard(
                "DriveModeBtn_Eco", ModeEcoArtPath, T("ECO", "ECO"),
                new[] { (T("VEL ×0.85", "SPD ×0.85"), ""), (T("DOBRA -32%", "WARP -32%"), "good"), (T("REC +28%", "REC +28%"), "good"), (T("FRIO", "COOL"), "good") },
                last: false, () => ApplyDriveMode(MotherShipDriveMode.Eco));
            _modeBalanced = BuildDriveModeCard(
                "DriveModeBtn_Balanced", ModeBalancedArtPath, T("EQUILIBRADO", "BALANCED"),
                new[] { (T("VEL ×1.00", "SPD ×1.00"), ""), (T("DOBRA ×1.00", "WARP ×1.00"), ""), (T("HARMONIA", "HARMONY"), "good"), ("ANU", "") },
                last: false, () => ApplyDriveMode(MotherShipDriveMode.Balanced));
            _modeOverdrive = BuildDriveModeCard(
                "DriveModeBtn_Overdrive", ModeOverdriveArtPath, T("SOBRECARGA", "OVERDRIVE"),
                new[] { (T("VEL ×1.32", "SPD ×1.32"), "hot"), (T("DOBRA ×1.28", "WARP ×1.28"), "good"), (T("CONS +42%", "BURN +42%"), "hot"), (T("ALTO", "HIGH"), "hot") },
                last: true, () => ApplyDriveMode(MotherShipDriveMode.Overdrive));
            modesRow.Add(_modeEco.Root);
            modesRow.Add(_modeBalanced.Root);
            modesRow.Add(_modeOverdrive.Root);
            modeSec.Add(modesRow);
            panel.Add(modeSec);

            var calSec = new VisualElement();
            calSec.AddToClassList("pd-rc-section");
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

            calSec.Add(BuildChannelRow("Thrusters", ChanThrustIconPath, T("IMPULSO", "THRUST"), null, EnginePowerChannel.Thrusters, "pd-rc-pip--filled-thrust", out _chanThrusters));
            calSec.Add(BuildChannelRow("FuelEfficiency", ChanEffIconPath, T("EFICIÊNCIA", "EFFICIENCY"), "pd-rc-channel-row--eff", EnginePowerChannel.FuelEfficiency, "pd-rc-pip--filled-eff", out _chanEfficiency));
            calSec.Add(BuildChannelRow("ReactorCooling", ChanCoolIconPath, T("RESFRIAMENTO", "COOLING"), "pd-rc-channel-row--cool", EnginePowerChannel.ReactorCooling, "pd-rc-pip--filled-cool", out _chanCooling));

            _engineSpaceSyncLbl = new Label("") { name = "ReactorEngineSyncSummary" };
            _engineSpaceSyncLbl.AddToClassList("pd-rc-fuel-sub-chip");
            _engineSpaceSyncLbl.style.marginTop = 2;
            _engineSpaceSyncLbl.style.alignSelf = Align.FlexStart;
            calSec.Add(_engineSpaceSyncLbl);

            panel.Add(calSec);
            return panel;
        }

        private static ModeCardRefs BuildDriveModeCard(
            string name,
            string artPath,
            string title,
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
            bot.AddToClassList("pd-rc-mode-bot");
            var n = new Label(title) { pickingMode = PickingMode.Ignore };
            n.AddToClassList("pd-rc-mode-name");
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
            var grid = new VisualElement();
            grid.AddToClassList("pd-rc-upg-grid");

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
            var pBefore = new Label("");
            pBefore.AddToClassList("pd-rc-upg-stat-before");
            var arrow1 = new AnuChevronArrow(10f, 10f, new Color(0.98f, 0.82f, 0.34f, 1f));
            var pAfter = new Label("");
            pAfter.AddToClassList("pd-rc-upg-stat-after");
            r1.Add(pBefore);
            r1.Add(arrow1);
            r1.Add(pAfter);
            prevBox.Add(r1);

            var r2 = new VisualElement();
            r2.AddToClassList("pd-rc-upg-stat-row");
            var sBefore = new Label("");
            sBefore.AddToClassList("pd-rc-upg-stat-before");
            var arrow2 = new AnuChevronArrow(10f, 10f, new Color(0.98f, 0.82f, 0.34f, 1f));
            var sAfter = new Label("");
            sAfter.AddToClassList("pd-rc-upg-stat-after");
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

        private VisualElement BuildFooter()
        {
            var footer = new VisualElement();
            footer.AddToClassList("pd-rc-footer");

            _hullRepairStrip = new VisualElement { name = "ReactorHullRepairStrip" };
            _hullRepairStrip.style.flexDirection = FlexDirection.Row;
            _hullRepairStrip.style.alignItems = Align.Center;
            _hullRepairStrip.style.marginRight = 10;
            _hullRepairStrip.style.display = DisplayStyle.None;

            _hullRepairSummaryLbl = new Label("");
            _hullRepairSummaryLbl.style.fontSize = 10;
            _hullRepairSummaryLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hullRepairSummaryLbl.style.color = new Color(1.00f, 0.80f, 0.44f);
            _hullRepairSummaryLbl.style.marginRight = 6;
            _hullRepairStrip.Add(_hullRepairSummaryLbl);

            _hullRepairFlagshipBtn = new Button(ExecuteRepairFlagship) { name = "ReactorRepairFlagshipBtn" };
            _hullRepairFlagshipBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            _hullRepairFlagshipBtn.style.height = 24;
            _hullRepairFlagshipBtn.style.paddingLeft = 8; _hullRepairFlagshipBtn.style.paddingRight = 8;
            _hullRepairFlagshipBtn.style.marginRight = 4;
            _hullRepairFlagshipBtn.style.backgroundColor = new Color(0.58f, 0.30f, 0.08f, 0.96f);
            _hullRepairFlagshipBtn.style.color = Color.white;
            _hullRepairFlagshipBtn.style.fontSize = 9;
            _hullRepairFlagshipBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hullRepairStrip.Add(_hullRepairFlagshipBtn);

            _hullRepairFleetBtn = new Button(ExecuteRepairEntireFleet) { name = "ReactorRepairFleetBtn" };
            _hullRepairFleetBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            _hullRepairFleetBtn.style.height = 24;
            _hullRepairFleetBtn.style.paddingLeft = 8; _hullRepairFleetBtn.style.paddingRight = 8;
            _hullRepairFleetBtn.style.backgroundColor = new Color(0.12f, 0.46f, 0.34f, 0.96f);
            _hullRepairFleetBtn.style.color = Color.white;
            _hullRepairFleetBtn.style.fontSize = 9;
            _hullRepairFleetBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hullRepairStrip.Add(_hullRepairFleetBtn);
            footer.Add(_hullRepairStrip);

            _feedbackPill = new VisualElement { name = "ReactorFeedbackPill" };
            _feedbackPill.AddToClassList("pd-rc-feedback-pill");
            _feedbackLbl = new Label("ANU-OS · ONLINE") { name = "ReactorFeedbackLabel" };
            _feedbackLbl.AddToClassList("pd-rc-feedback-text");
            _feedbackPill.Add(_feedbackLbl);
            footer.Add(_feedbackPill);

            var hotkeys = new VisualElement();
            hotkeys.AddToClassList("pd-rc-hotkey-strip");
            hotkeys.Add(MakeHotkey(T("1 · COMB.", "1 · FUEL"), false));
            hotkeys.Add(MakeHotkey(T("2 · MOTOR", "2 · ENGINE"), false));
            hotkeys.Add(MakeHotkey(T("3 · UPGR.", "3 · UPGR."), false));
            hotkeys.Add(MakeHotkey(T("ESC · SAIR", "ESC · EXIT"), true));
            footer.Add(hotkeys);
            return footer;
        }

        private static Label MakeHotkey(string text, bool isEsc)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("pd-rc-hotkey-chip");
            if (isEsc) l.AddToClassList("pd-rc-hotkey-chip--esc");
            return l;
        }

        private static void SetBg(VisualElement el, string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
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
            int organic = MotherShipEngineControlSystem.GetAvailableResource(_inventory, _resourceMine, PlanetResourceType.OrganicMatter);

            if (_resGoldVal != null) _resGoldVal.text = $"{gold:N0}";
            if (_resCellsVal != null) _resCellsVal.text = $"{cells}";
            if (_resMetalsVal != null) _resMetalsVal.text = $"{metals}";
            if (_resMineralsVal != null) _resMineralsVal.text = $"{minerals}";
            if (_resOrganicVal != null) _resOrganicVal.text = $"{organic}";

            _coreCanvas?.SetTelemetry(tel);

            if (_holoGlowBack != null)
            {
                _holoGlowBack.EnableInClassList("pd-rc-holo-glow-back--eco", tel.DriveMode == MotherShipDriveMode.Eco);
                _holoGlowBack.EnableInClassList("pd-rc-holo-glow-back--overdrive", tel.DriveMode == MotherShipDriveMode.Overdrive);
            }
            if (_holoModePill != null)
            {
                _holoModePill.text = TrCore(MotherShipEngineControlSystem.GetDriveModeNamePt(tel.DriveMode));
                _holoModePill.EnableInClassList("pd-rc-holo-mode-pill--eco", tel.DriveMode == MotherShipDriveMode.Eco);
                _holoModePill.EnableInClassList("pd-rc-holo-mode-pill--overdrive", tel.DriveMode == MotherShipDriveMode.Overdrive);
            }
            if (_holoFuelBig != null) _holoFuelBig.text = $"{tel.Fuel} / {tel.MaxFuel}";
            if (_holoFuelSub != null) _holoFuelSub.text = $"{tel.FuelPercentInt}%";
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

            if (_orbitCommanderLbl != null) _orbitCommanderLbl.text = _commanderName;
            if (_orbitPlanetLbl != null) _orbitPlanetLbl.text = _orbitPlanetName.ToUpperInvariant();
            if (_orbitWarpPill != null) _orbitWarpPill.text = $"WARP T{tel.WarpTier}";
            if (_orbitShieldPill != null) _orbitShieldPill.text = $"{T("ESC", "SHD")} T{tel.ShieldTier}";
            if (_orbitStabPill != null) _orbitStabPill.text = $"{T("ESTAB", "STAB")} {tel.ReactorStabilizerLevel}";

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
                    : (tel.EquivalentSpaceProfile == SpacePropulsionProfile.Tactical ? T("TÁTICO / ECO", "TACTICAL / ECO") : T("CRUZEIRO", "CRUISE"));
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

            card.SecondaryBefore.text = TrCore(p.CurrentSecondaryStatPt);
            card.SecondaryAfter.text = p.IsMaxLevel ? "MAX" : TrCore(p.NextSecondaryStatPt);
            card.SecondaryArrow.style.opacity = p.IsMaxLevel ? 0.35f : 1f;

            card.DeltaLbl.text = TrCore(p.DeltaSummaryPt);

            card.CostRow.Clear();
            if (!p.IsMaxLevel)
            {
                AddCostChip(card.CostRow, CosmicTheme.IconSovereignCoin3D, $"{p.GoldCost:N0}", "SOB", p.HaveGold >= p.GoldCost);
                AddCostChip(card.CostRow, CosmicTheme.IconMetals, $"{p.MetalsCost}", T("Metais", "Metals"), p.HaveMetals >= p.MetalsCost);
                AddCostChip(card.CostRow, CosmicTheme.IconMinerals, $"{p.MineralsCost}", T("Minerais", "Minerals"), p.HaveMinerals >= p.MineralsCost);
                AddCostChip(card.CostRow, CosmicTheme.IconOrganic, $"{p.OrganicCost}", T("Matéria Orgânica", "Organic Matter"), p.HaveOrganic >= p.OrganicCost);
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
            if (_feedbackLbl != null) _feedbackLbl.text = message ?? "";
            if (_feedbackPill != null)
            {
                _feedbackPill.EnableInClassList("pd-rc-feedback-pill--ok", isSuccess);
                _feedbackPill.EnableInClassList("pd-rc-feedback-pill--err", isError);
            }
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
            private float _spinRate = 1.0f;
            private MotherShipDriveMode _mode = MotherShipDriveMode.Balanced;

            private float _angleOuter;
            private float _angleInner;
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
                _spinRate = Mathf.Clamp(tel.WarpSpeedMultiplier, 0.7f, 2.4f);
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
                _angleOuter = (_angleOuter + dt * 0.40f * _spinRate) % (Mathf.PI * 2f);
                _angleInner = (_angleInner - dt * 0.72f * _spinRate) % (Mathf.PI * 2f);
                _pulseTime += dt * (2.6f * _spinRate);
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
                    ? new Color(0.22f, 0.96f, 0.70f, 1f)
                    : (_mode == MotherShipDriveMode.Overdrive
                        ? new Color(1.00f, 0.58f, 0.20f, 1f)
                        : new Color(0.24f, 0.90f, 1.00f, 1f));
                Color gold = new Color(0.98f, 0.82f, 0.36f, 1f);
                Color fuelCol = _fuelDisplay01 <= 0.25f
                    ? new Color(1.00f, 0.36f, 0.34f, 1f)
                    : new Color(0.28f, 0.94f, 1.00f, 1f);
                Color heatCol = _thermalDisplay01 >= 0.85f
                    ? new Color(1.00f, 0.30f, 0.36f, 1f)
                    : (_thermalDisplay01 >= 0.65f
                        ? new Color(1.00f, 0.72f, 0.24f, 1f)
                        : new Color(0.30f, 0.94f, 0.72f, 1f));

                float breath = 0.86f + 0.14f * Mathf.Sin(_pulseTime);

                // Anéis astrolábio externos + 36 micro-marcações ANU
                DrawCircleStroke(p, c, maxR, 1.4f, new Color(gold.r, gold.g, gold.b, 0.36f));
                DrawCircleStroke(p, c, maxR * 0.91f, 1.0f, new Color(primary.r, primary.g, primary.b, 0.24f));

                p.lineWidth = 1.2f;
                for (int i = 0; i < 36; i++)
                {
                    float a = _angleOuter + i * (Mathf.PI * 2f / 36f);
                    bool major = (i % 9) == 0;
                    bool mid = (i % 3) == 0;
                    float r0 = maxR * (major ? 0.90f : (mid ? 0.94f : 0.965f));
                    float r1 = maxR * (major ? 1.03f : 1.005f);
                    p.strokeColor = major
                        ? new Color(gold.r, gold.g, gold.b, 0.88f)
                        : new Color(primary.r, primary.g, primary.b, mid ? 0.42f : 0.18f);
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0));
                    p.LineTo(c + new Vector2(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1));
                    p.Stroke();
                }

                // Arco Esquerdo: Combustível de Dobra
                float arcR = maxR * 0.82f;
                DrawArc(p, c, arcR, 124f, 236f, 28, 7.5f, new Color(0.06f, 0.16f, 0.28f, 0.78f));
                if (_fuelDisplay01 > 0.005f)
                {
                    float fuelEnd = Mathf.Lerp(124f, 236f, _fuelDisplay01);
                    DrawArc(p, c, arcR, 124f, fuelEnd, 28, 7.5f, fuelCol);
                    DrawArc(p, c, arcR, 124f, fuelEnd, 24, 2.2f, new Color(0.90f, 0.99f, 1f, 0.95f));
                }

                // Arco Direito: Carga Térmica
                DrawArc(p, c, arcR, -56f, 56f, 24, 6.5f, new Color(0.14f, 0.12f, 0.22f, 0.78f));
                if (_thermalDisplay01 > 0.005f)
                {
                    float heatStart = 56f - 112f * _thermalDisplay01;
                    DrawArc(p, c, arcR, heatStart, 56f, 24, 6.5f, heatCol);
                }

                // Hexágono quântico sagrado contra-rotativo + triângulo solar
                p.strokeColor = new Color(primary.r, primary.g, primary.b, 0.42f * breath);
                p.lineWidth = 1.25f;
                DrawPolygon(p, c, maxR * 0.70f, 6, _angleInner);

                p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.34f * breath);
                p.lineWidth = 1.0f;
                DrawPolygon(p, c, maxR * 0.64f, 3, -_angleOuter * 1.1f);

                // Satélites orbitais
                for (int i = 0; i < 6; i++)
                {
                    float a = _angleOuter * 1.85f + i * (Mathf.PI / 3f);
                    float orbitR = maxR * (i % 2 == 0 ? 0.72f : 0.95f);
                    Vector2 mp = c + new Vector2(Mathf.Cos(a) * orbitR, Mathf.Sin(a) * orbitR);
                    Color mc = i % 2 == 0 ? primary : gold;
                    DrawDisc(p, mp, i % 2 == 0 ? 3.1f : 2.3f, new Color(mc.r, mc.g, mc.b, 0.92f));
                }

                // Onda de choque energética ao interagir
                if (_shockwave01 < 1f)
                {
                    float ease = 1f - Mathf.Pow(1f - _shockwave01, 2.5f);
                    float waveR = Mathf.Lerp(maxR * 0.34f, maxR * 1.20f, ease);
                    float alpha = (1f - _shockwave01) * 0.90f;
                    DrawCircleStroke(p, c, waveR, Mathf.Lerp(5.5f, 1.2f, ease), new Color(_shockwaveColor.r, _shockwaveColor.g, _shockwaveColor.b, alpha));
                }
            }

            private static void DrawPolygon(Painter2D p, Vector2 c, float radius, int sides, float angleOffset)
            {
                p.BeginPath();
                for (int i = 0; i < sides; i++)
                {
                    float a = angleOffset + i * (Mathf.PI * 2f / sides);
                    Vector2 pt = c + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
                    if (i == 0) p.MoveTo(pt);
                    else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();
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
