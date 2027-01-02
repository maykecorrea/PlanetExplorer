using System;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Resumo numérico em tempo real de TODOS os efeitos passivos de equipamentos no combate:
    /// - 36 Armaduras por Classe de Peso (Heavy / Medium / Light · Tiers 1 a 6, cada uma com habilidade única real)
    /// - 30 Anéis de Tier (Anéis de Proteção Elem/Debuff + Anéis de Atributo com Attack Speed %)
    /// - 1.212 Colares de Skills (T1 +8% .. T6 +70% potência + -15% custo de MP na T6!)
    /// </summary>
    public sealed class GearPassiveSummary
    {
        public float PhysicalDamageTakenMult = 1.0f;
        public float AllDamageTakenMult = 1.0f;
        public float PhysicalDamageBonusPercent;
        public float MagicalDamageBonusPercent;
        public float CritDamageBonusPercent;
        public float BackFlankDamageBonusPercent;
        public float ExecuteBelow50HpBonusPercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float ReflectMeleePercent;
        public float ReflectAllPercent;
        public int FlatHpRegenPerRound;
        public float PercentHpRegenPerRound;
        public float PercentMpRegenPerRound;
        public float BonusAttackSpeedPercent;
        public float AllElementalResistPercent;
        public float DebuffResistPercent;
        public float MpCostDiscountPercent;
        public float DoubleActionEchoChance;
        public float KnockbackBonusMeters;
        public float FireDamageBonusPercent;    // Cristal da Chama Solar
        public float CooldownReductionPercent;  // Cristal do Passado / Pets / Sets
        public float HealingBonusPercent;       // Cristal da Vida / Pets
        public float BonusDropRatePercent;      // Passivas utilitárias de Pets
        public float BonusXpPercent;            // Passivas utilitárias de Pets
        public float BonusGoldPercent;          // Passivas utilitárias de Pets
        public float BonusMoveSpeedPercent;     // Passivas utilitárias de Pets
        public bool StartsWithShield;
        public bool StartsWithProtect;
        public bool StartsWithShell;
        public bool StartsWithReraise;
        public bool StartsWithHaste;
        public bool ImmuneKnockback;
        public bool ImmunePetrifyOrDoom;
        public bool ImmuneSlowOrStop;
        public bool ConvertDefToOffense25Pct;
    }

    public static class GearPassiveEffectsEngine
    {
        public static GearPassiveSummary Evaluate(CombatUnitState unit)
        {
            if (unit == null) return new GearPassiveSummary();
            float hpPct = unit.MaxHp > 0 ? (float)unit.CurrentHp / unit.MaxHp : 1f;
            var s = Evaluate(
                unit.EquippedArmorId,
                hpPct,
                unit.EquippedAttackSpeedBonusPercent,
                unit.EquippedAllElementalResistBonusPercent,
                unit.EquippedDebuffResistPercent);
            // Cristais do Destino engastados na Espada do Destino (modificadores concretos de combate)
            DestinyCrystalGems.ApplyTo(s, DestinyCrystalGems.EvaluateActive(unit));
            // Bônus de Conjuntos de Armadura ativos (2p / 3p / 5p)
            ArmorSetEvaluator.ApplyToGearPassives(unit, s);
            // Bônus da Matriz Astral de Passivas do Personagem (equilibrados com tetos rígidos)
            AstralPassiveEvaluator.ApplyToGearPassives(unit, s);
            // Passivas únicas dos 64 Pets Companheiros (4 iniciais + 60 T1..T6)
            PetPassiveEffectsSystem.ApplyToGearPassives(unit, s);
            // Passivas unicas das armas lendarias e unicas equipadas (wpn_leg_* e boss_lamina_carapaca_colosso)
            UniqueWeaponPassiveEffects.ApplyToGearPassives(unit.EquippedWeaponId, s);
            return s;
        }

        /// <summary>
        /// Overload compartilhado pelos 2 motores (TacticalCombatEngine e RealTimeTacticalCombatEngine / Arena 360°),
        /// garantindo 100% de paridade nas 36 Armaduras (T1..T6), 30 Anéis e Colares T6.
        /// </summary>
        public static GearPassiveSummary Evaluate(
            string equippedArmorId,
            float hpPct,
            float ringAttackSpeedBonusPercent,
            float ringAllElementalResistPercent,
            float ringDebuffResistPercent)
        {
            var s = new GearPassiveSummary();

            // 1. Anéis de Proteção + Anéis de Atributo (Anel 1 + Anel 2 acumulam!)
            s.BonusAttackSpeedPercent = Math.Max(0f, ringAttackSpeedBonusPercent);
            s.AllElementalResistPercent = Math.Max(0f, ringAllElementalResistPercent);
            s.DebuffResistPercent = Math.Max(0f, ringDebuffResistPercent);

            // 2. Passiva Única da Armadura Equipada (todas as 36 armaduras de T1 a T6!)
            string armorId = (equippedArmorId ?? "").Trim().ToLowerInvariant();

            switch (armorId)
            {
                // ===== TIER 1 (NORMAL) =====
                case "eq_t1_hv_bastiao":
                    if (hpPct > 0.60f) s.PhysicalDamageTakenMult *= 0.95f;
                    break;
                case "eq_t1_hv_titaneo":
                    s.FlatHpRegenPerRound += 4;
                    break;
                case "eq_t1_md_explorador":
                    s.PhysicalDamageBonusPercent += 0.04f;
                    s.MagicalDamageBonusPercent += 0.04f;
                    s.AllDamageTakenMult *= 0.96f;
                    break;
                case "eq_t1_md_sentinela":
                    s.BonusAttackSpeedPercent += 0.05f;
                    break;
                case "eq_t1_lt_espectro":
                    s.CritDamageBonusPercent += 0.06f;
                    s.BonusAttackSpeedPercent += 0.03f;
                    break;
                case "eq_t1_lt_arcano":
                    s.MagicalDamageBonusPercent += 0.06f;
                    break;

                // ===== TIER 2 (RARO) =====
                case "eq_t2_hv_colosso":
                    s.PhysicalDamageTakenMult *= 0.91f;
                    break;
                case "eq_t2_hv_aegis":
                    s.FlatHpRegenPerRound += 12;
                    s.DebuffResistPercent = Math.Min(0.95f, s.DebuffResistPercent + 0.08f);
                    break;
                case "eq_t2_md_vanguarda":
                    s.PhysicalDamageBonusPercent += 0.08f;
                    s.MagicalDamageBonusPercent += 0.08f;
                    break;
                case "eq_t2_md_cronos":
                    s.BonusAttackSpeedPercent += 0.08f;
                    break;
                case "eq_t2_lt_falcao":
                    s.BackFlankDamageBonusPercent += 0.12f;
                    break;
                case "eq_t2_lt_plasma":
                    s.MagicalDamageBonusPercent += 0.12f;
                    break;

                // ===== TIER 3 (ÉPICO) =====
                case "eq_t3_hv_fortaleza":
                    s.StartsWithShield = true;
                    break;
                case "eq_t3_hv_basalto":
                    s.ReflectMeleePercent += 0.10f;
                    break;
                case "eq_t3_md_arconte":
                    s.PhysicalDamageBonusPercent += 0.12f;
                    s.MagicalDamageBonusPercent += 0.12f;
                    s.AllDamageTakenMult *= 0.90f;
                    break;
                case "eq_t3_md_horizonte":
                    s.AllElementalResistPercent = Math.Min(0.85f, s.AllElementalResistPercent + 0.15f);
                    break;
                case "eq_t3_lt_lamina_luz":
                    s.CritDamageBonusPercent += 0.16f;
                    break;
                case "eq_t3_lt_nebulosa":
                    s.MagicalDamageBonusPercent += 0.18f;
                    s.PercentMpRegenPerRound += 0.04f;
                    break;

                // ===== TIER 4 (LENDÁRIO) =====
                case "eq_t4_hv_tita_solar":
                    s.AllDamageTakenMult *= 0.86f;
                    s.ImmuneKnockback = true;
                    break;
                case "eq_t4_hv_santuario":
                    s.AllDamageTakenMult *= 0.88f;
                    s.PercentHpRegenPerRound += 0.02f;
                    break;
                case "eq_t4_md_constelacao":
                    s.PhysicalDamageBonusPercent += 0.15f;
                    s.MagicalDamageBonusPercent += 0.15f;
                    s.AllDamageTakenMult *= 0.88f;
                    break;
                case "eq_t4_md_equilibrio":
                    s.BonusAttackSpeedPercent += 0.12f;
                    break;
                case "eq_t4_lt_eclipse":
                    s.ExecuteBelow50HpBonusPercent += 0.24f;
                    break;
                case "eq_t4_lt_supernova":
                    s.MagicalDamageBonusPercent += 0.26f;
                    s.BonusAttackSpeedPercent += 0.10f;
                    break;

                // ===== TIER 5 (ULTRA LENDÁRIO) =====
                case "eq_t5_hv_leviata":
                    s.AllDamageTakenMult *= 0.80f;
                    s.ImmunePetrifyOrDoom = true;
                    break;
                case "eq_t5_hv_monolito":
                    s.PercentHpRegenPerRound += 0.05f;
                    s.ReflectAllPercent += 0.20f;
                    break;
                case "eq_t5_md_infinito":
                    s.PhysicalDamageBonusPercent += 0.20f;
                    s.MagicalDamageBonusPercent += 0.20f;
                    s.AllDamageTakenMult *= 0.85f;
                    break;
                case "eq_t5_md_espiral":
                    s.DoubleActionEchoChance += 0.18f;
                    break;
                case "eq_t5_lt_taquion":
                    s.DefPenetrationPercent += 0.30f;
                    s.CritDamageBonusPercent += 0.32f;
                    s.KnockbackBonusMeters += 1.2f;
                    break;
                case "eq_t5_lt_vazio_puro":
                    s.MagicalDamageBonusPercent += 0.36f;
                    s.MDefPenetrationPercent += 0.30f;
                    break;

                // ===== TIER 6 (ÚNICO) =====
                case "eq_t6_hv_deus_muralha":
                    s.StartsWithProtect = true;
                    s.StartsWithShell = true;
                    s.StartsWithReraise = true;
                    s.AllDamageTakenMult *= 0.75f;
                    s.ImmuneKnockback = true;
                    s.ImmunePetrifyOrDoom = true;
                    break;
                case "eq_t6_hv_coracao_anu":
                    s.ConvertDefToOffense25Pct = true;
                    s.PercentHpRegenPerRound += 0.06f;
                    break;
                case "eq_t6_md_borboleta":
                    s.PhysicalDamageBonusPercent += 0.25f;
                    s.MagicalDamageBonusPercent += 0.25f;
                    s.AllDamageTakenMult *= 0.78f;
                    s.BonusAttackSpeedPercent += 0.20f;
                    s.StartsWithHaste = true;
                    s.ImmuneSlowOrStop = true;
                    break;
                case "eq_t6_md_soberano":
                    s.PhysicalDamageBonusPercent += 0.35f;
                    s.MagicalDamageBonusPercent += 0.35f;
                    s.PercentHpRegenPerRound += 0.05f;
                    s.PercentMpRegenPerRound += 0.05f;
                    break;
                case "eq_t6_lt_luz_zero":
                    s.PhysicalDamageBonusPercent += 0.45f;
                    s.CritDamageBonusPercent += 0.45f;
                    break;
                case "eq_t6_lt_oraculo_sup":
                    s.MagicalDamageBonusPercent += 0.50f;
                    s.MpCostDiscountPercent += 0.30f;
                    s.DoubleActionEchoChance += 0.20f;
                    break;
            }

            return s;
        }

        public static int ComputeEffectiveSkillMpCost(CombatUnitState caster, string skillId, int baseMpCost)
        {
            if (caster == null || baseMpCost <= 0) return baseMpCost;
            return ComputeEffectiveSkillMpCost(Evaluate(caster), caster.EquippedNecklaceId, skillId, baseMpCost);
        }

        public static int ComputeEffectiveSkillMpCost(GearPassiveSummary gear, string equippedNecklaceId, string skillId, int baseMpCost)
        {
            if (baseMpCost <= 0) return baseMpCost;
            float discount = gear != null ? gear.MpCostDiscountPercent : 0f;

            // Colar de Skill Tier 6 (Único): concede -15% custo de MP na habilidade alvo!
            if (!string.IsNullOrEmpty(equippedNecklaceId) && !string.IsNullOrEmpty(skillId))
            {
                var neck = ItemCatalog.Get(equippedNecklaceId);
                if (neck != null
                    && neck.RarityTier >= EquipmentRarityTier.Unique
                    && string.Equals(neck.BoostedSkillId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    discount += 0.15f;
                }
            }

            float mult = Math.Max(0.25f, 1.0f - discount);
            return Math.Max(1, (int)Math.Round(baseMpCost * mult));
        }

        public static bool IsStatusBlockedByGear(CombatUnitState target, StatusEffectType status, Random rng)
        {
            if (target == null || !PotionBuffSystem.IsDebuff(status)) return false;
            return IsStatusBlockedByGear(Evaluate(target), status, rng);
        }

        public static bool IsStatusBlockedByGear(GearPassiveSummary gear, StatusEffectType status, Random rng)
        {
            if (gear == null || !PotionBuffSystem.IsDebuff(status)) return false;

            if (gear.ImmunePetrifyOrDoom && (status == StatusEffectType.Petrify || status == StatusEffectType.Doom))
                return true;
            if (gear.ImmuneSlowOrStop && (status == StatusEffectType.Slow || status == StatusEffectType.Stop))
                return true;

            if (gear.DebuffResistPercent > 0.001f && rng != null)
            {
                if (rng.NextDouble() < gear.DebuffResistPercent)
                    return true;
            }
            return false;
        }
    }
}
