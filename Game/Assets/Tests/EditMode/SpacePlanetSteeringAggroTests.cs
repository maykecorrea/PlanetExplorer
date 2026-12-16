using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests
{
    /// <summary>Terra Nova no espaço: colisão sólida anti-tunelamento, direção do mouse suave e aggro das guardiãs orbitais.</summary>
    public class SpacePlanetSteeringAggroTests
    {
        [Test]
        public void KeepOut_StopsShipInsidePlanet()
        {
            var pos = new CosmicVec3(100f, 0f, 0f);
            var vel = new CosmicVec3(-50f, 0f, 0f);
            bool hit = SpacePlanetKeepOutRules.ResolveSegment(CosmicVec3.Zero, 700f, new CosmicVec3(760f, 0f, 0f), ref pos, ref vel, CosmicVec3.Zero, out float impact);
            Assert.IsTrue(hit);
            Assert.GreaterOrEqual(pos.Magnitude, 700f);
            Assert.Greater(vel.X, 0f, "deve rebater para fora");
            Assert.Greater(impact, 0f);
        }

        [Test]
        public void KeepOut_StopsTunnelingThroughPlanet_AtWarpSpeed()
        {
            // Fora de um lado -> fora do outro lado no mesmo substep (dobra): tem que parar na entrada.
            var prev = new CosmicVec3(-3000f, 0f, 0f);
            var pos = new CosmicVec3(3000f, 0f, 0f);
            var vel = new CosmicVec3(300000f, 0f, 0f);
            bool hit = SpacePlanetKeepOutRules.ResolveSegment(CosmicVec3.Zero, 700f, prev, ref pos, ref vel, CosmicVec3.Zero, out _);
            Assert.IsTrue(hit);
            Assert.Less(pos.X, 0f, "para no lado de entrada");
            Assert.GreaterOrEqual(pos.Magnitude, 700f);
        }

        [Test]
        public void KeepOut_IgnoresPassOutside()
        {
            var pos = new CosmicVec3(3000f, 900f, 0f);
            var vel = new CosmicVec3(80f, 0f, 0f);
            bool hit = SpacePlanetKeepOutRules.ResolveSegment(CosmicVec3.Zero, 700f, new CosmicVec3(-3000f, 900f, 0f), ref pos, ref vel, CosmicVec3.Zero, out _);
            Assert.IsFalse(hit);
        }

        [Test]
        public void Steering_IsFrameRateIndependent_AndSofterThanBefore()
        {
            // Mesmo movimento físico do mouse (600 px/s): 10 px a 60 fps vs 5 px a 120 fps.
            float a = SpaceShipSteeringRules.Deflection(10f, 1f / 60f, 1f);
            float b = SpaceShipSteeringRules.Deflection(5f, 1f / 120f, 1f);
            Assert.AreEqual(a, b, 1e-4f);
            // Antes: 10 px/frame * 0.085 = 0.85 de deflexão. Agora bem menor.
            Assert.Less(a, 0.6f);
            Assert.Greater(a, 0.1f);
            Assert.AreEqual(-a, SpaceShipSteeringRules.Deflection(-10f, 1f / 60f, 1f), 1e-5f);
        }

        [Test]
        public void GuardAggro_EngagesInsideAlert_LeashesOutside()
        {
            Assert.IsTrue(SpaceGuardAggroRules.ShouldEngage(false, 358f, 450f, false, 0f, 0f), "jogador na órbita de acoplagem");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(false, 1800f, 450f, false, 0f, 0f), "longe do planeta");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(false, 358f, 450f, false, 0f, 3f), "graça de spawn");
            Assert.IsTrue(SpaceGuardAggroRules.ShouldEngage(true, 1900f, 800f, false, 0f, 0f), "histerese da trela");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(true, 2200f, 800f, false, 0f, 0f), "saiu da trela");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(true, 358f, 450f, true, 0f, 0f), "dobra derruba");
        }
    }
}
