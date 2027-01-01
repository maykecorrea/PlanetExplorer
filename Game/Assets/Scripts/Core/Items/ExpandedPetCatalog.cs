using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Catálogo expandido dos 61 novos Pets Companheiros (T1..T5: 10 por tier, T6 Único: 11).
    /// Os 4 pets iniciais (pet_partoralemao, pet_pug, pet_roundrover, pet_spacesgip) permanecem
    /// registrados diretamente em <see cref="ItemCatalog"/> com seus status originais preservados.
    /// Todos os 65 pets seguem <see cref="HistoricalItemRules.IsPet"/> (não vendem, não descartam, não entram em loja).
    /// </summary>
    public static class ExpandedPetCatalog
    {
        /// <summary>Todos os 61 IDs expandidos (nome legado preservado para compatibilidade).</summary>
        public static readonly string[] AllSixtyNewPetIds =
        {
            // T1 Normal (10)
            "pet_t1_besouro_bit", "pet_t1_boia_neblina", "pet_t1_casulo_brasa", "pet_t1_coruja_polen", "pet_t1_gecko_lanterna",
            "pet_t1_lebre_sucata", "pet_t1_mola_orvalho", "pet_t1_siri_salino", "pet_t1_sonda_bussola", "pet_t1_tatu_ferrugem",
            // T2 Raro (10)
            "pet_t2_drone_gaivota", "pet_t2_mariposa_fosforo", "pet_t2_mula_cofre", "pet_t2_pangolim_cobre", "pet_t2_polvo_ampola",
            "pet_t2_quelonio_coral", "pet_t2_raposa_espelho", "pet_t2_rato_volt", "pet_t2_rover_balista", "pet_t2_vespa_prisma",
            // T3 Épico (10)
            "pet_t3_caca_valquiria", "pet_t3_escorpiao_ambar", "pet_t3_golem_basalto", "pet_t3_grifo_latao", "pet_t3_lontra_turbina",
            "pet_t3_louva_vidro", "pet_t3_operaria_astrolabio", "pet_t3_sino_oraculo", "pet_t3_tatu_geodo", "pet_t3_turibulo_vivo",
            // T4 Lendário (10)
            "pet_t4_broto_genese", "pet_t4_cao_cidadela", "pet_t4_enguia_aurora", "pet_t4_falcao_taquion", "pet_t4_fenix_postal",
            "pet_t4_fragata_aegis", "pet_t4_lince_penumbra", "pet_t4_nautilus_catedral", "pet_t4_salamandra_fenda", "pet_t4_sextante_miragem",
            // T5 Ultra Lendário (10)
            "pet_t5_baleote_onix", "pet_t5_calice_alvorada", "pet_t5_cometa_cacador", "pet_t5_cria_leviata", "pet_t5_dread_omega",
            "pet_t5_escolopendra_crono", "pet_t5_esfinge_silica", "pet_t5_hidra_lotus", "pet_t5_mantis_eclipse", "pet_t5_serafim_plasma",
            // T6 Único (11)
            "pet_t6_borboleta_anu", "pet_t6_egide_arquiteto", "pet_t6_fenix_relogio", "pet_t6_gemeos_polaridade", "pet_t6_herdeiro_draconis",
            "pet_t6_kirin_aureo", "pet_t6_lotus_eterno", "pet_t6_olho_astrolabio", "pet_t6_pantera_singular", "pet_t6_quelonio_cidadela",
            "pet_t6_valquiria_armada"
        };

        public static void RegisterAll(Action<ItemDefinition> add)
        {
            if (add == null) return;

            // ===== TIER 1 · NORMAL (ReqLv 1, 0 GemSlots) =====
            Reg(add, "pet_t1_besouro_bit", "Besouro Bit", EquipmentRarityTier.Normal, PlanetBiome.Crystalline, 1, 0, 500,
                atk: 6, mag: 4, def: 5, mdef: 4, spd: 2, hp: 25, mp: 10, crit: 0.04f, hit: 0.04f, range: 0);
            Reg(add, "pet_t1_boia_neblina", "Boia de Neblina", EquipmentRarityTier.Normal, PlanetBiome.Oceanic, 1, 0, 500,
                atk: 3, mag: 6, def: 4, mdef: 7, spd: 2, hp: 30, mp: 20, crit: 0.02f, hit: 0.03f, range: 0);
            Reg(add, "pet_t1_casulo_brasa", "Casulo de Brasa", EquipmentRarityTier.Normal, PlanetBiome.Volcanic, 1, 0, 520,
                atk: 7, mag: 6, def: 4, mdef: 4, spd: 1, hp: 28, mp: 12, crit: 0.04f, hit: 0.03f, range: 0);
            Reg(add, "pet_t1_coruja_polen", "Coruja de Pólen", EquipmentRarityTier.Normal, PlanetBiome.Temperate, 1, 0, 520,
                atk: 3, mag: 7, def: 4, mdef: 6, spd: 3, hp: 24, mp: 24, crit: 0.03f, hit: 0.05f, range: 0);
            Reg(add, "pet_t1_gecko_lanterna", "Gecko Lanterna", EquipmentRarityTier.Normal, PlanetBiome.Volcanic, 1, 0, 510,
                atk: 6, mag: 5, def: 3, mdef: 4, spd: 3, hp: 22, mp: 14, crit: 0.05f, hit: 0.05f, range: 0);
            Reg(add, "pet_t1_lebre_sucata", "Lebre de Sucata", EquipmentRarityTier.Normal, PlanetBiome.Arid, 1, 0, 500,
                atk: 6, mag: 2, def: 4, mdef: 3, spd: 4, hp: 24, mp: 8, crit: 0.05f, hit: 0.04f, range: 0);
            Reg(add, "pet_t1_mola_orvalho", "Mola de Orvalho", EquipmentRarityTier.Normal, PlanetBiome.Temperate, 1, 0, 490,
                atk: 2, mag: 6, def: 5, mdef: 6, spd: 2, hp: 32, mp: 22, crit: 0.02f, hit: 0.03f, range: 0);
            Reg(add, "pet_t1_siri_salino", "Siri Salino", EquipmentRarityTier.Normal, PlanetBiome.Oceanic, 1, 0, 510,
                atk: 7, mag: 2, def: 7, mdef: 5, spd: 1, hp: 34, mp: 8, crit: 0.03f, hit: 0.04f, range: 0);
            Reg(add, "pet_t1_sonda_bussola", "Sonda Bússola", EquipmentRarityTier.Normal, PlanetBiome.Crystalline, 1, 0, 540,
                atk: 5, mag: 5, def: 5, mdef: 5, spd: 3, hp: 26, mp: 16, crit: 0.03f, hit: 0.07f, range: 1);
            Reg(add, "pet_t1_tatu_ferrugem", "Tatu de Ferrugem", EquipmentRarityTier.Normal, PlanetBiome.Arid, 1, 0, 520,
                atk: 4, mag: 2, def: 9, mdef: 6, spd: 1, hp: 42, mp: 6, crit: 0.02f, hit: 0.03f, range: 0);

            // ===== TIER 2 · RARO (ReqLv 12, 1 GemSlot) =====
            Reg(add, "pet_t2_drone_gaivota", "Drone Gaivota", EquipmentRarityTier.Rare, PlanetBiome.Oceanic, 12, 1, 1400,
                atk: 11, mag: 8, def: 8, mdef: 8, spd: 5, hp: 52, mp: 26, crit: 0.06f, hit: 0.08f, range: 1);
            Reg(add, "pet_t2_mariposa_fosforo", "Mariposa Fósforo", EquipmentRarityTier.Rare, PlanetBiome.Temperate, 12, 1, 1380,
                atk: 6, mag: 14, def: 7, mdef: 11, spd: 4, hp: 46, mp: 42, crit: 0.06f, hit: 0.06f, range: 0);
            Reg(add, "pet_t2_mula_cofre", "Mula-Cofre", EquipmentRarityTier.Rare, PlanetBiome.Arid, 12, 1, 1500,
                atk: 9, mag: 6, def: 13, mdef: 10, spd: 2, hp: 78, mp: 22, crit: 0.03f, hit: 0.05f, range: 0);
            Reg(add, "pet_t2_pangolim_cobre", "Pangolim de Cobre", EquipmentRarityTier.Rare, PlanetBiome.Arid, 12, 1, 1420,
                atk: 10, mag: 4, def: 15, mdef: 11, spd: 2, hp: 74, mp: 18, crit: 0.04f, hit: 0.05f, range: 0);
            Reg(add, "pet_t2_polvo_ampola", "Polvo Ampola", EquipmentRarityTier.Rare, PlanetBiome.Oceanic, 12, 1, 1400,
                atk: 5, mag: 13, def: 8, mdef: 13, spd: 3, hp: 58, mp: 48, crit: 0.04f, hit: 0.06f, range: 0);
            Reg(add, "pet_t2_quelonio_coral", "Quelônio de Coral", EquipmentRarityTier.Rare, PlanetBiome.Oceanic, 12, 1, 1460,
                atk: 7, mag: 8, def: 16, mdef: 15, spd: 1, hp: 88, mp: 30, crit: 0.02f, hit: 0.04f, range: 0);
            Reg(add, "pet_t2_raposa_espelho", "Raposa Espelho", EquipmentRarityTier.Rare, PlanetBiome.Crystalline, 12, 1, 1480,
                atk: 12, mag: 11, def: 7, mdef: 9, spd: 6, hp: 48, mp: 32, crit: 0.08f, hit: 0.07f, range: 0);
            Reg(add, "pet_t2_rato_volt", "Rato Volt", EquipmentRarityTier.Rare, PlanetBiome.Crystalline, 12, 1, 1400,
                atk: 11, mag: 10, def: 7, mdef: 8, spd: 6, hp: 44, mp: 30, crit: 0.07f, hit: 0.07f, range: 0);
            Reg(add, "pet_t2_rover_balista", "Rover Balista", EquipmentRarityTier.Rare, PlanetBiome.Arid, 12, 1, 1520,
                atk: 14, mag: 6, def: 13, mdef: 9, spd: 3, hp: 66, mp: 20, crit: 0.06f, hit: 0.10f, range: 1);
            Reg(add, "pet_t2_vespa_prisma", "Vespa Prisma", EquipmentRarityTier.Rare, PlanetBiome.Temperate, 12, 1, 1450,
                atk: 13, mag: 9, def: 6, mdef: 8, spd: 6, hp: 42, mp: 28, crit: 0.09f, hit: 0.08f, range: 0);

            // ===== TIER 3 · ÉPICO (ReqLv 25, 2 GemSlots) =====
            Reg(add, "pet_t3_caca_valquiria", "Caça Valquíria", EquipmentRarityTier.Epic, PlanetBiome.Crystalline, 25, 2, 3600,
                atk: 21, mag: 14, def: 14, mdef: 13, spd: 7, hp: 98, mp: 42, crit: 0.09f, hit: 0.11f, range: 1);
            Reg(add, "pet_t3_escorpiao_ambar", "Escorpião de Âmbar", EquipmentRarityTier.Epic, PlanetBiome.Arid, 25, 2, 3550,
                atk: 22, mag: 10, def: 16, mdef: 13, spd: 5, hp: 104, mp: 34, crit: 0.11f, hit: 0.09f, range: 0);
            Reg(add, "pet_t3_golem_basalto", "Golem de Basalto", EquipmentRarityTier.Epic, PlanetBiome.Volcanic, 25, 2, 3700,
                atk: 17, mag: 9, def: 26, mdef: 18, spd: 2, hp: 162, mp: 32, crit: 0.04f, hit: 0.06f, range: 0);
            Reg(add, "pet_t3_grifo_latao", "Grifo de Latão", EquipmentRarityTier.Epic, PlanetBiome.Temperate, 25, 2, 3650,
                atk: 20, mag: 13, def: 16, mdef: 14, spd: 6, hp: 112, mp: 40, crit: 0.09f, hit: 0.09f, range: 0);
            Reg(add, "pet_t3_lontra_turbina", "Lontra Turbina", EquipmentRarityTier.Epic, PlanetBiome.Oceanic, 25, 2, 3500,
                atk: 16, mag: 16, def: 14, mdef: 14, spd: 8, hp: 96, mp: 50, crit: 0.07f, hit: 0.08f, range: 0);
            Reg(add, "pet_t3_louva_vidro", "Louva-a-Deus de Vidro", EquipmentRarityTier.Epic, PlanetBiome.Crystalline, 25, 2, 3650,
                atk: 23, mag: 12, def: 12, mdef: 13, spd: 7, hp: 92, mp: 36, crit: 0.12f, hit: 0.10f, range: 0);
            Reg(add, "pet_t3_operaria_astrolabio", "Operária Astrolábio", EquipmentRarityTier.Epic, PlanetBiome.Crystalline, 25, 2, 3800,
                atk: 14, mag: 18, def: 16, mdef: 17, spd: 5, hp: 110, mp: 56, crit: 0.06f, hit: 0.10f, range: 1);
            Reg(add, "pet_t3_sino_oraculo", "Sino Oráculo", EquipmentRarityTier.Epic, PlanetBiome.Temperate, 25, 2, 3650,
                atk: 10, mag: 24, def: 13, mdef: 21, spd: 5, hp: 96, mp: 76, crit: 0.07f, hit: 0.08f, range: 1);
            Reg(add, "pet_t3_tatu_geodo", "Tatu Geodo", EquipmentRarityTier.Epic, PlanetBiome.Crystalline, 25, 2, 3600,
                atk: 14, mag: 13, def: 24, mdef: 22, spd: 2, hp: 152, mp: 42, crit: 0.04f, hit: 0.06f, range: 0);
            Reg(add, "pet_t3_turibulo_vivo", "Turíbulo Vivo", EquipmentRarityTier.Epic, PlanetBiome.Volcanic, 25, 2, 3550,
                atk: 11, mag: 22, def: 14, mdef: 20, spd: 4, hp: 112, mp: 72, crit: 0.06f, hit: 0.07f, range: 0);

            // ===== TIER 4 · LENDÁRIO (ReqLv 40, 3 GemSlots) =====
            Reg(add, "pet_t4_broto_genese", "Broto da Gênese", EquipmentRarityTier.Legendary, PlanetBiome.Temperate, 40, 3, 8800,
                atk: 18, mag: 32, def: 22, mdef: 30, spd: 6, hp: 185, mp: 110, crit: 0.07f, hit: 0.09f, range: 0);
            Reg(add, "pet_t4_cao_cidadela", "Cão da Cidadela", EquipmentRarityTier.Legendary, PlanetBiome.Volcanic, 40, 3, 9000,
                atk: 30, mag: 18, def: 32, mdef: 24, spd: 5, hp: 230, mp: 55, crit: 0.09f, hit: 0.09f, range: 0);
            Reg(add, "pet_t4_enguia_aurora", "Enguia de Aurora", EquipmentRarityTier.Legendary, PlanetBiome.Oceanic, 40, 3, 8900,
                atk: 19, mag: 34, def: 20, mdef: 27, spd: 8, hp: 170, mp: 105, crit: 0.09f, hit: 0.10f, range: 1);
            Reg(add, "pet_t4_falcao_taquion", "Falcão Táquion", EquipmentRarityTier.Legendary, PlanetBiome.Crystalline, 40, 3, 9100,
                atk: 32, mag: 20, def: 19, mdef: 20, spd: 11, hp: 165, mp: 64, crit: 0.12f, hit: 0.12f, range: 1);
            Reg(add, "pet_t4_fenix_postal", "Fênix Postal", EquipmentRarityTier.Legendary, PlanetBiome.Volcanic, 40, 3, 9200,
                atk: 26, mag: 30, def: 20, mdef: 24, spd: 9, hp: 178, mp: 92, crit: 0.10f, hit: 0.10f, range: 1);
            Reg(add, "pet_t4_fragata_aegis", "Fragata Aegis", EquipmentRarityTier.Legendary, PlanetBiome.Crystalline, 40, 3, 9400,
                atk: 24, mag: 22, def: 34, mdef: 32, spd: 6, hp: 245, mp: 80, crit: 0.07f, hit: 0.12f, range: 1);
            Reg(add, "pet_t4_lince_penumbra", "Lince da Penumbra", EquipmentRarityTier.Legendary, PlanetBiome.Arid, 40, 3, 9100,
                atk: 34, mag: 18, def: 18, mdef: 20, spd: 10, hp: 162, mp: 60, crit: 0.15f, hit: 0.11f, range: 0);
            Reg(add, "pet_t4_nautilus_catedral", "Nautilus Catedral", EquipmentRarityTier.Legendary, PlanetBiome.Oceanic, 40, 3, 9000,
                atk: 17, mag: 31, def: 28, mdef: 33, spd: 4, hp: 222, mp: 104, crit: 0.06f, hit: 0.08f, range: 0);
            Reg(add, "pet_t4_salamandra_fenda", "Salamandra da Fenda", EquipmentRarityTier.Legendary, PlanetBiome.Volcanic, 40, 3, 9100,
                atk: 33, mag: 24, def: 22, mdef: 21, spd: 7, hp: 188, mp: 72, crit: 0.11f, hit: 0.10f, range: 0);
            Reg(add, "pet_t4_sextante_miragem", "Sextante Miragem", EquipmentRarityTier.Legendary, PlanetBiome.Arid, 40, 3, 9300,
                atk: 21, mag: 31, def: 22, mdef: 26, spd: 8, hp: 175, mp: 98, crit: 0.09f, hit: 0.13f, range: 1);

            // ===== TIER 5 · ULTRA LENDÁRIO (ReqLv 60, 4 GemSlots) =====
            Reg(add, "pet_t5_baleote_onix", "Baleote de Ônix", EquipmentRarityTier.UltraLegendary, PlanetBiome.Volcanic, 60, 4, 21000,
                atk: 38, mag: 24, def: 48, mdef: 38, spd: 5, hp: 360, mp: 95, crit: 0.09f, hit: 0.10f, range: 0);
            Reg(add, "pet_t5_calice_alvorada", "Cálice da Alvorada", EquipmentRarityTier.UltraLegendary, PlanetBiome.Temperate, 60, 4, 21200,
                atk: 24, mag: 46, def: 30, mdef: 44, spd: 7, hp: 280, mp: 160, crit: 0.09f, hit: 0.11f, range: 1);
            Reg(add, "pet_t5_cometa_cacador", "Cometa Caçador", EquipmentRarityTier.UltraLegendary, PlanetBiome.Crystalline, 60, 4, 21500,
                atk: 46, mag: 28, def: 28, mdef: 28, spd: 13, hp: 268, mp: 100, crit: 0.15f, hit: 0.14f, range: 1);
            Reg(add, "pet_t5_cria_leviata", "Cria do Leviatã", EquipmentRarityTier.UltraLegendary, PlanetBiome.Oceanic, 60, 4, 22000,
                atk: 34, mag: 46, def: 36, mdef: 40, spd: 8, hp: 325, mp: 140, crit: 0.12f, hit: 0.12f, range: 1);
            Reg(add, "pet_t5_dread_omega", "Dreadnought Ômega", EquipmentRarityTier.UltraLegendary, PlanetBiome.Arid, 60, 4, 22200,
                atk: 47, mag: 30, def: 42, mdef: 34, spd: 7, hp: 340, mp: 110, crit: 0.13f, hit: 0.14f, range: 2);
            Reg(add, "pet_t5_escolopendra_crono", "Escolopendra Crono", EquipmentRarityTier.UltraLegendary, PlanetBiome.Crystalline, 60, 4, 21800,
                atk: 38, mag: 38, def: 32, mdef: 34, spd: 14, hp: 290, mp: 135, crit: 0.13f, hit: 0.13f, range: 0);
            Reg(add, "pet_t5_esfinge_silica", "Esfinge de Sílica", EquipmentRarityTier.UltraLegendary, PlanetBiome.Arid, 60, 4, 21600,
                atk: 32, mag: 40, def: 34, mdef: 38, spd: 8, hp: 305, mp: 130, crit: 0.11f, hit: 0.12f, range: 0);
            Reg(add, "pet_t5_hidra_lotus", "Hidra Lótus", EquipmentRarityTier.UltraLegendary, PlanetBiome.Temperate, 60, 4, 21400,
                atk: 30, mag: 42, def: 38, mdef: 42, spd: 6, hp: 335, mp: 145, crit: 0.09f, hit: 0.10f, range: 0);
            Reg(add, "pet_t5_mantis_eclipse", "Mantis do Eclipse", EquipmentRarityTier.UltraLegendary, PlanetBiome.Volcanic, 60, 4, 22000,
                atk: 49, mag: 26, def: 26, mdef: 28, spd: 13, hp: 255, mp: 90, crit: 0.18f, hit: 0.14f, range: 0);
            Reg(add, "pet_t5_serafim_plasma", "Serafim de Plasma", EquipmentRarityTier.UltraLegendary, PlanetBiome.Volcanic, 60, 4, 22500,
                atk: 34, mag: 48, def: 30, mdef: 38, spd: 10, hp: 278, mp: 155, crit: 0.14f, hit: 0.13f, range: 1);

            // ===== TIER 6 · ÚNICO (ReqLv 80, 5 GemSlots) =====
            Reg(add, "pet_t6_borboleta_anu", "Borboleta Soberana de ANU", EquipmentRarityTier.Unique, PlanetBiome.Crystalline, 80, 5, 55000,
                atk: 54, mag: 58, def: 46, mdef: 52, spd: 16, hp: 460, mp: 220, crit: 0.16f, hit: 0.16f, range: 2);
            Reg(add, "pet_t6_egide_arquiteto", "Égide do Arquiteto", EquipmentRarityTier.Unique, PlanetBiome.Temperate, 80, 5, 54000,
                atk: 46, mag: 42, def: 68, mdef: 60, spd: 10, hp: 580, mp: 180, crit: 0.12f, hit: 0.14f, range: 1);
            Reg(add, "pet_t6_fenix_relogio", "Fênix Relógio Astral", EquipmentRarityTier.Unique, PlanetBiome.Volcanic, 80, 5, 54500,
                atk: 52, mag: 58, def: 44, mdef: 48, spd: 15, hp: 450, mp: 210, crit: 0.17f, hit: 0.15f, range: 1);
            Reg(add, "pet_t6_gemeos_polaridade", "Gêmeos da Polaridade", EquipmentRarityTier.Unique, PlanetBiome.Crystalline, 80, 5, 56000,
                atk: 58, mag: 58, def: 42, mdef: 44, spd: 15, hp: 440, mp: 205, crit: 0.16f, hit: 0.16f, range: 1);
            Reg(add, "pet_t6_herdeiro_draconis", "Herdeiro de Draconis", EquipmentRarityTier.Unique, PlanetBiome.Volcanic, 80, 5, 56500,
                atk: 56, mag: 62, def: 46, mdef: 48, spd: 13, hp: 480, mp: 215, crit: 0.18f, hit: 0.15f, range: 2);
            Reg(add, "pet_t6_kirin_aureo", "Kirin Áureo Celestial", EquipmentRarityTier.Unique, PlanetBiome.Crystalline, 80, 5, 56000,
                atk: 54, mag: 58, def: 52, mdef: 56, spd: 16, hp: 510, mp: 230, crit: 0.17f, hit: 0.17f, range: 2);
            Reg(add, "pet_t6_lotus_eterno", "Lótus Eterno", EquipmentRarityTier.Unique, PlanetBiome.Temperate, 80, 5, 53500,
                atk: 38, mag: 60, def: 48, mdef: 64, spd: 11, hp: 500, mp: 260, crit: 0.12f, hit: 0.14f, range: 1);
            Reg(add, "pet_t6_olho_astrolabio", "Olho do Astrolábio", EquipmentRarityTier.Unique, PlanetBiome.Crystalline, 80, 5, 55000,
                atk: 44, mag: 56, def: 46, mdef: 54, spd: 14, hp: 455, mp: 225, crit: 0.14f, hit: 0.20f, range: 2);
            Reg(add, "pet_t6_pantera_singular", "Pantera Singular", EquipmentRarityTier.Unique, PlanetBiome.Arid, 80, 5, 56000,
                atk: 66, mag: 42, def: 40, mdef: 42, spd: 18, hp: 420, mp: 165, crit: 0.22f, hit: 0.18f, range: 1);
            Reg(add, "pet_t6_quelonio_cidadela", "Quelônio Cidadela", EquipmentRarityTier.Unique, PlanetBiome.Oceanic, 80, 5, 55500,
                atk: 44, mag: 44, def: 72, mdef: 66, spd: 7, hp: 640, mp: 190, crit: 0.10f, hit: 0.12f, range: 1);
            Reg(add, "pet_t6_valquiria_armada", "Valquíria da Armada", EquipmentRarityTier.Unique, PlanetBiome.Oceanic, 80, 5, 57000,
                atk: 64, mag: 48, def: 48, mdef: 46, spd: 18, hp: 465, mp: 180, crit: 0.18f, hit: 0.18f, range: 2);
        }

        private static void Reg(
            Action<ItemDefinition> add,
            string id,
            string name,
            EquipmentRarityTier rarity,
            PlanetBiome biome,
            int reqLevel,
            int gemSlots,
            int price,
            int atk,
            int mag,
            int def,
            int mdef,
            int spd,
            int hp,
            int mp,
            float crit,
            float hit,
            int range)
        {
            var passive = PetPassiveEffectsSystem.GetForPet(id);
            string passiveDesc = passive != null
                ? $" Passiva [{passive.NamePt}]: {passive.DescriptionPt}"
                : "";
            string visualKey = id.StartsWith("pet_", StringComparison.OrdinalIgnoreCase) && id.Length > 4
                ? id.Substring(4)
                : id;
            add(new ItemDefinition
            {
                Id = id,
                Name = $"{name} (Pet)",
                Description = $"Companheiro cósmico que segue o herói 24h no mapa.{passiveDesc}",
                Category = ItemCategory.Equipment,
                RarityTier = rarity,
                OriginBiome = biome,
                BasePrice = price,
                MaxStack = 1,
                Weight = 0f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = reqLevel,
                GemSlots = gemSlots,
                EquipSlot = EquipmentSlot.Pet,
                VisualAssetId = visualKey,
                ResourceModelPath = "Models/Pets/" + id,
                ThumbnailResourcePath = "Textures/UI/Items/" + id,
                SpecialEffect = passive != null ? $"{passive.NamePt}: {passive.DescriptionPt}" : "",
                BonusAtk = atk,
                BonusMag = mag,
                BonusDef = def,
                BonusMDef = mdef,
                BonusSpeed = spd,
                BonusMaxHp = hp,
                BonusMaxMp = mp,
                BonusCritChance = crit,
                BonusHitChance = hit,
                BonusRange = range
            });
        }
    }
}
