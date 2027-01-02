using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests for the enlarged obsidian-and-gold RTS / Planetary Conquest
    /// build palette: layout metrics across 9 resolutions, 18 unique building artwork PNGs on disk,
    /// resource/chrome icon assets, helper rules, and structural presentation source guards.
    /// Zero engine, editor, presentation, or backend assembly references.
    /// </summary>
    public sealed class SquadBuildPaletteUiTests
    {
        private static readonly (float w, float h)[] TargetResolutions =
        {
            (1024f, 768f),
            (1280f, 720f),
            (1280f, 1024f),
            (1440f, 900f),
            (1920f, 1080f),
            (1920f, 1200f),
            (2560f, 1080f),
            (2560f, 1440f),
            (5120f, 1440f)
        };

        private static readonly string[] RequiredBpLocKeys =
        {
            "bp.title_anu",
            "bp.title_archon",
            "bp.hint",
            "bp.sup_fmt",
            "bp.req_fmt",
            "bp.back"
        };

        private static readonly Regex FloatColorRegex = new Regex(
            @"\bnew\s+Color\s*\(\s*([0-9]*\.?[0-9]+)[fF]?\s*,\s*([0-9]*\.?[0-9]+)[fF]?\s*,\s*([0-9]*\.?[0-9]+)[fF]?(?:\s*,\s*([0-9]*\.?[0-9]+)[fF]?)?\s*\)",
            RegexOptions.Compiled);

        private static readonly Regex Color32Regex = new Regex(
            @"\bnew\s+Color32\s*\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\)",
            RegexOptions.Compiled);

        private static readonly Regex CommentStripRegex = new Regex(
            @"/\*[\s\S]*?\*/|//[^\r\n]*",
            RegexOptions.Compiled);

        private static readonly Regex MetaGuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private static string FindRepoRoot()
        {
            string[] seeds =
            {
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory()
            };

            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadBuildPaletteRules.cs")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root from AppContext.BaseDirectory or current directory.");
            return string.Empty;
        }

        private static string ReadRepoFile(params string[] relativeParts)
        {
            string fullPath = Path.Combine(new[] { FindRepoRoot() }.Concat(relativeParts).ToArray());
            Assert.IsTrue(File.Exists(fullPath), "Expected file to exist: " + fullPath);
            return File.ReadAllText(fullPath);
        }

        private static string ExtractBraceBlock(string source, string marker)
        {
            int idx = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, "Marker not found in source: " + marker);

            int openBrace = source.IndexOf('{', idx + marker.Length);
            Assert.GreaterOrEqual(openBrace, 0, "Opening brace not found after marker: " + marker);

            int depth = 0;
            bool inString = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(idx, i - idx + 1);
                }
            }

            Assert.Fail("Unbalanced braces starting at marker: " + marker);
            return string.Empty;
        }

        private static void AssertResourcePngAndMetaExist(string resourcesRoot, string resourcePath, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(resourcePath), context + ": resource path is empty.");
            string normalized = resourcePath.Replace('/', Path.DirectorySeparatorChar);
            string pngPath = Path.Combine(resourcesRoot, normalized + ".png");
            string metaPath = pngPath + ".meta";

            Assert.IsTrue(File.Exists(pngPath), $"{context}: PNG missing on disk: {pngPath}");
            Assert.IsTrue(File.Exists(metaPath), $"{context}: .meta missing on disk: {metaPath}");

            string metaText = File.ReadAllText(metaPath);
            Assert.IsTrue(MetaGuidRegex.IsMatch(metaText), $"{context}: .meta missing valid 32-hex lowercase GUID: {metaPath}");
        }

        private static byte ToByte(float channel01)
        {
            float clamped = Math.Max(0f, Math.Min(1f, channel01));
            return (byte)Math.Round(clamped * 255f, MidpointRounding.AwayFromZero);
        }

        // ---------------------------------------------------------------------
        // 1. SquadBuildPaletteRules unit tests
        // ---------------------------------------------------------------------

        [Test]
        public void PanelAndCardDimensions_MatchEnlargedSpecAndExceedLegacyByMoreThan6x()
        {
            Assert.AreEqual(3, SquadBuildPaletteRules.Columns);
            Assert.AreEqual(3, SquadBuildPaletteRules.Rows);
            Assert.AreEqual(9, SquadBuildPaletteRules.MaxVisibleCards);

            Assert.AreEqual(280f, SquadBuildPaletteRules.CardWidthBase, 0.001f);
            Assert.AreEqual(148f, SquadBuildPaletteRules.CardHeightBase, 0.001f);

            Assert.AreEqual(900f, SquadBuildPaletteRules.PanelWidthBase, 0.001f);
            Assert.AreEqual(546f, SquadBuildPaletteRules.PanelHeightBase, 0.001f);

            float legacyArea = SquadHudLayoutMetrics.CommandIslandWidth * SquadHudLayoutMetrics.CommandIslandHeight;
            float newArea = SquadBuildPaletteRules.PanelWidthBase * SquadBuildPaletteRules.PanelHeightBase;
            Assert.AreEqual(340f, SquadHudLayoutMetrics.CommandIslandWidth, 0.001f);
            Assert.AreEqual(212f, SquadHudLayoutMetrics.CommandIslandHeight, 0.001f);
            Assert.Greater(newArea / legacyArea, 6.8f, "Enlarged palette area must be ~6.8x larger than legacy 340x212.");
        }

        [Test]
        public void ComputePaletteRect_All9Resolutions_InsideBoundsAndLargerThanLegacy()
        {
            float legacyW = SquadHudLayoutMetrics.CommandIslandWidth;
            float legacyH = SquadHudLayoutMetrics.CommandIslandHeight;

            foreach ((float sw, float sh) in TargetResolutions)
            {
                HudCanvasSize canvas = SquadHudLayoutMetrics.ComputeCanvasSize(sw, sh);
                BuildPaletteRect rect = SquadBuildPaletteRules.ComputePaletteRect(canvas.Width, canvas.Height);

                Assert.Greater(rect.Scale, 0f, $"{sw}x{sh} (canvas {canvas.Width:0.#}x{canvas.Height:0.#}): scale > 0");
                Assert.LessOrEqual(rect.Scale, 1f + 0.0001f, $"{sw}x{sh}: scale <= 1");
                Assert.GreaterOrEqual(rect.Left, -0.001f, $"{sw}x{sh} canvas: Left >= 0");
                Assert.GreaterOrEqual(rect.Top, -0.001f, $"{sw}x{sh} canvas: Top >= 0");
                Assert.LessOrEqual(rect.Right, canvas.Width + 0.001f, $"{sw}x{sh} canvas: Right <= canvasW");
                Assert.LessOrEqual(rect.Bottom, canvas.Height + 0.001f, $"{sw}x{sh} canvas: Bottom <= canvasH");

                BuildPaletteRect rawRect = SquadBuildPaletteRules.ComputePaletteRect(sw, sh);
                Assert.GreaterOrEqual(rawRect.Left, -0.001f, $"{sw}x{sh} raw: Left >= 0");
                Assert.GreaterOrEqual(rawRect.Top, -0.001f, $"{sw}x{sh} raw: Top >= 0");
                Assert.LessOrEqual(rawRect.Right, sw + 0.001f, $"{sw}x{sh} raw: Right <= w");
                Assert.LessOrEqual(rawRect.Bottom, sh + 0.001f, $"{sw}x{sh} raw: Bottom <= h");

                if (Math.Abs(sw - 1920f) < 0.1f && Math.Abs(sh - 1080f) < 0.1f)
                {
                    Assert.AreEqual(1f, rect.Scale, 0.0001f, "1920x1080 must render at exact Scale = 1f.");
                    Assert.AreEqual(900f, rect.Width, 0.01f);
                    Assert.AreEqual(546f, rect.Height, 0.01f);
                    Assert.AreEqual(1006f, rect.Left, 0.01f);
                    Assert.AreEqual(520f, rect.Top, 0.01f);
                }

                bool isKey16by9 =
                    (Math.Abs(sw - 1280f) < 0.1f && Math.Abs(sh - 720f) < 0.1f) ||
                    (Math.Abs(sw - 1920f) < 0.1f && Math.Abs(sh - 1080f) < 0.1f) ||
                    (Math.Abs(sw - 2560f) < 0.1f && Math.Abs(sh - 1440f) < 0.1f);

                if (isKey16by9)
                {
                    Assert.Greater(rect.Width, legacyW, $"{sw}x{sh}: width must strictly exceed legacy {legacyW}.");
                    Assert.Greater(rect.Height, legacyH, $"{sw}x{sh}: height must strictly exceed legacy {legacyH}.");
                    Assert.Greater(rawRect.Width, legacyW, $"{sw}x{sh} raw: width must strictly exceed legacy {legacyW}.");
                    Assert.Greater(rawRect.Height, legacyH, $"{sw}x{sh} raw: height must strictly exceed legacy {legacyH}.");
                }
            }

            BuildPaletteRect compact = SquadBuildPaletteRules.ComputePaletteRect(640f, 400f);
            Assert.Less(compact.Scale, 1f);
            Assert.GreaterOrEqual(compact.Scale, 0.25f);
            Assert.GreaterOrEqual(compact.Left, -0.001f);
            Assert.GreaterOrEqual(compact.Top, -0.001f);
            Assert.LessOrEqual(compact.Right, 640f + 0.001f);
            Assert.LessOrEqual(compact.Bottom, 400f + 0.001f);
        }

        [Test]
        public void ResolveBuildingIconPath_All18BuildingsResolveUniqueExistingPngsWithoutGenericBuildIcon()
        {
            string expTurret = SquadBuildPaletteRules.ResolveBuildingIconPath(
                "exp_torre",
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade",
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade");
            Assert.AreEqual(SquadBuildPaletteRules.DefenseTurretIconPath, expTurret);
            StringAssert.Contains("icon_mod_anu_defense_turret", expTurret);

            Assert.AreEqual(
                SquadBuildPaletteRules.DefenseTurretIconPath,
                SquadBuildPaletteRules.ResolveBuildingIconPath("EXP_TORRE", "", ""));

            Assert.AreEqual(
                "custom/icon_key",
                SquadBuildPaletteRules.ResolveBuildingIconPath("custom_id", " custom/icon_key ", "custom/thumb"));
            Assert.AreEqual(
                "custom/thumb",
                SquadBuildPaletteRules.ResolveBuildingIconPath("custom_id", "   ", " custom/thumb "));
            Assert.AreEqual(
                SquadBuildPaletteRules.BuildEmblemIconPath,
                SquadBuildPaletteRules.ResolveBuildingIconPath("custom_id", null, ""));

            var allBuildings = SquadCatalog.AllBuildings.ToList();
            Assert.AreEqual(18, allBuildings.Count, "Expected exact 18 SquadCatalog.AllBuildings (9 ANU + 9 Archon).");
            Assert.AreEqual(9, allBuildings.Count(b => b.Faction == SquadFaction.Expedition), "Expected 9 ANU buildings.");
            Assert.AreEqual(9, allBuildings.Count(b => b.Faction == SquadFaction.Void), "Expected 9 Archon buildings.");

            string resourcesRoot = Path.Combine(FindRepoRoot(), "Game", "Assets", "Resources");
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SquadBuildingDef def in allBuildings)
            {
                string resolved = SquadBuildPaletteRules.ResolveBuildingIconPath(def.Id, def.IconKey, def.ThumbnailPath);
                Assert.IsFalse(string.IsNullOrWhiteSpace(resolved), $"Building {def.Id}: resolved icon path is empty.");
                Assert.IsFalse(
                    resolved.IndexOf("icon_pc_build", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Building {def.Id}: must not fall back to generic icon_pc_build ({resolved}).");
                Assert.IsTrue(
                    seenPaths.Add(resolved),
                    $"Building {def.Id}: duplicate resolved icon path '{resolved}'.");

                AssertResourcePngAndMetaExist(resourcesRoot, resolved, $"Building '{def.Id}'");
            }
        }

        [Test]
        public void PaletteResourceAndChromeIcons_AllExistOnDiskWithMeta()
        {
            Assert.AreEqual("Textures/UI/Items/res_minerals", SquadBuildPaletteRules.MineralsIconPath);
            Assert.AreEqual("Textures/UI/Items/res_metals", SquadBuildPaletteRules.MetalsIconPath);
            Assert.AreEqual("Textures/UI/PlanetaryConquest/Icons/icon_pc_build", SquadBuildPaletteRules.BuildEmblemIconPath);
            Assert.AreEqual("Textures/UI/PlanetaryConquest/Icons/icon_pc_close", SquadBuildPaletteRules.CloseIconPath);
            Assert.AreEqual("Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_defense_turret", SquadBuildPaletteRules.DefenseTurretIconPath);

            string resourcesRoot = Path.Combine(FindRepoRoot(), "Game", "Assets", "Resources");
            AssertResourcePngAndMetaExist(resourcesRoot, SquadBuildPaletteRules.MineralsIconPath, "MineralsIconPath");
            AssertResourcePngAndMetaExist(resourcesRoot, SquadBuildPaletteRules.MetalsIconPath, "MetalsIconPath");
            AssertResourcePngAndMetaExist(resourcesRoot, SquadBuildPaletteRules.BuildEmblemIconPath, "BuildEmblemIconPath");
            AssertResourcePngAndMetaExist(resourcesRoot, SquadBuildPaletteRules.CloseIconPath, "CloseIconPath");
            AssertResourcePngAndMetaExist(resourcesRoot, SquadBuildPaletteRules.DefenseTurretIconPath, "DefenseTurretIconPath");
        }

        [Test]
        public void ResolveDisplayTitle_PreservesFullNamesWithoutTruncation()
        {
            const string forgeFullName = "Forja Hidro-\u00C9ter ANU";
            Assert.AreEqual(forgeFullName, SquadBuildPaletteRules.ResolveDisplayTitle(forgeFullName));
            Assert.AreEqual(forgeFullName, SquadBuildPaletteRules.ResolveDisplayTitle("  " + forgeFullName + "  "));
            Assert.AreEqual(string.Empty, SquadBuildPaletteRules.ResolveDisplayTitle(null));
            Assert.AreEqual(string.Empty, SquadBuildPaletteRules.ResolveDisplayTitle("   "));

            foreach (SquadBuildingDef def in SquadCatalog.AllBuildings)
            {
                string expected = (def.NamePt ?? string.Empty).Trim();
                Assert.AreEqual(
                    expected,
                    SquadBuildPaletteRules.ResolveDisplayTitle(def.NamePt),
                    $"Building {def.Id}: title must remain untruncated.");
            }
        }

        [Test]
        public void HelperRules_ShouldShow_FormatTag_AndIsDarkBlueRgb()
        {
            Assert.IsTrue(SquadBuildPaletteRules.ShouldShowBuildPalette(true, true, 1));
            Assert.IsTrue(SquadBuildPaletteRules.ShouldShowBuildPalette(true, true, 9));
            Assert.IsFalse(SquadBuildPaletteRules.ShouldShowBuildPalette(false, true, 9));
            Assert.IsFalse(SquadBuildPaletteRules.ShouldShowBuildPalette(true, false, 9));
            Assert.IsFalse(SquadBuildPaletteRules.ShouldShowBuildPalette(true, true, 0));
            Assert.IsFalse(SquadBuildPaletteRules.ShouldShowBuildPalette(true, true, -2));

            Assert.AreEqual("+8 Sup", SquadBuildPaletteRules.FormatSupplyOrFootprintTag(8, 2));
            Assert.AreEqual("+4 Sup", SquadBuildPaletteRules.FormatSupplyOrFootprintTag(4, 3));
            Assert.AreEqual("4x4", SquadBuildPaletteRules.FormatSupplyOrFootprintTag(0, 4));
            Assert.AreEqual("3x3", SquadBuildPaletteRules.FormatSupplyOrFootprintTag(0, 3));
            Assert.AreEqual(string.Empty, SquadBuildPaletteRules.FormatSupplyOrFootprintTag(0, 0));
            Assert.AreEqual(string.Empty, SquadBuildPaletteRules.FormatSupplyOrFootprintTag(-1, -1));

            Assert.IsTrue(SquadBuildPaletteRules.IsDarkBlueRgb(10, 18, 32, 255));
            Assert.IsTrue(SquadBuildPaletteRules.IsDarkBlueRgb(0, 0, 130, 128));
            Assert.IsFalse(SquadBuildPaletteRules.IsDarkBlueRgb(10, 18, 32, 0));
            Assert.IsFalse(SquadBuildPaletteRules.IsDarkBlueRgb(8, 8, 9, 245));
            Assert.IsFalse(SquadBuildPaletteRules.IsDarkBlueRgb(10, 10, 13, 255));
            Assert.IsFalse(SquadBuildPaletteRules.IsDarkBlueRgb(185, 154, 85, 255));
            Assert.IsFalse(SquadBuildPaletteRules.IsDarkBlueRgb(255, 138, 128, 255));
            Assert.IsFalse(SquadBuildPaletteRules.IsDarkBlueRgb(50, 90, 200, 255));
        }

        // ---------------------------------------------------------------------
        // 2. Structural source guards
        // ---------------------------------------------------------------------

        [Test]
        public void InputController_BuildMenuBlock_WiresUniqueIconsAndPaletteContext()
        {
            string source = ReadRepoFile("Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadBattleController.Input.cs");
            string block = ExtractBraceBlock(source, "if (_buildMenu && prim.IsWorker)");
            string codeOnly = CommentStripRegex.Replace(block, string.Empty);

            Assert.IsFalse(
                codeOnly.Contains("\"icon_pc_build\""),
                "Build menu block must not hardcode \"icon_pc_build\" for building cards.");
            StringAssert.Contains("SquadBuildPaletteRules.ResolveBuildingIconPath", codeOnly);
            Assert.IsTrue(
                Regex.IsMatch(codeOnly, @"\bIsBuildItem\s*=\s*true\b"),
                "Build menu block must mark build command buttons with IsBuildItem = true.");
            StringAssert.Contains("SetBuildPaletteContext", codeOnly);
        }

        [Test]
        public void SquadHudBuildPalette_SourceGuards_LayoutIconsSortingOrderAndNeutralObsidianPalette()
        {
            string repo = FindRepoRoot();
            string csPath = Path.Combine(repo, "Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadHud.BuildPalette.cs");
            string metaPath = csPath + ".meta";

            Assert.IsTrue(File.Exists(csPath), "SquadHud.BuildPalette.cs must exist.");
            Assert.IsTrue(File.Exists(metaPath), "SquadHud.BuildPalette.cs.meta must exist.");
            Assert.IsTrue(MetaGuidRegex.IsMatch(File.ReadAllText(metaPath)), "SquadHud.BuildPalette.cs.meta missing valid GUID.");

            string source = File.ReadAllText(csPath);
            string codeOnly = CommentStripRegex.Replace(source, string.Empty);

            StringAssert.Contains("SquadBuildPaletteRules.ComputePaletteRect", codeOnly);
            StringAssert.Contains("MineralsIconPath", codeOnly);
            StringAssert.Contains("MetalsIconPath", codeOnly);
            StringAssert.Contains("ResolveDisplayTitle", codeOnly);
            bool hasDirect420 = Regex.IsMatch(codeOnly, @"\bsortingOrder\s*=\s*420\b");
            bool hasConst420 = false;
            foreach (Match sm in Regex.Matches(codeOnly, @"\bsortingOrder\s*=\s*([A-Za-z_][A-Za-z0-9_]*)\b"))
            {
                string ident = Regex.Escape(sm.Groups[1].Value);
                if (Regex.IsMatch(codeOnly, @"\bconst\s+int\s+" + ident + @"\s*=\s*420\b"))
                {
                    hasConst420 = true;
                    break;
                }
            }
            Assert.IsTrue(
                hasDirect420 || hasConst420,
                "SquadHud.BuildPalette.cs must configure child Canvas sortingOrder = 420 (literal or const int = 420).");

            Assert.IsFalse(codeOnly.Contains("Truncate"), "SquadHud.BuildPalette.cs must have zero Truncate usage.");
            Assert.IsFalse(codeOnly.Contains("CreatePrimitive"), "SquadHud.BuildPalette.cs must have zero CreatePrimitive usage.");
            Assert.IsFalse(codeOnly.Contains("ShortLabel("), "SquadHud.BuildPalette.cs must have zero ShortLabel( calls.");

            foreach (Match m in FloatColorRegex.Matches(codeOnly))
            {
                float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                float a = m.Groups[4].Success ? float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 1f;

                byte rb = ToByte(r);
                byte gb = ToByte(g);
                byte bb = ToByte(b);
                byte ab = ToByte(a);

                Assert.IsFalse(
                    SquadBuildPaletteRules.IsDarkBlueRgb(rb, gb, bb, ab),
                    $"SquadHud.BuildPalette.cs contains forbidden dark-blue Color literal: {m.Value} (RGBA {rb},{gb},{bb},{ab}).");
            }

            foreach (Match m in Color32Regex.Matches(codeOnly))
            {
                byte rb = byte.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                byte gb = byte.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                byte bb = byte.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                byte ab = byte.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);

                Assert.IsFalse(
                    SquadBuildPaletteRules.IsDarkBlueRgb(rb, gb, bb, ab),
                    $"SquadHud.BuildPalette.cs contains forbidden dark-blue Color32 literal: {m.Value}.");
            }
        }

        [Test]
        public void SquadHud_PartialClassAndBuildPaletteHooks_AndTooltipSortingOrder435()
        {
            string source = ReadRepoFile("Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadHud.cs");
            string codeOnly = CommentStripRegex.Replace(source, string.Empty);

            StringAssert.Contains("partial class SquadHud", codeOnly);
            StringAssert.Contains("BuildBuildPalette()", codeOnly);
            StringAssert.Contains("ApplyBuildPaletteLayout(", codeOnly);
            StringAssert.Contains("UpdateBuildPalette(", codeOnly);
            StringAssert.Contains("IsPointerOverBuildPalette(", codeOnly);
            Assert.IsTrue(
                Regex.IsMatch(codeOnly, @"\bsortingOrder\s*=\s*435\b"),
                "SquadHud.cs must set tooltip Canvas sortingOrder = 435 above build palette (420).");
        }

        [Test]
        public void SquadConquestCatalog_ExpTorreUsesDefenseTurretIcon()
        {
            string source = ReadRepoFile("Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadConquestCatalog.cs");
            string block = ExtractBraceBlock(source, "if (expTower != null)");

            StringAssert.Contains("icon_mod_anu_defense_turret", block);
            Assert.IsFalse(
                block.Contains("icon_mod_tower_upgrade"),
                "exp_torre block in SquadConquestCatalog.cs must not keep legacy icon_mod_tower_upgrade.");
        }

        [Test]
        public void ConquestLocalizationExtended_ContainsAll6BuildPaletteKeys()
        {
            string source = ReadRepoFile("Game", "Assets", "Scripts", "Core", "SquadBattle", "ConquestLocalization.Extended.cs");

            foreach (string key in RequiredBpLocKeys)
            {
                StringAssert.Contains("\"" + key + "\"", source, "Missing build palette localization key: " + key);
            }
        }
    }
}
