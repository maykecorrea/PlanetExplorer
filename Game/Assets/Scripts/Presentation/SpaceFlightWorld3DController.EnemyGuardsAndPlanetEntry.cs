using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.FrontierPlanets;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    public enum SpaceHitMarkerKind
    {
        None = 0,
        Normal = 1,
        Crit = 2,
        Kill = 3
    }

    public struct SpaceTargetLockSnapshot
    {
        public bool HasTarget;
        public string TargetName;
        public string RoleTag;
        public bool IsBoss;
        public Vector3 WorldPos;
        public Vector3 LeadWorldPos;
        public float Hp;
        public float MaxHp;
        public float Shield;
        public float MaxShield;
        public float DistanceMeters;
        public string PlanetId;
        public bool IsSpaceMonster;
        public string SpaceMonsterSpeciesId;
        public int SpaceMonsterLevel;
        public int SpaceMonsterThreatTier;
        public int ActiveSkillIndex;
        public float ActiveSkillCast01;
        public float Skill0Cooldown01;
        public float Skill1Cooldown01;
        public float Skill2Cooldown01;
        public string AccentHex;
        public SpaceMissileTargetKind TargetKind;
        public string TargetId;
        public int TargetIndex;
        public bool IsMissionTarget;
        public SpaceTargetSource TargetSource;
    }

    public sealed class SpaceDamagePopup
    {
        public Vector3 WorldPos;
        public Vector3 Velocity;
        public string Text;
        public Color Color;
        public float Age;
        public float Duration;
        public bool IsCrit;
        public bool IsBig;
    }

    /// <summary>
    /// Parte 2 do Mapa Cósmico 3D — Combate Espacial AAA em 8 Fases por Habilidade:
    /// - Esquadrões hostis (`enemy_space_fighter`, `enemy_space_heavy`, `enemy_space_sniper` + `Dreadnought Orbital`)
    ///   com turbinas volumétricas carmesim, escudos recarregáveis e IA de perseguição/órbita.
    /// - Sequenciador VFX 3D de 8 Fases sincronizado com a UI-UX para cada uma das 6 skills (`[1]`–`[6]`):
    ///   feixes plasma dual-core com rastro aditivo, mísseis teleguiados com ejeção escalonada, domo hexagonal
    ///   com ripple de impacto, anéis sônicos de pós-combustão, enxame nanita esmeralda e fenda de dobra quântica.
    /// - Explosões 3D multi-estágio (bola de fogo + onda de choque + faíscas radiais + luz), travamento de alvo
    ///   com Lead Pip preditivo (`[R]`), hit-marker, números de dano flutuantes e recompensas reais (Soberanos + XP/JP).
    /// - Entrada nos planetas (`[F]`) e Colonização exclusiva com a Nave Gota (`mothership_droplet_flight`).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        internal sealed class EnemyGuardShip
        {
            public string PlanetId;
            public string ShipRole;
            public string DisplayNamePt;
            public string DisplayNameEn;
            public string RoleTagPt;
            public string RoleTagEn;
            public bool IsBoss;
            public bool IsSectorRoamer;
            public Transform Root;
            public ShipThrusterVfxRig ThrusterRig;
            public List<ShipThrusterVfxRig> ExtraThrusters;
            public TrailRenderer Trail;
            public Vector3 LastPos;
            public Vector3 Velocity;
            public Vector3 RoamAnchorOffset;
            public float OrbitRadius;
            public float OrbitAngle;
            public float OrbitSpeed;
            public float OrbitElevation;
            public float Hp;
            public float MaxHp;
            public float Shield;
            public float MaxShield;
            public float ShieldRegenDelay;
            public float FireCooldown;
            public float RespawnTimer;
            public bool IsChasing;
            public bool IsAlive = true;
            public int LastAttackerAllyIndex = -1;
            public float LastAttackerAllyTimer;
            public bool AttackingMothership;
            public SpaceFlightAiManeuverState AiState = SpaceFlightAiManeuverState.ApproachStraight;
            public float AiStateTimer = 3.5f;
            public float AiTurnSign = 1f;
            public float DamageMult = 1f;
        }

        private sealed class SpaceLaserBolt
        {
            public GameObject Go;
            public Transform SpinVisualRoot;
            public Transform CometTailRoot;
            public Light NozzleLight;
            public Vector3 Velocity;
            public Vector3 LaunchRight;
            public Vector3 LaunchUp;
            public float LifeRemaining;
            public float Age;
            public float WeavePhase;
            public float WeaveSign;
            public float WeaveAmp;
            public bool IgnitionDone;
            public bool FromPlayer;
            public bool IsHomingMissile;
            public bool IsCrit;
            public bool TerminalTriggered;
            public float Damage;
            public EnemyGuardShip LockedTarget;
            public EnemyGuardShip SourceGuard;
            public int LockedFleetHostileIndex = -1;
            public int LockedSpaceMonsterIndex = -1;
        }

        private sealed class LingeringCometTail
        {
            public GameObject Go;
            public float TimeRemaining;
        }

        private readonly List<LingeringCometTail> _lingeringCometTails = new List<LingeringCometTail>();
        private int _missileSwarmSequence;
        private Mesh _missileHullMesh;
        private Mesh _missileWarheadMesh;
        private Mesh _missileBandMesh;
        private Mesh _missileNozzleMesh;
        private Mesh _missileFinsMesh;
        private Mesh _missileFlameConeMesh;
        private Texture2D _cometGlowTex;
        private Texture2D _cometNoiseTex;
        private Material _missileHullMat;
        private Material _missileWarheadMat;
        private Material _missileFinMat;
        private Material _missileFlameOuterMat;
        private Material _missileFlameCoreMat;
        private Material _cometTrailCoreMat;
        private Material _cometTrailHazeMat;
        private Material _cometSparkMat;

        private sealed class TransientSpaceVfx
        {
            public GameObject Go;
            public Material Mat;
            public Light FlashLight;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color StartColor;
            public Color EndColor;
            public bool FaceCamera;
            public float LightStartIntensity;
            public Renderer CachedRenderer;
            public bool RendererResolved;
        }

        private sealed class ScheduledPhaseFx
        {
            public float Delay;
            public Action Callback;
        }

        private static readonly string[] EnemyShipResources =
        {
            "Models/Ships/Enemies/enemy_space_fighter",
            "Models/Ships/Enemies/enemy_space_heavy",
            "Models/Ships/Enemies/enemy_space_sniper"
        };

        private static readonly string[] EnemyShipTexturePrefixes =
        {
            "enemy_space_fighter",
            "enemy_space_heavy",
            "enemy_space_sniper"
        };

        private static readonly string[] EnemyShipAlbedoSuffixes = { "_albedo", "_basecolor" };
        private static readonly string[] EnemyShipNormalSuffixes = { "_normal" };
        private static readonly string[] EnemyShipMetallicSuffixes = { "_metallic_smoothness", "_metallic" };
        private static readonly string[] EnemyShipEmissiveSuffixes = { "_emissive" };

        private readonly struct CachedEnemyPbrTexture
        {
            public readonly Texture2D Texture;
            public readonly bool FromEnemiesFolder;

            public CachedEnemyPbrTexture(Texture2D texture, bool fromEnemiesFolder)
            {
                Texture = texture;
                FromEnemiesFolder = fromEnemiesFolder;
            }
        }

        private readonly Dictionary<string, CachedEnemyPbrTexture> _enemyShipPbrTexCache = new Dictionary<string, CachedEnemyPbrTexture>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Material> _enemyShipPbrMatCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        private readonly List<EnemyGuardShip> _enemyGuards = new List<EnemyGuardShip>();
        private readonly List<SpaceLaserBolt> _activeLasers = new List<SpaceLaserBolt>();
        private readonly List<TransientSpaceVfx> _transientVfx = new List<TransientSpaceVfx>();
        private readonly List<ScheduledPhaseFx> _scheduledFx = new List<ScheduledPhaseFx>();
        private readonly List<SpaceDamagePopup> _damagePopups = new List<SpaceDamagePopup>();
        private readonly HashSet<string> _fallbackColonizedExplorationPlanets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _lastPlanetGateBlockReasonPt = "";
        private string _lastPlanetGateBlockReasonEn = "";

        private Transform _enemyGuardsContainer;
        private System.Random _enemyPatrolRng;
        private EnemyGuardShip _lockedEnemy;
        private float _spawnGraceTimer = 6.0f;
        private float _enemyReacquireCooldown; // t689u: atraso de reaquisicao pos-dobra
        private bool _enemyAiWasWarping;
        private float _shieldAlertCooldown;
        private float _lowEnergyToastCooldown;
        private float _warpRingAccum;
        private bool _hudContinuousLaserHeld;
        private Texture2D _shockwaveRingTex;
        private Texture2D _impactStarTex;
        private bool _spaceCombatClipsLoaded;
        private AudioClip _spaceExplosionNormalClip;
        private AudioClip _spaceExplosionBossClip;
        private AudioClip _spaceExplosionBossLayerClip;
        private AudioClip _spaceLaserSoftClip;
        private AudioSource _spaceCombatAudioSrc;
        private float _lastSpaceExplosionSfxTime = -99f;
        private float _lastSpaceLaserSfxTime = -99f;
        private const float SpaceExplosionSfxCooldownSec = 0.16f;
        private const float SpaceLaserSfxCooldownSec = 0.22f;

        public void SetHudContinuousLaserHold(bool held) => _hudContinuousLaserHeld = held;

        public SpaceTargetLockSnapshot CurrentTargetLock { get; private set; }
        public IReadOnlyList<SpaceDamagePopup> ActiveDamagePopups => _damagePopups;
        public SpaceHitMarkerKind HitMarkerKind { get; private set; }
        public float HitMarkerTimer { get; private set; }
        public int TotalSpaceKills { get; private set; }
        public int CurrentKillStreak { get; private set; }
        public float ThrusterBoostBlend01 => _thrusterBoostBlend;
        public int SpawnedEnemyShipCount => _enemyGuards.Count;
        public int AliveEnemyShipCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _enemyGuards.Count; i++)
                    if (_enemyGuards[i].IsAlive) n++;
                return n;
            }
        }
        public int ActiveSectorRoamerCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _enemyGuards.Count; i++)
                    if (_enemyGuards[i].IsSectorRoamer && _enemyGuards[i].IsAlive) n++;
                return n;
            }
        }

        public bool IsPlanetColonized(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            if (_session != null)
            {
                if (_session.ColonizedExplorationPlanetIds != null && _session.IsExplorationPlanetColonized(planetId))
                    return true;
                return _session.PlanetConquest?.GetRecord(planetId)?.IsConquered ?? false;
            }
            return _fallbackColonizedExplorationPlanets.Contains(planetId);
        }

        private int ResolveMainHeroLevel()
        {
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                return Mathf.Clamp(_session.PlayerSquad[0].Level, 1, 105);
            return 1;
        }

        public int CountAliveEnemiesNearPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return 0;
            int count = 0;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g.IsAlive && !g.IsSectorRoamer && string.Equals(g.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }

        // =====================================================================
        // PORTÃO ORBITAL DE TERRA NOVA: só libera clique/[F] após destruir TODAS as naves em órbita
        // =====================================================================
        private readonly HashSet<string> _clearedPlanetOrbits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Órbita travada como limpa (última nave orbital abatida) ou sem naves vivas.</summary>
        public bool IsPlanetOrbitCleared(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            return _clearedPlanetOrbits.Contains(planetId) || CountAliveEnemiesNearPlanet(planetId) == 0;
        }

        /// <summary>Guardas orbitais abatidos em órbitas já limpas (não renascem neste voo).</summary>
        public int PermanentlyClearedOrbitalGuardCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _enemyGuards.Count; i++)
                {
                    var g = _enemyGuards[i];
                    if (!g.IsAlive && !g.IsSectorRoamer && _clearedPlanetOrbits.Contains(g.PlanetId)) n++;
                }
                return n;
            }
        }

        /// <summary>
        /// Destrói todas as naves orbitais vivas de um planeta pelo MESMO pipeline de abate (lasers/mísseis/minas).
        /// Usado em testes EditMode e Dev Mode. Retorna quantas naves foram destruídas.
        /// </summary>
        public int DestroyAllOrbitalGuardsOfPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return 0;
            int killed = 0;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.IsSectorRoamer || !string.Equals(g.PlanetId, planetId, StringComparison.OrdinalIgnoreCase)) continue;
                var bolt = new SpaceLaserBolt { Damage = (g.MaxHp + g.MaxShield) * 10f + 99999f, IsCrit = false, FromPlayer = true };
                Vector3 pos = g.Root != null ? g.Root.position : Vector3.zero;
                ApplyDamageToEnemyGuard(g, bolt, pos);
                if (!g.IsAlive) killed++;
            }
            ForceEndKillCamAndRestoreTimeScale();
            return killed;
        }

        /// <summary>Terra Nova exige 0 naves orbitais vivas; os demais planetas não são bloqueados.</summary>
        public bool CanEnterPlanetNow(string planetId, out int remainingOrbitalShips)
        {
            remainingOrbitalShips = CountAliveEnemiesNearPlanet(planetId);
            bool cleared = !string.IsNullOrEmpty(planetId) && _clearedPlanetOrbits.Contains(planetId);
            return TerraNovaOrbitalEntryRules.CanClickToEnterPlanet(planetId, remainingOrbitalShips, cleared);
        }

        /// <summary>
        /// Entrada única usada pelo Radar Estelar, pelo botão do card de órbita e pela tecla [F].
        /// Retorna false (com aviso) enquanto houver naves inimigas na órbita de Terra Nova.
        /// </summary>
        public bool TryEnterPlanetFromRadarOrOrbit(string planetId)
        {
            if (PhysicsWorld == null || string.IsNullOrEmpty(planetId)) return false;
            if (string.Equals(planetId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase)) return false;
            var body = PhysicsWorld.GetBody(planetId);
            if (body == null || body.IsStar) return false;

            if (!CanEnterPlanetNow(planetId, out int remaining))
            {
                PhysicsWorld.SelectTargetBody(planetId);
                OnToastMessage?.Invoke(TLocal(
                    TerraNovaOrbitalEntryRules.FormatBlockedToast(body.Name, remaining, english: false),
                    TerraNovaOrbitalEntryRules.FormatBlockedToast(body.Name, remaining, english: true)));
                return false;
            }

            PhysicsWorld.SelectTargetBody(planetId);
            HandlePlanetEntryRequest(body);
            return true;
        }

        private void LatchPlanetOrbitClearedIfWiped(EnemyGuardShip guard)
        {
            if (guard == null || string.IsNullOrEmpty(guard.PlanetId)) return;
            int remaining = guard.IsSectorRoamer ? 1 : CountAliveEnemiesNearPlanet(guard.PlanetId);
            if (!TerraNovaOrbitalEntryRules.ShouldLatchOrbitCleared(guard.IsSectorRoamer, remaining)) return;
            if (!_clearedPlanetOrbits.Add(guard.PlanetId)) return;

            // Órbita limpa permanece limpa neste voo: cancela o respawn dos guardas orbitais desse planeta
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var og = _enemyGuards[i];
                if (!og.IsSectorRoamer && !og.IsAlive && string.Equals(og.PlanetId, guard.PlanetId, StringComparison.OrdinalIgnoreCase))
                    og.RespawnTimer = 0f;
            }

            if (_session?.PlanetConquest != null && _session.Galaxy != null)
                _session.ClearOrbitalConquestHook(guard.PlanetId);
            RefreshConquestRings();

            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(guard.PlanetId))
            {
                string pName = PhysicsWorld?.GetBody(guard.PlanetId)?.Name ?? "Terra Nova";
                OnToastMessage?.Invoke(TLocal(
                    TerraNovaOrbitalEntryRules.FormatUnlockedToast(pName, english: false),
                    TerraNovaOrbitalEntryRules.FormatUnlockedToast(pName, english: true)));
            }
        }

        public void CycleLockedEnemyTarget()
        {
            if (_shipRoot == null) return;
            Vector3 playerPos = _shipRoot.transform.position;

            var unified = new List<(int kind, EnemyGuardShip guard, int index, float score, string labelPt, string labelEn, float dist)>(24);

            // 1. Guardas planetários vivos
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g == null || !g.IsAlive || g.Root == null) continue;
                float d = Vector3.Distance(g.Root.position, playerPos);
                if (d > 460f) continue;
                unified.Add((0, g, i, d, g.DisplayNamePt, g.DisplayNameEn, d));
            }

            // 2. Monstros espaciais vivos
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float d = Vector3.Distance(m.Root.position, playerPos);
                if (d > SpaceMonsterTargetLockRange) continue;
                unified.Add((1, null, i, d, m.Species.NamePt, m.Species.NameEn, d));
            }

            // 3. Armada Hostil Arconte / Bosses do Modo História
            if (_fleetEngine != null)
            {
                var agents = _fleetEngine.CurrentAgents;
                int count = _fleetEngine.AgentCount;
                float maxFleetDist = IsCosmicStoryBattleActive ? 1400f : 680f;
                for (int i = 0; i < count; i++)
                {
                    if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                    Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                    float d = Vector3.Distance(wp, playerPos);
                    if (d > maxFleetDist) continue;
                    string label = ResolveFleetAgentDisplayName(i);
                    unified.Add((2, null, i, d, label, label, d));
                }
            }

            if (unified.Count == 0)
            {
                _lockedEnemy = null;
                _lockedSpaceMonsterIndex = -1;
                _lockedFleetHostileIndex = -1;
                ClearManualPinnedTarget();
                return;
            }

            unified.Sort((a, b) => a.score.CompareTo(b.score));

            int curIdx = -1;
            for (int i = 0; i < unified.Count; i++)
            {
                var item = unified[i];
                if (item.kind == 0 && _lockedEnemy != null && item.guard == _lockedEnemy) { curIdx = i; break; }
                if (item.kind == 1 && _lockedEnemy == null && _lockedSpaceMonsterIndex == item.index) { curIdx = i; break; }
                if (item.kind == 2 && _lockedEnemy == null && _lockedSpaceMonsterIndex < 0 && _lockedFleetHostileIndex == item.index) { curIdx = i; break; }
            }

            var next = unified[(curIdx + 1) % unified.Count];
            _lockedEnemy = null;
            _lockedSpaceMonsterIndex = -1;
            _lockedFleetHostileIndex = -1;

            if (next.kind == 0)
            {
                _lockedEnemy = next.guard;
                SetManualPinnedTarget(SpaceMissileTargetKind.Guard, next.index, BuildGuardAimId(next.index, next.guard));
                UpdateUnifiedTargetLockAndMissionMarkers(playerPos, 0f);
                OnToastMessage?.Invoke(TLocal(
                    $"Alvo travado: {next.labelPt} ({next.dist:0} m)",
                    $"Target locked: {next.labelEn} ({next.dist:0} m)"));
            }
            else if (next.kind == 1)
            {
                _lockedSpaceMonsterIndex = next.index;
                SpaceMonsterEntity sm = (next.index >= 0 && next.index < _spaceMonsters.Count) ? _spaceMonsters[next.index] : null;
                SetManualPinnedTarget(SpaceMissileTargetKind.SpaceMonster, next.index, BuildSpaceMonsterAimId(next.index, sm));
                UpdateUnifiedTargetLockAndMissionMarkers(playerPos, 0f);
                OnToastMessage?.Invoke(TLocal(
                    $"Alvo travado: {next.labelPt} ({next.dist:0} m)",
                    $"Target locked: {next.labelEn} ({next.dist:0} m)"));
            }
            else
            {
                _lockedFleetHostileIndex = next.index;
                FleetShipRuntimeMeta meta = (next.index >= 0 && next.index < _fleetShipMetas.Count) ? _fleetShipMetas[next.index] : null;
                SetManualPinnedTarget(SpaceMissileTargetKind.FleetHostile, next.index, BuildFleetAimId(next.index, meta));
                UpdateUnifiedTargetLockAndMissionMarkers(playerPos, 0f);
                OnToastMessage?.Invoke(TLocal(
                    $"Alvo da Armada travado [R]: {next.labelPt} ({next.dist:0} m)",
                    $"Armada target locked [R]: {next.labelEn} ({next.dist:0} m)"));
            }
        }

        public bool TriggerShipSkill(MothershipSkillId skill)
        {
            if (!IsActive || PhysicsWorld == null || _isSpaceShipDead || CombatState.IsHullBreached || IsInsideMockPlanet || IsInsideSecretPlanetSanctuary)
                return false;

            if (skill == MothershipSkillId.QuantumWarp)
            {
                if (PhysicsWorld.Ship.WarpActive)
                {
                    PhysicsWorld.DisengageWarp();
                    TriggerWormholeExitBurst();
                    CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 7, 1.8f);
                    if (!CombatState.IsHullBreached)
                        OnToastMessage?.Invoke(TLocal("Saída do Buraco de Minhoca concluída — controle manual retomado.", "Exited Wormhole — manual control resumed."));
                    return true;
                }
                else
                {
                    if (!CombatState.CanUseSkill(skill, out string warpCdMsg))
                    {
                        if (!string.IsNullOrEmpty(warpCdMsg) && _lowEnergyToastCooldown <= 0f)
                        {
                            _lowEnergyToastCooldown = 1.25f;
                            OnToastMessage?.Invoke(warpCdMsg);
                        }
                        return false;
                    }
                    _wormholeWasBaseReturn = string.Equals(PhysicsWorld.SelectedTargetBodyId, ResolveBasePlanetId(), StringComparison.OrdinalIgnoreCase);
                    PhysicsWorld.TryEngageWarpToTarget(out string warpMsg);
                    if (PhysicsWorld.Ship.WarpActive)
                    {
                        CombatState.TryConsumeSkill(skill, CurrentStats, out _);
                        TriggerWormholeEntryBurst();
                        PlayQuantumWarpStartPhases();
                        if (_shipRoot != null)
                        {
                            Vector3 shipPos = _shipRoot.transform.position;
                            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(
                                "space_QuantumWarp", shipPos, shipPos + _shipRoot.transform.forward * 28f, shipPos.y);
                        }
                    }
                    OnToastMessage?.Invoke(warpMsg);
                    return PhysicsWorld.Ship.WarpActive;
                }
            }

            if (skill == MothershipSkillId.CosmicMine)
            {
                if (_shipRoot == null || _worldRoot == null)
                    return false;
                if (PlayerCapMineCount >= MaxActiveCosmicMines)
                {
                    DetonateAllActiveMinesRemotely();
                    return true;
                }
            }

            SyncMothershipStatsToPhysics(refillVitals: false);
            bool wasOverloadedBefore = SpaceWeaponChargeBank.IsChargeManagedWeapon(skill)
                && CombatState.WeaponCharges.GetChannel(skill) != null
                && CombatState.WeaponCharges.GetChannel(skill).IsOverloaded;

            if (!CombatState.TryConsumeSkill(skill, CurrentStats, out string msg))
            {
                if (!string.IsNullOrEmpty(msg) && _lowEnergyToastCooldown <= 0f)
                {
                    _lowEnergyToastCooldown = wasOverloadedBefore ? 1.15f : 1.45f;
                    OnToastMessage?.Invoke(msg);
                }
                return false;
            }

            bool triggeredOverloadNow = !wasOverloadedBefore
                && SpaceWeaponChargeBank.IsChargeManagedWeapon(skill)
                && CombatState.WeaponCharges.GetChannel(skill) != null
                && CombatState.WeaponCharges.GetChannel(skill).IsOverloaded;

            if (_shipRoot != null)
            {
                Vector3 shipPos = _shipRoot.transform.position;
                PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(
                    "space_" + skill.ToString(), shipPos, shipPos + _shipRoot.transform.forward * 24f, shipPos.y);
            }

            switch (skill)
            {
                case MothershipSkillId.LaserTwin:
                    PlayLaserTwinPhases();
                    break;
                case MothershipSkillId.MissileSalvo:
                    PlayMissileSalvoPhases();
                    if (!triggeredOverloadNow) OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.ForceFieldOvercharge:
                    PlayForceFieldPhases();
                    OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.WarpSurge:
                    PlayWarpSurgePhases();
                    OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.RegenAiPulse:
                    PlayRegenAiPhases();
                    OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.CosmicMine:
                    DeployCosmicMine();
                    if (!triggeredOverloadNow) OnToastMessage?.Invoke(msg);
                    break;
            }

            if (triggeredOverloadNow)
            {
                TriggerWeaponOverloadFeedback(skill, msg);
            }
            return true;
        }

        private int _missileBayCursor;

        private void TriggerWeaponOverloadFeedback(MothershipSkillId skill, string overloadMessage)
        {
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.30f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.28f);
            if (_shipRoot != null)
            {
                Transform st = _shipRoot.transform;
                Vector3 ventPos = st.position + st.forward * 2.6f;
                SpawnStarFlash(ventPos, new Color(1.00f, 0.28f, 0.14f), 4.2f, 0.30f, lightIntensity: 5.5f);
                SpawnSpaceShockwaveRing(ventPos, st.rotation, new Color(1.00f, 0.24f, 0.16f), 0.7f, 6.2f, 0.36f);
                SpawnSparkBurst(ventPos, new Color(1.00f, 0.44f, 0.16f), 20, speed: 16f);
            }
            _lowEnergyToastCooldown = 1.4f;
            if (!string.IsNullOrEmpty(overloadMessage))
                OnToastMessage?.Invoke(overloadMessage);
        }

        // =====================================================================
        // SEQUENCIADOR CINEMATOGRÁFICO DE 8 FASES POR HABILIDADE (VFX 3D + UI)
        // =====================================================================
        private void PlayLaserTwinPhases()
        {
            if (_shipRoot == null) return;
            bool isCrit = ActiveUniqueSkills.ConsumeShieldPierceCrit()
                       || UnityEngine.Random.value < (CurrentStats.CritChance + ActiveUniqueSkills.BonusCritChance);

            if (_dualLaserVfx != null)
            {
                _dualLaserVfx.SetCombatCamera(FlightCamera);
                _dualLaserVfx.SetLockedTarget(ResolveLockedTargetTransformForLaser() ?? TryGetSpaceMonsterLockTransform());
                _dualLaserVfx.FireLaserBurst(sustainOverride: 0.42f, isCrit: isCrit);
                PlaySpaceLaserSoftSfx(isCrit ? 1.18f : 1.38f, 0.14f);
                return;
            }

            // Fallback de emergência caso o rig do feixe não esteja inicializado
            FirePlayerLaser();
        }

        private void PlayMissileSalvoPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            // Cada disparo de [2] consome 20% (5 mísseis seguidos!) alternando entre as 3 baias (proa/boreste/bombordo)
            SpawnSpaceShockwaveRing(st.position + st.forward * 2.4f, st.rotation, new Color(1.00f, 0.80f, 0.24f), 0.7f, 4.4f, 0.22f);
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                SpawnSpaceShockwaveRing(_lockedEnemy.Root.position, Quaternion.identity, new Color(1.00f, 0.74f, 0.20f), 5.4f, 1.6f, 0.28f);
            }
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.10f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.12f);

            int bay = _missileBayCursor % 3;
            _missileBayCursor++;
            FireSinglePlayerMissile(bay);
        }

        private void PlayForceFieldPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            NotifyShieldImpactPulse(0.55f, heavyImpact: true);
            _cameraShakeTimer = 0.14f;
            _cameraShakePower = 0.16f;

            // Fase 1: Pulso do Núcleo Defletor
            SpawnStarFlash(st.position, new Color(0.28f, 0.92f, 1.00f), 5.2f, 0.26f, lightIntensity: 5.5f);

            // Fase 2: Onda de Expansão 360°
            SchedulePhaseFx(0.05f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position, Quaternion.Euler(90f, 0f, 0f),
                    new Color(0.22f, 0.90f, 1.00f), 1.4f, 12.5f, 0.45f);
            });

            // Fase 3: Anel de calibração sagrado Metatron (ciano + ouro sagrado)
            SchedulePhaseFx(0.16f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position, _shipRoot.transform.rotation,
                    new Color(1.00f, 0.84f, 0.34f), 2.2f, 11.8f, 0.44f);
                PushDamagePopup(_shipRoot.transform.position + Vector3.up * 2.2f,
                    TLocal("ESCUDO AEGIS +45% · -50% DANO", "AEGIS SHIELD +45% · -50% DMG"),
                    new Color(0.32f, 0.94f, 1.00f), isCrit: false, isBig: true);
            });
        }

        private void PlayWarpSurgePhases()
        {
            PhysicsWorld.Ship.BoostEnergy = 1.0f;
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            Vector3 fwd = st.forward;
            PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(fwd.x, fwd.y, fwd.z) * 44f;
            _cameraShakeTimer = 0.22f;
            _cameraShakePower = 0.26f;

            // Fase 1: Injeção de Plasma nos 4 Bocais Traseiros Reais
            Transform pivot = _shipVisualPivot != null ? _shipVisualPivot : st;
            SpawnStarFlash(pivot.TransformPoint(CenterMainNozzleOffset), new Color(1.00f, 0.82f, 0.30f), 4.2f, 0.24f, lightIntensity: 6.5f);
            SpawnStarFlash(pivot.TransformPoint(PortRearNozzleOffset), new Color(0.35f, 0.94f, 1.00f), 2.8f, 0.20f, 0f);
            SpawnStarFlash(pivot.TransformPoint(StarboardRearNozzleOffset), new Color(0.35f, 0.94f, 1.00f), 2.8f, 0.20f, 0f);

            // Fase 2: Anel Sônico Primário atrás da nave
            SchedulePhaseFx(0.04f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position - _shipRoot.transform.forward * 3.8f,
                    _shipRoot.transform.rotation, new Color(1.00f, 0.78f, 0.24f), 1.5f, 14.5f, 0.48f);
            });

            // Fase 4: Anel Sônico Secundário
            SchedulePhaseFx(0.18f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position - _shipRoot.transform.forward * 3.2f,
                    _shipRoot.transform.rotation, new Color(0.24f, 0.94f, 1.00f), 1.2f, 11.2f, 0.42f);
            });
        }

        private void PlayRegenAiPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            // Fase 1: Despertar da Flor da Vida Esmeralda & Ouro
            SpawnStarFlash(st.position, new Color(0.24f, 1.00f, 0.68f), 4.8f, 0.28f, lightIntensity: 5.0f);

            // Fase 2: Onda de Varredura Bio-Harmônica da Semente da Vida
            SchedulePhaseFx(0.06f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position, Quaternion.Euler(90f, 0f, 0f),
                    new Color(0.22f, 1.00f, 0.68f), 1.4f, 12.6f, 0.52f);
            });

            // Fase 4: Anel Dourado da Lótus + Popup de reconstrução de Casco + Energia
            SchedulePhaseFx(0.20f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position + Vector3.up * 0.6f, Quaternion.Euler(90f, 0f, 0f),
                    new Color(1.00f, 0.88f, 0.40f), 1.8f, 10.6f, 0.48f);
                float hullGain = CurrentStats.MaxHullHp * 0.22f + CurrentStats.HullRegenPerSec * 4.0f;
                float enGain = 22f + CurrentStats.EnergyRegenPerSec * 1.2f;
                PushDamagePopup(_shipRoot.transform.position + Vector3.up * 2.5f,
                    $"+{hullGain:0} HP · +{enGain:0} EN",
                    new Color(0.28f, 1.00f, 0.70f), isCrit: false, isBig: true);
            });
        }

        private void PlayQuantumWarpStartPhases()
        {
            CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 0, 4.5f);
            if (_shipRoot == null) return;
            _cameraShakeTimer = 0.28f;
            _cameraShakePower = 0.28f;

            // Fase 2: Abertura sutil da Fenda Quântica diante da proa (sem cegar a tela)
            SchedulePhaseFx(0.10f, () =>
            {
                if (_shipRoot == null) return;
                Transform t = _shipRoot.transform;
                SpawnSpaceShockwaveRing(t.position + t.forward * 9.5f, t.rotation,
                    new Color(0.76f, 0.36f, 1.00f), 0.9f, 3.8f, 0.42f, maxAlpha: 0.22f);
                SpawnStarFlash(t.position + t.forward * 9.5f, new Color(1.00f, 0.84f, 0.36f), 2.8f, 0.22f, lightIntensity: 1.8f, maxAlpha: 0.22f);
            });

            // Fase 4: Salto & Onda de Distorção Dupla compacta
            SchedulePhaseFx(0.26f, () =>
            {
                if (_shipRoot == null) return;
                Transform t = _shipRoot.transform;
                SpawnSpaceShockwaveRing(t.position - t.forward * 3.0f, t.rotation,
                    new Color(0.22f, 0.94f, 1.00f), 0.8f, 3.6f, 0.36f, maxAlpha: 0.22f);
                SpawnSpaceShockwaveRing(t.position, t.rotation,
                    new Color(1.00f, 0.76f, 0.24f), 0.6f, 3.2f, 0.32f, maxAlpha: 0.20f);
            });
        }

        private Texture2D LoadEnemyShipPbrTexture(string texturePrefix, string[] suffixes, out bool fromEnemiesFolder)
        {
            fromEnemiesFolder = false;
            if (string.IsNullOrEmpty(texturePrefix) || suffixes == null) return null;

            for (int i = 0; i < suffixes.Length; i++)
            {
                string cacheKey = texturePrefix + suffixes[i];
                if (_enemyShipPbrTexCache.TryGetValue(cacheKey, out var cached))
                {
                    if (cached.Texture != null)
                    {
                        fromEnemiesFolder = cached.FromEnemiesFolder;
                        return cached.Texture;
                    }
                    continue;
                }

                Texture2D loaded = Resources.Load<Texture2D>($"Textures/Ships/{cacheKey}");
                bool loadedFromEnemies = false;
                if (loaded == null)
                {
                    loaded = Resources.Load<Texture2D>($"Textures/Ships/Enemies/{cacheKey}");
                    loadedFromEnemies = loaded != null;
                }
                if (loaded != null && loadedFromEnemies)
                    loaded.wrapMode = TextureWrapMode.Repeat;

                _enemyShipPbrTexCache[cacheKey] = new CachedEnemyPbrTexture(loaded, loadedFromEnemies);
                if (loaded != null)
                {
                    fromEnemiesFolder = loadedFromEnemies;
                    return loaded;
                }
            }

            return null;
        }

        private void ClearEnemyShipPbrCaches()
        {
            foreach (var kv in _enemyShipPbrMatCache)
            {
                if (kv.Value != null)
                    SafeDestroy(kv.Value);
            }
            _enemyShipPbrMatCache.Clear();
            _enemyShipPbrTexCache.Clear();
        }

        private bool ApplyShipPbrTextures(GameObject model, string texturePrefix)
        {
            if (model == null || string.IsNullOrEmpty(texturePrefix)) return false;

            Material mat;
            if (!_enemyShipPbrMatCache.TryGetValue(texturePrefix, out mat) || mat == null)
            {
                bool albedoFromEnemies;
                bool normalFromEnemies;
                bool emissiveFromEnemies;
                bool metallicFromEnemies;
                Texture2D albedo = LoadEnemyShipPbrTexture(texturePrefix, EnemyShipAlbedoSuffixes, out albedoFromEnemies);
                Texture2D normal = LoadEnemyShipPbrTexture(texturePrefix, EnemyShipNormalSuffixes, out normalFromEnemies);
                Texture2D emissive = LoadEnemyShipPbrTexture(texturePrefix, EnemyShipEmissiveSuffixes, out emissiveFromEnemies);
                Texture2D metallic = LoadEnemyShipPbrTexture(texturePrefix, EnemyShipMetallicSuffixes, out metallicFromEnemies);

                if (albedo == null && normal == null && emissive == null && metallic == null)
                    return false;

                var litShader = _litTemplate?.shader ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (litShader == null) return false;

                bool fromEnemiesFolder = albedoFromEnemies || normalFromEnemies || emissiveFromEnemies || metallicFromEnemies;
                mat = new Material(litShader) { name = $"Mat_Ship_{texturePrefix}" };
                if (albedo != null)
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTexture("_MainTex", albedo);
                    mat.SetColor("_BaseColor", fromEnemiesFolder ? Color.white : new Color(0.90f, 0.92f, 0.95f, 1f));
                }
                else
                {
                    mat.SetColor("_BaseColor", new Color(0.76f, 0.82f, 0.90f, 1f));
                }
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", 0.82f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (metallic != null)
                {
                    mat.SetTexture("_MetallicGlossMap", metallic);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (mat.HasProperty("_SmoothnessTextureChannel"))
                        mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.SetFloat("_Metallic", 0.90f);
                    mat.SetFloat("_Smoothness", 0.64f);
                }
                else
                {
                    mat.SetFloat("_Metallic", 0.32f);
                    mat.SetFloat("_Smoothness", 0.56f);
                }
                if (emissive != null)
                {
                    mat.SetTexture("_EmissionMap", emissive);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.white * 0.65f);
                }

                _enemyShipPbrMatCache[texturePrefix] = mat;
            }

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].sharedMaterial = mat;
            }
            return renderers.Length > 0;
        }

        // Estado do interior mock de planeta (para planetas ainda sem mapa construído)
        public bool IsInsideMockPlanet { get; private set; }
        public bool IsInsideFrontierPlanetSurface { get; private set; }
        public string ActiveMockPlanetId { get; private set; }
        public string ActiveMockPlanetName { get; private set; }
        public event Action<bool> OnFrontierSurfaceStateChanged;

        private FrontierPlanetSurfaceRuntimeController _activeFrontierSurface;
        private GameObject _mockPlanetRoot;
        private GameObject _dropletColonizerObj;
        private readonly List<Material> _mockPlanetRuntimeMaterials = new List<Material>();
        private float _dropletColonizeAnimTime = -1f;
        private bool _mockColonizedThisVisit;
        private UIDocument _mockOverlayDoc;
        private VisualElement _mockOverlayRoot;
        private Label _mockComingSoonBadge;
        private Label _mockTitleLabel;
        private Label _mockSubtitleLabel;
        private Button _mockColonizeBtn;
        private Button _mockReturnBtn;

        private static readonly Vector3 MockPlanetOriginOffset = new Vector3(0f, 3400f, 0f);

        private void BuildEnemyPlanetGuards()
        {
            for (int i = 0; i < _enemyGuards.Count; i++)
                DestroyGuardThrusters(_enemyGuards[i]);
            _enemyGuards.Clear();
            _clearedPlanetOrbits.Clear();
            // Reidrata órbitas já limpas ou planetas já conquistados do save para NUNCA retravar Terra Nova ao recarregar!
            if (_session?.PlanetConquest?.Records != null)
            {
                for (int r = 0; r < _session.PlanetConquest.Records.Count; r++)
                {
                    var rec = _session.PlanetConquest.Records[r];
                    if (rec != null && !string.IsNullOrEmpty(rec.PlanetId) && (rec.OrbitCleared || rec.IsConquered))
                        _clearedPlanetOrbits.Add(rec.PlanetId);
                }
            }
            _lockedEnemy = null;
            ClearActiveLasers();
            ClearTransientSpaceVfx();
            ClearCosmicMinesAndExplosions();

            if (PhysicsWorld == null || _worldRoot == null) return;

            var guardsContainer = new GameObject("EnemyPlanetGuards");
            guardsContainer.transform.SetParent(_worldRoot, false);
            _enemyGuardsContainer = guardsContainer.transform;

            _enemyPatrolRng = new System.Random(90421);
            int planetIndex = 0;

            foreach (var body in PhysicsWorld.Bodies)
            {
                if (body == null || body.IsStar) continue;
                if (!_planetRoots.TryGetValue(body.BodyId, out var planetTf) || planetTf == null) continue;
                planetIndex++;
                // t731u: anel de patrulha limitado à metade do vão até o vizinho mais próximo (nunca cruza a órbita do vizinho)
                float nnGap = PlanetOrbitZoneRules.NearestSurfaceGap(PhysicsWorld.Bodies, body);

                bool isConquered = _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false;
                bool isStarterBase = string.Equals(body.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

                // Todos os 26 planetas (INCLUINDO Terra Nova!) possuem esquadrões hostis ativos;
                // planetas já conquistados mantêm 2 invasores orbitais no perímetro externo para manter o espaço vivo!
                // t731u: composição usa o raio ORIGINAL (pré-84x); antes todo planeta virava 4 naves + capitânia.
                int guardCount = PlanetOrbitZoneRules.GuardCountFor(body.SurfaceRadius, planetIndex, isConquered);
                bool spawnBossFlagship = PlanetOrbitZoneRules.SpawnsFlagship(body.SurfaceRadius, planetIndex, isConquered, isStarterBase);

                for (int i = 0; i < guardCount; i++)
                {
                    bool isBoss = spawnBossFlagship && i == 0;
                    int variant = isBoss ? 1 : (i + Math.Abs(body.BodyId.GetHashCode())) % EnemyShipResources.Length;

                    // t731u: órbita do esquadrão por ALTITUDE (superfície + 420..555 m), sempre dentro da zona orbital do planeta
                    float orbitRadius = PlanetOrbitZoneRules.GuardOrbitRadius(body.SurfaceRadius, i, isConquered, nnGap);
                    float orbitAngle = (float)(_enemyPatrolRng.NextDouble() * Math.PI * 2.0);
                    float orbitSpeed = (0.28f + (float)_enemyPatrolRng.NextDouble() * 0.22f) * (i % 2 == 0 ? 1f : -1f);
                    // t689u: planetas 100x maiores -> mantém a velocidade tangencial de patrulha (~7-13 m/s) em órbitas largas
                    orbitSpeed *= Mathf.Min(1f, 70f / Mathf.Max(1f, orbitRadius));
                    float elevation = PlanetOrbitZoneRules.GuardElevation((float)_enemyPatrolRng.NextDouble());

                    Vector3 initialPos = planetTf.position + new Vector3(
                        Mathf.Cos(orbitAngle) * orbitRadius,
                        elevation,
                        Mathf.Sin(orbitAngle) * orbitRadius);

                    SpawnEnemyGuardInstance(
                        planetId: body.BodyId,
                        planetDisplayName: body.Name,
                        variant: variant,
                        isBoss: isBoss,
                        isSectorRoamer: false,
                        initialWorldPos: initialPos,
                        orbitRadius: orbitRadius,
                        orbitAngle: orbitAngle,
                        orbitSpeed: orbitSpeed,
                        elevation: elevation,
                        roamAnchorOffset: Vector3.zero,
                        slotIndex: i);
                }
            }

            // 12 Naves Corsárias (4 esquadrões de 3 com 1 Capitânia Dreadnought). t734u: cada esquadrão pertence a UM planeta
            // e patrulha a órbita externa dele (não seguem mais o jogador pelo mapa nem atacam todos juntos).
            BuildDeepSpacePiratePatrolSquadrons();
        }

        private void BuildDeepSpacePiratePatrolSquadrons()
        {
            if (_enemyGuardsContainer == null || PhysicsWorld == null) return;
            if (_enemyPatrolRng == null) _enemyPatrolRng = new System.Random(90421);

            var homes = PickCorsairHomePlanets(4);
            const int roamerCount = 12;
            for (int i = 0; i < roamerCount; i++)
            {
                int squadIdx = i / 3;
                if (squadIdx >= homes.Count) break;
                var home = homes[squadIdx];
                if (!_planetRoots.TryGetValue(home.BodyId, out var homeTf) || homeTf == null) continue;

                bool isBoss = (i == 9); // 1 Capitânia Corsária
                int variant = isBoss ? 1 : (i % EnemyShipResources.Length);
                int slot = i % 3;
                float orbitRadius = PlanetOrbitZoneRules.CorsairOrbitRadius(home.SurfaceRadius, slot, PlanetOrbitZoneRules.NearestSurfaceGap(PhysicsWorld.Bodies, home));
                // Formação solta: mesmo sentido/velocidade angular do esquadrão, separados por ~12°
                float orbitAngle = squadIdx * 1.31f + slot * 0.21f;
                float orbitSpeed = 0.38f * Mathf.Min(1f, 70f / Mathf.Max(1f, orbitRadius)) * (squadIdx % 2 == 0 ? 1f : -1f);
                float elev = (slot - 1) * 30f;

                Vector3 initialPos = homeTf.position + new Vector3(
                    Mathf.Cos(orbitAngle) * orbitRadius,
                    elev,
                    Mathf.Sin(orbitAngle) * orbitRadius);

                SpawnEnemyGuardInstance(
                    planetId: home.BodyId,
                    planetDisplayName: home.Name,
                    variant: variant,
                    isBoss: isBoss,
                    isSectorRoamer: true,
                    initialWorldPos: initialPos,
                    orbitRadius: orbitRadius,
                    orbitAngle: orbitAngle,
                    orbitSpeed: orbitSpeed,
                    elevation: elev,
                    roamAnchorOffset: Vector3.zero,
                    slotIndex: i);
            }
        }

        /// <summary>
        /// t734u: planetas-base dos esquadrões corsários, espalhados por distância a Terra Nova (quartis),
        /// nunca no planeta inicial; determinístico para o mesmo layout.
        /// </summary>
        private List<CelestialBodyPhysicsState> PickCorsairHomePlanets(int count)
        {
            var result = new List<CelestialBodyPhysicsState>(count);
            if (PhysicsWorld == null || count <= 0) return result;
            var terra = PhysicsWorld.GetBody(TerraNovaOrbitalEntryRules.TerraNovaPlanetId);
            CosmicVec3 refPos = terra != null ? terra.Position : CosmicVec3.Zero;
            var candidates = new List<CelestialBodyPhysicsState>();
            foreach (var b in PhysicsWorld.Bodies)
            {
                if (b == null || b.IsStar) continue;
                if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(b.BodyId)) continue;
                if (string.Equals(b.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase)) continue;
                if (!_planetRoots.ContainsKey(b.BodyId)) continue;
                if (PlanetOrbitZoneRules.NearestSurfaceGap(PhysicsWorld.Bodies, b) < PlanetOrbitZoneRules.CorsairHomeMinSurfaceGap) continue;
                candidates.Add(b);
            }
            if (candidates.Count == 0) return result;
            candidates.Sort((x, y) => CosmicVec3.Distance(x.Position, refPos).CompareTo(CosmicVec3.Distance(y.Position, refPos)));
            for (int k = 0; k < count; k++)
            {
                int idx = Mathf.Clamp(((k + 1) * candidates.Count) / (count + 1), 0, candidates.Count - 1);
                if (!result.Contains(candidates[idx])) result.Add(candidates[idx]);
            }
            return result;
        }

        private void SpawnEnemyGuardInstance(
            string planetId,
            string planetDisplayName,
            int variant,
            bool isBoss,
            bool isSectorRoamer,
            Vector3 initialWorldPos,
            float orbitRadius,
            float orbitAngle,
            float orbitSpeed,
            float elevation,
            Vector3 roamAnchorOffset,
            int slotIndex)
        {
            variant = Mathf.Clamp(variant, 0, EnemyShipResources.Length - 1);
            string resPath = EnemyShipResources[variant];
            string texPrefix = EnemyShipTexturePrefixes[variant];

            var shipRoot = new GameObject(isSectorRoamer
                ? $"EnemyDeepSpacePirate_{slotIndex}"
                : $"EnemyGuard_{planetId}_{slotIndex}");
            shipRoot.transform.SetParent(_enemyGuardsContainer, false);

            // Escala visual reforçada para excelente leitura de silhueta no mapa cósmico gigante 16×
            float visualScale = isBoss ? 5.15f : (variant == 1 ? 3.45f : 2.65f);
            var prefab = Resources.Load<GameObject>(resPath);
            string resolvedShipKey = resPath;
            GameObject model;
            if (prefab != null)
            {
                model = Instantiate(prefab, shipRoot.transform);
                NormalizeImportedShipOrientation(model);
                FitAndCenterVisualModel(model, visualScale);
                foreach (var col in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                ApplyShipPbrTextures(model, texPrefix);
            }
            else
            {
                string fallbackShipPath = isBoss
                    ? "Models/Ships/Enemies/enemy_leviathan_dreadnought"
                    : (variant == 1 ? "Models/Ships/Enemies/enemy_archon_cruiser" : "Models/Ships/Enemies/enemy_void_interceptor");
                string fallbackTexPrefix = isBoss
                    ? "enemy_leviathan_dreadnought"
                    : (variant == 1 ? "enemy_archon_cruiser" : "enemy_void_interceptor");
                resolvedShipKey = fallbackShipPath;
                model = InstantiateSpacePropOrSmoothFallback(
                    fallbackShipPath,
                    $"EnemyGuardFallback_{variant}",
                    shipRoot.transform,
                    fitTargetRadius: visualScale,
                    secondaryResourcePath: "Models/SpaceProps/space_orbital_turret");
                if (!ApplyShipPbrTextures(model, fallbackTexPrefix))
                {
                    var mrList = model.GetComponentsInChildren<Renderer>(true);
                    if (mrList.Length > 0 && _litTemplate != null)
                    {
                        var mat = new Material(_litTemplate);
                        mat.SetColor("_BaseColor", isBoss ? new Color(0.95f, 0.24f, 0.55f) : new Color(0.86f, 0.22f, 0.24f));
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.95f, 0.18f, 0.14f) * 0.75f);
                        for (int ri = 0; ri < mrList.Length; ri++)
                            mrList[ri].sharedMaterial = mat;
                    }
                }
            }

            // Turbinas volumetricas exatas calibradas pelo ShipNozzleProfileCatalog + rastro luminoso alinhado ao bocal principal
            var propulsionProfile = ShipNozzleProfileCatalog.Get(resolvedShipKey);
            var palette = propulsionProfile.Palette ?? ShipNozzleProfileCatalog.ResolvePalette(resolvedShipKey);
            Color enemyJet = GuardRgbToColor(palette.LightColor);
            Color enemyCore = GuardRgbToColor(palette.CoreHdr);
            Color enemyOuter = GuardRgbToColor(palette.OuterHdr);
            Color enemyWake = GuardRgbToColor(palette.WakeHdr);
            Color enemyMach = GuardRgbToColor(palette.MachHdr);
            Color enemyOver = GuardNormalizePeakColor(enemyMach);

            var nozzles = propulsionProfile.Nozzles;
            ShipThrusterVfxRig primaryThruster = null;
            List<ShipThrusterVfxRig> extraThrusters = nozzles.Count > 1
                ? new List<ShipThrusterVfxRig>(nozzles.Count - 1)
                : null;
            Vector3 primaryTrailOffset = new Vector3(0f, 0f, -visualScale * 0.85f);
            float primaryNozzleScale = isBoss ? 1.0f : 0.55f;

            for (int ni = 0; ni < nozzles.Count; ni++)
            {
                var spec = nozzles[ni];
                Vector3 lipOffset = new Vector3(spec.NormalizedLipPos.X, spec.NormalizedLipPos.Y, spec.NormalizedLipPos.Z) * visualScale;
                Vector3 exhaustDir = new Vector3(spec.LocalExhaustDir.X, spec.LocalExhaustDir.Y, spec.LocalExhaustDir.Z);
                if (exhaustDir.sqrMagnitude < 0.0001f) exhaustDir = Vector3.back;
                exhaustDir.Normalize();
                float nozzleScale = Mathf.Clamp((spec.InnerLipRadiusFrac * visualScale) / 0.30f, 0.25f, 3.60f);
                if (spec.IsSecondaryVernier)
                    nozzleScale = Mathf.Max(0.25f, nozzleScale * 0.96f);

                var rig = ShipThrusterVfxRig.AttachToWithPalette(
                    shipRoot.transform,
                    enemyJet,
                    enemyCore,
                    enemyOuter,
                    enemyWake,
                    enemyMach,
                    enemyOver,
                    localNozzleOffset: lipOffset,
                    localExhaustDirection: exhaustDir,
                    scale: nozzleScale,
                    enableGroundWash: false);

                if (ni == 0)
                {
                    primaryThruster = rig;
                    primaryTrailOffset = lipOffset + exhaustDir * (nozzleScale * 0.22f);
                    primaryNozzleScale = nozzleScale;
                }
                else
                {
                    extraThrusters.Add(rig);
                }
            }

            var trailGo = new GameObject("EnemyEngineTrail");
            trailGo.transform.SetParent(shipRoot.transform, false);
            trailGo.transform.localPosition = primaryTrailOffset;
            var tr = trailGo.AddComponent<TrailRenderer>();
            tr.time = isBoss ? 1.15f : 0.78f;
            tr.startWidth = Mathf.Clamp(primaryNozzleScale * (isBoss ? 1.05f : 0.92f), 0.24f, isBoss ? 1.25f : 0.72f);
            tr.endWidth = 0.04f;
            tr.minVertexDistance = 0.6f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var trailMat = _additiveTrailMat ?? _lineMat;
            if (trailMat != null) tr.sharedMaterial = trailMat;
            tr.startColor = new Color(enemyJet.r, enemyJet.g, enemyJet.b, 0.85f);
            tr.endColor = new Color(enemyOver.r, enemyOver.g, enemyOver.b, 0f);

            shipRoot.transform.position = initialWorldPos;

            string namePt = isBoss
                ? (isSectorRoamer ? "Dreadnought Corsário" : $"Dreadnought de {planetDisplayName}")
                : (variant == 1 ? "Cruzador Orbital" : (variant == 2 ? "Sniper Estelar" : "Caça Interceptador"));
            string nameEn = isBoss
                ? (isSectorRoamer ? "Corsair Dreadnought" : $"{planetDisplayName} Dreadnought")
                : (variant == 1 ? "Orbital Cruiser" : (variant == 2 ? "Star Sniper" : "Interceptor Fighter"));
            string rolePt = isBoss ? "CAPITÂNIA" : (variant == 1 ? "PESADA" : (variant == 2 ? "SNIPER" : "CAÇA"));
            string roleEn = isBoss ? "FLAGSHIP" : (variant == 1 ? "HEAVY" : (variant == 2 ? "SNIPER" : "FIGHTER"));

            // Base -25% (SpaceEnemyScalingRules) com escalonamento progressivo pelo nível espacial do planeta/corsário
            float baseMaxHp = isBoss ? 730f : (variant == 1 ? 325f : 190f);
            float baseMaxShield = isBoss ? 375f : (variant == 1 ? 128f : 0f);
            int spaceEnemyLv = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                planetId,
                _session?.Galaxy,
                ResolveMainHeroLevel(),
                isBoss,
                isSectorRoamer);
            float durabilityMult = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(spaceEnemyLv);
            float damageMult = Mathf.Clamp(durabilityMult, 0.75f, 2.60f);
            float maxHp = Mathf.Max(1f, Mathf.Round(baseMaxHp * durabilityMult));
            float maxShield = baseMaxShield > 0f ? Mathf.Max(0f, Mathf.Round(baseMaxShield * durabilityMult)) : 0f;

            _enemyGuards.Add(new EnemyGuardShip
            {
                PlanetId = planetId,
                ShipRole = texPrefix,
                DisplayNamePt = namePt,
                DisplayNameEn = nameEn,
                RoleTagPt = rolePt,
                RoleTagEn = roleEn,
                IsBoss = isBoss,
                IsSectorRoamer = isSectorRoamer,
                Root = shipRoot.transform,
                ThrusterRig = primaryThruster,
                ExtraThrusters = extraThrusters,
                Trail = tr,
                LastPos = shipRoot.transform.position,
                RoamAnchorOffset = roamAnchorOffset,
                OrbitRadius = orbitRadius,
                OrbitAngle = orbitAngle,
                OrbitSpeed = orbitSpeed,
                OrbitElevation = elevation,
                Hp = maxHp,
                MaxHp = maxHp,
                Shield = maxShield,
                MaxShield = maxShield,
                FireCooldown = 1.2f + (float)_enemyPatrolRng.NextDouble() * 1.2f,
                RespawnTimer = 0f,
                IsAlive = true,
                AiState = SpaceFlightAiManeuverState.ApproachStraight,
                AiStateTimer = 3.0f + (float)_enemyPatrolRng.NextDouble() * 2.0f,
                AiTurnSign = (slotIndex % 2 == 0) ? 1f : -1f,
                DamageMult = damageMult
            });
        }

        private static Color GuardRgbToColor(ShipRgb rgb)
        {
            return new Color(rgb.R, rgb.G, rgb.B, 1f);
        }

        private static Color GuardNormalizePeakColor(Color col)
        {
            float peak = Mathf.Max(col.r, Mathf.Max(col.g, col.b));
            if (peak > 1f)
                return new Color(col.r / peak, col.g / peak, col.b / peak, 1f);
            return new Color(col.r, col.g, col.b, 1f);
        }

        private static void ApplyGuardThrusters(EnemyGuardShip guard, float throttle, float timeNow, float boostBlend)
        {
            if (guard == null || guard.Root == null) return;
            Vector3 worldPos = guard.Root.position;
            guard.ThrusterRig?.ApplyState(throttle, 0f, worldPos, timeNow, boostBlend);
            if (guard.ExtraThrusters == null) return;
            for (int i = 0; i < guard.ExtraThrusters.Count; i++)
            {
                var extra = guard.ExtraThrusters[i];
                if (extra != null)
                    extra.ApplyState(throttle, 0f, worldPos, timeNow, boostBlend);
            }
        }

        private static void DestroyGuardThrusters(EnemyGuardShip guard)
        {
            if (guard == null) return;
            if (guard.ThrusterRig != null)
            {
                SafeDestroy(guard.ThrusterRig.gameObject);
                guard.ThrusterRig = null;
            }
            if (guard.ExtraThrusters != null)
            {
                for (int i = 0; i < guard.ExtraThrusters.Count; i++)
                {
                    var extra = guard.ExtraThrusters[i];
                    if (extra != null)
                        SafeDestroy(extra.gameObject);
                }
                guard.ExtraThrusters.Clear();
                guard.ExtraThrusters = null;
            }
        }

        /// <summary>
        /// t734u: ao (re)entrar no voo, os corsários renascem na órbita do SEU planeta (não mais em arco à frente da nave).
        /// </summary>
        private void RelocateSectorRoamersAroundShip(bool reviveDead = false)
        {
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsSectorRoamer || g.Root == null) continue;
                if (!g.IsAlive && !reviveDead) continue;
                if (!_planetRoots.TryGetValue(g.PlanetId, out var homeTf) || homeTf == null) continue;

                Vector3 targetPos = homeTf.position + new Vector3(
                    Mathf.Cos(g.OrbitAngle) * g.OrbitRadius,
                    g.OrbitElevation,
                    Mathf.Sin(g.OrbitAngle) * g.OrbitRadius);

                g.IsAlive = true;
                g.IsChasing = false;
                g.Hp = g.MaxHp;
                g.Shield = g.MaxShield;
                g.RespawnTimer = 0f;
                g.Root.position = targetPos;
                g.LastPos = targetPos;
                g.Root.gameObject.SetActive(true);
                g.Trail?.Clear();
            }
        }

        /// <summary>
        /// t689u: ao dobrar (qualquer origem: [TAB], buraco negro, skill), todas as naves inimigas soltam o alvo
        /// e voltam a patrulha; o cooldown impede readquirir o jogador logo ao chegar no destino.
        /// </summary>
        private void UpdateEnemyWarpAggro(float dt)
        {
            bool warping = PhysicsWorld != null && PhysicsWorld.Ship.WarpActive;
            _enemyReacquireCooldown = EnemyWarpAggroRules.TickCooldown(_enemyReacquireCooldown, warping, dt);
            if (warping && !_enemyAiWasWarping)
            {
                for (int i = 0; i < _enemyGuards.Count; i++)
                    _enemyGuards[i].FireCooldown = Mathf.Max(_enemyGuards[i].FireCooldown, 1.0f);
            }
            if (warping)
            {
                for (int i = 0; i < _enemyGuards.Count; i++)
                    _enemyGuards[i].IsChasing = false;
            }
            _enemyAiWasWarping = warping;
        }

        // =====================================================================
        // ZONAS ORBITAIS (t731u/t734u): altitude do jogador sobre cada planeta, recalculada 1x por frame (sem GC)
        // =====================================================================
        private readonly Dictionary<string, float> _playerAltitudeByPlanet = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _planetSurfaceRadiusById = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Vector3> _planetVelocityById = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        private string _closestPlanetBySurfaceId = "";
        private float _closestPlanetAltitude = float.MaxValue;
        private float _secondClosestPlanetAltitude = float.MaxValue;

        private void RefreshPlayerPlanetAltitudes(Vector3 playerPos)
        {
            _closestPlanetBySurfaceId = "";
            _closestPlanetAltitude = float.MaxValue;
            _secondClosestPlanetAltitude = float.MaxValue;
            if (PhysicsWorld == null) return;
            var bodies = PhysicsWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                if (b == null || b.IsStar) continue;
                if (!_planetRoots.TryGetValue(b.BodyId, out var tf) || tf == null) continue;
                _planetSurfaceRadiusById[b.BodyId] = b.SurfaceRadius;
                _planetVelocityById[b.BodyId] = ToV3(b.Velocity);
                float alt = PlanetOrbitZoneRules.Altitude(Vector3.Distance(playerPos, tf.position), b.SurfaceRadius);
                _playerAltitudeByPlanet[b.BodyId] = alt;
                if (alt < _closestPlanetAltitude)
                {
                    _secondClosestPlanetAltitude = _closestPlanetAltitude;
                    _closestPlanetAltitude = alt;
                    _closestPlanetBySurfaceId = b.BodyId;
                }
                else if (alt < _secondClosestPlanetAltitude)
                {
                    _secondClosestPlanetAltitude = alt;
                }
            }

            var hubs = PhysicsWorld.OrbitalHubs;
            if (hubs != null)
            {
                for (int i = 0; i < hubs.Count; i++)
                {
                    var hub = hubs[i];
                    if (hub == null || hub.IsStar || string.IsNullOrEmpty(hub.BodyId)) continue;
                    if (!_planetRoots.TryGetValue(hub.BodyId, out var hubTf) || hubTf == null) continue;
                    _planetSurfaceRadiusById[hub.BodyId] = hub.SurfaceRadius;
                    _planetVelocityById[hub.BodyId] = ToV3(hub.Velocity);
                }
            }
        }

        /// <summary>Altitude do jogador sobre o planeta MAIS PRÓXIMO que não seja <paramref name="planetId"/>.</summary>
        private float NearestOtherPlanetAltitude(string planetId)
        {
            return string.Equals(planetId, _closestPlanetBySurfaceId, StringComparison.OrdinalIgnoreCase)
                ? _secondClosestPlanetAltitude
                : _closestPlanetAltitude;
        }

        /// <summary>Planeta cuja zona orbital contém o jogador agora (menor altitude, até superfície + 900 m) ou "" no espaço aberto.</summary>
        public string CurrentOrbitZonePlanetId =>
            _closestPlanetAltitude <= PlanetOrbitZoneRules.ZoneAltitude ? _closestPlanetBySurfaceId : "";

        private void TickEnemyPlanetGuardsAndCombat(float dt, bool readLiveInput)
        {
            if (_shipRoot == null || PhysicsWorld == null) return;

            bool invuln = InvulnerabilityGuard.IsInvulnerable;
            if (!invuln && _spawnGraceTimer > 0f) _spawnGraceTimer = Mathf.Max(0f, _spawnGraceTimer - dt);
            // Mantém transições de dobra (_enemyAiWasWarping) e cooldown pós-dobra (4s) atualizados mesmo em invulnerabilidade,
            // sem decair o cooldown nem disparar aggro/dano enquanto invuln estiver ativo.
            UpdateEnemyWarpAggro(invuln ? 0f : dt);
            if (_shieldAlertCooldown > 0f) _shieldAlertCooldown -= dt;
            if (_lowEnergyToastCooldown > 0f) _lowEnergyToastCooldown -= dt;
            if (HitMarkerTimer > 0f)
            {
                HitMarkerTimer = Mathf.Max(0f, HitMarkerTimer - dt);
                if (HitMarkerTimer <= 0f) HitMarkerKind = SpaceHitMarkerKind.None;
            }

            TickScheduledPhaseFx(dt);
            TickTransientSpaceVfx(dt);
            TickDamagePopups(dt);

            // Anéis periódicos de hiperespaço durante Fase 5/6 da Dobra Quântica
            if (PhysicsWorld.Ship.WarpActive)
            {
                _warpRingAccum += dt;
                if (_warpRingAccum >= 0.38f)
                {
                    _warpRingAccum = 0f;
                    Transform st = _shipRoot.transform;
                    SpawnSpaceShockwaveRing(st.position + st.forward * 14f, st.rotation,
                        new Color(0.58f, 0.42f, 1.00f), 10.5f, 2.2f, 0.42f);
                }
            }
            else
            {
                _warpRingAccum = 0f;
            }

            // Disparo direto contínuo & segurar o dedo nas armas da Nave-Mãe:
            // - [Clique Esq / 1 / Numpad 1 / G]: Laser Contínuo Direto (100% = 10s sem parar; zera -> SOBRECARGA lenta!)
            // - [2 / Numpad 2]: Mísseis Guiados (segurar trava a mira 0,95s; travado -> [2] dispara até 5 seguidos × 20% cada!)
            // - [7 / Numpad 7]: Minas Cósmicas (7 seguidas × 14,3% cada · recarga 8%/s; 7ª até 0% -> SOBRECARGA!)
            bool missileKeysAllowed = false;
            bool missileShiftHeld = false;
            bool missileKeyPressed = false;
            bool missileKeyHeld = false;
            bool missileKeyReleased = false;
            if (readLiveInput)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                bool textFocused = PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused();
                bool keysAllowed = !textFocused && !PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked;

                bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
                missileKeysAllowed = keysAllowed;
                missileShiftHeld = shiftHeld;
                // Em modo cursor livre ([SHIFT]/[ALT] para clicar no HUD/Mapa/Mira IA), cliques do mouse não disparam o laser; [1]/[G]/[2]/[7] continuam disponíveis (SHIFT+1..6 reserva Skills Únicas!).
                bool canMouseFire = IsJetMouseFlightLocked && _allowMouseWeaponFire && keysAllowed;
                bool mouseHeld = canMouseFire && mouse != null && mouse.leftButton.isPressed;
                bool laserKeyHeld = kb != null && keysAllowed && ((!shiftHeld && (kb.digit1Key.isPressed || kb.numpad1Key.isPressed)) || kb.gKey.isPressed);
                bool laserPressedThisFrame = (canMouseFire && mouse != null && mouse.leftButton.wasPressedThisFrame)
                    || (kb != null && keysAllowed && ((!shiftHeld && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)) || kb.gKey.wasPressedThisFrame));
                bool wantsLaserFire = mouseHeld || laserKeyHeld || _hudContinuousLaserHeld;

                if (_dualLaserVfx != null)
                {
                    if (wantsLaserFire)
                    {
                        if (!_dualLaserVfx.IsContinuousFiring)
                        {
                            if (CombatState.TryBeginContinuousLaser(out string laserFail))
                            {
                                bool isCrit = ActiveUniqueSkills.ConsumeShieldPierceCrit()
                                           || UnityEngine.Random.value < (CurrentStats.CritChance + ActiveUniqueSkills.BonusCritChance);
                                _dualLaserVfx.SetCombatCamera(FlightCamera);
                                _dualLaserVfx.SetLockedTarget(ResolveLockedTargetTransformForLaser() ?? TryGetSpaceMonsterLockTransform());
                                _dualLaserVfx.SetContinuousFire(true, isCrit);
                                PlaySpaceLaserSoftSfx(isCrit ? 1.18f : 1.38f, 0.14f);
                            }
                            else if (laserPressedThisFrame && !string.IsNullOrEmpty(laserFail) && _lowEnergyToastCooldown <= 0f)
                            {
                                _lowEnergyToastCooldown = 1.15f;
                                OnToastMessage?.Invoke(laserFail);
                            }
                        }

                        if (_dualLaserVfx.IsContinuousFiring)
                        {
                            _dualLaserVfx.SetCombatCamera(FlightCamera);
                            _dualLaserVfx.SetLockedTarget(ResolveLockedTargetTransformForLaser() ?? TryGetSpaceMonsterLockTransform());
                            if (!CombatState.TickContinuousLaser(dt, CurrentStats, out bool triggeredOverload, out string overloadMsg))
                            {
                                _dualLaserVfx.SetContinuousFire(false);
                                if (triggeredOverload)
                                    TriggerWeaponOverloadFeedback(MothershipSkillId.LaserTwin, overloadMsg);
                            }
                        }
                    }
                    else
                    {
                        if (_dualLaserVfx.IsContinuousFiring)
                            _dualLaserVfx.SetContinuousFire(false);
                        CombatState.WeaponCharges.SetLaserFiringState(false);
                    }
                }
                else if (laserPressedThisFrame)
                {
                    TriggerShipSkill(MothershipSkillId.LaserTwin);
                }

                // [2] Mísseis Guiados: segurar trava a mira (0,95s); [2] novamente dispara até 5 seguidos (20% cada)
                missileKeyPressed = kb != null && keysAllowed && !shiftHeld && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame);
                missileKeyHeld = kb != null && keysAllowed && !shiftHeld && (kb.digit2Key.isPressed || kb.numpad2Key.isPressed);
                missileKeyReleased = kb != null && (kb.digit2Key.wasReleasedThisFrame || kb.numpad2Key.wasReleasedThisFrame);

                // [7] Minas Cósmicas: toque ou segure para soltar até 7 seguidas (14,3% cada; Shift+1..6 são exclusivas das Skills Únicas)
                bool minePressed = kb != null && keysAllowed && (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame);
                bool mineHeld = kb != null && keysAllowed && (kb.digit7Key.isPressed || kb.numpad7Key.isPressed);
                if (minePressed)
                {
                    TriggerShipSkill(MothershipSkillId.CosmicMine);
                }
                else if (mineHeld && PlayerCapMineCount < MaxActiveCosmicMines && CombatState.WeaponCharges.CanFirePeek(MothershipSkillId.CosmicMine, out _, out _))
                {
                    TriggerShipSkill(MothershipSkillId.CosmicMine);
                }
            }
            else if (_dualLaserVfx != null && _dualLaserVfx.IsContinuousFiring)
            {
                // Permite testes determinísticos (readLiveInput: false) simularem disparo contínuo até 0% / Sobrecarga
                if (!CombatState.TickContinuousLaser(dt, CurrentStats, out bool triggeredOverload, out string overloadMsg))
                {
                    _dualLaserVfx.SetContinuousFire(false);
                    if (triggeredOverload)
                        TriggerWeaponOverloadFeedback(MothershipSkillId.LaserTwin, overloadMsg);
                }
            }

            // Mantem seeker/lock ativo para botao HUD mesmo sob SHIFT ou !readLiveInput e para audio imediatamente ao soltar/cancelar
            ProcessMissileLockInput(dt, missileKeysAllowed, missileShiftHeld, readLiveInput, missileKeyPressed, missileKeyHeld, missileKeyReleased);

            Vector3 playerPos = _shipRoot.transform.position;
            const float fireRange = 165f;
            float now = Time.time;
            // t731u/t734u: altitude do jogador sobre cada planeta (zona orbital por planeta, medida à superfície)
            RefreshPlayerPlanetAltitudes(playerPos);

            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var guard = _enemyGuards[i];
                if (guard.Root == null) continue;

                // Respawn suave de reforços inimigos (zero GC — reativa a malha com anel de dobra carmesim!)
                if (!guard.IsAlive)
                {
                    if (!guard.IsSectorRoamer && _clearedPlanetOrbits.Contains(guard.PlanetId))
                    {
                        guard.RespawnTimer = 0f;
                        continue;
                    }
                    if (!invuln && guard.RespawnTimer > 0f)
                    {
                        guard.RespawnTimer -= dt;
                        if (guard.RespawnTimer <= 0f && !PhysicsWorld.Ship.WarpActive)
                        {
                            Vector3 respawnPos;
                            if (_planetRoots.TryGetValue(guard.PlanetId, out var rPlanet) && rPlanet != null)
                            {
                                respawnPos = rPlanet.position + new Vector3(
                                    Mathf.Cos(guard.OrbitAngle) * guard.OrbitRadius,
                                    guard.OrbitElevation,
                                    Mathf.Sin(guard.OrbitAngle) * guard.OrbitRadius);
                            }
                            else
                            {
                                continue;
                            }

                            guard.Hp = guard.MaxHp;
                            guard.Shield = guard.MaxShield;
                            guard.IsAlive = true;
                            guard.IsChasing = false;
                            guard.LastAttackerAllyIndex = -1;
                            guard.LastAttackerAllyTimer = 0f;
                            guard.AttackingMothership = false;
                            guard.AiState = SpaceFlightAiManeuverState.ApproachStraight;
                            guard.AiStateTimer = 3.5f;
                            guard.FireCooldown = 1.4f;
                            guard.Root.position = respawnPos;
                            guard.LastPos = respawnPos;
                            guard.Root.gameObject.SetActive(true);
                            guard.Trail?.Clear();

                            if (Vector3.Distance(respawnPos, playerPos) <= 420f)
                                SpawnSpaceShockwaveRing(respawnPos, Quaternion.identity, new Color(1.00f, 0.24f, 0.42f), 1.4f, 11f, 0.42f);
                        }
                    }
                    continue;
                }

                // t734u: corsários também pertencem a um planeta e seguem a MESMA regra de zona orbital (sem seguir o jogador).
                if (!_planetRoots.TryGetValue(guard.PlanetId, out var planetTf) || planetTf == null) continue;

                Vector3 prevPos = guard.Root.position;
                Vector3 planetPos = planetTf.position;
                Vector3 planetDelta = _planetVelocityById.TryGetValue(guard.PlanetId, out Vector3 hostPlanetVel)
                    ? hostPlanetVel * dt
                    : Vector3.zero;
                float distToPlayer = Vector3.Distance(prevPos, playerPos);
                float distPlayerToPlanet = Vector3.Distance(playerPos, planetPos);

                // Regeneração passiva de escudo inimigo fora de impacto recente
                if (guard.MaxShield > 0f)
                {
                    if (guard.ShieldRegenDelay > 0f) guard.ShieldRegenDelay -= dt;
                    else if (guard.Shield < guard.MaxShield)
                        guard.Shield = Mathf.Min(guard.MaxShield, guard.Shield + (guard.IsBoss ? 9f : 5f) * dt);
                }

                if (guard.LastAttackerAllyTimer > 0f)
                {
                    guard.LastAttackerAllyTimer = Mathf.Max(0f, guard.LastAttackerAllyTimer - dt);
                    if (guard.LastAttackerAllyTimer <= 0f)
                    {
                        guard.LastAttackerAllyIndex = -1;
                        guard.AttackingMothership = false;
                    }
                }

                // t731u/t734u: o esquadrão só engaja com o jogador DENTRO da zona orbital do SEU planeta (superfície + 900 m),
                // solta o alvo ao sair (trela 1,2x / vizinho mais perto) e volta à órbita; a dobra derruba o aggro.
                float surfR = _planetSurfaceRadiusById.TryGetValue(guard.PlanetId, out float sr) ? sr : 0f;
                float playerAltOwn = PlanetOrbitZoneRules.Altitude(distPlayerToPlanet, surfR);
                float guardAltOwn = PlanetOrbitZoneRules.Altitude(Vector3.Distance(prevPos, planetPos), surfR);
                // Guardiãs do planeta engajam quando a nave do jogador entra no raio de alerta do SEU planeta
                // (superfície + 1500 m), perseguem e atacam; soltam na trela ( +2100 m), na dobra e voltam à órbita.
                guard.IsChasing = !IsCosmicAct1IntroPaused && !invuln && !IsAct1CutscenePlaying && SpaceGuardAggroRules.ShouldEngage(
                    guard.IsChasing, playerAltOwn, guardAltOwn,
                    PhysicsWorld.Ship.WarpActive, _enemyReacquireCooldown, _spawnGraceTimer);

                bool withinGuardLeash = guardAltOwn <= SpaceGuardAggroRules.GuardLeashAltitude;
                bool canEngageNonPlayer = !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying && withinGuardLeash;
                if (!withinGuardLeash && (guard.LastAttackerAllyTimer > 0f || guard.AttackingMothership || guard.LastAttackerAllyIndex != -1))
                {
                    guard.LastAttackerAllyIndex = -1;
                    guard.LastAttackerAllyTimer = 0f;
                    guard.AttackingMothership = false;
                }
                bool hasMothershipTarget = GetPlanetaryMothershipHub() != null || _planetaryMothershipVisual != null;
                Vector3 msWorldPos = hasMothershipTarget ? (SpaceOriginOffset + GetMothershipLocalPosition()) : Vector3.zero;

                bool hasNonPlayerTarget = false;
                bool targetIsMothership = false;
                Vector3 nonPlayerTargetPos = Vector3.zero;
                float nonPlayerDist = float.MaxValue;

                if (canEngageNonPlayer && guard.LastAttackerAllyTimer > 0f)
                {
                    if (guard.AttackingMothership && hasMothershipTarget)
                    {
                        float msDist = Vector3.Distance(prevPos, msWorldPos);
                        if (msDist <= 1500f)
                        {
                            hasNonPlayerTarget = true;
                            targetIsMothership = true;
                            nonPlayerTargetPos = msWorldPos;
                            nonPlayerDist = msDist;
                        }
                    }
                    else if (guard.LastAttackerAllyIndex >= 0)
                    {
                        if (_fleetEngine != null
                            && _fleetEngine.TryGetAgentPositionAndFaction(guard.LastAttackerAllyIndex, out CosmicVec3 allyLocal, out SpaceFleetFaction allyFaction, out bool allyAlive)
                            && allyAlive
                            && allyFaction == SpaceFleetFaction.AlliedAnu)
                        {
                            Vector3 allyWorld = SpaceOriginOffset + new Vector3(allyLocal.X, allyLocal.Y, allyLocal.Z);
                            float allyDist = Vector3.Distance(prevPos, allyWorld);
                            if (allyDist <= 1800f)
                            {
                                hasNonPlayerTarget = true;
                                nonPlayerTargetPos = allyWorld;
                                nonPlayerDist = allyDist;
                            }
                            else
                            {
                                guard.LastAttackerAllyIndex = -1;
                                guard.LastAttackerAllyTimer = 0f;
                            }
                        }
                        else
                        {
                            guard.LastAttackerAllyIndex = -1;
                            guard.LastAttackerAllyTimer = 0f;
                        }
                    }
                }

                if (!hasNonPlayerTarget && !guard.IsChasing && canEngageNonPlayer)
                {
                    float bestDist = float.MaxValue;
                    if (FindNearestAliveAlliedAgentWorld(prevPos, 900f, out _, out Vector3 nearAllyWorld, out float nearAllyDist))
                    {
                        hasNonPlayerTarget = true;
                        nonPlayerTargetPos = nearAllyWorld;
                        nonPlayerDist = nearAllyDist;
                        bestDist = nearAllyDist;
                    }
                    if (hasMothershipTarget)
                    {
                        float msDist = Vector3.Distance(prevPos, msWorldPos);
                        if (msDist <= 1150f && msDist < bestDist)
                        {
                            hasNonPlayerTarget = true;
                            targetIsMothership = true;
                            nonPlayerTargetPos = msWorldPos;
                            nonPlayerDist = msDist;
                        }
                    }
                }

                if (hasNonPlayerTarget && !guard.IsChasing)
                {
                    Vector3 toTarget = nonPlayerTargetPos - guard.Root.position;
                    Vector3 toTargetDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : guard.Root.forward;
                    Vector3 lateral = Vector3.Cross(toTargetDir, Vector3.up);
                    if (lateral.sqrMagnitude < 0.001f) lateral = Vector3.right;
                    else lateral.Normalize();

                    Vector3 desiredFlyDir = toTargetDir;
                    float speedMult = 1.0f;

                    if (targetIsMothership)
                    {
                        if (nonPlayerDist <= 480f)
                        {
                            // Passagem orbital ampla para não atravessar o casco gigante da Nave-Mãe (raio sólido ~187m)
                            float outward = nonPlayerDist < 245f ? 0.92f : (nonPlayerDist < 310f ? 0.56f : 0.24f);
                            Vector3 orbitPass = -toTargetDir * outward + lateral * (guard.AiTurnSign * 0.90f) + Vector3.up * (0.08f * guard.AiTurnSign);
                            desiredFlyDir = orbitPass.sqrMagnitude > 0.0001f ? orbitPass.normalized : lateral;
                            speedMult = 0.92f;
                        }
                    }
                    else
                    {
                        guard.AiStateTimer -= dt;
                        float breakOffDist = guard.IsBoss ? 72f : 56f;
                        const float wideTurnMaxSeconds = 7.5f;
                        if (guard.AiState == SpaceFlightAiManeuverState.ApproachStraight) guard.AiStateTimer += 2f * dt;
                        float approachElapsed = guard.AiState == SpaceFlightAiManeuverState.ApproachStraight ? guard.AiStateTimer : 0f;
                        bool passedTarget = approachElapsed > 1.5f && nonPlayerDist < breakOffDist * 2.4f && Vector3.Dot(guard.Root.forward, toTargetDir) < -0.10f;

                        if (guard.AiState == SpaceFlightAiManeuverState.ApproachStraight)
                        {
                            desiredFlyDir = toTargetDir;
                            if (nonPlayerDist < breakOffDist || passedTarget)
                            {
                                if (_enemyPatrolRng.NextDouble() < 0.35) guard.AiTurnSign = -guard.AiTurnSign;
                                guard.AiState = SpaceFlightAiManeuverState.WideCurveTurn;
                                guard.AiStateTimer = wideTurnMaxSeconds;
                            }
                        }
                        else
                        {
                            float elapsed = wideTurnMaxSeconds - guard.AiStateTimer;
                            float outward = elapsed < 2.4f ? 0.50f : 0.22f;
                            Vector3 wide = -toTargetDir * outward + lateral * (guard.AiTurnSign * 0.86f) + Vector3.up * (0.10f * guard.AiTurnSign);
                            desiredFlyDir = wide.sqrMagnitude > 0.0001f ? wide.normalized : lateral;
                            speedMult = 0.92f;
                            bool farEnough = nonPlayerDist >= 300f && elapsed >= 2.6f;
                            bool facingBack = nonPlayerDist >= breakOffDist * 2.2f && Vector3.Dot(guard.Root.forward, toTargetDir) > 0.80f && elapsed >= 2.6f;
                            if (guard.AiStateTimer <= 0f && nonPlayerDist < 240f)
                                guard.AiStateTimer = 2.5f;
                            if (farEnough || facingBack || (guard.AiStateTimer <= 0f && nonPlayerDist >= breakOffDist * 1.8f))
                            {
                                guard.AiState = SpaceFlightAiManeuverState.ApproachStraight;
                                guard.AiStateTimer = 0f;
                            }
                        }
                    }

                    if (hasMothershipTarget)
                        ApplyMothershipOutwardSteer(guard.Root.position, msWorldPos, guard.AiTurnSign, ref desiredFlyDir);

                    Quaternion targetRot = Quaternion.LookRotation(desiredFlyDir, Vector3.up);
                    guard.Root.rotation = Quaternion.RotateTowards(guard.Root.rotation, targetRot, (guard.IsBoss ? 22f : 32f) * dt);

                    float chaseSpd = SpaceGuardAggroRules.PursuitSpeed(guard.IsBoss, nonPlayerDist) * speedMult;
                    guard.Root.position += planetDelta + guard.Root.forward * (chaseSpd * dt);

                    float engageFireRange = targetIsMothership ? 1500f : 720f;
                    float boltSpeed = targetIsMothership ? 240f : 210f;
                    float boltLife = Mathf.Clamp((nonPlayerDist + 180f) / boltSpeed, 1.8f, targetIsMothership ? 7.2f : 4.5f);
                    guard.FireCooldown -= dt;
                    if (guard.FireCooldown <= 0f && nonPlayerDist <= engageFireRange)
                    {
                        float dmgScale = Mathf.Max(0.25f, guard.DamageMult);
                        if (guard.IsBoss)
                        {
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.8f, toTargetDir, 16f * dmgScale, guard, boltSpeed, boltLife, isAmber: true);
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.2f + guard.Root.right * 2.4f, (toTargetDir + guard.Root.right * 0.04f).normalized, 14f * dmgScale, guard, boltSpeed, boltLife, isAmber: false);
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.2f - guard.Root.right * 2.4f, (toTargetDir - guard.Root.right * 0.04f).normalized, 14f * dmgScale, guard, boltSpeed, boltLife, isAmber: false);
                            guard.FireCooldown = 1.65f;
                        }
                        else
                        {
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 2.4f, toTargetDir, 11f * dmgScale, guard, boltSpeed, boltLife, isAmber: targetIsMothership);
                            guard.FireCooldown = 1.35f;
                        }
                    }
                    ApplyGuardThrusters(guard, 1.15f, now, 0.35f);
                }
                else if (guard.IsChasing)
                {
                    Vector3 toPlayer = playerPos - guard.Root.position;
                    Vector3 toPlayerDir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : guard.Root.forward;
                    Vector3 lateral = Vector3.Cross(toPlayerDir, Vector3.up);
                    if (lateral.sqrMagnitude < 0.001f) lateral = Vector3.right;
                    else lateral.Normalize();

                    guard.AiStateTimer -= dt;
                    float breakOffDist = guard.IsBoss ? 64f : 48f;
                    Vector3 desiredFlyDir = toPlayerDir;
                    float speedMult = 1.0f;

                    // DS-224: corrida de ataque RETA + curva ampla de passagem/retorno (sem girar em órbita colada ao jogador)
                    const float wideTurnMaxSeconds = 7.5f;
                    if (guard.AiState == SpaceFlightAiManeuverState.ApproachStraight) guard.AiStateTimer += 2f * dt;
                    float approachElapsed = guard.AiState == SpaceFlightAiManeuverState.ApproachStraight ? guard.AiStateTimer : 0f;
                    bool passedPlayer = approachElapsed > 1.5f && distToPlayer < breakOffDist * 2.4f && Vector3.Dot(guard.Root.forward, toPlayerDir) < -0.10f;

                    if (guard.AiState == SpaceFlightAiManeuverState.ApproachStraight)
                    {
                        desiredFlyDir = toPlayerDir;
                        if (distToPlayer < breakOffDist || passedPlayer)
                        {
                            if (_enemyPatrolRng.NextDouble() < 0.35) guard.AiTurnSign = -guard.AiTurnSign;
                            guard.AiState = SpaceFlightAiManeuverState.WideCurveTurn;
                            guard.AiStateTimer = wideTurnMaxSeconds;
                        }
                    }
                    else
                    {
                        float elapsed = wideTurnMaxSeconds - guard.AiStateTimer;
                        float outward = elapsed < 2.4f ? 0.50f : 0.22f;
                        Vector3 wide = -toPlayerDir * outward + lateral * (guard.AiTurnSign * 0.86f) + Vector3.up * (0.10f * guard.AiTurnSign);
                        desiredFlyDir = wide.sqrMagnitude > 0.0001f ? wide.normalized : lateral;
                        speedMult = 0.92f;
                        bool farEnough = distToPlayer >= 300f && elapsed >= 2.6f;
                        bool facingBack = distToPlayer >= breakOffDist * 2.2f && Vector3.Dot(guard.Root.forward, toPlayerDir) > 0.80f && elapsed >= 2.6f;
                        if (guard.AiStateTimer <= 0f && distToPlayer < 240f)
                            guard.AiStateTimer = 2.5f;
                        if (farEnough || facingBack || (guard.AiStateTimer <= 0f && distToPlayer >= breakOffDist * 1.8f))
                        {
                            guard.AiState = SpaceFlightAiManeuverState.ApproachStraight;
                            guard.AiStateTimer = 0f;
                        }
                    }

                    if (hasMothershipTarget)
                        ApplyMothershipOutwardSteer(guard.Root.position, msWorldPos, guard.AiTurnSign, ref desiredFlyDir);

                    Quaternion targetRot = Quaternion.LookRotation(desiredFlyDir, Vector3.up);
                    // DS-224: giro limitado em graus/s -> curvas amplas (antes Slerp 2.8 podia virar fechado)
                    guard.Root.rotation = Quaternion.RotateTowards(guard.Root.rotation, targetRot, (guard.IsBoss ? 22f : 32f) * dt);

                    float chaseSpd = SpaceGuardAggroRules.PursuitSpeed(guard.IsBoss, distToPlayer) * speedMult;
                    guard.Root.position += planetDelta + guard.Root.forward * (chaseSpd * dt);

                    Vector3 dir = toPlayerDir;
                    guard.FireCooldown -= dt;
                    if (guard.FireCooldown <= 0f && distToPlayer <= fireRange)
                    {
                        float dmgScale = Mathf.Max(0.25f, guard.DamageMult);
                        if (guard.IsBoss)
                        {
                            // Dreadnought dispara salva tripla de plasma carmesim
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.8f, dir, 16f * dmgScale, guard);
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.2f + guard.Root.right * 2.4f, (dir + guard.Root.right * 0.05f).normalized, 14f * dmgScale, guard);
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.2f - guard.Root.right * 2.4f, (dir - guard.Root.right * 0.05f).normalized, 14f * dmgScale, guard);
                            guard.FireCooldown = 1.65f;
                        }
                        else
                        {
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 2.4f, dir, 11f * dmgScale, guard);
                            guard.FireCooldown = 1.35f;
                        }
                    }
                    ApplyGuardThrusters(guard, 1.15f, now, 0.35f);
                }
                else
                {
                    guard.OrbitAngle += guard.OrbitSpeed * dt;
                    Vector3 desiredPos = planetPos + new Vector3(
                        Mathf.Cos(guard.OrbitAngle) * guard.OrbitRadius,
                        guard.OrbitElevation,
                        Mathf.Sin(guard.OrbitAngle) * guard.OrbitRadius);
                    // Carrega a guarda no referencial orbital do planeta hospedeiro para que 32/58 m/s limite apenas a velocidade relativa.
                    Vector3 carriedPos = guard.Root.position + planetDelta;
                    Vector3 moveDir = desiredPos - carriedPos;
                    if (moveDir.sqrMagnitude > 0.04f)
                    {
                        // Volta à órbita mais rápido quando foi arrastada para longe pela perseguição
                        float returnSpd = moveDir.sqrMagnitude > 150f * 150f ? 58f : 32f;
                        Vector3 orbitDir = moveDir.normalized;
                        bool steeredFromMs = hasMothershipTarget && ApplyMothershipOutwardSteer(carriedPos, msWorldPos, guard.AiTurnSign, ref orbitDir);
                        guard.Root.position = steeredFromMs
                            ? carriedPos + orbitDir * (returnSpd * dt)
                            : Vector3.MoveTowards(carriedPos, desiredPos, returnSpd * dt);
                        Quaternion rot = Quaternion.LookRotation(orbitDir, Vector3.up);
                        guard.Root.rotation = Quaternion.Slerp(guard.Root.rotation, rot, Mathf.Clamp01(dt * (steeredFromMs ? 6.0f : 3.5f)));
                    }
                    else
                    {
                        guard.Root.position = carriedPos;
                    }
                    ApplyGuardThrusters(guard, 0.78f, now, 0f);
                }

                // Colisão sólida e desvio orbital da Nave-Mãe em TODOS os estados de IA (ataque, perseguição e órbita)
                Vector3 unclampedPos = guard.Root.position;
                bool clampedToMothership = false;
                Vector3 msHullNormal = Vector3.up;
                if (hasMothershipTarget)
                {
                    const float msSteerRadius = 245f;
                    float msHardClampRadius = SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius + 10f;
                    Vector3 fromMs = guard.Root.position - msWorldPos;
                    float msDistSq = fromMs.sqrMagnitude;
                    if (msDistSq < msSteerRadius * msSteerRadius)
                    {
                        float msDist = Mathf.Sqrt(msDistSq);
                        msHullNormal = msDist > 0.001f
                            ? (fromMs / msDist)
                            : (guard.Root.forward.sqrMagnitude > 0.001f ? guard.Root.forward.normalized : Vector3.up);
                        float turnSign = guard.AiTurnSign >= 0f ? 1f : -1f;
                        Vector3 hullTangent = Vector3.Cross(msHullNormal, Vector3.up);
                        if (hullTangent.sqrMagnitude < 0.001f) hullTangent = Vector3.right;
                        else hullTangent.Normalize();
                        hullTangent *= turnSign;

                        float proximity = Mathf.Clamp01((msSteerRadius - msDist) / Mathf.Max(1f, msSteerRadius - msHardClampRadius));
                        float stepInward = Vector3.Dot(guard.Root.position - prevPos, msHullNormal);
                        if (stepInward < 0f)
                        {
                            guard.Root.position -= msHullNormal * (stepInward * (0.45f + 0.55f * proximity));
                            fromMs = guard.Root.position - msWorldPos;
                            msDist = fromMs.magnitude;
                            if (msDist > 0.001f) msHullNormal = fromMs / msDist;
                        }

                        if (msDist < msHardClampRadius)
                        {
                            clampedToMothership = true;
                            guard.Root.position = msWorldPos + msHullNormal * msHardClampRadius;
                        }

                        if (Vector3.Dot(guard.Root.forward, msHullNormal) < 0.45f)
                        {
                            Vector3 escapeDir = msHullNormal * 0.70f + hullTangent * 0.71f;
                            if (escapeDir.sqrMagnitude > 0.0001f)
                            {
                                Quaternion escapeRot = Quaternion.LookRotation(escapeDir.normalized, Vector3.up);
                                float turnRateDeg = (clampedToMothership || msDist < msHardClampRadius + 15f) ? 110f : 68f;
                                guard.Root.rotation = Quaternion.RotateTowards(guard.Root.rotation, escapeRot, turnRateDeg * dt);
                            }
                        }
                    }
                }

                if (dt > 0.0001f)
                {
                    if (clampedToMothership)
                    {
                        Vector3 baseVel = (unclampedPos - prevPos) / dt;
                        float vn = Vector3.Dot(baseVel, msHullNormal);
                        if (vn < 0f)
                            baseVel -= msHullNormal * (vn * 1.25f);
                        float outSpeed = Vector3.Dot(baseVel, msHullNormal);
                        if (outSpeed < 10f)
                            baseVel += msHullNormal * (10f - outSpeed);
                        guard.Velocity = baseVel;
                    }
                    else
                    {
                        guard.Velocity = (guard.Root.position - prevPos) / dt;
                    }
                }
                guard.LastPos = guard.Root.position;
            }

            UpdateUnifiedTargetLockAndMissionMarkers(playerPos, dt);
            TickActiveLasers(dt);
            TickCosmicMinesAndExplosions(dt);
        }

        private static bool ApplyMothershipOutwardSteer(
            Vector3 shipPos,
            Vector3 msWorldPos,
            float turnSign,
            ref Vector3 desiredFlyDir)
        {
            const float steerRadius = 245f;
            Vector3 fromMs = shipPos - msWorldPos;
            float distSq = fromMs.sqrMagnitude;
            if (distSq >= steerRadius * steerRadius)
                return false;

            float dist = Mathf.Sqrt(distSq);
            Vector3 outward = dist > 0.001f ? (fromMs / dist) : Vector3.up;
            if (Vector3.Dot(desiredFlyDir, outward) >= 0.55f)
                return false;

            float sign = turnSign >= 0f ? 1f : -1f;
            Vector3 tangent = Vector3.Cross(outward, Vector3.up);
            if (tangent.sqrMagnitude < 0.001f) tangent = Vector3.right;
            else tangent.Normalize();
            tangent *= sign;

            float hardClampRadius = SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius + 10f;
            float proximity = Mathf.Clamp01((steerRadius - dist) / Mathf.Max(1f, steerRadius - hardClampRadius));
            float outwardWeight = Mathf.Lerp(0.55f, 1.0f, proximity);
            Vector3 avoidDir = outward * outwardWeight + tangent * Mathf.Lerp(0.84f, 0.45f, proximity) + Vector3.up * (0.08f * sign);
            avoidDir = avoidDir.sqrMagnitude > 0.0001f ? avoidDir.normalized : outward;

            desiredFlyDir = Vector3.Slerp(desiredFlyDir, avoidDir, Mathf.Lerp(0.65f, 1.0f, proximity)).normalized;
            return true;
        }

        private void UpdateTargetLockSnapshot(Vector3 playerPos)
        {
            UpdateUnifiedTargetLockAndMissionMarkers(playerPos, 0f);
        }

        public bool AiAimAssistEnabled { get; private set; }
        public bool IsAiAimMagnetEngaged { get; private set; }

        public void ToggleAiAimAssist()
        {
            SetAiAimAssist(!AiAimAssistEnabled);
        }

        public void SetAiAimAssist(bool enabled)
        {
            AiAimAssistEnabled = enabled;
            if (!enabled) IsAiAimMagnetEngaged = false;
            OnToastMessage?.Invoke(enabled
                ? TLocal(
                    "MIRA IA ATIVADA — assistência suave de mira ao aproximar do alvo.",
                    "AI AIM ASSIST ENABLED — smooth aim guidance when approaching a target.")
                : TLocal(
                    "MIRA IA DESATIVADA — mira 100% manual.",
                    "AI AIM ASSIST DISABLED — 100% manual aiming."));
        }

        private bool TryFindAiAimAssistTarget(float maxRange, float minCosAngle, out EnemyGuardShip bestTarget, out Vector3 leadWorldPos, out float bestDot)
        {
            bestTarget = null;
            leadWorldPos = Vector3.zero;
            bestDot = -1f;
            if (_shipRoot == null) return false;

            Transform st = _shipRoot.transform;
            Vector3 shipPos = st.position;
            Vector3 fwd = st.forward;

            // 1) Preferência para o alvo travado [R] se ainda estiver dentro do cone frontal e alcance
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                Vector3 to = _lockedEnemy.Root.position - shipPos;
                float dist = to.magnitude;
                if (dist > 0.5f && dist <= maxRange)
                {
                    float flightTime = Mathf.Clamp(dist / 235f, 0f, 1.15f);
                    Vector3 lead = _lockedEnemy.Root.position + _lockedEnemy.Velocity * flightTime;
                    Vector3 toLead = lead - shipPos;
                    float leadDist = toLead.magnitude;
                    if (leadDist > 0.1f)
                    {
                        float dot = Vector3.Dot(fwd, toLead / leadDist);
                        if (dot >= minCosAngle)
                        {
                            bestTarget = _lockedEnemy;
                            leadWorldPos = lead;
                            bestDot = dot;
                            return true;
                        }
                    }
                }
            }

            // 2) Caso contrário, escolhe o inimigo mais alinhado dentro do cone de proximidade frontal
            float bestScore = float.MaxValue;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                Vector3 to = g.Root.position - shipPos;
                float dist = to.magnitude;
                if (dist <= 0.5f || dist > maxRange) continue;
                float flightTime = Mathf.Clamp(dist / 235f, 0f, 1.15f);
                Vector3 lead = g.Root.position + g.Velocity * flightTime;
                Vector3 toLead = lead - shipPos;
                float leadDist = toLead.magnitude;
                if (leadDist <= 0.1f) continue;
                float dot = Vector3.Dot(fwd, toLead / leadDist);
                if (dot < minCosAngle) continue;

                // Combina proximidade angular + distância para priorizar quem o jogador está mirando perto
                float anglePenalty = (1f - dot) * 420f;
                float score = dist * 0.45f + anglePenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = g;
                    leadWorldPos = lead;
                    bestDot = dot;
                }
            }
            return bestTarget != null;
        }

        private void ApplyAiAimAssistToSteering(ref SpaceFlightControlInput input, float dt)
        {
            IsAiAimMagnetEngaged = false;
            if (!AiAimAssistEnabled || _shipRoot == null || PhysicsWorld?.Ship == null || PhysicsWorld.Ship.WarpActive
                || HasActivePlayerDebuff(SpaceMonsterStatusEffect.EmpDisrupt)
                || HasActivePlayerDebuff(SpaceMonsterStatusEffect.InkBlind))
                return;

            // Cone frontal de ~32° (cos 32° ≈ 0.848) e até 240 m (ou 850 m para monstros espaciais): ajuda ao aproximar sem aimbot
            Vector3 leadPos;
            float dot;
            if (!TryFindAiAimAssistTarget(240f, 0.848f, out _, out leadPos, out dot)
                && !TryFindNearestSpaceMonsterForAiAim(_shipRoot.transform.position, _shipRoot.transform.forward, SpaceMonsterTargetLockRange, 0.848f, out _, out leadPos, out dot))
                return;

            Transform st = _shipRoot.transform;
            Vector3 toLead = (leadPos - st.position).normalized;
            Vector3 localDir = st.InverseTransformDirection(toLead);
            if (localDir.z <= 0.05f) return;

            float yawErr = Mathf.Atan2(localDir.x, localDir.z);
            float pitchErr = -Mathf.Atan2(localDir.y, localDir.z);

            // Puxão suave e limitado; cede imediatamente se o jogador manobrar manualmente para outro lado
            float edgeFade = Mathf.Clamp01(Mathf.InverseLerp(0.848f, 0.935f, dot));
            float playerSteer = Mathf.Clamp01(Mathf.Abs(input.Yaw) + Mathf.Abs(input.Pitch));
            float assistWeight = Mathf.Lerp(1.0f, 0.35f, playerSteer) * edgeFade;

            float pullYaw = Mathf.Clamp(yawErr * 1.45f, -0.46f, 0.46f) * assistWeight;
            float pullPitch = Mathf.Clamp(pitchErr * 1.45f, -0.46f, 0.46f) * assistWeight;

            input.Yaw = Mathf.Clamp(input.Yaw + pullYaw, -1f, 1f);
            input.Pitch = Mathf.Clamp(input.Pitch + pullPitch, -1f, 1f);
            IsAiAimMagnetEngaged = assistWeight > 0.08f;
        }

        // =====================================================================
        // INTEGRAÇÃO DO FEIXE LASER SABRE DE LUZ HDR (MIRA, RAYCAST ANALÍTICO, DANO & 8 FASES)
        // =====================================================================
        private PlayableShipLaserStyle ResolveActivePlayerLaserStyle()
        {
            if (_session != null)
            {
                var activeShip = _session.GetActivePilotShip();
                if (activeShip != null && !string.IsNullOrEmpty(activeShip.ShipId))
                    return PlayableShipCatalog.ResolveLaserStyle(activeShip.ShipId);
            }

            if (_dualLaserVfx != null && _dualLaserVfx.ActiveStyle != null)
                return _dualLaserVfx.ActiveStyle;

            string shipId = !string.IsNullOrEmpty(_builtPlayerShipId)
                ? _builtPlayerShipId
                : PlayableShipCatalog.DefaultShipId;
            return PlayableShipCatalog.ResolveLaserStyle(shipId);
        }

        private float ResolvePlayerLaserEngagementRange(PlayableShipLaserStyle style = null)
        {
            if (_dualLaserVfx != null)
                return Mathf.Max(1450f, _dualLaserVfx.MaxRange);

            PlayableShipLaserStyle resolved = style ?? ResolveActivePlayerLaserStyle();
            return resolved != null
                ? Mathf.Clamp(resolved.MaxRangeMeters, 1450f, 2400f)
                : 1500f;
        }

        private bool TryResolvePlayerCrosshairLaserRay(
            Transform shipTransform,
            out Vector3 camOrigin,
            out Vector3 rayOrigin,
            out Vector3 rayDir)
        {
            Vector3 shipFwd = shipTransform.forward.sqrMagnitude > 0.0001f
                ? shipTransform.forward.normalized
                : Vector3.forward;
            camOrigin = shipTransform.position;
            rayOrigin = shipTransform.position + shipFwd * 2.2f;
            rayDir = shipFwd;

            Camera cam = FlightCamera;
            if (cam == null || cam.pixelWidth <= 0 || cam.pixelHeight <= 0)
                return false;

            Ray camRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.58f, 0f));
            Vector3 rawOrigin = camRay.origin;
            Vector3 rawDir = camRay.direction;
            if (!IsFinite(rawOrigin.x) || !IsFinite(rawOrigin.y) || !IsFinite(rawOrigin.z)
                || !IsFinite(rawDir.x) || !IsFinite(rawDir.y) || !IsFinite(rawDir.z)
                || rawDir.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            Vector3 candidateDir = rawDir.normalized;
            if (Vector3.Dot(shipFwd, candidateDir) < 0.88f)
                return false;

            if ((rawOrigin - shipTransform.position).sqrMagnitude > 60f * 60f)
                return false;

            float depthToShip = Mathf.Max(0f, Vector3.Dot(shipTransform.position - rawOrigin, candidateDir));
            camOrigin = rawOrigin;
            rayOrigin = rawOrigin + candidateDir * (depthToShip + 2.2f);
            rayDir = candidateDir;
            return true;
        }

        private Vector3 ResolveSpaceLaserConvergeAimPoint()
        {
            float beamRange = _dualLaserVfx != null ? Mathf.Max(1450f, _dualLaserVfx.MaxRange) : 1500f;
            if (_shipRoot == null) return Vector3.forward * beamRange;
            Transform st = _shipRoot.transform;
            Vector3 shipFwd = st.forward.sqrMagnitude > 0.0001f ? st.forward.normalized : Vector3.forward;

            bool hasCrosshairRay = TryResolvePlayerCrosshairLaserRay(
                st,
                out Vector3 camOrigin,
                out Vector3 rayOrigin,
                out Vector3 aimDir);

            // 1. Alvo ativo unificado (trava manual [R] ou retícula) tem prioridade absoluta:
            // um inimigo distante travado (500m-1450m) nunca é sequestrado por um guarda próximo (<= 280m)!
            if (ResolveUnifiedActiveTargetWorldPos(beamRange, out Vector3 activePos, out _, out _, out _, out _))
            {
                Vector3 toLocked = activePos - st.position;
                float dist = toLocked.magnitude;
                if (dist > 1f && dist <= beamRange)
                {
                    bool shipAligned = Vector3.Dot(shipFwd, toLocked / dist) >= 0.94f;
                    bool crosshairAligned = false;
                    if (hasCrosshairRay)
                    {
                        Vector3 toFromCam = activePos - camOrigin;
                        float camDist = toFromCam.magnitude;
                        if (camDist > 0.5f && Vector3.Dot(aimDir, toFromCam / camDist) >= 0.95f)
                            crosshairAligned = true;
                    }

                    if (shipAligned || crosshairAligned)
                        return activePos;
                }
            }

            // 2. Com Mira IA ligada e nenhum alvo ativo alinhado: assiste suavemente no cone frontal restrito
            float aiAssistRange = Mathf.Min(beamRange * 0.65f, 900f);
            if (AiAimAssistEnabled
                && (CurrentTargetLock.TargetSource != SpaceTargetSource.CrosshairAim || CurrentTargetLock.TargetKind == SpaceMissileTargetKind.Guard)
                && TryFindAiAimAssistTarget(aiAssistRange, 0.935f, out EnemyGuardShip aiEnemy, out _, out _))
            {
                if (aiEnemy != null && aiEnemy.IsAlive && aiEnemy.Root != null)
                {
                    Vector3 toTarget = aiEnemy.Root.position - st.position;
                    float dist = toTarget.magnitude;
                    if (dist > 0.5f)
                    {
                        Vector3 blendedDir = Vector3.Slerp(shipFwd, toTarget / dist, 0.96f).normalized;
                        return st.position + blendedDir * dist;
                    }
                }
            }

            // 3. Fallback manual: projeta pela retícula do jogador (ou eixo frontal da nave) até beamRange (1450m-1800m)
            var centerHit = ResolveAnalyticalSpaceLaserHit(rayOrigin, aimDir, beamRange);
            if (centerHit.DidHit)
                return centerHit.Point;

            return rayOrigin + aimDir * beamRange;
        }

        private LaserBeamHitResult ResolveAnalyticalSpaceLaserHit(Vector3 origin, Vector3 dir, float maxDist)
        {
            LaserBeamHitResult best = new LaserBeamHitResult
            {
                DidHit = false,
                Point = origin + dir * maxDist,
                Normal = -dir,
                Distance = maxDist
            };

            // 1. Naves inimigas (sem Collider Unity — interseção raio-esfera analítica ultrarrápida!)
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var guard = _enemyGuards[i];
                if (guard == null || !guard.IsAlive || guard.Root == null) continue;
                float rad = guard.IsBoss ? 6.8f : 4.3f;
                if (TryIntersectRaySphere(origin, dir, guard.Root.position, rad, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                {
                    best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = guard };
                }
            }

            // 1B. Naves da Armada Arconte & Bosses do Modo História Cósmico (interseção analítica direta!)
            float fleetBestDist = best.Distance;
            if (TryIntersectHostileFleetWithLaserRay(origin, dir, ref fleetBestDist, out Vector3 fPt, out Vector3 fNrm, out object fTag))
            {
                best = new LaserBeamHitResult { DidHit = true, Point = fPt, Normal = fNrm, Distance = fleetBestDist, HitTag = fTag };
            }

            // 1C. Monstros Espaciais Cosmicos
            float smBestDist = best.Distance;
            if (TryIntersectSpaceMonsterWithLaserRay(origin, dir, ref smBestDist, out Vector3 smPt, out Vector3 smNrm, out SpaceMonsterHitTag smTag))
            {
                best = new LaserBeamHitResult { DidHit = true, Point = smPt, Normal = smNrm, Distance = smBestDist, HitTag = smTag };
            }

            // 1D. Sub-objetivos e Minas Gravitacionais dos Atos Cósmicos
            for (int i = 0; i < _cosmicSubObjectives.Count; i++)
            {
                var node = _cosmicSubObjectives[i];
                if (node == null || !node.Alive || node.Root == null) continue;
                Vector3 nodeW = SpaceOriginOffset + node.LocalPos;
                if (TryIntersectRaySphere(origin, dir, nodeW, node.HitRadius, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                {
                    best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = node };
                }
            }
            for (int i = 0; i < _cosmicGravityMines.Count; i++)
            {
                var mine = _cosmicGravityMines[i];
                if (mine == null || !mine.Alive || mine.Root == null) continue;
                Vector3 mineW = SpaceOriginOffset + mine.LocalPos;
                if (TryIntersectRaySphere(origin, dir, mineW, mine.HitRadius, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                {
                    best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = mine };
                }
            }

            // 2. Cometas Cósmicos 3D de Pedra Preta
            if (PhysicsWorld != null && _worldRoot != null)
            {
                for (int i = 0; i < PhysicsWorld.Comets.Count; i++)
                {
                    var comet = PhysicsWorld.Comets[i];
                    if (comet == null) continue;
                    Vector3 cPos = _worldRoot.TransformPoint(ToV3(comet.Position));
                    if (TryIntersectRaySphere(origin, dir, cPos, comet.Radius * 1.15f, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                    {
                        best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = comet };
                    }
                }

                // 3. Asteroides do Cinturão (oclusão individual por canhão: se um asteroide cruzar só uma asa, bloqueia só aquele feixe!)
                for (int i = 0; i < PhysicsWorld.Asteroids.Count; i++)
                {
                    var ast = PhysicsWorld.Asteroids[i];
                    if (ast == null) continue;
                    Vector3 aPos = _worldRoot.TransformPoint(ToV3(ast.Position));
                    if (TryIntersectRaySphere(origin, dir, aPos, ast.Radius * 1.1f, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                    {
                        best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = ast };
                    }
                }

                // 4. Planetas & Sol
                for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
                {
                    var body = PhysicsWorld.Bodies[i];
                    if (body == null) continue;
                    Vector3 bPos = _worldRoot.TransformPoint(ToV3(body.Position));
                    if (TryIntersectRaySphere(origin, dir, bPos, body.SurfaceRadius, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                    {
                        best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = body };
                    }
                }

                // 5. Hubs Orbitais (Nave-Mãe Planetária / Áurea-Nexo)
                if (PhysicsWorld.OrbitalHubs != null)
                {
                    for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
                    {
                        var hub = PhysicsWorld.OrbitalHubs[i];
                        if (hub == null) continue;
                        Vector3 hPos = _worldRoot.TransformPoint(ToV3(hub.Position));
                        float hRad = string.Equals(hub.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase)
                            ? 180f
                            : Mathf.Max(40f, hub.SurfaceRadius);
                        if (TryIntersectRaySphere(origin, dir, hPos, hRad, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                        {
                            best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = hub };
                        }
                    }
                }

                // 6. Buracos Negros (Horizonte de Eventos absorve o feixe!)
                if (PhysicsWorld.BlackHoles != null)
                {
                    for (int i = 0; i < PhysicsWorld.BlackHoles.Count; i++)
                    {
                        var bh = PhysicsWorld.BlackHoles[i];
                        if (bh == null) continue;
                        Vector3 bhPos = _worldRoot.TransformPoint(ToV3(bh.Position));
                        float bhRad = Mathf.Max(20f, bh.EventHorizonRadius);
                        if (TryIntersectRaySphere(origin, dir, bhPos, bhRad, best.Distance, out float t, out Vector3 pt, out Vector3 nrm))
                        {
                            best = new LaserBeamHitResult { DidHit = true, Point = pt, Normal = nrm, Distance = t, HitTag = bh };
                        }
                    }
                }
            }

            return best;
        }

        private static bool TryIntersectRaySphere(
            Vector3 origin, Vector3 dir, Vector3 center, float radius, float maxDist,
            out float hitDist, out Vector3 hitPoint, out Vector3 hitNormal)
        {
            hitDist = 0f;
            hitPoint = Vector3.zero;
            hitNormal = Vector3.up;

            Vector3 oc = origin - center;
            float b = Vector3.Dot(oc, dir);
            float c = Vector3.Dot(oc, oc) - radius * radius;
            float disc = b * b - c;
            if (disc < 0f) return false;

            float sqrtD = Mathf.Sqrt(disc);
            float t = -b - sqrtD;
            if (t < 0.05f) t = -b + sqrtD;
            if (t < 0.05f || t > maxDist) return false;

            hitDist = t;
            hitPoint = origin + dir * t;
            Vector3 n = hitPoint - center;
            hitNormal = n.sqrMagnitude > 0.0001f ? n.normalized : -dir;
            return true;
        }

        private bool TryConsumeContinuousLaserEnergy()
        {
            var laserCh = CombatState.WeaponCharges.Laser;
            if (laserCh.IsOverloaded || laserCh.ChargePercent <= SpaceWeaponChargeBank.OverloadZeroEpsilon)
            {
                if (_lowEnergyToastCooldown <= 0f)
                {
                    _lowEnergyToastCooldown = 1.4f;
                    OnToastMessage?.Invoke(SpaceWeaponChargeBank.FormatOverloadLockedMessage(laserCh));
                }
                return false;
            }
            return true;
        }

        private void HandleDualLaserStageChanged(LaserBeamStage stage)
        {
            switch (stage)
            {
                case LaserBeamStage.MagneticCharge:
                    CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 0, 1.8f);
                    break;
                case LaserBeamStage.IgnitionSnap:
                    CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 2, 1.8f);
                    _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.10f);
                    _cameraShakePower = Mathf.Max(_cameraShakePower, 0.12f);
                    break;
                case LaserBeamStage.PlasmaSustain:
                    CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 3, 1.8f);
                    break;
                case LaserBeamStage.ThermalCollapse:
                    CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 6, 1.4f);
                    SchedulePhaseFx(0.10f, () => CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 7, 1.0f));
                    break;
            }
        }

        private void HandleDualLaserBeamDamagePulse(LaserBeamHitResult leftHit, LaserBeamHitResult rightHit, bool isCrit)
        {
            float atkMult = Mathf.Max(1f, ActiveUniqueSkills.BonusAttackMult);
            if (!isCrit && (ActiveUniqueSkills.ConsumeShieldPierceCrit()
                || (ActiveUniqueSkills.BonusCritChance > 0f && UnityEngine.Random.value < ActiveUniqueSkills.BonusCritChance)))
            {
                isCrit = true;
            }
            float basePerBarrelDmg = Mathf.Max(11f, CurrentStats.Attack * 0.62f * atkMult);
            if (isCrit) basePerBarrelDmg *= 1.50f;

            ApplySingleLaserBeamHit(leftHit, basePerBarrelDmg, isCrit);
            ApplySingleLaserBeamHit(rightHit, basePerBarrelDmg, isCrit);
        }

        private void ApplySingleLaserBeamHit(LaserBeamHitResult hit, float damage, bool isCrit)
        {
            if (!hit.DidHit) return;

            if (hit.HitTag is EnemyGuardShip guard && guard.IsAlive)
            {
                var syntheticBeam = new SpaceLaserBolt
                {
                    Damage = damage,
                    IsCrit = isCrit,
                    IsHomingMissile = false,
                    FromPlayer = true
                };
                ApplyDamageToEnemyGuard(guard, syntheticBeam, hit.Point);
                return;
            }

            if (hit.HitTag is FleetHostileHitTag fleetTag)
            {
                DamageSingleHostileFleetAgent(
                    fleetTag.AgentIndex,
                    damage,
                    isCrit,
                    fromPlayer: true,
                    triggerRecentHit: true,
                    applyCritMultiplier: false,
                    shotPolarity: PolarityShieldMode.Solar);
                return;
            }

            if (hit.HitTag is SpaceMonsterHitTag smTag)
            {
                DamageSingleSpaceMonster(smTag.MonsterIndex, damage, isCrit, hit.Point);
                return;
            }

            if (hit.HitTag is CosmicSubObjectiveNode cosmicNode && cosmicNode.Alive)
            {
                if (string.Equals(cosmicNode.KindTag, "mine", StringComparison.OrdinalIgnoreCase))
                {
                    DamageCosmicGravityMine(cosmicNode, damage, hit.Point, isCrit);
                }
                else if (ActiveCosmicMechanicState != null)
                {
                    DamageCosmicSubObjective(cosmicNode, damage, hit.Point, ActiveCosmicMechanicState, isCrit);
                }
                return;
            }

            // Abrasão de plasma em cometas ou asteroides (faíscas + onda ciano na rocha!)
            if (hit.HitTag is SpaceCometPhysicsBody || hit.HitTag is AsteroidPhysicsBody)
            {
                SpawnSpaceShockwaveRing(hit.Point, Quaternion.LookRotation(hit.Normal.sqrMagnitude > 0.01f ? hit.Normal : Vector3.up),
                    new Color(0.28f, 0.96f, 1.00f), 0.35f, 3.2f, 0.22f);
                SpawnSparkBurst(hit.Point, new Color(1.00f, 0.68f, 0.22f), 14, speed: 18f);
            }
        }

        private void FirePlayerLaser()
        {
            if (_shipRoot == null || _worldRoot == null) return;
            Transform st = _shipRoot.transform;
            Vector3 shipFwd = st.forward.sqrMagnitude > 0.0001f ? st.forward.normalized : Vector3.forward;

            PlayableShipLaserStyle style = ResolveActivePlayerLaserStyle();
            float engagementRange = ResolvePlayerLaserEngagementRange(style);
            const float boltSpeed = 235f;
            float boltLife = Mathf.Clamp(engagementRange / boltSpeed, 1.75f, 9.0f);

            bool hasCrosshairRay = TryResolvePlayerCrosshairLaserRay(
                st,
                out Vector3 camOrigin,
                out Vector3 rayOrigin,
                out Vector3 aimDir);

            Vector3 convergePoint = rayOrigin + aimDir * engagementRange;
            bool hasConvergePoint = false;
            EnemyGuardShip laserLockedGuard = _lockedEnemy;
            int laserLockedSmIdx = _lockedSpaceMonsterIndex;
            int laserLockedFleetIdx = _lockedFleetHostileIndex;

            // 1. Alvo ativo unificado (trava manual [R], retícula ou acerto recente) antes da Mira IA
            if (ResolveUnifiedActiveTargetWorldPos(engagementRange, out Vector3 activePos, out Vector3 activeVel, out SpaceMissileTargetKind activeKind, out int activeIdx, out _))
            {
                if (activeKind == SpaceMissileTargetKind.Guard && activeIdx >= 0 && activeIdx < _enemyGuards.Count)
                {
                    laserLockedGuard = _enemyGuards[activeIdx];
                    laserLockedSmIdx = -1;
                    laserLockedFleetIdx = -1;
                }
                else if (activeKind == SpaceMissileTargetKind.SpaceMonster && activeIdx >= 0)
                {
                    laserLockedGuard = null;
                    laserLockedSmIdx = activeIdx;
                    laserLockedFleetIdx = -1;
                }
                else if (activeKind == SpaceMissileTargetKind.FleetHostile && activeIdx >= 0)
                {
                    laserLockedGuard = null;
                    laserLockedSmIdx = -1;
                    laserLockedFleetIdx = activeIdx;
                }

                Vector3 toTarget = activePos - st.position;
                float dist = toTarget.magnitude;
                if (dist > 1f && dist <= engagementRange)
                {
                    float leadSec = Mathf.Clamp(dist / boltSpeed, 0f, 1.35f);
                    Vector3 leadPos = activePos + activeVel * leadSec;
                    Vector3 toLead = leadPos - st.position;
                    float leadDist = toLead.magnitude;
                    bool shipAligned = leadDist > 0.1f && Vector3.Dot(shipFwd, toLead / leadDist) >= 0.94f;
                    bool crosshairAligned = false;
                    if (hasCrosshairRay)
                    {
                        Vector3 toFromCam = leadPos - camOrigin;
                        float camDist = toFromCam.magnitude;
                        if (camDist > 0.5f && Vector3.Dot(aimDir, toFromCam / camDist) >= 0.95f)
                            crosshairAligned = true;
                    }
                    if (shipAligned || crosshairAligned)
                    {
                        aimDir = leadDist > 0.1f ? (toLead / leadDist) : shipFwd;
                        convergePoint = leadPos;
                        hasConvergePoint = true;
                    }
                }
            }
            else if (CurrentTargetLock.HasTarget)
            {
                Vector3 toLead = CurrentTargetLock.LeadWorldPos - st.position;
                float dist = toLead.magnitude;
                if (dist > 1f && dist <= engagementRange && Vector3.Dot(shipFwd, toLead / dist) >= 0.95f)
                {
                    aimDir = toLead / dist;
                    convergePoint = CurrentTargetLock.LeadWorldPos;
                    hasConvergePoint = true;
                }
            }

            // 2. Com Mira IA ligada: assistência balística apenas se nenhum alvo ativo alinhou
            if (!hasConvergePoint
                && AiAimAssistEnabled
                && (CurrentTargetLock.TargetSource != SpaceTargetSource.CrosshairAim || CurrentTargetLock.TargetKind == SpaceMissileTargetKind.Guard))
            {
                float aiAssistRange = Mathf.Min(engagementRange * 0.65f, 900f);
                if (TryFindAiAimAssistTarget(aiAssistRange, 0.935f, out EnemyGuardShip aiGuard, out Vector3 aiLeadPos, out _))
                {
                    Vector3 toLead = aiLeadPos - st.position;
                    float aiDist = toLead.magnitude;
                    if (aiDist > 0.5f)
                    {
                        aimDir = Vector3.Slerp(shipFwd, toLead / aiDist, 0.96f).normalized;
                        convergePoint = st.position + aimDir * aiDist;
                        hasConvergePoint = true;
                        laserLockedGuard = aiGuard;
                        laserLockedSmIdx = -1;
                        laserLockedFleetIdx = -1;
                    }
                }
                else if (TryFindNearestSpaceMonsterForAiAim(st.position, shipFwd, Mathf.Min(aiAssistRange, SpaceMonsterTargetLockRange), 0.935f, out int aiSmIdx, out aiLeadPos, out _))
                {
                    Vector3 toLead = aiLeadPos - st.position;
                    float aiDist = toLead.magnitude;
                    if (aiDist > 0.5f)
                    {
                        aimDir = Vector3.Slerp(shipFwd, toLead / aiDist, 0.96f).normalized;
                        convergePoint = st.position + aimDir * aiDist;
                        hasConvergePoint = true;
                        laserLockedGuard = null;
                        laserLockedSmIdx = aiSmIdx;
                        laserLockedFleetIdx = -1;
                    }
                }
            }

            // 3. Fallback analítico pela retícula/eixo frontal até engagementRange
            if (!hasConvergePoint)
            {
                var centerHit = ResolveAnalyticalSpaceLaserHit(rayOrigin, aimDir, engagementRange);
                convergePoint = centerHit.DidHit ? centerHit.Point : (rayOrigin + aimDir * engagementRange);
            }

            float dmg = Mathf.Max(14f, CurrentStats.Attack * 0.95f * Mathf.Max(1f, ActiveUniqueSkills.BonusAttackMult));
            bool isCrit = ActiveUniqueSkills.ConsumeShieldPierceCrit()
                       || UnityEngine.Random.value < (CurrentStats.CritChance + ActiveUniqueSkills.BonusCritChance);
            if (isCrit) dmg *= 1.55f;

            // Dois canhões laser simétricos na proa/asas da nave ativa
            Vector3 rightOrigin = _rightLaserMuzzle != null ? _rightLaserMuzzle.position : (st.position + shipFwd * 3.35f + st.right * 1.35f);
            Vector3 leftOrigin = _leftLaserMuzzle != null ? _leftLaserMuzzle.position : (st.position + shipFwd * 3.35f - st.right * 1.35f);
            Vector3 rightDir = (convergePoint - rightOrigin).sqrMagnitude > 0.01f ? (convergePoint - rightOrigin).normalized : aimDir;
            Vector3 leftDir = (convergePoint - leftOrigin).sqrMagnitude > 0.01f ? (convergePoint - leftOrigin).normalized : aimDir;

            SpawnLaserBolt(rightOrigin, rightDir * boltSpeed, true, dmg, isMissile: false, isCrit: isCrit, locked: laserLockedGuard, lifeSecondsOverride: boltLife, lockedSpaceMonsterIndex: laserLockedSmIdx, lockedFleetHostileIndex: laserLockedFleetIdx);
            SpawnLaserBolt(leftOrigin, leftDir * boltSpeed, true, dmg, isMissile: false, isCrit: isCrit, locked: laserLockedGuard, lifeSecondsOverride: boltLife, lockedSpaceMonsterIndex: laserLockedSmIdx, lockedFleetHostileIndex: laserLockedFleetIdx);
            PlaySpaceLaserSoftSfx(isCrit ? 1.18f : 1.38f, 0.14f);
        }

        private void FireSinglePlayerMissile(int idx)
        {
            if (_shipRoot == null || _worldRoot == null) return;
            Transform st = _shipRoot.transform;
            float dmgPerMissile = Mathf.Max(38f, CurrentStats.Attack * 1.24f * Mathf.Max(1f, ActiveUniqueSkills.BonusAttackMult));
            bool isCrit = ActiveUniqueSkills.ConsumeShieldPierceCrit()
                       || UnityEngine.Random.value < (CurrentStats.CritChance + 0.10f + ActiveUniqueSkills.BonusCritChance);
            if (isCrit) dmgPerMissile *= 1.48f;

            // Destino único: todos os mísseis da salva vão ao alvo unificado resolvido (mira/trava/ativo)
            int swarmId = _missileSwarmSequence;
            EnemyGuardShip missileTarget = null;
            int explicitSmIdx = -1;
            int explicitFleetIdx = -1;

            SpaceMissileLockState missileLock = CombatState?.MissileLock;
            bool hasConfirmedMissileLock = missileLock != null && missileLock.IsLocked;
            bool hasUnifiedTarget = ResolveUnifiedMissileDestination(out missileTarget, out explicitSmIdx, out explicitFleetIdx);
            if (!hasUnifiedTarget && !hasConfirmedMissileLock)
            {
                if (AiAimAssistEnabled && TryFindAiAimAssistTarget(300f, 0.80f, out EnemyGuardShip assistEnemy, out _, out _))
                    missileTarget = assistEnemy;
                if (missileTarget == null)
                    missileTarget = FindAlternateAliveGuard(st.position, 320f, null, swarmId);
            }

            // Ejeção a frio (Cold-Launch) estilo Ace Combat / Macross: 3 baias com leque lateral/superior dramático
            Vector3[] offsets =
            {
                st.forward * 2.9f + st.up * 1.05f,
                st.forward * 2.2f + st.right * 2.75f + st.up * 0.35f,
                st.forward * 2.2f - st.right * 2.75f + st.up * 0.35f
            };
            float fanSign = (swarmId % 2 == 0) ? 1f : -1f;
            Vector3[] spreadDirs =
            {
                (st.forward * 0.72f + st.up * 0.62f + st.right * (fanSign * 0.24f)).normalized,
                (st.forward * 0.68f + st.right * 0.68f + st.up * 0.28f).normalized,
                (st.forward * 0.68f - st.right * 0.68f + st.up * 0.28f).normalized
            };
            int slot = Mathf.Clamp(idx, 0, offsets.Length - 1);
            Vector3 launchPos = st.position + offsets[slot];

            // Pulso frio ciano + micro anel de ejeção antes da ignição principal (0.24s)
            SpawnStarFlash(launchPos, new Color(0.45f, 0.96f, 1.00f), 2.35f, 0.16f, lightIntensity: 3.4f);
            SpawnSpaceShockwaveRing(launchPos, st.rotation, new Color(0.32f, 0.90f, 1.00f), 0.28f, 2.2f, 0.18f);
            SpawnLaserBolt(
                launchPos,
                spreadDirs[slot] * 42f,
                true,
                dmgPerMissile,
                isMissile: true,
                isCrit: isCrit,
                locked: missileTarget,
                lockedSpaceMonsterIndex: explicitSmIdx,
                lockedFleetHostileIndex: explicitFleetIdx);
            PlayMissileLaunchSfx();
        }

        private EnemyGuardShip FindAlternateAliveGuard(Vector3 fromPos, float maxRange, EnemyGuardShip exclude, int seed)
        {
            float maxSqr = maxRange * maxRange;
            var candidates = new List<EnemyGuardShip>(4);
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g == null || !g.IsAlive || g.Root == null || g == exclude) continue;
                if ((g.Root.position - fromPos).sqrMagnitude <= maxSqr)
                    candidates.Add(g);
            }
            if (candidates.Count == 0) return null;
            return candidates[Mathf.Abs(seed) % candidates.Count];
        }

        private void FireEnemyLaser(
            Vector3 origin,
            Vector3 direction,
            float damage = 11f,
            EnemyGuardShip sourceGuard = null,
            float speed = 138f,
            float lifeSeconds = 1.75f,
            bool isAmber = false)
        {
            Color flashColor = isAmber ? new Color(1.00f, 0.52f, 0.16f) : new Color(1.00f, 0.24f, 0.16f);
            SpawnStarFlash(origin, flashColor, 1.65f, 0.12f, 0f);
            SpawnLaserBolt(
                origin,
                direction.normalized * speed,
                false,
                damage,
                isMissile: false,
                isCrit: false,
                locked: null,
                sourceGuard: sourceGuard,
                lifeSecondsOverride: lifeSeconds,
                isAmberPlasma: isAmber);
        }

        private void SpawnLaserBolt(
            Vector3 worldPos,
            Vector3 velocity,
            bool fromPlayer,
            float damage,
            bool isMissile,
            bool isCrit,
            EnemyGuardShip locked,
            EnemyGuardShip sourceGuard = null,
            float lifeSecondsOverride = -1f,
            bool isAmberPlasma = false,
            int lockedSpaceMonsterIndex = -1,
            int lockedFleetHostileIndex = -1)
        {
            if (_worldRoot == null) return;

            var boltRoot = new GameObject(fromPlayer ? (isMissile ? "PlayerHomingMissile" : "PlayerLaserBolt") : "EnemyLaserBolt");
            boltRoot.transform.SetParent(_worldRoot, true);
            boltRoot.transform.position = worldPos;
            Vector3 safeDir = velocity.sqrMagnitude > 0.001f ? velocity.normalized : Vector3.forward;
            boltRoot.transform.rotation = Quaternion.LookRotation(safeDir, Vector3.up);

            Transform spinVisualRoot = null;
            Transform cometTailRoot = null;
            Light nozzleLight = null;
            int swarmIdx = 0;
            int fleetIdx = -1;
            int smIdx = -1;

            float resolvedLifeSeconds = lifeSecondsOverride;
            if (isMissile)
            {
                swarmIdx = _missileSwarmSequence++;
                if (lockedSpaceMonsterIndex >= 0)
                    smIdx = lockedSpaceMonsterIndex;
                else if (lockedFleetHostileIndex >= 0)
                    fleetIdx = lockedFleetHostileIndex;
                if (!TryBuildReal3DMissileWith4LayerCometTail(boltRoot.transform, out spinVisualRoot, out cometTailRoot, out nozzleLight))
                {
                    BuildSculptedMissileAndCometTail(boltRoot.transform, out spinVisualRoot, out cometTailRoot);
                }
                resolvedLifeSeconds = 7.2f;
            }
            else
            {
                Color outerColor;
                Color coreColor;
                float widthScale = 1f;
                if (fromPlayer)
                {
                    PlayableShipLaserStyle shipStyle = ResolveActivePlayerLaserStyle();
                    Color stylePrimary = shipStyle != null
                        ? new Color(shipStyle.PrimaryR, shipStyle.PrimaryG, shipStyle.PrimaryB, 1f)
                        : new Color(0.14f, 0.94f, 1.00f, 1f);
                    if (stylePrimary.r + stylePrimary.g + stylePrimary.b <= 0.05f)
                        stylePrimary = new Color(0.14f, 0.94f, 1.00f, 1f);

                    Color styleCrit = shipStyle != null
                        ? new Color(shipStyle.CritR, shipStyle.CritG, shipStyle.CritB, 1f)
                        : new Color(1.00f, 0.88f, 0.30f, 1f);
                    if (styleCrit.r + styleCrit.g + styleCrit.b <= 0.05f)
                        styleCrit = new Color(1.00f, 0.88f, 0.30f, 1f);

                    Color styleCore = shipStyle != null
                        ? new Color(shipStyle.CoreR, shipStyle.CoreG, shipStyle.CoreB, 1f)
                        : Color.Lerp(stylePrimary, Color.white, 0.78f);
                    if (styleCore.r + styleCore.g + styleCore.b <= 0.05f)
                        styleCore = Color.Lerp(stylePrimary, Color.white, 0.78f);

                    outerColor = isCrit ? styleCrit : stylePrimary;
                    coreColor = isCrit
                        ? Color.Lerp(styleCrit, Color.white, 0.65f)
                        : Color.Lerp(styleCore, Color.white, 0.55f);
                    if (shipStyle != null && shipStyle.CoreWidth > 0.05f)
                        widthScale = Mathf.Clamp(shipStyle.CoreWidth / 0.50f, 0.75f, 1.75f);

                    if (resolvedLifeSeconds <= 0f)
                    {
                        float speed = Mathf.Max(60f, velocity.magnitude);
                        resolvedLifeSeconds = Mathf.Clamp(ResolvePlayerLaserEngagementRange(shipStyle) / speed, 1.75f, 9.0f);
                    }
                }
                else
                {
                    outerColor = isAmberPlasma ? new Color(1.00f, 0.44f, 0.14f) : new Color(1.00f, 0.20f, 0.16f);
                    coreColor = Color.Lerp(outerColor, Color.white, 0.78f);
                    if (resolvedLifeSeconds <= 0f)
                        resolvedLifeSeconds = 1.75f;
                }

                // Núcleo branco-quente + envelope aditivo (dual-core plasma bolt procedural AAA sem primitivas)
                Mesh boltMesh = GetOrCreateCachedLaserBoltMesh();
                var coreGo = CreateMeshVisualObject("LaserBoltCore", boltRoot.transform, boltMesh);
                coreGo.transform.localRotation = Quaternion.identity;
                coreGo.transform.localScale = fromPlayer
                    ? new Vector3(0.28f * widthScale, 0.28f * widthScale, 2.05f)
                    : new Vector3(0.58f, 0.58f, 4.20f);
                ApplyAdditiveGlowMat(coreGo.GetComponent<MeshRenderer>(), coreColor, fromPlayer ? 3.6f : 4.2f);

                var sheathGo = CreateMeshVisualObject("LaserBoltSheath", boltRoot.transform, boltMesh);
                sheathGo.transform.localRotation = Quaternion.identity;
                sheathGo.transform.localScale = fromPlayer
                    ? new Vector3(0.64f * widthScale, 0.64f * widthScale, 2.45f)
                    : new Vector3(1.25f, 1.25f, 5.20f);
                ApplyAdditiveGlowMat(sheathGo.GetComponent<MeshRenderer>(), new Color(outerColor.r, outerColor.g, outerColor.b, fromPlayer ? 0.55f : 0.70f), fromPlayer ? 2.4f : 3.0f);

                var tr = boltRoot.AddComponent<TrailRenderer>();
                tr.time = fromPlayer ? 0.14f : 0.24f;
                tr.minVertexDistance = 0.20f;
                tr.startWidth = fromPlayer ? (0.26f * widthScale) : 0.52f;
                tr.endWidth = 0.02f;
                tr.material = _additiveTrailMat ?? _lineMat;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.startColor = new Color(outerColor.r, outerColor.g, outerColor.b, 0.92f);
                tr.endColor = new Color(outerColor.r, outerColor.g, outerColor.b, 0f);
            }

            Vector3 shipRight = _shipRoot != null ? _shipRoot.transform.right : boltRoot.transform.right;
            Vector3 shipUp = _shipRoot != null ? _shipRoot.transform.up : boltRoot.transform.up;
            _activeLasers.Add(new SpaceLaserBolt
            {
                Go = boltRoot,
                SpinVisualRoot = spinVisualRoot,
                CometTailRoot = cometTailRoot,
                NozzleLight = nozzleLight,
                Velocity = velocity,
                LaunchRight = shipRight,
                LaunchUp = shipUp,
                LifeRemaining = resolvedLifeSeconds,
                Age = 0f,
                WeavePhase = (swarmIdx * 1.6180339f) * Mathf.PI,
                WeaveSign = (swarmIdx % 2 == 0) ? 1f : -1f,
                WeaveAmp = 0.26f + (swarmIdx % 3) * 0.07f,
                IgnitionDone = false,
                FromPlayer = fromPlayer,
                IsHomingMissile = isMissile,
                IsCrit = isCrit,
                Damage = damage,
                LockedTarget = locked,
                SourceGuard = sourceGuard,
                LockedFleetHostileIndex = fleetIdx,
                LockedSpaceMonsterIndex = smIdx
            });
        }

        private void EnsureSculptedMissileAssets()
        {
            if (_missileHullMesh == null)
            {
                _missileHullMesh = BuildLatheAlongZ("SculptedMissileHull", 16, new[]
                {
                    new Vector2(-1.46f, 0.14f),
                    new Vector2(-1.32f, 0.22f),
                    new Vector2(-1.05f, 0.28f),
                    new Vector2( 0.82f, 0.28f),
                    new Vector2( 1.00f, 0.245f)
                });
            }

            if (_missileWarheadMesh == null)
            {
                _missileWarheadMesh = BuildLatheAlongZ("SculptedMissileWarhead", 16, new[]
                {
                    new Vector2(0.98f, 0.255f),
                    new Vector2(1.18f, 0.232f),
                    new Vector2(1.38f, 0.175f),
                    new Vector2(1.56f, 0.095f),
                    new Vector2(1.74f, 0.012f)
                });
            }

            if (_missileBandMesh == null)
            {
                _missileBandMesh = BuildLatheAlongZ("SculptedMissileSeekerBand", 16, new[]
                {
                    new Vector2(0.84f, 0.296f),
                    new Vector2(0.99f, 0.296f)
                });
            }

            if (_missileNozzleMesh == null)
            {
                _missileNozzleMesh = BuildLatheAlongZ("SculptedMissileNozzle", 16, new[]
                {
                    new Vector2(-1.62f, 0.22f),
                    new Vector2(-1.46f, 0.145f),
                    new Vector2(-1.34f, 0.19f)
                });
            }

            if (_missileFinsMesh == null)
            {
                _missileFinsMesh = BuildMissileCruciformFinsMesh();
            }

            if (_missileFlameConeMesh == null)
            {
                _missileFlameConeMesh = BuildVolumetricFlameConeMesh();
            }

            if (_cometGlowTex == null)
            {
                _cometGlowTex = BuildSoftRadialCometGlowTexture(64);
            }

            if (_cometNoiseTex == null)
            {
                _cometNoiseTex = BuildCometTurbulenceNoiseTexture(64);
            }

            if (_missileHullMat == null)
            {
                Shader lit = _litTemplate != null ? _litTemplate.shader
                    : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                if (lit != null)
                {
                    _missileHullMat = new Material(lit);
                    if (_missileHullMat.HasProperty("_BaseColor")) _missileHullMat.SetColor("_BaseColor", new Color(0.90f, 0.93f, 0.98f, 1f));
                    if (_missileHullMat.HasProperty("_Metallic")) _missileHullMat.SetFloat("_Metallic", 0.62f);
                    if (_missileHullMat.HasProperty("_Smoothness")) _missileHullMat.SetFloat("_Smoothness", 0.78f);
                    _missileHullMat.EnableKeyword("_EMISSION");
                    if (_missileHullMat.HasProperty("_EmissionColor")) _missileHullMat.SetColor("_EmissionColor", new Color(0.10f, 0.14f, 0.20f));

                    _missileWarheadMat = new Material(lit);
                    if (_missileWarheadMat.HasProperty("_BaseColor")) _missileWarheadMat.SetColor("_BaseColor", new Color(0.96f, 0.32f, 0.08f, 1f));
                    if (_missileWarheadMat.HasProperty("_Metallic")) _missileWarheadMat.SetFloat("_Metallic", 0.55f);
                    if (_missileWarheadMat.HasProperty("_Smoothness")) _missileWarheadMat.SetFloat("_Smoothness", 0.82f);
                    _missileWarheadMat.EnableKeyword("_EMISSION");
                    if (_missileWarheadMat.HasProperty("_EmissionColor")) _missileWarheadMat.SetColor("_EmissionColor", new Color(0.85f, 0.26f, 0.05f));

                    _missileFinMat = new Material(lit);
                    if (_missileFinMat.HasProperty("_BaseColor")) _missileFinMat.SetColor("_BaseColor", new Color(0.22f, 0.26f, 0.34f, 1f));
                    if (_missileFinMat.HasProperty("_Metallic")) _missileFinMat.SetFloat("_Metallic", 0.82f);
                    if (_missileFinMat.HasProperty("_Smoothness")) _missileFinMat.SetFloat("_Smoothness", 0.74f);
                    _missileFinMat.EnableKeyword("_EMISSION");
                    if (_missileFinMat.HasProperty("_EmissionColor")) _missileFinMat.SetColor("_EmissionColor", new Color(0.18f, 0.12f, 0.04f));
                }
            }

            if (_missileFlameOuterMat == null)
            {
                Shader plumeShader = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceThrusterPlume")
                    ?? Shader.Find("PlanetDiscover/VFX/SpaceThrusterPlume");
                if (plumeShader != null)
                {
                    _missileFlameOuterMat = new Material(plumeShader);
                    _missileFlameOuterMat.SetTexture("_NoiseTex", _cometNoiseTex);
                    _missileFlameOuterMat.SetColor("_CoreColor", new Color(4.2f, 3.6f, 2.0f, 1f));
                    _missileFlameOuterMat.SetColor("_OuterColor", new Color(3.2f, 0.92f, 0.12f, 1f));
                    _missileFlameOuterMat.SetColor("_BoostColor", new Color(2.8f, 0.34f, 0.04f, 1f));
                    _missileFlameOuterMat.SetFloat("_Throttle", 1.15f);
                    _missileFlameOuterMat.SetFloat("_BoostBlend", 0.32f);
                    _missileFlameOuterMat.SetFloat("_ScrollSpeed", 9.0f);
                    _missileFlameOuterMat.SetFloat("_MachCount", 3.5f);
                    _missileFlameOuterMat.SetFloat("_FresnelPower", 1.85f);
                    _missileFlameOuterMat.SetFloat("_Alpha", 0.95f);

                    _missileFlameCoreMat = new Material(plumeShader);
                    _missileFlameCoreMat.SetTexture("_NoiseTex", _cometNoiseTex);
                    _missileFlameCoreMat.SetColor("_CoreColor", new Color(4.6f, 4.2f, 3.0f, 1f));
                    _missileFlameCoreMat.SetColor("_OuterColor", new Color(3.8f, 1.95f, 0.45f, 1f));
                    _missileFlameCoreMat.SetColor("_BoostColor", new Color(3.6f, 1.25f, 0.20f, 1f));
                    _missileFlameCoreMat.SetFloat("_Throttle", 1.25f);
                    _missileFlameCoreMat.SetFloat("_BoostBlend", 0.15f);
                    _missileFlameCoreMat.SetFloat("_ScrollSpeed", 11.5f);
                    _missileFlameCoreMat.SetFloat("_MachCount", 4.5f);
                    _missileFlameCoreMat.SetFloat("_FresnelPower", 1.45f);
                    _missileFlameCoreMat.SetFloat("_Alpha", 1.0f);
                }
            }

            if (_cometTrailCoreMat == null)
            {
                Shader cosmicSh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle")
                               ?? Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");
                if (cosmicSh != null)
                {
                    _cometTrailCoreMat = new Material(cosmicSh) { name = "Mat_MissilePlasmaCoreRibbon" };
                    _cometTrailCoreMat.SetFloat("_Mode", 2f); // Flowing Dual-Core Plasma Ribbon
                    _cometTrailCoreMat.SetFloat("_UseTex", 0f);
                    _cometTrailCoreMat.SetFloat("_CoreBoost", 2.15f);
                    _cometTrailCoreMat.SetFloat("_FlowSpeed", 6.2f);
                    _cometTrailCoreMat.SetFloat("_Softness", 2.2f);
                    _cometTrailCoreMat.SetColor("_TintColor", new Color(0.76f, 0.96f, 1.00f, 0.96f));
                    _cometTrailCoreMat.renderQueue = (int)RenderQueue.Transparent + 26;

                    _cometTrailHazeMat = new Material(cosmicSh) { name = "Mat_MissileIonHazeRibbon" };
                    _cometTrailHazeMat.SetFloat("_Mode", 2f);
                    _cometTrailHazeMat.SetFloat("_UseTex", 0f);
                    _cometTrailHazeMat.SetFloat("_CoreBoost", 1.15f);
                    _cometTrailHazeMat.SetFloat("_FlowSpeed", 4.4f);
                    _cometTrailHazeMat.SetFloat("_Softness", 2.5f);
                    _cometTrailHazeMat.SetColor("_TintColor", new Color(0.32f, 0.62f, 1.00f, 0.34f));
                    _cometTrailHazeMat.renderQueue = (int)RenderQueue.Transparent + 24;

                    _cometSparkMat = new Material(cosmicSh) { name = "Mat_MissileIonPlasmaNeedles" };
                    _cometSparkMat.SetFloat("_Mode", 1f); // Silky PlasmaNeedle (ZERO square edges!)
                    _cometSparkMat.SetFloat("_UseTex", 0f);
                    _cometSparkMat.SetFloat("_CoreBoost", 2.35f);
                    _cometSparkMat.SetFloat("_Softness", 2.0f);
                    _cometSparkMat.SetColor("_TintColor", new Color(1.00f, 0.96f, 0.92f, 1.00f));
                    _cometSparkMat.renderQueue = (int)RenderQueue.Transparent + 28;
                }
                else
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
                    if (sh != null)
                    {
                        _cometTrailCoreMat = CreateAdditiveCometParticleMat(sh, _cometGlowTex, 26);
                        _cometTrailHazeMat = CreateAdditiveCometParticleMat(sh, _cometGlowTex, 24);
                        _cometSparkMat = CreateAdditiveCometParticleMat(sh, _cometGlowTex, 28);
                    }
                }
            }
        }

        private static Material CreateAdditiveCometParticleMat(Shader sh, Texture2D tex, int queueOffset)
        {
            var mat = new Material(sh);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            return mat;
        }

        private void BuildSculptedMissileAndCometTail(Transform boltRoot, out Transform spinVisualRoot, out Transform cometTailRoot)
        {
            EnsureSculptedMissileAssets();

            // 1. Corpo 3D esculpido do Míssil (fuselagem branca-titânio, ogiva solar-carmesim, anel guiado e 8 aletas!)
            var visualGo = new GameObject("SculptedMissileBody");
            visualGo.transform.SetParent(boltRoot, false);
            spinVisualRoot = visualGo.transform;

            AddMissileMeshPart(visualGo.transform, "MissileHull", _missileHullMesh, _missileHullMat);
            AddMissileMeshPart(visualGo.transform, "MissileWarhead", _missileWarheadMesh, _missileWarheadMat);
            AddMissileMeshPart(visualGo.transform, "MissileFins", _missileFinsMesh, _missileFinMat);
            AddMissileMeshPart(visualGo.transform, "MissileNozzle", _missileNozzleMesh, _missileFinMat);

            var bandRenderer = AddMissileMeshPart(visualGo.transform, "MissileSeekerBand", _missileBandMesh, null);
            ApplyAdditiveGlowMat(bandRenderer, new Color(0.42f, 0.96f, 1.00f, 0.95f), 2.8f);

            // 2. Pluma Volumétrica de Fogo na Turbina Traseira (shader VFX_SpaceThrusterPlume em tons ciano-ouro)
            var plumeHost = new GameObject("MissileCometFlamePlume");
            plumeHost.transform.SetParent(boltRoot, false);
            plumeHost.transform.localPosition = new Vector3(0f, 0f, -1.54f);
            plumeHost.transform.localRotation = Quaternion.FromToRotation(Vector3.down, Vector3.back);

            var outerFlame = AddMissileMeshPart(plumeHost.transform, "OuterFirePlume", _missileFlameConeMesh, _missileFlameOuterMat);
            outerFlame.transform.localScale = new Vector3(0.34f, 3.85f, 0.34f);
            if (_missileFlameOuterMat == null)
                ApplyAdditiveGlowMat(outerFlame, new Color(0.28f, 0.86f, 1.00f, 0.72f), 2.8f);

            var innerFlame = AddMissileMeshPart(plumeHost.transform, "InnerHotCore", _missileFlameConeMesh, _missileFlameCoreMat);
            innerFlame.transform.localScale = new Vector3(0.18f, 2.45f, 0.18f);
            if (_missileFlameCoreMat == null)
                ApplyAdditiveGlowMat(innerFlame, new Color(0.92f, 0.98f, 1.00f, 0.92f), 3.6f);

            var nozzleLightGo = new GameObject("MissileFlameLight");
            nozzleLightGo.transform.SetParent(boltRoot, false);
            nozzleLightGo.transform.localPosition = new Vector3(0f, 0f, -1.75f);
            var nLight = nozzleLightGo.AddComponent<Light>();
            nLight.type = LightType.Point;
            nLight.color = new Color(0.42f, 0.90f, 1.00f);
            nLight.range = 10.5f;
            nLight.intensity = 2.2f;
            nLight.shadows = LightShadows.None;

            // 3. Cauda de Plasma destacável (fica visível no espaço e evapora suavemente após impacto)
            var tailGo = new GameObject("MissileCometTailRoot");
            tailGo.transform.SetParent(boltRoot, false);
            tailGo.transform.localPosition = new Vector3(0f, 0f, -1.58f);
            cometTailRoot = tailGo.transform;

            var coreTrail = tailGo.AddComponent<TrailRenderer>();
            coreTrail.time = 1.40f;
            coreTrail.minVertexDistance = 0.12f;
            coreTrail.numCornerVertices = 6;
            coreTrail.numCapVertices = 4;
            coreTrail.material = _cometTrailCoreMat ?? _additiveTrailMat ?? _lineMat;
            coreTrail.shadowCastingMode = ShadowCastingMode.Off;
            coreTrail.receiveShadows = false;
            coreTrail.widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.44f),
                new Keyframe(0.20f, 0.30f),
                new Keyframe(0.58f, 0.11f),
                new Keyframe(1.00f, 0.00f));
            var coreGrad = new Gradient();
            coreGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.86f, 1.00f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(0.28f, 0.90f, 1.00f), 0.18f),
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.28f), 0.46f),
                    new GradientColorKey(new Color(0.32f, 0.44f, 0.96f), 0.76f),
                    new GradientColorKey(new Color(0.18f, 0.10f, 0.48f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(0.78f, 0.24f),
                    new GradientAlphaKey(0.34f, 0.64f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            coreTrail.colorGradient = coreGrad;

            var hazeGo = new GameObject("CometFireHazeRibbon");
            hazeGo.transform.SetParent(tailGo.transform, false);
            hazeGo.transform.localPosition = Vector3.zero;
            var hazeTrail = hazeGo.AddComponent<TrailRenderer>();
            hazeTrail.time = 1.85f;
            hazeTrail.minVertexDistance = 0.16f;
            hazeTrail.numCornerVertices = 5;
            hazeTrail.numCapVertices = 3;
            hazeTrail.material = _cometTrailHazeMat ?? _additiveTrailMat ?? _lineMat;
            hazeTrail.shadowCastingMode = ShadowCastingMode.Off;
            hazeTrail.receiveShadows = false;
            hazeTrail.widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.34f),
                new Keyframe(0.32f, 0.54f),
                new Keyframe(0.74f, 0.24f),
                new Keyframe(1.00f, 0.00f));
            var hazeGrad = new Gradient();
            hazeGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.24f, 0.72f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(0.26f, 0.36f, 0.92f), 0.45f),
                    new GradientColorKey(new Color(0.18f, 0.08f, 0.44f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.28f, 0.00f),
                    new GradientAlphaKey(0.16f, 0.48f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            hazeTrail.colorGradient = hazeGrad;

            var sparksGo = new GameObject("CometFireEmbers");
            sparksGo.transform.SetParent(tailGo.transform, false);
            sparksGo.transform.localPosition = Vector3.zero;
            var ps = sparksGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.24f);
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.56f, 0.98f, 1.00f, 0.95f),
                new Color(1.00f, 0.78f, 0.28f, 0.92f));

            var emission = ps.emission;
            emission.rateOverTime = 48f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.20f;
            shape.rotation = new Vector3(0f, 180f, 0f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var sparkGrad = new Gradient();
            sparkGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.84f, 1.00f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.28f), 0.34f),
                    new GradientColorKey(new Color(0.32f, 0.62f, 1.00f), 0.74f),
                    new GradientColorKey(new Color(0.18f, 0.14f, 0.56f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0.00f),
                    new GradientAlphaKey(0.68f, 0.42f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(sparkGrad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 1.00f),
                new Keyframe(0.50f, 0.58f),
                new Keyframe(1.00f, 0.02f)));

            var psr = sparksGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.velocityScale = 0.045f;
                psr.lengthScale = 2.6f;
                psr.sharedMaterial = _cometSparkMat ?? _cometTrailCoreMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }

        private static MeshRenderer AddMissileMeshPart(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (mat != null) mr.sharedMaterial = mat;
            return mr;
        }

        private static Mesh BuildLatheAlongZ(string name, int segments, Vector2[] zAndRadius)
        {
            int rings = zAndRadius.Length;
            var verts = new Vector3[rings * (segments + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>((rings - 1) * segments * 6);

            for (int r = 0; r < rings; r++)
            {
                float z = zAndRadius[r].x;
                float rad = zAndRadius[r].y;
                float v = rings > 1 ? r / (float)(rings - 1) : 0f;
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float a = u * Mathf.PI * 2f;
                    int idx = r * (segments + 1) + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, z);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                int r0 = r * (segments + 1);
                int r1 = (r + 1) * (segments + 1);
                for (int s = 0; s < segments; s++)
                {
                    tris.Add(r0 + s);
                    tris.Add(r0 + s + 1);
                    tris.Add(r1 + s);

                    tris.Add(r0 + s + 1);
                    tris.Add(r1 + s + 1);
                    tris.Add(r1 + s);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildMissileCruciformFinsMesh()
        {
            var verts = new List<Vector3>(192);
            var tris = new List<int>(288);

            // 4 grandes aletas delta traseiras + 4 micro-canards frontais de manobra (0°, 90°, 180°, 270°)
            for (int i = 0; i < 4; i++)
            {
                float deg = i * 90f + 45f;
                AddSweptMissileBlade(verts, tris, deg, -0.52f, -1.44f, -1.16f, -1.56f, 0.22f, 0.84f, 0.022f);
                AddSweptMissileBlade(verts, tris, deg,  0.76f,  0.46f,  0.58f,  0.40f, 0.24f, 0.48f, 0.016f);
            }

            var mesh = new Mesh { name = "SculptedMissileFins" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddSweptMissileBlade(
            List<Vector3> verts, List<int> tris,
            float angleDeg,
            float zRootFront, float zRootRear,
            float zTipFront, float zTipRear,
            float innerR, float outerR, float halfThick)
        {
            Quaternion rot = Quaternion.Euler(0f, 0f, angleDeg);
            Vector3 rfL = rot * new Vector3(innerR, -halfThick, zRootFront);
            Vector3 rfR = rot * new Vector3(innerR,  halfThick, zRootFront);
            Vector3 rrL = rot * new Vector3(innerR, -halfThick, zRootRear);
            Vector3 rrR = rot * new Vector3(innerR,  halfThick, zRootRear);
            Vector3 tfL = rot * new Vector3(outerR, -halfThick * 0.45f, zTipFront);
            Vector3 tfR = rot * new Vector3(outerR,  halfThick * 0.45f, zTipFront);
            Vector3 trL = rot * new Vector3(outerR, -halfThick * 0.45f, zTipRear);
            Vector3 trR = rot * new Vector3(outerR,  halfThick * 0.45f, zTipRear);

            AddFlatQuad(verts, tris, rfL, tfL, trL, rrL); // face -Y
            AddFlatQuad(verts, tris, rfR, rrR, trR, tfR); // face +Y
            AddFlatQuad(verts, tris, rfL, rfR, tfR, tfL); // bordo de ataque
            AddFlatQuad(verts, tris, rrR, rrL, trL, trR); // bordo de fuga
            AddFlatQuad(verts, tris, tfL, tfR, trR, trL); // ponta da aleta
        }

        private static void AddFlatQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static Mesh BuildVolumetricFlameConeMesh()
        {
            // Eixo -Y (y = 0 na boca da turbina -> y = -1 na ponta da chama) com uv.y 0..1 para VFX_SpaceThrusterPlume
            const int segs = 16;
            Vector2[] yAndRadius =
            {
                new Vector2( 0.00f, 0.46f),
                new Vector2(-0.14f, 0.72f),
                new Vector2(-0.42f, 0.60f),
                new Vector2(-0.74f, 0.34f),
                new Vector2(-1.00f, 0.04f)
            };
            int rings = yAndRadius.Length;
            var verts = new Vector3[rings * (segs + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>((rings - 1) * segs * 6);

            for (int r = 0; r < rings; r++)
            {
                float y = yAndRadius[r].x;
                float rad = yAndRadius[r].y;
                float v = -y;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    int idx = r * (segs + 1) + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                int r0 = r * (segs + 1);
                int r1 = (r + 1) * (segs + 1);
                for (int s = 0; s < segs; s++)
                {
                    tris.Add(r0 + s);
                    tris.Add(r1 + s);
                    tris.Add(r0 + s + 1);

                    tris.Add(r0 + s + 1);
                    tris.Add(r1 + s);
                    tris.Add(r1 + s + 1);
                }
            }

            var mesh = new Mesh { name = "MissileCometFlameCone" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D BuildSoftRadialCometGlowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CometSoftGlowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            float inv = 1f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float dy = (y * inv - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x * inv - 0.5f) * 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildCometTurbulenceNoiseTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CometFlameNoiseTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;
                    float v = y * inv;
                    float n = Mathf.PerlinNoise(u * 6f, v * 6f) * 0.65f
                            + Mathf.PerlinNoise(u * 12f + 17.3f, v * 12f + 9.1f) * 0.35f;
                    px[y * size + x] = new Color(n, n, n, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private void ReleaseBoltWithCometTail(SpaceLaserBolt bolt)
        {
            if (bolt == null) return;
            if (bolt.IsHomingMissile && bolt.CometTailRoot != null && _worldRoot != null)
            {
                // Destaca a cauda de cometa para ela continuar visível suavemente no espaço e sumir sozinha!
                bolt.CometTailRoot.SetParent(_worldRoot, true);
                var trails = bolt.CometTailRoot.GetComponentsInChildren<TrailRenderer>(true);
                for (int t = 0; t < trails.Length; t++)
                    trails[t].emitting = false;
                var systems = bolt.CometTailRoot.GetComponentsInChildren<ParticleSystem>(true);
                for (int p = 0; p < systems.Length; p++)
                    systems[p].Stop(true, ParticleSystemStopBehavior.StopEmitting);

                _lingeringCometTails.Add(new LingeringCometTail
                {
                    Go = bolt.CometTailRoot.gameObject,
                    TimeRemaining = 2.4f
                });
                bolt.CometTailRoot = null;
            }
            if (bolt.Go != null)
                SafeDestroy(bolt.Go);
        }

        private readonly Dictionary<long, Material> _boltGlowMatCache = new Dictionary<long, Material>();

        private void ApplyAdditiveGlowMat(MeshRenderer mr, Color col, float mult)
        {
            if (mr == null) return;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            long rKey = (long)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f), 0, 255);
            long gKey = (long)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f), 0, 255);
            long bKey = (long)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f), 0, 255);
            long aKey = (long)Mathf.Clamp(Mathf.RoundToInt(col.a * 255f), 0, 255);
            long multKey = (long)Mathf.Clamp(Mathf.RoundToInt(mult * 20f), 0, 255);
            long key = (rKey << 32) | (gKey << 24) | (bKey << 16) | (aKey << 8) | multKey;
            if (!_boltGlowMatCache.TryGetValue(key, out var mat) || mat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sh == null || !sh.isSupported || string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal))
                    sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null || !sh.isSupported || string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal))
                    sh = _litTemplate?.shader;
                if (sh == null || !sh.isSupported || string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal))
                    return;
                mat = new Material(sh) { hideFlags = HideFlags.DontSave };
                Color hdr = new Color(col.r * mult, col.g * mult, col.b * mult, col.a);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.SetShaderPassEnabled("DepthOnly", false);
                mat.SetShaderPassEnabled("SHADOWCASTER", false);
                mat.renderQueue = (int)RenderQueue.Transparent + 22;
                _boltGlowMatCache[key] = mat;
            }
            mr.sharedMaterial = mat;
        }

        private Transform FindNearestAliveEnemy(Vector3 fromPos, float maxRange)
        {
            var g = FindNearestAliveGuard(fromPos, maxRange);
            return g != null ? g.Root : null;
        }

        private EnemyGuardShip FindNearestAliveGuard(Vector3 fromPos, float maxRange)
        {
            EnemyGuardShip best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g == null || !g.IsAlive || g.Root == null) continue;
                float sqr = (g.Root.position - fromPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = g;
                }
            }
            return best;
        }

        internal EnemyGuardShip FindNearestAliveEnemyGuard(Vector3 localPos, float maxDist)
        {
            return FindNearestAliveGuard(SpaceOriginOffset + localPos, maxDist);
        }

        private bool FindNearestAliveAlliedAgentWorld(
            Vector3 fromWorldPos,
            float maxRange,
            out int bestIndex,
            out Vector3 bestWorldPos,
            out float bestDist)
        {
            bestIndex = -1;
            bestWorldPos = Vector3.zero;
            bestDist = maxRange;
            if (_fleetEngine == null || _fleetEngine.AliveAlliedCount <= 0)
                return false;

            float bestSqr = maxRange * maxRange;
            int agentCount = _fleetEngine.AgentCount;
            for (int i = 0; i < agentCount; i++)
            {
                if (!_fleetEngine.TryGetAgentPositionAndFaction(i, out CosmicVec3 pos, out SpaceFleetFaction faction, out bool alive))
                    continue;
                if (!alive || faction != SpaceFleetFaction.AlliedAnu)
                    continue;

                Vector3 worldPos = SpaceOriginOffset + new Vector3(pos.X, pos.Y, pos.Z);
                float sqr = (worldPos - fromWorldPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestIndex = i;
                    bestWorldPos = worldPos;
                }
            }

            if (bestIndex < 0) return false;
            bestDist = Mathf.Sqrt(bestSqr);
            return true;
        }

        private static float DistSqPointToSegment(Vector3 segA, Vector3 segB, Vector3 point)
        {
            Vector3 ab = segB - segA;
            float abSqr = ab.sqrMagnitude;
            if (abSqr <= 0.0001f)
                return (point - segA).sqrMagnitude;
            float t = Mathf.Clamp01(Vector3.Dot(point - segA, ab) / abSqr);
            Vector3 closest = segA + ab * t;
            return (point - closest).sqrMagnitude;
        }

        private bool TryResolveMissileTargetKinematics(
            SpaceLaserBolt bolt,
            Vector3 curPos,
            out Vector3 targetPos,
            out Vector3 targetVel)
        {
            // (a) Guarda explicitamente travado
            if (bolt.LockedTarget != null)
            {
                if (bolt.LockedTarget.IsAlive && bolt.LockedTarget.Root != null)
                {
                    targetPos = bolt.LockedTarget.Root.position;
                    targetVel = bolt.LockedTarget.Velocity;
                    return true;
                }
                bolt.LockedTarget = null;
            }

            // (b) Monstro Espacial Cosmico explicitamente travado
            if (bolt.LockedSpaceMonsterIndex >= 0)
            {
                if (TryResolveSpaceMonsterKinematics(bolt.LockedSpaceMonsterIndex, out targetPos, out targetVel))
                    return true;
                bolt.LockedSpaceMonsterIndex = -1;
            }

            // (c) Frota hostil Arconte explicitamente travada
            if (bolt.LockedFleetHostileIndex >= 0)
            {
                if (_fleetEngine != null)
                {
                    var agents = _fleetEngine.CurrentAgents;
                    int count = _fleetEngine.AgentCount;
                    int idx = bolt.LockedFleetHostileIndex;
                    if (agents != null && idx < count && idx < agents.Length && agents[idx].Alive != 0 && agents[idx].Faction == SpaceFleetFaction.HostileArchon)
                    {
                        var a = agents[idx];
                        targetPos = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                        targetVel = new Vector3(a.Velocity.X, a.Velocity.Y, a.Velocity.Z);
                        return true;
                    }
                }
                bolt.LockedFleetHostileIndex = -1;
            }

            // (d) Fallback / retarget somente quando nenhum alvo travado continua vivo
            // Primeiro prioriza o alvo ativo atual (_lockedEnemy / _lockedSpaceMonsterIndex / _lockedFleetHostileIndex)
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                bolt.LockedTarget = _lockedEnemy;
                targetPos = _lockedEnemy.Root.position;
                targetVel = _lockedEnemy.Velocity;
                return true;
            }

            if (_lockedSpaceMonsterIndex >= 0 &&
                TryResolveSpaceMonsterKinematics(_lockedSpaceMonsterIndex, out targetPos, out targetVel))
            {
                bolt.LockedSpaceMonsterIndex = _lockedSpaceMonsterIndex;
                return true;
            }

            if (_lockedFleetHostileIndex >= 0 && _fleetEngine != null)
            {
                var agents = _fleetEngine.CurrentAgents;
                int count = _fleetEngine.AgentCount;
                int idx = _lockedFleetHostileIndex;
                if (agents != null && idx < count && idx < agents.Length && agents[idx].Alive != 0 && agents[idx].Faction == SpaceFleetFaction.HostileArchon)
                {
                    var a = agents[idx];
                    bolt.LockedFleetHostileIndex = idx;
                    targetPos = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                    targetVel = new Vector3(a.Velocity.X, a.Velocity.Y, a.Velocity.Z);
                    return true;
                }
            }

            bolt.LockedTarget = FindNearestAliveGuard(curPos, 340f);
            if (bolt.LockedTarget != null && bolt.LockedTarget.IsAlive && bolt.LockedTarget.Root != null)
            {
                targetPos = bolt.LockedTarget.Root.position;
                targetVel = bolt.LockedTarget.Velocity;
                return true;
            }

            if (TryFindNearestSpaceMonsterPos(curPos, 680f, out int nearSmIdx, out targetPos, out targetVel))
            {
                bolt.LockedSpaceMonsterIndex = nearSmIdx;
                return true;
            }

            if (_fleetEngine != null)
            {
                var agents = _fleetEngine.CurrentAgents;
                int count = _fleetEngine.AgentCount;
                float bestSqr = 460f * 460f;
                int bestIdx = -1;
                Vector3 bestPos = Vector3.zero;
                Vector3 bestVel = Vector3.zero;
                for (int k = 0; k < count; k++)
                {
                    if (agents[k].Alive == 0 || agents[k].Faction != SpaceFleetFaction.HostileArchon) continue;
                    Vector3 wp = SpaceOriginOffset + new Vector3(agents[k].Position.X, agents[k].Position.Y, agents[k].Position.Z);
                    float sqr = (wp - curPos).sqrMagnitude;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        bestIdx = k;
                        bestPos = wp;
                        bestVel = new Vector3(agents[k].Velocity.X, agents[k].Velocity.Y, agents[k].Velocity.Z);
                    }
                }
                if (bestIdx >= 0)
                {
                    bolt.LockedFleetHostileIndex = bestIdx;
                    targetPos = bestPos;
                    targetVel = bestVel;
                    return true;
                }
            }

            targetPos = Vector3.zero;
            targetVel = Vector3.zero;
            return false;
        }

        private void SpawnMissileImpactVfxAndSplash(
            Vector3 hitPos,
            float baseDamage,
            bool isCrit,
            EnemyGuardShip directGuard,
            int directFleetIdx = -1,
            int directMonsterIdx = -1)
        {
            CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 5, 2.4f);
            SpawnSpaceExplosion(hitPos, scale: 1.22f, isBossExplosion: false);
            SpawnSpaceShockwaveRing(hitPos, Quaternion.Euler(35f, 20f, 0f),
                new Color(0.28f, 0.92f, 1.00f), 0.7f, 15.5f, 0.42f);
            SpawnSpaceShockwaveRing(hitPos, Quaternion.Euler(-45f, 110f, 0f),
                isCrit ? new Color(1.00f, 0.84f, 0.28f) : new Color(0.56f, 0.36f, 1.00f), 0.9f, 12.5f, 0.36f);
            SchedulePhaseFx(0.06f, () => CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 6, 2.2f));

            // Dano em área unificado (Splash AoE radial = 18m, 55% base com falloff linear 1.0..0.55) sem duplo impacto no alvo direto.
            const float splashRadius = 18f;
            float splashDmg = baseDamage * 0.55f;
            float splashSqr = splashRadius * splashRadius;
            SetSuppressRecentHit(true);
            try
            {
                for (int e = _enemyGuards.Count - 1; e >= 0; e--)
                {
                    var other = _enemyGuards[e];
                    if (other == null || other == directGuard || !other.IsAlive || other.Root == null) continue;
                    float distSqr = (other.Root.position - hitPos).sqrMagnitude;
                    if (distSqr <= splashSqr)
                    {
                        float falloff = Mathf.Lerp(1.0f, 0.55f, Mathf.Sqrt(distSqr) / splashRadius);
                        var splashBolt = new SpaceLaserBolt
                        {
                            Damage = splashDmg * falloff,
                            IsCrit = false,
                            IsHomingMissile = false,
                            FromPlayer = true
                        };
                        ApplyDamageToEnemyGuard(other, splashBolt, other.Root.position);
                    }
                }

                if (_fleetEngine != null && splashDmg > 0f)
                {
                    var agents = _fleetEngine.CurrentAgents;
                    int count = agents != null ? Math.Min(_fleetEngine.AgentCount, agents.Length) : 0;
                    for (int f = 0; f < count; f++)
                    {
                        if (f == directFleetIdx) continue;
                        if (agents[f].Alive == 0 || agents[f].Faction != SpaceFleetFaction.HostileArchon) continue;
                        Vector3 wp = SpaceOriginOffset + new Vector3(agents[f].Position.X, agents[f].Position.Y, agents[f].Position.Z);
                        float metaRad = (f < _fleetShipMetas.Count && _fleetShipMetas[f] != null) ? _fleetShipMetas[f].VisualRadius : 4f;
                        float effR = splashRadius + metaRad;
                        float distSqr = (wp - hitPos).sqrMagnitude;
                        if (distSqr <= effR * effR)
                        {
                            float falloff = Mathf.Lerp(1.0f, 0.55f, Mathf.Clamp01(Mathf.Sqrt(distSqr) / Mathf.Max(0.01f, effR)));
                            DamageSingleHostileFleetAgent(f, splashDmg * falloff, isCrit: false, fromPlayer: true, triggerRecentHit: false);
                        }
                    }
                }

                if (splashDmg > 0f)
                {
                    for (int mIdx = 0; mIdx < _spaceMonsters.Count; mIdx++)
                    {
                        if (mIdx == directMonsterIdx) continue;
                        var m = _spaceMonsters[mIdx];
                        if (m == null || !m.IsAlive || m.Root == null) continue;
                        float effR = splashRadius + m.Species.HitRadiusMeters;
                        float distSqr = (m.Root.position - hitPos).sqrMagnitude;
                        if (distSqr <= effR * effR)
                        {
                            float falloff = Mathf.Lerp(1.0f, 0.55f, Mathf.Clamp01(Mathf.Sqrt(distSqr) / Mathf.Max(0.01f, effR)));
                            DamageSingleSpaceMonster(mIdx, splashDmg * falloff, isCrit: false, m.Root.position);
                        }
                    }
                }
            }
            finally
            {
                SetSuppressRecentHit(false);
            }
        }

        private void TickActiveLasers(float dt)
        {
            Vector3 playerPos = _shipRoot != null ? _shipRoot.transform.position : Vector3.zero;
            bool invuln = InvulnerabilityGuard.IsInvulnerable;
            bool showcaseOnly = invuln || IsCosmicAct1IntroPaused || IsAct1CutscenePlaying;
            bool hasMothership = GetPlanetaryMothershipHub() != null || _planetaryMothershipVisual != null;
            Vector3 msWorld = hasMothership ? (SpaceOriginOffset + GetMothershipLocalPosition()) : Vector3.zero;

            // Limpeza gradual das caudas de plasma destacadas após impacto ou fim de voo
            for (int c = _lingeringCometTails.Count - 1; c >= 0; c--)
            {
                var tail = _lingeringCometTails[c];
                tail.TimeRemaining -= dt;
                if (tail.Go == null || tail.TimeRemaining <= 0f)
                {
                    if (tail.Go != null) SafeDestroy(tail.Go);
                    _lingeringCometTails.RemoveAt(c);
                }
            }

            for (int i = _activeLasers.Count - 1; i >= 0; i--)
            {
                var bolt = _activeLasers[i];
                bolt.LifeRemaining -= dt;
                bolt.Age += dt;
                if (bolt.Go == null || bolt.LifeRemaining <= 0f)
                {
                    ReleaseBoltWithCometTail(bolt);
                    _activeLasers.RemoveAt(i);
                    continue;
                }

                // =========================================================================
                // MÍSSIL TELEGUIADO 3 FASES (Ace Combat / Macross Itano Circus):
                // Fase 1 (0.00 -> 0.24s): Ejeção a frio lateral + abertura do leque
                // Fase 2 (0.24s -> dist 32m): Ignição Mach + PN Lead-Pursuit + weave espiral
                // Fase 3 (dist < 32m): Quebra sônica + mergulho terminal 155 m/s + AoE 14m
                // =========================================================================
                if (bolt.IsHomingMissile && bolt.FromPlayer)
                {
                    float curSpeed = bolt.Velocity.magnitude;
                    Vector3 curDir = curSpeed > 0.01f ? (bolt.Velocity / curSpeed) : bolt.Go.transform.forward;
                    float idSeed = Unity67IdCompat.LegacyInstanceId(bolt.Go) * 0.13f;

                    if (bolt.Age < 0.24f)
                    {
                        // FASE 1: Cold-launch coast para longe do casco da nave antes da ignição
                        if (bolt.SpinVisualRoot != null)
                            bolt.SpinVisualRoot.Rotate(0f, 0f, 140f * dt, Space.Self);
                        if (bolt.NozzleLight != null)
                        {
                            bolt.NozzleLight.color = new Color(0.42f, 0.94f, 1.00f);
                            bolt.NozzleLight.intensity = Mathf.Clamp(2.02f + Mathf.Sin(Time.time * 36f + idSeed) * 0.18f, 1.80f, 2.55f);
                        }
                        float coastSpeed = Mathf.MoveTowards(curSpeed, 50f, dt * 36f);
                        bolt.Velocity = curDir * coastSpeed;
                    }
                    else
                    {
                        // Disparo único da Ignição Principal (shockwave ciano + clarão branco-dourado)
                        if (!bolt.IgnitionDone)
                        {
                            bolt.IgnitionDone = true;
                            CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 3, 2.2f);
                            SpawnStarFlash(bolt.Go.transform.position - curDir * 1.4f, new Color(0.48f, 0.96f, 1.00f), 2.8f, 0.18f, lightIntensity: 3.6f);
                            SpawnSpaceShockwaveRing(bolt.Go.transform.position - curDir * 1.5f, bolt.Go.transform.rotation,
                                new Color(0.38f, 0.92f, 1.00f), 0.35f, 3.8f, 0.26f);
                        }

                        bool hasTarget = TryResolveMissileTargetKinematics(bolt, bolt.Go.transform.position, out Vector3 targetPos, out Vector3 targetVel);
                        if (hasTarget)
                        {
                            Vector3 toTarget = targetPos - bolt.Go.transform.position;
                            float dist = toTarget.magnitude;

                            if (!bolt.TerminalTriggered && dist < 32f)
                            {
                                bolt.TerminalTriggered = true;
                                CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 4, 2.2f);
                                SpawnSpaceShockwaveRing(bolt.Go.transform.position, bolt.Go.transform.rotation,
                                    new Color(1.00f, 0.80f, 0.28f), 0.40f, 4.2f, 0.24f);
                            }

                            // True Proportional Navigation (Lead-Pursuit preditivo)
                            float tGo = Mathf.Clamp(dist / Mathf.Max(45f, curSpeed), 0f, 1.4f);
                            Vector3 aimPoint = targetPos + targetVel * (tGo * 0.72f);
                            Vector3 aimDir = (aimPoint - bolt.Go.transform.position).sqrMagnitude > 0.01f
                                ? (aimPoint - bolt.Go.transform.position).normalized
                                : toTarget.normalized;

                            // Weave espiral suave por míssil que zera completamente no mergulho terminal (dist < 32m)
                            float weaveFade = bolt.TerminalTriggered ? 0f : Mathf.Clamp01((dist - 32f) / 50f);
                            if (weaveFade > 0.01f)
                            {
                                Vector3 perpRight = Vector3.Cross(Vector3.up, aimDir);
                                if (perpRight.sqrMagnitude < 0.01f) perpRight = bolt.LaunchRight;
                                else perpRight.Normalize();
                                Vector3 perpUp = Vector3.Cross(aimDir, perpRight).normalized;

                                float omega = bolt.Age * 7.2f + bolt.WeavePhase;
                                float lat = Mathf.Sin(omega) * bolt.WeaveSign * bolt.WeaveAmp * weaveFade;
                                float vert = Mathf.Cos(omega * 0.82f) * bolt.WeaveAmp * 0.55f * weaveFade;
                                aimDir = (aimDir + perpRight * lat + perpUp * vert).normalized;
                            }

                            float targetSpeed = bolt.TerminalTriggered ? 155f : 118f;
                            float accelRate = bolt.TerminalTriggered ? 130f : 86f;
                            float speed = Mathf.MoveTowards(curSpeed, targetSpeed, dt * accelRate);
                            float turnRate = bolt.TerminalTriggered ? 11.5f : 6.4f;
                            Vector3 newDir = Vector3.Slerp(curDir, aimDir, Mathf.Clamp01(dt * turnRate)).normalized;

                            // Inclinação lateral (bank/roll) cinematográfica nas curvas
                            float bankAngle = Mathf.Clamp(Vector3.Dot(Vector3.Cross(curDir, newDir), Vector3.up) * 1400f, -52f, 52f);
                            bolt.Velocity = newDir * speed;
                            bolt.Go.transform.rotation = Quaternion.LookRotation(newDir, Vector3.up) * Quaternion.Euler(0f, 0f, bankAngle);

                            if (bolt.SpinVisualRoot != null)
                                bolt.SpinVisualRoot.Rotate(0f, 0f, (bolt.TerminalTriggered ? 420f : 260f) * dt, Space.Self);
                            if (bolt.NozzleLight != null)
                            {
                                bolt.NozzleLight.color = bolt.TerminalTriggered
                                    ? new Color(1.00f, 0.82f, 0.36f)
                                    : new Color(0.56f, 0.92f, 1.00f);
                                bolt.NozzleLight.intensity = Mathf.Clamp(
                                    (bolt.TerminalTriggered ? 2.34f : 2.18f) + Mathf.Sin(Time.time * 58f + idSeed) * 0.24f,
                                    1.80f, 2.60f);
                            }
                        }
                        else
                        {
                            float cruise = Mathf.MoveTowards(curSpeed, 108f, dt * 55f);
                            bolt.Velocity = curDir * cruise;
                            if (bolt.SpinVisualRoot != null)
                                bolt.SpinVisualRoot.Rotate(0f, 0f, 220f * dt, Space.Self);
                        }
                    }
                }

                Vector3 prevBoltPos = bolt.Go.transform.position;
                bolt.Go.transform.position = prevBoltPos + bolt.Velocity * dt;
                Vector3 pos = bolt.Go.transform.position;

                if (bolt.FromPlayer)
                {
                    bool hit = false;
                    for (int g = 0; g < _enemyGuards.Count; g++)
                    {
                        var guard = _enemyGuards[g];
                        if (!guard.IsAlive || guard.Root == null) continue;
                        float rad = (guard.IsBoss ? 6.4f : 3.9f) + (bolt.IsHomingMissile ? 1.8f : 0f);
                        if (DistSqPointToSegment(prevBoltPos, pos, guard.Root.position) <= rad * rad)
                        {
                            ApplyDamageToEnemyGuard(guard, bolt, pos);
                            hit = true;
                            break;
                        }
                    }

                    if (!hit)
                    {
                        float extra = bolt.IsHomingMissile ? 6.5f : 2.5f;
                        for (int mIdx = 0; mIdx < _spaceMonsters.Count; mIdx++)
                        {
                            var m = _spaceMonsters[mIdx];
                            if (m == null || !m.IsAlive || m.Root == null) continue;
                            float rad = m.Species.HitRadiusMeters + extra;
                            if (DistSqPointToSegment(prevBoltPos, pos, m.Root.position) <= rad * rad)
                            {
                                DamageSingleSpaceMonster(mIdx, bolt.Damage, bolt.IsCrit, pos);
                                if (bolt.IsHomingMissile)
                                    SpawnMissileImpactVfxAndSplash(pos, bolt.Damage, bolt.IsCrit, directGuard: null, directFleetIdx: -1, directMonsterIdx: mIdx);
                                hit = true;
                                break;
                            }
                        }
                    }

                    if (!hit && _fleetEngine != null && bolt.Damage > 0f)
                    {
                        var agents = _fleetEngine.CurrentAgents;
                        int count = agents != null ? Math.Min(_fleetEngine.AgentCount, agents.Length) : 0;
                        int bestFleetIdx = -1;
                        float bestFleetDistSq = float.MaxValue;
                        for (int fIdx = 0; fIdx < count; fIdx++)
                        {
                            if (agents[fIdx].Alive == 0 || agents[fIdx].Faction != SpaceFleetFaction.HostileArchon) continue;
                            Vector3 wp = SpaceOriginOffset + new Vector3(agents[fIdx].Position.X, agents[fIdx].Position.Y, agents[fIdx].Position.Z);
                            float metaRad = (fIdx < _fleetShipMetas.Count && _fleetShipMetas[fIdx] != null) ? _fleetShipMetas[fIdx].VisualRadius * 2.2f : 9f;
                            float hitRad = metaRad + 5.5f;
                            float distSq = DistSqPointToSegment(prevBoltPos, pos, wp);
                            if (distSq <= hitRad * hitRad && distSq < bestFleetDistSq)
                            {
                                bestFleetDistSq = distSq;
                                bestFleetIdx = fIdx;
                            }
                        }
                        if (bestFleetIdx >= 0)
                        {
                            PolarityShieldMode shotPolarity = bolt.IsHomingMissile
                                ? PolarityShieldMode.Shadow
                                : PolarityShieldMode.Solar;
                            DamageSingleHostileFleetAgent(
                                bestFleetIdx,
                                bolt.Damage,
                                isCrit: bolt.IsCrit,
                                fromPlayer: true,
                                triggerRecentHit: true,
                                applyCritMultiplier: false,
                                shotPolarity: shotPolarity);
                            if (bolt.IsHomingMissile)
                                SpawnMissileImpactVfxAndSplash(pos, bolt.Damage, bolt.IsCrit, directGuard: null, directFleetIdx: bestFleetIdx, directMonsterIdx: -1);
                            hit = true;
                        }
                    }

                    if (!hit && hasMothership)
                    {
                        const float hRad = 180f;
                        if (DistSqPointToSegment(prevBoltPos, pos, msWorld) <= hRad * hRad)
                        {
                            Vector3 normal = pos - msWorld;
                            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
                            else normal.Normalize();
                            Vector3 ripplePos = msWorld + normal * hRad;
                            SpawnStarFlash(ripplePos, new Color(0.28f, 0.92f, 1.00f), 3.6f, 0.16f, lightIntensity: 1.8f);
                            SpawnSpaceShockwaveRing(ripplePos, Quaternion.LookRotation(normal, Vector3.up),
                                new Color(0.28f, 0.92f, 1.00f), 1.4f, 10.5f, 0.28f);
                            SpawnSparkBurst(ripplePos, new Color(0.36f, 0.94f, 1.00f), 6, speed: 12f);
                            hit = true;
                        }
                    }

                    if (hit)
                    {
                        ReleaseBoltWithCometTail(bolt);
                        _activeLasers.RemoveAt(i);
                    }
                }
                else
                {
                    bool hit = false;
                    float playerHitRad = ResolveActivePlayerHullVisualRadius();
                    if (DistSqPointToSegment(prevBoltPos, pos, playerPos) <= playerHitRad * playerHitRad)
                    {
                        if (_spawnGraceTimer <= 0f && !CombatState.IsDamageImmune && !ActiveUniqueSkills.PhaseInvulnerableActive && !InvulnerabilityGuard.IsInvulnerable)
                        {
                            float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
                            float mitigatedDamage = Mathf.Max(0.5f, bolt.Damage * dmgReduction);
                            bool emergency = CombatState.ApplyIncomingDamage(mitigatedDamage, CurrentStats, out float finalDmg);
                            NotifyShieldImpactPulse(0.45f, heavyImpact: false);
                            _cameraShakeTimer = 0.16f;
                            _cameraShakePower = 0.24f;
                            SpawnStarFlash(pos, new Color(0.28f, 0.90f, 1.00f), 2.2f, 0.16f, lightIntensity: 3.0f);
                            SpawnSpaceShockwaveRing(pos, Quaternion.LookRotation((pos - playerPos).sqrMagnitude > 0.0001f ? (pos - playerPos).normalized : Vector3.forward, Vector3.up),
                                new Color(0.22f, 0.90f, 1.00f), 0.4f, 3.4f, 0.24f);
                            if (CombatState.IsForceFieldOvercharged)
                                CombatState.SetSkillPhase(MothershipSkillId.ForceFieldOvercharge, 4, 2.2f);
                            PushDamagePopup(pos, $"-{finalDmg:0}", ElementalColorPalette.IncomingDamage, isCrit: false, isBig: false);

                            if (ActiveUniqueSkills.ThornsShieldActive && bolt.SourceGuard != null)
                            {
                                float reflected = Mathf.Max(8f, bolt.Damage * 0.35f);
                                for (int gIdx = 0; gIdx < _enemyGuards.Count; gIdx++)
                                {
                                    var g = _enemyGuards[gIdx];
                                    if (g == null || !g.IsAlive || g.Root == null) continue;
                                    if ((g.Root.position - playerPos).sqrMagnitude <= 200f * 200f)
                                    {
                                        var thornBolt = new SpaceLaserBolt { Damage = reflected, FromPlayer = true };
                                        ApplyDamageToEnemyGuard(g, thornBolt, g.Root.position, ignoresShield: false, isCrit: false, isUniqueSkill: true);
                                    }
                                }
                            }

                            if (emergency)
                            {
                                HandlePlayerSpaceShipFatalDeath(
                                    playerPos,
                                    causePt: "CASCO ROMPIDO EM COMBATE!",
                                    causeEn: "HULL BREACHED IN COMBAT!",
                                    relocateToPlanetaryMothership: false);
                            }
                        }
                        hit = true;
                    }

                    if (!hit && _fleetEngine != null && _fleetEngine.AliveAlliedCount > 0)
                    {
                        const float allyHitRad = 12.5f;
                        const float allyHitRadSq = allyHitRad * allyHitRad;
                        int agentCount = _fleetEngine.AgentCount;
                        for (int aIdx = 0; aIdx < agentCount; aIdx++)
                        {
                            if (!_fleetEngine.TryGetAgentPositionAndFaction(aIdx, out CosmicVec3 aLocal, out SpaceFleetFaction aFaction, out bool aAlive))
                                continue;
                            if (!aAlive || aFaction != SpaceFleetFaction.AlliedAnu)
                                continue;

                            Vector3 aWorld = SpaceOriginOffset + new Vector3(aLocal.X, aLocal.Y, aLocal.Z);
                            if (DistSqPointToSegment(prevBoltPos, pos, aWorld) <= allyHitRadSq)
                            {
                                SpawnStarFlash(pos, new Color(1.00f, 0.44f, 0.16f), 2.2f, 0.14f, lightIntensity: 1.8f);
                                SpawnSparkBurst(pos, new Color(1.00f, 0.56f, 0.20f), 8, speed: 15f);
                                if (!invuln && !showcaseOnly)
                                {
                                    if (_fleetEngine.DamageAgent(aIdx, bolt.Damage, out bool allyKilled) && allyKilled)
                                    {
                                        if (aIdx >= 0 && aIdx < _fleetShipObjects.Count && _fleetShipObjects[aIdx] != null)
                                            _fleetShipObjects[aIdx].SetActive(false);
                                        SpawnSpaceExplosion(aWorld, scale: 1.35f, isBossExplosion: false);
                                    }
                                }
                                hit = true;
                                break;
                            }
                        }
                    }

                    if (!hit && hasMothership)
                    {
                        const float hRad = 180f;
                        if (DistSqPointToSegment(prevBoltPos, pos, msWorld) <= hRad * hRad)
                        {
                            if (bolt.SourceGuard != null)
                                RecordMothershipGuardThreat(bolt.SourceGuard);
                            bool isMsDefense = IsMothershipDefenseMissionActive && !CosmicStoryBattleResolved;
                            if (isMsDefense && !showcaseOnly && !invuln && !_isSpaceShipDead)
                                ApplyMothershipDefenseDamage(bolt.Damage);
                            Vector3 normal = pos - msWorld;
                            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
                            else normal.Normalize();
                            Vector3 ripplePos = msWorld + normal * hRad;
                            SpawnStarFlash(ripplePos, new Color(0.28f, 0.94f, 1.00f), 6.5f, 0.24f, lightIntensity: 3.0f);
                            SpawnSpaceShockwaveRing(ripplePos, Quaternion.LookRotation(normal, Vector3.up),
                                new Color(0.28f, 0.94f, 1.00f), 2.2f, 22f, 0.42f);
                            SpawnSparkBurst(ripplePos, new Color(1.00f, 0.42f, 0.20f), 10, speed: 18f);
                            hit = true;
                        }
                    }

                    if (hit)
                    {
                        SafeDestroy(bolt.Go);
                        _activeLasers.RemoveAt(i);
                    }
                }
            }
        }

        private float ResolveActivePlayerHullVisualRadius()
        {
            var activeDef = _session?.GetActivePilotShip();
            if (activeDef != null && activeDef.FlightVisualRadius > 0.1f)
                return Mathf.Max(3.25f, activeDef.FlightVisualRadius);
            return 3.5f;
        }

        internal float GetEnemyGuardHitRadius(EnemyGuardShip g) => (g != null && g.IsBoss) ? 6.8f : 4.3f;

        internal void ApplyRamDamageToEnemyGuard(EnemyGuardShip g, float ramDamage, Vector3 contactWorldPos)
        {
            if (g == null || !g.IsAlive) return;
            float safeDamage = (float.IsNaN(ramDamage) || float.IsInfinity(ramDamage)) ? 0f : Mathf.Max(0f, ramDamage);
            float hullDamage = safeDamage * 0.5f; // Exatamente 50% direto no casco (sem crit 1.45x e sem absorção de escudo).
            if (hullDamage <= 0f) return;

            g.IsChasing = true;
            g.ShieldRegenDelay = 4.5f;
            g.Hp -= hullDamage;

            Vector3 hitPos = g.Root != null ? g.Root.position : contactWorldPos;
            bool isDead = g.Hp <= 0f;
            if (isDead)
            {
                HitMarkerKind = SpaceHitMarkerKind.Kill;
                HitMarkerTimer = 0.36f;
            }
            else if (HitMarkerKind != SpaceHitMarkerKind.Kill || HitMarkerTimer <= 0f)
            {
                HitMarkerKind = SpaceHitMarkerKind.Normal;
                HitMarkerTimer = 0.22f;
            }

            if (!isDead)
            {
                PushDamagePopup(hitPos + Vector3.up * 1.4f, $"-{hullDamage:0}", new Color(1.00f, 0.72f, 0.32f), isCrit: false, isBig: false);
                int gIdx = _enemyGuards.IndexOf(g);
                if (gIdx >= 0)
                    NotifyPlayerHitHostile(SpaceMissileTargetKind.Guard, gIdx, BuildGuardAimId(gIdx, g));
            }
            else
            {
                HandleEnemyGuardDestroyed(g, hitPos, isPlayerKill: true, wasCrit: false);
            }
        }

        internal void ApplyMineAreaDamageToEnemyGuard(EnemyGuardShip g, float damage, bool isCrit, Vector3 blastPos, out bool killed)
        {
            killed = false;
            if (g == null || !g.IsAlive) return;
            bool aliveBefore = g.IsAlive;

            float safeDamage = (float.IsNaN(damage) || float.IsInfinity(damage)) ? 0f : Mathf.Max(0f, damage);
            if (isCrit && safeDamage > 0f)
                safeDamage *= SpaceCosmicMineRules.CritDamageMultiplier;
            g.IsChasing = true;
            g.ShieldRegenDelay = 4.5f;

            float remaining = safeDamage;
            bool shieldAbsorbed = false;
            if (g.Shield > 0f && remaining > 0f)
            {
                shieldAbsorbed = true;
                float used = Mathf.Min(g.Shield, remaining);
                g.Shield -= used;
                remaining -= used;
            }
            if (remaining > 0f)
                g.Hp -= remaining;

            Vector3 hitPos = g.Root != null ? g.Root.position : blastPos;
            bool isDead = g.Hp <= 0f;

            // Preserve a Kill hit-marker if another guard in the same mine blast already died.
            if (isDead)
            {
                HitMarkerKind = SpaceHitMarkerKind.Kill;
                HitMarkerTimer = 0.36f;
            }
            else if (safeDamage > 0f && (HitMarkerKind != SpaceHitMarkerKind.Kill || HitMarkerTimer <= 0f))
            {
                HitMarkerKind = isCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal;
                HitMarkerTimer = 0.22f;
            }

            if (!isDead && safeDamage > 0f)
            {
                string dmgText = isCrit ? $"CRIT -{safeDamage:0}!" : $"-{safeDamage:0}";
                Color dmgCol = shieldAbsorbed
                    ? new Color(0.45f, 0.92f, 1.00f)
                    : (isCrit ? new Color(1.00f, 0.86f, 0.26f) : Color.white);
                PushDamagePopup(hitPos + Vector3.up * 1.4f, dmgText, dmgCol, isCrit, isBig: isCrit);
                int gIdx = _enemyGuards.IndexOf(g);
                if (gIdx >= 0)
                    NotifyPlayerHitHostile(SpaceMissileTargetKind.Guard, gIdx, BuildGuardAimId(gIdx, g));
            }

            if (isDead)
                HandleEnemyGuardDestroyed(g, hitPos, isPlayerKill: true, wasCrit: isCrit);

            killed = aliveBefore && !g.IsAlive;
        }

        private void ApplyDamageToEnemyGuard(
            EnemyGuardShip guard,
            SpaceLaserBolt bolt,
            Vector3 hitPos,
            bool ignoresShield = false,
            bool isCrit = false,
            bool isUniqueSkill = false)
        {
            if (guard == null || !guard.IsAlive) return;
            guard.IsChasing = true;
            guard.ShieldRegenDelay = 4.5f;

            float rawDmg = bolt != null ? bolt.Damage : 0f;
            float remaining = (float.IsNaN(rawDmg) || float.IsInfinity(rawDmg)) ? 0f : Mathf.Max(0f, rawDmg);
            bool effectiveCrit = isCrit || (bolt != null && bolt.IsCrit);
            bool isFromPlayer = bolt != null && bolt.FromPlayer;
            bool isMissile = bolt != null && bolt.IsHomingMissile;
            bool shieldAbsorbed = false;

            if (!ignoresShield && guard.Shield > 0f && remaining > 0f)
            {
                shieldAbsorbed = true;
                float used = Mathf.Min(guard.Shield, remaining);
                guard.Shield -= used;
                remaining -= used;
            }
            if (remaining > 0f)
                guard.Hp -= remaining;

            // Fases 5 & 6 (Laser) ou 6 & 7 (Míssil + Splash AoE radial 18m); skills únicas não corrompem fases do LaserTwin.
            if (isMissile)
            {
                SpawnMissileImpactVfxAndSplash(hitPos, rawDmg, effectiveCrit, guard);
            }
            else
            {
                if (!isUniqueSkill)
                    CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 4, 1.6f);
                Color hitCol = shieldAbsorbed
                    ? new Color(0.32f, 0.90f, 1.00f)
                    : (effectiveCrit ? new Color(1.00f, 0.86f, 0.28f) : new Color(0.28f, 0.96f, 1.00f));
                SpawnStarFlash(hitPos, hitCol, effectiveCrit ? 3.2f : 2.1f, 0.16f, lightIntensity: 3.5f);
                SpawnSpaceShockwaveRing(hitPos, Quaternion.identity, hitCol, 0.35f, effectiveCrit ? 4.4f : 2.8f, 0.22f);
                SpawnSparkBurst(hitPos, hitCol, effectiveCrit ? 22 : 14, speed: 16f);
                if (!isUniqueSkill)
                    SchedulePhaseFx(0.05f, () => CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 5, 1.5f));
            }

            bool killed = guard.Hp <= 0f;
            if (isFromPlayer)
            {
                HitMarkerKind = killed ? SpaceHitMarkerKind.Kill : (effectiveCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal);
                HitMarkerTimer = killed ? 0.36f : 0.20f;
            }

            // Em golpe letal, o bloco flutuante agrupado Hardcore assume o centro (evita salada de textos sobrepostos!)
            if (!killed && rawDmg > 0f)
            {
                string dmgText = effectiveCrit ? $"CRIT -{rawDmg:0}!" : $"-{rawDmg:0}";
                Color dmgCol = shieldAbsorbed
                    ? new Color(0.45f, 0.92f, 1.00f)
                    : (effectiveCrit ? new Color(1.00f, 0.86f, 0.26f) : Color.white);
                PushDamagePopup(hitPos + Vector3.up * 1.4f, dmgText, dmgCol, effectiveCrit, isBig: effectiveCrit);
                if (isFromPlayer)
                {
                    int gIdx = _enemyGuards.IndexOf(guard);
                    if (gIdx >= 0)
                        NotifyPlayerHitHostile(SpaceMissileTargetKind.Guard, gIdx, BuildGuardAimId(gIdx, guard));
                }
            }

            if (killed)
                HandleEnemyGuardDestroyed(guard, hitPos, isPlayerKill: isFromPlayer, wasCrit: effectiveCrit);
        }

        internal void ApplyAllyDamageToEnemyGuard(
            EnemyGuardShip guard,
            int attackerAllyIndex,
            float damage,
            Vector3 hitLocalPos,
            bool isFromMothership = false)
        {
            if (guard == null || !guard.IsAlive) return;
            guard.LastAttackerAllyIndex = isFromMothership ? SpaceFleetSimulationEngine.VictimPlayerMothershipCode : attackerAllyIndex;
            guard.LastAttackerAllyTimer = 10f;
            guard.AttackingMothership = isFromMothership;
            guard.IsChasing = true;
            guard.ShieldRegenDelay = 4.5f;

            Vector3 hitWorldPos = SpaceOriginOffset + hitLocalPos;
            if (guard.Root != null && (hitWorldPos - guard.Root.position).sqrMagnitude > 250f * 250f)
                hitWorldPos = guard.Root.position;

            float remaining = Mathf.Max(0f, damage);
            bool shieldAbsorbed = false;
            if (guard.Shield > 0f && remaining > 0f)
            {
                shieldAbsorbed = true;
                float used = Mathf.Min(guard.Shield, remaining);
                guard.Shield -= used;
                remaining -= used;
            }
            if (remaining > 0f)
                guard.Hp -= remaining;

            Color hitCol = shieldAbsorbed
                ? new Color(0.32f, 0.90f, 1.00f)
                : (isFromMothership ? new Color(1.00f, 0.86f, 0.34f) : new Color(0.28f, 0.96f, 1.00f));
            SpawnStarFlash(hitWorldPos, hitCol, isFromMothership ? 2.6f : 1.9f, 0.14f, lightIntensity: 2.2f);
            SpawnSpaceShockwaveRing(hitWorldPos, Quaternion.identity, hitCol, 0.35f, isFromMothership ? 3.8f : 2.6f, 0.20f);
            SpawnSparkBurst(hitWorldPos, hitCol, isFromMothership ? 14 : 9, speed: 15f);

            if (guard.Hp <= 0f)
                HandleEnemyGuardDestroyed(guard, hitWorldPos, isPlayerKill: false, wasCrit: false);
        }

        private void HandleEnemyGuardDestroyed(EnemyGuardShip guard, Vector3 hitPos, bool isPlayerKill, bool wasCrit)
        {
            Vector3 boomPos = guard.Root != null ? guard.Root.position : hitPos;
            Vector3 enemyVel = guard.Velocity;
            bool isElite = guard.MaxShield > 0f;

            guard.IsAlive = false;
            guard.IsChasing = false;
            guard.LastAttackerAllyIndex = -1;
            guard.LastAttackerAllyTimer = 0f;
            guard.AttackingMothership = false;
            guard.RespawnTimer = guard.IsSectorRoamer ? 15f : 28f;
            int gIdx = _enemyGuards.IndexOf(guard);
            if (_lockedEnemy == guard) _lockedEnemy = null;
            if (gIdx >= 0)
                NotifyHostileInvalidated(SpaceMissileTargetKind.Guard, gIdx, BuildGuardAimId(gIdx, guard));
            if (guard.Root != null)
            {
                ApplyGuardThrusters(guard, 0f, Time.time, 0f);
                guard.Trail?.Clear();
                guard.Root.gameObject.SetActive(false);
            }

            bool isLastInWave = guard.IsSectorRoamer
                ? ActiveSectorRoamerCount == 0
                : CountAliveEnemiesNearPlanet(guard.PlanetId) == 0;

            // Última nave orbital do planeta abatida -> órbita LIMPA (sem respawn) e entrada liberada (Terra Nova)
            if (isLastInWave && !guard.IsSectorRoamer)
            {
                LatchPlanetOrbitClearedIfWiped(guard);
                if (_clearedPlanetOrbits.Contains(guard.PlanetId))
                {
                    for (int ci = 0; ci < _enemyGuards.Count; ci++)
                    {
                        var og = _enemyGuards[ci];
                        if (og != null && !og.IsSectorRoamer && !og.IsAlive
                            && string.Equals(og.PlanetId, guard.PlanetId, StringComparison.OrdinalIgnoreCase))
                        {
                            DestroyGuardThrusters(og);
                        }
                    }
                }
            }

            // Explosão 3D AAA Multi-Estágio + 10–14 (ou 16–20 em Boss) peças 3D randomizadas com brasa & fumaça!
            SpawnSpaceExplosion(boomPos, scale: guard.IsBoss ? 2.35f : 1.40f, isBossExplosion: guard.IsBoss);
            SpawnRandomizedShipDebrisBurst(
                boomPos,
                enemyVel,
                shipScale: guard.IsBoss ? 1.85f : (isElite ? 1.25f : 1.0f),
                isLargeOrPlayerShip: guard.IsBoss);

            if (isPlayerKill)
            {
                _cameraShakeTimer = guard.IsBoss ? 0.45f : 0.24f;
                _cameraShakePower = guard.IsBoss ? 0.48f : 0.24f;

                TotalSpaceKills++;
                CurrentKillStreak++;
                // Guardas/elites/bosses orbitais não contam como alvos reais de Comboio (ConvoyIntercept).
                NotifySpaceBountyEnemyKilled(isHeavyOrConvoy: false);

                // t807u: abate de nave NPC (guarda/elite/boss) NÃO dispara Kill Cam; explosão e destroços acima seguem normais.

                GrantSpaceKillRewards(guard, boomPos, wasCrit);
            }
        }

        private void GrantSpaceKillRewards(EnemyGuardShip guard, Vector3 boomPos, bool wasCrit)
        {
            int heroLevel = ResolveMainHeroLevel();
            int enemyLevel = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                guard != null ? guard.PlanetId : string.Empty,
                _session?.Galaxy,
                heroLevel,
                guard != null && guard.IsBoss,
                guard != null && guard.IsSectorRoamer);
            MonsterCombatRank enemyRank = (guard != null && guard.IsBoss)
                ? MonsterCombatRank.UniqueBoss
                : ((guard != null && guard.MaxShield > 0f) ? MonsterCombatRank.General : MonsterCombatRank.Soldier);

            BalancedEnemySnapshot snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(enemyLevel, enemyRank);
            int gold = snap.SovereignsReward;
            int xp = snap.XpReward;
            int jp = snap.JobPointsReward;
            int dust = snap.CrystalDustReward;
            int leaderLevelsGained = 0;

            if (_session != null)
            {
                if (_session.Inventory != null)
                    _session.Inventory.Gold += gold;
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
            }

            string targetLabel = TLocal(guard.DisplayNamePt, guard.DisplayNameEn);
            string droppedBlueprintName = "";
            if (_session != null && _session.Inventory != null)
            {
                SpaceLootGrantResult lootResult = GrantAndAnnounceSpaceLoot(
                    SpaceLootSourceKind.EnemyGuardShip,
                    speciesId: guard != null ? guard.ShipRole : string.Empty,
                    planetId: guard != null ? guard.PlanetId : string.Empty,
                    level: enemyLevel,
                    isElite: guard != null && guard.MaxShield > 0f,
                    isBoss: guard != null && guard.IsBoss,
                    sourceDisplayName: targetLabel);
                if (lootResult?.Entries != null)
                {
                    for (int li = 0; li < lootResult.Entries.Count; li++)
                    {
                        var entry = lootResult.Entries[li];
                        if (entry != null && entry.IsBlueprint && !string.IsNullOrEmpty(entry.ItemId))
                        {
                            var bpDef = ItemCatalog.Get(entry.ItemId);
                            droppedBlueprintName = bpDef != null ? bpDef.Name : entry.ItemId;
                            _session.Log($"[BLUEPRINT] {droppedBlueprintName} recuperado dos destroços orbitais! Decodifique na Forja Espacial do Hangar.");
                            break;
                        }
                    }
                }
            }

            // Dispara o Modal Hardcore Superior (21:9 + barra de plasma) + Popup Flutuante Agrupado sem sobreposição!
            EmitHardcoreKillHudEvent(
                targetName: targetLabel,
                coins: gold,
                xpGain: xp,
                levelsGained: leaderLevelsGained,
                isCrit: wasCrit,
                isBoss: guard.IsBoss,
                isPlayerBreakup: false,
                explosionWorldPos: boomPos);

            string bpSuffix = string.IsNullOrEmpty(droppedBlueprintName)
                ? ""
                : TLocal($" · DROP: {droppedBlueprintName}!", $" · DROP: {droppedBlueprintName}!");

            OnToastMessage?.Invoke(guard.IsBoss
                ? TLocal($"{guard.DisplayNamePt} DESTRUÍDO! +{gold} SOB · +{xp} XP · +{dust} Pó Estelar!{bpSuffix}",
                         $"{guard.DisplayNameEn} DESTROYED! +{gold} SOB · +{xp} XP · +{dust} Star Dust!{bpSuffix}")
                : TLocal($"{guard.DisplayNamePt} destruído! (+{gold} SOB · +{xp} XP · Sequência ×{CurrentKillStreak}){bpSuffix}",
                         $"{guard.DisplayNameEn} destroyed! (+{gold} SOB · +{xp} XP · Streak ×{CurrentKillStreak}){bpSuffix}"));
        }

        // =====================================================================
        // GERADORES DE VFX 3D AAA (ONDAS DE CHOQUE, CLARÕES, EXPLOSÕES & FAÍSCAS)
        // =====================================================================
        private void EnsureSpaceCombatTextures()
        {
            if (_shockwaveRingTex == null)
                _shockwaveRingTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07b_shockwave_ring") ?? CreateSoftSpaceDustTexture();
            if (_impactStarTex == null)
                _impactStarTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07_impact_star") ?? CreateSoftSpaceDustTexture();
        }

        private static float ComputeVfxCameraFade(Camera cam, Vector3 worldPos)
        {
            if (cam == null) return 1f;
            float camDist = Vector3.Distance(cam.transform.position, worldPos);
            return Mathf.Clamp01((camDist - 18f) / 24f);
        }

        private void SpawnSpaceShockwaveRing(Vector3 worldPos, Quaternion rot, Color color, float startScale, float endScale, float duration, float maxAlpha = 0.30f)
        {
            if (_worldRoot == null) return;
            EnsureSpaceCombatTextures();
            float clampedAlpha = Mathf.Clamp(maxAlpha, 0f, 0.32f);
            float camFade = ComputeVfxCameraFade(FlightCamera, worldPos);
            Color startCol = new Color(color.r * 1.18f, color.g * 1.18f, color.b * 1.18f, clampedAlpha);
            Color matCol = new Color(startCol.r, startCol.g, startCol.b, clampedAlpha * camFade);
            var mat = CreateBillboardAdditiveMat(_shockwaveRingTex, matCol);
            var quad = CreateMeshVisualObject("SpaceShockwaveRingVfx", _worldRoot, GetOrCreateUnitQuadMesh(), mat);
            quad.transform.position = worldPos;
            quad.transform.rotation = rot;
            quad.transform.localScale = Vector3.one * startScale;
            Renderer cachedRenderer = quad.GetComponent<Renderer>();
            if (cachedRenderer != null)
                cachedRenderer.enabled = camFade > 0.02f;

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = quad,
                Mat = mat,
                Age = 0f,
                Duration = Mathf.Max(0.08f, duration),
                StartScale = startScale,
                EndScale = endScale,
                StartColor = startCol,
                EndColor = new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.7f, 0f),
                FaceCamera = rot == Quaternion.identity,
                CachedRenderer = cachedRenderer,
                RendererResolved = true
            });
        }

        private void SpawnStarFlash(Vector3 worldPos, Color color, float scale, float duration, float lightIntensity, float maxAlpha = 0.42f)
        {
            if (_worldRoot == null) return;
            EnsureSpaceCombatTextures();
            float clampedAlpha = Mathf.Clamp(maxAlpha, 0f, 0.48f);
            float clampedScale = Mathf.Max(0.1f, scale);
            float endScale = Mathf.Min(clampedScale * 1.35f, 4.2f);
            float startScale = Mathf.Min(clampedScale * 0.45f, endScale * 0.55f);
            float clampedLight = Mathf.Min(Mathf.Max(0f, lightIntensity), 3.0f);
            float camFade = ComputeVfxCameraFade(FlightCamera, worldPos);
            Color startCol = new Color(color.r * 1.25f, color.g * 1.25f, color.b * 1.25f, clampedAlpha);
            Color matCol = new Color(startCol.r, startCol.g, startCol.b, clampedAlpha * camFade);
            var mat = CreateBillboardAdditiveMat(_impactStarTex, matCol);
            var quad = CreateMeshVisualObject("SpaceStarFlashVfx", _worldRoot, GetOrCreateUnitQuadMesh(), mat);
            quad.transform.position = worldPos;
            quad.transform.localScale = Vector3.one * startScale;
            Renderer cachedRenderer = quad.GetComponent<Renderer>();
            if (cachedRenderer != null)
                cachedRenderer.enabled = camFade > 0.02f;

            Light pt = null;
            if (clampedLight > 0.05f)
            {
                pt = quad.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = color;
                pt.intensity = clampedLight * camFade;
                pt.range = Mathf.Min(Mathf.Max(8f, clampedScale * 4f), 20f);
                pt.shadows = LightShadows.None;
            }

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = quad,
                Mat = mat,
                FlashLight = pt,
                LightStartIntensity = clampedLight,
                Age = 0f,
                Duration = Mathf.Max(0.06f, duration),
                StartScale = startScale,
                EndScale = endScale,
                StartColor = startCol,
                EndColor = new Color(color.r * 0.8f, color.g * 0.8f, color.b * 0.8f, 0f),
                FaceCamera = true,
                CachedRenderer = cachedRenderer,
                RendererResolved = true
            });
        }

        private void EnsureSpaceCombatAudioAssets()
        {
            if (!_spaceCombatClipsLoaded)
            {
                _spaceCombatClipsLoaded = true;
                _spaceExplosionNormalClip = Resources.Load<AudioClip>("Audio/SFX/skills/sfx_skills_area_cosmic_01");
                _spaceExplosionBossClip = Resources.Load<AudioClip>("Audio/SFX/boss/sfx_boss_crab_orb_explode_01");
                _spaceExplosionBossLayerClip = Resources.Load<AudioClip>("Audio/SFX/boss/sfx_boss_crab_charge_impact_01");
                _spaceLaserSoftClip = Resources.Load<AudioClip>("Audio/SFX/mystic_general/gen_space_skill_cast");
            }
            if (_spaceCombatAudioSrc == null && _worldRoot != null)
            {
                var go = new GameObject("SpaceCombatAudioSource");
                go.transform.SetParent(_worldRoot, false);
                _spaceCombatAudioSrc = go.AddComponent<AudioSource>();
                _spaceCombatAudioSrc.playOnAwake = false;
                _spaceCombatAudioSrc.loop = false;
                _spaceCombatAudioSrc.spatialBlend = 0f;
                _spaceCombatAudioSrc.dopplerLevel = 0f;
                _spaceCombatAudioSrc.pitch = 1f;
            }
        }

        private void PlaySpaceLaserSoftSfx(float pitch = 1.38f, float volumeScale = 0.14f)
        {
            if (!Application.isPlaying) return;
            float now = Time.unscaledTime;
            if (now - _lastSpaceLaserSfxTime < SpaceLaserSfxCooldownSec) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale);
            if (vol <= 0.002f) return;
            EnsureSpaceCombatAudioAssets();
            if (_spaceCombatAudioSrc == null || !_spaceCombatAudioSrc.isActiveAndEnabled || _spaceLaserSoftClip == null)
                return;
            _lastSpaceLaserSfxTime = now;
            _spaceCombatAudioSrc.pitch = Mathf.Clamp(pitch + UnityEngine.Random.Range(-0.05f, 0.05f), 0.7f, 2.0f);
            _spaceCombatAudioSrc.PlayOneShot(_spaceLaserSoftClip, vol);
        }

        private void PlaySpaceExplosionSfx(Vector3 worldPos, bool isBossExplosion)
        {
            if (!Application.isPlaying) return;
            float now = Time.unscaledTime;
            if (now - _lastSpaceExplosionSfxTime < SpaceExplosionSfxCooldownSec) return;

            float maxDist = isBossExplosion ? 2200f : 1600f;
            float dist = _shipRoot != null ? Vector3.Distance(_shipRoot.transform.position, worldPos) : 0f;
            if (dist >= maxDist) return;

            float distNorm = Mathf.Clamp01(1f - dist / maxDist);
            float atten = distNorm * distNorm;
            float baseVol = Mathf.Clamp01(GameSettingsManager.SfxVolume) * atten;
            if (baseVol <= 0.004f) return;

            EnsureSpaceCombatAudioAssets();
            if (_spaceCombatAudioSrc == null || !_spaceCombatAudioSrc.isActiveAndEnabled) return;
            _lastSpaceExplosionSfxTime = now;

            if (isBossExplosion)
            {
                _spaceCombatAudioSrc.pitch = UnityEngine.Random.Range(0.84f, 0.94f);
                if (_spaceExplosionBossClip != null)
                    _spaceCombatAudioSrc.PlayOneShot(_spaceExplosionBossClip, Mathf.Clamp01(baseVol * 0.72f));
                if (_spaceExplosionBossLayerClip != null)
                    _spaceCombatAudioSrc.PlayOneShot(_spaceExplosionBossLayerClip, Mathf.Clamp01(baseVol * 0.56f));
            }
            else if (_spaceExplosionNormalClip != null)
            {
                _spaceCombatAudioSrc.pitch = UnityEngine.Random.Range(0.94f, 1.08f);
                _spaceCombatAudioSrc.PlayOneShot(_spaceExplosionNormalClip, Mathf.Clamp01(baseVol * 0.48f));
            }
        }

        private void SpawnSpaceExplosion(Vector3 worldPos, float scale, bool isBossExplosion)
        {
            if (_worldRoot == null) return;
            EnsureSpaceCombatTextures();
            Mesh sphereMesh = GetOrCreateCachedSmoothSphereMesh(20, 14);
            Texture2D softTex = CreateSoftSpaceDustTexture();
            float camFade = ComputeVfxCameraFade(FlightCamera, worldPos);
            bool showRenderers = camFade > 0.02f;

            // 1A. Núcleo quente compacto e suave (sem cegar a tela)
            Color hotStartCol = new Color(1.38f, 1.22f, 0.78f, 0.46f);
            Color hotMatCol = new Color(hotStartCol.r, hotStartCol.g, hotStartCol.b, hotStartCol.a * camFade);
            var hotCoreMat = CreateBillboardAdditiveMat(softTex, hotMatCol);
            var hotCoreGo = CreateMeshVisualObject("SpaceExplosionHotCore", _worldRoot, sphereMesh, hotCoreMat);
            hotCoreGo.transform.position = worldPos;
            hotCoreGo.transform.localScale = Vector3.one * (0.32f * scale);
            Renderer hotCoreRenderer = hotCoreGo.GetComponent<Renderer>();
            if (hotCoreRenderer != null)
                hotCoreRenderer.enabled = showRenderers;
            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = hotCoreGo,
                Mat = hotCoreMat,
                Age = 0f,
                Duration = isBossExplosion ? 0.24f : 0.18f,
                StartScale = 0.32f * scale,
                EndScale = (isBossExplosion ? 1.55f : 1.30f) * scale,
                StartColor = hotStartCol,
                EndColor = new Color(1.0f, 0.45f, 0.10f, 0f),
                FaceCamera = false,
                CachedRenderer = hotCoreRenderer,
                RendererResolved = true
            });

            // 1B. Bola de fogo expansiva compacta e translúcida
            Color fireStartCol = new Color(1.18f, 0.76f, 0.26f, 0.35f);
            Color fireMatCol = new Color(fireStartCol.r, fireStartCol.g, fireStartCol.b, fireStartCol.a * camFade);
            var fireMat = CreateBillboardAdditiveMat(softTex, fireMatCol);
            var coreSphere = CreateMeshVisualObject("SpaceExplosionCore", _worldRoot, sphereMesh, fireMat);
            coreSphere.transform.position = worldPos;
            coreSphere.transform.localScale = Vector3.one * (0.48f * scale);
            Renderer coreRenderer = coreSphere.GetComponent<Renderer>();
            if (coreRenderer != null)
                coreRenderer.enabled = showRenderers;

            float lightStart = isBossExplosion ? 3.2f : 2.1f;
            var flashLight = coreSphere.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = isBossExplosion ? new Color(1.00f, 0.62f, 0.24f) : new Color(1.00f, 0.74f, 0.28f);
            flashLight.intensity = lightStart * camFade;
            flashLight.range = 18f * scale;
            flashLight.shadows = LightShadows.None;

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = coreSphere,
                Mat = fireMat,
                FlashLight = flashLight,
                LightStartIntensity = lightStart,
                Age = 0f,
                Duration = isBossExplosion ? 0.64f : 0.46f,
                StartScale = 0.48f * scale,
                EndScale = (isBossExplosion ? 2.75f : 2.35f) * scale,
                StartColor = fireStartCol,
                EndColor = new Color(0.55f, 0.10f, 0.02f, 0f),
                FaceCamera = false,
                CachedRenderer = coreRenderer,
                RendererResolved = true
            });

            // 2. Clarão estrela central compacto (<= 2.2 * scale, HDR <= 1.3)
            SpawnStarFlash(worldPos, new Color(1.00f, 0.84f, 0.42f), 1.45f * scale, 0.22f, 0f, maxAlpha: 0.36f);

            // 3. Ondas de choque em camadas compactas e translúcidas (<= 6.0 * scale, alpha <= 0.32)
            SpawnSpaceShockwaveRing(worldPos, Quaternion.identity, new Color(1.00f, 0.68f, 0.18f), 0.75f * scale, 5.4f * scale, 0.44f, maxAlpha: 0.30f);
            SpawnSpaceShockwaveRing(worldPos, Quaternion.Euler(68f, -32f, 14f), new Color(1.00f, 0.42f, 0.16f), 0.60f * scale, 4.4f * scale, 0.38f, maxAlpha: 0.26f);
            if (isBossExplosion)
            {
                SchedulePhaseFx(0.14f, () =>
                {
                    SpawnSpaceShockwaveRing(worldPos, Quaternion.Euler(75f, 25f, 0f), new Color(1.00f, 0.24f, 0.66f), 0.90f * scale, 5.9f * scale, 0.56f, maxAlpha: 0.30f);
                    SpawnSparkBurst(worldPos, new Color(1.00f, 0.80f, 0.26f), 28, speed: 30f * Mathf.Clamp(scale * 0.5f, 0.8f, 1.5f));
                });
            }

            // 4. Rajada radial de faíscas incandescentes e estilhaços (Stretched Billboard)
            SpawnSparkBurst(worldPos, new Color(1.00f, 0.68f, 0.20f), isBossExplosion ? 36 : 24, speed: 24f * scale);

            // 5. Áudio espacial atenuado por distância e travado por cooldown (variante pesada para Boss/Apex!)
            PlaySpaceExplosionSfx(worldPos, isBossExplosion);
        }

        private void SpawnSparkBurst(Vector3 worldPos, Color color, int count, float speed)
        {
            if (_worldRoot == null) return;
            var go = new GameObject("SpaceSparkBurstVfx");
            go.transform.SetParent(_worldRoot, true);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = false;
            m.playOnAwake = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.duration = 0.25f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
            m.maxParticles = count + 8;
            m.startColor = new ParticleSystem.MinMaxGradient(Color.white, color);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.55f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.35f), new GradientColorKey(new Color(0.8f, 0.18f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                if (_cometSparkMat == null) EnsureSculptedMissileAssets();
                pr.sharedMaterial = _cometSparkMat ?? SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.055f;
                pr.lengthScale = 2.6f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            ps.Play();

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = go,
                Age = 0f,
                Duration = 0.85f,
                StartScale = 1f,
                EndScale = 1f
            });
        }

        private static bool IsUsableBillboardShader(Shader sh)
        {
            return sh != null && sh.isSupported && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private Material CreateBillboardAdditiveMat(Texture2D tex, Color hdrCol)
        {
            var cosmicSh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle");
            if (!IsUsableBillboardShader(cosmicSh))
                cosmicSh = Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");
            if (IsUsableBillboardShader(cosmicSh))
            {
                var cmat = new Material(cosmicSh);
                bool hasCustomArt = tex != null && tex != _softSpaceDustTex;
                cmat.SetFloat("_Mode", 0f);
                cmat.SetFloat("_UseTex", hasCustomArt ? 1f : 0f);
                cmat.SetFloat("_SpikeStrength", hasCustomArt ? 0f : 0.35f);
                cmat.SetFloat("_CoreBoost", 1.0f);
                if (hasCustomArt) cmat.SetTexture("_MainTex", tex);
                cmat.SetColor("_TintColor", hdrCol);
                cmat.renderQueue = (int)RenderQueue.Transparent + 25;
                return cmat;
            }

            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!IsUsableBillboardShader(sh))
                sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsUsableBillboardShader(sh))
                sh = Shader.Find("Sprites/Default");
            if (!IsUsableBillboardShader(sh))
                return null;
            var mat = new Material(sh);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrCol);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 25;
            return mat;
        }

        private void SchedulePhaseFx(float delaySeconds, Action callback)
        {
            if (callback == null) return;
            _scheduledFx.Add(new ScheduledPhaseFx { Delay = Mathf.Max(0f, delaySeconds), Callback = callback });
        }

        private void TickScheduledPhaseFx(float dt)
        {
            for (int i = _scheduledFx.Count - 1; i >= 0; i--)
            {
                var item = _scheduledFx[i];
                item.Delay -= dt;
                if (item.Delay <= 0f)
                {
                    _scheduledFx.RemoveAt(i);
                    item.Callback?.Invoke();
                }
            }
        }

        private void TickTransientSpaceVfx(float dt)
        {
            Camera cam = FlightCamera;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            for (int i = _transientVfx.Count - 1; i >= 0; i--)
            {
                var fx = _transientVfx[i];
                fx.Age += dt;
                if (fx.Go == null || fx.Age >= fx.Duration)
                {
                    if (fx.Go != null) SafeDestroy(fx.Go);
                    if (fx.Mat != null) SafeDestroy(fx.Mat);
                    _transientVfx.RemoveAt(i);
                    continue;
                }

                float camFade = 1f;
                if (cam != null)
                {
                    float camDist = Vector3.Distance(camPos, fx.Go.transform.position);
                    camFade = Mathf.Clamp01((camDist - 18f) / 24f);
                }

                if (!fx.RendererResolved)
                {
                    fx.CachedRenderer = fx.Go.GetComponent<Renderer>();
                    fx.RendererResolved = true;
                }
                if (fx.CachedRenderer != null)
                    fx.CachedRenderer.enabled = camFade > 0.02f;

                float t = Mathf.Clamp01(fx.Age / fx.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                if (Mathf.Abs(fx.EndScale - fx.StartScale) > 0.001f)
                    fx.Go.transform.localScale = Vector3.one * Mathf.Lerp(fx.StartScale, fx.EndScale, easeOut);
                if (fx.FaceCamera && cam != null)
                    fx.Go.transform.rotation = cam.transform.rotation;
                if (fx.Mat != null)
                {
                    Color c = Color.Lerp(fx.StartColor, fx.EndColor, t);
                    c.a *= camFade;
                    if (fx.Mat.HasProperty("_BaseColor")) fx.Mat.SetColor("_BaseColor", c);
                    if (fx.Mat.HasProperty("_Color")) fx.Mat.SetColor("_Color", c);
                    if (fx.Mat.HasProperty("_TintColor")) fx.Mat.SetColor("_TintColor", c);
                }
                if (fx.FlashLight != null)
                    fx.FlashLight.intensity = Mathf.Lerp(fx.LightStartIntensity, 0f, t) * camFade;
            }
        }

        private void PushDamagePopup(Vector3 worldPos, string text, Color color, bool isCrit, bool isBig)
        {
            if (_damagePopups.Count >= 18) _damagePopups.RemoveAt(0);
            _damagePopups.Add(new SpaceDamagePopup
            {
                WorldPos = worldPos + UnityEngine.Random.insideUnitSphere * 0.65f,
                Velocity = Vector3.up * (isBig ? 5.2f : 3.6f),
                Text = text,
                Color = color,
                Age = 0f,
                Duration = isBig ? 1.35f : 0.95f,
                IsCrit = isCrit,
                IsBig = isBig
            });
            if (isCrit)
                PlanetDiscover.Presentation.UI.CriticalHitImpactBannerOverlay.TriggerCritical();
        }

        private void TickDamagePopups(float dt)
        {
            for (int i = _damagePopups.Count - 1; i >= 0; i--)
            {
                var p = _damagePopups[i];
                p.Age += dt;
                p.WorldPos += p.Velocity * dt;
                if (p.Age >= p.Duration)
                    _damagePopups.RemoveAt(i);
            }
        }

        private void ClearTransientSpaceVfx()
        {
            for (int i = 0; i < _transientVfx.Count; i++)
            {
                if (_transientVfx[i].Go != null) SafeDestroy(_transientVfx[i].Go);
                if (_transientVfx[i].Mat != null) SafeDestroy(_transientVfx[i].Mat);
            }
            _transientVfx.Clear();
            _scheduledFx.Clear();
            _damagePopups.Clear();
            if (_spaceCombatAudioSrc != null)
            {
                SafeDestroy(_spaceCombatAudioSrc.gameObject);
                _spaceCombatAudioSrc = null;
            }
            _lastSpaceExplosionSfxTime = -99f;
            _lastSpaceLaserSfxTime = -99f;
            ClearEnemyShipPbrCaches();
        }

        private void ClearActiveLasers()
        {
            for (int i = 0; i < _activeLasers.Count; i++)
            {
                if (_activeLasers[i].Go != null) SafeDestroy(_activeLasers[i].Go);
            }
            _activeLasers.Clear();

            for (int i = 0; i < _lingeringCometTails.Count; i++)
            {
                if (_lingeringCometTails[i].Go != null) SafeDestroy(_lingeringCometTails[i].Go);
            }
            _lingeringCometTails.Clear();
        }

        // =====================================================================
        // ENTRADA NOS PLANETAS ([F]) + INTERIOR MOCK ("EM BREVE" EM 7 IDIOMAS)
        // + COLONIZAÇÃO EXCLUSIVA COM A NAVE GOTA (mothership_droplet_flight)
        // =====================================================================

        private void HandlePlanetEntryRequest(CelestialBodyPhysicsState body)
        {
            if (body == null) return;
            ForceEndKillCamAndRestoreTimeScale();

            // Base Central Móvel: Nave-Mãe Planetária vagando pelo espaço — acoplar consolida todo o XP e salva como Checkpoint!
            if (string.Equals(body.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
            {
                long consolidatedXp = 0L;
                if (_session != null)
                {
                    _session.ConsolidateSessionXpAndSaveCheckpoint(
                        "Nave-Mãe Planetária · Base Central",
                        out consolidatedXp,
                        out _);
                }

                if (consolidatedXp > 0L)
                {
                    OnToastMessage?.Invoke(TLocal(
                        $"NAVE-MÃE PLANETÁRIA: +{consolidatedXp:N0} XP CONSOLIDADO E SALVO (CHECKPOINT)! Retornando à Base Central...",
                        $"PLANETARY MOTHERSHIP: +{consolidatedXp:N0} XP CONSOLIDATED & SAVED (CHECKPOINT)! Boarding Central Base..."));
                }
                else
                {
                    OnToastMessage?.Invoke(TLocal(
                        "NAVE-MÃE PLANETÁRIA: Checkpoint salvo! Embarcando na Base Central...",
                        "PLANETARY MOTHERSHIP: Checkpoint saved! Boarding Central Base..."));
                }
                RequestReturnToMotherShip();
                return;
            }

            // Hub Capital Orbital Áurea-Nexo (Vista Cósmica -> Mundo Jogável Scene_AureaNexo)
            if (string.Equals(body.BodyId, PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId, StringComparison.OrdinalIgnoreCase))
            {
                PlanetDiscover.Presentation.AureaNexo.AureaNexoRuntimeController.ReturnSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (!PlanetDiscover.Presentation.UI.MapTransitionLoadingController.TransitionToScene(
                        PlanetDiscover.Core.World.AureaNexoWorldData.SceneName,
                        PlanetDiscover.Core.World.AureaNexoWorldData.MapLoadingId,
                        _session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(PlanetDiscover.Core.World.AureaNexoWorldData.SceneName);
                }
                return;
            }

            // Terra Nova (planeta inicial): bloqueado enquanto houver naves inimigas em órbita
            if (!CanEnterPlanetNow(body.BodyId, out int remainingOrbitalShips))
            {
                OnToastMessage?.Invoke(TLocal(
                    TerraNovaOrbitalEntryRules.FormatBlockedToast(body.Name, remainingOrbitalShips, english: false),
                    TerraNovaOrbitalEntryRules.FormatBlockedToast(body.Name, remainingOrbitalShips, english: true)));
                return;
            }

            RoutePlanetEntryOrConquest(body);
        }

        public event Action<string> OnRequestPlanetaryConquestBattle;

        /// <summary>
        /// Valida todos os portões oficiais de progressão (História Cap. I..V + Nível do Herói + Motor de Dobra + Escudo
        /// Planetário via <see cref="StarGalaxySystem"/>) para os mundos mapeados das Fases 2–6 antes do pouso.
        /// Declarado ACIMA de <see cref="RoutePlanetEntryOrConquest"/> para análise estática e clareza.
        /// </summary>
        private bool IsMappedPlanetOpenNow(string planetId)
        {
            _lastPlanetGateBlockReasonPt = string.Empty;
            _lastPlanetGateBlockReasonEn = string.Empty;
            if (string.IsNullOrWhiteSpace(planetId))
                return false;
            if (DevModeController.IsDevModeEnabled)
                return true;

            int heroLevel = ResolveMainHeroLevel();
            int warpDockLevel = _session?.Upgrades != null ? _session.Upgrades.WarpDockLevel : 1;
            int shieldLevel = _session?.Upgrades != null ? _session.Upgrades.PlanetaryShieldLevel : 0;
            var galaxy = _session?.Galaxy;

            // Fase 2 — Vael-Mora (Oceania Prime / planet_oceania): exige Capítulo I + Ato II do Cosmos + requisitos StarGalaxySystem
            if (string.Equals(planetId, TerraNovaOrbitalEntryRules.VaelMoraSpacePlanetId, StringComparison.OrdinalIgnoreCase))
            {
                bool ch1Done = _session?.Journey != null && _session.Journey.Chapter01Completed;
                if (!PlanetDiscover.Core.VaelMora.VaelMoraFeatureRules.IsUnlockedByStory(ch1Done))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Vael-Mora / Cap. II): Conclua o Capítulo I (Khar-Dûn) antes de pousar em Vael-Mora.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Vael-Mora / Ch. II): Complete Chapter I (Khar-Dûn) before landing on Vael-Mora.";
                    return false;
                }
                bool act2OrLegacyDone = _session?.Journey != null && _session.Journey.IsStoryPlanetUnlockedByCosmicAct(TerraNovaOrbitalEntryRules.VaelMoraSpacePlanetId);
                if (!act2OrLegacyDone)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Vael-Mora / Cap. II): Conclua o tutorial da Nave-Mãe e vença o Ato II do Cosmos para liberar Vael-Mora.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Vael-Mora / Ch. II): Complete the Mothership tutorial and clear Cosmic Act II to unlock Vael-Mora.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet(TerraNovaOrbitalEntryRules.VaelMoraSpacePlanetId, warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 3 — Ferrum-IX (planet_ferrum): exige Capítulo II + Ato III do Cosmos + Nível/Dobra/Escudo via StarGalaxySystem
            if (TerraNovaOrbitalEntryRules.IsFerrumPlanetId(planetId)
                || string.Equals(planetId, "planet_ferrum", StringComparison.OrdinalIgnoreCase))
            {
                bool ch2Done = _session?.Journey != null && _session.Journey.Chapter02Completed;
                if (!ch2Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Ferrum-IX / Cap. III): Conclua o Capítulo II (Vael-Mora) para liberar Ferrum-IX.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Ferrum-IX / Ch. III): Complete Chapter II (Vael-Mora) to unlock Ferrum-IX.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_ferrum"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Ferrum-IX / Cap. III): Vença o Ato III do Cosmos (Assalto a Aetherion) para liberar o pouso em Ferrum-IX.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Ferrum-IX / Ch. III): Clear Cosmic Act III (Assault on Aetherion) to unlock landing on Ferrum-IX.";
                    return false;
                }
                var ferrumNode = galaxy?.GetPlanet("planet_ferrum");
                if (ferrumNode != null && heroLevel < ferrumNode.RequiredMinLevel)
                {
                    _lastPlanetGateBlockReasonPt = $"BLOQUEADO (Ferrum-IX): Exige Herói Nível {ferrumNode.RequiredMinLevel} (atual: Lv. {heroLevel}).";
                    _lastPlanetGateBlockReasonEn = $"LOCKED (Ferrum-IX): Requires Hero Level {ferrumNode.RequiredMinLevel} (current: Lv. {heroLevel}).";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_ferrum", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 4 — Nó-Zero (Aetherion / planet_cristal): exige Capítulo III + Ato IV do Cosmos + Nível/Dobra/Escudo
            if (TerraNovaOrbitalEntryRules.IsNoZeroPlanetId(planetId)
                || string.Equals(planetId, "planet_cristal", StringComparison.OrdinalIgnoreCase))
            {
                bool ch3Done = _session?.Journey != null && _session.Journey.Chapter03Completed;
                if (!ch3Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Nó-Zero / Cap. IV): Conclua o Capítulo III (Ferrum-IX) para liberar Nó-Zero.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (No-Zero / Ch. IV): Complete Chapter III (Ferrum-IX) to unlock No-Zero.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_cristal"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Nó-Zero / Cap. IV): Vença o Ato IV do Cosmos (O Horizonte do Leviatã) para liberar o pouso em Nó-Zero.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (No-Zero / Ch. IV): Clear Cosmic Act IV (Horizon of the Leviathan) to unlock landing on No-Zero.";
                    return false;
                }
                var noZeroNode = galaxy?.GetPlanet("planet_cristal");
                if (noZeroNode != null && heroLevel < noZeroNode.RequiredMinLevel)
                {
                    _lastPlanetGateBlockReasonPt = $"BLOQUEADO (Nó-Zero): Exige Herói Nível {noZeroNode.RequiredMinLevel} (atual: Lv. {heroLevel}).";
                    _lastPlanetGateBlockReasonEn = $"LOCKED (No-Zero): Requires Hero Level {noZeroNode.RequiredMinLevel} (current: Lv. {heroLevel}).";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_cristal", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 5 — Miragem de Vidro (Kharak Duna / planet_duna): exige Capítulo IV + Ato V do Cosmos + Nível/Warp/Shield
            if (TerraNovaOrbitalEntryRules.IsMiragemPlanetId(planetId)
                || string.Equals(planetId, "planet_duna", StringComparison.OrdinalIgnoreCase))
            {
                bool ch4Done = _session?.Journey != null && _session.Journey.Chapter04Completed;
                if (!ch4Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Miragem de Vidro / Cap. V): Conclua o Capítulo IV (Nó-Zero) para liberar Miragem de Vidro.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Glass Mirage / Ch. V): Complete Chapter IV (No-Zero) to unlock Glass Mirage.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_duna"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Miragem de Vidro / Cap. V): Vença o Ato V do Cosmos (Defesa da Arca Planetária) para liberar o pouso em Miragem de Vidro.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Glass Mirage / Ch. V): Clear Cosmic Act V (Defense of the Planetary Ark) to unlock landing on Glass Mirage.";
                    return false;
                }
                var miragemNode = galaxy?.GetPlanet("planet_duna");
                if (miragemNode != null && heroLevel < miragemNode.RequiredMinLevel)
                {
                    _lastPlanetGateBlockReasonPt = $"BLOQUEADO (Miragem de Vidro): Exige Herói Nível {miragemNode.RequiredMinLevel} (atual: Lv. {heroLevel}).";
                    _lastPlanetGateBlockReasonEn = $"LOCKED (Glass Mirage): Requires Hero Level {miragemNode.RequiredMinLevel} (current: Lv. {heroLevel}).";
                    return false;
                }
                int warpTier = galaxy?.Ship != null ? galaxy.Ship.WarpTier(warpDockLevel) : 1;
                if (miragemNode != null && warpTier < miragemNode.RequiredWarpTier)
                {
                    _lastPlanetGateBlockReasonPt = $"BLOQUEADO (Miragem de Vidro): Exige Motor de Dobra Tier {miragemNode.RequiredWarpTier} na Base.";
                    _lastPlanetGateBlockReasonEn = $"LOCKED (Glass Mirage): Requires Warp Drive Tier {miragemNode.RequiredWarpTier} at Base.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_duna", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 6 — Selva de Vyr (planet_vyr): exige Capítulo V + Ato VI do Cosmos + Nível/Warp/Shield
            if (TerraNovaOrbitalEntryRules.IsSelvaVyrPlanetId(planetId)
                || string.Equals(planetId, "planet_vyr", StringComparison.OrdinalIgnoreCase))
            {
                bool ch5Done = _session?.Journey != null && _session.Journey.Chapter05Completed;
                if (!ch5Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Selva de Vyr / Cap. VI): Conclua o Capítulo V (Miragem de Vidro) para liberar Selva de Vyr.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Vyr Jungle / Ch. VI): Complete Chapter V (Glass Mirage) to unlock Vyr Jungle.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_vyr"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Selva de Vyr / Cap. VI): Vença o Ato VI do Cosmos (Devorador de Mundos) para liberar o pouso em Selva de Vyr.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Vyr Jungle / Ch. VI): Clear Cosmic Act VI (World-Eater) to unlock landing on Vyr Jungle.";
                    return false;
                }
                var vyrNode = galaxy?.GetPlanet("planet_vyr");
                if (vyrNode != null && heroLevel < vyrNode.RequiredMinLevel)
                {
                    _lastPlanetGateBlockReasonPt = $"BLOQUEADO (Selva de Vyr): Exige Herói Nível {vyrNode.RequiredMinLevel} (atual: Lv. {heroLevel}).";
                    _lastPlanetGateBlockReasonEn = $"LOCKED (Vyr Jungle): Requires Hero Level {vyrNode.RequiredMinLevel} (current: Lv. {heroLevel}).";
                    return false;
                }
                int warpTier = galaxy?.Ship != null ? galaxy.Ship.WarpTier(warpDockLevel) : 1;
                int shieldTier = galaxy?.Ship != null ? galaxy.Ship.ShieldTier(shieldLevel) : 0;
                if (vyrNode != null && (warpTier < vyrNode.RequiredWarpTier || shieldTier < vyrNode.RequiredShieldTier))
                {
                    _lastPlanetGateBlockReasonPt = $"BLOQUEADO (Selva de Vyr): Exige Motor de Dobra Tier {vyrNode.RequiredWarpTier} e Escudo Planetário Tier {vyrNode.RequiredShieldTier}.";
                    _lastPlanetGateBlockReasonEn = $"LOCKED (Vyr Jungle): Requires Warp Drive Tier {vyrNode.RequiredWarpTier} and Planetary Shield Tier {vyrNode.RequiredShieldTier}.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_vyr", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 7 — Fenda dos Destroços (planet_fenda): exige Capítulo VI + Ato VII do Cosmos + StarGalaxySystem
            if (TerraNovaOrbitalEntryRules.IsFendaPlanetId(planetId)
                || string.Equals(planetId, "planet_fenda", StringComparison.OrdinalIgnoreCase))
            {
                bool ch6Done = _session?.Journey != null && _session.Journey.Chapter06Completed;
                if (!ch6Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Fenda dos Destroços / Cap. VII): Conclua o Capítulo VI (Selva de Vyr) para liberar a Fenda dos Destroços.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Debris Rift / Ch. VII): Complete Chapter VI (Vyr Jungle) to unlock the Debris Rift.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_fenda"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Fenda dos Destroços / Cap. VII): Vença o Ato VII do Cosmos para liberar o pouso.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Debris Rift / Ch. VII): Clear Cosmic Act VII to unlock landing.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_fenda", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 8 — Santuário do Eclipse (planet_eclipse): exige Capítulo VII + Ato VIII do Cosmos + StarGalaxySystem
            if (TerraNovaOrbitalEntryRules.IsEclipsePlanetId(planetId)
                || string.Equals(planetId, "planet_eclipse", StringComparison.OrdinalIgnoreCase))
            {
                bool ch7Done = _session?.Journey != null && _session.Journey.Chapter07Completed;
                if (!ch7Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Santuário do Eclipse / Cap. VIII): Conclua o Capítulo VII (Fenda dos Destroços) para liberar o Eclipse.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Eclipse Sanctuary / Ch. VIII): Complete Chapter VII (Debris Rift) to unlock Eclipse.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_eclipse"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Santuário do Eclipse / Cap. VIII): Vença o Ato VIII do Cosmos para liberar o pouso.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Eclipse Sanctuary / Ch. VIII): Clear Cosmic Act VIII to unlock landing.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_eclipse", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 9 — Mar de Névoa Ômega (planet_mar_nevoa): exige Capítulo VIII + Ato IX do Cosmos
            if (TerraNovaOrbitalEntryRules.IsMarDeNevoaPlanetId(planetId)
                || string.Equals(planetId, "planet_mar_nevoa", StringComparison.OrdinalIgnoreCase))
            {
                bool ch8Done = _session?.Journey != null && _session.Journey.Chapter08Completed;
                if (!ch8Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Mar de Névoa Ômega / Cap. IX): Conclua o Capítulo VIII (Eclipse Perpétuo) para liberar o Mar de Névoa.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Omega Mist Sea / Ch. IX): Complete Chapter VIII (Perpetual Eclipse) to unlock the Mist Sea.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_mar_nevoa"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Mar de Névoa Ômega / Cap. IX): Vença o Ato IX do Cosmos (3 Cargueiros Civis) para liberar o pouso.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Omega Mist Sea / Ch. IX): Clear Cosmic Act IX (3 Civilian Freighters) to unlock landing.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_mar_nevoa", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Fase 10 — Coração de ANU (planet_anu_core): exige Capítulo IX + Ato X do Cosmos + StarGalaxySystem
            if (TerraNovaOrbitalEntryRules.IsCoracaoAnuPlanetId(planetId)
                || string.Equals(planetId, "planet_anu_core", StringComparison.OrdinalIgnoreCase))
            {
                bool ch9Done = _session?.Journey != null && _session.Journey.Chapter09Completed;
                if (!ch9Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Coração de ANU / Cap. X): Conclua o Capítulo IX (Mar de Névoa Ômega) para liberar o Coração de ANU.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Heart of ANU / Ch. X): Complete Chapter IX (Omega Mist Sea) to unlock the Heart of ANU.";
                    return false;
                }
                if (!_session.Journey.IsStoryPlanetUnlockedByCosmicAct("planet_anu_core"))
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Coração de ANU / Cap. X): Vença o Ato X do Cosmos (Cidadela de Estase) para liberar o pouso.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Heart of ANU / Ch. X): Clear Cosmic Act X (Stasis Citadel) to unlock landing.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_anu_core", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            // Epílogo — Porto Livre de ANU (planet_porto_livre): exige Capítulo X concluído + StarGalaxySystem
            if (TerraNovaOrbitalEntryRules.IsPortoLivrePlanetId(planetId)
                || string.Equals(planetId, "planet_porto_livre", StringComparison.OrdinalIgnoreCase))
            {
                bool ch10Done = _session?.Journey != null && (_session.Journey.Chapter10Completed || _session.Journey.EpilogueCompleted);
                if (!ch10Done)
                {
                    _lastPlanetGateBlockReasonPt = "BLOQUEADO (Porto Livre de ANU / Epílogo): Conclua o Capítulo X (Coração de ANU) para abrir o Porto Livre.";
                    _lastPlanetGateBlockReasonEn = "LOCKED (Free Port of ANU / Epilogue): Complete Chapter X (Heart of ANU) to open the Free Port.";
                    return false;
                }
                if (galaxy != null && !galaxy.CanLandOnPlanet("planet_porto_livre", warpDockLevel, shieldLevel, heroLevel, out _lastPlanetGateBlockReasonPt, out _lastPlanetGateBlockReasonEn))
                    return false;
                return true;
            }

            return true;
        }

        /// <summary>Consulta pública dos portões de progressão para HUD/testes EditMode.</summary>
        public bool CanLandOnMappedPlanetNow(string planetId, out string blockReasonPt, out string blockReasonEn)
        {
            bool open = IsMappedPlanetOpenNow(planetId);
            blockReasonPt = _lastPlanetGateBlockReasonPt;
            blockReasonEn = _lastPlanetGateBlockReasonEn;
            return open;
        }

        // Planetas com mapa jogável já implementado (Terra Nova, Khar-Dûn, Vael-Mora, Ferrum-IX, Nó-Zero, Miragem, Selva Vyr)
        // entram no fluxo oficial (com portões de progressão); Planeta Secreto abre o Santuário do Éter jogável!
        private void RoutePlanetEntryOrConquest(CelestialBodyPhysicsState body)
        {
            if (body == null) return;

            // Planeta Secreto oficial (planet_secret_aether -> Scene_Secret_SantuarioEter, fallback OpenSecretPlanetSanctuary)
            if (TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(body.BodyId))
            {
                bool secretUnlocked = (_session != null && _session.SecretPlanetAetherUnlocked) || DevModeController.IsDevModeEnabled;
                if (secretUnlocked)
                {
                    if (TryEnterDedicatedSecretPlanetScene(body.BodyId))
                        return;
                    OpenSecretPlanetSanctuary();
                }
                else
                {
                    int pieces = _session != null ? _session.CosmicMapMinigamePiecesCollected : 0;
                    OnToastMessage?.Invoke(TLocal(
                        $"Santuário do Éter selado! Reúna 5/5 pedaços do Mapa Cósmico em Baús do Tesouro (atual: {pieces}/5).",
                        $"Aether Sanctuary sealed! Gather 5/5 Cosmic Map pieces from Treasure Chests (current: {pieces}/5)."));
                }
                return;
            }

            if (IsPlayableMappedPlanet(body.BodyId))
            {
                if (IsMappedPlanetOpenNow(body.BodyId))
                {
                    OnRequestLandOrConquerPlanet?.Invoke(body.BodyId);
                }
                else
                {
                    string pt = !string.IsNullOrEmpty(_lastPlanetGateBlockReasonPt)
                        ? _lastPlanetGateBlockReasonPt
                        : $"Acesso orbital bloqueado para {body.Name}. Complete o capítulo anterior e evolua sua Nave-Mãe.";
                    string en = !string.IsNullOrEmpty(_lastPlanetGateBlockReasonEn)
                        ? _lastPlanetGateBlockReasonEn
                        : $"Orbital landing locked for {body.Name}. Complete the previous chapter and upgrade your Mothership.";
                    OnToastMessage?.Invoke(TLocal(pt, en));
                }
                return;
            }

            bool isAlreadyConquered = _session?.PlanetConquest?.IsPlanetConquered(body.BodyId) ?? false;
            bool isGalaxyPlanet = _session?.Galaxy?.GetPlanet(body.BodyId) != null;
            bool isExtraCosmosConquestPlanet = StarGalaxySystem.IsExtraCosmosConquestPlanetId(body.BodyId);
            bool hasDedicatedSecretScene = SecretPlanetSceneCatalog.TryGetByPlanetId(body.BodyId, out _);
            bool isFrontierSurfacePlanet = FrontierPlanetSurfaceCatalog.IsFrontierSurfacePlanet(body.BodyId);

            // Para os 4 planetas secretos conquistáveis (cosmos_planet_14/17/19/25):
            // preserva o Briefing de Conquista em órbita quando ainda não conquistados em modo normal;
            // se já conquistados, em DevMode, ou sem handler de briefing, abre diretamente a cena dedicada
            // (que também contém o Portão de Conquista RTS [F]).
            if (hasDedicatedSecretScene && (isAlreadyConquered || DevModeController.IsDevModeEnabled || OnRequestPlanetaryConquestBattle == null || !isGalaxyPlanet))
            {
                if (TryEnterDedicatedSecretPlanetScene(body.BodyId))
                    return;
            }

            // Os 11 planetas de fronteira (planet_vulcan + 10 ExtraCosmosConquestPlanetIds) usam superfície 3D
            // jogável in-place via FrontierPlanetSurfaceRuntimeController:
            // - Já conquistados, em DevMode, ou sem handler de briefing: pousam diretamente na superfície 3D do bioma
            //   (que também oferece o Portão de Conquista RTS [F] para abrir o Briefing de Conquista).
            // - Ainda não conquistados em modo normal com handler: preservam o Briefing de Conquista em órbita.
            if (isFrontierSurfacePlanet && (isAlreadyConquered || DevModeController.IsDevModeEnabled || OnRequestPlanetaryConquestBattle == null))
            {
                OpenFrontierPlanetSurface(body);
                return;
            }

            // Mundos conquistáveis sem cena dedicada: planetas da galáxia (ex.: planet_vulcan)
            // e os 10 mundos extras não-secretos do Cosmos (cosmos_planet_12..24, jupiter).
            if (!isAlreadyConquered && (isGalaxyPlanet || isExtraCosmosConquestPlanet) && OnRequestPlanetaryConquestBattle != null)
            {
                if (isExtraCosmosConquestPlanet && !isGalaxyPlanet)
                    _session?.Galaxy?.EnsureExtraConquestPlanetRegistered(body.BodyId);
                OnRequestPlanetaryConquestBattle.Invoke(body.BodyId);
                return;
            }

            // Reentrada em planeta já conquistado sem cena dedicada nem superfície 3D de fronteira:
            // encaminha para o Modo Colônia/Base na superfície em vez do interior mock "EM BREVE".
            if (isAlreadyConquered && !hasDedicatedSecretScene && !isFrontierSurfacePlanet && (isGalaxyPlanet || isExtraCosmosConquestPlanet) && OnRequestLandOrConquerPlanet != null)
            {
                if (isExtraCosmosConquestPlanet && !isGalaxyPlanet)
                    _session?.Galaxy?.EnsureExtraConquestPlanetRegistered(body.BodyId);
                OnRequestLandOrConquerPlanet.Invoke(body.BodyId);
                return;
            }

            if (hasDedicatedSecretScene && TryEnterDedicatedSecretPlanetScene(body.BodyId))
                return;

            if (isFrontierSurfacePlanet)
            {
                OpenFrontierPlanetSurface(body);
                return;
            }

            OpenMockPlanetInterior(body);
        }

        private void OpenFrontierPlanetSurface(CelestialBodyPhysicsState body)
        {
            if (body == null) return;
            StopMissileLockAudioAndReset();
            _dualLaserVfx?.ForceStopImmediate();
            ForceEndKillCamAndRestoreTimeScale();
            ApplyJetFlightCursorLock(false);

            string targetPlanetId = body.BodyId;
            if (_activeFrontierSurface != null)
            {
                var previousSurface = _activeFrontierSurface;
                _activeFrontierSurface = null;
                IsInsideFrontierPlanetSurface = false;
                IsInsideMockPlanet = false;
                previousSurface.ExitToOrbit();
            }

            IsInsideMockPlanet = true;
            IsInsideFrontierPlanetSurface = true;
            ActiveMockPlanetId = targetPlanetId;
            ActiveMockPlanetName = body.Name;
            _dropletColonizeAnimTime = -1f;

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.None;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(false);

            OnFrontierSurfaceStateChanged?.Invoke(true);

            var launched = FrontierPlanetSurfaceRuntimeController.LaunchInPlace(
                targetPlanetId,
                _session,
                onReturnToOrbit: () => RestoreFromFrontierPlanetSurface(showReturnToast: true),
                onLaunchConquest: conquestPlanetId =>
                {
                    RestoreFromFrontierPlanetSurface(showReturnToast: false);
                    string resolvedId = !string.IsNullOrWhiteSpace(conquestPlanetId) ? conquestPlanetId : targetPlanetId;
                    if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(resolvedId) && _session?.Galaxy?.GetPlanet(resolvedId) == null)
                        _session?.Galaxy?.EnsureExtraConquestPlanetRegistered(resolvedId);
                    OnRequestPlanetaryConquestBattle?.Invoke(resolvedId);
                });

            if (launched == null)
            {
                RestoreFromFrontierPlanetSurface(showReturnToast: false);
                return;
            }

            if (IsInsideFrontierPlanetSurface)
                _activeFrontierSurface = launched;
        }

        private void RestoreFromFrontierPlanetSurface(bool showReturnToast)
        {
            if (!IsInsideFrontierPlanetSurface && _activeFrontierSurface == null && !IsInsideMockPlanet)
                return;

            _activeFrontierSurface = null;
            IsInsideFrontierPlanetSurface = false;
            IsInsideMockPlanet = false;
            ActiveMockPlanetId = null;
            ActiveMockPlanetName = null;
            _dropletColonizeAnimTime = -1f;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(IsActive);

            SnapCameraBehindShip();
            RefreshConquestRings();
            OnFrontierSurfaceStateChanged?.Invoke(false);

            if (showReturnToast)
                OnToastMessage?.Invoke(TLocal("Retornou ao Espaço 3D na Nave Base.", "Returned to 3D Space in the Base Ship."));
        }

        private bool TryEnterDedicatedSecretPlanetScene(string planetId)
        {
            if (!SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec))
                return false;
            if (!Application.isPlaying || !Application.CanStreamedLevelBeLoaded(spec.SceneName))
                return false;

            if (_session != null)
            {
                _session.CurrentSaveSceneName = spec.SceneName;
                _session.CurrentSaveLocationLabel = spec.LocationLabelPt;
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }

            if (!PlanetDiscover.Presentation.UI.MapTransitionLoadingController.TransitionToScene(
                    spec.SceneName,
                    spec.LoadingMapId,
                    _session))
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    spec.SceneName,
                    UnityEngine.SceneManagement.LoadSceneMode.Single);
            }
            return true;
        }

        private static bool IsPlayableMappedPlanet(string planetId)
        {
            return TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId(planetId);
        }

        private void OpenMockPlanetInterior(CelestialBodyPhysicsState body)
        {
            if (body != null && FrontierPlanetSurfaceCatalog.IsFrontierSurfacePlanet(body.BodyId))
            {
                OpenFrontierPlanetSurface(body);
                return;
            }

            StopMissileLockAudioAndReset();
            IsInsideMockPlanet = true;
            ActiveMockPlanetId = body.BodyId;
            ActiveMockPlanetName = body.Name;
            _dropletColonizeAnimTime = -1f;
            _mockColonizedThisVisit = IsPlanetColonized(body.BodyId);

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(false);

            BuildMockPlanetScene(body);
            EnsureMockOverlayUi();
            RefreshMockOverlayTexts();

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.Flex;

            if (_flightCamera != null)
            {
                _flightCamera.transform.position = MockPlanetOriginOffset + new Vector3(0f, 11f, -24f);
                _flightCamera.transform.LookAt(MockPlanetOriginOffset + new Vector3(0f, 3.2f, 0f), Vector3.up);
                _flightCamera.fieldOfView = 62f;
            }

            OnToastMessage?.Invoke($"{body.Name} — {GetComingSoonText()}");
        }

        public void ExitMockPlanetInterior()
        {
            if (_activeFrontierSurface != null)
            {
                var surface = _activeFrontierSurface;
                _activeFrontierSurface = null;
                surface.ExitToOrbit();
                RestoreFromFrontierPlanetSurface(showReturnToast: false);
                return;
            }
            if (IsInsideFrontierPlanetSurface)
            {
                RestoreFromFrontierPlanetSurface(showReturnToast: true);
                return;
            }
            if (!IsInsideMockPlanet) return;
            IsInsideMockPlanet = false;
            ActiveMockPlanetId = null;
            ActiveMockPlanetName = null;
            _dropletColonizeAnimTime = -1f;

            if (_mockPlanetRoot != null)
            {
                SafeDestroy(_mockPlanetRoot);
                _mockPlanetRoot = null;
                _dropletColonizerObj = null;
            }
            ClearMockPlanetRuntimeMaterials();

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.None;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(IsActive);

            SnapCameraBehindShip();
            RefreshConquestRings();
            OnToastMessage?.Invoke(TLocal("Retornou ao Espaço 3D na Nave Base.", "Returned to 3D Space in the Base Ship."));
        }

        private void ClearMockPlanetRuntimeMaterials()
        {
            if (_activeFrontierSurface != null)
            {
                var surface = _activeFrontierSurface;
                _activeFrontierSurface = null;
                bool wasFrontier = IsInsideFrontierPlanetSurface;
                IsInsideFrontierPlanetSurface = false;
                if (wasFrontier)
                {
                    IsInsideMockPlanet = false;
                    ActiveMockPlanetId = null;
                    ActiveMockPlanetName = null;
                }
                surface.ExitToOrbit();
            }
            for (int i = 0; i < _mockPlanetRuntimeMaterials.Count; i++)
                SafeDestroy(_mockPlanetRuntimeMaterials[i]);
            _mockPlanetRuntimeMaterials.Clear();
        }

        private void BuildMockPlanetScene(CelestialBodyPhysicsState body)
        {
            if (_mockPlanetRoot != null)
                SafeDestroy(_mockPlanetRoot);
            ClearMockPlanetRuntimeMaterials();

            _mockPlanetRoot = new GameObject($"MockPlanetInterior_{body.BodyId}");
            _mockPlanetRoot.transform.SetParent(transform, false);
            _mockPlanetRoot.transform.position = MockPlanetOriginOffset;

            Color themeTint = Color.HSVToRGB((Mathf.Abs(body.VisualPlanetIndex) * 0.137f) % 1f, 0.36f, 0.42f);

            // Plataforma circular planetária AAA (space_sanctum_platform 16m < 24m + space_colony_beacon, zero primitivas!)
            var platform = InstantiateSpacePropOrSmoothFallback(
                "Models/SpaceProps/space_sanctum_platform",
                "MockPlanetSurfacePad",
                _mockPlanetRoot.transform,
                fitTargetRadius: 0f);
            platform.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            platform.transform.localScale = Vector3.one;
            if (_litTemplate != null)
            {
                var mat = new Material(_litTemplate);
                mat.SetColor("_BaseColor", themeTint);
                _mockPlanetRuntimeMaterials.Add(mat);
                foreach (var pr in platform.GetComponentsInChildren<Renderer>(true))
                {
                    if (pr != null) pr.sharedMaterial = mat;
                }
            }

            var colonyBeacon = InstantiateSpacePropOrSmoothFallback(
                "Models/SpaceProps/space_colony_beacon",
                "MockPlanetColonyBeacon",
                _mockPlanetRoot.transform,
                fitTargetRadius: 0f);
            colonyBeacon.transform.localPosition = new Vector3(3.4f, 0f, 2.8f);
            colonyBeacon.transform.localScale = Vector3.one * 0.85f;

            // Anel holográfico de pouso / setor em construção
            BuildRingLine(_mockPlanetRoot.transform, "MockLandingRing", 11.5f, new Color(0.22f, 0.90f, 1.00f, 0.80f), 0.22f);

            // Luz direcional dedicada do ambiente mock
            var lightGo = new GameObject("MockPlanetSunLight");
            lightGo.transform.SetParent(_mockPlanetRoot.transform, false);
            lightGo.transform.localRotation = Quaternion.Euler(42f, -35f, 0f);
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = Color.Lerp(Color.white, themeTint, 0.30f);
            dirLight.intensity = 1.65f;

            // Se já colonizado, já exibe a Nave Gota pousada no setor
            if (_mockColonizedThisVisit)
                SpawnDropletColonizerShip(landedImmediately: true);
        }

        private void SpawnDropletColonizerShip(bool landedImmediately)
        {
            if (_mockPlanetRoot == null) return;
            if (_dropletColonizerObj != null) SafeDestroy(_dropletColonizerObj);

            // A nave em forma de gota (mothership_droplet_flight) é usada EXCLUSIVAMENTE na colonização de planetas!
            var prefab = Resources.Load<GameObject>("Models/Buildings/mothership_droplet_flight");
            _dropletColonizerObj = new GameObject("DropletColonizationShip");
            _dropletColonizerObj.transform.SetParent(_mockPlanetRoot.transform, false);
            _dropletColonizerObj.transform.localPosition = landedImmediately
                ? new Vector3(0f, 3.2f, 0f)
                : new Vector3(0f, 38f, 0f);

            if (prefab != null)
            {
                var model = Instantiate(prefab, _dropletColonizerObj.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = prefab.transform.localRotation;
                FitAndCenterVisualModel(model, 4.2f);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(model, "mothership_droplet_flight");
            }
            else
            {
                var fallback = InstantiateSpacePropOrSmoothFallback(
                    "Models/SpaceProps/space_colony_beacon",
                    "DropletColonizationFallbackBeacon",
                    _dropletColonizerObj.transform,
                    fitTargetRadius: 3.2f);
                var renderers = fallback.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0 && _litTemplate != null)
                {
                    var mat = new Material(_litTemplate);
                    mat.SetColor("_BaseColor", new Color(0.84f, 0.92f, 1.00f));
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.24f, 0.85f, 1.00f) * 0.9f);
                    _mockPlanetRuntimeMaterials.Add(mat);
                    for (int ri = 0; ri < renderers.Length; ri++)
                        renderers[ri].sharedMaterial = mat;
                }
            }
        }

        private void TriggerDropletColonization()
        {
            if (IsInsideFrontierPlanetSurface || _activeFrontierSurface != null) return;
            if (!IsInsideMockPlanet || _mockColonizedThisVisit) return;
            _mockColonizedThisVisit = true;
            if (!string.IsNullOrEmpty(ActiveMockPlanetId))
            {
                if (_session != null)
                    _session.MarkExplorationPlanetColonized(ActiveMockPlanetId);
                else
                    _fallbackColonizedExplorationPlanets.Add(ActiveMockPlanetId);
            }
            _dropletColonizeAnimTime = 0f;

            SpawnDropletColonizerShip(landedImmediately: false);

            // Dispersa temporariamente os guardas inimigos remanescentes deste planeta no mapa espacial (zero GC)
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsSectorRoamer && g.IsAlive && string.Equals(g.PlanetId, ActiveMockPlanetId, StringComparison.OrdinalIgnoreCase))
                {
                    g.IsAlive = false;
                    g.IsChasing = false;
                    g.RespawnTimer = 45f;
                    if (_lockedEnemy == g) _lockedEnemy = null;
                    if (g.Root != null)
                    {
                        ApplyGuardThrusters(g, 0f, Time.time, 0f);
                        g.Trail?.Clear();
                        g.Root.gameObject.SetActive(false);
                    }
                }
            }

            RefreshMockOverlayTexts();
            OnToastMessage?.Invoke(TLocal(
                $"Nave Gota descendo para colonizar {ActiveMockPlanetName}!",
                $"Droplet Ship descending to colonize {ActiveMockPlanetName}!"));
        }

        private void TickMockPlanetInterior(float dt)
        {
            if (_activeFrontierSurface != null)
                return;
            if (IsInsideFrontierPlanetSurface)
            {
                RestoreFromFrontierPlanetSurface(showReturnToast: false);
                return;
            }

            // Animação de descida da Nave Gota de colonização
            if (_dropletColonizerObj != null)
            {
                if (_dropletColonizeAnimTime >= 0f && _dropletColonizeAnimTime < 2.2f)
                {
                    _dropletColonizeAnimTime += dt;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_dropletColonizeAnimTime / 2.2f));
                    _dropletColonizerObj.transform.localPosition = Vector3.Lerp(
                        new Vector3(0f, 38f, 0f),
                        new Vector3(0f, 3.2f, 0f),
                        t);
                }
                _dropletColonizerObj.transform.Rotate(Vector3.up, dt * 16f, Space.Self);
            }

            // Câmera orbital suave ao redor do setor mock do planeta
            if (_flightCamera != null)
            {
                float angle = Time.unscaledTime * 0.22f;
                Vector3 camPos = MockPlanetOriginOffset + new Vector3(
                    Mathf.Sin(angle) * 24f,
                    10.5f,
                    -Mathf.Cos(angle) * 24f);
                _flightCamera.transform.position = camPos;
                _flightCamera.transform.LookAt(MockPlanetOriginOffset + new Vector3(0f, 3.2f, 0f), Vector3.up);
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.fKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    ExitMockPlanetInterior();
                else if (kb.cKey.wasPressedThisFrame && !_mockColonizedThisVisit)
                    TriggerDropletColonization();
            }
        }

        private void EnsureMockOverlayUi()
        {
            if (_mockOverlayRoot != null) return;

            var docGo = new GameObject("MockPlanetInteriorOverlay");
            docGo.transform.SetParent(transform, false);
            _mockOverlayDoc = docGo.AddComponent<UIDocument>();
            _mockOverlayDoc.sortingOrder = 140;

            var panelSettings = Resources.Load<PanelSettings>("UI/RuntimePanelSettings")
                             ?? ScriptableObject.CreateInstance<PanelSettings>();
            _mockOverlayDoc.panelSettings = panelSettings;

            var root = _mockOverlayDoc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            _mockOverlayRoot = new VisualElement();
            _mockOverlayRoot.style.position = Position.Absolute;
            _mockOverlayRoot.style.left = 0;
            _mockOverlayRoot.style.right = 0;
            _mockOverlayRoot.style.top = 0;
            _mockOverlayRoot.style.bottom = 0;
            _mockOverlayRoot.style.justifyContent = Justify.FlexEnd;
            _mockOverlayRoot.style.alignItems = Align.Center;
            _mockOverlayRoot.style.paddingBottom = 42;
            _mockOverlayRoot.pickingMode = PickingMode.Ignore;
            root.Add(_mockOverlayRoot);

            var card = new VisualElement();
            card.style.width = 580;
            card.style.paddingLeft = 26;
            card.style.paddingRight = 26;
            card.style.paddingTop = 20;
            card.style.paddingBottom = 20;
            card.style.backgroundColor = new Color(0.04f, 0.07f, 0.14f, 0.92f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            Color border = new Color(0.22f, 0.88f, 1.00f, 0.85f);
            card.style.borderTopColor = border;
            card.style.borderBottomColor = border;
            card.style.borderLeftColor = border;
            card.style.borderRightColor = border;
            card.style.borderTopLeftRadius = 10;
            card.style.borderTopRightRadius = 10;
            card.style.borderBottomLeftRadius = 10;
            card.style.borderBottomRightRadius = 10;
            card.style.alignItems = Align.Center;
            _mockOverlayRoot.Add(card);

            _mockComingSoonBadge = new Label();
            _mockComingSoonBadge.style.fontSize = 18;
            _mockComingSoonBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _mockComingSoonBadge.style.color = new Color(1.00f, 0.84f, 0.28f);
            _mockComingSoonBadge.style.backgroundColor = new Color(0.28f, 0.19f, 0.04f, 0.90f);
            _mockComingSoonBadge.style.paddingLeft = 18;
            _mockComingSoonBadge.style.paddingRight = 18;
            _mockComingSoonBadge.style.paddingTop = 5;
            _mockComingSoonBadge.style.paddingBottom = 5;
            _mockComingSoonBadge.style.borderTopLeftRadius = 6;
            _mockComingSoonBadge.style.borderTopRightRadius = 6;
            _mockComingSoonBadge.style.borderBottomLeftRadius = 6;
            _mockComingSoonBadge.style.borderBottomRightRadius = 6;
            _mockComingSoonBadge.style.marginBottom = 10;
            card.Add(_mockComingSoonBadge);

            _mockTitleLabel = new Label();
            _mockTitleLabel.style.fontSize = 24;
            _mockTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _mockTitleLabel.style.color = Color.white;
            _mockTitleLabel.style.marginBottom = 6;
            card.Add(_mockTitleLabel);

            _mockSubtitleLabel = new Label();
            _mockSubtitleLabel.style.fontSize = 14;
            _mockSubtitleLabel.style.color = new Color(0.78f, 0.88f, 0.96f);
            _mockSubtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _mockSubtitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _mockSubtitleLabel.style.marginBottom = 16;
            card.Add(_mockSubtitleLabel);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            card.Add(btnRow);

            _mockColonizeBtn = new Button(TriggerDropletColonization);
            _mockColonizeBtn.style.height = 38;
            _mockColonizeBtn.style.paddingLeft = 18;
            _mockColonizeBtn.style.paddingRight = 18;
            _mockColonizeBtn.style.marginRight = 12;
            _mockColonizeBtn.style.backgroundColor = new Color(0.14f, 0.56f, 0.44f, 0.96f);
            _mockColonizeBtn.style.color = Color.white;
            _mockColonizeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btnRow.Add(_mockColonizeBtn);

            _mockReturnBtn = new Button(ExitMockPlanetInterior);
            _mockReturnBtn.style.height = 38;
            _mockReturnBtn.style.paddingLeft = 18;
            _mockReturnBtn.style.paddingRight = 18;
            _mockReturnBtn.style.backgroundColor = new Color(0.16f, 0.30f, 0.52f, 0.96f);
            _mockReturnBtn.style.color = Color.white;
            _mockReturnBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btnRow.Add(_mockReturnBtn);

            _mockOverlayRoot.style.display = DisplayStyle.None;
        }

        private void RefreshMockOverlayTexts()
        {
            if (_mockOverlayRoot == null) return;

            string comingSoon = GetComingSoonText();
            _mockComingSoonBadge.text = comingSoon.ToUpperInvariant();
            _mockTitleLabel.text = ActiveMockPlanetName ?? "PLANETA";
            _mockSubtitleLabel.text = _mockColonizedThisVisit
                ? TLocal(
                    $"{comingSoon} — Cenário interno em desenvolvimento. Nave Gota de colonização estabelecida em órbita.",
                    $"{comingSoon} — Planet interior map under construction. Droplet colonization ship deployed.")
                : TLocal(
                    $"{comingSoon} — O mapa interno deste planeta ainda não foi criado. Você já pode testar a colonização com a Nave Gota!",
                    $"{comingSoon} — This planet's interior map has not been built yet. You can already deploy the Droplet Ship to colonize!");

            _mockColonizeBtn.text = _mockColonizedThisVisit
                ? TLocal("[OK] PLANETA COLONIZADO (NAVE GOTA)", "[OK] PLANET COLONIZED (DROPLET SHIP)")
                : TLocal("[C] COLONIZAR (NAVE GOTA)", "[C] COLONIZE (DROPLET SHIP)");
            _mockColonizeBtn.SetEnabled(!_mockColonizedThisVisit);

            _mockReturnBtn.text = TLocal("[F / ESC] VOLTAR AO ESPAÇO", "[F / ESC] RETURN TO SPACE");
        }

        private static string GetComingSoonText()
        {
            return LocalizationCatalog.T("Em breve", "Coming soon", GameSettingsManager.CurrentLanguage);
        }

        private static string TLocal(string ptBr, string en)
        {
            return LocalizationCatalog.T(ptBr, en, GameSettingsManager.CurrentLanguage);
        }
    }
}
