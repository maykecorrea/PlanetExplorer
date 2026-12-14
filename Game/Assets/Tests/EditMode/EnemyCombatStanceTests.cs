using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>t669u: postura de combate dos monstros + golpes novos dos humanoides (sem chute/passo atrás).</summary>
    public class EnemyCombatStanceTests
    {
        private static readonly string[] NewClips =
        {
            EnemyClipMotionExtras.GuardIdle, EnemyClipMotionExtras.StrikeSword, EnemyClipMotionExtras.StrikeOverhead,
            EnemyClipMotionExtras.StrikeBlunt, EnemyClipMotionExtras.SkillTwoHand
        };

        [Test]
        public void NewEnemyClipsLoadAndHaveMeasuredTimings()
        {
            foreach (var n in NewClips)
            {
                Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(n), n);
                Assert.IsTrue(ClipMotionTable.TryGet(n, out var d), n);
                Assert.Greater(d.ImpactT, d.WindupEndT - 1e-4f, n);
                Assert.LessOrEqual(d.ImpactT, d.RecoveryStartT, n);
            }
            Assert.IsTrue(HeroAnimationController.LoadClipByResourceName(EnemyClipMotionExtras.GuardIdle).isLooping, "guarda em loop");
        }

        [Test]
        public void HumanoidAttacksUseNewClipsAndNoKickOrStepBack()
        {
            foreach (MonsterAttackMove m in new[] { MonsterAttackMove.Golpe, MonsterAttackMove.Investida, MonsterAttackMove.ComboDuplo })
                for (int h = 0; h < 2; h++)
                    for (int s = 0; s < 2; s++)
                    {
                        string c = MonsterAttackRules.HumanoidClipFor(m, h, s);
                        StringAssert.StartsWith("Enemy_", c);
                        StringAssert.DoesNotContain("kick", c.ToLowerInvariant());
                    }
            Assert.AreNotEqual(MonsterAttackRules.HumanoidClipFor(MonsterAttackMove.Golpe, 0, 0), MonsterAttackRules.HumanoidClipFor(MonsterAttackMove.Golpe, 0, 1));
        }

        [Test]
        public void HumanoidImpactStaysInsideAttackInterval()
        {
            foreach (var rank in new[] { MonsterCombatRank.Soldier, MonsterCombatRank.General })
                foreach (MonsterAttackMove m in new[] { MonsterAttackMove.Golpe, MonsterAttackMove.Investida, MonsterAttackMove.ComboDuplo })
                    for (int h = 0; h < MonsterAttackRules.HitsFor(m); h++)
                    {
                        float imp = MonsterAttackRules.DesiredImpactFor(m, h, rank);
                        Assert.That(imp, Is.InRange(0.15f, 0.30f), m + "/" + h);
                        Assert.Less(imp, MonsterAttackRules.AttackIntervalSeconds(rank));
                    }
            Assert.LessOrEqual(MonsterAttackRules.HumanoidMaxActionSeconds, MonsterAttackRules.RegularAttackIntervalSeconds);
            foreach (var c in new[] { MonsterAttackRules.HumanoidStrikeClipA, MonsterAttackRules.HumanoidStrikeClipB, MonsterAttackRules.HumanoidComboClip2 })
            {
                var clip = HeroAnimationController.LoadClipByResourceName(c);
                var info = HeroAnimationController.ComputeTimedAction(c, clip, MonsterAttackRules.HumanoidStrikeImpactSeconds,
                    MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.HumanoidMaxPlayback, MonsterAttackRules.HumanoidMaxActionSeconds);
                Assert.IsTrue(info.Valid, c);
                Assert.LessOrEqual(info.Playback, MonsterAttackRules.HumanoidMaxPlayback + 1e-3f, c + " não passa de 1,6x*1,5 (t679u; antes 2,2x = feio)");
                Assert.AreEqual(MonsterAttackRules.HumanoidStrikeImpactSeconds, info.ImpactSeconds, 0.02f, c);
                Assert.LessOrEqual(info.DurationSeconds, MonsterAttackRules.HumanoidMaxActionSeconds + 1e-3f, c);
            }
        }

        [Test]
        public void ArmedCombosUseNewClips()
        {
            Assert.AreEqual(EnemyClipMotionExtras.SkillTwoHand, MonsterWeaponCombat.ClipForSkill(new MonsterWeaponSkillDef { TelegraphKind = "cross" }));
            Assert.AreEqual(EnemyClipMotionExtras.SkillTwoHand, MonsterWeaponCombat.ClipForSkill(new MonsterWeaponSkillDef { TelegraphKind = "line" }));
            Assert.IsNull(MonsterWeaponCombat.ClipForSkill(new MonsterWeaponSkillDef { TelegraphKind = "circle" }), "círculo segue o cast");
        }

        [Test]
        public void ProceduralStanceCrouchesLeansAndReturns()
        {
            Evaluate0();
            Assert.Less(Eval(1f, 0f).y, 0f, "abaixa o corpo");
            Assert.Greater(Eval(1f, 0f).lean, 3f, "peso à frente");
            Assert.AreEqual(0f, Eval(0f, 3f).y, 1e-6f, "fora de combate: pose original");
            Assert.AreNotEqual(Eval(1f, 0.2f).y, Eval(1f, 1.2f).y, "respira (não fica parado duro)");

            var go = new GameObject("monster_stance_test");
            var child = new GameObject("mesh").transform; child.SetParent(go.transform, false);
            var st = MonsterProceduralCombatStance.Attach(go.transform, 2f);
            Assert.IsNotNull(st);
            st.Alert = true;
            Assert.IsFalse(st.Weight > 0f);
            Object.DestroyImmediate(go);
        }

        private static void Evaluate0() { }
        private static (float y, float lean) Eval(float w, float t)
        {
            MonsterProceduralCombatStance.Evaluate(w, t, 2f, out float y, out float lean, out _);
            return (y, lean);
        }
    }
}

