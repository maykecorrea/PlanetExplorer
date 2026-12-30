using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.FendaDestrocos
{
    public enum FendaDestrocosZoneId
    {
        Zone07a_CemiterioDeCascos = 0,
        Zone07b_PassarelaSobreAbismo = 1,
        Zone07c_EcosDaRealidadePartida = 2,
        Zone07d_CruzadorSombrio = 3
    }

    public enum FendaDestrocosAssetCategory
    {
        Architecture = 0,
        Bridge = 1,
        Wreckage = 2,
        Machinery = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum FendaDestrocosInteractKind
    {
        None = 0,
        Checkpoint = 1,
        KieranCompanion = 2,
        VexDilemma = 3,
        RealityBeaconAlpha = 4,
        RealityBeaconBeta = 5,
        RealityBeaconGamma = 6,
        PlaneRiftShifter = 7,
        CruiserAirlockGate = 8,
        RepairRelayFountain = 9,
        TreasureChest = 10,
        SuperChest = 11,
        EclipseMapConsole = 12,
        MothershipExtractionPad = 13
    }

    public sealed class FendaDestrocosAssetSlotSpec
    {
        public string SlotId;
        public FendaDestrocosAssetCategory Category;
        public string DropInResourcePath;
        public string FallbackResourcePath;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float YawDegrees;
        public float Scale = 1f;
        public float ExpectedSizeX = 4f;
        public float ExpectedSizeY = 4f;
        public float ExpectedSizeZ = 4f;
        public bool SolidCollider;
        public bool AutoFitHeight = true;
        public FendaDestrocosInteractKind InteractKind = FendaDestrocosInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != FendaDestrocosInteractKind.None;
    }

    public sealed class FendaDestrocosEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public FendaDestrocosZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsDilemmaWave;
        public bool IsHordeReinforcement;
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analitica 100% C# puro (zero UnityEngine) da <b>7a Fase — Capitulo VII: Fenda dos Destrocos (2000m x 2000m)</b>.
    /// Topologia: <see cref="OpenWorldTopologyKind.CurvedZeroGDerelictGraveyard"/> — Cemiterio espacial em curva S
    /// preservando integralmente o nucleo interno (+/-480m) e cercado pelo Anel Externo da Frota Abandonada (R = 700..850m)
    /// conectado por 4 passarelas/estruturas cardeais (N/S/L/O) ate +/-980m:
    /// SO (Docas dos Rebocadores Civis, Spawn -380,-360) -> Sul (Cemiterio de Fragatas) -> SE (Campo de Conteineres a Deriva)
    /// -> Centro (Espinha Dorsal do Encouracado Partido) -> Oeste (Passarela do Abismo da Piloto Vex)
    /// -> NO/Norte (Cinturao das 3 Ancoras de Realidade) -> NE (Ponte de Comando do Cruzador Negro, Arena 340,340 R=58m).
    /// </summary>
    public static class FendaDestrocosWorldData
    {
        public const OpenWorldTopologyKind TopologyKind = OpenWorldTopologyKind.CurvedZeroGDerelictGraveyard;
        public const float HalfExtentMeters = 1000f; // -1000m .. +1000m (2000m x 2000m)
        public const float DefaultSpawnX = -380f;
        public const float DefaultSpawnZ = -360f;
        public const float ArenaCenterX = 340f;
        public const float ArenaCenterZ = 340f;
        public const float ArenaRadius = 58f;

        // Anel Externo da Frota Abandonada (2000x2000m; preserva nucleo interno +/-480m, Colossus NE e bloqueio da Eclusa)
        public const float OuterFleetRingInnerRadius = 700f;
        public const float OuterFleetRingOuterRadius = 850f;
        public const float OuterFleetRingY = 1.0f;
        public const float OuterCausewayHalfWidth = 18f;
        public const float OuterCausewayEndAbs = 980f;
        public const float NorthCausewayX = -110f;
        public const float SouthCausewayX = -60f;
        public const float WestCausewayZ = 30f;
        public const float EastCausewayZ = 0f;

        // Limites seguros 100% caminhaveis dentro de Deck_05_VexCatwalk para ondas do dilema moral de Vex
        // (corrige o clamp incorreto em FendaDestrocosRuntimeController.Combat.cs:613-614 que usava [-168..-102] x [-48..52])
        public const float VexDilemmaClampMinX = -410f;
        public const float VexDilemmaClampMaxX = -260f;
        public const float VexDilemmaClampMinZ = -40f;
        public const float VexDilemmaClampMaxZ = 100f;

        // 5 Checkpoints oficiais para Fast-Travel [M] (preservando os 3 IDs canonicos de FendaDestrocosIds)
        public const string Checkpoint04CargoDriftId = "cp_fenda_04_cargo";
        public const string Checkpoint05SpineCoreId = "cp_fenda_05_spine";

        public const float Checkpoint01X = -350f;
        public const float Checkpoint01Z = -342f;
        public const float Checkpoint02X = -292f;
        public const float Checkpoint02Z = 8f;
        public const float Checkpoint03X = 196f;
        public const float Checkpoint03Z = 276f;
        public const float Checkpoint04X = 290f;
        public const float Checkpoint04Z = -255f;
        public const float Checkpoint05X = 18f;
        public const float Checkpoint05Z = -14f;

        // Posicao da Eclusa do Cruzador Negro (sela o acesso unico a Arena NE)
        public const float AirlockGateX = 258f;
        public const float AirlockGateZ = 310f;
        public const float AirlockBlockMinDistSq = 38f * 38f;

        public const float KieranNpcX = -346f;
        public const float KieranNpcZ = -372f;
        public const float VexNpcX = -362f;
        public const float VexNpcZ = 42f;
        public const float ExtractionX = -422f;
        public const float ExtractionZ = -395f;
        public const float EclipseMapConsoleX = 372f;
        public const float EclipseMapConsoleZ = 372f;

        public static readonly (string id, string labelPt, string labelEn, float x, float z)[] FastTravelCheckpoints =
        {
            (FendaDestrocosIds.Checkpoint01DebrisField, "Docas dos Rebocadores", "Tugboat Docks", Checkpoint01X, Checkpoint01Z),
            (Checkpoint04CargoDriftId, "Campo de Conteineres", "Drift Cargo Field", Checkpoint04X, Checkpoint04Z),
            (Checkpoint05SpineCoreId, "Espinha do Encouracado", "Battleship Spine", Checkpoint05X, Checkpoint05Z),
            (FendaDestrocosIds.Checkpoint02SplitBridge, "Passarela de Vex", "Vex Catwalk", Checkpoint02X, Checkpoint02Z),
            (FendaDestrocosIds.Checkpoint03CruiserLock, "Eclusa do Cruzador", "Cruiser Airlock", Checkpoint03X, Checkpoint03Z)
        };

        public static List<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new List<PlanetaryHabitatDef>(7)
            {
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_01_tug_docks",
                    NamePt = "Docas dos Rebocadores Civis",
                    NameEn = "Civilian Tugboat Docks",
                    SubtitlePt = "Porto de salvamento em baixa gravidade",
                    SubtitleEn = "Low-gravity salvage dockyard",
                    CenterX = -380f, CenterZ = -360f, RadiusX = 110f, RadiusZ = 95f, PrimaryElevationY = 0.0f,
                    MinLevel = 76, MaxLevel = 76,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.06f, 0.11f, 0.19f),
                    GroundTintRgb = new HabitatRgb(0.20f, 0.28f, 0.38f),
                    LightTintRgb = new HabitatRgb(0.68f, 0.88f, 1.00f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.HullRaiderSpeciesId },
                    ExplorerXpReward = 1400, ExplorerDustReward = 45,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_02_frigate_graveyard",
                    NamePt = "Cemiterio de Fragatas",
                    NameEn = "Frigate Graveyard",
                    SubtitlePt = "Cascos partidos suspensos no vazio",
                    SubtitleEn = "Split hulls drifting through the rift",
                    CenterX = -60f, CenterZ = -340f, RadiusX = 145f, RadiusZ = 92f, PrimaryElevationY = 1.0f,
                    MinLevel = 76, MaxLevel = 77,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.05f, 0.09f, 0.17f),
                    GroundTintRgb = new HabitatRgb(0.18f, 0.23f, 0.34f),
                    LightTintRgb = new HabitatRgb(0.62f, 0.80f, 0.98f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.HullRaiderSpeciesId, FendaDestrocosIds.RiftHunterSpeciesId },
                    ExplorerXpReward = 1600, ExplorerDustReward = 55
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_03_cargo_field",
                    NamePt = "Campo de Conteineres a Deriva",
                    NameEn = "Drifting Cargo Field",
                    SubtitlePt = "Ilhas de carga e boias magneticas",
                    SubtitleEn = "Floating freight islands and mag-buoys",
                    CenterX = 310f, CenterZ = -240f, RadiusX = 128f, RadiusZ = 116f, PrimaryElevationY = 2.0f,
                    MinLevel = 77, MaxLevel = 79,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.07f, 0.10f, 0.18f),
                    GroundTintRgb = new HabitatRgb(0.24f, 0.26f, 0.35f),
                    LightTintRgb = new HabitatRgb(0.76f, 0.84f, 0.98f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.HullRaiderSpeciesId, FendaDestrocosIds.RiftHunterSpeciesId },
                    ExplorerXpReward = 1750, ExplorerDustReward = 60
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_04_battleship_spine",
                    NamePt = "Espinha Dorsal do Encouracado Partido",
                    NameEn = "Shattered Battleship Spine",
                    SubtitlePt = "Quilha central entre correntes de vacuo",
                    SubtitleEn = "Central keel linking both rift flanks",
                    CenterX = 0f, CenterZ = 0f, RadiusX = 132f, RadiusZ = 120f, PrimaryElevationY = 3.0f,
                    MinLevel = 78, MaxLevel = 80,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.06f, 0.08f, 0.20f),
                    GroundTintRgb = new HabitatRgb(0.19f, 0.22f, 0.36f),
                    LightTintRgb = new HabitatRgb(0.64f, 0.78f, 1.00f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.HullRaiderSpeciesId, FendaDestrocosIds.RiftHunterSpeciesId },
                    ExplorerXpReward = 1900, ExplorerDustReward = 65
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_05_vex_catwalk",
                    NamePt = "Passarela do Abismo da Piloto Vex",
                    NameEn = "Pilot Vex Abyssal Catwalk",
                    SubtitlePt = "Rebocador avariado sobre a fenda oeste",
                    SubtitleEn = "Stranded tugboat above the western abyss",
                    CenterX = -335f, CenterZ = 30f, RadiusX = 122f, RadiusZ = 118f, PrimaryElevationY = 4.0f,
                    MinLevel = 78, MaxLevel = 80,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.10f, 0.09f, 0.16f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.23f, 0.26f),
                    LightTintRgb = new HabitatRgb(0.98f, 0.76f, 0.50f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.HullRaiderSpeciesId, FendaDestrocosIds.RiftHunterSpeciesId },
                    ExplorerXpReward = 2000, ExplorerDustReward = 70
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_06_reality_anchors",
                    NamePt = "Cinturao das 3 Ancoras de Realidade",
                    NameEn = "Belt of Three Reality Anchors",
                    SubtitlePt = "Plano A e Plano B em ressonancia",
                    SubtitleEn = "Dual-phase jump beacons in resonance",
                    CenterX = -110f, CenterZ = 290f, RadiusX = 150f, RadiusZ = 112f, PrimaryElevationY = 4.8f,
                    MinLevel = 79, MaxLevel = 81,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.08f, 0.06f, 0.22f),
                    GroundTintRgb = new HabitatRgb(0.22f, 0.17f, 0.38f),
                    LightTintRgb = new HabitatRgb(0.70f, 0.54f, 1.00f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.RiftHunterSpeciesId },
                    ExplorerXpReward = 2200, ExplorerDustReward = 80
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_fenda_07_dark_cruiser_bridge",
                    NamePt = "Ponte de Comando do Cruzador Negro",
                    NameEn = "Dark Cruiser Command Bridge",
                    SubtitlePt = "Convés de comando e arquivo do eclipse",
                    SubtitleEn = "Flagship bridge holding the Eclipse map",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ, RadiusX = 115f, RadiusZ = 112f, PrimaryElevationY = 6.0f,
                    MinLevel = 81, MaxLevel = 82,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.11f, 0.05f, 0.14f),
                    GroundTintRgb = new HabitatRgb(0.24f, 0.16f, 0.24f),
                    LightTintRgb = new HabitatRgb(0.96f, 0.44f, 0.52f),
                    NativeSpeciesIds = new[] { FendaDestrocosIds.DarkCruiserCommanderBossId },
                    ExplorerXpReward = 2600, ExplorerDustReward = 95
                }
            };
        }

        public static List<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new List<HabitatLoreShrineDef>(6)
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_fenda_01_tug_manifest",
                    HabitatId = "hab_fenda_01_tug_docks",
                    PosX = -396f, PosZ = -320f,
                    TitlePt = "Manifesto dos Rebocadores",
                    TitleEn = "Tugboat Manifest",
                    LoreTextPt = "Os rebocadores civis puxaram dezenas de naves da fenda antes do colapso orbital. Cada doca carrega nomes riscados a laser.",
                    LoreTextEn = "Civilian tugs hauled dozens of crippled ships out before the orbital tear. Laser-etched hull names still line each berth.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_fenda_02_frigate_log",
                    HabitatId = "hab_fenda_02_frigate_graveyard",
                    PosX = -62f, PosZ = -376f,
                    TitlePt = "Caixa-Preta da Fragata",
                    TitleEn = "Frigate Black Box",
                    LoreTextPt = "Ultimo registro: os instrumentos marcaram dois nortes ao mesmo tempo quando a fenda partiu a frota em dois ecos.",
                    LoreTextEn = "Final log: instruments showed two norths at once the moment the rift cleaved the fleet into twin echoes.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_fenda_03_cargo_beacon",
                    HabitatId = "hab_fenda_03_cargo_field",
                    PosX = 342f, PosZ = -212f,
                    TitlePt = "Baliza de Carga Zero-G",
                    TitleEn = "Zero-G Freight Beacon",
                    LoreTextPt = "Os conteineres flutuam em formacao quase perfeita, presos pelas mesmas correntes magneticas usadas por mercenarios para emboscadas.",
                    LoreTextEn = "Cargo pods drift in eerie symmetry, tethered by the magnetic currents dimensional mercenaries use for ambushes.",
                    FallbackModelPath = "Models/SpaceProps/space_mothership_checkpoint_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_fenda_04_battleship_core",
                    HabitatId = "hab_fenda_04_battleship_spine",
                    PosX = -32f, PosZ = 34f,
                    TitlePt = "Placa da Quilha Central",
                    TitleEn = "Central Keel Plaque",
                    LoreTextPt = "Kieran Ashvale riscou sua tarifa nesta viga ha sete anos. Ao lado do preco, uma unica nota: 'nunca cobrar de quem salva alguem'.",
                    LoreTextEn = "Kieran Ashvale carved his fee onto this girder seven years ago. Beside the price sits one line: 'never bill someone pulling a life out'.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_fenda_05_vex_chronicle",
                    HabitatId = "hab_fenda_05_vex_catwalk",
                    PosX = -318f, PosZ = 72f,
                    TitlePt = "Diario de Bordo de Vex",
                    TitleEn = "Vex Flight Log",
                    LoreTextPt = "A piloto Vex manteve os farois de socorro acesos por 19 ciclos, mesmo sabendo que o sinal atrairia saqueadores do Cruzador Negro.",
                    LoreTextEn = "Pilot Vex kept her distress flares burning for 19 cycles, knowing the signal would draw Dark Cruiser raiders.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_fenda_06_reality_ledger",
                    HabitatId = "hab_fenda_06_reality_anchors",
                    PosX = -158f, PosZ = 312f,
                    TitlePt = "Registro das Ancoras",
                    TitleEn = "Anchor Ledger",
                    LoreTextPt = "Quando Alfa, Beta e Gama cantam em fase, o espaco entre os cascos se fecha por um instante e revela a rota direta para o Eclipse.",
                    LoreTextEn = "When Alpha, Beta, and Gamma sing in phase, the void between hulls seals just long enough to unveil the route to the Eclipse.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_crystal_pillar"
                }
            };
        }

        public static string GetZoneDisplayName(FendaDestrocosZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case FendaDestrocosZoneId.Zone07a_CemiterioDeCascos:
                    return english ? "07a · Shattered Hull Yard" : "07a · Cemiterio de Cascos";
                case FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo:
                    return english ? "07b · Abyssal Catwalk" : "07b · Passarela sobre o Abismo";
                case FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida:
                    return english ? "07c · Split-Reality Echoes" : "07c · Ecos da Realidade Partida";
                case FendaDestrocosZoneId.Zone07d_CruzadorSombrio:
                    return english ? "07d · Dark Cruiser Deck" : "07d · Cruzador Sombrio";
                default:
                    return english ? "Debris Rift" : "Fenda dos Destrocos";
            }
        }

        public static FendaDestrocosZoneId ClassifyZone(float x, float z)
        {
            if (x >= 135f && z >= 135f) return FendaDestrocosZoneId.Zone07d_CruzadorSombrio;
            if (z >= 135f && x < 135f) return FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida;
            if (x <= -145f && z >= -185f) return FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo;
            return FendaDestrocosZoneId.Zone07a_CemiterioDeCascos;
        }

        /// <summary>Fendas gravitacionais abissais sob as pontes magneticas e ao redor da Arena NE.</summary>
        public static bool IsAbyssalRiftChasm(float x, float z)
        {
            // Fosso gravitacional em torno da Ponte de Comando do Cruzador Negro
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d > ArenaRadius + 2.5f && d < ArenaRadius + 38f) return true;

            // Fenda diagonal entre Docas/Cemiterio e Espinha Central
            if (z >= -245f && z <= -185f && x >= -420f && x <= 140f) return true;

            // Fenda entre Cinturao NO e Espinha Central
            if (z >= 120f && z <= 178f && x >= -220f && x <= 90f) return true;

            return false;
        }

        /// <summary>Bolsas de distorcao de vacuo sobre placas rompidas (dano ambiental ao pisar dentro).</summary>
        public static bool IsSurfaceRiftAnomaly(float x, float z)
        {
            if (InCircle(x, z, -96f, -330f, 8.2f)) return true;
            if (InCircle(x, z, 286f, -198f, 8.5f)) return true;
            if (InCircle(x, z, -44f, -34f, 7.8f)) return true;
            if (InCircle(x, z, 46f, 36f, 7.8f)) return true;
            if (InCircle(x, z, -304f, 52f, 7.6f)) return true;
            return false;
        }

        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -12f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            void TryCapsuleBridge(float ax, float az, float bx, float bz, float halfWidth, float yA, float yB)
            {
                float abx = bx - ax;
                float abz = bz - az;
                float lenSq = abx * abx + abz * abz;
                if (lenSq < 1e-6f) return;
                float t = Clamp01(((x - ax) * abx + (z - az) * abz) / lenSq);
                float px = ax + abx * t;
                float pz = az + abz * t;
                float dx = x - px;
                float dz = z - pz;
                if (dx * dx + dz * dz <= halfWidth * halfWidth)
                    TryPlate(Lerp(yA, yB, t));
            }

            // 1. Docas dos Rebocadores Civis (SO: -380, -360, Y = 0.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -380f, -360f, 96f, 84f))
                TryPlate(0.0f);
            if (InCircle(x, z, ExtractionX, ExtractionZ, 26f))
                TryPlate(0.0f);

            // 2. Ponte SW -> S (Docas -> Cemiterio de Fragatas)
            TryCapsuleBridge(-312f, -352f, -155f, -342f, 22f, 0.0f, 1.0f);

            // 3. Cemiterio de Fragatas (Sul: -60, -340, Y = 1.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -60f, -340f, 138f, 84f))
                TryPlate(1.0f);

            // 4. Ponte S -> SE (Cemiterio de Fragatas -> Campo de Conteineres)
            TryCapsuleBridge(45f, -328f, 240f, -262f, 24f, 1.0f, 2.0f);

            // 5. Campo de Conteineres a Deriva (SE: 310, -240, Y = 2.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 310f, -240f, 118f, 108f))
                TryPlate(2.0f);

            // 6. Ponte SE -> Centro (Campo de Conteineres -> Espinha Central)
            TryCapsuleBridge(252f, -172f, 68f, -46f, 25f, 2.0f, 3.0f);

            // Atalho cenico S -> Centro (Espinha Sul)
            TryCapsuleBridge(-46f, -278f, -18f, -72f, 18f, 1.0f, 3.0f);

            // 7. Espinha Dorsal do Encouracado Partido (Centro: 0, 0, Y = 3.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 0f, 0f, 118f, 108f))
                TryPlate(3.0f);

            // 8. Ponte Centro -> Oeste (Passarela de Vex)
            TryCapsuleBridge(-92f, 6f, -256f, 24f, 23f, 3.0f, 4.0f);

            // 9. Passarela do Abismo da Piloto Vex (Oeste: -335, 30, Y = 4.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -335f, 30f, 112f, 106f))
                TryPlate(4.0f);

            // 10. Ponte Oeste -> NO (Passarela de Vex -> Cinturao das 3 Ancoras)
            TryCapsuleBridge(-300f, 110f, -182f, 236f, 22f, 4.0f, 4.8f);

            // 11. Ponte Centro -> NO (Espinha -> Cinturao das 3 Ancoras)
            TryCapsuleBridge(-34f, 80f, -88f, 212f, 22f, 3.0f, 4.8f);

            // 12. Cinturao das 3 Ancoras de Realidade (NO/Norte: -110, 290, Y = 4.8m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -110f, 290f, 140f, 102f))
                TryPlate(4.8f);

            // 13. Viaduto NO -> Antecamara do Cruzador
            TryCapsuleBridge(4f, 294f, 184f, 290f, 24f, 4.8f, 5.6f);

            // 14. Passarela NE (Espinha -> Antecamara do Cruzador)
            TryCapsuleBridge(66f, 60f, 182f, 256f, 20f, 3.0f, 5.6f);

            // 15. Antecamara da Eclusa do Cruzador Negro (210, 290, Y = 5.6m)
            if (InCircle(x, z, 210f, 290f, 56f))
                TryPlate(5.6f);

            // 16. Ponte unica da Eclusa -> Arena do Cruzador Negro (bloqueada por CruiserAirlockGate)
            TryCapsuleBridge(246f, 304f, 296f, 324f, 21f, 5.6f, 6.0f);

            // 17. Ponte de Comando do Cruzador Negro (Arena: 340, 340, R = 58m, Y = 6.0m)
            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius))
                TryPlate(6.0f);

            // 18. Anel Externo da Frota Abandonada (360° caminhavel em R = 700..850m, Y = 1.0m)
            // Totalmente fora do nucleo interno (+/-480m), das Docas/Extracao SO, da Arena NE e do Colossus.
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r >= OuterFleetRingInnerRadius && r <= OuterFleetRingOuterRadius)
                TryPlate(OuterFleetRingY);

            // 19. 4 Passarelas/Estruturas Cardeais de Cascos (N/S/L/O) conectando o nucleo ao Anel Externo e ate +/-980m
            float spurEnd = OuterCausewayEndAbs - OuterCausewayHalfWidth;
            // Norte (+Z): Cinturao das 3 Ancoras (-110, 380, Y=4.8m) -> Anel Externo -> Borda +980m
            TryCapsuleBridge(NorthCausewayX, 380f, NorthCausewayX, 706f, OuterCausewayHalfWidth, 4.8f, OuterFleetRingY);
            TryCapsuleBridge(NorthCausewayX, 832f, NorthCausewayX, spurEnd, OuterCausewayHalfWidth, OuterFleetRingY, OuterFleetRingY);
            // Sul (-Z): Cemiterio de Fragatas (-60, -408, Y=1.0m) -> Anel Externo -> Borda -980m
            TryCapsuleBridge(SouthCausewayX, -408f, SouthCausewayX, -706f, OuterCausewayHalfWidth, 1.0f, OuterFleetRingY);
            TryCapsuleBridge(SouthCausewayX, -832f, SouthCausewayX, -spurEnd, OuterCausewayHalfWidth, OuterFleetRingY, OuterFleetRingY);
            // Oeste (-X): Passarela de Vex (-435, 30, Y=4.0m) -> Anel Externo -> Borda -980m
            TryCapsuleBridge(-435f, WestCausewayZ, -706f, WestCausewayZ, OuterCausewayHalfWidth, 4.0f, OuterFleetRingY);
            TryCapsuleBridge(-832f, WestCausewayZ, -spurEnd, WestCausewayZ, OuterCausewayHalfWidth, OuterFleetRingY, OuterFleetRingY);
            // Leste (+X): Espinha do Encouracado (108, 0, Y=3.0m) -> Anel Externo -> Borda +980m
            TryCapsuleBridge(108f, EastCausewayZ, 706f, EastCausewayZ, OuterCausewayHalfWidth, 3.0f, OuterFleetRingY);
            TryCapsuleBridge(832f, EastCausewayZ, spurEnd, EastCausewayZ, OuterCausewayHalfWidth, OuterFleetRingY, OuterFleetRingY);

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        public static float SampleTerrainVisualY(float x, float z)
        {
            float baseDrop = IsAbyssalRiftChasm(x, z) ? -14.5f : -7.5f;
            float ridge = PlanetaryHabitatSystem.SampleFbm2D(x * 0.008f + 11f, z * 0.008f - 7f, 707, 3) * 4.2f - 2.1f;
            float edge = Math.Max(Math.Abs(x), Math.Abs(z));
            float outerDrop = PlanetaryHabitatSystem.Smoothstep(920f, 1000f, edge) * 26.0f;
            float cornerDist = (float)Math.Sqrt(x * x + z * z);
            float cornerDrop = PlanetaryHabitatSystem.Smoothstep(1060f, 1360f, cornerDist) * 14.0f;
            return baseDrop + ridge - outerDrop - cornerDrop;
        }

        public static (float x, float z, string label) GetNextObjectiveWaypoint(FendaDestrocosProgress p)
        {
            if (p == null) return (KieranNpcX, KieranNpcZ, "KIERAN");
            if (p.Chapter07Completed || p.EclipseMapClaimed)
                return (ExtractionX, ExtractionZ, "EXTRACAO");
            if (p.CommanderBossDefeated)
                return (EclipseMapConsoleX, EclipseMapConsoleZ, "MAPA ECLIPSE");
            if (!p.KieranRecruited)
                return (KieranNpcX, KieranNpcZ, "KIERAN");
            if (!p.BeaconAlphaAnchored)
                return (-168f, 250f, "FAROL ALFA");
            if (!p.BeaconBetaAnchored)
                return (-48f, 265f, "FAROL BETA");
            if (!p.BeaconGammaAnchored)
                return (-108f, 348f, "FAROL GAMA");
            if (p.DilemmaChoice == FendaDestrocosDilemmaChoice.None)
                return (VexNpcX, VexNpcZ, "PILOTO VEX");
            if (!p.CruiserAirlockOpened)
                return (AirlockGateX, AirlockGateZ, "ECLUSA");
            return (ArenaCenterX, ArenaCenterZ, "COMANDANTE");
        }

        public static List<FendaDestrocosAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<FendaDestrocosAssetSlotSpec>(128);

            void AddSlot(
                string id, FendaDestrocosAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                FendaDestrocosInteractKind interact = FendaDestrocosInteractKind.None,
                string refId = "", float radius = 4.6f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new FendaDestrocosAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{FendaDestrocosIds.DropInModelsRoot}/{dropIn}",
                    FallbackResourcePath = fallback,
                    PosX = x,
                    PosY = y,
                    PosZ = z,
                    YawDegrees = yaw,
                    ExpectedSizeX = sx,
                    ExpectedSizeY = sy,
                    ExpectedSizeZ = sz,
                    SolidCollider = solid,
                    InteractKind = interact,
                    InteractRefId = refId,
                    InteractRadiusMeters = radius,
                    DisplayNamePt = namePt,
                    DisplayNameEn = nameEn
                });
            }

            // =========================================================================
            // 1. INTERAGIVEIS [F] OFICIAIS (100% Fallbacks em Resources/, footprint < 24m)
            // =========================================================================
            AddSlot("CP_01_DebrisField", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint01X, Checkpoint01Z, 25f, 2.6f, 3.0f, 2.6f, solid: true,
                FendaDestrocosInteractKind.Checkpoint, FendaDestrocosIds.Checkpoint01DebrisField, 4.8f,
                "Ativar Checkpoint · Docas dos Rebocadores", "Activate Checkpoint · Tugboat Docks");

            AddSlot("CP_04_CargoDrift", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint04X, Checkpoint04Z, -35f, 2.6f, 3.0f, 2.6f, solid: true,
                FendaDestrocosInteractKind.Checkpoint, Checkpoint04CargoDriftId, 4.8f,
                "Ativar Checkpoint · Campo de Conteineres", "Activate Checkpoint · Drift Cargo Field");

            AddSlot("CP_05_SpineCore", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint05X, Checkpoint05Z, 12f, 2.6f, 3.0f, 2.6f, solid: true,
                FendaDestrocosInteractKind.Checkpoint, Checkpoint05SpineCoreId, 4.8f,
                "Ativar Checkpoint · Espinha do Encouracado", "Activate Checkpoint · Battleship Spine");

            AddSlot("CP_02_SplitBridge", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint02X, Checkpoint02Z, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                FendaDestrocosInteractKind.Checkpoint, FendaDestrocosIds.Checkpoint02SplitBridge, 4.8f,
                "Ativar Checkpoint · Passarela de Vex", "Activate Checkpoint · Vex Catwalk");

            AddSlot("CP_03_CruiserLock", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint03X, Checkpoint03Z, -45f, 2.6f, 3.0f, 2.6f, solid: true,
                FendaDestrocosInteractKind.Checkpoint, FendaDestrocosIds.Checkpoint03CruiserLock, 4.8f,
                "Ativar Checkpoint · Eclusa do Cruzador", "Activate Checkpoint · Cruiser Airlock");

            AddSlot("Beacon_MothershipExtract", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_extraction_pad", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ExtractionX, ExtractionZ, 35f, 3.4f, 4.6f, 3.4f, solid: true,
                FendaDestrocosInteractKind.MothershipExtractionPad, "extract_mothership", 5.6f,
                "Retornar a Nave-Mae Planetaria (Ato VIII)", "Return to Planetary Mothership (Act VIII)");

            AddSlot("NPC_KieranAshvale", FendaDestrocosAssetCategory.Npc,
                "NPCs/npc_fenda_kieran_ashvale", "Models/Characters/Legendaries/Legendary_07_KieranAshvale",
                KieranNpcX, KieranNpcZ, -71f, 1.0f, 1.88f, 1.0f, solid: false,
                FendaDestrocosInteractKind.KieranCompanion, FendaDestrocosIds.KieranHeroKey, 5.0f,
                "Conversar com Kieran Ashvale (Mercenario Dimensional)", "Speak with Kieran Ashvale (Dimensional Mercenary)");

            AddSlot("NPC_PilotVex", FendaDestrocosAssetCategory.Npc,
                "NPCs/npc_fenda_pilot_vex", "Models/KharDun/npc_koor_scavenger_b",
                VexNpcX, VexNpcZ, 118f, 1.1f, 1.82f, 1.1f, solid: false,
                FendaDestrocosInteractKind.VexDilemma, FendaDestrocosIds.VexNpcId, 5.6f,
                "Socorrer Piloto-Batedora Vex · Dilema Moral", "Aid Scout Pilot Vex · Moral Dilemma");

            // Comutador de Plano A / B + 3 Farois de Salto no Cinturao NO/Norte
            AddSlot("Enigma_PlaneShifter", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_plane_shifter", "Models/Stage01Props/base_warp_crucible",
                -112f, 286f, 25f, 3.6f, 3.8f, 3.6f, solid: true,
                FendaDestrocosInteractKind.PlaneRiftShifter, "plane_rift_shifter", 5.6f,
                "Alternar Plano A (Cascos) / Plano B (Eco)", "Shift Plane A (Hulls) / Plane B (Echo)");

            AddSlot("Enigma_BeaconAlpha", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_beacon_alpha", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                -168f, 250f, 30f, 3.2f, 4.8f, 3.2f, solid: true,
                FendaDestrocosInteractKind.RealityBeaconAlpha, "beacon_alpha", 5.2f,
                "Ancorar Farol Alfa (Plano A · Cascos)", "Anchor Beacon Alpha (Plane A · Hulls)");

            AddSlot("Enigma_BeaconBeta", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_beacon_beta", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                -48f, 265f, -90f, 3.2f, 4.8f, 3.2f, solid: true,
                FendaDestrocosInteractKind.RealityBeaconBeta, "beacon_beta", 5.2f,
                "Ancorar Farol Beta (Plano B · Eco Dimensional)", "Anchor Beacon Beta (Plane B · Echo)");

            AddSlot("Enigma_BeaconGamma", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_beacon_gamma", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                -108f, 348f, 180f, 3.2f, 4.8f, 3.2f, solid: true,
                FendaDestrocosInteractKind.RealityBeaconGamma, "beacon_gamma", 5.2f,
                "Ancorar Farol Gama (Fechar Circuito · Plano A)", "Anchor Beacon Gamma (Close Loop · Plane A)");

            AddSlot("Relay_HullRepair", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_repair_relay", "Models/Hangar/Props/hangar_forge_console",
                -355f, -24f, 65f, 3.4f, 2.8f, 2.8f, solid: true,
                FendaDestrocosInteractKind.RepairRelayFountain, "repair_relay_07b", 5.0f,
                "Estacao de Reparo do Rebocador (100% HP/MP)", "Tugboat Repair Relay (100% HP/MP)");

            AddSlot("Gate_CruiserAirlock", FendaDestrocosAssetCategory.Interactive,
                "Architecture/arch_fenda_cruiser_airlock", "Models/Hangar/Props/hangar_blast_door",
                AirlockGateX, AirlockGateZ, -66f, 15.0f, 10.0f, 3.6f, solid: true,
                FendaDestrocosInteractKind.CruiserAirlockGate, "gate_cruiser_airlock", 8.2f,
                "Destravar Eclusa do Cruzador Sombrio", "Unlock Dark Cruiser Airlock");

            AddSlot("Console_EclipseMap", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_eclipse_map_console", "Models/Hangar/Props/hangar_tactical_desk",
                EclipseMapConsoleX, EclipseMapConsoleZ, -135f, 3.4f, 2.6f, 2.6f, solid: true,
                FendaDestrocosInteractKind.EclipseMapConsole, FendaDestrocosIds.EclipseMapRelicId, 5.6f,
                "Recolher Mapa do Santuario do Eclipse", "Claim Sanctuary of Eclipse Map");

            AddSlot("Chest_01_HullCache", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_chest", "Models/KharDun/treasure_chest_anu",
                -328f, -328f, -40f, 2.0f, 1.5f, 1.6f, solid: true,
                FendaDestrocosInteractKind.TreasureChest, FendaDestrocosIds.Chest01HullCache, 4.0f,
                "Abrir Bau dos Cascos Partidos", "Open Shattered Hull Cache");

            AddSlot("Chest_02_TugLocker", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_chest", "Models/KharDun/treasure_chest_anu",
                -382f, -10f, 55f, 2.0f, 1.5f, 1.6f, solid: true,
                FendaDestrocosInteractKind.TreasureChest, FendaDestrocosIds.Chest02TugLocker, 4.0f,
                "Abrir Armario do Rebocador", "Open Tugboat Locker");

            AddSlot("SuperChest_03_CruiserVault", FendaDestrocosAssetCategory.Interactive,
                "Props/prop_fenda_super_chest", "Models/KharDun/super_treasure_chest_anu",
                226f, 258f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                FendaDestrocosInteractKind.SuperChest, FendaDestrocosIds.SuperChest03CruiserVault, 4.4f,
                "Abrir Super Bau do Cofre do Cruzador", "Open Dark Cruiser Vault Super Chest");

            // =========================================================================
            // 2. NAVEGACAO MONUMENTAL, FRAGATAS INCLINADAS & CRUZADOR NEGRO (nucleo interno em mapa 2000m)
            // =========================================================================
            AddSlot("Landmark_DarkCruiser_Colossus", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/ship_dark_cruiser_stern", "Models/AureaNexo/Ships/ship_imperial_merchant_frigate",
                432f, 432f, -135f, 92f, 56f, 148f, solid: false,
                yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(432f, 432f) - 4.5f);

            AddSlot("Wreck_CrashedHull_SW", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_hull_sw", "Models/KharDun/crashed_ship_anu",
                -468f, -296f, 34f, 42f, 26f, 32f, solid: false,
                yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(-468f, -296f) - 2.5f);
            AddSlot("Wreck_Frigate_South_W", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_frigate_sw", "Models/AureaNexo/Ships/ship_imperial_cargo_freighter",
                -152f, -432f, 18f, 46f, 22f, 30f, solid: false,
                yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(-152f, -432f) - 2.5f);
            AddSlot("Wreck_Frigate_South_E", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_hull_se", "Models/AureaNexo/Ships/ship_imperial_merchant_frigate",
                85f, -425f, -24f, 52f, 24f, 32f, solid: false,
                yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(85f, -425f) - 2.5f);
            AddSlot("Wreck_Cargo_SE_Outer", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_cargo_se", "Models/AureaNexo/Ships/ship_imperial_cargo_freighter",
                432f, -280f, -110f, 48f, 24f, 30f, solid: false,
                yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(432f, -280f) - 2.5f);
            AddSlot("Wreck_Tugboat_Vex", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_vex_tug", "Models/Hangar/Props/hangar_starfighter_light",
                -392f, 56f, 72f, 14f, 6.2f, 12f, solid: true);
            AddSlot("Wreck_Fighter_Spine_W", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_fighter_01", "Models/Hangar/Props/hangar_starfighter_light",
                -68f, -34f, 48f, 12f, 5.0f, 10f, solid: true);
            AddSlot("Wreck_Fighter_Spine_E", FendaDestrocosAssetCategory.Wreckage,
                "Wreckage/wreck_fighter_02", "Models/Hangar/Props/hangar_starfighter_light",
                70f, 28f, -64f, 12f, 5.0f, 10f, solid: true);

            // Portais sobre as pontes magneticas
            AddSlot("BridgeArch_Docks_E", FendaDestrocosAssetCategory.Bridge,
                "Architecture/arch_fenda_portal", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                -240f, -348f, 92f, 18f, 12f, 5f);
            AddSlot("BridgeArch_Cargo_NW", FendaDestrocosAssetCategory.Bridge,
                "Architecture/arch_fenda_portal", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                172f, -118f, -55f, 18f, 12f, 5f);
            AddSlot("BridgeArch_Spine_W", FendaDestrocosAssetCategory.Bridge,
                "Architecture/arch_fenda_portal", "Models/AureaNexo/Architecture/door_imperial_double_gate",
                -172f, 16f, 84f, 20f, 13f, 5f);
            AddSlot("BridgeArch_Belt_E", FendaDestrocosAssetCategory.Bridge,
                "Architecture/arch_fenda_portal", "Models/AureaNexo/Architecture/door_imperial_double_gate",
                94f, 292f, 90f, 20f, 13f, 5f);

            // Maquinario da Ponte de Comando do Cruzador Negro (Arena 340,340)
            AddSlot("CruiserCrane_NW", FendaDestrocosAssetCategory.Machinery,
                "Machinery/cruiser_gantry_w", "Models/Hangar/Props/hangar_gantry_crane",
                298f, 368f, 45f, 14f, 17f, 10f, solid: true);
            AddSlot("CruiserCrane_SE", FendaDestrocosAssetCategory.Machinery,
                "Machinery/cruiser_gantry_e", "Models/Hangar/Props/hangar_gantry_crane",
                372f, 296f, -135f, 14f, 17f, 10f, solid: true);
            AddSlot("CruiserForge_N", FendaDestrocosAssetCategory.Machinery,
                "Machinery/cruiser_core_nw", "Models/Hangar/Props/hangar_ship_forge",
                326f, 384f, 20f, 8.5f, 7.5f, 8.5f, solid: true);
            AddSlot("CruiserForge_E", FendaDestrocosAssetCategory.Machinery,
                "Machinery/cruiser_core_ne", "Models/Hangar/Props/hangar_ship_forge",
                384f, 326f, -70f, 8.5f, 7.5f, 8.5f, solid: true);
            AddSlot("CruiserArm_W", FendaDestrocosAssetCategory.Machinery,
                "Machinery/cruiser_robot_arm_w", "Models/Hangar/Props/hangar_robot_arms",
                292f, 324f, 65f, 7.5f, 8.5f, 6.5f, solid: true);
            AddSlot("CruiserArm_S", FendaDestrocosAssetCategory.Machinery,
                "Machinery/cruiser_robot_arm_e", "Models/Hangar/Props/hangar_robot_arms",
                336f, 290f, 0f, 7.5f, 8.5f, 6.5f, solid: true);
            AddSlot("CruiserPipes_W", FendaDestrocosAssetCategory.Architecture,
                "Architecture/cruiser_pipes_w", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                172f, 266f, 45f, 15f, 8.5f, 3.6f, solid: true);
            AddSlot("CruiserPipes_E", FendaDestrocosAssetCategory.Architecture,
                "Architecture/cruiser_pipes_e", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                238f, 336f, -135f, 15f, 8.5f, 3.6f, solid: true);

            // Destrocos espaciais, conteineres a deriva e minas de singularidade
            float[,] debrisCoords =
            {
                { -330f, -402f, 15f }, { -436f, -356f, -30f }, { -128f, -296f, 65f }, { 14f, -396f, -55f },
                { 258f, -298f, 110f }, { 378f, -192f, -125f }, { 354f, -310f, 40f }, { 246f, -198f, -20f },
                { -82f, 62f, 70f }, { 82f, -52f, -15f }, { -392f, -12f, -60f }, { -278f, 92f, 20f },
                { -196f, 338f, 145f }, { -32f, 344f, 130f }, { -218f, 224f, 12f }, { 166f, 316f, -45f }
            };
            for (int i = 0; i < debrisCoords.GetLength(0); i++)
            {
                string fb = (i % 3 == 0) ? "Models/KharDun/wreckage_debris_03"
                    : ((i % 3 == 1) ? "Models/KharDun/wreckage_debris_04" : "Models/AureaNexo/Tech/tech_crystal_energy_cargo_container");
                AddSlot($"Wreck_HullDebris_{i + 1:00}", FendaDestrocosAssetCategory.Wreckage,
                    "Wreckage/prop_debris", fb,
                    debrisCoords[i, 0], debrisCoords[i, 1], debrisCoords[i, 2],
                    8.4f, 5.8f + (i % 3) * 1.4f, 7.2f, solid: true);
            }

            float[,] crateCoords =
            {
                { -362f, -384f, 10f }, { -332f, -312f, -20f }, { 318f, -276f, 40f }, { 366f, -242f, -30f },
                { 282f, -206f, 80f }, { -28f, -42f, -45f }, { 38f, 46f, 25f }, { -328f, -16f, -25f },
                { -376f, 18f, 60f }, { -142f, 294f, -10f }, { -74f, 318f, 35f }, { 196f, 314f, -25f }
            };
            for (int i = 0; i < crateCoords.GetLength(0); i++)
            {
                string fb = (i % 2 == 0) ? "Models/Hangar/Props/hangar_cargo_crate" : "Models/Hangar/Props/hangar_power_cart";
                AddSlot($"Prop_Cargo_{i + 1:00}", FendaDestrocosAssetCategory.Prop,
                    "Props/prop_cargo", fb,
                    crateCoords[i, 0], crateCoords[i, 1], crateCoords[i, 2],
                    3.8f, 2.8f, 3.2f, solid: true);
            }

            float[,] singularityCoords =
            {
                { -260f, -140f, 12f }, { 180f, -40f, -18f }, { -240f, 390f, 45f },
                { 240f, 420f, -45f }, { 440f, 180f, 32f }, { -430f, 190f, -28f }
            };
            for (int i = 0; i < singularityCoords.GetLength(0); i++)
            {
                float px = singularityCoords[i, 0];
                float pz = singularityCoords[i, 1];
                AddSlot($"Prop_SingularityPylon_{i + 1:00}", FendaDestrocosAssetCategory.Prop,
                    "Props/prop_singularity_mine", "Models/Stage01Props/base_singularity_mine",
                    px, pz, singularityCoords[i, 2],
                    16f, 20f, 16f, solid: false,
                    yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(px, pz) - 1.8f);
            }

            float[,] holoCoords =
            {
                { -332f, -354f, 0f }, { -58f, -310f, 0f }, { 274f, -238f, 45f },
                { -22f, 22f, -45f }, { -312f, 28f, 30f }, { -126f, 268f, 15f }
            };
            for (int i = 0; i < holoCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_HoloRelay_{i + 1:00}", FendaDestrocosAssetCategory.Prop,
                    "Props/prop_holo_pillar", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                    holoCoords[i, 0], holoCoords[i, 1], holoCoords[i, 2],
                    2.6f, 4.6f, 2.6f, solid: true);
            }

            float[,] rockCoords =
            {
                { -440f, -210f, 22f }, { -210f, -440f, -35f }, { 190f, -420f, 80f },
                { 450f, -60f, -80f }, { 420f, 120f, 40f }, { -430f, -80f, -55f },
                { -360f, 280f, 15f }, { 60f, 420f, -25f }
            };
            for (int i = 0; i < rockCoords.GetLength(0); i++)
            {
                float rx = rockCoords[i, 0];
                float rz = rockCoords[i, 1];
                AddSlot($"Rock_AsteroidBlock_{i + 1:00}", FendaDestrocosAssetCategory.Prop,
                    "Props/prop_asteroid", "Models/KharDun/prop_fissured_cliff_block",
                    rx, rz, rockCoords[i, 2],
                    24f, 28f, 24f, solid: false,
                    yOverride: FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(rx, rz) - 3.5f);
            }

            return list;
        }

        public static List<FendaDestrocosEnemySpawnSpec> GetEnemySpawns()
        {
            const string mRaider = "Models/Monsters/monster_void_beetle";
            const string mHunter = "Models/Monsters/monster_rift_reaper";
            const string mEye = "Models/Monsters/monster_abyssal_eye";
            const string mIron = "Models/Monsters/monster_iron_general";
            const string mDragon = "Models/Monsters/monster_mechanical_dragon";
            string dropRaider = $"{FendaDestrocosIds.DropInModelsRoot}/Monsters/monster_fenda_hull_raider";
            string dropHunter = $"{FendaDestrocosIds.DropInModelsRoot}/Monsters/monster_fenda_rift_hunter";

            return new List<FendaDestrocosEnemySpawnSpec>(26)
            {
                // --- Docas & Cemiterio de Fragatas (SW -> S, 5 spawns, Lv. 76-77) ---
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_01", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Saqueador de Cascos", DisplayNameEn = "Hull Raider", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 76, PosX = -152f, PosZ = -342f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.0f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_02", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Cacador da Fenda", DisplayNameEn = "Rift Hunter", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 76, PosX = -98f, PosZ = -352f, PatrolRadius = 8f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.25f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_03", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Corsario da Gravidade Zero", DisplayNameEn = "Zero-G Raider", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 77, PosX = -46f, PosZ = -318f, PatrolRadius = 9f, DropInModelPath = dropRaider, FallbackModelPath = mEye, VisualHeightMeters = 2.1f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_04", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Cacador de Fragata", DisplayNameEn = "Frigate Hunter", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 77, PosX = 8f, PosZ = -356f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.25f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_05", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Saqueador da Ponte Sul", DisplayNameEn = "South Bridge Raider", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 77, PosX = 112f, PosZ = -304f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.05f },

                // --- Campo de Conteineres a Deriva (SE, 5 spawns, Lv. 77-79) ---
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_06", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Pirata de Conteiner", DisplayNameEn = "Freight Pirate", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 78, PosX = 248f, PosZ = -268f, PatrolRadius = 9f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.05f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_07", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Vigia de Carga Magnetica", DisplayNameEn = "Mag-Cargo Stalker", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 78, PosX = 336f, PosZ = -278f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.25f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_08", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Saqueador do Deposito SE", DisplayNameEn = "SE Depot Raider", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 78, PosX = 358f, PosZ = -210f, PatrolRadius = 9f, DropInModelPath = dropRaider, FallbackModelPath = mEye, VisualHeightMeters = 2.15f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_09", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Predador da Ilha de Carga", DisplayNameEn = "Cargo-Island Predator", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 79, PosX = 292f, PosZ = -182f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.3f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_10", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Batedor do Viaduto SE", DisplayNameEn = "SE Viaduct Scout", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 79, PosX = 162f, PosZ = -112f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.1f },

                // --- Espinha Dorsal do Encouracado Partido (Centro, 4 spawns, Lv. 78-80) ---
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_11", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Cacador do Vazio Partido", DisplayNameEn = "Split-Void Hunter", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 78, PosX = -46f, PosZ = -26f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.25f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_12", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Batedor do Cruzador Sombrio", DisplayNameEn = "Dark Cruiser Scout", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 79, PosX = 52f, PosZ = -28f, PatrolRadius = 9f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.15f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_13", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Sentinela da Quilha Central", DisplayNameEn = "Central Keel Sentinel", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 79, PosX = -22f, PosZ = 56f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mEye, VisualHeightMeters = 2.25f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_14", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Artifice do Casco Partido", DisplayNameEn = "Split-Hull Raider", Zone = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos, Level = 80, PosX = 48f, PosZ = 52f, PatrolRadius = 9f, DropInModelPath = dropRaider, FallbackModelPath = mIron, VisualHeightMeters = 2.25f },

                // --- Passarela do Abismo da Piloto Vex (Oeste, 4 spawns, Lv. 78-80) ---
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_15", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Abordador da Passarela", DisplayNameEn = "Catwalk Boarder", Zone = FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo, Level = 78, PosX = -182f, PosZ = 16f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.1f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_16", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Ceifador de Rebocador", DisplayNameEn = "Tugboat Reaper", Zone = FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo, Level = 79, PosX = -298f, PosZ = -34f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.3f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_17", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Observador de Singularidade", DisplayNameEn = "Singularity Watcher", Zone = FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo, Level = 80, PosX = -324f, PosZ = 82f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mEye, VisualHeightMeters = 2.25f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_18", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Emboscador da Curva Oeste", DisplayNameEn = "West Curve Ambusher", Zone = FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo, Level = 80, PosX = -246f, PosZ = 168f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.15f },

                // --- Cinturao das 3 Ancoras de Realidade (NO/N, 4 mobs + 1 Mini-Boss, Lv. 79-81) ---
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_19", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Eco Predador Plano A", DisplayNameEn = "Plane-A Echo Hunter", Zone = FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida, Level = 79, PosX = -194f, PosZ = 278f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.3f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_20", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Saqueador de Eco", DisplayNameEn = "Echo Hull Raider", Zone = FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida, Level = 80, PosX = -68f, PosZ = 236f, PatrolRadius = 9f, DropInModelPath = dropRaider, FallbackModelPath = mRaider, VisualHeightMeters = 2.2f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_21", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Espectro do Farol Beta", DisplayNameEn = "Beta Beacon Wraith", Zone = FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida, Level = 80, PosX = -22f, PosZ = 312f, PatrolRadius = 9f, DropInModelPath = dropHunter, FallbackModelPath = mEye, VisualHeightMeters = 2.3f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_22", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Guarda da Ponte do Cruzador", DisplayNameEn = "Cruiser Viaduct Guard", Zone = FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida, Level = 81, PosX = 88f, PosZ = 294f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mIron, VisualHeightMeters = 2.35f },
                new FendaDestrocosEnemySpawnSpec
                {
                    SpawnId = "fenda_miniboss_rift_warden", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId,
                    DisplayNamePt = "Carcereiro da Fenda Partida", DisplayNameEn = "Warden of the Split Rift",
                    Zone = FendaDestrocosZoneId.Zone07c_EcosDaRealidadePartida, Level = 81,
                    IsMiniBoss = true,
                    PosX = -125f, PosZ = 318f, PatrolRadius = 7f,
                    DropInModelPath = $"{FendaDestrocosIds.DropInModelsRoot}/Bosses/boss_fenda_rift_warden",
                    FallbackModelPath = mDragon, VisualHeightMeters = 3.65f
                },

                // --- Antecamara & Ponte de Comando do Cruzador Negro (NE, 2 mobs + Chefe Final, Lv. 81-82) ---
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_23", SpeciesId = FendaDestrocosIds.HullRaiderSpeciesId, DisplayNamePt = "Guarda da Eclusa Sombria", DisplayNameEn = "Dark Airlock Guard", Zone = FendaDestrocosZoneId.Zone07d_CruzadorSombrio, Level = 81, PosX = 188f, PosZ = 312f, PatrolRadius = 8f, DropInModelPath = dropRaider, FallbackModelPath = mIron, VisualHeightMeters = 2.35f },
                new FendaDestrocosEnemySpawnSpec { SpawnId = "fenda_mob_24", SpeciesId = FendaDestrocosIds.RiftHunterSpeciesId, DisplayNamePt = "Atirador de Singularidade", DisplayNameEn = "Singularity Striker", Zone = FendaDestrocosZoneId.Zone07d_CruzadorSombrio, Level = 81, PosX = 228f, PosZ = 304f, PatrolRadius = 8f, DropInModelPath = dropHunter, FallbackModelPath = mHunter, VisualHeightMeters = 2.35f },
                new FendaDestrocosEnemySpawnSpec
                {
                    SpawnId = "fenda_boss_dark_cruiser_commander", SpeciesId = FendaDestrocosIds.DarkCruiserCommanderBossId,
                    DisplayNamePt = "Comandante do Cruzador Sombrio", DisplayNameEn = "Dark Cruiser Commander",
                    Zone = FendaDestrocosZoneId.Zone07d_CruzadorSombrio, Level = 82,
                    IsFinalBoss = true,
                    PosX = 346f, PosZ = 346f, PatrolRadius = 10f,
                    DropInModelPath = $"{FendaDestrocosIds.DropInModelsRoot}/Bosses/boss_fenda_dark_cruiser_commander",
                    FallbackModelPath = mIron, VisualHeightMeters = 4.25f
                }
            };
        }

        private static bool InCircle(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return (dx * dx + dz * dz) <= (r * r);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
