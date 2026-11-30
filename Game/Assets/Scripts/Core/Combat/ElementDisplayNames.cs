using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Mapa ÚNICO de exibição PT-BR dos elementos. Só muda o texto mostrado ao jogador;
    /// os IDs internos (enum <see cref="ElementType"/>, strings de save/dados) continuam em inglês.
    /// Use <see cref="Pt(ElementType)"/> para o enum e <see cref="Pt(string)"/> para qualquer nome/ID
    /// de elemento em inglês (outras enums de VFX/magia, dados de catálogo, logs exibidos).
    /// </summary>
    public static class ElementDisplayNames
    {
        static readonly Dictionary<string, string> ByEnglishId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Physical"] = "Físico",
            ["Fire"] = "Fogo",
            ["Water"] = "Água",
            ["Lightning"] = "Raio",
            ["Thunder"] = "Raio",
            ["Electric"] = "Raio",
            ["Cosmic"] = "Cósmico",
            ["Ice"] = "Gelo",
            ["Frost"] = "Gelo",
            ["Earth"] = "Terra",
            ["Wind"] = "Ar",
            ["Air"] = "Ar",
            ["Light"] = "Luz",
            ["Holy"] = "Sagrado",
            ["Dark"] = "Trevas",
            ["Darkness"] = "Trevas",
            ["Shadow"] = "Sombra",
            ["Poison"] = "Veneno",
            ["Acid"] = "Ácido",
            ["Aether"] = "Éter",
            ["Arcane"] = "Arcano",
            ["Void"] = "Vazio",
            ["Nature"] = "Natureza",
            ["Plasma"] = "Plasma",
            ["Storm"] = "Tempestade",
            ["Blood"] = "Sangue",
            ["Spirit"] = "Espírito",
            ["Psychic"] = "Psíquico",
            ["Metal"] = "Metal",
            ["Crystal"] = "Cristal",
            ["None"] = "Nenhum",
        };

        /// <summary>Nome PT-BR do elemento para exibição.</summary>
        public static string Pt(ElementType element) => Pt(element.ToString());

        /// <summary>Nome PT-BR de um ID/nome de elemento em inglês; devolve o próprio texto se não for um elemento conhecido.</summary>
        public static string Pt(string englishId)
        {
            if (string.IsNullOrEmpty(englishId)) return englishId ?? "";
            return ByEnglishId.TryGetValue(englishId.Trim(), out var pt) ? pt : englishId;
        }

        /// <summary>Todos os IDs em inglês cobertos pelo mapa (para testes).</summary>
        public static IEnumerable<string> KnownIds => ByEnglishId.Keys;
    }
}
