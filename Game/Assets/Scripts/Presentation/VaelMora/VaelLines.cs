using System;
using System.Collections.Generic;
using PlanetDiscover.Core;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Falas oficiais confirmadas do Boss VAEL (legendas no terço inferior, duração fixa 3 s, sem pausar o combate).
    /// Mapeia tanto as chaves internas (vael.*) quanto os IDs de áudio oficiais (VO_Vael_01_Intro..VO_Vael_07_Derrota / VO_Vael_ULT).
    /// </summary>
    public static class VaelLines
    {
        public const float SubtitleSeconds = 3f;
        public const string Speaker = "VAEL";

        private static readonly Dictionary<string, (string audioId, string pt, string en)> L =
            new Dictionary<string, (string audioId, string pt, string en)>(StringComparer.OrdinalIgnoreCase)
        {
            {
                "vael.intro",
                ("VO_Vael_01_Intro",
                 "Sejam bem-vindos ao meu reino, eu sou Vael. Aqueles que aqui entrarem não retornarão. O tempo de vocês agora é meu.",
                 "Welcome to my realm, I am Vael. Those who enter here shall not return. Your time is now mine.")
            },
            {
                "vael.eco",
                ("VO_Vael_02_Skill1_Passado",
                 "Você ainda está PRESO AO QUE já acabou...",
                 "You are still BOUND TO WHAT has already ended...")
            },
            {
                "vael.sentenca",
                ("VO_Vael_03_Skill2_Futuro",
                 "Não corra antes da hora. O medo adianta o passo e abre a guarda.",
                 "Do not run before your time. Fear hurries the step and opens the guard.")
            },
            {
                "vael.pendulo",
                ("VO_Vael_04_Skill3_Pendulo",
                 "Ouça o compasso da pedra. Quem perde o ritmo cai no segundo seguinte.",
                 "Hear the cadence of the stone. Whoever loses the rhythm falls in the next second.")
            },
            {
                "vael.maos",
                ("VO_Vael_05_Skill4_Nichos",
                 "As paredes guardam cada passo seu. Sinta o peso do tempo nos ossos.",
                 "The walls keep every step you take. Feel the weight of time in your bones.")
            },
            {
                "vael.estase",
                ("VO_Vael_06_Skill5_Estase",
                 "Pare. Veja como o instante se quebra quando você hesita.",
                 "Stop. See how the instant shatters when you hesitate.")
            },
            {
                "vael.especial",
                ("VO_Vael_01_Intro",
                 "O tempo de vocês agora é meu.",
                 "Your time is now mine.")
            },
            {
                "vael.ult",
                ("VO_Vael_ULT",
                 "Passado, Futuro e Presente… tudo se fecha agora.",
                 "Past, Future and Present… everything closes now.")
            },
            {
                "vael.ajoelha",
                ("VO_Vael_06_Skill5_Estase",
                 "Impossível... o presente sangra.",
                 "Impossible... the present bleeds.")
            },
            {
                "vael.derrota",
                ("VO_Vael_07_Derrota",
                 "Enfim, poderei seguir no tempo... Estava preso há eons... Adeus.....",
                 "At last, I may move forward in time... I was trapped for eons... Farewell.....")
            }
        };

        private static readonly Dictionary<string, string> AudioIdToKey =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "VO_Vael_01_Intro", "vael.intro" },
            { "VO_Vael_02_Skill1_Passado", "vael.eco" },
            { "VO_Vael_03_Skill2_Futuro", "vael.sentenca" },
            { "VO_Vael_04_Skill3_Pendulo", "vael.pendulo" },
            { "VO_Vael_05_Skill4_Nichos", "vael.maos" },
            { "VO_Vael_06_Skill5_Estase", "vael.estase" },
            { "VO_Vael_07_Derrota", "vael.derrota" },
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
