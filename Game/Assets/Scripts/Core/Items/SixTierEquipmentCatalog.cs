using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Catálogo Oficial Completo dos 6 Tiers de Equipamentos de Planet Discover:
    /// Tier 1 = Normal | Tier 2 = Raro | Tier 3 = Épico | Tier 4 = Lendário | Tier 5 = Ultra Lendário | Tier 6 = Únicas.
    /// Cobre 100% dos slots: Armadura, Bota, Capacete, Luvas, Calças, Anel 1 / Anel 2, Colar 1,
    /// Escudo, Arma 1 Mão Perto, Arma 1 Mão Longe, Arma 2 Mãos Perto e Arma 2 Mãos Longe.
    /// Inclui os 9 Modelos 3D Únicos dos Heróis Lendários (Tier 6) e os 6 Modelos 3D Ultra Lendários (Tier 5).
    /// </summary>
    public static class SixTierEquipmentCatalog
    {
        public static void RegisterAll(Action<ItemDefinition> add)
        {
            if (add == null) return;

            RegisterArmors(add);
            RegisterBoots(add);
            RegisterHelmets(add);
            RegisterGloves(add);
            RegisterPants(add);
            RegisterRings(add);
            RegisterNecklaces(add);
            RegisterShields(add);
            RegisterOneHandMeleeWeapons(add);
            RegisterOneHandRangedWeapons(add);
            RegisterTwoHandMeleeWeapons(add);
            RegisterTwoHandRangedWeapons(add);
            RegisterExpanded39ArsenalWeapons(add);
        }

        private static ItemDefinition MakeGear(
            string id, string name, string desc,
            EquipmentSlot slot, EquipmentRarityTier tier,
            int price, float weight, int gw, int gh, int reqLv, int gems,
            int atk = 0, int mag = 0, int def = 0, int mdef = 0,
            int hp = 0, int mp = 0, int spd = 0,
            int str = 0, int intel = 0, int dex = 0, int sta = 0,
            float crit = 0f, float hit = 0f, int range = 0, int jump = 0,
            WeaponKind wKind = WeaponKind.None, WeaponCombatCategory wCat = WeaponCombatCategory.None,
            bool twoHanded = false, bool bothSides = false,
            string modelPath = null, string ownerHero = null, string special = null, string thumb = null)
        {
            // Regra oficial do Inventário 10x8 (estilo Champions of Norrath):
            // 1º) TODA arma de 1 mão ocupa exatamente 1x1 (1 quadrado).
            // 2º) TODA arma de 2 mãos ocupa exatamente 1x2 (1 largura x 2 altura).
            if (slot == EquipmentSlot.Weapon)
            {
                bool is2H = twoHanded ||
                            wCat == WeaponCombatCategory.TwoHandMelee ||
                            wCat == WeaponCombatCategory.TwoHandRanged;
                gw = 1;
                gh = is2H ? 2 : 1;
            }

            return new ItemDefinition
            {
                Id = id,
                Name = name,
                Description = desc,
                Category = ItemCategory.Equipment,
                EquipSlot = slot,
                RarityTier = tier,
                WeaponKind = wKind,
                WeaponCategory = wCat,
                IsTwoHanded = twoHanded,
                AttachToBothSides = bothSides,
                BasePrice = price,
                MaxStack = 1,
                Weight = weight,
                GridWidth = gw,
                GridHeight = gh,
                RequiredLevel = reqLv,
                GemSlots = gems,
                BonusAtk = atk,
                BonusMag = mag,
                BonusDef = def,
                BonusMDef = mdef,
                BonusMaxHp = hp,
                BonusMaxMp = mp,
                BonusSpeed = spd,
                BonusStr = str,
                BonusInt = intel,
                BonusDex = dex,
                BonusSta = sta,
                BonusCritChance = crit,
                BonusHitChance = hit,
                BonusRange = range,
                BonusJump = jump,
                ResourceModelPath = modelPath,
                VisualAssetId = id,
                OwnerHeroOrClassId = ownerHero,
                SpecialEffect = special,
                ThumbnailResourcePath = thumb
            };
        }

        // ==================== 1. ARMADURAS (PEITORAL) ====================
        private static void RegisterArmors(Action<ItemDefinition> add)
        {
            add(MakeGear("arm_t1_traje_orbital", "Traje Orbital de Titânio", "Armadura leve padrão de exploração cósmica.",
                EquipmentSlot.Armor, EquipmentRarityTier.Normal, 180, 5.5f, 2, 3, 1, 0,
                def: 10, mdef: 6, hp: 30, sta: 2, modelPath: "Models/Equipment/eq_t1_md_explorador", thumb: "Textures/UI/Items/eq_t1_md_explorador"));

            add(MakeGear("arm_t2_couraca_safira", "Couraça de Liga Safira", "Placas anodizadas com malha dissipadora de plasma.",
                EquipmentSlot.Armor, EquipmentRarityTier.Rare, 520, 7.0f, 2, 3, 15, 1,
                def: 22, mdef: 14, hp: 75, mp: 15, sta: 4, modelPath: "Models/Equipment/eq_t2_hv_colosso",
                special: "Reduz dano de Plasma em 8%.", thumb: "Textures/UI/Items/eq_t2_hv_colosso"));

            add(MakeGear("arm_t3_exoplaca_quantica", "Exo-Placa Quântica", "Armadura inteligente que recalibra densidade no impacto.",
                EquipmentSlot.Armor, EquipmentRarityTier.Epic, 1450, 8.2f, 2, 3, 35, 2,
                def: 38, mdef: 26, hp: 140, mp: 35, str: 3, sta: 7, modelPath: "Models/Equipment/eq_t3_md_arconte",
                special: "+10% resistência a Knockback.", thumb: "Textures/UI/Items/eq_t3_md_arconte"));

            add(MakeGear("arm_t4_manto_solar_anu", "Couraça Solar de ANU", "Forjada nos reatores da Cidadela com fios de ouro solar.",
                EquipmentSlot.Armor, EquipmentRarityTier.Legendary, 3800, 9.0f, 2, 3, 55, 3,
                atk: 8, mag: 8, def: 58, mdef: 44, hp: 240, mp: 60, str: 5, sta: 10, modelPath: "Models/Equipment/eq_t4_hv_tita_solar",
                special: "Regenera 2% HP por turno em combate.", thumb: "Textures/UI/Items/eq_t4_hv_tita_solar"));

            add(MakeGear("arm_t5_veste_horizonte", "Armadura do Horizonte de Eventos", "Liga de matéria escura estabilizada que dobra vetores de dano.",
                EquipmentSlot.Armor, EquipmentRarityTier.UltraLegendary, 9500, 9.5f, 2, 3, 75, 4,
                atk: 16, mag: 16, def: 84, mdef: 68, hp: 380, mp: 100, str: 8, intel: 8, sta: 14, crit: 0.04f,
                modelPath: "Models/Equipment/eq_t3_md_horizonte",
                special: "Absorve 15% do dano mágico em MP.", thumb: "Textures/UI/Items/eq_t5_md_infinito"));

            add(MakeGear("arm_t6_regalia_primordial", "Regália Soberana da Borboleta Cósmica", "Armadura Única da linhagem real de ANU; harmoniza matéria e consciência.",
                EquipmentSlot.Armor, EquipmentRarityTier.Unique, 22000, 8.0f, 2, 3, 90, 5,
                atk: 26, mag: 26, def: 118, mdef: 96, hp: 560, mp: 160, str: 12, intel: 12, dex: 10, sta: 18, spd: 3, crit: 0.06f,
                modelPath: "Models/Equipment/eq_t4_lt_supernova",
                ownerHero: "hero_main", special: "Inicia combate com Protect + Shell e reduz dano crítico recebido em 30%.", thumb: "Textures/UI/Items/eq_t6_md_borboleta"));
        }

        // ==================== 2. BOTAS ====================
        private static void RegisterBoots(Action<ItemDefinition> add)
        {
            add(MakeGear("bot_t1_grevas_campo", "Botas de Campo Orbital", "Botas magnetizadas para terrenos planetários.",
                EquipmentSlot.Feet, EquipmentRarityTier.Normal, 110, 2.0f, 2, 2, 1, 0,
                def: 4, mdef: 3, hp: 15, spd: 1, bothSides: true,
                modelPath: "Models/Equipment/bot_t1_grevas_campo", thumb: "Textures/UI/Items/bot_t1_grevas_campo"));

            add(MakeGear("bot_t1_md_explorador", "Botas do Explorador Estelar", "Botas médias de cerâmica branca e titânio do Conjunto Explorador Estelar (T1 Médio).",
                EquipmentSlot.Feet, EquipmentRarityTier.Normal, 130, 2.0f, 2, 2, 1, 0,
                def: 6, mdef: 5, hp: 18, spd: 2, dex: 2, bothSides: true,
                modelPath: "Models/Equipment/bot_t1_md_explorador", thumb: "Textures/UI/Items/bot_t1_md_explorador"));

            add(MakeGear("bot_t1_lt_espectro", "Botas do Espectro Fóton", "Botas leves furtivas de fibra de carbono do Conjunto Espectro Fóton (T1 Leve).",
                EquipmentSlot.Feet, EquipmentRarityTier.Normal, 135, 1.4f, 2, 2, 1, 0,
                atk: 3, def: 4, spd: 3, dex: 3, crit: 0.02f, bothSides: true,
                modelPath: "Models/Equipment/bot_t1_lt_espectro", thumb: "Textures/UI/Items/bot_t1_lt_espectro"));

            add(MakeGear("bot_t2_botas_cineticas", "Botas Cinéticas de Propulsão", "Micro-estabilizadores aumentam agilidade na corrida.",
                EquipmentSlot.Feet, EquipmentRarityTier.Rare, 340, 2.4f, 2, 2, 15, 1,
                def: 10, mdef: 7, hp: 35, spd: 2, dex: 3, jump: 1, bothSides: true,
                modelPath: "Models/Equipment/bot_t2_botas_cineticas", thumb: "Textures/UI/Items/bot_t2_botas_cineticas"));

            add(MakeGear("bot_t2_md_vanguarda", "Botas Blindadas da Vanguarda", "Botas médias branco-prata com reforço cinético do Conjunto Vanguarda (T2 Médio).",
                EquipmentSlot.Feet, EquipmentRarityTier.Rare, 370, 2.2f, 2, 2, 15, 1,
                atk: 4, def: 11, mdef: 8, hp: 42, spd: 3, dex: 4, jump: 1, bothSides: true,
                modelPath: "Models/Equipment/bot_t2_md_vanguarda", thumb: "Textures/UI/Items/bot_t2_md_vanguarda"));

            add(MakeGear("bot_t2_lt_falcao", "Botas do Falcão Quântico", "Botas leves aerodinâmicas com aletas safira do Conjunto Falcão Quântico (T2 Leve).",
                EquipmentSlot.Feet, EquipmentRarityTier.Rare, 385, 1.6f, 2, 2, 15, 1,
                atk: 7, def: 7, mdef: 6, spd: 4, dex: 5, crit: 0.04f, jump: 1, bothSides: true,
                modelPath: "Models/Equipment/bot_t2_lt_falcao", thumb: "Textures/UI/Items/bot_t2_lt_falcao"));

            add(MakeGear("bot_t3_botas_antigrav", "Botas Antigravidade Safira", "Anulam o arrasto em rampas e terrenos alagados.",
                EquipmentSlot.Feet, EquipmentRarityTier.Epic, 980, 2.2f, 2, 2, 35, 2,
                def: 18, mdef: 14, hp: 70, spd: 3, dex: 6, jump: 1, bothSides: true,
                modelPath: "Models/Equipment/bot_t2_botas_cineticas",
                special: "Ignora penalidade de velocidade na água.", thumb: "Textures/UI/Items/bot_t3_botas_antigrav"));

            add(MakeGear("bot_t4_passos_estrela", "Botas Passos da Estrela", "Deixam rastro de fótons e ampliam o alcance de salto.",
                EquipmentSlot.Feet, EquipmentRarityTier.Legendary, 2600, 2.0f, 2, 2, 55, 2,
                def: 28, mdef: 22, hp: 120, mp: 25, spd: 5, dex: 9, jump: 2, crit: 0.03f, bothSides: true,
                modelPath: "Models/Equipment/bot_t4_passos_estrela",
                special: "+12% esquiva física.", thumb: "Textures/UI/Items/bot_t4_passos_estrela"));

            add(MakeGear("bot_t5_botas_taquion", "Botas Táquion do Vazio", "Deslocamento quase instantâneo acima da velocidade da luz local.",
                EquipmentSlot.Feet, EquipmentRarityTier.UltraLegendary, 6800, 1.8f, 2, 2, 75, 3,
                atk: 10, def: 40, mdef: 34, hp: 190, mp: 45, spd: 7, dex: 14, jump: 3, crit: 0.05f, bothSides: true,
                modelPath: "Models/Equipment/bot_t5_botas_taquion",
                special: "Concede Flutuação (Float) automática ao saltar de platôs.", thumb: "Textures/UI/Items/bot_t5_botas_taquion"));

            add(MakeGear("bot_t6_botas_van_helsing_anu", "Botas Transcendentais de ANU", "Botas Únicas de antigravidade absoluta; imunes a Slow e Immobilize.",
                EquipmentSlot.Feet, EquipmentRarityTier.Unique, 16000, 1.5f, 2, 2, 90, 4,
                atk: 16, mag: 16, def: 56, mdef: 48, hp: 280, mp: 80, spd: 10, dex: 18, sta: 10, jump: 4, crit: 0.08f, bothSides: true,
                modelPath: "Models/Equipment/bot_t6_botas_van_helsing_anu",
                ownerHero: "hero_main", special: "Imunidade total a Slow, Stop e Immobilize + Antigravidade permanente.", thumb: "Textures/UI/Items/bot_t6_botas_van_helsing_anu"));
        }

        // ==================== 3. CAPACETES / ADEREÇOS DE CABEÇA ====================
        private static void RegisterHelmets(Action<ItemDefinition> add)
        {
            add(MakeGear("elm_t1_visor_explorador", "Visor Tático de Explorador", "Capacete leve com leitura básica de terreno.",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Normal, 120, 1.8f, 2, 2, 1, 0,
                def: 5, mdef: 4, mp: 10, hit: 0.03f,
                modelPath: "Models/Equipment/elm_t1_md_explorador", thumb: "Textures/UI/Items/elm_t1_visor_explorador")); // DS-198: 3D real compatível

            add(MakeGear("elm_t1_md_explorador", "Capacete do Explorador Estelar", "Capacete médio branco-cerâmica com visor panorâmico do Conjunto Explorador Estelar (T1 Médio).",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Normal, 135, 1.9f, 2, 2, 1, 0,
                def: 6, mdef: 5, hp: 16, mp: 14, hit: 0.04f,
                modelPath: "Models/Equipment/elm_t1_md_explorador", thumb: "Textures/UI/Items/elm_t1_md_explorador"));

            add(MakeGear("elm_t1_lt_espectro", "Capuz & Máscara do Espectro Fóton", "Capuz furtivo de carbono com circuitos ciano do Conjunto Espectro Fóton (T1 Leve).",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Normal, 140, 1.2f, 2, 2, 1, 0,
                atk: 3, mag: 3, def: 4, mdef: 4, dex: 2, crit: 0.03f, hit: 0.04f,
                modelPath: "Models/Equipment/elm_t1_lt_espectro", thumb: "Textures/UI/Items/elm_t1_lt_espectro"));

            add(MakeGear("elm_t2_elmo_prismático", "Elmo Prismático de Obsidiana", "Refrata interferências mentais e amplia precisão.",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Rare, 390, 2.3f, 2, 2, 15, 1,
                mag: 5, def: 12, mdef: 10, hp: 30, mp: 25, intel: 3, hit: 0.05f,
                modelPath: "Models/Equipment/elm_t2_elmo_prismatico", thumb: "Textures/UI/Items/elm_t2_elmo_prismatico"));

            add(MakeGear("elm_t2_md_vanguarda", "Capacete da Vanguarda", "Elmo angular branco-prata com visor V ciano do Conjunto Vanguarda (T2 Médio).",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Rare, 410, 2.1f, 2, 2, 15, 1,
                atk: 4, mag: 5, def: 12, mdef: 11, hp: 36, mp: 28, intel: 3, dex: 2, hit: 0.06f,
                modelPath: "Models/Equipment/elm_t2_md_vanguarda", thumb: "Textures/UI/Items/elm_t2_md_vanguarda"));

            add(MakeGear("elm_t2_lt_falcao", "Capacete do Falcão Quântico", "Elmo aerodinâmico safira com aletas laterais do Conjunto Falcão Quântico (T2 Leve).",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Rare, 425, 1.5f, 2, 2, 15, 1,
                atk: 7, mag: 6, def: 8, mdef: 8, dex: 4, crit: 0.05f, hit: 0.07f,
                modelPath: "Models/Equipment/elm_t2_lt_falcao", thumb: "Textures/UI/Items/elm_t2_lt_falcao"));

            add(MakeGear("elm_t3_diadema_astral", "Diadema Astral de Cristal", "Sincroniza o terceiro olho com o fluxo de Éter.",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Epic, 1100, 1.9f, 2, 2, 35, 2,
                mag: 14, def: 20, mdef: 22, hp: 65, mp: 55, intel: 6, dex: 4, hit: 0.07f, crit: 0.04f,
                modelPath: "Models/Equipment/elm_t3_diadema_astral",
                special: "+10% chance de Headshot em terreno alto.", thumb: "Textures/UI/Items/elm_t3_diadema_astral"));

            add(MakeGear("elm_t4_coroa_estelar", "Coroa Estelar do Oráculo", "Anéis orbitais que antecipam golpes inimigos.",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Legendary, 2900, 1.7f, 2, 2, 55, 3,
                atk: 6, mag: 24, def: 30, mdef: 34, hp: 115, mp: 95, intel: 10, dex: 6, hit: 0.10f, crit: 0.06f,
                modelPath: "Models/Equipment/elm_t4_coroa_estelar",
                special: "Imune a Blind e Confuse.", thumb: "Textures/UI/Items/elm_t4_coroa_estelar"));

            add(MakeGear("elm_t5_mascara_singularidade", "Máscara da Singularidade", "Visor quântico que revela todas as fraquezas elementais.",
                EquipmentSlot.Headpiece, EquipmentRarityTier.UltraLegendary, 7600, 1.5f, 2, 2, 75, 3,
                atk: 14, mag: 38, def: 44, mdef: 52, hp: 185, mp: 150, intel: 15, dex: 10, hit: 0.14f, crit: 0.09f,
                modelPath: "Models/Equipment/elm_t5_mascara_singularidade",
                special: "+20% dano em Magic Burst e ataques críticos na cabeça.", thumb: "Textures/UI/Items/elm_t5_mascara_singularidade"));

            add(MakeGear("elm_t6_cocar_divino_anu", "Cocar Cósmico do 3º Olho de ANU", "Relíquia Única da divindade de ANU com 10 penas de cristal ciano.",
                EquipmentSlot.Headpiece, EquipmentRarityTier.Unique, 19000, 1.2f, 2, 2, 90, 4,
                atk: 22, mag: 54, def: 62, mdef: 74, hp: 290, mp: 240, str: 8, intel: 20, dex: 14, sta: 10, hit: 0.18f, crit: 0.12f,
                modelPath: "Models/Equipment/elm_t4_coroa_estelar",
                ownerHero: "hero_main", special: "Reduz custo de MP de todas as magias em 25% e concede Visão Verdadeira.", thumb: "Textures/UI/Items/elm_t6_cocar_divino_anu"));
        }

        // ==================== 4. LUVAS / MANOPLAS ====================
        private static void RegisterGloves(Action<ItemDefinition> add)
        {
            add(MakeGear("luv_t1_luvas_taticas", "Luvas Táticas de Aderência", "Estabilizam a empunhadura de armas leves.",
                EquipmentSlot.Gloves, EquipmentRarityTier.Normal, 100, 1.2f, 1, 2, 1, 0,
                atk: 3, def: 3, dex: 2, hit: 0.02f, bothSides: true,
                modelPath: "Models/Equipment/luv_t1_luvas_taticas", thumb: "Textures/UI/Items/luv_t1_luvas_taticas"));

            add(MakeGear("luv_t1_md_explorador", "Luvas do Explorador Estelar", "Luvas médias com placas brancas e punho titânio do Conjunto Explorador Estelar (T1 Médio).",
                EquipmentSlot.Gloves, EquipmentRarityTier.Normal, 115, 1.3f, 1, 2, 1, 0,
                atk: 4, def: 4, dex: 2, hit: 0.03f, bothSides: true,
                modelPath: "Models/Equipment/luv_t1_luvas_taticas", thumb: "Textures/UI/Items/luv_t1_md_explorador"));

            add(MakeGear("luv_t1_lt_espectro", "Luvas do Espectro Fóton", "Luvas leves furtivas com linhas de fóton ciano do Conjunto Espectro Fóton (T1 Leve).",
                EquipmentSlot.Gloves, EquipmentRarityTier.Normal, 120, 0.9f, 1, 2, 1, 0,
                atk: 5, def: 2, dex: 3, crit: 0.03f, hit: 0.03f, bothSides: true,
                modelPath: "Models/Equipment/luv_t1_lt_espectro", thumb: "Textures/UI/Items/luv_t1_lt_espectro"));

            add(MakeGear("luv_t2_manoplas_titanio", "Manoplas de Titânio Ciano", "Reforçam socos e velocidade de golpe.",
                EquipmentSlot.Gloves, EquipmentRarityTier.Rare, 320, 1.6f, 1, 2, 15, 1,
                atk: 8, def: 8, mdef: 5, str: 3, dex: 4, crit: 0.03f, bothSides: true,
                modelPath: "Models/Equipment/luv_t2_manoplas_titanio", thumb: "Textures/UI/Items/luv_t2_manoplas_titanio"));

            add(MakeGear("luv_t2_md_vanguarda", "Manoplas da Vanguarda", "Manoplas médias branco-prata articuladas do Conjunto Vanguarda (T2 Médio).",
                EquipmentSlot.Gloves, EquipmentRarityTier.Rare, 350, 1.5f, 1, 2, 15, 1,
                atk: 9, mag: 4, def: 9, mdef: 6, str: 3, dex: 4, crit: 0.04f, bothSides: true,
                modelPath: "Models/Equipment/luv_t2_md_vanguarda", thumb: "Textures/UI/Items/luv_t2_md_vanguarda"));

            add(MakeGear("luv_t2_lt_falcao", "Manoplas do Falcão Quântico", "Luvas leves safira com lâminas de precisão do Conjunto Falcão Quântico (T2 Leve).",
                EquipmentSlot.Gloves, EquipmentRarityTier.Rare, 365, 1.1f, 1, 2, 15, 1,
                atk: 12, def: 5, mdef: 4, dex: 6, crit: 0.06f, hit: 0.04f, bothSides: true,
                modelPath: "Models/Equipment/luv_t2_lt_falcao", thumb: "Textures/UI/Items/luv_t2_lt_falcao"));

            add(MakeGear("luv_t3_luvas_conduite", "Luvas de Conduíte Quântico", "Canalizam energia do braço direto para a arma.",
                EquipmentSlot.Gloves, EquipmentRarityTier.Epic, 920, 1.5f, 1, 2, 35, 2,
                atk: 16, mag: 12, def: 14, mdef: 12, str: 5, intel: 5, dex: 6, crit: 0.05f, bothSides: true,
                modelPath: "Models/Equipment/luv_t3_luvas_conduite",
                special: "+10% ganho de TP por ataque.", thumb: "Textures/UI/Items/luv_t3_luvas_conduite"));

            add(MakeGear("luv_t4_manoplas_ouro_solar", "Manoplas de Ouro Solar [3D]", "Amplificam golpes críticos e empurrão cinético.",
                EquipmentSlot.Gloves, EquipmentRarityTier.Legendary, 2500, 1.8f, 1, 2, 55, 2,
                atk: 26, mag: 20, def: 22, mdef: 18, str: 9, dex: 10, spd: 2, crit: 0.08f, hit: 0.06f, bothSides: true,
                modelPath: "Models/Equipment/luv_t4_manoplas_ouro_solar",
                special: "+0.8m de arremesso em Critical Knockback.", thumb: "Textures/UI/Items/luv_t4_manoplas_ouro_solar"));

            add(MakeGear("luv_t5_luvas_arquiteto", "Manoplas do Tecelão de Realidade", "Manipulam matéria em nível subatômico a cada golpe.",
                EquipmentSlot.Gloves, EquipmentRarityTier.UltraLegendary, 6600, 1.6f, 1, 2, 75, 3,
                atk: 40, mag: 34, def: 34, mdef: 28, str: 14, intel: 12, dex: 14, spd: 3, crit: 0.11f, hit: 0.08f, bothSides: true,
                modelPath: "Models/Equipment/luv_t5_luvas_arquiteto",
                special: "Reduz tempo de Precast de magias em 15%.", thumb: "Textures/UI/Items/luv_t5_luvas_arquiteto"));

            add(MakeGear("luv_t6_manoplas_chi_primordial", "Manoplas do Chi Primordial", "Luvas Únicas que fundem força física absoluta e maestria etérea.",
                EquipmentSlot.Gloves, EquipmentRarityTier.Unique, 16500, 1.4f, 1, 2, 90, 4,
                atk: 58, mag: 48, def: 46, mdef: 40, str: 20, intel: 16, dex: 18, spd: 4, crit: 0.15f, hit: 0.12f, bothSides: true,
                modelPath: "Models/Equipment/luv_t6_manoplas_chi_primordial",
                special: "Golpes críticos ignoram 35% da DEF inimiga e concedem +150 TP.", thumb: "Textures/UI/Items/luv_t6_manoplas_chi_primordial"));
        }

        // ==================== 5. CALÇAS / GREVAS ====================
        private static void RegisterPants(Action<ItemDefinition> add)
        {
            add(MakeGear("cal_t1_calcas_colono", "Calças Reforçadas de Colono", "Tecido balístico leve para expedições.",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Normal, 130, 2.6f, 2, 2, 1, 0,
                def: 6, mdef: 4, hp: 20, sta: 2, bothSides: true,
                modelPath: "Models/Equipment/cal_t1_calcas_colono", thumb: "Textures/UI/Items/cal_t1_calcas_colono"));

            add(MakeGear("cal_t1_md_explorador", "Calças do Explorador Estelar", "Calças médias com placas brancas de cerâmica do Conjunto Explorador Estelar (T1 Médio).",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Normal, 145, 2.4f, 2, 2, 1, 0,
                def: 7, mdef: 5, hp: 24, sta: 2, dex: 1, bothSides: true,
                modelPath: "Models/Equipment/cal_t1_md_explorador", thumb: "Textures/UI/Items/cal_t1_md_explorador"));

            add(MakeGear("cal_t1_lt_espectro", "Calças do Espectro Fóton", "Calças leves furtivas de fibra de carbono do Conjunto Espectro Fóton (T1 Leve).",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Normal, 150, 1.7f, 2, 2, 1, 0,
                atk: 3, def: 4, mdef: 4, hp: 16, dex: 3, spd: 1, crit: 0.02f, bothSides: true,
                modelPath: "Models/Equipment/cal_t1_lt_espectro", thumb: "Textures/UI/Items/cal_t1_lt_espectro"));

            add(MakeGear("cal_t2_grevas_obsidiana", "Calças Blindadas de Obsidiana", "Proteção articulada nos joelhos e coxas.",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Rare, 390, 3.4f, 2, 2, 15, 1,
                def: 14, mdef: 9, hp: 55, sta: 4, dex: 2, bothSides: true,
                modelPath: "Models/Equipment/cal_t2_grevas_obsidiana", thumb: "Textures/UI/Items/cal_t2_grevas_obsidiana"));

            add(MakeGear("cal_t2_hv_colosso", "Calças Blindadas do Colosso Safira", "Grevas pesadas de liga safira anodizada do Conjunto Colosso Safira (Tier 2 Pesado).",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Rare, 430, 4.2f, 2, 2, 15, 1,
                def: 17, mdef: 11, hp: 72, sta: 5, str: 2, bothSides: true,
                modelPath: "Models/Equipment/cal_t2_hv_colosso",
                special: "+6% resistência a Knockback.", thumb: "Textures/UI/Items/cal_t2_hv_colosso"));

            add(MakeGear("cal_t2_md_vanguarda", "Calças Blindadas da Vanguarda", "Calças médias branco-prata com joelheiras chanfradas do Conjunto Vanguarda (T2 Médio).",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Rare, 415, 3.0f, 2, 2, 15, 1,
                atk: 4, def: 14, mdef: 10, hp: 58, sta: 4, dex: 3, spd: 1, bothSides: true,
                modelPath: "Models/Equipment/cal_t2_hv_colosso", thumb: "Textures/UI/Items/cal_t2_md_vanguarda"));

            add(MakeGear("cal_t2_lt_falcao", "Calças do Falcão Quântico", "Calças leves de carbono com lâminas safira do Conjunto Falcão Quântico (T2 Leve).",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Rare, 430, 2.1f, 2, 2, 15, 1,
                atk: 7, def: 9, mdef: 8, hp: 40, dex: 5, spd: 2, crit: 0.04f, bothSides: true,
                modelPath: "Models/Equipment/cal_t2_lt_falcao", thumb: "Textures/UI/Items/cal_t2_lt_falcao"));

            add(MakeGear("cal_t3_calcas_grav_estavel", "Calças Estabilizadoras Gravitacionais", "Mantêm equilíbrio em terreno elevado e quedas.",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Epic, 1080, 3.8f, 2, 2, 35, 2,
                def: 25, mdef: 18, hp: 105, mp: 20, sta: 7, dex: 4, spd: 1, bothSides: true,
                modelPath: "Models/Equipment/cal_t2_grevas_obsidiana",
                special: "-30% dano de queda de platô.", thumb: "Textures/UI/Items/cal_t3_calcas_grav_estavel"));

            add(MakeGear("cal_t4_grevas_guardiao", "Grevas do Guardião Estelar", "Malha hexagonal de ouro solar e titânio safira.",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Legendary, 2850, 4.0f, 2, 2, 55, 3,
                atk: 6, def: 40, mdef: 30, hp: 180, mp: 40, str: 4, sta: 11, dex: 6, spd: 2, bothSides: true,
                modelPath: "Models/Equipment/cal_t4_grevas_guardiao",
                special: "+15% resistência a dano físico frontal.", thumb: "Textures/UI/Items/cal_t4_grevas_guardiao"));

            add(MakeGear("cal_t5_calcas_constelacao", "Calças da Constelação Viva", "Tecidas com fibras quânticas que amplificam mobilidade e vigor.",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.UltraLegendary, 7200, 3.6f, 2, 2, 75, 3,
                atk: 12, mag: 12, def: 58, mdef: 46, hp: 280, mp: 75, str: 7, sta: 15, dex: 9, spd: 3, bothSides: true,
                modelPath: "Models/Equipment/cal_t5_calcas_constelacao",
                special: "+25% regeneração de MovePoints na Arena 360°.", thumb: "Textures/UI/Items/cal_t5_calcas_constelacao"));

            add(MakeGear("cal_t6_calcas_soberano_anu", "Calças Cibernéticas do Soberano", "Calças Únicas que amplificam base corporal e estabilidade dimensional.",
                EquipmentSlot.LegShinKnee, EquipmentRarityTier.Unique, 17500, 3.2f, 2, 2, 90, 4,
                atk: 18, mag: 18, def: 82, mdef: 66, hp: 410, mp: 110, str: 10, intel: 10, sta: 20, dex: 12, spd: 4, bothSides: true,
                modelPath: "Models/Equipment/cal_t6_calcas_soberano_anu",
                ownerHero: "hero_main", special: "Imune a Wall Slam e Queda de Platô; +10% HP Máximo.", thumb: "Textures/UI/Items/cal_t6_calcas_soberano_anu"));
        }

        // ==================== 6. ANEL 1 & ANEL 2 (EQUIPÁVEIS NOS 2 SLOTS) ====================
        private static void RegisterRings(Action<ItemDefinition> add)
        {
            add(MakeGear("anl_t1_anel_quartzo", "Anel de Quartzo Orbital", "Pequeno amplificador de energia vital (Anel 1 ou 2).",
                EquipmentSlot.Ring, EquipmentRarityTier.Normal, 140, 0.2f, 1, 1, 1, 0,
                atk: 2, mag: 2, hp: 15, mp: 10, thumb: "Textures/UI/Items/anl_t1_anel_quartzo"));

            add(MakeGear("anl_t2_anel_foco_ciano", "Anel de Foco Ciano", "Estabiliza precisão e fluxo de mana (Anel 1 ou 2).",
                EquipmentSlot.Ring, EquipmentRarityTier.Rare, 420, 0.2f, 1, 1, 15, 1,
                atk: 6, mag: 6, mp: 30, dex: 3, crit: 0.03f, hit: 0.03f, thumb: "Textures/UI/Items/anl_t2_anel_foco_ciano"));

            add(MakeGear("anl_t3_anel_plasma_vivo", "Anel de Plasma Vivo", "Pulsa sincronizado ao batimento do portador (Anel 1 ou 2).",
                EquipmentSlot.Ring, EquipmentRarityTier.Epic, 1200, 0.2f, 1, 1, 35, 1,
                atk: 14, mag: 14, def: 6, hp: 50, mp: 50, str: 4, intel: 4, crit: 0.05f,
                special: "+8% dano elemental.", thumb: "Textures/UI/Items/anl_t3_anel_plasma_vivo"));

            add(MakeGear("anl_t4_anel_eclipse", "Anel do Eclipse Dourado", "Equilibra luz solar e gravidade do vazio (Anel 1 ou 2).",
                EquipmentSlot.Ring, EquipmentRarityTier.Legendary, 3200, 0.2f, 1, 1, 55, 2,
                atk: 24, mag: 24, def: 12, mdef: 12, hp: 90, mp: 85, str: 6, intel: 6, dex: 6, crit: 0.08f,
                special: "+12% dano em ataques pelas costas/flanco.", thumb: "Textures/UI/Items/anl_t4_anel_eclipse"));

            add(MakeGear("anl_t5_anel_infinito_quantico", "Anel do Infinito Quântico", "Dobra o tempo local acelerando cada turno (Anel 1 ou 2).",
                EquipmentSlot.Ring, EquipmentRarityTier.UltraLegendary, 8400, 0.2f, 1, 1, 75, 2,
                atk: 36, mag: 36, def: 18, mdef: 18, hp: 150, mp: 130, str: 10, intel: 10, dex: 10, spd: 3, crit: 0.11f,
                special: "+15% Haste e +10% dano de Skillchain.", thumb: "Textures/UI/Items/anl_t5_anel_infinito_quantico"));

            add(MakeGear("anl_t6_anel_conexoes_anu", "Anel Soberano das Dimensões [Único]", "Anel Único supremo de ANU; ressona em Anel 1 ou Anel 2.",
                EquipmentSlot.Ring, EquipmentRarityTier.Unique, 21000, 0.2f, 1, 1, 90, 3,
                atk: 52, mag: 52, def: 28, mdef: 28, hp: 240, mp: 200, str: 15, intel: 15, dex: 15, sta: 15, spd: 5, crit: 0.15f, hit: 0.10f,
                ownerHero: "hero_main", special: "+20% EXP e JP ganhos + 10% chance de repetir magia sem gastar MP.", thumb: "Textures/UI/Items/anl_t6_anel_conexoes_anu"));
        }

        // ==================== 7. COLAR 1 ====================
        private static void RegisterNecklaces(Action<ItemDefinition> add)
        {
            add(MakeGear("col_t1_pingente_eter", "Pingente de Éter Bruto", "Amuleto simples de proteção mágica.",
                EquipmentSlot.Necklace, EquipmentRarityTier.Normal, 150, 0.3f, 1, 1, 1, 0,
                mag: 3, mdef: 5, mp: 15, thumb: "Textures/UI/Items/col_t1_pingente_eter"));

            add(MakeGear("col_t2_colar_prisma_azul", "Colar Prisma Safira", "Amplifica o fluxo arcano e resistência elemental.",
                EquipmentSlot.Necklace, EquipmentRarityTier.Rare, 460, 0.3f, 1, 1, 15, 1,
                mag: 9, def: 5, mdef: 12, hp: 30, mp: 40, intel: 4, thumb: "Textures/UI/Items/col_t2_colar_prisma_azul"));

            add(MakeGear("col_t3_amuleto_constelacao", "Amuleto da Constelação", "Alinha Fé e Bravura do portador em batalha.",
                EquipmentSlot.Necklace, EquipmentRarityTier.Epic, 1300, 0.3f, 1, 1, 35, 2,
                atk: 10, mag: 18, def: 10, mdef: 22, hp: 75, mp: 80, intel: 7, sta: 5,
                special: "+12% eficácia de curas recebidas e lançadas.", thumb: "Textures/UI/Items/col_t3_amuleto_constelacao"));

            add(MakeGear("col_t4_colar_coracao_estrela", "Colar Coração da Estrela", "Núcleo luminoso que protege contra morte instantânea.",
                EquipmentSlot.Necklace, EquipmentRarityTier.Legendary, 3500, 0.3f, 1, 1, 55, 2,
                atk: 18, mag: 30, def: 18, mdef: 36, hp: 140, mp: 130, str: 6, intel: 11, sta: 8, crit: 0.05f,
                special: "Imune a Doom (Sentença) e Petrify.", thumb: "Textures/UI/Items/col_t4_colar_coracao_estrela"));

            add(MakeGear("col_t5_colar_espiral_tempo", "Colar Espiral do Tempo", "Guarda uma fração do continuum espaço-tempo ao redor do pescoço.",
                EquipmentSlot.Necklace, EquipmentRarityTier.UltraLegendary, 8900, 0.3f, 1, 1, 75, 3,
                atk: 30, mag: 46, def: 28, mdef: 52, hp: 220, mp: 190, str: 10, intel: 16, dex: 10, sta: 12, spd: 3, crit: 0.08f,
                special: "Auto-Reraise 1x por batalha (ressuscita com 40% HP).", thumb: "Textures/UI/Items/col_t5_colar_espiral_tempo"));

            add(MakeGear("col_t6_medalhao_borboleta_anu", "Medalhão da Borboleta Cósmica [Único]", "Colar Único ancestral; irradia a harmonia de todas as 7 dimensões.",
                EquipmentSlot.Necklace, EquipmentRarityTier.Unique, 23000, 0.3f, 1, 1, 90, 4,
                atk: 44, mag: 68, def: 42, mdef: 76, hp: 340, mp: 290, str: 14, intel: 22, dex: 14, sta: 16, spd: 5, crit: 0.12f,
                ownerHero: "hero_main", special: "+20% em todas as resistências elementais e regenera 4% MP por turno.", thumb: "Textures/UI/Items/col_t6_medalhao_borboleta_anu"));
        }

        // ==================== 8. ESCUDOS (MÃO SECUNDÁRIA) ====================
        private static void RegisterShields(Action<ItemDefinition> add)
        {
            add(MakeGear("esc_t1_broquel_titanio", "Broquel de Titânio", "Escudo compacto de 1 mão esculpido em carapaça de escaravelho estelar.",
                EquipmentSlot.Shield, EquipmentRarityTier.Normal, 140, 3.2f, 2, 2, 1, 0,
                def: 10, mdef: 5, hp: 25, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t1_broquel_titanio", thumb: "Textures/UI/Items/esc_t1_broquel_titanio"));

            add(MakeGear("esc_t2_escudo_safira", "Escudo Hexagonal Safira", "Geodo de safira em rocha lunar que projeta malha energética amortecedora.",
                EquipmentSlot.Shield, EquipmentRarityTier.Rare, 430, 4.0f, 2, 2, 15, 1,
                def: 22, mdef: 14, hp: 65, sta: 4, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t2_escudo_safira", thumb: "Textures/UI/Items/esc_t2_escudo_safira"));

            add(MakeGear("esc_t3_egide_obsidiana", "Égide de Obsidiana Quântica", "Máscara-totem guardiã de obsidiana que absorve choques pesados sem perder postura.",
                EquipmentSlot.Shield, EquipmentRarityTier.Epic, 1250, 4.8f, 2, 2, 35, 2,
                def: 38, mdef: 26, hp: 130, sta: 7, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t3_egide_obsidiana",
                special: "+15% chance de bloqueio frontal.", thumb: "Textures/UI/Items/esc_t3_egide_obsidiana"));

            add(MakeGear("esc_t4_muralha_solar", "Muralha Solar de ANU [3D]", "Escudo Lendário de luz sólida que devolve faíscas solares ao atacante.",
                EquipmentSlot.Shield, EquipmentRarityTier.Legendary, 3400, 5.2f, 2, 2, 55, 3,
                atk: 8, def: 58, mdef: 44, hp: 220, mp: 40, sta: 11, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/eq_t4_escudo_lendario",
                special: "Reflete 15% do dano corpo-a-corpo recebido.", thumb: "Textures/UI/Items/eq_t4_escudo_lendario"));

            // MODELO 3D REAL EXPORTADO (ESCUDO/base_basic_pbr.usdz -> eq_ultra_escudo_nacar.fbx)!
            add(MakeGear("eq_ultra_escudo_nacar", "Égide Espiral de Nácar Cósmico [3D]", "Escudo Ultra Lendário esculpido em madrepérola estelar, ouro vivo e turquesa abissal.",
                EquipmentSlot.Shield, EquipmentRarityTier.UltraLegendary, 9800, 4.5f, 2, 2, 75, 4,
                atk: 14, mag: 20, def: 86, mdef: 74, hp: 360, mp: 90, sta: 16, intel: 8,
                wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/eq_ultra_escudo_nacar",
                special: "Bloqueia 30% de dano frontal + cura 5% HP ao bloquear golpe crítico.", thumb: "Textures/UI/Items/eq_ultra_escudo_nacar"));

            add(MakeGear("esc_t6_baluarte_eterno", "Baluarte Eterno do Horizonte [Único]", "Escudo-torre Único de asas celestiais que cria cúpula de estase defensiva.",
                EquipmentSlot.Shield, EquipmentRarityTier.Unique, 21000, 5.0f, 2, 2, 90, 5,
                atk: 20, mag: 28, def: 120, mdef: 105, hp: 520, mp: 140, str: 10, sta: 22,
                wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t6_baluarte_eterno",
                special: "Concede Reflect mágico periódico e reduz em 40% dano em área recebido pelo grupo.", thumb: "Textures/UI/Items/esc_t6_baluarte_eterno"));

            // ESCUDO DE 2 MÃOS 3D REAL (ESCUDO DE PEDRA COM ROSTO HUMANO E RUNAS AZUIS -> esc_2m_t5_monolito_runico.fbx)!
            add(MakeGear("esc_2m_t5_monolito_runico", "Monólito Rúnico dos Guardiões [2 Mãos]", "Escudo-torre colossal de 2 mãos esculpido em pedra escura com rosto humano ancestral e runas azuis luminosas. Ocupa ambas as mãos para formar uma muralha viva.",
                EquipmentSlot.Shield, EquipmentRarityTier.UltraLegendary, 10800, 8.6f, 2, 3, 75, 4,
                atk: 96, mag: 32, def: 138, mdef: 110, hp: 540, mp: 85, str: 16, sta: 24, crit: 0.08f, hit: 0.10f,
                wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.TwoHandShield, twoHanded: true,
                modelPath: "Models/Weapons/esc_2m_t5_monolito_runico",
                special: "Escudo de 2 Mãos: bloqueia 45% do dano frontal, imune a Knockback e cada bloqueio libera pulso rúnico azul em área.",
                thumb: "Textures/UI/Items/esc_2m_t5_monolito_runico"));
        }

        // ==================== 9. ARMAS DE 1 MÃO PERTO ====================
        private static void RegisterOneHandMeleeWeapons(Action<ItemDefinition> add)
        {
            add(MakeGear("w1m_t1_lamina_titanio", "Lâmina Cinética de Titânio", "Garra biomecânica de 1 mão com veios de bioenergia turquesa para combate próximo.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 160, 2.8f, 1, 3, 1, 0,
                atk: 14, hit: 0.04f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t1_lamina_titanio", thumb: "Textures/UI/Items/w1m_t1_lamina_titanio"));

            add(MakeGear("w1m_t2_sabre_foton", "Sabre de Fótons Safira", "Relâmpago cristalizado em safira com guarda de asa de mariposa capaz de fatiar ligas pesadas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 480, 3.0f, 1, 3, 15, 1,
                atk: 28, mag: 8, dex: 3, crit: 0.05f, hit: 0.06f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t2_sabre_foton", thumb: "Textures/UI/Items/w1m_t2_sabre_foton"));

            add(MakeGear("w1m_t3_katana_prisma", "Katana de Prisma Cristalino", "Espinha dorsal de coral espacial e ametista que refrata luz em golpes ultrarrápidos.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1380, 2.7f, 1, 3, 35, 2,
                atk: 48, mag: 16, spd: 2, dex: 6, crit: 0.09f, hit: 0.08f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t3_katana_prisma",
                special: "+12% dano em golpes laterais.", thumb: "Textures/UI/Items/w1m_t3_katana_prisma"));

            add(MakeGear("w1m_t4_lamina_supernova", "Espada Curta da Supernova [3D]", "Irradia calor estelar concentrado em cada corte.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 3600, 3.1f, 1, 3, 55, 3,
                atk: 74, mag: 28, str: 7, dex: 8, spd: 2, crit: 0.12f, hit: 0.10f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/wpn_t4_espada_1m",
                special: "25% de chance de aplicar Queimadura (Burn).", thumb: "Textures/UI/Items/wpn_t4_espada_1m"));

            // MODELOS 3D REAIS TIER 5 (ULTRA LENDÁRIAS): ESPADA LIRA + LEQUES!
            add(MakeGear("wpn_ultra_espada_lira", "Espada-Lira Ressonante [3D]", "Lâmina Ultra Lendária com cordas de plasma harmônico que vibram no corte.",
                EquipmentSlot.Weapon, EquipmentRarityTier.UltraLegendary, 9400, 2.9f, 1, 3, 75, 4,
                atk: 102, mag: 68, intel: 12, dex: 12, spd: 3, crit: 0.14f, hit: 0.12f,
                wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/wpn_ultra_espada_lira",
                special: "Cada ataque libera onda sonora (+18% dano mágico bônus e +80 TP).", thumb: "Textures/UI/Items/wpn_ultra_espada_lira"));

            add(MakeGear("wpn_ultra_leques_eclipse", "Leques Gêmeos do Eclipse Dourado [3D]", "Par Ultra Lendário de leques negros cortantes com veios de ouro incandescente.",
                EquipmentSlot.Weapon, EquipmentRarityTier.UltraLegendary, 9600, 2.2f, 2, 2, 75, 4,
                atk: 98, mag: 62, dex: 16, spd: 5, crit: 0.18f, hit: 0.14f,
                wKind: WeaponKind.WarFans, wCat: WeaponCombatCategory.OneHandMelee, bothSides: true,
                modelPath: "Models/Weapons/wpn_ultra_leques_eclipse",
                special: "Ataque duplo rápido; +20% esquiva e gera rajada flamejante em cone.", thumb: "Textures/UI/Items/wpn_ultra_leques_eclipse"));

            // MODELOS 3D REAIS TIER 6 (ÚNICAS — HERÓIS LENDÁRIOS): Escalonam com o nível do portador (Lv.1..100) e abrem 0->5 Gemas!
            add(MakeGear("wpn_leg_inquisidor", "Rapieira Neural do Inquisidor [3D · Única]", "Arma Única de Lucien Vey (Inquisidor Psiônico): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 25000, 2.4f, 1, 3, 1, 0,
                atk: 120, mag: 96, intel: 14, dex: 16, spd: 4, crit: 0.20f, hit: 0.18f,
                wKind: WeaponKind.Rapier, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/wpn_leg_inquisidor", ownerHero: "inquisidor_psionico",
                special: "Escala com o nível do portador (Lv.1→100) + Gemas progressivas (0→5) + +30% Silence/Petrify/Blind.", thumb: "Textures/UI/Items/wpn_leg_inquisidor"));
        }

        // ==================== 10. ARMAS DE 1 MÃO LONGE ====================
        private static void RegisterOneHandRangedWeapons(Action<ItemDefinition> add)
        {
            add(MakeGear("w1r_t1_pistola_pulso", "Pistola de Pulso Compacta", "Blaster cerâmico em forma de crânio alienígena e náutilo com núcleo âmbar solar.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 170, 2.0f, 1, 2, 1, 0,
                atk: 12, range: 3, hit: 0.06f, wKind: WeaponKind.DualPistols, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t1_pistola_pulso", thumb: "Textures/UI/Items/w1r_t1_pistola_pulso"));

            add(MakeGear("w1r_t2_orbe_safira", "Orbe Flutuante Safira", "Relíquia floral cósmica em porcelana, ouro e safira que canaliza esferas arcanas à distância.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 500, 1.5f, 1, 1, 15, 1,
                atk: 10, mag: 28, mp: 30, intel: 4, range: 4, hit: 0.08f, wKind: WeaponKind.AntimatterOrb, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t2_orbe_safira", thumb: "Textures/UI/Items/w1r_t2_orbe_safira"));

            add(MakeGear("w1r_t3_pistolas_quanticas", "Pistolas Quânticas Gêmeas", "Par de presas de serpente em obsidiana e mercúrio com prisma quântico sincronizado.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1420, 2.6f, 2, 2, 35, 2,
                atk: 44, mag: 18, dex: 7, spd: 2, range: 4, crit: 0.10f, hit: 0.10f,
                wKind: WeaponKind.DualPistols, wCat: WeaponCombatCategory.OneHandRanged, bothSides: true,
                modelPath: "Models/Weapons/w1r_t3_pistolas_quanticas",
                special: "Dispara 2x por ação com chance aumentada de crítico.", thumb: "Textures/UI/Items/w1r_t3_pistolas_quanticas"));

            add(MakeGear("w1r_t4_grimorio_singular", "Grimório da Singularidade", "Relicário hexagonal vivo do Olho Cósmico em obsidiana e ametista que projeta feitiços.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 3700, 2.0f, 2, 2, 55, 3,
                atk: 20, mag: 78, mp: 85, intel: 12, range: 5, crit: 0.11f, hit: 0.12f,
                wKind: WeaponKind.Spellbook, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t4_grimorio_singular",
                special: "+18% dano em magias elementais de Fogo, Gelo, Veneno e Éter.", thumb: "Textures/UI/Items/w1r_t4_grimorio_singular"));

            // MODELO 3D REAL TIER 5 (ULTRA LENDÁRIA): MEIA-LUA RÚNICA (arma do batman.glb)!
            add(MakeGear("wpn_ultra_meialua_runica", "Meia-Lua Rúnica do Eclipse [3D]", "Arma de arremesso Ultra Lendária gravada com runas ciano que retorna à mão.",
                EquipmentSlot.Weapon, EquipmentRarityTier.UltraLegendary, 9500, 2.1f, 2, 2, 75, 4,
                atk: 104, mag: 58, dex: 16, spd: 4, range: 5, crit: 0.19f, hit: 0.16f,
                wKind: WeaponKind.Chakram, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/wpn_ultra_meialua_runica",
                special: "Atravessa até 3 inimigos em linha e retorna causando 60% de dano extra na volta.", thumb: "Textures/UI/Items/wpn_ultra_meialua_runica"));

            // MODELOS 3D REAIS TIER 6 (ÚNICAS — HERÓIS LENDÁRIOS): Escalonam com o nível do portador (Lv.1..100) e abrem 0->5 Gemas!
            add(MakeGear("wpn_leg_hibrida", "Chicote Vivo Dracônico Estelar [3D · Única]", "Arma Única de Nyra Astria (Híbrida Dracônica): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 25000, 2.5f, 2, 2, 1, 0,
                atk: 118, mag: 84, str: 8, dex: 16, sta: 10, range: 4, crit: 0.18f, hit: 0.16f,
                wKind: WeaponKind.Whip, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/wpn_leg_hibrida", ownerHero: "hibrida_draconica",
                special: "Escala Lv.1→100 + Gemas 0→5 + puxa inimigos e aplica Veneno/Fogo (+35% Sopro Cósmico).", thumb: "Textures/UI/Items/wpn_leg_hibrida"));

            add(MakeGear("wpn_leg_gemeos", "Orbe Astrolábio da Anomalia [3D · Única]", "Arma Única de Selene & Noxian Vaelor (Gêmeos da Anomalia): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 25000, 1.8f, 2, 2, 1, 0,
                atk: 42, mag: 112, mp: 140, intel: 12, dex: 12, range: 6, crit: 0.18f, hit: 0.16f,
                wKind: WeaponKind.AntimatterOrb, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/wpn_leg_gemeos", ownerHero: "gemeos_anomalia",
                special: "Escala Lv.1→100 + Gemas 0→5 + alterna Celeste/Abissal dobrando bônus de Magic Burst.", thumb: "Textures/UI/Items/wpn_leg_gemeos"));
        }

        // ==================== 11. ARMAS DE 2 MÃOS PERTO ====================
        private static void RegisterTwoHandMeleeWeapons(Action<ItemDefinition> add)
        {
            add(MakeGear("w2m_t1_machado_orbital", "Machado Pesado Orbital", "Barbatana de leviatã em ferro meteorítico e magma com contrapeso de esmeralda bruta.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 210, 5.5f, 2, 3, 1, 0,
                atk: 22, str: 3, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t1_machado_orbital", thumb: "Textures/UI/Items/w2m_t1_machado_orbital"));

            add(MakeGear("w2m_t2_espadão_vazio", "Espadão de Obsidiana Bruta", "Lâmina longa de 2 mãos com grande alcance de corte.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 620, 6.4f, 2, 3, 15, 1,
                atk: 42, str: 6, hp: 40, crit: 0.05f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/void_greatsword", thumb: "Textures/UI/Items/void_greatsword"));

            add(MakeGear("w2m_t3_machado_plasma", "Machado Gravitacional de Plasma", "Lâminas gêmeas em S de ouro e cristal turquesa emergindo de um escaravelho celestial.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1750, 7.0f, 2, 3, 35, 2,
                atk: 68, str: 10, sta: 6, crit: 0.08f, hit: 0.05f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t3_machado_plasma",
                special: "Reduz DEF do alvo em 15% por 2 turnos.", thumb: "Textures/UI/Items/w2m_t3_machado_plasma"));

            add(MakeGear("w2m_t4_alabarda_solar", "Lança Orbital Solar [3D]", "Lança Lendária de 2 mãos com alcance estendido corpo-a-corpo.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4400, 6.8f, 2, 3, 55, 3,
                atk: 102, mag: 30, str: 14, sta: 8, range: 1, crit: 0.11f, hit: 0.08f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_t4_lanca_lendaria",
                special: "+1.2m de arremesso em Critical Knockback.", thumb: "Textures/UI/Items/wpn_t4_lanca_lendaria"));

            add(MakeGear("w2m_t4_espada_solar_2m", "Espadão Solar de ANU [3D]", "Espada Lendária de 2 mãos forjada em titânio pérola e ouro solar.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4500, 6.4f, 2, 3, 55, 3,
                atk: 108, mag: 28, str: 15, sta: 9, crit: 0.13f, hit: 0.09f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_t4_espada_2m",
                special: "+20% dano em Skillchain Lv.2+ e ondas cortantes de luz.", thumb: "Textures/UI/Items/wpn_t4_espada_2m"));

            // MODELOS 3D REAIS TIER 5 (ULTRA LENDÁRIAS): FOICE AMPULHETA + FOICE - 7!
            add(MakeGear("wpn_ultra_foice_ampulheta", "Foice da Ampulheta Eterna [3D]", "Foice Ultra Lendária de 2 mãos com ampulheta de areia estelar que drena o tempo.",
                EquipmentSlot.Weapon, EquipmentRarityTier.UltraLegendary, 11200, 6.2f, 2, 3, 75, 4,
                atk: 136, mag: 88, str: 14, intel: 16, spd: 3, range: 1, crit: 0.16f, hit: 0.12f,
                wKind: WeaponKind.Scythe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_ultra_foice_ampulheta",
                special: "Rouba 25% de CT do alvo a cada golpe e aplica Slow/Stop em críticos.", thumb: "Textures/UI/Items/wpn_ultra_foice_ampulheta"));

            add(MakeGear("wpn_ultra_foice_abissal", "Foice do Sétimo Vazio [3D]", "Foice Ultra Lendária forjada em matéria abissal negra e cristal violeta.",
                EquipmentSlot.Weapon, EquipmentRarityTier.UltraLegendary, 11500, 6.0f, 2, 3, 75, 4,
                atk: 144, mag: 76, str: 16, dex: 12, range: 1, crit: 0.18f, hit: 0.12f,
                wKind: WeaponKind.Scythe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_ultra_foice_abissal",
                special: "Drena 12% do dano causado como HP e +30% dano em alvos abaixo de 35% HP.", thumb: "Textures/UI/Items/wpn_ultra_foice_abissal"));

            // MODELOS 3D REAIS TIER 6 (ÚNICAS — HERÓIS LENDÁRIOS): Escalonam com o nível do portador (Lv.1..100) e abrem 0->5 Gemas!
            add(MakeGear("wpn_leg_paladina_solar", "Lança Solar de Solis [2 Mãos · 3D · Única]", "Arma Única de 2 Mãos de Aurelia / Angelica Solis (Paladina Solar): lança alada sagrada de éter solar que escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 28000, 5.4f, 2, 3, 1, 0,
                atk: 168, mag: 104, def: 26, mdef: 26, str: 16, intel: 14, sta: 14, range: 1, crit: 0.20f, hit: 0.18f,
                wKind: WeaponKind.Trident, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_leg_paladina_solar", ownerHero: "paladina_solar",
                special: "Lança de 2 Mãos · Escala com o nível do portador (Lv.1→100) + Gemas progressivas (0→5) + Supernova Sagrada (+40% Luz e alcance estendido).", thumb: "Textures/UI/Items/wpn_leg_paladina_solar"));

            add(MakeGear("wpn_leg_grao_arquiteto", "Lâmina do Arquiteto Supremo — Asa de ANU [3D · Única]", "Arma Única (Espada de Fogo/Lava) de Valerius Korr (Grão-Arquiteto): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 28000, 5.8f, 2, 3, 1, 0,
                atk: 178, mag: 95, str: 20, dex: 16, sta: 14, spd: 3, crit: 0.22f, hit: 0.18f,
                wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/void_greatsword", ownerHero: "grao_arquiteto_lamina",
                special: "Espada de Lava · Escala Lv.1→100 + Gemas 0→5 + Arte Suprema da Lâmina (+45% Skillchain Lv.3/4 e corte AoE).", thumb: "Textures/UI/Items/wpn_leg_grao_arquiteto"));

            add(MakeGear("wpn_leg_quebradora", "Desmontadora Vulcânica Divina [3D · Única]", "Arma Única de Rhea Voss (Quebradora de Sistemas): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 27500, 7.2f, 2, 3, 1, 0,
                atk: 162, mag: 124, def: 18, mdef: 12, mp: 60, str: 14, intel: 18, sta: 14, crit: 0.18f, hit: 0.16f,
                wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_ultra_espada_lira", ownerHero: "quebradora_sistemas",
                special: "Escala Lv.1→100 + Gemas 0→5 + quebra 40% DEF/Escudo + explosão ígnea e Wall Slam.", thumb: "Textures/UI/Items/wpn_leg_quebradora"));

            add(MakeGear("wpn_leg_mercenario", "Âncora Dimensional de Fenda [3D · Única]", "Arma Única de Kieran Ashvale (Mercenário Dimensional): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 28000, 7.4f, 2, 3, 1, 0,
                atk: 184, mag: 64, str: 22, dex: 14, jump: 2, crit: 0.24f, hit: 0.16f,
                wKind: WeaponKind.AnchorBlade, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/wpn_leg_mercenario", ownerHero: "mercenario_dimensional",
                special: "Escala Lv.1→100 + Gemas 0→5 + Overdrive/Onicorte (+50% dano crítico e teleporte curto).", thumb: "Textures/UI/Items/wpn_leg_mercenario"));
        }

        // ==================== 12. ARMAS DE 2 MÃOS LONGE ====================
        private static void RegisterTwoHandRangedWeapons(Action<ItemDefinition> add)
        {
            add(MakeGear("w2r_t1_arco_composto", "Arco Composto Estelar", "Arco recurvo em asas esculpidas de falcão de jade e osso com corda de energia turquesa.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 195, 3.2f, 2, 3, 1, 0,
                atk: 18, dex: 3, range: 5, hit: 0.08f, wKind: WeaponKind.Bow, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t1_arco_composto", thumb: "Textures/UI/Items/w2r_t1_arco_composto"));

            add(MakeGear("w2r_t2_cajado_eter", "Cajado de Éter Orbital", "Raiz petrificada de dragão cósmico com ouro vivo empunhando um obelisco de esmeralda-ciano.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 580, 3.0f, 1, 3, 15, 1,
                atk: 14, mag: 40, mp: 45, intel: 6, range: 5, hit: 0.08f, wKind: WeaponKind.Staff, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t2_cajado_eter", thumb: "Textures/UI/Items/w2r_t2_cajado_eter"));

            add(MakeGear("w2r_t3_rifle_pulso_pesado", "Rifle Railgun de Pulso", "Canhão-arraia bio-cerâmico alienígena de longo alcance com aletas de plasma ciano.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1680, 4.8f, 2, 3, 35, 2,
                atk: 64, dex: 9, range: 6, crit: 0.12f, hit: 0.14f, wKind: WeaponKind.Rifle, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t3_rifle_pulso_pesado",
                special: "+15% chance de Headshot em terreno alto.", thumb: "Textures/UI/Items/w2r_t3_rifle_pulso_pesado"));

            add(MakeGear("w2r_t4_arco_foton_soberano", "Rifle Gravitacional Lendário [3D]", "Rifle Lendário de longo alcance que dispara feixes energizados.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4200, 4.5f, 2, 3, 55, 3,
                atk: 94, mag: 34, dex: 14, spd: 2, range: 7, crit: 0.16f, hit: 0.18f, wKind: WeaponKind.Rifle, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/wpn_t4_rifle_lendario",
                special: "+25% dano quando ataca de altura superior (+1.5m).", thumb: "Textures/UI/Items/wpn_t4_rifle_lendario"));

            add(MakeGear("w2r_t4_cajado_arcano_lendario", "Cajado do Olho Abissal [3D]", "Cajado Lendário de 2 mãos canalizador de magias elementais supremas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4300, 3.4f, 1, 3, 55, 3,
                atk: 26, mag: 108, mp: 120, intel: 16, range: 6, crit: 0.14f, hit: 0.14f, wKind: WeaponKind.Staff, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/wpn_t4_cajado_lendario",
                special: "+22% dano de Fogo, Gelo, Veneno e Éter + -10% custo de MP.", thumb: "Textures/UI/Items/wpn_t4_cajado_lendario"));

            add(MakeGear("w2r_t5_arco_nebula_eterna", "Arco da Nebulosa Eterna", "Chifres de serafim em porcelana, ouro rosê e cristal de nebulosa com corda de plasma violeta.",
                EquipmentSlot.Weapon, EquipmentRarityTier.UltraLegendary, 10800, 3.2f, 2, 3, 75, 4,
                atk: 132, mag: 64, dex: 18, intel: 10, spd: 4, range: 8, crit: 0.21f, hit: 0.22f, wKind: WeaponKind.Bow, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t5_arco_nebula_eterna",
                special: "Disparos ricocheteiam em até 2 alvos secundários causando 55% de dano.", thumb: "Textures/UI/Items/w2r_t5_arco_nebula_eterna"));

            // MODELOS 3D REAIS TIER 6 (ÚNICAS — HERÓIS LENDÁRIOS): Escalonam com o nível do portador (Lv.1..100) e abrem 0->5 Gemas!
            add(MakeGear("wpn_leg_engenheiro", "Canhão Gravitacional Singular [3D · Única]", "Arma Única de Dante Ferros (Engenheiro Balístico): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 27500, 6.2f, 2, 3, 1, 0,
                atk: 174, dex: 22, sta: 12, range: 8, crit: 0.25f, hit: 0.25f,
                wKind: WeaponKind.Rifle, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/wpn_leg_engenheiro", ownerHero: "engenheiro_balistico",
                special: "Escala Lv.1→100 + Gemas 0→5 + Tiro Cirúrgico (Immobilize/Disable + 2× Headshot).", thumb: "Textures/UI/Items/wpn_leg_engenheiro"));

            add(MakeGear("wpn_leg_corsario", "Tridente-Bússola do Corsário Estelar [3D · Única]", "Arma Única de Darian Locke (Corsário Estelar): escala com o nível do portador e desperta 0→5 gemas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Unique, 27500, 5.4f, 2, 3, 1, 0,
                atk: 164, mag: 82, dex: 20, spd: 5, range: 6, crit: 0.23f, hit: 0.20f,
                wKind: WeaponKind.Trident, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/wpn_leg_corsario", ownerHero: "corsario_estelar",
                special: "Escala Lv.1→100 + Gemas 0→5 + Rajada Orbital (4 golpes) e +25% drop/roubo de loot.", thumb: "Textures/UI/Items/wpn_leg_corsario"));
        }

        // =====================================================================
        // 13. ARSENAL EXPANDIDO 3D — 39 ARMAS & ESCUDOS CALIBRADOS (TIERS 1..5)
        // =====================================================================
        private static void RegisterExpanded39ArsenalWeapons(Action<ItemDefinition> add)
        {
            // --- BLOCO A: ADAGAS & ESPADAS 1 MÃO (OneHandMelee · 7 modelos) ---
            add(MakeGear("w1m_t1_adaga_obsidiana", "Adaga de Obsidiana Bruta", "Lâmina curta lascada em vidro vulcânico escuro, leve e ágil para golpes rápidos.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 165, 1.4f, 1, 1, 1, 0,
                atk: 15, dex: 3, spd: 1, crit: 0.06f, hit: 0.06f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t1_adaga_obsidiana", thumb: "Textures/UI/Items/w1m_t1_adaga_obsidiana"));

            add(MakeGear("w1m_t2_adaga_veneno", "Adaga Curva de Veneno Abissal", "Adaga curva de obsidiana com núcleo esmeralda tóxico que corrói defesas inimigas.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 520, 1.6f, 1, 1, 15, 1,
                atk: 28, mag: 8, dex: 5, spd: 2, crit: 0.09f, hit: 0.08f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t2_adaga_veneno",
                special: "20% de chance de aplicar Veneno (Poison) ao acertar.", thumb: "Textures/UI/Items/w1m_t2_adaga_veneno"));

            add(MakeGear("w1m_t2_adaga_ametista", "Adaga de Cristal Ametista", "Ponta bruta de ametista encravada em rocha vulcânica e empunhadura âmbar.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 535, 1.5f, 1, 1, 15, 1,
                atk: 26, mag: 14, intel: 4, dex: 4, crit: 0.08f, hit: 0.08f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t2_adaga_ametista",
                special: "Cada acerto crítico restaura +6 MP ao portador.", thumb: "Textures/UI/Items/w1m_t2_adaga_ametista"));

            add(MakeGear("w1m_t2_espada_dente_marinho", "Espada Serrilhada de Presa Abissal", "Lâmina curva serrilhada esculpida em dente de leviatã oceânico com guarda azulada.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 560, 2.5f, 1, 1, 15, 1,
                atk: 31, str: 4, dex: 4, crit: 0.07f, hit: 0.06f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t2_espada_dente_marinho",
                special: "Cortes serrilhados causam +12% dano em alvos sem escudo.", thumb: "Textures/UI/Items/w1m_t2_espada_dente_marinho"));

            add(MakeGear("w1m_t3_espada_magma_quebrada", "Lâmina de Magma Fraturada", "Espada de rocha basáltica fraturada por veios incandescentes de lava viva.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1460, 3.0f, 1, 1, 35, 2,
                atk: 52, mag: 14, str: 7, crit: 0.09f, hit: 0.07f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t3_espada_magma_quebrada",
                special: "22% de chance de aplicar Queimadura (Burn) de magma.", thumb: "Textures/UI/Items/w1m_t3_espada_magma_quebrada"));

            add(MakeGear("w1m_t3_espada_coral_sangue", "Espada de Coral Carmesim", "Lâmina orgânica de coral vermelho-sangue sobre empunhadura de osso fossilizado.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1490, 2.8f, 1, 1, 35, 2,
                atk: 50, mag: 18, hp: 55, str: 6, dex: 5, crit: 0.10f, hit: 0.08f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t3_espada_coral_sangue",
                special: "Drena 5% do dano físico causado como cura de HP.", thumb: "Textures/UI/Items/w1m_t3_espada_coral_sangue"));

            add(MakeGear("w1m_t4_espada_esqueleto", "Espada da Espinha Necrótica", "Espada Lendária forjada em vértebras fossilizadas e plasma violeta coroada por um crânio.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 3780, 3.2f, 1, 1, 55, 3,
                atk: 78, mag: 30, str: 9, dex: 7, crit: 0.13f, hit: 0.10f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t4_espada_esqueleto",
                special: "Golpes críticos reduzem a DEF do alvo em -15% por 6s.", thumb: "Textures/UI/Items/w1m_t4_espada_esqueleto"));

            // --- BLOCO B: MAÇAS & MACHADINHAS 1 MÃO (OneHandMelee · 5 modelos) ---
            add(MakeGear("w1m_t1_maca_fungo_lunar", "Maça de Fungo Bioluminescente", "Clava orgânica de cogumelo lunar com esporos ciano brilhantes de impacto contundente.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 175, 2.6f, 1, 1, 1, 0,
                atk: 16, mag: 5, hp: 20, sta: 2, hit: 0.04f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t1_maca_fungo_lunar", thumb: "Textures/UI/Items/w1m_t1_maca_fungo_lunar"));

            add(MakeGear("w1m_t1_machadinha_mercurio", "Machadinha de Metal Líquido", "Machadinha compacta fundida em liga cromada espelhada de alta densidade.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 185, 2.8f, 1, 1, 1, 0,
                atk: 18, str: 3, crit: 0.05f, hit: 0.04f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t1_machadinha_mercurio", thumb: "Textures/UI/Items/w1m_t1_machadinha_mercurio"));

            add(MakeGear("w1m_t2_machadinha_fossil", "Machadinha Fóssil de Amonite", "Lâmina pesada incrustada com espiral de crustáceo pré-histórico de energia turquesa.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 550, 3.1f, 1, 1, 15, 1,
                atk: 32, def: 6, str: 5, sta: 3, crit: 0.06f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t2_machadinha_fossil", thumb: "Textures/UI/Items/w1m_t2_machadinha_fossil"));

            add(MakeGear("w1m_t3_maca_lagrimas_ouro", "Maça das Lágrimas Douradas", "Cetro contundente esculpido em busto de pedra antiga vertendo lágrimas de ouro puro.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1520, 3.4f, 1, 1, 35, 2,
                atk: 46, mag: 26, mp: 45, str: 5, intel: 7, crit: 0.08f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t3_maca_lagrimas_ouro",
                special: "+15% dano sagrado contra criaturas abissais e +10% SOB.", thumb: "Textures/UI/Items/w1m_t3_maca_lagrimas_ouro"));

            add(MakeGear("w1m_t3_maca_sino_vazio", "Maça Sino do Abismo", "Maça cerimonial de obsidiana em forma de sino pesado que ressoa ondas de choque.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1480, 3.6f, 1, 1, 35, 2,
                atk: 51, mag: 16, str: 7, sta: 5, crit: 0.07f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.OneHandMelee,
                modelPath: "Models/Weapons/w1m_t3_maca_sino_vazio",
                special: "18% de chance de aplicar Atordoamento breve (Stun) no impacto.", thumb: "Textures/UI/Items/w1m_t3_maca_sino_vazio"));

            // --- BLOCO C: ESPADÕES, MACHADOS & MARRETAS 2 MÃOS (TwoHandMelee · 8 modelos) ---
            add(MakeGear("w2m_t1_marreta_forja_solar", "Marreta de Forja Industrial", "Martelo pesado de 2 mãos com cabeça de bigorna e núcleo térmico laranja de oficina espacial.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 220, 6.0f, 1, 2, 1, 0,
                atk: 24, str: 4, sta: 2, crit: 0.04f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t1_marreta_forja_solar", thumb: "Textures/UI/Items/w2m_t1_marreta_forja_solar"));

            add(MakeGear("w2m_t2_marreta_gravidade", "Marreta Quântica de Impacto", "Bloco maciço de titânio equipado com propulsor violeta traseiro para golpes esmagadores.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 640, 6.8f, 1, 2, 15, 1,
                atk: 45, str: 7, sta: 5, hp: 50, crit: 0.06f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t2_marreta_gravidade",
                special: "Impactos pesados empurram inimigos comuns e quebram guarda.", thumb: "Textures/UI/Items/w2m_t2_marreta_gravidade"));

            add(MakeGear("w2m_t2_machado_gelo_glacial", "Machado de Cristal Glacial", "Machado de 2 mãos com lâmina translúcida de gelo eterno forjada sobre rocha gélida.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 635, 6.2f, 1, 2, 15, 1,
                atk: 43, mag: 12, str: 6, sta: 4, crit: 0.07f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t2_machado_gelo_glacial",
                special: "20% de chance de aplicar Lentidão Glacial (Slow) por 4s.", thumb: "Textures/UI/Items/w2m_t2_machado_gelo_glacial"));

            add(MakeGear("w2m_t3_espada_brasa_vulcanica", "Espadão da Brasa Vulcânica", "Lâmina larga de 2 mãos em basalto negro rasgado por fissuras de fogo vulcânico intenso.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1790, 6.8f, 1, 2, 35, 2,
                atk: 72, mag: 18, str: 11, sta: 6, crit: 0.09f, hit: 0.06f, wKind: WeaponKind.Sword, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t3_espada_brasa_vulcanica",
                special: "25% de chance de incendiar o alvo causando dano contínuo de fogo.", thumb: "Textures/UI/Items/w2m_t3_espada_brasa_vulcanica"));

            add(MakeGear("w2m_t3_machado_presa_predador", "Machado Presa do Predador", "Machado biomecânico de 2 mãos com fio curvo guarnecido de presas afiadas em metal esverdeado.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1810, 7.1f, 1, 2, 35, 2,
                atk: 74, str: 12, dex: 4, crit: 0.11f, hit: 0.06f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t3_machado_presa_predador",
                special: "Acertos críticos causam Sangramento profundo por 5s.", thumb: "Textures/UI/Items/w2m_t3_machado_presa_predador"));

            add(MakeGear("w2m_t4_machado_mariposa_eclipse", "Machado Duplo da Mariposa Cósmica", "Machado Lendário de lâminas duplas esculpidas em asas de mariposa negra com olhos solares.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4450, 6.9f, 1, 2, 55, 3,
                atk: 106, mag: 32, str: 14, dex: 8, crit: 0.14f, hit: 0.09f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t4_machado_mariposa_eclipse",
                special: "Golpes giratórios atingem inimigos adjacentes com +20% dano.", thumb: "Textures/UI/Items/w2m_t4_machado_mariposa_eclipse"));

            add(MakeGear("w2m_t4_martelo_tubarao_abissal", "Martelo do Tubarão Abissal", "Martelo Lendário de 2 mãos forjado em crânio de tubarão-martelo com gemas safira laterais.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4520, 7.6f, 1, 2, 55, 3,
                atk: 110, def: 14, hp: 110, str: 16, sta: 10, crit: 0.12f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t4_martelo_tubarao_abissal",
                special: "Esmaga armaduras ignorando 22% da DEF física do alvo.", thumb: "Textures/UI/Items/w2m_t4_martelo_tubarao_abissal"));

            add(MakeGear("w2m_t4_totem_tres_senhores", "Totem dos Três Senhores Estelares", "Maça Lendária de 2 mãos empilhando três cabeças alienígenas ancestrais com chifres de guerra.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Legendary, 4580, 7.2f, 1, 2, 55, 3,
                atk: 102, mag: 44, mp: 80, str: 13, intel: 10, sta: 8, crit: 0.12f, wKind: WeaponKind.Axe, wCat: WeaponCombatCategory.TwoHandMelee, twoHanded: true,
                modelPath: "Models/Weapons/w2m_t4_totem_tres_senhores",
                special: "Cada 3º golpe libera pulso arcano-físico em área.", thumb: "Textures/UI/Items/w2m_t4_totem_tres_senhores"));

            // --- BLOCO D: PISTOLAS, GRIMÓRIOS & CETRO 1 MÃO (OneHandRanged · 7 modelos) ---
            add(MakeGear("w1r_t1_pistola_caracol_acido", "Pistola Bio-Caracol Ácida", "Arma orgânica de 1 mão com câmara em espiral de concha que dispara jatos corrosivos.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 180, 1.9f, 1, 1, 1, 0,
                atk: 14, dex: 3, range: 3, crit: 0.05f, hit: 0.07f, wKind: WeaponKind.DualPistols, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t1_pistola_caracol_acido", thumb: "Textures/UI/Items/w1r_t1_pistola_caracol_acido"));

            add(MakeGear("w1r_t2_pistola_polvo_tinta", "Pistola Polvo Nebuloso", "Blaster cefalópode violeta de 1 mão cujos tentáculos estabilizam disparos rápidos de plasma.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 540, 2.0f, 1, 1, 15, 1,
                atk: 27, mag: 10, dex: 5, spd: 1, range: 4, crit: 0.08f, hit: 0.09f, wKind: WeaponKind.DualPistols, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t2_pistola_polvo_tinta",
                special: "15% de chance de cegar brevemente o alvo com névoa escura.", thumb: "Textures/UI/Items/w1r_t2_pistola_polvo_tinta"));

            add(MakeGear("w1r_t3_pistola_coracao_carmesim", "Pistola do Coração Carmesim", "Revólver biomecânico de cano duplo carmesim pulsando com núcleo cardíaco de alta cadência.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1510, 2.2f, 1, 1, 35, 2,
                atk: 48, mag: 16, dex: 8, spd: 2, range: 4, crit: 0.12f, hit: 0.11f, wKind: WeaponKind.DualPistols, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t3_pistola_coracao_carmesim",
                special: "Disparos críticos aceleram a recarga das habilidades em -1s.", thumb: "Textures/UI/Items/w1r_t3_pistola_coracao_carmesim"));

            add(MakeGear("w1r_t1_grimorio_mumia", "Grimório das Faixas Antigas", "Tomo arcano de 1 mão envolto em ataduras milenares seladas com osso rúnico.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 175, 1.6f, 1, 1, 1, 0,
                atk: 6, mag: 16, mp: 25, intel: 3, range: 4, hit: 0.06f, wKind: WeaponKind.Spellbook, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t1_grimorio_mumia", thumb: "Textures/UI/Items/w1r_t1_grimorio_mumia"));

            add(MakeGear("w1r_t2_grimorio_colmeia_dourada", "Grimório da Colmeia Dourada", "Tomo hexagonal de ouro e âmbar coroado pela abelha-rainha que amplifica feitiços de suporte.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 560, 1.8f, 1, 1, 15, 1,
                atk: 10, mag: 32, mp: 45, intel: 6, sta: 3, range: 4, hit: 0.08f, wKind: WeaponKind.Spellbook, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t2_grimorio_colmeia_dourada",
                special: "+15% potência em magias de cura e regeneração de MP.", thumb: "Textures/UI/Items/w1r_t2_grimorio_colmeia_dourada"));

            add(MakeGear("w1r_t3_grimorio_olho_abissal", "Grimório do Olho Abissal", "Tomo de pedra negra viva cujo olho violeta canaliza rajadas concentradas de magia sombria.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1540, 1.9f, 1, 1, 35, 2,
                atk: 14, mag: 54, mp: 65, intel: 9, range: 5, crit: 0.10f, hit: 0.10f, wKind: WeaponKind.Spellbook, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t3_grimorio_olho_abissal",
                special: "Feitiços têm 20% de chance de aplicar Fraqueza Mágica (-15% MDEF).", thumb: "Textures/UI/Items/w1r_t3_grimorio_olho_abissal"));

            add(MakeGear("w1r_t3_varinha_mao_luz", "Cetro da Mão Luminosa", "Cetro arcano de 1 mão em madeira rúnica ciano segurando uma esfera pura de luz estelar.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1560, 2.0f, 1, 1, 35, 2,
                atk: 16, mag: 56, mp: 70, intel: 10, spd: 1, range: 5, crit: 0.09f, hit: 0.11f, wKind: WeaponKind.AntimatterOrb, wCat: WeaponCombatCategory.OneHandRanged,
                modelPath: "Models/Weapons/w1r_t3_varinha_mao_luz",
                special: "Orbes de luz reduzem o custo de MP das magias em -10%.", thumb: "Textures/UI/Items/w1r_t3_varinha_mao_luz"));

            // --- BLOCO E: ARCOS, RIFLES & CAJADO 2 MÃOS (TwoHandRanged · 7 modelos) ---
            add(MakeGear("w2r_t1_arco_ossos_primitivo", "Arco de Ossos Primitivos", "Arco leve de 2 mãos amarrado em ossos antigos para caçadas de longa distância.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 190, 2.9f, 1, 2, 1, 0,
                atk: 19, dex: 4, range: 5, crit: 0.06f, hit: 0.08f, wKind: WeaponKind.Bow, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t1_arco_ossos_primitivo", thumb: "Textures/UI/Items/w2r_t1_arco_ossos_primitivo"));

            add(MakeGear("w2r_t2_arco_galhada_ancestral", "Arco de Galhada Ancestral", "Arco esculpido em chifres de alce gigante com membranas translúcidas de éter esmeralda.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 610, 3.3f, 1, 2, 15, 1,
                atk: 39, mag: 10, dex: 7, range: 6, crit: 0.09f, hit: 0.11f, wKind: WeaponKind.Bow, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t2_arco_galhada_ancestral",
                special: "+12% dano contra monstros bestiais e alados.", thumb: "Textures/UI/Items/w2r_t2_arco_galhada_ancestral"));

            add(MakeGear("w2r_t3_arco_escorpiao_veneno", "Arco do Escorpião Venenoso", "Arco quitinoso negro coroado por ferrão de escorpião com glândula de veneno violeta.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1720, 3.5f, 1, 2, 35, 2,
                atk: 66, mag: 16, dex: 10, spd: 2, range: 6, crit: 0.13f, hit: 0.13f, wKind: WeaponKind.Bow, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t3_arco_escorpiao_veneno",
                special: "Flechas têm 25% de chance de aplicar Veneno Letal cumulativo.", thumb: "Textures/UI/Items/w2r_t3_arco_escorpiao_veneno"));

            add(MakeGear("w2r_t1_rifle_repeticao_laton", "Espingarda Tripla de Latão", "Espingarda clássica de 2 mãos com três canos de latão dourado e coronha entalhada.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Normal, 210, 4.4f, 1, 2, 1, 0,
                atk: 21, dex: 3, range: 5, crit: 0.07f, hit: 0.08f, wKind: WeaponKind.Rifle, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t1_rifle_repeticao_laton", thumb: "Textures/UI/Items/w2r_t1_rifle_repeticao_laton"));

            add(MakeGear("w2r_t2_rifle_sonoro_osso", "Rifle Sonoro de Espinha", "Canhão acústico de 2 mãos em bronze com coronha de vértebras que dispara ondas sônicas ciano.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Rare, 625, 4.6f, 1, 2, 15, 1,
                atk: 38, mag: 14, dex: 6, range: 6, crit: 0.09f, hit: 0.11f, wKind: WeaponKind.Rifle, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t2_rifle_sonoro_osso",
                special: "Disparos sônicos empurram levemente inimigos próximos.", thumb: "Textures/UI/Items/w2r_t2_rifle_sonoro_osso"));

            add(MakeGear("w2r_t3_rifle_arraia_estelar", "Rifle Arraia Estelar", "Rifle aerodinâmico de 2 mãos com asas de arraia metálica e canhão frontal de plasma ciano.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1740, 4.7f, 1, 2, 35, 2,
                atk: 68, mag: 14, dex: 11, spd: 2, range: 7, crit: 0.14f, hit: 0.15f, wKind: WeaponKind.Rifle, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t3_rifle_arraia_estelar",
                special: "Disparos perfuram 18% da DEF física a longa distância.", thumb: "Textures/UI/Items/w2r_t3_rifle_arraia_estelar"));

            add(MakeGear("w2r_t3_cajado_mao_destruicao", "Cajado da Mão Incandescente", "Cajado longo de 2 mãos em pedra vulcânica cuja garra aprisiona uma esfera de fogo destrutivo.",
                EquipmentSlot.Weapon, EquipmentRarityTier.Epic, 1760, 3.3f, 1, 2, 35, 2,
                atk: 20, mag: 72, mp: 85, intel: 11, range: 6, crit: 0.12f, hit: 0.11f, wKind: WeaponKind.Staff, wCat: WeaponCombatCategory.TwoHandRanged, twoHanded: true,
                modelPath: "Models/Weapons/w2r_t3_cajado_mao_destruicao",
                special: "+18% dano em magias de Fogo e explosões de área.", thumb: "Textures/UI/Items/w2r_t3_cajado_mao_destruicao"));

            // --- BLOCO F: ESCUDOS 3D (ShieldOffHand · 5 modelos T1..T5) ---
            add(MakeGear("esc_t1_escotilha_blindada", "Escudo Escotilha Blindada", "Escudo pesado improvisado de uma porta blindada de nave espacial com visor reforçado.",
                EquipmentSlot.Shield, EquipmentRarityTier.Normal, 175, 4.6f, 2, 2, 1, 0,
                def: 15, mdef: 6, hp: 35, sta: 2, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t1_escotilha_blindada", thumb: "Textures/UI/Items/esc_t1_escotilha_blindada"));

            add(MakeGear("esc_t2_casco_tartaruga_viva", "Escudo Casco da Tartaruga Viva", "Carapaça colossal coberta por musgo, pedras e uma nascente cristalina de vitalidade.",
                EquipmentSlot.Shield, EquipmentRarityTier.Rare, 540, 4.8f, 2, 2, 15, 1,
                def: 27, mdef: 16, hp: 85, sta: 5, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t2_casco_tartaruga_viva",
                special: "Regenera +2% de HP máximo fora de combate e reduz dano físico.", thumb: "Textures/UI/Items/esc_t2_casco_tartaruga_viva"));

            add(MakeGear("esc_t3_olho_observador", "Escudo Olho do Observador", "Escudo circular escamoso com um olho dourado vivo que vigia e desvia golpes inimigos.",
                EquipmentSlot.Shield, EquipmentRarityTier.Epic, 1480, 5.0f, 2, 2, 35, 2,
                def: 48, mdef: 36, hp: 145, sta: 8, intel: 4, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t3_olho_observador",
                special: "+12% chance de bloqueio mágico e reflete 10% do dano arcano.", thumb: "Textures/UI/Items/esc_t3_olho_observador"));

            add(MakeGear("esc_t4_sarcofago_farao", "Escudo-Torre do Sarcófago Real", "Escudo-torre Lendário entalhado em ouro e basalto egípcio que protege todo o corpo.",
                EquipmentSlot.Shield, EquipmentRarityTier.Legendary, 3950, 6.2f, 2, 2, 55, 3,
                def: 78, mdef: 58, hp: 260, sta: 13, str: 5, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t4_sarcofago_farao",
                special: "Concede imunidade a empurrões e +15% resistência a maldições.", thumb: "Textures/UI/Items/esc_t4_sarcofago_farao"));

            add(MakeGear("esc_t5_baluarte_cranio_abissal", "Baluarte do Crânio Abissal", "Escudo-torre Ultra Lendário forjado em crânio demoníaco com chifres e orbe solar ardente.",
                EquipmentSlot.Shield, EquipmentRarityTier.UltraLegendary, 9600, 6.8f, 2, 2, 75, 4,
                def: 114, mdef: 84, hp: 390, str: 10, sta: 18, wKind: WeaponKind.Shield, wCat: WeaponCombatCategory.ShieldOffHand,
                modelPath: "Models/Weapons/esc_t5_baluarte_cranio_abissal",
                special: "Bloquear ataques dispara onda de fogo que reduz o ATK do atacante em -15%.", thumb: "Textures/UI/Items/esc_t5_baluarte_cranio_abissal"));
        }
    }
}
