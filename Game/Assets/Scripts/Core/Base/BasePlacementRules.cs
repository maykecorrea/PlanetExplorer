using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Base
{
    /// <summary>Área construível de uma base planetária (retângulo de tiles, inclusivo).</summary>
    public sealed class BaseBuildZone
    {
        public int MinX;
        public int MaxX;
        public int MinZ;
        public int MaxZ;

        public BaseBuildZone(int minX, int maxX, int minZ, int maxZ)
        {
            MinX = Math.Min(minX, maxX);
            MaxX = Math.Max(minX, maxX);
            MinZ = Math.Min(minZ, maxZ);
            MaxZ = Math.Max(minZ, maxZ);
        }

        public bool Contains(int x, int z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

        /// <summary>Planalto plano da colônia (33x33 tiles do gerador) menos 1 tile de margem para a borda/muralha.</summary>
        public static BaseBuildZone Default => new BaseBuildZone(-15, 15, -15, 15);
    }

    /// <summary>Um prédio já erguido na grade (origem = canto mínimo, tamanho já rotacionado).</summary>
    public struct PlacedBaseBuilding
    {
        public string BuildingId;
        public int OriginX;
        public int OriginZ;
        public int Width;
        public int Depth;
        public int RotationQuarterTurns;

        public float CenterX => OriginX + (Width - 1) * 0.5f;
        public float CenterZ => OriginZ + (Depth - 1) * 0.5f;
    }

    /// <summary>
    /// Grade de ocupação (footprint) da base: o que é chão construível, o que já está ocupado e quais prédios existem.
    /// Pura (sem Unity); montada a partir do <see cref="WorldGrid3D"/> ou à mão nos testes.
    /// </summary>
    public sealed class BaseFootprintGrid
    {
        private readonly HashSet<long> _blockedGround = new HashSet<long>();
        private readonly HashSet<long> _occupied = new HashSet<long>();
        private readonly List<PlacedBaseBuilding> _buildings = new List<PlacedBaseBuilding>();

        public BaseBuildZone Zone { get; }
        public IReadOnlyList<PlacedBaseBuilding> Buildings => _buildings;

        public BaseFootprintGrid(BaseBuildZone zone)
        {
            Zone = zone ?? BaseBuildZone.Default;
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        public void MarkGroundBlocked(int x, int z) => _blockedGround.Add(Key(x, z));
        public bool IsGroundBuildable(int x, int z) => Zone.Contains(x, z) && !_blockedGround.Contains(Key(x, z));
        public bool IsOccupied(int x, int z) => _occupied.Contains(Key(x, z));
        public void MarkOccupied(int x, int z) => _occupied.Add(Key(x, z));

        public void AddBuilding(PlacedBaseBuilding b)
        {
            _buildings.Add(b);
            for (int dz = 0; dz < b.Depth; dz++)
                for (int dx = 0; dx < b.Width; dx++)
                    MarkOccupied(b.OriginX + dx, b.OriginZ + dz);
        }

        public int CountOf(string buildingId)
        {
            int n = 0;
            for (int i = 0; i < _buildings.Count; i++)
                if (string.Equals(_buildings[i].BuildingId, buildingId, StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        public bool HasHeadquarters => CountOf(BaseBuildingCatalog.HeadquartersId) > 0;

        /// <summary>
        /// Lê a zona da base do mundo real: água/lava, fazenda, plantações e nós de recurso bloqueiam o chão;
        /// estruturas ocupam; prédios do catálogo viram <see cref="PlacedBaseBuilding"/>.
        /// </summary>
        public static BaseFootprintGrid FromWorldGrid(WorldGrid3D grid, BaseBuildZone zone)
        {
            var fp = new BaseFootprintGrid(zone);
            if (grid == null) return fp;
            for (int z = fp.Zone.MinZ; z <= fp.Zone.MaxZ; z++)
            {
                for (int x = fp.Zone.MinX; x <= fp.Zone.MaxX; x++)
                {
                    var cell = grid.PeekTile(x, z);
                    bool badGround = cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust
                                     || cell.IsFarmZone
                                     || (cell.Crop != null && cell.Crop.HasSeed)
                                     || cell.ResourceNode != ResourceNodeType.None;
                    if (badGround) fp.MarkGroundBlocked(x, z);

                    var st = cell.Structure;
                    if (st == null) continue;
                    if (st.Kind == StructureKind.Anchor && BaseBuildingCatalog.TryGet(st.BuildingId, out _))
                    {
                        fp.AddBuilding(new PlacedBaseBuilding
                        {
                            BuildingId = st.BuildingId,
                            OriginX = st.OriginX,
                            OriginZ = st.OriginZ,
                            Width = Math.Max(1, st.Width),
                            Depth = Math.Max(1, st.Height),
                            RotationQuarterTurns = st.RotationQuarterTurns
                        });
                    }
                    else
                    {
                        fp.MarkOccupied(x, z);
                    }
                }
            }
            return fp;
        }
    }

    public enum BasePlacementFailure
    {
        None = 0,
        UnknownBuilding,
        ColonyNotFounded,
        HeadquartersMissing,
        LimitReached,
        OutOfZone,
        NotRevealed,
        BlockedGround,
        Overlap,
        CannotAfford
    }

    /// <summary>Resultado da validação de uma posição: válido? motivo? e cor (verde/vermelho) de cada tile do fantasma.</summary>
    public sealed class BasePlacementEvaluation
    {
        public bool IsValid;
        public BasePlacementFailure Failure;
        public int OriginX;
        public int OriginZ;
        public int Width;
        public int Depth;
        public int RotationQuarterTurns;
        public readonly List<TileCoord> Tiles = new List<TileCoord>();
        public readonly List<bool> TileValid = new List<bool>();
        public string Message;
    }

    /// <summary>
    /// Regras puras do Modo Construção (estilo StarCraft): footprint com rotação, sem sobreposição,
    /// só em chão construível e revelado (raio do QG e dos prédios já erguidos), limite por prédio e custo.
    /// </summary>
    public static class BasePlacementRules
    {
        public static int NormalizeRotation(int quarterTurns) => ((quarterTurns % 4) + 4) % 4;

        public static void RotatedSize(BaseBuildingDefinition def, int quarterTurns, out int width, out int depth)
        {
            bool swap = NormalizeRotation(quarterTurns) % 2 == 1;
            width = swap ? def.Depth : def.Width;
            depth = swap ? def.Width : def.Depth;
        }

        /// <summary>Origem (canto mínimo) para que o tile do cursor fique no centro do footprint.</summary>
        public static TileCoord OriginFromCursor(int cursorX, int cursorZ, int width, int depth)
        {
            return new TileCoord(cursorX - (width - 1) / 2, cursorZ - (depth - 1) / 2);
        }

        /// <summary>Tile revelado = dentro do raio de visão do QG ou de algum prédio já erguido (névoa da base).</summary>
        public static bool IsRevealed(BaseFootprintGrid grid, int x, int z)
        {
            if (grid == null) return false;
            var list = grid.Buildings;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                int radius = BaseBuildingCatalog.TryGet(b.BuildingId, out var def) ? def.RevealRadiusTiles : 4;
                float dx = x - b.CenterX;
                float dz = z - b.CenterZ;
                float r = radius + Math.Max(b.Width, b.Depth) * 0.5f;
                if (dx * dx + dz * dz <= r * r) return true;
            }
            return false;
        }

        public static BasePlacementEvaluation Evaluate(
            BaseBuildingDefinition def,
            int originX,
            int originZ,
            int rotationQuarterTurns,
            BaseFootprintGrid grid,
            bool colonyFounded,
            bool canAfford)
        {
            var ev = new BasePlacementEvaluation
            {
                OriginX = originX,
                OriginZ = originZ,
                RotationQuarterTurns = NormalizeRotation(rotationQuarterTurns)
            };
            if (def == null || grid == null)
            {
                ev.Failure = BasePlacementFailure.UnknownBuilding;
                ev.Message = "Prédio desconhecido.";
                return ev;
            }

            RotatedSize(def, ev.RotationQuarterTurns, out ev.Width, out ev.Depth);

            bool headquarters = def.IsHeadquarters;
            BasePlacementFailure tileFailure = BasePlacementFailure.None;
            for (int dz = 0; dz < ev.Depth; dz++)
            {
                for (int dx = 0; dx < ev.Width; dx++)
                {
                    int x = originX + dx, z = originZ + dz;
                    BasePlacementFailure f = BasePlacementFailure.None;
                    if (!grid.Zone.Contains(x, z)) f = BasePlacementFailure.OutOfZone;
                    else if (!grid.IsGroundBuildable(x, z)) f = BasePlacementFailure.BlockedGround;
                    else if (grid.IsOccupied(x, z)) f = BasePlacementFailure.Overlap;
                    else if (!headquarters && !IsRevealed(grid, x, z)) f = BasePlacementFailure.NotRevealed;
                    ev.Tiles.Add(new TileCoord(x, z));
                    ev.TileValid.Add(f == BasePlacementFailure.None);
                    if (tileFailure == BasePlacementFailure.None) tileFailure = f;
                }
            }

            if (!headquarters && !colonyFounded) ev.Failure = BasePlacementFailure.ColonyNotFounded;
            else if (!headquarters && !grid.HasHeadquarters) ev.Failure = BasePlacementFailure.HeadquartersMissing;
            else if (grid.CountOf(def.Id) >= Math.Max(1, def.MaxCount)) ev.Failure = BasePlacementFailure.LimitReached;
            else if (tileFailure != BasePlacementFailure.None) ev.Failure = tileFailure;
            else if (!headquarters && !canAfford) ev.Failure = BasePlacementFailure.CannotAfford;
            else ev.Failure = BasePlacementFailure.None;

            ev.IsValid = ev.Failure == BasePlacementFailure.None;
            ev.Message = DescribeFailure(ev.Failure, def);
            return ev;
        }

        public static string DescribeFailure(BasePlacementFailure f, BaseBuildingDefinition def)
        {
            string name = def != null ? def.NamePt : "Prédio";
            switch (f)
            {
                case BasePlacementFailure.None: return $"{name}: posição livre. Clique para construir.";
                case BasePlacementFailure.ColonyNotFounded: return "Pouse a Nave-Mãe e funde a colônia antes de construir.";
                case BasePlacementFailure.HeadquartersMissing: return "A base precisa do Quartel General para construir.";
                case BasePlacementFailure.LimitReached: return $"{name} já foi construído nesta base.";
                case BasePlacementFailure.OutOfZone: return "Fora da área construível da base.";
                case BasePlacementFailure.NotRevealed: return "Terreno não revelado: construa perto do QG ou de outro prédio.";
                case BasePlacementFailure.BlockedGround: return "Chão impróprio (água, fazenda, plantação ou recurso).";
                case BasePlacementFailure.Overlap: return "Sobrepõe outra construção.";
                case BasePlacementFailure.CannotAfford: return $"Recursos insuficientes: {BaseBuildingCatalog.FormatCost(def.Cost)}.";
                default: return "Prédio desconhecido.";
            }
        }

        /// <summary>
        /// Acha a origem válida mais próxima para o QG em torno do tile de pouso (espiral quadrada até 8 tiles).
        /// </summary>
        public static bool TryFindHeadquartersOrigin(BaseFootprintGrid grid, int landingTileX, int landingTileZ, out TileCoord origin)
        {
            origin = new TileCoord(landingTileX, landingTileZ);
            if (!BaseBuildingCatalog.TryGet(BaseBuildingCatalog.HeadquartersId, out var hq) || grid == null) return false;
            var start = OriginFromCursor(landingTileX, landingTileZ, hq.Width, hq.Depth);
            for (int ring = 0; ring <= 8; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != ring) continue;
                        var ev = Evaluate(hq, start.X + dx, start.Z + dz, 0, grid, colonyFounded: true, canAfford: true);
                        if (ev.IsValid)
                        {
                            origin = new TileCoord(start.X + dx, start.Z + dz);
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
