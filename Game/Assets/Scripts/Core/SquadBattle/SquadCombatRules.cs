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
            if (rawDamage <= 0) return 0;
            float d = rawDamage * TypeMultiplier(attack, armorType) * ArmorDamageFactor(armor);
            return Math.Max(1, (int)Math.Round(d));
        }

        private static float NormalizeSpellResistance(float spellResistanceFactor)
        {
            if (float.IsNaN(spellResistanceFactor) || float.IsInfinity(spellResistanceFactor)) return 1f;
            return Math.Max(0f, spellResistanceFactor);
        }

        /// <summary>
        /// Resolve dano de feitiço (<see cref="SquadAttackType.Spell"/>) ignorando armadura e matriz física,
        /// centralizando imunidade mágica e resistência mágica em uma única fonte de verdade.
        /// </summary>
        public static int ResolveSpellDamage(int rawDamage, float spellResistanceFactor, bool isMagicImmune)
        {
            if (isMagicImmune || rawDamage <= 0) return 0;
            float resist = NormalizeSpellResistance(spellResistanceFactor);
            if (resist <= 0f) return 0;
            return Math.Max(1, (int)Math.Round(rawDamage * resist));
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
            if (totalRaw <= 0) return 0;

            float mult = TypeMultiplier(atk, armType);
            if (atk == SquadAttackType.Spell)
            {
                float resist = NormalizeSpellResistance(spellResistanceFactor);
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
        /// <summary>Fator de escala do poder das habilidades por nível do campeão (+8% por nível acima do 1).</summary>
        public static float ComputeAbilityPowerScale(int heroLevel) => 1f + Math.Max(0, heroLevel - 1) * 0.08f;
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
        /// <summary>Callback opcional para registrar falhas esperadas ao carregar habilidades de um herói.</summary>
        public static Action<string> OnSkillLoadWarning;
        [ThreadStatic] private static string _lastSkillLoadWarning;
        /// <summary>Último aviso de carregamento de habilidades na thread atual (null quando não houve falha).</summary>
        public static string LastSkillLoadWarning => _lastSkillLoadWarning;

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
            return BuildFromParty(memberId, faction, protagonistName, skillProvider, leaderModelPathOverride: null, isFemaleOverride: null);
        }

        /// <summary>Resolve o caminho Resources/ da arte de retrato de herói (evita quadrado preto na HUD RTS).</summary>
        public static string ResolveHeroPortraitPath(string heroId, string classId = null, bool leaderIsFemale = false)
        {
            const string prefix = "Textures/UI/Professions/Cards/";
            string id = (heroId ?? "").Trim().ToLowerInvariant();
            switch (id)
            {
                case "party_leader":
                    return prefix + (leaderIsFemale ? "card_hero_aelira" : "card_hero_kael");
                case "party_kael":
                case "kael":
                case "hero_kael":
                    return prefix + "card_hero_kael";
                case "party_aelira":
                case "aelira":
                case "hero_aelira":
                    return prefix + "card_hero_aelira";
                case "party_valerius":
                case "valerius":
                case "valerius_korr":
                    return prefix + "card_hero_valerius_korr";
                case "party_angelica":
                case "angelica":
                case "angelica_solis":
                    return prefix + "card_hero_angelica_solis";
                case "party_kieran":
                case "kieran":
                case "kieran_ashvale":
                    return prefix + "card_hero_kieran_ashvale";
                case "party_rhea":
                case "rhea":
                case "rhea_voss":
                    return prefix + "card_hero_rhea_voss";
                case "party_cibermonge":
                case "cibermonge":
                    return prefix + "card_cibermonge";
                case "party_dante":
                case "dante":
                case "dante_ferros":
                    return prefix + "card_hero_dante_ferros";
                case "party_lucien":
                case "lucien":
                case "lucien_vey":
                    return prefix + "card_hero_lucien_vey";
                case "party_nyra":
                case "nyra":
                case "nyra_astria":
                    return prefix + "card_hero_nyra_astria";
                case "party_selene":
                case "selene":
                case "selene_vaelor":
                    return prefix + "card_hero_selene_vaelor";
                case "party_noxian":
                case "noxian":
                case "noxian_vaelor":
                    return prefix + "card_hero_noxian_vaelor";
                case "party_darian":
                case "darian":
                case "darian_locke":
                    return prefix + "card_hero_darian_locke";
                case "cavaleiro_vazio":
                    return prefix + "card_cavaleiro_vazio";
                case "arconte_eter":
                    return prefix + "card_hero_arconte_eter";
            }

            string cls = (classId ?? "").Trim().ToLowerInvariant();
            switch (cls)
            {
                case "inquisidor_psionico":
                    return prefix + "card_hero_lucien_vey";
                case "gemea_celeste":
                    return prefix + "card_hero_selene_vaelor";
                case "gemeo_abissal":
                    return prefix + "card_hero_noxian_vaelor";
                case "grao_arquiteto_lamina":
                    return prefix + "card_hero_valerius_korr";
                case "paladina_solar":
                    return prefix + "card_hero_angelica_solis";
                case "mercenario_dimensional":
                    return prefix + "card_hero_kieran_ashvale";
                case "quebradora_sistemas":
                    return prefix + "card_hero_rhea_voss";
                case "cibermonge":
                    return prefix + "card_cibermonge";
                case "engenheiro_balistico":
                    return prefix + "card_hero_dante_ferros";
                case "hibrida_draconica":
                    return prefix + "card_hero_nyra_astria";
                case "corsario_estelar":
                    return prefix + "card_hero_darian_locke";
                case "cavaleiro_vazio":
                    return prefix + "card_cavaleiro_vazio";
            }

            return null;
        }

        public static SquadHeroDef BuildFromParty(string memberId, SquadFaction faction, string protagonistName,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider, string leaderModelPathOverride,
            bool? isFemaleOverride = null)
        {
            var spec = PartyRosterCatalog.Get(memberId);
            if (spec == null) return null;
            string classId = spec.IsLeader ? ClassSkillBarAndCooldownSystem.ProtagonistClassId : spec.ArcanaClassId;
            string name = HeroDisplayName(spec, protagonistName);
            string modelPath = spec.ModelResourcePath;
            bool leaderIsFemale = false;
            if (spec.IsLeader)
            {
                bool hasModelOverride = !string.IsNullOrWhiteSpace(leaderModelPathOverride);
                if (isFemaleOverride.HasValue)
                {
                    leaderIsFemale = isFemaleOverride.Value;
                    modelPath = hasModelOverride
                        ? leaderModelPathOverride
                        : (leaderIsFemale
                            ? "Models/Characters/Hero_Female_Base"
                            : (!string.IsNullOrWhiteSpace(spec.ModelResourcePath) ? spec.ModelResourcePath : "Models/Characters/Hero_Male_Base"));
                }
                else if (hasModelOverride)
                {
                    modelPath = leaderModelPathOverride;
                    leaderIsFemale = leaderModelPathOverride.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                else
                {
                    leaderIsFemale = PlanetDiscover.Core.Story.CharacterPortraitCatalog.ActiveHeroIsFemale;
                    modelPath = leaderIsFemale
                        ? "Models/Characters/Hero_Female_Base"
                        : (!string.IsNullOrWhiteSpace(spec.ModelResourcePath) ? spec.ModelResourcePath : "Models/Characters/Hero_Male_Base");
                }
            }
            var hero = BuildHero(memberId, name, classId, faction, spec.IsRanged, spec.AttackRange, spec.BaseMaxHp, spec.BaseMaxMp,
                spec.WeaponDamage, spec.IsRanged ? spec.Int : spec.Str, spec.Defense, spec.WeaponDelay,
                modelPath, skillProvider);
            if (spec.IsLeader && hero != null)
            {
                string leaderPortrait = ResolveHeroPortraitPath(memberId, classId, leaderIsFemale);
                if (!string.IsNullOrEmpty(leaderPortrait))
                {
                    hero.PortraitPath = leaderPortrait;
                    if (hero.Body != null) hero.Body.PortraitPath = leaderPortrait;
                }
            }
            return hero;
        }

        public static SquadHeroDef BuildHero(string heroId, string name, string classId, SquadFaction faction, bool ranged, float attackRange,
            int baseHp, int baseMp, int weaponDamage, int mainStat, int defense, int weaponDelay, string modelPath,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null)
        {
            bool inferredFemale = string.Equals(heroId, "party_leader", StringComparison.OrdinalIgnoreCase)
                && ((!string.IsNullOrWhiteSpace(modelPath) && modelPath.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0)
                    || (string.IsNullOrWhiteSpace(modelPath) && PlanetDiscover.Core.Story.CharacterPortraitCatalog.ActiveHeroIsFemale));
            string portraitPath = ResolveHeroPortraitPath(heroId, classId, inferredFemale);
            var body = new SquadUnitDef
            {
                Id = "hero_" + heroId,
                NamePt = name,
                DescriptionPt = "Campeão da Party. Ganha níveis e libera as habilidades da própria classe.",
                Faction = faction,
                Role = SquadUnitRole.Hero,
                MaxHp = 480 + (int)Math.Round(baseHp * 0.30),
                MaxMana = 120 + (int)(baseMp * 0.25f),
                HpRegen = 1.2f,
                ManaRegen = 1.4f,
                Armor = Math.Max(4, Math.Min(8, (int)Math.Round(defense / 180.0))),
                ArmorType = SquadArmorType.Hero,
                Damage = Math.Max(32, Math.Min(58, (int)Math.Round(weaponDamage * 0.22 + mainStat * 0.08))),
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
                PortraitPath = portraitPath,
                XpValue = 100,
                BountyMinerals = 60,
                SpellResistanceFactor = 0.80f,
                Tags = SquadUnitTags.Heroic,
            };
            var hero = new SquadHeroDef { HeroId = heroId, NamePt = name, ClassId = classId, PortraitPath = portraitPath, Faction = faction, Body = body };
            List<ClassSkillBarSlotData> slots = null;
            _lastSkillLoadWarning = null;
            try
            {
                slots = skillProvider != null
                    ? skillProvider(classId, SquadCombatRules.MaxHeroLevel * 10)
                    : ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(null, classId, null, 99);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is NotSupportedException)
            {
                slots = null;
                string warning = $"[SquadHeroFactory] Falha ao carregar skills de '{classId}' ({heroId}): {ex.GetType().Name}: {ex.Message}";
                _lastSkillLoadWarning = warning;
                OnSkillLoadWarning?.Invoke(warning);
                System.Diagnostics.Trace.TraceWarning(warning);
            }
            BuildAbilities(hero, slots);
            return hero;
        }

        /// <summary>Escolhe até 4 skills reais (sem o golpe básico) e converte para habilidades RTS.</summary>
        public static void BuildAbilities(SquadHeroDef hero, List<ClassSkillBarSlotData> slots)
        {
            if (hero == null) return;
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
            // Garante as 4 habilidades com assinaturas da facção quando a classe tiver menos skills.
            bool isVoid = hero.Faction == SquadFaction.Void;
            string[] fallbackNames = isVoid
                ? new[] { "Golpe do Vazio", "Ruptura Abissal", "Égide do Vazio", "Ira do Arconde" }
                : new[] { "Golpe de Éter", "Onda Arcana", "Bênção de ANU", "Fúria do Campeão" };
            var fallbackKinds = new[] { SquadAbilityKind.Damage, SquadAbilityKind.AreaDamage, SquadAbilityKind.Heal, SquadAbilityKind.Rally };
            for (int i = hero.Abilities.Count; i < 4; i++)
            {
                var kind = fallbackKinds[i];
                bool isRally = kind == SquadAbilityKind.Rally;
                float dur = isRally ? 8f : 0f;
                hero.Abilities.Add(new SquadAbilityDef
                {
                    SkillId = "squad_generic_" + i,
                    NamePt = fallbackNames[i],
                    IconKey = "squad_generic_" + i,
                    Kind = kind,
                    ManaCost = 60 + 15 * i,
                    Cooldown = 9f + 4f * i,
                    Range = isRally ? 0f : 7f,
                    Radius = kind == SquadAbilityKind.Damage ? 0f : 4f,
                    Power = isRally ? 0 : hero.Body.Damage * 3,
                    Duration = dur,
                    DurationSeconds = dur
                });
            }
            for (int i = 0; i < hero.Abilities.Count; i++)
            {
                var ab = hero.Abilities[i];
                ab.RequiredHeroLevel = SquadCombatRules.AbilityUnlockLevel(i);
                ab.IsUltimate = i == 3;
                if (i == 3)
                {
                    if (ab.Kind == SquadAbilityKind.Rally)
                    {
                        float baseDur = ab.DurationSeconds > 0f ? ab.DurationSeconds : (ab.Duration > 0f ? ab.Duration : 9f);
                        float boostedDur = Math.Max(14f, baseDur * 1.5f);
                        ab.Duration = boostedDur;
                        ab.DurationSeconds = boostedDur;
                        ab.Radius = Math.Max(ab.Radius + 2f, 7.5f);
                        ab.Range = 0f;
                    }
                    else
                    {
                        ab.Power = (int)(ab.Power * 1.8f);
                        if (ab.EffectValue > 0f && (ab.Kind == SquadAbilityKind.Shield || ab.Kind == SquadAbilityKind.ManaBurn
                            || ab.Kind == SquadAbilityKind.Dispel || ab.Kind == SquadAbilityKind.PoisonDoT))
                            ab.EffectValue *= 1.8f;
                        ab.Radius = Math.Max(ab.Radius, 5.5f);
                    }
                    ab.Cooldown = Math.Max(ab.Cooldown, 45f);
                    ab.ManaCost = Math.Max(ab.ManaCost, 100);
                }
            }
        }

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack)) return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (haystack.IndexOf(needles[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        private static SquadAbilityKind ClassifyAbilityKind(ClassSkillBarSlotData s)
        {
            if (s.IsHeal) return SquadAbilityKind.Heal;

            string nameId = ((s.DisplayName ?? "") + " " + (s.SkillId ?? "")).ToLowerInvariant();
            string desc = (s.Description ?? "").ToLowerInvariant();
            var st = s.InflictsStatus;

            // Status explícitos têm prioridade sobre heurística de texto.
            if (st == StatusEffectType.Shield || st == StatusEffectType.Protect
                || st == StatusEffectType.Shell || st == StatusEffectType.Reflect)
                return SquadAbilityKind.Shield;
            if (st == StatusEffectType.Silence)
                return SquadAbilityKind.Silence;
            if (st == StatusEffectType.Pressagio)
                return SquadAbilityKind.ArmorShred;
            if (st == StatusEffectType.Poison || st == StatusEffectType.Burn)
                return SquadAbilityKind.PoisonDoT;
            if (st == StatusEffectType.Slow || st == StatusEffectType.Immobilize)
                return SquadAbilityKind.Slow;
            if (st == StatusEffectType.Stun || st == StatusEffectType.Stop
                || st == StatusEffectType.Petrify || st == StatusEffectType.Sleep
                || st == StatusEffectType.Disable)
                return SquadAbilityKind.Stun;

            if (ContainsAny(nameId, "dispel", "purif", "expurg", "dissip", "cleanse", "purge", "desfazer", "anula")
                || ContainsAny(desc, "remove buff", "remove debuff", "dissipa", "purifica", "expurga", "dispel"))
                return SquadAbilityKind.Dispel;
            if (ContainsAny(nameId, "revel", "reveal", "detect", "varredura", "sonar", "visão verdade", "visao verdade", "true sight", "camuflag")
                || ContainsAny(desc, "revela inimig", "detecta invis", "detecta camufl", "visão verdadeira", "visao verdadeira"))
                return SquadAbilityKind.Reveal;
            if (ContainsAny(nameId, "taunt", "provoc", "desafio", "desafiar", "rugido", "uivo", "aggro")
                || ContainsAny(desc, "provoca", "atrai ataque", "força inimigos", "forca inimigos", "taunt"))
                return SquadAbilityKind.Taunt;
            if (ContainsAny(nameId, "manaburn", "mana_burn", "queima de mana", "queima de éter", "queima de eter", "dreno de mana", "drena mana", "drenar mana", "descarga iônica", "descarga ionica", "emp")
                || ContainsAny(desc, "queima mana", "drena mana", "drena mp", "queima mp", "mana burn", "remove mana", "zera mana"))
                return SquadAbilityKind.ManaBurn;
            if (!s.AppliesKnockback && (s.IsSelfOrPartyBuff || !ContainsAny(nameId, "golpe", "bash", "impact", "quebra", "rompe", "destr", "shatter", "break", "pierc", "ataque"))
                && ContainsAny(nameId, "escudo", "égide", "egide", "barreira", "shield", "barrier", "aegis", "bastião", "bastiao", "cúpula", "cupula", "muralha"))
                return SquadAbilityKind.Shield;
            if (ContainsAny(nameId, "blink", "telep", "salto", "investida", "dash", "passo sombrio", "passo de fase", "passo dimensional", "passo_dimensional", "shadowstep", "shadow_step", "dobra_realidade", "lunge", "corte fantasma", "ataque de fase", "warp"))
                return SquadAbilityKind.BlinkStrike;
            if (ContainsAny(nameId, "silenc", "silênc", "mudez", "supress", "interferência neural", "interferencia neural", "bloqueio arcano"))
                return SquadAbilityKind.Silence;
            if (ContainsAny(nameId, "shred", "corros", "ácid", "acid", "ruptor", "quebra-armadura", "quebra armadura", "break_armor", "armor_shatter", "fenda de armadura", "perfura armadura", "carapaça", "carapaca", "estilhaç", "estilhac", "derret", "desmantel")
                || ContainsAny(desc, "reduz armadura", "reduz defesa", "quebra armadura", "da armadura", "corrói", "corroi", "armor shred"))
                return SquadAbilityKind.ArmorShred;
            if (ContainsAny(nameId, "venen", "peçonh", "peconh", "tóxic", "toxic", "poison", "venom", "necro", "infecç", "infecc", "praga", "esporo", "queimad", "radiaç", "radiac", "hemorrag", "sangram"))
                return SquadAbilityKind.PoisonDoT;
            if (ContainsAny(nameId, "slow", "lentid", "lento", "retard", "estase", "congel", "gélid", "gelid", "crio", "cryo", "gelo", "viscos", "gravit"))
                return SquadAbilityKind.Slow;

            if (s.AppliesKnockback) return SquadAbilityKind.Stun;
            if (s.IsSelfOrPartyBuff) return SquadAbilityKind.Rally;
            if (s.IsAreaOfEffect) return SquadAbilityKind.AreaDamage;
            return SquadAbilityKind.Damage;
        }

        public static SquadAbilityDef FromSlot(ClassSkillBarSlotData s, int heroDamage)
        {
            SquadAbilityKind kind = ClassifyAbilityKind(s);
            float mult = Math.Max(0.8f, Math.Min(4f, s.PowerMultiplier <= 0f ? 1f : s.PowerMultiplier));
            int dmgPower = (int)(heroDamage * 2.2f * mult + 25);
            float clampedRange = Math.Max(2.5f, Math.Min(12f, s.RangeMax <= 1 ? 2.5f : s.RangeMax));

            float range = clampedRange;
            float radius = 0f;
            int power = dmgPower;
            float duration = 0f;
            float effectValue = 0f;
            bool isAura = false;

            switch (kind)
            {
                case SquadAbilityKind.Heal:
                    radius = 4.5f;
                    power = (int)(110 * mult);
                    break;
                case SquadAbilityKind.Rally:
                    range = 0f;
                    radius = 4.5f;
                    power = 0;
                    duration = 9f;
                    break;
                case SquadAbilityKind.AreaDamage:
                    radius = 4.5f;
                    break;
                case SquadAbilityKind.Stun:
                    radius = s.IsAreaOfEffect ? 3.5f : 0f;
                    duration = 1.6f;
                    break;
                case SquadAbilityKind.Shield:
                    range = s.IsSelfOrPartyBuff ? 0f : clampedRange;
                    radius = s.IsAreaOfEffect || s.IsSelfOrPartyBuff ? 4.5f : 0f;
                    power = (int)(130 * mult);
                    effectValue = power;
                    duration = 8f;
                    isAura = s.IsSelfOrPartyBuff && s.IsAreaOfEffect;
                    break;
                case SquadAbilityKind.Slow:
                    radius = s.IsAreaOfEffect ? 4.0f : 0f;
                    power = Math.Max(10, dmgPower / 2);
                    effectValue = 0.35f;
                    duration = 4.5f;
                    break;
                case SquadAbilityKind.ArmorShred:
                    radius = s.IsAreaOfEffect ? 4.0f : 0f;
                    power = Math.Max(10, dmgPower / 2);
                    effectValue = Math.Max(3f, Math.Min(8f, 3f + mult));
                    duration = 6f;
                    break;
                case SquadAbilityKind.Silence:
                    radius = s.IsAreaOfEffect ? 4.0f : 0f;
                    power = Math.Max(10, dmgPower / 2);
                    duration = 3.5f;
                    break;
                case SquadAbilityKind.PoisonDoT:
                    radius = s.IsAreaOfEffect ? 4.0f : 0f;
                    power = Math.Max(15, dmgPower / 3);
                    effectValue = Math.Max(6f, heroDamage * 0.45f * mult);
                    duration = 6f;
                    break;
                case SquadAbilityKind.ManaBurn:
                    power = (int)(90 * mult);
                    effectValue = power;
                    break;
                case SquadAbilityKind.BlinkStrike:
                    range = Math.Max(6f, Math.Min(12f, s.RangeMax <= 1 ? 6.5f : s.RangeMax));
                    break;
                case SquadAbilityKind.Dispel:
                    radius = 4.5f;
                    power = (int)(90 * mult);
                    effectValue = power;
                    break;
                case SquadAbilityKind.Reveal:
                    range = Math.Max(8f, Math.Min(14f, s.RangeMax <= 1 ? 10f : s.RangeMax));
                    radius = 10f;
                    power = 0;
                    duration = 8f;
                    break;
                case SquadAbilityKind.Taunt:
                    range = 0f;
                    radius = 6.5f;
                    power = 0;
                    duration = 4f;
                    break;
            }

            return new SquadAbilityDef
            {
                SkillId = s.SkillId,
                NamePt = string.IsNullOrWhiteSpace(s.DisplayName) ? s.SkillId : s.DisplayName,
                IconKey = string.IsNullOrEmpty(s.IconKey) ? s.SkillId : s.IconKey,
                Kind = kind,
                ManaCost = Math.Max(40, Math.Min(150, s.MpCost > 0 ? s.MpCost / 2 : 60)),
                Cooldown = Math.Max(6f, Math.Min(60f, s.CooldownTotalSeconds > 0f ? s.CooldownTotalSeconds : 10f)),
                Range = range,
                Radius = radius,
                Power = power,
                Duration = duration,
                DurationSeconds = duration,
                EffectValue = effectValue,
                IsAura = isAura,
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
