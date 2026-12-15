using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regras puras (sem Unity) das ZONAS ORBITAIS dos planetas no Voo Espacial 3D (t731u/t734u).
    /// Todas as medidas são ALTITUDES (distância até a SUPERFÍCIE), coerentes com a escala 84x dos planetas:
    /// <list type="bullet">
    /// <item>Atmosfera/repulsor: superfície + 110 m · Órbita de acoplagem [F]: superfície + 350 m.</item>
    /// <item>Escudo magnético visual: superfície + 115..200 m (abaixo da acoplagem: a nave nunca fica "dentro do domo" orbitando).</item>
    /// <item>Esquadrão orbital: superfície + 420..555 m · Corsários: + 700..770 m · Invasores de colônia: + 640..680 m.</item>
    /// <item>Zona orbital (aggro): superfície + 900 m. Zonas vizinhas podem se tocar; o dono é sempre o planeta de MENOR altitude.</item>
    /// </list>
    /// Cada esquadrão pertence a UM planeta: só engaja quando o jogador está na zona desse planeta, solta o alvo ao sair
    /// (trela com histerese) e volta à sua órbita. A dobra continua derrubando o aggro (<see cref="EnemyWarpAggroRules"/>).
    /// </summary>
    public static class PlanetOrbitZoneRules
    {
        public const float ZoneAltitude = 900f;
        /// <summary>Esquadrão engajado segura o alvo até 1,2x a zona (evita liga/desliga na borda).</summary>
        public const float LeashAltitudeFactor = 1.2f;
        /// <summary>Esquadrão engajado só passa o jogador ao vizinho quando ele está 200 m mais perto da superfície do vizinho.</summary>
        public const float NeighbourHandoffMargin = 200f;
        /// <summary>A própria nave nunca persegue além de 1,6x a zona do seu planeta.</summary>
        public const float GuardLeashAltitudeFactor = 1.6f;

        public const float GuardOrbitBaseAltitude = 420f;
        public const float GuardOrbitSlotStep = 45f;
        public const float ConqueredOrbitBaseAltitude = 640f;
        public const float ConqueredOrbitSlotStep = 40f;
        public const float CorsairOrbitBaseAltitude = 700f;
        public const float CorsairOrbitSlotStep = 35f;
        public const float GuardElevationMax = 120f;

        public const float MagShellMinAltitude = 115f;
        public const float MagShellMaxAltitude = 200f;
        public const float MagOuterShellMaxAltitude = 260f;
        public const float MagDistortionMaxAltitude = 300f;
        private const float MinShellScale = 1.52f;
        private const float MaxShellScale = 3.95f;

        public static float Altitude(float distanceToCentre, float surfaceRadius)
        {
            return Math.Max(0f, distanceToCentre - Math.Max(0f, surfaceRadius));
        }

        public static float ZoneRadius(float surfaceRadius) => Math.Max(0f, surfaceRadius) + ZoneAltitude;

        /// <summary>Piso das patrulhas: sempre acima da órbita de acoplagem (+350 m).</summary>
        public const float MinPatrolAltitude = SpaceFlightPhysicsWorld.PlanetDockAltitude + 25f;
        /// <summary>Folga até a metade do vão entre superfícies vizinhas: um anel de patrulha nunca invade o lado do vizinho.</summary>
        public const float NeighbourGapMargin = 25f;
        /// <summary>Corsários só se instalam em planetas com vizinho a pelo menos este vão (anel externo +770 m sem invadir o vizinho).</summary>
        public const float CorsairHomeMinSurfaceGap = 1700f;
        private const int MaxGuardSlot = 3;
        private const int MaxCorsairSlot = 2;
        private const float CompressedSlotStep = 12f;

        /// <summary>Altitude máxima de patrulha para um planeta cujo vizinho mais próximo está a <paramref name="nearestSurfaceGap"/> m (superfície a superfície).</summary>
        public static float PatrolAltitudeCap(float nearestSurfaceGap)
        {
            if (float.IsNaN(nearestSurfaceGap) || float.IsInfinity(nearestSurfaceGap) || nearestSurfaceGap <= 0f) nearestSurfaceGap = float.MaxValue / 4f;
            return Math.Max(MinPatrolAltitude + CompressedSlotStep * MaxGuardSlot, nearestSurfaceGap * 0.5f - NeighbourGapMargin);
        }

        private static float BandAltitude(float baseAlt, float step, int slot, int maxSlot, float cap)
        {
            int s = Math.Max(0, Math.Min(maxSlot, slot));
            float wanted = baseAlt + s * step;
            float compressed = cap - (maxSlot - s) * CompressedSlotStep;
            return Math.Max(MinPatrolAltitude, Math.Min(wanted, compressed));
        }

        public static float GuardOrbitRadius(float surfaceRadius, int slot, bool conquered, float nearestSurfaceGap = float.PositiveInfinity)
        {
            float cap = PatrolAltitudeCap(nearestSurfaceGap);
            float alt = conquered
                ? BandAltitude(ConqueredOrbitBaseAltitude, ConqueredOrbitSlotStep, slot, MaxGuardSlot, cap)
                : BandAltitude(GuardOrbitBaseAltitude, GuardOrbitSlotStep, slot, MaxGuardSlot, cap);
            return Math.Max(0f, surfaceRadius) + alt;
        }

        public static float CorsairOrbitRadius(float surfaceRadius, int slot, float nearestSurfaceGap = float.PositiveInfinity)
        {
            float cap = PatrolAltitudeCap(nearestSurfaceGap);
            return Math.Max(0f, surfaceRadius) + BandAltitude(CorsairOrbitBaseAltitude, CorsairOrbitSlotStep, slot, MaxCorsairSlot, cap);
        }

        /// <summary>Vão (m, superfície a superfície) até o planeta vizinho mais próximo (ignora estrelas).</summary>
        public static float NearestSurfaceGap(System.Collections.Generic.IList<CelestialBodyPhysicsState> bodies, CelestialBodyPhysicsState body)
        {
            float best = float.PositiveInfinity;
            if (bodies == null || body == null) return best;
            for (int i = 0; i < bodies.Count; i++)
            {
                var o = bodies[i];
                if (o == null || o.IsStar || ReferenceEquals(o, body)) continue;
                float g = CosmicVec3.Distance(o.Position, body.Position) - o.SurfaceRadius - body.SurfaceRadius;
                if (g < best) best = g;
            }
            return best;
        }

        /// <summary>Elevação da patrulha (m) para um sorteio 0..1, limitada a ±120 m.</summary>
        public static float GuardElevation(float random01)
        {
            float t = Math.Max(0f, Math.Min(1f, random01));
            return (t - 0.5f) * 2f * GuardElevationMax;
        }

        /// <summary>Raio original (pré-escala 84x) para as regras de composição de esquadrão.</summary>
        public static float BaseSurfaceRadius(float scaledSurfaceRadius)
        {
            return scaledSurfaceRadius / SpaceFlightPhysicsWorld.PlanetRadiusScale;
        }

        public static int GuardCountFor(float scaledSurfaceRadius, int planetIndex, bool conquered)
        {
            if (conquered) return 2;
            return BaseSurfaceRadius(scaledSurfaceRadius) >= 8.2f || planetIndex % 3 == 0 ? 4 : 3;
        }

        public static bool SpawnsFlagship(float scaledSurfaceRadius, int planetIndex, bool conquered, bool isStarterBase)
        {
            if (conquered || isStarterBase) return false;
            return BaseSurfaceRadius(scaledSurfaceRadius) >= 8.6f || planetIndex % 4 == 0;
        }

        /// <summary>
        /// Índice do planeta dono da posição (menor altitude entre os que contêm a posição na zona) ou -1 se estiver no espaço aberto.
        /// </summary>
        public static int ResolveZoneOwner(float[] altitudes)
        {
            if (altitudes == null) return -1;
            int best = -1;
            float bestAlt = float.MaxValue;
            for (int i = 0; i < altitudes.Length; i++)
            {
                float a = altitudes[i];
                if (a <= ZoneAltitude && a < bestAlt)
                {
                    bestAlt = a;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>O jogador está na zona orbital deste planeta (e não mais perto da superfície de outro)?</summary>
        public static bool IsPlayerInZone(float playerAltitudeOwn, float playerAltitudeNearestOther)
        {
            return playerAltitudeOwn <= ZoneAltitude && playerAltitudeOwn < playerAltitudeNearestOther;
        }

        /// <summary>
        /// Estado de engajamento de UMA nave de esquadrão planetário no próximo frame.
        /// Não engajada: só engaja com o jogador DENTRO da zona do seu planeta (fora da dobra, do cooldown e da graça de spawn).
        /// Engajada: mantém até o jogador sair da trela (1,2x zona), entrar claramente na zona de um vizinho, ou a nave se afastar demais.
        /// </summary>
        public static bool ShouldEngage(
            bool currentlyEngaged,
            float playerAltitudeOwn,
            float playerAltitudeNearestOther,
            float guardAltitudeOwn,
            bool warpActive,
            float reacquireCooldown,
            float spawnGrace)
        {
            if (EnemyWarpAggroRules.MustDropTarget(warpActive, reacquireCooldown)) return false;
            if (currentlyEngaged)
            {
                return playerAltitudeOwn <= ZoneAltitude * LeashAltitudeFactor
                    && playerAltitudeOwn <= playerAltitudeNearestOther + NeighbourHandoffMargin
                    && guardAltitudeOwn <= ZoneAltitude * GuardLeashAltitudeFactor;
            }
            if (spawnGrace > 0f) return false;
            return IsPlayerInZone(playerAltitudeOwn, playerAltitudeNearestOther);
        }

        // ---------------- Visuais do campo magnético (escudo translúcido) ----------------

        private static float ShellT(float shellScale)
        {
            return Math.Max(0f, Math.Min(1f, (shellScale - MinShellScale) / (MaxShellScale - MinShellScale)));
        }

        /// <summary>Raio do escudo magnético interno: superfície + 115..200 m conforme a classe (antes: raio x 1,5..3,95 = até 4,5 km).</summary>
        public static float MagnetosphereShellRadius(float surfaceRadius, float shellScale)
        {
            float alt = MagShellMinAltitude + ShellT(shellScale) * (MagShellMaxAltitude - MagShellMinAltitude);
            return Math.Max(0f, surfaceRadius) + alt;
        }

        public static float MagnetosphereOuterShellRadius(float surfaceRadius, float shellScale)
        {
            float inner = MagnetosphereShellRadius(surfaceRadius, shellScale) - Math.Max(0f, surfaceRadius);
            return Math.Max(0f, surfaceRadius) + Math.Min(MagOuterShellMaxAltitude, inner * 1.3f);
        }

        public static float MagnetosphereDistortionRadius(float surfaceRadius, float shellScale, bool hasOuterShell)
        {
            float top = (hasOuterShell ? MagnetosphereOuterShellRadius(surfaceRadius, shellScale) : MagnetosphereShellRadius(surfaceRadius, shellScale)) - Math.Max(0f, surfaceRadius);
            return Math.Max(0f, surfaceRadius) + Math.Min(MagDistortionMaxAltitude, top + 25f);
        }
    }
}
