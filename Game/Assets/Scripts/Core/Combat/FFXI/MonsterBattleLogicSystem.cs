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
        FloatingEyeCaster = 3    // Olho Abissal Flutuante (Float permanente, busca Platô Alto, Olhar Petrificante, Void Blink)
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

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            // ==================== 1. HIDRA MECÂNICA DE ANU (4 CABEÇAS — BOSS GIGANTE) ====================
            Register(new MonsterBattleProfile
            {
                MonsterId = "monster_mechanical_dragon",
                DisplayName = "Hidra Mecânica de ANU (CHEFE)",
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
            int maxHp = (int)Math.Round(prof.BaseMaxHp * lvScale);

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
                Defense = (int)Math.Round(prof.BaseDefense * lvScale),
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
