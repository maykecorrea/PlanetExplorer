using System;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Avisos centrais do tipo "X acertou ATAQUE causando N de dano/damage" foram removidos
    /// a pedido do Mayke (t531u). Esta classe identifica esse formato para que nenhum toast/banner
    /// de combate o reexiba, sem afetar números flutuantes nem banners de item/checkpoint.
    /// </summary>
    public static class CombatHitAnnouncement
    {
        static readonly Regex AttackId = new Regex(
            @"Attack\d+_|[A-Za-z]+_[A-Za-z]+|SwordCleave|ClawSmash|PincerStun",
            RegexOptions.CultureInvariant);

        public static bool ShouldSuppressToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return false;
            string s = message;

            bool hasHit = s.IndexOf("acertou", StringComparison.OrdinalIgnoreCase) >= 0
                          || s.IndexOf("hit with", StringComparison.OrdinalIgnoreCase) >= 0
                          || s.IndexOf(" landed ", StringComparison.OrdinalIgnoreCase) >= 0;
            bool hasDamage = s.IndexOf("causando", StringComparison.OrdinalIgnoreCase) >= 0
                             || s.IndexOf("de dano", StringComparison.OrdinalIgnoreCase) >= 0
                             || s.IndexOf("de damage", StringComparison.OrdinalIgnoreCase) >= 0
                             || s.IndexOf("dealing", StringComparison.OrdinalIgnoreCase) >= 0
                             || s.IndexOf(" damage", StringComparison.OrdinalIgnoreCase) >= 0;
            if (hasHit && hasDamage) return true;

            if (s.IndexOf("desviado fora do alcance", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (s.IndexOf("dodged out of range", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            // Enum cru vazando no texto (Attack3_SwordCleave, etc.)
            if (AttackId.IsMatch(s) && (hasHit || hasDamage || s.IndexOf("desviado", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;

            return false;
        }
    }
}
