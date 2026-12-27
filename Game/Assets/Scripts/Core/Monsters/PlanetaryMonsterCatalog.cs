using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Monsters
{
    public enum PlanetaryMonsterMapId
    {
        FerrumIX = 0,
        NoZero = 1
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
        VolcanicBasaltHound = 19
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
    /// Catálogo oficial dos 16 Monstros Planetários AAA articulados (Mapas 3 e 4: Ferrum-IX e Nó-Zero)
    /// e suas 48 habilidades únicas. Core puro (zero UnityEngine, zero emojis Unicode).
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

        public const int NormalSpawnCount = 3;
        public const int EliteSpawnCount = 2;
        public const int ApexSpawnCount = 1;

        private static readonly List<PlanetaryMonsterSpeciesDef> _species = new List<PlanetaryMonsterSpeciesDef>(16);
        private static readonly List<PlanetaryMonsterSkillDef> _skills = new List<PlanetaryMonsterSkillDef>(48);
        private static readonly List<PlanetaryMonsterSpeciesDef> _ferrumSpecies = new List<PlanetaryMonsterSpeciesDef>(8);
        private static readonly List<PlanetaryMonsterSpeciesDef> _noZeroSpecies = new List<PlanetaryMonsterSpeciesDef>(8);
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
            return mapId == PlanetaryMonsterMapId.FerrumIX ? _ferrumSpecies : _noZeroSpecies;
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

        public static string GetSkillIconResourcePath(string speciesId, int slot0To2)
        {
            int clamped = slot0To2 < 0 ? 0 : (slot0To2 > 2 ? 2 : slot0To2);
            return $"{SkillsRoot}/icon_{speciesId}_s{clamped + 1}";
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
            _ferrumSpecies.Clear();
            _noZeroSpecies.Clear();
            _speciesById.Clear();
            _skillsById.Clear();

            RegisterFerrumIXSpecies();
            RegisterNoZeroSpecies();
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

            // 4. pm_esfinge_mariposa (Normal, 26-29, Grounded, 2.6m, Ossuary, MothDustVeil, orbital hook)
            RegisterSpecies(
                id: "pm_esfinge_mariposa", mapId: map, planetId: planet,
                namePt: "Esfinge-Mariposa de Osso", nameEn: "Bone Moth Sphinx",
                titlePt: "TECELÃ DA POEIRA", titleEn: "DUST VEIL WEAVER",
                habPt: "Revoa baixo sobre fendas sulfúricas espalhando escamas ofuscantes.",
                habEn: "Flits low over sulfur rifts dusting challengers in blinding scales.",
                tier: PlanetaryMonsterThreatTier.Normal, loco: PlanetaryMonsterLocomotionMode.Grounded, hoverH: 0f,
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
                    1.20f, 11.5f, 11.5f, 1.50f, 0f, false, "#FF4A6E", "#FFB703"),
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
            RegisterSpecies(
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
                    2.15f, 21.0f, 16.5f, 3.15f, 0f, true, "#FF5E2B", "#FFE169")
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
            RegisterSpecies(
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
                    2.20f, 22.0f, 18.0f, 3.35f, 0f, true, "#FF9CE6", "#5EF2FF")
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
                MaxHp = hp,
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
                Skills = new List<PlanetaryMonsterSkillDef>(3) { s1, s2, s3 }
            };

            _species.Add(species);
            _speciesById[id] = species;

            if (mapId == PlanetaryMonsterMapId.FerrumIX)
                _ferrumSpecies.Add(species);
            else
                _noZeroSpecies.Add(species);

            for (int i = 0; i < species.Skills.Count; i++)
            {
                var sk = species.Skills[i];
                _skills.Add(sk);
                _skillsById[sk.SkillId] = sk;
            }
        }
    }
}
