using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Sistema Completo de Equipamentos por Classe de Peso (Tiers 1 a 6), Anéis de Proteção/Atributo
    /// e Colares Dedicados por Habilidade (1 Colar para CADA habilidade do jogo escalando nas 6 Tiers):
    ///
    /// - 36 Armaduras (6 por Tier da Tier 1 à 6):
    ///     * 2 Pesadas (Heavy): alto HP + DEF/MDEF + STA + Habilidade Única Defensiva
    ///     * 2 Médias (Medium): balanceadas + Habilidade Única Tática
    ///     * 2 Leves (Light): muito ATK/MAG/Crit/SPD + pouca DEF + Habilidade Única Ofensiva
    ///   (Inclusive Tier 1 já concede bônus de atributos e habilidade única!)
    ///
    /// - 30 Anéis (5 por Tier da Tier 1 à 6, equipáveis em Anel 1 e Anel 2):
    ///     * 1 Anel de Proteção por Tier: Resistência Elemental Global + Debuff Resist
    ///     * 4 Anéis de Atributo por Tier (STR, INT, DEX, STA): Bônus do Atributo + Attack Speed %
    ///
    /// - Colares de Habilidade (6 Tiers para CADA habilidade registrada no SkillTreeSystem):
    ///     * ID: neck_{skillId}_t{1..6}
    ///     * T1 +8% | T2 +16% | T3 +26% | T4 +38% | T5 +52% | T6 +70% (+ -15% MP)
    /// </summary>
    public static class TieredGearAndJewelrySystem
    {
        private static readonly float[] SkillNecklaceBonusByTier = { 0f, 0.08f, 0.16f, 0.26f, 0.38f, 0.52f, 0.70f };
        private static readonly int[] NecklaceMDefByTier = { 0, 4, 10, 18, 30, 46, 68 };
        private static readonly int[] NecklaceMpByTier = { 0, 12, 28, 55, 95, 150, 230 };
        private static readonly int[] TierReqLevel = { 0, 1, 15, 35, 55, 75, 90 };
        private static readonly int[] TierGemSlots = { 0, 0, 1, 2, 3, 4, 5 };
        private static readonly int[] TierBasePrice = { 0, 180, 540, 1550, 4100, 10200, 24000 };
        private static readonly string[] TierLabels = { "", "Normal", "Raro", "Épico", "Lendário", "Ultra Lendário", "Único" };

        private static bool _skillNecklacesRegistered;

        public static void RegisterCoreArmorsAndRings(Action<ItemDefinition> add)
        {
            if (add == null) return;
            Register36ArmorsByWeightClass(add);
            Register30TieredRings(add);
        }

        // =========================================================================
        // 1. 36 ARMADURAS (6 POR TIER: 2 PESADAS + 2 MÉDIAS + 2 LEVES · T1..T6)
        // =========================================================================
        private static void Register36ArmorsByWeightClass(Action<ItemDefinition> add)
        {
            // (idPrefix, weightClass, name, uniqueAbilityId, uniqueAbilityName, uniqueAbilityDesc)
            var definitions = new (int tier, ArmorWeightClass wClass, string id, string name, string abId, string abName, string abDesc)[]
            {
                // ---- TIER 1 (NORMAL) ----
                (1, ArmorWeightClass.Heavy,  "eq_t1_hv_bastiao",     "Couraça Pesada do Bastião Orbital",   "ua_t1_hv1", "Casco Inabalável I",      "Reduz dano físico sofrido em 5% quando HP > 60%."),
                (1, ArmorWeightClass.Heavy,  "eq_t1_hv_titaneo",     "Placa Pesada de Titânio Denso",       "ua_t1_hv2", "Reserva Vital I",         "Regenera +4 HP no fim de cada turno."),
                (1, ArmorWeightClass.Medium, "eq_t1_md_explorador",  "Traje Médio do Explorador Estelar",   "ua_t1_md1", "Equilíbrio Tático I",     "+4% ATK e +4% DEF ao iniciar o combate."),
                (1, ArmorWeightClass.Medium, "eq_t1_md_sentinela",   "Armadura Média de Sentinela Safira",  "ua_t1_md2", "Pulso Estabilizador I",   "+5% ganho de TP ao atacar ou defender."),
                (1, ArmorWeightClass.Light,  "eq_t1_lt_espectro",    "Veste Leve do Espectro Fóton",        "ua_t1_lt1", "Corte Relâmpago I",       "+6% dano em ataques críticos e +3% velocidade."),
                (1, ArmorWeightClass.Light,  "eq_t1_lt_arcano",      "Manto Leve do Conduíte Etéreo",       "ua_t1_lt2", "Centelha Arcana I",       "+6% dano mágico em todas as habilidades."),

                // ---- TIER 2 (RARO) ----
                (2, ArmorWeightClass.Heavy,  "eq_t2_hv_colosso",     "Couraça Pesada do Colosso Safira",    "ua_t2_hv1", "Muralha de Impacto II",   "Reduz dano físico em 9% e resistência a Knockback +15%."),
                (2, ArmorWeightClass.Heavy,  "eq_t2_hv_aegis",       "Armadura Pesada Égide Cristalina",    "ua_t2_hv2", "Núcleo Regenerativo II",  "Regenera +12 HP por turno e +8% resistência a veneno."),
                (2, ArmorWeightClass.Medium, "eq_t2_md_vanguarda",   "Exo-Traje Médio da Vanguarda",        "ua_t2_md1", "Cadência Versátil II",    "+8% ATK/MAG no primeiro turno de cada batalha."),
                (2, ArmorWeightClass.Medium, "eq_t2_md_cronos",      "Armadura Média de Fluxo Orbital",     "ua_t2_md2", "Sincronia de Carga II",   "+10% ganho de TP e -8% custo de MovePoints."),
                (2, ArmorWeightClass.Light,  "eq_t2_lt_falcao",      "Traje Leve do Falcão Quântico",       "ua_t2_lt1", "Instinto Predador II",    "+12% dano pelas costas e flancos."),
                (2, ArmorWeightClass.Light,  "eq_t2_lt_plasma",      "Manto Leve de Fissão de Plasma",      "ua_t2_lt2", "Sobrecarga Elemental II", "+12% dano elemental (Fogo/Gelo/Veneno/Éter)."),

                // ---- TIER 3 (ÉPICO) ----
                (3, ArmorWeightClass.Heavy,  "eq_t3_hv_fortaleza",   "Couraça Pesada Fortaleza de ANU",     "ua_t3_hv1", "Escudo Gravitacional III","Gera barreira absorvendo 10% do HP Máximo no início da luta."),
                (3, ArmorWeightClass.Heavy,  "eq_t3_hv_basalto",     "Placa Pesada de Obsidiana Viva",      "ua_t3_hv2", "Contra-Pulso Cinético III","Devolve 10% do dano corpo-a-corpo sofrido ao atacante."),
                (3, ArmorWeightClass.Medium, "eq_t3_md_arconte",     "Armadura Média do Arconte Estelar",   "ua_t3_md1", "Harmonia de Combate III", "+12% dano em Skillchains e +10% DEF após usar skill."),
                (3, ArmorWeightClass.Medium, "eq_t3_md_horizonte",   "Traje Médio do Horizonte Safira",     "ua_t3_md2", "Adaptação Quântica III",  "Ao receber dano elemental, ganha +15% resistência àquele elemento por 2 turnos."),
                (3, ArmorWeightClass.Light,  "eq_t3_lt_lamina_luz",  "Veste Leve da Lâmina de Fóton",       "ua_t3_lt1", "Frenesi Cirúrgico III",   "+16% dano crítico e +8% chance de Headshot."),
                (3, ArmorWeightClass.Light,  "eq_t3_lt_nebulosa",    "Manto Leve da Nebulosa Carmesim",     "ua_t3_lt2", "Ressonância de Mana III", "+18% dano mágico e recupera 4% MP ao eliminar inimigo."),

                // ---- TIER 4 (LENDÁRIO) ----
                (4, ArmorWeightClass.Heavy,  "eq_t4_hv_tita_solar",  "Couraça Pesada do Titã Solar",        "ua_t4_hv1", "Bastião Imortal IV",      "Reduz todo dano recebido em 14% e imunidade a Critical Knockback."),
                (4, ArmorWeightClass.Heavy,  "eq_t4_hv_santuario",   "Armadura Pesada do Santuário Dourado","ua_t4_hv2", "Aura Protetora IV",       "Aliados a até 4m recebem +12% DEF/MDEF e regeneram 2% HP/turno."),
                (4, ArmorWeightClass.Medium, "eq_t4_md_constelacao", "Armadura Média das Constelações",     "ua_t4_md1", "Alinhamento Estelar IV",  "+15% ATK, +15% MAG e +12% DEF quando em terreno alto."),
                (4, ArmorWeightClass.Medium, "eq_t4_md_equilibrio",  "Exo-Couraça Média do Equilíbrio",     "ua_t4_md2", "Dobra Tática IV",         "Reduz cooldown de skills em 1 turno e +15% ganho de TP."),
                (4, ArmorWeightClass.Light,  "eq_t4_lt_eclipse",     "Traje Leve do Ceifador do Eclipse",   "ua_t4_lt1", "Execução Dimensional IV", "+24% dano físico contra alvos abaixo de 50% HP + 10% esquiva."),
                (4, ArmorWeightClass.Light,  "eq_t4_lt_supernova",   "Manto Leve da Supernova Arcana",      "ua_t4_lt2", "Explosão de Magic Burst IV","+26% dano em Magic Burst e -15% tempo de Precast."),

                // ---- TIER 5 (ULTRA LENDÁRIO) ----
                (5, ArmorWeightClass.Heavy,  "eq_t5_hv_leviata",     "Couraça Pesada do Leviatã Cósmico",   "ua_t5_hv1", "Singularidade Defensiva V","Absorve 20% do dano fatal convertendo em escudo + imune a Petrify/Doom."),
                (5, ArmorWeightClass.Heavy,  "eq_t5_hv_monolito",    "Armadura Pesada Monólito de ANU",     "ua_t5_hv2", "Fortaleza Viva V",        "Regenera 5% HP por turno e reflete 20% do dano físico e mágico."),
                (5, ArmorWeightClass.Medium, "eq_t5_md_infinito",    "Armadura Média do Infinito Quântico", "ua_t5_md1", "Superposição Tática V",   "+20% todos os atributos efetivos por 3 turnos ao disparar Skillchain."),
                (5, ArmorWeightClass.Medium, "eq_t5_md_espiral",     "Exo-Traje Médio da Espiral Temporal", "ua_t5_md2", "Eco Cronométrico V",      "18% de chance de agir duas vezes seguidas sem resetar combo."),
                (5, ArmorWeightClass.Light,  "eq_t5_lt_taquion",     "Veste Leve do Assassino Táquion",     "ua_t5_lt1", "Ruptura de Realidade V",  "Ataques ignoram 30% DEF + +32% dano crítico (+1.2m Knockback)."),
                (5, ArmorWeightClass.Light,  "eq_t5_lt_vazio_puro",  "Manto Leve do Vazio Transcendental",  "ua_t5_lt2", "Fissão Primordial V",     "+36% dano mágico total e ignora 30% da MDEF inimiga."),

                // ---- TIER 6 (ÚNICAS) ----
                (6, ArmorWeightClass.Heavy,  "eq_t6_hv_deus_muralha","Couraça Única do Arquiteto Eterno",   "ua_t6_hv1", "Imunidade Cósmica VI",    "Inicia batalha com Protect + Shell + Auto-Reraise + -25% dano sofrido."),
                (6, ArmorWeightClass.Heavy,  "eq_t6_hv_coracao_anu", "Armadura Única Coração de ANU",       "ua_t6_hv2", "Égide Soberana VI",       "Converte 25% da DEF em ATK/MAG bônus + cura 6% HP/turno ao grupo."),
                (6, ArmorWeightClass.Medium, "eq_t6_md_borboleta",   "Regália Única da Borboleta Cósmica",  "ua_t6_md1", "Harmonia Absoluta VI",    "+25% ATK/MAG/DEF/MDEF + 20% Haste permanente + imunidade a Slow/Stop."),
                (6, ArmorWeightClass.Medium, "eq_t6_md_soberano",    "Armadura Única do Portador do Destino","ua_t6_md2","Convergência dos 7 Cristais VI","Amplifica Skillchains e Magic Bursts em +35% e regenera 5% HP/MP/turno."),
                (6, ArmorWeightClass.Light,  "eq_t6_lt_luz_zero",    "Veste Única da Velocidade Zero-G",    "ua_t6_lt1", "Golpe da Singularidade VI","+45% dano físico e crítico; todo crítico causa sangramento cósmico e +200 TP."),
                (6, ArmorWeightClass.Light,  "eq_t6_lt_oraculo_sup", "Manto Único da Consciência Estelar",  "ua_t6_lt2", "Onisciência Arcana VI",   "+50% dano mágico, -30% custo de MP e 20% chance de duplo cast grátis.")
            };

            // Escalas por Tier (1..6)
            int[] baseHp   = { 0, 45, 110, 210, 350, 540, 780 };
            int[] baseDef  = { 0, 12,  26,  44,  68,  98, 138 };
            int[] baseMDef = { 0,  8,  18,  32,  52,  76, 110 };
            int[] baseDmg  = { 0,  6,  14,  26,  42,  64,  92 };
            int[] baseAttr = { 0,  2,   5,   9,  14,  20,  28 };

            for (int i = 0; i < definitions.Length; i++)
            {
                var d = definitions[i];
                int t = d.tier;
                bool isVariantB = (i % 2 == 1);

                int hp, mp, def, mdef, atk, mag, str, intel, dex, sta, spd;
                float crit, weight;

                if (d.wClass == ArmorWeightClass.Heavy)
                {
                    // PESADO: Muito HP + DEF/MDEF + STA (pouco ou moderado ataque)
                    hp    = (int)Math.Round(baseHp[t] * (isVariantB ? 1.45 : 1.35));
                    mp    = (int)Math.Round(baseHp[t] * 0.15);
                    def   = (int)Math.Round(baseDef[t] * (isVariantB ? 1.35 : 1.45));
                    mdef  = (int)Math.Round(baseMDef[t] * (isVariantB ? 1.35 : 1.25));
                    atk   = (int)Math.Round(baseDmg[t] * 0.35);
                    mag   = (int)Math.Round(baseDmg[t] * 0.25);
                    str   = Math.Max(1, (int)Math.Round(baseAttr[t] * 0.6));
                    intel = Math.Max(0, (int)Math.Round(baseAttr[t] * 0.3));
                    dex   = 0;
                    sta   = Math.Max(2, (int)Math.Round(baseAttr[t] * 1.45));
                    spd   = 0;
                    crit  = 0.01f * t;
                    weight = 7.5f + t * 1.1f;
                }
                else if (d.wClass == ArmorWeightClass.Medium)
                {
                    // MÉDIO: Totalmente balanceado (HP, DEF, ATK, MAG e atributos equilibrados)
                    hp    = (int)Math.Round(baseHp[t] * 0.95);
                    mp    = (int)Math.Round(baseHp[t] * 0.35);
                    def   = (int)Math.Round(baseDef[t] * 0.95);
                    mdef  = (int)Math.Round(baseMDef[t] * 0.95);
                    atk   = (int)Math.Round(baseDmg[t] * (isVariantB ? 0.85 : 0.95));
                    mag   = (int)Math.Round(baseDmg[t] * (isVariantB ? 0.95 : 0.85));
                    str   = Math.Max(1, (int)Math.Round(baseAttr[t] * 0.85));
                    intel = Math.Max(1, (int)Math.Round(baseAttr[t] * 0.85));
                    dex   = Math.Max(1, (int)Math.Round(baseAttr[t] * 0.85));
                    sta   = Math.Max(1, (int)Math.Round(baseAttr[t] * 0.85));
                    spd   = Math.Max(1, t / 2);
                    crit  = 0.02f * t;
                    weight = 4.8f + t * 0.65f;
                }
                else
                {
                    // LEVE: MUITO DANO (ATK ou MAG + Crit + SPD), porém POUCA DEFESA!
                    hp    = (int)Math.Round(baseHp[t] * 0.48);
                    mp    = (int)Math.Round(baseHp[t] * (isVariantB ? 0.65 : 0.30));
                    def   = (int)Math.Round(baseDef[t] * 0.42);
                    mdef  = (int)Math.Round(baseMDef[t] * (isVariantB ? 0.60 : 0.42));
                    atk   = (int)Math.Round(baseDmg[t] * (isVariantB ? 0.65 : 1.65));
                    mag   = (int)Math.Round(baseDmg[t] * (isVariantB ? 1.65 : 0.65));
                    str   = isVariantB ? Math.Max(1, baseAttr[t] / 3) : Math.Max(2, (int)Math.Round(baseAttr[t] * 1.15));
                    intel = isVariantB ? Math.Max(2, (int)Math.Round(baseAttr[t] * 1.45)) : Math.Max(1, baseAttr[t] / 3);
                    dex   = Math.Max(2, (int)Math.Round(baseAttr[t] * (isVariantB ? 0.95 : 1.40)));
                    sta   = Math.Max(1, baseAttr[t] / 3);
                    spd   = Math.Max(1, t);
                    crit  = 0.035f * t;
                    weight = 2.4f + t * 0.35f;
                }

                add(new ItemDefinition
                {
                    Id = d.id,
                    Name = d.name,
                    Description = $"[Tier {t} · {TierLabels[t]} · {WeightLabel(d.wClass)}] Habilidade Única — {d.abName}: {d.abDesc}",
                    Category = ItemCategory.Equipment,
                    EquipSlot = EquipmentSlot.Armor,
                    RarityTier = (EquipmentRarityTier)t,
                    WeightClass = d.wClass,
                    BasePrice = TierBasePrice[t],
                    MaxStack = 1,
                    Weight = weight,
                    GridWidth = 2,
                    GridHeight = 3,
                    RequiredLevel = TierReqLevel[t],
                    GemSlots = TierGemSlots[t],
                    BonusMaxHp = hp,
                    BonusMaxMp = mp,
                    BonusDef = def,
                    BonusMDef = mdef,
                    BonusAtk = atk,
                    BonusMag = mag,
                    BonusStr = str,
                    BonusInt = intel,
                    BonusDex = dex,
                    BonusSta = sta,
                    BonusSpeed = spd,
                    BonusCritChance = crit,
                    UniqueArmorAbilityId = d.abId,
                    UniqueArmorAbilityName = d.abName,
                    SpecialEffect = $"{d.abName}: {d.abDesc}",
                    ResourceModelPath = ResolveArmorModelPath(d.id, d.wClass),
                    VisualAssetId = d.id,
                    ThumbnailResourcePath = $"Textures/UI/Items/{d.id}"
                });
            }
        }

        private static string ResolveArmorModelPath(string armorId, ArmorWeightClass wClass)
        {
            switch (armorId)
            {
                // 20 Armaduras com FBX 3D próprio em Resources/Models/Equipment/ (100% de T1 e T2!)
                case "eq_t1_hv_bastiao":
                case "eq_t1_hv_titaneo":
                case "eq_t1_md_explorador":
                case "eq_t1_md_sentinela":
                case "eq_t1_lt_espectro":
                case "eq_t1_lt_arcano":
                case "eq_t2_hv_colosso":
                case "eq_t2_hv_aegis":
                case "eq_t2_md_vanguarda":
                case "eq_t2_md_cronos":
                case "eq_t2_lt_plasma":
                case "eq_t2_lt_falcao":
                case "eq_t3_hv_basalto":
                case "eq_t3_md_arconte":
                case "eq_t3_md_horizonte":
                case "eq_t3_lt_lamina_luz":
                case "eq_t4_hv_tita_solar":
                case "eq_t4_md_equilibrio":
                case "eq_t4_lt_eclipse":
                case "eq_t4_lt_supernova":
                    return $"Models/Equipment/{armorId}";

                // Mapeamento para os 16 demais tiers (T3..T6) garantindo 3D encaixado real em 100% das armaduras
                case "eq_t3_hv_fortaleza":   return "Models/Equipment/eq_t2_hv_aegis";
                case "eq_t3_lt_nebulosa":    return "Models/Equipment/eq_t2_lt_plasma";
                case "eq_t4_hv_santuario":   return "Models/Equipment/eq_t4_hv_tita_solar";
                case "eq_t4_md_constelacao": return "Models/Equipment/eq_t3_md_horizonte";
                case "eq_t5_hv_leviata":     return "Models/Equipment/eq_t3_hv_basalto";
                case "eq_t5_hv_monolito":    return "Models/Equipment/eq_t4_hv_tita_solar";
                case "eq_t5_md_infinito":    return "Models/Equipment/eq_t3_md_horizonte";
                case "eq_t5_md_espiral":     return "Models/Equipment/eq_t4_md_equilibrio";
                case "eq_t5_lt_taquion":     return "Models/Equipment/eq_t4_lt_eclipse";
                case "eq_t5_lt_vazio_puro":  return "Models/Equipment/eq_t3_lt_lamina_luz";
                case "eq_t6_hv_deus_muralha":return "Models/Equipment/eq_t4_hv_tita_solar";
                case "eq_t6_hv_coracao_anu": return "Models/Equipment/eq_t4_md_equilibrio";
                case "eq_t6_md_borboleta":   return "Models/Equipment/eq_t4_lt_supernova";
                case "eq_t6_md_soberano":    return "Models/Equipment/eq_t3_md_arconte";
                case "eq_t6_lt_luz_zero":    return "Models/Equipment/eq_t4_lt_eclipse";
                case "eq_t6_lt_oraculo_sup": return "Models/Equipment/eq_t4_lt_supernova";
                default:
                    return wClass == ArmorWeightClass.Heavy ? "Models/Equipment/eq_t4_hv_tita_solar"
                         : wClass == ArmorWeightClass.Light ? "Models/Equipment/eq_t4_lt_eclipse"
                         : "Models/Equipment/eq_t3_md_horizonte";
            }
        }

        // =========================================================================
        // 2. 30 ANÉIS POR TIER (1 PROTEÇÃO + 4 ATRIBUTOS COM ATTACK SPEED · T1..T6)
        // =========================================================================
        private static void Register30TieredRings(Action<ItemDefinition> add)
        {
            float[] elemResByTier   = { 0f, 0.05f, 0.10f, 0.16f, 0.23f, 0.32f, 0.42f };
            float[] debuffResByTier = { 0f, 0.08f, 0.16f, 0.26f, 0.38f, 0.52f, 0.70f };
            int[]   attrBonusByTier = { 0,  3,     6,    11,    17,    24,    34 };
            float[] atkSpdByTier    = { 0f, 0.04f, 0.08f, 0.13f, 0.19f, 0.26f, 0.35f };
            int[]   ringDefByTier   = { 0,  4,    10,    18,    28,    42,    60 };

            string[] protNames =
            {
                "",
                "Anel de Proteção Orbital",
                "Anel de Proteção Safira",
                "Anel de Proteção Quântica",
                "Anel de Proteção Solar de ANU",
                "Anel de Proteção do Horizonte",
                "Anel Único da Égide Absoluta"
            };

            for (int t = 1; t <= 6; t++)
            {
                var tier = (EquipmentRarityTier)t;

                // 1) Anel de Proteção (Resistência Elemental + Debuff Resist)
                add(new ItemDefinition
                {
                    Id = $"ring_prot_t{t}",
                    Name = protNames[t],
                    Description = $"[Tier {t} · {TierLabels[t]}] +{elemResByTier[t] * 100f:0}% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +{debuffResByTier[t] * 100f:0}% Resistência a Debuffs.",
                    Category = ItemCategory.Equipment,
                    EquipSlot = EquipmentSlot.Ring,
                    RarityTier = tier,
                    BasePrice = (int)(TierBasePrice[t] * 0.75f),
                    MaxStack = 1,
                    Weight = 0.2f,
                    GridWidth = 1,
                    GridHeight = 1,
                    RequiredLevel = TierReqLevel[t],
                    GemSlots = Math.Min(3, t / 2),
                    BonusDef = ringDefByTier[t],
                    BonusMDef = ringDefByTier[t],
                    BonusMaxHp = t * 25,
                    BonusElementalResistPercent = elemResByTier[t],
                    BonusDebuffResistPercent = debuffResByTier[t],
                    SpecialEffect = $"+{elemResByTier[t] * 100f:0}% Resist. Elemental · +{debuffResByTier[t] * 100f:0}% Debuff Resist",
                    ThumbnailResourcePath = $"Textures/UI/Items/ring_prot_t{t}"
                });

                // 2) 4 Anéis de Atributo (STR, INT, DEX, STA) — cada um dá +Atributo e +Attack Speed%
                AddAttributeRing(add, t, tier, "str", "Força (STR)",     "Anel da Força Cinética",      attrBonusByTier[t], atkSpdByTier[t], str: attrBonusByTier[t], atk: t * 6);
                AddAttributeRing(add, t, tier, "int", "Inteligência (INT)","Anel da Mente Quântica",     attrBonusByTier[t], atkSpdByTier[t], intel: attrBonusByTier[t], mag: t * 6);
                AddAttributeRing(add, t, tier, "dex", "Destreza (DEX)",  "Anel do Reflexo Táquion",     attrBonusByTier[t], atkSpdByTier[t], dex: attrBonusByTier[t], crit: 0.015f * t);
                AddAttributeRing(add, t, tier, "sta", "Vitalidade (STA)","Anel do Vigor Primordial",    attrBonusByTier[t], atkSpdByTier[t], sta: attrBonusByTier[t], hp: t * 35);
            }
        }

        private static void AddAttributeRing(
            Action<ItemDefinition> add, int t, EquipmentRarityTier tier,
            string key, string attrLabel, string baseName, int attrVal, float atkSpd,
            int str = 0, int intel = 0, int dex = 0, int sta = 0,
            int atk = 0, int mag = 0, int hp = 0, float crit = 0f)
        {
            add(new ItemDefinition
            {
                Id = $"ring_{key}_t{t}",
                Name = $"{baseName} T{t} ({TierLabels[t]})",
                Description = $"[Tier {t} · {TierLabels[t]}] +{attrVal} {attrLabel} e +{atkSpd * 100f:0}% Attack Speed.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring,
                RarityTier = tier,
                BasePrice = (int)(TierBasePrice[t] * 0.70f),
                MaxStack = 1,
                Weight = 0.2f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = TierReqLevel[t],
                GemSlots = Math.Min(3, t / 2),
                BonusStr = str,
                BonusInt = intel,
                BonusDex = dex,
                BonusSta = sta,
                BonusAtk = atk,
                BonusMag = mag,
                BonusMaxHp = hp,
                BonusCritChance = crit,
                BonusAttackSpeedPercent = atkSpd,
                SpecialEffect = $"+{attrVal} {attrLabel} · +{atkSpd * 100f:0}% Attack Speed",
                ThumbnailResourcePath = $"Textures/UI/Items/ring_{key}_t{t}"
            });
        }

        // =========================================================================
        // 3. COLARES DE BÔNUS DE HABILIDADE (1 COLAR POR SKILL EM TODAS AS 6 TIERS!)
        //    Todas as 6 Tiers compartilham a mesma arte T6 em Resources/Textures/UI/Items/Amulets/
        //    e se distinguem visualmente pela cor de realce/borda/selo da Tier na UI!
        // =========================================================================

        private static readonly Dictionary<string, string> SkillToAmuletStemAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Bio-Alquimista
                ["alq_defib"] = "alq_desfib",
                ["alq_eter_cell"] = "alq_eter",
                ["alq_antitoxin"] = "alq_purif",
                ["alq_panacea_nova"] = "alq_purif",
                ["alq_acid_flask"] = "alq_purif",
                ["alq_nanosoro"] = "alq_soro",

                // Arcanista & Cavaleiro do Vazio
                ["arc_toad"] = "arc_pois",
                ["cav_armor_pact"] = "cav_abis",

                // Atirador de Fótons
                ["ati_armor_pierce"] = "ati_carga",
                ["ati_focused_shot"] = "ati_carga",
                ["ati_headshot_aim"] = "ati_carga",
                ["ati_knee_shot"] = "ati_carga",
                ["ati_photon_rain"] = "ati_carga",
                ["ati_recoil_vault"] = "ati_carga",

                // Cronomante Estelar
                ["cro_gravity"] = "cro_grav",
                ["cro_float"] = "cro_grav_util",
                ["cro_reflect"] = "cro_grav_util",
                ["cro_slow"] = "cro_stop",

                // Emissário
                ["emi_attune"] = "emi_freq",
                ["emi_inspire"] = "emi_freq",
                ["emi_intimidate"] = "emi_freq",
                ["emi_alpha_sleep"] = "emi_rec",
                ["emi_provoke_fury"] = "emi_rec",
                ["emi_verdict_doom"] = "emi_rec",

                // Espectro de Fase & Holográfico
                ["esp_grenade"] = "esp_throw",
                ["esp_phase_barrage"] = "esp_throw",
                ["esp_shadow_step"] = "esp_throw",
                ["esp_shuriken"] = "esp_throw",
                ["esp_utsusemi"] = "esp_throw",
                ["esp_venom_blade"] = "esp_throw",
                ["hol_decoy"] = "hol_mimic",
                ["hol_mirror_shield"] = "hol_mimic",
                ["hol_phase_swap"] = "hol_mimic",
                ["hol_prism_beam"] = "hol_mimic",
                ["hol_singularity_clone"] = "hol_mimic",

                // Invocador Cósmico
                ["inv_archon_volt"] = "inv_elem",
                ["inv_colossus_earth"] = "inv_elem",
                ["inv_leviathan"] = "inv_elem",
                ["inv_titan_solar"] = "inv_elem",
                ["inv_valkyrie_cryo"] = "inv_elem",
                ["inv_aegis_prism"] = "inv_sup",
                ["inv_phoenix"] = "inv_sup",
                ["inv_bahamut"] = "inv_ult",

                // Lançador Orbital
                ["lan_low_jump"] = "lan_jump",
                ["lan_mach_sweep"] = "lan_jump",
                ["lan_meteor_lance"] = "lan_jump",
                ["lan_orbital_drop"] = "lan_jump",
                ["lan_sky_pierce"] = "lan_jump",
                ["lan_thrust"] = "lan_jump",

                // Luminar
                ["lum_restore"] = "lum_cure",
                ["lum_purify"] = "lum_esuna",
                ["lum_protect"] = "lum_prot",
                ["lum_shell"] = "lum_prot",
                ["lum_resurrect"] = "lum_raise",

                // Núcleo Primordial
                ["nuc_big_bang"] = "inv_ult",
                ["nuc_equinox"] = "skill_holy_nova",
                ["nuc_omni_strike"] = "skill_meteor_drop",
                ["nuc_star_forge"] = "skill_flare_burst",
                ["nuc_stellar_pulse"] = "skill_haste_pulse",
                ["nuc_zero_armor"] = "skill_aegis_guard",

                // Psiônico
                ["psi_blind"] = "psi_debuffs",
                ["psi_confuse"] = "psi_debuffs",
                ["psi_silence"] = "psi_debuffs",
                ["psi_atheist"] = "psi_faith",

                // Ronin de Cristal
                ["ron_ashura"] = "ron_atk",
                ["ron_kiku"] = "ron_atk",
                ["ron_muramasa"] = "ron_atk",
                ["ron_kiyomori"] = "ron_sup",
                ["ron_masamune"] = "ron_sup",
                ["ron_murasame"] = "ron_sup",

                // Saqueador, Sintetizador, Sucateiro, Tecelã, Terraformador & Vanguarda
                ["saq_backstab"] = "saq_steal",
                ["saq_phantom_heist"] = "saq_steal",
                ["saq_smoke_dash"] = "saq_steal",
                ["saq_steal_gear"] = "saq_steal",
                ["saq_steal_gold"] = "saq_steal",
                ["sin_barrier_chord"] = "sin_song",
                ["sin_cosmic_symphony"] = "sin_song",
                ["sin_ether_wave"] = "sin_song",
                ["sin_resonance_atk"] = "sin_song",
                ["sin_tempo_rhythm"] = "sin_song",
                ["sin_vital_pulse"] = "sin_song",
                ["suc_adapt_armor"] = "suc_salve",
                ["suc_first_aid"] = "suc_salve",
                ["suc_last_stand"] = "suc_salve",
                ["suc_shrapnel"] = "suc_stone",
                ["tec_chaos_ribbon"] = "tec_dance",
                ["tec_cycle_reset"] = "tec_dance",
                ["tec_entropy_dance"] = "tec_dance",
                ["tec_siphon_dance"] = "tec_dance",
                ["tec_slow_waltz"] = "tec_dance",
                ["tec_weaken_step"] = "tec_dance",
                ["ter_cryo_bloom"] = "ter_biomas",
                ["ter_planet_pulse"] = "ter_biomas",
                ["ter_solar_wind"] = "ter_biomas",
                ["ter_spore_mist"] = "ter_biomas",
                ["ter_tectonic"] = "ter_biomas",
                ["ter_tidal"] = "ter_biomas",
                ["van_break_armor"] = "van_rend_eq",
                ["van_break_weapon"] = "van_rend_eq",
                ["van_titan_slam"] = "van_rend_eq",
                ["van_bastion_taunt"] = "van_rend_st",
                ["van_ether_drain"] = "van_rend_st",
                ["van_kinetic_brake"] = "van_rend_st",

                // 9 Heróis Lendários
                ["leg_bal_leg_snipe"] = "leg_bal_snipe",
                ["leg_bal_star_salvo"] = "leg_bal_snipe",
                ["leg_beo_blind_blade"] = "leg_beo_cuts",
                ["leg_beo_petrify_blade"] = "leg_beo_cuts",
                ["leg_cld_cross"] = "leg_cld_ult",
                ["leg_cld_meteorain"] = "leg_cld_ult",
                ["leg_cld_omnislash"] = "leg_cld_ult",
                ["leg_gem_abissal"] = "leg_gem_storm",
                ["leg_gem_asura"] = "leg_gem_storm",
                ["leg_gem_celeste"] = "leg_gem_storm",
                ["leg_gem_eclipse"] = "leg_gem_storm",
                ["leg_mel_break_armor"] = "leg_mel_crush",
                ["leg_mel_break_helm"] = "leg_mel_crush",
                ["leg_mel_break_weapon"] = "leg_mel_crush",
                ["leg_mel_system_crash"] = "leg_mel_crush",
                ["leg_mus_head"] = "leg_mus_arm",
                ["leg_orl_armor_shatter"] = "leg_orl_all",
                ["leg_orl_phantom_iaido"] = "leg_orl_all",
                ["leg_orl_rift_dominion"] = "leg_orl_all",
                ["leg_orl_solar_cleave"] = "leg_orl_all",
                ["leg_orl_trinity_blade"] = "leg_orl_all",
                ["leg_orl_void_siphon"] = "leg_orl_all",
                ["leg_rei_cryo_breath"] = "leg_rei_breath",
                ["leg_rei_solar_breath"] = "leg_rei_breath",
                ["leg_rei_volt_breath"] = "leg_rei_breath",
                // Cadeia de Entropia Harmônica (Mago Cósmico) ainda sem arte própria de amuleto:
                // usa a arte de Presságio/Morte do Arcano até chegar neck_arc_18_espectro_fase_t6.png
                ["arc_18_espectro_fase"] = "arc_death",
                // Raiz do Clone (21 skills: Sol, Vazio & Eterno) — artes T6 de amuleto temáticas
                ["sol_chama_aurora"]        = "arc_fire",
                ["sol_raio_helio"]          = "lum_holy",
                ["sol_bencao_alvorada"]     = "lum_cure",
                ["sol_pilares_fogo"]        = "arc_flare",
                ["sol_manto_solar"]         = "lum_prot",
                ["sol_julgamento_radiante"] = "lum_holy",
                ["sol_supernova_eterna"]    = "arc_flare",
                ["vaz_toque_entropia"]      = "arc_pois",
                ["vaz_nevoa_venenosa"]      = "arc_pois",
                ["vaz_invocar_espectro"]    = "arc_death",
                ["vaz_maldicao_abissal"]    = "arc_death",
                ["vaz_chuva_meteoros"]      = "cav_colap",
                ["vaz_buraco_negro"]        = "cav_abis",
                ["vaz_colapso_apocalipse"]  = "cav_colap",
                ["ete_lamina_cronos"]       = "ora_chrono_dart",
                ["ete_pulso_aceleracao"]    = "ora_accelerate_pulse",
                ["ete_campo_estase"]        = "ora_time_dilation",
                ["ete_dobra_realidade"]     = "ora_echo_cast",
                ["ete_fratura_espaco"]      = "ora_stasis_prison",
                ["ete_reversao_quantica"]   = "ora_rollback",
                ["ete_juizo_eternidade"]    = "ora_temporal_collapse"
            };

        public static string ResolveSkillAmuletTexturePath(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return "Textures/UI/Items/neck_skill_t6";

            // Herdeiro de ANU (anu_*): usa a mesma skill que o jogo já associa ao ícone, depois o alias de amuleto dela
            string id = PlanetDiscover.Core.Combat.ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases.TryGetValue(skillId, out string iconAlias)
                ? iconAlias
                : skillId;
            string stem = SkillToAmuletStemAliases.TryGetValue(id, out string alias)
                ? alias
                : id;
            return $"Textures/UI/Items/Amulets/neck_{stem}_t6";
        }

        public static string BuildSkillNecklaceId(string skillId, int tier)
        {
            int clamped = Math.Max(1, Math.Min(6, tier));
            return $"neck_{skillId}_t{clamped}";
        }

        /// <summary>
        /// Registra os 6 Tiers de Colar de Habilidade para TODAS as skills registradas no SkillTreeSystem.
        /// Seguro para chamar a qualquer momento (executa uma única vez sem dependência circular).
        /// </summary>
        public static void EnsureAllSkillNecklacesRegistered(Action<ItemDefinition> add)
        {
            if (_skillNecklacesRegistered || add == null) return;
            _skillNecklacesRegistered = true;

            SkillTreeSystem.EnsureInitialized();
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                if (node == null || string.IsNullOrEmpty(node.SkillId)) continue;
                for (int t = 1; t <= 6; t++)
                {
                    add(CreateSkillNecklaceDefinition(node.SkillId, node.TitlePt, t));
                }
            }
        }

        /// <summary>
        /// Resolução sob demanda para ItemCatalog.Get("neck_<skillId>_t<1..6>") antes mesmo do registro em lote.
        /// </summary>
        public static ItemDefinition TryBuildSkillNecklaceOnDemand(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !itemId.StartsWith("neck_", StringComparison.OrdinalIgnoreCase))
                return null;
            int idx = itemId.LastIndexOf("_t", StringComparison.OrdinalIgnoreCase);
            if (idx <= 5 || idx + 2 >= itemId.Length) return null;
            if (!int.TryParse(itemId.Substring(idx + 2), out int tier) || tier < 1 || tier > 6)
                return null;

            string skillId = itemId.Substring(5, idx - 5);
            SkillTreeSystem.EnsureInitialized();
            var node = SkillTreeSystem.GetNode(skillId);
            if (node == null) return null;
            return CreateSkillNecklaceDefinition(node.SkillId, node.TitlePt, tier);
        }

        private static ItemDefinition CreateSkillNecklaceDefinition(string skillId, string skillTitlePt, int tier)
        {
            int t = Math.Max(1, Math.Min(6, tier));
            float bonusPct = SkillNecklaceBonusByTier[t];
            string extraMp = t >= 6 ? " e -15% custo de MP da habilidade" : "";
            return new ItemDefinition
            {
                Id = BuildSkillNecklaceId(skillId, t),
                Name = $"Colar de {skillTitlePt} [T{t} · {TierLabels[t]}]",
                Description = $"[Colar de Habilidade · Tier {t}] Concede +{bonusPct * 100f:0}% de potência exclusiva em [{skillTitlePt}]{extraMp}.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Necklace,
                RarityTier = (EquipmentRarityTier)t,
                BasePrice = (int)(TierBasePrice[t] * 0.80f),
                MaxStack = 1,
                Weight = 0.3f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = TierReqLevel[t],
                GemSlots = Math.Min(4, (t + 1) / 2),
                BonusMDef = NecklaceMDefByTier[t],
                BonusMaxMp = NecklaceMpByTier[t],
                BonusInt = t * 2,
                BoostedSkillId = skillId,
                BoostedSkillPowerBonusPercent = bonusPct,
                SpecialEffect = $"+{bonusPct * 100f:0}% potência em [{skillTitlePt}]{extraMp}",
                // Todos os 6 Tiers (T1..T6) da mesma habilidade compartilham a arte única T6;
                // a diferenciação visual de Tier é aplicada pela cor de realce/borda/selo na UI!
                ThumbnailResourcePath = ResolveSkillAmuletTexturePath(skillId)
            };
        }

        private static string WeightLabel(ArmorWeightClass w)
        {
            switch (w)
            {
                case ArmorWeightClass.Heavy: return "Pesado";
                case ArmorWeightClass.Medium: return "Médio";
                case ArmorWeightClass.Light: return "Leve";
                default: return "Padrão";
            }
        }
    }
}
