using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    [Serializable]
    public struct VmVec2
    {
        public float X, Z;
        public VmVec2(float x, float z) { X = x; Z = z; }
        public static VmVec2 operator +(VmVec2 a, VmVec2 b) => new VmVec2(a.X + b.X, a.Z + b.Z);
        public static VmVec2 operator -(VmVec2 a, VmVec2 b) => new VmVec2(a.X - b.X, a.Z - b.Z);
        public static VmVec2 operator *(VmVec2 a, float s) => new VmVec2(a.X * s, a.Z * s);
        public float Length => (float)Math.Sqrt(X * X + Z * Z);
        public static float Distance(VmVec2 a, VmVec2 b) => (a - b).Length;
        public override string ToString() => $"({X:0.#}, {Z:0.#})";
    }

    public sealed class VaelMoraZoneDef
    {
        public VaelMoraZone Zone;
        public string NamePt;
        public string NameEn;
        public string RolePt;
        public VmVec2 Center;
        public float Radius;
    }

    /// <summary>Segmento com meia-largura (cápsula 2D) — usado para braços do rio, pontes e rotas.</summary>
    public sealed class VmCapsule
    {
        public string Id;
        public VmVec2 A, B;
        public float HalfWidth;
        public VmCapsule(string id, VmVec2 a, VmVec2 b, float hw) { Id = id; A = a; B = b; HalfWidth = hw; }

        public float DistanceTo(VmVec2 p)
        {
            var ab = B - A; var ap = p - A;
            float len2 = ab.X * ab.X + ab.Z * ab.Z;
            float t = len2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, (ap.X * ab.X + ap.Z * ab.Z) / len2));
            var c = A + ab * t;
            return VmVec2.Distance(p, c);
        }

        public bool Contains(VmVec2 p) => DistanceTo(p) <= HalfWidth;
        public float Length => VmVec2.Distance(A, B);
    }

    public enum VmRouteKind { Ponte = 0, PonteDeRaizes = 1, PassagemPartida = 2, AtalhoLesteDoTemplo = 3, RotaDeFlanco = 4, TrilhaElevadaDeRaizes = 5 }

    public sealed class VmRoute
    {
        public string Id;
        public VmRouteKind Kind;
        public VmCapsule Shape;
        /// <summary>Rota oculta: só aparece no mapa depois do Scanner Outpost.</summary>
        public bool HiddenUntilScanner;
        public string LabelPt;
    }

    /// <summary>
    /// Layout canônico de Vael-Mora (500×500 m; X = leste, Z = norte; origem no canto sudoeste).
    /// Interpretação do blueprint (docs/VAEL_MORA_DESIGN.md + imagem do Mayke):
    /// rio de ácido em cruz DIAGONAL (X) com um lago no centro; o Portão de Luz fica numa ilha no meio,
    /// ligada por 4 pontes (N/S/L/O) às 4 cunhas de terra — Templo (N), Margem (S), Bosque (O), Ruínas (L).
    /// O braço SE desemboca na lagoa do Abismo Submerso; o braço NE nasce aos pés da Serpente (canto NE).
    /// </summary>
    public static class VaelMoraLayout
    {
        public const float Size = VaelMoraIds.MapSizeMeters;
        public static readonly VmVec2 Center = new VmVec2(250f, 250f);

        public const float CentralPoolRadius = 42f;
        public const float GateIslandRadius = 15f;
        public const float RiverArmHalfWidth = 16f;
        public const float BridgeHalfWidth = 3.4f;
        public const float AbyssLagoonRadius = 50f;
        public static readonly VmVec2 AbyssLagoonCenter = new VmVec2(405f, 100f);
        /// <summary>Ponto de mergulho na borda da lagoa → entrada do labirinto 2D.</summary>
        public static readonly VmVec2 AbyssDivePoint = new VmVec2(372f, 132f);

        /// <summary>Serpente: corpo em pé no canto NE, gigante (escala Shadow of the Colossus).</summary>
        public static readonly VmVec2 SerpentBodyBase = new VmVec2(468f, 468f);
        public const float SerpentBodyHeight = 150f;
        /// <summary>Altar de julgamento em 3 níveis (onde as cabeças descem).</summary>
        public static readonly VmVec2 SerpentAltar = new VmVec2(420f, 380f);
        /// <summary>Raio livre do rio de ácido em volta do altar da Serpente (Santuário Gigante da Serpente 100% seco).</summary>
        public const float SerpentArenaSafeRadius = 38f;

        /// <summary>Dimensões canônicas da Grande Caverna Subterrânea da Serpente (salão colossal 112×112 m + abside do trono 100% planos e secos).</summary>
        public const float SerpentSanctuaryHalfWidth = 60f;
        public const float SerpentSanctuaryMinZ = -82f;
        public const float SerpentSanctuaryMaxZ = 112f;

        /// <summary>Converte coordenadas locais (lx, lz) da Grande Caverna (origem no Altar, +Z rumo ao Trono) para coordenadas do mundo.</summary>
        public static VmVec2 SerpentLocalToWorld(float lx, float lz)
        {
            var toCliff = SerpentBodyBase - SerpentAltar;
            float len = Math.Max(1e-4f, toCliff.Length);
            float szx = toCliff.X / len, szz = toCliff.Z / len;
            float sxx = szz, sxz = -szx;
            return new VmVec2(SerpentAltar.X + sxx * lx + szx * lz, SerpentAltar.Z + sxz * lx + szz * lz);
        }

        /// <summary>Converte coordenadas do mundo (X, Z) para o espaço local (lx, lz) da Grande Caverna da Serpente.</summary>
        public static VmVec2 WorldToSerpentLocal(VmVec2 p)
        {
            var toCliff = SerpentBodyBase - SerpentAltar;
            float len = Math.Max(1e-4f, toCliff.Length);
            float szx = toCliff.X / len, szz = toCliff.Z / len;
            float sxx = szz, sxz = -szx;
            float rx = p.X - SerpentAltar.X, rz = p.Z - SerpentAltar.Z;
            return new VmVec2(rx * sxx + rz * sxz, rx * szx + rz * szz);
        }

        /// <summary>Retângulo canônico da Grande Caverna Subterrânea da Serpente (pátio colossal + galeria de entrada + trono, 100% plano e seco).</summary>
        public static bool IsInsideSerpentSanctuary(VmVec2 p, float extraMargin = 0f)
        {
            var loc = WorldToSerpentLocal(p);
            return Math.Abs(loc.X) <= SerpentSanctuaryHalfWidth + extraMargin
                && loc.Z >= SerpentSanctuaryMinZ - extraMargin
                && loc.Z <= SerpentSanctuaryMaxZ + extraMargin;
        }

        public static readonly VmVec2 LandingShip = new VmVec2(250f, 34f);
        public static readonly VmVec2 ScannerOutpost = new VmVec2(272f, 70f);
        public static readonly VmVec2 RestPoint = new VmVec2(226f, 64f);
        public static readonly VmVec2 PlayerSpawn = new VmVec2(250f, 58f);
        /// <summary>Ponto de encontro de Aurelia Solis: mirante entre as colunas antes da Ponte Sul, de frente para o Portão de Luz.</summary>
        public static readonly VmVec2 AureliaEncounterSpot = new VmVec2(250f, 186f);

        public static readonly VmVec2 TempleHallCenter = new VmVec2(250f, 432f);
        public const float TempleHallRadius = 34f;
        public static readonly VmVec2 TemplePortico = new VmVec2(250f, 396f);
        public static readonly VmVec2 StatueBridgeSpot = new VmVec2(206f, 452f);

        public static readonly VmVec2 GiantTreeArena = new VmVec2(55f, 262f);
        public static readonly VmVec2[] GiantTreeAcidPockets =
        {
            new VmVec2(38f, 300f), new VmVec2(22f, 236f), new VmVec2(84f, 222f)
        };
        /// <summary>Abismo/ravina entre o Bosque e a Clareira (queda = morte); só a ponte de raízes cruza.</summary>
        public static readonly VmCapsule ClearingChasm = new VmCapsule("chasm_clareira", new VmVec2(100f, -10f), new VmVec2(100f, 510f), 8f);

        public static readonly VmVec2 RuinsHouseCheckpoint = new VmVec2(307f, 250f);
        public static readonly VmVec2 RuinsPrismPedestal = new VmVec2(352f, 236f);
        public static readonly VmVec2 RuinsEliteSpot = new VmVec2(372f, 270f);
        public static readonly VmVec2 GlassForestSwallowedDrone = new VmVec2(160f, 268f);

        public static readonly VaelMoraZoneDef[] Zones =
        {
            Z(VaelMoraZone.MargemDosDestrocos, "Margem dos Destroços", "Wreckage Shore", "Base segura, ponto de chegada e telemetria", 250f, 62f, 52f),
            Z(VaelMoraZone.BosqueDeVidro, "Bosque de Vidro", "Glass Grove", "Exploração vertical, furtividade e flanqueamento", 158f, 252f, 50f),
            Z(VaelMoraZone.RuinasAfundadas, "Ruínas Afundadas", "Sunken Ruins", "Lore ambiental, puzzle menor opcional e saque raro", 352f, 252f, 50f),
            Z(VaelMoraZone.TemploDoPendulo, "Templo do Pêndulo", "Temple of the Pendulum", "Grande enigma temporal (Sala dos Dois Tempos)", 250f, 432f, 50f),
            Z(VaelMoraZone.ClareiraAncestral, "Clareira Ancestral", "Ancestral Clearing", "Território do Boss 1: Gigante Árvore (Chave 1)", 55f, 262f, 46f),
            Z(VaelMoraZone.CovilDaSerpente, "Covil da Serpente", "Serpent's Lair", "Território do Boss 2: Serpente de 3 Cabeças (Chave 2 + Imunidade)", 428f, 398f, 64f),
            Z(VaelMoraZone.AbismoSubmerso, "Abismo Submerso", "Submerged Abyss", "Território do Boss 3: Slime Cósmico (Chave 3)", 405f, 100f, 56f),
            Z(VaelMoraZone.PortaoDeLuz, "Portão de Luz", "Gate of Light", "Hub visual e saída para a fase final do mapa", 250f, 250f, 15f),
        };

        public static readonly VmCapsule[] RiverArms =
        {
            new VmCapsule("rio_ne", Center, new VmVec2(368f, 368f), RiverArmHalfWidth),
            new VmCapsule("rio_nw", Center, new VmVec2(140f, 360f), RiverArmHalfWidth),
            new VmCapsule("rio_sw", Center, new VmVec2(140f, 140f), RiverArmHalfWidth),
            new VmCapsule("rio_se", Center, AbyssLagoonCenter, RiverArmHalfWidth),
        };

        public static readonly VmRoute[] Routes =
        {
            R("ponte_norte", VmRouteKind.Ponte, new VmVec2(250f, 262f), new VmVec2(250f, 296f), BridgeHalfWidth, false, "Ponte Norte"),
            R("ponte_sul", VmRouteKind.Ponte, new VmVec2(250f, 238f), new VmVec2(250f, 204f), BridgeHalfWidth, false, "Ponte Sul"),
            R("ponte_leste", VmRouteKind.Ponte, new VmVec2(262f, 250f), new VmVec2(296f, 250f), BridgeHalfWidth, false, "Ponte Leste"),
            R("ponte_oeste", VmRouteKind.Ponte, new VmVec2(238f, 250f), new VmVec2(204f, 250f), BridgeHalfWidth, false, "Ponte Oeste"),
            R("ponte_raizes_clareira", VmRouteKind.PonteDeRaizes, new VmVec2(118f, 256f), new VmVec2(82f, 260f), 4.2f, false, "Ponte Colossal de Raízes"),
            R("passagem_ruinas_covil", VmRouteKind.PassagemPartida, new VmVec2(372f, 292f), new VmVec2(412f, 360f), 4.5f, false, "Passagem Partida (Ruínas → Covil)"),
            R("atalho_leste_templo", VmRouteKind.AtalhoLesteDoTemplo, new VmVec2(372f, 422f), new VmVec2(432f, 394f), 3.6f, false, "Ponte de Pedra Antiga (Atalho Leste do Templo)"),
            R("flanco_raizes_bosque", VmRouteKind.TrilhaElevadaDeRaizes, new VmVec2(140f, 214f), new VmVec2(176f, 294f), 2.2f, true, "Trilha Elevada de Raízes"),
            R("flanco_ponta_sudoeste", VmRouteKind.RotaDeFlanco, new VmVec2(170f, 52f), new VmVec2(118f, 112f), 3.0f, true, "Rota de Flanco (ponta SO do rio)"),
            R("flanco_ponta_noroeste", VmRouteKind.RotaDeFlanco, new VmVec2(112f, 320f), new VmVec2(120f, 420f), 3.0f, true, "Rota de Flanco (ponta NO do rio)"),
        };

        private static VaelMoraZoneDef Z(VaelMoraZone z, string pt, string en, string role, float x, float zz, float r) =>
            new VaelMoraZoneDef { Zone = z, NamePt = pt, NameEn = en, RolePt = role, Center = new VmVec2(x, zz), Radius = r };

        private static VmRoute R(string id, VmRouteKind k, VmVec2 a, VmVec2 b, float hw, bool hidden, string label) =>
            new VmRoute { Id = id, Kind = k, Shape = new VmCapsule(id, a, b, hw), HiddenUntilScanner = hidden, LabelPt = label };

        public static VaelMoraZoneDef GetZone(VaelMoraZone z)
        {
            foreach (var d in Zones) if (d.Zone == z) return d;
            return null;
        }

        public static VmRoute GetRoute(string id)
        {
            foreach (var r in Routes) if (r.Id == id) return r;
            return null;
        }

        public static bool IsInsideMap(VmVec2 p) => p.X >= 0f && p.Z >= 0f && p.X <= Size && p.Z <= Size;

        /// <summary>Água ácida (lago central, 4 braços e lagoa do Abismo), sem contar ilha, Santuário da Serpente e pontes.</summary>
        public static bool IsAcidWater(VmVec2 p) => IsAcidWater(p, eastShortcutOpen: true);

        public static bool IsAcidWater(VmVec2 p, bool eastShortcutOpen)
        {
            if (VmVec2.Distance(p, Center) <= GateIslandRadius) return false;
            if (VmVec2.Distance(p, SerpentAltar) <= SerpentArenaSafeRadius || IsInsideSerpentSanctuary(p)) return false;
            if (IsOnBridge(p, eastShortcutOpen)) return false;
            if (VmVec2.Distance(p, Center) <= CentralPoolRadius) return true;
            if (VmVec2.Distance(p, AbyssLagoonCenter) <= AbyssLagoonRadius) return true;
            foreach (var arm in RiverArms) if (arm.Contains(p)) return true;
            return false;
        }

        public static bool IsOnBridge(VmVec2 p, bool eastShortcutOpen)
        {
            foreach (var r in Routes)
            {
                if (r.Kind != VmRouteKind.Ponte && r.Kind != VmRouteKind.PonteDeRaizes &&
                    r.Kind != VmRouteKind.AtalhoLesteDoTemplo && r.Kind != VmRouteKind.PassagemPartida) continue;
                if (r.Kind == VmRouteKind.AtalhoLesteDoTemplo && !eastShortcutOpen) continue;
                if (r.Shape.Contains(p)) return true;
            }
            return false;
        }

        public static bool IsOnMainBridge(VmVec2 p)
        {
            foreach (var r in Routes) if (r.Kind == VmRouteKind.Ponte && r.Shape.Contains(p)) return true;
            return false;
        }

        /// <summary>Ravina da Clareira (queda letal), exceto em cima da ponte de raízes.</summary>
        public static bool IsChasm(VmVec2 p)
        {
            if (!ClearingChasm.Contains(p)) return false;
            var rb = GetRoute("ponte_raizes_clareira");
            return rb == null || !rb.Shape.Contains(p);
        }

        /// <summary>Zona "de gameplay" do ponto (para banter, minimapa e trilha sonora).</summary>
        public static VaelMoraZone ZoneAt(VmVec2 p, bool eastShortcutOpen = true)
        {
            if (VmVec2.Distance(p, Center) <= GateIslandRadius) return VaelMoraZone.PortaoDeLuz;
            if (IsOnMainBridge(p)) return VaelMoraZone.PontesSobreORio;
            if (VmVec2.Distance(p, AbyssLagoonCenter) <= AbyssLagoonRadius + 6f) return VaelMoraZone.AbismoSubmerso;
            if (IsAcidWater(p, eastShortcutOpen)) return VaelMoraZone.RioAcido;
            VaelMoraZoneDef best = null; float bestD = float.MaxValue;
            foreach (var z in Zones)
            {
                if (z.Zone == VaelMoraZone.PortaoDeLuz) continue;
                float d = VmVec2.Distance(p, z.Center);
                if (d <= z.Radius && d < bestD) { best = z; bestD = d; }
            }
            return best != null ? best.Zone : VaelMoraZone.None;
        }

        /// <summary>Caminho dourado (linha no chão) de cada território até o Portão de Luz, passando pela ponte mais próxima.</summary>
        public static VmVec2[] GoldenLineFor(VaelMoraGuardian g)
        {
            switch (g)
            {
                case VaelMoraGuardian.GiganteArvore:
                    return new[] { GiantTreeArena, new VmVec2(82f, 260f), new VmVec2(118f, 256f), new VmVec2(204f, 250f), Center };
                case VaelMoraGuardian.SerpenteTresCabecas:
                    return new[] { SerpentAltar, new VmVec2(372f, 292f), new VmVec2(296f, 250f), Center };
                default:
                    return new[] { AbyssDivePoint, new VmVec2(300f, 160f), new VmVec2(250f, 204f), Center };
            }
        }
    }
}
