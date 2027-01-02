using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Colisão AAA da câmera tática (órbita 360°, t532u): SphereCast do braço da câmera nas layers de ambiente
    /// (Default + WorldObstacle). Não acerta herói/inimigos/VFX/triggers nem os paredões de borda
    /// (<see cref="KharDunEdgeOccluderFader"/>, layer Ignore Raycast) — esses já somem (ShadowsOnly) quando
    /// ficam entre a câmera e o herói. Aproxima rápido, afasta suave, nunca abaixo do zoom mínimo na API clássica,
    /// e na API inteligente (<see cref="ResolveSmartCameraPoseIntelligent"/>) também desvia lateralmente em yaw e
    /// permite aproximação de emergência para que a câmera livre nunca fique presa atrás de penhascos ou paredes.
    /// </summary>
    public static class CameraCollisionRules
    {
        public const float SphereRadius = 0.28f;
        public const float Skin = 0.08f;
        /// <summary>Altura do ombro/cabeça sobre o foco (pés). O cast começa um pouco além disto no braço, para não pegar o chão.</summary>
        public const float AimHeight = 1.35f;
        /// <summary>Piso de emergência usado apenas pelo resolvedor inteligente quando todos os ângulos ainda batem numa parede.</summary>
        public const float EmergencyMinDistance = 0.85f;
        /// <summary>Entrada no obstáculo: rápida, sem atravessar o frame seguinte.</summary>
        public const float PullInRate = 22f;
        /// <summary>Saída: lenta, sem "pop" ao deixar a parede.</summary>
        public const float ReleaseRate = 5.5f;

        private const int CastCapacity = 24;
        private static readonly RaycastHit[] CastBuffer = new RaycastHit[CastCapacity];
        private static readonly Collider[] OverlapBuffer = new Collider[16];

        /// <summary>Default (chão, paredes, teto da caverna) + WorldObstacle (rochas/props sólidos). Sem TransparentFX, Water, UI, Ignore Raycast.</summary>
        public static int EnvironmentLayerMask
        {
            get
            {
                int mask = 1 << 0;
                int world = SolidWorldPropColliders.ObstacleLayerIndex;
                if (world > 0) mask |= 1 << world;
                return mask;
            }
        }

        public static bool LayerBitIsEnvironment(int layer)
        {
            if (layer < 0) return false;
            return (EnvironmentLayerMask & (1 << layer)) != 0;
        }

        /// <summary>Início do SphereCast no braço: acima do chão e próximo da cabeça, sempre antes da distância desejada.</summary>
        public static float ComputeStartOffset(float pitchDegrees, float desiredDistance)
        {
            float pitch = Mathf.Clamp(pitchDegrees, 8f, 80f) * Mathf.Deg2Rad;
            float floorClear = (SphereRadius + Skin) / Mathf.Sin(pitch) + 0.05f;
            float start = Mathf.Max(AimHeight, floorClear);
            float cap = Mathf.Max(0.05f, desiredDistance - 0.02f);
            return Mathf.Min(start, cap);
        }

        /// <summary>
        /// Limite inferior da colisão: o zoom mínimo, salvo quando o chamador já pediu menos
        /// (ex.: o mergulho curto da troca de líder, MinCameraDistance × 0,82).
        /// </summary>
        public static float CollisionFloor(float desiredDistance, float minDistance) =>
            Mathf.Min(desiredDistance, minDistance);

        public static float ClampResolved(float resolved, float desiredDistance, float minDistance) =>
            Mathf.Clamp(resolved, CollisionFloor(desiredDistance, minDistance), desiredDistance);

        /// <summary>Aproxima rápido, afasta suave. Independente do FPS. Sem overshoot.</summary>
        public static float SmoothDistance(float current, float target, float dt)
        {
            if (float.IsNaN(current)) return target;
            if (dt <= 0f) return current;
            float rate = target < current ? PullInRate : ReleaseRate;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * dt));
        }

        public static bool ShouldIgnoreCollider(Collider col, Transform[] ignore)
        {
            if (col == null || !col.enabled || col.isTrigger) return true;
            if (ignore == null) return false;
            Transform t = col.transform;
            for (int i = 0; i < ignore.Length; i++)
            {
                Transform ig = ignore[i];
                if (ig == null) continue;
                if (t == ig || t.IsChildOf(ig) || ig.IsChildOf(t)) return true;
            }
            return false;
        }

        /// <summary>Distância máxima de elevação inteligente do ângulo de pitch ao trombar em qualquer objeto do mapa.</summary>
        public const float MaxSmartPitchDegrees = 74f;
        /// <summary>Passo em graus da busca de ângulo elevado livre acima de obstáculos.</summary>
        public const float SmartPitchStepDegrees = 4f;
        /// <summary>Faixa de elevação suave tentada antes de desviar lateralmente em yaw (evita saltar direto para top-down em paredões altos).</summary>
        public const float ModerateSmartPitchLiftDegrees = 28f;
        /// <summary>Subida rápida ao encontrar um obstáculo (mantém enquadramento sem atravessar o objeto).</summary>
        public const float SmartPitchLiftRate = 11.5f;
        /// <summary>Retorno suave ao ângulo desejado quando o obstáculo sai do caminho (evita "pulo").</summary>
        public const float SmartPitchReturnRate = 3.6f;
        /// <summary>Desvio lateral máximo temporário em yaw para contornar paredões altos em modo livre.</summary>
        public const float MaxSmartYawOffsetDegrees = 68f;
        /// <summary>Velocidade de desvio lateral ao encontrar um obstáculo alto.</summary>
        public const float SmartYawDodgeRate = 9.5f;
        /// <summary>Retorno suave ao yaw escolhido pelo jogador assim que o obstáculo sai da linha de visão.</summary>
        public const float SmartYawReturnRate = 3.2f;

        private static readonly float[] SmartYawMagnitudes = { 18f, 34f, 52f, 68f };
        private static readonly float[] SmartYawOrderScratch = new float[8];

        /// <summary>
        /// Altura consistente do ponto de mira acima do foco (pés): usada tanto no cast de colisão quanto no LookAt,
        /// eliminando o desalinhamento entre o raio testado e a posição real da câmera.
        /// </summary>
        public static float ComputeAimHeight(float distance, float minDistance)
        {
            float closeT = 1f - Mathf.InverseLerp(minDistance, 9.5f, distance);
            return Mathf.Lerp(1.22f, 1.55f, closeT);
        }

        /// <summary>
        /// Suaviza o deslocamento extra de pitch da câmera inteligente: sobe rápido ao detectar objeto e desce suave ao limpar.
        /// </summary>
        public static float SmoothSmartPitchOffset(float currentOffsetDeg, float targetOffsetDeg, float dt)
        {
            if (float.IsNaN(currentOffsetDeg)) return targetOffsetDeg;
            if (dt <= 0f) return currentOffsetDeg;
            float rate = targetOffsetDeg > currentOffsetDeg ? SmartPitchLiftRate : SmartPitchReturnRate;
            return Mathf.Lerp(currentOffsetDeg, targetOffsetDeg, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>
        /// Suaviza o desvio lateral temporário em yaw da câmera inteligente: desvia rápido ao contornar obstáculo
        /// e retorna suavemente a zero (yaw livre escolhido pelo jogador) quando a linha de visão abre.
        /// </summary>
        public static float SmoothSmartYawOffset(float currentOffsetDeg, float targetOffsetDeg, float dt)
        {
            if (float.IsNaN(currentOffsetDeg)) return targetOffsetDeg;
            if (dt <= 0f) return currentOffsetDeg;
            bool expanding = Mathf.Abs(targetOffsetDeg) > Mathf.Abs(currentOffsetDeg) + 0.05f
                || (Mathf.Abs(targetOffsetDeg) > 0.5f && Mathf.Sign(targetOffsetDeg) != Mathf.Sign(currentOffsetDeg));
            float rate = expanding ? SmartYawDodgeRate : SmartYawReturnRate;
            return Mathf.Lerp(currentOffsetDeg, targetOffsetDeg, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>
        /// Ordena os desvios laterais (±18°, ±34°, ±52°, ±68°) dando preferência ao lado já usado no frame anterior
        /// para evitar alternância esquerda/direita nas quinas de rochas e construções.
        /// </summary>
        public static int BuildPreferredYawOffsetOrder(float preferredYawOffsetDeg, float[] dst)
        {
            if (dst == null || dst.Length < SmartYawMagnitudes.Length * 2) return 0;
            float firstSign = preferredYawOffsetDeg < -1f ? -1f : 1f;
            int idx = 0;
            for (int i = 0; i < SmartYawMagnitudes.Length; i++)
            {
                float mag = SmartYawMagnitudes[i];
                dst[idx++] = mag * firstSign;
                dst[idx++] = -mag * firstSign;
            }
            return idx;
        }

        /// <summary>
        /// Calcula a posição candidata da câmera a partir do ponto exato de mira (peito/cabeça do herói),
        /// respeitando o piso mínimo opcional (<paramref name="floorMinY"/>) antes do teste de linha de visão.
        /// </summary>
        public static Vector3 ComputeCandidateCameraPosition(
            Vector3 aimOrigin, float yawDegrees, float pitchDegrees, float distance, float floorMinY)
        {
            Quaternion rot = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
            Vector3 pos = aimOrigin - (rot * Vector3.forward) * Mathf.Max(0.05f, distance);
            if (!float.IsNegativeInfinity(floorMinY) && pos.y < floorMinY)
                pos.y = floorMinY;
            return pos;
        }

        private static readonly Collider[] ProbeOverlapBuffer = new Collider[16];

        private static bool IsFiniteVector(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private static bool IsTinyOrThinOriginCollider(Collider col)
        {
            Vector3 size = col.bounds.size;
            return Mathf.Min(size.x, size.z) < 0.55f || Mathf.Max(size.x, size.z) < 1.2f || size.y < 1.8f;
        }

        private static bool ShouldSkipOriginOverlapCollider(Collider col)
        {
            if (col == null) return true;
            if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) return true;
            return IsTinyOrThinOriginCollider(col);
        }

        private static bool IsDirectionBlockedByOriginCollider(Collider col, Vector3 aimOrigin, Vector3 dir, float totalDist, int mask)
        {
            float probeDist = Mathf.Min(Mathf.Max(SphereRadius + 0.06f, 0.34f), totalDist);
            if (col.Raycast(new Ray(aimOrigin, dir), out _, probeDist))
                return true;

            Vector3 probe = aimOrigin + dir * probeDist;
            if (col is MeshCollider mc && !mc.convex)
            {
                int probeHits = Physics.OverlapSphereNonAlloc(probe, 0.08f, ProbeOverlapBuffer, mask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < probeHits; i++)
                {
                    if (ProbeOverlapBuffer[i] == col) return true;
                }
                return false;
            }

            Vector3 closest = col.ClosestPoint(probe);
            return (closest - probe).sqrMagnitude < 1e-6f;
        }

        /// <summary>
        /// Mede a distância livre exata entre <paramref name="aimOrigin"/> (peito/cabeça) e <paramref name="targetCamPos"/>.
        /// Ignora piso pisável, props finos/pequenos e raspões laterais na origem para não jogar a câmera a 0,85 m
        /// no rosto do herói antes que o resolvedor inteligente possa testar yaw/pitch livres.
        /// </summary>
        public static float ResolveLineOfSightDistance(
            Vector3 aimOrigin,
            Vector3 targetCamPos,
            float floorDistance,
            Transform[] ignore = null)
        {
            if (!IsFiniteVector(aimOrigin) || !IsFiniteVector(targetCamPos))
                return Mathf.Max(0.05f, floorDistance);

            Vector3 delta = targetCamPos - aimOrigin;
            float totalDist = delta.magnitude;
            if (totalDist <= 0.05f) return totalDist;

            float safeFloor = Mathf.Min(totalDist, Mathf.Max(0.05f, floorDistance));
            Vector3 dir = delta / totalDist;
            int mask = EnvironmentLayerMask;

            int insideOrigin = Physics.OverlapSphereNonAlloc(aimOrigin, SphereRadius * 0.65f, OverlapBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < insideOrigin; i++)
            {
                Collider col = OverlapBuffer[i];
                if (ShouldIgnoreCollider(col, ignore)) continue;
                if (ShouldSkipOriginOverlapCollider(col)) continue;
                if (IsDirectionBlockedByOriginCollider(col, aimOrigin, dir, totalDist, mask))
                    return safeFloor;
            }

            int count = Physics.SphereCastNonAlloc(aimOrigin, SphereRadius, dir, CastBuffer, totalDist, mask, QueryTriggerInteraction.Ignore);
            float best = totalDist;
            for (int i = 0; i < count; i++)
            {
                var hit = CastBuffer[i];
                Collider col = hit.collider;
                if (ShouldIgnoreCollider(col, ignore)) continue;
                // Ignora contato quase raso com o próprio piso logo abaixo dos pés quando o player olha para o céu.
                if (hit.normal.y > 0.78f && hit.point.y <= aimOrigin.y - 0.80f && hit.distance <= 1.25f) continue;
                if (hit.distance <= 0.001f)
                {
                    if (ShouldSkipOriginOverlapCollider(col)) continue;
                    if (!IsDirectionBlockedByOriginCollider(col, aimOrigin, dir, totalDist, mask)) continue;
                    return safeFloor;
                }
                float resolved = hit.distance - Skin;
                if (resolved < best) best = resolved;
            }

            return Mathf.Clamp(best, safeFloor, totalDist);
        }

        /// <summary>
        /// Câmera Livre Inteligente AAA: preserva 100% do ângulo escolhido pelo jogador quando a linha de visão
        /// está livre (inclusive pitch negativo / horizonte em modo livre). Ao encontrar qualquer obstáculo entre o
        /// ponto real de mira (peito/cabeça) e a câmera:
        /// 1) tenta elevação moderada de pitch (+4°..+28°);
        /// 2) se ainda bloqueado (paredão/penhasco alto), desvia suavemente em yaw lateral (±18°..±68°);
        /// 3) se ainda bloqueado, tenta elevação alta de pitch (até <paramref name="maxSmartPitchDegrees"/>);
        /// 4) em último caso (beco/teto/caverna estreita), puxa até <paramref name="emergencyMinDistance"/>
        ///    para nunca aprisionar a lente atrás ou dentro de uma parede sólida.
        /// Nunca altera o ângulo-alvo manual do jogador — devolve apenas deslocamentos temporários.
        /// </summary>
        public static void ResolveSmartCameraPoseIntelligent(
            Vector3 aimOrigin,
            float yawDegrees,
            float desiredPitchDegrees,
            float desiredDistance,
            float minDistance,
            float emergencyMinDistance,
            float preferredYawOffsetDeg,
            Transform[] ignore,
            out float resolvedYawOffsetDeg,
            out float resolvedPitchDegrees,
            out float resolvedDistance,
            float maxSmartPitchDegrees = MaxSmartPitchDegrees,
            float floorMinY = float.NegativeInfinity)
        {
            float desired = Mathf.Max(0.05f, desiredDistance);
            float emergencyFloor = Mathf.Min(desired, Mathf.Max(0.25f, emergencyMinDistance));
            float basePitch = Mathf.Clamp(desiredPitchDegrees, -12f, Mathf.Clamp(maxSmartPitchDegrees, 30f, 85f));
            float maxPitch = Mathf.Max(basePitch, Mathf.Clamp(maxSmartPitchDegrees, 30f, 82f));
            float clearThreshold = desired - 0.12f;

            // Stage 0: ângulo livre pedido pelo jogador (inclusive pitch negativo/horizonte em CAM LIVRE).
            Vector3 baseCamPos = ComputeCandidateCameraPosition(aimOrigin, yawDegrees, basePitch, desired, floorMinY);
            float baseDist = ResolveLineOfSightDistance(aimOrigin, baseCamPos, emergencyFloor, ignore);
            if (baseDist >= clearThreshold)
            {
                resolvedYawOffsetDeg = 0f;
                resolvedPitchDegrees = basePitch;
                resolvedDistance = desired;
                return;
            }

            float bestYawOffset = 0f;
            float bestPitch = basePitch;
            float bestDist = baseDist;
            float searchBasePitch = Mathf.Max(basePitch, 6f);
            float moderateMaxPitch = Mathf.Min(maxPitch, searchBasePitch + ModerateSmartPitchLiftDegrees);

            // Stage 1: elevação moderada de pitch (muros baixos, rochas, cercas, fontes, desníveis).
            for (float candPitch = searchBasePitch + SmartPitchStepDegrees; candPitch <= moderateMaxPitch + 0.01f; candPitch += SmartPitchStepDegrees)
            {
                float p = Mathf.Min(candPitch, maxPitch);
                Vector3 candPos = ComputeCandidateCameraPosition(aimOrigin, yawDegrees, p, desired, floorMinY);
                float candDist = ResolveLineOfSightDistance(aimOrigin, candPos, emergencyFloor, ignore);
                if (candDist >= clearThreshold)
                {
                    resolvedYawOffsetDeg = 0f;
                    resolvedPitchDegrees = p;
                    resolvedDistance = desired;
                    return;
                }
                if (candDist > bestDist + 0.25f)
                {
                    bestYawOffset = 0f;
                    bestPitch = p;
                    bestDist = candDist;
                }
            }

            // Stage 2: desvio lateral suave em yaw (penhascos altos/paredões/arcos) mantendo o horizonte agradável.
            int yawCount = BuildPreferredYawOffsetOrder(preferredYawOffsetDeg, SmartYawOrderScratch);
            float dodgeBasePitch = Mathf.Clamp(Mathf.Max(basePitch, 14f), 14f, maxPitch);
            float dodgeLiftPitch = Mathf.Clamp(dodgeBasePitch + 16f, dodgeBasePitch, maxPitch);
            for (int pass = 0; pass < 2; pass++)
            {
                float p = pass == 0 ? dodgeBasePitch : dodgeLiftPitch;
                if (pass == 1 && Mathf.Abs(dodgeLiftPitch - dodgeBasePitch) < 1f) break;
                for (int i = 0; i < yawCount; i++)
                {
                    float yOff = SmartYawOrderScratch[i];
                    Vector3 candPos = ComputeCandidateCameraPosition(aimOrigin, yawDegrees + yOff, p, desired, floorMinY);
                    float candDist = ResolveLineOfSightDistance(aimOrigin, candPos, emergencyFloor, ignore);
                    if (candDist >= clearThreshold)
                    {
                        resolvedYawOffsetDeg = yOff;
                        resolvedPitchDegrees = p;
                        resolvedDistance = desired;
                        return;
                    }
                    if (candDist > bestDist + 0.45f)
                    {
                        bestYawOffset = yOff;
                        bestPitch = p;
                        bestDist = candDist;
                    }
                }
            }

            // Stage 3: elevação alta de pitch (último recurso geométrico antes do pull-in de emergência).
            for (float candPitch = moderateMaxPitch + SmartPitchStepDegrees; candPitch <= maxPitch + 0.01f; candPitch += SmartPitchStepDegrees)
            {
                float p = Mathf.Min(candPitch, maxPitch);
                Vector3 candPos = ComputeCandidateCameraPosition(aimOrigin, yawDegrees, p, desired, floorMinY);
                float candDist = ResolveLineOfSightDistance(aimOrigin, candPos, emergencyFloor, ignore);
                if (candDist >= clearThreshold)
                {
                    resolvedYawOffsetDeg = 0f;
                    resolvedPitchDegrees = p;
                    resolvedDistance = desired;
                    return;
                }
                if (candDist > bestDist + 0.30f)
                {
                    bestYawOffset = 0f;
                    bestPitch = p;
                    bestDist = candDist;
                }
            }

            // Stage 4: pull-in de emergência — garante que a lente nunca fique atrás/dentro da parede sólida.
            // Se a melhor distância estiver acima do zoom mínimo normal, respeita o zoom mínimo; senão aproxima até emergencyFloor.
            float clampedFinal = bestDist >= minDistance - 0.05f
                ? ClampResolved(bestDist, desired, minDistance)
                : Mathf.Clamp(bestDist, emergencyFloor, desired);
            resolvedYawOffsetDeg = bestYawOffset;
            resolvedPitchDegrees = bestPitch;
            resolvedDistance = clampedFinal;
        }

        /// <summary>
        /// Câmera Inteligente AAA (overload clássico mantido para compatibilidade): quando o braço da câmera tromba
        /// com qualquer objeto sólido do mapa, eleva automaticamente o ângulo de pitch para enxergar por cima.
        /// </summary>
        public static void ResolveSmartCameraPose(
            Vector3 focus,
            float yawDegrees,
            float desiredPitchDegrees,
            float desiredDistance,
            float minDistance,
            Transform[] ignore,
            out float resolvedPitchDegrees,
            out float resolvedDistance,
            float maxSmartPitchDegrees = MaxSmartPitchDegrees)
        {
            float desired = Mathf.Max(0.05f, desiredDistance);
            float basePitch = Mathf.Clamp(desiredPitchDegrees, 4f, maxSmartPitchDegrees);
            Quaternion baseRot = Quaternion.Euler(basePitch, yawDegrees, 0f);
            float baseDist = ResolveDistance(focus, baseRot, desired, minDistance, basePitch, ignore);

            // Sem obstáculo no braço da câmera: mantém ângulo e distância pedidos pelo jogador
            if (baseDist >= desired - 0.12f)
            {
                resolvedPitchDegrees = basePitch;
                resolvedDistance = baseDist;
                return;
            }

            // Trombou com objeto do mapa -> sobe o ângulo progressivamente para enxergar por cima mantendo o herói enquadrado!
            float bestPitch = basePitch;
            float bestDist = baseDist;
            float maxPitch = Mathf.Max(basePitch, Mathf.Clamp(maxSmartPitchDegrees, 30f, 82f));

            for (float candPitch = basePitch + SmartPitchStepDegrees; candPitch <= maxPitch + 0.01f; candPitch += SmartPitchStepDegrees)
            {
                float p = Mathf.Min(candPitch, maxPitch);
                Quaternion candRot = Quaternion.Euler(p, yawDegrees, 0f);
                float candDist = ResolveDistance(focus, candRot, desired, minDistance, p, ignore);

                // Encontrou ângulo totalmente desobstruído por cima do objeto -> usa o menor lift necessário!
                if (candDist >= desired - 0.12f)
                {
                    resolvedPitchDegrees = p;
                    resolvedDistance = candDist;
                    return;
                }

                // Caso haja teto ou obstáculo muito alto, guarda o ângulo elevado que oferece o maior enquadramento livre
                if (candDist > bestDist + 0.30f)
                {
                    bestDist = candDist;
                    bestPitch = p;
                }
            }

            // Mesmo sob teto baixo onde distância não aumenta, um pequeno lift (+6°..+12° se livre) evita enquadramento travado no obstáculo
            if (bestPitch <= basePitch + 0.01f && basePitch + 8f <= maxPitch)
            {
                float gentlePitch = Mathf.Min(basePitch + 8f, maxPitch);
                Quaternion gentleRot = Quaternion.Euler(gentlePitch, yawDegrees, 0f);
                float gentleDist = ResolveDistance(focus, gentleRot, desired, minDistance, gentlePitch, ignore);
                if (gentleDist >= baseDist - 0.08f)
                {
                    bestPitch = gentlePitch;
                    bestDist = gentleDist;
                }
            }

            resolvedPitchDegrees = bestPitch;
            resolvedDistance = bestDist;
        }

        /// <summary>
        /// Distância no braço da câmera após o SphereCast. Sem obstáculo de ambiente devolve
        /// <paramref name="desiredDistance"/>. O resultado nunca é menor que o piso nem maior que o pedido.
        /// </summary>
        public static float ResolveDistance(
            Vector3 focus, Quaternion cameraRotation, float desiredDistance, float minDistance,
            float pitchDegrees, Transform[] ignore = null)
        {
            float desired = Mathf.Max(0.05f, desiredDistance);
            float floor = CollisionFloor(desired, minDistance);
            Vector3 arm = -(cameraRotation * Vector3.forward);
            float start = ComputeStartOffset(pitchDegrees, desired);
            Vector3 origin = focus + arm * start;

            int mask = EnvironmentLayerMask;
            int inside = Physics.OverlapSphereNonAlloc(origin, SphereRadius, OverlapBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < inside; i++)
            {
                if (!ShouldIgnoreCollider(OverlapBuffer[i], ignore))
                    return floor;
            }

            float travel = Mathf.Max(0f, desired - start);
            if (travel <= 0.001f) return desired;

            int count = Physics.SphereCastNonAlloc(
                origin, SphereRadius, arm, CastBuffer, travel, mask, QueryTriggerInteraction.Ignore);
            float best = desired;
            for (int i = 0; i < count; i++)
            {
                var hit = CastBuffer[i];
                if (ShouldIgnoreCollider(hit.collider, ignore)) continue;
                if (hit.distance <= 0f) return floor;
                float resolved = start + hit.distance - Skin;
                if (resolved < best) best = resolved;
            }
            return ClampResolved(best, desired, minDistance);
        }
    }

    /// <summary>
    /// Liga um collider físico mantido em um contêiner sem escala (zero-shear, 1:1 em metros de mundo)
    /// ao Transform visual do prop correspondente, permitindo que o SmartCameraOccluderFader
    /// oculte corretamente os renderers do prop quando entre a câmera e o herói.
    /// </summary>
    public sealed class ColliderVisualRootLink : MonoBehaviour
    {
        public Transform VisualRoot;
    }

    /// <summary>
    /// Proteção final anti-oclusão para a câmera livre/inteligente (zero shader extra, estilo Diablo ShadowsOnly):
    /// quando algum penhasco, rocha, muralha ou prop ainda cruza o segmento herói → câmera OU engole a lente
    /// (ex.: casca visual ~18% mais larga que o BoxCollider de cliff_namaqualand), oculta temporariamente apenas
    /// aquele renderer (preservando sua sombra) e restaura com histerese ao sair da frente.
    /// Nunca oculta chão andável, terreno, rampas, lajes baixas nem os próprios heróis.
    /// </summary>
    public sealed class SmartCameraOccluderFader
    {
        private const float MeshOverlapRadius = 0.45f;
        private const float ReleaseDelaySeconds = 0.22f;
        private const float MinOccluderTopAboveFeet = 0.65f;

        private struct HiddenEntry
        {
            public ShadowCastingMode OriginalMode;
            public bool OriginalEnabled;
            public float LastSeenTime;
        }

        private readonly Dictionary<Renderer, HiddenEntry> _hidden = new Dictionary<Renderer, HiddenEntry>(16);
        private readonly List<Renderer> _restoreScratch = new List<Renderer>(16);
        private readonly List<Renderer> _rendererScratch = new List<Renderer>(16);
        private static readonly RaycastHit[] CastHits = new RaycastHit[32];
        private static readonly Collider[] OverlapHits = new Collider[32];
        private static readonly Collider[] MeshOverlapHits = new Collider[16];
        private static readonly string[] SkipTokens =
        {
            "chao", "floor", "ground", "terrain", "walksurface", "bridgewalkabledeck",
            "horizon", "skyline", "skirt", "bedrock", "laje", "slab", "degrau", "stair",
            "plataforma", "platform", "water"
        };

        public int HiddenCount => _hidden.Count;

        public void Update(Camera cam, Vector3 heroFeet, Vector3 heroAim, Transform[] ignore, bool immediate = false)
        {
            if (cam == null)
            {
                RestoreAll();
                return;
            }
            Update(cam.transform.position, heroFeet, heroAim, ignore, immediate);
        }

        public void Update(Vector3 camPos, Vector3 heroFeet, Vector3 heroAim, Transform[] ignore, bool immediate = false)
        {
            float now = Time.unscaledTime;
            int mask = CameraCollisionRules.EnvironmentLayerMask | (1 << KharDunEdgeOccluderFader.OccluderLayer);

            Vector3 toCam = camPos - heroAim;
            float dist = toCam.magnitude;
            float heroClearance = SmartCameraOccluderMath.ComputeEffectiveHeroClearance(dist);
            float castLen = dist - heroClearance;
            if (dist > 0.08f && castLen > 0.05f)
            {
                Vector3 dirToCam = toCam / dist;
                Vector3 dirToHero = -dirToCam;

                // Pass 1: SphereCast da câmera em direção ao herói, parando heroClearance antes de heroAim.
                int hitCount = Physics.SphereCastNonAlloc(
                    camPos,
                    SmartCameraOccluderMath.ForwardCastRadiusMeters,
                    dirToHero,
                    CastHits,
                    castLen,
                    mask,
                    QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hitCount; i++)
                {
                    var hit = CastHits[i];
                    if (hit.distance <= SmartCameraOccluderMath.MinValidHitDistanceMeters) continue;
                    if (ShouldSkipCollider(hit.collider, ignore)) continue;
                    // Ignora piso raso quando o raio tangencia o chão próximo aos pés.
                    if (hit.normal.y > 0.72f && hit.point.y <= heroFeet.y + MinOccluderTopAboveFeet) continue;
                    if (!SmartCameraOccluderMath.IsValidSightlineHit(
                            heroAim.x, heroAim.y, heroAim.z,
                            camPos.x, camPos.y, camPos.z,
                            hit.point.x, hit.point.y, hit.point.z,
                            hit.distance,
                            castLen))
                        continue;
                    HideVisualsForCollider(hit.collider, heroFeet, heroAim, camPos, requireBoundsHit: true, now);
                }

                // Pass 2: SphereCast reverso a partir de heroGuard até camPos (captura backfaces com lente dentro de penhasco).
                float revLen = Mathf.Max(0f, castLen - 0.05f);
                if (revLen > 0.05f)
                {
                    Vector3 heroGuard = heroAim + dirToCam * heroClearance;
                    int revCount = Physics.SphereCastNonAlloc(
                        heroGuard,
                        SmartCameraOccluderMath.ReverseCastRadiusMeters,
                        dirToCam,
                        CastHits,
                        revLen,
                        mask,
                        QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < revCount; i++)
                    {
                        var hit = CastHits[i];
                        if (hit.distance <= SmartCameraOccluderMath.MinValidHitDistanceMeters) continue;
                        if (ShouldSkipCollider(hit.collider, ignore)) continue;
                        if (hit.normal.y > 0.72f && hit.point.y <= heroFeet.y + MinOccluderTopAboveFeet) continue;
                        if (!SmartCameraOccluderMath.IsValidSightlineHit(
                                heroAim.x, heroAim.y, heroAim.z,
                                camPos.x, camPos.y, camPos.z,
                                hit.point.x, hit.point.y, hit.point.z,
                                hit.distance,
                                revLen))
                            continue;
                        HideVisualsForCollider(hit.collider, heroFeet, heroAim, camPos, requireBoundsHit: true, now);
                    }
                }
            }

            // Pass 3: Captura cascas de penhascos/rochas cujo BoxCollider é mais estreito que a malha visual (ex.: 82% em cliff_namaqualand).
            int overCount = Physics.OverlapSphereNonAlloc(
                camPos,
                SmartCameraOccluderMath.SkirtOverlapRadiusMeters,
                OverlapHits,
                mask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overCount; i++)
            {
                var col = OverlapHits[i];
                if (ShouldSkipCollider(col, ignore)) continue;
                bool isLargeMesh = col is MeshCollider;
                if (isLargeMesh)
                {
                    Vector3 closest = col.ClosestPointOnBounds(camPos);
                    if ((closest - camPos).sqrMagnitude > MeshOverlapRadius * MeshOverlapRadius) continue;
                    HideVisualsForCollider(col, heroFeet, heroAim, camPos, requireBoundsHit: true, now, checkDirectMeshOverlap: true);
                }
                else
                {
                    HideVisualsForCollider(col, heroFeet, heroAim, camPos, requireBoundsHit: true, now);
                }
            }

            if (_hidden.Count == 0) return;

            _restoreScratch.Clear();
            foreach (var kv in _hidden)
            {
                if (kv.Key == null)
                {
                    _restoreScratch.Add(kv.Key);
                    continue;
                }
                // Cede posse imediatamente se um KharDunEdgeOccluderFader ativo assumiu o renderer.
                if (KharDunEdgeOccluderFader.IsRendererManagedByActiveFader(kv.Key))
                {
                    _restoreScratch.Add(kv.Key);
                    continue;
                }
                float age = now - kv.Value.LastSeenTime;
                if (immediate ? age > 0.0001f : age >= ReleaseDelaySeconds)
                {
                    RestoreRenderer(kv.Key, kv.Value);
                    _restoreScratch.Add(kv.Key);
                }
            }
            for (int i = 0; i < _restoreScratch.Count; i++)
                _hidden.Remove(_restoreScratch[i]);
            _restoreScratch.Clear();
        }

        public void RestoreAll()
        {
            _rendererScratch.Clear();
            _restoreScratch.Clear();
            if (_hidden.Count == 0) return;
            foreach (var kv in _hidden)
            {
                if (kv.Key != null && !KharDunEdgeOccluderFader.IsRendererManagedByActiveFader(kv.Key))
                    RestoreRenderer(kv.Key, kv.Value);
            }
            _hidden.Clear();
        }

        private static bool ShouldSkipCollider(Collider col, Transform[] ignore)
        {
            if (col == null || !col.enabled || col.isTrigger) return true;
            if (col is TerrainCollider) return true;
            if (CameraCollisionRules.ShouldIgnoreCollider(col, ignore)) return true;
            if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) return true;
            return HasSkipToken(col.name) || (col.transform.parent != null && HasSkipToken(col.transform.parent.name));
        }

        private static bool HasSkipToken(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < SkipTokens.Length; i++)
            {
                if (name.IndexOf(SkipTokens[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static Transform ResolveVisualRoot(Collider col)
        {
            if (col != null && col.TryGetComponent<ColliderVisualRootLink>(out var link) && link.VisualRoot != null)
                return link.VisualRoot;
            string n = col.name;
            if ((n == "PD_SolidCollider" || n == "PD_TrunkCollider") && col.transform.parent != null)
                return col.transform.parent;
            return col.transform;
        }

        private void HideVisualsForCollider(
            Collider col,
            Vector3 heroFeet,
            Vector3 heroAim,
            Vector3 camPos,
            bool requireBoundsHit,
            float now,
            bool checkDirectMeshOverlap = false)
        {
            Transform root = ResolveVisualRoot(col);
            _rendererScratch.Clear();
            root.GetComponentsInChildren(false, _rendererScratch);
            if (_rendererScratch.Count == 0) return;

            int meshOverlapState = 0; // 0 = unchecked, 1 = touched, -1 = not touched

            for (int i = 0; i < _rendererScratch.Count; i++)
            {
                var r = _rendererScratch[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (HasSkipToken(r.name)) continue;

                // Não disputa renderers gerenciados por um KharDunEdgeOccluderFader ativo.
                if (KharDunEdgeOccluderFader.IsRendererManagedByActiveFader(r))
                {
                    _hidden.Remove(r);
                    continue;
                }

                Bounds b = r.bounds;
                if (b.max.y <= heroFeet.y + MinOccluderTopAboveFeet) continue;

                if (requireBoundsHit)
                {
                    float pad = checkDirectMeshOverlap ? MeshOverlapRadius : SmartCameraOccluderMath.BoundsPadMeters;
                    bool occludes = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                        b.min.x, b.min.y, b.min.z,
                        b.max.x, b.max.y, b.max.z,
                        pad,
                        heroAim.x, heroAim.y, heroAim.z,
                        camPos.x, camPos.y, camPos.z);
                    if (!occludes) continue;
                    // Para malha grande (ex.: maciço), exige sobreposição real com o collider quando a lente está dentro do AABB solto.
                    if (checkDirectMeshOverlap)
                    {
                        Bounds expanded = b;
                        expanded.Expand(pad * 2f);
                        if (expanded.Contains(camPos))
                        {
                            if (meshOverlapState == 0)
                            {
                                int overlapMask = CameraCollisionRules.EnvironmentLayerMask | (1 << KharDunEdgeOccluderFader.OccluderLayer);
                                int nearCount = Physics.OverlapSphereNonAlloc(camPos, MeshOverlapRadius, MeshOverlapHits, overlapMask, QueryTriggerInteraction.Ignore);
                                bool touched = false;
                                for (int k = 0; k < nearCount; k++)
                                {
                                    if (MeshOverlapHits[k] == col) { touched = true; break; }
                                }
                                meshOverlapState = touched ? 1 : -1;
                            }
                            if (meshOverlapState < 0) continue;
                        }
                    }
                }

                if (_hidden.TryGetValue(r, out var existing))
                {
                    existing.LastSeenTime = now;
                    _hidden[r] = existing;
                    continue;
                }

                if (!r.enabled) continue;

                // Nunca grava ShadowsOnly como modo original (evita parede permanentemente invisível em corrida entre faders).
                ShadowCastingMode originalMode = r.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                    ? ShadowCastingMode.On
                    : r.shadowCastingMode;

                var entry = new HiddenEntry
                {
                    OriginalMode = originalMode,
                    OriginalEnabled = r.enabled,
                    LastSeenTime = now
                };
                _hidden[r] = entry;
                if (entry.OriginalMode == ShadowCastingMode.Off)
                    r.enabled = false;
                else
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            _rendererScratch.Clear();
        }

        private static void RestoreRenderer(Renderer r, HiddenEntry entry)
        {
            if (r == null) return;
            r.shadowCastingMode = entry.OriginalMode == ShadowCastingMode.ShadowsOnly
                ? ShadowCastingMode.On
                : entry.OriginalMode;
            r.enabled = entry.OriginalEnabled;
        }
    }
}
