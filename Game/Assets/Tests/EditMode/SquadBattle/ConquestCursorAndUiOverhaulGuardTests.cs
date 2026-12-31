using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Pure-Core EditMode guard suite covering PR-A/PR-B cursor architecture, responsive
    /// floating-island RTS HUD metrics, ConquestHud/PlanetaryConquest assets, Talassa guardian
    /// SFX, cursor/modal lifecycle source guards, zero-Truncate policy, and Obsidian-Gold USS rules.
    /// Zero engine, editor, presentation, or backend assembly references.
    /// </summary>
    public sealed class ConquestCursorAndUiOverhaulGuardTests
    {
        private static readonly (float w, float h)[] TargetResolutions =
        {
            (1024f, 768f),
            (1280f, 720f),
            (1280f, 1024f),
            (1920f, 1080f),
            (2560f, 1080f),
            (2560f, 1440f),
            (3440f, 1440f),
            (3840f, 2160f),
            (5120f, 1440f)
        };

        private static readonly string[] TalassaSfxSuffixes =
        {
            "spawn",
            "idle_loop",
            "attack",
            "skill",
            "hurt",
            "death"
        };

        private static readonly string[] ConquestUiRelativePaths =
        {
            "Game/Assets/Scripts/Presentation/SquadBattle",
            "Game/Assets/Scripts/Presentation/UI/PlanetaryConquest",
            "Game/Assets/Scripts/Presentation/UI/PlanetConquestHudOverlay.cs",
            "Game/Assets/Scripts/Presentation/BaseBuildModeController.cs",
            "Game/Assets/Scripts/Presentation/ArchonBase",
            "Game/Assets/Scripts/Presentation/SecretPlanets",
            "Game/Assets/Scripts/Presentation/FrontierPlanets",
            "Game/Assets/Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs"
        };

        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        private static readonly Regex MetaGuidRx = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly Regex MetaTextureTypeRx = new Regex(
            @"^\s*textureType:\s*(-?\d+)\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly Regex MetaIsReadableRx = new Regex(
            @"^\s*isReadable:\s*(-?\d+)\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly Regex MetaAlphaIsTransparencyRx = new Regex(
            @"^\s*alphaIsTransparency:\s*(-?\d+)\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly Regex MetaSpriteBorderRx = new Regex(
            @"^\s*spriteBorder:\s*\{\s*x:\s*([0-9.+-]+)\s*,\s*y:\s*([0-9.+-]+)\s*,\s*z:\s*([0-9.+-]+)\s*,\s*w:\s*([0-9.+-]+)\s*\}\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ToAbsPath(string relativePath)
        {
            return Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadRepoText(string relativePath)
        {
            string full = ToAbsPath(relativePath);
            Assert.IsTrue(File.Exists(full), $"Expected file missing: {relativePath}");
            return File.ReadAllText(full, Encoding.UTF8);
        }

        private static (int width, int height) ReadPngDimensions(string fullPath, string label)
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            Assert.GreaterOrEqual(bytes.Length, 24, $"{label}: PNG too small ({bytes.Length} B).");
            for (int i = 0; i < PngSignature.Length; i++)
                Assert.AreEqual(PngSignature[i], bytes[i], $"{label}: invalid PNG signature byte {i}.");

            int w = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
            int h = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
            return (w, h);
        }

        private static string StripCSharpCommentsPreserveStrings(string source)
        {
            var sb = new StringBuilder(source.Length);
            int n = source.Length;
            int i = 0;
            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n')
                        i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n')
                            sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    sb.Append(c);
                    sb.Append(next);
                    i += 2;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '"')
                        {
                            if (i < n && source[i] == '"')
                            {
                                sb.Append(source[i]);
                                i++;
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '\\' && i < n)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (sc == quote)
                            break;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", m =>
            {
                int newlines = 0;
                for (int i = 0; i < m.Value.Length; i++)
                    if (m.Value[i] == '\n') newlines++;
                return newlines > 0 ? new string('\n', newlines) : " ";
            });
        }

        private static string ExtractMethodBody(string code, string signaturePattern, string label)
        {
            Match m = Regex.Match(code, signaturePattern, RegexOptions.Multiline);
            Assert.IsTrue(m.Success, $"{label}: method signature not found ({signaturePattern}).");
            int openIdx = code.IndexOf('{', m.Index);
            Assert.GreaterOrEqual(openIdx, 0, $"{label}: opening brace not found after signature.");

            int depth = 0;
            for (int i = openIdx; i < code.Length; i++)
            {
                char ch = code[i];
                if (ch == '"' || ch == '\'')
                {
                    char q = ch;
                    bool verbatim = i > 0 && code[i - 1] == '@' && q == '"';
                    i++;
                    while (i < code.Length)
                    {
                        if (!verbatim && code[i] == '\\')
                        {
                            i += 2;
                            continue;
                        }
                        if (code[i] == q)
                        {
                            if (verbatim && i + 1 < code.Length && code[i + 1] == '"')
                            {
                                i += 2;
                                continue;
                            }
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openIdx, i - openIdx + 1);
                }
            }

            Assert.Fail($"{label}: unbalanced braces while extracting method body.");
            return string.Empty;
        }

        private static void AssertBalancedBraces(string text, string label)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, $"{label}: unmatched closing brace at index {i}.");
                }
            }
            Assert.AreEqual(0, depth, $"{label}: unbalanced braces (final depth={depth}).");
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

        private static bool IsArabicPresentationForm(int cp)
        {
            return (cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF);
        }

        private static (float r, float g, float b, float a) ParseCssColor(string raw, string context)
        {
            string s = (raw ?? string.Empty).Trim();
            Assert.IsFalse(s.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0,
                $"{context}: var() is forbidden in background-color ('{s}').");

            if (string.Equals(s, "transparent", StringComparison.OrdinalIgnoreCase))
                return (0f, 0f, 0f, 0f);
            if (string.Equals(s, "black", StringComparison.OrdinalIgnoreCase))
                return (0f, 0f, 0f, 1f);
            if (string.Equals(s, "white", StringComparison.OrdinalIgnoreCase))
                return (255f, 255f, 255f, 1f);

            Match rgba = Regex.Match(
                s,
                @"^rgba?\(\s*([0-9.]+)\s*,\s*([0-9.]+)\s*,\s*([0-9.]+)(?:\s*,\s*([0-9.]+))?\s*\)$",
                RegexOptions.IgnoreCase);
            if (rgba.Success)
            {
                float r = float.Parse(rgba.Groups[1].Value, CultureInfo.InvariantCulture);
                float g = float.Parse(rgba.Groups[2].Value, CultureInfo.InvariantCulture);
                float b = float.Parse(rgba.Groups[3].Value, CultureInfo.InvariantCulture);
                float a = rgba.Groups[4].Success
                    ? float.Parse(rgba.Groups[4].Value, CultureInfo.InvariantCulture)
                    : 1f;
                return (r, g, b, a);
            }

            Match hex = Regex.Match(s, @"^#([0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$");
            if (hex.Success)
            {
                string h = hex.Groups[1].Value;
                if (h.Length == 3 || h.Length == 4)
                {
                    int r = Convert.ToInt32(new string(h[0], 2), 16);
                    int g = Convert.ToInt32(new string(h[1], 2), 16);
                    int b = Convert.ToInt32(new string(h[2], 2), 16);
                    float a = h.Length == 4 ? Convert.ToInt32(new string(h[3], 2), 16) / 255f : 1f;
                    return (r, g, b, a);
                }
                else
                {
                    int r = Convert.ToInt32(h.Substring(0, 2), 16);
                    int g = Convert.ToInt32(h.Substring(2, 2), 16);
                    int b = Convert.ToInt32(h.Substring(4, 2), 16);
                    float a = h.Length == 8 ? Convert.ToInt32(h.Substring(6, 2), 16) / 255f : 1f;
                    return (r, g, b, a);
                }
            }

            Assert.Fail($"{context}: unsupported CSS color literal '{s}'.");
            return (0f, 0f, 0f, 0f);
        }

        private static void AssertMetaValue(Regex rx, string metaText, string expected, string metaLabel, string field)
        {
            Match m = rx.Match(metaText);
            Assert.IsTrue(m.Success, $"{metaLabel}: missing '{field}'.");
            Assert.AreEqual(expected, m.Groups[1].Value, $"{metaLabel}: expected {field}={expected}, got {m.Groups[1].Value}.");
        }

        [Test]
        public void RtsCursorStateRules_All14Contexts_ResolveValidCursorPngsMetasAndHotspots()
        {
            var contexts = (RtsCursorContext[])Enum.GetValues(typeof(RtsCursorContext));
            Assert.AreEqual(14, contexts.Length, "Expected exactly 14 RtsCursorContext entries.");

            var crosshairContexts = new HashSet<RtsCursorContext>
            {
                RtsCursorContext.AttackMove,
                RtsCursorContext.OrbitalStrike,
                RtsCursorContext.CastAbility,
                RtsCursorContext.MoveOrder,
                RtsCursorContext.Patrol,
                RtsCursorContext.Rally
            };

            var referencedRelPngs = new HashSet<string>(StringComparer.Ordinal);
            foreach (RtsCursorContext ctx in contexts)
            {
                string resPath = RtsCursorStateRules.GetResourcePath(ctx);
                Assert.IsFalse(string.IsNullOrEmpty(resPath), $"Context {ctx} returned empty resource path.");
                Assert.IsTrue(
                    resPath.StartsWith(RtsCursorStateRules.ResourceFolder, StringComparison.Ordinal),
                    $"Context {ctx} path '{resPath}' must start with '{RtsCursorStateRules.ResourceFolder}'.");

                string pngRel = $"Game/Assets/Resources/{resPath}.png";
                string metaRel = pngRel + ".meta";
                referencedRelPngs.Add(pngRel);

                string pngAbs = ToAbsPath(pngRel);
                Assert.IsTrue(File.Exists(pngAbs), $"Missing cursor PNG for {ctx}: {pngRel}");
                (int w, int h) = ReadPngDimensions(pngAbs, pngRel);
                Assert.AreEqual(128, w, $"{pngRel}: expected width 128px.");
                Assert.AreEqual(128, h, $"{pngRel}: expected height 128px.");

                string meta = ReadRepoText(metaRel);
                Assert.IsTrue(MetaGuidRx.IsMatch(meta), $"{metaRel}: missing valid 32-hex guid.");
                AssertMetaValue(MetaTextureTypeRx, meta, "7", metaRel, "textureType");
                AssertMetaValue(MetaIsReadableRx, meta, "1", metaRel, "isReadable");
                AssertMetaValue(MetaAlphaIsTransparencyRx, meta, "1", metaRel, "alphaIsTransparency");

                (float hx, float hy) = RtsCursorStateRules.GetHotspotPx(ctx);
                Assert.IsTrue(hx >= 0f && hx <= 128f, $"{ctx}: hotspot X out of [0..128]: {hx}");
                Assert.IsTrue(hy >= 0f && hy <= 128f, $"{ctx}: hotspot Y out of [0..128]: {hy}");

                float expected = crosshairContexts.Contains(ctx)
                    ? RtsCursorStateRules.CrosshairHotspotPx
                    : RtsCursorStateRules.ArrowTipHotspotPx;
                Assert.AreEqual(expected, hx, 0.001f, $"{ctx}: unexpected hotspot X.");
                Assert.AreEqual(expected, hy, 0.001f, $"{ctx}: unexpected hotspot Y.");
            }

            Assert.AreEqual(10, referencedRelPngs.Count, "All 14 contexts should map onto the 10 distinct cursor PNGs.");
        }

        [Test]
        public void RtsCursorStateRules_ResolveContext_FollowsStrictPrecedence()
        {
            Assert.AreEqual(
                RtsCursorContext.Default,
                RtsCursorStateRules.ResolveContext(true, true, true, (int)RtsTargetCursorKind.AttackMove, true, true, true, true));

            Assert.AreEqual(
                RtsCursorContext.CameraPan,
                RtsCursorStateRules.ResolveContext(false, true, true, (int)RtsTargetCursorKind.AttackMove, true, true, true, true));

            var targetMap = new (RtsTargetCursorKind kind, RtsCursorContext expected)[]
            {
                (RtsTargetCursorKind.Move, RtsCursorContext.MoveOrder),
                (RtsTargetCursorKind.AttackMove, RtsCursorContext.AttackMove),
                (RtsTargetCursorKind.Patrol, RtsCursorContext.Patrol),
                (RtsTargetCursorKind.Cast, RtsCursorContext.CastAbility),
                (RtsTargetCursorKind.Gather, RtsCursorContext.Gather),
                (RtsTargetCursorKind.Rally, RtsCursorContext.Rally),
                (RtsTargetCursorKind.OrbitalStrike, RtsCursorContext.OrbitalStrike),
                (RtsTargetCursorKind.Repair, RtsCursorContext.Repair)
            };
            foreach ((RtsTargetCursorKind kind, RtsCursorContext expected) in targetMap)
            {
                Assert.AreEqual(
                    expected,
                    RtsCursorStateRules.ResolveContext(false, false, true, (int)kind, true, true, true, true),
                    $"TargetKind {kind} failed precedence.");
            }

            Assert.AreEqual(
                RtsCursorContext.Default,
                RtsCursorStateRules.ResolveContext(false, false, true, 999, true, true, true, true));

            Assert.AreEqual(
                RtsCursorContext.BuildValid,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery(isPlaceMode: true, canPlace: true, isHoveringEnemy: true)));
            Assert.AreEqual(
                RtsCursorContext.BuildInvalid,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery(isPlaceMode: true, canPlace: false, isHoveringEnemy: true)));

            Assert.AreEqual(
                RtsCursorContext.HoverEnemy,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery(isHoveringEnemy: true, isHoveringDamagedAllyBuilding: true, isHoveringResource: true, isHoveringAlly: true)));
            Assert.AreEqual(
                RtsCursorContext.Repair,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery(isHoveringDamagedAllyBuilding: true, isHoveringResource: true, isHoveringAlly: true)));
            Assert.AreEqual(
                RtsCursorContext.Gather,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery(isHoveringResource: true, isHoveringAlly: true)));
            Assert.AreEqual(
                RtsCursorContext.HoverAlly,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery(isHoveringAlly: true)));
            Assert.AreEqual(
                RtsCursorContext.Default,
                RtsCursorStateRules.ResolveContext(new RtsCursorQuery()));
        }

        [Test]
        public void RtsCursorStateRules_ResolveDeviceAndVisibility_ExhaustiveHandoffGuarantees()
        {
            Assert.AreEqual(0.28f, RtsCursorStateRules.GamepadStickRadialDeadzone, 0.0001f);
            Assert.AreEqual(0.45f, RtsCursorStateRules.PostMouseGraceSeconds, 0.0001f);

            bool[] bools = { false, true };
            float[] stickMags = { -1f, 0f, 0.1f, 0.279f, 0.28f, 0.281f, 0.6f, 1f, float.NaN, float.PositiveInfinity };
            float[] graceTimes = { -1f, 0f, 0.2f, 0.449f, 0.45f, 1.5f, float.NaN };

            // 1. Mouse input always reclaims hardware cursor immediately.
            foreach (bool stickFlag in bools)
            foreach (float mag in stickMags)
            foreach (float sinceMouse in graceTimes)
            foreach (bool modal in bools)
            foreach (bool usingPad in bools)
            {
                RtsCursorDeviceState st = RtsCursorStateRules.ResolveDeviceAndVisibility(
                    mouseMovedOrClickedOrScrolled: true,
                    gamepadStickMovedPastDeadzone: stickFlag,
                    stickMagnitude: mag,
                    timeSinceMouseInputSeconds: sinceMouse,
                    isAnyModalOpen: modal,
                    currentUsingGamepad: usingPad);

                Assert.IsFalse(st.UseGamepadVirtualCursor, $"Mouse reclaim failed for ({stickFlag},{mag},{sinceMouse},{modal},{usingPad}).");
                Assert.IsTrue(st.HardwareCursorVisible, $"Mouse reclaim must show hardware cursor for ({stickFlag},{mag},{sinceMouse},{modal},{usingPad}).");
                Assert.IsTrue(st.CursorUnlocked, $"Mouse reclaim must unlock cursor for ({stickFlag},{mag},{sinceMouse},{modal},{usingPad}).");
            }

            // 2. Open modal always forces hardware cursor visible & unlocked and prevents new gamepad takeover.
            foreach (bool stickFlag in bools)
            foreach (float mag in stickMags)
            foreach (float sinceMouse in graceTimes)
            foreach (bool usingPad in bools)
            {
                RtsCursorDeviceState st = RtsCursorStateRules.ResolveDeviceAndVisibility(
                    mouseMovedOrClickedOrScrolled: false,
                    gamepadStickMovedPastDeadzone: stickFlag,
                    stickMagnitude: mag,
                    timeSinceMouseInputSeconds: sinceMouse,
                    isAnyModalOpen: true,
                    currentUsingGamepad: usingPad);

                Assert.IsTrue(st.HardwareCursorVisible, $"Modal must force hardware cursor visible for ({stickFlag},{mag},{sinceMouse},{usingPad}).");
                Assert.IsTrue(st.CursorUnlocked, $"Modal must keep cursor unlocked for ({stickFlag},{mag},{sinceMouse},{usingPad}).");
                Assert.AreEqual(usingPad, st.UseGamepadVirtualCursor, "Modal must not newly switch into gamepad mode.");
            }

            // 3. Stick drift (< 0.28f or == 0.28f, NaN, Inf, or flag false) or within 0.45s grace never hijacks.
            foreach (bool stickFlag in bools)
            foreach (float mag in stickMags)
            foreach (float sinceMouse in graceTimes)
            {
                RtsCursorDeviceState st = RtsCursorStateRules.ResolveDeviceAndVisibility(
                    mouseMovedOrClickedOrScrolled: false,
                    gamepadStickMovedPastDeadzone: stickFlag,
                    stickMagnitude: mag,
                    timeSinceMouseInputSeconds: sinceMouse,
                    isAnyModalOpen: false,
                    currentUsingGamepad: false);

                bool shouldSwitch = stickFlag
                    && !float.IsNaN(mag)
                    && !float.IsInfinity(mag)
                    && mag > 0.28f
                    && !float.IsNaN(sinceMouse)
                    && sinceMouse >= 0.45f;

                Assert.AreEqual(shouldSwitch, st.UseGamepadVirtualCursor, $"Unexpected takeover for flag={stickFlag}, mag={mag}, sinceMouse={sinceMouse}.");
                Assert.AreEqual(!shouldSwitch, st.HardwareCursorVisible, $"Dual-cursor/hidden-cursor violation for flag={stickFlag}, mag={mag}, sinceMouse={sinceMouse}.");
                Assert.IsTrue(st.CursorUnlocked);
            }

            // 4. Active gamepad without modal hides hardware cursor (zero dual cursor).
            RtsCursorDeviceState activePad = RtsCursorStateRules.ResolveDeviceAndVisibility(false, false, 0f, 10f, false, true);
            Assert.IsTrue(activePad.UseGamepadVirtualCursor);
            Assert.IsFalse(activePad.HardwareCursorVisible);
            Assert.IsTrue(activePad.CursorUnlocked);
            Assert.IsTrue(activePad == new RtsCursorDeviceState(true, false, true));
            Assert.IsTrue(activePad != new RtsCursorDeviceState(false, true, true));
            var (pad, vis, unl) = activePad;
            Assert.IsTrue(pad && !vis && unl);
            Assert.IsFalse(string.IsNullOrEmpty(activePad.ToString()));
        }

        [Test]
        public void SquadHudLayoutMetrics_All9ResolutionsAndStateMatrix_ZeroOverlapsAndOpenIslandGaps()
        {
            int[] relays = { 0, 1, 2, 3, 4 };
            int[] heroes = { 1, 2, 3, 4, 5 };
            bool[] flags = { false, true };
            int tested = 0;

            foreach ((float sw, float sh) in TargetResolutions)
            {
                HudCanvasSize canvas = SquadHudLayoutMetrics.ComputeCanvasSize(sw, sh);
                Assert.Greater(canvas.Width, 0f, $"{sw}x{sh}: canvas width must be > 0.");
                Assert.Greater(canvas.Height, 0f, $"{sw}x{sh}: canvas height must be > 0.");
                Assert.Greater(canvas.ScaleFactor, 0f, $"{sw}x{sh}: scale must be > 0.");

                foreach (int relayCount in relays)
                foreach (int heroCount in heroes)
                foreach (bool hasQueue in flags)
                foreach (bool isTerraNova in flags)
                foreach (bool isBuildOpen in flags)
                {
                    tested++;
                    string ctx = $"{sw}x{sh} canvas={canvas.Width:0.#}x{canvas.Height:0.#} r={relayCount} h={heroCount} q={hasQueue} tn={isTerraNova} bs={isBuildOpen}";
                    SquadHudLayoutResult layout = SquadHudLayoutMetrics.Compute(
                        canvas.Width, canvas.Height, relayCount, heroCount, hasQueue, isTerraNova, isBuildOpen);

                    var rects = new (string name, HudRect rect)[]
                    {
                        ("TopBar", layout.TopBar),
                        ("TacticalBar", layout.TacticalBar),
                        ("MinimapIsland", layout.MinimapIsland),
                        ("SelectionIsland", layout.SelectionIsland),
                        ("CommandIsland", layout.CommandIsland),
                        ("HeroStrip", layout.HeroStrip),
                        ("GlobalQueue", layout.GlobalQueue),
                        ("TerraNovaDock", layout.TerraNovaDock),
                        ("TerraNovaBuildStrip", layout.TerraNovaBuildStrip),
                        ("TerraNovaEnemyBar", layout.TerraNovaEnemyBar),
                        ("CenterHint", layout.CenterHint)
                    };

                    foreach ((string name, HudRect rect) in rects)
                    {
                        Assert.IsTrue(
                            rect.IsInsideCanvas(canvas.Width, canvas.Height, 0.05f),
                            $"{ctx}: {name} {rect} exceeds canvas bounds.");
                    }

                    for (int i = 0; i < rects.Length; i++)
                    {
                        for (int j = i + 1; j < rects.Length; j++)
                        {
                            Assert.IsFalse(
                                SquadHudLayoutMetrics.Overlaps(rects[i].rect, rects[j].rect, 0.05f),
                                $"{ctx}: overlap between {rects[i].name} {rects[i].rect} and {rects[j].name} {rects[j].rect}.");
                        }
                    }

                    float leftGap = layout.SelectionIsland.Left - layout.MinimapIsland.Right;
                    float rightGap = layout.CommandIsland.Left - layout.SelectionIsland.Right;
                    Assert.GreaterOrEqual(leftGap, SquadHudLayoutMetrics.MinIslandGap - 0.05f,
                        $"{ctx}: MinimapIsland -> SelectionIsland gap collapsed ({leftGap:0.##}px).");
                    Assert.GreaterOrEqual(rightGap, SquadHudLayoutMetrics.MinIslandGap - 0.05f,
                        $"{ctx}: SelectionIsland -> CommandIsland gap collapsed ({rightGap:0.##}px).");

                    if (!isTerraNova)
                    {
                        Assert.IsTrue(layout.TerraNovaDock.IsEmpty, $"{ctx}: TerraNovaDock must be empty when inactive.");
                        Assert.IsTrue(layout.TerraNovaBuildStrip.IsEmpty, $"{ctx}: TerraNovaBuildStrip must be empty when inactive.");
                        Assert.IsTrue(layout.TerraNovaEnemyBar.IsEmpty, $"{ctx}: TerraNovaEnemyBar must be empty when inactive.");
                    }
                    else if (!isBuildOpen)
                    {
                        Assert.IsTrue(layout.TerraNovaBuildStrip.IsEmpty, $"{ctx}: TerraNovaBuildStrip must be empty when closed.");
                    }

                    if (!hasQueue)
                        Assert.IsTrue(layout.GlobalQueue.IsEmpty, $"{ctx}: GlobalQueue must be empty when disabled.");

                    if (sw == 1920f && sh == 1080f)
                        Assert.LessOrEqual(layout.TacticalBar.Bottom, 86.05f, $"{ctx}: 1080p top chrome exceeded 86px.");
                }
            }

            Assert.AreEqual(1800, tested);
        }

        [Test]
        public void ConquestHudAndPlanetaryConquestAssets_AndTalassaAudio_AreCompleteAndValid()
        {
            string conquestHudRoot = "Game/Assets/Resources/Textures/UI/ConquestHud";
            Assert.IsTrue(File.Exists(ToAbsPath(conquestHudRoot + ".meta")), "Missing ConquestHud.meta.");
            Assert.IsTrue(File.Exists(ToAbsPath(conquestHudRoot + "/Frames.meta")), "Missing Frames.meta.");
            Assert.IsTrue(File.Exists(ToAbsPath(conquestHudRoot + "/Icons.meta")), "Missing Icons.meta.");
            Assert.IsTrue(File.Exists(ToAbsPath(conquestHudRoot + "/Cursors.meta")), "Missing Cursors.meta.");

            string[] frames = Directory.GetFiles(ToAbsPath(conquestHudRoot + "/Frames"), "*.png", SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            Assert.AreEqual(4, frames.Length, "Expected exactly 4 ConquestHud/Frames PNGs.");
            foreach (string png in frames)
            {
                string metaPath = png + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing frame meta: {Path.GetFileName(metaPath)}");
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(MetaGuidRx.IsMatch(meta), $"{metaPath}: missing guid.");
                AssertMetaValue(MetaTextureTypeRx, meta, "8", Path.GetFileName(metaPath), "textureType");

                Match border = MetaSpriteBorderRx.Match(meta);
                Assert.IsTrue(border.Success, $"{Path.GetFileName(metaPath)}: missing spriteBorder.");
                float bx = float.Parse(border.Groups[1].Value, CultureInfo.InvariantCulture);
                float by = float.Parse(border.Groups[2].Value, CultureInfo.InvariantCulture);
                float bz = float.Parse(border.Groups[3].Value, CultureInfo.InvariantCulture);
                float bw = float.Parse(border.Groups[4].Value, CultureInfo.InvariantCulture);
                Assert.IsTrue(bx > 0f && by > 0f && bz > 0f && bw > 0f,
                    $"{Path.GetFileName(metaPath)}: spriteBorder must have all 4 sides > 0 (got {bx},{by},{bz},{bw}).");
            }

            string[] icons = Directory.GetFiles(ToAbsPath(conquestHudRoot + "/Icons"), "*.png", SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            Assert.AreEqual(10, icons.Length, "Expected exactly 10 ConquestHud/Icons PNGs.");
            foreach (string png in icons)
            {
                string metaPath = png + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing icon meta: {Path.GetFileName(metaPath)}");
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(MetaGuidRx.IsMatch(meta), $"{metaPath}: missing guid.");
                AssertMetaValue(MetaTextureTypeRx, meta, "8", Path.GetFileName(metaPath), "textureType");
            }

            string[] cursors = Directory.GetFiles(ToAbsPath(conquestHudRoot + "/Cursors"), "*.png", SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            Assert.AreEqual(10, cursors.Length, "Expected exactly 10 ConquestHud/Cursors PNGs.");
            var diskCursorNames = new HashSet<string>(cursors.Select(Path.GetFileNameWithoutExtension), StringComparer.Ordinal);
            var ruleCursorNames = new HashSet<string>(
                ((RtsCursorContext[])Enum.GetValues(typeof(RtsCursorContext)))
                    .Select(c => Path.GetFileName(RtsCursorStateRules.GetResourcePath(c))),
                StringComparer.Ordinal);
            Assert.IsTrue(diskCursorNames.SetEquals(ruleCursorNames), "ConquestHud/Cursors PNG set must match RtsCursorStateRules 1:1.");
            foreach (string png in cursors)
            {
                string metaPath = png + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing cursor meta: {Path.GetFileName(metaPath)}");
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                AssertMetaValue(MetaTextureTypeRx, meta, "7", Path.GetFileName(metaPath), "textureType");
                AssertMetaValue(MetaIsReadableRx, meta, "1", Path.GetFileName(metaPath), "isReadable");
                AssertMetaValue(MetaAlphaIsTransparencyRx, meta, "1", Path.GetFileName(metaPath), "alphaIsTransparency");
            }

            string pcRoot = ToAbsPath("Game/Assets/Resources/Textures/UI/PlanetaryConquest");
            string[] pcAssets = Directory.GetFiles(pcRoot, "*", SearchOption.AllDirectories)
                .Where(p => !p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToArray();
            Assert.AreEqual(157, pcAssets.Length, $"Expected exactly 157 PlanetaryConquest assets, found {pcAssets.Length}.");
            foreach (string asset in pcAssets)
            {
                Assert.IsTrue(asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase), $"Unexpected non-PNG asset in PlanetaryConquest: {asset}");
                string metaPath = asset + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing PlanetaryConquest meta: {metaPath}");
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                AssertMetaValue(MetaTextureTypeRx, meta, "8", Path.GetFileName(metaPath), "textureType");
            }

            Assert.IsTrue(
                MysticAudioCatalog.AllSecretGuardianIds.Contains("secret_talassa_guardian", StringComparer.Ordinal),
                "MysticAudioCatalog.AllSecretGuardianIds must contain 'secret_talassa_guardian'.");
            Assert.AreEqual(
                "secret_talassa_guardian",
                MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_18"));

            foreach (string suffix in TalassaSfxSuffixes)
            {
                string oggRel = $"Game/Assets/Resources/Audio/SFX/monsters_secret/secret_talassa_guardian_{suffix}.ogg";
                string oggAbs = ToAbsPath(oggRel);
                Assert.IsTrue(File.Exists(oggAbs), $"Missing Talassa SFX: {oggRel}");
                Assert.IsTrue(File.Exists(oggAbs + ".meta"), $"Missing Talassa SFX meta: {oggRel}.meta");
                byte[] bytes = File.ReadAllBytes(oggAbs);
                Assert.Greater(bytes.Length, 4096, $"{oggRel}: OGG unexpectedly tiny ({bytes.Length} B).");
                Assert.AreEqual((byte)'O', bytes[0], $"{oggRel}: missing OggS header.");
                Assert.AreEqual((byte)'g', bytes[1], $"{oggRel}: missing OggS header.");
                Assert.AreEqual((byte)'g', bytes[2], $"{oggRel}: missing OggS header.");
                Assert.AreEqual((byte)'S', bytes[3], $"{oggRel}: missing OggS header.");
                Assert.IsTrue(MetaGuidRx.IsMatch(ReadRepoText(oggRel + ".meta")), $"{oggRel}.meta: missing valid guid.");
            }
        }

        [Test]
        public void CursorAndModalLifecycle_SourceGuards_AreEnforcedAcrossAllOwners()
        {
            // SquadBattleLauncher.cs
            string launcher = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleLauncher.cs"));
            string suspendBody = ExtractMethodBody(launcher, @"private\s+static\s+void\s+SuspendLoadedScenes\s*\(\s*\)", "SquadBattleLauncher.SuspendLoadedScenes");
            Assert.IsTrue(
                suspendBody.Contains("!IsCursorOverlayCanvas("),
                "SquadBattleLauncher.SuspendLoadedScenes must skip CelestialManaCursorOverlay via !IsCursorOverlayCanvas.");
            string helperBody = ExtractMethodBody(launcher, @"private\s+static\s+bool\s+IsCursorOverlayCanvas\s*\(", "SquadBattleLauncher.IsCursorOverlayCanvas");
            Assert.IsTrue(
                helperBody.Contains("CelestialManaCursorOverlay"),
                "SquadBattleLauncher.IsCursorOverlayCanvas must check CelestialManaCursorOverlay.");
            Assert.IsTrue(
                launcher.Contains("EnsureCursorCanvasEnabled()"),
                "SquadBattleLauncher.cs must call EnsureCursorCanvasEnabled().");
            Assert.IsTrue(
                Regex.IsMatch(launcher, @"SetUiPointerRequired\s*\(\s*InputOwner\s*,\s*true\s*\)"),
                "SquadBattleLauncher.cs must call SetUiPointerRequired(InputOwner, true).");
            Assert.IsTrue(
                Regex.IsMatch(launcher, @"SetUiPointerRequired\s*\(\s*InputOwner\s*,\s*false\s*\)"),
                "SquadBattleLauncher.cs must call SetUiPointerRequired(InputOwner, false).");

            // CelestialManaCursorOverlay.cs
            string cursorOverlay = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/CelestialManaCursorOverlay.cs"));
            string setShownBody = ExtractMethodBody(cursorOverlay, @"private\s+void\s+SetShown\s*\(\s*bool\s+\w+\s*\)", "CelestialManaCursorOverlay.SetShown");
            Assert.IsTrue(
                Regex.IsMatch(setShownBody, @"_canvas\.enabled\s*=\s*true"),
                "CelestialManaCursorOverlay.SetShown must re-enable _canvas.enabled = true.");
            string tickBody = ExtractMethodBody(cursorOverlay, @"public\s+void\s+Tick\s*\(", "CelestialManaCursorOverlay.Tick");
            Assert.IsTrue(
                Regex.IsMatch(tickBody, @"if\s*\(\s*mouse\s*==\s*null\s*\)\s*\{[^}]*RestoreOsCursorIfNeeded\s*\(\s*\)", RegexOptions.Singleline),
                "CelestialManaCursorOverlay.Tick must call RestoreOsCursorIfNeeded() when mouse == null.");

            // Modal & hub pointer ownership pairs
            string[] literalPairFiles =
            {
                "Game/Assets/Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBriefingModalView.cs",
                "Game/Assets/Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBaseUpgradeModalView.cs",
                "Game/Assets/Scripts/Presentation/BaseBuildModeController.cs",
                "Game/Assets/Scripts/Presentation/SecretPlanets/SecretPlanetSceneRuntimeController.cs",
                "Game/Assets/Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs"
            };
            foreach (string rel in literalPairFiles)
            {
                string code = StripCSharpCommentsPreserveStrings(ReadRepoText(rel));
                Assert.IsTrue(
                    Regex.IsMatch(code, @"SetUiPointerRequired\s*\([^,]+,\s*true\s*\)"),
                    $"{rel}: missing SetUiPointerRequired(..., true).");
                Assert.IsTrue(
                    Regex.IsMatch(code, @"SetUiPointerRequired\s*\([^,]+,\s*false\s*\)"),
                    $"{rel}: missing SetUiPointerRequired(..., false).");
            }

            // ArchonBaseRuntimeController.cs supports either dynamic bool sync (anyOpen) or literal true/false pair.
            string archon = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/ArchonBase/ArchonBaseRuntimeController.cs"));
            bool archonLiteralPair = Regex.IsMatch(archon, @"SetUiPointerRequired\s*\([^,]+,\s*true\s*\)")
                && Regex.IsMatch(archon, @"SetUiPointerRequired\s*\([^,]+,\s*false\s*\)");
            bool archonDynamicPair = Regex.IsMatch(archon, @"SetUiPointerRequired\s*\(\s*ArchonModalOwnerId\s*,\s*anyOpen\s*\)");
            Assert.IsTrue(
                archonLiteralPair || archonDynamicPair,
                "ArchonBaseRuntimeController.cs must pair SetUiPointerRequired(ArchonModalOwnerId, ...) for open/close.");

            // FrontierPlanetSurfaceRuntimeController.cs calls ForceUnlockAndShow before handoff callback.
            string frontier = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/FrontierPlanets/FrontierPlanetSurfaceRuntimeController.cs"));
            int unlockIdx = frontier.IndexOf("ForceUnlockAndShow(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(unlockIdx, 0, "FrontierPlanetSurfaceRuntimeController.cs must call ForceUnlockAndShow.");
            int callbackIdx = frontier.IndexOf("cb?.Invoke(", unlockIdx, StringComparison.Ordinal);
            Assert.Greater(callbackIdx, unlockIdx,
                "FrontierPlanetSurfaceRuntimeController.cs must call ForceUnlockAndShow before invoking the handoff callback.");

            // Zero Horizontal/Vertical WrapMode Truncate across Conquest UI files.
            string forbiddenHoriz = "HorizontalWrapMode" + ".Truncate";
            string forbiddenVert = "VerticalWrapMode" + ".Truncate";
            var truncateHits = new List<string>();
            foreach (string rel in ConquestUiRelativePaths)
            {
                string abs = ToAbsPath(rel);
                string[] files = File.Exists(abs)
                    ? new[] { abs }
                    : Directory.GetFiles(abs, "*.cs", SearchOption.AllDirectories);
                foreach (string file in files)
                {
                    string stripped = StripCSharpCommentsPreserveStrings(File.ReadAllText(file, Encoding.UTF8));
                    if (stripped.Contains(forbiddenHoriz) || stripped.Contains(forbiddenVert))
                    {
                        string shortRel = Path.GetRelativePath(ResolveRepoRoot(), file).Replace('\\', '/');
                        truncateHits.Add(shortRel);
                    }
                }
            }
            Assert.IsEmpty(truncateHits,
                "Forbidden WrapMode Truncate found in Conquest UI files:\n" + string.Join("\n", truncateHits));
        }

        [Test]
        public void ConquestUssFiles_AreBalancedZeroBlueNoVarBgAndZeroForbiddenUnicode()
        {
            string[] ussFiles =
            {
                "Game/Assets/Resources/UI/PlanetaryConquestModals.uss",
                "Game/Assets/Resources/UI/TerraNovaBaseAaa.uss"
            };

            var rawBgRx = new Regex(@"(?<![A-Za-z0-9_-])background-color\s*:", RegexOptions.IgnoreCase);
            var propBgRx = new Regex(@"(?<![A-Za-z0-9_-])background-color\s*:\s*([^;!}]+)", RegexOptions.IgnoreCase);
            var blockRx = new Regex(@"([^{}]+)\{([^{}]*)\}");

            foreach (string rel in ussFiles)
            {
                string rawText = ReadRepoText(rel);
                string cssNoComments = StripCssComments(rawText);
                AssertBalancedBraces(cssNoComments, rel);

                int rawCount = rawBgRx.Matches(cssNoComments).Count;
                int matchedCount = 0;
                var blueViolations = new List<string>();

                foreach (Match block in blockRx.Matches(cssNoComments))
                {
                    string selector = Regex.Replace(block.Groups[1].Value, @"\s+", " ").Trim();
                    foreach (Match prop in propBgRx.Matches(block.Groups[2].Value))
                    {
                        matchedCount++;
                        string value = prop.Groups[1].Value.Trim();
                        var (r, g, b, a) = ParseCssColor(value, $"{rel} [{selector}] background-color");
                        float maxRgb = Math.Max(r, Math.Max(g, b));
                        if (a > 0f && maxRgb <= 130f && (b - r) > 3f)
                            blueViolations.Add($"{rel} [{selector}] background-color='{value}' (r={r:0.##}, g={g:0.##}, b={b:0.##}, a={a:0.###}, b-r={b - r:0.##})");
                    }
                }

                Assert.AreEqual(rawCount, matchedCount,
                    $"{rel}: background-color declaration count mismatch (raw={rawCount}, matched={matchedCount}).");
                Assert.IsEmpty(blueViolations,
                    $"{rel}: dark-blue background-color violations found:\n" + string.Join("\n", blueViolations));

                var unicodeViolations = new List<string>();
                for (int i = 0; i < rawText.Length; i++)
                {
                    int cp = char.ConvertToUtf32(rawText, i);
                    if (char.IsSurrogatePair(rawText, i))
                        i++;
                    if (IsForbiddenIconCodePoint(cp) || IsArabicPresentationForm(cp))
                        unicodeViolations.Add($"U+{cp:X4}@{i}");
                }
                Assert.IsEmpty(unicodeViolations,
                    $"{rel}: forbidden Unicode icons/APF found: {string.Join(", ", unicodeViolations)}");
            }
        }
    }
}
