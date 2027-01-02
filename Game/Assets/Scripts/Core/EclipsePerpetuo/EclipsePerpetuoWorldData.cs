using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.EclipsePerpetuo
{
    public enum EclipsePerpetuoZoneId
    {
        Zone08a_EscadariaCrepusculo = 0,
        Zone08b_AlaSolar = 1,
        Zone08c_AlaAbissal = 2,
        Zone08d_MotorDaPenumbra = 3
    }

    public enum EclipsePerpetuoAssetCategory
    {
        Architecture = 0,
        Bridge = 1,
        Statue = 2,
        Crystal = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum EclipsePerpetuoInteractKind
    {
        None = 0,
        Checkpoint = 1,
        TwinsCompanion = 2,
        IrmaOrlaDilemma = 3,
        SolarReflector = 4,
        ShadowAnchor = 5,
        PenumbraAltar = 6,
        ObsidianSanctumGate = 7,
        TwilightHealingFountain = 8,
        SuperChest = 9,
        PolarityCrystalAltar = 10,
        MothershipExtractionPad = 11
    }

    public sealed class EclipsePerpetuoAssetSlotSpec
    {
        public string SlotId;
        public EclipsePerpetuoAssetCategory Category;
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
        public EclipsePerpetuoInteractKind InteractKind = EclipsePerpetuoInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != EclipsePerpetuoInteractKind.None;
    }

    public sealed class EclipsePerpetuoEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public EclipsePerpetuoZoneId Zone;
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
    /// Planta analitica 100% C# puro (zero UnityEngine) da <b>8a Fase — Capitulo VIII: Santuario do Eclipse Perpetuo (2000m x 2000m Full Desktop)</b>.
    /// Topologia: <see cref="OpenWorldTopologyKind.YinYangEclipseHemispheres"/> — Hemisferios Gemeos Yin-Yang divididos pela Crista da Penumbra em S:
    /// Oeste (X &lt; 0): Acropole de Marmore Solar (<see cref="HabitatEnvironmentEffect.SolarHeatPolarity"/>);
    /// Leste (X &gt; 0): Catacumbas de Obsidiana Congelada (<see cref="HabitatEnvironmentEffect.UmbralChillPolarity"/>);
    /// Centro em S: Crista da Penumbra (<see cref="HabitatEnvironmentEffect.PenumbraHarmony"/>);
    /// Spawn no Portao Sul (0, -390) e convergencia na Catedral do Anel do Eclipse ao Norte (Arena 0, 350, R=58m),
    /// cercados pelo Anel do Horizonte Yin-Yang (R = 460..920m) e 4 grandes calcadas (N/S/L/O) ate ±980m.
    /// </summary>
    public static class EclipsePerpetuoWorldData
    {
        public const OpenWorldTopologyKind TopologyKind = OpenWorldTopologyKind.YinYangEclipseHemispheres;
        public const float HalfExtentMeters = 1000f;
        public const float InnerCoreHalfExtentMeters = 480f;
        public const float OuterRingInnerRadiusMeters = 505f;
        public const float OuterRingOuterRadiusMeters = 920f;
        public const float CausewayOuterExtentMeters = 980f;
        public const float CausewayHalfWidthMeters = 36f;
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -390f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 350f;
        public const float ArenaRadius = 58f;

        // 5 Checkpoints oficiais para Fast-Travel [M] (preservando os 3 IDs canonicos de EclipsePerpetuoIds)
        public const string Checkpoint04PenumbraRidgeId = "cp_eclipse_04_ridge";
        public const string Checkpoint05NightGroveId = "cp_eclipse_05_nightgrove";

        public const float Checkpoint01X = -26f;
        public const float Checkpoint01Z = -372f;
        public const float Checkpoint02X = -292f;
        public const float Checkpoint02Z = -16f;
        public const float Checkpoint03X = -32f;
        public const float Checkpoint03Z = 248f;
        public const float Checkpoint04X = 16f;
        public const float Checkpoint04Z = -24f;
        public const float Checkpoint05X = 216f;
        public const float Checkpoint05Z = -226f;

        // Portao de Obsidiana da Catedral (unico acesso a Arena Norte)
        public const float ObsidianGateX = 0f;
        public const float ObsidianGateZ = 280f;

        public const float SeleneNpcX = 18f;
        public const float SeleneNpcZ = -366f;
        public const float NoxianNpcX = 23f;
        public const float NoxianNpcZ = -366f;
        public const float IrmaOrlaNpcX = -242f;
        public const float IrmaOrlaNpcZ = 266f;
        public const float ExtractionX = 0f;
        public const float ExtractionZ = -422f;
        public const float PolarityAltarX = 0f;
        public const float PolarityAltarZ = 392f;

        public const string SolarSentinelSpeciesId = "eclipse_solar_sentinel";
        public const string UmbralInquisitorSpeciesId = "eclipse_umbral_inquisitor";
        public const string HollowKnightSpeciesId = "eclipse_hollow_knight";

        public static readonly (string id, string labelPt, string labelEn, float x, float z)[] FastTravelCheckpoints =
        {
            (EclipsePerpetuoIds.Checkpoint01MarbleCourt, "Portao Sul da Penumbra", "South Penumbra Gate", Checkpoint01X, Checkpoint01Z),
            (EclipsePerpetuoIds.Checkpoint02PenumbraAltar, "Colunatas Solares", "Solar Colonnades", Checkpoint02X, Checkpoint02Z),
            (Checkpoint04PenumbraRidgeId, "Crista da Penumbra", "Penumbra Ridge", Checkpoint04X, Checkpoint04Z),
            (Checkpoint05NightGroveId, "Bosques da Noite", "Petrified Night Grove", Checkpoint05X, Checkpoint05Z),
            (EclipsePerpetuoIds.Checkpoint03ObsidianGate, "Portao de Obsidiana", "Obsidian Gate", Checkpoint03X, Checkpoint03Z)
        };

        /// <summary>Desvio X da Crista da Penumbra em formato de S suave ao longo do eixo Z.</summary>
        public static float SamplePenumbraRidgeCenterX(float z)
        {
            return (float)Math.Sin(z * 0.0085f) * 68f;
        }

        public static List<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new List<PlanetaryHabitatDef>(7)
            {
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_01_solar_courtyard",
                    NamePt = "Patio da Aurora Solar",
                    NameEn = "Solar Dawn Courtyard",
                    SubtitlePt = "Terraco dourado ao sudoeste do portao",
                    SubtitleEn = "Golden marble terrace southwest of the gate",
                    CenterX = -240f, CenterZ = -260f, RadiusX = 135f, RadiusZ = 112f, PrimaryElevationY = 1.0f,
                    MinLevel = 83, MaxLevel = 85,
                    EnvironmentEffect = HabitatEnvironmentEffect.SolarHeatPolarity,
                    FogTintRgb = new HabitatRgb(0.24f, 0.16f, 0.10f),
                    GroundTintRgb = new HabitatRgb(0.76f, 0.62f, 0.36f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.86f, 0.52f),
                    NativeSpeciesIds = new[] { SolarSentinelSpeciesId },
                    ExplorerXpReward = 1700, ExplorerDustReward = 60,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_02_incandescent_colonnades",
                    NamePt = "Colunatas de Marmore Incandescente",
                    NameEn = "Incandescent Marble Colonnades",
                    SubtitlePt = "Acropole solar e refletor de Selene",
                    SubtitleEn = "Solar acropolis housing Selene's reflector",
                    CenterX = -335f, CenterZ = 10f, RadiusX = 122f, RadiusZ = 152f, PrimaryElevationY = 2.0f,
                    MinLevel = 84, MaxLevel = 86,
                    EnvironmentEffect = HabitatEnvironmentEffect.SolarHeatPolarity,
                    FogTintRgb = new HabitatRgb(0.28f, 0.18f, 0.09f),
                    GroundTintRgb = new HabitatRgb(0.84f, 0.68f, 0.40f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.82f, 0.42f),
                    NativeSpeciesIds = new[] { SolarSentinelSpeciesId, HollowKnightSpeciesId },
                    ExplorerXpReward = 1950, ExplorerDustReward = 70
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_03_orla_gardens",
                    NamePt = "Jardins Solares da Irma Orla",
                    NameEn = "Sister Orla Solar Gardens",
                    SubtitlePt = "Mirante sagrado onde a vigilia permanece",
                    SubtitleEn = "Sacred terrace guarded by Sister Orla",
                    CenterX = -225f, CenterZ = 250f, RadiusX = 132f, RadiusZ = 108f, PrimaryElevationY = 3.4f,
                    MinLevel = 85, MaxLevel = 86,
                    EnvironmentEffect = HabitatEnvironmentEffect.SolarHeatPolarity,
                    FogTintRgb = new HabitatRgb(0.25f, 0.17f, 0.14f),
                    GroundTintRgb = new HabitatRgb(0.78f, 0.66f, 0.44f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.88f, 0.60f),
                    NativeSpeciesIds = new[] { SolarSentinelSpeciesId },
                    ExplorerXpReward = 2100, ExplorerDustReward = 75
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_04_penumbra_ridge",
                    NamePt = "Crista da Penumbra",
                    NameEn = "Penumbra Ridge",
                    SubtitlePt = "Fronteira em S entre sol eterno e gelo umbral",
                    SubtitleEn = "S-curved spine harmonizing sun and shadow",
                    CenterX = 0f, CenterZ = 0f, RadiusX = 126f, RadiusZ = 186f, PrimaryElevationY = 2.4f,
                    MinLevel = 84, MaxLevel = 86,
                    EnvironmentEffect = HabitatEnvironmentEffect.PenumbraHarmony,
                    FogTintRgb = new HabitatRgb(0.14f, 0.10f, 0.18f),
                    GroundTintRgb = new HabitatRgb(0.46f, 0.40f, 0.48f),
                    LightTintRgb = new HabitatRgb(0.94f, 0.84f, 0.78f),
                    NativeSpeciesIds = new[] { HollowKnightSpeciesId, UmbralInquisitorSpeciesId },
                    ExplorerXpReward = 2000, ExplorerDustReward = 72
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_05_petrified_night_grove",
                    NamePt = "Bosques Petrificados da Noite",
                    NameEn = "Petrified Night Groves",
                    SubtitlePt = "Bosques congelados de basalto e sombra",
                    SubtitleEn = "Frozen basalt groves of perpetual dusk",
                    CenterX = 240f, CenterZ = -250f, RadiusX = 135f, RadiusZ = 112f, PrimaryElevationY = 1.4f,
                    MinLevel = 83, MaxLevel = 85,
                    EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                    FogTintRgb = new HabitatRgb(0.08f, 0.06f, 0.18f),
                    GroundTintRgb = new HabitatRgb(0.18f, 0.16f, 0.30f),
                    LightTintRgb = new HabitatRgb(0.56f, 0.44f, 0.96f),
                    NativeSpeciesIds = new[] { UmbralInquisitorSpeciesId },
                    ExplorerXpReward = 1900, ExplorerDustReward = 68
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_06_obsidian_catacombs",
                    NamePt = "Catacumbas de Obsidiana Congelada",
                    NameEn = "Frozen Obsidian Catacombs",
                    SubtitlePt = "Ala abissal e ancora sombria de Noxian",
                    SubtitleEn = "Abyssal wing holding Noxian's shadow anchor",
                    CenterX = 335f, CenterZ = 25f, RadiusX = 122f, RadiusZ = 152f, PrimaryElevationY = 2.6f,
                    MinLevel = 84, MaxLevel = 86,
                    EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                    FogTintRgb = new HabitatRgb(0.06f, 0.04f, 0.16f),
                    GroundTintRgb = new HabitatRgb(0.14f, 0.12f, 0.28f),
                    LightTintRgb = new HabitatRgb(0.52f, 0.32f, 1.00f),
                    NativeSpeciesIds = new[] { UmbralInquisitorSpeciesId, HollowKnightSpeciesId },
                    ExplorerXpReward = 2200, ExplorerDustReward = 82
                },
                new PlanetaryHabitatDef
                {
                    Id = "hab_eclipse_07_ring_cathedral",
                    NamePt = "Catedral do Anel do Eclipse",
                    NameEn = "Cathedral of the Eclipse Ring",
                    SubtitlePt = "Convergencia norte sob os dois sois",
                    SubtitleEn = "Northern sanctuary beneath twin eclipsed suns",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ, RadiusX = 118f, RadiusZ = 110f, PrimaryElevationY = 5.0f,
                    MinLevel = 87, MaxLevel = 88,
                    EnvironmentEffect = HabitatEnvironmentEffect.PenumbraHarmony,
                    FogTintRgb = new HabitatRgb(0.12f, 0.08f, 0.18f),
                    GroundTintRgb = new HabitatRgb(0.38f, 0.30f, 0.42f),
                    LightTintRgb = new HabitatRgb(0.96f, 0.72f, 0.90f),
                    NativeSpeciesIds = new[] { EclipsePerpetuoIds.BicephalousVanguardBossId },
                    ExplorerXpReward = 2800, ExplorerDustReward = 100
                }
            };
        }

        public static List<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new List<HabitatLoreShrineDef>(6)
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_eclipse_01_solar_courtyard",
                    HabitatId = "hab_eclipse_01_solar_courtyard",
                    PosX = -278f, PosZ = -224f,
                    TitlePt = "Estela da Aurora",
                    TitleEn = "Stele of Dawn",
                    LoreTextPt = "No lado oeste o marmore retem calor desde o primeiro dia do eclipse. Os peregrinos dizem que o sol nunca se pos por completo.",
                    LoreTextEn = "On the western slope, marble has held dawn's warmth since the eclipse began. Pilgrims say the sun never fully departed.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_eclipse_02_marble_colonnades",
                    HabitatId = "hab_eclipse_02_incandescent_colonnades",
                    PosX = -376f, PosZ = 48f,
                    TitlePt = "Juramento de Selene",
                    TitleEn = "Selene's Oath",
                    LoreTextPt = "Selene aprendeu a dobrar a luz para nao cegar os proprios aliados. A luz sem medida queima tanto quanto o abismo congela.",
                    LoreTextEn = "Selene learned to bend sunlight so it would stop blinding her allies. Unchecked brilliance burns as cruelly as the abyss freezes.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_eclipse_03_orla_gardens",
                    HabitatId = "hab_eclipse_03_orla_gardens",
                    PosX = -182f, PosZ = 278f,
                    TitlePt = "Cantico da Irma Orla",
                    TitleEn = "Canticle of Sister Orla",
                    LoreTextPt = "Cega pelas eras de polaridade extrema, a guardia aprendeu a escutar o exato instante em que a sombra abraca a aurora.",
                    LoreTextEn = "Blinded by ages of stark polarity, the guardian learned to hear the exact heartbeat when shadow embraces dawn.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_eclipse_04_penumbra_ridge",
                    HabitatId = "hab_eclipse_04_penumbra_ridge",
                    PosX = -38f, PosZ = -58f,
                    TitlePt = "Marco da Terceira Via",
                    TitleEn = "Marker of the Third Way",
                    LoreTextPt = "Entre dois opostos irreconciliaveis nasce o crepusculo. Nem vitoria do fogo solar nem reino do frio umbral: equilibrio vivo.",
                    LoreTextEn = "Between irreconcilable opposites rises twilight: neither solar dominion nor umbral winter, but living equilibrium.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_eclipse_05_petrified_grove",
                    HabitatId = "hab_eclipse_05_petrified_night_grove",
                    PosX = 282f, PosZ = -212f,
                    TitlePt = "Memoria dos Bosques Gelados",
                    TitleEn = "Memory of the Frozen Groves",
                    LoreTextPt = "As arvores de obsidiana guardam flocos de poeira estelar sob o gelo violeta, esperando o degelo trazido pela penumbra estavel.",
                    LoreTextEn = "Obsidian boughs hold stardust beneath violet frost, waiting for the thaw that only stable penumbra can bring.",
                    FallbackModelPath = "Models/VaelMora/abismo_cristal_ressonante"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_eclipse_06_obsidian_catacombs",
                    HabitatId = "hab_eclipse_06_obsidian_catacombs",
                    PosX = 376f, PosZ = 56f,
                    TitlePt = "Epitafio de Noxian",
                    TitleEn = "Noxian's Epitaph",
                    LoreTextPt = "Noxian descobriu que a sombra nao e ausencia de coragem, mas o abrigo necessario para que a luz tenha forma e descanso.",
                    LoreTextEn = "Noxian learned shadow is not the absence of courage, but the shelter that gives light both shape and rest.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_crystal_pillar"
                }
            };
        }

        public static string GetZoneDisplayName(EclipsePerpetuoZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo:
                    return english ? "08a · Twilight Stairway" : "08a · Escadaria do Crepusculo";
                case EclipsePerpetuoZoneId.Zone08b_AlaSolar:
                    return english ? "08b · Solar Wing" : "08b · Ala Solar";
                case EclipsePerpetuoZoneId.Zone08c_AlaAbissal:
                    return english ? "08c · Abyssal Wing" : "08c · Ala Abissal";
                case EclipsePerpetuoZoneId.Zone08d_MotorDaPenumbra:
                    return english ? "08d · Penumbra Engine" : "08d · Motor da Penumbra";
                default:
                    return english ? "Perpetual Eclipse" : "Eclipse Perpetuo";
            }
        }

        public static EclipsePerpetuoZoneId ClassifyZone(float x, float z)
        {
            if (z >= 195f && Math.Abs(x) <= 135f) return EclipsePerpetuoZoneId.Zone08d_MotorDaPenumbra;
            if (x < -70f && z >= -325f) return EclipsePerpetuoZoneId.Zone08b_AlaSolar;
            if (x > 70f && z >= -325f) return EclipsePerpetuoZoneId.Zone08c_AlaAbissal;
            return EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo;
        }

        public static bool IsEclipseAbyssOrChasm(float x, float z)
        {
            // Fosso luminoso em volta da Catedral do Anel do Eclipse
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d > ArenaRadius + 2.5f && d < ArenaRadius + 36f) return true;

            // Vales gêmeos profundos entre a Crista da Penumbra em S e os hemisferios externos
            float ridgeX = SamplePenumbraRidgeCenterX(z);
            float distFromRidge = Math.Abs(x - ridgeX);
            if (z >= -210f && z <= 185f && distFromRidge > 92f && distFromRidge < 168f && Math.Abs(z) > 48f)
                return true;

            return false;
        }

        public static bool IsSurfacePolarityHazard(float x, float z)
        {
            if (InCircle(x, z, -280f, -120f, 8.2f)) return true;
            if (InCircle(x, z, 280f, -120f, 8.2f)) return true;
            if (InCircle(x, z, -126f, 20f, 7.6f)) return true;
            if (InCircle(x, z, 126f, 20f, 7.6f)) return true;
            if (InCircle(x, z, -308f, 88f, 7.8f)) return true;
            if (InCircle(x, z, 308f, 88f, 7.8f)) return true;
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

            // 1. Portao Sul da Penumbra (Spawn: 0, -390, Y = 0.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 0f, -390f, 92f, 64f))
                TryPlate(0.0f);

            // 2. Crista da Penumbra em S continua do Sul (-390) ao Norte (245)
            if (z >= -355f && z <= 238f)
            {
                float ridgeX = SamplePenumbraRidgeCenterX(z);
                float t = Clamp01((z - (-355f)) / 593f);
                float halfW = (Math.Abs(z) < 120f) ? 62f : 38f;
                if (Math.Abs(x - ridgeX) <= halfW)
                    TryPlate(Lerp(0.0f, 4.4f, t));
            }

            // Ampla praca central do Altar da Penumbra (0, 0, Y = 2.4m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 0f, 0f, 108f, 96f))
                TryPlate(2.4f);

            // 3. HEMISFERIO OESTE — Acropole de Marmore Solar
            // Ponte Sul -> Patio da Aurora Solar
            TryCapsuleBridge(-34f, -365f, -182f, -290f, 24f, 0.0f, 1.0f);
            // Patio da Aurora Solar (SO: -240, -260, Y = 1.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -240f, -260f, 128f, 102f))
                TryPlate(1.0f);
            // Arco SO -> Colunatas Oeste
            TryCapsuleBridge(-265f, -178f, -322f, -86f, 26f, 1.0f, 2.0f);
            // Colunatas de Marmore Incandescente (Oeste: -335, 10, Y = 2.0m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -335f, 10f, 114f, 140f))
                TryPlate(2.0f);
            // Ponte transversal Oeste <-> Crista da Penumbra
            TryCapsuleBridge(-252f, 6f, -54f, 4f, 24f, 2.0f, 2.4f);
            // Arco Oeste -> Jardins Solares da Irma Orla (NO)
            TryCapsuleBridge(-306f, 112f, -248f, 198f, 24f, 2.0f, 3.4f);
            // Jardins Solares da Irma Orla (NO: -225, 250, Y = 3.4m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, -225f, 250f, 124f, 98f))
                TryPlate(3.4f);
            // Ponte NO -> Antecamara Norte
            TryCapsuleBridge(-145f, 258f, -44f, 250f, 22f, 3.4f, 4.4f);

            // 4. HEMISFERIO LESTE — Catacumbas de Obsidiana Congelada
            // Ponte Sul -> Bosques Petrificados da Noite
            TryCapsuleBridge(34f, -365f, 182f, -280f, 24f, 0.0f, 1.4f);
            // Bosques Petrificados da Noite (SE: 240, -250, Y = 1.4m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 240f, -250f, 128f, 102f))
                TryPlate(1.4f);
            // Arco SE -> Catacumbas Leste
            TryCapsuleBridge(268f, -168f, 322f, -72f, 26f, 1.4f, 2.6f);
            // Catacumbas de Obsidiana Congelada (Leste: 335, 25, Y = 2.6m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 335f, 25f, 114f, 140f))
                TryPlate(2.6f);
            // Ponte transversal Leste <-> Crista da Penumbra
            TryCapsuleBridge(252f, 12f, 54f, 6f, 24f, 2.6f, 2.4f);
            // Ponte NE -> Antecamara Norte
            TryCapsuleBridge(292f, 124f, 168f, 232f, 24f, 2.6f, 3.8f);
            TryCapsuleBridge(168f, 232f, 46f, 250f, 22f, 3.8f, 4.4f);

            // 5. Antecamara do Portao de Obsidiana (0, 245, Y = 4.4m)
            if (PlanetaryHabitatSystem.InEllipse(x, z, 0f, 245f, 84f, 40f))
                TryPlate(4.4f);

            // 6. Viaduto unico do Portao de Obsidiana -> Catedral do Anel do Eclipse (Z 266..304)
            TryCapsuleBridge(0f, 262f, 0f, 304f, 22f, 4.4f, 5.0f);

            // 7. Catedral do Anel do Eclipse (Arena Norte: 0, 350, R = 58m, Y = 5.0m)
            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius))
                TryPlate(5.0f);

            // 8. 4 Grandes Calcadas Exteriores (N/S/L/O, 72m de largura ate ±980m)
            if (Math.Abs(x) <= CausewayHalfWidthMeters && z <= -438f && z >= -CausewayOuterExtentMeters)
                TryPlate(0.0f);
            if (Math.Abs(z - 10f) <= CausewayHalfWidthMeters && x <= -430f && x >= -CausewayOuterExtentMeters)
                TryPlate(2.0f);
            if (Math.Abs(z - 25f) <= CausewayHalfWidthMeters && x >= 430f && x <= CausewayOuterExtentMeters)
                TryPlate(2.6f);
            if (Math.Abs(x) <= CausewayHalfWidthMeters && z >= OuterRingInnerRadiusMeters && z <= CausewayOuterExtentMeters)
                TryPlate(1.8f);

            // 9. Anel do Horizonte Yin-Yang caminhavel (R = 505..920m, fora da pegada da Cidadela Norte)
            if (IsOuterHorizonRing(x, z))
                TryPlate(SampleOuterRingBaseY(x, z));

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        public static bool IsOuterCauseway(float x, float z)
        {
            float hw = CausewayHalfWidthMeters;
            return (Math.Abs(x) <= hw && z <= -438f && z >= -CausewayOuterExtentMeters)
                || (Math.Abs(z - 10f) <= hw && x <= -430f && x >= -CausewayOuterExtentMeters)
                || (Math.Abs(z - 25f) <= hw && x >= 430f && x <= CausewayOuterExtentMeters)
                || (Math.Abs(x) <= hw && z >= OuterRingInnerRadiusMeters && z <= CausewayOuterExtentMeters);
        }

        public static bool IsOuterHorizonRing(float x, float z)
        {
            if (PlanetaryHabitatSystem.InEllipse(x, z, 0f, 452f, 54f, 50f))
                return false;
            float rSq = x * x + z * z;
            return rSq >= OuterRingInnerRadiusMeters * OuterRingInnerRadiusMeters
                && rSq <= OuterRingOuterRadiusMeters * OuterRingOuterRadiusMeters;
        }

        public static float SampleOuterRingBaseY(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            float ridgeX = SamplePenumbraRidgeCenterX(z);
            float signed = x - ridgeX;
            float solarSide = PlanetaryHabitatSystem.Smoothstep(140f, -140f, signed);
            float obsidianSide = 1f - solarSide;

            float southLift = PlanetaryHabitatSystem.Smoothstep(-620f, -180f, z);
            float baseY = southLift * Lerp(2.6f, 2.0f, solarSide);

            float causewayDist = SampleCausewayDistanceAndY(x, z, out float causewayY);
            float causewayBlend = 1f - PlanetaryHabitatSystem.Smoothstep(CausewayHalfWidthMeters, 118f, causewayDist);
            baseY = Lerp(baseY, causewayY, causewayBlend);

            float ringInnerFade = PlanetaryHabitatSystem.Smoothstep(OuterRingInnerRadiusMeters, OuterRingInnerRadiusMeters + 43f, r);
            float ringOuterFade = 1f - PlanetaryHabitatSystem.Smoothstep(OuterRingOuterRadiusMeters - 45f, OuterRingOuterRadiusMeters, r);
            float causewayClear = PlanetaryHabitatSystem.Smoothstep(CausewayHalfWidthMeters + 4f, 118f, causewayDist);
            float reliefMask = ringInnerFade * ringOuterFade * causewayClear;

            // Gentle Solar West stepped marble terraces (low grade for smooth mounts and monsters)
            float solarFbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0045f + 2.3f, z * 0.0045f - 1.7f, 811, 3);
            float terracePhase = (r - 500f) * 0.012f + (solarFbm - 0.5f) * 0.9f;
            float tFloor = (float)Math.Floor(terracePhase);
            float tFrac = terracePhase - tFloor;
            float tStep = PlanetaryHabitatSystem.Smoothstep(0.55f, 0.95f, tFrac);
            float solarRelief = (float)Math.Sin((tFloor + tStep) * 1.15f) * 0.95f * solarSide;

            // Undulating Obsidian East basalt shelves (low grade for smooth mounts and monsters)
            float obsFbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0062f - 4.1f, z * 0.0062f + 5.3f, 829, 3);
            float obsWave = (float)Math.Sin((r * 0.014f) + obsFbm * 2.2f) * 0.85f;
            float obsRelief = ((obsFbm - 0.48f) * 2.1f + obsWave * 0.55f) * obsidianSide;

            // S-curve Penumbra seam channel and twin flanking twilight crests
            float absRidge = Math.Abs(signed);
            float seamLip = (1f - PlanetaryHabitatSystem.Smoothstep(0f, 34f, Math.Abs(absRidge - 74f))) * 0.85f;
            float seamChannel = -(1f - PlanetaryHabitatSystem.Smoothstep(18f, 52f, absRidge)) * 0.55f;

            return baseY + (solarRelief + obsRelief + seamLip + seamChannel) * reliefMask;
        }

        public static float SampleTerrainVisualY(float x, float z)
        {
            float baseDrop = IsEclipseAbyssOrChasm(x, z) ? -14.0f : -6.8f;
            float ridgeX = SamplePenumbraRidgeCenterX(z);
            float polarWave = (float)(Math.Sin((x - ridgeX) * 0.015f) * 2.2f);
            float noise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.008f - 5f, z * 0.008f + 9f, 808, 3) * 3.8f - 1.9f;
            float innerY = baseDrop + polarWave + noise;

            float r = (float)Math.Sqrt(x * x + z * z);
            if (r <= 460f)
                return innerY;

            // Smooth transition from inner ±460m basin up to the walkable Outer Yin-Yang Horizon Ring
            float outerRingY = SampleOuterRingBaseY(x, z);
            float ringBlend = PlanetaryHabitatSystem.Smoothstep(460f, OuterRingInnerRadiusMeters, r);
            float y = Lerp(innerY, outerRingY, ringBlend);

            // Slight bed recess directly under the 4 paved causeway decks to eliminate z-fighting
            float causewayDist = SampleCausewayDistanceAndY(x, z, out _);
            float edge = Math.Max(Math.Abs(x), Math.Abs(z));
            if (edge <= CausewayOuterExtentMeters + 6f)
            {
                float bedMask = (1f - PlanetaryHabitatSystem.Smoothstep(CausewayHalfWidthMeters, CausewayHalfWidthMeters + 14f, causewayDist))
                    * PlanetaryHabitatSystem.Smoothstep(450f, OuterRingInnerRadiusMeters, r)
                    * (1f - PlanetaryHabitatSystem.Smoothstep(CausewayOuterExtentMeters - 6f, CausewayOuterExtentMeters + 6f, edge));
                y -= bedMask * 0.25f;
            }

            // Perimeter basalt/solar rim near R = 920..990m (parted cleanly around N/S/E/W causeways)
            float rimRise = PlanetaryHabitatSystem.Smoothstep(OuterRingOuterRadiusMeters, 962f, r);
            if (rimRise > 0.001f)
            {
                float causewayOpen = PlanetaryHabitatSystem.Smoothstep(CausewayHalfWidthMeters + 2f, 118f, causewayDist);
                float rimTaper = 1f - PlanetaryHabitatSystem.Smoothstep(962f, 998f, edge);
                float solarSide = PlanetaryHabitatSystem.Smoothstep(120f, -120f, x - ridgeX);
                float rimNoise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.009f + 1.5f, z * 0.009f - 3.7f, 853, 3);
                float rimHeight = Lerp(14.5f + rimNoise * 9.0f, 11.5f + rimNoise * 6.5f, solarSide);
                y += rimRise * rimTaper * causewayOpen * rimHeight;
            }

            // Smoothly taper extreme perimeter edges into the EndlessHorizonVista skirt (-2.5m)
            float edgeTaper = PlanetaryHabitatSystem.Smoothstep(964f, 998f, edge);
            if (edgeTaper > 0.001f)
                y = Lerp(y, -2.5f, edgeTaper);

            return y;
        }

        private static float SampleCausewayDistanceAndY(float x, float z, out float causewayY)
        {
            float dS = DistanceToSegment(x, z, 0f, -438f, 0f, -CausewayOuterExtentMeters);
            float dW = DistanceToSegment(x, z, -430f, 10f, -CausewayOuterExtentMeters, 10f);
            float dE = DistanceToSegment(x, z, 430f, 25f, CausewayOuterExtentMeters, 25f);
            float dN = DistanceToSegment(x, z, 0f, OuterRingInnerRadiusMeters, 0f, CausewayOuterExtentMeters);

            float bestD = dS;
            causewayY = 0.0f;
            if (dW < bestD) { bestD = dW; causewayY = 2.0f; }
            if (dE < bestD) { bestD = dE; causewayY = 2.6f; }
            if (dN < bestD) { bestD = dN; causewayY = 1.8f; }
            return bestD;
        }

        private static float DistanceToSegment(float x, float z, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax;
            float abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 1e-6f) return (float)Math.Sqrt((x - ax) * (x - ax) + (z - az) * (z - az));
            float t = Clamp01(((x - ax) * abx + (z - az) * abz) / lenSq);
            float px = ax + abx * t;
            float pz = az + abz * t;
            float dx = x - px;
            float dz = z - pz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static (float x, float z, string label) GetNextObjectiveWaypoint(EclipsePerpetuoProgress p)
        {
            if (p == null) return (SeleneNpcX, SeleneNpcZ, "GEMEOS");
            if (p.Chapter08Completed || p.PolarityCrystalClaimed)
                return (ExtractionX, ExtractionZ, "EXTRACAO");
            if (p.VanguardBossDefeated)
                return (PolarityAltarX, PolarityAltarZ, "CRISTAL 7");
            if (!p.TwinsRecruited)
                return (SeleneNpcX, SeleneNpcZ, "GEMEOS");
            if (!p.SolarReflectorsAligned)
                return (-348f, 22f, "REFLETOR SOLAR");
            if (!p.ShadowAnchorsLocked)
                return (348f, 12f, "ANCORA SOMBRA");
            if (!p.StablePenumbraCreated)
                return (0f, 10f, "ALTAR PENUMBRA");
            if (p.DilemmaChoice == EclipsePerpetuoDilemmaChoice.None)
                return (IrmaOrlaNpcX, IrmaOrlaNpcZ, "IRMA ORLA");
            return (ArenaCenterX, ArenaCenterZ, "VANGUARDA");
        }

        public static List<EclipsePerpetuoAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<EclipsePerpetuoAssetSlotSpec>(128);

            void AddSlot(
                string id, EclipsePerpetuoAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                EclipsePerpetuoInteractKind interact = EclipsePerpetuoInteractKind.None,
                string refId = "", float radius = 4.6f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new EclipsePerpetuoAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"Models/EclipsePerpetuo/{dropIn}",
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
            AddSlot("CP_01_MarbleCourt", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint01X, Checkpoint01Z, 25f, 2.6f, 3.0f, 2.6f, solid: true,
                EclipsePerpetuoInteractKind.Checkpoint, EclipsePerpetuoIds.Checkpoint01MarbleCourt, 4.8f,
                "Ativar Checkpoint · Portao Sul da Penumbra", "Activate Checkpoint · South Penumbra Gate");

            AddSlot("CP_02_PenumbraAltar", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint02X, Checkpoint02Z, 65f, 2.6f, 3.0f, 2.6f, solid: true,
                EclipsePerpetuoInteractKind.Checkpoint, EclipsePerpetuoIds.Checkpoint02PenumbraAltar, 4.8f,
                "Ativar Checkpoint · Colunatas Solares", "Activate Checkpoint · Solar Colonnades");

            AddSlot("CP_04_PenumbraRidge", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint04X, Checkpoint04Z, 0f, 2.6f, 3.0f, 2.6f, solid: true,
                EclipsePerpetuoInteractKind.Checkpoint, Checkpoint04PenumbraRidgeId, 4.8f,
                "Ativar Checkpoint · Crista da Penumbra", "Activate Checkpoint · Penumbra Ridge");

            AddSlot("CP_05_NightGrove", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint05X, Checkpoint05Z, -45f, 2.6f, 3.0f, 2.6f, solid: true,
                EclipsePerpetuoInteractKind.Checkpoint, Checkpoint05NightGroveId, 4.8f,
                "Ativar Checkpoint · Bosques da Noite", "Activate Checkpoint · Petrified Night Grove");

            AddSlot("CP_03_ObsidianGate", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint03X, Checkpoint03Z, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                EclipsePerpetuoInteractKind.Checkpoint, EclipsePerpetuoIds.Checkpoint03ObsidianGate, 4.8f,
                "Ativar Checkpoint · Portao de Obsidiana", "Activate Checkpoint · Obsidian Gate");

            AddSlot("Beacon_MothershipExtract", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_extraction", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ExtractionX, ExtractionZ, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                EclipsePerpetuoInteractKind.MothershipExtractionPad, "extract_mothership", 5.6f,
                "Retornar a Nave-Mae Planetaria (Ato IX)", "Return to Planetary Mothership (Act IX)");

            AddSlot("NPC_SeleneVaelor", EclipsePerpetuoAssetCategory.Npc,
                "NPCs/npc_selene_vaelor", "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor",
                SeleneNpcX, SeleneNpcZ, -140f, 1.0f, 1.85f, 1.0f, solid: false,
                EclipsePerpetuoInteractKind.TwinsCompanion, EclipsePerpetuoIds.SeleneHeroKey, 5.4f,
                "Conversar com Selene & Noxian Vaelor (Gemeos da Anomalia)", "Speak with Selene & Noxian Vaelor (Twins of the Anomaly)");

            AddSlot("NPC_NoxianVaelor_Static", EclipsePerpetuoAssetCategory.Npc,
                "NPCs/npc_noxian_vaelor", "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor",
                NoxianNpcX, NoxianNpcZ, -150f, 1.0f, 1.88f, 1.0f, solid: false,
                EclipsePerpetuoInteractKind.TwinsCompanion, EclipsePerpetuoIds.NoxianHeroKey, 5.4f,
                "Conversar com Noxian Vaelor (Gemeo da Sombra)", "Speak with Noxian Vaelor (Twin of Shadow)");

            AddSlot("NPC_IrmaOrla", EclipsePerpetuoAssetCategory.Npc,
                "NPCs/npc_irma_orla", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                IrmaOrlaNpcX, IrmaOrlaNpcZ, 125f, 1.1f, 1.82f, 1.1f, solid: false,
                EclipsePerpetuoInteractKind.IrmaOrlaDilemma, EclipsePerpetuoIds.IrmaOrlaNpcId, 5.6f,
                "Proteger Guardia Irma Orla · Dilema Moral", "Protect Guardian Sister Orla · Moral Dilemma");

            // Enigma: A Balanca do Terceiro Equilibrio
            AddSlot("Enigma_SolarReflector", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_solar_reflector", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                -348f, 22f, 90f, 4.2f, 5.0f, 4.2f, solid: true,
                EclipsePerpetuoInteractKind.SolarReflector, "solar_reflector", 5.8f,
                "Alinhar Refletor Solar de Selene (+25 Luz)", "Align Selene's Solar Reflector (+25 Light)");

            AddSlot("Enigma_ShadowAnchor", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_shadow_anchor", "Models/VaelMora/labirinto_ancora_de_luz",
                348f, 12f, -90f, 3.8f, 4.8f, 3.8f, solid: true,
                EclipsePerpetuoInteractKind.ShadowAnchor, "shadow_anchor", 5.8f,
                "Travamento da Ancora de Sombra de Noxian (+25 Sombra)", "Lock Noxian's Shadow Anchor (+25 Shadow)");

            AddSlot("Enigma_PenumbraAltar", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_penumbra_altar", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                0f, 10f, 0f, 4.6f, 4.8f, 4.6f, solid: true,
                EclipsePerpetuoInteractKind.PenumbraAltar, "penumbra_altar", 6.4f,
                "Altar da Penumbra · Balancear Luz e Sombra", "Penumbra Altar · Balance Light & Shadow");

            AddSlot("Fountain_Twilight", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                -372f, -32f, 60f, 4.2f, 3.4f, 4.2f, solid: true,
                EclipsePerpetuoInteractKind.TwilightHealingFountain, "twilight_fountain_08b", 5.2f,
                "Fonte da Aurora (100% HP/MP Restaurados)", "Dawn Fountain (100% HP/MP Restored)");

            AddSlot("Gate_ObsidianSanctum", EclipsePerpetuoAssetCategory.Interactive,
                "Architecture/arch_eclipse_obsidian_gate", "Models/VaelMora/portao_de_luz_arco",
                ObsidianGateX, ObsidianGateZ, 0f, 14.5f, 10.6f, 4.0f, solid: true,
                EclipsePerpetuoInteractKind.ObsidianSanctumGate, "gate_obsidian_sanctum", 8.2f,
                "Abrir Portao de Obsidiana da Penumbra", "Open Obsidian Penumbra Gate");

            AddSlot("SuperChest_01_PolarVault", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_super_chest", "Models/KharDun/super_treasure_chest_anu",
                46f, 252f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                EclipsePerpetuoInteractKind.SuperChest, EclipsePerpetuoIds.SuperChest01PolarVault, 4.4f,
                "Abrir Super Bau do Cofre Polar", "Open Polar Vault Super Chest");

            AddSlot("Altar_PolarityCrystal07", EclipsePerpetuoAssetCategory.Interactive,
                "Props/prop_eclipse_crystal_07", "Models/Crystals/cristal_destino_07",
                PolarityAltarX, PolarityAltarZ, 0f, 2.6f, 4.5f, 2.6f, solid: false,
                EclipsePerpetuoInteractKind.PolarityCrystalAltar, EclipsePerpetuoIds.DestinyCrystalItemId, 5.8f,
                "Fundir Fragmentos 7A & 7B — Cristal da Polaridade (7/7)", "Fuse Fragments 7A & 7B — Polarity Crystal (7/7)");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL YIN-YANG (MARMORE SOLAR & OBSIDIANA UMBRAL)
            // =========================================================================
            AddSlot("Landmark_EclipseCitadel", EclipsePerpetuoAssetCategory.Architecture,
                "Architecture/arch_eclipse_citadel",
                "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                0f, 452f, 180f, 82f, 128f, 82f, solid: false, yOverride: -2f);

            AddSlot("Arch_SouthGate_Center", EclipsePerpetuoAssetCategory.Bridge,
                "Architecture/arch_eclipse_portal", "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                0f, -338f, 0f, 20f, 13f, 5f);
            AddSlot("Arch_SolarEntry_W", EclipsePerpetuoAssetCategory.Bridge,
                "Architecture/arch_eclipse_solar_portal", "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                -182f, -290f, 62f, 18f, 12f, 5f);
            AddSlot("Arch_UmbralEntry_E", EclipsePerpetuoAssetCategory.Bridge,
                "Architecture/arch_eclipse_umbral_portal", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                182f, -280f, -62f, 18f, 12f, 5f);
            AddSlot("Arch_NorthGate_W", EclipsePerpetuoAssetCategory.Architecture,
                "Architecture/arch_eclipse_stained_w", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                -52f, 250f, 85f, 13f, 12f, 4f);
            AddSlot("Arch_NorthGate_E", EclipsePerpetuoAssetCategory.Architecture,
                "Architecture/arch_eclipse_stained_e", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                52f, 250f, -85f, 13f, 12f, 4f);

            // Estatuas dos Guardioes Alados e Sabios de ANU
            AddSlot("Statue_Guardian_SW", EclipsePerpetuoAssetCategory.Statue,
                "Props/prop_guardian_sw", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                -38f, -384f, 25f, 4.4f, 8.2f, 4.4f, solid: true);
            AddSlot("Statue_Guardian_SE", EclipsePerpetuoAssetCategory.Statue,
                "Props/prop_guardian_se", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                38f, -384f, -25f, 4.4f, 8.2f, 4.4f, solid: true);
            AddSlot("Statue_Sage_Arena_W", EclipsePerpetuoAssetCategory.Statue,
                "Props/prop_sage_w", "Models/VaelMora/estatua_sabio_anu",
                -42f, 350f, 90f, 5.4f, 10.8f, 5.4f, solid: true);
            AddSlot("Statue_Sage_Arena_E", EclipsePerpetuoAssetCategory.Statue,
                "Props/prop_sage_e", "Models/VaelMora/estatua_sabio_anu",
                42f, 350f, -90f, 5.4f, 10.8f, 5.4f, solid: true);
            AddSlot("Statue_Orla_Watch", EclipsePerpetuoAssetCategory.Statue,
                "Props/prop_orla_guardian", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                -268f, 290f, 145f, 4.8f, 9.0f, 4.8f, solid: true);

            // Obeliscos Solares (Oeste) e Umbrais (Leste)
            float[,] obeliskCoords =
            {
                { -296f, -296f, 15f }, { -392f, -42f, 15f }, { -392f, 76f, -15f }, { -276f, 224f, 40f },
                { 296f, -286f, -15f }, { 392f, -36f, -15f }, { 392f, 82f, 15f }, { 256f, 174f, -40f },
                { -44f, 386f, 35f }, { 44f, 386f, -35f }, { -126f, 42f, 20f }, { 126f, -42f, -20f }
            };
            for (int i = 0; i < obeliskCoords.GetLength(0); i++)
            {
                string fb = obeliskCoords[i, 0] < 0f
                    ? "Models/Stage01Props/prop_orange_crystal_01"
                    : "Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire";
                AddSlot($"Obelisk_Polarity_{i + 1:00}", EclipsePerpetuoAssetCategory.Crystal,
                    "Props/prop_polarity_obelisk", fb,
                    obeliskCoords[i, 0], obeliskCoords[i, 1], obeliskCoords[i, 2],
                    5.6f, 13.5f + (i % 2) * 2.5f, 5.6f, solid: true);
            }

            // Colunas Corintias ao longo da Acropole Solar e da Crista da Penumbra
            float[,] pillarCoords =
            {
                { -58f, -396f, 0f }, { 58f, -396f, 0f },
                { -210f, -298f, 0f }, { -272f, -214f, 0f },
                { -302f, -66f, 0f }, { -302f, 92f, 0f },
                { -68f, -52f, 0f }, { 68f, -52f, 0f },
                { -68f, 58f, 0f }, { 68f, 58f, 0f },
                { -26f, 224f, 0f }, { 26f, 224f, 0f },
                { -28f, 314f, 0f }, { 28f, 314f, 0f }
            };
            for (int i = 0; i < pillarCoords.GetLength(0); i++)
            {
                AddSlot($"Pillar_Sanctuary_{i + 1:00}", EclipsePerpetuoAssetCategory.Architecture,
                    "Architecture/arch_pillar", "Models/AureaNexo/Architecture/arch_pillar_corinthian",
                    pillarCoords[i, 0], pillarCoords[i, 1], pillarCoords[i, 2],
                    3.8f, 12.2f, 3.8f, solid: true);
            }

            float[,] lampCoords =
            {
                { -16f, -356f, 0f }, { 16f, -356f, 0f },
                { -22f, -18f, 0f }, { 22f, -18f, 0f },
                { -22f, 34f, 0f }, { 22f, 34f, 0f },
                { -318f, 18f, 0f }, { 318f, 18f, 0f },
                { -216f, 228f, 0f }, { 216f, -276f, 0f }
            };
            for (int i = 0; i < lampCoords.GetLength(0); i++)
            {
                AddSlot($"Lamp_Twilight_{i + 1:00}", EclipsePerpetuoAssetCategory.Prop,
                    "Props/prop_lamp", "Models/AureaNexo/Props/prop_imperial_gold_street_lamp",
                    lampCoords[i, 0], lampCoords[i, 1], lampCoords[i, 2],
                    1.6f, 4.8f, 1.6f, solid: true);
            }

            // Basalto monumental no horizonte em ambos os hemisferios
            float[,] buttressCoords =
            {
                { -445f, -340f, 12f }, { 445f, -320f, -28f },
                { -455f, 18f, 88f }, { 455f, 24f, -86f },
                { -415f, 310f, 42f }, { 415f, 300f, -42f },
                { -185f, 415f, 25f }, { 185f, 415f, -25f }
            };
            for (int i = 0; i < buttressCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_HorizonBasalt_{i + 1:00}", EclipsePerpetuoAssetCategory.Prop,
                    "Props/prop_basalt", "Models/KharDun/prop_basalt_columns",
                    buttressCoords[i, 0], buttressCoords[i, 1], buttressCoords[i, 2],
                    26f, 34f, 26f, solid: false, yOverride: -6f);
            }

            AddSlot("Prop_PendulumCore_North", EclipsePerpetuoAssetCategory.Prop,
                "Props/prop_pendulum", "Models/VaelMora/templo_nucleo_pendulo",
                0f, 418f, 180f, 18f, 28f, 18f, solid: false, yOverride: 10f);

            AddSlot("Prop_SolarCrystalCluster_W1", EclipsePerpetuoAssetCategory.Crystal,
                "Props/prop_solar_cluster", "Models/Stage01Props/prop_orange_crystal_02",
                -382f, 18f, 25f, 7.2f, 8.6f, 7.2f, solid: true);
            AddSlot("Prop_SolarCrystalCluster_W2", EclipsePerpetuoAssetCategory.Crystal,
                "Props/prop_solar_cluster_2", "Models/Stage01Props/prop_orange_crystal_02",
                -288f, -246f, -35f, 6.4f, 7.8f, 6.4f, solid: true);
            AddSlot("Prop_UmbralCrystalCluster_E1", EclipsePerpetuoAssetCategory.Crystal,
                "Props/prop_umbral_cluster", "Models/VaelMora/abismo_cristal_ressonante",
                382f, -28f, -25f, 7.2f, 8.6f, 7.2f, solid: true);
            AddSlot("Prop_UmbralCrystalCluster_E2", EclipsePerpetuoAssetCategory.Crystal,
                "Props/prop_umbral_cluster_2", "Models/VaelMora/abismo_cristal_ressonante",
                298f, -264f, 35f, 6.4f, 7.8f, 6.4f, solid: true);

            return list;
        }

        public static List<EclipsePerpetuoEnemySpawnSpec> GetEnemySpawns()
        {
            const string mKnight = "Models/Monsters/monster_eclipse_hollow_knight";
            const string mInq = "Models/Monsters/monster_shadow_inquisitor";
            const string mPal = "Models/Monsters/monster_abyssal_paladin";
            const string mHound = "Models/Monsters/monster_obsidian_hound";

            var list = new List<EclipsePerpetuoEnemySpawnSpec>(26)
            {
                // --- Portao Sul & Crista da Penumbra (S -> Centro, 6 mobs, Lv. 83-85) ---
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_01", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Cavaleiro Oco do Crepusculo", DisplayNameEn = "Twilight Hollow Knight", Zone = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo, Level = 83, PosX = -18f, PosZ = -312f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.3f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_02", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Inquisidor da Penumbra", DisplayNameEn = "Penumbra Inquisitor", Zone = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo, Level = 83, PosX = -42f, PosZ = -238f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.25f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_03", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Sentinela de Marmore Negro", DisplayNameEn = "Black Marble Sentinel", Zone = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo, Level = 84, PosX = -68f, PosZ = -142f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin", FallbackModelPath = mPal, VisualHeightMeters = 2.4f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_04", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Acolito do Eclipse", DisplayNameEn = "Eclipse Acolyte", Zone = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo, Level = 84, PosX = -32f, PosZ = -48f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.2f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_05", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Cao de Obsidiana Solar", DisplayNameEn = "Solar Obsidian Hound", Zone = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo, Level = 85, PosX = 36f, PosZ = 38f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_obsidian_hound", FallbackModelPath = mHound, VisualHeightMeters = 1.95f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_06", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Guarda da Crista Norte", DisplayNameEn = "North Ridge Warden", Zone = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo, Level = 85, PosX = 62f, PosZ = 148f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.35f },

                // --- Acropole de Marmore Solar (SO -> Oeste, 5 mobs, Lv. 84-85) ---
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_07", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Sentinela da Aurora", DisplayNameEn = "Dawn Sentinel", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 84, PosX = -212f, PosZ = -268f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.3f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_08", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Cao Solar de Marmore", DisplayNameEn = "Solar Marble Hound", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 84, PosX = -278f, PosZ = -196f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_obsidian_hound", FallbackModelPath = mHound, VisualHeightMeters = 2.0f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_12", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Guardiao Solar Cego", DisplayNameEn = "Blinded Solar Guardian", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 85, PosX = -318f, PosZ = -58f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.35f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_13", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Paladino da Luz Excessiva", DisplayNameEn = "Excess-Light Paladin", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 85, PosX = -346f, PosZ = 62f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin", FallbackModelPath = mPal, VisualHeightMeters = 2.5f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_14", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Arauto Incandescente", DisplayNameEn = "Incandescent Herald", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 85, PosX = -202f, PosZ = 8f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.25f },

                // --- Jardins Solares da Irma Orla (NO, 3 mobs, Lv. 86) ---
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_15", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Vigia dos Jardins Solares", DisplayNameEn = "Solar Gardens Watchman", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 86, PosX = -266f, PosZ = 198f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.35f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_16", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Cavaleiro do Mirante Dourado", DisplayNameEn = "Golden Overlook Knight", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 86, PosX = -196f, PosZ = 248f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin", FallbackModelPath = mPal, VisualHeightMeters = 2.4f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_17", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Espreitador da Ponte NO", DisplayNameEn = "NW Bridge Stalker", Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar, Level = 86, PosX = -126f, PosZ = 254f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.25f },

                // --- Bosques Petrificados SE & Catacumbas Leste (7 mobs + 1 Mini-Boss, Lv. 84-87) ---
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_18", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Sombra do Bosque Gelado", DisplayNameEn = "Frozen Grove Shade", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 84, PosX = 204f, PosZ = -268f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.25f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_19", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Cao das Catacumbas", DisplayNameEn = "Catacomb Hound", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 84, PosX = 282f, PosZ = -224f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_obsidian_hound", FallbackModelPath = mHound, VisualHeightMeters = 2.0f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_20", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Inquisidor do Abismo", DisplayNameEn = "Abyssal Inquisitor", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 85, PosX = 312f, PosZ = -68f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.3f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_21", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Guarda de Obsidiana Congelada", DisplayNameEn = "Frozen Obsidian Guard", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 85, PosX = 342f, PosZ = -26f, PatrolRadius = 9f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.35f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_22", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Sentinela da Ancora Sombria", DisplayNameEn = "Shadow Anchor Sentinel", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 85, PosX = 204f, PosZ = 10f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.3f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_23", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Paladino da Noite Eterna", DisplayNameEn = "Eternal Night Paladin", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 86, PosX = 266f, PosZ = 148f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin", FallbackModelPath = mPal, VisualHeightMeters = 2.45f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_24", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Vigia da Ponte NE", DisplayNameEn = "NE Bridge Watcher", Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 86, PosX = 152f, PosZ = 232f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.35f },
                new EclipsePerpetuoEnemySpawnSpec
                {
                    SpawnId = "eclipse_mob_09", SpeciesId = HollowKnightSpeciesId,
                    DisplayNamePt = "Soberano Menor das Sombras", DisplayNameEn = "Lesser Shadow Sovereign",
                    Zone = EclipsePerpetuoZoneId.Zone08c_AlaAbissal, Level = 87,
                    IsMiniBoss = true,
                    PosX = 332f, PosZ = 82f, PatrolRadius = 7f,
                    DropInModelPath = "Models/EclipsePerpetuo/Bosses/boss_eclipse_shadow_warden",
                    FallbackModelPath = mPal, VisualHeightMeters = 3.7f
                },

                // --- Antecamara & Catedral do Anel do Eclipse (N, 3 mobs + Chefe Final, Lv. 86-88) ---
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_10", SpeciesId = HollowKnightSpeciesId, DisplayNamePt = "Escolta de Obsidiana", DisplayNameEn = "Obsidian Escort", Zone = EclipsePerpetuoZoneId.Zone08d_MotorDaPenumbra, Level = 86, PosX = -32f, PosZ = 228f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight", FallbackModelPath = mKnight, VisualHeightMeters = 2.4f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_11", SpeciesId = UmbralInquisitorSpeciesId, DisplayNamePt = "Arauto da Penumbra", DisplayNameEn = "Penumbra Herald", Zone = EclipsePerpetuoZoneId.Zone08d_MotorDaPenumbra, Level = 86, PosX = 32f, PosZ = 228f, PatrolRadius = 8f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor", FallbackModelPath = mInq, VisualHeightMeters = 2.4f },
                new EclipsePerpetuoEnemySpawnSpec { SpawnId = "eclipse_mob_25", SpeciesId = SolarSentinelSpeciesId, DisplayNamePt = "Vigia do Portao Polar", DisplayNameEn = "Polar Gate Warden", Zone = EclipsePerpetuoZoneId.Zone08d_MotorDaPenumbra, Level = 86, PosX = 0f, PosZ = 262f, PatrolRadius = 7f, DropInModelPath = "Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin", FallbackModelPath = mPal, VisualHeightMeters = 2.5f },
                new EclipsePerpetuoEnemySpawnSpec
                {
                    SpawnId = "eclipse_boss_bicephalous_vanguard", SpeciesId = EclipsePerpetuoIds.BicephalousVanguardBossId,
                    DisplayNamePt = "Vanguarda Bicefala do Eclipse", DisplayNameEn = "Bicephalous Vanguard of the Eclipse",
                    Zone = EclipsePerpetuoZoneId.Zone08d_MotorDaPenumbra, Level = 88,
                    IsFinalBoss = true,
                    PosX = 0f, PosZ = 354f, PatrolRadius = 10f,
                    DropInModelPath = "Models/EclipsePerpetuo/Bosses/boss_eclipse_bicephalous_vanguard",
                    FallbackModelPath = mPal, VisualHeightMeters = 4.4f
                }
            };

            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (sp != null && !sp.IsMiniBoss && !sp.IsFinalBoss)
                {
                    sp.Level = MapDepthLevelRules.ComputeLinearDepthLevel(
                        sp.PosX, sp.PosZ, DefaultSpawnX, DefaultSpawnZ, 80f, 670f, 83, 86);
                }
            }
            return list;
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
