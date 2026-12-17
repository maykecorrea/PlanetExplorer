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
        /// Verifica se há linha de visão livre entre dois pontos de combate (na altura do tronco ~0,95 m),
        /// retornando false se qualquer parede, raiz, tronco, pilar, rocha ou edificação sólida bloquear o segmento.
        /// Ignora triggers, terrenos/pisos planos caminháveis e os próprios atores/monstros.
        /// </summary>
        public static bool HasCombatLineOfSight(
            Vector3 fromFeetOrPos,
            Vector3 toFeetOrPos,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float rayHeight = 0.95f)
        {
            Vector3 a = fromFeetOrPos + Vector3.up * rayHeight;
            Vector3 b = toFeetOrPos + Vector3.up * rayHeight;
            return !SegmentHitsWorldObstacle(a, b, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.30f);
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

        /// <summary>
        /// Verifica se um passo horizontal de corpo (caminhada, knockback ou dash) está livre de colisores sólidos de parede/raiz.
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
            Vector3 a = fromFeet + Vector3.up * probeHeight;
            Vector3 b = a + dir * (dist + bodyRadius);
            return !SegmentHitsWorldObstacle(a, b, out _, ignoreRoot, null, endpointTrim: 0.02f);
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

            if (IsActorOrNonObstacleTransform(tr)) return false;
            return true;
        }

        private static bool IsActorOrNonObstacleTransform(Transform tr)
        {
            if (tr == null) return true;
            if (tr.GetComponentInParent<HeroAnimationController>() != null) return true;
            if (tr.GetComponentInParent<CharacterController>() != null) return true;

            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                string n = cur.name;
                if (string.IsNullOrEmpty(n)) continue;
                if (n.StartsWith("Mob_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Monster_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Pet_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("FX_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("WorldLoot", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Hero", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Valerius", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Aurelia", StringComparison.OrdinalIgnoreCase)
                    || n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("FloorCollider", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Acid_River", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
