using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Grade do campo de batalha (células de <see cref="TileSize"/> m): bloqueio de terreno, ocupação por construções,
    /// validação de posicionamento (sem sobrepor, só em área vista) e caminho A* 8-direções com suavização por linha de visão.
    /// </summary>
    public sealed class SquadGrid
    {
        public const float TileSize = 2f;
        public readonly int Width;
        public readonly int Height;
        private readonly bool[] _terrainBlocked;
        private readonly int[] _occupant; // id da construção/recurso, 0 = livre
        private readonly byte[] _occupantCount; // quantidade de ocupantes sobre a célula (saturado em 255)
        private readonly Dictionary<int, FootprintBounds> _entityBounds = new Dictionary<int, FootprintBounds>();
        private Dictionary<int, List<int>> _tileOverlaps;

        private struct FootprintBounds
        {
            public int MinX;
            public int MinZ;
            public int MaxX;
            public int MaxZ;
        }

        public SquadGrid(int width, int height)
        {
            Width = Math.Max(4, width);
            Height = Math.Max(4, height);
            _terrainBlocked = new bool[Width * Height];
            _occupant = new int[Width * Height];
            _occupantCount = new byte[Width * Height];
        }

        public float WorldWidth => Width * TileSize;
        public float WorldHeight => Height * TileSize;
        public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Height;
        public int TileX(float wx) => (int)Math.Floor(wx / TileSize);
        public int TileZ(float wz) => (int)Math.Floor(wz / TileSize);
        public Vec2 TileCenter(int x, int z) => new Vec2((x + 0.5f) * TileSize, (z + 0.5f) * TileSize);
        public bool IsTerrainBlocked(int x, int z) => !InBounds(x, z) || _terrainBlocked[z * Width + x];
        public int OccupantAt(int x, int z) => InBounds(x, z) ? _occupant[z * Width + x] : -1;
        public int OccupantCountAt(int x, int z) => InBounds(x, z) ? _occupantCount[z * Width + x] : 0;
        public bool IsWalkable(int x, int z) => InBounds(x, z) && !_terrainBlocked[z * Width + x] && _occupant[z * Width + x] == 0;
        public bool IsWalkableWorld(Vec2 p) => IsFinite(p) && IsWalkable(TileX(p.X), TileZ(p.Z));

        private static bool IsFinite(Vec2 p) =>
            !float.IsNaN(p.X) && !float.IsInfinity(p.X) && !float.IsNaN(p.Z) && !float.IsInfinity(p.Z);

        public void SetTerrainBlocked(int x, int z, bool blocked) { if (InBounds(x, z)) _terrainBlocked[z * Width + x] = blocked; }

        public void BlockCircle(Vec2 center, float radius)
        {
            if (!IsFinite(center) || float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0f) return;
            float maxTiles = Width + Height + 2f;
            float tileRadius = Math.Min(maxTiles, radius / TileSize);
            int r = (int)Math.Ceiling(tileRadius) + 1;
            int cx = TileX(center.X), cz = TileZ(center.Z);
            long minZ = Math.Max(0L, (long)cz - r);
            long maxZ = Math.Min(Height - 1L, (long)cz + r);
            long minX = Math.Max(0L, (long)cx - r);
            long maxX = Math.Min(Width - 1L, (long)cx + r);
            for (long z = minZ; z <= maxZ; z++)
                for (long x = minX; x <= maxX; x++)
                    if (Vec2.Distance(TileCenter((int)x, (int)z), center) <= radius) _terrainBlocked[(int)z * Width + (int)x] = true;
        }

        public void BlockRect(int x0, int z0, int x1, int z1)
        {
            for (int z = Math.Min(z0, z1); z <= Math.Max(z0, z1); z++)
                for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++)
                    SetTerrainBlocked(x, z, true);
        }

        // ── Posicionamento de construções ──────────────────────────────────

        /// <summary>Canto inferior-esquerdo (em células) de uma construção de N células centrada perto de <paramref name="world"/>.</summary>
        public void AnchorFor(Vec2 world, int footprint, out int ax, out int az)
        {
            ax = (int)Math.Round(world.X / TileSize - footprint * 0.5f, MidpointRounding.AwayFromZero);
            az = (int)Math.Round(world.Z / TileSize - footprint * 0.5f, MidpointRounding.AwayFromZero);
        }

        public Vec2 CenterForAnchor(int ax, int az, int footprint) => new Vec2((ax + footprint * 0.5f) * TileSize, (az + footprint * 0.5f) * TileSize);

        /// <summary>Encaixa a posição do cursor na grade (o fantasma da construção “gruda” nas células).</summary>
        public Vec2 SnapBuildingCenter(Vec2 world, int footprint)
        {
            AnchorFor(world, footprint, out int ax, out int az);
            return CenterForAnchor(ax, az, footprint);
        }

        /// <summary>Resultado célula a célula (para o fantasma verde/vermelho na tela).</summary>
        public bool CanPlace(Vec2 center, int footprint, Func<int, int, bool> isTileVisibleToBuilder, List<bool> perTileOk = null)
        {
            perTileOk?.Clear();
            if (footprint <= 0 || !IsFinite(center)) return false;
            AnchorFor(center, footprint, out int ax, out int az);
            bool ok = true;
            for (int z = az; z < az + footprint; z++)
                for (int x = ax; x < ax + footprint; x++)
                {
                    bool tileOk = IsWalkable(x, z) && (isTileVisibleToBuilder == null || isTileVisibleToBuilder(x, z));
                    perTileOk?.Add(tileOk);
                    ok &= tileOk;
                }
            return ok;
        }

        public void Occupy(Vec2 center, int footprint, int entityId)
        {
            if (footprint <= 0 || entityId <= 0 || !IsFinite(center)) return;
            if (_entityBounds.ContainsKey(entityId)) Release(entityId);

            AnchorFor(center, footprint, out int ax, out int az);
            int minX = Math.Max(0, ax);
            int minZ = Math.Max(0, az);
            int maxX = Math.Min(Width - 1, ax + footprint - 1);
            int maxZ = Math.Min(Height - 1, az + footprint - 1);
            if (minX > maxX || minZ > maxZ) return;

            for (int z = minZ; z <= maxZ; z++)
            {
                int row = z * Width;
                for (int x = minX; x <= maxX; x++)
                {
                    int idx = row + x;
                    int existing = _occupant[idx];
                    if (existing == 0)
                    {
                        _occupant[idx] = entityId;
                        _occupantCount[idx] = 1;
                    }
                    else if (existing != entityId)
                    {
                        if (_tileOverlaps == null) _tileOverlaps = new Dictionary<int, List<int>>();
                        if (!_tileOverlaps.TryGetValue(idx, out var overlaps))
                        {
                            overlaps = new List<int>(2);
                            _tileOverlaps[idx] = overlaps;
                        }
                        if (!overlaps.Contains(entityId))
                        {
                            overlaps.Add(entityId);
                            int total = 1 + overlaps.Count;
                            _occupantCount[idx] = total > byte.MaxValue ? byte.MaxValue : (byte)total;
                        }
                    }
                }
            }

            _entityBounds[entityId] = new FootprintBounds
            {
                MinX = minX,
                MinZ = minZ,
                MaxX = maxX,
                MaxZ = maxZ
            };
        }

        public void Release(int entityId)
        {
            if (entityId <= 0) return;
            if (!_entityBounds.TryGetValue(entityId, out FootprintBounds bounds)) return;
            _entityBounds.Remove(entityId);

            for (int z = bounds.MinZ; z <= bounds.MaxZ; z++)
            {
                int row = z * Width;
                for (int x = bounds.MinX; x <= bounds.MaxX; x++)
                {
                    int idx = row + x;
                    if (_occupant[idx] == entityId)
                    {
                        if (_tileOverlaps != null && _tileOverlaps.TryGetValue(idx, out var overlaps) && overlaps.Count > 0)
                        {
                            int lastIdx = overlaps.Count - 1;
                            int nextOwner = overlaps[lastIdx];
                            overlaps.RemoveAt(lastIdx);
                            _occupant[idx] = nextOwner;
                            int total = 1 + overlaps.Count;
                            _occupantCount[idx] = total > byte.MaxValue ? byte.MaxValue : (byte)total;
                            if (overlaps.Count == 0) _tileOverlaps.Remove(idx);
                        }
                        else
                        {
                            _occupant[idx] = 0;
                            _occupantCount[idx] = 0;
                        }
                    }
                    else if (_tileOverlaps != null && _tileOverlaps.TryGetValue(idx, out var overlaps))
                    {
                        if (overlaps.Remove(entityId))
                        {
                            int total = 1 + overlaps.Count;
                            _occupantCount[idx] = total > byte.MaxValue ? byte.MaxValue : (byte)total;
                            if (overlaps.Count == 0) _tileOverlaps.Remove(idx);
                        }
                    }
                }
            }
        }

        // ── Caminho A* ─────────────────────────────────────────────────────

        public bool TryNearestWalkable(Vec2 p, out Vec2 walkable, int maxRing = 18)
        {
            if (!IsFinite(p))
            {
                walkable = new Vec2(WorldWidth * 0.5f, WorldHeight * 0.5f);
                return false;
            }
            if (maxRing < 0) maxRing = 0;
            int cx = TileX(p.X), cz = TileZ(p.Z);
            if (IsWalkable(cx, cz)) { walkable = p; return true; }
            for (int r = 1; r <= maxRing; r++)
            {
                float best = float.MaxValue; Vec2 bestP = p; bool found = false;
                for (int z = cz - r; z <= cz + r; z++)
                {
                    if (z < 0 || z >= Height) continue;
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        if (x < 0 || x >= Width) continue;
                        if (Math.Abs(x - cx) != r && Math.Abs(z - cz) != r) continue;
                        if (!IsWalkable(x, z)) continue;
                        var c = TileCenter(x, z);
                        float d = Vec2.SqrDistance(c, p);
                        if (d < best) { best = d; bestP = c; found = true; }
                    }
                }
                if (found) { walkable = bestP; return true; }
            }
            walkable = ClampToGridWorld(p);
            return false;
        }

        public Vec2 NearestWalkable(Vec2 p, int maxRing = 18)
        {
            TryNearestWalkable(p, out Vec2 walkable, maxRing);
            return walkable;
        }

        /// <summary>Valida folga radial contra paredes e construções ao redor do centro.</summary>
        public bool IsCircleWalkable(Vec2 center, float radius)
        {
            if (!IsWalkableWorld(center)) return false;
            float r = Math.Max(0.15f, radius);
            float d = r * 0.70710678f;
            if (!IsWalkableWorld(new Vec2(center.X + r, center.Z))) return false;
            if (!IsWalkableWorld(new Vec2(center.X - r, center.Z))) return false;
            if (!IsWalkableWorld(new Vec2(center.X, center.Z + r))) return false;
            if (!IsWalkableWorld(new Vec2(center.X, center.Z - r))) return false;
            if (!IsWalkableWorld(new Vec2(center.X + d, center.Z + d))) return false;
            if (!IsWalkableWorld(new Vec2(center.X - d, center.Z + d))) return false;
            if (!IsWalkableWorld(new Vec2(center.X + d, center.Z - d))) return false;
            if (!IsWalkableWorld(new Vec2(center.X - d, center.Z - d))) return false;
            return true;
        }

        public bool HasLineOfWalk(Vec2 a, Vec2 b) => HasLineOfWalk(a, b, false);

        private bool HasTileClearance(int x, int z)
        {
            return IsWalkable(x, z)
                && IsWalkable(x - 1, z)
                && IsWalkable(x + 1, z)
                && IsWalkable(x, z - 1)
                && IsWalkable(x, z + 1)
                && IsWalkable(x - 1, z - 1)
                && IsWalkable(x + 1, z - 1)
                && IsWalkable(x - 1, z + 1)
                && IsWalkable(x + 1, z + 1);
        }

        public bool HasLineOfWalk(Vec2 a, Vec2 b, bool requireClearance)
        {
            if (!IsFinite(a) || !IsFinite(b)) return false;
            int x = TileX(a.X), z = TileZ(a.Z);
            int endX = TileX(b.X), endZ = TileZ(b.Z);
            if (!IsWalkable(x, z) || !IsWalkable(endX, endZ)) return false;
            if (x == endX && z == endZ) return true;

            double dirX = b.X - a.X;
            double dirZ = b.Z - a.Z;
            int stepX = dirX > 0.0 ? 1 : (dirX < 0.0 ? -1 : 0);
            int stepZ = dirZ > 0.0 ? 1 : (dirZ < 0.0 ? -1 : 0);

            double tDeltaX = stepX != 0 ? Math.Abs(TileSize / dirX) : double.PositiveInfinity;
            double tDeltaZ = stepZ != 0 ? Math.Abs(TileSize / dirZ) : double.PositiveInfinity;

            double nextBorderX = stepX > 0 ? (x + 1) * (double)TileSize : x * (double)TileSize;
            double nextBorderZ = stepZ > 0 ? (z + 1) * (double)TileSize : z * (double)TileSize;

            double tMaxX = stepX != 0 ? (nextBorderX - a.X) / dirX : double.PositiveInfinity;
            double tMaxZ = stepZ != 0 ? (nextBorderZ - a.Z) / dirZ : double.PositiveInfinity;

            const double CornerEps = 1e-9;
            int maxSteps = Math.Abs(endX - x) + Math.Abs(endZ - z) + 2;

            while (x != endX || z != endZ)
            {
                if (maxSteps-- <= 0) return false;
                if (x == endX) tMaxX = double.PositiveInfinity;
                if (z == endZ) tMaxZ = double.PositiveInfinity;

                if (Math.Abs(tMaxX - tMaxZ) <= CornerEps)
                {
                    if (stepX != 0 && !IsWalkable(x + stepX, z)) return false;
                    if (stepZ != 0 && !IsWalkable(x, z + stepZ)) return false;
                    if (requireClearance)
                    {
                        if (stepX != 0 && (x + stepX != endX || z != endZ) && !HasTileClearance(x + stepX, z)) return false;
                        if (stepZ != 0 && (x != endX || z + stepZ != endZ) && !HasTileClearance(x, z + stepZ)) return false;
                    }
                    x += stepX;
                    z += stepZ;
                    tMaxX += tDeltaX;
                    tMaxZ += tDeltaZ;
                }
                else if (tMaxX < tMaxZ)
                {
                    x += stepX;
                    tMaxX += tDeltaX;
                }
                else
                {
                    z += stepZ;
                    tMaxZ += tDeltaZ;
                }

                if (!IsWalkable(x, z)) return false;
                if (requireClearance && (x != endX || z != endZ) && !HasTileClearance(x, z)) return false;
            }
            return true;
        }

        private const int MaxSmoothLookahead = 48;
        private const int MaxSmoothChecks = 512;

        private int[] _gScore, _came, _closedStamp, _openStamp;
        private int _stamp;
        private MinHeap _open;
        private List<Vec2> _tiles;

        private Vec2 ClampToGridWorld(Vec2 p)
        {
            float maxX = Math.Max(0.01f, WorldWidth - 0.01f);
            float maxZ = Math.Max(0.01f, WorldHeight - 0.01f);
            if (!IsFinite(p)) return new Vec2(WorldWidth * 0.5f, WorldHeight * 0.5f);
            float cx = p.X < 0.01f ? 0.01f : (p.X > maxX ? maxX : p.X);
            float cz = p.Z < 0.01f ? 0.01f : (p.Z > maxZ ? maxZ : p.Z);
            return new Vec2(cx, cz);
        }

        /// <summary>Caminho de <paramref name="from"/> até <paramref name="to"/> (lista de pontos, sem o início). Vazio = já está lá ou sem rota.</summary>
        public List<Vec2> FindPath(Vec2 from, Vec2 to, int maxExpanded = 12000)
            => FindPath(from, to, maxExpanded, 0f);

        /// <summary>Caminho A* com dica opcional de folga para unidades grandes (usa fallback de 1 célula apenas se concluir a rota ou avançar sem piorar a folga em beco sem saída).</summary>
        public List<Vec2> FindPath(Vec2 from, Vec2 to, int maxExpanded, float unitRadius)
        {
            if (!IsFinite(from) || !IsFinite(to)) return new List<Vec2>();
            Vec2 clampedTo = ClampToGridWorld(to);
            Vec2 clampedFrom = ClampToGridWorld(from);
            Vec2 goal = clampedTo;
            if (!IsWalkableWorld(goal) && !TryNearestWalkable(clampedTo, out goal))
                return new List<Vec2>();
            Vec2 start = clampedFrom;
            if (!IsWalkableWorld(start) && !TryNearestWalkable(clampedFrom, out start))
                return new List<Vec2>();

            int remainingBudget = Math.Max(64, maxExpanded);
            if (unitRadius > TileSize * 0.45f)
            {
                int wideBudget = Math.Min(remainingBudget / 4, 2500);
                var wide = FindPathCore(start, goal, wideBudget, preferClearance: true, out bool reachedWide, out int wideUsed, out int wideBestH, out bool wideBudgetExhausted);
                if (reachedWide && wide.Count > 0) return wide;

                remainingBudget = Math.Max(0, remainingBudget - wideUsed);
                if (remainingBudget == 0) return wide;

                var narrow = FindPathCore(start, goal, remainingBudget, preferClearance: false, out bool reachedNarrow, out _, out int narrowBestH, out _);
                if (reachedNarrow && narrow.Count > 0) return narrow;

                // Se nenhuma busca atingiu o destino, preserva o progresso com folga em vez de enfiar a unidade grande em beco de 1 célula.
                if (wide.Count > 0 && (wideBudgetExhausted || narrow.Count == 0 || wideBestH <= narrowBestH))
                    return wide;
                return narrow;
            }
            return FindPathCore(start, goal, remainingBudget, preferClearance: false, out _, out _, out _, out _);
        }

        private List<Vec2> FindPathCore(Vec2 start, Vec2 goal, int maxExpanded, bool preferClearance, out bool reached, out int expanded, out int bestH, out bool budgetExhausted)
        {
            expanded = 0;
            reached = false;
            budgetExhausted = false;
            var result = new List<Vec2>();
            int sx = TileX(start.X), sz = TileZ(start.Z), gx = TileX(goal.X), gz = TileZ(goal.Z);
            int startH = Heuristic(sx, sz, gx, gz);
            bestH = startH;
            if (!InBounds(sx, sz) || !InBounds(gx, gz) || !IsWalkable(sx, sz) || !IsWalkable(gx, gz))
                return result;
            if (sx == gx && sz == gz)
            {
                reached = true;
                bestH = 0;
                result.Add(goal);
                return result;
            }
            if (HasLineOfWalk(start, goal, preferClearance))
            {
                reached = true;
                bestH = 0;
                result.Add(goal);
                return result;
            }

            int n = Width * Height;
            if (_gScore == null || _gScore.Length != n)
            {
                _gScore = new int[n]; _came = new int[n]; _closedStamp = new int[n]; _openStamp = new int[n];
                _stamp = 0;
            }
            if (_stamp == int.MaxValue)
            {
                Array.Clear(_closedStamp, 0, _closedStamp.Length);
                Array.Clear(_openStamp, 0, _openStamp.Length);
                _stamp = 1;
            }
            else
            {
                _stamp++;
            }
            int sIdx = sz * Width + sx, gIdx = gz * Width + gx;
            if (_open == null) _open = new MinHeap(256);
            else _open.Clear();
            var open = _open;
            _gScore[sIdx] = 0; _came[sIdx] = -1; _openStamp[sIdx] = _stamp;
            open.Push(sIdx, startH);
            int bestIdx = sIdx;
            while (open.Count > 0 && expanded < maxExpanded)
            {
                int cur = open.Pop();
                if (_closedStamp[cur] == _stamp) continue;
                _closedStamp[cur] = _stamp;
                expanded++;
                if (cur == gIdx) { reached = true; bestH = 0; bestIdx = gIdx; break; }
                int cx = cur % Width, cz = cur / Width;
                int h0 = Heuristic(cx, cz, gx, gz);
                if (h0 < bestH || (h0 == bestH && cur != sIdx && _gScore[cur] < _gScore[bestIdx]))
                {
                    bestH = h0;
                    bestIdx = cur;
                }
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (!IsWalkable(nx, nz)) continue;
                        if (dx != 0 && dz != 0 && (!IsWalkable(cx + dx, cz) || !IsWalkable(cx, cz + dz))) continue; // sem cortar quina
                        if (preferClearance)
                        {
                            bool nearEndpoint = (Math.Abs(nx - sx) <= 1 && Math.Abs(nz - sz) <= 1)
                                || (Math.Abs(nx - gx) <= 1 && Math.Abs(nz - gz) <= 1);
                            if (!nearEndpoint && !HasTileClearance(nx, nz)) continue;
                        }
                        int ni = nz * Width + nx;
                        if (_closedStamp[ni] == _stamp) continue;
                        int g = _gScore[cur] + (dx != 0 && dz != 0 ? 14 : 10);
                        if (_openStamp[ni] == _stamp && g >= _gScore[ni]) continue;
                        _openStamp[ni] = _stamp; _gScore[ni] = g; _came[ni] = cur;
                        open.Push(ni, g + Heuristic(nx, nz, gx, gz));
                    }
            }
            budgetExhausted = !reached && open.Count > 0 && expanded >= maxExpanded;
            if (!reached)
            {
                if (bestIdx == sIdx || bestH >= startH) return result;
                Vec2 bestPos = TileCenter(bestIdx % Width, bestIdx / Width);
                if (Vec2.SqrDistance(bestPos, goal) >= Vec2.SqrDistance(start, goal)) return result;
            }
            int endIdx = reached ? gIdx : bestIdx;
            if (_tiles == null) _tiles = new List<Vec2>(256);
            else _tiles.Clear();
            var tiles = _tiles;
            int safety = n;
            for (int i = endIdx; i != -1 && i != sIdx && safety-- > 0; i = _came[i])
                tiles.Add(TileCenter(i % Width, i / Width));
            tiles.Reverse();
            if (reached) { if (tiles.Count > 0) tiles[tiles.Count - 1] = goal; else tiles.Add(goal); }
            if (tiles.Count == 0) return result;
            // Suavização limitada (sem alocações extras, limite de checagens para evitar O(N^2) em labirintos longos).
            result.Capacity = Math.Min(tiles.Count, 32);
            Vec2 anchor = start;
            int k = 0;
            int smoothChecksLeft = MaxSmoothChecks;
            while (k < tiles.Count)
            {
                int far = k;
                int lastIdx = tiles.Count - 1;
                if (k < lastIdx && smoothChecksLeft > 0)
                {
                    int windowEnd = Math.Min(lastIdx, k + MaxSmoothLookahead);
                    smoothChecksLeft--;
                    if (HasLineOfWalk(anchor, tiles[lastIdx], preferClearance))
                    {
                        far = lastIdx;
                    }
                    else
                    {
                        for (int j = windowEnd; j > k && smoothChecksLeft > 0; j--)
                        {
                            if (j == lastIdx) continue;
                            smoothChecksLeft--;
                            if (HasLineOfWalk(anchor, tiles[j], preferClearance)) { far = j; break; }
                        }
                    }
                }
                result.Add(tiles[far]);
                anchor = tiles[far];
                k = far + 1;
            }
            return result;
        }

        private static int Heuristic(int x0, int z0, int x1, int z1)
        {
            int dx = Math.Abs(x0 - x1), dz = Math.Abs(z0 - z1);
            return 10 * Math.Max(dx, dz) + 4 * Math.Min(dx, dz);
        }

        private sealed class MinHeap
        {
            private int[] _items; private int[] _prio; public int Count;
            public MinHeap(int cap) { _items = new int[cap]; _prio = new int[cap]; }
            public void Clear() { Count = 0; }
            public void Push(int item, int prio)
            {
                if (Count == _items.Length) { Array.Resize(ref _items, Count * 2); Array.Resize(ref _prio, Count * 2); }
                int i = Count++;
                _items[i] = item; _prio[i] = prio;
                while (i > 0) { int p = (i - 1) / 2; if (_prio[p] <= _prio[i]) break; Swap(i, p); i = p; }
            }
            public int Pop()
            {
                int top = _items[0];
                Count--;
                if (Count > 0)
                {
                    _items[0] = _items[Count]; _prio[0] = _prio[Count];
                    int i = 0;
                    while (true)
                    {
                        int l = i * 2 + 1, r = l + 1, m = i;
                        if (l < Count && _prio[l] < _prio[m]) m = l;
                        if (r < Count && _prio[r] < _prio[m]) m = r;
                        if (m == i) break;
                        Swap(i, m); i = m;
                    }
                }
                return top;
            }
            private void Swap(int a, int b) { int t = _items[a]; _items[a] = _items[b]; _items[b] = t; t = _prio[a]; _prio[a] = _prio[b]; _prio[b] = t; }
        }
    }

    /// <summary>Névoa de guerra por facção: 0 = inexplorado (preto), 1 = explorado (memória), 2 = visível agora.</summary>
    public sealed class SquadFog
    {
        public const byte Unexplored = 0, Explored = 1, Visible = 2;
        public readonly int Width, Height;
        private readonly byte[][] _state = new byte[3][];

        public SquadFog(int width, int height)
        {
            Width = Math.Max(0, width);
            Height = Math.Max(0, height);
            for (int i = 0; i < 3; i++) _state[i] = new byte[Width * Height];
        }

        private byte[] GetState(SquadFaction f)
        {
            int idx = (int)f;
            return (uint)idx < (uint)_state.Length ? _state[idx] : null;
        }

        public byte Get(SquadFaction f, int x, int z)
        {
            var s = GetState(f);
            if (s == null || x < 0 || z < 0 || x >= Width || z >= Height) return Unexplored;
            return s[z * Width + x];
        }

        public bool IsVisible(SquadFaction f, int x, int z) => Get(f, x, z) == Visible;
        public bool IsExplored(SquadFaction f, int x, int z) => Get(f, x, z) >= Explored;
        public byte[] Raw(SquadFaction f) => GetState(f) ?? Array.Empty<byte>();

        public void BeginUpdate(SquadFaction f)
        {
            var s = GetState(f);
            if (s == null) return;
            for (int i = 0; i < s.Length; i++) if (s[i] == Visible) s[i] = Explored;
        }

        public void Reveal(SquadFaction f, Vec2 world, float sightMeters)
        {
            if (sightMeters < 0f || float.IsNaN(sightMeters) || float.IsInfinity(sightMeters)) return;
            if (float.IsNaN(world.X) || float.IsNaN(world.Z) || float.IsInfinity(world.X) || float.IsInfinity(world.Z)) return;
            var s = GetState(f);
            if (s == null) return;
            float t = SquadGrid.TileSize;
            float cx = world.X / t, cz = world.Z / t;
            int centerTileX = (int)Math.Floor(cx), centerTileZ = (int)Math.Floor(cz);
            float rt = Math.Min(sightMeters / t, Width + Height + 2f);
            int r = (int)Math.Ceiling(rt);
            float r2 = rt * rt;
            for (int z = centerTileZ - r; z <= centerTileZ + r; z++)
            {
                if (z < 0 || z >= Height) continue;
                for (int x = centerTileX - r; x <= centerTileX + r; x++)
                {
                    if (x < 0 || x >= Width) continue;
                    float dx = x + 0.5f - cx, dz = z + 0.5f - cz;
                    if (dx * dx + dz * dz <= r2) s[z * Width + x] = Visible;
                }
            }
        }

        public void RevealAll(SquadFaction f)
        {
            var s = GetState(f);
            if (s == null) return;
            for (int i = 0; i < s.Length; i++) s[i] = Visible;
        }
    }
}
