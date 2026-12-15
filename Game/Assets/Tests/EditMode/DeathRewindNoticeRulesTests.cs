using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests
{
    /// <summary>Modal de morte: aparece toda vez, explica a perda de XP desde o último checkpoint e a regra bate com o rewind real.</summary>
    public sealed class DeathRewindNoticeRulesTests
    {
        [Test]
        public void TotalXp_SumsFinishedLevelsPlusCurrentBar()
        {
            Assert.AreEqual(40, DeathRewindNoticeRules.TotalXp(1, 40));
            Assert.AreEqual(ExperienceSystem.XpForNextLevel(1) + 15, DeathRewindNoticeRules.TotalXp(2, 15));
            Assert.AreEqual(ExperienceSystem.XpForNextLevel(1) + ExperienceSystem.XpForNextLevel(2) + 5, DeathRewindNoticeRules.TotalXp(3, 5));
        }

        [Test]
        public void Report_LosingALevel_CountsTotalXpAcrossLevels()
        {
            var r = DeathRewindNoticeRules.BuildReport(true, 3, 10, 2, 100);
            Assert.IsTrue(r.XpLost > 0);
            Assert.AreEqual(1, r.LevelsLost);
            Assert.AreEqual(r.TotalXpBefore - r.TotalXpAfter, r.XpLost);
        }

        [Test]
        public void Report_NothingRestored_LosesNoXp()
        {
            var r = DeathRewindNoticeRules.BuildReport(false, 2, 50, 2, 50);
            Assert.AreEqual(0, r.XpLost);
            Assert.AreEqual(0, r.LevelsLost);
        }

        [Test]
        public void Report_XpNeverNegative()
        {
            var r = DeathRewindNoticeRules.BuildReport(true, 2, 10, 2, 90); // snapshot "à frente" (improvável) não vira XP negativo
            Assert.AreEqual(0, r.XpLost);
        }

        [Test]
        public void ShouldShow_EveryDeath_NotOnlyTheFirst()
        {
            var r = DeathRewindNoticeRules.BuildReport(true, 2, 10, 2, 0);
            for (int i = 0; i < 5; i++) Assert.IsTrue(DeathRewindNoticeRules.ShouldShow(r), "morte #" + (i + 1));
            Assert.IsFalse(DeathRewindNoticeRules.ShouldShow(null));
        }

        [Test]
        public void Content_Restored_ExplainsXpLossSinceLastCheckpointAndCheckpointCrystals()
        {
            var r = DeathRewindNoticeRules.BuildReport(true, 2, 200, 2, 20);
            var c = DeathRewindNoticeRules.BuildContent(r, GameLanguage.BR);
            StringAssert.Contains("perde todo o XP", c.Body);
            StringAssert.Contains("último checkpoint salvo", c.Body);
            StringAssert.Contains("cristais de checkpoint", c.Tip);
            StringAssert.Contains("180", c.XpLine);
            Assert.IsTrue(c.HighlightLoss);
            Assert.IsFalse(string.IsNullOrEmpty(c.ButtonLabel));
        }

        [Test]
        public void Content_NoCheckpointYet_SaysXpWasKeptThisTime()
        {
            var r = DeathRewindNoticeRules.BuildReport(false, 2, 200, 2, 200);
            var c = DeathRewindNoticeRules.BuildContent(r, GameLanguage.BR);
            StringAssert.Contains("perde todo o XP", c.Body);
            StringAssert.Contains("ainda não salvou", c.Body);
            StringAssert.Contains("cristais de checkpoint", c.Tip);
            Assert.IsFalse(c.HighlightLoss);
        }

        [Test]
        public void Content_English_IsTranslated()
        {
            var c = DeathRewindNoticeRules.BuildContent(DeathRewindNoticeRules.BuildReport(true, 2, 200, 2, 20), GameLanguage.EN);
            StringAssert.Contains("lose all the XP", c.Body);
            StringAssert.Contains("checkpoint crystals", c.Tip);
        }

        [Test]
        public void RealRewind_LosesXpSinceCheckpoint_AndFiresReportEveryDeath()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];
            int xp = hero.Experience;
            session.RememberCheckpointSnapshot("Socket_Checkpoint_A");

            int fired = 0;
            DeathRewindReport last = null;
            System.Action<GameSession, DeathRewindReport> h = (s, rep) => { fired++; last = rep; };
            GameSession.AnyPlayerRewoundFromDeath += h;
            try
            {
                for (int death = 1; death <= 3; death++)
                {
                    session.PlayerSquad[0].Experience = xp + 777;
                    Assert.IsTrue(session.TryRewindToLastCheckpoint(out _));
                    Assert.AreEqual(death, fired, "o aviso sai em toda morte");
                    Assert.IsTrue(last.RestoredFromCheckpoint);
                    Assert.AreEqual(777, last.XpLost, "XP ganho depois do checkpoint é exatamente o que se perde");
                    Assert.AreEqual(xp, session.PlayerSquad[0].Experience);
                    Assert.AreSame(last, session.LastDeathRewindReport);
                }
            }
            finally { GameSession.AnyPlayerRewoundFromDeath -= h; }
        }
    }
}
