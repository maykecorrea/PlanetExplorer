using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression tests for Kael's calm relaxed idle priority,
    /// forbidden combat stance filtering, and source-level guards across catalogs
    /// and HeroAnimationController partial files.
    /// Zero engine dependencies; pure LF; pure ASCII.
    /// </summary>
    public sealed class KaelIdleRelaxedRegressionTests
    {
        private const string KaelAuthoredIdle = "Idle_Authored_hero_prince_anu";
        private const string PsionicoAuthoredIdle = "Idle_Authored_psionico";
        private const string UnarmedIdle = "Pro_Melee_Axe_Pack_unarmed idle";
        private const string StandingIdle = "Pro_Melee_Axe_Pack_standing idle";
        private const string MaleOfficialIdle = "Idle_Parado_Masculino";
        private const string PistolRelaxedIdle = "Pistol_Idle_Relaxado";
        private const string GuardIdle = "Idle_Combate_Guarda";
        private const string RifleRelaxedBuggyIdle = "Rifle_Idle_Espingarda";
        private const string SwordShieldIdle = "Sword_and_Shield_Pack_sword and shield idle";
        private const string SwordShieldIdle2 = "Sword_and_Shield_Pack_sword and shield idle (2)";
        private const string SwordShieldIdle3 = "Sword_and_Shield_Pack_sword and shield idle (3)";
        private const string SwordShieldIdle4 = "Sword_and_Shield_Pack_sword and shield idle (4)";

        [TestCase(SwordShieldIdle)]
        [TestCase(SwordShieldIdle2)]
        [TestCase(SwordShieldIdle3)]
        [TestCase(SwordShieldIdle4)]
        [TestCase("SWORD_AND_SHIELD_PACK_SWORD AND SHIELD IDLE (4)")]
        [TestCase(GuardIdle)]
        [TestCase("idle_combate_guarda")]
        [TestCase(RifleRelaxedBuggyIdle)]
        [TestCase("ClassAnim_Stance_Guerreiro")]
        [TestCase("ClassAnim_Stance_Mago")]
        [TestCase("Capoeira_Pack_ginga")]
        [TestCase("Capoeira_Pack_ginga variation 1")]
        public void IsForbiddenRelaxedCombatClip_FlagsCombatAndSquatStances(string clipName)
        {
            Assert.IsTrue(
                HeroRelaxedIdleRules.IsForbiddenRelaxedCombatClip(clipName),
                $"Expected combat/squat clip '{clipName}' to be forbidden as a relaxed exploration idle.");
        }

        [TestCase(KaelAuthoredIdle)]
        [TestCase(UnarmedIdle)]
        [TestCase(StandingIdle)]
        [TestCase(MaleOfficialIdle)]
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void IsForbiddenRelaxedCombatClip_AllowsCalmIdlesAndEmptyValues(string clipName)
        {
            Assert.IsFalse(
                HeroRelaxedIdleRules.IsForbiddenRelaxedCombatClip(clipName),
                $"Expected clip '{clipName ?? "<null>"}' NOT to be flagged as a forbidden relaxed combat stance.");
        }

        [Test]
        public void IsAuthoredIdleClip_DistinguishesAuthoredFromGenericClips()
        {
            Assert.IsTrue(HeroRelaxedIdleRules.IsAuthoredIdleClip(KaelAuthoredIdle));
            Assert.IsTrue(HeroRelaxedIdleRules.IsAuthoredIdleClip("idle_authored_psionico"));
            Assert.IsFalse(HeroRelaxedIdleRules.IsAuthoredIdleClip(UnarmedIdle));
            Assert.IsFalse(HeroRelaxedIdleRules.IsAuthoredIdleClip(MaleOfficialIdle));
            Assert.IsFalse(HeroRelaxedIdleRules.IsAuthoredIdleClip(null));
            Assert.IsFalse(HeroRelaxedIdleRules.IsAuthoredIdleClip(string.Empty));
        }

        [TestCase(SwordShieldIdle, UnarmedIdle)]
        [TestCase(SwordShieldIdle4, UnarmedIdle)]
        [TestCase(UnarmedIdle, UnarmedIdle)]
        [TestCase(SwordShieldIdle3, SwordShieldIdle)]
        public void Kael_WithSwordAndShieldOrOneHandBlade_ResolvesAuthoredIdleFirst_AndNeverIncludesSquatIdle(
            string profileFallbackOrLegacyWeaponIdle,
            string weaponRelaxedIdleClip)
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: null,
                preferredIdleOverride: null,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: profileFallbackOrLegacyWeaponIdle,
                weaponRelaxedIdleClip: weaponRelaxedIdleClip);

            Assert.IsNotEmpty(candidates);
            Assert.AreEqual(KaelAuthoredIdle, candidates[0]);
            AssertNoForbiddenCandidates(candidates);

            string resolved = HeroRelaxedIdleRules.ResolvePreferredRelaxedIdleClip(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: null,
                preferredIdleOverride: null,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: profileFallbackOrLegacyWeaponIdle,
                weaponRelaxedIdleClip: weaponRelaxedIdleClip);

            Assert.AreEqual(KaelAuthoredIdle, resolved);
        }

        [Test]
        public void NonAuthoredHero_WithBuggySwordAndShieldWeaponIdle_SkipsForbiddenClip_AndFallsBackToCalmIdle()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: null,
                preferredIdleOverride: null,
                profileIdleClip: SwordShieldIdle2,
                profileIdleFallbackClip: SwordShieldIdle3,
                weaponRelaxedIdleClip: SwordShieldIdle);

            Assert.AreEqual(HeroRelaxedIdleRules.CalmFallbackIdleClip, candidates[0]);
            Assert.AreEqual(UnarmedIdle, HeroRelaxedIdleRules.CalmFallbackIdleClip);
            AssertNoForbiddenCandidates(candidates);

            string resolved = HeroRelaxedIdleRules.ResolvePreferredRelaxedIdleClip(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: null,
                preferredIdleOverride: null,
                profileIdleClip: null,
                profileIdleFallbackClip: null,
                weaponRelaxedIdleClip: SwordShieldIdle4);

            Assert.AreEqual(HeroRelaxedIdleRules.CalmFallbackIdleClip, resolved);
        }

        [Test]
        public void Kael_WithPsionicoArcanaAndTwoHandHeavy_ResolvesArcanaExplorationIdleFirst()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: true,
                arcanaExplorationIdleClip: PsionicoAuthoredIdle,
                preferredIdleOverride: null,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: UnarmedIdle,
                weaponRelaxedIdleClip: StandingIdle);

            Assert.AreEqual(PsionicoAuthoredIdle, candidates[0]);
            Assert.IsTrue(candidates.IndexOf(KaelAuthoredIdle) > 0);
            Assert.IsTrue(candidates.IndexOf(StandingIdle) > candidates.IndexOf(KaelAuthoredIdle));
            AssertNoForbiddenCandidates(candidates);
        }

        [Test]
        public void CustomAvatar_AvatarBodyM_BeatsGunArcanaOverrideProfileAndWeapon()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: UnarmedIdle,
                hasGunFamily: true,
                gunRelaxedIdleClip: PistolRelaxedIdle,
                arcanaPersonalityActive: true,
                arcanaExplorationIdleClip: PsionicoAuthoredIdle,
                preferredIdleOverride: MaleOfficialIdle,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: StandingIdle,
                weaponRelaxedIdleClip: SwordShieldIdle4);

            Assert.AreEqual(UnarmedIdle, candidates[0]);
            AssertNoForbiddenCandidates(candidates);
        }

        [Test]
        public void GunFamily_WhenNonForbidden_BeatsArcanaAndProfileAuthoredIdle()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: null,
                hasGunFamily: true,
                gunRelaxedIdleClip: PistolRelaxedIdle,
                arcanaPersonalityActive: true,
                arcanaExplorationIdleClip: PsionicoAuthoredIdle,
                preferredIdleOverride: MaleOfficialIdle,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: UnarmedIdle,
                weaponRelaxedIdleClip: StandingIdle);

            Assert.AreEqual(PistolRelaxedIdle, candidates[0]);
            Assert.IsTrue(candidates.IndexOf(PsionicoAuthoredIdle) > 0);
            Assert.IsTrue(candidates.IndexOf(KaelAuthoredIdle) > candidates.IndexOf(PsionicoAuthoredIdle));
            AssertNoForbiddenCandidates(candidates);
        }

        [Test]
        public void GunFamily_WhenGunIdleIsForbiddenRiflePose_SkipsItAndFallsBackToArcanaOrProfile()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: null,
                hasGunFamily: true,
                gunRelaxedIdleClip: RifleRelaxedBuggyIdle,
                arcanaPersonalityActive: true,
                arcanaExplorationIdleClip: PsionicoAuthoredIdle,
                preferredIdleOverride: null,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: UnarmedIdle,
                weaponRelaxedIdleClip: StandingIdle);

            Assert.AreEqual(PsionicoAuthoredIdle, candidates[0]);
            AssertNoForbiddenCandidates(candidates);
        }

        [Test]
        public void ShowcaseOverride_BeatsNonArcanaProfileAndWeaponIdles()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: null,
                preferredIdleOverride: MaleOfficialIdle,
                profileIdleClip: KaelAuthoredIdle,
                profileIdleFallbackClip: UnarmedIdle,
                weaponRelaxedIdleClip: StandingIdle);

            Assert.AreEqual(MaleOfficialIdle, candidates[0]);
            Assert.IsTrue(candidates.IndexOf(KaelAuthoredIdle) > 0);
            Assert.IsTrue(candidates.IndexOf(StandingIdle) > candidates.IndexOf(KaelAuthoredIdle));
            AssertNoForbiddenCandidates(candidates);
        }

        [Test]
        public void BuildRelaxedIdleCandidateOrder_DeduplicatesCaseInsensitively()
        {
            List<string> candidates = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: "  ",
                hasGunFamily: false,
                gunRelaxedIdleClip: null,
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: null,
                preferredIdleOverride: KaelAuthoredIdle,
                profileIdleClip: KaelAuthoredIdle.ToUpperInvariant(),
                profileIdleFallbackClip: UnarmedIdle.ToUpperInvariant(),
                weaponRelaxedIdleClip: UnarmedIdle,
                defaultFallbackIdleClip: UnarmedIdle.ToUpperInvariant());

            Assert.AreEqual(2, candidates.Count);
            Assert.AreEqual(KaelAuthoredIdle, candidates[0]);
            Assert.AreEqual(UnarmedIdle, candidates[1]);
        }

        [Test]
        public void BuildRelaxedIdleCandidateOrder_WhenAllInputsForbiddenOrEmpty_ReturnsCalmFallbackIdleClip()
        {
            List<string> allForbidden = HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder(
                customAvatarIdleClip: GuardIdle,
                hasGunFamily: true,
                gunRelaxedIdleClip: RifleRelaxedBuggyIdle,
                arcanaPersonalityActive: true,
                arcanaExplorationIdleClip: "ClassAnim_Stance_Guerreiro",
                preferredIdleOverride: "Capoeira_Pack_ginga variation 1",
                profileIdleClip: SwordShieldIdle,
                profileIdleFallbackClip: SwordShieldIdle3,
                weaponRelaxedIdleClip: SwordShieldIdle4,
                defaultFallbackIdleClip: SwordShieldIdle2);

            Assert.AreEqual(1, allForbidden.Count);
            Assert.AreEqual(HeroRelaxedIdleRules.CalmFallbackIdleClip, allForbidden[0]);

            string resolvedEmpty = HeroRelaxedIdleRules.ResolvePreferredRelaxedIdleClip(
                customAvatarIdleClip: null,
                hasGunFamily: false,
                gunRelaxedIdleClip: "",
                arcanaPersonalityActive: false,
                arcanaExplorationIdleClip: "   ",
                preferredIdleOverride: null,
                profileIdleClip: "",
                profileIdleFallbackClip: null,
                weaponRelaxedIdleClip: " ",
                defaultFallbackIdleClip: "");

            Assert.AreEqual(HeroRelaxedIdleRules.CalmFallbackIdleClip, resolvedEmpty);
        }

        [Test]
        public void WeaponMotionStyleCatalog_SwordAndShieldAndOneHandBlade_UseUnarmedRelaxedIdle_AndKeepStraightLocomotion()
        {
            string personalitySource = StripLineAndBlockComments(
                ReadRepoFile("Game/Assets/Scripts/Presentation/CharacterIdlePersonalityCatalog.cs"));
            Assert.IsTrue(
                Regex.IsMatch(
                    personalitySource,
                    @"public\s+const\s+string\s+UnarmedIdle\s*=\s*""Pro_Melee_Axe_Pack_unarmed idle""\s*;"),
                "CharacterIdlePersonalityCatalog.UnarmedIdle must remain 'Pro_Melee_Axe_Pack_unarmed idle'.");

            string source = StripLineAndBlockComments(
                ReadRepoFile("Game/Assets/Scripts/Presentation/WeaponMotionStyleCatalog.cs"));

            AssertWeaponPresetRelaxedIdleAndLocomotion(source, "SwordAndShield");
            AssertWeaponPresetRelaxedIdleAndLocomotion(source, "OneHandBlade");
        }

        [Test]
        public void CharacterActionProfileCatalog_KaelKeepsAuthoredIdleAndAfk_WithNoSquatFallback()
        {
            string source = StripLineAndBlockComments(
                ReadRepoFile("Game/Assets/Scripts/Presentation/CharacterActionProfileCatalog.cs"));

            string kaelBlock = ExtractInitializerContainingMarker(source, "ProfileId = \"hero_prince_anu\"");

            AssertFieldEquals(kaelBlock, "IdleClip", "CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu", "hero_prince_anu");
            AssertFieldEquals(kaelBlock, "AfkClip", "CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu", "hero_prince_anu");

            string fallbackExpr = ReadFieldExpression(kaelBlock, "IdleClipFallback", "hero_prince_anu");
            Assert.IsFalse(
                fallbackExpr.IndexOf(SwordShieldIdle, StringComparison.OrdinalIgnoreCase) >= 0,
                $"hero_prince_anu.IdleClipFallback must not reference squat clip '{SwordShieldIdle}'. Found: {fallbackExpr}");
        }

        [Test]
        public void HeroAnimationControllers_DelegateRelaxedIdleAndForbiddenFilterToHeroRelaxedIdleRules()
        {
            string mainSource = StripLineAndBlockComments(
                ReadRepoFile("Game/Assets/Scripts/Presentation/HeroAnimationController.cs"));
            string combatReadySource = StripLineAndBlockComments(
                ReadRepoFile("Game/Assets/Scripts/Presentation/HeroAnimationController.CombatReady.cs"));

            Assert.IsTrue(
                mainSource.Contains("HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder("),
                "HeroAnimationController.cs must call HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder.");

            Assert.IsTrue(
                combatReadySource.Contains("HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder("),
                "HeroAnimationController.CombatReady.cs must call HeroRelaxedIdleRules.BuildRelaxedIdleCandidateOrder.");

            string filterBody = ExtractMethodBodyOrExpression(combatReadySource, "IsCombatOrGunStanceClipName");
            Assert.IsTrue(
                filterBody.Contains("HeroRelaxedIdleRules.IsForbiddenRelaxedCombatClip("),
                "HeroAnimationController.CombatReady.cs IsCombatOrGunStanceClipName must delegate to HeroRelaxedIdleRules.IsForbiddenRelaxedCombatClip.");
        }

        private static void AssertNoForbiddenCandidates(IReadOnlyList<string> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                string clip = candidates[i];
                Assert.IsFalse(
                    HeroRelaxedIdleRules.IsForbiddenRelaxedCombatClip(clip),
                    $"Candidate[{i}]='{clip}' is forbidden for relaxed idle.");
                Assert.IsFalse(
                    clip.StartsWith(SwordShieldIdle, StringComparison.OrdinalIgnoreCase),
                    $"Candidate[{i}]='{clip}' must never be a Sword_and_Shield squat idle.");
            }
        }

        private static void AssertWeaponPresetRelaxedIdleAndLocomotion(string strippedSource, string styleName)
        {
            Match markerMatch = Regex.Match(
                strippedSource,
                $@"_presets\[WeaponMotionStyle\.{Regex.Escape(styleName)}\]\s*=\s*new\s+WeaponMotionPreset\b");
            Assert.IsTrue(markerMatch.Success, $"Could not locate preset assignment for '{styleName}' in WeaponMotionStyleCatalog.cs.");

            int openBrace = strippedSource.IndexOf('{', markerMatch.Index + markerMatch.Length);
            Assert.GreaterOrEqual(openBrace, 0, $"Could not locate opening brace for preset '{styleName}'.");
            string block = ExtractBalancedBraceBlock(strippedSource, openBrace);

            string relaxedExpr = ReadFieldExpression(block, "RelaxedIdleClip", styleName);
            Assert.IsFalse(
                relaxedExpr.IndexOf(SwordShieldIdle, StringComparison.OrdinalIgnoreCase) >= 0,
                $"{styleName}.RelaxedIdleClip must not use squat clip '{SwordShieldIdle}'. Found: {relaxedExpr}");

            bool usesUnarmedIdle = string.Equals(relaxedExpr, "CharacterIdlePersonalityCatalog.UnarmedIdle", StringComparison.Ordinal)
                || string.Equals(relaxedExpr, $"\"{UnarmedIdle}\"", StringComparison.Ordinal);
            Assert.IsTrue(
                usesUnarmedIdle,
                $"{styleName}.RelaxedIdleClip must use CharacterIdlePersonalityCatalog.UnarmedIdle ('{UnarmedIdle}'). Found: {relaxedExpr}");

            AssertFieldEquals(block, "WalkForwardClip", "\"ANDARDOHEROI1\"", styleName);
            AssertFieldEquals(block, "RunForwardClip", "\"Running\"", styleName);
        }

        private static void AssertFieldEquals(string block, string fieldName, string expectedExpr, string contextName)
        {
            string actual = ReadFieldExpression(block, fieldName, contextName);
            Assert.AreEqual(
                expectedExpr,
                actual,
                $"{contextName}.{fieldName} expected '{expectedExpr}' but found '{actual}'.");
        }

        private static string ReadFieldExpression(string block, string fieldName, string contextName)
        {
            Match match = Regex.Match(block, $@"\b{Regex.Escape(fieldName)}\s*=\s*([^,;]+)");
            Assert.IsTrue(match.Success, $"Could not locate field '{fieldName}' in '{contextName}'.");
            return match.Groups[1].Value.Trim();
        }

        private static string ExtractInitializerContainingMarker(string strippedSource, string marker)
        {
            int markerIndex = strippedSource.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(markerIndex, 0, $"Could not locate marker '{marker}'.");

            int openBrace = strippedSource.LastIndexOf('{', markerIndex);
            Assert.GreaterOrEqual(openBrace, 0, $"Could not locate opening brace before marker '{marker}'.");
            return ExtractBalancedBraceBlock(strippedSource, openBrace);
        }

        private static string ExtractMethodBodyOrExpression(string strippedSource, string methodName)
        {
            Match match = Regex.Match(strippedSource, $@"\b{Regex.Escape(methodName)}\s*\([^)]*\)");
            Assert.IsTrue(match.Success, $"Could not locate method '{methodName}'.");

            int i = match.Index + match.Length;
            while (i < strippedSource.Length && char.IsWhiteSpace(strippedSource[i]))
            {
                i++;
            }

            if (i < strippedSource.Length && strippedSource[i] == '{')
            {
                return ExtractBalancedBraceBlock(strippedSource, i);
            }

            if (i + 1 < strippedSource.Length && strippedSource[i] == '=' && strippedSource[i + 1] == '>')
            {
                int semi = strippedSource.IndexOf(';', i + 2);
                Assert.GreaterOrEqual(semi, 0, $"Could not find terminating ';' for expression-bodied method '{methodName}'.");
                return strippedSource.Substring(i + 2, semi - (i + 2));
            }

            Assert.Fail($"Method '{methodName}' did not start with '{{' or '=>'.");
            return string.Empty;
        }

        private static string ExtractBalancedBraceBlock(string source, int openBraceIndex)
        {
            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && next == '"')
                        {
                            i++;
                            continue;
                        }
                        if (ch == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (ch == '\\' && i + 1 < source.Length)
                        {
                            i++;
                            continue;
                        }
                        if (ch == '"')
                        {
                            inString = false;
                        }
                    }
                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\' && i + 1 < source.Length)
                    {
                        i++;
                        continue;
                    }
                    if (ch == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = false;
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                    }
                }
            }

            Assert.Fail("Unbalanced braces while extracting source block.");
            return string.Empty;
        }

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts"))
                        && Directory.Exists(Path.Combine(dir, "Server")))
                    {
                        return dir;
                    }

                    string directScripts = Path.Combine(dir, "Assets", "Scripts");
                    if (Directory.Exists(directScripts))
                    {
                        DirectoryInfo parent = Directory.GetParent(dir);
                        if (parent != null && Directory.Exists(Path.Combine(parent.FullName, "Server")))
                        {
                            return parent.FullName;
                        }
                    }

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail(
                $"Could not resolve repository root from AppContext.BaseDirectory='{AppContext.BaseDirectory}' " +
                $"or CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string ReadRepoFile(string relativePath)
        {
            string root = ResolveRepoRoot();
            string fullPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Missing required file: {relativePath} ({fullPath})");
            return File.ReadAllText(fullPath);
        }

        private static string StripLineAndBlockComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int len = source.Length;
            int i = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (inString)
                {
                    sb.Append(ch);
                    if (inVerbatim)
                    {
                        if (ch == '"' && next == '"')
                        {
                            sb.Append(next);
                            i += 2;
                            continue;
                        }

                        if (ch == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (ch == '\\' && i + 1 < len)
                        {
                            sb.Append(next);
                            i += 2;
                            continue;
                        }

                        if (ch == '"')
                        {
                            inString = false;
                        }
                    }

                    i++;
                    continue;
                }

                if (inChar)
                {
                    sb.Append(ch);
                    if (ch == '\\' && i + 1 < len)
                    {
                        sb.Append(next);
                        i += 2;
                        continue;
                    }

                    if (ch == '\'')
                    {
                        inChar = false;
                    }

                    i++;
                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n')
                        {
                            sb.Append('\n');
                        }

                        i++;
                    }

                    i = Math.Min(len, i + 2);
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    sb.Append(ch);
                    sb.Append(next);
                    i += 2;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = false;
                    sb.Append(ch);
                    i++;
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    sb.Append(ch);
                    i++;
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }
    }
}
