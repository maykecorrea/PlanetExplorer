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
    /// Console AAA Completo do Núcleo Quântico &amp; Controle do Motor da Nave-Mãe (Sala de Máquinas · Deck 02).
    /// Substitui integralmente o antigo modal estático por um painel interativo UI Toolkit + USS + Painter2D:
    /// - Telemetria viva em Painter2D (anéis astrolábio rotativos, arcos de combustível e carga térmica, prisma do núcleo e ondas de choque);
    /// - Reabastecimento real do Combustível de Dobra usando Células de Dobra, Minerais ou Soberanos (+5, +10, Completar 100%);
    /// - Configuração do Motor &amp; Alocação de Energia (modos ECO / EQUILIBRADO / SOBRECARGA + calibração 12 pips de Impulso / Eficiência / Resfriamento);
    /// - Upgrades de Subsistemas (Motor Warp, Tanque de Combustível, Estabilizador do Reator e Escudo Planetário) com prévia ao vivo Antes -> Depois.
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

        private readonly UIThemeAndPanelManager _uiTheme;
        private readonly Action _onClosed;
        private StyleSheet _sheet;
        private VisualElement _backdrop;
        private IVisualElementScheduledItem _animSchedule;
        private float _lastRealtimeTick;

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

        // Referências da UI para atualização em tempo real sem reconstrução total
        private Label _resGoldVal;
        private Label _resCellsVal;
        private Label _resMetalsVal;
        private Label _resMineralsVal;
        private Label _resOrganicVal;

        private ReactorCoreTelemetryCanvas _coreCanvas;
        private Label _holoModePill;
        private Label _holoFuelBig;
        private Label _holoFuelSub;
        private Label _holoCornerTemp;
        private Label _holoCornerRange;
        private Label _holoCornerTank;

        private VisualElement _statusBanner;
        private Label _statusText;

        private Label _multCruiseVal;
        private Label _multCruiseSub;
        private Label _multWarpVal;
        private Label _multWarpSub;
        private Label _multBurnVal;
        private Label _multBurnSub;
        private Label _multRechargeVal;
        private Label _multRechargeSub;

        private Label _orbitCommanderLbl;
        private Label _orbitPlanetLbl;
        private Label _orbitSystemsLbl;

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

        // Rodapé
        private VisualElement _feedbackPill;
        private Label _feedbackLbl;

        private sealed class BatchCardRefs
        {
            public Button Root;
            public Label Title;
            public Label Gain;
            public Label Cost;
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
            public Label SecondaryBefore;
            public Label SecondaryAfter;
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
            SetFeedback(
                "ANU-OS · CONSOLE DO NÚCLEO QUÂNTICO ONLINE · GERENCIE COMBUSTÍVEL, MOTOR E SUBSISTEMAS",
                isSuccess: false, isError: false);
        }

        /// <summary>
        /// Sobrecarga retrocompatível (mantida para testes e chamadas diretas de snapshot) abrindo
        /// o novo Console AAA completo pré-preenchido com os parâmetros informados.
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

        public void ExecuteRefuel(FuelRefuelBatch batch)
        {
            if (_ship == null || _inventory == null) return;
            bool ok = MotherShipEngineControlSystem.TryRefuel(
                _ship, _inventory, _resourceMine, _selectedSource, batch, out var res);

            RefreshAll();
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.28f, 0.94f, 1.0f, 1f));
                _fuelPlasmaBar?.TriggerSurge();
                SetFeedback(res.MessagePt, isSuccess: true, isError: false);
                NotifySessionChanged(res.MessagePt);
            }
            else
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.34f, 0.42f, 1f));
                SetFeedback(res.MessagePt, isSuccess: false, isError: true);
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
            string msg = $"Perfil do Motor alterado para {MotherShipEngineControlSystem.GetDriveModeNamePt(mode)} ({MotherShipEngineControlSystem.GetDriveModeSummaryPt(mode)}).";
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
            string msg = $"Calibração recomendada aplicada para o modo {MotherShipEngineControlSystem.GetDriveModeNamePt(cfg.DriveMode)} ({cfg.ThrusterPips}-{cfg.EfficiencyPips}-{cfg.CoolingPips}).";
            SetFeedback(msg, isSuccess: true, isError: false);
            NotifySessionChanged(msg);
        }

        public void ResetCalibrationBalanced()
        {
            if (_ship == null) return;
            MotherShipEngineControlSystem.ResetAllocationBalanced(_ship);
            RefreshAll();
            _coreCanvas?.TriggerShockwave(new Color(0.36f, 0.90f, 1.0f, 1f));
            string msg = "Distribuição de energia reequilibrada para 4 · 4 · 4 (Orçamento 12/12).";
            SetFeedback(msg, isSuccess: true, isError: false);
            NotifySessionChanged(msg);
        }

        public void AdjustPowerChannel(EnginePowerChannel channel, int delta)
        {
            if (_ship == null) return;
            bool ok = MotherShipEngineControlSystem.TryAdjustAllocation(_ship, channel, delta, out string msg);
            RefreshAll();
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.42f, 0.90f, 1.0f, 1f));
                SetFeedback(msg, isSuccess: true, isError: false);
                NotifySessionChanged(msg);
            }
            else
            {
                SetFeedback(msg, isSuccess: false, isError: true);
            }
        }

        public void SetPowerChannelPips(EnginePowerChannel channel, int targetPips)
        {
            if (_ship == null) return;
            bool ok = MotherShipEngineControlSystem.TrySetChannelPips(_ship, channel, targetPips, out string msg);
            RefreshAll();
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(0.42f, 0.90f, 1.0f, 1f));
                SetFeedback(msg, isSuccess: true, isError: false);
                NotifySessionChanged(msg);
            }
            else
            {
                SetFeedback(msg, isSuccess: false, isError: false);
            }
        }

        public void ExecuteSubsystemUpgrade(ShipSubsystemType subsystem)
        {
            if (_ship == null || _inventory == null) return;
            bool ok = MotherShipEngineControlSystem.TryUpgradeSubsystem(
                _ship, _upgrades, _inventory, _resourceMine, subsystem, out var res);

            RefreshAll();
            if (ok)
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.84f, 0.30f, 1f));
                if (subsystem == ShipSubsystemType.FuelTank)
                    _fuelPlasmaBar?.TriggerSurge();
                SetFeedback(res.MessagePt, isSuccess: true, isError: false);
                NotifySessionChanged(res.MessagePt);
            }
            else
            {
                _coreCanvas?.TriggerShockwave(new Color(1.0f, 0.34f, 0.42f, 1f));
                SetFeedback(res.MessagePt, isSuccess: false, isError: true);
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
        // CONSTRUÇÃO DO CONSOLE AAA EM UI TOOLKIT + USS + PAINTER2D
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

            // Fundo arquitetônico da câmara do reator + véu obsidiana fosco
            var bgArt = new VisualElement { pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("pd-rc-bg-art");
            var bgTex = Resources.Load<Texture2D>(BackgroundArtResourcePath);
            if (bgTex != null)
                bgArt.style.backgroundImage = new StyleBackground(bgTex);
            window.Add(bgArt);

            var bgGlass = new VisualElement { pickingMode = PickingMode.Ignore };
            bgGlass.AddToClassList("pd-rc-bg-glass");
            window.Add(bgGlass);

            // Área segura interna (calibrada para nunca colidir com a moldura externa)
            var safe = new VisualElement { name = "reactor_console_safe_content" };
            safe.AddToClassList("pd-rc-safe-content");
            window.Add(safe);

            // 1. Cabeçalho + Faixa de Recursos
            safe.Add(BuildHeader());

            // 2. Workspace em 2 colunas
            var workspace = new VisualElement();
            workspace.AddToClassList("pd-rc-workspace");
            workspace.Add(BuildLeftTelemetryColumn());
            workspace.Add(BuildRightManagementColumn());
            safe.Add(workspace);

            // 3. Rodapé de feedback ao vivo
            safe.Add(BuildFooter());

            // Camada superior da moldura esculpida (alpha transparente no interior, picking ignore)
            var shellFrame = new VisualElement { name = "reactor_console_shell_frame", pickingMode = PickingMode.Ignore };
            shellFrame.AddToClassList("pd-rc-shell-frame");
            var shellTex = Resources.Load<Texture2D>(ShellFrameArtResourcePath);
            if (shellTex != null)
                shellFrame.style.backgroundImage = new StyleBackground(shellTex);
            window.Add(shellFrame);

            backdrop.Add(window);
            _backdrop = backdrop;
            root.Add(backdrop);
            backdrop.BringToFront();

            // Agenda animação fluida 60 FPS em PlayMode (em EditMode testes chamam Tick(dt) diretamente)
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
            emblemWrap.Add(CosmicUi.CosmicOurosIcon(44f, "ship_ouros_emblem"));
            left.Add(emblemWrap);

            var titleStack = new VisualElement();
            titleStack.AddToClassList("pd-rc-title-stack");
            var kicker = new Label("SALA DE MÁQUINAS · DECK 02 · ENGENHARIA QUÂNTICA");
            kicker.AddToClassList("pd-rc-kicker");
            var title = new Label(string.IsNullOrWhiteSpace(_customTitle)
                ? "NÚCLEO QUÂNTICO & CONTROLE DO MOTOR"
                : _customTitle);
            title.AddToClassList("pd-rc-title");
            titleStack.Add(kicker);
            titleStack.Add(title);
            left.Add(titleStack);
            header.Add(left);

            var right = new VisualElement();
            right.AddToClassList("pd-rc-header-right");

            var strip = new VisualElement();
            strip.AddToClassList("pd-rc-res-strip");

            strip.Add(BuildResourcePlaque("ReactorRes_Gold", CosmicTheme.IconSovereignCoin3D, "SOB", "pd-rc-res-plaque--gold", "pd-rc-res-val--gold", out _resGoldVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Cells", WarpCellIconResourcePath, "Células de Dobra", "pd-rc-res-plaque--warp", "pd-rc-res-val--warp", out _resCellsVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Metals", CosmicTheme.IconMetals, "Metais", null, null, out _resMetalsVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Minerals", CosmicTheme.IconMinerals, "Minerais", null, null, out _resMineralsVal));
            strip.Add(BuildResourcePlaque("ReactorRes_Organic", CosmicTheme.IconOrganic, "Matéria Orgânica", null, null, out _resOrganicVal));
            right.Add(strip);

            var closeBtn = new Button(Close) { text = "FECHAR [ESC]", name = "mothership_modal_close_btn" };
            closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            closeBtn.AddToClassList("pd-rc-close-btn");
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

            // 1. Holoscópio Vivo Painter2D do Reator
            var holoCard = new VisualElement { name = "ReactorHoloTelemetryCard" };
            holoCard.AddToClassList("pd-rc-holo-card");

            _coreCanvas = new ReactorCoreTelemetryCanvas { name = "ReactorCorePainter2D" };
            _coreCanvas.AddToClassList("pd-rc-holo-canvas");
            holoCard.Add(_coreCanvas);

            var cornerTl = new Label("NÚCLEO ANU · TELEMETRIA") { pickingMode = PickingMode.Ignore };
            cornerTl.AddToClassList("pd-rc-holo-corner-tl");
            holoCard.Add(cornerTl);

            _holoCornerTemp = new Label("720 K") { name = "ReactorTempLabel", pickingMode = PickingMode.Ignore };
            _holoCornerTemp.AddToClassList("pd-rc-holo-corner-tr");
            holoCard.Add(_holoCornerTemp);

            _holoCornerRange = new Label("ALCANCE 22 ly") { pickingMode = PickingMode.Ignore };
            _holoCornerRange.AddToClassList("pd-rc-holo-corner-bl");
            holoCard.Add(_holoCornerRange);

            _holoCornerTank = new Label("TANQUE NV.1") { pickingMode = PickingMode.Ignore };
            _holoCornerTank.AddToClassList("pd-rc-holo-corner-br");
            holoCard.Add(_holoCornerTank);

            var overlay = new VisualElement { pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("pd-rc-holo-overlay");
            _holoModePill = new Label("EQUILIBRADO") { name = "ReactorHoloModePill", pickingMode = PickingMode.Ignore };
            _holoModePill.AddToClassList("pd-rc-holo-mode-pill");
            _holoFuelBig = new Label("12 / 20") { name = "ReactorHoloFuelLabel", pickingMode = PickingMode.Ignore };
            _holoFuelBig.AddToClassList("pd-rc-holo-fuel-big");
            _holoFuelSub = new Label("60% COMBUSTÍVEL") { pickingMode = PickingMode.Ignore };
            _holoFuelSub.AddToClassList("pd-rc-holo-fuel-sub");
            overlay.Add(_holoModePill);
            overlay.Add(_holoFuelBig);
            overlay.Add(_holoFuelSub);
            holoCard.Add(overlay);
            col.Add(holoCard);

            // 2. Banner de Status Operacional
            _statusBanner = new VisualElement { name = "ReactorStatusBanner" };
            _statusBanner.AddToClassList("pd-rc-status-banner");
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("pd-rc-status-dot");
            _statusBanner.Add(dot);
            _statusText = new Label("ESTÁVEL") { name = "ReactorStatusText" };
            _statusText.AddToClassList("pd-rc-status-text");
            _statusBanner.Add(_statusText);
            col.Add(_statusBanner);

            // 3. Matriz 2x2 de Multiplicadores Computados
            var multGrid = new VisualElement();
            multGrid.AddToClassList("pd-rc-mult-grid");
            multGrid.Add(BuildMultCard("VELOC. CRUZEIRO", null, "ReactorMult_Cruise", out _multCruiseVal, out _multCruiseSub));
            multGrid.Add(BuildMultCard("VELOC. DOBRA", "pd-rc-mult-card--gold", "ReactorMult_Warp", out _multWarpVal, out _multWarpSub));
            multGrid.Add(BuildMultCard("CONSUMO DOBRA", "pd-rc-mult-card--violet", "ReactorMult_Burn", out _multBurnVal, out _multBurnSub));
            multGrid.Add(BuildMultCard("RECARGA REATOR", "pd-rc-mult-card--emerald", "ReactorMult_Recharge", out _multRechargeVal, out _multRechargeSub));
            col.Add(multGrid);

            // 4. Cartão de Comando & Órbita Atual
            var orbitCard = new VisualElement();
            orbitCard.AddToClassList("pd-rc-orbit-card");
            if (_portraitTex != null)
            {
                var pFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                pFrame.AddToClassList("pd-rc-portrait-frame");
                var pImg = new Image { image = _portraitTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                pImg.AddToClassList("pd-rc-portrait-img");
                pFrame.Add(pImg);
                orbitCard.Add(pFrame);
            }
            var oInfo = new VisualElement();
            oInfo.AddToClassList("pd-rc-orbit-info");
            _orbitCommanderLbl = new Label($"{_commanderName} · COMANDO DA NAVE-MÃE");
            _orbitCommanderLbl.AddToClassList("pd-rc-orbit-commander");
            _orbitPlanetLbl = new Label($"ÓRBITA ATUAL: {_orbitPlanetName}");
            _orbitPlanetLbl.AddToClassList("pd-rc-orbit-line");
            _orbitSystemsLbl = new Label("WARP TIER 1 · ESCUDO TIER 0");
            _orbitSystemsLbl.AddToClassList("pd-rc-orbit-line");
            _orbitSystemsLbl.AddToClassList("pd-rc-orbit-line--muted");
            oInfo.Add(_orbitCommanderLbl);
            oInfo.Add(_orbitPlanetLbl);
            oInfo.Add(_orbitSystemsLbl);
            orbitCard.Add(oInfo);
            col.Add(orbitCard);

            return col;
        }

        private static VisualElement BuildMultCard(string title, string modClass, string valName, out Label valLbl, out Label subLbl)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-rc-mult-card");
            if (!string.IsNullOrEmpty(modClass))
                card.AddToClassList(modClass);

            var k = new Label(title);
            k.AddToClassList("pd-rc-mult-k");
            valLbl = new Label("×1.00") { name = valName };
            valLbl.AddToClassList("pd-rc-mult-v");
            subLbl = new Label("");
            subLbl.AddToClassList("pd-rc-mult-sub");
            card.Add(k);
            card.Add(valLbl);
            card.Add(subLbl);
            return card;
        }

        private VisualElement BuildRightManagementColumn()
        {
            var col = new VisualElement();
            col.AddToClassList("pd-rc-right-col");

            // Abas de navegação
            var tabBar = new VisualElement();
            tabBar.AddToClassList("pd-rc-tab-bar");

            _tabFuelBtn = BuildTabButton("ReactorTab_Fuel", "COMBUSTÍVEL DE DOBRA", () => SelectTab(ReactorConsoleTab.Fuel), last: false);
            _tabEngineBtn = BuildTabButton("ReactorTab_Engine", "CONFIGURAÇÃO DO MOTOR", () => SelectTab(ReactorConsoleTab.EngineConfig), last: false);
            _tabUpgradesBtn = BuildTabButton("ReactorTab_Upgrades", "UPGRADES & ESCUDO", () => SelectTab(ReactorConsoleTab.Upgrades), last: true);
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

        private static Button BuildTabButton(string name, string text, Action onClick, bool last)
        {
            var btn = new Button(onClick) { text = text, name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-tab-btn");
            if (last) btn.AddToClassList("pd-rc-tab-btn--last");
            return btn;
        }

        // ---- TAB 1: COMBUSTÍVEL DE DOBRA ----
        private VisualElement BuildFuelManagementPanel()
        {
            var panel = new VisualElement { name = "ReactorPanel_Fuel" };

            // 1. Reservatório Animado de Plasma
            var gaugeSec = new VisualElement();
            gaugeSec.AddToClassList("pd-rc-section");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("pd-rc-fuel-hero-row");
            var leftHdr = new VisualElement();
            var secTitle = new Label("RESERVATÓRIO DE COMBUSTÍVEL DE DOBRA");
            secTitle.AddToClassList("pd-rc-section-title");
            _fuelHeroValueLbl = new Label("12 / 20 CÉLULAS (60%)") { name = "ReactorFuelGaugeValue" };
            _fuelHeroValueLbl.AddToClassList("pd-rc-fuel-hero-val");
            leftHdr.Add(secTitle);
            leftHdr.Add(_fuelHeroValueLbl);
            heroRow.Add(leftHdr);

            var expandBtn = new Button(() => SelectTab(ReactorConsoleTab.Upgrades))
            {
                text = "EXPANDIR TANQUE ->",
                name = "ReactorQuickExpandTankBtn"
            };
            expandBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            expandBtn.AddToClassList("pd-rc-mini-link-btn");
            heroRow.Add(expandBtn);
            gaugeSec.Add(heroRow);

            var bezelTex = Resources.Load<Texture2D>(FuelBarBezelResourcePath);
            _fuelPlasmaBar = new ReactorPlasmaGaugeBar(bezelTex) { name = "ReactorPlasmaFuelGauge" };
            gaugeSec.Add(_fuelPlasmaBar);

            var subStrip = new VisualElement();
            subStrip.AddToClassList("pd-rc-fuel-sub-strip");
            _fuelTankLvChip = new Label("TANQUE NV. 1 / 5");
            _fuelTankLvChip.AddToClassList("pd-rc-fuel-sub-chip");
            _fuelSpaceCapChip = new Label("RESERVA ESPAÇO 3D: 100 un.");
            _fuelSpaceCapChip.AddToClassList("pd-rc-fuel-sub-chip");
            _fuelBurnChip = new Label("CONSUMO ATUAL: ×1.00");
            _fuelBurnChip.AddToClassList("pd-rc-fuel-sub-chip");
            subStrip.Add(_fuelTankLvChip);
            subStrip.Add(_fuelSpaceCapChip);
            subStrip.Add(_fuelBurnChip);
            gaugeSec.Add(subStrip);
            panel.Add(gaugeSec);

            // 2. Fonte de Abastecimento (Células / Minerais / Soberanos)
            var srcSec = new VisualElement();
            srcSec.AddToClassList("pd-rc-section");
            var srcHdr = new VisualElement();
            srcHdr.AddToClassList("pd-rc-section-header");
            var srcTitle = new Label("1 · SELECIONE A FONTE DE REABASTECIMENTO");
            srcTitle.AddToClassList("pd-rc-section-title");
            var srcMeta = new Label("SÍNTESE DIRETA NO NÚCLEO");
            srcMeta.AddToClassList("pd-rc-section-meta");
            srcHdr.Add(srcTitle);
            srcHdr.Add(srcMeta);
            srcSec.Add(srcHdr);

            var srcRow = new VisualElement();
            srcRow.AddToClassList("pd-rc-source-row");
            _srcCellsCard = BuildSourceCard("RefuelSource_WarpCells", WarpCellIconResourcePath, "CÉLULAS DE DOBRA", "1 Célula = +5 Comb.", last: false,
                () => SelectRefuelSource(FuelRefuelSource.WarpCells), out _srcCellsStockLbl);
            _srcMineralsCard = BuildSourceCard("RefuelSource_Minerals", CosmicTheme.IconMinerals, "REFINO DE MINERAIS", "2 Minerais = +5 Comb.", last: false,
                () => SelectRefuelSource(FuelRefuelSource.Minerals), out _srcMineralsStockLbl);
            _srcSovereignsCard = BuildSourceCard("RefuelSource_Sovereigns", CosmicTheme.IconSovereignCoin3D, "SOBERANOS (SOB)", "18 SOB = +1 Comb.", last: true,
                () => SelectRefuelSource(FuelRefuelSource.Sovereigns), out _srcSovereignsStockLbl);
            srcRow.Add(_srcCellsCard);
            srcRow.Add(_srcMineralsCard);
            srcRow.Add(_srcSovereignsCard);
            srcSec.Add(srcRow);
            panel.Add(srcSec);

            // 3. Ações de Injeção (+5 / +10 / Completar 100%)
            var actSec = new VisualElement();
            actSec.AddToClassList("pd-rc-section");
            var actHdr = new VisualElement();
            actHdr.AddToClassList("pd-rc-section-header");
            var actTitle = new Label("2 · INJETAR COMBUSTÍVEL NO NÚCLEO");
            actTitle.AddToClassList("pd-rc-section-title");
            var actMeta = new Label("AÇÃO IMEDIATA · SEM DESPERDÍCIO");
            actMeta.AddToClassList("pd-rc-section-meta");
            actHdr.Add(actTitle);
            actHdr.Add(actMeta);
            actSec.Add(actHdr);

            var batchRow = new VisualElement();
            batchRow.AddToClassList("pd-rc-batch-row");
            _batchPlus5 = BuildBatchCard("RefuelBtn_Plus5", "+5 COMBUSTÍVEL", isFull: false, last: false, () => ExecuteRefuel(FuelRefuelBatch.Plus5));
            _batchPlus10 = BuildBatchCard("RefuelBtn_Plus10", "+10 COMBUSTÍVEL", isFull: false, last: false, () => ExecuteRefuel(FuelRefuelBatch.Plus10));
            _batchFull = BuildBatchCard("RefuelBtn_Full", "COMPLETAR 100%", isFull: true, last: true, () => ExecuteRefuel(FuelRefuelBatch.Full));
            batchRow.Add(_batchPlus5.Root);
            batchRow.Add(_batchPlus10.Root);
            batchRow.Add(_batchFull.Root);
            actSec.Add(batchRow);
            panel.Add(actSec);

            return panel;
        }

        private static Button BuildSourceCard(
            string name,
            string iconPath,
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

            var tex = Resources.Load<Texture2D>(iconPath) ?? CosmicTheme.LoadIcon(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-rc-source-icon");
                btn.Add(img);
            }

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("pd-rc-source-info");
            var t = new Label(title) { pickingMode = PickingMode.Ignore };
            t.AddToClassList("pd-rc-source-title");
            var r = new Label(rateText) { pickingMode = PickingMode.Ignore };
            r.AddToClassList("pd-rc-source-rate");
            stockLbl = new Label("Estoque: 0") { pickingMode = PickingMode.Ignore };
            stockLbl.AddToClassList("pd-rc-source-stock");
            info.Add(t);
            info.Add(r);
            info.Add(stockLbl);
            btn.Add(info);
            return btn;
        }

        private static BatchCardRefs BuildBatchCard(string name, string title, bool isFull, bool last, Action onClick)
        {
            var btn = new Button(onClick) { text = "", name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-batch-card");
            if (isFull) btn.AddToClassList("pd-rc-batch-card--full");
            if (last) btn.AddToClassList("pd-rc-batch-card--last");

            var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-rc-batch-title");
            var gainLbl = new Label("") { pickingMode = PickingMode.Ignore };
            gainLbl.AddToClassList("pd-rc-batch-gain");
            var costLbl = new Label("") { pickingMode = PickingMode.Ignore };
            costLbl.AddToClassList("pd-rc-batch-cost");

            btn.Add(titleLbl);
            btn.Add(gainLbl);
            btn.Add(costLbl);

            return new BatchCardRefs
            {
                Root = btn,
                Title = titleLbl,
                Gain = gainLbl,
                Cost = costLbl
            };
        }

        // ---- TAB 2: CONFIGURAÇÃO DO MOTOR & ALOCAÇÃO DE ENERGIA ----
        private VisualElement BuildEngineConfigPanel()
        {
            var panel = new VisualElement { name = "ReactorPanel_Engine" };

            // 1. Perfil de Propulsão (ECO / EQUILIBRADO / SOBRECARGA)
            var modeSec = new VisualElement();
            modeSec.AddToClassList("pd-rc-section");
            var modeHdr = new VisualElement();
            modeHdr.AddToClassList("pd-rc-section-header");
            var modeTitle = new Label("PERFIL DE PROPULSÃO DO MOTOR PRINCIPAL");
            modeTitle.AddToClassList("pd-rc-section-title");
            var modeMeta = new Label("MODO ATIVO SINCRONIZADO COM A NAVE");
            modeMeta.AddToClassList("pd-rc-section-meta");
            modeHdr.Add(modeTitle);
            modeHdr.Add(modeMeta);
            modeSec.Add(modeHdr);

            var modesRow = new VisualElement();
            modesRow.AddToClassList("pd-rc-modes-row");
            _modeEco = BuildDriveModeCard("DriveModeBtn_Eco", "ECO", "Cruzeiro ×0.85 · Consumo -32% · Recarga +28% · Núcleo frio.", last: false,
                () => ApplyDriveMode(MotherShipDriveMode.Eco));
            _modeBalanced = BuildDriveModeCard("DriveModeBtn_Balanced", "EQUILIBRADO", "Cruzeiro ×1.00 · Dobra ×1.00 · Estabilidade Imperial ANU.", last: false,
                () => ApplyDriveMode(MotherShipDriveMode.Balanced));
            _modeOverdrive = BuildDriveModeCard("DriveModeBtn_Overdrive", "SOBRECARGA", "Cruzeiro ×1.32 · Dobra ×1.28 · Consumo +42% · Alto calor.", last: true,
                () => ApplyDriveMode(MotherShipDriveMode.Overdrive));
            modesRow.Add(_modeEco.Root);
            modesRow.Add(_modeBalanced.Root);
            modesRow.Add(_modeOverdrive.Root);
            modeSec.Add(modesRow);
            panel.Add(modeSec);

            // 2. Calibração de Alocação de Energia (12 Pips)
            var calSec = new VisualElement();
            calSec.AddToClassList("pd-rc-section");
            var calHdr = new VisualElement();
            calHdr.AddToClassList("pd-rc-section-header");
            var calTitle = new Label("CALIBRAÇÃO DE ENERGIA DO REATOR (ORÇAMENTO 12 PIPS)");
            calTitle.AddToClassList("pd-rc-section-title");

            var calActions = new VisualElement();
            calActions.AddToClassList("pd-rc-cal-actions");
            var presetBtn = new Button(ApplyRecommendedModeCalibration) { text = "PRESET DO MODO", name = "ReactorPresetCalBtn" };
            presetBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            presetBtn.AddToClassList("pd-rc-cal-action-btn");
            var resetBtn = new Button(ResetCalibrationBalanced) { text = "EQUILIBRAR 4-4-4", name = "ReactorResetCalBtn" };
            resetBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            resetBtn.AddToClassList("pd-rc-cal-action-btn");
            calActions.Add(presetBtn);
            calActions.Add(resetBtn);
            calHdr.Add(calTitle);
            calHdr.Add(calActions);
            calSec.Add(calHdr);

            calSec.Add(BuildChannelRow(
                "Thrusters",
                "IMPULSO DOS PROPULSORES",
                EnginePowerChannel.Thrusters,
                "pd-rc-pip--filled-thrust",
                out _chanThrusters));
            calSec.Add(BuildChannelRow(
                "FuelEfficiency",
                "EFICIÊNCIA DE COMBUSTÍVEL",
                EnginePowerChannel.FuelEfficiency,
                "pd-rc-pip--filled-eff",
                out _chanEfficiency));
            calSec.Add(BuildChannelRow(
                "ReactorCooling",
                "RESFRIAMENTO DO REATOR",
                EnginePowerChannel.ReactorCooling,
                "pd-rc-pip--filled-cool",
                out _chanCooling));

            _engineSpaceSyncLbl = new Label("") { name = "ReactorEngineSyncSummary" };
            _engineSpaceSyncLbl.AddToClassList("pd-rc-fuel-sub-chip");
            _engineSpaceSyncLbl.style.marginTop = 4;
            calSec.Add(_engineSpaceSyncLbl);

            panel.Add(calSec);
            return panel;
        }

        private static ModeCardRefs BuildDriveModeCard(string name, string title, string desc, bool last, Action onClick)
        {
            var btn = new Button(onClick) { text = "", name = name };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-mode-card");
            if (last) btn.AddToClassList("pd-rc-mode-card--last");

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pd-rc-mode-top");
            var n = new Label(title) { pickingMode = PickingMode.Ignore };
            n.AddToClassList("pd-rc-mode-name");
            var tag = new Label("SELECIONAR") { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("pd-rc-mode-tag");
            top.Add(n);
            top.Add(tag);

            var d = new Label(desc) { pickingMode = PickingMode.Ignore };
            d.AddToClassList("pd-rc-mode-desc");

            btn.Add(top);
            btn.Add(d);
            return new ModeCardRefs { Root = btn, Tag = tag };
        }

        private VisualElement BuildChannelRow(
            string key,
            string label,
            EnginePowerChannel channel,
            string filledClass,
            out ChannelRowRefs refs)
        {
            var row = new VisualElement { name = $"ReactorChannel_{key}" };
            row.AddToClassList("pd-rc-channel-row");

            var top = new VisualElement();
            top.AddToClassList("pd-rc-channel-top");
            var nameLbl = new Label(label);
            nameLbl.AddToClassList("pd-rc-channel-name");
            var impactLbl = new Label("");
            impactLbl.AddToClassList("pd-rc-channel-impact");
            top.Add(nameLbl);
            top.Add(impactLbl);
            row.Add(top);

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

            row.Add(ctrl);

            refs = new ChannelRowRefs
            {
                Impact = impactLbl,
                Value = valLbl,
                Pips = pips,
                FilledClass = filledClass
            };
            return row;
        }

        // ---- TAB 3: UPGRADES DE SUBSISTEMAS & ESCUDO ----
        private VisualElement BuildSubsystemsUpgradePanel()
        {
            var panel = new VisualElement { name = "ReactorPanel_Upgrades" };
            var grid = new VisualElement();
            grid.AddToClassList("pd-rc-upg-grid");

            grid.Add(BuildUpgradeCard(ShipSubsystemType.WarpDrive, "WarpDrive", WarpDriveIconResourcePath, null, out _upgWarp));
            grid.Add(BuildUpgradeCard(ShipSubsystemType.FuelTank, "FuelTank", WarpCellIconResourcePath, "pd-rc-upg-card--tank", out _upgTank));
            grid.Add(BuildUpgradeCard(ShipSubsystemType.ReactorStabilizer, "ReactorStabilizer", StabilizerIconResourcePath, "pd-rc-upg-card--stab", out _upgStabilizer));
            grid.Add(BuildUpgradeCard(ShipSubsystemType.PlanetaryShield, "PlanetaryShield", ShieldIconResourcePath, "pd-rc-upg-card--shield", out _upgShield));

            panel.Add(grid);
            return panel;
        }

        private VisualElement BuildUpgradeCard(
            ShipSubsystemType subsystem,
            string key,
            string iconPath,
            string modClass,
            out UpgradeCardRefs refs)
        {
            var previewInit = MotherShipEngineControlSystem.GetSubsystemPreview(_ship, _upgrades, _inventory, _resourceMine, subsystem);

            var card = new VisualElement { name = $"ReactorUpgCard_{key}" };
            card.AddToClassList("pd-rc-upg-card");
            if (!string.IsNullOrEmpty(modClass))
                card.AddToClassList(modClass);

            var head = new VisualElement();
            head.AddToClassList("pd-rc-upg-head");
            var tex = Resources.Load<Texture2D>(iconPath) ?? CosmicTheme.LoadIcon(iconPath);
            if (tex != null)
            {
                var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                iconWrap.AddToClassList("pd-rc-upg-icon");
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                iconWrap.Add(img);
                head.Add(iconWrap);
            }

            var tCol = new VisualElement();
            tCol.AddToClassList("pd-rc-upg-title-col");
            var titleLbl = new Label(previewInit.TitlePt);
            titleLbl.AddToClassList("pd-rc-upg-title");
            var subLbl = new Label(previewInit.SubtitlePt);
            subLbl.AddToClassList("pd-rc-upg-sub");
            tCol.Add(titleLbl);
            tCol.Add(subLbl);
            head.Add(tCol);

            var lvPill = new Label("Nv. 1 / 5") { name = $"UpgradeLv_{key}" };
            lvPill.AddToClassList("pd-rc-upg-lv-pill");
            head.Add(lvPill);
            card.Add(head);

            var pipsRow = new VisualElement();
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
            card.Add(pipsRow);

            var prevBox = new VisualElement();
            prevBox.AddToClassList("pd-rc-upg-preview");

            var r1 = new VisualElement();
            r1.AddToClassList("pd-rc-upg-stat-row");
            var pBefore = new Label("");
            pBefore.AddToClassList("pd-rc-upg-stat-before");
            var arrow1 = new Label("->");
            arrow1.AddToClassList("pd-rc-upg-stat-arrow");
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
            var arrow2 = new Label("->");
            arrow2.AddToClassList("pd-rc-upg-stat-arrow");
            var sAfter = new Label("");
            sAfter.AddToClassList("pd-rc-upg-stat-after");
            r2.Add(sBefore);
            r2.Add(arrow2);
            r2.Add(sAfter);
            prevBox.Add(r2);

            var deltaLbl = new Label("");
            deltaLbl.AddToClassList("pd-rc-upg-delta");
            prevBox.Add(deltaLbl);
            card.Add(prevBox);

            var costRow = new VisualElement();
            costRow.AddToClassList("pd-rc-cost-row");
            card.Add(costRow);

            var btn = new Button(() => ExecuteSubsystemUpgrade(subsystem))
            {
                text = "EVOLUIR SUBSISTEMA",
                name = $"UpgradeBtn_{key}"
            };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("pd-rc-upg-btn");
            card.Add(btn);

            refs = new UpgradeCardRefs
            {
                LevelPill = lvPill,
                Pips = pips,
                PrimaryBefore = pBefore,
                PrimaryAfter = pAfter,
                SecondaryBefore = sBefore,
                SecondaryAfter = sAfter,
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

            _feedbackPill = new VisualElement { name = "ReactorFeedbackPill" };
            _feedbackPill.AddToClassList("pd-rc-feedback-pill");
            _feedbackLbl = new Label("ANU-OS · CONSOLE DO NÚCLEO QUÂNTICO PRONTO") { name = "ReactorFeedbackLabel" };
            _feedbackLbl.AddToClassList("pd-rc-feedback-text");
            _feedbackPill.Add(_feedbackLbl);
            footer.Add(_feedbackPill);

            var okBtn = new Button(Close) { text = "FECHAR [ESC]", name = "mothership_modal_confirm_btn" };
            okBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            okBtn.AddToClassList("pd-rc-confirm-btn");
            footer.Add(okBtn);
            return footer;
        }

        // =========================================================================
        // ATUALIZAÇÃO AO VIVO DE TODOS OS INDICADORES E CONTROLES
        // =========================================================================
        public void RefreshAll()
        {
            if (!IsOpen || _ship == null) return;
            var tel = MotherShipEngineControlSystem.ComputeTelemetry(_ship, _upgrades);

            // Header resources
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

            // Left column: Holoscope + Status + Multipliers + Orbit
            _coreCanvas?.SetTelemetry(tel);

            if (_holoModePill != null)
            {
                _holoModePill.text = $"MODO {MotherShipEngineControlSystem.GetDriveModeNamePt(tel.DriveMode)}";
                _holoModePill.EnableInClassList("pd-rc-holo-mode-pill--eco", tel.DriveMode == MotherShipDriveMode.Eco);
                _holoModePill.EnableInClassList("pd-rc-holo-mode-pill--overdrive", tel.DriveMode == MotherShipDriveMode.Overdrive);
            }
            if (_holoFuelBig != null) _holoFuelBig.text = $"{tel.Fuel} / {tel.MaxFuel}";
            if (_holoFuelSub != null) _holoFuelSub.text = $"{tel.FuelPercentInt}% COMBUSTÍVEL DE DOBRA";
            if (_holoCornerTemp != null) _holoCornerTemp.text = $"{tel.CoreTemperatureKelvin} K";
            if (_holoCornerRange != null) _holoCornerRange.text = $"ALCANCE {tel.MaxWarpDistanceLy:0} ly";
            if (_holoCornerTank != null) _holoCornerTank.text = $"TANQUE NV.{tel.FuelTankLevel}";

            if (_statusBanner != null && _statusText != null)
            {
                _statusText.text = MotherShipEngineControlSystem.GetOperationalStatusTextPt(tel.OperationalState);
                bool isWarn = tel.OperationalState == ReactorOperationalState.FuelDepleted
                    || tel.OperationalState == ReactorOperationalState.LowFuel
                    || tel.OperationalState == ReactorOperationalState.ThermalWarning;
                _statusBanner.EnableInClassList("pd-rc-status-banner--warn", isWarn);
                _statusBanner.EnableInClassList("pd-rc-status-banner--eco", !isWarn && tel.OperationalState == ReactorOperationalState.EcoOptimal);
                _statusBanner.EnableInClassList("pd-rc-status-banner--overdrive", !isWarn && tel.OperationalState == ReactorOperationalState.OverdriveActive);
            }

            if (_multCruiseVal != null)
            {
                _multCruiseVal.text = $"×{tel.CruiseSpeedMultiplier:0.00}";
                _multCruiseVal.EnableInClassList("pd-rc-mult-v--good", tel.CruiseSpeedMultiplier >= 1.12f);
                _multCruiseVal.EnableInClassList("pd-rc-mult-v--hot", tel.CruiseSpeedMultiplier < 0.92f);
            }
            if (_multCruiseSub != null) _multCruiseSub.text = $"Impulso {tel.ThrusterPips}/8 · Warp Nv.{tel.WarpDockLevel}";

            if (_multWarpVal != null)
            {
                _multWarpVal.text = $"×{tel.WarpSpeedMultiplier:0.00}";
                _multWarpVal.EnableInClassList("pd-rc-mult-v--good", tel.WarpSpeedMultiplier >= 1.15f);
            }
            if (_multWarpSub != null) _multWarpSub.text = $"Tier {tel.WarpTier} · Alcance {tel.MaxWarpDistanceLy:0} ly";

            if (_multBurnVal != null)
            {
                _multBurnVal.text = $"×{tel.FuelBurnRateMultiplier:0.00}";
                _multBurnVal.EnableInClassList("pd-rc-mult-v--good", tel.FuelBurnRateMultiplier <= 0.90f);
                _multBurnVal.EnableInClassList("pd-rc-mult-v--hot", tel.FuelBurnRateMultiplier >= 1.18f);
            }
            if (_multBurnSub != null) _multBurnSub.text = $"Eficiência {tel.EfficiencyPips}/8 · Estab. Nv.{tel.ReactorStabilizerLevel}";

            if (_multRechargeVal != null)
            {
                _multRechargeVal.text = $"×{tel.RechargeRateMultiplier:0.00}";
                _multRechargeVal.EnableInClassList("pd-rc-mult-v--good", tel.RechargeRateMultiplier >= 1.12f);
                _multRechargeVal.EnableInClassList("pd-rc-mult-v--hot", tel.RechargeRateMultiplier < 0.88f);
            }
            if (_multRechargeSub != null) _multRechargeSub.text = $"Resfriamento {tel.CoolingPips}/8 · {tel.CoreTemperatureKelvin} K";

            if (_orbitCommanderLbl != null) _orbitCommanderLbl.text = $"{_commanderName} · COMANDO DA NAVE-MÃE";
            if (_orbitPlanetLbl != null) _orbitPlanetLbl.text = $"ÓRBITA ATUAL: {_orbitPlanetName}";
            if (_orbitSystemsLbl != null)
                _orbitSystemsLbl.text = $"WARP TIER {tel.WarpTier} (Nv.{tel.WarpDockLevel}) · ESCUDO TIER {tel.ShieldTier} (Nv.{tel.PlanetaryShieldLevel}) · ESTAB. Nv.{tel.ReactorStabilizerLevel}";

            RefreshFuelTab(tel);
            RefreshEngineTab(tel);
            RefreshUpgradesTab();
            UpdateTabVisibility();
        }

        private void RefreshFuelTab(MotherShipEngineTelemetry tel)
        {
            if (_fuelHeroValueLbl != null)
                _fuelHeroValueLbl.text = $"{tel.Fuel} / {tel.MaxFuel} CÉLULAS ({tel.FuelPercentInt}%)";

            if (_fuelPlasmaBar != null)
            {
                var barTheme = tel.Fuel <= 0
                    ? CosmicPlasmaBarTheme.CriticalCrimson
                    : (tel.FuelRatio01 <= 0.25f
                        ? CosmicPlasmaBarTheme.SolarOverdrive
                        : (tel.DriveMode == MotherShipDriveMode.Eco
                            ? CosmicPlasmaBarTheme.EmeraldOrbit
                            : CosmicPlasmaBarTheme.CyanIon));
                _fuelPlasmaBar.SetState(tel.FuelRatio01, barTheme, $"{tel.FuelPercentInt}%  ·  {tel.Fuel} / {tel.MaxFuel} CÉLULAS");
            }

            if (_fuelTankLvChip != null) _fuelTankLvChip.text = $"TANQUE NV. {tel.FuelTankLevel} / {MotherShipEngineControlSystem.MaxFuelTankLevel}";
            if (_fuelSpaceCapChip != null) _fuelSpaceCapChip.text = $"AUTONOMIA ESPAÇO 3D: {tel.SpaceFlightMaxWarpFuel:0} un.";
            if (_fuelBurnChip != null) _fuelBurnChip.text = $"TAXA DE QUEIMA: ×{tel.FuelBurnRateMultiplier:0.00}";

            long cells = MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.WarpCells);
            long mins = MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.Minerals);
            long sob = MotherShipEngineControlSystem.GetAvailableRefuelResource(_inventory, _resourceMine, FuelRefuelSource.Sovereigns);

            if (_srcCellsStockLbl != null) _srcCellsStockLbl.text = $"Estoque: {cells} un.";
            if (_srcMineralsStockLbl != null) _srcMineralsStockLbl.text = $"Estoque: {mins} un.";
            if (_srcSovereignsStockLbl != null) _srcSovereignsStockLbl.text = $"Saldo: {sob:N0} SOB";

            _srcCellsCard?.EnableInClassList("pd-rc-source-card--selected", _selectedSource == FuelRefuelSource.WarpCells);
            _srcMineralsCard?.EnableInClassList("pd-rc-source-card--selected", _selectedSource == FuelRefuelSource.Minerals);
            _srcSovereignsCard?.EnableInClassList("pd-rc-source-card--selected", _selectedSource == FuelRefuelSource.Sovereigns);

            UpdateBatchCard(_batchPlus5, FuelRefuelBatch.Plus5);
            UpdateBatchCard(_batchPlus10, FuelRefuelBatch.Plus10);
            UpdateBatchCard(_batchFull, FuelRefuelBatch.Full);
        }

        private void UpdateBatchCard(BatchCardRefs card, FuelRefuelBatch batch)
        {
            if (card == null || card.Root == null) return;
            var q = MotherShipEngineControlSystem.QuoteRefuel(_ship, _inventory, _resourceMine, _selectedSource, batch);

            if (q.IsTankFull)
            {
                card.Gain.text = "TANQUE 100% CHEIO";
                card.Cost.text = "COMPLETO";
            }
            else
            {
                card.Gain.text = $"+{q.FuelGain} -> {q.ResultFuel}/{q.MaxFuel}";
                card.Cost.text = $"{q.CostAmount:N0} {q.CostUnitPt}";
            }

            card.Root.EnableInClassList("pd-rc-batch-card--disabled", !q.CanRefuel);
            card.Cost.EnableInClassList("pd-rc-batch-cost--blocked", !q.CanRefuel && !q.IsTankFull);
            card.Root.tooltip = q.CanRefuel ? $"Reabastecer +{q.FuelGain} combustível" : q.BlockedReasonPt;
        }

        private void RefreshEngineTab(MotherShipEngineTelemetry tel)
        {
            UpdateModeCard(_modeEco, tel.DriveMode == MotherShipDriveMode.Eco, "pd-rc-mode-card--active-eco");
            UpdateModeCard(_modeBalanced, tel.DriveMode == MotherShipDriveMode.Balanced, "pd-rc-mode-card--active-balanced");
            UpdateModeCard(_modeOverdrive, tel.DriveMode == MotherShipDriveMode.Overdrive, "pd-rc-mode-card--active-overdrive");

            UpdateChannelRow(_chanThrusters, tel.ThrusterPips, $"Cruzeiro ×{tel.CruiseSpeedMultiplier:0.00} · Dobra ×{tel.WarpSpeedMultiplier:0.00}");
            UpdateChannelRow(_chanEfficiency, tel.EfficiencyPips, $"Queima de Dobra ×{tel.FuelBurnRateMultiplier:0.00}");
            UpdateChannelRow(_chanCooling, tel.CoolingPips, $"Recarga ×{tel.RechargeRateMultiplier:0.00} · Núcleo {tel.CoreTemperatureKelvin} K");

            if (_engineSpaceSyncLbl != null)
            {
                string profName = tel.EquivalentSpaceProfile == SpacePropulsionProfile.Overdrive
                    ? "SOBRECARGA"
                    : (tel.EquivalentSpaceProfile == SpacePropulsionProfile.Tactical ? "TÁTICO / ECO" : "CRUZEIRO");
                _engineSpaceSyncLbl.text =
                    $"PERFIL DE VOO 3D: {profName} · CARGA TÉRMICA: {Mathf.RoundToInt(tel.ThermalLoad01 * 100f)}% ({tel.CoreTemperatureKelvin} K) · RESERVA 3D: {tel.SpaceFlightMaxWarpFuel:0} un.";
            }
        }

        private static void UpdateModeCard(ModeCardRefs card, bool active, string activeClass)
        {
            if (card == null || card.Root == null) return;
            card.Root.EnableInClassList(activeClass, active);
            if (card.Tag != null)
            {
                card.Tag.text = active ? "ATIVO" : "SELECIONAR";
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
            {
                row.Pips[i].EnableInClassList(row.FilledClass, i < pips);
            }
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

            card.LevelPill.text = $"Nv. {p.CurrentLevel} / {p.MaxLevel}";
            for (int i = 0; i < card.Pips.Length; i++)
                card.Pips[i].EnableInClassList("pd-rc-upg-pip--on", i < p.CurrentLevel);

            card.PrimaryBefore.text = p.CurrentPrimaryStatPt;
            card.PrimaryAfter.text = p.IsMaxLevel ? "MAX" : p.NextPrimaryStatPt;
            card.SecondaryBefore.text = p.CurrentSecondaryStatPt;
            card.SecondaryAfter.text = p.IsMaxLevel ? "MAX" : p.NextSecondaryStatPt;
            card.DeltaLbl.text = p.DeltaSummaryPt;

            card.CostRow.Clear();
            if (!p.IsMaxLevel)
            {
                AddCostChip(card.CostRow, CosmicTheme.IconSovereignCoin3D, $"{p.GoldCost:N0} SOB", p.HaveGold >= p.GoldCost);
                AddCostChip(card.CostRow, CosmicTheme.IconMetals, $"{p.MetalsCost} Met.", p.HaveMetals >= p.MetalsCost);
                AddCostChip(card.CostRow, CosmicTheme.IconMinerals, $"{p.MineralsCost} Min.", p.HaveMinerals >= p.MineralsCost);
                AddCostChip(card.CostRow, CosmicTheme.IconOrganic, $"{p.OrganicCost} Org.", p.HaveOrganic >= p.OrganicCost);
            }
            else
            {
                AddCostChip(card.CostRow, CosmicTheme.IconCosmicOurosEmblem, "ENGENHARIA COMPLETA", true);
            }

            if (p.IsMaxLevel)
            {
                card.ActionBtn.text = "NÍVEL MÁXIMO";
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--max", true);
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--disabled", false);
                card.ActionBtn.tooltip = p.BlockedReasonPt;
            }
            else
            {
                card.ActionBtn.text = p.CanAfford
                    ? $"EVOLUIR PARA NV. {p.CurrentLevel + 1}"
                    : $"RECURSOS INSUFICIENTES (NV. {p.CurrentLevel + 1})";
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--max", false);
                card.ActionBtn.EnableInClassList("pd-rc-upg-btn--disabled", !p.CanAfford);
                card.ActionBtn.tooltip = p.CanAfford ? p.DeltaSummaryPt : p.BlockedReasonPt;
            }
        }

        private static void AddCostChip(VisualElement host, string iconPath, string text, bool enough)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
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
        // PAINTER2D: TELEMETRIA VIVA DO NÚCLEO QUÂNTICO (ANÉIS, ARCOS, CRISTAL, PULSO)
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
                _angleOuter = (_angleOuter + dt * 0.42f * _spinRate) % (Mathf.PI * 2f);
                _angleInner = (_angleInner - dt * 0.78f * _spinRate) % (Mathf.PI * 2f);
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
                Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.52f);
                float maxR = Mathf.Min(r.width, r.height) * 0.44f;

                Color primary = _mode == MotherShipDriveMode.Eco
                    ? new Color(0.22f, 0.94f, 0.68f, 1f)
                    : (_mode == MotherShipDriveMode.Overdrive
                        ? new Color(1.00f, 0.58f, 0.20f, 1f)
                        : new Color(0.22f, 0.88f, 1.00f, 1f));
                Color gold = new Color(0.96f, 0.80f, 0.34f, 1f);
                Color fuelCol = _fuelDisplay01 <= 0.25f
                    ? new Color(1.00f, 0.36f, 0.34f, 1f)
                    : new Color(0.28f, 0.92f, 1.00f, 1f);
                Color heatCol = _thermalDisplay01 >= 0.85f
                    ? new Color(1.00f, 0.30f, 0.36f, 1f)
                    : (_thermalDisplay01 >= 0.65f
                        ? new Color(1.00f, 0.72f, 0.24f, 1f)
                        : new Color(0.32f, 0.92f, 0.72f, 1f));

                float breath = 0.86f + 0.14f * Mathf.Sin(_pulseTime);

                // 1) Halo suave de fundo do núcleo
                DrawDisc(p, c, maxR * 0.82f, new Color(primary.r, primary.g, primary.b, 0.06f * breath));
                DrawDisc(p, c, maxR * 0.52f, new Color(primary.r, primary.g, primary.b, 0.11f * breath));
                DrawDisc(p, c, maxR * 0.34f, new Color(0.02f, 0.05f, 0.12f, 0.84f));

                // 2) Anel astrolábio externo + 24 marcadores radiais
                DrawCircleStroke(p, c, maxR, 1.2f, new Color(gold.r, gold.g, gold.b, 0.24f));
                DrawCircleStroke(p, c, maxR * 0.86f, 1.0f, new Color(primary.r, primary.g, primary.b, 0.22f));

                p.lineWidth = 1.2f;
                for (int i = 0; i < 24; i++)
                {
                    float a = _angleOuter + i * (Mathf.PI * 2f / 24f);
                    bool major = (i % 6) == 0;
                    float r0 = maxR * (major ? 0.91f : 0.95f);
                    float r1 = maxR * 1.01f;
                    p.strokeColor = major
                        ? new Color(gold.r, gold.g, gold.b, 0.70f)
                        : new Color(primary.r, primary.g, primary.b, 0.28f);
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0));
                    p.LineTo(c + new Vector2(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1));
                    p.Stroke();
                }

                // 3) Arco Esquerdo: Combustível de Dobra (135° -> 315° sentido horário pela esquerda)
                float arcR = maxR * 0.78f;
                DrawArc(p, c, arcR, 125f, 235f, 28, 7.5f, new Color(0.08f, 0.18f, 0.30f, 0.75f));
                if (_fuelDisplay01 > 0.005f)
                {
                    float fuelEnd = Mathf.Lerp(125f, 235f, _fuelDisplay01);
                    DrawArc(p, c, arcR, 125f, fuelEnd, 28, 7.5f, fuelCol);
                    DrawArc(p, c, arcR, 125f, fuelEnd, 24, 2.5f, new Color(0.88f, 0.98f, 1f, 0.92f));
                }

                // 4) Arco Direito: Carga Térmica do Reator (55° -> -55° pela direita)
                DrawArc(p, c, arcR, -55f, 55f, 24, 6.0f, new Color(0.14f, 0.14f, 0.24f, 0.72f));
                if (_thermalDisplay01 > 0.005f)
                {
                    float heatStart = 55f - 110f * _thermalDisplay01;
                    DrawArc(p, c, arcR, heatStart, 55f, 24, 6.0f, heatCol);
                }

                // 5) Hexágono quântico interno contra-rotativo
                p.strokeColor = new Color(primary.r, primary.g, primary.b, 0.44f * breath);
                p.lineWidth = 1.4f;
                p.BeginPath();
                float hexR = maxR * 0.62f;
                for (int i = 0; i < 6; i++)
                {
                    float a = _angleInner + i * (Mathf.PI / 3f);
                    Vector2 pt = c + new Vector2(Mathf.Cos(a) * hexR, Mathf.Sin(a) * hexR);
                    if (i == 0) p.MoveTo(pt);
                    else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();

                // 6) Partículas orbitais luminosas
                for (int i = 0; i < 6; i++)
                {
                    float a = _angleOuter * 1.8f + i * (Mathf.PI / 3f);
                    float orbitR = maxR * (i % 2 == 0 ? 0.67f : 0.91f);
                    Vector2 mp = c + new Vector2(Mathf.Cos(a) * orbitR, Mathf.Sin(a) * orbitR);
                    Color mc = i % 2 == 0 ? primary : gold;
                    DrawDisc(p, mp, i % 2 == 0 ? 3.2f : 2.3f, new Color(mc.r, mc.g, mc.b, 0.88f));
                }

                // 7) Onda de choque luminosa ao reabastecer / configurar / evoluir
                if (_shockwave01 < 1f)
                {
                    float ease = 1f - Mathf.Pow(1f - _shockwave01, 2.5f);
                    float waveR = Mathf.Lerp(maxR * 0.30f, maxR * 1.18f, ease);
                    float alpha = (1f - _shockwave01) * 0.85f;
                    DrawCircleStroke(p, c, waveR, Mathf.Lerp(5f, 1.2f, ease), new Color(_shockwaveColor.r, _shockwaveColor.g, _shockwaveColor.b, alpha));
                }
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
        // PAINTER2D: BARRA DE PLASMA ANIMADA DO RESERVATÓRIO DE COMBUSTÍVEL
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

                _centerLbl = new Label("") { pickingMode = PickingMode.Ignore };
                _centerLbl.AddToClassList("pd-rc-bar-center-val");
                Add(_centerLbl);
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

                // Faixas diagonais de plasma correndo
                float spacing = 24f;
                float stripeW = 8f;
                float slant = h * 0.65f;
                float offset = (_phase * 46f) % spacing;
                p.fillColor = new Color(tip.r, tip.g, tip.b, 0.26f);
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

                // Reflexo vítreo superior + ponta incandescente
                FillRect(p, 0f, 0f, fillW, h * 0.26f, new Color(1f, 1f, 1f, 0.20f));
                if (fillW > 5f && fillW < w - 1f)
                    FillRect(p, fillW - 3f, 0f, 3f, h, new Color(1f, 1f, 1f, 0.92f));

                // Clarão de injeção de plasma ao reabastecer
                if (_surge01 < 1f)
                    FillRect(p, 0f, 0f, fillW, h, new Color(0.86f, 0.99f, 1f, (1f - _surge01) * 0.45f));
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
