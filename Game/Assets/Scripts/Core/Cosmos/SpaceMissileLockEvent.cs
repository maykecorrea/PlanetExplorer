using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Fases replicaveis de alerta de travamento e disparo de missil guiado
    /// para sincronizacao entre naves no modo espaco online.
    /// </summary>
    public enum SpaceMissileLockEventPhase : byte
    {
        Acquiring = 0,
        Locked = 1,
        Launched = 2,
        Cleared = 3
    }

    /// <summary>
    /// Pacote leve e serializavel de evento de travamento/disparo de missil guiado
    /// para notificacao remota (RWR) entre o atacante e a nave alvo.
    /// </summary>
    [Serializable]
    public struct SpaceMissileLockEvent
    {
        public string AttackerShipId;
        public string TargetShipId;
        public string MissileId;
        public SpaceMissileLockEventPhase Phase;
        public SpaceIncomingLockSourceKind SourceKind;
        public CosmicVec3 AttackerWorldPos;
        public CosmicVec3 HeadingDir;
        public float LockDurationSec;
        public long TimestampMs;

        public static SpaceMissileLockEvent Create(
            string attackerShipId,
            string targetShipId,
            SpaceMissileLockEventPhase phase,
            SpaceIncomingLockSourceKind sourceKind,
            CosmicVec3 attackerWorldPos,
            CosmicVec3 headingDir,
            string missileId = null,
            float lockDurationSec = SpaceMissileLockState.DefaultAcquireDurationSec)
        {
            CosmicVec3 safeHeading = headingDir.SqrMagnitude > 0.0001f
                ? headingDir.Normalized
                : CosmicVec3.Forward;

            float safeDuration = (!float.IsNaN(lockDurationSec) && !float.IsInfinity(lockDurationSec) && lockDurationSec > 0f)
                ? lockDurationSec
                : 0f;

            return new SpaceMissileLockEvent
            {
                AttackerShipId = string.IsNullOrEmpty(attackerShipId) ? "unknown" : attackerShipId,
                TargetShipId = targetShipId ?? string.Empty,
                MissileId = missileId ?? string.Empty,
                Phase = phase,
                SourceKind = sourceKind,
                AttackerWorldPos = attackerWorldPos,
                HeadingDir = safeHeading,
                LockDurationSec = safeDuration,
                TimestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
    }
}
