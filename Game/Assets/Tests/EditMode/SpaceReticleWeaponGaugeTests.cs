using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite for the subtle center-reticle weapon gauge rules
    /// (<see cref="SpaceReticleWeaponGaugeState"/>) and static source guards on
    /// <c>SpaceReticleWeaponGaugeView.cs</c> and <c>SpaceFlightHudOverlay.cs</c>.
    /// Zero UnityEngine dependency so it runs identically in Unity EditMode and the standalone Roslyn runner.
    /// </summary>
    public sealed class SpaceReticleWeaponGaugeTests
    {
        private const float Eps = 0.001f;

        private static readonly string[] NewFilesForUnicodeGuard =
        {
            "Scripts/Core/Cosmos/SpaceReticleWeaponGaugeRules.cs",
            "Scripts/Presentation/UI/SpaceReticleWeaponGaugeView.cs",
            "Tests/EditMode/SpaceReticleWeaponGaugeTests.cs"
        };

        private static readonly Regex UnicodeEscapeRegex = new Regex(
            @"\\U([0-9A-Fa-f]{8})|\\u([0-9A-Fa-f]{4})",
            RegexOptions.Compiled);

        private static readonly Regex ArcCallRegex = new Regex(
            @"\b[A-Za-z_][A-Za-z0-9_]*\.Arc\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex ForbiddenUguiRegex = new Regex(
            @"\b(UnityEngine\.UI|Canvas|CanvasGroup|CanvasRenderer|GraphicRaycaster|RectTransform|TMPro|TextMeshPro|TextMeshProUGUI)\b",
            RegexOptions.Compiled);

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    {
                        return direct;
                    }

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetsFile(string relativeFromAssets)
        {
            string full = Path.Combine(
                ResolveGameAssetsRoot(),
                relativeFromAssets.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Expected repository file not found: {relativeFromAssets} ({full})");
            return File.ReadAllText(full);
        }

        private static SpaceReticleGaugeInput MakeIdleFullInput()
        {
            return new SpaceReticleGaugeInput
            {
                LaserChargePercent = 100f,
                LaserOverloaded = false,
                LaserFiring = false,
                LaserFireCadenceRemaining = 0f,
                HasCustomLaserStyle = false,
                LaserStyleR = 0f,
                LaserStyleG = 0f,
                LaserStyleB = 0f,
                MissileChargePercent = 100f,
                MissileReadyShots = 5,
                MissileMaxShots = 5,
                MissileOverloaded = false,
                MissileFireCadenceRemaining = 0f,
                MissileLockActive = false,
                MineChargePercent = 100f,
                MineReadyShots = 7,
                MineMaxShots = 7,
                MineOverloaded = false,
                MineFireCadenceRemaining = 0f,
                MineProximityAlert = false
            };
        }

        private static SpaceReticleGaugeSnapshot Step(
            SpaceReticleWeaponGaugeState state,
            in SpaceReticleGaugeInput input,
            int ticks,
            float dt)
        {
            SpaceReticleGaugeSnapshot snap = default;
            for (int i = 0; i < ticks; i++)
            {
                snap = state.Tick(dt, in input);
            }

            return snap;
        }

        private static string StripCSharpComments(string source)
        {
            char[] chars = source.ToCharArray();
            int len = chars.Length;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = 0; i < len; i++)
            {
                char c = chars[i];
                char next = i + 1 < len ? chars[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n' || c == '\r')
                    {
                        inLineComment = false;
                    }
                    else
                    {
                        chars[i] = ' ';
                    }

                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        chars[i] = ' ';
                        chars[i + 1] = ' ';
                        i++;
                        inBlockComment = false;
                    }
                    else if (c != '\n' && c != '\r')
                    {
                        chars[i] = ' ';
                    }

                    continue;
                }

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"')
                        {
                            i++;
                        }
                        else if (c == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (c == '\\')
                        {
                            i++;
                        }
                        else if (c == '"')
                        {
                            inString = false;
                        }
                    }

                    continue;
                }

                if (inChar)
                {
                    if (c == '\\')
                    {
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }

                    continue;
                }

                if (c == '/' && next == '/')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inLineComment = true;
                }
                else if (c == '/' && next == '*')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inBlockComment = true;
                }
                else if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (c == '$' && next == '@' && i + 2 < len && chars[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '@' && next == '$' && i + 2 < len && chars[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'')
                {
                    inChar = true;
                }
            }

            return new string(chars);
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Method signature not found: {signatureMarker}");

            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Opening brace not found for: {signatureMarker}");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') i++;
                        else if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') i++;
                        else if (c == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (c == '$' && next == '@' && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '@' && next == '$' && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'')
                {
                    inChar = true;
                }
                else if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBrace, i - openBrace + 1);
                    }
                }
            }

            Assert.Fail($"Closing brace not found for: {signatureMarker}");
            return string.Empty;
        }

        private static string ExtractBalancedParens(string source, int openParenIndex)
        {
            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openParenIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') i++;
                        else if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') i++;
                        else if (c == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (c == '$' && next == '@' && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '@' && next == '$' && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'')
                {
                    inChar = true;
                }
                else if (c == '(')
                {
                    depth++;
                }
                else if (c == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openParenIndex, i - openParenIndex + 1);
                    }
                }
            }

            Assert.Fail($"Closing parenthesis not found starting at index {openParenIndex}.");
            return string.Empty;
        }

        private static List<string> SplitTopLevelArgs(string innerArgs)
        {
            var result = new List<string>();
            int start = 0;
            int parenDepth = 0;
            int bracketDepth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = 0; i < innerArgs.Length; i++)
            {
                char c = innerArgs[i];
                char next = i + 1 < innerArgs.Length ? innerArgs[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') i++;
                        else if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') i++;
                        else if (c == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '@' && next == '"') { inString = true; inVerbatim = true; i++; }
                else if (c == '$' && next == '@' && i + 2 < innerArgs.Length && innerArgs[i + 2] == '"') { inString = true; inVerbatim = true; i += 2; }
                else if (c == '@' && next == '$' && i + 2 < innerArgs.Length && innerArgs[i + 2] == '"') { inString = true; inVerbatim = true; i += 2; }
                else if (c == '"') { inString = true; inVerbatim = false; }
                else if (c == '\'') { inChar = true; }
                else if (c == '(') { parenDepth++; }
                else if (c == ')') { parenDepth--; }
                else if (c == '[') { bracketDepth++; }
                else if (c == ']') { bracketDepth--; }
                else if (c == ',' && parenDepth == 0 && bracketDepth == 0)
                {
                    result.Add(innerArgs.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }

            string tail = innerArgs.Substring(start).Trim();
            if (tail.Length > 0)
            {
                result.Add(tail);
            }

            return result;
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
            {
                return true;
            }

            return false;
        }

        private static void CollectForbiddenIconsInCode(string fileName, string sourceNoComments, List<string> violations)
        {
            string[] lines = sourceNoComments.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (line[i] == '\'')
                    {
                        int end = i + 1;
                        while (end < len)
                        {
                            if (line[end] == '\\') { end += 2; continue; }
                            if (line[end] == '\'') { end++; break; }
                            end++;
                        }

                        string charBody = end > i + 1 ? line.Substring(i + 1, Math.Max(0, end - i - 2)) : string.Empty;
                        CheckBodyForForbiddenIcons(fileName, lineIdx + 1, charBody, checkEscapes: true, violations);
                        i = end;
                        continue;
                    }

                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (isVerbatim)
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
                        CheckBodyForForbiddenIcons(fileName, lineIdx + 1, body, checkEscapes: !isVerbatim, violations);
                        i = j;
                        continue;
                    }

                    i++;
                }
            }
        }

        private static void CheckBodyForForbiddenIcons(
            string fileName,
            int lineNumber,
            string body,
            bool checkEscapes,
            List<string> violations)
        {
            for (int k = 0; k < body.Length; k++)
            {
                int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                    ? char.ConvertToUtf32(body, k++)
                    : body[k];
                if (IsForbiddenIconCodePoint(cp))
                {
                    violations.Add($"{fileName}:{lineNumber} U+{cp:X4}");
                    return;
                }
            }

            if (checkEscapes)
            {
                foreach (Match m in UnicodeEscapeRegex.Matches(body))
                {
                    string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    int cp = Convert.ToInt32(hex, 16);
                    if (IsForbiddenIconCodePoint(cp))
                    {
                        violations.Add($"{fileName}:{lineNumber} escaped U+{cp:X4}");
                        return;
                    }
                }
            }
        }

        private static void AssertHueOrder(float origA, float origB, float resA, float resB, string label)
        {
            if (origA > origB + 0.01f)
            {
                Assert.GreaterOrEqual(resA, resB, $"{label}: expected hue ordering preserved ({origA} > {origB} -> {resA} vs {resB}).");
            }
            else if (origB > origA + 0.01f)
            {
                Assert.GreaterOrEqual(resB, resA, $"{label}: expected hue ordering preserved ({origB} > {origA} -> {resB} vs {resA}).");
            }
        }

        [Test]
        public void IdleFull_FadesOutAfterLinger_AndStopsRepainting()
        {
            var state = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput idle = MakeIdleFullInput();

            SpaceReticleGaugeSnapshot first = state.Tick(0.016f, in idle);
            Assert.AreEqual(1f, first.Laser.Display01, Eps, "Frame 1 must initialize Display01 cleanly at full.");
            Assert.AreEqual(1f, first.Laser.Ghost01, Eps, "Frame 1 must initialize Ghost01 cleanly at full.");
            Assert.AreEqual(1f, first.Missiles.Display01, Eps);
            Assert.AreEqual(1f, first.Mines.Display01, Eps);

            // Brief dip wakes laser and returning to full starts the linger window before fading out.
            SpaceReticleGaugeInput dipped = idle;
            dipped.LaserChargePercent = 82f;
            SpaceReticleGaugeSnapshot duringDip = Step(state, in dipped, 4, 0.05f);
            Assert.IsTrue(duringDip.Laser.Visible, "Laser gauge must wake while below FullThreshold.");

            SpaceReticleGaugeSnapshot refillSnap = state.Tick(0.05f, in idle);
            Assert.IsTrue(refillSnap.Laser.Visible, "Laser gauge must remain visible during linger after refill.");
            Assert.Greater(refillSnap.Laser.ReadyFlash01, 0f, "Refilling to full should trigger ReadyFlash01.");

            int fadeTicks = (int)Math.Ceiling((SpaceReticleWeaponGaugeState.DefaultLingerSeconds + 3.5f) / 0.05f);
            SpaceReticleGaugeSnapshot settled = Step(state, in idle, fadeTicks, 0.05f);

            Assert.AreEqual(0f, settled.Laser.Opacity01, Eps);
            Assert.AreEqual(0f, settled.Missiles.Opacity01, Eps);
            Assert.AreEqual(0f, settled.Mines.Opacity01, Eps);
            Assert.IsFalse(settled.AnyVisible, "No reticle gauge channel should stay visible once linger and fade expire.");
            Assert.IsFalse(settled.NeedsRepaint, "Fully hidden idle gauges must stop requesting repaints.");
        }

        [Test]
        public void LaserFiring_DrainsSmoothly_LeavesGhostWake_AndFormatsPercent()
        {
            var state = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput idle = MakeIdleFullInput();
            state.Tick(0.016f, in idle);

            SpaceReticleGaugeInput firing = idle;
            firing.LaserFiring = true;
            firing.LaserChargePercent = 26f;

            SpaceReticleGaugeSnapshot snap = state.Tick(0.05f, in firing);
            Assert.IsTrue(snap.Laser.IsFiring, "Laser channel must report IsFiring when firing and not overloaded.");
            Assert.IsTrue(snap.Laser.Visible, "Laser channel must be visible while firing.");
            Assert.IsTrue(snap.AnyVisible);
            Assert.IsTrue(snap.NeedsRepaint);
            Assert.AreEqual(0.26f, snap.Laser.Charge01, Eps);
            Assert.AreEqual(26, snap.Laser.ChargePercentRounded);
            Assert.AreEqual("26%", snap.Laser.PercentText);
            Assert.Less(snap.Laser.Display01, 1f, "Display01 must begin draining toward 0.26.");
            Assert.Greater(snap.Laser.Display01, 0.26f, "Display01 must lag smoothly instead of snapping immediately.");
            Assert.Greater(snap.Laser.Ghost01, snap.Laser.Display01, "Ghost01 wake must trail above Display01 while draining.");
            Assert.Greater(snap.Laser.Opacity01, 0f);
        }

        [Test]
        public void LaserLowAndOverload_SetsWarningAndPulseColors()
        {
            var state = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput idle = MakeIdleFullInput();
            state.Tick(0.016f, in idle);

            SpaceReticleGaugeInput low = idle;
            low.LaserChargePercent = 20f;
            SpaceReticleGaugeSnapshot lowSnap = Step(state, in low, 6, 0.05f);

            Assert.IsTrue(lowSnap.Laser.IsLow, "Laser at 20% must set IsLow (below 25% LowThreshold).");
            Assert.IsFalse(lowSnap.Laser.IsOverloaded);
            Assert.IsTrue(lowSnap.Laser.Visible);
            Assert.AreEqual(1.00f, lowSnap.Laser.ColorR, 0.05f, "Low warning tint should be amber.");
            Assert.AreEqual(0.56f, lowSnap.Laser.ColorG, 0.08f, "Low warning tint should be amber.");
            Assert.AreEqual(0.14f, lowSnap.Laser.ColorB, 0.08f, "Low warning tint should be amber.");

            SpaceReticleGaugeInput overloaded = idle;
            overloaded.LaserChargePercent = 100f;
            overloaded.LaserOverloaded = true;
            overloaded.LaserFiring = true;

            float minPulse = float.MaxValue;
            float maxPulse = float.MinValue;
            float minGreen = float.MaxValue;
            float maxGreen = float.MinValue;
            SpaceReticleGaugeSnapshot overloadSnap = default;
            for (int i = 0; i < 20; i++)
            {
                overloadSnap = state.Tick(0.05f, in overloaded);
                Assert.IsTrue(overloadSnap.Laser.IsOverloaded);
                Assert.IsFalse(overloadSnap.Laser.IsFiring, "Overloaded laser must not report IsFiring.");
                Assert.IsTrue(overloadSnap.Laser.Visible, "Overloaded laser must stay visible even at 100%.");
                Assert.GreaterOrEqual(overloadSnap.Laser.ColorR, 0.95f, "Overload tint must stay crimson-amber.");
                Assert.LessOrEqual(overloadSnap.Laser.ColorB, 0.25f, "Overload tint must stay crimson-amber.");
                Assert.GreaterOrEqual(overloadSnap.Laser.Pulse01, 0f);
                Assert.LessOrEqual(overloadSnap.Laser.Pulse01, 1f);
                minPulse = Math.Min(minPulse, overloadSnap.Laser.Pulse01);
                maxPulse = Math.Max(maxPulse, overloadSnap.Laser.Pulse01);
                minGreen = Math.Min(minGreen, overloadSnap.Laser.ColorG);
                maxGreen = Math.Max(maxGreen, overloadSnap.Laser.ColorG);
            }

            Assert.Greater(maxPulse - minPulse, 0.5f, "Overload Pulse01 must vary smoothly over time.");
            Assert.Greater(maxGreen - minGreen, 0.20f, "Overload tint must pulse between crimson and amber.");

            int fadeTicks = (int)Math.Ceiling((SpaceReticleWeaponGaugeState.DefaultLingerSeconds + 3.5f) / 0.05f);
            SpaceReticleGaugeSnapshot cleared = Step(state, in idle, fadeTicks, 0.05f);
            Assert.IsFalse(cleared.Laser.IsOverloaded);
            Assert.IsFalse(cleared.Laser.Visible, "Once overload clears at 100% and linger expires, laser gauge should hide.");
            Assert.AreEqual(0f, cleared.Laser.Opacity01, Eps);
        }

        [Test]
        public void PerShipLaserStyle_PreservesCustomHue_AndFallsBackToCyan()
        {
            SpaceReticleWeaponGaugeState.ResolveLaserColor(false, 1f, 0.1f, 0.1f, out float defR, out float defG, out float defB);
            Assert.AreEqual(0.22f, defR, Eps);
            Assert.AreEqual(0.94f, defG, Eps);
            Assert.AreEqual(1.00f, defB, Eps);

            // Synthetic very dark saturated indigo/violet style must be lifted for legibility while preserving b > r > g.
            SpaceReticleWeaponGaugeState.ResolveLaserColor(true, 0.12f, 0.02f, 0.24f, out float darkR, out float darkG, out float darkB);
            float darkMax = Math.Max(darkR, Math.Max(darkG, darkB));
            Assert.GreaterOrEqual(darkMax, 0.849f, "Dark custom laser color must be lifted toward >= 0.85 for dark-space legibility.");
            Assert.Greater(darkB, darkR, "Dark custom color must keep dominant blue channel.");
            Assert.Greater(darkR, darkG, "Dark custom color must keep secondary red > green ordering.");

            IReadOnlyList<PlayableShipLaserStyle> styles = PlayableShipCatalog.GetAllLaserStyles();
            Assert.IsNotNull(styles);
            Assert.GreaterOrEqual(styles.Count, 13, "Expected all PlayableShipCatalog laser styles.");

            for (int i = 0; i < styles.Count; i++)
            {
                PlayableShipLaserStyle st = styles[i];
                SpaceReticleWeaponGaugeState.ResolveLaserColor(
                    true, st.PrimaryR, st.PrimaryG, st.PrimaryB,
                    out float r, out float g, out float b);

                Assert.GreaterOrEqual(r, 0f, st.ShipId);
                Assert.LessOrEqual(r, 1f, st.ShipId);
                Assert.GreaterOrEqual(g, 0f, st.ShipId);
                Assert.LessOrEqual(g, 1f, st.ShipId);
                Assert.GreaterOrEqual(b, 0f, st.ShipId);
                Assert.LessOrEqual(b, 1f, st.ShipId);

                float liftedMax = Math.Max(r, Math.Max(g, b));
                Assert.GreaterOrEqual(liftedMax, 0.849f, $"Ship style {st.ShipId} must stay legible against space.");

                AssertHueOrder(st.PrimaryR, st.PrimaryG, r, g, st.ShipId + " (R vs G)");
                AssertHueOrder(st.PrimaryR, st.PrimaryB, r, b, st.ShipId + " (R vs B)");
                AssertHueOrder(st.PrimaryG, st.PrimaryB, g, b, st.ShipId + " (G vs B)");
            }

            // Confirm custom style flows into Laser snapshot color during Tick.
            var state = new SpaceReticleWeaponGaugeState();
            PlayableShipLaserStyle solar = PlayableShipCatalog.ResolveLaserStyle("ship_anu_solar_interceptor");
            SpaceReticleGaugeInput input = MakeIdleFullInput();
            input.HasCustomLaserStyle = true;
            input.LaserStyleR = solar.PrimaryR;
            input.LaserStyleG = solar.PrimaryG;
            input.LaserStyleB = solar.PrimaryB;
            input.LaserChargePercent = 70f;

            SpaceReticleGaugeSnapshot snap = state.Tick(0.05f, in input);
            Assert.Greater(snap.Laser.ColorR, snap.Laser.ColorG);
            Assert.Greater(snap.Laser.ColorG, snap.Laser.ColorB);
        }

        [Test]
        public void MissilesAndMines_DetectDiscreteShotDrop_AndCadenceWindow()
        {
            // Discrete missile shot drop (100 -> 80, ReadyShots 5 -> 4) with FireCadenceRemaining == 0.
            var mDropState = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput idle = MakeIdleFullInput();
            mDropState.Tick(0.016f, in idle);

            SpaceReticleGaugeInput mDrop = idle;
            mDrop.MissileChargePercent = 80f;
            mDrop.MissileReadyShots = 4;
            mDrop.MissileFireCadenceRemaining = 0f;

            SpaceReticleGaugeSnapshot mDropSnap = mDropState.Tick(0.02f, in mDrop);
            Assert.IsTrue(mDropSnap.Missiles.IsFiring, "Discrete missile drop must trigger IsFiring even when cadence is 0.");
            Assert.Greater(mDropSnap.Missiles.Kick01, 0f, "Discrete missile drop must trigger Kick01 recoil.");
            Assert.Greater(mDropSnap.Missiles.Ghost01, mDropSnap.Missiles.Display01, "Discrete missile drop must leave ghost wake.");
            Assert.IsTrue(mDropSnap.Missiles.Visible);
            Assert.AreEqual("80%", mDropSnap.Missiles.PercentText);

            // Discrete mine shot drop (100 -> 85.7, ReadyShots 7 -> 6) with FireCadenceRemaining == 0.
            var mineDropState = new SpaceReticleWeaponGaugeState();
            mineDropState.Tick(0.016f, in idle);

            SpaceReticleGaugeInput mineDrop = idle;
            mineDrop.MineChargePercent = 85.7f;
            mineDrop.MineReadyShots = 6;
            mineDrop.MineFireCadenceRemaining = 0f;

            SpaceReticleGaugeSnapshot mineDropSnap = mineDropState.Tick(0.02f, in mineDrop);
            Assert.IsTrue(mineDropSnap.Mines.IsFiring, "Discrete mine drop must trigger IsFiring even when cadence is 0.");
            Assert.Greater(mineDropSnap.Mines.Kick01, 0f, "Discrete mine drop must trigger Kick01 recoil.");
            Assert.Greater(mineDropSnap.Mines.Ghost01, mineDropSnap.Mines.Display01, "Discrete mine drop must leave ghost wake.");
            Assert.IsTrue(mineDropSnap.Mines.Visible);

            // Cadence window detection with unchanged charge/shots.
            var cadState = new SpaceReticleWeaponGaugeState();
            cadState.Tick(0.016f, in idle);

            SpaceReticleGaugeInput cadInput = idle;
            cadInput.MissileFireCadenceRemaining = 0.18f;
            cadInput.MineFireCadenceRemaining = 0.22f;

            SpaceReticleGaugeSnapshot cadSnap = cadState.Tick(0.02f, in cadInput);
            Assert.IsTrue(cadSnap.Missiles.IsFiring, "Active missile cadence window must trigger IsFiring.");
            Assert.Greater(cadSnap.Missiles.Kick01, 0f);
            Assert.IsTrue(cadSnap.Mines.IsFiring, "Active mine cadence window must trigger IsFiring.");
            Assert.Greater(cadSnap.Mines.Kick01, 0f);

            // MissileLockActive keeps right crescent visible even at 100% full charge.
            var lockState = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput lockInput = idle;
            lockInput.MissileLockActive = true;
            SpaceReticleGaugeSnapshot lockSnap = Step(lockState, in lockInput, 10, 0.05f);
            Assert.IsTrue(lockSnap.Missiles.Visible, "MissileLockActive must keep the missile crescent visible at 100%.");
            Assert.Greater(lockSnap.Missiles.Opacity01, 0f);
            Assert.IsFalse(lockSnap.Missiles.IsFiring);
            Assert.IsTrue(lockSnap.NeedsRepaint);
        }

        [Test]
        public void MinesMicroArc_StaysHiddenWhenFullAndIdle_AndShowsOnUseOrAlert()
        {
            var state = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput idle = MakeIdleFullInput();

            SpaceReticleGaugeSnapshot idleSnap = Step(state, in idle, 12, 0.05f);
            Assert.IsFalse(idleSnap.Mines.Visible, "Mines micro-arc must stay hidden when full and idle.");
            Assert.AreEqual(0f, idleSnap.Mines.Opacity01, Eps);

            // Shows when below FullThreshold (99.5%).
            SpaceReticleGaugeInput partial = idle;
            partial.MineChargePercent = 98.5f;
            SpaceReticleGaugeSnapshot partialSnap = state.Tick(0.05f, in partial);
            Assert.IsTrue(partialSnap.Mines.Visible, "Mines micro-arc must show when charge < 99.5%.");
            Assert.Greater(partialSnap.Mines.Opacity01, 0f);

            // Shows when firing.
            var fireState = new SpaceReticleWeaponGaugeState();
            fireState.Tick(0.016f, in idle);
            SpaceReticleGaugeInput firing = idle;
            firing.MineFireCadenceRemaining = 0.2f;
            SpaceReticleGaugeSnapshot fireSnap = fireState.Tick(0.05f, in firing);
            Assert.IsTrue(fireSnap.Mines.Visible, "Mines micro-arc must show when firing.");
            Assert.IsTrue(fireSnap.Mines.IsFiring);

            // Shows on MineProximityAlert even at 100%.
            var alertState = new SpaceReticleWeaponGaugeState();
            alertState.Tick(0.016f, in idle);
            SpaceReticleGaugeInput alert = idle;
            alert.MineProximityAlert = true;
            SpaceReticleGaugeSnapshot alertSnap = alertState.Tick(0.05f, in alert);
            Assert.IsTrue(alertSnap.Mines.Visible, "Mines micro-arc must show on MineProximityAlert even at 100%.");
            Assert.IsTrue(alertSnap.Mines.IsAlert);

            // Shows on MineOverloaded even at 100%.
            var overloadState = new SpaceReticleWeaponGaugeState();
            overloadState.Tick(0.016f, in idle);
            SpaceReticleGaugeInput overloaded = idle;
            overloaded.MineOverloaded = true;
            SpaceReticleGaugeSnapshot overloadSnap = overloadState.Tick(0.05f, in overloaded);
            Assert.IsTrue(overloadSnap.Mines.Visible, "Mines micro-arc must show on MineOverloaded even at 100%.");
            Assert.IsTrue(overloadSnap.Mines.IsOverloaded);
        }

        [Test]
        public void FormatPercentText_ClampsBounds_PureAscii()
        {
            Assert.AreEqual("0%", SpaceReticleWeaponGaugeState.FormatPercentText(-0.5f));
            Assert.AreEqual("0%", SpaceReticleWeaponGaugeState.FormatPercentText(0f));
            Assert.AreEqual("26%", SpaceReticleWeaponGaugeState.FormatPercentText(0.26f));
            Assert.AreEqual("100%", SpaceReticleWeaponGaugeState.FormatPercentText(1f));
            Assert.AreEqual("100%", SpaceReticleWeaponGaugeState.FormatPercentText(1.8f));

            for (int pct = 0; pct <= 100; pct++)
            {
                string formatted = SpaceReticleWeaponGaugeState.FormatPercentText(pct / 100f);
                Assert.AreEqual(pct + "%", formatted);
                Assert.IsTrue(formatted.EndsWith("%", StringComparison.Ordinal));
                for (int i = 0; i < formatted.Length - 1; i++)
                {
                    char c = formatted[i];
                    Assert.IsTrue(c >= '0' && c <= '9', $"Percent text must contain pure ASCII digits + '%', got '{formatted}'.");
                }

                string cached = SpaceReticleWeaponGaugeState.FormatPercentText(pct / 100f);
                Assert.AreSame(formatted, cached, "FormatPercentText should return cached strings without allocating.");
            }
        }

        [Test]
        public void SourceGuard_ReticleGaugeViewAndHudOverlay_RespectInvariantsAndZeroUnicode()
        {
            string viewRaw = ReadAssetsFile("Scripts/Presentation/UI/SpaceReticleWeaponGaugeView.cs");
            string viewNoComments = StripCSharpComments(viewRaw);

            StringAssert.Contains("PickingMode.Ignore", viewNoComments,
                "SpaceReticleWeaponGaugeView must keep PickingMode.Ignore so it never blocks pointer input.");
            StringAssert.DoesNotContain("Shader.Find", viewNoComments,
                "SpaceReticleWeaponGaugeView must not call Shader.Find (pure UI Toolkit Painter2D).");

            Match uguiMatch = ForbiddenUguiRegex.Match(viewNoComments);
            Assert.IsFalse(uguiMatch.Success,
                $"SpaceReticleWeaponGaugeView must not reference uGUI types; found '{uguiMatch.Value}'.");

            MatchCollection arcCalls = ArcCallRegex.Matches(viewNoComments);
            Assert.GreaterOrEqual(arcCalls.Count, 3,
                "SpaceReticleWeaponGaugeView must render vector arcs via Painter2D Arc(...).");
            StringAssert.Contains("ArcDirection.Clockwise", viewNoComments,
                "SpaceReticleWeaponGaugeView must specify explicit ArcDirection.Clockwise.");
            StringAssert.Contains("ArcDirection.CounterClockwise", viewNoComments,
                "SpaceReticleWeaponGaugeView must specify explicit ArcDirection.CounterClockwise.");
            foreach (Match m in arcCalls)
            {
                int openParen = m.Index + m.Length - 1;
                string args = ExtractBalancedParens(viewNoComments, openParen);
                List<string> argList = SplitTopLevelArgs(args.Substring(1, args.Length - 2));
                string callName = m.Value.Substring(0, m.Value.Length - 1);
                Assert.AreEqual(5, argList.Count,
                    $"Every Painter2D Arc call must pass an explicit 5th ArcDirection argument; offending call: {callName}{args}");
                string dirArg = argList[4].Trim();
                bool isExplicitEnum = dirArg == "ArcDirection.Clockwise" || dirArg == "ArcDirection.CounterClockwise";
                bool isTypedParam = Regex.IsMatch(dirArg, @"^[A-Za-z_][A-Za-z0-9_]*$")
                    && Regex.IsMatch(viewNoComments, @"\bArcDirection\s+" + Regex.Escape(dirArg) + @"\b");
                Assert.IsTrue(isExplicitEnum || isTypedParam,
                    $"Every Painter2D Arc call must pass an explicit ArcDirection value or typed ArcDirection parameter; offending call: {callName}{args}");
            }

            string updateFromBody = ExtractMethodBody(viewNoComments, "public void UpdateFrom(");
            StringAssert.Contains("MarkDirtyRepaint()", updateFromBody,
                "SpaceReticleWeaponGaugeView.UpdateFrom must trigger MarkDirtyRepaint() on the arc canvas.");
            int needsRepaintIdx = updateFromBody.IndexOf("NeedsRepaint", StringComparison.Ordinal);
            int dirtyIdx = updateFromBody.IndexOf("MarkDirtyRepaint()", StringComparison.Ordinal);
            Assert.GreaterOrEqual(needsRepaintIdx, 0,
                "MarkDirtyRepaint() must be gated strictly on snapshot.NeedsRepaint.");
            Assert.Less(needsRepaintIdx, dirtyIdx,
                "snapshot.NeedsRepaint check must gate the MarkDirtyRepaint() call.");

            string hudRaw = ReadAssetsFile("Scripts/Presentation/UI/SpaceFlightHudOverlay.cs");
            string hudNoComments = StripCSharpComments(hudRaw);

            StringAssert.Contains("SpaceCrosshairArt", hudNoComments,
                "SpaceFlightHudOverlay must preserve SpaceCrosshairArt.");
            StringAssert.Contains("MothershipLoadoutSystem.CrosshairResourcePath", hudNoComments,
                "SpaceFlightHudOverlay must preserve MothershipLoadoutSystem.CrosshairResourcePath.");
            StringAssert.Contains("_reticleWeaponGauge", hudNoComments,
                "SpaceFlightHudOverlay must mount _reticleWeaponGauge.");

            string refreshBody = ExtractMethodBody(hudNoComments, "private void RefreshTacticalCombatOverlay(");
            StringAssert.DoesNotContain("SetHudContinuousLaserHold", refreshBody,
                "RefreshTacticalCombatOverlay must remain read-only and never call SetHudContinuousLaserHold.");
            StringAssert.DoesNotContain("TryConsumeShot", refreshBody,
                "RefreshTacticalCombatOverlay must remain read-only and never call TryConsumeShot.");

            var violations = new List<string>();
            foreach (string rel in NewFilesForUnicodeGuard)
            {
                string stripped = StripCSharpComments(ReadAssetsFile(rel));
                CollectForbiddenIconsInCode(Path.GetFileName(rel), stripped, violations);
            }

            Assert.IsEmpty(violations,
                "Forbidden Unicode emoji/icon glyph(s) found in new reticle gauge files:\n" + string.Join("\n", violations));
        }

        private static SpaceReticleGaugeChannelSnapshot SelectChannel(in SpaceReticleGaugeSnapshot snap, int channelIndex)
        {
            if (channelIndex == 0) return snap.Laser;
            if (channelIndex == 1) return snap.Missiles;
            return snap.Mines;
        }

        private static void SetChannelCharge(ref SpaceReticleGaugeInput input, int channelIndex, float chargePercent)
        {
            if (channelIndex == 0)
            {
                input.LaserChargePercent = chargePercent;
            }
            else if (channelIndex == 1)
            {
                input.MissileChargePercent = chargePercent;
            }
            else
            {
                input.MineChargePercent = chargePercent;
            }
        }

        private static void AssertPassiveRechargeNeverStalls(
            string label,
            int channelIndex,
            float ratePercentPerSec,
            float fps)
        {
            var state = new SpaceReticleWeaponGaugeState();
            float dt = 1f / fps;
            SpaceReticleGaugeInput input = MakeIdleFullInput();
            input.MissileReadyShots = 2;
            input.MineReadyShots = 3;
            SetChannelCharge(ref input, channelIndex, 50f);

            // Warm up until the channel is fully faded in, settled at 50%, and idle (NeedsRepaint == false).
            int warmupTicks = (int)Math.Ceiling(2.5f * fps);
            SpaceReticleGaugeSnapshot warm = Step(state, in input, warmupTicks, dt);
            SpaceReticleGaugeChannelSnapshot warmCh = SelectChannel(in warm, channelIndex);
            Assert.IsTrue(warmCh.Visible, $"{label}: channel must be visible after warmup at 50%.");
            Assert.AreEqual(1f, warmCh.Opacity01, Eps, $"{label}: Opacity01 must settle at 1 before recharge test.");
            Assert.AreEqual(0.5f, warmCh.Display01, 0.0005f, $"{label}: Display01 must settle at 0.5 before recharge test.");
            Assert.AreEqual(0f, warmCh.ReadyFlash01, Eps, $"{label}: ReadyFlash01 must settle before recharge test.");
            Assert.AreEqual(0f, warmCh.Kick01, Eps, $"{label}: Kick01 must settle before recharge test.");
            Assert.IsFalse(warm.NeedsRepaint, $"{label}: settled warmup must stop requesting repaints.");

            int maxTicks = (int)Math.Ceiling(((50f / ratePercentPerSec) + 2.0f) * fps);
            float elapsed = 0f;
            float lastPaintedDisplay = warmCh.Display01;
            float lastMidPaintedDisplay = warmCh.Display01;
            bool midStarted = false;
            int midPaintedFrames = 0;
            int midSilentRun = 0;
            int maxMidSilentRun = 0;
            float maxMidPaintedGap = 0f;
            bool reachedFull = false;

            for (int i = 0; i < maxTicks; i++)
            {
                elapsed += dt;
                float charge = Math.Min(100f, 50f + ratePercentPerSec * elapsed);
                SetChannelCharge(ref input, channelIndex, charge);

                SpaceReticleGaugeSnapshot snap = state.Tick(dt, in input);
                SpaceReticleGaugeChannelSnapshot ch = SelectChannel(in snap, channelIndex);

                if (snap.NeedsRepaint)
                {
                    lastPaintedDisplay = ch.Display01;
                }

                if (charge >= 52f && charge <= 98f)
                {
                    Assert.IsTrue(ch.Visible, $"{label}: channel must remain visible during recharge at {charge:F2}%.");
                    Assert.IsFalse(ch.IsFiring, $"{label}: passive recharge must not report IsFiring.");
                    Assert.IsFalse(ch.IsOverloaded, $"{label}: passive recharge must not report IsOverloaded.");
                    Assert.IsFalse(ch.IsAlert, $"{label}: passive recharge must not report IsAlert.");

                    if (!midStarted)
                    {
                        midStarted = true;
                        lastMidPaintedDisplay = lastPaintedDisplay;
                    }

                    if (snap.NeedsRepaint)
                    {
                        float gap = ch.Display01 - lastMidPaintedDisplay;
                        if (gap > maxMidPaintedGap)
                        {
                            maxMidPaintedGap = gap;
                        }

                        lastMidPaintedDisplay = ch.Display01;
                        midPaintedFrames++;
                        midSilentRun = 0;
                    }
                    else
                    {
                        midSilentRun++;
                        if (midSilentRun > maxMidSilentRun)
                        {
                            maxMidSilentRun = midSilentRun;
                        }
                    }
                }

                if (charge >= 100f && ch.Display01 >= 1f - 0.0001f)
                {
                    reachedFull = true;
                    break;
                }
            }

            Assert.IsTrue(reachedFull, $"{label}: passive recharge should reach Display01 == 1.0.");
            Assert.GreaterOrEqual(midPaintedFrames, 300,
                $"{label}: passive recharge must keep emitting NeedsRepaint frames instead of stalling (got {midPaintedFrames}).");
            Assert.LessOrEqual(maxMidSilentRun, 6,
                $"{label}: passive recharge must not stall for many consecutive frames (max silent run {maxMidSilentRun}).");
            Assert.LessOrEqual(maxMidPaintedGap, 0.003f,
                $"{label}: last-painted Display01 must advance smoothly without large jumps (max gap {maxMidPaintedGap:F5}).");
            Assert.AreEqual(1f, lastPaintedDisplay, 0.0006f,
                $"{label}: last-painted Display01 must reach 1.0 cleanly.");
        }

        private static void AssertFadeOutTailSmooth(float fps)
        {
            string label = $"FadeOut @ {fps:F0} FPS";
            var state = new SpaceReticleWeaponGaugeState();
            float dt = 1f / fps;
            SpaceReticleGaugeInput idle = MakeIdleFullInput();
            state.Tick(dt, in idle);

            // Wake laser at 100% via LaserFiring (no charge dip -> ReadyFlash01 stays 0) while missiles/mines stay hidden.
            SpaceReticleGaugeInput firing = idle;
            firing.LaserFiring = true;
            int warmupTicks = (int)Math.Ceiling(2.0f * fps);
            SpaceReticleGaugeSnapshot warm = Step(state, in firing, warmupTicks, dt);
            Assert.IsTrue(warm.Laser.Visible, $"{label}: laser must be visible after firing warmup.");
            Assert.AreEqual(1f, warm.Laser.Opacity01, Eps, $"{label}: laser Opacity01 must start at 1.0.");
            Assert.AreEqual(0f, warm.Laser.ReadyFlash01, 0f, $"{label}: ReadyFlash01 must remain 0 without a charge dip.");
            Assert.AreEqual(0f, warm.Laser.Kick01, 0f, $"{label}: Kick01 must finish decaying during warmup.");
            Assert.IsFalse(warm.Missiles.Visible, $"{label}: missiles must remain hidden.");
            Assert.IsFalse(warm.Mines.Visible, $"{label}: mines must remain hidden.");

            // Return to full and wait until linger ends and fade-out begins.
            int waitTicks = (int)Math.Ceiling((SpaceReticleWeaponGaugeState.DefaultLingerSeconds + 1.5f) * fps);
            bool fadeStarted = false;
            SpaceReticleGaugeSnapshot fadeSnap = default;
            for (int i = 0; i < waitTicks; i++)
            {
                fadeSnap = state.Tick(dt, in idle);
                if (fadeSnap.Laser.Opacity01 < 1f)
                {
                    fadeStarted = true;
                    break;
                }
            }

            Assert.IsTrue(fadeStarted, $"{label}: fade-out must start after linger expires.");
            Assert.AreEqual(1f, fadeSnap.Laser.Display01, 0.0001f, $"{label}: Display01 must be settled at 1.0.");
            Assert.AreEqual(0f, fadeSnap.Laser.ReadyFlash01, Eps, $"{label}: ReadyFlash01 must be settled before fade-out.");
            Assert.AreEqual(0f, fadeSnap.Laser.Kick01, Eps, $"{label}: Kick01 must be settled before fade-out.");

            float lastPaintedOpacity = fadeSnap.NeedsRepaint ? fadeSnap.Laser.Opacity01 : 1f;
            float lastNonZeroPaintedOpacity = lastPaintedOpacity;
            float maxTailPaintedStep = 0f;
            int tailPaintedFrames = 0;

            int maxFadeTicks = (int)Math.Ceiling(5.0f * fps);
            SpaceReticleGaugeSnapshot snap = fadeSnap;
            for (int i = 0; i < maxFadeTicks && snap.Laser.Visible; i++)
            {
                snap = state.Tick(dt, in idle);
                if (snap.NeedsRepaint)
                {
                    float nextOpacity = snap.Laser.Opacity01;
                    float step = lastPaintedOpacity - nextOpacity;
                    if (lastPaintedOpacity <= 0.08f)
                    {
                        if (step > maxTailPaintedStep)
                        {
                            maxTailPaintedStep = step;
                        }

                        tailPaintedFrames++;
                    }

                    if (nextOpacity > 0f)
                    {
                        lastNonZeroPaintedOpacity = nextOpacity;
                    }

                    lastPaintedOpacity = nextOpacity;
                }
            }

            Assert.IsFalse(snap.Laser.Visible, $"{label}: laser must finish fading to hidden.");
            Assert.AreEqual(0f, snap.Laser.Opacity01, 0f, $"{label}: final Opacity01 must be exactly 0.");
            Assert.AreEqual(0f, lastPaintedOpacity, 0f, $"{label}: final transition to hidden must emit NeedsRepaint.");
            Assert.LessOrEqual(lastNonZeroPaintedOpacity, SpaceReticleWeaponGaugeState.VisibilityEpsilon + 0.001f,
                $"{label}: fade-out tail must keep repainting down near VisibilityEpsilon instead of freezing (last nonzero painted opacity {lastNonZeroPaintedOpacity:F5}).");
            Assert.Less(maxTailPaintedStep, 0.005f,
                $"{label}: fade-out tail painted opacity step must stay smooth (max step {maxTailPaintedStep:F5}).");
            Assert.GreaterOrEqual(tailPaintedFrames, 15,
                $"{label}: fade-out tail must emit smooth repaint frames down to 0 (got {tailPaintedFrames}).");

            SpaceReticleGaugeSnapshot settled = state.Tick(dt, in idle);
            Assert.IsFalse(settled.AnyVisible, $"{label}: all channels must remain hidden once faded out.");
            Assert.IsFalse(settled.NeedsRepaint, $"{label}: settled hidden state must not keep requesting repaints.");
        }

        [Test]
        public void PassiveRecharge_AtHighFps_NeverStallsNeedsRepaint_AndReachesFull()
        {
            AssertPassiveRechargeNeverStalls("Laser 12.5%/s @ 240 FPS", channelIndex: 0, ratePercentPerSec: 12.5f, fps: 240f);
            AssertPassiveRechargeNeverStalls("Missiles 10%/s @ 240 FPS", channelIndex: 1, ratePercentPerSec: 10.0f, fps: 240f);
            AssertPassiveRechargeNeverStalls("Mines 8%/s @ 240 FPS", channelIndex: 2, ratePercentPerSec: 8.0f, fps: 240f);
            AssertPassiveRechargeNeverStalls("Laser 12.5%/s @ 300 FPS", channelIndex: 0, ratePercentPerSec: 12.5f, fps: 300f);
        }

        [Test]
        public void FadeOutTail_At60And240Fps_RepaintsSmoothlyToZero()
        {
            AssertFadeOutTailSmooth(60f);
            AssertFadeOutTailSmooth(240f);
        }

        [Test]
        public void Tick_AcrossActiveAndIdlePhases_ZeroManagedAllocations()
        {
            var state = new SpaceReticleWeaponGaugeState();
            SpaceReticleGaugeInput idle = MakeIdleFullInput();
            SpaceReticleGaugeInput active = idle;
            active.HasCustomLaserStyle = true;
            active.LaserStyleR = 0.9f;
            active.LaserStyleG = 0.4f;
            active.LaserStyleB = 0.2f;
            float dt = 1f / 240f;

            // Warm up all code paths and percent cache before measuring.
            for (int i = 0; i < 200; i++)
            {
                active.LaserChargePercent = (i * 0.5f) % 100f;
                active.MissileChargePercent = ((i * 0.4f) + 20f) % 100f;
                active.MineChargePercent = ((i * 0.3f) + 40f) % 100f;
                active.LaserFiring = (i % 5) == 0;
                active.MissileLockActive = (i % 7) == 0;
                active.MineProximityAlert = (i % 11) == 0;
                state.Tick(dt, in active);
            }

            state.Reset();
            Step(state, in idle, 10, dt);

            long before = GC.GetTotalMemory(true);
            float sink = 0f;
            for (int i = 0; i < 5000; i++)
            {
                active.LaserChargePercent = 50f + ((i * 12.5f * dt) % 50f);
                active.MissileChargePercent = 50f + ((i * 10.0f * dt) % 50f);
                active.MineChargePercent = 50f + ((i * 8.0f * dt) % 50f);
                active.LaserFiring = (i % 40) < 10;
                active.LaserOverloaded = (i % 120) >= 100;
                active.MissileLockActive = (i % 80) < 20;
                active.MineProximityAlert = (i % 90) < 15;
                SpaceReticleGaugeSnapshot snap = state.Tick(dt, in active);
                sink += snap.Laser.Display01 + snap.Missiles.Opacity01 + snap.Mines.Opacity01;
            }
            long after = GC.GetTotalMemory(true);

            Assert.GreaterOrEqual(sink, 0f);
            Assert.LessOrEqual(after - before, 0L,
                $"SpaceReticleWeaponGaugeState.Tick must allocate zero managed bytes across 5000 ticks (delta={after - before}).");
        }
    }
}
