using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (pure-Core EditMode): garante que os modais, paineis, cartoes,
    /// pocos de icone e classes centrais de tema mantenham fundos preto/obsidiana neutros
    /// (sem dominante azulada) compativeis com icones 2D de fundo #000000, alem de validar
    /// chaves balanceadas, ausencia de glifos Unicode proibidos nos 55 USS rastreados (66 em Resources/UI),
    /// contraste do SaveLoadAlertModal e transparencia dos icones de skill da nave.
    /// </summary>
    public sealed class GlobalModalBlackBackgroundTests
    {
        private struct CssColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        private struct CsColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        private static readonly string[] Wave2ModalPanelUssFiles =
        {
            // Core design system (3)
            "PlanetDiscoverDesignSystem.uss",
            "CommonPanels.uss",
            "CosmicNeon.uss",
            // Ship Forge & Equipment (2)
            "ShipForgeModal.uss",
            "ShipEquipmentModal.uss",
            // Hangar & Space (4)
            "HangarShipSelectModal.uss",
            "HangarFleetBuilder.uss",
            "SpaceStarAtlasModal.uss",
            "SpacePropulsionControl.uss",
            // Character modals & tabs (5)
            "AstralPassiveBoard.uss",
            "SkillTreeConstellation.uss",
            "ItemTooltip3DShowcase.uss",
            "PartyFormationTab.uss",
            "MissionsJournalTab.uss",
            // Social & System (7)
            "SettingsModalAaa.uss",
            "SaveSlotsModal.uss",
            "SaveLoadAlertModal.uss",
            "PotionActivationAlertModal.uss",
            "GlobalCosmicChat.uss",
            "GlobalOnlineChatAndClans.uss",
            "ClanOrganizationTab.uss",
            // Professions & Crafting (6)
            "ProfessionConstellation.uss",
            "ProfessionRadarSciFi.uss",
            "ProfessionUnlockModal.uss",
            "GemWorkshopSanctum.uss",
            "DwarfWorkshopHubModal.uss",
            "KitchenCookingModal.uss",
            // RTS & Space HUD/Modals (9)
            "PlanetaryConquestModals.uss",
            "TerraNovaBaseAaa.uss",
            "SpaceDeathModal.uss",
            "SpaceHardcoreKillHud.uss",
            "SpaceMonsterSkillUx.uss",
            "SpaceShipSkillUx.uss",
            "PlanetaryMonsterSkillUx.uss",
            "WorldInteractPromptModal.uss",
            "CosmicMiniToastModal.uss",
            // Story & MotherShip (7)
            "AutoEvolutionDestinyModal.uss",
            "BossBuffWarningModal.uss",
            "CaptainMissionModal.uss",
            "CosmicStoryCampaignModal.uss",
            "MotherShipElevatorModal.uss",
            "MotherShipPropulsionTutorial.uss",
            "MotherShipReactorControl.uss",
            // Startup, Creation, Dream & Space overlays (6)
            "StartupLanguageSelection.uss",
            "CharacterCreation/AvatarCreationScreen.uss",
            "DreamHud.uss",
            "JackpotCollectorBanner.uss",
            "SpaceMineExplosionOverlay.uss",
            "SpaceWormholeOverlay.uss",
            // Aurea-Nexo City Modals (1)
            "AureaNexoDistrictModals.uss",
            // Post-Wave-2 Modals, Showcase & Combat HUDs (5)
            "DriveBossSkillUx.uss",
            "GlobalMarketModal.uss",
            "MountShowcaseModal.uss",
            "SpaceEnemyShipSkillUx.uss",
            "XpGainPopup.uss"
        };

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

        private static string ReadAssetFile(string relativePath)
        {
            string full = Path.Combine(ResolveAssetsRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo ausente: {full}");
            return File.ReadAllText(full, Encoding.UTF8);
        }

        private static string ReadUss(string uiRelativePath)
        {
            return ReadAssetFile("Resources/UI/" + uiRelativePath);
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", match =>
            {
                int newlines = 0;
                string v = match.Value;
                for (int i = 0; i < v.Length; i++)
                {
                    if (v[i] == '\n') newlines++;
                }
                return newlines > 0 ? new string('\n', newlines) : string.Empty;
            });
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }
                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }
                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }
                        sb.Append(source[i]);
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static void AssertBalancedBraces(string text, string fileLabel)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0,
                        $"{fileLabel}: chave '}}' sem abertura correspondente no indice {i}.");
                }
            }

            Assert.AreEqual(0, depth,
                $"{fileLabel}: chaves '{{}}' desbalanceadas (saldo final {depth}).");
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static string NormalizeSelector(string raw)
        {
            return Regex.Replace(raw.Trim(), @"\s+", " ");
        }

        private static List<string> ExtractCssPropertyValues(string cssNoComments, string exactSelector, string propertyName)
        {
            string target = NormalizeSelector(exactSelector);
            var values = new List<string>();
            var propRx = new Regex(
                @"(?<![A-Za-z0-9_-])" + Regex.Escape(propertyName) + @"\s*:\s*([^;!}]+)",
                RegexOptions.IgnoreCase);

            foreach (Match block in Regex.Matches(cssNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string selectorList = block.Groups[1].Value;
                string[] parts = selectorList.Split(',');
                bool matched = false;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (string.Equals(NormalizeSelector(parts[i]), target, StringComparison.Ordinal))
                    {
                        matched = true;
                        break;
                    }
                }

                if (!matched) continue;

                foreach (Match prop in propRx.Matches(block.Groups[2].Value))
                    values.Add(prop.Groups[1].Value.Trim());
            }

            return values;
        }

        private static float ParseFloat(string raw)
        {
            return float.Parse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static CssColor ParseCssColor(string raw, string context)
        {
            string v = raw.Trim();
            if (string.Equals(v, "transparent", StringComparison.OrdinalIgnoreCase))
                return new CssColor { R = 0f, G = 0f, B = 0f, A = 0f };

            Match rgba = Regex.Match(v,
                @"^rgba?\(\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)(?:\s*,\s*(\d+(?:\.\d+)?))?\s*\)$",
                RegexOptions.IgnoreCase);
            if (rgba.Success)
            {
                return new CssColor
                {
                    R = ParseFloat(rgba.Groups[1].Value),
                    G = ParseFloat(rgba.Groups[2].Value),
                    B = ParseFloat(rgba.Groups[3].Value),
                    A = rgba.Groups[4].Success ? ParseFloat(rgba.Groups[4].Value) : 1f
                };
            }

            if (v.StartsWith("#", StringComparison.Ordinal))
            {
                string hex = v.Substring(1);
                if (hex.Length == 3 || hex.Length == 4)
                {
                    int r = Convert.ToInt32(new string(hex[0], 2), 16);
                    int g = Convert.ToInt32(new string(hex[1], 2), 16);
                    int b = Convert.ToInt32(new string(hex[2], 2), 16);
                    float a = hex.Length == 4 ? Convert.ToInt32(new string(hex[3], 2), 16) / 255f : 1f;
                    return new CssColor { R = r, G = g, B = b, A = a };
                }

                if (hex.Length == 6 || hex.Length == 8)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    float a = hex.Length == 8 ? Convert.ToInt32(hex.Substring(6, 2), 16) / 255f : 1f;
                    return new CssColor { R = r, G = g, B = b, A = a };
                }
            }

            Assert.Fail($"{context}: cor CSS nao suportada ou invalida: '{raw}'.");
            return default;
        }

        private static void AssertCssPropertyZeroBlueCast(
            string cssNoComments,
            string fileName,
            string exactSelector,
            string propertyName)
        {
            List<string> values = ExtractCssPropertyValues(cssNoComments, exactSelector, propertyName);
            Assert.IsNotEmpty(values,
                $"{fileName}: propriedade '{propertyName}' nao encontrada no seletor '{exactSelector}'.");

            foreach (string raw in values)
            {
                CssColor c = ParseCssColor(raw, $"{fileName} {exactSelector} {propertyName}");
                Assert.LessOrEqual(c.B - c.R, 3f,
                    $"{fileName} [{exactSelector}] {propertyName}='{raw}' ainda tem dominante azulada (b - r = {c.B - c.R:0.##} > 3).");
            }
        }

        private static CsColor ParseCsColorLiteral(string expr, string context)
        {
            string e = expr.Trim();

            if (e == "Color.black")
                return new CsColor { R = 0f, G = 0f, B = 0f, A = 1f };
            if (e == "Color.clear")
                return new CsColor { R = 0f, G = 0f, B = 0f, A = 0f };

            Match mColor = Regex.Match(e,
                @"^new\s+(?:UnityEngine\.)?Color\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?(?:\s*,\s*(-?\d+(?:\.\d+)?)f?)?\s*\)$");
            if (mColor.Success)
            {
                return new CsColor
                {
                    R = ParseFloat(mColor.Groups[1].Value),
                    G = ParseFloat(mColor.Groups[2].Value),
                    B = ParseFloat(mColor.Groups[3].Value),
                    A = mColor.Groups[4].Success ? ParseFloat(mColor.Groups[4].Value) : 1f
                };
            }

            Match mColor32 = Regex.Match(e,
                @"^new\s+(?:UnityEngine\.)?Color32\s*\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\)$");
            if (mColor32.Success)
            {
                return new CsColor
                {
                    R = ParseFloat(mColor32.Groups[1].Value) / 255f,
                    G = ParseFloat(mColor32.Groups[2].Value) / 255f,
                    B = ParseFloat(mColor32.Groups[3].Value) / 255f,
                    A = ParseFloat(mColor32.Groups[4].Value) / 255f
                };
            }

            Match mHex = Regex.Match(e, @"^Hex\s*\(\s*0x([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})\s*\)$");
            if (mHex.Success)
            {
                string hex = mHex.Groups[1].Value;
                if (hex.Length == 6)
                {
                    return new CsColor
                    {
                        R = Convert.ToInt32(hex.Substring(0, 2), 16) / 255f,
                        G = Convert.ToInt32(hex.Substring(2, 2), 16) / 255f,
                        B = Convert.ToInt32(hex.Substring(4, 2), 16) / 255f,
                        A = 1f
                    };
                }

                return new CsColor
                {
                    R = Convert.ToInt32(hex.Substring(0, 2), 16) / 255f,
                    G = Convert.ToInt32(hex.Substring(2, 2), 16) / 255f,
                    B = Convert.ToInt32(hex.Substring(4, 2), 16) / 255f,
                    A = Convert.ToInt32(hex.Substring(6, 2), 16) / 255f
                };
            }

            Assert.Fail($"{context}: expressao de cor C# nao suportada: '{expr}'.");
            return default;
        }

        private static void AssertNeutralZeroBlue(CsColor c, string label)
        {
            float diff = Math.Abs(c.B - c.R);
            Assert.LessOrEqual(diff, 0.01f,
                $"{label} deve ser neutro sem dominante azulada (|b - r| <= 0.01f), obtido r={c.R:0.000}, g={c.G:0.000}, b={c.B:0.000}, |b-r|={diff:0.000}.");
        }

        private static void AssertCsFieldNeutralZeroBlue(string codeNoComments, string fileLabel, string fieldName)
        {
            var rx = new Regex(
                @"\bColor\s+" + Regex.Escape(fieldName) + @"\s*=\s*([^;]+);",
                RegexOptions.Singleline);
            Match m = rx.Match(codeNoComments);
            Assert.IsTrue(m.Success, $"{fileLabel}: campo Color '{fieldName}' nao encontrado.");
            CsColor c = ParseCsColorLiteral(m.Groups[1].Value, $"{fileLabel}.{fieldName}");
            AssertNeutralZeroBlue(c, $"{fileLabel}.{fieldName}");
        }

        private static string ExtractMethodBody(string text, string signaturePattern)
        {
            Match m = Regex.Match(text, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Metodo nao encontrado para o padrao: {signaturePattern}");
            int openIdx = text.IndexOf('{', m.Index);
            Assert.GreaterOrEqual(openIdx, 0, $"Chave '{{' ausente para: {signaturePattern}");

            int depth = 0;
            for (int i = openIdx; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return text.Substring(openIdx, i - openIdx + 1);
                }
            }

            Assert.Fail($"Chave '}}' ausente para: {signaturePattern}");
            return string.Empty;
        }

        [Test]
        public void CoreDesignSystemUss_HasBalancedBraces_AndZeroBlueCastOnTokensAndSurfaces()
        {
            string designCss = StripCssComments(ReadUss("PlanetDiscoverDesignSystem.uss"));
            string commonCss = StripCssComments(ReadUss("CommonPanels.uss"));
            string neonCss = StripCssComments(ReadUss("CosmicNeon.uss"));

            AssertBalancedBraces(designCss, "PlanetDiscoverDesignSystem.uss");
            AssertBalancedBraces(commonCss, "CommonPanels.uss");
            AssertBalancedBraces(neonCss, "CosmicNeon.uss");

            // CosmicNeon.uss tokens & cells
            AssertCssPropertyZeroBlueCast(neonCss, "CosmicNeon.uss", ":root", "--pd-void");
            AssertCssPropertyZeroBlueCast(neonCss, "CosmicNeon.uss", ":root", "--pd-glass-top");
            AssertCssPropertyZeroBlueCast(neonCss, "CosmicNeon.uss", ":root", "--pd-glass-bottom");
            AssertCssPropertyZeroBlueCast(neonCss, "CosmicNeon.uss", ".pd-neon-cell", "background-color");

            // PlanetDiscoverDesignSystem.uss surfaces & Settings modal
            string[] designSelectors =
            {
                ".pd-modal-backdrop",
                ".pd-glass",
                ".pd-glass-elevated",
                ".pd-card-interactive",
                "#SettingsModalRoot .pd-settings-window",
                "#SettingsModalRoot .pd-settings-card",
                "#SettingsModalRoot .pd-settings-row"
            };
            foreach (string sel in designSelectors)
                AssertCssPropertyZeroBlueCast(designCss, "PlanetDiscoverDesignSystem.uss", sel, "background-color");

            // CommonPanels.uss surfaces
            string[] commonSelectors =
            {
                ".pd-overlay",
                ".pd-panel",
                ".pd-card",
                ".pd-dark-tooltip",
                ".pd-fullscreen-bg"
            };
            foreach (string sel in commonSelectors)
                AssertCssPropertyZeroBlueCast(commonCss, "CommonPanels.uss", sel, "background-color");
        }

        [Test]
        public void ShipForgeModalUss_HasZeroBlueCastOnAllShellAndIconWells()
        {
            string css = StripCssComments(ReadUss("ShipForgeModal.uss"));
            AssertBalancedBraces(css, "ShipForgeModal.uss");

            string[] selectors =
            {
                "#ShipForgeModalBackdrop",
                "#ShipForgeModalBackdrop .sf-shell",
                "#ShipForgeModalBackdrop .sf-bg-scrim",
                "#ShipForgeModalBackdrop .sf-left-col",
                "#ShipForgeModalBackdrop .sf-right-col",
                "#ShipForgeModalBackdrop .sf-recipe-card",
                "#ShipForgeModalBackdrop .sf-card-icon-box",
                "#ShipForgeModalBackdrop .sf-mat-tile",
                "#ShipForgeModalBackdrop .sf-submodal-bg"
            };

            foreach (string sel in selectors)
                AssertCssPropertyZeroBlueCast(css, "ShipForgeModal.uss", sel, "background-color");
        }

        [Test]
        public void ShipEquipmentModalUss_HasZeroBlueCast_AndKeepsTransparentSkillIconBoxes()
        {
            string css = StripCssComments(ReadUss("ShipEquipmentModal.uss"));
            AssertBalancedBraces(css, "ShipEquipmentModal.uss");

            string[] selectors =
            {
                ".shipmenu-backdrop",
                ".shipmenu-backdrop .shipmenu-window",
                ".shipmenu-backdrop .shipmenu-slot-card",
                ".shipmenu-backdrop .shipmenu-slot-icon-box",
                ".shipmenu-backdrop .shipmenu-item-icon-frame"
            };

            foreach (string sel in selectors)
                AssertCssPropertyZeroBlueCast(css, "ShipEquipmentModal.uss", sel, "background-color");

            string[] transparentSkillBoxes =
            {
                ".shipmenu-backdrop .shipmenu-skill-icon-box",
                ".shipmenu-backdrop .shipmenu-skill-inspector-icon-box"
            };
            foreach (string sel in transparentSkillBoxes)
            {
                List<string> bgs = ExtractCssPropertyValues(css, sel, "background-color");
                Assert.IsNotEmpty(bgs, $"ShipEquipmentModal.uss: background-color ausente em '{sel}'.");
                foreach (string raw in bgs)
                {
                    CssColor c = ParseCssColor(raw, $"ShipEquipmentModal.uss {sel} background-color");
                    Assert.LessOrEqual(c.A, 0.001f,
                        $"ShipEquipmentModal.uss [{sel}] deve manter fundo transparente (obtido '{raw}').");
                }

                List<string> borders = ExtractCssPropertyValues(css, sel, "border-width");
                Assert.IsNotEmpty(borders, $"ShipEquipmentModal.uss: border-width ausente em '{sel}'.");
                foreach (string raw in borders)
                {
                    Assert.IsTrue(Regex.IsMatch(raw.Trim(), @"^0(?:px)?$"),
                        $"ShipEquipmentModal.uss [{sel}] deve manter border-width: 0 (obtido '{raw}').");
                }
            }
        }

        [Test]
        public void All49Wave2ModalUssFiles_HaveBalancedBraces_ZeroForbiddenUnicode_AndSaveLoadContrast()
        {
            Assert.AreEqual(55, Wave2ModalPanelUssFiles.Length,
                "A lista de regressao da Wave 2 (incl. 5 USS pos-Wave-2) deve conter exatamente os 55 arquivos USS de modais/paineis.");

            var unique = new HashSet<string>(Wave2ModalPanelUssFiles, StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(Wave2ModalPanelUssFiles.Length, unique.Count,
                "A lista Wave2ModalPanelUssFiles nao pode conter duplicatas.");

            var unicodeViolations = new List<string>();
            foreach (string rel in Wave2ModalPanelUssFiles)
            {
                string cssNoComments = StripCssComments(ReadUss(rel));
                AssertBalancedBraces(cssNoComments, rel);

                string[] lines = cssNoComments.Split('\n');
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    for (int k = 0; k < line.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                            ? char.ConvertToUtf32(line, k++)
                            : line[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            unicodeViolations.Add($"{rel}:{lineIdx + 1} U+{cp:X4}");
                            break;
                        }
                    }
                }
            }

            Assert.IsEmpty(unicodeViolations,
                "Glifos/emojis Unicode proibidos encontrados nos USS da Wave 2:\n"
                + string.Join("\n", unicodeViolations));

            string saveLoadRaw = ReadUss("SaveLoadAlertModal.uss");
            Assert.IsFalse(saveLoadRaw.IndexOf("#0b0b0f", StringComparison.OrdinalIgnoreCase) >= 0,
                "SaveLoadAlertModal.uss nao pode conter #0b0b0f (contraste ilegivel).");
        }

        [Test]
        public void CentralCSharpThemeClasses_HaveNeutralZeroBlueModalAndCardBackgrounds()
        {
            var checks = new[]
            {
                ("Scripts/Presentation/UI/CosmicTheme/CosmicTheme.cs", "CosmicTheme", new[] { "Void", "GlassTop", "GlassBottom" }),
                ("Scripts/Presentation/UI/CosmicNeon/CosmicNeonTheme.cs", "CosmicNeonTheme", new[] { "Glass", "GlassDeep" }),
                ("Scripts/Presentation/UI/PDDesignSystem.cs", "PDDesignSystem", new[] { "BgBackdrop", "BgGlass", "BgSubtle", "BgInput" }),
                ("Scripts/Presentation/UI/UniversalNpcShopView.cs", "UniversalNpcShopView", new[] { "BackdropTint", "CardBg" }),
                ("Scripts/Presentation/UI/SplitCharacterModalPanel.Equipment.cs", "SplitCharacterModalPanel.Equipment", new[] { "EquipPanelDarkBg", "EquipCardDarkBg" }),
                ("Scripts/Presentation/UI/SplitCharacterModalPanel.GemSockets.cs", "SplitCharacterModalPanel.GemSockets", new[] { "GemPanelSolidBg", "GemCardSolidBg" })
            };

            foreach (var (relPath, label, fields) in checks)
            {
                string code = StripCSharpComments(ReadAssetFile(relPath));
                foreach (string field in fields)
                    AssertCsFieldNeutralZeroBlue(code, label, field);
            }

            // CosmicAuraFrame.cs define os stops top/bot em DrawGlassFill (incl. ambos os ramos ternarios).
            string auraCode = StripCSharpComments(ReadAssetFile("Scripts/Presentation/UI/CosmicTheme/CosmicAuraFrame.cs"));
            string drawGlassBody = ExtractMethodBody(auraCode, @"\bvoid\s+DrawGlassFill\s*\([^)]*\)\s*\{");
            foreach (string varName in new[] { "top", "bot" })
            {
                Match decl = Regex.Match(drawGlassBody, @"\bColor\s+" + varName + @"\s*=\s*([^;]+);", RegexOptions.Singleline);
                Assert.IsTrue(decl.Success, $"CosmicAuraFrame.DrawGlassFill: declaracao 'Color {varName}' nao encontrada.");

                MatchCollection colorMatches = Regex.Matches(
                    decl.Groups[1].Value,
                    @"new\s+(?:UnityEngine\.)?Color\s*\([^)]+\)");
                Assert.Greater(colorMatches.Count, 0,
                    $"CosmicAuraFrame.DrawGlassFill.{varName}: nenhum literal 'new Color(...)' encontrado.");

                for (int i = 0; i < colorMatches.Count; i++)
                {
                    CsColor c = ParseCsColorLiteral(colorMatches[i].Value, $"CosmicAuraFrame.DrawGlassFill.{varName}[{i}]");
                    AssertNeutralZeroBlue(c, $"CosmicAuraFrame.DrawGlassFill.{varName}[{i}]");
                }
            }
        }

        private static readonly string[] PreviouslySkippedResourceUiUssFiles =
        {
            "ArmorSetBonusesPanel.uss",
            "CharacterNavBridge.uss",
            "DeathRewindNoticeModal.uss",
            "DreamSleepPrelude.uss",
            "FarmInventoryTab.uss",
            "PlanetDiscoverGlobalTypography.uss",
            "SpaceBlackHoleAndMagneticOverlay.uss",
            "SpaceMissileLockOverlay.uss",
            "SpaceSolarAtmosphere.uss",
            "SpaceStarMapSun.uss",
            "TreasureChestLootModal.uss"
        };

        private static readonly string[] Batch2ZeroBlueUssFiles =
        {
            // Explicitly audited Batch-2 modal/HUD surfaces (12)
            "ShipForgeModal.uss",
            "HangarShipSelectModal.uss",
            "HangarFleetBuilder.uss",
            "DwarfWorkshopHubModal.uss",
            "SpaceDeathModal.uss",
            "SpaceStarAtlasModal.uss",
            "BossBuffWarningModal.uss",
            "CosmicMiniToastModal.uss",
            "ProfessionConstellation.uss",
            "TerraNovaBaseAaa.uss",
            "PlanetaryConquestModals.uss",
            "MissionsJournalTab.uss",
            // Additional Batch-2 neutralized modal/panel USS files (6)
            "AureaNexoDistrictModals.uss",
            "ClanOrganizationTab.uss",
            "KitchenCookingModal.uss",
            "MotherShipPropulsionTutorial.uss",
            "MotherShipReactorControl.uss",
            "ShipEquipmentModal.uss",
            // Post-Wave-2 zero-blue modal/showcase/HUD USS files (5)
            "DriveBossSkillUx.uss",
            "GlobalMarketModal.uss",
            "MountShowcaseModal.uss",
            "SpaceEnemyShipSkillUx.uss",
            "XpGainPopup.uss"
        };

        // Explicit legacy exception out of the 66 Resources/UI USS files that cannot yet
        // pass the strict literal zero-dark-blue background-color audit as-is:
        // - CosmicNeon.uss: 0 dark-blue literal hits, 1 var(--pd-gold) background-color.
        private static readonly string[] LegacyZeroBlueAuditExclusions =
        {
            "CosmicNeon.uss"
        };

        private static void AssertCsBackgroundAssignmentNeutralZeroBlue(string codeNoComments, string fileLabel, string targetVar)
        {
            var rx = new Regex(
                @"\b" + Regex.Escape(targetVar) + @"\.style\.backgroundColor\s*=\s*([^;]+);",
                RegexOptions.Singleline);
            Match m = rx.Match(codeNoComments);
            Assert.IsTrue(m.Success, $"{fileLabel}: atribuicao '{targetVar}.style.backgroundColor' nao encontrada.");
            CsColor c = ParseCsColorLiteral(m.Groups[1].Value, $"{fileLabel}.{targetVar}.style.backgroundColor");
            AssertNeutralZeroBlue(c, $"{fileLabel}.{targetVar}.style.backgroundColor");
        }

        [Test]
        public void All61ResourceUiUssFiles_HaveBalancedBraces_AndZeroForbiddenUnicode()
        {
            string uiRoot = Path.Combine(ResolveAssetsRoot(), "Resources", "UI");
            Assert.IsTrue(Directory.Exists(uiRoot), $"Diretorio ausente: {uiRoot}");

            string[] fullPaths = Directory.GetFiles(uiRoot, "*.uss", SearchOption.AllDirectories);
            var relPaths = new List<string>(fullPaths.Length);
            var relSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < fullPaths.Length; i++)
            {
                string rel = fullPaths[i].Substring(uiRoot.Length)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace(Path.DirectorySeparatorChar, '/');
                relPaths.Add(rel);
                relSet.Add(rel);
            }

            relPaths.Sort(StringComparer.Ordinal);
            Assert.GreaterOrEqual(relPaths.Count, 66,
                $"Esperados ao menos 66 arquivos USS em Resources/UI (encontrados: {relPaths.Count}).");

            var prevUnique = new HashSet<string>(PreviouslySkippedResourceUiUssFiles, StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(PreviouslySkippedResourceUiUssFiles.Length, prevUnique.Count,
                "A lista PreviouslySkippedResourceUiUssFiles nao pode conter duplicatas.");

            for (int i = 0; i < PreviouslySkippedResourceUiUssFiles.Length; i++)
            {
                string expected = PreviouslySkippedResourceUiUssFiles[i];
                Assert.IsTrue(relSet.Contains(expected),
                    $"Arquivo USS anteriormente ignorado nao encontrado em Resources/UI: {expected}");
            }

            var trackedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Wave2ModalPanelUssFiles.Length; i++)
            {
                string expected = Wave2ModalPanelUssFiles[i];
                Assert.IsTrue(relSet.Contains(expected),
                    $"Arquivo USS da Wave 2 nao encontrado em Resources/UI: {expected}");
                trackedSet.Add(expected);
            }
            for (int i = 0; i < PreviouslySkippedResourceUiUssFiles.Length; i++)
                trackedSet.Add(PreviouslySkippedResourceUiUssFiles[i]);
            for (int i = 0; i < Batch2ZeroBlueUssFiles.Length; i++)
            {
                string expected = Batch2ZeroBlueUssFiles[i];
                Assert.IsTrue(relSet.Contains(expected),
                    $"Arquivo USS da Batch 2 nao encontrado em Resources/UI: {expected}");
                trackedSet.Add(expected);
            }

            var untracked = new List<string>();
            for (int i = 0; i < relPaths.Count; i++)
            {
                if (!trackedSet.Contains(relPaths[i]))
                    untracked.Add(relPaths[i]);
            }
            Assert.IsEmpty(untracked,
                "Arquivos USS em Resources/UI nao rastreados em GlobalModalBlackBackgroundTests:\n"
                + string.Join("\n", untracked));

            var unicodeViolations = new List<string>();
            for (int i = 0; i < relPaths.Count; i++)
            {
                string rel = relPaths[i];
                string cssNoComments = StripCssComments(ReadUss(rel));
                AssertBalancedBraces(cssNoComments, rel);

                string[] lines = cssNoComments.Split('\n');
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    for (int k = 0; k < line.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                            ? char.ConvertToUtf32(line, k++)
                            : line[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            unicodeViolations.Add($"{rel}:{lineIdx + 1} U+{cp:X4}");
                            break;
                        }
                    }
                }
            }

            Assert.IsEmpty(unicodeViolations,
                "Glifos/emojis Unicode proibidos encontrados nos USS de Resources/UI:\n"
                + string.Join("\n", unicodeViolations));
        }

        [Test]
        public void Batch2NeutralizedModalUssFiles_HaveZeroDarkBlueBackgrounds()
        {
            var unique = new HashSet<string>(Batch2ZeroBlueUssFiles, StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(Batch2ZeroBlueUssFiles.Length, unique.Count,
                "A lista Batch2ZeroBlueUssFiles nao pode conter duplicatas.");

            var exclusions = new HashSet<string>(LegacyZeroBlueAuditExclusions, StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(LegacyZeroBlueAuditExclusions.Length, exclusions.Count,
                "A lista LegacyZeroBlueAuditExclusions nao pode conter duplicatas.");
            for (int i = 0; i < LegacyZeroBlueAuditExclusions.Length; i++)
            {
                Assert.IsFalse(unique.Contains(LegacyZeroBlueAuditExclusions[i]),
                    $"'{LegacyZeroBlueAuditExclusions[i]}' nao pode estar em Batch2ZeroBlueUssFiles e LegacyZeroBlueAuditExclusions ao mesmo tempo.");
            }

            var filesToAudit = new List<string>(Batch2ZeroBlueUssFiles);
            var auditedSet = new HashSet<string>(Batch2ZeroBlueUssFiles, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Wave2ModalPanelUssFiles.Length; i++)
            {
                string rel = Wave2ModalPanelUssFiles[i];
                if (!exclusions.Contains(rel) && auditedSet.Add(rel))
                    filesToAudit.Add(rel);
            }
            for (int i = 0; i < PreviouslySkippedResourceUiUssFiles.Length; i++)
            {
                string rel = PreviouslySkippedResourceUiUssFiles[i];
                if (!exclusions.Contains(rel) && auditedSet.Add(rel))
                    filesToAudit.Add(rel);
            }

            var rawDeclRx = new Regex(@"(?<![A-Za-z0-9_-])background-color\s*:", RegexOptions.IgnoreCase);
            var propRx = new Regex(@"(?<![A-Za-z0-9_-])background-color\s*:\s*([^;!}]+)", RegexOptions.IgnoreCase);
            var violations = new List<string>();

            for (int i = 0; i < filesToAudit.Count; i++)
            {
                string rel = filesToAudit[i];
                string cssNoComments = StripCssComments(ReadUss(rel));
                AssertBalancedBraces(cssNoComments, rel);

                int rawCount = rawDeclRx.Matches(cssNoComments).Count;
                int matchedCount = 0;

                foreach (Match block in Regex.Matches(cssNoComments, @"([^{}]+)\{([^{}]*)\}"))
                {
                    string selector = NormalizeSelector(block.Groups[1].Value);
                    foreach (Match prop in propRx.Matches(block.Groups[2].Value))
                    {
                        matchedCount++;
                        string raw = prop.Groups[1].Value.Trim();
                        CssColor c = ParseCssColor(raw, $"{rel} [{selector}] background-color");
                        float maxRgb = Math.Max(c.R, Math.Max(c.G, c.B));
                        if (c.A > 0f && maxRgb <= 130f && (c.B - c.R) > 3f)
                        {
                            violations.Add(
                                $"{rel} [{selector}] background-color='{raw}' (r={c.R:0.##}, g={c.G:0.##}, b={c.B:0.##}, a={c.A:0.###}, b-r={c.B - c.R:0.##})");
                        }
                    }
                }

                Assert.AreEqual(rawCount, matchedCount,
                    $"{rel}: contagem de background-color divergente (raw={rawCount}, matched={matchedCount}).");
            }

            Assert.IsEmpty(violations,
                "Fundos escuros azulados (max<=130, a>0, b-r>3) encontrados nos USS auditados (Batch 2 / pos-Wave-2 / Resources/UI):\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void Batch2NeutralizedCSharpSurfaces_HaveNeutralZeroBlueBackgrounds()
        {
            string pdCode = StripCSharpComments(ReadAssetFile("Scripts/Presentation/UI/PDDesignSystem.cs"));
            AssertCsFieldNeutralZeroBlue(pdCode, "PDDesignSystem", "SapphireBg");
            AssertCsFieldNeutralZeroBlue(pdCode, "PDDesignSystem", "SapphireHover");

            string loginCode = StripCSharpComments(ReadAssetFile("Scripts/Presentation/UI/LoginAndMainMenuPanel.cs"));
            AssertCsFieldNeutralZeroBlue(loginCode, "LoginAndMainMenuPanel", "ColSapphireFill");
            AssertCsFieldNeutralZeroBlue(loginCode, "LoginAndMainMenuPanel", "ColSapphireHover");

            Match eyeAssign = Regex.Match(
                loginCode,
                @"\beyeBtn\.style\.backgroundColor\s*=\s*([^;]+);",
                RegexOptions.Singleline);
            Assert.IsTrue(eyeAssign.Success, "LoginAndMainMenuPanel: atribuicao 'eyeBtn.style.backgroundColor' nao encontrada.");
            MatchCollection eyeColors = Regex.Matches(
                eyeAssign.Groups[1].Value,
                @"new\s+(?:UnityEngine\.)?Color\s*\([^)]+\)");
            Assert.Greater(eyeColors.Count, 0,
                "LoginAndMainMenuPanel.eyeBtn.style.backgroundColor: nenhum literal 'new Color(...)' encontrado.");
            for (int i = 0; i < eyeColors.Count; i++)
            {
                CsColor c = ParseCsColorLiteral(eyeColors[i].Value, $"LoginAndMainMenuPanel.eyeBtn.style.backgroundColor[{i}]");
                AssertNeutralZeroBlue(c, $"LoginAndMainMenuPanel.eyeBtn.style.backgroundColor[{i}]");
            }

            string act1Code = StripCSharpComments(ReadAssetFile("Scripts/Presentation/UI/CosmicAct1IntroOverlay.cs"));
            string[] act1Targets =
            {
                "_missionModalBackdrop",
                "interiorFill",
                "innerFrame",
                "nameplate",
                "objBox",
                "_dialogueBar"
            };
            for (int i = 0; i < act1Targets.Length; i++)
                AssertCsBackgroundAssignmentNeutralZeroBlue(act1Code, "CosmicAct1IntroOverlay", act1Targets[i]);
        }
    }
}
