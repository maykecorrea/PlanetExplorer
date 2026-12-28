using System;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    public class MonsterMovementAndAttackGuardTests
    {
        [Test]
        public void ShouldApplyProceduralOverlay_MatchesClipTruthTable()
        {
            Assert.IsFalse(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, true));
            Assert.IsTrue(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(true, false));
            Assert.IsTrue(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(false, true));
            Assert.IsTrue(KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(false, false));
        }

        [Test]
        public void EvaluateClipSafeBodyOffsetY_GroundedIsZero_AerialIsBoundedHover()
        {
            string[] grounded = { "biped", "golem", "gorilla", "frog", "plant", "scorpion", "hydra3", "naga", "unknown", "" };
            float[] speeds = { 0f, 0.5f, 3.2f, 6.0f };
            float[] times = { 0f, 0.25f, 0.9f, 1.75f, 3.4f, 10.2f };

            foreach (string arch in grounded)
            {
                foreach (float spd in speeds)
                {
                    foreach (float t in times)
                    {
                        float offCalm = KharDunCustomMonsterClipRules.EvaluateClipSafeBodyOffsetY(arch, spd, t, alert: false);
                        float offAlert = KharDunCustomMonsterClipRules.EvaluateClipSafeBodyOffsetY(arch, spd, t, alert: true);
                        Assert.AreEqual(0f, offCalm, 1e-6f, $"Grounded archetype '{arch}' must stay at 0 Y (spd={spd}, t={t}, alert=false)");
                        Assert.AreEqual(0f, offAlert, 1e-6f, $"Grounded archetype '{arch}' must stay at 0 Y (spd={spd}, t={t}, alert=true)");
                    }
                }
            }

            string[] aerial = { "eye", "hover_bot", "wasp", "wyvern", "bird" };
            foreach (string arch in aerial)
            {
                foreach (float spd in speeds)
                {
                    foreach (float t in times)
                    {
                        float off = KharDunCustomMonsterClipRules.EvaluateClipSafeBodyOffsetY(arch, spd, t, alert: false);
                        Assert.Greater(off, 0f, $"Aerial archetype '{arch}' must stay positively hovered (spd={spd}, t={t})");
                        Assert.LessOrEqual(off, 0.35f, $"Aerial archetype '{arch}' must stay within hover bound (spd={spd}, t={t})");
                    }
                }
            }
        }

        [Test]
        public void TryParseClipName_RecognizesBareAndArmaturePrefixedAliases()
        {
            var cases = new (string name, CustomMonsterClip expected)[]
            {
                ("idle", CustomMonsterClip.Idle),
                ("Armature|idle", CustomMonsterClip.Idle),
                ("walk", CustomMonsterClip.Walk),
                ("Armature|walk", CustomMonsterClip.Walk),
                ("move", CustomMonsterClip.Walk),
                ("Armature|move", CustomMonsterClip.Walk),
                ("attack", CustomMonsterClip.Attack),
                ("Armature|attack", CustomMonsterClip.Attack),
                ("skill", CustomMonsterClip.Skill),
                ("Armature|skill", CustomMonsterClip.Skill),
                ("skill2", CustomMonsterClip.Skill2),
                ("Armature|skill2", CustomMonsterClip.Skill2),
                ("castmagic", CustomMonsterClip.Skill2),
                ("Armature|castmagic", CustomMonsterClip.Skill2),
                ("hit", CustomMonsterClip.Hit),
                ("Armature|hit", CustomMonsterClip.Hit),
                ("death", CustomMonsterClip.Death),
                ("Armature|death", CustomMonsterClip.Death),
            };

            foreach (var tc in cases)
            {
                Assert.IsTrue(KharDunCustomMonsterClipRules.TryParseClipName(tc.name, out var parsed),
                    $"Expected '{tc.name}' to parse as {tc.expected}");
                Assert.AreEqual(tc.expected, parsed, $"Unexpected slot for '{tc.name}'");
            }

            Assert.IsFalse(KharDunCustomMonsterClipRules.TryParseClipName("defend", out _),
                "'defend' must not be misclassified as Hit in the 7-slot classic clip catalog.");
            Assert.IsFalse(KharDunCustomMonsterClipRules.TryParseClipName("Armature|defend", out _),
                "'Armature|defend' must not be misclassified as Hit in the 7-slot classic clip catalog.");
        }

        [Test]
        public void MonsterPerceptionRules_YawToAlignsUnityPlusZForward()
        {
            Assert.AreEqual(0f, MonsterPerceptionRules.YawTo(0f, 0f, 0f, 10f), 1e-4f);
            Assert.AreEqual(90f, MonsterPerceptionRules.YawTo(0f, 0f, 10f, 0f), 1e-4f);
            Assert.AreEqual(-90f, MonsterPerceptionRules.YawTo(0f, 0f, -10f, 0f), 1e-4f);
            Assert.AreEqual(180f, Math.Abs(MonsterPerceptionRules.YawTo(0f, 0f, 0f, -10f)), 1e-4f);
        }
    }
}
