using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Fases replicáveis de Dobra Quântica / Buraco de Minhoca para o modo espaço online:
    /// - Charge: implosão gravitacional no ponto de partida (avisa todos ao redor que a nave vai saltar);
    /// - Departure: rasgo de Einstein-Rosen fixo no mundo + cone de choque Mach + cicatriz de plasma;
    /// - TransitStart/Update/End: bolha Alcubierre 360° e fitas de Cherenkov na nave em voo;
    /// - Arrival: detonação de saída e portal que cicatriza no ponto de chegada;
    /// - Cancel: colapso seguro da bolha ao abortar dobra manualmente.
    /// </summary>
    public enum SpaceWarpVfxPhase
    {
        Charge = 0,
        Departure = 1,
        TransitStart = 2,
        TransitUpdate = 3,
        TransitEnd = 4,
        Arrival = 5,
        Cancel = 6
    }

    /// <summary>
    /// Pacote leve e serializável de VFX de Dobra para sincronização entre o piloto local
    /// e qualquer observador remoto no modo espaço online.
    /// </summary>
    [Serializable]
    public struct SpaceWarpVfxEvent
    {
        public string ShipId;
        public SpaceWarpVfxPhase Phase;
        public CosmicVec3 WorldPosition;
        public CosmicVec3 HeadingDir;
        public float ShipRadius;
        public float SpeedRatio01;
        public bool IsBaseReturn;
        public string AccentHex;
        public long TimestampMs;

        public static SpaceWarpVfxEvent Create(
            string shipId,
            SpaceWarpVfxPhase phase,
            CosmicVec3 worldPosition,
            CosmicVec3 headingDir,
            float shipRadius,
            float speedRatio01 = 0f,
            bool isBaseReturn = false,
            string accentHex = null)
        {
            CosmicVec3 safeHeading = headingDir.SqrMagnitude > 0.0001f
                ? headingDir.Normalized
                : new CosmicVec3(0f, 0f, 1f);

            return new SpaceWarpVfxEvent
            {
                ShipId = string.IsNullOrEmpty(shipId) ? "player" : shipId,
                Phase = phase,
                WorldPosition = worldPosition,
                HeadingDir = safeHeading,
                ShipRadius = shipRadius > 0.5f ? shipRadius : 7.5f,
                SpeedRatio01 = speedRatio01 < 0f ? 0f : (speedRatio01 > 2.5f ? 2.5f : speedRatio01),
                IsBaseReturn = isBaseReturn,
                AccentHex = string.IsNullOrEmpty(accentHex)
                    ? (isBaseReturn ? "#FFD45A" : "#38ECFF")
                    : accentHex,
                TimestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
    }
}
