using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Guardião físico unificado de Linha de Visão (LoS) em combate, colisão de projéteis em voo
    /// e desvio inteligente ao redor de paredes, raízes, pilares e rochas (Zero-GC com RaycastNonAlloc).
    /// Impede que jogadores, aliados ou monstros ataquem através de obstáculos sólidos e faz com que
    /// contornem o bloqueio naturalmente quando o alvo está atrás de cobertura.
    /// </summary>
    public static class CombatLineOfSightAndDetour
    {
        private static readonly RaycastHit[] RayHits = new RaycastHit[32];
        private static readonly float[] DetourAnglesDeg = { 0f, 28f, -28f, 56f, -56f, 84f, -84f, 112f, -112f, 140f, -140f };

        /// <summary>
        /// Verifica se há linha de visão livre entre dois pontos de combate (peito ~0,95 m + ombro ~1,45 m +
        /// varredura esférica fina contra pilares e quinas), retornando false se qualquer parede, raiz, tronco,
        /// pilar, rocha ou edificação sólida bloquear o segmento.
        /// Ignora triggers, terrenos/pisos planos caminháveis e os próprios atores/monstros.
        /// </summary>
        public static bool HasCombatLineOfSight(
            Vector3 fromFeetOrPos,
            Vector3 toFeetOrPos,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float rayHeight = 0.95f)
        {
            Vector3 aLow = fromFeetOrPos + Vector3.up * rayHeight;
            Vector3 bLow = toFeetOrPos + Vector3.up * rayHeight;
            if (SegmentHitsWorldObstacle(aLow, bLow, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.10f))
                return false;

            // Segundo raio na altura do ombro/cabeça (~1,45 m) evita atravessar paredes/arcos com fresta inferior
            Vector3 aHigh = fromFeetOrPos + Vector3.up * (rayHeight + 0.50f);
            Vector3 bHigh = toFeetOrPos + Vector3.up * (rayHeight + 0.50f);
            if (SegmentHitsWorldObstacle(aHigh, bHigh, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.10f))
                return false;

            // SphereCast estreito (raio 0,12 m) pega frestas finas entre blocos/pilares de parede
            if (SegmentSphereHitsWorldObstacle(aLow, bLow, 0.12f, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.12f))
                return false;

            return true;
        }

        /// <summary>
        /// Guardião completo de Linha de Visão: exige segmento limpo TANTO na malha lógica de navegação 2D
        /// (paredes de caverna/cidade/penhascos) QUANTO na física 3D (pilares, arcos, fontes, rochas e paredes sólidas).
        /// </summary>
        public static bool HasCombatLineOfSightWithGrid(
            Vector3 fromFeetOrPos,
            Vector3 toFeetOrPos,
            Func<Vector3, Vector3, bool> gridLineClear,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float rayHeight = 0.95f)
        {
            if (gridLineClear != null && !gridLineClear(fromFeetOrPos, toFeetOrPos))
                return false;
            return HasCombatLineOfSight(fromFeetOrPos, toFeetOrPos, ignoreRootA, ignoreRootB, rayHeight);
        }

        /// <summary>
        /// Recorta um ponto de mira/área no primeiro obstáculo sólido encontrado a partir da origem, impedindo que
        /// telegráficos ou magias de área caiam do outro lado de uma parede.
        /// </summary>
        public static Vector3 ClampPointBeforeWall(
            Vector3 originPos,
            Vector3 desiredPos,
            Transform ignoreRoot = null,
            float rayHeight = 0.95f,
            float pullbackMeters = 0.28f)
        {
            Vector3 a = originPos + Vector3.up * rayHeight;
            Vector3 b = desiredPos + Vector3.up * rayHeight;
            if (!SegmentHitsWorldObstacle(a, b, out Vector3 hitPt, ignoreRoot, null, endpointTrim: 0.08f))
                return desiredPos;

            Vector3 flatDelta = hitPt - originPos;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;
            if (dist <= pullbackMeters + 0.05f)
                return new Vector3(originPos.x, desiredPos.y, originPos.z);

            Vector3 clamped = originPos + (flatDelta / dist) * (dist - pullbackMeters);
            clamped.y = desiredPos.y;
            return clamped;
        }

        /// <summary>
        /// Testa um segmento de voo de projétil (ou deslocamento de corpo) contra obstáculos sólidos do cenário.
        /// Retorna true com <paramref name="hitPoint"/> quando atinge uma parede, raiz, tronco ou pilar sólido.
        /// </summary>
        public static bool SegmentHitsWorldObstacle(
            Vector3 startWorld,
            Vector3 endWorld,
            out Vector3 hitPoint,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float endpointTrim = 0.04f)
        {
            hitPoint = endWorld;
            Vector3 delta = endWorld - startWorld;
            float dist = delta.magnitude;
            if (dist <= Mathf.Max(0.05f, endpointTrim * 2f + 0.05f))
                return false;

            Vector3 dir = delta / dist;
            Vector3 rayStart = startWorld + dir * endpointTrim;
            float rayDist = dist - endpointTrim * 2f;
            if (rayDist <= 0.05f)
                return false;

            int count = Physics.RaycastNonAlloc(
                rayStart,
                dir,
                RayHits,
                rayDist,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float closest = float.MaxValue;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var hit = RayHits[i];
                if (!IsBlockingWorldObstacle(hit, ignoreRootA, ignoreRootB))
                    continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    hitPoint = hit.point;
                    blocked = true;
                }
            }
            return blocked;
        }

        private static bool SegmentSphereHitsWorldObstacle(
            Vector3 startWorld,
            Vector3 endWorld,
            float radius,
            out Vector3 hitPoint,
            Transform ignoreRootA,
            Transform ignoreRootB,
            float endpointTrim)
        {
            hitPoint = endWorld;
            Vector3 delta = endWorld - startWorld;
            float dist = delta.magnitude;
            if (dist <= Mathf.Max(0.10f, endpointTrim * 2f + radius + 0.05f))
                return false;

            Vector3 dir = delta / dist;
            Vector3 castStart = startWorld + dir * endpointTrim;
            float castDist = dist - endpointTrim * 2f;
            if (castDist <= 0.05f)
                return false;

            int count = Physics.SphereCastNonAlloc(
                castStart,
                radius,
                dir,
                RayHits,
                castDist,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float closest = float.MaxValue;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var hit = RayHits[i];
                if (hit.distance <= 0.0001f) continue;
                if (!IsBlockingWorldObstacle(hit, ignoreRootA, ignoreRootB))
                    continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    hitPoint = hit.point;
                    blocked = true;
                }
            }
            return blocked;
        }

        /// <summary>
        /// Verifica se um passo horizontal de corpo (caminhada, knockback ou dash) está livre de colisores sólidos de parede/raiz.
        /// Testa em duas alturas (baixa ~0,62-0,65 m e média ~0,95 m) para ignorar degraus abaixo de 0,60 m sem deixar passar rochas, pilares ou paredes acima de 0,62 m.
        /// </summary>
        public static bool HasClearBodyStep(
            Vector3 fromFeet,
            Vector3 toFeet,
            Transform ignoreRoot = null,
            float bodyRadius = 0.35f,
            float probeHeight = 0.85f)
        {
            Vector3 delta = toFeet - fromFeet;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.01f) return true;
            Vector3 dir = delta / dist;
            float stepLen = dist + bodyRadius;

            float lowHeight = Mathf.Max(0.62f, Mathf.Min(0.65f, probeHeight));
            Vector3 aLow = fromFeet + Vector3.up * lowHeight;
            Vector3 bLow = aLow + dir * stepLen;
            if (SegmentHitsWorldObstacle(aLow, bLow, out _, ignoreRoot, null, endpointTrim: 0.02f))
                return false;

            float midHeight = Mathf.Max(0.95f, probeHeight);
            if (Mathf.Abs(midHeight - lowHeight) > 0.05f)
            {
                Vector3 aMid = fromFeet + Vector3.up * midHeight;
                Vector3 bMid = aMid + dir * stepLen;
                if (SegmentHitsWorldObstacle(aMid, bMid, out _, ignoreRoot, null, endpointTrim: 0.02f))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Escolhe uma direção horizontal livre contornando paredes/raízes/pilares quando a linha reta até o alvo está bloqueada.
        /// Mantém memória lateral (<paramref name="preferredSide"/>) para evitar oscilação esquerda/direita.
        /// </summary>
        public static Vector3 ChooseDetourDirection(
            Vector3 originFeet,
            Vector3 targetPos,
            float lookaheadMeters,
            ref int preferredSide,
            Func<Vector3, bool> isPointBlocked = null,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null)
        {
            Vector3 flat = targetPos - originFeet;
            flat.y = 0f;
            float dist = flat.magnitude;
            if (dist < 0.01f) return Vector3.zero;
            Vector3 baseDir = flat / dist;
            if (preferredSide == 0) preferredSide = 1;

            float probeDist = Mathf.Min(Mathf.Max(1.0f, lookaheadMeters), Mathf.Max(0.8f, dist));
            for (int i = 0; i < DetourAnglesDeg.Length; i++)
            {
                float rawAng = DetourAnglesDeg[i];
                float ang = rawAng * preferredSide;
                Vector3 candDir = i == 0 ? baseDir : (Quaternion.Euler(0f, ang, 0f) * baseDir);
                Vector3 probeEnd = originFeet + candDir * probeDist;

                if (isPointBlocked != null && isPointBlocked(probeEnd))
                    continue;
                if (!HasClearBodyStep(originFeet, probeEnd, ignoreRootA, bodyRadius: 0.32f, probeHeight: 0.85f))
                    continue;

                if (i > 0)
                    preferredSide = ang >= 0f ? 1 : -1;
                return candDir.normalized;
            }

            // Fallback: desliza tangencialmente pelo lado preferido para destravar encostado na raiz
            Vector3 tangent = Vector3.Cross(Vector3.up, baseDir) * preferredSide;
            return tangent.sqrMagnitude > 0.001f ? tangent.normalized : baseDir;
        }

        private static bool IsBlockingWorldObstacle(RaycastHit hit, Transform ignoreRootA, Transform ignoreRootB)
        {
            var col = hit.collider;
            if (col == null || col.isTrigger) return false;
            if (col is TerrainCollider) return false;

            // Pisos planos, plataformas, pontes e rampas caminháveis (normal apontando para cima) nunca bloqueiam LoS horizontal
            if (hit.normal.y > 0.72f) return false;

            Transform tr = col.transform;
            if (ignoreRootA != null && (tr == ignoreRootA || tr.IsChildOf(ignoreRootA))) return false;
            if (ignoreRootB != null && (tr == ignoreRootB || tr.IsChildOf(ignoreRootB))) return false;

            if (IsActorOrNonObstacleTransform(tr, col)) return false;
            return true;
        }

        private static bool IsActorOrNonObstacleTransform(Transform tr, Collider col)
        {
            if (tr == null) return true;
            if (tr.GetComponentInParent<HeroAnimationController>() != null) return true;
            if (tr.GetComponentInParent<CharacterController>() != null) return true;

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obstacleLayer > 0 && tr.gameObject.layer == obstacleLayer)
                return false;

            if (col != null && SolidWorldPropColliders.IsWalkableGroundCollider(col))
                return true;

            if (IsGroundOrWaterName(tr.name))
                return true;

            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                if (IsActorOrFxName(cur.name))
                    return true;
            }

            return false;
        }

        private static bool IsGroundOrWaterName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("FloorCollider", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Acid_River", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsActorOrFxName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.StartsWith("Mob_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Monster_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Pet_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("FX_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("WorldLoot", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Hero", StringComparison.OrdinalIgnoreCase)
                || (n.StartsWith("Valerius", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("ValeriusPeak", StringComparison.OrdinalIgnoreCase))
                || n.StartsWith("Aurelia", StringComparison.OrdinalIgnoreCase);
        }
    }
}
