using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catalogo completo de localizacao nos 7 idiomas oficiais do Planet Discover
    /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
    /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
    /// <see cref="GameLanguage.AR"/>) para toda a Capital Estelar Aurea-Nexo:
    /// distritos, tags do minimapa, modais de servico, avisos de tregua, validacao de contratos,
    /// cooldown de renovacao, toasts e botao de viagem direta da Nave-Mae.
    /// 100% C# puro em <c>PlanetDiscover.Core</c> (zero UnityEngine, zero emojis ou glifos-icone).
    /// </summary>
    public static class AureaNexoLocalizationCatalog
    {
        private static readonly GameLanguage[] SupportedLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        /// <summary>Todos os 7 idiomas suportados oficialmente em Aurea-Nexo.</summary>
        public static IReadOnlyList<GameLanguage> AllLanguages => SupportedLanguages;

        /// <summary>True para idiomas CJK/Arabe que exigem fonte Unicode de fallback no uGUI Text.</summary>
        public static bool RequiresUnicodeFallbackFont(GameLanguage language)
        {
            return language == GameLanguage.CH || language == GameLanguage.AR;
        }

        private static string Pick(GameLanguage language, string br, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (language)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return br;
            }
        }

        /// <summary>Acesso generico por chave localizada (fallback seguro para BR e depois a propria chave).</summary>
        public static string Get(GameLanguage language, string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            switch (key)
            {
                case "banner_subtitle": return GetDistrictBannerSubtitle(language);
                case "truce_title": return GetTruceNoticeTitle(language);
                case "truce_body": return GetTruceNoticeBody(language);
                case "truce_badge": return GetHolsteredWeaponBadge(language);
                case "truce_suppressed_toast": return GetTruceCombatSuppressedToast(language);
                case "exchange_title": return GetExchangeModalTitle(language);
                case "exchange_history": return GetExchangeHistoryLabel(language);
                case "exchange_open_emporium": return GetExchangeOpenEmporiumButton(language);
                case "exchange_refresh": return GetExchangeRefreshButton(language);
                case "exchange_launch_docks": return GetExchangeLaunchDocksButton(language);
                case "bank_title": return GetBankModalTitle(language);
                case "bank_checkpoint": return GetBankOpenCheckpointButton(language);
                case "apothecary_title": return GetApothecaryModalTitle(language);
                case "contracts_title": return GetContractsModalTitle(language);
                case "contracts_missing_header": return GetContractRequirementsMissingHeader(language);
                case "contracts_renew": return GetContractRenewButton(language);
                case "contracts_renewed_toast": return GetContractRenewedToast(language);
                case "contracts_open_journal": return GetContractOpenJournalButton(language);
                case "conclave_title": return GetConclaveModalTitle(language);
                case "conclave_intro": return GetConclaveIntro(language);
                case "conclave_open_clan": return GetConclaveOpenClanButton(language);
                case "conclave_save_vault": return GetConclaveSaveVaultButton(language);
                case "tavern_title": return GetTavernModalTitle(language);
                case "tavern_open_kitchen": return GetTavernOpenKitchenButton(language);
                case "tavern_rest": return GetTavernRestButton(language);
                case "tavern_go_apothecary": return GetTavernGoApothecaryButton(language);
                case "tavern_rested_toast": return GetTavernRestedToast(language);
                case "lyceum_title": return GetLyceumModalTitle(language);
                case "lyceum_open_bestiary": return GetLyceumOpenBestiaryButton(language);
                case "lyceum_open_journal": return GetLyceumOpenJournalButton(language);
                case "lyceum_open_overview": return GetLyceumOpenOverviewButton(language);
                case "lyceum_go_plaza": return GetLyceumGoPlazaButton(language);
                case "fast_travel_title": return GetFastTravelModalTitle(language);
                case "fast_travel_launch_space": return GetFastTravelLaunchSpaceButton(language);
                case "fast_travel_return_mothership": return GetFastTravelReturnMotherShipButton(language);
                case "mothership_travel_btn": return GetMotherShipTravelToAureaNexoButton(language);
                case "mothership_travel_hint": return GetMotherShipTravelToAureaNexoHint(language);
                case "modal_close": return GetModalCloseButton(language);
                case "inventory_full_toast": return GetCommonInventoryFullToast(language);
                case "dialogue_advance": return GetDialogueAdvanceLabel(language);
                case "dialogue_click": return GetDialogueClickLabel(language);
                case "dialogue_skip": return GetDialogueSkipLabel(language);
                case "dialogue_quick_shop": return GetDialogueQuickShopLabel(language);
                default: return key;
            }
        }

        // ==================== DISTRITOS & BANNERS ====================

        public static string GetDistrictName(AureaNexoDistrict district, GameLanguage language)
        {
            switch (district)
            {
                case AureaNexoDistrict.AtrioDoSoberano:
                    return Pick(language,
                        "Átrio do Soberano · Praça da Estrela",
                        "Átrio do Soberano · Praça da Estrela",
                        "Sovereign Atrium · Star Plaza",
                        "Atrium du Souverain · Place de l'Étoile",
                        "Souverän-Atrium · Sternplatz",
                        "主权中庭 · 星辉广场",
                        "بهو السيد · ساحة النجم");
                case AureaNexoDistrict.CidadelaDoConclave:
                    return Pick(language,
                        "Cidadela do Conclave · Ponta Norte",
                        "Cidadela do Conclave · Ponta Norte",
                        "Citadel of the Conclave · North Star",
                        "Citadelle du Conclave · Pointe Nord",
                        "Zitadelle des Konklaves · Nordspitze",
                        "议会堡垒 · 北星区",
                        "قلعة المجمع · الطرف الشمالي");
                case AureaNexoDistrict.DocasImperiaisBolsa:
                    return Pick(language,
                        "Docas Imperiais & Grande Empório · Ponta Leste",
                        "Docas Imperiais & Grande Empório · Ponta Este",
                        "Imperial Docks & Grand Emporium · East Star",
                        "Docks Impériaux & Grand Emporium · Pointe Est",
                        "Imperiale Docks & Großemporium · Ostspitze",
                        "帝国船坞与大商行 · 东星区",
                        "الأرصفة الإمبراطورية والسوق الكبرى · الطرف الشرقي");
                case AureaNexoDistrict.LiceuAstralArquivo:
                    return Pick(language,
                        "Liceu Astral & Observatório · Ponta Oeste",
                        "Liceu Astral & Observatório · Ponta Oeste",
                        "Astral Lyceum & Observatory · West Star",
                        "Lycée Astral & Observatoire · Pointe Ouest",
                        "Astral-Lyzeum & Observatorium · Westspitze",
                        "星界学宫与观星台 · 西星区",
                        "الأكاديمية النجمية والمرصد · الطرف الغربي");
                case AureaNexoDistrict.CamaraDosContratos:
                    return Pick(language,
                        "Câmara dos Contratos · Ponta Sul",
                        "Câmara dos Contratos · Ponta Sul",
                        "Chamber of Contracts · South Star",
                        "Chambre des Contrats · Pointe Sud",
                        "Kammer der Verträge · Südspitze",
                        "契约议厅 · 南星区",
                        "غرفة العقود · الطرف الجنوبي");
                case AureaNexoDistrict.BancoCofreQuantico:
                    return Pick(language,
                        "Banco & Cofre Quântico · Ponta Nordeste",
                        "Banco & Cofre Quântico · Ponta Nordeste",
                        "Quantum Exchange Bank · Northeast Star",
                        "Banque & Coffre Quantique · Pointe Nord-Est",
                        "Quantenbank & Tresor · Nordostspitze",
                        "量子银行与金库 · 东北星区",
                        "البنك والخزنة الكمومية · الشمال الشرقي");
                case AureaNexoDistrict.BoticaReliquiasCosmicas:
                    return Pick(language,
                        "Botica de Relíquias Cósmicas · Ponta Noroeste",
                        "Botica de Relíquias Cósmicas · Ponta Noroeste",
                        "Cosmic Relics Apothecary · Northwest Star",
                        "Apothicairerie Cosmique · Pointe Nord-Ouest",
                        "Kosmische Apotheke · Nordwestspitze",
                        "星界遗物药房 · 西北星区",
                        "صيدلية الآثار الكونية · الشمال الغربي");
                case AureaNexoDistrict.TavernaTermasImperiais:
                    return Pick(language,
                        "Taverna & Galé Imperial · Ponta Sudoeste",
                        "Taverna & Galé Imperial · Ponta Sudoeste",
                        "Imperial Tavern & Cosmic Galley · Southwest Star",
                        "Taverne & Galère Impériale · Pointe Sud-Ouest",
                        "Imperiale Taverne & Kombüse · Südwestspitze",
                        "帝国酒馆与星航膳堂 · 西南星区",
                        "الحانة والمطبخ الإمبراطوري · الجنوب الغربي");
                case AureaNexoDistrict.ForjaEstaleiroAether:
                    return Pick(language,
                        "Forja Hidrelétrica Aether · Ponta Sudeste",
                        "Forja Hidroelétrica Aether · Ponta Sudeste",
                        "Hydro-Aether Forge & Shipyard · Southeast Star",
                        "Forge Hydro-Aether & Chantier · Pointe Sud-Est",
                        "Hydro-Aether-Schmiede · Südostspitze",
                        "水能以太锻炉 · 东南星区",
                        "مسبك الإيثر المائي · الجنوب الشرقي");
                default:
                    return Pick(language,
                        "Grande Avenida Circular Estelar",
                        "Grande Avenida Circular Estelar",
                        "Grand Circular Star Promenade",
                        "Grande Promenade Stellaire Circulaire",
                        "Große Kreisförmige Sternpromenade",
                        "星环大道",
                        "الجادة النجمية الدائرية الكبرى");
            }
        }

        public static string GetDistrictSubtitle(AureaNexoDistrict district, GameLanguage language)
        {
            switch (district)
            {
                case AureaNexoDistrict.AtrioDoSoberano:
                    return Pick(language,
                        "Zona de Trégua Cósmica · Astrolábio Central e Checkpoint",
                        "Zona de Trégua Cósmica · Astrolábio Central e Checkpoint",
                        "Cosmic Truce Zone · Central Astrolabe & Checkpoint",
                        "Zone de Trêve Cosmique · Astrolabe Central & Point de Sauvegarde",
                        "Kosmische Waffenruhe · Zentrales Astrolabium & Speicherpunkt",
                        "星界休战区 · 中央星盘与存档点",
                        "منطقة الهدنة الكونية · الإسطرلاب المركزي ونقطة الحفظ");
                case AureaNexoDistrict.CidadelaDoConclave:
                    return Pick(language,
                        "Conselho das Cinco Facções e Chancelaria de Clãs",
                        "Conselho das Cinco Facções e Chancelaria de Clãs",
                        "Council of Five Factions & Clan Chancellery",
                        "Conseil des Cinq Factions & Chancellerie des Clans",
                        "Rat der Fünf Fraktionen & Clan-Kanzlei",
                        "五方议会与公会枢密院",
                        "مجلس الفصائل الخمسة ومستشارية العشائر");
                case AureaNexoDistrict.DocasImperiaisBolsa:
                    return Pick(language,
                        "Bolsa Prismática, Grande Empório e Píeres Orbitais",
                        "Bolsa Prismática, Grande Empório e Cais Orbitais",
                        "Prismatic Exchange, Grand Emporium & Orbital Piers",
                        "Bourse Prismatique, Grand Emporium & Quais Orbitaux",
                        "Prismatische Börse, Großemporium & Orbitalpiers",
                        "棱镜交易所、大商行与轨道码头",
                        "البورصة المنشورية والسوق الكبرى والأرصفة المدارية");
                case AureaNexoDistrict.LiceuAstralArquivo:
                    return Pick(language,
                        "Arquivo Vivo, Bestiário e Telescópios Orbitais",
                        "Arquivo Vivo, Bestiário e Telescópios Orbitais",
                        "Living Archive, Bestiary & Orbital Telescopes",
                        "Archives Vivantes, Bestiaire & Télescopes Orbitaux",
                        "Lebendes Archiv, Bestiarium & Orbitalteleskope",
                        "活态档案馆、图鉴与轨道望远镜",
                        "الأرشيف الحي والموسوعة والمقاريب المدارية");
                case AureaNexoDistrict.CamaraDosContratos:
                    return Pick(language,
                        "Ordens Imperiais, Recompensas em SOB e Renovações",
                        "Ordens Imperiais, Recompensas em SOB e Renovações",
                        "Imperial Charters, SOB Bounties & Renewals",
                        "Chartes Impériales, Primes en SOB & Renouvellements",
                        "Imperiale Aufträge, SOB-Prämien & Erneuerungen",
                        "帝国委托、SOB赏金与悬赏刷新",
                        "المهام الإمبراطورية ومكافآت SOB والتجديد");
                case AureaNexoDistrict.BancoCofreQuantico:
                    return Pick(language,
                        "Câmbio de Recursos em SOB e Lastro em Pó de Estrela",
                        "Câmbio de Recursos em SOB e Lastro em Pó de Estrela",
                        "Resource Exchange for SOB & Star Dust Reserves",
                        "Change de Ressources en SOB & Réserves de Poussière d'Étoile",
                        "Ressourcenwechsel in SOB & Sternenstaub-Reserven",
                        "资源兑SOB与星尘储备金库",
                        "صرف الموارد مقابل SOB واحتياطي غبار النجوم");
                case AureaNexoDistrict.BoticaReliquiasCosmicas:
                    return Pick(language,
                        "Elixires Raros, Panacéia Estelar e Destilados de Cristal",
                        "Elixires Raros, Panaceia Estelar e Destilados de Cristal",
                        "Rare Elixirs, Stellar Panacea & Crystal Distillates",
                        "Élixirs Rares, Panacée Stellaire & Distillats de Cristal",
                        "Seltene Elixiere, Sternenpanazee & Kristalldestillate",
                        "稀有药剂、星界万灵药与水晶琼浆",
                        "الإكسير النادر والترياق النجمي والمستخلصات البلورية");
                case AureaNexoDistrict.TavernaTermasImperiais:
                    return Pick(language,
                        "Cozinha Cósmica e Descanso Completo de HP/MP",
                        "Cozinha Cósmica e Descanso Completo de HP/MP",
                        "Cosmic Kitchen & Full HP/MP Restoration Baths",
                        "Cuisine Cosmique & Repos Complet PV/PM",
                        "Kosmische Küche & Volle LP/MP-Erholung",
                        "星界厨房与生命法力全恢复浴场",
                        "المطبخ الكوني وحمامات الاستشفاء الكامل للصحة والطاقة");
                case AureaNexoDistrict.ForjaEstaleiroAether:
                    return Pick(language,
                        "Aprimoramento +0..+11, Gemas e Desmonte de Equipamentos",
                        "Melhoria +0..+11, Gemas e Desmonte de Equipamentos",
                        "Enhancement +0..+11, Gem Fusion & Gear Dismantling",
                        "Amélioration +0..+11, Fusion de Gemmes & Démantèlement",
                        "Aufwertung +0..+11, Edelsteinfusion & Zerlegung",
                        "装备强化+0..+11、宝石融合与分解",
                        "التطوير +0..+11 ودمج الجواهر وتفكيك العتاد");
                default:
                    return Pick(language,
                        "Anel residencial ligando todos os oito distritos",
                        "Anel residencial ligando todos os oito distritos",
                        "Residential ring linking all eight star districts",
                        "Anneau résidentiel reliant les huit quartiers stellaires",
                        "Wohnring, der alle acht Sternenviertel verbindet",
                        "连接八大星区的环形居住带",
                        "الحلقة السكنية التي تربط المناطق النجمية الثمانية");
            }
        }

        public static string GetDistrictBannerSubtitle(GameLanguage language)
        {
            return Pick(language,
                "[F] Interagir · [M] 9 Distritos · [V] Vista Cósmica · [N] Minimapa · [I] Ficha · [ESC] Menu",
                "[F] Interagir · [M] 9 Distritos · [V] Vista Cósmica · [N] Minimapa · [I] Ficha · [ESC] Menu",
                "[F] Interact · [M] 9 Districts · [V] Cosmic View · [N] Minimap · [I] Sheet · [ESC] Menu",
                "[F] Interagir · [M] 9 Quartiers · [V] Vue Cosmique · [N] Minicarte · [I] Fiche · [ESC] Menu",
                "[F] Interagieren · [M] 9 Viertel · [V] Kosmische Sicht · [N] Minikarte · [I] Status · [ESC] Menü",
                "[F] 交互 · [M] 九大区 · [V] 星际俯瞰 · [N] 小地图 · [I] 面板 · [ESC] 菜单",
                "[F] تفاعل · [M] 9 مناطق · [V] المنظور الكوني · [N] الخريطة · [I] الملف · [ESC] القائمة");
        }

        // ==================== MINIMAPA SHORT STATION TAG ====================

        public static string GetShortStationTag(AureaNexoStationKind kind, GameLanguage language)
        {
            switch (kind)
            {
                case AureaNexoStationKind.AstrolabeFastTravel:
                    return Pick(language, "ÁTRIO", "ÁTRIO", "ATRIUM", "ATRIUM", "ATRIUM", "中庭", "البهو");
                case AureaNexoStationKind.PrismaticExchangeMarket:
                    return Pick(language, "BOLSA", "BOLSA", "EXCH", "BOURSE", "BÖRSE", "交易所", "بورصة");
                case AureaNexoStationKind.ImperialDocksLaunchSpace:
                    return Pick(language, "DOCAS", "CAIS", "DOCKS", "DOCKS", "DOCKS", "船坞", "أرصفة");
                case AureaNexoStationKind.ShipyardEquipment:
                    return Pick(language, "ESTALEIRO", "ESTALEIRO", "YARD", "CHANTIER", "WERFT", "船厂", "ترسانة");
                case AureaNexoStationKind.ContractsBoard:
                    return Pick(language, "CONTRATOS", "CONTRATOS", "BOUNTY", "CONTRATS", "VERTRÄGE", "契约", "عقود");
                case AureaNexoStationKind.AstralLyceumCodex:
                    return Pick(language, "LICEU", "LICEU", "LYCEUM", "LYCÉE", "LYZEUM", "学宫", "أكاديمية");
                case AureaNexoStationKind.CosmicObservatoryView:
                    return Pick(language, "MIRANTE", "MIRADOURO", "OBSERV", "OBSERV", "WARTE", "观星", "مرصد");
                case AureaNexoStationKind.ConclaveDiplomacy:
                    return Pick(language, "CONCLAVE", "CONCLAVE", "CONCLAVE", "CONCLAVE", "KONKLAVE", "议会", "مجمع");
                case AureaNexoStationKind.ReturnMotherShip:
                    return Pick(language, "NAVE-MÃE", "NAVE-MÃE", "MOTHERSHIP", "VAISSEAU", "MUTTER", "母舰", "السفينة");
                case AureaNexoStationKind.GrandEmporiumShop:
                    return Pick(language, "EMPÓRIO", "EMPÓRIO", "SHOP", "EMPORIUM", "MARKT", "商行", "سوق");
                case AureaNexoStationKind.QuantumBankExchange:
                    return Pick(language, "BANCO", "BANCO", "BANK", "BANQUE", "BANK", "银行", "بنك");
                case AureaNexoStationKind.CosmicApothecary:
                    return Pick(language, "BOTICA", "BOTICA", "APOTH", "APOTH", "APOTHEKE", "药房", "صيدلية");
                case AureaNexoStationKind.ImperialForgeWorkshop:
                    return Pick(language, "FORJA", "FORJA", "FORGE", "FORGE", "SCHMIEDE", "锻炉", "مسبك");
                case AureaNexoStationKind.ImperialTavernKitchen:
                    return Pick(language, "TAVERNA", "TAVERNA", "TAVERN", "TAVERNE", "TAVERNE", "酒馆", "حانة");
                case AureaNexoStationKind.ClanCitadelHall:
                    return Pick(language, "CLÃS", "CLÃS", "CLANS", "CLANS", "CLANS", "公会", "عشائر");
                case AureaNexoStationKind.CheckpointSaveVault:
                    return Pick(language, "CHECKPOINT", "CHECKPOINT", "SAVE", "SAUVEG", "SPEICHER", "存档", "حفظ");
                default:
                    return "";
            }
        }

        // ==================== TRÉGUA CÓSMICA / SENTINELA ====================

        public static string GetTruceNoticeTitle(GameLanguage language)
        {
            return Pick(language,
                "TRÉGUA CÓSMICA ATIVA",
                "TRÉGUA CÓSMICA ATIVA",
                "COSMIC TRUCE ACTIVE",
                "TRÊVE COSMIQUE ACTIVE",
                "KOSMISCHE WAFFENRUHE AKTIV",
                "星界休战生效中",
                "الهدنة الكونية مفعلة");
        }

        public static string GetTruceNoticeBody(GameLanguage language)
        {
            return Pick(language,
                "Armas embainhadas na Praça da Estrela. Áurea-Nexo é santuário de paz orbital.",
                "Armas embainhadas na Praça da Estrela. Áurea-Nexo é santuário de paz orbital.",
                "Weapons sheathed on Star Plaza. Aurea-Nexo is a sanctuary of orbital peace.",
                "Armes rengainées sur la Place de l'Étoile. Aurea-Nexo est un sanctuaire de paix orbitale.",
                "Waffen auf dem Sternplatz verstaut. Aurea-Nexo ist ein Heiligtum orbitalen Friedens.",
                "星辉广场禁武令生效。奥雷亚枢纽是轨道和平圣地。",
                "الأسلحة مغمدة في ساحة النجم. أوريا نيكسو ملاذ للسلام المداري.");
        }

        public static string GetHolsteredWeaponBadge(GameLanguage language)
        {
            return Pick(language,
                "ARMAS EMBAINHADAS · TRÉGUA",
                "ARMAS EMBAINHADAS · TRÉGUA",
                "WEAPONS SHEATHED · TRUCE",
                "ARMES RENGAINÉES · TRÊVE",
                "WAFFEN VERSTAUT · RUHE",
                "武器已入鞘 · 休战",
                "الأسلحة مغمدة · هدنة");
        }

        public static string GetTruceCombatSuppressedToast(GameLanguage language)
        {
            return Pick(language,
                "Trégua Cósmica: combate desativado em Áurea-Nexo.",
                "Trégua Cósmica: combate desativado em Áurea-Nexo.",
                "Cosmic Truce: combat is disabled inside Aurea-Nexo.",
                "Trêve Cosmique : combat désactivé dans Aurea-Nexo.",
                "Kosmische Waffenruhe: Kampf in Aurea-Nexo deaktiviert.",
                "星界休战：奥雷亚枢纽内禁止战斗。",
                "الهدنة الكونية: القتال معطل داخل أوريا نيكسو.");
        }

        // ==================== BOLSA PRISMÁTICA ====================

        public static string GetExchangeModalTitle(GameLanguage language)
        {
            return Pick(language,
                "BOLSA PRISMÁTICA · MERCADO GALÁCTICO (SOB)",
                "BOLSA PRISMÁTICA · MERCADO GALÁCTICO (SOB)",
                "PRISMATIC EXCHANGE · GALACTIC MARKET (SOB)",
                "BOURSE PRISMATIQUE · MARCHÉ GALACTIQUE (SOB)",
                "PRISMATISCHE BÖRSE · GALAKTISCHER MARKT (SOB)",
                "棱镜交易所 · 星际市场 (SOB)",
                "البورصة المنشورية · السوق المجرية (SOB)");
        }

        public static string GetExchangeSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Cotações em Tempo Real, Histórico 24h & Lotes Rápidos",
                "Cotações em Tempo Real, Histórico 24h & Lotes Rápidos",
                "Live Quotes, 24h History & Quick Batches",
                "Cotations en Direct, Historique 24h & Lots Rapides",
                "Echtzeitkurse, 24h-Verlauf & Schnellpakete",
                "实时行情、24小时走势与快捷批量交易",
                "أسعار مباشرة وسجل 24 ساعة ودفعات سريعة");
        }

        public static string GetExchangeHeader(GameLanguage language, int gold)
        {
            return Pick(language,
                $"Saldo atual: {gold} SOB  |  Negociação Galáctica em Tempo Real",
                $"Saldo atual: {gold} SOB  |  Negociação Galáctica em Tempo Real",
                $"Current balance: {gold} SOB  |  Live Galactic Trading",
                $"Solde actuel : {gold} SOB  |  Échanges Galactiques en Direct",
                $"Aktuelles Guthaben: {gold} SOB  |  Galaktischer Echtzeithandel",
                $"当前余额：{gold} SOB  |  星际实时交易",
                $"الرصيد الحالي: {gold} SOB  |  تداول مجري مباشر");
        }

        public static string GetExchangeCommodityName(string itemId, GameLanguage language)
        {
            switch (itemId)
            {
                case "ore_crystal":
                    return Pick(language, "Cristal Aether", "Cristal Aether", "Aether Crystal", "Cristal Aether", "Aether-Kristall", "以太水晶", "بلورة إيثر");
                case "ore_meteor":
                    return Pick(language, "Fragmento Meteórico", "Fragmento Meteórico", "Meteoric Fragment", "Fragment Météorique", "Meteoritenfragment", "陨石碎片", "شظية نيزكية");
                case "ore_iron":
                    return Pick(language, "Minério de Ferro", "Minério de Ferro", "Iron Ore", "Minerai de Fer", "Eisenerz", "铁矿石", "خام الحديد");
                case "drop_slime":
                    return Pick(language, "Gel Biológico", "Gel Biológico", "Biological Gel", "Gel Biologique", "Biologisches Gel", "生物凝胶", "هلام بيولوجي");
                case "drop_void":
                    return Pick(language, "Essência do Vazio", "Essência do Vazio", "Essence of the Void", "Essence du Vide", "Leere-Essenz", "虚空精华", "جوهر الفراغ");
                case "crop_crystalberry":
                    return Pick(language, "Fruta-Cristal", "Fruta-Cristal", "Crystal Fruit", "Fruit-Cristal", "Kristallfrucht", "水晶果", "ثمرة البلور");
                case "item_warp_fuel":
                    return Pick(language, "Célula de Dobra", "Célula de Dobra", "Warp Cell", "Cellule de Distorsion", "Warp-Zelle", "跃迁电池", "خلية طي");
                default:
                    return itemId ?? "";
            }
        }

        public static string GetExchangeRowText(GameLanguage language, string itemName, string originPlanet, float trendPct, int owned, int buySob, int sellSob)
        {
            string arrow = trendPct >= 0f ? $"+{trendPct:0.#}%" : $"{trendPct:0.#}%";
            return Pick(language,
                $"- {itemName} ({originPlanet}) [{arrow}] | Estoque: {owned} | Compra: {buySob} SOB | Venda: {sellSob} SOB",
                $"- {itemName} ({originPlanet}) [{arrow}] | Stock: {owned} | Compra: {buySob} SOB | Venda: {sellSob} SOB",
                $"- {itemName} ({originPlanet}) [{arrow}] | Owned: {owned} | Buy: {buySob} SOB | Sell: {sellSob} SOB",
                $"- {itemName} ({originPlanet}) [{arrow}] | Stock : {owned} | Achat : {buySob} SOB | Vente : {sellSob} SOB",
                $"- {itemName} ({originPlanet}) [{arrow}] | Bestand: {owned} | Kauf: {buySob} SOB | Verkauf: {sellSob} SOB",
                $"- {itemName} ({originPlanet}) [{arrow}] | 库存: {owned} | 买入: {buySob} SOB | 卖出: {sellSob} SOB",
                $"- {itemName} ({originPlanet}) [{arrow}] | المخزون: {owned} | شراء: {buySob} SOB | بيع: {sellSob} SOB");
        }

        public static string GetExchangeBatchLabel(GameLanguage language, int batchSize, bool isMax)
        {
            if (isMax)
                return Pick(language, "MAX", "MAX", "MAX", "MAX", "MAX", "最大", "الأقصى");
            return $"x{Math.Max(1, batchSize)}";
        }

        public static string GetExchangeBuyButton(GameLanguage language, string itemName, int qty, int totalSob)
        {
            return Pick(language,
                $"Comprar {qty}x {itemName} (-{totalSob} SOB)",
                $"Comprar {qty}x {itemName} (-{totalSob} SOB)",
                $"Buy {qty}x {itemName} (-{totalSob} SOB)",
                $"Acheter {qty}x {itemName} (-{totalSob} SOB)",
                $"Kaufen {qty}x {itemName} (-{totalSob} SOB)",
                $"买入 {qty}x {itemName} (-{totalSob} SOB)",
                $"شراء {qty}x {itemName} (-{totalSob} SOB)");
        }

        public static string GetExchangeSellButton(GameLanguage language, string itemName, int qty, int totalSob, int owned)
        {
            return Pick(language,
                $"Vender {qty}x {itemName} (+{totalSob} SOB · Estoque: {owned})",
                $"Vender {qty}x {itemName} (+{totalSob} SOB · Stock: {owned})",
                $"Sell {qty}x {itemName} (+{totalSob} SOB · Owned: {owned})",
                $"Vendre {qty}x {itemName} (+{totalSob} SOB · Stock : {owned})",
                $"Verkaufen {qty}x {itemName} (+{totalSob} SOB · Bestand: {owned})",
                $"卖出 {qty}x {itemName} (+{totalSob} SOB · 库存: {owned})",
                $"بيع {qty}x {itemName} (+{totalSob} SOB · المخزون: {owned})");
        }

        public static string GetExchangeHistoryLabel(GameLanguage language)
        {
            return Pick(language,
                "Histórico 24h (SOB)",
                "Histórico 24h (SOB)",
                "24h Price Curve (SOB)",
                "Courbe 24h (SOB)",
                "24h-Kursverlauf (SOB)",
                "24小时价格曲线 (SOB)",
                "منحنى السعر 24 ساعة (SOB)");
        }

        public static string GetExchangeOpenEmporiumButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Loja Completa do Grande Empório",
                "Abrir Loja Completa do Grande Empório",
                "Open Grand Emporium Full Shop",
                "Ouvrir la Boutique du Grand Emporium",
                "Großemporium vollständig öffnen",
                "打开大商行完整商店",
                "فتح متجر السوق الكبرى الكامل");
        }

        public static string GetExchangeRefreshButton(GameLanguage language)
        {
            return Pick(language,
                "Atualizar Cotações da Bolsa",
                "Atualizar Cotações da Bolsa",
                "Refresh Exchange Quotes",
                "Actualiser les Cotations",
                "Börsenkurse aktualisieren",
                "刷新交易所行情",
                "تحديث أسعار البورصة");
        }

        public static string GetExchangeLaunchDocksButton(GameLanguage language)
        {
            return Pick(language,
                "Ir às Docas Imperiais (Decolar ao Espaço)",
                "Ir aos Cais Imperiais (Descolar ao Espaço)",
                "Go to Imperial Docks (Launch to Space)",
                "Aller aux Docks Impériaux (Décoller)",
                "Zu den Imperialen Docks (Starten)",
                "前往帝国船坞 (升空)",
                "الانتقال إلى الأرصفة الإمبراطورية (الإقلاع)");
        }

        public static string GetExchangeToastInsufficientSob(GameLanguage language, string itemName, int neededSob)
        {
            return Pick(language,
                $"SOB insuficiente para comprar {itemName} (precisa de {neededSob} SOB).",
                $"SOB insuficiente para comprar {itemName} (precisa de {neededSob} SOB).",
                $"Not enough SOB to buy {itemName} (requires {neededSob} SOB).",
                $"SOB insuffisant pour acheter {itemName} ({neededSob} SOB requis).",
                $"Nicht genug SOB für {itemName} ({neededSob} SOB benötigt).",
                $"SOB不足，无法购买{itemName}（需要 {neededSob} SOB）。",
                $"رصيد SOB غير كافٍ لشراء {itemName} (المطلوب {neededSob} SOB).");
        }

        public static string GetExchangeToastInventoryFull(GameLanguage language)
        {
            return GetCommonInventoryFullToast(language);
        }

        public static string GetExchangeToastBought(GameLanguage language, int qty, string itemName, int costSob)
        {
            return Pick(language,
                $"Compra na Bolsa: +{qty} {itemName} (-{costSob} SOB)!",
                $"Compra na Bolsa: +{qty} {itemName} (-{costSob} SOB)!",
                $"Exchange purchase: +{qty} {itemName} (-{costSob} SOB)!",
                $"Achat en Bourse : +{qty} {itemName} (-{costSob} SOB) !",
                $"Börsenkauf: +{qty} {itemName} (-{costSob} SOB)!",
                $"交易所买入：+{qty} {itemName} (-{costSob} SOB)！",
                $"شراء من البورصة: +{qty} {itemName} (-{costSob} SOB)!");
        }

        public static string GetExchangeToastMissingItem(GameLanguage language, string itemName)
        {
            return Pick(language,
                $"Você não possui {itemName} suficiente no inventário para vender.",
                $"Não possui {itemName} suficiente no inventário para vender.",
                $"You do not have enough {itemName} in your inventory to sell.",
                $"Vous n'avez pas assez de {itemName} dans l'inventaire pour vendre.",
                $"Nicht genug {itemName} im Inventar zum Verkauf.",
                $"背包中没有足够的{itemName}可供出售。",
                $"لا تملك ما يكفي من {itemName} في الحقيبة للبيع.");
        }

        public static string GetExchangeToastSold(GameLanguage language, int qty, string itemName, int gainSob)
        {
            return Pick(language,
                $"Venda na Bolsa: -{qty} {itemName} -> +{gainSob} SOB!",
                $"Venda na Bolsa: -{qty} {itemName} -> +{gainSob} SOB!",
                $"Exchange sale: -{qty} {itemName} -> +{gainSob} SOB!",
                $"Vente en Bourse : -{qty} {itemName} -> +{gainSob} SOB !",
                $"Börsenverkauf: -{qty} {itemName} -> +{gainSob} SOB!",
                $"交易所卖出：-{qty} {itemName} -> +{gainSob} SOB！",
                $"بيع في البورصة: -{qty} {itemName} -> +{gainSob} SOB!");
        }

        public static string GetExchangeToastQtyZero(GameLanguage language)
        {
            return Pick(language,
                "Quantidade disponível zero para esta operação.",
                "Quantidade disponível zero para esta operação.",
                "Available quantity is zero for this trade.",
                "Quantité disponible nulle pour cette opération.",
                "Verfügbare Menge für diesen Handel ist null.",
                "当前交易可用数量为零。",
                "الكمية المتاحة لهذه العملية صفر.");
        }

        // ==================== BANCO QUÂNTICO ====================

        public static string GetBankModalTitle(GameLanguage language)
        {
            return Pick(language,
                "BANCO DE CÂMBIO & COFRE QUÂNTICO · NORDESTE",
                "BANCO DE CÂMBIO & COFRE QUÂNTICO · NORDESTE",
                "QUANTUM EXCHANGE BANK & VAULT · NORTHEAST",
                "BANQUE & COFFRE QUANTIQUE · NORD-EST",
                "QUANTENBANK & TRESOR · NORDOST",
                "量子银行与金库 · 东北星区",
                "البنك والخزنة الكمومية · الشمال الشرقي");
        }

        public static string GetBankSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Câmbio Oficial Lastreado, Reservas & Cofre de Checkpoint",
                "Câmbio Oficial Lastreado, Reservas & Cofre de Checkpoint",
                "Official Backed Exchange, Reserves & Checkpoint Vault",
                "Change Officiel Garanti, Réserves & Coffre de Sauvegarde",
                "Offizieller Wechselkurs, Reserven & Speichertresor",
                "官方担保兑换、储备资产与存档金库",
                "صرف رسمي مضمون واحتياطيات وخزنة نقطة الحفظ");
        }

        public static string GetBankHeader(GameLanguage language, int gold, int dust, int metals, int minerals, int organic)
        {
            return Pick(language,
                $"Saldo SOB: {gold}  |  Pó de Estrela: {dust}\nMetais: {metals}  |  Minerais: {minerals}  |  Orgânicos: {organic}\n\nCâmbio Oficial Lastreado pelo Conclave (lotes de 10 unidades):",
                $"Saldo SOB: {gold}  |  Pó de Estrela: {dust}\nMetais: {metals}  |  Minerais: {minerals}  |  Orgânicos: {organic}\n\nCâmbio Oficial Lastreado pelo Conclave (lotes de 10 unidades):",
                $"SOB Balance: {gold}  |  Star Dust: {dust}\nMetals: {metals}  |  Minerals: {minerals}  |  Organic: {organic}\n\nOfficial Conclave-Backed Exchange (bundles of 10):",
                $"Solde SOB : {gold}  |  Poussière d'Étoile : {dust}\nMétaux : {metals}  |  Minéraux : {minerals}  |  Organique : {organic}\n\nChange Officiel du Conclave (lots de 10) :",
                $"SOB-Guthaben: {gold}  |  Sternenstaub: {dust}\nMetalle: {metals}  |  Minerale: {minerals}  |  Organik: {organic}\n\nOffizieller Konklave-Wechselkurs (10er-Pakete):",
                $"SOB余额：{gold}  |  星尘：{dust}\n金属：{metals}  |  矿物：{minerals}  |  有机质：{organic}\n\n议会官方担保兑换（每批10单位）：",
                $"رصيد SOB: {gold}  |  غبار النجوم: {dust}\nالمعادن: {metals}  |  الخامات: {minerals}  |  العضوية: {organic}\n\nسعر الصرف الرسمي المضمون من المجمع (حزم من 10):");
        }

        public static string GetBankResourceName(AureaNexoBankResourceKind resource, GameLanguage language)
        {
            switch (resource)
            {
                case AureaNexoBankResourceKind.Metals:
                    return Pick(language, "Metais Imperiais", "Metais Imperiais", "Imperial Metals", "Métaux Impériaux", "Imperiale Metalle", "帝国金属", "المعادن الإمبراطورية");
                case AureaNexoBankResourceKind.Minerals:
                    return Pick(language, "Minerais Estelares", "Minerais Estelares", "Stellar Minerals", "Minéraux Stellaires", "Stellare Minerale", "星界矿物", "خامات نجمية");
                case AureaNexoBankResourceKind.OrganicMatter:
                    return Pick(language, "Matéria Orgânica", "Matéria Orgânica", "Organic Matter", "Matière Organique", "Organische Materie", "有机物质", "المادة العضوية");
                case AureaNexoBankResourceKind.CrystalDust:
                    return Pick(language, "Pó de Estrela", "Pó de Estrela", "Star Dust", "Poussière d'Étoile", "Sternenstaub", "星尘", "غبار النجوم");
                default:
                    return resource.ToString();
            }
        }

        public static string GetBankRowText(GameLanguage language, string resName, int bundle, int sellSob, int buySob)
        {
            return Pick(language,
                $"- {resName}: Vender {bundle} -> +{sellSob} SOB | Comprar {bundle} -> -{buySob} SOB",
                $"- {resName}: Vender {bundle} -> +{sellSob} SOB | Comprar {bundle} -> -{buySob} SOB",
                $"- {resName}: Sell {bundle} -> +{sellSob} SOB | Buy {bundle} -> -{buySob} SOB",
                $"- {resName} : Vendre {bundle} -> +{sellSob} SOB | Acheter {bundle} -> -{buySob} SOB",
                $"- {resName}: Verkaufen {bundle} -> +{sellSob} SOB | Kaufen {bundle} -> -{buySob} SOB",
                $"- {resName}：卖出 {bundle} -> +{sellSob} SOB | 买入 {bundle} -> -{buySob} SOB",
                $"- {resName}: بيع {bundle} -> +{sellSob} SOB | شراء {bundle} -> -{buySob} SOB");
        }

        public static string GetBankSellButton(GameLanguage language, int qty, string resName, int gainSob)
        {
            return Pick(language,
                $"Vender {qty} {resName} (+{gainSob} SOB)",
                $"Vender {qty} {resName} (+{gainSob} SOB)",
                $"Sell {qty} {resName} (+{gainSob} SOB)",
                $"Vendre {qty} {resName} (+{gainSob} SOB)",
                $"Verkaufen {qty} {resName} (+{gainSob} SOB)",
                $"卖出 {qty} {resName} (+{gainSob} SOB)",
                $"بيع {qty} {resName} (+{gainSob} SOB)");
        }

        public static string GetBankBuyButton(GameLanguage language, int qty, string resName, int costSob)
        {
            return Pick(language,
                $"Comprar {qty} {resName} (-{costSob} SOB)",
                $"Comprar {qty} {resName} (-{costSob} SOB)",
                $"Buy {qty} {resName} (-{costSob} SOB)",
                $"Acheter {qty} {resName} (-{costSob} SOB)",
                $"Kaufen {qty} {resName} (-{costSob} SOB)",
                $"买入 {qty} {resName} (-{costSob} SOB)",
                $"شراء {qty} {resName} (-{costSob} SOB)");
        }

        public static string GetBankOpenCheckpointButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Cofre de Checkpoint (Salvar / Consolidar XP)",
                "Abrir Cofre de Checkpoint (Guardar / Consolidar XP)",
                "Open Checkpoint Vault (Save / Bank XP)",
                "Ouvrir le Coffre de Sauvegarde (XP)",
                "Speichertresor öffnen (Speichern / XP sichern)",
                "打开存档金库（保存 / 结算经验）",
                "فتح خزنة نقطة الحفظ (حفظ / تثبيت الخبرة)");
        }

        public static string GetBankToastInsufficientResource(GameLanguage language, int qty, string resName)
        {
            return Pick(language,
                $"Recursos insuficientes: precisa de {qty} {resName}.",
                $"Recursos insuficientes: precisa de {qty} {resName}.",
                $"Insufficient resources: requires {qty} {resName}.",
                $"Ressources insuffisantes : {qty} {resName} requis.",
                $"Nicht genug Ressourcen: {qty} {resName} benötigt.",
                $"资源不足：需要 {qty} {resName}。",
                $"الموارد غير كافية: المطلوب {qty} {resName}.");
        }

        public static string GetBankToastInsufficientSob(GameLanguage language, int neededSob)
        {
            return GetCommonInsufficientSobToast(language, neededSob);
        }

        public static string GetBankToastSold(GameLanguage language, int qty, string resName, int gainSob)
        {
            return Pick(language,
                $"Câmbio concluído: -{qty} {resName} -> +{gainSob} SOB!",
                $"Câmbio concluído: -{qty} {resName} -> +{gainSob} SOB!",
                $"Exchange complete: -{qty} {resName} -> +{gainSob} SOB!",
                $"Échange terminé : -{qty} {resName} -> +{gainSob} SOB !",
                $"Wechsel abgeschlossen: -{qty} {resName} -> +{gainSob} SOB!",
                $"兑换完成：-{qty} {resName} -> +{gainSob} SOB！",
                $"تم الصرف: -{qty} {resName} -> +{gainSob} SOB!");
        }

        public static string GetBankToastBought(GameLanguage language, int qty, string resName, int costSob)
        {
            return Pick(language,
                $"Compra quântica concluída: +{qty} {resName} (-{costSob} SOB)!",
                $"Compra quântica concluída: +{qty} {resName} (-{costSob} SOB)!",
                $"Quantum purchase complete: +{qty} {resName} (-{costSob} SOB)!",
                $"Achat quantique terminé : +{qty} {resName} (-{costSob} SOB) !",
                $"Quantenkauf abgeschlossen: +{qty} {resName} (-{costSob} SOB)!",
                $"量子购入完成：+{qty} {resName} (-{costSob} SOB)！",
                $"تم الشراء الكمومي: +{qty} {resName} (-{costSob} SOB)!");
        }

        // ==================== BOTICA CÓSMICA ====================

        public static string GetApothecaryModalTitle(GameLanguage language)
        {
            return Pick(language,
                "BOTICA DE RELÍQUIAS CÓSMICAS · NOROESTE",
                "BOTICA DE RELÍQUIAS CÓSMICAS · NOROESTE",
                "COSMIC RELICS APOTHECARY · NORTHWEST",
                "APOTHICAIRERIE DES RELIQUES COSMIQUES · NORD-OUEST",
                "KOSMISCHE RELIKT-APOTHEKE · NORDWEST",
                "星界遗物药房 · 西北星区",
                "صيدلية الآثار الكونية · الشمال الغربي");
        }

        public static string GetApothecaryHeader(GameLanguage language, int gold)
        {
            return Pick(language,
                $"Saldo atual: {gold} SOB\n\nElixires, Poções Raras e Bebidas Destiladas da Botica de Áurea-Nexo:",
                $"Saldo atual: {gold} SOB\n\nElixires, Poções Raras e Bebidas Destiladas da Botica de Áurea-Nexo:",
                $"Current balance: {gold} SOB\n\nElixirs, Rare Potions & Distilled Drinks of Aurea-Nexo:",
                $"Solde actuel : {gold} SOB\n\nÉlixirs, Potions Rares & Boissons Distillées d'Aurea-Nexo :",
                $"Aktuelles Guthaben: {gold} SOB\n\nElixiere, seltene Tränke & Destillate aus Aurea-Nexo:",
                $"当前余额：{gold} SOB\n\n奥雷亚枢纽药房的稀有药剂、灵液与蒸馏饮品：",
                $"الرصيد الحالي: {gold} SOB\n\nالإكسير والجرعات النادرة والمشروبات المقطرة في أوريا نيكسو:");
        }

        public static string GetApothecaryItemName(string itemId, GameLanguage language)
        {
            switch (itemId)
            {
                case "pot_heal_high":
                    return Pick(language, "Mega-Poção Bio-Celular", "Mega-Poção Bio-Celular", "Bio-Cellular Mega-Potion", "Méga-Potion Bio-Cellulaire", "Bio-Zellulärer Mega-Trank", "生物细胞超级药水", "جرعة خلوية حيوية كبرى");
                case "pot_mana_rare":
                    return Pick(language, "Poção de Mana Estelar [Rara]", "Poção de Mana Estelar [Rara]", "Stellar Mana Potion [Rare]", "Potion de Mana Stellaire [Rare]", "Sternen-Manatrank [Selten]", "星界法力药水 [稀有]", "جرعة طاقة نجمية [نادرة]");
                case "pot_panacea":
                    return Pick(language, "Panacéia Estelar", "Panaceia Estelar", "Stellar Panacea", "Panacée Stellaire", "Sternen-Panazee", "星界万灵药", "الترياق النجمي");
                case "pot_phoenix_serum":
                    return Pick(language, "Soro Fênix de ANU", "Soro Fénix de ANU", "Phoenix Serum of ANU", "Sérum Phénix d'ANU", "ANU-Phönixserum", "阿努凤凰血清", "مصل عنقاء أنو");
                case "pot_crystal_luck":
                    return Pick(language, "Elixir Ressonância de Cristal", "Elixir Ressonância de Cristal", "Crystal Resonance Elixir", "Élixir Résonance de Cristal", "Kristallresonanz-Elixier", "水晶共鸣灵液", "إكسير رنين البلور");
                case "pot_xp_boost":
                    return Pick(language, "Tônico Neural de Sabedoria", "Tónico Neural de Sabedoria", "Neural Wisdom Tonic", "Tonique Neural de Sagesse", "Neurales Weisheitstonikum", "神经智慧补剂", "منشط الحكمة العصبي");
                case "drink_void_lotus_elixir":
                    return Pick(language, "Infusão de Lótus do Vazio [Especial]", "Infusão de Lótus do Vazio [Especial]", "Void Lotus Infusion [Special]", "Infusion de Lotus du Vide [Spécial]", "Leere-Lotus-Aufguss [Spezial]", "虚空莲华茶饮 [特别]", "منقوع لوتس الفراغ [خاص]");
                case "drink_anu_royal_mead":
                    return Pick(language, "Hidromel Real de ANU [Especial]", "Hidromel Real de ANU [Especial]", "ANU Royal Mead [Special]", "Hydromel Royal d'ANU [Spécial]", "Königlicher Met von ANU [Spezial]", "阿努皇家蜜酒 [特别]", "رحيق أنو الملكي [خاص]");
                case "pot_supreme_anu":
                    return Pick(language, "Elixir Supremo da Borboleta de ANU", "Elixir Supremo da Borboleta de ANU", "Supreme Elixir of the Butterfly of ANU", "Élixir Suprême du Papillon d'ANU", "Oberstes Schmetterlings-Elixier von ANU", "阿努至尊星蝶圣液", "إكسير فراشة أنو الأعظم");
                default:
                    return itemId ?? "";
            }
        }

        public static string GetApothecaryItemBenefit(string itemId, GameLanguage language)
        {
            switch (itemId)
            {
                case "pot_heal_high":
                    return Pick(language, "Recuperação intensa de HP em combate", "Recuperação intensa de HP em combate", "Strong HP recovery during combat", "Forte récupération de PV en combat", "Starke LP-Regeneration im Kampf", "战斗中大量恢复生命值", "استعادة قوية للصحة أثناء القتال");
                case "pot_mana_rare":
                    return Pick(language, "Restaura alta reserva de MP para habilidades", "Restaura alta reserva de MP para habilidades", "Restores large MP pool for skills", "Restaure une grande réserve de PM", "Stellt viel MP für Fertigkeiten wieder her", "大幅恢复技能所需法力值", "يستعيد قدراً كبيراً من الطاقة للمهارات");
                case "pot_panacea":
                    return Pick(language, "Purifica efeitos negativos + imunidade", "Purifica efeitos negativos + imunidade", "Cleanses debuffs and grants immunity", "Purifie les malus et confère l'immunité", "Reinigt Debuffs und gewährt Immunität", "净化负面状态并提供短暂免疫", "يطهر التأثيرات السلبية ويمنح مناعة");
                case "pot_phoenix_serum":
                    return Pick(language, "Revive aliado caído (50% HP) ou Backup Vital", "Revive aliado caído (50% HP) ou Reserva Vital", "Revives fallen ally (50% HP) or vital backup", "Ranime un allié (50% PV) ou secours vital", "Belebt Verbündeten (50% LP) wieder", "复活阵亡队友（50%生命）或应急备份", "يعيد إحياء الحليف (50% صحة) أو احتياط حيوي");
                case "pot_crystal_luck":
                    return Pick(language, "+40% Pó de Estrela e +35% SOB por 15 min", "+40% Pó de Estrela e +35% SOB por 15 min", "+40% Star Dust and +35% SOB for 15 min", "+40% Poussière d'Étoile et +35% SOB (15 min)", "+40% Sternenstaub und +35% SOB für 15 Min", "15分钟内星尘+40%、SOB+35%", "+40% غبار النجوم و+35% SOB لمدة 15 دقيقة");
                case "pot_xp_boost":
                    return Pick(language, "+50% XP e +50% JP por 15 min", "+50% XP e +50% JP por 15 min", "+50% XP and +50% JP for 15 min", "+50% XP et +50% JP pendant 15 min", "+50% EP und +50% JP für 15 Min", "15分钟内经验+50%、职业点+50%", "+50% خبرة و+50% نقاط مهنة لمدة 15 دقيقة");
                case "drink_void_lotus_elixir":
                    return Pick(language, "Bebida rara de hidratação cósmica e foco arcano", "Bebida rara de hidratação cósmica e foco arcano", "Rare cosmic hydration and arcane focus drink", "Boisson rare de concentration arcanique", "Seltenes Getränk für arkanen Fokus", "稀有星界饮品，提升奥术专注", "مشروب كوني نادر للتركيز السحري");
                case "drink_anu_royal_mead":
                    return Pick(language, "Bebida lendária imperial de energia e vigor", "Bebida lendária imperial de energia e vigor", "Legendary imperial drink of vigor and energy", "Boisson légendaire d'énergie et de vigueur", "Legendärer kaiserlicher Energie-Met", "帝国传说蜜酒，振奋活力", "مشروب إمبراطوري أسطوري للطاقة والحيوية");
                case "pot_supreme_anu":
                    return Pick(language, "Bônus supremo multi-atributo + Aceleração + Regen", "Bónus supremo multi-atributo + Aceleração + Regen", "Supreme multi-stat buff + Haste + Regen", "Bonus suprême multi-stats + Hâte + Régén", "Oberster Multi-Attribut-Buff + Eile + Regen", "至尊全属性加成+急速+再生", "تعزيز أعظم متعدد الخصائص وتسريع وتجديد");
                default:
                    return "";
            }
        }

        public static string GetApothecaryBuyButton(GameLanguage language, string itemName, int priceSob)
        {
            return Pick(language,
                $"Comprar: {itemName} ({priceSob} SOB)",
                $"Comprar: {itemName} ({priceSob} SOB)",
                $"Buy: {itemName} ({priceSob} SOB)",
                $"Acheter : {itemName} ({priceSob} SOB)",
                $"Kaufen: {itemName} ({priceSob} SOB)",
                $"购买：{itemName} ({priceSob} SOB)",
                $"شراء: {itemName} ({priceSob} SOB)");
        }

        public static string GetApothecaryToastBought(GameLanguage language, string itemName)
        {
            return Pick(language,
                $"Adquirido na Botica: {itemName}!",
                $"Adquirido na Botica: {itemName}!",
                $"Purchased from Apothecary: {itemName}!",
                $"Acheté à l'Apothicairerie : {itemName} !",
                $"In der Apotheke erworben: {itemName}!",
                $"已在药房购入：{itemName}！",
                $"تم الشراء من الصيدلية: {itemName}!");
        }

        public static string GetApothecaryToastInsufficientSob(GameLanguage language, string itemName, int priceSob)
        {
            return Pick(language,
                $"SOB insuficiente para {itemName} ({priceSob} SOB).",
                $"SOB insuficiente para {itemName} ({priceSob} SOB).",
                $"Not enough SOB for {itemName} ({priceSob} SOB).",
                $"SOB insuffisant pour {itemName} ({priceSob} SOB).",
                $"Nicht genug SOB für {itemName} ({priceSob} SOB).",
                $"SOB不足，无法购买{itemName}（{priceSob} SOB）。",
                $"رصيد SOB غير كافٍ لشراء {itemName} ({priceSob} SOB).");
        }

        // ==================== CÂMARA DOS CONTRATOS ====================

        public static string GetContractsModalTitle(GameLanguage language)
        {
            return Pick(language,
                "CÂMARA DOS CONTRATOS · ORDENS IMPERIAIS (SUL)",
                "CÂMARA DOS CONTRATOS · ORDENS IMPERIAIS (SUL)",
                "CHAMBER OF CONTRACTS · IMPERIAL CHARTERS (SOUTH)",
                "CHAMBRE DES CONTRATS · CHARTES IMPÉRIALES (SUD)",
                "KAMMER DER VERTRÄGE · IMPERIALE AUFTRÄGE (SÜD)",
                "契约议厅 · 帝国委托（南星区）",
                "غرفة العقود · المهام الإمبراطورية (الجنوب)");
        }

        public static string GetContractsSubtitle(GameLanguage language, int leaderLevel)
        {
            return Pick(language,
                $"Recompensas imperiais · Líder Nível {leaderLevel}",
                $"Recompensas imperiais · Líder Nível {leaderLevel}",
                $"Imperial bounties · Leader Level {leaderLevel}",
                $"Primes impériales · Chef Niveau {leaderLevel}",
                $"Imperiale Prämien · Anführer Stufe {leaderLevel}",
                $"帝国赏金 · 队长等级 {leaderLevel}",
                $"مكافآت إمبراطورية · القائد مستوى {leaderLevel}");
        }

        public static string GetContractTitle(string contractId, GameLanguage language)
        {
            switch (contractId)
            {
                case "ctr_aurea_crystal_supply":
                    return Pick(language, "Suprimento dos Obeliscos Ciano", "Suprimento dos Obeliscos Ciano", "Cyan Obelisks Supply", "Approvisionnement des Obélisques Cyan", "Versorgung der Cyan-Obelisken", "青晶方尖碑补给", "إمداد المسلات السماوية");
                case "ctr_aurea_khardun_patrol":
                    return Pick(language, "Escolta das Rotas de Khar-Dûn", "Escolta das Rotas de Khar-Dûn", "Khar-Dûn Route Escort", "Escorte des Routes de Khar-Dûn", "Eskorte der Khar-Dûn-Routen", "卡尔敦航线护航", "مرافقة طرق خار دون");
                case "ctr_aurea_lyceum_chart":
                    return Pick(language, "Mapeamento Estelar de Vael-Mora", "Mapeamento Estelar de Vael-Mora", "Vael-Mora Stellar Survey", "Relevé Stellaire de Vael-Mora", "Vael-Mora-Sternvermessung", "瓦尔莫拉星图测绘", "المسح النجمي لفال مورا");
                case "ctr_aurea_outer_ring_survey":
                    return Pick(language, "Reconhecimento dos Anéis Exteriores", "Reconhecimento dos Anéis Exteriores", "Outer Rings Reconnaissance", "Reconnaissance des Anneaux Extérieurs", "Aufklärung der Äußeren Ringe", "外环星带侦察", "استطلاع الحلقات الخارجية");
                case "ctr_aurea_aether_conduits":
                    return Pick(language, "Calibração da Forja Hidrelétrica Aether", "Calibração da Forja Hidroelétrica Aether", "Hydro-Aether Forge Calibration", "Calibration de la Forge Hydro-Aether", "Kalibrierung der Hydro-Aether-Schmiede", "水能以太锻炉校准", "معايرة مسبك الإيثر المائي");
                case "ctr_aurea_quantum_audit":
                    return Pick(language, "Auditoria do Cofre Quântico Imperial", "Auditoria do Cofre Quântico Imperial", "Imperial Quantum Vault Audit", "Audit du Coffre Quantique Impérial", "Prüfung des Imperialen Quantentresors", "帝国量子金库审计", "تدقيق الخزنة الكمومية الإمبراطورية");
                default:
                    return contractId ?? "";
            }
        }

        public static string GetContractDescription(string contractId, GameLanguage language)
        {
            switch (contractId)
            {
                case "ctr_aurea_crystal_supply":
                    return Pick(language,
                        "Entregue 3 Cristais Aether nas Docas Imperiais para estabilizar os 8 anéis de energia.",
                        "Entregue 3 Cristais Aether nos Cais Imperiais para estabilizar os 8 anéis de energia.",
                        "Deliver 3 Aether Crystals to the Imperial Docks to stabilize the 8 energy rings.",
                        "Livrez 3 Cristaux Aether aux Docks Impériaux pour stabiliser les 8 anneaux d'énergie.",
                        "Liefere 3 Aether-Kristalle an die Imperialen Docks zur Stabilisierung der 8 Energieringe.",
                        "向帝国船坞交付3枚以太水晶以稳定八道能量环。",
                        "سلّم 3 بلورات إيثر إلى الأرصفة الإمبراطورية لتثبيت حلقات الطاقة الثماني.");
                case "ctr_aurea_khardun_patrol":
                    return Pick(language,
                        "Visite Khar-Dûn e neutralize 2 hostis para assegurar os comboios mercantes.",
                        "Visite Khar-Dûn e neutralize 2 hostis para assegurar os comboios mercantes.",
                        "Visit Khar-Dûn and defeat 2 hostiles to secure the merchant convoys.",
                        "Visitez Khar-Dûn et éliminez 2 ennemis pour sécuriser les convois marchands.",
                        "Besuche Khar-Dûn und besiege 2 Gegner zur Sicherung der Handelskonvois.",
                        "前往卡尔敦并击败2名敌人以护卫商队。",
                        "قم بزيارة خار دون واقضِ على عدوين لتأمين القوافل التجارية.");
                case "ctr_aurea_lyceum_chart":
                    return Pick(language,
                        "Visite Vael-Mora e entregue 2 Géis Biológicos ao Arquivo Vivo do Liceu.",
                        "Visite Vael-Mora e entregue 2 Géis Biológicos ao Arquivo Vivo do Liceu.",
                        "Visit Vael-Mora and deliver 2 Biological Gels to the Lyceum Living Archive.",
                        "Visitez Vael-Mora et livrez 2 Gels Biologiques aux Archives du Lycée.",
                        "Besuche Vael-Mora und liefere 2 Biologische Gele an das Lyzeum.",
                        "前往瓦尔莫拉并将2份生物凝胶交付学宫档案馆。",
                        "قم بزيارة فال مورا وسلّم 2 من الهلام البيولوجي إلى أرشيف الأكاديمية.");
                case "ctr_aurea_outer_ring_survey":
                    return Pick(language,
                        "Visite Terra Nova e entregue 1 Célula de Dobra para rastrear anomalias orbitais.",
                        "Visite Terra Nova e entregue 1 Célula de Dobra para rastrear anomalias orbitais.",
                        "Visit Terra Nova and deliver 1 Warp Cell to track orbital anomalies.",
                        "Visitez Terra Nova et livrez 1 Cellule de Distorsion pour suivre les anomalies.",
                        "Besuche Terra Nova und liefere 1 Warp-Zelle zur Verfolgung orbitaler Anomalien.",
                        "前往新地球并交付1枚跃迁电池以追踪轨道异常。",
                        "قم بزيارة تيرا نوفا وسلّم خلية طي واحدة لتتبع الشذوذ المداري.");
                case "ctr_aurea_aether_conduits":
                    return Pick(language,
                        "Entregue 3 Minérios de Ferro e 10 Metais Imperiais para calibrar os dutos da Forja.",
                        "Entregue 3 Minérios de Ferro e 10 Metais Imperiais para calibrar os dutos da Forja.",
                        "Deliver 3 Iron Ore and 10 Imperial Metals to calibrate the Forge conduits.",
                        "Livrez 3 Minerais de Fer et 10 Métaux Impériaux pour calibrer les conduits.",
                        "Liefere 3 Eisenerz und 10 Imperiale Metalle zur Kalibrierung der Schmiedeleitungen.",
                        "交付3份铁矿石与10份帝国金属以校准锻炉管道。",
                        "سلّم 3 من خام الحديد و10 من المعادن الإمبراطورية لمعايرة قنوات المسبك.");
                case "ctr_aurea_quantum_audit":
                    return Pick(language,
                        "Apresente 10 Pó de Estrela e 1 Cristal Aether para auditar o lastro do Banco Quântico.",
                        "Apresente 10 Pó de Estrela e 1 Cristal Aether para auditar o lastro do Banco Quântico.",
                        "Provide 10 Star Dust and 1 Aether Crystal to audit the Quantum Bank reserve.",
                        "Fournissez 10 Poussière d'Étoile et 1 Cristal Aether pour auditer la Banque.",
                        "Stelle 10 Sternenstaub und 1 Aether-Kristall für die Tresorprüfung bereit.",
                        "提供10份星尘与1枚以太水晶以审计量子银行储备。",
                        "قدّم 10 من غبار النجوم وبلورة إيثر واحدة لتدقيق احتياطي البنك الكمومي.");
                default:
                    return "";
            }
        }

        public static string GetContractStatusTag(GameLanguage language, bool completed, bool accepted, int minLevel)
        {
            if (completed)
                return Pick(language, "[CONCLUÍDO]", "[CONCLUÍDO]", "[COMPLETED]", "[TERMINÉ]", "[ERLEDIGT]", "[已完成]", "[مكتمل]");
            if (accepted)
                return Pick(language, "[ATIVO]", "[ATIVO]", "[ACTIVE]", "[ACTIF]", "[AKTIV]", "[进行中]", "[نشط]");
            return Pick(language, $"[NV. {minLevel}+]", $"[NV. {minLevel}+]", $"[LV. {minLevel}+]", $"[NIV. {minLevel}+]", $"[ST. {minLevel}+]", $"[等级 {minLevel}+]", $"[مستوى {minLevel}+]");
        }

        public static string GetContractAcceptButton(GameLanguage language, string title, int minLevel)
        {
            return Pick(language,
                $"Aceitar: {title} (Nv. {minLevel}+)",
                $"Aceitar: {title} (Nv. {minLevel}+)",
                $"Accept: {title} (Lv. {minLevel}+)",
                $"Accepter : {title} (Niv. {minLevel}+)",
                $"Annehmen: {title} (St. {minLevel}+)",
                $"接取：{title}（等级 {minLevel}+）",
                $"قبول: {title} (مستوى {minLevel}+)");
        }

        public static string GetContractDeliverButton(GameLanguage language, string title, int rewardSob, int rewardXp)
        {
            return Pick(language,
                $"Entregar & Receber: {title} (+{rewardSob} SOB · +{rewardXp} XP)",
                $"Entregar & Receber: {title} (+{rewardSob} SOB · +{rewardXp} XP)",
                $"Turn In & Claim: {title} (+{rewardSob} SOB · +{rewardXp} XP)",
                $"Livrer & Recevoir : {title} (+{rewardSob} SOB · +{rewardXp} XP)",
                $"Abgeben & Erhalten: {title} (+{rewardSob} SOB · +{rewardXp} EP)",
                $"交付领取：{title}（+{rewardSob} SOB · +{rewardXp} 经验）",
                $"تسليم واستلام: {title} (+{rewardSob} SOB · +{rewardXp} خبرة)");
        }

        public static string GetContractDeliverLockedButton(GameLanguage language, string title)
        {
            return Pick(language,
                $"Requisitos Pendentes: {title}",
                $"Requisitos Pendentes: {title}",
                $"Requirements Pending: {title}",
                $"Prérequis Manquants : {title}",
                $"Voraussetzungen offen: {title}",
                $"条件未满足：{title}",
                $"المتطلبات غير مكتملة: {title}");
        }

        public static string GetContractRequirementsMissingHeader(GameLanguage language)
        {
            return Pick(language,
                "Requisitos faltando para entrega:",
                "Requisitos em falta para entrega:",
                "Missing requirements for turn-in:",
                "Prérequis manquants pour la livraison :",
                "Fehlende Voraussetzungen für Abgabe:",
                "交付尚缺条件：",
                "المتطلبات المتبقية للتسليم:");
        }

        public static string GetContractRequirementLineLevel(GameLanguage language, int current, int required)
        {
            return Pick(language,
                $"Nível do líder: {current}/{required}",
                $"Nível do líder: {current}/{required}",
                $"Leader level: {current}/{required}",
                $"Niveau du chef : {current}/{required}",
                $"Anführerstufe: {current}/{required}",
                $"队长等级：{current}/{required}",
                $"مستوى القائد: {current}/{required}");
        }

        public static string GetContractRequirementLineItem(GameLanguage language, string itemName, int owned, int required)
        {
            return Pick(language,
                $"Item: {itemName} ({owned}/{required})",
                $"Item: {itemName} ({owned}/{required})",
                $"Item: {itemName} ({owned}/{required})",
                $"Objet : {itemName} ({owned}/{required})",
                $"Gegenstand: {itemName} ({owned}/{required})",
                $"物品：{itemName}（{owned}/{required}）",
                $"عنصر: {itemName} ({owned}/{required})");
        }

        public static string GetContractRequirementLineKills(GameLanguage language, string targetLabel, int current, int required)
        {
            return Pick(language,
                $"Abates em {targetLabel}: {current}/{required}",
                $"Abates em {targetLabel}: {current}/{required}",
                $"Defeated in {targetLabel}: {current}/{required}",
                $"Vaincus à {targetLabel} : {current}/{required}",
                $"Besiegt in {targetLabel}: {current}/{required}",
                $"在{targetLabel}击败：{current}/{required}",
                $"الأعداء المهزومون في {targetLabel}: {current}/{required}");
        }

        public static string GetContractRequirementLineVisit(GameLanguage language, string planetName, bool visited)
        {
            string state = visited
                ? Pick(language, "OK", "OK", "OK", "OK", "OK", "已达成", "تم")
                : Pick(language, "Pendente", "Pendente", "Pending", "En attente", "Ausstehend", "未访问", "معلق");
            return Pick(language,
                $"Visitar planeta {planetName}: {state}",
                $"Visitar planeta {planetName}: {state}",
                $"Visit planet {planetName}: {state}",
                $"Visiter la planète {planetName} : {state}",
                $"Planet {planetName} besuchen: {state}",
                $"访问星球 {planetName}：{state}",
                $"زيارة كوكب {planetName}: {state}");
        }

        public static string GetContractRequirementLineResource(GameLanguage language, string resName, int owned, int required)
        {
            return Pick(language,
                $"Recurso: {resName} ({owned}/{required})",
                $"Recurso: {resName} ({owned}/{required})",
                $"Resource: {resName} ({owned}/{required})",
                $"Ressource : {resName} ({owned}/{required})",
                $"Ressource: {resName} ({owned}/{required})",
                $"资源：{resName}（{owned}/{required}）",
                $"مورد: {resName} ({owned}/{required})");
        }

        public static string GetContractValidationError(GameLanguage language, AureaNexoContractValidationStatus status)
        {
            switch (status)
            {
                case AureaNexoContractValidationStatus.ContractMissing:
                    return Pick(language,
                        "Contrato não encontrado no mural.",
                        "Contrato não encontrado no mural.",
                        "Contract not found on the board.",
                        "Contrat introuvable sur le tableau.",
                        "Vertrag nicht an der Tafel gefunden.",
                        "委托板中未找到该契约。",
                        "لم يتم العثور على العقد في اللوحة.");
                case AureaNexoContractValidationStatus.AlreadyCompleted:
                    return GetContractAlreadyCompletedError(language);
                case AureaNexoContractValidationStatus.NotAccepted:
                    return GetContractNotAcceptedError(language);
                case AureaNexoContractValidationStatus.LevelTooLow:
                    return Pick(language,
                        "Nível insuficiente para concluir este contrato.",
                        "Nível insuficiente para concluir este contrato.",
                        "Level too low to complete this contract.",
                        "Niveau insuffisant pour terminer ce contrat.",
                        "Stufe zu niedrig für diesen Vertrag.",
                        "等级不足，无法完成此契约。",
                        "المستوى غير كافٍ لإتمام هذا العقد.");
                case AureaNexoContractValidationStatus.MissingItems:
                    return Pick(language,
                        "Faltam itens obrigatórios no inventário para a entrega.",
                        "Faltam itens obrigatórios no inventário para a entrega.",
                        "Required delivery items are missing from inventory.",
                        "Objets requis manquants dans l'inventaire.",
                        "Erforderliche Liefergegenstände fehlen im Inventar.",
                        "背包中缺少交付所需物品。",
                        "العناصر المطلوبة للتسليم غير متوفرة في الحقيبة.");
                case AureaNexoContractValidationStatus.MissingKills:
                    return Pick(language,
                        "Meta de abates ainda não atingida para este contrato.",
                        "Meta de abates ainda não atingida para este contrato.",
                        "Hunt target count has not been reached yet.",
                        "Objectif d'éliminations non encore atteint.",
                        "Abschussziel wurde noch nicht erreicht.",
                        "尚未达到该契约的讨伐目标数量。",
                        "لم يتم الوصول إلى عدد الأعداء المطلوب بعد.");
                case AureaNexoContractValidationStatus.MissingPlanetVisit:
                    return Pick(language,
                        "Visite primeiro o planeta indicado na ordem imperial.",
                        "Visite primeiro o planeta indicado na ordem imperial.",
                        "Visit the target planet specified in the charter first.",
                        "Visitez d'abord la planète indiquée sur la charte.",
                        "Besuche zuerst den angegebenen Zielplaneten.",
                        "请先访问契约指定的目标星球。",
                        "قم أولاً بزيارة الكوكب المحدد في المهمة.");
                case AureaNexoContractValidationStatus.MissingResources:
                    return Pick(language,
                        "Recursos insuficientes para concluir a entrega.",
                        "Recursos insuficientes para concluir a entrega.",
                        "Insufficient resources to complete the turn-in.",
                        "Ressources insuffisantes pour valider la livraison.",
                        "Nicht genug Ressourcen für die Abgabe.",
                        "资源不足，无法完成交付。",
                        "الموارد غير كافية لإتمام التسليم.");
                default:
                    return "";
            }
        }

        public static string GetContractNotAcceptedError(GameLanguage language)
        {
            return Pick(language,
                "Aceite o contrato antes de tentar entregá-lo.",
                "Aceite o contrato antes de tentar entregá-lo.",
                "Accept the contract before turning it in.",
                "Acceptez le contrat avant de le livrer.",
                "Nimm den Vertrag an, bevor du ihn abgibst.",
                "请先接取契约再尝试交付。",
                "اقبل العقد أولاً قبل محاولة تسليمه.");
        }

        public static string GetContractAlreadyCompletedError(GameLanguage language)
        {
            return Pick(language,
                "Este contrato já foi concluído e pago.",
                "Este contrato já foi concluído e pago.",
                "This contract has already been completed and paid.",
                "Ce contrat a déjà été accompli et payé.",
                "Dieser Vertrag wurde bereits abgeschlossen und bezahlt.",
                "该契约已完成并结算奖励。",
                "تم إتمام هذا العقد وصرف مكافأته بالفعل.");
        }

        public static string GetContractRenewButton(GameLanguage language)
        {
            return Pick(language,
                "Renovar Mural de Ordens Imperiais",
                "Renovar Mural de Ordens Imperiais",
                "Renew Imperial Contracts Board",
                "Renouveler le Tableau des Contrats",
                "Vertragstafel erneuern",
                "刷新帝国契约板",
                "تجديد لوحة العقود الإمبراطورية");
        }

        public static string GetContractRenewCooldownButton(GameLanguage language, string formattedRemaining)
        {
            return Pick(language,
                $"Renovação em espera ({formattedRemaining})",
                $"Renovação em espera ({formattedRemaining})",
                $"Renewal on cooldown ({formattedRemaining})",
                $"Renouvellement en attente ({formattedRemaining})",
                $"Erneuerung bereit in ({formattedRemaining})",
                $"刷新冷却中 ({formattedRemaining})",
                $"التجديد في انتظار ({formattedRemaining})");
        }

        public static string GetContractRenewCapReachedButton(GameLanguage language, int usedToday, int dailyCap)
        {
            return Pick(language,
                $"Limite diário atingido ({usedToday}/{dailyCap})",
                $"Limite diário atingido ({usedToday}/{dailyCap})",
                $"Daily cap reached ({usedToday}/{dailyCap})",
                $"Limite quotidienne atteinte ({usedToday}/{dailyCap})",
                $"Tageslimit erreicht ({usedToday}/{dailyCap})",
                $"已达今日上限 ({usedToday}/{dailyCap})",
                $"تم بلوغ الحد اليومي ({usedToday}/{dailyCap})");
        }

        public static string GetContractRenewedToast(GameLanguage language)
        {
            return Pick(language,
                "Novas ordens imperiais publicadas na Câmara dos Contratos!",
                "Novas ordens imperiais publicadas na Câmara dos Contratos!",
                "New imperial charters posted at the Chamber of Contracts!",
                "Nouvelles chartes publiées à la Chambre des Contrats !",
                "Neue imperiale Aufträge in der Kammer der Verträge ausgehängt!",
                "契约议厅已发布新的帝国委托！",
                "تم نشر مهام إمبراطورية جديدة في غرفة العقود!");
        }

        public static string GetContractAcceptedToast(GameLanguage language, string title, int rewardSob)
        {
            return Pick(language,
                $"Contrato aceito: {title} ({rewardSob} SOB)!",
                $"Contrato aceito: {title} ({rewardSob} SOB)!",
                $"Contract accepted: {title} ({rewardSob} SOB)!",
                $"Contrat accepté : {title} ({rewardSob} SOB) !",
                $"Vertrag angenommen: {title} ({rewardSob} SOB)!",
                $"已接取契约：{title}（{rewardSob} SOB）！",
                $"تم قبول العقد: {title} ({rewardSob} SOB)!");
        }

        public static string GetContractCompletedToast(GameLanguage language, int rewardSob, int rewardXp, int levelsGained)
        {
            string lvNote = levelsGained > 0
                ? Pick(language,
                    $" · LEVEL UP! (+{levelsGained})",
                    $" · LEVEL UP! (+{levelsGained})",
                    $" · LEVEL UP! (+{levelsGained})",
                    $" · NIVEAU SUP ! (+{levelsGained})",
                    $" · STUFENAUFSTIEG! (+{levelsGained})",
                    $" · 升级！(+{levelsGained})",
                    $" · ترقية مستوى! (+{levelsGained})")
                : "";
            return Pick(language,
                $"Contrato concluído! +{rewardSob} SOB e +{rewardXp} XP{lvNote}!",
                $"Contrato concluído! +{rewardSob} SOB e +{rewardXp} XP{lvNote}!",
                $"Contract completed! +{rewardSob} SOB and +{rewardXp} XP{lvNote}!",
                $"Contrat terminé ! +{rewardSob} SOB et +{rewardXp} XP{lvNote} !",
                $"Vertrag abgeschlossen! +{rewardSob} SOB und +{rewardXp} EP{lvNote}!",
                $"契约完成！+{rewardSob} SOB 和 +{rewardXp} 经验{lvNote}！",
                $"اكتمل العقد! +{rewardSob} SOB و+{rewardXp} خبرة{lvNote}!");
        }

        public static string GetContractOpenJournalButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Diário de Missões & Crônicas [J]",
                "Abrir Diário de Missões & Crónicas [J]",
                "Open Mission & Chronicles Journal [J]",
                "Ouvrir le Journal des Missions [J]",
                "Missions- & Chronik-Tagebuch öffnen [J]",
                "打开任务与编年史日志 [J]",
                "فتح سجل المهام والوقائع [J]");
        }

        // ==================== CIDADELA DO CONCLAVE ====================

        public static string GetConclaveModalTitle(GameLanguage language)
        {
            return Pick(language,
                "CIDADELA DO CONCLAVE · CONSELHO DAS 5 FACÇÕES (NORTE)",
                "CIDADELA DO CONCLAVE · CONSELHO DAS 5 FACÇÕES (NORTE)",
                "CITADEL OF THE CONCLAVE · 5 FACTIONS COUNCIL (NORTH)",
                "CITADELLE DU CONCLAVE · CONSEIL DES 5 FACTIONS (NORD)",
                "ZITADELLE DES KONKLAVES · RAT DER 5 FRAKTIONEN (NORD)",
                "议会堡垒 · 五方议会（北星区）",
                "قلعة المجمع · مجلس الفصائل الخمسة (الشمال)");
        }

        public static string GetConclaveSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Trégua Imperial das Cinco Facções & Chancelaria de Clãs",
                "Trégua Imperial das Cinco Facções & Chancelaria de Clãs",
                "Imperial Truce of Five Factions & Clan Chancellery",
                "Trêve Impériale des Cinq Factions & Chancellerie des Clans",
                "Imperialer Frieden der Fünf Fraktionen & Clan-Kanzlei",
                "五方帝国休战协定与公会枢密院",
                "الهدنة الإمبراطورية للفصائل الخمسة ومستشارية العشائر");
        }

        public static string GetConclaveIntro(GameLanguage language)
        {
            return Pick(language,
                "Trégua Imperial das Cinco Facções no Planeta Confederado Galáctico:",
                "Trégua Imperial das Cinco Facções no Planeta Confederado Galáctico:",
                "Imperial Truce of the Five Factions on the Galactic Confederated Planet:",
                "Trêve Impériale des Cinq Factions sur la Planète Confédérée Galactique :",
                "Imperialer Frieden der Fünf Fraktionen auf dem Galaktischen Bundesplaneten:",
                "银河邦联主星上的五方帝国休战协定：",
                "الهدنة الإمبراطورية للفصائل الخمسة على الكوكب الكونفدرالي المجري:");
        }

        public static string GetFactionName(FactionId faction, GameLanguage language)
        {
            switch (faction)
            {
                case FactionId.CrystalConclave:
                    return Pick(language, "Conclave de Cristal", "Conclave de Cristal", "Crystal Conclave", "Conclave de Cristal", "Kristall-Konklave", "水晶议会", "مجمع البلور");
                case FactionId.TerranUnion:
                    return Pick(language, "União Terrana", "União Terrana", "Terran Union", "Union Terrienne", "Terranische Union", "泰拉联盟", "اتحاد تيرا");
                case FactionId.AquaGuild:
                    return Pick(language, "Guilda das Marés", "Guilda das Marés", "Aqua Guild", "Guilde des Marées", "Gezeitengilde", "潮汐公会", "نقابة المد والجزر");
                case FactionId.PyroForge:
                    return Pick(language, "Forja Piro-Imperial", "Forja Piro-Imperial", "Pyro Forge", "Forge Pyro-Impériale", "Pyro-Schmiede", "炽焰锻造团", "مسبك النار الإمبراطوري");
                case FactionId.NomadFreefolk:
                    return Pick(language, "Povo Livre Nômade", "Povo Livre Nômade", "Nomad Freefolk", "Peuple Libre Nomade", "Freies Nomadenvolk", "自由游牧民", "الأحرار الرحل");
                default:
                    return faction.ToString();
            }
        }

        public static string GetFactionSeat(FactionId faction, GameLanguage language)
        {
            switch (faction)
            {
                case FactionId.CrystalConclave:
                    return Pick(language, "Cidadela do Conclave (Norte) & Banco Quântico (NE)", "Cidadela do Conclave (Norte) & Banco Quântico (NE)", "Conclave Citadel (North) & Quantum Bank (NE)", "Citadelle (Nord) & Banque Quantique (NE)", "Zitadelle (Nord) & Quantenbank (NO)", "议会堡垒（北）与量子银行（东北）", "قلعة المجمع (شمال) والبنك الكمومي (ش.ش)");
                case FactionId.TerranUnion:
                    return Pick(language, "Átrio do Soberano (Centro) & Taverna Imperial (SW)", "Átrio do Soberano (Centro) & Taverna Imperial (SW)", "Sovereign Atrium (Center) & Imperial Tavern (SW)", "Atrium (Centre) & Taverne Impériale (SO)", "Atrium (Zentrum) & Imperiale Taverne (SW)", "主权中庭（中）与帝国酒馆（西南）", "بهو السيد (وسط) والحانة الإمبراطورية (ج.غ)");
                case FactionId.AquaGuild:
                    return Pick(language, "Liceu Astral (Oeste) & Botica Cósmica (NW)", "Liceu Astral (Oeste) & Botica Cósmica (NW)", "Astral Lyceum (West) & Cosmic Apothecary (NW)", "Lycée Astral (Ouest) & Apothicairerie (NO)", "Astral-Lyzeum (West) & Apotheke (NW)", "星界学宫（西）与星界药房（西北）", "الأكاديمية النجمية (غرب) والصيدلية (ش.غ)");
                case FactionId.PyroForge:
                    return Pick(language, "Docas Imperiais (Leste) & Forja Aether (SE)", "Cais Imperiais (Este) & Forja Aether (SE)", "Imperial Docks (East) & Aether Forge (SE)", "Docks Impériaux (Est) & Forge Aether (SE)", "Imperiale Docks (Ost) & Aether-Schmiede (SO)", "帝国船坞（东）与以太锻炉（东南）", "الأرصفة (شرق) ومسبك الإيثر (ج.ش)");
                case FactionId.NomadFreefolk:
                    return Pick(language, "Câmara dos Contratos (Sul) & Anel Circular", "Câmara dos Contratos (Sul) & Anel Circular", "Chamber of Contracts (South) & Circular Ring", "Chambre des Contrats (Sud) & Anneau", "Kammer der Verträge (Süd) & Ringpromenade", "契约议厅（南）与星环大道", "غرفة العقود (جنوب) والحلقة الدائرية");
                default:
                    return "";
            }
        }

        public static string GetFactionSpecialty(FactionId faction, GameLanguage language)
        {
            switch (faction)
            {
                case FactionId.CrystalConclave:
                    return Pick(language, "Energia Astral, Lastro Quântico & Defesa Orbital", "Energia Astral, Lastro Quântico & Defesa Orbital", "Astral Energy, Quantum Reserves & Orbital Defense", "Énergie Astrale, Réserves & Défense Orbitale", "Astralenergie, Quantenreserven & Orbitalabwehr", "星界能源、量子储备与轨道防御", "الطاقة النجمية والاحتياطي الكمومي والدفاع المداري");
                case FactionId.TerranUnion:
                    return Pick(language, "Frota de Escolta, Clãs & Colonização", "Frota de Escolta, Clãs & Colonização", "Escort Fleet, Clans & Colonization", "Flotte d'Escorte, Clans & Colonisation", "Eskortflotte, Clans & Kolonisation", "护航舰队、公会与星际开拓", "أسطول المرافقة والعشائر والاستيطان");
                case FactionId.AquaGuild:
                    return Pick(language, "Alquimia, Relíquias, Pesquisa & Navegação", "Alquimia, Relíquias, Pesquisa & Navegação", "Alchemy, Relics, Research & Navigation", "Alchimie, Reliques, Recherche & Navigation", "Alchemie, Relikte, Forschung & Navigation", "炼金术、遗物、研究与星航", "الخيمياء والآثار والبحث والملاحة");
                case FactionId.PyroForge:
                    return Pick(language, "Estaleiros, Forja, Gemas & Metalurgia", "Estaleiros, Forja, Gemas & Metalurgia", "Shipyards, Forge, Gems & Metallurgy", "Chantiers, Forge, Gemmes & Métallurgie", "Werften, Schmiede, Edelsteine & Metallurgie", "船厂、锻造、宝石与冶金", "الترسانات والمسبك والجواهر والتعدين");
                case FactionId.NomadFreefolk:
                    return Pick(language, "Rotas Comerciais, Bolsa Prismática & Contratos", "Rotas Comerciais, Bolsa Prismática & Contratos", "Trade Routes, Prismatic Exchange & Contracts", "Routes Commerciales, Bourse & Contrats", "Handelsrouten, Börse & Verträge", "贸易航线、棱镜交易所与契约", "طرق التجارة والبورصة المنشورية والعقود");
                default:
                    return "";
            }
        }

        public static string GetConclaveOpenClanButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Chancelaria de Clãs (Organização & Guerras)",
                "Abrir Chancelaria de Clãs (Organização & Guerras)",
                "Open Clan Chancellery (Management & Wars)",
                "Ouvrir la Chancellerie des Clans (Guerres)",
                "Clan-Kanzlei öffnen (Verwaltung & Kriege)",
                "打开公会枢密院（管理与战争）",
                "فتح مستشارية العشائر (التنظيم والحروب)");
        }

        public static string GetConclaveSaveVaultButton(GameLanguage language)
        {
            return Pick(language,
                "Salvar & Consolidar XP no Cofre do Conclave",
                "Guardar & Consolidar XP no Cofre do Conclave",
                "Save & Bank XP at the Conclave Vault",
                "Sauvegarder & Sécuriser l'XP au Conclave",
                "Speichern & EP im Konklave-Tresor sichern",
                "在议会金库保存并结算经验",
                "الحفظ وتثبيت الخبرة في خزنة المجمع");
        }

        // ==================== TAVERNA IMPERIAL ====================

        public static string GetTavernModalTitle(GameLanguage language)
        {
            return Pick(language,
                "TAVERNA & GALÉ IMPERIAL · SUDOESTE",
                "TAVERNA & GALÉ IMPERIAL · SUDOESTE",
                "IMPERIAL TAVERN & GALLEY · SOUTHWEST",
                "TAVERNE & GALÈRE IMPÉRIALE · SUD-OUEST",
                "IMPERIALE TAVERNE & KOMBÜSE · SÜDWEST",
                "帝国酒馆与星航膳堂 · 西南星区",
                "الحانة والمطبخ الإمبراطوري · الجنوب الغربي");
        }

        public static string GetTavernSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Banquetes, Descanso Integral & Elixires",
                "Banquetes, Descanso Integral & Elixires",
                "Banquets, Full Restoration & Elixirs",
                "Banquets, Repos Complet & Élixirs",
                "Bankette, Volle Erholung & Elixiere",
                "盛宴、全队休整与灵液",
                "ولائم واستشفاء كامل وإكسير");
        }

        public static string GetKitchenAureaTavernTitle(GameLanguage language)
        {
            return Pick(language,
                "COZINHA CÓSMICA IMPERIAL · TAVERNA & GALÉ",
                "COZINHA CÓSMICA IMPERIAL · TAVERNA & GALÉ",
                "IMPERIAL COSMIC KITCHEN · TAVERN & GALLEY",
                "CUISINE COSMIQUE IMPÉRIALE · TAVERNE & GALÈRE",
                "IMPERIALE KOSMISCHE KÜCHE · TAVERNE & KOMBÜSE",
                "帝国星界厨房 · 酒馆与星航膳堂",
                "المطبخ الكوني الإمبراطوري · الحانة والمطبخ");
        }

        public static string GetTavernBody(GameLanguage language, int partyCount)
        {
            int count = Math.Max(0, partyCount);
            bool single = count == 1;
            string brCount = single ? "1 herói na equipe ativa" : $"{count} heróis na equipe ativa";
            string ptCount = single ? "1 herói na equipa ativa" : $"{count} heróis na equipa ativa";
            string enCount = single ? "1 hero in active party" : $"{count} heroes in active party";
            string frCount = count <= 1 ? $"{count} héros actif" : $"{count} héros actifs";
            string alCount = single ? "1 aktiver Held" : $"{count} aktive Helden";
            string chCount = $"当前出战 {count} 名英雄";
            string arCount = count == 1
                ? "بطل واحد في الفريق النشط"
                : count == 2
                    ? "بطلان في الفريق النشط"
                    : (count >= 3 && count <= 10)
                        ? $"{count} أبطال في الفريق النشط"
                        : count == 0
                            ? "0 بطل في الفريق النشط"
                            : $"{count} بطلاً في الفريق النشط";

            return Pick(language,
                $"Bem-vindo à Taverna & Galé Imperial do Setor Sudoeste ({brCount}).\n\n- Prepare banquetes de combate e bebidas raras na Cozinha Cósmica completa;\n- Ou descanse nas Termas Imperiais para restaurar 100% de HP e MP gratuitamente.",
                $"Bem-vindo à Taverna & Galé Imperial do Setor Sudoeste ({ptCount}).\n\n- Prepare banquetes de combate e bebidas raras na Cozinha Cósmica completa;\n- Ou descanse nas Termas Imperiais para restaurar 100% de HP e MP gratuitamente.",
                $"Welcome to the Southwest Imperial Tavern & Galley ({enCount}).\n\n- Cook combat banquets and rare drinks in the Cosmic Kitchen;\n- Or rest in the Imperial Baths to restore 100% HP and MP for free.",
                $"Bienvenue à la Taverne & Galère Impériale ({frCount}).\n\n- Préparez des banquets et boissons rares dans la Cuisine Cosmique ;\n- Ou reposez-vous aux Thermes pour restaurer 100% des PV et PM gratuitement.",
                $"Willkommen in der Imperialen Taverne ({alCount}).\n\n- Bereite Kampfbankette in der Kosmischen Küche zu;\n- Oder erhole dich in den Thermen für 100% LP & MP kostenlos.",
                $"欢迎来到西南帝国酒馆与星航膳堂（{chCount}）。\n\n- 在星界厨房烹制战斗盛宴与稀有饮品；\n- 或在帝国浴场免费恢复全队100%生命与法力。",
                $"مرحباً بك في الحانة والمطبخ الإمبراطوري ({arCount}).\n\n- حضّر ولائم القتال والمشروبات النادرة في المطبخ الكوني؛\n- أو استرح في الحمامات الإمبراطورية لاستعادة 100% من الصحة والطاقة مجاناً.");
        }

        public static string GetTavernKitchenCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Prepare banquetes de combate, pratos raros e bebidas especiais com bônus temporários.",
                "Prepare banquetes de combate, pratos raros e bebidas especiais com bónus temporários.",
                "Cook combat banquets, rare dishes, and special drinks that grant temporary buffs.",
                "Préparez des banquets de combat, plats rares et boissons aux bonus temporaires.",
                "Bereite Kampfbankette, seltene Gerichte und Spezialgetränke mit temporären Boni zu.",
                "烹制战斗盛宴、稀有料理与特色饮品，获取临时战斗增益。",
                "حضّر ولائم القتال والأطباق النادرة والمشروبات الخاصة لمنح تعزيزات مؤقتة.");
        }

        public static string GetTavernTermasCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Restaura 100% de HP e MP dos heróis vivos da equipe ativa gratuitamente.",
                "Restaura 100% de HP e MP dos heróis vivos da equipa ativa gratuitamente.",
                "Restores 100% HP and MP for living heroes in the active squad for free.",
                "Restaure gratuitement 100% des PV et PM des héros vivants de l'équipe active.",
                "Stellt kostenlos 100% LP und MP aller lebenden Helden im aktiven Trupp wieder her.",
                "免费为当前出战小队中所有存活英雄恢复100%生命与法力。",
                "يستعيد 100% من الصحة والطاقة مجاناً للأبطال الأحياء في الفريق النشط.");
        }

        public static string GetTavernApothecaryCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Poções raras, panacéia estelar, elixires de sorte e destilados lendários.",
                "Poções raras, panaceia estelar, elixires de sorte e destilados lendários.",
                "Rare potions, stellar panacea, fortune elixirs, and legendary distillates.",
                "Potions rares, panacée stellaire, élixirs de chance et distillats légendaires.",
                "Seltene Tränke, Sternenpanazee, Glückselixiere und legendäre Destillate.",
                "提供稀有药水、星界万灵药、幸运灵液与传说级蒸馏饮品。",
                "جرعات نادرة وترياق نجمي وإكسير حظ ومشروبات مقطرة أسطورية.");
        }

        public static string GetTavernRestSkippedDeadNote(GameLanguage language, int deadCount)
        {
            int count = Math.Max(0, deadCount);
            bool single = count == 1;
            string arNote = count == 1
                ? "تم تخطي بطل واحد متوفى نهائياً."
                : count == 2
                    ? "تم تخطي بطلين متوفيين نهائياً."
                    : (count >= 3 && count <= 10)
                        ? $"تم تخطي {count} أبطال متوفين نهائياً."
                        : count == 0
                            ? "تم تخطي 0 بطل متوفى نهائياً."
                            : $"تم تخطي {count} بطلاً متوفياً نهائياً.";

            return Pick(language,
                single ? "1 herói falecido permanentemente não foi restaurado." : $"{count} heróis falecidos permanentemente não foram restaurados.",
                single ? "1 herói falecido permanentemente não foi restaurado." : $"{count} heróis falecidos permanentemente não foram restaurados.",
                single ? "1 permanently fallen hero was skipped." : $"{count} permanently fallen heroes were skipped.",
                count <= 1 ? $"{count} héros tombé définitivement a été ignoré." : $"{count} héros tombés définitivement ont été ignorés.",
                single ? "1 dauerhaft gefallener Held wurde übersprungen." : $"{count} dauerhaft gefallene Helden wurden übersprungen.",
                $"{count} 名永久阵亡的英雄未被恢复。",
                arNote);
        }

        public static string GetTavernOpenKitchenButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Cozinha Cósmica Imperial (Receitas & Banquetes)",
                "Abrir Cozinha Cósmica Imperial (Receitas & Banquetes)",
                "Open Imperial Cosmic Kitchen (Recipes & Banquets)",
                "Ouvrir la Cuisine Cosmique (Recettes & Banquets)",
                "Kosmische Küche öffnen (Rezepte & Bankette)",
                "打开帝国星界厨房（食谱与盛宴）",
                "فتح المطبخ الكوني الإمبراطوري (الوصفات والولائم)");
        }

        public static string GetTavernRestButton(GameLanguage language)
        {
            return Pick(language,
                "Descansar nas Termas Imperiais (Restaurar 100% HP & MP)",
                "Descansar nas Termas Imperiais (Restaurar 100% HP & MP)",
                "Rest at Imperial Baths (Restore 100% HP & MP)",
                "Se reposer aux Thermes (Restaurer 100% PV & PM)",
                "In den Thermen ruhen (100% LP & MP wiederherstellen)",
                "在帝国浴场休息（恢复100%生命与法力）",
                "الاستراحة في الحمامات الإمبراطورية (100% صحة وطاقة)");
        }

        public static string GetTavernGoApothecaryButton(GameLanguage language)
        {
            return Pick(language,
                "Ir à Botica Cósmica (Poções & Bebidas)",
                "Ir à Botica Cósmica (Poções & Bebidas)",
                "Go to Cosmic Apothecary (Potions & Drinks)",
                "Aller à l'Apothicairerie (Potions & Boissons)",
                "Zur Kosmischen Apotheke (Tränke & Getränke)",
                "前往星界药房（药水与饮品）",
                "الانتقال إلى الصيدلية الكونية (الجرعات والمشروبات)");
        }

        public static string GetTavernRestedToast(GameLanguage language)
        {
            return Pick(language,
                "Equipe revigorada nas Termas Imperiais de Áurea-Nexo: 100% HP e MP restaurados!",
                "Equipa revigorada nas Termas Imperiais de Áurea-Nexo: 100% HP e MP restaurados!",
                "Squad refreshed at the Imperial Baths of Aurea-Nexo: 100% HP & MP restored!",
                "Équipe revigorée aux Thermes Impériaux d'Aurea-Nexo : 100% PV et PM restaurés !",
                "Trupp in den Imperialen Thermen von Aurea-Nexo erholt: 100% LP & MP!",
                "小队已在奥雷亚帝国浴场休整完毕：生命与法力100%恢复！",
                "انتعش الفريق في حمامات أوريا نيكسو الإمبراطورية: تمت استعادة 100% صحة وطاقة!");
        }

        // ==================== LICEU ASTRAL ====================

        public static string GetLyceumModalTitle(GameLanguage language)
        {
            return Pick(language,
                "LICEU ASTRAL & ARQUIVO VIVO · OESTE",
                "LICEU ASTRAL & ARQUIVO VIVO · OESTE",
                "ASTRAL LYCEUM & LIVING ARCHIVE · WEST",
                "LYCÉE ASTRAL & ARCHIVES VIVANTES · OUEST",
                "ASTRAL-LYZEUM & LEBENDES ARCHIV · WEST",
                "星界学宫与活态档案馆 · 西星区",
                "الأكاديمية النجمية والأرشيف الحي · الغرب");
        }

        public static string GetLyceumSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Arquivo Vivo, Bestiário & Observatório Orbital",
                "Arquivo Vivo, Bestiário & Observatório Orbital",
                "Living Archive, Bestiary & Orbital Observatory",
                "Archives Vivantes, Bestiaire & Observatoire Orbital",
                "Lebendes Archiv, Bestiarium & Orbitalobservatorium",
                "活态档案馆、图鉴与轨道观星台",
                "الأرشيف الحي والموسوعة والمرصد المداري");
        }

        public static string GetLyceumBody(GameLanguage language, int planetCount, int bestiaryCount)
        {
            return Pick(language,
                $"Arquivo Vivo do Planeta Confederado Galáctico (Áurea-Nexo):\n\n- Planetas Mapeados no Setor: {planetCount}\n- Espécies Catalogadas no Bestiário: {bestiaryCount}\n- Esfera Celeste e Telescópios: Alinhamento Nominal",
                $"Arquivo Vivo do Planeta Confederado Galáctico (Áurea-Nexo):\n\n- Planetas Mapeados no Setor: {planetCount}\n- Espécies Catalogadas no Bestiário: {bestiaryCount}\n- Esfera Celeste e Telescópios: Alinhamento Nominal",
                $"Living Archive of the Galactic Confederated Planet (Aurea-Nexo):\n\n- Mapped Sector Planets: {planetCount}\n- Cataloged Bestiary Species: {bestiaryCount}\n- Celestial Sphere & Telescopes: Nominal Alignment",
                $"Archives Vivantes d'Aurea-Nexo :\n\n- Planètes Cartographiées : {planetCount}\n- Espèces du Bestiaire : {bestiaryCount}\n- Sphère Céleste & Télescopes : Alignement Nominal",
                $"Lebendes Archiv von Aurea-Nexo:\n\n- Kartierte Planeten: {planetCount}\n- Bestiarium-Spezies: {bestiaryCount}\n- Himmelssphäre & Teleskope: Nominal ausgerichtet",
                $"奥雷亚枢纽活态档案馆：\n\n- 星区已测绘星球：{planetCount}\n- 图鉴已记录物种：{bestiaryCount}\n- 天球仪与望远镜：校准正常",
                $"الأرشيف الحي لأوريا نيكسو:\n\n- الكواكب المرسومة في القطاع: {planetCount}\n- الأنواع المسجلة في الموسوعة: {bestiaryCount}\n- الكرة السماوية والمقاريب: محاذاة مستقرة");
        }

        public static string GetLyceumBestiaryCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Consulte espécies descobertas, fraquezas elementais e registros de caça.",
                "Consulte espécies descobertas, fraquezas elementais e registos de caça.",
                "Review discovered species, elemental weaknesses, and hunting records.",
                "Consultez les espèces découvertes, faiblesses élémentaires et bilans de chasse.",
                "Sieh entdeckte Spezies, Elementarschwächen und Jagdprotokolle ein.",
                "查阅已发现物种、元素弱点与讨伐记录。",
                "استعرض الأنواع المكتشفة ونقاط الضعف العنصرية وسجلات الصيد.");
        }

        public static string GetLyceumJournalCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Acompanhe missões ativas, contratos imperiais e crônicas da expedição.",
                "Acompanhe missões ativas, contratos imperiais e crónicas da expedição.",
                "Track active quests, imperial contracts, and expedition chronicles.",
                "Suivez les quêtes actives, contrats impériaux et chroniques d'expédition.",
                "Verfolge aktive Quests, imperiale Verträge und Expeditionschroniken.",
                "追踪进行中的任务、帝国契约与远征编年史。",
                "تابع المهام النشطة والعقود الإمبراطورية ووقائع الرحلة.");
        }

        public static string GetLyceumCosmosCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Explore a visão orbital de 360 graus dos distritos, anéis e rotas estelares.",
                "Explore a visão orbital de 360 graus dos distritos, anéis e rotas estelares.",
                "Inspect the 360-degree orbital overview of districts, rings, and star routes.",
                "Explorez la vue orbitale à 360 degrés des quartiers, anneaux et routes.",
                "Erkunde die 360-Grad-Orbitalsicht der Viertel, Ringe und Sternrouten.",
                "纵览九大星区、外环大道与星际航线的360度轨道全景。",
                "استعرض المنظور المداري بزاوية 360 درجة للمناطق والحلقات والمسارات النجمية.");
        }

        public static string GetLyceumPlazaCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Retorne instantaneamente ao Astrolábio Central na Praça da Estrela.",
                "Regresse instantaneamente ao Astrolábio Central na Praça da Estrela.",
                "Return instantly to the Central Astrolabe in Star Plaza.",
                "Revenez instantanément à l'Astrolabe Central de la Place de l'Étoile.",
                "Kehre sofort zum Zentralen Astrolabium auf dem Sternplatz zurück.",
                "立即传送回星辉广场的中央星盘。",
                "عد فوراً إلى الإسطرلاب المركزي في ساحة النجم.");
        }

        public static string GetLyceumOpenBestiaryButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Bestiário Cósmico Completo",
                "Abrir Bestiário Cósmico Completo",
                "Open Full Cosmic Bestiary",
                "Ouvrir le Bestiaire Cosmique Complet",
                "Vollständiges Bestiarium öffnen",
                "打开完整星界图鉴",
                "فتح الموسوعة الكونية الكاملة");
        }

        public static string GetLyceumOpenJournalButton(GameLanguage language)
        {
            return GetContractOpenJournalButton(language);
        }

        public static string GetLyceumOpenOverviewButton(GameLanguage language)
        {
            return Pick(language,
                "Abrir Vista Cósmica Estelar [V]",
                "Abrir Vista Cósmica Estelar [V]",
                "Open Cosmic Star Overview [V]",
                "Ouvrir la Vue Cosmique Stellaire [V]",
                "Kosmische Sternübersicht öffnen [V]",
                "打开星际俯瞰视图 [V]",
                "فتح المنظور النجمي الكوني [V]");
        }

        public static string GetLyceumGoPlazaButton(GameLanguage language)
        {
            return Pick(language,
                "Teletransporte para a Praça da Estrela",
                "Teletransporte para a Praça da Estrela",
                "Teleport to Star Plaza",
                "Téléportation vers la Place de l'Étoile",
                "Zum Sternplatz teleportieren",
                "传送至星辉广场",
                "الانتقال الفوري إلى ساحة النجم");
        }

        // ==================== DOCAS IMPERIAIS ====================

        public static string GetDocksSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Píeres Orbitais, Estaleiro & Embarque Interplanetário",
                "Cais Orbitais, Estaleiro & Embarque Interplanetário",
                "Orbital Piers, Shipyard & Interplanetary Departure",
                "Quais Orbitaux, Chantier & Départ Interplanétaire",
                "Orbitalpiers, Werft & Interplanetarer Abflug",
                "轨道码头、星舰船厂与星际启航",
                "الأرصفة المدارية والترسانة والمغادرة بين الكواكب");
        }

        public static string GetDocksLaunchCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Decole em voo 3D para o mapa cósmico e navegue entre planetas e setores.",
                "Descole em voo 3D para o mapa cósmico e navegue entre planetas e setores.",
                "Launch into 3D space toward the cosmic map to travel between planets and sectors.",
                "Décollez vers l'espace 3D et la carte cosmique pour voyager entre les planètes.",
                "Starte in den 3D-Weltraum zur Sternenkarte und reise zwischen Planeten.",
                "升空进入3D太空与星图，在各大星球与星区间航行。",
                "أقلع إلى الفضاء ثلاثي الأبعاد والخريطة الكونية للتنقل بين الكواكب والقطاعات.");
        }

        public static string GetDocksShipyardCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Configure equipamentos, armas, escudos e módulos da nave ativa.",
                "Configure equipamentos, armas, escudos e módulos da nave ativa.",
                "Configure loadouts, weapons, shields, and modules for your active ship.",
                "Configurez équipements, armes, boucliers et modules du vaisseau actif.",
                "Konfiguriere Ausrüstung, Waffen, Schilde und Module deines aktiven Schiffs.",
                "配置当前星舰的装备、武器、护盾与核心模块。",
                "اضبط العتاد والأسلحة والدروع ووحدات السفينة النشطة.");
        }

        public static string GetDocksMotherShipCardDesc(GameLanguage language)
        {
            return Pick(language,
                "Transfira-se diretamente para o hangar e convés de comando da Nave-Mãe de ANU.",
                "Transfira-se diretamente para o hangar e convés de comando da Nave-Mãe de ANU.",
                "Transfer directly to the hangar and command deck of the ANU MotherShip.",
                "Transférez-vous directement vers le hangar et le pont du Vaisseau-Mère d'ANU.",
                "Wechsle direkt in den Hangar und auf die Kommandobrücke des ANU-Mutterschiffs.",
                "直接返回阿努母舰的机库与指挥甲板。",
                "انتقل مباشرة إلى حظيرة وقيادة السفينة الأم أنو.");
        }

        // ==================== VIAGEM RÁPIDA ====================

        public static string GetFastTravelModalTitle(GameLanguage language)
        {
            return Pick(language,
                "PLANETA CONFEDERADO GALÁCTICO · VIAGEM RÁPIDA (9 DISTRITOS)",
                "PLANETA CONFEDERADO GALÁCTICO · VIAGEM RÁPIDA (9 DISTRITOS)",
                "GALACTIC CONFEDERATED PLANET · FAST TRAVEL (9 DISTRICTS)",
                "PLANÈTE CONFÉDÉRÉE GALACTIQUE · VOYAGE RAPIDE (9 QUARTIERS)",
                "GALAKTISCHER BUNDESPLANET · SCHNELLREISE (9 VIERTEL)",
                "银河邦联主星 · 快速传送（九大区）",
                "الكوكب الكونفدرالي المجري · السفر السريع (9 مناطق)");
        }

        public static string GetFastTravelSubtitle(GameLanguage language)
        {
            return Pick(language,
                "Trânsito Instantâneo pelos 9 Distritos & Decolagem Orbital",
                "Trânsito Instantâneo pelos 9 Distritos & Descolagem Orbital",
                "Instant Transit Across 9 Districts & Orbital Launch",
                "Transit Instantané entre les 9 Quartiers & Décollage Orbital",
                "Sofortreise durch 9 Viertel & Orbitalstart",
                "九大星区瞬时传送与轨道启航",
                "تنقل فوري عبر 9 مناطق وإقلاع مداري");
        }

        public static string GetFastTravelBody(GameLanguage language, int loadedModels, int totalModels, int stationCount)
        {
            return Pick(language,
                $"Escolha qualquer ponta da Estrela de Áurea-Nexo ou decole para o Mapa Cósmico.\nModelos 3D ativos: {loadedModels}/{totalModels} reais · {stationCount} entradas/estações [F].",
                $"Escolha qualquer ponta da Estrela de Áurea-Nexo ou descole para o Mapa Cósmico.\nModelos 3D ativos: {loadedModels}/{totalModels} reais · {stationCount} entradas/estações [F].",
                $"Choose any point of the Aurea-Nexo Star or launch to the Cosmic Map.\nActive 3D models: {loadedModels}/{totalModels} real · {stationCount} entrances/stations [F].",
                $"Choisissez une pointe d'Aurea-Nexo ou décollez vers la Carte Cosmique.\nModèles 3D actifs : {loadedModels}/{totalModels} · {stationCount} stations [F].",
                $"Wähle eine Spitze des Aurea-Nexo-Sterns oder starte zur Sternenkarte.\nAktive 3D-Modelle: {loadedModels}/{totalModels} · {stationCount} Stationen [F].",
                $"选择奥雷亚星城的任意星区，或升空前往星图。\n当前3D模型：{loadedModels}/{totalModels} · {stationCount} 个交互点 [F]。",
                $"اختر أي طرف في نجمة أوريا نيكسو أو أقلع إلى الخريطة الكونية.\nالنماذج ثلاثية الأبعاد: {loadedModels}/{totalModels} · {stationCount} محطة [F].");
        }

        public static string GetFastTravelDistrictButton(AureaNexoDistrict district, GameLanguage language)
        {
            return GetDistrictName(district, language);
        }

        public static string GetFastTravelLaunchSpaceButton(GameLanguage language)
        {
            return Pick(language,
                "Decolar para o Espaço 3D (Mapa Cósmico)",
                "Descolar para o Espaço 3D (Mapa Cósmico)",
                "Launch to 3D Space (Cosmic Map)",
                "Décoller vers l'Espace 3D (Carte Cosmique)",
                "Ins 3D-All starten (Sternenkarte)",
                "升空进入3D太空（星图）",
                "الإقلاع إلى الفضاء ثلاثي الأبعاد (الخريطة الكونية)");
        }

        public static string GetFastTravelReturnMotherShipButton(GameLanguage language)
        {
            return Pick(language,
                "Retornar à Nave-Mãe de ANU",
                "Regressar à Nave-Mãe de ANU",
                "Return to ANU MotherShip",
                "Retourner au Vaisseau-Mère d'ANU",
                "Zum ANU-Mutterschiff zurückkehren",
                "返回阿努母舰",
                "العودة إلى السفينة الأم أنو");
        }

        // ==================== NAVE-MÃE -> ÁUREA-NEXO ====================

        public static string GetMotherShipTravelToAureaNexoButton(GameLanguage language)
        {
            return Pick(language,
                "Viajar para Áurea-Nexo (Capital)",
                "Viajar para Áurea-Nexo (Capital)",
                "Travel to Aurea-Nexo (Capital)",
                "Aller à Aurea-Nexo (Capitale)",
                "Nach Aurea-Nexo reisen (Hauptstadt)",
                "前往奥雷亚枢纽（主城）",
                "السفر إلى أوريا نيكسو (العاصمة)");
        }

        public static string GetMotherShipTravelToAureaNexoHint(GameLanguage language)
        {
            return Pick(language,
                "9 Distritos, 13 Interiores 3D: Grande Empório, Botica, Bolsa, Banco, Forja Aether, Taverna, Termas e Contratos",
                "9 Distritos, 13 Interiores 3D: Grande Empório, Botica, Bolsa, Banco, Forja Aether, Taverna, Termas e Contratos",
                "9 Districts, 13 3D Interiors: Grand Emporium, Apothecary, Exchange, Bank, Aether Forge, Tavern, Baths & Contracts",
                "9 Quartiers, 13 Intérieurs 3D : Grand Emporium, Apothicairerie, Bourse, Banque, Forge Aether, Taverne, Thermes & Contrats",
                "9 Viertel, 13 3D-Innenräume: Großemporium, Apotheke, Börse, Bank, Aether-Schmiede, Taverne, Thermen & Verträge",
                "九大区与13处3D室内：大商行、药房、交易所、银行、以太锻炉、酒馆、浴场与契约议厅",
                "9 مناطق و13 داخلياً 3D: السوق الكبرى، الصيدلية، البورصة، البنك، مسبك الإيثر، الحانة، الحمامات والعقود");
        }

        public static string GetMotherShipElevatorAureaKicker(GameLanguage language)
        {
            return Pick(language,
                "PLANETA 05 // CAPITAL CONFEDERADA",
                "PLANETA 05 // CAPITAL CONFEDERADA",
                "PLANET 05 // CONFEDERATED CAPITAL",
                "PLANÈTE 05 // CAPITALE CONFÉDÉRÉE",
                "PLANET 05 // BUNDESHAUPTSTADT",
                "行星 05 // 邦联主城",
                "الكوكب 05 // العاصمة الكونفدرالية");
        }

        public static string GetMotherShipElevatorAureaCardTitle(GameLanguage language)
        {
            return Pick(language,
                "ÁUREA-NEXO · CIDADE PRINCIPAL",
                "ÁUREA-NEXO · CIDADE PRINCIPAL",
                "AUREA-NEXO · MAIN CITY",
                "AUREA-NEXO · VILLE PRINCIPALE",
                "AUREA-NEXO · HAUPTSTADT",
                "奥雷亚枢纽 · 主城",
                "أوريا نيكسو · المدينة الرئيسية");
        }

        public static string GetMotherShipElevatorAureaBadge(GameLanguage language)
        {
            return Pick(language,
                "9 DIST",
                "9 DIST",
                "9 DIST",
                "9 QUART",
                "9 VIERT",
                "九大区",
                "9 مناطق");
        }

        public static string GetMotherShipElevatorAureaShortCode(GameLanguage language)
        {
            return "ANX";
        }

        public static string[] GetMotherShipElevatorAureaTags(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return new[] { "9 Distritos · 13 Interiores", "Empório · Bolsa · Forja", "14 NPCs · Contratos" };
                case GameLanguage.EN:
                    return new[] { "9 Districts · 13 Interiors", "Emporium · Exchange · Forge", "14 NPCs · Contracts" };
                case GameLanguage.FR:
                    return new[] { "9 Quartiers · 13 Intérieurs", "Emporium · Bourse · Forge", "14 PNJ · Contrats" };
                case GameLanguage.AL:
                    return new[] { "9 Viertel · 13 Innenräume", "Markt · Börse · Schmiede", "14 NPCs · Verträge" };
                case GameLanguage.CH:
                    return new[] { "九大区 · 13处室内", "商行 · 交易所 · 锻炉", "14名NPC · 契约" };
                case GameLanguage.AR:
                    return new[] { "9 مناطق · 13 داخلياً", "سوق · بورصة · مسبك", "14 شخصية · عقود" };
                default:
                    return new[] { "9 Distritos · 13 Interiores", "Empório · Bolsa · Forja", "14 NPCs · Contratos" };
            }
        }

        public static string GetMotherShipElevatorAureaActionLabel(GameLanguage language)
        {
            return Pick(language,
                "VIAJAR · ÁTRIO",
                "VIAJAR · ÁTRIO",
                "TRAVEL · ATRIUM",
                "ALLER · ATRIUM",
                "REISEN · ATRIUM",
                "前往 · 中庭",
                "السفر · البهو");
        }

        public static string GetMotherShipElevatorFooterSelectHint(GameLanguage language)
        {
            return Pick(language,
                "Selecionar Destino",
                "Selecionar Destino",
                "Select Destination",
                "Choisir une Destination",
                "Ziel Auswählen",
                "选择目的地",
                "اختر الوجهة");
        }

        // ==================== COMUNS / UTILITÁRIOS ====================

        public static string GetModalCloseButton(GameLanguage language)
        {
            return Pick(language, "Fechar [ESC]", "Fechar [ESC]", "Close [ESC]", "Fermer [ESC]", "Schließen [ESC]", "关闭 [ESC]", "إغلاق [ESC]");
        }

        public static string GetCommonInventoryFullToast(GameLanguage language)
        {
            return Pick(language,
                "Inventário sem espaço ou limite de peso atingido.",
                "Inventário sem espaço ou limite de peso atingido.",
                "Inventory is full or weight limit reached.",
                "Inventaire plein ou limite de poids atteinte.",
                "Inventar voll oder Gewichtslimit erreicht.",
                "背包空间不足或已达到负重上限。",
                "الحقيبة ممتلئة أو تم بلوغ حد الوزن.");
        }

        public static string GetCommonInsufficientSobToast(GameLanguage language, int neededSob)
        {
            return Pick(language,
                $"SOB insuficiente: precisa de {neededSob} SOB.",
                $"SOB insuficiente: precisa de {neededSob} SOB.",
                $"Not enough SOB: requires {neededSob} SOB.",
                $"SOB insuffisant : {neededSob} SOB requis.",
                $"Nicht genug SOB: {neededSob} SOB benötigt.",
                $"SOB不足：需要 {neededSob} SOB。",
                $"رصيد SOB غير كافٍ: المطلوب {neededSob} SOB.");
        }

        public static string GetFormatCooldown(GameLanguage language, long remainingSeconds)
        {
            if (remainingSeconds < 0) remainingSeconds = 0;
            long h = remainingSeconds / 3600;
            long m = (remainingSeconds % 3600) / 60;
            long s = remainingSeconds % 60;
            return h > 0 ? $"{h:00}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
        }

        public static string GetStationPrompt(AureaNexoStationKind kind, GameLanguage language)
        {
            string tag = GetShortStationTag(kind, language);
            if (string.IsNullOrEmpty(tag))
                return Pick(language, "[F] Interagir", "[F] Interagir", "[F] Interact", "[F] Interagir", "[F] Interagieren", "[F] 交互", "[F] تفاعل");
            return Pick(language,
                $"[F] {tag}",
                $"[F] {tag}",
                $"[F] {tag}",
                $"[F] {tag}",
                $"[F] {tag}",
                $"[F] {tag}",
                $"[F] {tag}");
        }

        // ==================== DIÁLOGO / ATALHO RÁPIDO ====================

        public static string GetDialogueAdvanceLabel(GameLanguage language)
        {
            return Pick(language, "Avançar", "Avançar", "Advance", "Suivant", "Weiter", "继续", "التالي");
        }

        public static string GetDialogueClickLabel(GameLanguage language)
        {
            return Pick(language, "Clique", "Clique", "Click", "Clic", "Klick", "点击", "نقر");
        }

        public static string GetDialogueSkipLabel(GameLanguage language)
        {
            return Pick(language, "Pular", "Saltar", "Skip", "Passer", "Überspringen", "跳过", "تخطي");
        }

        public static string GetDialogueQuickShopLabel(GameLanguage language)
        {
            return Pick(language, "Ir para Loja", "Ir para Loja", "Go to Shop", "Aller à la Boutique", "Zum Laden", "前往商店", "انتقل إلى المتجر");
        }

        public static string GetDialogueGoToServiceLabel(AureaNexoStationKind kind, GameLanguage language)
        {
            switch (kind)
            {
                case AureaNexoStationKind.GrandEmporiumShop:
                    return Pick(language, "Ir ao Empório", "Ir ao Empório", "Go to Shop", "Boutique", "Zum Markt", "前往商行", "إلى السوق");
                case AureaNexoStationKind.CosmicApothecary:
                    return Pick(language, "Ir à Botica", "Ir à Botica", "Go to Apothecary", "Apothicairerie", "Zur Apotheke", "前往药房", "إلى الصيدلية");
                case AureaNexoStationKind.PrismaticExchangeMarket:
                    return Pick(language, "Ir ao Mercado", "Ir ao Mercado", "Go to Exchange", "Bourse", "Zur Börse", "前往交易所", "إلى البورصة");
                case AureaNexoStationKind.QuantumBankExchange:
                    return Pick(language, "Ir ao Banco", "Ir ao Banco", "Go to Bank", "Banque", "Zur Bank", "前往银行", "إلى البنك");
                case AureaNexoStationKind.ImperialForgeWorkshop:
                    return Pick(language, "Ir à Forja", "Ir à Forja", "Go to Forge", "Forge", "Zur Schmiede", "前往锻炉", "إلى المسبك");
                case AureaNexoStationKind.ImperialTavernKitchen:
                    return Pick(language, "Ir à Taverna", "Ir à Taverna", "Go to Tavern", "Taverne", "Zur Taverne", "前往酒馆", "إلى الحانة");
                case AureaNexoStationKind.ContractsBoard:
                    return Pick(language, "Ir a Contratos", "Ir a Contratos", "Go to Contracts", "Contrats", "Verträge", "前往契约", "إلى العقود");
                case AureaNexoStationKind.ImperialDocksLaunchSpace:
                    return Pick(language, "Ir às Docas", "Ir ao Cais", "Go to Docks", "Docks", "Zu den Docks", "前往船坞", "إلى الأرصفة");
                case AureaNexoStationKind.AstralLyceumCodex:
                    return Pick(language, "Ir ao Liceu", "Ir ao Liceu", "Go to Lyceum", "Lycée", "Zum Lyzeum", "前往学宫", "إلى الأكاديمية");
                case AureaNexoStationKind.ConclaveDiplomacy:
                    return Pick(language, "Ir ao Conclave", "Ir ao Conclave", "Go to Conclave", "Conclave", "Zum Konklave", "前往议会", "إلى المجمع");
                case AureaNexoStationKind.ClanCitadelHall:
                    return Pick(language, "Ir aos Clãs", "Ir aos Clãs", "Go to Clans", "Clans", "Zu den Clans", "前往公会", "إلى العشائر");
                default:
                    return string.Empty;
            }
        }
    }
}
