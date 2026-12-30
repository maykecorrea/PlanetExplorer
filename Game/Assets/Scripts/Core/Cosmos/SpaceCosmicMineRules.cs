using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regras puras (sem UnityEngine) da Mina Cósmica Flutuante [7]:
    /// constantes físicas/visuais, detonação por proximidade com raio de segurança da Nave-Mãe,
    /// raio visual anti-engolfamento, distância de borda (superfície do alvo), queda de dano
    /// e repulsão suave para evitar que a nave prenda a própria mina dentro da zona segura.
    /// </summary>
    public static class SpaceCosmicMineRules
    {
        public const float ArmDelay = 0.55f;
        public const float WarningRadius = 32f;
        public const float TriggerRadius = 22f;
        public const float BlastRadius = 46f;
        public const float Lifetime = 48f;
        public const float PlayerSafeRadius = 16f;
        public const float EjectSpeed = 48f;
        public const float LiveTriggerRadius = 36f;
        public const float MagneticTriggerRadius = 60f;
        public const float CritDamageMultiplier = 1.45f;
        public const float SafeRepulsionDamping = 1.35f;
        public const float VisualPlayerClearance = 3.5f;
        public const float VisualMinRadius = 3.5f;
        public const float VisualMaxRadius = 24.5f;
        public const float VisualOuterShellFactor = 1.24f;
        public const float MinDamageFalloff = 0.45f;
        public const float CritRadiusFraction = 0.48f;

        private const float SafeRepulsionExtraMargin = 2f;
        private const float SafeRepulsionMaxSpeed = 14f;
        public const float DefaultLiveOwnerClearance = 9.5f;
        /// <summary>Folga minima da Nave-Mae para atracao magnetica; igual a DefaultLiveOwnerClearance para eliminar a zona morta 8,0-9,5 m.</summary>
        public const float MagneticOwnerClearance = DefaultLiveOwnerClearance;
        private const float LiveVisualPlayerClearance = 2.0f;
        private const float LiveVisualOuterShellFactor = 1.15f;
        private const float LiveVisualStrictEpsilon = 0.01f;

        /// <summary>
        /// Determina se uma mina armada deve detonar por proximidade de inimigo.
        /// Retorna false quando desarmada, com distâncias inválidas ou com a Nave-Mãe dentro do raio de segurança.
        /// </summary>
        public static bool ShouldMineProximityDetonate(bool isArmed, float nearestEnemyDistance, float playerDistance)
        {
            if (!isArmed) return false;
            if (float.IsNaN(nearestEnemyDistance) || float.IsInfinity(nearestEnemyDistance) || nearestEnemyDistance < 0f)
                return false;
            if (float.IsNaN(playerDistance) || float.IsInfinity(playerDistance) || playerDistance < 0f)
                return false;

            return nearestEnemyDistance <= TriggerRadius && playerDistance >= PlayerSafeRadius;
        }

        /// <summary>
        /// Calcula o raio visual máximo da explosão garantindo que a casca externa
        /// (<see cref="VisualOuterShellFactor"/>) mantenha folga da Nave-Mãe.
        /// </summary>
        public static float ComputeMineBlastVisualRadius(float playerDistance)
        {
            if (float.IsNaN(playerDistance) || float.IsNegativeInfinity(playerDistance) || playerDistance <= 0f)
                return VisualMinRadius;
            if (float.IsPositiveInfinity(playerDistance))
                return VisualMaxRadius;

            float maxByPlayer = (Math.Max(0f, playerDistance) - VisualPlayerClearance) / VisualOuterShellFactor;
            if (maxByPlayer < VisualMinRadius) return VisualMinRadius;
            if (maxByPlayer > VisualMaxRadius) return VisualMaxRadius;
            return maxByPlayer;
        }

        /// <summary>
        /// Distância do centro da mina até a borda (superfície) de um alvo com raio <paramref name="targetRadius"/>.
        /// Entradas NaN/Inf retornam <see cref="float.PositiveInfinity"/> para evitar acerto falso no epicentro.
        /// </summary>
        public static float ComputeEdgeDistance(float centerDistance, float targetRadius)
        {
            if (float.IsNaN(centerDistance) || float.IsInfinity(centerDistance))
                return float.PositiveInfinity;

            float safeTargetRadius = float.IsNaN(targetRadius) || float.IsInfinity(targetRadius)
                ? 0f
                : Math.Max(0f, targetRadius);
            return Math.Max(0f, centerDistance - safeTargetRadius);
        }

        /// <summary>
        /// Avalia a queda linear de dano por distância de borda (1.0 no centro até <see cref="MinDamageFalloff"/>
        /// no limite de <paramref name="blastRadius"/>) e define se o impacto é crítico.
        /// </summary>
        public static float EvaluateMineDamageFalloff(float edgeDistance, float blastRadius, out bool isCrit)
        {
            float safeBlastRadius = float.IsNaN(blastRadius) || float.IsInfinity(blastRadius)
                ? BlastRadius
                : Math.Max(0.01f, blastRadius);

            if (float.IsNaN(edgeDistance) || float.IsInfinity(edgeDistance))
            {
                isCrit = false;
                return MinDamageFalloff;
            }

            float safeEdgeDist = Math.Max(0f, edgeDistance);
            float t = safeEdgeDist / safeBlastRadius;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;

            isCrit = safeEdgeDist <= safeBlastRadius * CritRadiusFraction;
            return 1f + (MinDamageFalloff - 1f) * t;
        }

        /// <summary>
        /// Velocidade suave de repulsão para fora da zona segura da Nave-Mãe:
        /// 0 quando a distância é &gt;= <see cref="PlayerSafeRadius"/> + 2m, subindo suavemente até 14 m/s em 0m.
        /// </summary>
        public static float ComputeSafeRepulsionSpeed(float playerDistance)
        {
            const float outerRadius = PlayerSafeRadius + SafeRepulsionExtraMargin;
            if (float.IsNaN(playerDistance) || float.IsInfinity(playerDistance) || playerDistance >= outerRadius)
                return 0f;

            float d = Math.Max(0f, playerDistance);
            float t = 1f - d / outerRadius;
            float smooth = t * t * (3f - 2f * t);
            return SafeRepulsionMaxSpeed * smooth;
        }

        /// <summary>
        /// Variante de combate ao vivo: detona minas armadas com inimigo dentro de <see cref="LiveTriggerRadius"/>
        /// respeitando folga mínima da Nave-Mãe (<paramref name="minOwnerClearance"/>) para evitar estouro à queima-roupa.
        /// Rejeita NaN, infinito e distâncias negativas.
        /// </summary>
        public static bool ShouldMineProximityDetonateLive(
            bool isArmed,
            float nearestEnemyDistance,
            float playerDistance,
            float minOwnerClearance = DefaultLiveOwnerClearance)
        {
            if (!isArmed) return false;
            if (float.IsNaN(nearestEnemyDistance) || float.IsInfinity(nearestEnemyDistance) || nearestEnemyDistance < 0f)
                return false;
            if (float.IsNaN(playerDistance) || float.IsInfinity(playerDistance) || playerDistance < 0f)
                return false;

            float safeClearance = float.IsNaN(minOwnerClearance) || float.IsInfinity(minOwnerClearance)
                ? DefaultLiveOwnerClearance
                : Math.Max(0f, minOwnerClearance);

            return nearestEnemyDistance <= LiveTriggerRadius && playerDistance >= safeClearance;
        }

        /// <summary>
        /// Indica se uma mina armada deve ativar atração magnética contra um inimigo dentro de
        /// <see cref="MagneticTriggerRadius"/> mantendo distância mínima de <see cref="MagneticOwnerClearance"/> (9,5 m) da Nave-Mãe.
        /// </summary>
        public static bool ShouldMineMagneticLatch(bool isArmed, float nearestEnemyDistance, float playerDistance)
        {
            if (!isArmed) return false;
            if (float.IsNaN(nearestEnemyDistance) || float.IsInfinity(nearestEnemyDistance) || nearestEnemyDistance < 0f)
                return false;
            if (float.IsNaN(playerDistance) || float.IsInfinity(playerDistance) || playerDistance < 0f)
                return false;

            return nearestEnemyDistance <= MagneticTriggerRadius && playerDistance >= MagneticOwnerClearance;
        }

        /// <summary>
        /// Raio visual dramático para explosões ao vivo, limitado a [<see cref="VisualMinRadius"/>,
        /// <see cref="VisualMaxRadius"/>] e sempre estritamente menor que (playerDistance - 2.0) / 1.15
        /// quando acima do piso mínimo (atinge &gt;= 11.5 m a partir de ~15.24 m da nave).
        /// </summary>
        public static float ComputeMineBlastVisualRadiusLive(float playerDistance)
        {
            if (float.IsNaN(playerDistance) || float.IsNegativeInfinity(playerDistance) || playerDistance <= 0f)
                return VisualMinRadius;
            if (float.IsPositiveInfinity(playerDistance))
                return VisualMaxRadius;

            float maxByPlayer = (Math.Max(0f, playerDistance) - LiveVisualPlayerClearance) / LiveVisualOuterShellFactor - LiveVisualStrictEpsilon;
            if (maxByPlayer < VisualMinRadius) return VisualMinRadius;
            if (maxByPlayer > VisualMaxRadius) return VisualMaxRadius;
            return maxByPlayer;
        }
    }
}
