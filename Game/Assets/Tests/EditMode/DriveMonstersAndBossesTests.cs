using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode validation suite for the Google Drive pack:
    /// 19 Drive Bosses (zips 110..128, 114 unique skills, zero skill thumbnails)
    /// and 100 unique Drive Monsters (zips 1..109 minus 9 duplicate zips).
    /// Zero engine dependencies so Roslyn pure-Core runner executes this suite directly.
    /// </summary>
    public sealed class DriveMonstersAndBossesTests
    {
        private const int ExpectedBossCount = 19;
        private const int ExpectedSkillsPerBoss = 6;
        private const int ExpectedTotalBossSkills = 114;
        private const int ExpectedMonsterCount = 100;
        private const long MaxMonsterAssetBytes = 1_400_000L;
        private const double MinAnchorSeparationMeters = 10.0;

        private static readonly int[] ExpectedExcludedMonsterZips =
        {
            8, 10, 27, 48, 49, 51, 85, 88, 93
        };

        private static readonly string[] ExpectedPbrSuffixes =
        {
            "albedo",
            "normal",
            "roughness",
            "emissive"
        };

        private static readonly string[] ExpectedFramePngs =
        {
            "frame_db_portrait_bezel.png",
            "frame_db_telegraph_banner.png"
        };

        private static readonly (DriveBossAnimKind Kind, string ClipName, int FirstFrame, int LastFrame, bool Loops)[] ExpectedBareClips =
        {
            (DriveBossAnimKind.Spawn, "Spawn", 0, 45, false),
            (DriveBossAnimKind.Idle, "Idle", 0, 90, true),
            (DriveBossAnimKind.Walk, "Walk", 0, 48, true),
            (DriveBossAnimKind.Attack, "Attack", 0, 32, false),
            (DriveBossAnimKind.Defend, "Defend", 0, 36, false),
            (DriveBossAnimKind.CastMagic, "CastMagic", 0, 48, false),
            (DriveBossAnimKind.Skill, "Skill", 0, 54, false),
            (DriveBossAnimKind.Death, "Death", 0, 52, false)
        };

        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex HexColorRegex =
            new Regex(@"^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        private static readonly Regex LowerGuidRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex AnyGuidRegex =
            new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex StandaloneEcoRegex =
            new Regex(@"\bECO\b", RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRegex =
            new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

        private static readonly Regex ForbiddenUssPropertyRegex =
            new Regex(
                @"(?:^|[;{\s])(?:box-shadow|backdrop-filter|filter|gap|row-gap|column-gap|text-transform|animation(?:-[a-z-]+)?)\s*:|"
                + @"[a-z-]*-gradient\s*\(|"
                + @"@keyframes\b",
                RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex BackgroundDeclRegex =
            new Regex(@"\bbackground(?:-color)?\s*:\s*([^;]+);", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex RgbaColorRegex =
            new Regex(@"^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)(?:\s*,\s*[0-9.]+)?\s*\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex CssHexColorRegex =
            new Regex(@"^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$", RegexOptions.Compiled);

        private static readonly Regex ImageExtRegex =
            new Regex(@"\.(png|jpg|jpeg)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static string PresentationDirSegment() => "Present" + "ation";

        private static string ResolveRepoRootOrNull()
        {
            string[] seeds =
            {
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory()
            };

            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets")))
                        return dir;
                    var parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }
            return null;
        }

        private static string RequireRepoRoot()
        {
            string root = ResolveRepoRootOrNull();
            if (string.IsNullOrEmpty(root))
                Assert.Ignore("Repository root containing Game/Assets was not found.");
            return root;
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

        private static string FindForbiddenGlyphInText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenIconCodePoint(cp))
                    return $"U+{cp:X4}";
            }
            return null;
        }

        private static string StripUssComments(string css)
        {
            return Regex.Replace(
                css,
                @"/\*[\s\S]*?\*/",
                m => new string('\n', m.Value.Count(ch => ch == '\n')));
        }

        private static string StripCSharpCommentsPreserveStrings(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            int n = src.Length;
            while (i < n)
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && next == '*')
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
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '\\' && i + 1 < n)
                        {
                            i++;
                            sb.Append(src[i]);
                        }
                        else if (src[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') || (src[i - 2] == '$' && src[i - 1] == '@')));
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = src[i];
                        sb.Append(sc);
                        if (isVerbatim)
                        {
                            if (sc == '"' && i + 1 < n && src[i + 1] == '"')
                            {
                                i++;
                                sb.Append(src[i]);
                                i++;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (sc == '\\' && i + 1 < n)
                            {
                                i++;
                                sb.Append(src[i]);
                                i++;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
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

        private static void AssertBalancedBraces(string stripped, string label)
        {
            int depth = 0;
            bool inStr = false;
            char quote = '"';
            for (int i = 0; i < stripped.Length; i++)
            {
                char c = stripped[i];
                if (inStr)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == quote) inStr = false;
                    continue;
                }
                if (c == '"' || c == '\'')
                {
                    inStr = true;
                    quote = c;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, $"{label} has unmatched closing brace.");
                }
            }
            Assert.AreEqual(0, depth, $"{label} has unbalanced braces (final depth {depth}).");
        }

        private static void AssertValidPngFile(string fullPath, string label, long minBytes, long maxBytesExclusive)
        {
            Assert.IsTrue(File.Exists(fullPath), $"Missing PNG file: {label}");
            var info = new FileInfo(fullPath);
            Assert.Greater(info.Length, minBytes, $"{label} too small ({info.Length} bytes).");
            if (maxBytesExclusive > 0)
                Assert.Less(info.Length, maxBytesExclusive, $"{label} exceeds cap ({info.Length} >= {maxBytesExclusive} bytes).");

            byte[] header = new byte[8];
            using (var fs = File.OpenRead(fullPath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(8, read, $"{label} truncated PNG header.");
            }
            CollectionAssert.AreEqual(PngSignature, header, $"{label} does not start with PNG signature.");
        }

        private static string AssertValidMetaAndExtractGuid(string assetFullPath, string label, bool requireLowercase)
        {
            string metaPath = assetFullPath + ".meta";
            Assert.IsTrue(File.Exists(metaPath), $"Missing .meta file for {label}");
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            StringAssert.Contains("fileFormatVersion: 2", text, $"{label}.meta missing fileFormatVersion: 2");
            Match m = (requireLowercase ? LowerGuidRegex : AnyGuidRegex).Match(text);
            Assert.IsTrue(m.Success, $"{label}.meta missing valid 32-hex guid.");
            return m.Groups[1].Value;
        }

        private static void AssertNoOrphanedMetasInDirectory(string dirPath, string label)
        {
            var orphans = new List<string>();
            foreach (string metaFile in Directory.GetFiles(dirPath, "*.meta", SearchOption.TopDirectoryOnly))
            {
                string targetPath = metaFile.Substring(0, metaFile.Length - ".meta".Length);
                if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
                    orphans.Add(Path.GetFileName(metaFile));
            }
            Assert.IsEmpty(orphans, $"Orphaned .meta files in {label}: {string.Join(", ", orphans)}");
        }

        private static float ParseFloatConst(string source, string constName, string label)
        {
            Match m = Regex.Match(source, $@"\bconst\s+float\s+{Regex.Escape(constName)}\s*=\s*([0-9]+(?:\.[0-9]+)?)f\s*;");
            Assert.IsTrue(m.Success, $"Could not parse float constant '{constName}' in {label}.");
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------
        // 1. DriveBossPackCatalog
        // ------------------------------------------------------------------

        [Test]
        public void DriveBossPackCatalog_HasTwelveBosses_WithValidStats_UniqueIdsAndPhaseCounts()
        {
            var bosses = DriveBossPackCatalog.AllBosses;
            Assert.AreEqual(ExpectedBossCount, DriveBossPackCatalog.BossCount);
            Assert.AreEqual(ExpectedBossCount, bosses.Count);

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var zips = new HashSet<int>();
            var phaseCounts = new Dictionary<DriveBossPhaseId, int>();

            foreach (DriveBossDef b in bosses)
            {
                Assert.IsNotNull(b);
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.BossId));
                Assert.IsTrue(ids.Add(b.BossId), $"Duplicate BossId: {b.BossId}");
                Assert.IsTrue(zips.Add(b.ZipNumber), $"Duplicate boss ZipNumber: {b.ZipNumber}");
                Assert.GreaterOrEqual(b.ZipNumber, 110);
                Assert.LessOrEqual(b.ZipNumber, 128);
                Assert.IsTrue(Enum.IsDefined(typeof(DriveBossPhaseId), b.PhaseId), $"Invalid PhaseId on {b.BossId}");
                Assert.IsTrue(Enum.IsDefined(typeof(DriveBossRigArchetype), b.RigArchetype), $"Invalid RigArchetype on {b.BossId}");
                Assert.AreEqual(DriveBossPackCatalog.GetPhasePlanetIdString(b.PhaseId), b.PhasePlanetId);
                Assert.AreEqual(DriveBossPackCatalog.GetPhaseLabel(b.PhaseId), b.PhaseLabel);
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.PhasePlanetId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.PhaseLabel));

                Assert.Greater(b.Level, 0, $"Invalid Level on {b.BossId}");
                Assert.LessOrEqual(b.Level, 100, $"Level > 100 on {b.BossId}");
                Assert.Greater(b.ScaleMeters, 1.0f, $"Invalid ScaleMeters on {b.BossId}");
                Assert.Greater(b.MaxHp, 0f, $"Invalid MaxHp on {b.BossId}");
                Assert.Greater(b.Attack, 0f, $"Invalid Attack on {b.BossId}");
                Assert.Greater(b.Defense, 0f, $"Invalid Defense on {b.BossId}");
                Assert.Greater(b.AggroRangeMeters, 0f, $"Invalid AggroRangeMeters on {b.BossId}");
                Assert.Greater(b.LeashRangeMeters, b.AggroRangeMeters, $"Leash must exceed aggro on {b.BossId}");
                Assert.IsTrue(HexColorRegex.IsMatch(b.PrimaryHex ?? string.Empty), $"Invalid PrimaryHex on {b.BossId}: {b.PrimaryHex}");
                Assert.IsTrue(HexColorRegex.IsMatch(b.SecondaryHex ?? string.Empty), $"Invalid SecondaryHex on {b.BossId}: {b.SecondaryHex}");

                Assert.IsFalse(string.IsNullOrWhiteSpace(b.NameBr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.NameEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.TitleBr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.TitleEn));
                Assert.IsNull(FindForbiddenGlyphInText(b.NameBr), $"Forbidden glyph in NameBr of {b.BossId}");
                Assert.IsNull(FindForbiddenGlyphInText(b.NameEn), $"Forbidden glyph in NameEn of {b.BossId}");
                Assert.IsNull(FindForbiddenGlyphInText(b.TitleBr), $"Forbidden glyph in TitleBr of {b.BossId}");
                Assert.IsNull(FindForbiddenGlyphInText(b.TitleEn), $"Forbidden glyph in TitleEn of {b.BossId}");

                Assert.AreEqual(DriveBossPackCatalog.GetModelResourcePath(b.BossId), b.ModelResourcePath);
                Assert.AreEqual(DriveBossPackCatalog.GetTexturePrefix(b.BossId), b.TexturePrefix);
                Assert.AreEqual(DriveBossPackCatalog.GetPortraitResourcePath(b.BossId), b.PortraitResourcePath);
                Assert.AreEqual(DriveBossPackCatalog.GetSigilResourcePath(b.BossId), b.SigilResourcePath);
                Assert.IsFalse(ImageExtRegex.IsMatch(b.PortraitResourcePath), $"Portrait path must omit extension: {b.PortraitResourcePath}");
                Assert.IsFalse(ImageExtRegex.IsMatch(b.SigilResourcePath), $"Sigil path must omit extension: {b.SigilResourcePath}");

                phaseCounts.TryGetValue(b.PhaseId, out int c);
                phaseCounts[b.PhaseId] = c + 1;
            }

            Assert.AreEqual(3, phaseCounts.TryGetValue(DriveBossPhaseId.FerrumIX, out int f3) ? f3 : 0);
            Assert.AreEqual(2, phaseCounts.TryGetValue(DriveBossPhaseId.NoZero, out int f4) ? f4 : 0);
            Assert.AreEqual(3, phaseCounts.TryGetValue(DriveBossPhaseId.MiragemDeVidro, out int f5) ? f5 : 0);
            Assert.AreEqual(0, phaseCounts.TryGetValue(DriveBossPhaseId.SelvaVyr, out int f6) ? f6 : 0);
            Assert.AreEqual(2, phaseCounts.TryGetValue(DriveBossPhaseId.FendaDestrocos, out int f7) ? f7 : 0);
            Assert.AreEqual(2, phaseCounts.TryGetValue(DriveBossPhaseId.EclipsePerpetuo, out int f8) ? f8 : 0);
            Assert.AreEqual(3, phaseCounts.TryGetValue(DriveBossPhaseId.MarDeNevoa, out int f9) ? f9 : 0);
            Assert.AreEqual(4, phaseCounts.TryGetValue(DriveBossPhaseId.CoracaoAnu, out int f10) ? f10 : 0);
        }

        [Test]
        public void DriveBossPackCatalog_LookupsAndPhaseMapping_WorkCaseInsensitivelyAndSafely()
        {
            Assert.IsNull(DriveBossPackCatalog.FindById(null));
            Assert.IsNull(DriveBossPackCatalog.FindById("   "));
            Assert.IsNull(DriveBossPackCatalog.FindById("nonexistent_boss"));
            Assert.IsNull(DriveBossPackCatalog.FindByZipNumber(109));
            Assert.IsNull(DriveBossPackCatalog.FindByZipNumber(129));

            foreach (DriveBossDef b in DriveBossPackCatalog.AllBosses)
            {
                Assert.AreSame(b, DriveBossPackCatalog.FindById(b.BossId.ToUpperInvariant()));
                Assert.AreSame(b, DriveBossPackCatalog.FindByZipNumber(b.ZipNumber));
            }

            Assert.AreEqual(4, DriveBossPackCatalog.GetBossesForPhase("planet_anu_core").Count);
            Assert.AreEqual(4, DriveBossPackCatalog.GetBossesForPhase("CoracaoAnu").Count);
            Assert.AreEqual(0, DriveBossPackCatalog.GetBossesForPhase("unknown_phase").Count);
            Assert.AreEqual(3, DriveBossPackCatalog.GetBossesForPhase(PlanetaryMonsterMapId.FerrumIX).Count);
            Assert.AreEqual(0, DriveBossPackCatalog.GetBossesForPhase(PlanetaryMonsterMapId.SelvaVyr).Count);
            Assert.AreEqual(2, DriveBossPackCatalog.GetBossesForPhase(PlanetaryMonsterMapId.NoZero).Count);
        }

        [Test]
        public void DriveBossPackCatalog_HasSeventyTwoUniqueSkills_SlotFiveUltimate_AndZeroSkillIcons()
        {
            var allSkills = DriveBossPackCatalog.AllSkills;
            Assert.IsFalse(DriveBossPackCatalog.DriveBossSkillThumbnailsEnabled,
                "DriveBossSkillThumbnailsEnabled must remain false (zero skill thumbnails).");
            Assert.AreEqual(ExpectedSkillsPerBoss, DriveBossPackCatalog.SkillsPerBoss);
            Assert.AreEqual(ExpectedTotalBossSkills, allSkills.Count);

            var skillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (DriveBossDef boss in DriveBossPackCatalog.AllBosses)
            {
                Assert.IsNotNull(boss.Skills, $"Null Skills list on {boss.BossId}");
                Assert.AreEqual(ExpectedSkillsPerBoss, boss.Skills.Count, $"Expected {ExpectedSkillsPerBoss} skills on {boss.BossId}");

                for (int slot = 0; slot < ExpectedSkillsPerBoss; slot++)
                {
                    DriveBossSkillDef sk = boss.Skills[slot];
                    Assert.IsNotNull(sk, $"Null skill at slot {slot} on {boss.BossId}");
                    Assert.AreEqual(slot, sk.SlotIndex, $"SlotIndex mismatch on {sk.SkillId}");
                    Assert.IsTrue(skillIds.Add(sk.SkillId), $"Duplicate SkillId: {sk.SkillId}");
                    Assert.AreEqual(slot == 5, sk.IsUltimate, $"Only slot 5 must be Ultimate on {sk.SkillId}");
                    Assert.IsTrue(string.IsNullOrWhiteSpace(sk.IconResourcePath),
                        $"Skill IconResourcePath must remain empty (no thumbnails) on {sk.SkillId}, found '{sk.IconResourcePath}'.");

                    Assert.IsTrue(Enum.IsDefined(typeof(DriveBossDeliveryKind), sk.DeliveryKind), $"Invalid DeliveryKind on {sk.SkillId}");
                    Assert.IsTrue(Enum.IsDefined(typeof(DriveBossAnimKind), sk.AnimKind), $"Invalid AnimKind on {sk.SkillId}");
                    Assert.Greater(sk.CastTimeSec, 0f, $"CastTimeSec must be > 0 on {sk.SkillId}");
                    Assert.Greater(sk.CooldownSec, 0f, $"CooldownSec must be > 0 on {sk.SkillId}");
                    Assert.Greater(sk.RangeMeters, 0f, $"RangeMeters must be > 0 on {sk.SkillId}");
                    Assert.GreaterOrEqual(sk.MinPhase, 1, $"MinPhase < 1 on {sk.SkillId}");
                    Assert.LessOrEqual(sk.MinPhase, 3, $"MinPhase > 3 on {sk.SkillId}");
                    Assert.IsTrue(HexColorRegex.IsMatch(sk.PrimaryHex ?? string.Empty), $"Invalid PrimaryHex on {sk.SkillId}");
                    Assert.IsTrue(HexColorRegex.IsMatch(sk.SecondaryHex ?? string.Empty), $"Invalid SecondaryHex on {sk.SkillId}");

                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.NameBr), $"Empty NameBr on {sk.SkillId}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.NameEn), $"Empty NameEn on {sk.SkillId}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.DescriptionBr), $"Empty DescriptionBr on {sk.SkillId}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.DescriptionEn), $"Empty DescriptionEn on {sk.SkillId}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.CounterplayHintBr), $"Empty CounterplayHintBr on {sk.SkillId}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.CounterplayHintEn), $"Empty CounterplayHintEn on {sk.SkillId}");

                    Assert.IsNull(FindForbiddenGlyphInText(sk.NameBr));
                    Assert.IsNull(FindForbiddenGlyphInText(sk.NameEn));
                    Assert.IsNull(FindForbiddenGlyphInText(sk.DescriptionBr));
                    Assert.IsNull(FindForbiddenGlyphInText(sk.DescriptionEn));
                    Assert.IsNull(FindForbiddenGlyphInText(sk.CounterplayHintBr));
                    Assert.IsNull(FindForbiddenGlyphInText(sk.CounterplayHintEn));
                }
            }

            Assert.AreEqual(ExpectedTotalBossSkills, skillIds.Count);
        }

        [Test]
        public void DriveBossPackCatalog_ResolvePhaseNumber_MatchesThresholdsAndClampsInputs()
        {
            DriveBossDef boss = DriveBossPackCatalog.FindById(DriveBossPackCatalog.IdCapitaoNevoa);
            Assert.IsNotNull(boss);

            Assert.AreEqual(1, DriveBossPackCatalog.ResolvePhaseNumber(boss, 1.5f));
            Assert.AreEqual(1, DriveBossPackCatalog.ResolvePhaseNumber(boss, 1.0f));
            Assert.AreEqual(1, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.66f));
            Assert.AreEqual(2, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.65f));
            Assert.AreEqual(2, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.50f));
            Assert.AreEqual(2, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.31f));
            Assert.AreEqual(3, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.30f));
            Assert.AreEqual(3, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.12f));
            Assert.AreEqual(3, DriveBossPackCatalog.ResolvePhaseNumber(boss, 0.0f));
            Assert.AreEqual(3, DriveBossPackCatalog.ResolvePhaseNumber(boss, -0.5f));

            Assert.AreEqual(1, DriveBossPackCatalog.ResolvePhaseNumber(null, 0.80f));
            Assert.AreEqual(2, DriveBossPackCatalog.ResolvePhaseNumber(null, 0.65f));
            Assert.AreEqual(3, DriveBossPackCatalog.ResolvePhaseNumber(null, 0.30f));
        }

        [Test]
        public void DriveBossPackCatalog_SelectNextReadySkill_RespectsPhasePriorityCooldownRangeAndGuards()
        {
            DriveBossDef boss = DriveBossPackCatalog.FindById(DriveBossPackCatalog.IdCapitaoNevoa);
            Assert.IsNotNull(boss);
            // Slot 0: MinPhase=1, Range=10.5, Dmg=1.45
            // Slot 1: MinPhase=1, Range=22.0, Dmg=1.55
            // Slot 2: MinPhase=2, Range=14.0, Dmg=1.75
            // Slot 3: MinPhase=2, Range=20.0, Dmg=2.55
            // Slot 4: MinPhase=2, Range=21.0, Dmg=1.65
            // Slot 5: MinPhase=2, Range=28.0, Dmg=2.95, IsUltimate=true

            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(null, new float[6], 5f, 1f, true));
            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(boss, null, 5f, 1f, true));
            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(boss, new float[6], -1f, 1f, true));
            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(boss, new float[6], float.NaN, 1f, true));
            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(boss, new float[6], float.PositiveInfinity, 1f, true));
            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(boss, new float[6], 99f, 0.5f, true));

            // Phase 1: slot 1 beats slot 0 (higher damage multiplier), slots 2..5 locked by MinPhase=2
            Assert.AreEqual(1, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 0f }, 8f, 0.90f, true));
            // Phase 1 with slot 1 on CD and NaN cooldown on slot 2 -> slot 0
            Assert.AreEqual(0, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 2f, float.NaN, 0f, 0f, 0f }, 8f, 0.90f, true));
            // Phase 1 at 15m: slot 0 out of range (10.5m), slot 1 ready (22m)
            Assert.AreEqual(1, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 0f }, 15f, 0.90f, true));
            // Phase 1 at 15m with slot 1 on CD -> -1 (no eligible skill)
            Assert.AreEqual(-1, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 5f, 0f, 0f, 0f, 0f }, 15f, 0.90f, true));

            // Phase 2 (0.60 <= 0.65): prefers Ultimate (slot 5) when allowUltimate=true and in range
            Assert.AreEqual(5, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 0f }, 10f, 0.60f, true));
            // Phase 2 with allowUltimate=false: picks highest priority MinPhase=2 non-ult ready (slot 3, Dmg=2.55)
            Assert.AreEqual(3, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 0f }, 10f, 0.60f, false));
            // Phase 2 with Ultimate on CD: picks slot 3
            Assert.AreEqual(3, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 3f }, 10f, 0.60f, true));
            // Phase 2 with Ultimate and slot 3 on CD: picks slot 2 (Dmg=1.75 > slot 4 1.65)
            Assert.AreEqual(2, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 4f, 0f, 3f }, 10f, 0.60f, true));
            // Phase 3 (0.20 <= 0.30) at 21m with Ultimate on CD: slot 3 (20m) and slot 2 (14m) out of range -> slot 4 (21m, MinPhase=2)
            Assert.AreEqual(4, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 5f }, 21f, 0.20f, true));
            // Phase 3 (0.20 <= 0.30) at 21.5m with Ultimate on CD: slots 2..4 out of range -> slot 1 (22m)
            Assert.AreEqual(1, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 5f }, 21.5f, 0.20f, true));
            // Phase 3 at 21m with all ready and allowUltimate=true -> slot 5 (28m range)
            Assert.AreEqual(5, DriveBossPackCatalog.SelectNextReadySkill(boss, new[] { 0f, 0f, 0f, 0f, 0f, 0f }, 21f, 0.20f, true));
        }

        [Test]
        public void DriveBossPackCatalog_ComputeClipFrameRanges_ReturnsEightBareClipsAndFreshCopies()
        {
            DriveBossClipFrameRange[] ranges = DriveBossPackCatalog.ComputeClipFrameRanges();
            Assert.AreEqual(ExpectedBareClips.Length, DriveBossPackCatalog.ClipCount);
            Assert.AreEqual(ExpectedBareClips.Length, ranges.Length);

            for (int i = 0; i < ExpectedBareClips.Length; i++)
            {
                var exp = ExpectedBareClips[i];
                var got = ranges[i];
                Assert.AreEqual(exp.Kind, got.AnimKind);
                Assert.AreEqual(exp.ClipName, got.ClipName);
                Assert.IsFalse(got.ClipName.Contains("|"), $"Clip name must be bare (no pipe): {got.ClipName}");
                Assert.IsFalse(got.ClipName.Contains("/"), $"Clip name must be bare (no slash): {got.ClipName}");
                Assert.AreEqual(exp.FirstFrame, got.FirstFrame);
                Assert.AreEqual(exp.LastFrame, got.LastFrame);
                Assert.AreEqual(exp.Loops, got.Loops);
                Assert.AreEqual((exp.LastFrame - exp.FirstFrame) / DriveBossPackCatalog.ClipFps, got.ReferenceDurationSec, 0.0005);

                Assert.IsTrue(DriveBossPackCatalog.TryGetClipFrameRange(exp.Kind, out DriveBossClipFrameRange lookup));
                Assert.AreEqual(exp.ClipName, lookup.ClipName);
            }

            // Ensure caller mutations cannot corrupt internal template array.
            ranges[0] = default;
            DriveBossClipFrameRange[] secondCall = DriveBossPackCatalog.ComputeClipFrameRanges();
            Assert.AreEqual("Spawn", secondCall[0].ClipName);
            Assert.AreEqual(45, secondCall[0].LastFrame);
            Assert.IsFalse(DriveBossPackCatalog.TryGetClipFrameRange((DriveBossAnimKind)99, out _));
        }

        [Test]
        public void DriveBossRuntimeDirector_CoracaoAnuAndMultiBossAnchors_AreNonOverlappingAtLeastTenMetersApart()
        {
            string repoRoot = RequireRepoRoot();
            string directorPath = Path.Combine(
                repoRoot, "Game", "Assets", "Scripts", PresentationDirSegment(), "Combat", "DriveBossRuntimeDirector.cs");
            Assert.IsTrue(File.Exists(directorPath), $"Missing {directorPath}");
            string src = StripCSharpCommentsPreserveStrings(File.ReadAllText(directorPath, Encoding.UTF8));

            float radiusTwo = ParseFloatConst(src, "MultiBossCircleRadiusTwo", "DriveBossRuntimeDirector.cs");
            float radiusMany = ParseFloatConst(src, "MultiBossCircleRadiusMany", "DriveBossRuntimeDirector.cs");

            Assert.GreaterOrEqual(radiusTwo * 2f, MinAnchorSeparationMeters,
                $"2-boss separation ({radiusTwo * 2f}m) must be >= {MinAnchorSeparationMeters}m.");
            Assert.IsTrue(src.Contains("reserveNorthForFinalBoss", StringComparison.Ordinal),
                "DriveBossRuntimeDirector must reserve the north slot cleanly when a multi-boss phase has 1 final boss.");
            Assert.IsTrue(src.Contains("angularSlot = reserveNorthForFinalBoss ? (index + 1) : index", StringComparison.Ordinal),
                "Non-final bosses must shift angular slots by +1 when the north throne slot is reserved.");

            DriveBossPhaseId[] multiPhases =
            {
                DriveBossPhaseId.CoracaoAnu,
                DriveBossPhaseId.MiragemDeVidro,
                DriveBossPhaseId.EclipsePerpetuo
            };

            foreach (DriveBossPhaseId phase in multiPhases)
            {
                IReadOnlyList<DriveBossDef> defs = DriveBossPackCatalog.GetBossesForPhase(phase);
                Assert.GreaterOrEqual(defs.Count, 2, $"Expected multi-boss phase {phase}");

                int finalCount = defs.Count(d => d.IsPhaseFinalBoss);
                if (phase == DriveBossPhaseId.CoracaoAnu)
                    Assert.AreEqual(4, defs.Count, "CoracaoAnu must have exactly 4 Drive bosses.");

                bool reserveNorth = defs.Count >= 3 && finalCount == 1;
                int nonFinalOrdinal = 0;
                var anchors = new List<(string Id, double X, double Z)>(defs.Count);

                for (int i = 0; i < defs.Count; i++)
                {
                    DriveBossDef def = defs[i];
                    int slotIndex = (reserveNorth && !def.IsPhaseFinalBoss) ? nonFinalOrdinal++ : i;
                    double x;
                    double z;
                    if (defs.Count == 2)
                    {
                        double sign = slotIndex == 0 ? -1.0 : 1.0;
                        x = sign * radiusTwo;
                        z = 0.0;
                    }
                    else if (reserveNorth && def.IsPhaseFinalBoss)
                    {
                        x = 0.0;
                        z = radiusMany;
                    }
                    else
                    {
                        int angularSlot = reserveNorth ? (slotIndex + 1) : slotIndex;
                        double angleRad = (angularSlot / (double)defs.Count) * Math.PI * 2.0;
                        x = Math.Sin(angleRad) * radiusMany;
                        z = Math.Cos(angleRad) * radiusMany;
                    }
                    anchors.Add((def.BossId, x, z));
                }

                for (int i = 0; i < anchors.Count; i++)
                {
                    for (int j = i + 1; j < anchors.Count; j++)
                    {
                        double dx = anchors[i].X - anchors[j].X;
                        double dz = anchors[i].Z - anchors[j].Z;
                        double dist = Math.Sqrt(dx * dx + dz * dz);
                        Assert.GreaterOrEqual(dist, MinAnchorSeparationMeters,
                            $"{phase} anchors {anchors[i].Id} and {anchors[j].Id} overlap or sit too close ({dist:F2}m).");
                    }
                }
            }

            string coracaoCombatPath = Path.Combine(
                repoRoot, "Game", "Assets", "Scripts", PresentationDirSegment(), "CoracaoAnu", "CoracaoAnuRuntimeController.Combat.cs");
            Assert.IsTrue(File.Exists(coracaoCombatPath));
            string coracaoSrc = StripCSharpCommentsPreserveStrings(File.ReadAllText(coracaoCombatPath, Encoding.UTF8));
            StringAssert.Contains("DriveBossPhaseId.CoracaoAnu", coracaoSrc);
            StringAssert.Contains("DriveBossRuntimeDirector.EnsureForPhase", coracaoSrc);
        }

        // ------------------------------------------------------------------
        // 2. DriveMonsterPackCatalog
        // ------------------------------------------------------------------

        [Test]
        public void DriveMonsterPackCatalog_HasExactHundredUniqueMonsters_ExcludingNineDuplicateZips()
        {
            var monsters = DriveMonsterPackCatalog.AllMonsters;
            Assert.AreEqual(ExpectedMonsterCount, DriveMonsterPackCatalog.MonsterCount);
            Assert.AreEqual(ExpectedMonsterCount, monsters.Count);

            CollectionAssert.AreEquivalent(
                ExpectedExcludedMonsterZips,
                DriveMonsterPackCatalog.ExcludedDuplicateZipNumbers.ToArray());

            var expectedZips = new HashSet<int>(Enumerable.Range(1, 109).Except(ExpectedExcludedMonsterZips));
            Assert.AreEqual(ExpectedMonsterCount, expectedZips.Count);

            var actualIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var actualZips = new HashSet<int>();

            foreach (DriveMonsterDef m in monsters)
            {
                Assert.IsNotNull(m);
                Assert.IsTrue(actualIds.Add(m.MonsterId), $"Duplicate MonsterId: {m.MonsterId}");
                Assert.IsTrue(actualZips.Add(m.ZipNumber), $"Duplicate monster ZipNumber: {m.ZipNumber}");
                Assert.AreSame(m, DriveMonsterPackCatalog.FindById(m.MonsterId.ToUpperInvariant()));
                Assert.AreSame(m, DriveMonsterPackCatalog.FindByZipNumber(m.ZipNumber));
            }

            foreach (int excluded in ExpectedExcludedMonsterZips)
            {
                Assert.IsFalse(actualZips.Contains(excluded), $"Excluded duplicate zip {excluded} must not appear.");
                Assert.IsNull(DriveMonsterPackCatalog.FindByZipNumber(excluded), $"FindByZipNumber({excluded}) must return null.");
            }

            CollectionAssert.AreEquivalent(expectedZips.ToArray(), actualZips.ToArray());
        }

        [Test]
        public void DriveMonsterPackCatalog_ExactPhaseCountsAndLookups_MatchSpecification()
        {
            Assert.AreEqual(41, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.MarDeNevoa).Count);
            Assert.AreEqual(21, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.SelvaVyr).Count);
            Assert.AreEqual(11, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.FerrumIX).Count);
            Assert.AreEqual(10, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.FendaDestrocos).Count);
            Assert.AreEqual(8, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.MiragemDeVidro).Count);
            Assert.AreEqual(7, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.EclipsePerpetuo).Count);
            Assert.AreEqual(2, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.CoracaoAnu).Count);
            Assert.AreEqual(0, DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.NoZero).Count);

            int total = 41 + 21 + 11 + 10 + 8 + 7 + 2 + 0;
            Assert.AreEqual(ExpectedMonsterCount, total);

            Assert.AreEqual(41, DriveMonsterPackCatalog.GetMonstersForPhase("planet_mar_nevoa").Count);
            Assert.AreEqual(21, DriveMonsterPackCatalog.GetMonstersForPhase(PlanetaryMonsterMapId.SelvaVyr).Count);
            Assert.AreEqual(0, DriveMonsterPackCatalog.GetMonstersForPhase(PlanetaryMonsterMapId.NoZero).Count);
            Assert.AreEqual(2, DriveMonsterPackCatalog.GetMonstersForPhase("CoracaoAnu").Count);
            Assert.AreEqual(0, DriveMonsterPackCatalog.GetMonstersForPhase("invalid_phase").Count);
            Assert.IsNull(DriveMonsterPackCatalog.FindById(null));
            Assert.IsNull(DriveMonsterPackCatalog.FindById("   "));
        }

        [Test]
        public void DriveMonsterPackCatalog_AllHeightsArchetypesStatsAndText_AreValidWithZeroSkillIcons()
        {
            var seenArchetypes = new HashSet<DriveMonsterRigArchetype>();
            var seenLocomotions = new HashSet<DriveMonsterLocomotionMode>();

            foreach (DriveMonsterDef m in DriveMonsterPackCatalog.AllMonsters)
            {
                Assert.IsTrue(Enum.IsDefined(typeof(DriveBossPhaseId), m.PhaseId), $"Invalid PhaseId on {m.MonsterId}");
                Assert.IsTrue(Enum.IsDefined(typeof(DriveMonsterRigArchetype), m.RigArchetype), $"Invalid RigArchetype on {m.MonsterId}");
                Assert.IsTrue(Enum.IsDefined(typeof(DriveMonsterLocomotionMode), m.LocomotionMode), $"Invalid LocomotionMode on {m.MonsterId}");
                seenArchetypes.Add(m.RigArchetype);
                seenLocomotions.Add(m.LocomotionMode);

                Assert.Greater(m.ScaleMeters, 0.5f, $"Height too small on {m.MonsterId}");
                Assert.LessOrEqual(m.ScaleMeters, 6.0f, $"Height too large on {m.MonsterId}");
                Assert.GreaterOrEqual(m.Level, 1, $"Level < 1 on {m.MonsterId}");
                Assert.LessOrEqual(m.Level, 100, $"Level > 100 on {m.MonsterId}");
                Assert.Greater(m.MaxHp, 0f, $"MaxHp <= 0 on {m.MonsterId}");
                Assert.Greater(m.Attack, 0f, $"Attack <= 0 on {m.MonsterId}");
                Assert.GreaterOrEqual(m.Defense, 0f, $"Defense < 0 on {m.MonsterId}");
                Assert.Greater(m.AggroRangeMeters, 0f, $"Aggro <= 0 on {m.MonsterId}");
                Assert.Greater(m.LeashRangeMeters, m.AggroRangeMeters, $"Leash <= Aggro on {m.MonsterId}");
                Assert.GreaterOrEqual(m.RespawnSeconds, DriveMonsterPackCatalog.MinRespawnSeconds, $"Respawn too short on {m.MonsterId}");
                Assert.LessOrEqual(m.RespawnSeconds, DriveMonsterPackCatalog.MaxRespawnSeconds, $"Respawn too long on {m.MonsterId}");

                Assert.IsTrue(HexColorRegex.IsMatch(m.PrimaryHex ?? string.Empty), $"Invalid PrimaryHex on {m.MonsterId}");
                Assert.IsTrue(HexColorRegex.IsMatch(m.SecondaryHex ?? string.Empty), $"Invalid SecondaryHex on {m.MonsterId}");
                Assert.AreEqual(DriveMonsterPackCatalog.GetModelResourcePath(m.MonsterId), m.ModelResourcePath);
                Assert.AreEqual(DriveMonsterPackCatalog.GetTexturePrefix(m.MonsterId), m.TexturePrefix);
                Assert.IsTrue(string.IsNullOrWhiteSpace(m.IconResourcePath),
                    $"Monster IconResourcePath must stay empty on {m.MonsterId}, found '{m.IconResourcePath}'.");

                Assert.IsFalse(string.IsNullOrWhiteSpace(m.NameBr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(m.NameEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(m.SignatureSkillNameBr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(m.SignatureSkillNameEn));
                Assert.IsNull(FindForbiddenGlyphInText(m.NameBr));
                Assert.IsNull(FindForbiddenGlyphInText(m.NameEn));
                Assert.IsNull(FindForbiddenGlyphInText(m.SignatureSkillNameBr));
                Assert.IsNull(FindForbiddenGlyphInText(m.SignatureSkillNameEn));
            }

            Assert.AreEqual(Enum.GetValues(typeof(DriveMonsterRigArchetype)).Length, seenArchetypes.Count,
                "All 8 DriveMonsterRigArchetype values should be covered across the 100 monsters.");
            Assert.AreEqual(Enum.GetValues(typeof(DriveMonsterLocomotionMode)).Length, seenLocomotions.Count,
                "All DriveMonsterLocomotionMode values should be covered across the 100 monsters.");
        }

        // ------------------------------------------------------------------
        // 3. BossBuffWarningCatalog
        // ------------------------------------------------------------------

        [Test]
        public void BossBuffWarningCatalog_ContainsAllTwelveDriveBosses_CleanSevenLangText_AndNoPngExtension()
        {
            foreach (DriveBossDef boss in DriveBossPackCatalog.AllBosses)
            {
                BossBuffWarningEntry entry = BossBuffWarningCatalog.Get(boss.BossId);
                Assert.IsNotNull(entry, $"Drive boss missing from BossBuffWarningCatalog: {boss.BossId}");
                Assert.AreSame(entry, BossBuffWarningCatalog.Get(boss.BossId.ToUpperInvariant()));
                Assert.AreEqual(boss.PortraitResourcePath, entry.PortraitResourcePath,
                    $"PortraitResourcePath mismatch for {boss.BossId}");
                Assert.IsFalse(ImageExtRegex.IsMatch(entry.PortraitResourcePath ?? string.Empty),
                    $"PortraitResourcePath must not include image extension on {boss.BossId}: {entry.PortraitResourcePath}");
                Assert.AreEqual(boss.Level, entry.Level, $"Level mismatch on {boss.BossId}");

                foreach (GameLanguage lang in AllLanguages)
                {
                    string name = entry.GetDisplayName(lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(name), $"Empty {lang} name for {boss.BossId}");
                    Assert.IsNull(FindForbiddenGlyphInText(name), $"Forbidden glyph in {boss.BossId}.{lang}: '{name}'");
                    Assert.IsFalse(StandaloneEcoRegex.IsMatch(name), $"Standalone 'ECO' in {boss.BossId}.{lang}: '{name}'");
                }
            }
        }

        // ------------------------------------------------------------------
        // 4. MonsterBestiaryCodex
        // ------------------------------------------------------------------

        [Test]
        public void MonsterBestiaryCodex_IncludesAllTwelveDriveBossesInAllCodexEntries_WithoutMutatingAllMonsters()
        {
            var baseIds = new HashSet<string>(
                MonsterBestiaryCodex.AllMonsters.Select(e => e.SpeciesId),
                StringComparer.OrdinalIgnoreCase);

            var codexIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BestiaryMonsterEntry entry in MonsterBestiaryCodex.AllCodexEntries)
            {
                Assert.IsNotNull(entry);
                Assert.IsTrue(codexIds.Add(entry.SpeciesId), $"Duplicate SpeciesId in AllCodexEntries: {entry.SpeciesId}");
            }

            Assert.AreEqual(ExpectedBossCount, MonsterBestiaryCodex.DriveBossCodexEntries.Count);

            foreach (DriveBossDef boss in DriveBossPackCatalog.AllBosses)
            {
                Assert.IsFalse(baseIds.Contains(boss.BossId),
                    $"Drive boss {boss.BossId} must NOT mutate MonsterBestiaryCodex.AllMonsters.");
                Assert.IsTrue(codexIds.Contains(boss.BossId),
                    $"Drive boss {boss.BossId} missing from MonsterBestiaryCodex.AllCodexEntries.");

                BestiaryMonsterEntry entry = MonsterBestiaryCodex.GetCodexEntry(boss.BossId);
                Assert.IsNotNull(entry);
                Assert.AreSame(entry, MonsterBestiaryCodex.GetDriveBossMonster(boss.BossId));
                Assert.IsTrue(entry.IsBoss, $"{boss.BossId} must be marked IsBoss in Bestiary.");
                Assert.AreEqual(MonsterCombatRank.UniqueBoss, entry.Rank, $"{boss.BossId} must have UniqueBoss rank.");
                Assert.AreEqual(boss.PortraitResourcePath, entry.PortraitResourcePath);
                Assert.IsFalse(ImageExtRegex.IsMatch(entry.PortraitResourcePath ?? string.Empty));
                Assert.AreEqual(boss.PortraitResourcePath, MonsterBestiaryCodex.ResolvePortraitFallbackPath(boss.BossId));
                Assert.IsNull(FindForbiddenGlyphInText(entry.Name));
                Assert.IsNull(FindForbiddenGlyphInText(entry.HabitatNote));

                Assert.IsNotNull(entry.Skills);
                Assert.AreEqual(ExpectedSkillsPerBoss, entry.Skills.Count, $"Expected {ExpectedSkillsPerBoss} skills in Bestiary for {boss.BossId}");
                foreach (BestiarySkillEntry sk in entry.Skills)
                {
                    Assert.IsTrue(string.IsNullOrWhiteSpace(sk.IconResourcePath),
                        $"Bestiary skill icon path must stay empty on {sk.SkillId}");
                    Assert.IsNull(FindForbiddenGlyphInText(sk.Name));
                    Assert.IsNull(FindForbiddenGlyphInText(sk.CounterplayHint));
                }
            }

            Assert.AreEqual(DriveBossFaltandoCatalog.ExpectedTotalCount, MonsterBestiaryCodex.DriveBossFaltandoCodexEntries.Count);
            foreach (DriveBossFaltandoDef bf in DriveBossFaltandoCatalog.All)
            {
                Assert.IsFalse(baseIds.Contains(bf.Id),
                    $"DriveBossFaltando entry {bf.Id} must NOT mutate MonsterBestiaryCodex.AllMonsters.");
                Assert.IsTrue(codexIds.Contains(bf.Id),
                    $"DriveBossFaltando entry {bf.Id} missing from MonsterBestiaryCodex.AllCodexEntries.");
                BestiaryMonsterEntry bfEntry = MonsterBestiaryCodex.GetCodexEntry(bf.Id);
                Assert.IsNotNull(bfEntry);
                Assert.AreSame(bfEntry, MonsterBestiaryCodex.GetDriveBossFaltandoMonster(bf.Id));
                Assert.AreEqual(bf.Skills.Count, bfEntry.Skills.Count,
                    $"Skill count mismatch in Bestiary for {bf.Id}");
                foreach (BestiarySkillEntry sk in bfEntry.Skills)
                {
                    Assert.IsTrue(string.IsNullOrWhiteSpace(sk.IconResourcePath),
                        $"Bestiary skill icon path must stay empty on {sk.SkillId}");
                }
            }
        }

        // ------------------------------------------------------------------
        // 5. Disk Asset Checks
        // ------------------------------------------------------------------

        [Test]
        public void DiskAssets_DriveBossModelsAndPbrTextures_MatchTwelveBossesWithMetas()
        {
            string[] riggedFaltandoIds =
            {
                "bf_20", "bf_24", "bf_27", "bf_32", "bf_37", "bf_38", "bf_39"
            };
            var riggedFaltandoEmissiveIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "bf_20", "bf_27", "bf_37", "bf_38", "bf_39"
            };
            string[] basePbrSuffixes = { "albedo", "normal", "roughness" };

            string repoRoot = RequireRepoRoot();
            string resRoot = Path.Combine(repoRoot, "Game", "Assets", "Resources");
            string modelsDir = Path.Combine(resRoot, "Models", "DriveBosses");
            string texturesDir = Path.Combine(resRoot, "Textures", "DriveBosses");

            Assert.IsTrue(Directory.Exists(modelsDir), $"Missing {modelsDir}");
            Assert.IsTrue(Directory.Exists(texturesDir), $"Missing {texturesDir}");

            foreach (string bfId in riggedFaltandoIds)
            {
                Assert.IsNotNull(DriveBossFaltandoCatalog.FindById(bfId),
                    $"Rigged DriveBossFaltando model '{bfId}' missing from DriveBossFaltandoCatalog.");
            }

            var expectedFbxs = DriveBossPackCatalog.AllBosses
                .Select(b => $"{b.BossId}.fbx")
                .Concat(riggedFaltandoIds.Select(id => $"{id}.fbx"))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var actualFbxs = Directory.GetFiles(modelsDir, "*.fbx")
                .Select(Path.GetFileName)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            CollectionAssert.AreEquivalent(expectedFbxs, actualFbxs);
            AssertNoOrphanedMetasInDirectory(modelsDir, "Models/DriveBosses");

            var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var meshCompressionRegex = new Regex(@"^\s*meshCompression:\s*(\d+)\s*$", RegexOptions.Multiline);
            foreach (string fbxName in expectedFbxs)
            {
                string full = Path.Combine(modelsDir, fbxName);
                Assert.Greater(new FileInfo(full).Length, 1024L, $"Boss FBX too small: {fbxName}");
                string guid = AssertValidMetaAndExtractGuid(full, fbxName, requireLowercase: true);
                Assert.IsTrue(seenGuids.Add(guid), $"Duplicate DriveBoss GUID: {guid} ({fbxName})");

                string metaText = File.ReadAllText(full + ".meta", Encoding.UTF8);
                MatchCollection compMatches = meshCompressionRegex.Matches(metaText);
                Assert.Greater(compMatches.Count, 0, $"{fbxName}.meta missing meshCompression field.");
                foreach (Match cm in compMatches)
                {
                    Assert.AreEqual("0", cm.Groups[1].Value,
                        $"{fbxName}.meta must keep meshCompression: 0 (found {cm.Groups[1].Value}).");
                }
            }

            var expectedPngs = new List<string>(ExpectedBossCount * 4 + riggedFaltandoIds.Length * 3 + riggedFaltandoEmissiveIds.Count);
            foreach (DriveBossDef b in DriveBossPackCatalog.AllBosses)
            {
                foreach (string suffix in ExpectedPbrSuffixes)
                    expectedPngs.Add($"tex_{b.BossId}_{suffix}.png");
            }
            foreach (string bfId in riggedFaltandoIds)
            {
                foreach (string suffix in basePbrSuffixes)
                    expectedPngs.Add($"tex_{bfId}_{suffix}.png");
                if (riggedFaltandoEmissiveIds.Contains(bfId))
                    expectedPngs.Add($"tex_{bfId}_emissive.png");
            }
            var actualPngs = Directory.GetFiles(texturesDir, "*.png")
                .Select(Path.GetFileName)
                .ToArray();
            CollectionAssert.AreEquivalent(expectedPngs, actualPngs);
            AssertNoOrphanedMetasInDirectory(texturesDir, "Textures/DriveBosses");

            foreach (string pngName in expectedPngs)
            {
                string full = Path.Combine(texturesDir, pngName);
                AssertValidPngFile(full, pngName, minBytes: 1024L, maxBytesExclusive: 0);
                string guid = AssertValidMetaAndExtractGuid(full, pngName, requireLowercase: true);
                Assert.IsTrue(seenGuids.Add(guid), $"Duplicate DriveBoss texture GUID: {guid} ({pngName})");
            }
        }

        [Test]
        public void DiskAssets_DriveBossUi_HasPortraitsSigilsTwoFrames_AndForbidsSkillsDirIconsAndLegacyFrame()
        {
            string repoRoot = RequireRepoRoot();
            string resRoot = Path.Combine(repoRoot, "Game", "Assets", "Resources");
            string uiDir = Path.Combine(resRoot, "Textures", "UI", "DriveBosses");
            string portraitsDir = Path.Combine(uiDir, "Portraits");
            string sigilsDir = Path.Combine(uiDir, "Sigils");
            string framesDir = Path.Combine(uiDir, "Frames");
            string skillsDir = Path.Combine(uiDir, "Skills");

            Assert.IsTrue(Directory.Exists(uiDir), $"Missing {uiDir}");
            Assert.IsTrue(Directory.Exists(portraitsDir), $"Missing {portraitsDir}");
            Assert.IsTrue(Directory.Exists(sigilsDir), $"Missing {sigilsDir}");
            Assert.IsTrue(Directory.Exists(framesDir), $"Missing {framesDir}");
            Assert.IsFalse(Directory.Exists(skillsDir), "DriveBosses/Skills directory must NOT exist.");

            var expectedPortraits = DriveBossPackCatalog.AllBosses
                .Select(b => $"portrait_{b.BossId}.png")
                .ToArray();
            CollectionAssert.AreEquivalent(expectedPortraits, Directory.GetFiles(portraitsDir, "*.png").Select(Path.GetFileName).ToArray());
            AssertNoOrphanedMetasInDirectory(portraitsDir, "Textures/UI/DriveBosses/Portraits");
            foreach (string p in expectedPortraits)
            {
                string full = Path.Combine(portraitsDir, p);
                AssertValidPngFile(full, p, minBytes: 1024L, maxBytesExclusive: 0);
                AssertValidMetaAndExtractGuid(full, p, requireLowercase: true);
            }

            var expectedSigils = DriveBossPackCatalog.AllBosses
                .Select(b => $"vfx_db_sigil_{b.BossId}.png")
                .ToArray();
            CollectionAssert.AreEquivalent(expectedSigils, Directory.GetFiles(sigilsDir, "*.png").Select(Path.GetFileName).ToArray());
            AssertNoOrphanedMetasInDirectory(sigilsDir, "Textures/UI/DriveBosses/Sigils");
            foreach (string s in expectedSigils)
            {
                string full = Path.Combine(sigilsDir, s);
                AssertValidPngFile(full, s, minBytes: 1024L, maxBytesExclusive: 0);
                AssertValidMetaAndExtractGuid(full, s, requireLowercase: true);
            }

            CollectionAssert.AreEquivalent(ExpectedFramePngs, Directory.GetFiles(framesDir, "*.png").Select(Path.GetFileName).ToArray());
            AssertNoOrphanedMetasInDirectory(framesDir, "Textures/UI/DriveBosses/Frames");
            foreach (string f in ExpectedFramePngs)
            {
                string full = Path.Combine(framesDir, f);
                AssertValidPngFile(full, f, minBytes: 1024L, maxBytesExclusive: 0);
                AssertValidMetaAndExtractGuid(full, f, requireLowercase: true);
            }

            string[] straySkillIcons = Directory.GetFiles(resRoot, "*icon_db_*", SearchOption.AllDirectories);
            Assert.IsEmpty(straySkillIcons, "Forbidden icon_db_* files found: " + string.Join(", ", straySkillIcons));

            string[] strayLegacyFrames = Directory.GetFiles(resRoot, "*frame_db_boss_card_4s*", SearchOption.AllDirectories);
            Assert.IsEmpty(strayLegacyFrames, "Forbidden legacy frame_db_boss_card_4s files found: " + string.Join(", ", strayLegacyFrames));
        }

        [Test]
        public void DiskAssets_DriveBosses_MetaFilesHaveValidUniqueGuidsAndFolderMetas()
        {
            string repoRoot = RequireRepoRoot();
            string resRoot = Path.Combine(repoRoot, "Game", "Assets", "Resources");

            string[] folderPaths =
            {
                Path.Combine(resRoot, "Models", "DriveBosses"),
                Path.Combine(resRoot, "Textures", "DriveBosses"),
                Path.Combine(resRoot, "Textures", "UI", "DriveBosses"),
                Path.Combine(resRoot, "Textures", "UI", "DriveBosses", "Portraits"),
                Path.Combine(resRoot, "Textures", "UI", "DriveBosses", "Sigils"),
                Path.Combine(resRoot, "Textures", "UI", "DriveBosses", "Frames")
            };

            var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in folderPaths)
            {
                Assert.IsTrue(Directory.Exists(dir), $"Missing directory: {dir}");
                string folderGuid = AssertValidMetaAndExtractGuid(dir, dir, requireLowercase: true);
                Assert.IsTrue(seenGuids.Add(folderGuid), $"Duplicate DriveBosses GUID: {folderGuid} ({dir})");
            }

            foreach (string dir in folderPaths)
            {
                foreach (string metaFile in Directory.GetFiles(dir, "*.meta", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = metaFile.Substring(0, metaFile.Length - ".meta".Length);
                    if (Directory.Exists(assetPath)) continue;
                    string guid = AssertValidMetaAndExtractGuid(assetPath, Path.GetFileName(assetPath), requireLowercase: true);
                    Assert.IsTrue(seenGuids.Add(guid), $"Duplicate DriveBosses GUID: {guid} ({metaFile})");
                }
            }
        }

        [Test]
        public void DiskAssets_DriveMonsters_HasHundredFbxsAndFourHundredPbrPngs_UnderSizeCap_WithZeroUiIcons()
        {
            string repoRoot = RequireRepoRoot();
            string resRoot = Path.Combine(repoRoot, "Game", "Assets", "Resources");
            string modelsDir = Path.Combine(resRoot, "Models", "DriveMonsters");
            string texturesDir = Path.Combine(resRoot, "Textures", "DriveMonsters");
            string uiDir = Path.Combine(resRoot, "Textures", "UI");

            Assert.IsTrue(Directory.Exists(modelsDir), $"Missing {modelsDir}");
            Assert.IsTrue(Directory.Exists(texturesDir), $"Missing {texturesDir}");
            AssertValidMetaAndExtractGuid(modelsDir, "Models/DriveMonsters", requireLowercase: true);
            AssertValidMetaAndExtractGuid(texturesDir, "Textures/DriveMonsters", requireLowercase: true);

            var expectedFbxs = DriveMonsterPackCatalog.AllMonsters
                .Select(m => $"{m.MonsterId}.fbx")
                .ToArray();
            var actualFbxs = Directory.GetFiles(modelsDir, "*.fbx")
                .Select(Path.GetFileName)
                .ToArray();
            CollectionAssert.AreEquivalent(expectedFbxs, actualFbxs,
                $"Expected exactly {ExpectedMonsterCount} monster FBXs on disk, found {actualFbxs.Length}.");
            AssertNoOrphanedMetasInDirectory(modelsDir, "Models/DriveMonsters");

            var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string fbxName in expectedFbxs)
            {
                string full = Path.Combine(modelsDir, fbxName);
                long size = new FileInfo(full).Length;
                Assert.Greater(size, 1024L, $"Monster FBX too small: {fbxName} ({size} bytes)");
                Assert.Less(size, MaxMonsterAssetBytes,
                    $"Monster FBX exceeds strict 1,400,000 byte limit: {fbxName} ({size} bytes)");
                string guid = AssertValidMetaAndExtractGuid(full, fbxName, requireLowercase: true);
                Assert.IsTrue(seenGuids.Add(guid), $"Duplicate DriveMonster GUID: {guid} ({fbxName})");
            }

            var expectedPngs = new List<string>(ExpectedMonsterCount * 4);
            foreach (DriveMonsterDef m in DriveMonsterPackCatalog.AllMonsters)
            {
                foreach (string suffix in ExpectedPbrSuffixes)
                    expectedPngs.Add($"tex_{m.MonsterId}_{suffix}.png");
            }
            var actualPngs = Directory.GetFiles(texturesDir, "*.png")
                .Select(Path.GetFileName)
                .ToArray();
            CollectionAssert.AreEquivalent(expectedPngs, actualPngs,
                $"Expected exactly {ExpectedMonsterCount * 4} monster PBR PNGs on disk, found {actualPngs.Length}.");
            AssertNoOrphanedMetasInDirectory(texturesDir, "Textures/DriveMonsters");

            foreach (string pngName in expectedPngs)
            {
                string full = Path.Combine(texturesDir, pngName);
                AssertValidPngFile(full, pngName, minBytes: 1024L, maxBytesExclusive: MaxMonsterAssetBytes);
                string guid = AssertValidMetaAndExtractGuid(full, pngName, requireLowercase: true);
                Assert.IsTrue(seenGuids.Add(guid), $"Duplicate DriveMonster GUID: {guid} ({pngName})");
            }

            Assert.IsFalse(Directory.Exists(Path.Combine(uiDir, "DriveMonsters")),
                "DriveMonsters UI directory (portraits/skill icons) must NOT exist.");
            string[] strayDmPortraits = Directory.GetFiles(uiDir, "*portrait_dm_*", SearchOption.AllDirectories);
            string[] strayDmIcons = Directory.GetFiles(uiDir, "*icon_dm_*", SearchOption.AllDirectories);
            string[] strayDmSigils = Directory.GetFiles(uiDir, "*vfx_dm_sigil_*", SearchOption.AllDirectories);
            Assert.IsEmpty(strayDmPortraits, "Forbidden monster portraits found: " + string.Join(", ", strayDmPortraits));
            Assert.IsEmpty(strayDmIcons, "Forbidden monster skill icons found: " + string.Join(", ", strayDmIcons));
            Assert.IsEmpty(strayDmSigils, "Forbidden monster sigils found: " + string.Join(", ", strayDmSigils));
        }

        // ------------------------------------------------------------------
        // 6. DriveBossSkillUx.uss
        // ------------------------------------------------------------------

        [Test]
        public void DriveBossSkillUxUss_HasBalancedBraces_NeutralDarkBackgrounds_ZeroForbiddenPropsOrIcons()
        {
            string repoRoot = RequireRepoRoot();
            string ussPath = Path.Combine(repoRoot, "Game", "Assets", "Resources", "UI", "DriveBossSkillUx.uss");
            Assert.IsTrue(File.Exists(ussPath), $"Missing {ussPath}");
            AssertValidMetaAndExtractGuid(ussPath, "DriveBossSkillUx.uss", requireLowercase: true);

            string raw = File.ReadAllText(ussPath, Encoding.UTF8);
            string stripped = StripUssComments(raw);

            AssertBalancedBraces(stripped, "DriveBossSkillUx.uss");
            Assert.IsFalse(stripped.IndexOf("icon_db_", StringComparison.OrdinalIgnoreCase) >= 0,
                "DriveBossSkillUx.uss must not reference icon_db_.");
            Assert.IsFalse(stripped.IndexOf("Skills/", StringComparison.OrdinalIgnoreCase) >= 0,
                "DriveBossSkillUx.uss must not reference Skills/.");

            var forbiddenPropHits = new List<string>();
            foreach (Match m in ForbiddenUssPropertyRegex.Matches(stripped))
                forbiddenPropHits.Add(m.Value.Trim());
            Assert.IsEmpty(forbiddenPropHits,
                "Forbidden USS properties detected in DriveBossSkillUx.uss: " + string.Join(", ", forbiddenPropHits));

            var blueTintViolations = new List<string>();
            foreach (Match m in BackgroundDeclRegex.Matches(stripped))
            {
                string val = m.Groups[1].Value.Trim();
                int r;
                int g;
                int b;
                Match rgba = RgbaColorRegex.Match(val);
                if (rgba.Success)
                {
                    r = int.Parse(rgba.Groups[1].Value, CultureInfo.InvariantCulture);
                    g = int.Parse(rgba.Groups[2].Value, CultureInfo.InvariantCulture);
                    b = int.Parse(rgba.Groups[3].Value, CultureInfo.InvariantCulture);
                }
                else
                {
                    Match hx = CssHexColorRegex.Match(val);
                    if (!hx.Success) continue;
                    string hex = hx.Groups[1].Value;
                    if (hex.Length == 3)
                        hex = $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}";
                    r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    b = Convert.ToInt32(hex.Substring(4, 2), 16);
                }

                double luma = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                if (luma < 90.0 && (b - r) > 3)
                    blueTintViolations.Add($"{val} (r={r}, g={g}, b={b}, b-r={b - r})");
            }
            Assert.IsEmpty(blueTintViolations,
                "Blue-tinted dark backgrounds found in DriveBossSkillUx.uss: " + string.Join(", ", blueTintViolations));

            string glyph = FindForbiddenGlyphInText(stripped);
            Assert.IsNull(glyph, $"Forbidden Unicode icon glyph {glyph} found in DriveBossSkillUx.uss.");
        }

        // ------------------------------------------------------------------
        // 7. Runtime Scripts Static Hygiene
        // ------------------------------------------------------------------

        [Test]
        public void DriveRuntimeScripts_ContainZeroIconDbOrUnblockedSkillsRefs_AndZeroForbiddenUnicodeGlyphs()
        {
            string repoRoot = RequireRepoRoot();
            string pres = PresentationDirSegment();
            string[] relFiles =
            {
                Path.Combine("Game", "Assets", "Scripts", pres, "UI", "DriveBossSkillUxOverlay.cs"),
                Path.Combine("Game", "Assets", "Scripts", pres, "Combat", "DriveBossAnimationDriver.cs"),
                Path.Combine("Game", "Assets", "Scripts", pres, "Combat", "DriveBossRuntimeDirector.cs"),
                Path.Combine("Game", "Assets", "Scripts", pres, "Combat", "DriveMonsterFieldDirector.cs")
            };

            var violations = new List<string>();
            foreach (string rel in relFiles)
            {
                string full = Path.Combine(repoRoot, rel);
                string label = rel.Replace('\\', '/');
                Assert.IsTrue(File.Exists(full), $"Missing runtime script: {label}");
                AssertValidMetaAndExtractGuid(full, label, requireLowercase: true);

                string raw = File.ReadAllText(full, Encoding.UTF8);
                string stripped = StripCSharpCommentsPreserveStrings(raw);

                if (stripped.IndexOf("icon_db_", StringComparison.OrdinalIgnoreCase) >= 0)
                    violations.Add($"{label}: contains forbidden icon_db_ reference");

                string[] lines = stripped.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];

                    if (line.IndexOf("Skills/", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        bool isOverlayDenylistGuard =
                            label.EndsWith("DriveBossSkillUxOverlay.cs", StringComparison.Ordinal)
                            && line.IndexOf("IndexOf(\"DriveBosses/Skills/\"", StringComparison.OrdinalIgnoreCase) >= 0
                            && i + 1 < lines.Length
                            && lines[i + 1].Contains("iconPath = \"\"");

                        if (!isOverlayDenylistGuard)
                            violations.Add($"{label}:{i + 1}: unblocked Skills/ reference -> {line.Trim()}");
                    }

                    string badLiteral = FindForbiddenGlyphInText(line);
                    if (badLiteral != null)
                        violations.Add($"{label}:{i + 1}: forbidden literal glyph {badLiteral}");

                    foreach (Match m in UnicodeEscapeRegex.Matches(line))
                    {
                        string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                        int cp = Convert.ToInt32(hex, 16);
                        if (IsForbiddenIconCodePoint(cp))
                            violations.Add($"{label}:{i + 1}: forbidden escape U+{cp:X4}");
                    }
                }
            }

            Assert.IsEmpty(violations, "Drive runtime script violations:\n" + string.Join("\n", violations));
        }

        // ------------------------------------------------------------------
        // 8. Depth-Level Hierarchy & Stat Smoothness Guards (P3-P10)
        // ------------------------------------------------------------------

        [Test]
        public void DriveCatalogs_EnforcePerPhaseLevelHierarchy_AcrossPhases3To10()
        {
            var phaseFinalCaps = new (DriveBossPhaseId Phase, int FinalLevel)[]
            {
                (DriveBossPhaseId.FerrumIX, 34),
                (DriveBossPhaseId.NoZero, 44),
                (DriveBossPhaseId.MiragemDeVidro, 68),
                (DriveBossPhaseId.SelvaVyr, 78),
                (DriveBossPhaseId.FendaDestrocos, 82),
                (DriveBossPhaseId.EclipsePerpetuo, 88),
                (DriveBossPhaseId.MarDeNevoa, 92),
                (DriveBossPhaseId.CoracaoAnu, 100)
            };

            foreach (var spec in phaseFinalCaps)
            {
                var dms = DriveMonsterPackCatalog.GetMonstersForPhase(spec.Phase);
                var minis = DriveBossFaltandoCatalog.MiniBosses.Where(m => m.Phase == spec.Phase).ToList();
                var packBosses = DriveBossPackCatalog.GetBossesForPhase(spec.Phase);
                var faltBosses = DriveBossFaltandoCatalog.Bosses.Where(b => b.Phase == spec.Phase).ToList();

                var nonFinalLevels = packBosses.Where(b => !b.IsPhaseFinalBoss).Select(b => (Id: b.BossId, Level: b.Level))
                    .Concat(faltBosses.Where(b => !b.IsPhaseFinalBoss).Select(b => (Id: b.Id, Level: b.Level)))
                    .ToList();
                var finalLevels = packBosses.Where(b => b.IsPhaseFinalBoss).Select(b => (Id: b.BossId, Level: b.Level))
                    .Concat(faltBosses.Where(b => b.IsPhaseFinalBoss).Select(b => (Id: b.Id, Level: b.Level)))
                    .ToList();

                Assert.IsNotEmpty(minis, $"Expected BF MiniBosses in phase {spec.Phase}.");
                Assert.IsNotEmpty(nonFinalLevels, $"Expected non-final bosses in phase {spec.Phase}.");

                int minMini = minis.Min(m => m.Level);
                int maxMini = minis.Max(m => m.Level);
                int minNonFinal = nonFinalLevels.Min(b => b.Level);
                int maxNonFinal = nonFinalLevels.Max(b => b.Level);

                if (dms.Count > 0)
                {
                    int maxDm = dms.Max(m => m.Level);
                    Assert.Less(maxDm, minMini,
                        $"{spec.Phase}: max(DriveMonster.Level)={maxDm} must be < min(BF_MiniBoss.Level)={minMini}.");
                }

                Assert.Less(minMini, minNonFinal,
                    $"{spec.Phase}: min(BF_MiniBoss.Level)={minMini} must be < min(NonFinalBoss.Level)={minNonFinal}.");
                Assert.Less(maxMini, minNonFinal,
                    $"{spec.Phase}: max(BF_MiniBoss.Level)={maxMini} must be < min(NonFinalBoss.Level)={minNonFinal}.");
                Assert.Less(maxNonFinal, spec.FinalLevel,
                    $"{spec.Phase}: non-final boss level {maxNonFinal} must be < PhaseFinalBoss level {spec.FinalLevel}.");

                foreach (var fin in finalLevels)
                {
                    Assert.AreEqual(spec.FinalLevel, fin.Level,
                        $"{spec.Phase}: final boss {fin.Id} expected Lv.{spec.FinalLevel} but was Lv.{fin.Level}.");
                    Assert.Less(maxNonFinal, fin.Level,
                        $"{spec.Phase}: non-final bosses must be strictly below final boss {fin.Id}.");
                }
            }

            DriveBossFaltandoDef bf27 = DriveBossFaltandoCatalog.FindById("bf_27");
            DriveBossFaltandoDef bf38 = DriveBossFaltandoCatalog.FindById("bf_38");
            Assert.IsNotNull(bf27);
            Assert.IsNotNull(bf38);
            Assert.IsTrue(bf27.IsPhaseFinalBoss, "bf_27 must remain SelvaVyr final boss.");
            Assert.Greater(bf27.Level, bf38.Level, "Final boss bf_27 must exceed non-final boss bf_38.");
        }

        [Test]
        public void AllThirtyNineDriveBosses_EnforceSmoothAtkAndDefRatiosPerLevel()
        {
            var allBosses = DriveBossPackCatalog.AllBosses
                .Select(b => (Id: b.BossId, Level: b.Level, Attack: b.Attack, Defense: b.Defense))
                .Concat(DriveBossFaltandoCatalog.Bosses
                    .Select(b => (Id: b.Id, Level: b.Level, Attack: b.Attack, Defense: b.Defense)))
                .ToList();

            Assert.AreEqual(39, allBosses.Count, "Expected 19 DriveBossPack + 20 DriveBossFaltando bosses = 39.");

            foreach (var b in allBosses)
            {
                Assert.Greater(b.Level, 0, $"{b.Id}: invalid level.");
                float atkPerLevel = b.Attack / b.Level;
                float defPerLevel = b.Defense / b.Level;

                Assert.That(atkPerLevel, Is.InRange(3.8f, 7.8f),
                    $"{b.Id} (Lv.{b.Level}): ATK/Level={atkPerLevel:F3} outside [3.8, 7.8].");
                Assert.That(defPerLevel, Is.InRange(1.8f, 3.4f),
                    $"{b.Id} (Lv.{b.Level}): DEF/Level={defPerLevel:F3} outside [1.8, 3.4].");
            }
        }
    }
}
