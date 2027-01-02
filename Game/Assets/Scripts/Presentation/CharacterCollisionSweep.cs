using System;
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

        private const int OverlapCapacity = 128;
        private const int CastCapacity = 16;
        private static readonly Collider[] OverlapBuffer = new Collider[OverlapCapacity];
        private static readonly Collider[] ToOverlapBuffer = new Collider[OverlapCapacity];
        private static readonly Collider[] StepOverlapBuffer = new Collider[OverlapCapacity];
        private static readonly RaycastHit[] CastBuffer = new RaycastHit[CastCapacity];

        /// <summary>
        /// Camadas usadas na varredura: exclui TransparentFX (1), Ignore Raycast (2), Water (4) e UI (5).
        /// Mantém Default (0) e <see cref="SolidWorldPropColliders.ObstacleLayerName"/> (6) quando ela existe.
        /// A matriz de física do projeto está totalmente habilitada.
        /// </summary>
        public static int ObstacleLayerMask =>
            Physics.DefaultRaycastLayers & ~((1 << 1) | (1 << 4) | (1 << 5));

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
            // Obstáculos explícitos (corrimãos, batentes, troncos) sempre bloqueiam, mesmo sob ancestral de horizonte/terreno.
            if (col is TerrainCollider) return false;
            if (SolidWorldPropColliders.HasNonWalkableBarrierToken(col.gameObject.name)) return true;
            // Terreno pisável (ZA_Chao_*, TerrainCollider...) não é parede: o piso é do grid/SampleGroundY.
            if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) return false;
            return true;
        }

        /// <summary>Inclinação máxima (normal.y mínima, ~63°) que ainda é chão pisável; igual ao corte de <see cref="HeroRuntimeSpawnAndLocomotion.SampleGroundY"/>.</summary>
        public const float MinWalkableNormalY = 0.45f;

        private static readonly RaycastHit[] SurfaceHit = new RaycastHit[1];

        private static readonly string[] NonWalkableObstacleTokens =
        {
            "altar", "drive_prop_16", "pedestal", "dais", "bacia", "basin",
            "pillar", "pilar", "statue", "estatua", "cliff", "rock", "rocha",
            "boulder", "crystal", "cristal", "serpent_wall", "wall", "muro",
            "obelisk", "lantern", "brazier", "tree", "arvore", "wreckage",
            "ship", "nave", "crate", "chest", "barrel",
            "railing", "corrimao", "handrail", "guardrail",
            "pd_archsidejambs", "pd_trunkcollider"
        };

        private static readonly string[] WalkableRampOrStairTokens =
        {
            "walkablebridgedeck", "bridgewalkabledeck",
            "prop_stone_stairs", "arch_stairs", "stairs", "stair", "escada",
            "ramp", "rampa", "bridge", "ponte", "patio", "passarela", "boardwalk"
        };

        private static readonly string[] SolidPropObstaclePrefixes =
        {
            "pd_solidcollider",
            "pd_solidpropcol",
            "pd_archsidejambs",
            "cavbcol_",
            "frontiercol_",
            "shrinecol_"
        };

        private static bool HasAnyToken(string normalized, string[] tokens)
        {
            if (string.IsNullOrEmpty(normalized)) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (normalized.IndexOf(tokens[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        private static bool HasSolidPropObstaclePrefix(string normalized)
        {
            if (string.IsNullOrEmpty(normalized)) return false;
            for (int i = 0; i < SolidPropObstaclePrefixes.Length; i++)
            {
                if (normalized.StartsWith(SolidPropObstaclePrefixes[i], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool IsExplicitWalkableDeckName(string normalized)
        {
            if (string.IsNullOrEmpty(normalized)) return false;
            return normalized.IndexOf("walkablebridgedeck", StringComparison.Ordinal) >= 0
                || normalized.IndexOf("bridgewalkabledeck", StringComparison.Ordinal) >= 0;
        }

        private static bool ScanHierarchyNoObstacle(Transform start, ref bool sawWalkable, bool checkVisualLinks)
        {
            for (Transform t = start; t != null; t = t.parent)
            {
                string norm = SolidWorldPropColliders.NormalizePropName(t.name);
                if (HasAnyToken(norm, NonWalkableObstacleTokens)) return false;
                if (!sawWalkable && HasAnyToken(norm, WalkableRampOrStairTokens)) sawWalkable = true;
                if (checkVisualLinks && t.TryGetComponent<ColliderVisualRootLink>(out var link) && link.VisualRoot != null)
                {
                    if (!ScanHierarchyNoObstacle(link.VisualRoot, ref sawWalkable, checkVisualLinks: false))
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// True para terreno, pontes, escadas, rampas, pátios, passarelas ou decks caminháveis reais
        /// (verificando <see cref="SolidWorldPropColliders.IsWalkableGroundCollider"/>, hierarquia de nomes
        /// e <see cref="ColliderVisualRootLink"/>). Nunca retorna true para props sólidos como altares,
        /// pedestais, rochas, cristais, pilares, estátuas, muros, árvores, caixas ou corrimãos.
        /// </summary>
        public static bool IsRealWalkableRampOrStairCollider(Collider col)
        {
            if (col == null) return false;
            if (col is TerrainCollider) return true;
            string selfNorm = SolidWorldPropColliders.NormalizePropName(col.gameObject.name);
            if (HasAnyToken(selfNorm, NonWalkableObstacleTokens))
                return false;
            if (IsExplicitWalkableDeckName(selfNorm))
                return true;
            if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) return true;

            bool sawWalkable = false;
            if (!ScanHierarchyNoObstacle(col.transform, ref sawWalkable, checkVisualLinks: true))
                return false;
            return sawWalkable;
        }

        /// <summary>
        /// True quando o collider pertence a um obstáculo sólido de cenário que NÃO pode servir de piso
        /// (nem em <c>SampleGroundY</c> nem em <see cref="IsWalkableSurfaceUnder"/>), evitando que inimigos
        /// e personagens subam em altares escalonados (<c>drive_prop_16</c>), rochas ou pedestais.
        /// </summary>
        public static bool IsSolidPropObstacleForGrounding(Collider col)
        {
            if (col == null || !col.enabled || col.isTrigger || col is TerrainCollider) return false;
            if (IsRealWalkableRampOrStairCollider(col)) return false;
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obstacleLayer > 0 && col.gameObject.layer == obstacleLayer) return true;
            string norm = SolidWorldPropColliders.NormalizePropName(col.gameObject.name);
            return HasSolidPropObstaclePrefix(norm);
        }

        /// <summary>
        /// O collider tem bounds altos (rampa, laje ou rocha em camadas: o AABB sobe até o ponto mais alto), mas a SUPERFÍCIE
        /// sob a cápsula está a no máximo um degrau do chão do herói e o ponto central não é paredão? Raios para baixo no
        /// centro e em 4 pontos do pé testam o collider real (estratos/ressaltos baixos deixam de ser parede invisível).
        /// Sem acerto algum (parede lateral, origem dentro do volume) ou qualquer acerto acima do degrau: continua bloqueando.
        /// </summary>
        public static bool IsWalkableSurfaceUnder(
            Collider col, Vector3 position, float groundY, float radius, float height, float maxStepUp)
        {
            if (col == null || IsSolidPropObstacleForGrounding(col)) return false;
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
        /// Retorna o primeiro collider sólido bloqueante na cápsula em <paramref name="position"/>,
        /// ou null se o ponto estiver livre (usado em diagnóstico de movimento travado e testes).
        /// </summary>
        public static Collider FindFirstBlockingColliderAt(
            Vector3 position, float groundY,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, params Transform[] ignore)
        {
            if (!IsFiniteXZ(position) || float.IsNaN(groundY) || float.IsInfinity(groundY))
                return null;
            float r = Mathf.Max(0.05f, radius);
            GetCapsulePoints(position, groundY, r, height, DefaultSkinMeters, out Vector3 bottom, out Vector3 top);
            int n = Physics.OverlapCapsuleNonAlloc(
                bottom, top, r, OverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = OverlapBuffer[i];
                if (ColliderBlocksStanding(col, groundY, maxStepUp, ignore) &&
                    !IsWalkableSurfaceUnder(col, position, groundY, r, height, maxStepUp))
                    return col;
            }
            return null;
        }

        private static readonly bool[] FromBlockingFlags = new bool[OverlapCapacity];
        private static readonly bool[] ToBlockingFlags = new bool[OverlapCapacity];

        private static bool IsFiniteXZ(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.z);

        /// <summary>
        /// Proxy contínuo de penetração XZ entre a cápsula (centro <paramref name="pt"/>, raio <paramref name="r"/>)
        /// e a AABB XZ de um collider sólido. 0 quando afastado; cresce continuamente ao encostar e ao entrar.
        /// </summary>
        private static float ComputeOverlapPenetrationXZ(Bounds b, Vector3 pt, float r)
        {
            float dxOut = pt.x < b.min.x ? b.min.x - pt.x : (pt.x > b.max.x ? pt.x - b.max.x : 0f);
            float dzOut = pt.z < b.min.z ? b.min.z - pt.z : (pt.z > b.max.z ? pt.z - b.max.z : 0f);
            if (dxOut > 0f || dzOut > 0f)
                return Mathf.Max(0f, r - Mathf.Sqrt(dxOut * dxOut + dzOut * dzOut));

            float toMinX = pt.x - b.min.x;
            float toMaxX = b.max.x - pt.x;
            float toMinZ = pt.z - b.min.z;
            float toMaxZ = b.max.z - pt.z;
            float faceMin = Mathf.Min(Mathf.Min(toMinX, toMaxX), Mathf.Min(toMinZ, toMaxZ));
            return r + Mathf.Max(0f, faceMin);
        }

        /// <summary>
        /// Verifica se o passo <paramref name="from"/> → <paramref name="to"/> cruza o plano central XZ
        /// associado à face mais próxima de <paramref name="from"/> em <paramref name="b"/> (impedindo
        /// atravessar da face de entrada para a face oposta durante escape de sobreposição).
        /// </summary>
        private static bool CrossesNearestFaceCenterPlaneXZ(Bounds b, Vector3 from, Vector3 to)
        {
            Vector3 c = b.center;
            float dxOut = from.x < b.min.x ? b.min.x - from.x : (from.x > b.max.x ? from.x - b.max.x : 0f);
            float dzOut = from.z < b.min.z ? b.min.z - from.z : (from.z > b.max.z ? from.z - b.max.z : 0f);

            bool checkX;
            bool checkZ;
            if (dxOut > 0f || dzOut > 0f)
            {
                checkX = dxOut >= dzOut - 1e-4f && dxOut > 1e-5f;
                checkZ = dzOut >= dxOut - 1e-4f && dzOut > 1e-5f;
            }
            else
            {
                float distX = Mathf.Min(from.x - b.min.x, b.max.x - from.x);
                float distZ = Mathf.Min(from.z - b.min.z, b.max.z - from.z);
                checkX = distX <= distZ + 1e-4f;
                checkZ = distZ <= distX + 1e-4f;
            }

            if (checkX && ((from.x < c.x - 1e-5f && to.x > c.x + 1e-5f) || (from.x > c.x + 1e-5f && to.x < c.x - 1e-5f)))
                return true;
            if (checkZ && ((from.z < c.z - 1e-5f && to.z > c.z + 1e-5f) || (from.z > c.z + 1e-5f && to.z < c.z - 1e-5f)))
                return true;
            return false;
        }

        /// <summary>
        /// Direção unitária XZ de saída mais curta de uma AABB: se fora da caixa, afasta do ponto mais próximo;
        /// se dentro, aponta para a face XZ mais próxima (determinístico em empates).
        /// </summary>
        private static Vector3 ComputeEscapeDirectionFromBoundsXZ(Bounds b, Vector3 pt)
        {
            float cx = Mathf.Clamp(pt.x, b.min.x, b.max.x);
            float cz = Mathf.Clamp(pt.z, b.min.z, b.max.z);
            float ox = pt.x - cx;
            float oz = pt.z - cz;
            float outSq = ox * ox + oz * oz;
            if (outSq > 1e-8f)
            {
                float inv = 1f / Mathf.Sqrt(outSq);
                return new Vector3(ox * inv, 0f, oz * inv);
            }

            float dMinX = pt.x - b.min.x;
            float dMaxX = b.max.x - pt.x;
            float dMinZ = pt.z - b.min.z;
            float dMaxZ = b.max.z - pt.z;
            float best = dMinX;
            Vector3 dir = Vector3.left;
            if (dMaxX < best) { best = dMaxX; dir = Vector3.right; }
            if (dMinZ < best) { best = dMinZ; dir = Vector3.back; }
            if (dMaxZ < best) { dir = Vector3.forward; }
            return dir;
        }

        /// <summary>
        /// Calcula a direção XZ ponderada de escape quando a cápsula já está sobrepondo 1 ou mais colliders sólidos.
        /// Retorna true apenas se houver sobreposição sólida real na posição informada.
        /// </summary>
        public static bool TryGetOverlapEscapeDirectionXZ(
            Vector3 position, float groundY, out Vector3 escapeDirXZ,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, params Transform[] ignore)
        {
            escapeDirXZ = Vector3.zero;
            if (!IsFiniteXZ(position) || float.IsNaN(groundY) || float.IsInfinity(groundY))
                return false;

            float r = Mathf.Max(0.05f, radius);
            GetCapsulePoints(position, groundY, r, height, DefaultSkinMeters, out Vector3 bottom, out Vector3 top);
            int n = Physics.OverlapCapsuleNonAlloc(
                bottom, top, r, OverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);

            int blockingCount = 0;
            Collider firstBlocking = null;
            Vector3 weightedSum = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Collider col = OverlapBuffer[i];
                if (!ColliderBlocksStanding(col, groundY, maxStepUp, ignore) ||
                    IsWalkableSurfaceUnder(col, position, groundY, r, height, maxStepUp))
                    continue;

                if (firstBlocking == null) firstBlocking = col;
                blockingCount++;
                Bounds b = col.bounds;
                float weight = Mathf.Max(0.05f, ComputeOverlapPenetrationXZ(b, position, r));
                weightedSum += ComputeEscapeDirectionFromBoundsXZ(b, position) * weight;
            }

            if (blockingCount == 0) return false;
            if (weightedSum.sqrMagnitude > 1e-6f)
            {
                escapeDirXZ = weightedSum.normalized;
                return true;
            }

            // Empate simétrico exato: afasta do primeiro collider bloqueante de modo determinístico ou usa +Z.
            Vector3 fallback = firstBlocking != null ? (position - firstBlocking.bounds.center) : Vector3.forward;
            fallback.y = 0f;
            escapeDirXZ = fallback.sqrMagnitude > 1e-6f ? fallback.normalized : Vector3.forward;
            return true;
        }

        private static bool IsNonConvexMeshCollider(Collider col) => col is MeshCollider mc && !mc.convex;

        /// <summary>
        /// Verifica se o passo <paramref name="from"/> → <paramref name="to"/> é bloqueado por obstáculo sólido.
        /// Passos maiores que <c>max(0.25, radius * 0.6)</c> executam sub-passos intermediários para evitar tunneling.
        /// Se a origem estiver livre, qualquer obstáculo no destino ou no trajeto bloqueia (comportamento padrão).
        /// Se o personagem JÁ estiver sobrepondo 1 ou mais colliders sólidos na origem (ex.: canto/quina entre
        /// rochas, cercas ou props do acampamento), permite escape se o passo NÃO entrar em nenhum collider novo,
        /// NÃO cruzar o plano central de um sólido convexo até a face oposta e reduzir a penetração (ou avançar
        /// ao longo da direção agregada de escape), evitando paralisia permanente em quinas e em MeshColliders não-convexos.
        /// </summary>
        public static bool IsMoveBlockedBySolid(
            Vector3 from, Vector3 to, float groundY,
            float radius = DefaultRadius, float height = DefaultHeight,
            float maxStepUp = DefaultMaxStepUpMeters, params Transform[] ignore)
        {
            if (!IsFiniteXZ(from) || !IsFiniteXZ(to) || float.IsNaN(groundY) || float.IsInfinity(groundY))
                return true;

            float r = Mathf.Max(0.05f, radius);
            float dxStep = to.x - from.x;
            float dzStep = to.z - from.z;
            float distXZ = Mathf.Sqrt(dxStep * dxStep + dzStep * dzStep);
            float maxProbeStep = Mathf.Max(0.25f, r * 0.6f);
            int steps = distXZ > maxProbeStep ? Mathf.Clamp(Mathf.CeilToInt(distXZ / maxProbeStep), 1, 6) : 1;

            GetCapsulePoints(to, groundY, r, height, DefaultSkinMeters, out Vector3 toBottom, out Vector3 toTop);
            int toN = Physics.OverlapCapsuleNonAlloc(
                toBottom, toTop, r, ToOverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);

            int toBlockingCount = 0;
            for (int i = 0; i < toN; i++)
            {
                Collider col = ToOverlapBuffer[i];
                bool blocks = ColliderBlocksStanding(col, groundY, maxStepUp, ignore) &&
                              !IsWalkableSurfaceUnder(col, to, groundY, r, height, maxStepUp);
                ToBlockingFlags[i] = blocks;
                if (blocks) toBlockingCount++;
            }
            if (toBlockingCount == 0 && steps <= 1) return false;

            GetCapsulePoints(from, groundY, r, height, DefaultSkinMeters, out Vector3 fromBottom, out Vector3 fromTop);
            int fromN = Physics.OverlapCapsuleNonAlloc(
                fromBottom, fromTop, r, OverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);

            int fromBlockingCount = 0;
            for (int i = 0; i < fromN; i++)
            {
                Collider col = OverlapBuffer[i];
                bool blocks = ColliderBlocksStanding(col, groundY, maxStepUp, ignore) &&
                              !IsWalkableSurfaceUnder(col, from, groundY, r, height, maxStepUp);
                FromBlockingFlags[i] = blocks;
                if (blocks) fromBlockingCount++;
            }

            // Anti-tunneling: testa sub-passos intermediários de from -> to (ignora s == 0 e s == steps).
            if (steps > 1)
            {
                for (int s = 1; s < steps; s++)
                {
                    float t = s / (float)steps;
                    Vector3 mid = new Vector3(from.x + dxStep * t, from.y, from.z + dzStep * t);
                    GetCapsulePoints(mid, groundY, r, height, DefaultSkinMeters, out Vector3 midBottom, out Vector3 midTop);
                    int midN = Physics.OverlapCapsuleNonAlloc(
                        midBottom, midTop, r, StepOverlapBuffer, ObstacleLayerMask, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < midN; i++)
                    {
                        Collider col = StepOverlapBuffer[i];
                        if (!ColliderBlocksStanding(col, groundY, maxStepUp, ignore) ||
                            IsWalkableSurfaceUnder(col, mid, groundY, r, height, maxStepUp))
                            continue;

                        bool wasBlockingFrom = false;
                        for (int j = 0; j < fromN; j++)
                        {
                            if (FromBlockingFlags[j] && OverlapBuffer[j] == col)
                            {
                                wasBlockingFrom = true;
                                break;
                            }
                        }
                        if (!wasBlockingFrom) return true;
                        if (toBlockingCount == 0 && !IsNonConvexMeshCollider(col) &&
                            CrossesNearestFaceCenterPlaneXZ(col.bounds, from, to))
                            return true;
                    }
                }
            }

            if (toBlockingCount == 0) return false;
            if (fromBlockingCount == 0) return true; // origem livre: não entra em obstáculo sólido

            // Todo obstáculo bloqueante no destino precisa já estar bloqueando na origem (nunca entra em collider novo).
            for (int i = 0; i < toN; i++)
            {
                if (!ToBlockingFlags[i]) continue;
                Collider col = ToOverlapBuffer[i];
                bool wasBlockingFrom = false;
                for (int j = 0; j < fromN; j++)
                {
                    if (FromBlockingFlags[j] && OverlapBuffer[j] == col)
                    {
                        wasBlockingFrom = true;
                        break;
                    }
                }
                if (!wasBlockingFrom) return true;
            }

            // Caso simples (1 collider sobreposto): não permite afundar; para sólidos convexos, bloqueia cruzar
            // o plano central até o lado oposto, mas libera saídas diagonais que reduzam a penetração (paredes finas longas).
            // Para MeshCollider não-convexo, ignora plano central e dot-product com bounds.center (o centro da AABB pode cair no vão aberto).
            if (fromBlockingCount == 1)
            {
                for (int j = 0; j < fromN; j++)
                {
                    if (!FromBlockingFlags[j]) continue;
                    Collider col = OverlapBuffer[j];
                    Bounds b = col.bounds;
                    float penFrom = ComputeOverlapPenetrationXZ(b, from, r);
                    float penTo = ComputeOverlapPenetrationXZ(b, to, r);
                    if (penTo > penFrom + 1e-4f) return true;

                    Vector3 c = b.center;
                    float fx = from.x - c.x, fz = from.z - c.z;
                    float tx = to.x - c.x, tz = to.z - c.z;
                    float dFrom2 = fx * fx + fz * fz;
                    float dTo2 = tx * tx + tz * tz;

                    if (IsNonConvexMeshCollider(col))
                        return !(penTo < penFrom - 1e-4f || dTo2 > dFrom2 + 1e-5f);

                    if (CrossesNearestFaceCenterPlaneXZ(b, from, to)) return true;
                    if (penTo < penFrom - 1e-4f) return false;
                    if (dxStep * (-fx) + dzStep * (-fz) > 1e-5f) return true;

                    return !(dTo2 > dFrom2 + 1e-5f);
                }
                return true;
            }

            // Caso de quina/pinça (2+ colliders sobrepostos): avalia o conjunto agregado sem exigir
            // afastamento simultâneo de todos os centros (que trava em quinas de 3 colliders ou pinças colineares).
            // Ignora plano central, distância ao centro e vetor de escape da AABB em MeshColliders não-convexos.
            float sumPenFrom = 0f;
            float sumPenTo = 0f;
            float sumDistFrom = 0f;
            float sumDistTo = 0f;
            int convexCount = 0;
            bool allFurtherFromCenter = true;
            bool anyCrossedCenter = false;
            Vector3 escapeSum = Vector3.zero;

            for (int j = 0; j < fromN; j++)
            {
                if (!FromBlockingFlags[j]) continue;
                Collider col = OverlapBuffer[j];
                Bounds b = col.bounds;
                float penFrom = ComputeOverlapPenetrationXZ(b, from, r);
                float penTo = ComputeOverlapPenetrationXZ(b, to, r);
                sumPenFrom += penFrom;
                sumPenTo += penTo;

                if (IsNonConvexMeshCollider(col)) continue;

                convexCount++;
                if (CrossesNearestFaceCenterPlaneXZ(b, from, to)) anyCrossedCenter = true;

                Vector3 c = b.center;
                float fx = from.x - c.x, fz = from.z - c.z;
                float tx = to.x - c.x, tz = to.z - c.z;
                float dFrom2 = fx * fx + fz * fz;
                float dTo2 = tx * tx + tz * tz;
                if (dTo2 <= dFrom2 + 1e-5f) allFurtherFromCenter = false;
                sumDistFrom += Mathf.Sqrt(dFrom2);
                sumDistTo += Mathf.Sqrt(dTo2);

                escapeSum += ComputeEscapeDirectionFromBoundsXZ(b, from) * Mathf.Max(0.05f, penFrom);
            }

            if (sumPenTo > sumPenFrom + 1e-4f) return true;
            if (anyCrossedCenter) return true;
            if (sumPenTo < sumPenFrom - 1e-4f) return false;
            if (convexCount > 0 && allFurtherFromCenter) return false;

            Vector3 stepXZ = new Vector3(dxStep, 0f, dzStep);
            float stepMag = stepXZ.magnitude;
            if (escapeSum.sqrMagnitude > 1e-6f)
            {
                if (stepMag > 1e-4f &&
                    Vector3.Dot(stepXZ / stepMag, escapeSum.normalized) > 0.15f &&
                    sumDistTo >= sumDistFrom - 1e-4f)
                    return false;
                return true;
            }

            return !(convexCount > 0 && sumDistTo > sumDistFrom + 1e-4f);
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
