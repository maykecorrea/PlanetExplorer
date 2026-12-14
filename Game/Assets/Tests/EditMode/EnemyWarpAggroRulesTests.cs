using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Naves inimigas perdem o alvo ao usar a Dobra e não readquirem de imediato (t689u).</summary>
    public class EnemyWarpAggroRulesTests
    {
        [Test]
        public void WarpActive_DropsTarget_AndHoldsFullCooldown()
        {
            Assert.IsTrue(EnemyWarpAggroRules.MustDropTarget(true, 0f));
            Assert.AreEqual(EnemyWarpAggroRules.ReacquireCooldownSeconds,
                EnemyWarpAggroRules.TickCooldown(0f, true, 0.5f), 1e-4f);
        }

        [Test]
        public void AfterWarp_CooldownBlocksReacquire_ThenAllowsWithinRange()
        {
            float cd = EnemyWarpAggroRules.TickCooldown(0f, true, 0.02f);
            Assert.IsFalse(EnemyWarpAggroRules.CanAcquire(false, cd, 0f, 50f, 210f));
            cd = EnemyWarpAggroRules.TickCooldown(cd, false, 3f);
            Assert.IsFalse(EnemyWarpAggroRules.CanAcquire(false, cd, 0f, 50f, 210f));
            cd = EnemyWarpAggroRules.TickCooldown(cd, false, 1.5f);
            Assert.AreEqual(0f, cd, 1e-4f);
            Assert.IsTrue(EnemyWarpAggroRules.CanAcquire(false, cd, 0f, 50f, 210f));
        }

        [Test]
        public void NormalDetectionRange_IsStillRespected()
        {
            Assert.IsFalse(EnemyWarpAggroRules.CanAcquire(false, 0f, 0f, 211f, 210f));
            Assert.IsTrue(EnemyWarpAggroRules.CanAcquire(false, 0f, 0f, 210f, 210f));
            Assert.IsFalse(EnemyWarpAggroRules.CanAcquire(false, 0f, 2f, 10f, 210f), "graça de spawn");
        }
    }
}
