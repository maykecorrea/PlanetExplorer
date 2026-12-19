using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Colisão AAA da câmera tática (órbita 360°, t532u): SphereCast do braço da câmera nas layers de ambiente
    /// (Default + WorldObstacle). Não acerta herói/inimigos/VFX/triggers nem os paredões de borda
    /// (<see cref="KharDunEdgeOccluderFader"/>, layer Ignore Raycast) — esses já somem (ShadowsOnly) quando
    /// ficam entre a câmera e o herói. Aproxima rápido, afasta suave, nunca abaixo do zoom mínimo,
    /// nunca além da distância pedida (o zoom máximo continua o de sempre).
    /// </summary>
    public static class CameraCollisionRules
    {
        public const float SphereRadius = 0.28f;
        public const float Skin = 0.08f;
        /// <summary>Altura do ombro/cabeça sobre o foco (pés). O cast começa um pouco além disto no braço, para não pegar o chão.</summary>
        public const float AimHeight = 1.35f;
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
        /// <summary>Subida rápida ao encontrar um obstáculo (mantém enquadramento sem atravessar o objeto).</summary>
        public const float SmartPitchLiftRate = 11.5f;
        /// <summary>Retorno suave ao ângulo desejado quando o obstáculo sai do caminho (evita "pulo").</summary>
        public const float SmartPitchReturnRate = 3.6f;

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
        /// Câmera Inteligente AAA: quando o braço da câmera tromba com qualquer objeto sólido do mapa (parede, pilar,
        /// fonte, casa, arco, rocha ou desnível), eleva automaticamente o ângulo de pitch até encontrar uma linha de visão
        /// desobstruída por cima do obstáculo, mantendo o personagem sempre bem enquadrado. Só encurta a distância como
        /// último recurso (ex.: teto baixo de caverna).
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
}
