using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Gerador procedural determinístico por planeta (seed + bioma) criando
    /// relevo em degraus (para tática FFT), área segura da fazenda e veios de minério.
    /// </summary>
    public static class PlanetSurfaceGenerator
    {
        public static float Hash2D(int x, int z, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + z * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (uint)h / 4294967296f;
            }
        }

        private static float Smoothstep(float t) => t * t * (3f - 2f * t);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float ValueNoise2D(float x, float z, int seed)
        {
            int x0 = (int)Math.Floor(x);
            int z0 = (int)Math.Floor(z);
            float fx = Smoothstep(x - x0);
            float fz = Smoothstep(z - z0);

            float n00 = Hash2D(x0, z0, seed);
            float n10 = Hash2D(x0 + 1, z0, seed);
            float n01 = Hash2D(x0, z0 + 1, seed);
            float n11 = Hash2D(x0 + 1, z0 + 1, seed);

            return Lerp(Lerp(n00, n10, fx), Lerp(n01, n11, fx), fz);
        }

        public static float Fbm2D(float x, float z, int seed)
        {
            return ValueNoise2D(x, z, seed) * 0.7f + ValueNoise2D(x * 2.1f, z * 2.1f, seed + 17) * 0.3f;
        }

        public static TerrainCell3D GenerateCell(int tx, int tz, int seed, PlanetBiome biome)
        {
            var cell = new TerrainCell3D();

            // Área central segura ampla (Fazenda + Base do Jogador 33x33 tiles): plana, espaçosa e fértil
            if (Math.Abs(tx) <= 16 && Math.Abs(tz) <= 16)
            {
                cell.Height = 1;
                cell.IsFarmZone = tx >= -6 && tx <= 4 && tz >= -5 && tz <= 5;
                cell.Ground = biome == PlanetBiome.Arid ? GroundType.Sand :
                              biome == PlanetBiome.Crystalline ? GroundType.CrystalFloor : GroundType.Grass;

                // Estradas largas conectando os quadrantes da base e fazenda
                bool verticalRoad = (tx == 6 || tx == 7) && Math.Abs(tz) <= 13;
                bool horizontalRoad = (tz == 0 || tz == 1) && tx >= -13 && tx <= 12 && !cell.IsFarmZone;
                if (verticalRoad || horizontalRoad)
                    cell.Ground = GroundType.Soil;

                return cell;
            }

            float elevNoise = Fbm2D(tx * 0.08f, tz * 0.08f, seed);
            float detailNoise = Hash2D(tx, tz, seed + 503);

            // Elevação em degraus inteiros (0 a 4) para combate tático com altura
            if (elevNoise < 0.28f)
            {
                cell.Height = 0;
                cell.Ground = biome == PlanetBiome.Volcanic ? GroundType.LavaCrust : GroundType.Water;
                return cell;
            }

            if (elevNoise < 0.35f)
            {
                cell.Height = 1;
                cell.Ground = biome == PlanetBiome.Crystalline ? GroundType.CrystalFloor : GroundType.Sand;
            }
            else if (elevNoise < 0.65f)
            {
                cell.Height = 1;
                cell.Ground = BiomePrimaryGround(biome);
            }
            else if (elevNoise < 0.80f)
            {
                cell.Height = 2;
                cell.Ground = BiomeElevatedGround(biome);
            }
            else
            {
                cell.Height = 3;
                cell.Ground = GroundType.Stone;
            }

            // Recursos naturais e obstáculos procedurais fora da fazenda
            if (cell.IsWalkable() && detailNoise > 0.93f)
            {
                cell.ResourceNode = biome == PlanetBiome.Crystalline
                    ? ResourceNodeType.CrystalCluster
                    : (cell.Height >= 2 ? ResourceNodeType.OreVein : ResourceNodeType.WildHerb);
                cell.ResourceUses = 2;
            }
            else if (cell.IsWalkable() && detailNoise < 0.045f && (Math.Abs(tx) > 16 || Math.Abs(tz) > 16))
            {
                // Árvore ou rocha tática para cobertura e obstáculo no mapa
                string obstacleId = biome == PlanetBiome.Volcanic || biome == PlanetBiome.Arid ? "rock_pillar" : "tree";
                cell.Structure = new StructureOccupancy
                {
                    Kind = StructureKind.Anchor,
                    BuildingId = obstacleId,
                    OriginX = tx,
                    OriginZ = tz,
                    Width = 1,
                    Height = 1,
                    Solid = true
                };
            }

            return cell;
        }

        private static GroundType BiomePrimaryGround(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic: return GroundType.Sand;
                case PlanetBiome.Volcanic: return GroundType.Stone;
                case PlanetBiome.Crystalline: return GroundType.CrystalFloor;
                case PlanetBiome.Arid: return GroundType.Sand;
                default: return GroundType.Grass;
            }
        }

        private static GroundType BiomeElevatedGround(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Crystalline: return GroundType.CrystalFloor;
                case PlanetBiome.Temperate: return GroundType.Grass;
                default: return GroundType.Stone;
            }
        }
    }
}
