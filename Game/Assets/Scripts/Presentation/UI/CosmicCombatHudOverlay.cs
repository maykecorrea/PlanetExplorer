using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Tático Cósmico Neon do Combate Orbital (`GameModeState.OrbitalCombat`):
    /// - Pré-Batalha (Ponte do Marechal Valerius Korr): Radar inimigo, Formações (Lança/Muralha/Flanco),
    ///   Reparo real da Nave-Mãe & Frota (com custo Metais + SOB e feedback inline/toast),
    ///   HP sobrevivente & Veterania (com PERMADEATH explícito) e botão INICIAR COMBATE CÓSMICO.
    /// - Batalha Ativa: Visão do Marechal (Espaço = 0.25x), Energia Quântica, 3 Posturas (Q/W/E),
    ///   4 Skills da Nave-Mãe (1–4), Retirada Tática (3s), Telegrafia 3.5s do Diretor de Órbita,
    ///   Partes Destrutíveis do Boss e Apagão Iônico ocultando sensores inimigos.
    /// - REGRA EXPLÍCITA DO DIRETOR: SEM botão de "Resolver Rápido / Skip"!
    /// </summary>
    public sealed class CosmicCombatHudOverlay : MonoBehaviour
    {
        private const string BgMarshalBridgePath = "Textures/UI/SpaceCombat/bg_orbital_marshal_bridge";
        private const string FrameOrbitalModalPath = "Textures/UI/SpaceCombat/frame_orbital_combat_modal";
        private const string IconSpaceRepairPath = "Textures/UI/SpaceCombat/Icons/icon_space_repair";
        private const string IconPcRepairFallbackPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_repair";
        private const string IconResMetalsPath = "Textures/UI/Items/res_metals";
        private const string IconFormSpearPath = "Textures/UI/SpaceCombat/Icons/icon_orbit_form_spearhead";
        private const string IconFormPhalanxPath = "Textures/UI/SpaceCombat/Icons/icon_orbit_form_phalanx";
        private const string IconFormFlankPath = "Textures/UI/SpaceCombat/Icons/icon_orbit_form_flank";
        private const string IconPostureAdvancePath = "Textures/UI/SpaceCombat/Icons/icon_orbit_posture_advance";
        private const string IconPostureProtectPath = "Textures/UI/SpaceCombat/Icons/icon_orbit_posture_protect";
        private const string IconPostureInterceptPath = "Textures/UI/SpaceCombat/Icons/icon_orbit_posture_intercept";
        private const string IconTargetLockPath = "Textures/UI/SpaceCombat/Icons/icon_space_target_lock";
        private const string IconRadarScanPath = "Textures/UI/SpaceCombat/Icons/icon_space_radar_scan";
        private const string IconCheckPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_check";
        private const string IconWarningPath = "Textures/UI/Icons/icon_ui_warning_overload";

        private const string PortraitEnemyFighterPath = "Textures/UI/Ships/Enemies/enemy_space_fighter";
        private const string PortraitEnemyHeavyPath = "Textures/UI/Ships/Enemies/enemy_space_heavy";
        private const string PortraitEnemySniperPath = "Textures/UI/Ships/Enemies/enemy_space_sniper";
        private const string PortraitEnemyVoidPath = "Textures/UI/Ships/Enemies/enemy_void_interceptor";
        private const string PortraitEnemyCruiserPath = "Textures/UI/Ships/Enemies/enemy_archon_cruiser";
        private const string PortraitEnemyBossPath = "Textures/UI/Ships/Enemies/enemy_leviathan_dreadnought";

        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _container;

        // Visão 1: Briefing do Marechal
        private VisualElement _briefingPanel;
        private Label _briefingHeader;
        private Label _briefingValeriusPassive;
        private Label _briefingEnemyRadar;
        private Label _permadeathWarnLabel;
        private Label _briefingRepairFeedback;
        private Button _formSpearBtn;
        private Button _formPhalanxBtn;
        private Button _formFlankBtn;
        private ScrollView _briefingFleetList;
        private Button _repairFlagshipBtn;
        private Button _repairFleetBtn;
        private Button _startBattleBtn;

        // Visão 2: Combate Ativo
        private VisualElement _combatRoot;
        private VisualElement _slowMoBorderTint;
        private Label _flagshipHpLabel;
        private Label _quantumEnergyLabel;
        private VisualElement _quantumFill;
        private Button _slowMoBtn;
        private Button _retreatBtn;

        private VisualElement _eventBanner;
        private Label _eventBannerTitle;
        private Label _eventBannerText;
        private VisualElement _eventProgressFill;

        private readonly Button[] _postureBtns = new Button[3];
        private readonly Button[] _skillBtns = new Button[4];

        private VisualElement _targetPanel;
        private Label _targetPanelTitle;
        private Label _blackoutWarningLabel;
        private VisualElement _bossPartsRow;
        private Button _bossShieldPartBtn;
        private Button _bossTurretPartBtn;
        private Button _bossCorePartBtn;
        private ScrollView _enemyTargetList;

        // Visão 3: Resultado Final
        private VisualElement _resultPanel;
        private Label _resultTitle;
        private Label _resultBody;
        private Label _resultRepairFeedback;
        private Button _resultRepairFlagshipBtn;
        private Button _resultRepairFleetBtn;
        private Button _resultConfirmBtn;

        private GameSession _session;
        private Action<string> _onToast;
        private Action _onConfirmEnd;
        private bool _isBuilt;
        private bool _isVisible;
        private string _lastBriefingSig;
        private string _lastTargetSig;
        private GameLanguage _lastBuiltLang = (GameLanguage)(-1);
        private string _repairFeedbackText = "";
        private bool _repairFeedbackError;

        private static GameLanguage ActiveLang => GameSettingsManager.CurrentLanguage;
        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en, ActiveLang);
        private static string TrCore(string text) => LocalizationCatalog.TranslateText(text ?? "", ActiveLang);

        private static Texture2D LoadTex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (TexCache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            TexCache[path] = tex;
            return tex;
        }

        private static string ResolveRepairIconPath()
            => LoadTex(IconSpaceRepairPath) != null ? IconSpaceRepairPath : IconPcRepairFallbackPath;

        private static string ResolveEnemyPortraitPath(OrbitalCombatShipActor actor)
        {
            if (actor == null) return PortraitEnemyFighterPath;
            if (actor.IsOrbitalBoss) return PortraitEnemyBossPath;
            if (actor.IsQuantumSiphon) return PortraitEnemyCruiserPath;
            if (actor.Role == CombatShipRole.InfantryFighter)
                return LoadTex(PortraitEnemyVoidPath) != null ? PortraitEnemyVoidPath : PortraitEnemyFighterPath;
            if (actor.Role == CombatShipRole.TankBomber) return PortraitEnemyHeavyPath;
            return PortraitEnemySniperPath;
        }

        public void Initialize(GameSession session, Action<string> onToast, Action onConfirmEnd, bool deferBuild = false)
        {
            _session = session;
            _onToast = onToast;
            _onConfirmEnd = onConfirmEnd;
            if (deferBuild)
            {
                _isVisible = false;
                return;
            }
            EnsureBuilt();
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            if (!visible && !_isBuilt) return;
            if (visible) EnsureBuilt();
            if (_container != null)
                _container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible)
            {
                _lastBriefingSig = null;
                _lastTargetSig = null;
                _repairFeedbackText = "";
                RefreshNow();
            }
        }

        public void RefreshNow()
        {
            if (!_isBuilt || !_isVisible || _session == null) return;
            var battle = _session.ActiveOrbitalBattle;
            if (battle == null)
            {
                _briefingPanel.style.display = DisplayStyle.None;
                _combatRoot.style.display = DisplayStyle.None;
                _resultPanel.style.display = DisplayStyle.None;
                return;
            }

            if (_lastBuiltLang != ActiveLang)
            {
                _lastBuiltLang = ActiveLang;
                _lastBriefingSig = null;
                _lastTargetSig = null;
                RefreshStaticLabels();
            }

            bool isBriefing = battle.Phase == OrbitalBattlePhase.MarshalBriefing;
            bool isLive = battle.Phase == OrbitalBattlePhase.Simulating3D;
            bool isFinished = battle.Phase == OrbitalBattlePhase.Finished;

            _briefingPanel.style.display = isBriefing ? DisplayStyle.Flex : DisplayStyle.None;
            _combatRoot.style.display = isLive ? DisplayStyle.Flex : DisplayStyle.None;
            _resultPanel.style.display = isFinished ? DisplayStyle.Flex : DisplayStyle.None;

            if (isBriefing) RefreshBriefing(battle);
            else if (isLive) RefreshLiveCombat(battle);
            else if (isFinished) RefreshResult(battle);
        }

        private void Update()
        {
            if (_isBuilt && _isVisible)
                RefreshNow();
        }

        private void RefreshStaticLabels()
        {
            if (_permadeathWarnLabel != null)
                _permadeathWarnLabel.text = T(
                    "ATENÇÃO (PERMADEATH): Nave destruída é perdida para sempre. Naves sobreviventes mantêm exatamente o HP restante e ganham Veterania!",
                    "WARNING (PERMADEATH): Destroyed ships are lost permanently. Surviving ships keep exact remaining HP and gain Veterancy!");
            if (_targetPanelTitle != null)
                _targetPanelTitle.text = T("ALVOS INIMIGOS (FOCO DE ALVO)", "ENEMY TARGETS (FOCUS FIRE)");
            if (_blackoutWarningLabel != null)
                _blackoutWarningLabel.text = T(
                    "APAGÃO IÔNICO DE TELEMETRIA!\nSensores inimigos fora do ar.\nLeia faíscas de dano no casco e brilho de carga nos canhões 3D!",
                    "IONIC TELEMETRY BLACKOUT!\nEnemy sensors offline.\nRead hull damage sparks and cannon charge glow in 3D!");
            if (_startBattleBtn != null)
                CosmicUi.SetButtonIconAndText(_startBattleBtn, "Textures/UI/Icons/icon_ui_launch_ship",
                    T("INICIAR COMBATE CÓSMICO", "START COSMIC COMBAT"), 18f, 8f);
            if (_formSpearBtn != null)
                CosmicUi.SetButtonIconAndText(_formSpearBtn, IconFormSpearPath,
                    T("LANÇA (+15% ATK)", "SPEARHEAD (+15% ATK)"), 18f, 6f);
            if (_formPhalanxBtn != null)
                CosmicUi.SetButtonIconAndText(_formPhalanxBtn, IconFormPhalanxPath,
                    T("MURALHA (+20% DEF/ESC.)", "PHALANX (+20% DEF/SHD)"), 18f, 6f);
            if (_formFlankBtn != null)
                CosmicUi.SetButtonIconAndText(_formFlankBtn, IconFormFlankPath,
                    T("FLANCO (QUEBRA RETAGUARDA)", "FLANK (BREAKS REAR)"), 18f, 6f);
        }

        private void ExecuteRepairFlagship()
        {
            if (_session == null) return;
            var res = _session.RepairFlagshipStructuralDamage();
            _repairFeedbackText = TrCore(res.Message);
            _repairFeedbackError = !res.Ok;
            _onToast?.Invoke(_repairFeedbackText);
            _lastBriefingSig = null;
            RefreshNow();
        }

        private void ExecuteRepairEntireFleet()
        {
            if (_session == null) return;
            var res = _session.RepairEntireFleetInHangar();
            _repairFeedbackText = TrCore(res.Message);
            _repairFeedbackError = !res.Ok;
            _onToast?.Invoke(_repairFeedbackText);
            _lastBriefingSig = null;
            RefreshNow();
        }

        private void ExecuteRepairShip(string shipId)
        {
            if (_session == null) return;
            var res = _session.RepairHangarCombatShip(shipId);
            _repairFeedbackText = TrCore(res.Message);
            _repairFeedbackError = !res.Ok;
            _onToast?.Invoke(_repairFeedbackText);
            _lastBriefingSig = null;
            RefreshNow();
        }

        private void UpdateRepairButtons(
            Button flagshipBtn,
            Button fleetBtn,
            Label feedbackLbl)
        {
            if (_session?.Hangar == null) return;
            string repairIcon = ResolveRepairIconPath();
            int dmgPct = Mathf.Clamp(_session.Hangar.FlagshipStructuralDamagePercent, 0, 100);
            int curMetals = _session.ResourceMine != null ? _session.ResourceMine.Metals : 0;
            int curSob = _session.Inventory != null ? _session.Inventory.Gold : 0;

            if (flagshipBtn != null)
            {
                if (dmgPct > 0)
                {
                    var (fMet, fSov) = _session.Hangar.GetFlagshipRepairCost();
                    bool canAfford = curMetals >= fMet && curSob >= fSov;
                    flagshipBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(flagshipBtn, repairIcon,
                        T($"REPARAR NAVE-MÃE (-{dmgPct}%) · {fMet}M + {fSov:N0} SOB",
                          $"REPAIR MOTHERSHIP (-{dmgPct}%) · {fMet}M + {fSov:N0} SOB"), 16f, 6f);
                    flagshipBtn.style.opacity = canAfford ? 1f : 0.72f;
                }
                else
                {
                    flagshipBtn.style.display = DisplayStyle.None;
                }
            }

            if (fleetBtn != null)
            {
                var (allMet, allSov, damagedCount, includesFlagship) = _session.Hangar.GetFullFleetRepairSummary();
                if (damagedCount > 0 || includesFlagship)
                {
                    bool canAfford = curMetals >= allMet && curSob >= allSov;
                    fleetBtn.style.display = DisplayStyle.Flex;
                    CosmicUi.SetButtonIconAndText(fleetBtn, repairIcon,
                        T($"REPARAR FROTA ({damagedCount}{(includesFlagship ? "+NM" : "")}) · {allMet}M + {allSov:N0} SOB",
                          $"REPAIR FLEET ({damagedCount}{(includesFlagship ? "+MS" : "")}) · {allMet}M + {allSov:N0} SOB"), 16f, 6f);
                    fleetBtn.style.opacity = canAfford ? 1f : 0.72f;
                }
                else
                {
                    fleetBtn.style.display = DisplayStyle.None;
                }
            }

            if (feedbackLbl != null)
            {
                bool showFb = !string.IsNullOrEmpty(_repairFeedbackText);
                feedbackLbl.style.display = showFb ? DisplayStyle.Flex : DisplayStyle.None;
                feedbackLbl.text = _repairFeedbackText;
                feedbackLbl.style.color = _repairFeedbackError
                    ? new Color(1.00f, 0.56f, 0.42f)
                    : new Color(0.42f, 0.98f, 0.76f);
            }
        }

        private void RefreshBriefing(OrbitalBattleSimulation battle)
        {
            int curMet = _session.ResourceMine?.Metals ?? 0;
            int curSob = _session.Inventory?.Gold ?? 0;
            string sig = $"{ActiveLang}|{battle.TargetPlanetId}|{battle.PlayerFormation}|{_session.Hangar.FlagshipStructuralDamagePercent}|{_session.Hangar.ActiveShipCount}|{_session.Hangar.DamagedCombatShipCount}|{curMet}|{curSob}|{_repairFeedbackText}";
            if (sig == _lastBriefingSig) return;
            _lastBriefingSig = sig;

            _briefingHeader.text = T(
                $"PONTE DO MARECHAL · ÓRBITA DE {battle.TargetPlanetName.ToUpperInvariant()}",
                $"MARSHAL BRIDGE · ORBIT OF {battle.TargetPlanetName.ToUpperInvariant()}");
            _briefingValeriusPassive.text = TrCore(battle.ValeriusPassive.SummaryText);

            int eFighters = 0, eBombers = 0, eArt = 0;
            bool hasBoss = false;
            foreach (var a in battle.Actors)
            {
                if (a.IsPlayerFleet) continue;
                if (a.IsOrbitalBoss) { hasBoss = true; continue; }
                if (a.Role == CombatShipRole.InfantryFighter) eFighters++;
                else if (a.Role == CombatShipRole.TankBomber) eBombers++;
                else eArt++;
            }
            string formName = TrCore(OrbitalBattleSimulation.GetFormationDisplayName(battle.EnemyFormation));
            _briefingEnemyRadar.text = T(
                $"RADAR INIMIGO: Formação {formName}  ·  Caças: {eFighters} | Bombardeiros: {eBombers} | Artilharia: {eArt}"
                + (hasBoss ? "  ·  ★ BOSS ORBITAL COM 3 PARTES DESTRUTÍVEIS!" : ""),
                $"ENEMY RADAR: {formName} Formation  ·  Fighters: {eFighters} | Bombers: {eBombers} | Artillery: {eArt}"
                + (hasBoss ? "  ·  ★ ORBITAL BOSS WITH 3 DESTRUCTIBLE PARTS!" : ""));

            StyleFormationButton(_formSpearBtn, battle.PlayerFormation == OrbitalFleetFormation.Spearhead);
            StyleFormationButton(_formPhalanxBtn, battle.PlayerFormation == OrbitalFleetFormation.Phalanx);
            StyleFormationButton(_formFlankBtn, battle.PlayerFormation == OrbitalFleetFormation.Flank);

            UpdateRepairButtons(_repairFlagshipBtn, _repairFleetBtn, _briefingRepairFeedback);

            string repairIcon = ResolveRepairIconPath();
            _briefingFleetList.Clear();
            foreach (var s in _session.Hangar.CombatShips)
            {
                if (s == null || s.IsDestroyed) continue;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.paddingLeft = 10;
                row.style.paddingRight = 10;
                row.style.paddingTop = 6;
                row.style.paddingBottom = 6;
                row.style.marginBottom = 4;
                row.style.backgroundColor = s.AssignedToMarshalFleet
                    ? new Color(0.182f, 0.182f, 0.182f, 0.92f)
                    : new Color(0.028f, 0.028f, 0.028f, 0.85f);
                SetRadius(row, 6f);

                string vet = s.VeterancyRank > 0 ? $"  ★Vet.{s.VeterancyRank} (+{s.VeterancyRank * 5}%)" : "";
                string roleName = TrCore(OrbitalBattleSimulation.GetRoleDisplayName(s.Role));
                var lbl = new Label($"{s.Name}{vet}  ·  {roleName}  ·  HP {s.EffectiveCurrentHp}/{s.MaxHp}");
                lbl.style.fontSize = 12;
                lbl.style.flexGrow = 1;
                lbl.style.color = s.EffectiveCurrentHp < s.MaxHp ? new Color(1.00f, 0.78f, 0.34f) : Color.white;
                row.Add(lbl);

                var actRow = new VisualElement();
                actRow.style.flexDirection = FlexDirection.Row;
                actRow.style.alignItems = Align.Center;
                row.Add(actRow);

                string sid = s.ShipId;
                if (s.EffectiveCurrentHp < s.MaxHp)
                {
                    var (rMet, rSov) = HangarFleetManager.GetCombatShipRepairCost(s);
                    var shipRepBtn = CreateBtn("", new Color(0.62f, 0.36f, 0.12f, 0.96f));
                    shipRepBtn.style.marginRight = 6;
                    CosmicUi.SetButtonIconAndText(shipRepBtn, repairIcon,
                        T($"REPARAR ({rMet}M+{rSov:N0})", $"REPAIR ({rMet}M+{rSov:N0})"), 13f, 4f);
                    shipRepBtn.clicked += () => ExecuteRepairShip(sid);
                    actRow.Add(shipRepBtn);
                }

                var toggleBtn = CreateBtn("",
                    s.AssignedToMarshalFleet ? new Color(0.14f, 0.48f, 0.36f, 0.95f) : new Color(0.262f, 0.262f, 0.262f, 0.92f));
                if (s.AssignedToMarshalFleet)
                    CosmicUi.SetButtonIconAndText(toggleBtn, IconCheckPath, T("NA FROTA", "IN FLEET"), 13f, 4f);
                else
                    toggleBtn.text = T("RESERVA", "RESERVE");
                toggleBtn.clicked += () =>
                {
                    var res = _session.ToggleMarshalShip(sid);
                    _onToast?.Invoke(TrCore(res.Message));
                    _lastBriefingSig = null;
                    RefreshNow();
                };
                actRow.Add(toggleBtn);
                _briefingFleetList.Add(row);
            }
        }

        private void RefreshLiveCombat(OrbitalBattleSimulation battle)
        {
            _slowMoBorderTint.style.display = battle.TacticalSlowMoActive ? DisplayStyle.Flex : DisplayStyle.None;

            var fs = battle.PlayerFlagship;
            if (fs != null)
            {
                string dome = fs.ShieldDomeTimer > 0f ? T($"  [DOMO {fs.ShieldDomeTimer:0.0}s]", $"  [DOME {fs.ShieldDomeTimer:0.0}s]") : "";
                _flagshipHpLabel.text = T(
                    $"NAVE-MÃE  HP {fs.CurrentHp}/{fs.MaxHp}  ·  ESCUDO {fs.CurrentShield}/{fs.MaxShield}{dome}",
                    $"MOTHERSHIP  HP {fs.CurrentHp}/{fs.MaxHp}  ·  SHIELD {fs.CurrentShield}/{fs.MaxShield}{dome}");
            }

            _quantumEnergyLabel.text = T(
                $"ENERGIA QUÂNTICA: {battle.QuantumEnergy:0}/{OrbitalBattleSimulation.MaxQuantumEnergy:0}  (Triângulo Abates: {battle.TriangleKillsCount})",
                $"QUANTUM ENERGY: {battle.QuantumEnergy:0}/{OrbitalBattleSimulation.MaxQuantumEnergy:0}  (Triangle Kills: {battle.TriangleKillsCount})");
            _quantumFill.style.width = Length.Percent(Mathf.Clamp01(battle.QuantumEnergy / OrbitalBattleSimulation.MaxQuantumEnergy) * 100f);

            _slowMoBtn.text = battle.TacticalSlowMoActive
                ? T("[ESPAÇO] VISÃO MARECHAL 0.25x ATIVA", "[SPACE] MARSHAL VISION 0.25x ACTIVE")
                : T("[ESPAÇO] CÂMERA LENTA TÁTICA (0.25x)", "[SPACE] TACTICAL SLOW-MO (0.25x)");
            _slowMoBtn.style.backgroundColor = battle.TacticalSlowMoActive
                ? new Color(0.12f, 0.54f, 0.74f, 0.98f)
                : new Color(0.210f, 0.210f, 0.210f, 0.92f);

            _retreatBtn.text = battle.IsChargingManualRetreat
                ? T($"CANCELAR RETIRADA ({battle.ManualRetreatProgress01 * 100f:0}%)", $"CANCEL RETREAT ({battle.ManualRetreatProgress01 * 100f:0}%)")
                : T("RETIRADA TÁTICA (3s · SEM DANO)", "TACTICAL RETREAT (3s · NO DMG)");
            _retreatBtn.style.backgroundColor = battle.IsChargingManualRetreat
                ? new Color(0.68f, 0.38f, 0.10f, 0.96f)
                : new Color(0.42f, 0.16f, 0.22f, 0.92f);

            var ev = battle.EventDirector.CurrentEvent;
            bool showEv = ev.Stage != OrbitalEventStage.Idle && ev.Kind != OrbitalDynamicEventKind.None;
            _eventBanner.style.display = showEv ? DisplayStyle.Flex : DisplayStyle.None;
            if (showEv)
            {
                bool isTele = ev.Stage == OrbitalEventStage.Telegraphing;
                string evTitle = TrCore(OrbitalEventDirector.GetDisplayTitle(ev.Kind));
                _eventBannerTitle.text = isTele
                    ? T($"ALERTA ORBITAL ({ev.TelegraphDuration - ev.StageTimer:0.0}s) · {evTitle}",
                        $"ORBITAL ALERT ({ev.TelegraphDuration - ev.StageTimer:0.0}s) · {evTitle}")
                    : T($"★ EVENTO ATIVO ({ev.RemainingActiveSeconds:0.0}s) · {evTitle}",
                        $"★ ACTIVE EVENT ({ev.RemainingActiveSeconds:0.0}s) · {evTitle}");
                _eventBannerText.text = TrCore(ev.ValeriusAlertText);
                float pct = isTele ? ev.TelegraphProgress01 : (ev.ActiveDuration <= 0.01f ? 0f : Mathf.Clamp01(ev.RemainingActiveSeconds / ev.ActiveDuration));
                _eventProgressFill.style.width = Length.Percent(pct * 100f);
                _eventProgressFill.style.backgroundColor = isTele
                    ? new Color(1.00f, 0.78f, 0.22f)
                    : new Color(0.95f, 0.26f, 0.38f);
            }

            UpdatePostureBtn(0, OrbitalFleetPosture.Advance, IconPostureAdvancePath,
                T("[Q] AVANÇAR\n+20% ATK · Cap. exposta", "[Q] ADVANCE\n+20% ATK · Flagship exposed"), battle);
            UpdatePostureBtn(1, OrbitalFleetPosture.ProtectFlagship, IconPostureProtectPath,
                T("[W] PROTEGER NAVE-MÃE\n+25% Esc. · Art. -28% alc.", "[W] PROTECT MOTHERSHIP\n+25% SHD · Art. -28% rng"), battle);
            UpdatePostureBtn(2, OrbitalFleetPosture.Intercept, IconPostureInterceptPath,
                T("[E] INTERCEPTAR\n+15% Crít · Ignora foco", "[E] INTERCEPT\n+15% Crit · Ignores focus"), battle);

            var focused = !string.IsNullOrEmpty(battle.ManualFocusTargetActorId)
                ? battle.Actors.Find(a => a.ActorId == battle.ManualFocusTargetActorId && a.IsAlive)
                : null;
            bool comboReady = focused != null && (focused.PemDebuffTimer > 0f || focused.CurrentShield <= 0);
            UpdateSkillBtn(0, OrbitalFlagshipSkillId.SolarCannonAnu, IconTargetLockPath,
                comboReady ? T("[1] CANHÃO SOLAR\n★ COMBO +35%!", "[1] SOLAR CANNON\n★ COMBO +35%!")
                           : T("[1] CANHÃO SOLAR\nFeixe de ANU", "[1] SOLAR CANNON\nANU Beam"), battle, comboReady);
            UpdateSkillBtn(1, OrbitalFlagshipSkillId.QuantumShieldDome, "Textures/UI/StatusEffects/Space/fx_space_shield_dome",
                T("[2] DOMO ESCUDO\nProtege Nave + Feridas", "[2] SHIELD DOME\nShields Ship + Wounded"), battle, false);
            UpdateSkillBtn(2, OrbitalFlagshipSkillId.EmpGravityPulse,
                battle.IsPhaseMirrorCloudActive ? "Textures/UI/StatusEffects/Space/fx_space_phase_mirror" : "Textures/UI/StatusEffects/Space/fx_space_emp",
                battle.IsPhaseMirrorCloudActive ? T("[3] PULSO PEM\n★ QUEBRA ESPELHO!", "[3] EMP PULSE\n★ BREAKS MIRROR!")
                                                : T("[3] PULSO PEM\nLento · Quebra Escudo", "[3] EMP PULSE\nSlow · Breaks Shield"),
                battle, battle.IsPhaseMirrorCloudActive);
            UpdateSkillBtn(3, OrbitalFlagshipSkillId.EngineOverdrive,
                battle.IsGravityWellBreakingScreen ? "Textures/UI/StatusEffects/Space/fx_space_gravity_well" : "Textures/UI/StatusEffects/Space/fx_space_overdrive",
                battle.IsGravityWellBreakingScreen ? T("[4] SOBRECARGA\n★ ESCAPA POÇO!", "[4] OVERDRIVE\n★ ESCAPES WELL!")
                                                   : T("[4] SOBRECARGA\n+Vel · +Cadência", "[4] OVERDRIVE\n+Speed · +Fire Rate"),
                battle, battle.IsGravityWellBreakingScreen);

            bool blackout = battle.IsTelemetryBlackoutActive;
            _blackoutWarningLabel.style.display = blackout ? DisplayStyle.Flex : DisplayStyle.None;
            _enemyTargetList.style.display = blackout ? DisplayStyle.None : DisplayStyle.Flex;

            var boss = battle.EnemyBoss;
            bool showBossParts = !blackout && boss?.BossParts != null && boss.BossParts.HasBossParts;
            _bossPartsRow.style.display = showBossParts ? DisplayStyle.Flex : DisplayStyle.None;
            if (showBossParts)
            {
                var bp = boss.BossParts;
                _bossShieldPartBtn.text = bp.IsShieldGenAlive ? T($"ESCUDO {bp.ShieldGenHp}", $"SHIELD {bp.ShieldGenHp}") : T("ESCUDO", "SHIELD");
                _bossTurretPartBtn.text = bp.AreTurretsAlive ? T($"TORRETAS {bp.TurretsHp}", $"TURRETS {bp.TurretsHp}") : T("TORRETAS", "TURRETS");
                _bossCorePartBtn.text = bp.IsCoreExposed ? T("★ NÚCLEO EXPOSTO", "★ CORE EXPOSED") : T("NÚCLEO (BLIND.)", "CORE (ARMORED)");
            }

            if (!blackout)
                RefreshEnemyTargetList(battle);
        }

        private void RefreshEnemyTargetList(OrbitalBattleSimulation battle)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(ActiveLang).Append('|').Append(battle.ManualFocusTargetActorId);
            foreach (var a in battle.Actors)
            {
                if (a.IsPlayerFleet || !a.IsAlive) continue;
                sb.Append('|').Append(a.ActorId).Append(':').Append(a.CurrentHp / 15).Append(':').Append(a.CurrentShield / 15).Append(':').Append(a.PemDebuffTimer > 0f ? 1 : 0);
            }
            string sig = sb.ToString();
            if (sig == _lastTargetSig) return;
            _lastTargetSig = sig;

            _enemyTargetList.Clear();
            foreach (var e in battle.Actors)
            {
                if (e.IsPlayerFleet || !e.IsAlive) continue;
                string eid = e.ActorId;
                bool focused = string.Equals(eid, battle.ManualFocusTargetActorId, StringComparison.OrdinalIgnoreCase);

                var btn = new Button();
                btn.style.flexDirection = FlexDirection.Row;
                btn.style.alignItems = Align.Center;
                btn.style.paddingLeft = 8;
                btn.style.paddingRight = 8;
                btn.style.paddingTop = 5;
                btn.style.paddingBottom = 5;
                btn.style.marginBottom = 4;
                SetRadius(btn, 6f);
                btn.style.backgroundColor = e.IsQuantumSiphon
                    ? new Color(0.42f, 0.12f, 0.56f, 0.94f)
                    : focused
                        ? new Color(0.42f, 0.28f, 0.06f, 0.96f)
                        : new Color(0.117f, 0.117f, 0.117f, 0.90f);

                Color rim = focused ? new Color(1.00f, 0.84f, 0.24f) : new Color(0.32f, 0.52f, 0.72f, 0.55f);
                SetBorder(btn, focused ? 2f : 1f, rim);

                var portraitTex = LoadTex(ResolveEnemyPortraitPath(e));
                if (portraitTex != null)
                {
                    var pImg = new VisualElement { pickingMode = PickingMode.Ignore };
                    pImg.style.width = 34; pImg.style.height = 34; pImg.style.flexShrink = 0; pImg.style.marginRight = 8;
                    pImg.style.backgroundImage = new StyleBackground(portraitTex);
                    pImg.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    SetRadius(pImg, 5f);
                    pImg.style.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
                    btn.Add(pImg);
                }

                string tag = e.IsQuantumSiphon ? T("SIFÃO ", "SIPHON ") : (e.IsOrbitalBoss ? "★ BOSS " : "");
                string pem = e.PemDebuffTimer > 0f ? T(" [PEM +35%]", " [EMP +35%]") : "";
                var txtLbl = new Label($"{tag}{TrCore(e.Name)}{pem}\nHP {e.CurrentHp}/{e.MaxHp} · {T("Esc.", "SHD")} {e.CurrentShield}")
                {
                    pickingMode = PickingMode.Ignore
                };
                txtLbl.style.fontSize = 11;
                txtLbl.style.color = Color.white;
                txtLbl.style.flexGrow = 1;
                txtLbl.style.unityTextAlign = TextAnchor.MiddleLeft;
                txtLbl.style.whiteSpace = WhiteSpace.Normal;
                btn.Add(txtLbl);

                btn.clicked += () =>
                {
                    battle.SetFocusTarget(eid);
                    _lastTargetSig = null;
                    RefreshNow();
                };
                _enemyTargetList.Add(btn);
            }
        }

        private void RefreshResult(OrbitalBattleSimulation battle)
        {
            if (battle.PlayerVictory)
            {
                _resultTitle.text = T(
                    $"VITÓRIA CÓSMICA EM {battle.TargetPlanetName.ToUpperInvariant()}!",
                    $"COSMIC VICTORY AT {battle.TargetPlanetName.ToUpperInvariant()}!");
                _resultTitle.style.color = new Color(0.34f, 0.96f, 0.70f);
            }
            else if (battle.RetreatedManually)
            {
                _resultTitle.text = T("RETIRADA TÁTICA CONCLUÍDA (SEM DANO ESTRUTURAL)", "TACTICAL RETREAT COMPLETE (NO STRUCTURAL DAMAGE)");
                _resultTitle.style.color = new Color(1.00f, 0.84f, 0.36f);
            }
            else if (battle.TriggeredEmergencyJump)
            {
                _resultTitle.text = T("SALTO DE EMERGÊNCIA AUTOMÁTICO (20% HP DA NAVE-MÃE)", "AUTOMATIC EMERGENCY JUMP (20% MOTHERSHIP HP)");
                _resultTitle.style.color = new Color(1.00f, 0.48f, 0.24f);
            }
            else
            {
                _resultTitle.text = T(
                    $"DERROTA ORBITAL EM {battle.TargetPlanetName.ToUpperInvariant()}",
                    $"ORBITAL DEFEAT AT {battle.TargetPlanetName.ToUpperInvariant()}");
                _resultTitle.style.color = new Color(1.00f, 0.32f, 0.36f);
            }

            string tail = battle.PlayerVictory
                ? T("Órbita limpa! Desembarque para Conquista Planetária liberado.",
                    "Orbit cleared! Planetary Conquest landing unlocked.")
                : battle.TriggeredEmergencyJump
                    ? T("Nave-Mãe sofreu dano estrutural — repare abaixo (ou no Hangar) com Metais + SOB.",
                        "MotherShip sustained structural damage — repair below (or in Hangar) with Metals + SOB.")
                    : T("Esquadras sobreviventes mantiveram exatamente o HP com que escaparam.",
                        "Surviving squadrons kept the exact HP they escaped with.");

            _resultBody.text = T(
                $"Inimigos abatidos: {battle.EnemiesDestroyed}/{battle.TotalEnemyShips}  ·  Abates por Triângulo: {battle.TriangleKillsCount}\n" +
                $"Esquadras perdidas PERMANENTEMENTE: {battle.PlayerShipsLost}  ·  Núcleos Quânticos Bônus: +{battle.BonusQuantumCoresEarned}\n{tail}",
                $"Enemies destroyed: {battle.EnemiesDestroyed}/{battle.TotalEnemyShips}  ·  Triangle Kills: {battle.TriangleKillsCount}\n" +
                $"Squadrons lost PERMANENTLY: {battle.PlayerShipsLost}  ·  Bonus Quantum Cores: +{battle.BonusQuantumCoresEarned}\n{tail}");

            UpdateRepairButtons(_resultRepairFlagshipBtn, _resultRepairFleetBtn, _resultRepairFeedback);

            _resultConfirmBtn.text = battle.PlayerVictory
                ? T("DESCER AO PLANETA (CONQUISTA)", "DESCEND TO PLANET (CONQUEST)")
                : T("RETORNAR", "RETURN");
        }

        private void UpdatePostureBtn(int idx, OrbitalFleetPosture posture, string iconPath, string label, OrbitalBattleSimulation battle)
        {
            var btn = _postureBtns[idx];
            bool active = battle.CurrentPosture == posture;
            string cdTxt = !active && battle.PostureSwitchCooldown > 0.05f ? $" ({battle.PostureSwitchCooldown:0.0}s)" : "";
            CosmicUi.SetButtonIconAndText(btn, iconPath, label + cdTxt, 18f, 6f);
            btn.style.backgroundColor = active
                ? new Color(0.14f, 0.54f, 0.44f, 0.98f)
                : new Color(0.134f, 0.134f, 0.134f, 0.92f);
        }

        private void UpdateSkillBtn(int idx, OrbitalFlagshipSkillId skill, string iconPath, string label, OrbitalBattleSimulation battle, bool highlightCounter)
        {
            var btn = _skillBtns[idx];
            float cd = battle.GetSkillCooldownRemaining(skill);
            float cost = OrbitalBattleSimulation.GetSkillQuantumCost(skill);
            bool ready = cd <= 0.05f && battle.QuantumEnergy >= cost;
            string status = cd > 0.05f ? $"CD {cd:0.0}s" : $"{cost:0} {T("EQ", "QE")}";
            CosmicUi.SetButtonIconAndText(btn, iconPath, $"{label}\n[{status}]", 18f, 6f);
            btn.style.backgroundColor = highlightCounter && ready
                ? new Color(0.78f, 0.54f, 0.10f, 0.98f)
                : ready
                    ? new Color(0.12f, 0.36f, 0.62f, 0.96f)
                    : new Color(0.140f, 0.140f, 0.140f, 0.84f);
        }

        private static void StyleFormationButton(Button btn, bool selected)
        {
            btn.style.backgroundColor = selected
                ? new Color(0.74f, 0.52f, 0.10f, 0.98f)
                : new Color(0.172f, 0.172f, 0.172f, 0.92f);
        }

        private void EnsureBuilt()
        {
            if (_isBuilt) return;
            _isBuilt = true;

            _document = GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                var ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                ps.sortingOrder = 256;
                _document.panelSettings = ps;
            }
            else
            {
                _document.panelSettings.sortingOrder = 256;
            }

            if (_document.panelSettings.themeStyleSheet == null)
            {
                var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defTheme != null)
                    _document.panelSettings.themeStyleSheet = defTheme;
            }

            _root = _document.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.right = 0; _root.style.top = 0; _root.style.bottom = 0;

            _container = new VisualElement();
            _container.name = "cosmic_combat_hud_root";
            _container.pickingMode = PickingMode.Ignore;
            _container.style.position = Position.Absolute;
            _container.style.left = 0; _container.style.right = 0; _container.style.top = 0; _container.style.bottom = 0;
            _container.style.display = DisplayStyle.None;
            _root.Add(_container);

            BuildBriefingView();
            BuildLiveCombatView();
            BuildResultView();
            _lastBuiltLang = ActiveLang;
            RefreshStaticLabels();
        }

        private static void ApplyModalArtBackdropAndFrame(VisualElement panel, string bgPath, string framePath, int slicePx = 48)
        {
            var bgTex = LoadTex(bgPath);
            if (bgTex != null)
            {
                var bg = new VisualElement { pickingMode = PickingMode.Ignore };
                bg.style.position = Position.Absolute;
                bg.style.left = 0; bg.style.right = 0; bg.style.top = 0; bg.style.bottom = 0;
                bg.style.backgroundImage = new StyleBackground(bgTex);
                bg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                bg.style.opacity = 0.34f;
                SetRadius(bg, 10f);
                panel.Insert(0, bg);
            }

            var frameTex = LoadTex(framePath);
            if (frameTex != null)
            {
                var frame = new VisualElement { pickingMode = PickingMode.Ignore };
                frame.style.position = Position.Absolute;
                frame.style.left = -4; frame.style.right = -4; frame.style.top = -4; frame.style.bottom = -4;
                frame.style.backgroundImage = new StyleBackground(frameTex);
                frame.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                frame.style.unitySliceLeft = 256;
                frame.style.unitySliceRight = 256;
                frame.style.unitySliceTop = 200;
                frame.style.unitySliceBottom = 200;
                frame.style.unitySliceScale = 0.25f;
                panel.Add(frame);
            }
        }

        private void BuildBriefingView()
        {
            _briefingPanel = CreateGlass();
            _briefingPanel.style.position = Position.Absolute;
            _briefingPanel.style.left = Length.Percent(14);
            _briefingPanel.style.right = Length.Percent(14);
            _briefingPanel.style.top = 48;
            _briefingPanel.style.bottom = 48;
            _briefingPanel.style.paddingLeft = 28;
            _briefingPanel.style.paddingRight = 28;
            _briefingPanel.style.paddingTop = 22;
            _briefingPanel.style.paddingBottom = 22;
            _container.Add(_briefingPanel);

            ApplyModalArtBackdropAndFrame(_briefingPanel, BgMarshalBridgePath, FrameOrbitalModalPath, 48);

            var hdrRow = new VisualElement();
            hdrRow.style.flexDirection = FlexDirection.Row;
            hdrRow.style.alignItems = Align.Center;
            var hdrIcon = CosmicUi.CreateInlineImageIcon(IconRadarScanPath, 22f, "orb_radar_icon");
            if (hdrIcon != null) { hdrIcon.style.marginRight = 8; hdrRow.Add(hdrIcon); }
            _briefingHeader = new Label(T("PONTE DO MARECHAL", "MARSHAL BRIDGE"));
            _briefingHeader.style.fontSize = 20;
            _briefingHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            _briefingHeader.style.color = new Color(1.00f, 0.86f, 0.38f);
            hdrRow.Add(_briefingHeader);
            _briefingPanel.Add(hdrRow);

            _briefingValeriusPassive = new Label();
            _briefingValeriusPassive.style.fontSize = 12;
            _briefingValeriusPassive.style.marginTop = 4;
            _briefingValeriusPassive.style.color = new Color(0.56f, 0.94f, 1.00f);
            _briefingPanel.Add(_briefingValeriusPassive);

            _briefingEnemyRadar = new Label();
            _briefingEnemyRadar.style.fontSize = 13;
            _briefingEnemyRadar.style.unityFontStyleAndWeight = FontStyle.Bold;
            _briefingEnemyRadar.style.marginTop = 10;
            _briefingEnemyRadar.style.paddingLeft = 12;
            _briefingEnemyRadar.style.paddingRight = 12;
            _briefingEnemyRadar.style.paddingTop = 8;
            _briefingEnemyRadar.style.paddingBottom = 8;
            _briefingEnemyRadar.style.backgroundColor = new Color(0.24f, 0.08f, 0.12f, 0.88f);
            _briefingEnemyRadar.style.color = new Color(1.00f, 0.82f, 0.78f);
            SetRadius(_briefingEnemyRadar, 6f);
            _briefingPanel.Add(_briefingEnemyRadar);

            var formRow = new VisualElement();
            formRow.style.flexDirection = FlexDirection.Row;
            formRow.style.marginTop = 12;
            _briefingPanel.Add(formRow);

            _formSpearBtn = CreateBtn("", new Color(0.172f, 0.172f, 0.172f));
            _formPhalanxBtn = CreateBtn("", new Color(0.172f, 0.172f, 0.172f));
            _formFlankBtn = CreateBtn("", new Color(0.172f, 0.172f, 0.172f));
            _formSpearBtn.style.flexGrow = 1; _formSpearBtn.style.height = 38; _formSpearBtn.style.marginRight = 8;
            _formPhalanxBtn.style.flexGrow = 1; _formPhalanxBtn.style.height = 38; _formPhalanxBtn.style.marginRight = 8;
            _formFlankBtn.style.flexGrow = 1; _formFlankBtn.style.height = 38;
            _formSpearBtn.clicked += () => { _session?.ActiveOrbitalBattle?.SetPlayerFormation(OrbitalFleetFormation.Spearhead); _lastBriefingSig = null; RefreshNow(); };
            _formPhalanxBtn.clicked += () => { _session?.ActiveOrbitalBattle?.SetPlayerFormation(OrbitalFleetFormation.Phalanx); _lastBriefingSig = null; RefreshNow(); };
            _formFlankBtn.clicked += () => { _session?.ActiveOrbitalBattle?.SetPlayerFormation(OrbitalFleetFormation.Flank); _lastBriefingSig = null; RefreshNow(); };
            formRow.Add(_formSpearBtn);
            formRow.Add(_formPhalanxBtn);
            formRow.Add(_formFlankBtn);

            var warnRow = new VisualElement();
            warnRow.style.flexDirection = FlexDirection.Row;
            warnRow.style.alignItems = Align.Center;
            warnRow.style.marginTop = 10;
            var warnIcon = CosmicUi.CreateInlineImageIcon(IconWarningPath, 15f, "orb_perm_warn_icon");
            if (warnIcon != null) { warnIcon.style.marginRight = 6; warnRow.Add(warnIcon); }
            _permadeathWarnLabel = new Label();
            _permadeathWarnLabel.style.fontSize = 11;
            _permadeathWarnLabel.style.color = new Color(1.00f, 0.72f, 0.38f);
            _permadeathWarnLabel.style.whiteSpace = WhiteSpace.Normal;
            _permadeathWarnLabel.style.flexShrink = 1;
            warnRow.Add(_permadeathWarnLabel);
            _briefingPanel.Add(warnRow);

            _briefingFleetList = new ScrollView(ScrollViewMode.Vertical);
            _briefingFleetList.style.flexGrow = 1;
            _briefingFleetList.style.marginTop = 8;
            _briefingPanel.Add(_briefingFleetList);

            _briefingRepairFeedback = new Label("");
            _briefingRepairFeedback.style.fontSize = 11;
            _briefingRepairFeedback.style.unityFontStyleAndWeight = FontStyle.Bold;
            _briefingRepairFeedback.style.marginTop = 6;
            _briefingRepairFeedback.style.display = DisplayStyle.None;
            _briefingPanel.Add(_briefingRepairFeedback);

            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.alignItems = Align.Center;
            footer.style.marginTop = 10;
            _briefingPanel.Add(footer);

            _repairFlagshipBtn = CreateBtn("", new Color(0.58f, 0.34f, 0.12f, 0.96f));
            _repairFlagshipBtn.style.height = 40;
            _repairFlagshipBtn.style.marginRight = 8;
            _repairFlagshipBtn.clicked += ExecuteRepairFlagship;
            footer.Add(_repairFlagshipBtn);

            _repairFleetBtn = CreateBtn("", new Color(0.16f, 0.48f, 0.36f, 0.96f));
            _repairFleetBtn.style.height = 40;
            _repairFleetBtn.style.marginRight = 10;
            _repairFleetBtn.clicked += ExecuteRepairEntireFleet;
            footer.Add(_repairFleetBtn);

            _startBattleBtn = CreateBtn("", new Color(0.14f, 0.58f, 0.42f, 0.98f));
            _startBattleBtn.style.height = 42;
            _startBattleBtn.style.minWidth = 260;
            _startBattleBtn.clicked += () =>
            {
                var res = _session.StartOrbitalSimulation3D();
                _onToast?.Invoke(TrCore(res.Message));
                RefreshNow();
            };
            footer.Add(_startBattleBtn);
        }

        private void BuildLiveCombatView()
        {
            _combatRoot = new VisualElement();
            _combatRoot.pickingMode = PickingMode.Ignore;
            _combatRoot.style.position = Position.Absolute;
            _combatRoot.style.left = 0; _combatRoot.style.right = 0; _combatRoot.style.top = 0; _combatRoot.style.bottom = 0;
            _container.Add(_combatRoot);

            _slowMoBorderTint = new VisualElement();
            _slowMoBorderTint.pickingMode = PickingMode.Ignore;
            _slowMoBorderTint.style.position = Position.Absolute;
            _slowMoBorderTint.style.left = 0; _slowMoBorderTint.style.right = 0; _slowMoBorderTint.style.top = 0; _slowMoBorderTint.style.bottom = 0;
            SetBorder(_slowMoBorderTint, 5f, new Color(0.18f, 0.88f, 1.00f, 0.55f));
            _slowMoBorderTint.style.display = DisplayStyle.None;
            _combatRoot.Add(_slowMoBorderTint);

            var topLeft = CreateGlass();
            topLeft.style.position = Position.Absolute;
            topLeft.style.top = 16; topLeft.style.left = 18;
            topLeft.style.width = 438;
            topLeft.style.paddingLeft = 14; topLeft.style.paddingRight = 14; topLeft.style.paddingTop = 10; topLeft.style.paddingBottom = 10;
            _combatRoot.Add(topLeft);

            _flagshipHpLabel = new Label(T("NAVE-MÃE", "MOTHERSHIP"));
            _flagshipHpLabel.style.fontSize = 13;
            _flagshipHpLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _flagshipHpLabel.style.color = new Color(1.00f, 0.86f, 0.36f);
            topLeft.Add(_flagshipHpLabel);

            _quantumEnergyLabel = new Label(T("ENERGIA QUÂNTICA: 40/100", "QUANTUM ENERGY: 40/100"));
            _quantumEnergyLabel.style.fontSize = 12;
            _quantumEnergyLabel.style.marginTop = 4;
            _quantumEnergyLabel.style.color = new Color(0.45f, 0.94f, 1.00f);
            topLeft.Add(_quantumEnergyLabel);

            var qeBg = new VisualElement();
            qeBg.style.height = 8; qeBg.style.marginTop = 4;
            qeBg.style.backgroundColor = new Color(0.119f, 0.119f, 0.119f);
            topLeft.Add(qeBg);
            _quantumFill = new VisualElement();
            _quantumFill.style.height = 8;
            _quantumFill.style.backgroundColor = new Color(0.22f, 0.90f, 1.00f);
            qeBg.Add(_quantumFill);

            var ctrlRow = new VisualElement();
            ctrlRow.style.flexDirection = FlexDirection.Row;
            ctrlRow.style.marginTop = 8;
            topLeft.Add(ctrlRow);

            _slowMoBtn = CreateBtn("", new Color(0.210f, 0.210f, 0.210f));
            _slowMoBtn.style.flexGrow = 1; _slowMoBtn.style.marginRight = 6;
            _slowMoBtn.clicked += () => { _session?.ActiveOrbitalBattle?.ToggleTacticalSlowMo(); RefreshNow(); };
            ctrlRow.Add(_slowMoBtn);

            _retreatBtn = CreateBtn("", new Color(0.42f, 0.16f, 0.22f));
            _retreatBtn.clicked += () =>
            {
                if (_session?.ActiveOrbitalBattle != null)
                {
                    _session.ActiveOrbitalBattle.StartManualRetreat(out string msg);
                    _onToast?.Invoke(TrCore(msg));
                    RefreshNow();
                }
            };
            ctrlRow.Add(_retreatBtn);

            var evWrap = new VisualElement();
            evWrap.pickingMode = PickingMode.Ignore;
            evWrap.style.position = Position.Absolute;
            evWrap.style.top = 16; evWrap.style.left = 472; evWrap.style.right = 344;
            evWrap.style.alignItems = Align.Center;
            _combatRoot.Add(evWrap);

            _eventBanner = CreateGlass();
            _eventBanner.pickingMode = PickingMode.Ignore;
            _eventBanner.style.width = Length.Percent(100);
            _eventBanner.style.paddingLeft = 14; _eventBanner.style.paddingRight = 14; _eventBanner.style.paddingTop = 8; _eventBanner.style.paddingBottom = 8;
            SetBorder(_eventBanner, 1.5f, new Color(1.00f, 0.76f, 0.22f, 0.96f));
            _eventBanner.style.display = DisplayStyle.None;
            evWrap.Add(_eventBanner);

            _eventBannerTitle = new Label();
            _eventBannerTitle.style.fontSize = 13; _eventBannerTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _eventBannerTitle.style.color = new Color(1.00f, 0.86f, 0.34f);
            _eventBanner.Add(_eventBannerTitle);

            _eventBannerText = new Label();
            _eventBannerText.style.fontSize = 11; _eventBannerText.style.marginTop = 2; _eventBannerText.style.color = Color.white;
            _eventBanner.Add(_eventBannerText);

            var evBarBg = new VisualElement();
            evBarBg.style.height = 5; evBarBg.style.marginTop = 5; evBarBg.style.backgroundColor = new Color(0.104f, 0.104f, 0.104f);
            _eventBanner.Add(evBarBg);
            _eventProgressFill = new VisualElement();
            _eventProgressFill.style.height = 5;
            evBarBg.Add(_eventProgressFill);

            _targetPanel = CreateGlass();
            _targetPanel.style.position = Position.Absolute;
            _targetPanel.style.top = 16; _targetPanel.style.right = 18;
            _targetPanel.style.width = 316; _targetPanel.style.height = 440;
            _targetPanel.style.paddingLeft = 12; _targetPanel.style.paddingRight = 12; _targetPanel.style.paddingTop = 10; _targetPanel.style.paddingBottom = 10;
            _combatRoot.Add(_targetPanel);

            var tHdr = new VisualElement();
            tHdr.style.flexDirection = FlexDirection.Row;
            tHdr.style.alignItems = Align.Center;
            var lockIcon = CosmicUi.CreateInlineImageIcon(IconTargetLockPath, 15f, "orb_target_lock_icon");
            if (lockIcon != null) { lockIcon.style.marginRight = 6; tHdr.Add(lockIcon); }
            _targetPanelTitle = new Label();
            _targetPanelTitle.style.fontSize = 12; _targetPanelTitle.style.unityFontStyleAndWeight = FontStyle.Bold; _targetPanelTitle.style.color = new Color(1.00f, 0.72f, 0.42f);
            tHdr.Add(_targetPanelTitle);
            _targetPanel.Add(tHdr);

            _blackoutWarningLabel = new Label();
            _blackoutWarningLabel.style.fontSize = 12;
            _blackoutWarningLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _blackoutWarningLabel.style.marginTop = 18;
            _blackoutWarningLabel.style.color = new Color(1.00f, 0.42f, 0.38f);
            _blackoutWarningLabel.style.whiteSpace = WhiteSpace.Normal;
            _blackoutWarningLabel.style.display = DisplayStyle.None;
            _targetPanel.Add(_blackoutWarningLabel);

            _bossPartsRow = new VisualElement();
            _bossPartsRow.style.flexDirection = FlexDirection.Row;
            _bossPartsRow.style.marginTop = 6; _bossPartsRow.style.marginBottom = 6;
            _bossPartsRow.style.display = DisplayStyle.None;
            _targetPanel.Add(_bossPartsRow);

            _bossShieldPartBtn = CreateBtn(T("ESCUDO", "SHIELD"), new Color(0.14f, 0.36f, 0.56f));
            _bossTurretPartBtn = CreateBtn(T("TORRETAS", "TURRETS"), new Color(0.46f, 0.24f, 0.14f));
            _bossCorePartBtn = CreateBtn(T("NÚCLEO", "CORE"), new Color(0.56f, 0.16f, 0.46f));
            _bossShieldPartBtn.style.flexGrow = 1; _bossShieldPartBtn.style.marginRight = 4;
            _bossTurretPartBtn.style.flexGrow = 1; _bossTurretPartBtn.style.marginRight = 4;
            _bossCorePartBtn.style.flexGrow = 1;
            _bossShieldPartBtn.clicked += () => _session?.ActiveOrbitalBattle?.SetBossPartTarget(OrbitalBossPartKind.ShieldGenerator);
            _bossTurretPartBtn.clicked += () => _session?.ActiveOrbitalBattle?.SetBossPartTarget(OrbitalBossPartKind.Turrets);
            _bossCorePartBtn.clicked += () => _session?.ActiveOrbitalBattle?.SetBossPartTarget(OrbitalBossPartKind.Core);
            _bossPartsRow.Add(_bossShieldPartBtn);
            _bossPartsRow.Add(_bossTurretPartBtn);
            _bossPartsRow.Add(_bossCorePartBtn);

            _enemyTargetList = new ScrollView(ScrollViewMode.Vertical);
            _enemyTargetList.style.flexGrow = 1; _enemyTargetList.style.marginTop = 6;
            _targetPanel.Add(_enemyTargetList);

            var dockWrap = new VisualElement();
            dockWrap.pickingMode = PickingMode.Ignore;
            dockWrap.style.position = Position.Absolute;
            dockWrap.style.bottom = 18; dockWrap.style.left = 0; dockWrap.style.right = 0;
            dockWrap.style.alignItems = Align.Center;
            _combatRoot.Add(dockWrap);

            var dock = CreateGlass();
            dock.style.paddingLeft = 14; dock.style.paddingRight = 14; dock.style.paddingTop = 10; dock.style.paddingBottom = 10;
            dockWrap.Add(dock);

            var posRow = new VisualElement();
            posRow.style.flexDirection = FlexDirection.Row;
            posRow.style.marginBottom = 8;
            dock.Add(posRow);

            OrbitalFleetPosture[] postures = { OrbitalFleetPosture.Advance, OrbitalFleetPosture.ProtectFlagship, OrbitalFleetPosture.Intercept };
            for (int i = 0; i < 3; i++)
            {
                var p = postures[i];
                var b = CreateBtn("", new Color(0.134f, 0.134f, 0.134f));
                b.style.width = 216; b.style.height = 44;
                if (i < 2) b.style.marginRight = 8;
                b.clicked += () =>
                {
                    if (_session?.ActiveOrbitalBattle != null)
                    {
                        _session.ActiveOrbitalBattle.TrySetPosture(p, out string msg);
                        _onToast?.Invoke(TrCore(msg));
                        RefreshNow();
                    }
                };
                _postureBtns[i] = b;
                posRow.Add(b);
            }

            var skillRow = new VisualElement();
            skillRow.style.flexDirection = FlexDirection.Row;
            dock.Add(skillRow);

            OrbitalFlagshipSkillId[] skills =
            {
                OrbitalFlagshipSkillId.SolarCannonAnu,
                OrbitalFlagshipSkillId.QuantumShieldDome,
                OrbitalFlagshipSkillId.EmpGravityPulse,
                OrbitalFlagshipSkillId.EngineOverdrive
            };
            for (int i = 0; i < 4; i++)
            {
                var sk = skills[i];
                var b = CreateBtn("", new Color(0.12f, 0.36f, 0.62f));
                b.style.width = 160; b.style.height = 48;
                if (i < 3) b.style.marginRight = 8;
                b.clicked += () =>
                {
                    if (_session?.ActiveOrbitalBattle != null)
                    {
                        _session.ActiveOrbitalBattle.TryActivateSkill(sk, out string msg);
                        _onToast?.Invoke(TrCore(msg));
                        RefreshNow();
                    }
                };
                _skillBtns[i] = b;
                skillRow.Add(b);
            }
        }

        private void BuildResultView()
        {
            _resultPanel = CreateGlass();
            _resultPanel.style.position = Position.Absolute;
            _resultPanel.style.left = Length.Percent(22);
            _resultPanel.style.right = Length.Percent(22);
            _resultPanel.style.top = Length.Percent(24);
            _resultPanel.style.paddingLeft = 32; _resultPanel.style.paddingRight = 32;
            _resultPanel.style.paddingTop = 26; _resultPanel.style.paddingBottom = 26;
            _resultPanel.style.alignItems = Align.Center;
            _container.Add(_resultPanel);

            ApplyModalArtBackdropAndFrame(_resultPanel, BgMarshalBridgePath, FrameOrbitalModalPath, 48);

            _resultTitle = new Label(T("RESULTADO", "RESULT"));
            _resultTitle.style.fontSize = 22; _resultTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _resultPanel.Add(_resultTitle);

            _resultBody = new Label();
            _resultBody.style.fontSize = 14; _resultBody.style.marginTop = 12; _resultBody.style.color = Color.white;
            _resultBody.style.unityTextAlign = TextAnchor.MiddleCenter;
            _resultBody.style.whiteSpace = WhiteSpace.Normal;
            _resultPanel.Add(_resultBody);

            _resultRepairFeedback = new Label("");
            _resultRepairFeedback.style.fontSize = 11;
            _resultRepairFeedback.style.unityFontStyleAndWeight = FontStyle.Bold;
            _resultRepairFeedback.style.marginTop = 10;
            _resultRepairFeedback.style.display = DisplayStyle.None;
            _resultPanel.Add(_resultRepairFeedback);

            var resActions = new VisualElement();
            resActions.style.flexDirection = FlexDirection.Row;
            resActions.style.justifyContent = Justify.Center;
            resActions.style.flexWrap = Wrap.Wrap;
            resActions.style.marginTop = 16;
            _resultPanel.Add(resActions);

            _resultRepairFlagshipBtn = CreateBtn("", new Color(0.58f, 0.34f, 0.12f, 0.96f));
            _resultRepairFlagshipBtn.style.height = 40; _resultRepairFlagshipBtn.style.marginRight = 8; _resultRepairFlagshipBtn.style.marginBottom = 6;
            _resultRepairFlagshipBtn.clicked += ExecuteRepairFlagship;
            resActions.Add(_resultRepairFlagshipBtn);

            _resultRepairFleetBtn = CreateBtn("", new Color(0.16f, 0.48f, 0.36f, 0.96f));
            _resultRepairFleetBtn.style.height = 40; _resultRepairFleetBtn.style.marginRight = 8; _resultRepairFleetBtn.style.marginBottom = 6;
            _resultRepairFleetBtn.clicked += ExecuteRepairEntireFleet;
            resActions.Add(_resultRepairFleetBtn);

            _resultConfirmBtn = CreateBtn(T("CONFIRMAR E PROSSEGUIR", "CONFIRM & CONTINUE"), new Color(0.14f, 0.56f, 0.40f, 0.98f));
            _resultConfirmBtn.style.height = 42; _resultConfirmBtn.style.minWidth = 240; _resultConfirmBtn.style.marginBottom = 6;
            _resultConfirmBtn.clicked += () => _onConfirmEnd?.Invoke();
            resActions.Add(_resultConfirmBtn);
        }

        private static VisualElement CreateGlass()
        {
            var el = new VisualElement();
            el.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.92f);
            SetBorder(el, 1.5f, new Color(0.24f, 0.78f, 0.96f, 0.82f));
            SetRadius(el, 10f);
            return el;
        }

        private static Button CreateBtn(string text, Color bg)
        {
            var btn = new Button { text = text };
            btn.style.height = 32;
            btn.style.paddingLeft = 10; btn.style.paddingRight = 10;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = Color.white;
            btn.style.backgroundColor = bg;
            SetRadius(btn, 6f);
            SetBorder(btn, 1f, new Color(0.45f, 0.88f, 1.00f, 0.72f));
            return btn;
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = el.style.borderBottomWidth = el.style.borderLeftWidth = el.style.borderRightWidth = width;
            el.style.borderTopColor = el.style.borderBottomColor = el.style.borderLeftColor = el.style.borderRightColor = color;
        }

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = el.style.borderTopRightRadius = el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = r;
        }
    }
}
