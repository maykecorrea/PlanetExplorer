using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    public class MonsterAnimationOverhaulTests
    {
        [Test]
        public void TryParseClipName_RecognizesAllSevenSlotsAndAliases()
        {
            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("idle", out var c));
            Assert.AreEqual(CustomMonsterClip.Idle, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("idl", out c));
            Assert.AreEqual(CustomMonsterClip.Idle, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("idle_loop", out c));
            Assert.AreEqual(CustomMonsterClip.Idle, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("boss_ferrum_siege_walker_Idle_Loop", out c));
            Assert.AreEqual(CustomMonsterClip.Idle, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("Armature|Armature|walk", out c));
            Assert.AreEqual(CustomMonsterClip.Walk, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("wal", out c));
            Assert.AreEqual(CustomMonsterClip.Walk, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("run", out c));
            Assert.AreEqual(CustomMonsterClip.Walk, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("fly", out c));
            Assert.AreEqual(CustomMonsterClip.Walk, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("att", out c));
            Assert.AreEqual(CustomMonsterClip.Attack, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("attack", out c));
            Assert.AreEqual(CustomMonsterClip.Attack, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("ski", out c));
            Assert.AreEqual(CustomMonsterClip.Skill, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("skill", out c));
            Assert.AreEqual(CustomMonsterClip.Skill, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("skill_2", out c));
            Assert.AreEqual(CustomMonsterClip.Skill2, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("Skill2", out c));
            Assert.AreEqual(CustomMonsterClip.Skill2, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("hit", out c));
            Assert.AreEqual(CustomMonsterClip.Hit, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("dea", out c));
            Assert.AreEqual(CustomMonsterClip.Death, c);

            Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName("death", out c));
            Assert.AreEqual(CustomMonsterClip.Death, c);

            Assert.IsFalse(KharDunCustomMonsterClipRules.TryParseClipName("__preview__idle", out _));
            Assert.IsFalse(KharDunCustomMonsterClipRules.TryParseClipName("", out _));
            Assert.IsFalse(KharDunCustomMonsterClipRules.TryParseClipName(null, out _));
        }

        [Test]
        public void EvaluateIdleAndWalkMotion_GroundedZeroIdleOffsetY_FlyersHover()
        {
            string[] grounded = { "frog", "plant", "scorpion", "hydra3", "golem", "gorilla", "biped", "naga" };
            float[] sampleTimes = { 0.0f, 0.35f, 0.78f, 1.23f, 2.1f };

            foreach (string arch in grounded)
            {
                foreach (float t in sampleTimes)
                {
                    var pose = KharDunCustomMonsterClipRules.EvaluateIdleAndWalkMotion(arch, 0f, t, alert: false);
                    Assert.AreEqual(0f, pose.OffsetY, 1e-6f, $"Grounded archetype '{arch}' must not float in idle at t={t}");
                }
            }

            string[] flyers = { "wyvern", "bird", "wasp", "eye", "hover_bot" };
            foreach (string arch in flyers)
            {
                bool anyHover = false;
                foreach (float t in sampleTimes)
                {
                    var pose = KharDunCustomMonsterClipRules.EvaluateIdleAndWalkMotion(arch, 0f, t, alert: false);
                    if (pose.OffsetY > 0.01f) anyHover = true;
                }
                Assert.IsTrue(anyHover, $"Flying archetype '{arch}' must keep positive hover OffsetY in idle");
            }
        }

        [Test]
        public void EvaluateMix_EnforcesIdleWalkAndActionPriorities()
        {
            var idle = KharDunCustomMonsterClipRules.EvaluateMix(0f, -1f, -1f, -1f, -1f, -1f);
            Assert.AreEqual(1f, idle.Idle, 1e-5f);
            Assert.AreEqual(0f, idle.Walk, 1e-5f);

            var walk = KharDunCustomMonsterClipRules.EvaluateMix(4.5f, -1f, -1f, -1f, -1f, -1f);
            Assert.Greater(walk.Walk, 0.9f);
            Assert.Less(walk.Idle, 0.1f);

            var atk = KharDunCustomMonsterClipRules.EvaluateMix(4.5f, 0.25f, -1f, -1f, -1f, -1f);
            Assert.Greater(atk.Attack, 0.9f);
            Assert.Less(atk.Walk, 0.1f);

            var skill = KharDunCustomMonsterClipRules.EvaluateMix(4.5f, 0.25f, 0.35f, -1f, -1f, -1f);
            Assert.Greater(skill.Skill, 0.9f);
            Assert.AreEqual(0f, skill.Attack, 1e-5f);

            var skill2 = KharDunCustomMonsterClipRules.EvaluateMix(4.5f, 0.25f, 0.35f, 0.35f, -1f, -1f);
            Assert.Greater(skill2.Skill2, 0.9f);
            Assert.AreEqual(0f, skill2.Skill, 1e-5f);

            var hit = KharDunCustomMonsterClipRules.EvaluateMix(0f, -1f, -1f, -1f, 0.12f, -1f);
            Assert.Greater(hit.Hit, 0.9f);

            var death = KharDunCustomMonsterClipRules.EvaluateMix(4.5f, 0.25f, 0.35f, 0.35f, 0.12f, 0.40f);
            Assert.AreEqual(1f, death.Death, 1e-5f);
            Assert.AreEqual(0f, death.Idle, 1e-5f);
            Assert.AreEqual(0f, death.Walk, 1e-5f);
            Assert.AreEqual(0f, death.Attack, 1e-5f);
            Assert.AreEqual(0f, death.Skill, 1e-5f);
            Assert.AreEqual(0f, death.Skill2, 1e-5f);
            Assert.AreEqual(0f, death.Hit, 1e-5f);
        }

        [Test]
        public void MonsterSkillCatalog_All17ProfilesAreValid()
        {
            Assert.AreEqual(17, MonsterSkillCatalog.AllProfiles.Count);
            Assert.GreaterOrEqual(MonsterSkillCatalog.TotalSkillCount(), 17);

            foreach (var p in MonsterSkillCatalog.AllProfiles)
            {
                Assert.IsNotNull(p);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.AssetId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.SpeciesId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.ModelResourcePath));
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.AnatomyArchetype));
                Assert.IsNotNull(p.PrimarySkill, $"Missing PrimarySkill on {p.AssetId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.PrimarySkill.SkillId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.PrimarySkill.DisplayName));
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.PrimarySkill.AnimClipName));
                Assert.Greater(p.PrimarySkill.DamageMultiplier, 0f);
                if (p.IsGeneral)
                {
                    Assert.IsNotNull(p.SecondarySkill, $"General {p.AssetId} must have SecondarySkill");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(p.SecondarySkill.SkillId));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(p.SecondarySkill.AnimClipName));
                }
            }
        }
    }
}
