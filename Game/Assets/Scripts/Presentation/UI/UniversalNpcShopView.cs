using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Especificação visual e de identidade de cada vendedor para o motor universal de loja
    /// (<see cref="UniversalNpcShopView"/>).
    /// TODAS as lojas do Planet Discover usam exatamente a mesma lógica e ergonomia;
    /// basta trocar o <see cref="UniversalShopThemeSpec"/> (retrato, fundo, molduras, medalhões,
    /// cores, falas e Buy Back) para adaptar visualmente a qualquer NPC comerciante do universo.
    /// </summary>
    public sealed class UniversalShopThemeSpec
    {
        public string VendorDisplayName = "GURIM KORR";
        public string VendorSubtitle = "Anão Mercador";

        // Retrato e fundo exclusivos do vendedor (podem ser trocados por cada loja/planeta)
        public string VendorPortraitResourcePath = "Textures/UI/Shop/shop_portrait_gurim_korr";
        public string FallbackPortraitKey = "koor_dwarf";
        public string BackdropResourcePath = "Textures/UI/Shop/shop_bg_dwarf_workshop";
        public string PerimeterFrameResourcePath = "Textures/UI/Shop/shop_frame_perimeter";
        public string PortraitRingResourcePath = "Textures/UI/Shop/shop_frame_portrait_ring";

        // Artes oficiais do kit universal da Loja (substituíveis por vendedor sem tocar na lógica)
        public string TabBannerActivePath = "Textures/UI/Shop/shop_tab_banner_active";
        public string TabBannerInactivePath = "Textures/UI/Shop/shop_tab_banner_inactive";
        public string MedallionRingActivePath = "Textures/UI/Shop/shop_medallion_ring_active";
        public string MedallionRingInactivePath = "Textures/UI/Shop/shop_medallion_ring_inactive";
        public string BuyMedallionIconPath = "Textures/UI/Shop/shop_icon_buy_potion";
        public string SellMedallionIconPath = "Textures/UI/Shop/shop_icon_sell_pouch";
        public string BuyBackMedallionIconPath = "Textures/UI/panels/icon_tab_buyback";
        public string CloseMedallionIconPath = "Textures/UI/Shop/shop_icon_close_x";

        public string ListPanelFramePath = "Textures/UI/Shop/shop_panel_list_frame";
        public string ItemCardSelectedPath = "Textures/UI/Shop/shop_item_card_selected";
        public string ItemCardNormalPath = "Textures/UI/Shop/shop_item_card_normal";
        public string ActionButtonChamferPath = "Textures/UI/Shop/shop_btn_action_chamfer";
        public string SquareButtonFramePath = "Textures/UI/Shop/shop_btn_square_frame";
        public string InputRectFramePath = "Textures/UI/Shop/shop_input_rect_frame";
        public string AffinityBarFramePath = "Textures/UI/Shop/shop_affinity_bar_frame";
        public string AffinityBarFillPath = "Textures/UI/Shop/shop_affinity_bar_fill";
        public string InspectorBoxFramePath = "Textures/UI/Shop/shop_inspector_box";

        // Recorte 9-slice opcional (ativo quando SliceScale > 0f) e margem segura da moldura perimetral
        public int PerimeterSliceLeft;
        public int PerimeterSliceRight;
        public int PerimeterSliceTop;
        public int PerimeterSliceBottom;
        public float PerimeterSliceScale;
        public float PerimeterContentPaddingHorizontal = 12f;
        public float PerimeterContentPaddingVertical = 12f;

        public int TabBannerSliceLeft;
        public int TabBannerSliceRight;
        public int TabBannerSliceTop;
        public int TabBannerSliceBottom;
        public float TabBannerSliceScale;

        // Paleta de destaque personalizável por vendedor (padrão = bronze antigo + ciano cósmico)
        public Color AccentCyan = new Color(0.32f, 0.94f, 0.98f, 1f);
        public Color AccentGold = new Color(0.96f, 0.81f, 0.42f, 1f);
        public Color BronzeBorder = new Color(0.57f, 0.48f, 0.31f, 1f);
        public Color BronzeBorderDark = new Color(0.30f, 0.25f, 0.16f, 1f);
        public Color BackdropTint = new Color(0f, 0f, 0f, 0.96f);
        public Color CardBg = new Color(0.028f, 0.028f, 0.028f, 0.90f);
        public Color CardSelectedBg = new Color(0.068f, 0.068f, 0.068f, 0.92f);

        public string MarkupReasonText = "Juros de Escassez";
        public string ZeroMarkupReasonText = "0% Juros · Nave-Mãe";
        public bool ShowBuyBackTab;
        public bool ShowJunkSellButton = true;
        public bool ShowBackToHubLabel;
        public bool StringsAlreadyLocalized;

        public string[] IdleQuotes =
        {
            "\"Suprimentos raros custam caro por aqui.\""
        };

        public string[] BuyQuotes =
        {
            "\"Boa escolha, viajante! Vai salvar sua pele lá embaixo.\"",
            "\"Qualidade de forja anã — pode confiar.\""
        };

        public string[] SellQuotes =
        {
            "\"SOB na mão e mochila mais leve. Negócio justo!\"",
            "\"Compro tudo o que brilha ou presta para derreter.\""
        };

        public string[] ErrorQuotes =
        {
            "\"SOB curtos ou mochila lotada, viajante.\"",
            "\"Sem negócio enquanto não houver espaço ou ouro.\""
        };

        public static UniversalShopThemeSpec CreateKoorCavernDwarf()
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = "GURIM KORR",
                VendorSubtitle = "Anão Mercador",
                VendorPortraitResourcePath = "Textures/UI/Shop/shop_portrait_gurim_korr",
                FallbackPortraitKey = "koor_dwarf",
                BackdropResourcePath = "Textures/UI/Shop/shop_bg_dwarf_workshop",
                MarkupReasonText = "Juros de Escassez",
                ZeroMarkupReasonText = "0% Juros · Nave-Mãe",
                ShowBuyBackTab = false,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false,
                IdleQuotes = new[]
                {
                    "\"Suprimentos raros custam caro por aqui.\"",
                    "\"Subterrâneo perigoso... +50% nas poções e pago 25% no que você trouxer.\""
                },
                BuyQuotes = new[]
                {
                    "\"Guarde bem esse frasco — o subterrâneo não perdoa!\"",
                    "\"Excelente escolha. SOB bem gastos, viajante!\""
                },
                SellQuotes = new[]
                {
                    "\"Pago 25% limpo em SOB. Traz mais quando achar!\"",
                    "\"Boa peça! Já entrou no meu baú de comércio.\""
                }
            };
        }

        public static UniversalShopThemeSpec CreateMotherShipDwarf()
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = "GURIM KORR",
                VendorSubtitle = "Mercador da Nave-Mãe",
                VendorPortraitResourcePath = "Textures/UI/Shop/shop_portrait_gurim_korr",
                FallbackPortraitKey = "koor_dwarf",
                BackdropResourcePath = "Textures/UI/Shop/shop_bg_dwarf_workshop",
                MarkupReasonText = "Juros Locais",
                ZeroMarkupReasonText = "0% Juros · Sala de Máquinas",
                ShowBuyBackTab = true,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = true,
                IdleQuotes = new[]
                {
                    "\"Vitrine rotativa de 24h (Sol Central): poucos itens selecionados e limite 1× por peça!\"",
                    "\"Vendeu algo por engano? Eu seguro no Buy Back (+5%) até a Nave decolar.\""
                },
                BuyQuotes = new[]
                {
                    "\"Peça única da rotação de hoje! Volte após 24h (ou 2 descansos de 12h) para novas ofertas.\"",
                    "\"Negócio fechado sem juros — parceria de tripulação!\""
                },
                SellQuotes = new[]
                {
                    "\"SOB creditados! Se mudar de ideia, confira a aba Buy Back.\"",
                    "\"Ótima venda! Mochila leve para a próxima expedição.\""
                }
            };
        }

        public static UniversalShopThemeSpec CreatePlanetaryMerchant(
            string vendorName,
            string vendorSubtitle,
            string portraitResourcePath = null,
            string backdropResourcePath = null,
            bool showBuyBack = true,
            string fallbackPortraitKey = null)
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = string.IsNullOrWhiteSpace(vendorName) ? "MERCADOR" : vendorName.ToUpperInvariant(),
                VendorSubtitle = string.IsNullOrWhiteSpace(vendorSubtitle) ? "Comerciante Estelar" : vendorSubtitle,
                VendorPortraitResourcePath = string.IsNullOrWhiteSpace(portraitResourcePath)
                    ? string.Empty
                    : portraitResourcePath,
                FallbackPortraitKey = string.IsNullOrWhiteSpace(fallbackPortraitKey)
                    ? string.Empty
                    : fallbackPortraitKey,
                BackdropResourcePath = string.IsNullOrWhiteSpace(backdropResourcePath)
                    ? "Textures/UI/Shop/shop_bg_dwarf_workshop"
                    : backdropResourcePath,
                BackdropTint = new Color(0f, 0f, 0f, 0.96f),
                CardBg = new Color(0.028f, 0.028f, 0.028f, 0.90f),
                CardSelectedBg = new Color(0.068f, 0.068f, 0.068f, 0.92f),
                ShowBuyBackTab = showBuyBack,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false
            };
        }

        private static string PickLang(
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
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        public static UniversalShopThemeSpec CreateAureaCosmicApothecary(GameLanguage lang = GameLanguage.BR)
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = PickLang(lang,
                    "ALQUIMISTA LYRIA",
                    "ALQUIMISTA LYRIA",
                    "ALCHEMIST LYRIA",
                    "ALCHIMISTE LYRIA",
                    "ALCHEMISTIN LYRIA",
                    "炼金师莉莉娅",
                    "الخيميائية ليريا"),
                VendorSubtitle = PickLang(lang,
                    "Botica Cósmica · Áurea-Nexo",
                    "Botica Cósmica · Áurea-Nexo",
                    "Cosmic Apothecary · Aurea-Nexo",
                    "Apothicairerie Cosmique · Aurea-Nexo",
                    "Kosmische Apotheke · Aurea-Nexo",
                    "星界药房 · 奥雷亚枢纽",
                    "الصيدلية الكونية · أوريا نيكسو"),
                VendorPortraitResourcePath = "Textures/UI/Portraits/Characters/char_portrait_7a454c5f",
                FallbackPortraitKey = "npc_aurea_alquimista_lyria",
                BackdropResourcePath = "Textures/UI/AureaNexo/Shops/bg_aurea_apothecary",
                PerimeterFrameResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_modal_perimeter",
                PortraitRingResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_portrait_ring",
                TabBannerActivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_active",
                TabBannerInactivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_idle",
                MedallionRingActivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring",
                MedallionRingInactivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring",
                BuyMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_buy",
                SellMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_sell",
                CloseMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close",
                SquareButtonFramePath = string.Empty,
                PerimeterSliceLeft = 192,
                PerimeterSliceRight = 192,
                PerimeterSliceTop = 112,
                PerimeterSliceBottom = 112,
                PerimeterSliceScale = 0.42f,
                PerimeterContentPaddingHorizontal = 32f,
                PerimeterContentPaddingVertical = 28f,
                TabBannerSliceLeft = 128,
                TabBannerSliceRight = 128,
                TabBannerSliceTop = 38,
                TabBannerSliceBottom = 38,
                TabBannerSliceScale = 0.24f,
                AccentGold = new Color(0.95f, 0.80f, 0.45f, 1f),
                AccentCyan = new Color(0.98f, 0.86f, 0.54f, 1f),
                BronzeBorder = new Color(0.56f, 0.46f, 0.28f, 0.88f),
                BackdropTint = new Color(0f, 0f, 0f, 0.96f),
                CardBg = new Color(0.028f, 0.028f, 0.028f, 0.90f),
                CardSelectedBg = new Color(0.068f, 0.068f, 0.068f, 0.92f),
                MarkupReasonText = PickLang(lang,
                    "Tarifa Imperial",
                    "Tarifa Imperial",
                    "Imperial Rate",
                    "Tarif Impérial",
                    "Imperialer Satz",
                    "帝国费率",
                    "التعرفة الإمبراطورية"),
                ZeroMarkupReasonText = PickLang(lang,
                    "Preço Direto · Áurea-Nexo",
                    "Preço Direto · Áurea-Nexo",
                    "Direct Rate · Aurea-Nexo",
                    "Tarif Direct · Aurea-Nexo",
                    "Direktpreis · Aurea-Nexo",
                    "直供价 · 奥雷亚枢纽",
                    "سعر مباشر · أوريا نيكسو"),
                ShowBuyBackTab = true,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false,
                StringsAlreadyLocalized = true,
                IdleQuotes = new[]
                {
                    PickLang(lang,
                        "\"Cada frasco aqui destila luz estelar pura. Escolha com sabedoria antes da próxima travessia.\"",
                        "\"Cada frasco aqui destila luz estelar pura. Escolha com sabedoria antes da próxima travessia.\"",
                        "\"Every vial here distills pure starlight. Choose wisely before your next crossing.\"",
                        "\"Chaque fiole ici distille la lumière stellaire pure. Choisissez avec sagesse.\"",
                        "\"Jede Phiole hier destilliert reines Sternenlicht. Wählt weise vor dem nächsten Sprung.\"",
                        "\"这里的每一瓶药剂都蒸馏着纯净星光。启程前请谨慎挑选。\"",
                        "\"كل قارورة هنا تقطر ضوء النجوم النقي. اختر بحكمة قبل رحلتك القادمة.\""),
                    PickLang(lang,
                        "\"Elixires imperiais de Áurea-Nexo, selados sob a Trégua Cósmica para viajantes exigentes.\"",
                        "\"Elixires imperiais de Áurea-Nexo, selados sob a Trégua Cósmica para viajantes exigentes.\"",
                        "\"Imperial elixirs of Aurea-Nexo, sealed under the Cosmic Truce for discerning voyagers.\"",
                        "\"Élixirs impériaux d'Aurea-Nexo, scellés sous la Trêve Cosmique.\"",
                        "\"Imperiale Elixiere von Aurea-Nexo, versiegelt unter der Kosmischen Waffenruhe.\"",
                        "\"奥雷亚枢纽的帝国秘药，在星界休战令下封存，只为真正的旅人而备。\"",
                        "\"إكسير أوريا نيكسو الإمبراطوري مختوم تحت الهدنة الكونية للمسافرين المميزين.\""),
                    PickLang(lang,
                        "\"Vendeu um ingrediente raro por engano? Guardo sua recompra na câmara fria da botica.\"",
                        "\"Vendeu um ingrediente raro por engano? Guardo sua recompra na câmara fria da botica.\"",
                        "\"Sold a rare reagent by mistake? I keep your buyback chilled inside the apothecary vault.\"",
                        "\"Vendu un réactif rare par erreur ? Je conserve votre rachat dans la chambre froide.\"",
                        "\"Einen seltenen Stoff versehentlich verkauft? Ich bewahre ihn im Kühlgewölbe für Euch auf.\"",
                        "\"误售了稀有药材？我会把它保存在药房冰库里，随时等你回购。\"",
                        "\"هل بعت مكونا نادرا بالخطأ؟ أحتفظ به لك في خزينة الصيدلية الباردة لإعادة الشراء.\"")
                },
                BuyQuotes = new[]
                {
                    PickLang(lang,
                        "\"Destilação impecável. Que esse elixir sustente seu pulso entre as estrelas.\"",
                        "\"Destilação impecável. Que esse elixir sustente seu pulso entre as estrelas.\"",
                        "\"Impeccable distillation. May this elixir steady your pulse among the stars.\"",
                        "\"Distillation irréprochable. Que cet élixir soutienne votre souffle parmi les étoiles.\"",
                        "\"Makellose Destillation. Möge dieses Elixier Euren Puls zwischen den Sternen stärken.\"",
                        "\"绝佳的蒸馏品。愿这瓶秘药护佑你在星海间稳住脉搏。\"",
                        "\"تقطير لا مثيل له. ليحفظ هذا الإكسير نبضك بين النجوم.\""),
                    PickLang(lang,
                        "\"Fórmula recém-lacrada. Guarde longe de rajadas de plasma.\"",
                        "\"Fórmula recém-lacrada. Guarde longe de rajadas de plasma.\"",
                        "\"Freshly sealed formula. Keep it clear of stray plasma arcs.\"",
                        "\"Formule fraîchement scellée. Gardez-la loin des arcs de plasma.\"",
                        "\"Frisch versiegelte Rezeptur. Haltet sie fern von Plasmabögen.\"",
                        "\"刚刚封蜡的配方，请远离等离子电弧。\"",
                        "\"تركيبة مختومة حديثا. أبعدها عن شرارات البلازما.\"")
                },
                SellQuotes = new[]
                {
                    PickLang(lang,
                        "\"Amostra fascinante! Meus alambiques agradecem e seus Soberanos já estão creditados.\"",
                        "\"Amostra fascinante! Meus alambiques agradecem e seus Soberanos já estão creditados.\"",
                        "\"Fascinating specimen! My alembics thank you, and your Sovereigns are already credited.\"",
                        "\"Échantillon fascinant ! Mes alambics vous remercient et vos Souverains sont crédités.\"",
                        "\"Faszinierende Probe! Meine Kolben danken Euch, Eure Souveräne sind gutgeschrieben.\"",
                        "\"迷人的样本！我的蒸馏器感谢你，主权币已经入账。\"",
                        "\"عينة مذهلة! أجهزتي تشكرك وقد أضفت عملاتك إلى رصيدك.\""),
                    PickLang(lang,
                        "\"Pureza excelente para síntese orbital. Retorne quando colher mais relíquias.\"",
                        "\"Pureza excelente para síntese orbital. Retorne quando colher mais relíquias.\"",
                        "\"Fine purity for orbital synthesis. Return whenever you gather more relics.\"",
                        "\"Excellente pureté pour la synthèse orbitale. Revenez dès que vous aurez d'autres reliques.\"",
                        "\"Hohe Reinheit für orbitale Synthese. Kommt wieder, sobald Ihr mehr Relikte findet.\"",
                        "\"极佳的轨道合成纯度。采集到更多遗物后再来吧。\"",
                        "\"نقاء ممتاز للتوليف المداري. عد حين تجمع المزيد من الآثار.\"")
                },
                ErrorQuotes = new[]
                {
                    PickLang(lang,
                        "\"Os selos não se abrem sem Soberanos suficientes ou espaço na sua bolsa.\"",
                        "\"Os selos não se abrem sem Soberanos suficientes ou espaço na sua bolsa.\"",
                        "\"These seals will not open without sufficient Sovereigns or pack space.\"",
                        "\"Ces sceaux ne s'ouvrent pas sans Souverains suffisants ni place dans votre sac.\"",
                        "\"Diese Siegel öffnen sich nicht ohne genug Souveräne oder Platz im Gepäck.\"",
                        "\"没有足够的主权币或背包空间，这些封印不会开启。\"",
                        "\"لا تنفتح هذه الأختام دون عملات كافية أو مساحة في حقيبتك.\""),
                    PickLang(lang,
                        "\"Ajuste a quantidade ou libere um compartimento antes de concluirmos o frasco.\"",
                        "\"Ajuste a quantidade ou libere um compartimento antes de concluirmos o frasco.\"",
                        "\"Adjust the quantity or free a compartment before we seal the vial.\"",
                        "\"Ajustez la quantité ou libérez un compartiment avant de sceller la fiole.\"",
                        "\"Passt die Menge an oder schafft Platz, bevor wir die Phiole versiegeln.\"",
                        "\"在封瓶之前，请先调整数量或腾出背包空间。\"",
                        "\"عدل الكمية أو أفرغ خانة قبل أن نختم القارورة.\"")
                }
            };
        }

        public static UniversalShopThemeSpec CreateAureaGrandEmporium(GameLanguage lang = GameLanguage.BR)
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = PickLang(lang,
                    "MERCADOR ESTELAR",
                    "MERCADOR ESTELAR",
                    "STARLIGHT MERCHANT",
                    "MARCHAND STELLAIRE",
                    "STERNENHÄNDLER",
                    "星辉商主",
                    "تاجر النجوم"),
                VendorSubtitle = PickLang(lang,
                    "Grande Empório · Áurea-Nexo",
                    "Grande Empório · Áurea-Nexo",
                    "Grand Emporium · Aurea-Nexo",
                    "Grand Emporium · Aurea-Nexo",
                    "Großemporium · Aurea-Nexo",
                    "大商行 · 奥雷亚枢纽",
                    "السوق الكبرى · أوريا نيكسو"),
                VendorPortraitResourcePath = "Textures/UI/Portraits/Characters/char_portrait_4758318f",
                FallbackPortraitKey = "npc_aurea_mercador_emporio",
                BackdropResourcePath = "Textures/UI/AureaNexo/Shops/bg_aurea_emporium",
                PerimeterFrameResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_modal_perimeter",
                PortraitRingResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_portrait_ring",
                TabBannerActivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_active",
                TabBannerInactivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_idle",
                MedallionRingActivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring",
                MedallionRingInactivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring",
                BuyMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_buy",
                SellMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_sell",
                CloseMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close",
                SquareButtonFramePath = string.Empty,
                PerimeterSliceLeft = 192,
                PerimeterSliceRight = 192,
                PerimeterSliceTop = 112,
                PerimeterSliceBottom = 112,
                PerimeterSliceScale = 0.42f,
                PerimeterContentPaddingHorizontal = 32f,
                PerimeterContentPaddingVertical = 28f,
                TabBannerSliceLeft = 128,
                TabBannerSliceRight = 128,
                TabBannerSliceTop = 38,
                TabBannerSliceBottom = 38,
                TabBannerSliceScale = 0.24f,
                AccentGold = new Color(0.95f, 0.80f, 0.45f, 1f),
                AccentCyan = new Color(0.98f, 0.86f, 0.54f, 1f),
                BronzeBorder = new Color(0.56f, 0.46f, 0.28f, 0.88f),
                BackdropTint = new Color(0f, 0f, 0f, 0.96f),
                CardBg = new Color(0.028f, 0.028f, 0.028f, 0.90f),
                CardSelectedBg = new Color(0.068f, 0.068f, 0.068f, 0.92f),
                MarkupReasonText = PickLang(lang,
                    "Tarifa Imperial",
                    "Tarifa Imperial",
                    "Imperial Rate",
                    "Tarif Impérial",
                    "Imperialer Satz",
                    "帝国费率",
                    "التعرفة الإمبراطورية"),
                ZeroMarkupReasonText = PickLang(lang,
                    "Preço Direto · Áurea-Nexo",
                    "Preço Direto · Áurea-Nexo",
                    "Direct Rate · Aurea-Nexo",
                    "Tarif Direct · Aurea-Nexo",
                    "Direktpreis · Aurea-Nexo",
                    "直供价 · 奥雷亚枢纽",
                    "سعر مباشر · أوريا نيكسو"),
                ShowBuyBackTab = true,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false,
                StringsAlreadyLocalized = true,
                IdleQuotes = new[]
                {
                    PickLang(lang,
                        "\"Das Docas Imperiais ao Grande Empório: só mercadorias registradas e ouro limpo de Áurea-Nexo.\"",
                        "\"Das Docas Imperiais ao Grande Empório: só mercadorias registradas e ouro limpo de Áurea-Nexo.\"",
                        "\"From the Imperial Docks to the Grand Emporium: certified cargo and clean Aurea-Nexo coin.\"",
                        "\"Des Docks Impériaux au Grand Emporium : cargaisons certifiées et or pur d'Aurea-Nexo.\"",
                        "\"Von den Imperialen Docks ins Großemporium: zertifizierte Fracht und sauberes Gold.\"",
                        "\"从帝国船坞到大商行：只收登记货品与奥雷亚枢纽的纯净金币。\"",
                        "\"من الأرصفة الإمبراطورية إلى السوق الكبرى: بضائع موثقة وذهب نقي من أوريا نيكسو.\""),
                    PickLang(lang,
                        "\"Suprimentos de frota, ligas estelares e provisões de expedição com garantia do balcão.\"",
                        "\"Suprimentos de frota, ligas estelares e provisões de expedição com garantia do balcão.\"",
                        "\"Fleet supplies, star alloys, and expedition provisions backed by the emporium seal.\"",
                        "\"Fournitures de flotte, alliages stellaires et provisions garantis par le sceau.\"",
                        "\"Flottenbedarf, Sternlegierungen und Proviant mit Garantie des Emporiums.\"",
                        "\"舰队补给、星界合金与远征物资，均享大商行封印担保。\"",
                        "\"إمدادات الأسطول وسبائك النجوم ومؤن الرحلات بضمان السوق الكبرى.\""),
                    PickLang(lang,
                        "\"Negociar com regularidade melhora sua afinidade imperial e reduz a tarifa em todo o catálogo.\"",
                        "\"Negociar com regularidade melhora sua afinidade imperial e reduz a tarifa em todo o catálogo.\"",
                        "\"Regular trade raises your imperial affinity and lowers rates across the ledger.\"",
                        "\"Le commerce régulier renforce votre affinité impériale et réduit nos tarifs.\"",
                        "\"Regelmäßiger Handel stärkt Eure kaiserliche Gunst und senkt die Preise.\"",
                        "\"常来交易可提升帝国好感，整本货单都会享受更低费率。\"",
                        "\"التجارة المنتظمة ترفع مكانتك الإمبراطورية وتخفض الأسعار في السجل كله.\"")
                },
                BuyQuotes = new[]
                {
                    PickLang(lang,
                        "\"Remessa registrada! Já encaminhei o lote para o compartimento da sua expedição.\"",
                        "\"Remessa registrada! Já encaminhei o lote para o compartimento da sua expedição.\"",
                        "\"Manifest logged! Your lot is already routed to your expedition pack.\"",
                        "\"Cargaison enregistrée ! Votre lot est déjà rangé dans votre sac d'expédition.\"",
                        "\"Frachtschein verbucht! Eure Lieferung liegt bereit im Expeditionsgepäck.\"",
                        "\"货单已登记！这批物资已送入你的远征背包。\"",
                        "\"تم تسجيل الشحنة! تم إرسال طلبك إلى حقيبة رحلتك.\""),
                    PickLang(lang,
                        "\"Excelente aquisição para quem cruza os setores externos.\"",
                        "\"Excelente aquisição para quem cruza os setores externos.\"",
                        "\"A fine acquisition for any captain crossing the outer sectors.\"",
                        "\"Excellente acquisition pour tout capitaine traversant les secteurs externes.\"",
                        "\"Ein ausgezeichneter Erwerb für jeden Kapitän in den äußeren Sektoren.\"",
                        "\"对于横渡外星域的舰长而言，这是一笔极好的采购。\"",
                        "\"صفقة ممتازة لأي قائد يعبر القطاعات الخارجية.\"")
                },
                SellQuotes = new[]
                {
                    PickLang(lang,
                        "\"Avaliação justa na balança imperial. Soberanos transferidos sem atraso.\"",
                        "\"Avaliação justa na balança imperial. Soberanos transferidos sem atraso.\"",
                        "\"Fair weight on the imperial scales. Sovereigns transferred without delay.\"",
                        "\"Juste pesée sur la balance impériale. Souverains transférés sans délai.\"",
                        "\"Faires Gewicht auf der kaiserlichen Waage. Souveräne wurden sofort überwiesen.\"",
                        "\"帝国天平公道称量，主权币已即刻结清。\"",
                        "\"وزن عادل على الميزان الإمبراطوري. تم تحويل عملاتك فورا.\""),
                    PickLang(lang,
                        "\"Bons achados têm saída certa nas Docas. Se mudar de ideia, a recompra está aberta.\"",
                        "\"Bons achados têm saída certa nas Docas. Se mudar de ideia, a recompra está aberta.\"",
                        "\"Quality salvage always finds buyers at the Docks. Buyback stays open if you reconsider.\"",
                        "\"Les belles trouvailles trouvent vite preneur aux Docks. Le rachat reste ouvert.\"",
                        "\"Gute Funde finden an den Docks rasch Käufer. Der Rückkauf bleibt offen.\"",
                        "\"上好战利品在船坞从不愁销路。若你反悔，随时可以回购。\"",
                        "\"البضائع الجيدة تجد مشتريها دائما على الأرصفة. وإعادة الشراء متاحة إن غيرت رأيك.\"")
                },
                ErrorQuotes = new[]
                {
                    PickLang(lang,
                        "\"O livro-caixa recusa a ordem: confira seus Soberanos e o espaço livre da mochila.\"",
                        "\"O livro-caixa recusa a ordem: confira seus Soberanos e o espaço livre da mochila.\"",
                        "\"The ledger declines this order: verify your Sovereigns and free pack space.\"",
                        "\"Le registre refuse l'ordre : vérifiez vos Souverains et l'espace libre.\"",
                        "\"Das Hauptbuch lehnt ab: prüft Eure Souveräne und freien Gepäckplatz.\"",
                        "\"账簿拒绝了这笔订单：请检查主权币余额与背包空位。\"",
                        "\"يرفض السجل هذا الطلب: تحقق من عملاتك والمساحة المتاحة في الحقيبة.\""),
                    PickLang(lang,
                        "\"Não foi possível liquidar esta remessa agora. Ajuste a quantidade e tente novamente.\"",
                        "\"Não foi possível liquidar esta remessa agora. Ajuste a quantidade e tente novamente.\"",
                        "\"This consignment cannot settle right now. Adjust the quantity and try again.\"",
                        "\"Impossible de régler cet envoi maintenant. Ajustez la quantité et réessayez.\"",
                        "\"Diese Lieferung kann derzeit nicht abgerechnet werden. Passt die Menge an.\"",
                        "\"暂时无法结算该批货品，请调整数量后重试。\"",
                        "\"تعذرت تسوية هذه الشحنة الآن. عدل الكمية وحاول مرة أخرى.\"")
                }
            };
        }

        public static UniversalShopThemeSpec CreateAureaAetherForge(GameLanguage lang = GameLanguage.BR)
        {
            return new UniversalShopThemeSpec
            {
                VendorDisplayName = PickLang(lang,
                    "ARTÍFICE SOLON",
                    "ARTÍFICE SOLON",
                    "ARTIFICER SOLON",
                    "ARTIFICE SOLON",
                    "KUNSTSCHMIED SOLON",
                    "工匠索伦",
                    "الصانع سولون"),
                VendorSubtitle = PickLang(lang,
                    "Forja Aether · Áurea-Nexo",
                    "Forja Aether · Áurea-Nexo",
                    "Aether Forge · Aurea-Nexo",
                    "Forge Aether · Aurea-Nexo",
                    "Aether-Schmiede · Aurea-Nexo",
                    "以太锻造坊 · 奥雷亚枢纽",
                    "مسبك الأثير · أوريا نيكسو"),
                VendorPortraitResourcePath = "Textures/UI/Portraits/Characters/char_portrait_eab84204",
                FallbackPortraitKey = "npc_aurea_artifice_solon",
                BackdropResourcePath = "Textures/UI/AureaNexo/Modals/bg_aurea_forge",
                PerimeterFrameResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_modal_perimeter",
                PortraitRingResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_portrait_ring",
                TabBannerActivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_active",
                TabBannerInactivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_idle",
                MedallionRingActivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring",
                MedallionRingInactivePath = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring",
                BuyMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_buy",
                SellMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_sell",
                CloseMedallionIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close",
                SquareButtonFramePath = string.Empty,
                PerimeterSliceLeft = 192,
                PerimeterSliceRight = 192,
                PerimeterSliceTop = 112,
                PerimeterSliceBottom = 112,
                PerimeterSliceScale = 0.42f,
                PerimeterContentPaddingHorizontal = 32f,
                PerimeterContentPaddingVertical = 28f,
                TabBannerSliceLeft = 128,
                TabBannerSliceRight = 128,
                TabBannerSliceTop = 38,
                TabBannerSliceBottom = 38,
                TabBannerSliceScale = 0.24f,
                AccentGold = new Color(0.95f, 0.80f, 0.45f, 1f),
                AccentCyan = new Color(0.98f, 0.86f, 0.54f, 1f),
                BronzeBorder = new Color(0.56f, 0.46f, 0.28f, 0.88f),
                BackdropTint = new Color(0f, 0f, 0f, 0.96f),
                CardBg = new Color(0.028f, 0.028f, 0.028f, 0.90f),
                CardSelectedBg = new Color(0.068f, 0.068f, 0.068f, 0.92f),
                MarkupReasonText = PickLang(lang,
                    "Tarifa de Forja",
                    "Tarifa de Forja",
                    "Forge Rate",
                    "Tarif de Forge",
                    "Schmiedesatz",
                    "锻造费率",
                    "تعرفة المسبك"),
                ZeroMarkupReasonText = PickLang(lang,
                    "Preço Direto · Forja Aether",
                    "Preço Direto · Forja Aether",
                    "Direct Rate · Aether Forge",
                    "Tarif Direct · Forge Aether",
                    "Direktpreis · Aether-Schmiede",
                    "直供价 · 以太锻造坊",
                    "سعر مباشر · مسبك الأثير"),
                ShowBuyBackTab = true,
                ShowJunkSellButton = true,
                ShowBackToHubLabel = false,
                StringsAlreadyLocalized = true,
                IdleQuotes = new[]
                {
                    PickLang(lang,
                        "\"Cada liga aqui foi temperada sob o núcleo Aether de Áurea-Nexo.\"",
                        "\"Cada liga aqui foi temperada sob o núcleo Aether de Áurea-Nexo.\"",
                        "\"Every alloy here was tempered beneath the Aether core of Aurea-Nexo.\"",
                        "\"Chaque alliage ici a été trempé sous le cœur Aether d'Aurea-Nexo.\"",
                        "\"Jede Legierung hier wurde unter dem Aether-Kern von Aurea-Nexo gehärtet.\"",
                        "\"这里的每一块合金都在奥雷亚枢纽的以太核心下淬炼而成。\"",
                        "\"كل سبيكة هنا صقلت تحت نواة الأثير في أوريا نيكسو.\""),
                    PickLang(lang,
                        "\"Traga minérios raros ou garanta componentes para fortalecer sua armadura.\"",
                        "\"Traga minérios raros ou garanta componentes para fortalecer sua armadura.\"",
                        "\"Bring rare ores or secure components to reinforce your gear.\"",
                        "\"Apportez des minerais rares ou prenez des composants pour renforcer votre équipement.\"",
                        "\"Bringt seltene Erze oder sichert Euch Bauteile für Eure Ausrüstung.\"",
                        "\"带来稀有矿石，或挑选强化装备所需的材料。\"",
                        "\"أحضر الخامات النادرة أو احصل على مكونات لتقوية عتادك.\"")
                },
                BuyQuotes = new[]
                {
                    PickLang(lang,
                        "\"Têmpera certificada! Esse material aguenta qualquer travessia orbital.\"",
                        "\"Têmpera certificada! Esse material aguenta qualquer travessia orbital.\"",
                        "\"Certified temper! This stock will endure any orbital crossing.\"",
                        "\"Trempe certifiée ! Ce matériau résistera à toute traversée orbitale.\"",
                        "\"Geprüfte Härtung! Dieses Material übersteht jede Umlaufbahn.\"",
                        "\"认证淬火品质！这批材料足以承受任何轨道航行。\"",
                        "\"جودة مصدقة! ستصمد هذه المواد أمام أي عبور مداري.\"")
                },
                SellQuotes = new[]
                {
                    PickLang(lang,
                        "\"Bom minério para alimentar os cadinhos. Soberanos creditados!\"",
                        "\"Bom minério para alimentar os cadinhos. Soberanos creditados!\"",
                        "\"Fine ore to feed the crucibles. Sovereigns credited!\"",
                        "\"Bon minerai pour nos creusets. Souverains crédités !\"",
                        "\"Gutes Erz für die Tiegel. Souveräne gutgeschrieben!\"",
                        "\"适合投入坩埚的好矿石，主权币已入账！\"",
                        "\"خام ممتاز لتغذية البوتقات. تم تحويل عملاتك!\"")
                },
                ErrorQuotes = new[]
                {
                    PickLang(lang,
                        "\"A forja não libera o lote sem Soberanos suficientes ou espaço na mochila.\"",
                        "\"A forja não libera o lote sem Soberanos suficientes ou espaço na mochila.\"",
                        "\"The forge cannot release this lot without sufficient Sovereigns or pack space.\"",
                        "\"La forge ne libère pas ce lot sans Souverains suffisants ni place.\"",
                        "\"Die Schmiede gibt das Los nicht ohne genug Souveräne oder Platz frei.\"",
                        "\"没有足够的主权币或背包空间，锻造坊无法交付这批材料。\"",
                        "\"لا يسلم المسبك هذه الشحنة دون عملات كافية أو مساحة في حقيبتك.\"")
                }
            };
        }

        public static bool IsDwarfTheme(UniversalShopThemeSpec theme)
        {
            if (theme == null) return true;
            if (string.Equals(theme.FallbackPortraitKey, "koor_dwarf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(theme.FallbackPortraitKey, KoorDwarfMerchantSystem.MerchantNpcId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(theme.FallbackPortraitKey, "gurim_korr", StringComparison.OrdinalIgnoreCase))
                return true;
            return !string.IsNullOrWhiteSpace(theme.VendorDisplayName)
                   && theme.VendorDisplayName.IndexOf("GURIM KORR", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// Interface AAA Universal de Loja NPC de Planet Discover (padrão oficial 3 colunas com artes Google Flow):
    /// - Coluna Esquerda: Medalhões circulares com banners pontiagudos (COMPRAR / VENDER / BUY BACK / FECHAR [ESC])
    /// - Coluna Central: Busca + 5 abas com sublinhado dourado + Ordenação + Painel com cards neon/bronze,
    ///   preço original riscado em vermelho, stepper [- 01 + / MÁX], botão chanfrado e rodapé (Mochila + VENDER SUCATA)
    /// - Coluna Direita: Vendedor + Retrato circular com moldura ornamentada, fala reativa,
    ///   Saldo em Soberanos, barra energética de Afinidade e Inspetor detalhado do item em foco.
    /// </summary>
    public sealed class UniversalNpcShopView
    {
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private readonly VisualElement _host;
        private readonly Func<GameSession> _sessionProvider;
        private readonly Func<NpcMerchantShop> _shopProvider;
        private readonly UniversalShopThemeSpec _theme;
        private readonly Action _onCloseOrBack;
        private readonly Action _onTradeCompleted;
        private readonly Action<string, bool> _onStatusToast;

        // Estado interativo persistido entre refreshes
        private ShopModeTab _activeMode = ShopModeTab.Buy;
        private ShopCategoryFilter _activeCategory = ShopCategoryFilter.All;
        private ShopSortMode _sortMode = ShopSortMode.Name;
        private string _searchQuery = string.Empty;
        private string _selectedRowKey = string.Empty;
        private readonly Dictionary<string, int> _rowQuantities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private string _currentQuote;
        private bool _currentQuotePreLocalized;
        private int _quoteCounter;

        // Referências internas para atualização sem destruir o TextField de busca
        private VisualElement _rootContainer;
        private VisualElement _leftColumn;
        private VisualElement _leftMedallionsHost;
        private VisualElement _categoryTabsRow;
        private ShopChip _sortChip;
        private ScrollView _listScroll;
        private Label _backpackLabel;
        private ShopActionButton _sellJunkBtn;
        private VisualElement _backpackBar;
        private ShopGlyph _goldCoin;
        private Label _affinityXpLabel;
        private Label _affinityHintLabel;
        private float _cardHeight = ShopLayoutMath.DefaultCardHeight;
        private bool _resetScrollNext = true;
        private string _inspectorShownKey;
        private readonly List<CardRefs> _cards = new List<CardRefs>();
        private Label _quoteLabel;
        private Label _rotationPillLabel;
        private Label _goldNumberLabel;
        private Label _affinityLabel;
        private VisualElement _affinityFillClip;
        private VisualElement _inspectorWrap;
        private VisualElement _inspectorContent;
        private float _inspectorLastWidth;
        private float _inspectorLastHeight;
        private VisualElement _inspectorBox;
        private VisualElement _balanceAndAffinityBox;
        private VisualElement _buyMedallionEl;
        private VisualElement _sellMedallionEl;
        private VisualElement _buyBackMedallionEl;
        private TextField _searchField;
        private TextField _focusedQtyField;

        private readonly List<UniversalShopRowModel> _visibleRows = new List<UniversalShopRowModel>();
        private UniversalShopRowModel _inspectedRow;

        public ShopModeTab ActiveMode => _activeMode;
        public ShopCategoryFilter ActiveCategory => _activeCategory;
        public ShopSortMode ActiveSortMode => _sortMode;

        // Eventos interativos para o Tutorial Prático AAA reagir às ações reais do jogador
        public event Action<ShopModeTab> OnModeChanged;
        public event Action<ShopCategoryFilter> OnCategoryChanged;
        public event Action<UniversalShopRowModel> OnRowSelected;
        public event Action<ShopModeTab, UniversalShopRowModel, bool> OnTradeActionPerformed;
        public event Action<bool> OnSellJunkPerformed;

        // Alvos reais de UI para o spotlight + setinha do tutorial
        public VisualElement BuyMedallionElement => _buyMedallionEl;
        public VisualElement SellMedallionElement => _sellMedallionEl;
        public VisualElement BuyBackMedallionElement => _buyBackMedallionEl;
        public VisualElement CategoryTabsElement => _categoryTabsRow;
        public VisualElement FirstItemCardElement => _cards.Count > 0 ? _cards[0].Root : null;
        public VisualElement FirstItemActionButtonElement => _cards.Count > 0 ? _cards[0].Action : null;
        public VisualElement SellJunkButtonElement => _sellJunkBtn;
        public VisualElement BalanceAndAffinityElement => _balanceAndAffinityBox;
        public VisualElement InspectorElement => _inspectorBox;
        public VisualElement ListScrollElement => _listScroll;

        public bool IsSearchFocused =>
            (_searchField != null && _searchField.panel?.focusController?.focusedElement == _searchField)
            || (_focusedQtyField != null && _focusedQtyField.panel?.focusController?.focusedElement == _focusedQtyField);

        public UniversalNpcShopView(
            VisualElement host,
            Func<GameSession> sessionProvider,
            Func<NpcMerchantShop> shopProvider,
            UniversalShopThemeSpec theme,
            Action onCloseOrBack,
            Action onTradeCompleted = null,
            Action<string, bool> onStatusToast = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _sessionProvider = sessionProvider ?? throw new ArgumentNullException(nameof(sessionProvider));
            _shopProvider = shopProvider;
            _theme = theme ?? UniversalShopThemeSpec.CreateKoorCavernDwarf();
            _onCloseOrBack = onCloseOrBack;
            _onTradeCompleted = onTradeCompleted;
            _onStatusToast = onStatusToast;
            _currentQuote = PickQuote(_theme.IdleQuotes, "\"Suprimentos raros custam caro por aqui.\"");
            _currentQuotePreLocalized = _theme.StringsAlreadyLocalized;

            BuildSkeleton();
            RefreshAll();
        }

        public void SetMode(ShopModeTab mode)
        {
            if (mode == ShopModeTab.BuyBack && !_theme.ShowBuyBackTab)
                mode = ShopModeTab.Buy;
            _activeMode = mode;
            _selectedRowKey = string.Empty;
            _rowQuantities.Clear();
            _resetScrollNext = true;
            RefreshAll();
            OnModeChanged?.Invoke(_activeMode);
        }

        public void CycleMode(int direction)
        {
            int count = _theme.ShowBuyBackTab ? 3 : 2;
            int next = ((int)_activeMode + (direction >= 0 ? 1 : count - 1)) % count;
            SetMode((ShopModeTab)next);
        }

        public void ResetToDefaultOpenState()
        {
            _activeMode = ShopModeTab.Buy;
            _activeCategory = ShopCategoryFilter.All;
            _sortMode = ShopSortMode.Name;
            _searchQuery = string.Empty;
            _selectedRowKey = string.Empty;
            _rowQuantities.Clear();
            _currentQuote = PickQuote(_theme.IdleQuotes, "\"Suprimentos raros custam caro por aqui.\"");
            _currentQuotePreLocalized = _theme.StringsAlreadyLocalized;
            if (_searchField != null)
                _searchField.SetValueWithoutNotify(string.Empty);
            RefreshAll();
        }

        public void RefreshAll()
        {
            _inspectorShownKey = null;
            RebuildLeftMedallions();
            RebuildCategoryTabs();
            UpdateSortButtonText();
            RebuildItemList();
            RefreshRightSummary();
            RefreshFooter();
            RefreshInspector(_inspectedRow);
        }

        // =========================================================================
        // 1. ESQUELETO DE 3 COLUNAS COM ARTES OFICIAIS GOOGLE FLOW
        // =========================================================================
        private void BuildSkeleton()
        {
            _host.Clear();

            var displayFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            _rootContainer = new VisualElement();
            _rootContainer.name = "UniversalShopRoot";
            _rootContainer.AddToClassList("pd-shop-clean");
            _rootContainer.style.flexGrow = 1;
            _rootContainer.style.width = Length.Percent(100);
            _rootContainer.style.height = Length.Percent(100);
            _rootContainer.style.flexDirection = FlexDirection.Row;
            _rootContainer.style.alignItems = Align.Stretch;
            float padH = _theme.PerimeterContentPaddingHorizontal > 0f ? _theme.PerimeterContentPaddingHorizontal : 12f;
            float padV = _theme.PerimeterContentPaddingVertical > 0f ? _theme.PerimeterContentPaddingVertical : 12f;
            _rootContainer.style.paddingLeft = padH;
            _rootContainer.style.paddingRight = padH;
            _rootContainer.style.paddingTop = padV;
            _rootContainer.style.paddingBottom = padV;
            _rootContainer.style.backgroundColor = _theme.BackdropTint;
            _rootContainer.style.overflow = Overflow.Hidden;
            SetRadius(_rootContainer, 10f);

            // Camada 0: Fundo atmosférico da Oficina do Anão (full-bleed)
            var bgTex = LoadTex(_theme.BackdropResourcePath);
            if (bgTex != null)
            {
                var bgImg = new Image { image = bgTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                StretchFill(bgImg);
                _rootContainer.Add(bgImg);

                // Véu escuro suave para máxima legibilidade de textos, abas e saldo
                var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
                StretchFill(scrim);
                scrim.style.backgroundColor = new Color(0f, 0f, 0f, 0.58f);
                _rootContainer.Add(scrim);
            }

            // Camada 1: Moldura perimetral (9-slice é adicionado acima das colunas ao final de BuildSkeleton; legado usa StretchToFill atrás)
            var perimTex = LoadTex(_theme.PerimeterFrameResourcePath);
            bool useSlicedPerimeter = perimTex != null && _theme.PerimeterSliceScale > 0f;
            if (perimTex != null && !useSlicedPerimeter)
            {
                var perimImg = new Image { image = perimTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(perimImg);
                perimImg.style.left = 3; perimImg.style.right = 3;
                perimImg.style.top = 3; perimImg.style.bottom = 3;
                _rootContainer.Add(perimImg);
            }

            // ---- COLUNA ESQUERDA COMPACTA: NOME AAA DIRETO NO MODAL + FALA/ROTAÇÃO + SALDO/AFINIDADE + MEDALHÕES ----
            _leftColumn = new VisualElement();
            _leftColumn.name = "ShopLeftColumn";
            _leftColumn.style.width = Length.Percent(18.5f);
            _leftColumn.style.minWidth = 204;
            _leftColumn.style.maxWidth = 238;
            _leftColumn.style.flexShrink = 0;
            _leftColumn.style.flexDirection = FlexDirection.Column;
            _leftColumn.style.justifyContent = Justify.FlexStart;
            _leftColumn.style.alignItems = Align.Stretch;
            _leftColumn.style.marginRight = 10;
            _leftColumn.style.paddingTop = useSlicedPerimeter ? Mathf.Max(12f, 58f - padV) : 58f;
            _leftColumn.style.paddingLeft = 10;
            _leftColumn.style.paddingRight = 4;

            // Nome do NPC direto no modal (sem caixa escura retangular — tipografia AAA Cinzel + ornamento dourado/ciano)
            var vendorHeaderCard = new VisualElement { name = "ShopVendorHeaderLeft", pickingMode = PickingMode.Ignore };
            vendorHeaderCard.style.flexShrink = 0;
            vendorHeaderCard.style.flexDirection = FlexDirection.Column;
            vendorHeaderCard.style.alignItems = Align.Center;
            vendorHeaderCard.style.justifyContent = Justify.Center;
            vendorHeaderCard.style.paddingLeft = 4;
            vendorHeaderCard.style.paddingRight = 4;
            vendorHeaderCard.style.paddingTop = 4;
            vendorHeaderCard.style.paddingBottom = 4;
            vendorHeaderCard.style.marginBottom = 4;
            vendorHeaderCard.style.backgroundColor = Color.clear;
            SetBorder(vendorHeaderCard, 0f, Color.clear);

            var vendorNameLbl = ShopUi.MakeLabel(
                _theme.VendorDisplayName,
                20f, new Color(1.00f, 0.91f, 0.62f, 1f), true, TextAnchor.MiddleCenter);
            if (displayFont != null)
                vendorNameLbl.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(displayFont));
            vendorNameLbl.style.letterSpacing = 1.8f;
            vendorNameLbl.style.whiteSpace = WhiteSpace.Normal;
            vendorNameLbl.style.unityTextOutlineWidth = 1.1f;
            vendorNameLbl.style.unityTextOutlineColor = new Color(0.04f, 0.035f, 0.025f, 1f);
            vendorNameLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1.5f),
                blurRadius = 10f,
                color = new Color(0.96f, 0.76f, 0.30f, 0.50f)
            };
            vendorNameLbl.style.marginBottom = 4;
            vendorHeaderCard.Add(vendorNameLbl);

            // Divisor ornamental ouro + âmbar com losango central
            var vendorOrnament = new VisualElement { pickingMode = PickingMode.Ignore };
            vendorOrnament.style.flexDirection = FlexDirection.Row;
            vendorOrnament.style.alignItems = Align.Center;
            vendorOrnament.style.justifyContent = Justify.Center;
            vendorOrnament.style.width = Length.Percent(88);
            vendorOrnament.style.height = 7;
            vendorOrnament.style.marginBottom = 4;

            var ruleL = new VisualElement { pickingMode = PickingMode.Ignore };
            ruleL.style.flexGrow = 1; ruleL.style.height = 1;
            ruleL.style.backgroundColor = new Color(0.92f, 0.76f, 0.38f, 0.56f);
            var beamL = new VisualElement { pickingMode = PickingMode.Ignore };
            beamL.style.width = 24; beamL.style.height = 1.5f;
            beamL.style.backgroundColor = new Color(0.88f, 0.72f, 0.36f, 0.78f);
            var gemDot = new VisualElement { pickingMode = PickingMode.Ignore };
            gemDot.style.width = 5; gemDot.style.height = 5;
            gemDot.style.marginLeft = 6; gemDot.style.marginRight = 6;
            gemDot.style.rotate = new StyleRotate(new Rotate(new Angle(45f, AngleUnit.Degree)));
            gemDot.style.backgroundColor = new Color(1.00f, 0.90f, 0.56f, 1f);
            var beamR = new VisualElement { pickingMode = PickingMode.Ignore };
            beamR.style.width = 24; beamR.style.height = 1.5f;
            beamR.style.backgroundColor = new Color(0.88f, 0.72f, 0.36f, 0.78f);
            var ruleR = new VisualElement { pickingMode = PickingMode.Ignore };
            ruleR.style.flexGrow = 1; ruleR.style.height = 1;
            ruleR.style.backgroundColor = new Color(0.92f, 0.76f, 0.38f, 0.56f);
            vendorOrnament.Add(ruleL); vendorOrnament.Add(beamL); vendorOrnament.Add(gemDot); vendorOrnament.Add(beamR); vendorOrnament.Add(ruleR);
            vendorHeaderCard.Add(vendorOrnament);

            var vendorSubLbl = ShopUi.MakeLabel(
                _theme.StringsAlreadyLocalized ? _theme.VendorSubtitle : ShopText.Data(_theme.VendorSubtitle),
                11.5f, new Color(0.92f, 0.89f, 0.82f, 1f), true, TextAnchor.MiddleCenter);
            if (bodyFont != null)
                vendorSubLbl.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(bodyFont));
            vendorSubLbl.style.letterSpacing = 0.9f;
            vendorSubLbl.style.whiteSpace = WhiteSpace.Normal;
            vendorSubLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 4f,
                color = new Color(0f, 0f, 0f, 0.95f)
            };
            vendorHeaderCard.Add(vendorSubLbl);

            _leftColumn.Add(vendorHeaderCard);

            // Fala reativa do NPC + Faixa de Rotação 24h (movidos para baixo do nome do NPC na coluna esquerda)
            _quoteLabel = ShopUi.MakeLabel(FormatCurrentQuote(), 10.5f, new Color(0.88f, 0.84f, 0.75f), false, TextAnchor.MiddleCenter);
            _quoteLabel.name = "ShopVendorQuoteLabel";
            _quoteLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            _quoteLabel.style.flexShrink = 0;
            _quoteLabel.style.whiteSpace = WhiteSpace.Normal;
            _quoteLabel.style.marginTop = 2;
            _quoteLabel.style.marginBottom = 5;
            _quoteLabel.style.paddingLeft = 2;
            _quoteLabel.style.paddingRight = 2;
            _quoteLabel.style.minWidth = 0;
            _quoteLabel.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 3f,
                color = new Color(0f, 0f, 0f, 0.92f)
            };
            _leftColumn.Add(_quoteLabel);

            _rotationPillLabel = ShopUi.MakeLabel(string.Empty, 9.5f, new Color(1f, 0.90f, 0.56f), true, TextAnchor.MiddleCenter);
            _rotationPillLabel.name = "ShopRotationPillLabel";
            _rotationPillLabel.style.flexShrink = 0;
            _rotationPillLabel.style.whiteSpace = WhiteSpace.Normal;
            _rotationPillLabel.style.minWidth = 0;
            _rotationPillLabel.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.88f);
            _rotationPillLabel.style.paddingLeft = 6;
            _rotationPillLabel.style.paddingRight = 6;
            _rotationPillLabel.style.paddingTop = 4;
            _rotationPillLabel.style.paddingBottom = 4;
            _rotationPillLabel.style.marginBottom = 7;
            SetBorder(_rotationPillLabel, 1f, new Color(0.95f, 0.78f, 0.36f, 0.48f));
            SetRadius(_rotationPillLabel, 5f);
            _rotationPillLabel.style.display = DisplayStyle.None;
            _leftColumn.Add(_rotationPillLabel);

            // Bloco SEU SALDO + AFINIDADE movido para a coluna esquerda (libera a coluna direita inteira para o Inspetor + 3D!)
            _balanceAndAffinityBox = new VisualElement { name = "ShopBalanceAndAffinityBox" };
            _balanceAndAffinityBox.style.flexShrink = 0;
            _balanceAndAffinityBox.style.flexDirection = FlexDirection.Column;
            _balanceAndAffinityBox.style.alignItems = Align.Stretch;
            _balanceAndAffinityBox.style.overflow = Overflow.Hidden;
            _balanceAndAffinityBox.style.paddingLeft = 8;
            _balanceAndAffinityBox.style.paddingRight = 8;
            _balanceAndAffinityBox.style.paddingTop = 7;
            _balanceAndAffinityBox.style.paddingBottom = 6;
            _balanceAndAffinityBox.style.marginBottom = 8;
            _balanceAndAffinityBox.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.78f);
            SetBorder(_balanceAndAffinityBox, 1f, new Color(0.76f, 0.62f, 0.32f, 0.42f));
            SetRadius(_balanceAndAffinityBox, 6f);

            var balanceTitle = ShopUi.MakeLabel(ShopText.BalanceCaption, 9.8f, new Color(0.82f, 0.78f, 0.70f), true, TextAnchor.MiddleCenter);
            balanceTitle.style.flexShrink = 0;
            balanceTitle.style.whiteSpace = WhiteSpace.Normal;
            balanceTitle.style.letterSpacing = 1.0f;
            _balanceAndAffinityBox.Add(balanceTitle);

            var goldRow = new VisualElement();
            goldRow.style.flexShrink = 0;
            goldRow.style.flexDirection = FlexDirection.Row;
            goldRow.style.alignItems = Align.Center;
            goldRow.style.justifyContent = Justify.Center;
            goldRow.style.flexWrap = Wrap.Wrap;
            goldRow.style.marginTop = 2;
            goldRow.style.marginBottom = 6;

            _goldCoin = new ShopGlyph(ShopGlyphKind.Coin, 20f, _theme.AccentGold);
            _goldCoin.style.marginRight = 6;
            goldRow.Add(_goldCoin);

            _goldNumberLabel = ShopUi.MakeLabel("0", 22f, _theme.AccentGold, true, TextAnchor.MiddleLeft);
            _goldNumberLabel.style.marginRight = 5;
            _goldNumberLabel.style.flexShrink = 1;
            _goldNumberLabel.style.minWidth = 0;
            goldRow.Add(_goldNumberLabel);

            var goldUnit = ShopUi.MakeLabel(ShopText.SovereignsUpper, 11f, new Color(0.96f, 0.85f, 0.56f), true, TextAnchor.MiddleLeft);
            goldUnit.style.flexShrink = 0;
            goldRow.Add(goldUnit);
            _balanceAndAffinityBox.Add(goldRow);

            // Bloco AFINIDADE compacto dentro da coluna esquerda
            var affinityHead = new VisualElement();
            affinityHead.style.flexShrink = 0;
            affinityHead.style.flexDirection = FlexDirection.Row;
            affinityHead.style.justifyContent = Justify.SpaceBetween;
            affinityHead.style.alignItems = Align.Center;
            affinityHead.style.flexWrap = Wrap.Wrap;
            affinityHead.style.marginBottom = 3;
            _affinityLabel = ShopUi.MakeLabel(ShopText.AffinityTitle(1), 9.8f, new Color(0.84f, 0.78f, 0.66f), true);
            _affinityLabel.style.whiteSpace = WhiteSpace.Normal;
            _affinityLabel.style.flexShrink = 1;
            _affinityLabel.style.minWidth = 0;
            _affinityLabel.style.marginRight = 4;
            _affinityXpLabel = ShopUi.MakeLabel(string.Empty, 9.8f, new Color(0.92f, 0.87f, 0.74f), true, TextAnchor.MiddleRight);
            _affinityXpLabel.style.flexShrink = 0;
            affinityHead.Add(_affinityLabel);
            affinityHead.Add(_affinityXpLabel);
            _balanceAndAffinityBox.Add(affinityHead);

            var affinityTrack = new VisualElement();
            affinityTrack.style.flexShrink = 0;
            affinityTrack.style.width = Length.Percent(100);
            affinityTrack.style.height = 18;
            affinityTrack.style.marginBottom = 3;
            affinityTrack.style.position = Position.Relative;
            affinityTrack.style.justifyContent = Justify.Center;

            var barFrameTex = LoadTex(_theme.AffinityBarFramePath);
            if (barFrameTex != null)
            {
                var frameImg = new Image { image = barFrameTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(frameImg);
                affinityTrack.Add(frameImg);
            }
            else
            {
                affinityTrack.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
                SetBorder(affinityTrack, 1.5f, _theme.BronzeBorder);
                SetRadius(affinityTrack, 5f);
            }

            var fillWell = new VisualElement { pickingMode = PickingMode.Ignore };
            fillWell.style.position = Position.Absolute;
            fillWell.style.left = 10; fillWell.style.right = 10;
            fillWell.style.top = 3; fillWell.style.bottom = 3;
            fillWell.style.overflow = Overflow.Hidden;

            _affinityFillClip = new VisualElement { pickingMode = PickingMode.Ignore };
            _affinityFillClip.style.height = Length.Percent(100);
            _affinityFillClip.style.width = Length.Percent(0);
            _affinityFillClip.style.overflow = Overflow.Hidden;

            var barFillTex = LoadTex(_theme.AffinityBarFillPath);
            if (barFillTex != null)
            {
                var fillImg = new Image { image = barFillTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(fillImg);
                _affinityFillClip.Add(fillImg);
            }
            else
            {
                _affinityFillClip.style.backgroundColor = _theme.AccentCyan;
            }
            fillWell.Add(_affinityFillClip);
            affinityTrack.Add(fillWell);
            _balanceAndAffinityBox.Add(affinityTrack);

            _affinityHintLabel = ShopUi.MakeLabel(string.Empty, 9.8f, new Color(0.82f, 0.78f, 0.70f), false, TextAnchor.MiddleCenter);
            _affinityHintLabel.style.flexShrink = 0;
            _affinityHintLabel.style.whiteSpace = WhiteSpace.Normal;
            _affinityHintLabel.style.minWidth = 0;
            _balanceAndAffinityBox.Add(_affinityHintLabel);

            _leftColumn.Add(_balanceAndAffinityBox);

            // Medalhões de navegação acoplados logo abaixo (sem buracos verticais sobrando!)
            _leftMedallionsHost = new VisualElement { name = "ShopLeftMedallionsHost" };
            _leftMedallionsHost.style.flexGrow = 1;
            _leftMedallionsHost.style.flexShrink = 1;
            _leftMedallionsHost.style.minHeight = 0;
            _leftMedallionsHost.style.flexDirection = FlexDirection.Column;
            _leftMedallionsHost.style.justifyContent = Justify.FlexStart;
            _leftMedallionsHost.style.alignItems = Align.Stretch;
            _leftColumn.Add(_leftMedallionsHost);

            _rootContainer.Add(_leftColumn);

            // ---- COLUNA CENTRAL: 5 ABAS + BUSCA/ORDENAÇÃO + PAINEL DE CARDS + RODAPÉ (100% responsiva, ZERO corte) ----
            var centerCol = new VisualElement();
            centerCol.name = "ShopCenterColumn";
            centerCol.style.flexGrow = 1;
            centerCol.style.flexShrink = 1;
            centerCol.style.minWidth = 0;
            centerCol.style.minHeight = 0;
            centerCol.style.flexDirection = FlexDirection.Column;
            centerCol.style.marginRight = 10;
            centerCol.style.overflow = Overflow.Hidden;

            // Linha 1: 5 abas de categoria (altura travada; cada aba ocupa uma fatia igual)
            _categoryTabsRow = new VisualElement();
            _categoryTabsRow.style.flexDirection = FlexDirection.Row;
            _categoryTabsRow.style.alignItems = Align.Stretch;
            _categoryTabsRow.style.flexShrink = 0;
            _categoryTabsRow.style.height = 38;
            _categoryTabsRow.style.marginBottom = 8;
            _categoryTabsRow.style.borderBottomWidth = 1;
            _categoryTabsRow.style.borderBottomColor = new Color(0.56f, 0.46f, 0.28f, 0.52f);
            centerCol.Add(_categoryTabsRow);

            // Linha 2: Busca (esquerda) + Ordenar (direita)
            var toolsRow = new VisualElement();
            toolsRow.style.flexDirection = FlexDirection.Row;
            toolsRow.style.justifyContent = Justify.SpaceBetween;
            toolsRow.style.alignItems = Align.Center;
            toolsRow.style.flexShrink = 0;
            toolsRow.style.height = 36;
            toolsRow.style.marginBottom = 8;

            var searchWrap = new VisualElement();
            searchWrap.style.flexDirection = FlexDirection.Row;
            searchWrap.style.alignItems = Align.Center;
            searchWrap.style.flexGrow = 1;
            searchWrap.style.flexShrink = 1;
            searchWrap.style.minWidth = 160;
            searchWrap.style.maxWidth = 340;
            searchWrap.style.height = 34;
            searchWrap.style.marginRight = 10;
            searchWrap.style.paddingLeft = 10;
            searchWrap.style.paddingRight = 10;
            searchWrap.style.backgroundColor = new Color(0f, 0f, 0f, 0.94f);
            SetBorder(searchWrap, 1.4f, _theme.BronzeBorderDark);
            SetRadius(searchWrap, 5f);

            var searchIcon = new ShopGlyph(ShopGlyphKind.Search, 17f, new Color(0.80f, 0.74f, 0.60f, 1f));
            searchIcon.style.marginRight = 8;
            searchWrap.Add(searchIcon);

            _searchField = new TextField();
            _searchField.name = "ShopSearchField";
            _searchField.style.flexGrow = 1;
            _searchField.style.height = 26;
            _searchField.style.marginLeft = 0; _searchField.style.marginRight = 0;
            _searchField.style.marginTop = 0; _searchField.style.marginBottom = 0;
            var textInput = _searchField.Q(TextField.textInputUssName);
            if (textInput != null)
            {
                textInput.style.backgroundColor = Color.clear;
                SetBorder(textInput, 0f, Color.clear);
                textInput.style.color = new Color(0.94f, 0.92f, 0.86f);
                textInput.style.fontSize = 13f;
                textInput.style.paddingLeft = 0;
                textInput.style.paddingTop = 0;
                textInput.style.paddingBottom = 0;
                textInput.style.unityTextAlign = TextAnchor.MiddleLeft;
            }

            var placeholder = ShopUi.MakeLabel(ShopText.SearchPlaceholder, 12.5f, new Color(0.58f, 0.56f, 0.52f));
            placeholder.style.position = Position.Absolute;
            placeholder.style.left = 36;
            placeholder.style.top = 0;
            placeholder.style.bottom = 0;
            searchWrap.Add(_searchField);
            searchWrap.Add(placeholder);

            _searchField.RegisterValueChangedCallback(evt =>
            {
                _searchQuery = evt.newValue ?? string.Empty;
                placeholder.style.display = string.IsNullOrEmpty(_searchQuery) ? DisplayStyle.Flex : DisplayStyle.None;
                _resetScrollNext = true;
                RebuildItemList();
                RefreshInspector(_inspectedRow);
            });

            toolsRow.Add(searchWrap);

            _sortChip = new ShopChip(ShopText.SortLabel(_sortMode), 34f, 162f);
            var sortChevron = new ShopGlyph(ShopGlyphKind.Chevron, 14f, ShopUi.Gold);
            sortChevron.style.marginRight = 6;
            _sortChip.SetLeadingElement(sortChevron);
            _sortChip.Clicked = () =>
            {
                _sortMode = (ShopSortMode)(((int)_sortMode + 1) % 4);
                UpdateSortButtonText();
                _resetScrollNext = true;
                RebuildItemList();
            };
            toolsRow.Add(_sortChip);
            centerCol.Add(toolsRow);

            // Painel principal da lista (minHeight = 0 para scroll real sem empurrar o rodapé)
            var listFrame = new VisualElement();
            listFrame.style.flexGrow = 1;
            listFrame.style.flexShrink = 1;
            listFrame.style.minHeight = 0;
            listFrame.style.paddingLeft = 10;
            listFrame.style.paddingRight = 6;
            listFrame.style.paddingTop = 10;
            listFrame.style.paddingBottom = 0;
            listFrame.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.93f);
            listFrame.style.overflow = Overflow.Hidden;
            SetBorder(listFrame, 1.8f, _theme.BronzeBorder);
            SetRadius(listFrame, 7f);

            _listScroll = new ScrollView(ScrollViewMode.Vertical);
            _listScroll.style.flexGrow = 1;
            _listScroll.style.flexShrink = 1;
            _listScroll.style.minHeight = 0;
            _listScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _listScroll.mouseWheelScrollSize = 150f;
            _listScroll.contentContainer.style.paddingRight = 8;
            _listScroll.contentContainer.style.paddingBottom = 0;
            // Altura dos cards acompanha a viewport: ~4 itens preenchem o espaço sem sobra vazia.
            _listScroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => OnListViewportChanged());
            listFrame.Add(_listScroll);
            centerCol.Add(listFrame);

            // Rodapé central: Mochila X/Y (com barra) + VENDER SUCATA
            var footerRow = new VisualElement();
            footerRow.style.flexDirection = FlexDirection.Row;
            footerRow.style.justifyContent = Justify.FlexEnd;
            footerRow.style.alignItems = Align.Center;
            footerRow.style.flexShrink = 0;
            footerRow.style.minWidth = 0;
            footerRow.style.height = 40;
            footerRow.style.marginTop = 7;
            footerRow.style.overflow = Overflow.Hidden;

            _backpackLabel = ShopUi.MakeLabel(ShopText.Backpack(0, 80), 14f, new Color(0.88f, 0.84f, 0.74f), true, TextAnchor.MiddleRight);
            _backpackLabel.style.marginRight = 10;
            _backpackLabel.style.flexShrink = 1;
            _backpackLabel.style.minWidth = 0;
            _backpackLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _backpackLabel.style.overflow = Overflow.Hidden;
            _backpackLabel.style.textOverflow = TextOverflow.Ellipsis;
            footerRow.Add(_backpackLabel);

            _backpackBar = ShopUi.MakeBar(110f, 6f, 0f, ShopUi.Teal, new Color(0f, 0f, 0f, 1f));
            _backpackBar.style.marginRight = 18;
            _backpackBar.style.flexShrink = 1;
            _backpackBar.style.minWidth = 56;
            footerRow.Add(_backpackBar);

            if (_theme.ShowJunkSellButton)
            {
                _sellJunkBtn = new ShopActionButton(ShopActionLook.Neutral, ShopText.SellJunk, 36f, 12.5f, true);
                _sellJunkBtn.style.minWidth = 216;
                _sellJunkBtn.style.maxWidth = 390;
                _sellJunkBtn.style.flexShrink = 1;
                _sellJunkBtn.SetMaxWidthHint(390f, autoGrowToHint: true);
                _sellJunkBtn.Clicked = OnSellAllJunkClicked;
                footerRow.Add(_sellJunkBtn);
            }
            centerCol.Add(footerRow);
            _rootContainer.Add(centerCol);

            // ---- COLUNA DIREITA: RETRATO CIRCULAR DO MERCADOR + INSPETOR AMPLO COM 3D MINIATURA E ATRIBUTOS ----
            var rightCol = new VisualElement();
            rightCol.name = "ShopRightColumn";
            rightCol.style.width = Length.Percent(26.5f);
            rightCol.style.minWidth = 286;
            rightCol.style.maxWidth = 374;
            rightCol.style.flexShrink = 0;
            rightCol.style.minHeight = 0;
            rightCol.style.flexDirection = FlexDirection.Column;
            rightCol.style.alignItems = Align.Stretch;
            rightCol.style.paddingTop = 22;
            rightCol.style.paddingRight = 10;

            // Retrato circular ornamentado no topo da coluna direita (abaixo da filigrana da borda superior direita)
            var portraitWrap = new VisualElement();
            portraitWrap.style.flexShrink = 0;
            portraitWrap.style.alignItems = Align.Center;
            portraitWrap.style.marginTop = 4;
            portraitWrap.style.marginBottom = 8;
            portraitWrap.Add(BuildOrnateCircularPortrait());
            rightCol.Add(portraitWrap);

            // Caixa do Inspetor de Item ocupando TODO o espaço livre da coluna direita (3D Miniatura + Atributos + Descrição)
            var inspectorWrap = new VisualElement { name = "ShopInspectorBox" };
            _inspectorWrap = inspectorWrap;
            _inspectorBox = inspectorWrap;
            inspectorWrap.style.width = Length.Percent(100);
            inspectorWrap.style.flexDirection = FlexDirection.Column;
            inspectorWrap.style.flexGrow = 1;
            inspectorWrap.style.flexShrink = 1;
            inspectorWrap.style.minHeight = 0;
            inspectorWrap.style.paddingLeft = 12;
            inspectorWrap.style.paddingRight = 12;
            inspectorWrap.style.paddingTop = 10;
            inspectorWrap.style.paddingBottom = 10;
            inspectorWrap.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.96f);
            inspectorWrap.style.overflow = Overflow.Hidden;
            SetBorder(inspectorWrap, 1.8f, _theme.BronzeBorder);
            SetRadius(inspectorWrap, 7f);

            var inspectorScroll = new ScrollView(ScrollViewMode.Vertical) { name = "ShopInspectorScroll" };
            inspectorScroll.style.flexGrow = 1;
            inspectorScroll.style.flexShrink = 1;
            inspectorScroll.style.minHeight = 0;
            inspectorScroll.style.minWidth = 0;
            inspectorScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            inspectorScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            inspectorScroll.contentContainer.style.width = Length.Percent(100);
            inspectorScroll.contentContainer.style.minWidth = 0;
            inspectorScroll.contentContainer.style.paddingRight = 6;
            _inspectorContent = new VisualElement { name = "ShopInspectorContent" };
            _inspectorContent.style.width = Length.Percent(100);
            _inspectorContent.style.minWidth = 0;
            _inspectorContent.style.flexDirection = FlexDirection.Column;
            _inspectorContent.style.flexShrink = 0;
            inspectorScroll.Add(_inspectorContent);
            inspectorWrap.Add(inspectorScroll);

            inspectorWrap.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float w = evt.newRect.width;
                float h = evt.newRect.height;
                if (w < 40f || h < 40f) return;
                if (Mathf.Abs(w - _inspectorLastWidth) > 6f || Mathf.Abs(h - _inspectorLastHeight) > 6f)
                {
                    _inspectorLastWidth = w;
                    _inspectorLastHeight = h;
                    _inspectorShownKey = null;
                    RefreshInspector(_inspectedRow);
                }
            });

            rightCol.Add(inspectorWrap);

            _rootContainer.Add(rightCol);

            if (useSlicedPerimeter)
            {
                var perimOverlay = new VisualElement { name = "ShopPerimeterFrameOverlay", pickingMode = PickingMode.Ignore };
                StretchFill(perimOverlay);
                perimOverlay.style.backgroundImage = new StyleBackground(perimTex);
                perimOverlay.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                perimOverlay.style.unitySliceLeft = _theme.PerimeterSliceLeft;
                perimOverlay.style.unitySliceRight = _theme.PerimeterSliceRight;
                perimOverlay.style.unitySliceTop = _theme.PerimeterSliceTop;
                perimOverlay.style.unitySliceBottom = _theme.PerimeterSliceBottom;
                perimOverlay.style.unitySliceScale = _theme.PerimeterSliceScale;
                _rootContainer.Add(perimOverlay);
            }

            _host.Add(_rootContainer);
        }

        // =========================================================================
        // 2. COLUNA ESQUERDA — MEDALHÕES + BANNERS PONTIAGUDOS (ARTES FLOW)
        // =========================================================================
        private void RebuildLeftMedallions()
        {
            var host = _leftMedallionsHost ?? _leftColumn;
            if (host == null) return;
            host.Clear();
            _buyMedallionEl = null;
            _sellMedallionEl = null;
            _buyBackMedallionEl = null;

            var shop = ResolveShop();
            bool hasMarkup = shop != null && shop.BuyMarkupMultiplier > 1.001f;
            int rawMarkupPct = shop != null ? Mathf.RoundToInt((shop.BuyMarkupMultiplier - 1f) * 100f) : 0;
            int discountPct = shop != null ? shop.AffinityDiscountPercent : 0;

            string buyBadge;
            if (hasMarkup)
            {
                int netMarkup = Math.Max(0, rawMarkupPct - discountPct);
                buyBadge = netMarkup > 0 ? $"[+{netMarkup}%]" : "[0%]";
            }
            else if (discountPct < 0)
            {
                int surchargePct = shop != null && shop.AffinitySurchargePercent > 0
                    ? shop.AffinitySurchargePercent
                    : -discountPct;
                buyBadge = $"[+{surchargePct}%]";
            }
            else
            {
                buyBadge = discountPct > 0 ? $"[-{discountPct}%]" : ShopText.ZeroInterestBadge;
            }

            _buyMedallionEl = BuildMedallionBannerButton(
                title: ShopText.BuyTitle,
                subBadge: buyBadge,
                iconResourcePath: _theme.BuyMedallionIconPath,
                isCloseKeycap: false,
                isActive: _activeMode == ShopModeTab.Buy,
                compactHeight: _theme.ShowBuyBackTab,
                onClick: () => SetMode(ShopModeTab.Buy));
            _buyMedallionEl.name = "ShopMedallionBuy";
            host.Add(_buyMedallionEl);

            _sellMedallionEl = BuildMedallionBannerButton(
                title: ShopText.SellTitle,
                subBadge: "[25%]",
                iconResourcePath: _theme.SellMedallionIconPath,
                isCloseKeycap: false,
                isActive: _activeMode == ShopModeTab.Sell,
                compactHeight: _theme.ShowBuyBackTab,
                onClick: () => SetMode(ShopModeTab.Sell));
            _sellMedallionEl.name = "ShopMedallionSell";
            host.Add(_sellMedallionEl);

            if (_theme.ShowBuyBackTab)
            {
                int bbCount = shop?.BuybackItems != null ? shop.BuybackItems.Count : 0;
                _buyBackMedallionEl = BuildMedallionBannerButton(
                    title: ShopText.BuyBackTitle,
                    subBadge: bbCount > 0 ? $"[+5% · {bbCount}]" : "[+5%]",
                    iconResourcePath: _theme.BuyBackMedallionIconPath,
                    isCloseKeycap: false,
                    isActive: _activeMode == ShopModeTab.BuyBack,
                    compactHeight: true,
                    onClick: () => SetMode(ShopModeTab.BuyBack));
                _buyBackMedallionEl.name = "ShopMedallionBuyBack";
                host.Add(_buyBackMedallionEl);
            }

            host.Add(BuildMedallionBannerButton(
                title: _theme.ShowBackToHubLabel ? ShopText.BackTitle : ShopText.CloseTitle,
                subBadge: "ESC",
                iconResourcePath: _theme.CloseMedallionIconPath,
                isCloseKeycap: true,
                isActive: false,
                compactHeight: _theme.ShowBuyBackTab,
                onClick: () => _onCloseOrBack?.Invoke()));
        }

        private VisualElement BuildMedallionBannerButton(
            string title,
            string subBadge,
            string iconResourcePath,
            bool isCloseKeycap,
            bool isActive,
            bool compactHeight,
            Action onClick)
        {
            float totalH = compactHeight ? 78f : 86f;
            float medallionSize = compactHeight ? 68f : 74f;

            var btn = new VisualElement();
            btn.style.height = totalH;
            btn.style.flexShrink = 0;
            btn.style.marginBottom = compactHeight ? 6 : 8;
            btn.style.position = Position.Relative;
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;

            // 1. Banner Pontiagudo à direita (arte real shop_tab_banner_active / inactive)
            var bannerWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            bannerWrap.style.position = Position.Absolute;
            bannerWrap.style.left = medallionSize * 0.46f;
            bannerWrap.style.right = 0;
            bannerWrap.style.top = compactHeight ? 4 : 6;
            bannerWrap.style.bottom = compactHeight ? 4 : 6;

            var bannerTex = LoadTex(isActive ? _theme.TabBannerActivePath : _theme.TabBannerInactivePath);
            if (bannerTex != null && _theme.TabBannerSliceScale > 0f)
            {
                bannerWrap.style.backgroundImage = new StyleBackground(bannerTex);
                bannerWrap.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                bannerWrap.style.unitySliceLeft = _theme.TabBannerSliceLeft;
                bannerWrap.style.unitySliceRight = _theme.TabBannerSliceRight;
                bannerWrap.style.unitySliceTop = _theme.TabBannerSliceTop;
                bannerWrap.style.unitySliceBottom = _theme.TabBannerSliceBottom;
                bannerWrap.style.unitySliceScale = _theme.TabBannerSliceScale;
            }
            else if (bannerTex != null)
            {
                var bannerImg = new Image { image = bannerTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(bannerImg);
                bannerWrap.Add(bannerImg);
            }
            else
            {
                bannerWrap.style.backgroundColor = isActive
                    ? new Color(0.05f, 0.05f, 0.05f, 0.94f)
                    : new Color(0.032f, 0.032f, 0.032f, 0.94f);
                SetBorder(bannerWrap, 1.8f, isActive ? _theme.AccentCyan : _theme.BronzeBorder);
                SetRadius(bannerWrap, 8f);
            }
            btn.Add(bannerWrap);

            // 2. Medalhão Circular sobreposto à esquerda (fundo escuro + ícone + anel oficial por cima)
            var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
            medallion.style.width = medallionSize;
            medallion.style.height = medallionSize;
            medallion.style.flexShrink = 0;
            medallion.style.alignItems = Align.Center;
            medallion.style.justifyContent = Justify.Center;
            medallion.style.position = Position.Relative;

            var innerDisk = new VisualElement { pickingMode = PickingMode.Ignore };
            float diskSize = medallionSize * 0.78f;
            innerDisk.style.width = diskSize;
            innerDisk.style.height = diskSize;
            innerDisk.style.overflow = Overflow.Hidden;
            innerDisk.style.backgroundColor = isActive
                ? new Color(0.03f, 0.03f, 0.03f, 0.96f)
                : new Color(0f, 0f, 0f, 0.96f);
            innerDisk.style.alignItems = Align.Center;
            innerDisk.style.justifyContent = Justify.Center;
            SetRadius(innerDisk, diskSize * 0.5f);

            var iconTex = LoadTex(iconResourcePath);
            if (iconTex != null)
            {
                var iconImg = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                float iconScale = iconResourcePath != null && (iconResourcePath.Contains("sell_pouch") || iconResourcePath.Contains("shop_sell") || iconResourcePath.Contains("buyback")) ? 0.92f : 0.78f;
                iconImg.style.width = diskSize * iconScale;
                iconImg.style.height = diskSize * iconScale;
                innerDisk.Add(iconImg);
            }
            medallion.Add(innerDisk);

            var ringTex = LoadTex(isActive ? _theme.MedallionRingActivePath : _theme.MedallionRingInactivePath);
            Image ringImg = null;
            if (ringTex != null)
            {
                ringImg = new Image { image = ringTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                StretchFill(ringImg);
                medallion.Add(ringImg);
            }
            else
            {
                SetBorder(innerDisk, 3f, isActive ? _theme.AccentCyan : _theme.BronzeBorder);
            }
            btn.Add(medallion);

            // 3. Textos grandes centralizados preenchendo todo o espaço útil do banner
            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.alignItems = Align.Center;
            textCol.style.justifyContent = Justify.Center;
            textCol.style.paddingLeft = 2;
            textCol.style.paddingRight = 14;
            textCol.style.overflow = Overflow.Hidden;

            int titleLen = string.IsNullOrEmpty(title) ? 0 : title.Length;
            float titleSize = titleLen >= 11
                ? 12f
                : (titleLen >= 9
                    ? (compactHeight ? 13.5f : 14.5f)
                    : (titleLen >= 7 ? (compactHeight ? 15.5f : 17f) : (compactHeight ? 18.5f : 20f)));
            var titleLbl = ShopUi.MakeLabel(title, titleSize, Color.white, true, TextAnchor.MiddleCenter);
            titleLbl.pickingMode = PickingMode.Ignore;
            titleLbl.style.fontSize = titleSize;
            titleLbl.style.letterSpacing = 0.6f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = isActive ? new Color(1.00f, 0.96f, 0.84f) : new Color(0.93f, 0.87f, 0.72f);
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.whiteSpace = WhiteSpace.NoWrap;
            titleLbl.style.overflow = Overflow.Hidden;
            titleLbl.style.textOverflow = TextOverflow.Ellipsis;
            titleLbl.style.flexShrink = 1;
            titleLbl.style.minWidth = 0;
            titleLbl.style.maxWidth = Length.Percent(100);
            titleLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1.5f),
                blurRadius = 4f,
                color = new Color(0f, 0f, 0f, 0.92f)
            };
            textCol.Add(titleLbl);

            if (isCloseKeycap)
            {
                var keycap = new VisualElement { pickingMode = PickingMode.Ignore };
                keycap.style.marginTop = 3;
                keycap.style.width = 56;
                keycap.style.height = 25;
                keycap.style.alignItems = Align.Center;
                keycap.style.justifyContent = Justify.Center;
                ApplyStretchedBackdrop(keycap, _theme.SquareButtonFramePath, new Color(0.18f, 0.17f, 0.15f, 0.95f), _theme.BronzeBorder);

                var escLbl = ShopUi.MakeLabel(subBadge, 13.5f, Color.white, true, TextAnchor.MiddleCenter);
                escLbl.pickingMode = PickingMode.Ignore;
                escLbl.style.fontSize = 13.5f;
                escLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                escLbl.style.color = new Color(0.95f, 0.91f, 0.80f);
                keycap.Add(escLbl);
                textCol.Add(keycap);
            }
            else
            {
                int subLen = string.IsNullOrEmpty(subBadge) ? 0 : subBadge.Length;
                float subSize = subLen >= 10 ? 11.5f : (compactHeight ? 13.5f : 14.5f);
                var subLbl = ShopUi.MakeLabel(subBadge, subSize, Color.white, true, TextAnchor.MiddleCenter);
                subLbl.pickingMode = PickingMode.Ignore;
                subLbl.style.marginTop = 2;
                subLbl.style.fontSize = subSize;
                subLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                subLbl.style.color = isActive ? new Color(0.98f, 0.92f, 0.74f) : new Color(0.88f, 0.80f, 0.62f);
                subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                subLbl.style.whiteSpace = WhiteSpace.NoWrap;
                subLbl.style.overflow = Overflow.Hidden;
                subLbl.style.textOverflow = TextOverflow.Ellipsis;
                subLbl.style.flexShrink = 1;
                subLbl.style.minWidth = 0;
                subLbl.style.maxWidth = Length.Percent(100);
                textCol.Add(subLbl);
            }

            btn.Add(textCol);

            btn.RegisterCallback<ClickEvent>(_ => onClick?.Invoke());

            return btn;
        }

        // =========================================================================
        // 3. ABAS DE CATEGORIA + ORDENAÇÃO + LISTA DE CARDS COM ARTES FLOW
        // =========================================================================
        private void RebuildCategoryTabs()
        {
            if (_categoryTabsRow == null) return;
            _categoryTabsRow.Clear();

            AddCategoryTab(ShopCategoryFilter.All);
            AddCategoryTab(ShopCategoryFilter.Consumables);
            AddCategoryTab(ShopCategoryFilter.Materials);
            AddCategoryTab(ShopCategoryFilter.Equipment);
            AddCategoryTab(ShopCategoryFilter.Other);
        }

        private void AddCategoryTab(ShopCategoryFilter filter)
        {
            bool active = _activeCategory == filter;
            Color idleText = new Color(0.76f, 0.74f, 0.70f);
            Color activeText = new Color(0.08f, 0.05f, 0.01f, 1f); // texto escuro de alto contraste sobre o destaque dourado!

            var tab = new VisualElement();
            tab.AddToClassList(CosmicThemeApplier.SkipClass); // impede o tema de pintar fundo amarelo sobre texto claro
            tab.style.flexGrow = 1;
            tab.style.flexBasis = 0;
            tab.style.minWidth = 0;
            tab.style.paddingLeft = 4;
            tab.style.paddingRight = 4;
            tab.style.overflow = Overflow.Hidden;
            tab.style.alignItems = Align.Center;
            tab.style.justifyContent = Justify.Center;
            tab.style.position = Position.Relative;
            tab.style.backgroundColor = active ? new Color(0.95f, 0.78f, 0.34f, 0.96f) : Color.clear;

            string tabText = ShopText.CategoryLabel(filter);
            float tabFontSize = tabText.Length >= 13 ? 11.5f : (tabText.Length >= 11 ? 12.5f : 13.5f);
            var lbl = ShopUi.MakeLabel(tabText, tabFontSize, active ? activeText : idleText, active, TextAnchor.MiddleCenter);
            lbl.AddToClassList(CosmicThemeApplier.SkipClass);
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.overflow = Overflow.Hidden;
            lbl.style.textOverflow = TextOverflow.Ellipsis;
            lbl.style.flexShrink = 1;
            lbl.style.minWidth = 0;
            lbl.style.maxWidth = Length.Percent(100);
            tab.Add(lbl);

            var underline = new VisualElement { pickingMode = PickingMode.Ignore };
            underline.AddToClassList(CosmicThemeApplier.SkipClass);
            underline.style.position = Position.Absolute;
            underline.style.left = 8; underline.style.right = 8; underline.style.bottom = 0;
            underline.style.height = active ? 3f : 0f;
            underline.style.backgroundColor = active ? new Color(0.14f, 0.09f, 0.02f, 0.85f) : _theme.AccentGold;
            tab.Add(underline);

            tab.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (active) return;
                tab.style.backgroundColor = new Color(1f, 1f, 1f, 0.05f);
                lbl.style.color = ShopUi.TextMain;
                underline.style.height = 2f;
                underline.style.backgroundColor = ShopUi.WithAlpha(_theme.AccentGold, 0.5f);
            });
            tab.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (active) return;
                tab.style.backgroundColor = Color.clear;
                lbl.style.color = idleText;
                underline.style.height = 0f;
            });
            tab.RegisterCallback<ClickEvent>(_ =>
            {
                _activeCategory = filter;
                _resetScrollNext = true;
                RebuildCategoryTabs();
                RebuildItemList();
                RefreshInspector(_inspectedRow);
                OnCategoryChanged?.Invoke(_activeCategory);
            });
            _categoryTabsRow.Add(tab);
        }

        private void UpdateSortButtonText()
        {
            if (_sortChip == null) return;
            _sortChip.SetText(ShopText.SortLabel(_sortMode));
        }

        private void OnListViewportChanged()
        {
            if (_listScroll == null) return;
            float vh = _listScroll.contentViewport.layout.height;
            if (float.IsNaN(vh) || vh <= 1f) return;
            float h = ShopLayoutMath.ComputeCardHeight(vh);
            if (Mathf.Abs(h - _cardHeight) < 2f) return;
            _cardHeight = h;
            float icon = ShopLayoutMath.ComputeIconSize(h);
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                if (c.Root != null) c.Root.style.height = h;
                if (c.IconBox != null)
                {
                    c.IconBox.style.width = icon;
                    c.IconBox.style.height = icon;
                }
            }
        }

        private void RebuildItemList()
        {
            if (_listScroll == null) return;
            float keepY = _resetScrollNext ? 0f : _listScroll.scrollOffset.y;
            _resetScrollNext = false;
            _listScroll.Clear();
            _visibleRows.Clear();
            _cards.Clear();
            _focusedQtyField = null;

            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            var inv = session?.Inventory;

            if (shop is KoorDwarfMerchantSystem dwarf && session?.Clock != null)
            {
                dwarf.EnsureCuratedStockForCosmicDay(session.Clock.CosmicCycleDay);
                if (_rotationPillLabel != null)
                {
                    _rotationPillLabel.style.display = DisplayStyle.Flex;
                    ShopUi.SetText(_rotationPillLabel,
                        $"{session.Clock.FormatCosmicDateAndTimeCompact()} · Rotação 24h em {session.Clock.HoursUntilNext24hRotation}h · Limite 1×/item");
                }
            }
            else if (_rotationPillLabel != null)
            {
                _rotationPillLabel.style.display = DisplayStyle.None;
            }

            var built = UniversalShopLogic.BuildRows(shop, inv, _activeMode, _activeCategory, _sortMode, _searchQuery);
            _visibleRows.AddRange(built);

            if (_visibleRows.Count == 0)
            {
                _inspectedRow = null;
                var emptyBox = new VisualElement();
                emptyBox.style.paddingTop = 48;
                emptyBox.style.paddingLeft = 16;
                emptyBox.style.paddingRight = 16;
                emptyBox.style.alignItems = Align.Center;
                var emptyLbl = ShopUi.MakeLabel(ShopText.EmptyList(_activeMode), 14f, new Color(0.76f, 0.73f, 0.68f), false, TextAnchor.MiddleCenter);
                emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                emptyLbl.style.minWidth = 0;
                emptyBox.Add(emptyLbl);
                _listScroll.Add(emptyBox);
                return;
            }

            UniversalShopRowModel resolvedSelected = null;
            for (int i = 0; i < _visibleRows.Count; i++)
            {
                if (string.Equals(GetRowKey(_visibleRows[i]), _selectedRowKey, StringComparison.OrdinalIgnoreCase))
                {
                    resolvedSelected = _visibleRows[i];
                    break;
                }
            }
            if (resolvedSelected == null)
            {
                resolvedSelected = _visibleRows[0];
                _selectedRowKey = GetRowKey(resolvedSelected);
            }
            _inspectedRow = resolvedSelected;

            for (int i = 0; i < _visibleRows.Count; i++)
                _listScroll.Add(BuildShopItemCard(_visibleRows[i], inv, shop));

            if (keepY > 0.5f)
            {
                float y = keepY;
                _listScroll.schedule.Execute(() => _listScroll.scrollOffset = new Vector2(0f, y)).ExecuteLater(1);
            }
        }

        /// <summary>Referências vivas de um card para atualizar quantidade/total/estado sem reconstruir a lista.</summary>
        private sealed class CardRefs
        {
            public string Key;
            public UniversalShopRowModel Row;
            public int Quantity;
            public int QtyBeforeEdit;
            public bool Hover;
            public bool QtyHover;
            public bool QtyFocused;
            public Color RarityBorder;
            public VisualElement Root;
            public VisualElement IconBox;
            public VisualElement QtyBox;
            public TextField QtyField;
            public Label TotalCaption;
            public Label TotalValue;
            public Label PriceValue;
            public ShopActionButton Action;
            public ShopGlyphButton Minus;
            public ShopGlyphButton Plus;
            public ShopChip Max;
        }

        private VisualElement BuildShopItemCard(UniversalShopRowModel row, InventorySystem inv, NpcMerchantShop shop)
        {
            string rowKey = GetRowKey(row);
            int maxAllowed = UniversalShopLogic.ComputeMaxActionQuantity(row, inv);
            int savedQty = _rowQuantities.TryGetValue(rowKey, out int sq) ? sq : 1;
            var c = new CardRefs
            {
                Key = rowKey,
                Row = row,
                Quantity = ShopLayoutMath.ClampQuantity(savedQty, maxAllowed),
                RarityBorder = GetRarityBorderColor(row.Rarity, row.Definition)
            };
            _rowQuantities[rowKey] = c.Quantity;
            bool isSelected = string.Equals(rowKey, _selectedRowKey, StringComparison.OrdinalIgnoreCase);
            bool outOfStock = row.Mode == ShopModeTab.Buy && row.MaxStock > 0 && row.AvailableQuantity <= 0;
            int owned = inv != null ? inv.GetCount(row.ItemId) : 0;
            float iconSize = ShopLayoutMath.ComputeIconSize(_cardHeight);

            var card = new VisualElement();
            c.Root = card;
            card.style.height = _cardHeight;
            card.style.flexShrink = 0;
            card.style.marginBottom = ShopLayoutMath.CardGap;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 14;
            card.style.paddingTop = ShopLayoutMath.CardPadding;
            card.style.paddingBottom = ShopLayoutMath.CardPadding;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.position = Position.Relative;
            card.style.overflow = Overflow.Hidden;
            SetRadius(card, 7f);

            // Faixa de raridade na lateral esquerda
            var accent = new VisualElement { pickingMode = PickingMode.Ignore };
            accent.style.position = Position.Absolute;
            accent.style.left = 0; accent.style.top = 0; accent.style.bottom = 0;
            accent.style.width = 5;
            accent.style.backgroundColor = c.RarityBorder;
            card.Add(accent);

            // 1. Arte do item ocupando todo o quadrado (sem disco/medalhão), com selo de comparação 3-tipos
            var compHero = ResolveComparisonHero();
            var iconBox = BuildShopItemIconElement(
                row.ItemId,
                row.Rarity,
                iconSize,
                hasBuiltInSlotFrame: false,
                highlightCyan: isSelected,
                compareDef: row.Definition,
                compareHero: compHero);
            iconBox.style.marginRight = 16;
            c.IconBox = iconBox;
            card.Add(iconBox);

            // 2. Nome + raridade + estoque + preço base
            var infoCol = new VisualElement();
            infoCol.style.flexGrow = 1;
            infoCol.style.flexShrink = 1;
            infoCol.style.minWidth = 0;
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.justifyContent = Justify.Center;
            infoCol.style.marginRight = 6;

            bool isHistoricalRow = row.Definition != null && row.Definition.IsHistorical;
            var nameLbl = ShopUi.MakeLabel(ShopText.Data(row.DisplayName), 18f,
                (!isHistoricalRow && row.Rarity == EquipmentRarityTier.Normal) ? ShopUi.TextMain : GetRarityColor(row.Rarity, row.Definition), true);
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.flexShrink = 1;
            nameLbl.style.minWidth = 0;
            infoCol.Add(nameLbl);

            var pillRow = new VisualElement();
            pillRow.style.flexDirection = FlexDirection.Row;
            pillRow.style.alignItems = Align.Center;
            pillRow.style.flexWrap = Wrap.Wrap;
            pillRow.style.marginTop = 4;
            pillRow.Add(BuildRarityPill(row.Rarity, row.Definition));
            if (row.Mode == ShopModeTab.Buy && owned > 0)
            {
                var ownedLbl = ShopUi.MakeLabel(ShopText.OwnedChip(owned), 11.5f, new Color(0.94f, 0.82f, 0.50f));
                ownedLbl.style.marginLeft = 8;
                pillRow.Add(ownedLbl);
            }
            infoCol.Add(pillRow);

            var stockLbl = ShopUi.MakeLabel(ShopText.StockLine(row.Mode, row.AvailableQuantity, row.MaxStock), 13.5f,
                outOfStock ? ShopUi.Danger : new Color(0.80f, 0.76f, 0.68f));
            stockLbl.style.whiteSpace = WhiteSpace.Normal;
            stockLbl.style.flexShrink = 1;
            stockLbl.style.minWidth = 0;
            stockLbl.style.marginTop = 8;
            infoCol.Add(stockLbl);

            if (row.Mode == ShopModeTab.Buy && row.MaxStock > 0)
            {
                var stockBar = ShopUi.MakeBar(120f, 5f, ShopLayoutMath.Ratio01(row.AvailableQuantity, row.MaxStock),
                    outOfStock ? ShopUi.Danger : ShopUi.Teal, new Color(0f, 0f, 0f, 1f));
                stockBar.style.marginTop = 3;
                infoCol.Add(stockBar);
            }

            var oldPriceRow = new VisualElement();
            oldPriceRow.style.flexDirection = FlexDirection.Row;
            oldPriceRow.style.alignItems = Align.Center;
            oldPriceRow.style.flexWrap = Wrap.Wrap;
            oldPriceRow.style.marginTop = 6;

            if (row.Mode == ShopModeTab.Buy && (row.HasPriceMarkup || row.HasPriceDiscount))
            {
                var preLbl = ShopUi.MakeLabel(ShopText.OldPriceCaption + " ", 13.5f, new Color(0.74f, 0.70f, 0.62f));
                oldPriceRow.Add(preLbl);
                oldPriceRow.Add(BuildStrikethroughPriceLabel(ShopText.Price(row.NormalBasePrice), row.HasPriceMarkup));
            }
            else
            {
                string baseText = row.Mode == ShopModeTab.Sell ? ShopText.SellBaseValue(row.NormalBasePrice)
                    : (row.Mode == ShopModeTab.BuyBack ? ShopText.SoldFor(row.NormalBasePrice) : ShopText.BasePrice(row.NormalBasePrice));
                var baseLbl = ShopUi.MakeLabel(baseText, 12.5f, new Color(0.70f, 0.67f, 0.60f));
                baseLbl.style.whiteSpace = WhiteSpace.Normal;
                baseLbl.style.minWidth = 0;
                oldPriceRow.Add(baseLbl);
            }
            infoCol.Add(oldPriceRow);
            card.Add(infoCol);

            // 3. Divisor vertical dourado
            card.Add(BuildVerticalDivider());

            // 4. Preço atual (destaque) + observação de markup
            var priceCol = new VisualElement();
            priceCol.style.width = 168;
            priceCol.style.minWidth = 168;
            priceCol.style.flexShrink = 0;
            priceCol.style.flexDirection = FlexDirection.Column;
            priceCol.style.justifyContent = Justify.Center;
            priceCol.style.marginLeft = 14;
            priceCol.style.marginRight = 14;

            var priceCapLbl = ShopUi.MakeLabel(ShopText.PriceCaption(row.Mode), 10.5f, new Color(0.78f, 0.74f, 0.66f), true);
            priceCapLbl.style.whiteSpace = WhiteSpace.Normal;
            priceCapLbl.style.minWidth = 0;
            priceCol.Add(priceCapLbl);

            var priceLine = new VisualElement();
            priceLine.style.flexDirection = FlexDirection.Row;
            priceLine.style.alignItems = Align.Center;
            priceLine.style.marginTop = 3;
            var coin = new ShopGlyph(ShopGlyphKind.Coin, 22f, ShopUi.Gold);
            coin.style.marginRight = 7;
            priceLine.Add(coin);
            string priceStr = ShopLayoutMath.FormatAmount(row.EffectiveUnitPrice, ShopText.IsPt);
            float priceFontSize = priceStr.Length >= 9 ? 17f : (priceStr.Length >= 7 ? 20f : (priceStr.Length >= 6 ? 23f : 28f));
            c.PriceValue = ShopUi.MakeLabel(priceStr, priceFontSize,
                row.Mode == ShopModeTab.Sell ? ShopUi.Jade : new Color(0.98f, 0.92f, 0.76f), true);
            c.PriceValue.style.flexShrink = 1;
            c.PriceValue.style.minWidth = 0;
            priceLine.Add(c.PriceValue);
            var unitLbl = ShopUi.MakeLabel(ShopText.SovShort, 12f, new Color(0.84f, 0.78f, 0.62f), true);
            unitLbl.style.marginLeft = 5;
            unitLbl.style.marginTop = 8;
            unitLbl.style.flexShrink = 0;
            priceLine.Add(unitLbl);
            priceCol.Add(priceLine);

            var noteLbl = ShopUi.MakeLabel(FormatPriceNote(row, shop), 11.5f,
                row.HasPriceDiscount ? _theme.AccentCyan : (row.HasPriceMarkup ? new Color(0.94f, 0.76f, 0.44f) : new Color(0.78f, 0.74f, 0.66f)));
            noteLbl.style.whiteSpace = WhiteSpace.Normal;
            noteLbl.style.flexShrink = 1;
            noteLbl.style.minWidth = 0;
            noteLbl.style.marginTop = 5;
            priceCol.Add(noteLbl);
            card.Add(priceCol);

            // 5. Controles: stepper [−] [digitar qtd] [+] [MÁX], total e botão de ação
            var controlsCol = new VisualElement();
            controlsCol.style.width = 206;
            controlsCol.style.flexShrink = 0;
            controlsCol.style.flexDirection = FlexDirection.Column;
            controlsCol.style.alignItems = Align.Stretch;
            controlsCol.style.justifyContent = Justify.Center;

            var stepperRow = new VisualElement();
            stepperRow.style.flexDirection = FlexDirection.Row;
            stepperRow.style.alignItems = Align.Center;
            stepperRow.style.height = 30;
            stepperRow.style.marginBottom = 8;

            c.Minus = new ShopGlyphButton(ShopGlyphKind.Minus, 30f);
            c.Minus.Clicked = () => ChangeQuantity(c, c.Quantity - 1);

            var qtyBox = new VisualElement { name = "ShopQtyBox" };
            qtyBox.style.flexGrow = 1;
            qtyBox.style.minWidth = 54;
            qtyBox.style.height = 30;
            qtyBox.style.marginLeft = 5;
            qtyBox.style.marginRight = 5;
            qtyBox.style.alignItems = Align.Center;
            qtyBox.style.justifyContent = Justify.Center;
            SetRadius(qtyBox, 5f);
            qtyBox.tooltip = ShopText.IsPt ? "Clique para digitar a quantidade" : "Click to type quantity";
            c.QtyBox = qtyBox;

            var qtyField = new TextField { name = "ShopQtyField", maxLength = 5 };
            qtyField.isDelayed = false;
            qtyField.textSelection.selectAllOnFocus = true;
            qtyField.textSelection.selectAllOnMouseUp = true;
            qtyField.style.width = Length.Percent(100);
            qtyField.style.height = 28;
            ShopUi.ZeroBox(qtyField);
            var qtyInput = qtyField.Q(TextField.textInputUssName);
            if (qtyInput != null)
            {
                qtyInput.style.backgroundColor = Color.clear;
                SetBorder(qtyInput, 0f, Color.clear);
                qtyInput.style.color = ShopUi.TextMain;
                qtyInput.style.fontSize = 15f;
                qtyInput.style.unityFontStyleAndWeight = FontStyle.Bold;
                qtyInput.style.unityTextAlign = TextAnchor.MiddleCenter;
                qtyInput.style.minHeight = 26;
                ShopUi.ZeroBox(qtyInput);
            }
            var qtyTextEl = qtyField.Q<TextElement>();
            if (qtyTextEl != null)
            {
                qtyTextEl.style.color = ShopUi.TextMain;
                qtyTextEl.style.fontSize = 15f;
                qtyTextEl.style.unityFontStyleAndWeight = FontStyle.Bold;
                qtyTextEl.style.unityTextAlign = TextAnchor.MiddleCenter;
                ShopUi.ZeroBox(qtyTextEl);
            }
            qtyField.SetValueWithoutNotify(ShopLayoutMath.FormatQuantity(c.Quantity));
            c.QtyField = qtyField;
            qtyBox.Add(qtyField);

            qtyBox.RegisterCallback<MouseEnterEvent>(_ => { c.QtyHover = true; ApplyQtyBoxVisual(c); });
            qtyBox.RegisterCallback<MouseLeaveEvent>(_ => { c.QtyHover = false; ApplyQtyBoxVisual(c); });
            qtyBox.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                if (!qtyField.enabledSelf) return;
                if (!string.Equals(_selectedRowKey, c.Key, StringComparison.OrdinalIgnoreCase))
                    SelectRow(c.Row);
                if (!c.QtyFocused)
                    qtyField.Focus();
            });

            qtyField.RegisterCallback<FocusInEvent>(_ =>
            {
                c.QtyFocused = true;
                c.QtyBeforeEdit = c.Quantity;
                _focusedQtyField = qtyField;
                if (!string.Equals(_selectedRowKey, c.Key, StringComparison.OrdinalIgnoreCase))
                    SelectRow(c.Row);
                qtyField.SetValueWithoutNotify(c.Quantity.ToString());
                qtyField.textSelection.SelectAll();
                ApplyQtyBoxVisual(c);
            });

            qtyField.RegisterValueChangedCallback(evt =>
            {
                string raw = evt.newValue ?? string.Empty;
                string digits = SanitizeDigitsOnly(raw);
                if (digits != raw)
                    qtyField.SetValueWithoutNotify(digits);
                if (string.IsNullOrEmpty(digits))
                    return;

                int parsed = int.TryParse(digits, out int val) ? val : int.MaxValue;
                if (parsed <= 0)
                    return;

                var liveInv = _sessionProvider?.Invoke()?.Inventory;
                int cap = UniversalShopLogic.ComputeMaxActionQuantity(c.Row, liveInv);
                int clamped = ShopLayoutMath.ClampQuantity(parsed, cap);
                c.Quantity = clamped;
                _rowQuantities[c.Key] = clamped;
                if (parsed > cap)
                    qtyField.SetValueWithoutNotify(clamped.ToString());
                UpdateCardDynamic(c, syncQtyFieldText: false);
            });

            qtyField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    CommitQtyEdit(c);
                    qtyField.Blur();
                    evt.StopPropagation();
                }
                else if (evt.keyCode == KeyCode.Escape)
                {
                    c.Quantity = c.QtyBeforeEdit;
                    _rowQuantities[c.Key] = c.Quantity;
                    c.QtyFocused = false;
                    if (_focusedQtyField == qtyField) _focusedQtyField = null;
                    UpdateCardDynamic(c, syncQtyFieldText: true);
                    qtyField.Blur();
                    evt.StopPropagation();
                }
                else if (evt.keyCode == KeyCode.UpArrow || evt.keyCode == KeyCode.DownArrow)
                {
                    int delta = (evt.keyCode == KeyCode.UpArrow ? 1 : -1) * (evt.shiftKey ? 10 : 1);
                    ChangeQuantity(c, c.Quantity + delta);
                    qtyField.SetValueWithoutNotify(c.Quantity.ToString());
                    qtyField.textSelection.SelectAll();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);

            qtyField.RegisterCallback<FocusOutEvent>(_ =>
            {
                c.QtyFocused = false;
                if (_focusedQtyField == qtyField) _focusedQtyField = null;
                CommitQtyEdit(c);
            });

            c.Plus = new ShopGlyphButton(ShopGlyphKind.Plus, 30f);
            c.Plus.Clicked = () => ChangeQuantity(c, c.Quantity + 1);

            c.Max = new ShopChip(ShopText.MaxChip, 30f, 52f);
            c.Max.style.marginLeft = 6;
            c.Max.Clicked = () => ChangeQuantity(c, int.MaxValue);

            stepperRow.Add(c.Minus);
            stepperRow.Add(qtyBox);
            stepperRow.Add(c.Plus);
            stepperRow.Add(c.Max);
            controlsCol.Add(stepperRow);

            var totalRow = new VisualElement();
            totalRow.style.flexDirection = FlexDirection.Row;
            totalRow.style.justifyContent = Justify.SpaceBetween;
            totalRow.style.alignItems = Align.Center;
            totalRow.style.height = 18;
            totalRow.style.marginBottom = 6;
            c.TotalCaption = ShopUi.MakeLabel(string.Empty, 12f, new Color(0.74f, 0.72f, 0.66f));
            c.TotalCaption.style.flexShrink = 1;
            c.TotalCaption.style.minWidth = 0;
            c.TotalCaption.style.whiteSpace = WhiteSpace.NoWrap;
            c.TotalCaption.style.overflow = Overflow.Hidden;
            c.TotalCaption.style.textOverflow = TextOverflow.Ellipsis;
            c.TotalCaption.style.marginRight = 4;
            c.TotalValue = ShopUi.MakeLabel(string.Empty, 13.5f, ShopUi.Gold, true, TextAnchor.MiddleRight);
            c.TotalValue.style.flexShrink = 0;
            totalRow.Add(c.TotalCaption);
            totalRow.Add(c.TotalValue);
            controlsCol.Add(totalRow);

            var look = row.Mode == ShopModeTab.Sell ? ShopActionLook.Sell : ShopActionLook.Buy;
            c.Action = new ShopActionButton(look, ShopText.ActionVerb(row.Mode), 46f, 15f, true);
            c.Action.style.width = Length.Percent(100);
            c.Action.SetMaxWidthHint(206f);
            c.Action.Clicked = () =>
            {
                if (c.QtyFocused)
                    CommitQtyEdit(c);
                _selectedRowKey = c.Key;
                ExecuteRowAction(c.Row, c.Quantity);
            };
            controlsCol.Add(c.Action);
            card.Add(controlsCol);

            _cards.Add(c);
            UpdateCardDynamic(c);
            ApplyCardVisual(c);

            card.RegisterCallback<MouseEnterEvent>(_ =>
            {
                c.Hover = true;
                ApplyCardVisual(c);
                RefreshInspector(row);
            });
            card.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                c.Hover = false;
                ApplyCardVisual(c);
                RefreshInspector(_inspectedRow);
            });
            card.RegisterCallback<ClickEvent>(_ =>
            {
                if (!string.Equals(_selectedRowKey, c.Key, StringComparison.OrdinalIgnoreCase))
                    SelectRow(c.Row);
                else
                    OnRowSelected?.Invoke(c.Row);
            });

            return card;
        }

        private static string SanitizeDigitsOnly(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var chars = new char[input.Length];
            int count = 0;
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                if (ch >= '0' && ch <= '9')
                    chars[count++] = ch;
            }
            return count == input.Length ? input : new string(chars, 0, count);
        }

        private void CommitQtyEdit(CardRefs c)
        {
            if (c == null) return;
            string digits = SanitizeDigitsOnly(c.QtyField != null ? c.QtyField.value : string.Empty);
            int desired = string.IsNullOrEmpty(digits)
                ? 1
                : (int.TryParse(digits, out int parsed) ? parsed : int.MaxValue);
            var inv = _sessionProvider?.Invoke()?.Inventory;
            int cap = UniversalShopLogic.ComputeMaxActionQuantity(c.Row, inv);
            c.Quantity = ShopLayoutMath.ClampQuantity(desired, cap);
            _rowQuantities[c.Key] = c.Quantity;
            UpdateCardDynamic(c, syncQtyFieldText: true);
        }

        private void ApplyQtyBoxVisual(CardRefs c)
        {
            if (c?.QtyBox == null) return;
            bool enabled = c.QtyField != null && c.QtyField.enabledSelf;
            if (!enabled)
            {
                c.QtyBox.style.backgroundColor = new Color(0f, 0f, 0f, 0.65f);
                SetBorder(c.QtyBox, 1f, new Color(0.44f, 0.40f, 0.34f, 0.30f));
                return;
            }
            if (c.QtyFocused)
            {
                c.QtyBox.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 1.0f);
                SetBorder(c.QtyBox, 1.8f, ShopUi.Gold);
            }
            else if (c.QtyHover)
            {
                c.QtyBox.style.backgroundColor = new Color(0.058f, 0.058f, 0.058f, 0.98f);
                SetBorder(c.QtyBox, 1.4f, _theme.AccentCyan);
            }
            else
            {
                c.QtyBox.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
                SetBorder(c.QtyBox, 1.2f, new Color(0.72f, 0.59f, 0.34f, 0.54f));
            }
        }

        private void ChangeQuantity(CardRefs c, int desired)
        {
            var inv = _sessionProvider?.Invoke()?.Inventory;
            int cap = UniversalShopLogic.ComputeMaxActionQuantity(c.Row, inv);
            c.Quantity = ShopLayoutMath.ClampQuantity(desired, cap);
            _rowQuantities[c.Key] = c.Quantity;
            if (!string.Equals(_selectedRowKey, c.Key, StringComparison.OrdinalIgnoreCase))
                SelectRow(c.Row);
            UpdateCardDynamic(c, syncQtyFieldText: true);
        }

        private void SelectRow(UniversalShopRowModel row)
        {
            _selectedRowKey = GetRowKey(row);
            _inspectedRow = row;
            for (int i = 0; i < _cards.Count; i++)
                ApplyCardVisual(_cards[i]);
            RefreshInspector(row);
            OnRowSelected?.Invoke(row);
        }

        /// <summary>Atualiza quantidade, total, estado (pronto / sem saldo / esgotado) e steppers de um card.</summary>
        private void UpdateCardDynamic(CardRefs c, bool syncQtyFieldText = true)
        {
            var inv = _sessionProvider?.Invoke()?.Inventory;
            var row = c.Row;
            int gold = inv != null ? inv.Gold : 0;
            int cap = UniversalShopLogic.ComputeMaxActionQuantity(row, inv);
            c.Quantity = ShopLayoutMath.ClampQuantity(c.Quantity, cap);

            var state = ShopLayoutMath.ResolveActionState(row.Mode, gold, row.EffectiveUnitPrice, c.Quantity, row.AvailableQuantity, row.MaxStock);
            int total = ShopLayoutMath.ComputeTotalPrice(row.EffectiveUnitPrice, c.Quantity);
            bool sell = row.Mode == ShopModeTab.Sell;

            if (syncQtyFieldText && c.QtyField != null)
                c.QtyField.SetValueWithoutNotify(ShopLayoutMath.FormatQuantity(c.Quantity));
            ShopUi.SetText(c.TotalCaption, ShopText.TotalCaption(row.Mode) + ":");
            ShopUi.SetText(c.TotalValue, (sell ? "+" : string.Empty) + ShopText.Price(total));
            c.TotalValue.style.color = state == ShopActionState.CannotAfford ? ShopUi.Danger : (sell ? ShopUi.Jade : ShopUi.Gold);
            c.PriceValue.style.color = state == ShopActionState.CannotAfford ? ShopUi.Danger
                : (sell ? ShopUi.Jade : new Color(0.98f, 0.92f, 0.76f));

            c.Action.SetText(state == ShopActionState.SoldOut ? ShopText.SoldOut : ShopText.ActionVerb(row.Mode));
            c.Action.Interactive = ShopLayoutMath.IsActionEnabled(state);

            bool stepperOn = state != ShopActionState.SoldOut && state != ShopActionState.Empty;
            c.Minus.Interactive = stepperOn && c.Quantity > 1;
            c.Plus.Interactive = stepperOn && c.Quantity < cap;
            c.Max.Interactive = c.Plus.Interactive;
            if (c.QtyField != null)
                c.QtyField.SetEnabled(stepperOn);
            ApplyQtyBoxVisual(c);
        }

        private void ApplyCardVisual(CardRefs c)
        {
            bool sel = string.Equals(c.Key, _selectedRowKey, StringComparison.OrdinalIgnoreCase);
            c.Root.style.backgroundColor = sel
                ? new Color(0.068f, 0.068f, 0.068f, 0.96f)
                : (c.Hover ? new Color(0.058f, 0.058f, 0.058f, 0.97f) : new Color(0.024f, 0.024f, 0.024f, 0.95f));
            SetBorder(c.Root, sel ? 2.2f : 1.4f,
                sel ? _theme.AccentCyan : (c.Hover ? ShopUi.WithAlpha(_theme.AccentGold, 0.75f) : _theme.BronzeBorder));
            if (c.IconBox != null)
                SetBorder(c.IconBox, sel ? 2.4f : 2f, sel ? _theme.AccentCyan : c.RarityBorder);
        }

        private VisualElement BuildVerticalDivider()
        {
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.style.width = 1;
            divider.style.alignSelf = Align.Stretch;
            divider.style.marginTop = 6;
            divider.style.marginBottom = 6;
            divider.style.backgroundColor = new Color(0.72f, 0.60f, 0.38f, 0.40f);
            return divider;
        }

        private VisualElement BuildRarityPill(EquipmentRarityTier rarity)
        {
            return BuildRarityPill(rarity, null);
        }

        private VisualElement BuildRarityPill(EquipmentRarityTier rarity, ItemDefinition def)
        {
            bool isHistorical = def != null && def.IsHistorical;
            bool isBoss = !isHistorical && (rarity == EquipmentRarityTier.BossUnique || (def != null && BossUniqueItemRules.IsBossExclusive(def)));
            EquipmentRarityTier effectiveTier = isBoss ? EquipmentRarityTier.BossUnique : rarity;
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.style.alignSelf = Align.FlexStart;
            pill.style.paddingLeft = 8; pill.style.paddingRight = 8;
            pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
            pill.style.backgroundColor = isBoss
                ? new Color(BossUniqueItemRules.BgR, BossUniqueItemRules.BgG, BossUniqueItemRules.BgB, 0.96f)
                : new Color(0.032f, 0.032f, 0.032f, 0.95f);
            SetBorder(pill, (isBoss || isHistorical) ? 1.3f : 1f, GetRarityBorderColor(effectiveTier, def));
            SetRadius(pill, 4f);
            string label = isHistorical
                ? "◆ " + HistoricalItemRules.TierLabel(LocalizationCatalog.ActiveLanguage)
                : (isBoss ? "★ " + ShopText.RarityLabel(effectiveTier) : ShopText.RarityLabel(effectiveTier));
            pill.Add(ShopUi.MakeLabel(label, 10.5f, GetRarityColor(effectiveTier, def), true, TextAnchor.MiddleCenter));
            return pill;
        }


        // =========================================================================
        // 4. EXECUÇÃO DAS TRANSAÇÕES (COMPRAR / VENDER / BUY BACK / SUCATA)
        // =========================================================================
        private void ExecuteRowAction(UniversalShopRowModel row, int quantity)
        {
            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            if (session == null || shop == null || row == null) return;

            if (quantity <= 0)
            {
                string invalidMsg = ShopText.IsPt ? "Quantidade inválida." : "Invalid quantity.";
                _currentQuote = $"\"{invalidMsg}\"";
                _currentQuotePreLocalized = false;
                _onStatusToast?.Invoke(invalidMsg, false);
                RefreshAll();
                OnTradeActionPerformed?.Invoke(row.Mode, row, false);
                return;
            }

            bool ok = false;
            string msg = string.Empty;

            if (row.Mode == ShopModeTab.Buy)
            {
                if (ReferenceEquals(shop, session.KoorDwarfMerchant))
                {
                    var res = session.TryBuyFromKoorDwarf(row.ItemId, quantity);
                    ok = res.Ok;
                    msg = res.Message;
                }
                else
                {
                    ok = shop.TryBuyItem(session.Inventory, row.ItemId, quantity, out _, out msg);
                    if (ok)
                    {
                        session.NotifyWorldTradeCompleted(1, fireStateChanged: false);
                        session.TryAutoPersistActiveCampaignSlot();
                        session.NotifyStateChanged();
                    }
                }
            }
            else if (row.Mode == ShopModeTab.Sell)
            {
                if (ReferenceEquals(shop, session.KoorDwarfMerchant))
                {
                    var res = session.TrySellToKoorDwarf(row.ItemId, quantity);
                    ok = res.Ok;
                    msg = res.Message;
                }
                else
                {
                    ok = shop.TrySellItem(session.Inventory, row.ItemId, quantity, out _, out msg);
                    if (ok)
                    {
                        session.NotifyWorldTradeCompleted(1, fireStateChanged: false);
                        session.TryAutoPersistActiveCampaignSlot();
                        session.NotifyStateChanged();
                    }
                }
            }
            else if (row.Mode == ShopModeTab.BuyBack)
            {
                if (ReferenceEquals(shop, session.KoorDwarfMerchant))
                {
                    var res = session.TryBuybackFromKoorDwarf(row.BuybackIndex, quantity);
                    ok = res.Ok;
                    msg = res.Message;
                }
                else
                {
                    ok = shop.TryBuybackItem(session.Inventory, row.BuybackIndex, quantity, out _, out msg);
                    if (ok)
                    {
                        session.TryAutoPersistActiveCampaignSlot();
                        session.NotifyStateChanged();
                    }
                }
            }

            if (ok)
            {
                _currentQuote = row.Mode == ShopModeTab.Sell
                    ? PickQuote(_theme.SellQuotes, "\"Negócio fechado!\"")
                    : PickQuote(_theme.BuyQuotes, "\"Excelente escolha, viajante!\"");
                _currentQuotePreLocalized = _theme.StringsAlreadyLocalized;
                _onTradeCompleted?.Invoke();
            }
            else
            {
                if (!string.IsNullOrEmpty(msg))
                {
                    _currentQuote = $"\"{msg}\"";
                    _currentQuotePreLocalized = false;
                }
                else
                {
                    _currentQuote = PickQuote(_theme.ErrorQuotes, "\"Sem negócio por enquanto.\"");
                    _currentQuotePreLocalized = _theme.StringsAlreadyLocalized;
                }
            }

            _onStatusToast?.Invoke(msg, ok);
            RefreshAll();
            OnTradeActionPerformed?.Invoke(row.Mode, row, ok);
        }

        private void OnSellAllJunkClicked()
        {
            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            if (session == null || shop == null) return;

            bool ok = UniversalShopLogic.TrySellAllJunk(shop, session.Inventory, out int count, out int earned, out string msg);
            if (ok && count > 0)
            {
                session.NotifyWorldTradeCompleted(1, fireStateChanged: false);
                session.TryAutoPersistActiveCampaignSlot();
                session.NotifyStateChanged();
                _currentQuote = ShopText.JunkSoldQuote(count, earned);
                _currentQuotePreLocalized = false;
                _onTradeCompleted?.Invoke();
            }
            else
            {
                ok = false;
                if (!string.IsNullOrEmpty(msg))
                {
                    _currentQuote = $"\"{msg}\"";
                    _currentQuotePreLocalized = false;
                }
                else
                {
                    _currentQuote = PickQuote(_theme.ErrorQuotes, "\"Sem negócio por enquanto.\"");
                    _currentQuotePreLocalized = _theme.StringsAlreadyLocalized;
                }
            }

            _onStatusToast?.Invoke(msg, ok);
            RefreshAll();
            OnSellJunkPerformed?.Invoke(ok);
        }

        // =========================================================================
        // 5. COLUNA DIREITA — RETRATO CIRCULAR FLOW, SALDO, AFINIDADE & INSPETOR
        // =========================================================================
        private VisualElement BuildOrnateCircularPortrait()
        {
            const float outerSize = 168f;
            const float innerSize = 115f;

            var container = new VisualElement();
            container.style.width = outerSize;
            container.style.height = outerSize;
            container.style.alignItems = Align.Center;
            container.style.justifyContent = Justify.Center;
            container.style.position = Position.Relative;

            // Retrato circular mascarado atrás do anel vazado
            var mask = new VisualElement { pickingMode = PickingMode.Ignore };
            mask.style.width = innerSize;
            mask.style.height = innerSize;
            mask.style.overflow = Overflow.Hidden;
            mask.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
            SetRadius(mask, innerSize * 0.5f);

            var activeShop = ResolveShop();
            var portraitTex = LoadTex(_theme.VendorPortraitResourcePath)
                              ?? CharacterPortraitView.LoadForCharacter(_theme.FallbackPortraitKey)
                              ?? (activeShop != null ? CharacterPortraitView.LoadForCharacter(activeShop.NpcId) : null)
                              ?? (IsDwarfShop(activeShop) ? LoadTex("Textures/UI/panels/npc_dwarf_blacksmith_portrait") : null);
            if (portraitTex != null)
            {
                var img = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                mask.Add(img);
            }
            else if (!string.IsNullOrWhiteSpace(_theme.VendorDisplayName))
            {
                string initial = _theme.VendorDisplayName.Trim().Substring(0, 1).ToUpperInvariant();
                var initialLbl = ShopUi.MakeLabel(initial, 42f, _theme.AccentGold, true, TextAnchor.MiddleCenter);
                initialLbl.pickingMode = PickingMode.Ignore;
                mask.style.alignItems = Align.Center;
                mask.style.justifyContent = Justify.Center;
                mask.Add(initialLbl);
            }
            container.Add(mask);

            // Anel ornamental oficial Google Flow (com centro furado!) sobreposto ao retrato
            var ringTex = LoadTex(_theme.PortraitRingResourcePath);
            if (ringTex != null)
            {
                var ringImg = new Image { image = ringTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                StretchFill(ringImg);
                container.Add(ringImg);
            }
            else
            {
                SetBorder(mask, 4f, _theme.AccentGold);
            }

            return container;
        }

        private void RefreshRightSummary()
        {
            var session = _sessionProvider?.Invoke();
            var shop = ResolveShop();
            int gold = session?.Inventory != null ? session.Inventory.Gold : 0;

            if (_quoteLabel != null)
                ShopUi.SetText(_quoteLabel, FormatCurrentQuote());

            if (_goldNumberLabel != null)
            {
                string goldText = ShopLayoutMath.FormatAmount(gold, ShopText.IsPt);
                _goldNumberLabel.style.fontSize = goldText.Length >= 10 ? 15f : (goldText.Length >= 8 ? 18f : 22f);
                ShopUi.SetText(_goldNumberLabel, goldText);
            }

            if (_affinityLabel != null && _affinityFillClip != null)
            {
                int lv = shop != null ? shop.AffinityLevel : 1;
                int surcharge = shop != null ? shop.AffinitySurchargePercent : 0;
                int curDisc = shop != null ? shop.AffinityDiscountPercent : 0;
                int nextDisc = shop != null ? shop.NextAffinityDiscountPercent : 5;
                float pct = shop != null ? shop.GetAffinityProgress01() : 0f;
                bool pt = ShopText.IsPt;

                var profile = shop?.AffinityProfile;
                string specialty = profile != null ? (pt ? profile.SpecialtyLabelPt : profile.SpecialtyLabelEn) : string.Empty;
                string hintText;

                if (lv < 0)
                {
                    ShopUi.SetText(_affinityLabel, ShopText.AffinityHostile(lv));
                    _affinityLabel.style.color = new Color(0.98f, 0.38f, 0.38f);
                    ShopUi.SetText(_affinityXpLabel, string.Empty);
                    hintText = ShopText.AffinityHostileHint(surcharge);
                    _affinityFillClip.style.width = Length.Percent(0f);
                }
                else if (lv >= NpcMerchantShop.MaxAffinityLevel)
                {
                    ShopUi.SetText(_affinityLabel, ShopText.AffinityMax(lv));
                    _affinityLabel.style.color = _theme.AccentGold;
                    ShopUi.SetText(_affinityXpLabel, MerchantAffinityRules.FormatXp(shop != null ? shop.AffinityXp : 0f, pt) + " XP");
                    hintText = ShopText.AffinityMaxHint(curDisc);
                    _affinityFillClip.style.width = Length.Percent(100f);
                }
                else
                {
                    ShopUi.SetText(_affinityLabel, ShopText.AffinityTitle(lv));
                    _affinityLabel.style.color = new Color(0.92f, 0.87f, 0.76f);
                    float into = shop != null ? shop.AffinityXpIntoLevel : 0f;
                    float span = shop != null ? shop.AffinityXpSpanForNextLevel : 100f;
                    ShopUi.SetText(_affinityXpLabel, MerchantAffinityRules.FormatXp(into, pt) + " / " + ShopLayoutMath.FormatAmount(Mathf.RoundToInt(span), pt) + " XP");
                    hintText = ShopText.AffinityNextHint(nextDisc, lv + 1);
                    _affinityFillClip.style.width = Length.Percent(pct > 0.001f ? Mathf.Clamp(pct * 100f, 4f, 100f) : 0f);
                }

                if (!string.IsNullOrWhiteSpace(specialty))
                    hintText = hintText + " · " + specialty;
                ShopUi.SetText(_affinityHintLabel, hintText);
            }
        }

        private void RefreshFooter()
        {
            var inv = _sessionProvider?.Invoke()?.Inventory;
            UniversalShopLogic.ComputeBackpackCellUsage(inv, out int used, out int total);
            used = ClampRegularBackpackUsedCells(inv, used, total);
            if (_backpackLabel != null)
                ShopUi.SetText(_backpackLabel, ShopText.Backpack(used, total));
            if (_backpackBar != null)
            {
                var fill = _backpackBar.Q<VisualElement>("ShopBarFill");
                if (fill != null)
                {
                    float r = ShopLayoutMath.Ratio01(used, total);
                    fill.style.width = Length.Percent(r * 100f);
                    fill.style.backgroundColor = r >= 0.9f ? ShopUi.Danger : ShopUi.Teal;
                }
            }

            if (_sellJunkBtn != null)
            {
                int junkQty = UniversalShopLogic.CountQuickSellJunkItems(inv, out int estGold);
                _sellJunkBtn.SetText(junkQty > 0 ? ShopText.SellJunkCount(junkQty, estGold) : ShopText.SellJunk);
                _sellJunkBtn.Interactive = junkQty > 0;
            }
        }

        private static int ClampRegularBackpackUsedCells(InventorySystem inv, int reportedUsed, int totalCells)
        {
            if (inv == null || reportedUsed <= 0) return 0;
            if (inv.GridPlacements == null || inv.GridPlacements.Count == 0)
                return Math.Min(reportedUsed, Math.Max(0, totalCells));

            int regularUsed = 0;
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (p == null || p.Quantity <= 0 || string.IsNullOrEmpty(p.ItemId)) continue;
                string cleanId = p.ItemId.Trim();
                var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
                if (HistoricalItemRules.IsPet(def)
                    || InventorySystem.IsPetItem(cleanId)
                    || InventorySystem.IsFarmItem(def)
                    || InventorySystem.IsFarmItem(cleanId)
                    || InventorySystem.IsHistoricalItem(def)
                    || InventorySystem.IsHistoricalItem(cleanId))
                    continue;
                regularUsed += Math.Max(1, p.Width) * Math.Max(1, p.Height);
            }
            int clamped = Math.Min(reportedUsed, regularUsed);
            return totalCells > 0 ? Math.Min(clamped, totalCells) : clamped;
        }

        public readonly struct InspectorResponsiveLayout
        {
            public readonly bool UseShowcaseLayout;
            public readonly float ArtSize;
            public readonly float TitleFontSize;
            public readonly float StatFontSize;
            public readonly float DescFontSize;
            public readonly float SectionGap;

            public InspectorResponsiveLayout(
                bool useShowcaseLayout,
                float artSize,
                float titleFontSize,
                float statFontSize,
                float descFontSize,
                float sectionGap)
            {
                UseShowcaseLayout = useShowcaseLayout;
                ArtSize = artSize;
                TitleFontSize = titleFontSize;
                StatFontSize = statFontSize;
                DescFontSize = descFontSize;
                SectionGap = sectionGap;
            }
        }

        /// <summary>
        /// Calcula o layout responsivo do Inspetor de Item a partir do tamanho real da caixa e da densidade de texto/atributos:
        /// - Pouco/médio texto: modo Vitrine (arte grande usando o espaço livre + tipografia confortável sem buraco vazio).
        /// - Muito texto / muitos atributos / altura reduzida: modo Compacto horizontal com rolagem suave.
        /// </summary>
        public static InspectorResponsiveLayout ComputeInspectorResponsiveLayout(
            float availWidth,
            float availHeight,
            int effectLineCount,
            int descriptionLength)
        {
            float w = availWidth > 60f ? availWidth : 360f;
            float h = availHeight > 80f ? availHeight : 470f;
            float innerW = Mathf.Max(200f, w - 28f);
            float bodyH = Mathf.Max(180f, h - 78f); // desconta padding e rodapé fixo de preços

            float charsPerLine = Mathf.Max(20f, (innerW - 24f) / 7.8f);
            int descLines = descriptionLength > 0 ? Mathf.CeilToInt(descriptionLength / charsPerLine) : 0;
            float statsH = effectLineCount > 0 ? (34f + effectLineCount * 22f + 10f) : 0f;
            float titleBlockH = 62f;
            float descH = descLines > 0 ? (descLines * 21f + 24f) : 0f;
            float remainingForArt = bodyH - (titleBlockH + statsH + descH);

            bool useShowcase = remainingForArt >= 132f && effectLineCount <= 5 && descriptionLength <= 280;
            if (useShowcase)
            {
                float maxArt = Mathf.Min(innerW, bodyH * 0.56f, 276f);
                float artH = Mathf.Round(Mathf.Clamp(remainingForArt * 0.90f, 138f, Mathf.Max(138f, maxArt)));
                bool airy = remainingForArt >= 210f && effectLineCount <= 1 && descriptionLength <= 150;
                float titleFont = airy ? 21f : (remainingForArt >= 165f ? 19.5f : 18f);
                float statFont = airy ? 14f : 13.5f;
                float descFont = airy ? 15f : (descriptionLength <= 170 ? 14f : 13f);
                float gap = airy ? 12f : 9f;
                return new InspectorResponsiveLayout(true, artH, titleFont, statFont, descFont, gap);
            }

            // Muito texto / muitos atributos ou tela baixa: cabeçalho horizontal compacto + rolagem confortável
            float compactArt = Mathf.Round(Mathf.Clamp(Mathf.Min(innerW * 0.28f, bodyH * 0.25f), 76f, 108f));
            bool veryDense = effectLineCount >= 6 || descriptionLength > 340 || bodyH < 280f;
            return new InspectorResponsiveLayout(
                useShowcaseLayout: false,
                artSize: compactArt,
                titleFontSize: veryDense ? 16f : 17.5f,
                statFontSize: veryDense ? 12f : 12.8f,
                descFontSize: veryDense ? 12f : 12.8f,
                sectionGap: veryDense ? 7f : 9f);
        }

        /// <summary>
        /// Calcula a altura da vitrine 3D descontando a altura real estimada de título, badges,
        /// barra de maestria, atributos e descrição — evitando que o card de lore seja cortado no rodapé do Inspetor.
        /// </summary>
        public static float Compute3DShowcaseArtHeight(
            float availWidth,
            float availHeight,
            int titleLength,
            IList<string> effectLines,
            int descriptionLength,
            bool hasMasteryBar,
            float titleFontSize,
            float statFontSize,
            float descFontSize,
            float sectionGap)
        {
            float w = availWidth > 60f ? availWidth : 360f;
            float h = availHeight > 80f ? availHeight : 540f;
            float innerBoxH = Mathf.Max(180f, h - 24f);
            float innerContentW = Mathf.Max(180f, w - 34f);
            float cardTextW = Mathf.Max(140f, innerContentW - 30f);

            int titleLines = titleLength > 0
                ? Mathf.Max(1, Mathf.CeilToInt((titleLength * titleFontSize * 0.58f) / innerContentW))
                : 0;
            float titleH = titleLines > 0 ? (titleLines * Mathf.Ceil(titleFontSize * 1.38f) + 5f) : 0f;
            float badgeH = 26f + sectionGap;
            float masteryH = hasMasteryBar ? (98f + sectionGap) : 0f;

            float statsH = 0f;
            if (effectLines != null && effectLines.Count > 0)
            {
                float linesH = 0f;
                for (int i = 0; i < effectLines.Count; i++)
                {
                    string eff = effectLines[i] ?? string.Empty;
                    bool isSetHeader = eff.StartsWith("◆ ", StringComparison.Ordinal);
                    float effFont = isSetHeader ? Mathf.Max(statFontSize, 12.5f) : statFontSize;
                    float effW = isSetHeader ? cardTextW : Mathf.Max(120f, cardTextW - 16f);
                    int effLines = eff.Length > 0
                        ? Mathf.Max(1, Mathf.CeilToInt((eff.Length * effFont * 0.56f) / effW))
                        : 1;
                    linesH += effLines * Mathf.Ceil(effFont * 1.40f) + (i == 0 ? 0f : (isSetHeader ? 8f : 5f));
                }
                statsH = 23f + 20f + linesH + sectionGap;
            }

            float descH = 0f;
            if (descriptionLength > 0)
            {
                int descLines = Mathf.Max(1, Mathf.CeilToInt((descriptionLength * descFontSize * 0.56f) / cardTextW));
                descH = 22f + descLines * Mathf.Ceil(descFontSize * 1.42f) + 8f;
            }

            float remaining = innerBoxH - (sectionGap + titleH + badgeH + masteryH + statsH + descH);
            return Mathf.Round(Mathf.Clamp(remaining, 160f, 340f));
        }

        private void RefreshInspector(UniversalShopRowModel row)
        {
            if (_inspectorContent == null) return;
            float availW = _inspectorWrap != null && _inspectorWrap.layout.width > 60f
                ? _inspectorWrap.layout.width
                : (_inspectorLastWidth > 60f ? _inspectorLastWidth : 360f);
            float availH = _inspectorWrap != null && _inspectorWrap.layout.height > 80f
                ? _inspectorWrap.layout.height
                : (_inspectorLastHeight > 80f ? _inspectorLastHeight : 540f);

            var compHero = ResolveComparisonHero();
            int holderLevel = compHero != null ? compHero.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
            GameLanguage activeLang = LocalizationCatalog.ActiveLanguage;
            var rowDef = row?.Definition;
            EquipmentSlot effectiveCompareSlot = (rowDef != null && compHero != null && EquipmentManager.IsOneHandWeapon(rowDef))
                ? EquipmentManager.ResolveQuickEquipTargetSlot(compHero, rowDef)
                : EquipmentSlot.None;
            ItemHoverComparisonReport comparisonReport = (rowDef != null && compHero != null)
                ? ItemHoverComparisonEngine.BuildComparison(rowDef, compHero, 1, effectiveCompareSlot)
                : null;
            bool showComparisonStrip = comparisonReport != null && comparisonReport.IsEquippable;
            string eqCompareKey = showComparisonStrip
                ? $"{comparisonReport.EquippedItemId}|{(int)comparisonReport.ComparisonType}|{(int)comparisonReport.Verdict}"
                : "no_cmp";

            string sizeBucket = $"{Mathf.RoundToInt(availW / 8f)}x{Mathf.RoundToInt(availH / 8f)}";
            string key = (row == null ? "none" : GetRowKey(row)) + "|" + sizeBucket + "|" + (int)activeLang + "|" + eqCompareKey + "|lv" + holderLevel;
            if (key == _inspectorShownKey && _inspectorContent.childCount > 0) return;
            _inspectorShownKey = key;
            _inspectorContent.Clear();

            if (row == null)
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(ShopInspector3DOwnerKey);
                var hintWrap = new VisualElement();
                hintWrap.style.flexGrow = 1;
                hintWrap.style.width = Length.Percent(100);
                hintWrap.style.minHeight = 200;
                hintWrap.style.paddingLeft = 16;
                hintWrap.style.paddingRight = 16;
                hintWrap.style.alignItems = Align.Center;
                hintWrap.style.justifyContent = Justify.Center;
                var hint = ShopUi.MakeLabel(ShopText.InspectorHint, 13.5f, new Color(0.76f, 0.73f, 0.66f), false, TextAnchor.MiddleCenter);
                hint.style.width = Length.Percent(100);
                hint.style.minWidth = 0;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hintWrap.Add(hint);
                _inspectorContent.Add(hintWrap);
                return;
            }

            var inv = _sessionProvider?.Invoke()?.Inventory;
            int ownedQty = inv != null ? inv.GetCount(row.ItemId) : 0;
            var def = row.Definition;
            var effectLines = BuildItemEffectLines(def, holderLevel);
            string displayName = ShopText.Data(row.DisplayName);
            displayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(displayName, _sessionProvider?.Invoke()?.WeaponEnchants, def);
            string descText = !string.IsNullOrEmpty(row.Description) ? ShopText.Data(row.Description) : string.Empty;
            var layout = ComputeInspectorResponsiveLayout(availW, availH, effectLines.Count, descText.Length);
            bool has3DPreview = Item3DModelResolver.HasUi3DPreview(row.ItemId);
            var shopMasteryBar = WeaponMasteryXpBarView.Build(_sessionProvider?.Invoke()?.WeaponEnchants, def, WeaponMasteryBarSize.Compact);
            bool hasMasteryBar = shopMasteryBar != null;
            float sectionGap = (has3DPreview && hasMasteryBar) ? Mathf.Min(layout.SectionGap, 8f) : layout.SectionGap;
            float descFontSize = (has3DPreview && hasMasteryBar)
                ? Mathf.Min(layout.DescFontSize, 13.5f)
                : (has3DPreview ? Mathf.Min(layout.DescFontSize, 14f) : layout.DescFontSize);

            var topSection = new VisualElement { name = (layout.UseShowcaseLayout || has3DPreview) ? "ShopInspectorShowcaseLayout" : "ShopInspectorCompactLayout" };
            topSection.style.flexDirection = FlexDirection.Column;
            topSection.style.width = Length.Percent(100);
            topSection.style.minWidth = 0;
            topSection.style.flexShrink = 0;

            if (layout.UseShowcaseLayout || has3DPreview)
            {
                // 1A. MODO VITRINE AMPLO (com orçamento vertical real para nunca cortar o card de lore!)
                float artHeight = has3DPreview
                    ? Compute3DShowcaseArtHeight(
                        availW, availH, displayName.Length, effectLines, descText.Length,
                        hasMasteryBar, layout.TitleFontSize, layout.StatFontSize, descFontSize, sectionGap)
                    : layout.ArtSize;
                if (has3DPreview && showComparisonStrip)
                    artHeight = Mathf.Round(Mathf.Clamp(artHeight - (40f + sectionGap), 160f, 340f));

                var showcaseFrame = BuildInspectorArtShowcase(row.ItemId, row.Rarity, artHeight);
                showcaseFrame.style.marginBottom = sectionGap;
                topSection.Add(showcaseFrame);

                Color titleColor = (def != null && def.IsHistorical)
                    ? GetRarityColor(row.Rarity, def)
                    : new Color(0.98f, 0.95f, 0.88f);
                var titleLbl = ShopUi.MakeLabel(displayName, layout.TitleFontSize, titleColor, true, TextAnchor.MiddleCenter);
                titleLbl.style.width = Length.Percent(100);
                titleLbl.style.minWidth = 0;
                titleLbl.style.flexShrink = 1;
                titleLbl.style.whiteSpace = WhiteSpace.Normal;
                titleLbl.style.marginBottom = 5;
                topSection.Add(titleLbl);

                var badgeRow = new VisualElement();
                badgeRow.style.width = Length.Percent(100);
                badgeRow.style.minWidth = 0;
                badgeRow.style.flexDirection = FlexDirection.Row;
                badgeRow.style.alignItems = Align.Center;
                badgeRow.style.justifyContent = Justify.Center;
                badgeRow.style.flexWrap = Wrap.Wrap;
                badgeRow.style.flexShrink = 0;
                badgeRow.style.marginBottom = sectionGap;

                var rarityPill = BuildRarityPill(row.Rarity, def);
                rarityPill.style.marginRight = 8;
                badgeRow.Add(rarityPill);
                if (def != null)
                {
                    float displayWeight = (def.IsHistorical || HistoricalItemRules.IsPet(def)) ? 0f : def.Weight;
                    var wLbl = ShopUi.MakeLabel(ShopText.Weight(displayWeight), 11.5f, new Color(0.84f, 0.80f, 0.72f));
                    wLbl.style.marginRight = 8;
                    badgeRow.Add(wLbl);
                }
                badgeRow.Add(ShopUi.MakeLabel(ShopText.OwnedChip(ownedQty), 11.5f, new Color(0.94f, 0.82f, 0.50f), true));
                topSection.Add(badgeRow);
            }
            else
            {
                // 1B. MODO COMPACTO (itens 2D com texto muito denso ou altura reduzida): ícone 2D à esquerda + título à direita
                var headRow = new VisualElement();
                headRow.style.width = Length.Percent(100);
                headRow.style.minWidth = 0;
                headRow.style.flexDirection = FlexDirection.Row;
                headRow.style.alignItems = Align.Center;
                headRow.style.flexShrink = 0;
                headRow.style.marginBottom = sectionGap;

                Item3DInspectionStage.ReleaseOwnerIfExists(ShopInspector3DOwnerKey);
                var artEl = BuildShopItemIconElement(row.ItemId, row.Rarity, layout.ArtSize, hasBuiltInSlotFrame: false, highlightCyan: false);
                artEl.style.marginRight = 12;
                headRow.Add(artEl);

                var titleCol = new VisualElement();
                titleCol.style.flexGrow = 1;
                titleCol.style.flexShrink = 1;
                titleCol.style.minWidth = 0;

                Color nameColor = (def != null && def.IsHistorical)
                    ? GetRarityColor(row.Rarity, def)
                    : new Color(0.97f, 0.94f, 0.87f);
                var nameLbl = ShopUi.MakeLabel(displayName, layout.TitleFontSize, nameColor, true);
                nameLbl.style.width = Length.Percent(100);
                nameLbl.style.minWidth = 0;
                nameLbl.style.flexShrink = 1;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                titleCol.Add(nameLbl);

                var badgeRow = new VisualElement();
                badgeRow.style.width = Length.Percent(100);
                badgeRow.style.minWidth = 0;
                badgeRow.style.flexDirection = FlexDirection.Row;
                badgeRow.style.alignItems = Align.Center;
                badgeRow.style.flexWrap = Wrap.Wrap;
                badgeRow.style.marginTop = 5;

                var rarityPill = BuildRarityPill(row.Rarity, def);
                rarityPill.style.marginRight = 8;
                badgeRow.Add(rarityPill);

                if (def != null)
                {
                    float displayWeight = (def.IsHistorical || HistoricalItemRules.IsPet(def)) ? 0f : def.Weight;
                    var wLbl = ShopUi.MakeLabel(ShopText.Weight(displayWeight), 11.5f, new Color(0.82f, 0.78f, 0.70f));
                    wLbl.style.marginRight = 8;
                    badgeRow.Add(wLbl);
                }
                badgeRow.Add(ShopUi.MakeLabel(ShopText.OwnedChip(ownedQty), 11.5f, new Color(0.94f, 0.82f, 0.50f), true));
                titleCol.Add(badgeRow);
                headRow.Add(titleCol);
                topSection.Add(headRow);
            }

            // Barra de XP & Maestria por Tipo de Arma (+0 → +17) sempre que inspecionar uma arma/escudo na Loja
            if (shopMasteryBar != null)
            {
                shopMasteryBar.style.width = Length.Percent(100);
                shopMasteryBar.style.minWidth = 0;
                shopMasteryBar.style.flexShrink = 0;
                shopMasteryBar.style.marginTop = 0;
                shopMasteryBar.style.marginBottom = sectionGap;
                topSection.Add(shopMasteryBar);
            }

            // Faixa obsidiana de comparação contra o item atualmente equipado no herói (acima de statsCard)
            if (showComparisonStrip)
            {
                topSection.Add(BuildInspectorComparisonStrip(comparisonReport, activeLang, sectionGap));
            }

            // 2. Cartão de atributos e efeitos (flexShrink = 0 em cada linha evita sobreposição vertical em bônus de conjunto!)
            if (effectLines.Count > 0)
            {
                var statsCard = new VisualElement { name = "ShopInspectorStatsCard" };
                statsCard.style.width = Length.Percent(100);
                statsCard.style.minWidth = 0;
                statsCard.style.flexShrink = 0;
                statsCard.style.overflow = Overflow.Hidden;
                statsCard.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.94f);
                statsCard.style.paddingLeft = 14; statsCard.style.paddingRight = 14;
                statsCard.style.paddingTop = 10;
                statsCard.style.paddingBottom = 10;
                statsCard.style.marginBottom = sectionGap;
                SetBorder(statsCard, 1.2f, new Color(0.76f, 0.62f, 0.32f, 0.56f));
                SetRadius(statsCard, 6f);

                var statsTitle = ShopUi.MakeLabel(ShopText.StatsTitle, 10.5f, _theme.AccentGold, true);
                statsTitle.style.width = Length.Percent(100);
                statsTitle.style.minWidth = 0;
                statsTitle.style.flexShrink = 0;
                statsTitle.style.whiteSpace = WhiteSpace.Normal;
                statsTitle.style.marginBottom = 6;
                statsCard.Add(statsTitle);

                for (int i = 0; i < effectLines.Count; i++)
                {
                    string effText = effectLines[i] ?? string.Empty;
                    bool isSetHeader = effText.StartsWith("◆ ", StringComparison.Ordinal);

                    var line = new VisualElement();
                    line.style.width = Length.Percent(100);
                    line.style.minWidth = 0;
                    line.style.flexDirection = FlexDirection.Row;
                    line.style.alignItems = Align.FlexStart;
                    line.style.flexShrink = 0;
                    line.style.marginTop = i == 0 ? 0 : (isSetHeader ? 8 : 5);

                    if (!isSetHeader)
                    {
                        var bullet = new ShopGlyph(ShopGlyphKind.Diamond, 9f, _theme.AccentCyan);
                        bullet.style.flexShrink = 0;
                        bullet.style.marginRight = 7;
                        bullet.style.marginTop = 3;
                        line.Add(bullet);
                    }

                    var effLbl = ShopUi.MakeLabel(
                        effText,
                        isSetHeader ? Mathf.Max(layout.StatFontSize, 12.5f) : layout.StatFontSize,
                        isSetHeader ? new Color(1.00f, 0.90f, 0.56f) : new Color(0.95f, 0.92f, 0.86f),
                        true,
                        TextAnchor.UpperLeft);
                    effLbl.style.whiteSpace = WhiteSpace.Normal;
                    effLbl.style.flexGrow = 1;
                    effLbl.style.flexShrink = 1;
                    effLbl.style.minWidth = 0;
                    line.Add(effLbl);
                    statsCard.Add(line);
                }
                topSection.Add(statsCard);
            }

            // 3. Descrição completa do item (quebra de linha real em 100% da largura, padding confortável e sem corte vertical)
            if (!string.IsNullOrEmpty(descText))
            {
                var descCard = new VisualElement { name = "ShopInspectorDescCard" };
                descCard.style.width = Length.Percent(100);
                descCard.style.minWidth = 0;
                descCard.style.flexShrink = 0;
                descCard.style.overflow = Overflow.Hidden;
                descCard.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.80f);
                descCard.style.paddingLeft = 14;
                descCard.style.paddingRight = 14;
                descCard.style.paddingTop = 10;
                descCard.style.paddingBottom = 10;
                descCard.style.marginBottom = 4;
                SetBorder(descCard, 1f, new Color(0.72f, 0.60f, 0.36f, 0.30f));
                SetRadius(descCard, 6f);

                var descLbl = ShopUi.MakeLabel(
                    descText,
                    descFontSize,
                    new Color(0.90f, 0.87f, 0.80f),
                    false,
                    TextAnchor.UpperLeft);
                descLbl.name = "ShopInspectorDescLabel";
                descLbl.style.width = Length.Percent(100);
                descLbl.style.minWidth = 0;
                descLbl.style.flexShrink = 1;
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.overflow = Overflow.Visible;
                descCard.Add(descLbl);
                topSection.Add(descCard);
            }

            _inspectorContent.Add(topSection);
        }

        private const string ShopInspector3DOwnerKey = "UniversalShopInspector";

        private CombatUnitState ResolveComparisonHero()
        {
            var squad = _sessionProvider?.Invoke()?.PlayerSquad;
            if (squad == null || squad.Count == 0)
                return null;

            var leader = squad[0];
            if (leader != null && leader.IsAlive)
                return leader;

            CombatUnitState fallback = leader;
            for (int i = 0; i < squad.Count; i++)
            {
                var candidate = squad[i];
                if (candidate == null) continue;
                if (fallback == null) fallback = candidate;
                if (candidate.IsAlive)
                    return candidate;
            }

            return fallback;
        }

        private VisualElement BuildInspectorComparisonStrip(ItemHoverComparisonReport report, GameLanguage lang, float sectionGap)
        {
            ItemDefinition eqDef = report.HasEquippedItem && !string.IsNullOrEmpty(report.EquippedItemId)
                ? ItemCatalog.Get(report.EquippedItemId)
                : null;
            string eqDisplayName = null;
            if (report.HasEquippedItem)
            {
                string rawEqName = (eqDef != null && eqDef.IsHistorical)
                    ? HistoricalInventoryLocalization.GetItemName(eqDef, lang)
                    : LocalizationCatalog.TranslateText(report.EquippedName, lang);
                if (string.IsNullOrEmpty(rawEqName))
                    rawEqName = report.EquippedName;
                eqDisplayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(
                    rawEqName,
                    _sessionProvider?.Invoke()?.WeaponEnchants,
                    eqDef);
            }
            string equippedLine = ItemComparisonLocalization.GetCurrentlyEquippedLine(report, eqDisplayName, lang);

            ItemComparisonType compType = report.ComparisonType;
            if (compType == ItemComparisonType.None)
                compType = ItemComparisonType.Equal;

            Color triadColor = compType == ItemComparisonType.Better
                ? new Color(0.24f, 0.96f, 0.56f, 1f)
                : (compType == ItemComparisonType.Worse
                    ? new Color(1.00f, 0.38f, 0.44f, 1f)
                    : new Color(1.00f, 0.82f, 0.29f, 1f));
            Color chipBg = compType == ItemComparisonType.Better
                ? new Color(0.03f, 0.10f, 0.035f, 0.96f)
                : (compType == ItemComparisonType.Worse
                    ? new Color(0.12f, 0.03f, 0.04f, 0.96f)
                    : new Color(0.11f, 0.09f, 0.02f, 0.96f));
            string shortLabel = ItemComparisonLocalization.GetComparisonTypeShortLabel(compType, lang);

            var strip = new VisualElement { name = "ShopInspectorComparisonStrip", pickingMode = PickingMode.Ignore };
            strip.style.width = Length.Percent(100);
            strip.style.minWidth = 0;
            strip.style.flexShrink = 0;
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.justifyContent = Justify.SpaceBetween;
            strip.style.flexWrap = Wrap.Wrap;
            strip.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.94f);
            strip.style.paddingLeft = 12;
            strip.style.paddingRight = 10;
            strip.style.paddingTop = 7;
            strip.style.paddingBottom = 7;
            strip.style.marginBottom = sectionGap;
            SetBorder(strip, 1.1f, new Color(triadColor.r, triadColor.g, triadColor.b, 0.42f));
            strip.style.borderLeftWidth = 2.8f;
            strip.style.borderLeftColor = triadColor;
            SetRadius(strip, 6f);

            var eqLbl = ShopUi.MakeLabel(equippedLine, 11.5f, new Color(0.94f, 0.87f, 0.64f), true, TextAnchor.MiddleLeft);
            eqLbl.name = "ShopInspectorEquippedLine";
            eqLbl.style.whiteSpace = WhiteSpace.Normal;
            eqLbl.style.flexGrow = 1;
            eqLbl.style.flexShrink = 1;
            eqLbl.style.minWidth = 110;
            eqLbl.style.marginRight = 8;
            strip.Add(eqLbl);

            var chip = new VisualElement { name = "ShopInspectorVerdictChip", pickingMode = PickingMode.Ignore };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.paddingLeft = 7;
            chip.style.paddingRight = 8;
            chip.style.paddingTop = 3;
            chip.style.paddingBottom = 3;
            chip.style.backgroundColor = chipBg;
            SetBorder(chip, 1.1f, new Color(triadColor.r, triadColor.g, triadColor.b, 0.72f));
            SetRadius(chip, 4f);

            var iconTex = LoadTex(ItemComparisonLocalization.ResolveComparisonIconResourcePath(compType));
            if (iconTex != null)
            {
                var chipIcon = new Image
                {
                    name = "ShopInspectorVerdictIcon",
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                chipIcon.style.width = 12f;
                chipIcon.style.height = 12f;
                chipIcon.style.flexShrink = 0;
                chipIcon.style.marginRight = 5f;
                chipIcon.style.backgroundColor = Color.clear;
                chip.Add(chipIcon);
            }

            var chipLbl = ShopUi.MakeLabel(shortLabel, 10.5f, triadColor, true, TextAnchor.MiddleCenter);
            chipLbl.name = "ShopInspectorVerdictLabel";
            chipLbl.style.whiteSpace = WhiteSpace.NoWrap;
            chip.Add(chipLbl);
            strip.Add(chip);

            return strip;
        }

        private VisualElement BuildInspectorArtShowcase(string itemId, EquipmentRarityTier rarity, float height, float fixedWidth = -1f)
        {
            var def = !string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId) : null;
            Color rb = GetRarityBorderColor(rarity, def);
            var opts = Item3DViewportOptions.CreateDefault(ShopInspector3DOwnerKey, rb);
            opts.Interactive = true;
            opts.ShowCompactToolbar = true;
            opts.LightingPreset = Item3DLightingPreset.StudioNeutral;
            opts.InitialZoomMultiplier = 0.76f;
            Item3DInspectionStage.UiHolderContext = null; // loja/forja: sem portador
            var viewport3D = Item3DViewportFactory.TryCreateInteractive3DViewport(itemId, opts);
            bool has3D = viewport3D != null;

            var box = new VisualElement
            {
                name = "ShopInspectorArtShowcase",
                pickingMode = has3D ? PickingMode.Position : PickingMode.Ignore
            };
            box.style.width = fixedWidth > 0f ? new StyleLength(fixedWidth) : new StyleLength(Length.Percent(100));
            box.style.height = height;
            box.style.flexShrink = 0;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = new Color(rb.r * 0.14f + 0.015f, rb.g * 0.14f + 0.015f, rb.b * 0.14f + 0.015f, 0.98f);
            box.style.overflow = Overflow.Hidden;
            box.style.paddingLeft = has3D ? 0 : 10;
            box.style.paddingRight = has3D ? 0 : 10;
            box.style.paddingTop = has3D ? 0 : 8;
            box.style.paddingBottom = has3D ? 0 : 8;
            SetRadius(box, 10f);
            SetBorder(box, 1.8f, new Color(rb.r, rb.g, rb.b, 0.78f));

            if (has3D)
            {
                box.Add(viewport3D);
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(ShopInspector3DOwnerKey);
                var tex = ResolveShopItemTexture(itemId);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = Length.Percent(100);
                    img.style.height = Length.Percent(100);
                    box.Add(img);
                }
            }
            return box;
        }

        private static List<string> BuildItemEffectLines(ItemDefinition def)
            => BuildItemEffectLines(def, UniqueWeaponScalingSystem.MaxCharacterLevel);

        private static List<string> BuildItemEffectLines(ItemDefinition def, int holderLevel)
        {
            var parts = new List<string>();
            if (def == null) return parts;
            if (def.HealHp > 0) parts.Add(ShopText.EffectHeal(def.HealHp));
            if (def.RestoreMp > 0) parts.Add(ShopText.EffectMana(def.RestoreMp));
            if (def.CtBoost > 0.01f)
            {
                int ctPct = def.CtBoost > 1f ? Mathf.RoundToInt(def.CtBoost) : Mathf.RoundToInt(def.CtBoost * 100f);
                parts.Add(ShopText.EffectCt(ctPct));
            }
            int bonusAtk = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel);
            int bonusMag = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel);
            int bonusDef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel);
            int bonusMDef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel);
            if (bonusAtk != 0) parts.Add(ShopText.StatAtk + " +" + bonusAtk);
            if (bonusMag != 0) parts.Add(ShopText.StatMag + " +" + bonusMag);
            if (bonusDef != 0) parts.Add(ShopText.StatDef + " +" + bonusDef);
            if (bonusMDef != 0) parts.Add(ShopText.StatMDef + " +" + bonusMDef);
            if (def.GemSlots > 0) parts.Add(ShopText.EffectGemSlots(def.GemSlots));
            if (!string.IsNullOrEmpty(def.SpecialEffect)) parts.Add(ShopText.Data(def.SpecialEffect));
            var setPreview = ArmorSetEvaluator.BuildCandidatePreview(null, def);
            if (setPreview != null)
            {
                parts.Add("◆ " + ShopText.Data(setPreview.SetName) + " (5)");
                parts.Add(ShopText.Data($"(2 peças): {setPreview.TwoPiece.SummaryPt}"));
                parts.Add(ShopText.Data($"(3 peças): {setPreview.ThreePiece.SummaryPt}"));
                parts.Add(ShopText.Data($"(5 peças): {setPreview.FivePiece.SummaryPt}"));
            }
            return parts;
        }


        // =========================================================================
        // 6. HELPERS DE UI, CACHE DE TEXTURAS & ÍCONES AAA DA LOJA
        // =========================================================================
        private VisualElement BuildShopItemIconElement(
            string itemId,
            EquipmentRarityTier rarity,
            float size,
            bool hasBuiltInSlotFrame,
            bool highlightCyan = false,
            ItemDefinition compareDef = null,
            CombatUnitState compareHero = null)
        {
            // Quadrado com a ARTE ocupando todo o espaço: sem disco/medalhão atrás, só um fundo escuro na cor da raridade.
            var def = !string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId) : null;
            Color rb = GetRarityBorderColor(rarity, def);
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.position = Position.Relative;
            box.style.width = size;
            box.style.height = size;
            box.style.flexShrink = 0;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = new Color(rb.r * 0.16f + 0.02f, rb.g * 0.16f + 0.02f, rb.b * 0.16f + 0.02f, 1f);
            box.style.overflow = Overflow.Hidden;
            box.style.paddingLeft = 3;
            box.style.paddingRight = 3;
            box.style.paddingTop = 3;
            box.style.paddingBottom = 3;
            SetRadius(box, 7f);
            if (!hasBuiltInSlotFrame)
                SetBorder(box, highlightCyan ? 2.4f : 2f, highlightCyan ? _theme.AccentCyan : rb);

            var tex = ResolveShopItemTexture(itemId);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                box.Add(img);
            }

            if (compareDef != null && compareHero != null)
            {
                var compType = ItemHoverComparisonEngine.ResolveInventoryComparisonType(compareDef, compareHero);
                if (compType != ItemComparisonType.None)
                    AttachShopComparisonBadge(box, compType);
            }

            return box;
        }

        private static void AttachShopComparisonBadge(VisualElement iconBox, ItemComparisonType compType)
        {
            if (iconBox == null || compType == ItemComparisonType.None) return;

            string badgeName = compType == ItemComparisonType.Better
                ? "equip_compare_arrow_up"
                : (compType == ItemComparisonType.Worse ? "equip_compare_arrow_down" : "equip_compare_arrow_equal");
            string variantClass = compType == ItemComparisonType.Better
                ? "pd-equip-compare-badge--better"
                : (compType == ItemComparisonType.Worse ? "pd-equip-compare-badge--worse" : "pd-equip-compare-badge--equal");
            Color borderColor = compType == ItemComparisonType.Better
                ? new Color(0.22f, 1.00f, 0.60f, 0.85f)
                : (compType == ItemComparisonType.Worse
                    ? new Color(1.00f, 0.30f, 0.38f, 0.85f)
                    : new Color(1.00f, 0.82f, 0.29f, 0.88f));

            var badge = new VisualElement
            {
                name = badgeName,
                pickingMode = PickingMode.Ignore,
                tooltip = ItemComparisonLocalization.GetBadgeTooltip(compType, LocalizationCatalog.ActiveLanguage) ?? string.Empty
            };
            badge.AddToClassList("pd-equip-compare-badge");
            badge.AddToClassList(variantClass);
            badge.style.position = Position.Absolute;
            badge.style.top = 3f;
            badge.style.right = 3f;
            badge.style.width = 18f;
            badge.style.height = 18f;
            badge.style.justifyContent = Justify.Center;
            badge.style.alignItems = Align.Center;
            badge.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.88f);
            SetBorder(badge, 1.2f, borderColor);
            SetRadius(badge, 9f);

            var iconTex = LoadTex(ItemComparisonLocalization.ResolveComparisonIconResourcePath(compType));
            if (iconTex != null)
            {
                var iconImg = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.style.width = 12f;
                iconImg.style.height = 12f;
                iconImg.style.backgroundColor = Color.clear;
                badge.Add(iconImg);
            }

            iconBox.Add(badge);
        }

        private static Texture2D ResolveShopItemTexture(string itemId)
        {
            return SplitCharacterModalPanel.ResolveItemIconTexture(itemId);
        }

        private VisualElement BuildStrikethroughPriceLabel(string text, bool redSlash)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.style.position = Position.Relative;
            wrap.style.justifyContent = Justify.Center;

            var lbl = ShopUi.MakeLabel(text, 13.5f, new Color(0.76f, 0.72f, 0.65f));
            wrap.Add(lbl);

            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = -2; line.style.right = -2;
            line.style.top = 0; line.style.bottom = 0;
            line.generateVisualContent += ctx =>
            {
                var r = line.contentRect;
                if (r.width <= 2f || r.height <= 2f) return;
                var p = ctx.painter2D;
                p.strokeColor = redSlash ? new Color(0.95f, 0.22f, 0.20f, 0.96f) : new Color(0.75f, 0.75f, 0.75f, 0.8f);
                p.lineWidth = 2.1f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, r.height * 0.60f));
                p.LineTo(new Vector2(r.width, r.height * 0.40f));
                p.Stroke();
            };
            wrap.Add(line);
            return wrap;
        }


        private void ApplyStretchedBackdrop(VisualElement target, string texPath, Color fallbackFill, Color fallbackBorder)
        {
            var tex = LoadTex(texPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                StretchFill(img);
                target.Add(img);
            }
            else
            {
                target.style.backgroundColor = fallbackFill;
                SetBorder(target, 1.4f, fallbackBorder);
                SetRadius(target, 5f);
            }
        }

        private static Texture2D LoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (TextureCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null)
                TextureCache[resourcePath] = loaded;
            return loaded;
        }

        private bool IsDwarfShop(NpcMerchantShop shop)
        {
            if (shop != null && !string.IsNullOrWhiteSpace(shop.NpcId))
            {
                return string.Equals(shop.NpcId, KoorDwarfMerchantSystem.MerchantNpcId, StringComparison.OrdinalIgnoreCase)
                       || string.Equals(shop.NpcId, "koor_dwarf", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(shop.NpcId, "gurim_korr", StringComparison.OrdinalIgnoreCase);
            }
            return UniversalShopThemeSpec.IsDwarfTheme(_theme);
        }

        private NpcMerchantShop ResolveShop()
        {
            if (_shopProvider != null)
            {
                var provided = _shopProvider();
                if (provided != null) return provided;
            }
            if (UniversalShopThemeSpec.IsDwarfTheme(_theme))
                return _sessionProvider?.Invoke()?.KoorDwarfMerchant;
            return null;
        }

        private string PickQuote(string[] pool, string fallback)
        {
            if (pool == null || pool.Length == 0) return fallback;
            string line = pool[_quoteCounter % pool.Length];
            _quoteCounter++;
            return string.IsNullOrEmpty(line) ? fallback : line;
        }

        private string FormatCurrentQuote()
        {
            return _currentQuotePreLocalized ? (_currentQuote ?? string.Empty) : ShopText.Quote(_currentQuote);
        }

        private string FormatPriceNote(UniversalShopRowModel row, NpcMerchantShop shop)
        {
            if (_theme.StringsAlreadyLocalized && row != null && row.Mode == ShopModeTab.Buy)
            {
                int affSurcharge = shop != null ? shop.AffinitySurchargePercent : 0;
                if (affSurcharge > 0 && shop != null && shop.BuyMarkupMultiplier <= 1.001f)
                    return ShopText.PriceNote(row, shop, _theme.MarkupReasonText, _theme.ZeroMarkupReasonText);
                if (row.HasPriceMarkup)
                    return "+" + row.MarkupOrDiscountPercent + "% " + _theme.MarkupReasonText;
                if (!row.HasPriceDiscount && shop != null && shop.BuyMarkupMultiplier <= 1.001f)
                    return _theme.ZeroMarkupReasonText;
            }
            return ShopText.PriceNote(row, shop, _theme.MarkupReasonText, _theme.ZeroMarkupReasonText);
        }

        private static string GetRowKey(UniversalShopRowModel row)
        {
            if (row == null) return string.Empty;
            return row.Mode == ShopModeTab.BuyBack
                ? $"bb_{row.BuybackIndex}_{row.ItemId}"
                : $"{(int)row.Mode}_{row.ItemId}";
        }

        private static Color GetRarityColor(EquipmentRarityTier tier, ItemDefinition def)
        {
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return new Color(BossUniqueItemRules.GoldAccentR, BossUniqueItemRules.GoldAccentG, BossUniqueItemRules.GoldAccentB, 1f);
            return GetRarityColor(tier);
        }

        private static Color GetRarityColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return new Color(0.42f, 0.78f, 1f);
                case EquipmentRarityTier.Epic: return new Color(0.78f, 0.52f, 1f);
                case EquipmentRarityTier.Legendary: return new Color(1f, 0.78f, 0.30f);
                case EquipmentRarityTier.UltraLegendary: return new Color(1f, 0.46f, 0.34f);
                case EquipmentRarityTier.Unique: return new Color(0.32f, 0.96f, 0.90f);
                case EquipmentRarityTier.BossUnique: return new Color(BossUniqueItemRules.GoldAccentR, BossUniqueItemRules.GoldAccentG, BossUniqueItemRules.GoldAccentB, 1f);
                default: return new Color(0.78f, 0.76f, 0.72f);
            }
        }

        private static Color GetRarityBorderColor(EquipmentRarityTier tier, ItemDefinition def)
        {
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 0.98f);
            return GetRarityBorderColor(tier);
        }

        private static Color GetRarityBorderColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return new Color(0.30f, 0.60f, 0.88f, 0.95f);
                case EquipmentRarityTier.Epic: return new Color(0.64f, 0.34f, 0.84f, 0.95f);
                case EquipmentRarityTier.Legendary: return new Color(0.92f, 0.68f, 0.24f, 0.95f);
                case EquipmentRarityTier.UltraLegendary: return new Color(0.94f, 0.36f, 0.26f, 0.95f);
                case EquipmentRarityTier.Unique: return new Color(0.28f, 0.88f, 0.86f, 0.95f);
                case EquipmentRarityTier.BossUnique: return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 0.98f);
                default: return new Color(0.54f, 0.46f, 0.34f, 0.92f);
            }
        }

        private static void StretchFill(VisualElement el)
        {
            el.style.position = Position.Absolute;
            el.style.left = 0; el.style.top = 0; el.style.right = 0; el.style.bottom = 0;
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width; el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width; el.style.borderRightWidth = width;
            el.style.borderTopColor = color; el.style.borderBottomColor = color;
            el.style.borderLeftColor = color; el.style.borderRightColor = color;
        }

        private static void SetRadius(VisualElement el, float radius)
        {
            el.style.borderTopLeftRadius = radius; el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius; el.style.borderBottomRightRadius = radius;
        }
    }
}
