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

        private readonly List<int> _storyBossAgentIndices = new List<int>(4);
        private float _storyWaveTransitionTimer;
        private int _storyLastAliveHostiles;
        private Vector3 _storyArenaCenterLocal;

        public void PushCommanderRadio(string speaker, string message, string accentHex = "#38E0FF", float duration = 6.5f)
        {
            LastRadioSpeaker = speaker ?? "PONTE ANU";
            LastRadioMessage = message ?? "";
            LastRadioAccentHex = string.IsNullOrEmpty(accentHex) ? "#38E0FF" : accentHex;
            RadioDisplayTimer = Mathf.Max(2.5f, duration);
            OnCommanderRadioTransmission?.Invoke(LastRadioSpeaker, LastRadioMessage, LastRadioAccentHex);
        }

        public bool StartCosmicStoryAct(string actId)
        {
            if (_worldRoot == null || PhysicsWorld?.Ship == null) return false;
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
            if (RadioDisplayTimer > 0f)
                RadioDisplayTimer = Mathf.Max(0f, RadioDisplayTimer - dt);

            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null)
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
