using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    public enum SpaceMonsterThreatTier
    {
        Normal = 0,
        Elite = 1,
        ApexBoss = 2
    }

    public enum SpaceMonsterAnimState
    {
        Spawn = 0,
        Idle = 1,
        Move = 2,
        Attack = 3,
        Skill = 4,
        Death = 5
    }

    public enum SpaceMonsterSkillDelivery
    {
        HomingBarrage = 0,
        SweepingBeam = 1,
        ShockwaveNova = 2,
        GravityTether = 3,
        InkCloudZone = 4,
        LungeAmbush = 5,
        MeteorSwarm = 6,
        ShieldRegenSpores = 7,
        PetalVortex = 8,
        SixSealVolley = 9
    }

    public enum SpaceMonsterStatusEffect
    {
        None = 0,
        Slow = 1,
        EmpDisrupt = 2,
        GravityPull = 3,
        InkBlind = 4,
        PlasmaBurn = 5,
        ShieldDrain = 6,
        ArmorSunder = 7,
        ChronoDistort = 8,
        SonicPush = 9,
        BlossomBarrage = 10,
        BarrierRegen = 11
    }

    public enum SpaceMonsterSkillUxArchetype
    {
        AbyssalLure = 0,
        PhantomMedusa = 1,
        KrakenInk = 2,
        CelestialFeather = 3,
        ThalassoTide = 4,
        VeilAurora = 5,
        HyperboreanCryo = 6,
        ObsidianMagma = 7,
        SakuraMandala = 8,
        VoidHierophantSixSeals = 9,
        CosmicNebulaCataclysm = 10
    }

    [Serializable]
    public sealed class SpaceMonsterSkillDef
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
        public SpaceMonsterSkillUxArchetype UxArchetype;
        public SpaceMonsterSkillDelivery DeliveryKind;
        public SpaceMonsterStatusEffect StatusEffect;
        public float CastTimeSec;
        public float CooldownSec;
        public float RangeMeters;
        public float DamageMultiplier;
        public float ShieldPierce01;
        public float StatusDurationSec;
        public bool IsUltimate;
        public string PrimaryHex;
        public string SecondaryHex;
    }

    [Serializable]
    public sealed class SpaceMonsterSpeciesDef
    {
        public string SpeciesId;
        public string NamePt;
        public string NameEn;
        public string TitlePt;
        public string TitleEn;
        public SpaceMonsterThreatTier ThreatTier;
        public int MinLevel;
        public int MaxLevel;
        public float ScaleMeters;
        public float HitRadiusMeters;
        public float SeparationRadiusMeters;
        public float AggroRangeMeters;
        public float PreferredCombatRangeMeters;
        public float MaxHp;
        public float MaxBioShield;
        public float ShieldRegenPerSec;
        public float Attack;
        public float SkillPower;
        public float Defense;
        public float MoveSpeed;
        public float TurnRateRad;
        public float MinZoneRadius;
        public float MaxZoneRadius;
        public int BaseXpReward;
        public int BaseJpReward;
        public int BaseSovereignsReward;
        public int BaseCrystalDustReward;
        public float BlueprintDropChance;
        public string PrimaryHex;
        public string SecondaryHex;
        public string SigilResourcePath;
        public string ModelResourcePath;
        public string PortraitResourcePath;
        public string HabitatNotePt;
        public string HabitatNoteEn;
        public List<SpaceMonsterSkillDef> Skills = new List<SpaceMonsterSkillDef>(3);

        public SpaceMonsterSkillDef GetSkill(int index)
        {
            if (Skills == null || index < 0 || index >= Skills.Count) return null;
            return Skills[index];
        }
    }

    /// <summary>
    /// Catalogo oficial dos 11 Monstros Espaciais Cosmicos e suas 33 habilidades unicas (Core puro, zero UnityEngine).
    /// </summary>
    public static class SpaceMonsterCatalog
    {
        public const string ModelsRoot = "Models/SpaceMonsters";
        public const string TexturesRoot = "Textures/SpaceMonsters";
        public const string SkillsRoot = "Textures/UI/SpaceMonsters/Skills";
        public const string PortraitsRoot = "Textures/UI/SpaceMonsters/Portraits";
        public const string FramesRoot = "Textures/UI/SpaceMonsters/Frames";
        public const string VfxRoot = "Textures/UI/SpaceMonsters/Vfx";

        public const string FrameThreatCastBar = FramesRoot + "/frame_sm_threat_castbar";
        public const string FrameTargetSkillsTray = FramesRoot + "/frame_sm_target_skills_tray";
        public const string FramePortraitBezel = FramesRoot + "/frame_sm_portrait_bezel";

        public const string SigilAbyssal = VfxRoot + "/vfx_sm_sigil_abyssal";
        public const string SigilCelestial = VfxRoot + "/vfx_sm_sigil_celestial";
        public const string SigilVoid = VfxRoot + "/vfx_sm_sigil_void";
        public const string SigilSakura = VfxRoot + "/vfx_sm_sigil_sakura";
        public const string SigilObsidian = VfxRoot + "/vfx_sm_sigil_obsidian";

        public const int NormalSpawnCount = 4;
        public const int EliteSpawnCount = 3;
        public const int ApexBossSpawnCount = 2;
        public const float MaxLevelStatScale = 1.38f;

        /// <summary>
        /// Escala linear de atributos por nivel (1.00x em MinLevel ate 1.38x em MaxLevel),
        /// alinhada ao escalonamento de MaxHp e MaxBioShield em runtime.
        /// </summary>
        public static float ComputeLevelStatScale(SpaceMonsterSpeciesDef def, int level)
        {
            if (def == null || def.MaxLevel <= def.MinLevel) return 1f;
            float ratio = (level - def.MinLevel) / (float)(def.MaxLevel - def.MinLevel);
            if (ratio < 0f) ratio = 0f;
            else if (ratio > 1f) ratio = 1f;
            return 1f + (MaxLevelStatScale - 1f) * ratio;
        }

        /// <summary>
        /// Retorna a Defesa escalada pelo nivel do monstro preservando Defense como valor base em MinLevel.
        /// </summary>
        public static float ComputeScaledDefense(SpaceMonsterSpeciesDef def, int level)
        {
            if (def == null || def.Defense <= 0f) return 0f;
            return def.Defense * ComputeLevelStatScale(def, level);
        }

        /// <summary>
        /// Retorna a regeneracao de bioescudo (por seg) escalada pelo nivel, acompanhando MaxBioShield.
        /// </summary>
        public static float ComputeScaledShieldRegen(SpaceMonsterSpeciesDef def, int level)
        {
            if (def == null || def.ShieldRegenPerSec <= 0f) return 0f;
            return def.ShieldRegenPerSec * ComputeLevelStatScale(def, level);
        }

        private static readonly List<SpaceMonsterSpeciesDef> _species = new List<SpaceMonsterSpeciesDef>(11);
        private static readonly List<SpaceMonsterSkillDef> _skills = new List<SpaceMonsterSkillDef>(33);
        private static readonly Dictionary<string, SpaceMonsterSpeciesDef> _speciesById =
            new Dictionary<string, SpaceMonsterSpeciesDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, SpaceMonsterSkillDef> _skillsById =
            new Dictionary<string, SpaceMonsterSkillDef>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyList<SpaceMonsterSpeciesDef> AllSpecies
        {
            get
            {
                EnsureInitialized();
                return _species;
            }
        }

        public static IReadOnlyList<SpaceMonsterSkillDef> AllSkills
        {
            get
            {
                EnsureInitialized();
                return _skills;
            }
        }

        public static int TotalExpectedSpawnCount
        {
            get
            {
                EnsureInitialized();
                int total = 0;
                for (int i = 0; i < _species.Count; i++)
                    total += GetSpawnCountForSpecies(_species[i]);
                return total;
            }
        }

        public static SpaceMonsterSpeciesDef GetSpecies(string speciesId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            return _speciesById.TryGetValue(speciesId.Trim(), out var def) ? def : null;
        }

        public static SpaceMonsterSkillDef GetSkill(string skillId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(skillId)) return null;
            return _skillsById.TryGetValue(skillId.Trim(), out var def) ? def : null;
        }

        public static int GetSpawnCountForSpecies(SpaceMonsterSpeciesDef def)
        {
            if (def == null) return 0;
            switch (def.ThreatTier)
            {
                case SpaceMonsterThreatTier.Normal: return NormalSpawnCount;
                case SpaceMonsterThreatTier.Elite: return EliteSpawnCount;
                case SpaceMonsterThreatTier.ApexBoss: return ApexBossSpawnCount;
                default: return NormalSpawnCount;
            }
        }

        public static string FormatThreatLabel(SpaceMonsterThreatTier tier, bool isPortuguese)
        {
            switch (tier)
            {
                case SpaceMonsterThreatTier.Normal:
                    return isPortuguese ? "AMEACA NORMAL" : "NORMAL THREAT";
                case SpaceMonsterThreatTier.Elite:
                    return isPortuguese ? "PREDADOR ELITE" : "ELITE PREDATOR";
                case SpaceMonsterThreatTier.ApexBoss:
                    return isPortuguese ? "CHEFE APEX" : "APEX BOSS";
                default:
                    return isPortuguese ? "HOSTIL" : "HOSTILE";
            }
        }

        public static string FormatStatusLabel(SpaceMonsterStatusEffect effect, bool isPortuguese)
        {
            switch (effect)
            {
                case SpaceMonsterStatusEffect.Slow:
                    return isPortuguese ? "LENTIDAO" : "SLOW";
                case SpaceMonsterStatusEffect.EmpDisrupt:
                    return isPortuguese ? "RUPTURA PEM" : "EMP DISRUPT";
                case SpaceMonsterStatusEffect.GravityPull:
                    return isPortuguese ? "ATRACAO GRAV." : "GRAVITY PULL";
                case SpaceMonsterStatusEffect.InkBlind:
                    return isPortuguese ? "CEGUEIRA COSMICA" : "INK BLIND";
                case SpaceMonsterStatusEffect.PlasmaBurn:
                    return isPortuguese ? "QUEIMADURA PLASMA" : "PLASMA BURN";
                case SpaceMonsterStatusEffect.ShieldDrain:
                    return isPortuguese ? "DRENO DE ESCUDO" : "SHIELD DRAIN";
                case SpaceMonsterStatusEffect.ArmorSunder:
                    return isPortuguese ? "QUEBRA DE CASCO" : "ARMOR SUNDER";
                case SpaceMonsterStatusEffect.ChronoDistort:
                    return isPortuguese ? "DISTORCAO CRONO" : "CHRONO DISTORT";
                case SpaceMonsterStatusEffect.SonicPush:
                    return isPortuguese ? "IMPULSO SONICO" : "SONIC PUSH";
                case SpaceMonsterStatusEffect.BlossomBarrage:
                    return isPortuguese ? "SARABANDA ASTRAL" : "BLOSSOM BARRAGE";
                case SpaceMonsterStatusEffect.BarrierRegen:
                    return isPortuguese ? "REGEN. BIOESCUDO" : "BARRIER REGEN";
                default:
                    return isPortuguese ? "NENHUM" : "NONE";
            }
        }

        public static string GetSkillIconResourcePath(string speciesId, int slot0To2)
        {
            int clampedSlot = slot0To2 < 0 ? 0 : (slot0To2 > 2 ? 2 : slot0To2);
            return $"{SkillsRoot}/icon_{speciesId}_s{clampedSlot + 1}";
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _species.Clear();
            _skills.Clear();
            _speciesById.Clear();
            _skillsById.Clear();

            // 1. sm_alien_fish (Normal Lv 8-16)
            RegisterSpecies(
                id: "sm_alien_fish",
                namePt: "Pescador Abissal do Vacuo",
                nameEn: "Abyssal Void Angler",
                titlePt: "CACADOR BIOLUMINESCENTE",
                titleEn: "BIOLUMINESCENT HUNTER",
                tier: SpaceMonsterThreatTier.Normal,
                minLv: 8, maxLv: 16,
                scale: 28f, hitR: 16f, sepR: 115f,
                aggroRange: 520f, prefRange: 170f,
                hp: 1650f, shield: 550f, shieldRegen: 22f,
                atk: 44f, sp: 58f, def: 20f, speed: 46f, turnRate: 2.15f,
                minZone: 2900f, maxZone: 5600f,
                xp: 420, jp: 160, sov: 320, dust: 24, bpChance: 0.04f,
                priHex: "#00F0FF", secHex: "#1066FF",
                sigilPath: SigilAbyssal,
                habPt: "Patrulha as orbitas internas escuras entre 2.900m e 5.600m.",
                habEn: "Patrols dark inner orbits between 2,900m and 5,600m.",
                BuildSkill("sm_alien_fish", 0, "Isca Bioluminescente", "Bioluminescent Lure",
                    "Projeta uma lanterna do vacuo que puxa a nave para o centro da armadilha.",
                    "Projects a void lantern beam that tugs the ship toward the ambush center.",
                    "Use impulso lateral ou turbo para romper o feixe gravitacional.",
                    "Strafe laterally or burst-boost to snap the gravity tether.",
                    SpaceMonsterSkillUxArchetype.AbyssalLure, SpaceMonsterSkillDelivery.GravityTether,
                    SpaceMonsterStatusEffect.GravityPull, 1.15f, 8.5f, 440f, 1.15f, 0.25f, 3.0f, false, "#00F0FF", "#1066FF"),
                BuildSkill("sm_alien_fish", 1, "Rajada de Espinhos Abissais", "Abyssal Spine Barrage",
                    "Dispara espinhos ionizados teleguiados que superaquecem o casco.",
                    "Fires homing ionized spines that superheat ship armor.",
                    "Execute rolamento evasivo no instante do lancamento.",
                    "Roll sideways and boost perpendicular at launch.",
                    SpaceMonsterSkillUxArchetype.AbyssalLure, SpaceMonsterSkillDelivery.HomingBarrage,
                    SpaceMonsterStatusEffect.PlasmaBurn, 0.95f, 7.0f, 520f, 1.35f, 0.20f, 4.0f, false, "#00F0FF", "#1066FF"),
                BuildSkill("sm_alien_fish", 2, "Mordida do Abismo Espectral", "Spectral Abyss Bite",
                    "Avanco veloz com mandibulas de plasma que estilhacam a blindagem.",
                    "High-speed ambush lunge with plasma jaws that sunder armor.",
                    "Afaste-se da linha frontal ao ver o sigilo abissal acender.",
                    "Clear the forward lunge lane when the abyssal sigil flares.",
                    SpaceMonsterSkillUxArchetype.AbyssalLure, SpaceMonsterSkillDelivery.LungeAmbush,
                    SpaceMonsterStatusEffect.ArmorSunder, 1.55f, 14.0f, 390f, 2.25f, 0.35f, 5.0f, true, "#00F0FF", "#1066FF")
            );

            // 2. sm_phantom_jellyfish (Normal Lv 10-20)
            RegisterSpecies(
                id: "sm_phantom_jellyfish",
                namePt: "Medusa Espectral do Eter",
                nameEn: "Phantom Reaper Jellyfish",
                titlePt: "DRIFTER DE DESFASE",
                titleEn: "PHASE DRIFTER",
                tier: SpaceMonsterThreatTier.Normal,
                minLv: 10, maxLv: 20,
                scale: 32f, hitR: 18f, sepR: 125f,
                aggroRange: 560f, prefRange: 210f,
                hp: 1850f, shield: 980f, shieldRegen: 38f,
                atk: 48f, sp: 68f, def: 18f, speed: 38f, turnRate: 1.85f,
                minZone: 3100f, maxZone: 6800f,
                xp: 510, jp: 195, sov: 390, dust: 30, bpChance: 0.05f,
                priHex: "#FF9CE6", secHex: "#55F7FF",
                sigilPath: SigilAbyssal,
                habPt: "Flutua em correntes ionicas etereas entre 3.100m e 6.800m.",
                habEn: "Drifts along ethereal ion currents between 3,100m and 6,800m.",
                BuildSkill("sm_phantom_jellyfish", 0, "Chicote de Neutrons", "Neutron Whip",
                    "Tentaculos carregados disparam pulsos eletricos que perturbam sistemas.",
                    "Charged tentacles whip homing neutron pulses that disrupt ship systems.",
                    "Mantenha distancia media e altere altitude para desviar.",
                    "Hold mid-range and change altitude to break tracking.",
                    SpaceMonsterSkillUxArchetype.PhantomMedusa, SpaceMonsterSkillDelivery.HomingBarrage,
                    SpaceMonsterStatusEffect.EmpDisrupt, 1.05f, 7.5f, 540f, 1.25f, 0.30f, 3.0f, false, "#FF9CE6", "#55F7FF"),
                BuildSkill("sm_phantom_jellyfish", 1, "Pulso Fantasma de Desfase", "Phantom Phase Pulse",
                    "Onda translucida expandida que drena diretamente os escudos da nave.",
                    "Expanding phase wave that directly siphons shield charge.",
                    "Recue alem do raio do anel brilhante antes do estalo.",
                    "Back out beyond the glowing ring before detonation.",
                    SpaceMonsterSkillUxArchetype.PhantomMedusa, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.ShieldDrain, 1.35f, 10.0f, 360f, 1.45f, 0.55f, 4.0f, false, "#FF9CE6", "#55F7FF"),
                BuildSkill("sm_phantom_jellyfish", 2, "Veu da Medusa Espectral", "Spectral Medusa Veil",
                    "Explosao harmonica eterea que desacelera propulsores e causa alto dano.",
                    "Ethereal dome burst that slows thrusters and deals heavy shock damage.",
                    "Ative contramedida defensiva ou saia da aura antes da conclusao.",
                    "Trigger defensive boost or exit the veil dome before cast finishes.",
                    SpaceMonsterSkillUxArchetype.PhantomMedusa, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.Slow, 1.75f, 15.0f, 430f, 2.35f, 0.40f, 5.0f, true, "#FF9CE6", "#55F7FF")
            );

            // 3. sm_space_cephalopod (Normal Lv 14-24)
            RegisterSpecies(
                id: "sm_space_cephalopod",
                namePt: "Kraken Estelar do Abismo",
                nameEn: "Abyssal Space Cephalopod",
                titlePt: "TECELAO DA TINTA COSMICA",
                titleEn: "COSMIC INK WEAVER",
                tier: SpaceMonsterThreatTier.Normal,
                minLv: 14, maxLv: 24,
                scale: 38f, hitR: 22f, sepR: 145f,
                aggroRange: 600f, prefRange: 205f,
                hp: 2700f, shield: 920f, shieldRegen: 34f,
                atk: 56f, sp: 74f, def: 26f, speed: 42f, turnRate: 1.75f,
                minZone: 3800f, maxZone: 7800f,
                xp: 660, jp: 245, sov: 520, dust: 38, bpChance: 0.06f,
                priHex: "#38B6FF", secHex: "#6F2BFF",
                sigilPath: SigilAbyssal,
                habPt: "Vaga por bolsões densos do sistema medio entre 3.800m e 7.800m.",
                habEn: "Haunts dense mid-system pockets between 3,800m and 7,800m.",
                BuildSkill("sm_space_cephalopod", 0, "Nuvem de Tinta Gravitacional", "Gravitational Ink Cloud",
                    "Libera uma nuvem violeta que ofusca sensores e reduz a visibilidade.",
                    "Releases a violet ink zone that blinds targeting sensors.",
                    "Saia da nuvem rapidamente guiando-se pela borda externa.",
                    "Fly out of the ink sphere immediately using thruster boost.",
                    SpaceMonsterSkillUxArchetype.KrakenInk, SpaceMonsterSkillDelivery.InkCloudZone,
                    SpaceMonsterStatusEffect.InkBlind, 1.15f, 9.5f, 480f, 1.20f, 0.25f, 4.5f, false, "#38B6FF", "#6F2BFF"),
                BuildSkill("sm_space_cephalopod", 1, "Aperto Tentacular do Vacuo", "Void Tentacle Grasp",
                    "Correntes gravitacionais prendem e puxam a nave contra o kraken.",
                    "Gravitational tentacle locks pull the ship inward toward the kraken.",
                    "Use turbo em angulo reto para quebrar o aperto.",
                    "Boost at a sharp right angle to escape the tether pull.",
                    SpaceMonsterSkillUxArchetype.KrakenInk, SpaceMonsterSkillDelivery.GravityTether,
                    SpaceMonsterStatusEffect.GravityPull, 1.25f, 10.5f, 470f, 1.40f, 0.30f, 3.5f, false, "#38B6FF", "#6F2BFF"),
                BuildSkill("sm_space_cephalopod", 2, "Turbilhao do Kraken Cosmico", "Cosmic Kraken Maelstrom",
                    "Vortice colossal esmaga escudos e trinca a blindagem em grande area.",
                    "Colossal whirlpool nova crushes shields and sunders hull plating.",
                    "Mantenha distancia acima de 530m durante a canalizacao.",
                    "Stay outside 530m while the maelstrom ring charges.",
                    SpaceMonsterSkillUxArchetype.KrakenInk, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.ArmorSunder, 1.85f, 16.0f, 460f, 2.50f, 0.45f, 5.5f, true, "#38B6FF", "#6F2BFF")
            );

            // 4. sm_celestial_bird (Elite Lv 18-30)
            RegisterSpecies(
                id: "sm_celestial_bird",
                namePt: "Fenix Astral do Zenite",
                nameEn: "Celestial Zenith Roc",
                titlePt: "GUARDIA DAS CORRENTES SOLARES",
                titleEn: "SOLAR CURRENT GUARDIAN",
                tier: SpaceMonsterThreatTier.Elite,
                minLv: 18, maxLv: 30,
                scale: 44f, hitR: 24f, sepR: 165f,
                aggroRange: 720f, prefRange: 260f,
                hp: 4200f, shield: 1650f, shieldRegen: 58f,
                atk: 72f, sp: 94f, def: 32f, speed: 74f, turnRate: 2.55f,
                minZone: 3400f, maxZone: 8200f,
                xp: 1240, jp: 460, sov: 980, dust: 72, bpChance: 0.12f,
                priHex: "#7B61FF", secHex: "#2AF598",
                sigilPath: SigilCelestial,
                habPt: "Cruza ventos solares rapidos entre 3.400m e 8.200m.",
                habEn: "Soars across high-speed solar winds between 3,400m and 8,200m.",
                BuildSkill("sm_celestial_bird", 0, "Chuva de Plumas Estelares", "Star Feather Rain",
                    "Salva precisa de plumas incandescentes teleguiadas em arco.",
                    "Volley of razor-sharp iridescent star feathers curving toward the target.",
                    "Voe em espiral fechada para despistar as plumas.",
                    "Bank in a tight spiral to out-turn the homing feathers.",
                    SpaceMonsterSkillUxArchetype.CelestialFeather, SpaceMonsterSkillDelivery.HomingBarrage,
                    SpaceMonsterStatusEffect.None, 0.90f, 6.5f, 640f, 1.40f, 0.25f, 0f, false, "#7B61FF", "#2AF598"),
                BuildSkill("sm_celestial_bird", 1, "Vendaval de Vento Solar", "Solar Wind Gale",
                    "Pulso sonoro alado repele a nave instantaneamente para fora da trajetoria.",
                    "Instant wing sonic pulse knocks the ship radially off course.",
                    "Compense com freio inercial e estabilizador de voo.",
                    "Counteract with inertial braking and flight assist stabilization.",
                    SpaceMonsterSkillUxArchetype.CelestialFeather, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.SonicPush, 1.20f, 9.5f, 480f, 1.50f, 0.30f, 2.5f, false, "#7B61FF", "#2AF598"),
                BuildSkill("sm_celestial_bird", 2, "Supernova do Zenite", "Zenith Supernova",
                    "Mergulho meteórico envolto em fogo estelar que incendeia o alvo.",
                    "Blazing astral dive bursting into starlight that ignites hull armor.",
                    "Desvie verticalmente quando as asas se fecharem para o mergulho.",
                    "Evade vertically as the wings fold for the dive.",
                    SpaceMonsterSkillUxArchetype.CelestialFeather, SpaceMonsterSkillDelivery.LungeAmbush,
                    SpaceMonsterStatusEffect.PlasmaBurn, 1.65f, 14.5f, 560f, 2.65f, 0.40f, 5.0f, true, "#7B61FF", "#2AF598")
            );

            // 5. sm_thalassodraco (Elite Lv 22-34)
            RegisterSpecies(
                id: "sm_thalassodraco",
                namePt: "Thalassodraco Emplumado",
                nameEn: "Plumed Thalassodraco",
                titlePt: "MARECHAL DOS MARES ESTELARES",
                titleEn: "MARSHAL OF STAR SEAS",
                tier: SpaceMonsterThreatTier.Elite,
                minLv: 22, maxLv: 34,
                scale: 48f, hitR: 26f, sepR: 175f,
                aggroRange: 760f, prefRange: 255f,
                hp: 5100f, shield: 1900f, shieldRegen: 68f,
                atk: 82f, sp: 102f, def: 38f, speed: 66f, turnRate: 2.30f,
                minZone: 4600f, maxZone: 9600f,
                xp: 1520, jp: 560, sov: 1220, dust: 88, bpChance: 0.14f,
                priHex: "#FF4D6D", secHex: "#FFD166",
                sigilPath: SigilCelestial,
                habPt: "Domina corredores orbitais intermediarios entre 4.600m e 9.600m.",
                habEn: "Dominates intermediate orbital corridors between 4,600m and 9,600m.",
                BuildSkill("sm_thalassodraco", 0, "Jato de Plasma Abissal", "Abyssal Plasma Jet",
                    "Feixe carmesim-dourado que varre o espaco a frente do dragao.",
                    "Sweeping crimson-gold plasma jet that torches targets in front.",
                    "Circule por baixo ou pelos flancos do cone frontal.",
                    "Orbit underneath or flank outside the frontal beam sweep.",
                    SpaceMonsterSkillUxArchetype.ThalassoTide, SpaceMonsterSkillDelivery.SweepingBeam,
                    SpaceMonsterStatusEffect.PlasmaBurn, 1.25f, 8.5f, 650f, 1.60f, 0.30f, 4.5f, false, "#FF4D6D", "#FFD166"),
                BuildSkill("sm_thalassodraco", 1, "Asas de Correnteza Cosmica", "Cosmic Current Wings",
                    "Rajadas hidromagneticas desaceleram a nave durante o combate.",
                    "Hydromagnetic wing bolts chill engines and slow maneuvering.",
                    "Use turbo breve para compensar a perda de velocidade.",
                    "Feather afterburner to preserve turning momentum.",
                    SpaceMonsterSkillUxArchetype.ThalassoTide, SpaceMonsterSkillDelivery.HomingBarrage,
                    SpaceMonsterStatusEffect.Slow, 1.05f, 9.0f, 600f, 1.45f, 0.25f, 4.0f, false, "#FF4D6D", "#FFD166"),
                BuildSkill("sm_thalassodraco", 2, "Rugido do Marechal Marinho", "Sea Marshal Roar",
                    "Rugido concentrico de plasma que rasga blindagens em larga escala.",
                    "Concentric shockwave roar that tears apart hull armor at range.",
                    "Dispare afastamento antes que o anel dourado alcance o apice.",
                    "Pull clear before the gold shock ring reaches peak expansion.",
                    SpaceMonsterSkillUxArchetype.ThalassoTide, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.ArmorSunder, 1.85f, 16.0f, 520f, 2.75f, 0.45f, 6.0f, true, "#FF4D6D", "#FFD166")
            );

            // 6. sm_whale_veil (Elite Lv 24-38)
            RegisterSpecies(
                id: "sm_whale_veil",
                namePt: "Baleia do Veu Cristalino",
                nameEn: "Whale of the Crystal Veil",
                titlePt: "LEVIATA DO JARDIM ESTELAR",
                titleEn: "STAR GARDEN LEVIATHAN",
                tier: SpaceMonsterThreatTier.Elite,
                minLv: 24, maxLv: 38,
                scale: 68f, hitR: 36f, sepR: 220f,
                aggroRange: 800f, prefRange: 300f,
                hp: 7400f, shield: 3400f, shieldRegen: 115f,
                atk: 76f, sp: 118f, def: 46f, speed: 30f, turnRate: 1.15f,
                minZone: 5200f, maxZone: 11400f,
                xp: 1850, jp: 680, sov: 1480, dust: 112, bpChance: 0.16f,
                priHex: "#45F3FF", secHex: "#FF8F70",
                sigilPath: SigilCelestial,
                habPt: "Migra majestosamente em grandes arcos entre 5.200m e 11.400m.",
                habEn: "Migrates majestically in sweeping arcs between 5,200m and 11,400m.",
                BuildSkill("sm_whale_veil", 0, "Canto Harmonico do Veu", "Harmonic Veil Song",
                    "Pulso sonoro cristalino repele naves proximas com impulso imediato.",
                    "Instant crystalline sonic pulse hurls nearby ships outward.",
                    "Reaproxime em diagonal logo apos o pulso passar.",
                    "Cut back in diagonally right after the resonance wave passes.",
                    SpaceMonsterSkillUxArchetype.VeilAurora, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.SonicPush, 1.35f, 9.0f, 560f, 1.50f, 0.30f, 3.0f, false, "#45F3FF", "#FF8F70"),
                BuildSkill("sm_whale_veil", 1, "Mare de Esporos Estelares", "Star Spore Tide",
                    "Libera esporos bioluminescentes que regeneram seu bioescudo.",
                    "Releases luminous garden spores that regenerate its bio-shield.",
                    "Concentra fogo continuo ou armas de perfuracao de escudo.",
                    "Maintain sustained fire or shield-piercing volleys to break regen.",
                    SpaceMonsterSkillUxArchetype.VeilAurora, SpaceMonsterSkillDelivery.ShieldRegenSpores,
                    SpaceMonsterStatusEffect.BarrierRegen, 1.40f, 14.0f, 700f, 0.85f, 0.00f, 6.0f, false, "#45F3FF", "#FF8F70"),
                BuildSkill("sm_whale_veil", 2, "Aurora do Veu Infinito", "Infinite Veil Aurora",
                    "Aurora prismatica de vasto alcance que freia fortemente a velocidade da nave.",
                    "Prismatic aurora wave applying heavy velocity drag across a wide radius.",
                    "Aumente a distancia alem de 705m durante o canto final.",
                    "Climb past 705m radius during the final aurora swell.",
                    SpaceMonsterSkillUxArchetype.VeilAurora, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.ChronoDistort, 2.05f, 18.0f, 610f, 2.65f, 0.50f, 5.0f, true, "#45F3FF", "#FF8F70")
            );

            // 7. sm_leviathan_evo (Elite Lv 28-42)
            RegisterSpecies(
                id: "sm_leviathan_evo",
                namePt: "Leviata Crono-Abissal",
                nameEn: "Chrono-Abyssal Leviathan",
                titlePt: "PREDADOR HIPERBOREO",
                titleEn: "HYPERBOREAN PREDATOR",
                tier: SpaceMonsterThreatTier.Elite,
                minLv: 28, maxLv: 42,
                scale: 64f, hitR: 34f, sepR: 210f,
                aggroRange: 840f, prefRange: 290f,
                hp: 6900f, shield: 2600f, shieldRegen: 92f,
                atk: 96f, sp: 124f, def: 48f, speed: 56f, turnRate: 1.70f,
                minZone: 5800f, maxZone: 11800f,
                xp: 2240, jp: 810, sov: 1790, dust: 136, bpChance: 0.18f,
                priHex: "#8EE8FF", secHex: "#2E5BFF",
                sigilPath: SigilAbyssal,
                habPt: "Ronda zonas gelidas do cinturão externo entre 5.800m e 11.800m.",
                habEn: "Prowls frigid outer-band zones between 5,800m and 11,800m.",
                BuildSkill("sm_leviathan_evo", 0, "Descarga dos Nucleos Dorsais", "Dorsal Core Discharge",
                    "Nucleos de cristal disparam projeteis gelados que causam ruptura PEM.",
                    "Dorsal crystal vents fire icy bolts inflicting EMP disruption.",
                    "Mantenha movimento em curva constante para reduzir impactos.",
                    "Hold continuous banking turns to dodge dorsal salvos.",
                    SpaceMonsterSkillUxArchetype.HyperboreanCryo, SpaceMonsterSkillDelivery.HomingBarrage,
                    SpaceMonsterStatusEffect.EmpDisrupt, 1.15f, 8.0f, 680f, 1.55f, 0.35f, 3.5f, false, "#8EE8FF", "#2E5BFF"),
                BuildSkill("sm_leviathan_evo", 1, "Fenda de Estase Criogenica", "Cryo Stasis Rift",
                    "Abre uma nuvem glacial que desacelera naves no setor.",
                    "Tears open a glacial stasis zone slowing any ship inside.",
                    "Evite permanecer estacionario dentro da fenda azul.",
                    "Do not linger inside the frost rift volume.",
                    SpaceMonsterSkillUxArchetype.HyperboreanCryo, SpaceMonsterSkillDelivery.InkCloudZone,
                    SpaceMonsterStatusEffect.Slow, 1.35f, 11.5f, 590f, 1.50f, 0.35f, 5.0f, false, "#8EE8FF", "#2E5BFF"),
                BuildSkill("sm_leviathan_evo", 2, "Sopro Hiperboreo do Leviata", "Hyperborean Leviathan Breath",
                    "Raio criogenico massivo que freia fortemente a nave e atravessa escudos.",
                    "Massive cryo-plasma beam heavily damping ship velocity and piercing shields.",
                    "Mergulhe para os flancos antes da ignicao do feixe.",
                    "Dive cleanly to the flanks before the beam ignites.",
                    SpaceMonsterSkillUxArchetype.HyperboreanCryo, SpaceMonsterSkillDelivery.SweepingBeam,
                    SpaceMonsterStatusEffect.ChronoDistort, 1.95f, 17.0f, 760f, 2.90f, 0.50f, 5.0f, true, "#8EE8FF", "#2E5BFF")
            );

            // 8. sm_draco_obsidianus (Elite Lv 32-46)
            RegisterSpecies(
                id: "sm_draco_obsidianus",
                namePt: "Draco Obsidiano",
                nameEn: "Draco Obsidianus",
                titlePt: "COLOSSO DE BASALTO E MAGMA",
                titleEn: "BASALT MAGMA COLOSSUS",
                tier: SpaceMonsterThreatTier.Elite,
                minLv: 32, maxLv: 46,
                scale: 56f, hitR: 30f, sepR: 195f,
                aggroRange: 860f, prefRange: 270f,
                hp: 7800f, shield: 2200f, shieldRegen: 75f,
                atk: 108f, sp: 132f, def: 62f, speed: 52f, turnRate: 1.80f,
                minZone: 4800f, maxZone: 11200f,
                xp: 2680, jp: 960, sov: 2150, dust: 164, bpChance: 0.20f,
                priHex: "#FF6B2B", secHex: "#C44DFF",
                sigilPath: SigilObsidian,
                habPt: "Circula proximidades de fendas vulcanicas entre 4.800m e 11.200m.",
                habEn: "Circling volcanic gravity rifts between 4,800m and 11,200m.",
                BuildSkill("sm_draco_obsidianus", 0, "Sopro de Escoria Magmatica", "Magma Slag Breath",
                    "Fluxo intenso de magma violeta e laranja que derrete o casco.",
                    "Molten orange-violet stream that sears and burns ship plating.",
                    "Contorne o arco frontal usando strafe continuo.",
                    "Circle around the forward arc with continuous lateral strafe.",
                    SpaceMonsterSkillUxArchetype.ObsidianMagma, SpaceMonsterSkillDelivery.SweepingBeam,
                    SpaceMonsterStatusEffect.PlasmaBurn, 1.30f, 8.5f, 670f, 1.65f, 0.30f, 5.0f, false, "#FF6B2B", "#C44DFF"),
                BuildSkill("sm_draco_obsidianus", 1, "Chuva de Meteoritos de Basalto", "Basalt Meteor Swarm",
                    "Convoca fragmentos vulcanicos em queda para romper a blindagem.",
                    "Calls down jagged volcanic meteors that sunder hull armor.",
                    "Acelere em linha reta para sair do perimetro de impacto.",
                    "Boost straight clear of the impact perimeter.",
                    SpaceMonsterSkillUxArchetype.ObsidianMagma, SpaceMonsterSkillDelivery.MeteorSwarm,
                    SpaceMonsterStatusEffect.ArmorSunder, 1.50f, 11.5f, 700f, 1.80f, 0.35f, 5.0f, false, "#FF6B2B", "#C44DFF"),
                BuildSkill("sm_draco_obsidianus", 2, "Chicote Sismico Obsidiano", "Obsidian Seismic Whip",
                    "Onda sismica vulcânica explode em anel deixando queimadura persistente.",
                    "Fractured obsidian shock ring erupts with heavy molten burn.",
                    "Afaste-se da esfera de impacto ao surgir o selo ambar.",
                    "Clear the blast sphere as soon as the amber seal locks.",
                    SpaceMonsterSkillUxArchetype.ObsidianMagma, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.PlasmaBurn, 1.90f, 16.5f, 560f, 2.95f, 0.40f, 6.0f, true, "#FF6B2B", "#C44DFF")
            );

            // 9. sm_sakura_dragon (ApexBoss Lv 36-52)
            RegisterSpecies(
                id: "sm_sakura_dragon",
                namePt: "Dragao Sakura das Estrelas",
                nameEn: "Astral Sakura Dragon",
                titlePt: "SOBERANO DA PRIMAVERA NEBULAR",
                titleEn: "NEBULAR SPRING SOVEREIGN",
                tier: SpaceMonsterThreatTier.ApexBoss,
                minLv: 36, maxLv: 52,
                scale: 76f, hitR: 40f, sepR: 250f,
                aggroRange: 980f, prefRange: 340f,
                hp: 12800f, shield: 4800f, shieldRegen: 155f,
                atk: 128f, sp: 162f, def: 58f, speed: 62f, turnRate: 1.95f,
                minZone: 6600f, maxZone: 12600f,
                xp: 5200, jp: 1850, sov: 4200, dust: 310, bpChance: 0.42f,
                priHex: "#FF7EB6", secHex: "#FFE3EC",
                sigilPath: SigilSakura,
                habPt: "Reina sobre nebulosas luminosas externas entre 6.600m e 12.600m.",
                habEn: "Reigns over luminous outer nebulae between 6,600m and 12,600m.",
                BuildSkill("sm_sakura_dragon", 0, "Tempestade de Petalas Astrais", "Astral Petal Storm",
                    "Turbilhao de petalas luminosas que retalha o alvo em sequencia.",
                    "Swirling vortex of astral sakura petals slicing targets repeatedly.",
                    "Use turbo transversal para atravessar as brechas do vortice.",
                    "Boost transversely through the outer gaps of the vortex.",
                    SpaceMonsterSkillUxArchetype.SakuraMandala, SpaceMonsterSkillDelivery.PetalVortex,
                    SpaceMonsterStatusEffect.BlossomBarrage, 1.35f, 9.5f, 760f, 1.75f, 0.35f, 4.5f, false, "#FF7EB6", "#FFE3EC"),
                BuildSkill("sm_sakura_dragon", 1, "Sopro da Primavera Nebular", "Nebular Spring Breath",
                    "Jato perolado rosa-dourado que drena a energia dos escudos.",
                    "Pearlescent rose-gold energy beam that drains shield capacity.",
                    "Saia da linha do feixe subindo acima do plano orbital.",
                    "Pitch cleanly above the orbital plane to clear the beam.",
                    SpaceMonsterSkillUxArchetype.SakuraMandala, SpaceMonsterSkillDelivery.SweepingBeam,
                    SpaceMonsterStatusEffect.ShieldDrain, 1.45f, 11.5f, 820f, 1.90f, 0.55f, 4.5f, false, "#FF7EB6", "#FFE3EC"),
                BuildSkill("sm_sakura_dragon", 2, "Apoteose da Flor Estelar", "Star Flower Apotheosis",
                    "Mandala celestial gigante explode em ondas de petalas perfurantes.",
                    "Giant celestial sakura mandala erupts in armor-sundering waves.",
                    "Prepare recuo imediato quando o selo floral completo girar.",
                    "Pull back immediately when the full blossom mandala spins.",
                    SpaceMonsterSkillUxArchetype.SakuraMandala, SpaceMonsterSkillDelivery.PetalVortex,
                    SpaceMonsterStatusEffect.ArmorSunder, 2.15f, 19.0f, 780f, 3.25f, 0.50f, 6.0f, true, "#FF7EB6", "#FFE3EC")
            );

            // 10. sm_void_hierophant (ApexBoss Lv 40-58)
            RegisterSpecies(
                id: "sm_void_hierophant",
                namePt: "Hierofante do Vazio",
                nameEn: "Void Hierophant",
                titlePt: "PROFETA DOS SEIS SELOS",
                titleEn: "PROPHET OF SIX SEALS",
                tier: SpaceMonsterThreatTier.ApexBoss,
                minLv: 40, maxLv: 58,
                scale: 72f, hitR: 38f, sepR: 245f,
                aggroRange: 1040f, prefRange: 360f,
                hp: 14200f, shield: 6400f, shieldRegen: 210f,
                atk: 136f, sp: 184f, def: 64f, speed: 44f, turnRate: 1.60f,
                minZone: 7200f, maxZone: 13200f,
                xp: 6150, jp: 2200, sov: 5100, dust: 380, bpChance: 0.48f,
                priHex: "#B44CFF", secHex: "#00E5FF",
                sigilPath: SigilVoid,
                habPt: "Levita nos limites profundos do vazio entre 7.200m e 13.200m.",
                habEn: "Levitates in deep void margins between 7,200m and 13,200m.",
                BuildSkill("sm_void_hierophant", 0, "Seis Selos da Entropia", "Six Seals of Entropy",
                    "Seis hexagonos arcanos disparam rajadas sincopadas com ruptura PEM.",
                    "Six floating arcane hexagons fire staggered EMP-disrupting volleys.",
                    "Alterne direcao a cada pulso do hexagono brilhante.",
                    "Switch lateral vectors between each staggered seal pulse.",
                    SpaceMonsterSkillUxArchetype.VoidHierophantSixSeals, SpaceMonsterSkillDelivery.SixSealVolley,
                    SpaceMonsterStatusEffect.EmpDisrupt, 1.40f, 10.0f, 860f, 1.85f, 0.40f, 4.0f, false, "#B44CFF", "#00E5FF"),
                BuildSkill("sm_void_hierophant", 1, "Sifao de Singularidade", "Singularity Siphon",
                    "Abre um funil gravitacional que drena escudos da nave continuamente.",
                    "Opens a dark gravity funnel draining shield energy continuously.",
                    "Ative turbo ou dobra curta para escapar do sifao.",
                    "Fire afterburner away at maximum thrust to break the siphon.",
                    SpaceMonsterSkillUxArchetype.VoidHierophantSixSeals, SpaceMonsterSkillDelivery.GravityTether,
                    SpaceMonsterStatusEffect.ShieldDrain, 1.50f, 12.5f, 800f, 1.95f, 0.65f, 4.5f, false, "#B44CFF", "#00E5FF"),
                BuildSkill("sm_void_hierophant", 2, "Decreto do Abismo Absoluto", "Absolute Abyss Decree",
                    "O eclipse sagrado de seis selos converge em descarga que freia fortemente a nave.",
                    "Six-seal sacred eclipse fires a devastating volley with heavy velocity drag.",
                    "Afaste-se da zona central antes da convergencia final.",
                    "Clear the central firing corridor before final convergence.",
                    SpaceMonsterSkillUxArchetype.VoidHierophantSixSeals, SpaceMonsterSkillDelivery.SixSealVolley,
                    SpaceMonsterStatusEffect.ChronoDistort, 2.30f, 20.5f, 880f, 3.45f, 0.55f, 6.0f, true, "#B44CFF", "#00E5FF")
            );

            // 11. sm_cosmic_dragon (ApexBoss Lv 45-65)
            RegisterSpecies(
                id: "sm_cosmic_dragon",
                namePt: "Dragao Cosmico da Nebulosa",
                nameEn: "Nebula Cosmic Dragon",
                titlePt: "CATACLISMO ESTELAR SUPREMO",
                titleEn: "SUPREME STELLAR CATACLYSM",
                tier: SpaceMonsterThreatTier.ApexBoss,
                minLv: 45, maxLv: 65,
                scale: 88f, hitR: 46f, sepR: 280f,
                aggroRange: 1120f, prefRange: 390f,
                hp: 18500f, shield: 7600f, shieldRegen: 245f,
                atk: 158f, sp: 210f, def: 72f, speed: 68f, turnRate: 1.75f,
                minZone: 8000f, maxZone: 13600f,
                xp: 7800, jp: 2850, sov: 6800, dust: 520, bpChance: 0.58f,
                priHex: "#FF9E2C", secHex: "#E040FB",
                sigilPath: SigilObsidian,
                habPt: "Patrulha a fronteira extrema do universo entre 8.000m e 13.600m.",
                habEn: "Patrols the far frontier of the universe between 8,000m and 13,600m.",
                BuildSkill("sm_cosmic_dragon", 0, "Chamas da Nebulosa Primordial", "Primordial Nebula Flames",
                    "Sopro de fogo galactico laranja-magenta que varre amplo setor.",
                    "Sweeping stream of orange-magenta galaxy fire scorching everything ahead.",
                    "Use orbita ampla mantendo o dragao no flanco.",
                    "Hold a wide flank orbit to stay clear of the flame sweep.",
                    SpaceMonsterSkillUxArchetype.CosmicNebulaCataclysm, SpaceMonsterSkillDelivery.SweepingBeam,
                    SpaceMonsterStatusEffect.PlasmaBurn, 1.40f, 9.5f, 900f, 2.00f, 0.35f, 5.5f, false, "#FF9E2C", "#E040FB"),
                BuildSkill("sm_cosmic_dragon", 1, "Singularidade das Asas Galacticas", "Galactic Wing Singularity",
                    "Invoca uma salva em anel de meteoros gravitacionais que convergem sobre a nave.",
                    "Summons a ring volley of gravitational meteors converging on the ship.",
                    "Acelere para fora do anel de impacto antes da convergencia.",
                    "Boost clear of the impact ring before the meteors converge.",
                    SpaceMonsterSkillUxArchetype.CosmicNebulaCataclysm, SpaceMonsterSkillDelivery.MeteorSwarm,
                    SpaceMonsterStatusEffect.GravityPull, 1.65f, 13.0f, 880f, 2.15f, 0.40f, 4.5f, false, "#FF9E2C", "#E040FB"),
                BuildSkill("sm_cosmic_dragon", 2, "Cataclismo do Dragao Estelar", "Star Dragon Cataclysm",
                    "Coroa de supernova rasga o tecido espacial com impacto devastador.",
                    "Supernova crown shockwave rips space apart with massive damage.",
                    "Use turbo continuo para ultrapassar 875m antes da explosao.",
                    "Full-burn away past 875m before the supernova crown detonates.",
                    SpaceMonsterSkillUxArchetype.CosmicNebulaCataclysm, SpaceMonsterSkillDelivery.ShockwaveNova,
                    SpaceMonsterStatusEffect.ArmorSunder, 2.40f, 22.0f, 760f, 3.85f, 0.55f, 6.5f, true, "#FF9E2C", "#E040FB")
            );
        }

        private static SpaceMonsterSkillDef BuildSkill(
            string speciesId,
            int slotIndex,
            string namePt,
            string nameEn,
            string descPt,
            string descEn,
            string hintPt,
            string hintEn,
            SpaceMonsterSkillUxArchetype archetype,
            SpaceMonsterSkillDelivery delivery,
            SpaceMonsterStatusEffect status,
            float castTimeSec,
            float cooldownSec,
            float rangeMeters,
            float damageMult,
            float shieldPierce01,
            float statusDurationSec,
            bool isUltimate,
            string priHex,
            string secHex)
        {
            string skillId = $"{speciesId}_s{slotIndex + 1}";
            var skill = new SpaceMonsterSkillDef
            {
                SkillId = skillId,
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
                StatusEffect = status,
                CastTimeSec = castTimeSec,
                CooldownSec = cooldownSec,
                RangeMeters = rangeMeters,
                DamageMultiplier = damageMult,
                ShieldPierce01 = shieldPierce01,
                StatusDurationSec = statusDurationSec,
                IsUltimate = isUltimate,
                PrimaryHex = priHex,
                SecondaryHex = secHex
            };
            return skill;
        }

        private static void RegisterSpecies(
            string id,
            string namePt,
            string nameEn,
            string titlePt,
            string titleEn,
            SpaceMonsterThreatTier tier,
            int minLv, int maxLv,
            float scale, float hitR, float sepR,
            float aggroRange, float prefRange,
            float hp, float shield, float shieldRegen,
            float atk, float sp, float def, float speed, float turnRate,
            float minZone, float maxZone,
            int xp, int jp, int sov, int dust, float bpChance,
            string priHex, string secHex,
            string sigilPath,
            string habPt, string habEn,
            SpaceMonsterSkillDef s1,
            SpaceMonsterSkillDef s2,
            SpaceMonsterSkillDef s3)
        {
            var species = new SpaceMonsterSpeciesDef
            {
                SpeciesId = id,
                NamePt = namePt,
                NameEn = nameEn,
                TitlePt = titlePt,
                TitleEn = titleEn,
                ThreatTier = tier,
                MinLevel = minLv,
                MaxLevel = maxLv,
                ScaleMeters = scale,
                HitRadiusMeters = hitR,
                SeparationRadiusMeters = sepR,
                AggroRangeMeters = aggroRange,
                PreferredCombatRangeMeters = prefRange,
                MaxHp = Math.Max(1f, (float)Math.Round(hp * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier)),
                MaxBioShield = shield,
                ShieldRegenPerSec = shieldRegen,
                Attack = atk,
                SkillPower = sp,
                Defense = def,
                MoveSpeed = speed,
                TurnRateRad = turnRate,
                MinZoneRadius = minZone,
                MaxZoneRadius = maxZone,
                BaseXpReward = xp,
                BaseJpReward = jp,
                BaseSovereignsReward = sov,
                BaseCrystalDustReward = dust,
                BlueprintDropChance = bpChance,
                PrimaryHex = priHex,
                SecondaryHex = secHex,
                SigilResourcePath = sigilPath,
                ModelResourcePath = $"{ModelsRoot}/{id}",
                PortraitResourcePath = $"{PortraitsRoot}/portrait_{id}",
                HabitatNotePt = habPt,
                HabitatNoteEn = habEn,
                Skills = new List<SpaceMonsterSkillDef>(3) { s1, s2, s3 }
            };

            _species.Add(species);
            _speciesById[id] = species;

            for (int i = 0; i < species.Skills.Count; i++)
            {
                var sk = species.Skills[i];
                _skills.Add(sk);
                _skillsById[sk.SkillId] = sk;
            }
        }
    }
}
