using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Navigation
{
    public struct NavPoint
    {
        public float X, Y, Z;
        public int GridX, GridY;
        public NavPoint(float x, float y, float z, int gx, int gy) { X = x; Y = y; Z = z; GridX = gx; GridY = gy; }
    }

    /// <summary>
    /// Malha de navegação 100% de dados (sem bake de malha, sem tocar em material/cena):
    /// cada célula do grid do cenário é 1 (andável) ou 0 (bloqueada) + degrau de altura.
    /// Passar de uma célula para a vizinha só é permitido se as duas forem andáveis e a diferença de altura
    /// for &lt;= MaxStepDelta degraus (rampa/escada). Diagonais não cortam quinas.
    /// Herói (clique e WASD) e IA usam o mesmo grafo: ninguém pula de penhasco.
    /// Eixos: X = oeste→leste (gx), Y = norte→sul (gy); mundo Z = ((Height-1) - gy + 0,5) * TileSize.
    /// </summary>
    public sealed class WalkGridNavGraph
    {
        public readonly int Width;
        public readonly int Height;
        public readonly float TileSize;
        public readonly float StepMeters;
        public readonly float OriginX;
        public readonly float OriginZ;
        public int MaxStepDelta = 1;

        private readonly Func<int, int, bool> _walkable;
        private readonly Func<int, int, int> _elevation;
        private bool[] _propBlocked;

        private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public WalkGridNavGraph(int width, int height, float tileSize, float stepMeters,
            Func<int, int, bool> walkable, Func<int, int, int> elevationSteps,
            float originX = 0f, float originZ = 0f)
        {
            Width = width;
            Height = height;
            TileSize = tileSize;
            StepMeters = stepMeters;
            OriginX = originX;
            OriginZ = originZ;
            _walkable = walkable ?? ((x, y) => false);
            _elevation = elevationSteps ?? ((x, y) => 0);
        }

        public bool InBounds(int gx, int gy) => gx >= 0 && gy >= 0 && gx < Width && gy < Height;
        public bool IsTerrainWalkable(int gx, int gy) => InBounds(gx, gy) && _walkable(gx, gy);
        public bool IsPropBlocked(int gx, int gy) =>
            _propBlocked != null && InBounds(gx, gy) && _propBlocked[gy * Width + gx];
        public bool IsWalkable(int gx, int gy) => IsTerrainWalkable(gx, gy) && !IsPropBlocked(gx, gy);

        public void ClearPropBlocks()
        {
            if (_propBlocked == null) _propBlocked = new bool[Width * Height];
            else Array.Clear(_propBlocked, 0, _propBlocked.Length);
        }

        public void SetPropBlocked(int gx, int gy, bool blocked)
        {
            if (!InBounds(gx, gy)) return;
            if (_propBlocked == null) _propBlocked = new bool[Width * Height];
            _propBlocked[gy * Width + gx] = blocked;
        }
        public int Elevation(int gx, int gy) => InBounds(gx, gy) ? _elevation(gx, gy) : 0;

        public float CellCenterX(int gx) => OriginX + (gx + 0.5f) * TileSize;
        public float CellCenterZ(int gy) => OriginZ + ((Height - 1) - gy + 0.5f) * TileSize;
        public float CellWorldY(int gx, int gy) => Elevation(gx, gy) * StepMeters;

        public bool WorldToCell(float wx, float wz, out int gx, out int gy)
        {
            gx = (int)Math.Floor((wx - OriginX) / TileSize);
            gy = (Height - 1) - (int)Math.Floor((wz - OriginZ) / TileSize);
            return InBounds(gx, gy);
        }

        public NavPoint CellToPoint(int gx, int gy) => new NavPoint(CellCenterX(gx), CellWorldY(gx, gy), CellCenterZ(gy), gx, gy);

        /// <summary>Pode andar de A para B (vizinhas, inclusive diagonal) sem pular degrau maior que MaxStepDelta?</summary>
        public bool CanStep(int ax, int ay, int bx, int by) => CanStep(ax, ay, bx, by, false);

        /// <summary>
        /// <paramref name="terrainOnly"/> = ignora o bloqueio de props da célula (só terreno + degrau). Usado no movimento
        /// contínuo do herói: o prop físico já é testado pela cápsula (CharacterCollisionSweep), e a célula de 3,2 m
        /// inteira bloqueada por um prop pequeno virava PAREDE INVISÍVEL no campo aberto.
        /// </summary>
        public bool CanStep(int ax, int ay, int bx, int by, bool terrainOnly)
        {
            System.Func<int, int, bool> ok = terrainOnly ? (System.Func<int, int, bool>)IsTerrainWalkable : IsWalkable;
            if (!ok(ax, ay) || !ok(bx, by)) return false;
            if (Math.Abs(Elevation(ax, ay) - Elevation(bx, by)) > MaxStepDelta) return false;
            int dx = bx - ax, dy = by - ay;
            if (dx != 0 && dy != 0)
            {
                // Diagonal: as duas ortogonais também precisam ser passáveis (não corta quina de rocha/penhasco)
                if (!ok(ax + dx, ay) || !ok(ax, ay + dy)) return false;
                if (Math.Abs(Elevation(ax, ay) - Elevation(ax + dx, ay)) > MaxStepDelta) return false;
                if (Math.Abs(Elevation(ax, ay) - Elevation(ax, ay + dy)) > MaxStepDelta) return false;
                if (Math.Abs(Elevation(bx, by) - Elevation(ax + dx, ay)) > MaxStepDelta) return false;
                if (Math.Abs(Elevation(bx, by) - Elevation(ax, ay + dy)) > MaxStepDelta) return false;
            }
            return true;
        }

        /// <summary>Movimento contínuo de um ponto do mundo para outro (WASD/IA): mesma célula ou vizinha passável.</summary>
        public bool CanMoveWorld(float fromX, float fromZ, float toX, float toZ) => CanMoveWorld(fromX, fromZ, toX, toZ, false);

        /// <summary><paramref name="terrainOnly"/>: ver <see cref="CanStep(int,int,int,int,bool)"/>.</summary>
        public bool CanMoveWorld(float fromX, float fromZ, float toX, float toZ, bool terrainOnly)
        {
            if (!WorldToCell(fromX, fromZ, out int ax, out int ay)) return false;
            if (!WorldToCell(toX, toZ, out int bx, out int by)) return false;
            if (ax == bx && ay == by) return terrainOnly ? IsTerrainWalkable(bx, by) : IsWalkable(bx, by);
            if (Math.Abs(ax - bx) <= 1 && Math.Abs(ay - by) <= 1) return CanStep(ax, ay, bx, by, terrainOnly);
            return HasClearSegment(ax, ay, bx, by, terrainOnly);
        }

        public bool FindNearestWalkable(int gx, int gy, int maxRadius, out int nx, out int ny)
        {
            nx = gx; ny = gy;
            if (IsWalkable(gx, gy)) return true;
            for (int r = 1; r <= maxRadius; r++)
            {
                for (int x = gx - r; x <= gx + r; x++)
                for (int y = gy - r; y <= gy + r; y++)
                {
                    if (Math.Abs(x - gx) != r && Math.Abs(y - gy) != r) continue;
                    if (IsWalkable(x, y)) { nx = x; ny = y; return true; }
                }
            }
            return false;
        }

        /// <summary>
        /// Preenche máscara BFS com TODAS as células alcançáveis por <see cref="CanStep(int,int,int,int)"/> a partir de
        /// (<paramref name="startGx"/>, <paramref name="startGy"/>). Usado para garantir que spawns nunca caiam em ilhas isoladas ou precipícios.
        /// </summary>
        public bool[] ComputeReachableMask(int startGx, int startGy, int snapRadius = 3)
        {
            var mask = new bool[Width * Height];
            if (!FindNearestWalkable(startGx, startGy, snapRadius, out int sx, out int sy))
                return mask;

            var q = new Queue<int>(Width * Height / 2);
            int startIdx = sy * Width + sx;
            mask[startIdx] = true;
            q.Enqueue(startIdx);

            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int cx = cur % Width, cy = cur / Width;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], ny = cy + DY[k];
                    if (!InBounds(nx, ny)) continue;
                    int ni = ny * Width + nx;
                    if (mask[ni] || !CanStep(cx, cy, nx, ny)) continue;
                    mask[ni] = true;
                    q.Enqueue(ni);
                }
            }
            return mask;
        }

        public bool[] ComputeReachableMaskWorld(float wx, float wz, int snapRadius = 4)
        {
            if (!WorldToCell(wx, wz, out int gx, out int gy))
                return new bool[Width * Height];
            return ComputeReachableMask(gx, gy, snapRadius);
        }

        public bool FindNearestReachable(
            int gx,
            int gy,
            int maxRadius,
            bool[] reachableMask,
            Func<int, int, bool> extraAllowed,
            out int nx,
            out int ny)
        {
            nx = gx;
            ny = gy;
            bool IsCandidate(int cx, int cy)
            {
                if (!InBounds(cx, cy) || !IsWalkable(cx, cy)) return false;
                if (reachableMask != null && !reachableMask[cy * Width + cx]) return false;
                return extraAllowed == null || extraAllowed(cx, cy);
            }

            if (IsCandidate(gx, gy)) return true;
            for (int r = 1; r <= maxRadius; r++)
            {
                for (int x = gx - r; x <= gx + r; x++)
                for (int y = gy - r; y <= gy + r; y++)
                {
                    if (Math.Abs(x - gx) != r && Math.Abs(y - gy) != r) continue;
                    if (IsCandidate(x, y))
                    {
                        nx = x;
                        ny = y;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Linha reta célula a célula (supercover) em que cada passo respeita CanStep.</summary>
        public bool HasClearSegment(int ax, int ay, int bx, int by) => HasClearSegment(ax, ay, bx, by, false);

        public bool HasClearSegment(int ax, int ay, int bx, int by, bool terrainOnly)
        {
            int x = ax, y = ay;
            int dx = Math.Abs(bx - ax), dy = Math.Abs(by - ay);
            int sx = bx > ax ? 1 : -1, sy = by > ay ? 1 : -1;
            int err = dx - dy;
            int guard = (dx + dy) * 2 + 4;
            while ((x != bx || y != by) && guard-- > 0)
            {
                int e2 = 2 * err;
                int nx = x, ny = y;
                if (e2 > -dy) { err -= dy; nx += sx; }
                if (e2 < dx) { err += dx; ny += sy; }
                if (!CanStep(x, y, nx, ny, terrainOnly)) return false;
                x = nx; y = ny;
            }
            return x == bx && y == by;
        }

        /// <summary>A* 8-direções. Retorna a lista de células (incluindo início e fim) já suavizada por linha de visada.</summary>
        public bool FindPath(int sx, int sy, int tx, int ty, List<NavPoint> outPath, int maxExpanded = 8000)
        {
            outPath?.Clear();
            if (!IsWalkable(sx, sy) || !IsWalkable(tx, ty)) return false;
            if (sx == tx && sy == ty)
            {
                outPath?.Add(CellToPoint(tx, ty));
                return true;
            }

            int n = Width * Height;
            var g = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; came[i] = -1; }

            var open = new List<int>(256);
            var f = new float[n];
            int start = sy * Width + sx, goal = ty * Width + tx;
            g[start] = 0f;
            f[start] = Heuristic(sx, sy, tx, ty);
            open.Add(start);
            int expanded = 0;

            while (open.Count > 0 && expanded < maxExpanded)
            {
                int bestIdx = 0;
                for (int i = 1; i < open.Count; i++)
                    if (f[open[i]] < f[open[bestIdx]]) bestIdx = i;
                int cur = open[bestIdx];
                open.RemoveAt(bestIdx);
                if (cur == goal) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                expanded++;

                int cx = cur % Width, cy = cur / Width;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], ny = cy + DY[k];
                    if (!CanStep(cx, cy, nx, ny)) continue;
                    int ni = ny * Width + nx;
                    if (closed[ni]) continue;
                    float cost = g[cur] + (k < 4 ? 1f : 1.41421f) + Math.Abs(Elevation(nx, ny) - Elevation(cx, cy)) * 0.25f;
                    if (cost < g[ni])
                    {
                        g[ni] = cost;
                        came[ni] = cur;
                        f[ni] = cost + Heuristic(nx, ny, tx, ty);
                        open.Add(ni);
                    }
                }
            }

            if (came[goal] < 0) return false;

            var raw = new List<int>(64);
            for (int c = goal; c >= 0; c = (c == start ? -1 : came[c])) raw.Add(c);
            raw.Reverse();

            if (outPath == null) return true;
            // Suavização: mantém só os pontos necessários respeitando HasClearSegment
            int anchor = 0;
            outPath.Add(CellToPoint(raw[0] % Width, raw[0] / Width));
            for (int i = 2; i < raw.Count; i++)
            {
                int ax = raw[anchor] % Width, ay = raw[anchor] / Width;
                int bx = raw[i] % Width, by = raw[i] / Width;
                if (!HasClearSegment(ax, ay, bx, by))
                {
                    anchor = i - 1;
                    outPath.Add(CellToPoint(raw[anchor] % Width, raw[anchor] / Width));
                }
            }
            int last = raw[raw.Count - 1];
            outPath.Add(CellToPoint(last % Width, last / Width));
            return true;
        }

        public bool FindPathWorld(float fromX, float fromZ, float toX, float toZ, List<NavPoint> outPath, int snapRadius = 3)
        {
            outPath?.Clear();
            if (!WorldToCell(fromX, fromZ, out int sx, out int sy)) return false;
            if (!WorldToCell(toX, toZ, out int tx, out int ty)) return false;
            if (!FindNearestWalkable(sx, sy, snapRadius, out sx, out sy)) return false;
            if (!FindNearestWalkable(tx, ty, snapRadius, out tx, out ty)) return false;
            return FindPath(sx, sy, tx, ty, outPath);
        }

        private static float Heuristic(int ax, int ay, int bx, int by)
        {
            int dx = Math.Abs(ax - bx), dy = Math.Abs(ay - by);
            return (dx + dy) + (1.41421f - 2f) * Math.Min(dx, dy);
        }
    }
}
