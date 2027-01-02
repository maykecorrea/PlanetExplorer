using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Tier dedicada "ÚNICO DE CHEFE" (<see cref="EquipmentRarityTier.BossUnique"/>):
    /// - NUNCA pode ser listada à venda em nenhuma loja NPC (Anão de Koor, Nave-Mãe, Lojas Planetárias, rotações 24h ou estoque manual).
    /// - NUNCA entra em "VENDER SUCATA" (proteção anti-venda acidental de troféus e equipamentos de Chefe).
    /// - NUNCA dropa de monstros comuns (Soldado) ou elites (General), nem entra em pools globais de mobs ou baús planetários comuns.
    /// - Dropa EXCLUSIVAMENTE ao derrotar Chefes (<see cref="MonsterCombatRank.UniqueBoss"/> / <c>IsBoss == true</c>).
    /// </summary>
    public static class BossUniqueItemRules
    {
        public const string TierLabelPt = "ÚNICO DE CHEFE";
        public const string TierLabelEn = "BOSS UNIQUE";
        public const string TierBadgePt = "★ ÚNICO DE CHEFE";
        public const string TierBadgeEn = "★ BOSS UNIQUE";
        public const string NoteBossOnlyPt = "Exclusivo de Chefe · Nunca vendido em lojas";
        public const string NoteBossOnlyEn = "Boss-exclusive drop · Never sold in shops";

        /// <summary>Cor primária Carmesim Imperial (#F53D5C) do selo Único de Chefe.</summary>
        public const float PrimaryR = 0.96f, PrimaryG = 0.24f, PrimaryB = 0.36f;
        /// <summary>Cor de acento Ouro Soberano (#FFCC47) para bordas e filigranas do selo Único de Chefe.</summary>
        public const float GoldAccentR = 1.00f, GoldAccentG = 0.80f, GoldAccentB = 0.28f;
        /// <summary>Fundo veludo carmesim real (#420A17) para cards e badges Único de Chefe.</summary>
        public const float BgR = 0.26f, BgG = 0.04f, BgB = 0.09f;

        public const int HexPrimary = 0xF53D5C;
        public const int HexGold = 0xFFCC47;
        public const int HexGlow = 0xFF6B4A;

        // IDs canônicos de itens exclusivos de Chefes (incluindo os 3 drops de combate de Vael-Mora + catálogo curado de Chefes).
        public const string EscamaTrifasicaId = "drop_escama_trifasica";
        public const string NucleoCascaVidroId = "drop_nucleo_casca_vidro";
        public const string AmostraPlasmaEstelarId = "drop_amostra_plasma_estelar";
        public const string AmpulhetaVaelId = "boss_ampulheta_vael";
        public const string CoracaoMagmaColossoId = "boss_coracao_magma_colosso";
        public const string LaminaCarapacaColossoId = "boss_lamina_carapaca_colosso";
        public const string AnelMicelioSoberanoId = "boss_anel_micelio_soberano";
        public const string ColarEspelhoLeviataId = "boss_colar_espelho_leviata";
        public const string EscudoFornalhaKargosId = "boss_escudo_fornalha_kargos";
        public const string DiademaPrismaNoZeroId = "boss_diadema_prisma_nozero";
        public const string NucleoRelojoeiroHidraId = "boss_nucleo_relojoeiro_hidra";
        public const string CoroaOraculoMiragemId = "boss_coroa_oraculo_miragem";
        public const string ManoplasSoberanaVyrId = "boss_manoplas_soberana_vyr";
        public const string AnelSingularidadeFendaId = "boss_anel_singularidade_fenda";
        public const string BaluarteEclipseEternoId = "boss_baluarte_eclipse_eterno";
        public const string MedalhaoEterMalakorId = "boss_medalhao_eter_malakor";

        private static readonly HashSet<string> BossExclusiveIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            EscamaTrifasicaId,
            NucleoCascaVidroId,
            AmostraPlasmaEstelarId,
            AmpulhetaVaelId,
            CoracaoMagmaColossoId,
            LaminaCarapacaColossoId,
            AnelMicelioSoberanoId,
            ColarEspelhoLeviataId,
            EscudoFornalhaKargosId,
            DiademaPrismaNoZeroId,
            NucleoRelojoeiroHidraId,
            CoroaOraculoMiragemId,
            ManoplasSoberanaVyrId,
            AnelSingularidadeFendaId,
            BaluarteEclipseEternoId,
            MedalhaoEterMalakorId
        };

        private static readonly Dictionary<string, string> DefaultBossSourceByItemId =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [EscamaTrifasicaId] = "vaelmora_serpente_tres_cabecas",
                [NucleoCascaVidroId] = "vaelmora_gigante_arvore",
                [AmostraPlasmaEstelarId] = "vaelmora_slime_cosmico",
                [AmpulhetaVaelId] = "vaelmora_boss_vael",
                [CoracaoMagmaColossoId] = "khardun_crust_devourer",
                [LaminaCarapacaColossoId] = "khardun_crust_devourer",
                [AnelMicelioSoberanoId] = "shroom_warden_alpha",
                [ColarEspelhoLeviataId] = "vaelmora_glass_hydra",
                [EscudoFornalhaKargosId] = "ferrum_iron_general",
                [DiademaPrismaNoZeroId] = "nozero_prism_architect",
                [NucleoRelojoeiroHidraId] = "monster_mechanical_dragon",
                [CoroaOraculoMiragemId] = "mirage_psychic_parasite",
                [ManoplasSoberanaVyrId] = "vyr_corrupted_alchemist",
                [AnelSingularidadeFendaId] = "rift_void_dreadnought",
                [BaluarteEclipseEternoId] = "eclipse_umbral_warden",
                [MedalhaoEterMalakorId] = "malakor_sovereign_eclipse"
            };

        private static readonly Dictionary<string, string[]> BossSourceAliasesByItemId =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                [AnelSingularidadeFendaId] = new[]
                {
                    "rift_void_dreadnought",
                    "fenda_dark_cruiser_commander"
                },
                [BaluarteEclipseEternoId] = new[]
                {
                    "eclipse_umbral_warden",
                    "eclipse_bicephalous_vanguard",
                    "nevoa_imperial_dreadnought_captain"
                },
                [MedalhaoEterMalakorId] = new[]
                {
                    "malakor_sovereign_eclipse",
                    "boss_arquiteto_malakor"
                }
            };

        /// <summary>Todos os IDs canônicos exclusivos de Chefes registrados na tier ÚNICO DE CHEFE.</summary>
        public static IEnumerable<string> AllBossExclusiveIds => BossExclusiveIds;

        /// <summary>
        /// Verifica se <paramref name="speciesId"/> (ou seu alias canônico no Bestiário) é o Chefe fonte
        /// oficial do item <see cref="EquipmentRarityTier.BossUnique"/> informado.
        /// </summary>
        public static bool IsBossSourceSpeciesForItem(string itemId, string speciesId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(speciesId))
                return false;

            string cleanItem = itemId.Trim();
            string cleanSpecies = speciesId.Trim();
            string canonicalSpecies = MonsterBestiaryCodex.ResolveCanonicalSpeciesId(cleanSpecies);

            if (DefaultBossSourceByItemId.TryGetValue(cleanItem, out string defaultSrc))
            {
                if (string.Equals(defaultSrc, cleanSpecies, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(defaultSrc, canonicalSpecies, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (BossSourceAliasesByItemId.TryGetValue(cleanItem, out string[] aliases))
            {
                for (int i = 0; i < aliases.Length; i++)
                {
                    if (string.Equals(aliases[i], cleanSpecies, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(aliases[i], canonicalSpecies, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Retorna o primeiro ID de item <see cref="EquipmentRarityTier.BossUnique"/> associado ao Chefe informado
        /// (suporta os aliases canônicos das Fases 7–10). Retorna null para monstros comuns/elites.
        /// </summary>
        public static string GetCanonicalBossUniqueItemIdForSpecies(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            string cleanSpecies = speciesId.Trim();
            string canonicalSpecies = MonsterBestiaryCodex.ResolveCanonicalSpeciesId(cleanSpecies);

            foreach (var kv in BossSourceAliasesByItemId)
            {
                var list = kv.Value;
                for (int i = 0; i < list.Length; i++)
                {
                    if (string.Equals(list[i], cleanSpecies, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(list[i], canonicalSpecies, StringComparison.OrdinalIgnoreCase))
                        return kv.Key;
                }
            }

            foreach (var kv in DefaultBossSourceByItemId)
            {
                if (string.Equals(kv.Value, cleanSpecies, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(kv.Value, canonicalSpecies, StringComparison.OrdinalIgnoreCase))
                    return kv.Key;
            }

            return null;
        }

        /// <summary>Aplica automaticamente as flags e a raridade <see cref="EquipmentRarityTier.BossUnique"/> ao registrar no ItemCatalog.</summary>
        public static void ApplyFlags(ItemDefinition def)
        {
            if (def == null || string.IsNullOrEmpty(def.Id)) return;

            bool isKnownBossId = BossExclusiveIds.Contains(def.Id);
            bool flagged = isKnownBossId
                || def.IsBossExclusive
                || def.RarityTier == EquipmentRarityTier.BossUnique
                || !string.IsNullOrEmpty(def.BossSourceSpeciesId);

            if (!flagged) return;

            def.IsBossExclusive = true;
            def.RarityTier = EquipmentRarityTier.BossUnique;
            if (string.IsNullOrEmpty(def.BossSourceSpeciesId) && DefaultBossSourceByItemId.TryGetValue(def.Id, out string src))
                def.BossSourceSpeciesId = src;
        }

        public static bool IsBossExclusive(ItemDefinition def)
        {
            if (def == null) return false;
            return def.IsBossExclusive
                || def.RarityTier == EquipmentRarityTier.BossUnique
                || (!string.IsNullOrEmpty(def.Id) && BossExclusiveIds.Contains(def.Id));
        }

        public static bool IsBossExclusive(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            if (BossExclusiveIds.Contains(itemId)) return true;
            var def = ItemCatalog.Get(itemId);
            return IsBossExclusive(def);
        }

        /// <summary>Regra estrita de loja: itens exclusivos de Chefe NUNCA podem aparecer à venda em nenhuma loja NPC.</summary>
        public static bool CanAppearInShopForSale(ItemDefinition def)
        {
            return def != null && !IsBossExclusive(def);
        }

        /// <summary>Sobrecarga por ID para filtrar entradas legadas/injetadas antes mesmo de carregar a definição.</summary>
        public static bool CanAppearInShopForSale(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            if (BossExclusiveIds.Contains(itemId)) return false;
            var def = ItemCatalog.Get(itemId);
            return def == null || !IsBossExclusive(def);
        }

        /// <summary>Regra estrita de sucata: itens de Chefe NUNCA entram em "VENDER SUCATA".</summary>
        public static bool CanBeQuickSoldAsJunk(ItemDefinition def) => def != null && !IsBossExclusive(def);

        /// <summary>Regra estrita de baús comuns: itens de Chefe NUNCA entram em baús planetários comuns.</summary>
        public static bool CanDropInRegularChest(ItemDefinition def) => def != null && !IsBossExclusive(def);

        public static bool CanDropInRegularChest(string itemId) => !IsBossExclusive(itemId);

        /// <summary>Regra estrita de drop de monstro: SOMENTE Chefes (UniqueBoss / IsBoss) podem dropar itens BossUnique.</summary>
        public static bool CanDropFromRank(MonsterCombatRank rank, bool isBossFlag = false)
        {
            return rank == MonsterCombatRank.UniqueBoss || isBossFlag;
        }

        /// <summary>Avalia se um monstro do Bestiário (com possível override de patente) tem permissão para dropar itens BossUnique.</summary>
        public static bool CanDropFromMonster(BestiaryMonsterEntry entry, MonsterCombatRank? rankOverride = null)
        {
            if (rankOverride.HasValue)
                return rankOverride.Value == MonsterCombatRank.UniqueBoss;
            if (entry == null)
                return false;
            return entry.IsBoss || entry.Rank == MonsterCombatRank.UniqueBoss;
        }

        /// <summary>Valida se um item específico pode dropar do monstro informado (bloqueia qualquer BossUnique em mobs comuns/elites).</summary>
        public static bool CanItemDropFromMonster(string itemId, BestiaryMonsterEntry entry, MonsterCombatRank? rankOverride = null)
        {
            if (!IsBossExclusive(itemId)) return true;
            return CanDropFromMonster(entry, rankOverride);
        }

        public static string TierLabel(bool pt) => pt ? TierLabelPt : TierLabelEn;
        public static string TierBadge(bool pt) => pt ? TierBadgePt : TierBadgeEn;
        public static string BossOnlyNote(bool pt) => pt ? NoteBossOnlyPt : NoteBossOnlyEn;

        public static string ShopBuyRefusal(ItemDefinition def, bool pt)
        {
            string n = def?.Name ?? "?";
            return pt
                ? $"{n} é um item Único de Chefe e nunca é vendido em lojas — apenas dropa de Chefes."
                : $"{n} is a Boss Unique item and is never sold in shops — it only drops from Bosses.";
        }

        /// <summary>
        /// Registra o catálogo curado de relíquias e equipamentos exclusivos de Chefes (tier ÚNICO DE CHEFE).
        /// Todos possuem ícones reais em Resources/Textures/UI/Items/, nunca aparecem em lojas e só dropam de seus Chefes.
        /// </summary>
        public static void RegisterCuratedBossUniqueItems(Action<ItemDefinition> add)
        {
            if (add == null) return;

            // 1. Terra Nova — Guardião Micélio Alfa (Lv. 8-10)
            add(new ItemDefinition
            {
                Id = AnelMicelioSoberanoId,
                Name = "Anel do Micélio Soberano",
                Description = "Relíquia exclusiva do Guardião Micélio Alfa: anel bioluminescente que fortalece vigor e resistências.",
                SpecialEffect = "Drop exclusivo de Chefe: +8% Resistência Elemental e +10% Resistência a Efeitos.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "shroom_warden_alpha",
                BasePrice = 1200,
                MaxStack = 1,
                Weight = 0.25f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 8,
                GemSlots = 2,
                BonusSta = 4,
                BonusDef = 6,
                BonusMaxHp = 40,
                BonusElementalResistPercent = 0.08f,
                BonusDebuffResistPercent = 0.10f,
                ThumbnailResourcePath = "Textures/UI/Items/anl_t2_anel_foco_ciano"
            });

            // 2. Khar-Dûn — Colosso Caranguejo Cósmico das Espadas (Lv. 6-10)
            add(new ItemDefinition
            {
                Id = LaminaCarapacaColossoId,
                Name = "Lâmina-Carapaça do Colosso das Espadas",
                Description = "Espada única forjada de uma das lâminas cravadas no Colosso Caranguejo Cósmico de Khar-Dûn.",
                SpecialEffect = "Drop exclusivo de Chefe: corte sísmico de alta penetração com vigor cristalino.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Sword,
                WeaponCategory = WeaponCombatCategory.OneHandMelee,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "khardun_crust_devourer",
                VisualAssetId = "wpn_t4_espada_1m",
                ResourceModelPath = "Models/Weapons/wpn_t4_espada_1m",
                BasePrice = 1850,
                MaxStack = 1,
                Weight = 3.2f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 15,
                GemSlots = 2,
                BonusAtk = 35,
                BonusDef = 8,
                BonusMaxHp = 35,
                BonusCritChance = 0.10f,
                ThumbnailResourcePath = "Textures/UI/Items/wpn_t4_espada_1m"
            });

            add(new ItemDefinition
            {
                Id = CoracaoMagmaColossoId,
                Name = "Coração de Magma do Colosso",
                Description = "Núcleo vulcânico pulsante arrancado do Colosso Caranguejo Cósmico das Espadas em Khar-Dûn.",
                Category = ItemCategory.MonsterDrop,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "khardun_crust_devourer",
                BasePrice = 1100,
                MaxStack = 1,
                Weight = 0.45f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 8,
                ThumbnailResourcePath = "Textures/UI/Items/gem_rubi_t6"
            });

            // 3. Vael-Mora — Boss VAEL (Mestre do Tempo) + Leviatã de Vidro de Vael-Mora (Lv. 20-24)
            add(new ItemDefinition
            {
                Id = AmpulhetaVaelId,
                Name = "Ampulheta Estilhaçada de Vael",
                Description = "Relíquia temporal exclusiva de Vael, o Mestre do Tempo: condensa ecos do Passado e Presente.",
                Category = ItemCategory.MonsterDrop,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "vaelmora_boss_vael",
                BasePrice = 2400,
                MaxStack = 1,
                Weight = 0.35f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 20,
                ThumbnailResourcePath = "Textures/UI/Items/gem_diamante_t6"
            });

            add(new ItemDefinition
            {
                Id = ColarEspelhoLeviataId,
                Name = "Colar Espelho do Leviatã de Vidro",
                Description = "Amuleto prismático exclusivo do Leviatã de Vidro de Vael-Mora que refrata feixes arcanos.",
                SpecialEffect = "Drop exclusivo de Chefe: +10% Resistência Elemental e grande reserva de Mana.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Necklace,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "vaelmora_glass_hydra",
                BasePrice = 2600,
                MaxStack = 1,
                Weight = 0.30f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 20,
                GemSlots = 2,
                BonusMag = 16,
                BonusMDef = 10,
                BonusMaxMp = 50,
                BonusElementalResistPercent = 0.10f,
                ThumbnailResourcePath = "Textures/UI/Items/col_t3_amuleto_constelacao"
            });

            // 4. Ferrum-IX — General Blindado Kargos (Lv. 30-34)
            add(new ItemDefinition
            {
                Id = EscudoFornalhaKargosId,
                Name = "Égide da Fornalha de Kargos",
                Description = "Escudo termoblindado exclusivo do General Blindado Kargos, forjado nas caldeiras de Ferrum-IX.",
                SpecialEffect = "Drop exclusivo de Chefe: muralha térmica com +12% Resistência Elemental.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Shield,
                WeaponKind = WeaponKind.Shield,
                WeaponCategory = WeaponCombatCategory.ShieldOffHand,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "ferrum_iron_general",
                VisualAssetId = "esc_t3_egide_obsidiana",
                ResourceModelPath = "Models/Weapons/boss_escudo_fornalha_kargos",
                BasePrice = 3400,
                MaxStack = 1,
                Weight = 5.4f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 30,
                GemSlots = 2,
                BonusDef = 30,
                BonusMDef = 18,
                BonusMaxHp = 110,
                BonusElementalResistPercent = 0.12f,
                ThumbnailResourcePath = "Textures/UI/Items/esc_t3_egide_obsidiana"
            });

            // 5. Aetherion / Nó-Zero — Sentinela Prismática de Nó-Zero (Lv. 40-44)
            add(new ItemDefinition
            {
                Id = DiademaPrismaNoZeroId,
                Name = "Diadema Prismático de Nó-Zero",
                Description = "Diadema geométrico exclusivo da Sentinela Prismática de Nó-Zero, amplificando precisão arcana.",
                SpecialEffect = "Drop exclusivo de Chefe: +8% Crítico e +12% Resistência a Efeitos.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Headpiece,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "nozero_prism_architect",
                ResourceModelPath = "Models/Equipment/boss_diadema_prisma_nozero",
                BasePrice = 4800,
                MaxStack = 1,
                Weight = 1.6f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 40,
                GemSlots = 3,
                BonusMag = 24,
                BonusDef = 18,
                BonusMaxMp = 95,
                BonusCritChance = 0.08f,
                BonusDebuffResistPercent = 0.12f,
                ThumbnailResourcePath = "Textures/UI/Items/elm_t3_diadema_astral"
            });

            // 6. Pyros IV — Hidra Mecânica de ANU (Lv. 52-56)
            add(new ItemDefinition
            {
                Id = NucleoRelojoeiroHidraId,
                Name = "Anel Relojoeiro da Hidra de ANU",
                Description = "Anel mecânico-térmico exclusivo da Hidra Mecânica de ANU que acelera cadência e poder híbrido.",
                SpecialEffect = "Drop exclusivo de Chefe: +12% Velocidade de Ataque e +15% Resistência Elemental.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "monster_mechanical_dragon",
                BasePrice = 6400,
                MaxStack = 1,
                Weight = 0.25f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 52,
                GemSlots = 2,
                BonusAtk = 18,
                BonusMag = 18,
                BonusCritChance = 0.10f,
                BonusAttackSpeedPercent = 0.12f,
                BonusElementalResistPercent = 0.15f,
                ThumbnailResourcePath = "Textures/UI/Items/anl_t4_anel_eclipse"
            });

            // 7. Kharak Duna / Miragem — Esfinge de Vidro da Miragem (Lv. 64-68)
            add(new ItemDefinition
            {
                Id = CoroaOraculoMiragemId,
                Name = "Coroa do Oráculo da Miragem",
                Description = "Coroa estelar exclusiva da Esfinge de Vidro da Miragem, canalizando clarividência psíquica.",
                SpecialEffect = "Drop exclusivo de Chefe: +5 Velocidade e +12% Crítico arcano.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Headpiece,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "mirage_psychic_parasite",
                ResourceModelPath = "Models/Equipment/boss_coroa_oraculo_miragem",
                BasePrice = 8900,
                MaxStack = 1,
                Weight = 1.5f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 64,
                GemSlots = 3,
                BonusMag = 36,
                BonusMDef = 26,
                BonusSpeed = 5,
                BonusMaxMp = 140,
                BonusCritChance = 0.12f,
                ThumbnailResourcePath = "Textures/UI/Items/elm_t4_coroa_estelar"
            });

            // 8. Selva de Vyr — Alquimista Corrompido da Ordem / Soberana de Vyr (Lv. 74-78)
            add(new ItemDefinition
            {
                Id = ManoplasSoberanaVyrId,
                Name = "Manoplas da Soberana de Vyr",
                Description = "Manoplas bioluminescentes exclusivas da Soberana de Vyr, imbuídas de vitalidade selvagem.",
                SpecialEffect = "Drop exclusivo de Chefe: +12% Crítico e +18% Resistência a Efeitos.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Gloves,
                AttachToBothSides = true,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "vyr_corrupted_alchemist",
                ResourceModelPath = "Models/Equipment/boss_manoplas_soberana_vyr",
                BasePrice = 11500,
                MaxStack = 1,
                Weight = 1.6f,
                GridWidth = 1,
                GridHeight = 2,
                RequiredLevel = 74,
                GemSlots = 3,
                BonusAtk = 42,
                BonusDef = 28,
                BonusMaxHp = 160,
                BonusCritChance = 0.12f,
                BonusDebuffResistPercent = 0.18f,
                ThumbnailResourcePath = "Textures/UI/Items/luv_t5_luvas_arquiteto"
            });

            // 9. Fenda dos Destroços — Leviatã-Casco da Fenda (Lv. 84-88)
            add(new ItemDefinition
            {
                Id = AnelSingularidadeFendaId,
                Name = "Anel da Singularidade da Fenda",
                Description = "Anel gravitacional exclusivo do Leviatã-Casco da Fenda, dobrando o ritmo de ataque.",
                SpecialEffect = "Drop exclusivo de Chefe: +18% Velocidade de Ataque e +14% Crítico.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "rift_void_dreadnought",
                BasePrice = 15200,
                MaxStack = 1,
                Weight = 0.25f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 84,
                GemSlots = 3,
                BonusAtk = 32,
                BonusMag = 32,
                BonusSpeed = 6,
                BonusCritChance = 0.14f,
                BonusAttackSpeedPercent = 0.18f,
                ThumbnailResourcePath = "Textures/UI/Items/anl_t5_anel_infinito_quantico"
            });

            // 10. Santuário do Eclipse — Guardião Umbral do Santuário (Lv. 93-96)
            add(new ItemDefinition
            {
                Id = BaluarteEclipseEternoId,
                Name = "Baluarte do Eclipse Perpétuo",
                Description = "Escudo supremo exclusivo do Guardião Umbral do Santuário do Eclipse.",
                SpecialEffect = "Drop exclusivo de Chefe: +24% Resistência Elemental e +28% Resistência a Efeitos.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Shield,
                WeaponKind = WeaponKind.Shield,
                WeaponCategory = WeaponCombatCategory.ShieldOffHand,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "eclipse_umbral_warden",
                VisualAssetId = "esc_t6_baluarte_eterno",
                ResourceModelPath = "Models/Weapons/esc_t6_baluarte_eterno",
                BasePrice = 21000,
                MaxStack = 1,
                Weight = 6.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 93,
                GemSlots = 4,
                BonusDef = 68,
                BonusMDef = 48,
                BonusMaxHp = 320,
                BonusElementalResistPercent = 0.24f,
                BonusDebuffResistPercent = 0.28f,
                ThumbnailResourcePath = "Textures/UI/Items/esc_t6_baluarte_eterno"
            });

            // 11. Coração de ANU — Malakor, Soberano do Éter Partido (Lv. 100-105)
            add(new ItemDefinition
            {
                Id = MedalhaoEterMalakorId,
                Name = "Medalhão do Éter Partido de Malakor",
                Description = "Relíquia suprema exclusiva de Malakor, o Soberano do Éter Partido no Coração de ANU.",
                SpecialEffect = "Drop exclusivo de Chefe Supremo: poder cósmico absoluto, +18% Crítico e +25% Resistência Elemental.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Necklace,
                RarityTier = EquipmentRarityTier.BossUnique,
                IsBossExclusive = true,
                BossSourceSpeciesId = "malakor_sovereign_eclipse",
                BasePrice = 32000,
                MaxStack = 1,
                Weight = 0.35f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 100,
                GemSlots = 4,
                BonusAtk = 58,
                BonusMag = 58,
                BonusDef = 36,
                BonusSpeed = 8,
                BonusMaxHp = 280,
                BonusMaxMp = 180,
                BonusCritChance = 0.18f,
                BonusElementalResistPercent = 0.25f,
                ThumbnailResourcePath = "Textures/UI/Items/col_t6_medalhao_borboleta_anu"
            });
        }
    }
}
