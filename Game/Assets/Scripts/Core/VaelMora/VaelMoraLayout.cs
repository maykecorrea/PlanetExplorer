using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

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
    /// Layout canônico de Vael-Mora em mundo aberto (1000x1000 m; X = leste, Z = norte; origem no canto sudoeste).
    /// Interpretação do blueprint (docs/VAEL_MORA_DESIGN.md):
    /// rio de ácido em cruz DIAGONAL (X) com um lago no centro; o Portão de Luz fica numa ilha no meio,
    /// ligada por 4 pontes (N/S/L/O) às 4 cunhas de terra — Templo (N), Margem (S), Bosque (O), Ruínas (L).
    /// Inclui 3 novos habitats costeiros externos (Atol dos Cristais Cantantes, Fiorde Nebuloso do Pêndulo e Delta Bioluminescente Ácido).
    /// </summary>
    public static class VaelMoraLayout
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.ShatteredEmeraldArchipelago;
        public const float Size = VaelMoraIds.MapSizeMeters;
        public static readonly VmVec2 Center = new VmVec2(500f, 500f);

        /// <summary>
        /// Expansão desktop 2000x2000 m ao redor do distrito histórico [0..1000]x[0..1000]:
        /// o terreno jogável externo abrange [-500..+1500] em X e Z, centrado em (500, 500).
        /// </summary>
        public const float OuterWorldOrigin = -500f;
        public const float OuterWorldSize = 2000f;
        public const float OuterWorldMax = OuterWorldOrigin + OuterWorldSize;
        public const float OpenHorizonPerimeterInsetMeters = 10f;
        public const float OuterWorldMinWalkable = OuterWorldOrigin + OpenHorizonPerimeterInsetMeters;
        public const float OuterWorldMaxWalkable = OuterWorldMax - OpenHorizonPerimeterInsetMeters;

        public const float CentralPoolRadius = 68f;
        public const float GateIslandRadius = 20f;
        public const float RiverArmHalfWidth = 22f;
        public const float BridgeHalfWidth = 2.75f; // largura total jogável = 5.5m
        public const float AbyssLagoonRadius = 78f;
        public static readonly VmVec2 AbyssLagoonCenter = new VmVec2(810f, 200f);
        /// <summary>Ponto de mergulho na borda da lagoa -> entrada do labirinto 2D.</summary>
        public static readonly VmVec2 AbyssDivePoint = new VmVec2(756f, 252f);

        /// <summary>Serpente: corpo em pé no canto NE, gigante (escala Shadow of the Colossus).</summary>
        public static readonly VmVec2 SerpentBodyBase = new VmVec2(936f, 936f);
        public const float SerpentBodyHeight = 150f;
        /// <summary>Altar de julgamento em 3 níveis (onde as cabeças descem).</summary>
        public static readonly VmVec2 SerpentAltar = new VmVec2(840f, 760f);
        /// <summary>Raio livre do rio de ácido em volta do altar da Serpente (Santuário Gigante da Serpente 100% seco).</summary>
        public const float SerpentArenaSafeRadius = 52f;

        /// <summary>Dimensões canônicas da Grande Caverna Subterrânea da Serpente (mantidas compatíveis com a malha esculpida 3D).</summary>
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

        public static readonly VmVec2 LandingShip = new VmVec2(500f, 68f);
        public static readonly VmVec2 ScannerOutpost = new VmVec2(544f, 140f);
        public static readonly VmVec2 RestPoint = new VmVec2(452f, 128f);
        public static readonly VmVec2 PlayerSpawn = new VmVec2(500f, 116f);
        /// <summary>Ponto de encontro de Aurelia Solis: mirante antes da Ponte Sul, de frente para o Portão de Luz.</summary>
        public static readonly VmVec2 AureliaEncounterSpot = new VmVec2(500f, 372f);

        public static readonly VmVec2 TempleHallCenter = new VmVec2(500f, 864f);
        public const float TempleHallRadius = 34f;
        public static readonly VmVec2 TemplePortico = new VmVec2(500f, 828f);
        public static readonly VmVec2 StatueBridgeSpot = new VmVec2(456f, 884f);

        public static readonly VmVec2 GiantTreeArena = new VmVec2(110f, 524f);
        public static readonly VmVec2[] GiantTreeAcidPockets =
        {
            new VmVec2(76f, 580f), new VmVec2(56f, 488f), new VmVec2(154f, 466f)
        };
        /// <summary>Abismo/ravina entre o Bosque e a Clareira (queda = morte); só a ponte de raízes cruza.</summary>
        public static readonly VmCapsule ClearingChasm = new VmCapsule("chasm_clareira", new VmVec2(200f, -20f), new VmVec2(200f, 1020f), 10f);

        public static readonly VmVec2 RuinsHouseCheckpoint = new VmVec2(614f, 500f);
        public static readonly VmVec2 RuinsPrismPedestal = new VmVec2(704f, 472f);
        public static readonly VmVec2 RuinsEliteSpot = new VmVec2(744f, 540f);
        public static readonly VmVec2 GlassForestSwallowedDrone = new VmVec2(320f, 536f);

        public static readonly VaelMoraZoneDef[] Zones =
        {
            Z(VaelMoraZone.MargemDosDestrocos, "Margem dos Destroços", "Wreckage Shore", "Base segura, ponto de chegada e telemetria", 500f, 124f, 88f),
            Z(VaelMoraZone.BosqueDeVidro, "Bosque de Vidro", "Glass Grove", "Exploração vertical, furtividade e flanqueamento", 316f, 504f, 86f),
            Z(VaelMoraZone.RuinasAfundadas, "Ruínas Afundadas", "Sunken Ruins", "Lore ambiental, puzzle menor opcional e saque raro", 704f, 504f, 86f),
            Z(VaelMoraZone.TemploDoPendulo, "Templo do Pêndulo", "Temple of the Pendulum", "Grande enigma temporal (Sala dos Dois Tempos)", 500f, 864f, 88f),
            Z(VaelMoraZone.ClareiraAncestral, "Clareira Ancestral", "Ancestral Clearing", "Território do Boss 1: Gigante Árvore (Chave 1)", 110f, 524f, 78f),
            Z(VaelMoraZone.CovilDaSerpente, "Covil da Serpente", "Serpent's Lair", "Território do Boss 2: Serpente de 3 Cabeças (Chave 2 + Imunidade)", 856f, 796f, 95f),
            Z(VaelMoraZone.AbismoSubmerso, "Abismo Submerso", "Submerged Abyss", "Território do Boss 3: Slime Cósmico (Chave 3)", 810f, 200f, 90f),
            Z(VaelMoraZone.PortaoDeLuz, "Portão de Luz", "Gate of Light", "Hub visual e saída para a fase final do mapa", 500f, 500f, 20f),
        };

        public static readonly VmCapsule[] RiverArms =
        {
            new VmCapsule("rio_ne", Center, new VmVec2(748f, 748f), RiverArmHalfWidth),
            new VmCapsule("rio_nw", Center, new VmVec2(275f, 725f), RiverArmHalfWidth),
            new VmCapsule("rio_sw", Center, new VmVec2(275f, 275f), RiverArmHalfWidth),
            new VmCapsule("rio_se", Center, AbyssLagoonCenter, RiverArmHalfWidth),
        };

        public static readonly VmRoute[] Routes =
        {
            R("ponte_norte", VmRouteKind.Ponte, new VmVec2(500f, 518f), new VmVec2(500f, 574f), BridgeHalfWidth, false, "Ponte Norte"),
            R("ponte_sul", VmRouteKind.Ponte, new VmVec2(500f, 482f), new VmVec2(500f, 426f), BridgeHalfWidth, false, "Ponte Sul"),
            R("ponte_leste", VmRouteKind.Ponte, new VmVec2(518f, 500f), new VmVec2(574f, 500f), BridgeHalfWidth, false, "Ponte Leste"),
            R("ponte_oeste", VmRouteKind.Ponte, new VmVec2(482f, 500f), new VmVec2(426f, 500f), BridgeHalfWidth, false, "Ponte Oeste"),
            R("ponte_raizes_clareira", VmRouteKind.PonteDeRaizes, new VmVec2(226f, 512f), new VmVec2(174f, 520f), 2.75f, false, "Ponte Colossal de Raízes"),
            R("passagem_ruinas_covil", VmRouteKind.PassagemPartida, new VmVec2(744f, 584f), new VmVec2(824f, 720f), 2.7f, false, "Passagem Partida (Ruínas para Covil)"),
            R("atalho_leste_templo", VmRouteKind.AtalhoLesteDoTemplo, new VmVec2(744f, 844f), new VmVec2(864f, 788f), 2.4f, false, "Ponte de Pedra Antiga (Atalho Leste do Templo)"),
            R("flanco_raizes_bosque", VmRouteKind.TrilhaElevadaDeRaizes, new VmVec2(280f, 428f), new VmVec2(352f, 588f), 2.2f, true, "Trilha Elevada de Raízes"),
            R("flanco_ponta_sudoeste", VmRouteKind.RotaDeFlanco, new VmVec2(340f, 104f), new VmVec2(236f, 224f), 2.6f, true, "Rota de Flanco (ponta SO do rio)"),
            R("flanco_ponta_noroeste", VmRouteKind.RotaDeFlanco, new VmVec2(224f, 640f), new VmVec2(240f, 840f), 2.6f, true, "Rota de Flanco (ponta NO do rio)"),
        };

        /// <summary>
        /// Os 10 habitats planetários de Vael-Mora em 1000x1000 m (7 regiões centrais + 3 habitats costeiros externos).
        /// </summary>
        public static IReadOnlyList<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return s_habitats;
        }

        /// <summary>
        /// Os 6 santuários de lore de Vael-Mora com modelos 3D reais verificados em Game/Assets/Resources/.
        /// </summary>
        public static IReadOnlyList<HabitatLoreShrineDef> GetLoreShrines()
        {
            return s_shrines;
        }

        private static readonly PlanetaryHabitatDef[] s_habitats =
        {
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_margem_destrocos",
                NamePt = "Margem dos Destroços",
                NameEn = "Wreckage Shore",
                SubtitlePt = "Base segura, ponto de chegada e telemetria",
                SubtitleEn = "Safe landing base and telemetry outpost",
                CenterX = 500f, CenterZ = 124f, RadiusX = 115f, RadiusZ = 95f, PrimaryElevationY = 0.6f,
                MinLevel = 17, MaxLevel = 20,
                EnvironmentEffect = HabitatEnvironmentEffect.None,
                FogTintRgb = new HabitatRgb(0.46f, 0.56f, 0.54f),
                GroundTintRgb = new HabitatRgb(0.38f, 0.36f, 0.32f),
                LightTintRgb = new HabitatRgb(0.96f, 0.94f, 0.88f),
                NativeSpeciesIds = new[] { "mob_slime_acido_comum", "mob_slime_rapido" },
                ExplorerXpReward = 0, ExplorerDustReward = 0,
                IsSafeSanctuary = true
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_bosque_vidro",
                NamePt = "Bosque de Vidro",
                NameEn = "Glass Grove",
                SubtitlePt = "Árvores translúcidas que refratam ecos luminosos",
                SubtitleEn = "Translucent trees refracting luminous echoes",
                CenterX = 316f, CenterZ = 504f, RadiusX = 110f, RadiusZ = 120f, PrimaryElevationY = 0.8f,
                MinLevel = 18, MaxLevel = 22,
                EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                FogTintRgb = new HabitatRgb(0.30f, 0.46f, 0.48f),
                GroundTintRgb = new HabitatRgb(0.24f, 0.35f, 0.34f),
                LightTintRgb = new HabitatRgb(0.76f, 0.96f, 0.96f),
                NativeSpeciesIds = new[] { "mob_guardiao_cristal_bosque", "mob_slime_espinho_cristal" },
                ExplorerXpReward = 140, ExplorerDustReward = 40,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_ruinas_afundadas",
                NamePt = "Ruínas Afundadas",
                NameEn = "Sunken Ruins",
                SubtitlePt = "Muralhas antigas de Anu semi-submersas pelo ácido",
                SubtitleEn = "Ancient Anu walls sunken beneath acid mist",
                CenterX = 704f, CenterZ = 504f, RadiusX = 110f, RadiusZ = 115f, PrimaryElevationY = 0.5f,
                MinLevel = 18, MaxLevel = 23,
                EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                FogTintRgb = new HabitatRgb(0.38f, 0.42f, 0.46f),
                GroundTintRgb = new HabitatRgb(0.40f, 0.38f, 0.34f),
                LightTintRgb = new HabitatRgb(0.92f, 0.90f, 0.82f),
                NativeSpeciesIds = new[] { "mob_slime_atirador", "mob_slime_bruto" },
                ExplorerXpReward = 150, ExplorerDustReward = 45,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_templo_pendulo",
                NamePt = "Templo do Pêndulo",
                NameEn = "Temple of the Pendulum",
                SubtitlePt = "Santuário octogonal dividido entre Passado e Presente",
                SubtitleEn = "Octagonal sanctum split between Past and Present",
                CenterX = 500f, CenterZ = 864f, RadiusX = 115f, RadiusZ = 95f, PrimaryElevationY = 1.0f,
                MinLevel = 20, MaxLevel = 23,
                EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                FogTintRgb = new HabitatRgb(0.44f, 0.40f, 0.52f),
                GroundTintRgb = new HabitatRgb(0.46f, 0.44f, 0.40f),
                LightTintRgb = new HabitatRgb(0.96f, 0.88f, 0.78f),
                NativeSpeciesIds = new[] { "mob_guardiao_cristal_bosque" },
                ExplorerXpReward = 180, ExplorerDustReward = 55,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_clareira_ancestral",
                NamePt = "Clareira Ancestral",
                NameEn = "Ancestral Clearing",
                SubtitlePt = "Domínio vivo do Gigante Árvore além da ravina",
                SubtitleEn = "Living domain of the Giant Tree beyond the chasm",
                CenterX = 110f, CenterZ = 524f, RadiusX = 95f, RadiusZ = 120f, PrimaryElevationY = 0.4f,
                MinLevel = 19, MaxLevel = 22,
                EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                FogTintRgb = new HabitatRgb(0.28f, 0.44f, 0.34f),
                GroundTintRgb = new HabitatRgb(0.22f, 0.34f, 0.22f),
                LightTintRgb = new HabitatRgb(0.84f, 1.00f, 0.86f),
                NativeSpeciesIds = new[] { "boss_gigante_arvore", "mob_slime_divisor_meduso" },
                ExplorerXpReward = 200, ExplorerDustReward = 60,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_covil_serpente",
                NamePt = "Covil da Serpente",
                NameEn = "Serpent's Lair",
                SubtitlePt = "Grande caverna basáltica do Tribunal de Três Cabeças",
                SubtitleEn = "Great basalt cavern of the Three-Headed Tribunal",
                CenterX = 856f, CenterZ = 796f, RadiusX = 120f, RadiusZ = 125f, PrimaryElevationY = 0.0f,
                MinLevel = 20, MaxLevel = 22,
                EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                FogTintRgb = new HabitatRgb(0.26f, 0.24f, 0.32f),
                GroundTintRgb = new HabitatRgb(0.25f, 0.24f, 0.28f),
                LightTintRgb = new HabitatRgb(0.86f, 0.78f, 0.94f),
                NativeSpeciesIds = new[] { "mob_criatura_fossa", "mob_slime_bruto" },
                ExplorerXpReward = 220, ExplorerDustReward = 65,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_abismo_submerso",
                NamePt = "Abismo Submerso",
                NameEn = "Submerged Abyss",
                SubtitlePt = "Lagoa ácida profunda sobre a fenda abissal",
                SubtitleEn = "Deep acid lagoon above the abyssal trench",
                CenterX = 810f, CenterZ = 200f, RadiusX = 105f, RadiusZ = 95f, PrimaryElevationY = -0.7f,
                MinLevel = 18, MaxLevel = 25,
                EnvironmentEffect = HabitatEnvironmentEffect.AcidSporeMist,
                FogTintRgb = new HabitatRgb(0.22f, 0.42f, 0.30f),
                GroundTintRgb = new HabitatRgb(0.18f, 0.28f, 0.22f),
                LightTintRgb = new HabitatRgb(0.72f, 0.96f, 0.78f),
                NativeSpeciesIds = new[] { "mob_slime_divisor_meduso", "mob_criatura_fossa" },
                ExplorerXpReward = 210, ExplorerDustReward = 65,
                IsSafeSanctuary = false
            },
            // 3 Novos Habitats Costeiros Externos
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_atol_cristais",
                NamePt = "Atol dos Cristais Cantantes",
                NameEn = "Atoll of Singing Crystals",
                SubtitlePt = "Ilhotas sudoeste onde prismas marinhos vibram com a maré",
                SubtitleEn = "Southwest islets where sea prisms hum with the tide",
                CenterX = 165f, CenterZ = 165f, RadiusX = 135f, RadiusZ = 125f, PrimaryElevationY = 0.5f,
                MinLevel = 18, MaxLevel = 21,
                EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                FogTintRgb = new HabitatRgb(0.32f, 0.52f, 0.62f),
                GroundTintRgb = new HabitatRgb(0.28f, 0.42f, 0.46f),
                LightTintRgb = new HabitatRgb(0.80f, 0.94f, 1.00f),
                NativeSpeciesIds = new[] { "mob_slime_espinho_cristal", "mob_slime_atirador" },
                ExplorerXpReward = 230, ExplorerDustReward = 70,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_fiorde_pendulo",
                NamePt = "Fiorde Nebuloso do Pêndulo",
                NameEn = "Misty Pendulum Fjord",
                SubtitlePt = "Encostas noroeste cobertas por névoa prateada e ecos antigos",
                SubtitleEn = "Northwest ridges veiled in silver mist and ancient echoes",
                CenterX = 165f, CenterZ = 845f, RadiusX = 140f, RadiusZ = 120f, PrimaryElevationY = 1.4f,
                MinLevel = 20, MaxLevel = 24,
                EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                FogTintRgb = new HabitatRgb(0.42f, 0.46f, 0.58f),
                GroundTintRgb = new HabitatRgb(0.32f, 0.36f, 0.42f),
                LightTintRgb = new HabitatRgb(0.86f, 0.88f, 1.00f),
                NativeSpeciesIds = new[] { "mob_guardiao_cristal_bosque", "mob_slime_rapido" },
                ExplorerXpReward = 240, ExplorerDustReward = 75,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "vaelmora_delta_bioluminescente",
                NamePt = "Delta Bioluminescente Ácido",
                NameEn = "Acid Bioluminescent Delta",
                SubtitlePt = "Bancos de areia esmeralda no extremo sudeste do arquipélago",
                SubtitleEn = "Emerald sandbanks at the southeast edge of the archipelago",
                CenterX = 890f, CenterZ = 95f, RadiusX = 95f, RadiusZ = 80f, PrimaryElevationY = 0.2f,
                MinLevel = 18, MaxLevel = 22,
                EnvironmentEffect = HabitatEnvironmentEffect.AcidSporeMist,
                FogTintRgb = new HabitatRgb(0.24f, 0.48f, 0.34f),
                GroundTintRgb = new HabitatRgb(0.20f, 0.34f, 0.26f),
                LightTintRgb = new HabitatRgb(0.70f, 1.00f, 0.82f),
                NativeSpeciesIds = new[] { "mob_slime_divisor_meduso", "mob_slime_acido_comum" },
                ExplorerXpReward = 250, ExplorerDustReward = 80,
                IsSafeSanctuary = false
            }
        };

        private static readonly HabitatLoreShrineDef[] s_shrines =
        {
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_vm_margem",
                HabitatId = "vaelmora_margem_destrocos",
                PosX = 468f, PosZ = 166f,
                TitlePt = "Obelisco da Maré de Esmeralda",
                TitleEn = "Emerald Tide Obelisk",
                LoreTextPt = "As primeiras sondas registraram que o rio ácido mudou de curso duas vezes em um século, seguindo o pulso do Portão de Luz.",
                LoreTextEn = "Early probes recorded the acid river shifting course twice in a century, following the pulse of the Gate of Light.",
                FallbackModelPath = "Models/VaelMora/Map/vm_debris_08"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_vm_bosque",
                HabitatId = "vaelmora_bosque_vidro",
                PosX = 282f, PosZ = 548f,
                TitlePt = "Aglomerado de Vidro Memorial",
                TitleEn = "Memorial Glass Cluster",
                LoreTextPt = "As raízes vítreas absorvem luz solar durante o dia e devolvem sussurros metálicos ao anoitecer.",
                LoreTextEn = "Glass roots soak in sunlight by day and return metallic whispers after dusk.",
                FallbackModelPath = "Models/VaelMora/Map/vm_crystal_mineral"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_vm_ruinas",
                HabitatId = "vaelmora_ruinas_afundadas",
                PosX = 724f, PosZ = 532f,
                TitlePt = "Estela das Ruínas Afundadas",
                TitleEn = "Sunken Ruins Stele",
                LoreTextPt = "Os construtores de Vael-Mora selaram os três guardiões para impedir que a energia do Pêndulo rompesse o continente.",
                LoreTextEn = "Vael-Mora's builders sealed the three guardians so the Pendulum's energy would not tear the continent apart.",
                FallbackModelPath = "Models/VaelMora/inscricao_ruinas"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_vm_atol",
                HabitatId = "vaelmora_atol_cristais",
                PosX = 160f, PosZ = 160f,
                TitlePt = "Cristal Ressonante do Atol",
                TitleEn = "Atoll Resonant Crystal",
                LoreTextPt = "Pescadores ancestrais afinavam suas bússolas aqui: cada faceta aponta para uma das três fechaduras do Portão central.",
                LoreTextEn = "Ancient navigators tuned their compasses here: each facet points toward one of the central Gate's three locks.",
                FallbackModelPath = "Models/VaelMora/abismo_cristal_ressonante"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_vm_fiorde",
                HabitatId = "vaelmora_fiorde_pendulo",
                PosX = 168f, PosZ = 842f,
                TitlePt = "Estátua do Vigia do Fiorde",
                TitleEn = "Fjord Watcher Statue",
                LoreTextPt = "Sob a névoa prateada do noroeste, diz-se que o tempo flui mais devagar para quem segura o Anel Dimensional.",
                LoreTextEn = "Beneath the silver mists of the northwest, time is said to slow for anyone carrying the Dimensional Ring.",
                FallbackModelPath = "Models/VaelMora/estatua_sabio_anu"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_vm_delta",
                HabitatId = "vaelmora_delta_bioluminescente",
                PosX = 882f, PosZ = 96f,
                TitlePt = "Prisma do Delta Bioluminescente",
                TitleEn = "Bioluminescent Delta Prism",
                LoreTextPt = "O brilho verde das margens nasce de esporos simbióticos que sobrevivem sobre o ácido e alimentam a fauna abissal.",
                LoreTextEn = "The green glow along the banks comes from symbiotic spores thriving above the acid and feeding abyssal life.",
                FallbackModelPath = "Models/VaelMora/Map/vm_prism_pedestal"
            }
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

        /// <summary>Retorna true se o ponto está dentro do mundo aberto expandido desktop [-500..+1500]x[-500..+1500].</summary>
        public static bool IsInsideOuterWorld(VmVec2 p) => p.X >= OuterWorldOrigin && p.Z >= OuterWorldOrigin && p.X <= OuterWorldMax && p.Z <= OuterWorldMax;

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
            if (VmVec2.Distance(p, AbyssLagoonCenter) <= AbyssLagoonRadius + 10f) return VaelMoraZone.AbismoSubmerso;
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
                    return new[] { GiantTreeArena, new VmVec2(174f, 520f), new VmVec2(226f, 512f), new VmVec2(426f, 500f), Center };
                case VaelMoraGuardian.SerpenteTresCabecas:
                    return new[] { SerpentAltar, new VmVec2(744f, 584f), new VmVec2(574f, 500f), Center };
                default:
                    return new[] { AbyssDivePoint, new VmVec2(600f, 320f), new VmVec2(500f, 426f), Center };
            }
        }
    }
}
