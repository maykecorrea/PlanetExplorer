using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode suite validating unified crosshair aim alignment, active target priority,
    /// missile destination single-source-of-truth rules, orthogonal mission flags, and source-level
    /// regression guards for space targeting/HUD files.
    /// Uses directory traversal (no UnityEngine dependency) so it runs in both PureCoreEditMode
    /// and Unity Editor EditMode.
    /// </summary>
    public sealed class SpaceAimTargetingRulesTests
    {
        private static readonly Regex ForbiddenShaderRegex = new Regex(
            @"Shader\.Find\s*\(\s*""(Unlit/Transparent|Unlit/Color|Standard|Particles/Standard Unlit)""\s*\)",
            RegexOptions.Compiled);

        private static readonly Regex BlendAddEnableRegex = new Regex(
            @"EnableKeyword\s*\(\s*""_BLENDMODE_ADD""\s*\)",
            RegexOptions.Compiled);

        private static readonly Regex StoryLockoutRegex = new Regex(
            @"if\s*\(\s*IsCosmicStoryBattleActive\s*\)\s*\{\s*_lockedEnemy\s*=\s*null\s*;",
            RegexOptions.Compiled);

        private static readonly Regex StoryTernaryExcludeGuardRegex = new Regex(
            @"IsCosmicStoryBattleActive\s*\?\s*default\s*:",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRegex = new Regex(
            @"\\U([0-9A-Fa-f]{8})|\\u([0-9A-Fa-f]{4})",
            RegexOptions.Compiled);

        private static SpaceAimCandidate MakeCandidate(
            SpaceMissileTargetKind kind,
            int index,
            string id,
            CosmicVec3 pos,
            float hitRadius = 4.3f,
            bool isAlive = true,
            bool isMission = false,
            bool isBoss = false,
            float maxAcquireRange = 0f,
            float hp = 100f,
            float maxHp = 100f,
            float shield = 0f,
            float maxShield = 0f)
        {
            return new SpaceAimCandidate
            {
                Kind = kind,
                Index = index,
                Id = id,
                DisplayName = id,
                RoleTag = isMission ? "MISSION" : "HOSTILE",
                Position = pos,
                Velocity = CosmicVec3.Zero,
                HitRadiusMeters = hitRadius,
                Hp = hp,
                MaxHp = maxHp,
                Shield = shield,
                MaxShield = maxShield,
                IsAlive = isAlive,
                IsMissionTarget = isMission,
                IsBoss = isBoss,
                Level = isBoss ? 12 : 4,
                MaxAcquireRangeMeters = maxAcquireRange
            };
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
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

        private static string StripCSharpComments(string source)
        {
            var chars = source.ToCharArray();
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

        private static void CollectForbiddenIconsInStringLiterals(string fileName, string sourceNoComments, List<string> violations)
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
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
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
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }

                        if (!isVerbatim)
                        {
                            foreach (Match m in UnicodeEscapeRegex.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{fileName}:{lineIdx + 1} escaped U+{cp:X4}");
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

        [Test]
        public void CrosshairTarget_NonMissionShipBeatsDistantMissionBoss()
        {
            var candidates = new List<SpaceAimCandidate>
            {
                MakeCandidate(
                    SpaceMissileTargetKind.FleetHostile,
                    index: 0,
                    id: "fleet:0:archon_boss:Flagship",
                    pos: new CosmicVec3(85f, 0f, 680f),
                    hitRadius: 8.5f,
                    isMission: true,
                    isBoss: true,
                    maxAcquireRange: SpaceAimTargetingRules.DefaultStoryMaxRangeMeters),
                MakeCandidate(
                    SpaceMissileTargetKind.Guard,
                    index: 3,
                    id: "guard:3:terra_nova:pirate",
                    pos: new CosmicVec3(0f, 0f, 220f),
                    hitRadius: 4.3f,
                    isMission: false,
                    isBoss: false,
                    maxAcquireRange: SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters)
            };

            int bestIdx = SpaceAimTargetingRules.SelectBestCrosshairTarget(
                candidates,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out float bestDist,
                out float bestDot);

            Assert.AreEqual(1, bestIdx);
            Assert.AreEqual(220f, bestDist, 0.05f);
            Assert.AreEqual(1f, bestDot, 0.0001f);

            SpaceActiveTargetDecision decision = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                hasRecentHit: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1,
                0f,
                hasManualLock: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1);

            Assert.IsTrue(decision.HasTarget);
            Assert.AreEqual(SpaceTargetSource.CrosshairAim, decision.Source);
            Assert.AreEqual(1, decision.CandidateListIndex);
            Assert.AreEqual(SpaceMissileTargetKind.Guard, decision.Kind);
            Assert.AreEqual("guard:3:terra_nova:pirate", decision.Id);
            Assert.AreEqual(3, decision.Index);
            Assert.IsTrue(decision.IsCrosshairAligned);
        }

        [Test]
        public void CrosshairTarget_NonMissionFleetShipBeatsDistantMissionShip()
        {
            var candidates = new List<SpaceAimCandidate>
            {
                MakeCandidate(
                    SpaceMissileTargetKind.FleetHostile,
                    index: 0,
                    id: "fleet:0:mission_boss:ArchonPrime",
                    pos: new CosmicVec3(26f, 0f, 380f),
                    hitRadius: 7.0f,
                    isMission: true,
                    isBoss: true,
                    maxAcquireRange: SpaceAimTargetingRules.DefaultStoryMaxRangeMeters),
                MakeCandidate(
                    SpaceMissileTargetKind.FleetHostile,
                    index: 4,
                    id: "fleet:4:escort:Raider",
                    pos: new CosmicVec3(0f, 0f, 610f),
                    hitRadius: 5.2f,
                    isMission: false,
                    isBoss: false,
                    maxAcquireRange: SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters)
            };

            int bestIdx = SpaceAimTargetingRules.SelectBestCrosshairTarget(
                candidates,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out float bestDist,
                out float bestDot);

            Assert.AreEqual(1, bestIdx);
            Assert.AreEqual(610f, bestDist, 0.05f);
            Assert.AreEqual(1f, bestDot, 0.0001f);

            SpaceActiveTargetDecision decision = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                hasRecentHit: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1,
                0f,
                hasManualLock: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1);

            Assert.IsTrue(decision.HasTarget);
            Assert.AreEqual(SpaceTargetSource.CrosshairAim, decision.Source);
            Assert.AreEqual(SpaceMissileTargetKind.FleetHostile, decision.Kind);
            Assert.AreEqual(4, decision.Index);
            Assert.AreEqual("fleet:4:escort:Raider", decision.Id);
        }

        [Test]
        public void CrosshairTarget_RespectsHitRadiusSubtense()
        {
            var largeGrazingShip = MakeCandidate(
                SpaceMissileTargetKind.SpaceMonster,
                index: 0,
                id: "monster:0:leviathan:0",
                pos: new CosmicVec3(18f, 0f, 160f),
                hitRadius: 14f,
                isMission: false,
                isBoss: false);

            var tinyOutsideConeShip = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 1,
                id: "guard:1:sector:scout",
                pos: new CosmicVec3(140f, 0f, 400f),
                hitRadius: 2f,
                isMission: false,
                isBoss: false);

            bool largeEval = SpaceAimTargetingRules.EvaluateAimAlignment(
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                largeGrazingShip.Position,
                largeGrazingShip.HitRadiusMeters,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out _,
                out _,
                out float largePerp,
                out bool largeAligned);

            bool tinyEval = SpaceAimTargetingRules.EvaluateAimAlignment(
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                tinyOutsideConeShip.Position,
                tinyOutsideConeShip.HitRadiusMeters,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out _,
                out _,
                out float tinyPerp,
                out bool tinyAligned);

            Assert.IsTrue(largeEval);
            Assert.IsTrue(largeAligned);
            Assert.LessOrEqual(largePerp, 14f + SpaceAimTargetingRules.DefaultCrosshairPaddingMeters);

            Assert.IsTrue(tinyEval);
            Assert.IsFalse(tinyAligned);
            Assert.Greater(tinyPerp, 2f + SpaceAimTargetingRules.DefaultCrosshairPaddingMeters);

            var candidates = new List<SpaceAimCandidate> { tinyOutsideConeShip, largeGrazingShip };
            int bestIdx = SpaceAimTargetingRules.SelectBestCrosshairTarget(
                candidates,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out _,
                out _);

            Assert.AreEqual(1, bestIdx);
        }

        [Test]
        public void CrosshairTarget_RejectsShipsBehindAimOrigin()
        {
            var behind = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 0,
                id: "guard:0:behind",
                pos: new CosmicVec3(0f, 0f, -150f),
                hitRadius: 8f);
            var nearlyCoplanar = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 1,
                id: "guard:1:zero_forward",
                pos: new CosmicVec3(0f, 0f, 0.05f),
                hitRadius: 8f);

            bool evalBehind = SpaceAimTargetingRules.EvaluateAimAlignment(
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                behind.Position,
                behind.HitRadiusMeters,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out float distBehind,
                out float dotBehind,
                out _,
                out bool alignedBehind);

            Assert.IsFalse(evalBehind);
            Assert.IsFalse(alignedBehind);
            Assert.AreEqual(150f, distBehind, 0.05f);
            Assert.Less(dotBehind, 0f);

            bool evalCoplanar = SpaceAimTargetingRules.EvaluateAimAlignment(
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                nearlyCoplanar.Position,
                nearlyCoplanar.HitRadiusMeters,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out _,
                out _,
                out _,
                out bool alignedCoplanar);

            Assert.IsFalse(evalCoplanar);
            Assert.IsFalse(alignedCoplanar);

            var candidates = new List<SpaceAimCandidate> { behind, nearlyCoplanar };
            int bestIdx = SpaceAimTargetingRules.SelectBestCrosshairTarget(
                candidates,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                SpaceAimTargetingRules.DefaultCrosshairMinCos,
                SpaceAimTargetingRules.DefaultCrosshairPaddingMeters,
                SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters,
                out _,
                out _);

            Assert.AreEqual(-1, bestIdx);
        }

        [Test]
        public void ResolveActiveTarget_RecentHitPromotesShipAndRetainsUntilTtlExpires()
        {
            var missionBoss = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 0,
                id: "fleet:0:boss",
                pos: new CosmicVec3(0f, 0f, 900f),
                isMission: true,
                isBoss: true,
                maxAcquireRange: SpaceAimTargetingRules.DefaultStoryMaxRangeMeters);
            var nonMissionPirate = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 2,
                id: "guard:2:pirate",
                pos: new CosmicVec3(0f, 0f, 300f),
                isMission: false,
                isBoss: false);
            var closerBystander = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 5,
                id: "guard:5:bystander",
                pos: new CosmicVec3(0f, 120f, 0f),
                isMission: false,
                isBoss: false);

            var candidates = new List<SpaceAimCandidate> { missionBoss, nonMissionPirate, closerBystander };
            var aimRight = new CosmicVec3(1f, 0f, 0f);

            SpaceActiveTargetDecision whileAliveTtl = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                aimRight,
                CosmicVec3.Zero,
                hasRecentHit: true,
                SpaceMissileTargetKind.Guard,
                nonMissionPirate.Id,
                nonMissionPirate.Index,
                recentHitTimeRemaining: 2.5f,
                hasManualLock: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1);

            Assert.IsTrue(whileAliveTtl.HasTarget);
            Assert.AreEqual(SpaceTargetSource.RecentHit, whileAliveTtl.Source);
            Assert.AreEqual(1, whileAliveTtl.CandidateListIndex);
            Assert.AreEqual(nonMissionPirate.Id, whileAliveTtl.Id);
            Assert.IsFalse(whileAliveTtl.IsCrosshairAligned);

            SpaceActiveTargetDecision almostExpired = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                aimRight,
                CosmicVec3.Zero,
                hasRecentHit: true,
                SpaceMissileTargetKind.Guard,
                nonMissionPirate.Id,
                nonMissionPirate.Index,
                recentHitTimeRemaining: 0.05f,
                hasManualLock: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1);

            Assert.AreEqual(SpaceTargetSource.RecentHit, almostExpired.Source);
            Assert.AreEqual(1, almostExpired.CandidateListIndex);

            SpaceActiveTargetDecision expired = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                aimRight,
                CosmicVec3.Zero,
                hasRecentHit: true,
                SpaceMissileTargetKind.Guard,
                nonMissionPirate.Id,
                nonMissionPirate.Index,
                recentHitTimeRemaining: 0f,
                hasManualLock: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1);

            Assert.IsTrue(expired.HasTarget);
            Assert.AreEqual(SpaceTargetSource.ProximityFallback, expired.Source);
            Assert.AreEqual(2, expired.CandidateListIndex);
        }

        [Test]
        public void ResolveActiveTarget_ManualLockBeatsFallbackButYieldsToDirectCrosshair()
        {
            var pinnedFleet = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 1,
                id: "fleet:1:pinned",
                pos: new CosmicVec3(0f, 0f, 650f),
                isMission: false,
                maxAcquireRange: SpaceAimTargetingRules.DefaultMaxAcquireRangeMeters);
            var nearGuard = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 2,
                id: "guard:2:near",
                pos: new CosmicVec3(0f, 180f, 0f),
                isMission: false);
            var monsterInCrosshair = MakeCandidate(
                SpaceMissileTargetKind.SpaceMonster,
                index: 7,
                id: "monster:7:kraken",
                pos: new CosmicVec3(-320f, 0f, 0f),
                hitRadius: 8f,
                isMission: false);

            var candidates = new List<SpaceAimCandidate> { pinnedFleet, nearGuard, monsterInCrosshair };

            // Aiming at empty space (+X): manual pin holds and beats closer proximity fallback.
            SpaceActiveTargetDecision emptyAim = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                new CosmicVec3(1f, 0f, 0f),
                CosmicVec3.Zero,
                hasRecentHit: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1,
                0f,
                hasManualLock: true,
                SpaceMissileTargetKind.FleetHostile,
                pinnedFleet.Id,
                pinnedFleet.Index);

            Assert.IsTrue(emptyAim.HasTarget);
            Assert.AreEqual(SpaceTargetSource.ManualLock, emptyAim.Source);
            Assert.AreEqual(0, emptyAim.CandidateListIndex);
            Assert.AreEqual(pinnedFleet.Id, emptyAim.Id);

            // Aiming directly at monster (-X): crosshair immediately overrides manual pin.
            SpaceActiveTargetDecision aimedAtMonster = SpaceAimTargetingRules.ResolveActiveTarget(
                candidates,
                CosmicVec3.Zero,
                new CosmicVec3(-1f, 0f, 0f),
                CosmicVec3.Zero,
                hasRecentHit: false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1,
                0f,
                hasManualLock: true,
                SpaceMissileTargetKind.FleetHostile,
                pinnedFleet.Id,
                pinnedFleet.Index);

            Assert.IsTrue(aimedAtMonster.HasTarget);
            Assert.AreEqual(SpaceTargetSource.CrosshairAim, aimedAtMonster.Source);
            Assert.AreEqual(2, aimedAtMonster.CandidateListIndex);
            Assert.AreEqual(monsterInCrosshair.Id, aimedAtMonster.Id);
            Assert.IsTrue(aimedAtMonster.IsCrosshairAligned);
        }

        [Test]
        public void ResolveActiveTarget_FallbackWithin420mPreservesTerraNovaLaunchContract()
        {
            var guardWithin420 = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 0,
                id: "guard:0:terra_nova",
                pos: new CosmicVec3(0f, 0f, -320f),
                isMission: false);
            var guardOutside420 = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 1,
                id: "guard:1:far",
                pos: new CosmicVec3(0f, 0f, -430f),
                isMission: false);

            var nearList = new List<SpaceAimCandidate> { guardOutside420, guardWithin420 };
            SpaceActiveTargetDecision nearDecision = SpaceAimTargetingRules.ResolveActiveTarget(
                nearList,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                false, SpaceMissileTargetKind.None, string.Empty, -1, 0f,
                false, SpaceMissileTargetKind.None, string.Empty, -1);

            Assert.IsTrue(nearDecision.HasTarget);
            Assert.AreEqual(SpaceTargetSource.ProximityFallback, nearDecision.Source);
            Assert.AreEqual(1, nearDecision.CandidateListIndex);
            Assert.LessOrEqual(nearDecision.DistanceMeters, SpaceAimTargetingRules.DefaultFallbackRangeMeters);

            var missionWithin420 = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 2,
                id: "fleet:2:story_near",
                pos: new CosmicVec3(0f, 0f, -250f),
                isMission: true);

            SpaceActiveTargetDecision missionNearDecision = SpaceAimTargetingRules.ResolveActiveTarget(
                new List<SpaceAimCandidate> { guardWithin420, missionWithin420 },
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                false, SpaceMissileTargetKind.None, string.Empty, -1, 0f,
                false, SpaceMissileTargetKind.None, string.Empty, -1);

            Assert.IsTrue(missionNearDecision.HasTarget);
            Assert.AreEqual(SpaceTargetSource.MissionFallback, missionNearDecision.Source);
            Assert.AreEqual(1, missionNearDecision.CandidateListIndex);
            Assert.LessOrEqual(missionNearDecision.DistanceMeters, SpaceAimTargetingRules.DefaultFallbackRangeMeters);

            SpaceActiveTargetDecision noneDecision = SpaceAimTargetingRules.ResolveActiveTarget(
                new List<SpaceAimCandidate> { guardOutside420 },
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                false, SpaceMissileTargetKind.None, string.Empty, -1, 0f,
                false, SpaceMissileTargetKind.None, string.Empty, -1);

            Assert.IsFalse(noneDecision.HasTarget);
            Assert.AreEqual(SpaceTargetSource.None, noneDecision.Source);
        }

        [Test]
        public void ResolveActiveTarget_NoTargetWithin420m_FallsBackToMissionShipInStoryRange()
        {
            var nonMissionFar = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 0,
                id: "guard:0:outer",
                pos: new CosmicVec3(0f, 0f, -550f),
                isMission: false);
            var missionAt900 = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 1,
                id: "fleet:1:story_900",
                pos: new CosmicVec3(0f, 0f, -900f),
                isMission: true,
                isBoss: true,
                maxAcquireRange: SpaceAimTargetingRules.DefaultStoryMaxRangeMeters);

            SpaceActiveTargetDecision decision = SpaceAimTargetingRules.ResolveActiveTarget(
                new List<SpaceAimCandidate> { nonMissionFar, missionAt900 },
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                false, SpaceMissileTargetKind.None, string.Empty, -1, 0f,
                false, SpaceMissileTargetKind.None, string.Empty, -1);

            Assert.IsTrue(decision.HasTarget);
            Assert.AreEqual(SpaceTargetSource.MissionFallback, decision.Source);
            Assert.AreEqual(1, decision.CandidateListIndex);
            Assert.AreEqual(900f, decision.DistanceMeters, 0.05f);

            var missionTooFar = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 2,
                id: "fleet:2:story_1500",
                pos: new CosmicVec3(0f, 0f, -1500f),
                isMission: true);

            SpaceActiveTargetDecision outOfStoryRange = SpaceAimTargetingRules.ResolveActiveTarget(
                new List<SpaceAimCandidate> { missionTooFar },
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                CosmicVec3.Zero,
                false, SpaceMissileTargetKind.None, string.Empty, -1, 0f,
                false, SpaceMissileTargetKind.None, string.Empty, -1);

            Assert.IsFalse(outOfStoryRange.HasTarget);
            Assert.AreEqual(SpaceTargetSource.None, outOfStoryRange.Source);
        }

        [Test]
        public void ResolveMissileDestination_PrefersConfirmedMissileLockOverCrosshairTarget()
        {
            var bossA = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 0,
                id: "fleet:0:boss_a",
                pos: new CosmicVec3(120f, 0f, 650f),
                isMission: true,
                isBoss: true);
            var pirateB = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 3,
                id: "guard:3:pirate_b",
                pos: new CosmicVec3(0f, 0f, 240f),
                isMission: false);

            var candidates = new List<SpaceAimCandidate> { bossA, pirateB };
            var activeCrosshair = new SpaceActiveTargetDecision
            {
                HasTarget = true,
                CandidateListIndex = 1,
                Kind = pirateB.Kind,
                Id = pirateB.Id,
                Index = pirateB.Index,
                DistanceMeters = 240f,
                ForwardDot = 1f,
                IsCrosshairAligned = true,
                Source = SpaceTargetSource.CrosshairAim
            };

            // Confirmed alive missile lock takes priority over crosshair target.
            int resolved = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                candidates,
                missileLockConfirmed: true,
                missileLockKind: bossA.Kind,
                missileLockId: bossA.Id,
                missileLockIndex: bossA.Index,
                activeTarget: activeCrosshair);

            Assert.AreEqual(0, resolved);

            // When lock is absent, fall back to crosshair target.
            int unlockedFallback = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                candidates,
                missileLockConfirmed: false,
                missileLockKind: bossA.Kind,
                missileLockId: bossA.Id,
                missileLockIndex: bossA.Index,
                activeTarget: activeCrosshair);

            Assert.AreEqual(1, unlockedFallback);

            // When confirmed locked target dies before launch, fall back to crosshair target.
            bossA.IsAlive = false;
            candidates[0] = bossA;
            int deadLockFallback = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                candidates,
                missileLockConfirmed: true,
                missileLockKind: bossA.Kind,
                missileLockId: bossA.Id,
                missileLockIndex: bossA.Index,
                activeTarget: activeCrosshair);

            Assert.AreEqual(1, deadLockFallback);
        }

        [Test]
        public void ResolveMissileDestination_UsesConfirmedMissileLockWhenNotAimingAtOtherShip()
        {
            var shipA = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile,
                index: 0,
                id: "fleet:0:ship_a",
                pos: new CosmicVec3(0f, 0f, -500f),
                isMission: true);
            var shipB = MakeCandidate(
                SpaceMissileTargetKind.Guard,
                index: 2,
                id: "guard:2:ship_b",
                pos: new CosmicVec3(0f, 200f, 0f),
                isMission: false);

            var candidates = new List<SpaceAimCandidate> { shipA, shipB };
            var nonCrosshairActive = new SpaceActiveTargetDecision
            {
                HasTarget = true,
                CandidateListIndex = 1,
                Kind = shipB.Kind,
                Id = shipB.Id,
                Index = shipB.Index,
                DistanceMeters = 200f,
                ForwardDot = 0f,
                IsCrosshairAligned = false,
                Source = SpaceTargetSource.ProximityFallback
            };

            int resolved = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                candidates,
                missileLockConfirmed: true,
                missileLockKind: shipA.Kind,
                missileLockId: shipA.Id,
                missileLockIndex: shipA.Index,
                activeTarget: nonCrosshairActive);

            Assert.AreEqual(0, resolved);

            shipA.IsAlive = false;
            candidates[0] = shipA;
            int deadLockFallback = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                candidates,
                missileLockConfirmed: true,
                missileLockKind: shipA.Kind,
                missileLockId: shipA.Id,
                missileLockIndex: shipA.Index,
                activeTarget: nonCrosshairActive);

            Assert.AreEqual(1, deadLockFallback);
        }

        [Test]
        public void ResolveMissileDestination_FallsBackToActiveTargetWhenUnlocked()
        {
            var guard = MakeCandidate(SpaceMissileTargetKind.Guard, 0, "guard:0:a", new CosmicVec3(0f, 0f, 200f));
            var fleet = MakeCandidate(SpaceMissileTargetKind.FleetHostile, 1, "fleet:1:b", new CosmicVec3(100f, 0f, 300f));
            var monster = MakeCandidate(SpaceMissileTargetKind.SpaceMonster, 2, "monster:2:c", new CosmicVec3(-100f, 0f, 400f));
            var candidates = new List<SpaceAimCandidate> { guard, fleet, monster };

            for (int i = 0; i < candidates.Count; i++)
            {
                var cand = candidates[i];
                var active = new SpaceActiveTargetDecision
                {
                    HasTarget = true,
                    CandidateListIndex = i,
                    Kind = cand.Kind,
                    Id = cand.Id,
                    Index = cand.Index,
                    Source = i == 0 ? SpaceTargetSource.ProximityFallback : SpaceTargetSource.ManualLock
                };

                int resolved = SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                    candidates,
                    missileLockConfirmed: false,
                    missileLockKind: SpaceMissileTargetKind.None,
                    missileLockId: string.Empty,
                    missileLockIndex: -1,
                    activeTarget: active);

                Assert.AreEqual(i, resolved);
            }

            Assert.AreEqual(-1, SpaceAimTargetingRules.ResolveMissileDestinationIndex(
                candidates,
                false,
                SpaceMissileTargetKind.None,
                string.Empty,
                -1,
                default));
        }

        [Test]
        public void ShouldSwitchMissileLockOnCrosshair_DetectsTargetChange()
        {
            Assert.IsFalse(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1,
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1));

            Assert.IsFalse(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1,
                false, SpaceMissileTargetKind.None, string.Empty, -1));

            Assert.IsTrue(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                false, SpaceMissileTargetKind.None, string.Empty, -1,
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1));

            Assert.IsTrue(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1,
                true, SpaceMissileTargetKind.FleetHostile, "guard:1:a", 1));

            Assert.IsTrue(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1,
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 2));

            Assert.IsTrue(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1,
                true, SpaceMissileTargetKind.Guard, "guard:1:b", 1));

            Assert.IsFalse(SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                true, SpaceMissileTargetKind.Guard, string.Empty, 1,
                true, SpaceMissileTargetKind.Guard, "guard:1:a", 1));
        }

        [Test]
        public void OrthogonalMissionFlag_PreservedWithoutBlockingTargeting()
        {
            var missionBoss = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile, 0, "fleet:0:boss", new CosmicVec3(0f, 0f, 600f), isMission: true, isBoss: true);
            var missionGuard = MakeCandidate(
                SpaceMissileTargetKind.Guard, 1, "guard:1:ms_raider", new CosmicVec3(400f, 0f, 0f), isMission: true, isBoss: false);
            var pirateGuard = MakeCandidate(
                SpaceMissileTargetKind.Guard, 2, "guard:2:pirate", new CosmicVec3(-250f, 0f, 0f), isMission: false, isBoss: false);
            var fleetEscort = MakeCandidate(
                SpaceMissileTargetKind.FleetHostile, 3, "fleet:3:escort", new CosmicVec3(0f, 350f, 0f), isMission: false, isBoss: false);
            var monster = MakeCandidate(
                SpaceMissileTargetKind.SpaceMonster, 4, "monster:4:wyrm", new CosmicVec3(0f, -350f, 0f), hitRadius: 7f, isMission: false, isBoss: false);

            var candidates = new List<SpaceAimCandidate> { missionBoss, missionGuard, pirateGuard, fleetEscort, monster };
            var aimDirs = new[]
            {
                new CosmicVec3(0f, 0f, 1f),
                new CosmicVec3(1f, 0f, 0f),
                new CosmicVec3(-1f, 0f, 0f),
                new CosmicVec3(0f, 1f, 0f),
                new CosmicVec3(0f, -1f, 0f)
            };

            for (int i = 0; i < candidates.Count; i++)
            {
                SpaceActiveTargetDecision decision = SpaceAimTargetingRules.ResolveActiveTarget(
                    candidates,
                    CosmicVec3.Zero,
                    aimDirs[i],
                    CosmicVec3.Zero,
                    false, SpaceMissileTargetKind.None, string.Empty, -1, 0f,
                    false, SpaceMissileTargetKind.None, string.Empty, -1);

                Assert.IsTrue(decision.HasTarget);
                Assert.AreEqual(SpaceTargetSource.CrosshairAim, decision.Source);
                Assert.AreEqual(i, decision.CandidateListIndex);
                Assert.AreEqual(candidates[i].Kind, decision.Kind);
                Assert.AreEqual(candidates[i].Id, decision.Id);
            }

            Assert.IsTrue(candidates[0].IsMissionTarget);
            Assert.IsTrue(candidates[1].IsMissionTarget);
            Assert.IsFalse(candidates[2].IsMissionTarget);
            Assert.IsFalse(candidates[3].IsMissionTarget);
            Assert.IsFalse(candidates[4].IsMissionTarget);

            // FindCandidateIndex handles shifted index via unique Id and rejects ambiguous empty-index match.
            Assert.AreEqual(2, SpaceAimTargetingRules.FindCandidateIndex(candidates, SpaceMissileTargetKind.Guard, "guard:2:pirate", 99));
            Assert.AreEqual(3, SpaceAimTargetingRules.FindCandidateIndex(candidates, SpaceMissileTargetKind.FleetHostile, string.Empty, 3));
            Assert.AreEqual(-1, SpaceAimTargetingRules.FindCandidateIndex(candidates, SpaceMissileTargetKind.SpaceMonster, "guard:2:pirate", 2));

            // Lead point sanity for moving targets.
            bool hasLead = SpaceAimTargetingRules.TryComputeLeadPoint(
                CosmicVec3.Zero,
                new CosmicVec3(0f, 0f, 200f),
                new CosmicVec3(20f, 0f, 0f),
                projectileSpeed: 200f,
                maxLeadSeconds: 2.0f,
                out CosmicVec3 leadPos);

            Assert.IsTrue(hasLead);
            Assert.Greater(leadPos.X, 15f);
            Assert.LessOrEqual(leadPos.X, 40f);
            Assert.AreEqual(200f, leadPos.Z, 0.05f);
        }

        [Test]
        public void SourceGuard_AimTargetingAndSnapshot_HaveNoStoryBattleLockout()
        {
            string guardsCode = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"));
            string updateBody = ExtractMethodBody(guardsCode, "private void UpdateTargetLockSnapshot(Vector3 playerPos)");

            Assert.IsFalse(
                StoryLockoutRegex.IsMatch(updateBody),
                "UpdateTargetLockSnapshot must not lock out non-mission enemies during IsCosmicStoryBattleActive.");
            StringAssert.DoesNotContain("_lockedEnemy = null;", updateBody);

            string aimPartialCode = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.AimTargeting.cs"));
            Assert.IsFalse(
                StoryLockoutRegex.IsMatch(aimPartialCode),
                "SpaceFlightWorld3DController.AimTargeting.cs must not clear _lockedEnemy during IsCosmicStoryBattleActive.");
            StringAssert.Contains("SpaceAimTargetingRules.ResolveActiveTarget(", aimPartialCode);
        }

        [Test]
        public void SourceGuard_MissileLockOn_AllowsGuardsDuringStoryBattles()
        {
            string lockOnCode = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.MissileLockOn.cs"));

            StringAssert.DoesNotContain(
                "!IsCosmicStoryBattleActive",
                lockOnCode,
                "MissileLockOn.cs must never exclude guards via !IsCosmicStoryBattleActive.");
            Assert.IsFalse(
                StoryTernaryExcludeGuardRegex.IsMatch(lockOnCode),
                "MissileLockOn.cs must not return default for guards during IsCosmicStoryBattleActive.");
        }

        [Test]
        public void SourceGuard_FireSinglePlayerMissile_RoutesUnifiedWithoutUnconditionalAlternateHijack()
        {
            string guardsCode = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"));
            string fireBody = ExtractMethodBody(guardsCode, "private void FireSinglePlayerMissile(int idx)");

            StringAssert.Contains(
                "ResolveUnifiedMissileDestination(",
                fireBody,
                "FireSinglePlayerMissile must route missile destination through ResolveUnifiedMissileDestination.");
            Assert.IsFalse(
                Regex.IsMatch(fireBody, @"if\s*\(\s*swarmId\s*%\s*2\s*==\s*1\s*\)"),
                "FireSinglePlayerMissile must not unconditionally hijack odd missiles to alternate guards.");
        }

        [Test]
        public void SourceGuard_TargetingFiles_ZeroForbiddenUnicodeIconsShadersAndBlendAdd()
        {
            string[] files =
            {
                "Scripts/Core/Cosmos/SpaceAimTargetingRules.cs",
                "Scripts/Presentation/SpaceFlightWorld3DController.AimTargeting.cs",
                "Scripts/Presentation/UI/SpaceFlightHudOverlay.MissionAndTarget.cs"
            };

            var violations = new List<string>();
            foreach (string rel in files)
            {
                string fileName = Path.GetFileName(rel);
                string stripped = StripCSharpComments(ReadAssetsFile(rel));

                CollectForbiddenIconsInStringLiterals(fileName, stripped, violations);

                foreach (Match m in ForbiddenShaderRegex.Matches(stripped))
                {
                    violations.Add($"{fileName}: forbidden shader {m.Value}");
                }

                foreach (Match m in BlendAddEnableRegex.Matches(stripped))
                {
                    violations.Add($"{fileName}: forbidden {m.Value}");
                }
            }

            Assert.IsEmpty(
                violations,
                "Forbidden Unicode icons, Built-In shaders, or EnableKeyword(\"_BLENDMODE_ADD\") found:\n"
                + string.Join("\n", violations));
        }
    }
}
