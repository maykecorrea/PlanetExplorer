using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Classificação macro de habitats procedurais em superfícies planetárias de 1000m x 1000m (-250..+250 tiles).
    /// </summary>
    public enum PlanetarySurfaceHabitatKind
    {
        ColonyHeartland = 0,
        FrontierWilds = 1,
        CrystalVeinRidge = 2,
        AncientAnuRuins = 3,
        ApexPredatorBasin = 4,
        GeothermalOrTidalBasin = 5,
        HorizonOverlook = 6
    }

    /// <summary>
    /// Gerador procedural determinístico por planeta (seed + bioma) criando
    /// habitats de macro-escala (1000m x 1000m), relevo em degraus (para tática FFT),
    /// área segura da fazenda/colônia e veios de minério.
    /// </summary>
    public static class PlanetSurfaceGenerator
    {
        public const int OpenWorldHalfTiles = 250; // 800m x 800m a 1.60m/tile (alinhado a tnb_world.json)
        public const int ColonySafeHalfTiles = 16; // Miolo 33x33 preservado 100% intacto

        public static float Hash2D(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return h / 4294967296f;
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

        /// <summary>
        /// Classifica deterministicamente o habitat de superfície cobrindo -250..+250 tiles (1000m x 1000m).
        /// Preserva a colônia central (-16..+16) como <see cref="PlanetarySurfaceHabitatKind.ColonyHeartland"/>.
        /// </summary>
        public static PlanetarySurfaceHabitatKind ClassifySurfaceHabitat(int tx, int tz, int seed, PlanetBiome biome)
        {
            if (Math.Abs(tx) <= ColonySafeHalfTiles && Math.Abs(tz) <= ColonySafeHalfTiles)
                return PlanetarySurfaceHabitatKind.ColonyHeartland;

            float dist = (float)Math.Sqrt((float)(tx * tx + tz * tz));
            float rimWarp = (ValueNoise2D(tx * 0.018f, tz * 0.018f, seed + 701) - 0.5f) * 34f;
            if (dist + rimWarp >= 198f)
                return PlanetarySurfaceHabitatKind.HorizonOverlook;

            // Faixa de fronteira imediata ao redor da colônia (convida a explorar antes de escalar perigo)
            float frontierWarp = (ValueNoise2D(tx * 0.032f, tz * 0.032f, seed + 911) - 0.5f) * 18f;
            if (dist + frontierWarp < 54f)
                return PlanetarySurfaceHabitatKind.FrontierWilds;

            // Domínio orgânico com leve viés de bioma para zonas memoráveis
            float macroA = Fbm2D(tx * 0.011f, tz * 0.011f, seed + 1217);
            float macroB = Fbm2D(tx * 0.014f + 37.3f, tz * 0.014f - 19.1f, seed + 2203);
            float crystalBias = biome == PlanetBiome.Crystalline ? 0.14f : 0f;
            float basinBias = (biome == PlanetBiome.Volcanic || biome == PlanetBiome.Oceanic) ? 0.14f : 0f;

            if (macroA + crystalBias > 0.72f)
                return PlanetarySurfaceHabitatKind.CrystalVeinRidge;

            if (macroB < 0.28f + basinBias)
                return PlanetarySurfaceHabitatKind.GeothermalOrTidalBasin;

            if (macroA < 0.30f)
                return PlanetarySurfaceHabitatKind.AncientAnuRuins;

            if (macroB > 0.70f)
                return PlanetarySurfaceHabitatKind.ApexPredatorBasin;

            return PlanetarySurfaceHabitatKind.FrontierWilds;
        }

        /// <summary>
        /// Retorna o nome localizado do habitat de superfície (PT-BR / EN) sem emojis ou glifos proibidos.
        /// </summary>
        public static string GetSurfaceHabitatDisplayName(PlanetarySurfaceHabitatKind kind, PlanetBiome biome, bool english = false)
        {
            switch (kind)
            {
                case PlanetarySurfaceHabitatKind.ColonyHeartland:
                    return english ? "Colony Heartland" : "Coracao da Colonia";

                case PlanetarySurfaceHabitatKind.CrystalVeinRidge:
                    if (biome == PlanetBiome.Crystalline)
                        return english ? "Prismatic Crystal Ridge" : "Crista de Cristal Prismatico";
                    return english ? "Crystal Vein Ridge" : "Crista dos Veios Cristalinos";

                case PlanetarySurfaceHabitatKind.AncientAnuRuins:
                    return english ? "Ancient Anu Ruins" : "Ruinas Antigas Anu";

                case PlanetarySurfaceHabitatKind.ApexPredatorBasin:
                    if (biome == PlanetBiome.Arid)
                        return english ? "Dune Stalker Basin" : "Bacia dos Predadores das Dunas";
                    if (biome == PlanetBiome.Volcanic)
                        return english ? "Ash Hunter Caldera" : "Caldeira dos Cacadores de Cinzas";
                    return english ? "Apex Predator Basin" : "Bacia do Predador Apice";

                case PlanetarySurfaceHabitatKind.GeothermalOrTidalBasin:
                    if (biome == PlanetBiome.Volcanic)
                        return english ? "Geothermal Magma Basin" : "Bacia Geotermica de Magma";
                    if (biome == PlanetBiome.Oceanic)
                        return english ? "Tidal Lagoon Basin" : "Bacia da Mare Turquesa";
                    if (biome == PlanetBiome.Arid)
                        return english ? "Salt Mirage Depression" : "Depressao Salina de Miragem";
                    return english ? "Geothermal Basin" : "Bacia Geotermica";

                case PlanetarySurfaceHabitatKind.HorizonOverlook:
                    return english ? "Horizon Overlook" : "Mirante do Horizonte";

                case PlanetarySurfaceHabitatKind.FrontierWilds:
                default:
                    return english ? "Frontier Wilds" : "Terras da Fronteira";
            }
        }

        public static TerrainCell3D GenerateCell(int tx, int tz, int seed, PlanetBiome biome)
        {
            var cell = new TerrainCell3D();

            // Área central segura ampla (Fazenda + Base do Jogador 33x33 tiles): plana, espaçosa e fértil (100% preservada)
            if (Math.Abs(tx) <= ColonySafeHalfTiles && Math.Abs(tz) <= ColonySafeHalfTiles)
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

            PlanetarySurfaceHabitatKind habitat = ClassifySurfaceHabitat(tx, tz, seed, biome);
            float elevNoise = Fbm2D(tx * 0.08f, tz * 0.08f, seed);
            float detailNoise = Hash2D(tx, tz, seed + 503);

            switch (habitat)
            {
                case PlanetarySurfaceHabitatKind.CrystalVeinRidge:
                    ApplyCrystalVeinRidge(cell, elevNoise, detailNoise, tx, tz, biome);
                    break;
                case PlanetarySurfaceHabitatKind.AncientAnuRuins:
                    ApplyAncientAnuRuins(cell, elevNoise, detailNoise, tx, tz, biome);
                    break;
                case PlanetarySurfaceHabitatKind.ApexPredatorBasin:
                    ApplyApexPredatorBasin(cell, elevNoise, detailNoise, tx, tz, biome);
                    break;
                case PlanetarySurfaceHabitatKind.GeothermalOrTidalBasin:
                    ApplyGeothermalOrTidalBasin(cell, elevNoise, detailNoise, tx, tz, biome);
                    break;
                case PlanetarySurfaceHabitatKind.HorizonOverlook:
                    ApplyHorizonOverlook(cell, elevNoise, detailNoise, tx, tz, biome);
                    break;
                case PlanetarySurfaceHabitatKind.FrontierWilds:
                default:
                    ApplyFrontierWilds(cell, elevNoise, detailNoise, tx, tz, biome);
                    break;
            }

            return cell;
        }

        private static void ApplyFrontierWilds(TerrainCell3D cell, float elevNoise, float detailNoise, int tx, int tz, PlanetBiome biome)
        {
            if (elevNoise < 0.24f)
            {
                cell.Height = 0;
                cell.Ground = biome == PlanetBiome.Volcanic ? GroundType.LavaCrust : GroundType.Water;
                return;
            }
            if (elevNoise < 0.34f)
            {
                cell.Height = 1;
                cell.Ground = biome == PlanetBiome.Crystalline ? GroundType.CrystalFloor : GroundType.Sand;
            }
            else if (elevNoise < 0.68f)
            {
                cell.Height = 1;
                cell.Ground = BiomePrimaryGround(biome);
            }
            else if (elevNoise < 0.84f)
            {
                cell.Height = 2;
                cell.Ground = BiomeElevatedGround(biome);
            }
            else
            {
                cell.Height = 3;
                cell.Ground = GroundType.Stone;
            }

            if (cell.IsWalkable() && detailNoise > 0.925f)
            {
                cell.ResourceNode = biome == PlanetBiome.Crystalline
                    ? ResourceNodeType.CrystalCluster
                    : (cell.Height >= 2 ? ResourceNodeType.OreVein : ResourceNodeType.WildHerb);
                cell.ResourceUses = 2;
            }
            else if (cell.IsWalkable() && detailNoise < 0.045f)
            {
                PlaceObstacle(cell, tx, tz, biome == PlanetBiome.Volcanic || biome == PlanetBiome.Arid ? "rock_pillar" : "tree");
            }
        }

        private static void ApplyCrystalVeinRidge(TerrainCell3D cell, float elevNoise, float detailNoise, int tx, int tz, PlanetBiome biome)
        {
            if (elevNoise < 0.22f)
            {
                cell.Height = 2;
                cell.Ground = biome == PlanetBiome.Volcanic ? GroundType.Stone : GroundType.CrystalFloor;
            }
            else if (elevNoise < 0.58f)
            {
                cell.Height = 3;
                cell.Ground = GroundType.CrystalFloor;
            }
            else
            {
                cell.Height = 4;
                cell.Ground = biome == PlanetBiome.Arid ? GroundType.Stone : GroundType.CrystalFloor;
            }

            // Cristas ricas em veios cristalinos e minério raro
            if (detailNoise > 0.875f)
            {
                cell.ResourceNode = detailNoise > 0.93f ? ResourceNodeType.CrystalCluster : ResourceNodeType.OreVein;
                cell.ResourceUses = 3;
            }
            else if (detailNoise < 0.035f)
            {
                PlaceObstacle(cell, tx, tz, "rock_pillar");
            }
        }

        private static void ApplyAncientAnuRuins(TerrainCell3D cell, float elevNoise, float detailNoise, int tx, int tz, PlanetBiome biome)
        {
            // Platôs terraceados limpos de pedra/cristal evocando arquitetura antiga
            if (elevNoise < 0.30f)
            {
                cell.Height = 1;
                cell.Ground = GroundType.Stone;
            }
            else if (elevNoise < 0.78f)
            {
                cell.Height = 2;
                cell.Ground = biome == PlanetBiome.Crystalline ? GroundType.CrystalFloor : GroundType.Stone;
            }
            else
            {
                cell.Height = 3;
                cell.Ground = GroundType.CrystalFloor;
            }

            if (detailNoise > 0.955f)
            {
                cell.ResourceNode = ResourceNodeType.FallenMeteor;
                cell.ResourceUses = 3;
            }
            else if (detailNoise > 0.91f)
            {
                cell.ResourceNode = ResourceNodeType.CrystalCluster;
                cell.ResourceUses = 2;
            }
            else if (detailNoise < 0.055f && ((tx + tz) & 3) == 0)
            {
                PlaceObstacle(cell, tx, tz, "rock_pillar");
            }
        }

        private static void ApplyApexPredatorBasin(TerrainCell3D cell, float elevNoise, float detailNoise, int tx, int tz, PlanetBiome biome)
        {
            if (elevNoise < 0.18f)
            {
                cell.Height = 0;
                cell.Ground = biome == PlanetBiome.Volcanic ? GroundType.LavaCrust : GroundType.Water;
                return;
            }
            if (elevNoise < 0.56f)
            {
                cell.Height = 1;
                cell.Ground = biome == PlanetBiome.Temperate ? GroundType.Soil : BiomePrimaryGround(biome);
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

            // Cobertura tática generosa para emboscadas e combates FFT
            if (detailNoise > 0.915f)
            {
                cell.ResourceNode = elevNoise >= 0.56f ? ResourceNodeType.OreVein : ResourceNodeType.WildHerb;
                cell.ResourceUses = 3;
            }
            else if (detailNoise < 0.070f)
            {
                PlaceObstacle(cell, tx, tz, biome == PlanetBiome.Volcanic || biome == PlanetBiome.Arid ? "rock_pillar" : "tree");
            }
        }

        private static void ApplyGeothermalOrTidalBasin(TerrainCell3D cell, float elevNoise, float detailNoise, int tx, int tz, PlanetBiome biome)
        {
            if (elevNoise < 0.42f)
            {
                cell.Height = 0;
                cell.Ground = biome == PlanetBiome.Volcanic ? GroundType.LavaCrust : GroundType.Water;
                return;
            }
            if (elevNoise < 0.72f)
            {
                cell.Height = 1;
                cell.Ground = biome == PlanetBiome.Volcanic ? GroundType.Stone : GroundType.Sand;
            }
            else
            {
                cell.Height = 2;
                cell.Ground = BiomeElevatedGround(biome);
            }

            if (detailNoise > 0.905f)
            {
                cell.ResourceNode = biome == PlanetBiome.Volcanic
                    ? ResourceNodeType.OreVein
                    : (biome == PlanetBiome.Crystalline ? ResourceNodeType.CrystalCluster : ResourceNodeType.WildHerb);
                cell.ResourceUses = 2;
            }
            else if (detailNoise < 0.025f)
            {
                PlaceObstacle(cell, tx, tz, "rock_pillar");
            }
        }

        private static void ApplyHorizonOverlook(TerrainCell3D cell, float elevNoise, float detailNoise, int tx, int tz, PlanetBiome biome)
        {
            // Borda alta panorâmica com vales abertos para contemplar o horizonte sem fim (zero paredão fechado)
            if (elevNoise < 0.28f)
            {
                cell.Height = 1;
                cell.Ground = biome == PlanetBiome.Crystalline ? GroundType.CrystalFloor : GroundType.Sand;
            }
            else if (elevNoise < 0.62f)
            {
                cell.Height = 2;
                cell.Ground = BiomePrimaryGround(biome);
            }
            else if (elevNoise < 0.85f)
            {
                cell.Height = 3;
                cell.Ground = BiomeElevatedGround(biome);
            }
            else
            {
                cell.Height = 4;
                cell.Ground = GroundType.Stone;
            }

            if (detailNoise > 0.945f)
            {
                cell.ResourceNode = detailNoise > 0.975f ? ResourceNodeType.FallenMeteor : ResourceNodeType.OreVein;
                cell.ResourceUses = 3;
            }
            else if (detailNoise < 0.032f)
            {
                PlaceObstacle(cell, tx, tz, biome == PlanetBiome.Temperate || biome == PlanetBiome.Oceanic ? "tree" : "rock_pillar");
            }
        }

        private static void PlaceObstacle(TerrainCell3D cell, int tx, int tz, string obstacleId)
        {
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
