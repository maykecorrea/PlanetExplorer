using System.Collections.Generic;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Falas do Vael (legendas no terço inferior, 3 s, sem pausar). As de Eco e Sentença são do Mayke (VAEL_DESIGN.md);
    /// as demais são proposta na mesma voz, a confirmar com o Mayke.
    /// </summary>
    public static class VaelLines
    {
        public const float SubtitleSeconds = 3f;
        public const string Speaker = "VAEL";
        private static readonly Dictionary<string, (string pt, string en)> L = new Dictionary<string, (string, string)>
        {
            { "vael.intro", ("Vocês chegaram atrasados. Eu sou o tempo que vocês perderam.", "You arrived late. I am the time you lost.") },
            { "vael.eco", ("Você ainda está PRESO AO QUE já acabou...", "You are still BOUND TO WHAT has already ended...") },
            { "vael.sentenca", ("Não corra antes da hora. O medo adianta o passo e abre a guarda.", "Do not run before your time. Fear hurries the step and opens the guard.") },
            { "vael.pendulo", ("Ouça o sino. Cada anel é um segundo que eu decido.", "Hear the bell. Every ring is a second I decide.") },
            { "vael.maos", ("As paredes lembram. E tudo que lembra, obedece.", "The walls remember. And all that remembers, obeys.") },
            { "vael.estase", ("Parem. Sintam quanto pesa um instante.", "Stop. Feel how heavy a moment is.") },
            { "vael.especial", ("O tempo de vocês agora é meu.", "Your time is now mine.") },
            { "vael.ajoelha", ("Impossível... o presente sangra.", "Impossible... the present bleeds.") },
            { "vael.derrota", ("Então... o futuro escolheu vocês.", "So... the future chose you.") },
        };

        public static string Get(string id, string lang)
        {
            if (id == null || !L.TryGetValue(id, out var v)) return null;
            return lang == "en" ? v.en : v.pt;
        }

        public static IEnumerable<string> Ids => L.Keys;
    }
}
