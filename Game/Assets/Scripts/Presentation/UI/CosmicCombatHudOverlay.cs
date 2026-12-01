using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Tático Cósmico Neon do Combate Orbital (`GameModeState.OrbitalCombat`):
    /// - Pré-Batalha (Ponte do Marechal Valerius Korr): Radar inimigo, Formações (Lança/Muralha/Flanco),
    ///   HP sobrevivente & Veterania (com PERMADEATH explícito) e botão INICIAR COMBATE CÓSMICO.
    /// - Batalha Ativa: Visão do Marechal (Espaço = 0.25x), Energia Quântica, 3 Posturas (Q/W/E),
    ///   4 Skills da Nave-Mãe (1–4), Retirada Tática (3s), Telegrafia 3.5s do Diretor de Órbita,
    ///   Partes Destrutíveis do Boss e Apagão Iônico ocultando sensores inimigos.
    /// - REGRA EXPLÍCITA DO DIRETOR: SEM botão de "Resolver Rápido / Skip"!
    /// </summary>
    public sealed class CosmicCombatHudOverlay : MonoBehaviour
    {
        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _container;

        // Visão 1: Briefing do Marechal
        private VisualElement _briefingPanel;
        private Label _briefingHeader;
        private Label _briefingValeriusPassive;
        private Label _briefingEnemyRadar;
        private Button _formSpearBtn;
        private Button _formPhalanxBtn;
        private Button _formFlankBtn;
        private ScrollView _briefingFleetList;
        private Button _repairFlagshipBtn;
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
        private Button _resultConfirmBtn;

        private GameSession _session;
        private Action<string> _onToast;
        private Action _onConfirmEnd;
        private bool _isBuilt;
        private bool _isVisible;
        private string _lastBriefingSig;
        private string _lastTargetSig;

        public void Initialize(GameSession session, Action<string> onToast, Action onConfirmEnd)
        {
            _session = session;
            _onToast = onToast;
            _onConfirmEnd = onConfirmEnd;
            EnsureBuilt();
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            EnsureBuilt();
            if (_container != null)
                _container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible)
            {
                _lastBriefingSig = null;
                _lastTargetSig = null;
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

        private void RefreshBriefing(OrbitalBattleSimulation battle)
        {
            string sig = $"{battle.TargetPlanetId}|{battle.PlayerFormation}|{_session.Hangar.FlagshipStructuralDamagePercent}|{_session.Hangar.ActiveShipCount}";
            if (sig == _lastBriefingSig) return;
            _lastBriefingSig = sig;

            _briefingHeader.text = $"PONTE DO MARECHAL · ÓRBITA DE {battle.TargetPlanetName.ToUpperInvariant()}";
            _briefingValeriusPassive.text = battle.ValeriusPassive.SummaryText;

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
            _briefingEnemyRadar.text =
                $"RADAR INIMIGO: Formação {OrbitalBattleSimulation.GetFormationDisplayName(battle.EnemyFormation)}  ·  " +
                $"Caças: {eFighters} | Bombardeiros: {eBombers} | Artilharia: {eArt}" +
                (hasBoss ? "  ·  ★ BOSS ORBITAL COM 3 PARTES DESTRUTÍVEIS!" : "");

            StyleFormationButton(_formSpearBtn, battle.PlayerFormation == OrbitalFleetFormation.Spearhead);
            StyleFormationButton(_formPhalanxBtn, battle.PlayerFormation == OrbitalFleetFormation.Phalanx);
            StyleFormationButton(_formFlankBtn, battle.PlayerFormation == OrbitalFleetFormation.Flank);

            int dmgPct = _session.Hangar.FlagshipStructuralDamagePercent;
            if (dmgPct > 0)
            {
                var (met, sov) = _session.Hangar.GetFlagshipRepairCost();
                _repairFlagshipBtn.style.display = DisplayStyle.Flex;
                _repairFlagshipBtn.text = $"REPARAR NAVE-MÃE (-{dmgPct}% CASCO · {met}M / {sov:N0} SOB.)";
            }
            else
            {
                _repairFlagshipBtn.style.display = DisplayStyle.None;
            }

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
                    ? new Color(0.08f, 0.20f, 0.30f, 0.92f)
                    : new Color(0.06f, 0.08f, 0.14f, 0.85f);
                row.style.borderTopLeftRadius = 6;
                row.style.borderTopRightRadius = 6;
                row.style.borderBottomLeftRadius = 6;
                row.style.borderBottomRightRadius = 6;

                string vet = s.VeterancyRank > 0 ? $"  ★Vet.{s.VeterancyRank} (+{s.VeterancyRank * 5}%)" : "";
                var lbl = new Label($"{s.Name}{vet}  ·  {OrbitalBattleSimulation.GetRoleDisplayName(s.Role)}  ·  HP {s.EffectiveCurrentHp}/{s.MaxHp}");
                lbl.style.fontSize = 12;
                lbl.style.color = s.EffectiveCurrentHp < s.MaxHp ? new Color(1.00f, 0.78f, 0.34f) : Color.white;
                row.Add(lbl);

                string sid = s.ShipId;
                var toggleBtn = CreateBtn(s.AssignedToMarshalFleet ? "NA FROTA ✓" : "RESERVA",
                    s.AssignedToMarshalFleet ? new Color(0.14f, 0.48f, 0.36f, 0.95f) : new Color(0.24f, 0.26f, 0.34f, 0.92f));
                toggleBtn.clicked += () =>
                {
                    var res = _session.ToggleMarshalShip(sid);
                    _onToast?.Invoke(res.Message);
                    _lastBriefingSig = null;
                    RefreshNow();
                };
                row.Add(toggleBtn);
                _briefingFleetList.Add(row);
            }
        }

        private void RefreshLiveCombat(OrbitalBattleSimulation battle)
        {
            // Borda sutil azul-tática na Câmera Lenta 0.25x (Visão do Marechal)
            _slowMoBorderTint.style.display = battle.TacticalSlowMoActive ? DisplayStyle.Flex : DisplayStyle.None;

            var fs = battle.PlayerFlagship;
            if (fs != null)
                _flagshipHpLabel.text = $"NAVE-MÃE  HP {fs.CurrentHp}/{fs.MaxHp}  ·  ESCUDO {fs.CurrentShield}/{fs.MaxShield}" +
                                        (fs.ShieldDomeTimer > 0f ? $"  [DOMO {fs.ShieldDomeTimer:0.0}s]" : "");

            _quantumEnergyLabel.text = $"ENERGIA QUÂNTICA: {battle.QuantumEnergy:0}/{OrbitalBattleSimulation.MaxQuantumEnergy:0}  (Triângulo Abates: {battle.TriangleKillsCount})";
            _quantumFill.style.width = Length.Percent(Mathf.Clamp01(battle.QuantumEnergy / OrbitalBattleSimulation.MaxQuantumEnergy) * 100f);

            _slowMoBtn.text = battle.TacticalSlowMoActive
                ? "[ESPAÇO] VISÃO MARECHAL 0.25x ATIVA"
                : "[ESPAÇO] CÂMERA LENTA TÁTICA (0.25x)";
            _slowMoBtn.style.backgroundColor = battle.TacticalSlowMoActive
                ? new Color(0.12f, 0.54f, 0.74f, 0.98f)
                : new Color(0.12f, 0.22f, 0.38f, 0.92f);

            _retreatBtn.text = battle.IsChargingManualRetreat
                ? $"CANCELAR RETIRADA ({battle.ManualRetreatProgress01 * 100f:0}%)"
                : "RETIRADA TÁTICA (3s · SEM DANO)";
            _retreatBtn.style.backgroundColor = battle.IsChargingManualRetreat
                ? new Color(0.68f, 0.38f, 0.10f, 0.96f)
                : new Color(0.42f, 0.16f, 0.22f, 0.92f);

            // Diretor de Órbita: Banner de Telegrafia 3.5s / Evento Ativo
            var ev = battle.EventDirector.CurrentEvent;
            bool showEv = ev.Stage != OrbitalEventStage.Idle && ev.Kind != OrbitalDynamicEventKind.None;
            _eventBanner.style.display = showEv ? DisplayStyle.Flex : DisplayStyle.None;
            if (showEv)
            {
                bool isTele = ev.Stage == OrbitalEventStage.Telegraphing;
                _eventBannerTitle.text = isTele
                    ? $"⚠ ALERTA ORBITAL ({ev.TelegraphDuration - ev.StageTimer:0.0}s) · {OrbitalEventDirector.GetDisplayTitle(ev.Kind)}"
                    : $"★ EVENTO ATIVO ({ev.RemainingActiveSeconds:0.0}s) · {OrbitalEventDirector.GetDisplayTitle(ev.Kind)}";
                _eventBannerText.text = ev.ValeriusAlertText;
                float pct = isTele ? ev.TelegraphProgress01 : (ev.ActiveDuration <= 0.01f ? 0f : Mathf.Clamp01(ev.RemainingActiveSeconds / ev.ActiveDuration));
                _eventProgressFill.style.width = Length.Percent(pct * 100f);
                _eventProgressFill.style.backgroundColor = isTele
                    ? new Color(1.00f, 0.78f, 0.22f)
                    : new Color(0.95f, 0.26f, 0.38f);
            }

            // 3 Posturas (Q / W / E)
            UpdatePostureBtn(0, OrbitalFleetPosture.Advance, "[Q] AVANÇAR\n+20% ATK · Cap. exposta", battle);
            UpdatePostureBtn(1, OrbitalFleetPosture.ProtectFlagship, "[W] PROTEGER NAVE-MÃE\n+25% Esc. · Art. -28% alc.", battle);
            UpdatePostureBtn(2, OrbitalFleetPosture.Intercept, "[E] INTERCEPTAR\n+15% Crít · Ignora foco", battle);

            // 4 Habilidades Ativas ([1..4])
            var focused = !string.IsNullOrEmpty(battle.ManualFocusTargetActorId)
                ? battle.Actors.Find(a => a.ActorId == battle.ManualFocusTargetActorId && a.IsAlive)
                : null;
            bool comboReady = focused != null && (focused.PemDebuffTimer > 0f || focused.CurrentShield <= 0);
            UpdateSkillBtn(0, OrbitalFlagshipSkillId.SolarCannonAnu, comboReady ? "[1] CANHÃO SOLAR\n★ COMBO +35%!" : "[1] CANHÃO SOLAR\nFeixe de ANU", battle, comboReady);
            UpdateSkillBtn(1, OrbitalFlagshipSkillId.QuantumShieldDome, "[2] DOMO ESCUDO\nProtege Nave + Feridas", battle, false);
            UpdateSkillBtn(2, OrbitalFlagshipSkillId.EmpGravityPulse, battle.IsPhaseMirrorCloudActive ? "[3] PULSO PEM\n★ QUEBRA ESPELHO!" : "[3] PULSO PEM\nLento · Quebra Escudo", battle, battle.IsPhaseMirrorCloudActive);
            UpdateSkillBtn(3, OrbitalFlagshipSkillId.EngineOverdrive, battle.IsGravityWellBreakingScreen ? "[4] SOBRECARGA\n★ ESCAPA POÇO!" : "[4] SOBRECARGA\n+Vel · +Cadência", battle, battle.IsGravityWellBreakingScreen);

            // Painel de Alvos Inimigos & Boss Parts (OCULTO NO APAGÃO IÔNICO!)
            bool blackout = battle.IsTelemetryBlackoutActive;
            _blackoutWarningLabel.style.display = blackout ? DisplayStyle.Flex : DisplayStyle.None;
            _enemyTargetList.style.display = blackout ? DisplayStyle.None : DisplayStyle.Flex;

            var boss = battle.EnemyBoss;
            bool showBossParts = !blackout && boss?.BossParts != null && boss.BossParts.HasBossParts;
            _bossPartsRow.style.display = showBossParts ? DisplayStyle.Flex : DisplayStyle.None;
            if (showBossParts)
            {
                var bp = boss.BossParts;
                _bossShieldPartBtn.text = bp.IsShieldGenAlive ? $"ESCUDO {bp.ShieldGenHp}" : "ESCUDO ✓";
                _bossTurretPartBtn.text = bp.AreTurretsAlive ? $"TORRETAS {bp.TurretsHp}" : "TORRETAS ✓";
                _bossCorePartBtn.text = bp.IsCoreExposed ? "★ NÚCLEO EXPOSTO" : "NÚCLEO (BLIND.)";
            }

            if (!blackout)
                RefreshEnemyTargetList(battle);
        }

        private void RefreshEnemyTargetList(OrbitalBattleSimulation battle)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(battle.ManualFocusTargetActorId);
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
                btn.style.alignItems = Align.FlexStart;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.paddingTop = 6;
                btn.style.paddingBottom = 6;
                btn.style.marginBottom = 4;
                btn.style.borderTopLeftRadius = 6;
                btn.style.borderTopRightRadius = 6;
                btn.style.borderBottomLeftRadius = 6;
                btn.style.borderBottomRightRadius = 6;
                btn.style.backgroundColor = e.IsQuantumSiphon
                    ? new Color(0.42f, 0.12f, 0.56f, 0.94f)
                    : focused
                        ? new Color(0.42f, 0.28f, 0.06f, 0.96f)
                        : new Color(0.08f, 0.12f, 0.20f, 0.90f);

                Color rim = focused ? new Color(1.00f, 0.84f, 0.24f) : new Color(0.32f, 0.52f, 0.72f, 0.55f);
                btn.style.borderTopWidth = focused ? 2f : 1f;
                btn.style.borderBottomWidth = focused ? 2f : 1f;
                btn.style.borderLeftWidth = focused ? 2f : 1f;
                btn.style.borderRightWidth = focused ? 2f : 1f;
                btn.style.borderTopColor = rim;
                btn.style.borderBottomColor = rim;
                btn.style.borderLeftColor = rim;
                btn.style.borderRightColor = rim;

                string tag = e.IsQuantumSiphon ? "⚠ SIFÃO " : (e.IsOrbitalBoss ? "★ BOSS " : "");
                string pem = e.PemDebuffTimer > 0f ? " [PEM +35%]" : "";
                btn.text = $"{tag}{e.Name}{pem}\nHP {e.CurrentHp}/{e.MaxHp} · Esc. {e.CurrentShield}";
                btn.style.fontSize = 11;
                btn.style.color = Color.white;
                btn.style.unityTextAlign = TextAnchor.MiddleLeft;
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
                _resultTitle.text = $"VITÓRIA CÓSMICA EM {battle.TargetPlanetName.ToUpperInvariant()}!";
                _resultTitle.style.color = new Color(0.34f, 0.96f, 0.70f);
            }
            else if (battle.RetreatedManually)
            {
                _resultTitle.text = "RETIRADA TÁTICA CONCLUÍDA (SEM DANO ESTRUTURAL)";
                _resultTitle.style.color = new Color(1.00f, 0.84f, 0.36f);
            }
            else if (battle.TriggeredEmergencyJump)
            {
                _resultTitle.text = "SALTO DE EMERGÊNCIA AUTOMÁTICO (20% HP DA NAVE-MÃE)";
                _resultTitle.style.color = new Color(1.00f, 0.48f, 0.24f);
            }
            else
            {
                _resultTitle.text = $"DERROTA ORBITAL EM {battle.TargetPlanetName.ToUpperInvariant()}";
                _resultTitle.style.color = new Color(1.00f, 0.32f, 0.36f);
            }

            _resultBody.text =
                $"Inimigos abatidos: {battle.EnemiesDestroyed}/{battle.TotalEnemyShips}  ·  Abates por Triângulo: {battle.TriangleKillsCount}\n" +
                $"Esquadras perdidas PERMANENTEMENTE: {battle.PlayerShipsLost}  ·  Núcleos Quânticos Bônus: +{battle.BonusQuantumCoresEarned}\n" +
                (battle.PlayerVictory
                    ? "Órbita limpa! Desembarque para Conquista Planetária liberado."
                    : battle.TriggeredEmergencyJump
                        ? "Nave-Mãe sofreu dano estrutural — repare com Metais + Soberanos antes do próximo confronto."
                        : "Esquadras sobreviventes mantiveram exatamente o HP com que escaparam.");

            _resultConfirmBtn.text = battle.PlayerVictory ? "DESCER AO PLANETA (CONQUISTA)" : "RETORNAR";
        }

        private void UpdatePostureBtn(int idx, OrbitalFleetPosture posture, string label, OrbitalBattleSimulation battle)
        {
            var btn = _postureBtns[idx];
            bool active = battle.CurrentPosture == posture;
            string cdTxt = !active && battle.PostureSwitchCooldown > 0.05f ? $" ({battle.PostureSwitchCooldown:0.0}s)" : "";
            btn.text = label + cdTxt;
            btn.style.backgroundColor = active
                ? new Color(0.14f, 0.54f, 0.44f, 0.98f)
                : new Color(0.08f, 0.14f, 0.24f, 0.92f);
        }

        private void UpdateSkillBtn(int idx, OrbitalFlagshipSkillId skill, string label, OrbitalBattleSimulation battle, bool highlightCounter)
        {
            var btn = _skillBtns[idx];
            float cd = battle.GetSkillCooldownRemaining(skill);
            float cost = OrbitalBattleSimulation.GetSkillQuantumCost(skill);
            bool ready = cd <= 0.05f && battle.QuantumEnergy >= cost;
            string status = cd > 0.05f ? $"CD {cd:0.0}s" : $"{cost:0} EQ";
            btn.text = $"{label}\n[{status}]";
            btn.style.backgroundColor = highlightCounter && ready
                ? new Color(0.78f, 0.54f, 0.10f, 0.98f)
                : ready
                    ? new Color(0.12f, 0.36f, 0.62f, 0.96f)
                    : new Color(0.12f, 0.14f, 0.20f, 0.84f);
        }

        private static void StyleFormationButton(Button btn, bool selected)
        {
            btn.style.backgroundColor = selected
                ? new Color(0.74f, 0.52f, 0.10f, 0.98f)
                : new Color(0.10f, 0.18f, 0.30f, 0.92f);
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
        }

        private void BuildBriefingView()
        {
            _briefingPanel = CreateGlass();
            _briefingPanel.style.position = Position.Absolute;
            _briefingPanel.style.left = Length.Percent(16);
            _briefingPanel.style.right = Length.Percent(16);
            _briefingPanel.style.top = 56;
            _briefingPanel.style.bottom = 56;
            _briefingPanel.style.paddingLeft = 24;
            _briefingPanel.style.paddingRight = 24;
            _briefingPanel.style.paddingTop = 18;
            _briefingPanel.style.paddingBottom = 18;
            _container.Add(_briefingPanel);

            _briefingHeader = new Label("PONTE DO MARECHAL");
            _briefingHeader.style.fontSize = 20;
            _briefingHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            _briefingHeader.style.color = new Color(1.00f, 0.86f, 0.38f);
            _briefingPanel.Add(_briefingHeader);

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
            _briefingPanel.Add(_briefingEnemyRadar);

            var formRow = new VisualElement();
            formRow.style.flexDirection = FlexDirection.Row;
            formRow.style.marginTop = 12;
            _briefingPanel.Add(formRow);

            _formSpearBtn = CreateBtn("LANÇA (+15% ATK)", new Color(0.10f, 0.18f, 0.30f));
            _formPhalanxBtn = CreateBtn("MURALHA (+20% DEF/ESC.)", new Color(0.10f, 0.18f, 0.30f));
            _formFlankBtn = CreateBtn("FLANCO (QUEBRA RETAGUARDA)", new Color(0.10f, 0.18f, 0.30f));
            _formSpearBtn.style.flexGrow = 1; _formSpearBtn.style.marginRight = 8;
            _formPhalanxBtn.style.flexGrow = 1; _formPhalanxBtn.style.marginRight = 8;
            _formFlankBtn.style.flexGrow = 1;
            _formSpearBtn.clicked += () => { _session?.ActiveOrbitalBattle?.SetPlayerFormation(OrbitalFleetFormation.Spearhead); _lastBriefingSig = null; RefreshNow(); };
            _formPhalanxBtn.clicked += () => { _session?.ActiveOrbitalBattle?.SetPlayerFormation(OrbitalFleetFormation.Phalanx); _lastBriefingSig = null; RefreshNow(); };
            _formFlankBtn.clicked += () => { _session?.ActiveOrbitalBattle?.SetPlayerFormation(OrbitalFleetFormation.Flank); _lastBriefingSig = null; RefreshNow(); };
            formRow.Add(_formSpearBtn);
            formRow.Add(_formPhalanxBtn);
            formRow.Add(_formFlankBtn);

            var permadeathWarn = new Label("ATENÇÃO (PERMADEATH): Nave destruída é perdida para sempre. Naves sobreviventes mantêm exatamente o HP restante e ganham Veterania!");
            permadeathWarn.style.fontSize = 11;
            permadeathWarn.style.marginTop = 10;
            permadeathWarn.style.color = new Color(1.00f, 0.72f, 0.38f);
            _briefingPanel.Add(permadeathWarn);

            _briefingFleetList = new ScrollView(ScrollViewMode.Vertical);
            _briefingFleetList.style.flexGrow = 1;
            _briefingFleetList.style.marginTop = 8;
            _briefingPanel.Add(_briefingFleetList);

            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.marginTop = 12;
            _briefingPanel.Add(footer);

            _repairFlagshipBtn = CreateBtn("REPARAR NAVE-MÃE", new Color(0.54f, 0.32f, 0.12f, 0.96f));
            _repairFlagshipBtn.style.height = 40;
            _repairFlagshipBtn.style.marginRight = 10;
            _repairFlagshipBtn.clicked += () =>
            {
                var res = _session.RepairFlagshipStructuralDamage();
                _onToast?.Invoke(res.Message);
                _lastBriefingSig = null;
                RefreshNow();
            };
            footer.Add(_repairFlagshipBtn);

            _startBattleBtn = CreateBtn("INICIAR COMBATE CÓSMICO", new Color(0.14f, 0.58f, 0.42f, 0.98f));
            _startBattleBtn.style.height = 42;
            _startBattleBtn.style.minWidth = 260;
            _startBattleBtn.clicked += () =>
            {
                var res = _session.StartOrbitalSimulation3D();
                _onToast?.Invoke(res.Message);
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
            Color smRim = new Color(0.18f, 0.88f, 1.00f, 0.55f);
            _slowMoBorderTint.style.borderTopWidth = 5; _slowMoBorderTint.style.borderBottomWidth = 5;
            _slowMoBorderTint.style.borderLeftWidth = 5; _slowMoBorderTint.style.borderRightWidth = 5;
            _slowMoBorderTint.style.borderTopColor = smRim; _slowMoBorderTint.style.borderBottomColor = smRim;
            _slowMoBorderTint.style.borderLeftColor = smRim; _slowMoBorderTint.style.borderRightColor = smRim;
            _slowMoBorderTint.style.display = DisplayStyle.None;
            _combatRoot.Add(_slowMoBorderTint);

            // Top-Left: Flagship + Quantum Energy + SlowMo + Retreat
            var topLeft = CreateGlass();
            topLeft.style.position = Position.Absolute;
            topLeft.style.top = 16; topLeft.style.left = 18;
            topLeft.style.width = 430;
            topLeft.style.paddingLeft = 14; topLeft.style.paddingRight = 14; topLeft.style.paddingTop = 10; topLeft.style.paddingBottom = 10;
            _combatRoot.Add(topLeft);

            _flagshipHpLabel = new Label("NAVE-MÃE");
            _flagshipHpLabel.style.fontSize = 13;
            _flagshipHpLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _flagshipHpLabel.style.color = new Color(1.00f, 0.86f, 0.36f);
            topLeft.Add(_flagshipHpLabel);

            _quantumEnergyLabel = new Label("ENERGIA QUÂNTICA: 40/100");
            _quantumEnergyLabel.style.fontSize = 12;
            _quantumEnergyLabel.style.marginTop = 4;
            _quantumEnergyLabel.style.color = new Color(0.45f, 0.94f, 1.00f);
            topLeft.Add(_quantumEnergyLabel);

            var qeBg = new VisualElement();
            qeBg.style.height = 8; qeBg.style.marginTop = 4;
            qeBg.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f);
            topLeft.Add(qeBg);
            _quantumFill = new VisualElement();
            _quantumFill.style.height = 8;
            _quantumFill.style.backgroundColor = new Color(0.22f, 0.90f, 1.00f);
            qeBg.Add(_quantumFill);

            var ctrlRow = new VisualElement();
            ctrlRow.style.flexDirection = FlexDirection.Row;
            ctrlRow.style.marginTop = 8;
            topLeft.Add(ctrlRow);

            _slowMoBtn = CreateBtn("[ESPAÇO] CÂMERA LENTA (0.25x)", new Color(0.12f, 0.22f, 0.38f));
            _slowMoBtn.style.flexGrow = 1; _slowMoBtn.style.marginRight = 6;
            _slowMoBtn.clicked += () => { _session?.ActiveOrbitalBattle?.ToggleTacticalSlowMo(); RefreshNow(); };
            ctrlRow.Add(_slowMoBtn);

            _retreatBtn = CreateBtn("RETIRADA TÁTICA (3s)", new Color(0.42f, 0.16f, 0.22f));
            _retreatBtn.clicked += () =>
            {
                if (_session?.ActiveOrbitalBattle != null)
                {
                    _session.ActiveOrbitalBattle.StartManualRetreat(out string msg);
                    _onToast?.Invoke(msg);
                    RefreshNow();
                }
            };
            ctrlRow.Add(_retreatBtn);

            // Top-Center: Diretor de Órbita (Telegrafia 3.5s / Evento Ativo)
            var evWrap = new VisualElement();
            evWrap.pickingMode = PickingMode.Ignore;
            evWrap.style.position = Position.Absolute;
            evWrap.style.top = 16; evWrap.style.left = 466; evWrap.style.right = 340;
            evWrap.style.alignItems = Align.Center;
            _combatRoot.Add(evWrap);

            _eventBanner = CreateGlass();
            _eventBanner.pickingMode = PickingMode.Ignore;
            _eventBanner.style.width = Length.Percent(100);
            _eventBanner.style.paddingLeft = 14; _eventBanner.style.paddingRight = 14; _eventBanner.style.paddingTop = 8; _eventBanner.style.paddingBottom = 8;
            Color warnRim = new Color(1.00f, 0.76f, 0.22f, 0.96f);
            _eventBanner.style.borderTopColor = warnRim; _eventBanner.style.borderBottomColor = warnRim;
            _eventBanner.style.borderLeftColor = warnRim; _eventBanner.style.borderRightColor = warnRim;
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
            evBarBg.style.height = 5; evBarBg.style.marginTop = 5; evBarBg.style.backgroundColor = new Color(0.10f, 0.10f, 0.16f);
            _eventBanner.Add(evBarBg);
            _eventProgressFill = new VisualElement();
            _eventProgressFill.style.height = 5;
            evBarBg.Add(_eventProgressFill);

            // Right: Enemy Focus Targets & Boss Destructible Parts (oculto no Apagão Iônico!)
            _targetPanel = CreateGlass();
            _targetPanel.style.position = Position.Absolute;
            _targetPanel.style.top = 16; _targetPanel.style.right = 18;
            _targetPanel.style.width = 310; _targetPanel.style.height = 440;
            _targetPanel.style.paddingLeft = 12; _targetPanel.style.paddingRight = 12; _targetPanel.style.paddingTop = 10; _targetPanel.style.paddingBottom = 10;
            _combatRoot.Add(_targetPanel);

            var tTitle = new Label("ALVOS INIMIGOS (FOCO DE ALVO)");
            tTitle.style.fontSize = 12; tTitle.style.unityFontStyleAndWeight = FontStyle.Bold; tTitle.style.color = new Color(1.00f, 0.72f, 0.42f);
            _targetPanel.Add(tTitle);

            _blackoutWarningLabel = new Label("⚠ APAGÃO IÔNICO DE TELEMETRIA!\nSensores inimigos fora do ar.\nLeia faíscas de dano no casco e brilho de carga nos canhões 3D!");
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

            _bossShieldPartBtn = CreateBtn("ESCUDO", new Color(0.14f, 0.36f, 0.56f));
            _bossTurretPartBtn = CreateBtn("TORRETAS", new Color(0.46f, 0.24f, 0.14f));
            _bossCorePartBtn = CreateBtn("NÚCLEO", new Color(0.56f, 0.16f, 0.46f));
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

            // Bottom-Center: 3 Posturas (Q/W/E) + 4 Habilidades ([1..4]) — ZERO BOTÃO SKIP!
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
                var b = CreateBtn("", new Color(0.08f, 0.14f, 0.24f));
                b.style.width = 216; b.style.height = 42;
                if (i < 2) b.style.marginRight = 8;
                b.clicked += () =>
                {
                    if (_session?.ActiveOrbitalBattle != null)
                    {
                        _session.ActiveOrbitalBattle.TrySetPosture(p, out string msg);
                        _onToast?.Invoke(msg);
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
                        _onToast?.Invoke(msg);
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
            _resultPanel.style.left = Length.Percent(24);
            _resultPanel.style.right = Length.Percent(24);
            _resultPanel.style.top = Length.Percent(28);
            _resultPanel.style.paddingLeft = 28; _resultPanel.style.paddingRight = 28;
            _resultPanel.style.paddingTop = 22; _resultPanel.style.paddingBottom = 22;
            _resultPanel.style.alignItems = Align.Center;
            _container.Add(_resultPanel);

            _resultTitle = new Label("RESULTADO");
            _resultTitle.style.fontSize = 22; _resultTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _resultPanel.Add(_resultTitle);

            _resultBody = new Label();
            _resultBody.style.fontSize = 14; _resultBody.style.marginTop = 12; _resultBody.style.color = Color.white;
            _resultBody.style.unityTextAlign = TextAnchor.MiddleCenter;
            _resultPanel.Add(_resultBody);

            _resultConfirmBtn = CreateBtn("CONFIRMAR E PROSSEGUIR", new Color(0.14f, 0.56f, 0.40f, 0.98f));
            _resultConfirmBtn.style.height = 42; _resultConfirmBtn.style.minWidth = 260; _resultConfirmBtn.style.marginTop = 18;
            _resultConfirmBtn.clicked += () => _onConfirmEnd?.Invoke();
            _resultPanel.Add(_resultConfirmBtn);
        }

        private static VisualElement CreateGlass()
        {
            var el = new VisualElement();
            el.style.backgroundColor = new Color(0.03f, 0.06f, 0.13f, 0.92f);
            el.style.borderTopWidth = 1.5f; el.style.borderBottomWidth = 1.5f;
            el.style.borderLeftWidth = 1.5f; el.style.borderRightWidth = 1.5f;
            Color rim = new Color(0.24f, 0.78f, 0.96f, 0.82f);
            el.style.borderTopColor = rim; el.style.borderBottomColor = rim;
            el.style.borderLeftColor = rim; el.style.borderRightColor = rim;
            el.style.borderTopLeftRadius = 10; el.style.borderTopRightRadius = 10;
            el.style.borderBottomLeftRadius = 10; el.style.borderBottomRightRadius = 10;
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
            btn.style.borderTopLeftRadius = 6; btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6; btn.style.borderBottomRightRadius = 6;
            btn.style.borderTopWidth = 1f; btn.style.borderBottomWidth = 1f;
            btn.style.borderLeftWidth = 1f; btn.style.borderRightWidth = 1f;
            Color bCol = new Color(0.45f, 0.88f, 1.00f, 0.72f);
            btn.style.borderTopColor = bCol; btn.style.borderBottomColor = bCol;
            btn.style.borderLeftColor = bCol; btn.style.borderRightColor = bCol;
            return btn;
        }
    }
}
