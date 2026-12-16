using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    public class CombatBarVisualRulesTests
    {
        [Test]
        public void MobShimmer_StaysInReadableRange_AndVariesOverTime()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 400; i++)
            {
                float time = i * 0.037f;
                for (int j = 0; j <= 10; j++)
                {
                    float v = CombatBarVisualRules.MobShimmer(j / 10f, time, 0.3f);
                    Assert.GreaterOrEqual(v, 0.6f);
                    Assert.LessOrEqual(v, 1.4f);
                    min = System.Math.Min(min, v); max = System.Math.Max(max, v);
                }
            }
            Assert.Greater(max - min, 0.25f, "o efeito precisa variar de forma visível");
        }

        [Test]
        public void PhaseOffset_IsStableAndNormalized()
        {
            for (int s = -50; s < 50; s++)
            {
                float a = CombatBarVisualRules.PhaseOffsetFor(s);
                Assert.AreEqual(a, CombatBarVisualRules.PhaseOffsetFor(s));
                Assert.GreaterOrEqual(a, 0f);
                Assert.LessOrEqual(a, 1f);
            }
        }

        [Test]
        public void BossIntro_StartsHiddenAndEndsNeutral()
        {
            Assert.AreEqual(0f, CombatBarVisualRules.BossIntroAlpha(0f), 1e-4f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossIntroAlpha(CombatBarVisualRules.BossIntroSeconds), 1e-4f);
            Assert.AreEqual(0.35f, CombatBarVisualRules.BossIntroScaleX(0f), 1e-3f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossIntroScaleX(CombatBarVisualRules.BossIntroSeconds), 1e-3f);
            Assert.AreEqual(0f, CombatBarVisualRules.BossIntroFillReveal(0f), 1e-4f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossIntroFillReveal(CombatBarVisualRules.BossIntroSeconds), 1e-4f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossOutroAlpha(0f), 1e-4f);
            Assert.AreEqual(0f, CombatBarVisualRules.BossOutroAlpha(CombatBarVisualRules.BossOutroSeconds), 1e-4f);
        }

        [Test]
        public void BossLowHpPulse_OnlyBelowThreshold_AndPhaseMarks()
        {
            Assert.AreEqual(0f, CombatBarVisualRules.BossLowHpPulse(0.5f, 1f));
            Assert.AreEqual(0f, CombatBarVisualRules.BossLowHpPulse(0f, 1f));
            Assert.Greater(CombatBarVisualRules.BossLowHpPulse(0.1f, 1f), 0f);
            Assert.IsFalse(CombatBarVisualRules.PhaseMarkPassed(0.8f, CrabGenesisTuning.Phase2HpFraction));
            Assert.IsTrue(CombatBarVisualRules.PhaseMarkPassed(0.5f, CrabGenesisTuning.Phase2HpFraction));
            Assert.IsTrue(CombatBarVisualRules.PhaseMarkPassed(0.2f, CrabGenesisTuning.Phase3HpFraction));
        }
    }
}
