using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regra canônica de progressão de nível dos monstros por profundidade no mapa ("quanto mais pra dentro, maior o nível").
    /// Fonte única de verdade para:
    /// - Khar-Dûn Cenário A (Cratera da Nave, 72×44 = 230,4 m): distância real a partir da Base/Nave (11,21) → Lv. 1..5.
    /// - Khar-Dûn Cenário B (Guerra dos 4 Pilares): anéis concêntricos a partir da praça central → Lv. 4..6.
    /// - Khar-Dûn Cenário C 5× (Cidade do Koor → Cidadela Final, 180×74 = 288 m): avanço Leste→Oeste → Lv. 5..9 (Generais 7..9, Boss 10).
    /// - Vael-Mora Superfície (500×500 m): distância a partir do pouso/spawn (250,58) → bônus de profundidade +0..+3.
    /// - Vael-Mora Grande Caverna da Serpente (Alas 1..4, lz -67..+31): avanço rumo ao Trono → bônus +0..+3.
    /// - Vael-Mora Labirinto do Abismo 2.5D (col 2..58, row 1..18): profundidade da entrada até a Fossa/Pré-Boss → bônus +0..+3.
    /// </summary>
    public static class MapDepthLevelRules
    {
        // ==================== KHAR-DÛN CENÁRIO A (Cratera da Nave: Oeste → Leste) ====================
        public const float CenarioASpawnGridX = 11f;
        public const float CenarioASpawnGridY = 21f;
        public const int CenarioAHeight = 44;
        public const float CenarioATileSizeMeters = 3.2f;
        public const int CenarioAMinLevel = 1;
        public const int CenarioAMaxLevel = 5;

        // ==================== KHAR-DÛN CENÁRIO C 5× (Cidade do Koor Leste → Cidadela Oeste) ====================
        public const int CenarioCHeight = 74;
        public const float CenarioCTileSizeMeters = 1.6f;
        public const float CenarioCWorldOriginX = -120 * CenarioCTileSizeMeters; // -192.0 m
        public const float CenarioCWorldOriginZ = -15 * CenarioCTileSizeMeters;  // -24.0 m
        public const int CenarioCMinLevel = 5;
        public const int CenarioCMaxNormalLevel = 9;
        public const int CenarioCBossLevel = 10;

        // ==================== VAEL-MORA (Superfície, Grande Caverna e Abismo) ====================
        public const float VaelMoraSpawnX = 250f;
        public const float VaelMoraSpawnZ = 58f;
        public const float VaelMoraSerpentAltarX = 420f;
        public const float VaelMoraSerpentAltarZ = 380f;
        public const float VaelMoraSerpentBodyX = 468f;
        public const float VaelMoraSerpentBodyZ = 468f;
        public const float VaelMoraAbyssCellSize = 4f;
        public const int VaelMoraMaxDepthBonus = 3;

        /// <summary>Normaliza um valor escalar entre <paramref name="startValue"/> (0) e <paramref name="endValue"/> (1).</summary>
        public static float ComputeNormalizedDepth(float value, float startValue, float endValue)
        {
            float span = endValue - startValue;
            if (Math.Abs(span) < 1e-5f) return 0f;
            float t = (value - startValue) / span;
            if (t < 0f) return 0f;
            if (t > 1f) return 1f;
            return t;
        }

        /// <summary>Distância em tiles do grid a partir do Spawn da Base/Nave no Cenário A (11, 21).</summary>
        public static float ComputeKharDunCenarioAGridDistance(float gridX, float gridY)
        {
            float dx = gridX - CenarioASpawnGridX;
            float dy = gridY - CenarioASpawnGridY;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Nível progressivo no Cenário A (Lv. 1 perto da nave → Lv. 5 na boca da caverna a Leste):
        /// - dist &lt; 17.5 tiles (~56 m): Lv. 1 (saída imediata da base — S1, L1, B1, M1, entrada C1)
        /// - 17.5..29.0 tiles (~56–93 m): Lv. 2 (N1, M2, B2, S2, L4, L5)
        /// - 29.0..40.5 tiles (~93–130 m): Lv. 3 (M3, B3, N2 — MiniBoss_C = Lv. 4)
        /// - 40.5..52.0 tiles (~130–166 m): Lv. 4 (N3, E1, E2, L2, L3 — MiniBoss_M / MiniBoss_B = Lv. 5)
        /// - dist &gt;= 52.0 tiles (~166 m+): Lv. 5 (K1, L6 na boca da caverna / Valerius)
        /// </summary>
        public static int ComputeKharDunCenarioALevel(float gridX, float gridY, bool isMiniBoss = false)
        {
            float d = ComputeKharDunCenarioAGridDistance(gridX, gridY);
            int baseLv;
            if (d < 17.5f) baseLv = 1;
            else if (d < 29.0f) baseLv = 2;
            else if (d < 40.5f) baseLv = 3;
            else if (d < 52.0f) baseLv = 4;
            else baseLv = 5;

            if (isMiniBoss)
                return Math.Min(CenarioAMaxLevel, baseLv + 1);
            return Math.Clamp(baseLv, CenarioAMinLevel, CenarioAMaxLevel);
        }

        /// <summary>Converte posição de mundo (X, Z) do Cenário A (72×44, 3,2 m/tile) para o nível de profundidade correspondente.</summary>
        public static int ComputeKharDunCenarioALevelFromWorld(float worldX, float worldZ, bool isMiniBoss = false)
        {
            float gx = worldX / CenarioATileSizeMeters - 0.5f;
            float gy = (CenarioAHeight - 1) - (worldZ / CenarioATileSizeMeters - 0.5f);
            return ComputeKharDunCenarioALevel(gx, gy, isMiniBoss);
        }

        /// <summary>
        /// Nível progressivo no Cenário C 5× (avanço Leste → Oeste da Cidade do Koor em gx=172 até a Cidadela do Boss em gx=11):
        /// - Setor Leste próximo à Cidade do Koor (gx &gt;= 147): base Lv. 5 (líder do bando Lv. 6)
        /// - Setor Leste Profundo / Portão &amp; Loop (133 &lt;= gx &lt; 147): base Lv. 6 · Generais Lv. 7
        /// - Salão dos Ecos &amp; Águas Subterrâneas Leste (94 &lt;= gx &lt; 133): base Lv. 7
        /// - Águas Subterrâneas Oeste (70 &lt;= gx &lt; 94): base Lv. 7 (líder Lv. 8) · General das Profundezas Lv. 8
        /// - Galeria Cristalina &amp; Lago do Abismo (48 &lt;= gx &lt; 70): base Lv. 8 (líder Lv. 9)
        /// - Vestíbulo do Abismo (gx &lt; 48): base Lv. 9 · General do Abismo Lv. 9
        /// - Cidadela Final (Boss Colosso): Lv. 10
        /// </summary>
        public static int ComputeKharDunCenarioCLevel(float gridX, float gridY, bool isGeneral = false, bool isBoss = false, bool isPackLeader = false)
        {
            if (isBoss) return CenarioCBossLevel;

            if (isGeneral)
            {
                if (gridX >= 133f) return 7;
                if (gridX >= 70f) return 8;
                return CenarioCMaxNormalLevel; // 9 (General do Abismo antes do Boss Lv. 10)
            }

            int lv;
            if (gridX >= 147f) lv = isPackLeader ? 6 : 5;
            else if (gridX >= 133f) lv = 6;
            else if (gridX >= 94f) lv = 7;
            else if (gridX >= 70f) lv = isPackLeader ? 8 : 7;
            else if (gridX >= 48f) lv = isPackLeader ? 9 : 8;
            else lv = 9;

            return Math.Clamp(lv, CenarioCMinLevel, CenarioCMaxNormalLevel);
        }

        /// <summary>Converte posição de mundo (X, Z) do Cenário C 5× para o nível de profundidade correspondente.</summary>
        public static int ComputeKharDunCenarioCLevelFromWorld(float worldX, float worldZ, bool isGeneral = false, bool isBoss = false)
        {
            float gx = (worldX - CenarioCWorldOriginX) / CenarioCTileSizeMeters - 0.5f;
            float gy = (CenarioCHeight - 1) - ((worldZ - CenarioCWorldOriginZ) / CenarioCTileSizeMeters - 0.5f);
            return ComputeKharDunCenarioCLevel(gx, gy, isGeneral, isBoss, isPackLeader: false);
        }

        /// <summary>
        /// Guerra dos 4 Pilares (Cenário B): anéis internos nascem no nível mínimo e os anéis externos/profundos sobem até o máximo.
        /// </summary>
        public static int ComputePillarWarRingLevel(float distFromCenterMeters, float minRingRadius, float maxRingRadius, int minLevel, int maxLevel)
        {
            int lo = Math.Max(1, minLevel);
            int hi = Math.Max(lo, maxLevel);
            if (hi == lo) return lo;
            float t = ComputeNormalizedDepth(distFromCenterMeters, minRingRadius, maxRingRadius);
            int lv = lo + (int)Math.Round(t * (hi - lo));
            return Math.Clamp(lv, lo, hi);
        }

        /// <summary>
        /// Bônus de profundidade na Superfície de Vael-Mora (500×500 m) a partir da Margem dos Destroços (250, 58):
        /// - &lt; 165 m: +0 (faixa externa / aproximação sul)
        /// - 165..255 m: +1 (Bosque de Vidro / Ruínas externas e médias)
        /// - 255..345 m: +2 (Clareira Ancestral / Ruínas profundas / acesso sul do Templo)
        /// - &gt;= 345 m: +3 (Templo do Pêndulo / extremos norte, nordeste e noroeste)
        /// </summary>
        public static int ComputeVaelMoraSurfaceDepthBonus(float worldX, float worldZ)
        {
            float dx = worldX - VaelMoraSpawnX;
            float dz = worldZ - VaelMoraSpawnZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 165f) return 0;
            if (d < 255f) return 1;
            if (d < 345f) return 2;
            return VaelMoraMaxDepthBonus;
        }

        /// <summary>
        /// Bônus de profundidade dentro da Grande Caverna da Serpente por Ala (lz = -67 na entrada Sul → +31 no Trono):
        /// - Ala 1 (lz &lt;= -49): +0
        /// - Ala 2 (-49 &lt; lz &lt;= -25): +1
        /// - Ala 3 (-25 &lt; lz &lt;= 9): +2
        /// - Ala 4 (lz &gt; 9): +3
        /// </summary>
        public static int ComputeVaelMoraSerpentCavernDepthBonusFromLocalZ(float localZ)
        {
            if (localZ <= -49f) return 0;
            if (localZ <= -25f) return 1;
            if (localZ <= 9f) return 2;
            return VaelMoraMaxDepthBonus;
        }

        /// <summary>Converte posição de mundo (X, Z) de Vael-Mora para o eixo local +Z da Caverna da Serpente e devolve o bônus (+0..+3).</summary>
        public static int ComputeVaelMoraSerpentCavernDepthBonusFromWorld(float worldX, float worldZ)
        {
            float tx = VaelMoraSerpentBodyX - VaelMoraSerpentAltarX;
            float tz = VaelMoraSerpentBodyZ - VaelMoraSerpentAltarZ;
            float len = (float)Math.Sqrt(tx * tx + tz * tz);
            if (len < 1e-4f) return 0;
            float szx = tx / len;
            float szz = tz / len;
            float rx = worldX - VaelMoraSerpentAltarX;
            float rz = worldZ - VaelMoraSerpentAltarZ;
            float localZ = rx * szx + rz * szz;
            return ComputeVaelMoraSerpentCavernDepthBonusFromLocalZ(localZ);
        }

        /// <summary>
        /// Bônus de profundidade no Labirinto do Abismo 2.5D (entrada topo-esquerda col=2,row=1 → Fossa/Pré-Boss col=58,row=17):
        /// combina avanço horizontal (65%) e descida vertical (35%) em 4 degraus (+0..+3).
        /// </summary>
        public static int ComputeVaelMoraAbyssDepthBonusFromCell(float col, float row)
        {
            float tx = ComputeNormalizedDepth(col, 3f, 58f);
            float ty = ComputeNormalizedDepth(row, 1f, 17f);
            float depth01 = Math.Clamp(tx * 0.65f + ty * 0.35f, 0f, 1f);
            if (depth01 < 0.30f) return 0;
            if (depth01 < 0.58f) return 1;
            if (depth01 < 0.80f) return 2;
            return VaelMoraMaxDepthBonus;
        }

        /// <summary>Versão em coordenadas locais (X direita, Y negativo para baixo) do Labirinto do Abismo 2.5D.</summary>
        public static int ComputeVaelMoraAbyssDepthBonusFromLocalPos(float localX, float localY)
        {
            float col = localX / VaelMoraAbyssCellSize;
            float row = -localY / VaelMoraAbyssCellSize;
            return ComputeVaelMoraAbyssDepthBonusFromCell(col, row);
        }
    }
}
