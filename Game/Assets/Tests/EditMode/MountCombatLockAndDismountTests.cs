using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Mounts;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode suite for mount combat lock timers, damage knock-off curves,
    /// non-finite boundary guards, 7-language combat localization, and source-wiring guards.
    /// </summary>
    public sealed class MountCombatLockAndDismountTests
    {
        private static readonly int[] DamageRatioPercents =
        {
            1, 5, 10, 20, 30, 40, 50, 60, 100
        };

        private static readonly string[] CombatLocalizationKeys =
        {
            "mount.msg.blocked_combat",
            "mount.msg.blocked_combat_now",
            "mount.msg.knocked_off",
            "mount.hud.combat_locked"
        };

        private static readonly string[] FormattedCombatLocalizationKeys =
        {
            "mount.msg.blocked_combat",
            "mount.msg.knocked_off"
        };

        private static bool IsFiniteFloat(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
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

        private static string FindFirstForbiddenGlyph(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenIconCodePoint(cp))
                {
                    return $"U+{cp:X4}";
                }
            }
            return null;
        }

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

        private static void AssertContainsToken(List<string> missing, string label, string src, string token)
        {
            if (src.IndexOf(token, StringComparison.Ordinal) < 0)
            {
                missing.Add($"{label} (missing '{token}')");
            }
        }

        private static string StripCSharpComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            while (i < src.Length)
            {
                char c = src[i];
                if (c == '@' && i + 1 < src.Length && src[i + 1] == '"')
                {
                    sb.Append("@\"");
                    i += 2;
                    while (i < src.Length)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '"')
                        {
                            if (i + 1 < src.Length && src[i + 1] == '"')
                            {
                                sb.Append('"');
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(quote);
                    i++;
                    while (i < src.Length)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '\\' && i + 1 < src.Length)
                        {
                            sb.Append(src[i + 1]);
                            i += 2;
                            continue;
                        }
                        if (src[i] == quote)
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (c == '/' && i + 1 < src.Length && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < src.Length && src[i] != '\n')
                    {
                        i++;
                    }
                    continue;
                }

                if (c == '/' && i + 1 < src.Length && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < src.Length && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        i++;
                    }
                    i = Math.Min(src.Length, i + 2);
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string ExtractMethodBody(string codeNoComments, string methodSignaturePattern)
        {
            Match match = Regex.Match(codeNoComments, methodSignaturePattern, RegexOptions.CultureInvariant);
            if (!match.Success)
            {
                return null;
            }

            int braceStart = codeNoComments.IndexOf('{', match.Index + match.Length - 1);
            if (braceStart < 0)
            {
                return null;
            }

            int depth = 1;
            int i = braceStart + 1;
            while (i < codeNoComments.Length && depth > 0)
            {
                char c = codeNoComments[i];
                if (c == '@' && i + 1 < codeNoComments.Length && codeNoComments[i + 1] == '"')
                {
                    i += 2;
                    while (i < codeNoComments.Length)
                    {
                        if (codeNoComments[i] == '"')
                        {
                            if (i + 1 < codeNoComments.Length && codeNoComments[i + 1] == '"')
                            {
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    i++;
                    while (i < codeNoComments.Length)
                    {
                        if (codeNoComments[i] == '\\' && i + 1 < codeNoComments.Length)
                        {
                            i += 2;
                            continue;
                        }
                        if (codeNoComments[i] == quote)
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return codeNoComments.Substring(braceStart + 1, i - braceStart - 1);
                    }
                }

                i++;
            }

            return null;
        }

        [Test]
        public void ComputeKnockOffChance01_ZeroOrNegativeDamageOrMaxHp_ReturnsZero()
        {
            int[] damages = { 0, -1, -500, int.MinValue };
            int[] maxHps = { 0, -1, -100, int.MinValue };
            MountArchetype[] archetypes = { MountArchetype.HoverVehicle, MountArchetype.BioCyberCreature };
            MountTravelMode[] modes = { MountTravelMode.GroundHover, MountTravelMode.Flight };

            for (int a = 0; a < archetypes.Length; a++)
            {
                for (int m = 0; m < modes.Length; m++)
                {
                    for (int i = 0; i < damages.Length; i++)
                    {
                        float chance = MountCombatRules.ComputeKnockOffChance01(damages[i], 100, archetypes[a], modes[m]);
                        Assert.AreEqual(0.0, (double)chance, 0.0,
                            $"Expected 0f for damage={damages[i]}, maxHp=100, archetype={archetypes[a]}, mode={modes[m]}.");
                    }

                    for (int j = 0; j < maxHps.Length; j++)
                    {
                        float chance = MountCombatRules.ComputeKnockOffChance01(25, maxHps[j], archetypes[a], modes[m]);
                        Assert.AreEqual(0.0, (double)chance, 0.0,
                            $"Expected 0f for damage=25, maxHp={maxHps[j]}, archetype={archetypes[a]}, mode={modes[m]}.");
                    }

                    float zeroBoth = MountCombatRules.ComputeKnockOffChance01(0, 0, archetypes[a], modes[m]);
                    Assert.AreEqual(0.0, (double)zeroBoth, 0.0,
                        $"Expected 0f for damage=0, maxHp=0, archetype={archetypes[a]}, mode={modes[m]}.");
                }
            }
        }

        [Test]
        public void ComputeKnockOffChance01_StrictlyMonotonicWithDamageRatio()
        {
            const int maxHp = 1000;
            MountArchetype[] archetypes = { MountArchetype.HoverVehicle, MountArchetype.BioCyberCreature };

            for (int a = 0; a < archetypes.Length; a++)
            {
                MountArchetype archetype = archetypes[a];
                float prev = -1f;
                bool hitCap = false;

                for (int i = 0; i < DamageRatioPercents.Length; i++)
                {
                    int pct = DamageRatioPercents[i];
                    int damage = (maxHp * pct) / 100;
                    float chance = MountCombatRules.ComputeKnockOffChance01(damage, maxHp, archetype, MountTravelMode.GroundHover);

                    Assert.IsTrue(IsFiniteFloat(chance), $"Non-finite chance for {archetype} at {pct}%.");
                    Assert.GreaterOrEqual(chance, MountCombatRules.MinKnockOffChance,
                        $"Chance below min bound for {archetype} at {pct}%.");
                    Assert.LessOrEqual(chance, MountCombatRules.MaxKnockOffChance,
                        $"Chance above max bound for {archetype} at {pct}%.");

                    if (i > 0)
                    {
                        if (!hitCap)
                        {
                            Assert.Greater(chance, prev,
                                $"Expected strict increase for {archetype} at {pct}% ({chance} <= {prev}).");
                        }
                        else
                        {
                            Assert.AreEqual((double)MountCombatRules.MaxKnockOffChance, (double)chance, 0.0001,
                                $"Expected clamped cap {MountCombatRules.MaxKnockOffChance} for {archetype} at {pct}%.");
                        }
                    }

                    if (chance >= MountCombatRules.MaxKnockOffChance - 0.00001f)
                    {
                        hitCap = true;
                    }

                    prev = chance;
                }

                Assert.IsTrue(hitCap, $"Expected {archetype} curve to reach MaxKnockOffChance by 100% MaxHp.");

                float sixtyPct = MountCombatRules.ComputeKnockOffChance01(600, maxHp, archetype, MountTravelMode.GroundHover);
                float hundredPct = MountCombatRules.ComputeKnockOffChance01(1000, maxHp, archetype, MountTravelMode.GroundHover);
                Assert.AreEqual(0.95, (double)sixtyPct, 0.0001, $"Expected {archetype} at 60% MaxHp to cap at 0.95f.");
                Assert.AreEqual(0.95, (double)hundredPct, 0.0001, $"Expected {archetype} at 100% MaxHp to cap at 0.95f.");
            }
        }

        [Test]
        public void ComputeKnockOffChance01_CreatureSlightlyMoreStableThanHoverVehicle_WithinBounds()
        {
            const int maxHp = 1000;
            MountTravelMode[] modes = { MountTravelMode.GroundHover, MountTravelMode.Flight };

            for (int m = 0; m < modes.Length; m++)
            {
                MountTravelMode mode = modes[m];
                for (int i = 0; i < DamageRatioPercents.Length; i++)
                {
                    int pct = DamageRatioPercents[i];
                    int damage = (maxHp * pct) / 100;
                    float hover = MountCombatRules.ComputeKnockOffChance01(damage, maxHp, MountArchetype.HoverVehicle, mode);
                    float creature = MountCombatRules.ComputeKnockOffChance01(damage, maxHp, MountArchetype.BioCyberCreature, mode);

                    Assert.GreaterOrEqual(hover, MountCombatRules.MinKnockOffChance, $"Hover below min at {pct}% ({mode}).");
                    Assert.LessOrEqual(hover, MountCombatRules.MaxKnockOffChance, $"Hover above max at {pct}% ({mode}).");
                    Assert.GreaterOrEqual(creature, MountCombatRules.MinKnockOffChance, $"Creature below min at {pct}% ({mode}).");
                    Assert.LessOrEqual(creature, MountCombatRules.MaxKnockOffChance, $"Creature above max at {pct}% ({mode}).");
                    Assert.LessOrEqual(creature, hover, $"Creature must be <= HoverVehicle at {pct}% ({mode}).");

                    if (hover < MountCombatRules.MaxKnockOffChance - 0.00001f)
                    {
                        Assert.Less(creature, hover, $"Expected Creature strictly more stable than HoverVehicle at {pct}% ({mode}).");
                        double expectedRatio = (double)MountCombatRules.BioCyberCreatureFactor / MountCombatRules.HoverVehicleFactor;
                        Assert.AreEqual(expectedRatio, (double)creature / hover, 0.001,
                            $"Unexpected stability ratio between creature and hover at {pct}% ({mode}).");
                    }
                }

                float tinyHover = MountCombatRules.ComputeKnockOffChance01(1, 100000, MountArchetype.HoverVehicle, mode);
                float tinyCreature = MountCombatRules.ComputeKnockOffChance01(1, 100000, MountArchetype.BioCyberCreature, mode);
                Assert.GreaterOrEqual(tinyHover, MountCombatRules.MinKnockOffChance);
                Assert.GreaterOrEqual(tinyCreature, MountCombatRules.MinKnockOffChance);
                Assert.LessOrEqual(tinyCreature, tinyHover);
            }
        }

        [Test]
        public void ComputeKnockOffChance01_HandlesHugeDamageAndSameRatioAcrossLevels()
        {
            MountArchetype[] archetypes = { MountArchetype.HoverVehicle, MountArchetype.BioCyberCreature };
            MountTravelMode[] modes = { MountTravelMode.GroundHover, MountTravelMode.Flight };

            for (int a = 0; a < archetypes.Length; a++)
            {
                for (int m = 0; m < modes.Length; m++)
                {
                    float lv1 = MountCombatRules.ComputeKnockOffChance01(20, 100, archetypes[a], modes[m]);
                    float lv60 = MountCombatRules.ComputeKnockOffChance01(2000, 10000, archetypes[a], modes[m]);
                    float lvEnd = MountCombatRules.ComputeKnockOffChance01(20000, 100000, archetypes[a], modes[m]);

                    Assert.AreEqual((double)lv1, (double)lv60, 0.0001,
                        $"Same 20% HP ratio must match between Lv1 (20/100) and Lv60 (2000/10000) for {archetypes[a]}/{modes[m]}.");
                    Assert.AreEqual((double)lv1, (double)lvEnd, 0.0001,
                        $"Same 20% HP ratio must match at high HP scale for {archetypes[a]}/{modes[m]}.");

                    float overkill = MountCombatRules.ComputeKnockOffChance01(int.MaxValue, 100, archetypes[a], modes[m]);
                    float hugeBoth = MountCombatRules.ComputeKnockOffChance01(int.MaxValue, int.MaxValue, archetypes[a], modes[m]);
                    float fiveX = MountCombatRules.ComputeKnockOffChance01(500000, 1000, archetypes[a], modes[m]);

                    Assert.IsTrue(IsFiniteFloat(overkill), "Overkill chance must be finite.");
                    Assert.IsTrue(IsFiniteFloat(hugeBoth), "int.MaxValue/int.MaxValue chance must be finite.");
                    Assert.IsTrue(IsFiniteFloat(fiveX), "500x damage chance must be finite.");
                    Assert.AreEqual((double)MountCombatRules.MaxKnockOffChance, (double)overkill, 0.0001);
                    Assert.AreEqual((double)MountCombatRules.MaxKnockOffChance, (double)hugeBoth, 0.0001);
                    Assert.AreEqual((double)MountCombatRules.MaxKnockOffChance, (double)fiveX, 0.0001);
                }
            }
        }

        [Test]
        public void ShouldKnockOff_AndRollKnockOff_BoundaryAndNonFiniteGuards()
        {
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(float.NaN, 0.0));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(float.PositiveInfinity, 0.0));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(float.NegativeInfinity, 0.0));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0f, 0.0));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(-0.5f, 0.0));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.95f, double.NaN));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.95f, double.PositiveInfinity));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.95f, double.NegativeInfinity));

            Assert.IsTrue(MountCombatRules.ShouldKnockOff(0.5f, 0.0));
            Assert.IsTrue(MountCombatRules.ShouldKnockOff(0.5f, -0.25));
            Assert.IsTrue(MountCombatRules.ShouldKnockOff(0.5f, 0.4999));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.5f, 0.5));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.5f, 0.5001));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.95f, 1.0));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0.95f, 1.5));
            Assert.IsFalse(MountCombatRules.ShouldKnockOff(0f, -0.25));

            Assert.IsFalse(MountCombatRules.RollKnockOff(0, 100, 0.0));
            Assert.IsFalse(MountCombatRules.RollKnockOff(-10, 100, 0.0));
            Assert.IsFalse(MountCombatRules.RollKnockOff(100, 0, 0.0));
            Assert.IsFalse(MountCombatRules.RollKnockOff(100, -100, 0.0));
            Assert.IsFalse(MountCombatRules.RollKnockOff(100, 100, double.NaN));
            Assert.IsFalse(MountCombatRules.RollKnockOff(100, 100, double.PositiveInfinity));
            Assert.IsFalse(MountCombatRules.RollKnockOff(100, 100, double.NegativeInfinity));

            float hoverHalf = MountCombatRules.ComputeKnockOffChance01(50, 100, MountArchetype.HoverVehicle, MountTravelMode.GroundHover);
            float creatureHalf = MountCombatRules.ComputeKnockOffChance01(50, 100, MountArchetype.BioCyberCreature, MountTravelMode.GroundHover);
            Assert.IsTrue(MountCombatRules.RollKnockOff(50, 100, 0.0, MountArchetype.HoverVehicle));
            Assert.IsTrue(MountCombatRules.RollKnockOff(50, 100, hoverHalf - 0.001, MountArchetype.HoverVehicle));
            Assert.IsFalse(MountCombatRules.RollKnockOff(50, 100, hoverHalf + 0.001, MountArchetype.HoverVehicle));
            Assert.IsFalse(MountCombatRules.RollKnockOff(50, 100, 0.99, MountArchetype.HoverVehicle));

            double between = (creatureHalf + hoverHalf) * 0.5;
            Assert.IsTrue(MountCombatRules.RollKnockOff(50, 100, between, MountArchetype.HoverVehicle));
            Assert.IsFalse(MountCombatRules.RollKnockOff(50, 100, between, MountArchetype.BioCyberCreature));
        }

        [Test]
        public void ToWholePercent_RoundsAndClamps()
        {
            Assert.AreEqual(0, MountCombatRules.ToWholePercent(float.NaN));
            Assert.AreEqual(0, MountCombatRules.ToWholePercent(float.PositiveInfinity));
            Assert.AreEqual(0, MountCombatRules.ToWholePercent(float.NegativeInfinity));
            Assert.AreEqual(0, MountCombatRules.ToWholePercent(-0.5f));
            Assert.AreEqual(0, MountCombatRules.ToWholePercent(0f));
            Assert.AreEqual(3, MountCombatRules.ToWholePercent(0.03f));
            Assert.AreEqual(3, MountCombatRules.ToWholePercent(0.034f));
            Assert.AreEqual(4, MountCombatRules.ToWholePercent(0.036f));
            Assert.AreEqual(12, MountCombatRules.ToWholePercent(0.123f));
            Assert.AreEqual(40, MountCombatRules.ToWholePercent(0.404f));
            Assert.AreEqual(87, MountCombatRules.ToWholePercent(0.871f));
            Assert.AreEqual(95, MountCombatRules.ToWholePercent(0.95f));
            Assert.AreEqual(100, MountCombatRules.ToWholePercent(1.0f));
            Assert.AreEqual(100, MountCombatRules.ToWholePercent(1.5f));
            Assert.AreEqual(100, MountCombatRules.ToWholePercent(100f));

            for (int i = 0; i < DamageRatioPercents.Length; i++)
            {
                int damage = DamageRatioPercents[i] * 10;
                float chance = MountCombatRules.ComputeKnockOffChance01(damage, 1000, MountArchetype.HoverVehicle);
                int wholePct = MountCombatRules.ToWholePercent(chance);
                Assert.GreaterOrEqual(wholePct, 3);
                Assert.LessOrEqual(wholePct, 95);
            }
        }

        [Test]
        public void CanAttemptMount_BlocksInCombatOrLockOrDisallowedScene_AllowsOutOfCombat()
        {
            Assert.IsTrue(MountCombatRules.CanAttemptMount(true, false, 0f));
            Assert.IsTrue(MountCombatRules.CanAttemptMount(true, false, -1f));
            Assert.IsTrue(MountCombatRules.CanAttemptMount(true, false, float.NegativeInfinity));
            Assert.IsTrue(MountCombatRules.CanAttemptMount(true, false, float.NaN));

            Assert.IsFalse(MountCombatRules.CanAttemptMount(true, false, 0.01f));
            Assert.IsFalse(MountCombatRules.CanAttemptMount(true, false, MountCombatRules.CombatLockSeconds));
            Assert.IsFalse(MountCombatRules.CanAttemptMount(true, false, float.PositiveInfinity));
            Assert.IsFalse(MountCombatRules.CanAttemptMount(true, true, 0f));
            Assert.IsFalse(MountCombatRules.CanAttemptMount(true, true, MountCombatRules.CombatLockSeconds));
            Assert.IsFalse(MountCombatRules.CanAttemptMount(false, false, 0f));
            Assert.IsFalse(MountCombatRules.CanAttemptMount(false, true, MountCombatRules.CombatLockSeconds));
        }

        [Test]
        public void StepCombatLock_AndRefreshCombatLock_DecayAndNonFiniteSafety()
        {
            Assert.AreEqual(6.0, (double)MountCombatRules.CombatLockSeconds, 0.0001);

            float remaining = MountCombatRules.RefreshCombatLock(0f);
            Assert.AreEqual(6.0, (double)remaining, 0.0001);

            for (int step = 0; step < 24; step++)
            {
                float next = MountCombatRules.StepCombatLock(remaining, 0.25f);
                Assert.IsTrue(IsFiniteFloat(next), $"Non-finite lock value at step {step}.");
                Assert.GreaterOrEqual(next, 0f, $"Negative lock value at step {step}.");
                Assert.Less(next, remaining, $"Expected lock to decay at step {step}.");
                remaining = next;
            }
            Assert.AreEqual(0.0, (double)remaining, 0.0001);
            Assert.AreEqual(0.0, (double)MountCombatRules.StepCombatLock(remaining, 1.0f), 0.0001);

            Assert.AreEqual(4.5, (double)MountCombatRules.StepCombatLock(6.0f, 1.5f), 0.0001);
            Assert.AreEqual(0.0, (double)MountCombatRules.StepCombatLock(1.0f, 5.0f), 0.0001);
            Assert.AreEqual(0.0, (double)MountCombatRules.StepCombatLock(-2.0f, 1.0f), 0.0001);
            Assert.AreEqual(3.0, (double)MountCombatRules.StepCombatLock(3.0f, 0f), 0.0001);
            Assert.AreEqual(3.0, (double)MountCombatRules.StepCombatLock(3.0f, -1.0f), 0.0001);

            Assert.AreEqual(0.0, (double)MountCombatRules.StepCombatLock(float.NaN, 1.0f), 0.0001);
            Assert.AreEqual(0.0, (double)MountCombatRules.StepCombatLock(float.PositiveInfinity, 1.0f), 0.0001);
            Assert.AreEqual(0.0, (double)MountCombatRules.StepCombatLock(float.NegativeInfinity, 1.0f), 0.0001);
            Assert.AreEqual(3.0, (double)MountCombatRules.StepCombatLock(3.0f, float.NaN), 0.0001);
            Assert.AreEqual(3.0, (double)MountCombatRules.StepCombatLock(3.0f, float.PositiveInfinity), 0.0001);
            Assert.AreEqual(3.0, (double)MountCombatRules.StepCombatLock(3.0f, float.NegativeInfinity), 0.0001);

            Assert.AreEqual(6.0, (double)MountCombatRules.RefreshCombatLock(2.5f), 0.0001);
            Assert.AreEqual(10.0, (double)MountCombatRules.RefreshCombatLock(10.0f), 0.0001);
            Assert.AreEqual(9.0, (double)MountCombatRules.RefreshCombatLock(2.0f, 9.0f), 0.0001);
            Assert.AreEqual(6.0, (double)MountCombatRules.RefreshCombatLock(float.NaN), 0.0001);
            Assert.AreEqual(6.0, (double)MountCombatRules.RefreshCombatLock(float.PositiveInfinity), 0.0001);
            Assert.AreEqual(6.0, (double)MountCombatRules.RefreshCombatLock(float.NegativeInfinity), 0.0001);
            Assert.AreEqual(2.0, (double)MountCombatRules.RefreshCombatLock(2.0f, float.NaN), 0.0001);
            Assert.AreEqual(2.0, (double)MountCombatRules.RefreshCombatLock(2.0f, float.PositiveInfinity), 0.0001);
            Assert.AreEqual(2.0, (double)MountCombatRules.RefreshCombatLock(2.0f, -5.0f), 0.0001);
            Assert.AreEqual(0.0, (double)MountCombatRules.RefreshCombatLock(float.NaN, float.NaN), 0.0001);
        }

        [Test]
        public void MountLocalization_CombatKeys_PresentInAll7Languages_WithoutForbiddenGlyphs()
        {
            GameLanguage[] languages = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            Assert.AreEqual(7, languages.Length, "Expected exactly 7 GameLanguage enum values.");

            var registeredKeys = new HashSet<string>(MountLocalization.AllKeys, StringComparer.Ordinal);
            var issues = new List<string>();

            for (int k = 0; k < CombatLocalizationKeys.Length; k++)
            {
                string key = CombatLocalizationKeys[k];
                if (!registeredKeys.Contains(key))
                {
                    issues.Add($"{key}: missing from MountLocalization.AllKeys");
                }

                for (int l = 0; l < languages.Length; l++)
                {
                    GameLanguage lang = languages[l];
                    string value = MountLocalization.Get(lang, key);
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        issues.Add($"{key} [{lang}]: empty");
                        continue;
                    }
                    if (string.Equals(value, key, StringComparison.Ordinal))
                    {
                        issues.Add($"{key} [{lang}]: returned raw key");
                        continue;
                    }
                    string forbidden = FindFirstForbiddenGlyph(value);
                    if (forbidden != null)
                    {
                        issues.Add($"{key} [{lang}]: forbidden glyph {forbidden}");
                    }
                }
            }

            for (int k = 0; k < FormattedCombatLocalizationKeys.Length; k++)
            {
                string key = FormattedCombatLocalizationKeys[k];
                for (int l = 0; l < languages.Length; l++)
                {
                    GameLanguage lang = languages[l];
                    string template = MountLocalization.Get(lang, key);
                    if (template.IndexOf("{0}", StringComparison.Ordinal) < 0)
                    {
                        issues.Add($"{key} [{lang}]: missing '{{0}}' placeholder");
                        continue;
                    }
                    string formatted = MountLocalization.FormatLang(lang, key, "{0}", "{0}", 5);
                    if (formatted.IndexOf('5') < 0)
                    {
                        issues.Add($"{key} [{lang}]: FormatLang did not substitute argument '5'");
                    }
                }
            }

            Assert.IsEmpty(issues, "Mount combat localization violations:\n" + string.Join("\n", issues));
        }

        [Test]
        public void MountCombatLock_SourceWiringGuard_AllControllersSessionRigAndHud()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            var missing = new List<string>();

            string sessionRel = "Backend/GameSession.cs";
            string sessionPath = Path.Combine(scriptsRoot, sessionRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(sessionPath))
            {
                missing.Add($"{sessionRel} (file missing)");
            }
            else
            {
                string sessionSrc = File.ReadAllText(sessionPath);
                string[] sessionTokens =
                {
                    "IsMountBlockedByCombat",
                    "NotifyHeroEnteredCombat",
                    "NotifyHeroDamagedAndRollMountKnockOff",
                    "OnKnockedOffMount",
                    "OnMountActionBlocked",
                    "ClearMountCombatLock"
                };
                for (int i = 0; i < sessionTokens.Length; i++)
                {
                    AssertContainsToken(missing, sessionRel, sessionSrc, sessionTokens[i]);
                }
            }

            string rigRel = "Presentation/Mounts/HeroMountRigController.cs";
            string rigPath = Path.Combine(scriptsRoot, rigRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(rigPath))
            {
                missing.Add($"{rigRel} (file missing)");
            }
            else
            {
                string rigSrc = File.ReadAllText(rigPath);
                string[] rigTokens =
                {
                    "OnKnockedOffMount",
                    "OnMountActionBlocked",
                    "MountAudioCatalog.Blocked",
                    "MountAudioCatalog.Dismiss",
                    "icon_pc_warning",
                    "icon_aurea_lock",
                    "CombatFloatingFeedbackController",
                    ".ShowToast("
                };
                for (int i = 0; i < rigTokens.Length; i++)
                {
                    AssertContainsToken(missing, rigRel, rigSrc, rigTokens[i]);
                }
            }

            string hudRel = "Presentation/Mounts/MountHudOverlay.cs";
            string hudPath = Path.Combine(scriptsRoot, hudRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(hudPath))
            {
                missing.Add($"{hudRel} (file missing)");
            }
            else
            {
                string hudSrc = File.ReadAllText(hudPath);
                AssertContainsToken(missing, hudRel, hudSrc, "IsMountBlockedByCombat");
                AssertContainsToken(missing, hudRel, hudSrc, "icon_aurea_lock");
            }

            string frontierRel = "Presentation/FrontierPlanets/FrontierPlanetSurfaceRuntimeController.cs";
            string frontierPath = Path.Combine(scriptsRoot, frontierRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(frontierPath))
            {
                missing.Add($"{frontierRel} (file missing)");
            }
            else
            {
                string frontierSrc = File.ReadAllText(frontierPath);
                AssertContainsToken(missing, frontierRel, frontierSrc, "mountRig.ForceDismount()");
                if (frontierSrc.IndexOf("mountRig.ToggleMount()", StringComparison.Ordinal) >= 0)
                {
                    missing.Add($"{frontierRel} (must use mountRig.ForceDismount(), not mountRig.ToggleMount())");
                }
            }

            string[] knockOffControllers =
            {
                "Presentation/FerrumIX/FerrumIXRuntimeController.Combat.cs",
                "Presentation/NoZero/NoZeroRuntimeController.Combat.cs",
                "Presentation/MiragemDeVidro/MiragemRuntimeController.Combat.cs",
                "Presentation/SelvaVyr/SelvaVyrRuntimeController.Combat.cs",
                "Presentation/FendaDestrocos/FendaDestrocosRuntimeController.Combat.cs",
                "Presentation/EclipsePerpetuo/EclipsePerpetuoRuntimeController.Combat.cs",
                "Presentation/MarDeNevoa/MarDeNevoaRuntimeController.Combat.cs",
                "Presentation/CoracaoAnu/CoracaoAnuRuntimeController.Combat.cs",
                "Presentation/KharDunWorldCombatController.cs",
                "Presentation/VaelMora/VaelMoraSceneRuntimeController.cs",
                "Presentation/SecretPlanets/SecretPlanetSceneRuntimeController.cs",
                "Presentation/FrontierPlanets/FrontierPlanetSurfaceRuntimeController.cs"
            };
            Assert.AreEqual(12, knockOffControllers.Length, "Expected 8 Phases 3-10 Combat.cs + 4 world/secret/frontier controllers.");

            for (int i = 0; i < knockOffControllers.Length; i++)
            {
                string rel = knockOffControllers[i];
                string full = Path.Combine(scriptsRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full))
                {
                    missing.Add($"{rel} (file missing)");
                    continue;
                }
                string src = File.ReadAllText(full);
                AssertContainsToken(missing, rel, src, "NotifyHeroDamagedAndRollMountKnockOff");
            }

            Assert.IsEmpty(missing, "Mount combat lock source-wiring violations:\n" + string.Join("\n", missing));
        }

        [Test]
        public void MountHudAndHotkeys_HideAndBlockInsideAllMenus_AndRenderBelowMenus()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            var issues = new List<string>();

            string hudRel = "Presentation/Mounts/MountHudOverlay.cs";
            string hudPath = Path.Combine(scriptsRoot, hudRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(hudPath))
            {
                issues.Add($"{hudRel} (file missing)");
            }
            else
            {
                string hudCode = StripCSharpComments(File.ReadAllText(hudPath));

                Match sortMatch = Regex.Match(
                    hudCode,
                    @"\bconst\s+int\s+CanvasSortingOrder\s*=\s*(-?\d+)\s*;",
                    RegexOptions.CultureInvariant);
                if (!sortMatch.Success)
                {
                    issues.Add($"{hudRel} (missing 'const int CanvasSortingOrder = <int>;')");
                }
                else
                {
                    int sortingOrder;
                    if (!int.TryParse(sortMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out sortingOrder))
                    {
                        issues.Add($"{hudRel} (failed to parse CanvasSortingOrder value '{sortMatch.Groups[1].Value}')");
                    }
                    else if (sortingOrder < 100 || sortingOrder >= 200)
                    {
                        issues.Add($"{hudRel} (CanvasSortingOrder={sortingOrder}; expected >= 100 and < 200 to stay below UIThemeAndPanelManager PanelSettings.sortingOrder = 200)");
                    }
                }

                string[] hudTokens =
                {
                    "MenuOpenState.IsAnyFullMenuOpen",
                    "UIInputBlocker.IsSoftMenuOpen",
                    "LateUpdate",
                    "_raycaster.enabled"
                };
                for (int i = 0; i < hudTokens.Length; i++)
                {
                    AssertContainsToken(issues, hudRel, hudCode, hudTokens[i]);
                }

                string[] clickHandlers =
                {
                    "OnMountButtonClicked",
                    "OnModeButtonClicked",
                    "OnEquipMountClicked",
                    "TogglePopover"
                };
                for (int i = 0; i < clickHandlers.Length; i++)
                {
                    string handler = clickHandlers[i];
                    string body = ExtractMethodBody(hudCode, @"\bvoid\s+" + Regex.Escape(handler) + @"\s*\([^)]*\)\s*\{");
                    if (body == null)
                    {
                        issues.Add($"{hudRel} (method '{handler}' missing)");
                    }
                    else if (!Regex.IsMatch(body, @"\bShouldDisplayOverlay\s*\(\s*\)", RegexOptions.CultureInvariant))
                    {
                        issues.Add($"{hudRel} (method '{handler}' does not check ShouldDisplayOverlay())");
                    }
                }
            }

            string rigRel = "Presentation/Mounts/HeroMountRigController.cs";
            string rigPath = Path.Combine(scriptsRoot, rigRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(rigPath))
            {
                issues.Add($"{rigRel} (file missing)");
            }
            else
            {
                string rigCode = StripCSharpComments(File.ReadAllText(rigPath));
                string hotkeyBody = ExtractMethodBody(rigCode, @"\bbool\s+IsHotkeyBlocked\s*\(\s*\)\s*\{");
                if (hotkeyBody == null)
                {
                    issues.Add($"{rigRel} (method 'IsHotkeyBlocked' missing)");
                }
                else
                {
                    AssertContainsToken(issues, $"{rigRel}::IsHotkeyBlocked", hotkeyBody, "MenuOpenState.IsAnyFullMenuOpen");
                    AssertContainsToken(issues, $"{rigRel}::IsHotkeyBlocked", hotkeyBody, "UIInputBlocker.IsSoftMenuOpen");
                }
            }

            string menuStateRel = "Presentation/UI/MenuOpenState.cs";
            string menuStatePath = Path.Combine(scriptsRoot, menuStateRel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(menuStatePath))
            {
                issues.Add($"{menuStateRel} (file missing)");
            }
            else
            {
                string menuStateCode = StripCSharpComments(File.ReadAllText(menuStatePath));
                bool hasResetGuard = Regex.IsMatch(
                    menuStateCode,
                    @"RuntimeInitializeOnLoadMethod\s*\([^)]*SubsystemRegistration[^)]*\)[\s\S]{0,200}?ResetForTests\s*\(",
                    RegexOptions.CultureInvariant);
                if (!hasResetGuard)
                {
                    issues.Add($"{menuStateRel} (missing RuntimeInitializeOnLoadMethod(SubsystemRegistration) reset guard calling ResetForTests())");
                }
            }

            Assert.IsEmpty(issues, "Mount HUD / menu-hide / hotkey-block guard violations:\n" + string.Join("\n", issues));
        }
    }
}
