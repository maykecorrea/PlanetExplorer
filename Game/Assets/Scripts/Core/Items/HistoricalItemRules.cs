using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Localization;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Camada "HISTÓRICO / ÚNICO" (itens históricos da história) + regra de proteção compartilhada com os Pets.
    ///
    /// Itens históricos: os 7 Cristais do Destino, o Cristal da Gênese Viva, a Espada do Destino, o Anel das Dimensões
    /// (relíquia real de ANU), as chaves/memórias de Vael-Mora e os 7 fragmentos legados frag_0X.
    /// Pets: mantêm o próprio rótulo de Pet, mas seguem as mesmas regras.
    ///
    /// Regras (dado/regra, para qualquer UI herdar): nunca aparecem nas listas de compra/venda/recompra das lojas,
    /// nunca entram em "Vender sucata", não podem ser vendidos, descartados nem negociados e não exibem preço de venda.
    /// Não é um novo valor de <see cref="EquipmentRarityTier"/> (o enum já usa "Unique" = T6 das Armas Únicas e escala
    /// atributos/encaixes); é uma camada de apresentação + bloqueio por cima da raridade.
    /// </summary>
    public static class HistoricalItemRules
    {
        public const string TierLabelPt = "HISTÓRICO / ÚNICO";
        public const string TierLabelEn = "HISTORICAL / UNIQUE";
        public const string NoteNoSellPt = "Não pode ser vendido ou descartado";
        public const string NoteNoSellEn = "Cannot be sold or discarded";

        /// <summary>Cor AAA exclusiva (Rosa-Quartzo Astral Imperial): #FF78C8.</summary>
        public const float ColorR = 1.00f, ColorG = 0.47f, ColorB = 0.78f;
        /// <summary>Ouro Champanhe Soberano usado no contorno/brilho do selo histórico: #FFE285.</summary>
        public const float AccentR = 1.00f, AccentG = 0.89f, AccentB = 0.52f;
        public const string HexPrimary = "#FF78C8";
        public const string HexAccent = "#FFE285";

        private static readonly HashSet<string> HistoricalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            DestinyCrystalGems.SwordOfDestinyItemId,           // Espada do Destino
            "relic_dimensional_ring",                          // Anel que Conecta as Dimensões [Relíquia Real de ANU]
            "relic_cristal_genese_viva",                       // Cristal da Gênese Viva (1º Boss)
            "relic_mapa_eclipse",                              // Mapa do Santuário do Eclipse (Cap. VII)
            "relic_sextante_vivo",                             // Sextante Vivo (Cap. IX)
            "wpn_leg_grao_arquiteto",                          // Lâmina do Arquiteto Supremo — Asa de ANU (espada única do Valerius Korr)
            "key_anel_dimensional", "key_memoria_intacta_anu",
            "key_vaelmora_chave_1_arvore", "key_vaelmora_chave_2_serpente", "key_vaelmora_chave_3_slime",
            "frag_01_materia", "frag_02_vida", "frag_03_energia", "frag_04_mente", "frag_05_tempo", "frag_06_espaco", "frag_07_convergencia",
        };

        /// <summary>Ids históricos fixos (sem os Cristais do Destino, que vêm do DestinyCrystalCatalog).</summary>
        public static IEnumerable<string> FixedHistoricalIds => HistoricalIds;

        /// <summary>Marca o item como histórico/pet no registro do catálogo (ItemCatalog.Add) e garante peso 0.</summary>
        public static void ApplyFlags(ItemDefinition def)
        {
            if (def == null) return;
            if (IsPet(def))
            {
                def.Weight = 0f;
                def.MaxStack = 1;
            }
            if (string.IsNullOrEmpty(def.Id)) return;
            if (HistoricalIds.Contains(def.Id) || def.Id.StartsWith("frag_0", StringComparison.OrdinalIgnoreCase) || DestinyCrystalGems.IsDestinyCrystal(def.Id))
            {
                def.IsStoryBound = true;
                def.Weight = 0f;
            }
            else if (def.IsStoryBound)
            {
                def.Weight = 0f;
            }
        }

        private static ItemDefinition ResolveItemDef(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            return ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
        }

        public static bool IsHistorical(ItemDefinition def) => def != null && def.IsStoryBound;
        public static bool IsHistorical(string itemId) => IsHistorical(ResolveItemDef(itemId));

        public static bool IsPet(ItemDefinition def) => def != null && def.EquipSlot == EquipmentSlot.Pet;

        /// <summary>Arma Única de Herói (Tier 6): protegida contra venda, descarte, desmontagem, sacrifício e listagem.</summary>
        public static bool IsUniqueHeroWeapon(ItemDefinition def) => UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(def);

        /// <summary>Histórico, Pet ou Arma Única de Herói: protegido contra venda, descarte e listagem em lojas.</summary>
        public static bool IsProtected(ItemDefinition def) => IsHistorical(def) || IsPet(def) || IsUniqueHeroWeapon(def);
        public static bool IsProtected(string itemId) => IsProtected(ResolveItemDef(itemId));

        public static bool CanSell(ItemDefinition def) => def != null && !IsProtected(def);
        public static bool CanDiscard(ItemDefinition def) => def != null && !IsProtected(def);
        /// <summary>Pode aparecer em lista de loja (compra, venda ou recompra)?</summary>
        public static bool CanListInShop(ItemDefinition def) => def != null && !IsProtected(def);

        public static string TierLabel(bool pt) => TierLabel(pt ? GameLanguage.BR : GameLanguage.EN);
        public static string NoSellNote(bool pt) => NoSellNote(pt ? GameLanguage.BR : GameLanguage.EN);

        public static string TierLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return TierLabelPt;
                case GameLanguage.EN: return TierLabelEn;
                case GameLanguage.FR: return "HISTORIQUE / UNIQUE";
                case GameLanguage.AL: return "HISTORISCH / EINZIGARTIG";
                case GameLanguage.CH: return "历史 / 唯一";
                case GameLanguage.AR: return "تاريخي / فريد";
                default:              return TierLabelPt;
            }
        }

        public static string NoSellNote(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return NoteNoSellPt;
                case GameLanguage.EN: return NoteNoSellEn;
                case GameLanguage.FR: return "Ne peut être ni vendu ni jeté";
                case GameLanguage.AL: return "Kann nicht verkauft oder weggeworfen werden";
                case GameLanguage.CH: return "无法出售或丢弃";
                case GameLanguage.AR: return "لا يمكن بيعه أو التخلص منه";
                default:              return NoteNoSellPt;
            }
        }

        private static string ResolveLocalizedRefusalItemName(ItemDefinition def, GameLanguage lang)
        {
            if (def == null) return "?";
            if (IsPet(def))
            {
                string petName = PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang);
                return !string.IsNullOrWhiteSpace(petName) ? petName : (def.Name ?? "?");
            }
            if (!string.IsNullOrEmpty(def.Id) && (HistoricalIds.Contains(def.Id)
                || def.Id.StartsWith("frag_0", StringComparison.OrdinalIgnoreCase)
                || DestinyCrystalGems.IsDestinyCrystal(def.Id)))
            {
                string histName = HistoricalInventoryLocalization.GetItemName(def, lang);
                if (!string.IsNullOrWhiteSpace(histName))
                    return histName;
            }
            string raw = def.Name ?? "?";
            if (lang == GameLanguage.BR || string.IsNullOrWhiteSpace(def.Name))
                return raw;
            string translated = MultiLanguageTextCatalog.Translate(raw, lang);
            return !string.IsNullOrWhiteSpace(translated) ? translated : raw;
        }

        /// <summary>Mensagem de recusa (venda) em PT/EN.</summary>
        public static string SellRefusal(ItemDefinition def, bool pt) => SellRefusal(def, pt ? GameLanguage.BR : GameLanguage.EN);

        /// <summary>Mensagem de recusa (venda) nos 7 idiomas oficiais.</summary>
        public static string SellRefusal(ItemDefinition def, GameLanguage lang)
        {
            string n = ResolveLocalizedRefusalItemName(def, lang);
            if (IsPet(def))
            {
                switch (lang)
                {
                    case GameLanguage.BR:
                    case GameLanguage.PT: return $"{n} é um Pet companheiro e não pode ser vendido.";
                    case GameLanguage.EN: return $"{n} is a companion Pet and cannot be sold.";
                    case GameLanguage.FR: return $"{n} est un familier compagnon et ne peut pas être vendu.";
                    case GameLanguage.AL: return $"{n} ist ein Begleiter-Haustier und kann nicht verkauft werden.";
                    case GameLanguage.CH: return $"{n} 是伙伴宠物，无法出售。";
                    case GameLanguage.AR: return $"{n} مرافق ولا يمكن بيعه.";
                    default:              return $"{n} é um Pet companheiro e não pode ser vendido.";
                }
            }
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"{n} é um item histórico e não pode ser vendido.";
                case GameLanguage.EN: return $"{n} is a historical item and cannot be sold.";
                case GameLanguage.FR: return $"{n} est un objet historique et ne peut pas être vendu.";
                case GameLanguage.AL: return $"{n} ist ein historischer Gegenstand und kann nicht verkauft werden.";
                case GameLanguage.CH: return $"{n} 是历史物品，无法出售。";
                case GameLanguage.AR: return $"{n} عنصر تاريخي ولا يمكن بيعه.";
                default:              return $"{n} é um item histórico e não pode ser vendido.";
            }
        }

        /// <summary>Mensagem de recusa (descarte) em PT/EN.</summary>
        public static string DiscardRefusal(ItemDefinition def, bool pt) => DiscardRefusal(def, pt ? GameLanguage.BR : GameLanguage.EN);

        /// <summary>Mensagem de recusa (descarte) nos 7 idiomas oficiais.</summary>
        public static string DiscardRefusal(ItemDefinition def, GameLanguage lang)
        {
            string n = ResolveLocalizedRefusalItemName(def, lang);
            if (IsPet(def))
            {
                switch (lang)
                {
                    case GameLanguage.BR:
                    case GameLanguage.PT: return $"{n} é um Pet companheiro e não pode ser descartado.";
                    case GameLanguage.EN: return $"{n} is a companion Pet and cannot be discarded.";
                    case GameLanguage.FR: return $"{n} est un familier compagnon et ne peut pas être jeté.";
                    case GameLanguage.AL: return $"{n} ist ein Begleiter-Haustier und kann nicht weggeworfen werden.";
                    case GameLanguage.CH: return $"{n} 是伙伴宠物，无法丢弃。";
                    case GameLanguage.AR: return $"{n} مرافق ولا يمكن التخلص منه.";
                    default:              return $"{n} é um Pet companheiro e não pode ser descartado.";
                }
            }
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"{n} é um item histórico e não pode ser descartado.";
                case GameLanguage.EN: return $"{n} is a historical item and cannot be discarded.";
                case GameLanguage.FR: return $"{n} est un objet historique et ne peut pas être jeté.";
                case GameLanguage.AL: return $"{n} ist ein historischer Gegenstand und kann nicht weggeworfen werden.";
                case GameLanguage.CH: return $"{n} 是历史物品，无法丢弃。";
                case GameLanguage.AR: return $"{n} عنصر تاريخي ولا يمكن التخلص منه.";
                default:              return $"{n} é um item histórico e não pode ser descartado.";
            }
        }
    }
}
