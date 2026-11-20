using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    public enum Facing4
    {
        North = 0, // +Z
        East = 1,  // +X
        South = 2, // -Z
        West = 3   // -X
    }

    public enum RelativeArc
    {
        Front,
        Flank,
        Back
    }

    [Serializable]
    public struct TileCoord : IEquatable<TileCoord>
    {
        public int X;
        public int Z;

        public TileCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        public bool Equals(TileCoord other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is TileCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public static bool operator ==(TileCoord a, TileCoord b) => a.Equals(b);
        public static bool operator !=(TileCoord a, TileCoord b) => !a.Equals(b);

        public int ManhattanDistance(TileCoord other) => Math.Abs(X - other.X) + Math.Abs(Z - other.Z);
        public override string ToString() => $"({X}, {Z})";
    }

    [Serializable]
    public struct ChunkCoord : IEquatable<ChunkCoord>
    {
        public int Cx;
        public int Cz;

        public ChunkCoord(int cx, int cz)
        {
            Cx = cx;
            Cz = cz;
        }

        public bool Equals(ChunkCoord other) => Cx == other.Cx && Cz == other.Cz;
        public override bool Equals(object obj) => obj is ChunkCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Cx, Cz);
        public string Key => $"{Cx},{Cz}";
    }

    public static class WorldMath
    {
        public const int ChunkSize = 16;

        public static void TileToChunk(int tx, int tz, out int cx, out int cz, out int lx, out int lz)
        {
            cx = FloorDiv(tx, ChunkSize);
            cz = FloorDiv(tz, ChunkSize);
            lx = FloorMod(tx, ChunkSize);
            lz = FloorMod(tz, ChunkSize);
        }

        public static int FloorDiv(int value, int divisor)
        {
            int q = value / divisor;
            int r = value % divisor;
            if (r != 0 && ((value < 0) ^ (divisor < 0)))
                q--;
            return q;
        }

        public static int FloorMod(int value, int divisor)
        {
            int r = value % divisor;
            return r < 0 ? r + Math.Abs(divisor) : r;
        }

        public static List<TileCoord> GetFootprint(int originX, int originZ, int width, int height)
        {
            var result = new List<TileCoord>(width * height);
            for (int dz = 0; dz < height; dz++)
            {
                for (int dx = 0; dx < width; dx++)
                {
                    result.Add(new TileCoord(originX + dx, originZ + dz));
                }
            }
            return result;
        }

        public static Facing4 DirectionFromDelta(int dx, int dz, Facing4 fallback = Facing4.South)
        {
            if (dx == 0 && dz == 0) return fallback;
            if (Math.Abs(dx) >= Math.Abs(dz))
                return dx > 0 ? Facing4.East : Facing4.West;
            return dz > 0 ? Facing4.North : Facing4.South;
        }

        public static (int dx, int dz) FacingToVector(Facing4 facing)
        {
            switch (facing)
            {
                case Facing4.North: return (0, 1);
                case Facing4.East: return (1, 0);
                case Facing4.South: return (0, -1);
                default: return (-1, 0);
            }
        }

        /// <summary>
        /// Calcula o arco posicional estilo Final Fantasy Tactics (Frente / Flanco / Costas)
        /// com base na direção do alvo e na posição do atacante.
        /// </summary>
        public static RelativeArc ComputeAttackArc(TileCoord attackerPos, TileCoord targetPos, Facing4 targetFacing)
        {
            int toAttackerX = attackerPos.X - targetPos.X;
            int toAttackerZ = attackerPos.Z - targetPos.Z;
            if (toAttackerX == 0 && toAttackerZ == 0)
                return RelativeArc.Front;

            var (fx, fz) = FacingToVector(targetFacing);
            int dot = fx * toAttackerX + fz * toAttackerZ;

            if (dot > 0) return RelativeArc.Front;
            if (dot < 0) return RelativeArc.Back;
            return RelativeArc.Flank;
        }
    }
}
