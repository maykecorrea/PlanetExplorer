using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regras puras (C# puro, testável em EditMode e .NET) para visibilidade, seleção de alvo
    /// e exibição de debuffs tanto na Barra de Vida Superior (<c>CombatTargetHeaderHud</c>) quanto
    /// nas barras compactas sobre a cabeça de cada monstro em combate (Khar-Dûn e Vael-Mora).
    /// </summary>
    public static class EnemyCombatBarRules
    {
        public const int MaxHeaderDebuffSlots = 8;
        public const int MaxOverheadDebuffSlots = 5;

        /// <summary>
        /// Todo inimigo ativamente em combate (perseguindo/atacando/aggro), focado, sob o cursor
        /// ou recentemente atingido exibe sua barra de vida sobre a cabeça.
        /// </summary>
        public static bool ShouldShowOverheadBar(bool isInCombat, float showBarTimer, bool isHovered, bool isTargeted)
            => isInCombat || showBarTimer > 0f || isHovered || isTargeted;

        /// <summary>
        /// Exibe o nome + nível acima da barra sobre a cabeça quando o inimigo está em combate ativo,
        /// selecionado como alvo ou sob o cursor.
        /// </summary>
        public static bool ShouldShowOverheadNameplate(bool isInCombat, bool isHovered, bool isTargeted)
            => isInCombat || isHovered || isTargeted;

        /// <summary>
        /// Seleciona qual inimigo ocupa a Barra de Vida Superior (<c>CombatTargetHeaderHud</c>) em combate:
        /// 1º Alvo travado/clicado → 2º Sob o mouse → 3º Inimigo engajado mais próximo → 4º Inimigo recentemente atingido.
        /// Retorna -1 quando fora de combate e sem hover.
        /// </summary>
        public static int SelectPriorityTargetIndex(int lockedIdx, int hoveredIdx, int nearestEngagedIdx, int nearestDamagedIdx)
        {
            if (lockedIdx >= 0) return lockedIdx;
            if (hoveredIdx >= 0) return hoveredIdx;
            if (nearestEngagedIdx >= 0) return nearestEngagedIdx;
            if (nearestDamagedIdx >= 0) return nearestDamagedIdx;
            return -1;
        }

        /// <summary>Retorna true para efeitos negativos (debuffs); false para None e buffs positivos.</summary>
        public static bool IsDebuffStatus(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.None:
                case StatusEffectType.Haste:
                case StatusEffectType.Shield:
                case StatusEffectType.Protect:
                case StatusEffectType.Shell:
                case StatusEffectType.Regen:
                case StatusEffectType.Reraise:
                case StatusEffectType.Reflect:
                case StatusEffectType.Float:
                case StatusEffectType.Invisible:
                case StatusEffectType.Faith:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Ordem determinística de leitura na fileira de debuffs (menor = mais à esquerda):
        /// controle pesado primeiro, depois DoTs e enfraquecimentos, e por último eventuais buffs.
        /// </summary>
        public static int StatusDisplayPriority(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Doom: return 0;
                case StatusEffectType.Petrify: return 1;
                case StatusEffectType.Stop: return 2;
                case StatusEffectType.Stun: return 3;
                case StatusEffectType.Sleep: return 4;
                case StatusEffectType.Charm: return 5;
                case StatusEffectType.Confuse: return 6;
                case StatusEffectType.Immobilize: return 7;
                case StatusEffectType.Disable: return 8;
                case StatusEffectType.Silence: return 9;
                case StatusEffectType.Blind: return 10;
                case StatusEffectType.Berserk: return 11;
                case StatusEffectType.Toad: return 12;
                case StatusEffectType.Undead: return 13;
                case StatusEffectType.Slow: return 14;
                case StatusEffectType.Burn: return 15;
                case StatusEffectType.Poison: return 16;
                case StatusEffectType.Pressagio: return 17;
                case StatusEffectType.Atheist: return 18;
                // Buffs após todos os debuffs
                case StatusEffectType.Reraise: return 50;
                case StatusEffectType.Shield: return 51;
                case StatusEffectType.Protect: return 52;
                case StatusEffectType.Shell: return 53;
                case StatusEffectType.Reflect: return 54;
                case StatusEffectType.Haste: return 55;
                case StatusEffectType.Regen: return 56;
                case StatusEffectType.Faith: return 57;
                case StatusEffectType.Float: return 58;
                case StatusEffectType.Invisible: return 59;
                default: return 100 + (int)type;
            }
        }

        /// <summary>
        /// Coleta, deduplica (mantendo maior duração restante) e ordena por prioridade os status ativos
        /// para exibição nas barras de combate, reutilizando <paramref name="destination"/> sem alocar lixo por frame.
        /// </summary>
        public static void CollectActiveStatusesForHud(
            IList<ActiveStatusEffect> source,
            List<ActiveStatusEffect> destination,
            int maxSlots,
            bool debuffsOnly = false)
        {
            if (destination == null) return;
            destination.Clear();
            if (source == null || maxSlots <= 0) return;

            for (int i = 0; i < source.Count; i++)
            {
                var st = source[i];
                if (st == null || st.Type == StatusEffectType.None || st.RemainingSeconds <= 0f) continue;
                if (debuffsOnly && !IsDebuffStatus(st.Type)) continue;

                int existingIdx = -1;
                for (int j = 0; j < destination.Count; j++)
                {
                    if (destination[j].Type == st.Type)
                    {
                        existingIdx = j;
                        break;
                    }
                }

                if (existingIdx >= 0)
                {
                    if (st.RemainingSeconds > destination[existingIdx].RemainingSeconds)
                        destination[existingIdx] = st;
                }
                else
                {
                    destination.Add(st);
                }
            }

            // Insertion sort determinístico (lista pequena <= ~10 itens, zero alocação de delegate/GC)
            for (int i = 1; i < destination.Count; i++)
            {
                var key = destination[i];
                int keyPrio = StatusDisplayPriority(key.Type);
                int j = i - 1;
                while (j >= 0)
                {
                    int curPrio = StatusDisplayPriority(destination[j].Type);
                    if (curPrio > keyPrio || (curPrio == keyPrio && destination[j].RemainingSeconds < key.RemainingSeconds))
                    {
                        destination[j + 1] = destination[j];
                        j--;
                    }
                    else
                    {
                        break;
                    }
                }
                destination[j + 1] = key;
            }

            if (destination.Count > maxSlots)
                destination.RemoveRange(maxSlots, destination.Count - maxSlots);
        }

        /// <summary>Nome curto legível em PT-BR ou EN para o resumo de debuffs abaixo da barra de vida.</summary>
        public static string FormatShortStatusName(StatusEffectType type, bool english = false)
        {
            switch (type)
            {
                case StatusEffectType.Burn: return english ? "BURN" : "QUEIMADURA";
                case StatusEffectType.Poison: return english ? "POISON" : "VENENO";
                case StatusEffectType.Slow: return english ? "SLOW" : "LENTIDÃO";
                case StatusEffectType.Stun: return english ? "STUN" : "ATORDOADO";
                case StatusEffectType.Stop: return english ? "STOP" : "ESTASE";
                case StatusEffectType.Sleep: return english ? "SLEEP" : "SONO";
                case StatusEffectType.Petrify: return english ? "PETRIFY" : "PETRIFICADO";
                case StatusEffectType.Immobilize: return english ? "ROOT" : "IMOBILIZADO";
                case StatusEffectType.Disable: return english ? "DISABLE" : "TRAVADO";
                case StatusEffectType.Silence: return english ? "SILENCE" : "SILÊNCIO";
                case StatusEffectType.Blind: return english ? "BLIND" : "CEGUEIRA";
                case StatusEffectType.Confuse: return english ? "CONFUSE" : "CONFUSO";
                case StatusEffectType.Berserk: return english ? "BERSERK" : "FÚRIA";
                case StatusEffectType.Charm: return english ? "CHARM" : "SEDUÇÃO";
                case StatusEffectType.Doom: return english ? "DOOM" : "SENTENÇA";
                case StatusEffectType.Toad: return english ? "TOAD" : "MUTAÇÃO";
                case StatusEffectType.Undead: return english ? "UNDEAD" : "NECRO";
                case StatusEffectType.Atheist: return english ? "NULL" : "SEM SINAL";
                case StatusEffectType.Pressagio: return english ? "OMEN -25%" : "PRESSÁGIO -25%";
                case StatusEffectType.Haste: return english ? "HASTE" : "ACELERADO";
                case StatusEffectType.Protect: return english ? "PROTECT" : "PROTEÇÃO";
                case StatusEffectType.Shell: return english ? "SHELL" : "ESCUDO ARCANO";
                case StatusEffectType.Regen: return english ? "REGEN" : "REGEN";
                case StatusEffectType.Shield: return english ? "SHIELD" : "ESCUDO";
                case StatusEffectType.Reflect: return english ? "REFLECT" : "REFLEXO";
                case StatusEffectType.Reraise: return english ? "RERAISE" : "REVIVER";
                case StatusEffectType.Float: return english ? "FLOAT" : "FLUTUAR";
                case StatusEffectType.Invisible: return english ? "INVIS" : "INVISÍVEL";
                case StatusEffectType.Faith: return english ? "FAITH" : "FÉ";
                default: return type.ToString().ToUpperInvariant();
            }
        }

        /// <summary>Cor hexadecimal oficial da paleta de elementos/status (idêntica ao StatusEffectIconCatalog).</summary>
        public static string StatusAccentHex(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn:
                    return "#FF6B35"; // Fogo
                case StatusEffectType.Slow:
                case StatusEffectType.Stop:
                case StatusEffectType.Sleep:
                case StatusEffectType.Petrify:
                case StatusEffectType.Float:
                    return "#52D6FF"; // Gelo / Tempo
                case StatusEffectType.Poison:
                case StatusEffectType.Toad:
                case StatusEffectType.Undead:
                    return "#7AE552"; // Veneno
                case StatusEffectType.Stun:
                case StatusEffectType.Confuse:
                case StatusEffectType.Disable:
                case StatusEffectType.Blind:
                case StatusEffectType.Haste:
                    return "#B894FF"; // Raio
                case StatusEffectType.Doom:
                case StatusEffectType.Charm:
                case StatusEffectType.Immobilize:
                case StatusEffectType.Silence:
                case StatusEffectType.Pressagio:
                case StatusEffectType.Atheist:
                case StatusEffectType.Shell:
                case StatusEffectType.Reflect:
                case StatusEffectType.Faith:
                case StatusEffectType.Invisible:
                    return "#EA78FF"; // Cósmico
                case StatusEffectType.Regen:
                case StatusEffectType.Reraise:
                    return "#38E89E"; // Cura
                default:
                    return "#F2E9DC"; // Físico
            }
        }

        /// <summary>
        /// Monta texto resumido colorido dos status ativos para ficar logo abaixo dos ícones de debuff
        /// na Barra Superior de Combate (ex.: "QUEIMADURA 5s · LENTIDÃO 3s").
        /// </summary>
        public static string FormatStatusSummaryRichText(IList<ActiveStatusEffect> sortedStatuses, int maxEntries = 4, bool english = false)
        {
            if (sortedStatuses == null || sortedStatuses.Count == 0 || maxEntries <= 0)
                return string.Empty;

            var sb = new StringBuilder(96);
            int shown = 0;
            for (int i = 0; i < sortedStatuses.Count && shown < maxEntries; i++)
            {
                var st = sortedStatuses[i];
                if (st == null || st.Type == StatusEffectType.None || st.RemainingSeconds <= 0f) continue;

                if (shown > 0) sb.Append("  <color=#8C9AB0>·</color>  ");
                int sec = Math.Max(1, (int)Math.Ceiling(st.RemainingSeconds));
                sb.Append("<color=").Append(StatusAccentHex(st.Type)).Append("><b>")
                  .Append(FormatShortStatusName(st.Type, english))
                  .Append("</b> ").Append(sec).Append("s</color>");
                shown++;
            }

            int extra = 0;
            for (int i = 0; i < sortedStatuses.Count; i++)
            {
                var st = sortedStatuses[i];
                if (st != null && st.Type != StatusEffectType.None && st.RemainingSeconds > 0f) extra++;
            }
            if (extra > shown)
                sb.Append("  <color=#D8E4F8>+").Append(extra - shown).Append("</color>");

            return sb.ToString();
        }
    }
}
