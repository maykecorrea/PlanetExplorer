using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catálogo de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>,
    /// <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>,
    /// <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>) para a aba exclusiva de Pets (zero peso / zero espaço),
    /// incluindo todas as 65 passivas de <see cref="PetPassiveEffectsSystem"/>, nomes localizados e ações de transferência.
    /// 100% C# 9.0 puro em <c>PlanetDiscover.Core.Localization</c>; zero emojis, zero glifos proibidos e
    /// zero Arabic Presentation Forms (compatível com NoBrokenUnicodeIconsInUiTests).
    /// </summary>
    public static class PetsTabLocalization
    {
        private sealed class LocalizedPassiveEntry
        {
            public readonly string NameBr;
            public readonly string NamePt;
            public readonly string NameEn;
            public readonly string NameFr;
            public readonly string NameAl;
            public readonly string NameCh;
            public readonly string NameAr;

            public readonly string DescBr;
            public readonly string DescPt;
            public readonly string DescEn;
            public readonly string DescFr;
            public readonly string DescAl;
            public readonly string DescCh;
            public readonly string DescAr;

            public LocalizedPassiveEntry(
                string nameBr, string namePt, string nameEn, string nameFr, string nameAl, string nameCh, string nameAr,
                string descBr, string descPt, string descEn, string descFr, string descAl, string descCh, string descAr)
            {
                NameBr = nameBr;
                NamePt = namePt;
                NameEn = nameEn;
                NameFr = nameFr;
                NameAl = nameAl;
                NameCh = nameCh;
                NameAr = nameAr;

                DescBr = descBr;
                DescPt = descPt;
                DescEn = descEn;
                DescFr = descFr;
                DescAl = descAl;
                DescCh = descCh;
                DescAr = descAr;
            }

            public string PickName(GameLanguage lang) => Pick(lang, NameBr, NamePt, NameEn, NameFr, NameAl, NameCh, NameAr);
            public string PickDesc(GameLanguage lang) => Pick(lang, DescBr, DescPt, DescEn, DescFr, DescAl, DescCh, DescAr);
        }

        private static readonly Dictionary<string, LocalizedPassiveEntry> PassivesByPetId =
            new Dictionary<string, LocalizedPassiveEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, string> EnglishPetDisplayNamesById =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // 4 iniciais
            ["pet_partoralemao"] = "Tactical German Shepherd (Pet)",
            ["pet_pug"] = "Space Pug (Pet)",
            ["pet_roundrover"] = "Explorer Round Rover (Pet)",
            ["pet_spacesgip"] = "Orbital Bee-Ship (Pet)",

            // T1 Normal (10)
            ["pet_t1_besouro_bit"] = "Bit Beetle (Pet)",
            ["pet_t1_boia_neblina"] = "Mist Buoy (Pet)",
            ["pet_t1_casulo_brasa"] = "Ember Cocoon (Pet)",
            ["pet_t1_coruja_polen"] = "Pollen Owl (Pet)",
            ["pet_t1_gecko_lanterna"] = "Lantern Gecko (Pet)",
            ["pet_t1_lebre_sucata"] = "Scrap Hare (Pet)",
            ["pet_t1_mola_orvalho"] = "Dew Spring (Pet)",
            ["pet_t1_siri_salino"] = "Saline Crab (Pet)",
            ["pet_t1_sonda_bussola"] = "Compass Probe (Pet)",
            ["pet_t1_tatu_ferrugem"] = "Rust Armadillo (Pet)",

            // T2 Rare (10)
            ["pet_t2_drone_gaivota"] = "Seagull Drone (Pet)",
            ["pet_t2_mariposa_fosforo"] = "Phosphor Moth (Pet)",
            ["pet_t2_mula_cofre"] = "Vault Mule (Pet)",
            ["pet_t2_pangolim_cobre"] = "Copper Pangolin (Pet)",
            ["pet_t2_polvo_ampola"] = "Vial Octopus (Pet)",
            ["pet_t2_quelonio_coral"] = "Coral Turtle (Pet)",
            ["pet_t2_raposa_espelho"] = "Mirror Fox (Pet)",
            ["pet_t2_rato_volt"] = "Volt Rat (Pet)",
            ["pet_t2_rover_balista"] = "Ballista Rover (Pet)",
            ["pet_t2_vespa_prisma"] = "Prism Wasp (Pet)",

            // T3 Epic (10)
            ["pet_t3_caca_valquiria"] = "Valkyrie Fighter (Pet)",
            ["pet_t3_escorpiao_ambar"] = "Amber Scorpion (Pet)",
            ["pet_t3_golem_basalto"] = "Basalt Golem (Pet)",
            ["pet_t3_grifo_latao"] = "Brass Griffin (Pet)",
            ["pet_t3_lontra_turbina"] = "Turbine Otter (Pet)",
            ["pet_t3_louva_vidro"] = "Glass Mantis (Pet)",
            ["pet_t3_operaria_astrolabio"] = "Astrolabe Worker (Pet)",
            ["pet_t3_sino_oraculo"] = "Oracle Bell (Pet)",
            ["pet_t3_tatu_geodo"] = "Geode Armadillo (Pet)",
            ["pet_t3_turibulo_vivo"] = "Living Censer (Pet)",

            // T4 Legendary (10)
            ["pet_t4_broto_genese"] = "Genesis Sprout (Pet)",
            ["pet_t4_cao_cidadela"] = "Citadel Hound (Pet)",
            ["pet_t4_enguia_aurora"] = "Aurora Eel (Pet)",
            ["pet_t4_falcao_taquion"] = "Tachyon Falcon (Pet)",
            ["pet_t4_fenix_postal"] = "Courier Phoenix (Pet)",
            ["pet_t4_fragata_aegis"] = "Aegis Frigate (Pet)",
            ["pet_t4_lince_penumbra"] = "Penumbra Lynx (Pet)",
            ["pet_t4_nautilus_catedral"] = "Cathedral Nautilus (Pet)",
            ["pet_t4_salamandra_fenda"] = "Rift Salamander (Pet)",
            ["pet_t4_sextante_miragem"] = "Mirage Sextant (Pet)",

            // T5 Ultra Legendary (10)
            ["pet_t5_baleote_onix"] = "Onyx Whale Calf (Pet)",
            ["pet_t5_calice_alvorada"] = "Chalice of Dawn (Pet)",
            ["pet_t5_cometa_cacador"] = "Hunter Comet (Pet)",
            ["pet_t5_cria_leviata"] = "Leviathan Hatchling (Pet)",
            ["pet_t5_dread_omega"] = "Omega Dreadnought (Pet)",
            ["pet_t5_escolopendra_crono"] = "Chrono Centipede (Pet)",
            ["pet_t5_esfinge_silica"] = "Silica Sphinx (Pet)",
            ["pet_t5_hidra_lotus"] = "Lotus Hydra (Pet)",
            ["pet_t5_mantis_eclipse"] = "Eclipse Mantis (Pet)",
            ["pet_t5_serafim_plasma"] = "Plasma Seraph (Pet)",

            // T6 Unique (11)
            ["pet_t6_borboleta_anu"] = "Sovereign Butterfly of ANU (Pet)",
            ["pet_t6_egide_arquiteto"] = "Architect's Aegis (Pet)",
            ["pet_t6_fenix_relogio"] = "Astral Clockwork Phoenix (Pet)",
            ["pet_t6_gemeos_polaridade"] = "Twins of Polarity (Pet)",
            ["pet_t6_herdeiro_draconis"] = "Heir of Draconis (Pet)",
            ["pet_t6_kirin_aureo"] = "Celestial Golden Kirin (Pet)",
            ["pet_t6_lotus_eterno"] = "Eternal Lotus (Pet)",
            ["pet_t6_olho_astrolabio"] = "Eye of the Astrolabe (Pet)",
            ["pet_t6_pantera_singular"] = "Singularity Panther (Pet)",
            ["pet_t6_quelonio_cidadela"] = "Citadel Tortoise (Pet)",
            ["pet_t6_valquiria_armada"] = "Armada Valkyrie (Pet)"
        };

        private static readonly string[] UnambiguousPtPetTokens =
        {
            "pastor", "alemão", "tático", "espacial", "explorador", "nave-abelha",
            "besouro", "boia", "neblina", "casulo", "brasa", "coruja", "pólen",
            "lanterna", "lebre", "sucata", "mola", "orvalho", "siri", "salino",
            "sonda", "bússola", "tatu", "ferrugem", "gaivota", "mariposa", "fósforo",
            "mula-cofre", "pangolim", "cobre", "polvo", "ampola", "quelônio", "raposa",
            "espelho", "rato", "balista", "vespa", "prisma", "caça", "valquíria",
            "escorpião", "âmbar", "basalto", "grifo", "latão", "lontra", "turbina",
            "louva-a-deus", "vidro", "operária", "astrolábio", "sino", "oráculo", "geodo",
            "turíbulo", "vivo", "broto", "gênese", "cão", "cidadela", "enguia",
            "falcão", "táquion", "fênix", "postal", "fragata", "lince", "penumbra",
            "catedral", "salamandra", "fenda", "sextante", "miragem", "baleote", "ônix",
            "cálice", "alvorada", "cometa", "caçador", "cria", "leviatã", "ômega",
            "escolopendra", "esfinge", "sílica", "hidra", "lótus", "serafim", "borboleta",
            "soberana", "égide", "arquiteto", "relógio", "gêmeos", "polaridade", "herdeiro",
            "áureo", "eterno", "olho", "pantera", "armada"
        };

        static PetsTabLocalization()
        {
            RegisterAllSixtyFourPassives();
        }

        private static string Pick(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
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

        /// <summary>Rótulo curto em maiúsculas exibido na barra superior de 10 abas.</summary>
        public static string GetTabLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "PETS";
                case GameLanguage.EN: return "PETS";
                case GameLanguage.FR: return "FAMILIERS";
                case GameLanguage.AL: return "PETS";
                case GameLanguage.CH: return "宠物";
                case GameLanguage.AR: return "مرافقون";
                default:              return "PETS";
            }
        }

        /// <summary>Subtítulo compacto da aba indicando quantidade obtida e peso zero.</summary>
        public static string GetTabSubtitle(GameLanguage lang, int ownedCount)
        {
            int safeCount = ownedCount < 0 ? 0 : ownedCount;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"{safeCount} · 0 kg";
            }
        }

        /// <summary>Título principal exibido no cabeçalho da aba de Pets.</summary>
        public static string GetHeaderTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "COLEÇÃO DE PETS";
                case GameLanguage.EN: return "PET COLLECTION";
                case GameLanguage.FR: return "COLLECTION DE FAMILIERS";
                case GameLanguage.AL: return "BEGLEITER-SAMMLUNG";
                case GameLanguage.CH: return "宠物收藏";
                case GameLanguage.AR: return "مجموعة المرافقين";
                default:              return "COLEÇÃO DE PETS";
            }
        }

        /// <summary>Selo com a contagem de pets obtidos frente ao catálogo total.</summary>
        public static string GetOwnedSummaryBadge(GameLanguage lang, int ownedCount, int totalCatalog)
        {
            int safeOwned = ownedCount < 0 ? 0 : ownedCount;
            int safeTotal = totalCatalog < 0 ? 0 : totalCatalog;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"{safeOwned} / {safeTotal} obtidos";
                case GameLanguage.EN: return $"{safeOwned} / {safeTotal} owned";
                case GameLanguage.FR: return $"{safeOwned} / {safeTotal} obtenus";
                case GameLanguage.AL: return $"{safeOwned} / {safeTotal} im Besitz";
                case GameLanguage.CH: return $"已拥有 {safeOwned} / {safeTotal}";
                case GameLanguage.AR: return $"{safeOwned} / {safeTotal} مملوك";
                default:              return $"{safeOwned} / {safeTotal} obtidos";
            }
        }

        /// <summary>Selo destacando que pets não ocupam peso nem espaço na mochila.</summary>
        public static string GetZeroWeightSpaceBadge(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "0 kg · 0 espaços";
                case GameLanguage.EN: return "0 kg · 0 slots";
                case GameLanguage.FR: return "0 kg · 0 emplacements";
                case GameLanguage.AL: return "0 kg · 0 Plätze";
                case GameLanguage.CH: return "0 kg · 0 格";
                case GameLanguage.AR: return "0 كجم · 0 خانات";
                default:              return "0 kg · 0 espaços";
            }
        }

        /// <summary>Indicador de qual herói está selecionado para receber o pet.</summary>
        public static string GetEquippingForLabel(GameLanguage lang, string heroName)
        {
            string safeHero = string.IsNullOrWhiteSpace(heroName) ? "-" : heroName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Equipando em: {safeHero}";
                case GameLanguage.EN: return $"Equipping on: {safeHero}";
                case GameLanguage.FR: return $"Équipement sur : {safeHero}";
                case GameLanguage.AL: return $"Ausrüsten für: {safeHero}";
                case GameLanguage.CH: return $"装备对象：{safeHero}";
                case GameLanguage.AR: return $"التجهيز على: {safeHero}";
                default:              return $"Equipando em: {safeHero}";
            }
        }

        /// <summary>Rótulo do filtro que exibe todos os tiers de pets.</summary>
        public static string GetFilterAllLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "TODOS";
                case GameLanguage.EN: return "ALL";
                case GameLanguage.FR: return "TOUS";
                case GameLanguage.AL: return "ALLE";
                case GameLanguage.CH: return "全部";
                case GameLanguage.AR: return "الكل";
                default:              return "TODOS";
            }
        }

        /// <summary>Rótulo compacto dos filtros de tier (T1..T6).</summary>
        public static string GetFilterTierLabel(GameLanguage lang, int tier)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"T{tier}";
            }
        }

        /// <summary>Selo exibido no pet equipado pelo herói selecionado.</summary>
        public static string GetEquippedBadge(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "EQUIPADO";
                case GameLanguage.EN: return "EQUIPPED";
                case GameLanguage.FR: return "ÉQUIPÉ";
                case GameLanguage.AL: return "AUSGERÜSTET";
                case GameLanguage.CH: return "已装备";
                case GameLanguage.AR: return "مجهز";
                default:              return "EQUIPADO";
            }
        }

        /// <summary>Selo exibido no pet equipado por outro membro do grupo.</summary>
        public static string GetEquippedOnOtherBadge(GameLanguage lang, string ownerName)
        {
            string safeOwner = string.IsNullOrWhiteSpace(ownerName) ? "-" : ownerName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"EM {safeOwner}";
                case GameLanguage.EN: return $"ON {safeOwner}";
                case GameLanguage.FR: return $"SUR {safeOwner}";
                case GameLanguage.AL: return $"BEI {safeOwner}";
                case GameLanguage.CH: return $"由 {safeOwner} 装备";
                case GameLanguage.AR: return $"مع {safeOwner}";
                default:              return $"EM {safeOwner}";
            }
        }

        /// <summary>Título da seção do pet atualmente equipado.</summary>
        public static string GetCurrentlyEquippedTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "PET EQUIPADO";
                case GameLanguage.EN: return "EQUIPPED PET";
                case GameLanguage.FR: return "FAMILIER ÉQUIPÉ";
                case GameLanguage.AL: return "AUSGERÜSTETER BEGLEITER";
                case GameLanguage.CH: return "当前装备的宠物";
                case GameLanguage.AR: return "المرافق المجهز";
                default:              return "PET EQUIPADO";
            }
        }

        /// <summary>Texto exibido quando nenhum pet está equipado no herói selecionado.</summary>
        public static string GetNoPetEquippedLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Nenhum pet equipado";
                case GameLanguage.EN: return "No pet equipped";
                case GameLanguage.FR: return "Aucun familier équipé";
                case GameLanguage.AL: return "Kein Begleiter ausgerüstet";
                case GameLanguage.CH: return "未装备宠物";
                case GameLanguage.AR: return "لا يوجد مرافق مجهز";
                default:              return "Nenhum pet equipado";
            }
        }

        /// <summary>Rótulo do botão primário para equipar o pet selecionado.</summary>
        public static string GetEquipButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "EQUIPAR PET";
                case GameLanguage.EN: return "EQUIP PET";
                case GameLanguage.FR: return "ÉQUIPER FAMILIER";
                case GameLanguage.AL: return "BEGLEITER AUSRÜSTEN";
                case GameLanguage.CH: return "装备宠物";
                case GameLanguage.AR: return "تجهيز المرافق";
                default:              return "EQUIPAR PET";
            }
        }

        /// <summary>Rótulo do botão primário para desequipar o pet atual.</summary>
        public static string GetUnequipButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "DESEQUIPAR";
                case GameLanguage.EN: return "UNEQUIP";
                case GameLanguage.FR: return "RETIRER";
                case GameLanguage.AL: return "ABLEGEN";
                case GameLanguage.CH: return "卸下";
                case GameLanguage.AR: return "إلغاء التجهيز";
                default:              return "DESEQUIPAR";
            }
        }

        /// <summary>Rótulo do botão que abre o inspetor 3D em tela cheia.</summary>
        public static string GetInspect3DButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "INSPECIONAR 3D";
                case GameLanguage.EN: return "INSPECT 3D";
                case GameLanguage.FR: return "INSPECTER 3D";
                case GameLanguage.AL: return "3D PRÜFEN";
                case GameLanguage.CH: return "3D 查看";
                case GameLanguage.AR: return "معاينة 3D";
                default:              return "INSPECIONAR 3D";
            }
        }

        /// <summary>Rótulo do botão que abre o painel de engastes de gemas do pet.</summary>
        public static string GetOpenGemSocketsButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "ENGASTES DE GEMAS";
                case GameLanguage.EN: return "GEM SOCKETS";
                case GameLanguage.FR: return "SERTISSAGES";
                case GameLanguage.AL: return "EDELSTEINFASSUNGEN";
                case GameLanguage.CH: return "宝石镶嵌";
                case GameLanguage.AR: return "فتحات الأحجار";
                default:              return "ENGASTES DE GEMAS";
            }
        }

        /// <summary>Selo de proteção permanente contra venda e descarte.</summary>
        public static string GetProtectedSealLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Protegido · Inalienável";
                case GameLanguage.EN: return "Protected · Soulbound";
                case GameLanguage.FR: return "Protégé · Inaliénable";
                case GameLanguage.AL: return "Geschützt · Unveräußerlich";
                case GameLanguage.CH: return "受保护 · 不可丢弃";
                case GameLanguage.AR: return "محمي · غير قابل للتخلي";
                default:              return "Protegido · Inalienável";
            }
        }

        /// <summary>Título da seção de habilidade passiva do pet.</summary>
        public static string GetPassiveSectionTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "PASSIVA ÚNICA";
                case GameLanguage.EN: return "UNIQUE PASSIVE";
                case GameLanguage.FR: return "PASSIF UNIQUE";
                case GameLanguage.AL: return "EINZIGARTIGES PASSIV";
                case GameLanguage.CH: return "专属被动";
                case GameLanguage.AR: return "ميزة كامنة فريدة";
                default:              return "PASSIVA ÚNICA";
            }
        }

        /// <summary>Texto exibido quando o pet não possui efeito passivo registrado.</summary>
        public static string GetNoPassiveLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Sem efeito passivo registrado.";
                case GameLanguage.EN: return "No passive effect registered.";
                case GameLanguage.FR: return "Aucun effet passif enregistré.";
                case GameLanguage.AL: return "Kein passiver Effekt vorhanden.";
                case GameLanguage.CH: return "暂无专属被动效果。";
                case GameLanguage.AR: return "لا يوجد تأثير كامن مسجل.";
                default:              return "Sem efeito passivo registrado.";
            }
        }

        /// <summary>Título da seção de atributos base do pet.</summary>
        public static string GetStatsSectionTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "ATRIBUTOS";
                case GameLanguage.EN: return "STATS";
                case GameLanguage.FR: return "ATTRIBUTS";
                case GameLanguage.AL: return "WERTE";
                case GameLanguage.CH: return "属性";
                case GameLanguage.AR: return "الخصائص";
                default:              return "ATRIBUTOS";
            }
        }

        /// <summary>Título da seção de engastes de gemas no inspetor.</summary>
        public static string GetGemsSectionTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "GEMAS";
                case GameLanguage.EN: return "GEMS";
                case GameLanguage.FR: return "GEMMES";
                case GameLanguage.AL: return "EDELSTEINE";
                case GameLanguage.CH: return "宝石";
                case GameLanguage.AR: return "الأحجار";
                default:              return "GEMAS";
            }
        }

        /// <summary>Linha de metadados exibida em tooltips e no inspetor indicando peso e espaço zero.</summary>
        public static string GetMetaWeightSpaceLine(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Pet Companheiro · 0,0 kg · 0 espaços";
                case GameLanguage.EN: return "Companion Pet · 0.0 kg · 0 slots";
                case GameLanguage.FR: return "Familier Compagnon · 0,0 kg · 0 emplacements";
                case GameLanguage.AL: return "Begleiter · 0,0 kg · 0 Plätze";
                case GameLanguage.CH: return "同伴宠物 · 0.0 kg · 0 格";
                case GameLanguage.AR: return "مرافق · 0.0 كجم · 0 خانات";
                default:              return "Pet Companheiro · 0,0 kg · 0 espaços";
            }
        }

        /// <summary>Título do estado vazio quando não há pets na seleção atual.</summary>
        public static string GetEmptyStateTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Nenhum pet nesta seleção";
                case GameLanguage.EN: return "No pets match this selection";
                case GameLanguage.FR: return "Aucun familier dans cette sélection";
                case GameLanguage.AL: return "Keine Begleiter in dieser Auswahl";
                case GameLanguage.CH: return "当前筛选下没有宠物";
                case GameLanguage.AR: return "لا يوجد مرافقون في هذا الاختيار";
                default:              return "Nenhum pet nesta seleção";
            }
        }

        /// <summary>Dica explicativa exibida no estado vazio da aba de Pets.</summary>
        public static string GetEmptyStateHint(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Colecione pets em missões, exploração ou recompensas. Eles aparecem aqui sem ocupar espaço nem peso na mochila.";
                case GameLanguage.EN: return "Collect pets through quests, exploration, or rewards. They appear here without using bag space or weight.";
                case GameLanguage.FR: return "Obtenez des familiers via les quêtes, l'exploration ou les récompenses. Ils s'affichent ici sans encombrer le sac ni ajouter de poids.";
                case GameLanguage.AL: return "Sammle Begleiter durch Quests, Erkundung oder Belohnungen. Sie erscheinen hier ohne Taschenplatz oder Gewicht zu belegen.";
                case GameLanguage.CH: return "通过任务、探索或奖励收集宠物。它们会存放在此处，不占用背包空间与负重。";
                case GameLanguage.AR: return "اجمع المرافقين عبر المهام أو الاستكشاف أو المكافآت. سيظهرون هنا دون استهلاك مساحة أو وزن من الحقيبة.";
                default:              return "Colecione pets em missões, exploração ou recompensas. Eles aparecem aqui sem ocupar espaço nem peso na mochila.";
            }
        }

        /// <summary>Aviso exibido no botão desabilitado quando o pet já está equipado em outro herói.</summary>
        public static string GetEquippedOnOtherHint(GameLanguage lang, string ownerName)
        {
            string safeOwner = string.IsNullOrWhiteSpace(ownerName) ? "-" : ownerName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Já equipado em {safeOwner}. Desequipe lá primeiro para usar aqui.";
                case GameLanguage.EN: return $"Currently equipped on {safeOwner}. Unequip it there first to use here.";
                case GameLanguage.FR: return $"Déjà équipé sur {safeOwner}. Retirez-le d'abord pour l'utiliser ici.";
                case GameLanguage.AL: return $"Bereits bei {safeOwner} ausgerüstet. Lege ihn dort zuerst ab.";
                case GameLanguage.CH: return $"当前由 {safeOwner} 装备中，请先卸下后再装备到此处。";
                case GameLanguage.AR: return $"مجهز حاليا لدى {safeOwner}. قم بإلغاء تجهيزه هناك أولا لاستخدامه هنا.";
                default:              return $"Já equipado em {safeOwner}. Desequipe lá primeiro para usar aqui.";
            }
        }

        /// <summary>Rótulo compacto exibindo cópias duplicadas do mesmo pet.</summary>
        public static string GetDuplicateCountLabel(GameLanguage lang, int count)
        {
            int safeCount = count < 0 ? 0 : count;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"x{safeCount}";
            }
        }

        /// <summary>Placeholder do campo de busca por nome ou passiva na aba de Pets.</summary>
        public static string GetSearchPlaceholder(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Buscar pet ou passiva...";
                case GameLanguage.EN: return "Search pet or passive...";
                case GameLanguage.FR: return "Rechercher familier ou passif...";
                case GameLanguage.AL: return "Begleiter oder Passiv suchen...";
                case GameLanguage.CH: return "搜索宠物或被动...";
                case GameLanguage.AR: return "ابحث عن مرافق أو ميزة...";
                default:              return "Buscar pet ou passiva...";
            }
        }

        /// <summary>Dica de cabeçalho explicando que a coleção de pets é separada da mochila.</summary>
        public static string GetAllCatalogStatsHint(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Todos os pets ficam aqui sem ocupar espaço nem peso na mochila.";
                case GameLanguage.EN: return "All pets stay here without taking up bag space or weight.";
                case GameLanguage.FR: return "Tous les familiers restent ici sans occuper ni place ni poids dans le sac.";
                case GameLanguage.AL: return "Alle Begleiter bleiben hier, ohne Taschenplatz oder Gewicht zu verbrauchen.";
                case GameLanguage.CH: return "所有宠物都会存放在此处，不占用背包空间与负重。";
                case GameLanguage.AR: return "يبقى جميع المرافقين هنا دون استهلاك مساحة أو وزن من الحقيبة.";
                default:              return "Todos os pets ficam aqui sem ocupar espaço nem peso na mochila.";
            }
        }

        /// <summary>Resumo textual da quantidade de engastes de gema disponíveis no pet.</summary>
        public static string GetSlotSummaryTag(GameLanguage lang, int gemSlots)
        {
            int safeSlots = gemSlots < 0 ? 0 : gemSlots;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    if (safeSlots == 0) return "Sem engastes";
                    return safeSlots == 1 ? "1 engaste" : $"{safeSlots} engastes";
                case GameLanguage.EN:
                    if (safeSlots == 0) return "No sockets";
                    return safeSlots == 1 ? "1 socket" : $"{safeSlots} sockets";
                case GameLanguage.FR:
                    if (safeSlots == 0) return "Sans sertissage";
                    return safeSlots == 1 ? "1 sertissage" : $"{safeSlots} sertissages";
                case GameLanguage.AL:
                    if (safeSlots == 0) return "Keine Fassungen";
                    return safeSlots == 1 ? "1 Fassung" : $"{safeSlots} Fassungen";
                case GameLanguage.CH:
                    return safeSlots == 0 ? "无宝石槽" : $"{safeSlots} 个宝石槽";
                case GameLanguage.AR:
                    if (safeSlots == 0) return "بلا فتحات";
                    if (safeSlots == 1) return "فتحة واحدة";
                    if (safeSlots == 2) return "فتحتان";
                    return $"{safeSlots} فتحات";
                default:
                    if (safeSlots == 0) return "Sem engastes";
                    return safeSlots == 1 ? "1 engaste" : $"{safeSlots} engastes";
            }
        }

        // =====================================================================
        // Novos rótulos localizados da Aba de Pets, Inventário, Equip. & HUD
        // =====================================================================

        /// <summary>Selo compacto de nível requerido (ex.: "NV. 40" / "LV. 40").</summary>
        public static string GetLevelShortBadge(GameLanguage lang, int requiredLevel)
        {
            int lv = requiredLevel < 1 ? 1 : requiredLevel;
            return Pick(
                lang,
                $"NV. {lv}",
                $"NV. {lv}",
                $"LV. {lv}",
                $"NIV. {lv}",
                $"ST. {lv}",
                $"等级 {lv}",
                $"مستوى {lv}");
        }

        /// <summary>Rótulo curto de atributo para a grade de comparação do inspetor de Pets nos 7 idiomas.</summary>
        public static string GetStatShortLabel(GameLanguage lang, string statKey)
        {
            string code = string.IsNullOrWhiteSpace(statKey)
                ? string.Empty
                : statKey.Trim().ToUpperInvariant();

            switch (code)
            {
                case "ATK":
                case "ATQ":
                    return Pick(lang, "ATQ", "ATQ", "ATK", "ATQ", "ANG", "攻击", "هجوم");
                case "MAG":
                    return Pick(lang, "MAG", "MAG", "MAG", "MAG", "MAG", "魔攻", "سحر");
                case "DEF":
                    return Pick(lang, "DEF", "DEF", "DEF", "DÉF", "VER", "防御", "دفاع");
                case "MDEF":
                case "M.DEF":
                case "M_DEF":
                case "DEF.M":
                    return Pick(lang, "DEF.M", "DEF.M", "M.DEF", "DÉF.M", "M.VER", "魔防", "د.سحري");
                case "HP":
                    return Pick(lang, "HP", "HP", "HP", "PV", "LP", "生命", "صحة");
                case "MP":
                    return Pick(lang, "MP", "MP", "MP", "PM", "MP", "法力", "مانا");
                case "VEL":
                case "SPD":
                case "SPEED":
                    return Pick(lang, "VEL", "VEL", "SPD", "VIT", "TEMPO", "速度", "سرعة");
                case "CRIT":
                case "CRÍT":
                    return Pick(lang, "CRÍT", "CRÍT", "CRIT", "CRIT", "KRIT", "暴击", "حاسم");
                case "ACC":
                case "HIT":
                case "ACERTO":
                    return Pick(lang, "ACERTO", "ACERTO", "HIT", "PRÉC.", "TREFF.", "命中", "دقة");
                case "RANGE":
                case "ALCANCE":
                case "RNG":
                    return Pick(lang, "ALCANCE", "ALCANCE", "RANGE", "PORTÉE", "REICHW.", "射程", "مدى");
                case "STR":
                case "FOR":
                    return Pick(lang, "FOR", "FOR", "STR", "FOR", "STK", "力量", "قوة");
                case "INT":
                    return Pick(lang, "INT", "INT", "INT", "INT", "INT", "智力", "ذكاء");
                case "DEX":
                case "DES":
                    return Pick(lang, "DES", "DES", "DEX", "DEX", "GES", "敏捷", "براعة");
                case "VIT":
                case "STA":
                    return Pick(lang, "VIT", "VIT", "VIT", "VIG", "AUS", "体质", "حيوية");
                case "ASPD":
                case "ATK_SPD":
                case "VEL.ATQ":
                    return Pick(lang, "VEL.ATQ", "VEL.ATQ", "ATK SPD", "VIT.ATQ", "ANG.GSW", "攻速", "سرعة هجوم");
                default:
                    return string.IsNullOrEmpty(code)
                        ? Pick(lang, "ATR", "ATR", "STAT", "ATTR", "WERT", "属性", "سمة")
                        : code;
            }
        }

        /// <summary>Rótulo localizado de raridade nos 7 idiomas oficiais a partir de enum ou string PT/EN.</summary>
        public static string GetRarityLabel(GameLanguage lang, string rawRarity)
        {
            if (string.IsNullOrWhiteSpace(rawRarity))
                return Pick(lang, "Comum", "Comum", "Common", "Commun", "Gewöhnlich", "普通", "عادي");

            string normalized = rawRarity
                .Trim()
                .Replace("★", string.Empty)
                .Replace("_", " ")
                .Replace("-", " ")
                .Trim()
                .ToLowerInvariant()
                .Replace("é", "e")
                .Replace("á", "a")
                .Replace("ú", "u")
                .Replace("í", "i");

            while (normalized.IndexOf("  ", StringComparison.Ordinal) >= 0)
                normalized = normalized.Replace("  ", " ");

            switch (normalized)
            {
                case "comum":
                case "common":
                case "normal":
                    return Pick(lang, "Comum", "Comum", "Common", "Commun", "Gewöhnlich", "普通", "عادي");
                case "incomum":
                case "uncommon":
                    return Pick(lang, "Incomum", "Incomum", "Uncommon", "Peu commun", "Ungewöhnlich", "罕见", "غير شائع");
                case "raro":
                case "rare":
                    return Pick(lang, "Raro", "Raro", "Rare", "Rare", "Selten", "稀有", "نادر");
                case "epico":
                case "epic":
                    return Pick(lang, "Épico", "Épico", "Epic", "Épique", "Episch", "史诗", "ملحمي");
                case "lendario":
                case "legendary":
                    return Pick(lang, "Lendário", "Lendário", "Legendary", "Légendaire", "Legendär", "传说", "أسطوري");
                case "ultra lendario":
                case "ultralendario":
                case "ultralegendary":
                case "ultra legendary":
                    return Pick(lang, "Ultra Lendário", "Ultra Lendário", "Ultra Legendary", "Ultra Légendaire", "Ultralegendär", "超传说", "فائق الأسطورية");
                case "unico":
                case "unica":
                case "unicas":
                case "unique":
                    return Pick(lang, "Único", "Único", "Unique", "Unique", "Einzigartig", "独特", "فريد");
                case "bossunique":
                case "boss unique":
                case "unico de chefe":
                    return Pick(lang, "Único de Chefe", "Único de Chefe", "Boss Unique", "Unique de Boss", "Boss-Unikat", "首领专属", "فريد من الزعيم");
                default:
                    return rawRarity.Trim();
            }
        }

        /// <summary>Subtítulo compacto da aba Inventário na barra superior (Bolsa 10×8 / Bolsa ∞).</summary>
        public static string GetInventoryBagTabSubtitle(GameLanguage lang, bool isInfiniteBag)
        {
            if (isInfiniteBag)
            {
                return Pick(
                    lang,
                    "Bolsa ∞",
                    "Bolsa ∞",
                    "Bag ∞",
                    "Sac ∞",
                    "Beutel ∞",
                    "背包 ∞",
                    "حقيبة ∞");
            }

            return Pick(
                lang,
                "Bolsa 10×8",
                "Bolsa 10×8",
                "Bag 10×8",
                "Sac 10×8",
                "Beutel 10×8",
                "背包 10×8",
                "حقيبة 10×8");
        }

        /// <summary>Título exibido quando há pets na coleção, mas os filtros/busca atuais não encontram nenhum.</summary>
        public static string GetFilterEmptyTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Nenhum pet encontrado neste filtro",
                "Nenhum pet encontrado neste filtro",
                "No pets match this filter",
                "Aucun familier ne correspond à ce filtre",
                "Kein Begleiter passt zu diesem Filter",
                "没有符合当前筛选的宠物",
                "لا يوجد مرافقون يطابقون هذه التصفية");
        }

        /// <summary>Dica explicativa para limpar filtro/busca quando o usuário já possui pets.</summary>
        public static string GetFilterEmptyHint(GameLanguage lang)
        {
            return Pick(
                lang,
                "Você já possui pets na coleção, mas nenhum corresponde ao tier ou à busca atual. Limpe os filtros para ver todos.",
                "Já possui pets na coleção, mas nenhum corresponde ao tier ou à pesquisa atual. Limpe os filtros para ver todos.",
                "You own pets in your collection, but none match the active tier or search query. Clear filters to show all.",
                "Vous possédez des familiers dans votre collection, mais aucun ne correspond au tier ou à la recherche actuelle. Réinitialisez les filtres pour tout afficher.",
                "Du besitzt Begleiter in deiner Sammlung, aber keiner passt zum gewählten Tier oder Suchbegriff. Setze die Filter zurück, um alle anzuzeigen.",
                "你的收藏中已有宠物，但没有符合当前等阶或搜索条件的宠物。清除筛选即可查看全部。",
                "لديك مرافقون في مجموعتك، لكن لا أحد يطابق الفئة أو البحث الحالي. امسح التصفية لعرض الجميع.");
        }

        /// <summary>Rótulo do botão que limpa os filtros ativos na aba de Pets.</summary>
        public static string GetClearFiltersLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "LIMPAR FILTROS",
                "LIMPAR FILTROS",
                "CLEAR FILTERS",
                "EFFACER FILTRES",
                "FILTER ZURÜCKSETZEN",
                "清除筛选",
                "مسح التصفية");
        }

        /// <summary>Selo quando o herói tem cópia(s) livre(s) e outra cópia equipada em outro aliado.</summary>
        public static string GetSpareCopyAvailableBadge(GameLanguage lang, int freeCount, string equippedOnUnitName)
        {
            int safeFree = freeCount < 0 ? 0 : freeCount;
            string hero = string.IsNullOrWhiteSpace(equippedOnUnitName) ? "-" : equippedOnUnitName.Trim();
            return Pick(
                lang,
                $"{safeFree} livre(s) · Em {hero}",
                $"{safeFree} livre(s) · Em {hero}",
                $"{safeFree} free · On {hero}",
                $"{safeFree} libre(s) · Sur {hero}",
                $"{safeFree} frei · Bei {hero}",
                $"{safeFree} 空闲 · {hero} 装备中",
                $"{safeFree} متاح · مع {hero}");
        }

        /// <summary>Rótulo do botão de transferência rápida quando a única cópia está equipada em outro herói.</summary>
        public static string GetTransferFromOtherButtonLabel(GameLanguage lang, string otherUnitName)
        {
            string hero = string.IsNullOrWhiteSpace(otherUnitName) ? "-" : otherUnitName.Trim();
            return Pick(
                lang,
                $"TRANSFERIR DE {hero}",
                $"TRANSFERIR DE {hero}",
                $"TRANSFER FROM {hero}",
                $"TRANSFÉRER DE {hero}",
                $"VON {hero} ÜBERNEHMEN",
                $"从 {hero} 转移并装备",
                $"نقل من {hero}");
        }

        /// <summary>Mensagem de sucesso após transferir um pet equipado de outro herói.</summary>
        public static string GetTransferFromOtherSuccess(GameLanguage lang, string petName, string fromUnit, string toUnit)
        {
            string safePet = string.IsNullOrWhiteSpace(petName) ? "-" : petName.Trim();
            string safeFrom = string.IsNullOrWhiteSpace(fromUnit) ? "-" : fromUnit.Trim();
            string safeTo = string.IsNullOrWhiteSpace(toUnit) ? "-" : toUnit.Trim();
            return Pick(
                lang,
                $"{safePet} transferido de {safeFrom} para {safeTo}.",
                $"{safePet} transferido de {safeFrom} para {safeTo}.",
                $"{safePet} transferred from {safeFrom} to {safeTo}.",
                $"{safePet} transféré de {safeFrom} vers {safeTo}.",
                $"{safePet} von {safeFrom} auf {safeTo} übertragen.",
                $"已将 {safePet} 从 {safeFrom} 转移至 {safeTo}。",
                $"تم نقل {safePet} من {safeFrom} إلى {safeTo}.");
        }

        /// <summary>Mensagem de erro quando a transferência falha porque as gemas do pet não cabem na mochila cheia.</summary>
        public static string GetTransferBlockedGemsFull(GameLanguage lang)
        {
            return Pick(
                lang,
                "Não foi possível transferir: a mochila está cheia ou pesada demais para devolver as gemas engastadas neste pet.",
                "Não foi possível transferir: a mochila está cheia ou pesada demais para devolver as gemas engastadas neste pet.",
                "Cannot transfer: the backpack is full or too heavy to return the gems socketed in this pet.",
                "Transfert impossible : le sac est plein ou trop lourd pour récupérer les gemmes serties sur ce familier.",
                "Übertragung blockiert: Der Rucksack ist zu voll oder zu schwer, um die eingesetzten Edelsteine dieses Begleiters zurückzulegen.",
                "无法转移：背包已满或负重不足，无法退回该宠物上镶嵌的宝石。",
                "تعذر النقل: الحقيبة ممتلئة أو مثقلة جداً لاستعادة الجواهر المركبة في هذا المرافق.");
        }

        /// <summary>Rótulo do botão de atalho para abrir a aba exclusiva de Pets.</summary>
        public static string GetOpenPetsTabButtonLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Abrir Aba de Pets",
                "Abrir Separador de Pets",
                "Open Pets Tab",
                "Ouvrir l'onglet Familiers",
                "Begleiter-Tab öffnen",
                "打开宠物标签页",
                "فتح تبويب المرافقين");
        }

        /// <summary>Dica exibida no slot de Pet da aba Equipamentos indicando armazenamento exclusivo.</summary>
        public static string GetEquipmentSlotPetHint(GameLanguage lang)
        {
            return Pick(
                lang,
                "Pets têm aba exclusiva (0 kg · 0 espaços)",
                "Pets têm separador exclusivo (0 kg · 0 espaços)",
                "Pets have an exclusive tab (0 kg · 0 slots)",
                "Les familiers ont un onglet exclusif (0 kg · 0 emplacements)",
                "Begleiter haben einen eigenen Tab (0 kg · 0 Plätze)",
                "宠物拥有专属标签页（0 kg · 0 格）",
                "للمرافقين تبويب حصري (0 كجم · 0 خانات)");
        }

        /// <summary>Cabeçalho da seção exclusiva de Pets na gaveta rápida da HUD.</summary>
        public static string GetHudDrawerPetsSectionHeader(GameLanguage lang, int ownedCount)
        {
            int c = ownedCount < 0 ? 0 : ownedCount;
            return Pick(
                lang,
                $"Pets ({c} · 0 kg · 0 espaços)",
                $"Pets ({c} · 0 kg · 0 espaços)",
                $"Pets ({c} · 0 kg · 0 slots)",
                $"Familiers ({c} · 0 kg · 0 emplacements)",
                $"Begleiter ({c} · 0 kg · 0 Plätze)",
                $"宠物（{c} · 0 kg · 0 格）",
                $"المرافقون ({c} · 0 كجم · 0 خانات)");
        }

        // =====================================================================
        // Passivas Únicas (65 Pets x 7 Idiomas) & Nomes de Exibição
        // =====================================================================

        /// <summary>Retorna o nome localizado da passiva única do pet nos 7 idiomas oficiais.</summary>
        public static string GetPassiveName(string petId, GameLanguage lang, string fallbackPt = null)
        {
            string key = NormalizePetId(petId);
            if (!string.IsNullOrEmpty(key) && PassivesByPetId.TryGetValue(key, out var entry))
                return entry.PickName(lang);

            if (string.IsNullOrWhiteSpace(fallbackPt))
                return string.Empty;

            if (lang == GameLanguage.BR)
                return fallbackPt;

            string translated = MultiLanguageTextCatalog.Translate(fallbackPt, lang);
            return string.IsNullOrWhiteSpace(translated) ? fallbackPt : translated;
        }

        /// <summary>Retorna a descrição localizada da passiva única do pet nos 7 idiomas oficiais.</summary>
        public static string GetPassiveDescription(string petId, GameLanguage lang, string fallbackPt = null)
        {
            string key = NormalizePetId(petId);
            if (!string.IsNullOrEmpty(key) && PassivesByPetId.TryGetValue(key, out var entry))
                return entry.PickDesc(lang);

            if (string.IsNullOrWhiteSpace(fallbackPt))
                return string.Empty;

            if (lang == GameLanguage.BR)
                return fallbackPt;

            string translated = MultiLanguageTextCatalog.Translate(fallbackPt, lang);
            return string.IsNullOrWhiteSpace(translated) ? fallbackPt : translated;
        }

        /// <summary>
        /// Resolve o nome de exibição localizado de um pet para qualquer um dos 7 idiomas oficiais,
        /// garantindo tradução limpa em EN/FR/AL/CH/AR sem deixar sufixos "(Pet)" em idiomas não-EN/PT.
        /// </summary>
        public static string ResolveLocalizedPetDisplayName(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return string.Empty;

            string raw = def.Name ?? string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            if (lang == GameLanguage.BR)
                return raw;

            if (lang == GameLanguage.PT)
            {
                string pt = MultiLanguageTextCatalog.Translate(raw, GameLanguage.PT);
                return string.IsNullOrWhiteSpace(pt) ? raw : pt;
            }

            string translated = MultiLanguageTextCatalog.Translate(raw, lang);

            if (lang == GameLanguage.EN)
            {
                if (string.IsNullOrWhiteSpace(translated)
                    || string.Equals(translated, raw, StringComparison.Ordinal)
                    || HasLatin1Diacritic(translated)
                    || ContainsUnambiguousPtPetToken(translated))
                {
                    string key = NormalizePetId(def.Id);
                    if (!string.IsNullOrEmpty(key) && EnglishPetDisplayNamesById.TryGetValue(key, out string exactEn))
                        return exactEn;
                }
                return string.IsNullOrWhiteSpace(translated) ? raw : translated;
            }

            string result = string.IsNullOrWhiteSpace(translated) ? raw : translated;
            return ReplaceTrailingPetSuffixForLanguage(result, lang);
        }

        private static string NormalizePetId(string petId)
        {
            return string.IsNullOrWhiteSpace(petId) ? string.Empty : petId.Trim().ToLowerInvariant();
        }

        private static bool HasLatin1Diacritic(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u00C0' && c <= '\u00FF')
                    return true;
            }
            return false;
        }

        private static bool ContainsUnambiguousPtPetToken(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < UnambiguousPtPetTokens.Length; i++)
            {
                string tok = UnambiguousPtPetTokens[i];
                int searchFrom = 0;
                while (searchFrom < text.Length)
                {
                    int idx = text.IndexOf(tok, searchFrom, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) break;
                    bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
                    int endIdx = idx + tok.Length;
                    bool rightOk = endIdx >= text.Length || !char.IsLetterOrDigit(text[endIdx]);
                    if (leftOk && rightOk)
                        return true;
                    searchFrom = idx + 1;
                }
            }
            return false;
        }

        private static string ReplaceTrailingPetSuffixForLanguage(string text, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            string trimmed = text.TrimEnd();
            if (!trimmed.EndsWith("(Pet)", StringComparison.OrdinalIgnoreCase))
                return text;

            string stem = trimmed.Substring(0, trimmed.Length - "(Pet)".Length).TrimEnd();
            switch (lang)
            {
                case GameLanguage.FR: return string.IsNullOrEmpty(stem) ? "(Familier)" : stem + " (Familier)";
                case GameLanguage.AL: return string.IsNullOrEmpty(stem) ? "(Begleiter)" : stem + " (Begleiter)";
                case GameLanguage.CH: return string.IsNullOrEmpty(stem) ? "（宠物）" : stem + "（宠物）";
                case GameLanguage.AR: return string.IsNullOrEmpty(stem) ? "(مرافق)" : stem + " (مرافق)";
                default:              return text;
            }
        }

        private static void RegPassive(
            string petId,
            string nameBr, string namePt, string nameEn, string nameFr, string nameAl, string nameCh, string nameAr,
            string descBr, string descPt, string descEn, string descFr, string descAl, string descCh, string descAr)
        {
            string key = NormalizePetId(petId);
            if (string.IsNullOrEmpty(key)) return;
            PassivesByPetId[key] = new LocalizedPassiveEntry(
                nameBr, namePt, nameEn, nameFr, nameAl, nameCh, nameAr,
                descBr, descPt, descEn, descFr, descAl, descCh, descAr);
        }

        private static void RegisterAllSixtyFourPassives()
        {
            // ===== 4 PETS INICIAIS =====
            RegPassive("pet_partoralemao",
                "Guardião Fiel", "Guardião Fiel", "Faithful Guardian", "Gardien Fidèle", "Treuer Wächter", "忠诚守护者", "الحارس الوفي",
                "+3% Dano Físico e -2% Dano Físico recebido.",
                "+3% Dano Físico e -2% Dano Físico recebido.",
                "+3% Physical Damage and -2% Physical Damage taken.",
                "+3 % Dégâts Physiques et -2 % Dégâts Physiques subis.",
                "+3% Physischer Schaden und -2% erlittener Physischer Schaden.",
                "+3% 物理伤害，受到的物理伤害 -2%。",
                "+3% الضرر الجسدي و-2% الضرر الجسدي المتلقى.");

            RegPassive("pet_pug",
                "Farejo Estelar", "Farejo Estelar", "Stellar Scent", "Flair Stellaire", "Sternen-Spürsinn", "星辰嗅觉", "الحس النجمي",
                "+3% Dano Mágico e -3% custo de MP.",
                "+3% Dano Mágico e -3% custo de MP.",
                "+3% Magic Damage and -3% MP cost.",
                "+3 % Dégâts Magiques et -3 % coût en PM.",
                "+3% Magieschaden und -3% MP-Kosten.",
                "+3% 魔法伤害，MP 消耗 -3%。",
                "+3% الضرر السحري و-3% تكلفة MP.");

            RegPassive("pet_roundrover",
                "Bússola Blindada", "Bússola Blindada", "Armored Compass", "Boussole Blindée", "Gepanzerter Kompass", "装甲罗盘", "البوصلة المدرعة",
                "+4% Res. Elemental e +3% Res. Debuff.",
                "+4% Res. Elemental e +3% Res. Debuff.",
                "+4% Elemental Res. and +3% Debuff Res.",
                "+4 % Rés. Élémentaire et +3 % Rés. Malus.",
                "+4% Elementarres. und +3% Debuff-Res.",
                "+4% 元素抗性与 +3% 减益抗性。",
                "+4% مقاومة العناصر و+3% مقاومة التأثيرات السلبية.");

            RegPassive("pet_spacesgip",
                "Impulso Orbital", "Impulso Orbital", "Orbital Impulse", "Impulsion Orbitale", "Orbital-Impuls", "轨道脉冲", "الاندفاع المداري",
                "+3% Velocidade de Ataque e +3% Dano Crítico.",
                "+3% Velocidade de Ataque e +3% Dano Crítico.",
                "+3% Attack Speed and +3% Critical Damage.",
                "+3 % Vitesse d'Attaque et +3 % Dégâts Critiques.",
                "+3% Angriffstempo und +3% Kritischer Schaden.",
                "+3% 攻击速度与 +3% 暴击伤害。",
                "+3% سرعة الهجوم و+3% ضرر الضربة الحاسمة.");

            // ===== TIER 1 · NORMAL (10) =====
            RegPassive("pet_t1_besouro_bit",
                "Pulso Binário", "Pulso Binário", "Binary Pulse", "Impulsion Binaire", "Binärimpuls", "二进制脉冲", "النبض الثنائي",
                "+3% Vel. Ataque e +2% Perfuração DEF.",
                "+3% Vel. Ataque e +2% Perfuração DEF.",
                "+3% Attack Speed and +2% DEF Penetration.",
                "+3 % Vit. d'Attaque et +2 % Pénétration DÉF.",
                "+3% Angriffstempo und +2% VER-Durchdringung.",
                "+3% 攻击速度与 +2% 防御穿透。",
                "+3% سرعة الهجوم و+2% اختراق الدفاع.");

            RegPassive("pet_t1_boia_neblina",
                "Véu de Neblina", "Véu de Neblina", "Mist Veil", "Voile de Brume", "Nebelschleier", "迷雾面纱", "حجاب الضباب",
                "+4% Res. Elemental e +2% Cura.",
                "+4% Res. Elemental e +2% Cura.",
                "+4% Elemental Res. and +2% Healing.",
                "+4 % Rés. Élémentaire et +2 % Soins.",
                "+4% Elementarres. und +2% Heilung.",
                "+4% 元素抗性与 +2% 治疗效果。",
                "+4% مقاومة العناصر و+2% الشفاء.");

            RegPassive("pet_t1_casulo_brasa",
                "Centelha de Brasa", "Centelha de Brasa", "Ember Spark", "Étincelle de Braise", "Glutfunke", "余烬火花", "شرارة الجمر",
                "+5% Dano de Fogo.",
                "+5% Dano de Fogo.",
                "+5% Fire Damage.",
                "+5 % Dégâts de Feu.",
                "+5% Feuerschaden.",
                "+5% 火焰伤害。",
                "+5% ضرر النار.");

            RegPassive("pet_t1_coruja_polen",
                "Pólen Revigorante", "Pólen Revigorante", "Invigorating Pollen", "Pollen Vivifiant", "Belebender Pollen", "活力花粉", "لقاح منشط",
                "+4% Eficiência de Cura e +3% XP.",
                "+4% Eficiência de Cura e +3% XP.",
                "+4% Healing Efficiency and +3% XP.",
                "+4 % Efficacité des Soins et +3 % XP.",
                "+4% Heilungseffizienz und +3% EP.",
                "+4% 治疗效果与 +3% 经验值。",
                "+4% كفاءة الشفاء و+3% خبرة.");

            RegPassive("pet_t1_gecko_lanterna",
                "Chama-Guia", "Chama-Guia", "Guiding Flame", "Flamme-Guide", "Leitflamme", "引路之焰", "شعلة الإرشاد",
                "+4% Ouro e +2% Dano de Fogo.",
                "+4% Ouro e +2% Dano de Fogo.",
                "+4% SOB and +2% Fire Damage.",
                "+4 % Or et +2 % Dégâts de Feu.",
                "+4% Gold und +2% Feuerschaden.",
                "+4% 金币与 +2% 火焰伤害。",
                "+4% الذهب و+2% ضرر النار.");

            RegPassive("pet_t1_lebre_sucata",
                "Salto de Sucata", "Salto de Sucata", "Scrap Leap", "Bond de Ferraille", "Schrottsprung", "废铁飞跃", "قفزة الخردة",
                "+4% Vel. Movimento e +3% Drop.",
                "+4% Vel. Movimento e +3% Drop.",
                "+4% Move Speed and +3% Drop Rate.",
                "+4 % Vit. de Dépl. et +3 % Butin.",
                "+4% Lauftempo und +3% Beuterate.",
                "+4% 移动速度与 +3% 掉落率。",
                "+4% سرعة الحركة و+3% معدل الغنائم.");

            RegPassive("pet_t1_mola_orvalho",
                "Gota Serena", "Gota Serena", "Serene Drop", "Goutte Sereine", "Ruhiger Tropfen", "宁静露滴", "قطرة هادئة",
                "+3% Cura e -3% custo de MP.",
                "+3% Cura e -3% custo de MP.",
                "+3% Healing and -3% MP cost.",
                "+3 % Soins et -3 % coût en PM.",
                "+3% Heilung und -3% MP-Kosten.",
                "+3% 治疗效果，MP 消耗 -3%。",
                "+3% الشفاء و-3% تكلفة MP.");

            RegPassive("pet_t1_siri_salino",
                "Pinça Salina", "Pinça Salina", "Saline Pincer", "Pince Saline", "Salzzange", "盐晶螯钳", "مخلب ملحي",
                "+3% Dano Físico e +3% Reflexão corpo a corpo.",
                "+3% Dano Físico e +3% Reflexão corpo a corpo.",
                "+3% Physical Damage and +3% Melee Reflect.",
                "+3 % Dégâts Physiques et +3 % Renvoi en Mêlée.",
                "+3% Physischer Schaden und +3% Nahkampf-Reflexion.",
                "+3% 物理伤害与 +3% 近战反伤。",
                "+3% الضرر الجسدي و+3% عكس ضرر الاشتباك.");

            RegPassive("pet_t1_sonda_bussola",
                "Radar Inicial", "Radar Inicial", "Starter Radar", "Radar Initial", "Start-Radar", "初始雷达", "رادار أولي",
                "+4% XP e +2% Recarga (CDR).",
                "+4% XP e +2% Recarga (CDR).",
                "+4% XP and +2% Cooldown Red. (CDR).",
                "+4 % XP et +2 % Réduction Recharge (CDR).",
                "+4% EP und +2% Abklingzeit-Red. (CDR).",
                "+4% 经验值与 +2% 冷却缩减 (CDR)。",
                "+4% خبرة و+2% تقليل التهدئة (CDR).");

            RegPassive("pet_t1_tatu_ferrugem",
                "Couraça Oxidada", "Couraça Oxidada", "Oxidized Carapace", "Cuirasse Oxydée", "Oxidierter Panzer", "氧化甲壳", "درع مؤكسد",
                "-4% Dano Físico recebido.",
                "-4% Dano Físico recebido.",
                "-4% Physical Damage taken.",
                "-4 % Dégâts Physiques subis.",
                "-4% erlittener Physischer Schaden.",
                "受到的物理伤害 -4%。",
                "-4% الضرر الجسدي المتلقى.");

            // ===== TIER 2 · RARO (10) =====
            RegPassive("pet_t2_drone_gaivota",
                "Asa de Varredura", "Asa de Varredura", "Sweep Wing", "Aile de Balayage", "Spähschwinge", "巡掠之翼", "جناح المسح",
                "+5% Vel. Ataque e +4% Vel. Movimento.",
                "+5% Vel. Ataque e +4% Vel. Movimento.",
                "+5% Attack Speed and +4% Move Speed.",
                "+5 % Vit. d'Attaque et +4 % Vit. de Dépl.",
                "+5% Angriffstempo und +4% Lauftempo.",
                "+5% 攻击速度与 +4% 移动速度。",
                "+5% سرعة الهجوم و+4% سرعة الحركة.");

            RegPassive("pet_t2_mariposa_fosforo",
                "Pó Fosforescente", "Pó Fosforescente", "Phosphor Dust", "Poudre Phosphorescente", "Phosphoreszierender Staub", "磷光粉尘", "غبار فوسفوري",
                "+6% Dano Mágico e +4% Perfuração MDEF.",
                "+6% Dano Mágico e +4% Perfuração MDEF.",
                "+6% Magic Damage and +4% M.DEF Penetration.",
                "+6 % Dégâts Magiques et +4 % Pénétration DÉF.M.",
                "+6% Magieschaden und +4% M.VER-Durchdringung.",
                "+6% 魔法伤害与 +4% 魔防穿透。",
                "+6% الضرر السحري و+4% اختراق الدفاع السحري.");

            RegPassive("pet_t2_mula_cofre",
                "Carga Dourada", "Carga Dourada", "Gilded Cargo", "Cargaison Dorée", "Goldene Fracht", "黄金满载", "حمولة ذهبية",
                "+8% Ouro e +6% Taxa de Drop.",
                "+8% Ouro e +6% Taxa de Drop.",
                "+8% SOB and +6% Drop Rate.",
                "+8 % Or et +6 % Taux de Butin.",
                "+8% Gold und +6% Beuterate.",
                "+8% 金币与 +6% 掉落率。",
                "+8% الذهب و+6% معدل الغنائم.");

            RegPassive("pet_t2_pangolim_cobre",
                "Escama de Cobre", "Escama de Cobre", "Copper Scale", "Écaille de Cuivre", "Kupferschuppe", "赤铜鳞甲", "حرشفة نحاسية",
                "-6% Dano Físico recebido e +5% Reflexão corpo a corpo.",
                "-6% Dano Físico recebido e +5% Reflexão corpo a corpo.",
                "-6% Physical Damage taken and +5% Melee Reflect.",
                "-6 % Dégâts Physiques subis et +5 % Renvoi en Mêlée.",
                "-6% erlittener Physischer Schaden und +5% Nahkampf-Reflexion.",
                "受到的物理伤害 -6%，并附带 +5% 近战反伤。",
                "-6% الضرر الجسدي المتلقى و+5% عكس ضرر الاشتباك.");

            RegPassive("pet_t2_polvo_ampola",
                "Ampola Alquímica", "Ampola Alquímica", "Alchemical Vial", "Ampoule Alchimique", "Alchemie-Ampulle", "炼金安瓿", "قارورة خيميائية",
                "+7% Cura e +4% Res. Debuff.",
                "+7% Cura e +4% Res. Debuff.",
                "+7% Healing and +4% Debuff Res.",
                "+7 % Soins et +4 % Rés. Malus.",
                "+7% Heilung und +4% Debuff-Res.",
                "+7% 治疗效果与 +4% 减益抗性。",
                "+7% الشفاء و+4% مقاومة التأثيرات السلبية.");

            RegPassive("pet_t2_quelonio_coral",
                "Casco de Recife", "Casco de Recife", "Reef Shell", "Carapace de Récif", "Riffpanzer", "珊瑚礁甲", "درع الشعاب",
                "-5% todo Dano recebido e +5% Res. Elemental.",
                "-5% todo Dano recebido e +5% Res. Elemental.",
                "-5% all Damage taken and +5% Elemental Res.",
                "-5 % tous Dégâts subis et +5 % Rés. Élémentaire.",
                "-5% aller erlittene Schaden und +5% Elementarres.",
                "受到的所有伤害 -5%，并附带 +5% 元素抗性。",
                "-5% كل الضرر المتلقى و+5% مقاومة العناصر.");

            RegPassive("pet_t2_raposa_espelho",
                "Miragem Ágil", "Miragem Ágil", "Agile Mirage", "Mirage Agile", "Flinke Fatamorgana", "灵动幻影", "سراب رشيق",
                "+8% Dano Flanco/Costas e +4% Dano Crítico.",
                "+8% Dano Flanco/Costas e +4% Dano Crítico.",
                "+8% Flank/Back Damage and +4% Critical Damage.",
                "+8 % Dégâts Flanc/Dos et +4 % Dégâts Critiques.",
                "+8% Flanken-/Rückenschaden und +4% Kritischer Schaden.",
                "+8% 侧背伤害与 +4% 暴击伤害。",
                "+8% ضرر الجوانب والظهر و+4% ضرر الضربة الحاسمة.");

            RegPassive("pet_t2_rato_volt",
                "Descarga Rápida", "Descarga Rápida", "Quick Discharge", "Décharge Rapide", "Schnellentladung", "疾速放电", "تفريغ سريع",
                "+5% Vel. Ataque e +4% Recarga (CDR).",
                "+5% Vel. Ataque e +4% Recarga (CDR).",
                "+5% Attack Speed and +4% Cooldown Red. (CDR).",
                "+5 % Vit. d'Attaque et +4 % Réduction Recharge (CDR).",
                "+5% Angriffstempo und +4% Abklingzeit-Red. (CDR).",
                "+5% 攻击速度与 +4% 冷却缩减 (CDR)。",
                "+5% سرعة الهجوم و+4% تقليل التهدئة (CDR).");

            RegPassive("pet_t2_rover_balista",
                "Mira Balística", "Mira Balística", "Ballistic Sight", "Visée Balistique", "Ballistisches Ziel", "弹道瞄准", "تصويب باليستي",
                "+6% Dano Físico e +5% Perfuração DEF.",
                "+6% Dano Físico e +5% Perfuração DEF.",
                "+6% Physical Damage and +5% DEF Penetration.",
                "+6 % Dégâts Physiques et +5 % Pénétration DÉF.",
                "+6% Physischer Schaden und +5% VER-Durchdringung.",
                "+6% 物理伤害与 +5% 防御穿透。",
                "+6% الضرر الجسدي و+5% اختراق الدفاع.");

            RegPassive("pet_t2_vespa_prisma",
                "Ferrão Prismático", "Ferrão Prismático", "Prismatic Sting", "Dard Prismatique", "Prismastachel", "棱镜毒刺", "لسعة منشورية",
                "+7% Dano Crítico e +4% Executar (<50% HP).",
                "+7% Dano Crítico e +4% Executar (<50% HP).",
                "+7% Critical Damage and +4% Execute (<50% HP).",
                "+7 % Dégâts Critiques et +4 % Exécution (<50 % PV).",
                "+7% Kritischer Schaden und +4% Hinrichtung (<50% LP).",
                "+7% 暴击伤害与 +4% 斩杀 (<50% 生命)。",
                "+7% ضرر الضربة الحاسمة و+4% إعدام (<50% صحة).");

            // ===== TIER 3 · ÉPICO (10) =====
            RegPassive("pet_t3_caca_valquiria",
                "Interceptação Estelar", "Interceptação Estelar", "Stellar Intercept", "Interception Stellaire", "Sternen-Abfangflug", "星际拦截", "اعتراض نجمي",
                "+9% Dano Físico e +6% Vel. Ataque.",
                "+9% Dano Físico e +6% Vel. Ataque.",
                "+9% Physical Damage and +6% Attack Speed.",
                "+9 % Dégâts Physiques et +6 % Vit. d'Attaque.",
                "+9% Physischer Schaden und +6% Angriffstempo.",
                "+9% 物理伤害与 +6% 攻击速度。",
                "+9% الضرر الجسدي و+6% سرعة الهجوم.");

            RegPassive("pet_t3_escorpiao_ambar",
                "Ferrão de Âmbar", "Ferrão de Âmbar", "Amber Sting", "Dard d'Ambre", "Bernsteinstachel", "琥珀毒刺", "لسعة الكهرمان",
                "+10% Dano Crítico e +8% Perfuração DEF.",
                "+10% Dano Crítico e +8% Perfuração DEF.",
                "+10% Critical Damage and +8% DEF Penetration.",
                "+10 % Dégâts Critiques et +8 % Pénétration DÉF.",
                "+10% Kritischer Schaden und +8% VER-Durchdringung.",
                "+10% 暴击伤害与 +8% 防御穿透。",
                "+10% ضرر الضربة الحاسمة و+8% اختراق الدفاع.");

            RegPassive("pet_t3_golem_basalto",
                "Muralha de Basalto", "Muralha de Basalto", "Basalt Bulwark", "Rempart de Basalte", "Basaltwall", "玄武岩壁垒", "سور البازلت",
                "Inicia com Shield, -8% Dano Físico e imune a Knockback.",
                "Inicia com Shield, -8% Dano Físico e imune a Knockback.",
                "Starts with Shield, -8% Physical Damage taken, and immune to Knockback.",
                "Commence avec Bouclier, -8 % Dégâts Physiques subis et immunisé au Recul.",
                "Startet mit Schild, -8% erlittener Physischer Schaden und immun gegen Rückstoß.",
                "开局附带护盾，受到的物理伤害 -8%，并免疫击退。",
                "يبدأ بدرع، -8% الضرر الجسدي المتلقى ومناعة ضد الارتداد.");

            RegPassive("pet_t3_grifo_latao",
                "Garra de Latão", "Garra de Latão", "Brass Talon", "Griffe de Laiton", "Messingklaue", "黄铜利爪", "مخلب النحاس",
                "+8% Dano Físico e +8% Dano Flanco/Costas.",
                "+8% Dano Físico e +8% Dano Flanco/Costas.",
                "+8% Physical Damage and +8% Flank/Back Damage.",
                "+8 % Dégâts Physiques et +8 % Dégâts Flanc/Dos.",
                "+8% Physischer Schaden und +8% Flanken-/Rückenschaden.",
                "+8% 物理伤害与 +8% 侧背伤害。",
                "+8% الضرر الجسدي و+8% ضرر الجوانب والظهر.");

            RegPassive("pet_t3_lontra_turbina",
                "Jato Hidrodinâmico", "Jato Hidrodinâmico", "Hydrodynamic Jet", "Jet Hydrodynamique", "Hydrodynamik-Strahl", "水动喷流", "دفع هيدروديناميكي",
                "+8% Vel. Movimento e +6% Recarga (CDR).",
                "+8% Vel. Movimento e +6% Recarga (CDR).",
                "+8% Move Speed and +6% Cooldown Red. (CDR).",
                "+8 % Vit. de Dépl. et +6 % Réduction Recharge (CDR).",
                "+8% Lauftempo und +6% Abklingzeit-Red. (CDR).",
                "+8% 移动速度与 +6% 冷却缩减 (CDR)。",
                "+8% سرعة الحركة و+6% تقليل التهدئة (CDR).");

            RegPassive("pet_t3_louva_vidro",
                "Lâmina Vítrea", "Lâmina Vítrea", "Vitreous Blade", "Lame Vitreuse", "Glasklinge", "琉璃利刃", "نصل زجاجي",
                "+10% Executar (<50% HP) e +6% Dano Crítico.",
                "+10% Executar (<50% HP) e +6% Dano Crítico.",
                "+10% Execute (<50% HP) and +6% Critical Damage.",
                "+10 % Exécution (<50 % PV) et +6 % Dégâts Critiques.",
                "+10% Hinrichtung (<50% LP) und +6% Kritischer Schaden.",
                "+10% 斩杀 (<50% 生命) 与 +6% 暴击伤害。",
                "+10% إعدام (<50% صحة) و+6% ضرر الضربة الحاسمة.");

            RegPassive("pet_t3_operaria_astrolabio",
                "Engrenagem Astral", "Engrenagem Astral", "Astral Gearwork", "Engrenage Astral", "Astralgetriebe", "星界齿轮", "ترس نجمي",
                "+8% Ouro, +10% XP e +5% Drop.",
                "+8% Ouro, +10% XP e +5% Drop.",
                "+8% SOB, +10% XP, and +5% Drop Rate.",
                "+8 % Or, +10 % XP et +5 % Butin.",
                "+8% Gold, +10% EP und +5% Beuterate.",
                "+8% 金币、+10% 经验值与 +5% 掉落率。",
                "+8% الذهب، +10% خبرة و+5% معدل الغنائم.");

            RegPassive("pet_t3_sino_oraculo",
                "Badalada Oracular", "Badalada Oracular", "Oracular Chime", "Carillon Oraculaire", "Orakelklang", "神谕钟鸣", "رنين العرافة",
                "+10% Dano Mágico e -8% custo de MP.",
                "+10% Dano Mágico e -8% custo de MP.",
                "+10% Magic Damage and -8% MP cost.",
                "+10 % Dégâts Magiques et -8 % coût en PM.",
                "+10% Magieschaden und -8% MP-Kosten.",
                "+10% 魔法伤害，MP 消耗 -8%。",
                "+10% الضرر السحري و-8% تكلفة MP.");

            RegPassive("pet_t3_tatu_geodo",
                "Aegis Cristalino", "Aegis Cristalino", "Crystalline Aegis", "Égide Cristalline", "Kristall-Ägis", "晶石神盾", "درع بلوري",
                "+10% Res. Elemental e +8% Reflexão corpo a corpo.",
                "+10% Res. Elemental e +8% Reflexão corpo a corpo.",
                "+10% Elemental Res. and +8% Melee Reflect.",
                "+10 % Rés. Élémentaire et +8 % Renvoi en Mêlée.",
                "+10% Elementarres. und +8% Nahkampf-Reflexion.",
                "+10% 元素抗性与 +8% 近战反伤。",
                "+10% مقاومة العناصر و+8% عكس ضرر الاشتباك.");

            RegPassive("pet_t3_turibulo_vivo",
                "Incenso Sagrado", "Incenso Sagrado", "Sacred Incense", "Encens Sacré", "Heiliger Weihrauch", "神圣熏香", "بخور مقدس",
                "+12% Cura e +8% Res. Debuff.",
                "+12% Cura e +8% Res. Debuff.",
                "+12% Healing and +8% Debuff Res.",
                "+12 % Soins et +8 % Rés. Malus.",
                "+12% Heilung und +8% Debuff-Res.",
                "+12% 治疗效果与 +8% 减益抗性。",
                "+12% الشفاء و+8% مقاومة التأثيرات السلبية.");

            // ===== TIER 4 · LENDÁRIO (10) =====
            RegPassive("pet_t4_broto_genese",
                "Semente da Gênese", "Semente da Génese", "Genesis Seed", "Graine de la Genèse", "Saat der Genesis", "创世之种", "بذرة التكوين",
                "+16% Cura e +10% Res. Debuff.",
                "+16% Cura e +10% Res. Debuff.",
                "+16% Healing and +10% Debuff Res.",
                "+16 % Soins et +10 % Rés. Malus.",
                "+16% Heilung und +10% Debuff-Res.",
                "+16% 治疗效果与 +10% 减益抗性。",
                "+16% الشفاء و+10% مقاومة التأثيرات السلبية.");

            RegPassive("pet_t4_cao_cidadela",
                "Sentinela da Cidadela", "Sentinela da Cidadela", "Citadel Sentinel", "Sentinelle de la Citadelle", "Zitadellen-Wächter", "堡垒哨卫", "حارس القلعة",
                "Inicia com Protect, -10% Dano Físico e +8% Dano de Fogo.",
                "Inicia com Protect, -10% Dano Físico e +8% Dano de Fogo.",
                "Starts with Protect, -10% Physical Damage taken, and +8% Fire Damage.",
                "Commence avec Protection, -10 % Dégâts Physiques subis et +8 % Dégâts de Feu.",
                "Startet mit Schutz, -10% erlittener Physischer Schaden und +8% Feuerschaden.",
                "开局附带庇护，受到的物理伤害 -10%，并附带 +8% 火焰伤害。",
                "يبدأ بحماية، -10% الضرر الجسدي المتلقى و+8% ضرر النار.");

            RegPassive("pet_t4_enguia_aurora",
                "Corrente de Aurora", "Corrente de Aurora", "Aurora Current", "Courant d'Aurore", "Aurora-Strömung", "极光电流", "تيار الشفق",
                "+12% Dano Mágico e +8% Recarga (CDR).",
                "+12% Dano Mágico e +8% Recarga (CDR).",
                "+12% Magic Damage and +8% Cooldown Red. (CDR).",
                "+12 % Dégâts Magiques et +8 % Réduction Recharge (CDR).",
                "+12% Magieschaden und +8% Abklingzeit-Red. (CDR).",
                "+12% 魔法伤害与 +8% 冷却缩减 (CDR)。",
                "+12% الضرر السحري و+8% تقليل التهدئة (CDR).");

            RegPassive("pet_t4_falcao_taquion",
                "Voo Táquion", "Voo Táquion", "Tachyon Flight", "Vol Tachyon", "Tachyonflug", "快子飞翔", "تحليق التاكيون",
                "+10% Vel. Ataque, +10% Vel. Movimento e +8% Dano Flanco.",
                "+10% Vel. Ataque, +10% Vel. Movimento e +8% Dano Flanco.",
                "+10% Attack Speed, +10% Move Speed, and +8% Flank Damage.",
                "+10 % Vit. d'Attaque, +10 % Vit. de Dépl. et +8 % Dégâts de Flanc.",
                "+10% Angriffstempo, +10% Lauftempo und +8% Flankenschaden.",
                "+10% 攻击速度、+10% 移动速度与 +8% 侧翼伤害。",
                "+10% سرعة الهجوم، +10% سرعة الحركة و+8% ضرر الجوانب.");

            RegPassive("pet_t4_fenix_postal",
                "Chama Mensageira", "Chama Mensageira", "Messenger Flame", "Flamme Messagère", "Botenflamme", "信使之焰", "لهب الرسول",
                "+12% Dano de Fogo, +12% XP e +10% Ouro.",
                "+12% Dano de Fogo, +12% XP e +10% Ouro.",
                "+12% Fire Damage, +12% XP, and +10% SOB.",
                "+12 % Dégâts de Feu, +12 % XP et +10 % Or.",
                "+12% Feuerschaden, +12% EP und +10% Gold.",
                "+12% 火焰伤害、+12% 经验值与 +10% 金币。",
                "+12% ضرر النار، +12% خبرة و+10% الذهب.");

            RegPassive("pet_t4_fragata_aegis",
                "Escudo de Esquadra", "Escudo de Esquadra", "Squadron Shield", "Bouclier d'Escadre", "Geschwaderschild", "舰队护盾", "درع الأسطول",
                "Inicia com Shield e Shell, -9% todo Dano recebido.",
                "Inicia com Shield e Shell, -9% todo Dano recebido.",
                "Starts with Shield and Shell, and -9% all Damage taken.",
                "Commence avec Bouclier et Carapace, et -9 % tous Dégâts subis.",
                "Startet mit Schild und Hülle, -9% aller erlittene Schaden.",
                "开局附带护盾与魔防壳，受到的所有伤害 -9%。",
                "يبدأ بدرع وتحصين سحري، و-9% كل الضرر المتلقى.");

            RegPassive("pet_t4_lince_penumbra",
                "Garras do Eclipse", "Garras do Eclipse", "Eclipse Claws", "Griffes de l'Éclipse", "Finsterniskrallen", "永蚀利爪", "مخالب الكسوف",
                "+14% Dano Crítico e +14% Executar (<50% HP).",
                "+14% Dano Crítico e +14% Executar (<50% HP).",
                "+14% Critical Damage and +14% Execute (<50% HP).",
                "+14 % Dégâts Critiques et +14 % Exécution (<50 % PV).",
                "+14% Kritischer Schaden und +14% Hinrichtung (<50% LP).",
                "+14% 暴击伤害与 +14% 斩杀 (<50% 生命)。",
                "+14% ضرر الضربة الحاسمة و+14% إعدام (<50% صحة).");

            RegPassive("pet_t4_nautilus_catedral",
                "Espiral Sacra", "Espiral Sacra", "Sacred Spiral", "Spirale Sacrée", "Heilige Spirale", "圣殿螺旋", "اللولب المقدس",
                "+14% Res. Elemental e -12% custo de MP.",
                "+14% Res. Elemental e -12% custo de MP.",
                "+14% Elemental Res. and -12% MP cost.",
                "+14 % Rés. Élémentaire et -12 % coût en PM.",
                "+14% Elementarres. und -12% MP-Kosten.",
                "+14% 元素抗性，MP 消耗 -12%。",
                "+14% مقاومة العناصر و-12% تكلفة MP.");

            RegPassive("pet_t4_salamandra_fenda",
                "Sangue de Fenda", "Sangue de Fenda", "Rift Blood", "Sang de Faille", "Spaltenblut", "裂隙之血", "دم الصدع",
                "+14% Dano de Fogo e +12% Perfuração DEF.",
                "+14% Dano de Fogo e +12% Perfuração DEF.",
                "+14% Fire Damage and +12% DEF Penetration.",
                "+14 % Dégâts de Feu et +12 % Pénétration DÉF.",
                "+14% Feuerschaden und +12% VER-Durchdringung.",
                "+14% 火焰伤害与 +12% 防御穿透。",
                "+14% ضرر النار و+12% اختراق الدفاع.");

            RegPassive("pet_t4_sextante_miragem",
                "Rumo das Estrelas", "Rumo das Estrelas", "Starward Course", "Cap des Étoiles", "Sternenkurs", "星辰航向", "مسار النجوم",
                "+12% Perfuração MDEF, +10% Drop e +6% Eco Duplo.",
                "+12% Perfuração MDEF, +10% Drop e +6% Eco Duplo.",
                "+12% M.DEF Penetration, +10% Drop Rate, and +6% Double Action Echo.",
                "+12 % Pénétration DÉF.M, +10 % Butin et +6 % Écho d'Action Double.",
                "+12% M.VER-Durchdringung, +10% Beuterate und +6% Doppelaktions-Echo.",
                "+12% 魔防穿透、+10% 掉落率与 +6% 双重行动回响。",
                "+12% اختراق الدفاع السحري، +10% معدل الغنائم و+6% صدى الفعل المزدوج.");

            // ===== TIER 5 · ULTRA LENDÁRIO (10) =====
            RegPassive("pet_t5_baleote_onix",
                "Colosso de Ônix", "Colosso de Ónix", "Onyx Colossus", "Colosse d'Onyx", "Onyx-Koloss", "玛瑙巨兽", "عملاق العقيق الأسود",
                "Inicia com Shield/Protect, -14% Dano Físico e imune a Knockback.",
                "Inicia com Shield/Protect, -14% Dano Físico e imune a Knockback.",
                "Starts with Shield/Protect, -14% Physical Damage taken, and immune to Knockback.",
                "Commence avec Bouclier/Protection, -14 % Dégâts Physiques subis et immunisé au Recul.",
                "Startet mit Schild/Schutz, -14% erlittener Physischer Schaden und immun gegen Rückstoß.",
                "开局附带护盾与庇护，受到的物理伤害 -14%，并免疫击退。",
                "يبدأ بدرع/حماية، -14% الضرر الجسدي المتلقى ومناعة ضد الارتداد.");

            RegPassive("pet_t5_calice_alvorada",
                "Néctar da Alvorada", "Néctar da Alvorada", "Nectar of Dawn", "Nectar de l'Aube", "Nektar der Morgenröte", "黎明甘露", "رحيق الفجر",
                "+22% Cura, +14% Res. Debuff e -12% custo de MP.",
                "+22% Cura, +14% Res. Debuff e -12% custo de MP.",
                "+22% Healing, +14% Debuff Res., and -12% MP cost.",
                "+22 % Soins, +14 % Rés. Malus et -12 % coût en PM.",
                "+22% Heilung, +14% Debuff-Res. und -12% MP-Kosten.",
                "+22% 治疗效果、+14% 减益抗性，MP 消耗 -12%。",
                "+22% الشفاء، +14% مقاومة التأثيرات السلبية و-12% تكلفة MP.");

            RegPassive("pet_t5_cometa_cacador",
                "Rastro de Cometa", "Rastro de Cometa", "Comet Trail", "Traînée de Comète", "Kometenschweif", "彗星尾迹", "أثر المذنب",
                "+16% Dano Físico, +12% Vel. Ataque e +12% Vel. Movimento.",
                "+16% Dano Físico, +12% Vel. Ataque e +12% Vel. Movimento.",
                "+16% Physical Damage, +12% Attack Speed, and +12% Move Speed.",
                "+16 % Dégâts Physiques, +12 % Vit. d'Attaque et +12 % Vit. de Dépl.",
                "+16% Physischer Schaden, +12% Angriffstempo und +12% Lauftempo.",
                "+16% 物理伤害、+12% 攻击速度与 +12% 移动速度。",
                "+16% الضرر الجسدي، +12% سرعة الهجوم و+12% سرعة الحركة.");

            RegPassive("pet_t5_cria_leviata",
                "Maré do Leviatã", "Maré do Leviatã", "Leviathan Tide", "Marée du Léviathan", "Leviathan-Gezeit", "利维坦之潮", "مد اللوياثان",
                "+16% Dano Mágico, +16% Perfuração MDEF e +14% Res. Elemental.",
                "+16% Dano Mágico, +16% Perfuração MDEF e +14% Res. Elemental.",
                "+16% Magic Damage, +16% M.DEF Penetration, and +14% Elemental Res.",
                "+16 % Dégâts Magiques, +16 % Pénétration DÉF.M et +14 % Rés. Élémentaire.",
                "+16% Magieschaden, +16% M.VER-Durchdringung und +14% Elementarres.",
                "+16% 魔法伤害、+16% 魔防穿透与 +14% 元素抗性。",
                "+16% الضرر السحري، +16% اختراق الدفاع السحري و+14% مقاومة العناصر.");

            RegPassive("pet_t5_dread_omega",
                "Artilharia Ômega", "Artilharia Ómega", "Omega Artillery", "Artillerie Oméga", "Omega-Artillerie", "欧米茄炮火", "مدفعية أوميغا",
                "+15% Dano Físico, +15% Perfuração DEF e +8% Eco Duplo.",
                "+15% Dano Físico, +15% Perfuração DEF e +8% Eco Duplo.",
                "+15% Physical Damage, +15% DEF Penetration, and +8% Double Action Echo.",
                "+15 % Dégâts Physiques, +15 % Pénétration DÉF et +8 % Écho d'Action Double.",
                "+15% Physischer Schaden, +15% VER-Durchdringung und +8% Doppelaktions-Echo.",
                "+15% 物理伤害、+15% 防御穿透与 +8% 双重行动回响。",
                "+15% الضرر الجسدي، +15% اختراق الدفاع و+8% صدى الفعل المزدوج.");

            RegPassive("pet_t5_escolopendra_crono",
                "Engrenagem Crono", "Engrenagem Crono", "Chrono Clockwork", "Engrenage Chrono", "Chrono-Getriebe", "时空齿轮", "ترس الزمن",
                "Inicia com Haste, +12% Recarga (CDR) e imune a Slow/Stop.",
                "Inicia com Haste, +12% Recarga (CDR) e imune a Slow/Stop.",
                "Starts with Haste, +12% Cooldown Red. (CDR), and immune to Slow/Stop.",
                "Commence avec Célérité, +12 % Réduction Recharge (CDR) et immunisé à Lenteur/Stop.",
                "Startet mit Hast, +12% Abklingzeit-Red. (CDR) und immun gegen Gemach/Stopp.",
                "开局附带急速，+12% 冷却缩减 (CDR)，并免疫减速与停止。",
                "يبدأ بتسريع، +12% تقليل التهدئة (CDR) ومناعة ضد الإبطاء والتوقف.");

            RegPassive("pet_t5_esfinge_silica",
                "Enigma de Sílica", "Enigma de Sílica", "Silica Enigma", "Énigme de Silice", "Silizium-Rätsel", "硅晶之谜", "لغز السيليكا",
                "+16% Ouro, +16% XP, +14% Drop e +10% Res. Debuff.",
                "+16% Ouro, +16% XP, +14% Drop e +10% Res. Debuff.",
                "+16% SOB, +16% XP, +14% Drop Rate, and +10% Debuff Res.",
                "+16 % Or, +16 % XP, +14 % Butin et +10 % Rés. Malus.",
                "+16% Gold, +16% EP, +14% Beuterate und +10% Debuff-Res.",
                "+16% 金币、+16% 经验值、+14% 掉落率与 +10% 减益抗性。",
                "+16% الذهب، +16% خبرة، +14% معدل الغنائم و+10% مقاومة التأثيرات السلبية.");

            RegPassive("pet_t5_hidra_lotus",
                "Florescência Hidra", "Florescência Hidra", "Hydra Bloom", "Floraison Hydre", "Hydra-Blüte", "九头莲绽", "تفتح الهيدرا",
                "+18% Cura, +10% Reflexão Geral e +12% Res. Elemental.",
                "+18% Cura, +10% Reflexão Geral e +12% Res. Elemental.",
                "+18% Healing, +10% All-Damage Reflect, and +12% Elemental Res.",
                "+18 % Soins, +10 % Renvoi Global et +12 % Rés. Élémentaire.",
                "+18% Heilung, +10% Allgemeine Reflexion und +12% Elementarres.",
                "+18% 治疗效果、+10% 全伤害反伤与 +12% 元素抗性。",
                "+18% الشفاء، +10% عكس جميع الأضرار و+12% مقاومة العناصر.");

            RegPassive("pet_t5_mantis_eclipse",
                "Ceifa do Eclipse", "Ceifa do Eclipse", "Eclipse Reap", "Moisson de l'Éclipse", "Finsternisernte", "永蚀收割", "حصاد الكسوف",
                "+20% Dano Crítico, +18% Executar (<50% HP) e +12% Dano Flanco.",
                "+20% Dano Crítico, +18% Executar (<50% HP) e +12% Dano Flanco.",
                "+20% Critical Damage, +18% Execute (<50% HP), and +12% Flank Damage.",
                "+20 % Dégâts Critiques, +18 % Exécution (<50 % PV) et +12 % Dégâts de Flanc.",
                "+20% Kritischer Schaden, +18% Hinrichtung (<50% LP) und +12% Flankenschaden.",
                "+20% 暴击伤害、+18% 斩杀 (<50% 生命) 与 +12% 侧翼伤害。",
                "+20% ضرر الضربة الحاسمة، +18% إعدام (<50% صحة) و+12% ضرر الجوانب.");

            RegPassive("pet_t5_serafim_plasma",
                "Asas de Plasma", "Asas de Plasma", "Plasma Wings", "Ailes de Plasma", "Plasma-Schwingen", "等离子之翼", "أجنحة البلازما",
                "+18% Dano Mágico, +14% Dano de Fogo e +12% Dano Crítico.",
                "+18% Dano Mágico, +14% Dano de Fogo e +12% Dano Crítico.",
                "+18% Magic Damage, +14% Fire Damage, and +12% Critical Damage.",
                "+18 % Dégâts Magiques, +14 % Dégâts de Feu et +12 % Dégâts Critiques.",
                "+18% Magieschaden, +14% Feuerschaden und +12% Kritischer Schaden.",
                "+18% 魔法伤害、+14% 火焰伤害与 +12% 暴击伤害。",
                "+18% الضرر السحري، +14% ضرر النار و+12% ضرر الضربة الحاسمة.");

            // ===== TIER 6 · ÚNICO (11) =====
            RegPassive("pet_t6_borboleta_anu",
                "Soberania da Borboleta", "Soberania da Borboleta", "Butterfly Sovereignty", "Souveraineté du Papillon", "Souveränität des Schmetterlings", "圣蝶主权", "سيادة الفراشة",
                "Haste, +18% Dano Fís/Mág, +14% Recarga (CDR) e imune a Slow/Stop.",
                "Haste, +18% Dano Fís/Mág, +14% Recarga (CDR) e imune a Slow/Stop.",
                "Starts with Haste, +18% Phys./Magic Damage, +14% Cooldown Red. (CDR), and immune to Slow/Stop.",
                "Célérité, +18 % Dégâts Phys./Mag., +14 % Réduction Recharge (CDR) et immunisé à Lenteur/Stop.",
                "Hast, +18% Phys./Magieschaden, +14% Abklingzeit-Red. (CDR) und immun gegen Gemach/Stopp.",
                "附带急速，+18% 物理/魔法伤害，+14% 冷却缩减 (CDR)，并免疫减速与停止。",
                "تسريع، +18% الضرر الجسدي/السحري، +14% تقليل التهدئة (CDR) ومناعة ضد الإبطاء والتوقف.");

            RegPassive("pet_t6_egide_arquiteto",
                "Égide do Arquiteto", "Égide do Arquiteto", "Architect's Aegis", "Égide de l'Architecte", "Ägis des Architekten", "建筑师神盾", "درع المعماري",
                "Shield/Protect/Shell, -16% todo Dano e imune a Knockback/Petrify.",
                "Shield/Protect/Shell, -16% todo Dano e imune a Knockback/Petrify.",
                "Starts with Shield/Protect/Shell, -16% all Damage taken, and immune to Knockback/Petrify.",
                "Bouclier/Protection/Carapace, -16 % tous Dégâts subis et immunisé à Recul/Pétrification.",
                "Schild/Schutz/Hülle, -16% aller erlittene Schaden und immun gegen Rückstoß/Versteinerung.",
                "附带护盾/庇护/魔防壳，受到的所有伤害 -16%，并免疫击退与石化。",
                "درع/حماية/تحصين، -16% كل الضرر المتلقى ومناعة ضد الارتداد والتحجر.");

            RegPassive("pet_t6_fenix_relogio",
                "Renascimento Cronal", "Renascimento Cronal", "Chronal Rebirth", "Renaissance Chronale", "Chronale Wiedergeburt", "时序重生", "انبعاث زمني",
                "Inicia com Reraise, +18% Dano de Fogo e +12% Recarga (CDR).",
                "Inicia com Reraise, +18% Dano de Fogo e +12% Recarga (CDR).",
                "Starts with Reraise, +18% Fire Damage, and +12% Cooldown Red. (CDR).",
                "Commence avec Reraise, +18 % Dégâts de Feu et +12 % Réduction Recharge (CDR).",
                "Startet mit Reraise, +18% Feuerschaden und +12% Abklingzeit-Red. (CDR).",
                "开局附带自动复活，+18% 火焰伤害与 +12% 冷却缩减 (CDR)。",
                "يبدأ بإحياء تلقائي، +18% ضرر النار و+12% تقليل التهدئة (CDR).");

            RegPassive("pet_t6_gemeos_polaridade",
                "Dupla Polaridade", "Dupla Polaridade", "Dual Polarity", "Double Polarité", "Doppelte Polarität", "双重极性", "ثنائية القطبية",
                "+14% Eco Duplo, +16% Dano Físico e +16% Dano Mágico.",
                "+14% Eco Duplo, +16% Dano Físico e +16% Dano Mágico.",
                "+14% Double Action Echo, +16% Physical Damage, and +16% Magic Damage.",
                "+14 % Écho d'Action Double, +16 % Dégâts Physiques et +16 % Dégâts Magiques.",
                "+14% Doppelaktions-Echo, +16% Physischer Schaden und +16% Magieschaden.",
                "+14% 双重行动回响、+16% 物理伤害与 +16% 魔法伤害。",
                "+14% صدى الفعل المزدوج، +16% الضرر الجسدي و+16% الضرر السحري.");

            RegPassive("pet_t6_herdeiro_draconis",
                "Sopro Draconis", "Sopro Draconis", "Draconis Breath", "Souffle de Draconis", "Draconis-Atem", "天龙吐息", "نَفَس دراكونيس",
                "+22% Dano Mágico, +20% Perfuração DEF/MDEF e +16% Dano de Fogo.",
                "+22% Dano Mágico, +20% Perfuração DEF/MDEF e +16% Dano de Fogo.",
                "+22% Magic Damage, +20% DEF/M.DEF Penetration, and +16% Fire Damage.",
                "+22 % Dégâts Magiques, +20 % Pénétration DÉF/DÉF.M et +16 % Dégâts de Feu.",
                "+22% Magieschaden, +20% VER/M.VER-Durchdringung und +16% Feuerschaden.",
                "+22% 魔法伤害、+20% 防御/魔防穿透与 +16% 火焰伤害。",
                "+22% الضرر السحري، +20% اختراق الدفاع/الدفاع السحري و+16% ضرر النار.");

            RegPassive("pet_t6_kirin_aureo",
                "Graça do Kirin Áureo", "Graça do Kirin Áureo", "Golden Kirin's Grace", "Grâce du Kirin Doré", "Anmut des Goldenen Kirin", "金麟天恩", "نعمة الكيرين الذهبي",
                "+14% Vel. Movimento, +16% Dano Crítico, +18% Cura e -12% todo Dano recebido.",
                "+14% Vel. Movimento, +16% Dano Crítico, +18% Cura e -12% todo Dano recebido.",
                "+14% Move Speed, +16% Critical Damage, +18% Healing, and -12% all Damage taken.",
                "+14 % Vit. de Dépl., +16 % Dégâts Critiques, +18 % Soins et -12 % tous Dégâts subis.",
                "+14% Lauftempo, +16% Kritischer Schaden, +18% Heilung und -12% aller erlittene Schaden.",
                "+14% 移动速度、+16% 暴击伤害、+18% 治疗效果，受到的所有伤害 -12%。",
                "+14% سرعة الحركة، +16% ضرر الضربة الحاسمة، +18% الشفاء و-12% كل الضرر المتلقى.");

            RegPassive("pet_t6_lotus_eterno",
                "Lótus Imortal", "Lótus Imortal", "Immortal Lotus", "Lotus Immortel", "Unsterblicher Lotus", "不朽莲华", "اللوتس الخالد",
                "Inicia com Reraise, +28% Cura, -18% custo de MP e +18% Res. Debuff.",
                "Inicia com Reraise, +28% Cura, -18% custo de MP e +18% Res. Debuff.",
                "Starts with Reraise, +28% Healing, -18% MP cost, and +18% Debuff Res.",
                "Commence avec Reraise, +28 % Soins, -18 % coût en PM et +18 % Rés. Malus.",
                "Startet mit Reraise, +28% Heilung, -18% MP-Kosten und +18% Debuff-Res.",
                "开局附带自动复活，+28% 治疗效果，MP 消耗 -18%，并附带 +18% 减益抗性。",
                "يبدأ بإحياء تلقائي، +28% الشفاء، -18% تكلفة MP و+18% مقاومة التأثيرات السلبية.");

            RegPassive("pet_t6_olho_astrolabio",
                "Visão do Astrolábio", "Visão do Astrolábio", "Astrolabe Vision", "Vision de l'Astrolabe", "Sicht des Astrolabiums", "星盘视界", "رؤية الأسطرلاب",
                "+22% Ouro, +22% XP, +20% Drop e +12% Recarga (CDR).",
                "+22% Ouro, +22% XP, +20% Drop e +12% Recarga (CDR).",
                "+22% SOB, +22% XP, +20% Drop Rate, and +12% Cooldown Red. (CDR).",
                "+22 % Or, +22 % XP, +20 % Butin et +12 % Réduction Recharge (CDR).",
                "+22% Gold, +22% EP, +20% Beuterate und +12% Abklingzeit-Red. (CDR).",
                "+22% 金币、+22% 经验值、+20% 掉落率与 +12% 冷却缩减 (CDR)。",
                "+22% الذهب، +22% خبرة، +20% معدل الغنائم و+12% تقليل التهدئة (CDR).");

            RegPassive("pet_t6_pantera_singular",
                "Salto Singular", "Salto Singular", "Singularity Leap", "Bond Singulier", "Singulärer Sprung", "奇点飞跃", "وثبة التفرد",
                "+26% Dano Crítico, +22% Executar (<50% HP) e +16% Vel. Ataque.",
                "+26% Dano Crítico, +22% Executar (<50% HP) e +16% Vel. Ataque.",
                "+26% Critical Damage, +22% Execute (<50% HP), and +16% Attack Speed.",
                "+26 % Dégâts Critiques, +22 % Exécution (<50 % PV) et +16 % Vit. d'Attaque.",
                "+26% Kritischer Schaden, +22% Hinrichtung (<50% LP) und +16% Angriffstempo.",
                "+26% 暴击伤害、+22% 斩杀 (<50% 生命) 与 +16% 攻击速度。",
                "+26% ضرر الضربة الحاسمة، +22% إعدام (<50% صحة) و+16% سرعة الهجوم.");

            RegPassive("pet_t6_quelonio_cidadela",
                "Fortaleza Ambulante", "Fortaleza Ambulante", "Walking Fortress", "Forteresse Ambulante", "Wandelnde Festung", "移动堡垒", "الحصن السائر",
                "-18% todo Dano, +15% Reflexão Geral, +20% Res. Elemental e imune Knockback.",
                "-18% todo Dano, +15% Reflexão Geral, +20% Res. Elemental e imune Knockback.",
                "-18% all Damage taken, +15% All-Damage Reflect, +20% Elemental Res., and immune to Knockback.",
                "-18 % tous Dégâts subis, +15 % Renvoi Global, +20 % Rés. Élémentaire et immunisé au Recul.",
                "-18% aller erlittene Schaden, +15% Allgemeine Reflexion, +20% Elementarres. und immun gegen Rückstoß.",
                "受到的所有伤害 -18%，+15% 全伤害反伤，+20% 元素抗性，并免疫击退。",
                "-18% كل الضرر المتلقى، +15% عكس جميع الأضرار، +20% مقاومة العناصر ومناعة ضد الارتداد.");

            RegPassive("pet_t6_valquiria_armada",
                "Fúria da Armada", "Fúria da Armada", "Armada Fury", "Fureur de la Flotte", "Flottenzorn", "舰队之怒", "غضب الأسطول",
                "+22% Dano Físico, +18% Vel. Ataque, +18% Vel. Movimento e +10% Eco Duplo.",
                "+22% Dano Físico, +18% Vel. Ataque, +18% Vel. Movimento e +10% Eco Duplo.",
                "+22% Physical Damage, +18% Attack Speed, +18% Move Speed, and +10% Double Action Echo.",
                "+22 % Dégâts Physiques, +18 % Vit. d'Attaque, +18 % Vit. de Dépl. et +10 % Écho d'Action Double.",
                "+22% Physischer Schaden, +18% Angriffstempo, +18% Lauftempo und +10% Doppelaktions-Echo.",
                "+22% 物理伤害、+18% 攻击速度、+18% 移动速度与 +10% 双重行动回响。",
                "+22% الضرر الجسدي، +18% سرعة الهجوم، +18% سرعة الحركة و+10% صدى الفعل المزدوج.");
        }
    }
}
