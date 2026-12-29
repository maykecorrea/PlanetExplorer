namespace PlanetDiscover.Core.UI
{
    /// <summary>
    /// Pure-Core rules for numeric hotkey activation (1..9) in item action context menus.
    /// Zero engine references so EditMode Core tests can compile and validate it directly.
    /// </summary>
    public static class ItemContextMenuHotkeyRules
    {
        public const int MaxSupportedDigits = 9;

        /// <summary>
        /// Maps a 1-based hotkey digit (1..9) to a 0-based action index within the available actions.
        /// Returns false and sets <paramref name="actionIndex"/> to -1 when out of range.
        /// </summary>
        public static bool TryResolveActionIndex(int keyNumber, int actionCount, out int actionIndex)
        {
            if (keyNumber >= 1 && keyNumber <= MaxSupportedDigits && actionCount > 0 && keyNumber <= actionCount)
            {
                actionIndex = keyNumber - 1;
                return true;
            }

            actionIndex = -1;
            return false;
        }

        /// <summary>
        /// Checks whether a 1-based hotkey digit can trigger its corresponding action.
        /// Sets <paramref name="actionIndex"/> to -1 when out of range; returns false when disabled.
        /// </summary>
        public static bool CanTriggerAction(int keyNumber, int actionCount, bool isEnabled, out int actionIndex)
        {
            return TryResolveActionIndex(keyNumber, actionCount, out actionIndex) && isEnabled;
        }

        /// <summary>
        /// Parses a leading single-digit numbered prefix such as "1. Equipar", " 4. Pilha", or "2.".
        /// Leading whitespace is ignored; the digit must be in '1'..'9' followed by '.' and either whitespace or end of string.
        /// </summary>
        public static bool TryParseButtonLabelPrefixNumber(string label, out int keyNumber)
        {
            keyNumber = 0;
            if (string.IsNullOrEmpty(label))
            {
                return false;
            }

            int i = 0;
            while (i < label.Length && char.IsWhiteSpace(label[i]))
            {
                i++;
            }

            if (i + 1 >= label.Length)
            {
                return false;
            }

            char digit = label[i];
            if (digit < '1' || digit > '9' || label[i + 1] != '.')
            {
                return false;
            }

            if (i + 2 < label.Length && !char.IsWhiteSpace(label[i + 2]))
            {
                return false;
            }

            keyNumber = digit - '0';
            return true;
        }
    }
}
