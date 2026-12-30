using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Navigation
{
    /// <summary>Agente para separação/cerco: posição no chão (X,Z), raio do corpo e se pode ser empurrado.</summary>
    public struct SteerAgent
    {
        public float X, Z, Radius;
        public bool Movable;
        public SteerAgent(float x, float z, float radius, bool movable) { X = x; Z = z; Radius = radius; Movable = movable; }
    }

    /// <summary>Candidato ao aggro em bando (social aggro / "link" do FFXI).</summary>
    public struct SocialAggroCandidate
    {
        public float X, Z;
        public bool IsIdle;
        public SocialAggroCandidate(float x, float z, bool isIdle) { X = x; Z = z; IsIdle = isIdle; }
    }

    /// <summary>
    /// Movimento de inimigos sobre o grid 1/0 (WalkGridNavGraph), 100% lógica pura e determinística (sem UnityEngine):
    /// - Linha de visada no MUNDO (amostrada a &lt; 1 célula, cada passo validado por CanMoveWorld: nunca célula 0,
    ///   nunca degrau maior que MaxStepDelta, diagonal não corta quina) + string-pulling da rota do A*.
    /// - Aceleração/desaceleração (sem 0→máximo nem parada seca) e velocidade de chegada.
    /// - Separação (macia) e correção de sobreposição (dura) entre agentes; slots em anel ao redor do alvo.
    /// - Seleção do bando para aggro social, ponto de passeio do Idle e escalonamento do repath.
    /// </summary>
    public static class EnemyCrowdSteering
    {
        public const float TwoPi = (float)(Math.PI * 2.0);
        public const int MaxSurroundSlots = 8;
        private const float GoldenAngle = 2.39996323f;

        // ===================== Linha de visada / movimento validado no grid =====================

        /// <summary>
        /// Segmento reto (centro) andável no grid: amostras a 0,45 célula, cada par consecutivo validado por CanMoveWorld
        /// (mesma célula ou vizinha passável). Com clearance &gt; 0 também exige as duas paralelas a ±clearance
        /// (o corpo não raspa a quina da rocha).
        /// </summary>
        public static bool HasWorldLineOfSight(WalkGridNavGraph nav, float ax, float az, float bx, float bz, float clearance = 0f)
        {
            if (nav == null) return false;
            if (!SegmentClear(nav, ax, az, bx, bz)) return false;
            if (clearance <= 0f) return true;
            float dx = bx - ax, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) return true;
            float nx = -dz / len * clearance, nz = dx / len * clearance;
            return SegmentClear(nav, ax + nx, az + nz, bx + nx, bz + nz)
                && SegmentClear(nav, ax - nx, az - nz, bx - nx, bz - nz);
        }

        /// <summary>
        /// Versao consciente de props/bloqueios transitorios: alem do segmento central + paralelas a +-clearance,
        /// exige ao longo do segmento que nenhuma celula (exceto a inicial, se ela mesma estiver marcada) esteja em
        /// <paramref name="extraBlocked"/> e que <c>nav.GetPropClearance(cx, cy) &gt;= clearance * 0.6f</c>.
        /// </summary>
        public static bool HasWorldLineOfSight(WalkGridNavGraph nav, float ax, float az, float bx, float bz,
            float clearance, Func<int, int, bool> extraBlocked)
        {
            if (!HasWorldLineOfSight(nav, ax, az, bx, bz, clearance)) return false;
            if (!nav.WorldToCell(ax, az, out int startCx, out int startCy)) return false;

            float minClearance = clearance > 0f ? clearance * 0.6f : 0f;
            float dx = bx - ax, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            float step = Math.Max(0.05f, nav.TileSize * 0.45f);
            int n = len < 1e-4f ? 0 : Math.Max(1, (int)Math.Ceiling(len / step));
            int prevCx = int.MinValue, prevCy = int.MinValue;
            for (int i = 0; i <= n; i++)
            {
                float t = n == 0 ? 0f : (float)i / n;
                float qx = ax + dx * t, qz = az + dz * t;
                if (!nav.WorldToCell(qx, qz, out int cx, out int cy)) return false;
                if (cx == prevCx && cy == prevCy) continue;
                prevCx = cx; prevCy = cy;

                if (!(cx == startCx && cy == startCy) && extraBlocked != null && extraBlocked(cx, cy))
                    return false;
                if (minClearance > 0f && nav.GetPropClearance(cx, cy) < minClearance)
                    return false;
            }
            return true;
        }

        private static bool SegmentClear(WalkGridNavGraph nav, float ax, float az, float bx, float bz)
        {
            if (!nav.WorldToCell(ax, az, out int cx, out int cy) || !nav.IsWalkable(cx, cy)) return false;
            float dx = bx - ax, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            float step = Math.Max(0.05f, nav.TileSize * 0.45f);
            int n = Math.Max(1, (int)Math.Ceiling(len / step));
            float px = ax, pz = az;
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n;
                float qx = ax + dx * t, qz = az + dz * t;
                if (!nav.CanMoveWorld(px, pz, qx, qz)) return false;
                px = qx; pz = qz;
            }
            return true;
        }

        /// <summary>
        /// Move (dx,dz) a partir de (x,z) só por chão andável. Se o passo inteiro bater, tenta deslizar só em X ou só em Z
        /// (desliza na parede em vez de travar). Se a origem já estiver fora de célula andável (ex.: spawn encostado em
        /// prop/parede), permite o passo que entra numa célula andável para escapar sem travar no lugar.
        /// Retorna false se nada for possível (fica onde está).
        /// </summary>
        public static bool TryMoveOnGrid(WalkGridNavGraph nav, float x, float z, float dx, float dz, out float nx, out float nz)
        {
            nx = x; nz = z;
            if (nav == null) return false;
            if (dx * dx + dz * dz < 1e-12f) return false;

            bool startWalkable = nav.WorldToCell(x, z, out int scx, out int scy) && nav.IsWalkable(scx, scy);
            if (!startWalkable)
            {
                // Origem bloqueada (spawn/empurrão em célula 0): permite escapar para qualquer célula andável ou aproximar-se dela.
                if (nav.WorldToCell(x + dx, z + dz, out int tcx, out int tcy) && nav.IsWalkable(tcx, tcy))
                { nx = x + dx; nz = z + dz; return true; }
                bool prefX = Math.Abs(dx) >= Math.Abs(dz);
                for (int k = 0; k < 2; k++)
                {
                    bool useX = (k == 0) == prefX;
                    float sx = useX ? dx : 0f, sz = useX ? 0f : dz;
                    if (sx * sx + sz * sz < 1e-10f) continue;
                    if (nav.WorldToCell(x + sx, z + sz, out int sxc, out int syc) && nav.IsWalkable(sxc, syc))
                    { nx = x + sx; nz = z + sz; return true; }
                }
                if (FindNearestWalkableWorld(nav, x, z, 5, out float ex, out float ez)
                    && nav.WorldToCell(ex, ez, out int ecx, out int ecy) && nav.IsWalkable(ecx, ecy))
                {
                    float oldD2 = (x - ex) * (x - ex) + (z - ez) * (z - ez);
                    // Compara com a célula andável mais próxima da NOVA posição: em empates (ex.: esquerda/direita
                    // equidistantes) qualquer direção que aproxime de uma célula andável real é válida.
                    if (FindNearestWalkableWorld(nav, x + dx, z + dz, 5, out float fx, out float fz)
                        && nav.WorldToCell(fx, fz, out int fcx, out int fcy) && nav.IsWalkable(fcx, fcy))
                    {
                        float newD2 = (x + dx - fx) * (x + dx - fx) + (z + dz - fz) * (z + dz - fz);
                        if (newD2 < oldD2 - 1e-4f) { nx = x + dx; nz = z + dz; return true; }
                    }
                }
                return false;
            }

            if (SegmentClear(nav, x, z, x + dx, z + dz)) { nx = x + dx; nz = z + dz; return true; }
            bool preferX = Math.Abs(dx) >= Math.Abs(dz);
            for (int k = 0; k < 2; k++)
            {
                bool useX = (k == 0) == preferX;
                float sx = useX ? dx : 0f, sz = useX ? 0f : dz;
                if (sx * sx + sz * sz < 1e-10f) continue;
                if (SegmentClear(nav, x, z, x + sx, z + sz)) { nx = x + sx; nz = z + sz; return true; }
            }
            return false;
        }

        /// <summary>
        /// Encontra o centro da célula andável mais próxima de (x,z) até `maxCellRadius` células.
        /// Garante que nenhum General ou monstro nasça/fique preso em célula bloqueada.
        /// </summary>
        public static bool FindNearestWalkableWorld(WalkGridNavGraph nav, float x, float z, int maxCellRadius, out float wx, out float wz)
        {
            wx = x; wz = z;
            if (nav == null || nav.Width <= 0 || nav.Height <= 0 || nav.TileSize <= 0f) return false;
            bool inBounds = nav.WorldToCell(x, z, out int gx, out int gy);
            if (inBounds && nav.IsWalkable(gx, gy))
            {
                wx = x; wz = z;
                return true;
            }
            if (gx < 0) gx = 0; else if (gx >= nav.Width) gx = nav.Width - 1;
            if (gy < 0) gy = 0; else if (gy >= nav.Height) gy = nav.Height - 1;
            if (!inBounds && nav.IsWalkable(gx, gy))
            {
                wx = nav.CellCenterX(gx);
                wz = nav.CellCenterZ(gy);
                return true;
            }
            float bestD2 = float.MaxValue;
            bool found = false;
            int rad = Math.Max(1, maxCellRadius);
            for (int r = 1; r <= rad && !found; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    int cx = gx + dx, cy = gy + dy;
                    if (cx < 0 || cx >= nav.Width || cy < 0 || cy >= nav.Height) continue;
                    if (!nav.IsWalkable(cx, cy)) continue;
                    float cxw = nav.CellCenterX(cx), czw = nav.CellCenterZ(cy);
                    float d2 = (cxw - x) * (cxw - x) + (czw - z) * (czw - z);
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        wx = cxw; wz = czw;
                        found = true;
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// Busca nos aneis 1..4 ao redor de (x,z) a melhor celula andavel e livre fisicamente para desentalar um agente
        /// de raio <paramref name="agentRadius"/>. Prioriza celulas com <c>GetPropClearance &gt;= agentRadius * 0.7f</c>
        /// (caindo para qualquer celula andavel caso nenhuma tenha folga suficiente) e favorece trajetoria desobstruida
        /// mantendo continuidade em direcao a (<paramref name="goalX"/>, <paramref name="goalZ"/>).
        /// </summary>
        public static bool TryFindBestEscapePointWorld(WalkGridNavGraph nav, float x, float z, float agentRadius,
            Func<float, float, bool> isPhysicallyBlocked, float goalX, float goalZ, out float wx, out float wz)
        {
            wx = x; wz = z;
            if (nav == null || nav.Width <= 0 || nav.Height <= 0 || nav.TileSize <= 0f) return false;
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z)) return false;

            bool inBounds = nav.WorldToCell(x, z, out int gx, out int gy);
            bool startWalkable = inBounds && nav.IsWalkable(gx, gy);
            if (gx < 0) gx = 0; else if (gx >= nav.Width) gx = nav.Width - 1;
            if (gy < 0) gy = 0; else if (gy >= nav.Height) gy = nav.Height - 1;

            float safeRadius = float.IsNaN(agentRadius) || float.IsInfinity(agentRadius) || agentRadius < 0f ? 0f : agentRadius;
            float minClearance = safeRadius * 0.7f;

            bool hasGoal = !float.IsNaN(goalX) && !float.IsInfinity(goalX) && !float.IsNaN(goalZ) && !float.IsInfinity(goalZ);
            float gdx = hasGoal ? goalX - x : 0f;
            float gdz = hasGoal ? goalZ - z : 0f;
            float gLen = (float)Math.Sqrt(gdx * gdx + gdz * gdz);
            if (gLen > 1e-4f) { gdx /= gLen; gdz /= gLen; }
            else { gdx = 0f; gdz = 0f; }

            bool foundClear = false;
            float bestClearScore = float.MaxValue;
            float bestClearX = x, bestClearZ = z;

            bool foundFallback = false;
            float bestFallbackScore = float.MaxValue;
            float bestFallbackX = x, bestFallbackZ = z;

            float capMax = Math.Max(nav.TileSize * 2f, safeRadius * 2f);
            int minRing = inBounds ? 1 : 0;

            for (int r = minRing; r <= 4; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (r > 0 && Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    int cx = gx + dx, cy = gy + dy;
                    if (cx < 0 || cx >= nav.Width || cy < 0 || cy >= nav.Height) continue;
                    if (!nav.IsWalkable(cx, cy)) continue;

                    float cxw = nav.CellCenterX(cx), czw = nav.CellCenterZ(cy);
                    if (isPhysicallyBlocked != null && isPhysicallyBlocked(cxw, czw)) continue;
                    if (startWalkable && !HasWorldLineOfSight(nav, x, z, cxw, czw, 0f)) continue;

                    float cdx = cxw - x, cdz = czw - z;
                    float dist = (float)Math.Sqrt(cdx * cdx + cdz * cdz);
                    float align = dist > 1e-4f ? (cdx * gdx + cdz * gdz) / dist : 0f;

                    bool midBlocked = isPhysicallyBlocked != null && isPhysicallyBlocked((x + cxw) * 0.5f, (z + czw) * 0.5f);
                    float rawClear = nav.GetPropClearance(cx, cy);
                    bool meetsClearance = minClearance <= 0f || rawClear >= minClearance;

                    float cappedClear = float.IsInfinity(rawClear) || float.IsNaN(rawClear)
                        ? capMax
                        : Math.Max(0f, Math.Min(rawClear, capMax));

                    int openNeighbors = 0;
                    if (cx + 1 < nav.Width && nav.IsWalkable(cx + 1, cy)) openNeighbors++;
                    if (cx - 1 >= 0 && nav.IsWalkable(cx - 1, cy)) openNeighbors++;
                    if (cy + 1 < nav.Height && nav.IsWalkable(cx, cy + 1)) openNeighbors++;
                    if (cy - 1 >= 0 && nav.IsWalkable(cx, cy - 1)) openNeighbors++;

                    float score = dist
                        + (midBlocked ? 8.0f * nav.TileSize : 0f)
                        - align * (0.45f * nav.TileSize)
                        - cappedClear * 0.35f
                        - openNeighbors * 0.08f;

                    if (meetsClearance)
                    {
                        if (!foundClear || score < bestClearScore)
                        {
                            foundClear = true;
                            bestClearScore = score;
                            bestClearX = cxw;
                            bestClearZ = czw;
                        }
                    }
                    else
                    {
                        if (!foundFallback || score < bestFallbackScore)
                        {
                            foundFallback = true;
                            bestFallbackScore = score;
                            bestFallbackX = cxw;
                            bestFallbackZ = czw;
                        }
                    }
                }
            }

            if (foundClear)
            {
                wx = bestClearX;
                wz = bestClearZ;
                return true;
            }
            if (foundFallback)
            {
                wx = bestFallbackX;
                wz = bestFallbackZ;
                return true;
            }
            return false;
        }

        // ===================== String-pulling =====================

        /// <summary>
        /// Índice do waypoint mais distante (entre fromIdx e fromIdx+maxLookahead) visível em linha reta a partir de (px,pz).
        /// Se nenhum à frente for visível, devolve fromIdx (segue o waypoint atual, como antes). Com useGoalForLast,
        /// o último ponto é o objetivo vivo (goalX, goalZ) em vez do centro da célula.
        /// </summary>
        public static int FurthestVisibleIndex(WalkGridNavGraph nav, float px, float pz, IReadOnlyList<NavPoint> path, int fromIdx,
            int maxLookahead, float clearance, bool useGoalForLast = false, float goalX = 0f, float goalZ = 0f)
        {
            if (nav == null || path == null || path.Count == 0) return fromIdx;
            if (fromIdx < 0) fromIdx = 0;
            if (fromIdx >= path.Count) return fromIdx;
            int end = Math.Min(path.Count - 1, fromIdx + Math.Max(0, maxLookahead));
            for (int i = end; i > fromIdx; i--)
            {
                bool last = i == path.Count - 1;
                float wx = last && useGoalForLast ? goalX : path[i].X;
                float wz = last && useGoalForLast ? goalZ : path[i].Z;
                if (HasWorldLineOfSight(nav, px, pz, wx, wz, clearance)) return i;
            }
            return fromIdx;
        }

        /// <summary>
        /// Versao de <see cref="FurthestVisibleIndex"/> consciente de props/bloqueios transitorios (<paramref name="extraBlocked"/>).
        /// </summary>
        public static int FurthestVisibleIndex(WalkGridNavGraph nav, float px, float pz, IReadOnlyList<NavPoint> path, int fromIdx,
            int maxLookahead, float clearance, Func<int, int, bool> extraBlocked, bool useGoalForLast = false, float goalX = 0f, float goalZ = 0f)
        {
            if (nav == null || path == null || path.Count == 0) return fromIdx;
            if (fromIdx < 0) fromIdx = 0;
            if (fromIdx >= path.Count) return fromIdx;
            int end = Math.Min(path.Count - 1, fromIdx + Math.Max(0, maxLookahead));
            for (int i = end; i > fromIdx; i--)
            {
                bool last = i == path.Count - 1;
                float wx = last && useGoalForLast ? goalX : path[i].X;
                float wz = last && useGoalForLast ? goalZ : path[i].Z;
                if (HasWorldLineOfSight(nav, px, pz, wx, wz, clearance, extraBlocked)) return i;
            }
            return fromIdx;
        }

        /// <summary>
        /// String-pulling guloso: a partir de (startX,startZ), pula para o waypoint mais distante visível, repetidamente.
        /// Cada trecho do resultado tem linha de visada no grid (nunca atravessa célula 0 nem penhasco).
        /// outPath recebe só os cantos necessários (sem o ponto inicial).
        /// </summary>
        public static void StringPull(WalkGridNavGraph nav, float startX, float startZ, IReadOnlyList<NavPoint> path,
            List<NavPoint> outPath, float clearance = 0f)
        {
            outPath.Clear();
            if (path == null || path.Count == 0) return;
            float ax = startX, az = startZ;
            int idx = 0;
            int guard = path.Count + 2;
            while (idx < path.Count && guard-- > 0)
            {
                int next = FurthestVisibleIndex(nav, ax, az, path, idx, path.Count, clearance);
                var p = path[next];
                outPath.Add(p);
                ax = p.X; az = p.Z;
                idx = next + 1;
            }
        }

        // ===================== Aceleração / chegada =====================

        /// <summary>Velocidade máxima que ainda permite parar em `distToStop` com a desaceleração dada (v = √(2·a·d)).</summary>
        public static float ArrivalSpeed(float maxSpeed, float distToStop, float decel)
        {
            if (distToStop <= 0f) return 0f;
            return Math.Min(maxSpeed, (float)Math.Sqrt(2f * decel * distToStop));
        }

        /// <summary>
        /// Leva a velocidade (vx,vz) até a desejada com taxa limitada: `accel` quando acelera ou vira,
        /// `decel` quando a desejada é menor (frenagem). Nunca passa do alvo.
        /// </summary>
        public static void Accelerate(ref float vx, ref float vz, float desiredX, float desiredZ, float accel, float decel, float dt)
        {
            if (dt <= 0f) return;
            float cur2 = vx * vx + vz * vz;
            float des2 = desiredX * desiredX + desiredZ * desiredZ;
            float rate = des2 < cur2 ? decel : accel;
            float ddx = desiredX - vx, ddz = desiredZ - vz;
            float d = (float)Math.Sqrt(ddx * ddx + ddz * ddz);
            float maxDelta = rate * dt;
            if (d <= maxDelta || d < 1e-6f) { vx = desiredX; vz = desiredZ; return; }
            vx += ddx / d * maxDelta;
            vz += ddz / d * maxDelta;
        }

        // ===================== Separação =====================

        /// <summary>
        /// Empurrão macio de separação para o agente `self` (soma ponderada dos vizinhos a menos de rA+rB+margin).
        /// Resultado com magnitude ≤ 1 (multiplique pela velocidade). Agentes coincidentes usam direção determinística.
        /// </summary>
        public static void SeparationPush(int self, IReadOnlyList<SteerAgent> agents, float margin, out float sx, out float sz)
        {
            sx = 0f; sz = 0f;
            if (agents == null || self < 0 || self >= agents.Count) return;
            var a = agents[self];
            for (int j = 0; j < agents.Count; j++)
            {
                if (j == self) continue;
                var b = agents[j];
                float range = a.Radius + b.Radius + margin;
                if (range <= 0f) continue;
                float dx = a.X - b.X, dz = a.Z - b.Z;
                float d2 = dx * dx + dz * dz;
                if (d2 >= range * range) continue;
                float d = (float)Math.Sqrt(d2);
                float ux, uz;
                if (d < 1e-4f) CoincidentDirection(self, j, out ux, out uz);
                else { ux = dx / d; uz = dz / d; }
                float w = (range - d) / range;
                sx += ux * w; sz += uz * w;
            }
            float m = (float)Math.Sqrt(sx * sx + sz * sz);
            if (m > 1f) { sx /= m; sz /= m; }
        }

        /// <summary>
        /// Correção dura de sobreposição (nenhum fica dentro do outro): para cada par que se invade, separa pela
        /// penetração — metade para cada se os dois forem móveis, tudo para o móvel se o outro for fixo.
        /// Cada correção é limitada a maxPerAgent. A aplicação no grid (TryMoveOnGrid) fica com quem chama.
        /// </summary>
        public static void ComputeOverlapCorrections(IReadOnlyList<SteerAgent> agents, float[] outDx, float[] outDz, float maxPerAgent)
        {
            int n = agents.Count;
            for (int i = 0; i < n; i++) { outDx[i] = 0f; outDz[i] = 0f; }
            for (int i = 0; i < n; i++)
            {
                var a = agents[i];
                for (int j = i + 1; j < n; j++)
                {
                    var b = agents[j];
                    if (!a.Movable && !b.Movable) continue;
                    float minD = a.Radius + b.Radius;
                    float dx = a.X - b.X, dz = a.Z - b.Z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= minD * minD) continue;
                    float d = (float)Math.Sqrt(d2);
                    float ux, uz;
                    if (d < 1e-4f) CoincidentDirection(i, j, out ux, out uz);
                    else { ux = dx / d; uz = dz / d; }
                    float pen = minD - d;
                    float shareA = a.Movable && b.Movable ? 0.5f : (a.Movable ? 1f : 0f);
                    float shareB = a.Movable && b.Movable ? 0.5f : (b.Movable ? 1f : 0f);
                    outDx[i] += ux * pen * shareA; outDz[i] += uz * pen * shareA;
                    outDx[j] -= ux * pen * shareB; outDz[j] -= uz * pen * shareB;
                }
            }
            if (maxPerAgent <= 0f) return;
            for (int i = 0; i < n; i++)
            {
                float m = (float)Math.Sqrt(outDx[i] * outDx[i] + outDz[i] * outDz[i]);
                if (m > maxPerAgent) { outDx[i] *= maxPerAgent / m; outDz[i] *= maxPerAgent / m; }
            }
        }

        /// <summary>Direção determinística para separar dois agentes no MESMO ponto (i recebe +u, j recebe −u).</summary>
        public static void CoincidentDirection(int i, int j, out float ux, out float uz)
        {
            int lo = Math.Min(i, j), hi = Math.Max(i, j);
            float ang = (lo * 7 + hi * 13 + 1) * GoldenAngle;
            ux = (float)Math.Cos(ang); uz = (float)Math.Sin(ang);
            if (i > j) { ux = -ux; uz = -uz; }
        }

        // ===================== Cerco (slots ao redor do alvo) =====================

        /// <summary>Ângulo (rad) do slot k de n, distribuídos igualmente; o slot 0 fica em baseAngle.</summary>
        public static float SlotAngle(float baseAngle, int k, int n)
        {
            if (n <= 1) return baseAngle;
            return WrapAngle(baseAngle + k * (TwoPi / n));
        }

        public static float WrapAngle(float a)
        {
            while (a > Math.PI) a -= TwoPi;
            while (a < -Math.PI) a += TwoPi;
            return a;
        }

        /// <summary>
        /// Posição de um slot no anel validada no grid: célula andável e linha reta andável a partir do alvo
        /// (o slot nunca fica do outro lado de um penhasco/parede). Tenta o ângulo e ±0,4/±0,8/±1,2/±1,6 rad.
        /// </summary>
        public static bool TryResolveSlot(WalkGridNavGraph nav, float tx, float tz, float angle, float ring, float clearance,
            out float sx, out float sz)
        {
            return TryResolveSlot(nav, tx, tz, angle, ring, clearance, null, out sx, out sz);
        }

        /// <summary>
        /// Posicao de um slot no anel validada no grid e fisicamente: celula andavel, linha reta andavel a partir do
        /// alvo e livre de bloqueios fisicos no ponto candidato e no ponto medio (nao spawna atras de um prop 3D).
        /// </summary>
        public static bool TryResolveSlot(WalkGridNavGraph nav, float tx, float tz, float angle, float ring, float clearance,
            Func<float, float, bool> isPointPhysicallyBlocked, out float sx, out float sz)
        {
            sx = tx; sz = tz;
            if (nav == null) return false;
            for (int t = 0; t < 9; t++)
            {
                float off = t == 0 ? 0f : ((t + 1) / 2) * 0.4f * (t % 2 == 1 ? 1f : -1f);
                float a = angle + off;
                float x = tx + (float)Math.Cos(a) * ring, z = tz + (float)Math.Sin(a) * ring;
                if (!nav.WorldToCell(x, z, out int gx, out int gy) || !nav.IsWalkable(gx, gy)) continue;
                if (!HasWorldLineOfSight(nav, tx, tz, x, z, clearance)) continue;
                if (isPointPhysicallyBlocked != null
                    && (isPointPhysicallyBlocked(x, z) || isPointPhysicallyBlocked((tx + x) * 0.5f, (tz + z) * 0.5f)))
                    continue;
                sx = x; sz = z;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Distribui `count` atacantes em slots ao redor do alvo (tx,tz). O anel (slot 0 em baseAngle) é FIXO enquanto o
        /// grupo não muda — quem chama guarda baseAngle (ex.: rumo do mais próximo quando o grupo se formou), senão o
        /// anel giraria atrás dos próprios monstros. Os mais próximos escolhem primeiro o slot de menor diferença angular,
        /// com preferência pelo slot anterior (prevSlot, se o número de slots não mudou) para não ficar trocando.
        /// Saídas: slotIdx[i] (−1 = sem slot), slotAngle[i]. Retorna o número de slots (n).
        /// Determinístico (empates por índice).
        /// </summary>
        public static int AssignSurroundSlots(float tx, float tz, IReadOnlyList<float> ax, IReadOnlyList<float> az, int count,
            float baseAngle, int[] prevSlot, int prevSlotCount, int[] slotIdx, float[] slotAngle)
        {
            if (count <= 0) return 0;
            int n = Math.Min(Math.Max(count, 1), MaxSurroundSlots);

            var order = new int[count];
            var dist = new float[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
                float dx = ax[i] - tx, dz = az[i] - tz;
                dist[i] = dx * dx + dz * dz;
                slotIdx[i] = -1;
                slotAngle[i] = (float)Math.Atan2(dz, dx);
            }
            Array.Sort(order, (p, q) => dist[p] != dist[q] ? dist[p].CompareTo(dist[q]) : p.CompareTo(q));

            var taken = new bool[n];
            for (int oi = 0; oi < count; oi++)
            {
                int i = order[oi];
                float bearing = (float)Math.Atan2(az[i] - tz, ax[i] - tx);
                int best = -1;
                float bestCost = float.MaxValue;
                for (int k = 0; k < n; k++)
                {
                    if (taken[k]) continue;
                    float cost = Math.Abs(WrapAngle(SlotAngle(baseAngle, k, n) - bearing));
                    if (prevSlot != null && prevSlotCount == n && prevSlot[i] == k) cost -= 0.6f;
                    if (cost < bestCost) { bestCost = cost; best = k; }
                }
                if (best < 0) continue; // mais atacantes que slots: este persegue o alvo direto
                taken[best] = true;
                slotIdx[i] = best;
                slotAngle[i] = SlotAngle(baseAngle, best, n);
            }
            return n;
        }

        /// <summary>Rumo (rad) do atacante mais próximo do alvo (empate por índice): âncora do anel quando o grupo se forma.</summary>
        public static float ClosestBearing(float tx, float tz, IReadOnlyList<float> ax, IReadOnlyList<float> az, int count)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float dx = ax[i] - tx, dz = az[i] - tz;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return count > 0 ? (float)Math.Atan2(az[best] - tz, ax[best] - tx) : 0f;
        }

        /// <summary>
        /// Direção (normalizada) para "dar a volta" no alvo pelo anel até o slot, em vez de cortar por cima dele:
        /// componente tangencial no sentido mais curto + correção radial para manter o raio do anel.
        /// </summary>
        public static void RingStrafeDirection(float tx, float tz, float px, float pz, float slotX, float slotZ, float ring,
            out float dx, out float dz)
        {
            float rx = px - tx, rz = pz - tz;
            float dc = (float)Math.Sqrt(rx * rx + rz * rz);
            float toSx = slotX - px, toSz = slotZ - pz;
            float toS = (float)Math.Sqrt(toSx * toSx + toSz * toSz);
            if (dc < 0.05f)
            {
                if (toS < 1e-5f) { dx = 0f; dz = 0f; return; }
                dx = toSx / toS; dz = toSz / toS; return;
            }
            float thC = (float)Math.Atan2(rz, rx);
            float thS = (float)Math.Atan2(slotZ - tz, slotX - tx);
            float delta = WrapAngle(thS - thC);
            if (Math.Abs(delta) < 0.25f)
            {
                if (toS < 1e-5f) { dx = 0f; dz = 0f; return; }
                dx = toSx / toS; dz = toSz / toS; return;
            }
            float ux = rx / dc, uz = rz / dc;
            float sign = delta > 0f ? 1f : -1f;
            float tanX = -uz * sign, tanZ = ux * sign;
            float radial = Math.Max(-1f, Math.Min(1f, ring - dc));
            float wT = Math.Min(1f, Math.Abs(delta) * 2f);
            dx = tanX * wT + ux * radial;
            dz = tanZ * wT + uz * radial;
            float m = (float)Math.Sqrt(dx * dx + dz * dz);
            if (m < 1e-5f) { dx = 0f; dz = 0f; return; }
            dx /= m; dz /= m;
        }

        // ===================== Aggro em bando =====================

        /// <summary>
        /// Vizinhos que entram junto quando o inimigo `caller` dá aggro: Idle, a até `radius` metros de quem puxou
        /// e com caminho andável até o alvo (hasPathToTarget). Ordem por distância (empate por índice), no máximo maxJoiners.
        /// Quem entra pelo bando NÃO puxa outros (sem trem infinito pelo mapa).
        /// </summary>
        public static int SelectSocialAggroJoiners(int caller, IReadOnlyList<SocialAggroCandidate> candidates, float radius,
            Func<int, bool> hasPathToTarget, List<int> outIdx, int maxJoiners)
        {
            outIdx.Clear();
            if (candidates == null || caller < 0 || caller >= candidates.Count || maxJoiners <= 0) return 0;
            var c = candidates[caller];
            float r2 = radius * radius;
            var near = new List<int>();
            var d2s = new List<float>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (i == caller || !candidates[i].IsIdle) continue;
                float dx = candidates[i].X - c.X, dz = candidates[i].Z - c.Z;
                float d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                near.Add(i); d2s.Add(d2);
            }
            var order = new int[near.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (p, q) => d2s[p] != d2s[q] ? d2s[p].CompareTo(d2s[q]) : near[p].CompareTo(near[q]));
            for (int oi = 0; oi < order.Length && outIdx.Count < maxJoiners; oi++)
            {
                int idx = near[order[oi]];
                if (hasPathToTarget != null && !hasPathToTarget(idx)) continue;
                outIdx.Add(idx);
            }
            return outIdx.Count;
        }

        // ===================== Idle vivo =====================

        /// <summary>
        /// Ponto de passeio em volta de casa: até `radius` de casa (e nunca além de 45% do leash), célula andável e
        /// linha reta andável a partir da posição atual (anda direto, sem A*). Determinístico pelo rng semeado.
        /// </summary>
        public static bool PickWanderPoint(WalkGridNavGraph nav, float homeX, float homeZ, float fromX, float fromZ,
            float radius, float leash, Random rng, float clearance, out float wx, out float wz)
        {
            wx = homeX; wz = homeZ;
            if (nav == null || rng == null) return false;
            float r = Math.Min(radius, leash * 0.45f);
            if (r <= 0.2f) return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float ang = (float)(rng.NextDouble() * TwoPi);
                float d = r * (float)Math.Sqrt(0.15 + 0.85 * rng.NextDouble());
                float x = homeX + (float)Math.Cos(ang) * d, z = homeZ + (float)Math.Sin(ang) * d;
                float mx = x - fromX, mz = z - fromZ;
                if (mx * mx + mz * mz < 0.36f) continue; // passo curto demais: não vale a caminhada
                if (!nav.WorldToCell(x, z, out int gx, out int gy) || !nav.IsWalkable(gx, gy)) continue;
                if (!HasWorldLineOfSight(nav, fromX, fromZ, x, z, clearance)) continue;
                wx = x; wz = z;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Próximo waypoint de patrulha circulando em torno do perímetro de raio `radius` centrado em (homeX, homeZ).
        /// Avança `~60°` no sentido `patrolDir` (+1 horário / -1 anti-horário); se houver obstáculo/penhasco num lado
        /// do círculo, testa raios levemente mais fechados ou inverte `patrolDir` para nunca travar em corredores.
        /// </summary>
        public static bool PickPerimeterPatrolPoint(
            WalkGridNavGraph nav,
            float homeX, float homeZ,
            float fromX, float fromZ,
            float radius, float leash,
            float currentAngleRad, ref int patrolDir,
            float clearance,
            out float wx, out float wz, out float nextAngleRad)
        {
            wx = homeX; wz = homeZ; nextAngleRad = currentAngleRad;
            if (nav == null) return false;
            if (patrolDir == 0) patrolDir = 1;
            float maxR = leash > 0f ? Math.Min(radius, leash * 0.45f) : radius;
            if (maxR <= 0.35f) return false;

            const float stepRad = 1.0471976f; // ~60° por trecho de perímetro (6 pontos no círculo)
            float[] radiusScales = { 1.0f, 0.72f, 0.48f };

            for (int pass = 0; pass < 2; pass++)
            {
                int dir = pass == 0 ? patrolDir : -patrolDir;
                for (int step = 1; step <= 5; step++)
                {
                    float ang = WrapAngle(currentAngleRad + dir * step * stepRad);
                    float ca = (float)Math.Cos(ang), sa = (float)Math.Sin(ang);
                    for (int ri = 0; ri < radiusScales.Length; ri++)
                    {
                        float r = maxR * radiusScales[ri];
                        float x = homeX + ca * r;
                        float z = homeZ + sa * r;
                        float mx = x - fromX, mz = z - fromZ;
                        if (mx * mx + mz * mz < 0.49f) continue; // ≥ 0,7 m para caminhada visível
                        if (!nav.WorldToCell(x, z, out int gx, out int gy) || !nav.IsWalkable(gx, gy)) continue;
                        bool los = HasWorldLineOfSight(nav, fromX, fromZ, x, z, clearance)
                                   || (clearance > 0f && HasWorldLineOfSight(nav, fromX, fromZ, x, z, clearance * 0.65f));
                        if (!los) continue;
                        patrolDir = dir;
                        nextAngleRad = ang;
                        wx = x; wz = z;
                        return true;
                    }
                }
            }
            return false;
        }

        // ===================== Performance =====================

        /// <summary>Hash estável (FNV-1a) — string.GetHashCode muda entre execuções; este não.</summary>
        public static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (s != null) for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
                return (int)(h & 0x7FFFFFFF);
            }
        }

        /// <summary>Atraso inicial do repath do agente i de n: espalha os A* ao longo do intervalo (nunca todos no mesmo frame).</summary>
        public static float StaggerOffset(int index, int count, float interval)
        {
            if (count <= 0 || interval <= 0f) return 0f;
            int k = ((index % count) + count) % count;
            return interval * (k + 0.5f) / count;
        }

        /// <summary>Reaproveita a rota se o objetivo mexeu menos que `threshold` metros desde o último A*.</summary>
        public static bool CanReusePath(float oldGoalX, float oldGoalZ, float goalX, float goalZ, float threshold)
        {
            float dx = goalX - oldGoalX, dz = goalZ - oldGoalZ;
            return dx * dx + dz * dz <= threshold * threshold;
        }
    }
}
