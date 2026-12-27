using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida as regras puras da sequência conectada de 4 ataques básicos:
    /// invariante exato de DPS (1,0933×), Chama do Samurai em 4 estágios (samurai_basic_4)
    /// e micro-deslocamento posicional seguro (footwork anti-parede/anti-penhasco).
    /// </summary>
    public sealed class FourHitComboAndFootworkTests
    {
        [Test]
        public void FourHitComboPowerMultiplier_PreservesExactAverageDps()
        {
            float expectedAvg = (2f + AttackTimingRules.FinisherDamageMultiplier) / 3f;
            float sum = 0f;
            for (int s = 0; s < AttackTimingRules.BasicAttackChainLength; s++)
                sum += AttackTimingRules.FourHitComboPowerMultiplier(s);
            float avg4 = sum / AttackTimingRules.BasicAttackChainLength;

            Assert.AreEqual(expectedAvg, avg4, 1e-4f);
            Assert.Greater(AttackTimingRules.FourHitComboPowerMultiplier(3), AttackTimingRules.FourHitComboPowerMultiplier(2));
            Assert.IsTrue(AttackTimingRules.IsFourHitFinisher(3));
            Assert.IsFalse(AttackTimingRules.IsFourHitFinisher(2));
        }

        [Test]
        public void SamuraiFlameBladeRules_Step3_TriggersSamuraiBasic4_NotWrapTo1()
        {
            var p0 = SamuraiFlameBladeRules.ResolveForBasicStrike(0);
            var p1 = SamuraiFlameBladeRules.ResolveForBasicStrike(1);
            var p2 = SamuraiFlameBladeRules.ResolveForBasicStrike(2);
            var p3 = SamuraiFlameBladeRules.ResolveForBasicStrike(3);
            var p4 = SamuraiFlameBladeRules.ResolveForBasicStrike(4);

            Assert.AreEqual("samurai_basic_1", p0.Id);
            Assert.AreEqual("samurai_basic_2", p1.Id);
            Assert.AreEqual("samurai_basic_3", p2.Id);
            Assert.AreEqual("samurai_basic_4", p3.Id);
            Assert.AreEqual("samurai_basic_1", p4.Id);
            Assert.Greater(p3.FlameReachMultiplier, p2.FlameReachMultiplier);
            Assert.Greater(p3.Intensity, p2.Intensity);
        }

        [Test]
        public void AttackFootworkRules_AllWeaponKinds_HaveSafeNonZeroFootworkOnSteps1To3()
        {
            foreach (WeaponKind kind in Enum.GetValues(typeof(WeaponKind)))
            {
                if (kind == WeaponKind.None) continue;
                int nonZeroSteps = 0;
                for (int step = 0; step < AttackTimingRules.BasicAttackChainLength; step++)
                {
                    var fw = AttackFootworkRules.ForWeapon(kind, twoHanded: false, step, isPistol1H: false);
                    if (!fw.IsZero)
                    {
                        nonZeroSteps++;
                        Assert.GreaterOrEqual(fw.MoveStart01, 0f);
                        Assert.LessOrEqual(fw.MoveEnd01, 1f);
                        Assert.Greater(fw.MoveEnd01, fw.MoveStart01);
                        float mag = (float)Math.Sqrt(fw.ForwardMeters * fw.ForwardMeters + fw.RightMeters * fw.RightMeters);
                        Assert.LessOrEqual(mag, 0.85f, $"{kind}/step{step} displacement too large: {mag}");
                    }
                }
                Assert.GreaterOrEqual(nonZeroSteps, 3, $"{kind} must reposition on at least 3 hits of the 4-hit sequence");
            }
        }

        [Test]
        public void AttackFootworkRules_SafeFallback_OppositeSide_HalfScale_AndInPlaceWhenBoxed()
        {
            var spec = new AttackFootworkSpec(0f, -0.60f, 0.58f, 0.90f, false); // strafe esquerda

            // 1) Lado esquerdo livre -> usa (-0.60)
            Assert.IsTrue(AttackFootworkRules.TryResolveSafeDeltaXZ(0f, 0f, 0f, 1f, spec, 6f, 2f, 0f, null, out float dx1, out float dz1));
            Assert.AreEqual(-0.60f, dx1, 1e-4f);
            Assert.AreEqual(0f, dz1, 1e-4f);

            // 2) Lado esquerdo bloqueado -> inverte para direita (+0.60)
            Assert.IsTrue(AttackFootworkRules.TryResolveSafeDeltaXZ(0f, 0f, 0f, 1f, spec, 6f, 2f, 0f,
                (x0, z0, x1, z1) => x1 > 0f, out float dx2, out float dz2));
            Assert.AreEqual(0.60f, dx2, 1e-4f);

            // 3) Ambos lados em 0.60 bloqueados, mas 0.30 livre -> reduz pela metade
            Assert.IsTrue(AttackFootworkRules.TryResolveSafeDeltaXZ(0f, 0f, 0f, 1f, spec, 6f, 2f, 0f,
                (x0, z0, x1, z1) => Math.Abs(x1) <= 0.35f, out float dx3, out float dz3));
            Assert.AreEqual(-0.30f, dx3, 1e-4f);

            // 4) Completamente cercado -> retorna false (in-place 0,0)
            Assert.IsFalse(AttackFootworkRules.TryResolveSafeDeltaXZ(0f, 0f, 0f, 1f, spec, 6f, 2f, 0f,
                (x0, z0, x1, z1) => false, out float dx4, out float dz4));
            Assert.AreEqual(0f, dx4, 1e-4f);
            Assert.AreEqual(0f, dz4, 1e-4f);

            // 5) Lunge melee nunca ultrapassa o alvo (respeita minStopDist)
            var lunge = new AttackFootworkSpec(0.75f, 0f, 0.05f, 0.25f, true);
            Assert.IsTrue(AttackFootworkRules.TryResolveSafeDeltaXZ(0f, 0f, 0f, 1f, lunge, 1.45f, 1.25f, 3.0f, null, out float dx5, out float dz5));
            Assert.LessOrEqual(dz5, 0.21f);
        }
    }
}
