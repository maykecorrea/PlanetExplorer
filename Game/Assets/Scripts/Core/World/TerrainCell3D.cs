using System;

namespace PlanetDiscover.Core.World
{
    public enum PlanetBiome
    {
        Temperate = 0,
        Oceanic = 1,
        Volcanic = 2,
        Crystalline = 3,
        Arid = 4,
        Glacial = 5
    }

    public enum GroundType
    {
        Grass = 0,
        Soil = 1,
        IrrigatedSoil = 2,
        Sand = 3,
        Stone = 4,
        Water = 5,
        LavaCrust = 6,
        CrystalFloor = 7
    }

    public enum ResourceNodeType
    {
        None = 0,
        OreVein = 1,
        CrystalCluster = 2,
        WildHerb = 3,
        FallenMeteor = 4
    }

    public enum StructureKind
    {
        None = 0,
        Anchor = 1,
        Ref = 2
    }

    [Serializable]
    public class StructureOccupancy
    {
        public StructureKind Kind;
        public string BuildingId;
        public int OriginX;
        public int OriginZ;
        public int Width;
        public int Height;
        public bool Solid;
        public bool OverridesGroundWalkable;
        /// <summary>Rotação do prédio em quartos de volta (0..3), definida no Modo Construção da base.</summary>
        public int RotationQuarterTurns;
    }

    [Serializable]
    public class CropPlotState
    {
        public string CropId;
        public bool IsTilled;
        public bool IsWatered;
        public float FertilizerBonus; // 0.0 a 0.5
        public float GrowthProgress;  // 0.0 até 1.0 (maduro)
        public bool IsWithered;
        public int DaysWithoutWater;

        public bool HasSeed => !string.IsNullOrEmpty(CropId);
        public bool IsMature => HasSeed && !IsWithered && GrowthProgress >= 1f;
        public int VisualStage
        {
            get
            {
                if (!HasSeed) return 0;
                if (IsWithered) return -1;
                if (GrowthProgress >= 1f) return 3;
                if (GrowthProgress >= 0.6f) return 2;
                if (GrowthProgress >= 0.25f) return 1;
                return 0;
            }
        }
    }

    [Serializable]
    public class TerrainCell3D
    {
        public GroundType Ground = GroundType.Grass;
        public int Height = 1; // degraus inteiros de elevação (0 = água/fosso, 1+ = solo/colina)
        public CropPlotState Crop;
        public StructureOccupancy Structure;
        public ResourceNodeType ResourceNode = ResourceNodeType.None;
        public int ResourceUses;
        public bool IsFarmZone;

        public bool IsWalkable()
        {
            if (Structure != null)
            {
                if (Structure.Solid) return false;
                if (Structure.OverridesGroundWalkable) return true;
            }

            return Ground != GroundType.Water && Ground != GroundType.LavaCrust;
        }

        public TerrainCell3D Clone()
        {
            return new TerrainCell3D
            {
                Ground = Ground,
                Height = Height,
                Crop = Crop == null ? null : new CropPlotState
                {
                    CropId = Crop.CropId,
                    IsTilled = Crop.IsTilled,
                    IsWatered = Crop.IsWatered,
                    FertilizerBonus = Crop.FertilizerBonus,
                    GrowthProgress = Crop.GrowthProgress,
                    IsWithered = Crop.IsWithered,
                    DaysWithoutWater = Crop.DaysWithoutWater
                },
                Structure = Structure == null ? null : new StructureOccupancy
                {
                    Kind = Structure.Kind,
                    BuildingId = Structure.BuildingId,
                    OriginX = Structure.OriginX,
                    OriginZ = Structure.OriginZ,
                    Width = Structure.Width,
                    Height = Structure.Height,
                    Solid = Structure.Solid,
                    OverridesGroundWalkable = Structure.OverridesGroundWalkable,
                    RotationQuarterTurns = Structure.RotationQuarterTurns
                },
                ResourceNode = ResourceNode,
                ResourceUses = ResourceUses,
                IsFarmZone = IsFarmZone
            };
        }
    }
}
