using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>Sentidos de um tipo de monstro (m, graus, s).</summary>
    public struct MonsterSenseProfile
    {
        /// <summary>Alcance da visão (cone frontal).</summary>
        public float SightRange;
        /// <summary>Meio-ângulo do cone de visão (60 = cone de 120°).</summary>
        public float SightHalfAngleDeg;
        /// <summary>Raio 360° que sente o herói mesmo pelas costas/sem visão (passo, cheiro): engaja na hora.</summary>
        public float ProximityRadius;
        /// <summary>Visto dentro deste raio, o monstro sai do alerta e parte para cima.</summary>
        public float EngageRadius;
        /// <summary>Alerta (CombatIdle encarando) antes de partir quando o herói está no raio de engajar.</summary>
        public float AlertEngageDelaySeconds;
        /// <summary>Sem ver o herói por este tempo, perde o aggro (alerta ou perseguição).</summary>
        public float LoseSightSeconds;
    }

    /// <summary>Estado de atenção do monstro comum (o estado de IA da cena continua Idle/Chase/Attack/Return).</summary>
    public enum MonsterAwareness { Unaware = 0, Alert = 1, Engaged = 2 }

    /// <summary>
    /// Percepção pura (sem Unity) dos monstros comuns/Generais (pedido do Mayke, t404u): com o herói no campo de visão
    /// (ângulo + distância + linha de visada) o monstro fica ATENTO encarando o herói em CombatIdle e avisa o grupo;
    /// perto demais (raio 360°) parte na hora (&lt; 0,2 s); só perde o aggro sem ver o herói por alguns segundos.
    /// A linha de visada (raycast) é feita na cena e entra aqui como bool.
    /// </summary>
    public static class MonsterPerceptionRules
    {
        /// <summary>Período dos sentidos (s). Reação a proximidade ≤ 1 período (&lt; 0,2 s).</summary>
        public const float SenseIntervalSeconds = 0.1f;
        /// <summary>Altura (fração da altura do bicho) de onde sai o raio da visão; o alvo é o peito do herói.</summary>
        public const float EyeHeightFraction = 0.8f;
        public const float HeroChestHeightMeters = 1.2f;

        /// <summary>Giro: exponencial (slerp) com teto de velocidade angular.</summary>
        public const float TurnSharpness = 10f;
        public const float MaxTurnDegPerSecond = 540f;

        public static MonsterSenseProfile ProfileFor(MonsterCombatRank rank, bool isCommonCrab)
        {
            if (isCommonCrab)
                return new MonsterSenseProfile // olhos nos pedúnculos: cone largo, visão curta
                {
                    SightRange = 9f, SightHalfAngleDeg = 80f, ProximityRadius = 4.5f, EngageRadius = 6.5f,
                    AlertEngageDelaySeconds = 0.5f, LoseSightSeconds = 3.5f
                };
            if (rank == MonsterCombatRank.General)
                return new MonsterSenseProfile
                {
                    SightRange = 13f, SightHalfAngleDeg = 65f, ProximityRadius = 5f, EngageRadius = 9f,
                    AlertEngageDelaySeconds = 0.6f, LoseSightSeconds = 5f
                };
            return new MonsterSenseProfile // batedores (humanoides)
            {
                SightRange = 11f, SightHalfAngleDeg = 60f, ProximityRadius = 4.5f, EngageRadius = 7.5f,
                AlertEngageDelaySeconds = 0.45f, LoseSightSeconds = 4f
            };
        }

        /// <summary>Ângulo (graus, 0..180) entre a frente do monstro (yaw Unity: 0 = +Z, 90 = +X) e a direção do herói.</summary>
        public static float AngleToTargetDeg(float mx, float mz, float yawDeg, float tx, float tz)
        {
            float dx = tx - mx, dz = tz - mz;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) return 0f;
            double yaw = yawDeg * Math.PI / 180.0;
            float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
            float dot = (fx * dx + fz * dz) / len;
            if (dot > 1f) dot = 1f; else if (dot < -1f) dot = -1f;
            return (float)(Math.Acos(dot) * 180.0 / Math.PI);
        }

        public static bool InSightCone(in MonsterSenseProfile p, float mx, float mz, float yawDeg, float tx, float tz)
        {
            float dx = tx - mx, dz = tz - mz;
            if (dx * dx + dz * dz > p.SightRange * p.SightRange) return false;
            return AngleToTargetDeg(mx, mz, yawDeg, tx, tz) <= p.SightHalfAngleDeg;
        }

        public static bool InProximity(in MonsterSenseProfile p, float mx, float mz, float tx, float tz)
        {
            float dx = tx - mx, dz = tz - mz;
            return dx * dx + dz * dz <= p.ProximityRadius * p.ProximityRadius;
        }

        /// <summary>Vê o herói: no cone, com linha de visada livre e sem invisibilidade.</summary>
        public static bool Sees(in MonsterSenseProfile p, float mx, float mz, float yawDeg, float tx, float tz, bool lineOfSight, bool heroInvisible) =>
            !heroInvisible && lineOfSight && InSightCone(p, mx, mz, yawDeg, tx, tz);

        /// <summary>Percebe de qualquer jeito (visão ou proximidade 360°).</summary>
        public static bool Perceives(in MonsterSenseProfile p, float mx, float mz, float yawDeg, float tx, float tz, bool lineOfSight, bool heroInvisible) =>
            InProximity(p, mx, mz, tx, tz) || Sees(p, mx, mz, yawDeg, tx, tz, lineOfSight, heroInvisible);

        /// <summary>
        /// Próximo estado de atenção de um monstro ainda não engajado.
        /// - proximidade → Engaged na hora (não dá para passar correndo do lado);
        /// - visto → Alert (encara em CombatIdle); visto no raio de engajar por AlertEngageDelay → Engaged;
        /// - alerta sem ver por LoseSightSeconds → Unaware.
        /// </summary>
        public static MonsterAwareness NextAwareness(MonsterAwareness current, in MonsterSenseProfile p, float distance,
            bool inProximity, bool sees, float alertSeconds, float unseenSeconds)
        {
            if (current == MonsterAwareness.Engaged) return current;
            if (inProximity) return MonsterAwareness.Engaged;
            if (sees)
            {
                if (current == MonsterAwareness.Alert && distance <= p.EngageRadius && alertSeconds >= p.AlertEngageDelaySeconds)
                    return MonsterAwareness.Engaged;
                return MonsterAwareness.Alert;
            }
            if (current == MonsterAwareness.Alert && unseenSeconds < p.LoseSightSeconds) return MonsterAwareness.Alert;
            return MonsterAwareness.Unaware;
        }

        /// <summary>Engajado: perde o aggro só sem perceber o herói por LoseSightSeconds.</summary>
        public static bool ShouldDropAggro(in MonsterSenseProfile p, float unseenSeconds) => unseenSeconds >= p.LoseSightSeconds;

        /// <summary>Yaw (graus) que encara o alvo.</summary>
        public static float YawTo(float mx, float mz, float tx, float tz) =>
            (float)(Math.Atan2(tx - mx, tz - mz) * 180.0 / Math.PI);

        /// <summary>Gira suave (slerp exponencial) com teto de velocidade; menor caminho; resultado em -180..180.</summary>
        public static float TurnTowardsYaw(float currentDeg, float targetDeg, float dt, float sharpness = TurnSharpness, float maxDegPerSec = MaxTurnDegPerSecond)
        {
            float diff = DeltaAngle(currentDeg, targetDeg);
            if (dt <= 0f) return Wrap(currentDeg);
            float k = 1f - (float)Math.Exp(-sharpness * dt);
            float step = diff * k;
            float cap = maxDegPerSec * dt;
            if (step > cap) step = cap; else if (step < -cap) step = -cap;
            return Wrap(currentDeg + step);
        }

        public static float DeltaAngle(float a, float b)
        {
            float d = (b - a) % 360f;
            if (d > 180f) d -= 360f; else if (d < -180f) d += 360f;
            return d;
        }

        private static float Wrap(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f; else if (a < -180f) a += 360f;
            return a;
        }
    }
}
