using System;
using System.Text;
using PlanetDiscover.Core.Localization;

namespace PlanetDiscover.Core.UI
{
    /// <summary>
    /// Pure-Core rules for cycling characters inside the inventory modal and formatting
    /// localized switch feedback notices and TAB hint badges.
    /// Zero engine references so EditMode Core tests compile directly.
    /// </summary>
    public static class InventoryCharacterSwitchRules
    {
        public const float NoticeDurationSeconds = 2.4f;

        /// <summary>
        /// Resolves the next character index in a cyclic roster of length <paramref name="rosterCount"/>.
        /// Returns -1 when fewer than 2 characters exist.
        /// </summary>
        public static int ResolveNextRosterIndex(int currentIndex, int rosterCount, bool reverse = false)
        {
            if (rosterCount <= 1)
            {
                return -1;
            }

            if (currentIndex < 0 || currentIndex >= rosterCount)
            {
                return reverse ? rosterCount - 1 : 0;
            }

            return (currentIndex + (reverse ? -1 : 1) + rosterCount) % rosterCount;
        }

        /// <summary>
        /// Trims and sanitizes a character display name, falling back to <paramref name="fallback"/>
        /// (or "Herói" when empty) and normalizing legacy "Koor" / "Valerius Koor" typos to "Korr".
        /// </summary>
        public static string SanitizeCharacterDisplayName(string rawName, string fallback = "Herói")
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return string.IsNullOrWhiteSpace(fallback) ? "Herói" : fallback.Trim();
            }

            string clean = rawName.Trim();
            if (string.Equals(clean, "Koor", StringComparison.OrdinalIgnoreCase))
            {
                return "Korr";
            }

            return ReplaceOrdinalIgnoreCase(clean, "Valerius Koor", "Valerius Korr");
        }

        /// <summary>
        /// Determines whether switching from <paramref name="previousObservedUnitId"/> to
        /// <paramref name="currentUnitId"/> should emit a user-facing switch notice.
        /// </summary>
        public static bool ShouldEmitSwitchNotice(string previousObservedUnitId, string currentUnitId)
        {
            if (string.IsNullOrWhiteSpace(previousObservedUnitId) || string.IsNullOrWhiteSpace(currentUnitId))
            {
                return false;
            }

            return !string.Equals(previousObservedUnitId.Trim(), currentUnitId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Formats a plain-text localized notice announcing which character is currently selected.
        /// </summary>
        public static string FormatCharacterSelectedNotice(
            string rawName,
            int level,
            bool isActiveInParty,
            bool isLeader,
            GameLanguage lang)
        {
            int safeLevel = level < 1 ? 1 : level;
            string name = SanitizeCharacterDisplayName(rawName);
            string roleSuffix;

            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    roleSuffix = isLeader ? " - Líder" : (isActiveInParty ? string.Empty : " - Reserva");
                    return $"Você agora está com {name} (Nv.{safeLevel}{roleSuffix})";

                case GameLanguage.FR:
                    roleSuffix = isLeader ? " - Chef" : (isActiveInParty ? string.Empty : " - Réserve");
                    return $"Vous contrôlez maintenant {name} (Niv.{safeLevel}{roleSuffix})";

                case GameLanguage.AL:
                    roleSuffix = isLeader ? " - Anführer" : (isActiveInParty ? string.Empty : " - Reserve");
                    return $"Du bist jetzt bei {name} (St.{safeLevel}{roleSuffix})";

                case GameLanguage.CH:
                    roleSuffix = isLeader ? " - 队长" : (isActiveInParty ? string.Empty : " - 替补");
                    return $"当前角色：{name} (Lv.{safeLevel}{roleSuffix})";

                case GameLanguage.AR:
                    roleSuffix = isLeader ? " - القائد" : (isActiveInParty ? string.Empty : " - الاحتياط");
                    return $"أنت الآن مع {name} (Lv.{safeLevel}{roleSuffix})";

                case GameLanguage.EN:
                default:
                    roleSuffix = isLeader ? " - Leader" : (isActiveInParty ? string.Empty : " - Reserve");
                    return $"Now viewing {name} (Lv.{safeLevel}{roleSuffix})";
            }
        }

        /// <summary>
        /// Formats the localized plain-text badge hinting that TAB cycles characters.
        /// </summary>
        public static string FormatTabHintBadge(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "[TAB] Trocar personagem";

                case GameLanguage.FR:
                    return "[TAB] Changer de personnage";

                case GameLanguage.AL:
                    return "[TAB] Charakter wechseln";

                case GameLanguage.CH:
                    return "[TAB] 切换角色";

                case GameLanguage.AR:
                    return "[TAB] تبديل الشخصية";

                case GameLanguage.EN:
                default:
                    return "[TAB] Switch character";
            }
        }

        private static string ReplaceOrdinalIgnoreCase(string source, string oldValue, string newValue)
        {
            int idx = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return source;
            }

            var sb = new StringBuilder(source.Length + Math.Max(0, newValue.Length - oldValue.Length));
            int start = 0;
            while (idx >= 0)
            {
                sb.Append(source, start, idx - start);
                sb.Append(newValue);
                start = idx + oldValue.Length;
                idx = source.IndexOf(oldValue, start, StringComparison.OrdinalIgnoreCase);
            }

            sb.Append(source, start, source.Length - start);
            return sb.ToString();
        }
    }
}
