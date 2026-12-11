using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Falas oficiais unificadas do Boss VAEL, o Mestre do Tempo (legendas no terço inferior, duração fixa 3 s, sem pausar o combate).
    /// Sincronizadas 1:1 com <see cref="BossDialogueCatalog"/> e mapeadas tanto pelas chaves internas (vael.*)
    /// quanto pelos IDs de áudio oficiais (VO_Vael_01_Abertura..VO_Vael_07_Derrota) e aliases legados.
    /// </summary>
    public static class VaelLines
    {
        public const float SubtitleSeconds = 3f;
        public const string Speaker = "VAEL";

        private static (string audioId, string pt, string en) FromCatalog(string audioId)
        {
            var e = BossDialogueCatalog.Get(audioId);
            return (audioId, e != null ? e.TextPt : string.Empty, e != null ? e.TextEn : string.Empty);
        }

        private static readonly Dictionary<string, (string audioId, string pt, string en)> L =
            new Dictionary<string, (string audioId, string pt, string en)>(StringComparer.OrdinalIgnoreCase)
        {
            { "vael.intro", FromCatalog(BossDialogueCatalog.VoVael01Abertura) },
            { "vael.malakor", FromCatalog(BossDialogueCatalog.VoVael02Malakor) },
            { "vael.eco", FromCatalog(BossDialogueCatalog.VoVael03CombatePassado) },
            { "vael.sentenca", FromCatalog(BossDialogueCatalog.VoVael04CombateFuturo) },
            { "vael.pendulo", FromCatalog(BossDialogueCatalog.VoVael04CombateFuturo) },
            { "vael.maos", FromCatalog(BossDialogueCatalog.VoVael05EstaseCostelas) },
            { "vael.estase", FromCatalog(BossDialogueCatalog.VoVael05EstaseCostelas) },
            { "vael.fasefinal", FromCatalog(BossDialogueCatalog.VoVael06FaseFinal) },
            { "vael.especial", FromCatalog(BossDialogueCatalog.VoVael06FaseFinal) },
            { "vael.ult", FromCatalog(BossDialogueCatalog.VoVael06FaseFinal) },
            { "vael.ajoelha", FromCatalog(BossDialogueCatalog.VoVael06FaseFinal) },
            { "vael.derrota", FromCatalog(BossDialogueCatalog.VoVael07Derrota) }
        };

        private static readonly Dictionary<string, string> AudioIdToKey =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // IDs oficiais do roteiro unificado
            { BossDialogueCatalog.VoVael01Abertura, "vael.intro" },
            { BossDialogueCatalog.VoVael02Malakor, "vael.malakor" },
            { BossDialogueCatalog.VoVael03CombatePassado, "vael.eco" },
            { BossDialogueCatalog.VoVael04CombateFuturo, "vael.sentenca" },
            { BossDialogueCatalog.VoVael05EstaseCostelas, "vael.estase" },
            { BossDialogueCatalog.VoVael06FaseFinal, "vael.fasefinal" },
            { BossDialogueCatalog.VoVael07Derrota, "vael.derrota" },
            // Aliases legados preservados para compatibilidade
            { "VO_Vael_01_Intro", "vael.intro" },
            { "VO_Vael_02_Skill1_Passado", "vael.eco" },
            { "VO_Vael_03_Skill2_Futuro", "vael.sentenca" },
            { "VO_Vael_04_Skill3_Pendulo", "vael.pendulo" },
            { "VO_Vael_05_Skill4_Nichos", "vael.maos" },
            { "VO_Vael_06_Skill5_Estase", "vael.estase" },
            { "VO_Vael_ULT", "vael.ult" }
        };

        private static bool TryResolve(string id, out (string audioId, string pt, string en) entry)
        {
            entry = default;
            if (string.IsNullOrEmpty(id)) return false;
            if (L.TryGetValue(id, out entry)) return true;
            if (AudioIdToKey.TryGetValue(id, out string mappedKey) && L.TryGetValue(mappedKey, out entry)) return true;
            return false;
        }

        public static string Get(string id, string lang)
        {
            if (!TryResolve(id, out var v)) return null;
            return string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? v.en : v.pt;
        }

        public static string Get(string id, GameLanguage lang)
        {
            if (!TryResolve(id, out var v)) return null;
            return LocalizationCatalog.T(v.pt, v.en, lang);
        }

        public static string AudioIdFor(string id)
        {
            return TryResolve(id, out var v) ? v.audioId : id;
        }

        public static IEnumerable<string> Ids => L.Keys;
    }
}
