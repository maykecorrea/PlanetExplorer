using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SpaceHudWarningPillAndWrapTests
    {
        private static string ResolveAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;

                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                    return direct;

                dir = Path.GetDirectoryName(dir);
            }

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadHudSource()
        {
            string assetsRoot = ResolveAssetsRoot();
            string path = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs");
            Assert.IsTrue(File.Exists(path), $"Arquivo ausente: {path}");
            return File.ReadAllText(path);
        }

        private static string ReadUssWithoutComments(string fileName)
        {
            string assetsRoot = ResolveAssetsRoot();
            string path = Path.Combine(assetsRoot, "Resources", "UI", fileName);
            Assert.IsTrue(File.Exists(path), $"Arquivo USS ausente: {path}");
            string raw = File.ReadAllText(path);
            return Regex.Replace(raw, @"/\*[\s\S]*?\*/", string.Empty);
        }

        private static string ExtractSelectorDeclarations(string ussNoComments, string exactSelector)
        {
            var sb = new StringBuilder();
            var blockRegex = new Regex(@"([^{}]+)\{([^{}]*)\}");
            foreach (Match m in blockRegex.Matches(ussNoComments))
            {
                string header = m.Groups[1].Value;
                string[] parts = header.Split(',');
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

        private static void AssertUssSelectorProperties(
            string ussFile,
            string ussNoComments,
            string selector,
            bool requireNoWrap,
            bool requireFlexShrinkZero)
        {
            string decl = ExtractSelectorDeclarations(ussNoComments, selector);
            Assert.IsFalse(string.IsNullOrWhiteSpace(decl),
                $"{ussFile}: seletor '{selector}' nao encontrado.");

            if (requireNoWrap)
            {
                Assert.IsTrue(
                    Regex.IsMatch(decl, @"\bwhite-space\s*:\s*nowrap\s*;", RegexOptions.IgnoreCase),
                    $"{ussFile}: seletor '{selector}' deve definir 'white-space: nowrap;'.");
            }

            if (requireFlexShrinkZero)
            {
                Assert.IsTrue(
                    Regex.IsMatch(decl, @"\bflex-shrink\s*:\s*0(?:\.0+)?\s*;", RegexOptions.IgnoreCase),
                    $"{ussFile}: seletor '{selector}' deve definir 'flex-shrink: 0;'.");
            }
        }

        private static List<float> ExtractStyleFloatValues(string source, string memberPath)
        {
            var values = new List<float>();
            string pattern = Regex.Escape(memberPath) + @"\s*=\s*(-?\d+(?:\.\d+)?)\s*f?\s*;";
            foreach (Match m in Regex.Matches(source, pattern))
            {
                if (float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    values.Add(v);
            }

            return values;
        }

        private static string ExtractEnclosingMethodBody(string source, int targetIndex)
        {
            int depth = 0;
            int start = -1;
            for (int i = targetIndex; i >= 0; i--)
            {
                char ch = source[i];
                if (ch == '}') depth++;
                else if (ch == '{')
                {
                    if (depth == 0)
                    {
                        start = i;
                        break;
                    }
                    depth--;
                }
            }

            if (start < 0)
                return string.Empty;

            depth = 0;
            int end = -1;
            for (int i = start; i < source.Length; i++)
            {
                char ch = source[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        end = i;
                        break;
                    }
                }
            }

            return end > start ? source.Substring(start, end - start + 1) : string.Empty;
        }

        [Test]
        public void SpaceFlightHudOverlay_PreservesCoreBannerAndPillElementNames()
        {
            string hud = ReadHudSource();
            string[] requiredNames =
            {
                "SpaceWarningPillWrap",
                "SpaceWarningPill",
                "SpaceWarningPillIcon",
                "SpaceWarningPillLabel",
                "SpaceAutopilotPill",
                "CosmicActTacticalStrip",
                "SpaceOrbitalBossBar"
            };

            foreach (string name in requiredNames)
            {
                StringAssert.Contains($"\"{name}\"", hud,
                    $"SpaceFlightHudOverlay.cs deve preservar o nome de elemento \"{name}\".");
            }
        }

        [Test]
        public void WarningPillWrapAndPill_UseFullWidthCenteringWideCap_AndIconOutsideLabel()
        {
            string hud = ReadHudSource();

            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPillWrap\.style\.left\s*=\s*0(?:\.0+)?f?\s*;"),
                "_warningPillWrap deve ancorar left = 0 para centralizacao em largura total.");
            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPillWrap\.style\.right\s*=\s*0(?:\.0+)?f?\s*;"),
                "_warningPillWrap deve ancorar right = 0 para centralizacao em largura total.");
            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPillWrap\.style\.alignItems\s*=\s*Align\.Center\s*;"),
                "_warningPillWrap deve alinhar filhos ao centro.");

            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPill\.style\.flexDirection\s*=\s*FlexDirection\.Row\s*;"),
                "_warningPill deve usar FlexDirection.Row.");

            var minWidths = ExtractStyleFloatValues(hud, "_warningPill.style.minWidth");
            Assert.IsNotEmpty(minWidths, "_warningPill deve definir minWidth numerico.");
            Assert.GreaterOrEqual(minWidths[minWidths.Count - 1], 280f,
                "_warningPill.style.minWidth deve ser >= 280.");

            var maxWidths = ExtractStyleFloatValues(hud, "_warningPill.style.maxWidth");
            Assert.IsNotEmpty(maxWidths, "_warningPill deve definir maxWidth numerico.");
            Assert.GreaterOrEqual(maxWidths[maxWidths.Count - 1], 960f,
                "_warningPill.style.maxWidth deve ser >= 960 para alertas longos de tempestade sem truncar.");

            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPill\.Add\s*\(\s*warnIcon\s*\)\s*;"),
                "warnIcon deve ser adicionado diretamente em _warningPill.");
            Assert.IsFalse(Regex.IsMatch(hud, @"_warningPillLbl\.Add\s*\("),
                "Nenhum elemento filho (incluindo warnIcon) pode ser adicionado dentro de _warningPillLbl.");
        }

        [Test]
        public void WarningPillLabel_EnforcesNoWrapEllipsis_AndPositiveMinWidthFloor()
        {
            string hud = ReadHudSource();

            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPillLbl\.style\.whiteSpace\s*=\s*WhiteSpace\.NoWrap\s*;"),
                "_warningPillLbl deve definir WhiteSpace.NoWrap.");
            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPillLbl\.style\.overflow\s*=\s*Overflow\.Hidden\s*;"),
                "_warningPillLbl deve definir Overflow.Hidden.");
            Assert.IsTrue(Regex.IsMatch(hud, @"_warningPillLbl\.style\.textOverflow\s*=\s*TextOverflow\.Ellipsis\s*;"),
                "_warningPillLbl deve definir TextOverflow.Ellipsis.");

            Assert.IsFalse(Regex.IsMatch(hud, @"_warningPillLbl\.style\.minWidth\s*=\s*0(?:\.0+)?f?\s*;"),
                "_warningPillLbl nao pode definir minWidth = 0.");

            var labelMinWidths = ExtractStyleFloatValues(hud, "_warningPillLbl.style.minWidth");
            Assert.IsNotEmpty(labelMinWidths, "_warningPillLbl deve definir um piso positivo de minWidth.");
            foreach (float mw in labelMinWidths)
            {
                Assert.GreaterOrEqual(mw, 100f,
                    $"_warningPillLbl.style.minWidth deve ser >= 100 (encontrado: {mw}).");
            }
        }

        [Test]
        public void WarningPillWrap_DynamicTopClearance_AccountsForTopOverlays()
        {
            string hud = ReadHudSource();

            var matches = Regex.Matches(hud, @"_warningPillWrap\.style\.top\s*=\s*([^;]+);");
            string dynamicBlock = string.Empty;
            foreach (Match m in matches)
            {
                string rhs = m.Groups[1].Value.Trim();
                if (!Regex.IsMatch(rhs, @"^\d+(?:\.\d+)?f?$"))
                {
                    dynamicBlock = ExtractEnclosingMethodBody(hud, m.Index);
                    if (!string.IsNullOrEmpty(dynamicBlock) && dynamicBlock.Contains("_cosmicTacticalStrip"))
                        break;
                }
            }

            Assert.IsFalse(string.IsNullOrWhiteSpace(dynamicBlock),
                "Nao foi possivel localizar o bloco dinamico de top clearance de _warningPillWrap.");

            Assert.IsTrue(dynamicBlock.Contains("_hardcoreKillHud"),
                "Top clearance de _warningPillWrap deve considerar _hardcoreKillHud.");
            Assert.IsTrue(dynamicBlock.Contains("_bossBarCard") || dynamicBlock.Contains("_bossTopWrap"),
                "Top clearance de _warningPillWrap deve considerar _bossBarCard ou _bossTopWrap.");
            Assert.IsTrue(dynamicBlock.Contains("_cosmicTacticalStrip"),
                "Top clearance de _warningPillWrap deve considerar _cosmicTacticalStrip.");
            Assert.IsTrue(dynamicBlock.Contains("_autopilotPill"),
                "Top clearance de _warningPillWrap deve considerar _autopilotPill.");
            Assert.IsTrue(dynamicBlock.Contains("storyVis"),
                "Top clearance de _warningPillWrap deve considerar storyVis.");
        }

        [Test]
        public void AutopilotPill_EnforcesNoWrap_AndWidthBounds()
        {
            string hud = ReadHudSource();

            Assert.IsTrue(Regex.IsMatch(hud, @"_autopilotPill\.style\.whiteSpace\s*=\s*WhiteSpace\.NoWrap\s*;"),
                "_autopilotPill deve definir WhiteSpace.NoWrap.");

            var minWidths = ExtractStyleFloatValues(hud, "_autopilotPill.style.minWidth");
            Assert.IsNotEmpty(minWidths, "_autopilotPill deve definir minWidth positivo.");
            float minWidth = minWidths[minWidths.Count - 1];
            Assert.Greater(minWidth, 0f, "_autopilotPill.style.minWidth deve ser > 0.");

            var maxWidths = ExtractStyleFloatValues(hud, "_autopilotPill.style.maxWidth");
            Assert.IsNotEmpty(maxWidths, "_autopilotPill deve definir maxWidth.");
            float maxWidth = maxWidths[maxWidths.Count - 1];
            Assert.Greater(maxWidth, minWidth, "_autopilotPill.style.maxWidth deve ser > minWidth.");
        }

        [Test]
        public void SkillWingHotkeyBadge_EnforcesNoWrap()
        {
            string hud = ReadHudSource();
            Assert.IsTrue(Regex.IsMatch(hud, @"keyLbl\.style\.whiteSpace\s*=\s*WhiteSpace\.NoWrap\s*;"),
                "keyLbl (badge de tecla da asa de skills) deve definir WhiteSpace.NoWrap.");
        }

        [Test]
        public void BossNameLabel_EnforcesNoWrapAndEllipsis()
        {
            string hud = ReadHudSource();

            Assert.IsTrue(Regex.IsMatch(hud, @"_bossNameLbl\.style\.whiteSpace\s*=\s*WhiteSpace\.NoWrap\s*;"),
                "_bossNameLbl deve definir WhiteSpace.NoWrap para nao quebrar linha sobre o Kill HUD (y: 268..338).");
            Assert.IsTrue(Regex.IsMatch(hud, @"_bossNameLbl\.style\.overflow\s*=\s*Overflow\.Hidden\s*;"),
                "_bossNameLbl deve definir Overflow.Hidden.");
            Assert.IsTrue(Regex.IsMatch(hud, @"_bossNameLbl\.style\.textOverflow\s*=\s*TextOverflow\.Ellipsis\s*;"),
                "_bossNameLbl deve definir TextOverflow.Ellipsis.");
        }

        [Test]
        public void SiblingSpaceUssOverlays_EnforceNoWrapAndNoShrinkOnKeySelectors()
        {
            var contracts = new[]
            {
                ("SpaceMineExplosionOverlay.uss", ".mine-remote-status", true, true),
                ("SpaceMineExplosionOverlay.uss", ".mine-blast-banner-pill", true, true),
                ("SpaceBlackHoleAndMagneticOverlay.uss", ".bh-escape-banner-title", true, true),
                ("SpaceBlackHoleAndMagneticOverlay.uss", ".bh-escape-banner-card", false, true),
                ("SpaceMissileLockOverlay.uss", ".rwr-lock-banner", false, true),
                ("SpaceMissileLockOverlay.uss", ".rwr-lock-banner-text", true, true),
                ("SpaceShipSkillUx.uss", ".armada-fleet-pill", true, true),
                ("SpaceMonsterSkillUx.uss", ".sm-debuff-pill", true, true),
                ("SpaceWormholeOverlay.uss", ".wormhole-banner-title", true, true),
                ("SpaceHardcoreKillHud.uss", ".kill-hud__tag", true, true),
                ("SpacePropulsionControl.uss", ".pd-sp-bar-center-val", true, false),
                ("SpaceDeathModal.uss", ".pd-sd-kicker", true, true)
            };

            var cache = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (file, selector, needNoWrap, needNoShrink) in contracts)
            {
                if (!cache.TryGetValue(file, out string uss))
                {
                    uss = ReadUssWithoutComments(file);
                    cache[file] = uss;
                }

                AssertUssSelectorProperties(file, uss, selector, needNoWrap, needNoShrink);
            }
        }

        [Test]
        public void EmpEnglishAlert_UsesCorrectEnglish_WithoutInvertedPortuguese()
        {
            string hud = ReadHudSource();
            StringAssert.Contains("IONIC EMP ALERT!", hud,
                "Alerta EMP em ingles deve conter \"IONIC EMP ALERT!\".");
            StringAssert.DoesNotContain("ALERTA EMP IONICO!", hud,
                "Alerta EMP em ingles nao deve conter texto PT invertido \"ALERTA EMP IONICO!\".");
        }
    }
}
