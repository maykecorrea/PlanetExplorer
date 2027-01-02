using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    public enum JobType
    {
        Colonist = 0,
        Vanguard = 1,
        BioMage = 2,
        StarRanger = 3,
        Engineer = 4,
        StarPaladin = 5,
        VoidChronomancer = 6
    }

    public enum SkillKind
    {
        Active = 0,
        Passive = 1
    }

    public enum ElementType
    {
        Physical = 0,
        Fire = 1,
        Water = 2,
        Lightning = 3,
        Cosmic = 4,
        Ice = 5,
        Earth = 6,
        Wind = 7,
        Light = 8,
        Dark = 9
    }

    public enum StatusEffectType
    {
        None = 0,
        Burn = 1,
        Poison = 2,      // Radiação (-12.5% HP/turno)
        Slow = 3,        // Desaceleração (-50% CT)
        Haste = 4,       // Aceleração (+50% CT)
        Shield = 5,      // Escudo genérico legado
        Stun = 6,        // Atordoamento legado

        // Buffs (Crônicas do Éter Partido)
        Protect = 10,    // Campo Físico (-33% dano físico)
        Shell = 11,      // Campo Arcano (-33% dano mágico)
        Regen = 12,      // Nanoregeneração (+10% HP/turno)
        Reraise = 13,    // Backup Vital (revive ao cair a 0 HP)
        Reflect = 14,    // Espelho de Fase (rebate próxima magia)
        Float = 15,      // Antigravidade (imune a terra/terreno)
        Invisible = 16,  // Camuflagem (ignorado; próximo ataque 2x)
        Faith = 17,      // Super-Sintonia (força Sintonia = 100)

        // Debuffs (Crônicas do Éter Partido)
        Blind = 20,      // Blefe Óptico (-50% precisão física)
        Silence = 21,    // Silenciador (bloqueia magias/skills vocais)
        Sleep = 22,      // Hibernação (perde turnos até dano físico)
        Immobilize = 23, // Âncora Gravitacional (zera movimento)
        Disable = 24,    // Travamento Motor (impede ações, pode andar)
        Stop = 25,       // Estase (congela totalmente CT/ação/movimento)
        Petrify = 26,    // Cristalização (estátua inativa)
        Confuse = 27,    // Curto-Circuito (ataca aleatoriamente)
        Berserk = 28,    // Fúria Neural (+50% PA, só ataque físico)
        Charm = 29,      // Sedução Neural (luta pelo time oposto)
        Doom = 30,       // Sentença (3 turnos -> 0 HP)
        Toad = 31,       // Mutação (anfíbio, sem skills)
        Undead = 32,     // Necro-Vírus (curas causam dano)
        Atheist = 33,    // Corte de Sinal (força Sintonia = 0)
        Pressagio = 34   // Presságio (-25% Defesa Física e -25% Defesa Mágica; aura da Classe Especial Arconte do Éter)
    }

    public enum TargetShape
    {
        Single = 0,
        Cross = 1,
        Diamond = 2
    }

    public enum QuantumTimeEffectKind
    {
        None = 0,
        SlowEscalatingToStop = 1,   // Aplica Slow; se já estiver sob Slow, congela em Stop por múltiplos turnos
        TimeDilationArea = 2,       // Dano em cruz + drena -40 CT + Slow (ou Stop se já estiver sob Slow)
        StasisPrisonMultiTurn = 3,  // Congela em Stop absoluto por 3+ turnos + dano cósmico
        ApplyQuantumRollback = 4,   // Grava Foto Temporal (HP, MP, Posição, Cooldowns) -> se morrer, volta no tempo mantendo o dano causado!
        TemporalEchoDoubleHit = 5,  // Dano imediato + Pulso Temporal de +50% dano no mesmo alvo
        AccelerateClockReset = 6,   // +65 CT + Haste + zera cooldowns das skills do aliado
        TemporalCollapseUlt = 7     // 2.0x dano em alvos sob Slow/Stop + estende Stop em +8s (+2 turnos)
    }

    public class JobPrerequisite
    {
        public JobType RequiredJob;
        public int RequiredJobLevel;
    }

    public class SkillDefinition
    {
        public string Id;
        public string Name;
        public string Description;
        public JobType OwnerJob;
        public SkillKind Kind = SkillKind.Active;
        public int JpCost;
        public int MpCost;
        public int RangeMin = 1;
        public int RangeMax = 1;
        public TargetShape Shape = TargetShape.Single;
        public int AoeRadius;
        public float PowerMultiplier = 1.0f;
        public bool IsHeal;
        public bool IsMagical;
        public ElementType Element = ElementType.Physical;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        public float StatusDuration = 6f;
        public float BaseHitChance = 0.95f;
        public float CooldownSeconds;
        public QuantumTimeEffectKind QuantumTimeEffect = QuantumTimeEffectKind.None;
    }

    public class JobDefinition
    {
        public JobType Type;
        public string Name;
        public int Tier = 1;
        public int MoveRange = 4;
        public int JumpHeight = 1;
        public int HpGrowth;
        public int MpGrowth;
        public int AtkGrowth;
        public int MagGrowth;
        public int DefGrowth;
        public int SpeedGrowth;
        public float AtkMultiplier = 1.0f;
        public float MagMultiplier = 1.0f;
        public List<JobPrerequisite> Prerequisites = new List<JobPrerequisite>();
    }

    [Serializable]
    public class JobProgressEntry
    {
        public JobType Job;
        public int TotalJpEarned;
        public int AvailableJp;
        public int JobLevel = 1;
        public bool IsMastered;
    }

    [Serializable]
    public class ArcanaClassMasteryEntry
    {
        public string ClassId;
        public int TotalJpEarned;
        public int MasteryLevel = 1;
    }

    [Serializable]
    public class ActiveStatusEffect
    {
        public StatusEffectType Type;
        public float RemainingSeconds;
        public float TickTimer;
    }

    [Serializable]
    public class SkillCooldownEntry
    {
        public string SkillId;
        public float RemainingSeconds;
    }

    /// <summary>
    /// Foto Temporal do Rollback Quântico (Oráculo Quântico — Arcano XIV):
    /// Guarda HP, MP, Posição e Cooldowns de Skills no momento do buff.
    /// Se o aliado morrer enquanto ativo, volta exatamente a esse estado — mantendo 100% do dano causado nos inimigos!
    /// </summary>
    [Serializable]
    public class QuantumRollbackSnapshot
    {
        public bool IsActive;
        public float RemainingSeconds;
        public int SnapshotHp;
        public int SnapshotMp;
        public TileCoord SnapshotPosition;
        public float SnapshotChargeTime;
        public int TriggersCount;
        public List<SkillCooldownEntry> SnapshotCooldowns = new List<SkillCooldownEntry>();
        public List<ActiveStatusEffect> SnapshotPositiveBuffs = new List<ActiveStatusEffect>();
    }

    [Serializable]
    public class ActiveFoodBuff
    {
        public string FoodId;
        public string Name;
        public bool IsSpecialFood;
        public bool IsDrink;
        public float RemainingSeconds;
        public float TotalSeconds;
        public int BuffAtk;
        public int BuffMag;
        public int BuffDef;
        public int BuffSpeed;
        public int BuffMaxHp;
        public int BuffMaxMp;
        public float BuffCritChance;
        public float BuffHitChance;

        public string BuildCompactSummary(bool english = false)
        {
            var parts = new List<string>(8);
            if (BuffAtk > 0) parts.Add(english ? $"+{BuffAtk} ATK" : $"+{BuffAtk} ATQ");
            if (BuffMag > 0) parts.Add($"+{BuffMag} MAG");
            if (BuffDef > 0) parts.Add($"+{BuffDef} DEF");
            if (BuffSpeed > 0) parts.Add(english ? $"+{BuffSpeed} SPD" : $"+{BuffSpeed} VEL");
            if (BuffMaxHp > 0) parts.Add(english ? $"+{BuffMaxHp} Max HP" : $"+{BuffMaxHp} HP Máx");
            if (BuffMaxMp > 0) parts.Add(english ? $"+{BuffMaxMp} Max MP" : $"+{BuffMaxMp} MP Máx");
            if (BuffCritChance > 0f) parts.Add(english ? $"+{(int)Math.Round(BuffCritChance * 100f)}% Crit" : $"+{(int)Math.Round(BuffCritChance * 100f)}% Crít");
            if (BuffHitChance > 0f) parts.Add(english ? $"+{(int)Math.Round(BuffHitChance * 100f)}% Hit" : $"+{(int)Math.Round(BuffHitChance * 100f)}% Acerto");
            return string.Join(" · ", parts);
        }
    }

    public enum TroopOriginKind
    {
        BiologicalClone = 0, // Gasta Matéria Orgânica + Minerais (Soldados FFT)
        MechUnit = 1,        // Gasta Metais + Minerais (Mechas de Combate)
        SporeMutant = 2      // Gasta muita Matéria Orgânica (Criaturas Bio-Mutantes)
    }

    public enum CoreAttributeType
    {
        Strength = 0,
        Intelligence = 1,
        Dexterity = 2,
        Stamina = 3,
        Dharma = 4,      // Darma: +0.1% Bônus de Drop + 0.5% Crítico por ponto
        Resistance = 5,  // Resistência: +0.5% de resistência a 1 elemento aleatório por ponto
        Wisdom = 6,      // Sabedoria: +0.2 MP/s de regeneração passiva de mana por ponto
        Speed = 7        // Speed: +1% Movimento · +1,5% Estudo Arcano · +2% Coleta & Fazenda por ponto (ver SpeedStatRules)
    }

    public enum ElementalResistanceSlot
    {
        Fire = 0,
        Ice = 1,
        Poison = 2,
        Lightning = 3,
        Cosmic = 4
    }

    [Serializable]
    public class ElementalResistanceProfile
    {
        public int Fire;
        public int Ice;
        public int Poison;
        public int Lightning;
        public int Cosmic;

        public int GetResistance(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return Math.Clamp(Fire, 0, 100);
                case ElementType.Ice: return Math.Clamp(Ice, 0, 100);
                case ElementType.Lightning: return Math.Clamp(Lightning, 0, 100);
                case ElementType.Cosmic: return Math.Clamp(Cosmic, 0, 100);
                default: return 0;
            }
        }

        public int GetResistanceForStatus(StatusEffectType status)
        {
            switch (status)
            {
                case StatusEffectType.Poison: return Math.Clamp(Poison, 0, 100);
                case StatusEffectType.Burn: return Math.Clamp(Fire, 0, 100);
                default: return 0;
            }
        }

        public void SetResistance(ElementType element, int value)
        {
            int clamped = Math.Clamp(value, 0, 100);
            switch (element)
            {
                case ElementType.Fire: Fire = clamped; break;
                case ElementType.Ice: Ice = clamped; break;
                case ElementType.Lightning: Lightning = clamped; break;
                case ElementType.Cosmic: Cosmic = clamped; break;
            }
        }

        public ElementalResistanceProfile Clone() => new ElementalResistanceProfile
        {
            Fire = Math.Clamp(Fire, 0, 100),
            Ice = Math.Clamp(Ice, 0, 100),
            Poison = Math.Clamp(Poison, 0, 100),
            Lightning = Math.Clamp(Lightning, 0, 100),
            Cosmic = Math.Clamp(Cosmic, 0, 100)
        };
    }

    [Serializable]
    public class SkillRankEntry
    {
        public string SkillId;
        public int Rank;
        public bool IsTranscended;
    }

    [Serializable]
    public class CombatUnitState
    {
        public string UnitId;
        public string Name;
        public string BodyPresetId = "";
        public bool IsCanonicalAlly;
        /// <summary>Indica membro sazonal/de evento (Personagem Principal, Lendário ou Classe NPC) que entra e sai da PT conforme o evento.</summary>
        public bool IsSeasonalEventMember;
        /// <summary>Identificador do evento que vinculou temporariamente este membro à PT (usado para saída automática ao fim do evento).</summary>
        public string SeasonalEventId = "";
        public bool IsPlayerTeam;
        public string MonsterSpeciesId;
        public TroopOriginKind OriginKind = TroopOriginKind.BiologicalClone;
        public JobType ActiveJob = JobType.Colonist;
        public JobType SecondaryJob = JobType.Colonist;
        public string EquippedPassiveId;

        public int Level = 1;
        public int Experience;
        // Linha de base do XP já consolidado (salvo ao retornar à Nave-Mãe Planetária ou em Checkpoint).
        // Todo XP acima desta linha de base fica pendente/em risco e é perdido se o jogador morrer antes de retornar.
        public int ConsolidatedLevel;
        public int ConsolidatedExperience;
        public int JobPoints = 120; // espelho do AvailableJp do ActiveJob para compatibilidade

        // Sistema de Morte em 3 Rounds estilo FFT (caído no chão -> se não reviver em 3 rounds vira Bola Biológica ou Baú!)
        public bool IsDowned;
        public int DownedRoundsRemaining;
        public bool IsPermanentlyDead;

        // Sistema de Sobrevivência — Fome & Sede (Personagem Principal e Personagens Secundários)
        public float Hunger = 100f;
        public float Thirst = 100f;
        public bool SurvivalNeedsInitialized;
        public bool DiedFromStarvationOrDehydration;
        public float HydrationShieldHours;
        public float HydrationDrainReduction;
        public string HydrationSourceName = "";

        public float Hunger01 => Math.Max(0f, Math.Min(1f, Hunger / 100f));
        public float Thirst01 => Math.Max(0f, Math.Min(1f, Thirst / 100f));
        public bool IsHungryWarning => Hunger <= 25f;
        public bool IsThirstyWarning => Thirst <= 25f;
        public bool IsStarvingAndDehydrated => Hunger <= 0.01f && Thirst <= 0.01f;
        public bool HasHydrationShield => HydrationShieldHours > 0.01f && HydrationDrainReduction > 0.001f;

        // Sistema de Estudo / Academia (24h, 48h ou 78h conforme o Tier 1..3 sorteado; ganha ★ no nome e habilidade especial)
        public int GraduationStars;
        public bool IsCurrentlyStudying;
        public int StudyTierRolled; // 1 = 24h, 2 = 48h, 3 = 78h
        public float StudyHoursRemaining;
        public JobType PendingStudyTargetJob = JobType.Colonist;
        public List<JobType> StudiedUnlockedJobs = new List<JobType>();
        public List<string> GraduatedSpecialSkillIds = new List<string>();

        public string AssignedPlanetId = "planet_terra_verde";

        public string DisplayNameWithStars =>
            GraduationStars > 0 ? $"{Name} {new string('★', GraduationStars)}" : Name;

        public int BaseMaxHp = 110;
        public int BaseMaxMp = 35;
        public int BaseAtk = 18;
        public int BaseMag = 14;
        public int BaseDef = 10;
        public int BaseSpeed = 10;

        // Árvore de Atributos RPG (R1: Level Up + Status + Peso Máximo + Resistências Elementais + Darma/Resistência/Sabedoria)
        public const int BaseAttributeBaseline = 10;
        public int Strength = BaseAttributeBaseline;
        public int Intelligence = BaseAttributeBaseline;
        public int Dexterity = BaseAttributeBaseline;
        public int Stamina = BaseAttributeBaseline;
        public int Dharma = BaseAttributeBaseline;
        public int Resistance = BaseAttributeBaseline;
        public int Wisdom = BaseAttributeBaseline;
        public int SpeedStat = BaseAttributeBaseline; // Speed (t504u): movimento, estudo arcano, mineração & fazenda
        // Valores confirmados/salvos pelo jogador (depois de salvo, só Poção do Esquecimento reseta!)
        public int CommittedStrength = BaseAttributeBaseline;
        public int CommittedIntelligence = BaseAttributeBaseline;
        public int CommittedDexterity = BaseAttributeBaseline;
        public int CommittedStamina = BaseAttributeBaseline;
        public int CommittedDharma = BaseAttributeBaseline;
        public int CommittedResistance = BaseAttributeBaseline;
        public int CommittedWisdom = BaseAttributeBaseline;
        public int CommittedSpeedStat = BaseAttributeBaseline;
        public bool HasAttributeCommitBaseline;
        public int UnspentAttributePoints = 0;
        public bool AutoLevelUpEnabled = false;
        public AutoLevelUpDestinyMode AutoLevelUpDestiny = AutoLevelUpDestinyMode.Balanced;
        public ElementalResistanceProfile Resistances = new ElementalResistanceProfile();

        // Bônus aleatórios de +0,5% (1 passo = 0,5%) ganhos por ponto em Resistência
        public int ResistanceFireHalfSteps;
        public int ResistanceIceHalfSteps;
        public int ResistancePoisonHalfSteps;
        public int ResistanceLightningHalfSteps;
        public int ResistanceCosmicHalfSteps;
        public int CommittedResistanceFireHalfSteps;
        public int CommittedResistanceIceHalfSteps;
        public int CommittedResistancePoisonHalfSteps;
        public int CommittedResistanceLightningHalfSteps;
        public int CommittedResistanceCosmicHalfSteps;
        public List<ElementalResistanceSlot> PendingResistanceDraftElements = new List<ElementalResistanceSlot>();
        [NonSerialized] public ElementalResistanceSlot LastRolledResistanceSlot = ElementalResistanceSlot.Fire;
        [NonSerialized] public bool HasLastRolledResistanceSlot;
        [NonSerialized] private ManaRegenState _mpRegenState;

        public int StrDelta => Math.Max(0, Strength - BaseAttributeBaseline);
        public int IntDelta => Math.Max(0, Intelligence - BaseAttributeBaseline);
        public int DexDelta => Math.Max(0, Dexterity - BaseAttributeBaseline);
        public int StaDelta => Math.Max(0, Stamina - BaseAttributeBaseline);
        public int DharmaDelta => Math.Max(0, Dharma - BaseAttributeBaseline);
        public int ResistanceDelta => Math.Max(0, Resistance - BaseAttributeBaseline);
        public int WisdomDelta => Math.Max(0, Wisdom - BaseAttributeBaseline);
        public int SpeedStatDelta => Math.Max(0, SpeedStat - BaseAttributeBaseline);

        /// <summary>Speed: multiplicador de velocidade de movimento do herói (+1%/pt, teto em SpeedStatRules).</summary>
        public float SpeedMovementMultiplier => SpeedStatRules.MovementMultiplier(SpeedStatDelta);
        /// <summary>Speed: multiplicador do ritmo de Estudo Arcano (+1,5%/pt): horas de Academia e JP de aprendizado.</summary>
        public float SpeedArcaneStudyMultiplier => SpeedStatRules.ArcaneStudyMultiplier(SpeedStatDelta);
        /// <summary>Speed: multiplicador do ritmo de Coleta, Mineração & Fazenda (+2%/pt).</summary>
        public float SpeedHarvestMultiplier => SpeedStatRules.HarvestMultiplier(SpeedStatDelta);

        /// <summary>Darma: +0,1% de chance bônus de drop por ponto investido.</summary>
        public float DropBonusChancePercent => DharmaDelta * 0.1f;

        /// <summary>Multiplicador de sorte/drop aplicado às rolagens de loot (1.0 + DropBonusChancePercent / 100).</summary>
        public float DropLuckMultiplier => 1.0f + (DropBonusChancePercent / 100f);

        /// <summary>Parte fixa da Sabedoria (+0,2 MP/s por ponto investido). Usada pelo Poder de Combate.</summary>
        public float WisdomMpRegenPerSecond => WisdomDelta * ManaRegenRules.WisdomMpPerSecondPerPoint;

        /// <summary>
        /// Regeneração passiva de MP FORA de combate, em MP/s (ficha "Regen. de Mana"): % do MP máximo
        /// (base + Inteligência + nível + equipamento) + Sabedoria fixa. Em combate vale <see cref="PassiveMpRegenInCombatPerSecond"/>.
        /// </summary>
        public float PassiveMpRegenPerSecond
        {
            get
            {
                return ManaRegenRules.OutOfCombatPerSecond(MaxMp, Level, IntDelta, WisdomDelta,
                    GearPassiveEffectsEngine.Evaluate(this).PercentMpRegenPerRound);
            }
        }

        /// <summary>Taxa de MP/s enquanto em combate (~35% da taxa fora de combate).</summary>
        public float PassiveMpRegenInCombatPerSecond => ManaRegenRules.InCombatPerSecond(PassiveMpRegenPerSecond);

        /// <summary>True enquanto a janela de combate (dano sofrido / MP gasto nos últimos 4 s) está ativa.</summary>
        public bool IsInManaRegenCombat => ManaRegenRules.IsInCombat(_mpRegenState);

        /// <summary>Marca atividade de combate (a regen cai para a taxa de combate por ~4 s).</summary>
        public void NotifyManaRegenCombat()
        {
            if (_mpRegenState == null) _mpRegenState = new ManaRegenState();
            ManaRegenRules.NotifyCombat(_mpRegenState);
        }

        // Bônus de equipamento (PercentMpRegenPerRound) com cache de 1 s para não reavaliar o equipamento todo quadro.
        private float GearMpRegenPctPerRound(ManaRegenState st, float dt)
        {
            st.GearRefreshTimer += dt;
            if (st.GearRefreshTimer >= 1f)
            {
                st.GearRefreshTimer = 0f;
                st.GearPctPerRound = GearPassiveEffectsEngine.Evaluate(this).PercentMpRegenPerRound;
            }
            return st.GearPctPerRound;
        }

        /// <summary>
        /// Regeneração passiva de mana por tick (todas as cenas de jogo chamam por quadro com dt já pausável).
        /// Acumula frações, não regenera morto, taxa de combate quando sofreu dano/gastou MP há menos de 4 s.
        /// </summary>
        public int TickPassiveManaRegen(float dt)
        {
            var st = _mpRegenState ?? (_mpRegenState = new ManaRegenState());
            float gearPct = GearMpRegenPctPerRound(st, Math.Max(0f, dt));
            int maxMp = MaxMp;
            float outRate = ManaRegenRules.OutOfCombatPerSecond(maxMp, Level, IntDelta, WisdomDelta, gearPct);
            int gained = ManaRegenRules.Step(st, dt, IsAlive, CurrentHp, CurrentMp, maxMp, outRate);
            if (gained > 0) CurrentMp = Math.Min(maxMp, CurrentMp + gained);
            return gained;
        }

        public int GetResistanceHalfSteps(ElementalResistanceSlot slot)
        {
            switch (slot)
            {
                case ElementalResistanceSlot.Fire: return Math.Max(0, ResistanceFireHalfSteps);
                case ElementalResistanceSlot.Ice: return Math.Max(0, ResistanceIceHalfSteps);
                case ElementalResistanceSlot.Poison: return Math.Max(0, ResistancePoisonHalfSteps);
                case ElementalResistanceSlot.Lightning: return Math.Max(0, ResistanceLightningHalfSteps);
                case ElementalResistanceSlot.Cosmic: return Math.Max(0, ResistanceCosmicHalfSteps);
                default: return 0;
            }
        }

        internal void AddResistanceHalfStep(ElementalResistanceSlot slot, int delta)
        {
            switch (slot)
            {
                case ElementalResistanceSlot.Fire: ResistanceFireHalfSteps = Math.Max(0, ResistanceFireHalfSteps + delta); break;
                case ElementalResistanceSlot.Ice: ResistanceIceHalfSteps = Math.Max(0, ResistanceIceHalfSteps + delta); break;
                case ElementalResistanceSlot.Poison: ResistancePoisonHalfSteps = Math.Max(0, ResistancePoisonHalfSteps + delta); break;
                case ElementalResistanceSlot.Lightning: ResistanceLightningHalfSteps = Math.Max(0, ResistanceLightningHalfSteps + delta); break;
                case ElementalResistanceSlot.Cosmic: ResistanceCosmicHalfSteps = Math.Max(0, ResistanceCosmicHalfSteps + delta); break;
            }
        }

        public float GetResistanceAttributeBonusPercent(ElementalResistanceSlot slot) => GetResistanceHalfSteps(slot) * 0.5f;

        public float GetEffectiveElementalResistancePercent(ElementalResistanceSlot slot, bool includeEquipmentAllBonus = false)
        {
            int baseVal = 0;
            if (Resistances != null)
            {
                switch (slot)
                {
                    case ElementalResistanceSlot.Fire: baseVal = Resistances.Fire; break;
                    case ElementalResistanceSlot.Ice: baseVal = Resistances.Ice; break;
                    case ElementalResistanceSlot.Poison: baseVal = Resistances.Poison; break;
                    case ElementalResistanceSlot.Lightning: baseVal = Resistances.Lightning; break;
                    case ElementalResistanceSlot.Cosmic: baseVal = Resistances.Cosmic; break;
                }
            }
            float total = baseVal + GetResistanceAttributeBonusPercent(slot);
            if (includeEquipmentAllBonus)
                total += EquippedAllElementalResistBonusPercent * 100f;
            return Math.Max(0f, Math.Min(100f, total));
        }

        public float GetEffectiveResistanceForElement(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Fire);
                case ElementType.Ice: return GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Ice);
                case ElementType.Lightning: return GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Lightning);
                case ElementType.Cosmic: return GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Cosmic);
                default: return Resistances != null ? Resistances.GetResistance(element) : 0f;
            }
        }

        public float GetEffectiveResistanceForStatus(StatusEffectType status)
        {
            switch (status)
            {
                case StatusEffectType.Poison: return GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Poison);
                case StatusEffectType.Burn: return GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Fire);
                default: return Resistances != null ? Resistances.GetResistanceForStatus(status) : 0f;
            }
        }

        public float MaxCarryWeightBonus => StrDelta * 2.5f + StaDelta * 1.5f;

        public void EnsureCommittedAttributesBaseline()
        {
            // Retrocompatibilidade com saves antigos onde Dharma/Resistance/Wisdom foram desserializados como 0
            if (Dharma < BaseAttributeBaseline) Dharma = BaseAttributeBaseline;
            if (Resistance < BaseAttributeBaseline) Resistance = BaseAttributeBaseline;
            if (Wisdom < BaseAttributeBaseline) Wisdom = BaseAttributeBaseline;
            if (SpeedStat < BaseAttributeBaseline) SpeedStat = BaseAttributeBaseline;
            if (PendingResistanceDraftElements == null) PendingResistanceDraftElements = new List<ElementalResistanceSlot>();

            if (!HasAttributeCommitBaseline)
            {
                CommittedStrength = Math.Max(BaseAttributeBaseline, Strength);
                CommittedIntelligence = Math.Max(BaseAttributeBaseline, Intelligence);
                CommittedDexterity = Math.Max(BaseAttributeBaseline, Dexterity);
                CommittedStamina = Math.Max(BaseAttributeBaseline, Stamina);
                CommittedDharma = Math.Max(BaseAttributeBaseline, Dharma);
                CommittedResistance = Math.Max(BaseAttributeBaseline, Resistance);
                CommittedWisdom = Math.Max(BaseAttributeBaseline, Wisdom);
                CommittedSpeedStat = Math.Max(BaseAttributeBaseline, SpeedStat);
                CommittedResistanceFireHalfSteps = Math.Max(0, ResistanceFireHalfSteps);
                CommittedResistanceIceHalfSteps = Math.Max(0, ResistanceIceHalfSteps);
                CommittedResistancePoisonHalfSteps = Math.Max(0, ResistancePoisonHalfSteps);
                CommittedResistanceLightningHalfSteps = Math.Max(0, ResistanceLightningHalfSteps);
                CommittedResistanceCosmicHalfSteps = Math.Max(0, ResistanceCosmicHalfSteps);
                HasAttributeCommitBaseline = true;
                return;
            }

            if (CommittedDharma < BaseAttributeBaseline) CommittedDharma = Math.Max(BaseAttributeBaseline, Dharma);
            if (CommittedResistance < BaseAttributeBaseline) CommittedResistance = Math.Max(BaseAttributeBaseline, Resistance);
            if (CommittedWisdom < BaseAttributeBaseline) CommittedWisdom = Math.Max(BaseAttributeBaseline, Wisdom);
            if (CommittedSpeedStat < BaseAttributeBaseline) CommittedSpeedStat = Math.Max(BaseAttributeBaseline, SpeedStat);
        }

        public int GetCommittedAttribute(CoreAttributeType attr)
        {
            EnsureCommittedAttributesBaseline();
            switch (attr)
            {
                case CoreAttributeType.Strength: return CommittedStrength;
                case CoreAttributeType.Intelligence: return CommittedIntelligence;
                case CoreAttributeType.Dexterity: return CommittedDexterity;
                case CoreAttributeType.Stamina: return CommittedStamina;
                case CoreAttributeType.Dharma: return CommittedDharma;
                case CoreAttributeType.Resistance: return CommittedResistance;
                case CoreAttributeType.Wisdom: return CommittedWisdom;
                case CoreAttributeType.Speed: return CommittedSpeedStat;
                default: return BaseAttributeBaseline;
            }
        }

        public int GetPendingDraftPoints(CoreAttributeType attr) =>
            Math.Max(0, GetAttribute(attr) - GetCommittedAttribute(attr));

        public int TotalPendingAttributeDraftPoints
        {
            get
            {
                EnsureCommittedAttributesBaseline();
                return GetPendingDraftPoints(CoreAttributeType.Strength)
                     + GetPendingDraftPoints(CoreAttributeType.Intelligence)
                     + GetPendingDraftPoints(CoreAttributeType.Dexterity)
                     + GetPendingDraftPoints(CoreAttributeType.Stamina)
                     + GetPendingDraftPoints(CoreAttributeType.Dharma)
                     + GetPendingDraftPoints(CoreAttributeType.Resistance)
                     + GetPendingDraftPoints(CoreAttributeType.Wisdom)
                     + GetPendingDraftPoints(CoreAttributeType.Speed);
            }
        }

        public bool HasPendingAttributeDraft => TotalPendingAttributeDraftPoints > 0;

        public int TotalCommittedInvestedPoints
        {
            get
            {
                EnsureCommittedAttributesBaseline();
                return Math.Max(0, CommittedStrength - BaseAttributeBaseline)
                     + Math.Max(0, CommittedIntelligence - BaseAttributeBaseline)
                     + Math.Max(0, CommittedDexterity - BaseAttributeBaseline)
                     + Math.Max(0, CommittedStamina - BaseAttributeBaseline)
                     + Math.Max(0, CommittedDharma - BaseAttributeBaseline)
                     + Math.Max(0, CommittedResistance - BaseAttributeBaseline)
                     + Math.Max(0, CommittedWisdom - BaseAttributeBaseline)
                     + Math.Max(0, CommittedSpeedStat - BaseAttributeBaseline);
            }
        }

        public int TotalInvestedAttributePoints => StrDelta + IntDelta + DexDelta + StaDelta + DharmaDelta + ResistanceDelta + WisdomDelta + SpeedStatDelta;

        public int GetAttribute(CoreAttributeType attr)
        {
            EnsureCommittedAttributesBaseline();
            switch (attr)
            {
                case CoreAttributeType.Strength: return Strength;
                case CoreAttributeType.Intelligence: return Intelligence;
                case CoreAttributeType.Dexterity: return Dexterity;
                case CoreAttributeType.Stamina: return Stamina;
                case CoreAttributeType.Dharma: return Dharma;
                case CoreAttributeType.Resistance: return Resistance;
                case CoreAttributeType.Wisdom: return Wisdom;
                case CoreAttributeType.Speed: return SpeedStat;
                default: return BaseAttributeBaseline;
            }
        }

        // Atributos Cósmicos da Bíblia "Crônicas do Éter Partido"
        public int Bravery = 70; // Determinação (0..100)
        public int Faith = 70;   // Sintonia (0..100)
        public string ArcanaClassId = "sucateiro";
        /// <summary>
        /// Identidade permanente da Tier Base do personagem ("herdeiro_anu" | LegendaryId único | "clone_soldier").
        /// Nunca é sobrescrita quando o personagem troca de Classe Arcana.
        /// </summary>
        public string BaseLineageId = "";
        public int CrystallizedKills;

        public int EffectiveFaith
        {
            get
            {
                if (HasStatus(StatusEffectType.Atheist)) return 0;
                if (HasStatus(StatusEffectType.Faith)) return 100;
                return Math.Max(0, Math.Min(100, Faith));
            }
        }

        public int CurrentHp = 110;
        public int CurrentMp = 35;
        public float ChargeTime; // 0..100 em tempo real

        public TileCoord Position;
        public Facing4 Facing = Facing4.South;

        // Equipamentos completos: Arma Principal + Armaduras (Corpo, Antebraço, Braço, Perna/Caneleira/Joelho, Pés) + Acessórios (Cabeça, Colar, Anel, Arma Oculta)
        public string EquippedWeaponId;
        public string EquippedShieldOrOffhandId;
        public string EquippedArmorId;           // Corpo / Peitoral
        public string EquippedForearmId;         // Antebraço
        public string EquippedArmId;             // Braço
        public string EquippedLegShinKneeId;     // Perna / Caneleira / Joelho
        public string EquippedFeetId;            // Pés / Botas
        public string EquippedHeadpieceId;       // Adereço de Cabeça (ex: Cocar Cósmico)
        public string EquippedNecklaceId;        // Colar 1
        public string EquippedRingId;            // Anel 1
        public string EquippedRing2Id;           // Anel 2
        public string EquippedGlovesId;          // Luvas / Manoplas
        public string EquippedHiddenWeaponId;    // Arma Oculta
        public string EquippedPetId;             // Pet Companheiro (1 por vez: status passivos + segue no mapa)
        /// <summary>Marcado quando o jogador desequipa explicitamente a arma/mão esquerda/anel para impedir re-equip automático ao atualizar a ficha.</summary>
        public bool WeaponManuallyUnequipped;
        public bool OffhandManuallyUnequipped;
        public bool RingManuallyUnequipped;
        public List<EquippedGemSocketEntry> SocketedGems = new List<EquippedGemSocketEntry>(); // Gemas engastadas (0..5 por slot)

        public List<string> UnlockedSkillIds = new List<string>();
        /// <summary>Barra de habilidades (8 slots, "" = vazio): quais skills estão ligadas a cada hotkey. Salvo por personagem.</summary>
        public List<string> HotbarSkillIds = new List<string>();
        /// <summary>Skills já oferecidas à barra (para não reaparecerem depois que o jogador as tirou do slot).</summary>
        public List<string> HotbarKnownSkillIds = new List<string>();
        /// <summary>0 = save antigo (migra a ordem fixa antiga na 1ª leitura); 1 = vínculos livres.</summary>
        public int HotbarVersion;
        public List<SkillRankEntry> SkillRanks = new List<SkillRankEntry>();
        public List<JobProgressEntry> JobProgress = new List<JobProgressEntry>();
        public List<ArcanaClassMasteryEntry> ArcanaClassProgress = new List<ArcanaClassMasteryEntry>();
        /// <summary>Nós desbloqueados na Matriz Astral de Passivas (salvo automaticamente por personagem no JsonUtility).</summary>
        public List<string> UnlockedPassiveNodeIds = new List<string>();
        /// <summary>Pontos Astrais extras concedidos por marcos/recompensas especiais (somados aos pontos de nível).</summary>
        public int BonusAstralPassivePoints;
        public List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
        public List<SkillCooldownEntry> SkillCooldowns = new List<SkillCooldownEntry>();
        public QuantumRollbackSnapshot QuantumRollback = new QuantumRollbackSnapshot();
        public List<ActiveFoodBuff> ActiveFoodBuffs = new List<ActiveFoodBuff>();
        public List<ActivePotionBuff> ActivePotionBuffs = new List<ActivePotionBuff>();

        /// <summary>Bônus sincronizados em runtime da Maestria de Arma (+0..+17) e da Maestria compartilhada do tipo (WeaponKind).</summary>
        [NonSerialized] public float ActiveWeaponMasteryDamageMult = 1.0f;
        [NonSerialized] public float ActiveWeaponMasteryCritBonus;
        [NonSerialized] public float ActiveWeaponMasteryHitBonus;

        public int GetSkillRank(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return 0;
            if (SkillRanks != null)
            {
                var entry = SkillRanks.Find(r => string.Equals(r.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
                if (entry != null && entry.Rank > 0) return entry.Rank;
            }
            if (UnlockedSkillIds != null && UnlockedSkillIds.Exists(id => string.Equals(id, skillId, StringComparison.OrdinalIgnoreCase)))
                return 1;
            return 0;
        }

        public void SetSkillRank(string skillId, int rank)
        {
            if (string.IsNullOrEmpty(skillId)) return;
            if (SkillRanks == null) SkillRanks = new List<SkillRankEntry>();
            int clamped = Math.Max(0, rank);
            var entry = SkillRanks.Find(r => string.Equals(r.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            if (entry != null) entry.Rank = clamped;
            else if (clamped > 0) SkillRanks.Add(new SkillRankEntry { SkillId = skillId, Rank = clamped });

            if (clamped > 0 && UnlockedSkillIds != null && !UnlockedSkillIds.Exists(id => string.Equals(id, skillId, StringComparison.OrdinalIgnoreCase)))
                UnlockedSkillIds.Add(skillId);
        }

        public bool IsSkillTranscended(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || SkillRanks == null) return false;
            var entry = SkillRanks.Find(r => string.Equals(r.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            return entry != null && entry.IsTranscended;
        }

        public void SetSkillTranscended(string skillId, bool transcended)
        {
            if (string.IsNullOrEmpty(skillId)) return;
            if (SkillRanks == null) SkillRanks = new List<SkillRankEntry>();
            var entry = SkillRanks.Find(r => string.Equals(r.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            if (entry != null)
            {
                entry.IsTranscended = transcended;
            }
            else if (transcended)
            {
                int rank = Math.Max(1, GetSkillRank(skillId));
                SkillRanks.Add(new SkillRankEntry { SkillId = skillId, Rank = rank, IsTranscended = true });
            }
        }

        /// <summary>Recarga global (GCD) de 1,0s aplicada a todas as habilidades após qualquer conjuração.</summary>
        public const float GlobalCooldownSeconds = 1.0f;

        [NonSerialized] public float GlobalCooldownRemaining;

        public bool IsOnGlobalCooldown => GlobalCooldownRemaining > 0.01f;

        public void TriggerGlobalCooldown(float seconds = GlobalCooldownSeconds)
        {
            if (seconds <= 0f) return;
            GlobalCooldownRemaining = Math.Max(GlobalCooldownRemaining, seconds);
        }

        public void TickGlobalCooldown(float dt)
        {
            if (dt <= 0f || GlobalCooldownRemaining <= 0f) return;
            GlobalCooldownRemaining = Math.Max(0f, GlobalCooldownRemaining - dt);
        }

        public float GetSkillCooldown(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || SkillCooldowns == null) return 0f;
            var cd = SkillCooldowns.Find(c => string.Equals(c.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            return cd != null ? Math.Max(0f, cd.RemainingSeconds) : 0f;
        }

        /// <summary>Retorna o maior tempo restante entre a recarga própria da habilidade e o GCD global (1,0s).</summary>
        public float GetEffectiveSkillCooldown(string skillId)
        {
            return Math.Max(GetSkillCooldown(skillId), Math.Max(0f, GlobalCooldownRemaining));
        }

        public bool IsSkillOnCooldown(string skillId) => GetEffectiveSkillCooldown(skillId) > 0.01f;

        /// <summary>
        /// Retorna true se o personagem possuir QUALQUER habilidade/magia em cooldown (> 0,05s).
        /// Regra anti-exploit: impede retirar o personagem da party ativa ou trocar de classe enquanto houver recarga ativa.
        /// </summary>
        public bool HasAnySkillOnCooldown()
        {
            if (GlobalCooldownRemaining > 0.05f) return true;
            if (SkillCooldowns == null || SkillCooldowns.Count == 0) return false;
            for (int i = 0; i < SkillCooldowns.Count; i++)
            {
                if (SkillCooldowns[i] != null && SkillCooldowns[i].RemainingSeconds > 0.05f)
                    return true;
            }
            return false;
        }

        public bool GetLongestActiveCooldown(out string skillId, out float remainingSeconds)
        {
            skillId = "";
            remainingSeconds = 0f;
            if (SkillCooldowns == null || SkillCooldowns.Count == 0) return false;
            for (int i = 0; i < SkillCooldowns.Count; i++)
            {
                var c = SkillCooldowns[i];
                if (c != null && c.RemainingSeconds > remainingSeconds && c.RemainingSeconds > 0.05f)
                {
                    remainingSeconds = c.RemainingSeconds;
                    skillId = c.SkillId ?? "";
                }
            }
            return remainingSeconds > 0.05f;
        }

        public static string FormatCooldownDuration(float remainingSeconds)
        {
            if (remainingSeconds <= 0.05f) return "0s";
            if (remainingSeconds >= 60f)
            {
                int total = (int)Math.Ceiling(remainingSeconds);
                int mins = total / 60;
                int secs = total % 60;
                return $"{mins}m{secs:00}s";
            }
            return remainingSeconds >= 10f
                ? $"{(int)Math.Ceiling(remainingSeconds)}s"
                : $"{remainingSeconds:0.0}s";
        }

        public void SetSkillCooldown(string skillId, float seconds)
        {
            if (string.IsNullOrEmpty(skillId) || seconds <= 0f) return;
            if (SkillCooldowns == null) SkillCooldowns = new List<SkillCooldownEntry>();
            var existing = SkillCooldowns.Find(c => string.Equals(c.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            if (existing != null) existing.RemainingSeconds = Math.Max(existing.RemainingSeconds, seconds);
            else SkillCooldowns.Add(new SkillCooldownEntry { SkillId = skillId, RemainingSeconds = seconds });
        }

        // Bônus dinâmico de Forja / Mutações / Maestria
        public int BonusFlatAtk;
        public int BonusFlatMag;
        public int BonusFlatDef;
        public int BonusJump;
        // Ledger serializado das passivas da Classe Arcana aplicadas em BonusFlat*/BonusJump (evita stacking infinito após save/reload).
        public string AppliedArcanaPassiveClassId = "";
        public int AppliedArcanaPassiveAtk;
        public int AppliedArcanaPassiveMag;
        public int AppliedArcanaPassiveDef;
        public int AppliedArcanaPassiveJump;
        public int AppliedArcanaPassiveObsAtk;
        public int AppliedArcanaPassiveObsMag;
        public int AppliedArcanaPassiveObsDef;
        public int AppliedArcanaPassiveObsJump;
        public ElementType ElementalAffinity = ElementType.Physical;

        public bool IsAlive => CurrentHp > 0 && !IsDowned && !IsPermanentlyDead;
        public bool CanBeRevived => IsDowned && !IsPermanentlyDead && DownedRoundsRemaining > 0;

        public JobProgressEntry GetOrCreateJobProgress(JobType job)
        {
            var entry = JobProgress.Find(j => j.Job == job);
            if (entry == null)
            {
                entry = new JobProgressEntry { Job = job, JobLevel = 1 };
                JobProgress.Add(entry);
            }
            return entry;
        }

        public ArcanaClassMasteryEntry FindArcanaClassProgress(string classId)
        {
            if (string.IsNullOrWhiteSpace(classId) || ArcanaClassProgress == null) return null;
            return ArcanaClassProgress.Find(a => a != null && string.Equals(a.ClassId, classId, StringComparison.OrdinalIgnoreCase));
        }

        public ArcanaClassMasteryEntry GetOrCreateArcanaClassProgress(string classId)
        {
            if (ArcanaClassProgress == null) ArcanaClassProgress = new List<ArcanaClassMasteryEntry>();
            var entry = FindArcanaClassProgress(classId);
            if (entry == null && !string.IsNullOrWhiteSpace(classId))
            {
                entry = new ArcanaClassMasteryEntry { ClassId = classId.Trim(), MasteryLevel = 1 };
                ArcanaClassProgress.Add(entry);
            }
            return entry;
        }

        public int MasteredJobCount
        {
            get
            {
                int count = 0;
                foreach (var j in JobProgress)
                {
                    if (j.IsMastered) count++;
                }
                return count;
            }
        }

        public IEnumerable<string> EnumerateEquippedItemIds()
        {
            if (!string.IsNullOrEmpty(EquippedWeaponId)) yield return EquippedWeaponId;
            if (!string.IsNullOrEmpty(EquippedShieldOrOffhandId)) yield return EquippedShieldOrOffhandId;
            if (!string.IsNullOrEmpty(EquippedArmorId)) yield return EquippedArmorId;
            if (!string.IsNullOrEmpty(EquippedForearmId)) yield return EquippedForearmId;
            if (!string.IsNullOrEmpty(EquippedArmId)) yield return EquippedArmId;
            if (!string.IsNullOrEmpty(EquippedLegShinKneeId)) yield return EquippedLegShinKneeId;
            if (!string.IsNullOrEmpty(EquippedFeetId)) yield return EquippedFeetId;
            if (!string.IsNullOrEmpty(EquippedHeadpieceId)) yield return EquippedHeadpieceId;
            if (!string.IsNullOrEmpty(EquippedNecklaceId)) yield return EquippedNecklaceId;
            if (!string.IsNullOrEmpty(EquippedRingId)) yield return EquippedRingId;
            if (!string.IsNullOrEmpty(EquippedRing2Id)) yield return EquippedRing2Id;
            if (!string.IsNullOrEmpty(EquippedGlovesId)) yield return EquippedGlovesId;
            if (!string.IsNullOrEmpty(EquippedHiddenWeaponId)) yield return EquippedHiddenWeaponId;
            if (!string.IsNullOrEmpty(EquippedPetId)) yield return EquippedPetId;

            if (SocketedGems != null)
            {
                for (int i = 0; i < SocketedGems.Count; i++)
                {
                    var gemEntry = SocketedGems[i];
                    // Só gemas ativas: item ainda equipado (mesmo HostItemId) e encaixe desperto.
                    if (GemSocketRules.IsEntryActive(this, gemEntry))
                        yield return gemEntry.GemItemId;
                }
            }
        }

        private int SumEquipAndFood(Func<ItemDefinition, int> eqSelector, Func<ActiveFoodBuff, int> foodSelector)
        {
            int total = 0;
            foreach (var id in EnumerateEquippedItemIds())
            {
                var def = ItemCatalog.Get(id);
                if (def != null)
                {
                    int raw = eqSelector(def);
                    // Exclusivo de Armas Únicas (Tier 6): status escalonam dinamicamente pelo nível atual do portador!
                    total += UniqueWeaponScalingSystem.ScaleIntBonus(def, raw, Level);
                }
            }
            if (ActiveFoodBuffs != null)
            {
                foreach (var b in ActiveFoodBuffs)
                    if (b != null && b.RemainingSeconds > 0f) total += foodSelector(b);
            }
            return total;
        }

        private float SumEquipAndFoodFloat(Func<ItemDefinition, float> eqSelector, Func<ActiveFoodBuff, float> foodSelector)
        {
            float total = 0f;
            foreach (var id in EnumerateEquippedItemIds())
            {
                var def = ItemCatalog.Get(id);
                if (def != null)
                {
                    float raw = eqSelector(def);
                    total += UniqueWeaponScalingSystem.ScaleFloatBonus(def, raw, Level);
                }
            }
            if (ActiveFoodBuffs != null)
            {
                foreach (var b in ActiveFoodBuffs)
                    if (b != null && b.RemainingSeconds > 0f) total += foodSelector(b);
            }
            return total;
        }

        private int SumPotionInt(Func<ActivePotionBuff, int> selector)
        {
            int total = 0;
            if (ActivePotionBuffs != null)
            {
                foreach (var p in ActivePotionBuffs)
                    if (p != null && p.RemainingSeconds > 0f) total += selector(p);
            }
            return total;
        }

        private float SumPotionFloat(Func<ActivePotionBuff, float> selector)
        {
            float total = 0f;
            if (ActivePotionBuffs != null)
            {
                foreach (var p in ActivePotionBuffs)
                    if (p != null && p.RemainingSeconds > 0f) total += selector(p);
            }
            return total;
        }

        /// <summary>Avança todos os buffs temporais ativos (poções, comidas e bebidas) em tempo real.</summary>
        public void TickActiveBuffs(float deltaSeconds, List<string> expiredLogs = null)
        {
            if (deltaSeconds <= 0f) return;
            PotionBuffSystem.TickPotionBuffs(new[] { this }, deltaSeconds, expiredLogs);
        }

        public ArmorSetTotalBonuses ActiveArmorSetBonuses => ArmorSetEvaluator.ComputeTotalBonuses(this);
        public AstralPassiveTotals ActiveAstralPassiveBonuses => AstralPassiveEvaluator.EvaluateTotals(this);

        public int MaxHp => Math.Max(1, BaseMaxHp + (Level - 1) * JobCatalog.Get(ActiveJob).HpGrowth + MasteredJobCount * 10
                                        + StaDelta * 8
                                        + SumEquipAndFood(e => e.BonusMaxHp, b => b.BuffMaxHp)
                                        + ActiveArmorSetBonuses.BonusMaxHp
                                        + ActiveAstralPassiveBonuses.BonusMaxHp
                                        + SumPotionInt(p => p.BonusMaxHp));
        public int MaxMp => Math.Max(0, BaseMaxMp + (Level - 1) * JobCatalog.Get(ActiveJob).MpGrowth + MasteredJobCount * 4
                                        + IntDelta * 4
                                        + SumEquipAndFood(e => e.BonusMaxMp, b => b.BuffMaxMp)
                                        + ActiveArmorSetBonuses.BonusMaxMp
                                        + ActiveAstralPassiveBonuses.BonusMaxMp
                                        + SumPotionInt(p => p.BonusMaxMp));

        public int MoveRange
        {
            get
            {
                int bonus = EquippedPassiveId == "passive_move_plus" ? 1 : 0;
                return JobCatalog.Get(ActiveJob).MoveRange + bonus + SumPotionInt(p => p.BonusMoveRange);
            }
        }

        public int JumpHeight
        {
            get
            {
                int bonus = EquippedPassiveId == "passive_jump_plus" ? 1 : 0;
                int equipJump = SumEquipAndFood(e => e.BonusJump, _ => 0);
                return JobCatalog.Get(ActiveJob).JumpHeight + BonusJump + bonus + equipJump;
            }
        }

        private ItemDefinition ResolvePrimaryOrOffhandWeaponDef()
        {
            if (!string.IsNullOrEmpty(EquippedWeaponId))
                return ItemCatalog.Get(EquippedWeaponId);
            if (!string.IsNullOrEmpty(EquippedShieldOrOffhandId))
            {
                var off = ItemCatalog.Get(EquippedShieldOrOffhandId);
                if (EquipmentManager.IsOneHandWeapon(off)) return off;
            }
            return null;
        }

        private int ComputeEquippedWeaponMasteryBonus(bool isMagic)
        {
            float extraPct = ActiveWeaponMasteryDamageMult - 1.0f;
            if (extraPct <= 0.0001f) return 0;
            var def = ResolvePrimaryOrOffhandWeaponDef();
            if (def == null) return 0;
            int sAtk = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, Level);
            int sMag = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, Level);
            int stat = isMagic ? sMag : sAtk;
            if (stat <= 0)
            {
                bool primarilyMagic = sMag > sAtk;
                if (primarilyMagic != isMagic) return 0;
                stat = 10;
            }
            return Math.Max(1, (int)Math.Round(stat * extraPct));
        }

        /// <summary>
        /// Verdadeiro sempre que o personagem empunha 2 armas simultaneamente:
        /// seja uma arma pareada (AttachToBothSides, ex.: Pistolas Duplas) ou 2 armas de 1 mão (Mão Principal + Mão Secundária).
        /// Regra universal de Dual-Wield: SEMPRE mais dano (+sinergia ofensiva), porém ZERO defesa (DEF) de arma.
        /// </summary>
        public bool IsDualWieldingTwoWeapons
        {
            get
            {
                var main = !string.IsNullOrEmpty(EquippedWeaponId) ? ItemCatalog.Get(EquippedWeaponId) : null;
                if (main != null && main.AttachToBothSides) return true;
                if (main == null || string.IsNullOrEmpty(EquippedShieldOrOffhandId)) return false;
                var off = ItemCatalog.Get(EquippedShieldOrOffhandId);
                return off != null && EquipmentManager.IsOneHandWeapon(main) && EquipmentManager.IsOneHandWeapon(off);
            }
        }

        /// <summary>Verdadeiro quando o personagem empunha Pistolas Duplas (pareadas ou duas pistolas de 1 mão).</summary>
        public bool IsUsingDualPistols
        {
            get
            {
                if (!IsDualWieldingTwoWeapons) return false;
                var main = ResolvePrimaryOrOffhandWeaponDef();
                if (main == null) return false;
                return main.WeaponKind == WeaponKind.DualPistols
                    || EquipmentManager.GetDualWieldWeaponFamily(main) == DualWieldWeaponFamily.Pistol;
            }
        }

        private int ComputeDualWieldOffenseBonus(bool isMagic)
        {
            if (!IsDualWieldingTwoWeapons) return 0;
            var main = !string.IsNullOrEmpty(EquippedWeaponId) ? ItemCatalog.Get(EquippedWeaponId) : null;
            var off = !string.IsNullOrEmpty(EquippedShieldOrOffhandId) ? ItemCatalog.Get(EquippedShieldOrOffhandId) : null;
            int mainStat = main != null ? UniqueWeaponScalingSystem.ScaleIntBonus(main, isMagic ? main.BonusMag : main.BonusAtk, Level) : 0;
            int offStat = (off != null && EquipmentManager.IsOneHandWeapon(off)) ? UniqueWeaponScalingSystem.ScaleIntBonus(off, isMagic ? off.BonusMag : off.BonusAtk, Level) : 0;
            int total = mainStat + offStat;
            if (total <= 0) return 0;
            // Arma pareada em 1 slot (ex.: Pistolas Duplas): +22% ofensivo; 2 armas separadas (já somam ambas): +15% sinergia
            bool isPairedSingleItem = main != null && main.AttachToBothSides && offStat <= 0;
            float pct = isPairedSingleItem ? 0.22f : 0.15f;
            int floor = isPairedSingleItem ? 3 : 2;
            return Math.Max(floor, (int)Math.Round(total * pct));
        }

        private int ComputeExcludedDualWieldWeaponDef()
        {
            if (!IsDualWieldingTwoWeapons) return 0;
            int wDef = 0;
            var main = !string.IsNullOrEmpty(EquippedWeaponId) ? ItemCatalog.Get(EquippedWeaponId) : null;
            if (main != null) wDef += UniqueWeaponScalingSystem.ScaleIntBonus(main, main.BonusDef, Level);
            var off = !string.IsNullOrEmpty(EquippedShieldOrOffhandId) ? ItemCatalog.Get(EquippedShieldOrOffhandId) : null;
            if (off != null && EquipmentManager.IsOneHandWeapon(off)) wDef += UniqueWeaponScalingSystem.ScaleIntBonus(off, off.BonusDef, Level);
            return wDef;
        }

        public int EffectiveAtk
        {
            get
            {
                int eqFood = SumEquipAndFood(e => e.BonusAtk, b => b.BuffAtk) + ActiveArmorSetBonuses.BonusAtk + ActiveAstralPassiveBonuses.BonusAtk + SumPotionInt(p => p.BonusAtkFlat) + ComputeEquippedWeaponMasteryBonus(isMagic: false) + ComputeDualWieldOffenseBonus(isMagic: false);
                int raw = BaseAtk + BonusFlatAtk + MasteredJobCount * 2 + StrDelta * 2 + eqFood;
                float jobMult = JobCatalog.Get(ActiveJob).AtkMultiplier;
                float passiveMult = EquippedPassiveId == "passive_atk_up"
                    ? 1.20f + Math.Max(0, GetSkillRank("passive_atk_up") - 1) * 0.05f
                    : 1.0f;
                float potionPctMult = 1.0f + SumPotionFloat(p => p.BonusAtkPercent);
                return Math.Max(1, (int)Math.Round(raw * jobMult * passiveMult * potionPctMult));
            }
        }

        public int EffectiveMag
        {
            get
            {
                int eqFood = SumEquipAndFood(e => e.BonusMag, b => b.BuffMag) + ActiveArmorSetBonuses.BonusMag + ActiveAstralPassiveBonuses.BonusMag + SumPotionInt(p => p.BonusMagFlat) + ComputeEquippedWeaponMasteryBonus(isMagic: true) + ComputeDualWieldOffenseBonus(isMagic: true);
                int raw = BaseMag + BonusFlatMag + MasteredJobCount * 2 + IntDelta * 2 + eqFood;
                float jobMult = JobCatalog.Get(ActiveJob).MagMultiplier;
                float passiveMult = EquippedPassiveId == "passive_mag_up"
                    ? 1.20f + Math.Max(0, GetSkillRank("passive_mag_up") - 1) * 0.05f
                    : 1.0f;
                float potionPctMult = 1.0f + SumPotionFloat(p => p.BonusMagPercent);
                return Math.Max(1, (int)Math.Round(raw * jobMult * passiveMult * potionPctMult));
            }
        }

        public int EffectiveDef => Math.Max(0, BaseDef + BonusFlatDef + StaDelta + (SumEquipAndFood(e => e.BonusDef, b => b.BuffDef) - ComputeExcludedDualWieldWeaponDef()) + ActiveArmorSetBonuses.BonusDef + ActiveAstralPassiveBonuses.BonusDef + SumPotionInt(p => p.BonusDefFlat));
        public int EffectiveSpeed => Math.Max(1, BaseSpeed + (DexDelta / 2) + SumEquipAndFood(e => e.BonusSpeed, b => b.BuffSpeed) + ActiveArmorSetBonuses.BonusSpeed + ActiveAstralPassiveBonuses.BonusSpeed + SumPotionInt(p => p.BonusSpeedFlat) + DrinkAndHydrationSystem.GetHydrationSpeedModifier(this));
        public float BonusCritChance => (DexDelta / 2) * 0.01f + DharmaDelta * 0.005f + ActiveWeaponMasteryCritBonus + SumEquipAndFoodFloat(e => e.BonusCritChance, b => b.BuffCritChance) + ActiveArmorSetBonuses.BonusCritChance + ActiveAstralPassiveBonuses.CritChanceBonus + SumPotionFloat(p => p.BonusCritChance);
        public float BonusHitChance => (DexDelta / 2) * 0.01f + ActiveWeaponMasteryHitBonus + SumEquipAndFoodFloat(e => e.BonusHitChance, b => b.BuffHitChance) + ActiveArmorSetBonuses.BonusHitChance + ActiveAstralPassiveBonuses.HitChanceBonus + SumPotionFloat(p => p.BonusHitChance) + DrinkAndHydrationSystem.GetHydrationHitModifier(this);
        public float PotionCritDamageBonus => SumPotionFloat(p => p.BonusCritDamage);
        public float PotionDamageReduction => Math.Min(0.55f, Math.Max(0f, SumPotionFloat(p => p.DamageReductionPct)));
        public float PotionHasteBonus => Math.Min(0.50f, Math.Max(0f, SumPotionFloat(p => p.BonusHastePct)));
        public float PotionXpMultiplier => 1.0f + SumPotionFloat(p => p.XpMultiplierBonus);
        public float PotionJpMultiplier => 1.0f + SumPotionFloat(p => p.JpMultiplierBonus);
        public float PotionGoldMultiplier => 1.0f + SumPotionFloat(p => p.GoldMultiplierBonus);
        public float PotionCrystalDustMultiplier => 1.0f + SumPotionFloat(p => p.CrystalDustMultiplierBonus);
        public bool HasDebuffImmunity => ActivePotionBuffs != null && ActivePotionBuffs.Exists(p => p.GrantsDebuffImmunity && p.RemainingSeconds > 0f);
        public int EquippedWeaponBonusRange => ResolvePrimaryOrOffhandWeaponDef()?.BonusRange ?? 0;
        public WeaponKind EquippedWeaponKind => ResolvePrimaryOrOffhandWeaponDef()?.WeaponKind ?? WeaponKind.None;

        /// <summary>
        /// Soma do bônus percentual de Attack Speed (Anéis de Atributo T1..T6, equipamentos, Conjuntos de Armadura e Matriz Astral).
        /// </summary>
        public float EquippedAttackSpeedBonusPercent => SumEquipAndFoodFloat(e => e.BonusAttackSpeedPercent, _ => 0f) + ActiveArmorSetBonuses.BonusAttackSpeedPercent + ActiveAstralPassiveBonuses.AttackSpeedBonusPercent;

        /// <summary>
        /// Resistência total a Debuffs fornecida pelos Anéis de Proteção (T1..T6), equipamentos, Conjuntos de Armadura e Matriz Astral.
        /// </summary>
        public float EquippedDebuffResistPercent => Math.Min(0.95f, SumEquipAndFoodFloat(e => e.BonusDebuffResistPercent, _ => 0f) + ActiveArmorSetBonuses.BonusDebuffResistPercent + ActiveAstralPassiveBonuses.DebuffResistPercent);

        /// <summary>
        /// Resistência elemental global fornecida pelos Anéis de Proteção (T1..T6), equipamentos, Conjuntos de Armadura e Matriz Astral.
        /// </summary>
        public float EquippedAllElementalResistBonusPercent => Math.Min(0.85f, SumEquipAndFoodFloat(e => e.BonusElementalResistPercent, _ => 0f) + ActiveArmorSetBonuses.BonusElementalResistPercent + ActiveAstralPassiveBonuses.ElementalResistPercent);

        /// <summary>
        /// Multiplicador de potência de habilidade fornecido pelo Colar de Habilidade equipado (T1 +8% .. T6 +70%).
        /// </summary>
        public float GetEquippedSkillPowerMultiplier(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return 1.0f;
            float bonus = 0f;
            foreach (var id in EnumerateEquippedItemIds())
            {
                var def = ItemCatalog.Get(id);
                if (def != null && !string.IsNullOrEmpty(def.BoostedSkillId)
                    && string.Equals(def.BoostedSkillId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    bonus += def.BoostedSkillPowerBonusPercent;
                }
            }
            return 1.0f + bonus;
        }

        public bool HasStatus(StatusEffectType type)
        {
            foreach (var s in Statuses)
            {
                if (s.Type == type && s.RemainingSeconds > 0f) return true;
            }
            return false;
        }
    }

    public static class JobCatalog
    {
        public static readonly Dictionary<JobType, JobDefinition> Jobs = new Dictionary<JobType, JobDefinition>
        {
            [JobType.Colonist] = new JobDefinition
            {
                Type = JobType.Colonist,
                Name = "Recruta (Base Igual)",
                Tier = 1,
                MoveRange = 4,
                JumpHeight = 2,
                HpGrowth = 14,
                MpGrowth = 5,
                AtkGrowth = 3,
                MagGrowth = 3,
                DefGrowth = 2,
                SpeedGrowth = 1,
                AtkMultiplier = 1.0f,
                MagMultiplier = 1.0f
            },
            [JobType.Vanguard] = new JobDefinition
            {
                Type = JobType.Vanguard,
                Name = "Espadachim (Espada)",
                Tier = 1,
                MoveRange = 4,
                JumpHeight = 1,
                HpGrowth = 22,
                MpGrowth = 3,
                AtkGrowth = 5,
                MagGrowth = 1,
                DefGrowth = 4,
                SpeedGrowth = 1,
                AtkMultiplier = 1.15f,
                MagMultiplier = 0.85f,
                Prerequisites = new List<JobPrerequisite>() // Classe básica inicial (Espada)
            },
            [JobType.BioMage] = new JobDefinition
            {
                Type = JobType.BioMage,
                Name = "Mago (Magia)",
                Tier = 1,
                MoveRange = 3,
                JumpHeight = 1,
                HpGrowth = 11,
                MpGrowth = 10,
                AtkGrowth = 1,
                MagGrowth = 6,
                DefGrowth = 2,
                SpeedGrowth = 1,
                AtkMultiplier = 0.85f,
                MagMultiplier = 1.25f,
                Prerequisites = new List<JobPrerequisite>() // Classe básica inicial (Magia)
            },
            [JobType.StarRanger] = new JobDefinition
            {
                Type = JobType.StarRanger,
                Name = "Arqueiro (Arco)",
                Tier = 1,
                MoveRange = 5,
                JumpHeight = 2,
                HpGrowth = 13,
                MpGrowth = 5,
                AtkGrowth = 4,
                MagGrowth = 2,
                DefGrowth = 2,
                SpeedGrowth = 2,
                AtkMultiplier = 1.10f,
                MagMultiplier = 1.0f,
                Prerequisites = new List<JobPrerequisite>() // Classe básica inicial (Arco)
            },
            [JobType.Engineer] = new JobDefinition
            {
                Type = JobType.Engineer,
                Name = "Engenheiro Tático",
                Tier = 3,
                MoveRange = 4,
                JumpHeight = 1,
                HpGrowth = 15,
                MpGrowth = 7,
                AtkGrowth = 3,
                MagGrowth = 4,
                DefGrowth = 3,
                SpeedGrowth = 1,
                AtkMultiplier = 1.0f,
                MagMultiplier = 1.10f,
                Prerequisites = new List<JobPrerequisite>
                {
                    new JobPrerequisite { RequiredJob = JobType.Colonist, RequiredJobLevel = 2 },
                    new JobPrerequisite { RequiredJob = JobType.BioMage, RequiredJobLevel = 2 }
                }
            },
            [JobType.StarPaladin] = new JobDefinition
            {
                Type = JobType.StarPaladin,
                Name = "Paladino Estelar",
                Tier = 4,
                MoveRange = 4,
                JumpHeight = 2,
                HpGrowth = 24,
                MpGrowth = 8,
                AtkGrowth = 6,
                MagGrowth = 4,
                DefGrowth = 5,
                SpeedGrowth = 2,
                AtkMultiplier = 1.25f,
                MagMultiplier = 1.15f,
                Prerequisites = new List<JobPrerequisite>
                {
                    new JobPrerequisite { RequiredJob = JobType.Vanguard, RequiredJobLevel = 3 },
                    new JobPrerequisite { RequiredJob = JobType.BioMage, RequiredJobLevel = 2 }
                }
            },
            [JobType.VoidChronomancer] = new JobDefinition
            {
                Type = JobType.VoidChronomancer,
                Name = "Cronomante Cósmico",
                Tier = 4,
                MoveRange = 4,
                JumpHeight = 2,
                HpGrowth = 12,
                MpGrowth = 12,
                AtkGrowth = 2,
                MagGrowth = 7,
                DefGrowth = 2,
                SpeedGrowth = 3,
                AtkMultiplier = 0.90f,
                MagMultiplier = 1.35f,
                Prerequisites = new List<JobPrerequisite>
                {
                    new JobPrerequisite { RequiredJob = JobType.BioMage, RequiredJobLevel = 3 },
                    new JobPrerequisite { RequiredJob = JobType.StarRanger, RequiredJobLevel = 2 }
                }
            }
        };

        public static readonly List<SkillDefinition> Skills = new List<SkillDefinition>
        {
            // Colono (Tier 1)
            new SkillDefinition
            {
                Id = "skill_basic_strike",
                Name = "Golpe Tático",
                Description = "Ataque físico padrão (CD 1s, 5 MP).",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = ClassSkillBarAndCooldownSystem.MinBasicMpCost,
                RangeMin = 1,
                RangeMax = 1,
                PowerMultiplier = 1.0f,
                CooldownSeconds = ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds
            },
            new SkillDefinition
            {
                Id = "skill_first_aid",
                Name = "Bio-Cura",
                Description = "Restaura HP de aliado.",
                OwnerJob = JobType.Colonist,
                JpCost = 40,
                MpCost = 8,
                RangeMin = 0,
                RangeMax = 3,
                IsHeal = true,
                IsMagical = true,
                PowerMultiplier = 1.6f
            },
            new SkillDefinition
            {
                Id = "passive_jp_boost",
                Name = "Mente Acadêmica",
                Description = "Passiva: +40% JP ganho em ações.",
                OwnerJob = JobType.Colonist,
                Kind = SkillKind.Passive,
                JpCost = 60
            },

            // Vanguarda (Tier 2)
            new SkillDefinition
            {
                Id = "skill_shield_bash",
                Name = "Impacto de Escudo",
                Description = "Dano + Atordoa alvo.",
                OwnerJob = JobType.Vanguard,
                JpCost = 60,
                MpCost = 10,
                RangeMin = 1,
                RangeMax = 1,
                PowerMultiplier = 1.35f,
                InflictsStatus = StatusEffectType.Stun,
                StatusDuration = 4f
            },
            new SkillDefinition
            {
                Id = "skill_aegis_guard",
                Name = "Barreira Aegis",
                Description = "Cura leve + Escudo (-30% dano).",
                OwnerJob = JobType.Vanguard,
                JpCost = 80,
                MpCost = 12,
                RangeMin = 0,
                RangeMax = 2,
                IsHeal = true,
                PowerMultiplier = 0.6f,
                InflictsStatus = StatusEffectType.Shield,
                StatusDuration = 10f
            },
            new SkillDefinition
            {
                Id = "passive_atk_up",
                Name = "Força Bruta",
                Description = "Passiva: +20% ATK efetivo.",
                OwnerJob = JobType.Vanguard,
                Kind = SkillKind.Passive,
                JpCost = 90
            },

            // Bio-Mago (Tier 2)
            new SkillDefinition
            {
                Id = "skill_flare_burst",
                Name = "Explosão Solar",
                Description = "Fogo em cruz + Queimadura.",
                OwnerJob = JobType.BioMage,
                JpCost = 70,
                MpCost = 14,
                RangeMin = 1,
                RangeMax = 4,
                Shape = TargetShape.Cross,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Fire,
                PowerMultiplier = 1.45f,
                InflictsStatus = StatusEffectType.Burn,
                StatusDuration = 6f
            },
            new SkillDefinition
            {
                Id = "skill_volt_chain",
                Name = "Descarga Cósmica",
                Description = "Raio em diamante + Lentidão.",
                OwnerJob = JobType.BioMage,
                JpCost = 100,
                MpCost = 18,
                RangeMin = 1,
                RangeMax = 5,
                Shape = TargetShape.Diamond,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Lightning,
                PowerMultiplier = 1.6f,
                InflictsStatus = StatusEffectType.Slow,
                StatusDuration = 7f
            },
            new SkillDefinition
            {
                Id = "passive_mag_up",
                Name = "Amplificação Arcana",
                Description = "Passiva: +20% MAG efetivo.",
                OwnerJob = JobType.BioMage,
                Kind = SkillKind.Passive,
                JpCost = 95
            },

            // Atirador Estelar (Tier 3)
            new SkillDefinition
            {
                Id = "skill_sniper_shot",
                Name = "Tiro Orbital",
                Description = "Disparo de longo alcance (2–5).",
                OwnerJob = JobType.StarRanger,
                JpCost = 75,
                MpCost = 10,
                RangeMin = 2,
                RangeMax = 5,
                PowerMultiplier = 1.4f,
                BaseHitChance = 0.98f
            },
            new SkillDefinition
            {
                Id = "passive_move_plus",
                Name = "Passo Leve",
                Description = "Passiva: +1 de alcance de movimento.",
                OwnerJob = JobType.StarRanger,
                Kind = SkillKind.Passive,
                JpCost = 110
            },

            // Engenheiro Tático (Tier 3)
            new SkillDefinition
            {
                Id = "skill_haste_pulse",
                Name = "Pulso de Aceleração",
                Description = "Concede Haste (+50% CT).",
                OwnerJob = JobType.Engineer,
                JpCost = 80,
                MpCost = 12,
                RangeMin = 0,
                RangeMax = 3,
                IsHeal = true,
                PowerMultiplier = 0.35f,
                InflictsStatus = StatusEffectType.Haste,
                StatusDuration = 10f
            },
            new SkillDefinition
            {
                Id = "passive_jump_plus",
                Name = "Propulsor de Salto",
                Description = "Passiva: +1 de altura de pulo.",
                OwnerJob = JobType.Engineer,
                Kind = SkillKind.Passive,
                JpCost = 110
            },

            // Paladino Estelar (Tier 4)
            new SkillDefinition
            {
                Id = "skill_holy_nova",
                Name = "Nova Estelar",
                Description = "Onda cósmica em cruz + Escudo.",
                OwnerJob = JobType.StarPaladin,
                JpCost = 140,
                MpCost = 20,
                RangeMin = 1,
                RangeMax = 3,
                Shape = TargetShape.Cross,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.85f,
                InflictsStatus = StatusEffectType.Shield,
                StatusDuration = 8f
            },
            new SkillDefinition
            {
                Id = "passive_auto_shield",
                Name = "Égide Solar",
                Description = "Passiva: inicia batalhas com Escudo.",
                OwnerJob = JobType.StarPaladin,
                Kind = SkillKind.Passive,
                JpCost = 150
            },

            // Cronomante Cósmico (Tier 4)
            new SkillDefinition
            {
                Id = "skill_meteor_drop",
                Name = "Meteoro do Vazio",
                Description = "Impacto cósmico em diamante + Atordoamento.",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 160,
                MpCost = 24,
                RangeMin = 2,
                RangeMax = 5,
                Shape = TargetShape.Diamond,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 2.0f,
                InflictsStatus = StatusEffectType.Stun,
                StatusDuration = 4f
            },
            new SkillDefinition
            {
                Id = "passive_ct_quick",
                Name = "Fluxo Temporal",
                Description = "Passiva: +25% velocidade de carga CT.",
                OwnerJob = JobType.VoidChronomancer,
                Kind = SkillKind.Passive,
                JpCost = 150
            },

            // ==================== ORÁCULO QUÂNTICO (ARCANO XIV) — 7 MAGIAS EXCLUSIVAS DE TEMPO & ROLLBACK ====================
            new SkillDefinition
            {
                Id = "ora_chrono_dart",
                Name = "Lança do Segundo Partido",
                Description = "Ataque temporal cósmico que aplica Slow — se o alvo já estiver sob Slow, congela em Stop por vários turnos!",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 80,
                MpCost = 10,
                RangeMin = 1,
                RangeMax = 5,
                Shape = TargetShape.Single,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.25f,
                InflictsStatus = StatusEffectType.Slow,
                StatusDuration = 14f,
                QuantumTimeEffect = QuantumTimeEffectKind.SlowEscalatingToStop
            },
            new SkillDefinition
            {
                Id = "ora_time_dilation",
                Name = "Erosão de Segundos",
                Description = "Bolha temporal em cruz: dano cósmico, drena -40 CT e aplica Slow (escala para Stop se já estiver sob Slow).",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 120,
                MpCost = 18,
                RangeMin = 1,
                RangeMax = 5,
                Shape = TargetShape.Cross,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.15f,
                InflictsStatus = StatusEffectType.Slow,
                StatusDuration = 14f,
                CooldownSeconds = 8f,
                QuantumTimeEffect = QuantumTimeEffectKind.TimeDilationArea
            },
            new SkillDefinition
            {
                Id = "ora_stasis_prison",
                Name = "Prisão de Estase Absoluta",
                Description = "Sela o alvo fora do relógio em Stop absoluto por múltiplos turnos (20s) com dano temporal.",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 150,
                MpCost = 22,
                RangeMin = 1,
                RangeMax = 4,
                Shape = TargetShape.Single,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 0.90f,
                InflictsStatus = StatusEffectType.Stop,
                StatusDuration = 20f,
                CooldownSeconds = 12f,
                QuantumTimeEffect = QuantumTimeEffectKind.StasisPrisonMultiTurn
            },
            new SkillDefinition
            {
                Id = "ora_rollback",
                Name = "Rollback Quântico",
                Description = "Grava a Foto Temporal do aliado (HP, MP, posição e cooldowns de skills). Se morrer enquanto o buff durar, volta no tempo inteiro — mantendo TODO o dano que causou nos inimigos!",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 200,
                MpCost = 26,
                RangeMin = 0,
                RangeMax = 5,
                Shape = TargetShape.Single,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.0f,
                StatusDuration = 45f,
                CooldownSeconds = 18f,
                QuantumTimeEffect = QuantumTimeEffectKind.ApplyQuantumRollback
            },
            new SkillDefinition
            {
                Id = "ora_echo_cast",
                Name = "Pulso do Futuro Próximo",
                Description = "Golpe temporal que pulsa duas vezes no relógio: causa dano cósmico imediato + 50% de pulso temporal no mesmo alvo.",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 140,
                MpCost = 16,
                RangeMin = 1,
                RangeMax = 5,
                Shape = TargetShape.Single,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.10f,
                CooldownSeconds = 8f,
                QuantumTimeEffect = QuantumTimeEffectKind.TemporalEchoDoubleHit
            },
            new SkillDefinition
            {
                Id = "ora_accelerate_pulse",
                Name = "Salto de Relógio",
                Description = "Adianta o tempo de um aliado: +65% CT instantâneo, aplica Haste e zera o cooldown de todas as suas skills!",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 130,
                MpCost = 14,
                RangeMin = 0,
                RangeMax = 5,
                Shape = TargetShape.Single,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.0f,
                InflictsStatus = StatusEffectType.Haste,
                StatusDuration = 18f,
                CooldownSeconds = 10f,
                QuantumTimeEffect = QuantumTimeEffectKind.AccelerateClockReset
            },
            new SkillDefinition
            {
                Id = "ora_temporal_collapse",
                Name = "Colapso da Ampulheta",
                Description = "Ultimate Temporal em área: dano cósmico massivo, DOBRA o dano (2.0x) em inimigos sob Slow ou Stop e estende Stop por +2 turnos!",
                OwnerJob = JobType.VoidChronomancer,
                JpCost = 240,
                MpCost = 34,
                RangeMin = 1,
                RangeMax = 5,
                Shape = TargetShape.Diamond,
                AoeRadius = 2,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.65f,
                CooldownSeconds = 16f,
                QuantumTimeEffect = QuantumTimeEffectKind.TemporalCollapseUlt
            },

            // Habilidade de Reviver Unidades Caídas (3 Rounds antes de virar Bola Biológica / Baú)
            new SkillDefinition
            {
                Id = "skill_revive_spark",
                Name = "Pulso de Reanimação",
                Description = "Revive aliado ou criatura caída (dentro dos 3 rounds) com 50% de HP.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 10,
                RangeMin = 0,
                RangeMax = 3,
                IsHeal = true,
                IsMagical = true,
                PowerMultiplier = 1.2f
            },

            // 3 Tiers de Habilidades Especiais de Formatura (Estudo de 24h, 48h ou 78h ★)
            new SkillDefinition
            {
                Id = "skill_grad_tier1",
                Name = "[★ T1] Golpe Diplomado (24h)",
                Description = "Habilidade Especial Tier 1 (Estudo 24h): Ataque preciso com bônus de velocidade.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 8,
                RangeMin = 1,
                RangeMax = 3,
                PowerMultiplier = 1.55f,
                InflictsStatus = StatusEffectType.Haste,
                StatusDuration = 6f
            },
            new SkillDefinition
            {
                Id = "skill_grad_tier2",
                Name = "[★★ T2] Ruptura Tática (48h)",
                Description = "Habilidade Especial Tier 2 (Estudo 48h): Explosão em cruz com Queimadura e Escudo.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 14,
                RangeMin = 1,
                RangeMax = 4,
                Shape = TargetShape.Cross,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Fire,
                PowerMultiplier = 1.80f,
                InflictsStatus = StatusEffectType.Burn,
                StatusDuration = 6f
            },
            new SkillDefinition
            {
                Id = "skill_grad_tier3",
                Name = "[★★★ T3] Julgamento Estelar (78h)",
                Description = "Habilidade Especial Tier 3 (Estudo 78h): Devastação cósmica em diamante + Atordoamento.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 18,
                RangeMin = 1,
                RangeMax = 5,
                Shape = TargetShape.Diamond,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Cosmic,
                PowerMultiplier = 2.25f,
                InflictsStatus = StatusEffectType.Stun,
                StatusDuration = 5f
            },

            // Habilidades Únicas das Espécies de Monstros (drop raríssimo das ossadas!)
            new SkillDefinition
            {
                Id = "skill_species_acid_gel",
                Name = "[Espécie] Gel Ácido Simbiótico",
                Description = "Única de Slime Broto: Ataque orgânico que aplica Veneno contínuo.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 10,
                RangeMin = 1,
                RangeMax = 2,
                IsMagical = true,
                Element = ElementType.Water,
                PowerMultiplier = 1.45f,
                InflictsStatus = StatusEffectType.Poison,
                StatusDuration = 8f
            },
            new SkillDefinition
            {
                Id = "skill_species_prism_shard",
                Name = "[Espécie] Estilhaço Prismático",
                Description = "Única de Caranguejo-Cristal: Disparo cristalino perfurante em cruz.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 12,
                RangeMin = 1,
                RangeMax = 3,
                Shape = TargetShape.Cross,
                AoeRadius = 1,
                IsMagical = false,
                Element = ElementType.Cosmic,
                PowerMultiplier = 1.55f
            },
            new SkillDefinition
            {
                Id = "skill_species_magma_eruption",
                Name = "[Espécie] Erupção Magmática",
                Description = "Única de Predador Magma: Explosão vulcânica em diamante + Queimadura.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 16,
                RangeMin = 1,
                RangeMax = 4,
                Shape = TargetShape.Diamond,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Fire,
                PowerMultiplier = 1.75f,
                InflictsStatus = StatusEffectType.Burn,
                StatusDuration = 8f
            },
            new SkillDefinition
            {
                Id = "skill_species_tidal_surge",
                Name = "[Espécie] Maré Abissal",
                Description = "Única de Tecelão das Marés: Onda oceânica que causa dano e Lentidão.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 14,
                RangeMin = 1,
                RangeMax = 4,
                Shape = TargetShape.Cross,
                AoeRadius = 1,
                IsMagical = true,
                Element = ElementType.Water,
                PowerMultiplier = 1.50f,
                InflictsStatus = StatusEffectType.Slow,
                StatusDuration = 7f
            },
            new SkillDefinition
            {
                Id = "skill_species_void_rift",
                Name = "[Espécie] Fenda do Vazio",
                Description = "Única de Besouro do Vazio: Raio cósmico devastador com Atordoamento.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 18,
                RangeMin = 1,
                RangeMax = 4,
                IsMagical = true,
                Element = ElementType.Lightning,
                PowerMultiplier = 1.90f,
                InflictsStatus = StatusEffectType.Stun,
                StatusDuration = 4f
            },

            // ==================== PROTAGONISTA: HERDEIRO DE ANU (8 HABILIDADES OFICIAIS · CD ESCALONADO) ====================
            new SkillDefinition
            {
                Id = "anu_corte_soberano",
                Name = "Corte Soberano",
                Description = "Golpe básico da Esgrima Real de ANU (CD 1s, 5 MP). Gera bônus de TP e inicia combos.",
                OwnerJob = JobType.Colonist,
                JpCost = 0, MpCost = ClassSkillBarAndCooldownSystem.MinBasicMpCost, RangeMin = 1, RangeMax = 2,
                Element = ElementType.Physical, PowerMultiplier = 1.05f, CooldownSeconds = ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds
            },
            new SkillDefinition
            {
                Id = "anu_lamina_astral",
                Name = "Lâmina do Destino",
                Description = "Arco cortante ciano-dourado da Espada do Destino à média distância. (CD 5s)",
                OwnerJob = JobType.Colonist,
                JpCost = 0, MpCost = 8, RangeMin = 1, RangeMax = 4,
                IsMagical = false, Element = ElementType.Cosmic, PowerMultiplier = 1.32f, CooldownSeconds = 5f
            },
            new SkillDefinition
            {
                Id = "anu_passo_dimensional",
                Name = "Passo Dimensional",
                Description = "Avanço relâmpago com o Anel Dimensional causando dano rápido + Haste. (CD 10s)",
                OwnerJob = JobType.Colonist,
                JpCost = 60, MpCost = 10, RangeMin = 1, RangeMax = 3,
                Element = ElementType.Cosmic, PowerMultiplier = 1.28f,
                InflictsStatus = StatusEffectType.Haste, StatusDuration = 6f, CooldownSeconds = 10f
            },
            new SkillDefinition
            {
                Id = "anu_terceiro_olho",
                Name = "Despertar do 3º Olho",
                Description = "Ativa visão cristalina de ANU: Campo Físico (Protect) e foco crítico elevado. (CD 16s)",
                OwnerJob = JobType.Colonist,
                JpCost = 90, MpCost = 12, RangeMin = 0, RangeMax = 1,
                IsHeal = true, IsMagical = true, Element = ElementType.Light, PowerMultiplier = 0.75f,
                InflictsStatus = StatusEffectType.Protect, StatusDuration = 12f, CooldownSeconds = 16f
            },
            new SkillDefinition
            {
                Id = "anu_quebra_casulo",
                Name = "Quebra do Casulo",
                Description = "Corte ascendente em cruz que empurra inimigos e aplica Slow. (CD 20s)",
                OwnerJob = JobType.Colonist,
                JpCost = 120, MpCost = 16, RangeMin = 1, RangeMax = 3, Shape = TargetShape.Cross, AoeRadius = 1,
                Element = ElementType.Light, PowerMultiplier = 1.55f,
                InflictsStatus = StatusEffectType.Slow, StatusDuration = 8f, CooldownSeconds = 20f
            },
            new SkillDefinition
            {
                Id = "anu_ressonancia_cristal",
                Name = "Ressonância do Gene Divino",
                Description = "Pulso curativo em cruz que restaura HP da equipe e aplica Regen. (CD 25s)",
                OwnerJob = JobType.Colonist,
                JpCost = 150, MpCost = 18, RangeMin = 0, RangeMax = 4, Shape = TargetShape.Cross, AoeRadius = 1,
                IsHeal = true, IsMagical = true, Element = ElementType.Light, PowerMultiplier = 1.45f,
                InflictsStatus = StatusEffectType.Regen, StatusDuration = 10f, CooldownSeconds = 25f
            },
            new SkillDefinition
            {
                Id = "anu_julgamento_anu",
                Name = "Julgamento de ANU",
                Description = "Weapon Skill assinatura: 3 cortes estelares velozes com Stun. (CD 40s)",
                OwnerJob = JobType.Colonist,
                JpCost = 200, MpCost = 26, RangeMin = 1, RangeMax = 3,
                Element = ElementType.Cosmic, PowerMultiplier = 2.05f,
                InflictsStatus = StatusEffectType.Stun, StatusDuration = 4f, CooldownSeconds = 40f
            },
            new SkillDefinition
            {
                Id = "anu_espiral_borboleta",
                Name = "Espiral da Borboleta Cósmica",
                Description = "Ultimate de ANU: asas prismáticas em diamante causando dano cósmico massivo + Haste. (CD 75s)",
                OwnerJob = JobType.Colonist,
                JpCost = 280, MpCost = 38, RangeMin = 1, RangeMax = 5, Shape = TargetShape.Diamond, AoeRadius = 2,
                IsMagical = true, Element = ElementType.Cosmic, PowerMultiplier = 2.55f,
                InflictsStatus = StatusEffectType.Haste, StatusDuration = 12f, CooldownSeconds = 75f
            }
        };

        static JobCatalog()
        {
            // Registra as habilidades da Classe Especial Secreta (Arconte do Éter) no JobCatalog oficial
            var specialSkills = SpecialCosmicMageClassSystem.BuildJobCatalogSkills();
            for (int s = 0; s < specialSkills.Count; s++)
            {
                var sp = specialSkills[s];
                if (sp != null && !Skills.Exists(x => string.Equals(x.Id, sp.Id, StringComparison.OrdinalIgnoreCase)))
                    Skills.Add(sp);
            }

            // Registra as 21 habilidades dos 3 Caminhos da Raiz do Personagem Principal (Clone: Sol, Vazio e Eterno)
            var clonePathSkills = ClonePathCatalog.BuildJobCatalogSkills();
            for (int c = 0; c < clonePathSkills.Count; c++)
            {
                var cp = clonePathSkills[c];
                if (cp != null && !Skills.Exists(x => string.Equals(x.Id, cp.Id, StringComparison.OrdinalIgnoreCase)))
                    Skills.Add(cp);
            }

            // Regra universal: TODA habilidade ativa (inclusive básicas iniciais!) possui no mínimo 5 MP e 1s de recarga;
            // habilidades especiais escalam cooldown pela força (>= 5s).
            for (int i = 0; i < Skills.Count; i++)
            {
                var sk = Skills[i];
                if (sk == null || sk.Kind != SkillKind.Active) continue;
                if (sk.MpCost < ClassSkillBarAndCooldownSystem.MinBasicMpCost)
                    sk.MpCost = ClassSkillBarAndCooldownSystem.MinBasicMpCost;
                if (ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(sk.Id, -1, sk.MpCost))
                {
                    sk.CooldownSeconds = ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds;
                    continue;
                }
                if (sk.CooldownSeconds < ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds)
                {
                    bool isAoe = sk.Shape != TargetShape.Single || sk.AoeRadius > 0;
                    int approxLv = sk.JpCost >= 220 ? 75 : (sk.JpCost >= 150 ? 45 : (sk.JpCost >= 100 ? 20 : (sk.MpCost >= 10 ? 8 : 2)));
                    sk.CooldownSeconds = ClassSkillBarAndCooldownSystem.ComputeScaledCooldownSeconds(
                        sk.Id, approxLv, sk.MpCost, sk.PowerMultiplier, isAoe);
                }
            }
        }

        public static JobDefinition Get(JobType type) => Jobs[type];
        public static SkillDefinition GetSkill(string skillId) => Skills.Find(s => s.Id == skillId);

        public static List<SkillDefinition> GetSkillsForJob(JobType job)
        {
            return Skills.FindAll(s => s.OwnerJob == job);
        }
    }

    public enum AutoLevelUpDestinyMode
    {
        Aggressive = 0, // 1º Agressivo: foco em ataque/crítico/velocidade + skills ofensivas
        Balanced = 1,   // 2º Equilibrado: evolução balanceada entre ataque, defesa, vitalidade e skills
        Defensive = 2   // 3º Defensivo: foco em vitalidade, resistência elemental, MP/suporte + skills defensivas
    }

    public static class ExperienceSystem
    {
        public const int AttributePointsPerLevel = 3;
        public static readonly int[] JobLevelThresholds = { 0, 80, 200, 360, 560, 800, 1100, 1450 };

        public static event Action<CombatUnitState, int> OnUnitLeveledUp;
        /// <summary>Disparado quando XP positivo é concedido via AwardExperience (unit, xpAwarded, jpAwarded, levelsGained).</summary>
        public static event Action<CombatUnitState, int, int, int> OnExperienceAwarded;

        public static int XpForNextLevel(int currentLevel)
        {
            // Curva oficial unificada Lv. 1 → 100 em 4 faixas de dificuldade justa:
            // - Lv.1 -> Lv.2: 90 XP (1ª batalha com 3 inimigos Lv.1 = 96 XP -> sobe direto pro Lv.2!)
            // - Lv.2 -> Lv.3: 310 XP (~3–4 batalhas)
            // - Lv.3 -> Lv.4: 680 XP
            // - Lv.1–15 (Fácil) → Lv.16–35 (Difícil) → Lv.36–75 (Bem Difícil) → Lv.76–100 (Extremamente Difícil, cap <= 45 lutas!)
            return ProgressionBalanceCurve.XpRequiredForLevel(currentLevel);
        }

        public static int CalculateJobLevel(int totalJpEarned)
        {
            int lv = 1;
            for (int i = 1; i < JobLevelThresholds.Length; i++)
            {
                if (totalJpEarned >= JobLevelThresholds[i]) lv = i + 1;
            }
            return lv;
        }

        public static bool IsJobUnlocked(CombatUnitState unit, JobType job, out string missingRequirements)
        {
            var def = JobCatalog.Get(job);
            if (def.Prerequisites == null || def.Prerequisites.Count == 0)
            {
                missingRequirements = null;
                return true;
            }

            var missing = new List<string>();
            foreach (var req in def.Prerequisites)
            {
                var reqProg = unit.JobProgress?.Find(j => j.Job == req.RequiredJob);
                int currentLv = reqProg != null ? reqProg.JobLevel : 1;
                if (currentLv < req.RequiredJobLevel)
                {
                    missing.Add($"{JobCatalog.Get(req.RequiredJob).Name} Nv.{req.RequiredJobLevel} (atual {currentLv})");
                }
            }

            if (missing.Count == 0)
            {
                missingRequirements = null;
                return true;
            }

            missingRequirements = "Requer: " + string.Join(" + ", missing);
            return false;
        }

        public static (int levelsGained, int xpAwarded, int jpAwarded) AwardExperience(
            CombatUnitState unit,
            int xpAmount,
            int jpAmount,
            IList<CombatUnitState> squadForSpillover = null)
        {
            if (unit == null || !unit.IsAlive) return (0, 0, 0);

            // Garante a linha de base de XP consolidado ANTES de somar o novo XP para que todo ganho da sessão fique marcado como pendente até retornar à Nave-Mãe/Checkpoint.
            SessionUnconsolidatedXpRules.EnsureBaselineInitialized(unit);

            int adjustedJp = unit.EquippedPassiveId == "passive_jp_boost"
                ? (int)Math.Round(jpAmount * 1.40f)
                : jpAmount;
            // Speed · Sintonia Arcana: aprende magias/habilidades mais rápido (+1,5% JP por ponto, teto em SpeedStatRules)
            adjustedJp = SpeedStatRules.ApplyArcaneStudyToJp(adjustedJp, unit.SpeedArcaneStudyMultiplier);

            unit.Experience += Math.Max(0, xpAmount);
            GrantJobPoints(unit, unit.ActiveJob, adjustedJp);

            // Spillover JP estilo Final Fantasy Tactics: aliados recebem 25% do JP naquela classe
            if (squadForSpillover != null && adjustedJp > 0)
            {
                int spillover = Math.Max(1, adjustedJp / 4);
                foreach (var ally in squadForSpillover)
                {
                    if (ally != null && ally.IsAlive && ally.IsPlayerTeam && ally.UnitId != unit.UnitId)
                    {
                        GrantJobPoints(ally, unit.ActiveJob, spillover);
                    }
                }
            }

            int levelsGained = 0;
            while (unit.Level < ProgressionBalanceCurve.MaxHeroLevel && unit.Experience >= XpForNextLevel(unit.Level))
            {
                unit.Experience -= XpForNextLevel(unit.Level);
                unit.Level++;
                levelsGained++;

                var job = JobCatalog.Get(unit.ActiveJob);
                unit.BaseMaxHp += job.HpGrowth;
                unit.BaseMaxMp += job.MpGrowth;
                unit.BaseAtk += job.AtkGrowth;
                unit.BaseMag += job.MagGrowth;
                unit.BaseDef += job.DefGrowth;
                unit.BaseSpeed += job.SpeedGrowth;
                unit.UnspentAttributePoints += AttributePointsPerLevel;
            }

            if (levelsGained > 0)
            {
                if (unit.AutoLevelUpEnabled && unit.IsPlayerTeam)
                    ApplyAutoLevelUp(unit, LocalizationCatalog.ActiveLanguage, out _, out _, out _);
                RestoreFullVitalsAndNeedsOnLevelUp(unit);
                OnUnitLeveledUp?.Invoke(unit, levelsGained);
            }

            if (xpAmount > 0)
                OnExperienceAwarded?.Invoke(unit, xpAmount, adjustedJp, levelsGained);

            return (levelsGained, xpAmount, adjustedJp);
        }

        /// <summary>
        /// Restaura HP, MP, Fome e Sede para 100% exclusivamente na unidade viva que acabou de subir de nível.
        /// </summary>
        public static void RestoreFullVitalsAndNeedsOnLevelUp(CombatUnitState unit)
        {
            if (unit == null || !unit.IsAlive) return;
            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            unit.Hunger = SurvivalNeedsSystem.MaxNeed;
            unit.Thirst = SurvivalNeedsSystem.MaxNeed;
            unit.DiedFromStarvationOrDehydration = false;
            unit.SurvivalNeedsInitialized = true;
        }

        public static string GetAutoLevelUpDestinyTitle(AutoLevelUpDestinyMode mode, GameLanguage language = GameLanguage.BR)
        {
            switch (mode)
            {
                case AutoLevelUpDestinyMode.Aggressive:
                    return LocalizationCatalog.T("1º AGRESSIVO", "1st AGGRESSIVE", language);
                case AutoLevelUpDestinyMode.Defensive:
                    return LocalizationCatalog.T("3º DEFENSIVO", "3rd DEFENSIVE", language);
                default:
                    return LocalizationCatalog.T("2º EQUILIBRADO", "2nd BALANCED", language);
            }
        }

        public static string GetAutoLevelUpDestinyDescription(AutoLevelUpDestinyMode mode, GameLanguage language = GameLanguage.BR)
        {
            switch (mode)
            {
                case AutoLevelUpDestinyMode.Aggressive:
                    return LocalizationCatalog.T(
                        "Prioriza Força/Inteligência, Destreza e Darma (crítico) e evolui habilidades ofensivas de alto dano.",
                        "Prioritizes Strength/Intelligence, Dexterity & Dharma (crit) and upgrades high-damage offensive skills.",
                        language);
                case AutoLevelUpDestinyMode.Defensive:
                    return LocalizationCatalog.T(
                        "Prioriza Vitalidade (HP/DEF), Resistência Elemental e Sabedoria (MP/cura) e evolui passivas/suporte.",
                        "Prioritizes Stamina (HP/DEF), Elemental Resistance & Wisdom (MP/heal) and upgrades defensive/support skills.",
                        language);
                default:
                    return LocalizationCatalog.T(
                        "Distribui pontos de forma versátil entre ataque, vida, velocidade, resistência e árvore completa de skills.",
                        "Distributes points evenly across offense, vitality, speed, resistance, and the full skill constellation.",
                        language);
            }
        }

        /// <summary>
        /// Executa a evolução automática do personagem segundo o destino escolhido (1º Agressivo, 2º Equilibrado ou 3º Defensivo):
        /// aloca e confirma os pontos de atributo pendentes e evolui nós elegíveis da árvore de habilidades com o JP disponível.
        /// </summary>
        public static bool ApplyAutoLevelUp(
            CombatUnitState unit,
            GameLanguage language,
            out int attributesApplied,
            out int skillsUpgraded,
            out string summary,
            Random rng = null)
        {
            attributesApplied = 0;
            skillsUpgraded = 0;
            if (unit == null)
            {
                summary = LocalizationCatalog.T("Unidade inválida.", "Invalid unit.", language);
                return false;
            }

            unit.EnsureCommittedAttributesBaseline();
            bool prefersMagic = unit.BaseMag > unit.BaseAtk;
            CoreAttributeType primaryOffense = prefersMagic ? CoreAttributeType.Intelligence : CoreAttributeType.Strength;

            CoreAttributeType[] cycle;
            switch (unit.AutoLevelUpDestiny)
            {
                case AutoLevelUpDestinyMode.Aggressive:
                    cycle = new[]
                    {
                        primaryOffense,
                        primaryOffense,
                        CoreAttributeType.Dexterity,
                        CoreAttributeType.Dharma,
                        primaryOffense,
                        CoreAttributeType.Stamina,
                        CoreAttributeType.Dharma,
                        CoreAttributeType.Dexterity
                    };
                    break;
                case AutoLevelUpDestinyMode.Defensive:
                    cycle = new[]
                    {
                        CoreAttributeType.Stamina,
                        CoreAttributeType.Resistance,
                        CoreAttributeType.Stamina,
                        CoreAttributeType.Wisdom,
                        CoreAttributeType.Resistance,
                        primaryOffense,
                        CoreAttributeType.Stamina,
                        CoreAttributeType.Dexterity
                    };
                    break;
                default:
                    cycle = new[]
                    {
                        primaryOffense,
                        CoreAttributeType.Stamina,
                        CoreAttributeType.Dexterity,
                        CoreAttributeType.Wisdom,
                        CoreAttributeType.Resistance,
                        primaryOffense,
                        CoreAttributeType.Dharma,
                        CoreAttributeType.Stamina
                    };
                    break;
            }

            int startStep = Math.Max(0, unit.TotalCommittedInvestedPoints);
            int guard = 0;
            while (unit.UnspentAttributePoints > 0 && guard < 500)
            {
                CoreAttributeType attr = cycle[(startStep + attributesApplied) % cycle.Length];
                if (!SpendAttributePoint(unit, attr, language, out _, rng))
                    break;
                attributesApplied++;
                guard++;
            }

            if (unit.HasPendingAttributeDraft)
                CommitAllocatedAttributes(unit, language, out _, out _);

            // Evolução automática de habilidades na Árvore (respeitando pré-requisitos e JP disponível)
            for (int step = 0; step < 24 && unit.JobPoints > 0; step++)
            {
                var branches = SkillTreeSystem.BuildDualTreeForUnit(unit);
                SkillTreeNodeDefinition best = null;
                float bestScore = float.NegativeInfinity;

                for (int b = 0; b < branches.Count; b++)
                {
                    var nodes = branches[b].Nodes;
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        var node = nodes[i];
                        if (node == null || !SkillTreeSystem.CanUnlockOrUpgrade(unit, node.SkillId, language, out _))
                            continue;
                        float score = ScoreSkillNodeForDestiny(unit, node, b, unit.AutoLevelUpDestiny);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = node;
                        }
                    }
                }

                if (best == null) break;
                if (!SkillTreeSystem.TryUnlockOrUpgrade(unit, best.SkillId, language, out _))
                    break;
                skillsUpgraded++;
            }

            string modeLabel = GetAutoLevelUpDestinyTitle(unit.AutoLevelUpDestiny, language);
            if (attributesApplied == 0 && skillsUpgraded == 0)
            {
                summary = LocalizationCatalog.T(
                    $"Auto Lvl Up ({modeLabel}) ativo em {unit.DisplayNameWithStars} — pronto para o próximo nível!",
                    $"Auto Level Up ({modeLabel}) active on {unit.DisplayNameWithStars} — ready for next level!",
                    language);
                return true;
            }

            summary = LocalizationCatalog.T(
                $"✦ Auto Lvl Up ({modeLabel}) em {unit.DisplayNameWithStars}: +{attributesApplied} atributo(s) e +{skillsUpgraded} skill(s) evoluída(s)!",
                $"✦ Auto Level Up ({modeLabel}) on {unit.DisplayNameWithStars}: +{attributesApplied} attribute(s) and +{skillsUpgraded} skill(s) upgraded!",
                language);
            return true;
        }

        private static float ScoreSkillNodeForDestiny(
            CombatUnitState unit,
            SkillTreeNodeDefinition node,
            int branchIndex,
            AutoLevelUpDestinyMode destiny)
        {
            int curRank = unit.GetSkillRank(node.SkillId);
            bool isPassive = node.Kind == SkillKind.Passive;
            string text = ((node.TitlePt ?? "") + " " + (node.DescriptionPt ?? "")).ToLowerInvariant();
            bool isDefensiveHint = isPassive
                || text.Contains("cura") || text.Contains("escudo") || text.Contains("def")
                || text.Contains("hp") || text.Contains("regen") || text.Contains("protect")
                || text.Contains("resist") || text.Contains("suporte") || text.Contains("bio");
            bool isOffensiveHint = !isPassive
                || text.Contains("dano") || text.Contains("crít") || text.Contains("corte")
                || text.Contains("lâmina") || text.Contains("julgamento") || text.Contains("espiral")
                || text.Contains("atq") || text.Contains("mag") || node.BasePowerMultiplier >= 1.25f;

            float score = 10f;
            // Prefere desbloquear novas skills antes de empilhar níveis altos, mantendo progressão natural
            score += curRank == 0 ? 18f : (6f - curRank * 1.5f);
            if (branchIndex == 0) score += 6f; // prioriza levemente a árvore principal da classe

            switch (destiny)
            {
                case AutoLevelUpDestinyMode.Aggressive:
                    if (!isPassive) score += 16f;
                    if (isOffensiveHint) score += 12f;
                    if (node.IsCapstone) score += 22f;
                    score += node.BasePowerMultiplier * 8f;
                    break;
                case AutoLevelUpDestinyMode.Defensive:
                    if (isPassive) score += 15f;
                    if (isDefensiveHint) score += 18f;
                    if (node.InflictsStatus == StatusEffectType.Protect
                        || node.InflictsStatus == StatusEffectType.Shell
                        || node.InflictsStatus == StatusEffectType.Regen
                        || node.InflictsStatus == StatusEffectType.Reraise)
                        score += 14f;
                    break;
                default:
                    score += (curRank == 0 ? 10f : 4f);
                    if (node.IsCapstone) score += 14f;
                    if (isOffensiveHint) score += 6f;
                    if (isDefensiveHint) score += 6f;
                    break;
            }

            // Desempate estável por linha da árvore e custo JP
            score += node.TreeRow * 1.2f - node.JpCostPerRank * 0.01f;
            return score;
        }

        private static readonly Random _attrRollRng = new Random();

        public static string ResistanceSlotDisplayName(ElementalResistanceSlot slot, GameLanguage language)
        {
            switch (slot)
            {
                case ElementalResistanceSlot.Fire: return LocalizationCatalog.Get("resist.fire", language);
                case ElementalResistanceSlot.Ice: return LocalizationCatalog.Get("resist.ice", language);
                case ElementalResistanceSlot.Poison: return LocalizationCatalog.Get("resist.poison", language);
                case ElementalResistanceSlot.Lightning: return LocalizationCatalog.Get("resist.lightning", language);
                case ElementalResistanceSlot.Cosmic: return LocalizationCatalog.Get("resist.cosmic", language);
                default: return slot.ToString();
            }
        }

        public static bool SpendAttributePoint(CombatUnitState unit, CoreAttributeType attr, out string reason)
        {
            return SpendAttributePoint(unit, attr, GameLanguage.BR, out reason, null);
        }

        public static bool SpendAttributePoint(CombatUnitState unit, CoreAttributeType attr, GameLanguage language, out string reason)
        {
            return SpendAttributePoint(unit, attr, language, out reason, null);
        }

        public static bool SpendAttributePoint(CombatUnitState unit, CoreAttributeType attr, GameLanguage language, out string reason, Random rng)
        {
            if (unit == null)
            {
                reason = LocalizationCatalog.Get("attr.insufficient_points", language);
                return false;
            }
            if (unit.UnspentAttributePoints <= 0)
            {
                reason = LocalizationCatalog.Get("attr.insufficient_points", language);
                return false;
            }

            unit.EnsureCommittedAttributesBaseline();
            unit.UnspentAttributePoints--;
            string attrKey;
            string extraSuffix = "";
            switch (attr)
            {
                case CoreAttributeType.Strength:
                    unit.Strength++;
                    attrKey = "attr.strength";
                    break;
                case CoreAttributeType.Intelligence:
                    unit.Intelligence++;
                    unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);
                    attrKey = "attr.intelligence";
                    break;
                case CoreAttributeType.Dexterity:
                    unit.Dexterity++;
                    attrKey = "attr.dexterity";
                    break;
                case CoreAttributeType.Stamina:
                    unit.Stamina++;
                    unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
                    attrKey = "attr.stamina";
                    break;
                case CoreAttributeType.Dharma:
                    unit.Dharma++;
                    attrKey = "attr.dharma";
                    break;
                case CoreAttributeType.Resistance:
                {
                    unit.Resistance++;
                    var rollRng = rng ?? _attrRollRng;
                    var rolledSlot = (ElementalResistanceSlot)rollRng.Next(0, 5);
                    unit.AddResistanceHalfStep(rolledSlot, 1);
                    unit.PendingResistanceDraftElements.Add(rolledSlot);
                    unit.LastRolledResistanceSlot = rolledSlot;
                    unit.HasLastRolledResistanceSlot = true;
                    string elemName = ResistanceSlotDisplayName(rolledSlot, language);
                    extraSuffix = LocalizationCatalog.T($" (+0,5% Res. {elemName})", $" (+0.5% {elemName} Res.)", language);
                    attrKey = "attr.resistance";
                    break;
                }
                case CoreAttributeType.Wisdom:
                    unit.Wisdom++;
                    attrKey = "attr.wisdom";
                    break;
                case CoreAttributeType.Speed:
                    unit.SpeedStat++;
                    attrKey = "attr.speed";
                    break;
                default:
                    unit.UnspentAttributePoints++;
                    reason = "Atributo inválido.";
                    return false;
            }

            string attrName = LocalizationCatalog.Get(attrKey, language);
            reason = $"{unit.DisplayNameWithStars}: {attrName} +1 ({unit.GetAttribute(attr)}){extraSuffix}.";
            return true;
        }

        /// <summary>
        /// Reduz 1 ponto AINDA EM RASCUNHO (antes de clicar em Salvar) e devolve para UnspentAttributePoints.
        /// Pontos já salvos são permanentes e NÃO podem ser reduzidos aqui (exigem Poção do Esquecimento).
        /// </summary>
        public static bool RefundPendingAttributePoint(CombatUnitState unit, CoreAttributeType attr, GameLanguage language, out string reason)
        {
            if (unit == null)
            {
                reason = LocalizationCatalog.T("Unidade inválida.", "Invalid unit.", language);
                return false;
            }

            int pending = unit.GetPendingDraftPoints(attr);
            if (pending <= 0)
            {
                reason = LocalizationCatalog.T(
                    "Pontos já salvos são permanentes! Use uma Poção do Esquecimento para redistribuir.",
                    "Saved attribute points are permanent! Use a Potion of Oblivion to respec.",
                    language);
                return false;
            }

            string attrKey;
            switch (attr)
            {
                case CoreAttributeType.Strength:
                    unit.Strength--;
                    attrKey = "attr.strength";
                    break;
                case CoreAttributeType.Intelligence:
                    unit.Intelligence--;
                    unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);
                    attrKey = "attr.intelligence";
                    break;
                case CoreAttributeType.Dexterity:
                    unit.Dexterity--;
                    attrKey = "attr.dexterity";
                    break;
                case CoreAttributeType.Stamina:
                    unit.Stamina--;
                    unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
                    attrKey = "attr.stamina";
                    break;
                case CoreAttributeType.Dharma:
                    unit.Dharma--;
                    attrKey = "attr.dharma";
                    break;
                case CoreAttributeType.Resistance:
                    unit.Resistance--;
                    if (unit.PendingResistanceDraftElements != null && unit.PendingResistanceDraftElements.Count > 0)
                    {
                        int lastIdx = unit.PendingResistanceDraftElements.Count - 1;
                        var popped = unit.PendingResistanceDraftElements[lastIdx];
                        unit.PendingResistanceDraftElements.RemoveAt(lastIdx);
                        unit.AddResistanceHalfStep(popped, -1);
                    }
                    attrKey = "attr.resistance";
                    break;
                case CoreAttributeType.Wisdom:
                    unit.Wisdom--;
                    attrKey = "attr.wisdom";
                    break;
                case CoreAttributeType.Speed:
                    unit.SpeedStat--;
                    attrKey = "attr.speed";
                    break;
                default:
                    reason = LocalizationCatalog.T("Atributo inválido.", "Invalid attribute.", language);
                    return false;
            }

            unit.UnspentAttributePoints++;
            string attrName = LocalizationCatalog.Get(attrKey, language);
            reason = $"{unit.DisplayNameWithStars}: {attrName} -1 ({unit.GetAttribute(attr)}).";
            return true;
        }

        /// <summary>Descarta todo o rascunho não salvo de atributos e devolve os pontos para redistribuição.</summary>
        public static bool RevertPendingAttributeDraft(CombatUnitState unit, GameLanguage language, out int revertedCount, out string reason)
        {
            revertedCount = 0;
            if (unit == null)
            {
                reason = LocalizationCatalog.T("Unidade inválida.", "Invalid unit.", language);
                return false;
            }

            unit.EnsureCommittedAttributesBaseline();
            revertedCount = unit.TotalPendingAttributeDraftPoints;
            if (revertedCount <= 0)
            {
                reason = LocalizationCatalog.T("Não há pontos pendentes para desfazer.", "No pending draft points to revert.", language);
                return false;
            }

            unit.Strength = unit.CommittedStrength;
            unit.Intelligence = unit.CommittedIntelligence;
            unit.Dexterity = unit.CommittedDexterity;
            unit.Stamina = unit.CommittedStamina;
            unit.Dharma = unit.CommittedDharma;
            unit.Resistance = unit.CommittedResistance;
            unit.Wisdom = unit.CommittedWisdom;
            unit.SpeedStat = unit.CommittedSpeedStat;
            unit.ResistanceFireHalfSteps = unit.CommittedResistanceFireHalfSteps;
            unit.ResistanceIceHalfSteps = unit.CommittedResistanceIceHalfSteps;
            unit.ResistancePoisonHalfSteps = unit.CommittedResistancePoisonHalfSteps;
            unit.ResistanceLightningHalfSteps = unit.CommittedResistanceLightningHalfSteps;
            unit.ResistanceCosmicHalfSteps = unit.CommittedResistanceCosmicHalfSteps;
            unit.PendingResistanceDraftElements?.Clear();
            unit.HasLastRolledResistanceSlot = false;
            unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
            unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);
            unit.UnspentAttributePoints += revertedCount;

            reason = LocalizationCatalog.T(
                $"{revertedCount} ponto(s) em rascunho devolvidos para redistribuição.",
                $"{revertedCount} draft point(s) refunded for redistribution.",
                language);
            return true;
        }

        /// <summary>Salva e confirma permanentemente os pontos colocados. Depois de salvo, apenas Poção do Esquecimento reseta.</summary>
        public static bool CommitAllocatedAttributes(CombatUnitState unit, GameLanguage language, out int committedCount, out string reason)
        {
            committedCount = 0;
            if (unit == null)
            {
                reason = LocalizationCatalog.T("Unidade inválida.", "Invalid unit.", language);
                return false;
            }

            unit.EnsureCommittedAttributesBaseline();
            committedCount = unit.TotalPendingAttributeDraftPoints;
            if (committedCount <= 0)
            {
                reason = LocalizationCatalog.T("Nenhuma alteração nova para salvar.", "No new attribute changes to save.", language);
                return false;
            }

            unit.CommittedStrength = unit.Strength;
            unit.CommittedIntelligence = unit.Intelligence;
            unit.CommittedDexterity = unit.Dexterity;
            unit.CommittedStamina = unit.Stamina;
            unit.CommittedDharma = unit.Dharma;
            unit.CommittedResistance = unit.Resistance;
            unit.CommittedWisdom = unit.Wisdom;
            unit.CommittedSpeedStat = unit.SpeedStat;
            unit.CommittedResistanceFireHalfSteps = unit.ResistanceFireHalfSteps;
            unit.CommittedResistanceIceHalfSteps = unit.ResistanceIceHalfSteps;
            unit.CommittedResistancePoisonHalfSteps = unit.ResistancePoisonHalfSteps;
            unit.CommittedResistanceLightningHalfSteps = unit.ResistanceLightningHalfSteps;
            unit.CommittedResistanceCosmicHalfSteps = unit.ResistanceCosmicHalfSteps;
            unit.PendingResistanceDraftElements?.Clear();
            unit.HasAttributeCommitBaseline = true;

            reason = LocalizationCatalog.T(
                $"✦ {committedCount} ponto(s) salvos permanentemente! Só a Poção do Esquecimento pode resetá-los.",
                $"✦ {committedCount} point(s) permanently saved! Only a Potion of Oblivion can reset them.",
                language);
            return true;
        }

        /// <summary>
        /// Consome 1 Poção do Esquecimento (`pot_oblivion`), zera os atributos salvos de volta ao base (10)
        /// e devolve 100% dos pontos para o jogador redistribuir livremente.
        /// </summary>
        public static bool UsePotionOfOblivion(
            CombatUnitState unit,
            Items.MedicalBackpackState backpack,
            Items.InventorySystem fallbackInv,
            GameLanguage language,
            out int refundedPoints,
            out string reason)
        {
            refundedPoints = 0;
            if (unit == null)
            {
                reason = LocalizationCatalog.T("Nenhum herói selecionado.", "No hero selected.", language);
                return false;
            }

            unit.EnsureCommittedAttributesBaseline();
            refundedPoints = unit.TotalInvestedAttributePoints;
            if (refundedPoints <= 0)
            {
                reason = LocalizationCatalog.T(
                    "Todos os atributos já estão no valor base (10) — a Poção do Esquecimento não foi consumida.",
                    "All attributes are already at base value (10) — Potion of Oblivion was not consumed.",
                    language);
                return false;
            }

            bool consumed = (backpack != null && backpack.TryConsumeOne("pot_oblivion"))
                            || (fallbackInv != null && fallbackInv.RemoveItem("pot_oblivion", 1));
            if (!consumed)
            {
                refundedPoints = 0;
                reason = LocalizationCatalog.T(
                    "Você não possui uma Poção do Esquecimento (compre com O Anão na Nave-Mãe).",
                    "You don't have a Potion of Oblivion (buy one from The Dwarf on the Mothership).",
                    language);
                return false;
            }

            unit.Strength = CombatUnitState.BaseAttributeBaseline;
            unit.Intelligence = CombatUnitState.BaseAttributeBaseline;
            unit.Dexterity = CombatUnitState.BaseAttributeBaseline;
            unit.Stamina = CombatUnitState.BaseAttributeBaseline;
            unit.Dharma = CombatUnitState.BaseAttributeBaseline;
            unit.Resistance = CombatUnitState.BaseAttributeBaseline;
            unit.Wisdom = CombatUnitState.BaseAttributeBaseline;
            unit.SpeedStat = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedStrength = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedIntelligence = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedDexterity = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedStamina = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedDharma = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedResistance = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedWisdom = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedSpeedStat = CombatUnitState.BaseAttributeBaseline;
            unit.ResistanceFireHalfSteps = 0;
            unit.ResistanceIceHalfSteps = 0;
            unit.ResistancePoisonHalfSteps = 0;
            unit.ResistanceLightningHalfSteps = 0;
            unit.ResistanceCosmicHalfSteps = 0;
            unit.CommittedResistanceFireHalfSteps = 0;
            unit.CommittedResistanceIceHalfSteps = 0;
            unit.CommittedResistancePoisonHalfSteps = 0;
            unit.CommittedResistanceLightningHalfSteps = 0;
            unit.CommittedResistanceCosmicHalfSteps = 0;
            unit.PendingResistanceDraftElements?.Clear();
            unit.HasLastRolledResistanceSlot = false;
            unit.HasAttributeCommitBaseline = true;
            unit.UnspentAttributePoints += refundedPoints;
            unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
            unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);

            reason = LocalizationCatalog.T(
                $"✦ Poção do Esquecimento usada! {refundedPoints} ponto(s) devolvidos — redistribua e clique em SALVAR!",
                $"✦ Potion of Oblivion used! {refundedPoints} point(s) refunded — redistribute and click SAVE!",
                language);
            return true;
        }

        public static void GrantJobPoints(CombatUnitState unit, JobType job, int amount)
        {
            if (unit == null || amount <= 0) return;
            bool hadEntry = unit.JobProgress != null && unit.JobProgress.Exists(j => j.Job == job);
            var prog = unit.GetOrCreateJobProgress(job);
            if (!hadEntry && job == unit.ActiveJob && unit.JobPoints > 0 && prog.AvailableJp == 0)
            {
                prog.AvailableJp = unit.JobPoints;
            }
            prog.TotalJpEarned += amount;
            prog.AvailableJp += amount;
            prog.JobLevel = CalculateJobLevel(prog.TotalJpEarned);
            if (job == unit.ActiveJob)
            {
                unit.JobPoints = prog.AvailableJp;
                if (!string.IsNullOrWhiteSpace(unit.ArcanaClassId))
                {
                    var arcProg = unit.GetOrCreateArcanaClassProgress(unit.ArcanaClassId);
                    if (arcProg != null)
                    {
                        arcProg.TotalJpEarned += amount;
                        arcProg.MasteryLevel = CalculateJobLevel(arcProg.TotalJpEarned);
                    }
                }
            }
        }

        public static bool SwitchJob(CombatUnitState unit, JobType newJob, out string reason)
        {
            if (unit.ActiveJob == newJob)
            {
                reason = "Este já é o Job ativo.";
                return false;
            }
            if (!IsJobUnlocked(unit, newJob, out string missing))
            {
                reason = $"{JobCatalog.Get(newJob).Name} bloqueado. {missing}";
                return false;
            }

            if (unit.JobPoints > 0 && (unit.JobProgress == null || !unit.JobProgress.Exists(j => j.Job == unit.ActiveJob)))
            {
                unit.GetOrCreateJobProgress(unit.ActiveJob).AvailableJp = unit.JobPoints;
            }

            unit.SecondaryJob = unit.ActiveJob;
            unit.ActiveJob = newJob;
            var prog = unit.GetOrCreateJobProgress(newJob);
            unit.JobPoints = prog.AvailableJp;
            unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
            unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);
            reason = $"{unit.Name} mudou para {JobCatalog.Get(newJob).Name} (Job Nv.{prog.JobLevel})!";
            return true;
        }

        public static bool SetSecondaryJob(CombatUnitState unit, JobType secondaryJob, out string reason)
        {
            if (secondaryJob == unit.ActiveJob)
            {
                reason = "A classe secundária deve ser diferente da primária.";
                return false;
            }
            if (!IsJobUnlocked(unit, secondaryJob, out string missing))
            {
                reason = $"{JobCatalog.Get(secondaryJob).Name} bloqueado. {missing}";
                return false;
            }
            unit.SecondaryJob = secondaryJob;
            reason = $"Sub-classe de {unit.Name} definida para {JobCatalog.Get(secondaryJob).Name}.";
            return true;
        }

        public static bool UnlockSkill(CombatUnitState unit, string skillId, out string reason)
        {
            var skill = JobCatalog.GetSkill(skillId);
            if (skill == null)
            {
                reason = "Habilidade desconhecida.";
                return false;
            }
            if (!IsJobUnlocked(unit, skill.OwnerJob, out string missing))
            {
                reason = $"Classe bloqueada: {missing}";
                return false;
            }
            if (unit.UnlockedSkillIds.Contains(skillId))
            {
                reason = "Habilidade já desbloqueada.";
                return false;
            }

            var prog = unit.GetOrCreateJobProgress(skill.OwnerJob);
            // Compatibilidade com unidades inicializadas manualmente com JobPoints > AvailableJp
            int pool = Math.Max(prog.AvailableJp, skill.OwnerJob == unit.ActiveJob ? unit.JobPoints : 0);
            if (pool < skill.JpCost)
            {
                reason = $"JP insuficiente em {JobCatalog.Get(skill.OwnerJob).Name} ({skill.JpCost} JP necessários, atual {pool}).";
                return false;
            }

            prog.AvailableJp = pool - skill.JpCost;
            if (skill.OwnerJob == unit.ActiveJob)
                unit.JobPoints = prog.AvailableJp;

            unit.UnlockedSkillIds.Add(skillId);
            unit.SetSkillRank(skillId, Math.Max(1, unit.GetSkillRank(skillId)));
            CheckJobMastery(unit, skill.OwnerJob);

            if (skill.Kind == SkillKind.Passive && string.IsNullOrEmpty(unit.EquippedPassiveId))
            {
                unit.EquippedPassiveId = skill.Id;
            }

            reason = $"{unit.Name} aprendeu {skill.Name}!";
            return true;
        }

        public static bool EquipPassive(CombatUnitState unit, string passiveId, out string reason)
        {
            var skill = JobCatalog.GetSkill(passiveId);
            if (skill == null || skill.Kind != SkillKind.Passive)
            {
                reason = "Habilidade passiva inválida.";
                return false;
            }
            if (!unit.UnlockedSkillIds.Contains(passiveId))
            {
                reason = "Aprenda essa habilidade passiva com JP antes de equipar.";
                return false;
            }
            unit.EquippedPassiveId = passiveId;
            reason = $"{unit.Name} equipou passiva {skill.Name}.";
            return true;
        }

        public static List<SkillDefinition> GetUsableCombatSkills(CombatUnitState unit)
        {
            var list = new List<SkillDefinition>();
            if (unit == null) return list;

            // 1. Prioriza EXCLUSIVAMENTE as skills desbloqueadas da classe ativa do personagem (sem misturar outras classes!)
            // (todas as desbloqueadas da classe, estejam ou não na barra: a barra é só atalho)
            var classSlots = ClassSkillBarAndCooldownSystem.ResolveUnlockedSkills(unit);
            var addedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < classSlots.Count; i++)
            {
                var sl = classSlots[i];
                if (sl == null || !sl.HasSkill || !sl.IsUnlocked) continue;
                var sk = JobCatalog.GetSkill(sl.SkillId);
                if (sk != null && sk.Kind == SkillKind.Active && addedIds.Add(sk.Id))
                    list.Add(sk);
            }

            // 2. Fallback para skills desbloqueadas do ActiveJob/SecondaryJob (ex.: testes ou unidades sem ArcanaClassId)
            foreach (var sid in unit.UnlockedSkillIds)
            {
                var sk = JobCatalog.GetSkill(sid);
                if (sk == null || sk.Kind != SkillKind.Active || !addedIds.Add(sk.Id)) continue;
                bool isGradSpecial = unit.GraduatedSpecialSkillIds != null && unit.GraduatedSpecialSkillIds.Contains(sid);
                if (!unit.IsPlayerTeam ||
                    sk.Id == "skill_revive_spark" ||
                    isGradSpecial ||
                    ClonePathCatalog.IsClonePathSkill(sk.Id) ||
                    sk.OwnerJob == unit.ActiveJob ||
                    sk.OwnerJob == unit.SecondaryJob)
                {
                    list.Add(sk);
                }
            }
            return list;
        }

        /// <summary>
        /// Inicia o período de estudo/treinamento (24h, 48h ou 78h conforme o Tier 1..3 sorteado).
        /// A única forma de subir de nível continua sendo matando bichos em combate; o estudo libera
        /// especialidade/upgrade de classe, concede 1 habilidade especial do Tier sorteado e +1 ★ no nome.
        /// </summary>
        public static bool StartClassStudy(CombatUnitState unit, JobType targetJob, Random rng, out int rolledTier, out int hoursRequired, out string reason)
        {
            rolledTier = 1;
            hoursRequired = 24;
            if (unit == null || !unit.IsAlive)
            {
                reason = "Unidade indisponível para estudo.";
                return false;
            }
            if (unit.IsCurrentlyStudying)
            {
                reason = $"{unit.DisplayNameWithStars} já está estudando ({unit.StudyHoursRemaining:0}h restantes).";
                return false;
            }

            // Verifica se já tem o nível de classe base exigido matando bichos
            if (!IsJobUnlocked(unit, targetJob, out string missing))
            {
                reason = $"Suba de nível matando monstros primeiro! {missing}";
                return false;
            }

            // Sorteia o Tier do treinamento (1 -> 24h, 2 -> 48h, 3 -> 78h)
            int roll = rng != null ? rng.Next(1, 4) : 1;
            rolledTier = roll;
            hoursRequired = roll == 1 ? 24 : roll == 2 ? 48 : 78;

            unit.IsCurrentlyStudying = true;
            unit.StudyTierRolled = rolledTier;
            unit.StudyHoursRemaining = hoursRequired;
            unit.PendingStudyTargetJob = targetJob;

            reason = $"{unit.DisplayNameWithStars} iniciou estudo para {JobCatalog.Get(targetJob).Name}: Tier {rolledTier} sorteado ({hoursRequired}h de estudo)!";
            return true;
        }

        /// <summary>
        /// Avança as horas de estudo das unidades e forma aquelas que concluíram (24h / 48h / 78h).
        /// Ao formar: libera a especialidade/classe, ganha +1 ★ ao lado do nome e 1 habilidade especial Tier 1..3.
        /// </summary>
        public static List<string> AdvanceStudyHours(IList<CombatUnitState> squad, float hoursElapsed)
        {
            var notifications = new List<string>();
            if (squad == null || hoursElapsed <= 0f) return notifications;

            foreach (var unit in squad)
            {
                if (unit == null || !unit.IsCurrentlyStudying) continue;
                // Speed · Sintonia Arcana: o estudo avança mais rápido (+1,5% por ponto)
                unit.StudyHoursRemaining = Math.Max(0f, unit.StudyHoursRemaining - hoursElapsed * unit.SpeedArcaneStudyMultiplier);
                if (unit.StudyHoursRemaining <= 0f)
                {
                    unit.IsCurrentlyStudying = false;
                    unit.GraduationStars++;

                    if (!unit.StudiedUnlockedJobs.Contains(unit.PendingStudyTargetJob))
                        unit.StudiedUnlockedJobs.Add(unit.PendingStudyTargetJob);

                    unit.SecondaryJob = unit.ActiveJob;
                    unit.ActiveJob = unit.PendingStudyTargetJob;

                    string gradSkillId = unit.StudyTierRolled == 3 ? "skill_grad_tier3" :
                                         unit.StudyTierRolled == 2 ? "skill_grad_tier2" : "skill_grad_tier1";
                    if (!unit.UnlockedSkillIds.Contains(gradSkillId))
                        unit.UnlockedSkillIds.Add(gradSkillId);
                    if (!unit.GraduatedSpecialSkillIds.Contains(gradSkillId))
                        unit.GraduatedSpecialSkillIds.Add(gradSkillId);

                    var sk = JobCatalog.GetSkill(gradSkillId);
                    notifications.Add($"FORMATURA ★! {unit.DisplayNameWithStars} concluiu o estudo (Tier {unit.StudyTierRolled}), liberou {JobCatalog.Get(unit.ActiveJob).Name} e recebeu a habilidade especial {sk?.Name}!");
                }
            }
            return notifications;
        }

        internal static void CheckJobMastery(CombatUnitState unit, JobType job)
        {
            var jobSkills = JobCatalog.GetSkillsForJob(job);
            bool allLearned = true;
            foreach (var sk in jobSkills)
            {
                if (sk.JpCost <= 0) continue; // Habilidades gratuitas/formatura não bloqueiam Maestria
                // As 8 skills assinatura do Herdeiro de ANU (anu_*) e as 21 da Raiz do Clone (Sol/Vazio/Eterno) estão no Colonist só como "dono" técnico;
                // são exclusivas de linhagem e não podem travar a Maestria do Colonist das outras unidades.
                if (ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases.ContainsKey(sk.Id)) continue;
                if (ClonePathCatalog.IsClonePathSkill(sk.Id)) continue;
                if (!unit.UnlockedSkillIds.Contains(sk.Id))
                {
                    allLearned = false;
                    break;
                }
            }
            unit.GetOrCreateJobProgress(job).IsMastered = allLearned;
        }
    }
}
