using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core.Combat
{
    public enum CosmicToastKind
    {
        Achievement = 0,
        Sustenance = 1,
        Cosmic = 2,
        Forge = 3,
        Gems = 4,
        Combat = 5,
        Warning = 6
    }

    public sealed class CosmicToastParsedContent
    {
        public CosmicToastKind Kind;
        public string Kicker;
        public string Title;
        public string Subtitle;
        public string[] Chips;
        public string IconResourcePath;
    }

    public struct CosmicToastAnimationFrame
    {
        public float Opacity;
        public float TranslateY;
        public float Scale;
        public float Progress01;
    }

    /// <summary>
    /// Núcleo puro (Core) do Mini-Modal Cósmico de Notificações Transitórias:
    /// - Analisa qualquer mensagem de toast em estrutura limpa e escaneável (Kicker, Título, Subtítulo e Chips de atributos/valores);
    /// - Seleciona automaticamente a paleta temática e o ícone PNG transparente oficial (zero emoji / zero quadrado □);
    /// - Calcula a curva de animação suave (entrada ease-out, exibição estável com barra de tempo decrescente e saída fluida).
    /// </summary>
    public static class CosmicNotificationToastModel
    {
        public const int MaxVisibleToasts = 3;
        public const int MaxChipsPerToast = 4;
        public const float DefaultTopSafeOffsetPx = 140f;
        public const float EnterDurationSeconds = 0.22f;
        public const float ExitDurationSeconds = 0.30f;

        // Ícones PNG transparentes reais auditados em Game/Assets/Resources/Textures/UI/
        public const string IconAchievement = "Textures/UI/SaveSlots/icon_saveload_success_crest";
        public const string IconXp = "Textures/UI/panels/icon_xp";
        public const string IconSustenance = "Textures/UI/panels/icon_resource_organic";
        public const string IconCosmic = "Textures/UI/panels/icon_cosmic_ouros_emblem";
        public const string IconForge = "Textures/UI/panels/icon_anvil_hammer_forge";
        public const string IconGems = "Textures/UI/panels/icon_resource_mineral";
        public const string IconCombat = "Textures/UI/Hud/icon_auto_attack_sword_aaa";
        public const string IconWarning = "Textures/UI/Icons/icon_ui_warning_overload";

        private static readonly Regex TrailingParensRegex = new Regex(@"\s*\(([^()]{2,96})\)\s*([!\.]?)\s*$", RegexOptions.Compiled);

        /// <summary>
        /// styleHint mapeia 1:1 para CombatFeedbackStyle:
        /// 0=NormalDamage(Aviso/Erro), 1=CriticalDamage, 2=SkillchainBurst, 3=MagicBurst, 4=Heal, 5=AchievementToast.
        /// </summary>
        public static CosmicToastParsedContent Parse(string rawMessage, int styleHint, bool isEnglish)
        {
            string clean = (rawMessage ?? string.Empty).Trim();
            clean = clean.Replace("\r\n", " ").Replace("\n", " ");
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");

            // Remove símbolos ornamentais duplicados no início (o mini-modal já tem seu próprio medalhão PNG)
            clean = TrimLeadingOrnaments(clean);

            CosmicToastKind kind = ResolveKind(clean, styleHint);
            string kicker = ResolveDefaultKicker(kind, isEnglish);
            string iconPath = ResolveDefaultIcon(kind, clean);

            // 1. Extrai chips limpos de blocos entre parênteses no final, ex.: "(+22 Fome, +10 Sede)!"
            var chips = new List<string>();
            string working = clean;
            string trailingPunct = string.Empty;
            for (int guard = 0; guard < 2; guard++)
            {
                var m = TrailingParensRegex.Match(working);
                if (!m.Success) break;

                string inside = m.Groups[1].Value.Trim();
                if (!LooksLikeStatOrTagGroup(inside)) break;

                string punct = m.Groups[2].Value;
                if (string.IsNullOrEmpty(trailingPunct) && !string.IsNullOrEmpty(punct))
                    trailingPunct = punct;

                ExtractChipsFromGroup(inside, chips);
                working = working.Substring(0, m.Index).TrimEnd();
            }

            // 2. Se começar com um rótulo em CAIXA ALTA seguido de ":", promove esse rótulo para o Kicker
            string title = working;
            string subtitle = string.Empty;
            int colonIdx = title.IndexOf(':');
            if (colonIdx >= 4 && colonIdx <= 34)
            {
                string prefix = title.Substring(0, colonIdx).Trim();
                string remainder = title.Substring(colonIdx + 1).Trim();
                if (!string.IsNullOrEmpty(remainder) && IsUppercaseKicker(prefix))
                {
                    kicker = prefix;
                    title = remainder;
                }
            }

            // 3. Divide separador longo " — " em Título + Chip curto (ex.: "Nv. 3/5") ou Subtítulo
            int emDashIdx = title.IndexOf(" — ", StringComparison.Ordinal);
            if (emDashIdx > 0)
            {
                string left = title.Substring(0, emDashIdx).Trim();
                string right = title.Substring(emDashIdx + 3).Trim();
                if (!string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right))
                {
                    title = left;
                    if (right.Length <= 22 && chips.Count < MaxChipsPerToast
                        && !right.Contains(":"))
                    {
                        chips.Insert(0, right.TrimEnd('!', '.'));
                    }
                    else
                    {
                        subtitle = right;
                    }
                }
            }
            else if (title.Length > 52)
            {
                // Divide duas frases ("Frase 1! Frase 2.") para manter leitura ultralimpa em 2 níveis
                int splitIdx = FindSentenceSplitIndex(title);
                if (splitIdx > 8 && splitIdx < title.Length - 8)
                {
                    subtitle = title.Substring(splitIdx + 1).Trim();
                    title = title.Substring(0, splitIdx + 1).Trim();
                }
            }

            // Restaura pontuação final discreta apenas se não houver chips e não terminar com pontuação
            if (chips.Count == 0 && !string.IsNullOrEmpty(trailingPunct) && !string.IsNullOrEmpty(title))
            {
                char last = title[title.Length - 1];
                if (last != '!' && last != '.' && last != '?')
                    title += trailingPunct;
            }

            if (chips.Count > MaxChipsPerToast)
                chips.RemoveRange(MaxChipsPerToast, chips.Count - MaxChipsPerToast);

            return new CosmicToastParsedContent
            {
                Kind = kind,
                Kicker = kicker,
                Title = string.IsNullOrEmpty(title) ? clean : title,
                Subtitle = subtitle,
                Chips = chips.ToArray(),
                IconResourcePath = iconPath
            };
        }

        public static CosmicToastAnimationFrame EvaluateAnimation(float elapsedSeconds, float totalDurationSeconds)
        {
            float total = totalDurationSeconds > 0.25f ? totalDurationSeconds : 0.25f;
            float elapsed = elapsedSeconds < 0f ? 0f : (elapsedSeconds > total ? total : elapsedSeconds);
            float remaining = total - elapsed;

            float enter = Math.Min(EnterDurationSeconds, total * 0.35f);
            float exit = Math.Min(ExitDurationSeconds, total * 0.40f);

            float opacity = 1f;
            float translateY = 0f;
            float scale = 1f;

            if (elapsed < enter && enter > 0.001f)
            {
                float t = elapsed / enter;
                float easeOut = 1f - (1f - t) * (1f - t) * (1f - t);
                opacity = easeOut;
                translateY = -14f * (1f - easeOut);
                scale = 0.94f + 0.06f * easeOut;
            }
            else if (remaining < exit && exit > 0.001f)
            {
                float t = 1f - (remaining / exit); // 0 -> 1 durante a saída
                float easeIn = t * t;
                opacity = 1f - easeIn;
                translateY = -10f * easeIn;
                scale = 1f - 0.03f * easeIn;
            }

            return new CosmicToastAnimationFrame
            {
                Opacity = Clamp01(opacity),
                TranslateY = translateY,
                Scale = scale,
                Progress01 = Clamp01(remaining / total)
            };
        }

        private static CosmicToastKind ResolveKind(string text, int styleHint)
        {
            string lower = text.ToLowerInvariant();

            // 0 = NormalDamage: historicamente usado para avisos/erros em toda a UI de inventário/ficha
            if (styleHint == 0
                || lower.Contains("mochila cheia")
                || lower.Contains("backpack full")
                || lower.Contains("insuficiente")
                || lower.Contains("insufficient")
                || lower.Contains("espaço ocupado")
                || lower.Contains("sem espaço")
                || lower.Contains("bloquead")
                || lower.Contains("nenhuma gema")
                || lower.Contains("não é possível")
                || lower.Contains("cannot ")
                || lower.Contains("falhou"))
            {
                return CosmicToastKind.Warning;
            }

            if (styleHint == 4
                || lower.Contains("comeu ")
                || lower.Contains("bebeu ")
                || lower.Contains(" ate ")
                || lower.Contains(" drank ")
                || lower.Contains("fome")
                || lower.Contains("sede")
                || lower.Contains("hunger")
                || lower.Contains("thirst")
                || lower.Contains("restaurad")
                || lower.Contains("curad")
                || lower.Contains("healed"))
            {
                return CosmicToastKind.Sustenance;
            }

            if (styleHint == 1 || lower.Contains("interceptação") || lower.Contains("combate iniciado"))
                return CosmicToastKind.Combat;

            if (lower.Contains("gema") || lower.Contains("engaste") || lower.Contains("pó de estrela")
                || lower.Contains("gem ") || lower.Contains("socket") || lower.Contains("star dust"))
                return CosmicToastKind.Gems;

            if (lower.Contains("forja") || lower.Contains("evoluiu") || lower.Contains("tier ")
                || lower.Contains("encant") || lower.Contains("arma ") || lower.Contains("forge")
                || lower.Contains("weapon"))
                return CosmicToastKind.Forge;

            if (styleHint == 2 || styleHint == 3
                || lower.Contains("planeta") || lower.Contains("mapa cósmico") || lower.Contains("passiva")
                || lower.Contains("constelação") || lower.Contains("galáx") || lower.Contains("cosmic"))
                return CosmicToastKind.Cosmic;

            return CosmicToastKind.Achievement;
        }

        private static string ResolveDefaultKicker(CosmicToastKind kind, bool isEnglish)
        {
            switch (kind)
            {
                case CosmicToastKind.Sustenance:  return isEnglish ? "NOURISHMENT" : "SUSTENTO";
                case CosmicToastKind.Cosmic:      return isEnglish ? "COSMIC UPDATE" : "ARCANO · COSMOS";
                case CosmicToastKind.Forge:       return isEnglish ? "FORGE & UPGRADE" : "FORJA & EVOLUÇÃO";
                case CosmicToastKind.Gems:        return isEnglish ? "GEMS & SOCKETS" : "GEMAS & ENGASTE";
                case CosmicToastKind.Combat:      return isEnglish ? "COMBAT ALERT" : "ALERTA TÁTICO";
                case CosmicToastKind.Warning:     return isEnglish ? "NOTICE" : "AVISO";
                default:                          return isEnglish ? "NOTIFICATION" : "CONQUISTA";
            }
        }

        private static string ResolveDefaultIcon(CosmicToastKind kind, string cleanText)
        {
            switch (kind)
            {
                case CosmicToastKind.Sustenance: return IconSustenance;
                case CosmicToastKind.Cosmic:     return IconCosmic;
                case CosmicToastKind.Forge:      return IconForge;
                case CosmicToastKind.Gems:       return IconGems;
                case CosmicToastKind.Combat:     return IconCombat;
                case CosmicToastKind.Warning:    return IconWarning;
                default:
                {
                    string lower = cleanText.ToLowerInvariant();
                    if (lower.Contains("nv.") || lower.Contains("lv.") || lower.Contains("nível")
                        || lower.Contains("level") || lower.Contains("atributo") || lower.Contains("xp"))
                        return IconXp;
                    return IconAchievement;
                }
            }
        }

        private static string TrimLeadingOrnaments(string s)
        {
            int i = 0;
            while (i < s.Length && (s[i] == '✦' || s[i] == '★' || s[i] == '•' || s[i] == '·' || char.IsWhiteSpace(s[i])))
                i++;
            return i > 0 ? s.Substring(i) : s;
        }

        private static bool LooksLikeStatOrTagGroup(string inside)
        {
            if (string.IsNullOrWhiteSpace(inside)) return false;
            if (inside.IndexOf('+') >= 0 || inside.IndexOf('-') >= 0 || inside.IndexOf('%') >= 0
                || inside.IndexOf(',') >= 0 || inside.IndexOf('·') >= 0 || inside.IndexOf('/') >= 0)
                return true;
            return inside.Length <= 26;
        }

        private static void ExtractChipsFromGroup(string inside, List<string> target)
        {
            string[] parts = inside.Split(new[] { ',', '·', ';' }, StringSplitOptions.RemoveEmptyEntries);
            // Insere mantendo a ordem esquerda->direita quando houver múltiplos grupos
            int insertAt = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                string chip = parts[i].Trim();
                if (chip.Length == 0 || chip.Length > 34) continue;
                target.Insert(insertAt++, chip);
            }
        }

        private static bool IsUppercaseKicker(string s)
        {
            int letters = 0;
            int uppers = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsLetter(s[i]))
                {
                    letters++;
                    if (char.IsUpper(s[i])) uppers++;
                }
            }
            return letters >= 3 && uppers == letters;
        }

        private static int FindSentenceSplitIndex(string s)
        {
            for (int i = 0; i < s.Length - 2; i++)
            {
                if ((s[i] == '!' || s[i] == '.') && s[i + 1] == ' ')
                    return i;
            }
            return -1;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
