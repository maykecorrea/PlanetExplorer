using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// ZONA A v2 (deserto de cinza vulcânica, Khar-Dûn Cenário A): campo de altura contínuo do chão.
    /// - Andável: a altura do grid (degraus de 0,45 m) vira rampa suave (gaussiana só sobre tiles andáveis)
    ///   + dunas baixas de cinza (somem perto de sockets/props para nada flutuar ou afundar).
    /// - Não-andável (CliffRock): planaltos de basalto orgânicos. A face sobe com borda deformada por ruído
    ///   (nunca linha reta de grid), o topo tem ruído "ridged" (rocha), não blocos.
    /// - Fora do grid: montanhas que sobem com a distância; no sul e no leste (lado da câmera tática)
    ///   a altura fica abaixo do raio câmera->herói (sem tampar o herói).
    /// O grid (andável/altura lógica) NÃO muda: o herói continua usando o grid para saber onde pode andar e
    /// só lê a altura real por raycast (<see cref="HeroRuntimeSpawnAndLocomotion.SampleGroundY"/>), que aceita
    /// de -1,6 m a +2,2 m em volta da altura do grid. Aqui o desvio no andável fica abaixo de <see cref="MaxWalkDeviation"/>.
    /// Puro e determinístico (usado pelo passe de editor e pelos testes de EditMode).
    /// </summary>
    public sealed class KharDunZoneAHeightField
    {
        public const float Cell = 0.5f;          // resolução da malha fina (m) — mapa v2 é 4× maior
        public const float Margin = 8f;          // malha fina passa 8 m para fora do grid
        public const float MaxWalkDeviation = 0.55f;

        private const float T = KharDunCenarioAGridData.TileSizeMeters;
        private const float S = KharDunCenarioAGridData.HeightStepMeters;
        private const float HillGroundY = 2 * S;

        public readonly KharDunCenarioAGridData Grid;
        public readonly float Wm, Hm;
        public readonly float X0, Z0;
        public readonly int Nx, Nz;              // número de vértices
        private readonly float[] _h;             // altura por vértice
        private readonly float[] _rock;          // 0 = cinza, 1 = rocha
        private readonly float[] _ao;            // 1 = sem oclusão
        private readonly float[] _sd;            // distância assinada (m): + dentro da rocha, - no andável
        private readonly List<Vector2> _calmPoints = new List<Vector2>();

        private static KharDunZoneAHeightField _sharedDefault;

        /// <summary>
        /// Retorna uma instância compartilhada e cacheada do heightfield determinístico padrão da Zona A,
        /// evitando reconstruções repetidas da grade de 155k vértices (~1 s cada) na entrada da cena.
        /// </summary>
        public static KharDunZoneAHeightField GetOrCreateShared(KharDunCenarioAGridData grid = null)
        {
            if (_sharedDefault == null)
                _sharedDefault = new KharDunZoneAHeightField(grid ?? KharDunCenarioAGridData.Build());
            return _sharedDefault;
        }

        public Vector2 ShipXZ { get; }
        public Vector2 CaveXZ { get; }

        public KharDunZoneAHeightField(KharDunCenarioAGridData grid, IEnumerable<Vector2> extraCalmPoints = null)
        {
            Grid = grid ?? KharDunCenarioAGridData.Build();
            Wm = KharDunCenarioAGridData.Width * T;
            Hm = KharDunCenarioAGridData.Height * T;
            X0 = -Margin; Z0 = -Margin;
            Nx = Mathf.RoundToInt((Wm + 2 * Margin) / Cell) + 1;
            Nz = Mathf.RoundToInt((Hm + 2 * Margin) / Cell) + 1;
            _h = new float[Nx * Nz];
            _rock = new float[Nx * Nz];
            _ao = new float[Nx * Nz];
            _sd = new float[Nx * Nz];

            Vector2 ship = SocketXZ("Socket_CrashedShip", new Vector2(10.4f, 44.0f));
            Vector2 cave = SocketXZ("Socket_CaveEntrance_Arch", new Vector2(108f, 53.6f));
            ShipXZ = ship; CaveXZ = cave;
            foreach (var s in Grid.Sockets)
                _calmPoints.Add(new Vector2(KharDunCenarioAGridData.GridToWorldX(s.GridX), KharDunCenarioAGridData.GridToWorldZ(s.GridY)));
            if (extraCalmPoints != null) _calmPoints.AddRange(extraCalmPoints);
            Build();
        }

        private Vector2 SocketXZ(string name, Vector2 fallback)
        {
            foreach (var s in Grid.Sockets)
                if (s.Name == name)
                    return new Vector2(KharDunCenarioAGridData.GridToWorldX(s.GridX), KharDunCenarioAGridData.GridToWorldZ(s.GridY));
            return fallback;
        }

        // ------------------------------------------------------------------ grid helpers
        public static int TileX(float x) => Mathf.FloorToInt(x / T);
        public static int TileY(float z) => KharDunCenarioAGridData.Height - 1 - Mathf.FloorToInt(z / T);

        public bool InGrid(int gx, int gy) => gx >= 0 && gy >= 0 && gx < KharDunCenarioAGridData.Width && gy < KharDunCenarioAGridData.Height;

        public static bool InHillRect(float x, float z)
        {
            float x0 = KharDunCenarioAGridData.MeditationHillMinX * T - 0.4f;
            float x1 = (KharDunCenarioAGridData.MeditationHillMaxX + 1) * T + 1.2f;
            float z0 = (KharDunCenarioAGridData.Height - 1 - KharDunCenarioAGridData.MeditationHillMaxY) * T - 1.1f;
            float z1 = (KharDunCenarioAGridData.Height - KharDunCenarioAGridData.MeditationHillMinY) * T + 0.4f;
            return x >= x0 && x <= x1 && z >= z0 && z <= z1;
        }

        private static bool InHillTiles(int gx, int gy) =>
            gx >= KharDunCenarioAGridData.MeditationHillMinX && gx <= KharDunCenarioAGridData.MeditationHillMaxX &&
            gy >= KharDunCenarioAGridData.MeditationHillMinY && gy <= KharDunCenarioAGridData.MeditationHillMaxY;

        /// <summary>Andável "plano" (fora da escadaria do morro do Valerius, que tem colisão própria).</summary>
        public bool IsFlatWalkTile(int gx, int gy)
        {
            if (!InGrid(gx, gy) || !Grid.Walkable[gx, gy]) return false;
            if (InHillTiles(gx, gy) && Grid.ElevationSteps[gx, gy] > 3) return false;
            return true;
        }

        public bool IsWalkableAt(float x, float z) => IsFlatWalkTile(TileX(x), TileY(z));

        public float GridYAt(float x, float z)
        {
            int gx = Mathf.Clamp(TileX(x), 0, KharDunCenarioAGridData.Width - 1);
            int gy = Mathf.Clamp(TileY(z), 0, KharDunCenarioAGridData.Height - 1);
            return Grid.GetWorldYAt(gx, gy);
        }

        // ------------------------------------------------------------------ ruído
        // Perlin 2D próprio (determinístico em qualquer plataforma/versão; mesmo formato 0..1 do Mathf.PerlinNoise).
        private static readonly int[] Perm = BuildPerm();

        private static int[] BuildPerm()
        {
            var p = new int[512];
            var r = new System.Random(1337);
            var b = new int[256];
            for (int i = 0; i < 256; i++) b[i] = i;
            for (int i = 255; i > 0; i--) { int j = r.Next(i + 1); int t = b[i]; b[i] = b[j]; b[j] = t; }
            for (int i = 0; i < 512; i++) p[i] = b[i & 255];
            return p;
        }

        private static float Grad(int h, float x, float y)
        {
            switch (h & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        public static float Noise01(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            xi &= 255; yi &= 255;
            float u = xf * xf * xf * (xf * (xf * 6f - 15f) + 10f);
            float v = yf * yf * yf * (yf * (yf * 6f - 15f) + 10f);
            int aa = Perm[Perm[xi] + yi], ab = Perm[Perm[xi] + yi + 1];
            int ba = Perm[Perm[xi + 1] + yi], bb = Perm[Perm[xi + 1] + yi + 1];
            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            float n = Lerp(x1, x2, v); // ~ -1..1
            return Clamp01(n * 0.5f + 0.5f);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float Fbm(float x, float z, int oct, float f0, float seed)
        {
            float a = 0.5f, f = f0, sum = 0f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += a * (Noise01(x * f + seed + 17.3f * i, z * f - seed + 31.7f * i) * 2f - 1f);
                norm += a;
                a *= 0.5f; f *= 2.03f;
            }
            return sum / norm; // ~ -1..1
        }

        private static float Ridged(float x, float z, int oct, float f0, float seed)
        {
            float a = 0.5f, f = f0, sum = 0f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                float n = 1f - Mathf.Abs(Noise01(x * f + seed + 11.1f * i, z * f + seed * 0.7f - 7.9f * i) * 2f - 1f);
                sum += a * n * n;
                norm += a;
                a *= 0.5f; f *= 2.11f;
            }
            return sum / norm; // 0..1
        }

        /// <summary>Dunas baixas (comprimento de onda 9–20 m), alongadas na direção do vento (de sudoeste).</summary>
        private static float Dune(float x, float z)
        {
            // v2 (terra seca): ondulação orgânica larga (25–60 m) + montículos médios (6–12 m) + sulcos de erosão
            float u = x * 0.80f + z * 0.60f;
            float v = -x * 0.60f + z * 0.80f;
            float broad = Fbm(u * 0.8f, v * 1.15f, 3, 0.022f, 8.1f);
            float mid = Fbm(x, z, 2, 0.11f, 3.3f);
            float gully = 1f - Mathf.Abs(Fbm(u * 0.5f, v * 1.6f, 2, 0.05f, 41.7f) * 2f);
            gully = Mathf.Clamp01(gully); gully = gully * gully * gully * gully;
            return broad * 1.25f + mid * 0.35f - gully * 0.45f;
        }

        // ------------------------------------------------------------------ construção
        private void Build()
        {
            int W = KharDunCenarioAGridData.Width, H = KharDunCenarioAGridData.Height;

            // 1) máscara andável e altura do grid por vértice
            var walk = new bool[Nx * Nz];
            var gy0 = new float[Nx * Nz];
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                float x = X0 + ix * Cell, z = Z0 + iz * Cell;
                int gx = TileX(x), gy = TileY(z);
                int k = iz * Nx + ix;
                walk[k] = IsFlatWalkTile(gx, gy);
                gy0[k] = InGrid(gx, gy) ? Grid.GetWorldYAt(gx, gy) : 6 * S;
            }

            // 2) distância assinada (m) até a fronteira andável/rocha (busca local, raio 7 m)
            int R = Mathf.CeilToInt(10f / Cell);
            var offs = new List<(int dx, int dz, float d)>();
            for (int dz = -R; dz <= R; dz++)
            for (int dx = -R; dx <= R; dx++)
            {
                float d = Mathf.Sqrt(dx * dx + dz * dz) * Cell;
                if (d <= R * Cell) offs.Add((dx, dz, d));
            }
            offs.Sort((a, b) => a.d.CompareTo(b.d));
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                int k = iz * Nx + ix;
                bool me = walk[k];
                float best = R * Cell + Cell;
                for (int i = 0; i < offs.Count; i++)
                {
                    var o = offs[i];
                    int jx = ix + o.dx, jz = iz + o.dz;
                    if (jx < 0 || jz < 0 || jx >= Nx || jz >= Nz) continue;
                    if (walk[jz * Nx + jx] != me) { best = o.d; break; }
                }
                _sd[k] = me ? -best : best;
            }

            // 2b) AAA Fase 1 (08/12): distância assinada SUAVIZADA (gaussiana 2,4 m) para a forma visual dos planaltos.
            //     A distância bruta vem dos retângulos do grid (cantos vivos = "tabuleiro"); a suavizada arredonda
            //     cantos convexos e côncavos. O andável/colisão lógica continua no grid (trava do passo 5).
            var sdVis = BlurField(_sd, VisualCornerSigma, VisualCornerSigma * 2.6f);

            // 3) altura andável suavizada (gaussiana normalizada só sobre o andável). AAA: sigma 1,1 -> 2,4 m
            //    = rampa longa (5–7 m) no lugar do degrau curto de 0,45 m.
            var hs = SmoothWalk(walk, gy0, WalkRampSigma, WalkRampSigma * 3.0f, out var hsDen);
            var hsWide = SmoothWalk(walk, gy0, 5.0f, 22.0f, out _); // estende a base por baixo da rocha (nunca NaN no mapa)
            // altura lógica da rocha (3..6 degraus, padrão "eef" por tile) suavizada: sem degrau de bloco no topo
            var all = new bool[Nx * Nz];
            for (int k = 0; k < all.Length; k++) all[k] = !walk[k];
            var cliffSmooth = SmoothWalk(all, gy0, 2.8f, 7.5f, out _);

            // 4) altura final
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                int k = iz * Nx + ix;
                float x = X0 + ix * Cell, z = Z0 + iz * Cell;
                float sd = sdVis[k];
                bool inGridRect = x >= 0f && z >= 0f && x <= Wm && z <= Hm;

                if (InHillRect(x, z))
                {
                    // morro do Valerius: maciço/trilha próprios em runtime; aqui só um chão plano por baixo
                    float hh = walk[k] ? gy0[k] : HillGroundY - 0.12f;
                    _h[k] = hh;
                    _rock[k] = walk[k] ? 0f : 0.6f;
                    _ao[k] = 0.85f;
                    continue;
                }

                float wide = !float.IsNaN(hsWide[k]) ? hsWide[k] : 2 * S;
                float baseH = !float.IsNaN(hs[k]) ? Mathf.Lerp(wide, hs[k], Mathf.Clamp01(hsDen[k] / 0.6f)) : wide;

                // dunas: fortes no deserto aberto do oeste, fracas nas trilhas; somem perto de sockets/props e da rocha
                float calm = CalmFactor(x, z);
                float zoneAmp = Mathf.Lerp(0.42f, 0.24f, Mathf.InverseLerp(0.75f * Wm, Wm, x));
                float edgeCalm = Mathf.Clamp01((-sd - 0.6f) / 2.5f);
                float dune = Dune(x, z) * zoneAmp * calm * (walk[k] ? edgeCalm : 1f);

                // borda orgânica: a fronteira (sd = 0) é deformada em ±0,45 m
                // assimétrica: recua até ~0,9 m para dentro da rocha (bolsões, saliências) e avança no máximo ~0,4 m
                float warpN = Fbm(x, z, 3, 0.22f, 51.2f) * 0.55f + Fbm(x, z, 2, 0.055f, 12.5f) * 0.85f;
                float warp = warpN > 0f ? warpN * 0.6f : warpN * 2.4f; // baías largas recuando na encosta (tile v2 = 3,2 m)
                // AAA: ondulação de baixa frequência (30–60 m) na borda do planalto: a linha reta do grid vira costa
                // (avança no máximo ~0,7 m sobre o andável; recua até ~3,5 m para dentro da rocha)
                float lowF = Fbm(x, z, 2, 0.021f, 133.7f) + Fbm(x, z, 2, 0.047f, 71.3f) * 0.5f;
                warp += lowF > 0f ? lowF * 0.45f : lowF * 1.6f;
                float dw = sd + warp;
                float faceW = 2.3f + 2.2f * (Fbm(x, z, 2, 0.13f, 77.7f) * 0.5f + 0.5f); // barranco de terra (não paredão)
                float t = Smooth(0.05f, faceW, dw);

                // topo do planalto: altura do grid da rocha + 0,9..2,6 m, mais alto longe da borda, ridged de basalto
                float cg = !float.IsNaN(cliffSmooth[k]) ? cliffSmooth[k] : gy0[k];
                float cliffY = Mathf.Max(cg, baseH + 1.35f);
                float ridged = Ridged(x, z, 4, 0.19f, 5.5f);
                float broad = Fbm(x, z, 3, 0.05f, 21.9f) * 0.5f + 0.5f;
                float interior = Mathf.Clamp01((dw - faceW) / 4.5f);
                float outcrop = Smooth(0.60f, 0.82f, ridged * 0.7f + broad * 0.45f);
                float top = cliffY + 0.35f + broad * 1.0f + interior * (0.7f + broad * 1.1f) + (ridged - 0.45f) * (0.35f + 1.1f * outcrop);
                // estratos discretos na face (basalto em camadas, sem degrau de grid)
                float strata = Mathf.Sin((x * 0.21f - z * 0.17f) * 1.7f + top * 3.1f) * 0.06f * t * (1f - t) * 4f;

                float hWalk = baseH + dune;
                // pé da rocha: o andável sobe só até 0,25 m nos últimos 0,5 m (colisão não "bate" na parede)
                float h = Mathf.Lerp(hWalk, top, t) + strata;

                if (!inGridRect)
                {
                    float s = OutsideDistance(x, z);
                    h = OuterHeight(x, z, s, h);
                    t = Mathf.Max(t, Smooth(0f, 3f, s));
                }

                _h[k] = h;
                // rocha: pela subida da face; cinza assentada nos topos planos é decidida no shader pela normal
                // v2: rocha só em afloramentos (ridged alto) dos maciços, nas bordas fora do grid e perto da caverna
                float caveRock = Smooth(0.80f * Wm, 0.93f * Wm, x);
                _rock[k] = Smooth(0.15f, 0.7f, t) * Mathf.Max(outcrop, caveRock * 0.85f);
                if (!inGridRect) _rock[k] = Mathf.Max(_rock[k], Smooth(2f, 9f, OutsideDistance(x, z)));
                // oclusão falsa: pé dos paredões e frestas mais escuros
                float foot = walk[k] ? Mathf.Clamp01(1f - (-dw) / 1.6f) : 0f;
                float crev = (1f - ridged) * t;
                _ao[k] = Mathf.Clamp01(1f - 0.38f * foot - 0.35f * crev * crev);
            }

            // 5) garantia de jogabilidade: no andável plano o desvio do grid fica limitado
            for (int k = 0; k < _h.Length; k++)
            {
                if (!walk[k]) continue;
                float lo = gy0[k] - MaxWalkDeviation, hi = gy0[k] + MaxWalkDeviation;
                if (_h[k] < lo) _h[k] = lo;
                if (_h[k] > hi) _h[k] = hi;
            }
        }

        private float[] SmoothWalk(bool[] walk, float[] y, float sigma, float radius, out float[] density)
        {
            int r = Mathf.CeilToInt(radius / Cell);
            var kern = new float[2 * r + 1];
            for (int i = -r; i <= r; i++) kern[i + r] = Mathf.Exp(-(i * Cell) * (i * Cell) / (2f * sigma * sigma));
            int n = Nx * Nz;
            var num = new float[n]; var den = new float[n];
            var tn = new float[n]; var td = new float[n];
            for (int k = 0; k < n; k++) { if (walk[k]) { num[k] = y[k]; den[k] = 1f; } }
            // separável: X
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                float a = 0f, b = 0f;
                for (int i = -r; i <= r; i++)
                {
                    int jx = ix + i; if (jx < 0 || jx >= Nx) continue;
                    int j = iz * Nx + jx; float w = kern[i + r];
                    a += num[j] * w; b += den[j] * w;
                }
                tn[iz * Nx + ix] = a; td[iz * Nx + ix] = b;
            }
            var outv = new float[n];
            density = new float[n];
            float kSum = 0f; for (int i = 0; i < kern.Length; i++) kSum += kern[i];
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                float a = 0f, b = 0f;
                for (int i = -r; i <= r; i++)
                {
                    int jz = iz + i; if (jz < 0 || jz >= Nz) continue;
                    int j = jz * Nx + ix; float w = kern[i + r];
                    a += tn[j] * w; b += td[j] * w;
                }
                outv[iz * Nx + ix] = b > 0.02f ? a / b : float.NaN;
                density[iz * Nx + ix] = b / (kSum * kSum);
            }
            return outv;
        }

        private float CalmFactor(float x, float z)
        {
            float best = 99f;
            for (int i = 0; i < _calmPoints.Count; i++)
            {
                float dx = x - _calmPoints[i].x, dz = z - _calmPoints[i].y;
                float d2 = dx * dx + dz * dz;
                if (d2 < best * best) best = Mathf.Sqrt(d2);
            }
            return Smooth(1.6f, 4.5f, best);
        }

        private float OutsideDistance(float x, float z)
        {
            float dx = Mathf.Max(0f, Mathf.Max(-x, x - Wm));
            float dz = Mathf.Max(0f, Mathf.Max(-z, z - Hm));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Montanhas fora do grid. <paramref name="edgeH"/> = altura que a fórmula interna daria (continuidade na borda).
        /// Sul (z &lt; 0) e oeste (x &lt; 0) ficam do lado da câmera tática (yaw 45°): abaixo do raio da câmera até 15 m.
        /// </summary>
        public float OuterHeight(float x, float z, float s, float edgeH)
        {
            float ridged = Ridged(x, z, 5, 0.045f, 91.3f);
            float broad = Fbm(x, z, 3, 0.018f, 44.4f) * 0.5f + 0.5f;
            // AAA Fase 1: paredão de cratera 10–30 m (era 6–22 m). A câmera gira 360° (Q/E), então TODO lado pode ser
            // "lado da câmera": a faixa perto do grid (s < CameraBandMeters) fica abaixo do raio câmera->herói
            // (pitch 48°, distância até 23 m => ~1 m de subida por metro); depois da câmera o paredão sobe livre.
            float rise = (10f + broad * 15f) * (1f - Mathf.Exp(-s / 9f)) + ridged * 5f * Smooth(0f, 10f, s);
            float h = Mathf.Lerp(edgeH, Mathf.Max(edgeH, 3.2f) + rise, Smooth(0f, 4f, s));
            // lado da câmera padrão (yaw 45° => câmera a sudoeste do herói): sul e oeste ficam sob o raio câmera->herói;
            // norte e leste (fundo da tela) sobem íngremes logo (paredão que fecha o quadro).
            float camSide = Mathf.Max(Mathf.Clamp01(-z / 1f), Mathf.Clamp01(-x / 1f)); // lado da câmera inteiro já a 1 m da borda
            float cap = Mathf.Lerp(FarSideCap(s), CameraRayCap(s), camSide) + ridged * 0.6f;
            float free = Smooth(CameraBandMeters - 3f, CameraBandMeters + 2f, s);
            h = Mathf.Lerp(Mathf.Min(h, cap), h, free);
            return h;
        }

        /// <summary>Faixa (m fora do grid) que pode ficar entre a câmera tática e o herói em qualquer giro.</summary>
        public const float CameraBandMeters = 15f;
        public const float VisualCornerSigma = 2.4f;
        public const float WalkRampSigma = 2.4f;

        /// <summary>Altura máxima das montanhas a <paramref name="s"/> m fora do grid para não tampar o herói na borda.</summary>
        public static float CameraRayCap(float s) => 1.0f + 0.95f * s;
        /// <summary>Fundo da tela (norte/leste): sobe rápido, mas não vira parede vertical colada no grid.</summary>
        public static float FarSideCap(float s) => 2.6f + 1.8f * s;

        // ------------------------------------------------------------------ faixas de bioma (AAA Fase 1)
        // A1 nave (areia clara) | A2 areia + pedra | A3 rocha | A4 rocha escura "Char" com veio ciano | A5 entrada da caverna.
        // Coordenada da faixa = X do mundo deformado por ruído largo (transição orgânica, nunca linha reta).
        // O shader PlanetDiscover/KharDun/DryEarth lê esta coordenada do UV1.x da malha (mesma fórmula = vegetação bate com o chão).
        public static readonly float[] BandEdges = { 52f, 104f, 152f, 194f };
        public const float BandSoft = 11f;

        public static float BandCoord(float x, float z) =>
            x + Fbm(x, z, 3, 0.011f, 63.1f) * 26f + Fbm(x, z, 2, 0.043f, 17.9f) * 7f;

        /// <summary>Pesos das 5 faixas (somam 1) no ponto.</summary>
        public static void BandWeights(float x, float z, float[] w5)
        {
            float b = BandCoord(x, z);
            float prev = 1f;
            for (int i = 0; i < 4; i++)
            {
                float t = Smooth(BandEdges[i] - BandSoft, BandEdges[i] + BandSoft, b);
                w5[i] = prev * (1f - t);
                prev *= t;
            }
            w5[4] = prev;
        }

        private float[] BlurField(float[] src, float sigma, float radius)
        {
            int r = Mathf.CeilToInt(radius / Cell);
            var kern = new float[2 * r + 1];
            float ks = 0f;
            for (int i = -r; i <= r; i++) { kern[i + r] = Mathf.Exp(-(i * Cell) * (i * Cell) / (2f * sigma * sigma)); ks += kern[i + r]; }
            for (int i = 0; i < kern.Length; i++) kern[i] /= ks;
            int n = Nx * Nz;
            var tmp = new float[n];
            var outv = new float[n];
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                float a = 0f;
                for (int i = -r; i <= r; i++) { int jx = Mathf.Clamp(ix + i, 0, Nx - 1); a += src[iz * Nx + jx] * kern[i + r]; }
                tmp[iz * Nx + ix] = a;
            }
            for (int iz = 0; iz < Nz; iz++)
            for (int ix = 0; ix < Nx; ix++)
            {
                float a = 0f;
                for (int i = -r; i <= r; i++) { int jz = Mathf.Clamp(iz + i, 0, Nz - 1); a += tmp[jz * Nx + ix] * kern[i + r]; }
                outv[iz * Nx + ix] = a;
            }
            return outv;
        }

        private static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ consultas
        public int Index(int ix, int iz) => iz * Nx + ix;
        public float HeightAtVertex(int ix, int iz) => _h[iz * Nx + ix];
        public float RockAtVertex(int ix, int iz) => _rock[iz * Nx + ix];
        public float AoAtVertex(int ix, int iz) => _ao[iz * Nx + ix];
        public float SignedDistAtVertex(int ix, int iz) => _sd[iz * Nx + ix];
        public Vector3 VertexPos(int ix, int iz) => new Vector3(X0 + ix * Cell, _h[iz * Nx + ix], Z0 + iz * Cell);

        /// <summary>Altura bilinear na malha fina (fora dela usa a fórmula das montanhas).</summary>
        public float HeightAt(float x, float z)
        {
            float fx = (x - X0) / Cell, fz = (z - Z0) / Cell;
            if (fx < 0f || fz < 0f || fx > Nx - 1 || fz > Nz - 1)
            {
                float cx = Mathf.Clamp(x, X0, X0 + (Nx - 1) * Cell), cz = Mathf.Clamp(z, Z0, Z0 + (Nz - 1) * Cell);
                float hb = HeightAt(cx, cz);
                float s = OutsideDistance(x, z);
                return OuterHeight(x, z, s, hb);
            }
            int ix = Mathf.Min(Nx - 2, Mathf.FloorToInt(fx));
            int iz = Mathf.Min(Nz - 2, Mathf.FloorToInt(fz));
            float tx = fx - ix, tz = fz - iz;
            float a = _h[iz * Nx + ix], b = _h[iz * Nx + ix + 1];
            float c = _h[(iz + 1) * Nx + ix], d = _h[(iz + 1) * Nx + ix + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        public float SignedDistAt(float x, float z)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((x - X0) / Cell), 0, Nx - 1);
            int iz = Mathf.Clamp(Mathf.RoundToInt((z - Z0) / Cell), 0, Nz - 1);
            return _sd[iz * Nx + ix];
        }

        /// <summary>Normal pela diferença central da altura.</summary>
        public Vector3 NormalAtVertex(int ix, int iz)
        {
            int x0 = Mathf.Max(0, ix - 1), x1 = Mathf.Min(Nx - 1, ix + 1);
            int z0 = Mathf.Max(0, iz - 1), z1 = Mathf.Min(Nz - 1, iz + 1);
            float dx = (_h[iz * Nx + x1] - _h[iz * Nx + x0]) / ((x1 - x0) * Cell);
            float dz = (_h[z1 * Nx + ix] - _h[z0 * Nx + ix]) / ((z1 - z0) * Cell);
            return new Vector3(-dx, 1f, -dz).normalized;
        }
    }
}
