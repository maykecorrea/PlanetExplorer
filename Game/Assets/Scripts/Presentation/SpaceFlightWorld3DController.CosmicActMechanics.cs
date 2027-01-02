using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Resumo estruturado exibido pelo modal de Vitória/Derrota dos Atos Cósmicos II–X.</summary>
    public sealed class CosmicActCompletionSummary
    {
        public string ActId = "";
        public int ActNumber;
        public string CodeLabel = "";
        public string TitlePt = "";
        public string TitleEn = "";
        public bool Victory;
        public string RevealedPlanetId = "";
        public string RevealedPlanetNamePt = "";
        public string RevealedPlanetNameEn = "";
        public string MechanicBadge = "";
        public string MechanicSummary = "";
        public int PlayerKills;
        public float ObjectiveIntegrity01 = 1f;
        public float DurationSeconds;
        public CosmicStoryCompletionResult CompletionResult;
        public string Message = "";
    }

    /// <summary>
    /// Execução 3D das mecânicas exclusivas dos Atos Cósmicos II–X (reutilizando malhas/naves/VFX existentes,
    /// com ZERO Rigidbody, ZERO MeshCollider e ZERO texturas/modelos novos):
    /// - Ato II: 3 Pilones Relé de Escudo (DR 75% até destruídos)
    /// - Ato III: 3 Baterias de Cerco + timer de sobrecarga
    /// - Ato IV: Poços Gravitacionais / Pulsos Crono (aviso + dreno sem Turbo)
    /// - Ato V: Arca Planetária Aliada (HP/Escudo próprios)
    /// - Ato VI: Devorador de Mundos em 3 fases (100%/65%/30%) + escudo regen + enxame
    /// - Ato VII: 3 Portais de Fenda Dimensional + Minas Gravitacionais
    /// - Ato VIII: Alas de Polaridade Dual (Solar / Sombra alternando a cada 18s)
    /// - Ato IX: 3 Cargueiros Civis (180 Refugiados) + Rajadas EMP Iônicas periódicas + Encouraçado Imperial
    /// - Ato X: Esquadrões dos 10 Heróis + Cidadela de Estase de Malakor (3 fases + Ondas de Estase vs [F1])
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public CosmicActMechanicRuntimeState ActiveCosmicMechanicState { get; private set; }
        public string ActiveCosmicMechanicBadge { get; private set; } = "";
        public string ActiveCosmicMechanicObjectiveText { get; private set; } = "";
        public string ActiveCosmicMechanicHazardAlert { get; private set; } = "";
        public bool IsCosmicEmpWarningActive { get; private set; }
        public bool IsCosmicChronoPulseWarningActive { get; private set; }
        public CosmicActCompletionSummary LastCompletedCosmicActSummary { get; private set; }

        public event Action<CosmicActCompletionSummary> OnCosmicActSummaryReady;

        private sealed class CosmicSubObjectiveNode
        {
            public string KindTag; // "relay" | "battery" | "portal" | "mine" | "freighter"
            public string LabelPt;
            public string LabelEn;
            public GameObject Root;
            public Transform SpinPart;
            public Vector3 LocalPos;
            public float HitRadius;
            public float Hp;
            public float MaxHp;
            public float Shield;
            public float MaxShield;
            public bool Alive = true;
            public float PulseTimer;
            public Material OwnedMat;
            public Material RingMat;
            public List<ShipThrusterVfxRig> ThrusterRigs;
        }

        private Transform _cosmicMechRoot;
        private readonly List<CosmicSubObjectiveNode> _cosmicSubObjectives = new List<CosmicSubObjectiveNode>(12);
        private readonly List<CosmicSubObjectiveNode> _cosmicGravityMines = new List<CosmicSubObjectiveNode>(12);
        private readonly List<CosmicSubObjectiveNode> _cosmicFreighters = new List<CosmicSubObjectiveNode>(4);
        private readonly List<Material> _cosmicMechOwnedMaterials = new List<Material>(24);
        private GameObject _cosmicPolarityBeaconGo;
        private Material _cosmicPolarityBeaconMat;
        private float _cosmicMechStartElapsed;
        private float _cosmicSubFireCooldown;
        private float _cosmicLinkBeamTimer;
        private float _cosmicHazardFxTimer;
        private const float SiegeBatteryTelegraphSeconds = 1.8f;
        private int _cosmicLastSwarmWaveCount;
        private bool _cosmicLastBossFocusCounterNotified;
        private bool _siegeBatteryBarragePending;
        private float _siegeBatteryTelegraphRemaining;
        private int _siegeBatteryTelegraphCycle;
        private EnemyShipSkillDef _siegeBatteryTelegraphSkill;

        private void InitializeCosmicActMechanics(CosmicStoryActDefinition act, Vector3 arenaCenterLocal)
        {
            ClearCosmicActMechanics();
            if (act == null) return;

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            ActiveCosmicMechanicState = CosmicActMechanicsRules.CreateRuntimeState(act.ActId);
            ActiveCosmicMechanicBadge = CosmicActMechanicsRules.GetBadgeLabel(act.ActId, lang);
            ActiveCosmicMechanicObjectiveText = CosmicActMechanicsRules.GetSubObjectiveProgressLabel(ActiveCosmicMechanicState, lang);
            ActiveCosmicMechanicHazardAlert = "";
            IsCosmicEmpWarningActive = false;
            IsCosmicChronoPulseWarningActive = false;
            _cosmicMechStartElapsed = 0f;
            _cosmicSubFireCooldown = 0f;
            _cosmicLinkBeamTimer = 0f;
            _cosmicHazardFxTimer = 0f;
            _cosmicLastSwarmWaveCount = 0;
            _cosmicLastBossFocusCounterNotified = false;
            _siegeBatteryBarragePending = false;
            _siegeBatteryTelegraphRemaining = 0f;
            _siegeBatteryTelegraphCycle = 0;
            _siegeBatteryTelegraphSkill = null;

            if (_worldRoot == null) return;
            var rootGo = new GameObject("CosmicActMechanicsRoot");
            _cosmicMechRoot = rootGo.transform;
            _cosmicMechRoot.SetParent(_worldRoot, false);
            _cosmicMechRoot.localPosition = Vector3.zero;

            var kind = ActiveCosmicMechanicState.Kind;
            switch (kind)
            {
                case CosmicActMechanicKind.ShieldRelayPylons:
                    SpawnOrbitalSubObjectives(
                        arenaCenterLocal,
                        count: 3,
                        radius: 235f,
                        elevOffset: 24f,
                        hitRadius: 22f,
                        maxHp: 580f,
                        kindTag: "relay",
                        labelPt: "Pilone Relé de Escudo",
                        labelEn: "Shield Relay Pylon",
                        coreColor: new Color(0.24f, 0.90f, 1.00f, 0.96f),
                        ringColor: new Color(1.00f, 0.84f, 0.34f, 0.82f),
                        propResourcePath: "Models/SpaceProps/space_starmap_route_pylon",
                        propScale: Vector3.one * 8.5f);
                    break;

                case CosmicActMechanicKind.OrbitalSiegeBatteries:
                    SpawnOrbitalSubObjectives(
                        arenaCenterLocal,
                        count: 3,
                        radius: 270f,
                        elevOffset: 30f,
                        hitRadius: 24f,
                        maxHp: 640f,
                        kindTag: "battery",
                        labelPt: "Bateria de Cerco Orbital",
                        labelEn: "Orbital Siege Battery",
                        coreColor: new Color(1.00f, 0.44f, 0.20f, 0.96f),
                        ringColor: new Color(1.00f, 0.80f, 0.22f, 0.84f),
                        propResourcePath: "Models/SpaceProps/space_orbital_turret",
                        propScale: Vector3.one * 8.0f);
                    break;

                case CosmicActMechanicKind.RiftPortalsAndGravityMines:
                    SpawnOrbitalSubObjectives(
                        arenaCenterLocal,
                        count: 3,
                        radius: 280f,
                        elevOffset: 18f,
                        hitRadius: 26f,
                        maxHp: 700f,
                        kindTag: "portal",
                        labelPt: "Portal de Fenda Dimensional",
                        labelEn: "Dimensional Rift Portal",
                        coreColor: new Color(0.74f, 0.26f, 1.00f, 0.95f),
                        ringColor: new Color(1.00f, 0.30f, 0.64f, 0.86f),
                        propResourcePath: "Models/SpaceProps/space_quantum_siphon",
                        propScale: Vector3.one * 9.0f);
                    SpawnGravityMinesCluster(arenaCenterLocal, count: 6, minRad: 135f, maxRad: 365f);
                    break;

                case CosmicActMechanicKind.DualPolarityWings:
                    SpawnPolarityWingSubObjectives(arenaCenterLocal);
                    SpawnPolarityIndicator(arenaCenterLocal + new Vector3(0f, 64f, 260f));
                    break;

                case CosmicActMechanicKind.CivilianFreightersAndEmpStorm:
                    SpawnCivilianFreighterConvoy(arenaCenterLocal);
                    break;

                case CosmicActMechanicKind.TenHeroesCitadelStasis:
                    SpawnUniqueRingWaveVfx(SpaceOriginOffset + arenaCenterLocal, new Color(1.00f, 0.86f, 0.34f), 20f, 190f, 1.35f);
                    break;
            }
        }

        private void ClearCosmicActMechanics()
        {
            CancelAllEnemyShipTelegraphs();
            _cosmicSubObjectives.Clear();
            _cosmicGravityMines.Clear();
            for (int i = 0; i < _cosmicFreighters.Count; i++)
                DestroyCosmicNodeThrusters(_cosmicFreighters[i]);
            _cosmicFreighters.Clear();
            for (int i = 0; i < _cosmicMechOwnedMaterials.Count; i++)
                SafeDestroy(_cosmicMechOwnedMaterials[i]);
            _cosmicMechOwnedMaterials.Clear();
            _cosmicPolarityBeaconGo = null;
            _cosmicPolarityBeaconMat = null;
            if (_cosmicMechRoot != null)
            {
                SafeDestroy(_cosmicMechRoot.gameObject);
                _cosmicMechRoot = null;
            }
            ActiveCosmicMechanicState = null;
            ActiveCosmicMechanicBadge = "";
            ActiveCosmicMechanicObjectiveText = "";
            ActiveCosmicMechanicHazardAlert = "";
            IsCosmicEmpWarningActive = false;
            IsCosmicChronoPulseWarningActive = false;
            _siegeBatteryBarragePending = false;
            _siegeBatteryTelegraphRemaining = 0f;
            _siegeBatteryTelegraphCycle = 0;
            _siegeBatteryTelegraphSkill = null;
        }

        private void TickCosmicActMechanics(float dt)
        {
            if (ActiveCosmicMechanicState == null || ActiveCosmicStoryAct == null || CosmicStoryBattleResolved)
                return;
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying)
                return;

            var state = ActiveCosmicMechanicState;
            var spec = CosmicActMechanicsRules.GetSpec(state.ActId);
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            bool pt = LocalizationCatalog.IsPortuguese(lang);
            _cosmicMechStartElapsed += dt;

            bool isBoosting = PhysicsWorld?.Ship != null
                && (CombatState.IsWarpSurgeActive || ActiveUniqueSkills.BonusSpeedMult > 1.08f || _thrusterBoostBlend > 0.45f);
            bool isFocusFire = _fleetEngine != null && _fleetEngine.CurrentOrder == SpaceFleetTacticalOrder.FocusTarget_F1;

            var tick = CosmicActMechanicsRules.AdvanceTimers(state, dt, isBoosting, isFocusFire, lang);

            // Atualiza alertas específicos para HUD
            IsCosmicEmpWarningActive = state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm
                && (state.IsHazardWarningActive || state.IsHazardActive);
            IsCosmicChronoPulseWarningActive = state.Kind == CosmicActMechanicKind.GravityWellsAndChronoPulses
                && (state.IsHazardWarningActive || state.IsHazardActive);

            if (tick.HazardWarningStarted && !string.IsNullOrEmpty(tick.HudAlertMessage))
            {
                ActiveCosmicMechanicHazardAlert = tick.HudAlertMessage;
                PushCommanderRadio(TLocal("ALERTA TÁTICO", "TACTICAL ALERT"), tick.HudAlertMessage, "#FFB838", 4.5f);
            }
            if (tick.PolaritySwapped && !string.IsNullOrEmpty(tick.HudAlertMessage))
            {
                ActiveCosmicMechanicHazardAlert = tick.HudAlertMessage;
                PushCommanderRadio(TLocal("SENSOR DE POLARIDADE", "POLARITY SENSOR"), tick.HudAlertMessage,
                    state.ActivePolarity == PolarityShieldMode.Solar ? "#FFD858" : "#A864FF", 4.5f);
                UpdatePolarityIndicatorVisual();
            }
            if (tick.FocusFireCounterWindowOpened && !string.IsNullOrEmpty(tick.HudAlertMessage))
            {
                ActiveCosmicMechanicHazardAlert = tick.HudAlertMessage;
                PushCommanderRadio(TLocal("ALERTA ESTASE", "STASIS ALERT"), tick.HudAlertMessage, "#FF4B7E", 5.5f);
                _cosmicLastBossFocusCounterNotified = false;
            }
            if (state.StasisWavesCountered > 0 && !_cosmicLastBossFocusCounterNotified && !state.IsFocusFireCounterWindowOpen)
            {
                _cosmicLastBossFocusCounterNotified = true;
                ActiveCosmicMechanicHazardAlert = TLocal("Onda de Estase rompida com [F1]!", "Stasis Wave shattered with [F1]!");
                if (_shipRoot != null)
                    SpawnUniqueRingWaveVfx(_shipRoot.transform.position, new Color(1.00f, 0.88f, 0.34f), 8f, 120f, 0.9f);
            }
            if (_siegeBatteryBarragePending)
            {
                bool anyBatteryAlive = false;
                for (int i = 0; i < _cosmicSubObjectives.Count; i++)
                {
                    var node = _cosmicSubObjectives[i];
                    if (node != null && node.Alive)
                    {
                        anyBatteryAlive = true;
                        break;
                    }
                }

                if (!anyBatteryAlive)
                {
                    _siegeBatteryBarragePending = false;
                    _siegeBatteryTelegraphRemaining = 0f;
                    _siegeBatteryTelegraphSkill = null;
                    CancelAllEnemyShipTelegraphs();
                    ActiveCosmicMechanicHazardAlert = TLocal(
                        "Sobrecarga cancelada! Todas as baterias neutralizadas.",
                        "Overload cancelled! All batteries neutralized.");
                }
                else
                {
                    _siegeBatteryTelegraphRemaining -= dt;
                    if (_siegeBatteryTelegraphRemaining <= 0f)
                        ExecutePendingSiegeBatteryOverloadBarrage();
                }
            }
            if (tick.OverloadTriggered)
            {
                ActiveCosmicMechanicHazardAlert = tick.HudAlertMessage;
                FireSiegeBatteryOverloadBarrage();
            }
            bool drainProtected = InvulnerabilityGuard.IsInvulnerable
                || CombatState == null
                || CombatState.IsDamageImmune
                || ActiveUniqueSkills.PhaseInvulnerableActive
                || _spawnGraceTimer > 0f
                || (PhysicsWorld?.Ship != null && PhysicsWorld.Ship.WarpActive);
            if (tick.DrainToApplyThisTick > 0f && !drainProtected)
            {
                if (state.Kind == CosmicActMechanicKind.GravityWellsAndChronoPulses)
                {
                    CombatState.CurrentAttackEnergy = Mathf.Max(0f, CombatState.CurrentAttackEnergy - tick.DrainToApplyThisTick);
                    CombatState.CurrentShieldHp = Mathf.Max(0f, CombatState.CurrentShieldHp - tick.DrainToApplyThisTick * 0.45f);
                }
                else if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                {
                    CombatState.CurrentAttackEnergy = Mathf.Max(0f, CombatState.CurrentAttackEnergy - tick.DrainToApplyThisTick * 0.7f);
                    CombatState.CurrentShieldHp = Mathf.Max(0f, CombatState.CurrentShieldHp - tick.DrainToApplyThisTick * 0.85f);
                }
            }
            if (tick.HazardEnded && !state.IsFocusFireCounterWindowOpen && !state.IsHazardWarningActive)
            {
                ActiveCosmicMechanicHazardAlert = "";
            }

            // Efeitos visuais periódicos dos perigos ativos
            _cosmicHazardFxTimer -= dt;
            if (state.IsHazardActive && _cosmicHazardFxTimer <= 0f)
            {
                _cosmicHazardFxTimer = 0.95f;
                Vector3 centerW = SpaceOriginOffset + (_shipRoot != null ? _shipRoot.transform.position - SpaceOriginOffset : _storyArenaCenterLocal);
                if (state.Kind == CosmicActMechanicKind.GravityWellsAndChronoPulses)
                    SpawnUniqueRingWaveVfx(centerW, new Color(0.68f, 0.30f, 1.00f), 110f, 18f, 0.85f);
                else if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                    SpawnUniqueRingWaveVfx(centerW, new Color(0.24f, 0.86f, 1.00f), 16f, 165f, 0.85f);
                else if (state.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
                    SpawnUniqueRingWaveVfx(centerW, new Color(0.95f, 0.24f, 0.56f), 140f, 22f, 0.90f);
            }

            // Ato VI: convocar enxame quando o Devorador atravessa fase 65%/30%
            if (state.Kind == CosmicActMechanicKind.WorldEaterThreePhases && state.SwarmWavesRequested > _cosmicLastSwarmWaveCount)
            {
                _cosmicLastSwarmWaveCount = state.SwarmWavesRequested;
                SpawnWorldEaterSwarmWave();
            }

            // Ato VIII: mantém alas Solar/Sombra alinhadas ao chefe ao vivo (sem vazar polaridade global de arma!)
            if (state.Kind == CosmicActMechanicKind.DualPolarityWings)
                AlignPolarityWingSubObjectivesToBoss();

            // Atualiza rotação e interação com armas/bolas do jogador para sub-objetivos (Pilones, Baterias, Portais, Alas)
            TickSubObjectiveNodes(dt, state);
            TickGravityMines(dt, state);
            TickCivilianFreighters(dt, state);
            SyncBossMechanicsAndDamageReduction(state);

            // Sincroniza barras de objetivo protegido (Ato I, Ato V, Ato IX)
            if (spec.ProtectObjective && state.Kind != CosmicActMechanicKind.MothershipDefense)
            {
                if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm
                    || state.Kind == CosmicActMechanicKind.PlanetaryArkEscort)
                {
                    MothershipDefenseMaxHp = Mathf.Max(1f, state.ProtectedObjectiveMaxHp);
                    MothershipDefenseMaxShield = Mathf.Max(1f, state.ProtectedObjectiveMaxShield);
                    MothershipDefenseHp = state.ProtectedObjectiveHp;
                    MothershipDefenseShield = state.ProtectedObjectiveShield;
                }
            }

            // Atualiza rótulo em tempo real pro HUD
            ActiveCosmicMechanicBadge = CosmicActMechanicsRules.GetBadgeLabel(state.ActId, lang);
            ActiveCosmicMechanicObjectiveText = BuildLiveMechanicObjectiveText(state, spec, pt);
        }

        private string BuildLiveMechanicObjectiveText(CosmicActMechanicRuntimeState state, CosmicActMechanicSpec spec, bool pt)
        {
            string baseText = CosmicActMechanicsRules.GetSubObjectiveProgressLabel(state, pt);
            if (state.Kind == CosmicActMechanicKind.ShieldRelayPylons && state.SubObjectivesAlive > 0)
                return baseText + (pt ? " | Escudo Boss -75% dano" : " | Boss Shield -75% dmg");
            if (state.Kind == CosmicActMechanicKind.OrbitalSiegeBatteries && state.SubObjectivesAlive > 0)
            {
                float rem = Mathf.Max(0f, spec.PeriodicHazardIntervalSeconds - state.HazardTimerSeconds);
                return baseText + (pt ? $" | Sobrecarga em {rem:0}s" : $" | Overload in {rem:0}s");
            }
            if (state.Kind == CosmicActMechanicKind.GravityWellsAndChronoPulses)
            {
                float rem = Mathf.Max(0f, spec.PeriodicHazardIntervalSeconds - state.HazardTimerSeconds);
                return state.IsHazardActive
                    ? (pt ? "PULSO CRONO ATIVO: Acione TURBO!" : "CHRONO PULSE ACTIVE: Use TURBO!")
                    : (pt ? $"Pulso Crono em {rem:0}s" : $"Chrono Pulse in {rem:0}s");
            }
            if (state.Kind == CosmicActMechanicKind.DualPolarityWings)
            {
                string counter = state.ActivePolarity == PolarityShieldMode.Solar
                    ? (pt ? "Use Mísseis/Feixe (Sombra)" : "Use Missiles/Beam (Shadow)")
                    : (pt ? "Use Lasers (Solar)" : "Use Lasers (Solar)");
                return $"{baseText} | {counter}";
            }
            if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
            {
                float rem = Mathf.Max(0f, spec.PeriodicHazardIntervalSeconds - state.HazardTimerSeconds);
                string emp = state.IsHazardActive
                    ? (pt ? "EMP ATIVO!" : "EMP ACTIVE!")
                    : (pt ? $"EMP em {rem:0}s" : $"EMP in {rem:0}s");
                return $"{baseText} | Abates {CosmicStoryPlayerKills}/{CosmicStoryPlayerKillsRequired} | {emp}";
            }
            if (state.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis && state.IsFocusFireCounterWindowOpen)
            {
                return baseText + (pt ? " | Pressione [F1]!" : " | Press [F1]!");
            }
            return baseText;
        }

        private void SpawnOrbitalSubObjectives(
            Vector3 arenaCenterLocal,
            int count,
            float radius,
            float elevOffset,
            float hitRadius,
            float maxHp,
            string kindTag,
            string labelPt,
            string labelEn,
            Color coreColor,
            Color ringColor,
            string propResourcePath,
            Vector3 propScale)
        {
            if (_cosmicMechRoot == null) return;
            for (int i = 0; i < count; i++)
            {
                float ang = i * (Mathf.PI * 2f / Math.Max(1, count)) + 0.45f;
                Vector3 localPos = arenaCenterLocal + new Vector3(Mathf.Cos(ang) * radius, elevOffset + ((i % 2) * 16f - 8f), Mathf.Sin(ang) * radius + 160f);

                var nodeGo = new GameObject($"CosmicSub_{kindTag}_{i + 1}");
                nodeGo.transform.SetParent(_cosmicMechRoot, false);
                nodeGo.transform.localPosition = localPos;

                var core = InstantiateCosmicMechProp(propResourcePath, "CoreVisual", nodeGo.transform, propScale, fallbackTint: coreColor);
                var halo = InstantiateCosmicMechProp("Models/SpaceProps/space_starmap_warp_ring", "HaloRing", nodeGo.transform, new Vector3(hitRadius * 1.1f, 0.75f, hitRadius * 1.1f));
                Material ringMat = CreateCosmicHoloRingMaterial(ringColor, alpha: 0.80f, emissionPower: 2.5f);
                ApplyMaterialToAllRenderers(halo, ringMat);

                _cosmicSubObjectives.Add(new CosmicSubObjectiveNode
                {
                    KindTag = kindTag,
                    LabelPt = $"{labelPt} {i + 1}",
                    LabelEn = $"{labelEn} {i + 1}",
                    Root = nodeGo,
                    SpinPart = halo != null ? halo.transform : (core != null ? core.transform : nodeGo.transform),
                    LocalPos = localPos,
                    HitRadius = hitRadius,
                    Hp = maxHp,
                    MaxHp = maxHp,
                    Alive = true,
                    RingMat = ringMat
                });
            }
        }

        private void SpawnPolarityWingSubObjectives(Vector3 arenaCenterLocal)
        {
            if (_cosmicMechRoot == null) return;
            string[] tags = { "wing_solar", "wing_shadow" };
            string[] labelsPt = { "Ala de Polaridade Solar", "Ala de Polaridade Sombra" };
            string[] labelsEn = { "Solar Polarity Wing", "Shadow Polarity Wing" };
            Vector3[] offsets = { new Vector3(-165f, 18f, 380f), new Vector3(165f, 18f, 380f) };
            Color[] colors = { new Color(1.00f, 0.82f, 0.24f, 0.92f), new Color(0.68f, 0.30f, 1.00f, 0.92f) };

            for (int i = 0; i < 2; i++)
            {
                Vector3 localPos = arenaCenterLocal + offsets[i];
                var nodeGo = new GameObject($"CosmicSub_{tags[i]}");
                nodeGo.transform.SetParent(_cosmicMechRoot, false);
                nodeGo.transform.localPosition = localPos;

                InstantiateCosmicMechProp("Models/SpaceProps/space_colony_beacon", "CoreVisual", nodeGo.transform, Vector3.one * 7.5f, fallbackTint: colors[i]);
                var halo = InstantiateCosmicMechProp("Models/SpaceProps/space_starmap_warp_ring", "HaloRing", nodeGo.transform, new Vector3(24f, 0.7f, 24f));
                Material ringMat = CreateCosmicHoloRingMaterial(colors[i], alpha: 0.82f, emissionPower: 2.6f);
                ApplyMaterialToAllRenderers(halo, ringMat);

                _cosmicSubObjectives.Add(new CosmicSubObjectiveNode
                {
                    KindTag = tags[i],
                    LabelPt = labelsPt[i],
                    LabelEn = labelsEn[i],
                    Root = nodeGo,
                    SpinPart = halo != null ? halo.transform : nodeGo.transform,
                    LocalPos = localPos,
                    HitRadius = 22f,
                    Hp = 750f,
                    MaxHp = 750f,
                    Alive = true,
                    RingMat = ringMat
                });
            }
            UpdatePolarityIndicatorVisual();
        }

        private void AlignPolarityWingSubObjectivesToBoss()
        {
            if (_fleetEngine == null || _storyBossAgentIndices.Count == 0) return;
            int bIdx = _storyBossAgentIndices[0];
            if (bIdx < 0 || bIdx >= _fleetEngine.AgentCount) return;
            var agents = _fleetEngine.CurrentAgents;
            if (agents == null || bIdx >= agents.Length || agents[bIdx].Alive == 0) return;

            var ba = agents[bIdx];
            Vector3 bossLocal = new Vector3(ba.Position.X, ba.Position.Y, ba.Position.Z);
            Vector3 bossFwd = new Vector3(ba.Forward.X, ba.Forward.Y, ba.Forward.Z);
            if (bossFwd.sqrMagnitude < 0.001f) bossFwd = Vector3.forward;
            else bossFwd.Normalize();
            Vector3 bossRight = Vector3.Cross(Vector3.up, bossFwd);
            if (bossRight.sqrMagnitude < 0.001f) bossRight = Vector3.right;
            else bossRight.Normalize();

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node == null || !node.Alive || node.Root == null) continue;
                float side = node.KindTag == "wing_solar" ? -1f : (node.KindTag == "wing_shadow" ? 1f : 0f);
                if (Mathf.Abs(side) < 0.1f) continue;
                node.LocalPos = bossLocal + bossRight * (side * 125f) + Vector3.up * 16f;
                node.Root.transform.localPosition = node.LocalPos;
            }
            if (_cosmicPolarityBeaconGo != null)
                _cosmicPolarityBeaconGo.transform.localPosition = bossLocal + Vector3.up * 68f;
        }

        private void SpawnGravityMinesCluster(Vector3 arenaCenterLocal, int count, float minRad, float maxRad)
        {
            if (_cosmicMechRoot == null) return;
            for (int i = 0; i < count; i++)
            {
                float ang = i * (Mathf.PI * 2f / Math.Max(1, count)) + 0.15f;
                float r = Mathf.Lerp(minRad, maxRad, (i % 3) * 0.45f);
                Vector3 localPos = arenaCenterLocal + new Vector3(Mathf.Cos(ang) * r, ((i % 3) - 1) * 28f, Mathf.Sin(ang) * r + 150f);

                var rootGo = new GameObject($"CosmicGravityMine_{i + 1}");
                rootGo.transform.SetParent(_cosmicMechRoot, false);
                rootGo.transform.localPosition = localPos;
                rootGo.transform.localScale = Vector3.one;

                var pod = InstantiateCosmicMechProp("Models/SpaceProps/space_skill_mine_pod", "MinePod3D", rootGo.transform, Vector3.one * 5.2f, fallbackTint: new Color(0.96f, 0.22f, 0.56f, 0.95f));
                var ring = InstantiateCosmicMechProp("Models/SpaceProps/space_starmap_warp_ring", "MinePulseRing", rootGo.transform, new Vector3(11.5f, 0.45f, 11.5f));
                Material ringMat = CreateCosmicHoloRingMaterial(new Color(0.98f, 0.22f, 0.58f, 0.85f), alpha: 0.72f, emissionPower: 2.6f);
                ApplyMaterialToAllRenderers(ring, ringMat);

                _cosmicGravityMines.Add(new CosmicSubObjectiveNode
                {
                    KindTag = "mine",
                    LabelPt = "Mina Gravitacional",
                    LabelEn = "Gravity Mine",
                    Root = rootGo,
                    SpinPart = pod != null ? pod.transform : rootGo.transform,
                    LocalPos = localPos,
                    HitRadius = 18f,
                    Hp = 120f,
                    MaxHp = 120f,
                    Alive = true,
                    RingMat = ringMat
                });
            }
        }

        private void SpawnPolarityIndicator(Vector3 localPos)
        {
            if (_cosmicMechRoot == null) return;
            var rootGo = new GameObject("CosmicPolarityBeacon");
            rootGo.transform.SetParent(_cosmicMechRoot, false);
            rootGo.transform.localPosition = localPos;
            _cosmicPolarityBeaconGo = rootGo;

            InstantiateCosmicMechProp("Models/SpaceProps/space_starmap_node", "PolarityNodeCore", rootGo.transform, Vector3.one * 6.5f);
            var ring = InstantiateCosmicMechProp("Models/SpaceProps/space_starmap_warp_ring", "PolarityHoloRing", rootGo.transform, new Vector3(20f, 0.65f, 20f));
            _cosmicPolarityBeaconMat = CreateCosmicHoloRingMaterial(new Color(1.00f, 0.84f, 0.26f, 0.90f), alpha: 0.88f, emissionPower: 3.0f);
            ApplyMaterialToAllRenderers(ring, _cosmicPolarityBeaconMat);
        }

        private void UpdatePolarityIndicatorVisual()
        {
            if (ActiveCosmicMechanicState == null) return;
            bool isShadow = ActiveCosmicMechanicState.ActivePolarity == PolarityShieldMode.Shadow;
            Color c = isShadow
                ? new Color(0.66f, 0.30f, 1.00f, 0.92f)
                : new Color(1.00f, 0.84f, 0.26f, 0.92f);

            if (_cosmicPolarityBeaconMat != null)
                ApplyTintToHoloMaterial(_cosmicPolarityBeaconMat, c, alpha: 0.90f);

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node?.RingMat == null) continue;
                if (node.KindTag == "wing_solar")
                    ApplyTintToHoloMaterial(node.RingMat, new Color(1.00f, 0.84f, 0.26f, 1f), alpha: isShadow ? 0.24f : 0.92f);
                else if (node.KindTag == "wing_shadow")
                    ApplyTintToHoloMaterial(node.RingMat, new Color(0.68f, 0.30f, 1.00f, 1f), alpha: isShadow ? 0.92f : 0.24f);
            }
        }

        private void SpawnCivilianFreighterConvoy(Vector3 arenaCenterLocal)
        {
            if (_cosmicMechRoot == null) return;
            const float freighterRadius = 9.5f;
            var def = PlayableShipCatalog.TryGetExact("ship_anu_astrolabe_frigate") ?? PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            var propulsionProfile = ShipNozzleProfileCatalog.Get("ship_anu_astrolabe_frigate");
            var palette = propulsionProfile.Palette ?? ShipNozzleProfileCatalog.ResolvePalette("ship_anu_astrolabe_frigate");
            Color ionLight = new Color(palette.LightColor.R, palette.LightColor.G, palette.LightColor.B, 1f);
            Color ionCore = new Color(palette.CoreHdr.R, palette.CoreHdr.G, palette.CoreHdr.B, 1f);
            Color ionOuter = new Color(palette.OuterHdr.R, palette.OuterHdr.G, palette.OuterHdr.B, 1f);
            Color ionWake = new Color(palette.WakeHdr.R, palette.WakeHdr.G, palette.WakeHdr.B, 1f);
            Color ionMach = new Color(palette.MachHdr.R, palette.MachHdr.G, palette.MachHdr.B, 1f);
            Color ionOver = new Color(0.28f, 0.88f, 1.00f, 1f);
            float now = Time.time;

            Vector3[] offsets =
            {
                new Vector3(-75f, 10f, 65f),
                new Vector3(0f, -6f, 20f),
                new Vector3(78f, 14f, 60f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 localPos = arenaCenterLocal + offsets[i];
                var rootGo = new GameObject($"CivilianFreighter_{i + 1}");
                rootGo.transform.SetParent(_cosmicMechRoot, false);
                rootGo.transform.localPosition = localPos;
                var fitted = PlayableShipVisualHelper.InstantiateFittedShip(
                    def, rootGo.transform, targetRadius: freighterRadius, lockedHologram: false, disableShadows: true, createdMaterialsOut: _cosmicMechOwnedMaterials);
                if (fitted != null) StripPhysicsComponents(fitted);

                var freighterRigs = new List<ShipThrusterVfxRig>(propulsionProfile.Nozzles.Count);
                for (int ni = 0; ni < propulsionProfile.Nozzles.Count; ni++)
                {
                    var spec = propulsionProfile.Nozzles[ni];
                    Vector3 lipOffset = new Vector3(spec.NormalizedLipPos.X, spec.NormalizedLipPos.Y, spec.NormalizedLipPos.Z) * freighterRadius;
                    Vector3 exhaustDir = new Vector3(spec.LocalExhaustDir.X, spec.LocalExhaustDir.Y, spec.LocalExhaustDir.Z);
                    if (exhaustDir.sqrMagnitude < 0.0001f) exhaustDir = Vector3.back;
                    exhaustDir.Normalize();
                    float nozzleScale = Mathf.Clamp((spec.InnerLipRadiusFrac * freighterRadius) / 0.30f, 0.25f, 3.60f);
                    var rig = ShipThrusterVfxRig.AttachToWithPalette(
                        rootGo.transform,
                        ionLight,
                        ionCore,
                        ionOuter,
                        ionWake,
                        ionMach,
                        ionOver,
                        localNozzleOffset: lipOffset,
                        localExhaustDirection: exhaustDir,
                        scale: nozzleScale,
                        enableGroundWash: false);
                    rig.ApplyState(0.68f, 0f, rootGo.transform.position, now, 0f);
                    freighterRigs.Add(rig);
                }

                var beacon = InstantiateCosmicMechProp("Models/SpaceProps/space_starmap_warp_ring", "ConvoyBeaconRing", rootGo.transform, new Vector3(19f, 0.45f, 19f));
                Material mat = CreateCosmicHoloRingMaterial(new Color(0.24f, 0.96f, 0.72f, 0.78f), alpha: 0.72f, emissionPower: 2.2f);
                ApplyMaterialToAllRenderers(beacon, mat);

                _cosmicFreighters.Add(new CosmicSubObjectiveNode
                {
                    KindTag = "freighter",
                    LabelPt = $"Cargueiro Civil {i + 1} (60 Refugiados)",
                    LabelEn = $"Civilian Freighter {i + 1} (60 Refugees)",
                    Root = rootGo,
                    SpinPart = beacon != null ? beacon.transform : rootGo.transform,
                    LocalPos = localPos,
                    HitRadius = 24f,
                    Hp = 2500f,
                    MaxHp = 2500f,
                    Shield = 1000f,
                    MaxShield = 1000f,
                    Alive = true,
                    RingMat = mat,
                    ThrusterRigs = freighterRigs
                });
            }
        }

        private static void DestroyCosmicNodeThrusters(CosmicSubObjectiveNode node)
        {
            if (node?.ThrusterRigs == null) return;
            for (int i = 0; i < node.ThrusterRigs.Count; i++)
            {
                var rig = node.ThrusterRigs[i];
                if (rig != null)
                    SafeDestroy(rig.gameObject);
            }
            node.ThrusterRigs.Clear();
            node.ThrusterRigs = null;
        }

        private void TickSubObjectiveNodes(float dt, CosmicActMechanicRuntimeState state)
        {
            if (_cosmicSubObjectives.Count == 0) return;

            _cosmicLinkBeamTimer -= dt;
            bool emitBeams = _cosmicLinkBeamTimer <= 0f;
            if (emitBeams) _cosmicLinkBeamTimer = 1.15f;

            _cosmicSubFireCooldown = Mathf.Max(0f, _cosmicSubFireCooldown - dt);

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (!node.Alive || node.Root == null) continue;
                node.PulseTimer += dt;
                if (node.SpinPart != null)
                    node.SpinPart.Rotate(Vector3.up, dt * 42f, Space.Self);

                Vector3 nodeWorld = SpaceOriginOffset + node.LocalPos;

                // Feixe de ligação até o chefe ou ao centro da arena
                if (emitBeams && _storyBossAgentIndices.Count > 0 && _fleetEngine != null)
                {
                    int bIdx = _storyBossAgentIndices[0];
                    if (bIdx >= 0 && bIdx < _fleetEngine.AgentCount && _fleetEngine.CurrentAgents[bIdx].Alive == 1)
                    {
                        var ba = _fleetEngine.CurrentAgents[bIdx];
                        Vector3 bossW = SpaceOriginOffset + new Vector3(ba.Position.X, ba.Position.Y, ba.Position.Z);
                        bool skipInactiveWing = (node.KindTag == "wing_solar" && state.ActivePolarity != PolarityShieldMode.Solar)
                                             || (node.KindTag == "wing_shadow" && state.ActivePolarity != PolarityShieldMode.Shadow);
                        if (!skipInactiveWing)
                        {
                            Color beamCol = node.KindTag == "portal"
                                ? new Color(0.76f, 0.28f, 1.00f)
                                : (node.KindTag == "battery"
                                    ? new Color(1.00f, 0.44f, 0.18f)
                                    : (node.KindTag == "wing_solar"
                                        ? new Color(1.00f, 0.84f, 0.26f)
                                        : (node.KindTag == "wing_shadow"
                                            ? new Color(0.68f, 0.30f, 1.00f)
                                            : new Color(0.24f, 0.94f, 1.00f))));
                            SpawnUniqueBeamVfx(nodeWorld, bossW, beamCol, Color.white, 1.4f, 0.45f);
                        }
                    }
                }

                // Detecta colisão swept segment com projéteis do jogador (um projétil nunca mata múltiplos nós!)
                for (int b = _activeLasers.Count - 1; b >= 0; b--)
                {
                    var bolt = _activeLasers[b];
                    if (bolt == null || !bolt.FromPlayer || bolt.Go == null || bolt.LifeRemaining <= 0f || bolt.TerminalTriggered)
                        continue;
                    Vector3 currPos = bolt.Go.transform.position;
                    Vector3 prevPos = currPos - bolt.Velocity * dt;
                    float hitR = node.HitRadius + 7f;
                    if (DistSqPointToSegment(prevPos, currPos, nodeWorld) <= hitR * hitR)
                    {
                        DamageCosmicSubObjective(node, Mathf.Max(40f, bolt.Damage), nodeWorld, state, isCrit: bolt.IsCrit);
                        bolt.LifeRemaining = 0f;
                        bolt.TerminalTriggered = true;
                        if (!node.Alive) break;
                    }
                }

                // Detecta feixe dual contínuo do jogador quando mira próximo ao sub-objetivo (ou quando está travado/alinhado ao raio)
                if (node.Alive && IsDualLaserBeamActive && _shipRoot != null && _cosmicSubFireCooldown <= 0f)
                {
                    Vector3 origin = _shipRoot.transform.position;
                    Vector3 dir = _shipRoot.transform.forward;
                    Transform lockedT = ResolveLockedTargetTransformForLaser() ?? TryGetSpaceMonsterLockTransform();
                    if (lockedT != null)
                    {
                        Vector3 toLocked = lockedT.position - origin;
                        if (toLocked.sqrMagnitude > 1f) dir = toLocked.normalized;
                    }
                    Vector3 toNode = nodeWorld - origin;
                    float proj = Vector3.Dot(toNode, dir);
                    float actLaserRange = _dualLaserVfx != null ? Mathf.Max(560f, _dualLaserVfx.MaxRange) : 1500f;
                    if (proj > 0f && proj <= actLaserRange)
                    {
                        float perpSq = (nodeWorld - (origin + dir * proj)).sqrMagnitude;
                        if (perpSq <= (node.HitRadius + 14f) * (node.HitRadius + 14f))
                        {
                            _cosmicSubFireCooldown = 0.22f;
                            float dmg = Mathf.Max(65f, CurrentStats.Attack * 0.85f);
                            DamageCosmicSubObjective(node, dmg, nodeWorld, state);
                        }
                    }
                }
            }
        }

        private void ApplyPlayerAreaDamageToCosmicMechanics(Vector3 centerWorld, float radius, float damage)
        {
            var state = ActiveCosmicMechanicState;
            if (state == null || damage <= 0f) return;

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node == null || !node.Alive || node.Root == null) continue;
                Vector3 nodeW = SpaceOriginOffset + node.LocalPos;
                float effR = radius + node.HitRadius;
                if ((nodeW - centerWorld).sqrMagnitude <= effR * effR)
                    DamageCosmicSubObjective(node, damage, nodeW, state);
            }

            for (int i = 0; i < _cosmicGravityMines.Count; i++)
            {
                var mine = _cosmicGravityMines[i];
                if (mine == null || !mine.Alive || mine.Root == null) continue;
                Vector3 mineW = SpaceOriginOffset + mine.LocalPos;
                float effR = radius + mine.HitRadius;
                if ((mineW - centerWorld).sqrMagnitude <= effR * effR)
                    DamageCosmicGravityMine(mine, damage, mineW, isCrit: false);
            }
        }

        internal bool TryGetNearestCosmicMechanicEdgeDistance(Vector3 worldPos, out float edgeDist, out Vector3 nearestWorldPos)
        {
            edgeDist = float.PositiveInfinity;
            nearestWorldPos = Vector3.zero;
            bool found = false;

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node == null || !node.Alive || node.Root == null) continue;
                Vector3 nodeWorld = SpaceOriginOffset + node.LocalPos;
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(worldPos, nodeWorld), node.HitRadius);
                if (edge < edgeDist)
                {
                    edgeDist = edge;
                    nearestWorldPos = nodeWorld;
                    found = true;
                }
            }

            for (int i = 0; i < _cosmicGravityMines.Count; i++)
            {
                var mine = _cosmicGravityMines[i];
                if (mine == null || !mine.Alive || mine.Root == null) continue;
                Vector3 mineWorld = SpaceOriginOffset + mine.LocalPos;
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(worldPos, mineWorld), mine.HitRadius);
                if (edge < edgeDist)
                {
                    edgeDist = edge;
                    nearestWorldPos = mineWorld;
                    found = true;
                }
            }

            return found;
        }

        internal int ApplyPlayerAreaDamageToCosmicMechanicsWithCounts(Vector3 centerW, float radius, float baseDamage, out int killedCount)
        {
            killedCount = 0;
            var state = ActiveCosmicMechanicState;
            if (state == null || float.IsNaN(baseDamage) || float.IsInfinity(baseDamage) ||
                float.IsNaN(radius) || float.IsInfinity(radius) || baseDamage <= 0f || radius <= 0f)
                return 0;

            int hitCount = 0;

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node == null || !node.Alive || node.Root == null) continue;
                Vector3 nodeW = SpaceOriginOffset + node.LocalPos;
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(centerW, nodeW), node.HitRadius);
                if (!(edge <= radius)) continue;

                float falloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(edge, radius, out bool crit);
                float dmg = baseDamage * falloff * (crit ? SpaceCosmicMineRules.CritDamageMultiplier : 1f);
                if (!(dmg > 0f)) continue;

                bool wasAlive = node.Alive;
                DamageCosmicSubObjective(node, dmg, nodeW, state, isCrit: crit);
                hitCount++;
                if (wasAlive && !node.Alive)
                    killedCount++;
            }

            for (int i = 0; i < _cosmicGravityMines.Count; i++)
            {
                var mine = _cosmicGravityMines[i];
                if (mine == null || !mine.Alive || mine.Root == null) continue;
                Vector3 mineW = SpaceOriginOffset + mine.LocalPos;
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(centerW, mineW), mine.HitRadius);
                if (!(edge <= radius)) continue;

                float falloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(edge, radius, out bool crit);
                float dmg = baseDamage * falloff * (crit ? SpaceCosmicMineRules.CritDamageMultiplier : 1f);
                if (!(dmg > 0f)) continue;

                bool wasAlive = mine.Alive;
                DamageCosmicGravityMine(mine, dmg, mineW, isCrit: crit);
                hitCount++;
                if (wasAlive && !mine.Alive)
                    killedCount++;
            }

            return hitCount;
        }

        private void ApplyPlayerBeamDamageToCosmicMechanics(Vector3 origin, Vector3 dir, float length, float corridorRadius, float damage)
        {
            var state = ActiveCosmicMechanicState;
            if (state == null || damage <= 0f) return;

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node == null || !node.Alive || node.Root == null) continue;
                Vector3 nodeW = SpaceOriginOffset + node.LocalPos;
                Vector3 toN = nodeW - origin;
                float proj = Vector3.Dot(toN, dir);
                if (proj < 0f || proj > length) continue;
                Vector3 closest = origin + dir * proj;
                float effR = corridorRadius + node.HitRadius;
                if ((nodeW - closest).sqrMagnitude <= effR * effR)
                    DamageCosmicSubObjective(node, damage, nodeW, state);
            }

            for (int i = 0; i < _cosmicGravityMines.Count; i++)
            {
                var mine = _cosmicGravityMines[i];
                if (mine == null || !mine.Alive || mine.Root == null) continue;
                Vector3 mineW = SpaceOriginOffset + mine.LocalPos;
                Vector3 toM = mineW - origin;
                float proj = Vector3.Dot(toM, dir);
                if (proj < 0f || proj > length) continue;
                Vector3 closest = origin + dir * proj;
                float effR = corridorRadius + mine.HitRadius;
                if ((mineW - closest).sqrMagnitude <= effR * effR)
                    DamageCosmicGravityMine(mine, damage, mineW, isCrit: false);
            }
        }

        private void DamageCosmicSubObjective(CosmicSubObjectiveNode node, float damage, Vector3 worldPos, CosmicActMechanicRuntimeState state, bool isCrit = false)
        {
            if (node == null || !node.Alive) return;
            node.Hp -= damage;
            bool killed = node.Hp <= 0f;
            if (killed || HitMarkerKind != SpaceHitMarkerKind.Kill || HitMarkerTimer <= 0f)
            {
                HitMarkerKind = killed ? SpaceHitMarkerKind.Kill : (isCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal);
                HitMarkerTimer = killed ? 0.35f : (isCrit ? 0.22f : 0.18f);
            }
            string dmgText = isCrit ? $"{damage:0}!" : $"{damage:0}";
            Color dmgCol = isCrit ? new Color(1.00f, 0.86f, 0.26f) : new Color(0.45f, 0.96f, 1.00f);
            PushDamagePopup(worldPos + Vector3.up * 4f, dmgText, dmgCol, isCrit, killed || isCrit);

            if (killed)
            {
                node.Alive = false;
                if (node.Root != null)
                {
                    node.Root.SetActive(false);
                    CancelEnemyShipTelegraphsForCaster(node.Root.transform);
                }
                SpawnSpaceExplosion(worldPos, scale: 2.0f, isBossExplosion: false);
                SpawnUniqueRingWaveVfx(worldPos, new Color(1.00f, 0.82f, 0.34f), 6f, 54f, 0.95f);
                CosmicActMechanicsRules.RegisterSubObjectiveDestroyed(state, 1);

                int enemyLv = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                    PhysicsWorld?.Telemetry.DominantBodyId,
                    _session?.Galaxy,
                    ResolveMainHeroLevel(),
                    isBoss: false,
                    isRoamer: false);
                GrantAndAnnounceSpaceLoot(
                    SpaceLootSourceKind.CosmicSubObjective,
                    node.KindTag ?? "",
                    PhysicsWorld?.Telemetry.DominantBodyId ?? "",
                    enemyLv,
                    isElite: true,
                    isBoss: false,
                    sourceDisplayName: TLocal(node.LabelPt, node.LabelEn));

                OnToastMessage?.Invoke(TLocal(
                    $"{node.LabelPt} destruído! ({state.SubObjectivesDestroyed}/{state.SubObjectivesTotal})",
                    $"{node.LabelEn} destroyed! ({state.SubObjectivesDestroyed}/{state.SubObjectivesTotal})"));
            }
        }

        private void DamageCosmicGravityMine(CosmicSubObjectiveNode mine, float damage, Vector3 worldPos, bool isCrit = false)
        {
            if (mine == null || !mine.Alive || float.IsNaN(damage) || float.IsInfinity(damage) || damage <= 0f) return;
            mine.Hp -= damage;
            bool killed = mine.Hp <= 0f;
            if (killed || HitMarkerKind != SpaceHitMarkerKind.Kill || HitMarkerTimer <= 0f)
            {
                HitMarkerKind = killed ? SpaceHitMarkerKind.Kill : (isCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal);
                HitMarkerTimer = killed ? 0.35f : (isCrit ? 0.22f : 0.18f);
            }
            string dmgText = isCrit ? $"{damage:0}!" : $"{damage:0}";
            Color dmgCol = isCrit ? new Color(1.00f, 0.86f, 0.26f) : new Color(0.96f, 0.44f, 0.72f);
            PushDamagePopup(worldPos + Vector3.up * 3.5f, dmgText, dmgCol, isCrit, killed || isCrit);

            if (killed)
            {
                mine.Hp = 0f;
                mine.Alive = false;
                if (mine.Root != null) mine.Root.SetActive(false);
                SpawnSpaceExplosion(worldPos, scale: 1.1f, isBossExplosion: false);
                SpawnUniqueRingWaveVfx(worldPos, new Color(0.96f, 0.28f, 0.62f), 3.5f, 28f, 0.65f);
                TotalSpaceKills++;
                CurrentKillStreak++;
                GrantCosmicGravityMineKillRewards(mine, worldPos, isCrit);
            }
        }

        private void GrantCosmicGravityMineKillRewards(CosmicSubObjectiveNode mine, Vector3 boomPos, bool isCrit)
        {
            int gold = 0;
            int xp = 0;
            int jp = 0;
            int dust = 0;
            int leaderLevelsGained = 0;

            string namePt = mine != null && !string.IsNullOrEmpty(mine.LabelPt) ? mine.LabelPt : "Mina Gravitacional";
            string nameEn = mine != null && !string.IsNullOrEmpty(mine.LabelEn) ? mine.LabelEn : "Gravity Mine";
            string displayName = TLocal(namePt, nameEn);

            if (_session != null)
            {
                int heroLevel = ResolveMainHeroLevel();
                int enemyLevel = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                    PhysicsWorld?.Telemetry.DominantBodyId,
                    _session.Galaxy,
                    heroLevel,
                    isBoss: false,
                    isRoamer: false);
                BalancedEnemySnapshot snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(enemyLevel, MonsterCombatRank.Soldier);
                gold = Mathf.Max(1, Mathf.RoundToInt(snap.SovereignsReward * 0.35f));
                xp = Mathf.Max(1, Mathf.RoundToInt(snap.XpReward * 0.35f));
                jp = Mathf.Max(1, Mathf.RoundToInt(snap.JobPointsReward * 0.35f));
                dust = Mathf.Max(0, Mathf.RoundToInt(snap.CrystalDustReward * 0.25f));

                if (_session.Inventory != null)
                    _session.Inventory.Gold += gold;
                if (dust > 0)
                    _session.CrystalDust += dust;
                if (_session.PlayerSquad != null)
                {
                    PlanetDiscover.Presentation.UI.XpGainPopupController.SuppressAutoPopup();
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u != null && u.IsAlive)
                        {
                            var res = ExperienceSystem.AwardExperience(u, xp, jp, null);
                            if (i == 0) leaderLevelsGained = res.levelsGained;
                        }
                    }
                }

                GrantAndAnnounceSpaceLoot(
                    SpaceLootSourceKind.CosmicGravityMine,
                    "cosmic_gravity_mine",
                    PhysicsWorld?.Telemetry.DominantBodyId ?? "",
                    enemyLevel,
                    isElite: false,
                    isBoss: false,
                    sourceDisplayName: displayName);
            }

            EmitHardcoreKillHudEvent(
                targetName: displayName,
                coins: gold,
                xpGain: xp,
                levelsGained: leaderLevelsGained,
                isCrit: isCrit,
                isBoss: false,
                isPlayerBreakup: false,
                explosionWorldPos: boomPos);

            OnToastMessage?.Invoke(TLocal(
                $"{namePt} neutralizada! (+{gold} SOB · +{xp} XP · Sequência ×{CurrentKillStreak})",
                $"{nameEn} neutralized! (+{gold} SOB · +{xp} XP · Streak ×{CurrentKillStreak})"));
        }

        private void TickGravityMines(float dt, CosmicActMechanicRuntimeState state)
        {
            if (_cosmicGravityMines.Count == 0 || _shipRoot == null) return;
            Vector3 shipW = _shipRoot.transform.position;
            for (int i = 0; i < _cosmicGravityMines.Count; i++)
            {
                var mine = _cosmicGravityMines[i];
                if (!mine.Alive || mine.Root == null) continue;
                mine.PulseTimer += dt;
                float s = 1.0f + Mathf.Sin(mine.PulseTimer * 4.2f) * 0.12f;
                mine.Root.transform.localScale = new Vector3(s, s, s);
                if (mine.SpinPart != null && mine.SpinPart != mine.Root.transform)
                    mine.SpinPart.Rotate(Vector3.up, dt * 36f, Space.Self);
                Vector3 mineW = SpaceOriginOffset + mine.LocalPos;

                // Proximidade com a nave do jogador
                if ((mineW - shipW).sqrMagnitude <= mine.HitRadius * mine.HitRadius)
                {
                    mine.Alive = false;
                    mine.Root.SetActive(false);
                    CosmicActMechanicsRules.RegisterGravityMineTriggered(state);
                    SpawnSpaceExplosion(mineW, scale: 1.6f, isBossExplosion: false);
                    ApplyPlayerHazardDamage(165f, mineW);
                    OnToastMessage?.Invoke(TLocal(
                        "Mina Gravitacional detonada! Mantenha distância das minas púrpuras.",
                        "Gravity Mine triggered! Keep clear of purple mines."));
                    continue;
                }

                // Destruível por laser/míssil do jogador (swept segment + consumo único!)
                for (int b = _activeLasers.Count - 1; b >= 0; b--)
                {
                    var bolt = _activeLasers[b];
                    if (bolt == null || !bolt.FromPlayer || bolt.Go == null || bolt.LifeRemaining <= 0f || bolt.TerminalTriggered)
                        continue;
                    Vector3 currPos = bolt.Go.transform.position;
                    Vector3 prevPos = currPos - bolt.Velocity * dt;
                    float hitR = mine.HitRadius + 5f;
                    if (DistSqPointToSegment(prevPos, currPos, mineW) <= hitR * hitR)
                    {
                        bolt.LifeRemaining = 0f;
                        bolt.TerminalTriggered = true;
                        DamageCosmicGravityMine(mine, Mathf.Max(40f, bolt.Damage), mineW, isCrit: bolt.IsCrit);
                        break;
                    }
                }
            }
        }

        private void TickCivilianFreighters(float dt, CosmicActMechanicRuntimeState state)
        {
            if (_cosmicFreighters.Count == 0 || state.Kind != CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                return;

            float now = Time.time;
            // Movimento orbital suave do comboio em formação
            for (int i = 0; i < _cosmicFreighters.Count; i++)
            {
                var f = _cosmicFreighters[i];
                if (!f.Alive || f.Root == null) continue;
                f.PulseTimer += dt;
                if (f.SpinPart != null) f.SpinPart.Rotate(Vector3.up, dt * 20f, Space.Self);
                f.Root.transform.localPosition = f.LocalPos + new Vector3(0f, Mathf.Sin(f.PulseTimer * 0.65f + i) * 6f, 0f);
                if (f.ThrusterRigs != null)
                {
                    float cruiseThrottle = 0.68f + Mathf.Sin(f.PulseTimer * 1.9f + i * 1.7f) * 0.04f;
                    Vector3 fWorldPos = f.Root.transform.position;
                    for (int ri = 0; ri < f.ThrusterRigs.Count; ri++)
                    {
                        var rig = f.ThrusterRigs[ri];
                        if (rig != null)
                            rig.ApplyState(cruiseThrottle, 0f, fWorldPos, now, 0f);
                    }
                }
            }
        }

        private void ApplyFreighterDamageFromAct9Attack(float rawDamage, Vector3? attackerWorldPos = null)
        {
            if (ActiveCosmicMechanicState == null || ActiveCosmicMechanicState.Kind != CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                return;
            if (rawDamage <= 0f) return;

            Vector3 refPos = attackerWorldPos ?? FindNearestHostileWorldPosForFreighterDamage();
            float remainingDamage = rawDamage;
            int safetyPasses = _cosmicFreighters.Count + 1;

            while (remainingDamage > 0.001f && safetyPasses-- > 0)
            {
                CosmicSubObjectiveNode target = null;
                float bestDistSq = float.MaxValue;
                for (int i = 0; i < _cosmicFreighters.Count; i++)
                {
                    var candidate = _cosmicFreighters[i];
                    if (candidate == null || !candidate.Alive) continue;
                    Vector3 fPos = candidate.Root != null ? candidate.Root.transform.position : (SpaceOriginOffset + candidate.LocalPos);
                    float dSq = (fPos - refPos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        target = candidate;
                    }
                }
                if (target == null) break;

                if (target.Shield > 0f)
                {
                    float abs = Mathf.Min(target.Shield, remainingDamage);
                    target.Shield -= abs;
                    remainingDamage -= abs;
                }
                if (remainingDamage > 0f)
                {
                    float hpAbs = Mathf.Min(target.Hp, remainingDamage);
                    target.Hp = Mathf.Max(0f, target.Hp - hpAbs);
                    remainingDamage -= hpAbs;
                    if (target.Hp <= 0f)
                    {
                        target.Alive = false;
                        if (target.ThrusterRigs != null)
                        {
                            float nowDead = Time.time;
                            Vector3 fWorldPos = target.Root != null ? target.Root.transform.position : (SpaceOriginOffset + target.LocalPos);
                            for (int ri = 0; ri < target.ThrusterRigs.Count; ri++)
                            {
                                var rig = target.ThrusterRigs[ri];
                                if (rig != null)
                                    rig.ApplyState(0f, 0f, fWorldPos, nowDead, 0f);
                            }
                        }
                        if (target.Root != null)
                        {
                            SpawnSpaceExplosion(target.Root.transform.position, scale: 2.8f, isBossExplosion: true);
                            target.Root.SetActive(false);
                        }
                        CosmicActMechanicsRules.RegisterFreighterLost(ActiveCosmicMechanicState, 1);
                        PushCommanderRadio(
                            TLocal("COMBOIO CIVIL", "CIVILIAN CONVOY"),
                            TLocal(
                                $"Perdemos {target.LabelPt}! Restam {ActiveCosmicMechanicState.ProtectedFreightersAlive}/{ActiveCosmicMechanicState.ProtectedFreightersTotal} cargueiros ({ActiveCosmicMechanicState.RefugeesSaved} refugiados).",
                                $"We lost {target.LabelEn}! {ActiveCosmicMechanicState.ProtectedFreightersAlive}/{ActiveCosmicMechanicState.ProtectedFreightersTotal} freighters left ({ActiveCosmicMechanicState.RefugeesSaved} refugees)."),
                            "#FF4B64", 6.0f);
                    }
                }
            }
            SyncAggregateFromFreighters(ActiveCosmicMechanicState);
        }

        private Vector3 FindNearestHostileWorldPosForFreighterDamage()
        {
            Vector3 fallback = SpaceOriginOffset + _storyArenaCenterLocal;
            if (_fleetEngine == null || _cosmicFreighters.Count == 0) return fallback;
            var agents = _fleetEngine.CurrentAgents;
            if (agents == null) return fallback;

            Vector3 freighterRef = fallback;
            for (int i = 0; i < _cosmicFreighters.Count; i++)
            {
                if (_cosmicFreighters[i] != null && _cosmicFreighters[i].Alive)
                {
                    freighterRef = _cosmicFreighters[i].Root != null
                        ? _cosmicFreighters[i].Root.transform.position
                        : (SpaceOriginOffset + _cosmicFreighters[i].LocalPos);
                    break;
                }
            }

            int count = Mathf.Min(_fleetEngine.AgentCount, agents.Length);
            float bestSq = float.MaxValue;
            Vector3 best = fallback;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float dSq = (wp - freighterRef).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = wp;
                }
            }
            return best;
        }

        private void DistributeFreighterShieldRegen(float totalRegen)
        {
            if (totalRegen <= 0f || _cosmicFreighters.Count == 0) return;
            float remaining = totalRegen;
            for (int i = 0; i < _cosmicFreighters.Count && remaining > 0.0001f; i++)
            {
                var f = _cosmicFreighters[i];
                if (!f.Alive || f.Shield >= f.MaxShield) continue;
                float add = Mathf.Min(f.MaxShield - f.Shield, remaining);
                f.Shield += add;
                remaining -= add;
            }
            if (ActiveCosmicMechanicState != null && ActiveCosmicMechanicState.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                SyncAggregateFromFreighters(ActiveCosmicMechanicState);
        }

        private void SyncAggregateFromFreighters(CosmicActMechanicRuntimeState state)
        {
            if (state == null || _cosmicFreighters.Count == 0) return;
            float hpSum = 0f;
            float shSum = 0f;
            int aliveCount = 0;
            for (int i = 0; i < _cosmicFreighters.Count; i++)
            {
                var f = _cosmicFreighters[i];
                if (!f.Alive) continue;
                hpSum += Mathf.Max(0f, f.Hp);
                shSum += Mathf.Max(0f, f.Shield);
                aliveCount++;
            }
            state.ProtectedObjectiveHp = Mathf.Clamp(hpSum, 0f, state.ProtectedObjectiveMaxHp);
            state.ProtectedObjectiveShield = Mathf.Clamp(shSum, 0f, state.ProtectedObjectiveMaxShield);
            if (aliveCount == 0 || state.ProtectedObjectiveHp <= 0f)
            {
                state.ProtectedObjectiveHp = 0f;
                state.IsDefeatConditionMet = true;
            }
            MothershipDefenseHp = state.ProtectedObjectiveHp;
            MothershipDefenseShield = state.ProtectedObjectiveShield;
        }

        /// <summary>
        /// Aplica redução de dano (Pilones Relé, Portais, Polaridade Dual, Estase) ANTES de subtrair o HP do chefe,
        /// e no Ato VI drena o escudo regenerativo via <see cref="CosmicActMechanicsRules.DamageBossRegenShield"/>.
        /// Evita bypass de golpe letal e mantém ambos os buffers da simulação 100% sincronizados.
        /// </summary>
        internal float ApplyCosmicBossPreDamageMitigation(
            int agentIndex,
            float rawDamage,
            PolarityShieldMode shotPolarity = PolarityShieldMode.None)
        {
            if (rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage))
                return 0f;
            var state = ActiveCosmicMechanicState;
            if (state == null || _fleetEngine == null || !_storyBossAgentIndices.Contains(agentIndex))
                return rawDamage;

            float mult = CosmicActMechanicsRules.GetIncomingDamageMultiplier(state, shotPolarity);
            float mitigated = rawDamage * mult;

            if (state.Kind == CosmicActMechanicKind.WorldEaterThreePhases && state.BossRegenShieldRatio > 0f)
            {
                var agents = _fleetEngine.CurrentAgents;
                float bossMaxHp = (agents != null && agentIndex >= 0 && agentIndex < _fleetEngine.AgentCount && agentIndex < agents.Length)
                    ? Mathf.Max(1f, agents[agentIndex].MaxHealth)
                    : 10000f;
                float prevRatio = state.BossRegenShieldRatio;
                mitigated = CosmicActMechanicsRules.DamageBossRegenShield(state, mitigated, bossMaxHp);
                if (prevRatio > 0f && state.BossRegenShieldRatio <= 0f)
                {
                    if (agents != null && agentIndex >= 0 && agentIndex < agents.Length)
                    {
                        var ba = agents[agentIndex];
                        Vector3 bossW = SpaceOriginOffset + new Vector3(ba.Position.X, ba.Position.Y, ba.Position.Z);
                        SpawnUniqueRingWaveVfx(bossW, new Color(0.32f, 0.96f, 1.00f), 14f, 115f, 1.0f);
                    }
                    OnToastMessage?.Invoke(TLocal(
                        "ESCUDO REGENERATIVO QUEBRADO! Dano direto no Devorador de Mundos!",
                        "REGENERATING SHIELD SHATTERED! Direct hull damage to World-Eater!"));
                }
            }

            return mitigated;
        }

        private void SyncBossMechanicsAndDamageReduction(CosmicActMechanicRuntimeState state)
        {
            if (_fleetEngine == null || _storyBossAgentIndices.Count == 0) return;

            var agents = _fleetEngine.CurrentAgents;
            if (agents == null) return;

            // A redução de dano agora acontece de forma síncrona pré-dano em ApplyCosmicBossPreDamageMitigation!
            float hpSum = 0f, maxSum = 0f;
            for (int i = 0; i < _storyBossAgentIndices.Count; i++)
            {
                int idx = _storyBossAgentIndices[i];
                if (idx < 0 || idx >= _fleetEngine.AgentCount || idx >= agents.Length) continue;
                var a = agents[idx];
                maxSum += a.MaxHealth;
                if (a.Alive == 1)
                    hpSum += a.Health;
            }

            if (maxSum > 0.1f)
            {
                int prevPhase = state.BossPhase;
                int newPhase = CosmicActMechanicsRules.ApplyBossHpRatio(state, Mathf.Clamp01(hpSum / maxSum));
                if (newPhase > prevPhase)
                {
                    ActiveCosmicMechanicHazardAlert = TLocal(
                        $"FASE {newPhase}/3 DO CHEFE ATIVADA!",
                        $"BOSS PHASE {newPhase}/3 ACTIVATED!");
                    PushCommanderRadio(
                        ActiveCosmicStoryAct?.OpeningRadioSpeaker ?? "PONTE ANU",
                        ActiveCosmicMechanicHazardAlert,
                        "#FF3068", 5.5f);
                    int b0 = _storyBossAgentIndices[0];
                    if (b0 >= 0 && b0 < _fleetEngine.AgentCount && b0 < agents.Length)
                    {
                        var ba = agents[b0];
                        Vector3 bossW = SpaceOriginOffset + new Vector3(ba.Position.X, ba.Position.Y, ba.Position.Z);
                        SpawnUniqueRingWaveVfx(bossW, new Color(1.00f, 0.24f, 0.56f), 12f, 110f, 1.15f);
                    }
                }
            }
        }

        private void FireSiegeBatteryOverloadBarrage()
        {
            if (_shipRoot == null || _siegeBatteryBarragePending) return;
            Vector3 shipW = _shipRoot.transform.position;

            int aliveCount = 0;
            float distSum = 0f;
            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var b = _cosmicSubObjectives[i];
                if (b == null || !b.Alive) continue;
                Vector3 bw = SpaceOriginOffset + b.LocalPos;
                distSum += Vector3.Distance(bw, shipW);
                aliveCount++;
            }
            if (aliveCount == 0) return;

            float avgDist = distSum / aliveCount;
            EnemyShipSkillDef telegraphSkill = BuildSiegeBatteryTelegraphSkill(avgDist);
            _siegeBatteryTelegraphSkill = telegraphSkill;
            _siegeBatteryTelegraphRemaining = SiegeBatteryTelegraphSeconds;
            _siegeBatteryBarragePending = true;

            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var b = _cosmicSubObjectives[i];
                if (b == null || !b.Alive) continue;
                Vector3 bw = SpaceOriginOffset + b.LocalPos;
                Transform casterT = b.Root != null ? b.Root.transform : null;
                TriggerEnemyShipSkillTelegraph(bw, shipW, telegraphSkill, casterT);
            }

            ActiveCosmicMechanicHazardAlert = TLocal(
                "Sobrecarga detectada! Baterias de Cerco disparam em 1.8s!",
                "Overload detected! Siege Batteries firing in 1.8s!");
            PushCommanderRadio(
                TLocal("BATERIAS DE CERCO", "SIEGE BATTERIES"),
                ActiveCosmicMechanicHazardAlert,
                "#FFB838", 2.4f);
        }

        private void ExecutePendingSiegeBatteryOverloadBarrage()
        {
            _siegeBatteryBarragePending = false;
            _siegeBatteryTelegraphRemaining = 0f;
            EnemyShipSkillDef releaseSkill = _siegeBatteryTelegraphSkill;
            _siegeBatteryTelegraphSkill = null;

            if (_shipRoot == null)
            {
                CancelAllEnemyShipTelegraphs();
                return;
            }
            Vector3 shipW = _shipRoot.transform.position;
            int firedCount = 0;
            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var b = _cosmicSubObjectives[i];
                if (b == null || !b.Alive) continue;
                if (b.Root != null && !b.Root.activeInHierarchy)
                {
                    CancelEnemyShipTelegraphsForCaster(b.Root.transform);
                    continue;
                }
                Vector3 bw = b.Root != null ? b.Root.transform.position : (SpaceOriginOffset + b.LocalPos);
                if (releaseSkill != null)
                {
                    TriggerEnemyShipSkillRelease(bw, shipW, releaseSkill, releaseSkill.RadiusMeters);
                }
                else
                {
                    SpawnUniqueBeamVfx(bw, shipW, new Color(1.00f, 0.36f, 0.14f), new Color(1.00f, 0.88f, 0.32f), 2.1f, 0.65f);
                }
                if (b.Root != null)
                    CancelEnemyShipTelegraphsForCaster(b.Root.transform);
                ApplyPlayerHazardDamage(75f, bw);
                firedCount++;
            }

            if (firedCount > 0)
            {
                PushCommanderRadio(TLocal("BATERIAS DE CERCO", "SIEGE BATTERIES"),
                    TLocal("Sobrecarga disparada! Destrua as baterias remanescentes!", "Overload fired! Destroy the remaining batteries!"),
                    "#FF4B38", 5.0f);
            }
            else
            {
                CancelAllEnemyShipTelegraphs();
                if (releaseSkill != null)
                {
                    ActiveCosmicMechanicHazardAlert = TLocal(
                        "Sobrecarga cancelada! Todas as baterias neutralizadas.",
                        "Overload cancelled! All batteries neutralized.");
                }
            }
        }

        private EnemyShipSkillDef BuildSiegeBatteryTelegraphSkill(float avgDistanceMeters)
        {
            EnemyShipSkillDef baseSkill = EnemyShipSkillCatalog.SelectNextSkill(
                "enemy_archon_cruiser",
                _siegeBatteryTelegraphCycle++,
                avgDistanceMeters,
                isBoss: false);

            return new EnemyShipSkillDef
            {
                SkillId = baseSkill != null ? baseSkill.SkillId : "eac_cathedral_salvo",
                ShipArchetypeId = baseSkill != null ? baseSkill.ShipArchetypeId : "enemy_archon_cruiser",
                DisplayNamePt = "Sobrecarga de Cerco",
                DisplayNameEn = "Siege Overload",
                TelegraphSec = SiegeBatteryTelegraphSeconds,
                DurationSec = 0.65f,
                CooldownSec = baseSkill != null ? baseSkill.CooldownSec : 9.5f,
                RangeMeters = baseSkill != null ? baseSkill.RangeMeters : 760f,
                RadiusMeters = 12f,
                DamageMultiplier = baseSkill != null ? baseSkill.DamageMultiplier : 2.05f,
                ShieldDrainFraction = baseSkill != null ? baseSkill.ShieldDrainFraction : 0.12f,
                PrimaryColorHex = "#FF5C24",
                SecondaryColorHex = "#FFE052",
                VfxPattern = EnemyShipVfxPattern.LineBeam,
                IconResourcePath = baseSkill != null ? baseSkill.IconResourcePath : "",
                IsUltimate = false
            };
        }

        private void SpawnWorldEaterSwarmWave()
        {
            if (_fleetEngine == null) return;
            Vector3 anchor = _storyArenaCenterLocal;
            if (_storyBossAgentIndices.Count > 0 && _storyBossAgentIndices[0] < _fleetEngine.AgentCount)
            {
                var ba = _fleetEngine.CurrentAgents[_storyBossAgentIndices[0]];
                anchor = new Vector3(ba.Position.X, ba.Position.Y, ba.Position.Z);
            }

            for (int i = 0; i < 4; i++)
            {
                float ang = i * (Mathf.PI * 0.5f) + 0.35f;
                Vector3 pos = anchor + new Vector3(Mathf.Cos(ang) * 145f, ((i % 2) * 20f - 10f), Mathf.Sin(ang) * 145f);
                int agentIdx = SpawnArmadaFleetShip(
                    SpaceFleetFaction.HostileArchon,
                    i % 2 == 0 ? "ship_archon_void_scythe" : "ship_archon_lightning_lance",
                    pos,
                    statScale: 1.05f,
                    isPlayerHangarShip: false,
                    isBoss: false,
                    bossTitle: "",
                    callsign: $"SWARM-{_cosmicLastSwarmWaveCount}-{i + 1}",
                    wingRole: BattleFleetWingRole.Vanguard,
                    hostileHpExtraMult: SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(ActiveCosmicStoryAct != null ? ActiveCosmicStoryAct.ActNumber : 6));
                if (agentIdx >= 0)
                    _storyTotalHostilesSpawned++;
                SpawnUniqueRingWaveVfx(SpaceOriginOffset + pos, new Color(1.00f, 0.22f, 0.52f), 4f, 26f, 0.85f);
            }
        }

        private void ApplyPlayerHazardDamage(float amount, Vector3? hitWorldPos = null)
        {
            if (CombatState == null || amount <= 0f) return;
            if (_spawnGraceTimer > 0f || CombatState.IsDamageImmune || ActiveUniqueSkills.PhaseInvulnerableActive || InvulnerabilityGuard.IsInvulnerable)
                return;

            float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
            float mitigated = Mathf.Max(1f, amount * dmgReduction);
            bool fatal = CombatState.ApplyIncomingDamage(mitigated, CurrentStats, out float finalDmg);
            NotifyShieldImpactPulse(0.6f, heavyImpact: mitigated >= 120f, hitWorldPos: hitWorldPos);
            Vector3 shipPos = _shipRoot != null ? _shipRoot.transform.position : SpaceOriginOffset;
            PushDamagePopup(shipPos + Vector3.up * 2.2f, $"-{finalDmg:0}", ElementalColorPalette.IncomingDamage, isCrit: false, isBig: mitigated >= 120f);
            if (fatal)
            {
                HandlePlayerSpaceShipFatalDeath(
                    shipPos,
                    "CASCO DESTRUÍDO POR ANOMALIA CÓSMICA!",
                    "HULL DESTROYED BY COSMIC HAZARD!",
                    relocateToPlanetaryMothership: false);
            }
        }

        private static void StripPhysicsComponents(GameObject go)
        {
            if (go == null) return;
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) SafeDestroy(rb);
        }

        private GameObject InstantiateCosmicMechProp(
            string resourcePath,
            string objName,
            Transform parent,
            Vector3 localScale,
            Color? fallbackTint = null)
        {
            var prefab = Resources.Load<GameObject>(resourcePath)
                ?? Resources.Load<GameObject>("Models/SpaceProps/space_starmap_node");
            if (prefab != null)
            {
                var go = Instantiate(prefab, parent);
                go.name = objName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = localScale;
                StripPhysicsComponents(go);
                // Preserva materiais PBR reais do FBX; apenas desliga sombras para não pesar em batalhas de frota
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderers[i].receiveShadows = false;
                }
                return go;
            }

            var fb = new GameObject(objName);
            fb.transform.SetParent(parent, false);
            fb.transform.localScale = localScale;
            var mf = fb.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildSmoothStarSphereMesh("CosmicMechFallbackMesh", 12, 8);
            var mr = fb.AddComponent<MeshRenderer>();
            if (fallbackTint.HasValue)
            {
                Material m = CreateCosmicHoloRingMaterial(fallbackTint.Value, alpha: 0.90f, emissionPower: 1.8f);
                if (m != null) mr.sharedMaterial = m;
            }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return fb;
        }

        private Material CreateCosmicHoloRingMaterial(Color c, float alpha, float emissionPower)
        {
            float safeAlpha = Mathf.Clamp01(alpha);
            Shader sh = Shader.Find("PlanetDiscover/VFX/EnergyFresnel")
                     ?? Shader.Find("PlanetDiscover/VFX/SpaceOrbitRibbon")
                     ?? Shader.Find("PlanetDiscover/VFX/SacredGeometryField")
                     ?? Shader.Find("PlanetDiscover/VFX/ShockwaveRing")
                     ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;

            var mat = new Material(sh) { name = "Mat_CosmicMechHoloRing" };
            if (mat.HasProperty("_NoiseTex"))
            {
                Texture2D noise = Resources.Load<Texture2D>("Textures/VFX/vfx_02_voronoi_energy")
                    ?? Resources.Load<Texture2D>("Textures/VFX/vfx_02b_caustics_fine");
                if (noise != null) mat.SetTexture("_NoiseTex", noise);
            }
            if (mat.HasProperty("_SacredTex"))
            {
                Texture2D sac = Resources.Load<Texture2D>("Textures/VFX/vfx_sacred_shield_mandala");
                if (sac != null) mat.SetTexture("_SacredTex", sac);
            }
            if (mat.HasProperty("_RimColor"))
                mat.SetColor("_RimColor", Color.Lerp(c, Color.white, 0.45f) * Mathf.Clamp(emissionPower, 1.0f, 3.6f));
            if (mat.HasProperty("_EmissionPower"))
                mat.SetFloat("_EmissionPower", Mathf.Clamp(emissionPower, 0.8f, 4.5f));
            if (mat.HasProperty("_FresnelPower"))
                mat.SetFloat("_FresnelPower", 2.1f);
            if (mat.HasProperty("_PrimaryColor"))
                mat.SetColor("_PrimaryColor", c * emissionPower);
            if (mat.HasProperty("_AccentGoldColor"))
                mat.SetColor("_AccentGoldColor", Color.Lerp(c, Color.white, 0.45f) * emissionPower);

            ApplyTintToHoloMaterial(mat, c, safeAlpha);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 12;
            _cosmicMechOwnedMaterials.Add(mat);
            return mat;
        }

        private static void ApplyTintToHoloMaterial(Material mat, Color c, float alpha)
        {
            if (mat == null) return;
            float safeAlpha = Mathf.Clamp01(alpha);
            Color rgb = new Color(c.r, c.g, c.b, safeAlpha);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", rgb);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", rgb);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", Color.Lerp(c, Color.white, 0.45f) * 2.2f);
            if (mat.HasProperty("_PrimaryColor")) mat.SetColor("_PrimaryColor", rgb * 2.0f);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", safeAlpha);
        }

        private static void ApplyMaterialToAllRenderers(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int slotCount = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[slotCount];
                for (int s = 0; s < slotCount; s++) mats[s] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }
}
