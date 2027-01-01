using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Identificador e descrição numérica de cada passiva única de Pet (4 iniciais + 61 T1..T6 = 65 pets).
    /// Aplicadas automaticamente via <see cref="GearPassiveEffectsEngine.Evaluate(CombatUnitState)"/>
    /// e <see cref="RealTimeTacticalCombatEngine.EvaluateCombatantGear"/> com tetos globais seguros.
    /// </summary>
    public sealed class PetPassiveDefinition
    {
        public string PetId;
        public string PassiveId;
        public string NamePt;
        public string DescriptionPt;

        public float PhysicalDamageTakenReduction; // 0..0.35 (multiplica PhysicalDamageTakenMult por 1-x)
        public float AllDamageTakenReduction;      // 0..0.30 (multiplica AllDamageTakenMult por 1-x)
        public float PhysicalDamageBonusPercent;
        public float MagicalDamageBonusPercent;
        public float CritDamageBonusPercent;
        public float BackFlankDamageBonusPercent;
        public float ExecuteBelow50HpBonusPercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float ReflectMeleePercent;
        public float ReflectAllPercent;
        public float PercentHpRegenPerRound;
        public float PercentMpRegenPerRound;
        public float BonusAttackSpeedPercent;
        public float AllElementalResistPercent;
        public float DebuffResistPercent;
        public float MpCostDiscountPercent;
        public float DoubleActionEchoChance;
        public float FireDamageBonusPercent;
        public float CooldownReductionPercent;
        public float HealingBonusPercent;
        public float BonusDropRatePercent;
        public float BonusXpPercent;
        public float BonusGoldPercent;
        public float BonusMoveSpeedPercent;
        public bool StartsWithShield;
        public bool StartsWithProtect;
        public bool StartsWithShell;
        public bool StartsWithReraise;
        public bool StartsWithHaste;
        public bool ImmuneKnockback;
        public bool ImmunePetrifyOrDoom;
        public bool ImmuneSlowOrStop;
    }

    public static class PetPassiveEffectsSystem
    {
        public const float MaxDamageTakenMultFloor = 0.40f;
        public const float MaxCdr = 0.55f;
        public const float MaxMpDiscount = 0.60f;
        public const float MaxElementalResist = 0.85f;
        public const float MaxDebuffResist = 0.95f;
        public const float MaxPenetration = 0.75f;
        public const float MaxAttackSpeedBonus = 0.85f;
        public const float MaxDropRateBonus = 0.50f;
        public const float MaxXpBonus = 0.50f;
        public const float MaxGoldBonus = 0.50f;
        public const float MaxMoveSpeedBonus = 0.30f;

        private static readonly Dictionary<string, PetPassiveDefinition> ByPetId =
            new Dictionary<string, PetPassiveDefinition>(StringComparer.OrdinalIgnoreCase);

        static PetPassiveEffectsSystem()
        {
            RegisterAllPassives();
        }

        public static IReadOnlyCollection<PetPassiveDefinition> All => ByPetId.Values;

        public static int Count => ByPetId.Count;

        public static PetPassiveDefinition GetForPet(string petId)
        {
            if (string.IsNullOrWhiteSpace(petId)) return null;
            ByPetId.TryGetValue(petId.Trim(), out var def);
            return def;
        }

        public static void ApplyToGearPassives(CombatUnitState unit, GearPassiveSummary s)
        {
            if (unit == null || s == null) return;
            ApplyToGearPassives(unit.EquippedPetId, s);
        }

        public static void ApplyToGearPassives(string equippedPetId, GearPassiveSummary s)
        {
            if (s == null || string.IsNullOrWhiteSpace(equippedPetId)) return;
            var p = GetForPet(equippedPetId);
            if (p == null) return;

            if (p.PhysicalDamageTakenReduction > 0f)
                s.PhysicalDamageTakenMult = Math.Max(MaxDamageTakenMultFloor, s.PhysicalDamageTakenMult * (1f - Math.Min(0.40f, p.PhysicalDamageTakenReduction)));
            if (p.AllDamageTakenReduction > 0f)
                s.AllDamageTakenMult = Math.Max(MaxDamageTakenMultFloor, s.AllDamageTakenMult * (1f - Math.Min(0.35f, p.AllDamageTakenReduction)));

            s.PhysicalDamageBonusPercent += p.PhysicalDamageBonusPercent;
            s.MagicalDamageBonusPercent += p.MagicalDamageBonusPercent;
            s.CritDamageBonusPercent += p.CritDamageBonusPercent;
            s.BackFlankDamageBonusPercent += p.BackFlankDamageBonusPercent;
            s.ExecuteBelow50HpBonusPercent += p.ExecuteBelow50HpBonusPercent;
            s.DefPenetrationPercent = Math.Min(MaxPenetration, s.DefPenetrationPercent + p.DefPenetrationPercent);
            s.MDefPenetrationPercent = Math.Min(MaxPenetration, s.MDefPenetrationPercent + p.MDefPenetrationPercent);
            s.ReflectMeleePercent += p.ReflectMeleePercent;
            s.ReflectAllPercent += p.ReflectAllPercent;
            s.PercentHpRegenPerRound += p.PercentHpRegenPerRound;
            s.PercentMpRegenPerRound += p.PercentMpRegenPerRound;
            s.BonusAttackSpeedPercent = Math.Min(MaxAttackSpeedBonus, s.BonusAttackSpeedPercent + p.BonusAttackSpeedPercent);
            s.AllElementalResistPercent = Math.Min(MaxElementalResist, s.AllElementalResistPercent + p.AllElementalResistPercent);
            s.DebuffResistPercent = Math.Min(MaxDebuffResist, s.DebuffResistPercent + p.DebuffResistPercent);
            s.MpCostDiscountPercent = Math.Min(MaxMpDiscount, s.MpCostDiscountPercent + p.MpCostDiscountPercent);
            s.DoubleActionEchoChance = Math.Min(0.55f, s.DoubleActionEchoChance + p.DoubleActionEchoChance);
            s.FireDamageBonusPercent += p.FireDamageBonusPercent;
            s.CooldownReductionPercent = Math.Min(MaxCdr, s.CooldownReductionPercent + p.CooldownReductionPercent);
            s.HealingBonusPercent += p.HealingBonusPercent;
            s.BonusDropRatePercent = Math.Min(MaxDropRateBonus, s.BonusDropRatePercent + p.BonusDropRatePercent);
            s.BonusXpPercent = Math.Min(MaxXpBonus, s.BonusXpPercent + p.BonusXpPercent);
            s.BonusGoldPercent = Math.Min(MaxGoldBonus, s.BonusGoldPercent + p.BonusGoldPercent);
            s.BonusMoveSpeedPercent = Math.Min(MaxMoveSpeedBonus, s.BonusMoveSpeedPercent + p.BonusMoveSpeedPercent);

            if (p.StartsWithShield) s.StartsWithShield = true;
            if (p.StartsWithProtect) s.StartsWithProtect = true;
            if (p.StartsWithShell) s.StartsWithShell = true;
            if (p.StartsWithReraise) s.StartsWithReraise = true;
            if (p.StartsWithHaste) s.StartsWithHaste = true;
            if (p.ImmuneKnockback) s.ImmuneKnockback = true;
            if (p.ImmunePetrifyOrDoom) s.ImmunePetrifyOrDoom = true;
            if (p.ImmuneSlowOrStop) s.ImmuneSlowOrStop = true;
        }

        public static float GetPetCooldownReduction(string equippedPetId)
        {
            var p = GetForPet(equippedPetId);
            return p != null ? Math.Max(0f, Math.Min(MaxCdr, p.CooldownReductionPercent)) : 0f;
        }

        public static float GetPetHealingBonus(string equippedPetId)
        {
            var p = GetForPet(equippedPetId);
            return p != null ? Math.Max(0f, p.HealingBonusPercent) : 0f;
        }

        private static void Reg(PetPassiveDefinition def)
        {
            if (def == null || string.IsNullOrEmpty(def.PetId)) return;
            ByPetId[def.PetId] = def;
        }

        private static void RegisterAllPassives()
        {
            // ===== 4 PETS INICIAIS (Micro-passivas sem alterar os status originais) =====
            Reg(new PetPassiveDefinition { PetId = "pet_partoralemao", PassiveId = "pp_starter_guardiao_fiel", NamePt = "Guardião Fiel", DescriptionPt = "+3% Dano Físico e -2% Dano Físico recebido.", PhysicalDamageBonusPercent = 0.03f, PhysicalDamageTakenReduction = 0.02f });
            Reg(new PetPassiveDefinition { PetId = "pet_pug", PassiveId = "pp_starter_farejo_estelar", NamePt = "Farejo Estelar", DescriptionPt = "+3% Dano Mágico e -3% custo de MP.", MagicalDamageBonusPercent = 0.03f, MpCostDiscountPercent = 0.03f });
            Reg(new PetPassiveDefinition { PetId = "pet_roundrover", PassiveId = "pp_starter_bussola_blindada", NamePt = "Bússola Blindada", DescriptionPt = "+4% Res. Elemental e +3% Res. Debuff.", AllElementalResistPercent = 0.04f, DebuffResistPercent = 0.03f });
            Reg(new PetPassiveDefinition { PetId = "pet_spacesgip", PassiveId = "pp_starter_impulso_orbital", NamePt = "Impulso Orbital", DescriptionPt = "+3% Velocidade de Ataque e +3% Dano Crítico.", BonusAttackSpeedPercent = 0.03f, CritDamageBonusPercent = 0.03f });

            // ===== TIER 1 · NORMAL (10 novos) =====
            Reg(new PetPassiveDefinition { PetId = "pet_t1_besouro_bit", PassiveId = "pp_t1_besouro_bit", NamePt = "Pulso Binário", DescriptionPt = "+3% Vel. Ataque e +2% Perfuração DEF.", BonusAttackSpeedPercent = 0.03f, DefPenetrationPercent = 0.02f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_boia_neblina", PassiveId = "pp_t1_boia_neblina", NamePt = "Véu de Neblina", DescriptionPt = "+4% Res. Elemental e +2% Cura.", AllElementalResistPercent = 0.04f, HealingBonusPercent = 0.02f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_casulo_brasa", PassiveId = "pp_t1_casulo_brasa", NamePt = "Centelha de Brasa", DescriptionPt = "+5% Dano de Fogo.", FireDamageBonusPercent = 0.05f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_coruja_polen", PassiveId = "pp_t1_coruja_polen", NamePt = "Pólen Revigorante", DescriptionPt = "+4% Eficiência de Cura e +3% XP.", HealingBonusPercent = 0.04f, BonusXpPercent = 0.03f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_gecko_lanterna", PassiveId = "pp_t1_gecko_lanterna", NamePt = "Chama-Guia", DescriptionPt = "+4% Ouro e +2% Dano de Fogo.", BonusGoldPercent = 0.04f, FireDamageBonusPercent = 0.02f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_lebre_sucata", PassiveId = "pp_t1_lebre_sucata", NamePt = "Salto de Sucata", DescriptionPt = "+4% Vel. Movimento e +3% Drop.", BonusMoveSpeedPercent = 0.04f, BonusDropRatePercent = 0.03f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_mola_orvalho", PassiveId = "pp_t1_mola_orvalho", NamePt = "Gota Serena", DescriptionPt = "+3% Cura e -3% custo de MP.", HealingBonusPercent = 0.03f, MpCostDiscountPercent = 0.03f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_siri_salino", PassiveId = "pp_t1_siri_salino", NamePt = "Pinça Salina", DescriptionPt = "+3% Dano Físico e +3% Reflexão corpo a corpo.", PhysicalDamageBonusPercent = 0.03f, ReflectMeleePercent = 0.03f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_sonda_bussola", PassiveId = "pp_t1_sonda_bussola", NamePt = "Radar Inicial", DescriptionPt = "+4% XP e +2% Recarga (CDR).", BonusXpPercent = 0.04f, CooldownReductionPercent = 0.02f });
            Reg(new PetPassiveDefinition { PetId = "pet_t1_tatu_ferrugem", PassiveId = "pp_t1_tatu_ferrugem", NamePt = "Couraça Oxidada", DescriptionPt = "-4% Dano Físico recebido.", PhysicalDamageTakenReduction = 0.04f });

            // ===== TIER 2 · RARO (10 novos) =====
            Reg(new PetPassiveDefinition { PetId = "pet_t2_drone_gaivota", PassiveId = "pp_t2_drone_gaivota", NamePt = "Asa de Varredura", DescriptionPt = "+5% Vel. Ataque e +4% Vel. Movimento.", BonusAttackSpeedPercent = 0.05f, BonusMoveSpeedPercent = 0.04f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_mariposa_fosforo", PassiveId = "pp_t2_mariposa_fosforo", NamePt = "Pó Fosforescente", DescriptionPt = "+6% Dano Mágico e +4% Perfuração MDEF.", MagicalDamageBonusPercent = 0.06f, MDefPenetrationPercent = 0.04f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_mula_cofre", PassiveId = "pp_t2_mula_cofre", NamePt = "Carga Dourada", DescriptionPt = "+8% Ouro e +6% Taxa de Drop.", BonusGoldPercent = 0.08f, BonusDropRatePercent = 0.06f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_pangolim_cobre", PassiveId = "pp_t2_pangolim_cobre", NamePt = "Escama de Cobre", DescriptionPt = "-6% Dano Físico recebido e +5% Reflexão corpo a corpo.", PhysicalDamageTakenReduction = 0.06f, ReflectMeleePercent = 0.05f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_polvo_ampola", PassiveId = "pp_t2_polvo_ampola", NamePt = "Ampola Alquímica", DescriptionPt = "+7% Cura e +4% Res. Debuff.", HealingBonusPercent = 0.07f, DebuffResistPercent = 0.04f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_quelonio_coral", PassiveId = "pp_t2_quelonio_coral", NamePt = "Casco de Recife", DescriptionPt = "-5% todo Dano recebido e +5% Res. Elemental.", AllDamageTakenReduction = 0.05f, AllElementalResistPercent = 0.05f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_raposa_espelho", PassiveId = "pp_t2_raposa_espelho", NamePt = "Miragem Ágil", DescriptionPt = "+8% Dano Flanco/Costas e +4% Dano Crítico.", BackFlankDamageBonusPercent = 0.08f, CritDamageBonusPercent = 0.04f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_rato_volt", PassiveId = "pp_t2_rato_volt", NamePt = "Descarga Rápida", DescriptionPt = "+5% Vel. Ataque e +4% Recarga (CDR).", BonusAttackSpeedPercent = 0.05f, CooldownReductionPercent = 0.04f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_rover_balista", PassiveId = "pp_t2_rover_balista", NamePt = "Mira Balística", DescriptionPt = "+6% Dano Físico e +5% Perfuração DEF.", PhysicalDamageBonusPercent = 0.06f, DefPenetrationPercent = 0.05f });
            Reg(new PetPassiveDefinition { PetId = "pet_t2_vespa_prisma", PassiveId = "pp_t2_vespa_prisma", NamePt = "Ferrão Prismático", DescriptionPt = "+7% Dano Crítico e +4% Executar (<50% HP).", CritDamageBonusPercent = 0.07f, ExecuteBelow50HpBonusPercent = 0.04f });

            // ===== TIER 3 · ÉPICO (10 novos) =====
            Reg(new PetPassiveDefinition { PetId = "pet_t3_caca_valquiria", PassiveId = "pp_t3_caca_valquiria", NamePt = "Interceptação Estelar", DescriptionPt = "+9% Dano Físico e +6% Vel. Ataque.", PhysicalDamageBonusPercent = 0.09f, BonusAttackSpeedPercent = 0.06f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_escorpiao_ambar", PassiveId = "pp_t3_escorpiao_ambar", NamePt = "Ferrão de Âmbar", DescriptionPt = "+10% Dano Crítico e +8% Perfuração DEF.", CritDamageBonusPercent = 0.10f, DefPenetrationPercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_golem_basalto", PassiveId = "pp_t3_golem_basalto", NamePt = "Muralha de Basalto", DescriptionPt = "Inicia com Shield, -8% Dano Físico e imune a Knockback.", StartsWithShield = true, PhysicalDamageTakenReduction = 0.08f, ImmuneKnockback = true });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_grifo_latao", PassiveId = "pp_t3_grifo_latao", NamePt = "Garra de Latão", DescriptionPt = "+8% Dano Físico e +8% Dano Flanco/Costas.", PhysicalDamageBonusPercent = 0.08f, BackFlankDamageBonusPercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_lontra_turbina", PassiveId = "pp_t3_lontra_turbina", NamePt = "Jato Hidrodinâmico", DescriptionPt = "+8% Vel. Movimento e +6% Recarga (CDR).", BonusMoveSpeedPercent = 0.08f, CooldownReductionPercent = 0.06f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_louva_vidro", PassiveId = "pp_t3_louva_vidro", NamePt = "Lâmina Vítrea", DescriptionPt = "+10% Executar (<50% HP) e +6% Dano Crítico.", ExecuteBelow50HpBonusPercent = 0.10f, CritDamageBonusPercent = 0.06f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_operaria_astrolabio", PassiveId = "pp_t3_operaria_astrolabio", NamePt = "Engrenagem Astral", DescriptionPt = "+8% Ouro, +10% XP e +5% Drop.", BonusGoldPercent = 0.08f, BonusXpPercent = 0.10f, BonusDropRatePercent = 0.05f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_sino_oraculo", PassiveId = "pp_t3_sino_oraculo", NamePt = "Badalada Oracular", DescriptionPt = "+10% Dano Mágico e -8% custo de MP.", MagicalDamageBonusPercent = 0.10f, MpCostDiscountPercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_tatu_geodo", PassiveId = "pp_t3_tatu_geodo", NamePt = "Aegis Cristalino", DescriptionPt = "+10% Res. Elemental e +8% Reflexão corpo a corpo.", AllElementalResistPercent = 0.10f, ReflectMeleePercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t3_turibulo_vivo", PassiveId = "pp_t3_turibulo_vivo", NamePt = "Incenso Sagrado", DescriptionPt = "+12% Cura e +8% Res. Debuff.", HealingBonusPercent = 0.12f, DebuffResistPercent = 0.08f });

            // ===== TIER 4 · LENDÁRIO (10 novos) =====
            Reg(new PetPassiveDefinition { PetId = "pet_t4_broto_genese", PassiveId = "pp_t4_broto_genese", NamePt = "Semente da Gênese", DescriptionPt = "+16% Cura e +10% Res. Debuff.", HealingBonusPercent = 0.16f, DebuffResistPercent = 0.10f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_cao_cidadela", PassiveId = "pp_t4_cao_cidadela", NamePt = "Sentinela da Cidadela", DescriptionPt = "Inicia com Protect, -10% Dano Físico e +8% Dano de Fogo.", StartsWithProtect = true, PhysicalDamageTakenReduction = 0.10f, FireDamageBonusPercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_enguia_aurora", PassiveId = "pp_t4_enguia_aurora", NamePt = "Corrente de Aurora", DescriptionPt = "+12% Dano Mágico e +8% Recarga (CDR).", MagicalDamageBonusPercent = 0.12f, CooldownReductionPercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_falcao_taquion", PassiveId = "pp_t4_falcao_taquion", NamePt = "Voo Táquion", DescriptionPt = "+10% Vel. Ataque, +10% Vel. Movimento e +8% Dano Flanco.", BonusAttackSpeedPercent = 0.10f, BonusMoveSpeedPercent = 0.10f, BackFlankDamageBonusPercent = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_fenix_postal", PassiveId = "pp_t4_fenix_postal", NamePt = "Chama Mensageira", DescriptionPt = "+12% Dano de Fogo, +12% XP e +10% Ouro.", FireDamageBonusPercent = 0.12f, BonusXpPercent = 0.12f, BonusGoldPercent = 0.10f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_fragata_aegis", PassiveId = "pp_t4_fragata_aegis", NamePt = "Escudo de Esquadra", DescriptionPt = "Inicia com Shield e Shell, -9% todo Dano recebido.", StartsWithShield = true, StartsWithShell = true, AllDamageTakenReduction = 0.09f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_lince_penumbra", PassiveId = "pp_t4_lince_penumbra", NamePt = "Garras do Eclipse", DescriptionPt = "+14% Dano Crítico e +14% Executar (<50% HP).", CritDamageBonusPercent = 0.14f, ExecuteBelow50HpBonusPercent = 0.14f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_nautilus_catedral", PassiveId = "pp_t4_nautilus_catedral", NamePt = "Espiral Sacra", DescriptionPt = "+14% Res. Elemental e -12% custo de MP.", AllElementalResistPercent = 0.14f, MpCostDiscountPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_salamandra_fenda", PassiveId = "pp_t4_salamandra_fenda", NamePt = "Sangue de Fenda", DescriptionPt = "+14% Dano de Fogo e +12% Perfuração DEF.", FireDamageBonusPercent = 0.14f, DefPenetrationPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t4_sextante_miragem", PassiveId = "pp_t4_sextante_miragem", NamePt = "Rumo das Estrelas", DescriptionPt = "+12% Perfuração MDEF, +10% Drop e +6% Eco Duplo.", MDefPenetrationPercent = 0.12f, BonusDropRatePercent = 0.10f, DoubleActionEchoChance = 0.06f });

            // ===== TIER 5 · ULTRA LENDÁRIO (10 novos) =====
            Reg(new PetPassiveDefinition { PetId = "pet_t5_baleote_onix", PassiveId = "pp_t5_baleote_onix", NamePt = "Colosso de Ônix", DescriptionPt = "Inicia com Shield/Protect, -14% Dano Físico e imune a Knockback.", StartsWithShield = true, StartsWithProtect = true, PhysicalDamageTakenReduction = 0.14f, ImmuneKnockback = true });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_calice_alvorada", PassiveId = "pp_t5_calice_alvorada", NamePt = "Néctar da Alvorada", DescriptionPt = "+22% Cura, +14% Res. Debuff e -12% custo de MP.", HealingBonusPercent = 0.22f, DebuffResistPercent = 0.14f, MpCostDiscountPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_cometa_cacador", PassiveId = "pp_t5_cometa_cacador", NamePt = "Rastro de Cometa", DescriptionPt = "+16% Dano Físico, +12% Vel. Ataque e +12% Vel. Movimento.", PhysicalDamageBonusPercent = 0.16f, BonusAttackSpeedPercent = 0.12f, BonusMoveSpeedPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_cria_leviata", PassiveId = "pp_t5_cria_leviata", NamePt = "Maré do Leviatã", DescriptionPt = "+16% Dano Mágico, +16% Perfuração MDEF e +14% Res. Elemental.", MagicalDamageBonusPercent = 0.16f, MDefPenetrationPercent = 0.16f, AllElementalResistPercent = 0.14f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_dread_omega", PassiveId = "pp_t5_dread_omega", NamePt = "Artilharia Ômega", DescriptionPt = "+15% Dano Físico, +15% Perfuração DEF e +8% Eco Duplo.", PhysicalDamageBonusPercent = 0.15f, DefPenetrationPercent = 0.15f, DoubleActionEchoChance = 0.08f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_escolopendra_crono", PassiveId = "pp_t5_escolopendra_crono", NamePt = "Engrenagem Crono", DescriptionPt = "Inicia com Haste, +12% Recarga (CDR) e imune a Slow/Stop.", StartsWithHaste = true, CooldownReductionPercent = 0.12f, ImmuneSlowOrStop = true });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_esfinge_silica", PassiveId = "pp_t5_esfinge_silica", NamePt = "Enigma de Sílica", DescriptionPt = "+16% Ouro, +16% XP, +14% Drop e +10% Res. Debuff.", BonusGoldPercent = 0.16f, BonusXpPercent = 0.16f, BonusDropRatePercent = 0.14f, DebuffResistPercent = 0.10f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_hidra_lotus", PassiveId = "pp_t5_hidra_lotus", NamePt = "Florescência Hidra", DescriptionPt = "+18% Cura, +10% Reflexão Geral e +12% Res. Elemental.", HealingBonusPercent = 0.18f, ReflectAllPercent = 0.10f, AllElementalResistPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_mantis_eclipse", PassiveId = "pp_t5_mantis_eclipse", NamePt = "Ceifa do Eclipse", DescriptionPt = "+20% Dano Crítico, +18% Executar (<50% HP) e +12% Dano Flanco.", CritDamageBonusPercent = 0.20f, ExecuteBelow50HpBonusPercent = 0.18f, BackFlankDamageBonusPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t5_serafim_plasma", PassiveId = "pp_t5_serafim_plasma", NamePt = "Asas de Plasma", DescriptionPt = "+18% Dano Mágico, +14% Dano de Fogo e +12% Dano Crítico.", MagicalDamageBonusPercent = 0.18f, FireDamageBonusPercent = 0.14f, CritDamageBonusPercent = 0.12f });

            // ===== TIER 6 · ÚNICO (11 novos) =====
            Reg(new PetPassiveDefinition { PetId = "pet_t6_borboleta_anu", PassiveId = "pp_t6_borboleta_anu", NamePt = "Soberania da Borboleta", DescriptionPt = "Haste, +18% Dano Fís/Mág, +14% Recarga (CDR) e imune a Slow/Stop.", StartsWithHaste = true, PhysicalDamageBonusPercent = 0.18f, MagicalDamageBonusPercent = 0.18f, CooldownReductionPercent = 0.14f, ImmuneSlowOrStop = true });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_egide_arquiteto", PassiveId = "pp_t6_egide_arquiteto", NamePt = "Égide do Arquiteto", DescriptionPt = "Shield/Protect/Shell, -16% todo Dano e imune a Knockback/Petrify.", StartsWithShield = true, StartsWithProtect = true, StartsWithShell = true, AllDamageTakenReduction = 0.16f, ImmuneKnockback = true, ImmunePetrifyOrDoom = true });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_fenix_relogio", PassiveId = "pp_t6_fenix_relogio", NamePt = "Renascimento Cronal", DescriptionPt = "Inicia com Reraise, +18% Dano de Fogo e +12% Recarga (CDR).", StartsWithReraise = true, FireDamageBonusPercent = 0.18f, CooldownReductionPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_gemeos_polaridade", PassiveId = "pp_t6_gemeos_polaridade", NamePt = "Dupla Polaridade", DescriptionPt = "+14% Eco Duplo, +16% Dano Físico e +16% Dano Mágico.", DoubleActionEchoChance = 0.14f, PhysicalDamageBonusPercent = 0.16f, MagicalDamageBonusPercent = 0.16f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_herdeiro_draconis", PassiveId = "pp_t6_herdeiro_draconis", NamePt = "Sopro Draconis", DescriptionPt = "+22% Dano Mágico, +20% Perfuração DEF/MDEF e +16% Dano de Fogo.", MagicalDamageBonusPercent = 0.22f, DefPenetrationPercent = 0.20f, MDefPenetrationPercent = 0.20f, FireDamageBonusPercent = 0.16f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_kirin_aureo", PassiveId = "pp_t6_kirin_aureo", NamePt = "Graça do Kirin Áureo", DescriptionPt = "+14% Vel. Movimento, +16% Dano Crítico, +18% Cura e -12% todo Dano recebido.", BonusMoveSpeedPercent = 0.14f, CritDamageBonusPercent = 0.16f, HealingBonusPercent = 0.18f, AllDamageTakenReduction = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_lotus_eterno", PassiveId = "pp_t6_lotus_eterno", NamePt = "Lótus Imortal", DescriptionPt = "Inicia com Reraise, +28% Cura, -18% custo de MP e +18% Res. Debuff.", StartsWithReraise = true, HealingBonusPercent = 0.28f, MpCostDiscountPercent = 0.18f, DebuffResistPercent = 0.18f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_olho_astrolabio", PassiveId = "pp_t6_olho_astrolabio", NamePt = "Visão do Astrolábio", DescriptionPt = "+22% Ouro, +22% XP, +20% Drop e +12% Recarga (CDR).", BonusGoldPercent = 0.22f, BonusXpPercent = 0.22f, BonusDropRatePercent = 0.20f, CooldownReductionPercent = 0.12f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_pantera_singular", PassiveId = "pp_t6_pantera_singular", NamePt = "Salto Singular", DescriptionPt = "+26% Dano Crítico, +22% Executar (<50% HP) e +16% Vel. Ataque.", CritDamageBonusPercent = 0.26f, ExecuteBelow50HpBonusPercent = 0.22f, BonusAttackSpeedPercent = 0.16f });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_quelonio_cidadela", PassiveId = "pp_t6_quelonio_cidadela", NamePt = "Fortaleza Ambulante", DescriptionPt = "-18% todo Dano, +15% Reflexão Geral, +20% Res. Elemental e imune Knockback.", AllDamageTakenReduction = 0.18f, ReflectAllPercent = 0.15f, AllElementalResistPercent = 0.20f, ImmuneKnockback = true });
            Reg(new PetPassiveDefinition { PetId = "pet_t6_valquiria_armada", PassiveId = "pp_t6_valquiria_armada", NamePt = "Fúria da Armada", DescriptionPt = "+22% Dano Físico, +18% Vel. Ataque, +18% Vel. Movimento e +10% Eco Duplo.", PhysicalDamageBonusPercent = 0.22f, BonusAttackSpeedPercent = 0.18f, BonusMoveSpeedPercent = 0.18f, DoubleActionEchoChance = 0.10f });
        }
    }
}
