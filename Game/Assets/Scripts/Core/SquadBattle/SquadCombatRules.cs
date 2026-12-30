using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>Regras puras de combate do modo esquadrão (tabela WC3 de ataque x armadura, armadura, XP e nível de campeão).</summary>
    public static class SquadCombatRules
    {
        public const int MaxHeroLevel = 10;
        public const float HeroXpShareRadius = 14f;
        public static readonly int[] HeroXpThresholds = { 0, 200, 500, 900, 1400, 2000, 2700, 3500, 4400, 5400 };

        // Linhas: ataque (Normal, Pierce, Siege, Magic, Chaos, Hero, Spell)
        // Colunas: armadura (Light, Medium, Heavy, Fortified, Hero, Unarmored, Divine)
        private static readonly float[,] Table =
        {
            { 1.00f, 1.50f, 1.00f, 0.70f, 1.00f, 1.00f, 0.05f }, // Normal
            { 2.00f, 0.75f, 0.90f, 0.35f, 0.50f, 1.50f, 0.05f }, // Pierce
            { 1.00f, 0.50f, 1.00f, 1.50f, 0.50f, 1.50f, 0.05f }, // Siege
            { 1.25f, 0.75f, 2.00f, 0.35f, 0.50f, 1.00f, 0.05f }, // Magic
            { 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f }, // Chaos
            { 1.00f, 1.00f, 1.00f, 0.50f, 1.00f, 1.00f, 0.05f }, // Hero
            { 1.00f, 1.00f, 1.00f, 0.60f, 0.70f, 1.00f, 0.05f }, // Spell
        };

        public static float TypeMultiplier(SquadAttackType a, SquadArmorType r) => Table[(int)a, (int)r];

        /// <summary>Redução da armadura (fórmula WC3): 6% por ponto com retorno decrescente; armadura negativa amplifica.</summary>
        public static float ArmorDamageFactor(float armor)
        {
            if (armor >= 0f) return 1f - (0.06f * armor) / (1f + 0.06f * armor);
            return 2f - (float)Math.Pow(0.94f, -armor);
        }

        public static int ResolveDamage(int rawDamage, SquadAttackType attack, SquadArmorType armorType, float armor)
        {
            float d = Math.Max(0, rawDamage) * TypeMultiplier(attack, armorType) * ArmorDamageFactor(armor);
            return Math.Max(1, (int)Math.Round(d));
        }

        /// <summary>
        /// Resolucao completa WC3+SC2: bonus contra tags aplicado ANTES da armadura e da matriz 7x7;
        /// imunidade magica bloqueia ataques <see cref="SquadAttackType.Magic"/> e <see cref="SquadAttackType.Spell"/>
        /// (sem bloquear Chaos/Normal/Pierce/Siege/Hero).
        /// </summary>
        public static int ResolveDamageWithTags(
            int raw,
            SquadAttackType atk,
            SquadArmorType armType,
            float armor,
            SquadUnitTags targetTags,
            int bonusDmg,
            SquadUnitTags bonusVsTags,
            bool isMagicImmune,
            float spellResistanceFactor = 1f)
        {
            bool immune = isMagicImmune || (targetTags & SquadUnitTags.MagicImmune) != 0;
            if (immune && (atk == SquadAttackType.Magic || atk == SquadAttackType.Spell)) return 0;

            int totalRaw = Math.Max(0, raw);
            if (bonusDmg > 0 && bonusVsTags != SquadUnitTags.None && (targetTags & bonusVsTags) != 0)
                totalRaw += bonusDmg;

            float mult = TypeMultiplier(atk, armType);
            if (atk == SquadAttackType.Spell)
            {
                float resist = Math.Max(0f, spellResistanceFactor);
                if (resist <= 0f) return 0;
                mult *= resist;
            }

            float d = totalRaw * mult * ArmorDamageFactor(armor);
            return Math.Max(1, (int)Math.Round(d));
        }

        /// <summary>Multiplicador de manutencao (Upkeep WC3): 0-50=1.0, 51-80=0.7, 81+=0.4.</summary>
        public static float UpkeepMultiplier(int supplyUsed, bool upkeepEnabled)
        {
            if (!upkeepEnabled || supplyUsed <= 50) return 1.0f;
            if (supplyUsed <= 80) return 0.7f;
            return 0.4f;
        }

        /// <summary>Regras de escalonamento WC3 para creeps: Nv.6+ ganha resistencia magica 30%; Nv.7+ ataque Chaos.</summary>
        public static void ApplyCreepTierRules(SquadUnitDef def)
        {
            if (def == null) return;
            if (def.Level >= 6) def.SpellResistanceFactor = Math.Min(def.SpellResistanceFactor, 0.7f);
            if (def.Level >= 7) def.AttackType = SquadAttackType.Chaos;
        }

        public static int LevelForXp(int xp)
        {
            int lvl = 1;
            for (int i = 1; i < HeroXpThresholds.Length; i++) if (xp >= HeroXpThresholds[i]) lvl = i + 1;
            return Math.Min(MaxHeroLevel, lvl);
        }

        public static int XpToNextLevel(int xp)
        {
            int lvl = LevelForXp(xp);
            return lvl >= MaxHeroLevel ? 0 : HeroXpThresholds[lvl] - xp;
        }

        /// <summary>XP concedido ao matar: criaturas de nível alto valem menos para campeões muito acima delas (anti-farm WC3).</summary>
        public static int XpForKill(int baseXp, int victimLevel, int heroLevel, bool victimIsCreep)
        {
            if (baseXp <= 0) return 0;
            if (!victimIsCreep) return baseXp;
            int gap = heroLevel - victimLevel;
            float f = gap <= 2 ? 1f : gap == 3 ? 0.7f : gap == 4 ? 0.5f : gap == 5 ? 0.3f : 0.1f;
            if (heroLevel >= 5 && victimLevel <= 2) f = Math.Min(f, 0.25f);
            return Math.Max(1, (int)Math.Round(baseXp * f));
        }

        public static float HeroStatScale(int level) => 1f + 0.09f * (Math.Max(1, level) - 1);
        public static float HeroDamageScale(int level) => 1f + 0.07f * (Math.Max(1, level) - 1);
        public static float HeroReviveSeconds(int level) => 12f + 4f * Math.Max(1, level);

        /// <summary>Níveis de campeão em que cada slot de habilidade libera (estilo WC3: 1, 3, 5 e o supremo no 6).</summary>
        public static int AbilityUnlockLevel(int slot) => slot <= 0 ? 1 : slot == 1 ? 3 : slot == 2 ? 5 : 6;
    }

    /// <summary>
    /// Converte os membros reais da Party (PartyRosterCatalog) em campeões RTS, usando as skills verdadeiras da classe
    /// de cada um (ClassSkillBarAndCooldownSystem). Não duplica dados: só escala para a escala do campo de batalha.
    /// </summary>
    public static class SquadHeroFactory
    {
        public static readonly string[] DefaultPartyIds = { "party_leader", "party_valerius", "party_rhea" };

        public static string HeroDisplayName(PartyMemberSpec spec, string protagonistName)
        {
            if (spec == null) return "Campeão";
            if (spec.IsLeader) return string.IsNullOrWhiteSpace(protagonistName) ? "Kael" : protagonistName.Trim();
            string n = spec.DisplayName ?? spec.MemberId;
            int p = n.IndexOf('(');
            return (p > 0 ? n.Substring(0, p) : n).Trim();
        }

        public static SquadHeroDef BuildFromParty(string memberId, SquadFaction faction, string protagonistName = null,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null)
        {
            return BuildFromParty(memberId, faction, protagonistName, skillProvider, leaderModelPathOverride: null);
        }

        public static SquadHeroDef BuildFromParty(string memberId, SquadFaction faction, string protagonistName,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider, string leaderModelPathOverride)
        {
            var spec = PartyRosterCatalog.Get(memberId);
            if (spec == null) return null;
            string classId = spec.IsLeader ? ClassSkillBarAndCooldownSystem.ProtagonistClassId : spec.ArcanaClassId;
            string name = HeroDisplayName(spec, protagonistName);
            string modelPath = spec.ModelResourcePath;
            if (spec.IsLeader)
            {
                if (!string.IsNullOrWhiteSpace(leaderModelPathOverride))
                {
                    modelPath = leaderModelPathOverride;
                }
                else
                {
                    modelPath = PlanetDiscover.Core.Story.CharacterPortraitCatalog.ActiveHeroIsFemale
                        ? "Models/Characters/Hero_Female_Base"
                        : (!string.IsNullOrWhiteSpace(spec.ModelResourcePath) ? spec.ModelResourcePath : "Models/Characters/Hero_Male_Base");
                }
            }
            var hero = BuildHero(memberId, name, classId, faction, spec.IsRanged, spec.AttackRange, spec.BaseMaxHp, spec.BaseMaxMp,
                spec.WeaponDamage, spec.IsRanged ? spec.Int : spec.Str, spec.Defense, spec.WeaponDelay,
                modelPath, skillProvider);
            return hero;
        }

        public static SquadHeroDef BuildHero(string heroId, string name, string classId, SquadFaction faction, bool ranged, float attackRange,
            int baseHp, int baseMp, int weaponDamage, int mainStat, int defense, int weaponDelay, string modelPath,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null)
        {
            var body = new SquadUnitDef
            {
                Id = "hero_" + heroId,
                NamePt = name,
                DescriptionPt = "Campeão da Party. Ganha níveis e libera as habilidades da própria classe.",
                Faction = faction,
                Role = SquadUnitRole.Hero,
                MaxHp = 300 + (int)(baseHp * 0.2f),
                MaxMana = 120 + (int)(baseMp * 0.25f),
                HpRegen = 1.2f,
                ManaRegen = 1.4f,
                Armor = Math.Max(1, defense / 300),
                ArmorType = SquadArmorType.Hero,
                Damage = Math.Max(14, (int)(weaponDamage * 0.15f + mainStat * 0.05f)),
                DamageSpread = 4,
                AttackType = SquadAttackType.Hero,
                AttackRange = ranged ? Math.Min(9f, Math.Max(6f, attackRange * 0.7f)) : 1.8f,
                AttackCooldown = Math.Max(0.9f, weaponDelay / 185f),
                MoveSpeed = 5.0f,
                SightRange = 14f,
                Radius = 0.6f,
                Supply = 0,
                ModelPath = modelPath,
                ModelHeight = 1.85f,
                IconKey = "squad_hero_" + heroId,
                XpValue = 100,
                BountyMinerals = 60,
                Tags = SquadUnitTags.Heroic,
            };
            var hero = new SquadHeroDef { HeroId = heroId, NamePt = name, ClassId = classId, Faction = faction, Body = body };
            List<ClassSkillBarSlotData> slots = null;
            try
            {
                slots = skillProvider != null
                    ? skillProvider(classId, SquadCombatRules.MaxHeroLevel * 10)
                    : ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(null, classId, null, 99);
            }
            catch (Exception) { slots = null; }
            BuildAbilities(hero, slots);
            return hero;
        }

        /// <summary>Escolhe até 4 skills reais (sem o golpe básico) e converte para habilidades RTS.</summary>
        public static void BuildAbilities(SquadHeroDef hero, List<ClassSkillBarSlotData> slots)
        {
            hero.Abilities.Clear();
            if (slots != null)
            {
                foreach (var s in slots)
                {
                    if (s == null || !s.HasSkill || string.IsNullOrEmpty(s.SkillId)) continue;
                    if (s.IsBasicFreeSkill) continue;
                    if (hero.Abilities.Exists(a => a.SkillId == s.SkillId)) continue;
                    hero.Abilities.Add(FromSlot(s, hero.Body.Damage));
                    if (hero.Abilities.Count >= 4) break;
                }
            }
            // Garante as 4 habilidades com assinaturas genéricas da Party quando a classe tiver menos skills.
            string[] fallbackNames = { "Golpe de Éter", "Onda Arcana", "Bênção de ANU", "Fúria do Campeão" };
            var fallbackKinds = new[] { SquadAbilityKind.Damage, SquadAbilityKind.AreaDamage, SquadAbilityKind.Heal, SquadAbilityKind.Rally };
            for (int i = hero.Abilities.Count; i < 4; i++)
            {
                hero.Abilities.Add(new SquadAbilityDef
                {
                    SkillId = "squad_generic_" + i, NamePt = fallbackNames[i], IconKey = "squad_generic_" + i, Kind = fallbackKinds[i],
                    ManaCost = 60 + 15 * i, Cooldown = 9f + 4f * i, Range = 7f, Radius = 4f, Power = hero.Body.Damage * 3, Duration = 8f
                });
            }
            for (int i = 0; i < hero.Abilities.Count; i++)
            {
                hero.Abilities[i].RequiredHeroLevel = SquadCombatRules.AbilityUnlockLevel(i);
                hero.Abilities[i].IsUltimate = i == 3;
                if (i == 3) { hero.Abilities[i].Power = (int)(hero.Abilities[i].Power * 1.8f); hero.Abilities[i].Cooldown = Math.Max(hero.Abilities[i].Cooldown, 45f); hero.Abilities[i].Radius = Math.Max(hero.Abilities[i].Radius, 5.5f); hero.Abilities[i].ManaCost = Math.Max(hero.Abilities[i].ManaCost, 100); }
            }
        }

        public static SquadAbilityDef FromSlot(ClassSkillBarSlotData s, int heroDamage)
        {
            SquadAbilityKind kind;
            if (s.IsHeal) kind = SquadAbilityKind.Heal;
            else if (s.IsSelfOrPartyBuff) kind = SquadAbilityKind.Rally;
            else if (s.IsAreaOfEffect) kind = SquadAbilityKind.AreaDamage;
            else if (s.InflictsStatus == StatusEffectType.Stun || s.AppliesKnockback) kind = SquadAbilityKind.Stun;
            else kind = SquadAbilityKind.Damage;
            float mult = Math.Max(0.8f, Math.Min(4f, s.PowerMultiplier <= 0f ? 1f : s.PowerMultiplier));
            int power = kind == SquadAbilityKind.Heal ? (int)(110 * mult) : (int)(heroDamage * 2.2f * mult + 25);
            return new SquadAbilityDef
            {
                SkillId = s.SkillId,
                NamePt = string.IsNullOrWhiteSpace(s.DisplayName) ? s.SkillId : s.DisplayName,
                IconKey = string.IsNullOrEmpty(s.IconKey) ? s.SkillId : s.IconKey,
                Kind = kind,
                ManaCost = Math.Max(40, Math.Min(150, s.MpCost > 0 ? s.MpCost / 2 : 60)),
                Cooldown = Math.Max(6f, Math.Min(60f, s.CooldownTotalSeconds > 0f ? s.CooldownTotalSeconds : 10f)),
                Range = kind == SquadAbilityKind.Rally ? 0f : Math.Max(2.5f, Math.Min(12f, s.RangeMax <= 1 ? 2.5f : s.RangeMax)),
                Radius = kind == SquadAbilityKind.AreaDamage || kind == SquadAbilityKind.Heal || kind == SquadAbilityKind.Rally ? 4.5f : 0f,
                Power = power,
                Duration = kind == SquadAbilityKind.Stun ? 1.6f : kind == SquadAbilityKind.Rally ? 9f : 0f,
            };
        }

        /// <summary>Campeão da IA: o Cavaleiro do Vazio (classe 13), adversário à altura da Party.</summary>
        public static SquadHeroDef BuildVoidChampion(Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null)
        {
            return BuildHero("cavaleiro_vazio", "Cavaleiro do Vazio", "cavaleiro_vazio", SquadFaction.Void, false, 2.8f,
                2500, 520, 150, 108, 1050, 245, "Models/Characters/Classes/Class_13_CavaleiroVazio", skillProvider);
        }
    }
}
