using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests
{
    /// <summary>t807u: Kill Cam do espaço somente quando uma nave de jogador é destruída.</summary>
    public class SpaceKillCamPlayersOnlyTests
    {
        [Test]
        public void KillCam_PlaysOnly_WhenDestroyedShipIsPlayer()
        {
            Assert.IsTrue(SpaceKillCamRules.ShouldPlayKillCam(destroyedShipIsPlayer: true),
                "Nave de jogador destruída deve disparar a Kill Cam.");
            Assert.IsFalse(SpaceKillCamRules.ShouldPlayKillCam(destroyedShipIsPlayer: false),
                "Abate de nave NPC (guarda/elite/boss) não pode disparar a Kill Cam.");
        }
    }
}
