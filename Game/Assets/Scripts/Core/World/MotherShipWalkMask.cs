using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Máscara de caminhada ASSADA a partir da geometria real das salas da Nave-Mãe (chão + paredes + móveis sólidos),
    /// gerada pelo editor (<c>MotherShipWalkMaskBaker</c>) em células de 0,1 m já erodidas pelo raio do herói (0,35 m).
    /// A planta retangular antiga (<see cref="MotherShipDeckNavBounds"/>) não conhecia as paredes inclinadas da Ponte,
    /// as janelas ovais, os consoles nem os móveis — por isso herói e pet atravessavam a parede lateral. A máscara só
    /// RESTRINGE (interseção com o retângulo + obstáculos antigos), nunca amplia a área jogável.
    /// </summary>
    public sealed class MotherShipWalkMask
    {
        public readonly float Cell;
        public readonly float OriginX;   // centro da célula (0,0), coordenada local ao deck
        public readonly float OriginZ;
        public readonly int Nx;
        public readonly int Nz;
        private readonly byte[] _bits;

        public MotherShipWalkMask(float originX, float originZ, float cell, int nx, int nz, byte[] bits)
        {
            OriginX = originX; OriginZ = originZ; Cell = cell; Nx = nx; Nz = nz; _bits = bits;
        }

        public bool GetCell(int ix, int iz)
        {
            if (ix < 0 || iz < 0 || ix >= Nx || iz >= Nz) return false;
            int idx = iz * Nx + ix;
            return (_bits[idx >> 3] & (1 << (idx & 7))) != 0;
        }

        /// <summary>
        /// Conservador: o ponto só é caminhável se as 4 células de amostra ao redor dele forem caminháveis
        /// (evita "cortar quina" de parede/móvel entre duas amostras).
        /// </summary>
        public bool IsWalkableLocal(float localX, float localZ)
        {
            float fx = (localX - OriginX) / Cell;
            float fz = (localZ - OriginZ) / Cell;
            int ix0 = (int)Math.Floor(fx), iz0 = (int)Math.Floor(fz);
            return GetCell(ix0, iz0) && GetCell(ix0 + 1, iz0) && GetCell(ix0, iz0 + 1) && GetCell(ix0 + 1, iz0 + 1);
        }

        public int CountWalkable()
        {
            int c = 0;
            for (int i = 0; i < Nx * Nz; i++) if ((_bits[i >> 3] & (1 << (i & 7))) != 0) c++;
            return c;
        }

        // ---- serialização "ox;oz;cell;nx;nz;base64" ----
        public static string Encode(MotherShipWalkMask m)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return string.Format(ci, "{0};{1};{2};{3};{4};{5}", m.OriginX, m.OriginZ, m.Cell, m.Nx, m.Nz, Convert.ToBase64String(m._bits));
        }

        public static MotherShipWalkMask Decode(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var p = s.Split(';');
            if (p.Length != 6) return null;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return new MotherShipWalkMask(
                float.Parse(p[0], ci), float.Parse(p[1], ci), float.Parse(p[2], ci),
                int.Parse(p[3], ci), int.Parse(p[4], ci), Convert.FromBase64String(p[5]));
        }

        public static byte[] AllocBits(int nx, int nz) => new byte[(nx * nz + 7) / 8];

        public static void SetBit(byte[] bits, int nx, int ix, int iz, bool v)
        {
            int idx = iz * nx + ix;
            if (v) bits[idx >> 3] |= (byte)(1 << (idx & 7));
            else bits[idx >> 3] &= (byte)~(1 << (idx & 7));
        }
    }

    /// <summary>Acesso às máscaras assadas por deck (dados em <c>MotherShipWalkMaskData</c>, gerado pelo editor).</summary>
    public static class MotherShipWalkMasks
    {
        private static readonly Dictionary<MotherShipDeckLevel, MotherShipWalkMask> Cache =
            new Dictionary<MotherShipDeckLevel, MotherShipWalkMask>();

        public static MotherShipWalkMask Get(MotherShipDeckLevel deck)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(deck, out var m)) return m;
                string raw;
                switch (deck)
                {
                    case MotherShipDeckLevel.Level1_Cockpit: raw = MotherShipWalkMaskData.Deck1; break;
                    case MotherShipDeckLevel.Level3_CrewQuarters: raw = MotherShipWalkMaskData.Deck3; break;
                    default: raw = MotherShipWalkMaskData.Deck2; break;
                }
                m = MotherShipWalkMask.Decode(raw);
                Cache[deck] = m;
                return m;
            }
        }

        /// <summary>Descarta o cache (o baker do editor usa após regerar os dados).</summary>
        public static void ClearCache()
        {
            lock (Cache) Cache.Clear();
        }
    }
}
