using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Characters
{
    /// <summary>
    /// Regras puras (sem UnityEngine) para priorizar e filtrar clips de idle relaxado fora de combate.
    /// Impede que poses agachadas de combate ou mira fiquem presas durante a exploracao e garante
    /// que idles autorais (ex.: Idle_Authored_hero_prince_anu) nao sejam sobrescritos por armas melee.
    /// </summary>
    public static class HeroRelaxedIdleRules
    {
        public const string CalmFallbackIdleClip = "Pro_Melee_Axe_Pack_unarmed idle";

        private const string AuthoredIdlePrefix = "Idle_Authored_";
        private const string ForbiddenAimingIdleToken = "Aiming Idle";

        private static readonly string[] ForbiddenExactClips =
        {
            "Idle_Combate_Guarda",
            "Rifle_Idle_Automatico",
            "Rifle_Idle_Espingarda",
            "Rifle_Idle_Combate",
            "Pistol_Idle_Combate",
            "DualPistol_Idle_Combate",
            "Bow_Idle_Combate"
        };

        private static readonly string[] ForbiddenPrefixes =
        {
            "ClassAnim_Stance_",
            "Sword_and_Shield_Pack_sword and shield idle",
            "Capoeira_Pack_ginga"
        };

        private static readonly string[] ForbiddenSuffixes =
        {
            "_Idle_Combate",
            "_Combat_Idle"
        };

        /// <summary>
        /// True quando o clip pertence a uma guarda, ginga, postura de combate ou mira que nao deve
        /// permanecer ativa como idle relaxado de exploracao.
        /// </summary>
        public static bool IsForbiddenRelaxedCombatClip(string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName))
                return false;

            string candidate = clipName.Trim();

            for (int i = 0; i < ForbiddenExactClips.Length; i++)
            {
                if (string.Equals(candidate, ForbiddenExactClips[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            for (int i = 0; i < ForbiddenPrefixes.Length; i++)
            {
                if (candidate.StartsWith(ForbiddenPrefixes[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            for (int i = 0; i < ForbiddenSuffixes.Length; i++)
            {
                if (candidate.EndsWith(ForbiddenSuffixes[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (candidate.IndexOf(ForbiddenAimingIdleToken, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return false;
        }

        /// <summary>True quando o clip segue o prefixo autoral Idle_Authored_*.</summary>
        public static bool IsAuthoredIdleClip(string clipName)
        {
            return !string.IsNullOrEmpty(clipName)
                && clipName.StartsWith(AuthoredIdlePrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Monta a lista ordenada, sem duplicatas (OrdinalIgnoreCase) e sem clips proibidos,
        /// de candidatos ao slot IdleOrStop fora de combate.
        /// </summary>
        public static List<string> BuildRelaxedIdleCandidateOrder(
            string customAvatarIdleClip,
            bool hasGunFamily,
            string gunRelaxedIdleClip,
            bool arcanaPersonalityActive,
            string arcanaExplorationIdleClip,
            string preferredIdleOverride,
            string profileIdleClip,
            string profileIdleFallbackClip,
            string weaponRelaxedIdleClip,
            string defaultFallbackIdleClip = CalmFallbackIdleClip)
        {
            var result = new List<string>(9);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            TryAddCandidate(customAvatarIdleClip, result, seen);

            if (hasGunFamily)
                TryAddCandidate(gunRelaxedIdleClip, result, seen);

            if (arcanaPersonalityActive)
                TryAddCandidate(arcanaExplorationIdleClip, result, seen);

            TryAddCandidate(preferredIdleOverride, result, seen);

            if (!string.IsNullOrWhiteSpace(profileIdleClip) && IsAuthoredIdleClip(profileIdleClip.Trim()))
                TryAddCandidate(profileIdleClip, result, seen);

            TryAddCandidate(weaponRelaxedIdleClip, result, seen);
            TryAddCandidate(profileIdleClip, result, seen);
            TryAddCandidate(profileIdleFallbackClip, result, seen);
            TryAddCandidate(defaultFallbackIdleClip, result, seen);

            if (result.Count == 0)
                result.Add(CalmFallbackIdleClip);

            return result;
        }

        /// <summary>Retorna o primeiro candidato valido de <see cref="BuildRelaxedIdleCandidateOrder"/>.</summary>
        public static string ResolvePreferredRelaxedIdleClip(
            string customAvatarIdleClip,
            bool hasGunFamily,
            string gunRelaxedIdleClip,
            bool arcanaPersonalityActive,
            string arcanaExplorationIdleClip,
            string preferredIdleOverride,
            string profileIdleClip,
            string profileIdleFallbackClip,
            string weaponRelaxedIdleClip,
            string defaultFallbackIdleClip = CalmFallbackIdleClip)
        {
            List<string> candidates = BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip,
                hasGunFamily,
                gunRelaxedIdleClip,
                arcanaPersonalityActive,
                arcanaExplorationIdleClip,
                preferredIdleOverride,
                profileIdleClip,
                profileIdleFallbackClip,
                weaponRelaxedIdleClip,
                defaultFallbackIdleClip);

            return candidates[0];
        }

        private static void TryAddCandidate(string raw, List<string> result, HashSet<string> seen)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return;

            string candidate = raw.Trim();
            if (IsForbiddenRelaxedCombatClip(candidate))
                return;

            if (seen.Add(candidate))
                result.Add(candidate);
        }
    }
}
