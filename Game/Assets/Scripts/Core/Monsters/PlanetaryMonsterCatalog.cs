using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Monsters
{
    public enum PlanetaryMonsterMapId
    {
        FerrumIX = 0,
        NoZero = 1,
        MiragemDeVidro = 2,
        SelvaVyr = 3,
        FendaDestrocos = 4,
        EclipsePerpetuo = 5,
        MarDeNevoa = 6,
        KharDun = 7
    }

    public enum PlanetaryMonsterThreatTier
    {
        Normal = 0,
        Elite = 1,
        Apex = 2
    }

    public enum PlanetaryMonsterLocomotionMode
    {
        Grounded = 0,
        Hovering = 1,
        Floating3D = 2
    }

    public enum PlanetaryMonsterAnimState
    {
        Spawn = 0,
        Idle = 1,
        Walk = 2,
        Attack = 3,
        Defend = 4,
        CastMagic = 5,
        Skill = 6,
        Death = 7
    }

    public enum PlanetaryMonsterSkillDelivery
    {
        GroundNova = 0,
        ProjectileVolley = 1,
        ConeBreath = 2,
        LungeRush = 3,
        HazardZone = 4,
        WardBastion = 5,
        MultiBeam = 6,
        VortexPull = 7
    }

    public enum PlanetaryMonsterSkillUxArchetype
    {
        MagmaCaldera = 0,
        CoralScythe = 1,
        OssuarySpear = 2,
        MothDustVeil = 3,
        AmberSpore = 4,
        ChimeraCoil = 5,
        OrchidHydra = 6,
        LotusCyclops = 7,
        AmethystShell = 8,
        HiveHexSwarm = 9,
        CathedralMist = 10,
        QuartzGaze = 11,
        SaltObsidian = 12,
        PearlMedusa = 13,
        TriMaskHex = 14,
        SixEyeSeraph = 15,
        MawCrownDevourer = 16,
        TwinSkullOssuary = 17,
        CrimsonScorpionArchon = 18,
        VolcanicBasaltHound = 19,
        SlagSpineDome = 20,
        CyclopsRibForge = 21,
        ExoReactorTitan = 22,
        MosaicHexShell = 23,
        TumorBruteSpore = 24,
        BoneRidgeHowl = 25,
        CrackedBoneSpider = 26,
        PetalMawLunge = 27,
        IronTardigradeRoll = 28,
        BipartiteRiftMaul = 29,
        CyanSpineSkitter = 30,
        GeodeChaliceBurst = 31,
        MobiusGazeLoop = 32,
        ArchStriderGlare = 33,
        AcousticDishPulse = 34,
        AbyssalBeaconFlare = 35,
        PrismBackQuake = 36,
        PlasmaCrownNova = 37,
        MultiOcularPsiWave = 38,
        TriHeadForgeHydra = 39,
        SilicaMirrorTripod = 40,
        OracleChaliceScale = 41,
        OcularLithPawn = 42,
        WhisperGlassBellows = 43,
        SporeTowerBladder = 44,
        WalkingHiveBasket = 45,
        InvertedRootBell = 46,
        PurifierArchGland = 47,
        RootLeechDredger = 48,
        BicephalicCorollaAltar = 49,
        VacuumBoneKeel = 50,
        AbyssalCoilSuction = 51,
        WalkingCathedralRib = 52,
        VacuumBarometerPod = 53,
        TricephalicRiftMaw = 54,
        ObsidianAnchorNode = 55,
        SixLobeStarPillar = 56,
        LivingAuroraCenser = 57,
        IncandescentBrainPillar = 58,
        SolarCarnivoreSeed = 59,
        FrostFossilStalagmite = 60,
        IonicSaltLungBuoy = 61,
        BoneStormSail = 62,
        LivingTurbineSiphon = 63,
        ElectroTideKeel = 64
    }

    [Serializable]
    public sealed class PlanetaryMonsterSkillDef
    {
        public string SkillId;
        public int SlotIndex;
        public string NamePt;
        public string NameEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public string CounterplayHintPt;
        public string CounterplayHintEn;
        public string IconResourcePath;
        public PlanetaryMonsterSkillUxArchetype UxArchetype;
        public PlanetaryMonsterSkillDelivery DeliveryKind;
        public PlanetaryMonsterAnimState AnimState;
        public StatusEffectType StatusEffect;
        public float StatusDurationSec;
        public float CastTimeSec;
        public float CooldownSec;
        public float RangeMeters;
        public float DamageMultiplier;
        public float GrantsWardPct;
        public bool IsUltimate;
        public string PrimaryHex;
        public string SecondaryHex;
    }

    [Serializable]
    public sealed class PlanetaryMonsterSpeciesDef
    {
        public string SpeciesId;
        public PlanetaryMonsterMapId MapId;
        public string PlanetId;
        public string NamePt;
        public string NameEn;
        public string TitlePt;
        public string TitleEn;
        public string HabitatNotePt;
        public string HabitatNoteEn;
        public PlanetaryMonsterThreatTier ThreatTier;
        public PlanetaryMonsterLocomotionMode LocomotionMode;
        public float HoverHeightMeters;
        public int MinLevel;
        public int MaxLevel;
        public float ScaleMeters;
        public float HitRadiusMeters;
        public float SeparationRadiusMeters;
        public float AggroRangeMeters;
        public float PreferredCombatRangeMeters;
        public float MaxHp;
        public float MaxWard;
        public float Attack;
        public float SkillPower;
        public float Defense;
        public float MoveSpeed;
        public float TurnRateRad;
        public int BaseXpReward;
        public int BaseJpReward;
        public int BaseSovereignsReward;
        public string PrimaryHex;
        public string SecondaryHex;
        public string SigilResourcePath;
        public string ModelResourcePath;
        public string TexturePrefix;
        public string PortraitResourcePath;
        public int SpawnCountPerMap;
        public bool SupportsOrbitalVariant;
        public List<PlanetaryMonsterSkillDef> Skills = new List<PlanetaryMonsterSkillDef>(3);

        public PlanetaryMonsterSkillDef GetSkill(int index)
        {
            if (Skills == null || index < 0 || index >= Skills.Count) return null;
            return Skills[index];
        }
    }

    /// <summary>
    /// Catálogo oficial dos 60 Monstros Planetários AAA articulados (Mapas 3–9: Ferrum-IX, Nó-Zero,
    /// Miragem de Vidro, Selva de Vyr, Fenda dos Destroços, Eclipse Perpétuo e Mar de Névoa)
    /// e suas 207 habilidades únicas (51 Normal/Elite com 3 skills + 9 Apex com 6 skills: 5 táticas e 1 Ultimate posicional).
    /// Core puro (zero UnityEngine, zero emojis Unicode).
    /// </summary>
    public static class PlanetaryMonsterCatalog
    {
        public const string ModelsRoot = "Models/PlanetaryMonsters";
        public const string TexturesRoot = "Textures/PlanetaryMonsters";
        public const string FramesRoot = "Textures/UI/PlanetaryMonsters/Frames";
        public const string VfxRoot = "Textures/UI/PlanetaryMonsters/Vfx";
        public const string PortraitsRoot = "Textures/UI/PlanetaryMonsters/Portraits";
        public const string SkillsRoot = "Textures/UI/PlanetaryMonsters/Skills";

        public const string FrameTargetSkillsTray = FramesRoot + "/frame_pm_target_skills_tray";
        public const string FrameThreatCastBar = FramesRoot + "/frame_pm_threat_castbar";
        public const string FramePortraitBezel = FramesRoot + "/frame_pm_portrait_bezel";

        public const string SigilVolcanic = VfxRoot + "/vfx_pm_sigil_volcanic";
        public const string SigilAmber = VfxRoot + "/vfx_pm_sigil_amber";
        public const string SigilOssuary = VfxRoot + "/vfx_pm_sigil_ossuary";
        public const string SigilCrystal = VfxRoot + "/vfx_pm_sigil_crystal";
        public const string SigilMist = VfxRoot + "/vfx_pm_sigil_mist";
        public const string SigilBiomech = VfxRoot + "/vfx_pm_sigil_biomech";
        public const string SigilPsychic = VfxRoot + "/vfx_pm_sigil_psychic";
        public const string SigilMirage = VfxRoot + "/vfx_pm_sigil_mirage";
        public const string SigilJungle = VfxRoot + "/vfx_pm_sigil_jungle";
        public const string SigilRift = VfxRoot + "/vfx_pm_sigil_rift";
        public const string SigilEclipse = VfxRoot + "/vfx_pm_sigil_eclipse";
        public const string SigilStorm = VfxRoot + "/vfx_pm_sigil_storm";

        public const int NormalSpawnCount = 2;
        public const int EliteSpawnCount = 2;
        public const int ApexSpawnCount = 1;

        private static readonly List<PlanetaryMonsterSpeciesDef> _species = new List<PlanetaryMonsterSpeciesDef>(60);
        private static readonly List<PlanetaryMonsterSkillDef> _skills = new List<PlanetaryMonsterSkillDef>(207);
        private static readonly Dictionary<PlanetaryMonsterMapId, List<PlanetaryMonsterSpeciesDef>> _speciesByMap =
            new Dictionary<PlanetaryMonsterMapId, List<PlanetaryMonsterSpeciesDef>>(7);
        private static readonly PlanetaryMonsterSpeciesDef[] _emptySpecies = Array.Empty<PlanetaryMonsterSpeciesDef>();
        private static readonly Dictionary<string, PlanetaryMonsterSpeciesDef> _speciesById =
            new Dictionary<string, PlanetaryMonsterSpeciesDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, PlanetaryMonsterSkillDef> _skillsById =
            new Dictionary<string, PlanetaryMonsterSkillDef>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyList<PlanetaryMonsterSpeciesDef> AllSpecies
        {
            get
            {
                EnsureInitialized();
                return _species;
            }
        }

        public static IReadOnlyList<PlanetaryMonsterSkillDef> AllSkills
        {
            get
            {
                EnsureInitialized();
                return _skills;
            }
        }

        public static IReadOnlyList<PlanetaryMonsterSpeciesDef> GetSpeciesForMap(PlanetaryMonsterMapId mapId)
        {
            EnsureInitialized();
            return _speciesByMap.TryGetValue(mapId, out var list) ? list : (IReadOnlyList<PlanetaryMonsterSpeciesDef>)_emptySpecies;
        }

        public static PlanetaryMonsterSpeciesDef GetSpecies(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _speciesById.TryGetValue(id.Trim(), out var def) ? def : null;
        }

        public static PlanetaryMonsterSkillDef GetSkill(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _skillsById.TryGetValue(id.Trim(), out var def) ? def : null;
        }

        public static int GetSpawnCountForTier(PlanetaryMonsterThreatTier tier)
        {
            switch (tier)
            {
                case PlanetaryMonsterThreatTier.Normal: return NormalSpawnCount;
                case PlanetaryMonsterThreatTier.Elite: return EliteSpawnCount;
                case PlanetaryMonsterThreatTier.Apex: return ApexSpawnCount;
                default: return NormalSpawnCount;
            }
        }

        public static int GetTotalSpawnCountForMap(PlanetaryMonsterMapId mapId)
        {
            var list = GetSpeciesForMap(mapId);
            int total = 0;
            for (int i = 0; i < list.Count; i++)
                total += list[i].SpawnCountPerMap;
            return total;
        }

        public static string GetSkillIconResourcePath(string speciesId, int slotIndex)
        {
            if (slotIndex < 0 || slotIndex > 2) return string.Empty;
            return $"{SkillsRoot}/icon_{speciesId}_s{slotIndex + 1}";
        }

        public static string FormatThreatLabel(PlanetaryMonsterThreatTier tier, bool isPortuguese)
        {
            switch (tier)
            {
                case PlanetaryMonsterThreatTier.Normal:
                    return isPortuguese ? "AMEAÇA COMUM" : "COMMON THREAT";
                case PlanetaryMonsterThreatTier.Elite:
                    return isPortuguese ? "PREDADOR ELITE" : "ELITE PREDATOR";
                case PlanetaryMonsterThreatTier.Apex:
                    return isPortuguese ? "GUARDIÃO APEX" : "APEX GUARDIAN";
                default:
                    return isPortuguese ? "HOSTIL" : "HOSTILE";
            }
        }

        public static string FormatStatusLabel(StatusEffectType effect, bool isPortuguese)
        {
            switch (effect)
            {
                case StatusEffectType.Burn: return isPortuguese ? "QUEIMADURA" : "BURN";
                case StatusEffectType.Poison: return isPortuguese ? "VENENO" : "POISON";
                case StatusEffectType.Slow: return isPortuguese ? "LENTIDÃO" : "SLOW";
                case StatusEffectType.Stun: return isPortuguese ? "ATORDOAMENTO" : "STUN";
                case StatusEffectType.Protect: return isPortuguese ? "PROTEÇÃO" : "PROTECT";
                case StatusEffectType.Shell: return isPortuguese ? "ÉGIDE ARCA." : "SHELL";
                case StatusEffectType.Regen: return isPortuguese ? "REGENERAÇÃO" : "REGEN";
                case StatusEffectType.Reflect: return isPortuguese ? "REFLEXO" : "REFLECT";
                case StatusEffectType.Blind: return isPortuguese ? "CEGUEIRA" : "BLIND";
                case StatusEffectType.Silence: return isPortuguese ? "SILÊNCIO" : "SILENCE";
                case StatusEffectType.Sleep: return isPortuguese ? "SONO" : "SLEEP";
                case StatusEffectType.Immobilize: return isPortuguese ? "ÂNCORA" : "IMMOBILIZE";
                case StatusEffectType.Disable: return isPortuguese ? "TRAVAMENTO" : "DISABLE";
                case StatusEffectType.Stop: return isPortuguese ? "ESTASE" : "STOP";
                case StatusEffectType.Petrify: return isPortuguese ? "PETRIFICAR" : "PETRIFY";
                case StatusEffectType.Confuse: return isPortuguese ? "CONFUSÃO" : "CONFUSE";
                case StatusEffectType.Berserk: return isPortuguese ? "FÚRIA" : "BERSERK";
                case StatusEffectType.Doom: return isPortuguese ? "SENTENÇA" : "DOOM";
                case StatusEffectType.Pressagio: return isPortuguese ? "PRESSÁGIO" : "OMEN";
                default: return isPortuguese ? "NENHUM" : "NONE";
            }
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _species.Clear();
            _skills.Clear();
            _speciesByMap.Clear();
            _speciesByMap[PlanetaryMonsterMapId.FerrumIX] = new List<PlanetaryMonsterSpeciesDef>(18);
            _speciesByMap[PlanetaryMonsterMapId.NoZero] = new List<PlanetaryMonsterSpeciesDef>(17);
            _speciesByMap[PlanetaryMonsterMapId.MiragemDeVidro] = new List<PlanetaryMonsterSpeciesDef>(4);
            _speciesByMap[PlanetaryMonsterMapId.SelvaVyr] = new List<PlanetaryMonsterSpeciesDef>(6);
            _speciesByMap[PlanetaryMonsterMapId.FendaDestrocos] = new List<PlanetaryMonsterSpeciesDef>(7);
            _speciesByMap[PlanetaryMonsterMapId.EclipsePerpetuo] = new List<PlanetaryMonsterSpeciesDef>(4);
            _speciesByMap[PlanetaryMonsterMapId.MarDeNevoa] = new List<PlanetaryMonsterSpeciesDef>(4);
            _speciesById.Clear();
            _skillsById.Clear();

            RegisterFerrumIXSpecies();
            RegisterNoZeroSpecies();
            RegisterMiragemDeVidroSpecies();
            RegisterSelvaVyrSpecies();
            RegisterFendaDestrocosSpecies();
            RegisterEclipsePerpetuoSpecies();
            RegisterMarDeNevoaSpecies();
        }

        private static void RegisterFerrumIXSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.FerrumIX;
            const string planet = "planet_ferrum";

            // 1. pm_sapo_caldeira (Normal, 24-27, Grounded, 2.4m, Volcanic, MagmaCaldera)
            RegisterSpecies(
                id: "pm_sapo_caldeira", mapId: map, planetId: planet,
                namePt: "Sapo-Caldeira de Basalto", nameEn: "Basalt Caldera Toad",
                titlePt: "FOMENTO DE MAGMA", titleEn: "MAGMA CINDERBACK",
                habPt: "Ronda bacias térmicas do Deserto de Cinzas e bordas dos aquedutos de Ferrum-IX.",
                habEn: "Prowls thermal basins across the Ash Desert and aqueduct rims of Ferrum-IX.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 24, maxLv: 27, scale: 2.4f, hitR: 1.35f, sepR: 3.8f,
                aggroR: 17f, prefR: 4.2f,
                hp: 1180f, ward: 260f, atk: 54f, sp: 62f, def: 28f, speed: 4.4f, turnRate: 4.2f,
                xp: 290, jp: 115, sov: 195,
                priHex: "#FF6424", secHex: "#FFC44D", sigil: SigilVolcanic, orbital: false,
                BuildSkill("pm_sapo_caldeira", 0, "Cuspe de Escória", "Slag Spit",
                    "Dispara glóbulos de basalto derretido que queimam o alvo ao contato.",
                    "Spits molten basalt globules that sear targets on impact.",
                    "Desloque lateralmente ao notar a garganta incandescente.",
                    "Strafe sideways once the throat sack flares bright orange.",
                    PlanetaryMonsterSkillUxArchetype.MagmaCaldera, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 4.0f,
                    1.05f, 7.5f, 13.5f, 1.25f, 0f, false, "#FF6424", "#FFC44D"),
                BuildSkill("pm_sapo_caldeira", 1, "Couraça de Cinza Densa", "Dense Ash Carapace",
                    "Endurece as placas vulcânicas dorsais criando uma barreira protetora.",
                    "Hardens volcanic dorsal plates to raise a protective magma ward.",
                    "Use golpes pesados ou quebra de defesa para dissipar o escudo.",
                    "Use heavy strikes or defense breaks to crack the ward.",
                    PlanetaryMonsterSkillUxArchetype.MagmaCaldera, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Protect, 5.0f,
                    0.90f, 12.0f, 14.0f, 0.0f, 0.30f, false, "#FF6424", "#FFC44D"),
                BuildSkill("pm_sapo_caldeira", 2, "Erupção da Caldeira", "Caldera Eruption",
                    "Salta e esmaga o solo detonando uma onda radial de lava e vapor.",
                    "Leaps and slams the ground, erupting a radial lava-and-steam shockwave.",
                    "Afaste-se do anel de fissuras antes do impacto final.",
                    "Exit the glowing fissure ring before the slam lands.",
                    PlanetaryMonsterSkillUxArchetype.MagmaCaldera, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 5.5f,
                    1.65f, 15.0f, 8.5f, 2.15f, 0f, true, "#FF6424", "#FFC44D")
            );

            // 2. pm_louva_deus_coral (Normal, 25-28, Grounded, 2.7m, Amber, CoralScythe)
            RegisterSpecies(
                id: "pm_louva_deus_coral", mapId: map, planetId: planet,
                namePt: "Louva-Deus de Coral", nameEn: "Amber Coral Mantis",
                titlePt: "FOICE CALCIFICADA", titleEn: "CALCIFIED SCYTHE",
                habPt: "Emboscador rápido entre tubulações quentes da Malha de Pressão e dunas oxidadas.",
                habEn: "Fast ambusher stalking warm pipes across the Pressure Grid and rust dunes.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 25, maxLv: 28, scale: 2.7f, hitR: 1.40f, sepR: 3.8f,
                aggroR: 19f, prefR: 3.8f,
                hp: 1120f, ward: 220f, atk: 68f, sp: 58f, def: 22f, speed: 5.8f, turnRate: 5.4f,
                xp: 315, jp: 125, sov: 215,
                priHex: "#FF8C52", secHex: "#FFD99B", sigil: SigilAmber, orbital: false,
                BuildSkill("pm_louva_deus_coral", 0, "Corte de Coral Serrilhado", "Serrated Coral Slash",
                    "Avança em linha reta rasgando armaduras com ambas as foices.",
                    "Lunges forward cleaving armor with twin serrated coral scythes.",
                    "Role em diagonal para sair do corredor de investida.",
                    "Dash diagonally out of the narrow forward lunge lane.",
                    PlanetaryMonsterSkillUxArchetype.CoralScythe, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 4.5f,
                    0.95f, 7.0f, 10.5f, 1.40f, 0f, false, "#FF8C52", "#FFD99B"),
                BuildSkill("pm_louva_deus_coral", 1, "Leque de Lascas Âmbar", "Amber Shard Fan",
                    "Arremessa espinhos calcificados que perfuram escudos e desaceleram.",
                    "Flings calcified amber needles that pierce shields and slow movement.",
                    "Fique atrás de obstáculos ou circule durante a preparação.",
                    "Circle around the mantis or break line-of-sight at wind-up.",
                    PlanetaryMonsterSkillUxArchetype.CoralScythe, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.0f,
                    1.05f, 9.0f, 14.5f, 1.25f, 0f, false, "#FF8C52", "#FFD99B"),
                BuildSkill("pm_louva_deus_coral", 2, "Guilhotina do Recife Rubro", "Crimson Reef Guillotine",
                    "Combinação veloz de três cortes em crescente que aplicam Presságio profundo.",
                    "Blazing triple crescent slash inflicting deep Omen armor vulnerability.",
                    "Recue para além de 7m ao ver os braços cruzarem sobre o tórax.",
                    "Step past 7m when the scythes cross high above its thorax.",
                    PlanetaryMonsterSkillUxArchetype.CoralScythe, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.0f,
                    1.55f, 14.5f, 7.8f, 2.25f, 0f, true, "#FF8C52", "#FFD99B")
            );

            // 3. pm_garca_ossario (Normal, 25-28, Grounded, 2.9m, Ossuary, OssuarySpear)
            RegisterSpecies(
                id: "pm_garca_ossario", mapId: map, planetId: planet,
                namePt: "Garça do Ossário", nameEn: "Ossuary Iron Heron",
                titlePt: "LANÇA DE FÓSSIL", titleEn: "FOSSIL SPEAR",
                habPt: "Percorre as plataformas de cinzas e fossas de escavação com passadas longas e precisas.",
                habEn: "Strides across ash flats and excavation pits seeking exposed targets.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 25, maxLv: 28, scale: 2.9f, hitR: 1.40f, sepR: 3.8f,
                aggroR: 20f, prefR: 4.8f,
                hp: 1080f, ward: 240f, atk: 64f, sp: 68f, def: 20f, speed: 5.4f, turnRate: 4.8f,
                xp: 320, jp: 128, sov: 220,
                priHex: "#E8DCC5", secHex: "#D95D48", sigil: SigilOssuary, orbital: false,
                BuildSkill("pm_garca_ossario", 0, "Estocada Fúnebre", "Funeral Spear Thrust",
                    "Dispara o bico-lança em perfuração reta capaz de travar a postura.",
                    "Drives its spear-beak straight ahead, jarring target balance.",
                    "Desvie lateralmente no momento em que o pescoço recuar.",
                    "Sidestep sharply right as the heron coils its neck back.",
                    PlanetaryMonsterSkillUxArchetype.OssuarySpear, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Disable, 3.0f,
                    0.95f, 8.0f, 11.5f, 1.38f, 0f, false, "#E8DCC5", "#D95D48"),
                BuildSkill("pm_garca_ossario", 1, "Canto do Ossário", "Ossuary Dirge",
                    "Emana um lamento ressonante que silencia canalizações arcanas próximas.",
                    "Emits a hollow dirge that silences nearby arcane casters.",
                    "Afaste-se da área de eco ou interrompa o grito.",
                    "Move beyond the echo ring or interrupt the chant.",
                    PlanetaryMonsterSkillUxArchetype.OssuarySpear, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.0f,
                    1.20f, 11.0f, 10.0f, 1.15f, 0f, false, "#E8DCC5", "#D95D48"),
                BuildSkill("pm_garca_ossario", 2, "Chuva de Falanges", "Phalanx Spearfall",
                    "Conjura lanças de osso mineralizado que perfuram o solo em leque.",
                    "Calls down mineralized bone spears across a broad forward zone.",
                    "Corra para fora dos círculos carmesim marcados no piso.",
                    "Sprint clear of the crimson ground markers before impact.",
                    PlanetaryMonsterSkillUxArchetype.OssuarySpear, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 5.5f,
                    1.60f, 15.5f, 14.0f, 2.15f, 0f, true, "#E8DCC5", "#D95D48")
            );

            // 4. pm_esfinge_mariposa (Normal, 26-29, Hovering 0.45m, 2.6m, Ossuary, MothDustVeil, orbital hook)
            RegisterSpecies(
                id: "pm_esfinge_mariposa", mapId: map, planetId: planet,
                namePt: "Esfinge-Mariposa de Osso", nameEn: "Bone Moth Sphinx",
                titlePt: "TECELÃ DA POEIRA", titleEn: "DUST VEIL WEAVER",
                habPt: "Revoa baixo sobre fendas sulfúricas espalhando escamas ofuscantes.",
                habEn: "Flits low over sulfur rifts dusting challengers in blinding scales.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.45f,
                minLv: 26, maxLv: 29, scale: 2.6f, hitR: 1.45f, sepR: 3.8f,
                aggroR: 21f, prefR: 11.2f,
                hp: 1050f, ward: 340f, atk: 48f, sp: 78f, def: 20f, speed: 5.0f, turnRate: 4.6f,
                xp: 340, jp: 138, sov: 235,
                priHex: "#D6C5F0", secHex: "#E8A64E", sigil: SigilOssuary, orbital: true,
                BuildSkill("pm_esfinge_mariposa", 0, "Véu de Pó Fosco", "Blinding Scale Veil",
                    "Libera uma nuvem de escamas luminescentes que cega ataques físicos.",
                    "Fans a shimmering cone of bone scales that blinds physical strikes.",
                    "Circule pelas costas para evitar o cone frontal de pó.",
                    "Flank behind the wings to clear the frontal dust cone.",
                    PlanetaryMonsterSkillUxArchetype.MothDustVeil, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 5.0f,
                    1.05f, 8.5f, 12.0f, 1.20f, 0f, false, "#D6C5F0", "#E8A64E"),
                BuildSkill("pm_esfinge_mariposa", 1, "Bater de Asas Entorpecente", "Drowsy Wingbeat",
                    "Envia ondas rítmicas de esporos que induzem sonolência temporária.",
                    "Sends rhythmic pollen waves inducing temporary drowsiness.",
                    "Mantenha distância média ou use purificação de status.",
                    "Step back from the pulse wave or cleanse the status.",
                    PlanetaryMonsterSkillUxArchetype.MothDustVeil, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Sleep, 3.0f,
                    1.20f, 11.5f, 15.0f, 1.10f, 0f, false, "#D6C5F0", "#E8A64E"),
                BuildSkill("pm_esfinge_mariposa", 2, "Mortalha do Eclipse de Osso", "Bone Eclipse Shroud",
                    "Ergue um vórtice de poeira áurea que atrai o alvo e explode em energia.",
                    "Summons a golden dust vortex pulling targets inward before bursting.",
                    "Use esquiva para fora da borda externa antes do colapso.",
                    "Dash outward past the vortex rim before the detonation.",
                    PlanetaryMonsterSkillUxArchetype.MothDustVeil, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Blind, 5.5f,
                    1.65f, 16.0f, 13.5f, 2.20f, 0f, true, "#D6C5F0", "#E8A64E")
            );

            // 5. pm_coruja_cogumelo (Elite, 27-30, Grounded, 3.3m, Amber, AmberSpore)
            RegisterSpecies(
                id: "pm_coruja_cogumelo", mapId: map, planetId: planet,
                namePt: "Coruja-Cogumelo de Âmbar", nameEn: "Amber Fungus Owl",
                titlePt: "ORÁCULO DOS ESPOROS", titleEn: "SPORE ORACLE",
                habPt: "Vigia os viadutos de ferro líquido liberando colônias fúngicas ácidas.",
                habEn: "Watches over molten viaducts, seeding glowing colonies of acid spores.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 27, maxLv: 30, scale: 3.3f, hitR: 1.85f, sepR: 4.8f,
                aggroR: 23f, prefR: 11.8f,
                hp: 2550f, ward: 760f, atk: 76f, sp: 108f, def: 36f, speed: 4.7f, turnRate: 3.8f,
                xp: 720, jp: 280, sov: 540,
                priHex: "#F0A830", secHex: "#7CE05C", sigil: SigilAmber, orbital: false,
                BuildSkill("pm_coruja_cogumelo", 0, "Jardim de Esporos Ácidos", "Acid Spore Garden",
                    "Planta uma área corrosiva no chão que envenena continuamente quem ficar.",
                    "Seeds a glowing fungal patch that continuously poisons intruders.",
                    "Reposicione a luta para longe da poça verde-âmbar.",
                    "Kite the owl cleanly away from the amber-green patch.",
                    PlanetaryMonsterSkillUxArchetype.AmberSpore, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Poison, 6.0f,
                    1.20f, 9.5f, 15.5f, 1.45f, 0f, false, "#F0A830", "#7CE05C"),
                BuildSkill("pm_coruja_cogumelo", 1, "Manto de Micélio Solar", "Solar Mycelium Mantle",
                    "Recobre a plumagem fúngica com seiva âmbar regenerativa e escudo.",
                    "Coats its fungal mantle in golden amber sap, restoring a thick ward.",
                    "Interrompa ou concentre dano rápido para romper a proteção.",
                    "Burst down the ward or stagger the owl during channeling.",
                    PlanetaryMonsterSkillUxArchetype.AmberSpore, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 6.0f,
                    1.05f, 14.0f, 16.0f, 0.0f, 0.35f, false, "#F0A830", "#7CE05C"),
                BuildSkill("pm_coruja_cogumelo", 2, "Piroclasto de Esporos Dourados", "Golden Spore Burst",
                    "Detona simultaneamente cinco orbes de esporo que induzem confusão e dano.",
                    "Detonates five radiant spore orbs across the field causing confusion.",
                    "Observe as marcas douradas e mantenha-se nas lacunas.",
                    "Read the golden ring markers and weave through the gaps.",
                    PlanetaryMonsterSkillUxArchetype.AmberSpore, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Confuse, 4.5f,
                    1.80f, 17.0f, 12.5f, 2.55f, 0f, true, "#F0A830", "#7CE05C")
            );

            // 6. pm_quimera_centopeia (Elite, 28-31, Grounded, 3.4m, Amber, ChimeraCoil)
            RegisterSpecies(
                id: "pm_quimera_centopeia", mapId: map, planetId: planet,
                namePt: "Quimera-Centopeia da Forja", nameEn: "Forge Centipede Chimera",
                titlePt: "ESPIRAL DE QUITINA", titleEn: "CHITIN COIL",
                habPt: "Rasteja pelas fossas de escavação e anéis industriais mais fundos de Ferrum-IX.",
                habEn: "Coils through deep excavation trenches and heavy forge corridors.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 28, maxLv: 31, scale: 3.4f, hitR: 1.95f, sepR: 4.8f,
                aggroR: 22f, prefR: 4.4f,
                hp: 2780f, ward: 640f, atk: 92f, sp: 96f, def: 42f, speed: 5.2f, turnRate: 4.0f,
                xp: 780, jp: 305, sov: 585,
                priHex: "#FF9F1C", secHex: "#C93B2B", sigil: SigilAmber, orbital: false,
                BuildSkill("pm_quimera_centopeia", 0, "Chicote de Anéis Braseados", "Seared Coil Lash",
                    "Varre um arco amplo com a cauda segmentada aplicando queimadura e lentidão.",
                    "Sweeps its segmented molten tail across a wide arc, burning and slowing.",
                    "Afaste-se do flanco da cauda ao vê-la enrolar para trás.",
                    "Step back from the tail arc when the segments coil tight.",
                    PlanetaryMonsterSkillUxArchetype.ChimeraCoil, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 5.0f,
                    1.15f, 8.5f, 8.5f, 1.55f, 0f, false, "#FF9F1C", "#C93B2B"),
                BuildSkill("pm_quimera_centopeia", 1, "Ancoragem Magnética", "Magnetic Coil Pin",
                    "Dispara ganchos quitinosos que imobilizam o alvo sobre a placa quente.",
                    "Fires chitin hooks that anchor targets onto heated slag plates.",
                    "Use mobilidade lateral ou habilidade de fuga no alerta.",
                    "Dash laterally or pop an escape skill on the alert flash.",
                    PlanetaryMonsterSkillUxArchetype.ChimeraCoil, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Immobilize, 3.0f,
                    1.10f, 11.0f, 12.0f, 1.35f, 0f, false, "#FF9F1C", "#C93B2B"),
                BuildSkill("pm_quimera_centopeia", 2, "Maelstrom da Espiral Quimérica", "Chimera Coil Maelstrom",
                    "Enrola em alta velocidade gerando um funil de sucção seguido de estilhaços.",
                    "Spins into a churning vortex pulling foes inward before erupting shards.",
                    "Quebre a linha de sucção recuando além de 9m rapidamente.",
                    "Sprint beyond 9m to escape the inward pull before eruption.",
                    PlanetaryMonsterSkillUxArchetype.ChimeraCoil, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Poison, 5.5f,
                    1.85f, 17.5f, 11.0f, 2.65f, 0f, true, "#FF9F1C", "#C93B2B")
            );

            // 7. pm_hidra_orquidea (Elite, 29-32, Grounded, 3.5m, Volcanic, OrchidHydra)
            RegisterSpecies(
                id: "pm_hidra_orquidea", mapId: map, planetId: planet,
                namePt: "Hidra-Orquídea Vulcânica", nameEn: "Volcanic Orchid Hydra",
                titlePt: "TRÍADE ESCARLATE", titleEn: "SCARLET TRIAD",
                habPt: "Desabrocha em meio às cinzas quentes com três corolas ígneas independentes.",
                habEn: "Blooms atop heated ash banks with three independent fire-petal heads.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 29, maxLv: 32, scale: 3.5f, hitR: 2.00f, sepR: 4.8f,
                aggroR: 24f, prefR: 12.5f,
                hp: 2920f, ward: 820f, atk: 88f, sp: 118f, def: 38f, speed: 4.2f, turnRate: 3.4f,
                xp: 840, jp: 330, sov: 635,
                priHex: "#FF4A6E", secHex: "#FFB703", sigil: SigilVolcanic, orbital: false,
                BuildSkill("pm_hidra_orquidea", 0, "Três Raios de Pétala", "Tri-Petal Beams",
                    "As três cabeças disparam feixes simultâneos em ângulos convergentes.",
                    "All three orchid heads fire converging thermal petal beams.",
                    "Avance em diagonal entre os dois feixes laterais.",
                    "Thread diagonally through the gap between side beams.",
                    PlanetaryMonsterSkillUxArchetype.OrchidHydra, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.0f,
                    1.30f, 9.5f, 16.0f, 1.60f, 0f, false, "#FF4A6E", "#FFB703"),
                BuildSkill("pm_hidra_orquidea", 1, "Sopro de Néctar Férvido", "Boiling Nectar Cone",
                    "Banha um cone à frente com néctar corrosivo que reduz a defesa.",
                    "Bathes a frontal cone in corrosive nectar that weakens defenses.",
                    "Gire rapidamente para os flancos antes da exalação.",
                    "Pivot quickly to the flanks before the cone ignites.",
                    PlanetaryMonsterSkillUxArchetype.OrchidHydra, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 5.0f,
                    1.20f, 11.5f, 13.5f, 1.50f, 0f, false, "#FF4A6E", "#FFB703"),
                BuildSkill("pm_hidra_orquidea", 2, "Florescimento da Fornalha", "Furnace Blossom",
                    "Desabrocha uma supernova floral que incendeia toda a circunferência próxima.",
                    "Unfurls a radiant magma blossom scorching the surrounding arena.",
                    "Deixe o perímetro das pétalas assim que o núcleo brilhar em ouro.",
                    "Clear the petal perimeter as soon as the core burns gold.",
                    PlanetaryMonsterSkillUxArchetype.OrchidHydra, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 6.0f,
                    1.90f, 18.0f, 13.0f, 2.75f, 0f, true, "#FF4A6E", "#FFB703")
            );

            // 8. pm_leviata_areia (Apex, 31-33, Hovering 0.35m, 4.2m, Volcanic, LotusCyclops, orbital hook)
            RegisterApexSpecies(
                id: "pm_leviata_areia", mapId: map, planetId: planet,
                namePt: "Leviatã-Lótus das Areias", nameEn: "Lotus Sand Leviathan",
                titlePt: "CICLOPE DA CALDEIRA", titleEn: "CALDERA CYCLOPS",
                habPt: "Guardião errante colossal que desliza sobre as dunas e fossas de Ferrum-IX.",
                habEn: "Colossal roaming guardian gliding over ash dunes and pits of Ferrum-IX.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.35f,
                minLv: 31, maxLv: 33, scale: 4.2f, hitR: 2.55f, sepR: 6.0f,
                aggroR: 28f, prefR: 13.2f,
                hp: 5850f, ward: 1850f, atk: 118f, sp: 148f, def: 54f, speed: 4.5f, turnRate: 2.8f,
                xp: 1850, jp: 680, sov: 1420,
                priHex: "#FF5E2B", secHex: "#FFE169", sigil: SigilVolcanic, orbital: true,
                BuildSkill("pm_leviata_areia", 0, "Olhar Solar do Ciclope", "Cyclops Solar Gaze",
                    "Três varreduras de laser térmico em leque que cauterizam tudo no caminho.",
                    "Sweeps triple thermal beams that cauterize everything ahead.",
                    "Mantenha-se atrás da linha lateral durante a carga do olho.",
                    "Rotate behind the lateral axis while the central eye charges.",
                    PlanetaryMonsterSkillUxArchetype.LotusCyclops, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 6.0f,
                    1.45f, 10.5f, 18.0f, 1.85f, 0f, false, "#FF5E2B", "#FFE169"),
                BuildSkill("pm_leviata_areia", 1, "Égide de Pétalas de Basalto", "Basalt Petal Aegis",
                    "Fecha as pétalas blindadas formando um baluarte refletor de alto impacto.",
                    "Folds armored basalt petals into a high-density reflective bastion.",
                    "Reduza a pressão até o escudo cair ou aplique quebra de postura.",
                    "Hold burst skills for the shatter window or break stance.",
                    PlanetaryMonsterSkillUxArchetype.LotusCyclops, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 5.5f,
                    1.20f, 16.0f, 20.0f, 0.0f, 0.40f, false, "#FF5E2B", "#FFE169"),
                BuildSkill("pm_leviata_areia", 2, "Cataclismo do Lótus Ciclópico", "Cyclopean Lotus Cataclysm",
                    "Conjura um redemoinho de areia vulcânica seguido de detonação em estrela.",
                    "Triggers a volcanic sandstorm vortex ending in a colossal star burst.",
                    "Corra para a borda externa do sigilo vulcânico antes do colapso.",
                    "Sprint outside the volcanic sigil ring before final collapse.",
                    PlanetaryMonsterSkillUxArchetype.LotusCyclops, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.5f,
                    2.15f, 21.0f, 16.5f, 3.15f, 0f, false, "#FF5E2B", "#FFE169"),
                BuildSkill("pm_leviata_areia", 3, "Fossa de Areia Vitrificada", "Vitrified Sand Pit",
                    "Funde o solo sob o alvo em brasa vítrea que expõe a guarda com Presságio.",
                    "Melts the dune beneath the target into glassy magma marking Omen.",
                    "Desloque-se para fora do círculo âmbar antes que a areia endureça.",
                    "Step clear of the amber melt ring before the glass solidifies.",
                    PlanetaryMonsterSkillUxArchetype.LotusCyclops, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 5.5f,
                    1.25f, 12.5f, 18.5f, 1.72f, 0f, false, "#FF5E2B", "#FFE169"),
                BuildSkill("pm_leviata_areia", 4, "Baforada de Cinza Branca", "White-Ash Cyclone Breath",
                    "Varre a frente com um cone escaldante de cinzas pesadas que desaceleram.",
                    "Sweeps a wide cone of heavy ash wind slowing anyone caught inside.",
                    "Contorne para o flanco oposto assim que a coroa ventral abrir.",
                    "Flank to the opposite side as the ventral petal ring flares open.",
                    PlanetaryMonsterSkillUxArchetype.LotusCyclops, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 5.0f,
                    1.30f, 14.5f, 16.5f, 1.95f, 0f, false, "#FF5E2B", "#FFE169"),
                BuildSkill("pm_leviata_areia", 5, "Juízo do Anel Solar", "Solar Ring Judgment",
                    "Incendeia a caldeira externa poupando o bolsão interno seguro (80% do HP máx.).",
                    "Ignites the outer caldera ring sparing the inner safe pocket (80% MaxHP threat).",
                    "Corra para dentro do anel verde seguro ao redor do leviatã antes do clarão.",
                    "Sprint inside the safe emerald pocket around the leviathan before impact.",
                    PlanetaryMonsterSkillUxArchetype.LotusCyclops, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.8f,
                    2.45f, 24.5f, 20.0f, 3.55f, 0f, true, "#FF5E2B", "#FFE169")
            );

            // 9. pm_domo_espinhoso (Normal, 24-27, Grounded, 2.5m, Amber, SlagSpineDome)
            RegisterSpecies(
                id: "pm_domo_espinhoso", mapId: map, planetId: planet,
                namePt: "Domo-Espinhoso de Escória", nameEn: "Slag-Spine Dome",
                titlePt: "CARAPAÇA DE SUSPIROS", titleEn: "VENTED CARAPACE",
                habPt: "Pastoreia fendas de vapor quente nas planícies ocidentais de Ferrum-IX.",
                habEn: "Grazes heated steam fissures across the western flats of Ferrum-IX.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 24, maxLv: 27, scale: 2.5f, hitR: 1.45f, sepR: 3.8f,
                aggroR: 18f, prefR: 4.5f,
                hp: 1240f, ward: 310f, atk: 56f, sp: 64f, def: 32f, speed: 4.0f, turnRate: 3.8f,
                xp: 300, jp: 120, sov: 205,
                priHex: "#E08E36", secHex: "#FFD166", sigil: SigilAmber, orbital: false,
                BuildSkill("pm_domo_espinhoso", 0, "Salva de Espinhos de Escória", "Slag Spine Volley",
                    "Dispara anéis de espinhos térmicos do domo dorsal em leque aberto.",
                    "Fires heated slag spines from its dorsal ring in a wide fan.",
                    "Afaste-se lateralmente ao ouvir os suspiros abrirem no casco.",
                    "Strafe laterally once the carapace vents hiss open.",
                    PlanetaryMonsterSkillUxArchetype.SlagSpineDome, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 4.0f,
                    1.05f, 8.0f, 13.5f, 1.28f, 0f, false, "#E08E36", "#FFD166"),
                BuildSkill("pm_domo_espinhoso", 1, "Bastião de Chaminé Âmbar", "Amber Chimney Bastion",
                    "Trava as quatro patas e expele vapor denso que ergue blindagem física.",
                    "Braces all four legs and vents dense steam to harden its shell.",
                    "Quebre a postura ou aguarde o fim do vapor dourado.",
                    "Break stance or hold burst damage until the steam clears.",
                    PlanetaryMonsterSkillUxArchetype.SlagSpineDome, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Protect, 5.0f,
                    0.95f, 12.5f, 14.0f, 0.0f, 0.34f, false, "#E08E36", "#FFD166"),
                BuildSkill("pm_domo_espinhoso", 2, "Erupção do Domo Fervente", "Boiling Dome Rupture",
                    "Sobrecarrega todas as válvulas dorsais detonando ondas de brasa radial.",
                    "Overpressures every dorsal vent into a radial ember shockwave.",
                    "Corra para fora do anel de cinzas antes da válvula estourar.",
                    "Sprint clear of the ash ring before the vents rupture.",
                    PlanetaryMonsterSkillUxArchetype.SlagSpineDome, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 5.5f,
                    1.65f, 15.5f, 9.0f, 2.20f, 0f, true, "#E08E36", "#FFD166")
            );

            // 10. pm_bruto_ciclope (Elite, 28-31, Grounded, 3.4m, Volcanic, CyclopsRibForge)
            RegisterSpecies(
                id: "pm_bruto_ciclope", mapId: map, planetId: planet,
                namePt: "Bruto-Ciclope da Fornalha", nameEn: "Furnace Cyclops Brute",
                titlePt: "FORJA DE COSTELAS", titleEn: "RIB-FORGE BEHEMOTH",
                habPt: "Ronda os corredores da Malha de Pressão golpeando o solo com punhos incandescentes.",
                habEn: "Prowls the Pressure Grid corridors slamming superheated fists into steel deck.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 28, maxLv: 31, scale: 3.4f, hitR: 2.00f, sepR: 4.8f,
                aggroR: 23f, prefR: 4.6f,
                hp: 2940f, ward: 720f, atk: 102f, sp: 104f, def: 44f, speed: 4.5f, turnRate: 3.6f,
                xp: 810, jp: 318, sov: 610,
                priHex: "#E63946", secHex: "#FF9F1C", sigil: SigilVolcanic, orbital: false,
                BuildSkill("pm_bruto_ciclope", 0, "Esmagamento de Punho-Forja", "Forge-Knuckle Slam",
                    "Investe com os punhos fechados esmagando a guarda e abalando o equilíbrio.",
                    "Charges forward on blazing knuckles to shatter target balance.",
                    "Desvie para o lado oposto ao ombro elevado antes da investida.",
                    "Roll past the opposite flank as the raised shoulder winds up.",
                    PlanetaryMonsterSkillUxArchetype.CyclopsRibForge, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.0f,
                    1.10f, 8.5f, 11.5f, 1.62f, 0f, false, "#E63946", "#FF9F1C"),
                BuildSkill("pm_bruto_ciclope", 1, "Fornalha das Costelas", "Ribcage Furnace Vent",
                    "Abre a caixa torácica incandescente projetando um cone sufocante de chamas.",
                    "Flares its glowing ribcage to project a scorching cone of slag heat.",
                    "Gire pelas costas enquanto o olho único pisca em carmesim.",
                    "Circle behind its back while the single eye pulses crimson.",
                    PlanetaryMonsterSkillUxArchetype.CyclopsRibForge, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.20f, 11.5f, 10.5f, 1.50f, 0f, false, "#E63946", "#FF9F1C"),
                BuildSkill("pm_bruto_ciclope", 2, "Martelo do Olho Escarlate", "Scarlet Eye Hammer",
                    "Concentra fúria na fornalha interna e golpeia abrindo crateras de lava.",
                    "Channels core fury into a colossal quake cracking molten craters.",
                    "Saia da área dupla de alerta antes do impacto final.",
                    "Exit the twin tremor rings before the final fist strike lands.",
                    PlanetaryMonsterSkillUxArchetype.CyclopsRibForge, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.0f,
                    1.85f, 18.0f, 12.0f, 2.75f, 0f, true, "#E63946", "#FF9F1C")
            );

            // 11. pm_tita_exoesqueleto (Apex, 32-34, Grounded, 4.35m, Biomech, ExoReactorTitan)
            RegisterApexSpecies(
                id: "pm_tita_exoesqueleto", mapId: map, planetId: planet,
                namePt: "Titã Exoesqueleto Reator", nameEn: "Exo-Reactor Titan",
                titlePt: "COLOSSO BIOMECÂNICO", titleEn: "BIOMECH COLOSSUS",
                habPt: "Monumento bélico vivo que patrulha as fossas profundas e aquedutos pesados de Ferrum-IX.",
                habEn: "Living war-monument stalking the deepest trenches and heavy aqueducts of Ferrum-IX.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 32, maxLv: 34, scale: 4.35f, hitR: 2.60f, sepR: 6.0f,
                aggroR: 29f, prefR: 6.2f,
                hp: 6250f, ward: 2050f, atk: 126f, sp: 156f, def: 58f, speed: 4.3f, turnRate: 2.7f,
                xp: 1980, jp: 730, sov: 1540,
                priHex: "#FF5400", secHex: "#5CE1E6", sigil: SigilBiomech, orbital: false,
                BuildSkill("pm_tita_exoesqueleto", 0, "Rajada das Chaminés Reatoras", "Reactor Stack Barrage",
                    "As pilhas dorsais lançam três feixes alternados de plasma e vapor superaquecido.",
                    "Dorsal reactor stacks unleash triple alternating plasma-steam beams.",
                    "Mantenha-se em arco diagonal entre o feixe laranja e o ciano.",
                    "Weave diagonally inside the seam between orange and cyan beams.",
                    PlanetaryMonsterSkillUxArchetype.ExoReactorTitan, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.40f, 10.0f, 18.5f, 1.88f, 0f, false, "#FF5400", "#5CE1E6"),
                BuildSkill("pm_tita_exoesqueleto", 1, "Blindagem de Núcleo Criogênico", "Cryo-Core Bulkhead",
                    "Ativa refrigeração de emergência erguendo uma carapaça blindada regenerativa.",
                    "Triggers emergency coolant lock raising a thick armored bulkhead.",
                    "Aproveite a parada de movimento para acumular dano de quebra.",
                    "Exploit the stationary lock to pour in stance-break pressure.",
                    PlanetaryMonsterSkillUxArchetype.ExoReactorTitan, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 6.0f,
                    1.20f, 16.0f, 19.0f, 0.0f, 0.42f, false, "#FF5400", "#5CE1E6"),
                BuildSkill("pm_tita_exoesqueleto", 2, "Colapso de Sobrecarga Reatora", "Reactor Meltdown Collapse",
                    "Abre o núcleo biomecânico criando campo de sucção térmica seguido de detonação total.",
                    "Opens its biomech core into a thermal vacuum before a total meltdown blast.",
                    "Abandone o sigilo biomecânico antes que as pilhas dorsais travem em ciano.",
                    "Clear the biomech sigil ring before the dorsal stacks flash solid cyan.",
                    PlanetaryMonsterSkillUxArchetype.ExoReactorTitan, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.5f,
                    2.20f, 21.5f, 17.0f, 3.25f, 0f, false, "#FF5400", "#5CE1E6"),
                BuildSkill("pm_tita_exoesqueleto", 3, "Aríete dos Pistões Termobáricos", "Thermobaric Piston Ram",
                    "Investe com ambos os pistões pressurizados atordoando quem bloquear a rota.",
                    "Charges forward behind twin pressurized pistons stunning blockers.",
                    "Role perpendicularmente quando o escapamento dorsal cuspir faíscas.",
                    "Dash perpendicular as the dorsal exhaust stacks vent orange sparks.",
                    PlanetaryMonsterSkillUxArchetype.ExoReactorTitan, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.2f,
                    1.20f, 12.0f, 16.0f, 1.85f, 0f, false, "#FF5400", "#5CE1E6"),
                BuildSkill("pm_tita_exoesqueleto", 4, "Salva de Cápsulas Criotérmicas", "Cryothermal Pod Volley",
                    "Dispara cápsulas alternadas de gelo e brasa que travam habilidades do alvo.",
                    "Launches alternating cryo-thermal pods disabling target abilities.",
                    "Afaste-se em zigue-zague evitando a zona de mistura ciano-laranja.",
                    "Zigzag laterally to avoid the overlapping cyan-orange blast seam.",
                    PlanetaryMonsterSkillUxArchetype.ExoReactorTitan, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 3.8f,
                    1.30f, 14.0f, 19.5f, 1.92f, 0f, false, "#FF5400", "#5CE1E6"),
                BuildSkill("pm_tita_exoesqueleto", 5, "Raios de Relógio do Reator Zero", "Reactor Zero Clock-Rays",
                    "Projeta feixes de relógio em 360 graus ao redor do reator (84% do HP máx.).",
                    "Sweeps 360-degree reactor clock-rays across the trench (84% MaxHP threat).",
                    "Gire no mesmo ritmo dos raios ou cruze pela janela de resfriamento.",
                    "Pace around the rotating ray lanes or slip through the cooling gap.",
                    PlanetaryMonsterSkillUxArchetype.ExoReactorTitan, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.6f,
                    2.50f, 25.0f, 21.0f, 3.65f, 0f, true, "#FF5400", "#5CE1E6")
            );

            // 12. pm_tartaruga_mosaico (Normal, 25-28, Grounded, 2.4m, Amber, MosaicHexShell)
            RegisterSpecies(
                id: "pm_tartaruga_mosaico", mapId: map, planetId: planet,
                namePt: "Tartaruga-Mosaico de Ferro", nameEn: "Hex-Mosaic Iron Tortoise",
                titlePt: "ESCUDO HEXAGONAL", titleEn: "HEXAGONAL BULWARK",
                habPt: "Avança sem pressa pelas estradas de escória exibindo placas geométricas douradas.",
                habEn: "Trudges steadily along slag roads beneath gleaming geometric amber plates.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 25, maxLv: 28, scale: 2.4f, hitR: 1.50f, sepR: 3.8f,
                aggroR: 17f, prefR: 4.0f,
                hp: 1260f, ward: 360f, atk: 52f, sp: 60f, def: 36f, speed: 3.8f, turnRate: 3.5f,
                xp: 310, jp: 124, sov: 215,
                priHex: "#D4A373", secHex: "#FFBA49", sigil: SigilAmber, orbital: false,
                BuildSkill("pm_tartaruga_mosaico", 0, "Trava de Mosaico Solar", "Solar Mosaic Lock",
                    "Encaixa as placas hexagonais do casco gerando barreira que reflete impacto.",
                    "Interlocks its hexagonal shell plates to form a reflective ward.",
                    "Espere o brilho âmbar arrefecer antes de gastar golpes fortes.",
                    "Hold heavy cooldowns until the amber sheen fades from the plates.",
                    PlanetaryMonsterSkillUxArchetype.MosaicHexShell, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 4.5f,
                    0.95f, 12.0f, 14.0f, 0.0f, 0.34f, false, "#D4A373", "#FFBA49"),
                BuildSkill("pm_tartaruga_mosaico", 1, "Bomba de Placa Tesselada", "Tessellated Plate Drop",
                    "Marca uma zona hexagonal de pressão sob o alvo que explode em lascas quentes.",
                    "Stamps a heated hexagonal pressure plate beneath the target.",
                    "Desloque-se para fora do hexágono assim que as bordas acenderem.",
                    "Step cleanly out of the hex border as soon as it lights up.",
                    PlanetaryMonsterSkillUxArchetype.MosaicHexShell, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.5f,
                    1.15f, 9.5f, 13.5f, 1.28f, 0f, false, "#D4A373", "#FFBA49"),
                BuildSkill("pm_tartaruga_mosaico", 2, "Sismo do Casco Imperial", "Imperial Shell Quake",
                    "Bate as quatro patas largas no piso gerando choque hexagonal que petrifica.",
                    "Slams all four wide pads down releasing a stone-locking hex quake.",
                    "Afaste-se da área próxima ao casco ao ver os olhos gêmeos acenderem.",
                    "Move away from the shell rim when both crown eyes flare bright.",
                    PlanetaryMonsterSkillUxArchetype.MosaicHexShell, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.2f,
                    1.65f, 16.0f, 9.5f, 2.15f, 0f, true, "#D4A373", "#FFBA49")
            );

            // 13. pm_colosso_tumoral (Elite, 28-31, Grounded, 3.55m, Ossuary, TumorBruteSpore)
            RegisterSpecies(
                id: "pm_colosso_tumoral", mapId: map, planetId: planet,
                namePt: "Colosso Tumoral de Esporos", nameEn: "Spore-Tumor Colossus",
                titlePt: "MONÓLITO PÚTRIDO", titleEn: "PUTRID MONOLITH",
                habPt: "Reina em zonas de cinza calcificada onde fungos rosados brotam sobre ossos antigos.",
                habEn: "Lurks over calcified ash fields where pale rose spores crown ancient bone.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 28, maxLv: 31, scale: 3.55f, hitR: 2.05f, sepR: 4.8f,
                aggroR: 23f, prefR: 5.2f,
                hp: 3080f, ward: 780f, atk: 90f, sp: 120f, def: 40f, speed: 4.1f, turnRate: 3.2f,
                xp: 830, jp: 325, sov: 625,
                priHex: "#C86FA3", secHex: "#E0C3A4", sigil: SigilOssuary, orbital: false,
                BuildSkill("pm_colosso_tumoral", 0, "Colônia de Névoa Rosada", "Rose Spore Patch",
                    "Espalha uma poça densa de esporos tóxicos que envenenam e nublam a visão.",
                    "Ruptures a toxic rose spore cluster that poisons and blurs sight.",
                    "Puxe o combate para terreno limpo longe da mancha violeta.",
                    "Reposition the fight onto clean ground outside the violet pool.",
                    PlanetaryMonsterSkillUxArchetype.TumorBruteSpore, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Poison, 6.0f,
                    1.20f, 9.5f, 15.0f, 1.48f, 0f, false, "#C86FA3", "#E0C3A4"),
                BuildSkill("pm_colosso_tumoral", 1, "Varredura de Ombro Ósseo", "Ossified Shoulder Sweep",
                    "Arremessa os braços massivos em arco curto para travar o ritmo ofensivo.",
                    "Swings its hulking arms across a wide arc staggering challengers.",
                    "Recue para trás da linha dos joelhos antes do golpe descendente.",
                    "Step back past knee reach before the downward arm sweep lands.",
                    PlanetaryMonsterSkillUxArchetype.TumorBruteSpore, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.Attack, StatusEffectType.Disable, 3.0f,
                    1.10f, 11.0f, 9.0f, 1.55f, 0f, false, "#C86FA3", "#E0C3A4"),
                BuildSkill("pm_colosso_tumoral", 2, "Ruptura da Crista Viral", "Viral Crest Rupture",
                    "Faz pulsar os nódulos dorsais e detona uma onda espórica que induz confusão.",
                    "Overcharges its dorsal crest into a blinding spore blast causing confusion.",
                    "Use cobertura ou distancie-se além de 12m quando a crista brilhar.",
                    "Move beyond 12m the moment the dorsal nodes pulse bright rose.",
                    PlanetaryMonsterSkillUxArchetype.TumorBruteSpore, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Confuse, 4.5f,
                    1.85f, 18.0f, 13.0f, 2.70f, 0f, true, "#C86FA3", "#E0C3A4")
            );

            // 14. pm_espreitador_dorsal (Normal, 26-29, Grounded, 2.7m, Ossuary, BoneRidgeHowl)
            RegisterSpecies(
                id: "pm_espreitador_dorsal", mapId: map, planetId: planet,
                namePt: "Espreitador da Crista Óssea", nameEn: "Bone-Ridge Stalker",
                titlePt: "UIVO DE MARFIM", titleEn: "IVORY HOWL",
                habPt: "Rasteja pelas bordas das fossas de escavação emitindo uivos ciano-turquesa.",
                habEn: "Skulks along excavation rims emitting echoing cyan-teal shrieks.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 26, maxLv: 29, scale: 2.7f, hitR: 1.40f, sepR: 3.8f,
                aggroR: 21f, prefR: 4.4f,
                hp: 1140f, ward: 260f, atk: 66f, sp: 72f, def: 24f, speed: 5.6f, turnRate: 5.0f,
                xp: 335, jp: 135, sov: 230,
                priHex: "#3BC9DB", secHex: "#E5D9C3", sigil: SigilOssuary, orbital: false,
                BuildSkill("pm_espreitador_dorsal", 0, "Uivo da Garganta Turquesa", "Teal Maw Howl",
                    "Projeta um cone ressonante que silencia feitiços e abala os nervos.",
                    "Projects a hollow teal shriek silencing active spellcasters.",
                    "Desvie para os flancos no momento em que o dorso se arqueia.",
                    "Flank to either side the instant its jagged spine arches up.",
                    PlanetaryMonsterSkillUxArchetype.BoneRidgeHowl, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.0f,
                    1.00f, 8.5f, 11.5f, 1.30f, 0f, false, "#3BC9DB", "#E5D9C3"),
                BuildSkill("pm_espreitador_dorsal", 1, "Bote de Espinha Serrilhada", "Serrated Ridge Pounce",
                    "Salta em linha direta rasgando a guarda e desacelerando o passo.",
                    "Pounces straight forward tearing armor seams and slowing footing.",
                    "Esquive na perpendicular para fazê-lo passar direto.",
                    "Sidestep perpendicularly so the lunge skids harmlessly past.",
                    PlanetaryMonsterSkillUxArchetype.BoneRidgeHowl, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Slow, 4.0f,
                    0.95f, 9.0f, 12.0f, 1.42f, 0f, false, "#3BC9DB", "#E5D9C3"),
                BuildSkill("pm_espreitador_dorsal", 2, "Eco do Ossário Aberto", "Gaping Ossuary Echo",
                    "Libera uma salva de anéis sônicos ciano que atravessam o campo em espiral.",
                    "Emits a spiraling volley of sonic bone rings inflicting Omen.",
                    "Aproveite as lacunas entre os disparos ou interrompa o uivo.",
                    "Thread the gaps between rings or stagger it during the charge.",
                    PlanetaryMonsterSkillUxArchetype.BoneRidgeHowl, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.5f,
                    1.60f, 15.5f, 15.5f, 2.25f, 0f, true, "#3BC9DB", "#E5D9C3")
            );

            // 15. pm_aracno_osseo (Elite, 29-32, Grounded, 3.25m, Ossuary, CrackedBoneSpider)
            RegisterSpecies(
                id: "pm_aracno_osseo", mapId: map, planetId: planet,
                namePt: "Aracno de Osso Rachado", nameEn: "Cracked-Bone Arachnid",
                titlePt: "FISSURA CARMESIM", titleEn: "CRIMSON FISSURE",
                habPt: "Percorre aquedutos e fendas estreitas com seis patas articuladas de marfim.",
                habEn: "Scuttles across aqueduct spans and narrow rifts on six ivory legs.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 29, maxLv: 32, scale: 3.25f, hitR: 1.90f, sepR: 4.8f,
                aggroR: 24f, prefR: 5.5f,
                hp: 2820f, ward: 840f, atk: 88f, sp: 118f, def: 38f, speed: 5.4f, turnRate: 4.8f,
                xp: 855, jp: 336, sov: 645,
                priHex: "#E03E3E", secHex: "#EADBC8", sigil: SigilOssuary, orbital: false,
                BuildSkill("pm_aracno_osseo", 0, "Fios de Fissura Carmesim", "Crimson Fissure Rays",
                    "O aglomerado de olhos dispara três feixes rubros em ângulo fechado.",
                    "Its clustered eyes fire three tight crimson fissure beams forward.",
                    "Circule constantemente mantendo ângulo lateral ao casco esférico.",
                    "Orbit steadily to stay off the frontal eye-cluster axis.",
                    PlanetaryMonsterSkillUxArchetype.CrackedBoneSpider, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 4.5f,
                    1.20f, 9.0f, 16.0f, 1.58f, 0f, false, "#E03E3E", "#EADBC8"),
                BuildSkill("pm_aracno_osseo", 1, "Âncora de Seda Calcificada", "Calcified Silk Snare",
                    "Tece uma zona circular de estilhaços ósseos que imobiliza o alvo.",
                    "Spins a sharp calcified floor web anchoring targets in place.",
                    "Salte fora do contorno vermelho antes que os fios fechem.",
                    "Exit the crimson web ring before the strands cinch tight.",
                    PlanetaryMonsterSkillUxArchetype.CrackedBoneSpider, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Immobilize, 3.0f,
                    1.15f, 12.0f, 14.5f, 1.38f, 0f, false, "#E03E3E", "#EADBC8"),
                BuildSkill("pm_aracno_osseo", 2, "Implosão da Esfera Rachada", "Cracked Sphere Implosion",
                    "Abre as fissuras do núcleo puxando inimigos antes de estourar espinhos ósseos.",
                    "Cracks open its sphere core pulling foes inward before bursting shards.",
                    "Corra para a margem externa quando as seis patas fincarem no piso.",
                    "Sprint outside the ring when all six legs lock into the ground.",
                    PlanetaryMonsterSkillUxArchetype.CrackedBoneSpider, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Doom, 7.5f,
                    1.85f, 18.0f, 13.5f, 2.75f, 0f, true, "#E03E3E", "#EADBC8")
            );

            // 16. pm_cao_fauce_areia (Normal, 25-28, Grounded, 2.45m, Amber, PetalMawLunge)
            RegisterSpecies(
                id: "pm_cao_fauce_areia", mapId: map, planetId: planet,
                namePt: "Cão-Fauce das Areias", nameEn: "Petal-Maw Sand Hound",
                titlePt: "BOCA EM COROLA", titleEn: "BLOOMING JAW",
                habPt: "Caça em movimento pelas dunas de cinza abrindo quatro pétalas dentadas.",
                habEn: "Hunts relentlessly across ash dunes flaring four toothed maw petals.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 25, maxLv: 28, scale: 2.45f, hitR: 1.35f, sepR: 3.8f,
                aggroR: 20f, prefR: 3.9f,
                hp: 1120f, ward: 240f, atk: 70f, sp: 58f, def: 22f, speed: 6.0f, turnRate: 5.5f,
                xp: 318, jp: 126, sov: 220,
                priHex: "#D94E2A", secHex: "#F2C17D", sigil: SigilAmber, orbital: false,
                BuildSkill("pm_cao_fauce_areia", 0, "Bote das Quatro Pétalas", "Four-Petal Lunge",
                    "Abre a fauce em flor e dispara em mordida veloz que causa queimadura.",
                    "Flares all four maw petals and rockets forward with a searing bite.",
                    "Role lateralmente ao ver as pétalas se abrirem em estrela.",
                    "Dodge sideways once the four maw petals bloom into a star.",
                    PlanetaryMonsterSkillUxArchetype.PetalMawLunge, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 4.0f,
                    0.90f, 7.5f, 11.0f, 1.44f, 0f, false, "#D94E2A", "#F2C17D"),
                BuildSkill("pm_cao_fauce_areia", 1, "Jato de Areia Cáustica", "Caustic Sand Spray",
                    "Cospe cascalho abrasivo em cone curto que reduz precisão física.",
                    "Blasts abrasive heated sand across a short cone blinding eyes.",
                    "Mantenha-se na lateral do focinho durante a inspiração.",
                    "Stay off its snout centerline while it inhales hot grit.",
                    PlanetaryMonsterSkillUxArchetype.PetalMawLunge, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.Attack, StatusEffectType.Blind, 4.0f,
                    1.00f, 9.5f, 8.5f, 1.25f, 0f, false, "#D94E2A", "#F2C17D"),
                BuildSkill("pm_cao_fauce_areia", 2, "Voragem da Corola Faminta", "Hungry Corolla Draw",
                    "Cria sucção frontal com a fauce aberta antes de disparar mordida explosiva.",
                    "Draws prey inward with vacuum lungs before an explosive jaw snap.",
                    "Use recuo rápido ou esquiva dupla para romper o puxão.",
                    "Double-dodge backward to break the frontal vacuum pull.",
                    PlanetaryMonsterSkillUxArchetype.PetalMawLunge, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.0f,
                    1.55f, 15.0f, 11.0f, 2.22f, 0f, true, "#D94E2A", "#F2C17D")
            );

            // 17. pm_tardigrado_ferro (Normal, 26-29, Grounded, 2.35m, Biomech, IronTardigradeRoll)
            RegisterSpecies(
                id: "pm_tardigrado_ferro", mapId: map, planetId: planet,
                namePt: "Tardígrado de Ferro", nameEn: "Ironclad Tardigrade",
                titlePt: "TANQUE SEGMENTADO", titleEn: "SEGMENTED CRAWLER",
                habPt: "Sobrevive às temperaturas extremas dos dutos de Ferrum-IX com antenas luminosas.",
                habEn: "Endures scorching Ferrum-IX conduit heat beneath twin glowing antenna stalks.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 26, maxLv: 29, scale: 2.35f, hitR: 1.45f, sepR: 3.8f,
                aggroR: 18f, prefR: 4.2f,
                hp: 1320f, ward: 380f, atk: 58f, sp: 66f, def: 38f, speed: 4.2f, turnRate: 3.9f,
                xp: 345, jp: 140, sov: 240,
                priHex: "#5AA9E6", secHex: "#9BA8B4", sigil: SigilBiomech, orbital: false,
                BuildSkill("pm_tardigrado_ferro", 0, "Rolo Blindado de Pressão", "Armored Pressure Roll",
                    "Retrai as quatro patas e avança em impacto maciço capaz de derrubar.",
                    "Tucks all four stout legs and barrels forward with heavy knockback.",
                    "Desvie para fora da trilha reta assim que o corpo recolher.",
                    "Sidestep out of the straight lane as the segments tuck tight.",
                    PlanetaryMonsterSkillUxArchetype.IronTardigradeRoll, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Disable, 2.8f,
                    1.00f, 8.5f, 11.5f, 1.40f, 0f, false, "#5AA9E6", "#9BA8B4"),
                BuildSkill("pm_tardigrado_ferro", 1, "Modo Criptobiose Metálica", "Metallic Cryptobiosis",
                    "Sela as placas segmentadas iniciando regeneração lenta e proteção física.",
                    "Seals its segmented iron plates triggering regen and a dense ward.",
                    "Aplique pressão contínua ou quebra mágica durante o selo.",
                    "Keep up magic pressure or stance breaks during the seal.",
                    PlanetaryMonsterSkillUxArchetype.IronTardigradeRoll, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 5.5f,
                    0.95f, 13.0f, 14.0f, 0.0f, 0.36f, false, "#5AA9E6", "#9BA8B4"),
                BuildSkill("pm_tardigrado_ferro", 2, "Pulso das Antenas Gêmeas", "Twin-Antenna Arc Pulse",
                    "Carrega energia azul entre as antenas detonando descarga paralisante ao redor.",
                    "Arcs steel-blue charge between twin antennas into a radial stun pulse.",
                    "Recue para fora do perímetro azul antes da centelha central.",
                    "Step past the blue charge rim before the central arc snaps.",
                    PlanetaryMonsterSkillUxArchetype.IronTardigradeRoll, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Stun, 2.4f,
                    1.60f, 15.5f, 9.5f, 2.18f, 0f, true, "#5AA9E6", "#9BA8B4")
            );

            // 18. pm_quimera_bipartida (Elite, 30-32, Grounded, 3.6m, Volcanic, BipartiteRiftMaul)
            RegisterSpecies(
                id: "pm_quimera_bipartida", mapId: map, planetId: planet,
                namePt: "Quimera Bipartida da Fenda", nameEn: "Bipartite Rift Chimera",
                titlePt: "MANDÍBULA PARTIDA", titleEn: "SPLIT-JAW REND",
                habPt: "Aberração de pedra e osso fendido que guarda os platôs profundos de Ferrum-IX.",
                habEn: "Fractured stone-and-bone abomination patrolling Ferrum-IX deep plateaus.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 30, maxLv: 32, scale: 3.6f, hitR: 2.10f, sepR: 4.8f,
                aggroR: 25f, prefR: 5.0f,
                hp: 3120f, ward: 900f, atk: 100f, sp: 124f, def: 46f, speed: 4.8f, turnRate: 3.7f,
                xp: 890, jp: 350, sov: 670,
                priHex: "#FF5733", secHex: "#9B5DE5", sigil: SigilVolcanic, orbital: false,
                BuildSkill("pm_quimera_bipartida", 0, "Malho de Pedra e Fenda", "Rift-Stone Maul",
                    "Desfere investida dupla com antebraços massivos abrindo fissura ígnea.",
                    "Barrels ahead swinging massive forearms to crack an ember rift.",
                    "Role em diagonal para escapar da varredura ampla das garras.",
                    "Roll diagonally to clear the wide sweeping claw arc.",
                    PlanetaryMonsterSkillUxArchetype.BipartiteRiftMaul, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.0f,
                    1.15f, 8.5f, 12.5f, 1.68f, 0f, false, "#FF5733", "#9B5DE5"),
                BuildSkill("pm_quimera_bipartida", 1, "Raios da Garganta Bipartida", "Split-Maw Twin Rays",
                    "As duas metades do crânio disparam feixes divergentes de brasa e vácuo.",
                    "Both skull halves fire twin diverging beams of ember and void.",
                    "Posicione-se exatamente atrás da linha central dos chifres.",
                    "Slip squarely behind the horn line to avoid both beams.",
                    PlanetaryMonsterSkillUxArchetype.BipartiteRiftMaul, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.0f,
                    1.25f, 11.0f, 16.0f, 1.58f, 0f, false, "#FF5733", "#9B5DE5"),
                BuildSkill("pm_quimera_bipartida", 2, "Ruptura da Dualidade Ígnea", "Igneous Duality Rupture",
                    "Crava as duas garras no piso erguendo uma fenda explosiva que congela em estase.",
                    "Drives both claws into the deck splitting a blast rift of brief stasis.",
                    "Abandone o corredor laranja-violeta assim que a fenda abrir.",
                    "Bail out of the orange-violet fissure the instant it spreads.",
                    PlanetaryMonsterSkillUxArchetype.BipartiteRiftMaul, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.2f,
                    1.90f, 18.5f, 14.5f, 2.85f, 0f, true, "#FF5733", "#9B5DE5")
            );
        }

        private static void RegisterNoZeroSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.NoZero;
            const string planet = "planet_cristal";

            // 9. pm_pangolim_ametista (Normal, 32-35, Grounded, 2.5m, Crystal, AmethystShell)
            RegisterSpecies(
                id: "pm_pangolim_ametista", mapId: map, planetId: planet,
                namePt: "Pangolim de Ametista", nameEn: "Amethyst Pangolin",
                titlePt: "ESCUDO DE QUARTZO", titleEn: "QUARTZ SHELL",
                habPt: "Vaga pelos anéis cristalinos externos refletindo luz violeta nas escamas.",
                habEn: "Roams outer crystalline rings refracting violet gleams off its scales.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 32, maxLv: 35, scale: 2.5f, hitR: 1.40f, sepR: 3.8f,
                aggroR: 18f, prefR: 4.0f,
                hp: 1920f, ward: 520f, atk: 78f, sp: 84f, def: 44f, speed: 4.8f, turnRate: 4.4f,
                xp: 480, jp: 185, sov: 345,
                priHex: "#B56BFF", secHex: "#5EF2FF", sigil: SigilCrystal, orbital: false,
                BuildSkill("pm_pangolim_ametista", 0, "Bastião Prismático", "Prismatic Shell",
                    "Enrola as escamas facetadas criando uma barreira arcana espessa.",
                    "Curls its faceted scales to project a dense arcane prism ward.",
                    "Use dano mágico perfurante para quebrar a couraça.",
                    "Apply piercing magic or stance breaks to shatter the shell.",
                    PlanetaryMonsterSkillUxArchetype.AmethystShell, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 5.5f,
                    0.95f, 11.5f, 15.0f, 0.0f, 0.35f, false, "#B56BFF", "#5EF2FF"),
                BuildSkill("pm_pangolim_ametista", 1, "Investida de Geodo", "Geode Roll Rush",
                    "Rola como esfera de cristal cortante derrubando quem cruzar o eixo.",
                    "Rolls forward like a razor geode sphere sweeping its lane.",
                    "Desvie para fora da trilha luminosa antes do disparo.",
                    "Sidestep off the glowing violet track before launch.",
                    PlanetaryMonsterSkillUxArchetype.AmethystShell, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Slow, 4.0f,
                    1.00f, 8.0f, 12.5f, 1.45f, 0f, false, "#B56BFF", "#5EF2FF"),
                BuildSkill("pm_pangolim_ametista", 2, "Fratura de Ametista Pura", "Pure Amethyst Fracture",
                    "Golpeia o piso liberando estilhaços de ametista que petrificam brevemente.",
                    "Strikes the ring deck shattering amethyst spikes that briefly petrify.",
                    "Salte fora do perímetro hexagonal ao ouvir o tilintar alto.",
                    "Clear the hexagonal ring perimeter at the high chime cue.",
                    PlanetaryMonsterSkillUxArchetype.AmethystShell, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.5f,
                    1.65f, 15.5f, 9.5f, 2.25f, 0f, true, "#B56BFF", "#5EF2FF")
            );

            // 10. pm_escaravelho_colmeia (Normal, 33-36, Grounded, 2.6m, Crystal, HiveHexSwarm)
            RegisterSpecies(
                id: "pm_escaravelho_colmeia", mapId: map, planetId: planet,
                namePt: "Escaravelho-Colmeia", nameEn: "Hex-Hive Scarab",
                titlePt: "ENXAME GEOMÉTRICO", titleEn: "GEOMETRIC SWARM",
                habPt: "Patrulha os setores hexagonais do Distrito do Loop 11:00 e rampas crono.",
                habEn: "Patrols hexagonal sectors of the 11:00 Loop District and chrono ramps.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 33, maxLv: 36, scale: 2.6f, hitR: 1.45f, sepR: 3.8f,
                aggroR: 20f, prefR: 10.5f,
                hp: 1860f, ward: 560f, atk: 74f, sp: 96f, def: 38f, speed: 5.5f, turnRate: 4.8f,
                xp: 515, jp: 198, sov: 370,
                priHex: "#3EF0D2", secHex: "#9F6BFF", sigil: SigilCrystal, orbital: false,
                BuildSkill("pm_escaravelho_colmeia", 0, "Dardos Hexagonais", "Hex Swarm Darts",
                    "Lança seis micro-cristais sincronizados em formação de colmeia.",
                    "Launches six synchronized micro-crystals in a tight hex formation.",
                    "Mantenha movimento lateral contínuo durante a salva.",
                    "Maintain continuous lateral strafe throughout the volley.",
                    PlanetaryMonsterSkillUxArchetype.HiveHexSwarm, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.0f,
                    1.00f, 7.5f, 15.0f, 1.32f, 0f, false, "#3EF0D2", "#9F6BFF"),
                BuildSkill("pm_escaravelho_colmeia", 1, "Célula de Ressonância", "Resonance Cell",
                    "Projeta um hexágono pulsante no piso que atrasa ações e drena ritmo.",
                    "Projects a pulsing hex cell that hampers reaction speed.",
                    "Saia da célula ciano assim que o contorno se formar.",
                    "Step cleanly out of the cyan hex cell on formation.",
                    PlanetaryMonsterSkillUxArchetype.HiveHexSwarm, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 3.5f,
                    1.20f, 11.0f, 14.0f, 1.35f, 0f, false, "#3EF0D2", "#9F6BFF"),
                BuildSkill("pm_escaravelho_colmeia", 2, "Protocolo da Colmeia Zero", "Zero-Hive Protocol",
                    "Três feixes hexagonais varrem o corredor marcando vulnerabilidade tática.",
                    "Triple hexagonal beams sweep the lane inflicting tactical Omen.",
                    "Aproveite os intervalos entre cada feixe para contornar.",
                    "Slip through the narrow lane openings as each beam pulses.",
                    PlanetaryMonsterSkillUxArchetype.HiveHexSwarm, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.5f,
                    1.60f, 15.5f, 15.5f, 2.30f, 0f, true, "#3EF0D2", "#9F6BFF")
            );

            // 11. pm_lesma_catedral (Normal, 34-37, Grounded, 2.8m, Mist, CathedralMist)
            RegisterSpecies(
                id: "pm_lesma_catedral", mapId: map, planetId: planet,
                namePt: "Lesma-Catedral de Névoa", nameEn: "Cathedral Mist Slug",
                titlePt: "RELÍQUIA DE VITRAL", titleEn: "STAINED-GLASS RELIC",
                habPt: "Desliza lentamente pelos Jardins de Hologramas deixando rastros opalescentes.",
                habEn: "Glides steadily through the Hologram Gardens leaving opalescent mist.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 34, maxLv: 37, scale: 2.8f, hitR: 1.55f, sepR: 3.8f,
                aggroR: 19f, prefR: 9.8f,
                hp: 2150f, ward: 680f, atk: 70f, sp: 102f, def: 40f, speed: 3.6f, turnRate: 3.4f,
                xp: 545, jp: 210, sov: 390,
                priHex: "#8BE9FD", secHex: "#D4A5FF", sigil: SigilMist, orbital: false,
                BuildSkill("pm_lesma_catedral", 0, "Nuvem de Vitral Frio", "Cold Stained-Glass Mist",
                    "Exala uma névoa sagrada que cega sensores e esfria os movimentos.",
                    "Exhales sacred opalescent mist blinding targets and chilling strides.",
                    "Saia da frente do casco ou recue para terreno limpo.",
                    "Step clear of the shell front or retreat to open ground.",
                    PlanetaryMonsterSkillUxArchetype.CathedralMist, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 5.0f,
                    1.15f, 9.0f, 13.5f, 1.30f, 0f, false, "#8BE9FD", "#D4A5FF"),
                BuildSkill("pm_lesma_catedral", 1, "Báculo de Orvalho Etéreo", "Ethereal Dew Bastion",
                    "Condensa névoa ao redor da concha restaurando energia protetora.",
                    "Condenses ethereal mist around its spire shell to restore ward.",
                    "Use habilidades contínuas para impedir a recuperação.",
                    "Keep sustained pressure to prevent ward regeneration.",
                    PlanetaryMonsterSkillUxArchetype.CathedralMist, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 5.5f,
                    1.05f, 13.5f, 15.0f, 0.0f, 0.36f, false, "#8BE9FD", "#D4A5FF"),
                BuildSkill("pm_lesma_catedral", 2, "Sino da Nave Submersa", "Sunken Nave Bell",
                    "Onda sonora harmônica expandida que desacelera profundamente o grupo.",
                    "Resonant cathedral bell wave deeply slowing everyone nearby.",
                    "Afaste-se além de 10m durante a ressonância da concha.",
                    "Move beyond 10m while the shell spire builds resonance.",
                    PlanetaryMonsterSkillUxArchetype.CathedralMist, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.2f,
                    1.70f, 16.5f, 10.5f, 2.35f, 0f, true, "#8BE9FD", "#D4A5FF")
            );

            // 12. pm_anemona_quartzo (Normal, 35-38, Hovering 0.85m, 2.7m, Crystal, QuartzGaze, orbital hook)
            RegisterSpecies(
                id: "pm_anemona_quartzo", mapId: map, planetId: planet,
                namePt: "Anêmona-Olho de Quartzo", nameEn: "Quartz Eye Anemone",
                titlePt: "SENTINELA REFRAÇÃO", titleEn: "REFRACTION SENTRY",
                habPt: "Flutua sobre as pontes externas focalizando raios prismáticos nos invasores.",
                habEn: "Hovers over outer walkways focusing prismatic beams on intruders.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.85f,
                minLv: 35, maxLv: 38, scale: 2.7f, hitR: 1.50f, sepR: 3.8f,
                aggroR: 23f, prefR: 12.6f,
                hp: 1940f, ward: 760f, atk: 68f, sp: 112f, def: 34f, speed: 4.9f, turnRate: 4.5f,
                xp: 580, jp: 225, sov: 415,
                priHex: "#6DF2FF", secHex: "#FF8EE8", sigil: SigilCrystal, orbital: true,
                BuildSkill("pm_anemona_quartzo", 0, "Feixe de Quartzo Triplo", "Triple Quartz Gaze",
                    "Três raios de luz refratada atravessam o ar queimando escudos.",
                    "Three refracted quartz beams pierce through defensive wards.",
                    "Contorne em arco largo fora da linha frontal do olho.",
                    "Arc wide laterally outside the central eye alignment.",
                    PlanetaryMonsterSkillUxArchetype.QuartzGaze, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 4.5f,
                    1.15f, 8.5f, 16.5f, 1.42f, 0f, false, "#6DF2FF", "#FF8EE8"),
                BuildSkill("pm_anemona_quartzo", 1, "Espelho de Silêncio", "Mirror of Silence",
                    "Pulso de refração aguda que interrompe conjurações em andamento.",
                    "Sharp refractive pulse that silences active arcane casters.",
                    "Recue ou interrompa a canalização antes do brilho rosado.",
                    "Interrupt the iris charge or step out before the pink flash.",
                    PlanetaryMonsterSkillUxArchetype.QuartzGaze, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.0f,
                    1.10f, 10.5f, 15.5f, 1.25f, 0f, false, "#6DF2FF", "#FF8EE8"),
                BuildSkill("pm_anemona_quartzo", 2, "Convergência Prismática", "Prismatic Convergence",
                    "Foca um espelho de quartzo que puxa e dispara onda paralisante.",
                    "Focuses a quartz mirror pulling targets before a stunning blast.",
                    "Use impulso de saída assim que o anel girar sobre o alvo.",
                    "Break outward the moment the mirror ring locks onto you.",
                    PlanetaryMonsterSkillUxArchetype.QuartzGaze, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.5f,
                    1.70f, 16.5f, 14.5f, 2.40f, 0f, true, "#6DF2FF", "#FF8EE8")
            );

            // 13. pm_cervo_obsidiana (Elite, 36-39, Grounded, 3.1m, Crystal, SaltObsidian)
            RegisterSpecies(
                id: "pm_cervo_obsidiana", mapId: map, planetId: planet,
                namePt: "Cervo de Sal e Obsidiana", nameEn: "Salt-Obsidian Stag",
                titlePt: "MONARCA DO ESPELHO", titleEn: "MIRROR MONARCH",
                habPt: "Galopa pelos arcos do Anel Médio exibindo galhada de obsidiana vítrea.",
                habEn: "Bounds across the Middle Ring waving antlers of glassy obsidian.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 36, maxLv: 39, scale: 3.1f, hitR: 1.85f, sepR: 4.8f,
                aggroR: 25f, prefR: 4.6f,
                hp: 3850f, ward: 1180f, atk: 112f, sp: 130f, def: 48f, speed: 6.2f, turnRate: 4.8f,
                xp: 1120, jp: 425, sov: 830,
                priHex: "#7DF9FF", secHex: "#9B7CFF", sigil: SigilCrystal, orbital: false,
                BuildSkill("pm_cervo_obsidiana", 0, "Galopada de Obsidiana", "Obsidian Antler Rush",
                    "Dispara em investida veloz com galhos cortantes que atordoam.",
                    "Charges fiercely with razor obsidian antlers knocking foes off balance.",
                    "Desvie lateralmente no instante em que os cascos baterem duas vezes.",
                    "Sidestep sharply after the double-hoof stomp telegraph.",
                    PlanetaryMonsterSkillUxArchetype.SaltObsidian, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.2f,
                    1.05f, 8.5f, 14.5f, 1.65f, 0f, false, "#7DF9FF", "#9B7CFF"),
                BuildSkill("pm_cervo_obsidiana", 1, "Geada de Sal Cristalino", "Crystalline Salt Cone",
                    "Varre o chão à frente com estilhaços brancos que petrificam devagar.",
                    "Sweeps jagged salt crystals forward that slowly stiffen limbs.",
                    "Corra para o lado oposto da cabeça erguida.",
                    "Pivot away from the antler sweep toward its rear flank.",
                    PlanetaryMonsterSkillUxArchetype.SaltObsidian, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Petrify, 3.0f,
                    1.20f, 11.5f, 12.0f, 1.55f, 0f, false, "#7DF9FF", "#9B7CFF"),
                BuildSkill("pm_cervo_obsidiana", 2, "Coroa do Inverno Vítreo", "Glassy Winter Crown",
                    "Ergue pilares concêntricos de sal e obsidiana aplicando Presságio severo.",
                    "Raises concentric salt-obsidian spires imposing severe Omen.",
                    "Fique fora do círculo externo antes da erupção vertical.",
                    "Step clear of the outer frost crown ring before the spikes rise.",
                    PlanetaryMonsterSkillUxArchetype.SaltObsidian, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.0f,
                    1.85f, 17.5f, 13.0f, 2.75f, 0f, true, "#7DF9FF", "#9B7CFF")
            );

            // 14. pm_agua_viva_osso (Elite, 37-40, Floating3D 1.45m, 3.1m, Mist, PearlMedusa, orbital hook)
            RegisterSpecies(
                id: "pm_agua_viva_osso", mapId: map, planetId: planet,
                namePt: "Água-Viva de Osso e Pérola", nameEn: "Bone-Pearl Medusa",
                titlePt: "SINO DO ÉTER", titleEn: "AETHER CHIME",
                habPt: "Flutua graciosamente acima dos anéis de Nó-Zero emanando pulsos perolados.",
                habEn: "Floats gracefully high above NoZero decks pulsing pearlescent rings.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Floating3D, hoverH: 1.45f,
                minLv: 37, maxLv: 40, scale: 3.1f, hitR: 1.90f, sepR: 4.8f,
                aggroR: 25f, prefR: 13.0f,
                hp: 3680f, ward: 1480f, atk: 96f, sp: 146f, def: 44f, speed: 4.6f, turnRate: 3.6f,
                xp: 1210, jp: 460, sov: 890,
                priHex: "#F0E5FF", secHex: "#55F7FF", sigil: SigilMist, orbital: true,
                BuildSkill("pm_agua_viva_osso", 0, "Coroa de Pérolas Errantes", "Wandering Pearl Volley",
                    "Dispara orbes perolados que seguem suavemente e drenam concentração.",
                    "Releases drifting pearl orbs that home in and scatter focus.",
                    "Quebre a linha mudando de direção bruscamente.",
                    "Break homing arcs with a sudden perpendicular dash.",
                    PlanetaryMonsterSkillUxArchetype.PearlMedusa, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.0f,
                    1.15f, 9.0f, 17.5f, 1.55f, 0f, false, "#F0E5FF", "#55F7FF"),
                BuildSkill("pm_agua_viva_osso", 1, "Campânula de Osso Nacarado", "Nacre Bone Bell",
                    "Recobre a campânula com névoa nacarada que reflete magia ofensiva.",
                    "Veils its bone bell in luminous nacre capable of reflecting spells.",
                    "Pause feitiços fortes até o brilho perolado dissipar.",
                    "Hold heavy spells until the reflective sheen fades.",
                    PlanetaryMonsterSkillUxArchetype.PearlMedusa, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 5.0f,
                    1.10f, 14.5f, 17.0f, 0.0f, 0.38f, false, "#F0E5FF", "#55F7FF"),
                BuildSkill("pm_agua_viva_osso", 2, "Maelstrom do Relicário Submerso", "Submerged Reliquary Pull",
                    "Cria um vórtice nacarado que atrai e congela alvos em estase breve.",
                    "Opens a pearlescent vortex pulling foes into brief chrono-stasis.",
                    "Corra para longe ao ver os tentáculos erguerem em coroa.",
                    "Sprint away when the tentacles flare into a horizontal crown.",
                    PlanetaryMonsterSkillUxArchetype.PearlMedusa, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.6f,
                    1.90f, 18.0f, 15.0f, 2.80f, 0f, true, "#F0E5FF", "#55F7FF")
            );

            // 15. pm_rei_coruja (Elite, 38-41, Hovering 0.70m, 3.4m, Ossuary, TriMaskHex, orbital hook)
            RegisterSpecies(
                id: "pm_rei_coruja", mapId: map, planetId: planet,
                namePt: "Rei-Coruja das Três Máscaras", nameEn: "Tri-Mask Owl King",
                titlePt: "JUIZ DOS TRÊS ROSTOS", titleEn: "THREE-FACED JUDGE",
                habPt: "Paira nas passarelas do Arquivo de Servidores e Anel Médio julgando invasores.",
                habEn: "Hovers over Server Archive spans and Middle Ring judging intruders.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.70f,
                minLv: 38, maxLv: 41, scale: 3.4f, hitR: 2.00f, sepR: 4.8f,
                aggroR: 26f, prefR: 13.5f,
                hp: 4120f, ward: 1380f, atk: 108f, sp: 158f, def: 50f, speed: 5.0f, turnRate: 3.9f,
                xp: 1340, jp: 510, sov: 990,
                priHex: "#F4D35E", secHex: "#A855F7", sigil: SigilOssuary, orbital: true,
                BuildSkill("pm_rei_coruja", 0, "Veredito das Três Máscaras", "Tri-Mask Verdict",
                    "Cada máscara dispara um feixe rúnico distinto em leque sincronizado.",
                    "Each mask fires a synchronized rune beam across a tri-lane fan.",
                    "Mantenha-se entre os feixes dourado e violeta.",
                    "Thread steadily inside the gap between the gold and violet beams.",
                    PlanetaryMonsterSkillUxArchetype.TriMaskHex, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.5f,
                    1.25f, 9.5f, 18.0f, 1.70f, 0f, false, "#F4D35E", "#A855F7"),
                BuildSkill("pm_rei_coruja", 1, "Selo da Sentença Breve", "Brief Doom Seal",
                    "Grava um hexágono rúnico no piso que amaldiçoa quem permanecer dentro.",
                    "Etches a runic hex zone inflicting severe vulnerability inside.",
                    "Saia imediatamente do hexágono iluminado em ouro.",
                    "Exit the gilded hex tile immediately after it locks.",
                    PlanetaryMonsterSkillUxArchetype.TriMaskHex, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Doom, 8.0f,
                    1.30f, 13.0f, 16.5f, 1.45f, 0f, false, "#F4D35E", "#A855F7"),
                BuildSkill("pm_rei_coruja", 2, "Tribunal dos Selos Hexagonais", "Hex Seal Tribunal",
                    "Convoca seis selos flutuantes que convergem em explosão arcana maciça.",
                    "Summons six floating hex seals converging in a massive arcane blast.",
                    "Afaste-se além de 12m quando as três máscaras girarem juntas.",
                    "Clear past 12m when all three masks rotate in unison.",
                    PlanetaryMonsterSkillUxArchetype.TriMaskHex, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.5f,
                    2.00f, 19.0f, 15.0f, 2.95f, 0f, true, "#F4D35E", "#A855F7")
            );

            // 16. pm_serafim_coral (Apex, 40-42, Floating3D 1.35m, 3.8m, Mist, SixEyeSeraph, orbital hook)
            RegisterApexSpecies(
                id: "pm_serafim_coral", mapId: map, planetId: planet,
                namePt: "Serafim de Coral e Seis Olhos", nameEn: "Six-Eye Coral Seraph",
                titlePt: "SOBERANO DO ÉTER CLARO", titleEn: "PALE AETHER SOVEREIGN",
                habPt: "Entidade suprema que levita nos quadrantes externos e arcos luminosos de Nó-Zero.",
                habEn: "Supreme entity levitating over luminous arcs and outer rings of NoZero.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Floating3D, hoverH: 1.35f,
                minLv: 40, maxLv: 42, scale: 3.8f, hitR: 2.35f, sepR: 6.0f,
                aggroR: 30f, prefR: 14.2f,
                hp: 7600f, ward: 2650f, atk: 138f, sp: 194f, def: 64f, speed: 5.1f, turnRate: 3.1f,
                xp: 2650, jp: 960, sov: 2100,
                priHex: "#FF9CE6", secHex: "#5EF2FF", sigil: SigilMist, orbital: true,
                BuildSkill("pm_serafim_coral", 0, "Coro dos Seis Olhos", "Six-Eye Choir",
                    "Seis raios prismáticos varrem o plano em sequência acelerada.",
                    "Six prismatic eye-beams sweep across the deck in swift sequence.",
                    "Acompanhe o sentido de rotação sem cruzar os feixes.",
                    "Pace alongside the rotation direction without crossing beams.",
                    PlanetaryMonsterSkillUxArchetype.SixEyeSeraph, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.40f, 10.5f, 20.0f, 1.90f, 0f, false, "#FF9CE6", "#5EF2FF"),
                BuildSkill("pm_serafim_coral", 1, "Cúpula de Coral Astral", "Astral Coral Dome",
                    "Asas se fecham erguendo uma égide luminosa que protege e regenera.",
                    "Folds six wings into a radiant dome restoring shield vitality.",
                    "Quebre a égide com ataques coordenados para abrir janela.",
                    "Break the radiant shield with coordinated strikes to stagger.",
                    PlanetaryMonsterSkillUxArchetype.SixEyeSeraph, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 6.0f,
                    1.20f, 16.0f, 21.0f, 0.0f, 0.42f, false, "#FF9CE6", "#5EF2FF"),
                BuildSkill("pm_serafim_coral", 2, "Ascensão do Serafim Coral", "Coral Seraph Ascension",
                    "Puxa todos os oponentes para o halo central e detona estase prismática.",
                    "Draws challengers toward the central halo before detonating stasis.",
                    "Use sua maior velocidade para sair do halo antes do pulso final.",
                    "Sprint hard outside the central halo before the final chime.",
                    PlanetaryMonsterSkillUxArchetype.SixEyeSeraph, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 3.0f,
                    2.20f, 22.0f, 18.0f, 3.35f, 0f, false, "#FF9CE6", "#5EF2FF"),
                BuildSkill("pm_serafim_coral", 3, "Penas Prismáticas do Halo", "Prismatic Halo Quills",
                    "Dispara penas de luz em leque luminoso que ofuscam e cegam o alvo.",
                    "Fans luminous halo quills that blind exposed targets on impact.",
                    "Deslize lateralmente quando as seis asas se abrirem em leque.",
                    "Strafe laterally once all six wings flare open behind the halo.",
                    PlanetaryMonsterSkillUxArchetype.SixEyeSeraph, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 5.0f,
                    1.25f, 12.5f, 21.0f, 1.82f, 0f, false, "#FF9CE6", "#5EF2FF"),
                BuildSkill("pm_serafim_coral", 4, "Selo de Coral Ressonante", "Resonant Coral Seal",
                    "Projeta um selo rosado no chão que vibra e silencia magias na zona.",
                    "Projects a pulsing rose seal beneath the target silencing casts.",
                    "Abandone o anel de coral antes do terceiro eco ciano.",
                    "Leave the coral seal before the third cyan harmonic chime.",
                    PlanetaryMonsterSkillUxArchetype.SixEyeSeraph, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.5f,
                    1.35f, 14.5f, 20.0f, 2.04f, 0f, false, "#FF9CE6", "#5EF2FF"),
                BuildSkill("pm_serafim_coral", 5, "Sinfonia dos Seis Anéis", "Six-Ring Seraph Symphony",
                    "Varre linhas prismáticas retas pela plataforma (86% do HP máx.).",
                    "Sweeps straight prism beam lanes across the platform (86% MaxHP threat).",
                    "Alinhe-se na estreita faixa dourada livre entre as linhas rosadas.",
                    "Hold position inside the narrow safe lane between sweeping beams.",
                    PlanetaryMonsterSkillUxArchetype.SixEyeSeraph, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.8f,
                    2.50f, 25.5f, 22.0f, 3.70f, 0f, true, "#FF9CE6", "#5EF2FF")
            );

            // 17. pm_trilobita_ciano (Normal, 32-35, Grounded, 2.35m, Crystal, CyanSpineSkitter)
            RegisterSpecies(
                id: "pm_trilobita_ciano", mapId: map, planetId: planet,
                namePt: "Trilobita de Espinha Ciano", nameEn: "Cyan-Spine Trilobite",
                titlePt: "SENTINELA ABISSAL", titleEn: "ABYSSAL SKITTER",
                habPt: "Desliza pelas margens cristalinas externas exibindo fileira de olhos ciano dorsais.",
                habEn: "Skips along outer crystalline rims beneath a row of glowing cyan dorsal eyes.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 32, maxLv: 35, scale: 2.35f, hitR: 1.40f, sepR: 3.8f,
                aggroR: 19f, prefR: 4.3f,
                hp: 1900f, ward: 540f, atk: 76f, sp: 90f, def: 42f, speed: 5.7f, turnRate: 5.1f,
                xp: 495, jp: 192, sov: 355,
                priHex: "#2EE6D6", secHex: "#D8F3FF", sigil: SigilCrystal, orbital: false,
                BuildSkill("pm_trilobita_ciano", 0, "Disparo de Espinhos Ciano", "Cyan Spine Dart",
                    "Arremessa estilhaços frios da carapaça achatada que desaceleram o alvo.",
                    "Flings cold shards from its flat carapace to chill target speed.",
                    "Desloque-se lateralmente durante o brilho rápido do dorso.",
                    "Strafe sideways as the dorsal eye row flares bright cyan.",
                    PlanetaryMonsterSkillUxArchetype.CyanSpineSkitter, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.0f,
                    1.00f, 8.0f, 14.5f, 1.32f, 0f, false, "#2EE6D6", "#D8F3FF"),
                BuildSkill("pm_trilobita_ciano", 1, "Corrida de Quitina Pálida", "Pale Chitin Scuttle",
                    "Avança rasgando o piso cristalino em zigue-zague rápido e cortante.",
                    "Darts forward across the crystal deck in a sharp skittering rush.",
                    "Antecipe a linha reta e role para longe da cauda blindada.",
                    "Anticipate the straight rush lane and roll clear of its tail.",
                    PlanetaryMonsterSkillUxArchetype.CyanSpineSkitter, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 4.5f,
                    0.95f, 8.5f, 12.0f, 1.42f, 0f, false, "#2EE6D6", "#D8F3FF"),
                BuildSkill("pm_trilobita_ciano", 2, "Maremoto de Micro-Olhos", "Eye-Row Tidal Burst",
                    "Acende todos os olhos dorsais liberando uma onda radial de frio paralisante.",
                    "Lights every dorsal eye to unleash a radial wave of numbing frost.",
                    "Saia do perímetro pálido antes da pulsação central.",
                    "Step past the pale ring marker before the central pulse breaks.",
                    PlanetaryMonsterSkillUxArchetype.CyanSpineSkitter, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.2f,
                    1.60f, 15.5f, 10.0f, 2.25f, 0f, true, "#2EE6D6", "#D8F3FF")
            );

            // 18. pm_calice_ametista (Elite, 36-39, Grounded, 3.2m, Crystal, GeodeChaliceBurst)
            RegisterSpecies(
                id: "pm_calice_ametista", mapId: map, planetId: planet,
                namePt: "Cálice-Geodo de Ametista", nameEn: "Amethyst Geode Chalice",
                titlePt: "TAÇA DA REFRAÇÃO", titleEn: "REFRACTION GOBLET",
                habPt: "Avança sobre raízes torcidas equilibrando uma tigela de cristal violeta-magenta.",
                habEn: "Strides on gnarled root legs balancing a tilted bowl of violet-magenta crystal.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 36, maxLv: 39, scale: 3.2f, hitR: 1.90f, sepR: 4.8f,
                aggroR: 25f, prefR: 12.0f,
                hp: 3760f, ward: 1320f, atk: 98f, sp: 144f, def: 46f, speed: 4.3f, turnRate: 3.5f,
                xp: 1160, jp: 440, sov: 860,
                priHex: "#A855F7", secHex: "#F472B6", sigil: SigilCrystal, orbital: false,
                BuildSkill("pm_calice_ametista", 0, "Jorro de Geodo Violeta", "Violet Geode Pour",
                    "Inclina a taça despejando uma zona cristalina que fere e petrifica.",
                    "Tilts its chalice spilling a crystal pool that cracks and petrifies.",
                    "Saia da poça magenta antes que os cristais fechem em espiral.",
                    "Leave the magenta pool before crystal spikes lock upward.",
                    PlanetaryMonsterSkillUxArchetype.GeodeChaliceBurst, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Petrify, 2.8f,
                    1.20f, 10.0f, 15.5f, 1.52f, 0f, false, "#A855F7", "#F472B6"),
                BuildSkill("pm_calice_ametista", 1, "Bastião da Drusa Real", "Royal Druse Bastion",
                    "Fecha a borda cristalina erguendo um escudo refletor de energia arcana.",
                    "Resonates its crystal rim to raise a spell-reflecting arcane ward.",
                    "Use ataques físicos contínuos até quebrar a camada violeta.",
                    "Shift to steady physical strikes until the violet ward cracks.",
                    PlanetaryMonsterSkillUxArchetype.GeodeChaliceBurst, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 5.0f,
                    1.05f, 14.5f, 16.5f, 0.0f, 0.38f, false, "#A855F7", "#F472B6"),
                BuildSkill("pm_calice_ametista", 2, "Transbordo da Taça Astral", "Astral Chalice Overflow",
                    "Detona o núcleo do cálice em uma nova prismática expansiva e estilhaços.",
                    "Overflows its crystal core in a sweeping astral burst of pure shards.",
                    "Afaste-se além de 12m quando a taça inclinar totalmente à frente.",
                    "Clear past 12m when the chalice tilts sharply forward.",
                    PlanetaryMonsterSkillUxArchetype.GeodeChaliceBurst, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.0f,
                    1.85f, 18.0f, 13.5f, 2.80f, 0f, true, "#A855F7", "#F472B6")
            );

            // 19. pm_orbe_mobius (Elite, 38-41, Floating3D 1.15m, 3.05m, Psychic, MobiusGazeLoop, orbital hook)
            RegisterSpecies(
                id: "pm_orbe_mobius", mapId: map, planetId: planet,
                namePt: "Orbe-Olho de Möbius", nameEn: "Mobius Gaze Orb",
                titlePt: "LAÇO DO OLHAR", titleEn: "LOOPING VIGIL",
                habPt: "Flutua em laço infinito sobre o Anel Médio focalizando sua íris glacial.",
                habEn: "Hovers in an endless twisted stone loop above the Middle Ring with an icy iris.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Floating3D, hoverH: 1.15f,
                minLv: 38, maxLv: 41, scale: 3.05f, hitR: 1.90f, sepR: 4.8f,
                aggroR: 26f, prefR: 13.5f,
                hp: 3820f, ward: 1460f, atk: 100f, sp: 154f, def: 46f, speed: 4.8f, turnRate: 3.8f,
                xp: 1290, jp: 490, sov: 950,
                priHex: "#6CE5FF", secHex: "#C4B5FD", sigil: SigilPsychic, orbital: true,
                BuildSkill("pm_orbe_mobius", 0, "Feixes do Laço Infinito", "Infinity Loop Gaze",
                    "O olho central refrata três raios glaciais através da fita de pedra.",
                    "Projects three glacial eye-beams refracted around its twisted loop.",
                    "Corra no sentido oposto ao giro do anel externo.",
                    "Move opposite the outer loop twist to slip past the beams.",
                    PlanetaryMonsterSkillUxArchetype.MobiusGazeLoop, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.5f,
                    1.20f, 9.5f, 18.0f, 1.65f, 0f, false, "#6CE5FF", "#C4B5FD"),
                BuildSkill("pm_orbe_mobius", 1, "Paradoxo da Íris Glacial", "Glacial Iris Paradox",
                    "Envia pulsos mentais em órbita que confundem a percepção espacial.",
                    "Orbits psychic pulses around its iris to scramble spatial focus.",
                    "Quebre a linha com um passo lateral rápido ao som do sino.",
                    "Snap sideways off the locking line on the chime telegraph.",
                    PlanetaryMonsterSkillUxArchetype.MobiusGazeLoop, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.2f,
                    1.15f, 11.5f, 17.0f, 1.48f, 0f, false, "#6CE5FF", "#C4B5FD"),
                BuildSkill("pm_orbe_mobius", 2, "Convergência de Möbius", "Mobius Singularity Pull",
                    "Torce o anel em vórtice gravitacional puxando alvos para estase fria.",
                    "Twists its figure-eight loop into a vortex locking foes in stasis.",
                    "Escape para além do halo azul assim que a pupila dilatar.",
                    "Dash cleanly past the blue halo the instant the pupil dilates.",
                    PlanetaryMonsterSkillUxArchetype.MobiusGazeLoop, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.6f,
                    1.90f, 18.5f, 15.5f, 2.85f, 0f, true, "#6CE5FF", "#C4B5FD")
            );

            // 20. pm_arco_ciclope (Normal, 33-36, Grounded, 2.95m, Mist, ArchStriderGlare)
            RegisterSpecies(
                id: "pm_arco_ciclope", mapId: map, planetId: planet,
                namePt: "Arco-Ciclope Errante", nameEn: "Arch-Strider Cyclops",
                titlePt: "PASSO DE ABÓBADA", titleEn: "VAULTED STRIDER",
                habPt: "Caminha sobre quatro pernas esguias erguendo um olho violeta sob cúpula pálida.",
                habEn: "Strides on four tall clawed stilts bearing a lone violet eye under a pale arch.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 33, maxLv: 36, scale: 2.95f, hitR: 1.45f, sepR: 3.8f,
                aggroR: 21f, prefR: 9.6f,
                hp: 1980f, ward: 600f, atk: 74f, sp: 100f, def: 36f, speed: 5.5f, turnRate: 4.5f,
                xp: 525, jp: 202, sov: 378,
                priHex: "#A78BFA", secHex: "#E0E7FF", sigil: SigilMist, orbital: false,
                BuildSkill("pm_arco_ciclope", 0, "Olhar da Abóbada Violeta", "Vaulted Violet Glare",
                    "Focaliza o único olho disparando feixes curtos que cegam o alvo.",
                    "Focuses its single dome eye in quick violet beams that blind.",
                    "Gire para fora do arco frontal enquanto a pálpebra recua.",
                    "Sidestep off the frontal arch line as the eyelid draws back.",
                    PlanetaryMonsterSkillUxArchetype.ArchStriderGlare, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 4.5f,
                    1.10f, 8.5f, 15.5f, 1.38f, 0f, false, "#A78BFA", "#E0E7FF"),
                BuildSkill("pm_arco_ciclope", 1, "Passada em Lança", "Stilt-Lance Stride",
                    "Avança rapidamente com as pernas dianteiras travando o avanço inimigo.",
                    "Lunges smoothly on tall front stilts pinning enemy footing.",
                    "Esquive na diagonal ao notar a cúpula inclinar para frente.",
                    "Dodge diagonally as the fleshy dome pitches forward.",
                    PlanetaryMonsterSkillUxArchetype.ArchStriderGlare, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Immobilize, 2.8f,
                    1.00f, 10.0f, 12.5f, 1.35f, 0f, false, "#A78BFA", "#E0E7FF"),
                BuildSkill("pm_arco_ciclope", 2, "Bruma do Arco Suspenso", "Suspended Arch Mist",
                    "Descarrega um cone amplo de névoa violeta que entorpece reflexos.",
                    "Releases a wide veil of pale violet mist dulling every reflex.",
                    "Flanqueie pelas pernas traseiras antes da exalação máxima.",
                    "Slip past its rear stilts before the mist cone reaches full arc.",
                    PlanetaryMonsterSkillUxArchetype.ArchStriderGlare, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Sleep, 2.8f,
                    1.60f, 16.0f, 11.5f, 2.30f, 0f, true, "#A78BFA", "#E0E7FF")
            );

            // 21. pm_polipo_acustico (Normal, 34-37, Hovering 0.55m, 2.65m, Psychic, AcousticDishPulse, orbital hook)
            RegisterSpecies(
                id: "pm_polipo_acustico", mapId: map, planetId: planet,
                namePt: "Pólipo Acústico de Pérola", nameEn: "Acoustic Pearl Polyp",
                titlePt: "ANTENA DE CONCHA", titleEn: "CONCH RESONATOR",
                habPt: "Paira sobre o Distrito do Loop 11:00 emitindo pulsos sonoros pela concha parabólica.",
                habEn: "Hovers over the 11:00 Loop District beaming soundwaves from its conch dish.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.55f,
                minLv: 34, maxLv: 37, scale: 2.65f, hitR: 1.50f, sepR: 3.8f,
                aggroR: 22f, prefR: 11.8f,
                hp: 1920f, ward: 720f, atk: 68f, sp: 108f, def: 35f, speed: 4.8f, turnRate: 4.4f,
                xp: 555, jp: 215, sov: 400,
                priHex: "#7CF7FF", secHex: "#E8F1F5", sigil: SigilPsychic, orbital: true,
                BuildSkill("pm_polipo_acustico", 0, "Pulso Parabólico de Eco", "Parabolic Echo Pulse",
                    "Dispara um cone sônico da cabeça parabólica que silencia canalizações.",
                    "Projects a focused sonic cone from its dish silencing casters.",
                    "Fique fora do eixo da concha ao ver os tentáculos esticarem.",
                    "Clear the dish centerline when its six tentacles stretch taut.",
                    PlanetaryMonsterSkillUxArchetype.AcousticDishPulse, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.0f,
                    1.10f, 8.5f, 13.5f, 1.38f, 0f, false, "#7CF7FF", "#E8F1F5"),
                BuildSkill("pm_polipo_acustico", 1, "Câmara de Ressonância Pálida", "Pale Resonance Ring",
                    "Cria um anel acústico no piso que vibra e trava a coordenação motora.",
                    "Projects a humming acoustic circle that disrupts coordination.",
                    "Saia da marca perolada antes da terceira vibração.",
                    "Exit the pearlescent floor circle before the third harmonic ring.",
                    PlanetaryMonsterSkillUxArchetype.AcousticDishPulse, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 3.2f,
                    1.15f, 11.0f, 14.5f, 1.30f, 0f, false, "#7CF7FF", "#E8F1F5"),
                BuildSkill("pm_polipo_acustico", 2, "Sinfonia da Concha Aberta", "Open Conch Symphony",
                    "Emite salva harmônica em 360 graus que desacelera e expõe fraquezas.",
                    "Broadcasts a full-circle harmonic blast slowing foes with Omen.",
                    "Corra para longe ao ouvir a frequência aguda subir no prato.",
                    "Back clear quickly as the dish pitch climbs to a shrill ring.",
                    PlanetaryMonsterSkillUxArchetype.AcousticDishPulse, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.5f,
                    1.65f, 16.0f, 13.0f, 2.38f, 0f, true, "#7CF7FF", "#E8F1F5")
            );

            // 22. pm_farol_abissal (Normal, 35-38, Grounded, 2.9m, Mist, AbyssalBeaconFlare)
            RegisterSpecies(
                id: "pm_farol_abissal", mapId: map, planetId: planet,
                namePt: "Farol Abissal de Névoa", nameEn: "Abyssal Lantern Spire",
                titlePt: "LUZ DO NAUFRÁGIO", titleEn: "BEACON SENTINEL",
                habPt: "Erguido sobre quatro raízes espraiadas nos Jardins de Hologramas com lanterna viva.",
                habEn: "Balances on four splayed roots in Hologram Gardens beneath a living dome lamp.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 35, maxLv: 38, scale: 2.9f, hitR: 1.55f, sepR: 3.8f,
                aggroR: 22f, prefR: 10.8f,
                hp: 2100f, ward: 740f, atk: 70f, sp: 110f, def: 38f, speed: 3.9f, turnRate: 3.7f,
                xp: 575, jp: 222, sov: 412,
                priHex: "#6EE7B7", secHex: "#93C5FD", sigil: SigilMist, orbital: false,
                BuildSkill("pm_farol_abissal", 0, "Sinalizador de Fogo Fátuo", "Will-o-Wisp Flare",
                    "Dispara orbes verde-azulados do anel de olhos que ofuscam e queimam.",
                    "Fires sea-green beacon orbs from its eye ring blinding targets.",
                    "Quebre a linha usando deslocamento lateral constante.",
                    "Break tracking with steady lateral movement between flares.",
                    PlanetaryMonsterSkillUxArchetype.AbyssalBeaconFlare, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 4.5f,
                    1.05f, 8.5f, 15.5f, 1.35f, 0f, false, "#6EE7B7", "#93C5FD"),
                BuildSkill("pm_farol_abissal", 1, "Cúpula de Luz Conservadora", "Lantern Sanctuary Ward",
                    "Intensifica a lanterna superior formando égide mágica e regeneração.",
                    "Brightens its dome lantern to project a restorative arcane ward.",
                    "Interrompa ou concentre golpes enquanto a cúpula estiver fixa.",
                    "Concentrate burst damage while the spire remains planted.",
                    PlanetaryMonsterSkillUxArchetype.AbyssalBeaconFlare, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 5.5f,
                    1.00f, 13.5f, 16.0f, 0.0f, 0.36f, false, "#6EE7B7", "#93C5FD"),
                BuildSkill("pm_farol_abissal", 2, "Clarão do Farol Submerso", "Submerged Beacon Flare",
                    "Explode toda a energia da lanterna em feixes múltiplos de luz cortante.",
                    "Detonates the lantern dome in piercing multi-lane beacon beams.",
                    "Esconda-se nos ângulos escuros entre os feixes azulados.",
                    "Tuck into the unlit lanes between the rotating blue beams.",
                    PlanetaryMonsterSkillUxArchetype.AbyssalBeaconFlare, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 5.0f,
                    1.65f, 16.5f, 16.5f, 2.40f, 0f, true, "#6EE7B7", "#93C5FD")
            );

            // 23. pm_carapaca_prismatica (Normal, 35-38, Grounded, 2.7m, Crystal, PrismBackQuake)
            RegisterSpecies(
                id: "pm_carapaca_prismatica", mapId: map, planetId: planet,
                namePt: "Carapaça Prismática de Ciano", nameEn: "Prismatic Dome Tortoise",
                titlePt: "BASTIÃO DE GEMAS", titleEn: "GEMSTONE BULWARK",
                habPt: "Avança firmemente pelos anéis externos carregando gemas ciano de alta energia.",
                habEn: "Marches steadily across outer rings carrying glowing cyan prism domes.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 35, maxLv: 38, scale: 2.7f, hitR: 1.55f, sepR: 3.8f,
                aggroR: 19f, prefR: 4.5f,
                hp: 2240f, ward: 800f, atk: 80f, sp: 98f, def: 48f, speed: 3.9f, turnRate: 3.5f,
                xp: 590, jp: 228, sov: 425,
                priHex: "#38BDF8", secHex: "#C084FC", sigil: SigilCrystal, orbital: false,
                BuildSkill("pm_carapaca_prismatica", 0, "Muralha de Gemas Ciano", "Cyan Gem Rampart",
                    "Energiza as gemas dorsais levantando escudo mágico quase impenetrável.",
                    "Energizes its dorsal cyan gems to erect a thick arcane shell.",
                    "Aguarde o pulso apagar ou use ataque quebra-guarda.",
                    "Wait out the glow or break the shield with heavy stagger skills.",
                    PlanetaryMonsterSkillUxArchetype.PrismBackQuake, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 5.5f,
                    1.00f, 12.5f, 15.0f, 0.0f, 0.38f, false, "#38BDF8", "#C084FC"),
                BuildSkill("pm_carapaca_prismatica", 1, "Abalo de Cristal Facetado", "Faceted Crystal Rush",
                    "Impulsiona as patas em investida curta que lentifica quem estiver à frente.",
                    "Drives forward on heavy pillar legs shaking nearby footing.",
                    "Contorne pelos flancos quando a cabeça retrair no casco.",
                    "Circle its flank when the heavy head retracts into the shell.",
                    PlanetaryMonsterSkillUxArchetype.PrismBackQuake, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Attack, StatusEffectType.Slow, 4.5f,
                    1.05f, 9.0f, 11.5f, 1.48f, 0f, false, "#38BDF8", "#C084FC"),
                BuildSkill("pm_carapaca_prismatica", 2, "Terremoto do Prisma Dorsal", "Prism-Back Quake",
                    "Bate o corpo inteiro contra o deck lançando onda sísmica que petrifica.",
                    "Crashes down slamming crystalline tremors that briefly petrify.",
                    "Afaste-se para além de 10m quando as gemas mudarem para violeta.",
                    "Step past 10m as the dome gems shift from cyan to violet.",
                    PlanetaryMonsterSkillUxArchetype.PrismBackQuake, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.5f,
                    1.70f, 16.5f, 11.0f, 2.45f, 0f, true, "#38BDF8", "#C084FC")
            );

            // 24. pm_sentinela_plasma (Apex, 41-43, Hovering 0.65m, 4.15m, Crystal, PlasmaCrownNova, orbital hook)
            RegisterApexSpecies(
                id: "pm_sentinela_plasma", mapId: map, planetId: planet,
                namePt: "Sentinela de Plasma e Obsidiana", nameEn: "Obsidian Plasma Sentinel",
                titlePt: "COROA DE PLASMA", titleEn: "PLASMA CROWN",
                habPt: "Monarca espectral de obsidiana com orbe de plasma flutuando entre os chifres reais.",
                habEn: "Obsidian spire sovereign levitating a live plasma orb between twin crown horns.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.65f,
                minLv: 41, maxLv: 43, scale: 4.15f, hitR: 2.50f, sepR: 6.0f,
                aggroR: 31f, prefR: 14.5f,
                hp: 8200f, ward: 2900f, atk: 144f, sp: 205f, def: 66f, speed: 5.0f, turnRate: 3.1f,
                xp: 2850, jp: 1020, sov: 2280,
                priHex: "#5CE1FF", secHex: "#FF66D9", sigil: SigilCrystal, orbital: true,
                BuildSkill("pm_sentinela_plasma", 0, "Lanças do Orbe Soberano", "Sovereign Orb Lances",
                    "O orbe suspenso na coroa projeta seis feixes cruzados de plasma puro.",
                    "Its floating crown orb fans six crossing lances of pure plasma.",
                    "Acompanhe o ângulo de rotação permanecendo entre os feixes.",
                    "Rotate steadily inside the safe pocket between crossing beams.",
                    PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.40f, 10.0f, 20.5f, 1.95f, 0f, false, "#5CE1FF", "#FF66D9"),
                BuildSkill("pm_sentinela_plasma", 1, "Bastião de Runas de Obsidiana", "Obsidian Rune Aegis",
                    "Acende as runas dorsais fechando uma barreira refletora de alta carga.",
                    "Ignites spine runes to forge a high-capacity reflective ward.",
                    "Economize skills de explosão para quando as runas apagarem.",
                    "Save burst skills until the glowing spine runes dim down.",
                    PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 6.0f,
                    1.20f, 16.5f, 21.0f, 0.0f, 0.44f, false, "#5CE1FF", "#FF66D9"),
                BuildSkill("pm_sentinela_plasma", 2, "Supernova da Coroa de Plasma", "Plasma Crown Supernova",
                    "Reúne gravidade psíquica ao redor da coroa e explode em estase total.",
                    "Gathers gravity around the plasma orb before erupting in stasis.",
                    "Corra para a borda externa do sigilo cristalino ao sinal final.",
                    "Sprint outside the crystal sigil ring before final collapse.",
                    PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 3.0f,
                    2.25f, 22.5f, 19.0f, 3.45f, 0f, false, "#5CE1FF", "#FF66D9"),
                BuildSkill("pm_sentinela_plasma", 3, "Âncoras de Obsidiana Carregada", "Charged Obsidian Anchors",
                    "Lança pilares magnéticos no solo que imobilizam quem cruzar a linha ciano.",
                    "Drops charged obsidian stakes pinning anyone caught inside the ring.",
                    "Desloque-se para fora do hexágono assim que as runas acenderem rosa.",
                    "Step clear of the glowing border as the stakes flash magenta.",
                    PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Immobilize, 3.5f,
                    1.25f, 13.0f, 21.5f, 1.88f, 0f, false, "#5CE1FF", "#FF66D9"),
                BuildSkill("pm_sentinela_plasma", 4, "Chuva do Diadema Espectral", "Spectral Diadem Barrage",
                    "Dispara uma salva radial de agulhas de plasma que aplicam Presságio.",
                    "Fires a sweeping volley of spectral plasma darts marking Omen.",
                    "Circule em raio largo enquanto os chifres giram acima da coroa.",
                    "Orbit at wide range while the twin crown horns spin plasma arcs.",
                    PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 6.0f,
                    1.35f, 15.0f, 22.0f, 2.08f, 0f, false, "#5CE1FF", "#FF66D9"),
                BuildSkill("pm_sentinela_plasma", 5, "Eclipse da Coroa Soberana", "Sovereign Crown Eclipse",
                    "Emite ondas expansivas alternadas entre anel interno e externo (88% do HP máx.).",
                    "Emits alternating inner-outer expanding shock rings (88% MaxHP threat).",
                    "Atravesse o anel assim que a borda interna apagar para evitar a onda.",
                    "Step inside the spent inner ring as each shock wave expands outward.",
                    PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.8f,
                    2.55f, 26.0f, 22.5f, 3.78f, 0f, true, "#5CE1FF", "#FF66D9")
            );

            // 25. pm_mente_multiocular (Elite, 39-42, Hovering 0.40m, 3.35m, Psychic, MultiOcularPsiWave, orbital hook)
            RegisterSpecies(
                id: "pm_mente_multiocular", mapId: map, planetId: planet,
                namePt: "Mente Multiocular Áurea", nameEn: "Golden Multi-Ocular Mind",
                titlePt: "ORÁCULO PSÍQUICO", titleEn: "PSYCHIC ORACLE",
                habPt: "Entidade cerebral levitante com seis olhos dourados que vigia o Arquivo de Servidores.",
                habEn: "Hovering brain-lobed horror bearing six golden eyes watching the Server Archive.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.40f,
                minLv: 39, maxLv: 42, scale: 3.35f, hitR: 2.00f, sepR: 4.8f,
                aggroR: 27f, prefR: 13.8f,
                hp: 4240f, ward: 1560f, atk: 104f, sp: 164f, def: 48f, speed: 4.7f, turnRate: 3.6f,
                xp: 1390, jp: 530, sov: 1020,
                priHex: "#FACC15", secHex: "#E879F9", sigil: SigilPsychic, orbital: true,
                BuildSkill("pm_mente_multiocular", 0, "Onda Sináptica Dourada", "Golden Synaptic Wave",
                    "Os lobos pulsam disparando orbes dourados teleguiados que confundem.",
                    "Pulsing brain lobes send homing golden psi orbs that confuse.",
                    "Quebre a perseguição mudando de direção em ângulo reto.",
                    "Snap ninety degrees sideways to dodge the homing psi orbs.",
                    PlanetaryMonsterSkillUxArchetype.MultiOcularPsiWave, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.5f,
                    1.15f, 9.0f, 18.0f, 1.65f, 0f, false, "#FACC15", "#E879F9"),
                BuildSkill("pm_mente_multiocular", 1, "Campo de Sentença Psíquica", "Psychic Doom Field",
                    "Projeta uma malha magenta sob o alvo que reduz defesas e marca Sentença.",
                    "Projects a pulsing magenta psi tile inflicting Doom vulnerability.",
                    "Saia da marca luminosa antes que os seis olhos travem em ouro.",
                    "Exit the glowing tile before all six golden eyes lock on.",
                    PlanetaryMonsterSkillUxArchetype.MultiOcularPsiWave, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Doom, 8.0f,
                    1.25f, 13.0f, 17.0f, 1.50f, 0f, false, "#FACC15", "#E879F9"),
                BuildSkill("pm_mente_multiocular", 2, "Maremoto dos Seis Olhos", "Six-Eye Psi Cataclysm",
                    "Sincroniza os seis olhos numa explosão cerebral radial de estase e dano.",
                    "Synchronizes all six eyes in a massive radial psi-stasis blast.",
                    "Recue além de 13m quando os lobos dorsais incharem em uníssono.",
                    "Clear past 13m as the brain lobes swell and blaze gold.",
                    PlanetaryMonsterSkillUxArchetype.MultiOcularPsiWave, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.5f,
                    2.00f, 19.0f, 15.5f, 3.00f, 0f, true, "#FACC15", "#E879F9")
            );
        }

        private static void RegisterMiragemDeVidroSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.MiragemDeVidro;
            const string planet = "planet_duna";

            // 1. pm_tripode_espelho_silica (Normal, 46-50, Grounded, 2.75m, Mirage, SilicaMirrorTripod)
            RegisterSpecies(
                id: "pm_tripode_espelho_silica", mapId: map, planetId: planet,
                namePt: "Trípode-Espelho de Sílica", nameEn: "Silica Mirror Tripod",
                titlePt: "LENTE DO DESERTO", titleEn: "DESERT LENS",
                habPt: "Percorre as Dunas de Vidro Liquefeito refletindo rajadas solares com seu olho central.",
                habEn: "Strides across Liquefied Glass Dunes reflecting solar bursts through its central mirror eye.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 46, maxLv: 50, scale: 2.75f, hitR: 1.50f, sepR: 3.9f,
                aggroR: 22f, prefR: 10.6f,
                hp: 3100f, ward: 960f, atk: 102f, sp: 136f, def: 50f, speed: 5.0f, turnRate: 4.5f,
                xp: 760, jp: 290, sov: 560,
                priHex: "#F4C97A", secHex: "#5EF0E8", sigil: SigilMirage, orbital: false,
                BuildSkill("pm_tripode_espelho_silica", 0, "Reflexo de Sílica", "Silica Glare",
                    "Concentra luz solar no espelho central disparando feixes refratados que cegam.",
                    "Focuses sunlight inside its mirror eye to fire blinding refracted beams.",
                    "Desloque-se para os flancos antes que o disco dourado trave o ângulo.",
                    "Strafe off the frontal axis before the gilded disc locks onto you.",
                    PlanetaryMonsterSkillUxArchetype.SilicaMirrorTripod, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 4.5f,
                    1.15f, 8.5f, 16.0f, 1.48f, 0f, false, "#F4C97A", "#5EF0E8"),
                BuildSkill("pm_tripode_espelho_silica", 1, "Cúpula de Vidro Temperado", "Tempered Glass Ward",
                    "Alinha as três hastes espelhadas criando uma película refletora de dano.",
                    "Aligns its three mirrored struts to project a reflective glass barrier.",
                    "Segure habilidades pesadas até a refração ciano dissipar.",
                    "Hold burst skills until the cyan refractive sheen fades.",
                    PlanetaryMonsterSkillUxArchetype.SilicaMirrorTripod, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 5.0f,
                    1.00f, 13.5f, 16.5f, 0.0f, 0.36f, false, "#F4C97A", "#5EF0E8"),
                BuildSkill("pm_tripode_espelho_silica", 2, "Convergência Solar da Duna", "Dune Solar Convergence",
                    "Aquece o solo sob a lente detonando um anel de sílica derretida.",
                    "Superheats the sand beneath its lens, erupting a molten silica ring.",
                    "Afaste-se da marca dourada antes que a lente incline para baixo.",
                    "Step clear of the gilded ground ring before the lens tilts down.",
                    PlanetaryMonsterSkillUxArchetype.SilicaMirrorTripod, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 5.5f,
                    1.70f, 16.5f, 11.5f, 2.55f, 0f, true, "#F4C97A", "#5EF0E8")
            );

            // 2. pm_balanca_calice_oraculo (Elite, 55-59, Hovering 0.45m, 3.25m, Mirage, OracleChaliceScale, orbital hook)
            RegisterSpecies(
                id: "pm_balanca_calice_oraculo", mapId: map, planetId: planet,
                namePt: "Balança-Cálice do Oráculo", nameEn: "Oracle Chalice Scale",
                titlePt: "PESO DO DESTINO", titleEn: "WEIGHT OF FATE",
                habPt: "Levita sobre o Claustro Branco e o Tabuleiro Monumental pesando ecos mentais em dois cálices.",
                habEn: "Hovers over the White Cloister and Oracle Chessboard weighing echoes in twin chalices.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.45f,
                minLv: 55, maxLv: 59, scale: 3.25f, hitR: 1.95f, sepR: 4.9f,
                aggroR: 26f, prefR: 13.0f,
                hp: 6400f, ward: 2250f, atk: 148f, sp: 210f, def: 68f, speed: 4.8f, turnRate: 3.8f,
                xp: 1880, jp: 710, sov: 1420,
                priHex: "#49E8E0", secHex: "#E8B95D", sigil: SigilMirage, orbital: true,
                BuildSkill("pm_balanca_calice_oraculo", 0, "Orbes da Sentença Dupla", "Twin Fate Orbs",
                    "Os dois cálices arremessam esferas gêmeas que confundem a percepção tática.",
                    "Both chalices hurl twin glowing spheres that scramble tactical focus.",
                    "Alterne a direção de corrida ao ouvir o tinido metálico dos pratos.",
                    "Cut sharply sideways when the brass chalices chime in sequence.",
                    PlanetaryMonsterSkillUxArchetype.OracleChaliceScale, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.5f,
                    1.20f, 9.0f, 18.0f, 1.68f, 0f, false, "#49E8E0", "#E8B95D"),
                BuildSkill("pm_balanca_calice_oraculo", 1, "Balanço do Silêncio", "Scale of Silence",
                    "Inclina o cálice turquesa projetando uma poça psíquica que cala feitiços.",
                    "Tilts the turquoise basin to spill a psychic pool that silences casters.",
                    "Reposicione o combate para fora da zona turquesa imediatamente.",
                    "Kite the scale cleanly out of the glowing turquoise pool.",
                    PlanetaryMonsterSkillUxArchetype.OracleChaliceScale, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.8f,
                    1.25f, 12.5f, 17.0f, 1.56f, 0f, false, "#49E8E0", "#E8B95D"),
                BuildSkill("pm_balanca_calice_oraculo", 2, "Juízo do Pêndulo Vítreo", "Glass Pendulum Judgment",
                    "Sincroniza os dois orbes num vórtice causal que arrasta alvos para estase.",
                    "Locks both orbs into a causal vortex drawing targets into stasis.",
                    "Corra para além da borda externa do sigilo antes do equilíbrio final.",
                    "Sprint outside the sigil rim before the twin scales snap level.",
                    PlanetaryMonsterSkillUxArchetype.OracleChaliceScale, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.6f,
                    2.00f, 19.0f, 16.0f, 3.05f, 0f, true, "#49E8E0", "#E8B95D")
            );

            // 3. pm_peao_litoide_orbita_ocular (Normal, 50-54, Grounded, 2.65m, Mirage, OcularLithPawn)
            RegisterSpecies(
                id: "pm_peao_litoide_orbita_ocular", mapId: map, planetId: planet,
                namePt: "Peão Litoide de Órbita Ocular", nameEn: "Ocular-Orbit Lith Pawn",
                titlePt: "PEÇA VIGILANTE", titleEn: "WATCHFUL PIECE",
                habPt: "Vigia os quadrantes externos do Tabuleiro do Oráculo cercado por cinco olhos orbitais.",
                habEn: "Patrols outer tiles of the Oracle Chessboard ringed by five orbiting stone eyes.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 50, maxLv: 54, scale: 2.65f, hitR: 1.48f, sepR: 3.9f,
                aggroR: 21f, prefR: 4.8f,
                hp: 3480f, ward: 1120f, atk: 110f, sp: 148f, def: 54f, speed: 5.2f, turnRate: 4.6f,
                xp: 860, jp: 325, sov: 630,
                priHex: "#C9D8E8", secHex: "#9F7AEA", sigil: SigilMirage, orbital: false,
                BuildSkill("pm_peao_litoide_orbita_ocular", 0, "Avanço de Casa Branca", "White-Square Advance",
                    "Dispara em linha reta como uma peça de xadrez abalando o equilíbrio.",
                    "Lunges down a rigid chess lane jarring anyone caught ahead.",
                    "Saia da coluna frontal assim que os olhos alinharem na vertical.",
                    "Sidestep off the forward file once all five eyes align vertically.",
                    PlanetaryMonsterSkillUxArchetype.OcularLithPawn, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Disable, 3.0f,
                    1.00f, 8.5f, 13.0f, 1.52f, 0f, false, "#C9D8E8", "#9F7AEA"),
                BuildSkill("pm_peao_litoide_orbita_ocular", 1, "Sentinela dos Cinco Olhos", "Five-Eye Orbit Guard",
                    "Acelera o anel ocular em torno do torso erguendo égide rúnica sólida.",
                    "Spins its five orbiting eyes to weave a sturdy runic shell ward.",
                    "Aplique golpes contínuos para romper a camada de pedra luminosa.",
                    "Maintain steady pressure to crack the shimmering runic shell.",
                    PlanetaryMonsterSkillUxArchetype.OcularLithPawn, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 5.2f,
                    1.00f, 13.0f, 14.5f, 0.0f, 0.36f, false, "#C9D8E8", "#9F7AEA"),
                BuildSkill("pm_peao_litoide_orbita_ocular", 2, "Xeque da Órbita Ocular", "Ocular Orbit Check",
                    "Os cinco olhos disparam feixes violeta convergentes marcando Presságio.",
                    "All five eyes unleash converging violet beams marking Omen.",
                    "Acompanhe o sentido horário entre os intervalos do anel.",
                    "Rotate clockwise inside the narrow gap between eye beams.",
                    PlanetaryMonsterSkillUxArchetype.OcularLithPawn, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.5f,
                    1.65f, 16.0f, 14.5f, 2.55f, 0f, true, "#C9D8E8", "#9F7AEA")
            );

            // 4. pm_fole_duna_vidro_sussurrante (Apex, 60-64, Grounded, 4.10m, Mirage, WhisperGlassBellows)
            RegisterApexSpecies(
                id: "pm_fole_duna_vidro_sussurrante", mapId: map, planetId: planet,
                namePt: "Fole-Duna de Vidro Sussurrante", nameEn: "Whispering Glass-Dune Bellows",
                titlePt: "ÓRGÃO DAS MIRAGENS", titleEn: "MIRAGE ORGAN",
                habPt: "Colosso tubular das Agulhas de Quartzo que inspira tempestades de areia vitrificada.",
                habEn: "Tubular colossus roaming the Quartz Needles breathing vitrified sandstorms.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 60, maxLv: 64, scale: 4.10f, hitR: 2.50f, sepR: 6.0f,
                aggroR: 30f, prefR: 12.2f,
                hp: 13200f, ward: 4400f, atk: 204f, sp: 285f, def: 88f, speed: 4.4f, turnRate: 2.9f,
                xp: 4200, jp: 1520, sov: 3450,
                priHex: "#F2B86B", secHex: "#4CF2F2", sigil: SigilMirage, orbital: false,
                BuildSkill("pm_fole_duna_vidro_sussurrante", 0, "Sopro das Três Flautas", "Three-Pipe Sand Breath",
                    "Comprime o fole dorsal lançando um cone abrasivo de cacos de quartzo.",
                    "Compresses its bellows rings to vent a scouring quartz-sand cone.",
                    "Corra para o flanco oposto quando os tubos dorsais apitarem.",
                    "Circle to the rear flank when the dorsal pipes hiss loudly.",
                    PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 5.5f,
                    1.35f, 10.0f, 16.5f, 1.92f, 0f, false, "#F2B86B", "#4CF2F2"),
                BuildSkill("pm_fole_duna_vidro_sussurrante", 1, "Câmara de Pressão Cristalina", "Crystal Pressure Aegis",
                    "Infla os quatro anéis do fole com pressão áurea erguendo escudo maciço.",
                    "Inflates all four bellows rings to harden a pressurized golden ward.",
                    "Economize ataques de explosão até o vapor escapar pelas válvulas.",
                    "Save burst damage until the gold mist vents out of the pipes.",
                    PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Protect, 6.0f,
                    1.20f, 16.5f, 18.0f, 0.0f, 0.42f, false, "#F2B86B", "#4CF2F2"),
                BuildSkill("pm_fole_duna_vidro_sussurrante", 2, "Réquiem do Vidro Sussurrante", "Whispering Glass Requiem",
                    "Puxa o ar em vórtice ensurdecedor e explode ondas de cristal petrificantes.",
                    "Draws air into a roaring vortex before blasting petrifying glass rings.",
                    "Dispare para fora da borda externa antes do terceiro acorde.",
                    "Sprint cleanly past the outer ring before the third pipe chord.",
                    PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.8f,
                    2.20f, 22.0f, 17.5f, 3.35f, 0f, false, "#F2B86B", "#4CF2F2"),
                BuildSkill("pm_fole_duna_vidro_sussurrante", 3, "Rajada de Cacos Cantantes", "Singing Shard Volley",
                    "Dispara feixes de vidro fino em leque agudo que retardam o movimento.",
                    "Fires a razor fan of singing glass shards slowing hit targets.",
                    "Alterne passos laterais entre os assobios curtos dos tubos.",
                    "Strafe between short whistling bursts from the upper pipes.",
                    PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 5.0f,
                    1.25f, 12.5f, 18.5f, 1.86f, 0f, false, "#F2B86B", "#4CF2F2"),
                BuildSkill("pm_fole_duna_vidro_sussurrante", 4, "Ressonância das Agulhas de Quartzo", "Quartz Needle Resonance",
                    "Faz vibrar agulhas de vidro sob o piso silenciando conjurações na área.",
                    "Vibrates subterranean quartz needles silencing casters inside.",
                    "Saia da zona turquesa assim que o eco agudo começar a subir.",
                    "Leave the turquoise ring as soon as the harmonic chime rises.",
                    PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.5f,
                    1.35f, 15.0f, 18.0f, 2.05f, 0f, false, "#F2B86B", "#4CF2F2"),
                BuildSkill("pm_fole_duna_vidro_sussurrante", 5, "Crescendo das Dunas de Vidro", "Glass-Dune Crescendo",
                    "Varre a arena em tempestade vitrificada com oásis seguros (82% do HP máx.).",
                    "Sweeps the arena in glassstorm fury around safe oasis pockets (82% MaxHP threat).",
                    "Corra para dentro de um círculo verde-miragem antes do acorde final.",
                    "Reach a safe green mirage pocket before the final organ chord.",
                    PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.8f,
                    2.50f, 25.5f, 21.0f, 3.72f, 0f, true, "#F2B86B", "#4CF2F2")
            );
        }

        private static void RegisterSelvaVyrSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.SelvaVyr;
            const string planet = "planet_vyr";

            // 5. pm_bexiga_torre_esporos (Normal, 65-68, Grounded, 2.85m, Jungle, SporeTowerBladder)
            RegisterSpecies(
                id: "pm_bexiga_torre_esporos", mapId: map, planetId: planet,
                namePt: "Bexiga-Torre de Esporos", nameEn: "Spore-Tower Bladder",
                titlePt: "CHAMINÉ TÓXICA", titleEn: "TOXIC CHIMNEY",
                habPt: "Avança pelo Manguezal Ácido bombeando esporos esmeralda por três bolsas laterais.",
                habEn: "Trudges across the Acid Mangrove pumping emerald spores from three swollen bladders.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 65, maxLv: 68, scale: 2.85f, hitR: 1.55f, sepR: 4.0f,
                aggroR: 22f, prefR: 10.5f,
                hp: 4650f, ward: 1450f, atk: 138f, sp: 186f, def: 68f, speed: 4.3f, turnRate: 3.9f,
                xp: 1180, jp: 445, sov: 880,
                priHex: "#39E58C", secHex: "#A8F04A", sigil: SigilJungle, orbital: false,
                BuildSkill("pm_bexiga_torre_esporos", 0, "Jorro de Esporos Esmeralda", "Emerald Spore Jet",
                    "Dispara glóbulos ácidos das bolsas laterais que envenenam ao estourar.",
                    "Lobs acidic globules from its side bladders that burst into poison.",
                    "Afaste-se da trajetória alta quando as bolsas inflarem.",
                    "Strafe aside as the three green bladders swell outward.",
                    PlanetaryMonsterSkillUxArchetype.SporeTowerBladder, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Poison, 5.5f,
                    1.15f, 8.5f, 15.5f, 1.48f, 0f, false, "#39E58C", "#A8F04A"),
                BuildSkill("pm_bexiga_torre_esporos", 1, "Poça de Fermentação Ácida", "Acid Fermentation Pool",
                    "Despeja néctar borbulhante no piso criando uma área corrosiva contínua.",
                    "Pours bubbling sap onto the ground leaving a persistent toxic pool.",
                    "Mova a luta para terreno seco longe da mancha verde-limão.",
                    "Pull the fight onto clean ground away from the lime-green pool.",
                    PlanetaryMonsterSkillUxArchetype.SporeTowerBladder, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.5f,
                    1.20f, 12.0f, 15.0f, 1.42f, 0f, false, "#39E58C", "#A8F04A"),
                BuildSkill("pm_bexiga_torre_esporos", 2, "Ruptura da Coroa de Esporos", "Spore Crown Rupture",
                    "Explode toda a pressão da torre central numa onda radial venenosa.",
                    "Vents the entire tower core into an expanding toxic shockwave.",
                    "Recue além de 11m quando a coroa superior abrir totalmente.",
                    "Clear past 11m as the upper crown flaps flare open.",
                    PlanetaryMonsterSkillUxArchetype.SporeTowerBladder, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Poison, 6.5f,
                    1.75f, 16.5f, 12.0f, 2.65f, 0f, true, "#39E58C", "#A8F04A")
            );

            // 6. pm_favo_cesto_ambulante (Normal, 66-69, Grounded, 2.75m, Jungle, WalkingHiveBasket)
            RegisterSpecies(
                id: "pm_favo_cesto_ambulante", mapId: map, planetId: planet,
                namePt: "Favo-Cesto Ambulante", nameEn: "Walking Hive Basket",
                titlePt: "COLMEIA DE RAÍZES", titleEn: "ROOT HIVE",
                habPt: "Caminha sobre quatro raízes rígidas entre os cogumelos gigantes carregando um favo vivo.",
                habEn: "Marches on four root legs among giant mushrooms carrying a living amber hive.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 66, maxLv: 69, scale: 2.75f, hitR: 1.52f, sepR: 4.0f,
                aggroR: 21f, prefR: 5.2f,
                hp: 4820f, ward: 1520f, atk: 142f, sp: 192f, def: 70f, speed: 4.7f, turnRate: 4.2f,
                xp: 1240, jp: 468, sov: 920,
                priHex: "#E8B948", secHex: "#4BD88A", sigil: SigilJungle, orbital: false,
                BuildSkill("pm_favo_cesto_ambulante", 0, "Enxame de Aguilhões Âmbar", "Amber Stinger Swarm",
                    "Libera uma nuvem de dardos zumbindo que ferem e desaceleram a equipe.",
                    "Releases a buzzing dart cloud that pierces and slows movement.",
                    "Use movimento lateral firme ao ouvir o zumbido subir do cesto.",
                    "Keep strafing cleanly when the basket hum climbs sharply.",
                    PlanetaryMonsterSkillUxArchetype.WalkingHiveBasket, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.5f,
                    1.10f, 8.5f, 15.0f, 1.46f, 0f, false, "#E8B948", "#4BD88A"),
                BuildSkill("pm_favo_cesto_ambulante", 1, "Cera Resiliente da Copa", "Canopy Wax Bastion",
                    "Selos de seiva dourada revestem o favo concedendo regeneração e escudo.",
                    "Golden sap seals the hive walls, raising a regenerating ward.",
                    "Concentre golpes físicos pesados enquanto a cera brilhar.",
                    "Focus heavy physical hits while the amber wax seals glow.",
                    PlanetaryMonsterSkillUxArchetype.WalkingHiveBasket, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 5.5f,
                    1.05f, 13.5f, 15.5f, 0.0f, 0.36f, false, "#E8B948", "#4BD88A"),
                BuildSkill("pm_favo_cesto_ambulante", 2, "Transbordo da Colmeia Viva", "Living Hive Overflow",
                    "Bate as raízes no solo derramando néctar corrosivo em toda a volta.",
                    "Slams its roots down spilling scorching hive nectar all around.",
                    "Afaste-se da borda âmbar antes que as células abram.",
                    "Step past the amber rim before the honeycomb cells burst.",
                    PlanetaryMonsterSkillUxArchetype.WalkingHiveBasket, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Poison, 5.5f,
                    1.70f, 16.5f, 11.0f, 2.58f, 0f, true, "#E8B948", "#4BD88A")
            );

            // 7. pm_sino_raiz_invertido (Elite, 69-72, Grounded, 3.40m, Jungle, InvertedRootBell)
            RegisterSpecies(
                id: "pm_sino_raiz_invertido", mapId: map, planetId: planet,
                namePt: "Sino-Raiz Invertido", nameEn: "Inverted Root Bell",
                titlePt: "BADALO DO PÂNTANO", titleEn: "SWAMP CHIME",
                habPt: "Vigia a Floresta de Cogumelos sob uma dupla campânula vegetal de três olhos brilhantes.",
                habEn: "Watches over the Mushroom Forest beneath twin bell canopies bearing three glowing eyes.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 69, maxLv: 72, scale: 3.40f, hitR: 2.00f, sepR: 5.0f,
                aggroR: 26f, prefR: 12.6f,
                hp: 8850f, ward: 3100f, atk: 196f, sp: 278f, def: 88f, speed: 4.5f, turnRate: 3.5f,
                xp: 2550, jp: 960, sov: 1980,
                priHex: "#55F2C2", secHex: "#D180FF", sigil: SigilJungle, orbital: false,
                BuildSkill("pm_sino_raiz_invertido", 0, "Três Badaladas Oculares", "Three-Eye Bell Toll",
                    "Os três olhos sob o sino disparam feixes simultâneos que silenciam.",
                    "All three canopy eyes project silencing sonic-arcane beams.",
                    "Entre nas brechas laterais quando os olhos piscarem em violeta.",
                    "Slip between the side lanes when the eyes pulse violet.",
                    PlanetaryMonsterSkillUxArchetype.InvertedRootBell, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.5f,
                    1.25f, 9.5f, 18.0f, 1.72f, 0f, false, "#55F2C2", "#D180FF"),
                BuildSkill("pm_sino_raiz_invertido", 1, "Câmara de Névoa Soporífera", "Drowsy Mist Bell",
                    "Espalha névoa floral sob a campânula induzindo sono nos desatentos.",
                    "Drifts pale pollen beneath its bell lulling careless foes asleep.",
                    "Recue antes do sino balançar duas vezes em direção ao solo.",
                    "Back away before the bell dips twice toward the swamp floor.",
                    PlanetaryMonsterSkillUxArchetype.InvertedRootBell, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Sleep, 3.0f,
                    1.25f, 13.0f, 16.5f, 1.54f, 0f, false, "#55F2C2", "#D180FF"),
                BuildSkill("pm_sino_raiz_invertido", 2, "Ressonância das Raízes Ocas", "Hollow-Root Resonance",
                    "Atrai todos os alvos sob a sombra do sino e detona uma onda paralisante.",
                    "Pulls targets under the bell rim before sounding a stunning toll.",
                    "Quebre a linha de sucção recuando além de 11m imediatamente.",
                    "Dash past 11m to break the inward pull before the final toll.",
                    PlanetaryMonsterSkillUxArchetype.InvertedRootBell, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.5f,
                    1.95f, 18.5f, 15.5f, 3.00f, 0f, true, "#55F2C2", "#D180FF")
            );

            // 8. pm_glandula_arco_purificadora (Elite, 71-74, Grounded, 3.45m, Jungle, PurifierArchGland)
            RegisterSpecies(
                id: "pm_glandula_arco_purificadora", mapId: map, planetId: planet,
                namePt: "Glândula-Arco Purificadora", nameEn: "Purifier Arch-Gland",
                titlePt: "ARCO DE SEIVA", titleEn: "SAP ARCHWAY",
                habPt: "Ronda o Berçário Dracônico apoiada em quatro pernas esguias sob um arco dorsal bioluminescente.",
                habEn: "Prowls the Draconic Nursery on four tall legs beneath a glowing arched dorsal gland.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 71, maxLv: 74, scale: 3.45f, hitR: 2.02f, sepR: 5.0f,
                aggroR: 26f, prefR: 11.4f,
                hp: 9250f, ward: 3260f, atk: 204f, sp: 290f, def: 92f, speed: 5.1f, turnRate: 3.9f,
                xp: 2690, jp: 1015, sov: 2090,
                priHex: "#3CE8C6", secHex: "#FFE066", sigil: SigilJungle, orbital: false,
                BuildSkill("pm_glandula_arco_purificadora", 0, "Borrifo de Néctar Férvido", "Boiling Nectar Spray",
                    "Esvazia a glândula dorsal num cone amplo de seiva ácida e escaldante.",
                    "Flushes its arched gland into a wide cone of scalding acid sap.",
                    "Gire rapidamente para trás das patas traseiras durante o preparo.",
                    "Sprint behind the rear stilts as the dorsal arch charges gold.",
                    PlanetaryMonsterSkillUxArchetype.PurifierArchGland, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.20f, 9.5f, 15.0f, 1.74f, 0f, false, "#3CE8C6", "#FFE066"),
                BuildSkill("pm_glandula_arco_purificadora", 1, "Membrana de Seiva Pura", "Pure Sap Membrane",
                    "Recobre o arco com película bioluminescente que protege e regenera.",
                    "Coats its arch in bioluminescent sap to reinforce ward and heal.",
                    "Quebre a postura antes do término do brilho dourado.",
                    "Interrupt or stagger the arch before the golden sheen settles.",
                    PlanetaryMonsterSkillUxArchetype.PurifierArchGland, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 6.0f,
                    1.15f, 14.5f, 16.5f, 0.0f, 0.39f, false, "#3CE8C6", "#FFE066"),
                BuildSkill("pm_glandula_arco_purificadora", 2, "Purga da Copa Bioluminescente", "Bioluminescent Purge",
                    "Arqueia o corpo inteiro lançando uma nova purificadora que marca Presságio.",
                    "Bends its entire arch to unleash a sweeping purge inflicting Omen.",
                    "Afaste-se da zona central antes que a glândula descarregue.",
                    "Exit the glowing central zone before the arch flashes white.",
                    PlanetaryMonsterSkillUxArchetype.PurifierArchGland, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.0f,
                    1.90f, 18.5f, 14.0f, 3.05f, 0f, true, "#3CE8C6", "#FFE066")
            );

            // 9. pm_draga_sanguessuga_raiz (Normal, 67-70, Grounded, 2.75m, Jungle, RootLeechDredger)
            RegisterSpecies(
                id: "pm_draga_sanguessuga_raiz", mapId: map, planetId: planet,
                namePt: "Draga-Sanguessuga de Raiz", nameEn: "Root-Leech Dredger",
                titlePt: "MANDÍBULA DO LODO", titleEn: "MIRE MAW",
                habPt: "Avança rastejando pelas margens ácidas usando mandíbulas abertas para sugar seiva e carne.",
                habEn: "Prowls toxic mudbanks with gaping jaws built to siphon living sap and armor.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 67, maxLv: 70, scale: 2.75f, hitR: 1.55f, sepR: 4.0f,
                aggroR: 22f, prefR: 4.5f,
                hp: 5050f, ward: 1480f, atk: 152f, sp: 196f, def: 72f, speed: 5.3f, turnRate: 4.4f,
                xp: 1290, jp: 485, sov: 955,
                priHex: "#7CE052", secHex: "#D94E67", sigil: SigilJungle, orbital: false,
                BuildSkill("pm_draga_sanguessuga_raiz", 0, "Abocanhada da Draga", "Dredger Jaw Lunge",
                    "Salta com as mandíbulas escancaradas rasgando defesas e imobilizando.",
                    "Lunges with wide gaping jaws that tear armor and pin footing.",
                    "Desvie em diagonal ao notar a cauda contrair para o salto.",
                    "Dodge diagonally as the heavy tail coils back for the lunge.",
                    PlanetaryMonsterSkillUxArchetype.RootLeechDredger, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Immobilize, 3.0f,
                    1.00f, 8.5f, 12.5f, 1.58f, 0f, false, "#7CE052", "#D94E67"),
                BuildSkill("pm_draga_sanguessuga_raiz", 1, "Bile de Raiz Putrefata", "Putrid Root Bile",
                    "Projeta um cone viscoso de seiva podre que envenena continuamente.",
                    "Sprays a thick cone of rotted sap inflicting lingering poison.",
                    "Fique longe do eixo frontal enquanto a boca escancarar.",
                    "Stay clear of the frontal maw cone during wind-up.",
                    PlanetaryMonsterSkillUxArchetype.RootLeechDredger, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Poison, 5.5f,
                    1.15f, 10.5f, 11.5f, 1.48f, 0f, false, "#7CE052", "#D94E67"),
                BuildSkill("pm_draga_sanguessuga_raiz", 2, "Sucção da Fossa Turva", "Mire-Pit Siphon",
                    "Gera um funil de lodo ácido puxando o alvo contra as mandíbulas abertas.",
                    "Generates a churning mire funnel dragging targets toward its maw.",
                    "Corra na direção oposta assim que o lodo girar em espiral.",
                    "Sprint away immediately once the toxic silt begins spiraling.",
                    PlanetaryMonsterSkillUxArchetype.RootLeechDredger, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.5f,
                    1.75f, 16.5f, 12.5f, 2.70f, 0f, true, "#7CE052", "#D94E67")
            );

            // 10. pm_altar_corola_bicefalo (Apex, 73-76, Grounded, 4.25m, Jungle, BicephalicCorollaAltar)
            RegisterApexSpecies(
                id: "pm_altar_corola_bicefalo", mapId: map, planetId: planet,
                namePt: "Altar-Corola Bicéfalo", nameEn: "Bicephalic Corolla Altar",
                titlePt: "SOBERANO BOTÂNICO", titleEn: "BOTANICAL SOVEREIGN",
                habPt: "Guardião ancestral das ilhas de Vyr com duas corolas florais erguidas sobre tronco-altar vivo.",
                habEn: "Ancient guardian of Vyr bearing twin radiant floral corollas atop a living root altar.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 73, maxLv: 76, scale: 4.25f, hitR: 2.55f, sepR: 6.0f,
                aggroR: 31f, prefR: 13.4f,
                hp: 17800f, ward: 5950f, atk: 268f, sp: 372f, def: 116f, speed: 4.2f, turnRate: 2.8f,
                xp: 5600, jp: 2020, sov: 4650,
                priHex: "#3EF5A2", secHex: "#FF6EA8", sigil: SigilJungle, orbital: false,
                BuildSkill("pm_altar_corola_bicefalo", 0, "Feixes das Corolas Gêmeas", "Twin Corolla Beams",
                    "As duas flores disparam feixes cruzados que cauterizam e envenenam.",
                    "Both floral crowns sweep crossing beams that burn and poison.",
                    "Acompanhe o ângulo seguro entre os dois cones luminosos.",
                    "Stay threaded inside the safe angle between both petal beams.",
                    PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Poison, 6.0f,
                    1.40f, 10.5f, 19.5f, 1.96f, 0f, false, "#3EF5A2", "#FF6EA8"),
                BuildSkill("pm_altar_corola_bicefalo", 1, "Bastião das Pétalas Sagradas", "Sacred Petal Bastion",
                    "Fecha ambas as corolas sobre o altar ativando proteção densa e regeneração.",
                    "Folds both corollas over its trunk to forge a restorative ward.",
                    "Use quebras de defesa para acelerar a queda do escudo floral.",
                    "Apply defense breaks to hasten shattering the floral ward.",
                    PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 6.5f,
                    1.25f, 17.0f, 20.0f, 0.0f, 0.44f, false, "#3EF5A2", "#FF6EA8"),
                BuildSkill("pm_altar_corola_bicefalo", 2, "Florescer da Copa Ancestral", "Ancestral Canopy Bloom",
                    "Abre ambas as cabeças em supernova botânica que atordoa toda a clareira.",
                    "Opens both heads in a massive botanical supernova stunning nearby foes.",
                    "Corra para fora do anel de raízes assim que as pétalas acenderem rosa.",
                    "Clear past the root ring as both corollas blaze vivid rose.",
                    PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.8f,
                    2.20f, 22.5f, 17.5f, 3.40f, 0f, false, "#3EF5A2", "#FF6EA8"),
                BuildSkill("pm_altar_corola_bicefalo", 3, "Jardim de Pólen Cáustico", "Caustic Pollen Garden",
                    "Semeia zonas de esporo esmeralda que corroem continuamente quem pisar nelas.",
                    "Seeds emerald spore gardens that steadily corrode anyone inside.",
                    "Reposicione-se fora das pétalas verdes antes da névoa assentar.",
                    "Reposition outside the glowing green rings before spores settle.",
                    PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Poison, 6.5f,
                    1.25f, 12.5f, 19.5f, 1.90f, 0f, false, "#3EF5A2", "#FF6EA8"),
                BuildSkill("pm_altar_corola_bicefalo", 4, "Névoa Doce da Raiz Profunda", "Deep-Root Slumber Mist",
                    "Exala um cone perfumado das raízes que entorpece e adormece o alvo.",
                    "Exhales a sweet root mist cone that lulls exposed targets to sleep.",
                    "Gire para a lateral oposta ao ver o cálice inferior inflar em rosa.",
                    "Flank to the opposite side as the lower calyx swells vivid rose.",
                    PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Sleep, 3.2f,
                    1.35f, 15.0f, 17.5f, 1.96f, 0f, false, "#3EF5A2", "#FF6EA8"),
                BuildSkill("pm_altar_corola_bicefalo", 5, "Juízo das Corolas Gêmeas", "Twin Corolla Judgment",
                    "Alterna bolsos seguros e feixes de pétala em dois tempos (85% do HP máx.).",
                    "Alternates safe pockets and sweeping petal lines in two beats (85% MaxHP threat).",
                    "Corra para o círculo verde seguro e depois desvie dos dois feixes rosados.",
                    "Stand inside the safe emerald pocket then dodge both sweeping rose lines.",
                    PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.8f,
                    2.55f, 26.0f, 22.0f, 3.80f, 0f, true, "#3EF5A2", "#FF6EA8")
            );
        }

        private static void RegisterFendaDestrocosSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.FendaDestrocos;
            const string planet = "planet_fenda";

            // 11. pm_quilha_ossaria_vacuo (Normal, 76-78, Grounded, 2.90m, Rift, VacuumBoneKeel)
            RegisterSpecies(
                id: "pm_quilha_ossaria_vacuo", mapId: map, planetId: planet,
                namePt: "Quilha-Ossária do Vácuo", nameEn: "Vacuum Bone-Keel",
                titlePt: "CASCO FÓSSIL", titleEn: "FOSSIL HULL",
                habPt: "Patrulha o Cemitério de Fragatas arrastando uma espinha dorsal em forma de quilha partida.",
                habEn: "Stalks the Frigate Graveyard bearing a jagged skeletal keel down its back.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 76, maxLv: 78, scale: 2.90f, hitR: 1.58f, sepR: 4.1f,
                aggroR: 23f, prefR: 4.8f,
                hp: 5950f, ward: 1880f, atk: 172f, sp: 228f, def: 82f, speed: 5.4f, turnRate: 4.4f,
                xp: 1520, jp: 570, sov: 1140,
                priHex: "#B8D0F2", secHex: "#7A5CFF", sigil: SigilRift, orbital: false,
                BuildSkill("pm_quilha_ossaria_vacuo", 0, "Aríete da Quilha Partida", "Split-Keel Ram",
                    "Investe com o crânio-proa rasgando blindagens em baixa gravidade.",
                    "Charges forward with its prow-skull cleaving armor in low gravity.",
                    "Desvie para o lado antes da propulsão traseira disparar.",
                    "Roll laterally before its rear joints snap into the charge.",
                    PlanetaryMonsterSkillUxArchetype.VacuumBoneKeel, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Disable, 3.2f,
                    1.05f, 8.5f, 13.5f, 1.58f, 0f, false, "#B8D0F2", "#7A5CFF"),
                BuildSkill("pm_quilha_ossaria_vacuo", 1, "Estilhaços de Viga Estelar", "Star-Girder Shards",
                    "Arremessa lascas de osso e liga espacial que reduzem a mobilidade.",
                    "Flings bone-alloy splinters that pierce shields and slow stride.",
                    "Circule mantendo distância média durante a chuva de lascas.",
                    "Maintain a steady strafe arc while the shards volley out.",
                    PlanetaryMonsterSkillUxArchetype.VacuumBoneKeel, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.5f,
                    1.15f, 10.0f, 16.0f, 1.46f, 0f, false, "#B8D0F2", "#7A5CFF"),
                BuildSkill("pm_quilha_ossaria_vacuo", 2, "Impacto de Descompressão", "Decompression Slam",
                    "Esmaga o convés partindo o piso em ondas gravitacionais que atordoam.",
                    "Slams the deck hull releasing stunning gravity shockwaves.",
                    "Deixe o anel violeta assim que a quilha dorsal erguer-se inteira.",
                    "Clear the violet deck ring once the dorsal keel rises high.",
                    PlanetaryMonsterSkillUxArchetype.VacuumBoneKeel, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.4f,
                    1.70f, 16.5f, 12.0f, 2.68f, 0f, true, "#B8D0F2", "#7A5CFF")
            );

            // 12. pm_mola_abissal_ventosa (Normal, 76-78, Hovering 0.45m, 2.75m, Rift, AbyssalCoilSuction, orbital hook)
            RegisterSpecies(
                id: "pm_mola_abissal_ventosa", mapId: map, planetId: planet,
                namePt: "Mola Abissal de Ventosa", nameEn: "Abyssal Suction Coil",
                titlePt: "ASPIRADOR DO VAZIO", titleEn: "VOID SIPHON",
                habPt: "Flutua entre o Campo de Contêineres contraindo quatro anéis espirais sob cúpula ciano.",
                habEn: "Hovers across the Cargo Field coiling four rings beneath a glowing cyan dome.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.45f,
                minLv: 76, maxLv: 78, scale: 2.75f, hitR: 1.55f, sepR: 4.1f,
                aggroR: 23f, prefR: 11.4f,
                hp: 5750f, ward: 2020f, atk: 168f, sp: 238f, def: 80f, speed: 5.0f, turnRate: 4.5f,
                xp: 1560, jp: 585, sov: 1170,
                priHex: "#3CEBFF", secHex: "#9366FF", sigil: SigilRift, orbital: true,
                BuildSkill("pm_mola_abissal_ventosa", 0, "Pulso de Sucção Orbital", "Orbital Suction Pull",
                    "Comprime as molas criando um campo atrativo que desequilibra e prende.",
                    "Compresses its coils to yank targets inward and break footing.",
                    "Afaste-se em linha reta ao notar o núcleo ciano recolher.",
                    "Sprint straight away once the cyan dome contracts tight.",
                    PlanetaryMonsterSkillUxArchetype.AbyssalCoilSuction, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Immobilize, 2.8f,
                    1.20f, 10.5f, 15.5f, 1.50f, 0f, false, "#3CEBFF", "#9366FF"),
                BuildSkill("pm_mola_abissal_ventosa", 1, "Descarga da Cúpula Ciano", "Cyan Dome Discharge",
                    "Dispara anéis elétricos que confundem sensores e causam queimadura iônica.",
                    "Fires humming electric rings that scramble focus and sear armor.",
                    "Desloque-se entre os pulsos sem parar de contornar a criatura.",
                    "Circle continuously through the gaps between each pulse ring.",
                    PlanetaryMonsterSkillUxArchetype.AbyssalCoilSuction, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.2f,
                    1.15f, 9.0f, 16.5f, 1.48f, 0f, false, "#3CEBFF", "#9366FF"),
                BuildSkill("pm_mola_abissal_ventosa", 2, "Colapso da Espiral Abissal", "Abyssal Coil Collapse",
                    "Libera toda a tensão da mola numa detonação em 360 graus de vácuo frio.",
                    "Releases full coil tension into a radial cold-vacuum shockwave.",
                    "Saia do perímetro marcado assim que as ventosas abrirem.",
                    "Exit the marked radius as the suction legs flare outward.",
                    PlanetaryMonsterSkillUxArchetype.AbyssalCoilSuction, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.2f,
                    1.75f, 16.5f, 12.5f, 2.72f, 0f, true, "#3CEBFF", "#9366FF")
            );

            // 13. pm_vertebra_catedral_ambulante (Elite, 78-80, Grounded, 3.60m, Rift, WalkingCathedralRib)
            RegisterSpecies(
                id: "pm_vertebra_catedral_ambulante", mapId: map, planetId: planet,
                namePt: "Vértebra-Catedral Ambulante", nameEn: "Walking Cathedral Rib",
                titlePt: "ARCO DO ABISMO", titleEn: "ABYSSAL ARCH",
                habPt: "Percorre a Espinha do Encouraçado sustentando um arco de costelas com vórtice ocular central.",
                habEn: "Strides along the Battleship Spine carrying a rib-arch around a swirling eye vortex.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 78, maxLv: 80, scale: 3.60f, hitR: 2.10f, sepR: 5.2f,
                aggroR: 27f, prefR: 12.4f,
                hp: 10950f, ward: 3780f, atk: 236f, sp: 324f, def: 106f, speed: 4.5f, turnRate: 3.4f,
                xp: 3180, jp: 1190, sov: 2480,
                priHex: "#8EA4FF", secHex: "#E86EFF", sigil: SigilRift, orbital: false,
                BuildSkill("pm_vertebra_catedral_ambulante", 0, "Olho do Vórtice Abóbada", "Vault Vortex Gaze",
                    "O olho suspenso sob o arco dispara feixes paralelos de gravidade distorcida.",
                    "Its central arch eye fires parallel beams of warped rift gravity.",
                    "Contorne pelos lados fora da abertura central das costelas.",
                    "Flank outside the central rib doorway before the beams lock.",
                    PlanetaryMonsterSkillUxArchetype.WalkingCathedralRib, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 4.8f,
                    1.30f, 10.0f, 18.5f, 1.78f, 0f, false, "#8EA4FF", "#E86EFF"),
                BuildSkill("pm_vertebra_catedral_ambulante", 1, "Bastião da Nave Partida", "Split-Nave Bastion",
                    "Enrijece os quatro pilares vertebrais ativando proteção mágica espessa.",
                    "Locks its four pillar legs to raise a fortified rift shell ward.",
                    "Concentre dano após o fim da pulsação magenta.",
                    "Hold major cooldowns until the magenta shell pulse fades.",
                    PlanetaryMonsterSkillUxArchetype.WalkingCathedralRib, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 6.0f,
                    1.15f, 15.0f, 18.0f, 0.0f, 0.40f, false, "#8EA4FF", "#E86EFF"),
                BuildSkill("pm_vertebra_catedral_ambulante", 2, "Maremoto do Arco Sacro", "Sacred Arch Singularity",
                    "Transforma o interior do arco em singularidade puxando e marcando Sentença.",
                    "Turns its rib arch into a singularity pulling foes into Doom.",
                    "Corra para longe da frente da abóbada ao notar a sucção violeta.",
                    "Dash clear of the arch front the moment violet suction starts.",
                    PlanetaryMonsterSkillUxArchetype.WalkingCathedralRib, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Doom, 8.0f,
                    2.00f, 19.5f, 16.5f, 3.12f, 0f, true, "#8EA4FF", "#E86EFF")
            );

            // 14. pm_saco_barometro_vacuo (Normal, 77-79, Floating3D 0.95m, 2.65m, Rift, VacuumBarometerPod, orbital hook)
            RegisterSpecies(
                id: "pm_saco_barometro_vacuo", mapId: map, planetId: planet,
                namePt: "Saco-Barômetro do Vácuo", nameEn: "Vacuum Barometer Pod",
                titlePt: "SONDA PRESSURIZADA", titleEn: "PRESSURE PROBE",
                habPt: "Flutua alto sobre a Passarela de Vex medindo rupturas dimensionais com sua escotilha ocular.",
                habEn: "Drifts high above Vex's Catwalk tracking dimensional tears through its porthole eye.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Floating3D, hoverH: 0.95f,
                minLv: 77, maxLv: 79, scale: 2.65f, hitR: 1.52f, sepR: 4.1f,
                aggroR: 24f, prefR: 12.6f,
                hp: 5880f, ward: 2140f, atk: 166f, sp: 244f, def: 81f, speed: 4.9f, turnRate: 4.3f,
                xp: 1610, jp: 605, sov: 1205,
                priHex: "#6DF2FF", secHex: "#A688FF", sigil: SigilRift, orbital: true,
                BuildSkill("pm_saco_barometro_vacuo", 0, "Facho da Escotilha", "Porthole Flare",
                    "Dispara rajadas rápidas de fótons frios através da janela frontal.",
                    "Fires rapid cold-photon bursts straight from its porthole eye.",
                    "Quebre o rastreamento mudando de lado entre as salvas.",
                    "Swap lateral direction cleanly between photon salvos.",
                    PlanetaryMonsterSkillUxArchetype.VacuumBarometerPod, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 4.5f,
                    1.10f, 8.5f, 17.5f, 1.48f, 0f, false, "#6DF2FF", "#A688FF"),
                BuildSkill("pm_saco_barometro_vacuo", 1, "Zona de Baixa Pressão", "Low-Pressure Zone",
                    "Descarrega um bolso de vácuo no piso que desacelera e dificulta ações.",
                    "Drops a vacuum pocket onto the floor that slows and hinders actions.",
                    "Deixe o círculo azul-escuro antes que o visor pisque em vermelho.",
                    "Step out of the dark blue pocket before the gauge flashes red.",
                    PlanetaryMonsterSkillUxArchetype.VacuumBarometerPod, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 3.2f,
                    1.20f, 12.0f, 16.0f, 1.44f, 0f, false, "#6DF2FF", "#A688FF"),
                BuildSkill("pm_saco_barometro_vacuo", 2, "Despressurização Crítica", "Critical Depressurize",
                    "Abre a válvula superior lançando cone gélido que induz estase breve.",
                    "Cracks its top valve to vent a freezing cone of brief stasis.",
                    "Flanqueie para fora da abertura frontal ao soar o alarme grave.",
                    "Flank clear of the porthole cone when the low chime sounds.",
                    PlanetaryMonsterSkillUxArchetype.VacuumBarometerPod, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 2.2f,
                    1.75f, 17.0f, 14.5f, 2.75f, 0f, true, "#6DF2FF", "#A688FF")
            );

            // 15. pm_fenda_mandibula_tricefala (Apex, 80-82, Grounded, 4.30m, Rift, TricephalicRiftMaw)
            RegisterApexSpecies(
                id: "pm_fenda_mandibula_tricefala", mapId: map, planetId: planet,
                namePt: "Fenda-Mandíbula Tricéfala", nameEn: "Tricephalic Rift Maw",
                titlePt: "DEVORADOR DO ABISMO", titleEn: "RIFT DEVOURER",
                habPt: "Monarca predador do Cinturão das Âncoras cuja fenda vertical rasga o próprio espaço.",
                habEn: "Apex hunter of the Anchor Belt whose split vertical maw tears open empty space.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 80, maxLv: 82, scale: 4.30f, hitR: 2.60f, sepR: 6.0f,
                aggroR: 31f, prefR: 6.4f,
                hp: 21400f, ward: 7200f, atk: 318f, sp: 432f, def: 134f, speed: 4.6f, turnRate: 2.9f,
                xp: 6800, jp: 2460, sov: 5680,
                priHex: "#B84DFF", secHex: "#FF5E7E", sigil: SigilRift, orbital: false,
                BuildSkill("pm_fenda_mandibula_tricefala", 0, "Rasgo das Três Mandíbulas", "Tri-Jaw Rift Rend",
                    "As três abas mandibulares investem em leque abrindo feridas profundas.",
                    "All three jaw lobes slam forward in a ferocious armor-rending rush.",
                    "Role perpendicularmente à mandíbula central quando ela abrir.",
                    "Dash perpendicular to the central jaw as it splits open.",
                    PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 6.0f,
                    1.25f, 10.0f, 15.5f, 2.02f, 0f, false, "#B84DFF", "#FF5E7E"),
                BuildSkill("pm_fenda_mandibula_tricefala", 1, "Bastião da Fenda Selada", "Sealed-Rift Bastion",
                    "Fecha as três mandíbulas formando carapaça refletora de altíssima carga.",
                    "Clamps all three jaws shut to erect a high-density reflective ward.",
                    "Aguarde a fenda reabrir para retomar o dano explosivo.",
                    "Wait for the maw to split back open before bursting.",
                    PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 6.0f,
                    1.25f, 17.5f, 18.0f, 0.0f, 0.44f, false, "#B84DFF", "#FF5E7E"),
                BuildSkill("pm_fenda_mandibula_tricefala", 2, "Voragem Tricéfala", "Tricephalic Maelstrom",
                    "Abre uma rasgadura gravitacional que atrai inimigos e explode em energia escura.",
                    "Opens a howling rift vortex drawing foes inward before detonation.",
                    "Dispare para fora da borda externa magenta sem hesitar.",
                    "Sprint directly past the outer magenta rim before collapse.",
                    PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Doom, 8.0f,
                    2.25f, 22.5f, 18.0f, 3.50f, 0f, false, "#B84DFF", "#FF5E7E"),
                BuildSkill("pm_fenda_mandibula_tricefala", 3, "Uivo do Espaço Partido", "Split-Space Howl",
                    "Exala um cone de distorção espacial que confunde o senso de direção.",
                    "Vents a cone of warped rift echo scrambling target orientation.",
                    "Contorne para trás da aba lateral antes do uivo ecoar.",
                    "Circle behind the outer jaw flange before the howl erupts.",
                    PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.0f,
                    1.25f, 12.5f, 16.5f, 1.94f, 0f, false, "#B84DFF", "#FF5E7E"),
                BuildSkill("pm_fenda_mandibula_tricefala", 4, "Fissuras Gravitacionais Triplas", "Triple Gravity Fissures",
                    "Abre três fendas paralelas no convés que prendem qualquer invasor ao solo.",
                    "Tears three parallel deck fissures pinning trespassers in place.",
                    "Desloque-se para os corredores estreitos fora do brilho magenta.",
                    "Step cleanly into the solid strips between magenta fissures.",
                    PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Immobilize, 3.6f,
                    1.35f, 15.0f, 18.5f, 2.12f, 0f, false, "#B84DFF", "#FF5E7E"),
                BuildSkill("pm_fenda_mandibula_tricefala", 5, "Ruptura da Trindade Abissal", "Abyssal Trinity Rupture",
                    "Varre linhas retas de fenda por todo o convés de âncoras (90% do HP máx.).",
                    "Sweeps straight rift-cleave lines across the anchor deck (90% MaxHP threat).",
                    "Alinhe-se fora dos trilhos magenta varredores antes da ruptura fechar.",
                    "Step completely off each sweeping magenta cleave lane before impact.",
                    PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Doom, 8.0f,
                    2.55f, 26.5f, 22.5f, 3.88f, 0f, true, "#B84DFF", "#FF5E7E")
            );

            // 16. pm_nodulo_ancora_obsidiana (Elite, 79-81, Floating3D 0.85m, 3.25m, Rift, ObsidianAnchorNode, orbital hook)
            RegisterSpecies(
                id: "pm_nodulo_ancora_obsidiana", mapId: map, planetId: planet,
                namePt: "Nódulo-Âncora de Obsidiana", nameEn: "Obsidian Anchor Node",
                titlePt: "MONÓLITO FLUTUANTE", titleEn: "FLOATING MONOLITH",
                habPt: "Cubo vivo de obsidiana rodeado por quatro pilares que ancoram os ecos do Plano B.",
                habEn: "Living obsidian cube ringed by four floating pillars anchoring Plane-B echoes.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Floating3D, hoverH: 0.85f,
                minLv: 79, maxLv: 81, scale: 3.25f, hitR: 2.00f, sepR: 5.0f,
                aggroR: 28f, prefR: 13.8f,
                hp: 11200f, ward: 3980f, atk: 232f, sp: 336f, def: 108f, speed: 4.6f, turnRate: 3.5f,
                xp: 3290, jp: 1235, sov: 2560,
                priHex: "#7C5CFF", secHex: "#3EF5FF", sigil: SigilRift, orbital: true,
                BuildSkill("pm_nodulo_ancora_obsidiana", 0, "Fenda do Olho-Cubo", "Cube-Slit Beams",
                    "Abre a fenda central disparando quatro feixes cortantes em cruz.",
                    "Splits its central eye-slit to sweep four crossing rift beams.",
                    "Permaneça nos quadrantes diagonais enquanto o cubo gira.",
                    "Stay inside the safe diagonal quadrants as the cube turns.",
                    PlanetaryMonsterSkillUxArchetype.ObsidianAnchorNode, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.30f, 10.0f, 19.0f, 1.82f, 0f, false, "#7C5CFF", "#3EF5FF"),
                BuildSkill("pm_nodulo_ancora_obsidiana", 1, "Ancoragem de Quatro Pilares", "Four-Pillar Lockdown",
                    "Crava uma malha gravitacional no piso que imobiliza quem permanecer dentro.",
                    "Projects a heavy anchor tile that pins intruders in place.",
                    "Saia da malha ciano antes que os quatro pilares desçam.",
                    "Exit the cyan grid before all four anchor pillars drop.",
                    PlanetaryMonsterSkillUxArchetype.ObsidianAnchorNode, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Immobilize, 3.2f,
                    1.25f, 13.0f, 17.5f, 1.60f, 0f, false, "#7C5CFF", "#3EF5FF"),
                BuildSkill("pm_nodulo_ancora_obsidiana", 2, "Ruptura da Âncora Zero", "Zero-Anchor Rupture",
                    "Colapsa os quatro pilares em onda prismática expansiva que petrifica.",
                    "Implodes its four pillars into a sweeping petrifying wave.",
                    "Afaste-se além de 13m quando o cubo acelerar a rotação.",
                    "Clear past 13m as the obsidian cube spins rapidly.",
                    PlanetaryMonsterSkillUxArchetype.ObsidianAnchorNode, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.8f,
                    2.00f, 19.0f, 16.0f, 3.16f, 0f, true, "#7C5CFF", "#3EF5FF")
            );

            // 17. pm_estrela_pilar_seis_lobulos (Normal, 77-79, Grounded, 2.85m, Rift, SixLobeStarPillar)
            RegisterSpecies(
                id: "pm_estrela_pilar_seis_lobulos", mapId: map, planetId: planet,
                namePt: "Estrela-Pilar de Seis Lóbulos", nameEn: "Six-Lobe Star Pillar",
                titlePt: "HEXÁGONO DE VÁCUO", titleEn: "VOID HEXAGON",
                habPt: "Equilibra-se sobre seis pilares radiais vigiando as pontes magnéticas com pulsos simétricos.",
                habEn: "Stands on six radial pillar legs guarding mag-bridges with symmetric void pulses.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 77, maxLv: 79, scale: 2.85f, hitR: 1.58f, sepR: 4.1f,
                aggroR: 23f, prefR: 10.8f,
                hp: 6150f, ward: 1980f, atk: 178f, sp: 234f, def: 86f, speed: 4.6f, turnRate: 4.1f,
                xp: 1640, jp: 615, sov: 1230,
                priHex: "#44E5FF", secHex: "#C77DFF", sigil: SigilRift, orbital: false,
                BuildSkill("pm_estrela_pilar_seis_lobulos", 0, "Raios da Estrela Hexagonal", "Hex-Star Volley",
                    "Cada lóbulo dispara um projétil prismático sincronizado em anel.",
                    "Each radial lobe fires a synchronized prismatic void shard.",
                    "Aproveite a distância para deslizar entre os disparos abertos.",
                    "Use mid-range spacing to slip between the widening darts.",
                    PlanetaryMonsterSkillUxArchetype.SixLobeStarPillar, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.5f,
                    1.15f, 8.5f, 16.5f, 1.50f, 0f, false, "#44E5FF", "#C77DFF"),
                BuildSkill("pm_estrela_pilar_seis_lobulos", 1, "Cinturão de Seis Pilares", "Six-Pillar Rampart",
                    "Firma os seis suportes no metal ativando escudo físico e mágico.",
                    "Plants all six pillars firmly to raise a balanced alloy ward.",
                    "Use ataques rápidos para desgastar o brilho violeta.",
                    "Maintain rapid hits to wear down the shimmering violet barrier.",
                    PlanetaryMonsterSkillUxArchetype.SixLobeStarPillar, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Protect, 5.5f,
                    1.05f, 13.5f, 15.5f, 0.0f, 0.37f, false, "#44E5FF", "#C77DFF"),
                BuildSkill("pm_estrela_pilar_seis_lobulos", 2, "Simetria da Ruptura", "Symmetry Rupture",
                    "Pulsa os seis lóbulos em explosão geométrica que aplica Presságio.",
                    "Pulses all six lobes in a geometric shockwave inflicting Omen.",
                    "Saia da projeção hexagonal no chão antes do estalo final.",
                    "Leave the hexagonal floor projection before the burst snaps.",
                    PlanetaryMonsterSkillUxArchetype.SixLobeStarPillar, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Pressagio, 5.8f,
                    1.75f, 16.5f, 12.5f, 2.74f, 0f, true, "#44E5FF", "#C77DFF")
            );
        }

        private static void RegisterEclipsePerpetuoSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.EclipsePerpetuo;
            const string planet = "planet_eclipse";

            // 18. pm_turibulo_vivo_aurora (Elite, 85-87, Hovering 0.40m, 3.40m, Eclipse, LivingAuroraCenser, orbital hook)
            RegisterSpecies(
                id: "pm_turibulo_vivo_aurora", mapId: map, planetId: planet,
                namePt: "Turíbulo Vivo da Aurora", nameEn: "Living Aurora Censer",
                titlePt: "INCENSO SOLAR", titleEn: "SOLAR INCENSE",
                habPt: "Flutua pelas Colunatas de Mármore Incandescente exalando brasas douradas e névoa crepuscular.",
                habEn: "Hovers along the Incandescent Colonnades venting gilded embers and twilight mist.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.40f,
                minLv: 85, maxLv: 87, scale: 3.40f, hitR: 2.05f, sepR: 5.1f,
                aggroR: 28f, prefR: 13.4f,
                hp: 12800f, ward: 4550f, atk: 268f, sp: 382f, def: 120f, speed: 4.8f, turnRate: 3.7f,
                xp: 3780, jp: 1420, sov: 2980,
                priHex: "#FFB84D", secHex: "#9F6BFF", sigil: SigilEclipse, orbital: true,
                BuildSkill("pm_turibulo_vivo_aurora", 0, "Fumaça da Aurora Queimante", "Burning Dawn Incense",
                    "Balança o turíbulo lançando cone dourado que queima e cega.",
                    "Swings its glowing censer to cast a blinding cone of solar ash.",
                    "Circule pelas costas enquanto as correntes balançam para trás.",
                    "Rotate behind it as the golden censer chains draw back.",
                    PlanetaryMonsterSkillUxArchetype.LivingAuroraCenser, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Blind, 5.0f,
                    1.25f, 9.5f, 16.5f, 1.86f, 0f, false, "#FFB84D", "#9F6BFF"),
                BuildSkill("pm_turibulo_vivo_aurora", 1, "Aura do Véu Crepuscular", "Twilight Veil Aura",
                    "Envolve o núcleo em chamas bicolor que regeneram e protegem o escudo.",
                    "Wraps its core in twin-tone aurora flame reinforcing its ward.",
                    "Reduza a pressão ou interrompa o canto luminoso para puni-lo.",
                    "Stagger the censer mid-chant to disrupt its aurora ward.",
                    PlanetaryMonsterSkillUxArchetype.LivingAuroraCenser, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Regen, 6.0f,
                    1.20f, 15.0f, 18.0f, 0.0f, 0.41f, false, "#FFB84D", "#9F6BFF"),
                BuildSkill("pm_turibulo_vivo_aurora", 2, "Liturgia dos Dois Sóis", "Twin-Sun Liturgy",
                    "Derrama chamas solares e violetas em nova concêntrica devastadora.",
                    "Spills solar and violet flame in a sweeping twin-ring nova.",
                    "Corra para fora da borda externa quando o brilho trocar de ouro para violeta.",
                    "Clear past the outer ring as the flame flips gold to violet.",
                    PlanetaryMonsterSkillUxArchetype.LivingAuroraCenser, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 6.5f,
                    2.00f, 19.5f, 16.0f, 3.22f, 0f, true, "#FFB84D", "#9F6BFF")
            );

            // 19. pm_coluna_cerebro_incandescente (Apex, 86-88, Grounded, 4.35m, Eclipse, IncandescentBrainPillar)
            RegisterApexSpecies(
                id: "pm_coluna_cerebro_incandescente", mapId: map, planetId: planet,
                namePt: "Coluna-Cérebro Incandescente", nameEn: "Incandescent Brain Pillar",
                titlePt: "ORÁCULO DO ECLIPSE", titleEn: "ECLIPSE ORACLE",
                habPt: "Monumento consciente erguido sobre a Crista da Penumbra irradiando sinapses solares.",
                habEn: "Sentient monolith astride the Penumbra Ridge pulsing with incandescent solar synapses.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 86, maxLv: 88, scale: 4.35f, hitR: 2.62f, sepR: 6.0f,
                aggroR: 32f, prefR: 14.2f,
                hp: 24800f, ward: 8450f, atk: 356f, sp: 498f, def: 150f, speed: 4.3f, turnRate: 2.8f,
                xp: 7950, jp: 2880, sov: 6650,
                priHex: "#FF9E2C", secHex: "#C75CFF", sigil: SigilEclipse, orbital: false,
                BuildSkill("pm_coluna_cerebro_incandescente", 0, "Sinapses da Penumbra", "Penumbra Synapses",
                    "Irradia múltiplos feixes de pensamento ígneo que silenciam e queimam.",
                    "Radiates multiple burning synapse beams that silence casters.",
                    "Deslize para os ângulos frios entre cada raio dourado.",
                    "Tuck into the unlit lanes between the blazing golden beams.",
                    PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Silence, 5.0f,
                    1.40f, 10.5f, 21.0f, 2.08f, 0f, false, "#FF9E2C", "#C75CFF"),
                BuildSkill("pm_coluna_cerebro_incandescente", 1, "Córtex de Obsidiana Ardente", "Burning Obsidian Cortex",
                    "Endurece a coroa neural projetando uma barreira refletora implacável.",
                    "Hardens its glowing cortex to project a thick reflective barrier.",
                    "Segure ultimates até a coroa neural arrefecer.",
                    "Hold ultimates until the glowing cortex plates cool down.",
                    PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 6.2f,
                    1.25f, 17.5f, 21.0f, 0.0f, 0.45f, false, "#FF9E2C", "#C75CFF"),
                BuildSkill("pm_coluna_cerebro_incandescente", 2, "Supernova Sináptica", "Synaptic Supernova",
                    "Puxa toda a energia da crista para o topo e explode em estase total.",
                    "Draws penumbra energy skyward before detonating pure stasis.",
                    "Dispare para além do sigilo do eclipse antes da pulsação final.",
                    "Sprint beyond the eclipse sigil rim before the final pulse.",
                    PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 3.0f,
                    2.30f, 23.0f, 19.5f, 3.60f, 0f, false, "#FF9E2C", "#C75CFF"),
                BuildSkill("pm_coluna_cerebro_incandescente", 3, "Pulsos de Memória Solar", "Solar Memory Pulses",
                    "Dispara orbes mentais incandescentes que embaralham os sentidos ao impacto.",
                    "Fires incandescent thought orbs scrambling footing and focus on hit.",
                    "Afaste-se em arco contínuo quando o lobo frontal pulsar violeta.",
                    "Strafe along a wide arc as the frontal lobe pulses violet.",
                    PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Confuse, 4.2f,
                    1.30f, 13.0f, 21.5f, 1.98f, 0f, false, "#FF9E2C", "#C75CFF"),
                BuildSkill("pm_coluna_cerebro_incandescente", 4, "Diagrama do Córtex Dourado", "Golden Cortex Diagram",
                    "Grava sigilos solares no solo que amplificam o dano sob Presságio.",
                    "Etches burning solar glyphs across the floor marking Omen.",
                    "Deixe o círculo inscrito antes que os anéis dourados convirjam.",
                    "Step outside the etched glyph ring before the gold lines converge.",
                    PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 6.0f,
                    1.40f, 15.5f, 21.0f, 2.18f, 0f, false, "#FF9E2C", "#C75CFF"),
                BuildSkill("pm_coluna_cerebro_incandescente", 5, "Relógio Solar da Penumbra", "Penumbra Solar Clock",
                    "Gira raios sinápticos em 360 graus com fenda de pausa (92% do HP máx.).",
                    "Sweeps 360-degree synaptic clock rays with a blink gap (92% MaxHP threat).",
                    "Acompanhe a rotação dos raios ou cruze pela fenda apagada do relógio.",
                    "Rotate between the clock rays or cross through the dark blink gap.",
                    PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stop, 3.0f,
                    2.60f, 27.0f, 23.0f, 3.92f, 0f, true, "#FF9E2C", "#C75CFF")
            );

            // 20. pm_helio_semente_carnivora (Normal, 83-85, Grounded, 2.80m, Eclipse, SolarCarnivoreSeed)
            RegisterSpecies(
                id: "pm_helio_semente_carnivora", mapId: map, planetId: planet,
                namePt: "Hélio-Semente Carnívora", nameEn: "Solar Carnivore Seed",
                titlePt: "BROTO DE BRASA", titleEn: "EMBER SPROUT",
                habPt: "Cresce nas bordas dos Jardins Solares abrindo pétalas serrilhadas famintas por calor.",
                habEn: "Sprouts along the Solar Gardens unfolding serrated ember petals hungry for heat.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 83, maxLv: 85, scale: 2.80f, hitR: 1.55f, sepR: 4.1f,
                aggroR: 23f, prefR: 4.8f,
                hp: 6950f, ward: 2220f, atk: 198f, sp: 262f, def: 94f, speed: 5.2f, turnRate: 4.5f,
                xp: 1820, jp: 685, sov: 1380,
                priHex: "#FF7838", secHex: "#FFE066", sigil: SigilEclipse, orbital: false,
                BuildSkill("pm_helio_semente_carnivora", 0, "Mordida Solar", "Solar Bite Lunge",
                    "Salta com as pétalas abertas cauterizando o alvo e quebrando guarda.",
                    "Lunges with blazing serrated petals searing targets on impact.",
                    "Role lateralmente assim que a semente retrair para o solo.",
                    "Roll sideways once the seed hunkers close to the marble.",
                    PlanetaryMonsterSkillUxArchetype.SolarCarnivoreSeed, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Burn, 5.0f,
                    1.05f, 8.5f, 13.5f, 1.62f, 0f, false, "#FF7838", "#FFE066"),
                BuildSkill("pm_helio_semente_carnivora", 1, "Pólen de Cinza Incandescente", "Ember Ash Pollen",
                    "Espalha brasas douradas no piso que queimam continuamente quem pisar.",
                    "Scatters golden embers onto the floor searing intruders inside.",
                    "Mova a luta para um trecho limpo de mármore.",
                    "Reposition cleanly onto unlit marble outside the ember patch.",
                    PlanetaryMonsterSkillUxArchetype.SolarCarnivoreSeed, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 5.0f,
                    1.15f, 11.5f, 15.0f, 1.48f, 0f, false, "#FF7838", "#FFE066"),
                BuildSkill("pm_helio_semente_carnivora", 2, "Eclosão do Sol Menor", "Lesser-Sun Bloom",
                    "Desabrocha em labareda circular que empurra e atordoa invasores.",
                    "Bursts open in a circular solar flare stunning nearby foes.",
                    "Recue além de 10m quando o núcleo âmbar brilhar intenso.",
                    "Step past 10m when the amber seed core flares bright gold.",
                    PlanetaryMonsterSkillUxArchetype.SolarCarnivoreSeed, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.2f,
                    1.75f, 16.5f, 12.5f, 2.78f, 0f, true, "#FF7838", "#FFE066")
            );

            // 21. pm_estalagmite_fossil_gelo (Normal, 83-85, Grounded, 2.95m, Eclipse, FrostFossilStalagmite)
            RegisterSpecies(
                id: "pm_estalagmite_fossil_gelo", mapId: map, planetId: planet,
                namePt: "Estalagmite Fóssil de Gelo", nameEn: "Frost-Fossil Stalagmite",
                titlePt: "ESPINHO UMBRAL", titleEn: "UMBRAL SPIRE",
                habPt: "Avança pelas Catacumbas de Obsidiana Congelada erguendo ossos cristalizados em geada violeta.",
                habEn: "Stalks the Frozen Obsidian Catacombs bristling with violet-frosted fossil spires.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 83, maxLv: 85, scale: 2.95f, hitR: 1.60f, sepR: 4.1f,
                aggroR: 23f, prefR: 9.8f,
                hp: 7280f, ward: 2380f, atk: 204f, sp: 270f, def: 102f, speed: 4.2f, turnRate: 3.9f,
                xp: 1880, jp: 708, sov: 1425,
                priHex: "#7DE8FF", secHex: "#8F6BFF", sigil: SigilEclipse, orbital: false,
                BuildSkill("pm_estalagmite_fossil_gelo", 0, "Sopro de Geada Fóssil", "Fossil Frost Breath",
                    "Expira neblina cortante que endurece juntas e desacelera os passos.",
                    "Exhales razor-cold mist stiffening limbs and slowing strides.",
                    "Gire para o flanco oposto antes da geada cobrir o chão.",
                    "Pivot behind its frozen flank before the frost cone spreads.",
                    PlanetaryMonsterSkillUxArchetype.FrostFossilStalagmite, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 5.0f,
                    1.20f, 9.0f, 14.5f, 1.56f, 0f, false, "#7DE8FF", "#8F6BFF"),
                BuildSkill("pm_estalagmite_fossil_gelo", 1, "Crosta de Permafrost", "Permafrost Crust",
                    "Congela a superfície da própria carapaça criando escudo glacial rígido.",
                    "Freezes moisture across its stone hide to raise a glacial ward.",
                    "Use dano pesado ou fogo para trincar a camada de gelo.",
                    "Use heavy strikes or thermal bursts to crack the frost shell.",
                    PlanetaryMonsterSkillUxArchetype.FrostFossilStalagmite, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Shell, 5.8f,
                    1.10f, 14.0f, 16.0f, 0.0f, 0.39f, false, "#7DE8FF", "#8F6BFF"),
                BuildSkill("pm_estalagmite_fossil_gelo", 2, "Erupção Glacial de Obsidiana", "Obsidian Frost Eruption",
                    "Bate os espinhos no solo erguendo estilhaços glaciais que petrificam.",
                    "Drives frozen spires downward shattering petrifying frost rings.",
                    "Corra para fora da borda azul-violeta antes do impacto final.",
                    "Sprint outside the blue-violet ring before the spikes erupt.",
                    PlanetaryMonsterSkillUxArchetype.FrostFossilStalagmite, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Petrify, 2.6f,
                    1.80f, 17.0f, 13.0f, 2.82f, 0f, true, "#7DE8FF", "#8F6BFF")
            );
        }

        private static void RegisterMarDeNevoaSpecies()
        {
            const PlanetaryMonsterMapId map = PlanetaryMonsterMapId.MarDeNevoa;
            const string planet = "planet_mar_nevoa";

            // 22. pm_boia_pulmao_sal_ionico (Normal, 86-89, Grounded, 2.85m, Storm, IonicSaltLungBuoy)
            RegisterSpecies(
                id: "pm_boia_pulmao_sal_ionico", mapId: map, planetId: planet,
                namePt: "Boia-Pulmão de Sal Iônico", nameEn: "Ionic-Salt Lung Buoy",
                titlePt: "FAROLETE DE TEMPESTADE", titleEn: "STORM BUOY",
                habPt: "Respira névoa elétrica nos Recifes de Sal Iônico emitindo descargas de salmoura carregada.",
                habEn: "Breaths charged mist across Ionic Salt Reefs discharging electrified brine.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 86, maxLv: 89, scale: 2.85f, hitR: 1.58f, sepR: 4.1f,
                aggroR: 24f, prefR: 11.2f,
                hp: 7780f, ward: 2520f, atk: 218f, sp: 290f, def: 106f, speed: 4.5f, turnRate: 4.0f,
                xp: 2080, jp: 780, sov: 1580,
                priHex: "#49E3FF", secHex: "#D8F6FF", sigil: SigilStorm, orbital: false,
                BuildSkill("pm_boia_pulmao_sal_ionico", 0, "Rajada de Salmoura Iônica", "Ionic Brine Volley",
                    "Expulsa orbes de sal carregado que estouram em arcos elétricos curtos.",
                    "Expels charged salt orbs bursting into crackling electric arcs.",
                    "Mantenha movimento circular constante para escapar do respingo.",
                    "Keep arcing laterally to clear each electrified splash.",
                    PlanetaryMonsterSkillUxArchetype.IonicSaltLungBuoy, PlanetaryMonsterSkillDelivery.ProjectileVolley,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Slow, 4.8f,
                    1.15f, 8.5f, 16.5f, 1.58f, 0f, false, "#49E3FF", "#D8F6FF"),
                BuildSkill("pm_boia_pulmao_sal_ionico", 1, "Câmara de Salmoura Condutora", "Conductive Brine Pool",
                    "Inunda o piso com salmoura ionizada que dificulta conjurações e passos.",
                    "Floods the deck with ionized brine disrupting footing and casts.",
                    "Recue da poça ciano antes que as faíscas fechem o perímetro.",
                    "Exit the cyan brine patch before lightning arcs close over it.",
                    PlanetaryMonsterSkillUxArchetype.IonicSaltLungBuoy, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 3.4f,
                    1.20f, 12.0f, 15.5f, 1.52f, 0f, false, "#49E3FF", "#D8F6FF"),
                BuildSkill("pm_boia_pulmao_sal_ionico", 2, "Exalação do Pulmão Elétrico", "Electric Lung Exhale",
                    "Comprime as câmaras pulmonares disparando explosão circular de choque.",
                    "Compresses its lung chambers into an expanding shockwave blast.",
                    "Afaste-se além de 12m quando a crosta de sal brilhar branca.",
                    "Clear past 12m once the salt crust flares stark white.",
                    PlanetaryMonsterSkillUxArchetype.IonicSaltLungBuoy, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.4f,
                    1.80f, 17.0f, 13.0f, 2.86f, 0f, true, "#49E3FF", "#D8F6FF")
            );

            // 23. pm_vela_ossea_tempestade (Apex, 89-92, Grounded, 4.40m, Storm, BoneStormSail)
            RegisterApexSpecies(
                id: "pm_vela_ossea_tempestade", mapId: map, planetId: planet,
                namePt: "Vela-Óssea da Tempestade", nameEn: "Bone-Sail Tempest",
                titlePt: "MASTRO DO FURACÃO", titleEn: "HURRICANE MAST",
                habPt: "Colosso aeronaval do Flanco Corsário cujo mastro de osso canaliza raios ômega.",
                habEn: "Naval colossus stalking the Corsair Flank channeling omega lightning down a bone sail.",
                tier: PlanetaryMonsterThreatTier.Apex, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 89, maxLv: 92, scale: 4.40f, hitR: 2.65f, sepR: 6.0f,
                aggroR: 32f, prefR: 13.8f,
                hp: 28200f, ward: 9600f, atk: 392f, sp: 545f, def: 166f, speed: 4.7f, turnRate: 2.9f,
                xp: 8950, jp: 3240, sov: 7550,
                priHex: "#38D6FF", secHex: "#FFE169", sigil: SigilStorm, orbital: false,
                BuildSkill("pm_vela_ossea_tempestade", 0, "Relâmpagos do Mastro Ômega", "Omega Mast Bolts",
                    "A vela dorsal capta tempestade e dispara cinco feixes elétricos em leque.",
                    "Its dorsal sail gathers storm charge fanning five omega bolts.",
                    "Posicione-se entre os feixes dourados durante a descarga.",
                    "Stand cleanly between the golden bolt lanes during discharge.",
                    PlanetaryMonsterSkillUxArchetype.BoneStormSail, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Burn, 5.5f,
                    1.40f, 10.5f, 21.5f, 2.15f, 0f, false, "#38D6FF", "#FFE169"),
                BuildSkill("pm_vela_ossea_tempestade", 1, "Bastião da Vela Blindada", "Armored Sail Aegis",
                    "Ergue muralha magnética ao longo do casco refletindo projéteis arcanos.",
                    "Raises a magnetic storm wall along its hull deflecting heavy fire.",
                    "Poupe habilidades principais para depois do relâmpago defensivo.",
                    "Save main cooldowns until the defensive lightning arc drops.",
                    PlanetaryMonsterSkillUxArchetype.BoneStormSail, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Reflect, 6.2f,
                    1.25f, 17.5f, 21.0f, 0.0f, 0.45f, false, "#38D6FF", "#FFE169"),
                BuildSkill("pm_vela_ossea_tempestade", 2, "Olho do Furacão Ômega", "Omega Hurricane Eye",
                    "Convoca um ciclone elétrico puxando inimigos antes de um raio colossal.",
                    "Summons an ionic cyclone pulling foes into a colossal strike.",
                    "Corra para fora da borda externa do sigilo da tempestade.",
                    "Sprint directly past the outer storm sigil rim before impact.",
                    PlanetaryMonsterSkillUxArchetype.BoneStormSail, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 3.0f,
                    2.30f, 23.0f, 20.0f, 3.65f, 0f, false, "#38D6FF", "#FFE169"),
                BuildSkill("pm_vela_ossea_tempestade", 3, "Abalroamento da Quilha Iônica", "Ionic Keel Ram",
                    "Avança rasgando o convés com a quilha carregada e desacelera o alvo.",
                    "Charges forward tearing the deck with a charged keel that slows foes.",
                    "Desvie para o lado oposto quando o mastro inclinar para frente.",
                    "Dash sideways once the bone mast dips forward for the charge.",
                    PlanetaryMonsterSkillUxArchetype.BoneStormSail, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Slow, 5.0f,
                    1.25f, 13.0f, 18.5f, 2.02f, 0f, false, "#38D6FF", "#FFE169"),
                BuildSkill("pm_vela_ossea_tempestade", 4, "Malha de Para-Raios Corsários", "Corsair Lightning Grid",
                    "Crava zonas de descarga elétrica cruzadas que travam conjurações no convés.",
                    "Stamps intersecting lightning discharge zones that disable casting.",
                    "Avance pelos quadrantes apagados antes do pulso azul travar a malha.",
                    "Move into dark grid quadrants before the cyan arc locks shut.",
                    PlanetaryMonsterSkillUxArchetype.BoneStormSail, PlanetaryMonsterSkillDelivery.HazardZone,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 4.0f,
                    1.35f, 15.5f, 21.5f, 2.22f, 0f, false, "#38D6FF", "#FFE169"),
                BuildSkill("pm_vela_ossea_tempestade", 5, "Sinfonia do Mastro Soberano", "Sovereign Mast Symphony",
                    "Detona anéis de choque em expansão seguidos do olho do furacão (94% do HP máx.).",
                    "Unleashes expanding shock rings around the storm eye (94% MaxHP threat).",
                    "Salte os anéis expansivos e entre no olho seguro antes do clarão final.",
                    "Clear the expanding shock rings and shelter in the safe storm eye.",
                    PlanetaryMonsterSkillUxArchetype.BoneStormSail, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 3.0f,
                    2.65f, 27.5f, 23.5f, 3.95f, 0f, true, "#38D6FF", "#FFE169")
            );

            // 24. pm_sifao_turbina_vivo (Elite, 88-91, Grounded, 3.55m, Storm, LivingTurbineSiphon)
            RegisterSpecies(
                id: "pm_sifao_turbina_vivo", mapId: map, planetId: planet,
                namePt: "Sifão-Turbina Vivo", nameEn: "Living Turbine Siphon",
                titlePt: "ROTOR DA NÉVOA", titleEn: "MIST ROTOR",
                habPt: "Ronda o Cemitério de Turbinas girando pás orgânicas que sugam nuvens iônicas.",
                habEn: "Prowls the Turbine Graveyard spinning living blades to siphon ionic storm clouds.",
                tier: PlanetaryMonsterThreatTier.Elite, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
                minLv: 88, maxLv: 91, scale: 3.55f, hitR: 2.08f, sepR: 5.1f,
                aggroR: 29f, prefR: 12.2f,
                hp: 14400f, ward: 5050f, atk: 296f, sp: 418f, def: 132f, speed: 5.0f, turnRate: 3.7f,
                xp: 4260, jp: 1600, sov: 3380,
                priHex: "#5EF2FF", secHex: "#FF9F43", sigil: SigilStorm, orbital: false,
                BuildSkill("pm_sifao_turbina_vivo", 0, "Jato da Turbina Iônica", "Ionic Turbine Jet",
                    "Acelera as hélices lançando cone furioso de vento elétrico e faíscas.",
                    "Spins its living rotor blasting a furious cone of charged wind.",
                    "Contorne pelos lados quando as pás emitirem assobio agudo.",
                    "Circle off-axis once the turbine blades whine upward in pitch.",
                    PlanetaryMonsterSkillUxArchetype.LivingTurbineSiphon, PlanetaryMonsterSkillDelivery.ConeBreath,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Pressagio, 5.5f,
                    1.25f, 9.5f, 17.5f, 1.92f, 0f, false, "#5EF2FF", "#FF9F43"),
                BuildSkill("pm_sifao_turbina_vivo", 1, "Blindagem do Rotor Sobrecarga", "Overclocked Rotor Ward",
                    "Gira em rotação máxima erguendo escudo elétrico de alta resistência.",
                    "Overclocks rotor speed to surround itself in a dense storm ward.",
                    "Quebre o ritmo com ataques de impacto ou espere a desaceleração.",
                    "Break stance or wait for the rotor to spin back down.",
                    PlanetaryMonsterSkillUxArchetype.LivingTurbineSiphon, PlanetaryMonsterSkillDelivery.WardBastion,
                    PlanetaryMonsterAnimState.Defend, StatusEffectType.Protect, 6.0f,
                    1.20f, 15.0f, 18.0f, 0.0f, 0.42f, false, "#5EF2FF", "#FF9F43"),
                BuildSkill("pm_sifao_turbina_vivo", 2, "Maelstrom de Aspiração", "Intake Maelstrom",
                    "Puxa tudo à frente para dentro das pás terminando em explosão iônica.",
                    "Draws everything ahead toward its intake blades before bursting.",
                    "Corra para o flanco oposto para quebrar a corrente de sucção.",
                    "Sprint away diagonally to break the turbine suction cone.",
                    PlanetaryMonsterSkillUxArchetype.LivingTurbineSiphon, PlanetaryMonsterSkillDelivery.VortexPull,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Silence, 4.5f,
                    2.00f, 19.5f, 16.5f, 3.25f, 0f, true, "#5EF2FF", "#FF9F43")
            );

            // 25. pm_quilha_eletro_mare (Normal, 87-90, Hovering 0.55m, 2.80m, Storm, ElectroTideKeel, orbital hook)
            RegisterSpecies(
                id: "pm_quilha_eletro_mare", mapId: map, planetId: planet,
                namePt: "Quilha de Eletro-Maré", nameEn: "Electro-Tide Keel",
                titlePt: "LEME DO RAIO", titleEn: "LIGHTNING RUDDER",
                habPt: "Desliza sobre as pontes dos Cargueiros dos Refugiados conduzindo correntes de alta voltagem.",
                habEn: "Glides beside the Refugee Freighters channeling high-voltage currents along its keel.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Hovering, hoverH: 0.55f,
                minLv: 87, maxLv: 90, scale: 2.80f, hitR: 1.56f, sepR: 4.1f,
                aggroR: 25f, prefR: 6.2f,
                hp: 7950f, ward: 2640f, atk: 226f, sp: 298f, def: 108f, speed: 5.8f, turnRate: 4.8f,
                xp: 2160, jp: 810, sov: 1640,
                priHex: "#3EF5D6", secHex: "#7AA2FF", sigil: SigilStorm, orbital: true,
                BuildSkill("pm_quilha_eletro_mare", 0, "Corte de Eletro-Maré", "Electro-Tide Slash",
                    "Avança rasante ao convés deixando um rastro de faíscas azuladas.",
                    "Skims low across the deck in a crackling high-voltage lunge.",
                    "Saia da linha reta quando a barbatana traseira acender ciano.",
                    "Sidestep off the lane as the rear rudder fins flare cyan.",
                    PlanetaryMonsterSkillUxArchetype.ElectroTideKeel, PlanetaryMonsterSkillDelivery.LungeRush,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Slow, 4.5f,
                    1.00f, 8.5f, 14.5f, 1.66f, 0f, false, "#3EF5D6", "#7AA2FF"),
                BuildSkill("pm_quilha_eletro_mare", 1, "Arco de Alta Voltagem", "High-Voltage Arc",
                    "Libera múltiplos feixes de arco voltaico que paralisam escudos.",
                    "Fans crackling voltage arcs that disrupt guards and shields.",
                    "Deslize para trás da linha lateral durante a carga elétrica.",
                    "Rotate off the frontal arc while electricity gathers.",
                    PlanetaryMonsterSkillUxArchetype.ElectroTideKeel, PlanetaryMonsterSkillDelivery.MultiBeam,
                    PlanetaryMonsterAnimState.CastMagic, StatusEffectType.Disable, 3.2f,
                    1.15f, 10.5f, 16.5f, 1.54f, 0f, false, "#3EF5D6", "#7AA2FF"),
                BuildSkill("pm_quilha_eletro_mare", 2, "Maremoto Voltaico", "Voltaic Surge Nova",
                    "Mergulha sobre o solo detonando uma onda circular de choque iônico.",
                    "Slams flat against the deck unleashing a voltaic shockwave.",
                    "Afaste-se do anel azul elétrico antes do impacto final.",
                    "Clear the glowing blue surge ring before the slam strikes.",
                    PlanetaryMonsterSkillUxArchetype.ElectroTideKeel, PlanetaryMonsterSkillDelivery.GroundNova,
                    PlanetaryMonsterAnimState.Skill, StatusEffectType.Stun, 2.4f,
                    1.75f, 16.5f, 13.0f, 2.88f, 0f, true, "#3EF5D6", "#7AA2FF")
            );
        }

        private static PlanetaryMonsterSkillDef BuildSkill(
            string speciesId,
            int slotIndex,
            string namePt,
            string nameEn,
            string descPt,
            string descEn,
            string hintPt,
            string hintEn,
            PlanetaryMonsterSkillUxArchetype archetype,
            PlanetaryMonsterSkillDelivery delivery,
            PlanetaryMonsterAnimState animState,
            StatusEffectType status,
            float statusDurationSec,
            float castTimeSec,
            float cooldownSec,
            float rangeMeters,
            float damageMult,
            float grantsWardPct,
            bool isUltimate,
            string priHex,
            string secHex)
        {
            return new PlanetaryMonsterSkillDef
            {
                SkillId = $"{speciesId}_s{slotIndex + 1}",
                SlotIndex = slotIndex,
                NamePt = namePt,
                NameEn = nameEn,
                DescriptionPt = descPt,
                DescriptionEn = descEn,
                CounterplayHintPt = hintPt,
                CounterplayHintEn = hintEn,
                IconResourcePath = GetSkillIconResourcePath(speciesId, slotIndex),
                UxArchetype = archetype,
                DeliveryKind = delivery,
                AnimState = animState,
                StatusEffect = status,
                StatusDurationSec = statusDurationSec,
                CastTimeSec = castTimeSec,
                CooldownSec = cooldownSec,
                RangeMeters = rangeMeters,
                DamageMultiplier = damageMult,
                GrantsWardPct = grantsWardPct,
                IsUltimate = isUltimate,
                PrimaryHex = priHex,
                SecondaryHex = secHex
            };
        }

        private static void RegisterSpecies(
            string id,
            PlanetaryMonsterMapId mapId,
            string planetId,
            string namePt,
            string nameEn,
            string titlePt,
            string titleEn,
            string habPt,
            string habEn,
            PlanetaryMonsterThreatTier tier,
            PlanetaryMonsterLocomotionMode loco,
            float hoverH,
            int minLv,
            int maxLv,
            float scale,
            float hitR,
            float sepR,
            float aggroR,
            float prefR,
            float hp,
            float ward,
            float atk,
            float sp,
            float def,
            float speed,
            float turnRate,
            int xp,
            int jp,
            int sov,
            string priHex,
            string secHex,
            string sigil,
            bool orbital,
            PlanetaryMonsterSkillDef s1,
            PlanetaryMonsterSkillDef s2,
            PlanetaryMonsterSkillDef s3)
        {
            RegisterSpeciesInternal(
                id, mapId, planetId, namePt, nameEn, titlePt, titleEn, habPt, habEn,
                tier, loco, hoverH, minLv, maxLv, scale, hitR, sepR, aggroR, prefR,
                hp, ward, atk, sp, def, speed, turnRate, xp, jp, sov,
                priHex, secHex, sigil, orbital,
                new List<PlanetaryMonsterSkillDef>(3) { s1, s2, s3 });
        }

        private static void RegisterApexSpecies(
            string id,
            PlanetaryMonsterMapId mapId,
            string planetId,
            string namePt,
            string nameEn,
            string titlePt,
            string titleEn,
            string habPt,
            string habEn,
            PlanetaryMonsterThreatTier tier,
            PlanetaryMonsterLocomotionMode loco,
            float hoverH,
            int minLv,
            int maxLv,
            float scale,
            float hitR,
            float sepR,
            float aggroR,
            float prefR,
            float hp,
            float ward,
            float atk,
            float sp,
            float def,
            float speed,
            float turnRate,
            int xp,
            int jp,
            int sov,
            string priHex,
            string secHex,
            string sigil,
            bool orbital,
            PlanetaryMonsterSkillDef s1,
            PlanetaryMonsterSkillDef s2,
            PlanetaryMonsterSkillDef s3,
            PlanetaryMonsterSkillDef s4,
            PlanetaryMonsterSkillDef s5,
            PlanetaryMonsterSkillDef s6)
        {
            RegisterSpeciesInternal(
                id, mapId, planetId, namePt, nameEn, titlePt, titleEn, habPt, habEn,
                tier, loco, hoverH, minLv, maxLv, scale, hitR, sepR, aggroR, prefR,
                hp, ward, atk, sp, def, speed, turnRate, xp, jp, sov,
                priHex, secHex, sigil, orbital,
                new List<PlanetaryMonsterSkillDef>(6) { s1, s2, s3, s4, s5, s6 });
        }

        private static void RegisterSpeciesInternal(
            string id,
            PlanetaryMonsterMapId mapId,
            string planetId,
            string namePt,
            string nameEn,
            string titlePt,
            string titleEn,
            string habPt,
            string habEn,
            PlanetaryMonsterThreatTier tier,
            PlanetaryMonsterLocomotionMode loco,
            float hoverH,
            int minLv,
            int maxLv,
            float scale,
            float hitR,
            float sepR,
            float aggroR,
            float prefR,
            float hp,
            float ward,
            float atk,
            float sp,
            float def,
            float speed,
            float turnRate,
            int xp,
            int jp,
            int sov,
            string priHex,
            string secHex,
            string sigil,
            bool orbital,
            List<PlanetaryMonsterSkillDef> skills)
        {
            var species = new PlanetaryMonsterSpeciesDef
            {
                SpeciesId = id,
                MapId = mapId,
                PlanetId = planetId,
                NamePt = namePt,
                NameEn = nameEn,
                TitlePt = titlePt,
                TitleEn = titleEn,
                HabitatNotePt = habPt,
                HabitatNoteEn = habEn,
                ThreatTier = tier,
                LocomotionMode = loco,
                HoverHeightMeters = hoverH,
                MinLevel = minLv,
                MaxLevel = maxLv,
                ScaleMeters = scale,
                HitRadiusMeters = hitR,
                SeparationRadiusMeters = sepR,
                AggroRangeMeters = aggroR,
                PreferredCombatRangeMeters = prefR,
                MaxHp = Math.Max(1f, (float)Math.Round(hp * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier)),
                MaxWard = ward,
                Attack = atk,
                SkillPower = sp,
                Defense = def,
                MoveSpeed = speed,
                TurnRateRad = turnRate,
                BaseXpReward = xp,
                BaseJpReward = jp,
                BaseSovereignsReward = sov,
                PrimaryHex = priHex,
                SecondaryHex = secHex,
                SigilResourcePath = sigil,
                ModelResourcePath = $"{ModelsRoot}/{id}",
                TexturePrefix = $"{TexturesRoot}/tex_{id}",
                PortraitResourcePath = $"{PortraitsRoot}/portrait_{id}",
                SpawnCountPerMap = GetSpawnCountForTier(tier),
                SupportsOrbitalVariant = orbital,
                Skills = skills
            };

            _species.Add(species);
            _speciesById[id] = species;

            if (!_speciesByMap.TryGetValue(mapId, out var mapList))
            {
                mapList = new List<PlanetaryMonsterSpeciesDef>(8);
                _speciesByMap[mapId] = mapList;
            }
            mapList.Add(species);

            for (int i = 0; i < species.Skills.Count; i++)
            {
                var sk = species.Skills[i];
                _skills.Add(sk);
                _skillsById[sk.SkillId] = sk;
            }
        }
    }
}
