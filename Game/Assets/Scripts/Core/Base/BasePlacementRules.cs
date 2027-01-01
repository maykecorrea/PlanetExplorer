using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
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

        /// <summary>Planalto plano legado da colônia (31x31 tiles, [-15..15]) preservado para compatibilidade de testes/API.</summary>
        public static BaseBuildZone Default => new BaseBuildZone(-15, 15, -15, 15);

        /// <summary>Zona construtível expandida (49x49 tiles, [-24..24]) compatível com mundos abertos 1000x1000m.</summary>
        public static BaseBuildZone Expanded => new BaseBuildZone(-24, 24, -24, 24);

        /// <summary>
        /// Resolve a zona construtível ativa para uma colônia (padrão expandido [-24..24]).
        /// Atualmente todas as colônias compartilham a mesma zona (em paridade com Server/terra_nova_base.mjs);
        /// <paramref name="planetId"/> é mantido para compatibilidade de API e eventuais limites específicos por planeta.
        /// </summary>
        public static BaseBuildZone ForPlanet(string planetId, bool useExpanded = true) => useExpanded ? Expanded : Default;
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
        private readonly HashSet<long> _waterGround = new HashSet<long>();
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

        /// <summary>Marca um tile como água construível apenas por estruturas com <see cref="BaseBuildingDefinition.CanPlaceOnWater"/>.</summary>
        public void MarkWaterGround(int x, int z)
        {
            long k = Key(x, z);
            _blockedGround.Add(k);
            _waterGround.Add(k);
        }

        public bool IsWaterGround(int x, int z) => Zone.Contains(x, z) && _waterGround.Contains(Key(x, z));
        public bool IsGroundBuildable(int x, int z) => Zone.Contains(x, z) && !_blockedGround.Contains(Key(x, z));

        public bool IsAdjacentToBuildableLand(int x, int z)
        {
            return IsGroundBuildable(x - 1, z)
                || IsGroundBuildable(x + 1, z)
                || IsGroundBuildable(x, z - 1)
                || IsGroundBuildable(x, z + 1);
        }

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
        /// Lê a zona da base do mundo real: água/lava, fazenda, plantações e nós de recurso bloqueiam o chão
        /// (tiles de água livres ficam também marcados para pontes ancoradas); estruturas ocupam; prédios do catálogo viram <see cref="PlacedBaseBuilding"/>.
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
                    bool nonWaterBlocker = cell.Ground == GroundType.LavaCrust
                                           || cell.IsFarmZone
                                           || (cell.Crop != null && cell.Crop.HasSeed)
                                           || cell.ResourceNode != ResourceNodeType.None;
                    if (cell.Ground == GroundType.Water && !nonWaterBlocker)
                        fp.MarkWaterGround(x, z);
                    else if (nonWaterBlocker || cell.Ground == GroundType.Water)
                        fp.MarkGroundBlocked(x, z);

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
        CannotAfford,
        ProtectedHq,
        InstanceNotFound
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
            if (def == null)
            {
                width = 1;
                depth = 1;
                return;
            }
            int w = Math.Max(1, def.Width);
            int d = Math.Max(1, def.Depth);
            bool swap = NormalizeRotation(quarterTurns) % 2 == 1;
            width = swap ? d : w;
            depth = swap ? w : d;
        }

        /// <summary>Origem (canto mínimo) para que o tile do cursor fique no centro do footprint.</summary>
        public static TileCoord OriginFromCursor(int cursorX, int cursorZ, int width, int depth)
        {
            return new TileCoord(cursorX - (width - 1) / 2, cursorZ - (depth - 1) / 2);
        }

        public const int DefaultRevealRadiusTiles = 4;

        /// <summary>Raio total de visão em tiles (mesma fórmula do anel holográfico e da névoa da base).</summary>
        public static float ComputeTotalRevealRadiusTiles(int revealRadiusTiles, int width, int depth)
        {
            int baseRadius = revealRadiusTiles > 0 ? revealRadiusTiles : DefaultRevealRadiusTiles;
            return baseRadius + Math.Max(Math.Max(1, width), Math.Max(1, depth)) * 0.5f;
        }

        public static float ComputeTotalRevealRadiusTiles(BaseBuildingDefinition def, int rotationQuarterTurns = 0)
        {
            if (def == null) return ComputeTotalRevealRadiusTiles(DefaultRevealRadiusTiles, 1, 1);
            RotatedSize(def, rotationQuarterTurns, out int w, out int d);
            return ComputeTotalRevealRadiusTiles(def.RevealRadiusTiles, w, d);
        }

        /// <summary>Raio total de visão em metros (ex.: para desenhar o anel de <c>RevealRadiusTiles</c>).</summary>
        public static float ComputeTotalRevealRadiusMeters(int revealRadiusTiles, int width, int depth, float tileScaleMeters)
        {
            return ComputeTotalRevealRadiusTiles(revealRadiusTiles, width, depth) * tileScaleMeters;
        }

        public static float ComputeTotalRevealRadiusMeters(BaseBuildingDefinition def, int rotationQuarterTurns, float tileScaleMeters)
        {
            return ComputeTotalRevealRadiusTiles(def, rotationQuarterTurns) * tileScaleMeters;
        }

        private static bool CanTileHostBuilding(BaseFootprintGrid grid, BaseBuildingDefinition def, int x, int z)
        {
            if (grid.IsGroundBuildable(x, z)) return true;
            return def != null && def.CanPlaceOnWater && grid.IsWaterGround(x, z);
        }

        /// <summary>Limite máximo de passos de tile (BFS) intermediários em uma cadeia de pontes até terra firme.</summary>
        public const int MaxBridgeChainTiles = 8;

        private static readonly int[] BridgeNeighborDx = { -1, 1, 0, 0 };
        private static readonly int[] BridgeNeighborDz = { 0, 0, -1, 1 };

        private readonly struct BridgeBfsNode
        {
            public readonly int X;
            public readonly int Z;
            public readonly int Distance;

            public BridgeBfsNode(int x, int z, int distance)
            {
                X = x;
                Z = z;
                Distance = distance;
            }
        }

        private static long TileKey(int x, int z) => ((long)x << 32) ^ (uint)z;

        private static bool IsBridgeBuilding(string buildingId)
        {
            if (string.IsNullOrWhiteSpace(buildingId)) return false;
            if (string.Equals(buildingId, "anu_bridge", StringComparison.OrdinalIgnoreCase)) return true;
            return BaseBuildingCatalog.TryGet(buildingId, out var def) && def.CanPlaceOnWater;
        }

        private static bool HasLandAnchorForBridge(BaseFootprintGrid grid, int originX, int originZ, int width, int depth)
        {
            for (int dz = 0; dz < depth; dz++)
            {
                for (int dx = 0; dx < width; dx++)
                {
                    int x = originX + dx, z = originZ + dz;
                    if (grid.IsGroundBuildable(x, z) || grid.IsAdjacentToBuildableLand(x, z))
                        return true;
                }
            }

            // Encadeamento ponte-a-ponte: BFS sobre tiles de pontes ja erguidas ate alcancar terra firme.
            HashSet<long> bridgeTiles = null;
            var buildings = grid.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                if (!IsBridgeBuilding(b.BuildingId)) continue;
                int bw = Math.Max(1, b.Width);
                int bd = Math.Max(1, b.Depth);
                for (int dz = 0; dz < bd; dz++)
                {
                    for (int dx = 0; dx < bw; dx++)
                    {
                        int tx = b.OriginX + dx, tz = b.OriginZ + dz;
                        if (!grid.Zone.Contains(tx, tz)) continue;
                        if (bridgeTiles == null) bridgeTiles = new HashSet<long>();
                        bridgeTiles.Add(TileKey(tx, tz));
                    }
                }
            }

            if (bridgeTiles == null || bridgeTiles.Count == 0) return false;

            var visited = new HashSet<long>();
            for (int dz = 0; dz < depth; dz++)
                for (int dx = 0; dx < width; dx++)
                    visited.Add(TileKey(originX + dx, originZ + dz));

            var queue = new Queue<BridgeBfsNode>();
            for (int dz = 0; dz < depth; dz++)
            {
                for (int dx = 0; dx < width; dx++)
                {
                    int x = originX + dx, z = originZ + dz;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + BridgeNeighborDx[d], nz = z + BridgeNeighborDz[d];
                        if (!grid.Zone.Contains(nx, nz)) continue;
                        long nk = TileKey(nx, nz);
                        if (bridgeTiles.Contains(nk) && visited.Add(nk))
                            queue.Enqueue(new BridgeBfsNode(nx, nz, 1));
                    }
                }
            }

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (grid.IsGroundBuildable(cur.X, cur.Z) || grid.IsAdjacentToBuildableLand(cur.X, cur.Z))
                    return true;
                if (cur.Distance >= MaxBridgeChainTiles)
                    continue;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cur.X + BridgeNeighborDx[d], nz = cur.Z + BridgeNeighborDz[d];
                    if (!grid.Zone.Contains(nx, nz)) continue;
                    long nk = TileKey(nx, nz);
                    if (bridgeTiles.Contains(nk) && visited.Add(nk))
                        queue.Enqueue(new BridgeBfsNode(nx, nz, cur.Distance + 1));
                }
            }

            return false;
        }

        /// <summary>Tile revelado = dentro do raio de visão do QG ou de algum prédio já erguido (névoa da base).</summary>
        public static bool IsRevealed(BaseFootprintGrid grid, int x, int z)
        {
            if (grid == null) return false;
            var list = grid.Buildings;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                int radius = BaseBuildingCatalog.TryGet(b.BuildingId, out var def) ? def.RevealRadiusTiles : DefaultRevealRadiusTiles;
                float dx = x - b.CenterX;
                float dz = z - b.CenterZ;
                float r = ComputeTotalRevealRadiusTiles(radius, b.Width, b.Depth);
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
                ev.Message = DescribeFailure(ev.Failure, def);
                return ev;
            }

            RotatedSize(def, ev.RotationQuarterTurns, out ev.Width, out ev.Depth);

            bool headquarters = def.IsHeadquarters;
            bool touchesWater = false;
            for (int dz = 0; dz < ev.Depth && !touchesWater; dz++)
                for (int dx = 0; dx < ev.Width; dx++)
                    if (grid.IsWaterGround(originX + dx, originZ + dz)) { touchesWater = true; break; }
            bool bridgeWaterAnchored = !touchesWater || !def.CanPlaceOnWater || HasLandAnchorForBridge(grid, originX, originZ, ev.Width, ev.Depth);

            BasePlacementFailure tileFailure = BasePlacementFailure.None;
            for (int dz = 0; dz < ev.Depth; dz++)
            {
                for (int dx = 0; dx < ev.Width; dx++)
                {
                    int x = originX + dx, z = originZ + dz;
                    BasePlacementFailure f = BasePlacementFailure.None;
                    if (!grid.Zone.Contains(x, z)) f = BasePlacementFailure.OutOfZone;
                    else if (!CanTileHostBuilding(grid, def, x, z)) f = BasePlacementFailure.BlockedGround;
                    else if (def.CanPlaceOnWater && !bridgeWaterAnchored && grid.IsWaterGround(x, z)) f = BasePlacementFailure.BlockedGround;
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

        public static string GetFailureLocalizationKey(BasePlacementFailure f)
        {
            switch (f)
            {
                case BasePlacementFailure.None: return "base_build.err.none";
                case BasePlacementFailure.ColonyNotFounded: return "base_build.err.colony_not_founded";
                case BasePlacementFailure.HeadquartersMissing: return "base_build.err.hq_missing";
                case BasePlacementFailure.LimitReached: return "base_build.err.limit_reached";
                case BasePlacementFailure.OutOfZone: return "base_build.err.out_of_zone";
                case BasePlacementFailure.NotRevealed: return "base_build.err.not_revealed";
                case BasePlacementFailure.BlockedGround: return "base_build.err.blocked_ground";
                case BasePlacementFailure.Overlap: return "base_build.err.overlap";
                case BasePlacementFailure.CannotAfford: return "base_build.err.cannot_afford";
                case BasePlacementFailure.ProtectedHq: return "base_build.err.protected_hq";
                case BasePlacementFailure.InstanceNotFound: return "base_build.err.instance_not_found";
                default: return "base_build.err.unknown";
            }
        }

        public static string DescribeFailure(BasePlacementFailure f, BaseBuildingDefinition def)
        {
            return DescribeFailure(f, def, LocalizationCatalog.ActiveLanguage);
        }

        public static string DescribeFailure(BasePlacementFailure f, BaseBuildingDefinition def, bool preferPortuguese)
        {
            GameLanguage active = LocalizationCatalog.ActiveLanguage;
            bool activeIsPt = active == GameLanguage.BR || active == GameLanguage.PT;
            GameLanguage lang = preferPortuguese
                ? (activeIsPt ? active : GameLanguage.BR)
                : (!activeIsPt ? active : GameLanguage.EN);
            return DescribeFailure(f, def, lang);
        }

        public static string DescribeFailure(BasePlacementFailure f, BaseBuildingDefinition def, GameLanguage lang)
        {
            string name = ResolveBuildingName(def, lang);
            switch (f)
            {
                case BasePlacementFailure.None:
                    return ConquestLocalization.FormatLang(
                        lang,
                        "base_build.fail.none",
                        "{0}: posição livre. Clique para confirmar.",
                        "{0}: valid position. Click to confirm.",
                        name);
                case BasePlacementFailure.ColonyNotFounded:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.colony_not_founded",
                        "Pouse a Nave-Mãe e funde a colônia antes de construir.",
                        "Land the Mothership and found the colony before building.");
                case BasePlacementFailure.HeadquartersMissing:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.hq_missing",
                        "A base precisa do Quartel General para construir.",
                        "The base requires a Headquarters before building.");
                case BasePlacementFailure.LimitReached:
                    return def != null && def.MaxCount > 1
                        ? ConquestLocalization.FormatLang(
                            lang,
                            "base_build.fail.limit_multi",
                            "Limite atingido para {0} ({1}/{1}).",
                            "Limit reached for {0} ({1}/{1}).",
                            name,
                            def.MaxCount)
                        : ConquestLocalization.FormatLang(
                            lang,
                            "base_build.fail.limit_single",
                            "{0} já foi construído nesta base.",
                            "{0} is already built in this base.",
                            name);
                case BasePlacementFailure.OutOfZone:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.out_of_zone",
                        "Fora da área construível da base.",
                        "Outside the buildable colony zone.");
                case BasePlacementFailure.NotRevealed:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.not_revealed",
                        "Terreno não revelado: construa perto do QG ou de outro prédio.",
                        "Unrevealed ground: build near the HQ or another structure.");
                case BasePlacementFailure.BlockedGround:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.blocked_ground",
                        "Chão impróprio (água, fazenda, plantação ou recurso).",
                        "Blocked terrain (water, farm, crop, or resource node).");
                case BasePlacementFailure.Overlap:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.overlap",
                        "Sobrepõe outra construção.",
                        "Overlaps another structure.");
                case BasePlacementFailure.CannotAfford:
                    string costText = def != null ? BaseBuildingCatalog.FormatCost(def.Cost) : string.Empty;
                    return ConquestLocalization.FormatLang(
                        lang,
                        "base_build.fail.cannot_afford",
                        "Recursos insuficientes: {0}.",
                        "Insufficient resources: {0}.",
                        costText);
                case BasePlacementFailure.ProtectedHq:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.status.hq_protected",
                        "O Quartel General é o núcleo fixo da colônia e não pode ser movido ou demolido.",
                        "The Headquarters is the colony core and cannot be moved or demolished.");
                case BasePlacementFailure.InstanceNotFound:
                    return FormatInstanceNotFound(lang, name, hasOrigin: false, 0, 0);
                default:
                    return ConquestLocalization.Get(
                        lang,
                        "base_build.fail.unknown",
                        "Prédio desconhecido.",
                        "Unknown structure.");
            }
        }

        private static string ResolveBuildingName(BaseBuildingDefinition def, GameLanguage lang)
        {
            if (def == null)
            {
                return ConquestLocalization.Get(
                    lang,
                    "base_build.bldg.unknown.name",
                    "Estrutura Desconhecida",
                    "Unknown Structure");
            }
            return ConquestLocalization.Get(
                lang,
                BaseBuildingCatalog.GetNameLocalizationKey(def.Id),
                def.NamePt,
                def.NameEn);
        }

        private static string FormatInstanceNotFound(GameLanguage lang, string name, bool hasOrigin, int originX, int originZ)
        {
            if (hasOrigin)
            {
                switch (lang)
                {
                    case GameLanguage.EN: return $"{name} not found at ({originX}, {originZ}).";
                    case GameLanguage.BR: return $"{name} não encontrado em ({originX}, {originZ}).";
                    case GameLanguage.PT: return $"{name} não encontrado em ({originX}, {originZ}).";
                    case GameLanguage.CH: return $"在 ({originX}, {originZ}) 未找到 {name}。";
                    case GameLanguage.FR: return $"{name} introuvable en ({originX}, {originZ}).";
                    case GameLanguage.AL: return $"{name} wurde bei ({originX}, {originZ}) nicht gefunden.";
                    case GameLanguage.AR: return $"لم يتم العثور على {name} عند ({originX}, {originZ}).";
                    default: return $"{name} não encontrado em ({originX}, {originZ}).";
                }
            }

            switch (lang)
            {
                case GameLanguage.EN: return $"{name} has not been built in this base yet.";
                case GameLanguage.BR: return $"{name} ainda não foi construído nesta base.";
                case GameLanguage.PT: return $"{name} ainda não foi construído nesta base.";
                case GameLanguage.CH: return $"{name} 尚未在此基地建造。";
                case GameLanguage.FR: return $"{name} n'est pas encore construit dans cette base.";
                case GameLanguage.AL: return $"{name} wurde in dieser Basis noch nicht gebaut.";
                case GameLanguage.AR: return $"لم يتم بناء {name} في هذه القاعدة بعد.";
                default: return $"{name} ainda não foi construído nesta base.";
            }
        }

        private static string FormatFreeRelocationValid(GameLanguage lang, string name)
        {
            switch (lang)
            {
                case GameLanguage.EN: return $"{name}: valid spot. Click to relocate for free.";
                case GameLanguage.BR: return $"{name}: posição livre. Clique para realocar gratuitamente.";
                case GameLanguage.PT: return $"{name}: posição livre. Clique para realocar gratuitamente.";
                case GameLanguage.CH: return $"{name}：位置可用，点击免费重新布置。";
                case GameLanguage.FR: return $"{name} : position libre. Cliquez pour déplacer gratuitement.";
                case GameLanguage.AL: return $"{name}: Position frei. Klicken zum kostenlosen Umsetzen.";
                case GameLanguage.AR: return $"{name}: موقع صالح. انقر للنقل مجانا.";
                default: return $"{name}: posição livre. Clique para realocar gratuitamente.";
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

        public const float DemolishRefundRatio = 0.50f;

        /// <summary>Calcula o reembolso (50%) ao demolir um prédio da base (nunca reembolsa o QG gratuito).</summary>
        public static BaseBuildCost ComputeDemolishRefund(BaseBuildingDefinition def)
        {
            if (def == null || def.IsHeadquarters)
                return new BaseBuildCost(0, 0, 0, 0);

            return new BaseBuildCost(
                (int)Math.Floor(Math.Max(0, def.Cost.Sovereigns) * (double)DemolishRefundRatio),
                (int)Math.Floor(Math.Max(0, def.Cost.Metals) * (double)DemolishRefundRatio),
                (int)Math.Floor(Math.Max(0, def.Cost.Minerals) * (double)DemolishRefundRatio),
                (int)Math.Floor(Math.Max(0, def.Cost.Organic) * (double)DemolishRefundRatio));
        }

        /// <summary>Verifica se um prédio existente pode ser demolido (o Quartel General é protegido).</summary>
        public static bool CanDemolish(BaseFootprintGrid grid, string buildingId, out PlacedBaseBuilding found, out string reason)
        {
            return CanDemolishInternal(grid, buildingId, hasOrigin: false, 0, 0, out found, out reason);
        }

        /// <summary>Verifica se uma instância específica (BuildingId + origem X/Z) pode ser demolida (o Quartel General é protegido).</summary>
        public static bool CanDemolish(BaseFootprintGrid grid, string buildingId, int originX, int originZ, out PlacedBaseBuilding found, out string reason)
        {
            return CanDemolishInternal(grid, buildingId, hasOrigin: true, originX, originZ, out found, out reason);
        }

        private static bool CanDemolishInternal(BaseFootprintGrid grid, string buildingId, bool hasOrigin, int originX, int originZ, out PlacedBaseBuilding found, out string reason)
        {
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            found = default;
            reason = string.Empty;
            if (grid == null || !BaseBuildingCatalog.TryGet(buildingId, out var def))
            {
                reason = DescribeFailure(BasePlacementFailure.UnknownBuilding, null, lang);
                return false;
            }
            if (def.IsHeadquarters)
            {
                reason = DescribeFailure(BasePlacementFailure.ProtectedHq, def, lang);
                return false;
            }
            for (int i = 0; i < grid.Buildings.Count; i++)
            {
                var b = grid.Buildings[i];
                if (!string.Equals(b.BuildingId, def.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (hasOrigin && (b.OriginX != originX || b.OriginZ != originZ)) continue;
                found = b;
                return true;
            }
            string name = ResolveBuildingName(def, lang);
            reason = hasOrigin
                ? FormatInstanceNotFound(lang, name, hasOrigin: true, originX, originZ)
                : ConquestLocalization.FormatLang(
                    lang,
                    "base_build.status.not_built_demolish",
                    "{0} ainda não foi construído para demolir.",
                    "{0} is not built yet.",
                    name);
            return false;
        }

        /// <summary>
        /// Cria uma cópia da grade de ocupação removendo apenas a primeira instância do prédio especificado (usado ao avaliar realocação/rotação).
        /// </summary>
        public static BaseFootprintGrid CloneWithoutBuilding(BaseFootprintGrid source, string excludedBuildingId)
        {
            return CloneWithoutBuildingInternal(source, excludedBuildingId, hasOrigin: false, 0, 0);
        }

        /// <summary>
        /// Cria uma cópia da grade de ocupação removendo apenas a instância exata (BuildingId + origem X/Z).
        /// </summary>
        public static BaseFootprintGrid CloneWithoutBuilding(BaseFootprintGrid source, string excludedBuildingId, int originX, int originZ)
        {
            return CloneWithoutBuildingInternal(source, excludedBuildingId, hasOrigin: true, originX, originZ);
        }

        private static BaseFootprintGrid CloneWithoutBuildingInternal(BaseFootprintGrid source, string excludedBuildingId, bool hasOrigin, int originX, int originZ)
        {
            var copy = new BaseFootprintGrid(source?.Zone ?? BaseBuildZone.Default);
            if (source == null) return copy;

            var zone = copy.Zone;
            for (int z = zone.MinZ; z <= zone.MaxZ; z++)
            {
                for (int x = zone.MinX; x <= zone.MaxX; x++)
                {
                    if (source.IsWaterGround(x, z))
                        copy.MarkWaterGround(x, z);
                    else if (!source.IsGroundBuildable(x, z))
                        copy.MarkGroundBlocked(x, z);
                }
            }

            // Marca ocupações que NÃO pertencem à instância específica excluída (preserva irmãs com mesmo BuildingId)
            var excludedTiles = new HashSet<long>();
            bool removedOne = false;
            for (int i = 0; i < source.Buildings.Count; i++)
            {
                var b = source.Buildings[i];
                bool isMatch = !removedOne
                               && string.Equals(b.BuildingId, excludedBuildingId, StringComparison.OrdinalIgnoreCase)
                               && (!hasOrigin || (b.OriginX == originX && b.OriginZ == originZ));
                if (isMatch)
                {
                    removedOne = true;
                    for (int dz = 0; dz < b.Depth; dz++)
                        for (int dx = 0; dx < b.Width; dx++)
                            excludedTiles.Add(((long)(b.OriginX + dx) << 32) ^ (uint)(b.OriginZ + dz));
                }
                else
                {
                    copy.AddBuilding(b);
                }
            }

            // Preserva outros obstáculos/estruturas que não fazem parte do catálogo de base
            for (int z = zone.MinZ; z <= zone.MaxZ; z++)
            {
                for (int x = zone.MinX; x <= zone.MaxX; x++)
                {
                    long k = ((long)x << 32) ^ (uint)z;
                    if (source.IsOccupied(x, z) && !excludedTiles.Contains(k) && !copy.IsOccupied(x, z))
                        copy.MarkOccupied(x, z);
                }
            }

            return copy;
        }

        /// <summary>
        /// Avalia mover/girar um prédio já construído sem conflitar com sua própria pegada antiga (realocação gratuita).
        /// </summary>
        public static BasePlacementEvaluation EvaluateMove(
            BaseBuildingDefinition def,
            int newOriginX,
            int newOriginZ,
            int newRotationQuarterTurns,
            BaseFootprintGrid grid,
            bool colonyFounded)
        {
            return EvaluateMoveInternal(def, newOriginX, newOriginZ, newRotationQuarterTurns, grid, colonyFounded, hasSourceOrigin: false, 0, 0);
        }

        /// <summary>
        /// Avalia mover/girar uma instância específica (BuildingId + origem X/Z) sem ocultar instâncias irmãs.
        /// </summary>
        public static BasePlacementEvaluation EvaluateMove(
            BaseBuildingDefinition def,
            int newOriginX,
            int newOriginZ,
            int newRotationQuarterTurns,
            BaseFootprintGrid grid,
            bool colonyFounded,
            int sourceOriginX,
            int sourceOriginZ)
        {
            return EvaluateMoveInternal(def, newOriginX, newOriginZ, newRotationQuarterTurns, grid, colonyFounded, hasSourceOrigin: true, sourceOriginX, sourceOriginZ);
        }

        private static BasePlacementEvaluation EvaluateMoveInternal(
            BaseBuildingDefinition def,
            int newOriginX,
            int newOriginZ,
            int newRotationQuarterTurns,
            BaseFootprintGrid grid,
            bool colonyFounded,
            bool hasSourceOrigin,
            int sourceOriginX,
            int sourceOriginZ)
        {
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            if (def == null || grid == null)
            {
                return Evaluate(def, newOriginX, newOriginZ, newRotationQuarterTurns, grid, colonyFounded, canAfford: true);
            }
            if (def.IsHeadquarters)
            {
                return new BasePlacementEvaluation
                {
                    IsValid = false,
                    Failure = BasePlacementFailure.ProtectedHq,
                    OriginX = newOriginX,
                    OriginZ = newOriginZ,
                    RotationQuarterTurns = NormalizeRotation(newRotationQuarterTurns),
                    Message = DescribeFailure(BasePlacementFailure.ProtectedHq, def, lang)
                };
            }
            bool foundTarget = false;
            PlacedBaseBuilding target = default;
            for (int i = 0; i < grid.Buildings.Count; i++)
            {
                var b = grid.Buildings[i];
                if (!string.Equals(b.BuildingId, def.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (hasSourceOrigin && (b.OriginX != sourceOriginX || b.OriginZ != sourceOriginZ)) continue;
                target = b;
                foundTarget = true;
                break;
            }
            if (!foundTarget)
            {
                string name = ResolveBuildingName(def, lang);
                return new BasePlacementEvaluation
                {
                    IsValid = false,
                    Failure = BasePlacementFailure.InstanceNotFound,
                    OriginX = newOriginX,
                    OriginZ = newOriginZ,
                    RotationQuarterTurns = NormalizeRotation(newRotationQuarterTurns),
                    Message = FormatInstanceNotFound(lang, name, hasSourceOrigin, sourceOriginX, sourceOriginZ)
                };
            }

            var withoutSelf = CloneWithoutBuilding(grid, def.Id, target.OriginX, target.OriginZ);
            var ev = Evaluate(def, newOriginX, newOriginZ, newRotationQuarterTurns, withoutSelf, colonyFounded, canAfford: true);
            // Se falhou apenas por NotRevealed porque o próprio prédio estava revelando a borda ao girar/mover no local,
            // permite apenas tiles revelados sem o prédio, tiles da pegada antiga, ou rotação no mesmo Origin (impede leapfrog na névoa).
            if (!ev.IsValid && ev.Failure == BasePlacementFailure.NotRevealed)
            {
                bool touchesWater = false;
                for (int i = 0; i < ev.Tiles.Count; i++)
                    if (withoutSelf.IsWaterGround(ev.Tiles[i].X, ev.Tiles[i].Z)) { touchesWater = true; break; }
                bool waterOk = !touchesWater || !def.CanPlaceOnWater || HasLandAnchorForBridge(withoutSelf, ev.OriginX, ev.OriginZ, ev.Width, ev.Depth);
                bool inPlaceRotate = newOriginX == target.OriginX && newOriginZ == target.OriginZ;
                bool allAllowed = waterOk;
                for (int i = 0; allAllowed && i < ev.Tiles.Count; i++)
                {
                    var t = ev.Tiles[i];
                    bool insideOld = t.X >= target.OriginX && t.X < target.OriginX + Math.Max(1, target.Width)
                                     && t.Z >= target.OriginZ && t.Z < target.OriginZ + Math.Max(1, target.Depth);
                    bool revealedOk = IsRevealed(withoutSelf, t.X, t.Z)
                                      || insideOld
                                      || (inPlaceRotate && IsRevealed(grid, t.X, t.Z));
                    if (!withoutSelf.Zone.Contains(t.X, t.Z) || !CanTileHostBuilding(withoutSelf, def, t.X, t.Z)
                        || withoutSelf.IsOccupied(t.X, t.Z) || !revealedOk)
                    {
                        allAllowed = false;
                        break;
                    }
                }
                if (allAllowed)
                {
                    ev.Failure = BasePlacementFailure.None;
                    ev.IsValid = true;
                    for (int i = 0; i < ev.TileValid.Count; i++) ev.TileValid[i] = true;
                }
            }
            if (ev.IsValid)
                ev.Message = FormatFreeRelocationValid(lang, ResolveBuildingName(def, lang));
            return ev;
        }
    }
}
