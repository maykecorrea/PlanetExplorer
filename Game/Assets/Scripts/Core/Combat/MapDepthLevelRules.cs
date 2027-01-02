using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regra canônica de progressão de nível dos monstros por profundidade no mapa ("quanto mais pra dentro, maior o nível").
    /// Fonte única de verdade para:
    /// - Khar-Dûn Cenário A (Mapa Externo da 1ª Fase, 72×44 = 230,4 m): distância real da Base/Nave (11,21) → Lv. 1..7 (General Dragão de 3 Cabeças na Pedreira = Lv. 7).
    /// - Khar-Dûn Cenário B (Guerra dos 4 Pilares / Caverna): anéis concêntricos → Lv. 8..13.
    /// - Khar-Dûn Cenário C 5× (Caverna da 1ª Fase: Cidade do Koor → Cidadela Final, 180×74 = 288 m): avanço Leste→Oeste → Lv. 8..13 (Generais 11..13, Boss da Caverna 15).
    /// - Fase 2 (Vael-Mora — tabela registrada para a 2ª fase): Lv. 17..25 (parte inicial até 20, floresta 20, cobras 22, caverna do Glob 25).
    /// </summary>
    public static class MapDepthLevelRules
    {
        // ==================== KHAR-DÛN CENÁRIO A (Mapa Externo 1ª Fase: Oeste → Leste) ====================
        public const float CenarioASpawnGridX = 11f;
        public const float CenarioASpawnGridY = 21f;
        public const int CenarioAHeight = 44;
        public const float CenarioATileSizeMeters = 3.2f;
        public const int CenarioAMinLevel = 1;
        public const int CenarioAMaxLevel = 7;
        public const int CenarioAGeneralDragonLevel = 7;

        // ==================== KHAR-DÛN CENÁRIO B & C (Caverna 1ª Fase: Lv. 8..13, Boss 15) ====================
        public const int CenarioBMinLevel = 8;
        public const int CenarioBMaxLevel = 13;
        public const int CenarioCHeight = 74;
        public const float CenarioCTileSizeMeters = 1.6f;
        public const float CenarioCWorldOriginX = -120 * CenarioCTileSizeMeters; // -192.0 m
        public const float CenarioCWorldOriginZ = -15 * CenarioCTileSizeMeters;  // -24.0 m
        public const int CenarioCMinLevel = 8;
        public const int CenarioCMaxNormalLevel = 13;
        public const int CenarioCBossLevel = 15;

        // ==================== FASE 2 — VAEL-MORA (Tabela Oficial Registrada: Lv. 17..25) ====================
        public const int Phase2MinLevel = 17;
        public const int Phase2InitialMaxLevel = 20;
        public const int Phase2ForestLevel = 20;
        public const int Phase2SerpentLevel = 22;
        public const int Phase2GlobCavernLevel = 25;
        public const int Phase2MaxLevel = 25;
        public const int Phase2VaelLevel = 26;

        public const float VaelMoraSpawnX = 500f;
        public const float VaelMoraSpawnZ = 116f;
        public const float VaelMoraSerpentAltarX = 840f;
        public const float VaelMoraSerpentAltarZ = 760f;
        public const float VaelMoraSerpentBodyX = 936f;
        public const float VaelMoraSerpentBodyZ = 936f;
        public const float VaelMoraAbyssCellSize = 4f;
        public const int VaelMoraMaxDepthBonus = 3;

        public static float ComputeNormalizedDepth(float value, float startValue, float endValue)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            float span = endValue - startValue;
            if (Math.Abs(span) < 1e-5f) return 0f;
            float t = (value - startValue) / span;
            if (t < 0f) return 0f;
            if (t > 1f) return 1f;
            return t;
        }

        public static int ComputeLinearDepthLevel(float distanceMeters, float minDistMeters, float maxDistMeters, int minLevel, int maxLevel)
        {
            int lo = Math.Max(1, minLevel);
            int hi = Math.Max(lo, maxLevel);
            if (hi == lo) return lo;
            float t = ComputeNormalizedDepth(distanceMeters, minDistMeters, maxDistMeters);
            int lv = lo + (int)Math.Round(t * (hi - lo), MidpointRounding.AwayFromZero);
            return Math.Clamp(lv, lo, hi);
        }

        public static int ComputeLinearDepthLevel(float worldX, float worldZ, float spawnX, float spawnZ, float minDistMeters, float maxDistMeters, int minLevel, int maxLevel)
        {
            float dx = worldX - spawnX;
            float dz = worldZ - spawnZ;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            return ComputeLinearDepthLevel(dist, minDistMeters, maxDistMeters, minLevel, maxLevel);
        }

        public static int ComputeRadialDepthLevel(float radiusMeters, float outerRadiusMeters, float innerRadiusMeters, int minLevel, int maxLevel)
        {
            int lo = Math.Max(1, minLevel);
            int hi = Math.Max(lo, maxLevel);
            if (hi == lo) return lo;
            // Closer to center (smaller radius) => deeper => higher level.
            float t = ComputeNormalizedDepth(radiusMeters, outerRadiusMeters, innerRadiusMeters);
            int lv = lo + (int)Math.Round(t * (hi - lo), MidpointRounding.AwayFromZero);
            return Math.Clamp(lv, lo, hi);
        }

        public static int ComputeRadialDepthLevel(float worldX, float worldZ, float centerX, float centerZ, float outerRadiusMeters, float innerRadiusMeters, int minLevel, int maxLevel)
        {
            float dx = worldX - centerX;
            float dz = worldZ - centerZ;
            float radius = (float)Math.Sqrt(dx * dx + dz * dz);
            return ComputeRadialDepthLevel(radius, outerRadiusMeters, innerRadiusMeters, minLevel, maxLevel);
        }

        public static float ComputeKharDunCenarioAGridDistance(float gridX, float gridY)
        {
            float dx = gridX - CenarioASpawnGridX;
            float dy = gridY - CenarioASpawnGridY;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Nível progressivo no Cenário A (Lv. 1 perto da nave → Lv. 7 na Pedreira do General / boca da caverna):
        /// - dist &lt; 15.0 tiles: Lv. 1 (Jardim Hostil / Dunas Iniciais)
        /// - 15.0..23.0 tiles: Lv. 2 (Oásis oeste / Clareira de Esporos)
        /// - 23.0..31.5 tiles: Lv. 3 (Oásis / Pináculos de Cristal)
        /// - 31.5..40.0 tiles: Lv. 4 (Pináculos / Obelisco Cósmico)
        /// - 40.0..48.0 tiles: Lv. 5 (Obelisco / Bastião Quebrado)
        /// - 48.0..55.0 tiles: Lv. 6 (Entorno da Pedreira / Entrada Leste)
        /// - dist &gt;= 55.0 tiles ou General da Pedreira: Lv. 7
        /// </summary>
        public static int ComputeKharDunCenarioALevel(float gridX, float gridY, bool isMiniBoss = false)
        {
            float d = ComputeKharDunCenarioAGridDistance(gridX, gridY);
            int baseLv;
            if (d < 15.0f) baseLv = 1;
            else if (d < 23.0f) baseLv = 2;
            else if (d < 31.5f) baseLv = 3;
            else if (d < 40.0f) baseLv = 4;
            else if (d < 48.0f) baseLv = 5;
            else if (d < 55.0f) baseLv = 6;
            else baseLv = 7;

            if (isMiniBoss)
                return Math.Min(CenarioAMaxLevel, baseLv + 1);
            return Math.Clamp(baseLv, CenarioAMinLevel, CenarioAMaxLevel);
        }

        public static int ComputeKharDunCenarioALevelFromWorld(float worldX, float worldZ, bool isMiniBoss = false)
        {
            float gx = worldX / CenarioATileSizeMeters - 0.5f;
            float gy = (CenarioAHeight - 1) - (worldZ / CenarioATileSizeMeters - 0.5f);
            return ComputeKharDunCenarioALevel(gx, gy, isMiniBoss);
        }

        /// <summary>
        /// Nível progressivo na Caverna da 1ª Fase (Cenário C 5×: Lv. 8 na entrada → Lv. 13 antes do Boss, Generais Lv. 11..13, Boss Lv. 15).
        /// </summary>
        public static int ComputeKharDunCenarioCLevel(float gridX, float gridY, bool isGeneral = false, bool isBoss = false, bool isPackLeader = false)
        {
            if (isBoss) return CenarioCBossLevel; // 15

            if (isGeneral)
            {
                if (gridX >= 133f) return 11;
                if (gridX >= 70f) return 12;
                return CenarioCMaxNormalLevel; // 13
            }

            int lv;
            if (gridX >= 147f) lv = isPackLeader ? 9 : 8;
            else if (gridX >= 133f) lv = 9;
            else if (gridX >= 94f) lv = 10;
            else if (gridX >= 70f) lv = isPackLeader ? 12 : 11;
            else if (gridX >= 48f) lv = isPackLeader ? 13 : 12;
            else lv = 13;

            return Math.Clamp(lv, CenarioCMinLevel, CenarioCMaxNormalLevel);
        }

        public static int ComputeKharDunCenarioCLevelFromWorld(float worldX, float worldZ, bool isGeneral = false, bool isBoss = false)
        {
            float gx = (worldX - CenarioCWorldOriginX) / CenarioCTileSizeMeters - 0.5f;
            float gy = (CenarioCHeight - 1) - ((worldZ - CenarioCWorldOriginZ) / CenarioCTileSizeMeters - 0.5f);
            return ComputeKharDunCenarioCLevel(gx, gy, isGeneral, isBoss, isPackLeader: false);
        }

        public static int ComputePillarWarRingLevel(float distFromCenterMeters, float minRingRadius, float maxRingRadius, int minLevel, int maxLevel)
        {
            int lo = Math.Max(1, minLevel);
            int hi = Math.Max(lo, maxLevel);
            if (hi == lo) return lo;
            float t = ComputeNormalizedDepth(distFromCenterMeters, minRingRadius, maxRingRadius);
            int lv = lo + (int)Math.Round(t * (hi - lo));
            return Math.Clamp(lv, lo, hi);
        }

        public static int ComputeVaelMoraSurfaceDepthBonus(float worldX, float worldZ)
        {
            float dx = worldX - VaelMoraSpawnX;
            float dz = worldZ - VaelMoraSpawnZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 330f) return 0;
            if (d < 510f) return 1;
            if (d < 690f) return 2;
            return VaelMoraMaxDepthBonus;
        }

        public static int ComputeVaelMoraSerpentCavernDepthBonusFromLocalZ(float localZ)
        {
            if (localZ <= -49f) return 0;
            if (localZ <= -25f) return 1;
            if (localZ <= 9f) return 2;
            return VaelMoraMaxDepthBonus;
        }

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

        public static int ComputeVaelMoraAbyssDepthBonusFromLocalPos(float localX, float localY)
        {
            float col = localX / VaelMoraAbyssCellSize;
            float row = -localY / VaelMoraAbyssCellSize;
            return ComputeVaelMoraAbyssDepthBonusFromCell(col, row);
        }
    }
}
