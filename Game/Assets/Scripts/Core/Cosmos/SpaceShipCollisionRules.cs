using System;
using System.Globalization;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Resultado puro (sem dependencia de plataforma) da avaliacao de colisao entre a nave do jogador
    /// e outra nave espacial (frota aliada/inimiga ou guarda/patrulha inimiga).
    /// </summary>
    public struct ShipCollisionEvaluation
    {
        public bool Collided;
        public bool IsHeadOn;
        public float ClosingSpeed;
        public float ClosestDistance;
        public CosmicVec3 ContactNormal;
        public CosmicVec3 ResolvedPlayerPosition;
        public CosmicVec3 ResolvedPlayerVelocity;
        public CosmicVec3 ContactPoint;
    }

    /// <summary>
    /// Regras puras (C# 9.0, Core) para deteccao anti-tunelamento, classificacao de colisao frontal,
    /// separacao fisica, ricochete seguro e textos localizados Zero-Emoji de colisao entre naves.
    /// </summary>
    public static class SpaceShipCollisionRules
    {
        public const float HeadOnHullDamageRatio = 0.50f;
        public const float HeadOnApproachCosMin = 0.45f;
        public const float MinHeadOnClosingSpeed = 12.0f;
        public const float CollisionDamageCooldownSeconds = 1.10f;
        public const float HullRegenSuppressSeconds = 3.50f;
        public const float CollisionRestitution = 0.58f;
        public const float MinBounceSpeed = 28.0f;
        public const float MaxBounceSpeed = 180.0f;
        public const float SeparationSkinMeters = 0.45f;

        /// <summary>
        /// Calcula o raio fisico de colisao do casco do jogador a partir do raio visual da nave.
        /// </summary>
        public static float ComputePlayerCollisionRadius(float visualRadius)
        {
            if (!IsFinite(visualRadius))
                return 3.6f;

            float scaled = visualRadius * 1.15f;
            if (scaled < 3.6f) return 3.6f;
            if (scaled > 16.5f) return 16.5f;
            return scaled;
        }

        /// <summary>
        /// Avalia colisao varrida assumindo outro corpo estatico (prevOtherPos = otherPos)
        /// no intervalo do frame. Mantido por compatibilidade com chamadores e testes existentes.
        /// </summary>
        public static bool EvaluateSweptShipCollision(
            CosmicVec3 prevPlayerPos,
            CosmicVec3 currPlayerPos,
            CosmicVec3 playerVel,
            CosmicVec3 playerForward,
            float playerRadius,
            CosmicVec3 otherPos,
            CosmicVec3 otherVel,
            CosmicVec3 otherForward,
            float otherRadius,
            out ShipCollisionEvaluation result)
        {
            return EvaluateSweptShipCollision(
                prevPlayerPos,
                currPlayerPos,
                playerVel,
                playerForward,
                playerRadius,
                otherPos,
                otherPos,
                otherVel,
                otherForward,
                otherRadius,
                out result);
        }

        /// <summary>
        /// Avalia colisao varrida relativa (segmento prevPlayerPos - prevOtherPos -> currPlayerPos - otherPos
        /// vs esfera centrada na origem) evitando tunelamento mesmo quando ambos os corpos se movem.
        /// Quando ha contato, devolve normal unitaria (other -> player), posicao separada relativa a otherPos,
        /// velocidade com ricochete limitada a MaxBounceSpeed e classificacao frontal.
        /// </summary>
        public static bool EvaluateSweptShipCollision(
            CosmicVec3 prevPlayerPos,
            CosmicVec3 currPlayerPos,
            CosmicVec3 playerVel,
            CosmicVec3 playerForward,
            float playerRadius,
            CosmicVec3 prevOtherPos,
            CosmicVec3 otherPos,
            CosmicVec3 otherVel,
            CosmicVec3 otherForward,
            float otherRadius,
            out ShipCollisionEvaluation result)
        {
            result = default;

            float safePlayerRadius = Math.Max(0.5f, IsFinite(playerRadius) ? playerRadius : 0.5f);
            float safeOtherRadius = Math.Max(0.5f, IsFinite(otherRadius) ? otherRadius : 0.5f);
            float combined = safePlayerRadius + safeOtherRadius;

            CosmicVec3 segStartRel = prevPlayerPos - prevOtherPos;
            CosmicVec3 segEndRel = currPlayerPos - otherPos;
            CosmicVec3 segDelta = segEndRel - segStartRel;
            float segLenSqr = CosmicQuat.Dot(segDelta, segDelta);

            float t = 0f;
            if (segLenSqr > 1e-8f)
            {
                t = -CosmicQuat.Dot(segStartRel, segDelta) / segLenSqr;
                if (t < 0f) t = 0f;
                else if (t > 1f) t = 1f;
            }

            CosmicVec3 closestRel = segStartRel + segDelta * t;
            float closestDist = closestRel.Magnitude;
            result.ClosestDistance = closestDist;

            if (!IsFinite(closestDist) || closestDist > combined)
            {
                result.Collided = false;
                return false;
            }

            CosmicVec3 safePlayerVel = SanitizeVec(playerVel);
            CosmicVec3 safeOtherVel = SanitizeVec(otherVel);
            CosmicVec3 relVel = safePlayerVel - safeOtherVel;

            CosmicVec3 normal;
            if (closestDist > 1e-4f)
            {
                normal = closestRel * (1f / closestDist);
            }
            else
            {
                normal = ResolveFallbackNormal(relVel, playerForward, segStartRel);
            }

            float vn = CosmicQuat.Dot(relVel, normal);
            float closingSpeed = -vn;

            CosmicVec3 pFwd = NormalizeOrZero(playerForward);
            CosmicVec3 oFwd = NormalizeOrZero(otherForward);
            float playerFwdDotToOther = CosmicQuat.Dot(pFwd, normal * -1f);
            float otherFwdDotToPlayer = CosmicQuat.Dot(oFwd, normal);
            bool playerFacingOther = playerFwdDotToOther >= HeadOnApproachCosMin;
            bool otherFacingPlayer = otherFwdDotToPlayer >= HeadOnApproachCosMin;
            bool playerFacingAway = playerFwdDotToOther <= -HeadOnApproachCosMin;
            bool otherFacingAway = otherFwdDotToPlayer <= -HeadOnApproachCosMin;
            bool playerClosing = CosmicQuat.Dot(safePlayerVel, normal * -1f) >= MinHeadOnClosingSpeed * 0.5f;
            bool otherClosing = CosmicQuat.Dot(safeOtherVel, normal) >= MinHeadOnClosingSpeed * 0.5f;
            // Preserva colisoes frontais simetricas (nariz-com-nariz) e abalroamentos ativos (nariz-no-casco lateral),
            // impedindo falsos frontais ao acertar a traseira de uma nave em fuga ou ao ser atingido fugindo/parado.
            bool noseToNose = playerFacingOther && otherFacingPlayer;
            bool noseToBroadside = (playerFacingOther && playerClosing && !otherFacingAway)
                                || (otherFacingPlayer && otherClosing && !playerFacingAway);
            bool isHeadOn = closingSpeed >= MinHeadOnClosingSpeed && (noseToNose || noseToBroadside);

            CosmicVec3 resolvedPos = otherPos + normal * (combined + SeparationSkinMeters);

            CosmicVec3 relTangent = relVel - normal * vn;
            float tangentMag = relTangent.Magnitude;
            if (tangentMag > MaxBounceSpeed && tangentMag > 1e-5f)
            {
                relTangent = relTangent * (MaxBounceSpeed / tangentMag);
            }

            float outNormalSpeed;
            if (vn < 0f)
            {
                outNormalSpeed = (-vn) * CollisionRestitution;
                if (outNormalSpeed < MinBounceSpeed) outNormalSpeed = MinBounceSpeed;
            }
            else
            {
                // Naves ja estao se afastando (ou raspando tangencialmente): nao injeta impulso artificial de ricochete.
                outNormalSpeed = vn;
            }
            if (outNormalSpeed > MaxBounceSpeed) outNormalSpeed = MaxBounceSpeed;

            CosmicVec3 resolvedVel = relTangent + normal * outNormalSpeed + safeOtherVel;
            float resolvedSpeed = resolvedVel.Magnitude;
            if (!IsFinite(resolvedSpeed))
            {
                resolvedVel = normal * MinBounceSpeed;
            }
            else if (resolvedSpeed > MaxBounceSpeed && resolvedSpeed > 1e-5f)
            {
                resolvedVel = resolvedVel * (MaxBounceSpeed / resolvedSpeed);
            }
            CosmicVec3 contactPoint = otherPos + normal * safeOtherRadius;

            result.Collided = true;
            result.IsHeadOn = isHeadOn;
            result.ClosingSpeed = closingSpeed;
            result.ClosestDistance = closestDist;
            result.ContactNormal = normal;
            result.ResolvedPlayerPosition = resolvedPos;
            result.ResolvedPlayerVelocity = resolvedVel;
            result.ContactPoint = contactPoint;
            return true;
        }

        /// <summary>
        /// Texto curto para o alerta superior/toast de colisao frontal entre naves nos 7 idiomas (Zero-Emoji).
        /// </summary>
        public static string GetHeadOnWarningBannerText(GameLanguage lang, int appliedDamage, int hullPercentRemaining)
        {
            string dmg = Math.Max(0, appliedDamage).ToString(CultureInfo.InvariantCulture);
            string pct = Math.Max(0, Math.Min(100, hullPercentRemaining)).ToString(CultureInfo.InvariantCulture);

            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return $"COLISÃO FRONTAL! -{dmg} CASCO ({pct}% rest.)";
                case GameLanguage.FR:
                    return $"COLLISION FRONTALE ! -{dmg} COQUE ({pct}% rest.)";
                case GameLanguage.AL:
                    return $"FRONTALKOLLISION! -{dmg} HÜLLE ({pct}% übrig)";
                case GameLanguage.CH:
                    return $"迎面相撞！-{dmg} 船体（剩余 {pct}%）";
                case GameLanguage.AR:
                    return $"تصادم أمامي! -{dmg} الهيكل ({pct}% متبقي)";
                case GameLanguage.EN:
                default:
                    return $"HEAD-ON COLLISION! -{dmg} HULL ({pct}% left)";
            }
        }

        /// <summary>
        /// Texto flutuante de dano para colisao frontal entre naves nos 7 idiomas (Zero-Emoji).
        /// </summary>
        public static string GetHeadOnPopupText(GameLanguage lang, int appliedDamage)
        {
            string dmg = Math.Max(0, appliedDamage).ToString(CultureInfo.InvariantCulture);

            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return $"-{dmg} CASCO (-50%)";
                case GameLanguage.FR:
                    return $"-{dmg} COQUE (-50%)";
                case GameLanguage.AL:
                    return $"-{dmg} HÜLLE (-50%)";
                case GameLanguage.CH:
                    return $"-{dmg} 船体 (-50%)";
                case GameLanguage.AR:
                    return $"-{dmg} الهيكل (-50%)";
                case GameLanguage.EN:
                default:
                    return $"-{dmg} HULL (-50%)";
            }
        }

        /// <summary>
        /// Texto curto para raspao/impacto lateral nao letal entre naves nos 7 idiomas (Zero-Emoji).
        /// </summary>
        public static string GetGlancingToastText(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "Impacto lateral entre naves — casco intacto.";
                case GameLanguage.FR:
                    return "Impact latéral entre vaisseaux — coque intacte.";
                case GameLanguage.AL:
                    return "Streifkollision — Hülle intakt.";
                case GameLanguage.CH:
                    return "舰船擦碰 — 船体完好。";
                case GameLanguage.AR:
                    return "احتكاك جانبي بين السفن — الهيكل سليم.";
                case GameLanguage.EN:
                default:
                    return "Glancing ship impact — hull intact.";
            }
        }

        private static CosmicVec3 ResolveFallbackNormal(CosmicVec3 relVel, CosmicVec3 playerForward, CosmicVec3 segStartRel)
        {
            if (segStartRel.SqrMagnitude <= 1e-6f)
            {
                CosmicVec3 negRelVel = NormalizeOrZero(relVel * -1f);
                if (negRelVel.SqrMagnitude > 1e-6f)
                    return negRelVel;
            }

            CosmicVec3 negFwd = NormalizeOrZero(playerForward * -1f);
            if (negFwd.SqrMagnitude > 1e-6f)
                return negFwd;

            CosmicVec3 fromStart = NormalizeOrZero(segStartRel);
            if (fromStart.SqrMagnitude > 1e-6f)
                return fromStart;

            return new CosmicVec3(0f, 1f, 0f);
        }

        private static CosmicVec3 NormalizeOrZero(CosmicVec3 v)
        {
            if (!IsFinite(v.X) || !IsFinite(v.Y) || !IsFinite(v.Z))
                return CosmicVec3.Zero;

            float mag = v.Magnitude;
            if (!IsFinite(mag) || mag <= 1e-5f)
                return CosmicVec3.Zero;

            return v * (1f / mag);
        }

        private static CosmicVec3 SanitizeVec(CosmicVec3 v)
        {
            return new CosmicVec3(
                IsFinite(v.X) ? v.X : 0f,
                IsFinite(v.Y) ? v.Y : 0f,
                IsFinite(v.Z) ? v.Z : 0f);
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }
    }
}
