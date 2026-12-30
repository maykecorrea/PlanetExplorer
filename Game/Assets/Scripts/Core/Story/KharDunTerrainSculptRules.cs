using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Regras puras em C# 9.0 (zero UnityEngine) de escultura de relevo realista e distribuição
    /// geológica de solo para a Fase 1 (Khar-Dûn: Cenários A, B e C).
    ///
    /// Garantias:
    /// - Determinístico em qualquer plataforma/runtime.
    /// - Cenário A: |h - gridBaseY| &lt;= 0.48 m em todo tile caminhável e &lt; 0.22 m perto de sockets/NPCs/portais.
    /// - Colina de meditação de Valerius preservada sem quebrar escada ou platô.
    /// - 8 camadas geológicas normalizadas (soma = 1.0) com domain-warping (zero blobs circulares duros).
    /// - Cavernas B e C: micro-ondulação ±0.28 m no caminhável com bordas de abismo e degraus chanfrados.
    /// </summary>
    public static class KharDunTerrainSculptRules
    {
        public const int CenarioASoilLayerCount = 8;

        // Índices oficiais das 8 camadas geológicas do Cenário A (PD_KharDunRealisticSoil.shader)
        public const int LayerSandDry = 0;         // Areia / Duna seca
        public const int LayerCrackedEarth = 1;    // Terra rachada / deserto
        public const int LayerGravel = 2;          // Cascalho / rocha fragmentada
        public const int LayerCliffRock = 3;       // Rocha / falésia (triplanar)
        public const int LayerWetSand = 4;         // Areia úmida / margem Oásis
        public const int LayerAridGrass = 5;       // Grama / musgo árido orgânico
        public const int LayerSporeAsh = 6;        // Húmus / cinza de esporos
        public const int LayerVolcanicDark = 7;    // Rocha escura / vulcânica / escombros

        public const float MaxWalkableHeightDelta = 0.475f;
        public const float MaxSocketHeightDelta = 0.20f;
        public const float SocketFlatRadiusMeters = 4.2f;
        public const float SocketBlendOuterRadiusMeters = 8.6f;

        public const float MaxCavernFloorDelta = 0.275f;
        public const float CavernSocketInnerRadiusMeters = 0.9f;
        public const float CavernSocketOuterRadiusMeters = 2.8f;
        public const float CavernSocketMinReliefFactor = 0.15f;

        private const int SeedA = 4109;
        private const int SeedB = 7331;
        private const int SeedC = 9187;

        // Coordenadas fallback (tile) caso um socket específico não esteja listado
        private const int DefaultShipGX = 6;
        private const int DefaultShipGY = 16;
        private const int DefaultOasisGX = 24;
        private const int DefaultOasisGY = 7;

        // ------------------------------------------------------------------ Cenário A: altura esculpida

        public static float SampleCenarioASculptedHeight(KharDunCenarioAGridData grid, float worldX, float worldZ)
        {
            if (grid == null || !IsFinite(worldX) || !IsFinite(worldZ))
                return 0f;

            const float tile = KharDunCenarioAGridData.TileSizeMeters;
            const int W = KharDunCenarioAGridData.Width;
            const int H = KharDunCenarioAGridData.Height;

            int gx = ClampInt((int)Math.Floor(worldX / tile), 0, W - 1);
            int gy = ClampInt(H - 1 - (int)Math.Floor(worldZ / tile), 0, H - 1);
            float gridBaseY = grid.GetWorldYAt(gx, gy);

            // Preserva fielmente a colina e escadaria de meditação de Valerius Korr
            if (IsInValeriusHillRect(gx, gy))
            {
                if (KharDunCenarioAGridData.IsMeditationStairCell(gx, gy)
                    || KharDunCenarioAGridData.IsMeditationPlateauCell(gx, gy))
                {
                    float microStone = (SampleFbm(worldX * 0.42f, worldZ * 0.42f, SeedA + 71, 2) - 0.5f) * 0.04f;
                    return gridBaseY + Clamp(microStone, -0.025f, 0.025f);
                }

                // Massa rochosa interna do maciço (não-caminhável): ligeiro relevo natural abaixo da malha do morro
                float hillRock = (SampleRidged(worldX * 0.14f, worldZ * 0.14f, SeedA + 73, 2) - 0.45f) * 0.28f;
                return gridBaseY + Clamp(hillRock, -0.18f, 0.18f);
            }

            bool walkable = grid.Walkable[gx, gy];

            // Altura base suavizada entre tiles vizinhos (apenas caminháveis baixos fora da colina)
            float smoothWalkBase = SampleSmoothedWalkableBaseY(grid, worldX, worldZ, gridBaseY);

            // Micro-relevo orgânico multi-escala (dunas orientadas pelo vento SO-NE + ondulação de erosão)
            float windU = worldX * 0.80f + worldZ * 0.60f;
            float windV = -worldX * 0.60f + worldZ * 0.80f;
            float broadDune = (SampleFbm(windU * 0.032f, windV * 0.048f, SeedA + 11, 3) - 0.5f) * 0.42f;
            float duneRipple = (float)Math.Sin(windU * 0.26f + SampleFbm(worldX * 0.07f, worldZ * 0.07f, SeedA + 17, 2) * 3.4f) * 0.055f;
            float detail = (SampleFbm(worldX * 0.19f, worldZ * 0.19f, SeedA + 23, 2) - 0.5f) * 0.14f;

            float biomeReliefAmp = ComputeBiomeReliefAmplitude(grid.Biomes[gx, gy]);
            float relief = (broadDune + duneRipple) * biomeReliefAmp + detail;

            // Borda da cratera da nave (bacia rasa ao centro + lábio suave de ejeção entre 11m e 21m)
            float shipX, shipZ;
            ResolveSocketWorldXZ(grid, "Socket_CrashedShip", DefaultShipGX, DefaultShipGY, out shipX, out shipZ);
            float dShip = Distance(worldX, worldZ, shipX, shipZ);
            if (dShip < 26f)
            {
                float craterDip = -0.24f * (1f - Smoothstep(2.5f, 12.5f, dShip));
                float rimBell = Gaussian(dShip, 16.5f, 4.6f) * 0.22f;
                relief += craterDip + rimBell;
            }

            // Bacia rasa e suave do Oásis da Miragem
            float oasisX = KharDunCenarioAGridData.GridToWorldX(DefaultOasisGX);
            float oasisZ = KharDunCenarioAGridData.GridToWorldZ(DefaultOasisGY);
            float dOasis = Distance(worldX, worldZ, oasisX, oasisZ);
            if (dOasis < 26f)
            {
                float basin = -0.26f * (1f - Smoothstep(4.0f, 14.5f, dOasis));
                float bankLip = Gaussian(dOasis, 16.8f, 3.8f) * 0.14f;
                relief += basin + bankLip;
            }

            // Sulcos de erosão sutis ao longo das trilhas (norte, meio, sul e bifurcação)
            KharDunTileKind kind = grid.Kinds[gx, gy];
            if (kind == KharDunTileKind.PathNorth || kind == KharDunTileKind.PathMid
                || kind == KharDunTileKind.PathSouth || kind == KharDunTileKind.Bifurcation)
            {
                float rutWave = (float)Math.Sin((worldX * 0.11f - worldZ * 0.16f) + SampleValueNoise(worldX * 0.08f, worldZ * 0.08f, SeedA + 31) * 2.8f);
                float rut = (rutWave * rutWave - 0.5f) * 0.07f - 0.055f;
                relief = relief * 0.65f + rut;
            }

            // Saia suave de talude ao pé das falésias adjacentes
            float cliffProximity = SampleCliffNeighborFactor(grid, worldX, worldZ);
            if (walkable && cliffProximity > 0.001f)
            {
                float skirtNoise = 0.72f + 0.56f * SampleFbm(worldX * 0.22f, worldZ * 0.22f, SeedA + 43, 2);
                relief += cliffProximity * 0.16f * skirtNoise;
            }

            if (walkable)
            {
                // Atenuação e trava rígida próxima de sockets (NPCs, spawn, nave, portais, baús, checkpoints, inimigos)
                float minSockDist = NearestSocketDistance(grid, worldX, worldZ);
                float calm = Smoothstep(SocketFlatRadiusMeters, SocketBlendOuterRadiusMeters, minSockDist);
                float baseDelta = (smoothWalkBase - gridBaseY) * Lerp(0.45f, 1.0f, calm);
                float totalDelta = baseDelta + relief * Lerp(0.28f, 1.0f, calm);

                float maxAllowed = minSockDist <= SocketFlatRadiusMeters
                    ? MaxSocketHeightDelta
                    : Lerp(MaxSocketHeightDelta, MaxWalkableHeightDelta, calm);

                totalDelta = Clamp(totalDelta, -maxAllowed, maxAllowed);
                return gridBaseY + totalDelta;
            }

            // Não-caminhável (falésias/paredões de basalto): cristas naturais ridged mais marcadas
            float ridged = SampleRidged(worldX * 0.11f, worldZ * 0.11f, SeedA + 59, 3);
            float cliffMacro = SampleFbm(worldX * 0.045f, worldZ * 0.045f, SeedA + 61, 3) - 0.5f;
            float cliffDelta = (ridged - 0.35f) * 1.15f + cliffMacro * 0.85f + 0.18f;
            return gridBaseY + Clamp(cliffDelta, -0.35f, 1.55f);
        }

        // ------------------------------------------------------------------ Cenário A: 8 camadas geológicas

        public static void ComputeCenarioASoilWeights(
            KharDunCenarioAGridData grid,
            float worldX,
            float worldZ,
            float slope01,
            out float[] weights8)
        {
            weights8 = new float[CenarioASoilLayerCount];
            if (!IsFinite(worldX) || !IsFinite(worldZ))
            {
                weights8[LayerSandDry] = 1f;
                return;
            }

            float safeSlope = Clamp01(IsFinite(slope01) ? slope01 : 0f);

            // Domain warping em duas frequências para eliminar qualquer bolha circular ou borda de grid
            float warpX = (SampleFbm(worldX * 0.042f, worldZ * 0.042f, SeedA + 101, 3) - 0.5f) * 9.5f
                        + (SampleFbm(worldX * 0.145f, worldZ * 0.145f, SeedA + 107, 2) - 0.5f) * 2.4f;
            float warpZ = (SampleFbm(worldX * 0.042f + 13.7f, worldZ * 0.042f - 9.2f, SeedA + 113, 3) - 0.5f) * 9.5f
                        + (SampleFbm(worldX * 0.145f - 5.1f, worldZ * 0.145f + 7.8f, SeedA + 127, 2) - 0.5f) * 2.4f;

            float wx = worldX + warpX;
            float wz = worldZ + warpZ;

            // Ruídos geológicos contínuos para quebrar grandes áreas homogêneas
            float macroPatches = SampleFbm(wx * 0.036f, wz * 0.036f, SeedA + 131, 3);
            float microPatches = SampleFbm(worldX * 0.18f, worldZ * 0.18f, SeedA + 137, 2);
            float grit = SampleValueNoise(worldX * 0.34f, worldZ * 0.34f, SeedA + 139);

            // Base desértica árida natural (sempre tem leve mistura orgânica de areia, terra rachada e cascalho)
            weights8[LayerSandDry] = 0.42f + 0.18f * (1f - macroPatches);
            weights8[LayerCrackedEarth] = 0.28f + 0.22f * macroPatches;
            weights8[LayerGravel] = 0.18f + 0.16f * microPatches;
            weights8[LayerVolcanicDark] = 0.04f;

            if (grid != null)
            {
                // Mistura suave em kernel 3×3 ponderado por distância em espaço deformado (transição contínua!)
                const float tile = KharDunCenarioAGridData.TileSizeMeters;
                const int W = KharDunCenarioAGridData.Width;
                const int H = KharDunCenarioAGridData.Height;

                float fgx = wx / tile - 0.5f;
                float fgy = (H - 1) - (wz / tile - 0.5f);
                int cgx = ClampInt((int)Math.Round(fgx), 0, W - 1);
                int cgy = ClampInt((int)Math.Round(fgy), 0, H - 1);

                float totalK = 0f;
                float[] biomeAccum = new float[CenarioASoilLayerCount];
                float waterAccum = 0f;
                float cliffAccum = 0f;
                float pathAccum = 0f;

                for (int dy = -2; dy <= 2; dy++)
                {
                    int gy = cgy + dy;
                    if (gy < 0 || gy >= H) continue;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int gx = cgx + dx;
                        if (gx < 0 || gx >= W) continue;

                        float distX = gx - fgx;
                        float distY = gy - fgy;
                        float d2 = distX * distX + distY * distY;
                        if (d2 > 5.2f) continue;

                        float kw = (float)Math.Exp(-d2 * 0.48f);
                        totalK += kw;

                        if (grid.WaterTiles[gx, gy]) waterAccum += kw;
                        if (!grid.Walkable[gx, gy]) cliffAccum += kw;

                        KharDunTileKind tk = grid.Kinds[gx, gy];
                        if (tk == KharDunTileKind.PathNorth || tk == KharDunTileKind.PathMid
                            || tk == KharDunTileKind.PathSouth || tk == KharDunTileKind.Bifurcation)
                        {
                            pathAccum += kw;
                        }

                        AccumulateBiomeRecipe(biomeAccum, grid.Biomes[gx, gy], kw, macroPatches, microPatches);
                    }
                }

                if (totalK > 0.0001f)
                {
                    float invK = 1f / totalK;
                    for (int i = 0; i < CenarioASoilLayerCount; i++)
                        weights8[i] = Lerp(weights8[i], biomeAccum[i] * invK, 0.86f);

                    float waterFac = Clamp01(waterAccum * invK * 2.1f);
                    float cliffFac = Clamp01(cliffAccum * invK * 1.45f);
                    float pathFac = Clamp01(pathAccum * invK);

                    // Trilhas ficam ligeiramente mais compactadas (terra rachada + cascalho fino)
                    if (pathFac > 0.01f)
                    {
                        weights8[LayerCrackedEarth] += pathFac * 0.26f;
                        weights8[LayerGravel] += pathFac * 0.20f;
                        weights8[LayerAridGrass] *= Lerp(1f, 0.45f, pathFac);
                    }

                    // Água do Oásis e sua margem úmida (areia úmida + musgo/grama orgânica)
                    if (waterFac > 0.01f)
                    {
                        float wetNoise = 0.78f + 0.44f * microPatches;
                        weights8[LayerWetSand] += waterFac * 1.65f * wetNoise;
                        weights8[LayerAridGrass] += Smoothstep(0.08f, 0.55f, waterFac) * (1f - Smoothstep(0.65f, 0.98f, waterFac)) * 0.75f;
                        weights8[LayerSandDry] *= Lerp(1f, 0.22f, waterFac);
                        weights8[LayerCrackedEarth] *= Lerp(1f, 0.20f, waterFac);
                    }

                    // Proximidade de falésias derrama cascalho e rocha escura no pé (talude)
                    if (cliffFac > 0.01f)
                    {
                        weights8[LayerCliffRock] += cliffFac * 0.55f;
                        weights8[LayerGravel] += cliffFac * 0.34f * (0.7f + 0.6f * grit);
                        weights8[LayerVolcanicDark] += cliffFac * 0.16f;
                    }
                }

                // Chamuscado / escombros ao redor da nave caída
                float shipX, shipZ;
                ResolveSocketWorldXZ(grid, "Socket_CrashedShip", DefaultShipGX, DefaultShipGY, out shipX, out shipZ);
                float dShip = Distance(wx, wz, shipX, shipZ);
                if (dShip < 22f)
                {
                    float scorch = (1f - Smoothstep(4.5f, 21f, dShip)) * (0.65f + 0.45f * microPatches);
                    weights8[LayerVolcanicDark] += scorch * 0.78f;
                    weights8[LayerSporeAsh] += scorch * 0.26f;
                    weights8[LayerGravel] += scorch * 0.18f;
                }
            }

            // Inclinação (slope01) controla fortemente a exposição de rocha/falésia triplanar e cascalho
            float rockBySlope = Smoothstep(0.24f, 0.62f, safeSlope + (microPatches - 0.5f) * 0.14f);
            float screeBySlope = Smoothstep(0.14f, 0.42f, safeSlope) * (1f - Smoothstep(0.58f, 0.85f, safeSlope));
            weights8[LayerGravel] += screeBySlope * 0.45f;
            weights8[LayerCliffRock] += rockBySlope * 1.95f;
            weights8[LayerVolcanicDark] += rockBySlope * (0.35f * macroPatches);

            float shed = Lerp(1f, 0.14f, rockBySlope);
            weights8[LayerSandDry] *= shed;
            weights8[LayerWetSand] *= Lerp(1f, 0.20f, rockBySlope);
            weights8[LayerAridGrass] *= Lerp(1f, 0.08f, rockBySlope);
            weights8[LayerSporeAsh] *= Lerp(1f, 0.25f, rockBySlope);

            // Micro-variação orgânica final de contraste (evita misturas cinzentas "lavadas")
            float sum = 0f;
            for (int i = 0; i < CenarioASoilLayerCount; i++)
            {
                float v = weights8[i];
                if (!IsFinite(v) || v < 0f) v = 0f;
                weights8[i] = v;
                sum += v;
            }

            if (sum <= 0.00001f)
            {
                weights8[LayerSandDry] = 1f;
                return;
            }

            float invSum = 1f / sum;
            for (int i = 0; i < CenarioASoilLayerCount; i++)
                weights8[i] *= invSum;
        }

        // ------------------------------------------------------------------ Caverna B: piso esculpido

        public static float SampleCavernBSculptedFloorY(
            int tileX,
            int tileY,
            int baseElevLevel,
            float elevStep,
            float worldX,
            float worldZ,
            bool nearAbyssEdge,
            bool nearWall)
        {
            float baseY = baseElevLevel * elevStep;
            if (!IsFinite(worldX) || !IsFinite(worldZ))
                return baseY;

            // Ondulação de laje subterrânea desgastada (sem padrão quadriculado de tile)
            float broad = (SampleFbm(worldX * 0.12f, worldZ * 0.12f, SeedB + 3, 3) - 0.5f) * 0.22f;
            float micro = (SampleFbm(worldX * 0.41f, worldZ * 0.41f, SeedB + 11, 2) - 0.5f) * 0.08f;
            float tileBias = (Hash2D(tileX, tileY, SeedB + 17) - 0.5f) * 0.025f;

            float delta = broad + micro + tileBias;

            // Borda de abismo: chanfro/bevel suave para baixo com desgaste orgânico
            if (nearAbyssEdge)
            {
                float bevelNoise = 0.65f + 0.70f * SampleValueNoise(worldX * 0.55f, worldZ * 0.55f, SeedB + 29);
                delta = delta * 0.55f - 0.105f * bevelNoise;
            }

            // Pé de parede da caverna: saia suave de entulho/sedimento mineral
            if (nearWall)
            {
                float skirtNoise = 0.55f + 0.85f * SampleFbm(worldX * 0.36f, worldZ * 0.36f, SeedB + 37, 2);
                delta += 0.11f * skirtNoise;
            }

            return baseY + Clamp(delta, -MaxCavernFloorDelta, MaxCavernFloorDelta);
        }

        // ------------------------------------------------------------------ Caverna C: piso esculpido

        public static float SampleCavernCSculptedFloorY(
            int tileX,
            int tileY,
            byte kind,
            int baseElevLevel,
            float elevStep,
            float worldX,
            float worldZ,
            bool nearWall,
            bool nearStep)
        {
            float baseY = baseElevLevel * elevStep;
            if (!IsFinite(worldX) || !IsFinite(worldZ))
                return baseY;

            float broad = SampleFbm(worldX * 0.11f, worldZ * 0.11f, SeedC + 5, 3) - 0.5f;
            float ridged = SampleRidged(worldX * 0.24f, worldZ * 0.24f, SeedC + 13, 2) - 0.45f;
            float micro = (SampleFbm(worldX * 0.47f, worldZ * 0.47f, SeedC + 19, 2) - 0.5f) * 0.08f;
            float tileBias = (Hash2D(tileX, tileY, SeedC + 23) - 0.5f) * 0.02f;

            float amp;
            float kindOffset = 0f;
            switch ((KharDunCenarioCTileKind)kind)
            {
                case KharDunCenarioCTileKind.EntryPortal:
                case KharDunCenarioCTileKind.CidadeDoKoor:
                case KharDunCenarioCTileKind.ChestPocket:
                    amp = 0.10f; // Áreas seguras/assentamento mais estáveis para NPCs e baús
                    break;
                case KharDunCenarioCTileKind.MagmaRift:
                    amp = 0.24f;
                    kindOffset = -0.10f;
                    break;
                case KharDunCenarioCTileKind.CollapsingGallery:
                    amp = 0.28f;
                    kindOffset = ridged * 0.08f;
                    break;
                case KharDunCenarioCTileKind.BossArena:
                    amp = 0.20f;
                    kindOffset = (ridged - 0.1f) * 0.05f;
                    break;
                case KharDunCenarioCTileKind.MiniBossArena:
                case KharDunCenarioCTileKind.EncounterArena:
                    amp = 0.21f;
                    break;
                default:
                    amp = 0.19f;
                    break;
            }

            float delta = broad * amp + micro * Clamp01(amp * 4.5f) + tileBias + kindOffset;

            // Suavização/chanfro em degraus para evitar cantos secos de voxel
            if (nearStep)
            {
                float bevel = (SampleValueNoise(worldX * 0.52f, worldZ * 0.52f, SeedC + 31) - 0.5f) * 0.09f;
                delta = delta * 0.55f + bevel - 0.035f;
            }

            // Saia sutil de escombros e rocha acumulada ao lado de paredes
            if (nearWall)
            {
                float skirt = 0.60f + 0.70f * SampleFbm(worldX * 0.33f, worldZ * 0.33f, SeedC + 41, 2);
                delta += 0.115f * skirt;
            }

            return baseY + Clamp(delta, -MaxCavernFloorDelta, MaxCavernFloorDelta);
        }

        // ------------------------------------------------------------------ Cavernas B & C: suavização junto a sockets

        public static float ComputeSocketFlattenFactor(
            float wx,
            float wz,
            KharDunCenarioBGridData grid,
            float innerRadiusMeters = CavernSocketInnerRadiusMeters,
            float outerRadiusMeters = CavernSocketOuterRadiusMeters,
            float minFactor = CavernSocketMinReliefFactor)
        {
            if (!IsFinite(wx) || !IsFinite(wz) || grid == null || grid.Sockets == null || grid.Sockets.Count == 0)
                return 1f;

            float minDistSq = float.PositiveInfinity;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null) continue;
                float sx = KharDunCenarioBGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioBGridData.GridToWorldZ(s.GridY);
                float dx = wx - sx;
                float dz = wz - sz;
                float d2 = dx * dx + dz * dz;
                if (IsFinite(d2) && d2 < minDistSq) minDistSq = d2;
            }

            return float.IsInfinity(minDistSq)
                ? 1f
                : EvaluateSocketFlattenFactor((float)Math.Sqrt(minDistSq), innerRadiusMeters, outerRadiusMeters, minFactor);
        }

        public static float ComputeSocketFlattenFactor(
            float wx,
            float wz,
            KharDunCenarioCGridData grid,
            float innerRadiusMeters = CavernSocketInnerRadiusMeters,
            float outerRadiusMeters = CavernSocketOuterRadiusMeters,
            float minFactor = CavernSocketMinReliefFactor)
        {
            if (!IsFinite(wx) || !IsFinite(wz) || grid == null || grid.Sockets == null || grid.Sockets.Count == 0)
                return 1f;

            float minDistSq = float.PositiveInfinity;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null) continue;
                float sx = KharDunCenarioCGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioCGridData.GridToWorldZ(s.GridY);
                float dx = wx - sx;
                float dz = wz - sz;
                float d2 = dx * dx + dz * dz;
                if (IsFinite(d2) && d2 < minDistSq) minDistSq = d2;
            }

            return float.IsInfinity(minDistSq)
                ? 1f
                : EvaluateSocketFlattenFactor((float)Math.Sqrt(minDistSq), innerRadiusMeters, outerRadiusMeters, minFactor);
        }

        public static float ComputeSocketFlattenFactor(
            float wx,
            float wz,
            IReadOnlyList<(float x, float z)> socketPositionsXZ,
            float innerRadiusMeters = CavernSocketInnerRadiusMeters,
            float outerRadiusMeters = CavernSocketOuterRadiusMeters,
            float minFactor = CavernSocketMinReliefFactor)
        {
            if (!IsFinite(wx) || !IsFinite(wz) || socketPositionsXZ == null || socketPositionsXZ.Count == 0)
                return 1f;

            float minDistSq = float.PositiveInfinity;
            for (int i = 0; i < socketPositionsXZ.Count; i++)
            {
                var p = socketPositionsXZ[i];
                if (!IsFinite(p.x) || !IsFinite(p.z)) continue;
                float dx = wx - p.x;
                float dz = wz - p.z;
                float d2 = dx * dx + dz * dz;
                if (IsFinite(d2) && d2 < minDistSq) minDistSq = d2;
            }

            return float.IsInfinity(minDistSq)
                ? 1f
                : EvaluateSocketFlattenFactor((float)Math.Sqrt(minDistSq), innerRadiusMeters, outerRadiusMeters, minFactor);
        }

        private static float EvaluateSocketFlattenFactor(
            float minDistMeters,
            float innerRadiusMeters,
            float outerRadiusMeters,
            float minFactor)
        {
            if (!IsFinite(minDistMeters)) return 1f;

            float safeInner = IsFinite(innerRadiusMeters) ? Math.Max(0f, innerRadiusMeters) : CavernSocketInnerRadiusMeters;
            float safeOuter = IsFinite(outerRadiusMeters) ? Math.Max(safeInner, outerRadiusMeters) : Math.Max(safeInner, CavernSocketOuterRadiusMeters);
            float safeMin = Clamp01(IsFinite(minFactor) ? minFactor : CavernSocketMinReliefFactor);

            if (minDistMeters >= safeOuter) return 1f;
            if (minDistMeters <= safeInner) return safeMin;
            float span = safeOuter - safeInner;
            if (span <= 1e-6f) return 1f;
            return Lerp(safeMin, 1f, (minDistMeters - safeInner) / span);
        }

        // ------------------------------------------------------------------ Cavernas B & C: 4 camadas de piso

        public static void ComputeCavernFloorWeights(
            byte kind,
            float worldX,
            float worldZ,
            float slope01,
            bool nearWaterOrMagma,
            out float wDryStone,
            out float wWetMoss,
            out float wRubble,
            out float wScorchMineral)
        {
            if (!IsFinite(worldX) || !IsFinite(worldZ))
            {
                wDryStone = 1f;
                wWetMoss = 0f;
                wRubble = 0f;
                wScorchMineral = 0f;
                return;
            }

            float safeSlope = Clamp01(IsFinite(slope01) ? slope01 : 0f);

            // Domain warp suave para veios minerais e manchas úmidas orgânicas
            float wx = worldX + (SampleFbm(worldX * 0.07f, worldZ * 0.07f, SeedC + 83, 2) - 0.5f) * 4.8f;
            float wz = worldZ + (SampleFbm(worldX * 0.07f + 7.3f, worldZ * 0.07f - 4.1f, SeedC + 89, 2) - 0.5f) * 4.8f;

            float dampPatch = SampleFbm(wx * 0.095f, wz * 0.095f, SeedC + 97, 3);
            float rubblePatch = SampleFbm(wx * 0.14f - 3.2f, wz * 0.14f + 5.7f, SeedC + 101, 3);
            float veinNoise = SampleRidged(wx * 0.13f, wz * 0.13f, SeedC + 107, 2);

            float d = 0.52f;
            float m = 0.16f * Smoothstep(0.36f, 0.78f, dampPatch);
            float r = 0.22f * Smoothstep(0.32f, 0.76f, rubblePatch);
            float s = 0.14f * Smoothstep(0.54f, 0.88f, veinNoise);

            bool isMagmaKind = kind == (byte)KharDunCenarioCTileKind.MagmaRift;

            switch ((KharDunCenarioCTileKind)kind)
            {
                case KharDunCenarioCTileKind.EntryPortal:
                case KharDunCenarioCTileKind.CidadeDoKoor:
                    d += 0.34f;
                    m += 0.14f * Smoothstep(0.45f, 0.82f, dampPatch);
                    r *= 0.55f;
                    s *= 0.65f;
                    break;
                case KharDunCenarioCTileKind.BossArena:
                    d += 0.10f;
                    r += 0.22f * rubblePatch;
                    s += 0.38f * (0.45f + 0.55f * veinNoise);
                    m *= 0.45f;
                    break;
                case KharDunCenarioCTileKind.MagmaRift:
                    d *= 0.55f;
                    r += 0.28f;
                    s += 0.85f;
                    m *= 0.10f;
                    break;
                case KharDunCenarioCTileKind.CollapsingGallery:
                    d *= 0.72f;
                    r += 0.58f * (0.6f + 0.4f * rubblePatch);
                    s += 0.20f * veinNoise;
                    break;
                case KharDunCenarioCTileKind.MiniBossArena:
                    d += 0.12f;
                    r += 0.18f;
                    s += 0.24f * veinNoise;
                    break;
                case KharDunCenarioCTileKind.ChestPocket:
                    d += 0.22f;
                    m += 0.20f * dampPatch;
                    s += 0.18f * veinNoise;
                    break;
                default:
                    // Corredores, arenas comuns e anel externo do Cenário B
                    d += 0.18f;
                    m += 0.12f * dampPatch;
                    r += 0.14f * rubblePatch;
                    s += 0.10f * veinNoise;
                    break;
            }

            if (nearWaterOrMagma)
            {
                if (isMagmaKind)
                {
                    s += 0.72f;
                    r += 0.18f;
                    m *= 0.12f;
                }
                else
                {
                    m += 0.68f * (0.72f + 0.28f * dampPatch);
                    d *= 0.68f;
                }
            }

            // Inclinação (saias/chanfros verticais) expõe entulho e rocha seca
            if (safeSlope > 0.08f)
            {
                float slopeT = Smoothstep(0.14f, 0.58f, safeSlope);
                r += slopeT * 0.52f;
                d += slopeT * 0.28f;
                m *= Lerp(1f, 0.28f, slopeT);
            }

            d = Math.Max(0f, d);
            m = Math.Max(0f, m);
            r = Math.Max(0f, r);
            s = Math.Max(0f, s);

            float sum = d + m + r + s;
            if (sum <= 0.00001f)
            {
                wDryStone = 1f;
                wWetMoss = 0f;
                wRubble = 0f;
                wScorchMineral = 0f;
                return;
            }

            float inv = 1f / sum;
            wDryStone = d * inv;
            wWetMoss = m * inv;
            wRubble = r * inv;
            wScorchMineral = s * inv;
        }

        // ------------------------------------------------------------------ Helpers de bioma e grid

        private static bool IsInValeriusHillRect(int gx, int gy)
        {
            return gx >= KharDunCenarioAGridData.MeditationHillMinX
                && gx <= KharDunCenarioAGridData.MeditationHillMaxX
                && gy >= KharDunCenarioAGridData.MeditationHillMinY
                && gy <= KharDunCenarioAGridData.MeditationHillMaxY;
        }

        private static float ComputeBiomeReliefAmplitude(KharDunBiomeZone biome)
        {
            switch (biome)
            {
                case KharDunBiomeZone.DefaultDunes: return 1.10f;
                case KharDunBiomeZone.CrashSite: return 0.90f;
                case KharDunBiomeZone.Oasis: return 0.55f;
                case KharDunBiomeZone.HostileGarden: return 0.85f;
                case KharDunBiomeZone.SporeGrove: return 0.95f;
                case KharDunBiomeZone.CrystalSpires: return 0.80f;
                case KharDunBiomeZone.CosmicRuins: return 0.65f;
                case KharDunBiomeZone.BrokenBastion: return 0.78f;
                case KharDunBiomeZone.Quarry: return 0.72f;
                case KharDunBiomeZone.EastCavernApproach: return 0.82f;
                default: return 0.90f;
            }
        }

        private static void AccumulateBiomeRecipe(float[] acc, KharDunBiomeZone biome, float kw, float macro, float micro)
        {
            switch (biome)
            {
                case KharDunBiomeZone.DefaultDunes:
                    acc[LayerSandDry] += kw * (0.52f + 0.14f * (1f - macro));
                    acc[LayerCrackedEarth] += kw * (0.28f + 0.12f * macro);
                    acc[LayerGravel] += kw * (0.14f + 0.08f * micro);
                    acc[LayerAridGrass] += kw * (0.06f * Smoothstep(0.55f, 0.9f, micro));
                    break;

                case KharDunBiomeZone.CrashSite:
                    acc[LayerSandDry] += kw * 0.34f;
                    acc[LayerCrackedEarth] += kw * 0.30f;
                    acc[LayerGravel] += kw * 0.18f;
                    acc[LayerVolcanicDark] += kw * (0.14f + 0.10f * macro);
                    acc[LayerSporeAsh] += kw * 0.04f;
                    break;

                case KharDunBiomeZone.Oasis:
                    acc[LayerWetSand] += kw * (0.40f + 0.16f * micro);
                    acc[LayerAridGrass] += kw * (0.34f + 0.16f * macro);
                    acc[LayerSandDry] += kw * 0.18f;
                    acc[LayerGravel] += kw * 0.08f;
                    break;

                case KharDunBiomeZone.HostileGarden:
                    acc[LayerAridGrass] += kw * (0.38f + 0.18f * macro);
                    acc[LayerCrackedEarth] += kw * 0.28f;
                    acc[LayerSporeAsh] += kw * 0.16f * micro;
                    acc[LayerSandDry] += kw * 0.10f;
                    acc[LayerGravel] += kw * 0.08f;
                    break;

                case KharDunBiomeZone.SporeGrove:
                    acc[LayerSporeAsh] += kw * (0.46f + 0.18f * macro);
                    acc[LayerAridGrass] += kw * (0.26f + 0.12f * micro);
                    acc[LayerWetSand] += kw * 0.12f;
                    acc[LayerCrackedEarth] += kw * 0.10f;
                    acc[LayerVolcanicDark] += kw * 0.06f;
                    break;

                case KharDunBiomeZone.CrystalSpires:
                    acc[LayerGravel] += kw * (0.34f + 0.14f * micro);
                    acc[LayerCliffRock] += kw * 0.22f;
                    acc[LayerVolcanicDark] += kw * (0.20f + 0.12f * macro);
                    acc[LayerCrackedEarth] += kw * 0.14f;
                    acc[LayerSandDry] += kw * 0.10f;
                    break;

                case KharDunBiomeZone.CosmicRuins:
                    acc[LayerGravel] += kw * 0.34f;
                    acc[LayerCliffRock] += kw * 0.26f;
                    acc[LayerCrackedEarth] += kw * 0.22f;
                    acc[LayerSandDry] += kw * 0.12f;
                    acc[LayerSporeAsh] += kw * 0.06f;
                    break;

                case KharDunBiomeZone.BrokenBastion:
                    acc[LayerVolcanicDark] += kw * 0.28f;
                    acc[LayerGravel] += kw * 0.32f;
                    acc[LayerCliffRock] += kw * 0.22f;
                    acc[LayerCrackedEarth] += kw * 0.14f;
                    acc[LayerSandDry] += kw * 0.04f;
                    break;

                case KharDunBiomeZone.Quarry:
                    acc[LayerCliffRock] += kw * (0.38f + 0.14f * macro);
                    acc[LayerGravel] += kw * (0.32f + 0.12f * micro);
                    acc[LayerCrackedEarth] += kw * 0.18f;
                    acc[LayerVolcanicDark] += kw * 0.10f;
                    acc[LayerSandDry] += kw * 0.02f;
                    break;

                case KharDunBiomeZone.EastCavernApproach:
                    acc[LayerVolcanicDark] += kw * (0.36f + 0.18f * macro);
                    acc[LayerSporeAsh] += kw * 0.24f;
                    acc[LayerCliffRock] += kw * 0.22f;
                    acc[LayerGravel] += kw * 0.14f;
                    acc[LayerCrackedEarth] += kw * 0.04f;
                    break;
            }
        }

        private static float SampleSmoothedWalkableBaseY(KharDunCenarioAGridData grid, float worldX, float worldZ, float fallbackY)
        {
            const float tile = KharDunCenarioAGridData.TileSizeMeters;
            const int W = KharDunCenarioAGridData.Width;
            const int H = KharDunCenarioAGridData.Height;

            float fgx = worldX / tile - 0.5f;
            float fgy = (H - 1) - (worldZ / tile - 0.5f);
            int cgx = ClampInt((int)Math.Round(fgx), 0, W - 1);
            int cgy = ClampInt((int)Math.Round(fgy), 0, H - 1);

            float sumW = 0f;
            float sumY = 0f;
            for (int dy = -1; dy <= 1; dy++)
            {
                int gy = cgy + dy;
                if (gy < 0 || gy >= H) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cgx + dx;
                    if (gx < 0 || gx >= W) continue;
                    if (!grid.Walkable[gx, gy]) continue;
                    if (IsInValeriusHillRect(gx, gy) && grid.ElevationSteps[gx, gy] > 3) continue;

                    float distX = gx - fgx;
                    float distY = gy - fgy;
                    float w = (float)Math.Exp(-(distX * distX + distY * distY) * 1.15f);
                    sumY += grid.GetWorldYAt(gx, gy) * w;
                    sumW += w;
                }
            }
            return sumW > 0.001f ? sumY / sumW : fallbackY;
        }

        private static float SampleCliffNeighborFactor(KharDunCenarioAGridData grid, float worldX, float worldZ)
        {
            const float tile = KharDunCenarioAGridData.TileSizeMeters;
            const int W = KharDunCenarioAGridData.Width;
            const int H = KharDunCenarioAGridData.Height;

            float fgx = worldX / tile - 0.5f;
            float fgy = (H - 1) - (worldZ / tile - 0.5f);
            int cgx = ClampInt((int)Math.Round(fgx), 0, W - 1);
            int cgy = ClampInt((int)Math.Round(fgy), 0, H - 1);

            float maxCliff = 0f;
            for (int dy = -1; dy <= 1; dy++)
            {
                int gy = cgy + dy;
                if (gy < 0 || gy >= H) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cgx + dx;
                    if (gx < 0 || gx >= W) continue;
                    if (grid.Walkable[gx, gy]) continue;

                    float d = (float)Math.Sqrt((gx - fgx) * (gx - fgx) + (gy - fgy) * (gy - fgy));
                    float f = 1f - Smoothstep(0.45f, 1.35f, d);
                    if (f > maxCliff) maxCliff = f;
                }
            }
            return maxCliff;
        }

        private static void ResolveSocketWorldXZ(
            KharDunCenarioAGridData grid,
            string socketName,
            int fallbackGX,
            int fallbackGY,
            out float worldX,
            out float worldZ)
        {
            if (grid != null && grid.Sockets != null)
            {
                for (int i = 0; i < grid.Sockets.Count; i++)
                {
                    var s = grid.Sockets[i];
                    if (s != null && string.Equals(s.Name, socketName, StringComparison.Ordinal))
                    {
                        worldX = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                        worldZ = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                        return;
                    }
                }
            }
            worldX = KharDunCenarioAGridData.GridToWorldX(fallbackGX);
            worldZ = KharDunCenarioAGridData.GridToWorldZ(fallbackGY);
        }

        private static float NearestSocketDistance(KharDunCenarioAGridData grid, float worldX, float worldZ)
        {
            if (grid == null || grid.Sockets == null || grid.Sockets.Count == 0)
                return 999f;

            float bestSq = 999999f;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null) continue;
                float sx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float dx = worldX - sx;
                float dz = worldZ - sz;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestSq) bestSq = d2;
            }
            return (float)Math.Sqrt(bestSq);
        }

        // ------------------------------------------------------------------ Matemática & ruído determinístico

        private static float Hash2D(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }

        private static float SampleValueNoise(float x, float z, int seed)
        {
            int ix = (int)Math.Floor(x);
            int iz = (int)Math.Floor(z);
            float fx = x - ix;
            float fz = z - iz;
            float u = fx * fx * (3f - 2f * fx);
            float v = fz * fz * (3f - 2f * fz);

            float a = Hash2D(ix, iz, seed);
            float b = Hash2D(ix + 1, iz, seed);
            float c = Hash2D(ix, iz + 1, seed);
            float d = Hash2D(ix + 1, iz + 1, seed);
            return Lerp(Lerp(a, b, u), Lerp(c, d, u), v);
        }

        private static float SampleFbm(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * SampleValueNoise(x * freq, z * freq, seed + i * 31);
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return norm > 0f ? sum / norm : 0.5f;
        }

        private static float SampleRidged(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - Math.Abs(SampleValueNoise(x * freq, z * freq, seed + i * 47) * 2f - 1f);
                sum += amp * n * n;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.11f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float Gaussian(float x, float center, float sigma)
        {
            float t = (x - center) / sigma;
            return (float)Math.Exp(-0.5f * t * t);
        }

        private static float Distance(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        private static int ClampInt(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            if (Math.Abs(edge1 - edge0) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
