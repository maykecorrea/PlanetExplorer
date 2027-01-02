using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-C# EditMode integrity suite (zero engine or editor dependencies) covering:
    /// 1) KharDunCustomMonsterClipRules.HasEffectiveClipForState and ShouldApplyProceduralOverlay pairing.
    /// 2) Phase 1 MonsterSkillCatalog entries (11 profiles, metadata, dimensions, primary skill timing).
    /// 3) StrategicMiniBossCatalog.AllCenarioAMiniBosses (5 entries, model path, 3 skills each).
    /// 4) Zero broken Unicode icons, emojis, or surrogate pairs in Phase 1 monster and mini-boss names/skills.
    /// </summary>
    [TestFixture]
    public sealed class KharDunPhase1MonsterIntegrityTests
    {
        private static bool IsBrokenUnicodeIconOrSurrogate(char ch)
        {
            int cp = ch;
            // Surrogate code units (rejects all surrogate pairs U+10000+ and lone surrogates)
            if (cp >= 0xD800 && cp <= 0xDFFF) return true;
            // Zero-width joiner and emoji variation selector
            if (cp == 0x200D || cp == 0xFE0F) return true;
            // Miscellaneous Technical
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            // Miscellaneous Symbols
            if (cp >= 0x2600 && cp <= 0x26FF) return true;
            // Dingbats
            if (cp >= 0x2700 && cp <= 0x27BF) return true;
            // Supplemental Arrows & Miscellaneous Symbols and Arrows
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            // Glyphs known to render as missing boxes in TMP SDF fonts
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static void CheckTextForBrokenUnicode(string label, string text, List<string> violations)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (IsBrokenUnicodeIconOrSurrogate(ch))
                {
                    violations.Add(label + " contains forbidden U+" + ((int)ch).ToString("X4") + " in \"" + text + "\"");
                    return;
                }
            }
        }

        private static List<MonsterCombatProfile> GetPhase1Profiles()
        {
            var result = new List<MonsterCombatProfile>();
            for (int i = 0; i < MonsterSkillCatalog.AllProfiles.Count; i++)
            {
                MonsterCombatProfile profile = MonsterSkillCatalog.AllProfiles[i];
                if (profile != null && profile.IsPhase1)
                {
                    result.Add(profile);
                }
            }
            return result;
        }

        [Test]
        public void HasEffectiveClipForState_Skill2_ResolvesNativeThenFallbacks()
        {
            // Native Skill2
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: true, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: false, hasSkill: false, hasSkill2: true, hasHit: false));

            // Redirected to Skill
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: true, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: false, hasSkill: true, hasSkill2: false, hasHit: false));

            // Redirected to Attack
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: true, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: true, hasSkill: false, hasSkill2: false, hasHit: false));

            // None of Skill2, Skill, Attack (even if Idle, Walk, Hit exist)
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: true, attackActive: false, hitActive: false, speed: 2f,
                hasIdle: true, hasWalk: true, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: true));
        }

        [Test]
        public void HasEffectiveClipForState_Skill_ResolvesNativeThenAttack()
        {
            // Native Skill
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: false, hasSkill: true, hasSkill2: false, hasHit: false));

            // Redirected to Attack
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: true, hasSkill: false, hasSkill2: false, hasHit: false));

            // Neither Skill nor Attack (even if Skill2, Idle, Walk, Hit exist)
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: false, attackActive: false, hitActive: false, speed: 3f,
                hasIdle: true, hasWalk: true, hasAttack: false, hasSkill: false, hasSkill2: true, hasHit: true));
        }

        [Test]
        public void HasEffectiveClipForState_Attack_RequiresAttackClip()
        {
            // With Attack
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: true, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: true, hasSkill: false, hasSkill2: false, hasHit: false));

            // Without Attack (even if other clips exist)
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: true, hitActive: false, speed: 2f,
                hasIdle: true, hasWalk: true, hasAttack: false, hasSkill: true, hasSkill2: true, hasHit: true));
        }

        [Test]
        public void HasEffectiveClipForState_Hit_ResolvesHitThenIdleOrWalk()
        {
            // Native Hit
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: true, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: true));

            // Hit absent, Idle present
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: true, speed: 0f,
                hasIdle: true, hasWalk: false, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));

            // Hit absent, Walk present
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: true, speed: 0f,
                hasIdle: false, hasWalk: true, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));

            // None of Hit, Idle, Walk
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: true, speed: 2f,
                hasIdle: false, hasWalk: false, hasAttack: true, hasSkill: true, hasSkill2: true, hasHit: false));
        }

        [Test]
        public void HasEffectiveClipForState_Moving_ResolvesWalkThenIdle()
        {
            // Moving with Walk
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0.16f,
                hasIdle: false, hasWalk: true, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));

            // Moving without Walk, Idle present
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 2.5f,
                hasIdle: true, hasWalk: false, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));

            // Moving with neither Walk nor Idle
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 1.5f,
                hasIdle: false, hasWalk: false, hasAttack: true, hasSkill: true, hasSkill2: true, hasHit: true));
        }

        [Test]
        public void HasEffectiveClipForState_Idle_RequiresIdleClipAtOrBelowThreshold()
        {
            // Zero speed with Idle
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: true, hasWalk: false, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));

            // Exact boundary speed == 0.15f is treated as Idle
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0.15f,
                hasIdle: true, hasWalk: false, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));

            // Exact boundary speed == 0.15f without Idle (even if Walk exists) -> false
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0.15f,
                hasIdle: false, hasWalk: true, hasAttack: true, hasSkill: true, hasSkill2: true, hasHit: true));

            // Zero speed without Idle -> false
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: false, speed: 0f,
                hasIdle: false, hasWalk: false, hasAttack: true, hasSkill: true, hasSkill2: true, hasHit: true));
        }

        [Test]
        public void HasEffectiveClipForState_StatePriority_FollowsSkillAttackHitWalkIdle()
        {
            // Skill takes priority over Attack, Hit, and Walk
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: true, skillIsSecond: false, attackActive: true, hitActive: true, speed: 3f,
                hasIdle: true, hasWalk: true, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: true));

            // Attack takes priority over Hit and Walk
            Assert.IsFalse(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: true, hitActive: true, speed: 3f,
                hasIdle: true, hasWalk: true, hasAttack: false, hasSkill: true, hasSkill2: true, hasHit: true));

            // Hit takes priority over Walk (Walk still provides fallback)
            Assert.IsTrue(KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                skillActive: false, skillIsSecond: false, attackActive: false, hitActive: true, speed: 3f,
                hasIdle: false, hasWalk: true, hasAttack: false, hasSkill: false, hasSkill2: false, hasHit: false));
        }

        [Test]
        public void ShouldApplyProceduralOverlay_PairedWithHasEffectiveClipForState()
        {
            // Native Skill2 playing -> no procedural overlay
            bool hasNativeSkill2 = KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                true, true, false, false, 0f, true, true, true, true, true, true);
            Assert.IsTrue(hasNativeSkill2);
            Assert.IsFalse(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, hasNativeSkill2));

            // Redirected Skill2 -> Attack playing -> no procedural overlay
            bool hasRedirectedSkill2 = KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                true, true, false, false, 0f, false, false, true, false, false, false);
            Assert.IsTrue(hasRedirectedSkill2);
            Assert.IsFalse(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, hasRedirectedSkill2));

            // Redirected Skill -> Attack playing -> no procedural overlay
            bool hasRedirectedSkill = KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                true, false, false, false, 0f, false, false, true, false, false, false);
            Assert.IsTrue(hasRedirectedSkill);
            Assert.IsFalse(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, hasRedirectedSkill));

            // Redirected Walk -> Idle playing -> no procedural overlay
            bool hasRedirectedWalk = KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                false, false, false, false, 2.0f, true, false, false, false, false, false);
            Assert.IsTrue(hasRedirectedWalk);
            Assert.IsFalse(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, hasRedirectedWalk));

            // Rigged monster missing clip for active state -> apply procedural overlay
            bool hasMissingAttack = KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                false, false, true, false, 0f, true, true, false, true, true, true);
            Assert.IsFalse(hasMissingAttack);
            Assert.IsTrue(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, hasMissingAttack));

            // Rigless monster (usingClips == false) -> always apply procedural overlay regardless of clip availability
            Assert.IsTrue(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(false, hasNativeSkill2));
            Assert.IsTrue(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(false, hasMissingAttack));
        }

        [Test]
        public void Phase1MonsterProfiles_CountAndMetadataAndPrimarySkillAreValid()
        {
            List<MonsterCombatProfile> phase1 = GetPhase1Profiles();
            Assert.AreEqual(11, phase1.Count, "Expected exactly 11 Phase 1 monster profiles in MonsterSkillCatalog.AllProfiles.");

            var seenAssetIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenSpeciesIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < phase1.Count; i++)
            {
                MonsterCombatProfile p = phase1[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.AssetId), "Phase 1 profile at index " + i + " has empty AssetId.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.SpeciesId), p.AssetId + " has empty SpeciesId.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.DisplayName), p.AssetId + " has empty DisplayName.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.ModelResourcePath), p.AssetId + " has empty ModelResourcePath.");

                Assert.IsTrue(seenAssetIds.Add(p.AssetId), "Duplicate Phase 1 AssetId: " + p.AssetId);
                Assert.IsTrue(seenSpeciesIds.Add(p.SpeciesId), "Duplicate Phase 1 SpeciesId: " + p.SpeciesId);

                Assert.Greater(p.NormalHitRangeMeters, 0f, p.AssetId + " NormalHitRangeMeters must be > 0.");
                Assert.Greater(p.TargetHeightMeters, 0f, p.AssetId + " TargetHeightMeters must be > 0.");
                Assert.Greater(p.MoveSpeed, 0f, p.AssetId + " MoveSpeed must be > 0.");

                Assert.IsNotNull(p.PrimarySkill, p.AssetId + " PrimarySkill must not be null.");
                Assert.Greater(p.PrimarySkill.TelegraphSeconds, 0f, p.AssetId + " PrimarySkill.TelegraphSeconds must be > 0.");
                Assert.Greater(p.PrimarySkill.CooldownSeconds, 0f, p.AssetId + " PrimarySkill.CooldownSeconds must be > 0.");

                if (p.SecondarySkill != null)
                {
                    Assert.Greater(p.SecondarySkill.TelegraphSeconds, 0f, p.AssetId + " SecondarySkill.TelegraphSeconds must be > 0.");
                    Assert.Greater(p.SecondarySkill.CooldownSeconds, 0f, p.AssetId + " SecondarySkill.CooldownSeconds must be > 0.");
                }
            }
        }

        [Test]
        public void StrategicMiniBossCatalog_AllCenarioAMiniBosses_HaveFiveEntriesAndThreeSkillsEach()
        {
            IReadOnlyList<StrategicMiniBossPlacementDef> bosses = StrategicMiniBossCatalog.AllCenarioAMiniBosses;
            Assert.IsNotNull(bosses, "AllCenarioAMiniBosses must not be null.");
            Assert.AreEqual(5, bosses.Count, "Expected exactly 5 Cenario A Strategic Mini-Bosses.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < bosses.Count; i++)
            {
                StrategicMiniBossPlacementDef b = bosses[i];
                Assert.IsNotNull(b, "Mini-boss entry at index " + i + " is null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.SpeciesId), "Mini-boss at index " + i + " has empty SpeciesId.");
                Assert.IsTrue(seenIds.Add(b.SpeciesId), "Duplicate Mini-boss SpeciesId: " + b.SpeciesId);

                Assert.IsNotNull(b.Species, b.SpeciesId + " Species must not be null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.Species.SpeciesId), b.SpeciesId + " Species.SpeciesId must not be empty.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.Species.ModelResourcePath), b.SpeciesId + " Species.ModelResourcePath must not be empty.");

                Assert.IsNotNull(b.Species.Skills, b.SpeciesId + " Species.Skills must not be null.");
                Assert.AreEqual(3, b.Species.Skills.Count, b.SpeciesId + " must have exactly 3 skills.");

                for (int s = 0; s < b.Species.Skills.Count; s++)
                {
                    PlanetaryMonsterSkillDef skill = b.Species.Skills[s];
                    Assert.IsNotNull(skill, b.SpeciesId + " skill slot " + s + " must not be null.");
                    Assert.Greater(skill.CastTimeSec, 0f, b.SpeciesId + " skill " + skill.SkillId + " CastTimeSec must be > 0.");
                    Assert.Greater(skill.CooldownSec, 0f, b.SpeciesId + " skill " + skill.SkillId + " CooldownSec must be > 0.");
                }
            }
        }

        [Test]
        public void Phase1MonstersAndStrategicMiniBosses_ContainZeroBrokenUnicodeIconsOrSurrogates()
        {
            var violations = new List<string>();

            List<MonsterCombatProfile> phase1 = GetPhase1Profiles();
            for (int i = 0; i < phase1.Count; i++)
            {
                MonsterCombatProfile p = phase1[i];
                CheckTextForBrokenUnicode("Phase1[" + p.AssetId + "].DisplayName", p.DisplayName, violations);
                if (p.PrimarySkill != null)
                {
                    CheckTextForBrokenUnicode("Phase1[" + p.AssetId + "].PrimarySkill.DisplayName", p.PrimarySkill.DisplayName, violations);
                }
                if (p.SecondarySkill != null)
                {
                    CheckTextForBrokenUnicode("Phase1[" + p.AssetId + "].SecondarySkill.DisplayName", p.SecondarySkill.DisplayName, violations);
                }
            }

            IReadOnlyList<StrategicMiniBossPlacementDef> bosses = StrategicMiniBossCatalog.AllCenarioAMiniBosses;
            for (int i = 0; i < bosses.Count; i++)
            {
                StrategicMiniBossPlacementDef b = bosses[i];
                if (b == null) continue;
                string prefix = "MiniBoss[" + b.SpeciesId + "]";
                CheckTextForBrokenUnicode(prefix + ".ArenaNamePt", b.ArenaNamePt, violations);
                CheckTextForBrokenUnicode(prefix + ".ArenaNameEn", b.ArenaNameEn, violations);
                CheckTextForBrokenUnicode(prefix + ".MinimapShortLabelPt", b.MinimapShortLabelPt, violations);
                CheckTextForBrokenUnicode(prefix + ".MinimapShortLabelEn", b.MinimapShortLabelEn, violations);

                if (b.Species == null) continue;
                CheckTextForBrokenUnicode(prefix + ".NamePt", b.Species.NamePt, violations);
                CheckTextForBrokenUnicode(prefix + ".NameEn", b.Species.NameEn, violations);
                CheckTextForBrokenUnicode(prefix + ".TitlePt", b.Species.TitlePt, violations);
                CheckTextForBrokenUnicode(prefix + ".TitleEn", b.Species.TitleEn, violations);

                if (b.Species.Skills == null) continue;
                for (int s = 0; s < b.Species.Skills.Count; s++)
                {
                    PlanetaryMonsterSkillDef sk = b.Species.Skills[s];
                    if (sk == null) continue;
                    string sp = prefix + ".Skill[" + s + "]";
                    CheckTextForBrokenUnicode(sp + ".NamePt", sk.NamePt, violations);
                    CheckTextForBrokenUnicode(sp + ".NameEn", sk.NameEn, violations);
                }
            }

            Assert.IsEmpty(violations,
                "Found broken Unicode icon/emoji/surrogate glyphs:\n" + string.Join("\n", violations));
        }
    }
}
