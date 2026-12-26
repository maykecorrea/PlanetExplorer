using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Teste de ocupação e varredura em cápsula para o herói, o parceiro, inimigos e NPCs.
    /// O movimento do jogo é por <c>transform.position</c> + malha 1/0: sem isto, um prop com
    /// collider ainda seria atravessado se só o centro do pé fosse testado com um raio fino.
    /// Funções puras e usáveis em EditMode com <see cref="Physics.SyncTransforms"/>.
    /// </summary>
    public static class CharacterCollisionSweep
    {
        public const float DefaultRadius = 0.34f;
        public const float DefaultHeight = 1.82f;
        public const float DefaultSkinMeters = 0.05f;
        public const float DefaultMaxStepUpMeters = 0.6f;

        private const int OverlapCapacity = 32;
        private const int CastCapacity = 16;
        private static readonly Collider[] OverlapBuffer = new Collider[OverlapCapacity];
        private static readonly Collider[] ToOverlapBuffer = new Collider[OverlapCapacity];
        private static readonly RaycastHit[] CastBuffer = new RaycastHit[CastCapacity];

        /// <summary>
        /// Camadas usadas na varredura: tudo menos Ignore Raycast. Inclui Default e
        /// <see cref="SolidWorldPropColliders.ObstacleLayerName"/> quando ela existe.
        /// A matriz de física do projeto está totalmente habilitada.
        /// </summary>
        public static int ObstacleLayerMask => Physics.DefaultRaycastLayers;

        public static void GetCapsulePoints(
            Vector3 position, float groundY, float radius, float height, float skin,
            out Vector3 bottom, out Vector3 top)
        {
            float r = Mathf.Max(0.05f, radius);
            float h = Mathf.Max(r * 2f + 0.02f, height);
            float y0 = groundY + r + Mathf.Max(0f, skin);
            float y1 = groundY + h - r;
            if (y1 < y0) y1 = y0;
            bottom = new Vector3(position.x, y0, position.z);
            top = new Vector3(position.x, y1, position.z);
        }

        public static bool ShouldIgnore(Transform tr, Transform[] ignore)
        {
            if (tr == null) return true;
            if (ignore == null) return false;
            for (int i = 0; i < ignore.Length; i++)
            {
                Transform ig = ignore[i];
                if (ig == null) continue;
                if (tr == ig || tr.IsChildOf(ig)) return true;
            }
            return false;
        }

        /// <summary>
        /// Um collider bloqueia o corpo se não for trigger, não estiver na lista de ignore
        /// e ultrapassar a altura de degrau (chão, rampas baixas e pedrinhas ficam de fora).
        /// </summary>
        public static bool ColliderBlocksStanding(Collider col, float groundY, float maxStepUp, params Transform[] ignore)
        {
            if (col == null || !col.enabled || col.isTrigger) return false;
            if (ShouldIgnore(col.transform, ignore)) return false;
            if (col.bounds.max.y <= groundY + maxStepUp + 0.02f) return false;
            // Terreno pisável (ZA_Chao_*, TerrainCollider...) não é parede: o piso é do grid/SampleGroundY.
            if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) return false;
            return true;
        }

        /// <summary>Inclinação máxima (normal.y mínima, ~63°) que ainda é chão pisável; igual ao corte de <see cref="HeroRuntimeSpawnAndLocomotion.SampleGroundY"/>.</summary>
        public const float MinWalkableNormalY = 0.45f;

        private static readonly RaycastHit[] SurfaceHit = new RaycastHit[1];

        /// <summary>
        /// O collider tem bounds altos (rampa, laje ou rocha em camadas: o AABB sobe até o ponto mais alto), mas a SUPERFÍCIE
        /// sob a cápsula está a no máximo um degrau do chão do herói e o ponto central não é paredão? Raios para baixo no
        /// centro e em 4 pontos do pé testam o collider real (estratos/ressaltos baixos deixam de ser parede invisível).
        /// Sem acerto algum (parede lateral, origem dentro do volume) ou qualquer acerto acima do degrau: continua bloqueando.
        /// </summary>
        public static bool IsWalkableSurfaceUnder(
            Collider col, Vector3 position, float groundY, float radius, float height, float maxStepUp)
        {
            if (col == null) return false;
            float r = Mathf.Max(0.05f, radius) * 0.9f;
            float originY = groundY + Mathf.Max(height, maxStepUp + 0.5f);
            float limitY = groundY + maxStepUp + 0.02f;
            int hits = 0;
            bool centerWalkable = false;
            bool sideHitSteep = false;
            for (int i = 0; i < 5; i++)
            {
                float ox = i == 1 ? r : (i == 2 ? -r : 0f);
                float oz = i == 3 ? r : (i == 4 ? -r : 0f);
                var ray = new Ray(new Vector3(position.x + ox, originY, position.z + oz), Vector3.down);
                if (!col.Raycast(ray, out RaycastHit hit, originY - groundY + 1f)) continue;
                if (hit.point.y > limitY) return false;
                if (hit.normal.y < MinWalkableNormalY)
                {
                    if (i == 0) return false;
                    sideHitSteep = true;
                    continue;
                }
                if (i == 0) centerWalkable = true;
                hits++;
            }
            if (sideHitSteep && !centerWalkable) return false;
            return hits > 0;
        }

        public static bool IsBlockedAt(
            Vector3 position, float groundY,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, params Transform[] ignore)
        {
            GetCapsulePoints(position, groundY, radius, height, DefaultSkinMeters, out Vector3 bottom, out Vector3 top);
            int n = Physics.OverlapCapsuleNonAlloc(
                bottom, top, Mathf.Max(0.05f, radius), OverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (ColliderBlocksStanding(OverlapBuffer[i], groundY, maxStepUp, ignore) &&
                    !IsWalkableSurfaceUnder(OverlapBuffer[i], position, groundY, radius, height, maxStepUp))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Verifica se o passo <paramref name="from"/> → <paramref name="to"/> é bloqueado por obstáculo sólido.
        /// Se a origem estiver livre, qualquer obstáculo no destino bloqueia (comportamento padrão).
        /// Se o personagem JÁ estiver sobrepondo um collider sólido na origem (ex.: empurrão/spawn encostado),
        /// permite passos que se afastam do centro XZ desse(s) collider(s) sem entrar em nenhum novo obstáculo,
        /// impedindo travamento permanente no lugar.
        /// </summary>
        public static bool IsMoveBlockedBySolid(
            Vector3 from, Vector3 to, float groundY,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, params Transform[] ignore)
        {
            float r = Mathf.Max(0.05f, radius);
            GetCapsulePoints(to, groundY, r, height, DefaultSkinMeters, out Vector3 toBottom, out Vector3 toTop);
            int toN = Physics.OverlapCapsuleNonAlloc(
                toBottom, toTop, r, ToOverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);

            bool anyBlockingAtTo = false;
            for (int i = 0; i < toN; i++)
            {
                if (ColliderBlocksStanding(ToOverlapBuffer[i], groundY, maxStepUp, ignore) &&
                    !IsWalkableSurfaceUnder(ToOverlapBuffer[i], to, groundY, r, height, maxStepUp))
                {
                    anyBlockingAtTo = true;
                    break;
                }
            }
            if (!anyBlockingAtTo) return false;

            GetCapsulePoints(from, groundY, r, height, DefaultSkinMeters, out Vector3 fromBottom, out Vector3 fromTop);
            int fromN = Physics.OverlapCapsuleNonAlloc(
                fromBottom, fromTop, r, OverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);

            bool anyBlockingAtFrom = false;
            for (int i = 0; i < fromN; i++)
            {
                if (ColliderBlocksStanding(OverlapBuffer[i], groundY, maxStepUp, ignore) &&
                    !IsWalkableSurfaceUnder(OverlapBuffer[i], from, groundY, r, height, maxStepUp))
                {
                    anyBlockingAtFrom = true;
                    break;
                }
            }
            if (!anyBlockingAtFrom) return true; // origem livre: não entra em obstáculo sólido

            // Já estava dentro de obstáculo(s): só permite o passo se todo obstáculo no destino já bloqueava a origem
            // E o destino aumenta a distância XZ em relação ao centro de cada um deles (sair é livre, afundar bloqueia).
            for (int i = 0; i < toN; i++)
            {
                Collider col = ToOverlapBuffer[i];
                if (!ColliderBlocksStanding(col, groundY, maxStepUp, ignore) ||
                    IsWalkableSurfaceUnder(col, to, groundY, r, height, maxStepUp)) continue;

                bool wasBlockingFrom = false;
                for (int j = 0; j < fromN; j++)
                {
                    if (OverlapBuffer[j] == col) { wasBlockingFrom = true; break; }
                }
                if (!wasBlockingFrom) return true; // entrou num obstáculo novo

                Vector3 c = col.bounds.center;
                float fx = from.x - c.x, fz = from.z - c.z;
                float tx = to.x - c.x, tz = to.z - c.z;
                float dFrom2 = fx * fx + fz * fz;
                float dTo2 = tx * tx + tz * tz;
                if (dTo2 <= dFrom2 + 1e-5f) return true; // não está se afastando
            }
            return false;
        }

        /// <summary>
        /// Varre a cápsula de <paramref name="from"/> até <paramref name="to"/> (só XZ).
        /// <paramref name="stoppedAt"/> é o último ponto livre (igual a <paramref name="to"/> se o caminho inteiro cabe).
        /// Retorna true se o destino final está livre.
        /// </summary>
        public static bool TrySweep(
            Vector3 from, Vector3 to, float groundY,
            out Vector3 stoppedAt,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, float skin = DefaultSkinMeters,
            params Transform[] ignore)
        {
            stoppedAt = new Vector3(to.x, from.y, to.z);
            Vector3 delta = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float dist = delta.magnitude;
            if (dist <= 1e-5f)
            {
                bool free = !IsBlockedAt(from, groundY, radius, height, maxStepUp, ignore);
                stoppedAt = from;
                return free;
            }

            if (IsBlockedAt(from, groundY, radius, height, maxStepUp, ignore))
            {
                stoppedAt = from;
                return false;
            }

            Vector3 dir = delta / dist;
            GetCapsulePoints(from, groundY, radius, height, skin, out Vector3 bottom, out Vector3 top);
            int n = Physics.CapsuleCastNonAlloc(
                bottom, top, Mathf.Max(0.05f, radius), dir, CastBuffer, dist, ObstacleLayerMask, QueryTriggerInteraction.Ignore);

            float best = dist + 1f;
            bool hitBlock = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = CastBuffer[i];
                if (!ColliderBlocksStanding(hit.collider, groundY, maxStepUp, ignore)) continue;
                // rampa/estrato de rocha: logo adiante do contato a superfície está a até um degrau do chão = sobe, não é parede
                Vector3 ahead = from + dir * (Mathf.Max(0f, hit.distance) + Mathf.Max(0.05f, radius));
                if (IsWalkableSurfaceUnder(hit.collider, ahead, groundY, radius, height, maxStepUp)) continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    hitBlock = true;
                }
            }

            if (!hitBlock)
            {
                if (IsBlockedAt(to, groundY, radius, height, maxStepUp, ignore))
                {
                    stoppedAt = from;
                    return false;
                }
                stoppedAt = new Vector3(to.x, from.y, to.z);
                return true;
            }

            float keep = Mathf.Max(0f, best - Mathf.Max(0.01f, skin));
            Vector3 p = from + dir * keep;
            stoppedAt = new Vector3(p.x, from.y, p.z);
            return false;
        }

        /// <summary>
        /// Predicado no formato de <see cref="SkillDeliveryRules.ResolveDodgeEnd"/> / <see cref="SkillDeliveryRules.ResolveLineEnd"/>:
        /// além do <paramref name="gridCanMove"/>, a cápsula não pode atravessar um collider sólido.
        /// </summary>
        public static bool CanTraverseForDodge(
            float fromX, float fromZ, float toX, float toZ, float groundY,
            System.Func<float, float, float, float, bool> gridCanMove,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, params Transform[] ignore)
        {
            if (gridCanMove != null && !gridCanMove(fromX, fromZ, toX, toZ)) return false;
            Vector3 from = new Vector3(fromX, groundY, fromZ);
            Vector3 to = new Vector3(toX, groundY, toZ);
            return TrySweep(from, to, groundY, out _, radius, height, maxStepUp, DefaultSkinMeters, ignore);
        }
    }
}
