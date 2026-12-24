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

        /// <summary>True durante a abertura cinematográfica do Ato 1 do Cosmos (vídeo -> modal -> materialização -> diálogo).</summary>
        public bool IsCosmicAct1IntroPaused { get; private set; }
        /// <summary>True enquanto toca o vídeo de entrada ou o vídeo de vitória/atracagem do Ato 1.</summary>
        public bool IsAct1CutscenePlaying { get; private set; }
        public bool IsMothershipDefenseMissionActive =>
            IsCosmicStoryBattleActive && ActiveCosmicStoryAct != null && ActiveCosmicStoryAct.ProtectMothershipObjective;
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
        private bool _pendingAct1AfterTutorial;
        private float _mothershipShieldRegenDelay;
        private float _mothershipShieldPulse;
        private float _mothershipCounterAttackTimer;
        private int _mothershipSalvoCount;
        private int _act1ReplacementCounter;
        private bool _mothershipWarned60;
        private bool _mothershipWarned30;
        private GameObject _mothershipDefenseDomeGo;
        private Material _mothershipDefenseDomeMat;
        private PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay _act1IntroOverlay;

        public void QueueAct1AfterTutorial()
        {
            _pendingAct1AfterTutorial = true;
        }

        public void NotifySpaceFlightTutorialClosed()
        {
            if (!_pendingAct1AfterTutorial) return;
            GameSettingsManager.EnsureLoaded();
            if (!GameSettingsManager.HasSeenSpaceFlightTutorial) return;
            if (!IsActive || IsCosmicStoryBattleActive) return;
            if (_session?.Journey != null && _session.Journey.CosmicAct01Completed)
            {
                _pendingAct1AfterTutorial = false;
                return;
            }
            _pendingAct1AfterTutorial = false;
            BeginCosmicAct1IntroSequence();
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
            PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
            PhysicsWorld.Ship.LocalAngularVelocity = CosmicVec3.Zero;
            PhysicsWorld.Ship.CruiseThrottleRatio = 0f;
            Quaternion q = Quaternion.LookRotation(lookDir, Vector3.up);
            PhysicsWorld.Ship.Orientation = new CosmicQuat(q.x, q.y, q.z, q.w);
            SyncAllVisuals(0f);
            SnapCameraBehindShip();
        }

        private void EnsureMothershipDefenseDome()
        {
            if (_planetaryMothershipVisual == null) return;
            if (_mothershipDefenseDomeGo != null)
            {
                _mothershipDefenseDomeGo.SetActive(true);
                return;
            }
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "PlanetaryMothership_DefenseShieldDome";
            var col = dome.GetComponent<Collider>();
            if (col != null) SafeDestroy(col);
            dome.transform.SetParent(_planetaryMothershipVisual, false);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localRotation = Quaternion.identity;
            // Escala local compensada para envolver a arca planetária (targetRadius 175f)
            float invScale = _planetaryMothershipVisual.localScale.x > 0.001f ? 1f / _planetaryMothershipVisual.localScale.x : 1f;
            float rX = 215f * invScale * 2f;
            float rY = 128f * invScale * 2f;
            float rZ = 240f * invScale * 2f;
            dome.transform.localScale = new Vector3(rX, rY, rZ);

            var mr = dome.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                if (sh != null)
                {
                    _mothershipDefenseDomeMat = new Material(sh) { name = "Mat_MothershipDefenseShield" };
                    if (_mothershipDefenseDomeMat.HasProperty("_Surface")) _mothershipDefenseDomeMat.SetFloat("_Surface", 1f);
                    if (_mothershipDefenseDomeMat.HasProperty("_SrcBlend")) _mothershipDefenseDomeMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    if (_mothershipDefenseDomeMat.HasProperty("_DstBlend")) _mothershipDefenseDomeMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    if (_mothershipDefenseDomeMat.HasProperty("_ZWrite")) _mothershipDefenseDomeMat.SetFloat("_ZWrite", 0f);
                    _mothershipDefenseDomeMat.renderQueue = 3150;
                    ApplyDomeColor(0.06f);
                    mr.sharedMaterial = _mothershipDefenseDomeMat;
                }
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            _mothershipDefenseDomeGo = dome;
        }

        private void ApplyDomeColor(float alpha)
        {
            if (_mothershipDefenseDomeMat == null) return;
            float hpFrac = MothershipDefenseHpNormalized;
            Color tint = hpFrac < 0.35f
                ? Color.Lerp(new Color(1.00f, 0.24f, 0.32f, alpha), new Color(1.00f, 0.72f, 0.20f, alpha), Mathf.Clamp01(hpFrac / 0.35f))
                : Color.Lerp(new Color(0.24f, 0.90f, 1.00f, alpha), new Color(1.00f, 0.86f, 0.36f, alpha), Mathf.Clamp01(_mothershipShieldPulse * 0.65f));
            if (_mothershipDefenseDomeMat.HasProperty("_BaseColor")) _mothershipDefenseDomeMat.SetColor("_BaseColor", tint);
            if (_mothershipDefenseDomeMat.HasProperty("_Color")) _mothershipDefenseDomeMat.SetColor("_Color", tint);
        }

        private void DestroyMothershipDefenseDome()
        {
            if (_mothershipDefenseDomeGo != null)
            {
                SafeDestroy(_mothershipDefenseDomeGo);
                _mothershipDefenseDomeGo = null;
            }
            if (_mothershipDefenseDomeMat != null)
            {
                SafeDestroy(_mothershipDefenseDomeMat);
                _mothershipDefenseDomeMat = null;
            }
        }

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
            _mothershipCounterAttackTimer = 1.6f;
            _mothershipSalvoCount = 0;
            _act1ReplacementCounter = 0;
            _mothershipWarned60 = false;
            _mothershipWarned30 = false;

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

            ClearFleetBattleResources();
            _fleetEngine = new SpaceFleetSimulationEngine(MaxFleetAgentsCapacity, MaxInstancedFleetBoltsPerFaction);
            _fleetEngine.SetTacticalOrder(SpaceFleetTacticalOrder.EscortDome_F2);
            _fleetEngine.PauseCombatForIntro = true;
            // Aliados apoiam visualmente sem roubar todas as kills exigidas do jogador
            _fleetEngine.SetAlliedDamageBuff(0.32f);

            var rootGo = new GameObject("OrbitalFleetBattleRoot");
            _fleetRoot = rootGo.transform;
            _fleetRoot.SetParent(_worldRoot, false);
            _fleetRoot.localPosition = Vector3.zero;
            EnsureFleetInstancedLaserResources();

            _storyArenaCenterLocal = GetMothershipLocalPosition();
            PositionPlayerNearMothershipFacingIt(distanceMeters: 460f, sideOffsetMeters: -135f, elevMeters: 46f);
            EnsureMothershipDefenseDome();

            if (_session?.CosmicStory != null)
                _session.CosmicStory.ActiveActId = act.ActId;

            ApplyJetFlightCursorLock(wantLocked: false);
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;

            // Toca o vídeo 3D real de entrada (nossa nave chegando para proteger a Nave-Mãe sob ataque)
            if (Application.isPlaying)
            {
                IsAct1CutscenePlaying = true;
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

        private void OnAct1IntroVideoFinished()
        {
            IsAct1CutscenePlaying = false;
            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null) return;
            _storyArenaCenterLocal = GetMothershipLocalPosition();
            PositionPlayerNearMothershipFacingIt(distanceMeters: 460f, sideOffsetMeters: -135f, elevMeters: 46f);
            _act1CameraSettleTimer = 0.35f;
            _act1WaitingForModal = true;
            ApplyJetFlightCursorLock(wantLocked: false);
        }

        private void OnAct1Mission1ModalAccepted()
        {
            _act1WaitingForModal = false;
            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null || PhysicsWorld?.Ship == null)
            {
                IsCosmicAct1IntroPaused = false;
                return;
            }

            Vector3 msLocal = GetMothershipLocalPosition();
            _storyArenaCenterLocal = msLocal;
            Vector3 shipLocal = new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z);
            Vector3 right = _shipRoot != null ? _shipRoot.transform.right : Vector3.right;
            Vector3 fwd = _shipRoot != null ? _shipRoot.transform.forward : Vector3.forward;

            // 1. Materializa caças aliados de escolta ao lado do jogador com VFX de dobra!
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
                        Vector3 pos = shipLocal + right * (side * (48f + rank * 32f)) + fwd * (24f - rank * 16f) + Vector3.up * (((allyIdx % 3) - 1) * 10f);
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
                        if (agentIdx >= 0 && _fleetShipObjects.Count > prevCount)
                            SpawnTeleportMaterializationVfx(_fleetShipObjects[_fleetShipObjects.Count - 1], SpaceOriginOffset + pos);
                        allyIdx++;
                    }
                }
            }

            // 2. Spawna as 10 naves Arconte em perímetro atacando a Nave-Mãe Planetária (combate pausado durante o diálogo)
            SpawnNextCosmicStoryWave();
            if (_fleetEngine != null) _fleetEngine.PauseCombatForIntro = true;

            // 3. Diálogo rápido da Ponte da Nave-Mãe -> Herói
            string heroName = _session?.Journey?.HeroName;
            if (string.IsNullOrWhiteSpace(heroName) && _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                heroName = _session.PlayerSquad[0].Name;

            if (_act1IntroOverlay == null)
                _act1IntroOverlay = PlanetDiscover.Presentation.UI.CosmicAct1IntroOverlay.Ensure(transform);

            _act1IntroOverlay.StartInSpaceDialogue(heroName, OnAct1DialogueFinished);
        }

        private void OnAct1DialogueFinished()
        {
            IsCosmicAct1IntroPaused = false;
            if (_fleetEngine != null)
                _fleetEngine.PauseCombatForIntro = false;

            ApplyJetFlightCursorLock(wantLocked: !GameCursorTheme.IsUiPointerRequired);
            OnToastMessage?.Invoke(TLocal(
                $"PROTEJA A NAVE-MÃE! Abata {CosmicStoryPlayerKillsRequired} naves inimigas enquanto ela contra-ataca!",
                $"PROTECT THE MOTHERSHIP! Destroy {CosmicStoryPlayerKillsRequired} hostile ships as it returns fire!"));
            if (ActiveCosmicStoryAct != null)
                OnCosmicStoryBattleStarted?.Invoke(ActiveCosmicStoryAct);
        }

        public void ApplyMothershipDefenseDamage(float rawDamage)
        {
            if (!IsMothershipDefenseMissionActive || CosmicStoryBattleResolved || IsCosmicAct1IntroPaused || IsAct1CutscenePlaying)
                return;
            if (rawDamage <= 0f) return;

            _mothershipShieldRegenDelay = 4.2f;
            _mothershipShieldPulse = 1.0f;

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

            float hpFrac = MothershipDefenseHpNormalized;
            if (!_mothershipWarned60 && hpFrac <= 0.60f && hpFrac > 0.30f)
            {
                _mothershipWarned60 = true;
                PushCommanderRadio("PONTE DA NAVE-MÃE ANU",
                    TLocal("Escudos comprometidos! Casco em 60% — intercepte os atacantes!", "Shields failing! Hull at 60% — intercept the attackers!"),
                    "#FFB838", 5.5f);
            }
            else if (!_mothershipWarned30 && hpFrac <= 0.30f && hpFrac > 0.01f)
            {
                _mothershipWarned30 = true;
                PushCommanderRadio("PONTE DE EMERGÊNCIA",
                    TLocal("ALERTA CRÍTICO! Casco da Nave-Mãe abaixo de 30%!", "CRITICAL ALERT! MotherShip hull below 30%!"),
                    "#FF3B5C", 6.5f);
            }
        }

        public void NotifyHostileFleetAgentKilled(bool fromPlayer)
        {
            if (!IsMothershipDefenseMissionActive || CosmicStoryBattleResolved) return;
            if (fromPlayer)
            {
                CosmicStoryPlayerKills = Mathf.Min(CosmicStoryPlayerKillsRequired, CosmicStoryPlayerKills + 1);
                OnToastMessage?.Invoke(TLocal(
                    $"Abate confirmado! ({CosmicStoryPlayerKills}/{CosmicStoryPlayerKillsRequired})",
                    $"Kill confirmed! ({CosmicStoryPlayerKills}/{CosmicStoryPlayerKillsRequired})"));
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

            // Onda Inimiga Arconte! (No Ato I, cercam a Nave-Mãe Planetária real!)
            int hIdx = 0;
            bool isMsDefenseSpawn = IsMothershipDefenseMissionActive;
            Vector3 hostileAnchor = isMsDefenseSpawn ? GetMothershipLocalPosition() : shipLocal;
            if (wave.HostileShips != null)
            {
                for (int i = 0; i < wave.HostileShips.Count; i++)
                {
                    var entry = wave.HostileShips[i];
                    for (int c = 0; c < entry.Count; c++)
                    {
                        Vector3 pos;
                        if (isMsDefenseSpawn)
                        {
                            float ang = hIdx * (Mathf.PI * 2f / Math.Max(1, CosmicStoryTotalEnemiesInAct)) + 0.2f;
                            float rad = entry.ShipCatalogId == "ship_archon_lightning_lance" ? 410f : 320f + (hIdx % 2) * 55f;
                            float elev = ((hIdx % 3) - 1) * 48f;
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

        private void TickMothershipDefenseVisualsAndCounterAttack(float dt)
        {
            if (_mothershipShieldPulse > 0f)
                _mothershipShieldPulse = Mathf.Max(0f, _mothershipShieldPulse - dt * 1.8f);

            if (_mothershipShieldRegenDelay > 0f)
            {
                _mothershipShieldRegenDelay = Mathf.Max(0f, _mothershipShieldRegenDelay - dt);
            }
            else if (MothershipDefenseShield < MothershipDefenseMaxShield && MothershipDefenseHp > 0.1f)
            {
                MothershipDefenseShield = Mathf.Min(MothershipDefenseMaxShield, MothershipDefenseShield + 48f * dt);
            }

            if (_mothershipDefenseDomeGo != null)
            {
                float shieldFrac = MothershipDefenseShieldNormalized;
                float baseAlpha = shieldFrac > 0.01f ? 0.045f + shieldFrac * 0.045f : 0.02f;
                float pulseAlpha = _mothershipShieldPulse * 0.26f;
                ApplyDomeColor(Mathf.Clamp(baseAlpha + pulseAlpha, 0.02f, 0.36f));
            }

            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying || CosmicStoryBattleResolved || _fleetEngine == null)
                return;

            // Contra-ataque real da Nave-Mãe Planetária (dispara até 2 feixes ciano-dourados nas naves atacantes próximas!)
            _mothershipCounterAttackTimer -= dt;
            if (_mothershipCounterAttackTimer > 0f) return;
            _mothershipCounterAttackTimer = 2.1f;

            Vector3 msLocal = GetMothershipLocalPosition();
            Vector3 msWorld = SpaceOriginOffset + msLocal;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            int shotsFired = 0;

            for (int i = 0; i < count && shotsFired < 2; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 foeLocal = new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                if ((foeLocal - msLocal).sqrMagnitude > 1250f * 1250f) continue;

                Vector3 turretOffset = shotsFired == 0 ? new Vector3(-42f, 48f, 36f) : new Vector3(42f, 38f, -24f);
                Vector3 muzzleWorld = msWorld + turretOffset;
                Vector3 foeWorld = SpaceOriginOffset + foeLocal;
                SpawnUniqueBeamVfx(muzzleWorld, foeWorld, new Color(0.28f, 0.94f, 1.00f), new Color(1.00f, 0.84f, 0.30f), 2.1f, 0.42f);
                float counterDmg = Mathf.Clamp(agents[i].MaxHealth * 0.16f, 18f, 52f);
                // fromPlayer: false -> Nave-Mãe ajuda no combate e pode abater inimigos, mas o jogador precisa garantir seus 10 abates!
                DamageSingleHostileFleetAgent(i, counterDmg, isCrit: false, fromPlayer: false);
                shotsFired++;
            }

            if (shotsFired > 0)
            {
                _mothershipSalvoCount++;
                if (_mothershipSalvoCount % 3 == 0)
                    SpawnUniqueRingWaveVfx(msWorld, new Color(0.28f, 0.94f, 1.00f), 90f, 290f, 0.85f);
            }
        }

        private void EnsureAct1HostileReinforcements(int aliveHostile)
        {
            if (_fleetEngine == null || CosmicStoryBattleResolved) return;
            int remainingKillsNeeded = Math.Max(0, CosmicStoryPlayerKillsRequired - CosmicStoryPlayerKills);
            if (remainingKillsNeeded <= 0) return;
            int desiredAlive = Math.Min(remainingKillsNeeded, 6);
            if (aliveHostile >= desiredAlive) return;

            Vector3 msLocal = GetMothershipLocalPosition();
            int toSpawn = desiredAlive - aliveHostile;
            for (int k = 0; k < toSpawn; k++)
            {
                _act1ReplacementCounter++;
                string shipId = (_act1ReplacementCounter % 5 == 0)
                    ? "ship_archon_lightning_lance"
                    : "ship_archon_void_scythe";
                float ang = (_act1ReplacementCounter * 1.37f) % (Mathf.PI * 2f);
                float rad = 430f + (_act1ReplacementCounter % 3) * 55f;
                float elev = ((_act1ReplacementCounter % 3) - 1) * 52f;
                Vector3 pos = msLocal + new Vector3(Mathf.Cos(ang) * rad, elev, Mathf.Sin(ang) * rad);
                SpawnArmadaFleetShip(
                    SpaceFleetFaction.HostileArchon,
                    shipId,
                    pos,
                    statScale: 0.90f,
                    isPlayerHangarShip: false,
                    isBoss: false,
                    bossTitle: "",
                    callsign: $"ARC-R-{_act1ReplacementCounter}",
                    wingRole: BattleFleetWingRole.Vanguard);
                SpawnUniqueRingWaveVfx(SpaceOriginOffset + pos, new Color(0.95f, 0.22f, 0.56f), 5f, 28f, 1.0f);
            }
        }

        private void TriggerAct1VictoryAndDockingCutscene()
        {
            CosmicStoryBattleResolved = true;
            CosmicStoryVictory = true;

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
                ? _session.CompleteCosmicStoryAct(ActiveCosmicStoryAct.ActId, Math.Max(CosmicStoryEnemiesDestroyed, CosmicStoryPlayerKills))
                : new CosmicStoryCompletionResult { Ok = true, ActId = ActiveCosmicStoryAct.ActId };

            _session?.Journey?.CompleteCosmicAct01AndRevealMotherShip();
            OnRadarDiscoveryChanged?.Invoke();
            DestroyMothershipDefenseDome();

            if (Application.isPlaying)
            {
                IsAct1CutscenePlaying = true;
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
            IsAct1CutscenePlaying = false;
            if (_session != null)
                _session.ConsolidateSessionXpAndSaveCheckpoint("Nave-Mãe Planetária · Base Central", out _, out _);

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
            OnCosmicStoryBattleEnded?.Invoke(true, LastCosmicStoryCompletion);
        }

        private void TickCosmicStoryBattle(float dt)
        {
            TickAct1IntroAndMaterializations(dt);

            if (RadioDisplayTimer > 0f)
                RadioDisplayTimer = Mathf.Max(0f, RadioDisplayTimer - dt);

            if (!IsCosmicStoryBattleActive || ActiveCosmicStoryAct == null || _fleetEngine == null)
                return;

            bool isMsDefense = IsMothershipDefenseMissionActive;
            if (isMsDefense)
                TickMothershipDefenseVisualsAndCounterAttack(dt);

            // Durante a introdução / cutscenes do Ato 1, não avalia derrota/vitória ainda
            if (IsCosmicAct1IntroPaused || IsAct1CutscenePlaying)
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

            // Derrota: no Ato I ocorre se a vida da Nave-Mãe ou do caça do jogador chegar a 0
            if (isMsDefense && MothershipDefenseHp <= 0.1f)
            {
                CosmicStoryBattleResolved = true;
                CosmicStoryVictory = false;
                LastCosmicStoryCompletion = new CosmicStoryCompletionResult
                {
                    Ok = false,
                    ActId = ActiveCosmicStoryAct.ActId,
                    SummaryMessage = TLocal(
                        "A Nave-Mãe Planetária sofreu dano crítico! Reagrupe e tente proteger a Nave-Mãe novamente!",
                        "The Planetary MotherShip took critical damage! Regroup and try defending the MotherShip again!")
                };
                PushCommanderRadio("PONTE DE EMERGÊNCIA", LastCosmicStoryCompletion.SummaryMessage, "#FF4B64", 8f);
                OnCosmicStoryBattleEnded?.Invoke(false, LastCosmicStoryCompletion);
                return;
            }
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
                PushCommanderRadio("PONTE DE EMERGÊNCIA", LastCosmicStoryCompletion.SummaryMessage, "#FF4B64", 8f);
                OnCosmicStoryBattleEnded?.Invoke(false, LastCosmicStoryCompletion);
                return;
            }

            // Ato I (Proteger a Nave-Mãe): exige 10 abates pessoais do jogador -> vídeo de vitória e atracagem!
            if (isMsDefense)
            {
                if (CosmicStoryPlayerKills >= CosmicStoryPlayerKillsRequired)
                {
                    TriggerAct1VictoryAndDockingCutscene();
                    return;
                }
                EnsureAct1HostileReinforcements(aliveHostile);
                _storyLastAliveHostiles = _fleetEngine != null ? _fleetEngine.AliveHostileCount : aliveHostile;
                return;
            }

            // Atos 2-6: Onda derrotada -> próxima onda ou VITÓRIA ÉPICA!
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
                    OnRadarDiscoveryChanged?.Invoke();

                    string revealedPlanetId = PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetRevealedPlanetIdForCosmicAct(ActiveCosmicStoryAct.ActId);
                    string revealSuffix = string.IsNullOrEmpty(revealedPlanetId)
                        ? ""
                        : TLocal(
                            $" | {PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedPlanetId)} liberado no Atlas Estelar!",
                            $" | {PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNameEn(revealedPlanetId)} unlocked in the Star Atlas!");

                    PushCommanderRadio(
                        ActiveCosmicStoryAct.OpeningRadioSpeaker,
                        TLocal(ActiveCosmicStoryAct.VictoryRadioPt, ActiveCosmicStoryAct.VictoryRadioEn) + revealSuffix,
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
            IsAct1CutscenePlaying = false;
            _act1WaitingForModal = false;
            _act1CameraSettleTimer = -1f;
            _act1IntroOverlay?.HideAll();
            DestroyMothershipDefenseDome();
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
