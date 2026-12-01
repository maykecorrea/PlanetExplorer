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
        Atheist = 33     // Corte de Sinal (força Sintonia = 0)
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
        public int RemainingCombats;
        public int RemainingDays;
        public int BuffAtk;
        public int BuffMag;
        public int BuffDef;
        public int BuffSpeed;
        public int BuffMaxHp;
        public int BuffMaxMp;
        public float BuffCritChance;
        public float BuffHitChance;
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
        Stamina = 3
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
    }

    [Serializable]
    public class CombatUnitState
    {
        public string UnitId;
        public string Name;
        public bool IsPlayerTeam;
        public string MonsterSpeciesId;
        public TroopOriginKind OriginKind = TroopOriginKind.BiologicalClone;
        public JobType ActiveJob = JobType.Colonist;
        public JobType SecondaryJob = JobType.Colonist;
        public string EquippedPassiveId;

        public int Level = 1;
        public int Experience;
        public int JobPoints = 120; // espelho do AvailableJp do ActiveJob para compatibilidade

        // Sistema de Morte em 3 Rounds estilo FFT (caído no chão -> se não reviver em 3 rounds vira Bola Biológica ou Baú!)
        public bool IsDowned;
        public int DownedRoundsRemaining;
        public bool IsPermanentlyDead;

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

        // Árvore de Atributos RPG (R1: Level Up + Status + Peso Máximo + Resistências Elementais)
        public const int BaseAttributeBaseline = 10;
        public int Strength = BaseAttributeBaseline;
        public int Intelligence = BaseAttributeBaseline;
        public int Dexterity = BaseAttributeBaseline;
        public int Stamina = BaseAttributeBaseline;
        // Valores confirmados/salvos pelo jogador (depois de salvo, só Poção do Esquecimento reseta!)
        public int CommittedStrength = BaseAttributeBaseline;
        public int CommittedIntelligence = BaseAttributeBaseline;
        public int CommittedDexterity = BaseAttributeBaseline;
        public int CommittedStamina = BaseAttributeBaseline;
        public bool HasAttributeCommitBaseline;
        public int UnspentAttributePoints = 0;
        public ElementalResistanceProfile Resistances = new ElementalResistanceProfile();

        public int StrDelta => Math.Max(0, Strength - BaseAttributeBaseline);
        public int IntDelta => Math.Max(0, Intelligence - BaseAttributeBaseline);
        public int DexDelta => Math.Max(0, Dexterity - BaseAttributeBaseline);
        public int StaDelta => Math.Max(0, Stamina - BaseAttributeBaseline);

        public float MaxCarryWeightBonus => StrDelta * 2.5f + StaDelta * 1.5f;

        public void EnsureCommittedAttributesBaseline()
        {
            if (HasAttributeCommitBaseline) return;
            CommittedStrength = Math.Max(BaseAttributeBaseline, Strength);
            CommittedIntelligence = Math.Max(BaseAttributeBaseline, Intelligence);
            CommittedDexterity = Math.Max(BaseAttributeBaseline, Dexterity);
            CommittedStamina = Math.Max(BaseAttributeBaseline, Stamina);
            HasAttributeCommitBaseline = true;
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
                     + GetPendingDraftPoints(CoreAttributeType.Stamina);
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
                     + Math.Max(0, CommittedStamina - BaseAttributeBaseline);
            }
        }

        public int TotalInvestedAttributePoints => StrDelta + IntDelta + DexDelta + StaDelta;

        public int GetAttribute(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return Strength;
                case CoreAttributeType.Intelligence: return Intelligence;
                case CoreAttributeType.Dexterity: return Dexterity;
                case CoreAttributeType.Stamina: return Stamina;
                default: return BaseAttributeBaseline;
            }
        }

        // Atributos Cósmicos da Bíblia "Crônicas do Éter Partido"
        public int Bravery = 70; // Determinação (0..100)
        public int Faith = 70;   // Sintonia (0..100)
        public string ArcanaClassId = "sucateiro";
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

        // Equipamentos completos: Arma Principal + Armaduras (Corpo, Ombro, Antebraço, Braço, Perna/Caneleira/Joelho, Pés) + Acessórios (Cabeça, Colar, Anel, Arma Oculta)
        public string EquippedWeaponId;
        public string EquippedShieldOrOffhandId;
        public string EquippedArmorId;           // Corpo / Peitoral
        public string EquippedShoulderId;        // Ombro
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
        public List<EquippedGemSocketEntry> SocketedGems = new List<EquippedGemSocketEntry>(); // Gemas engastadas (0..5 por slot)

        public List<string> UnlockedSkillIds = new List<string>();
        public List<SkillRankEntry> SkillRanks = new List<SkillRankEntry>();
        public List<JobProgressEntry> JobProgress = new List<JobProgressEntry>();
        public List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
        public List<SkillCooldownEntry> SkillCooldowns = new List<SkillCooldownEntry>();
        public QuantumRollbackSnapshot QuantumRollback = new QuantumRollbackSnapshot();
        public List<ActiveFoodBuff> ActiveFoodBuffs = new List<ActiveFoodBuff>();
        public List<ActivePotionBuff> ActivePotionBuffs = new List<ActivePotionBuff>();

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

        public float GetSkillCooldown(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || SkillCooldowns == null) return 0f;
            var cd = SkillCooldowns.Find(c => string.Equals(c.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            return cd != null ? Math.Max(0f, cd.RemainingSeconds) : 0f;
        }

        public bool IsSkillOnCooldown(string skillId) => GetSkillCooldown(skillId) > 0.01f;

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
            if (!string.IsNullOrEmpty(EquippedShoulderId)) yield return EquippedShoulderId;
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
                    if (gemEntry == null || string.IsNullOrEmpty(gemEntry.GemItemId)) continue;
                    if (!GemSocketManager.IsGem(gemEntry.GemItemId)) continue;
                    int unlocked = GemSocketManager.GetUnlockedSlotCount(this, gemEntry.Slot);
                    if (gemEntry.SocketIndex >= 0 && gemEntry.SocketIndex < unlocked)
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
                    total += foodSelector(b);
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
                    total += foodSelector(b);
            }
            return total;
        }

        private int SumPotionInt(Func<ActivePotionBuff, int> selector)
        {
            int total = 0;
            if (ActivePotionBuffs != null)
            {
                foreach (var p in ActivePotionBuffs)
                    if (p.RemainingSeconds > 0f) total += selector(p);
            }
            return total;
        }

        private float SumPotionFloat(Func<ActivePotionBuff, float> selector)
        {
            float total = 0f;
            if (ActivePotionBuffs != null)
            {
                foreach (var p in ActivePotionBuffs)
                    if (p.RemainingSeconds > 0f) total += selector(p);
            }
            return total;
        }

        public int MaxHp => Math.Max(1, BaseMaxHp + (Level - 1) * JobCatalog.Get(ActiveJob).HpGrowth + MasteredJobCount * 10
                                        + StaDelta * 8
                                        + SumEquipAndFood(e => e.BonusMaxHp, b => b.BuffMaxHp)
                                        + SumPotionInt(p => p.BonusMaxHp));
        public int MaxMp => Math.Max(0, BaseMaxMp + (Level - 1) * JobCatalog.Get(ActiveJob).MpGrowth + MasteredJobCount * 4
                                        + IntDelta * 4
                                        + SumEquipAndFood(e => e.BonusMaxMp, b => b.BuffMaxMp)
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

        public int EffectiveAtk
        {
            get
            {
                int eqFood = SumEquipAndFood(e => e.BonusAtk, b => b.BuffAtk) + SumPotionInt(p => p.BonusAtkFlat);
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
                int eqFood = SumEquipAndFood(e => e.BonusMag, b => b.BuffMag) + SumPotionInt(p => p.BonusMagFlat);
                int raw = BaseMag + BonusFlatMag + MasteredJobCount * 2 + IntDelta * 2 + eqFood;
                float jobMult = JobCatalog.Get(ActiveJob).MagMultiplier;
                float passiveMult = EquippedPassiveId == "passive_mag_up"
                    ? 1.20f + Math.Max(0, GetSkillRank("passive_mag_up") - 1) * 0.05f
                    : 1.0f;
                float potionPctMult = 1.0f + SumPotionFloat(p => p.BonusMagPercent);
                return Math.Max(1, (int)Math.Round(raw * jobMult * passiveMult * potionPctMult));
            }
        }

        public int EffectiveDef => Math.Max(0, BaseDef + BonusFlatDef + StaDelta + SumEquipAndFood(e => e.BonusDef, b => b.BuffDef) + SumPotionInt(p => p.BonusDefFlat));
        public int EffectiveSpeed => Math.Max(1, BaseSpeed + (DexDelta / 2) + SumEquipAndFood(e => e.BonusSpeed, b => b.BuffSpeed) + SumPotionInt(p => p.BonusSpeedFlat));
        public float BonusCritChance => (DexDelta / 2) * 0.01f + SumEquipAndFoodFloat(e => e.BonusCritChance, b => b.BuffCritChance) + SumPotionFloat(p => p.BonusCritChance);
        public float BonusHitChance => (DexDelta / 2) * 0.01f + SumEquipAndFoodFloat(e => e.BonusHitChance, b => b.BuffHitChance) + SumPotionFloat(p => p.BonusHitChance);
        public float PotionCritDamageBonus => SumPotionFloat(p => p.BonusCritDamage);
        public float PotionDamageReduction => Math.Min(0.55f, Math.Max(0f, SumPotionFloat(p => p.DamageReductionPct)));
        public float PotionHasteBonus => Math.Min(0.50f, Math.Max(0f, SumPotionFloat(p => p.BonusHastePct)));
        public float PotionXpMultiplier => 1.0f + SumPotionFloat(p => p.XpMultiplierBonus);
        public float PotionJpMultiplier => 1.0f + SumPotionFloat(p => p.JpMultiplierBonus);
        public float PotionGoldMultiplier => 1.0f + SumPotionFloat(p => p.GoldMultiplierBonus);
        public float PotionCrystalDustMultiplier => 1.0f + SumPotionFloat(p => p.CrystalDustMultiplierBonus);
        public bool HasDebuffImmunity => ActivePotionBuffs != null && ActivePotionBuffs.Exists(p => p.GrantsDebuffImmunity && p.RemainingSeconds > 0f);
        public int EquippedWeaponBonusRange => ItemCatalog.Get(EquippedWeaponId)?.BonusRange ?? 0;
        public WeaponKind EquippedWeaponKind => ItemCatalog.Get(EquippedWeaponId)?.WeaponKind ?? WeaponKind.None;

        /// <summary>
        /// Soma do bônus percentual de Attack Speed (Anéis de Atributo T1..T6 e equipamentos).
        /// </summary>
        public float EquippedAttackSpeedBonusPercent => SumEquipAndFoodFloat(e => e.BonusAttackSpeedPercent, _ => 0f);

        /// <summary>
        /// Resistência total a Debuffs fornecida pelos Anéis de Proteção (T1..T6) e equipamentos.
        /// </summary>
        public float EquippedDebuffResistPercent => Math.Min(0.95f, SumEquipAndFoodFloat(e => e.BonusDebuffResistPercent, _ => 0f));

        /// <summary>
        /// Resistência elemental global fornecida pelos Anéis de Proteção (T1..T6) e equipamentos.
        /// </summary>
        public float EquippedAllElementalResistBonusPercent => Math.Min(0.85f, SumEquipAndFoodFloat(e => e.BonusElementalResistPercent, _ => 0f));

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
                Description = "Ataque físico padrão.",
                OwnerJob = JobType.Colonist,
                JpCost = 0,
                MpCost = 0,
                RangeMin = 1,
                RangeMax = 1,
                PowerMultiplier = 1.0f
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
                Description = "Concede Haste (+40% CT).",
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
                Description = "Golpe básico da Esgrima Real de ANU (CD 0s, consome 1 MP). Gera bônus de TP e inicia combos.",
                OwnerJob = JobType.Colonist,
                JpCost = 0, MpCost = 1, RangeMin = 1, RangeMax = 2,
                Element = ElementType.Physical, PowerMultiplier = 1.05f, CooldownSeconds = 0f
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
            // Regra universal: TODA habilidade ativa não-básica (heróis e monstros!) possui Cooldown escalonado pela força.
            for (int i = 0; i < Skills.Count; i++)
            {
                var sk = Skills[i];
                if (sk == null || sk.Kind != SkillKind.Active) continue;
                if (ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(sk.Id, -1, sk.MpCost))
                {
                    sk.CooldownSeconds = 0f;
                    continue;
                }
                if (sk.CooldownSeconds <= 0.01f)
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

    public static class ExperienceSystem
    {
        public const int AttributePointsPerLevel = 3;
        public static readonly int[] JobLevelThresholds = { 0, 80, 200, 360, 560, 800, 1100, 1450 };

        public static event Action<CombatUnitState, int> OnUnitLeveledUp;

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

            int adjustedJp = unit.EquippedPassiveId == "passive_jp_boost"
                ? (int)Math.Round(jpAmount * 1.40f)
                : jpAmount;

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
                // HP/MP do grupo não enchem no level up — só ao dormir, com poção ou cura.
                unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
                unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);
            }

            if (levelsGained > 0)
                OnUnitLeveledUp?.Invoke(unit, levelsGained);

            return (levelsGained, xpAmount, adjustedJp);
        }

        public static bool SpendAttributePoint(CombatUnitState unit, CoreAttributeType attr, out string reason)
        {
            return SpendAttributePoint(unit, attr, GameLanguage.BR, out reason);
        }

        public static bool SpendAttributePoint(CombatUnitState unit, CoreAttributeType attr, GameLanguage language, out string reason)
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
                default:
                    unit.UnspentAttributePoints++;
                    reason = "Atributo inválido.";
                    return false;
            }

            string attrName = LocalizationCatalog.Get(attrKey, language);
            reason = $"{unit.DisplayNameWithStars}: {attrName} +1 ({unit.GetAttribute(attr)}).";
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
            unit.CommittedStrength = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedIntelligence = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedDexterity = CombatUnitState.BaseAttributeBaseline;
            unit.CommittedStamina = CombatUnitState.BaseAttributeBaseline;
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
                unit.JobPoints = prog.AvailableJp;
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
            var classSlots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(unit);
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
                unit.StudyHoursRemaining = Math.Max(0f, unit.StudyHoursRemaining - hoursElapsed);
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
                // As 8 skills assinatura do Herdeiro de ANU (anu_*) estão no Colonist só como "dono" técnico;
                // são exclusivas do protagonista e não podem travar a Maestria do Colonist das outras unidades.
                if (ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases.ContainsKey(sk.Id)) continue;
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
