using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.MarDeNevoa
{
    public enum MarDeNevoaZoneId
    {
        Zone09a_ProaMareSemMapa = 0,
        Zone09b_PassarelasTempestadeIonica = 1,
        Zone09c_ConsoleSextanteGravitacional = 2,
        Zone09d_ConvesEncouracadoImperial = 3
    }

    public enum MarDeNevoaAssetCategory
    {
        Architecture = 0,
        Bridge = 1,
        ShipDeck = 2,
        Machinery = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum MarDeNevoaInteractKind
    {
        None = 0,
        Checkpoint = 1,
        DarianCompanion = 2,
        SextantCurrentAlpha = 3,
        SextantCurrentBeta = 4,
        SextantCurrentGamma = 5,
        EclipseMaskConsole = 6,
        ConvoyDilemma = 7,
        TreasureChest = 8,
        SuperChest = 9,
        LivingSextantAltar = 10,
        MothershipExtractionPad = 11
    }

    public sealed class MarDeNevoaAssetSlotSpec
    {
        public string SlotId;
        public MarDeNevoaAssetCategory Category;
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
        public MarDeNevoaInteractKind InteractKind = MarDeNevoaInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != MarDeNevoaInteractKind.None;
    }

    public sealed class MarDeNevoaEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public MarDeNevoaZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsHordeReinforcement;
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    public readonly struct IonicStormHazardZone
    {
        public readonly string ZoneId;
        public readonly float CenterX;
        public readonly float CenterZ;
        public readonly float Radius;
        public readonly float CycleSeconds;
        public readonly float PhaseOffsetSeconds;
        public readonly float WarningSeconds;
        public readonly float StrikeSeconds;

        public IonicStormHazardZone(
            string zoneId,
            float centerX,
            float centerZ,
            float radius,
            float cycleSeconds,
            float phaseOffsetSeconds,
            float warningSeconds,
            float strikeSeconds)
        {
            ZoneId = zoneId;
            CenterX = centerX;
            CenterZ = centerZ;
            Radius = radius;
            CycleSeconds = cycleSeconds;
            PhaseOffsetSeconds = phaseOffsetSeconds;
            WarningSeconds = warningSeconds;
            StrikeSeconds = strikeSeconds;
        }

        /// <summary>0 = seguro, 1 = aviso de raio/EMP, 2 = descarga ativa.</summary>
        public int EvaluateState(float timeSeconds)
        {
            float cycle = Math.Max(2f, CycleSeconds);
            float t = (timeSeconds + PhaseOffsetSeconds) % cycle;
            if (t < 0f) t += cycle;
            if (t < WarningSeconds) return 1;
            if (t < WarningSeconds + StrikeSeconds) return 2;
            return 0;
        }
    }

    /// <summary>
    /// Planta analitica 100% C# puro (zero UnityEngine) da <b>9a Fase - Capitulo IX: Mar de Nevoa Omega</b> (2000m x 2000m):
    /// Grande Teatro Aeronaval (<see cref="OpenWorldTopologyKind.ParallelArmadaConvoyReefs"/>):
    /// - Proa da Mare-Sem-Mapa (SO, DefaultSpawn = (-360, -320), Darian Locke 9/9, cp_nevoa_01_proa);
    /// - 3 Conveses Paralelos de Cargueiros Civis dos 180 Refugiados ligados por pontes aereas (Oeste/Centro-Oeste);
    /// - Recifes Flutuantes de Sal Ionico (Sul/Sudeste);
    /// - Farol do Sextante no Olho da Tempestade (Centro (20, 20), enigma gravitacional e Manto de Eclipse);
    /// - Cemiterio de Turbinas / Ilhas-Turbina Partidas (Leste);
    /// - Flanco dos Corsarios da Nevoa (NO);
    /// - Casco Colossal do Encouracado Imperial ao Norte (ArenaCenter = (180, 340), ArenaRadius = 56m);
    /// - Anel Externo dos Recifes do Comboio (esculpido em R = 460..920m, plataforma navegavel em R = 600..920m),
    ///   4 passarelas/pieres cardeais largos (N/S/L/O) ate ±980m e borda de arquipelago nebuloso (R = 940..1000m).
    /// Todos os FallbackResourcePath reutilizam exclusivamente assets reais ja existentes em Game/Assets/Resources/.
    /// </summary>
    public static class MarDeNevoaWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.ParallelArmadaConvoyReefs;
        public const float HalfExtentMeters = 1000f; // -1000m .. +1000m (2000m x 2000m)
        public const float DefaultSpawnX = -360f;
        public const float DefaultSpawnZ = -320f;
        public const float LighthouseCenterX = 20f;
        public const float LighthouseCenterZ = 20f;
        public const float LighthouseRadius = 88f;
        public const float ArenaCenterX = 180f;
        public const float ArenaCenterZ = 340f;
        public const float ArenaRadius = 56f;
        public const string DropInModelsRoot = "Models/MarDeNevoa";

        // Anel Externo dos Recifes do Comboio (2000x2000m) + 4 pieres cardeais + borda de arquipelago nebuloso
        public const float OuterReefRingInnerRadius = 460f;
        public const float OuterReefRingWalkableInnerRadius = 600f;
        public const float OuterReefRingOuterRadius = 920f;
        public const float OuterReefRingBaseY = 1.6f;
        public const float OuterCausewayHalfWidth = 26f;
        public const float OuterCausewayOuterExtent = 980f;
        public const float NorthCausewayCenterX = 20f;
        public const float SouthCausewayCenterX = 0f;
        public const float WestCausewayCenterZ = 0f;
        public const float EastCausewayCenterZ = 0f;
        public const float ArchipelagoRimInnerRadius = 940f;
        public const float ArchipelagoRimOuterRadius = 1000f;

        // 5 Checkpoints oficiais (preserva os 2 IDs canonicos + 3 novos para Fast-Travel [M])
        public const string Checkpoint03Freighters = "cp_nevoa_03_freighters";
        public const string Checkpoint04SaltReefs = "cp_nevoa_04_reefs";
        public const string Checkpoint05Turbines = "cp_nevoa_05_turbines";
        public const float Checkpoint02X = -18f;
        public const float Checkpoint02Z = -12f;

        public static string GetZoneDisplayName(MarDeNevoaZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case MarDeNevoaZoneId.Zone09a_ProaMareSemMapa:
                    return english ? "09a · Bow of the Unmapped Tide" : "09a · Proa da Mare-Sem-Mapa";
                case MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica:
                    return english ? "09b · Armada Reefs & Boarding Bridges" : "09b · Recifes da Armada e Passarelas";
                case MarDeNevoaZoneId.Zone09c_ConsoleSextanteGravitacional:
                    return english ? "09c · Eye of the Storm Sextant Lighthouse" : "09c · Farol do Olho da Tempestade";
                case MarDeNevoaZoneId.Zone09d_ConvesEncouracadoImperial:
                    return english ? "09d · Imperial Dreadnought Deck" : "09d · Conves do Encouracado Imperial";
                default:
                    return english ? "Omega Mist Sea" : "Mar de Nevoa Omega";
            }
        }

        public static MarDeNevoaZoneId ClassifyZone(float x, float z)
        {
            if (x <= -140f && z <= -150f) return MarDeNevoaZoneId.Zone09a_ProaMareSemMapa;
            if (z <= -100f || x <= -110f || x >= 190f) return MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica;
            if (z <= 190f) return MarDeNevoaZoneId.Zone09c_ConsoleSextanteGravitacional;
            return MarDeNevoaZoneId.Zone09d_ConvesEncouracadoImperial;
        }

        public static IReadOnlyList<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new[]
            {
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_proa_mare",
                    NamePt = "Proa da Mare-Sem-Mapa",
                    NameEn = "Bow of the Unmapped Tide",
                    SubtitlePt = "Nau capitania corsaria sob chuva ionica branda",
                    SubtitleEn = "Corsair flagship deck beneath light ionic rain",
                    CenterX = -350f, CenterZ = -310f, RadiusX = 95f, RadiusZ = 100f, PrimaryElevationY = 0f,
                    MinLevel = 86, MaxLevel = 86, EnvironmentEffect = HabitatEnvironmentEffect.None,
                    FogTintRgb = new HabitatRgb(0.10f, 0.20f, 0.30f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.36f, 0.44f),
                    LightTintRgb = new HabitatRgb(0.46f, 0.80f, 1.00f),
                    NativeSpeciesIds = new[] { "eclipse_hollow_knight" },
                    ExplorerXpReward = 450, ExplorerDustReward = 35, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_cargueiros_refugiados",
                    NamePt = "Cargueiros dos 180 Refugiados",
                    NameEn = "Freighters of the 180 Refugees",
                    SubtitlePt = "Tres conveses paralelos ligados por pontes aereas",
                    SubtitleEn = "Three parallel cargo decks linked by sky-bridges",
                    CenterX = -250f, CenterZ = 10f, RadiusX = 140f, RadiusZ = 155f, PrimaryElevationY = 2f,
                    MinLevel = 86, MaxLevel = 88, EnvironmentEffect = HabitatEnvironmentEffect.IonicStormSquall,
                    FogTintRgb = new HabitatRgb(0.12f, 0.22f, 0.34f),
                    GroundTintRgb = new HabitatRgb(0.32f, 0.38f, 0.48f),
                    LightTintRgb = new HabitatRgb(0.60f, 0.86f, 1.00f),
                    NativeSpeciesIds = new[] { "eclipse_hollow_knight", "eclipse_shadow_inquisitor" },
                    ExplorerXpReward = 650, ExplorerDustReward = 55, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_recifes_sal",
                    NamePt = "Recifes de Sal Ionico",
                    NameEn = "Ionic Salt Reefs",
                    SubtitlePt = "Atóis flutuantes de sal cristalino ao sul da frota",
                    SubtitleEn = "Floating crystalline salt atolls south of the fleet",
                    CenterX = 70f, CenterZ = -310f, RadiusX = 240f, RadiusZ = 110f, PrimaryElevationY = 1.4f,
                    MinLevel = 87, MaxLevel = 89, EnvironmentEffect = HabitatEnvironmentEffect.IonicStormSquall,
                    FogTintRgb = new HabitatRgb(0.14f, 0.28f, 0.38f),
                    GroundTintRgb = new HabitatRgb(0.44f, 0.62f, 0.72f),
                    LightTintRgb = new HabitatRgb(0.56f, 0.94f, 1.00f),
                    NativeSpeciesIds = new[] { "anu_omega_sentinel", "eclipse_shadow_inquisitor" },
                    ExplorerXpReward = 600, ExplorerDustReward = 50, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_farol_olho",
                    NamePt = "Farol do Olho da Tempestade",
                    NameEn = "Eye of the Storm Lighthouse",
                    SubtitlePt = "Calma barometrica em torno do Sextante Gravitacional",
                    SubtitleEn = "Barometric calm surrounding the Gravity Sextant",
                    CenterX = LighthouseCenterX, CenterZ = LighthouseCenterZ, RadiusX = 110f, RadiusZ = 110f, PrimaryElevationY = 4f,
                    MinLevel = 87, MaxLevel = 89, EnvironmentEffect = HabitatEnvironmentEffect.PenumbraHarmony,
                    FogTintRgb = new HabitatRgb(0.18f, 0.24f, 0.32f),
                    GroundTintRgb = new HabitatRgb(0.50f, 0.48f, 0.40f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.84f, 0.46f),
                    NativeSpeciesIds = new[] { "anu_omega_sentinel" },
                    ExplorerXpReward = 750, ExplorerDustReward = 65, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_cemiterio_turbinas",
                    NamePt = "Cemiterio de Turbinas",
                    NameEn = "Turbine Graveyard",
                    SubtitlePt = "Ilhas-turbina partidas com arcos eletricos residuais",
                    SubtitleEn = "Shattered turbine isles humming with residual arcs",
                    CenterX = 310f, CenterZ = 10f, RadiusX = 125f, RadiusZ = 140f, PrimaryElevationY = 3f,
                    MinLevel = 89, MaxLevel = 90, EnvironmentEffect = HabitatEnvironmentEffect.IonicStormSquall,
                    FogTintRgb = new HabitatRgb(0.09f, 0.18f, 0.30f),
                    GroundTintRgb = new HabitatRgb(0.24f, 0.30f, 0.38f),
                    LightTintRgb = new HabitatRgb(0.42f, 0.88f, 1.00f),
                    NativeSpeciesIds = new[] { "anu_omega_sentinel", "eclipse_hollow_knight" },
                    ExplorerXpReward = 700, ExplorerDustReward = 60, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_flanco_corsarios",
                    NamePt = "Flanco dos Corsarios da Nevoa",
                    NameEn = "Mist Corsairs Flank",
                    SubtitlePt = "Plataforma tatica de abordadores fora da nevoa pesada",
                    SubtitleEn = "Tactical boarder staging deck above the storm wall",
                    CenterX = -245f, CenterZ = 290f, RadiusX = 150f, RadiusZ = 105f, PrimaryElevationY = 3.2f,
                    MinLevel = 88, MaxLevel = 90, EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.11f, 0.17f, 0.28f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.32f, 0.44f),
                    LightTintRgb = new HabitatRgb(0.56f, 0.78f, 1.00f),
                    NativeSpeciesIds = new[] { "eclipse_hollow_knight", "eclipse_shadow_inquisitor" },
                    ExplorerXpReward = 750, ExplorerDustReward = 65, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "nevoa_encouracado_imperial",
                    NamePt = "Conves do Encouracado Imperial",
                    NameEn = "Imperial Dreadnought Deck",
                    SubtitlePt = "Casco colossal arconte no limite norte da tempestade",
                    SubtitleEn = "Colossal Archon dreadnought hull at the northern edge",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ, RadiusX = 140f, RadiusZ = 110f, PrimaryElevationY = 5f,
                    MinLevel = 91, MaxLevel = 92, EnvironmentEffect = HabitatEnvironmentEffect.IonicStormSquall,
                    FogTintRgb = new HabitatRgb(0.18f, 0.12f, 0.16f),
                    GroundTintRgb = new HabitatRgb(0.22f, 0.20f, 0.26f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.42f, 0.30f),
                    NativeSpeciesIds = new[] { MarDeNevoaIds.DreadnoughtCaptainBossId },
                    ExplorerXpReward = 950, ExplorerDustReward = 90, IsSafeSanctuary = false
                }
            };
        }

        public static IReadOnlyList<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new[]
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_nevoa_01_tide",
                    HabitatId = "nevoa_proa_mare",
                    PosX = -396f, PosZ = -345f,
                    TitlePt = "Carta Sem Margens da Mare-Sem-Mapa",
                    TitleEn = "Marginless Chart of the Unmapped Tide",
                    LoreTextPt = "A frota de Darian Locke nunca navegou por rotas oficiais: seguiu relampagos que revelavam correntes invisiveis.",
                    LoreTextEn = "Darian Locke's fleet never followed chartered lanes; it chased lightning that revealed invisible drift currents.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_nevoa_02_convoy",
                    HabitatId = "nevoa_cargueiros_refugiados",
                    PosX = -342f, PosZ = 105f,
                    TitlePt = "Manifesto dos 180 Passageiros",
                    TitleEn = "Manifest of the 180 Passengers",
                    LoreTextPt = "Tres cargueiros civis amarrados por cabos de aco aguardam um corredor seguro fora do bloqueio arconte.",
                    LoreTextEn = "Three civilian freighters bound by steel cables await a safe corridor past the Archon blockade.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_nevoa_03_salt",
                    HabitatId = "nevoa_recifes_sal",
                    PosX = -108f, PosZ = -342f,
                    TitlePt = "Anotacoes do Sal Magnetico",
                    TitleEn = "Notes on Magnetic Salt",
                    LoreTextPt = "Os recifes flutuantes acumulam sal ionizado pela tempestade e desviam radares imperiais por curtos segundos.",
                    LoreTextEn = "Floating salt reefs absorb storm ions and briefly scramble imperial targeting arrays.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_nevoa_04_lighthouse",
                    HabitatId = "nevoa_farol_olho",
                    PosX = 62f, PosZ = -26f,
                    TitlePt = "Cronica do Farol do Sextante",
                    TitleEn = "Chronicle of the Sextant Lighthouse",
                    LoreTextPt = "Quando as tres correntes ionicas convergem, o olho da tempestade se abre como uma janela para o Coracao de ANU.",
                    LoreTextEn = "When all three ionic currents align, the eye of the storm opens like a window toward the Heart of ANU.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_crystal_pillar"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_nevoa_05_turbines",
                    HabitatId = "nevoa_cemiterio_turbinas",
                    PosX = 355f, PosZ = 48f,
                    TitlePt = "Registro da Quarta Armada",
                    TitleEn = "Log of the Fourth Armada",
                    LoreTextPt = "Turbinas partidas ainda giram ao vento eletrico, guardando a memoria dos pilotos que romperam o primeiro cerco.",
                    LoreTextEn = "Broken turbines still spin in the electric gale, echoing the pilots who broke the first siege.",
                    FallbackModelPath = "Models/SpaceProps/space_mothership_checkpoint_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_nevoa_06_corsairs",
                    HabitatId = "nevoa_flanco_corsarios",
                    PosX = -295f, PosZ = 338f,
                    TitlePt = "Juramento dos Corsarios Livres",
                    TitleEn = "Oath of the Free Corsairs",
                    LoreTextPt = "Nenhuma bandeira compra o vento. O ultimo salto para o Encouracado exige coragem acima da cautela.",
                    LoreTextEn = "No banner buys the wind. The final leap onto the Dreadnought demands courage over caution.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                }
            };
        }

        public static IReadOnlyList<IonicStormHazardZone> GetIonicStormZones()
        {
            return new[]
            {
                new IonicStormHazardZone("emp_bow_gangway", -320f, -180f, 12.0f, 6.6f, 0.0f, 2.1f, 1.4f),
                new IonicStormHazardZone("emp_freighter_west_bridge", -290f, 22f, 11.5f, 6.0f, 1.2f, 2.0f, 1.3f),
                new IonicStormHazardZone("emp_freighter_east_bridge", -195f, -78f, 11.5f, 6.2f, 2.8f, 2.0f, 1.3f),
                new IonicStormHazardZone("emp_reef_west", -110f, -310f, 14.0f, 6.8f, 0.6f, 2.2f, 1.4f),
                new IonicStormHazardZone("emp_reef_east", 145f, -310f, 14.0f, 6.5f, 3.3f, 2.1f, 1.4f),
                new IonicStormHazardZone("emp_causeway_south", 20f, -155f, 12.5f, 6.4f, 4.1f, 2.0f, 1.3f),
                new IonicStormHazardZone("emp_turbine_center", 310f, 12f, 15.0f, 5.8f, 1.9f, 1.9f, 1.3f),
                new IonicStormHazardZone("emp_corsair_flank", -190f, 285f, 13.0f, 6.6f, 2.5f, 2.1f, 1.3f),
                new IonicStormHazardZone("emp_dreadnought_approach", 20f, 170f, 13.0f, 7.0f, 4.8f, 2.2f, 1.4f)
            };
        }

        public static bool IsPointInActiveIonicStrike(float x, float z, float timeSeconds, out string zoneId)
        {
            var zones = GetIonicStormZones();
            for (int i = 0; i < zones.Count; i++)
            {
                var hz = zones[i];
                if (InCircle(x, z, hz.CenterX, hz.CenterZ, hz.Radius) && hz.EvaluateState(timeSeconds) == 2)
                {
                    zoneId = hz.ZoneId;
                    return true;
                }
            }
            zoneId = "";
            return false;
        }

        public static bool IsStormAbyss(float x, float z)
        {
            SampleWalkableFloorY(x, z, out bool walkable);
            return !walkable;
        }

        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -14f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            // 1) SO - Nau capitania Mare-Sem-Mapa (Y = 0.0m)
            if (x >= -430f && x <= -270f && z >= -400f && z <= -220f)
                TryPlate(0.0f);

            // Gangway SO -> Cargueiros Oeste (Z [-224..-136], Y 0.0 -> 2.0m)
            if (x >= -360f && x <= -310f && z >= -224f && z <= -136f)
                TryPlate(Lerp(0.0f, 2.0f, Clamp01((z + 220f) / 80f)));

            // 2) Oeste/Centro-Oeste - 3 Conveses Paralelos de Cargueiros Civis (Y = 2.0m)
            if (x >= -375f && x <= -305f && z >= -140f && z <= 150f) TryPlate(2.0f);
            if (x >= -275f && x <= -215f && z >= -130f && z <= 145f) TryPlate(2.0f);
            if (x >= -185f && x <= -125f && z >= -115f && z <= 140f) TryPlate(2.0f);

            // 3 pontes aereas transversais ligando os 3 cargueiros
            if (x >= -345f && x <= -125f && z >= -92f && z <= -64f) TryPlate(2.0f);
            if (x >= -345f && x <= -125f && z >= 6f && z <= 38f) TryPlate(2.0f);
            if (x >= -345f && x <= -125f && z >= 102f && z <= 132f) TryPlate(2.0f);

            // Ponte Cargueiro 3 -> Farol do Sextante (X [-128..-50], Z [2..38], Y 2.0 -> 4.0m)
            if (x >= -128f && x <= -50f && z >= 2f && z <= 38f)
                TryPlate(Lerp(2.0f, 4.0f, Clamp01((x + 125f) / 70f)));

            // 3) Sul - Recifes Flutuantes de Sal Ionico
            // Ponte SO -> Recife Oeste (X [-274..-175], Z [-345..-285], Y 0.0 -> 1.2m)
            if (x >= -274f && x <= -175f && z >= -345f && z <= -285f)
                TryPlate(Lerp(0.0f, 1.2f, Clamp01((x + 270f) / 90f)));
            if (InCircle(x, z, -110f, -315f, 80f)) TryPlate(1.2f);
            // Ponte Recife Oeste -> Recife Leste
            if (x >= -45f && x <= 80f && z >= -338f && z <= -292f)
                TryPlate(Lerp(1.2f, 1.5f, Clamp01((x + 40f) / 115f)));
            if (InCircle(x, z, 145f, -315f, 82f)) TryPlate(1.5f);
            // Ponte Recife Leste -> Recife SE
            if (x >= 205f && x <= 300f && z >= -295f && z <= -215f)
                TryPlate(Lerp(1.5f, 2.0f, Clamp01((x - 210f) / 85f)));
            if (InCircle(x, z, 330f, -180f, 70f)) TryPlate(2.0f);

            // Passarela Ionica Sul -> Farol Central (X [-12..52], Z [-260..-55], Y 1.4 -> 4.0m)
            if (x >= -12f && x <= 52f && z >= -260f && z <= -55f)
                TryPlate(Lerp(1.4f, 4.0f, Clamp01((z + 255f) / 195f)));

            // 4) Centro - Farol do Sextante no Olho da Tempestade (20, 20) (Y = 4.0m)
            if (InCircle(x, z, LighthouseCenterX, LighthouseCenterZ, LighthouseRadius))
                TryPlate(4.0f);

            // 5) Leste - Ilhas-Turbina Partidas / Cemiterio de Turbinas
            // Ponte Farol -> Ilha-Turbina (X [95..220], Z [-4..44], Y 4.0 -> 3.0m)
            if (x >= 95f && x <= 220f && z >= -4f && z <= 44f)
                TryPlate(Lerp(4.0f, 3.0f, Clamp01((x - 100f) / 115f)));
            if (InCircle(x, z, 310f, 10f, 105f)) TryPlate(3.0f);
            // Ponte Recife SE -> Ilha-Turbina (X [290..355], Z [-128..-80], Y 2.0 -> 3.0m)
            if (x >= 290f && x <= 355f && z >= -128f && z <= -80f)
                TryPlate(Lerp(2.0f, 3.0f, Clamp01((z + 124f) / 40f)));
            // Espinha Norte das Turbinas -> Encouracado Imperial (X [235..310], Z [95..265], Y 3.0 -> 5.0m)
            if (x >= 235f && x <= 310f && z >= 95f && z <= 265f)
                TryPlate(Lerp(3.0f, 5.0f, Clamp01((z - 100f) / 160f)));
            if (x >= 200f && x <= 285f && z >= 230f && z <= 310f) TryPlate(5.0f);

            // 6) NO - Flanco dos Corsarios da Nevoa (Y = 3.2m)
            if (x >= -390f && x <= -100f && z >= 210f && z <= 375f) TryPlate(3.2f);
            // Pontes Cargueiros -> Flanco Corsario
            if (x >= -350f && x <= -295f && z >= 140f && z <= 215f)
                TryPlate(Lerp(2.0f, 3.2f, Clamp01((z - 144f) / 68f)));
            if (x >= -190f && x <= -135f && z >= 135f && z <= 215f)
                TryPlate(Lerp(2.0f, 3.2f, Clamp01((z - 138f) / 72f)));
            // Ponte Flanco Corsario -> Encouracado Imperial (X [-105..15], Z [270..325], Y 3.2 -> 5.0m)
            if (x >= -105f && x <= 15f && z >= 270f && z <= 325f)
                TryPlate(Lerp(3.2f, 5.0f, Clamp01((x + 100f) / 110f)));

            // 7) Norte - Casco Colossal do Encouracado Imperial (Y = 5.0m)
            // Passarela Central Farol -> Encouracado (X [-16..56], Z [95..235], Y 4.0 -> 5.0m)
            if (x >= -16f && x <= 56f && z >= 95f && z <= 235f)
                TryPlate(Lerp(4.0f, 5.0f, Clamp01((z - 100f) / 130f)));
            if (x >= -10f && x <= 260f && z >= 225f && z <= 390f) TryPlate(5.0f);
            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius)) TryPlate(5.0f);

            // 8) Anel Externo dos Recifes do Comboio (2000x2000m, R = 600..920m, Y = 1.6m)
            // Mantem todo o nucleo interno +-480m, Proa (-430..-270,-400..-220), Corsarios e cascos intactos.
            if (!found)
            {
                float rSq = x * x + z * z;
                if (rSq >= OuterReefRingWalkableInnerRadius * OuterReefRingWalkableInnerRadius
                    && rSq <= OuterReefRingOuterRadius * OuterReefRingOuterRadius)
                {
                    TryPlate(OuterReefRingBaseY);
                }
            }

            // 4 passarelas/pieres cardeais largos (N/S/L/O, 52m de largura) ligando o nucleo ao Anel Externo e ate +-980m
            // Norte (+Z): alinha ao eixo do Farol/Encouracado (X = 20 +- 26 -> [-6..46]), sobrepoe Broadside (Z = 384..390, Y = 5.0m)
            if (Math.Abs(x - NorthCausewayCenterX) <= OuterCausewayHalfWidth && z >= 384f && z <= OuterCausewayOuterExtent)
            {
                float cy = z <= 520f ? Lerp(5.0f, OuterReefRingBaseY, Clamp01((z - 384f) / 136f)) : OuterReefRingBaseY;
                TryPlate(cy);
            }
            // Sul (-Z): eixo X = 0 +- 26 -> [-26..26], sobrepoe ponte ReefW-ReefE (Z = -330, Y ~ 1.3m)
            if (Math.Abs(x - SouthCausewayCenterX) <= OuterCausewayHalfWidth && z >= -OuterCausewayOuterExtent && z <= -330f)
            {
                float cy = z >= -460f ? Lerp(1.3f, OuterReefRingBaseY, Clamp01((-330f - z) / 130f)) : OuterReefRingBaseY;
                TryPlate(cy);
            }
            // Oeste (-X): eixo Z = 0 +- 26 -> [-26..26], sobrepoe Freighter 1 (X = -370, Y = 2.0m)
            if (Math.Abs(z - WestCausewayCenterZ) <= OuterCausewayHalfWidth && x >= -OuterCausewayOuterExtent && x <= -370f)
            {
                float cy = x >= -460f ? Lerp(2.0f, OuterReefRingBaseY, Clamp01((-370f - x) / 90f)) : OuterReefRingBaseY;
                TryPlate(cy);
            }
            // Leste (+X): eixo Z = 0 +- 26 -> [-26..26], sobrepoe Ilha-Turbina (X = 400, Y = 3.0m)
            if (Math.Abs(z - EastCausewayCenterZ) <= OuterCausewayHalfWidth && x >= 400f && x <= OuterCausewayOuterExtent)
            {
                float cy = x <= 520f ? Lerp(3.0f, OuterReefRingBaseY, Clamp01((x - 400f) / 120f)) : OuterReefRingBaseY;
                TryPlate(cy);
            }

            walkable = found;
            return found ? bestY : SampleCloudSeaVisualY(x, z);
        }

        public static bool IsOnOuterCauseway(float x, float z)
        {
            if (Math.Abs(x - NorthCausewayCenterX) <= OuterCausewayHalfWidth && z >= 384f && z <= OuterCausewayOuterExtent)
                return true;
            if (Math.Abs(x - SouthCausewayCenterX) <= OuterCausewayHalfWidth && z >= -OuterCausewayOuterExtent && z <= -330f)
                return true;
            if (Math.Abs(z - WestCausewayCenterZ) <= OuterCausewayHalfWidth && x >= -OuterCausewayOuterExtent && x <= -370f)
                return true;
            if (Math.Abs(z - EastCausewayCenterZ) <= OuterCausewayHalfWidth && x >= 400f && x <= OuterCausewayOuterExtent)
                return true;
            return false;
        }

        public static float SampleCloudSeaVisualY(float x, float z)
        {
            float dist = (float)Math.Sqrt(x * x + z * z);
            float edgeDrop = PlanetaryHabitatSystem.Smoothstep(920f, 1000f, dist) * 10.5f;
            float wave = (float)(Math.Sin(x * 0.024) * Math.Cos(z * 0.022) * 2.2
                               + Math.Sin((x - z) * 0.015) * 1.4
                               + Math.Cos((x + z) * 0.04) * 0.6);
            return -10.5f + wave - edgeDrop;
        }

        /// <summary>Altura do terreno/mar de nuvens para chunks 2000m x 2000m. Cai abaixo de 0m nas bordas externas.</summary>
        public static float SampleTerrainVisualY(float x, float z) => SampleCloudSeaVisualY(x, z);

        public static List<MarDeNevoaAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<MarDeNevoaAssetSlotSpec>(96);

            void AddSlot(
                string id, MarDeNevoaAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                MarDeNevoaInteractKind interact = MarDeNevoaInteractKind.None,
                string refId = "", float radius = 4.6f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new MarDeNevoaAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{DropInModelsRoot}/{dropIn}",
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

            // 1. INTERAGIVEIS [F] (5 Checkpoints, Darian, Sextante, Dilema, Baus, Reliquia, Extracao — todos < 24m)
            AddSlot("CP_01_Proa", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                -348f, -316f, 20f, 2.6f, 3.0f, 2.6f, solid: true,
                MarDeNevoaInteractKind.Checkpoint, MarDeNevoaIds.Checkpoint01DeckProa, 4.8f,
                "Checkpoint · Proa da Mare-Sem-Mapa", "Checkpoint · Unmapped Tide Bow");

            AddSlot("CP_03_Freighters", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                -245f, 22f, 0f, 2.6f, 3.0f, 2.6f, solid: true,
                MarDeNevoaInteractKind.Checkpoint, Checkpoint03Freighters, 4.8f,
                "Checkpoint · Cargueiros dos Refugiados", "Checkpoint · Refugee Freighters");

            AddSlot("CP_04_SaltReefs", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                145f, -328f, -20f, 2.6f, 3.0f, 2.6f, solid: true,
                MarDeNevoaInteractKind.Checkpoint, Checkpoint04SaltReefs, 4.8f,
                "Checkpoint · Recifes de Sal Ionico", "Checkpoint · Ionic Salt Reefs");

            AddSlot("CP_02_Storm", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint02X, Checkpoint02Z, 30f, 2.6f, 3.0f, 2.6f, solid: true,
                MarDeNevoaInteractKind.Checkpoint, MarDeNevoaIds.Checkpoint02StormEye, 4.8f,
                "Checkpoint · Farol do Olho da Tempestade", "Checkpoint · Eye of the Storm Lighthouse");

            AddSlot("CP_05_Turbines", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                318f, -28f, -30f, 2.6f, 3.0f, 2.6f, solid: true,
                MarDeNevoaInteractKind.Checkpoint, Checkpoint05Turbines, 4.8f,
                "Checkpoint · Cemiterio de Turbinas", "Checkpoint · Turbine Graveyard");

            AddSlot("Beacon_MothershipExtract", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_extract", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                -382f, -364f, 25f, 3.4f, 4.6f, 3.4f, solid: true,
                MarDeNevoaInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar a Nave-Mae Planetaria", "Return to Planetary Mothership");

            AddSlot("NPC_DarianLocke", MarDeNevoaAssetCategory.Npc,
                "NPCs/npc_darian_locke", "Models/Characters/Legendaries/Legendary_09_DarianLocke",
                -330f, -290f, -140f, 1.0f, 1.90f, 1.0f, solid: false,
                MarDeNevoaInteractKind.DarianCompanion, MarDeNevoaIds.DarianHeroKey, 4.8f,
                "Falar com Darian Locke (Corsario Estelar)", "Speak with Darian Locke (Star Corsair)");

            AddSlot("SuperChest_01_Hold", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_super_chest", "Models/KharDun/super_treasure_chest_anu",
                -404f, -258f, 144f, 2.4f, 1.9f, 2.0f, solid: true,
                MarDeNevoaInteractKind.SuperChest, MarDeNevoaIds.SuperChest01CorsairHold, 4.4f,
                "Abrir Super Baú do Porão Corsário", "Open Corsair Hold Super Chest");

            AddSlot("Chest_01_Bow", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_chest", "Models/KharDun/treasure_chest_anu",
                -296f, -362f, -35f, 2.0f, 1.5f, 1.6f, solid: true,
                MarDeNevoaInteractKind.TreasureChest, "chest_nevoa_01_bow", 4.0f,
                "Abrir Baú de Suprimentos da Proa", "Open Bow Supply Chest");

            AddSlot("Chest_02_Sextant", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_chest", "Models/KharDun/treasure_chest_anu",
                -42f, 62f, 45f, 2.0f, 1.5f, 1.6f, solid: true,
                MarDeNevoaInteractKind.TreasureChest, "chest_nevoa_02_sextant", 4.0f,
                "Abrir Baú do Observatório Iônico", "Open Ionic Observatory Chest");

            AddSlot("Chest_03_Turbines", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_chest", "Models/KharDun/treasure_chest_anu",
                368f, 34f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                MarDeNevoaInteractKind.TreasureChest, "chest_nevoa_03_turbines", 4.0f,
                "Abrir Baú do Cemitério de Turbinas", "Open Turbine Graveyard Chest");

            AddSlot("Chest_04_Corsairs", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_nevoa_chest", "Models/KharDun/treasure_chest_anu",
                -350f, 340f, 20f, 2.0f, 1.5f, 1.6f, solid: true,
                MarDeNevoaInteractKind.TreasureChest, "chest_nevoa_04_corsairs", 4.0f,
                "Abrir Baú dos Corsários da Névoa", "Open Mist Corsairs Chest");

            // Enigma Sextante da Mare Gravitacional (Farol Central (20, 20))
            AddSlot("Console_CurrentAlpha", MarDeNevoaAssetCategory.Interactive,
                "Tech/tech_sextant_alpha", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                -26f, 28f, 20f, 3.6f, 4.2f, 3.6f, solid: true,
                MarDeNevoaInteractKind.SextantCurrentAlpha, "current_alpha", 4.8f,
                "Alinhar Corrente Ionica Norte (Alfa)", "Align North Ionic Current (Alpha)");

            AddSlot("Console_CurrentBeta", MarDeNevoaAssetCategory.Interactive,
                "Tech/tech_sextant_beta", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                20f, 56f, 0f, 4.0f, 4.8f, 4.0f, solid: true,
                MarDeNevoaInteractKind.SextantCurrentBeta, "current_beta", 5.0f,
                "Alinhar Corrente Ionica Sul (Beta)", "Align South Ionic Current (Beta)");

            AddSlot("Console_CurrentGamma", MarDeNevoaAssetCategory.Interactive,
                "Tech/tech_sextant_gamma", "Models/AureaNexo/Tech/tech_astral_brass_telescope",
                66f, 28f, -20f, 3.4f, 4.2f, 3.4f, solid: true,
                MarDeNevoaInteractKind.SextantCurrentGamma, "current_gamma", 4.8f,
                "Alinhar Corrente Ionica Zenite (Gama)", "Align Zenith Ionic Current (Gamma)");

            AddSlot("Console_EclipseMask", MarDeNevoaAssetCategory.Interactive,
                "Tech/tech_eclipse_mask", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                20f, -22f, 0f, 3.0f, 4.2f, 3.0f, solid: true,
                MarDeNevoaInteractKind.EclipseMaskConsole, "eclipse_mask", 5.0f,
                "Ativar Manto de Eclipse (Sextante da Mare)", "Activate Eclipse Cloak (Gravity Sextant)");

            // Dilema 180 Refugiados (09d Encouracado Imperial)
            AddSlot("NPC_ConvoyDilemma", MarDeNevoaAssetCategory.Npc,
                "NPCs/npc_convoy_liaison", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                68f, 268f, 145f, 1.0f, 1.85f, 1.0f, solid: false,
                MarDeNevoaInteractKind.ConvoyDilemma, MarDeNevoaIds.ConvoyNpcId, 5.2f,
                "Decidir Destino dos 180 Refugiados · Dilema Moral", "Decide Fate of 180 Refugees · Moral Dilemma");

            // Reliquia Sextante Vivo (aparece apos derrotar o Capitao do Encouracado)
            AddSlot("Altar_LivingSextant", MarDeNevoaAssetCategory.Interactive,
                "Props/prop_living_sextant_altar", "Models/Crystals/cristal_destino_05",
                ArenaCenterX, ArenaCenterZ + 38f, 0f, 2.8f, 4.2f, 2.8f, solid: false,
                MarDeNevoaInteractKind.LivingSextantAltar, MarDeNevoaIds.LivingSextantRelicId, 5.4f,
                "Reivindicar Reliquia: Sextante Vivo", "Claim Relic: Living Sextant");

            // 2. ARQUITETURA AERONAVAL E MARCOS CENICOS (1000m x 1000m)
            // 3 Cargueiros Civis paralelos no flanco Oeste/Centro-Oeste (quilhas assentadas na linha do mar de nuvens)
            AddSlot("Landmark_Freighter_01", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_civil_freighter", "Models/AureaNexo/Ships/ship_imperial_cargo_freighter",
                -340f, 178f, 0f, 34f, 18f, 56f, solid: false, yOverride: -3.5f);
            AddSlot("Landmark_Freighter_02", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_civil_freighter", "Models/AureaNexo/Ships/ship_imperial_cargo_freighter",
                -245f, 174f, 5f, 34f, 18f, 56f, solid: false, yOverride: -2.8f);
            AddSlot("Landmark_Freighter_03", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_civil_freighter", "Models/AureaNexo/Ships/ship_imperial_cargo_freighter",
                -155f, 168f, -6f, 32f, 16f, 52f, solid: false, yOverride: -3.2f);

            // Encouracado Imperial monumental ao fundo da Arena Norte
            AddSlot("Landmark_ImperialDreadnought_Hull", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_imperial_dreadnought", "Models/Ships/Armada/ship_archon_siege_dreadnought",
                ArenaCenterX, 438f, 180f, 78f, 44f, 120f, solid: false, yOverride: -2.0f);

            // Escolta Imperial na linha de horizonte Leste/Norte
            AddSlot("Landmark_Escort_Lance", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_escort_lance", "Models/Ships/Armada/ship_archon_lightning_lance",
                365f, 290f, -155f, 28f, 16f, 52f, solid: false, yOverride: -3.0f);
            AddSlot("Landmark_Escort_Scythe", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_escort_scythe", "Models/Ships/Armada/ship_archon_void_scythe",
                -85f, 425f, 160f, 26f, 15f, 48f, solid: false, yOverride: -2.5f);

            // Popa da fragata Mare-Sem-Mapa ao Sul da proa
            AddSlot("Landmark_UnmappedTide_Stern", MarDeNevoaAssetCategory.ShipDeck,
                "Ships/ship_unmapped_tide", "Models/AureaNexo/Ships/ship_imperial_merchant_frigate",
                -350f, -432f, 12f, 46f, 26f, 68f, solid: false, yOverride: -4.5f);

            // Turbinas quebradas no Cemiterio de Turbinas (Leste)
            float[,] turbines =
            {
                { 268f, -35f, 35f }, { 345f, -42f, -20f }, { 265f, 62f, 110f }, { 368f, 68f, -65f }
            };
            for (int i = 0; i < turbines.GetLength(0); i++)
            {
                AddSlot($"Machinery_Turbine_{i + 1:00}", MarDeNevoaAssetCategory.Machinery,
                    "Props/prop_turbine_nozzle", "Models/SpaceProps/space_hangar_thruster_nozzle",
                    turbines[i, 0], turbines[i, 1], turbines[i, 2], 14f, 16f, 14f, solid: true);
            }

            // Formacoes de sal ionico e cristais nos recifes ao Sul
            float[,] saltClusters =
            {
                { -155f, -345f, 15f }, { -65f, -275f, -20f }, { 105f, -270f, 40f }, { 195f, -352f, -30f },
                { 360f, -210f, 25f }, { 295f, -155f, -15f }
            };
            for (int i = 0; i < saltClusters.GetLength(0); i++)
            {
                AddSlot($"Prop_SaltCrystal_{i + 1:00}", MarDeNevoaAssetCategory.Prop,
                    "Props/prop_salt_crystal", "Models/KharDun/prop_crystal_cluster",
                    saltClusters[i, 0], saltClusters[i, 1], saltClusters[i, 2], 7.5f, 11f, 7.5f, solid: true);
            }

            // Guindastes navais
            float[,] craneCoords =
            {
                { -412f, -305f, 90f }, { -286f, -305f, -90f }, { -355f, -18f, 90f },
                { -145f, -18f, -90f }, { 120f, 332f, 90f }, { 242f, 332f, -90f }
            };
            for (int i = 0; i < craneCoords.GetLength(0); i++)
            {
                AddSlot($"Machinery_Crane_{i + 1:00}", MarDeNevoaAssetCategory.Machinery,
                    "Props/prop_deck_crane", "Models/Hangar/Props/hangar_gantry_crane",
                    craneCoords[i, 0], craneCoords[i, 1], craneCoords[i, 2], 10f, 14f, 8f, solid: true);
            }

            // Lanternas de tempestade guiando os conveses
            float[,] lampCoords =
            {
                { -362f, -240f, 0f }, { -318f, -240f, 0f }, { -260f, -80f, 0f }, { -260f, 36f, 0f },
                { -160f, 18f, 0f }, { -56f, 20f, 0f }, { 96f, 20f, 0f }, { 20f, -54f, 0f },
                { 20f, 94f, 0f }, { 20f, 232f, 0f }, { 142f, 290f, 0f }, { 222f, 290f, 0f }
            };
            for (int i = 0; i < lampCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_StormLantern_{i + 1:00}", MarDeNevoaAssetCategory.Prop,
                    "Props/prop_storm_lantern", "Models/AureaNexo/Props/prop_crystal_lantern_cage",
                    lampCoords[i, 0], lampCoords[i, 1], lampCoords[i, 2], 1.6f, 4.6f, 1.6f, solid: false);
            }

            // Portoes navais nas entradas estrategicas
            AddSlot("Arch_BoardingGate_Bow", MarDeNevoaAssetCategory.Architecture,
                "Architecture/arch_boarding_gate", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                -335f, -220f, 0f, 22f, 12f, 5f, solid: false);
            AddSlot("Arch_BoardingGate_Lighthouse", MarDeNevoaAssetCategory.Architecture,
                "Architecture/arch_boarding_gate", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                20f, 98f, 0f, 22f, 13f, 5f, solid: false);
            AddSlot("Arch_BoardingGate_Dreadnought", MarDeNevoaAssetCategory.Architecture,
                "Architecture/arch_boarding_gate", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                122f, 298f, 90f, 22f, 13f, 5f, solid: false);

            return list;
        }

        public static List<MarDeNevoaEnemySpawnSpec> GetEnemySpawns()
        {
            var list = new List<MarDeNevoaEnemySpawnSpec>(28);

            void Mob(string id, string species, string pt, string en, MarDeNevoaZoneId z, int lv, float x, float pz, string fb, float h, bool mini = false, bool boss = false)
            {
                int resolvedLv = (mini || boss)
                    ? lv
                    : MapDepthLevelRules.ComputeLinearDepthLevel(x, pz, DefaultSpawnX, DefaultSpawnZ, 75f, 835f, 86, 90);
                list.Add(new MarDeNevoaEnemySpawnSpec
                {
                    SpawnId = id, SpeciesId = species, DisplayNamePt = pt, DisplayNameEn = en,
                    Zone = z, Level = resolvedLv, IsMiniBoss = mini, IsFinalBoss = boss,
                    PosX = x, PosZ = pz, PatrolRadius = boss ? 5f : 7f,
                    DropInModelPath = $"{DropInModelsRoot}/{(boss ? "Bosses/boss_dreadnought_captain" : "Monsters/" + species)}",
                    FallbackModelPath = fb, VisualHeightMeters = h
                });
            }

            // Proa da Mare-Sem-Mapa (Lv. 86)
            Mob("nevoa_mob_01", "eclipse_hollow_knight", "Abordador da Frota Sombria", "Dark Fleet Boarder", MarDeNevoaZoneId.Zone09a_ProaMareSemMapa, 86, -320f, -246f, "Models/Monsters/monster_eclipse_hollow_knight", 2.25f);
            Mob("nevoa_mob_02", "eclipse_shadow_inquisitor", "Atirador de Tempestade", "Storm Marksman", MarDeNevoaZoneId.Zone09a_ProaMareSemMapa, 86, -372f, -242f, "Models/Monsters/monster_photon_scorpion", 2.0f);

            // 3 Cargueiros Paralelos dos Refugiados (Lv. 87-88)
            Mob("nevoa_mob_03", "eclipse_hollow_knight", "Corsario Renegado", "Renegade Corsair", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 87, -340f, -92f, "Models/Monsters/monster_obsidian_hound", 2.0f);
            Mob("nevoa_mob_04", "anu_omega_sentinel", "Drone-Sentinela Ionico", "Ionic Sentinel Drone", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 87, -338f, 38f, "Models/Monsters/monster_mecha_bee", 1.95f);
            Mob("nevoa_mob_05", "eclipse_hollow_knight", "Fuzileiro da Marinha Arconte", "Archon Navy Trooper", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 87, -245f, -72f, "Models/Monsters/monster_eclipse_hollow_knight", 2.25f);
            Mob("nevoa_mob_06", "eclipse_shadow_inquisitor", "Sonda de Abordagem", "Boarding Probe", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 88, -245f, 88f, "Models/Monsters/monster_photon_scorpion", 2.05f);
            Mob("nevoa_mob_07", "anu_omega_sentinel", "Guardiao do Porao Civil", "Civil Hold Warden", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 87, -155f, -45f, "Models/Monsters/monster_void_beetle", 2.15f);
            Mob("nevoa_mob_08", "eclipse_hollow_knight", "Capataz do Bloqueio", "Blockade Enforcer", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 88, -155f, 82f, "Models/Monsters/monster_abyssal_paladin", 2.35f);

            // Recifes de Sal Ionico (Sul/SE, Lv. 87-89)
            Mob("nevoa_mob_09", "anu_omega_sentinel", "Besouro de Sal Ionico", "Ionic Salt Beetle", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 87, -125f, -295f, "Models/Monsters/monster_void_beetle", 2.0f);
            Mob("nevoa_mob_10", "eclipse_shadow_inquisitor", "Escorpiao de Foton", "Photon Scorpion", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 87, -82f, -335f, "Models/Monsters/monster_photon_scorpion", 2.05f);
            Mob("nevoa_mob_11", "anu_omega_sentinel", "Sentinela do Recife Leste", "East Reef Sentinel", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 88, 128f, -280f, "Models/Monsters/monster_mecha_bee", 2.0f);
            Mob("nevoa_mob_12", "eclipse_hollow_knight", "Saqueador dos Recifes", "Reef Raider", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 88, 178f, -315f, "Models/Monsters/monster_eclipse_hollow_knight", 2.25f);
            Mob("nevoa_mob_13", "eclipse_hollow_knight", "Cacador das Mares", "Tide Stalker", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 89, 326f, -185f, "Models/Monsters/monster_obsidian_hound", 2.1f);

            // Farol do Sextante no Olho da Tempestade (Lv. 88)
            Mob("nevoa_mob_14", "anu_omega_sentinel", "Sentinela do Sextante", "Sextant Sentinel", MarDeNevoaZoneId.Zone09c_ConsoleSextanteGravitacional, 88, -12f, 44f, "Models/Monsters/monster_void_beetle", 2.1f);
            Mob("nevoa_mob_15", "anu_omega_sentinel", "Artilheiro EMP Imperial", "Imperial EMP Gunner", MarDeNevoaZoneId.Zone09c_ConsoleSextanteGravitacional, 88, 52f, 44f, "Models/Monsters/monster_photon_scorpion", 2.1f);
            Mob("nevoa_mob_16", "eclipse_hollow_knight", "Cavaleiro do Farol", "Lighthouse Knight", MarDeNevoaZoneId.Zone09c_ConsoleSextanteGravitacional, 88, 20f, -52f, "Models/Monsters/monster_abyssal_paladin", 2.35f);

            // Cemiterio de Turbinas (Leste, Lv. 89-90 + Sub-Chefe Lv. 91)
            Mob("nevoa_mob_17", "anu_omega_sentinel", "Enxame de Turbina", "Turbine Swarm Drone", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 89, 275f, -5f, "Models/Monsters/monster_mecha_bee", 2.0f);
            Mob("nevoa_mob_18", "eclipse_hollow_knight", "Guardiao de Sucata Arconte", "Archon Scrap Warden", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 90, 342f, 18f, "Models/Monsters/monster_eclipse_hollow_knight", 2.3f);
            Mob("nevoa_mob_19", "anu_omega_sentinel", "Sub-Chefe · Rotor Omega", "Mini-Boss · Omega Rotor", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 91, 286f, 148f, "Models/Monsters/monster_iron_general", 3.0f, mini: true);
            Mob("nevoa_mob_20", "eclipse_shadow_inquisitor", "Vigia das Helices", "Propeller Sentry", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 90, 266f, 232f, "Models/Monsters/monster_photon_scorpion", 2.15f);

            // Flanco dos Corsarios da Nevoa (NO, Lv. 89 + Sub-Chefe Lv. 90)
            Mob("nevoa_mob_21", "eclipse_hollow_knight", "Duelista do Vazio", "Void Duelist", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 89, -325f, 265f, "Models/Monsters/monster_eclipse_hollow_knight", 2.3f);
            Mob("nevoa_mob_22", "eclipse_shadow_inquisitor", "Atirador Corsario", "Corsair Sharpshooter", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 89, -245f, 325f, "Models/Monsters/monster_shadow_inquisitor", 2.2f);
            Mob("nevoa_mob_23", "eclipse_hollow_knight", "Sub-Chefe · Almirante da Nevoa", "Mini-Boss · Mist Admiral", MarDeNevoaZoneId.Zone09b_PassarelasTempestadeIonica, 90, -155f, 282f, "Models/Monsters/monster_abyssal_paladin", 3.0f, mini: true);

            // Conves do Encouracado Imperial (Lv. 89-90 + Chefe Final Lv. 92)
            Mob("nevoa_mob_24", "eclipse_hollow_knight", "Guarda de Conves Imperial", "Imperial Deck Guard", MarDeNevoaZoneId.Zone09d_ConvesEncouracadoImperial, 89, 35f, 305f, "Models/Monsters/monster_abyssal_paladin", 2.4f);
            Mob("nevoa_mob_25", "anu_omega_sentinel", "Bateria Flak Arconte", "Archon Flak Battery", MarDeNevoaZoneId.Zone09d_ConvesEncouracadoImperial, 90, 108f, 342f, "Models/Monsters/monster_void_beetle", 2.25f);
            Mob("nevoa_boss_dreadnought_captain", MarDeNevoaIds.DreadnoughtCaptainBossId,
                "Capitao do Encouracado Imperial", "Imperial Dreadnought Captain",
                MarDeNevoaZoneId.Zone09d_ConvesEncouracadoImperial, 92, ArenaCenterX, ArenaCenterZ + 4f,
                "Models/Monsters/monster_iron_general", 3.85f, boss: true);

            return list;
        }

        private static bool InCircle(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return dx * dx + dz * dz <= r * r;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
