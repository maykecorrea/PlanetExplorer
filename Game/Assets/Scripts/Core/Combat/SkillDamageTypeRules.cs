using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Tipo de dano de uma skill. Físico escala com ATK, Mágico com MAG e Misto usa os dois (golpe de arma carregado de elemento).
    /// Cura e Suporte não causam dano: o painel mostra o rótulo próprio no lugar do número.
    /// </summary>
    public enum SkillDamageType
    {
        Physical = 0,
        Magical = 1,
        Mixed = 2,
        Heal = 3,
        Support = 4
    }

    /// <summary>Classificação do tipo de dano + prévia do dano base pela MESMA fórmula do combate no mundo.</summary>
    public static class SkillDamageTypeRules
    {
        public static bool DealsDamage(this SkillDamageType t)
            => t == SkillDamageType.Physical || t == SkillDamageType.Magical || t == SkillDamageType.Mixed;

        public static string LabelPt(SkillDamageType t)
        {
            switch (t)
            {
                case SkillDamageType.Physical: return "Físico";
                case SkillDamageType.Magical: return "Mágico";
                case SkillDamageType.Mixed: return "Misto";
                case SkillDamageType.Heal: return "Cura";
                default: return "Suporte";
            }
        }

        public static string LabelEn(SkillDamageType t)
        {
            switch (t)
            {
                case SkillDamageType.Physical: return "Physical";
                case SkillDamageType.Magical: return "Magical";
                case SkillDamageType.Mixed: return "Mixed";
                case SkillDamageType.Heal: return "Heal";
                default: return "Support";
            }
        }

        /// <summary>Chave do catálogo de textos (skills.dmgtype.*).</summary>
        public static string LocalizationKey(SkillDamageType t)
        {
            switch (t)
            {
                case SkillDamageType.Physical: return "skills.dmgtype.physical";
                case SkillDamageType.Magical: return "skills.dmgtype.magical";
                case SkillDamageType.Mixed: return "skills.dmgtype.mixed";
                case SkillDamageType.Heal: return "skills.dmgtype.heal";
                default: return "skills.dmgtype.support";
            }
        }

        // ---------------------------------------------------------------- classificação

        /// <summary>Exceções revisadas à mão (têm prioridade sobre a regra por dados/texto).</summary>
        private static readonly Dictionary<string, SkillDamageType> Overrides =
            new Dictionary<string, SkillDamageType>(StringComparer.OrdinalIgnoreCase)
            {
                ["skill_aegis_guard"] = SkillDamageType.Heal,
                ["ron_murasame"] = SkillDamageType.Heal,
                ["skill_haste_pulse"] = SkillDamageType.Support,
                ["ora_rollback"] = SkillDamageType.Support,
                ["anu_terceiro_olho"] = SkillDamageType.Support,
                ["sol_manto_solar"] = SkillDamageType.Support,
                ["alq_eter_cell"] = SkillDamageType.Support,
                ["psi_petrify"] = SkillDamageType.Support,
                ["sin_ether_wave"] = SkillDamageType.Support,
                ["emi_attune"] = SkillDamageType.Support,
                ["nuc_star_forge"] = SkillDamageType.Support,
                ["leg_mus_seal"] = SkillDamageType.Support,
                ["skill_flare_burst"] = SkillDamageType.Magical,
                ["vaz_invocar_espectro"] = SkillDamageType.Magical,
                ["inv_valkyrie_cryo"] = SkillDamageType.Magical,
                ["inv_archon_volt"] = SkillDamageType.Magical,
                ["inv_titan_solar"] = SkillDamageType.Magical,
                ["inv_colossus_earth"] = SkillDamageType.Magical,
                ["psi_drain"] = SkillDamageType.Magical,
                ["sol_supernova_eterna"] = SkillDamageType.Magical,
                ["leg_cld_meteorain"] = SkillDamageType.Magical,
                ["lan_thrust"] = SkillDamageType.Physical,
                ["suc_rush"] = SkillDamageType.Physical,
                ["ati_recoil_vault"] = SkillDamageType.Physical,
                ["mon_aura"] = SkillDamageType.Physical,
                ["anu_lamina_astral"] = SkillDamageType.Mixed,
                ["lan_meteor_lance"] = SkillDamageType.Mixed,
                ["esp_shadow_step"] = SkillDamageType.Mixed,
                ["cav_rupt"] = SkillDamageType.Mixed,
                ["nuc_omni_strike"] = SkillDamageType.Mixed,
                ["suc_last_stand"] = SkillDamageType.Mixed,
            };

        private static readonly Regex NonDamagePhrases = new Regex(
            @"(-?\d+%\s*(de\s*)?dano\s*(recebido|sofrido)|dano\s*(recebido|sofrido)|dano\s*f[ií]sico\s*\)|dano\s*m[aá]gico\s*\)|reduz[a-z]*\s*\d+%\s*(do\s*)?dano)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex DamageWords = new Regex(
            @"(dano|golpe|corte|ataque|disparo|tiro|impacto|explos|feixe|raio\b|meteor|bombardeio|erup|estilha|l[aâ]mina|soco|investida|esmag|cadeia|ricocheteia|proj[eé]til|chuva|nova\b|onda\b|lan[cç]a|arremess|devasta|castiga|rasga|arranca|garras|palma|saraivada|buraco negro|colapso|desintegra|nuvem|maremoto|fratura|pilares|supernova|descarga|combo)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex PhysicalWords = new Regex(
            @"(corte|cortes|cortante|l[aâ]mina|golpe|soco|socos|punho|palma|tiro|disparo|estilha|investida|esmag|garras|flecha|estocada|espada|combo|f[ií]sico|perfurante|arremesso)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex MagicWords = new Regex(
            @"(m[aá]gic|magia|c[oó]smic|solar|luz\b|fogo|plasma|raio\b|el[eé]tric|gelo|crio|sombri|vazio|abism|temporal|buraco negro|meteor|psíquic|psiquic|\b[eé]ter|gravit|feixe|radia[cç]|t[oó]xic|veneno|[aá]cid|magma|vulc[aâ]n|oce[aâ]n|tect[oô]n|estelar|f[oó]ton|fótons|chi\b|relâmpago|relampago|nova\b)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex HealWords = new Regex(
            @"(restaur|\bcura\b|curativ|revive|reanim|ressusc|regenera|nanoregenera|suturas?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex ExplicitDamage = new Regex(
            @"(dano|golpe|corte|disparo|explos|ataque)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex SupportOpeners = new Regex(
            @"^\s*(concede|aplica|ativa|remove|cria|grava|adianta|rebobina|gera|eleva|abre uma|sela|transforma|rouba|arranca item|desaparece|projeta uma aura|canaliza|invoca)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Texto que indica que a skill causa dano (ignora "−33% dano recebido" etc.).</summary>
        public static bool TextDealsDamage(string description)
        {
            if (string.IsNullOrEmpty(description)) return false;
            string cleaned = NonDamagePhrases.Replace(description, " ");
            if (Regex.IsMatch(cleaned, @"\bdano\b", RegexOptions.IgnoreCase)) return true;
            if (SupportOpeners.IsMatch(cleaned)) return false;
            return DamageWords.IsMatch(cleaned);
        }

        /// <summary>
        /// Classifica a skill: 1) exceção manual; 2) passiva/cura/suporte; 3) dado do catálogo (flag mágica + elemento);
        /// 4) texto (palavras de arma x palavras arcanas). O combate no mundo usa ATK para elemento Físico e o maior entre
        /// ATK/MAG para qualquer elemento — por isso elemento Físico nunca vira Mágico/Misto.
        /// </summary>
        public static SkillDamageType Classify(
            string skillId, ElementType element, bool isPassive, bool isHeal, bool isBuff,
            bool? catalogIsMagical, string titlePt, string descriptionPt)
        {
            if (!string.IsNullOrEmpty(skillId) && Overrides.TryGetValue(skillId, out var forced)) return forced;

            string desc = descriptionPt ?? "";
            bool textHeal = HealWords.IsMatch(desc);
            bool hasDamage = string.IsNullOrEmpty(desc) ? !isHeal && !isBuff && !isPassive : TextDealsDamage(desc);
            if (isPassive) return SkillDamageType.Support;
            if ((isHeal || textHeal) && !ExplicitDamage.IsMatch(NonDamagePhrases.Replace(desc, " "))) return SkillDamageType.Heal;
            if (!hasDamage) return SkillDamageType.Support;

            if (element == ElementType.Physical) return SkillDamageType.Physical;

            string head = (titlePt ?? "") + " " + (descriptionPt ?? "");
            bool phys = PhysicalWords.IsMatch(head);
            bool mag = MagicWords.IsMatch(head);
            if (catalogIsMagical == true) return phys && IsWeaponStrike(titlePt, descriptionPt) ? SkillDamageType.Mixed : SkillDamageType.Magical;
            if (catalogIsMagical == false) return SkillDamageType.Mixed;
            if (phys && IsWeaponStrike(titlePt, descriptionPt)) return SkillDamageType.Mixed;
            return mag || !phys ? SkillDamageType.Magical : SkillDamageType.Mixed;
        }

        private static readonly Regex WeaponStrikeWords = new Regex(
            @"(corte|cortes|cortante|l[aâ]mina|soco|socos|punho|garras|estocada|espada|investida|estilha|tiro\b|disparo)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Golpe de arma/corpo (corte, lâmina, garras...) no título ou na 1ª frase da descrição.</summary>
        private static bool IsWeaponStrike(string titlePt, string descriptionPt)
        {
            string first = descriptionPt ?? "";
            int dot = first.IndexOfAny(new[] { '.', ':' });
            if (dot > 0) first = first.Substring(0, dot);
            return WeaponStrikeWords.IsMatch(titlePt ?? "") || WeaponStrikeWords.IsMatch(first);
        }

        /// <summary>
        /// Tipo usado pelos números flutuantes quando só se conhece o elemento/skill do golpe:
        /// skill conhecida usa o tipo da árvore; golpe sem skill é Físico (elemento Físico) ou Mágico.
        /// </summary>
        public static SkillDamageType ResolveForHit(string skillId, ElementType element, bool forceMagicStat = false)
        {
            if (!string.IsNullOrEmpty(skillId))
            {
                var node = SkillTreeSystem.GetNode(skillId);
                if (node != null && node.DamageType.DealsDamage()) return node.DamageType;
            }
            if (forceMagicStat) return element == ElementType.Physical ? SkillDamageType.Mixed : SkillDamageType.Magical;
            return element == ElementType.Physical ? SkillDamageType.Physical : SkillDamageType.Magical;
        }

        // ---------------------------------------------------------------- dano base (mesma conta do combate no mundo)

        /// <summary>
        /// Dano base de UM lançamento no nível <paramref name="rank"/>: ATK/MAG do herói (mesma escolha de atributo do combate),
        /// poder de combate da skill x multiplicador de nível, alvo de mesmo nível, DEF 0, sem crítico/flanco/altura.
        /// </summary>
        public static int PreviewBaseDamage(CombatUnitState unit, string skillId, ElementType element, int rank)
        {
            if (unit == null) return 0;
            float power = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(skillId)
                          * SkillTreeSystem.GetRankPowerMultiplier(Math.Max(1, rank))
                          * (unit.IsSkillTranscended(skillId) ? SkillAscensionConstants.LegendaryPowerMultiplier : 1.0f);
            int offense = WeaponBasicAttackDynamics.ResolveOffenseStat(unit, element);
            int lv = Math.Max(1, unit.Level);
            return CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(lv, lv, offense, 0, false, 1f, power);
        }

        /// <summary>Texto "Dano base: 124" / "Cura" / "Suporte" para o chip do painel (valor já formatado).</summary>
        public static string DamageValueText(SkillDamageType type, int baseDamage)
        {
            return type.DealsDamage() ? baseDamage.ToString(System.Globalization.CultureInfo.InvariantCulture) : LabelPt(type);
        }
    }
}
