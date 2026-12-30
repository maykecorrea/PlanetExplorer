using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Fases da maquina de estados de travamento de missil guiado do jogador.
    /// </summary>
    public enum SpaceMissileLockPhase : byte
    {
        Idle = 0,
        Acquiring = 1,
        Locked = 2
    }

    /// <summary>
    /// Categoria do alvo travado pelos misseis guiados do jogador.
    /// </summary>
    public enum SpaceMissileTargetKind : byte
    {
        None = 0,
        Guard = 1,
        SpaceMonster = 2,
        FleetHostile = 3,
        RemotePlayer = 4
    }

    /// <summary>
    /// Origem de um alerta de travamento de missil recebido pela nave do jogador.
    /// </summary>
    public enum SpaceIncomingLockSourceKind : byte
    {
        None = 0,
        AiEnemy = 1,
        SpaceMonster = 2,
        RemotePlayer = 3
    }

    /// <summary>
    /// Estado puro (Core, puro C#) do seeker de travamento de misseis guiados ([2]).
    /// Fluxo estilo caca:
    /// - Segurar [2] em Idle com alvo no cone de aquisicao inicia Acquiring (0 -> 1);
    /// - Soltar [2] antes de completar cancela silenciosamente;
    /// - Completar 100% entra em Locked e mantem o alvo travado mesmo soltando [2];
    /// - Em Locked, TryConsumeFire libera disparos de salva e renova o tempo de sustentacao.
    /// </summary>
    public sealed class SpaceMissileLockState
    {
        public const float DefaultAcquireDurationSec = 0.95f;
        public const float DefaultLockHoldDurationSec = 8.0f;
        public const float DefaultMaxAcquireRangeMeters = 780f;
        public const float DefaultMaxMaintainRangeMeters = 960f;
        public const float DefaultAcquireMinCos = 0.72f;
        public const float DefaultMaintainMinCos = 0.45f;
        public const float DefaultLossGraceSec = 0.35f;

        public float AcquireDurationSec { get; set; } = DefaultAcquireDurationSec;
        public float LockHoldDurationSec { get; set; } = DefaultLockHoldDurationSec;

        public SpaceMissileLockPhase Phase { get; private set; } = SpaceMissileLockPhase.Idle;
        public SpaceMissileTargetKind TargetKind { get; private set; } = SpaceMissileTargetKind.None;
        public string TargetId { get; private set; } = string.Empty;
        public int TargetIndex { get; private set; } = -1;
        public float Progress01 { get; private set; }
        public float HoldTimeRemaining { get; private set; }
        public float LossGraceRemaining { get; private set; }

        public float HoldRemaining01
        {
            get
            {
                if (Phase != SpaceMissileLockPhase.Locked)
                {
                    return 0f;
                }

                float safeHold = LockHoldDurationSec > 0.001f ? LockHoldDurationSec : DefaultLockHoldDurationSec;
                return Clamp01(HoldTimeRemaining / safeHold);
            }
        }

        public bool IsAcquiring => Phase == SpaceMissileLockPhase.Acquiring;
        public bool IsLocked => Phase == SpaceMissileLockPhase.Locked;
        public bool HasActiveTarget => Phase != SpaceMissileLockPhase.Idle && TargetKind != SpaceMissileTargetKind.None;

        public void Reset()
        {
            Phase = SpaceMissileLockPhase.Idle;
            TargetKind = SpaceMissileTargetKind.None;
            TargetId = string.Empty;
            TargetIndex = -1;
            Progress01 = 0f;
            HoldTimeRemaining = 0f;
            LossGraceRemaining = 0f;
        }

        /// <summary>
        /// Indica se o seeker pode iniciar ou manter aquisicao de travamento dado o estado termico e municao pronta.
        /// </summary>
        public static bool ShouldAllowMissileLockAcquisition(bool isOverloaded, int readyShots)
        {
            return !isOverloaded && readyShots > 0;
        }

        public bool Tick(
            float dt,
            bool holdActive,
            bool canMaintainOrAcquire,
            bool hasCandidate,
            SpaceMissileTargetKind candidateKind,
            string candidateId,
            int candidateIndex,
            float candidateDistance,
            float candidateForwardDot,
            out bool justLocked,
            out bool justLost)
        {
            justLocked = false;
            justLost = false;

            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
            {
                dt = 0f;
            }

            bool wasActive = Phase != SpaceMissileLockPhase.Idle;
            if (!canMaintainOrAcquire)
            {
                if (wasActive)
                {
                    Reset();
                    justLost = true;
                }

                return false;
            }

            float safeAcquireDuration = AcquireDurationSec > 0.001f ? AcquireDurationSec : DefaultAcquireDurationSec;
            float safeHoldDuration = LockHoldDurationSec > 0.001f ? LockHoldDurationSec : DefaultLockHoldDurationSec;

            switch (Phase)
            {
                case SpaceMissileLockPhase.Locked:
                {
                    HoldTimeRemaining -= dt;
                    bool sameTargetValid = MatchesTarget(candidateKind, candidateId, candidateIndex) &&
                                           IsValidMaintainCandidate(hasCandidate, candidateKind, candidateDistance, candidateForwardDot);

                    if (sameTargetValid)
                    {
                        LossGraceRemaining = DefaultLossGraceSec;
                    }
                    else
                    {
                        LossGraceRemaining -= dt;
                    }

                    if (HoldTimeRemaining <= 0f || LossGraceRemaining <= 0f)
                    {
                        Reset();
                        justLost = true;
                    }

                    break;
                }

                case SpaceMissileLockPhase.Acquiring:
                {
                    if (!holdActive)
                    {
                        Reset();
                        break;
                    }

                    bool sameTarget = MatchesTarget(candidateKind, candidateId, candidateIndex);
                    if (sameTarget && IsValidMaintainCandidate(hasCandidate, candidateKind, candidateDistance, candidateForwardDot))
                    {
                        LossGraceRemaining = DefaultLossGraceSec;
                        Progress01 = Clamp01(Progress01 + (dt / safeAcquireDuration));
                        if (Progress01 >= 1f)
                        {
                            Progress01 = 1f;
                            Phase = SpaceMissileLockPhase.Locked;
                            HoldTimeRemaining = safeHoldDuration;
                            LossGraceRemaining = DefaultLossGraceSec;
                            justLocked = true;
                        }
                    }
                    else if (!sameTarget && IsValidAcquireCandidate(hasCandidate, candidateKind, candidateDistance, candidateForwardDot))
                    {
                        TargetKind = candidateKind;
                        TargetId = candidateId ?? string.Empty;
                        TargetIndex = candidateIndex;
                        Progress01 = Clamp01(dt / safeAcquireDuration);
                        HoldTimeRemaining = 0f;
                        LossGraceRemaining = DefaultLossGraceSec;
                    }
                    else
                    {
                        LossGraceRemaining -= dt;
                        if (LossGraceRemaining <= 0f)
                        {
                            Reset();
                        }
                    }

                    break;
                }

                case SpaceMissileLockPhase.Idle:
                default:
                {
                    if (holdActive && IsValidAcquireCandidate(hasCandidate, candidateKind, candidateDistance, candidateForwardDot))
                    {
                        Phase = SpaceMissileLockPhase.Acquiring;
                        TargetKind = candidateKind;
                        TargetId = candidateId ?? string.Empty;
                        TargetIndex = candidateIndex;
                        Progress01 = Clamp01(dt / safeAcquireDuration);
                        HoldTimeRemaining = 0f;
                        LossGraceRemaining = DefaultLossGraceSec;
                    }

                    break;
                }
            }

            return Phase != SpaceMissileLockPhase.Idle;
        }

        public bool TryConsumeFire(
            out SpaceMissileTargetKind targetKind,
            out string targetId,
            out int targetIndex)
        {
            if (Phase != SpaceMissileLockPhase.Locked || TargetKind == SpaceMissileTargetKind.None)
            {
                targetKind = SpaceMissileTargetKind.None;
                targetId = string.Empty;
                targetIndex = -1;
                return false;
            }

            targetKind = TargetKind;
            targetId = TargetId ?? string.Empty;
            targetIndex = TargetIndex;

            float safeHoldDuration = LockHoldDurationSec > 0.001f ? LockHoldDurationSec : DefaultLockHoldDurationSec;
            HoldTimeRemaining = safeHoldDuration;
            return true;
        }

        public bool NotifyTargetInvalidated(SpaceMissileTargetKind kind, string targetId, int targetIndex)
        {
            if (Phase == SpaceMissileLockPhase.Idle)
            {
                return false;
            }

            if (MatchesTarget(kind, targetId, targetIndex))
            {
                Reset();
                return true;
            }

            return false;
        }

        private bool MatchesTarget(SpaceMissileTargetKind candidateKind, string candidateId, int candidateIndex)
        {
            return candidateKind == TargetKind &&
                   candidateIndex == TargetIndex &&
                   string.Equals(TargetId ?? string.Empty, candidateId ?? string.Empty, StringComparison.Ordinal);
        }

        private static bool IsValidAcquireCandidate(
            bool hasCandidate,
            SpaceMissileTargetKind candidateKind,
            float candidateDistance,
            float candidateForwardDot)
        {
            if (!hasCandidate || candidateKind == SpaceMissileTargetKind.None)
            {
                return false;
            }

            if (float.IsNaN(candidateDistance) || float.IsInfinity(candidateDistance) || float.IsNaN(candidateForwardDot))
            {
                return false;
            }

            return candidateDistance >= 0f &&
                   candidateDistance <= DefaultMaxAcquireRangeMeters &&
                   candidateForwardDot >= DefaultAcquireMinCos;
        }

        private static bool IsValidMaintainCandidate(
            bool hasCandidate,
            SpaceMissileTargetKind candidateKind,
            float candidateDistance,
            float candidateForwardDot)
        {
            if (!hasCandidate || candidateKind == SpaceMissileTargetKind.None)
            {
                return false;
            }

            if (float.IsNaN(candidateDistance) || float.IsInfinity(candidateDistance) || float.IsNaN(candidateForwardDot))
            {
                return false;
            }

            return candidateDistance >= 0f &&
                   candidateDistance <= DefaultMaxMaintainRangeMeters &&
                   candidateForwardDot >= DefaultMaintainMinCos;
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value))
            {
                return 0f;
            }

            return Math.Max(0f, Math.Min(1f, value));
        }
    }

    /// <summary>
    /// Rastreia alertas de travamento de missil recebidos de outros pilotos/fontes.
    /// O aviso RWR critico (HasRemotePlayerLock / HasLaunchedMissile / MaxUrgency01)
    /// e acionado estritamente quando ha pelo menos uma entrada de RemotePlayer ativa.
    /// </summary>
    public sealed class SpaceIncomingLockWarningState
    {
        private struct Entry
        {
            public SpaceIncomingLockSourceKind Kind;
            public bool MissileLaunched;
            public float RemainingSec;
            public float TotalTtlSec;
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly List<string> _keyBuffer = new List<string>(8);
        private readonly List<string> _expiredKeys = new List<string>(8);

        public int ActiveLockCount => _entries.Count;
        public bool HasAnyLock => _entries.Count > 0;

        public bool HasRemotePlayerLock
        {
            get
            {
                foreach (KeyValuePair<string, Entry> kvp in _entries)
                {
                    if (kvp.Value.Kind == SpaceIncomingLockSourceKind.RemotePlayer)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool HasLaunchedMissile
        {
            get
            {
                foreach (KeyValuePair<string, Entry> kvp in _entries)
                {
                    if (kvp.Value.Kind == SpaceIncomingLockSourceKind.RemotePlayer && kvp.Value.MissileLaunched)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool HasRemotePlayerMissileLaunched => HasLaunchedMissile;

        public float MaxUrgency01
        {
            get
            {
                float maxUrgency = 0f;
                foreach (KeyValuePair<string, Entry> kvp in _entries)
                {
                    Entry entry = kvp.Value;
                    if (entry.Kind != SpaceIncomingLockSourceKind.RemotePlayer)
                    {
                        continue;
                    }

                    float urgency;
                    if (entry.MissileLaunched)
                    {
                        urgency = 1f;
                    }
                    else
                    {
                        float ratio = entry.TotalTtlSec > 0.001f
                            ? Math.Max(0f, Math.Min(1f, entry.RemainingSec / entry.TotalTtlSec))
                            : 0f;
                        urgency = 0.55f + (0.40f * ratio);
                    }

                    if (urgency > maxUrgency)
                    {
                        maxUrgency = urgency;
                    }
                }

                return maxUrgency;
            }
        }

        public string PrimaryAttackerId
        {
            get
            {
                string bestId = string.Empty;
                int bestPriority = -1;
                float bestRemaining = -1f;

                foreach (KeyValuePair<string, Entry> kvp in _entries)
                {
                    Entry entry = kvp.Value;
                    int priority = entry.Kind == SpaceIncomingLockSourceKind.RemotePlayer
                        ? (entry.MissileLaunched ? 3 : 2)
                        : 1;

                    if (priority > bestPriority ||
                        (priority == bestPriority && entry.RemainingSec > bestRemaining) ||
                        (priority == bestPriority && Math.Abs(entry.RemainingSec - bestRemaining) <= 0.0001f &&
                         string.CompareOrdinal(kvp.Key, bestId) < 0))
                    {
                        bestPriority = priority;
                        bestRemaining = entry.RemainingSec;
                        bestId = kvp.Key;
                    }
                }

                return bestId;
            }
        }

        public void NotifyLock(
            string sourceId,
            SpaceIncomingLockSourceKind kind,
            bool missileLaunched = false,
            float ttlSeconds = 2.0f)
        {
            if (string.IsNullOrEmpty(sourceId) || kind == SpaceIncomingLockSourceKind.None)
            {
                return;
            }

            float safeTtl = (float.IsNaN(ttlSeconds) || float.IsInfinity(ttlSeconds) || ttlSeconds <= 0.05f)
                ? 2.0f
                : ttlSeconds;

            bool keepLaunched = false;
            if (_entries.TryGetValue(sourceId, out Entry existing) && existing.Kind == kind)
            {
                keepLaunched = existing.MissileLaunched;
            }

            _entries[sourceId] = new Entry
            {
                Kind = kind,
                MissileLaunched = missileLaunched || keepLaunched,
                RemainingSec = safeTtl,
                TotalTtlSec = safeTtl
            };
        }

        public void ClearLock(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId))
            {
                return;
            }

            _entries.Remove(sourceId);
        }

        public void Tick(float dt)
        {
            if (_entries.Count == 0 || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
            {
                return;
            }

            _keyBuffer.Clear();
            _expiredKeys.Clear();

            foreach (string key in _entries.Keys)
            {
                _keyBuffer.Add(key);
            }

            for (int i = 0; i < _keyBuffer.Count; i++)
            {
                string key = _keyBuffer[i];
                Entry entry = _entries[key];
                entry.RemainingSec -= dt;
                if (entry.RemainingSec <= 0f)
                {
                    _expiredKeys.Add(key);
                }
                else
                {
                    _entries[key] = entry;
                }
            }

            for (int i = 0; i < _expiredKeys.Count; i++)
            {
                _entries.Remove(_expiredKeys[i]);
            }

            _keyBuffer.Clear();
            _expiredKeys.Clear();
        }

        public void Reset()
        {
            _entries.Clear();
            _keyBuffer.Clear();
            _expiredKeys.Clear();
        }
    }
}
