using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Motor 3D do **Modo História Cósmico — Batalhas Épicas de Times (Aliança ANU vs Armada Arconte)**:
    /// - Mobiliza TODA a Frota de Batalha que o jogador construiu e escalou no Hangar + reforços canônicos ANU
    ///   contra múltiplas ondas da Armada Arconte (com as novas naves 3D Arconte e Chefes Capitânias colossais).
    /// - Transmissões de rádio da ponte ao vivo, barra de HP de Chefe Cósmico, contagem Time ANU vs Time Arconte,
    ///   e entrega real de recompensas + desbloqueio de projetos de naves no Estaleiro do Hangar ao vencer!
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public bool IsCosmicStoryBattleActive { get; private set; }
        public CosmicStoryActDefinition ActiveCosmicStoryAct { get; private set; }
        public int CosmicStoryCurrentWave { get; private set; }
        public int CosmicStoryTotalWaves => ActiveCosmicStoryAct?.Waves?.Count ?? 0;
        public int CosmicStoryTeamAnuAlive { get; private set; }
        public int CosmicStoryTeamArchonAlive { get; private set; }
        public int CosmicStoryEnemiesDestroyed { get; private set; }
        public int CosmicStoryTotalEnemiesInAct { get; private set; }
        public string CosmicStoryActiveBossName { get; private set; } = "";
        public float CosmicStoryActiveBossHpNormalized { get; private set; }
        public bool CosmicStoryBossAlive { get; private set; }
        public bool CosmicStoryBattleResolved { get; private set; }
        public bool CosmicStoryVictory { get; private set; }
        public CosmicStoryCompletionResult LastCosmicStoryCompletion { get; private set; }

        public string LastRadioSpeaker { get; private set; } = "";
        public string LastRadioMessage { get; private set; } = "";
        public string LastRadioAccentHex { get; private set; } = "#38E0FF";
        public float RadioDisplayTimer { get; private set; }

        public event Action<CosmicStoryActDefinition> OnCosmicStoryBattleStarted;
        public event Action<bool, CosmicStoryCompletionResult> OnCosmicStoryBattleEnded;
        public event Action<string, string, string> OnCommanderRadioTransmission;
        public event Action OnRadarDiscoveryChanged;

        /// <summary>True durante a abertura cinematográfica do Ato 1 do Cosmos (câmera limpa -> Modal Missão 1 -> materialização -> diálogo).</summary>
        public bool IsCosmicAct1IntroPaused { get; private set; }

        private sealed class WarpMaterializeEntry
        {
            public Transform ShipTransform;
            public Vector3 TargetScale;
            public GameObject BeamGo;
            public Material BeamMat;
            public float Elapsed;
            public float Duration;
        }

        private readonly List<int> _storyBossAgentIndices = new List<int>(4);
        private readonly List<WarpMaterializeEntry> _activeWarpMaterializations = new List<WarpMaterializeEntry>(8);
        private float _storyWaveTransitionTimer;
        private int _storyLastAliveHostiles;
        private Vector3 _storyArenaCenterLocal;
        private float _act1CameraSettleTimer = -1f;
        private bool _act1WaitingForModal;
        private PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay _act1IntroOverlay;

        public void PushCommanderRadio(string speaker, string message, string accentHex = "#38E0FF", float duration = 6.5f)
        {
            LastRadioSpeaker = speaker ?? "PONTE ANU";
            LastRadioMessage = message ?? "";
            LastRadioAccentHex = string.IsNullOrEmpty(accentHex) ? "#38E0FF" : accentHex;
            RadioDisplayTimer = Mathf.Max(2.5f, duration);
            OnCommanderRadioTransmission?.Invoke(LastRadioSpeaker, LastRadioMessage, LastRadioAccentHex);
        }

        /// <summary>
        /// Sequência reconstruída oficial do Ato 1 do Cosmos ("Chegar até a Nave-Mãe"):
        /// 1) Câmera limpa na nave Caça ANU-00 (sem spawns aleatórios e sem aggro);
        /// 2) Modal emoldurado da Missão 1;
        /// 3) Ao confirmar: materialização VFX dos aliados + aproximação frontal inimiga + diálogo formatado no espaço;
        /// 4) No instante em que o herói termina "Pela verdadeira vida, atacar!", o combate começa!
        /// </summary>
        public bool BeginCosmicAct1IntroSequence()
        {
            if (_worldRoot == null || PhysicsWorld?.Ship == null) return false;
            var act = CosmicStoryCampaignCatalog.GetAct(CosmicStoryCampaignCatalog.Act1Id);
            if (act == null) return false;

            IsCosmicAct1IntroPaused = true;
            IsCosmicStoryBattleActive = true;
            ActiveCosmicStoryAct = act;
            CosmicStoryCurrentWave = 0;
            CosmicStoryEnemiesDestroyed = 0;
            CosmicStoryTotalEnemiesInAct = CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act);
            CosmicStoryBattleResolved = false;
            CosmicStoryVictory = false;
            CosmicStoryBossAlive = false;
            CosmicStoryActiveBossName = "";
            CosmicStoryActiveBossHpNormalized = 0f;
            _storyBossAgentIndices.Clear();
            _storyWaveTransitionTimer = 0f;
            CleanupWarpMaterializations();

            SyncMothershipStatsToPhysics(refillVitals: true);
            ActiveUniqueSkills.ResetRuntimeTimers();

            // Limpa qualquer frota aleatória e prepara arena limpa do Ato 1
            ClearFleetBattleResources();
            _fleetEngine = new SpaceFleetSimulationEngine(MaxFleetAgentsCapacity, MaxInstancedFleetBoltsPerFaction);
            _fleetEngine.SetTacticalOrder(SpaceFleetTacticalOrder.FreeBreakOrbit_F3);
            _fleetEngine.PauseCombatForIntro = true;
            _fleetEngine.SetAlliedDamageBuff(0.45f); // Aliados apoiam sem roubar todas as kills do jogador

            var rootGo = new GameObject("OrbitalFleetBattleRoot");
            _fleetRoot = rootGo.transform;
            _fleetRoot.SetParent(_worldRoot, false);
            _fleetRoot.localPosition = Vector3.zero;
            EnsureFleetInstancedLaserResources();

            _storyArenaCenterLocal = new Vector3(
                PhysicsWorld.Ship.Position.X,
                PhysicsWorld.Ship.Position.Y,
                PhysicsWorld.Ship.Position.Z);

            if (_session?.CosmicStory != null)
                _session.CosmicStory.ActiveActId = act.ActId;

            // Abre a câmera limpa primeiro por 0.65s antes de exibir o modal emoldurado da Missão 1
            _act1CameraSettleTimer = 0.65f;
            _act1WaitingForModal = true;
            ApplyJetFlightCursorLock(wantLocked: false);
            return true;
        }

        private void OnAct1Mission1ModalAccepted()
        {
            _act1WaitingForModal = false;
            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null || PhysicsWorld?.Ship == null)
            {
                IsCosmicAct1IntroPaused = false;
                return;
            }

            Vector3 shipLocal = new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z);
            Vector3 fwd = _shipRoot != null ? _shipRoot.transform.forward : Vector3.forward;
            Vector3 right = _shipRoot != null ? _shipRoot.transform.right : Vector3.right;
            _storyArenaCenterLocal = shipLocal;

            // 1. Materializa caças aliados ao lado do jogador com VFX de teletransporte/materialização!
            int allyIdx = 0;
            if (ActiveCosmicStoryAct.InitialAlliedTeam != null)
            {
                for (int i = 0; i < ActiveCosmicStoryAct.InitialAlliedTeam.Count; i++)
                {
                    var entry = ActiveCosmicStoryAct.InitialAlliedTeam[i];
                    if (entry == null) continue;
                    for (int c = 0; c < entry.Count; c++)
                    {
                        float side = (allyIdx % 2 == 0) ? -1f : 1f;
                        int rank = allyIdx / 2;
                        Vector3 pos = shipLocal + right * (side * (48f + rank * 32f)) + fwd * (18f - rank * 20f) + Vector3.up * (((allyIdx % 3) - 1) * 10f);
                        int prevCount = _fleetShipObjects.Count;
                        int agentIdx = SpawnArmadaFleetShip(
                            SpaceFleetFaction.AlliedAnu,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: false,
                            bossTitle: "",
                            callsign: $"ANU-ALLY-{allyIdx + 1}",
                            wingRole: BattleFleetWingRole.Escort);
                        if (agentIdx >= 0 && _fleetShipObjects.Count > prevCount)
                        {
                            var allyGo = _fleetShipObjects[_fleetShipObjects.Count - 1];
                            SpawnTeleportMaterializationVfx(allyGo, SpaceOriginOffset + pos);
                        }
                        allyIdx++;
                    }
                }
            }

            // 2. Spawna as naves inimigas à frente em aproximação frontal (combate ainda pausado durante o diálogo)
            SpawnNextCosmicStoryWave();
            if (_fleetEngine != null) _fleetEngine.PauseCombatForIntro = true;

            // 3. Dispara o diálogo formatado no espaço: Aliados -> Herói ("Pela verdadeira vida, atacar!")
            string heroName = _session?.Journey?.HeroName;
            if (string.IsNullOrWhiteSpace(heroName) && _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                heroName = _session.PlayerSquad[0].Name;

            if (_act1IntroOverlay == null)
                _act1IntroOverlay = PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay.Ensure(transform);

            _act1IntroOverlay.StartInSpaceDialogue(heroName, OnAct1DialogueFinished);
        }

        private void OnAct1DialogueFinished()
        {
            // No instante exato em que o herói termina "Pela verdadeira vida, atacar!", o combate espacial começa!
            IsCosmicAct1IntroPaused = false;
            if (_fleetEngine != null)
                _fleetEngine.PauseCombatForIntro = false;

            ApplyJetFlightCursorLock(wantLocked: !GameCursorTheme.IsUiPointerRequired);
            OnToastMessage?.Invoke(TLocal(
                "✦ PELA VERDADEIRA VIDA, ATACAR! Destrua as naves inimigas para chegar até a Nave-Mãe!",
                "✦ FOR TRUE LIFE, ATTACK! Destroy the hostile ships to reach the MotherShip!"));
            if (ActiveCosmicStoryAct != null)
                OnCosmicStoryBattleStarted?.Invoke(ActiveCosmicStoryAct);
        }

        private void SpawnTeleportMaterializationVfx(GameObject shipGo, Vector3 worldPos)
        {
            // Ondas de energia ciano + dourado de teletransporte/dobra
            SpawnUniqueRingWaveVfx(worldPos, new Color(0.24f, 0.94f, 1.00f), 2.5f, 34f, 0.95f);
            SpawnUniqueRingWaveVfx(worldPos, new Color(1.00f, 0.84f, 0.36f), 1.5f, 22f, 0.72f);

            GameObject beamGo = null;
            Material beamMat = null;
            if (_fleetRoot != null)
            {
                beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beamGo.name = "AlliedWarpMaterializeBeam";
                beamGo.transform.position = worldPos;
                beamGo.transform.localScale = new Vector3(5.5f, 45f, 5.5f);
                var col = beamGo.GetComponent<Collider>();
                if (col != null) SafeDestroy(col);
                var mr = beamGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                    if (sh != null)
                    {
                        beamMat = new Material(sh);
                        if (beamMat.HasProperty("_BaseColor")) beamMat.SetColor("_BaseColor", new Color(0.32f, 0.96f, 1.00f, 0.65f));
                        if (beamMat.HasProperty("_Color")) beamMat.SetColor("_Color", new Color(0.32f, 0.96f, 1.00f, 0.65f));
                        mr.sharedMaterial = beamMat;
                    }
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            if (shipGo != null)
            {
                Vector3 targetScale = shipGo.transform.localScale;
                shipGo.transform.localScale = targetScale * 0.05f;
                _activeWarpMaterializations.Add(new WarpMaterializeEntry
                {
                    ShipTransform = shipGo.transform,
                    TargetScale = targetScale,
                    BeamGo = beamGo,
                    BeamMat = beamMat,
                    Elapsed = 0f,
                    Duration = 0.95f
                });
            }
            else if (beamGo != null)
            {
                SafeDestroy(beamGo);
                if (beamMat != null) SafeDestroy(beamMat);
            }
        }

        private void TickAct1IntroAndMaterializations(float dt)
        {
            if (_act1WaitingForModal && _act1CameraSettleTimer >= 0f)
            {
                _act1CameraSettleTimer -= dt;
                if (_act1CameraSettleTimer <= 0f)
                {
                    _act1CameraSettleTimer = -1f;
                    if (_act1IntroOverlay == null)
                        _act1IntroOverlay = PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay.Ensure(transform);
                    _act1IntroOverlay.ShowMission1Modal(OnAct1Mission1ModalAccepted);
                }
            }

            for (int i = _activeWarpMaterializations.Count - 1; i >= 0; i--)
            {
                var m = _activeWarpMaterializations[i];
                m.Elapsed += dt;
                float t = Mathf.Clamp01(m.Elapsed / Mathf.Max(0.1f, m.Duration));
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                if (m.ShipTransform != null)
                    m.ShipTransform.localScale = Vector3.Lerp(m.TargetScale * 0.05f, m.TargetScale, ease);
                if (m.BeamGo != null)
                {
                    float w = Mathf.Lerp(6.0f, 0.08f, t);
                    m.BeamGo.transform.localScale = new Vector3(w, 45f * (1f - t * 0.4f), w);
                }
                if (t >= 1f)
                {
                    if (m.ShipTransform != null) m.ShipTransform.localScale = m.TargetScale;
                    if (m.BeamGo != null) SafeDestroy(m.BeamGo);
                    if (m.BeamMat != null) SafeDestroy(m.BeamMat);
                    _activeWarpMaterializations.RemoveAt(i);
                }
            }
        }

        private void CleanupWarpMaterializations()
        {
            for (int i = 0; i < _activeWarpMaterializations.Count; i++)
            {
                var m = _activeWarpMaterializations[i];
                if (m.ShipTransform != null) m.ShipTransform.localScale = m.TargetScale;
                if (m.BeamGo != null) SafeDestroy(m.BeamGo);
                if (m.BeamMat != null) SafeDestroy(m.BeamMat);
            }
            _activeWarpMaterializations.Clear();
        }

        public bool StartCosmicStoryAct(string actId)
        {
            if (_worldRoot == null || PhysicsWorld?.Ship == null) return false;
            if (string.Equals(actId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
                return BeginCosmicAct1IntroSequence();
            var act = CosmicStoryCampaignCatalog.GetAct(actId);
            if (act == null) return false;

            IsCosmicStoryBattleActive = true;
            ActiveCosmicStoryAct = act;
            CosmicStoryCurrentWave = 0;
            CosmicStoryEnemiesDestroyed = 0;
            CosmicStoryTotalEnemiesInAct = CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act);
            CosmicStoryBattleResolved = false;
            CosmicStoryVictory = false;
            CosmicStoryBossAlive = false;
            CosmicStoryActiveBossName = "";
            CosmicStoryActiveBossHpNormalized = 0f;
            _storyBossAgentIndices.Clear();
            _storyWaveTransitionTimer = 0f;

            // Recarrega os vitais do jogador e da Nave-Mãe para a batalha épica!
            SyncMothershipStatsToPhysics(refillVitals: true);
            ActiveUniqueSkills.ResetRuntimeTimers();

            // Reinicia a simulação de frota no setor atual do jogador
            ClearFleetBattleResources();
            _fleetEngine = new SpaceFleetSimulationEngine(MaxFleetAgentsCapacity, MaxInstancedFleetBoltsPerFaction);
            _fleetEngine.SetTacticalOrder(SpaceFleetTacticalOrder.FreeBreakOrbit_F3);

            var rootGo = new GameObject("OrbitalFleetBattleRoot");
            _fleetRoot = rootGo.transform;
            _fleetRoot.SetParent(_worldRoot, false);
            _fleetRoot.localPosition = Vector3.zero;
            EnsureFleetInstancedLaserResources();

            _storyArenaCenterLocal = new Vector3(
                PhysicsWorld.Ship.Position.X,
                PhysicsWorld.Ship.Position.Y,
                PhysicsWorld.Ship.Position.Z);

            // 1. TIME ANU: TODA A FROTA CONSTRUÍDA NO HANGAR + REFORÇOS CANÔNICOS DO ATO!
            int playerFleetSpawned = SpawnPlayerBuiltHangarFleet(_storyArenaCenterLocal);

            int npcIdx = 0;
            if (act.InitialAlliedTeam != null)
            {
                for (int i = 0; i < act.InitialAlliedTeam.Count; i++)
                {
                    var entry = act.InitialAlliedTeam[i];
                    if (entry == null) continue;
                    for (int c = 0; c < entry.Count; c++)
                    {
                        float side = (npcIdx % 2 == 0) ? -1f : 1f;
                        int rank = npcIdx / 2;
                        Vector3 pos = _storyArenaCenterLocal + new Vector3(side * (95f + rank * 42f), ((npcIdx % 3) - 1) * 22f, -35f - rank * 26f);
                        SpawnArmadaFleetShip(
                            SpaceFleetFaction.AlliedAnu,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: false,
                            bossTitle: "",
                            callsign: $"ANU-ALLY-{npcIdx + 1}",
                            wingRole: BattleFleetWingRole.Escort);
                        npcIdx++;
                    }
                }
            }

            if (_session?.CosmicStory != null)
                _session.CosmicStory.ActiveActId = act.ActId;

            PushCommanderRadio(
                act.OpeningRadioSpeaker,
                TLocal(act.OpeningRadioPt, act.OpeningRadioEn),
                act.ArenaThemeHex,
                7.5f);

            OnToastMessage?.Invoke(TLocal(
                $"✦ MODO HISTÓRIA CÓSMICO: {act.CodeLabel} — {act.TitlePt} ({playerFleetSpawned} naves do seu Hangar + {npcIdx} reforços ANU)!",
                $"✦ COSMIC STORY MODE: {act.CodeLabel} — {act.TitleEn} ({playerFleetSpawned} Hangar ships + {npcIdx} ANU allies)!"));

            SpawnNextCosmicStoryWave();
            OnCosmicStoryBattleStarted?.Invoke(act);
            return true;
        }

        private void SpawnNextCosmicStoryWave()
        {
            if (ActiveCosmicStoryAct?.Waves == null) return;
            int nextIndex = CosmicStoryCurrentWave; // 0-based
            if (nextIndex >= ActiveCosmicStoryAct.Waves.Count) return;

            CosmicStoryCurrentWave = nextIndex + 1;
            var wave = ActiveCosmicStoryAct.Waves[nextIndex];
            _storyBossAgentIndices.Clear();
            CosmicStoryBossAlive = false;
            CosmicStoryActiveBossName = "";

            Vector3 shipLocal = PhysicsWorld?.Ship != null
                ? new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z)
                : _storyArenaCenterLocal;
            Vector3 fwd = _shipRoot != null ? _shipRoot.transform.forward : Vector3.forward;
            Vector3 right = _shipRoot != null ? _shipRoot.transform.right : Vector3.right;

            // Reforços aliados da onda!
            if (wave.AlliedReinforcements != null && wave.AlliedReinforcements.Count > 0)
            {
                int rIdx = 0;
                for (int i = 0; i < wave.AlliedReinforcements.Count; i++)
                {
                    var entry = wave.AlliedReinforcements[i];
                    for (int c = 0; c < entry.Count; c++)
                    {
                        float side = (rIdx % 2 == 0) ? -1f : 1f;
                        Vector3 pos = shipLocal - fwd * 90f + right * (side * (75f + rIdx * 28f)) + Vector3.up * (((rIdx % 3) - 1) * 20f);
                        SpawnArmadaFleetShip(
                            SpaceFleetFaction.AlliedAnu,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: false,
                            bossTitle: "",
                            callsign: $"REINF-{rIdx + 1}",
                            wingRole: BattleFleetWingRole.Vanguard);
                        SpawnUniqueRingWaveVfx(SpaceOriginOffset + pos, new Color(0.26f, 0.92f, 1.00f), 4f, 26f, 0.95f);
                        rIdx++;
                    }
                }
            }

            // Onda Inimiga Arconte!
            int hIdx = 0;
            if (wave.HostileShips != null)
            {
                for (int i = 0; i < wave.HostileShips.Count; i++)
                {
                    var entry = wave.HostileShips[i];
                    for (int c = 0; c < entry.Count; c++)
                    {
                        float spreadX = entry.IsBoss ? (c == 0 ? 0f : (c % 2 == 0 ? 115f : -115f))
                                      : ((hIdx % 5) - 2) * 78f;
                        float distFwd = entry.IsBoss ? 440f : (340f + (hIdx / 5) * 85f);
                        float elev = entry.IsBoss ? 12f : (((hIdx % 3) - 1) * 34f);

                        Vector3 pos = shipLocal + fwd * distFwd + right * spreadX + Vector3.up * elev;
                        int agentIdx = SpawnArmadaFleetShip(
                            SpaceFleetFaction.HostileArchon,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: entry.IsBoss,
                            bossTitle: TLocal(entry.BossTitlePt, entry.BossTitleEn),
                            callsign: entry.IsBoss ? "BOSS-ARCONTE" : $"ARC-W{CosmicStoryCurrentWave}-{hIdx + 1}",
                            wingRole: BattleFleetWingRole.Vanguard);

                        if (entry.IsBoss && agentIdx >= 0)
                        {
                            _storyBossAgentIndices.Add(agentIdx);
                            CosmicStoryBossAlive = true;
                            CosmicStoryActiveBossName = string.IsNullOrEmpty(entry.BossTitlePt)
                                ? PlayableShipCatalog.Get(entry.ShipCatalogId).NamePt
                                : TLocal(entry.BossTitlePt, entry.BossTitleEn);
                        }
                        SpawnUniqueRingWaveVfx(SpaceOriginOffset + pos, new Color(0.95f, 0.22f, 0.56f), 5f, entry.IsBoss ? 68f : 24f, 1.1f);
                        hIdx++;
                    }
                }
            }

            _storyLastAliveHostiles = _fleetEngine != null ? _fleetEngine.AliveHostileCount : 0;
            PushCommanderRadio(
                ActiveCosmicStoryAct.OpeningRadioSpeaker,
                TLocal(wave.RadioWarningPt, wave.RadioWarningEn),
                CosmicStoryBossAlive ? "#FF3068" : ActiveCosmicStoryAct.ArenaThemeHex,
                6.5f);
        }

        private void TickCosmicStoryBattle(float dt)
        {
            TickAct1IntroAndMaterializations(dt);

            if (RadioDisplayTimer > 0f)
                RadioDisplayTimer = Mathf.Max(0f, RadioDisplayTimer - dt);

            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null)
                return;

            // Durante a introdução do Ato 1 (modal + diálogo), não avalia derrota/vitória ainda
            if (IsCosmicAct1IntroPaused)
                return;

            int aliveAllied = _fleetEngine.AliveAlliedCount;
            int aliveHostile = _fleetEngine.AliveHostileCount;

            if (aliveHostile < _storyLastAliveHostiles)
                CosmicStoryEnemiesDestroyed += (_storyLastAliveHostiles - aliveHostile);
            _storyLastAliveHostiles = aliveHostile;

            CosmicStoryTeamAnuAlive = (CombatState.CurrentHullHp > 0.5f ? 1 : 0) + aliveAllied;
            CosmicStoryTeamArchonAlive = aliveHostile;

            // Atualiza barra de vida do Chefe da Onda
            if (_storyBossAgentIndices.Count > 0)
            {
                var agents = _fleetEngine.CurrentAgents;
                float hpSum = 0f, maxSum = 0f;
                bool anyAlive = false;
                for (int i = 0; i < _storyBossAgentIndices.Count; i++)
                {
                    int idx = _storyBossAgentIndices[i];
                    if (idx < 0 || idx >= _fleetEngine.AgentCount) continue;
                    maxSum += agents[idx].MaxHealth;
                    if (agents[idx].Alive == 1)
                    {
                        hpSum += agents[idx].Health;
                        anyAlive = true;
                    }
                }
                CosmicStoryBossAlive = anyAlive;
                CosmicStoryActiveBossHpNormalized = maxSum > 0.1f ? Mathf.Clamp01(hpSum / maxSum) : 0f;
            }

            if (CosmicStoryBattleResolved) return;

            // Derrota (casco da Nave-Mãe destruído)
            if (CombatState.CurrentHullHp <= 0.1f)
            {
                CosmicStoryBattleResolved = true;
                CosmicStoryVictory = false;
                LastCosmicStoryCompletion = new CosmicStoryCompletionResult
                {
                    Ok = false,
                    ActId = ActiveCosmicStoryAct.ActId,
                    SummaryMessage = TLocal(
                        "Nave-Mãe avariada! Recue ao Hangar, reforce sua Frota de Batalha e tente novamente!",
                        "Flagship disabled! Return to the Hangar, reinforce your Battle Fleet, and try again!")
                };
                PushCommanderRadio(
                    "PONTE DE EMERGÊNCIA",
                    LastCosmicStoryCompletion.SummaryMessage,
                    "#FF4B64",
                    8f);
                OnCosmicStoryBattleEnded?.Invoke(false, LastCosmicStoryCompletion);
                return;
            }

            // Onda derrotada → próxima onda ou VITÓRIA ÉPICA!
            if (aliveHostile <= 0)
            {
                if (CosmicStoryCurrentWave < CosmicStoryTotalWaves)
                {
                    _storyWaveTransitionTimer += dt;
                    if (_storyWaveTransitionTimer >= 2.2f)
                    {
                        _storyWaveTransitionTimer = 0f;
                        SpawnNextCosmicStoryWave();
                    }
                }
                else
                {
                    CosmicStoryBattleResolved = true;
                    CosmicStoryVictory = true;
                    LastCosmicStoryCompletion = _session != null
                        ? _session.CompleteCosmicStoryAct(ActiveCosmicStoryAct.ActId, CosmicStoryEnemiesDestroyed)
                        : new CosmicStoryCompletionResult { Ok = true, ActId = ActiveCosmicStoryAct.ActId };

                    if (string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
                    {
                        _session?.Journey?.CompleteCosmicAct01AndRevealMotherShip();
                        OnRadarDiscoveryChanged?.Invoke();
                        OnToastMessage?.Invoke(TLocal(
                            "✦ ATO 1 CONCLUÍDO! A Nave-Mãe Planetária foi revelada no radar — aproxime-se e acople para embarcar!",
                            "✦ ACT 1 COMPLETE! The Planetary MotherShip is now revealed on radar — approach and dock to board!"));
                    }

                    PushCommanderRadio(
                        ActiveCosmicStoryAct.OpeningRadioSpeaker,
                        TLocal(ActiveCosmicStoryAct.VictoryRadioPt, ActiveCosmicStoryAct.VictoryRadioEn),
                        "#FFD858",
                        9.5f);
                    OnToastMessage?.Invoke(LastCosmicStoryCompletion.SummaryMessage);
                    OnCosmicStoryBattleEnded?.Invoke(true, LastCosmicStoryCompletion);
                }
            }
        }

        public void AbortCosmicStoryBattle()
        {
            IsCosmicAct1IntroPaused = false;
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            _act1IntroOverlay?.HideAll();
            CleanupWarpMaterializations();
            if (!IsCosmicStoryBattleActive) return;
            IsCosmicStoryBattleActive = false;
            ActiveCosmicStoryAct = null;
            CosmicStoryBattleResolved = false;
            CosmicStoryBossAlive = false;
            _storyBossAgentIndices.Clear();
            BuildOrbitalFleetBattleSquadrons();
            OnToastMessage?.Invoke(TLocal(
                "Modo História Cósmico encerrado — retornando à patrulha orbital livre com sua frota.",
                "Cosmic Story Mode ended — returning to free orbital patrol with your fleet."));
        }
    }
}
