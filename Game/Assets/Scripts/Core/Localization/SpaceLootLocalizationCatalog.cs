using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catalogo puro de localizacao nos 7 idiomas oficiais (BR, PT, EN, FR, AL, CH, AR)
    /// para notificacoes de saque espacial direto na mochila, transbordo e blueprints.
    /// Zero dependencias de engine, zero emojis/glifos proibidos e zero Arabic Presentation Forms.
    /// </summary>
    public static class SpaceLootLocalizationCatalog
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

        public static IReadOnlyList<GameLanguage> AllLanguages => SupportedLanguages;

        public static string FormatDirectToBagHeader(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "SAQUE DIRETO NA MOCHILA";
                case GameLanguage.PT: return "SAQUE DIRETO NA MOCHILA";
                case GameLanguage.EN: return "LOOT SENT TO BACKPACK";
                case GameLanguage.FR: return "BUTIN AJOUTÉ AU SAC";
                case GameLanguage.AL: return "BEUTE DIREKT IM RUCKSACK";
                case GameLanguage.CH: return "战利品已直接放入背包";
                case GameLanguage.AR: return "تم إرسال الغنيمة مباشرة إلى الحقيبة";
                default:              return "SAQUE DIRETO NA MOCHILA";
            }
        }

        public static string FormatOverflowWarning(GameLanguage lang, int overflowCount)
        {
            int n = Math.Max(0, overflowCount);
            switch (lang)
            {
                case GameLanguage.BR:
                    return n == 1
                        ? "Mochila cheia: 1 item enviado ao Correio de Transbordo."
                        : $"Mochila cheia: {n} itens enviados ao Correio de Transbordo.";
                case GameLanguage.PT:
                    return n == 1
                        ? "Mochila cheia: 1 item enviado para o Correio de Transbordo."
                        : $"Mochila cheia: {n} itens enviados para o Correio de Transbordo.";
                case GameLanguage.EN:
                    return n == 1
                        ? "Backpack full: 1 item sent to Overflow Mailbox."
                        : $"Backpack full: {n} items sent to Overflow Mailbox.";
                case GameLanguage.FR:
                    return n == 1
                        ? "Sac plein : 1 objet envoyé à la boîte de débordement."
                        : $"Sac plein : {n} objets envoyés à la boîte de débordement.";
                case GameLanguage.AL:
                    return n == 1
                        ? "Rucksack voll: 1 Objekt an das Überlauf-Postfach gesendet."
                        : $"Rucksack voll: {n} Objekte an das Überlauf-Postfach gesendet.";
                case GameLanguage.CH:
                    return $"背包已满：{n} 件物品已送至溢出邮箱。";
                case GameLanguage.AR:
                    return n == 1
                        ? "الحقيبة ممتلئة: تم إرسال عنصر واحد إلى بريد الفائض."
                        : $"الحقيبة ممتلئة: تم إرسال {n} عناصر إلى بريد الفائض.";
                default:
                    return n == 1
                        ? "Mochila cheia: 1 item enviado ao Correio de Transbordo."
                        : $"Mochila cheia: {n} itens enviados ao Correio de Transbordo.";
            }
        }

        public static string FormatBlueprintObtained(
            GameLanguage lang,
            string bpName,
            bool unlockedNow,
            bool overflowed)
        {
            string name = string.IsNullOrWhiteSpace(bpName) ? DefaultBlueprintName(lang) : bpName.Trim();
            switch (lang)
            {
                case GameLanguage.BR:
                    if (unlockedNow && !overflowed) return $"Projeto obtido e desbloqueado: {name}";
                    if (unlockedNow && overflowed) return $"Projeto desbloqueado: {name} (cópia no Correio de Transbordo)";
                    if (overflowed) return $"Projeto obtido: {name} (enviado ao Correio de Transbordo)";
                    return $"Projeto obtido: {name}";

                case GameLanguage.PT:
                    if (unlockedNow && !overflowed) return $"Projeto obtido e desbloqueado: {name}";
                    if (unlockedNow && overflowed) return $"Projeto desbloqueado: {name} (cópia no Correio de Transbordo)";
                    if (overflowed) return $"Projeto obtido: {name} (enviado para o Correio de Transbordo)";
                    return $"Projeto obtido: {name}";

                case GameLanguage.EN:
                    if (unlockedNow && !overflowed) return $"Blueprint obtained and unlocked: {name}";
                    if (unlockedNow && overflowed) return $"Blueprint unlocked: {name} (copy sent to Overflow Mailbox)";
                    if (overflowed) return $"Blueprint obtained: {name} (sent to Overflow Mailbox)";
                    return $"Blueprint obtained: {name}";

                case GameLanguage.FR:
                    if (unlockedNow && !overflowed) return $"Plan obtenu et débloqué : {name}";
                    if (unlockedNow && overflowed) return $"Plan débloqué : {name} (copie dans la boîte de débordement)";
                    if (overflowed) return $"Plan obtenu : {name} (envoyé à la boîte de débordement)";
                    return $"Plan obtenu : {name}";

                case GameLanguage.AL:
                    if (unlockedNow && !overflowed) return $"Bauplan erhalten und freigeschaltet: {name}";
                    if (unlockedNow && overflowed) return $"Bauplan freigeschaltet: {name} (Kopie im Überlauf-Postfach)";
                    if (overflowed) return $"Bauplan erhalten: {name} (an das Überlauf-Postfach gesendet)";
                    return $"Bauplan erhalten: {name}";

                case GameLanguage.CH:
                    if (unlockedNow && !overflowed) return $"已获得并解锁蓝图：{name}";
                    if (unlockedNow && overflowed) return $"已解锁蓝图：{name}（副本已送至溢出邮箱）";
                    if (overflowed) return $"已获得蓝图：{name}（已送至溢出邮箱）";
                    return $"已获得蓝图：{name}";

                case GameLanguage.AR:
                    if (unlockedNow && !overflowed) return $"تم الحصول على المخطط وفتحه: {name}";
                    if (unlockedNow && overflowed) return $"تم فتح المخطط: {name} (نسخة في بريد الفائض)";
                    if (overflowed) return $"تم الحصول على المخطط: {name} (أرسل إلى بريد الفائض)";
                    return $"تم الحصول على المخطط: {name}";

                default:
                    if (unlockedNow && !overflowed) return $"Projeto obtido e desbloqueado: {name}";
                    if (unlockedNow && overflowed) return $"Projeto desbloqueado: {name} (cópia no Correio de Transbordo)";
                    if (overflowed) return $"Projeto obtido: {name} (enviado ao Correio de Transbordo)";
                    return $"Projeto obtido: {name}";
            }
        }

        public static string FormatLootSummaryToast(GameLanguage lang, int addedCount, int overflowCount)
        {
            int added = Math.Max(0, addedCount);
            int overflow = Math.Max(0, overflowCount);

            if (added == 0 && overflow > 0)
                return FormatOverflowWarning(lang, overflow);

            switch (lang)
            {
                case GameLanguage.BR:
                    if (added > 0 && overflow > 0) return $"{added} na mochila | {overflow} no Correio de Transbordo";
                    if (added == 1) return "1 item adicionado à mochila.";
                    if (added > 1) return $"{added} itens adicionados à mochila.";
                    return "Nenhum item de saque recebido.";

                case GameLanguage.PT:
                    if (added > 0 && overflow > 0) return $"{added} na mochila | {overflow} no Correio de Transbordo";
                    if (added == 1) return "1 item adicionado à mochila.";
                    if (added > 1) return $"{added} itens adicionados à mochila.";
                    return "Nenhum item de saque recebido.";

                case GameLanguage.EN:
                    if (added > 0 && overflow > 0) return $"{added} to backpack | {overflow} to Overflow Mailbox";
                    if (added == 1) return "1 item added to backpack.";
                    if (added > 1) return $"{added} items added to backpack.";
                    return "No loot items received.";

                case GameLanguage.FR:
                    if (added > 0 && overflow > 0) return $"{added} dans le sac | {overflow} en débordement";
                    if (added == 1) return "1 objet ajouté au sac.";
                    if (added > 1) return $"{added} objets ajoutés au sac.";
                    return "Aucun butin reçu.";

                case GameLanguage.AL:
                    if (added > 0 && overflow > 0) return $"{added} im Rucksack | {overflow} im Überlauf-Postfach";
                    if (added == 1) return "1 Objekt im Rucksack erhalten.";
                    if (added > 1) return $"{added} Objekte im Rucksack erhalten.";
                    return "Keine Beute erhalten.";

                case GameLanguage.CH:
                    if (added > 0 && overflow > 0) return $"{added} 件已放入背包 | {overflow} 件已送至溢出邮箱";
                    if (added > 0) return $"已将 {added} 件物品放入背包。";
                    return "未获得战利品。";

                case GameLanguage.AR:
                    if (added > 0 && overflow > 0) return $"{added} في الحقيبة | {overflow} في بريد الفائض";
                    if (added == 1) return "تمت إضافة عنصر واحد إلى الحقيبة.";
                    if (added > 1) return $"تمت إضافة {added} عناصر إلى الحقيبة.";
                    return "لم يتم استلام أي غنيمة.";

                default:
                    if (added > 0 && overflow > 0) return $"{added} na mochila | {overflow} no Correio de Transbordo";
                    if (added == 1) return "1 item adicionado à mochila.";
                    if (added > 1) return $"{added} itens adicionados à mochila.";
                    return "Nenhum item de saque recebido.";
            }
        }

        private static string DefaultBlueprintName(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "Projeto de Nave";
                case GameLanguage.PT: return "Projeto de Nave";
                case GameLanguage.EN: return "Ship Blueprint";
                case GameLanguage.FR: return "Plan de vaisseau";
                case GameLanguage.AL: return "Schiffsbauplan";
                case GameLanguage.CH: return "飞船蓝图";
                case GameLanguage.AR: return "مخطط سفينة";
                default:              return "Projeto de Nave";
            }
        }
    }
}
