using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite covering Hydra / Strategic Mini-Boss movement,
    /// attack VFX origin &amp; parity, animation lifecycle, audio bank routing, banner layout,
    /// and hygiene guards (zero forbidden Unicode icons, Built-In shaders, or additive keyword).
    /// Uses directory traversal (no UnityEngine dependency) so it compiles and runs in both
    /// Unity EditMode and the standalone Roslyn PureCore net8.0 runner.
    /// </summary>
    public sealed class HydraMovementAndAttackRegressionTests
    {
        private const long MaxQuarryHydraFbxBytes = 4_500_000L;

        private static readonly string[] TouchedHydraFiles =
        {
            "Scripts/Presentation/KharDunWorldCombatController.StrategicMiniBosses.cs",
            "Scripts/Presentation/Combat/PlanetaryMonsterAnimationDriver.cs",
            "Scripts/Presentation/Combat/PlanetaryMonsterVfxFactory.cs",
            "Scripts/Presentation/UI/PlanetaryMonsterSkillUxOverlay.cs",
            "Scripts/Presentation/UI/JackpotCollectorBannerHud.cs",
            "Tests/EditMode/HydraMovementAndAttackRegressionTests.cs"
        };

        // Split literal fragments so this test file never triggers its own source-guard scan.
        private static readonly Regex ForbiddenShaderRegex = new Regex(
            "Shader\\.Find\\s*\\(\\s*\"("
            + "Unlit/" + "Transparent|"
            + "Unlit/" + "Color|"
            + "Standard|"
            + "Particles/" + "Standard Unlit"
            + ")\"\\s*\\)",
            RegexOptions.Compiled);

        private static readonly Regex BlendAddEnableRegex = new Regex(
            "EnableKeyword\\s*\\(\\s*\"_BLENDMODE_" + "ADD\"\\s*\\)",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRegex = new Regex(
            @"\\U([0-9A-Fa-f]{8})|\\u([0-9A-Fa-f]{4})",
            RegexOptions.Compiled);

        private static readonly Regex LegacySpeedResetRegex = new Regex(
            @"\bst\.speed\s*=\s*1f\s*;",
            RegexOptions.Compiled);

        private static readonly Regex WalkClockGuardRegex = new Regex(
            @"if\s*\(\s*speed01\s*>\s*0\.02f\s*\|\|\s*_currentWeights\[\(int\)PlanetaryMonsterAnimState\.Walk\]\s*>\s*0\.05f\s*\)\s*_walkLoopClock\s*\+=",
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
        public void MysticAudioCatalog_MiniBossIdle_ResolvesToIdleLoop()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] miniBossIds = MysticAudioCatalog.AllMiniBossIds;
            Assert.IsNotNull(miniBossIds);
            Assert.GreaterOrEqual(miniBossIds.Length, 5, "Expected all 5 mini-boss audio banks.");
            CollectionAssert.Contains(miniBossIds, StrategicMiniBossCatalog.IdHydraGeneral);

            foreach (string id in miniBossIds)
            {
                string idlePath = MysticAudioCatalog.ResolveMonsterActionPath(id, MysticMonsterAction.Idle);
                string idleLoopPath = MysticAudioCatalog.ResolveMonsterActionPath(id, MysticMonsterAction.IdleLoop);

                Assert.IsFalse(string.IsNullOrWhiteSpace(idlePath), $"Idle audio path missing for {id}.");
                StringAssert.StartsWith(MysticAudioCatalog.MiniBossPrefix, idlePath, $"Unexpected audio bank prefix for {id}.");
                StringAssert.EndsWith("_idle_loop", idlePath, $"Mini-boss {id} Idle must resolve to idle_loop.");
                Assert.AreEqual(idleLoopPath, idlePath, $"Idle and IdleLoop must resolve to the same clip for {id}.");

                string oggPath = Path.Combine(
                    assetsRoot,
                    "Resources",
                    (idlePath + ".ogg").Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(File.Exists(oggPath), $"Missing mini-boss idle loop audio on disk: {oggPath}");
                Assert.Greater(new FileInfo(oggPath).Length, 0L, $"Mini-boss idle loop audio is empty: {oggPath}");
                Assert.IsTrue(File.Exists(oggPath + ".meta"), $"Missing audio .meta on disk: {oggPath}.meta");
            }
        }

        [Test]
        public void SourceGuard_MonsterWeapons_DoesNotAttachProceduralStanceOverMiniBossAnim()
        {
            string src = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/KharDunWorldCombatController.MonsterWeapons.cs"));

            StringAssert.Contains("e.MiniBossAnim == null", src,
                "ArmWorldEnemy must guard MonsterProceduralCombatStance attachment with e.MiniBossAnim == null.");
            StringAssert.Contains("if (e.IsStrategicMiniBoss) return;", src,
                "ArmWorldEnemy must skip humanoid weapon attachment for strategic mini-bosses.");
        }

        [Test]
        public void SourceGuard_StrategicMiniBosses_UsesHeadBoneOrigin_ConeParity_AndReflectDomeDuration()
        {
            string src = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/KharDunWorldCombatController.StrategicMiniBosses.cs"));

            StringAssert.Contains("TryGetPrimaryHeadWorldPosition", src);
            StringAssert.Contains("CancelActionOneShot", src);
            StringAssert.Contains("ComputeBalancedEarlyHitDamage", src);
            StringAssert.Contains("coneHalfAngleDeg", src);
            StringAssert.Contains("overrideRadius", src);
            StringAssert.Contains("domeCenterYOverride", src);
            StringAssert.Contains("MysticMonsterAction.Attack", src);

            StringAssert.Contains("isEng ? \"WARD +SHIELD\" : \"\u00C9GIDE +ESCUDO\"", src,
                "Ward popup must be localized PT/EN instead of hardcoded English WARD +SHIELD.");
            Assert.IsFalse(
                Regex.IsMatch(src, @",\s*""WARD \+SHIELD""\s*\)"),
                "Found unlocalized standalone WARD +SHIELD popup fallback.");

            StringAssert.DoesNotContain(
                "skill.StatusEffect == StatusEffectType.Poison ? ElementType.Earth : ElementType.Dark",
                src,
                "Inline ElementType.Dark fallback must stay replaced by ResolveMiniBossSkillElement.");

            string elementBody = ExtractMethodBody(src, "private static ElementType ResolveMiniBossSkillElement(");
            StringAssert.Contains("TriHeadForgeHydra", elementBody);
            StringAssert.Contains("IdHydraGeneral", elementBody);
            Assert.IsTrue(
                Regex.IsMatch(elementBody, @"TriHeadForgeHydra[\s\S]*?return\s+skill\.StatusEffect\s*==\s*StatusEffectType\.Stun\s*\?\s*ElementType\.Earth\s*:\s*ElementType\.Fire\s*;"),
                "TriHeadForgeHydra must resolve to ElementType.Earth (Stun) or ElementType.Fire instead of ElementType.Dark.");
        }

        [Test]
        public void SourceGuard_PlanetaryMonsterAnimationDriver_ExposesHeadSocketsAndCancelOneShot()
        {
            string src = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/Combat/PlanetaryMonsterAnimationDriver.cs"));

            StringAssert.Contains("public bool TryGetPrimaryHeadWorldPosition(out Vector3 worldPos)", src);
            StringAssert.Contains("public int TryGetHeadWorldPositions(List<Vector3> results)", src);
            StringAssert.Contains("public void CancelActionOneShot(bool clearDefend = false)", src);
            Assert.IsTrue(WalkClockGuardRegex.IsMatch(src),
                "PlanetaryMonsterAnimationDriver must gate _walkLoopClock advance on speed01 / Walk weight.");
            StringAssert.Contains("GetComponentInChildren<Animator>(true)", src,
                "Must preserve GetComponentInChildren<Animator>(true) lookup.");
            StringAssert.DoesNotContain("GetComponent<Animator>(", src,
                "Must not regress to shallow GetComponent<Animator>().");
        }

        [Test]
        public void SourceGuard_LegacyAnimators_SyncFullClipLengthsWithoutTruncation()
        {
            string universalSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/Combat/UniversalMonsterIdleAndCombatAnimator.cs"));
            int syncOccurrences = Regex.Matches(universalSrc, @"\bSyncLegacyClipDurations\s*\(").Count;
            Assert.GreaterOrEqual(syncOccurrences, 3,
                "UniversalMonsterIdleAndCombatAnimator must define and call SyncLegacyClipDurations() during setup and ResetAlive.");

            string legacyCtrlSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/MonsterAnimationController.cs"));
            Assert.IsTrue(LegacySpeedResetRegex.IsMatch(legacyCtrlSrc),
                "MonsterAnimationController must keep st.speed = 1f; reset.");
            StringAssert.Contains("_deathClipLength", legacyCtrlSrc,
                "MonsterAnimationController must cache and apply _deathClipLength.");
        }

        [Test]
        public void SourceGuard_SquadEntityView_RoutesQuarryHydraToPlanetaryDriver()
        {
            string src = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/SquadBattle/SquadEntityView.cs"));

            StringAssert.Contains("\"monster_dragao_tres_cabecas\"", src,
                "SquadEntityView must detect the quarry hydra model species id.");
            StringAssert.Contains("StrategicMiniBossCatalog.IdHydraGeneral", src,
                "SquadEntityView must map monster_dragao_tres_cabecas to StrategicMiniBossCatalog.IdHydraGeneral.");
            StringAssert.Contains("StrategicMiniBossCatalog.GetBySpeciesId(lookupId)", src,
                "SquadEntityView must pass the mapped lookupId into StrategicMiniBossCatalog.GetBySpeciesId.");
        }

        [Test]
        public void SourceGuard_JackpotBanner_AvoidsPlanetaryTargetCardOverlap()
        {
            string overlaySrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/PlanetaryMonsterSkillUxOverlay.cs"));
            string bannerSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/JackpotCollectorBannerHud.cs"));

            StringAssert.Contains("public static bool IsAnyTargetCardVisible", overlaySrc,
                "PlanetaryMonsterSkillUxOverlay must expose IsAnyTargetCardVisible.");
            StringAssert.Contains("BelowPlanetaryCardTopPx", bannerSrc,
                "JackpotCollectorBannerHud must define and apply BelowPlanetaryCardTopPx.");
            StringAssert.Contains("PlanetaryMonsterSkillUxOverlay.IsAnyTargetCardVisible", bannerSrc,
                "JackpotCollectorBannerHud must check PlanetaryMonsterSkillUxOverlay.IsAnyTargetCardVisible.");
        }

        [Test]
        public void SourceGuard_ModifiedHydraFiles_ZeroForbiddenUnicodeShadersOrBlendAdd()
        {
            var unicodeViolations = new List<string>();
            var shaderViolations = new List<string>();
            var blendAddViolations = new List<string>();

            foreach (string rel in TouchedHydraFiles)
            {
                string fileName = Path.GetFileName(rel);
                string stripped = StripCSharpComments(ReadAssetsFile(rel));

                CollectForbiddenIconsInStringLiterals(fileName, stripped, unicodeViolations);

                foreach (Match m in ForbiddenShaderRegex.Matches(stripped))
                {
                    shaderViolations.Add($"{fileName}: {m.Value}");
                }

                foreach (Match m in BlendAddEnableRegex.Matches(stripped))
                {
                    blendAddViolations.Add($"{fileName}: {m.Value}");
                }
            }

            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode emoji/icon glyph(s) found:\n" + string.Join("\n", unicodeViolations));
            Assert.IsEmpty(shaderViolations,
                "Forbidden Built-In shader lookup(s) found:\n" + string.Join("\n", shaderViolations));
            Assert.IsEmpty(blendAddViolations,
                "Forbidden additive blend keyword enable(s) found:\n" + string.Join("\n", blendAddViolations));
        }

        [Test]
        public void HydraCatalogs_ValidSkillsAndMetaFilesExist()
        {
            StrategicMiniBossPlacementDef hydra = StrategicMiniBossCatalog.GetBySpeciesId(StrategicMiniBossCatalog.IdHydraGeneral);
            Assert.IsNotNull(hydra, "StrategicMiniBossCatalog must contain IdHydraGeneral.");
            Assert.IsNotNull(hydra.Species, "Quarry hydra placement must define Species metadata.");
            Assert.IsNotNull(hydra.Species.Skills, "Quarry hydra species must define Skills.");
            Assert.AreEqual(3, hydra.Species.Skills.Count, "Quarry hydra must expose exactly 3 skills.");

            Assert.AreEqual(PlanetaryMonsterSkillDelivery.ConeBreath, hydra.Species.Skills[0].DeliveryKind);
            Assert.AreEqual(PlanetaryMonsterSkillDelivery.WardBastion, hydra.Species.Skills[1].DeliveryKind);
            Assert.AreEqual(PlanetaryMonsterSkillDelivery.GroundNova, hydra.Species.Skills[2].DeliveryKind);

            for (int i = 0; i < hydra.Species.Skills.Count; i++)
            {
                PlanetaryMonsterSkillDef sk = hydra.Species.Skills[i];
                Assert.IsNotNull(sk, $"Hydra skill slot {i} must not be null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(sk.SkillId), $"Hydra skill slot {i} SkillId missing.");
                Assert.Greater(sk.CooldownSec, 0f, $"Hydra skill {sk.SkillId} CooldownSec must be positive.");
                Assert.Greater(sk.RangeMeters, 0f, $"Hydra skill {sk.SkillId} RangeMeters must be positive.");
            }

            string assetsRoot = ResolveGameAssetsRoot();
            string dragaoFbx = Path.Combine(assetsRoot, "Resources", "Models", "KharDun", "monster_dragao_tres_cabecas.fbx");
            Assert.IsTrue(File.Exists(dragaoFbx), $"Missing quarry hydra FBX: {dragaoFbx}");
            Assert.IsTrue(File.Exists(dragaoFbx + ".meta"), $"Missing quarry hydra FBX .meta: {dragaoFbx}.meta");
            long dragaoSize = new FileInfo(dragaoFbx).Length;
            Assert.Greater(dragaoSize, 0L, "monster_dragao_tres_cabecas.fbx must be non-empty.");
            Assert.Less(dragaoSize, MaxQuarryHydraFbxBytes,
                $"monster_dragao_tres_cabecas.fbx size ({dragaoSize} bytes) must stay below {MaxQuarryHydraFbxBytes} bytes.");

            string mechFbx = Path.Combine(assetsRoot, "Resources", "Models", "Monsters", "monster_mechanical_dragon.fbx");
            Assert.IsTrue(File.Exists(mechFbx), $"Missing mechanical dragon FBX: {mechFbx}");
            Assert.IsTrue(File.Exists(mechFbx + ".meta"), $"Missing mechanical dragon FBX .meta: {mechFbx}.meta");
            Assert.Greater(new FileInfo(mechFbx).Length, 0L, "monster_mechanical_dragon.fbx must be non-empty.");
        }
    }
}
