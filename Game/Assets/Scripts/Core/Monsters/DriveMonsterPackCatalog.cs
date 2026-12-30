using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Arquétipo de rig esquelético dos 100 monstros únicos do pacote Google Drive (zips 1..109).
    /// </summary>
    public enum DriveMonsterRigArchetype
    {
        Biped = 0,
        BipedTail = 1,
        Winged = 2,
        Quadruped = 3,
        Crustacean = 4,
        Serpent = 5,
        JellyHover = 6,
        Blob = 7
    }

    /// <summary>
    /// Modo de locomoção em campo dos monstros do pacote Google Drive.
    /// </summary>
    public enum DriveMonsterLocomotionMode
    {
        Grounded = 0,
        Hovering = 1,
        Floating3D = 2
    }

    /// <summary>
    /// Definição completa de um dos 100 monstros únicos do pacote Google Drive (zips 1..109,
    /// excluindo as 9 duplicatas confirmadas por hash: 8, 10, 27, 48, 49, 51, 85, 88 e 93).
    /// Sem miniaturas quadradas de skill (<see cref="IconResourcePath"/> permanece vazio).
    /// </summary>
    [Serializable]
    public sealed class DriveMonsterDef
    {
        public string MonsterId;
        public int ZipNumber;
        public DriveBossPhaseId PhaseId;
        public string PhasePlanetId;
        public string PhaseLabel;
        public DriveMonsterRigArchetype RigArchetype;
        public DriveMonsterLocomotionMode LocomotionMode;
        public string NameBr;
        public string NameEn;
        public int Level;
        public float ScaleMeters;
        public float MaxHp;
        public float Attack;
        public float Defense;
        public float AggroRangeMeters;
        public float LeashRangeMeters;
        public float RespawnSeconds;
        public string PrimaryHex;
        public string SecondaryHex;
        public string ModelResourcePath;
        public string TexturePrefix;
        public string SignatureSkillNameBr;
        public string SignatureSkillNameEn;
        public string IconResourcePath;

        public string GetName(bool english) => english ? NameEn : NameBr;
        public string GetSignatureSkillName(bool english) => english ? SignatureSkillNameEn : SignatureSkillNameBr;
    }

    /// <summary>
    /// Catálogo puro (zero UnityEngine, C# 9.0) dos 100 monstros únicos do pacote Google Drive
    /// (zips 1..109 sem duplicatas 8, 10, 27, 48, 49, 51, 85, 88, 93). Reutiliza
    /// <see cref="DriveBossPhaseId"/> e mapeamento de fases de <see cref="DriveBossPackCatalog"/>.
    /// </summary>
    public static class DriveMonsterPackCatalog
    {
        public const string ModelsRoot = "Models/DriveMonsters";
        public const string TexturesRoot = "Textures/DriveMonsters";

        public const int MonsterCount = 100;
        public const int ClipCount = 8;
        public const float ClipFps = 30f;
        public const float MinRespawnSeconds = 48f;
        public const float MaxRespawnSeconds = 60f;

        private static readonly int[] _excludedDuplicateZipNumbers =
        {
            8, 10, 27, 48, 49, 51, 85, 88, 93
        };

        private static readonly List<DriveMonsterDef> _allMonsters = new List<DriveMonsterDef>(MonsterCount);
        private static readonly Dictionary<string, DriveMonsterDef> _byId =
            new Dictionary<string, DriveMonsterDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, DriveMonsterDef> _byZip =
            new Dictionary<int, DriveMonsterDef>(MonsterCount);
        private static readonly Dictionary<DriveBossPhaseId, List<DriveMonsterDef>> _byPhase =
            new Dictionary<DriveBossPhaseId, List<DriveMonsterDef>>();
        private static bool _initialized;

        public static IReadOnlyList<int> ExcludedDuplicateZipNumbers => _excludedDuplicateZipNumbers;

        public static IReadOnlyList<DriveMonsterDef> AllMonsters
        {
            get
            {
                EnsureInitialized();
                return _allMonsters;
            }
        }

        public static string GetModelResourcePath(string monsterId)
        {
            return $"{ModelsRoot}/{monsterId}";
        }

        public static string GetTexturePrefix(string monsterId)
        {
            return $"{TexturesRoot}/tex_{monsterId}";
        }

        public static DriveMonsterDef FindById(string monsterId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(monsterId))
                return null;
            return _byId.TryGetValue(monsterId.Trim(), out DriveMonsterDef def) ? def : null;
        }

        public static DriveMonsterDef FindByZipNumber(int zipNumber)
        {
            EnsureInitialized();
            return _byZip.TryGetValue(zipNumber, out DriveMonsterDef def) ? def : null;
        }

        public static IReadOnlyList<DriveMonsterDef> GetMonstersForPhase(DriveBossPhaseId phase)
        {
            EnsureInitialized();
            return _byPhase.TryGetValue(phase, out List<DriveMonsterDef> list)
                ? list
                : Array.Empty<DriveMonsterDef>();
        }

        public static IReadOnlyList<DriveMonsterDef> GetMonstersForPhase(string phasePlanetId)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(phasePlanetId, out DriveBossPhaseId phase))
                return Array.Empty<DriveMonsterDef>();
            return GetMonstersForPhase(phase);
        }

        public static IReadOnlyList<DriveMonsterDef> GetMonstersForPhase(PlanetaryMonsterMapId mapId)
        {
            switch (mapId)
            {
                case PlanetaryMonsterMapId.FerrumIX: return GetMonstersForPhase(DriveBossPhaseId.FerrumIX);
                case PlanetaryMonsterMapId.NoZero: return GetMonstersForPhase(DriveBossPhaseId.NoZero);
                case PlanetaryMonsterMapId.MiragemDeVidro: return GetMonstersForPhase(DriveBossPhaseId.MiragemDeVidro);
                case PlanetaryMonsterMapId.SelvaVyr: return GetMonstersForPhase(DriveBossPhaseId.SelvaVyr);
                case PlanetaryMonsterMapId.FendaDestrocos: return GetMonstersForPhase(DriveBossPhaseId.FendaDestrocos);
                case PlanetaryMonsterMapId.EclipsePerpetuo: return GetMonstersForPhase(DriveBossPhaseId.EclipsePerpetuo);
                case PlanetaryMonsterMapId.MarDeNevoa: return GetMonstersForPhase(DriveBossPhaseId.MarDeNevoa);
                default: return Array.Empty<DriveMonsterDef>();
            }
        }

        private static void EnsureInitialized()
        {
            if (_initialized)
                return;
            _initialized = true;
            PopulateAllMonsters();
        }

        private static void PopulateAllMonsters()
        {
            // Mar de Névoa (F9, oceânico/abissal, Lv 87-91) — 41 monstros
            Register("dm_001_caranguejo_abissal", 1, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Caranguejo Abissal", "Abyssal Crab", 87, 2.3f, 10750f, 172f, 95f, 14.0f, 36.0f, 50.0f, "#6E5A4C", "#3899A8", "Pinça de Pressão", "Crushing Pincer");
            Register("dm_002_tritao_pedra", 2, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Tritão de Pedra", "Stone Fishman", 88, 2.4f, 11150f, 186f, 97f, 15.0f, 38.0f, 52.0f, "#757A76", "#3E8CA3", "Punho de Basalto", "Basalt Fist");
            Register("dm_003_guelra_nevoa", 3, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Guerreiro das Guelras", "Mist Gillman", 87, 2.1f, 9200f, 175f, 73f, 15.0f, 38.0f, 48.0f, "#4B6E75", "#D16A5A", "Estocada Salobra", "Brackish Thrust");
            Register("dm_004_caranguejo_blindado", 4, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Caranguejo Blindado", "Armored Sea Crab", 89, 2.6f, 13200f, 190f, 115f, 15.0f, 38.0f, 56.0f, "#3D4E59", "#34B3D1", "Carapaça de Fossa", "Trench Carapace");
            Register("dm_005_elfo_marinho", 5, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Elfo Marinho", "Sea Elf", 88, 2.0f, 8900f, 197f, 71f, 17.0f, 42.0f, 50.0f, "#487B87", "#7CE0D8", "Lança de Correnteza", "Riptide Lance");
            Register("dm_006_arraia_martelo", 6, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Arraia Martelo", "Hammerhead Ray", 89, 2.3f, 10850f, 201f, 85f, 16.0f, 40.0f, 52.0f, "#73695D", "#4DB6C4", "Varredura de Martelo", "Hammerhead Sweep");
            Register("dm_007_lula_sombria", 7, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Lula Sombria", "Squid-Man", 89, 2.2f, 10000f, 209f, 78f, 17.0f, 42.0f, 54.0f, "#4D5E6B", "#B85C6E", "Chicote de Tentáculos", "Tentacle Lash");
            Register("dm_009_axolote_guerreiro", 9, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Axolote Guerreiro", "Axolotl Warrior", 88, 2.1f, 9700f, 188f, 78f, 16.0f, 40.0f, 50.0f, "#506D78", "#E3745B", "Guelra Regenerativa", "Regen Gill Burst");
            Register("dm_011_sapo_espinhoso", 11, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Sapo Espinhoso", "Spiky Sea Toad", 87, 2.2f, 11050f, 169f, 87f, 14.0f, 35.0f, 50.0f, "#5C5B4D", "#C46B43", "Salto de Espinhos", "Spine Slam Leap");
            Register("dm_012_caranguejo_ciber_mar", 12, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Caranguejo Ciber-Concha", "Cyber-Shell Crab", 90, 2.7f, 14050f, 213f, 117f, 16.0f, 40.0f, 58.0f, "#3D5566", "#2FD4F5", "Descarga de Casco", "Shell Arc Discharge");
            Register("dm_013_salamandra_abissal", 13, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Salamandra Abissal", "Abyssal Salamander", 87, 1.8f, 8250f, 179f, 67f, 15.0f, 38.0f, 48.0f, "#45525C", "#4BA8B8", "Mordida de Lodo", "Silt Snap");
            Register("dm_014_demonio_morcego_mar", 14, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Hovering, "Morcego Abissal", "Abyssal Bat-Fiend", 90, 2.5f, 10950f, 225f, 84f, 18.0f, 44.0f, 54.0f, "#4A4E59", "#C47241", "Mergulho Sônico", "Sonic Dive");
            Register("dm_015_golem_coral", 15, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Golem de Coral", "Coral Golem", 91, 3.0f, 16100f, 213f, 131f, 15.0f, 38.0f, 60.0f, "#8F9AA3", "#D97F62", "Muralha de Recife", "Reef Impact Slam");
            Register("dm_016_harpia_tempestade", 16, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Hovering, "Harpia da Tempestade", "Storm Harpy", 90, 2.4f, 10600f, 228f, 81f, 18.0f, 44.0f, 54.0f, "#5E584D", "#E69B3A", "Rajada de Vento", "Gale Wingburst");
            Register("dm_017_foca_abissal", 17, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Foca Abissal", "Abyssal Seal", 87, 2.0f, 10200f, 162f, 82f, 14.0f, 36.0f, 49.0f, "#44545E", "#38C2D6", "Investida Glacial", "Cold Surge Rush");
            Register("dm_018_lagarto_mergulhador", 18, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Lagarto Mergulhador", "Lizard Diver", 88, 2.1f, 9500f, 186f, 78f, 15.0f, 38.0f, 50.0f, "#526D7A", "#C97D55", "Rasgo de Escamas", "Scale Ripper");
            Register("dm_019_cavaleiro_crustaceo", 19, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Cavaleiro Crustáceo", "Crustacean Knight", 91, 2.5f, 13800f, 229f, 119f, 16.0f, 42.0f, 58.0f, "#4E4D54", "#CF593E", "Corte de Tenaz", "Pincer Halberd");
            Register("dm_020_pescador_arpao", 20, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Pescador de Arpão", "Harpoon Fishman", 89, 2.3f, 10650f, 209f, 85f, 17.0f, 42.0f, 52.0f, "#57656E", "#C49C5C", "Arpão Perfurante", "Piercing Harpoon");
            Register("dm_021_mago_agua_viva", 21, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Mago Água-Viva", "Jelly-Brain Mage", 90, 2.2f, 9800f, 232f, 77f, 18.0f, 44.0f, 55.0f, "#4B6370", "#4AE3FF", "Pulso Sináptico", "Synaptic Surge");
            Register("dm_022_gargula_marinha", 22, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Gárgula Marinha", "Sea Gargoyle", 89, 2.4f, 12150f, 198f, 99f, 16.0f, 39.0f, 53.0f, "#6E7378", "#3FBAC7", "Esmagamento de Rocha", "Crag Crusher");
            Register("dm_023_cria_kraken", 23, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.JellyHover, DriveMonsterLocomotionMode.Hovering, "Cria do Kraken", "Kraken Spawn", 91, 2.7f, 13550f, 231f, 100f, 18.0f, 44.0f, 59.0f, "#5E5B61", "#D9663F", "Vórtice de Tentáculos", "Kraken Vortex");
            Register("dm_024_ceifador_alga", 24, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Ceifador de Algas", "Kelp Reaper", 89, 2.3f, 10450f, 209f, 84f, 16.0f, 40.0f, 52.0f, "#48594E", "#4CC0C4", "Laço de Alga", "Kelp Snare Slash");
            Register("dm_025_espreitador_fossa", 25, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Espreitador da Fossa", "Trench Stalker", 88, 2.1f, 8300f, 208f, 66f, 17.0f, 44.0f, 49.0f, "#3D404A", "#9E4F5E", "Garra de Emboscada", "Ambush Rake");
            Register("dm_026_morsa_bruta", 26, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Morsa Bruta", "Walrus Brute", 90, 2.7f, 14300f, 209f, 110f, 15.0f, 38.0f, 57.0f, "#5E5954", "#3BB5C9", "Presas de Impacto", "Tusk Batter");
            Register("dm_028_ourico_rastejante", 28, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Ouriço Rastejante", "Urchin Crawler", 88, 2.0f, 10300f, 194f, 97f, 14.0f, 36.0f, 50.0f, "#2E353D", "#D16945", "Salva de Agulhas", "Quill Volley");
            Register("dm_029_tartaruga_mordedora", 29, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Tartaruga Mordedora", "Snapping Turtle", 88, 2.1f, 12350f, 172f, 107f, 14.0f, 35.0f, 52.0f, "#4E574D", "#9B8D68", "Bote da Casca", "Shell Snap Bite");
            Register("dm_030_mimico_ostra", 30, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Mímico de Ostra", "Clam-Maw Mimic", 90, 2.4f, 13150f, 221f, 106f, 14.0f, 34.0f, 56.0f, "#999487", "#D47B77", "Mandíbula de Pérola", "Pearl Maw Chomp");
            Register("dm_031_golias_fossa", 31, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Golias da Fossa", "Trench Goliath", 91, 3.1f, 15900f, 237f, 123f, 16.0f, 42.0f, 60.0f, "#4D5C66", "#D95D4E", "Tremor Abissal", "Abyssal Quake");
            Register("dm_032_homem_tubarao", 32, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Homem-Tubarão", "Shark-Man", 89, 2.3f, 11050f, 216f, 84f, 17.0f, 44.0f, 53.0f, "#6E858E", "#A7D4DB", "Frenesi de Sangue", "Blood Frenzy");
            Register("dm_033_ogro_craca", 33, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Ogro das Cracas", "Barnacle Ogre", 90, 2.8f, 14500f, 213f, 113f, 15.0f, 38.0f, 57.0f, "#6E6563", "#D97F3B", "Erupção de Cracas", "Barnacle Burst");
            Register("dm_034_ciclope_morcego", 34, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Floating3D, "Ciclope Morcego", "Cyclops Bat-Eye", 91, 2.5f, 12150f, 245f, 88f, 19.0f, 46.0f, 58.0f, "#524C54", "#E6B43E", "Olhar da Maré", "Tidal Gaze");
            Register("dm_035_nucleo_lanterna", 35, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Sentinela Lanterna", "Lantern Core", 89, 2.2f, 10200f, 209f, 85f, 16.0f, 42.0f, 52.0f, "#5D6169", "#F59E2D", "Clarão Abissal", "Abyssal Flare");
            Register("dm_036_agua_viva_gigante", 36, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.JellyHover, DriveMonsterLocomotionMode.Floating3D, "Água-Viva Gigante", "Giant Jellyfish", 91, 3.0f, 14000f, 237f, 98f, 18.0f, 44.0f, 60.0f, "#415D6B", "#3CE8FF", "Descarga de Medusas", "Medusa Shock");
            Register("dm_039_bruto_recife", 39, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Bruto do Recife", "Reef Brute", 90, 2.6f, 13600f, 217f, 110f, 16.0f, 40.0f, 56.0f, "#647B85", "#9EC4C9", "Ariete de Coral", "Coral Ram");
            Register("dm_040_sapo_lodo", 40, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Sapo do Lodo", "Mudskipper Toad", 87, 1.9f, 8850f, 169f, 73f, 14.0f, 36.0f, 48.0f, "#4D4540", "#C46241", "Cuspe de Salmoura", "Brine Spit");
            Register("dm_041_gorila_manta", 41, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Gorila Manta", "Manta Gorilla", 90, 2.7f, 13850f, 221f, 106f, 16.0f, 40.0f, 57.0f, "#4E6370", "#D1865A", "Batida das Barbatanas", "Fin Drum Slam");
            Register("dm_042_devorador_mente", 42, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.JellyHover, DriveMonsterLocomotionMode.Hovering, "Devorador Mental", "Mind Flayer", 91, 2.4f, 11450f, 249f, 88f, 19.0f, 46.0f, 59.0f, "#596070", "#B45EA8", "Onda Psíquica", "Psychic Ripple");
            Register("dm_043_pirata_peixe", 43, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Corsário das Águas", "Pirate Fishman", 88, 2.2f, 9700f, 194f, 79f, 16.0f, 40.0f, 50.0f, "#62737A", "#9E7852", "Tiro de Mosquete", "Brine Shot");
            Register("dm_045_tubarao_terra", 45, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Tubarão Terrestre", "Land Shark", 89, 2.2f, 11300f, 216f, 87f, 17.0f, 44.0f, 52.0f, "#3D4F54", "#8DB8C4", "Corrida de Mandíbula", "Jaw Dash");
            Register("dm_053_tritao_turquesa", 53, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Tritão Turquesa", "Teal Triton", 88, 2.2f, 10100f, 190f, 82f, 16.0f, 40.0f, 51.0f, "#49A8A8", "#D6BD7A", "Lança de Espuma", "Foam Spear");
            Register("dm_058_gosma_biolum", 58, DriveBossPhaseId.MarDeNevoa, DriveMonsterRigArchetype.Blob, DriveMonsterLocomotionMode.Grounded, "Gosma Bioluminescente", "Bio-Luminescent Blob", 88, 2.3f, 11950f, 172f, 87f, 14.0f, 35.0f, 52.0f, "#5D7A8A", "#4CE8FF", "Estouro Luminescente", "Glow Rupture");

            // Selva Vyr (F6, selva/insetos/fungos, Lv 70-76) — 21 monstros
            Register("dm_037_mariposa_ambar", 37, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Floating3D, "Mariposa Âmbar", "Amber Moth", 71, 2.2f, 5100f, 127f, 45f, 17.0f, 42.0f, 50.0f, "#6E5A42", "#E89A3C", "Poeira de Âmbar", "Amber Dust");
            Register("dm_044_lagarto_branco", 44, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Lagarto Alvo", "White Lizard", 72, 2.2f, 6150f, 127f, 55f, 15.0f, 38.0f, 50.0f, "#C4C2BA", "#967B6B", "Chicote de Cauda", "Tail Whip");
            Register("dm_046_besouro_chifrudo", 46, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Besouro Chifrudo", "Horned Beetle", 74, 2.4f, 8150f, 141f, 77f, 15.0f, 38.0f, 54.0f, "#383440", "#A66A5A", "Investida de Chifre", "Horn Ram");
            Register("dm_047_besouro_musgo", 47, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Besouro de Musgo", "Mossy Beetle", 73, 2.3f, 8050f, 122f, 76f, 14.0f, 36.0f, 54.0f, "#4B5E38", "#C4B44B", "Explosão de Musgo", "Moss Spore Puff");
            Register("dm_052_sapo_musgoso", 52, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Sapo Musgoso", "Mossy Toad", 70, 2.1f, 6150f, 103f, 54f, 13.0f, 34.0f, 48.0f, "#678A6B", "#B89A54", "Onda de Pantanal", "Bog Belly Slam");
            Register("dm_054_carrapato_neon", 54, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Carrapato Luminoso", "Glow Tick", 72, 1.8f, 5900f, 132f, 57f, 15.0f, 38.0f, 49.0f, "#36383D", "#2BE2FF", "Mordida Voltaica", "Volt Bite");
            Register("dm_056_mariposa_atlas", 56, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Floating3D, "Mariposa Atlas", "Pale Atlas Moth", 73, 2.5f, 6200f, 140f, 52f, 18.0f, 44.0f, 52.0f, "#CFC2A5", "#8B7456", "Vendaval de Esporos", "Spore Gale");
            Register("dm_057_cavaleiro_cogumelo", 57, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Cavaleiro Cogumelo", "Mushroom Knight", 75, 2.3f, 8250f, 152f, 75f, 16.0f, 40.0f, 56.0f, "#6B5D4A", "#C9963A", "Golpe Micelial", "Mycelial Strike");
            Register("dm_059_besouro_espreitador", 59, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Besouro Espreitador", "Stalker Beetle", 74, 2.2f, 7050f, 151f, 66f, 16.0f, 42.0f, 52.0f, "#595E38", "#D4B83E", "Salto de Gadanha", "Scythe Leap");
            Register("dm_061_mariposa_turquesa", 61, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Floating3D, "Mariposa Turquesa", "Turquoise Moth", 74, 2.4f, 6350f, 151f, 54f, 18.0f, 44.0f, 52.0f, "#4F543E", "#3BE0C8", "Névoa Turquesa", "Teal Pollen Veil");
            Register("dm_062_rato_gigante", 62, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Rato Gigante", "Giant Rat", 70, 1.9f, 4800f, 119f, 42f, 16.0f, 40.0f, 48.0f, "#4A4440", "#4A9EC4", "Frenesi de Garras", "Gnaw Flurry");
            Register("dm_063_larva_sanguessuga", 63, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Serpent, DriveMonsterLocomotionMode.Grounded, "Larva Sanguessuga", "Leech Grub", 71, 1.8f, 5450f, 120f, 47f, 14.0f, 36.0f, 49.0f, "#5E504B", "#C46368", "Sucção Parasitária", "Parasite Drain");
            Register("dm_064_escaravelho_alado", 64, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Hovering, "Escaravelho Alado", "Winged Scarab", 75, 2.3f, 8100f, 152f, 77f, 17.0f, 42.0f, 55.0f, "#6E756B", "#3BC48F", "Mergulho Quitinoso", "Chitin Dive");
            Register("dm_065_ente_lotus", 65, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Ente de Lótus", "Lotus Treant", 76, 2.8f, 10000f, 158f, 85f, 15.0f, 38.0f, 59.0f, "#5C6F47", "#C4537B", "Pétalas Cortantes", "Lotus Bloom Burst");
            Register("dm_066_gecko_esmeralda", 66, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Gecko Esmeralda", "Emerald Gecko", 71, 2.0f, 5200f, 127f, 48f, 16.0f, 40.0f, 48.0f, "#4F7A3E", "#C48A45", "Língua de Resina", "Resin Lash");
            Register("dm_067_draco_vermelho", 67, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Draco Carmesim", "Red Jungle Drake", 76, 2.6f, 9250f, 172f, 77f, 17.0f, 44.0f, 60.0f, "#9E4F46", "#D9A86C", "Baforada de Seiva", "Ember Sap Breath");
            Register("dm_068_cacto_esporo", 68, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Blob, DriveMonsterLocomotionMode.Grounded, "Cacto de Esporos", "Spore Cactus", 72, 2.0f, 6750f, 120f, 64f, 13.0f, 32.0f, 50.0f, "#757A42", "#D957A0", "Rajada de Flores", "Thorn Blossom");
            Register("dm_083_lince_musgoso", 83, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Lince Musgoso", "Mossy Lynx", 74, 2.1f, 6800f, 157f, 57f, 18.0f, 44.0f, 53.0f, "#B8A89A", "#57B8A8", "Pulo Predatório", "Canopy Pounce");
            Register("dm_087_lesma_gigante", 87, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Serpent, DriveMonsterLocomotionMode.Grounded, "Lesma Gigante", "Giant Slug", 73, 2.2f, 7900f, 117f, 66f, 13.0f, 34.0f, 52.0f, "#8F6659", "#4A5954", "Trilha Ácida", "Acid Mucus");
            Register("dm_108_caracol_concha", 108, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Blob, DriveMonsterLocomotionMode.Grounded, "Caracol Guardião", "Shell Snail", 73, 2.1f, 8300f, 112f, 78f, 13.0f, 34.0f, 55.0f, "#6E5844", "#B88C54", "Fortaleza Espiral", "Spiral Guard");
            Register("dm_109_larva_parasita", 109, DriveBossPhaseId.SelvaVyr, DriveMonsterRigArchetype.Serpent, DriveMonsterLocomotionMode.Grounded, "Larva Parasita", "Parasitic Grub", 75, 2.1f, 7850f, 155f, 67f, 15.0f, 38.0f, 54.0f, "#6E3A4F", "#B58E3F", "Bote da Crise", "Brood Lunge");

            // Ferrum-IX (F3, industrial/meca, Lv 28-33) — 11 monstros
            Register("dm_050_caranguejo_neon", 50, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Caranguejo Neon", "Neon-Blue Crab", 29, 2.2f, 1900f, 40f, 22f, 14.0f, 36.0f, 50.0f, "#3D444E", "#22D3EE", "Pinça de Plasma", "Plasma Pincer");
            Register("dm_055_lobo_ciber", 55, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Lobo Cibernético", "Cyber Wolf", 28, 1.9f, 1400f, 40f, 14f, 17.0f, 42.0f, 48.0f, "#404347", "#36E2D6", "Mordida de Aço", "Steel Fang");
            Register("dm_060_cao_ciber", 60, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Cão Cibernético", "Cyber Hound", 28, 1.8f, 1350f, 38f, 14f, 17.0f, 42.0f, 48.0f, "#4E555E", "#38BDF8", "Investida Servo", "Servo Lunge");
            Register("dm_069_bisao_ciber", 69, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Bisão Cibernético", "Cyber Bison", 32, 2.6f, 2950f, 56f, 30f, 15.0f, 38.0f, 56.0f, "#2B313A", "#38E0F0", "Ariete Criogênico", "Cryo Horn Charge");
            Register("dm_070_tatu_obsidiana", 70, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Besouro-Blindado", "Obsidian Pill-Bug", 30, 1.9f, 2250f, 40f, 27f, 14.0f, 35.0f, 50.0f, "#282D36", "#6366F1", "Rolamento Blindado", "Armored Roll");
            Register("dm_071_bruto_engrenagem", 71, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Bruto da Engrenagem", "Gear-Collar Brute", 33, 2.7f, 3250f, 65f, 33f, 16.0f, 40.0f, 59.0f, "#59626E", "#22D3EE", "Soco Hidráulico", "Hydraulic Smash");
            Register("dm_072_lobo_plasma", 72, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Lobo de Plasma", "Plasma-Mane Wolf", 31, 2.0f, 2050f, 57f, 21f, 18.0f, 44.0f, 52.0f, "#262833", "#2CE6FF", "Uivo Elétrico", "Arc Howl");
            Register("dm_073_androide_reator", 73, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Androide do Reator", "Reactor Android", 31, 2.2f, 2150f, 55f, 23f, 17.0f, 42.0f, 53.0f, "#3D4754", "#47F0FF", "Pulso do Núcleo", "Core Beam Pulse");
            Register("dm_074_executor_exo", 74, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Executor Exo-Armadura", "Exo-Armor Enforcer", 33, 2.4f, 2950f, 66f, 32f, 17.0f, 42.0f, 58.0f, "#333A4A", "#38C6FF", "Impacto Tático", "Tactical Shock");
            Register("dm_075_polvo_vapor", 75, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.JellyHover, DriveMonsterLocomotionMode.Floating3D, "Octo-Bot a Vapor", "Steampunk Octo-Bot", 32, 2.4f, 2600f, 58f, 27f, 18.0f, 44.0f, 56.0f, "#5E4838", "#D98C3F", "Descarga de Válvula", "Steam Coil Arc");
            Register("dm_086_grilo_mecanico", 86, DriveBossPhaseId.FerrumIX, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Grilo Mecânico", "Mech Cricket", 30, 2.1f, 1800f, 49f, 20f, 16.0f, 42.0f, 50.0f, "#4A4F54", "#5CE1E6", "Salto de Mola", "Piston Leap");

            // Fenda dos Destroços (F7, sci-fi/vazio-tec, Lv 78-82) — 10 monstros
            Register("dm_038_alien_laminas", 38, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Alienígena das Lâminas", "Blade-Arm Alien", 79, 2.2f, 7300f, 168f, 61f, 17.0f, 44.0f, 52.0f, "#4A4644", "#E67E22", "Corte Incandescente", "Thermal Blade");
            Register("dm_079_androide_predador", 79, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Predador Cibernético", "Black Predator Android", 80, 2.3f, 8200f, 181f, 68f, 18.0f, 44.0f, 55.0f, "#1E222E", "#3CE2FF", "Caçada Furtiva", "Stealth Slash");
            Register("dm_080_alien_louva_deus", 80, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Mantis do Vazio", "Mantis Alien", 80, 2.3f, 7900f, 178f, 67f, 18.0f, 44.0f, 54.0f, "#4F5A6E", "#4BE3FF", "Foice de Fenda", "Rift Scythe");
            Register("dm_082_felino_ciber", 82, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Felino Cibernético", "Cyber Feline", 78, 2.1f, 6500f, 157f, 55f, 17.0f, 44.0f, 50.0f, "#2F3545", "#4CC9FF", "Garra Quântica", "Quantum Claw");
            Register("dm_084_golem_tron", 84, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Golem de Circuitos", "Tron Golem", 82, 2.8f, 11700f, 187f, 99f, 16.0f, 40.0f, 59.0f, "#1F2630", "#00E5FF", "Sobrecarga de Circuito", "Grid Overload");
            Register("dm_089_meca_garras", 89, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Meca de Lâminas", "Blade-Claw Mech", 82, 2.7f, 11000f, 200f, 93f, 17.0f, 42.0f, 58.0f, "#2A303D", "#A855F7", "Fenda Gêmea", "Twin Rift Cleave");
            Register("dm_098_aranha_domo", 98, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Aranha Domo-Bot", "Dome-Bot Spider", 79, 2.2f, 8550f, 153f, 80f, 15.0f, 38.0f, 54.0f, "#3A4252", "#38BDF8", "Feixe de Cúpula", "Dome Pulse");
            Register("dm_100_tartaruga_ciber", 100, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Tartaruga Cibernética", "Cyber Turtle", 79, 2.2f, 9750f, 139f, 89f, 14.0f, 36.0f, 56.0f, "#2F3842", "#9B5CF6", "Escudo Prismático", "Prism Shell");
            Register("dm_102_monolito_runico", 102, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Blob, DriveMonsterLocomotionMode.Hovering, "Monólito Rúnico", "Rune Monolith-Bot", 81, 2.5f, 10300f, 183f, 92f, 18.0f, 42.0f, 58.0f, "#3E424A", "#38E8FF", "Onda de Runas", "Rune Surge");
            Register("dm_106_cerbero_ciber", 106, DriveBossPhaseId.FendaDestrocos, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Cérbero Cibernético", "Cyber Cerberus", 82, 2.6f, 10650f, 203f, 86f, 19.0f, 46.0f, 60.0f, "#2A2E3B", "#22D3EE", "Mordida Dupla", "Dual Voltage Bite");

            // Miragem de Vidro (F5, deserto/mármore/areia, Lv 59-66) — 8 monstros
            Register("dm_076_golem_marmore", 76, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Golem de Mármore", "White Marble Golem", 65, 2.8f, 7550f, 124f, 74f, 15.0f, 38.0f, 58.0f, "#D8D1C4", "#8C7E69", "Coluna Sagrada", "Marble Slam");
            Register("dm_078_gritador_palido", 78, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Gritador Pálido", "Pale Screamer", 62, 2.2f, 4700f, 112f, 45f, 17.0f, 42.0f, 52.0f, "#B8BAC4", "#7C6FA6", "Uivo da Miragem", "Mirage Shriek");
            Register("dm_090_predador_areia", 90, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Predador das Dunas", "Sand-Blade Predator", 64, 2.3f, 5650f, 128f, 53f, 17.0f, 44.0f, 54.0f, "#C9AB84", "#B86E78", "Lâmina de Arenito", "Sandstone Slash");
            Register("dm_095_mumia_espreitadora", 95, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Múmia Espreitadora", "Mummy Stalker", 61, 2.2f, 4750f, 101f, 44f, 16.0f, 40.0f, 52.0f, "#B5AEBA", "#4DB8C4", "Faixas do Sepulcro", "Tomb Wrap");
            Register("dm_097_bruto_anubis", 97, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Bruto de Anúbis", "Jackal-Anubis Brute", 66, 2.6f, 7450f, 139f, 70f, 16.0f, 42.0f, 58.0f, "#C2A57A", "#9B5CF6", "Julgamento Solar", "Jackal Strike");
            Register("dm_103_gafanhoto_deserto", 103, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Gafanhoto do Deserto", "Desert Locust", 59, 1.9f, 3700f, 91f, 36f, 16.0f, 40.0f, 48.0f, "#C8BDAB", "#3AC2B8", "Salto de Areia", "Dune Hopper");
            Register("dm_104_cao_anubis_turquesa", 104, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Cão Anúbis Turquesa", "Turquoise Anubis-Hound", 63, 2.1f, 5150f, 120f, 49f, 18.0f, 44.0f, 53.0f, "#4CB5AB", "#D6C29F", "Investida de Opala", "Opal Fang");
            Register("dm_105_aranha_quartzo", 105, DriveBossPhaseId.MiragemDeVidro, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Aranha de Quartzo", "Bone-Quartz Spider", 64, 2.2f, 6000f, 121f, 62f, 15.0f, 38.0f, 55.0f, "#C9BAA2", "#4EB3A8", "Picada Vítrea", "Quartz Venom");

            // Eclipse Perpétuo (F8, obsidiana/violeta vazio, Lv 84-88) — 7 monstros
            Register("dm_081_demonio_violeta", 81, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Demônio Violeta", "Violet-Horn Demon", 85, 2.3f, 9250f, 191f, 75f, 17.0f, 44.0f, 54.0f, "#3D324D", "#A855F7", "Chifre do Eclipse", "Eclipse Gore");
            Register("dm_091_colosso_ametista", 91, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Juggernaut de Ametista", "Amethyst Juggernaut", 88, 2.9f, 14100f, 223f, 114f, 16.0f, 42.0f, 60.0f, "#45485A", "#A855F7", "Ruína de Ametista", "Amethyst Crush");
            Register("dm_092_touro_vazio", 92, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Touro do Vazio", "Void-Crystal Bull", 87, 2.6f, 12450f, 211f, 100f, 16.0f, 42.0f, 58.0f, "#242A33", "#7C3AED", "Investida Astral", "Void Stampede");
            Register("dm_094_aranha_obsidiana", 94, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.Crustacean, DriveMonsterLocomotionMode.Grounded, "Aranha de Obsidiana", "Obsidian Spider", 85, 2.2f, 9600f, 188f, 84f, 16.0f, 40.0f, 53.0f, "#23262E", "#4BA8FF", "Teia do Vazio", "Void Web Bind");
            Register("dm_096_pantera_vazio", 96, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.Quadruped, DriveMonsterLocomotionMode.Grounded, "Pantera do Vazio", "Void Panther", 86, 2.1f, 9350f, 210f, 76f, 18.0f, 46.0f, 54.0f, "#2A2438", "#C084FC", "Salto Sombrio", "Shadow Pounce");
            Register("dm_099_larva_vazio", 99, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.Blob, DriveMonsterLocomotionMode.Hovering, "Larva Arcana do Vazio", "White-Void Larva Mage", 86, 2.2f, 9200f, 206f, 74f, 18.0f, 44.0f, 55.0f, "#C9C8D4", "#9333EA", "Pulso de Vácuo", "Vacuum Nova");
            Register("dm_101_espreitador_eclipse", 101, DriveBossPhaseId.EclipsePerpetuo, DriveMonsterRigArchetype.BipedTail, DriveMonsterLocomotionMode.Grounded, "Espreitador do Eclipse", "Void-Cracked Stalker", 84, 2.2f, 8100f, 186f, 66f, 18.0f, 44.0f, 52.0f, "#38414F", "#38BDF8", "Fissura Sombria", "Crack Slash");

            // Coração de ANU (F10, vulcânico/brasa ápice, Lv 93-97) — 2 monstros
            Register("dm_077_dragao_brasa", 77, DriveBossPhaseId.CoracaoAnu, DriveMonsterRigArchetype.Winged, DriveMonsterLocomotionMode.Hovering, "Dragão de Brasa", "Ember Dragon", 97, 3.0f, 19400f, 300f, 136f, 19.0f, 48.0f, 60.0f, "#4A2B20", "#FF6B2B", "Sopro de Magma", "Magma Breath");
            Register("dm_107_assassino_cinzas", 107, DriveBossPhaseId.CoracaoAnu, DriveMonsterRigArchetype.Biped, DriveMonsterLocomotionMode.Grounded, "Assassino das Cinzas", "Volcanic Ash Assassin", 94, 2.3f, 13350f, 279f, 100f, 19.0f, 46.0f, 56.0f, "#362B29", "#E85A2A", "Corte de Cinza", "Cinder Execute");
        }

        private static void Register(
            string monsterId,
            int zipNumber,
            DriveBossPhaseId phase,
            DriveMonsterRigArchetype rigArchetype,
            DriveMonsterLocomotionMode locomotionMode,
            string nameBr,
            string nameEn,
            int level,
            float scaleMeters,
            float maxHp,
            float attack,
            float defense,
            float aggroRangeMeters,
            float leashRangeMeters,
            float respawnSeconds,
            string primaryHex,
            string secondaryHex,
            string signatureSkillNameBr,
            string signatureSkillNameEn)
        {
            var def = new DriveMonsterDef
            {
                MonsterId = monsterId,
                ZipNumber = zipNumber,
                PhaseId = phase,
                PhasePlanetId = DriveBossPackCatalog.GetPhasePlanetIdString(phase),
                PhaseLabel = DriveBossPackCatalog.GetPhaseLabel(phase),
                RigArchetype = rigArchetype,
                LocomotionMode = locomotionMode,
                NameBr = nameBr,
                NameEn = nameEn,
                Level = level,
                ScaleMeters = scaleMeters,
                MaxHp = Math.Max(1f, (float)Math.Round(maxHp * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier)),
                Attack = attack,
                Defense = defense,
                AggroRangeMeters = aggroRangeMeters,
                LeashRangeMeters = leashRangeMeters,
                RespawnSeconds = respawnSeconds,
                PrimaryHex = primaryHex,
                SecondaryHex = secondaryHex,
                ModelResourcePath = GetModelResourcePath(monsterId),
                TexturePrefix = GetTexturePrefix(monsterId),
                SignatureSkillNameBr = signatureSkillNameBr,
                SignatureSkillNameEn = signatureSkillNameEn,
                // Sem miniaturas quadradas de skill (decisão do usuário).
                IconResourcePath = string.Empty
            };

            _allMonsters.Add(def);
            _byId[monsterId] = def;
            _byZip[zipNumber] = def;

            if (!_byPhase.TryGetValue(phase, out List<DriveMonsterDef> phaseList))
            {
                phaseList = new List<DriveMonsterDef>(16);
                _byPhase[phase] = phaseList;
            }
            phaseList.Add(def);
        }
    }
}
