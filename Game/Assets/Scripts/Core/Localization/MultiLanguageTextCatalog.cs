using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Motor universal de tradução para TODOS os 7 idiomas do sistema Planet Discover
    /// (BR, EN, PT, FR, AL/Deutsch, CH/中文, AR/العربية) em C# puro (PlanetDiscover.Core, noEngineReferences).
    /// Opera nas mesmas 3 camadas determinísticas de alta performance do EnglishTextCatalog:
    ///   1) Dicionário exato (telas principais, menus, HUD, configurações, combate, loja, ferreiro, ficha, chaves de gameplay);
    ///   2) Regras parametrizadas (Regex) para strings dinâmicas interpoladas (HP/MP, Nv., Soberanos, Estoque, Prompts [F], etc.);
    ///   3) Glossário frase-a-frase e palavra-a-palavra (longest-first, preservando tags &lt;color&gt;, números, atalhos e nomes próprios).
    /// </summary>
    public static partial class MultiLanguageTextCatalog
    {
        private const int MaxCacheEntriesPerLanguage = 4096;

        private readonly struct RegexRule
        {
            public readonly Regex Pattern;
            public readonly string Replacement;

            public RegexRule(string pattern, string replacement, RegexOptions options = RegexOptions.Compiled)
            {
                Pattern = new Regex(pattern, options);
                Replacement = replacement;
            }
        }

        private readonly struct GlossaryEntry
        {
            public readonly string Source;
            public readonly string Target;

            public GlossaryEntry(string source, string target)
            {
                Source = source;
                Target = target;
            }
        }

        private sealed class LanguagePack
        {
            public readonly Dictionary<string, string> Exact;
            public readonly RegexRule[] Templates;
            public readonly GlossaryEntry[] Glossary;
            public readonly bool PreserveLatinCase;
            public readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);

            public LanguagePack(
                Dictionary<string, string> exact,
                RegexRule[] templates,
                GlossaryEntry[] glossary,
                bool preserveLatinCase)
            {
                Exact = exact ?? new Dictionary<string, string>(StringComparer.Ordinal);
                Templates = templates ?? Array.Empty<RegexRule>();
                Glossary = glossary ?? Array.Empty<GlossaryEntry>();
                PreserveLatinCase = preserveLatinCase;
            }
        }

        private static readonly Dictionary<GameLanguage, LanguagePack> Packs;

        static MultiLanguageTextCatalog()
        {
            Packs = new Dictionary<GameLanguage, LanguagePack>
            {
                [GameLanguage.PT] = new LanguagePack(ExactPt, TemplatesPt, GlossaryPt, preserveLatinCase: true),
                [GameLanguage.FR] = new LanguagePack(ExactFr, TemplatesFr, GlossaryFr, preserveLatinCase: true),
                [GameLanguage.AL] = new LanguagePack(ExactAl, TemplatesAl, GlossaryAl, preserveLatinCase: true),
                [GameLanguage.CH] = new LanguagePack(ExactCh, TemplatesCh, GlossaryCh, preserveLatinCase: false),
                [GameLanguage.AR] = new LanguagePack(ExactAr, TemplatesAr, GlossaryAr, preserveLatinCase: false)
            };
        }

        /// <summary>
        /// Traduz qualquer string PT-BR (ou com dica EN opcional) para qualquer um dos 7 idiomas oficiais.
        /// - BR: retorna original sem custo.
        /// - EN: delega ao EnglishTextCatalog (100% compatível com a suíte EN existente).
        /// - PT / FR / AL / CH / AR: aplica o pacote nativo completo com cache O(1).
        /// </summary>
        public static string Translate(string text, GameLanguage language, string enHint = null)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            if (language == GameLanguage.BR)
                return text;

            if (language == GameLanguage.EN)
                return !string.IsNullOrEmpty(enHint) ? enHint : EnglishTextCatalog.Translate(text);

            if (!Packs.TryGetValue(language, out var pack))
                return !string.IsNullOrEmpty(enHint) ? enHint : EnglishTextCatalog.Translate(text);

            if (pack.Cache.TryGetValue(text, out string cached))
                return cached;

            string result = TranslateCore(text, pack, enHint);

            if (pack.Cache.Count >= MaxCacheEntriesPerLanguage)
                pack.Cache.Clear();
            pack.Cache[text] = result;
            return result;
        }

        public static void ClearCache()
        {
            foreach (var kv in Packs)
                kv.Value.Cache.Clear();
        }

        public static int GetExactEntryCount(GameLanguage language)
        {
            if (language == GameLanguage.EN) return EnglishTextCatalog.ExactEntryCount;
            return Packs.TryGetValue(language, out var pack) ? pack.Exact.Count : 0;
        }

        public static int GetTemplateRuleCount(GameLanguage language)
        {
            if (language == GameLanguage.EN) return EnglishTextCatalog.TemplateRuleCount;
            return Packs.TryGetValue(language, out var pack) ? pack.Templates.Length : 0;
        }

        public static int GetGlossaryEntryCount(GameLanguage language)
        {
            if (language == GameLanguage.EN) return EnglishTextCatalog.GlossaryEntryCount;
            return Packs.TryGetValue(language, out var pack) ? pack.Glossary.Length : 0;
        }

        private static string TranslateCore(string text, LanguagePack pack, string enHint)
        {
            if (pack.Exact.TryGetValue(text, out string exact))
                return exact;

            if (!string.IsNullOrEmpty(enHint) && pack.Exact.TryGetValue(enHint, out string exactEn))
                return exactEn;

            if (text.IndexOf('\n') >= 0)
            {
                string[] lines = text.Split('\n');
                bool anyChanged = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string origLine = lines[i];
                    string translatedLine = TranslateSingleLine(origLine, pack, null);
                    if (!string.Equals(origLine, translatedLine, StringComparison.Ordinal))
                    {
                        lines[i] = translatedLine;
                        anyChanged = true;
                    }
                }
                return anyChanged ? string.Join("\n", lines) : text;
            }

            return TranslateSingleLine(text, pack, enHint);
        }

        private static string TranslateSingleLine(string line, LanguagePack pack, string enHint)
        {
            if (string.IsNullOrWhiteSpace(line))
                return line;

            if (pack.Exact.TryGetValue(line, out string exactLine))
                return exactLine;

            string trimmed = line.Trim();
            if (trimmed.Length != line.Length && pack.Exact.TryGetValue(trimmed, out string exactTrim))
                return line.Replace(trimmed, exactTrim);

            if (!string.IsNullOrEmpty(enHint) && pack.Exact.TryGetValue(enHint.Trim(), out string exactEnHint))
                return exactEnHint;

            if (!HasAnyLetter(line))
                return line;

            // Protege tags rich-text (<color=#...>, </color>, <b>, </b>, etc.)
            List<string> tags = null;
            string work = line;
            if (work.IndexOf('<') >= 0 && work.IndexOf('>') > work.IndexOf('<'))
            {
                tags = new List<string>();
                work = Regex.Replace(work, @"<\s*/?[A-Za-z][^>]*>", m =>
                {
                    int idx = tags.Count;
                    tags.Add(m.Value);
                    return "\uE000" + idx + "\uE001";
                });
            }

            // Camada 2: Regras parametrizadas (Regex)
            for (int i = 0; i < pack.Templates.Length; i++)
            {
                if (pack.Templates[i].Pattern.IsMatch(work))
                    work = pack.Templates[i].Pattern.Replace(work, pack.Templates[i].Replacement);
            }

            // Camada 3: Glossário frase-a-frase e palavra-a-palavra (longest-first)
            work = ApplyGlossary(work, pack.Glossary, pack.PreserveLatinCase);

            // Restaura tags rich-text
            if (tags != null && tags.Count > 0)
            {
                for (int i = 0; i < tags.Count; i++)
                    work = work.Replace("\uE000" + i + "\uE001", tags[i]);
            }

            return work;
        }

        private static bool HasAnyLetter(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (char.IsLetter(s[i])) return true;
            return false;
        }

        private static string ApplyGlossary(string input, GlossaryEntry[] glossary, bool preserveLatinCase)
        {
            if (glossary == null || glossary.Length == 0) return input;
            string current = input;
            for (int i = 0; i < glossary.Length; i++)
            {
                string src = glossary[i].Source;
                string tgt = glossary[i].Target;
                if (string.IsNullOrEmpty(src)) continue;

                int searchFrom = 0;
                while (searchFrom < current.Length)
                {
                    int idx = current.IndexOf(src, searchFrom, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) break;

                    bool leftOk = idx == 0 || !IsWordChar(current[idx - 1]);
                    int endIdx = idx + src.Length;
                    bool rightOk = endIdx >= current.Length || !IsWordChar(current[endIdx]);

                    if (leftOk && rightOk)
                    {
                        string matched = current.Substring(idx, src.Length);
                        string rep = preserveLatinCase ? MatchCase(matched, tgt) : tgt;
                        current = current.Substring(0, idx) + rep + current.Substring(endIdx);
                        searchFrom = idx + rep.Length;
                    }
                    else
                    {
                        searchFrom = idx + 1;
                    }
                }
            }
            return current;
        }

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

        private static string MatchCase(string source, string replacement)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(replacement))
                return replacement;

            bool allUpper = true;
            bool hasLetter = false;
            for (int i = 0; i < source.Length; i++)
            {
                if (char.IsLetter(source[i]))
                {
                    hasLetter = true;
                    if (!char.IsUpper(source[i])) { allUpper = false; break; }
                }
            }
            if (hasLetter && allUpper && source.Length >= 2)
                return replacement.ToUpperInvariant();

            if (char.IsLower(source[0]))
                return char.ToLowerInvariant(replacement[0]) + (replacement.Length > 1 ? replacement.Substring(1) : string.Empty);

            return replacement;
        }
    }
}
