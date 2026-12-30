using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.CoracaoAnu
{
    public enum PortoLivreInteractKind
    {
        None = 0,
        Checkpoint = 1,
        MonumentInspect = 2,
        StoneMemorial = 3,
        SavedAnchorNpc = 4,
        CrewHero = 5,
        SupremeDeitiesPortal = 6,
        MothershipReturnPortal = 7
    }

    public sealed class PortoLivreCrewHeroSpec
    {
        public string HeroKey;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string RolePt;
        public string RoleEn;
        public string EpilogueLinePt;
        public string EpilogueLineEn;
        public string ModelResourcePath;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
    }

    public sealed class PortoLivreAnchorSpawnSpec
    {
        public string AnchorNpcId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string ModelResourcePath;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
    }

    public sealed class PortoLivrePropSpec
    {
        public string SlotId;
        public string FallbackResourcePath;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float YawDegrees;
        public float ExpectedSizeX;
        public float ExpectedSizeY;
        public float ExpectedSizeZ;
        public bool SolidCollider;
    }

    public sealed class PortoLivreCheckpointSpec
    {
        public string CheckpointId;
        public string LabelPt;
        public string LabelEn;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
    }

    /// <summary>
    /// Planta analitica 100% C# puro (zero UnityEngine) do <b>Epilogo - Porto Livre de ANU</b> (Scene_PortoLivreAnu, 1000m x 1000m):
    /// Capital Costeira Viva (<see cref="OpenWorldTopologyKind.RebornCoastalHarborCapital"/>) com 7 habitats,
    /// Monumento Cosmetico dinamico no centro, Jardim do Memorial de Pedra (epitafios reais),
    /// Vila dos Sobreviventes (Ancoras vivos dinamicos), Estaleiro de Dante/Vex,
    /// Jardim Vivo da Copa-Mae de Nyra e Pinaculo Astral das 22 Supremas Divindades.
    /// Todos os caminhos reutilizam exclusivamente assets reais existentes em Game/Assets/Resources/.
    /// </summary>
    public static class PortoLivreAnuWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.RebornCoastalHarborCapital;
        public const float HalfExtentMeters = 500f;
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -310f;
        public const float MonumentX = 0f;
        public const float MonumentZ = 0f;
        public const float SeaLevelY = -2.2f;

        // 5 Checkpoints oficiais para Fast-Travel [M] (preserva cp_anu_03_porto_livre)
        public const string CheckpointCentralPlaza = "cp_porto_praca_central";
        public const string CheckpointMemorial = "cp_porto_memorial";
        public const string CheckpointVillage = "cp_porto_vila";
        public const string CheckpointShipyard = "cp_porto_estaleiro";

        public static IReadOnlyList<PortoLivreCheckpointSpec> GetCheckpoints()
        {
            return new[]
            {
                new PortoLivreCheckpointSpec { CheckpointId = CoracaoAnuIds.Checkpoint03PortoLivre, LabelPt = "Cais Aberto do Porto Livre", LabelEn = "Open Harbor Quay", PosX = -24f, PosZ = -312f, YawDegrees = 20f },
                new PortoLivreCheckpointSpec { CheckpointId = CheckpointCentralPlaza, LabelPt = "Praca do Monumento Cosmico", LabelEn = "Cosmic Monument Plaza", PosX = -32f, PosZ = -24f, YawDegrees = 35f },
                new PortoLivreCheckpointSpec { CheckpointId = CheckpointMemorial, LabelPt = "Jardim do Memorial de Pedra", LabelEn = "Stone Memorial Garden", PosX = -238f, PosZ = 216f, YawDegrees = -35f },
                new PortoLivreCheckpointSpec { CheckpointId = CheckpointVillage, LabelPt = "Vila dos Sobreviventes", LabelEn = "Survivors Village", PosX = -266f, PosZ = -12f, YawDegrees = 90f },
                new PortoLivreCheckpointSpec { CheckpointId = CheckpointShipyard, LabelPt = "Estaleiro de Dante e Vex", LabelEn = "Dante & Vex Shipyard", PosX = 266f, PosZ = -12f, YawDegrees = -90f }
            };
        }

        public static IReadOnlyList<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new[]
            {
                new PlanetaryHabitatDef
                {
                    Id = "porto_cais_aberto",
                    NamePt = "Cais Aberto do Porto Livre",
                    NameEn = "Open Quay of the Free Port",
                    SubtitlePt = "Atracadouro sem portoes sob a alvorada de ANU",
                    SubtitleEn = "Gateless harbor dock under ANU's golden dawn",
                    CenterX = 0f, CenterZ = -310f, RadiusX = 115f, RadiusZ = 105f, PrimaryElevationY = 0.0f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.AnuLivingAura,
                    FogTintRgb = new HabitatRgb(0.56f, 0.72f, 0.88f),
                    GroundTintRgb = new HabitatRgb(0.86f, 0.82f, 0.74f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.92f, 0.74f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 250, ExplorerDustReward = 25, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "porto_praca_monumento",
                    NamePt = "Praca do Monumento Cosmico",
                    NameEn = "Cosmic Monument Plaza",
                    SubtitlePt = "Coracao civico da capital renascida e dos 10 herois",
                    SubtitleEn = "Civic heart of the reborn capital and the 10 heroes",
                    CenterX = 0f, CenterZ = 0f, RadiusX = 125f, RadiusZ = 125f, PrimaryElevationY = 0.8f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.AnuLivingAura,
                    FogTintRgb = new HabitatRgb(0.60f, 0.75f, 0.90f),
                    GroundTintRgb = new HabitatRgb(0.90f, 0.86f, 0.76f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.90f, 0.62f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 300, ExplorerDustReward = 30, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "porto_memorial_pedra",
                    NamePt = "Jardim do Memorial de Pedra",
                    NameEn = "Stone Memorial Garden",
                    SubtitlePt = "Santuario silencioso com os nomes de quem partiu pelo caminho",
                    SubtitleEn = "Quiet sanctuary bearing the names of those lost on the road",
                    CenterX = -240f, CenterZ = 225f, RadiusX = 115f, RadiusZ = 105f, PrimaryElevationY = 1.6f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.PenumbraHarmony,
                    FogTintRgb = new HabitatRgb(0.52f, 0.66f, 0.84f),
                    GroundTintRgb = new HabitatRgb(0.76f, 0.80f, 0.82f),
                    LightTintRgb = new HabitatRgb(0.84f, 0.90f, 1.00f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 300, ExplorerDustReward = 30, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "porto_vila_sobreviventes",
                    NamePt = "Vila dos Sobreviventes",
                    NameEn = "Survivors Village",
                    SubtitlePt = "Casas e pracas abertas habitadas pelos Ancoras salvos",
                    SubtitleEn = "Open homes and plazas inhabited by the saved Anchors",
                    CenterX = -275f, CenterZ = 0f, RadiusX = 120f, RadiusZ = 125f, PrimaryElevationY = 0.6f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                    FogTintRgb = new HabitatRgb(0.58f, 0.76f, 0.80f),
                    GroundTintRgb = new HabitatRgb(0.68f, 0.78f, 0.62f),
                    LightTintRgb = new HabitatRgb(0.96f, 0.92f, 0.72f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 350, ExplorerDustReward = 35, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "porto_estaleiro_dante",
                    NamePt = "Estaleiro e Oficinas de Dante e Vex",
                    NameEn = "Dante & Vex Shipyard",
                    SubtitlePt = "Guindastes civis e naves livres reconstruidas para exploracao",
                    SubtitleEn = "Civil cranes and free vessels refitted for exploration",
                    CenterX = 280f, CenterZ = 0f, RadiusX = 125f, RadiusZ = 125f, PrimaryElevationY = 0.5f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.GeothermalUpdraft,
                    FogTintRgb = new HabitatRgb(0.64f, 0.74f, 0.84f),
                    GroundTintRgb = new HabitatRgb(0.68f, 0.68f, 0.70f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.86f, 0.60f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 350, ExplorerDustReward = 35, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "porto_jardim_copa_mae",
                    NamePt = "Jardim Vivo da Copa-Mae",
                    NameEn = "Living Mother-Canopy Garden",
                    SubtitlePt = "Mudas de Vyr florescendo a sudoeste sob o cuidado de Nyra",
                    SubtitleEn = "Vyr seedlings blooming southwest under Nyra's care",
                    CenterX = -220f, CenterZ = -215f, RadiusX = 110f, RadiusZ = 105f, PrimaryElevationY = 0.8f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                    FogTintRgb = new HabitatRgb(0.50f, 0.76f, 0.74f),
                    GroundTintRgb = new HabitatRgb(0.38f, 0.66f, 0.44f),
                    LightTintRgb = new HabitatRgb(0.68f, 1.00f, 0.78f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 350, ExplorerDustReward = 35, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "porto_pinaculo_astral",
                    NamePt = "Pinaculo Astral das 22 Divindades",
                    NameEn = "Astral Pinnacle of the 22 Deities",
                    SubtitlePt = "Mirante norte diante do horizonte dourado do pos-jogo",
                    SubtitleEn = "Northern overlook facing the golden post-game horizon",
                    CenterX = 0f, CenterZ = 340f, RadiusX = 120f, RadiusZ = 105f, PrimaryElevationY = 3.8f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.AnuLivingAura,
                    FogTintRgb = new HabitatRgb(0.64f, 0.76f, 0.94f),
                    GroundTintRgb = new HabitatRgb(0.92f, 0.88f, 0.80f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.94f, 0.68f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 400, ExplorerDustReward = 40, IsSafeSanctuary = true
                }
            };
        }

        public static IReadOnlyList<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new[]
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_porto_01_quay",
                    HabitatId = "porto_cais_aberto",
                    PosX = 48f, PosZ = -325f,
                    TitlePt = "Placa de Inauguracao Sem Portoes",
                    TitleEn = "Gateless Dedication Plaque",
                    LoreTextPt = "O primeiro decreto de Porto Livre derrubou todos os portoes de pedagio para que qualquer navegante encontre abrigo.",
                    LoreTextEn = "The first decree of the Free Port tore down every toll gate so any voyager may find shelter.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_porto_02_plaza",
                    HabitatId = "porto_praca_monumento",
                    PosX = 64f, PosZ = -62f,
                    TitlePt = "Registro da Borboleta Renascida",
                    TitleEn = "Record of the Reborn Butterfly",
                    LoreTextPt = "O monumento no centro da praca recorda o dia em que a galaxia escolheu o livre-arbitrio em vez do silencio perfeito.",
                    LoreTextEn = "The monument at the plaza's heart remembers the day the galaxy chose free will over perfect silence.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_porto_03_memorial",
                    HabitatId = "porto_memorial_pedra",
                    PosX = -268f, PosZ = 248f,
                    TitlePt = "Livro dos Nomes Lembrados",
                    TitleEn = "Ledger of Remembered Names",
                    LoreTextPt = "Nenhum sacrificio e apagado pela vitoria. Cada nome gravado em pedra continua ensinando quem chega hoje.",
                    LoreTextEn = "No sacrifice is erased by victory. Every name carved in stone keeps teaching those who arrive today.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_porto_04_village",
                    HabitatId = "porto_vila_sobreviventes",
                    PosX = -322f, PosZ = 48f,
                    TitlePt = "Carta da Nova Comunidade",
                    TitleEn = "Charter of the New Community",
                    LoreTextPt = "Da areia de Khar-Dun aos recifes do Mar de Nevoa, povos antes separados agora dividem o mesmo pao.",
                    LoreTextEn = "From Khar-Dun's sand to the Mist Sea reefs, once-divided peoples now share the same table.",
                    FallbackModelPath = "Models/SpaceProps/space_mothership_checkpoint_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_porto_05_shipyard",
                    HabitatId = "porto_estaleiro_dante",
                    PosX = 328f, PosZ = 48f,
                    TitlePt = "Diario de Conversao Civil",
                    TitleEn = "Log of Civil Conversion",
                    LoreTextPt = "Dante Ferros e Vex desmontaram couracas de guerra para erguer velas solares e pontes maritimas.",
                    LoreTextEn = "Dante Ferros and Vex stripped war plating down to build solar sails and harbor bridges.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_crystal_pillar"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_porto_06_garden",
                    HabitatId = "porto_jardim_copa_mae",
                    PosX = -245f, PosZ = -242f,
                    TitlePt = "Semente da Segunda Copa-Mae",
                    TitleEn = "Seed of the Second Mother-Canopy",
                    LoreTextPt = "A seiva trazida por Nyra Astria tornou o solo costeiro fértil e perfumado pela primeira vez em seculos.",
                    LoreTextEn = "Sap brought by Nyra Astria turned the coastal soil fertile and fragrant for the first time in centuries.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_altar"
                }
            };
        }

        public static float SampleTerrainVisualY(float x, float z)
        {
            float dist = (float)Math.Sqrt(x * x + z * z);

            // Base suave costeira: ilha elevada ~0.4..1.4m, subindo até ~3.8m no Pináculo Norte
            float northLift = PlanetaryHabitatSystem.Smoothstep(120f, 340f, z)
                            * (1f - PlanetaryHabitatSystem.Smoothstep(90f, 220f, Math.Abs(x))) * 3.2f;
            float southDip = PlanetaryHabitatSystem.Smoothstep(-190f, -340f, z) * -0.5f;
            float plazaFlat = 1f - PlanetaryHabitatSystem.Smoothstep(95f, 165f, dist);
            float micro = (float)(Math.Sin(x * 0.015) * Math.Cos(z * 0.015) * 0.35 + Math.Sin((x + z) * 0.009) * 0.25) * (1f - plazaFlat);

            float landY = 0.6f + northLift + southDip + micro;

            // 4 grandes cais costeiros estendendo-se para dentro da baia
            float pierS = (Math.Abs(x) <= 95f && z >= -420f && z <= -180f) ? 1f : 0f;
            float pierN = (Math.Abs(x) <= 110f && z >= 180f && z <= 425f) ? 1f : 0f;
            float pierW = (x >= -410f && x <= -180f && Math.Abs(z) <= 95f) ? 1f : 0f;
            float pierE = (x >= 180f && x <= 410f && Math.Abs(z) <= 95f) ? 1f : 0f;
            float pierMask = Math.Max(Math.Max(pierS, pierN), Math.Max(pierW, pierE));

            // Queda suave costeira para o mar dourado nas bordas extremas (±515m < -5m)
            float coastFalloff = PlanetaryHabitatSystem.Smoothstep(385f, 495f, dist);
            float finalY = PlanetaryHabitatSystem.Lerp(landY, -7.8f, coastFalloff * (1f - pierMask * 0.85f));
            if (dist > 445f)
            {
                float outerSea = PlanetaryHabitatSystem.Smoothstep(445f, 520f, dist);
                finalY = PlanetaryHabitatSystem.Lerp(finalY, -9.5f, outerSea);
            }
            return finalY;
        }

        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            float dist = (float)Math.Sqrt(x * x + z * z);
            bool onMainIsland = dist <= 375f;
            bool onSouthPier = Math.Abs(x) <= 92f && z >= -408f && z <= -200f;
            bool onNorthPinnacle = Math.Abs(x) <= 108f && z >= 200f && z <= 418f;
            bool onWestPier = x >= -400f && x <= -200f && Math.Abs(z) <= 92f;
            bool onEastPier = x >= 200f && x <= 400f && Math.Abs(z) <= 92f;

            walkable = onMainIsland || onSouthPier || onNorthPinnacle || onWestPier || onEastPier;
            if (!walkable) return SampleTerrainVisualY(x, z);
            return SampleTerrainVisualY(x, z);
        }

        public static string ResolveMonumentFallbackModelPath(string monumentId)
        {
            switch (monumentId)
            {
                case CoracaoAnuIds.MonumentBridgeCrestId:
                    return "Models/AureaNexo/Props/prop_winged_guardian_statue";
                case CoracaoAnuIds.MonumentVyrFlowerId:
                    return "Models/Stage01Props/prop_flower_alien_01";
                default:
                    return "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere";
            }
        }

        public static string GetMonumentTitlePt(string monumentId)
        {
            switch (monumentId)
            {
                case CoracaoAnuIds.MonumentBridgeCrestId: return "O Brasao da Ponte";
                case CoracaoAnuIds.MonumentVyrFlowerId: return "A Flor de Vyr na Pedra";
                default: return "O Circulo dos Dez";
            }
        }

        public static string GetMonumentTitleEn(string monumentId)
        {
            switch (monumentId)
            {
                case CoracaoAnuIds.MonumentBridgeCrestId: return "Crest of the Bridge";
                case CoracaoAnuIds.MonumentVyrFlowerId: return "Flower of Vyr on Stone";
                default: return "Circle of the Ten";
            }
        }

        public static List<PortoLivreCrewHeroSpec> GetTenCrewHeroes()
        {
            // 6 herois ao redor da Praca do Monumento Cosmico + 4 em seus distritos tematicos
            return new List<PortoLivreCrewHeroSpec>(10)
            {
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "angelica_solis", DisplayNamePt = "Angelica Solis", DisplayNameEn = "Angelica Solis",
                    RolePt = "Paladina Solar", RoleEn = "Solar Paladin",
                    EpilogueLinePt = "A ponte agora tem luz sem precisar queimar ninguem.",
                    EpilogueLineEn = "The bridge now holds light without burning anyone.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_01_AngelicaSolis",
                    PosX = -22f, PosZ = -18f, YawDegrees = 135f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "valerius_korr", DisplayNamePt = "Valerius Korr", DisplayNameEn = "Valerius Korr",
                    RolePt = "Quebrador de Rochas", RoleEn = "Stonebreaker",
                    EpilogueLinePt = "Finalmente posso sentar no cais sem segurar a montanha inteira.",
                    EpilogueLineEn = "I can finally sit by the dock without holding up the whole mountain.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr",
                    PosX = 22f, PosZ = -18f, YawDegrees = -135f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "dante_ferros", DisplayNamePt = "Dante Ferros", DisplayNameEn = "Dante Ferros",
                    RolePt = "Engenheiro de Guerra", RoleEn = "War Engineer",
                    EpilogueLinePt = "Desmontei meus canhoes. Agora estou construindo guindastes para o porto civil.",
                    EpilogueLineEn = "I stripped my cannons down. Building cranes for the civil harbor now.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_03_DanteFerros",
                    PosX = 278f, PosZ = 18f, YawDegrees = -110f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "lucien_vey", DisplayNamePt = "Lucien Vey", DisplayNameEn = "Lucien Vey",
                    RolePt = "Inquisidor da Sombra", RoleEn = "Shadow Inquisitor",
                    EpilogueLinePt = "Sem sentencas fixas. Pela primeira vez, o arquivo tem paginas em branco.",
                    EpilogueLineEn = "No fixed sentences. For the first time, the archive has blank pages.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_04_LucienVey",
                    PosX = -212f, PosZ = 212f, YawDegrees = 135f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "nyra_astria", DisplayNamePt = "Nyra Astria", DisplayNameEn = "Nyra Astria",
                    RolePt = "Hibrida Draconica", RoleEn = "Draconic Hybrid",
                    EpilogueLinePt = "A seiva da Copa-Mae floresceu aqui no porto. Ate o vento cheira a liberdade.",
                    EpilogueLineEn = "Mother-Canopy sap bloomed right here in the harbor. Even the wind smells free.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_05_NyraAstria",
                    PosX = -212f, PosZ = -205f, YawDegrees = 45f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "rhea_voss", DisplayNamePt = "Rhea Voss", DisplayNameEn = "Rhea Voss",
                    RolePt = "Mercenaria do Vazio", RoleEn = "Void Mercenary",
                    EpilogueLinePt = "Nao cobro taxa para defender este cais. Considere saldo quitado.",
                    EpilogueLineEn = "No fee for guarding this dock. Consider the ledger settled.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_06_RheaVoss",
                    PosX = 26f, PosZ = 22f, YawDegrees = -45f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "kieran_ashvale", DisplayNamePt = "Kieran Ashvale", DisplayNameEn = "Kieran Ashvale",
                    RolePt = "Grao-Arquiteto Rebelde", RoleEn = "Rebel Grand Architect",
                    EpilogueLinePt = "Tirei os portoes do projeto. Um porto livre precisa deixar o horizonte entrar.",
                    EpilogueLineEn = "Cut every gate out of the blueprint. A free port has to let the horizon in.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_07_KieranAshvale",
                    PosX = 0f, PosZ = 318f, YawDegrees = 180f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "selene_vaelor", DisplayNamePt = "Selene Vaelor", DisplayNameEn = "Selene Vaelor",
                    RolePt = "Gemea do Eclipse (Luz)", RoleEn = "Eclipse Twin (Light)",
                    EpilogueLinePt = "O sol nao se esconde mais atras da pedra. Ele compartilha o turno com as estrelas.",
                    EpilogueLineEn = "The sun no longer hides behind stone. It shares the watch with the stars.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor",
                    PosX = -26f, PosZ = 22f, YawDegrees = 45f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "noxian_vaelor", DisplayNamePt = "Noxian Vaelor", DisplayNameEn = "Noxian Vaelor",
                    RolePt = "Gemeo do Eclipse (Sombra)", RoleEn = "Eclipse Twin (Shadow)",
                    EpilogueLinePt = "E a sombra virou abrigo, nao prisao. Ficou bom assim.",
                    EpilogueLineEn = "And shadow turned into shelter, not a prison. Looks good like this.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor",
                    PosX = -16f, PosZ = 26f, YawDegrees = 25f
                },
                new PortoLivreCrewHeroSpec
                {
                    HeroKey = "darian_locke", DisplayNamePt = "Darian Locke", DisplayNameEn = "Darian Locke",
                    RolePt = "Corsario Estelar", RoleEn = "Star Corsair",
                    EpilogueLinePt = "Ao vento que ninguem comprou! A proxima carta nautica esta pronta quando quiser.",
                    EpilogueLineEn = "To the wind nobody bought! The next star chart is ready whenever you are.",
                    ModelResourcePath = "Models/Characters/Legendaries/Legendary_09_DarianLocke",
                    PosX = 24f, PosZ = -316f, YawDegrees = -35f
                }
            };
        }

        /// <summary>Catalogo de modelos 3D reais para spawnar dinamicamente os 11 NPCs Ancora salvos na Vila dos Sobreviventes e distritos.</summary>
        public static List<PortoLivreAnchorSpawnSpec> GetAnchorVisualCatalog()
        {
            return new List<PortoLivreAnchorSpawnSpec>
            {
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_toren", DisplayNamePt = "Aprendiz Toren", DisplayNameEn = "Apprentice Toren", ModelResourcePath = "Models/KharDun/npc_koor_miner_a", PosX = -246f, PosZ = -38f, YawDegrees = 90f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_mako", DisplayNamePt = "Ferreiro Mako", DisplayNameEn = "Blacksmith Mako", ModelResourcePath = "Models/KharDun/npc_koor_scavenger_b", PosX = -296f, PosZ = -28f, YawDegrees = 85f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_lir", DisplayNamePt = "Escudeiro Lir", DisplayNameEn = "Squire Lir", ModelResourcePath = "Models/AureaNexo/NPCs/npc_elven_noble_diplomat", PosX = -312f, PosZ = 6f, YawDegrees = 90f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_neda", DisplayNamePt = "Doutora Neda", DisplayNameEn = "Doctor Neda", ModelResourcePath = "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar", PosX = -292f, PosZ = 34f, YawDegrees = 105f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_solenne", DisplayNamePt = "Violinista Solenne", DisplayNameEn = "Violinist Solenne", ModelResourcePath = "Models/AureaNexo/NPCs/npc_elven_noble_diplomat", PosX = -248f, PosZ = 42f, YawDegrees = 120f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_elien", DisplayNamePt = "Novico Cego Elien", DisplayNameEn = "Blind Novice Elien", ModelResourcePath = "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar", PosX = -218f, PosZ = 188f, YawDegrees = -45f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_cria_albina", DisplayNamePt = "Cria Albina da Copa-Mae", DisplayNameEn = "Albino Hatchling", ModelResourcePath = "Models/Monsters/monster_crystal_wyvern", PosX = -238f, PosZ = -194f, YawDegrees = 45f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_vex", DisplayNamePt = "Piloto-Batedora Vex", DisplayNameEn = "Scout Pilot Vex", ModelResourcePath = "Models/KharDun/npc_koor_scavenger_b", PosX = 296f, PosZ = -26f, YawDegrees = -90f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_irma_orla", DisplayNamePt = "Irma Orla", DisplayNameEn = "Sister Orla", ModelResourcePath = "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar", PosX = -196f, PosZ = 248f, YawDegrees = -135f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_comboio_180", DisplayNamePt = "Representante dos 180 Refugiados", DisplayNameEn = "Envoy of the 180 Refugees", ModelResourcePath = "Models/AureaNexo/NPCs/npc_elven_noble_diplomat", PosX = 34f, PosZ = -282f, YawDegrees = -130f },
                new PortoLivreAnchorSpawnSpec { AnchorNpcId = "npc_livre_arbitrio", DisplayNamePt = "Guardiao do Livre-Arbitrio", DisplayNameEn = "Free Will Sentinel", ModelResourcePath = "Models/AureaNexo/Props/prop_winged_guardian_statue", PosX = 0f, PosZ = 262f, YawDegrees = 180f }
            };
        }

        public static List<PortoLivrePropSpec> GetScenicProps()
        {
            var list = new List<PortoLivrePropSpec>(48);
            void Add(string id, string path, float x, float z, float yaw, float sx, float sy, float sz, bool solid = true, float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleTerrainVisualY(x, z) : yOverride;
                list.Add(new PortoLivrePropSpec
                {
                    SlotId = id, FallbackResourcePath = path,
                    PosX = x, PosY = y, PosZ = z, YawDegrees = yaw,
                    ExpectedSizeX = sx, ExpectedSizeY = sy, ExpectedSizeZ = sz, SolidCollider = solid
                });
            }

            // Praca do Monumento Cosmico (Centro)
            Add("Building_Lyceum_NW", "Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome", -92f, 52f, 130f, 26f, 22f, 26f);
            Add("Building_Contracts_NE", "Models/AureaNexo/Buildings/building_chamber_of_contracts_hall", 94f, 52f, -130f, 24f, 18f, 24f);
            Add("Fountain_SW", "Models/AureaNexo/Props/prop_district_crystal_fountain", -38f, -40f, 0f, 5.5f, 4.0f, 5.5f);
            Add("Fountain_SE", "Models/AureaNexo/Props/prop_district_crystal_fountain", 38f, -40f, 0f, 5.5f, 4.0f, 5.5f);
            Add("Market_W1", "Models/AureaNexo/Buildings/building_imperial_market_stall", -56f, 22f, 95f, 9f, 6f, 7f);
            Add("Market_E1", "Models/AureaNexo/Buildings/building_imperial_market_stall", 56f, 22f, -95f, 9f, 6f, 7f);
            Add("Planter_01", "Models/AureaNexo/Props/prop_crystal_flora_planter", -14f, -12f, 0f, 3.2f, 2.4f, 3.2f);
            Add("Planter_02", "Models/AureaNexo/Props/prop_crystal_flora_planter", 14f, -12f, 0f, 3.2f, 2.4f, 3.2f);

            // Vila dos Sobreviventes (Oeste)
            Add("House_Apothecary_W1", "Models/AureaNexo/Buildings/building_cosmic_apothecary_house1", -286f, -66f, 65f, 14f, 12f, 14f);
            Add("House_Noble_W2", "Models/AureaNexo/Buildings/building_noble_spire_house2", -334f, -34f, 90f, 16f, 18f, 16f);
            Add("House_Mansion_W3", "Models/AureaNexo/Buildings/building_imperial_mansion_house3", -326f, 62f, 115f, 18f, 15f, 18f);
            Add("Market_Village_W", "Models/AureaNexo/Buildings/building_imperial_market_stall", -240f, 10f, 90f, 9f, 6f, 7f);
            Add("Fountain_Village", "Models/AureaNexo/Props/prop_district_crystal_fountain", -278f, 6f, 0f, 5.2f, 3.8f, 5.2f);

            // Estaleiro e Oficinas de Dante/Vex (Leste)
            Add("Forge_Shipyard_E", "Models/AureaNexo/Buildings/building_hydro_aether_forge", 316f, -46f, -90f, 22f, 16f, 20f);
            Add("ShipForge_E", "Models/Hangar/Props/hangar_ship_forge", 332f, 28f, -110f, 14f, 10f, 14f);
            Add("Crane_East_01", "Models/Hangar/Props/hangar_gantry_crane", 358f, -14f, -90f, 10f, 14f, 8f);
            Add("Crane_East_02", "Models/Hangar/Props/hangar_gantry_crane", 242f, 44f, 180f, 10f, 14f, 8f);
            Add("Crate_East_01", "Models/Hangar/Props/hangar_cargo_crate", 262f, -36f, 15f, 3.8f, 3.0f, 3.8f);
            Add("Crate_East_02", "Models/Hangar/Props/hangar_cargo_crate", 272f, -36f, -10f, 3.8f, 3.0f, 3.8f);
            Add("DockedShip_East", "Models/AureaNexo/Ships/ship_imperial_cargo_freighter", 442f, 10f, -95f, 28f, 16f, 46f, solid: false, yOverride: -2.1f);
            Add("DockedShip_West", "Models/AureaNexo/Ships/ship_imperial_merchant_frigate", -442f, -16f, 82f, 28f, 16f, 46f, solid: false, yOverride: -2.1f);
            Add("DockedShip_South", "Models/Ships/Armada/ship_anu_astrolabe_frigate", 98f, -445f, 15f, 28f, 18f, 52f, solid: false, yOverride: -2.1f);

            // Jardim Vivo da Copa-Mae de Nyra (SO)
            Add("Tree_Canopy_SW1", "Models/SelvaVyr/Flora/flora_vyr_canopy_tree_01", -255f, -210f, 25f, 16f, 24f, 16f);
            Add("Tree_Canopy_SW2", "Models/SelvaVyr/Flora/flora_vyr_canopy_tree_02", -192f, -248f, -40f, 16f, 22f, 16f);
            Add("Tree_Lush_SW3", "Models/Stage01Props/prop_tree_lush_01", -228f, -172f, 60f, 10f, 14f, 10f);
            Add("Tree_Lush_SW4", "Models/Stage01Props/prop_tree_lush_02", -174f, -195f, -20f, 10f, 14f, 10f);
            Add("Flower_Vyr_SW1", "Models/SelvaVyr/Flora/flora_vyr_mother_flower_alpha", -210f, -226f, 0f, 5.5f, 5.5f, 5.5f);
            Add("Flower_Vyr_SW2", "Models/SelvaVyr/Flora/flora_vyr_mother_flower_beta", -240f, -190f, 80f, 5.0f, 5.0f, 5.0f);

            // Jardim do Memorial de Pedra (NO)
            Add("Pillar_Mem_01", "Models/AureaNexo/Architecture/arch_pillar_corinthian", -216f, 256f, 0f, 3.2f, 12f, 3.2f);
            Add("Pillar_Mem_02", "Models/AureaNexo/Architecture/arch_pillar_corinthian", -268f, 256f, 0f, 3.2f, 12f, 3.2f);
            Add("Tree_Mem_01", "Models/Stage01Props/prop_tree_lush_01", -295f, 210f, 30f, 10f, 14f, 10f);
            Add("Tree_Mem_02", "Models/Stage01Props/prop_tree_lush_02", -196f, 196f, -30f, 10f, 14f, 10f);
            Add("Bonsai_Mem", "Models/Stage01Props/base_cosmic_bonsai", -240f, 240f, 10f, 4.5f, 4.8f, 4.5f);

            // Pinaculo Astral das 22 Divindades (Norte)
            Add("Pillar_Pin_01", "Models/AureaNexo/Architecture/arch_pillar_corinthian", -36f, 336f, 0f, 3.4f, 14f, 3.4f);
            Add("Pillar_Pin_02", "Models/AureaNexo/Architecture/arch_pillar_corinthian", 36f, 336f, 0f, 3.4f, 14f, 3.4f);
            Add("Astrolabe_North", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument", -46f, 312f, 20f, 4.8f, 6.0f, 4.8f);
            Add("Telescope_North", "Models/AureaNexo/Tech/tech_astral_brass_telescope", 46f, 312f, -20f, 4.2f, 5.2f, 4.2f);

            // Lampioes dourados pelas avenidas
            float[,] lamps =
            {
                { -18f, -250f }, { 18f, -250f }, { -18f, -150f }, { 18f, -150f },
                { -18f, 150f }, { 18f, 150f }, { -18f, 265f }, { 18f, 265f },
                { -150f, -18f }, { -150f, 18f }, { 150f, -18f }, { 150f, 18f }
            };
            for (int i = 0; i < lamps.GetLength(0); i++)
            {
                Add($"Lamp_{i + 1:00}", "Models/AureaNexo/Props/prop_imperial_gold_street_lamp",
                    lamps[i, 0], lamps[i, 1], 0f, 1.6f, 4.6f, 1.6f, solid: false);
            }

            return list;
        }
    }
}
