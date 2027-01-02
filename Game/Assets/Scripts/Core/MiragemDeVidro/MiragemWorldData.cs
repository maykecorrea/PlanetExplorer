using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    public enum MiragemZoneId
    {
        Zone05a_PonteDeCorrentes = 0,
        Zone05b_PatioDoTabuleiro = 1,
        Zone05c_CriptaBranca = 2,
        Zone05d_LabirintoPsiquico = 3
    }

    public enum MiragemAssetCategory
    {
        Structure = 0,
        Bridge = 1,
        Monastery = 2,
        Puzzle = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum MiragemInteractKind
    {
        None = 0,
        Checkpoint = 1,
        LucienCompanion = 2,
        ElienDilemma = 3,
        ChessRook = 4,
        ChessBishop = 5,
        ChessKing = 6,
        LabyrinthSeal = 7,
        SilenceFountain = 8,
        TreasureChest = 9,
        SuperChest = 10,
        FutureCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class MiragemAssetSlotSpec
    {
        public string SlotId;
        public MiragemAssetCategory Category;
        public string DropInResourcePath;      // Caminho plug-and-play em Resources/Models/MiragemDeVidro/...
        public string FallbackResourcePath;    // Modelo 3D real ja existente em Resources/ (zero caixa cinza)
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
        public MiragemInteractKind InteractKind = MiragemInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.4f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != MiragemInteractKind.None;
    }

    public sealed class MiragemEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public MiragemZoneId Zone;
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

    /// <summary>
    /// Planta analitica 100% C# puro (zero UnityEngine) da <b>5a Fase - Miragem de Vidro (2000m x 2000m)</b>,
    /// topologia <see cref="OpenWorldTopologyKind.MirroredGlassKaleidoscopeOasis"/>:
    /// - Nucleo narrativo interno intacto em +/-480m com Grande <b>Mar de Vidro Refletivo diagonal (NO-SE)</b>
    ///   e <b>Terracos Gemeos Espelhados</b> (Mosteiros Dourados SO vs Planicies de Sal e Quartzo Turquesa NE);
    /// - Fronteira Externa de Dunas de Vidro (R = 460..920m) com 4 amplas calcadas deserticas cardinais (N/S/L/O)
    ///   ate +/-980m e leve crista perimetral de dunas entre 940..1000m;
    /// - 7 Habitats planetarios interligados por longas pontes suspensas de correntes e bancos de areia cristalina;
    /// - Ilha santuario central <b>Oasis dos Espelhos Calmos (0, 0)</b>;
    /// - Monumental Tabuleiro de Xadrez 8x8 em (-60, 340), Dilema Moral de Elien em (-330, 80),
    ///   Mini-Boss Esfinge de Vidro em (340, -60) e Cripta/Arena do Parasita Psiquico em (320, 320).
    /// </summary>
    public static class MiragemWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.MirroredGlassKaleidoscopeOasis;
        public const float HalfExtentMeters = 1000f; // -1000m .. +1000m (2000m x 2000m)
        public const float InnerCoreHalfExtentMeters = 480f;
        public const float OuterFrontierInnerRadiusMeters = 460f;
        public const float OuterFrontierOuterRadiusMeters = 920f;
        public const float OuterCausewayEndMeters = 980f;
        public const float OuterCausewayHalfWidthMeters = 24f;
        public const float OuterRimStartMeters = 940f;
        public const float DefaultSpawnX = -340f;
        public const float DefaultSpawnZ = -340f;

        // Centros canonicos dos 7 habitats
        public const float PierCenterX = -340f;
        public const float PierCenterZ = -340f;
        public const float DunesCenterX = 60f;
        public const float DunesCenterZ = -340f;
        public const float OasisCenterX = 0f;
        public const float OasisCenterZ = 0f;
        public const float CloisterCenterX = -330f;
        public const float CloisterCenterZ = 80f;
        public const float ChessboardCenterX = -60f;
        public const float ChessboardCenterZ = 340f;
        public const float QuartzNeedlesCenterX = 340f;
        public const float QuartzNeedlesCenterZ = -60f;
        public const float AntechamberCenterX = 224f;
        public const float AntechamberCenterZ = 224f;

        public const float ArenaCenterX = 320f;
        public const float ArenaCenterZ = 320f;
        public const float ArenaRadius = 56f;

        // Selo do Ponto Cego (na ponte diagonal Antecamara -> Arena do Oraculo)
        public const float SealGateX = 270f;
        public const float SealGateZ = 270f;
        public const float SealGateYawDegrees = 45f;
        public const float SealGateHalfWidth = 22f;

        // Checkpoints adicionais para Fast-Travel [M] (5 checkpoints totais)
        public const string Checkpoint04Dunes = "cp_miragem_04_dunes";
        public const string Checkpoint05OracleBoard = "cp_miragem_05_oracle_board";

        public static string GetZoneDisplayName(MiragemZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case MiragemZoneId.Zone05a_PonteDeCorrentes:
                    return english ? "05a - Chain Bridge Pier & Oasis" : "05a - Ponte de Correntes & Oasis";
                case MiragemZoneId.Zone05b_PatioDoTabuleiro:
                    return english ? "05b - Cloister & Oracle Chessboard" : "05b - Claustro & Tabuleiro do Oraculo";
                case MiragemZoneId.Zone05c_CriptaBranca:
                    return english ? "05c - Whispering Quartz Needles" : "05c - Agulhas de Quartzo & Cripta";
                case MiragemZoneId.Zone05d_LabirintoPsiquico:
                    return english ? "05d - Psychic Parasite Crypt" : "05d - Cripta do Parasita Psiquico";
                default:
                    return "Miragem de Vidro";
            }
        }

        public static MiragemZoneId ClassifyZone(float x, float z)
        {
            if (x > 165f && z > 165f)
                return MiragemZoneId.Zone05d_LabirintoPsiquico;
            if ((x + z) > 400f && x > 120f && z > 120f)
                return MiragemZoneId.Zone05d_LabirintoPsiquico;
            if (x > 160f && z <= 165f)
                return MiragemZoneId.Zone05c_CriptaBranca;
            if (z > 155f && x <= 165f)
                return MiragemZoneId.Zone05b_PatioDoTabuleiro;
            if (x < -165f && z > -70f)
                return MiragemZoneId.Zone05b_PatioDoTabuleiro;
            return MiragemZoneId.Zone05a_PonteDeCorrentes;
        }

        /// <summary>
        /// Grande Mar de Vidro Refletivo diagonal (NO <-> SE) mais canais ao redor da Arena NE.
        /// </summary>
        public static bool IsMirrorAbyssChannel(float x, float z)
        {
            // Canal diagonal principal (x + z proximo de 0), preservando a ilha central (0,0) e bordas
            float diagDist = Math.Abs(x + z) * 0.70710678f;
            float distCenter = (float)Math.Sqrt(x * x + z * z);
            if (diagDist < 94f && distCenter > 92f)
                return true;

            // Fosso vitrificado ao redor da Arena do Parasita Psiquico NE
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float dArena = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dArena > ArenaRadius + 3f && dArena < ArenaRadius + 36f)
                return true;

            return false;
        }

        /// <summary>
        /// Fendas de nevoa psiquica ametista separando os terracos externos e a Cripta NE.
        /// </summary>
        public static bool IsPsychicMirageRift(float x, float z)
        {
            // Fenda entre Dunas Sul e Claustro Oeste
            if (PlanetaryHabitatSystem.DistanceToSegment(x, z, -245f, -120f, -135f, -210f) < 16f)
                return true;
            // Fenda entre Agulhas de Quartzo Leste e Tabuleiro Norte
            if (PlanetaryHabitatSystem.DistanceToSegment(x, z, 110f, 200f, 210f, 100f) < 15f)
                return true;
            // Fenda norte do Tabuleiro Monumental
            if (x > -210f && x < 100f && z > 448f && z < 476f)
                return true;
            return false;
        }

        /// <summary>
        /// Os 7 habitats autenticos de Miragem de Vidro (1000m x 1000m).
        /// </summary>
        public static List<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new List<PlanetaryHabitatDef>(7)
            {
                new PlanetaryHabitatDef
                {
                    Id = "miragem_atracadouro_correntes",
                    NamePt = "Atracadouro das Correntes",
                    NameEn = "Chain Bridge Pier",
                    SubtitlePt = "Cais dourado seguro sobre o abismo vitrificado",
                    SubtitleEn = "Safe gilded pier suspended above the mirror abyss",
                    CenterX = PierCenterX, CenterZ = PierCenterZ,
                    RadiusX = 115f, RadiusZ = 115f,
                    PrimaryElevationY = 0f,
                    MinLevel = 46, MaxLevel = 48,
                    EnvironmentEffect = HabitatEnvironmentEffect.None,
                    FogTintRgb = new HabitatRgb(0.11f, 0.25f, 0.30f),
                    GroundTintRgb = new HabitatRgb(0.86f, 0.80f, 0.70f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.90f, 0.72f),
                    NativeSpeciesIds = new[] { MiragemIds.VoidBeetleSpeciesId },
                    ExplorerXpReward = 260, ExplorerDustReward = 140,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "miragem_dunas_vidro_liquefeito",
                    NamePt = "Dunas de Vidro Liquefeito",
                    NameEn = "Liquefied Glass Dunes",
                    SubtitlePt = "Bancos de areia cristalina e refracoes solares",
                    SubtitleEn = "Crystalline sandbars and shimmering solar refractions",
                    CenterX = DunesCenterX, CenterZ = DunesCenterZ,
                    RadiusX = 145f, RadiusZ = 112f,
                    PrimaryElevationY = 1.2f,
                    MinLevel = 52, MaxLevel = 55,
                    EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                    FogTintRgb = new HabitatRgb(0.16f, 0.28f, 0.31f),
                    GroundTintRgb = new HabitatRgb(0.82f, 0.84f, 0.78f),
                    LightTintRgb = new HabitatRgb(0.98f, 0.92f, 0.78f),
                    NativeSpeciesIds = new[] { MiragemIds.VoidBeetleSpeciesId, MiragemIds.PhotonScorpionSpeciesId },
                    ExplorerXpReward = 340, ExplorerDustReward = 180,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "miragem_oasis_espelhos_calmos",
                    NamePt = "Oasis dos Espelhos Calmos",
                    NameEn = "Oasis of Calm Mirrors",
                    SubtitlePt = "Ilha santuario no coracao do Mar de Vidro",
                    SubtitleEn = "Sanctuary island at the heart of the Mirror Sea",
                    CenterX = OasisCenterX, CenterZ = OasisCenterZ,
                    RadiusX = 104f, RadiusZ = 104f,
                    PrimaryElevationY = 2.0f,
                    MinLevel = 54, MaxLevel = 56,
                    EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                    FogTintRgb = new HabitatRgb(0.09f, 0.30f, 0.36f),
                    GroundTintRgb = new HabitatRgb(0.76f, 0.94f, 0.96f),
                    LightTintRgb = new HabitatRgb(0.72f, 0.96f, 1.00f),
                    NativeSpeciesIds = new[] { MiragemIds.PhotonScorpionSpeciesId },
                    ExplorerXpReward = 400, ExplorerDustReward = 220,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "miragem_claustro_elien",
                    NamePt = "Claustro Branco de Elien",
                    NameEn = "White Cloister of Elien",
                    SubtitlePt = "Mosteiro de marmore onde ecoa o dilema do oraculo",
                    SubtitleEn = "Marble monastery echoing the oracle's moral dilemma",
                    CenterX = CloisterCenterX, CenterZ = CloisterCenterZ,
                    RadiusX = 122f, RadiusZ = 122f,
                    PrimaryElevationY = 1.8f,
                    MinLevel = 52, MaxLevel = 55,
                    EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                    FogTintRgb = new HabitatRgb(0.14f, 0.24f, 0.34f),
                    GroundTintRgb = new HabitatRgb(0.90f, 0.92f, 0.96f),
                    LightTintRgb = new HabitatRgb(0.92f, 0.94f, 1.00f),
                    NativeSpeciesIds = new[] { MiragemIds.VoidBeetleSpeciesId, MiragemIds.PhotonScorpionSpeciesId },
                    ExplorerXpReward = 420, ExplorerDustReward = 240,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "miragem_tabuleiro_oraculo",
                    NamePt = "Tabuleiro Monumental do Oraculo",
                    NameEn = "Monumental Oracle Chessboard",
                    SubtitlePt = "Praca 8x8 de vidro preto e ouro da causalidade invertida",
                    SubtitleEn = "8x8 black-and-gold glass square of inverted causality",
                    CenterX = ChessboardCenterX, CenterZ = ChessboardCenterZ,
                    RadiusX = 140f, RadiusZ = 118f,
                    PrimaryElevationY = 2.6f,
                    MinLevel = 59, MaxLevel = 61,
                    EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                    FogTintRgb = new HabitatRgb(0.12f, 0.20f, 0.34f),
                    GroundTintRgb = new HabitatRgb(0.68f, 0.72f, 0.84f),
                    LightTintRgb = new HabitatRgb(0.84f, 0.88f, 1.00f),
                    NativeSpeciesIds = new[] { MiragemIds.PhotonScorpionSpeciesId, MiragemIds.AbyssalEyeSpeciesId },
                    ExplorerXpReward = 460, ExplorerDustReward = 260,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "miragem_agulhas_quartzo",
                    NamePt = "Agulhas de Quartzo Sussurrantes",
                    NameEn = "Whispering Quartz Needles",
                    SubtitlePt = "Terracos de sal turquesa e a nave da Esfinge",
                    SubtitleEn = "Turquoise salt terraces guarding the Glass Sphinx",
                    CenterX = QuartzNeedlesCenterX, CenterZ = QuartzNeedlesCenterZ,
                    RadiusX = 122f, RadiusZ = 136f,
                    PrimaryElevationY = 2.8f,
                    MinLevel = 59, MaxLevel = 65,
                    EnvironmentEffect = HabitatEnvironmentEffect.SandstormGust,
                    FogTintRgb = new HabitatRgb(0.08f, 0.28f, 0.34f),
                    GroundTintRgb = new HabitatRgb(0.64f, 0.90f, 0.92f),
                    LightTintRgb = new HabitatRgb(0.76f, 0.98f, 0.98f),
                    NativeSpeciesIds = new[] { MiragemIds.PhotonScorpionSpeciesId, MiragemIds.AbyssalEyeSpeciesId },
                    ExplorerXpReward = 500, ExplorerDustReward = 280,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "miragem_cripta_parasita",
                    NamePt = "Cripta do Parasita Psiquico",
                    NameEn = "Psychic Parasite Crypt",
                    SubtitlePt = "Arena do Oraculo Silencioso e Altar do Cristal do Futuro",
                    SubtitleEn = "Silent Oracle arena and Future Crystal altar",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ,
                    RadiusX = 115f, RadiusZ = 115f,
                    PrimaryElevationY = 4.0f,
                    MinLevel = 64, MaxLevel = 68,
                    EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                    FogTintRgb = new HabitatRgb(0.14f, 0.10f, 0.26f),
                    GroundTintRgb = new HabitatRgb(0.56f, 0.44f, 0.78f),
                    LightTintRgb = new HabitatRgb(0.78f, 0.56f, 1.00f),
                    NativeSpeciesIds = new[] { MiragemIds.AbyssalEyeSpeciesId, MiragemIds.PsychicParasiteBossId },
                    ExplorerXpReward = 620, ExplorerDustReward = 360,
                    IsSafeSanctuary = false
                }
            };
        }

        /// <summary>
        /// 6 Santuarios de Lore distribuidos nos habitats de Miragem de Vidro (fallbacks 100% verificados em disco).
        /// </summary>
        public static List<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new List<HabitatLoreShrineDef>(6)
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_miragem_chains",
                    HabitatId = "miragem_atracadouro_correntes",
                    PosX = -324f, PosZ = -376f,
                    TitlePt = "Cantico das Correntes Douradas",
                    TitleEn = "Canticle of the Golden Chains",
                    LoreTextPt = "Quando os primeiros monges ancoraram o mosteiro ao abismo de areia, descobriram que o reflexo do ceu era mais pesado que o marmore.",
                    LoreTextEn = "When the first monks anchored the monastery to the sand abyss, they discovered the sky's reflection weighed more than marble.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_miragem_dunes",
                    HabitatId = "miragem_dunas_vidro_liquefeito",
                    PosX = 88f, PosZ = -356f,
                    TitlePt = "Registro da Mare Vitrificada",
                    TitleEn = "Record of the Vitrified Tide",
                    LoreTextPt = "A cada conjuncao solar, as dunas derretem em cristal liquido antes de solidificar novamente em prismas perfeitos.",
                    LoreTextEn = "At every solar conjunction, the dunes melt into liquid crystal before solidifying anew into perfect prisms.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_miragem_oasis",
                    HabitatId = "miragem_oasis_espelhos_calmos",
                    PosX = -24f, PosZ = 24f,
                    TitlePt = "Voto do Oasis Imovel",
                    TitleEn = "Vow of the Still Oasis",
                    LoreTextPt = "No centro exato do Mar de Vidro, nenhum eco consegue mentir. Quem observa sua propria sombra enxerga o proximo movimento.",
                    LoreTextEn = "At the exact center of the Mirror Sea, no echo can lie. Whoever watches their own shadow sees the next move.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_miragem_cloister",
                    HabitatId = "miragem_claustro_elien",
                    PosX = -356f, PosZ = 104f,
                    TitlePt = "Confissao de Elien",
                    TitleEn = "Elien's Confession",
                    LoreTextPt = "Os novicos vendavam os olhos para nao prever a propria derrota; o Oraculo so precisava de uma certeza para invadir uma mente.",
                    LoreTextEn = "Novices blindfolded themselves to avoid foreseeing defeat; the Oracle only needed a single certainty to enter a mind.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_miragem_chessboard",
                    HabitatId = "miragem_tabuleiro_oraculo",
                    PosX = -104f, PosZ = 368f,
                    TitlePt = "Tratado da Causalidade Invertida",
                    TitleEn = "Treatise of Inverted Causality",
                    LoreTextPt = "Torre, Bispo e Rei nao defendem o tabuleiro: eles aprisionam o futuro ate que alguem ouse jogar a peca errada.",
                    LoreTextEn = "Rook, Bishop, and King do not guard the board: they imprison the future until someone dares play the wrong move.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_miragem_quartz",
                    HabitatId = "miragem_agulhas_quartzo",
                    PosX = 324f, PosZ = -102f,
                    TitlePt = "Lamento das Agulhas de Quartzo",
                    TitleEn = "Lament of the Quartz Needles",
                    LoreTextPt = "O sal turquesa preserva as vozes de todos os oraculos anteriores, avisando sobre o parasita nascido da Noite Eterna.",
                    LoreTextEn = "The turquoise salt preserves the voices of prior oracles, warning of the parasite born of Eternal Night.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_winged_guardian_statue"
                }
            };
        }

        /// <summary>
        /// Amostra a altura caminhavel oficial Y em qualquer coordenada (X, Z) do mundo 2000m x 2000m.
        /// Todos os 7 habitats internos (+/-480m) permanecem intactos e se expandem por 4 amplas calcadas
        /// deserticas cardinais (N/S/L/O, 48m de largura) ate +/-980m.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -8f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            void TryBridge(float ax, float az, float bx, float bz, float halfW, float yA, float yB)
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
                if (dx * dx + dz * dz <= halfW * halfW)
                    TryPlate(Lerp(yA, yB, t));
            }

            void TryOuterCauseway(float ax, float az, float bx, float bz, float halfW, float yA, float yB)
            {
                if (Math.Abs(x) > OuterCausewayEndMeters || Math.Abs(z) > OuterCausewayEndMeters)
                    return;
                TryBridge(ax, az, bx, bz, halfW, yA, yB);
            }

            // 1. Terracos & Ilhas dos 7 Habitats
            if (InCircle(x, z, PierCenterX, PierCenterZ, 94f))
                TryPlate(0.0f);

            if (PlanetaryHabitatSystem.InEllipse(x, z, DunesCenterX, DunesCenterZ, 130f, 92f))
                TryPlate(1.2f);

            if (InCircle(x, z, OasisCenterX, OasisCenterZ, 88f))
                TryPlate(2.0f);

            if (InCircle(x, z, CloisterCenterX, CloisterCenterZ, 102f))
                TryPlate(1.8f);

            if (PlanetaryHabitatSystem.InEllipse(x, z, ChessboardCenterX, ChessboardCenterZ, 122f, 98f))
                TryPlate(2.6f);

            if (PlanetaryHabitatSystem.InEllipse(x, z, QuartzNeedlesCenterX, QuartzNeedlesCenterZ, 102f, 118f))
                TryPlate(2.8f);

            if (InCircle(x, z, AntechamberCenterX, AntechamberCenterZ, 50f))
                TryPlate(4.0f);

            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius))
                TryPlate(4.0f);

            // 2. Pontes Suspensas de Correntes & Bancos de Areia Cristalina (rede ciclica sem +-cross)
            TryBridge(-264f, -340f, -52f, -340f, 26f, 0.0f, 1.2f);  // SW Pier <-> S Dunes
            TryBridge(-340f, -260f, -330f, -10f, 24f, 0.0f, 1.8f);  // SW Pier <-> W Cloister
            TryBridge(-276f, -276f, -56f, -56f, 18f, 0.0f, 2.0f);   // SW Pier <-> Center Oasis (chain bridge)
            TryBridge(42f, -262f, 16f, -72f, 17f, 1.2f, 2.0f);      // S Dunes <-> Center Oasis
            TryBridge(148f, -290f, 294f, -146f, 17f, 1.2f, 2.8f);   // S Dunes <-> E Quartz Needles
            TryBridge(-238f, 56f, -72f, 18f, 17f, 1.8f, 2.0f);      // W Cloister <-> Center Oasis
            TryBridge(-278f, 152f, -146f, 290f, 19f, 1.8f, 2.6f);   // W Cloister <-> N Chessboard
            TryBridge(-16f, 74f, -48f, 252f, 17f, 2.0f, 2.6f);      // Center Oasis <-> N Chessboard
            TryBridge(76f, -14f, 248f, -44f, 17f, 2.0f, 2.8f);      // Center Oasis <-> E Quartz Needles
            TryBridge(52f, 52f, 196f, 196f, 20f, 2.0f, 4.0f);       // Center Oasis <-> NE Antechamber (grand prism bridge)
            TryBridge(44f, 326f, 186f, 240f, 17f, 2.6f, 4.0f);      // N Chessboard <-> NE Antechamber
            TryBridge(316f, 46f, 240f, 186f, 17f, 2.8f, 4.0f);      // E Quartz Needles <-> NE Antechamber
            TryBridge(252f, 252f, 290f, 290f, 19f, 4.0f, 4.0f);     // NE Antechamber <-> Boss Arena (Seal Gate at 270,270)

            // 3. Quatro amplas calcadas deserticas cardinais (N/S/L/O) estendendo-se ate +/-980m
            TryOuterCauseway(0f, -410f, 0f, -OuterCausewayEndMeters, OuterCausewayHalfWidthMeters, 1.2f, 0.4f);   // South
            TryOuterCauseway(0f, 415f, 0f, OuterCausewayEndMeters, OuterCausewayHalfWidthMeters, 2.6f, 0.8f);     // North
            TryOuterCauseway(-385f, 0f, -OuterCausewayEndMeters, 0f, OuterCausewayHalfWidthMeters, 1.8f, 0.6f);   // West
            TryOuterCauseway(412f, 0f, OuterCausewayEndMeters, 0f, OuterCausewayHalfWidthMeters, 2.8f, 1.0f);     // East

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>
        /// Verifica se a coordenada (X, Z) repousa sobre uma das 4 calcadas deserticas cardinais (ou sua margem).
        /// </summary>
        public static bool IsOnOuterDesertCauseway(float x, float z, float extraMarginMeters = 0f)
        {
            float halfW = OuterCausewayHalfWidthMeters + Math.Max(0f, extraMarginMeters);
            float limit = OuterCausewayEndMeters + Math.Max(0f, extraMarginMeters);
            if (Math.Abs(x) > limit || Math.Abs(z) > limit)
                return false;

            if (Math.Abs(x) <= halfW && (z <= -410f + extraMarginMeters || z >= 415f - extraMarginMeters))
                return true;
            if (Math.Abs(z) <= halfW && (x <= -385f + extraMarginMeters || x >= 412f - extraMarginMeters))
                return true;
            return false;
        }

        /// <summary>Altura visual das dunas vitrificadas, Mar de Vidro diagonal, fronteira externa R=460..920m e crista perimetral 940..1000m.</summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            float maxAbs = Math.Max(Math.Abs(x), Math.Abs(z));
            float outerEdgeDrop = 0f;
            if (maxAbs > 978f)
                outerEdgeDrop = Math.Min(6.5f, (maxAbs - 978f) * 0.28f);

            if (IsMirrorAbyssChannel(x, z))
                return -6.8f - outerEdgeDrop * 0.25f;
            if (IsPsychicMirageRift(x, z))
                return -5.0f - outerEdgeDrop * 0.30f;

            // Terraco SW mais quente/baixo, terraco NE mais cristalino/alto (nucleo interno +/-410m identico ao original)
            float diagSide = PlanetaryHabitatSystem.Smoothstep(-120f, 120f, x + z);
            float terraceBias = Lerp(-0.8f, 1.4f, diagSide);
            float fbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0085f, z * 0.0085f, seed: 505, octaves: 4);
            float sandWaves = (float)(Math.Sin(x * 0.028) * Math.Cos(z * 0.028) * 1.45 + Math.Sin((x - z) * 0.015) * 0.95);
            float innerY = -4.2f + terraceBias + (fbm - 0.5f) * 3.4f + sandWaves;

            // Costura suave com a Fronteira Externa de Dunas de Vidro (R = 460..920m) e leve crista perimetral (940..1000m)
            float distCenter = (float)Math.Sqrt(x * x + z * z);
            float outerBlend = PlanetaryHabitatSystem.Smoothstep(OuterFrontierInnerRadiusMeters, 620f, distCenter)
                * (1f - PlanetaryHabitatSystem.Smoothstep(OuterFrontierOuterRadiusMeters - 20f, OuterCausewayEndMeters, maxAbs));
            float outerSweep = (float)(Math.Sin(x * 0.0095 + z * 0.0065) * 1.35 + Math.Cos((x - z) * 0.0072) * 0.95);
            float causewayClear = IsOnOuterDesertCauseway(x, z, 18f) ? 0f : 1f;

            float rimBell = PlanetaryHabitatSystem.Smoothstep(OuterRimStartMeters, 964f, maxAbs)
                * (1f - PlanetaryHabitatSystem.Smoothstep(974f, 994f, maxAbs));
            float rimWave = 0.65f + 0.35f * (float)Math.Sin((x + z) * 0.011);
            float rimLift = rimBell * rimWave * 2.1f * causewayClear;

            float resultY = innerY + outerSweep * outerBlend * causewayClear + rimLift - outerEdgeDrop;
            if (maxAbs >= 992f)
                resultY = Math.Min(resultY, -2.2f);
            return resultY;
        }

        /// <summary>
        /// Verifica se um passo do jogador esta bloqueado pelo Selo do Ponto Cego (diagonal NE).
        /// </summary>
        public static bool IsBlockedByBlindSpotSeal(bool sealOpened, float curX, float curZ, float nextX, float nextZ)
        {
            if (sealOpened) return false;
            float diagCur = (curX + curZ) * 0.5f;
            float diagNext = (nextX + nextZ) * 0.5f;
            float perp = Math.Abs(nextX - nextZ) * 0.70710678f;
            return diagNext > 267.5f && diagCur <= 270.0f && perp < SealGateHalfWidth;
        }

        /// <summary>
        /// Catalogo completo de slots 3D plug-and-play da 5a Fase (Miragem de Vidro - nucleo +/-480m em mundo 2000m x 2000m).
        /// Todos os Fallbacks existem em Game/Assets/Resources/ e todos os interagiveis [F] tem footprint menor que 24m.
        /// </summary>
        public static List<MiragemAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<MiragemAssetSlotSpec>(116);

            void AddSlot(
                string id, MiragemAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                MiragemInteractKind interact = MiragemInteractKind.None,
                string refId = "", float radius = 4.5f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new MiragemAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{MiragemIds.DropInModelsRoot}/{dropIn}",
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
            // 1. INTERAGIVEIS [F] OFICIAIS (18 slots - todos com visual 3D real < 24m)
            // =========================================================================
            // 5 Checkpoints Monolitos Cosmicos (Fast-Travel [M])
            AddSlot("CP_01_Chains", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -362f, -338f, 35f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, MiragemIds.Checkpoint01Chains, 4.5f,
                "Ativar Checkpoint - Atracadouro das Correntes", "Activate Checkpoint - Chain Bridge Pier");

            AddSlot("CP_04_Dunes", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                45f, -345f, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, Checkpoint04Dunes, 4.5f,
                "Ativar Checkpoint - Dunas de Vidro Liquefeito", "Activate Checkpoint - Liquefied Glass Dunes");

            AddSlot("CP_02_Chessboard", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -308f, 56f, 55f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, MiragemIds.Checkpoint02Chessboard, 4.5f,
                "Ativar Checkpoint - Claustro Branco de Elien", "Activate Checkpoint - White Cloister of Elien");

            AddSlot("CP_05_OracleBoard", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -118f, 342f, 20f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, Checkpoint05OracleBoard, 4.5f,
                "Ativar Checkpoint - Tabuleiro do Oraculo", "Activate Checkpoint - Oracle Chessboard");

            AddSlot("CP_03_Crypt", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                214f, 238f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, MiragemIds.Checkpoint03Crypt, 4.5f,
                "Ativar Checkpoint - Antecamara da Cripta", "Activate Checkpoint - Crypt Antechamber");

            // Pad de Extracao para a Nave-Mae (Atracadouro das Correntes SO)
            AddSlot("Beacon_MothershipExtract", MiragemAssetCategory.Interactive,
                "Props/beacon_miragem_orbital_extraction", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                -340f, -368f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                MiragemInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar a Nave-Mae Planetaria", "Return to Planetary Mothership");

            // Heroi Lendario: Lucien Vey (Atracadouro das Correntes SO)
            AddSlot("NPC_LucienVey", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_lucien_vey", "Models/Characters/Legendaries/Legendary_04_LucienVey",
                -320f, -332f, -135f, 1.0f, 1.88f, 1.0f, solid: false,
                MiragemInteractKind.LucienCompanion, MiragemIds.LucienHeroKey, 4.8f,
                "Conversar com Lucien Vey (Inquisidor Psionico)", "Talk to Lucien Vey (Psionic Inquisitor)");

            // NPC Ancora: Novico Cego Elien (Claustro Branco Oeste - Dilema Moral 3 Vias)
            AddSlot("NPC_NoviceElien", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_novico_elien", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                -336f, 92f, 130f, 1.0f, 1.76f, 1.0f, solid: false,
                MiragemInteractKind.ElienDilemma, MiragemIds.ElienNpcId, 5.2f,
                "Falar com Novico Cego Elien - Dilema do Oraculo", "Speak with Blind Novice Elien - Oracle Dilemma");

            // Fonte de Silencio (cura 100% HP/MP gratuita para toda a equipe)
            AddSlot("Fountain_SilenceHeal", MiragemAssetCategory.Interactive,
                "Props/prop_miragem_silence_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                -368f, 52f, 90f, 4.8f, 3.6f, 4.8f, solid: true,
                MiragemInteractKind.SilenceFountain, "fountain_silence", 4.8f,
                "Fonte de Silencio (Restaurar 100% HP/MP)", "Fountain of Silence (Restore 100% HP/MP)");

            // 3 Pecas Profeticas do Enigma "O Xadrez da Causalidade Invertida" (Tabuleiro Monumental 8x8 Norte)
            AddSlot("Puzzle_Chess_Rook", MiragemAssetCategory.Puzzle,
                "Puzzle/puzzle_miragem_chess_rook", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                -82f, 316f, 45f, 2.6f, 3.8f, 2.6f, solid: true,
                MiragemInteractKind.ChessRook, "chess_rook", 4.8f,
                "Inverter Torre do Destino (Ruido de Rhea)", "Invert Rook of Destiny (Rhea's Static Noise)");

            AddSlot("Puzzle_Chess_Bishop", MiragemAssetCategory.Puzzle,
                "Puzzle/puzzle_miragem_chess_bishop", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                -38f, 316f, 90f, 2.6f, 3.9f, 2.6f, solid: true,
                MiragemInteractKind.ChessBishop, "chess_bishop", 4.8f,
                "Inverter Bispo do Espelho (Recuo de Dante)", "Invert Mirror Bishop (Dante's Recoil Shot)");

            AddSlot("Puzzle_Chess_King", MiragemAssetCategory.Puzzle,
                "Puzzle/puzzle_miragem_chess_king", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                -60f, 368f, 180f, 3.2f, 4.4f, 3.2f, solid: true,
                MiragemInteractKind.ChessKing, "chess_king", 4.8f,
                "Inverter Rei Invertido (Ponto Cego do Anel)", "Invert Inverted King (Ring Blind-Spot Pulse)");

            // Selo do Ponto Cego (bloqueia entrada na Arena NE ate Enigma ou Dilema - < 24m)
            AddSlot("Gate_BlindSpotSeal", MiragemAssetCategory.Interactive,
                "Architecture/arch_miragem_blindspot_seal", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                SealGateX, SealGateZ, SealGateYawDegrees, 14.0f, 11.0f, 4.2f, solid: true,
                MiragemInteractKind.LabyrinthSeal, "seal_blind_spot", 8.0f,
                "Romper Selo do Ponto Cego (Cripta do Parasita)", "Unseal Blind-Spot Gate (Parasite Crypt)");

            // Altar do Fragmento 5/7 - Cristal do Futuro
            AddSlot("Altar_FutureCrystal05", MiragemAssetCategory.Interactive,
                "Puzzle/altar_miragem_future_crystal", "Models/Crystals/cristal_destino_05",
                354f, 354f, -135f, 2.4f, 4.2f, 2.4f, solid: false,
                MiragemInteractKind.FutureCrystalAltar, MiragemIds.DestinyCrystalItemId, 5.4f,
                "Recolher Fragmento 5/7 - Cristal do Futuro", "Claim Fragment 5/7 - Future Crystal");

            // 4 Baus de Tesouro (3 Normais + 1 Super Bau na Antecamara NE)
            AddSlot("Chest_01_Chains", MiragemAssetCategory.Interactive,
                "Props/chest_miragem_reliquary", "Models/KharDun/treasure_chest_anu",
                -378f, -310f, 128.29f, 2.0f, 1.5f, 1.6f, solid: true,
                MiragemInteractKind.TreasureChest, MiragemIds.Chest01Chains, 4.0f,
                "Abrir Bau do Atracadouro das Correntes", "Open Chain Bridge Pier Chest");

            AddSlot("Chest_02_Chessboard", MiragemAssetCategory.Interactive,
                "Props/chest_miragem_reliquary", "Models/KharDun/treasure_chest_anu",
                -364f, 116f, 130f, 2.0f, 1.5f, 1.6f, solid: true,
                MiragemInteractKind.TreasureChest, MiragemIds.Chest02Chessboard, 4.0f,
                "Abrir Bau do Claustro Branco", "Open White Cloister Chest");

            AddSlot("Chest_03_Crypt", MiragemAssetCategory.Interactive,
                "Props/chest_miragem_reliquary", "Models/KharDun/treasure_chest_anu",
                376f, -98f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                MiragemInteractKind.TreasureChest, MiragemIds.Chest03Crypt, 4.0f,
                "Abrir Relicario das Agulhas de Quartzo", "Open Quartz Needles Reliquary");

            AddSlot("SuperChest_04_Labyrinth", MiragemAssetCategory.Interactive,
                "Props/super_chest_miragem_oracle_vault", "Models/KharDun/super_treasure_chest_anu",
                242f, 206f, -45f, 2.4f, 1.9f, 2.0f, solid: true,
                MiragemInteractKind.SuperChest, MiragemIds.SuperChest04Labyrinth, 4.2f,
                "Abrir Super Bau do Cofre do Oraculo", "Open Silent Oracle Vault Super Chest");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL DOS MOSTEIROS GEMEOS (SO Dourado vs NE Turquesa)
            // =========================================================================
            AddSlot("Cathedral_OracleSanctum_NE", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_oracle_cathedral",
                "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                396f, 396f, -135f, 64f, 116f, 64f, solid: false, yOverride: 1.5f);

            AddSlot("Rotunda_GoldMonastery_SW", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_glass_rotunda",
                "Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome",
                -416f, 84f, 90f, 44f, 42f, 44f, solid: false, yOverride: -1.5f);

            AddSlot("Rotunda_QuartzCrypt_E", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_crypt_dome",
                "Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
                424f, -60f, -90f, 46f, 44f, 46f, solid: false, yOverride: -1.0f);

            AddSlot("Hall_OracleNorthGallery", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_white_crypt_hall",
                "Models/AureaNexo/Buildings/building_chamber_of_contracts_hall",
                -60f, 434f, 180f, 36f, 28f, 28f, solid: false, yOverride: -1.0f);

            AddSlot("Hall_SouthDunesSanctum", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_white_crypt_hall",
                "Models/AureaNexo/Buildings/building_chamber_of_contracts_hall",
                60f, -430f, 0f, 34f, 26f, 26f, solid: false, yOverride: -1.5f);

            // 6 Torres Espelhadas flanqueando o grande Mar de Vidro diagonal
            float[,] spireCoords =
            {
                { -230f, -200f, 45f }, { -120f, -120f, 45f },
                { 120f, -160f, -45f }, { 210f, -240f, -45f },
                { -150f, 180f, 30f },  { 160f, 120f, -30f }
            };
            for (int i = 0; i < spireCoords.GetLength(0); i++)
            {
                AddSlot($"Spire_MirrorTower_{i + 1:00}", MiragemAssetCategory.Structure,
                    "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                    spireCoords[i, 0], spireCoords[i, 1], spireCoords[i, 2], 32f, 68f + (i % 3) * 8f, 32f, solid: false, yOverride: -5.5f);
            }

            // =========================================================================
            // 3. ARCOS DE PASSAGEM NAS PONTES SUSPENSAS & NICHO DA ARENA
            // =========================================================================
            AddSlot("BridgeArch_SW_Oasis_A", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_chain_portal", "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                -268f, -268f, 45f, 22f, 15f, 5f);
            AddSlot("BridgeArch_SW_Oasis_B", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_chain_portal", "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                -62f, -62f, 45f, 22f, 15f, 5f);
            AddSlot("BridgeArch_Oasis_NE_A", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_labyrinth_arch", "Models/VaelMora/portao_de_luz_arco",
                58f, 58f, 45f, 22f, 15f, 5f);
            AddSlot("BridgeArch_Oasis_NE_B", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_labyrinth_arch", "Models/VaelMora/portao_de_luz_arco",
                190f, 190f, 45f, 22f, 15f, 5f);
            AddSlot("Arch_Cloister_W", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_prism_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                -250f, 58f, 75f, 18f, 13f, 4f);
            AddSlot("Arch_Quartz_E", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_prism_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                252f, -46f, -75f, 18f, 13f, 4f);
            AddSlot("Arena_GlassNiche_NW", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_oracle_niche", "Models/VaelMora/arena_nicho_arco",
                286f, 354f, 135f, 12f, 13f, 6f, solid: true);
            AddSlot("Arena_GlassNiche_SE", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_oracle_niche", "Models/VaelMora/arena_nicho_arco",
                354f, 286f, -45f, 12f, 13f, 6f, solid: true);

            // =========================================================================
            // 4. COLUNATAS, OBELISCOS, ARMILARES, ARVORES DE VIDRO & AGULHAS DE QUARTZO
            // =========================================================================
            float[,] pillarCoords =
            {
                { -380f, -365f, 0f }, { -305f, -390f, 0f },
                { -380f, 30f, 0f },   { -290f, 140f, 0f },
                { -44f, -44f, 0f },   { 44f, 44f, 0f },
                { 44f, -44f, 0f },    { -44f, 44f, 0f },
                { 290f, -120f, 0f },  { 390f, 0f, 0f }
            };
            for (int i = 0; i < pillarCoords.GetLength(0); i++)
            {
                AddSlot($"Pillar_Marble_{i + 1:00}", MiragemAssetCategory.Monastery,
                    "Architecture/arch_miragem_marble_pillar", "Models/AureaNexo/Architecture/arch_pillar_corinthian",
                    pillarCoords[i, 0], pillarCoords[i, 1], pillarCoords[i, 2], 3.8f, 13.0f, 3.8f, solid: true);
            }

            float[,] obeliskCoords =
            {
                { -290f, -305f, 30f }, { 145f, -360f, -30f },
                { -155f, 315f, 145f }, { 25f, 388f, 20f },
                { 288f, -16f, 0f },    { 388f, -108f, 45f },
                { 204f, 260f, 40f },   { 260f, 204f, -40f }
            };
            for (int i = 0; i < obeliskCoords.GetLength(0); i++)
            {
                AddSlot($"Obelisk_Mirror_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_mirror_obelisk",
                    "Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire",
                    obeliskCoords[i, 0], obeliskCoords[i, 1], obeliskCoords[i, 2], 4.8f, 14.5f, 4.8f, solid: true);
            }

            float[,] armillaryCoords =
            {
                { 0f, 0f, 0f },
                { -318f, -296f, 20f }, { 60f, -310f, -20f },
                { -318f, 114f, 45f },  { 330f, -12f, 180f }
            };
            for (int i = 0; i < armillaryCoords.GetLength(0); i++)
            {
                AddSlot($"Tech_Armillary_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_celestial_armillary", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                    armillaryCoords[i, 0], armillaryCoords[i, 1], armillaryCoords[i, 2], 4.8f, 5.8f, 4.8f, solid: true);
            }

            float[,] statueCoords =
            {
                { -300f, 80f, 120f }, { 300f, -72f, -90f },
                { 300f, -36f, -90f }, { 196f, 208f, 45f }
            };
            for (int i = 0; i < statueCoords.GetLength(0); i++)
            {
                AddSlot($"Statue_SilentMonk_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_oracle_statue", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                    statueCoords[i, 0], statueCoords[i, 1], statueCoords[i, 2], 3.4f, 6.8f, 3.4f, solid: true);
            }

            // Fonte cristalina central no Oasis dos Espelhos Calmos
            AddSlot("Prop_OasisMirrorFountain", MiragemAssetCategory.Prop,
                "Props/prop_miragem_silence_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                22f, -22f, 45f, 6.5f, 4.8f, 6.5f, solid: true);

            // 3 Novicos silenciosos do mosteiro
            AddSlot("NPC_MonasteryNovice_01", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_monk_novice", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                -350f, -315f, 40f, 0.95f, 1.74f, 0.95f);
            AddSlot("NPC_MonasteryNovice_02", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_monk_novice", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                -18f, -32f, 145f, 0.95f, 1.74f, 0.95f);
            AddSlot("NPC_MonasteryNovice_03", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_monk_novice", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                -314f, 128f, -30f, 0.95f, 1.74f, 0.95f);

            // Luminarias douradas
            float[,] lampCoords =
            {
                { -356f, -356f, 0f }, { -320f, -365f, 0f },
                { -52f, -18f, 0f },   { 52f, 18f, 0f },
                { -104f, 308f, 45f }, { -16f, 308f, -45f },
                { 200f, 224f, 45f },  { 224f, 200f, -45f }
            };
            for (int i = 0; i < lampCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_GoldLamp_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_prism_lamp", "Models/AureaNexo/Props/prop_imperial_gold_street_lamp",
                    lampCoords[i, 0], lampCoords[i, 1], lampCoords[i, 2], 1.8f, 5.8f, 1.8f, solid: true);
            }

            // Arvores de Vidro (Oasis, Mosteiro SO, Tabuleiro e Quartzo NE)
            float[,] glassTreeCoords =
            {
                { -392f, -340f, 15f }, { -312f, -408f, -25f },
                { -54f, 38f, 30f },    { 54f, -38f, -40f },
                { -388f, 68f, 45f },   { -142f, 378f, 120f },
                { 382f, -30f, -60f },  { 360f, 12f, -110f }
            };
            for (int i = 0; i < glassTreeCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_GlassTree_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_glass_tree",
                    i % 2 == 0 ? "Models/VaelMora/arvore_vidro_a" : "Models/VaelMora/arvore_vidro_b",
                    glassTreeCoords[i, 0], glassTreeCoords[i, 1], glassTreeCoords[i, 2], 6.0f, 10.5f, 6.0f, solid: true);
            }

            // Agulhas colossais de cristal/quartzo emergindo do Mar de Vidro diagonal e dunas
            float[,] duneShardCoords =
            {
                { -210f, 120f, 18f },  { -120f, 210f, -24f },
                { 120f, -220f, 70f },  { 220f, -120f, -75f },
                { 410f, -180f, 35f },  { 440f, 30f, -42f },
                { -440f, -210f, 12f }, { -450f, 220f, -55f },
                { 80f, -455f, 28f },   { -200f, 445f, -32f }
            };
            for (int i = 0; i < duneShardCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_GlassDuneShard_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_vitrified_shard", "Models/VaelMora/arena_pilar_cristal",
                    duneShardCoords[i, 0], duneShardCoords[i, 1], duneShardCoords[i, 2], 18f, 34f + (i % 3) * 8f, 18f, solid: false, yOverride: -6.2f);
            }

            // Bancos de marmore dedicados (Claustro, Oasis e Atracadouro SO)
            float[,] benchCoords =
            {
                { -352f, -350f, 45f },  { -328f, -352f, -35f },
                { -14f, 12f, 135f },    { 14f, -10f, -45f },
                { -318f, 68f, 120f },   { -352f, 80f, 90f }
            };
            for (int i = 0; i < benchCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_MarbleBench_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_marble_bench", "Models/AureaNexo/Props/prop_imperial_crystal_bench",
                    benchCoords[i, 0], benchCoords[i, 1], benchCoords[i, 2], 2.4f, 1.1f, 1.0f, solid: true);
            }

            // Atrios/leitoris do Oraculo dedicados (Claustro, Oasis e Atracadouro SO)
            float[,] lecternCoords =
            {
                { -344f, 102f, 145f },  { -318f, 100f, -140f },
                { 0f, 34f, 180f },      { -326f, -318f, -135f }
            };
            for (int i = 0; i < lecternCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_OracleLectern_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_oracle_lectern", "Models/KharDun/prop_crystal_pedestal",
                    lecternCoords[i, 0], lecternCoords[i, 1], lecternCoords[i, 2], 1.2f, 1.5f, 1.0f, solid: true);
            }

            // Marcos de ruinas submersas nos cantos mortos do Mar de Vidro (NO e SE)
            AddSlot("Spire_SunkenRuin_NW", MiragemAssetCategory.Structure,
                "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -340f, 340f, 28f, 38f, 52f, 38f, solid: false, yOverride: -14.5f);
            AddSlot("Spire_SunkenRuin_SE", MiragemAssetCategory.Structure,
                "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                340f, -340f, -142f, 38f, 52f, 38f, solid: false, yOverride: -14.5f);

            return list;
        }

        /// <summary>
        /// 28 Spawns oficiais escalando por todos os 7 habitats (Lv. 46 SO -> Lv. 65 Esfinge -> Lv. 68 Parasita Psiquico NE).
        /// </summary>
        public static List<MiragemEnemySpawnSpec> GetEnemySpawns()
        {
            return new List<MiragemEnemySpawnSpec>(28)
            {
                // --- 05a ATRACADOURO DAS CORRENTES SO (Lv. 46-49) ---
                Mob("miragem_mob_01", MiragemIds.VoidBeetleSpeciesId, "Besouro do Vazio", "Void Beetle", MiragemZoneId.Zone05a_PonteDeCorrentes, -296f, -340f, 8f, 1.75f),
                Mob("miragem_mob_02", MiragemIds.VoidBeetleSpeciesId, "Besouro do Vazio Vitrificado", "Vitrified Void Beetle", MiragemZoneId.Zone05a_PonteDeCorrentes, -236f, -340f, 8f, 1.75f),
                Mob("miragem_mob_03", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao-Foton da Ponte", "Bridge Photon Scorpion", MiragemZoneId.Zone05a_PonteDeCorrentes, -192f, -192f, 7f, 1.85f),

                // --- 05a DUNAS DE VIDRO LIQUEFEITO SUL (Lv. 50-56) ---
                Mob("miragem_mob_04", MiragemIds.VoidBeetleSpeciesId, "Besouro das Dunas Solares", "Solar Dune Beetle", MiragemZoneId.Zone05a_PonteDeCorrentes, -110f, -340f, 9f, 1.80f),
                Mob("miragem_mob_05", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao-Foton das Dunas", "Dune Photon Scorpion", MiragemZoneId.Zone05a_PonteDeCorrentes, -24f, -332f, 9f, 1.85f),
                Mob("miragem_mob_06", MiragemIds.VoidBeetleSpeciesId, "Escaravelho de Vidro Liquido", "Liquid-Glass Beetle", MiragemZoneId.Zone05a_PonteDeCorrentes, 92f, -370f, 9f, 1.85f),
                Mob("miragem_mob_07", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao Prismático Sul", "Southern Prismatic Scorpion", MiragemZoneId.Zone05a_PonteDeCorrentes, 118f, -310f, 9f, 1.90f),
                Mob("miragem_mob_08", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao da Fenda Quente", "Warm-Rift Scorpion", MiragemZoneId.Zone05c_CriptaBranca, 185f, -252f, 8f, 1.90f),

                // --- 05a OASIS DOS ESPELHOS CALMOS CENTRO (Lv. 54-56) ---
                Mob("miragem_mob_09", MiragemIds.VoidBeetleSpeciesId, "Besouro do Espelho Calmo", "Calm-Mirror Beetle", MiragemZoneId.Zone05a_PonteDeCorrentes, -48f, -36f, 8f, 1.85f),
                Mob("miragem_mob_10", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao da Margem Turquesa", "Turquoise-Shore Scorpion", MiragemZoneId.Zone05a_PonteDeCorrentes, 48f, 28f, 8f, 1.90f),

                // --- 05b CLAUSTRO BRANCO OESTE (Lv. 51-56) ---
                Mob("miragem_mob_11", MiragemIds.VoidBeetleSpeciesId, "Besouro do Claustro", "Cloister Void Beetle", MiragemZoneId.Zone05b_PatioDoTabuleiro, -334f, -46f, 8f, 1.85f),
                Mob("miragem_mob_12", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao do Marmore Branco", "White-Marble Scorpion", MiragemZoneId.Zone05b_PatioDoTabuleiro, -280f, 28f, 8f, 1.90f),
                Mob("miragem_mob_13", MiragemIds.VoidBeetleSpeciesId, "Guardiao Carapaca-de-Vidro", "Glass-Shell Beetle", MiragemZoneId.Zone05b_PatioDoTabuleiro, -370f, 18f, 7f, 1.90f),
                Mob("miragem_mob_14", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao do Viaduto Oeste", "West-Viaduct Scorpion", MiragemZoneId.Zone05b_PatioDoTabuleiro, -234f, 198f, 8f, 1.95f),
                Mob("miragem_mob_15", MiragemIds.AbyssalEyeSpeciesId, "Olho Sombrio do Claustro", "Cloister Shadow Eye", MiragemZoneId.Zone05b_PatioDoTabuleiro, -320f, 134f, 8f, 2.05f),

                // --- 05b TABULEIRO MONUMENTAL 8x8 NORTE (Lv. 59-61) ---
                Mob("miragem_mob_16", MiragemIds.VoidBeetleSpeciesId, "Escaravelho da Casa Negra", "Black-Square Beetle", MiragemZoneId.Zone05b_PatioDoTabuleiro, -110f, 290f, 8f, 1.90f),
                Mob("miragem_mob_17", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao-Foton do Tabuleiro", "Chessboard Photon Scorpion", MiragemZoneId.Zone05b_PatioDoTabuleiro, -60f, 290f, 8f, 1.95f),
                Mob("miragem_mob_18", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao-Foton Cacador", "Hunter Photon Scorpion", MiragemZoneId.Zone05b_PatioDoTabuleiro, -8f, 340f, 8f, 1.95f),
                Mob("miragem_mob_19", MiragemIds.AbyssalEyeSpeciesId, "Olho do Rei Invertido", "Inverted-King Eye", MiragemZoneId.Zone05b_PatioDoTabuleiro, -24f, 392f, 8f, 2.10f),

                // --- 05c AGULHAS DE QUARTZO LESTE (Lv. 59-61 + Mini-Boss Esfinge Lv. 65) ---
                Mob("miragem_mob_20", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao-Foton de Sal", "Salt-Flat Photon Scorpion", MiragemZoneId.Zone05c_CriptaBranca, 292f, -138f, 8f, 1.95f),
                Mob("miragem_mob_21", MiragemIds.AbyssalEyeSpeciesId, "Olho Abissal Flutuante", "Floating Abyssal Eye", MiragemZoneId.Zone05c_CriptaBranca, 304f, -68f, 8f, 2.10f),
                Mob("miragem_mob_22", MiragemIds.AbyssalEyeSpeciesId, "Olho Abissal das Agulhas", "Quartz-Needles Abyssal Eye", MiragemZoneId.Zone05c_CriptaBranca, 376f, -16f, 8f, 2.15f),
                Mob("miragem_mob_23", MiragemIds.PhotonScorpionSpeciesId, "Escorpiao-Foton Prismatico", "Prismatic Photon Scorpion", MiragemZoneId.Zone05c_CriptaBranca, 306f, 22f, 8f, 2.05f),
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_miniboss_oracle_sphinx", SpeciesId = MiragemIds.OracleSphinxMiniBossId,
                    DisplayNamePt = "Esfinge de Vidro da Miragem", DisplayNameEn = "Mirage Glass Sphinx",
                    Zone = MiragemZoneId.Zone05c_CriptaBranca, Level = 65,
                    IsMiniBoss = true,
                    PosX = 346f, PosZ = -58f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Bosses/boss_miragem_oracle_sphinx",
                    FallbackModelPath = "Models/Monsters/monster_eclipse_hollow_knight", VisualHeightMeters = 3.45f
                },

                // --- 05d CRIPTA DO PARASITA PSIQUICO NE (Lv. 61-64 + Chefe Final Lv. 68) ---
                Mob("miragem_mob_24", MiragemIds.AbyssalEyeSpeciesId, "Olho Vigia do Viaduto", "Viaduct Watcher Eye", MiragemZoneId.Zone05d_LabirintoPsiquico, 196f, 240f, 7f, 2.20f),
                Mob("miragem_mob_25", MiragemIds.AbyssalEyeSpeciesId, "Olho Profetico do Oraculo", "Prophetic Oracle Eye", MiragemZoneId.Zone05d_LabirintoPsiquico, 240f, 196f, 7f, 2.20f),
                Mob("miragem_mob_26", MiragemIds.AbyssalEyeSpeciesId, "Sentinela da Noite Eterna", "Eternal Night Sentinel", MiragemZoneId.Zone05d_LabirintoPsiquico, 296f, 320f, 7f, 2.25f),
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_boss_psychic_parasite", SpeciesId = MiragemIds.PsychicParasiteBossId,
                    DisplayNamePt = "Parasita Psiquico da Noite Eterna", DisplayNameEn = "Psychic Parasite of Eternal Night",
                    Zone = MiragemZoneId.Zone05d_LabirintoPsiquico, Level = 68,
                    IsFinalBoss = true,
                    PosX = ArenaCenterX, PosZ = ArenaCenterZ, PatrolRadius = 5f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Bosses/boss_miragem_psychic_parasite",
                    FallbackModelPath = "Models/Monsters/monster_shadow_inquisitor", VisualHeightMeters = 3.70f
                }
            };
        }

        private static MiragemEnemySpawnSpec Mob(
            string id, string species, string pt, string en,
            MiragemZoneId zone, float x, float z, float patrol, float height)
        {
            string drop;
            string fb;
            if (species == MiragemIds.AbyssalEyeSpeciesId)
            {
                drop = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_abyssal_eye";
                fb = "Models/Monsters/monster_abyssal_eye";
            }
            else if (species == MiragemIds.PhotonScorpionSpeciesId)
            {
                drop = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion";
                fb = "Models/Monsters/monster_photon_scorpion";
            }
            else
            {
                drop = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle";
                fb = "Models/Monsters/monster_void_beetle";
            }

            int level = MapDepthLevelRules.ComputeLinearDepthLevel(
                x, z, DefaultSpawnX, DefaultSpawnZ, 40f, 920f, 46, 64);

            return new MiragemEnemySpawnSpec
            {
                SpawnId = id,
                SpeciesId = species,
                DisplayNamePt = pt,
                DisplayNameEn = en,
                Zone = zone,
                Level = level,
                PosX = x,
                PosZ = z,
                PatrolRadius = patrol,
                DropInModelPath = drop,
                FallbackModelPath = fb,
                VisualHeightMeters = height
            };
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
