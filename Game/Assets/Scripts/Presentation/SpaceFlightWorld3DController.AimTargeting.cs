using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public struct SpaceMissionMarkerSnapshot
    {
        public SpaceMissileTargetKind Kind;
        public int Index;
        public string Id;
        public string DisplayName;
        public string RoleTag;
        public Vector3 WorldPos;
        public float DistanceMeters;
        public float Hp;
        public float MaxHp;
        public bool IsBoss;
    }

    /// <summary>
    /// Sistema unificado de mira pela reticula central, registro de acerto recente,
    /// travamento manual ([R]), destino unico de misseis guiados e marcadores de missao
    /// entre todos os 3 registros hostis (Guardas/Piratas, Monstros Espaciais e Frota Arconte).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private const int MaxActiveMissionMarkers = 12;
        private const float GuardAimMaxRangeMeters = 850f;
        private const float GuardBaseHitRadiusMeters = 4.3f;
        private const float GuardBossHitRadiusMeters = 6.8f;
        private const float FleetBaseHitRadiusMeters = 5.2f;
        private const float FleetFallbackVisualRadiusMeters = 4.2f;
        private const float FleetHitRadiusMetaScale = 1.45f;
        private const float MonsterMinHitRadiusMeters = 3.5f;
        private const float MonsterFallbackHitRadiusMeters = 6.0f;
        private const float AimLeadProjectileSpeed = 235f;
        private const float AimLeadMaxSeconds = 1.35f;

        private readonly List<SpaceAimCandidate> _aimCandidates = new List<SpaceAimCandidate>(64);
        private readonly List<SpaceMissionMarkerSnapshot> _missionMarkers = new List<SpaceMissionMarkerSnapshot>(16);
        private readonly List<int> _sortedMissionCandidateIndices = new List<int>(16);
        private readonly List<float> _sortedMissionDistSq = new List<float>(16);

        public IReadOnlyList<SpaceMissionMarkerSnapshot> ActiveMissionMarkers => _missionMarkers;

        private SpaceMissileTargetKind _recentHitTargetKind;
        private int _recentHitTargetIndex = -1;
        private string _recentHitTargetId = string.Empty;
        private float _recentHitTargetTimer;

        private bool _manualTargetPinned;
        private SpaceMissileTargetKind _manualTargetKind;
        private int _manualTargetIndex = -1;
        private string _manualTargetId = string.Empty;
        private bool _suppressRecentHit;

        private SpaceMissileTargetKind _lastLockSfxKind;
        private int _lastLockSfxIndex = -1;
        private string _lastLockSfxId = string.Empty;
        private float _lastLockSfxUnscaledTime = -999f;
        private const float TargetLockSfxCooldownSec = 0.45f;

        internal static string BuildGuardAimId(int index, EnemyGuardShip g)
        {
            if (g == null)
            {
                return $"guard:{index}::";
            }

            return $"guard:{index}:{g.PlanetId ?? string.Empty}:{g.ShipRole ?? string.Empty}";
        }

        internal static string BuildSpaceMonsterAimId(int index, SpaceMonsterEntity m)
        {
            string speciesId = (m != null && m.Species != null) ? (m.Species.SpeciesId ?? string.Empty) : string.Empty;
            int instanceIndex = m != null ? m.InstanceIndex : 0;
            return $"monster:{index}:{speciesId}:{instanceIndex}";
        }

        private static string BuildFleetAimId(int index, FleetShipRuntimeMeta meta)
        {
            string catalogId = meta != null ? (meta.ShipCatalogId ?? string.Empty) : string.Empty;
            string callsign = meta != null ? (meta.Callsign ?? string.Empty) : string.Empty;
            return $"fleet:{index}:{catalogId}:{callsign}";
        }

        internal void ClearAimTargetingState()
        {
            ClearRecentHitTarget();
            ClearManualPinnedTarget();
            _lastLockSfxKind = SpaceMissileTargetKind.None;
            _lastLockSfxIndex = -1;
            _lastLockSfxId = string.Empty;
            _suppressRecentHit = false;
            _aimCandidates.Clear();
            _missionMarkers.Clear();
            _sortedMissionCandidateIndices.Clear();
            _sortedMissionDistSq.Clear();
        }

        internal void SetSuppressRecentHit(bool suppress) => _suppressRecentHit = suppress;

        internal void SetManualPinnedTarget(SpaceMissileTargetKind kind, int index, string id)
        {
            if (kind == SpaceMissileTargetKind.None || index < 0)
            {
                ClearManualPinnedTarget();
                return;
            }

            _manualTargetPinned = true;
            _manualTargetKind = kind;
            _manualTargetIndex = index;
            _manualTargetId = id ?? string.Empty;
        }

        internal void ClearManualPinnedTarget()
        {
            _manualTargetPinned = false;
            _manualTargetKind = SpaceMissileTargetKind.None;
            _manualTargetIndex = -1;
            _manualTargetId = string.Empty;
        }

        internal void NotifyPlayerHitHostile(SpaceMissileTargetKind kind, int index, string id)
        {
            if (_suppressRecentHit)
            {
                return;
            }

            if (kind == SpaceMissileTargetKind.None || index < 0)
            {
                return;
            }

            string normalizedId = id ?? string.Empty;
            _recentHitTargetKind = kind;
            _recentHitTargetIndex = index;
            _recentHitTargetId = normalizedId;
            _recentHitTargetTimer = SpaceAimTargetingRules.DefaultRecentHitTtlSec;

            if (_manualTargetPinned && !MatchesAimKey(_manualTargetKind, _manualTargetIndex, _manualTargetId, kind, index, normalizedId))
            {
                ClearManualPinnedTarget();
            }

            ApplyExclusiveLockKey(kind, index);

            if (_shipRoot != null)
            {
                UpdateUnifiedTargetLockAndMissionMarkers(_shipRoot.transform.position, 0f);
            }
        }

        internal void NotifyHostileInvalidated(SpaceMissileTargetKind kind, int index, string id)
        {
            string normalizedId = id ?? string.Empty;

            if (_recentHitTargetTimer > 0f && MatchesAimKey(_recentHitTargetKind, _recentHitTargetIndex, _recentHitTargetId, kind, index, normalizedId))
            {
                ClearRecentHitTarget();
            }

            if (_manualTargetPinned && MatchesAimKey(_manualTargetKind, _manualTargetIndex, _manualTargetId, kind, index, normalizedId))
            {
                ClearManualPinnedTarget();
            }

            if (kind == SpaceMissileTargetKind.Guard && index >= 0 && index < _enemyGuards.Count && _lockedEnemy == _enemyGuards[index])
            {
                _lockedEnemy = null;
            }
            else if (kind == SpaceMissileTargetKind.SpaceMonster && _lockedSpaceMonsterIndex == index)
            {
                _lockedSpaceMonsterIndex = -1;
            }
            else if (kind == SpaceMissileTargetKind.FleetHostile && _lockedFleetHostileIndex == index)
            {
                _lockedFleetHostileIndex = -1;
            }

            CombatState?.MissileLock?.NotifyTargetInvalidated(kind, normalizedId, index);
        }

        internal bool TryGetCameraAimRay(out Vector3 origin, out Vector3 dir)
        {
            if (_shipRoot == null)
            {
                origin = Vector3.zero;
                dir = Vector3.forward;
                return false;
            }

            Camera cam = FlightCamera;
            if (cam != null && cam.transform.forward.sqrMagnitude > 0.0001f)
            {
                Vector3 camPos = cam.transform.position;
                Vector3 camFwd = cam.transform.forward.normalized;
                float depth = Mathf.Max(0f, Vector3.Dot(_shipRoot.transform.position - camPos, camFwd));
                origin = camPos + camFwd * depth;
                dir = camFwd;
                return true;
            }

            origin = _shipRoot.transform.position;
            Vector3 shipFwd = _shipRoot.transform.forward;
            dir = shipFwd.sqrMagnitude > 0.0001f ? shipFwd.normalized : Vector3.forward;
            return true;
        }

        internal bool IsFleetAgentMissionTarget(int agentIndex)
        {
            if (agentIndex < 0)
            {
                return false;
            }

            if (IsCosmicStoryBattleActive)
            {
                return true;
            }

            if (_storyBossAgentIndices.Contains(agentIndex))
            {
                return true;
            }

            if (agentIndex < _fleetShipMetas.Count && _fleetShipMetas[agentIndex] != null && _fleetShipMetas[agentIndex].IsBoss)
            {
                return true;
            }

            if (IsMothershipDefenseMissionActive)
            {
                for (int i = 0; i < _msFleetThreats.Count; i++)
                {
                    if (_msFleetThreats[i].AgentIndex == agentIndex)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsGuardMissionTarget(EnemyGuardShip g)
        {
            return g != null && (g.IsBoss || (IsMothershipDefenseMissionActive && g.AttackingMothership));
        }

        private bool IsSpaceMonsterMissionTarget(SpaceMonsterEntity m)
        {
            return m != null
                && ((m.Species != null && m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss)
                    || (IsMothershipDefenseMissionActive && m.AttackingMothership));
        }

        private void BuildUnifiedAimCandidates(Vector3 playerPos)
        {
            _aimCandidates.Clear();
            _missionMarkers.Clear();
            _sortedMissionCandidateIndices.Clear();
            _sortedMissionDistSq.Clear();

            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                EnemyGuardShip g = _enemyGuards[i];
                if (g == null || !g.IsAlive || g.Root == null)
                {
                    continue;
                }

                Vector3 pos = g.Root.position;
                Vector3 vel = g.Velocity;
                _aimCandidates.Add(new SpaceAimCandidate
                {
                    Kind = SpaceMissileTargetKind.Guard,
                    Id = BuildGuardAimId(i, g),
                    Index = i,
                    DisplayName = TLocal(g.DisplayNamePt, g.DisplayNameEn),
                    RoleTag = TLocal(g.RoleTagPt, g.RoleTagEn),
                    Position = new CosmicVec3(pos.x, pos.y, pos.z),
                    Velocity = new CosmicVec3(vel.x, vel.y, vel.z),
                    HitRadiusMeters = g.IsBoss ? GuardBossHitRadiusMeters : GuardBaseHitRadiusMeters,
                    Hp = g.Hp,
                    MaxHp = g.MaxHp,
                    Shield = g.Shield,
                    MaxShield = g.MaxShield,
                    IsAlive = true,
                    IsMissionTarget = IsGuardMissionTarget(g),
                    IsBoss = g.IsBoss,
                    Level = 0,
                    MaxAcquireRangeMeters = GuardAimMaxRangeMeters
                });
            }

            bool isPt = IsPortugueseLanguage();
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                SpaceMonsterEntity m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null)
                {
                    continue;
                }

                Vector3 pos = m.Root.position;
                Vector3 vel = new Vector3(m.Loco.Velocity.X, m.Loco.Velocity.Y, m.Loco.Velocity.Z);
                bool hasSpecies = m.Species != null;
                string displayName = hasSpecies
                    ? (isPt ? m.Species.NamePt : m.Species.NameEn)
                    : (isPt ? "Criatura Cósmica" : "Cosmic Creature");
                string roleTag = hasSpecies
                    ? SpaceMonsterCatalog.FormatThreatLabel(m.Species.ThreatTier, isPt)
                    : (isPt ? "CRIATURA" : "CREATURE");
                float hitRadius = Mathf.Max(
                    MonsterMinHitRadiusMeters,
                    hasSpecies ? m.Species.HitRadiusMeters : MonsterFallbackHitRadiusMeters);
                bool isBoss = hasSpecies && m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss;

                _aimCandidates.Add(new SpaceAimCandidate
                {
                    Kind = SpaceMissileTargetKind.SpaceMonster,
                    Id = BuildSpaceMonsterAimId(i, m),
                    Index = i,
                    DisplayName = displayName,
                    RoleTag = roleTag,
                    Position = new CosmicVec3(pos.x, pos.y, pos.z),
                    Velocity = new CosmicVec3(vel.x, vel.y, vel.z),
                    HitRadiusMeters = hitRadius,
                    Hp = m.Hp,
                    MaxHp = m.MaxHp,
                    Shield = m.Shield,
                    MaxShield = m.MaxShield,
                    IsAlive = true,
                    IsMissionTarget = IsSpaceMonsterMissionTarget(m),
                    IsBoss = isBoss,
                    Level = m.Level,
                    MaxAcquireRangeMeters = Mathf.Max(SpaceMonsterTelegraphMaxRange, 1150f)
                });
            }

            if (_fleetEngine != null)
            {
                SpaceFleetAgent[] agents = _fleetEngine.CurrentAgents;
                int count = agents != null ? Math.Min(_fleetEngine.AgentCount, agents.Length) : 0;
                float fleetMaxRange = IsCosmicStoryBattleActive
                    ? SpaceAimTargetingRules.DefaultStoryMaxRangeMeters
                    : SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters;

                for (int i = 0; i < count; i++)
                {
                    SpaceFleetAgent a = agents[i];
                    if (a.Alive == 0 || a.Faction != SpaceFleetFaction.HostileArchon)
                    {
                        continue;
                    }

                    Vector3 pos = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                    Vector3 vel = new Vector3(a.Velocity.X, a.Velocity.Y, a.Velocity.Z);
                    FleetShipRuntimeMeta meta = i < _fleetShipMetas.Count ? _fleetShipMetas[i] : null;
                    float metaRadius = meta != null ? meta.VisualRadius : FleetFallbackVisualRadiusMeters;
                    float hitRadius = Mathf.Max(FleetBaseHitRadiusMeters, metaRadius * FleetHitRadiusMetaScale);
                    bool isBoss = meta != null && meta.IsBoss;
                    string roleTag = isBoss
                        ? TLocal("CAPITÂNIA ARCONTE · BOSS", "ARCHON FLAGSHIP · BOSS")
                        : TLocal("ARMADA ARCONTE", "ARCHON ARMADA");

                    _aimCandidates.Add(new SpaceAimCandidate
                    {
                        Kind = SpaceMissileTargetKind.FleetHostile,
                        Id = BuildFleetAimId(i, meta),
                        Index = i,
                        DisplayName = ResolveFleetAgentDisplayName(i),
                        RoleTag = roleTag,
                        Position = new CosmicVec3(pos.x, pos.y, pos.z),
                        Velocity = new CosmicVec3(vel.x, vel.y, vel.z),
                        HitRadiusMeters = hitRadius,
                        Hp = a.Health,
                        MaxHp = a.MaxHealth,
                        Shield = 0f,
                        MaxShield = 0f,
                        IsAlive = true,
                        IsMissionTarget = IsFleetAgentMissionTarget(i),
                        IsBoss = isBoss,
                        Level = 0,
                        MaxAcquireRangeMeters = fleetMaxRange
                    });
                }
            }

            // Insertion-sort up to 12 nearest mission candidates with zero allocations.
            for (int i = 0; i < _aimCandidates.Count; i++)
            {
                SpaceAimCandidate c = _aimCandidates[i];
                if (!c.IsAlive || !c.IsMissionTarget)
                {
                    continue;
                }

                float dx = c.Position.X - playerPos.x;
                float dy = c.Position.Y - playerPos.y;
                float dz = c.Position.Z - playerPos.z;
                float distSq = dx * dx + dy * dy + dz * dz;
                if (float.IsNaN(distSq) || float.IsInfinity(distSq))
                {
                    continue;
                }

                int existingCount = _sortedMissionCandidateIndices.Count;
                if (existingCount >= MaxActiveMissionMarkers && distSq >= _sortedMissionDistSq[existingCount - 1])
                {
                    continue;
                }

                int insertAt = existingCount;
                while (insertAt > 0 && distSq < _sortedMissionDistSq[insertAt - 1])
                {
                    insertAt--;
                }

                if (existingCount < MaxActiveMissionMarkers)
                {
                    _sortedMissionCandidateIndices.Add(i);
                    _sortedMissionDistSq.Add(distSq);
                }

                for (int shift = _sortedMissionCandidateIndices.Count - 1; shift > insertAt; shift--)
                {
                    _sortedMissionCandidateIndices[shift] = _sortedMissionCandidateIndices[shift - 1];
                    _sortedMissionDistSq[shift] = _sortedMissionDistSq[shift - 1];
                }

                _sortedMissionCandidateIndices[insertAt] = i;
                _sortedMissionDistSq[insertAt] = distSq;
            }

            for (int i = 0; i < _sortedMissionCandidateIndices.Count; i++)
            {
                SpaceAimCandidate c = _aimCandidates[_sortedMissionCandidateIndices[i]];
                Vector3 worldPos = new Vector3(c.Position.X, c.Position.Y, c.Position.Z);
                _missionMarkers.Add(new SpaceMissionMarkerSnapshot
                {
                    Kind = c.Kind,
                    Index = c.Index,
                    Id = c.Id ?? string.Empty,
                    DisplayName = c.DisplayName ?? string.Empty,
                    RoleTag = c.RoleTag ?? string.Empty,
                    WorldPos = worldPos,
                    DistanceMeters = Mathf.Sqrt(_sortedMissionDistSq[i]),
                    Hp = c.Hp,
                    MaxHp = c.MaxHp,
                    IsBoss = c.IsBoss
                });
            }
        }

        internal void UpdateUnifiedTargetLockAndMissionMarkers(Vector3 playerPos, float dt)
        {
            if (_recentHitTargetTimer > 0f)
            {
                _recentHitTargetTimer -= Mathf.Max(0f, dt);
                if (_recentHitTargetTimer <= 0f)
                {
                    ClearRecentHitTarget();
                }
            }

            BuildUnifiedAimCandidates(playerPos);

            if (!TryGetCameraAimRay(out Vector3 aimOrigin, out Vector3 aimDir))
            {
                aimOrigin = playerPos;
                aimDir = Vector3.forward;
            }

            SpaceActiveTargetDecision decision = SpaceAimTargetingRules.ResolveActiveTarget(
                _aimCandidates,
                ToCosmicVec3(aimOrigin),
                ToCosmicVec3(aimDir),
                ToCosmicVec3(playerPos),
                _recentHitTargetTimer > 0f,
                _recentHitTargetKind,
                _recentHitTargetId,
                _recentHitTargetIndex,
                _recentHitTargetTimer,
                _manualTargetPinned,
                _manualTargetKind,
                _manualTargetId,
                _manualTargetIndex);

            if (_recentHitTargetTimer > 0f && decision.Source != SpaceTargetSource.RecentHit)
            {
                int recentIdx = SpaceAimTargetingRules.FindCandidateIndex(
                    _aimCandidates,
                    _recentHitTargetKind,
                    _recentHitTargetId,
                    _recentHitTargetIndex);
                if (recentIdx < 0 || !_aimCandidates[recentIdx].IsAlive)
                {
                    ClearRecentHitTarget();
                }
            }

            if (_manualTargetPinned && decision.Source != SpaceTargetSource.ManualLock)
            {
                int manualIdx = SpaceAimTargetingRules.FindCandidateIndex(
                    _aimCandidates,
                    _manualTargetKind,
                    _manualTargetId,
                    _manualTargetIndex);
                if (manualIdx < 0 || !_aimCandidates[manualIdx].IsAlive)
                {
                    ClearManualPinnedTarget();
                }
            }

            if (!decision.HasTarget || decision.CandidateListIndex < 0 || decision.CandidateListIndex >= _aimCandidates.Count)
            {
                _lockedEnemy = null;
                _lockedSpaceMonsterIndex = -1;
                _lockedFleetHostileIndex = -1;
                _lastLockSfxKind = SpaceMissileTargetKind.None;
                _lastLockSfxIndex = -1;
                _lastLockSfxId = string.Empty;
                CurrentTargetLock = default;
                return;
            }

            ApplyExclusiveLockKey(decision.Kind, decision.Index);

            SpaceAimCandidate cand = _aimCandidates[decision.CandidateListIndex];
            Vector3 tgtPos = new Vector3(cand.Position.X, cand.Position.Y, cand.Position.Z);
            Vector3 vel = new Vector3(cand.Velocity.X, cand.Velocity.Y, cand.Velocity.Z);
            float dist = Vector3.Distance(playerPos, tgtPos);
            float flightTime = Mathf.Clamp(dist / AimLeadProjectileSpeed, 0f, AimLeadMaxSeconds);

            SpaceTargetLockSnapshot snap = new SpaceTargetLockSnapshot
            {
                HasTarget = true,
                TargetKind = cand.Kind,
                TargetId = cand.Id ?? string.Empty,
                TargetIndex = cand.Index,
                IsMissionTarget = cand.IsMissionTarget,
                TargetSource = decision.Source,
                TargetName = cand.DisplayName ?? string.Empty,
                RoleTag = cand.RoleTag ?? string.Empty,
                IsBoss = cand.IsBoss,
                WorldPos = tgtPos,
                LeadWorldPos = tgtPos + vel * flightTime,
                Hp = cand.Hp,
                MaxHp = cand.MaxHp,
                Shield = cand.Shield,
                MaxShield = cand.MaxShield,
                DistanceMeters = dist,
                PlanetId = string.Empty,
                ActiveSkillIndex = -1
            };

            if (cand.Kind == SpaceMissileTargetKind.Guard)
            {
                if (cand.Index >= 0 && cand.Index < _enemyGuards.Count && _enemyGuards[cand.Index] != null)
                {
                    snap.PlanetId = _enemyGuards[cand.Index].PlanetId ?? string.Empty;
                }
            }
            else if (cand.Kind == SpaceMissileTargetKind.SpaceMonster)
            {
                if (cand.Index >= 0 && cand.Index < _spaceMonsters.Count && _spaceMonsters[cand.Index] != null)
                {
                    SpaceMonsterEntity m = _spaceMonsters[cand.Index];
                    snap.IsSpaceMonster = true;
                    snap.SpaceMonsterLevel = m.Level;
                    if (m.Species != null)
                    {
                        snap.SpaceMonsterSpeciesId = m.Species.SpeciesId ?? string.Empty;
                        snap.SpaceMonsterThreatTier = (int)m.Species.ThreatTier;
                        snap.AccentHex = string.IsNullOrWhiteSpace(m.Species.PrimaryHex) ? null : m.Species.PrimaryHex;

                        SpaceMonsterSkillDef s0 = m.Species.GetSkill(0);
                        SpaceMonsterSkillDef s1 = m.Species.GetSkill(1);
                        SpaceMonsterSkillDef s2 = m.Species.GetSkill(2);
                        snap.Skill0Cooldown01 = s0 != null ? Mathf.Clamp01(m.SkillCooldowns[0] / Mathf.Max(0.1f, s0.CooldownSec)) : 0f;
                        snap.Skill1Cooldown01 = s1 != null ? Mathf.Clamp01(m.SkillCooldowns[1] / Mathf.Max(0.1f, s1.CooldownSec)) : 0f;
                        snap.Skill2Cooldown01 = s2 != null ? Mathf.Clamp01(m.SkillCooldowns[2] / Mathf.Max(0.1f, s2.CooldownSec)) : 0f;
                    }

                    snap.ActiveSkillIndex = m.CastingSkillIndex;
                    snap.ActiveSkillCast01 = m.CastingSkillIndex >= 0
                        ? Mathf.Clamp01(m.CastElapsed / Mathf.Max(0.15f, m.CastDuration))
                        : 0f;
                }
            }

            if (!MatchesAimKey(_lastLockSfxKind, _lastLockSfxIndex, _lastLockSfxId, snap.TargetKind, snap.TargetIndex, snap.TargetId))
            {
                _lastLockSfxKind = snap.TargetKind;
                _lastLockSfxIndex = snap.TargetIndex;
                _lastLockSfxId = snap.TargetId ?? string.Empty;
                if (Application.isPlaying && IsActive && !_isSpaceShipDead)
                {
                    float now = Time.unscaledTime;
                    if ((now - _lastLockSfxUnscaledTime) >= TargetLockSfxCooldownSec)
                    {
                        _lastLockSfxUnscaledTime = now;
                        MysticAudioRuntimeService.PlayGeneral("space_target_lock", Vector3.zero, 0.34f, is2D: true, pitchJitter: 0.03f);
                    }
                }
            }

            CurrentTargetLock = snap;
        }

        internal bool TryGetCrosshairAimTarget(out SpaceAimCandidate candidate, out float dist, out float dot)
        {
            candidate = default;
            dist = 0f;
            dot = 0f;

            if (!TryGetCameraAimRay(out Vector3 origin, out Vector3 dir))
            {
                return false;
            }

            BuildUnifiedAimCandidates(_shipRoot.transform.position);
            int idx = SpaceAimTargetingRules.SelectBestCrosshairTarget(
                _aimCandidates,
                ToCosmicVec3(origin),
                ToCosmicVec3(dir),
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out dist,
                out dot);
            if (idx < 0 || idx >= _aimCandidates.Count)
            {
                return false;
            }

            candidate = _aimCandidates[idx];
            return true;
        }

        internal bool ResolveUnifiedMissileDestination(out EnemyGuardShip outGuard, out int outSmIdx, out int outFleetIdx)
        {
            outGuard = null;
            outSmIdx = -1;
            outFleetIdx = -1;

            if (_shipRoot == null)
            {
                return false;
            }

            Vector3 playerPos = _shipRoot.transform.position;
            BuildUnifiedAimCandidates(playerPos);

            if (!TryGetCameraAimRay(out Vector3 aimOrigin, out Vector3 aimDir))
            {
                aimOrigin = playerPos;
                aimDir = Vector3.forward;
            }

            SpaceActiveTargetDecision activeDecision = SpaceAimTargetingRules.ResolveActiveTarget(
                _aimCandidates,
                ToCosmicVec3(aimOrigin),
                ToCosmicVec3(aimDir),
                ToCosmicVec3(playerPos),
                _recentHitTargetTimer > 0f,
                _recentHitTargetKind,
                _recentHitTargetId,
                _recentHitTargetIndex,
                _recentHitTargetTimer,
                _manualTargetPinned,
                _manualTargetKind,
                _manualTargetId,
                _manualTargetIndex);

            SpaceMissileLockState missileLock = CombatState?.MissileLock;
            bool lockConfirmed = missileLock != null && missileLock.IsLocked;

            int destListIdx = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                _aimCandidates,
                lockConfirmed,
                lockConfirmed ? missileLock.TargetKind : SpaceMissileTargetKind.None,
                lockConfirmed ? missileLock.TargetId : string.Empty,
                lockConfirmed ? missileLock.TargetIndex : -1,
                activeDecision);

            if (destListIdx < 0 || destListIdx >= _aimCandidates.Count)
            {
                return false;
            }

            SpaceAimCandidate dest = _aimCandidates[destListIdx];
            switch (dest.Kind)
            {
                case SpaceMissileTargetKind.Guard:
                    if (dest.Index >= 0 && dest.Index < _enemyGuards.Count)
                    {
                        EnemyGuardShip g = _enemyGuards[dest.Index];
                        if (g != null && g.IsAlive && g.Root != null)
                        {
                            outGuard = g;
                            return true;
                        }
                    }
                    return false;

                case SpaceMissileTargetKind.SpaceMonster:
                    if (dest.Index >= 0 && dest.Index < _spaceMonsters.Count)
                    {
                        SpaceMonsterEntity m = _spaceMonsters[dest.Index];
                        if (m != null && m.IsAlive && m.Root != null)
                        {
                            outSmIdx = dest.Index;
                            return true;
                        }
                    }
                    return false;

                case SpaceMissileTargetKind.FleetHostile:
                    if (_fleetEngine != null && dest.Index >= 0 && dest.Index < _fleetEngine.AgentCount)
                    {
                        SpaceFleetAgent[] agents = _fleetEngine.CurrentAgents;
                        if (agents != null
                            && dest.Index < agents.Length
                            && agents[dest.Index].Alive != 0
                            && agents[dest.Index].Faction == SpaceFleetFaction.HostileArchon)
                        {
                            outFleetIdx = dest.Index;
                            return true;
                        }
                    }
                    return false;

                default:
                    return false;
            }
        }

        internal bool ResolveUnifiedActiveTargetWorldPos(
            float maxRange,
            out Vector3 worldPos,
            out Vector3 velocity,
            out SpaceMissileTargetKind kind,
            out int index,
            out Transform targetTransform)
        {
            worldPos = Vector3.zero;
            velocity = Vector3.zero;
            kind = SpaceMissileTargetKind.None;
            index = -1;
            targetTransform = null;

            Vector3 playerPos = _shipRoot != null ? _shipRoot.transform.position : Vector3.zero;
            bool checkRange = _shipRoot != null && maxRange > 0f;
            float maxRangeSq = checkRange ? maxRange * maxRange : 0f;

            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                Vector3 wp = _lockedEnemy.Root.position;
                if (!checkRange || (wp - playerPos).sqrMagnitude <= maxRangeSq)
                {
                    worldPos = wp;
                    velocity = _lockedEnemy.Velocity;
                    kind = SpaceMissileTargetKind.Guard;
                    index = _enemyGuards.IndexOf(_lockedEnemy);
                    targetTransform = _lockedEnemy.Root;
                    return true;
                }
            }

            if (_lockedSpaceMonsterIndex >= 0 && _lockedSpaceMonsterIndex < _spaceMonsters.Count)
            {
                SpaceMonsterEntity m = _spaceMonsters[_lockedSpaceMonsterIndex];
                if (m != null && m.IsAlive && m.Root != null)
                {
                    Vector3 wp = m.Root.position;
                    if (!checkRange || (wp - playerPos).sqrMagnitude <= maxRangeSq)
                    {
                        worldPos = wp;
                        velocity = new Vector3(m.Loco.Velocity.X, m.Loco.Velocity.Y, m.Loco.Velocity.Z);
                        kind = SpaceMissileTargetKind.SpaceMonster;
                        index = _lockedSpaceMonsterIndex;
                        targetTransform = m.Root;
                        return true;
                    }
                }
            }

            if (_fleetEngine != null && _lockedFleetHostileIndex >= 0 && _lockedFleetHostileIndex < _fleetEngine.AgentCount)
            {
                SpaceFleetAgent[] agents = _fleetEngine.CurrentAgents;
                if (agents != null && _lockedFleetHostileIndex < agents.Length)
                {
                    SpaceFleetAgent a = agents[_lockedFleetHostileIndex];
                    if (a.Alive != 0 && a.Faction == SpaceFleetFaction.HostileArchon)
                    {
                        Vector3 wp = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                        if (!checkRange || (wp - playerPos).sqrMagnitude <= maxRangeSq)
                        {
                            worldPos = wp;
                            velocity = new Vector3(a.Velocity.X, a.Velocity.Y, a.Velocity.Z);
                            kind = SpaceMissileTargetKind.FleetHostile;
                            index = _lockedFleetHostileIndex;
                            targetTransform = _lockedFleetHostileIndex < _fleetShipObjects.Count && _fleetShipObjects[_lockedFleetHostileIndex] != null
                                ? _fleetShipObjects[_lockedFleetHostileIndex].transform
                                : null;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void ClearRecentHitTarget()
        {
            _recentHitTargetKind = SpaceMissileTargetKind.None;
            _recentHitTargetIndex = -1;
            _recentHitTargetId = string.Empty;
            _recentHitTargetTimer = 0f;
        }

        private void ApplyExclusiveLockKey(SpaceMissileTargetKind kind, int index)
        {
            _lockedEnemy = null;
            _lockedSpaceMonsterIndex = -1;
            _lockedFleetHostileIndex = -1;

            switch (kind)
            {
                case SpaceMissileTargetKind.Guard:
                    if (index >= 0 && index < _enemyGuards.Count)
                    {
                        _lockedEnemy = _enemyGuards[index];
                    }
                    break;

                case SpaceMissileTargetKind.SpaceMonster:
                    if (index >= 0 && index < _spaceMonsters.Count)
                    {
                        _lockedSpaceMonsterIndex = index;
                    }
                    break;

                case SpaceMissileTargetKind.FleetHostile:
                    if (_fleetEngine != null && index >= 0 && index < _fleetEngine.AgentCount)
                    {
                        _lockedFleetHostileIndex = index;
                    }
                    break;
            }
        }

        private static bool MatchesAimKey(
            SpaceMissileTargetKind aKind,
            int aIndex,
            string aId,
            SpaceMissileTargetKind bKind,
            int bIndex,
            string bId)
        {
            if (aKind != bKind)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(aId) && !string.IsNullOrEmpty(bId))
            {
                return string.Equals(aId, bId, StringComparison.Ordinal);
            }

            return aIndex >= 0 && aIndex == bIndex;
        }

        private static CosmicVec3 ToCosmicVec3(Vector3 v)
        {
            return new CosmicVec3(v.x, v.y, v.z);
        }

        private static bool IsPortugueseLanguage() => PlanetDiscover.Core.LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
    }
}
