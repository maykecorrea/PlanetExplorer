using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class SpaceMonsterTelegraphCleanLayoutTests
    {
        private static string ResolveAssetsRoot()
        {
            var seeds = new[]
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory
            };

            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                        return direct;

                    dir = Path.GetDirectoryName(dir);
                }
            }

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadUssWithoutComments(string fileName)
        {
            string path = Path.Combine(ResolveAssetsRoot(), "Resources", "UI", fileName);
            Assert.IsTrue(File.Exists(path), $"Arquivo USS ausente: {path}");
            string raw = File.ReadAllText(path);
            return Regex.Replace(raw, @"/\*[\s\S]*?\*/", string.Empty);
        }

        private static string ReadOverlaySource()
        {
            string path = Path.Combine(
                ResolveAssetsRoot(),
                "Scripts",
                "Presentation",
                "UI",
                "SpaceMonsterSkillUxOverlay.cs");
            Assert.IsTrue(File.Exists(path), $"Arquivo C# ausente: {path}");
            return File.ReadAllText(path);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (ch == '\n')
                    {
                        inLineComment = false;
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (ch == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (ch == '\n')
                    {
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inVerbatimString)
                {
                    sb.Append(ch);
                    if (ch == '"')
                    {
                        if (next == '"')
                        {
                            sb.Append(next);
                            i++;
                        }
                        else
                        {
                            inVerbatimString = false;
                        }
                    }
                    continue;
                }

                if (inString)
                {
                    sb.Append(ch);
                    if (ch == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    sb.Append(ch);
                    if (ch == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(ch);
                    sb.Append(next);
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    sb.Append(ch);
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    sb.Append(ch);
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        private static void AssertBalancedDelimiters(string text, string label, bool checkParens)
        {
            int braces = 0;
            int parens = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '{') braces++;
                else if (ch == '}') braces--;
                else if (checkParens && ch == '(') parens++;
                else if (checkParens && ch == ')') parens--;

                Assert.GreaterOrEqual(braces, 0, $"{label}: chave '}}' sem abertura no indice {i}.");
                if (checkParens)
                    Assert.GreaterOrEqual(parens, 0, $"{label}: parentese ')' sem abertura no indice {i}.");
            }

            Assert.AreEqual(0, braces, $"{label}: chaves '{{}}' desbalanceadas.");
            if (checkParens)
                Assert.AreEqual(0, parens, $"{label}: parenteses '()' desbalanceados.");
        }

        private static string ExtractSelectorDeclarations(string ussNoComments, string exactSelector)
        {
            var sb = new StringBuilder();
            var blockRegex = new Regex(@"([^{}]+)\{([^{}]*)\}");
            foreach (Match m in blockRegex.Matches(ussNoComments))
            {
                string[] parts = m.Groups[1].Value.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (string.Equals(parts[i].Trim(), exactSelector, StringComparison.Ordinal))
                    {
                        sb.Append(m.Groups[2].Value);
                        sb.Append('\n');
                        break;
                    }
                }
            }

            return sb.ToString();
        }

        private static bool TryExtractPxProperty(string decl, string propertyName, out float value)
        {
            var m = Regex.Match(
                decl,
                @"(?<![a-zA-Z0-9_-])" + Regex.Escape(propertyName) + @"\s*:\s*(-?\d+(?:\.\d+)?)\s*px\s*;",
                RegexOptions.IgnoreCase);
            if (m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return true;

            value = 0f;
            return false;
        }

        private static bool TryExtractPaddingTopPx(string decl, out float value)
        {
            if (TryExtractPxProperty(decl, "padding-top", out value))
                return true;

            var m = Regex.Match(
                decl,
                @"(?<![a-zA-Z0-9_-])padding\s*:\s*(-?\d+(?:\.\d+)?)\s*px(?:\s+[^;]+)?\s*;",
                RegexOptions.IgnoreCase);
            if (m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return true;

            value = 0f;
            return false;
        }

        private static bool TryExtractBackgroundRgb(string decl, out int r, out int g, out int b)
        {
            var rgba = Regex.Match(
                decl,
                @"(?<![a-zA-Z0-9_-])background-color\s*:\s*rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)(?:\s*,\s*[0-9.]+)?\s*\)\s*;",
                RegexOptions.IgnoreCase);
            if (rgba.Success)
            {
                r = int.Parse(rgba.Groups[1].Value, CultureInfo.InvariantCulture);
                g = int.Parse(rgba.Groups[2].Value, CultureInfo.InvariantCulture);
                b = int.Parse(rgba.Groups[3].Value, CultureInfo.InvariantCulture);
                return true;
            }

            var hex = Regex.Match(
                decl,
                @"(?<![a-zA-Z0-9_-])background-color\s*:\s*#([0-9a-fA-F]{6})([0-9a-fA-F]{2})?\s*;",
                RegexOptions.IgnoreCase);
            if (hex.Success)
            {
                string rgb = hex.Groups[1].Value;
                r = Convert.ToInt32(rgb.Substring(0, 2), 16);
                g = Convert.ToInt32(rgb.Substring(2, 2), 16);
                b = Convert.ToInt32(rgb.Substring(4, 2), 16);
                return true;
            }

            r = g = b = 0;
            return false;
        }

        private static string ExtractMethodBody(string sourceNoComments, string methodName)
        {
            var sig = Regex.Match(
                sourceNoComments,
                @"\b" + Regex.Escape(methodName) + @"\s*\([^)]*\)\s*\{");
            Assert.IsTrue(sig.Success, $"Metodo '{methodName}' nao encontrado.");

            int start = sig.Index + sig.Length - 1;
            int depth = 0;
            for (int i = start; i < sourceNoComments.Length; i++)
            {
                char ch = sourceNoComments[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return sourceNoComments.Substring(start, i - start + 1);
                }
            }

            Assert.Fail($"Corpo do metodo '{methodName}' sem fechamento.");
            return string.Empty;
        }

        [Test]
        public void SpaceMonsterSkillUxUss_TelegraphToastIsCompactLeftAnchoredAndObsidian()
        {
            const string ussFile = "SpaceMonsterSkillUx.uss";
            string uss = ReadUssWithoutComments(ussFile);

            AssertBalancedDelimiters(uss, ussFile, checkParens: true);
            Assert.IsFalse(
                Regex.IsMatch(uss, @"\bpicking-mode\s*:", RegexOptions.IgnoreCase),
                $"{ussFile}: 'picking-mode:' nao e suportado em USS.");

            string wrapDecl = ExtractSelectorDeclarations(uss, ".sm-telegraph-banner-wrap");
            Assert.IsFalse(string.IsNullOrWhiteSpace(wrapDecl), ".sm-telegraph-banner-wrap ausente.");
            Assert.IsTrue(
                Regex.IsMatch(wrapDecl, @"(?<![a-zA-Z0-9_-])left\s*:", RegexOptions.IgnoreCase),
                ".sm-telegraph-banner-wrap deve ancorar com 'left:'.");
            Assert.IsFalse(
                Regex.IsMatch(wrapDecl, @"(?<![a-zA-Z0-9_-])right\s*:\s*0(?:\.0+)?(?:px)?\s*;", RegexOptions.IgnoreCase),
                ".sm-telegraph-banner-wrap nao deve definir 'right: 0;'.");

            string bannerDecl = ExtractSelectorDeclarations(uss, ".sm-telegraph-banner");
            Assert.IsFalse(string.IsNullOrWhiteSpace(bannerDecl), ".sm-telegraph-banner ausente.");
            Assert.IsTrue(
                TryExtractPxProperty(bannerDecl, "width", out float widthPx),
                ".sm-telegraph-banner deve definir 'width' em px.");
            Assert.LessOrEqual(widthPx, 360f, ".sm-telegraph-banner deve ter width <= 360px.");

            bool hasMinHeight = TryExtractPxProperty(bannerDecl, "min-height", out float minHeightPx);
            bool hasHeight = TryExtractPxProperty(bannerDecl, "height", out float heightPx);
            Assert.IsTrue(hasMinHeight || hasHeight, ".sm-telegraph-banner deve definir 'min-height' ou 'height' em px.");
            float compactHeightPx = hasMinHeight ? minHeightPx : heightPx;
            Assert.LessOrEqual(compactHeightPx, 52f, ".sm-telegraph-banner deve ter altura compacta <= 52px.");

            Assert.IsTrue(
                TryExtractBackgroundRgb(bannerDecl, out int bgR, out int bgG, out int bgB),
                ".sm-telegraph-banner deve definir background-color rgb/rgba/hex.");
            Assert.LessOrEqual(Math.Max(bgR, Math.Max(bgG, bgB)), 28,
                $".sm-telegraph-banner deve ter fundo obsidian escuro (rgb={bgR},{bgG},{bgB}).");
            Assert.LessOrEqual(bgB - bgR, 3,
                $".sm-telegraph-banner deve evitar azulado excessivo (b-r={bgB - bgR}).");

            string barBgDecl = ExtractSelectorDeclarations(uss, ".sm-telegraph-bar-bg");
            Assert.IsFalse(string.IsNullOrWhiteSpace(barBgDecl), ".sm-telegraph-bar-bg ausente.");
            Assert.IsTrue(
                Regex.IsMatch(barBgDecl, @"(?<![a-zA-Z0-9_-])bottom\s*:\s*0(?:\.0+)?(?:px)?\s*;", RegexOptions.IgnoreCase),
                ".sm-telegraph-bar-bg deve fixar 'bottom: 0;'.");

            string[] removedSelectors =
            {
                ".sm-telegraph-frame-bg",
                ".sm-telegraph-portrait-mini",
                ".sm-telegraph-hint-row",
                ".sm-telegraph-hint"
            };
            foreach (string sel in removedSelectors)
            {
                string pattern = Regex.Escape(sel) + @"(?![a-zA-Z0-9_-])";
                Assert.IsFalse(
                    Regex.IsMatch(uss, pattern),
                    $"{ussFile}: seletor legado removido ainda presente: {sel}");
            }

            string debuffDecl = ExtractSelectorDeclarations(uss, ".sm-debuff-pill");
            Assert.IsFalse(string.IsNullOrWhiteSpace(debuffDecl), ".sm-debuff-pill ausente.");
            Assert.IsTrue(
                Regex.IsMatch(debuffDecl, @"\bwhite-space\s*:\s*nowrap\s*;", RegexOptions.IgnoreCase),
                ".sm-debuff-pill deve preservar 'white-space: nowrap;'.");
            Assert.IsTrue(
                Regex.IsMatch(debuffDecl, @"\bflex-shrink\s*:\s*0(?:\.0+)?\s*;", RegexOptions.IgnoreCase),
                ".sm-debuff-pill deve preservar 'flex-shrink: 0;'.");
        }

        [Test]
        public void SpaceMonsterSkillUxOverlay_RemovesWingBannerAndWiresCountdownAndLeftRail()
        {
            string code = StripCSharpComments(ReadOverlaySource());
            string buildBody = ExtractMethodBody(code, "BuildTelegraphStage");
            string syncBody = ExtractMethodBody(code, "SyncTelegraph");

            Assert.IsFalse(
                Regex.IsMatch(code, @"\bFrameThreatCastBar\b") ||
                code.IndexOf("frame_sm_threat_castbar", StringComparison.OrdinalIgnoreCase) >= 0,
                "SpaceMonsterSkillUxOverlay.cs nao deve mais carregar FrameThreatCastBar.");
            Assert.IsFalse(code.Contains("_telegraphMiniPortraitImg"),
                "SpaceMonsterSkillUxOverlay.cs nao deve manter _telegraphMiniPortraitImg.");
            Assert.IsFalse(code.Contains("_telegraphHintLbl"),
                "SpaceMonsterSkillUxOverlay.cs nao deve manter _telegraphHintLbl.");

            Assert.IsFalse(buildBody.Contains("\u2726"),
                "BuildTelegraphStage nao deve conter glifo U+2726.");
            Assert.IsFalse(syncBody.Contains("\u2726"),
                "SyncTelegraph nao deve conter glifo U+2726.");

            StringAssert.Contains("SpaceMonsterCatalog.GetSkill", syncBody,
                "SyncTelegraph deve consultar SpaceMonsterCatalog.GetSkill para o countdown.");
            StringAssert.Contains("_telegraphTimerLbl", syncBody,
                "SyncTelegraph deve atualizar _telegraphTimerLbl.");
            StringAssert.Contains("_telegraphAccentRail", code,
                "SpaceMonsterSkillUxOverlay.cs deve criar e sincronizar _telegraphAccentRail.");

            string[] requiredLeftRailRefs =
            {
                "SpaceXpTopLeftCrystalDock",
                "SpaceLeftTacticalDock",
                "SpaceInvulnerableBadge"
            };
            foreach (string refName in requiredLeftRailRefs)
            {
                StringAssert.Contains($"\"{refName}\"", code,
                    $"SpaceMonsterSkillUxOverlay.cs deve referenciar o irmao de trilha esquerda \"{refName}\".");
            }

            StringAssert.Contains("ThreatArchetypeCanvas", code,
                "SpaceMonsterSkillUxOverlay.cs deve preservar ThreatArchetypeCanvas.");
            StringAssert.Contains("CelestialFeather", code,
                "SpaceMonsterSkillUxOverlay.cs deve preservar CelestialFeather.");

            var hMatch = Regex.Match(
                code,
                @"\bTelegraphBannerHeight\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(hMatch.Success, "Constante TelegraphBannerHeight nao encontrada.");
            float bannerHeight = float.Parse(hMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.LessOrEqual(bannerHeight, 52f, "TelegraphBannerHeight deve ser <= 52f.");
        }

        [Test]
        public void SpaceShipSkillUxUss_StoryHudCardClearsTopGoldenCrest()
        {
            const string ussFile = "SpaceShipSkillUx.uss";
            string uss = ReadUssWithoutComments(ussFile);

            AssertBalancedDelimiters(uss, ussFile, checkParens: false);

            string cardDecl = ExtractSelectorDeclarations(uss, ".story-hud-card");
            Assert.IsFalse(string.IsNullOrWhiteSpace(cardDecl), ".story-hud-card ausente em SpaceShipSkillUx.uss.");
            Assert.IsTrue(
                TryExtractPaddingTopPx(cardDecl, out float paddingTopPx),
                ".story-hud-card deve definir padding-top ou padding shorthand em px.");
            Assert.GreaterOrEqual(
                paddingTopPx,
                42f,
                $".story-hud-card padding-top ({paddingTopPx}px) deve ser >= 42px para limpar a crista dourada superior.");
        }

        [Test]
        public void SpaceMonsterCatalog_FrameThreatCastBarConstantStillDefined()
        {
            Assert.IsFalse(
                string.IsNullOrWhiteSpace(SpaceMonsterCatalog.FrameThreatCastBar),
                "SpaceMonsterCatalog.FrameThreatCastBar deve permanecer definido.");
            StringAssert.Contains(
                "frame_sm_threat_castbar",
                SpaceMonsterCatalog.FrameThreatCastBar,
                "SpaceMonsterCatalog.FrameThreatCastBar deve continuar apontando para frame_sm_threat_castbar.");
        }
    }
}
