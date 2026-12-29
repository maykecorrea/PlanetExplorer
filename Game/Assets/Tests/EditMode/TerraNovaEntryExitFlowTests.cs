using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Fluxo de Terra Nova (órbita -> superfície -> nave) e aposentadoria do Mapa Cósmico 2D legado.</summary>
    public class TerraNovaEntryExitFlowTests
    {
        [Test]
        public void LegacyStarMap_IsNeverADestination()
        {
            Assert.AreEqual(GameModeState.SpaceFlight3D, TerraNovaFlowRules.NormalizeRequestedMode(GameModeState.StarMap));
            Assert.AreEqual(GameModeState.FarmAndExplore, TerraNovaFlowRules.NormalizeRequestedMode(GameModeState.FarmAndExplore));
            Assert.AreEqual(GameModeState.SpaceFlight3D, TerraNovaFlowRules.NormalizeRequestedMode(GameModeState.SpaceFlight3D));
            Assert.IsTrue(TerraNovaFlowRules.ShouldOpenUniverseMapOnArrival(GameModeState.StarMap));
            Assert.IsFalse(TerraNovaFlowRules.ShouldOpenUniverseMapOnArrival(GameModeState.FarmAndExplore));
            Assert.AreEqual(GameModeState.FarmAndExplore, TerraNovaFlowRules.SanitizeRestoredMode(GameModeState.StarMap));
            Assert.AreEqual(GameModeState.TacticalCombat, TerraNovaFlowRules.SanitizeRestoredMode(GameModeState.TacticalCombat));
        }

        [Test]
        public void TerraNova_UsesColonyLoadingAndSkipsLegacyOrbitalMarshal()
        {
            Assert.AreEqual("planet_terra_nova", TerraNovaFlowRules.ResolveLoadingMapId("planet_terra_verde"));
            Assert.AreEqual("planet_terra_nova", TerraNovaFlowRules.ResolveLoadingMapId("terra-nova"));
            Assert.AreEqual("planet_oceania", TerraNovaFlowRules.ResolveLoadingMapId("planet_oceania"));
            Assert.IsTrue(TerraNovaFlowRules.ShouldClearOrbitBeforeLanding("planet_terra_verde", true));
            Assert.IsFalse(TerraNovaFlowRules.ShouldClearOrbitBeforeLanding("planet_terra_verde", false));
            Assert.IsFalse(TerraNovaFlowRules.ShouldClearOrbitBeforeLanding("planet_vulcan", true));
        }

        [Test]
        public void LandOnTerraNovaFromOrbit_GoesToPlayableSurface()
        {
            var session = new GameSession(9301);
            session.CurrentMode = GameModeState.SpaceFlight3D;

            var res = session.LandOnTerraNovaFromOrbit();

            Assert.IsTrue(res.Ok, res.Message);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.AreEqual(TerraNovaOrbitalEntryRules.TerraNovaPlanetId, session.ActivePlanet.PlanetId);
            Assert.IsFalse(session.IsInsideMotherShip);
            var rec = session.PlanetConquest.GetRecord(TerraNovaOrbitalEntryRules.TerraNovaPlanetId);
            Assert.IsNotNull(rec);
            Assert.IsTrue(rec.OrbitCleared);
            Assert.AreEqual(PlanetConquestStage.GroundConquestBattle, rec.Stage);
            Assert.IsFalse(rec.GroundBattleWon);
            Assert.IsTrue(session.ShouldLaunchTerraNovaConquestFirst());
            Assert.IsFalse(session.CompleteMothershipLandingConquest(9, -2).Ok);
            Assert.IsNull(session.ActiveOrbitalBattle);
        }

        [Test]
        public void ReturnToShip_FromTerraNova_LaunchesSpaceFlight_AndCanLandAgain()
        {
            var session = new GameSession(9302);
            Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok);

            var up = session.ReturnToShipFromPlanet();
            Assert.IsTrue(up.Ok, up.Message);
            Assert.AreEqual(GameModeState.SpaceFlight3D, session.CurrentMode);

            var again = session.LandOnTerraNovaFromOrbit();
            Assert.IsTrue(again.Ok, again.Message);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
        }

        [Test]
        public void StuckInLegacyStarMap_ReturnToShip_RecoversIntoSpaceFlight()
        {
            var session = new GameSession(9303);
            Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok);
            session.CurrentMode = GameModeState.StarMap;

            var up = session.ReturnToShipFromPlanet();
            Assert.IsTrue(up.Ok, up.Message);
            Assert.AreEqual(GameModeState.SpaceFlight3D, session.CurrentMode);
        }
    }
}
