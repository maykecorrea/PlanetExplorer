using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests
{
    /// <summary>Próximo alvo (Caps Lock / Mouse 4) e anel de alvo encantado.</summary>
    public class NearestTargetCyclerTests
    {
        private static List<TargetCandidate> Field() => new List<TargetCandidate>
        {
            new TargetCandidate("far", 10f, 0f),
            new TargetCandidate("near", 2f, 0f),
            new TargetCandidate("mid", 0f, 5f),
            new TargetCandidate("dead", 1f, 0f, false),
            new TargetCandidate("outside", 40f, 0f),
        };

        [Test]
        public void FirstPress_PicksNearestNotCurrent_ThenWalksOutward_AndWraps()
        {
            var c = new NearestTargetCycler();
            var f = Field();
            Assert.AreEqual("mid", c.Next(f, 0f, 0f, 16f, "near", 0f));
            Assert.AreEqual("far", c.Next(f, 0f, 0f, 16f, "mid", 0.2f));
            Assert.AreEqual("near", c.Next(f, 0f, 0f, 16f, "far", 0.4f));
            Assert.AreEqual("mid", c.Next(f, 0f, 0f, 16f, "near", 0.6f));
        }

        [Test]
        public void NoCurrent_PicksNearest_SkipsDeadAndOutOfRange()
        {
            var c = new NearestTargetCycler();
            Assert.AreEqual("near", c.Next(Field(), 0f, 0f, 16f, null, 0f));
            CollectionAssert.DoesNotContain(c.Order, "dead");
            CollectionAssert.DoesNotContain(c.Order, "outside");
        }

        [Test]
        public void StaleOrHeroMoved_RebuildsFromNearest()
        {
            var c = new NearestTargetCycler();
            var f = Field();
            c.Next(f, 0f, 0f, 16f, null, 0f);
            c.Next(f, 0f, 0f, 16f, "near", 0.1f);
            Assert.IsTrue(c.NeedsRebuild(0f, 0f, 2.0f));
            Assert.AreEqual("near", c.Next(f, 0f, 0f, 16f, "mid", 2.0f));
            Assert.IsTrue(c.NeedsRebuild(9f, 0f, 2.1f));
            Assert.AreEqual("far", c.Next(f, 9f, 0f, 16f, null, 2.1f));
        }

        [Test]
        public void TargetDiedMidCycle_IsSkipped()
        {
            var c = new NearestTargetCycler();
            var f = Field();
            Assert.AreEqual("near", c.Next(f, 0f, 0f, 16f, null, 0f));
            f[2] = new TargetCandidate("mid", 0f, 5f, false);
            Assert.AreEqual("far", c.Next(f, 0f, 0f, 16f, "near", 0.3f));
        }

        [Test]
        public void OnlyCurrentAlive_ReturnsNull()
        {
            var c = new NearestTargetCycler();
            var f = new List<TargetCandidate> { new TargetCandidate("a", 1f, 0f) };
            Assert.IsNull(c.Next(f, 0f, 0f, 16f, "a", 0f));
            Assert.IsNull(c.Next(new List<TargetCandidate>(), 0f, 0f, 16f, null, 0f));
        }

        [Test]
        public void RingRadius_ScalesWithBody_AndBossIsFixed()
        {
            float small = TargetHighlightRules.RingRadius(0.45f, TargetHighlightTier.Normal);
            float big = TargetHighlightRules.RingRadius(1.6f, TargetHighlightTier.Normal);
            Assert.Less(small, big);
            Assert.GreaterOrEqual(small, TargetHighlightRules.MinRadius);
            Assert.Greater(TargetHighlightRules.RingRadius(0.45f, TargetHighlightTier.Elite), small);
            Assert.AreEqual(TargetHighlightRules.BossRadius, TargetHighlightRules.RingRadius(0.1f, TargetHighlightTier.Boss));
            Assert.That(TargetHighlightRules.Pulse01(0.37f), Is.InRange(0f, 1f));
        }
    }
}
