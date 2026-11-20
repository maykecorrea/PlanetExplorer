using System;

namespace PlanetDiscover.Core.World
{
    public class Chunk3D
    {
        public readonly int Cx;
        public readonly int Cz;
        public readonly string Key;
        public readonly TerrainCell3D[] Cells;
        public bool Dirty;
        public bool Modified;

        public Chunk3D(int cx, int cz, TerrainCell3D[] cells)
        {
            Cx = cx;
            Cz = cz;
            Key = $"{cx},{cz}";
            Cells = cells ?? throw new ArgumentNullException(nameof(cells));
            Dirty = true;
            Modified = false;
        }

        public TerrainCell3D GetLocal(int lx, int lz)
        {
            return Cells[lz * WorldMath.ChunkSize + lx];
        }
    }
}
