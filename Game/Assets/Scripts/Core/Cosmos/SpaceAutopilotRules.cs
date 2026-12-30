using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>Esfera a evitar pelo piloto automático (planeta, Sol ou zona de captura de buraco negro).</summary>
    public struct AutopilotObstacle
    {
        public CosmicVec3 Center;
        public float Radius;
        public AutopilotObstacle(CosmicVec3 center, float radius) { Center = center; Radius = radius; }
    }

    public enum SpaceAutopilotPhase
    {
        Idle = 0,
        Cruising = 1,
        WarpTransit = 2,
        Arrived = 3
    }

    /// <summary>
    /// Regras puras do Piloto Automático da Nave-Mãe (clique no Mapa do Universo):
    /// rumo com desvio de planetas/Sol/buracos negros, lei de controle suave (yaw/pitch/roll + correção lateral),
    /// chegada no raio de acoplagem, ETA e cancelamento por comando manual.
    /// A nave voa no cruzeiro iônico normal (85 m/s base) — sem dobra e sem turbo.
    /// </summary>
    public static class SpaceAutopilotRules
    {
        public const float ManualLinearCancelThreshold = 0.2f;
        public const float ManualRotationCancelThreshold = 0.25f;
        public const float MouseSteerCancelThreshold = 0.45f;
        public const float EngageManualCancelGraceSeconds = 0.75f;
        public const float ArrivalRadiusFactor = 0.96f;
        public const float SteerGain = 2.4f;
        public const float SteerDamping = 0.42f;

        /// <summary>Raio de chegada: borda da órbita de acoplagem (onde [F]/entrada é válida).</summary>
        public static float ComputeArrivalRadius(float dockingOrbitRadius, float surfaceRadius)
        {
            float dock = dockingOrbitRadius > 1f ? dockingOrbitRadius : surfaceRadius + 350f;
            return Math.Max(surfaceRadius + 20f, dock * ArrivalRadiusFactor);
        }

        public static bool HasArrived(float distanceToTargetCenter, float arrivalRadius)
        {
            return distanceToTargetCenter <= arrivalRadius;
        }

        /// <summary>Qualquer comando manual intencional assume o controle (W/A/S/D, Espaço/Ctrl, Q/E, setas, X, analógico ou mouse forte).</summary>
        public static bool ShouldCancelForManualInput(SpaceFlightControlInput manual, float mouseSteerMagnitude)
        {
            return ShouldCancelForManualInput(manual, mouseSteerMagnitude, ignoreMouseDuringGrace: false);
        }

        /// <summary>
        /// Variante com janela de proteção pós-engajamento: logo após clicar 2x no Mapa do Universo e fechar o mapa,
        /// o re-travamento do cursor pode gerar 1 pico de delta do mouse — durante essa fração de segundo apenas
        /// comandos explícitos de teclado/gamepad cancelam o piloto automático.
        /// </summary>
        public static bool ShouldCancelForManualInput(SpaceFlightControlInput manual, float mouseSteerMagnitude, bool ignoreMouseDuringGrace)
        {
            if (manual.Brake) return true;
            if (Math.Abs(manual.ThrottleForward) > ManualLinearCancelThreshold) return true;
            if (Math.Abs(manual.StrafeRight) > ManualLinearCancelThreshold) return true;
            if (Math.Abs(manual.StrafeUp) > ManualLinearCancelThreshold) return true;
            if (Math.Abs(manual.Pitch) > ManualRotationCancelThreshold) return true;
            if (Math.Abs(manual.Yaw) > ManualRotationCancelThreshold) return true;
            if (Math.Abs(manual.Roll) > ManualRotationCancelThreshold) return true;
            if (ignoreMouseDuringGrace) return false;
            return mouseSteerMagnitude > MouseSteerCancelThreshold;
        }

        /// <summary>
        /// Raio de segurança de cada corpo: planetas = atmosfera + folga; Sol = zona térmica;
        /// buracos negros = zona sem retorno x1.6 (o motor convencional não escapa de lá).
        /// </summary>
        public static float PlanetClearance(float surfaceRadius, float atmosphereRadius)
        {
            return Math.Max(surfaceRadius * 1.25f, atmosphereRadius) + 120f;
        }

        public static float BlackHoleClearance(float noEscapeRadius, float accretionOuterRadius)
        {
            return Math.Max(noEscapeRadius * 1.6f, accretionOuterRadius * 1.15f) + 200f;
        }

        /// <summary>
        /// Rumo desejado (unitário) para o alvo, desviando tangencialmente de toda esfera que cruza o segmento até o alvo
        /// (dentro do alcance de antecipação). Se a nave já estiver dentro de uma esfera, empurra radialmente para fora.
        /// </summary>
        public static CosmicVec3 ComputeDesiredHeading(CosmicVec3 shipPos, CosmicVec3 targetPos, IReadOnlyList<AutopilotObstacle> obstacles, float lookAheadMeters)
        {
            CosmicVec3 toT = targetPos - shipPos;
            float dist = toT.Magnitude;
            if (dist < 1e-3f) return new CosmicVec3(0f, 0f, 1f);
            CosmicVec3 d = toT * (1f / dist);
            CosmicVec3 steer = d;
            float look = Math.Max(50f, lookAheadMeters);
            if (obstacles == null) return d;

            for (int i = 0; i < obstacles.Count; i++)
            {
                var ob = obstacles[i];
                float R = ob.Radius;
                if (R <= 0f) continue;
                CosmicVec3 rel = ob.Center - shipPos;
                float centerDist = rel.Magnitude;

                // Já dentro da esfera de segurança: sai radialmente (prioridade máxima)
                if (centerDist < R)
                {
                    CosmicVec3 outDir = centerDist > 1e-3f ? (rel * (-1f / centerDist)) : PerpendicularTo(d);
                    float depth = (R - centerDist) / R;
                    steer = steer + outDir * (1.5f + 3f * depth);
                    continue;
                }

                float along = CosmicQuat.Dot(rel, d);
                if (along <= 0f) continue;                       // atrás da nave
                if (along > Math.Min(dist, look) + R) continue;  // além do alvo ou fora do alcance
                float clampedAlong = Math.Min(along, dist);
                CosmicVec3 closest = shipPos + d * clampedAlong;
                CosmicVec3 offset = closest - ob.Center;
                float offDist = offset.Magnitude;
                if (offDist >= R) continue;

                CosmicVec3 away = offDist > 1e-3f ? offset * (1f / offDist) : PerpendicularTo(d);
                float penetration = (R - offDist) / R;                  // 0..1
                float proximity = 1f + Math.Max(0f, (look - along) / look); // 1..2 (mais perto = mais forte)
                steer = steer + away * (penetration * proximity * 1.6f);
            }

            float m = steer.Magnitude;
            return m > 1e-4f ? steer * (1f / m) : d;
        }

        public static CosmicVec3 PerpendicularTo(CosmicVec3 d)
        {
            CosmicVec3 up = new CosmicVec3(0f, 1f, 0f);
            CosmicVec3 p = CosmicQuat.Cross(d, up);
            if (p.SqrMagnitude < 1e-6f) p = CosmicQuat.Cross(d, new CosmicVec3(1f, 0f, 0f));
            return p.Normalized;
        }

        /// <summary>Converte um vetor do mundo para o referencial local da nave (inversa da orientação).</summary>
        public static CosmicVec3 WorldToLocal(CosmicQuat orientation, CosmicVec3 world)
        {
            var inv = new CosmicQuat(-orientation.X, -orientation.Y, -orientation.Z, orientation.W);
            return inv.Rotate(world);
        }

        /// <summary>
        /// Lei de controle suave: aponta o nariz (Yaw/Pitch com amortecimento da velocidade angular), nivela as asas (Roll),
        /// corta deriva lateral com RCS (Strafe) e dosa o empuxo pelo alinhamento. Nunca usa turbo nem freio inercial.
        /// Convenções do motor: Pitch +1 = nariz para baixo, Yaw +1 = direita, Roll +1 = asa direita sobe.
        /// </summary>
        public static SpaceFlightControlInput ComputeSteeringInput(
            CosmicQuat orientation, CosmicVec3 localAngularVelocity, CosmicVec3 velocity, CosmicVec3 desiredHeading)
        {
            var input = new SpaceFlightControlInput();
            CosmicVec3 local = WorldToLocal(orientation, desiredHeading.Normalized);
            float horiz = (float)Math.Sqrt(local.X * local.X + local.Z * local.Z);
            float yawErr = (float)Math.Atan2(local.X, local.Z);
            float pitchErr = (float)Math.Atan2(local.Y, Math.Max(1e-4f, horiz));

            input.Yaw = Clamp(yawErr * SteerGain - localAngularVelocity.Y * SteerDamping, -1f, 1f);
            input.Pitch = Clamp(-pitchErr * SteerGain - localAngularVelocity.X * SteerDamping, -1f, 1f);

            CosmicVec3 right = orientation.Right;
            CosmicVec3 up = orientation.Up;
            float rollCmd = -right.Y * 1.6f - localAngularVelocity.Z * 0.3f;
            if (up.Y < -0.2f) rollCmd = right.Y >= 0f ? -1f : 1f; // de cabeça para baixo: rola para voltar
            input.Roll = Clamp(rollCmd, -0.8f, 0.8f);

            float align = local.Z; // cos(ângulo até o rumo)
            input.ThrottleForward = align > 0.85f ? 1f : (align > 0.4f ? 0.45f : 0f);

            CosmicVec3 localVel = WorldToLocal(orientation, velocity);
            input.StrafeRight = Clamp(-localVel.X / 18f, -0.6f, 0.6f);
            input.StrafeUp = Clamp(-localVel.Y / 18f, -0.6f, 0.6f);

            input.Afterburner = false;
            input.Brake = false;
            return input;
        }

        /// <summary>ETA até a borda de chegada: usa a velocidade de aproximação real quando ela supera metade do cruzeiro.</summary>
        public static float EstimateEtaSeconds(float distanceToArrivalEdge, float closingSpeed, float cruiseSpeed)
        {
            float remaining = Math.Max(0f, distanceToArrivalEdge);
            float cruise = Math.Max(1f, cruiseSpeed);
            float v = closingSpeed > cruise * 0.5f ? closingSpeed : cruise;
            return remaining / v;
        }

        /// <summary>
        /// Posição de interceptação (2 iterações) para alvos orbitais em movimento.
        /// Limita o tempo de antecipação a [0, maxLeadSeconds] para evitar deriva excessiva em grandes distâncias.
        /// </summary>
        public static CosmicVec3 ComputeLeadTargetPosition(
            CosmicVec3 shipPos,
            CosmicVec3 targetPos,
            CosmicVec3 targetVel,
            float cruiseSpeed,
            float maxLeadSeconds = 45f)
        {
            if (!IsFinite(cruiseSpeed) || cruiseSpeed <= 0f)
                return targetPos;
            float cap = IsFinite(maxLeadSeconds) ? Math.Max(0f, maxLeadSeconds) : 0f;
            if (cap <= 0f || targetVel.SqrMagnitude < 1e-6f)
                return targetPos;

            CosmicVec3 aim = targetPos;
            for (int pass = 0; pass < 2; pass++)
            {
                float dist = (aim - shipPos).Magnitude;
                if (!IsFinite(dist)) return targetPos;
                float t = Clamp(dist / cruiseSpeed, 0f, cap);
                aim = targetPos + targetVel * t;
            }
            return aim;
        }

        /// <summary>
        /// ETA relativo até a borda de chegada levando em conta a velocidade do alvo orbital ao longo da linha de visada.
        /// Retorna 0 se já dentro do raio de chegada, ou PositiveInfinity se inalcançável (velocidade &lt;= 0 ou alvo se afastando).
        /// </summary>
        public static float ComputeRelativeClosingEtaSeconds(
            CosmicVec3 shipPos,
            CosmicVec3 targetPos,
            CosmicVec3 targetVel,
            float arrivalRadius,
            float cruiseSpeed)
        {
            double dx = (double)targetPos.X - shipPos.X;
            double dy = (double)targetPos.Y - shipPos.Y;
            double dz = (double)targetPos.Z - shipPos.Z;
            double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (!IsFinite(dist)) return 0f;

            double safeArrival = IsFinite(arrivalRadius) ? Math.Max(0.0, (double)arrivalRadius) : 0.0;
            if (dist <= safeArrival) return 0f;

            if (!IsFinite(cruiseSpeed) || cruiseSpeed <= 0f) return float.PositiveInfinity;

            double remaining = dist - safeArrival;
            if (dist <= 1e-12) return 0f;

            double invDist = 1.0 / dist;
            double targetRadialSpeed = targetVel.X * (dx * invDist) + targetVel.Y * (dy * invDist) + targetVel.Z * (dz * invDist);
            double relClosing = IsFinite(targetRadialSpeed)
                ? (double)cruiseSpeed - targetRadialSpeed
                : (double)cruiseSpeed;
            if (!IsFinite(relClosing) || relClosing <= 0.0) return float.PositiveInfinity;

            double eta = remaining / relClosing;
            return !IsFinite(eta) || eta < 0.0 ? float.PositiveInfinity : (float)eta;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v)) return 0f;
            return v < min ? min : (v > max ? max : v);
        }
    }
}
