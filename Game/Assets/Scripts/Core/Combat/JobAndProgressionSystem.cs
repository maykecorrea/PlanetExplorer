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
        public string EquippedNecklaceId;        // Colar
        public string EquippedRingId;            // Anel
        public string EquippedHiddenWeaponId;    // Arma Oculta
        public string EquippedPetId;             // Pet Companheiro (1 por vez: status passivos + segue no mapa)

        public List<string> UnlockedSkillIds = new List<string>();
        public List<JobProgressEntry> JobProgress = new List<JobProgressEntry>();
        public List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
        public List<ActiveFoodBuff> ActiveFoodBuffs = new List<ActiveFoodBuff>();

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
            if (!string.IsNullOrEmpty(EquippedHiddenWeaponId)) yield return EquippedHiddenWeaponId;
            if (!string.IsNullOrEmpty(EquippedPetId)) yield return EquippedPetId;
        }

        private int SumEquipAndFood(Func<ItemDefinition, int> eqSelector, Func<ActiveFoodBuff, int> foodSelector)
        {
            int total = 0;
            foreach (var id in EnumerateEquippedItemIds())
            {
                var def = ItemCatalog.Get(id);
                if (def != null) total += eqSelector(def);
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
                if (def != null) total += eqSelector(def);
            }
            if (ActiveFoodBuffs != null)
            {
                foreach (var b in ActiveFoodBuffs)
                    total += foodSelector(b);
            }
            return total;
        }

        public int MaxHp => Math.Max(1, BaseMaxHp + (Level - 1) * JobCatalog.Get(ActiveJob).HpGrowth + MasteredJobCount * 10
                                        + SumEquipAndFood(e => e.BonusMaxHp, b => b.BuffMaxHp));
        public int MaxMp => Math.Max(0, BaseMaxMp + (Level - 1) * JobCatalog.Get(ActiveJob).MpGrowth + MasteredJobCount * 4
                                        + SumEquipAndFood(e => e.BonusMaxMp, b => b.BuffMaxMp));

        public int MoveRange
        {
            get
            {
                int bonus = EquippedPassiveId == "passive_move_plus" ? 1 : 0;
                return JobCatalog.Get(ActiveJob).MoveRange + bonus;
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
                int eqFood = SumEquipAndFood(e => e.BonusAtk, b => b.BuffAtk);
                int raw = BaseAtk + BonusFlatAtk + MasteredJobCount * 2 + eqFood;
                float jobMult = JobCatalog.Get(ActiveJob).AtkMultiplier;
                float passiveMult = EquippedPassiveId == "passive_atk_up" ? 1.20f : 1.0f;
                return Math.Max(1, (int)Math.Round(raw * jobMult * passiveMult));
            }
        }

        public int EffectiveMag
        {
            get
            {
                int eqFood = SumEquipAndFood(e => e.BonusMag, b => b.BuffMag);
                int raw = BaseMag + BonusFlatMag + MasteredJobCount * 2 + eqFood;
                float jobMult = JobCatalog.Get(ActiveJob).MagMultiplier;
                float passiveMult = EquippedPassiveId == "passive_mag_up" ? 1.20f : 1.0f;
                return Math.Max(1, (int)Math.Round(raw * jobMult * passiveMult));
            }
        }

        public int EffectiveDef => Math.Max(0, BaseDef + BonusFlatDef + SumEquipAndFood(e => e.BonusDef, b => b.BuffDef));
        public int EffectiveSpeed => Math.Max(1, BaseSpeed + SumEquipAndFood(e => e.BonusSpeed, b => b.BuffSpeed));
        public float BonusCritChance => SumEquipAndFoodFloat(e => e.BonusCritChance, b => b.BuffCritChance);
        public float BonusHitChance => SumEquipAndFoodFloat(e => e.BonusHitChance, b => b.BuffHitChance);
        public int EquippedWeaponBonusRange => ItemCatalog.Get(EquippedWeaponId)?.BonusRange ?? 0;
        public WeaponKind EquippedWeaponKind => ItemCatalog.Get(EquippedWeaponId)?.WeaponKind ?? WeaponKind.None;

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
            }
        };

        public static JobDefinition Get(JobType type) => Jobs[type];
        public static SkillDefinition GetSkill(string skillId) => Skills.Find(s => s.Id == skillId);

        public static List<SkillDefinition> GetSkillsForJob(JobType job)
        {
            return Skills.FindAll(s => s.OwnerJob == job);
        }
    }

    public static class ExperienceSystem
    {
        public static readonly int[] JobLevelThresholds = { 0, 80, 200, 360, 560, 800, 1100, 1450 };

        public static int XpForNextLevel(int currentLevel)
        {
            return (int)Math.Round(100 * Math.Pow(currentLevel, 1.45));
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
                int currentLv = unit.GetOrCreateJobProgress(req.RequiredJob).JobLevel;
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
            while (unit.Experience >= XpForNextLevel(unit.Level))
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
                unit.CurrentHp = unit.MaxHp;
                unit.CurrentMp = unit.MaxMp;
            }

            return (levelsGained, xpAmount, adjustedJp);
        }

        public static void GrantJobPoints(CombatUnitState unit, JobType job, int amount)
        {
            if (unit == null || amount <= 0) return;
            var prog = unit.GetOrCreateJobProgress(job);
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

            foreach (var sid in unit.UnlockedSkillIds)
            {
                var sk = JobCatalog.GetSkill(sid);
                if (sk == null || sk.Kind != SkillKind.Active) continue;
                bool isGradSpecial = unit.GraduatedSpecialSkillIds != null && unit.GraduatedSpecialSkillIds.Contains(sid);
                if (!unit.IsPlayerTeam ||
                    sk.Id == "skill_basic_strike" ||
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

        private static void CheckJobMastery(CombatUnitState unit, JobType job)
        {
            var jobSkills = JobCatalog.GetSkillsForJob(job);
            bool allLearned = true;
            foreach (var sk in jobSkills)
            {
                if (sk.JpCost <= 0) continue; // Habilidades gratuitas/formatura não bloqueiam Maestria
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
