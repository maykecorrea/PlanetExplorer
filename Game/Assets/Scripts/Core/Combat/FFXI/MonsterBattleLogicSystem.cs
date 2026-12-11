using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum MonsterArchetypeKind
    {
        StandardBeast = 0,
        GiantBossHydra = 1,      // Hidra Mecânica de ANU (4 Cabeças, Spike Flail, Sopro Quádruplo, Vendaval, Overdrive <25%)
        ArmoredWingedElite = 2,  // Paladino Abissal Alado (4 Braços, Carapaça Frontal -28%, Salto Alado, Carapaça Férrea)
        FloatingEyeCaster = 3,   // Olho Abissal Flutuante (Float permanente, busca Platô Alto, Olhar Petrificante, Void Blink)
        MechaSkirmisher = 4,     // Unidades biomecânicas ágeis (Guaxinim, Vespa-Drone, Anfíbio, Flamingo)
        BioFloraCaster = 5,      // Flora & Micélio de esporos/ácido (Guardião Micélio, Planta Carnívora)
        AerialWyvern = 6,        // Serpe-Cristal voadora de Vyr
        EclipseDuelist = 7,      // Cavaleiro Oco & Inquisidor do Eclipse / Ceifador da Fenda
        ArmoredColossus = 8      // Generais & Titãs blindados (Kargos, Cérbero de Obsidiana, Escorpião-Fóton, Titã de ANU)
    }

    public enum MonsterAiState
    {
        PatrolIdle = 0,
        PursuingTarget = 1,
        SeekingHighGround = 2,
        TelegraphingSkill = 3,
        EnragedPhase2 = 4
    }

    public enum MonsterSkillTargetKind
    {
        SingleTarget = 0,
        FrontalCone = 1,
        RadialAroundSelf = 2,
        SelfBuff = 3,
        BlinkToHighGround = 4
    }

    public sealed class MonsterSkillDefinition
    {
        public string SkillId;
        public string DisplayName;
        public ElementType Element = ElementType.Physical;
        public MonsterSkillTargetKind TargetKind = MonsterSkillTargetKind.SingleTarget;
        public float RangeMeters = 3.5f;
        public float AoeRadiusMeters = 0f;
        public float DamageMultiplier = 1.4f;
        public float KnockbackMeters = 0f;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        public float StatusDuration = 8f;
        public StatusEffectType InflictsSelfStatus = StatusEffectType.None;
        public StatusEffectType InflictsSelfStatus2 = StatusEffectType.None;
        public float SelfStatusDuration = 12f;
        public float SelfHealPercent = 0f;
        public int ManaDrain = 0;
        public int TpDrain = 0;
        public float CooldownSeconds = 7f;
        public int MinTpCost = 0;
        public float TriggerBelowHpFraction = 1.0f; // 1.0 = qualquer HP; 0.35 = só abaixo de 35% HP!
        public float TelegraphSeconds = 0f;         // > 0 avisa o jogador para reagir com DT Set [3] / Utsusemi [5] / Rollback [6]!
        public bool RequiresTargetFacingFront = false; // Ex: Olhar Petrificante petrifica quem encara de frente!
        public bool IsMagical = false;
        public bool IsTailBackPunisher = false;     // Spike Flail nas costas!
        public string VfxCueId = "skill_basic_strike";
        public string TelegraphWarningText = "";
    }

    public sealed class MonsterBattleProfile
    {
        public string MonsterId;
        public string DisplayName;
        public string PlanetId;
        public bool IsPlanetBoss;
        public string ModelResourcePath;
        public MonsterArchetypeKind Archetype;
        public MonsterFamilyKind Family;
        public MonsterSenseFlags Senses;
        public bool IsRanged;
        public bool StartsFloatingPermanent;
        public float FrontDamageMitigation; // ex: 0.28f no Paladino Abissal (força o jogador a flanquear/ir pelas costas!)
        public float JumpHeight = 1.4f;
        public float AttackRange = 2.8f;
        public float MoveSpeed = 4.0f;
        public bool HasTailSpikeFlail;
        public int BaseMaxHp = 3500;
        public int BaseAttack = 900;
        public int BaseDefense = 780;
        public int BaseWeaponDamage = 135;
        public int BaseWeaponDelay = 270;
        public float VisualScale = 1.0f;
        public List<MonsterSkillDefinition> Skills = new List<MonsterSkillDefinition>();
    }

    public sealed class PendingMonsterTelegraph
    {
        public MonsterSkillDefinition Skill;
        public string TargetUnitId;
        public float RemainingSeconds;
    }

    public struct MonsterCombatActionEvent
    {
        public string MonsterUnitId;
        public string MonsterProfileId;
        public string TargetUnitId;
        public string SkillId;
        public string AnimationClip; // "Attack", "Skill", "Hit", "Death"
        public string VfxCueId;
        public ElementType Element;
        public bool IsTelegraphStart;
    }

    /// <summary>
    /// Catálogo Oficial de Perfis &amp; Habilidades Exclusivas de Batalha dos Monstros (Extensível para todo o bestiário!).
    /// Inicia com os 3 Monstros 3D de Teste rigados e animados no Blender 3.3.21:
    /// 1. Hidra Mecânica de ANU (monster_mechanical_dragon)
    /// 2. Paladino Abissal Alado (monster_abyssal_paladin)
    /// 3. Olho Abissal Flutuante (monster_abyssal_eye)
    /// </summary>
    public static class MonsterBattleCatalog
    {
        private static readonly Dictionary<string, MonsterBattleProfile> _profiles =
            new Dictionary<string, MonsterBattleProfile>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyDictionary<string, MonsterBattleProfile> All
        {
            get { EnsureInitialized(); return _profiles; }
        }

        public static MonsterBattleProfile Get(string monsterId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(monsterId)) return null;
            return _profiles.TryGetValue(monsterId, out var p) ? p : null;
        }

        /// <summary>
        /// Retorna todos os perfis de monstros 3D nativos de um Planeta/Cenário oficial (Bosses ao final ou primeiro se preferBossFirst).
        /// </summary>
        public static List<MonsterBattleProfile> GetProfilesForPlanet(string planetId, bool preferBossFirst = false)
        {
            EnsureInitialized();
            var list = new List<MonsterBattleProfile>();
            if (string.IsNullOrWhiteSpace(planetId)) return list;
            foreach (var kv in _profiles)
            {
                if (string.Equals(kv.Value.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    list.Add(kv.Value);
            }
            list.Sort((a, b) =>
            {
                if (a.IsPlanetBoss != b.IsPlanetBoss)
                    return preferBossFirst ? (a.IsPlanetBoss ? -1 : 1) : (a.IsPlanetBoss ? 1 : -1);
                return string.Compare(a.MonsterId, b.MonsterId, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            // ==================== 1. HIDRA MECÂNICA DE ANU (4 CABEÇAS — BOSS GIGANTE) ====================
            Register(new MonsterBattleProfile
            {
                MonsterId = "monster_mechanical_dragon",
                DisplayName = "Hidra Mecânica de ANU (CHEFE)",
                PlanetId = "planet_vulcan",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_mechanical_dragon",
                Archetype = MonsterArchetypeKind.GiantBossHydra,
                Family = MonsterFamilyKind.DragonOrWyrm,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.Magic,
                IsRanged = false,
                StartsFloatingPermanent = false,
                FrontDamageMitigation = 0f,
                JumpHeight = 2.2f,
                AttackRange = 3.6f,
                MoveSpeed = 3.7f,
                HasTailSpikeFlail = true,
                BaseMaxHp = 10500,
                BaseAttack = 1100,
                BaseDefense = 940,
                BaseWeaponDamage = 178,
                BaseWeaponDelay = 290,
                VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_dragon_spike_flail",
                        DisplayName = "Chicote de Cauda (Spike Flail)",
                        Element = ElementType.Physical,
                        TargetKind = MonsterSkillTargetKind.RadialAroundSelf,
                        RangeMeters = 6.5f,
                        AoeRadiusMeters = 6.5f,
                        DamageMultiplier = 2.40f,
                        KnockbackMeters = 2.5f,
                        CooldownSeconds = 8.0f,
                        IsTailBackPunisher = true,
                        VfxCueId = "mon_shock"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_dragon_quad_breath",
                        DisplayName = "Sopro Termobárico Quádruplo",
                        Element = ElementType.Fire,
                        TargetKind = MonsterSkillTargetKind.FrontalCone,
                        RangeMeters = 8.5f,
                        AoeRadiusMeters = 5.5f,
                        DamageMultiplier = 1.75f,
                        InflictsStatus = StatusEffectType.Burn,
                        StatusDuration = 10f,
                        CooldownSeconds = 9.5f,
                        MinTpCost = 600,
                        TelegraphSeconds = 1.1f,
                        IsMagical = true,
                        VfxCueId = "arc_fire",
                        TelegraphWarningText = "🔥 [TELEGRAFIA] As 4 cabeças da Hidra Mecânica estão carregando SOPRO TERMOBÁRICO — equipe DT Set [3] ou saia da frente!"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_dragon_wing_gust",
                        DisplayName = "Vendaval de Turbinas",
                        Element = ElementType.Wind,
                        TargetKind = MonsterSkillTargetKind.RadialAroundSelf,
                        RangeMeters = 5.5f,
                        AoeRadiusMeters = 5.5f,
                        DamageMultiplier = 1.15f,
                        KnockbackMeters = 3.5f, // Pode derrubar heróis dos platôs!
                        CooldownSeconds = 12.0f,
                        MinTpCost = 500,
                        IsMagical = true,
                        VfxCueId = "mon_spin"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_dragon_overdrive",
                        DisplayName = "Protocolo Sobrecarga (Meltdown)",
                        Element = ElementType.Fire,
                        TargetKind = MonsterSkillTargetKind.RadialAroundSelf,
                        RangeMeters = 7.0f,
                        AoeRadiusMeters = 7.0f,
                        DamageMultiplier = 2.25f,
                        KnockbackMeters = 2.8f,
                        InflictsStatus = StatusEffectType.Burn,
                        StatusDuration = 12f,
                        InflictsSelfStatus = StatusEffectType.Haste,
                        SelfStatusDuration = 15f,
                        CooldownSeconds = 11.0f,
                        MinTpCost = 1000,
                        TriggerBelowHpFraction = 0.25f,
                        TelegraphSeconds = 1.2f,
                        IsMagical = true,
                        VfxCueId = "arc_flare",
                        TelegraphWarningText = "⚠ [FASE CRÍTICA <25% HP] Hidra Mecânica ativando PROTOCOLO SOBRECARGA — prepare DT Set [3] ou Rollback Quântico [6]!"
                    }
                }
            });

            // ==================== 2. PALADINO ABISSAL ALADO (4 BRAÇOS — ELITE PESADO) ====================
            Register(new MonsterBattleProfile
            {
                MonsterId = "monster_abyssal_paladin",
                DisplayName = "Paladino Abissal Alado",
                PlanetId = "planet_cristal",
                IsPlanetBoss = false,
                ModelResourcePath = "Models/Monsters/monster_abyssal_paladin",
                Archetype = MonsterArchetypeKind.ArmoredWingedElite,
                Family = MonsterFamilyKind.Humanoid,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound,
                IsRanged = false,
                StartsFloatingPermanent = false,
                FrontDamageMitigation = 0.28f, // -28% dano pela frente -> incentiva flanco e costas!
                JumpHeight = 2.8f,             // Asas permitem saltar direto em platôs!
                AttackRange = 3.1f,
                MoveSpeed = 4.3f,
                HasTailSpikeFlail = false,
                BaseMaxHp = 4800,
                BaseAttack = 940,
                BaseDefense = 880,
                BaseWeaponDamage = 148,
                BaseWeaponDelay = 260,
                VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_paladin_quad_rend",
                        DisplayName = "Corte Quádruplo Abissal",
                        Element = ElementType.Dark,
                        TargetKind = MonsterSkillTargetKind.SingleTarget,
                        RangeMeters = 3.5f,
                        DamageMultiplier = 1.55f,
                        InflictsStatus = StatusEffectType.Poison,
                        StatusDuration = 10f,
                        CooldownSeconds = 6.5f,
                        MinTpCost = 400,
                        VfxCueId = "skill_basic_strike"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_paladin_wing_slam",
                        DisplayName = "Arremetida Alada",
                        Element = ElementType.Physical,
                        TargetKind = MonsterSkillTargetKind.SingleTarget,
                        RangeMeters = 6.2f,
                        DamageMultiplier = 1.45f,
                        KnockbackMeters = 2.8f,
                        InflictsStatus = StatusEffectType.Stun,
                        StatusDuration = 2.5f,
                        CooldownSeconds = 10.0f,
                        MinTpCost = 500,
                        VfxCueId = "mon_aura"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_paladin_carapace_guard",
                        DisplayName = "Carapaça Férrea",
                        Element = ElementType.Light,
                        TargetKind = MonsterSkillTargetKind.SelfBuff,
                        RangeMeters = 10f,
                        InflictsSelfStatus = StatusEffectType.Protect,
                        InflictsSelfStatus2 = StatusEffectType.Shell,
                        SelfStatusDuration = 12f,
                        SelfHealPercent = 0.10f,
                        CooldownSeconds = 16.0f,
                        MinTpCost = 600,
                        TriggerBelowHpFraction = 0.65f,
                        VfxCueId = "lum_prot"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_paladin_abyssal_reckoning",
                        DisplayName = "Execução Abissal",
                        Element = ElementType.Dark,
                        TargetKind = MonsterSkillTargetKind.SingleTarget,
                        RangeMeters = 4.0f,
                        DamageMultiplier = 2.30f,
                        KnockbackMeters = 2.0f,
                        CooldownSeconds = 11.0f,
                        MinTpCost = 900,
                        TriggerBelowHpFraction = 0.35f,
                        TelegraphSeconds = 1.3f,
                        VfxCueId = "arc_death",
                        TelegraphWarningText = "⚔ [TELEGRAFIA] Paladino Abissal ergueu as 4 garras para EXECUÇÃO ABISSAL — ative Utsusemi [5] ou DT Set [3]!"
                    }
                }
            });

            // ==================== 3. OLHO ABISSAL FLUTUANTE (MAGO / DEBUFFER — FLOAT PERMANENTE) ====================
            Register(new MonsterBattleProfile
            {
                MonsterId = "monster_abyssal_eye",
                DisplayName = "Olho Abissal Flutuante",
                PlanetId = "planet_duna",
                IsPlanetBoss = false,
                ModelResourcePath = "Models/Monsters/monster_abyssal_eye",
                Archetype = MonsterArchetypeKind.FloatingEyeCaster,
                Family = MonsterFamilyKind.ArcaneConstruct,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Magic | MonsterSenseFlags.BloodLowHp,
                IsRanged = true,
                StartsFloatingPermanent = true, // Flutua +1m acima do piso, imune a Earth, escala qualquer platô!
                FrontDamageMitigation = 0f,
                JumpHeight = 6.0f,
                AttackRange = 12.5f,
                MoveSpeed = 4.4f,
                HasTailSpikeFlail = false,
                BaseMaxHp = 3200,
                BaseAttack = 820,
                BaseDefense = 660,
                BaseWeaponDamage = 125,
                BaseWeaponDelay = 285,
                VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_eye_void_blink",
                        DisplayName = "Piscar Dimensional",
                        Element = ElementType.Cosmic,
                        TargetKind = MonsterSkillTargetKind.BlinkToHighGround,
                        RangeMeters = 3.2f, // Reage quando Melee cola < 3.2m!
                        CooldownSeconds = 11.0f,
                        IsMagical = true,
                        VfxCueId = "ora_rollback"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_eye_petrify_gaze",
                        DisplayName = "Olhar Petrificante",
                        Element = ElementType.Dark,
                        TargetKind = MonsterSkillTargetKind.SingleTarget,
                        RangeMeters = 11.0f,
                        DamageMultiplier = 0.95f,
                        InflictsStatus = StatusEffectType.Petrify, // Petrifica de frente; aplica Slow se alvo estiver de lado/costas!
                        StatusDuration = 5.5f,
                        CooldownSeconds = 12.5f,
                        MinTpCost = 500,
                        TelegraphSeconds = 1.0f,
                        RequiresTargetFacingFront = true,
                        IsMagical = true,
                        VfxCueId = "ora_stasis_prison",
                        TelegraphWarningText = "👁 [TELEGRAFIA] Olho Abissal dilatou a íris para OLHAR PETRIFICANTE — vire de costas ou interrompa!"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_eye_ocular_laser",
                        DisplayName = "Raio Óptico de Plasma",
                        Element = ElementType.Lightning, // +30% dano se o herói estiver na Poça d'Água!
                        TargetKind = MonsterSkillTargetKind.SingleTarget,
                        RangeMeters = 13.5f,
                        DamageMultiplier = 1.48f,
                        CooldownSeconds = 6.0f,
                        MinTpCost = 350,
                        IsMagical = true,
                        VfxCueId = "arc_thun"
                    },
                    new MonsterSkillDefinition
                    {
                        SkillId = "ms_eye_aether_drain",
                        DisplayName = "Sifão de Éter",
                        Element = ElementType.Dark,
                        TargetKind = MonsterSkillTargetKind.SingleTarget,
                        RangeMeters = 10.5f,
                        DamageMultiplier = 1.15f,
                        ManaDrain = 45,
                        TpDrain = 200,
                        SelfHealPercent = 0.08f,
                        CooldownSeconds = 9.0f,
                        MinTpCost = 450,
                        TriggerBelowHpFraction = 0.85f,
                        IsMagical = true,
                        VfxCueId = "psi_debuffs"
                    }
                }
            });

            // ==================== 4..20: OS 17 NOVOS MONSTROS 3D RIGADOS E CONECTADOS AOS PLANETAS ====================
            RegisterExpandedBestiary3DProfiles();
        }

        private static void RegisterExpandedBestiary3DProfiles()
        {
            // 04. TERRA NOVA — GUAXINIM-SUCATEIRO MECÂNICO (mechguaxinin.glb)
            Register(new MonsterBattleProfile
            {
                MonsterId = "mecha_raccoon_scrapper",
                DisplayName = "Guaxinim-Sucateiro Mecânico",
                PlanetId = "planet_terra_verde",
                ModelResourcePath = "Models/Monsters/monster_mecha_raccoon",
                Archetype = MonsterArchetypeKind.MechaSkirmisher,
                Family = MonsterFamilyKind.ArcaneConstruct,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound,
                AttackRange = 2.8f, MoveSpeed = 4.9f, JumpHeight = 1.8f,
                BaseMaxHp = 1850, BaseAttack = 640, BaseDefense = 520, BaseWeaponDamage = 92, BaseWeaponDelay = 225, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_raccoon_scrap_kick", DisplayName = "Chute Magneto-Sucata", Element = ElementType.Lightning, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 3.4f, DamageMultiplier = 1.42f, KnockbackMeters = 1.8f, CooldownSeconds = 10f, MinTpCost = 350, VfxCueId = "arc_thun" },
                    new MonsterSkillDefinition { SkillId = "ms_raccoon_emp_burst", DisplayName = "Granada EMP de Sucata", Element = ElementType.Lightning, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 4.5f, AoeRadiusMeters = 4.2f, DamageMultiplier = 1.60f, InflictsStatus = StatusEffectType.Slow, StatusDuration = 7f, CooldownSeconds = 16f, MinTpCost = 550, TelegraphSeconds = 0.95f, IsMagical = true, VfxCueId = "arc_thun", TelegraphWarningText = "⚡ [TELEGRAFIA] Guaxinim-Sucateiro armou GRANADA EMP — afaste-se do anel elétrico!" }
                }
            });

            // 05. TERRA NOVA — VESPA-DRONE SENTINELA (mechabelha.glb)
            Register(new MonsterBattleProfile
            {
                MonsterId = "mecha_bee_sentinel",
                DisplayName = "Vespa-Drone Sentinela",
                PlanetId = "planet_terra_verde",
                ModelResourcePath = "Models/Monsters/monster_mecha_bee",
                Archetype = MonsterArchetypeKind.MechaSkirmisher,
                Family = MonsterFamilyKind.ArcaneConstruct,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Magic,
                IsRanged = true, StartsFloatingPermanent = true,
                AttackRange = 11.0f, MoveSpeed = 4.8f, JumpHeight = 4.0f,
                BaseMaxHp = 1950, BaseAttack = 680, BaseDefense = 490, BaseWeaponDamage = 98, BaseWeaponDelay = 240, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_bee_plasma_sting", DisplayName = "Ferrão de Plasma", Element = ElementType.Lightning, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 11.5f, DamageMultiplier = 1.45f, InflictsStatus = StatusEffectType.Poison, StatusDuration = 8f, CooldownSeconds = 10f, MinTpCost = 350, IsMagical = true, VfxCueId = "arc_thun" },
                    new MonsterSkillDefinition { SkillId = "ms_bee_sonic_swarm", DisplayName = "Rajada de Drones Sônicos", Element = ElementType.Wind, TargetKind = MonsterSkillTargetKind.FrontalCone, RangeMeters = 10.0f, AoeRadiusMeters = 4.0f, DamageMultiplier = 1.65f, KnockbackMeters = 2.0f, CooldownSeconds = 18f, MinTpCost = 600, TelegraphSeconds = 1.0f, IsMagical = true, VfxCueId = "mon_spin", TelegraphWarningText = "🐝 [TELEGRAFIA] Vespa-Drone mirando RAJADA SÔNICA — desvie da zona!" }
                }
            });

            // 06. TERRA NOVA (BOSS) — GUARDIÃO MICÉLIO ALFA (cogumeloman.glb)
            Register(new MonsterBattleProfile
            {
                MonsterId = "shroom_warden_alpha",
                DisplayName = "Guardião Micélio Alfa (CHEFE)",
                PlanetId = "planet_terra_verde",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_shroom_warden",
                Archetype = MonsterArchetypeKind.BioFloraCaster,
                Family = MonsterFamilyKind.SlimeOrAmorph,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.Magic,
                FrontDamageMitigation = 0.16f,
                AttackRange = 3.4f, MoveSpeed = 3.8f, JumpHeight = 1.5f,
                BaseMaxHp = 4800, BaseAttack = 780, BaseDefense = 720, BaseWeaponDamage = 128, BaseWeaponDelay = 275, VisualScale = 1.08f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_shroom_mycelium_slam", DisplayName = "Golpe Micelial", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 3.8f, DamageMultiplier = 1.50f, KnockbackMeters = 2.2f, CooldownSeconds = 10f, MinTpCost = 350, VfxCueId = "mon_shock" },
                    new MonsterSkillDefinition { SkillId = "ms_shroom_forest_regen", DisplayName = "Regeneração da Floresta", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.SelfBuff, RangeMeters = 10f, SelfHealPercent = 0.12f, InflictsSelfStatus = StatusEffectType.Regen, SelfStatusDuration = 12f, CooldownSeconds = 20f, MinTpCost = 500, TriggerBelowHpFraction = 0.70f, IsMagical = true, VfxCueId = "lum_prot" },
                    new MonsterSkillDefinition { SkillId = "ms_shroom_spore_nova", DisplayName = "Nova de Esporos Alfa", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 6.2f, AoeRadiusMeters = 6.0f, DamageMultiplier = 2.05f, InflictsStatus = StatusEffectType.Sleep, StatusDuration = 4.5f, CooldownSeconds = 22f, MinTpCost = 750, TelegraphSeconds = 1.15f, IsMagical = true, VfxCueId = "psi_debuffs", TelegraphWarningText = "🍄 [TELEGRAFIA] Guardião Micélio inflou o chapéu para NOVA DE ESPOROS — recue!" }
                }
            });

            // 07. VAEL-MORA / OCEANIA — ANFÍBIO-MECA DO PÂNTANO (mechfrog.glb)
            Register(new MonsterBattleProfile
            {
                MonsterId = "mecha_frog_marsh",
                DisplayName = "Anfíbio-Meca do Pântano",
                PlanetId = "planet_oceania",
                ModelResourcePath = "Models/Monsters/monster_mecha_frog",
                Archetype = MonsterArchetypeKind.MechaSkirmisher,
                Family = MonsterFamilyKind.Beast,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound,
                AttackRange = 3.3f, MoveSpeed = 5.0f, JumpHeight = 3.2f,
                BaseMaxHp = 2800, BaseAttack = 760, BaseDefense = 620, BaseWeaponDamage = 115, BaseWeaponDelay = 235, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_frog_hydro_lash", DisplayName = "Chicote Hidráulico", Element = ElementType.Water, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 5.8f, DamageMultiplier = 1.48f, InflictsStatus = StatusEffectType.Slow, StatusDuration = 7f, CooldownSeconds = 10f, MinTpCost = 350, VfxCueId = "arc_ice" },
                    new MonsterSkillDefinition { SkillId = "ms_frog_marsh_quake", DisplayName = "Salto Sísmico do Pântano", Element = ElementType.Water, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 5.2f, AoeRadiusMeters = 5.0f, DamageMultiplier = 1.78f, KnockbackMeters = 2.6f, CooldownSeconds = 18f, MinTpCost = 600, TelegraphSeconds = 1.0f, IsMagical = true, VfxCueId = "mon_shock", TelegraphWarningText = "🐸 [TELEGRAFIA] Anfíbio-Meca preparando SALTO SÍSMICO — saia da onda aquática!" }
                }
            });

            // 08. VAEL-MORA / OCEANIA — FLAMINGO-PRISMA VÍTREO (mechflaming.glb)
            Register(new MonsterBattleProfile
            {
                MonsterId = "mecha_flamingo_prism",
                DisplayName = "Flamingo-Prisma Vítreo",
                PlanetId = "planet_oceania",
                ModelResourcePath = "Models/Monsters/monster_mecha_flamingo",
                Archetype = MonsterArchetypeKind.MechaSkirmisher,
                Family = MonsterFamilyKind.BirdOrInsect,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Magic,
                IsRanged = true,
                AttackRange = 12.0f, MoveSpeed = 4.6f, JumpHeight = 2.4f,
                BaseMaxHp = 2950, BaseAttack = 810, BaseDefense = 600, BaseWeaponDamage = 122, BaseWeaponDelay = 250, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_flamingo_prism_beam", DisplayName = "Raio Prisma Solar", Element = ElementType.Light, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 12.5f, DamageMultiplier = 1.52f, CooldownSeconds = 10f, MinTpCost = 350, IsMagical = true, VfxCueId = "lum_holy" },
                    new MonsterSkillDefinition { SkillId = "ms_flamingo_mirror_guard", DisplayName = "Espelho Refrator", Element = ElementType.Light, TargetKind = MonsterSkillTargetKind.SelfBuff, RangeMeters = 12f, InflictsSelfStatus = StatusEffectType.Shell, InflictsSelfStatus2 = StatusEffectType.Protect, SelfStatusDuration = 12f, CooldownSeconds = 18f, MinTpCost = 500, TriggerBelowHpFraction = 0.70f, IsMagical = true, VfxCueId = "lum_prot" },
                    new MonsterSkillDefinition { SkillId = "ms_flamingo_blinding_lance", DisplayName = "Lança Fotônica Cegante", Element = ElementType.Light, TargetKind = MonsterSkillTargetKind.FrontalCone, RangeMeters = 12.0f, AoeRadiusMeters = 4.2f, DamageMultiplier = 1.85f, InflictsStatus = StatusEffectType.Blind, StatusDuration = 8f, CooldownSeconds = 18f, MinTpCost = 650, TelegraphSeconds = 1.05f, IsMagical = true, VfxCueId = "lum_holy", TelegraphWarningText = "✨ [TELEGRAFIA] Flamingo-Prisma concentrando LANÇA FOTÔNICA — evite o cone solar!" }
                }
            });

            // 09. FERRUM-IX — CÃO DE ESCÓRIA INDUSTRIAL (Dejarik: Houjix)
            Register(new MonsterBattleProfile
            {
                MonsterId = "ferrum_slag_hound",
                DisplayName = "Cão de Escória Industrial",
                PlanetId = "planet_ferrum",
                ModelResourcePath = "Models/Monsters/monster_slag_hound",
                Archetype = MonsterArchetypeKind.StandardBeast,
                Family = MonsterFamilyKind.Beast,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.BloodLowHp,
                AttackRange = 3.0f, MoveSpeed = 5.2f, JumpHeight = 1.8f,
                BaseMaxHp = 3400, BaseAttack = 860, BaseDefense = 710, BaseWeaponDamage = 132, BaseWeaponDelay = 230, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_slag_molten_spit", DisplayName = "Cuspe de Metal Líquido", Element = ElementType.Fire, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 9.0f, DamageMultiplier = 1.50f, InflictsStatus = StatusEffectType.Burn, StatusDuration = 8f, CooldownSeconds = 10f, MinTpCost = 350, IsMagical = true, VfxCueId = "arc_fire" },
                    new MonsterSkillDefinition { SkillId = "ms_slag_incandescent_rush", DisplayName = "Arrancada Incandescente", Element = ElementType.Fire, TargetKind = MonsterSkillTargetKind.FrontalCone, RangeMeters = 6.5f, AoeRadiusMeters = 4.0f, DamageMultiplier = 1.72f, KnockbackMeters = 2.4f, CooldownSeconds = 18f, MinTpCost = 600, TelegraphSeconds = 0.95f, VfxCueId = "arc_flare", TelegraphWarningText = "🔥 [TELEGRAFIA] Cão de Escória preparando ARRANCADA INCANDESCENTE!" }
                }
            });

            // 10. FERRUM-IX (BOSS) — GENERAL BLINDADO KARGOS (Dejarik: Kintan)
            Register(new MonsterBattleProfile
            {
                MonsterId = "ferrum_iron_general",
                DisplayName = "General Blindado Kargos (CHEFE)",
                PlanetId = "planet_ferrum",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_iron_general",
                Archetype = MonsterArchetypeKind.ArmoredColossus,
                Family = MonsterFamilyKind.Humanoid,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound,
                FrontDamageMitigation = 0.25f,
                AttackRange = 3.6f, MoveSpeed = 3.9f, JumpHeight = 1.6f,
                BaseMaxHp = 7800, BaseAttack = 1020, BaseDefense = 920, BaseWeaponDamage = 165, BaseWeaponDelay = 285, VisualScale = 1.08f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_kargos_foundry_hammer", DisplayName = "Martelada de Fundição", Element = ElementType.Fire, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 4.2f, DamageMultiplier = 1.68f, InflictsStatus = StatusEffectType.Stun, StatusDuration = 2.5f, CooldownSeconds = 12f, MinTpCost = 450, VfxCueId = "mon_shock" },
                    new MonsterSkillDefinition { SkillId = "ms_kargos_steel_plate", DisplayName = "Blindagem de Aço", Element = ElementType.Physical, TargetKind = MonsterSkillTargetKind.SelfBuff, RangeMeters = 10f, InflictsSelfStatus = StatusEffectType.Protect, SelfStatusDuration = 14f, SelfHealPercent = 0.08f, CooldownSeconds = 20f, MinTpCost = 550, TriggerBelowHpFraction = 0.65f, VfxCueId = "lum_prot" },
                    new MonsterSkillDefinition { SkillId = "ms_kargos_furnace_quake", DisplayName = "Terremoto da Fornalha", Element = ElementType.Fire, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 6.5f, AoeRadiusMeters = 6.5f, DamageMultiplier = 2.20f, KnockbackMeters = 3.2f, InflictsStatus = StatusEffectType.Burn, StatusDuration = 10f, CooldownSeconds = 24f, MinTpCost = 850, TelegraphSeconds = 1.2f, IsMagical = true, VfxCueId = "arc_flare", TelegraphWarningText = "🔨 [TELEGRAFIA] General Kargos ergueu o martelo para TERREMOTO DA FORNALHA — recue!" }
                }
            });

            // 11. PYROS IV — CÉRBERO DE OBSIDIANA (Dejarik: Savrip)
            Register(new MonsterBattleProfile
            {
                MonsterId = "pyros_obsidian_hound",
                DisplayName = "Cérbero de Obsidiana",
                PlanetId = "planet_vulcan",
                ModelResourcePath = "Models/Monsters/monster_obsidian_hound",
                Archetype = MonsterArchetypeKind.ArmoredColossus,
                Family = MonsterFamilyKind.Beast,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.BloodLowHp,
                FrontDamageMitigation = 0.15f,
                AttackRange = 3.4f, MoveSpeed = 4.5f, JumpHeight = 2.0f,
                BaseMaxHp = 5200, BaseAttack = 990, BaseDefense = 860, BaseWeaponDamage = 158, BaseWeaponDelay = 265, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_obsidian_claws", DisplayName = "Garras de Basalto", Element = ElementType.Fire, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 3.8f, DamageMultiplier = 1.58f, InflictsStatus = StatusEffectType.Burn, StatusDuration = 9f, CooldownSeconds = 10f, MinTpCost = 400, VfxCueId = "arc_fire" },
                    new MonsterSkillDefinition { SkillId = "ms_obsidian_eruption", DisplayName = "Erupção de Obsidiana", Element = ElementType.Fire, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 6.0f, AoeRadiusMeters = 5.8f, DamageMultiplier = 2.05f, KnockbackMeters = 2.8f, InflictsStatus = StatusEffectType.Burn, StatusDuration = 10f, CooldownSeconds = 20f, MinTpCost = 750, TelegraphSeconds = 1.1f, IsMagical = true, VfxCueId = "arc_flare", TelegraphWarningText = "🌋 [TELEGRAFIA] Cérbero de Obsidiana canalizando ERUPÇÃO VULCÂNICA!" }
                }
            });

            // 12. KHARAK DUNA — BESOURO DO VAZIO (Dejarik: K lor)
            Register(new MonsterBattleProfile
            {
                MonsterId = "void_beetle",
                DisplayName = "Besouro do Vazio",
                PlanetId = "planet_duna",
                ModelResourcePath = "Models/Monsters/monster_void_beetle",
                Archetype = MonsterArchetypeKind.StandardBeast,
                Family = MonsterFamilyKind.BirdOrInsect,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Magic,
                AttackRange = 3.0f, MoveSpeed = 5.1f, JumpHeight = 1.8f,
                BaseMaxHp = 4300, BaseAttack = 950, BaseDefense = 840, BaseWeaponDamage = 148, BaseWeaponDelay = 240, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_beetle_gravity_horn", DisplayName = "Chifre Gravitacional", Element = ElementType.Lightning, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 4.2f, DamageMultiplier = 1.55f, KnockbackMeters = 2.4f, CooldownSeconds = 10f, MinTpCost = 400, VfxCueId = "arc_thun" },
                    new MonsterSkillDefinition { SkillId = "ms_beetle_void_rift", DisplayName = "Fenda Estática do Vazio", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 5.2f, AoeRadiusMeters = 5.0f, DamageMultiplier = 1.82f, InflictsStatus = StatusEffectType.Slow, StatusDuration = 8f, CooldownSeconds = 18f, MinTpCost = 650, TelegraphSeconds = 1.0f, IsMagical = true, VfxCueId = "psi_debuffs", TelegraphWarningText = "⚡ [TELEGRAFIA] Besouro do Vazio rasgando FENDA ESTÁTICA!" }
                }
            });

            // 13. KHARAK DUNA — ESCORPIÃO-FÓTON DAS DUNAS (Escorius.blend)
            Register(new MonsterBattleProfile
            {
                MonsterId = "dune_photon_scorpion",
                DisplayName = "Escorpião-Fóton das Dunas",
                PlanetId = "planet_duna",
                ModelResourcePath = "Models/Monsters/monster_photon_scorpion",
                Archetype = MonsterArchetypeKind.ArmoredColossus,
                Family = MonsterFamilyKind.BirdOrInsect,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound,
                HasTailSpikeFlail = true,
                AttackRange = 3.5f, MoveSpeed = 4.8f, JumpHeight = 1.6f,
                BaseMaxHp = 5100, BaseAttack = 1040, BaseDefense = 890, BaseWeaponDamage = 162, BaseWeaponDelay = 250, VisualScale = 1.05f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_scorpion_tail_whip", DisplayName = "Chicote de Cauda Fotônico", Element = ElementType.Physical, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 5.8f, AoeRadiusMeters = 5.5f, DamageMultiplier = 2.10f, KnockbackMeters = 2.8f, CooldownSeconds = 14f, IsTailBackPunisher = true, VfxCueId = "mon_shock" },
                    new MonsterSkillDefinition { SkillId = "ms_scorpion_photon_laser", DisplayName = "Laser de Fóton Concentrado", Element = ElementType.Light, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 12.5f, DamageMultiplier = 1.95f, InflictsStatus = StatusEffectType.Burn, StatusDuration = 9f, CooldownSeconds = 18f, MinTpCost = 650, TelegraphSeconds = 1.05f, IsMagical = true, VfxCueId = "lum_holy", TelegraphWarningText = "☀ [TELEGRAFIA] Escorpião-Fóton carregou o ferrão para LASER FOTÔNICO — saia da linha!" }
                }
            });

            // 14. SELVA DE VYR — PLANTA CARNÍVORA DE VYR (Carnivore Plant.blend)
            Register(new MonsterBattleProfile
            {
                MonsterId = "vyr_carnivore_bloom",
                DisplayName = "Planta Carnívora de Vyr",
                PlanetId = "planet_vyr",
                ModelResourcePath = "Models/Monsters/monster_carnivore_plant",
                Archetype = MonsterArchetypeKind.BioFloraCaster,
                Family = MonsterFamilyKind.SlimeOrAmorph,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.BloodLowHp,
                AttackRange = 4.2f, MoveSpeed = 2.6f, JumpHeight = 0.8f,
                BaseMaxHp = 5900, BaseAttack = 1020, BaseDefense = 880, BaseWeaponDamage = 165, BaseWeaponDelay = 280, VisualScale = 1.05f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_carnivore_acid_nectar", DisplayName = "Chuva de Néctar Ácido", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 11.0f, DamageMultiplier = 1.55f, InflictsStatus = StatusEffectType.Poison, StatusDuration = 12f, CooldownSeconds = 10f, MinTpCost = 400, IsMagical = true, VfxCueId = "psi_debuffs" },
                    new MonsterSkillDefinition { SkillId = "ms_carnivore_bloom_heal", DisplayName = "Polinização Curativa", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.SelfBuff, RangeMeters = 10f, SelfHealPercent = 0.14f, InflictsSelfStatus = StatusEffectType.Regen, SelfStatusDuration = 12f, CooldownSeconds = 20f, MinTpCost = 550, TriggerBelowHpFraction = 0.65f, IsMagical = true, VfxCueId = "lum_prot" },
                    new MonsterSkillDefinition { SkillId = "ms_carnivore_devour_bite", DisplayName = "Boca Devoradora de Vyr", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.FrontalCone, RangeMeters = 5.5f, AoeRadiusMeters = 4.8f, DamageMultiplier = 2.15f, InflictsStatus = StatusEffectType.Immobilize, StatusDuration = 4f, CooldownSeconds = 22f, MinTpCost = 750, TelegraphSeconds = 1.15f, VfxCueId = "mon_shock", TelegraphWarningText = "🌿 [TELEGRAFIA] Planta Carnívora abriu a mandíbula para MORDIDA DEVORADORA!" }
                }
            });

            // 15. SELVA DE VYR — PREDADOR DE ESPOROS ÁCIDOS (Dejarik: Ngok)
            Register(new MonsterBattleProfile
            {
                MonsterId = "vyr_venom_stalker",
                DisplayName = "Predador de Esporos Ácidos",
                PlanetId = "planet_vyr",
                ModelResourcePath = "Models/Monsters/monster_venom_stalker",
                Archetype = MonsterArchetypeKind.StandardBeast,
                Family = MonsterFamilyKind.Beast,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.BloodLowHp,
                AttackRange = 3.1f, MoveSpeed = 5.4f, JumpHeight = 2.4f,
                BaseMaxHp = 5400, BaseAttack = 1080, BaseDefense = 820, BaseWeaponDamage = 170, BaseWeaponDelay = 225, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_stalker_venom_claw", DisplayName = "Garra Venenosa", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 3.6f, DamageMultiplier = 1.56f, InflictsStatus = StatusEffectType.Poison, StatusDuration = 10f, CooldownSeconds = 10f, MinTpCost = 380, VfxCueId = "psi_debuffs" },
                    new MonsterSkillDefinition { SkillId = "ms_stalker_spore_ambush", DisplayName = "Emboscada de Esporos", Element = ElementType.Earth, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 5.0f, AoeRadiusMeters = 4.8f, DamageMultiplier = 1.85f, InflictsStatus = StatusEffectType.Slow, StatusDuration = 8f, CooldownSeconds = 18f, MinTpCost = 650, TelegraphSeconds = 0.95f, IsMagical = true, VfxCueId = "psi_debuffs", TelegraphWarningText = "☠ [TELEGRAFIA] Predador liberando EMBOSCADA DE ESPOROS ÁCIDOS!" }
                }
            });

            // 16. SELVA DE VYR — SERPE-CRISTAL DE VYR (Muridactle Dragon.blend)
            Register(new MonsterBattleProfile
            {
                MonsterId = "vyr_crystal_wyvern",
                DisplayName = "Serpe-Cristal de Vyr",
                PlanetId = "planet_vyr",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_crystal_wyvern",
                Archetype = MonsterArchetypeKind.AerialWyvern,
                Family = MonsterFamilyKind.DragonOrWyrm,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.Magic,
                IsRanged = true, StartsFloatingPermanent = true,
                AttackRange = 11.5f, MoveSpeed = 5.3f, JumpHeight = 5.5f,
                BaseMaxHp = 8400, BaseAttack = 1140, BaseDefense = 910, BaseWeaponDamage = 182, BaseWeaponDelay = 255, VisualScale = 1.05f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_wyvern_emerald_dive", DisplayName = "Rasante Esmeralda", Element = ElementType.Wind, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 9.5f, DamageMultiplier = 1.65f, KnockbackMeters = 2.6f, CooldownSeconds = 12f, MinTpCost = 450, VfxCueId = "mon_spin" },
                    new MonsterSkillDefinition { SkillId = "ms_wyvern_toxic_gale", DisplayName = "Vendaval Tóxico", Element = ElementType.Wind, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 6.2f, AoeRadiusMeters = 6.0f, DamageMultiplier = 1.75f, KnockbackMeters = 3.4f, InflictsStatus = StatusEffectType.Poison, StatusDuration = 10f, CooldownSeconds = 18f, MinTpCost = 650, IsMagical = true, VfxCueId = "mon_spin" },
                    new MonsterSkillDefinition { SkillId = "ms_wyvern_crystal_breath", DisplayName = "Sopro de Cristal Venenoso", Element = ElementType.Wind, TargetKind = MonsterSkillTargetKind.FrontalCone, RangeMeters = 12.0f, AoeRadiusMeters = 5.5f, DamageMultiplier = 2.25f, InflictsStatus = StatusEffectType.Poison, StatusDuration = 12f, CooldownSeconds = 24f, MinTpCost = 850, TelegraphSeconds = 1.2f, IsMagical = true, VfxCueId = "psi_debuffs", TelegraphWarningText = "🐉 [TELEGRAFIA] Serpe-Cristal inspirou para SOPRO DE CRISTAL VENENOSO — desvie!" }
                }
            });

            // 17. FENDA DOS DESTROÇOS — CEIFADOR DA AMPULHETA PARTIDA (Dejarik: Monnok)
            Register(new MonsterBattleProfile
            {
                MonsterId = "rift_dimensional_reaper",
                DisplayName = "Ceifador da Ampulheta Partida",
                PlanetId = "planet_fenda",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_rift_reaper",
                Archetype = MonsterArchetypeKind.EclipseDuelist,
                Family = MonsterFamilyKind.Humanoid,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Magic,
                IsRanged = true,
                AttackRange = 11.5f, MoveSpeed = 4.7f, JumpHeight = 2.8f,
                BaseMaxHp = 8900, BaseAttack = 1180, BaseDefense = 940, BaseWeaponDamage = 190, BaseWeaponDelay = 250, VisualScale = 1.05f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_reaper_hourglass_cut", DisplayName = "Corte da Ampulheta", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 11.5f, DamageMultiplier = 1.60f, InflictsStatus = StatusEffectType.Slow, StatusDuration = 8f, TpDrain = 180, CooldownSeconds = 11f, MinTpCost = 400, IsMagical = true, VfxCueId = "ora_chrono_dart" },
                    new MonsterSkillDefinition { SkillId = "ms_reaper_rift_collapse", DisplayName = "Colapso da Fenda", Element = ElementType.Cosmic, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 6.5f, AoeRadiusMeters = 6.2f, DamageMultiplier = 2.25f, InflictsStatus = StatusEffectType.Stop, StatusDuration = 3.5f, CooldownSeconds = 24f, MinTpCost = 850, TelegraphSeconds = 1.25f, IsMagical = true, VfxCueId = "ora_temporal_collapse", TelegraphWarningText = "⏳ [TELEGRAFIA] Ceifador da Ampulheta iniciando COLAPSO TEMPORAL — prepare Rollback [6] ou recue!" }
                }
            });

            // 18. SANTUÁRIO DO ECLIPSE — CAVALEIRO OCO DO ECLIPSE (Pure Vessel Hollow Knight.blend)
            Register(new MonsterBattleProfile
            {
                MonsterId = "eclipse_hollow_knight",
                DisplayName = "Cavaleiro Oco do Eclipse",
                PlanetId = "planet_eclipse",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_eclipse_hollow_knight",
                Archetype = MonsterArchetypeKind.EclipseDuelist,
                Family = MonsterFamilyKind.Humanoid,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.Magic,
                FrontDamageMitigation = 0.22f,
                AttackRange = 3.8f, MoveSpeed = 5.4f, JumpHeight = 3.2f,
                BaseMaxHp = 11200, BaseAttack = 1280, BaseDefense = 1040, BaseWeaponDamage = 205, BaseWeaponDelay = 235, VisualScale = 1.05f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_hollow_void_cleave", DisplayName = "Lâmina do Vazio Silencioso", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.FrontalCone, RangeMeters = 5.2f, AoeRadiusMeters = 4.2f, DamageMultiplier = 1.75f, KnockbackMeters = 2.2f, CooldownSeconds = 12f, MinTpCost = 450, VfxCueId = "arc_death" },
                    new MonsterSkillDefinition { SkillId = "ms_hollow_eclipse_pillars", DisplayName = "Pilares do Eclipse Perpétuo", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 7.0f, AoeRadiusMeters = 6.8f, DamageMultiplier = 2.20f, InflictsStatus = StatusEffectType.Silence, StatusDuration = 7f, CooldownSeconds = 22f, MinTpCost = 750, TelegraphSeconds = 1.2f, IsMagical = true, VfxCueId = "arc_death", TelegraphWarningText = "🌑 [TELEGRAFIA] Cavaleiro Oco cravou a lâmina — PILARES DO ECLIPSE iminentes!" },
                    new MonsterSkillDefinition { SkillId = "ms_hollow_vessel_fury", DisplayName = "Fúria do Receptáculo", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 7.5f, AoeRadiusMeters = 7.2f, DamageMultiplier = 2.45f, KnockbackMeters = 3.5f, InflictsSelfStatus = StatusEffectType.Haste, SelfStatusDuration = 14f, CooldownSeconds = 32f, MinTpCost = 950, TriggerBelowHpFraction = 0.35f, TelegraphSeconds = 1.3f, IsMagical = true, VfxCueId = "arc_death", TelegraphWarningText = "⚠ [FASE CRÍTICA <35% HP] Cavaleiro Oco liberando FÚRIA DO RECEPTÁCULO — use DT Set [3] / Utsusemi [5]!" }
                }
            });

            // 19. SANTUÁRIO DO ECLIPSE — INQUISIDOR DO VÉU SOMBRIO (Dejarik: Ghhhk)
            Register(new MonsterBattleProfile
            {
                MonsterId = "eclipse_shadow_inquisitor",
                DisplayName = "Inquisidor do Véu Sombrio",
                PlanetId = "planet_eclipse",
                ModelResourcePath = "Models/Monsters/monster_shadow_inquisitor",
                Archetype = MonsterArchetypeKind.EclipseDuelist,
                Family = MonsterFamilyKind.Humanoid,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Magic,
                IsRanged = true,
                AttackRange = 12.0f, MoveSpeed = 4.6f, JumpHeight = 2.4f,
                BaseMaxHp = 8800, BaseAttack = 1220, BaseDefense = 960, BaseWeaponDamage = 192, BaseWeaponDelay = 260, VisualScale = 1.0f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_inquisitor_faith_siphon", DisplayName = "Sifão de Fé", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 12.0f, DamageMultiplier = 1.58f, ManaDrain = 60, SelfHealPercent = 0.08f, CooldownSeconds = 12f, MinTpCost = 420, IsMagical = true, VfxCueId = "psi_debuffs" },
                    new MonsterSkillDefinition { SkillId = "ms_inquisitor_null_eclipse", DisplayName = "Eclipse Anulador", Element = ElementType.Dark, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 6.5f, AoeRadiusMeters = 6.2f, DamageMultiplier = 2.10f, InflictsStatus = StatusEffectType.Silence, StatusDuration = 8f, CooldownSeconds = 22f, MinTpCost = 750, TelegraphSeconds = 1.15f, IsMagical = true, VfxCueId = "arc_death", TelegraphWarningText = "🌑 [TELEGRAFIA] Inquisidor Sombrio conjurando ECLIPSE ANULADOR!" }
                }
            });

            // 20. CORAÇÃO DE ANU — TITÃ FRATURADO DE ANU (Dejarik: Grimtaassh)
            Register(new MonsterBattleProfile
            {
                MonsterId = "anu_fractured_titan",
                DisplayName = "Titã Fraturado de ANU",
                PlanetId = "planet_anu_core",
                IsPlanetBoss = true,
                ModelResourcePath = "Models/Monsters/monster_anu_titan",
                Archetype = MonsterArchetypeKind.ArmoredColossus,
                Family = MonsterFamilyKind.ArcaneConstruct,
                Senses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound | MonsterSenseFlags.Magic,
                FrontDamageMitigation = 0.25f,
                AttackRange = 4.0f, MoveSpeed = 4.2f, JumpHeight = 2.2f,
                BaseMaxHp = 13500, BaseAttack = 1380, BaseDefense = 1150, BaseWeaponDamage = 220, BaseWeaponDelay = 285, VisualScale = 1.12f,
                Skills = new List<MonsterSkillDefinition>
                {
                    new MonsterSkillDefinition { SkillId = "ms_titan_solar_fist", DisplayName = "Punho de Mármore Solar", Element = ElementType.Light, TargetKind = MonsterSkillTargetKind.SingleTarget, RangeMeters = 4.6f, DamageMultiplier = 1.75f, KnockbackMeters = 3.0f, CooldownSeconds = 12f, MinTpCost = 480, VfxCueId = "mon_shock" },
                    new MonsterSkillDefinition { SkillId = "ms_titan_primordial_aegis", DisplayName = "Égide Primordial", Element = ElementType.Cosmic, TargetKind = MonsterSkillTargetKind.SelfBuff, RangeMeters = 12f, InflictsSelfStatus = StatusEffectType.Protect, InflictsSelfStatus2 = StatusEffectType.Shell, SelfStatusDuration = 14f, SelfHealPercent = 0.10f, CooldownSeconds = 24f, MinTpCost = 650, TriggerBelowHpFraction = 0.60f, IsMagical = true, VfxCueId = "lum_prot" },
                    new MonsterSkillDefinition { SkillId = "ms_titan_anu_judgment", DisplayName = "Julgamento Supernova de ANU", Element = ElementType.Cosmic, TargetKind = MonsterSkillTargetKind.RadialAroundSelf, RangeMeters = 7.5f, AoeRadiusMeters = 7.5f, DamageMultiplier = 2.50f, KnockbackMeters = 3.8f, CooldownSeconds = 32f, MinTpCost = 950, TriggerBelowHpFraction = 0.45f, TelegraphSeconds = 1.35f, IsMagical = true, VfxCueId = "lum_holy", TelegraphWarningText = "🌟 [TELEGRAFIA SUPREMA] Titã Fraturado invocando JULGAMENTO SUPERNOVA DE ANU!" }
                }
            });
        }

        private static void Register(MonsterBattleProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.MonsterId)) return;
            // Regra universal de Cooldown escalonado pela força (também para TODOS os monstros!)
            if (profile.Skills != null)
            {
                for (int i = 0; i < profile.Skills.Count; i++)
                {
                    var sk = profile.Skills[i];
                    if (sk == null) continue;
                    bool isUltimate = sk.TriggerBelowHpFraction <= 0.35f || sk.DamageMultiplier >= 2.15f;
                    bool isHeavy = sk.AoeRadiusMeters >= 5f || sk.DamageMultiplier >= 1.65f || sk.KnockbackMeters >= 2.5f;
                    float minCd = isUltimate ? 32f : (isHeavy ? 18f : 10f);
                    if (sk.CooldownSeconds < minCd)
                        sk.CooldownSeconds = minCd;
                }
            }
            _profiles[profile.MonsterId] = profile;
        }

        /// <summary>
        /// Fabrica um FFXICombatant pronto para a Arena Livre 360° com perfil completo, status Float permanente (se aplicável) e habilidades!
        /// </summary>
        public static FFXICombatant CreateArenaCombatant(string unitId, string monsterProfileId, int level, float posX, float posZ, float facingYawDeg = 180f)
        {
            var prof = Get(monsterProfileId);
            if (prof == null) return null;

            float lvScale = 1f + Math.Max(0, level - 15) * 0.03f;
            int maxHp = Math.Max(1, (int)Math.Round(prof.BaseMaxHp * lvScale * CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier));

            var c = new FFXICombatant
            {
                UnitId = unitId,
                Name = prof.DisplayName,
                IsPlayerTeam = false,
                Role = TrustAiRole.MonsterEnemy,
                MonsterProfileId = prof.MonsterId,
                Level = level,
                MaxHp = maxHp,
                CurrentHp = maxHp,
                MaxMp = 600,
                CurrentMp = 600,
                Str = (int)Math.Round(95 * lvScale),
                Vit = (int)Math.Round(92 * lvScale),
                Int = prof.IsRanged ? (int)Math.Round(115 * lvScale) : 88,
                Attack = (int)Math.Round(prof.BaseAttack * lvScale),
                Defense = Math.Max(1, (int)Math.Round(prof.BaseDefense * lvScale * CombatEarlyGameBalanceSystem.GlobalMonsterDefMultiplier)),
                WeaponDamage = (int)Math.Round(prof.BaseWeaponDamage * lvScale),
                WeaponDelay = prof.BaseWeaponDelay,
                PositionX = posX,
                PositionZ = posZ,
                FacingYawDeg = facingYawDeg,
                IsRangedArchetype = prof.IsRanged,
                AttackRange = prof.AttackRange,
                JumpHeight = prof.JumpHeight,
                MoveSpeedMetersPerSec = prof.MoveSpeed,
                MaxMovePoints = 9.0f,
                MovePoints = 9.0f,
                MonsterFamily = prof.Family,
                HasTailSpikeFlail = prof.HasTailSpikeFlail,
                MonsterSenses = prof.Senses,
                MonsterTpMoveName = prof.Skills.Count > 0 ? prof.Skills[prof.Skills.Count - 1].DisplayName : "Investida"
            };

            if (prof.StartsFloatingPermanent)
                c.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Float, RemainingSeconds = 9999f });

            return c;
        }
    }
}
