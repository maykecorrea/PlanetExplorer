using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Grade 3D expansível por chunks para a superfície de um planeta.
    /// Suporta cultivos, construções multi-quadrado, elevação e nós de recursos.
    /// </summary>
    public class WorldGrid3D
    {
        public int Seed { get; private set; }
        public PlanetBiome Biome { get; private set; }

        private readonly Dictionary<string, Chunk3D> _chunks = new Dictionary<string, Chunk3D>();
        private readonly Dictionary<string, TerrainCell3D[]> _archivedModified = new Dictionary<string, TerrainCell3D[]>();

        public WorldGrid3D(int seed, PlanetBiome biome)
        {
            Seed = seed;
            Biome = biome;
        }

        public int LoadedChunkCount => _chunks.Count;
        public int ModifiedChunkCount
        {
            get
            {
                int count = _archivedModified.Count;
                foreach (var c in _chunks.Values)
                {
                    if (c.Modified) count++;
                }
                return count;
            }
        }

        public Chunk3D EnsureChunk(int cx, int cz)
        {
            string key = $"{cx},{cz}";
            if (_chunks.TryGetValue(key, out var existing))
                return existing;

            if (_archivedModified.TryGetValue(key, out var archived))
            {
                var cloned = new TerrainCell3D[archived.Length];
                for (int i = 0; i < archived.Length; i++)
                    cloned[i] = archived[i].Clone();

                var restored = new Chunk3D(cx, cz, cloned) { Modified = true, Dirty = true };
                _chunks[key] = restored;
                _archivedModified.Remove(key);
                return restored;
            }

            int size = WorldMath.ChunkSize;
            var cells = new TerrainCell3D[size * size];
            for (int lz = 0; lz < size; lz++)
            {
                for (int lx = 0; lx < size; lx++)
                {
                    int tx = cx * size + lx;
                    int tz = cz * size + lz;
                    cells[lz * size + lx] = PlanetSurfaceGenerator.GenerateCell(tx, tz, Seed, Biome);
                }
            }

            var chunk = new Chunk3D(cx, cz, cells);
            _chunks[key] = chunk;
            return chunk;
        }

        public TerrainCell3D GetTile(int tx, int tz)
        {
            WorldMath.TileToChunk(tx, tz, out int cx, out int cz, out int lx, out int lz);
            return EnsureChunk(cx, cz).GetLocal(lx, lz);
        }

        public TerrainCell3D PeekTile(int tx, int tz)
        {
            WorldMath.TileToChunk(tx, tz, out int cx, out int cz, out int lx, out int lz);
            string key = $"{cx},{cz}";
            if (_chunks.TryGetValue(key, out var loaded))
                return loaded.GetLocal(lx, lz);

            if (_archivedModified.TryGetValue(key, out var archived))
                return archived[lz * WorldMath.ChunkSize + lx];

            return PlanetSurfaceGenerator.GenerateCell(tx, tz, Seed, Biome);
        }

        public void MarkDirty(int tx, int tz, bool markModified = true)
        {
            WorldMath.TileToChunk(tx, tz, out int cx, out int cz, out _, out _);
            var chunk = EnsureChunk(cx, cz);
            chunk.Dirty = true;
            if (markModified) chunk.Modified = true;
        }

        public bool IsWalkable(int tx, int tz) => PeekTile(tx, tz).IsWalkable();

        public bool PlaceStructure(string buildingId, int originX, int originZ, int width, int height, bool solid, bool overridesGroundWalkable = false, int rotationQuarterTurns = 0)
        {
            var footprint = WorldMath.GetFootprint(originX, originZ, width, height);
            foreach (var p in footprint)
            {
                var cell = PeekTile(p.X, p.Z);
                if (cell.Structure != null) return false;
                if (!overridesGroundWalkable && !cell.IsWalkable()) return false;
                if (overridesGroundWalkable && cell.Ground != GroundType.Water && !cell.IsWalkable()) return false;
            }

            foreach (var p in footprint)
            {
                var cell = GetTile(p.X, p.Z);
                bool isOrigin = p.X == originX && p.Z == originZ;
                cell.Structure = new StructureOccupancy
                {
                    Kind = isOrigin ? StructureKind.Anchor : StructureKind.Ref,
                    BuildingId = buildingId,
                    OriginX = originX,
                    OriginZ = originZ,
                    Width = width,
                    Height = height,
                    Solid = solid,
                    OverridesGroundWalkable = overridesGroundWalkable,
                    RotationQuarterTurns = rotationQuarterTurns
                };
                MarkDirty(p.X, p.Z, true);
            }
            return true;
        }

        public bool RemoveStructure(int tx, int tz)
        {
            var cell = PeekTile(tx, tz);
            if (cell.Structure == null) return false;

            int ox = cell.Structure.OriginX;
            int oz = cell.Structure.OriginZ;
            var anchor = GetTile(ox, oz);
            int w = anchor.Structure?.Width ?? 1;
            int h = anchor.Structure?.Height ?? 1;

            foreach (var p in WorldMath.GetFootprint(ox, oz, w, h))
            {
                GetTile(p.X, p.Z).Structure = null;
                MarkDirty(p.X, p.Z, true);
            }
            return true;
        }

        public IEnumerable<Chunk3D> GetLoadedChunks() => _chunks.Values;

        public IEnumerable<(int tx, int tz, TerrainCell3D cell)> EnumerateLoadedFarmPlots()
        {
            int size = WorldMath.ChunkSize;
            foreach (var chunk in _chunks.Values)
            {
                for (int lz = 0; lz < size; lz++)
                {
                    for (int lx = 0; lx < size; lx++)
                    {
                        var cell = chunk.GetLocal(lx, lz);
                        if (cell.Crop != null)
                        {
                            yield return (chunk.Cx * size + lx, chunk.Cz * size + lz, cell);
                        }
                    }
                }
            }
        }

        public Dictionary<string, TerrainCell3D[]> ExportModifiedChunks()
        {
            var exported = new Dictionary<string, TerrainCell3D[]>();
            foreach (var kv in _archivedModified)
            {
                var copy = new TerrainCell3D[kv.Value.Length];
                for (int i = 0; i < copy.Length; i++) copy[i] = kv.Value[i].Clone();
                exported[kv.Key] = copy;
            }
            foreach (var kv in _chunks)
            {
                if (!kv.Value.Modified) continue;
                var copy = new TerrainCell3D[kv.Value.Cells.Length];
                for (int i = 0; i < copy.Length; i++) copy[i] = kv.Value.Cells[i].Clone();
                exported[kv.Key] = copy;
            }
            return exported;
        }

        public void ImportModifiedChunks(Dictionary<string, TerrainCell3D[]> modifiedMap)
        {
            _chunks.Clear();
            _archivedModified.Clear();
            if (modifiedMap == null) return;
            foreach (var kv in modifiedMap)
            {
                if (kv.Value == null || kv.Value.Length != WorldMath.ChunkSize * WorldMath.ChunkSize)
                    continue;
                var copy = new TerrainCell3D[kv.Value.Length];
                for (int i = 0; i < copy.Length; i++)
                {
                    var cell = kv.Value[i].Clone();
                    if (cell.Structure != null && cell.Structure.Kind == StructureKind.None && string.IsNullOrEmpty(cell.Structure.BuildingId))
                        cell.Structure = null;
                    if (cell.Crop != null && !cell.Crop.IsTilled && string.IsNullOrEmpty(cell.Crop.CropId))
                        cell.Crop = null;
                    copy[i] = cell;
                }
                _archivedModified[kv.Key] = copy;
            }
        }
    }
}
