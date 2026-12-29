using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guards (zero UnityEngine/UnityEditor/TestContext references so
    /// run_core_editmode.py executes 100% of this suite directly) locking in the obsidian-gold
    /// tutorial modal redesign, wide-button pointer placement fixes, Koor shop logic fixes,
    /// cross-tutorial cleanup, texture RGBA/GUID integrity, and zero forbidden Unicode icons.
    /// </summary>
    [TestFixture]
    public sealed class TutorialObsidianOverhaulTests
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex ValidGuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex HexEscapeRegex = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetText(params string[] relativeParts)
        {
            string[] allParts = new string[relativeParts.Length + 1];
            allParts[0] = ResolveGameAssetsRoot();
            Array.Copy(relativeParts, 0, allParts, 1, relativeParts.Length);
            string fullPath = Path.Combine(allParts);
            Assert.IsTrue(File.Exists(fullPath), $"Required file not found: {fullPath}");
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        [Test]
        public void NewObsidianTutorialTextures_ExistValidRgbaNeutralAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var specs = new[]
            {
                new TextureSpec("Resources/Textures/UI/Tutorial/frame_tut_modal_obsidian_9s.png", 512, 512, true),
                new TextureSpec("Resources/Textures/UI/Tutorial/btn_tut_plate_obsidian_9s.png", 512, 112, true),
                new TextureSpec("Resources/Textures/UI/Tutorial/icon_tut_action_spark.png", 96, 96, false)
            };

            Dictionary<string, int> guidCounts = CollectAllMetaGuidCounts(assetsRoot);

            foreach (TextureSpec spec in specs)
            {
                string pngPath = Path.Combine(assetsRoot, spec.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), $"Missing obsidian tutorial texture: {spec.RelativePath}");
                Assert.IsTrue(File.Exists(metaPath), $"Missing .meta for texture: {spec.RelativePath}.meta");

                byte[] rgba = DecodePngRgba8(pngPath, out int width, out int height);
                Assert.AreEqual(spec.ExpectedWidth, width, $"Unexpected PNG width for {spec.RelativePath}");
                Assert.AreEqual(spec.ExpectedHeight, height, $"Unexpected PNG height for {spec.RelativePath}");

                // All 4 outer corners must be fully transparent (clean cutout / rounded silhouette)
                AssertPixelAlphaZero(rgba, width, 0, 0, spec.RelativePath);
                AssertPixelAlphaZero(rgba, width, width - 1, 0, spec.RelativePath);
                AssertPixelAlphaZero(rgba, width, 0, height - 1, spec.RelativePath);
                AssertPixelAlphaZero(rgba, width, width - 1, height - 1, spec.RelativePath);

                int cx = width / 2;
                int cy = height / 2;
                int centerOffset = (cy * width + cx) * 4;
                byte r = rgba[centerOffset];
                byte g = rgba[centerOffset + 1];
                byte b = rgba[centerOffset + 2];
                byte a = rgba[centerOffset + 3];

                if (spec.RequireNeutralObsidianCenter)
                {
                    Assert.GreaterOrEqual(a, (byte)220,
                        $"Center pixel must be opaque on {spec.RelativePath}, got alpha={a}.");
                    Assert.LessOrEqual(Math.Abs(b - r), 12,
                        $"Center pixel must be neutral obsidian (|B-R| <= 12) on {spec.RelativePath}, got RGBA({r},{g},{b},{a}).");
                    Assert.LessOrEqual(r, (byte)28,
                        $"Center pixel R must be <= 28 on {spec.RelativePath}, got RGBA({r},{g},{b},{a}).");
                    Assert.LessOrEqual(g, (byte)28,
                        $"Center pixel G must be <= 28 on {spec.RelativePath}, got RGBA({r},{g},{b},{a}).");
                    Assert.LessOrEqual(b, (byte)28,
                        $"Center pixel B must be <= 28 on {spec.RelativePath}, got RGBA({r},{g},{b},{a}).");
                }
                else
                {
                    Assert.GreaterOrEqual(a, (byte)200,
                        $"Center pixel of action spark icon must be opaque on {spec.RelativePath}, got alpha={a}.");
                }

                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(meta, @"^  textureType:\s*8\s*$", RegexOptions.Multiline),
                    $"{spec.RelativePath}.meta must use Sprite importer (textureType: 8).");
                Assert.IsTrue(Regex.IsMatch(meta, @"^  spriteMode:\s*1\s*$", RegexOptions.Multiline),
                    $"{spec.RelativePath}.meta must use single sprite mode (spriteMode: 1).");
                Assert.IsTrue(Regex.IsMatch(meta, @"^  alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline),
                    $"{spec.RelativePath}.meta must enable alphaIsTransparency: 1.");
                Assert.IsTrue(Regex.IsMatch(meta, @"^    enableMipMap:\s*0\s*$", RegexOptions.Multiline)
                    || Regex.IsMatch(meta, @"^  enableMipMap:\s*0\s*$", RegexOptions.Multiline),
                    $"{spec.RelativePath}.meta must disable mipmaps (enableMipMap: 0).");

                Match guidMatch = ValidGuidRegex.Match(meta);
                Assert.IsTrue(guidMatch.Success,
                    $"{spec.RelativePath}.meta must contain a valid lowercase 32-hex guid.");
                string guid = guidMatch.Groups[1].Value;
                Assert.IsTrue(guidCounts.TryGetValue(guid, out int count) && count == 1,
                    $"GUID {guid} in {spec.RelativePath}.meta must be unique across Game/Assets/**/*.meta (found {count}).");
            }
        }

        [Test]
        public void TutorialSpotlightCoach_UsesObsidianThemeAndWideButtonTopPointer()
        {
            string coachRaw = ReadAssetText("Scripts", "Presentation", "UI", "TutorialSpotlightCoach.cs");
            string coachCode = StripCommentsPreservingStrings(coachRaw);

            StringAssert.Contains("ObsidianModalFramePath", coachCode,
                "TutorialAaaTheme must expose ObsidianModalFramePath.");
            StringAssert.Contains("ObsidianButtonPlatePath", coachCode,
                "TutorialAaaTheme must expose ObsidianButtonPlatePath.");
            StringAssert.Contains("ActionSparkIconPath", coachCode,
                "TutorialAaaTheme must expose ActionSparkIconPath.");

            // ComputePointerPlacement must no longer push arrows to the far side of wide buttons
            string pointerMethod = ExtractMethodBody(coachCode, "ComputePointerPlacement");
            Assert.IsFalse(
                Regex.IsMatch(pointerMethod, @"Distance\s*\(\s*baseRect\.center\s*,\s*avoidCardRect\.center\s*\)\s*\*\s*0\.35f"),
                "ComputePointerPlacement must remove the far-side-wins 0.35f distance bonus.");
            StringAssert.DoesNotContain("* 0.35f", pointerMethod,
                "ComputePointerPlacement must not apply the legacy 0.35f far-side bonus.");

            // Wide horizontal buttons must prefer TOP (2) or BOTTOM (3) edge over left/right gutters
            bool hasWideRatioCheck = Regex.IsMatch(pointerMethod, @"hole\.width\s*>=\s*hole\.height\s*\*\s*1\.8f");
            bool hasTopBottomEdgePreference =
                Regex.IsMatch(pointerMethod, @"(?:\b\w*\.Edge|\bedge|\bcandidateEdge)\s*==\s*2\b")
                && Regex.IsMatch(pointerMethod, @"(?:\b\w*\.Edge|\bedge|\bcandidateEdge)\s*==\s*3\b");
            Assert.IsTrue(hasWideRatioCheck && hasTopBottomEdgePreference,
                "ComputePointerPlacement must detect wide horizontal buttons and prefer TOP/BOTTOM edges (2/3).");

            // PaintSpotlightFx must guard ripple/connector drawing with _lastPointerPlacement.IsValid
            string paintMethod = ExtractMethodBody(coachCode, "PaintSpotlightFx");
            StringAssert.Contains("_lastPointerPlacement.IsValid", paintMethod,
                "PaintSpotlightFx must guard spotlight pointer FX with _lastPointerPlacement.IsValid.");

            // Curtains must block WheelEvent leaks while active
            StringAssert.Contains("WheelEvent", coachCode,
                "TutorialSpotlightCoach curtains must block WheelEvent when blocking outside clicks.");
            Assert.IsTrue(
                Regex.IsMatch(coachCode, @"RegisterCallback<\s*WheelEvent\s*>"),
                "TutorialSpotlightCoach must register a WheelEvent blocker on curtains.");

            // Restoring callout maxHeight must preserve StyleKeyword.Null
            string restoreMethod = ExtractMethodBody(coachCode, "ResolveRestoredCalloutMaxHeight");
            StringAssert.Contains("StyleKeyword.Null", restoreMethod,
                "ResolveRestoredCalloutMaxHeight must preserve StyleKeyword.Null when no explicit maxHeight existed.");

            // Spotlight blur shader must use neutral obsidian default & warm-neutral dim (no blue shift)
            string shaderRaw = ReadAssetText("Resources", "Shaders", "UI", "UI_TutorialSpotlightBlur.shader");
            string shaderCode = StripShaderComments(shaderRaw);

            Assert.IsTrue(
                Regex.IsMatch(shaderCode, @"_DimColor\s*\([^)]*\)\s*=\s*\(\s*0\.012\s*,\s*0\.012\s*,\s*0\.012\s*,"),
                "UI_TutorialSpotlightBlur.shader _DimColor default must be neutral obsidian (0.012, 0.012, 0.012, ...).");
            Assert.IsFalse(
                Regex.IsMatch(shaderCode, @"luma\s*\*\s*0\.84[\s\S]{0,60}luma\s*\*\s*0\.92[\s\S]{0,60}luma\s*\*\s*1\.08"),
                "UI_TutorialSpotlightBlur.shader must remove the cool blue shift (0.84, 0.92, 1.08).");
            Assert.IsTrue(
                Regex.IsMatch(shaderCode, @"luma\s*\*\s*0\.96[\s\S]{0,60}luma\s*\*\s*0\.94[\s\S]{0,60}luma\s*\*\s*0\.90"),
                "UI_TutorialSpotlightBlur.shader must apply the warm-neutral obsidian dim (0.96, 0.94, 0.90).");
        }

        [Test]
        public void KoorDwarfShopTutorial_AaaObsidianLayoutAndLogicFixes()
        {
            string catalogRaw = ReadAssetText("Scripts", "Core", "Story", "KoorDwarfShopTutorialCatalog.cs");
            string catalogCode = StripCommentsPreservingStrings(catalogRaw);

            Assert.IsFalse(
                Regex.IsMatch(catalogCode, "\"\\s*>\\s+"),
                "KoorDwarfShopTutorialCatalog.cs must not contain leading \"> \" prefixes in ActionTip strings.");

            string panelRaw = ReadAssetText("Scripts", "Presentation", "UI", "KoorDwarfShopPanel.cs");
            string panelCode = StripCommentsPreservingStrings(panelRaw);

            StringAssert.Contains("ApplyModalFrame", panelCode,
                "KoorDwarfShopPanel.cs must style the tutorial card with TutorialAaaTheme.ApplyModalFrame.");
            StringAssert.Contains("ApplyPrimaryButton", panelCode,
                "KoorDwarfShopPanel.cs must style the primary tutorial button with TutorialAaaTheme.ApplyPrimaryButton.");
            StringAssert.Contains("ApplySecondaryButton", panelCode,
                "KoorDwarfShopPanel.cs must style secondary tutorial buttons with TutorialAaaTheme.ApplySecondaryButton.");
            StringAssert.Contains("ActionSparkIconPath", panelCode,
                "KoorDwarfShopPanel.cs must render TutorialAaaTheme.ActionSparkIconPath in the practice action box.");
            StringAssert.DoesNotContain("pd-tw-btn-cyan", panelCode,
                "KoorDwarfShopPanel.cs must remove blue pd-tw-btn-cyan styling from the tutorial footer.");

            string tradeBody = ExtractMethodBody(panelCode, "HandleShopTradeAction");
            Assert.IsTrue(
                Regex.IsMatch(tradeBody, @"if\s*\(\s*!ok\s*\)\s*return\s*;"),
                "HandleShopTradeAction must guard failed practice trades with if (!ok) return;.");

            string sellJunkBody = ExtractMethodBody(panelCode, "HandleShopSellJunk");
            Assert.IsTrue(
                Regex.IsMatch(sellJunkBody, @"if\s*\(\s*!ok\s*\)\s*return\s*;"),
                "HandleShopSellJunk must guard failed sell-junk actions with if (!ok) return;.");

            Assert.IsTrue(
                Regex.IsMatch(panelCode, @"SellJunkButtonElement[\s\S]{0,180}enabledInHierarchy")
                    || Regex.IsMatch(panelCode, @"enabledInHierarchy[\s\S]{0,180}SellJunkButtonElement"),
                "KoorDwarfShopPanel.cs must check enabledInHierarchy on SellJunkButtonElement before spotlighting it.");

            // Step 1 must NOT route WasTabPrevPressed() (Q) to Sell
            Assert.IsFalse(
                Regex.IsMatch(panelCode, @"\(\s*DesktopInputRouter\.WasTabPrevPressed\(\)\s*\|\|\s*DesktopInputRouter\.WasTabNextPressed\(\)\s*\)"),
                "KoorDwarfShopPanel.cs must not group WasTabPrevPressed() with WasTabNextPressed() to advance step 1 to Sell.");

            // ESC branch must dismiss visually without permanently completing the tutorial
            Match escBranch = Regex.Match(panelCode, @"if\s*\([^)]*(escape|WasCloseModalPressed)[^)]*\)\s*\{([^}]*)\}", RegexOptions.IgnoreCase);
            if (!escBranch.Success)
            {
                // Support nested if block inside HandleShopTutorialKey/Update
                int escIdx = panelCode.IndexOf("WasCloseModalPressed()", StringComparison.Ordinal);
                if (escIdx < 0) escIdx = panelCode.IndexOf("escapeKey.wasPressedThisFrame", StringComparison.Ordinal);
                Assert.GreaterOrEqual(escIdx, 0, "Could not locate ESC handler branch in KoorDwarfShopPanel.cs.");
                int braceStart = panelCode.IndexOf('{', escIdx);
                Assert.Greater(braceStart, escIdx, "ESC handler branch opening brace not found in KoorDwarfShopPanel.cs.");
                string escBody = ExtractBraceBlock(panelCode, braceStart);
                StringAssert.DoesNotContain("CompleteShopTutorial()", escBody,
                    "KoorDwarfShopPanel.cs must NOT call CompleteShopTutorial() inside the ESC branch.");
            }
            else
            {
                StringAssert.DoesNotContain("CompleteShopTutorial()", escBranch.Groups[2].Value,
                    "KoorDwarfShopPanel.cs must NOT call CompleteShopTutorial() inside the ESC branch.");
            }
        }

        [Test]
        public void AllOtherTutorials_FixStaleSpotlightsBlueTintsAndCleanup()
        {
            // 1. AnuAiGuidePresenterStrip.cs
            string stripRaw = ReadAssetText("Scripts", "Presentation", "UI", "AnuAiGuidePresenterStrip.cs");
            string stripCode = StripCommentsPreservingStrings(stripRaw);
            StringAssert.DoesNotContain("(0.024f, 0.060f, 0.138f", stripCode,
                "AnuAiGuidePresenterStrip.cs must remove the navy-blue (0.024f, 0.060f, 0.138f) background.");
            StringAssert.Contains("_hasShownStep", stripCode,
                "AnuAiGuidePresenterStrip.cs must guard ReplayCurrentLine with _hasShownStep.");

            // 2. GlobalChatTutorial.cs
            string chatRaw = ReadAssetText("Scripts", "Presentation", "UI", "GlobalChatTutorial.cs");
            string chatCode = StripCommentsPreservingStrings(chatRaw);
            StringAssert.Contains("UIInputBlocker.RegisterPickArea(_card)", chatCode,
                "GlobalChatTutorial.cs must register _card with UIInputBlocker.RegisterPickArea(_card).");
            StringAssert.Contains("public void Dispose()", chatCode,
                "GlobalChatTutorial.cs must expose public void Dispose() for clean teardown.");
            AssertCompactButtonPadding(chatCode, "GlobalChatTutorial.cs", 18f);

            // 3. LevelUpPointsTutorial.cs
            string lvlRaw = ReadAssetText("Scripts", "Presentation", "UI", "LevelUpPointsTutorial.cs");
            string lvlCode = StripCommentsPreservingStrings(lvlRaw);
            StringAssert.Contains("if (IsOpen)", lvlCode,
                "LevelUpPointsTutorial.cs Open() must guard against double-open with if (IsOpen).");
            StringAssert.Contains("IsVisibleElement", lvlCode,
                "LevelUpPointsTutorial.cs must verify spotlight target visibility with IsVisibleElement.");
            StringAssert.Contains("UIInputBlocker.RegisterPickArea(_card)", lvlCode,
                "LevelUpPointsTutorial.cs must register _card with UIInputBlocker.RegisterPickArea(_card).");
            AssertCompactButtonPadding(lvlCode, "LevelUpPointsTutorial.cs", 18f);

            // 4. PartnerAiTutorialOverlay.cs
            string partnerRaw = ReadAssetText("Scripts", "Presentation", "Party", "PartnerAiTutorialOverlay.cs");
            string partnerCode = StripCommentsPreservingStrings(partnerRaw);
            StringAssert.Contains("Mathf.Clamp(step", partnerCode,
                "PartnerAiTutorialOverlay.cs must clamp step directly with Mathf.Clamp(step.");
            StringAssert.Contains("OnUiButtonClicked", partnerCode,
                "PartnerAiTutorialOverlay.cs must route button/key actions through OnUiButtonClicked.");

            // 5. MotherShipPropulsionTutorial.uss
            string propUssRaw = ReadAssetText("Resources", "UI", "MotherShipPropulsionTutorial.uss");
            string propUss = StripCssComments(propUssRaw);
            AssertBalancedBraces(propUss, "MotherShipPropulsionTutorial.uss");
            Assert.IsFalse(Regex.IsMatch(propUss, @"rgb\(\s*14\s*,\s*26\s*,\s*48\s*\)"),
                "MotherShipPropulsionTutorial.uss must remove blue rgb(14, 26, 48).");
            Assert.IsFalse(Regex.IsMatch(propUss, @"rgb\(\s*34\s*,\s*86\s*,\s*138\s*\)"),
                "MotherShipPropulsionTutorial.uss must remove blue rgb(34, 86, 138).");
            Assert.IsFalse(Regex.IsMatch(propUss, @"rgb\(\s*14\s*,\s*24\s*,\s*46\s*\)"),
                "MotherShipPropulsionTutorial.uss must remove blue rgb(14, 24, 46).");

            // 6. SpaceFlightTutorialOverlay.cs
            string spaceRaw = ReadAssetText("Scripts", "Presentation", "UI", "SpaceFlightTutorialOverlay.cs");
            string spaceCode = StripCommentsPreservingStrings(spaceRaw);
            StringAssert.Contains("DesktopInputRouter.WasCloseModalPressed()", spaceCode,
                "SpaceFlightTutorialOverlay.cs must use DesktopInputRouter.WasCloseModalPressed() for ESC.");
            StringAssert.DoesNotContain("(0.006f, 0.014f, 0.036f", spaceCode,
                "SpaceFlightTutorialOverlay.cs must remove the double-dimmed navy backdrop (0.006f, 0.014f, 0.036f).");

            // 7. Zero forbidden Unicode emoji/icon glyphs across all tutorial files touched by this overhaul
            string[] csFiles =
            {
                "Scripts/Presentation/UI/TutorialSpotlightCoach.cs",
                "Scripts/Core/Story/KoorDwarfShopTutorialCatalog.cs",
                "Scripts/Presentation/UI/KoorDwarfShopPanel.cs",
                "Scripts/Presentation/UI/AnuAiGuidePresenterStrip.cs",
                "Scripts/Presentation/UI/GlobalChatTutorial.cs",
                "Scripts/Presentation/UI/LevelUpPointsTutorial.cs",
                "Scripts/Presentation/UI/LevelUpPointsTutorialDriver.cs",
                "Scripts/Presentation/UI/GameplayTutorialOverlay.cs",
                "Scripts/Presentation/Party/PartnerAiTutorialOverlay.cs",
                "Scripts/Presentation/UI/MotherShipPropulsionTutorialOverlay.cs",
                "Scripts/Presentation/UI/SpaceFlightTutorialOverlay.cs"
            };

            var violations = new List<string>();
            foreach (string rel in csFiles)
            {
                string src = ReadAssetText(rel.Split('/'));
                CollectForbiddenUnicodeInCSharpStrings(src, Path.GetFileName(rel), violations);
            }

            CollectForbiddenUnicodeInPlainText(propUss, "MotherShipPropulsionTutorial.uss", violations);

            string shaderRaw = ReadAssetText("Resources", "Shaders", "UI", "UI_TutorialSpotlightBlur.shader");
            CollectForbiddenUnicodeInPlainText(StripShaderComments(shaderRaw), "UI_TutorialSpotlightBlur.shader", violations);

            Assert.IsEmpty(violations,
                "Forbidden Unicode emoji/icon glyphs detected:\n" + string.Join("\n", violations));
        }

        private readonly struct TextureSpec
        {
            public readonly string RelativePath;
            public readonly int ExpectedWidth;
            public readonly int ExpectedHeight;
            public readonly bool RequireNeutralObsidianCenter;

            public TextureSpec(string relativePath, int expectedWidth, int expectedHeight, bool requireNeutralObsidianCenter)
            {
                RelativePath = relativePath;
                ExpectedWidth = expectedWidth;
                ExpectedHeight = expectedHeight;
                RequireNeutralObsidianCenter = requireNeutralObsidianCenter;
            }
        }

        private static Dictionary<string, int> CollectAllMetaGuidCounts(string assetsRoot)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string metaFile in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                string txt = File.ReadAllText(metaFile, Encoding.UTF8);
                Match m = ValidGuidRegex.Match(txt);
                if (!m.Success) continue;
                string guid = m.Groups[1].Value;
                counts[guid] = counts.TryGetValue(guid, out int prev) ? prev + 1 : 1;
            }
            return counts;
        }

        private static void AssertPixelAlphaZero(byte[] rgba, int width, int x, int y, string label)
        {
            byte alpha = rgba[(y * width + x) * 4 + 3];
            Assert.AreEqual((byte)0, alpha, $"Outer corner ({x},{y}) must have alpha == 0 in {label}, got {alpha}.");
        }

        private static byte[] DecodePngRgba8(string pngPath, out int width, out int height)
        {
            byte[] file = File.ReadAllBytes(pngPath);
            Assert.Greater(file.Length, 32, $"PNG file too small: {pngPath}");
            for (int i = 0; i < PngSignature.Length; i++)
                Assert.AreEqual(PngSignature[i], file[i], $"Invalid PNG signature in {pngPath}");

            width = 0;
            height = 0;
            bool sawIhdr = false;
            bool sawIend = false;
            using var idat = new MemoryStream();

            int pos = 8;
            while (pos + 12 <= file.Length)
            {
                int chunkLen = ReadBigEndianInt32(file, pos);
                Assert.GreaterOrEqual(chunkLen, 0, $"Negative PNG chunk length in {pngPath}");
                string chunkType = Encoding.ASCII.GetString(file, pos + 4, 4);
                int dataStart = pos + 8;
                Assert.LessOrEqual(dataStart + chunkLen + 4, file.Length, $"Truncated PNG chunk '{chunkType}' in {pngPath}");

                if (chunkType == "IHDR")
                {
                    Assert.AreEqual(13, chunkLen, $"Invalid IHDR length in {pngPath}");
                    width = ReadBigEndianInt32(file, dataStart);
                    height = ReadBigEndianInt32(file, dataStart + 4);
                    byte bitDepth = file[dataStart + 8];
                    byte colorType = file[dataStart + 9];
                    byte compression = file[dataStart + 10];
                    byte filter = file[dataStart + 11];
                    byte interlace = file[dataStart + 12];
                    Assert.AreEqual((byte)8, bitDepth, $"Expected 8-bit PNG in {pngPath}");
                    Assert.AreEqual((byte)6, colorType, $"Expected RGBA8 (colorType 6) PNG in {pngPath}");
                    Assert.AreEqual((byte)0, compression, $"Unsupported PNG compression in {pngPath}");
                    Assert.AreEqual((byte)0, filter, $"Unsupported PNG filter method in {pngPath}");
                    Assert.AreEqual((byte)0, interlace, $"Expected non-interlaced PNG in {pngPath}");
                    sawIhdr = true;
                }
                else if (chunkType == "IDAT")
                {
                    idat.Write(file, dataStart, chunkLen);
                }
                else if (chunkType == "IEND")
                {
                    sawIend = true;
                    break;
                }

                pos = dataStart + chunkLen + 4;
            }

            Assert.IsTrue(sawIhdr, $"Missing IHDR chunk in {pngPath}");
            Assert.IsTrue(sawIend, $"Missing IEND chunk in {pngPath}");
            Assert.Greater(width, 0, $"Invalid PNG width in {pngPath}");
            Assert.Greater(height, 0, $"Invalid PNG height in {pngPath}");

            byte[] zlibBytes = idat.ToArray();
            Assert.Greater(zlibBytes.Length, 6, $"IDAT stream too small in {pngPath}");
            int deflateOffset = (zlibBytes[1] & 0x20) != 0 ? 6 : 2;
            int deflateLength = zlibBytes.Length - deflateOffset - 4;
            Assert.Greater(deflateLength, 0, $"Invalid zlib stream length in {pngPath}");

            const int bpp = 4;
            int stride = width * bpp;
            byte[] raw = new byte[height * (1 + stride)];

            using (var ms = new MemoryStream(zlibBytes, deflateOffset, deflateLength))
            using (var deflate = new DeflateStream(ms, CompressionMode.Decompress))
            {
                int totalRead = 0;
                while (totalRead < raw.Length)
                {
                    int n = deflate.Read(raw, totalRead, raw.Length - totalRead);
                    if (n <= 0) break;
                    totalRead += n;
                }
                Assert.AreEqual(raw.Length, totalRead, $"Unexpected decompressed byte count in {pngPath}");
            }

            byte[] rgba = new byte[height * stride];
            for (int y = 0; y < height; y++)
            {
                int srcRow = y * (1 + stride);
                byte filterType = raw[srcRow];
                int dstRow = y * stride;
                int prevRow = dstRow - stride;

                for (int x = 0; x < stride; x++)
                {
                    byte cur = raw[srcRow + 1 + x];
                    int left = x >= bpp ? rgba[dstRow + x - bpp] : 0;
                    int up = y > 0 ? rgba[prevRow + x] : 0;
                    int upLeft = (y > 0 && x >= bpp) ? rgba[prevRow + x - bpp] : 0;

                    int recon;
                    switch (filterType)
                    {
                        case 0: recon = cur; break;
                        case 1: recon = cur + left; break;
                        case 2: recon = cur + up; break;
                        case 3: recon = cur + ((left + up) >> 1); break;
                        case 4: recon = cur + PaethPredictor(left, up, upLeft); break;
                        default:
                            Assert.Fail($"Unsupported PNG scanline filter type {filterType} at row {y} in {pngPath}");
                            recon = 0;
                            break;
                    }
                    rgba[dstRow + x] = (byte)(recon & 0xFF);
                }
            }

            return rgba;
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
        }

        private static int PaethPredictor(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            return pb <= pc ? b : c;
        }

        private static void AssertCompactButtonPadding(string code, string fileName, float maxPx)
        {
            string body = ExtractMethodBody(code, "MakeGhostButton");
            MatchCollection matches = Regex.Matches(
                body,
                @"\bpadding(?:Left|Right)\s*=\s*([0-9]+(?:\.[0-9]+)?)f?\s*;");
            Assert.Greater(matches.Count, 0, $"Expected paddingLeft/paddingRight assignments in {fileName}.MakeGhostButton.");
            foreach (Match m in matches)
            {
                float px = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                Assert.LessOrEqual(px, maxPx,
                    $"{fileName}.MakeGhostButton must use compact horizontal padding <= {maxPx}px, got {px}px.");
            }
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
                    Assert.GreaterOrEqual(depth, 0, $"Unmatched closing brace in {fileLabel} at index {i}.");
                }
            }
            Assert.AreEqual(0, depth, $"Unbalanced braces in {fileLabel} (final depth={depth}).");
        }

        private static string ExtractMethodBody(string code, string methodName)
        {
            Match m = Regex.Match(
                code,
                @"\b(?:public|private|protected|internal)\s+(?:(?:static|override|virtual|async|sealed)\s+)*[\w<>\[\],.]+\s+"
                + Regex.Escape(methodName) + @"\s*\(");
            Assert.IsTrue(m.Success, $"Method declaration not found: {methodName}");
            int braceStart = code.IndexOf('{', m.Index);
            Assert.Greater(braceStart, m.Index, $"Opening brace not found for method declaration: {methodName}");
            return ExtractBraceBlock(code, braceStart);
        }

        private static string ExtractBraceBlock(string code, int braceStart)
        {
            int depth = 0;
            int n = code.Length;
            for (int i = braceStart; i < n; i++)
            {
                char c = code[i];
                if (c == '"')
                {
                    bool verbatim = (i >= 1 && code[i - 1] == '@')
                        || (i >= 2 && ((code[i - 2] == '@' && code[i - 1] == '$') || (code[i - 2] == '$' && code[i - 1] == '@')));
                    i++;
                    while (i < n)
                    {
                        if (verbatim)
                        {
                            if (i + 1 < n && code[i] == '"' && code[i + 1] == '"') { i += 2; continue; }
                            if (code[i] == '"') break;
                        }
                        else
                        {
                            if (code[i] == '\\') { i += 2; continue; }
                            if (code[i] == '"') break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '\'')
                {
                    i += (i + 1 < n && code[i + 1] == '\\') ? 3 : 2;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(braceStart, i - braceStart + 1);
                }
            }
            Assert.Fail("Unclosed brace block encountered while slicing source code.");
            return string.Empty;
        }

        private static string StripCommentsPreservingStrings(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            int n = src.Length;
            while (i < n)
            {
                char c = src[i];
                if (c == '/' && i + 1 < n && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < n && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }
                if (c == '\'')
                {
                    int charLen = (i + 1 < n && src[i + 1] == '\\') ? 4 : 3;
                    int end = Math.Min(n, i + charLen);
                    sb.Append(src, i, end - i);
                    i = end;
                    continue;
                }
                if (c == '"')
                {
                    bool verbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') || (src[i - 2] == '$' && src[i - 1] == '@')));
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(src[i]);
                        if (verbatim)
                        {
                            if (i + 1 < n && src[i] == '"' && src[i + 1] == '"') { sb.Append(src[i + 1]); i += 2; continue; }
                            if (src[i] == '"') { i++; break; }
                        }
                        else
                        {
                            if (src[i] == '\\' && i + 1 < n) { sb.Append(src[i + 1]); i += 2; continue; }
                            if (src[i] == '"') { i++; break; }
                        }
                        i++;
                    }
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string StripCssComments(string src)
        {
            return Regex.Replace(src, @"/\*[\s\S]*?\*/", match =>
                new string('\n', match.Value.Split('\n').Length - 1));
        }

        private static string StripShaderComments(string src)
        {
            string noBlock = StripCssComments(src);
            var sb = new StringBuilder(noBlock.Length);
            string[] lines = noBlock.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int idx = line.IndexOf("//", StringComparison.Ordinal);
                sb.Append(idx >= 0 ? line.Substring(0, idx) : line);
                sb.Append('\n');
            }
            return sb.ToString();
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

        private static void CollectForbiddenUnicodeInCSharpStrings(string source, string fileLabel, List<string> violations)
        {
            string[] lines = StripCommentsPreservingStrings(source).Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool verbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (verbatim)
                            {
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            else
                            {
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            j++;
                        }
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileLabel}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }
                        if (!verbatim)
                        {
                            foreach (Match m in HexEscapeRegex.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{fileLabel}:{lineIdx + 1} escape U+{cp:X4}");
                                    break;
                                }
                            }
                        }
                        i = j;
                        continue;
                    }
                    i++;
                }
            }
        }

        private static void CollectForbiddenUnicodeInPlainText(string strippedSource, string fileLabel, List<string> violations)
        {
            string[] lines = strippedSource.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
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
                        violations.Add($"{fileLabel}:{lineIdx + 1} U+{cp:X4}");
                        break;
                    }
                }
            }
        }
    }
}
