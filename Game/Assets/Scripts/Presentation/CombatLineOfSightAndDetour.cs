using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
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
        private static readonly RaycastHit[] RayHits = new RaycastHit[96];
        private static readonly float[] DetourAnglesDeg = { 0f, 28f, -28f, 56f, -56f, 84f, -84f, 112f, -112f, 140f, -140f };
        private static readonly float[] SmartDetourAnglesDeg = { 0f, 28f, -28f, 56f, -56f, 84f, -84f, 112f, -112f, 140f, -140f, 180f };
        private static readonly float[] EscapeDetourAnglesDeg = { 0f, 35f, -35f, 70f, -70f };
        private static readonly List<DetourRayProbe> SmartDetourProbeScratch = new List<DetourRayProbe>(12);
        private static readonly Transform[] Ignore3Buffer = new Transform[3];
        private const float MaxForgivenArenaRimHeightMeters = 1.45f;
        private const float SecondaryTorsoRayHeightMeters = 1.55f;

        /// <summary>
        /// Verifica se há linha de visão livre entre dois pontos de combate (peito ~0,95 m + ombro ~1,45 m +
        /// varredura esférica fina contra pilares e quinas), retornando false se qualquer parede, raiz, tronco,
        /// pilar, rocha ou edificação sólida bloquear o segmento.
        /// Ignora triggers, terrenos/pisos planos caminháveis, degraus baixos do altar (JudgmentAltar_Tier &lt;= 1,45 m)
        /// e os próprios atores/monstros.
        /// </summary>
        public static bool HasCombatLineOfSight(
            Vector3 fromFeetOrPos,
            Vector3 toFeetOrPos,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float rayHeight = 0.95f)
        {
            float minGroundY = Mathf.Min(fromFeetOrPos.y, toFeetOrPos.y);
            float maxForgivenRimTopY = minGroundY + MaxForgivenArenaRimHeightMeters;

            Vector3 aLow = fromFeetOrPos + Vector3.up * rayHeight;
            Vector3 bLow = toFeetOrPos + Vector3.up * rayHeight;
            if (SegmentHitsWorldObstacle(
                    aLow,
                    bLow,
                    out RaycastHit blockingHit,
                    ignoreRootA,
                    ignoreRootB,
                    endpointTrim: 0.10f,
                    minRequiredTopY: float.NegativeInfinity,
                    layerMask: Physics.DefaultRaycastLayers,
                    maxForgivenArenaRimTopY: maxForgivenRimTopY))
            {
                return PassesTorsoFallbackOverAltarRim(
                    blockingHit, fromFeetOrPos, toFeetOrPos, ignoreRootA, ignoreRootB, rayHeight);
            }

            // Segundo raio na altura do ombro/cabeça (~1,45 m) evita atravessar paredes/arcos com fresta inferior
            Vector3 aHigh = fromFeetOrPos + Vector3.up * (rayHeight + 0.50f);
            Vector3 bHigh = toFeetOrPos + Vector3.up * (rayHeight + 0.50f);
            if (SegmentHitsWorldObstacle(
                    aHigh,
                    bHigh,
                    out blockingHit,
                    ignoreRootA,
                    ignoreRootB,
                    endpointTrim: 0.10f,
                    minRequiredTopY: float.NegativeInfinity,
                    layerMask: Physics.DefaultRaycastLayers,
                    maxForgivenArenaRimTopY: maxForgivenRimTopY))
            {
                return PassesTorsoFallbackOverAltarRim(
                    blockingHit, fromFeetOrPos, toFeetOrPos, ignoreRootA, ignoreRootB, rayHeight);
            }

            // SphereCast estreito (raio 0,12 m) pega frestas finas entre blocos/pilares de parede
            if (SegmentSphereHitsWorldObstacle(
                    aLow,
                    bLow,
                    0.12f,
                    out blockingHit,
                    ignoreRootA,
                    ignoreRootB,
                    endpointTrim: 0.12f,
                    maxForgivenArenaRimTopY: maxForgivenRimTopY))
            {
                return PassesTorsoFallbackOverAltarRim(
                    blockingHit, fromFeetOrPos, toFeetOrPos, ignoreRootA, ignoreRootB, rayHeight);
            }

            return true;
        }

        private static bool PassesTorsoFallbackOverAltarRim(
            RaycastHit blockingHit,
            Vector3 fromFeetOrPos,
            Vector3 toFeetOrPos,
            Transform ignoreRootA,
            Transform ignoreRootB,
            float rayHeight)
        {
            // Degrau/borda baixa do altar (<= 1,45 m): revalida na altura do torso (1,55 m) para
            // alvos altos/elevados sem permitir atravessar paredes, pilares ou cobertura comum.
            if (!IsLowArenaRimBevelCandidate(blockingHit, fromFeetOrPos, toFeetOrPos))
                return false;

            float fallbackRimTopY = Mathf.Max(fromFeetOrPos.y, toFeetOrPos.y) + MaxForgivenArenaRimHeightMeters;
            if (SegmentHitsWorldObstacle(
                    fromFeetOrPos + Vector3.up * rayHeight,
                    toFeetOrPos + Vector3.up * rayHeight,
                    out _,
                    ignoreRootA,
                    ignoreRootB,
                    endpointTrim: 0.10f,
                    minRequiredTopY: float.NegativeInfinity,
                    layerMask: Physics.DefaultRaycastLayers,
                    maxForgivenArenaRimTopY: fallbackRimTopY))
                return false;

            float torsoHeight = Mathf.Max(rayHeight + 0.60f, SecondaryTorsoRayHeightMeters);
            Vector3 aTorso = fromFeetOrPos + Vector3.up * torsoHeight;
            Vector3 bTorso = toFeetOrPos + Vector3.up * torsoHeight;
            if (SegmentHitsWorldObstacle(
                    aTorso,
                    bTorso,
                    out _,
                    ignoreRootA,
                    ignoreRootB,
                    endpointTrim: 0.10f,
                    minRequiredTopY: float.NegativeInfinity,
                    layerMask: Physics.DefaultRaycastLayers,
                    maxForgivenArenaRimTopY: fallbackRimTopY))
                return false;

            return !SegmentSphereHitsWorldObstacle(
                aTorso,
                bTorso,
                0.12f,
                out RaycastHit _,
                ignoreRootA,
                ignoreRootB,
                endpointTrim: 0.12f,
                maxForgivenArenaRimTopY: fallbackRimTopY);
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

        public static float ComputeFullBodySphereCenterY(float sphereRadius)
            => Mathf.Max(0.90f, sphereRadius + 0.35f);

        public static bool ShouldIgnoreInitialSideGraze(float hitDistance)
            => hitDistance <= 0.0001f;

        /// <summary>
        /// Linha de visão de combate consciente do corpo inteiro do monstro (Zero-GC):
        /// - Valida <paramref name="gridLineClear"/> quando informado;
        /// - Testa raios finos na cintura (0,72 m, ignorando degraus com bounds.max.y &lt;= minGroundY + 0,65 m),
        ///   peito (0,95 m) e parte superior proporcional à altura do monstro (Clamp(monsterHeight * 0,72, 1,35..1,85 m));
        /// - Executa SphereCast na altura <see cref="ComputeFullBodySphereCenterY"/> com largura proporcional ao corpo
        ///   (Clamp(bodyRadius * 0,65, 0,14..0,72 m), reduzido em distâncias curtas), ignorando roçadas laterais iniciais.
        /// </summary>
        public static bool HasFullBodyCombatLineOfSight(
            Vector3 fromFeet,
            Vector3 toFeet,
            float bodyRadius,
            float monsterHeight,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            Func<Vector3, Vector3, bool> gridLineClear = null)
        {
            if (!IsFinite(fromFeet) || !IsFinite(toFeet))
                return false;
            if (gridLineClear != null && !gridLineClear(fromFeet, toFeet))
                return false;

            float minGroundY = Mathf.Min(fromFeet.y, toFeet.y);
            int mask = CharacterCollisionSweep.ObstacleLayerMask;

            // 1. Raio baixo/cintura (0,72 m, logo acima do degrau caminhável de 0,62 m)
            Vector3 aWaist = fromFeet + Vector3.up * 0.72f;
            Vector3 bWaist = toFeet + Vector3.up * 0.72f;
            if (SegmentHitsWorldObstacle(aWaist, bWaist, out _, ignoreRootA, ignoreRootB, 0.10f, minGroundY + 0.65f, mask))
                return false;

            // 2. Raio no peito (0,95 m)
            Vector3 aChest = fromFeet + Vector3.up * 0.95f;
            Vector3 bChest = toFeet + Vector3.up * 0.95f;
            if (SegmentHitsWorldObstacle(aChest, bChest, out _, ignoreRootA, ignoreRootB, 0.10f, float.NegativeInfinity, mask))
                return false;

            // 3. Raio superior proporcional à altura do monstro (1,35..1,85 m)
            float upperHeight = Mathf.Clamp(monsterHeight * 0.72f, 1.35f, 1.85f);
            Vector3 aUpper = fromFeet + Vector3.up * upperHeight;
            Vector3 bUpper = toFeet + Vector3.up * upperHeight;
            if (SegmentHitsWorldObstacle(aUpper, bUpper, out _, ignoreRootA, ignoreRootB, 0.10f, float.NegativeInfinity, mask))
                return false;

            // 4. Varredura esférica larga com raio proporcional ao corpo e base >= 0,35 m acima do piso
            Vector3 sphereDelta = toFeet - fromFeet;
            float totalDist = sphereDelta.magnitude;
            float sphereRadius = Mathf.Clamp(bodyRadius * 0.65f, 0.14f, 0.72f);
            if (totalDist < 2f * sphereRadius + 0.2f)
                sphereRadius = Mathf.Max(0.05f, (totalDist - 0.2f) * 0.5f);

            float sphereCenterY = ComputeFullBodySphereCenterY(sphereRadius);
            Vector3 aSphere = fromFeet + Vector3.up * sphereCenterY;

            float startTrim = 0.10f;
            float farTrim = Mathf.Max(0.10f, sphereRadius + 0.05f);
            float castDist = totalDist - startTrim - farTrim;
            if (totalDist > 0.30f && sphereRadius >= 0.05f && castDist > 0.05f)
            {
                Vector3 dir = sphereDelta / totalDist;
                Vector3 castStart = aSphere + dir * startTrim;
                int count = Physics.SphereCastNonAlloc(
                    castStart,
                    sphereRadius,
                    dir,
                    RayHits,
                    castDist,
                    mask,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < count; i++)
                {
                    var hit = RayHits[i];
                    if (!IsBlockingWorldObstacle(hit, ignoreRootA, ignoreRootB)) continue;
                    // Os 3 raios centrais já passaram limpos; sobreposição inicial da esfera larga é apenas roçada lateral.
                    if (ShouldIgnoreInitialSideGraze(hit.distance)) continue;
                    float hitFrac = Mathf.Clamp01((startTrim + hit.distance) / totalDist);
                    float localGroundY = Mathf.Lerp(fromFeet.y, toFeet.y, hitFrac);
                    if (hit.collider.bounds.max.y <= localGroundY + 0.65f) continue;
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Linha de visão direta de ataque (Zero-GC): valida <paramref name="gridLineClear"/>,
        /// os 3 raios centrais (cintura 0,72 m, peito 0,95 m e superior proporcional à altura)
        /// e uma varredura esférica estreita (0,14 m a 0,95 m), bloqueando paredes/pilares/rochas sólidos
        /// diretamente no caminho sem falsos positivos de roçada lateral em bosses largos.
        /// </summary>
        public static bool HasDirectAttackLineOfSight(
            Vector3 fromFeet,
            Vector3 toFeet,
            float monsterHeight,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            Func<Vector3, Vector3, bool> gridLineClear = null)
        {
            if (!IsFinite(fromFeet) || !IsFinite(toFeet))
                return false;
            if (gridLineClear != null && !gridLineClear(fromFeet, toFeet))
                return false;

            float minGroundY = Mathf.Min(fromFeet.y, toFeet.y);
            int mask = CharacterCollisionSweep.ObstacleLayerMask;

            // 1. Raio baixo/cintura (0,72 m, logo acima do degrau caminhável de 0,62 m)
            Vector3 aWaist = fromFeet + Vector3.up * 0.72f;
            Vector3 bWaist = toFeet + Vector3.up * 0.72f;
            if (SegmentHitsWorldObstacle(aWaist, bWaist, out _, ignoreRootA, ignoreRootB, 0.10f, minGroundY + 0.65f, mask))
                return false;

            // 2. Raio no peito (0,95 m)
            Vector3 aChest = fromFeet + Vector3.up * 0.95f;
            Vector3 bChest = toFeet + Vector3.up * 0.95f;
            if (SegmentHitsWorldObstacle(aChest, bChest, out _, ignoreRootA, ignoreRootB, 0.10f, float.NegativeInfinity, mask))
                return false;

            // 3. Raio superior proporcional à altura do monstro (1,35..1,85 m)
            float upperHeight = Mathf.Clamp(monsterHeight * 0.72f, 1.35f, 1.85f);
            Vector3 aUpper = fromFeet + Vector3.up * upperHeight;
            Vector3 bUpper = toFeet + Vector3.up * upperHeight;
            if (SegmentHitsWorldObstacle(aUpper, bUpper, out _, ignoreRootA, ignoreRootB, 0.10f, float.NegativeInfinity, mask))
                return false;

            // 4. Varredura esférica estreita (0,14 m) no peito (0,95 m)
            Vector3 sphereDelta = toFeet - fromFeet;
            float totalDist = sphereDelta.magnitude;
            float sphereRadius = 0.14f;
            if (totalDist < 2f * sphereRadius + 0.2f)
                sphereRadius = Mathf.Max(0.05f, (totalDist - 0.2f) * 0.5f);

            Vector3 aSphere = fromFeet + Vector3.up * 0.95f;
            float startTrim = 0.10f;
            float farTrim = Mathf.Max(0.10f, sphereRadius + 0.05f);
            float castDist = totalDist - startTrim - farTrim;
            if (totalDist > 0.30f && sphereRadius >= 0.05f && castDist > 0.05f)
            {
                Vector3 dir = sphereDelta / totalDist;
                Vector3 castStart = aSphere + dir * startTrim;
                int count = Physics.SphereCastNonAlloc(
                    castStart,
                    sphereRadius,
                    dir,
                    RayHits,
                    castDist,
                    mask,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < count; i++)
                {
                    var hit = RayHits[i];
                    if (!IsBlockingWorldObstacle(hit, ignoreRootA, ignoreRootB)) continue;
                    if (ShouldIgnoreInitialSideGraze(hit.distance)) continue;
                    float hitFrac = Mathf.Clamp01((startTrim + hit.distance) / totalDist);
                    float localGroundY = Mathf.Lerp(fromFeet.y, toFeet.y, hitFrac);
                    if (hit.collider.bounds.max.y <= localGroundY + 0.65f) continue;
                    return false;
                }
            }

            return true;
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
            return SegmentHitsWorldObstacle(
                startWorld,
                endWorld,
                out hitPoint,
                ignoreRootA,
                ignoreRootB,
                endpointTrim,
                float.NegativeInfinity,
                Physics.DefaultRaycastLayers);
        }

        private static bool SegmentHitsWorldObstacle(
            Vector3 startWorld,
            Vector3 endWorld,
            out Vector3 hitPoint,
            Transform ignoreRootA,
            Transform ignoreRootB,
            float endpointTrim,
            float minRequiredTopY,
            int layerMask)
        {
            bool blocked = SegmentHitsWorldObstacle(
                startWorld,
                endWorld,
                out RaycastHit closestHit,
                ignoreRootA,
                ignoreRootB,
                endpointTrim,
                minRequiredTopY,
                layerMask,
                float.NegativeInfinity);
            hitPoint = blocked ? closestHit.point : endWorld;
            return blocked;
        }

        private static bool SegmentHitsWorldObstacle(
            Vector3 startWorld,
            Vector3 endWorld,
            out RaycastHit closestHit,
            Transform ignoreRootA,
            Transform ignoreRootB,
            float endpointTrim,
            float minRequiredTopY,
            int layerMask,
            float maxForgivenArenaRimTopY)
        {
            closestHit = default;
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
                layerMask,
                QueryTriggerInteraction.Ignore);

            float closest = float.MaxValue;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var hit = RayHits[i];
                if (!IsBlockingWorldObstacle(hit, ignoreRootA, ignoreRootB))
                    continue;
                if (minRequiredTopY > float.NegativeInfinity && hit.collider.bounds.max.y <= minRequiredTopY)
                    continue;
                if (maxForgivenArenaRimTopY > float.NegativeInfinity && IsLowForgivenArenaRim(hit, maxForgivenArenaRimTopY))
                    continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    closestHit = hit;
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
            float endpointTrim,
            float maxForgivenArenaRimTopY = float.NegativeInfinity)
        {
            bool blocked = SegmentSphereHitsWorldObstacle(
                startWorld,
                endWorld,
                radius,
                out RaycastHit closestHit,
                ignoreRootA,
                ignoreRootB,
                endpointTrim,
                maxForgivenArenaRimTopY);
            hitPoint = blocked
                ? (closestHit.distance <= 0.0001f ? startWorld : closestHit.point)
                : endWorld;
            return blocked;
        }

        private static bool SegmentSphereHitsWorldObstacle(
            Vector3 startWorld,
            Vector3 endWorld,
            float radius,
            out RaycastHit closestHit,
            Transform ignoreRootA,
            Transform ignoreRootB,
            float endpointTrim,
            float maxForgivenArenaRimTopY = float.NegativeInfinity)
        {
            closestHit = default;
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
                if (!IsBlockingWorldObstacle(hit, ignoreRootA, ignoreRootB))
                    continue;
                if (maxForgivenArenaRimTopY > float.NegativeInfinity && IsLowForgivenArenaRim(hit, maxForgivenArenaRimTopY))
                    continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    closestHit = hit;
                    blocked = true;
                }
            }
            return blocked;
        }

        /// <summary>
        /// Verifica se um passo horizontal de corpo (caminhada, knockback ou dash) está livre de colisores sólidos de parede/raiz.
        /// Testa em duas alturas (baixa ~0,62-0,65 m e média ~0,95 m) com raios central e laterais (±0,75 * bodyRadius)
        /// para ignorar degraus abaixo de 0,60 m sem deixar ombros ou flancos atravessarem pilares, quinas ou paredes.
        /// </summary>
        public static bool HasClearBodyStep(
            Vector3 fromFeet,
            Vector3 toFeet,
            Transform ignoreRoot = null,
            float bodyRadius = 0.35f,
            float probeHeight = 0.85f)
        {
            return HasClearBodyStepCore(fromFeet, toFeet, ignoreRoot, null, bodyRadius, probeHeight);
        }

        private static bool HasClearBodyStepCore(
            Vector3 fromFeet,
            Vector3 toFeet,
            Transform ignoreRootA,
            Transform ignoreRootB,
            float bodyRadius,
            float probeHeight)
        {
            if (!IsFinite(fromFeet) || !IsFinite(toFeet) || !IsFinite(bodyRadius) || !IsFinite(probeHeight))
                return false;

            Vector3 delta = toFeet - fromFeet;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.01f) return true;

            Vector3 dir = delta / dist;
            float safeRadius = Mathf.Max(0f, bodyRadius);
            float stepLen = dist + safeRadius;
            float sideOffset = safeRadius * 0.75f;
            float sideStepLen = dist + safeRadius * 0.66f;
            Vector3 right = new Vector3(-dir.z, 0f, dir.x);

            float lowHeight = Mathf.Max(0.62f, Mathf.Min(0.65f, probeHeight));
            if (!IsBodyWidthClearAtHeight(fromFeet, dir, right, lowHeight, stepLen, sideOffset, sideStepLen, safeRadius, ignoreRootA, ignoreRootB))
                return false;

            float midHeight = Mathf.Max(0.95f, probeHeight);
            if (Mathf.Abs(midHeight - lowHeight) > 0.05f)
            {
                if (!IsBodyWidthClearAtHeight(fromFeet, dir, right, midHeight, stepLen, sideOffset, sideStepLen, safeRadius, ignoreRootA, ignoreRootB))
                    return false;
            }

            return true;
        }

        private static bool IsBodyWidthClearAtHeight(
            Vector3 fromFeet,
            Vector3 dir,
            Vector3 right,
            float height,
            float centerStepLen,
            float sideOffset,
            float sideStepLen,
            float safeRadius,
            Transform ignoreRootA,
            Transform ignoreRootB)
        {
            Vector3 aCenter = fromFeet + Vector3.up * height;
            Vector3 bCenter = aCenter + dir * centerStepLen;
            if (SegmentHitsWorldObstacle(aCenter, bCenter, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.02f))
                return false;

            if (safeRadius >= 0.08f && sideOffset > 0.02f)
            {
                Vector3 aLeft = aCenter - right * sideOffset;
                Vector3 bLeft = aLeft + dir * sideStepLen;
                if (SegmentHitsWorldObstacle(aLeft, bLeft, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.02f))
                    return false;

                Vector3 aRight = aCenter + right * sideOffset;
                Vector3 bRight = aRight + dir * sideStepLen;
                if (SegmentHitsWorldObstacle(aRight, bRight, out _, ignoreRootA, ignoreRootB, endpointTrim: 0.02f))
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
            if (!IsFinite(originFeet) || !IsFinite(targetPos) || !IsFinite(lookaheadMeters))
                return Vector3.zero;

            Vector3 flat = targetPos - originFeet;
            flat.y = 0f;
            float dist = flat.magnitude;
            if (dist < 0.01f) return Vector3.zero;
            Vector3 baseDir = flat / dist;
            if (preferredSide == 0) preferredSide = 1;
            else preferredSide = preferredSide >= 0 ? 1 : -1;

            float probeDist = Mathf.Min(Mathf.Max(1.0f, lookaheadMeters), Mathf.Max(0.8f, dist));
            for (int i = 0; i < DetourAnglesDeg.Length; i++)
            {
                float rawAng = DetourAnglesDeg[i];
                float ang = rawAng * preferredSide;
                Vector3 candDir = i == 0 ? baseDir : RotateXZ(baseDir, ang);
                Vector3 probeEnd = originFeet + candDir * probeDist;

                if (isPointBlocked != null && isPointBlocked(probeEnd))
                    continue;
                if (!HasClearBodyStepCore(originFeet, probeEnd, ignoreRootA, ignoreRootB, bodyRadius: 0.32f, probeHeight: 0.85f))
                    continue;

                if (i > 0)
                    preferredSide = ang >= 0f ? 1 : -1;
                return candDir.normalized;
            }

            // Fallback: valida deslize tangencial (lado preferido e depois oposto) em vez de empurrar contra a parede
            float fallbackDist = Mathf.Min(probeDist, 0.85f);
            for (int s = 0; s < 2; s++)
            {
                int side = s == 0 ? preferredSide : -preferredSide;
                Vector3 tangent = Vector3.Cross(Vector3.up, baseDir) * side;
                if (tangent.sqrMagnitude <= 0.001f) continue;
                Vector3 tangDir = tangent.normalized;
                Vector3 tangEnd = originFeet + tangDir * fallbackDist;
                if (isPointBlocked != null && isPointBlocked(tangEnd))
                    continue;
                if (!HasClearBodyStepCore(originFeet, tangEnd, ignoreRootA, ignoreRootB, bodyRadius: 0.32f, probeHeight: 0.85f))
                    continue;
                preferredSide = side;
                return tangDir;
            }

            return Vector3.zero;
        }

        /// <summary>
        /// Verifica se o deslocamento horizontal de <paramref name="fromFeet"/> até <paramref name="toFeet"/> está livre
        /// de obstáculos sólidos para uma cápsula de raio <paramref name="bodyRadius"/> e altura <paramref name="bodyHeight"/>
        /// no piso <paramref name="groundY"/>, usando <see cref="CharacterCollisionSweep.IsMoveBlockedBySolid"/>
        /// (com subdivisão automática contra tunneling em passos maiores que <c>6 * max(0.25, radius * 0.6)</c>).
        /// </summary>
        public static bool HasClearBodyStepForRadius(
            Vector3 fromFeet,
            Vector3 toFeet,
            float groundY,
            float bodyRadius,
            float bodyHeight,
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters,
            params Transform[] ignore)
        {
            if (!IsFinite(fromFeet) || !IsFinite(toFeet) || float.IsNaN(groundY) || float.IsInfinity(groundY))
                return false;

            float r = Mathf.Max(0.05f, bodyRadius);
            float maxProbeStep = Mathf.Max(0.25f, r * 0.6f);
            float dx = toFeet.x - fromFeet.x;
            float dz = toFeet.z - fromFeet.z;
            float distXZ = Mathf.Sqrt(dx * dx + dz * dz);
            float maxSingleChunk = maxProbeStep * 6f;

            if (distXZ <= maxSingleChunk)
            {
                return !CharacterCollisionSweep.IsMoveBlockedBySolid(
                    fromFeet, toFeet, groundY, r, bodyHeight, maxStepUp, ignore);
            }

            int chunks = Mathf.CeilToInt(distXZ / (maxProbeStep * 5f));
            Vector3 prev = fromFeet;
            for (int c = 1; c <= chunks; c++)
            {
                float t = (float)c / chunks;
                Vector3 next = c == chunks
                    ? toFeet
                    : new Vector3(fromFeet.x + dx * t, Mathf.Lerp(fromFeet.y, toFeet.y, t), fromFeet.z + dz * t);
                if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                        prev, next, groundY, r, bodyHeight, maxStepUp, ignore))
                    return false;
                prev = next;
            }
            return true;
        }

        /// <summary>
        /// Sobrecarga Zero-GC de varredura de corpo sem necessidade de array <c>params</c>,
        /// assumindo <c>groundY = Mathf.Max(fromFeet.y, toFeet.y)</c>.
        /// </summary>
        public static bool HasClearBodySweep(
            Vector3 fromFeet,
            Vector3 toFeet,
            float bodyRadius,
            float bodyHeight,
            Transform ignoreA = null,
            Transform ignoreB = null,
            Transform ignoreC = null)
        {
            if (!IsFinite(fromFeet) || !IsFinite(toFeet))
                return false;

            float groundY = Mathf.Max(fromFeet.y, toFeet.y);
            Ignore3Buffer[0] = ignoreA;
            Ignore3Buffer[1] = ignoreB;
            Ignore3Buffer[2] = ignoreC;
            try
            {
                return HasClearBodyStepForRadius(
                    fromFeet, toFeet, groundY, bodyRadius, bodyHeight,
                    CharacterCollisionSweep.DefaultMaxStepUpMeters, Ignore3Buffer);
            }
            finally
            {
                Ignore3Buffer[0] = null;
                Ignore3Buffer[1] = null;
                Ignore3Buffer[2] = null;
            }
        }

        /// <summary>
        /// Escolhe uma direção horizontal livre (XZ normalizado) considerando o raio e a altura reais do monstro,
        /// sondando o leque de ângulos [0, +-28, +-56, +-84, +-112, +-140, 180] contra
        /// <paramref name="isPointBlockedOnGrid"/> e <see cref="CharacterCollisionSweep"/>, e pontuando via
        /// <see cref="MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection"/> (Zero-GC).
        /// </summary>
        public static Vector3 ChooseSmartBodyDetourDirection(
            Vector3 originFeet,
            float originGroundY,
            Vector3 targetPos,
            float bodyRadius,
            float bodyHeight,
            float lookaheadMeters,
            ref int preferredSide,
            Func<Vector3, bool> isPointBlockedOnGrid = null,
            params Transform[] ignore)
        {
            if (!IsFinite(originFeet) || !IsFinite(targetPos) || float.IsNaN(originGroundY) || float.IsInfinity(originGroundY))
                return Vector3.zero;

            Vector3 flat = targetPos - originFeet;
            flat.y = 0f;
            float dist = flat.magnitude;
            if (dist < 0.01f) return Vector3.zero;
            Vector3 baseDir = flat / dist;

            if (preferredSide == 0) preferredSide = 1;
            else preferredSide = preferredSide >= 0 ? 1 : -1;

            float r = Mathf.Max(0.05f, bodyRadius);
            float h = Mathf.Max(r * 2f + 0.05f, bodyHeight);
            float sideLookahead = Mathf.Clamp(lookaheadMeters, 0.85f, Mathf.Max(0.95f, Mathf.Min(3.5f, dist + r)));
            float straightLookahead = Mathf.Min(sideLookahead, Mathf.Max(0.35f, dist));

            const float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            const float skin = CharacterCollisionSweep.DefaultSkinMeters;

            bool originOverlapping = CharacterCollisionSweep.IsBlockedAt(
                originFeet, originGroundY, r, h, maxStepUp, ignore);
            Vector3 escapeDir = Vector3.zero;
            bool hasEscapeDir = originOverlapping && CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                originFeet, originGroundY, out escapeDir, r, h, maxStepUp, ignore);

            SmartDetourProbeScratch.Clear();
            try
            {
                for (int i = 0; i < SmartDetourAnglesDeg.Length; i++)
                {
                    float rawAng = SmartDetourAnglesDeg[i];
                    float ang = rawAng * preferredSide;
                    Vector3 candDir = ang == 0f ? baseDir : RotateXZ(baseDir, ang);

                    float rayDist = ang == 0f ? straightLookahead : sideLookahead;
                    Vector3 probeEnd = originFeet + candDir * rayDist;

                    float gridFrac = 1.0f;
                    if (isPointBlockedOnGrid != null)
                    {
                        if (isPointBlockedOnGrid(originFeet + candDir * (rayDist * 0.35f)))
                            gridFrac = 0f;
                        else if (isPointBlockedOnGrid(originFeet + candDir * (rayDist * 0.70f)))
                            gridFrac = 0.35f;
                        else if (isPointBlockedOnGrid(probeEnd))
                            gridFrac = 0.70f;
                    }

                    float physFrac = 0f;
                    float stepBonus = 0f;
                    if (!originOverlapping)
                    {
                        if (CharacterCollisionSweep.TrySweep(
                                originFeet, probeEnd, originGroundY, out Vector3 stoppedAt,
                                r, h, maxStepUp, skin, ignore))
                        {
                            physFrac = HasClearBodyStepForRadius(
                                originFeet, probeEnd, originGroundY, r, h, maxStepUp, ignore)
                                ? 1.0f
                                : 0.50f;
                        }
                        else
                        {
                            float sdx = stoppedAt.x - originFeet.x;
                            float sdz = stoppedAt.z - originFeet.z;
                            float cleared = Mathf.Sqrt(sdx * sdx + sdz * sdz);
                            physFrac = rayDist > 1e-4f ? Mathf.Clamp01(cleared / rayDist) : 0f;
                        }

                        if (physFrac >= 0.99f && gridFrac >= 0.99f && ang != 0f)
                        {
                            if (!CharacterCollisionSweep.IsBlockedAt(
                                    probeEnd, originGroundY, r * 1.25f, h, maxStepUp, ignore))
                            {
                                stepBonus = 1.0f;
                            }
                        }
                    }
                    else
                    {
                        float escapeStep = Mathf.Clamp(r * 0.65f, 0.28f, Mathf.Min(0.85f, rayDist));
                        Vector3 shortEnd = originFeet + candDir * escapeStep;
                        if (!CharacterCollisionSweep.IsMoveBlockedBySolid(
                                originFeet, shortEnd, originGroundY, r, h, maxStepUp, ignore))
                        {
                            bool fullFree = HasClearBodyStepForRadius(
                                originFeet, probeEnd, originGroundY, r, h, maxStepUp, ignore);
                            physFrac = fullFree ? 1.0f : 0.65f;
                        }

                        if (hasEscapeDir)
                        {
                            float align = Vector3.Dot(candDir, escapeDir);
                            if (align > 0f) stepBonus = align;
                        }
                    }

                    float clearFrac = Mathf.Min(physFrac, gridFrac);
                    SmartDetourProbeScratch.Add(new DetourRayProbe(ang, candDir.x, candDir.z, clearFrac, stepBonus));
                }

                MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                    baseDir.x, baseDir.z, preferredSide, SmartDetourProbeScratch,
                    out float bestDirX, out float bestDirZ, out int newPreferredSide, out bool foundClear);

                if (newPreferredSide != 0)
                    preferredSide = newPreferredSide >= 0 ? 1 : -1;

                if (foundClear)
                {
                    Vector3 chosen = new Vector3(bestDirX, 0f, bestDirZ);
                    if (chosen.sqrMagnitude > 1e-6f)
                        return chosen.normalized;
                }

                if (hasEscapeDir && escapeDir.sqrMagnitude > 1e-6f)
                    return escapeDir.normalized;

                Vector3 fallbackChosen = new Vector3(bestDirX, 0f, bestDirZ);
                if (fallbackChosen.sqrMagnitude > 1e-6f)
                {
                    float bestClear = 0f;
                    for (int i = 0; i < SmartDetourProbeScratch.Count; i++)
                    {
                        DetourRayProbe p = SmartDetourProbeScratch[i];
                        float dot = p.DirX * fallbackChosen.x + p.DirZ * fallbackChosen.z;
                        if (dot > 0.99f && p.ClearFraction01 > bestClear)
                            bestClear = p.ClearFraction01;
                    }
                    if (bestClear > 0.10f)
                        return fallbackChosen.normalized;
                }
            }
            finally
            {
                SmartDetourProbeScratch.Clear();
            }

            if (hasEscapeDir && escapeDir.sqrMagnitude > 1e-6f)
                return escapeDir.normalized;

            float tangDist = Mathf.Min(sideLookahead, 0.85f);
            for (int s = 0; s < 2; s++)
            {
                int side = s == 0 ? preferredSide : -preferredSide;
                Vector3 tangent = Vector3.Cross(Vector3.up, baseDir) * side;
                if (tangent.sqrMagnitude <= 0.001f) continue;
                Vector3 tangDir = tangent.normalized;
                Vector3 tangEnd = originFeet + tangDir * tangDist;
                if (isPointBlockedOnGrid != null && isPointBlockedOnGrid(tangEnd))
                    continue;
                if (!HasClearBodyStepForRadius(originFeet, tangEnd, originGroundY, r, h, maxStepUp, ignore))
                    continue;
                preferredSide = side;
                return tangDir;
            }
            return Vector3.zero;
        }

        /// <summary>
        /// Motor reutilizável (Zero-GC) de desvio físico e de piso para diretores e controladores de combate:
        /// escapa de sobreposições existentes, testa leque angular [0, ±28, ±56, ±84, ±112, ±140, 180]
        /// ordenado por <paramref name="preferredDetourSide"/> (com histerese para evitar oscilação),
        /// e faz nova tentativa com meio passo antes de desistir.
        /// </summary>
        public static bool TryComputeObstacleAvoidanceStep(
            Vector3 fromFeet,
            Vector3 desiredDirXZ,
            float stepDist,
            float bodyRadius,
            float bodyHeight,
            float maxStepUp,
            ref int preferredDetourSide,
            Func<float, float, bool> isWalkableXZ,
            Func<float, float, float> sampleFloorY,
            out Vector3 outFeet,
            out Vector3 outDirXZ,
            params Transform[] ignore)
        {
            outFeet = fromFeet;
            outDirXZ = Vector3.zero;

            if (!IsFinite(fromFeet) || !IsFinite(desiredDirXZ)
                || !IsFinite(stepDist) || stepDist <= 0.0001f
                || !IsFinite(bodyRadius) || !IsFinite(bodyHeight) || !IsFinite(maxStepUp))
                return false;

            Vector3 baseDir = new Vector3(desiredDirXZ.x, 0f, desiredDirXZ.z);
            float dirSq = baseDir.sqrMagnitude;
            if (dirSq <= 1e-6f)
                return false;
            baseDir /= Mathf.Sqrt(dirSq);

            float r = Mathf.Max(0.20f, bodyRadius);
            float h = Mathf.Max(0.9f, bodyHeight);
            float stepUp = Mathf.Max(0.25f, maxStepUp);
            int prefSide = preferredDetourSide >= 0 ? 1 : -1;

            bool originOverlapping = CharacterCollisionSweep.IsBlockedAt(
                fromFeet, fromFeet.y, r, h, stepUp, ignore);
            if (originOverlapping
                && CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                    fromFeet, fromFeet.y, out Vector3 escDir, r, h, stepUp, ignore)
                && IsFinite(escDir))
            {
                escDir.y = 0f;
                float escSq = escDir.sqrMagnitude;
                if (escSq > 1e-6f)
                {
                    escDir /= Mathf.Sqrt(escSq);
                    for (int pass = 0; pass < 2; pass++)
                    {
                        float d = pass == 0 ? stepDist : stepDist * 0.5f;
                        if (d <= 0.0001f) break;
                        for (int i = 0; i < EscapeDetourAnglesDeg.Length; i++)
                        {
                            float ang = EscapeDetourAnglesDeg[i] * prefSide;
                            Vector3 candDir = i == 0 ? escDir : RotateXZ(escDir, ang);
                            if (TryAvoidanceCandidate(
                                    fromFeet, candDir, d, r, h, stepUp,
                                    allowOverlapEscape: true, isWalkableXZ, sampleFloorY, ignore, out Vector3 candFeet))
                            {
                                outFeet = candFeet;
                                outDirXZ = candDir;
                                return true;
                            }
                        }
                    }
                }
            }

            for (int pass = 0; pass < 2; pass++)
            {
                float d = pass == 0 ? stepDist : stepDist * 0.5f;
                if (d <= 0.0001f) break;
                for (int i = 0; i < SmartDetourAnglesDeg.Length; i++)
                {
                    float rawAng = SmartDetourAnglesDeg[i];
                    float ang = rawAng * prefSide;
                    Vector3 candDir = rawAng == 0f ? baseDir : RotateXZ(baseDir, ang);
                    if (TryAvoidanceCandidate(
                            fromFeet, candDir, d, r, h, stepUp,
                            allowOverlapEscape: originOverlapping, isWalkableXZ, sampleFloorY, ignore, out Vector3 candFeet))
                    {
                        if (rawAng != 0f)
                            preferredDetourSide = ang > 0f ? 1 : -1;
                        outFeet = candFeet;
                        outDirXZ = candDir;
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryAvoidanceCandidate(
            Vector3 fromFeet,
            Vector3 dirXZ,
            float dist,
            float r,
            float h,
            float stepUp,
            bool allowOverlapEscape,
            Func<float, float, bool> isWalkableXZ,
            Func<float, float, float> sampleFloorY,
            Transform[] ignore,
            out Vector3 candFeet)
        {
            candFeet = fromFeet;
            float cx = fromFeet.x + dirXZ.x * dist;
            float cz = fromFeet.z + dirXZ.z * dist;
            if (!IsFinite(cx) || !IsFinite(cz))
                return false;

            if (isWalkableXZ != null && !isWalkableXZ(cx, cz))
                return false;

            float cy = sampleFloorY != null ? sampleFloorY(cx, cz) : fromFeet.y;
            if (!IsFinite(cy))
                return false;

            float dy = cy - fromFeet.y;
            if (dy > stepUp + 0.05f || dy < -(stepUp + 0.60f))
                return false;

            candFeet = new Vector3(cx, cy, cz);

            float sweepGroundY = allowOverlapEscape
                ? fromFeet.y
                : (Mathf.Abs(dy) <= 0.08f
                    ? cy
                    : (dy > 0f ? fromFeet.y : (fromFeet.y + cy) * 0.5f));

            if (!HasClearBodyStepForRadius(fromFeet, candFeet, sweepGroundY, r, h, stepUp, ignore))
                return false;

            if (allowOverlapEscape)
            {
                if (dy < -0.08f
                    && CharacterCollisionSweep.IsBlockedAt(candFeet, cy, r, h, stepUp, ignore)
                    && CharacterCollisionSweep.IsMoveBlockedBySolid(fromFeet, candFeet, cy, r, h, stepUp, ignore))
                    return false;
            }
            else if (CharacterCollisionSweep.IsBlockedAt(candFeet, cy, r, h, stepUp, ignore))
            {
                return false;
            }

            return true;
        }

        private static Vector3 RotateXZ(Vector3 dirXZ, float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector3 rotated = new Vector3(
                dirXZ.x * cos + dirXZ.z * sin,
                0f,
                -dirXZ.x * sin + dirXZ.z * cos);
            float magSq = rotated.sqrMagnitude;
            return magSq > 1e-8f ? rotated / Mathf.Sqrt(magSq) : dirXZ;
        }

        private static bool IsFinite(float v) =>
            !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFinite(Vector3 v) =>
            IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private static bool IsBlockingWorldObstacle(RaycastHit hit, Transform ignoreRootA, Transform ignoreRootB)
        {
            var col = hit.collider;
            if (col == null || col.isTrigger) return false;
            if (col is TerrainCollider) return false;
            if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) return false;

            Transform tr = col.transform;
            if (ignoreRootA != null && (tr == ignoreRootA || tr.IsChildOf(ignoreRootA))) return false;
            if (ignoreRootB != null && (tr == ignoreRootB || tr.IsChildOf(ignoreRootB))) return false;

            // Pisos planos, plataformas, pontes e rampas caminháveis (normal apontando para cima) nunca bloqueiam LoS horizontal,
            // exceto quando o collider é um obstáculo sólido de prop (ex.: altares/degraus drive_prop_16).
            if (hit.normal.y > 0.72f && !CharacterCollisionSweep.IsSolidPropObstacleForGrounding(col))
                return false;

            if (IsActorOrNonObstacleTransform(tr, col)) return false;
            return true;
        }

        private static bool IsActorOrNonObstacleTransform(Transform tr, Collider col)
        {
            if (tr == null) return true;
            if (tr.GetComponentInParent<HeroAnimationController>() != null) return true;
            if (tr.GetComponentInParent<CharacterController>() != null) return true;

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obstacleLayer > 0 && IsOnLayerWithinParentDepth(tr, obstacleLayer, maxParentLevels: 2))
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

        private static bool IsOnLayerWithinParentDepth(Transform tr, int layer, int maxParentLevels)
        {
            Transform cur = tr;
            for (int depth = 0; cur != null && depth <= maxParentLevels; depth++, cur = cur.parent)
            {
                if (cur.gameObject.layer == layer)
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

        private static bool IsLowArenaRimName(string name)
        {
            return !string.IsNullOrEmpty(name)
                && name.StartsWith("JudgmentAltar_Tier", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLowForgivenArenaRim(RaycastHit hit, float maxForgivenRimTopY)
        {
            Collider col = hit.collider;
            if (col == null || !IsLowArenaRimName(col.name)) return false;
            Bounds b = col.bounds;
            return b.size.y <= MaxForgivenArenaRimHeightMeters
                && b.max.y <= maxForgivenRimTopY;
        }

        private static bool IsLowArenaRimBevelCandidate(RaycastHit hit, Vector3 fromFeetOrPos, Vector3 toFeetOrPos)
        {
            Collider col = hit.collider;
            if (col == null || !IsLowArenaRimName(col.name)) return false;
            Bounds b = col.bounds;
            float maxGroundY = Mathf.Max(fromFeetOrPos.y, toFeetOrPos.y);
            return b.size.y <= MaxForgivenArenaRimHeightMeters
                && b.max.y <= maxGroundY + MaxForgivenArenaRimHeightMeters;
        }

        private static bool IsSolidProceduralStructureName(string n)
        {
            return n.StartsWith("PROC_labirinto_parede", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("PROC_bau", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("PROC_abismo_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("PROC_labirinto_ancora", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsActorOrFxName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            if (IsSolidProceduralStructureName(n)) return false;
            return n.StartsWith("Mob_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Monster_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("StrategicMiniBoss_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("PROC_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Serpent_Colossus", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("PH_GuardiaoDoCristal", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("PH_Soldado", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Soldado_Lanceiro_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Soldado_Mago_", StringComparison.OrdinalIgnoreCase)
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
