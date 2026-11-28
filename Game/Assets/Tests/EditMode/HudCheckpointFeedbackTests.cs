using NUnit.Framework;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Aviso do disco de checkpoint: só na 1ª ativação de cada disco por partida.</summary>
    public class HudCheckpointFeedbackTests
    {
        [Test]
        public void FirstActivationOnly_PerCheckpoint()
        {
            var t = new CheckpointFeedbackTracker();
            var session = new object();
            Assert.IsTrue(t.TryMarkFirst(session, "Socket_Checkpoint_B"));
            Assert.IsFalse(t.TryMarkFirst(session, "Socket_Checkpoint_B"), "2ª vez no mesmo disco: sem aviso.");
            Assert.IsTrue(t.TryMarkFirst(session, "Socket_Checkpoint_C"), "Outro disco: aviso próprio.");
            Assert.AreEqual(2, t.Count);
        }

        [Test]
        public void NewSession_StartsOver()
        {
            var t = new CheckpointFeedbackTracker();
            var a = new object();
            var b = new object();
            Assert.IsTrue(t.TryMarkFirst(a, "Socket_Checkpoint_B"));
            Assert.IsTrue(t.TryMarkFirst(b, "Socket_Checkpoint_B"), "Partida nova: avisa de novo.");
            Assert.IsFalse(t.TryMarkFirst(b, "Socket_Checkpoint_B"));
        }

        [Test]
        public void EmptyId_NeverTriggers_AndResetClears()
        {
            var t = new CheckpointFeedbackTracker();
            var s = new object();
            Assert.IsFalse(t.TryMarkFirst(s, null));
            Assert.IsFalse(t.TryMarkFirst(s, ""));
            Assert.IsTrue(t.TryMarkFirst(s, "x"));
            t.Reset();
            Assert.AreEqual(0, t.Count);
            Assert.IsTrue(t.TryMarkFirst(s, "x"));
        }
    }
}
