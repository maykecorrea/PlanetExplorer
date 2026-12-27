using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests
{
    /// <summary>Tempo do ataque básico fluido: ciclo cheio, impacto no quadro, escala pela Velocidade de Ataque, combo.</summary>
    public class AttackTimingRulesTests
    {
        private const float Base = AttackSpeedRules.BaseIntervalSeconds / CombatTuning.BaseAttackSpeedMultiplier; // 1,467 s

        [Test]
        public void SpeedFactor_IsClampedBetween06And22()
        {
            float b = AttackSpeedRules.BaseAttacksPerSecond;
            Assert.AreEqual(1f, AttackTimingRules.SpeedFactor(b, b), 1e-4f);
            Assert.AreEqual(0.6f, AttackTimingRules.SpeedFactor(b * 0.2f, b), 1e-4f);
            Assert.AreEqual(2.2f, AttackTimingRules.SpeedFactor(b * 5f, b), 1e-4f);
        }

        [Test]
        public void ImpactAtBaseSpeed_IsReadableWindup_NotMilliseconds()
        {
            float std = AttackTimingRules.ImpactSecondsFor(Base, Base, AttackTempoClass.Standard, false);
            float light = AttackTimingRules.ImpactSecondsFor(Base, Base, AttackTempoClass.Light, false);
            float heavy = AttackTimingRules.ImpactSecondsFor(Base, Base, AttackTempoClass.Heavy, false);
            Assert.That(std, Is.InRange(0.40f, 0.55f));
            Assert.Less(light, std);
            Assert.Greater(heavy, std);
            Assert.LessOrEqual(heavy, AttackTimingRules.MaxWindupSeconds);
        }

        [Test]
        public void AttackSpeed_ScalesImpactWithCycle_AndClampsAnimation()
        {
            float i1 = AttackTimingRules.ImpactSecondsFor(Base, Base, AttackTempoClass.Standard, false);
            float i2 = AttackTimingRules.ImpactSecondsFor(Base / 2f, Base, AttackTempoClass.Standard, false);
            Assert.AreEqual(i1 / 2f, i2, 0.01f);
            // 3x mais rápido: a animação para em 2,2x (não teleporta)
            float i3 = AttackTimingRules.ImpactSecondsFor(Base / 3f, Base, AttackTempoClass.Standard, false);
            Assert.AreEqual(AttackTimingRules.ImpactFraction(AttackTempoClass.Standard, false) * Base / 2.2f, i3, 0.01f);
            Assert.Less(i3, Base / 3f);
        }

        [Test]
        public void ComboThresholds()
        {
            Assert.AreEqual(1, AttackTimingRules.ComboLength(1.0f));
            Assert.AreEqual(1, AttackTimingRules.ComboLength(1.39f));
            Assert.AreEqual(2, AttackTimingRules.ComboLength(1.4f));
            Assert.AreEqual(3, AttackTimingRules.ComboLength(1.8f));
        }

        [Test]
        public void ComboStep_ChainsAndResetsAfterPause()
        {
            Assert.AreEqual(1, AttackTimingRules.NextComboStep(0, 0.6f, 0.6f, 3));
            Assert.AreEqual(2, AttackTimingRules.NextComboStep(1, 0.6f, 0.6f, 3));
            Assert.AreEqual(0, AttackTimingRules.NextComboStep(2, 0.6f, 0.6f, 3));
            Assert.AreEqual(0, AttackTimingRules.NextComboStep(1, 0.6f + AttackTimingRules.ComboResetSeconds + 0.05f, 0.6f, 3));
            Assert.AreEqual(0, AttackTimingRules.NextComboStep(0, 0.1f, 0.6f, 1));
            Assert.AreEqual(3, AttackTimingRules.NextComboStep(2, 0.6f, 0.6f, 4));
            Assert.AreEqual(0, AttackTimingRules.NextComboStep(3, 0.6f, 0.6f, 4));
        }

        [Test]
        public void ComboPower_KeepsSameAverageDamage()
        {
            float avg4 = (AttackTimingRules.ComboPowerMultiplier(0, 4) + AttackTimingRules.ComboPowerMultiplier(1, 4)
                + AttackTimingRules.ComboPowerMultiplier(2, 4) + AttackTimingRules.ComboPowerMultiplier(3, 4)) / 4f;
            float avg3 = (AttackTimingRules.ComboPowerMultiplier(0, 3) + AttackTimingRules.ComboPowerMultiplier(1, 3) + AttackTimingRules.ComboPowerMultiplier(2, 3)) / 3f;
            float avg2 = (AttackTimingRules.ComboPowerMultiplier(0, 2) + AttackTimingRules.ComboPowerMultiplier(1, 2)) / 2f;
            float avg1 = AttackTimingRules.ComboPowerMultiplier(0, 1);
            Assert.AreEqual(avg3, avg4, 1e-4f);
            Assert.AreEqual(avg3, avg2, 1e-4f);
            Assert.AreEqual(avg3, avg1, 1e-4f);
            Assert.AreEqual(1.28f, AttackTimingRules.ComboPowerMultiplier(2, 3), 1e-4f);
            Assert.IsTrue(AttackTimingRules.IsFinisher(1, 2));
            Assert.IsTrue(AttackTimingRules.IsFourHitFinisher(3));
            Assert.IsFalse(AttackTimingRules.IsFourHitFinisher(2));
            Assert.IsFalse(AttackTimingRules.IsFinisher(0, 1));
        }

        [Test]
        public void FitClip_ImpactOnClipFrame_AndActionFillsCycle()
        {
            // clip 2,4 s, impacto em 30%, recuperação em 45%
            var t = AttackTimingRules.FitClip(2.4f, 0.10f, 0.30f, 0.45f, Base, 0.47f);
            Assert.IsTrue(t.Valid);
            Assert.AreEqual(0.47f, t.ImpactSeconds, 0.01f);
            Assert.AreEqual((0.30f - 0.10f) * 2.4f / t.Playback, t.ImpactSeconds, 1e-4f);
            Assert.AreEqual(Base, t.DurationSeconds, 0.02f); // sem ficar parado até o próximo golpe
            Assert.That(t.CancelSeconds, Is.InRange(t.ImpactSeconds, t.ImpactSeconds + AttackTimingRules.CancelAfterImpactSeconds + 1e-4f));
            Assert.That(t.ImpactNormalized, Is.InRange(0.25f, 0.40f));
        }

        [Test]
        public void FitClip_ShortClip_EndsAtClipEnd_NeverBeforeImpact()
        {
            var t = AttackTimingRules.FitClip(0.5f, 0f, 0.4f, 0.6f, 2.5f, 0.6f);
            Assert.Greater(t.DurationSeconds, t.ImpactSeconds);
            Assert.LessOrEqual(t.DurationSeconds, 2.5f);
            Assert.GreaterOrEqual(t.Playback, AttackTimingRules.MinClipPlayback);
        }

        [Test]
        public void FitClip_RecoveryStretchesToCycleEnd_NoIdleStand()
        {
            // Mixamo típico: impacto 45%, recuperação 62% — antes terminava ~0,26 s antes do próximo golpe
            var t = AttackTimingRules.FitClip(1.6f, 0.10f, 0.45f, 0.62f, Base, 0.47f);
            float effEnd = t.EffectiveEndNormalized;
            float post = t.PostImpactPlayback;
            Assert.AreEqual(Base, t.DurationSeconds, 1e-4f);
            Assert.GreaterOrEqual(post, AttackTimingRules.MinPostImpactPlayback);
            // o resto do movimento útil do clip, na velocidade pós-impacto, termina no fim do ciclo
            Assert.AreEqual(Base, t.ImpactSeconds + (effEnd - 0.45f) * 1.6f / post, 0.02f);
        }

        [Test]
        public void FrozenTail_IsTrimmed_ByEffectiveEnd()
        {
            // clip de 8,3 s com movimento só no começo (impacto 6%, recuperação 9%)
            float effEnd = AttackTimingRules.EffectiveEndNormalized(8.3f, 0.06f, 0.09f);
            Assert.Less(effEnd, 0.2f);
            var t = AttackTimingRules.FitClip(8.3f, 0.04f, 0.06f, 0.09f, Base, 0.47f);
            Assert.AreEqual(Base, t.DurationSeconds, 1e-4f);
            Assert.That(t.PostImpactPlayback, Is.InRange(AttackTimingRules.MinPostImpactPlayback, AttackTimingRules.MaxClipPlayback));
        }

        [Test]
        public void TempoClasses()
        {
            Assert.AreEqual(AttackTempoClass.Light, AttackTimingRules.TempoFor(WeaponKind.HiddenBlade));
            Assert.AreEqual(AttackTempoClass.Heavy, AttackTimingRules.TempoFor(WeaponKind.Axe));
            Assert.AreEqual(AttackTempoClass.Standard, AttackTimingRules.TempoFor(WeaponKind.Sword));
            Assert.AreEqual(AttackTempoClass.Caster, AttackTimingRules.TempoFor(WeaponKind.Staff));
        }

        [Test]
        public void HeroHitStop_Between40And60ms()
        {
            Assert.That(AttackTimingRules.HeroHitStopFor(false, false), Is.InRange(0.04f, 0.06f));
            Assert.That(AttackTimingRules.HeroHitStopFor(true, true), Is.InRange(0.04f, 0.06f));
        }

        [Test]
        public void NextVisualComboStep_CyclesFourDistinctBasics()
        {
            Assert.GreaterOrEqual(AttackTimingRules.MinVisualComboVariants, 4);
            Assert.AreEqual(1, AttackTimingRules.NextVisualComboStep(0));
            Assert.AreEqual(2, AttackTimingRules.NextVisualComboStep(1));
            Assert.AreEqual(3, AttackTimingRules.NextVisualComboStep(2));
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(3));
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(-1));
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(5, 1));
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(2, 3));
        }

        [Test]
        public void NextVisualComboStep_PauseResetsToFirstBasic()
        {
            Assert.AreEqual(2, AttackTimingRules.NextVisualComboStep(1, 0.5f, Base));
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(1, Base + AttackTimingRules.ComboResetSeconds + 0.01f, Base));
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(-1, 0.1f, Base));
        }
    }
}
