using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Degrau visual da pilha 3D de moedas SOB no chão (moedas em tamanho real de moeda ~5,8 cm;
    /// quanto maior a quantia dropada pelo monstro, mais moedas reais são empilhadas em colunas e morros).
    /// </summary>
    public enum SobCoinPileTier
    {
        SingleCoin = 0,     // 1..25 SOB      — 1 moeda real até pequena pilhinha inicial (1..13 moedas)
        Handful = 1,        // 26..249 SOB    — <= 250: monte de moedas empilhadas e espalhadas (14..52 moedas)
        SmallMound = 2,     // 250..749 SOB   — 250+: morrinho de moedas (58..112 moedas)
        RichPile = 3,       // 750..1499 SOB  — 750+: morrinho maior (118..178 moedas)
        TreasureHoard = 4,  // 1500..2999 SOB — 1500+: monte maior de tesouro (184..232 moedas)
        DragonMountain = 5  // 3000+ SOB      — 3000+: montanha crescente de SOB (236..280 moedas)
    }

    public readonly struct SobCoinTransform
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float PitchDeg;
        public readonly float YawDeg;
        public readonly float RollDeg;
        public readonly float Scale;
        /// <summary>Camada ordenada de baixo (0) para cima para animação progressiva de queda e empilhamento.</summary>
        public readonly int StackLayer;

        public SobCoinTransform(
            float x,
            float y,
            float z,
            float pitchDeg,
            float yawDeg,
            float rollDeg,
            float scale,
            int stackLayer = 0)
        {
            X = x;
            Y = y;
            Z = z;
            PitchDeg = pitchDeg;
            YawDeg = yawDeg;
            RollDeg = rollDeg;
            Scale = scale;
            StackLayer = stackLayer;
        }
    }

    public sealed class SobCoinPilePlan
    {
        public int SobAmount;
        public SobCoinPileTier Tier;
        public int CoinCount;
        public int StackedColumnCount;
        public int TallestStackCoins;
        public int AnimationWaveCount;
        public float FootprintRadiusMeters;
        public float PileHeightMeters;
        public float BeamIntensity;
        public SobCoinTransform[] Coins = Array.Empty<SobCoinTransform>();
    }

    public readonly struct DropScatterOffset
    {
        public readonly float X;
        public readonly float Z;
        public readonly float ArcPeakHeight;
        public readonly float TravelSeconds;

        public DropScatterOffset(float x, float z, float arcPeakHeight, float travelSeconds)
        {
            X = x;
            Z = z;
            ArcPeakHeight = arcPeakHeight;
            TravelSeconds = travelSeconds;
        }
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de drop físico de loot e pilhas 3D dinâmicas de SOB no chão.
    /// </summary>
    public static class WorldLootDropRules
    {
        /// <summary>
        /// Caminhos oficiais em <c>Resources/</c> para o modelo 3D único da moeda SOB (<c>sob_coin.fbx</c>).
        /// </summary>
        public static readonly string[] SobCoinResourcePaths =
        {
            "Models/Currency/sob_coin",
            "Models/Items/sob_coin",
            "Models/Props/sob_coin",
            "Models/Currency/coin_sob",
            "Models/Items/coin_sob"
        };

        /// <summary>Diâmetro real de moeda metálica legível em 3ª pessoa (~5,8 cm frente ao herói de 1,82 m).</summary>
        public const float StandardCoinDiameterMeters = 0.058f;
        /// <summary>Espessura real da moeda SOB cunhada com relevo em ambas as faces (~1,02 cm).</summary>
        public const float StandardCoinThicknessMeters = 0.0102f;
        /// <summary>Teto de instâncias reais combinadas por pilha (mantém 1..6 draw calls mesmo em montanhas de 3000+ SOB).</summary>
        public const int MaxCoinsPerPile = 280;
        /// <summary>Máximo de ondas de queda/empilhamento de baixo para cima.</summary>
        public const int MaxStackingWaves = 6;
        public const float DefaultInteractRadiusMeters = 3.2f;
        public const float DefaultClickPickupRadiusMeters = 4.8f;
        public const float SobAutoMagnetRadiusMeters = 1.25f;
        public const float SobAutoMagnetSettleDelaySeconds = 0.85f;
        public const float DefaultDropLifetimeSeconds = 240f;

        public static SobCoinPileTier ResolvePileTier(int sobAmount)
        {
            if (sobAmount >= 3000) return SobCoinPileTier.DragonMountain;
            if (sobAmount >= 1500) return SobCoinPileTier.TreasureHoard;
            if (sobAmount >= 750) return SobCoinPileTier.RichPile;
            if (sobAmount >= 250) return SobCoinPileTier.SmallMound;
            if (sobAmount >= 26) return SobCoinPileTier.Handful;
            return SobCoinPileTier.SingleCoin;
        }

        /// <summary>
        /// Calcula quantas instâncias da moeda 3D em tamanho real compõem a pilha/morro para uma quantia de SOB:
        /// - 1..25 SOB: 1..13 moedas reais (1:1 de 1 até 5 SOB)
        /// - 26..249 SOB (&lt;= 250): 14..52 moedas (um monte de moedas)
        /// - 250..749 SOB: 58..112 moedas (um morrinho)
        /// - 750..1499 SOB: 118..178 moedas (um morrinho maior)
        /// - 1500..2999 SOB: 184..232 moedas (um monte maior)
        /// - 3000+ SOB: 236..280 moedas (montanha crescente)
        /// Monotonicamente não-decrescente: mais SOB nunca produz menos moedas.
        /// </summary>
        public static int ComputePileCoinCount(int sobAmount)
        {
            if (sobAmount <= 0) return 0;
            if (sobAmount <= 5) return sobAmount;
            if (sobAmount <= 25)
            {
                float t = (sobAmount - 6f) / 19f;
                return 6 + (int)Math.Floor(t * 7.99f); // 6..13
            }
            if (sobAmount <= 249)
            {
                float t = (sobAmount - 26f) / 223f;
                return 14 + (int)Math.Floor(t * 38.99f); // 14..52 (<= 250: monte de moedas)
            }
            if (sobAmount <= 749)
            {
                float t = (sobAmount - 250f) / 499f;
                return 58 + (int)Math.Floor(t * 54.99f); // 58..112 (250+: morrinho)
            }
            if (sobAmount <= 1499)
            {
                float t = (sobAmount - 750f) / 749f;
                return 118 + (int)Math.Floor(t * 60.99f); // 118..178 (750+: morrinho maior)
            }
            if (sobAmount <= 2999)
            {
                float t = (sobAmount - 1500f) / 1499f;
                return 184 + (int)Math.Floor(t * 48.99f); // 184..232 (1500+: monte maior)
            }

            // 3000..25000+ -> 236..280 moedas reais em montanha crescente ("e assim por diante")
            float hi = Math.Min(1f, (float)(Math.Log(sobAmount / 3000.0 + 1.0) / Math.Log(9.5)));
            return Math.Min(MaxCoinsPerPile, 236 + (int)Math.Floor(hi * (MaxCoinsPerPile - 236)));
        }

        private readonly struct PlacedCoinRecord
        {
            public readonly float X;
            public readonly float Z;
            public readonly float TopY;

            public PlacedCoinRecord(float x, float z, float topY)
            {
                X = x;
                Z = z;
                TopY = topY;
            }
        }

        /// <summary>
        /// Constrói o plano 3D determinístico da pilha/morro de moedas SOB com empilhamento físico real:
        /// 1) Colunas verticais empilhadas em grade hexagonal (sem colisão horizontal entre pilhas) com pico central e queda radial em degraus;
        /// 2) Moedas de encosta e borda resolvidas por consulta física de suporte (apoio real sobre as moedas abaixo + inclinação de repouso &lt;= 34°);
        /// 3) Camadas ordenadas de baixo para cima (<see cref="SobCoinTransform.StackLayer"/>) para queda e empilhamento progressivo no chão.
        /// Todas as moedas mantêm escala 1:1 de moeda real (<see cref="StandardCoinDiameterMeters"/>).
        /// </summary>
        public static SobCoinPilePlan BuildSobCoinPilePlan(int sobAmount, int seed = 0)
        {
            int safeAmount = Math.Max(0, sobAmount);
            int count = ComputePileCoinCount(safeAmount);
            SobCoinPileTier tier = ResolvePileTier(safeAmount);

            var plan = new SobCoinPilePlan
            {
                SobAmount = safeAmount,
                Tier = tier,
                CoinCount = count
            };

            if (count == 0)
                return plan;

            const float D = StandardCoinDiameterMeters;
            const float R = D * 0.5f;
            const float T = StandardCoinThicknessMeters;
            const float goldenAngle = 2.39996323f;

            plan.BeamIntensity = tier switch
            {
                SobCoinPileTier.SingleCoin => 0.30f,
                SobCoinPileTier.Handful => 0.48f,
                SobCoinPileTier.SmallMound => 0.68f,
                SobCoinPileTier.RichPile => 0.90f,
                SobCoinPileTier.TreasureHoard => 1.12f,
                _ => 1.32f
            };

            var coins = new SobCoinTransform[count];
            var supportMap = new PlacedCoinRecord[count];
            int placed = 0;
            float maxY = T;
            float maxR = R;

            if (count == 1)
            {
                float yaw = Hash01(seed * 31 + 7) * 360f;
                float flipRoll = Hash01(seed * 17 + 3) < 0.35f ? 180f : 0f;
                coins[0] = new SobCoinTransform(0f, T * 0.5f, 0f, 0f, yaw, flipRoll, 1f, 0);
                plan.Coins = coins;
                plan.StackedColumnCount = 1;
                plan.TallestStackCoins = 1;
                plan.AnimationWaveCount = 1;
                plan.FootprintRadiusMeters = R;
                plan.PileHeightMeters = T;
                return plan;
            }

            // =========================================================================
            // FASE 1: Colunas verticais empilhadas em malha hexagonal compacta (anéis 0..4)
            //         ~76% das moedas formam pilhas em degraus cônicos do centro até o chão
            //         (espaçamento >= 1,07 * D garante zero interpenetração entre pilhas)
            // =========================================================================
            int stackBudget = count <= 4
                ? Math.Max(2, count - 1)
                : Math.Max(3, (int)Math.Round(count * 0.76f));

            // Altura da coluna central cresce monotonicamente em proporção natural de morro de moedas
            int targetPeakStack = count <= 2 ? count
                : count <= 5 ? 3
                : Math.Min(stackBudget, Math.Max(3, (int)Math.Round(0.8 + Math.Pow(count, 0.46) * 1.05)));

            // Gera até 5 anéis hexagonais ao redor do centro (0,0) (até 61 colunas)
            float hexSpacing = D * 1.07f;
            float baseRot = Hash01(seed * 23 + 5) * 6.2831853f;
            float cosB = (float)Math.Cos(baseRot);
            float sinB = (float)Math.Sin(baseRot);

            const int maxHexRing = 4;
            var hexCandidates = new System.Collections.Generic.List<(float x, float z, float dist, int ring)>(61);
            for (int q = -maxHexRing; q <= maxHexRing; q++)
            {
                for (int rHex = -maxHexRing; rHex <= maxHexRing; rHex++)
                {
                    int sHex = -q - rHex;
                    int ring = Math.Max(Math.Abs(q), Math.Max(Math.Abs(rHex), Math.Abs(sHex)));
                    if (ring > maxHexRing) continue;

                    float lx = hexSpacing * (q + rHex * 0.5f);
                    float lz = hexSpacing * (rHex * 0.8660254f);
                    float wx = lx * cosB - lz * sinB;
                    float wz = lx * sinB + lz * cosB;
                    int colHash = seed + q * 97 + rHex * 193;
                    if (ring > 0)
                    {
                        wx += (Hash01(colHash + 11) - 0.5f) * D * 0.045f;
                        wz += (Hash01(colHash + 29) - 0.5f) * D * 0.045f;
                    }
                    float dist = (float)Math.Sqrt(wx * wx + wz * wz) + Hash01(colHash + 43) * 0.0015f;
                    hexCandidates.Add((wx, wz, dist, ring));
                }
            }
            hexCandidates.Sort((a, b) => a.dist.CompareTo(b.dist));

            // Aloca colunas do centro para fora afinando suavemente até 1..2 moedas nas bordas do morro
            var colHeights = new System.Collections.Generic.List<int>(61);
            int remainingStack = stackBudget;
            int colIdx = 0;
            while (remainingStack > 0 && colIdx < hexCandidates.Count)
            {
                int ring = hexCandidates[colIdx].ring;
                int desired;
                if (colIdx == 0)
                {
                    desired = Math.Min(remainingStack, targetPeakStack);
                }
                else
                {
                    float ringFactor = ring == 1 ? 0.68f : (ring == 2 ? 0.42f : (ring == 3 ? 0.24f : 0.14f));
                    float colVar = 0.88f + Hash01(seed + colIdx * 61 + 17) * 0.24f;
                    int minColH = ring >= 3 ? 1 : 2;
                    int hEst = Math.Max(minColH, (int)Math.Round(targetPeakStack * ringFactor * colVar));
                    hEst = Math.Min(hEst, Math.Max(minColH, targetPeakStack - ring));
                    desired = Math.Min(remainingStack, hEst);
                }
                colHeights.Add(desired);
                remainingStack -= desired;
                colIdx++;
            }
            int extraIdx = 0;
            while (remainingStack > 0 && colHeights.Count > 0)
            {
                colHeights[extraIdx % colHeights.Count]++;
                remainingStack--;
                extraIdx++;
            }

            int tallestStack = 0;
            int activeCols = colHeights.Count;
            for (int c = 0; c < colHeights.Count && placed < count; c++)
            {
                int hCount = colHeights[c];
                if (hCount <= 0) continue;
                if (hCount > tallestStack) tallestStack = hCount;

                float bx = hexCandidates[c].x;
                float bz = hexCandidates[c].z;
                // Leve deriva orgânica acumulada ao subir a pilha (como moedas empilhadas reais, sem tombar)
                float driftX = 0f;
                float driftZ = 0f;

                for (int h = 0; h < hCount && placed < count; h++)
                {
                    if (h > 0)
                    {
                        driftX = Math.Max(-D * 0.075f, Math.Min(D * 0.075f, driftX + (Hash01(seed + placed * 41 + 3) - 0.5f) * D * 0.042f));
                        driftZ = Math.Max(-D * 0.075f, Math.Min(D * 0.075f, driftZ + (Hash01(seed + placed * 53 + 11) - 0.5f) * D * 0.042f));
                    }

                    float cx = bx + driftX;
                    float cz = bz + driftZ;
                    float cy = T * (0.5f + h * 0.985f);
                    float tiltX = h == 0 ? 0f : (Hash01(seed + placed * 67 + 1) - 0.5f) * 2.0f;
                    float tiltZ = h == 0 ? 0f : (Hash01(seed + placed * 71 + 2) - 0.5f) * 2.0f;
                    float yaw = Hash01(seed + placed * 89 + 5) * 360f;
                    float flipRoll = Hash01(seed + placed * 97 + 7) < 0.42f ? 180f : 0f;

                    coins[placed] = new SobCoinTransform(cx, cy, cz, tiltX, yaw, flipRoll + tiltZ, 1f, 0);
                    supportMap[placed] = new PlacedCoinRecord(cx, cz, cy + T * 0.5f);
                    maxY = Math.Max(maxY, cy + T * 0.5f);
                    maxR = Math.Max(maxR, (float)Math.Sqrt(cx * cx + cz * cz) + R);
                    placed++;
                }
            }

            // =========================================================================
            // FASE 2: Moedas soltas apoiadas com gravidade real no centro de massa (hC):
            //         - Se há suporte sob o centro (hC > 0): apoia diretamente sobre hC;
            //         - Se o centro está sobre o chão (hC == 0): deita no chão ou encosta
            //           suavemente na base (<= 22°), NUNCA flutuando em balanço no ar!
            // =========================================================================
            float peakStackTopY = maxY;
            float coreRadius = Math.Max(R * 1.15f, maxR - R * 0.15f);
            int remaining = count - placed;
            int innerDrapeCount = (int)Math.Round(remaining * 0.35f);

            float SampleSupportHeight(float px, float pz, int placedCount)
            {
                float best = 0f;
                float hitRadiusSq = (R * 0.98f) * (R * 0.98f);
                for (int k = 0; k < placedCount; k++)
                {
                    float dx = px - supportMap[k].X;
                    float dz = pz - supportMap[k].Z;
                    if (dx * dx + dz * dz <= hitRadiusSq)
                    {
                        if (supportMap[k].TopY > best)
                            best = supportMap[k].TopY;
                    }
                }
                return best;
            }

            const float sampleOff = R * 0.72f;
            const float sampleSpan = sampleOff * 2f;

            for (int i = 0; i < remaining && placed < count; i++)
            {
                bool isInnerCap = i < innerDrapeCount && count >= 14;
                float cx, cz;

                if (isInnerCap)
                {
                    // Coloca sobre os degraus internos das pilhas (onde há suporte sólido real sob o centro)
                    int targetCol = Math.Min(colHeights.Count - 1, 1 + (i % Math.Max(1, colHeights.Count - 1)));
                    float angOff = Hash01(seed + i * 37 + 13) * 6.2831853f;
                    float offDist = R * (0.18f + Hash01(seed + i * 43 + 7) * 0.34f);
                    cx = hexCandidates[targetCol].x + (float)Math.Cos(angOff) * offDist;
                    cz = hexCandidates[targetCol].z + (float)Math.Sin(angOff) * offDist;
                }
                else
                {
                    // Moedas espalhadas ao redor da base do morrinho no chão
                    int spillIdx = i - (count >= 14 ? innerDrapeCount : 0);
                    int spillTotal = Math.Max(1, remaining - (count >= 14 ? innerDrapeCount : 0));
                    float u = spillTotal <= 1 ? 0.45f : (float)spillIdx / (spillTotal - 1);
                    float ang = (spillIdx + 3) * goldenAngle + Hash01(seed + spillIdx * 59 + 19) * 0.55f;
                    float minSpill = coreRadius + R * 0.55f;
                    float maxSpill = coreRadius + D * 1.15f;
                    float rad = minSpill + (maxSpill - minSpill) * (0.10f + 0.90f * (float)Math.Sqrt(u));
                    cx = (float)Math.Cos(ang) * rad;
                    cz = (float)Math.Sin(ang) * rad;
                }

                // Gravidade real: altura ancora SEMPRE no suporte diretamente abaixo do centro (hC)!
                float hC = SampleSupportHeight(cx, cz, placed);
                float hPx = SampleSupportHeight(cx + sampleOff, cz, placed);
                float hNx = SampleSupportHeight(cx - sampleOff, cz, placed);
                float hPz = SampleSupportHeight(cx, cz + sampleOff, placed);
                float hNz = SampleSupportHeight(cx, cz - sampleOff, placed);

                float tiltDeg = 0f;
                float yawDeg = Hash01(seed + placed * 107 + 9) * 360f;
                float flipRoll = Hash01(seed + placed * 113 + 3) < 0.45f ? 180f : 0f;
                float cy;

                if (hC > 0.0005f)
                {
                    // Centro apoiado sobre uma moeda/pilha: verifica pequena inclinação estável com vizinhos próximos
                    float cPx = Math.Abs(hPx - hC) <= T * 2.2f ? hPx : hC;
                    float cNx = Math.Abs(hNx - hC) <= T * 2.2f ? hNx : hC;
                    float cPz = Math.Abs(hPz - hC) <= T * 2.2f ? hPz : hC;
                    float cNz = Math.Abs(hNz - hC) <= T * 2.2f ? hNz : hC;

                    float slopeX = (cPx - cNx) / sampleSpan;
                    float slopeZ = (cPz - cNz) / sampleSpan;
                    float slopeMag = (float)Math.Sqrt(slopeX * slopeX + slopeZ * slopeZ);
                    const float maxCapTan = 0.364f; // <= 20°
                    if (slopeMag > maxCapTan)
                    {
                        float sc = maxCapTan / slopeMag;
                        slopeX *= sc;
                        slopeZ *= sc;
                    }
                    float invLen = 1f / (float)Math.Sqrt(slopeX * slopeX + 1f + slopeZ * slopeZ);
                    float nx = -slopeX * invLen;
                    float ny = invLen;
                    float nz = -slopeZ * invLen;
                    float tiltRad = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, ny)));
                    tiltDeg = tiltRad * 57.29578f;
                    if (tiltDeg > 1.5f)
                        yawDeg = (float)Math.Atan2(nx, nz) * 57.29578f;

                    float minClear = R * (float)Math.Sin(tiltRad) + (T * 0.5f) * (float)Math.Cos(tiltRad);
                    float maxShoulderY = Math.Max(minClear, peakStackTopY - minClear);
                    cy = Math.Max(minClear, Math.Min(hC + T * 0.48f, maxShoulderY));
                }
                else
                {
                    // Centro sobre o chão: repousa firme no chão ou levemente apoiada (<= 18°) sobre 1 moeda vizinha baixa
                    float maxEdge = Math.Max(Math.Max(hPx, hNx), Math.Max(hPz, hNz));
                    if (maxEdge > 0.0005f && maxEdge <= T * 1.9f)
                    {
                        float ePx = hPx <= T * 1.9f ? hPx : 0f;
                        float eNx = hNx <= T * 1.9f ? hNx : 0f;
                        float ePz = hPz <= T * 1.9f ? hPz : 0f;
                        float eNz = hNz <= T * 1.9f ? hNz : 0f;
                        float slopeX = (ePx - eNx) / sampleSpan;
                        float slopeZ = (ePz - eNz) / sampleSpan;
                        float slopeMag = (float)Math.Sqrt(slopeX * slopeX + slopeZ * slopeZ);
                        const float maxFloorLeanTan = 0.325f; // <= 18°
                        if (slopeMag > maxFloorLeanTan)
                        {
                            float sc = maxFloorLeanTan / slopeMag;
                            slopeX *= sc;
                            slopeZ *= sc;
                        }
                        float invLen = 1f / (float)Math.Sqrt(slopeX * slopeX + 1f + slopeZ * slopeZ);
                        float nx = -slopeX * invLen;
                        float ny = invLen;
                        float nz = -slopeZ * invLen;
                        float tiltRad = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, ny)));
                        tiltDeg = tiltRad * 57.29578f;
                        if (tiltDeg > 1.5f)
                            yawDeg = (float)Math.Atan2(nx, nz) * 57.29578f;
                        cy = R * (float)Math.Sin(tiltRad) + (T * 0.5f) * (float)Math.Cos(tiltRad);
                    }
                    else
                    {
                        // Plana e firme no chão!
                        cy = T * 0.5f;
                    }
                }

                float coinTopClear = R * (float)Math.Sin(tiltDeg * 0.01745329f) + (T * 0.5f) * (float)Math.Cos(tiltDeg * 0.01745329f);
                coins[placed] = new SobCoinTransform(cx, cy, cz, tiltDeg, yawDeg, flipRoll, 1f, 0);
                supportMap[placed] = new PlacedCoinRecord(cx, cz, cy + T * 0.50f);
                maxY = Math.Max(maxY, cy + coinTopClear);
                maxR = Math.Max(maxR, (float)Math.Sqrt(cx * cx + cz * cz) + R);
                placed++;
            }

            // =========================================================================
            // FASE 3: Classifica cada moeda em camadas de empilhamento (0 = chão .. topo)
            //         para queda progressiva construindo a pilha/morro em tempo real
            // =========================================================================
            int waveCount = count <= 5
                ? count
                : Math.Min(MaxStackingWaves, 2 + (int)tier);
            float minY = T * 0.5f;
            float spanY = Math.Max(T, maxY - minY);

            for (int i = 0; i < count; i++)
            {
                var c = coins[i];
                float normH = Math.Max(0f, Math.Min(0.9999f, (c.Y - minY) / spanY));
                int layer = count <= 5 ? i : (int)Math.Floor(normH * waveCount);
                layer = Math.Max(0, Math.Min(waveCount - 1, layer));
                coins[i] = new SobCoinTransform(c.X, c.Y, c.Z, c.PitchDeg, c.YawDeg, c.RollDeg, c.Scale, layer);
            }

            plan.Coins = coins;
            plan.StackedColumnCount = activeCols;
            plan.TallestStackCoins = tallestStack;
            plan.AnimationWaveCount = waveCount;
            plan.FootprintRadiusMeters = Math.Max(R, maxR);
            plan.PileHeightMeters = Math.Max(T, maxY);
            return plan;
        }

        /// <summary>
        /// Espalha os drops de um monstro em ângulo áureo sem empilhar um item exatamente em cima do outro.
        /// </summary>
        public static DropScatterOffset[] ComputeDropScatterOffsets(
            int dropCount,
            int seed,
            float minRadiusMeters = 0.95f,
            float maxRadiusMeters = 2.25f)
        {
            if (dropCount <= 0) return Array.Empty<DropScatterOffset>();
            var list = new DropScatterOffset[dropCount];
            const float goldenAngle = 2.39996323f;
            float baseAngle = Hash01(seed * 131 + 17) * 6.2831853f;
            float safeMin = Math.Max(0.35f, minRadiusMeters);
            float safeMax = Math.Max(safeMin + 0.15f, maxRadiusMeters);

            for (int i = 0; i < dropCount; i++)
            {
                float angle = baseAngle + i * goldenAngle + (Hash01(seed + i * 37) - 0.5f) * 0.28f;
                float ringT = dropCount == 1 ? 0.35f : Math.Min(1f, (float)i / Math.Max(1, dropCount - 1));
                float jitter = Hash01(seed + i * 59 + 5) * 0.30f;
                float radius = safeMin + (safeMax - safeMin) * Math.Min(1f, ringT * 0.72f + jitter);
                float peak = 1.15f + Hash01(seed + i * 73 + 9) * 0.55f;
                float travel = 0.44f + Hash01(seed + i * 83 + 13) * 0.16f;
                list[i] = new DropScatterOffset(
                    (float)Math.Cos(angle) * radius,
                    (float)Math.Sin(angle) * radius,
                    peak,
                    travel);
            }
            return list;
        }

        /// <summary>
        /// Altura extra (Y) da parábola de arremesso + quique curto ao tocar o chão (<paramref name="t01"/> em 0..1).
        /// </summary>
        public static float EvaluateParabolicBounceY(
            float t01,
            float startOffsetY = 0.85f,
            float arcPeakHeight = 1.35f,
            float bounceHeight = 0.24f)
        {
            float t = Math.Max(0f, Math.Min(1f, t01));
            const float firstLanding = 0.78f;
            if (t <= firstLanding)
            {
                float u = t / firstLanding;
                float linearStart = startOffsetY * (1f - u);
                float parabola = 4f * arcPeakHeight * u * (1f - u);
                return Math.Max(0f, linearStart + parabola);
            }

            float b = (t - firstLanding) / (1f - firstLanding);
            return Math.Max(0f, 4f * bounceHeight * b * (1f - b));
        }

        public static string FormatPickupPrompt(bool isSob, int sobAmount, string itemName, int quantity, GameLanguage lang)
        {
            if (isSob)
            {
                return lang == GameLanguage.EN
                    ? $"Pick up {sobAmount:N0} SOB"
                    : $"Pegar {sobAmount:N0} SOB";
            }

            string cleanName = string.IsNullOrWhiteSpace(itemName) ? "Item" : itemName.Trim();
            string qtySuffix = quantity > 1 ? $" ×{quantity}" : string.Empty;
            return lang == GameLanguage.EN
                ? $"Pick up {cleanName}{qtySuffix}"
                : $"Pegar {cleanName}{qtySuffix}";
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed * 747796405u + 2891336453u;
                n = ((n >> ((int)((n >> 28) + 4u))) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }
    }
}
