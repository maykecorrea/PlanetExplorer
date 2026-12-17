using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Obstáculos do mapa para os mobs (em XZ): troncos das árvores de vidro (raio visual das raízes), peças com colisor Box
    /// (destroços, cristais, pedestal, posto, prédios — pegada medida nos prefabs do Mayke) e a Trilha Elevada de Raízes
    /// (tabuleiros e rampas sólidos, mesmos retângulos dos colisores RaisedDeck/RootRamp; a travessia é pelo vão do corredor z≈255).
    /// </summary>
    public static class VaelMoraMobObstacles
    {
        /// <summary>Pegada (tamanho X, Z em m, escala 1) dos prefabs com colisor Box — medida nos bounds dos prefabs (teste confere).</summary>
        public static readonly Dictionary<string, (float X, float Z)> Footprint = new Dictionary<string, (float, float)>
        {
            { "vm_ruined_building", (10.77f, 10.13f) }, { "vm_prism_pedestal", (2.12f, 2.12f) }, { "vm_scanner_outpost", (2.57f, 2.57f) },
            { "vm_crystal_mineral", (1.78f, 1.23f) }, { "vm_debris_01", (2.64f, 1.25f) }, { "vm_debris_02", (2.10f, 0.68f) },
            { "vm_debris_03", (2.04f, 1.20f) }, { "vm_debris_04", (1.87f, 1.16f) }, { "vm_debris_05", (2.47f, 2.71f) },
            { "vm_debris_06", (1.99f, 4.27f) }, { "vm_debris_07", (1.69f, 4.47f) }, { "vm_debris_08", (1.70f, 1.80f) },
            { "vm_debris_09", (2.10f, 2.00f) }, { "vm_debris_10", (2.95f, 2.42f) }, { "vm_debris_11", (2.20f, 1.95f) },
            { "vm_debris_12", (2.30f, 2.10f) }, { "vm_debris_13", (2.15f, 2.05f) }, { "vm_debris_14", (2.25f, 1.90f) },
            { "vm_debris_15", (1.98f, 1.79f) }, { "vm_debris_16", (2.20f, 2.00f) }, { "vm_debris_17", (1.96f, 1.69f) },
        };
        /// <summary>Meia-largura da Trilha Elevada de Raízes (peça vm_root_walkway tem 4,5 m de largura).</summary>
        public const float RootTrailHalfWidth = 2.4f;
        /// <summary>Corredor que cruza a trilha (z): vão no chão entre as rampas — mobs e herói passam por ali.</summary>
        public const float CorridorZ = VaelMoraMapPlan.RootTrailCorridorZ;

        private enum K { Circle, Rect, Segment }
        private struct Ob { public K Kind; public float X, Z, R, Hx, Hz, Cos, Sin; public VmVec2 A, B; }
        private static List<Ob> _obs;
        private static Dictionary<long, List<int>> _grid;
        private static readonly List<Ob> _runtimeObs = new List<Ob>();
        private const float Cell = 12f, MaxReach = 9f;

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// <summary>Limpa obstáculos procedurais registrados pelo construtor de cena (ex.: árvores do Bosque) antes de reconstruir a cena.</summary>
        public static void ClearRuntimeObstacles()
        {
            _runtimeObs.Clear();
            _obs = null;
            _grid = null;
        }

        /// <summary>Registra em tempo de construção um obstáculo circular sólido (tronco/raiz/pilar) para impedir mobs de entrar nele.</summary>
        public static void RegisterRuntimeObstacle(float x, float z, float radius)
        {
            if (radius <= 0.1f) return;
            var ob = new Ob { Kind = K.Circle, X = x, Z = z, R = radius };
            _runtimeObs.Add(ob);
            if (_obs != null && _grid != null)
            {
                int idx = _obs.Count;
                _obs.Add(ob);
                IndexObstacle(idx, ob);
            }
        }

        private static void IndexObstacle(int idx, in Ob ob)
        {
            Bounds(ob, out float x0, out float z0, out float x1, out float z1);
            for (int gx = (int)Math.Floor((x0 - MaxReach) / Cell); gx <= (int)Math.Floor((x1 + MaxReach) / Cell); gx++)
                for (int gz = (int)Math.Floor((z0 - MaxReach) / Cell); gz <= (int)Math.Floor((z1 + MaxReach) / Cell); gz++)
                {
                    long k = Key(gx, gz);
                    if (!_grid.TryGetValue(k, out var l)) _grid[k] = l = new List<int>();
                    l.Add(idx);
                }
        }

        private static void Build()
        {
            _obs = new List<Ob>();
            foreach (var pl in VaelMoraMapPlan.Placements)
            {
                var pc = VaelMoraMapPlan.GetPiece(pl.Piece);
                if (pc == null) continue;
                if (pc.Collider == VmPieceCollider.Trunk)
                {
                    float baseR = (pl.Piece == "vm_glass_tree_a" || pl.Piece == "vm_glass_tree_b")
                        ? Math.Max(pc.TrunkRadius, 1.15f)
                        : pc.TrunkRadius;
                    _obs.Add(new Ob { Kind = K.Circle, X = pl.Pos.X, Z = pl.Pos.Z, R = baseR * Math.Max(pl.ScaleX, pl.ScaleZ) * VaelMoraMobPlacement.TrunkVisualFactor });
                }
                else if (pc.Collider == VmPieceCollider.RaisedDeck || pc.Collider == VmPieceCollider.RootRamp)
                {
                    // Trilha Elevada: tabuleiro (4,5 × 14 m) e rampas (3,4 × 9 m) são sólidos — o mob contorna e cruza pelo vão do corredor
                    var fr = pc.Collider == VmPieceCollider.RaisedDeck ? (X: RootTrailHalfWidth * 2f, Z: 14f) : (X: 3.42f, Z: 9f);
                    double y = pl.Yaw * Math.PI / 180.0;
                    _obs.Add(new Ob { Kind = K.Rect, X = pl.Pos.X, Z = pl.Pos.Z, Hx = fr.X * 0.5f * pl.ScaleX, Hz = fr.Z * 0.5f * pl.ScaleZ, Cos = (float)Math.Cos(y), Sin = (float)Math.Sin(y) });
                }
                else if (pc.Collider == VmPieceCollider.Box && Footprint.TryGetValue(pc.Id, out var f))
                {
                    double y = pl.Yaw * Math.PI / 180.0;
                    _obs.Add(new Ob { Kind = K.Rect, X = pl.Pos.X, Z = pl.Pos.Z, Hx = f.X * 0.5f * pl.ScaleX, Hz = f.Z * 0.5f * pl.ScaleZ, Cos = (float)Math.Cos(y), Sin = (float)Math.Sin(y) });
                }
            }
            for (int r = 0; r < _runtimeObs.Count; r++)
                _obs.Add(_runtimeObs[r]);

            _grid = new Dictionary<long, List<int>>();
            for (int i = 0; i < _obs.Count; i++)
                IndexObstacle(i, _obs[i]);
        }

        private static void Bounds(Ob o, out float x0, out float z0, out float x1, out float z1)
        {
            switch (o.Kind)
            {
                case K.Circle: x0 = o.X - o.R; x1 = o.X + o.R; z0 = o.Z - o.R; z1 = o.Z + o.R; return;
                case K.Rect: { float r = (float)Math.Sqrt(o.Hx * o.Hx + o.Hz * o.Hz); x0 = o.X - r; x1 = o.X + r; z0 = o.Z - r; z1 = o.Z + r; return; }
                default: x0 = Math.Min(o.A.X, o.B.X) - o.R; x1 = Math.Max(o.A.X, o.B.X) + o.R; z0 = Math.Min(o.A.Z, o.B.Z) - o.R; z1 = Math.Max(o.A.Z, o.B.Z) + o.R; return;
            }
        }

        private static float Dist(in Ob o, VmVec2 p)
        {
            switch (o.Kind)
            {
                case K.Circle: return (float)Math.Sqrt((p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z)) - o.R;
                case K.Rect:
                {
                    float dx = p.X - o.X, dz = p.Z - o.Z;
                    float lx = Math.Abs(dx * o.Cos - dz * o.Sin) - o.Hx, lz = Math.Abs(dx * o.Sin + dz * o.Cos) - o.Hz;
                    float ox = Math.Max(lx, 0f), oz = Math.Max(lz, 0f);
                    return (float)Math.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(lx, lz), 0f);
                }
                default: return new VmCapsule(null, o.A, o.B, o.R).DistanceTo(p) - o.R;
            }
        }

        /// <summary>Folga (m) até o obstáculo mais próximo (negativo = dentro). Só olha até ~9 m; além disso devolve 9.</summary>
        public static float Clearance(VmVec2 p)
        {
            if (_obs == null) Build();
            float best = MaxReach;
            if (!_grid.TryGetValue(Key((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Z / Cell)), out var l)) return best;
            foreach (int i in l) { float d = Dist(_obs[i], p); if (d < best) best = d; }
            return best;
        }

        /// <summary>Terreno proibido para um mob de raio <paramref name="body"/>: ácido, ravina, caminho final/Covil ou obstáculo.</summary>
        public static bool Blocked(VmVec2 p, float body) =>
            VaelMoraLayout.IsAcidWater(p) || VaelMoraLayout.IsChasm(p) || VaelMoraMobPlacement.IsForbidden(p) || Clearance(p) < body;

        /// <summary>Se o mob nasceu ou foi empurrado para dentro de uma raiz/obstáculo, encontra o ponto livre mais próximo ao redor.</summary>
        public static bool TryEjectFromObstacles(VmVec2 p, float body, out VmVec2 freePoint)
        {
            freePoint = p;
            if (!Blocked(p, body)) return false;
            float[] radii = { 1.2f, 2.2f, 3.4f, 4.8f, 6.5f };
            for (int ri = 0; ri < radii.Length; ri++)
            {
                float r = radii[ri];
                for (int a = 0; a < 16; a++)
                {
                    double rad = a * (Math.PI * 2.0 / 16.0);
                    var cand = new VmVec2(p.X + (float)Math.Cos(rad) * r, p.Z + (float)Math.Sin(rad) * r);
                    if (!Blocked(cand, body + 0.15f))
                    {
                        freePoint = cand;
                        return true;
                    }
                }
            }
            return false;
        }
    }

    /// <summary>Desvio local (leque de direções com memória de lado) + A* em grade de 1 m para contornar a trilha de raízes/destroços.</summary>
    public static class VaelMoraMobSteering
    {
        private static readonly float[] Fan = { 0f, 30f, 60f, 90f, 120f, 150f };

        public static VmVec2 Rotate(VmVec2 v, float deg)
        {
            double r = deg * Math.PI / 180.0; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return new VmVec2(v.X * c - v.Z * s, v.X * s + v.Z * c);
        }

        /// <summary>
        /// Escolhe o passo: tenta a direção desejada e depois abre o leque (±30°…±150°), preferindo o lado em que já estava desviando.
        /// Confere também um ponto à frente (<paramref name="lookahead"/>) para começar a contornar antes de encostar.
        /// </summary>
        public static bool Choose(VmVec2 pos, VmVec2 desired, float stepLen, float lookahead, ref int side, Func<VmVec2, bool> blocked, out VmVec2 next)
        {
            next = pos;
            float len = desired.Length; if (len < 1e-5f || stepLen <= 0f) return false;
            var dir = desired * (1f / len);
            if (side == 0) side = 1;
            foreach (float a in Fan)
            {
                for (int k = 0; k < (a == 0f ? 1 : 2); k++)
                {
                    float ang = a == 0f ? 0f : (k == 0 ? a * side : -a * side);
                    var d = Rotate(dir, ang);
                    var p = pos + d * stepLen;
                    if (blocked(p)) continue;
                    if (lookahead > stepLen && blocked(pos + d * lookahead) && a < 150f) continue;
                    if (ang != 0f) side = ang > 0f ? 1 : -1;
                    next = p; return true;
                }
            }
            return false;
        }

        /// <summary>Linha reta livre (amostrada a cada 0,5 m)?</summary>
        public static bool LineClear(VmVec2 a, VmVec2 b, Func<VmVec2, bool> blocked)
        {
            float len = VmVec2.Distance(a, b); int n = Math.Max(1, (int)(len / 0.5f));
            for (int i = 1; i <= n; i++) if (blocked(new VmVec2(a.X + (b.X - a.X) * i / n, a.Z + (b.Z - a.Z) * i / n))) return false;
            return true;
        }

        // buffers reaproveitados (A* roda no main thread, no máximo 1 por quadro)
        private static float[] _g = new float[0]; private static int[] _from = new int[0]; private static byte[] _state = new byte[0]; // 0 novo, 1 aberto, 2 fechado
        private static sbyte[] _blk = new sbyte[0]; private static int[] _heap = new int[0]; private static float[] _heapF = new float[0];

        /// <summary>Nós expandidos pela última busca (teste/perf).</summary>
        public static int LastExpanded { get; private set; }
        /// <summary>A última busca chegou no alvo (false = caminho parcial até o ponto mais próximo).</summary>
        public static bool LastReached { get; private set; }

        /// <summary>A* 8-vizinhos em grade de <paramref name="cell"/> m numa janela em volta de início/fim; caminho suavizado (string pulling).
        /// Sem alocação na busca (buffers estáticos); limitado a <paramref name="maxExpand"/> nós.</summary>
        public static List<VmVec2> FindPath(VmVec2 start, VmVec2 goal, Func<VmVec2, bool> blocked, float cell = 1f, float margin = 20f, int maxExpand = 1800)
        {
            float x0 = Math.Min(start.X, goal.X) - margin, z0 = Math.Min(start.Z, goal.Z) - margin;
            int w = (int)((Math.Abs(start.X - goal.X) + 2 * margin) / cell) + 1, h = (int)((Math.Abs(start.Z - goal.Z) + 2 * margin) / cell) + 1;
            int n = w * h;
            if (_g.Length < n) { int cap = Math.Max(n, _g.Length * 2); _g = new float[cap]; _from = new int[cap]; _state = new byte[cap]; _blk = new sbyte[cap]; }
            int heapCap = Math.Min(n * 8, maxExpand * 8) + 16;
            if (_heap.Length < heapCap) { _heap = new int[heapCap]; _heapF = new float[heapCap]; }
            Array.Clear(_state, 0, n); Array.Clear(_blk, 0, n);
            int sx = Clamp((int)((start.X - x0) / cell), w), sz = Clamp((int)((start.Z - z0) / cell), h);
            int gx = Clamp((int)((goal.X - x0) / cell), w), gz = Clamp((int)((goal.Z - z0) / cell), h);
            VmVec2 P(int id) => new VmVec2(x0 + (id % w + 0.5f) * cell, z0 + (id / w + 0.5f) * cell);
            bool Blk(int id) { if (_blk[id] == 0) _blk[id] = (sbyte)(blocked(P(id)) ? 1 : 2); return _blk[id] == 1; }
            float H(int id) { float dx = Math.Abs(id % w - gx), dz = Math.Abs(id / w - gz); return (dx + dz + (1.4142f - 2f) * Math.Min(dx, dz)) * cell; }
            int heapN = 0;
            void Push(int id, float f)
            {
                int k = heapN++; _heap[k] = id; _heapF[k] = f;
                while (k > 0) { int pa = (k - 1) >> 1; if (_heapF[pa] <= _heapF[k]) break; Swap(k, pa); k = pa; }
            }
            int Pop()
            {
                int top = _heap[0]; heapN--; _heap[0] = _heap[heapN]; _heapF[0] = _heapF[heapN];
                int k = 0;
                while (true) { int l = 2 * k + 1, r = l + 1, m = k; if (l < heapN && _heapF[l] < _heapF[m]) m = l; if (r < heapN && _heapF[r] < _heapF[m]) m = r; if (m == k) break; Swap(k, m); k = m; }
                return top;
            }
            void Swap(int a, int b) { int t = _heap[a]; _heap[a] = _heap[b]; _heap[b] = t; float tf = _heapF[a]; _heapF[a] = _heapF[b]; _heapF[b] = tf; }

            int s = sz * w + sx, goalId = gz * w + gx;
            _g[s] = 0f; _state[s] = 1; Push(s, H(s));
            int expanded = 0, found = -1, bestId = s; float bestH = H(s);
            while (heapN > 0 && expanded < maxExpand && heapN < _heap.Length - 8)
            {
                int cur = Pop();
                if (_state[cur] == 2) continue;
                _state[cur] = 2; expanded++;
                float ch = H(cur); if (ch < bestH) { bestH = ch; bestId = cur; }
                if (cur == goalId) { found = cur; break; }
                int cx = cur % w, cz = cur / w;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nz < 0 || nx >= w || nz >= h) continue;
                        int nid = nz * w + nx;
                        if (_state[nid] == 2 || (nid != goalId && Blk(nid))) continue;
                        if (dx != 0 && dz != 0 && (Blk(cz * w + nx) || Blk(nz * w + cx))) continue; // sem cortar quina
                        float ng = _g[cur] + (dx != 0 && dz != 0 ? 1.4142f : 1f) * cell;
                        if (_state[nid] == 1 && _g[nid] <= ng) continue;
                        _g[nid] = ng; _from[nid] = cur; _state[nid] = 1; Push(nid, ng + H(nid));
                    }
            }
            LastExpanded = expanded; LastReached = found >= 0;
            int end = found >= 0 ? found : bestId;
            if (end == s) return null;
            var raw = new List<VmVec2>();
            for (int c = end; c != s; c = _from[c]) raw.Add(P(c));
            raw.Reverse();
            if (found >= 0) raw[raw.Count - 1] = goal;
            var path = new List<VmVec2>(); var anchor = start; int iA = 0;
            while (iA < raw.Count)
            {
                int far = iA;
                for (int j = Math.Min(raw.Count - 1, iA + 24); j > iA; j--) if (LineClear(anchor, raw[j], blocked)) { far = j; break; }
                path.Add(raw[far]); anchor = raw[far]; iA = far + 1;
            }
            return path;
        }

        private static int Clamp(int v, int n) => v < 0 ? 0 : (v >= n ? n - 1 : v);
    }
}
