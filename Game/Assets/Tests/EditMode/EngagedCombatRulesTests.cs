using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Combate engajado de raio curto (t667u/t668u).</summary>
    public class EngagedCombatRulesTests
    {
        [Test]
        public void DefaultRadius_Is3Meters_AndConfigurable()
        {
            Assert.AreEqual(3f, EngagedCombatRules.DefaultRadiusMeters, 1e-4f);
            float old = EngagedCombatRules.RadiusMeters;
            try
            {
                EngagedCombatRules.RadiusMeters = 5f;
                Assert.AreEqual(5f, EngagedCombatRules.RadiusMeters, 1e-4f);
                EngagedCombatRules.RadiusMeters = 0f;
                Assert.AreEqual(0.5f, EngagedCombatRules.RadiusMeters, 1e-4f);
            }
            finally { EngagedCombatRules.RadiusMeters = old; }
        }

        [Test]
        public void PickNearest_ChoosesClosestInsideRadius_IgnoresFarAndIneligible()
        {
            var d = new List<float> { 4.0f, 2.5f, 1.0f, 2.0f };
            var ok = new List<bool> { true, true, false, true };
            Assert.AreEqual(3, EngagedCombatRules.PickNearest(d, ok, 3f)); // 1,0 inelegível (amigo/pet/coletável); 2,0 é o mais próximo
            Assert.AreEqual(-1, EngagedCombatRules.PickNearest(new List<float> { 3.01f, 8f }, null, 3f));
            Assert.AreEqual(0, EngagedCombatRules.PickNearest(new List<float> { 3.0f }, null, 3f)); // limite inclusivo
            Assert.AreEqual(-1, EngagedCombatRules.PickNearest(null, null, 3f));
        }

        [Test]
        public void ExitImmediately_OnDeathMenuSafeAreaOrManualMove()
        {
            Assert.IsTrue(EngagedCombatRules.ShouldExitImmediately(true, false, false, false));
            Assert.IsTrue(EngagedCombatRules.ShouldExitImmediately(false, true, false, false));
            Assert.IsTrue(EngagedCombatRules.ShouldExitImmediately(false, false, true, false));
            Assert.IsTrue(EngagedCombatRules.ShouldExitImmediately(false, false, false, true));
            Assert.IsFalse(EngagedCombatRules.ShouldExitImmediately(false, false, false, false));
        }

        [Test]
        public void ExitAfterLinger_OnlyAfterEmptyWindow()
        {
            Assert.IsFalse(EngagedCombatRules.ShouldExitAfterLinger(0.2f));
            Assert.IsTrue(EngagedCombatRules.ShouldExitAfterLinger(EngagedCombatRules.ExitLingerSeconds));
        }

        [Test]
        public void SurfaceDistanceMakesBigBodiesEngageEarlier()
        {
            // Colosso a 4,5 m do pivô = 2,3 m da superfície: dentro de 3 m
            float d = AutoCombatRules.SurfaceDistance(new UnityEngine.Vector2(4.5f, 0f), UnityEngine.Vector2.zero, AutoCombatRules.BossBodyRadiusMeters);
            Assert.IsTrue(EngagedCombatRules.IsWithinRadius(d, EngagedCombatRules.DefaultRadiusMeters));
        }
    }
}
