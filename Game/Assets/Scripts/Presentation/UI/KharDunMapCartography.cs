using System;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Motor cartografico AAA de terreno, batimetria, relevo direcional NW, curvas de nivel
    /// e sombras organicas para o minimapa e mapa expandido [M] (estilo Diablo IV / Elden Ring).
    /// 100% deterministico e bit-a-bit identico entre bake completo e bake fatiado por linhas.
    /// </summary>
    public static class KharDunMapCartography
    {
        // Luz direcional elevada vinda do Noroeste (-X oeste, +Y norte, +Z acima)
        private const float LightDirX = -0.65f;
        private const float LightDirY = 0.72f;
        private const float LightDirZ = 0.45f;
        private static readonly float LightNormX;
        private static readonly float LightNormY;
        private static readonly float LightNormZ;

        // Pesos 5x5 Gaussianos precomputados (evita Mathf.Exp no laco interno por celula)
        private static readonly float[] Gauss5x5 = new float[25];
        private static readonly float[] OccGauss5x5 = new float[25];

        static KharDunMapCartography()
        {
            float len = Mathf.Sqrt(LightDirX * LightDirX + LightDirY * LightDirY + LightDirZ * LightDirZ);
            LightNormX = LightDirX / len;
            LightNormY = LightDirY / len;
            LightNormZ = LightDirZ / len;

            float sum = 0f;
            int idx = 0;
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    float w = Mathf.Exp(-(dx * dx + dy * dy) / 3.2f);
                    Gauss5x5[idx++] = w;
                    sum += w;
                }
            }

            float invSum = 1f / sum;
            for (int i = 0; i < 25; i++)
                OccGauss5x5[i] = Gauss5x5[i] * invSum;
        }

        private readonly struct TerrainSliceCache
        {
            public readonly bool[] Walk;
            public readonly int[] Elev;
            public readonly int Width;
            public readonly int YMin;
            public readonly int YMax;

            public TerrainSliceCache(bool[] walk, int[] elev, int width, int yMin, int yMax)
            {
                Walk = walk;
                Elev = elev;
                Width = width;
                YMin = yMin;
                YMax = yMax;
            }

            public bool IsWalkable(int x, int y)
            {
                if (Walk == null || x < 0 || x >= Width || y < YMin || y > YMax)
                    return false;
                return Walk[(y - YMin) * Width + x];
            }

            public int Elevation(int x, int y)
            {
                if (Elev == null || x < 0 || x >= Width || y < YMin || y > YMax)
                    return 0;
                return Elev[(y - YMin) * Width + x];
            }
        }

        /// <summary>
        /// Preenche as linhas [y0, y1) usando a paleta padrao de Cratera ou Caverna de Khar-Dun.
        /// </summary>
        public static void BakeRows(Color32[] px, WalkGridNavGraph nav, bool cave, int pad, int ppc, int y0, int y1)
        {
            KharDunMapPalette palette = KharDunMapThemeCatalog.Get(
                cave ? KharDunMapBiomeId.KharDunCaverna : KharDunMapBiomeId.KharDunCratera);
            BakeRows(px, nav, palette, pad, ppc, y0, y1);
        }

        /// <summary>
        /// Preenche as linhas [y0, y1) com relevo cartografico suavizado, curvas de nivel, batimetria
        /// abissal, reticulo dourado sutil e bordas biseladas com cantos arredondados.
        /// Deterministico e bit-a-bit identico em chamada unica [0, H) ou fatiada (4, 5 ou N linhas).
        /// </summary>
        public static void BakeRows(Color32[] px, WalkGridNavGraph nav, KharDunMapPalette palette, int pad, int ppc, int y0, int y1)
        {
            if (px == null || nav == null || ppc <= 0 || nav.Width <= 0 || nav.Height <= 0)
                return;

            int cw = nav.Width + 2 * pad;
            int ch = nav.Height + 2 * pad;
            int w = cw * ppc;
            int h = ch * ppc;
            int pyStart = Mathf.Max(0, y0);
            int pyEnd = Mathf.Min(h, y1);
            if (pyStart >= pyEnd || px.Length < w * h)
                return;

            int maxStepDelta = Mathf.Max(1, nav.MaxStepDelta);

            // Faixa local [gyMin - 2 .. gyMax + 2] garante dependencias exatas de elevacao suavizada,
            // gradientes e ocupacao 5x5 sem divergir entre chamadas completas e fatiadas.
            int gyA = (nav.Height - 1) - (pyStart / ppc - pad);
            int gyB = (nav.Height - 1) - ((pyEnd - 1) / ppc - pad);
            int rawMin = Mathf.Min(gyA, gyB);
            int rawMax = Mathf.Max(gyA, gyB);

            // Cache de terreno para [rawMin - 4 .. rawMax + 4]: cobre ComputeSmoothWalkableElevation
            // e ComputeSmoothOccupancy (faixa raw +/- 2 com janela +/- 2 -> raw +/- 4), alem de
            // SampleCellGradient (raw +/- 2) e cantos/vizinhos imediatos (raw +/- 1).
            int cacheYMin = Mathf.Max(0, rawMin - 4);
            int cacheYMax = Mathf.Min(nav.Height - 1, rawMax + 4);
            int cacheRows = cacheYMax >= cacheYMin ? (cacheYMax - cacheYMin + 1) : 0;
            bool[] cacheWalk = cacheRows > 0 ? new bool[nav.Width * cacheRows] : null;
            int[] cacheElev = cacheRows > 0 ? new int[nav.Width * cacheRows] : null;
            if (cacheWalk != null)
            {
                for (int sy = cacheYMin; sy <= cacheYMax; sy++)
                {
                    int rowOff = (sy - cacheYMin) * nav.Width;
                    for (int sx = 0; sx < nav.Width; sx++)
                    {
                        bool isWalk = nav.IsTerrainWalkable(sx, sy);
                        cacheWalk[rowOff + sx] = isWalk;
                        if (isWalk)
                            cacheElev[rowOff + sx] = nav.Elevation(sx, sy);
                    }
                }
            }
            TerrainSliceCache cache = new TerrainSliceCache(cacheWalk, cacheElev, nav.Width, cacheYMin, cacheYMax);

            int elevYMin = Mathf.Max(0, rawMin - 2);
            int elevYMax = Mathf.Min(nav.Height - 1, rawMax + 2);
            int elevRows = elevYMax >= elevYMin ? (elevYMax - elevYMin + 1) : 0;
            float[] smoothElev = elevRows > 0 ? new float[nav.Width * elevRows] : null;
            if (smoothElev != null)
            {
                for (int sy = elevYMin; sy <= elevYMax; sy++)
                {
                    int rowOff = (sy - elevYMin) * nav.Width;
                    for (int sx = 0; sx < nav.Width; sx++)
                        smoothElev[rowOff + sx] = ComputeSmoothWalkableElevation(in cache, sx, sy, maxStepDelta);
                }
            }

            // Ocupacao continua abrange margem de 2 celulas fora do grid para aneis de batimetria suaves.
            const int occX0 = -2;
            int occX1 = nav.Width + 1;
            int occW = occX1 - occX0 + 1;
            int occYMin = Mathf.Max(-2, rawMin - 2);
            int occYMax = Mathf.Min(nav.Height + 1, rawMax + 2);
            int occRows = occYMax >= occYMin ? (occYMax - occYMin + 1) : 0;
            float[] occSmooth = occRows > 0 ? new float[occW * occRows] : null;
            if (occSmooth != null)
            {
                for (int sy = occYMin; sy <= occYMax; sy++)
                {
                    int rowOff = (sy - occYMin) * occW;
                    for (int sx = occX0; sx <= occX1; sx++)
                        occSmooth[rowOff + (sx - occX0)] = ComputeSmoothOccupancy(in cache, sx, sy);
                }
            }

            float invPpc = 1f / ppc;
            float coreW = Mathf.Max(0.065f, 0.52f * invPpc);
            float outerW = Mathf.Max(coreW + 0.01f, 1.45f * invPpc);
            float shoulderW = Mathf.Max(outerW + 0.02f, 2.50f * invPpc);
            float aaHalf = 0.65f * invPpc;
            float elevSpan = palette.IsCave ? 4.2f : 5.5f;
            float invElevSpan = 1f / elevSpan;
            const float contourFreq = 1.0f;
            const float voidRingFreq = 4.5f;

            for (int py = pyStart; py < pyEnd; py++)
            {
                int cyTex = py / ppc;
                int gy = (nav.Height - 1) - (cyTex - pad);
                int pyMod = py % ppc;
                float fy = (pyMod + 0.5f) * invPpc;
                float v = 1f - fy;
                float wy = (py + 0.5f) * invPpc;
                int rowBase = py * w;
                bool isGridY = pyMod == 0 && (cyTex % 8 == 0);
                int distGridY = MinDistToMultiple(py, ppc * 8);

                for (int pxi = 0; pxi < w; pxi++)
                {
                    int cxTex = pxi / ppc;
                    int gx = cxTex - pad;
                    int pxMod = pxi % ppc;
                    float fx = (pxMod + 0.5f) * invPpc;
                    float u = fx;
                    float wx = (pxi + 0.5f) * invPpc;
                    bool isGridX = pxMod == 0 && (cxTex % 8 == 0);
                    int distGridX = MinDistToMultiple(pxi, ppc * 8);

                    bool walk = cache.IsWalkable(gx, gy);
                    Color finalColor;
                    float rimAmt = 0f;

                    if (!walk)
                    {
                        SampleOccupancyBilinear(occSmooth, occX0, occW, occYMin, occYMax, gx, gy, fx, fy,
                            out float occ, out float doccX, out float doccN);
                        finalColor = ShadeVoidAndBathymetry(palette, wx, wy, occ, doccX, doccN, invPpc, voidRingFreq);

                        // Suaviza o canto concavo dentro da celula de parede apenas onde 3 de 4 celulas no vertice sao andaveis
                        if (occ > 0.25f)
                        {
                            float wNW = CornerWalkableOcc(in cache, gx, gy);
                            float wNE = CornerWalkableOcc(in cache, gx + 1, gy);
                            float wSW = CornerWalkableOcc(in cache, gx, gy + 1);
                            float wSE = CornerWalkableOcc(in cache, gx + 1, gy + 1);
                            if (wNW > 0.5f || wNE > 0.5f || wSW > 0.5f || wSE > 0.5f)
                            {
                                float mOcc = (wNW * (1f - u) + wNE * u) * (1f - v) + (wSW * (1f - u) + wSE * u) * v;
                                float dmdu = (wNE - wNW) * (1f - v) + (wSE - wSW) * v;
                                float dmdv = (wSW - wNW) * (1f - u) + (wSE - wNE) * u;
                                float grad = Mathf.Sqrt(dmdu * dmdu + dmdv * dmdv);
                                if (grad > 1e-4f)
                                {
                                    float dSigned = (mOcc - 0.50f) / grad;
                                    if (dSigned > -aaHalf)
                                    {
                                        float adjElev = SampleNeighborFloorElev(in cache, gx, gy);
                                        float tAdj = Mathf.Clamp01(adjElev * invElevSpan);
                                        Color adjFloor = tAdj < 0.5f
                                            ? LerpColor(palette.FloorLow, palette.FloorMid, tAdj * 2f)
                                            : LerpColor(palette.FloorMid, palette.FloorHigh, (tAdj - 0.5f) * 2f);
                                        adjFloor = LerpColor(adjFloor, palette.ReliefShadow, 0.22f);
                                        float cover = SmoothStep(-aaHalf, aaHalf, dSigned);
                                        Color inner = dSigned <= coreW
                                            ? palette.WallRim
                                            : LerpColor(adjFloor, palette.WallRim, 1f - SmoothStep(coreW, outerW, dSigned));
                                        finalColor = LerpColor(finalColor, inner, cover);
                                        rimAmt = Mathf.Max(rimAmt, cover * (dSigned <= outerW ? 1f : 0f));
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        int myElev = cache.Elevation(gx, gy);
                        bool bW = IsImpassableBoundary(in cache, myElev, maxStepDelta, gx - 1, gy);
                        bool bE = IsImpassableBoundary(in cache, myElev, maxStepDelta, gx + 1, gy);
                        bool bN = IsImpassableBoundary(in cache, myElev, maxStepDelta, gx, gy - 1);
                        bool bS = IsImpassableBoundary(in cache, myElev, maxStepDelta, gx, gy + 1);

                        // SDF bilinear Marching-Squares: bordas retas exatas + curvas diagonais 100% sem escada
                        float dEdge = ComputeMarchingSquaresEdgeDistance(
                            in cache, myElev, maxStepDelta, gx, gy, u, v, bW, bE, bN, bS, out float wallNx, out float wallNy);

                        // Elevacao interpolada bilinearmente e gradiente continuo (sem costuras de celula)
                        float offX = u - 0.5f;
                        float offY = v - 0.5f;
                        int nxCell = gx + (offX >= 0f ? 1 : -1);
                        int nyCell = gy + (offY >= 0f ? 1 : -1);
                        float ax = Mathf.Abs(offX);
                        float ay = Mathf.Abs(offY);

                        float e00 = ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, gx, gy, myElev);
                        float e10 = IsImpassableBoundary(in cache, myElev, maxStepDelta, nxCell, gy)
                            ? e00
                            : ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, nxCell, gy, e00);
                        float e01 = IsImpassableBoundary(in cache, myElev, maxStepDelta, gx, nyCell)
                            ? e00
                            : ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, gx, nyCell, e00);
                        float e11 = IsImpassableBoundary(in cache, myElev, maxStepDelta, nxCell, nyCell)
                            ? 0.5f * (e10 + e01)
                            : ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, nxCell, nyCell, 0.5f * (e10 + e01));

                        float se = (e00 * (1f - ax) + e10 * ax) * (1f - ay) + (e01 * (1f - ax) + e11 * ax) * ay;

                        // Gradiente C0-continuo interpolado entre centros vizinhos validos
                        SampleCellGradient(in cache, smoothElev, elevYMin, elevYMax, maxStepDelta, gx, gy, myElev, e00, out float gx00, out float gy00);
                        float gx10 = gx00, gy10 = gy00;
                        if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, nxCell, gy))
                            SampleCellGradient(in cache, smoothElev, elevYMin, elevYMax, maxStepDelta, nxCell, gy, cache.Elevation(nxCell, gy), e10, out gx10, out gy10);
                        float gx01 = gx00, gy01 = gy00;
                        if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, gx, nyCell))
                            SampleCellGradient(in cache, smoothElev, elevYMin, elevYMax, maxStepDelta, gx, nyCell, cache.Elevation(gx, nyCell), e01, out gx01, out gy01);
                        float gx11 = 0.5f * (gx10 + gx01), gy11 = 0.5f * (gy10 + gy01);
                        if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, nxCell, nyCell))
                            SampleCellGradient(in cache, smoothElev, elevYMin, elevYMax, maxStepDelta, nxCell, nyCell, cache.Elevation(nxCell, nyCell), e11, out gx11, out gy11);

                        float dedx = (gx00 * (1f - ax) + gx10 * ax) * (1f - ay) + (gx01 * (1f - ax) + gx11 * ax) * ay;
                        float dedn = (gy00 * (1f - ax) + gy10 * ax) * (1f - ay) + (gy01 * (1f - ax) + gy11 * ax) * ay;

                        // Gradiente hipsometrico FloorLow -> FloorMid -> FloorHigh
                        float elevNorm = Mathf.Clamp01(se * invElevSpan);
                        Color floorCol = elevNorm < 0.5f
                            ? LerpColor(palette.FloorLow, palette.FloorMid, elevNorm * 2f)
                            : LerpColor(palette.FloorMid, palette.FloorHigh, (elevNorm - 0.5f) * 2f);

                        // Sombreamento direcional NW (hillshading suave)
                        const float slopeScale = 0.62f;
                        float nx = -dedx * slopeScale;
                        float ny = -dedn * slopeScale;
                        float nLenInv = 1f / Mathf.Sqrt(nx * nx + ny * ny + 1f);
                        float ndl = (nx * LightNormX + ny * LightNormY + LightNormZ) * nLenInv;
                        float shade = Mathf.Clamp((ndl - LightNormZ) * 0.48f, -0.17f, 0.17f);
                        if (shade > 0f)
                        {
                            float lift = shade * 2.5f;
                            Color sunlit = new Color(
                                Mathf.Min(1f, floorCol.r * 1.18f + 0.022f),
                                Mathf.Min(1f, floorCol.g * 1.14f + 0.016f),
                                Mathf.Min(1f, floorCol.b * 1.07f),
                                1f);
                            floorCol = LerpColor(floorCol, sunlit, Mathf.Clamp01(lift));
                        }
                        else if (shade < 0f)
                        {
                            float dim = 1f + shade * 0.92f;
                            floorCol = new Color(floorCol.r * dim, floorCol.g * dim, floorCol.b * dim, 1f);
                        }

                        // Modulacao pictorica de baixa frequencia (lavagem quente/fria organica em planicies amplas)
                        float washNoise = Fbm2(wx * 0.082f + 1.7f, wy * 0.082f + 6.3f);
                        float tempNoise = Fbm2(wx * 0.112f + 29.4f, wy * 0.112f + 14.8f);
                        float washCentered = Mathf.Clamp((washNoise - 0.5f) * 2.15f, -1f, 1f);
                        float tempCentered = Mathf.Clamp((tempNoise - 0.5f) * 2.10f, -1f, 1f);

                        // Granulacao continua por value-noise + micro-grao delicado de pergaminho (sem stippling duro)
                        float macroNoise = Fbm2(wx * 0.28f + 9.2f, wy * 0.28f + 4.1f);
                        float fineNoise = ValueNoise(wx * 1.65f + 23.7f, wy * 1.65f + 13.4f);
                        float microGrain = ValueNoise(wx * 3.40f + 57.3f, wy * 3.40f + 41.9f);
                        float grainMul = 1f
                            + (macroNoise - 0.5f) * 0.105f
                            + (fineNoise - 0.5f) * 0.060f
                            + (microGrain - 0.5f) * 0.032f;
                        if (!palette.IsCave)
                        {
                            float strata = ValueNoise(wx * 0.72f + wy * 0.34f + 3.5f, wy * 1.12f - wx * 0.22f + 1.9f);
                            grainMul += (strata - 0.5f) * 0.044f;
                        }

                        // Mistura suave entre tons do proprio bioma para variar luminancia (~+/-0.05..0.07) sem saturar
                        if (washCentered > 0f)
                            floorCol = LerpColor(floorCol, palette.FloorHigh, washCentered * 0.28f);
                        else if (washCentered < 0f)
                            floorCol = LerpColor(floorCol, palette.FloorLow, -washCentered * 0.34f);

                        // Deriva termica sutil (bolsoes ensolarados quentes vs reentrancias frias em ardosia)
                        float warmShift = tempCentered * (palette.IsCave ? 0.040f : 0.055f);
                        float coolShift = -tempCentered * (palette.IsCave ? 0.042f : 0.045f);
                        float washLum = 1f + washCentered * (palette.IsCave ? 0.085f : 0.105f);
                        floorCol = new Color(
                            Mathf.Clamp01(floorCol.r * grainMul * washLum * (1f + warmShift)),
                            Mathf.Clamp01(floorCol.g * grainMul * washLum * (1f + warmShift * 0.30f)),
                            Mathf.Clamp01(floorCol.b * grainMul * washLum * (1f + coolShift)),
                            1f);

                        // Curvas de nivel topograficas suaves (+25% mais nitidas em encostas; ocultas em rampas de 1 degrau)
                        float gradMag = Mathf.Sqrt(dedx * dedx + dedn * dedn);
                        float slopeFade = SmoothStep(0.24f, 0.52f, gradMag);
                        if (slopeFade > 0.001f)
                        {
                            float contourVal = se * contourFreq;
                            float frac = contourVal - Mathf.Floor(contourVal);
                            float distToIso = Mathf.Min(frac, 1f - frac);
                            float gradPerPx = gradMag * contourFreq * invPpc;
                            float lineDistPx = gradPerPx > 1e-4f ? distToIso / gradPerPx : 10f;
                            float aaLine = 1f - SmoothStep(0.28f, 1.26f, lineDistPx);
                            if (aaLine > 0.001f)
                            {
                                bool isMajor = (Mathf.RoundToInt(contourVal) & 1) == 0;
                                float lineAlpha = aaLine * slopeFade * (isMajor ? 0.48f : 0.32f);
                                floorCol = LerpColor(floorCol, isMajor ? palette.ContourMajor : palette.ContourMinor, lineAlpha);
                            }
                        }

                        // Ondulacoes sutis de dunas ao vento (ou estratos de rocha em caverna) + fios de contorno quebrados
                        float plainFade = (1f - slopeFade) * SmoothStep(0.35f, 1.45f, dEdge);
                        if (plainFade > 0.001f)
                        {
                            floorCol = ApplyPainterlyPlainWisps(floorCol, palette, wx, wy, invPpc, plainFade);
                        }

                        // Oclusao ambiente interna seguindo a curva suave dEdge (~0.55 celula; SE mais denso que NW)
                        if (dEdge < 0.62f)
                        {
                            float dirWeight = 0.84f + 0.16f * (wallNx * 0.707f + wallNy * 0.707f);
                            float ao = SmoothStep(0.58f, 0f, Mathf.Max(0f, dEdge)) * dirWeight;
                            if (ao > 0.001f)
                                floorCol = LerpColor(floorCol, palette.ReliefShadow, ao * 0.38f);
                        }

                        // Reticulo dourado cartografico aplicado antes do aro gravado para nunca escurecer a borda
                        bool isCrossWalk = (distGridX == 0 && distGridY <= 2) || (distGridY == 0 && distGridX <= 2);
                        if (isCrossWalk)
                            floorCol = LerpColor(floorCol, palette.GridInk, 0.22f);
                        else if (isGridX || isGridY)
                            floorCol = LerpColor(floorCol, palette.GridInk, 0.08f);

                        // Ombro interno suave + aro gravado fino nas bordas reais de parede/penhasco
                        if (dEdge < shoulderW)
                        {
                            float innerLip = (1f - SmoothStep(coreW, shoulderW, Mathf.Max(coreW, dEdge))) * 0.22f;
                            if (innerLip > 0.001f)
                                floorCol = LerpColor(floorCol, palette.WallRimInner, innerLip);
                        }

                        if (dEdge < 0f)
                        {
                            Color rockCol = ComputeBevelOutsideColor(in cache, occSmooth, occX0, occW, occYMin, occYMax, palette, gx, gy, fx, fy, wx, wy, invPpc, voidRingFreq, invElevSpan);
                            if (dEdge < -aaHalf)
                            {
                                finalColor = rockCol;
                            }
                            else
                            {
                                float cover = SmoothStep(-aaHalf, aaHalf, dEdge);
                                finalColor = LerpColor(rockCol, palette.WallRim, cover);
                                rimAmt = cover;
                            }
                        }
                        else if (dEdge <= coreW)
                        {
                            rimAmt = 1f;
                            finalColor = palette.WallRim;
                        }
                        else if (dEdge < outerW)
                        {
                            rimAmt = 1f - SmoothStep(coreW, outerW, dEdge);
                            finalColor = LerpColor(floorCol, palette.WallRim, rimAmt);
                        }
                        else
                        {
                            finalColor = floorCol;
                        }
                    }

                    // Reticulo discreto tambem no vazio/batimetria (nunca toca centros de celula)
                    if (!walk && rimAmt < 0.15f)
                    {
                        bool isCross = (distGridX == 0 && distGridY <= 2) || (distGridY == 0 && distGridX <= 2);
                        if (isCross)
                            finalColor = LerpColor(finalColor, palette.GridInk, 0.16f);
                        else if (isGridX || isGridY)
                            finalColor = LerpColor(finalColor, palette.GridInk, 0.045f);
                    }

                    px[rowBase + pxi] = ToOpaqueColor32(finalColor);
                }
            }
        }

        /// <summary>
        /// Gera as texturas organicas de relevo (RGB = chanfro iluminado NW com estratificacao sutil,
        /// A = silhueta suavizada do plato) e sombra projetada suave em obsidiana.
        /// Substitui blocos Chebyshev quadrados por mascaras ponderadas por distancia e 3 passes Gaussianos.
        /// </summary>
        public static void BuildOrganicRelief(WalkGridNavGraph nav, int pad, KharDunMapPalette palette, out Texture2D reliefTex, out Texture2D shadowTex)
        {
            if (nav == null || nav.Width <= 0 || nav.Height <= 0)
            {
                reliefTex = null;
                shadowTex = null;
                return;
            }

            int cw = nav.Width + 2 * pad;
            int ch = nav.Height + 2 * pad;
            int r = (long)cw * ch * 16L > 1500000L ? 2 : 4;
            int w = cw * r;
            int h = ch * r;

            // Mascara de borda por distancia euclidiana (raio 2 celulas, sem saltos duros l=1 vs l=2)
            float[] cellFoot = new float[cw * ch];
            float[] cellElev = new float[cw * ch];

            int navW = nav.Width;
            int navH = nav.Height;
            bool[] walk = new bool[navW * navH];
            for (int sy = 0; sy < navH; sy++)
            {
                int rowOff = sy * navW;
                for (int sx = 0; sx < navW; sx++)
                    walk[rowOff + sx] = nav.IsTerrainWalkable(sx, sy);
            }

            int gxMin = Mathf.Max(-pad, -2);
            int gxMax = Mathf.Min(navW + pad - 1, navW + 1);
            int gyMin = Mathf.Max(-pad, -2);
            int gyMax = Mathf.Min(navH + pad - 1, navH + 1);

            for (int gy = gyMin; gy <= gyMax; gy++)
            {
                int ty = (navH - 1 - gy) + pad;
                if (ty < 0 || ty >= ch) continue;
                int rowOff = ty * cw;

                for (int gx = gxMin; gx <= gxMax; gx++)
                {
                    if (gx >= 0 && gx < navW && gy >= 0 && gy < navH && walk[gy * navW + gx]) continue;
                    int tx = gx + pad;
                    if (tx < 0 || tx >= cw) continue;

                    float minDistSq = 999f;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int ny = gy + dy;
                        if (ny < 0 || ny >= navH) continue;
                        int nRowOff = ny * navW;
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int nx = gx + dx;
                            if (nx < 0 || nx >= navW || !walk[nRowOff + nx]) continue;
                            float d2 = dx * dx + dy * dy;
                            if (d2 < minDistSq) minDistSq = d2;
                        }
                    }

                    if (minDistSq > 8.5f) continue;
                    float dist = Mathf.Sqrt(minDistSq);
                    float foot = 1f - SmoothStep(1.30f, 2.75f, dist);
                    float elev = Mathf.Clamp01(1.06f - (dist - 1f) * 0.26f);
                    cellFoot[rowOff + tx] = foot;
                    cellElev[rowOff + tx] = elev;
                }
            }

            // Reamostragem bilinear para alta resolucao antes dos passes Gaussianos
            float[] footHi = new float[w * h];
            float[] elevHi = new float[w * h];
            float invR = 1f / r;
            for (int y = 0; y < h; y++)
            {
                float fy = (y + 0.5f) * invR - 0.5f;
                int y0 = Mathf.Clamp(FastFloor(fy), 0, ch - 1);
                int y1 = Mathf.Min(ch - 1, y0 + 1);
                float ty = Mathf.Clamp01(fy - y0);
                int r0 = y0 * cw;
                int r1 = y1 * cw;
                int outRow = y * w;

                for (int x = 0; x < w; x++)
                {
                    float fx = (x + 0.5f) * invR - 0.5f;
                    int x0 = Mathf.Clamp(FastFloor(fx), 0, cw - 1);
                    int x1 = Mathf.Min(cw - 1, x0 + 1);
                    float tx = Mathf.Clamp01(fx - x0);

                    float f00 = cellFoot[r0 + x0];
                    float f10 = cellFoot[r0 + x1];
                    float f01 = cellFoot[r1 + x0];
                    float f11 = cellFoot[r1 + x1];
                    footHi[outRow + x] = (f00 * (1f - tx) + f10 * tx) * (1f - ty) + (f01 * (1f - tx) + f11 * tx) * ty;

                    float h00 = cellElev[r0 + x0];
                    float h10 = cellElev[r0 + x1];
                    float h01 = cellElev[r1 + x0];
                    float h11 = cellElev[r1 + x1];
                    elevHi[outRow + x] = (h00 * (1f - tx) + h10 * tx) * (1f - ty) + (h01 * (1f - tx) + h11 * tx) * ty;
                }
            }

            float[] tmp = new float[w * h];
            // 3 passes Gaussianos separaveis [1,2,1]/4 produzem platos curvos sem degraus quadrados
            for (int i = 0; i < 3; i++)
            {
                GaussianBlurPass(footHi, tmp, w, h);
                GaussianBlurPass(elevHi, tmp, w, h);
            }

            Color32[] reliefPx = new Color32[w * h];
            float bevelScale = r * 1.45f;
            for (int y = 0; y < h; y++)
            {
                int yD = y > 0 ? y - 1 : 0;
                int yU = y + 1 < h ? y + 1 : h - 1;
                int rowOff = y * w;
                int rowD = yD * w;
                int rowU = yU * w;
                float wy = (y + 0.5f) * invR;

                for (int x = 0; x < w; x++)
                {
                    int xL = x > 0 ? x - 1 : 0;
                    int xR = x + 1 < w ? x + 1 : w - 1;
                    int idx = rowOff + x;

                    float alRaw = footHi[idx];
                    float al = SmoothStep(0.03f, 0.96f, alRaw);
                    if (al <= 0.001f)
                    {
                        reliefPx[idx] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float hVal = elevHi[idx];
                    float dx = (elevHi[rowOff + xR] - elevHi[rowOff + xL]) * bevelScale;
                    float dy = (elevHi[rowU + x] - elevHi[rowD + x]) * bevelScale;
                    float nx = -dx;
                    float ny = -dy;
                    float invN = 1f / Mathf.Sqrt(nx * nx + ny * ny + 1f);
                    float ndl = (nx * LightNormX + ny * LightNormY + LightNormZ) * invN;
                    float bevel = (ndl - LightNormZ) * 0.62f;

                    float wx = (x + 0.5f) * invR;
                    float strataNoise = ValueNoise(wx * 0.65f + 4.7f, wy * 0.65f + 11.3f);
                    float strata = 0.5f + 0.5f * Mathf.Sin(alRaw * 16.0f + hVal * 7.5f + strataNoise * 2.2f);
                    float rimLift = SmoothStep(0.10f, 0.55f, alRaw) * (1f - SmoothStep(0.75f, 1.0f, alRaw)) * 0.12f;

                    float gray = Mathf.Clamp(0.60f + bevel * 0.85f + (strata - 0.5f) * 0.14f + rimLift, 0.22f, 1.0f);
                    byte gb = (byte)Mathf.Clamp(Mathf.RoundToInt(gray * 255f), 0, 255);
                    byte ab = (byte)Mathf.Clamp(Mathf.RoundToInt(al * 255f), 0, 255);
                    reliefPx[idx] = new Color32(gb, gb, gb, ab);
                }
            }

            // Mais 3 passes Gaussianos sobre a silhueta geram uma sombra projetada longa e macia
            for (int i = 0; i < 3; i++)
                GaussianBlurPass(footHi, tmp, w, h);

            byte sr = (byte)Mathf.Clamp(Mathf.RoundToInt(palette.ReliefShadow.r * 90f), 0, 18);
            byte sg = (byte)Mathf.Clamp(Mathf.RoundToInt(palette.ReliefShadow.g * 90f), 0, 20);
            byte sb = (byte)Mathf.Clamp(Mathf.RoundToInt(palette.ReliefShadow.b * 90f), 0, 26);

            Color32[] shadowPx = new Color32[w * h];
            for (int i = 0; i < shadowPx.Length; i++)
            {
                byte sa = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(footHi[i] * 1.15f) * 255f), 0, 255);
                shadowPx[i] = new Color32(sr, sg, sb, sa);
            }

            reliefTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_KharDunMapRelief"
            };
            reliefTex.SetPixels32(reliefPx);
            reliefTex.Apply(false, false);

            shadowTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_KharDunMapShadow"
            };
            shadowTex.SetPixels32(shadowPx);
            shadowTex.Apply(false, false);
        }

        private static Color ShadeVoidAndBathymetry(
            KharDunMapPalette palette,
            float wx,
            float wy,
            float occ,
            float doccX,
            float doccN,
            float invPpc,
            float ringFreq)
        {
            float macro = Fbm2(wx * 0.16f + 3.1f, wy * 0.16f + 5.7f);
            float detail = ValueNoise(wx * 0.52f + 11.4f, wy * 0.52f + 2.9f);
            float voidMix = Mathf.Clamp01(macro * 0.68f + detail * 0.32f);
            Color baseVoid = LerpColor(palette.VoidDeep, palette.VoidMid, voidMix);

            if (occ < 0.015f)
                return baseVoid;

            float warp = (Fbm2(wx * 0.42f + 7.3f, wy * 0.42f + 19.1f) - 0.5f) * 0.12f;
            float bathy = Mathf.Clamp01(occ * 1.15f + warp * SmoothStep(0.02f, 0.25f, occ));
            float rockShelf = SmoothStep(0.04f, 0.72f, bathy);
            float bandFill = 0.5f + 0.5f * Mathf.Cos(bathy * Mathf.PI * 6.0f);

            Color c = LerpColor(baseVoid, palette.VoidContour, rockShelf * (0.16f + 0.14f * bandFill));

            // Relevo suave da escarpa externa voltada para o abismo (luz NW)
            float occGrad = Mathf.Sqrt(doccX * doccX + doccN * doccN);
            if (occGrad > 0.01f && occ > 0.04f && occ < 0.85f)
            {
                float slopeX = -doccX * 1.25f;
                float slopeY = -doccN * 1.25f;
                float invN = 1f / Mathf.Sqrt(slopeX * slopeX + slopeY * slopeY + 1f);
                float ndl = (slopeX * LightNormX + slopeY * LightNormY + LightNormZ) * invN;
                float skirtShade = Mathf.Clamp((ndl - LightNormZ) * 0.38f, -0.08f, 0.09f) * rockShelf;
                float mul = 1f + skirtShade;
                c = new Color(
                    Mathf.Clamp01(c.r * mul),
                    Mathf.Clamp01(c.g * mul),
                    Mathf.Clamp01(c.b * mul),
                    1f);
            }

            // Aneis de contorno gravados com espessura constante em pixels
            float occGradPerPx = occGrad * invPpc;
            float ringFade = SmoothStep(0.05f, 0.18f, occ) * SmoothStep(0.94f, 0.60f, occ);
            if (ringFade > 0.001f && occGradPerPx > 1e-4f)
            {
                float scaled = bathy * ringFreq;
                float distToMid = Mathf.Abs((scaled - Mathf.Floor(scaled)) - 0.5f);
                float distPx = distToMid / (occGradPerPx * ringFreq);
                float ring = 1f - SmoothStep(0.35f, 1.55f, distPx);
                if (ring > 0.001f)
                    c = LerpColor(c, palette.VoidContour, ring * ringFade * 0.58f);
            }

            return c;
        }

        private static Color ApplyPainterlyPlainWisps(
            Color baseCol,
            KharDunMapPalette palette,
            float wx,
            float wy,
            float invPpc,
            float plainFade)
        {
            bool isCave = palette.IsCave;
            const float eps = 0.25f;
            float h0 = SamplePlainDuneField(wx, wy, isCave);
            float hx = SamplePlainDuneField(wx + eps, wy, isCave);
            float hy = SamplePlainDuneField(wx, wy + eps, isCave);
            float dx = (hx - h0) / eps;
            float dy = (hy - h0) / eps;
            float grad = Hypot(dx, dy);

            // Sombreamento muito leve de crista/vale seguindo a luz NW (sem aspecto artificial)
            float relief = Mathf.Clamp((-dx * LightNormX - dy * LightNormY) * (isCave ? 0.055f : 0.075f), -0.028f, 0.028f) * plainFade;
            Color c = relief >= 0f
                ? LerpColor(baseCol, palette.FloorHigh, relief * 2.2f)
                : new Color(baseCol.r * (1f + relief), baseCol.g * (1f + relief), baseCol.b * (1f + relief), 1f);

            // Fios topograficos quebrados e organicos (estilo mapa entintado Diablo IV / Elden Ring)
            float gradPerPx = grad * invPpc;
            if (gradPerPx > 1e-4f)
            {
                float frac = h0 - Mathf.Floor(h0);
                float distToIso = Mathf.Min(frac, 1f - frac);
                float distPx = distToIso / gradPerPx;
                float aaWisp = 1f - SmoothStep(0.25f, 1.18f, distPx);
                if (aaWisp > 0.001f)
                {
                    float maskNoise = Fbm2(wx * 0.115f + 41.2f, wy * 0.115f + 18.6f);
                    float wispMask = SmoothStep(0.36f, 0.72f, maskNoise);
                    if (wispMask > 0.001f)
                    {
                        bool isMajorWisp = (Mathf.RoundToInt(h0) & 3) == 0;
                        float alpha = aaWisp * wispMask * plainFade * (isCave
                            ? (isMajorWisp ? 0.13f : 0.16f)
                            : (isMajorWisp ? 0.075f : 0.19f));
                        Color ink = isMajorWisp ? palette.ContourMajor : palette.ContourMinor;
                        c = LerpColor(c, ink, alpha);
                    }
                }
            }

            return c;
        }

        private static float SamplePlainDuneField(float wx, float wy, bool isCave)
        {
            if (isCave)
            {
                return Fbm2(wx * 0.140f + 8.1f, wy * 0.140f + 3.4f) * 4.2f
                    + wx * 0.032f + wy * 0.018f;
            }

            float warp = (Fbm2(wx * 0.075f + 5.3f, wy * 0.075f + 12.1f) - 0.5f) * 2.95f
                + (ValueNoise(wx * 0.19f + 2.7f, wy * 0.19f + 8.9f) - 0.5f) * 0.50f;
            return wx * 0.142f - wy * 0.086f + warp;
        }

        private static float ComputeMarchingSquaresEdgeDistance(
            in TerrainSliceCache cache,
            int myElev,
            int maxStepDelta,
            int gx,
            int gy,
            float u,
            float v,
            bool bW,
            bool bE,
            bool bN,
            bool bS,
            out float wallNx,
            out float wallNy)
        {
            float vNW = CornerBoundaryOcc(in cache, myElev, maxStepDelta, gx, gy);
            float vNE = CornerBoundaryOcc(in cache, myElev, maxStepDelta, gx + 1, gy);
            float vSW = CornerBoundaryOcc(in cache, myElev, maxStepDelta, gx, gy + 1);
            float vSE = CornerBoundaryOcc(in cache, myElev, maxStepDelta, gx + 1, gy + 1);

            float mOcc = (vNW * (1f - u) + vNE * u) * (1f - v) + (vSW * (1f - u) + vSE * u) * v;
            float dmdu = (vNE - vNW) * (1f - v) + (vSE - vSW) * v;
            float dmdv = (vSW - vNW) * (1f - u) + (vSE - vNE) * u;
            float grad = Mathf.Sqrt(dmdu * dmdu + dmdv * dmdv);

            float dCard = 10f;
            float cardNx = 0f;
            float cardNy = 0f;
            if (bW && u < dCard) { dCard = u; cardNx = -1f; cardNy = 0f; }
            if (bE && (1f - u) < dCard) { dCard = 1f - u; cardNx = 1f; cardNy = 0f; }
            if (bN && v < dCard) { dCard = v; cardNx = 0f; cardNy = -1f; }
            if (bS && (1f - v) < dCard) { dCard = 1f - v; cardNx = 0f; cardNy = 1f; }

            // Pontes/corredores de 1 celula de largura tem gradiente nulo: cai para distancia cardinal exata
            if (grad < 0.08f)
            {
                wallNx = cardNx;
                wallNy = cardNy;
                return dCard;
            }

            float invGrad = 1f / grad;
            wallNx = -dmdu * invGrad;
            wallNy = -dmdv * invGrad;

            float dMs = (mOcc - 0.50f) * invGrad;
            if (dCard < 10f && ((bW && bE) || (bN && bS)) && dCard < dMs)
            {
                wallNx = cardNx;
                wallNy = cardNy;
                return dCard;
            }

            return dMs;
        }

        private static Color ComputeBevelOutsideColor(
            in TerrainSliceCache cache,
            float[] occSmooth,
            int occX0,
            int occW,
            int occYMin,
            int occYMax,
            KharDunMapPalette palette,
            int gx,
            int gy,
            float fx,
            float fy,
            float wx,
            float wy,
            float invPpc,
            float voidRingFreq,
            float invElevSpan)
        {
            // Se todos os 4 vizinhos cardinais sao andaveis, trata-se de canto de plato/penhasco interno, nao abismo
            if (cache.IsWalkable(gx - 1, gy) && cache.IsWalkable(gx + 1, gy)
                && cache.IsWalkable(gx, gy - 1) && cache.IsWalkable(gx, gy + 1))
            {
                int myElev = cache.Elevation(gx, gy);
                float otherSum = 0f;
                int otherCount = 0;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = gx + dx;
                        int ny = gy + dy;
                        if (!cache.IsWalkable(nx, ny)) continue;
                        int ne = cache.Elevation(nx, ny);
                        if (ne != myElev) { otherSum += ne; otherCount++; }
                    }
                }
                float eRef = otherCount > 0 ? otherSum / otherCount : myElev;
                float tRef = Mathf.Clamp01(eRef * invElevSpan);
                Color lowerCol = tRef < 0.5f
                    ? LerpColor(palette.FloorLow, palette.FloorMid, tRef * 2f)
                    : LerpColor(palette.FloorMid, palette.FloorHigh, (tRef - 0.5f) * 2f);
                return LerpColor(lowerCol, palette.ReliefShadow, 0.34f);
            }

            SampleOccupancyBilinear(occSmooth, occX0, occW, occYMin, occYMax, gx, gy, fx, fy,
                out float occ, out float doccX, out float doccN);
            return ShadeVoidAndBathymetry(palette, wx, wy, occ, doccX, doccN, invPpc, voidRingFreq);
        }

        private static float CornerBoundaryOcc(in TerrainSliceCache cache, int myElev, int maxStepDelta, int vx, int vy)
        {
            float sum = 0f;
            if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, vx - 1, vy - 1)) sum += 0.25f;
            if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, vx, vy - 1)) sum += 0.25f;
            if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, vx - 1, vy)) sum += 0.25f;
            if (!IsImpassableBoundary(in cache, myElev, maxStepDelta, vx, vy)) sum += 0.25f;
            return sum;
        }

        private static float CornerWalkableOcc(in TerrainSliceCache cache, int vx, int vy)
        {
            float sum = 0f;
            if (cache.IsWalkable(vx - 1, vy - 1)) sum += 0.25f;
            if (cache.IsWalkable(vx, vy - 1)) sum += 0.25f;
            if (cache.IsWalkable(vx - 1, vy)) sum += 0.25f;
            if (cache.IsWalkable(vx, vy)) sum += 0.25f;
            return sum;
        }

        private static float SampleNeighborFloorElev(in TerrainSliceCache cache, int gx, int gy)
        {
            float sum = 0f;
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    int ny = gy + dy;
                    if (!cache.IsWalkable(nx, ny)) continue;
                    sum += cache.Elevation(nx, ny);
                    count++;
                }
            }
            return count > 0 ? sum / count : 0f;
        }

        private static float ComputeSmoothWalkableElevation(in TerrainSliceCache cache, int gx, int gy, int maxStepDelta)
        {
            if (!cache.IsWalkable(gx, gy)) return 0f;
            int centerElev = cache.Elevation(gx, gy);
            int maxDiff = maxStepDelta * 2;
            float num = 0f;
            float den = 0f;
            int idx = 0;

            for (int dy = -2; dy <= 2; dy++)
            {
                int ny = gy + dy;
                for (int dx = -2; dx <= 2; dx++)
                {
                    float w = Gauss5x5[idx++];
                    int nx = gx + dx;
                    if (!cache.IsWalkable(nx, ny)) continue;
                    int ne = cache.Elevation(nx, ny);
                    if (Mathf.Abs(ne - centerElev) > maxDiff) continue;
                    num += ne * w;
                    den += w;
                }
            }

            return den > 1e-4f ? num / den : centerElev;
        }

        private static float ComputeSmoothOccupancy(in TerrainSliceCache cache, int gx, int gy)
        {
            float sum = 0f;
            int idx = 0;
            for (int dy = -2; dy <= 2; dy++)
            {
                int ny = gy + dy;
                for (int dx = -2; dx <= 2; dx++)
                {
                    float w = OccGauss5x5[idx++];
                    if (cache.IsWalkable(gx + dx, ny))
                        sum += w;
                }
            }
            return sum;
        }

        private static float ReadSmooth(
            in TerrainSliceCache cache,
            float[] smoothElev,
            int elevYMin,
            int elevYMax,
            int cx,
            int cy,
            float fallback)
        {
            if (smoothElev == null || cx < 0 || cx >= cache.Width || cy < elevYMin || cy > elevYMax)
                return fallback;
            if (!cache.IsWalkable(cx, cy))
                return fallback;
            return smoothElev[(cy - elevYMin) * cache.Width + cx];
        }

        private static float ReadOccupancy(
            float[] occSmooth,
            int occX0,
            int occW,
            int occYMin,
            int occYMax,
            int cx,
            int cy)
        {
            if (occSmooth == null || cy < occYMin || cy > occYMax) return 0f;
            int lx = cx - occX0;
            if (lx < 0 || lx >= occW) return 0f;
            return occSmooth[(cy - occYMin) * occW + lx];
        }

        private static void SampleOccupancyBilinear(
            float[] occSmooth,
            int occX0,
            int occW,
            int occYMin,
            int occYMax,
            int gx,
            int gy,
            float fx,
            float fy,
            out float occ,
            out float doccX,
            out float doccN)
        {
            float offX = fx - 0.5f;
            float offY = (1f - fy) - 0.5f;
            int sx = offX >= 0f ? 1 : -1;
            int sy = offY >= 0f ? 1 : -1;
            int nxCell = gx + sx;
            int nyCell = gy + sy;
            float ax = Mathf.Abs(offX);
            float ay = Mathf.Abs(offY);

            float o00 = ReadOccupancy(occSmooth, occX0, occW, occYMin, occYMax, gx, gy);
            float o10 = ReadOccupancy(occSmooth, occX0, occW, occYMin, occYMax, nxCell, gy);
            float o01 = ReadOccupancy(occSmooth, occX0, occW, occYMin, occYMax, gx, nyCell);
            float o11 = ReadOccupancy(occSmooth, occX0, occW, occYMin, occYMax, nxCell, nyCell);

            occ = (o00 * (1f - ax) + o10 * ax) * (1f - ay) + (o01 * (1f - ax) + o11 * ax) * ay;
            doccX = sx * ((o10 - o00) * (1f - ay) + (o11 - o01) * ay);
            // gy aumenta para o sul; portanto norte corresponde a -sy
            doccN = -sy * ((o01 - o00) * (1f - ax) + (o11 - o10) * ax);
        }

        private static void SampleCellGradient(
            in TerrainSliceCache cache,
            float[] smoothElev,
            int elevYMin,
            int elevYMax,
            int maxStepDelta,
            int cx,
            int cy,
            int cellElev,
            float eCenter,
            out float dedx,
            out float dedn)
        {
            bool wallW = IsImpassableBoundary(in cache, cellElev, maxStepDelta, cx - 1, cy);
            bool wallE = IsImpassableBoundary(in cache, cellElev, maxStepDelta, cx + 1, cy);
            bool wallN = IsImpassableBoundary(in cache, cellElev, maxStepDelta, cx, cy - 1);
            bool wallS = IsImpassableBoundary(in cache, cellElev, maxStepDelta, cx, cy + 1);

            if (!wallW && !wallE)
                dedx = (ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx + 1, cy, eCenter)
                    - ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx - 1, cy, eCenter)) * 0.5f;
            else if (!wallE)
                dedx = ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx + 1, cy, eCenter) - eCenter;
            else if (!wallW)
                dedx = eCenter - ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx - 1, cy, eCenter);
            else
                dedx = 0f;

            if (!wallN && !wallS)
                dedn = (ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx, cy - 1, eCenter)
                    - ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx, cy + 1, eCenter)) * 0.5f;
            else if (!wallN)
                dedn = ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx, cy - 1, eCenter) - eCenter;
            else if (!wallS)
                dedn = eCenter - ReadSmooth(in cache, smoothElev, elevYMin, elevYMax, cx, cy + 1, eCenter);
            else
                dedn = 0f;
        }

        private static bool IsImpassableBoundary(in TerrainSliceCache cache, int myElev, int maxStepDelta, int nx, int ny)
        {
            if (!cache.IsWalkable(nx, ny)) return true;
            return Mathf.Abs(cache.Elevation(nx, ny) - myElev) > maxStepDelta;
        }

        private static void GaussianBlurPass(float[] src, float[] tmp, int w, int h)
        {
            // Passe separavel [1, 2, 1] / 4 (aproxima Gaussiano isotropico sem artefatos quadrados)
            for (int y = 0; y < h; y++)
            {
                int o = y * w;
                for (int x = 0; x < w; x++)
                {
                    int xL = x > 0 ? x - 1 : 0;
                    int xR = x + 1 < w ? x + 1 : w - 1;
                    tmp[o + x] = (src[o + xL] + src[o + x] * 2f + src[o + xR]) * 0.25f;
                }
            }

            for (int y = 0; y < h; y++)
            {
                int o = y * w;
                int up = (y > 0 ? y - 1 : 0) * w;
                int dn = (y + 1 < h ? y + 1 : h - 1) * w;
                for (int x = 0; x < w; x++)
                    src[o + x] = (tmp[up + x] + tmp[o + x] * 2f + tmp[dn + x]) * 0.25f;
            }
        }

        private static float Fbm2(float x, float y)
        {
            return 0.62f * ValueNoise(x, y)
                + 0.38f * ValueNoise(x * 2.03f + 17.1f, y * 2.03f + 31.7f);
        }

        private static float ValueNoise(float x, float y)
        {
            int ix = FastFloor(x);
            int iy = FastFloor(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            float v00 = Hash2(ix, iy);
            float v10 = Hash2(ix + 1, iy);
            float v01 = Hash2(ix, iy + 1);
            float v11 = Hash2(ix + 1, iy + 1);

            float a = v00 + (v10 - v00) * ux;
            float b = v01 + (v11 - v01) * ux;
            return a + (b - a) * uy;
        }

        private static float Hash2(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
            }
        }

        private static int FastFloor(float v)
        {
            int i = (int)v;
            return v < i ? i - 1 : i;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        private static float Hypot(float x, float y)
        {
            return Mathf.Sqrt(x * x + y * y);
        }

        private static int MinDistToMultiple(int value, int step)
        {
            int r = value % step;
            int d = step - r;
            return r < d ? r : d;
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            return new Color(
                a.r + (b.r - a.r) * t,
                a.g + (b.g - a.g) * t,
                a.b + (b.b - a.b) * t,
                1f);
        }

        private static Color32 ToOpaqueColor32(Color c)
        {
            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f), 0, 255);
            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f), 0, 255);
            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f), 0, 255);
            return new Color32(r, g, b, 255);
        }
    }
}
