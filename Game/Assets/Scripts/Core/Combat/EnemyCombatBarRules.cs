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
        public const float DefaultOverheadMinDepth = 0.1f;
        public const float DefaultOverheadMaxDepth = 75f;
        public const float DefaultOverheadMaxDistanceMeters = 28f;
        public const float DefaultTargetedOverheadMaxDistanceMeters = 36f;

        /// <summary>
        /// Todo inimigo ativamente em combate (perseguindo/atacando/aggro), focado, sob o cursor
        /// ou recentemente atingido exibe sua barra de vida sobre a cabeça.
        /// </summary>
        public static bool ShouldShowOverheadBar(bool isInCombat, float showBarTimer, bool isHovered, bool isTargeted)
            => isInCombat || showBarTimer > 0f || isHovered || isTargeted;

        /// <summary>
        /// Versão com guarda completa de estado e distância: oculta barra se o inimigo estiver morto/inativo,
        /// herói caído/menu/modal aberto, ou fora do alcance de combate/alvo — evitando barras presas fora da luta.
        /// </summary>
        public static bool ShouldShowOverheadBarWithContext(
            bool isAlive,
            bool isVisibleInHierarchy,
            bool heroUnavailableOrMenuOpen,
            bool isInCombat,
            float showBarTimer,
            bool isHovered,
            bool isTargeted,
            float distanceMeters,
            float maxCombatDistance = DefaultOverheadMaxDistanceMeters,
            float maxTargetedDistance = DefaultTargetedOverheadMaxDistanceMeters)
        {
            if (!isAlive || !isVisibleInHierarchy || heroUnavailableOrMenuOpen) return false;
            if (!ShouldShowOverheadBar(isInCombat, showBarTimer, isHovered, isTargeted)) return false;
            if (float.IsNaN(distanceMeters) || float.IsInfinity(distanceMeters) || distanceMeters < 0f) return false;
            float allowed = (isTargeted || isHovered) ? maxTargetedDistance : maxCombatDistance;
            if (allowed <= 0f || distanceMeters > allowed) return false;
            return true;
        }

        /// <summary>
        /// Valida se a âncora projetada em tela está à frente da câmera, finita, dentro do alcance de profundidade
        /// e dentro do viewport (com margem opcional) — impedindo que barras fora da tela sejam empurradas para a borda ou centro.
        /// </summary>
        public static bool IsScreenAnchorVisible(
            float screenX,
            float screenY,
            float screenZ,
            float viewportWidth,
            float viewportHeight,
            float marginPx = 0f,
            float minDepth = DefaultOverheadMinDepth,
            float maxDepth = DefaultOverheadMaxDepth)
        {
            if (float.IsNaN(screenX) || float.IsInfinity(screenX)) return false;
            if (float.IsNaN(screenY) || float.IsInfinity(screenY)) return false;
            if (float.IsNaN(screenZ) || float.IsInfinity(screenZ)) return false;
            if (viewportWidth <= 0f || viewportHeight <= 0f) return false;
            if (screenZ <= minDepth || screenZ > maxDepth) return false;
            if (screenX < -marginPx || screenX > viewportWidth + marginPx) return false;
            if (screenY < -marginPx || screenY > viewportHeight + marginPx) return false;
            return true;
        }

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

        // ===== Regras puras da Barra de Vida de Chefe (layout compacto AAA + textos organizados sem colisão) =====

        /// <summary>Dimensões nativas da textura hud_boss_hp_frame.png (1293×314).</summary>
        public const float EpicBossFrameNativeWidth = 1293f;
        public const float EpicBossFrameNativeHeight = 314f;

        /// <summary>Janela transparente real da cavidade de HP em hud_boss_hp_frame.png (sem vazar no trilho inferior).</summary>
        public const float EpicBossCavityX0 = 230f;
        public const float EpicBossCavityX1 = 1072f;
        public const float EpicBossCavityTop = 135f;
        public const float EpicBossCavityBottom = 235f;

        /// <summary>Y da ponta inferior visível da moldura (origem topo-esquerda) em hud_boss_hp_frame.png.</summary>
        public const float EpicBossFrameVisibleBottomY = 285f;

        /// <summary>Meia-largura máxima do corredor superior seguro (1920×1080) entre Party (esq.) e Minimapa (dir.).</summary>
        public const float MaxSafeTopCorridorHalfWidth = 340f;

        /// <summary>Tamanho compacto AAA da barra épica de chefe (41% mais estreita e 52% mais baixa que 1080×262).</summary>
        public const float EpicBossRootWidth = 640f;
        public const float EpicBossRootHeight = 126f;
        public const float EpicBossRootTopOffset = -6f;

        /// <summary>Dimensões compactas do trilho de Postura logo abaixo da moldura.</summary>
        public const float EpicBossPostureWidth = 356f;
        public const float EpicBossPostureHeight = 9f;

        /// <summary>
        /// Posição Y (em relação à âncora inferior do root da barra) para encaixar o topo do trilho de Postura
        /// exatamente 5px abaixo da ponta inferior visível da moldura — sem vão vazio nem sobreposição.
        /// </summary>
        public static float ComputeEpicBossPostureTopOffsetY()
            => EpicBossRootHeight * (EpicBossFrameNativeHeight - EpicBossFrameVisibleBottomY) / EpicBossFrameNativeHeight - 5f;

        /// <summary>Formata inteiro não-negativo com separador de milhar determinístico ("4.492" em PT, "4,492" em EN).</summary>
        public static string FormatNumberGrouped(int value, bool english = false)
        {
            int clamped = value < 0 ? 0 : value;
            string raw = clamped.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int len = raw.Length;
            if (len <= 3) return raw;

            char sep = english ? ',' : '.';
            var sb = new StringBuilder(len + (len - 1) / 3);
            int firstGroup = len % 3;
            if (firstGroup == 0) firstGroup = 3;
            sb.Append(raw, 0, firstGroup);
            for (int i = firstGroup; i < len; i += 3)
            {
                sb.Append(sep);
                sb.Append(raw, i, 3);
            }
            return sb.ToString();
        }

        /// <summary>Formata o valor de HP direito-alinhado da barra de chefe/alvo: "4.492 / 4.492 (100%)" (PT) ou "4,492 / 4,492 (100%)" (EN).</summary>
        public static string FormatBossHpText(int currentHp, int maxHp, bool english = false)
        {
            int cur = currentHp < 0 ? 0 : currentHp;
            int max = maxHp < 1 ? 1 : maxHp;
            if (cur > max) cur = max;
            int pct = (int)Math.Round(cur * 100.0 / max);
            if (pct < 0) pct = 0;
            else if (pct > 100) pct = 100;
            return $"{FormatNumberGrouped(cur, english)} / {FormatNumberGrouped(max, english)} ({pct}%)";
        }

        /// <summary>Formata o cabeçalho centralizado de patente/nível/fase: "✦  CHEFE  ·  Nv. 10  ·  Fase I  ✦".</summary>
        public static string FormatBossHeaderText(int level, string phaseLabel = null, bool english = false)
        {
            int lv = level < 1 ? 1 : level;
            string rank = english ? "BOSS" : "CHEFE";
            string lvTag = english ? "Lv." : "Nv.";
            string phasePart = string.IsNullOrWhiteSpace(phaseLabel) ? string.Empty : $"  ·  {phaseLabel.Trim()}";
            return $"✦  {rank}  ·  {lvTag} {lv}{phasePart}  ✦";
        }

        /// <summary>Limpa o nome do chefe (remove eventuais sufixos legados "· Nv."/"· Lv." e aplica reticências se exceder maxChars).</summary>
        public static string FormatBossDisplayName(string rawName, int maxChars = 44)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
            string name = rawName.Trim();

            int nvIdx = name.IndexOf("· Nv.", StringComparison.OrdinalIgnoreCase);
            if (nvIdx < 0) nvIdx = name.IndexOf("· Lv.", StringComparison.OrdinalIgnoreCase);
            if (nvIdx > 0) name = name.Substring(0, nvIdx).TrimEnd();

            if (maxChars >= 4 && name.Length > maxChars)
                return name.Substring(0, maxChars - 1).TrimEnd() + "…";
            return name;
        }
    }
}
