using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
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
        public CosmicMissionCompletionEvent LastCosmicMissionCompletionEvent { get; private set; }

        public string LastRadioSpeaker { get; private set; } = "";
        public string LastRadioMessage { get; private set; } = "";
        public string LastRadioAccentHex { get; private set; } = "#38E0FF";
        public float RadioDisplayTimer { get; private set; }

        public event Action<CosmicStoryActDefinition> OnCosmicStoryBattleStarted;
        public event Action<bool, CosmicStoryCompletionResult> OnCosmicStoryBattleEnded;
        public event Action<CosmicMissionCompletionEvent> OnCosmicStoryMissionCompleted;
        public event Action<string, string, string> OnCommanderRadioTransmission;
        public event Action OnRadarDiscoveryChanged;

        /// <summary>True durante a abertura cinematográfica do Ato 1 do Cosmos (vídeo -> modal -> materialização -> diálogo).</summary>
        public bool IsCosmicAct1IntroPaused { get; private set; }
        /// <summary>True enquanto toca o vídeo de entrada ou o vídeo de vitória/atracagem do Ato 1.</summary>
        public bool IsAct1CutscenePlaying { get; private set; }
        private bool IsProtectedObjectiveActive(CosmicStoryActDefinition act)
        {
            if (act == null) return false;
            if (act.ProtectMothershipObjective) return true;
            var state = ActiveCosmicMechanicState;
            if (state != null && string.Equals(state.ActId, act.ActId, StringComparison.OrdinalIgnoreCase))
            {
                var spec = CosmicActMechanicsRules.GetSpec(state.ActId);
                if (spec != null && spec.ProtectObjective) return true;
            }
            var actSpec = CosmicActMechanicsRules.GetSpec(act.ActId);
            return actSpec != null && actSpec.ProtectObjective;
        }

        public bool IsMothershipDefenseMissionActive =>
            IsCosmicStoryBattleActive && IsProtectedObjectiveActive(ActiveCosmicStoryAct);
        public bool IsPlayerKillQuotaMissionActive =>
            IsCosmicStoryBattleActive && CosmicStoryPlayerKillsRequired > 0;
        private bool IsAct1MothershipDefenseActive =>
            IsCosmicStoryBattleActive
            && ActiveCosmicStoryAct != null
            && string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);

        internal Vector3 GetCosmicStoryObjectiveAnchorLocal()
        {
            if (IsAct1MothershipDefenseActive)
                return GetMothershipLocalPosition();
            if (ActiveCosmicStoryAct != null && IsProtectedObjectiveActive(ActiveCosmicStoryAct))
            {
                if (TryGetLiveProtectedObjectiveAnchorLocal(out Vector3 liveAnchor))
                    return liveAnchor;
                return _storyArenaCenterLocal;
            }
            return PhysicsWorld?.Ship != null
                ? new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z)
                : _storyArenaCenterLocal;
        }

        private bool TryGetLiveProtectedObjectiveAnchorLocal(out Vector3 anchorLocal)
        {
            anchorLocal = _storyArenaCenterLocal;
            if (ActiveCosmicStoryAct == null) return false;

            if (string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase)
                && _fleetEngine != null && _storyArkAgentIndex >= 0 && _storyArkAgentIndex < _fleetEngine.AgentCount)
            {
                var agents = _fleetEngine.CurrentAgents;
                if (agents != null && _storyArkAgentIndex < agents.Length && agents[_storyArkAgentIndex].Alive == 1)
                {
                    var p = agents[_storyArkAgentIndex].Position;
                    anchorLocal = new Vector3(p.X, p.Y, p.Z);
                    return true;
                }
            }

            if (string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act9Id, StringComparison.OrdinalIgnoreCase)
                && _cosmicFreighters.Count > 0)
            {
                Vector3 sum = Vector3.zero;
                int alive = 0;
                for (int i = 0; i < _cosmicFreighters.Count; i++)
                {
                    var f = _cosmicFreighters[i];
                    if (f != null && f.Alive)
                    {
                        sum += f.Root != null ? f.Root.transform.localPosition : f.LocalPos;
                        alive++;
                    }
                }
                if (alive > 0)
                {
                    anchorLocal = sum / alive;
                    return true;
                }
            }

            return false;
        }
        public int CosmicStoryPlayerKills { get; private set; }
        public int CosmicStoryPlayerKillsRequired { get; private set; }
        public float MothershipDefenseHp { get; private set; }
        public float MothershipDefenseMaxHp { get; private set; }
        public float MothershipDefenseShield { get; private set; }
        public float MothershipDefenseMaxShield { get; private set; }
        public float MothershipDefenseHpNormalized =>
            MothershipDefenseMaxHp > 0.1f ? Mathf.Clamp01(MothershipDefenseHp / MothershipDefenseMaxHp) : 1f;
        public float MothershipDefenseShieldNormalized =>
            MothershipDefenseMaxShield > 0.1f ? Mathf.Clamp01(MothershipDefenseShield / MothershipDefenseMaxShield) : 1f;
        public bool HasPendingAct1AfterTutorial => _pendingAct1AfterTutorial;

        public event Action<bool> OnAct1CutsceneStateChanged;
        public bool HasDeferredStoryActAfterLaunchVideo => !string.IsNullOrEmpty(_deferredStoryActAfterLaunchVideo);

        private sealed class WarpMaterializeEntry
        {
            public Transform ShipTransform;
            public Vector3 TargetScale;
            public GameObject BeamGo;
            public Material BeamMat;
            public Vector3 BeamCenterPos;
            public bool UsesCosmicHdr;
            public float Elapsed;
            public float Duration;
        }

        private const string WarpBeamMeshResourcePath = "Models/VFX/vfx_beam_tube";
        private const string WarpBeamShaderResourcePath = "Shaders/PD_CosmicLaserBeamHDR";
        private const string WarpBeamShaderName = "PlanetDiscover/VFX/CosmicLaserBeamHDR";
        private const string WarpBeamPlasmaTexResourcePath = "Textures/VFX/Laser/vfx_laser_beam_plasma_tile";
        private const float WarpBeamInitialWidth = 2.4f;
        private const float WarpBeamHeight = 45f;
        private const float WarpBeamInitialChargePulse = 0.85f;
        private const float DynamicProtectedObjectiveRadiusMeters = 24f;
        private const float MothershipWarningSfxCooldownSeconds = 2.5f;
        private static readonly Color WarpBeamHdrCore = new Color(1.65f, 3.20f, 3.60f, 1f);
        private static readonly Color WarpBeamHdrGlow = new Color(0.58f, 2.26f, 2.40f, 1f);
        private static readonly Color WarpBeamHdrOuter = new Color(0.18f, 0.48f, 1.65f, 1f);
        private static readonly Color WarpBeamFallbackTint = new Color(0.32f, 0.96f, 1.00f, 0.65f);

        private const string Act1SettleInvulnerableOwnerId = "cosmic-act1-settle";
        private readonly List<int> _storyBossAgentIndices = new List<int>(4);
        private readonly List<WarpMaterializeEntry> _activeWarpMaterializations = new List<WarpMaterializeEntry>(8);
        private float _storyWaveTransitionTimer;
        private int _storyLastAliveHostiles;
        private int _storyTotalHostilesSpawned;
        private int _storyArkAgentIndex = -1;
        private Vector3 _storyArenaCenterLocal;
        private float _act1CameraSettleTimer = -1f;
        private bool _act1WaitingForModal;
        private bool _act1SettleInvulnHeld;
        private bool _act1BattlefieldSpawned;
        private bool _act1VictoryFinishedEmitted;
        private float _cosmicStoryElapsedSeconds;
        private bool _pendingAct1AfterTutorial;
        private string _deferredStoryActAfterLaunchVideo;
        private float _mothershipShieldRegenDelay;
        private float _mothershipShieldPulse;
        private float _mothershipImpactVfxCooldown;
        private float _mothershipWarningSfxCooldown;
        private int _act1ReplacementCounter;
        private bool _mothershipWarned60;
        private bool _mothershipWarned30;
        private PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay _act1IntroOverlay;

        private void ReleaseAct1SettleInvulnerability()
        {
            _act1SettleInvulnHeld = false;
            InvulnerabilityGuard.Release(Act1SettleInvulnerableOwnerId);
        }

        private void SetAct1CutscenePlaying(bool playing)
        {
            if (IsAct1CutscenePlaying == playing) return;
            IsAct1CutscenePlaying = playing;
            OnAct1CutsceneStateChanged?.Invoke(playing);
        }

        public void QueueAct1AfterTutorial()
        {
            _pendingAct1AfterTutorial = true;
        }

        public void NotifySpaceFlightLaunchVideoFinished(bool isTutorialOpen)
        {
            if (!IsActive) return;
            if (_session != null && _session.TryAutoSaveOnFirstSpaceEntry(out int autoSlot) && autoSlot >= 0)
            {
                OnToastMessage?.Invoke(autoSlot >= 1
                    ? TLocal($"Progresso salvo automaticamente (Slot {autoSlot}).", $"Progress auto-saved (Slot {autoSlot}).")
                    : TLocal("Progresso salvo automaticamente no Espaço.", "Progress auto-saved in Space."));
            }
            string deferredAct = _deferredStoryActAfterLaunchVideo;
            _deferredStoryActAfterLaunchVideo = null;

            if (isTutorialOpen)
            {
                if (string.Equals(deferredAct, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
                    _pendingAct1AfterTutorial = true;
                else if (!string.IsNullOrEmpty(deferredAct))
                    _deferredStoryActAfterLaunchVideo = deferredAct;
                return;
            }

            if (_pendingAct1AfterTutorial)
            {
                GameSettingsManager.EnsureLoaded();
                if (!GameSettingsManager.HasSeenSpaceFlightTutorial)
                    return;
                _pendingAct1AfterTutorial = false;
                if (!IsCosmicStoryBattleActive && (_session?.Journey == null || !_session.Journey.CosmicAct01Completed))
                    BeginCosmicAct1IntroSequence();
                return;
            }

            if (!string.IsNullOrEmpty(deferredAct) && !IsCosmicStoryBattleActive)
                StartCosmicStoryAct(deferredAct);
        }

        public void NotifySpaceFlightTutorialClosed()
        {
            GameSettingsManager.EnsureLoaded();
            if (!GameSettingsManager.HasSeenSpaceFlightTutorial) return;
            if (!IsActive || IsCosmicStoryBattleActive) return;

            if (_pendingAct1AfterTutorial)
            {
                _pendingAct1AfterTutorial = false;
                _deferredStoryActAfterLaunchVideo = null;
                if (_session?.Journey != null && _session.Journey.CosmicAct01Completed)
                    return;
                BeginCosmicAct1IntroSequence();
                return;
            }

            if (!string.IsNullOrEmpty(_deferredStoryActAfterLaunchVideo))
            {
                string nextAct = _deferredStoryActAfterLaunchVideo;
                _deferredStoryActAfterLaunchVideo = null;
                StartCosmicStoryAct(nextAct);
            }
        }

        private CelestialBodyPhysicsState GetPlanetaryMothershipHub()
        {
            if (PhysicsWorld?.OrbitalHubs == null) return null;
            for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
            {
                var h = PhysicsWorld.OrbitalHubs[i];
                if (h != null && string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
                    return h;
            }
            return null;
        }

        private Vector3 GetMothershipLocalPosition()
        {
            var hub = GetPlanetaryMothershipHub();
            if (hub != null) return ToV3(hub.Position);
            if (_planetaryMothershipVisual != null) return _planetaryMothershipVisual.position - SpaceOriginOffset;
            return PhysicsWorld?.Ship != null ? ToV3(PhysicsWorld.Ship.Position) : Vector3.zero;
        }

        private void PositionPlayerNearMothershipFacingIt(float distanceMeters, float sideOffsetMeters, float elevMeters)
        {
            if (PhysicsWorld?.Ship == null) return;
            var hub = GetPlanetaryMothershipHub();
            Vector3 msPos = GetMothershipLocalPosition();
            Vector3 msFwd = Vector3.forward;
            if (hub != null && hub.Velocity.SqrMagnitude > 0.001f)
                msFwd = ToV3(hub.Velocity).normalized;
            Vector3 msRight = Vector3.Cross(Vector3.up, msFwd).normalized;
            if (msRight.sqrMagnitude < 0.001f) msRight = Vector3.right;

            Vector3 spawnPos = msPos - msFwd * distanceMeters + msRight * sideOffsetMeters + Vector3.up * elevMeters;
            Vector3 lookDir = (msPos - spawnPos).normalized;
            PhysicsWorld.Ship.Position = new CosmicVec3(spawnPos.x, spawnPos.y, spawnPos.z);
            PhysicsWorld.Ship.Velocity = hub != null ? hub.Velocity : CosmicVec3.Zero;
            PhysicsWorld.Ship.LocalAngularVelocity = CosmicVec3.Zero;
            PhysicsWorld.Ship.CruiseThrottleRatio = 0f;
            Quaternion q = Quaternion.LookRotation(lookDir, Vector3.up);
            PhysicsWorld.Ship.Orientation = new CosmicQuat(q.x, q.y, q.z, q.w);
            SyncAllVisuals(0f);
            SnapCameraBehindShip();
        }

        // Sem esfera/domo unlit envolvendo a Nave-Mãe Planetária (a cúpula anterior gerava um oval sólido ciano-branco sobre o casco e o sol).

        public void PushCommanderRadio(string speaker, string message, string accentHex = "#38E0FF", float duration = 6.5f)
        {
            LastRadioSpeaker = speaker ?? "PONTE ANU";
            LastRadioMessage = message ?? "";
            LastRadioAccentHex = string.IsNullOrEmpty(accentHex) ? "#38E0FF" : accentHex;
            RadioDisplayTimer = Mathf.Max(2.5f, duration);
            OnCommanderRadioTransmission?.Invoke(LastRadioSpeaker, LastRadioMessage, LastRadioAccentHex);
        }

        /// <summary>
        /// Sequência oficial do Ato I do Cosmos ("Proteger a Nave-Mãe"):
        /// 1) Vídeo 3D de entrada da nossa nave chegando para proteger a Nave-Mãe sob ataque;
        /// 2) Posiciona o jogador diante da Nave-Mãe Planetária real e exibe o modal da Missão 1;
        /// 3) Ao confirmar: aliados + 10 naves Arconte atacando a Nave-Mãe (com vida, escudo e contra-ataque);
        /// 4) Ao jogador abater pessoalmente 10 naves inimigas -> vitória e vídeo 3D de atracagem na Nave-Mãe!
        /// </summary>
        public bool BeginCosmicAct1IntroSequence()
        {
            if (_worldRoot == null || PhysicsWorld?.Ship == null) return false;
            var act = CosmicStoryCampaignCatalog.GetAct(CosmicStoryCampaignCatalog.Act1Id);
            if (act == null) return false;

            _pendingAct1AfterTutorial = false;
            IsCosmicAct1IntroPaused = true;
            IsCosmicStoryBattleActive = true;
            ActiveCosmicStoryAct = act;
            CosmicStoryCurrentWave = 0;
            CosmicStoryEnemiesDestroyed = 0;
            CosmicStoryPlayerKills = 0;
            CosmicStoryPlayerKillsRequired = act.RequiredPlayerKills > 0 ? act.RequiredPlayerKills : 10;
            CosmicStoryTotalEnemiesInAct = Math.Max(CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act), CosmicStoryPlayerKillsRequired);
            MothershipDefenseMaxHp = act.MothershipMaxHp > 0f ? act.MothershipMaxHp : 5000f;
            MothershipDefenseHp = MothershipDefenseMaxHp;
            MothershipDefenseMaxShield = act.MothershipMaxShield > 0f ? act.MothershipMaxShield : 2000f;
            MothershipDefenseShield = MothershipDefenseMaxShield;
            _mothershipShieldRegenDelay = 0f;
            _mothershipShieldPulse = 0.25f;
            _mothershipImpactVfxCooldown = 0f;
            _mothershipWarningSfxCooldown = 0f;
            _storyTotalHostilesSpawned = 0;
            _storyArkAgentIndex = -1;
            _act1ReplacementCounter = 0;
            _act1BattlefieldSpawned = false;
            _act1VictoryFinishedEmitted = false;
            _cosmicStoryElapsedSeconds = 0f;
            _cosmicMechStartElapsed = 0f;
            _mothershipWarned60 = false;
            _mothershipWarned30 = false;

            CosmicStoryBattleResolved = false;
            CosmicStoryVictory = false;
            CosmicStoryBossAlive = false;
            CosmicStoryActiveBossName = "";
            CosmicStoryActiveBossHpNormalized = 0f;
            LastCosmicStoryCompletion = default;
            LastCosmicMissionCompletionEvent = null;
            LastCompletedCosmicActSummary = null;
            _storyBossAgentIndices.Clear();
            _storyWaveTransitionTimer = 0f;
            CleanupWarpMaterializations();
            ClearCosmicActMechanics();

            SyncMothershipStatsToPhysics(refillVitals: true);
            ActiveUniqueSkills.ResetRuntimeTimers();

            ClearFleetBattleResources();
            _fleetEngine = new SpaceFleetSimulationEngine(MaxFleetAgentsCapacity, MaxInstancedFleetBoltsPerFaction);
            _fleetEngine.SetTacticalOrder(SpaceFleetTacticalOrder.EscortDome_F2);
            _fleetEngine.PauseCombatForIntro = false;
            _fleetEngine.HostilesPrioritizeMothership = true;
            _fleetEngine.MothershipHullRadiusMeters = 175f;
            _fleetEngine.ClearDynamicObjectiveAnchor();
            _fleetEngine.PreventHostileKillsDuringIntro = true;
            // Aliados apoiam visualmente sem roubar todas as kills exigidas do jogador
            _fleetEngine.SetAlliedStoryDamageCapMult(0.32f);
            SyncCosmicStoryTeamCountsFromLiveFleet();

            var rootGo = new GameObject("OrbitalFleetBattleRoot");
            _fleetRoot = rootGo.transform;
            _fleetRoot.SetParent(_worldRoot, false);
            _fleetRoot.localPosition = Vector3.zero;
            EnsureFleetInstancedLaserResources();

            _storyArenaCenterLocal = GetMothershipLocalPosition();
            PositionPlayerNearMothershipFacingIt(distanceMeters: 460f, sideOffsetMeters: -135f, elevMeters: 46f);

            if (_session?.CosmicStory != null)
                _session.CosmicStory.ActiveActId = act.ActId;

            ApplyJetFlightCursorLock(wantLocked: false);
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            ReleaseAct1SettleInvulnerability();

            // Toca o vídeo 3D real de entrada (nossa nave chegando para proteger a Nave-Mãe sob ataque)
            if (Application.isPlaying)
            {
                SetAct1CutscenePlaying(true);
                var cutscene = CutsceneVideoOverlayController.EnsureGlobal();
                bool started = cutscene.TryPlayStoryCutscene(
                    CutsceneVideoOverlayController.CosmicAct1IntroVideoRelativePath,
                    _ => OnAct1IntroVideoFinished(),
                    hideHud: true,
                    playVideoAudio: false);
                if (!started)
                    OnAct1IntroVideoFinished();
            }
            else
            {
                OnAct1IntroVideoFinished();
            }
            return true;
        }

        private void SpawnAct1DefenseBattlefield(bool withMaterializeFx)
        {
            if (_act1BattlefieldSpawned || ActiveCosmicStoryAct == null || _fleetEngine == null || PhysicsWorld?.Ship == null)
                return;

            _act1BattlefieldSpawned = true;
            Vector3 msLocal = GetMothershipLocalPosition();
            _storyArenaCenterLocal = msLocal;
            Vector3 shipLocal = new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z);
            Vector3 right = _shipRoot != null ? _shipRoot.transform.right : Vector3.right;
            Vector3 fwd = _shipRoot != null ? _shipRoot.transform.forward : Vector3.forward;

            // 1. Caças/Fragatas aliadas ANU de escolta ao redor da Nave-Mãe e do jogador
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
                        Vector3 pos = shipLocal + right * (side * (56f + rank * 34f)) + fwd * (42f - rank * 16f) + Vector3.up * (((allyIdx % 3) - 1) * 14f);
                        int prevCount = _fleetShipObjects.Count;
                        int agentIdx = SpawnArmadaFleetShip(
                            SpaceFleetFaction.AlliedAnu,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: false,
                            bossTitle: "",
                            callsign: $"ANU-ESC-{allyIdx + 1}",
                            wingRole: BattleFleetWingRole.Escort);
                        if (withMaterializeFx && agentIdx >= 0 && _fleetShipObjects.Count > prevCount)
                            SpawnTeleportMaterializationVfx(_fleetShipObjects[_fleetShipObjects.Count - 1], SpaceOriginOffset + pos);
                        allyIdx++;
                    }
                }
            }

            // 2. Frota mista Arconte (4 classes 3D diferentes) já atacando a Nave-Mãe e levando contra-ataque ao vivo!
            _fleetEngine.PauseCombatForIntro = false;
            _fleetEngine.HostilesPrioritizeMothership = true;
            _fleetEngine.MothershipHullRadiusMeters = 175f;
            _fleetEngine.PreventHostileKillsDuringIntro = IsCosmicAct1IntroPaused || IsAct1CutscenePlaying;
            SpawnNextCosmicStoryWave();
        }

        private void OnAct1IntroVideoFinished()
        {
            bool settled = false;
            try
            {
                if (IsActive && IsCosmicStoryBattleActive && ActiveCosmicStoryAct != null)
                {
                    _act1SettleInvulnHeld = true;
                    InvulnerabilityGuard.SetActive(Act1SettleInvulnerableOwnerId, true, InvulnerabilityReason.IntroDialogue, persistAcrossScenes: false);
                }
                SetAct1CutscenePlaying(false);
                if (!IsActive || !IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null)
                    return;

                _storyArenaCenterLocal = GetMothershipLocalPosition();
                PositionPlayerNearMothershipFacingIt(distanceMeters: 460f, sideOffsetMeters: -135f, elevMeters: 46f);
                // Já inicia a batalha visual (vários tipos de naves atacando a Nave-Mãe e ela revidando!) assim que o vídeo termina
                SpawnAct1DefenseBattlefield(withMaterializeFx: false);
                _act1CameraSettleTimer = 0.35f;
                _act1WaitingForModal = true;
                ApplyJetFlightCursorLock(wantLocked: false);
                settled = true;
            }
            finally
            {
                if (!settled)
                {
                    _act1WaitingForModal = false;
                    _act1CameraSettleTimer = -1f;
                    ReleaseAct1SettleInvulnerability();
                }
            }
        }

        private void OnAct1Mission1ModalAccepted()
        {
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            ReleaseAct1SettleInvulnerability();
            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null || PhysicsWorld?.Ship == null)
            {
                IsCosmicAct1IntroPaused = false;
                return;
            }

            if (!_act1BattlefieldSpawned)
                SpawnAct1DefenseBattlefield(withMaterializeFx: true);

            // Mantém as naves atacando a Nave-Mãe e ela revidando ao vivo durante o diálogo rápido
            string heroName = _session?.Journey?.HeroName;
            if (string.IsNullOrWhiteSpace(heroName) && _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                heroName = _session.PlayerSquad[0].Name;

            if (_act1IntroOverlay == null)
                _act1IntroOverlay = PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay.Ensure(transform);

            _act1IntroOverlay.StartInSpaceDialogue(heroName, OnAct1DialogueFinished);
        }

        private void OnAct1DialogueFinished()
        {
            ReleaseAct1SettleInvulnerability();
            IsCosmicAct1IntroPaused = false;
            if (_fleetEngine != null)
            {
                _fleetEngine.PauseCombatForIntro = false;
                _fleetEngine.HostilesPrioritizeMothership = true;
                _fleetEngine.PreventHostileKillsDuringIntro = false;
            }

            ApplyJetFlightCursorLock(wantLocked: !GameCursorTheme.IsUiPointerRequired);
            OnToastMessage?.Invoke(TLocal(
                $"PROTEJA A NAVE-MÃE! Abata {CosmicStoryPlayerKillsRequired} naves inimigas enquanto ela contra-ataca!",
                $"PROTECT THE MOTHERSHIP! Destroy {CosmicStoryPlayerKillsRequired} hostile ships as it returns fire!"));
            if (ActiveCosmicStoryAct != null)
                OnCosmicStoryBattleStarted?.Invoke(ActiveCosmicStoryAct);
        }

        public void ApplyMothershipDefenseDamage(float rawDamage)
        {
            if (InvulnerabilityGuard.IsInvulnerable)
                return;
            if (!IsMothershipDefenseMissionActive || CosmicStoryBattleResolved)
                return;
            if (rawDamage <= 0f) return;

            _mothershipShieldPulse = 1.0f;

            // Durante modal/diálogo de abertura: escudos faíscam e pulsam em combate real, sem derrubar a Nave-Mãe antes do jogador assumir!
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying)
            {
                float shieldFloor = MothershipDefenseMaxShield * 0.85f;
                MothershipDefenseShield = Mathf.Max(shieldFloor, MothershipDefenseShield - rawDamage * 0.35f);
                return;
            }

            _mothershipShieldRegenDelay = 4.2f;

            // Ato IX: roteia impacto UMA vez para os 3 Cargueiros Civis e sincroniza agregado a partir deles
            if (ActiveCosmicMechanicState != null && ActiveCosmicMechanicState.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
            {
                ApplyFreighterDamageFromAct9Attack(rawDamage);
            }
            else if (ActiveCosmicMechanicState != null)
            {
                CosmicActMechanicsRules.ApplyProtectedObjectiveDamage(ActiveCosmicMechanicState, rawDamage);
                MothershipDefenseHp = ActiveCosmicMechanicState.ProtectedObjectiveHp;
                MothershipDefenseShield = ActiveCosmicMechanicState.ProtectedObjectiveShield;
            }
            else
            {
                float remaining = rawDamage;
                if (MothershipDefenseShield > 0f)
                {
                    float absorbed = Mathf.Min(MothershipDefenseShield, remaining);
                    MothershipDefenseShield -= absorbed;
                    remaining -= absorbed;
                }
                if (remaining > 0f)
                {
                    MothershipDefenseHp = Mathf.Max(0f, MothershipDefenseHp - remaining);
                }
            }

            float hpFrac = MothershipDefenseHpNormalized;
            bool isAct9 = ActiveCosmicStoryAct != null && string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act9Id, StringComparison.OrdinalIgnoreCase);
            bool isAct5 = ActiveCosmicStoryAct != null && string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase);
            if (!_mothershipWarned60 && hpFrac <= 0.60f && hpFrac > 0.30f)
            {
                _mothershipWarned60 = true;
                if (_mothershipWarningSfxCooldown <= 0f)
                {
                    _mothershipWarningSfxCooldown = MothershipWarningSfxCooldownSeconds;
                    MysticAudioRuntimeService.PlayGeneral("rts_warning_horn", Vector3.zero, volumeScale: 0.56f, is2D: true, pitchJitter: 0.02f);
                }
                PushCommanderRadio(
                    isAct9 ? TLocal("COMBOIO CIVIL", "CIVILIAN CONVOY") : (isAct5 ? TLocal("ARCA PLANETÁRIA", "PLANETARY ARK") : "PONTE DA NAVE-MÃE ANU"),
                    isAct9
                        ? TLocal("Escudos do comboio comprometidos! Integridade em 60% — intercepte os atacantes!", "Convoy shields failing! Integrity at 60% — intercept the attackers!")
                        : (isAct5
                            ? TLocal("Escudos da Arca comprometidos! Integridade em 60% — proteja a Arca!", "Ark shields failing! Integrity at 60% — protect the Ark!")
                            : TLocal("Escudos comprometidos! Casco em 60% — intercepte os atacantes!", "Shields failing! Hull at 60% — intercept the attackers!")),
                    "#FFB838", 5.5f);
            }
            else if (!_mothershipWarned30 && hpFrac <= 0.30f && hpFrac > 0.01f)
            {
                _mothershipWarned30 = true;
                if (_mothershipWarningSfxCooldown <= 0f)
                {
                    _mothershipWarningSfxCooldown = MothershipWarningSfxCooldownSeconds;
                    MysticAudioRuntimeService.PlayGeneral("rts_warning_horn", Vector3.zero, volumeScale: 0.78f, is2D: true, pitchJitter: 0f);
                }
                PushCommanderRadio("PONTE DE EMERGÊNCIA",
                    isAct9
                        ? TLocal("ALERTA CRÍTICO! Cargueiros civis abaixo de 30% de integridade!", "CRITICAL ALERT! Civilian freighters below 30% integrity!")
                        : (isAct5
                            ? TLocal("ALERTA CRÍTICO! Casco da Arca Planetária abaixo de 30%!", "CRITICAL ALERT! Planetary Ark hull below 30%!")
                            : TLocal("ALERTA CRÍTICO! Casco da Nave-Mãe abaixo de 30%!", "CRITICAL ALERT! MotherShip hull below 30%!")),
                    "#FF3B5C", 6.5f);
            }
        }

        public void NotifyHostileFleetAgentKilled(bool fromPlayer)
        {
            if (IsCosmicStoryBattleActive && !CosmicStoryBattleResolved)
                CosmicStoryEnemiesDestroyed++;

            if (fromPlayer)
                NotifySpaceBountyEnemyKilled(isHeavyOrConvoy: false);

            if (!IsPlayerKillQuotaMissionActive || CosmicStoryBattleResolved) return;
            if (!fromPlayer) return;

            CosmicStoryPlayerKills = Mathf.Min(CosmicStoryPlayerKillsRequired, CosmicStoryPlayerKills + 1);
            if (ActiveCosmicMechanicState != null)
                CosmicActMechanicsRules.RegisterPlayerKill(ActiveCosmicMechanicState, 1);
            OnToastMessage?.Invoke(TLocal(
                $"Abate confirmado! ({CosmicStoryPlayerKills}/{CosmicStoryPlayerKillsRequired})",
                $"Kill confirmed! ({CosmicStoryPlayerKills}/{CosmicStoryPlayerKillsRequired})"));

            if (CosmicStoryPlayerKills >= CosmicStoryPlayerKillsRequired
                && !CosmicStoryBattleResolved
                && !IsAct1CutscenePlaying
                && !_isSpaceShipDead
                && ActiveCosmicStoryAct != null)
            {
                bool isAct1 = string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);
                if (isAct1)
                    TriggerAct1VictoryAndDockingCutscene();
                else
                    TriggerCosmicActVictorySummary(ActiveCosmicStoryAct);
            }
        }

        public void DockAndBoardMotherShipNow()
        {
            ForceEndKillCamAndRestoreTimeScale();
            if (_session != null)
            {
                _session.ConsolidateSessionXpAndSaveCheckpoint("Nave-Mãe Planetária · Base Central", out _, out _);
            }
            RequestReturnToMotherShip();
        }

        private static bool IsValidWarpBeamShader(Shader sh)
        {
            return sh != null && sh.isSupported && sh.name != "Hidden/InternalErrorShader";
        }

        private static Shader FindValidWarpBeamFallbackShader()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (IsValidWarpBeamShader(sh)) return sh;
            sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (IsValidWarpBeamShader(sh)) return sh;
            sh = Shader.Find("Sprites/Default");
            if (IsValidWarpBeamShader(sh)) return sh;
            return null;
        }

        private static Mesh LoadWarpBeamTubeMesh()
        {
            GameObject prefab = Resources.Load<GameObject>(WarpBeamMeshResourcePath);
            if (prefab != null)
            {
                MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) return mf.sharedMesh;
            }
            return Resources.Load<Mesh>(WarpBeamMeshResourcePath);
        }

        private void SpawnTeleportMaterializationVfx(GameObject shipGo, Vector3 worldPos)
        {
            // Ondas de energia ciano + dourado de teletransporte/dobra
            SpawnUniqueRingWaveVfx(worldPos, new Color(0.24f, 0.94f, 1.00f), 2.5f, 34f, 0.95f);
            SpawnUniqueRingWaveVfx(worldPos, new Color(1.00f, 0.84f, 0.36f), 1.5f, 22f, 0.72f);

            GameObject beamGo = null;
            Material beamMat = null;
            bool usesCosmicHdr = false;
            if (_fleetRoot != null)
            {
                Mesh beamMesh = LoadWarpBeamTubeMesh();
                if (beamMesh != null)
                {
                    Shader cosmicSh = Resources.Load<Shader>(WarpBeamShaderResourcePath);
                    if (!IsValidWarpBeamShader(cosmicSh))
                        cosmicSh = Shader.Find(WarpBeamShaderName);

                    Shader sh;
                    if (IsValidWarpBeamShader(cosmicSh))
                    {
                        sh = cosmicSh;
                        usesCosmicHdr = true;
                    }
                    else
                    {
                        sh = FindValidWarpBeamFallbackShader();
                    }

                    if (sh != null)
                    {
                        Texture2D plasmaTex = Resources.Load<Texture2D>(WarpBeamPlasmaTexResourcePath);
                        beamMat = new Material(sh) { name = "Mat_AlliedWarpMaterializeBeam" };
                        if (usesCosmicHdr)
                        {
                            if (plasmaTex != null && beamMat.HasProperty("_NoiseTex"))
                                beamMat.SetTexture("_NoiseTex", plasmaTex);
                            if (plasmaTex != null && beamMat.HasProperty("_MainTex"))
                                beamMat.SetTexture("_MainTex", plasmaTex);
                            if (beamMat.HasProperty("_BeamMode")) beamMat.SetFloat("_BeamMode", 1f);
                            if (beamMat.HasProperty("_BeamLengthMeters")) beamMat.SetFloat("_BeamLengthMeters", WarpBeamHeight);
                            if (beamMat.HasProperty("_UseMainTex")) beamMat.SetFloat("_UseMainTex", plasmaTex != null ? 0.90f : 0f);
                            if (beamMat.HasProperty("_CoreColor")) beamMat.SetColor("_CoreColor", WarpBeamHdrCore);
                            if (beamMat.HasProperty("_GlowColor")) beamMat.SetColor("_GlowColor", WarpBeamHdrGlow);
                            if (beamMat.HasProperty("_OuterColor")) beamMat.SetColor("_OuterColor", WarpBeamHdrOuter);
                            if (beamMat.HasProperty("_ScrollSpeed")) beamMat.SetFloat("_ScrollSpeed", 28f);
                            if (beamMat.HasProperty("_ChargePulse")) beamMat.SetFloat("_ChargePulse", WarpBeamInitialChargePulse);
                        }
                        else
                        {
                            if (plasmaTex != null && beamMat.HasProperty("_BaseMap"))
                                beamMat.SetTexture("_BaseMap", plasmaTex);
                            if (plasmaTex != null && beamMat.HasProperty("_MainTex"))
                                beamMat.SetTexture("_MainTex", plasmaTex);
                            if (beamMat.HasProperty("_Surface")) beamMat.SetFloat("_Surface", 1f);
                            if (beamMat.HasProperty("_Blend")) beamMat.SetFloat("_Blend", 2f);
                            if (beamMat.HasProperty("_ZWrite")) beamMat.SetInt("_ZWrite", 0);
                            if (beamMat.HasProperty("_Cull")) beamMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                            if (beamMat.HasProperty("_SrcBlend")) beamMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                            if (beamMat.HasProperty("_DstBlend")) beamMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                            if (beamMat.HasProperty("_SrcBlendAlpha")) beamMat.SetInt("_SrcBlendAlpha", (int)UnityEngine.Rendering.BlendMode.One);
                            if (beamMat.HasProperty("_DstBlendAlpha")) beamMat.SetInt("_DstBlendAlpha", (int)UnityEngine.Rendering.BlendMode.One);
                            beamMat.SetOverrideTag("RenderType", "Transparent");
                            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            beamMat.DisableKeyword("_BLENDMODE_ADD");
                            beamMat.DisableKeyword("_ALPHATEST_ON");
                            beamMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                            if (beamMat.HasProperty("_BaseColor")) beamMat.SetColor("_BaseColor", WarpBeamFallbackTint);
                            if (beamMat.HasProperty("_Color")) beamMat.SetColor("_Color", WarpBeamFallbackTint);
                            beamMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                        }

                        beamGo = new GameObject("AlliedWarpMaterializeBeam");
                        // vfx_beam_tube grows along Y=[0,1], X/Z=[-0.32,0.32]; shift down by half height to center on ship.
                        beamGo.transform.position = worldPos - Vector3.up * (WarpBeamHeight * 0.5f);
                        beamGo.transform.localScale = new Vector3(WarpBeamInitialWidth, WarpBeamHeight, WarpBeamInitialWidth);
                        MeshFilter mf = beamGo.AddComponent<MeshFilter>();
                        mf.sharedMesh = beamMesh;
                        MeshRenderer mr = beamGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = beamMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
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
                    BeamCenterPos = worldPos,
                    UsesCosmicHdr = usesCosmicHdr,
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
                    try
                    {
                        if (IsCosmicStoryBattleActive && ActiveCosmicStoryAct != null)
                        {
                            if (_act1IntroOverlay == null)
                                _act1IntroOverlay = PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay.Ensure(transform);
                            _act1IntroOverlay.ShowMission1Modal(OnAct1Mission1ModalAccepted);
                        }
                        else
                        {
                            _act1WaitingForModal = false;
                        }
                    }
                    finally
                    {
                        ReleaseAct1SettleInvulnerability();
                    }
                }
            }
            else if (_act1SettleInvulnHeld && !_act1WaitingForModal)
            {
                ReleaseAct1SettleInvulnerability();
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
                    float w = Mathf.Lerp(WarpBeamInitialWidth, 0.08f, t);
                    float h = WarpBeamHeight * (1f - t * 0.4f);
                    m.BeamGo.transform.position = m.BeamCenterPos - Vector3.up * (h * 0.5f);
                    m.BeamGo.transform.localScale = new Vector3(w, h, w);
                    if (m.BeamMat != null)
                    {
                        float fade = (1f - t) * (1f - t);
                        if (m.UsesCosmicHdr)
                        {
                            if (m.BeamMat.HasProperty("_BeamLengthMeters"))
                                m.BeamMat.SetFloat("_BeamLengthMeters", h);
                            if (m.BeamMat.HasProperty("_CoreColor"))
                                m.BeamMat.SetColor("_CoreColor", new Color(WarpBeamHdrCore.r * fade, WarpBeamHdrCore.g * fade, WarpBeamHdrCore.b * fade, 1f));
                            if (m.BeamMat.HasProperty("_GlowColor"))
                                m.BeamMat.SetColor("_GlowColor", new Color(WarpBeamHdrGlow.r * fade, WarpBeamHdrGlow.g * fade, WarpBeamHdrGlow.b * fade, 1f));
                            if (m.BeamMat.HasProperty("_OuterColor"))
                                m.BeamMat.SetColor("_OuterColor", new Color(WarpBeamHdrOuter.r * fade, WarpBeamHdrOuter.g * fade, WarpBeamHdrOuter.b * fade, 1f));
                            if (m.BeamMat.HasProperty("_ChargePulse"))
                                m.BeamMat.SetFloat("_ChargePulse", WarpBeamInitialChargePulse * (1f - t));
                        }
                        else
                        {
                            Color faded = new Color(WarpBeamFallbackTint.r, WarpBeamFallbackTint.g, WarpBeamFallbackTint.b, WarpBeamFallbackTint.a * fade);
                            if (m.BeamMat.HasProperty("_BaseColor"))
                                m.BeamMat.SetColor("_BaseColor", faded);
                            if (m.BeamMat.HasProperty("_Color"))
                                m.BeamMat.SetColor("_Color", faded);
                        }
                    }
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
            if (!_act1WaitingForModal)
                ReleaseAct1SettleInvulnerability();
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
            if (!CosmicStoryCampaignCatalog.IsActUnlocked(_session?.CosmicStory, actId, DevModeController.IsDevModeEnabled))
            {
                var lockedAct = CosmicStoryCampaignCatalog.GetAct(actId);
                GameLanguage lockLang = GameSettingsManager.CurrentLanguage;
                string actLabel = lockedAct != null
                    ? $"{CosmicStoryCampaignCatalog.GetActCodeLabel(lockedAct, lockLang)} — {CosmicStoryCampaignCatalog.GetActTitle(lockedAct, lockLang)}"
                    : (actId ?? "");
                OnToastMessage?.Invoke(PickCosmic7Lang(
                    lockLang,
                    $"Ato bloqueado: {actLabel}. Conclua o ato anterior primeiro!",
                    $"Ato bloqueado: {actLabel}. Conclua o ato anterior primeiro!",
                    $"Act locked: {actLabel}. Complete the previous act first!",
                    $"Acte verrouillé : {actLabel}. Terminez l'acte précédent d'abord !",
                    $"Akt gesperrt: {actLabel}. Schließe zuerst den vorherigen Akt ab!",
                    $"章节未解锁：{actLabel}。请先完成上一幕！",
                    $"الفصل مقفل: {actLabel}. أكمل الفصل السابق أولاً!"));
                return false;
            }
            if (string.Equals(actId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
                return BeginCosmicAct1IntroSequence();
            var act = CosmicStoryCampaignCatalog.GetAct(actId);
            if (act == null) return false;

            // Blindagem crítica anti-derrota no frame 1 para Ato IX e qualquer ato com objetivo de proteção / meta de abates!
            var mechPreview = CosmicActMechanicsRules.CreateRuntimeState(act.ActId);
            bool hasProtectObjective = act.ProtectMothershipObjective || mechPreview.ProtectedObjectiveMaxHp > 0f;

            IsCosmicStoryBattleActive = true;
            ActiveCosmicStoryAct = act;
            CosmicStoryCurrentWave = 0;
            CosmicStoryEnemiesDestroyed = 0;
            CosmicStoryPlayerKills = 0;
            CosmicStoryPlayerKillsRequired = mechPreview.RequiredPlayerKills > 0
                ? mechPreview.RequiredPlayerKills
                : (act.RequiredPlayerKills > 0 ? act.RequiredPlayerKills : 0);
            CosmicStoryTotalEnemiesInAct = Math.Max(CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act), CosmicStoryPlayerKillsRequired);
            MothershipDefenseMaxHp = hasProtectObjective
                ? Math.Max(1f, mechPreview.ProtectedObjectiveMaxHp > 0f ? mechPreview.ProtectedObjectiveMaxHp : (act.MothershipMaxHp > 0f ? act.MothershipMaxHp : 5000f))
                : 0f;
            MothershipDefenseHp = MothershipDefenseMaxHp;
            MothershipDefenseMaxShield = hasProtectObjective
                ? Math.Max(1f, mechPreview.ProtectedObjectiveMaxShield > 0f ? mechPreview.ProtectedObjectiveMaxShield : (act.MothershipMaxShield > 0f ? act.MothershipMaxShield : 2000f))
                : 0f;
            MothershipDefenseShield = MothershipDefenseMaxShield;
            _mothershipShieldRegenDelay = 0f;
            _mothershipShieldPulse = 0f;
            _mothershipImpactVfxCooldown = 0f;
            _mothershipWarningSfxCooldown = 0f;
            _storyTotalHostilesSpawned = 0;
            _storyArkAgentIndex = -1;
            _act1ReplacementCounter = 0;
            _act1VictoryFinishedEmitted = false;
            _cosmicStoryElapsedSeconds = 0f;
            _cosmicMechStartElapsed = 0f;
            _mothershipWarned60 = false;
            _mothershipWarned30 = false;

            CosmicStoryBattleResolved = false;
            CosmicStoryVictory = false;
            CosmicStoryBossAlive = false;
            CosmicStoryActiveBossName = "";
            CosmicStoryActiveBossHpNormalized = 0f;
            LastCosmicStoryCompletion = default;
            LastCosmicMissionCompletionEvent = null;
            LastCompletedCosmicActSummary = null;
            _storyBossAgentIndices.Clear();
            _storyWaveTransitionTimer = 0f;
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            ReleaseAct1SettleInvulnerability();
            CleanupWarpMaterializations();
            ClearCosmicActMechanics();

            // Recarrega os vitais do jogador e da Nave-Mãe para a batalha épica!
            SyncMothershipStatsToPhysics(refillVitals: true);
            ActiveUniqueSkills.ResetRuntimeTimers();

            // Reinicia a simulação de frota no setor atual do jogador
            ClearFleetBattleResources();
            _fleetEngine = new SpaceFleetSimulationEngine(MaxFleetAgentsCapacity, MaxInstancedFleetBoltsPerFaction);
            bool protectActive = IsProtectedObjectiveActive(act);
            _fleetEngine.SetTacticalOrder(protectActive ? SpaceFleetTacticalOrder.EscortDome_F2 : SpaceFleetTacticalOrder.FreeBreakOrbit_F3);
            _fleetEngine.HostilesPrioritizeMothership = protectActive;
            // O raio de 175m pertence EXCLUSIVAMENTE ao Ato I (Nave-Mãe Planetária real). Atos V e IX usam âncora dinâmica compacta (<= 28m)!
            _fleetEngine.MothershipHullRadiusMeters = 0f;
            _fleetEngine.ClearDynamicObjectiveAnchor();
            if (protectActive && CosmicStoryPlayerKillsRequired > 0)
                _fleetEngine.SetAlliedStoryDamageCapMult(0.38f);

            var rootGo = new GameObject("OrbitalFleetBattleRoot");
            _fleetRoot = rootGo.transform;
            _fleetRoot.SetParent(_worldRoot, false);
            _fleetRoot.localPosition = Vector3.zero;
            EnsureFleetInstancedLaserResources();

            _storyArenaCenterLocal = new Vector3(
                PhysicsWorld.Ship.Position.X,
                PhysicsWorld.Ship.Position.Y,
                PhysicsWorld.Ship.Position.Z);

            // Inicializa estado e visuais 3D das mecânicas exclusivas dos Atos II–X
            InitializeCosmicActMechanics(act, _storyArenaCenterLocal);

            if (protectActive)
            {
                Vector3 initialAnchor = TryGetLiveProtectedObjectiveAnchorLocal(out Vector3 liveAnc) ? liveAnc : _storyArenaCenterLocal;
                _fleetEngine.SetDynamicObjectiveAnchor(new CosmicVec3(initialAnchor.x, initialAnchor.y, initialAnchor.z), DynamicProtectedObjectiveRadiusMeters);
            }

            // 1. TIME ANU: TODA A FROTA CONSTRUÍDA NO HANGAR + REFORÇOS CANÔNICOS DO ATO!
            int playerFleetSpawned = SpawnPlayerBuiltHangarFleet(_storyArenaCenterLocal);

            int npcIdx = 0;
            bool isAct5 = string.Equals(act.ActId, CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase);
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
                        int spawnedAllyIdx = SpawnArmadaFleetShip(
                            SpaceFleetFaction.AlliedAnu,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: false,
                            bossTitle: "",
                            callsign: $"ANU-ALLY-{npcIdx + 1}",
                            wingRole: BattleFleetWingRole.Escort);
                        if (isAct5 && _storyArkAgentIndex < 0 && spawnedAllyIdx >= 0
                            && (string.Equals(entry.ShipCatalogId, "ship_anu_ark_planetary", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(entry.ShipCatalogId, SpaceFlightPhysicsWorld.PlanetaryMothershipShipId, StringComparison.OrdinalIgnoreCase)))
                        {
                            _storyArkAgentIndex = spawnedAllyIdx;
                            _fleetEngine.SetDynamicObjectiveAnchor(new CosmicVec3(pos.x, pos.y, pos.z), DynamicProtectedObjectiveRadiusMeters);
                        }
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

            GameLanguage activeLang = GameSettingsManager.CurrentLanguage;
            string codeLabel = CosmicStoryCampaignCatalog.GetActCodeLabel(act, activeLang);
            string titleLabel = CosmicStoryCampaignCatalog.GetActTitle(act, activeLang);
            OnToastMessage?.Invoke(PickCosmic7Lang(
                activeLang,
                $"MODO HISTÓRIA CÓSMICO: {codeLabel} — {titleLabel} ({playerFleetSpawned} naves do seu Hangar + {npcIdx} reforços ANU)!",
                $"MODO HISTÓRIA CÓSMICO: {codeLabel} — {titleLabel} ({playerFleetSpawned} naves do seu Hangar + {npcIdx} reforços ANU)!",
                $"COSMIC STORY MODE: {codeLabel} — {titleLabel} ({playerFleetSpawned} Hangar ships + {npcIdx} ANU allies)!",
                $"MODE HISTOIRE COSMIQUE : {codeLabel} — {titleLabel} ({playerFleetSpawned} vaisseaux du Hangar + {npcIdx} alliés ANU) !",
                $"KOSMISCHER GESCHICHTSMODUS: {codeLabel} — {titleLabel} ({playerFleetSpawned} Hangar-Schiffe + {npcIdx} ANU-Verbündete)!",
                $"星际剧情模式：{codeLabel} — {titleLabel}（{playerFleetSpawned} 艘机库舰船 + {npcIdx} 艘阿努盟军）！",
                $"طور القصة الكونية: {codeLabel} — {titleLabel} ({playerFleetSpawned} سفن من الحظيرة + {npcIdx} حلفاء أنو)!"));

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

            // Onda Inimiga Arconte! (No Ato I cercam a Nave-Mãe Planetária; nos Atos V/IX cercam a âncora viva da Arca/comboio!)
            int hIdx = 0;
            bool isMsDefenseSpawn = IsMothershipDefenseMissionActive;
            Vector3 hostileAnchor = IsAct1MothershipDefenseActive
                ? GetMothershipLocalPosition()
                : (isMsDefenseSpawn ? GetCosmicStoryObjectiveAnchorLocal() : shipLocal);
            if (wave.HostileShips != null)
            {
                int waveHostileCount = 0;
                for (int i = 0; i < wave.HostileShips.Count; i++)
                    waveHostileCount += Math.Max(0, wave.HostileShips[i].Count);
                waveHostileCount = Math.Max(1, waveHostileCount);

                float actHostileHpMult = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(ActiveCosmicStoryAct.ActNumber);
                for (int i = 0; i < wave.HostileShips.Count; i++)
                {
                    var entry = wave.HostileShips[i];
                    for (int c = 0; c < entry.Count; c++)
                    {
                        Vector3 pos;
                        if (isMsDefenseSpawn)
                        {
                            float ang = hIdx * (Mathf.PI * 2f / waveHostileCount) + 0.18f;
                            float rad;
                            if (entry.ShipCatalogId == "ship_archon_singularity_leviathan") rad = 505f;
                            else if (entry.ShipCatalogId == "ship_archon_siege_dreadnought") rad = 455f + (c % 2) * 35f;
                            else if (entry.ShipCatalogId == "ship_archon_lightning_lance") rad = 395f + (c % 2) * 25f;
                            else rad = 315f + (hIdx % 2) * 52f;
                            float elev = ((hIdx % 3) - 1) * 52f;
                            pos = hostileAnchor + new Vector3(Mathf.Cos(ang) * rad, elev, Mathf.Sin(ang) * rad);
                        }
                        else
                        {
                            float spreadX = entry.IsBoss ? (c == 0 ? 0f : (c % 2 == 0 ? 115f : -115f))
                                          : ((hIdx % 5) - 2) * 78f;
                            float distFwd = entry.IsBoss ? 440f : (340f + (hIdx / 5) * 85f);
                            float elev = entry.IsBoss ? 12f : (((hIdx % 3) - 1) * 34f);
                            pos = hostileAnchor + fwd * distFwd + right * spreadX + Vector3.up * elev;
                        }
                        int agentIdx = SpawnArmadaFleetShip(
                            SpaceFleetFaction.HostileArchon,
                            entry.ShipCatalogId,
                            pos,
                            statScale: entry.StatScale,
                            isPlayerHangarShip: false,
                            isBoss: entry.IsBoss,
                            bossTitle: TLocal(entry.BossTitlePt, entry.BossTitleEn),
                            callsign: entry.IsBoss ? "BOSS-ARCONTE" : $"ARC-W{CosmicStoryCurrentWave}-{hIdx + 1}",
                            wingRole: BattleFleetWingRole.Vanguard,
                            hostileHpExtraMult: actHostileHpMult);

                        if (agentIdx >= 0)
                            _storyTotalHostilesSpawned++;

                        if (isMsDefenseSpawn && agentIdx >= 0 && _fleetEngine != null)
                        {
                            Vector3 toMs = hostileAnchor - pos;
                            if (toMs.sqrMagnitude > 1f)
                            {
                                Vector3 dir = toMs.normalized;
                                _fleetEngine.SetAgentForward(agentIdx, new CosmicVec3(dir.x, dir.y, dir.z), 0.12f + (hIdx % 4) * 0.14f);
                            }
                        }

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

            if (ActiveCosmicMechanicState != null && ActiveCosmicMechanicState.Kind == CosmicActMechanicKind.DualPolarityWings)
                AlignPolarityWingSubObjectivesToBoss();

            _storyLastAliveHostiles = _fleetEngine != null ? _fleetEngine.AliveHostileCount : 0;
            SyncCosmicStoryTeamCountsFromLiveFleet();
            PushCommanderRadio(
                ActiveCosmicStoryAct.OpeningRadioSpeaker,
                TLocal(wave.RadioWarningPt, wave.RadioWarningEn),
                CosmicStoryBossAlive ? "#FF3068" : ActiveCosmicStoryAct.ArenaThemeHex,
                6.5f);
        }

        private void TickMothershipDefenseVisualsAndCounterAttack(float dt)
        {
            if (_mothershipShieldPulse > 0f)
                _mothershipShieldPulse = Mathf.Max(0f, _mothershipShieldPulse - dt * 1.8f);
            if (_mothershipImpactVfxCooldown > 0f)
                _mothershipImpactVfxCooldown = Mathf.Max(0f, _mothershipImpactVfxCooldown - dt);

            if (_mothershipShieldRegenDelay > 0f)
            {
                _mothershipShieldRegenDelay = Mathf.Max(0f, _mothershipShieldRegenDelay - dt);
            }
            else if (MothershipDefenseShield < MothershipDefenseMaxShield && MothershipDefenseHp > 0.1f)
            {
                float regen = 48f * dt;
                if (ActiveCosmicMechanicState != null)
                {
                    float actualRegen = CosmicActMechanicsRules.RegenerateProtectedObjectiveShield(ActiveCosmicMechanicState, regen);
                    if (ActiveCosmicMechanicState.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm && actualRegen > 0f)
                        DistributeFreighterShieldRegen(actualRegen);
                    MothershipDefenseShield = ActiveCosmicMechanicState.ProtectedObjectiveShield;
                    MothershipDefenseHp = ActiveCosmicMechanicState.ProtectedObjectiveHp;
                }
                else
                {
                    MothershipDefenseShield = Mathf.Min(MothershipDefenseMaxShield, MothershipDefenseShield + regen);
                }
            }

            // O disparo das torres e a retaliação da Nave-Mãe Planetária agora rodam de forma unificada em
            // TickPlanetaryMothershipDefenses (SpaceFlightWorld3DController.MothershipDefense.cs) para todos os modos e atos.
        }

        private void EnsureAct1HostileReinforcements(int aliveHostile)
        {
            if (!IsAct1MothershipDefenseActive) return;
            if (_fleetEngine == null || CosmicStoryBattleResolved) return;
            int remainingKillsNeeded = Math.Max(0, CosmicStoryPlayerKillsRequired - CosmicStoryPlayerKills);
            if (remainingKillsNeeded <= 0) return;
            int desiredAlive = Math.Clamp(Math.Max(6, remainingKillsNeeded), 6, 8);
            if (aliveHostile >= desiredAlive) return;

            Vector3 msLocal = GetMothershipLocalPosition();
            int toSpawn = desiredAlive - aliveHostile;
            for (int k = 0; k < toSpawn; k++)
            {
                _act1ReplacementCounter++;
                string shipId;
                float statScale;
                float rad;
                int slot = _act1ReplacementCounter % 10;
                if (slot == 0)
                {
                    shipId = "ship_archon_singularity_leviathan";
                    statScale = 0.30f;
                    rad = 510f;
                }
                else if (slot == 3 || slot == 7)
                {
                    shipId = "ship_archon_siege_dreadnought";
                    statScale = 0.28f;
                    rad = 465f;
                }
                else if (slot % 2 == 0)
                {
                    shipId = "ship_archon_lightning_lance";
                    statScale = 0.45f;
                    rad = 415f;
                }
                else
                {
                    shipId = "ship_archon_void_scythe";
                    statScale = 0.85f;
                    rad = 345f + (_act1ReplacementCounter % 2) * 45f;
                }
                float ang = (_act1ReplacementCounter * 1.37f) % (Mathf.PI * 2f);
                float elev = ((_act1ReplacementCounter % 3) - 1) * 52f;
                Vector3 pos = msLocal + new Vector3(Mathf.Cos(ang) * rad, elev, Mathf.Sin(ang) * rad);
                int agentIdx = SpawnArmadaFleetShip(
                    SpaceFleetFaction.HostileArchon,
                    shipId,
                    pos,
                    statScale: statScale,
                    isPlayerHangarShip: false,
                    isBoss: false,
                    bossTitle: "",
                    callsign: $"ARC-R-{_act1ReplacementCounter}",
                    wingRole: BattleFleetWingRole.Vanguard,
                    hostileHpExtraMult: SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(1));
                if (agentIdx >= 0)
                {
                    _storyTotalHostilesSpawned++;
                    Vector3 toMs = (msLocal - pos).normalized;
                    _fleetEngine.SetAgentForward(agentIdx, new CosmicVec3(toMs.x, toMs.y, toMs.z), 0.25f);
                }
                SpawnUniqueRingWaveVfx(SpaceOriginOffset + pos, new Color(0.95f, 0.22f, 0.56f), 5f, 28f, 1.0f);
            }
        }

        private void EnsureConvoyDefenseReinforcements(int aliveHostile)
        {
            if (IsAct1MothershipDefenseActive) return;
            if (_fleetEngine == null || CosmicStoryBattleResolved) return;
            int remainingKillsNeeded = Math.Max(0, CosmicStoryPlayerKillsRequired - CosmicStoryPlayerKills);
            if (remainingKillsNeeded <= 0) return;
            int desiredAlive = Math.Clamp(Math.Max(6, remainingKillsNeeded), 6, 8);
            if (aliveHostile >= desiredAlive) return;

            Vector3 anchorLocal = GetCosmicStoryObjectiveAnchorLocal();
            int actNum = ActiveCosmicStoryAct != null ? ActiveCosmicStoryAct.ActNumber : 9;
            float actHostileHpMult = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(actNum);
            int toSpawn = desiredAlive - aliveHostile;
            for (int k = 0; k < toSpawn; k++)
            {
                _act1ReplacementCounter++;
                string shipId;
                float statScale;
                float rad;
                int slot = _act1ReplacementCounter % 6;
                if (slot == 0)
                {
                    shipId = "ship_archon_siege_dreadnought";
                    statScale = 1.70f;
                    rad = 455f;
                }
                else if (slot == 2 || slot == 4)
                {
                    shipId = "ship_archon_lightning_lance";
                    statScale = 1.60f;
                    rad = 405f;
                }
                else
                {
                    shipId = "ship_archon_void_scythe";
                    statScale = 1.55f;
                    rad = 345f + (_act1ReplacementCounter % 2) * 40f;
                }
                float ang = (_act1ReplacementCounter * 1.37f) % (Mathf.PI * 2f);
                float elev = ((_act1ReplacementCounter % 3) - 1) * 44f;
                Vector3 pos = anchorLocal + new Vector3(Mathf.Cos(ang) * rad, elev, Mathf.Sin(ang) * rad);
                int agentIdx = SpawnArmadaFleetShip(
                    SpaceFleetFaction.HostileArchon,
                    shipId,
                    pos,
                    statScale: statScale,
                    isPlayerHangarShip: false,
                    isBoss: false,
                    bossTitle: "",
                    callsign: $"ARC-C-{_act1ReplacementCounter}",
                    wingRole: BattleFleetWingRole.Vanguard,
                    hostileHpExtraMult: actHostileHpMult);
                if (agentIdx >= 0)
                {
                    _storyTotalHostilesSpawned++;
                    Vector3 toAnchor = anchorLocal - pos;
                    if (toAnchor.sqrMagnitude > 1f)
                    {
                        Vector3 dir = toAnchor.normalized;
                        _fleetEngine.SetAgentForward(agentIdx, new CosmicVec3(dir.x, dir.y, dir.z), 0.25f);
                    }
                }
                SpawnUniqueRingWaveVfx(SpaceOriginOffset + pos, new Color(0.95f, 0.22f, 0.56f), 5f, 28f, 1.0f);
            }
        }

        private float GetCurrentCosmicStoryIntegrity01(bool isVictory)
        {
            if (ActiveCosmicMechanicState != null)
                return CosmicActMechanicsRules.GetProtectedObjectiveIntegrity01(ActiveCosmicMechanicState);
            if (IsMothershipDefenseMissionActive)
                return MothershipDefenseHpNormalized;
            return isVictory ? 1f : 0f;
        }

        private float GetCurrentCosmicStoryDurationSeconds()
        {
            return Mathf.Max(0f, Mathf.Max(_cosmicStoryElapsedSeconds, _cosmicMechStartElapsed));
        }

        private static string PickCosmic7Lang(GameLanguage lang, string br, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return en;
            }
        }

        private CosmicMissionCompletionEvent BuildCosmicMissionCompletionEvent(
            CosmicStoryActDefinition act,
            bool isVictory,
            CosmicStoryCompletionResult completion,
            int totalKills,
            float integrity01,
            float durationSeconds,
            string revealedPlanetId,
            string revealedNamePt,
            string revealedNameEn)
        {
            bool isAct1 = string.Equals(act.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);
            bool unlockedMotherShip = isAct1 && isVictory && (completion.Ok || (_session?.Journey != null && _session.Journey.MotherShipUnlocked));
            GameLanguage activeLang = GameSettingsManager.CurrentLanguage;
            string langCode = activeLang.ToString();
            string revealedLocalized = LocalizationCatalog.T(revealedNamePt, revealedNameEn, activeLang);

            string nextDestination;
            if (!isVictory)
            {
                nextDestination = PickCosmic7Lang(
                    activeLang,
                    "Nave-Mãe Planetária — Reagrupar e reforçar a Frota",
                    "Nave-Mãe Planetária — Reagrupar e reforçar a Frota",
                    "Planetary MotherShip — Regroup and reinforce your Fleet",
                    "Vaisseau-Mère Planétaire — Se regrouper et renforcer la Flotte",
                    "Planetares Mutterschiff — Neu formieren und Flotte verstärken",
                    "行星母舰 — 重整并强化你的舰队",
                    "السفينة الأم الكوكبية — أعد التجمع وعزز أسطولك");
            }
            else if (isAct1)
            {
                bool revealNamesMothership = !string.IsNullOrEmpty(revealedPlanetId)
                    && (string.Equals(revealedPlanetId, PlanetDiscover.Core.Story.PlayerJourneyProgressState.MotherShipRadarId, StringComparison.OrdinalIgnoreCase)
                        || (!string.IsNullOrEmpty(revealedNamePt) && revealedNamePt.IndexOf("Nave-Mãe", StringComparison.OrdinalIgnoreCase) >= 0)
                        || (!string.IsNullOrEmpty(revealedNameEn) && revealedNameEn.IndexOf("Mothership", StringComparison.OrdinalIgnoreCase) >= 0));
                if (revealNamesMothership)
                {
                    string shipName = !string.IsNullOrWhiteSpace(revealedLocalized)
                        ? revealedLocalized
                        : PickCosmic7Lang(activeLang, "Nave-Mãe Planetária", "Nave-Mãe Planetária", "Planetary MotherShip", "Vaisseau-Mère Planétaire", "Planetares Mutterschiff", "行星母舰", "السفينة الأم الكوكبية");
                    nextDestination = PickCosmic7Lang(
                        activeLang,
                        $"{shipName} [F] · Liberada no Atlas Estelar",
                        $"{shipName} [F] · Libertada no Atlas Estelar",
                        $"{shipName} [F] · Unlocked in the Star Atlas",
                        $"{shipName} [F] · Débloqué dans l'Atlas Stellaire",
                        $"{shipName} [F] · Im Sternenatlas freigeschaltet",
                        $"{shipName} [F] · 已在星图中解锁",
                        $"{shipName} [F] · تم فتحها في الأطلس النجمي");
                }
                else
                {
                    nextDestination = !string.IsNullOrEmpty(revealedPlanetId)
                        ? PickCosmic7Lang(
                            activeLang,
                            $"Nave-Mãe Planetária [F] · {revealedLocalized} liberado no Atlas",
                            $"Nave-Mãe Planetária [F] · {revealedLocalized} libertado no Atlas",
                            $"Planetary MotherShip [F] · {revealedLocalized} unlocked in Star Atlas",
                            $"Vaisseau-Mère Planétaire [F] · {revealedLocalized} débloqué dans l'Atlas",
                            $"Planetares Mutterschiff [F] · {revealedLocalized} im Sternenatlas freigeschaltet",
                            $"行星母舰 [F] · {revealedLocalized} 已在星图中解锁",
                            $"السفينة الأم الكوكبية [F] · تم فتح {revealedLocalized} في الأطلس")
                        : PickCosmic7Lang(
                            activeLang,
                            "Nave-Mãe Planetária — Pressione [F] para atracar e embarcar",
                            "Nave-Mãe Planetária — Prima [F] para atracar e embarcar",
                            "Planetary MotherShip — Press [F] to dock and board",
                            "Vaisseau-Mère Planétaire — Appuyez sur [F] pour accoster et embarquer",
                            "Planetares Mutterschiff — Drücke [F] zum Andocken und Betreten",
                            "行星母舰 — 按 [F] 停靠并登舰",
                            "السفينة الأم الكوكبية — اضغط [F] للرسو والصعود");
                }
            }
            else if (!string.IsNullOrEmpty(revealedPlanetId))
            {
                nextDestination = PickCosmic7Lang(
                    activeLang,
                    $"{revealedLocalized} — Liberado no Atlas Estelar",
                    $"{revealedLocalized} — Libertado no Atlas Estelar",
                    $"{revealedLocalized} — Unlocked in the Star Atlas",
                    $"{revealedLocalized} — Débloqué dans l'Atlas Stellaire",
                    $"{revealedLocalized} — Im Sternenatlas freigeschaltet",
                    $"{revealedLocalized} — 已在星图中解锁",
                    $"{revealedLocalized} — تم فتحه في الأطلس النجمي");
            }
            else
            {
                nextDestination = PickCosmic7Lang(
                    activeLang,
                    "Campanha Cósmica — Patrulha livre e Hangar da Nave-Mãe",
                    "Campanha Cósmica — Patrulha livre e Hangar da Nave-Mãe",
                    "Cosmic Campaign — Free patrol and MotherShip Hangar",
                    "Campagne Cosmique — Patrouille libre et Hangar du Vaisseau-Mère",
                    "Kosmische Kampagne — Freie Patrouille und Mutterschiff-Hangar",
                    "星际战役 — 自由巡逻与母舰机库",
                    "الحملة الكونية — دورية حرة وحظيرة السفينة الأم");
            }

            string localizedTitle = CosmicStoryCampaignCatalog.GetActTitle(act, activeLang);
            string statusSummary = !string.IsNullOrEmpty(completion.SummaryMessage)
                ? completion.SummaryMessage
                : (isVictory
                    ? $"{localizedTitle} — {LocalizationCatalog.T(act.VictoryRadioPt, act.VictoryRadioEn, activeLang)}"
                    : PickCosmic7Lang(
                        activeLang,
                        "Missão interrompida — reagrupe na Nave-Mãe.",
                        "Missão interrompida — reagrupe na Nave-Mãe.",
                        "Mission failed — regroup at the MotherShip.",
                        "Mission échouée — regroupez-vous au Vaisseau-Mère.",
                        "Mission fehlgeschlagen — sammle dich beim Mutterschiff.",
                        "任务中断 — 请返回母舰重整。",
                        "توقفت المهمة — أعد التجمع عند السفينة الأم."));

            return new CosmicMissionCompletionEvent
            {
                ActId = act.ActId,
                ActNumber = act.ActNumber,
                CodeLabel = CosmicStoryCampaignCatalog.GetActCodeLabel(act, activeLang),
                IsVictory = isVictory,
                FirstTimeClear = isVictory && completion.FirstTimeClear,
                PlayerKills = Math.Max(0, CosmicStoryPlayerKills),
                RequiredPlayerKills = Math.Max(0, CosmicStoryPlayerKillsRequired),
                EnemiesDestroyed = Math.Max(0, totalKills),
                ObjectiveIntegrity01 = Mathf.Clamp01(integrity01),
                DurationSeconds = Mathf.Max(0f, durationSeconds),
                RewardSovereigns = isVictory ? completion.SovereignsAwarded : 0,
                RewardMetals = isVictory ? completion.MetalsAwarded : 0,
                RewardMinerals = isVictory ? completion.MineralsAwarded : 0,
                RewardOrganic = isVictory ? completion.OrganicAwarded : 0,
                RewardCrystalDust = isVictory ? completion.CrystalDustAwarded : 0,
                NextDestinationLabel = nextDestination,
                StatusSummary = statusSummary,
                UnlockedShipIds = completion.NewlyUnlockedShips != null && completion.NewlyUnlockedShips.Count > 0
                    ? completion.NewlyUnlockedShips.ToArray()
                    : Array.Empty<string>(),
                CaptainDialogue = CaptainAldenVanceCatalog.BuildMissionCompleteDialogue(
                    act.ActNumber,
                    isVictory,
                    CosmicStoryPlayerKills,
                    CosmicStoryPlayerKillsRequired,
                    totalKills,
                    integrity01,
                    unlockedMotherShip,
                    langCode)
            };
        }

        private CosmicActCompletionSummary BuildCosmicActSummary(
            CosmicStoryActDefinition act,
            bool isVictory,
            CosmicStoryCompletionResult completion,
            int totalKills,
            float integrity01,
            float durationSeconds,
            string revealedPlanetId,
            string revealedNamePt,
            string revealedNameEn,
            string message)
        {
            GameLanguage activeLang = GameSettingsManager.CurrentLanguage;
            return new CosmicActCompletionSummary
            {
                ActId = act.ActId,
                ActNumber = act.ActNumber,
                CodeLabel = CosmicStoryCampaignCatalog.GetActCodeLabel(act, activeLang),
                TitlePt = act.TitlePt,
                TitleEn = act.TitleEn,
                Victory = isVictory,
                RevealedPlanetId = revealedPlanetId,
                RevealedPlanetNamePt = revealedNamePt,
                RevealedPlanetNameEn = revealedNameEn,
                MechanicBadge = CosmicActMechanicsRules.GetBadgeLabel(act.ActId, activeLang),
                MechanicSummary = CosmicActMechanicsRules.GetMechanicSummary(act.ActId, activeLang),
                PlayerKills = totalKills,
                ObjectiveIntegrity01 = Mathf.Clamp01(integrity01),
                DurationSeconds = Mathf.Max(0f, durationSeconds),
                CompletionResult = completion,
                Message = message
            };
        }

        private void TriggerAct1VictoryAndDockingCutscene()
        {
            var act = ActiveCosmicStoryAct;
            if (act == null || CosmicStoryBattleResolved || _isSpaceShipDead) return;
            CosmicStoryBattleResolved = true;
            CosmicStoryVictory = true;
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            _act1VictoryFinishedEmitted = false;
            ReleaseAct1SettleInvulnerability();

            int totalKills = Math.Max(CosmicStoryEnemiesDestroyed, CosmicStoryPlayerKills);
            float integrity01 = GetCurrentCosmicStoryIntegrity01(isVictory: true);
            float duration = GetCurrentCosmicStoryDurationSeconds();

            // Encerra inimigos remanescentes com explosões/dobra para limpar o perímetro da Nave-Mãe
            if (_fleetEngine != null)
            {
                var agents = _fleetEngine.CurrentAgents;
                int count = _fleetEngine.AgentCount;
                for (int i = 0; i < count; i++)
                {
                    if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                    Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                    _fleetEngine.DamageAgent(i, 999999f, out _);
                    if (i < _fleetShipObjects.Count && _fleetShipObjects[i] != null)
                        _fleetShipObjects[i].SetActive(false);
                    SpawnSpaceExplosion(wp, scale: 1.4f, isBossExplosion: false);
                }
            }

            LastCosmicStoryCompletion = _session != null
                ? _session.CompleteCosmicStoryAct(
                    act.ActId,
                    totalKills,
                    objectiveIntegrity01: integrity01,
                    durationSeconds: duration,
                    playerKills: CosmicStoryPlayerKills,
                    devOverride: DevModeController.IsDevModeEnabled)
                : new CosmicStoryCompletionResult
                {
                    Ok = true,
                    FirstTimeClear = true,
                    ActId = act.ActId,
                    SummaryMessage = TLocal(act.VictoryRadioPt, act.VictoryRadioEn)
                };

            string revealedPlanetId = PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetRevealedPlanetIdForCosmicAct(act.ActId);
            string revealedNamePt = string.IsNullOrEmpty(revealedPlanetId) ? "" : PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedPlanetId);
            string revealedNameEn = string.IsNullOrEmpty(revealedPlanetId) ? "" : PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNameEn(revealedPlanetId);
            string revealSuffix = string.IsNullOrEmpty(revealedPlanetId)
                ? ""
                : TLocal($" | {revealedNamePt} liberado no Atlas Estelar!", $" | {revealedNameEn} unlocked in the Star Atlas!");

            LastCompletedCosmicActSummary = BuildCosmicActSummary(
                act,
                isVictory: true,
                LastCosmicStoryCompletion,
                totalKills,
                integrity01,
                duration,
                revealedPlanetId,
                revealedNamePt,
                revealedNameEn,
                TLocal(act.VictoryRadioPt, act.VictoryRadioEn) + revealSuffix);

            LastCosmicMissionCompletionEvent = BuildCosmicMissionCompletionEvent(
                act,
                isVictory: true,
                LastCosmicStoryCompletion,
                totalKills,
                integrity01,
                duration,
                revealedPlanetId,
                revealedNamePt,
                revealedNameEn);

            _session?.NotifyCosmicMissionCompleted(LastCosmicMissionCompletionEvent);
            GameAudioManager.PlaySfxGlobal(GameSfxKind.LevelUp, 0.90f);

            // Chamada única autoritativa feita por _session.CompleteCosmicStoryAct (evita duplo disparo divergente em account_cosmic_acts vs player_cosmic_acts).

            OnRadarDiscoveryChanged?.Invoke();

            if (Application.isPlaying)
            {
                SetAct1CutscenePlaying(true);
                ApplyJetFlightCursorLock(wantLocked: false);
                var cutscene = CutsceneVideoOverlayController.EnsureGlobal();
                bool started = cutscene.TryPlayStoryCutscene(
                    CutsceneVideoOverlayController.CosmicAct1VictoryDockingVideoRelativePath,
                    _ => OnAct1VictoryVideoFinished(),
                    hideHud: true,
                    playVideoAudio: false);
                if (!started)
                    OnAct1VictoryVideoFinished();
            }
            else
            {
                OnAct1VictoryVideoFinished();
            }
        }

        private void OnAct1VictoryVideoFinished()
        {
            if (_act1VictoryFinishedEmitted) return;
            SetAct1CutscenePlaying(false);
            if (!IsActive || !IsCosmicStoryBattleActive) return;
            _act1VictoryFinishedEmitted = true;
            if (_session != null)
            {
                try
                {
                    _session.ConsolidateSessionXpAndSaveCheckpoint("Nave-Mãe Planetária · Base Central", out _, out _);
                }
                catch { /* Save defensivo */ }
            }

            // Posiciona a nave já alinhada e atracada dentro do anel de acoplagem da Nave-Mãe Planetária
            PositionPlayerNearMothershipFacingIt(distanceMeters: 245f, sideOffsetMeters: 0f, elevMeters: 10f);
            ApplyJetFlightCursorLock(wantLocked: false);

            if (ActiveCosmicStoryAct != null)
            {
                PushCommanderRadio(
                    ActiveCosmicStoryAct.OpeningRadioSpeaker,
                    TLocal(ActiveCosmicStoryAct.VictoryRadioPt, ActiveCosmicStoryAct.VictoryRadioEn),
                    "#FFD858",
                    9.5f);
            }
            OnToastMessage?.Invoke(TLocal(
                "ATO 1 CONCLUÍDO! Você protegeu a Nave-Mãe e atracou com segurança — pressione [F] para embarcar!",
                "ACT 1 COMPLETE! You protected the MotherShip and docked safely — press [F] to board!"));

            if (!_isSpaceShipDead)
            {
                if (LastCosmicMissionCompletionEvent != null)
                    OnCosmicStoryMissionCompleted?.Invoke(LastCosmicMissionCompletionEvent);
                if (LastCompletedCosmicActSummary != null)
                    OnCosmicActSummaryReady?.Invoke(LastCompletedCosmicActSummary);
            }
            OnCosmicStoryBattleEnded?.Invoke(true, LastCosmicStoryCompletion);
        }

        private void TriggerCosmicActVictorySummary(CosmicStoryActDefinition act)
        {
            if (act == null || CosmicStoryBattleResolved || _isSpaceShipDead) return;
            CosmicStoryBattleResolved = true;
            CosmicStoryVictory = true;
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            ReleaseAct1SettleInvulnerability();

            int totalKills = Math.Max(CosmicStoryEnemiesDestroyed, CosmicStoryPlayerKills);
            float integrity01 = GetCurrentCosmicStoryIntegrity01(isVictory: true);
            float duration = GetCurrentCosmicStoryDurationSeconds();

            LastCosmicStoryCompletion = _session != null
                ? _session.CompleteCosmicStoryAct(
                    act.ActId,
                    totalKills,
                    objectiveIntegrity01: integrity01,
                    durationSeconds: duration,
                    playerKills: CosmicStoryPlayerKills,
                    devOverride: DevModeController.IsDevModeEnabled)
                : new CosmicStoryCompletionResult
                {
                    Ok = true,
                    FirstTimeClear = true,
                    ActId = act.ActId,
                    SummaryMessage = TLocal(act.VictoryRadioPt, act.VictoryRadioEn)
                };

            // Auto-save checkpoint após concluir qualquer Ato Cósmico II–X
            if (_session != null)
            {
                try
                {
                    _session.ConsolidateSessionXpAndSaveCheckpoint(
                        $"Ato Cósmico {act.CodeLabel} · Concluído", out _, out _);
                }
                catch { /* Save defensivo */ }
            }

            // Chamada única autoritativa feita por _session.CompleteCosmicStoryAct (evita duplo disparo divergente em account_cosmic_acts vs player_cosmic_acts).

            OnRadarDiscoveryChanged?.Invoke();

            string revealedPlanetId = PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetRevealedPlanetIdForCosmicAct(act.ActId);
            string revealedNamePt = string.IsNullOrEmpty(revealedPlanetId) ? "" : PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedPlanetId);
            string revealedNameEn = string.IsNullOrEmpty(revealedPlanetId) ? "" : PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNameEn(revealedPlanetId);
            string revealSuffix = string.IsNullOrEmpty(revealedPlanetId)
                ? ""
                : TLocal($" | {revealedNamePt} liberado no Atlas Estelar!", $" | {revealedNameEn} unlocked in the Star Atlas!");

            LastCompletedCosmicActSummary = BuildCosmicActSummary(
                act,
                isVictory: true,
                LastCosmicStoryCompletion,
                totalKills,
                integrity01,
                duration,
                revealedPlanetId,
                revealedNamePt,
                revealedNameEn,
                TLocal(act.VictoryRadioPt, act.VictoryRadioEn) + revealSuffix);

            LastCosmicMissionCompletionEvent = BuildCosmicMissionCompletionEvent(
                act,
                isVictory: true,
                LastCosmicStoryCompletion,
                totalKills,
                integrity01,
                duration,
                revealedPlanetId,
                revealedNamePt,
                revealedNameEn);

            _session?.NotifyCosmicMissionCompleted(LastCosmicMissionCompletionEvent);
            GameAudioManager.PlaySfxGlobal(GameSfxKind.LevelUp, 0.90f);

            ApplyJetFlightCursorLock(wantLocked: false);
            PushCommanderRadio(
                act.OpeningRadioSpeaker,
                LastCompletedCosmicActSummary.Message,
                "#FFD858",
                9.5f);
            OnToastMessage?.Invoke(!string.IsNullOrEmpty(LastCosmicStoryCompletion.SummaryMessage)
                ? LastCosmicStoryCompletion.SummaryMessage
                : LastCompletedCosmicActSummary.Message);
            OnCosmicStoryMissionCompleted?.Invoke(LastCosmicMissionCompletionEvent);
            OnCosmicActSummaryReady?.Invoke(LastCompletedCosmicActSummary);
            OnCosmicStoryBattleEnded?.Invoke(true, LastCosmicStoryCompletion);
        }

        private void EmitCosmicActDefeatSummary(CosmicStoryActDefinition act, string reasonMsg)
        {
            if (act == null || _isSpaceShipDead) return;
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            ReleaseAct1SettleInvulnerability();
            if (_session?.CosmicStory != null)
                _session.CosmicStory.ActiveActId = "";

            int totalKills = Math.Max(CosmicStoryEnemiesDestroyed, CosmicStoryPlayerKills);
            float integrity01 = GetCurrentCosmicStoryIntegrity01(isVictory: false);
            float duration = GetCurrentCosmicStoryDurationSeconds();
            string revealedPlanetId = PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetRevealedPlanetIdForCosmicAct(act.ActId);
            string revealedNamePt = string.IsNullOrEmpty(revealedPlanetId) ? "" : PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedPlanetId);
            string revealedNameEn = string.IsNullOrEmpty(revealedPlanetId) ? "" : PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNameEn(revealedPlanetId);

            LastCosmicStoryCompletion = new CosmicStoryCompletionResult
            {
                Ok = false,
                FirstTimeClear = false,
                ActId = act.ActId,
                SummaryMessage = reasonMsg
            };
            LastCompletedCosmicActSummary = BuildCosmicActSummary(
                act,
                isVictory: false,
                LastCosmicStoryCompletion,
                totalKills,
                integrity01,
                duration,
                revealedPlanetId,
                revealedNamePt,
                revealedNameEn,
                reasonMsg);
            LastCosmicMissionCompletionEvent = BuildCosmicMissionCompletionEvent(
                act,
                isVictory: false,
                LastCosmicStoryCompletion,
                totalKills,
                integrity01,
                duration,
                revealedPlanetId,
                revealedNamePt,
                revealedNameEn);

            _session?.NotifyCosmicMissionCompleted(LastCosmicMissionCompletionEvent);

            ApplyJetFlightCursorLock(wantLocked: false);
            PushCommanderRadio("PONTE DE EMERGÊNCIA", reasonMsg, "#FF4B64", 8f);
            OnCosmicStoryMissionCompleted?.Invoke(LastCosmicMissionCompletionEvent);
            OnCosmicActSummaryReady?.Invoke(LastCompletedCosmicActSummary);
            OnCosmicStoryBattleEnded?.Invoke(false, LastCosmicStoryCompletion);
        }

        private void SyncCosmicStoryTeamCountsFromLiveFleet()
        {
            if (_fleetEngine == null)
                return;

            int aliveAllied = 0;
            int aliveHostile = 0;
            var agents = _fleetEngine.CurrentAgents;
            if (agents == null) return;
            int count = Mathf.Min(_fleetEngine.AgentCount, agents.Length);
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0) continue;
                if (agents[i].Faction == SpaceFleetFaction.AlliedAnu) aliveAllied++;
                else aliveHostile++;
            }

            int playerAlive = (CombatState != null && CombatState.CurrentHullHp > 0.5f) ? 1 : 0;
            CosmicStoryTeamAnuAlive = playerAlive + aliveAllied;
            CosmicStoryTeamArchonAlive = aliveHostile;
        }

        private void TickCosmicStoryBattle(float dt)
        {
            TickAct1IntroAndMaterializations(dt);
            TickSpaceBountyEvents(dt);

            if (RadioDisplayTimer > 0f)
                RadioDisplayTimer = Mathf.Max(0f, RadioDisplayTimer - dt);
            if (_mothershipWarningSfxCooldown > 0f)
                _mothershipWarningSfxCooldown = Mathf.Max(0f, _mothershipWarningSfxCooldown - dt);

            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null)
                return;

            bool isMsDefense = IsMothershipDefenseMissionActive;
            bool isAct1 = string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);
            if (isMsDefense)
            {
                if (!isAct1 && TryGetLiveProtectedObjectiveAnchorLocal(out Vector3 liveAnchor))
                    _fleetEngine.SetDynamicObjectiveAnchor(new CosmicVec3(liveAnchor.x, liveAnchor.y, liveAnchor.z), DynamicProtectedObjectiveRadiusMeters);
                TickMothershipDefenseVisualsAndCounterAttack(dt);
            }

            // Durante a introdução / cutscenes do Ato 1, não avalia derrota/vitória ainda, mas mantém contadores ao vivo sincronizados
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying)
            {
                SyncCosmicStoryTeamCountsFromLiveFleet();
                return;
            }

            _cosmicStoryElapsedSeconds += dt;
            bool isInvulnerable = InvulnerabilityGuard.IsInvulnerable;
            if (!isInvulnerable)
                TickCosmicActMechanics(dt);

            int aliveHostile = _fleetEngine.AliveHostileCount;

            // Contagem monotônica baseada em total spawnado - vivos atuais (+ incremento direto nos death sites)
            // evita perda de baixas quando um enxame nasce no mesmo tick em que inimigos morrem!
            int destroyedFromTotal = Math.Max(0, _storyTotalHostilesSpawned - aliveHostile);
            if (destroyedFromTotal > CosmicStoryEnemiesDestroyed)
                CosmicStoryEnemiesDestroyed = destroyedFromTotal;
            _storyLastAliveHostiles = aliveHostile;

            SyncCosmicStoryTeamCountsFromLiveFleet();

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

            if (CosmicStoryBattleResolved || _isSpaceShipDead) return;

            // Derrota: bloqueada enquanto InvulnerabilityGuard.IsInvulnerable estiver ativo
            if (!isInvulnerable)
            {
                if (isMsDefense && (MothershipDefenseHp <= 0.1f || (ActiveCosmicMechanicState != null && ActiveCosmicMechanicState.IsDefeatConditionMet)))
                {
                    CosmicStoryBattleResolved = true;
                    CosmicStoryVictory = false;
                    bool isAct5 = string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase);
                    string defeatMsg = isAct1
                        ? TLocal(
                            "A Nave-Mãe Planetária sofreu dano crítico! Reagrupe e tente proteger a Nave-Mãe novamente!",
                            "The Planetary MotherShip took critical damage! Regroup and try defending the MotherShip again!")
                        : (isAct5
                            ? TLocal(
                                "A Arca Planetária sofreu dano crítico! Reagrupe na Nave-Mãe e tente novamente!",
                                "The Planetary Ark took critical damage! Regroup at the MotherShip and try again!")
                            : TLocal(
                                "O comboio protegido sofreu dano crítico! Reagrupe na Nave-Mãe e tente novamente!",
                                "The protected convoy suffered critical damage! Regroup at the MotherShip and try again!"));
                    EmitCosmicActDefeatSummary(ActiveCosmicStoryAct, defeatMsg);
                    return;
                }
                if (CombatState != null && CombatState.CurrentHullHp <= 0.1f)
                {
                    CosmicStoryBattleResolved = true;
                    CosmicStoryVictory = false;
                    string msg = TLocal(
                        "Nave Capitânia avariada! Recue à Nave-Mãe, reforce sua Frota de Batalha e tente novamente!",
                        "Flagship disabled! Return to the MotherShip, reinforce your Battle Fleet, and try again!");
                    EmitCosmicActDefeatSummary(ActiveCosmicStoryAct, msg);
                    return;
                }
            }

            // Atos de defesa por meta de abates (Ato I e Ato IX): vitória avaliada SEMPRE (mesmo se invulnerabilidade estiver presa!)
            // (Ato V escolta a Arca e avança por ondas até vencer todas as 3 ondas!)
            if (IsPlayerKillQuotaMissionActive)
            {
                if (CosmicStoryPlayerKills >= CosmicStoryPlayerKillsRequired)
                {
                    if (isAct1)
                        TriggerAct1VictoryAndDockingCutscene();
                    else
                        TriggerCosmicActVictorySummary(ActiveCosmicStoryAct);
                    return;
                }
                if (!isInvulnerable)
                {
                    if (isAct1)
                        EnsureAct1HostileReinforcements(aliveHostile);
                    else
                        EnsureConvoyDefenseReinforcements(aliveHostile);
                    SyncCosmicStoryTeamCountsFromLiveFleet();
                }
                _storyLastAliveHostiles = _fleetEngine != null ? _fleetEngine.AliveHostileCount : aliveHostile;
                return;
            }

            // Atos II–VIII e X: Onda derrotada -> próxima onda (quando vulnerável) ou VITÓRIA ÉPICA com modal dedicado!
            if (aliveHostile <= 0)
            {
                if (CosmicStoryCurrentWave < CosmicStoryTotalWaves)
                {
                    if (!isInvulnerable)
                    {
                        _storyWaveTransitionTimer += dt;
                        if (_storyWaveTransitionTimer >= 2.2f)
                        {
                            _storyWaveTransitionTimer = 0f;
                            SpawnNextCosmicStoryWave();
                        }
                    }
                }
                else
                {
                    TriggerCosmicActVictorySummary(ActiveCosmicStoryAct);
                }
            }
        }

        public void AbortCosmicStoryBattle()
        {
            IsCosmicAct1IntroPaused = false;
            SetAct1CutscenePlaying(false);
            _deferredStoryActAfterLaunchVideo = null;
            _act1WaitingForModal = false;
            _act1BattlefieldSpawned = false;
            _act1VictoryFinishedEmitted = false;
            _cosmicStoryElapsedSeconds = 0f;
            _cosmicMechStartElapsed = 0f;
            _act1CameraSettleTimer = -1f;
            _mothershipWarningSfxCooldown = 0f;
            _storyTotalHostilesSpawned = 0;
            _storyArkAgentIndex = -1;
            CosmicStoryVictory = false;
            CosmicStoryCurrentWave = 0;
            CosmicStoryTeamAnuAlive = 0;
            CosmicStoryTeamArchonAlive = 0;
            CosmicStoryPlayerKills = 0;
            CosmicStoryEnemiesDestroyed = 0;
            MothershipDefenseHp = 0f;
            MothershipDefenseShield = 0f;
            LastCosmicMissionCompletionEvent = null;
            LastCompletedCosmicActSummary = null;
            if (_session?.CosmicStory != null)
                _session.CosmicStory.ActiveActId = "";
            ReleaseAct1SettleInvulnerability();
            ResetMothershipDefenseState();
            _fleetEngine?.ClearDynamicObjectiveAnchor();
            _act1IntroOverlay?.HideAll();
            CleanupWarpMaterializations();
            ClearCosmicActMechanics();
            if (!IsCosmicStoryBattleActive) return;
            IsCosmicStoryBattleActive = false;
            ActiveCosmicStoryAct = null;
            CosmicStoryPlayerKillsRequired = 0;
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
