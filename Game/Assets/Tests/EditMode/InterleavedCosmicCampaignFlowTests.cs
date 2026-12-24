using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes Core (Zero UnityEngine) para o fluxo oficial intercalado:
    /// Khar-Dun (Cap. I) -> Ato I -> Nave-Mae no Atlas -> Tutorial dos Modulos -> Sair da Nave
    /// -> Ato II -> Planeta 2 (Vael-Mora / Cap. II) -> Ato III -> Ferrum-IX -> Ato IV -> No-Zero
    /// -> Ato V -> Miragem de Vidro -> Ato VI -> Selva de Vyr.
    /// </summary>
    public sealed class InterleavedCosmicCampaignFlowTests
    {
        [Test]
        public void FreshSave_ShowsOnlyKharDun_HidesMothershipAndPlanets2To6()
        {
            var j = new PlayerJourneyProgressState();
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet1KharDunId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.MotherShipRadarId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet3FerrumId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet4NoZeroId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet5MiragemId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet6SelvaVyrId));
        }

        [Test]
        public void Act1_RevealsMothership_BridgeLaunchQueuesAct2WithoutRevealingPlanet2_Act2RevealsVaelMora()
        {
            var j = new PlayerJourneyProgressState
            {
                PrologueCompleted = true,
                Chapter01Completed = true,
                MotherShipUnlocked = true
            };

            Assert.IsTrue(j.IsCosmicAct01Pending);
            Assert.AreEqual(CosmicStoryCampaignCatalog.Act1Id, j.GetPendingInterleavedCosmicActId());
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.MotherShipRadarId));

            // 1. Vencer Ato I revela a Nave-Mae no Atlas Estelar (e NAO libera Planeta 2 ainda!)
            string revealed1 = j.CompleteCosmicActAndRevealNextPlanet(CosmicStoryCampaignCatalog.Act1Id);
            Assert.AreEqual(PlayerJourneyProgressState.MotherShipRadarId, revealed1);
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.MotherShipRadarId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsTrue(j.IsMotherShipExploreQuestActive);

            // 2. Completar os modulos da Nave-Mae e sair pela Ponte enfileira Ato II, mantendo Planeta 2 oculto
            j.MotherShipQuestTalkedToDwarf = true;
            j.MotherShipQuestClickedWarpDrive = true;
            j.MotherShipQuestCookedFirstDish = true;
            j.MotherShipQuestOpenedShipSelector = true;
            j.MotherShipQuestEquippedShipItem = true;
            j.CompleteMotherShipBridgeLaunch();

            Assert.IsTrue(j.IsMotherShipExploreQuestCompleted);
            Assert.IsTrue(j.IsCosmicAct02Pending);
            Assert.AreEqual(CosmicStoryCampaignCatalog.Act2Id, j.GetPendingInterleavedCosmicActId());
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsFalse(j.IsStoryPlanetUnlockedByCosmicAct(PlayerJourneyProgressState.Planet2VaelMoraId));

            // 3. Vencer Ato II revela e libera o Planeta 2 (Vael-Mora)
            string revealed2 = j.CompleteCosmicActAndRevealNextPlanet(CosmicStoryCampaignCatalog.Act2Id);
            Assert.AreEqual(PlayerJourneyProgressState.Planet2VaelMoraId, revealed2);
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsTrue(j.IsStoryPlanetUnlockedByCosmicAct(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsFalse(j.IsCosmicAct02Pending);
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet3FerrumId));
        }

        [Test]
        public void Acts3To6_InterleaveStrictlyWithPlanets3To6()
        {
            var j = new PlayerJourneyProgressState
            {
                PrologueCompleted = true,
                Chapter01Completed = true,
                CosmicAct01Completed = true,
                MotherShipDiscovered = true,
                MotherShipUnlocked = true,
                MotherShipQuestLaunchedFromBridge = true,
                CosmicAct02Completed = true,
                Planet2Discovered = true
            };

            // Conclui Cap. II (Vael-Mora) -> Ato III pendente, Ferrum-IX ainda oculto
            j.OnPlanet2DestinyCrystalObtained();
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.TerraNovaRadarId));
            Assert.IsTrue(j.IsCosmicAct03Pending);
            Assert.AreEqual(CosmicStoryCampaignCatalog.Act3Id, j.GetPendingInterleavedCosmicActId());
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet3FerrumId));
            Assert.IsFalse(j.IsStoryPlanetUnlockedByCosmicAct(PlayerJourneyProgressState.Planet3FerrumId));

            // Ato III -> libera Ferrum-IX
            Assert.AreEqual(PlayerJourneyProgressState.Planet3FerrumId, j.CompleteCosmicActAndRevealNextPlanet(CosmicStoryCampaignCatalog.Act3Id));
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet3FerrumId));
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet4NoZeroId));

            // Cap. III -> Ato IV -> No-Zero
            j.Chapter03Completed = true;
            Assert.IsTrue(j.IsCosmicAct04Pending);
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet4NoZeroId));
            Assert.AreEqual(PlayerJourneyProgressState.Planet4NoZeroId, j.CompleteCosmicActAndRevealNextPlanet(CosmicStoryCampaignCatalog.Act4Id));
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet4NoZeroId));

            // Cap. IV -> Ato V -> Miragem de Vidro
            j.Chapter04Completed = true;
            Assert.IsTrue(j.IsCosmicAct05Pending);
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet5MiragemId));
            Assert.AreEqual(PlayerJourneyProgressState.Planet5MiragemId, j.CompleteCosmicActAndRevealNextPlanet(CosmicStoryCampaignCatalog.Act5Id));
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet5MiragemId));

            // Cap. V -> Ato VI -> Selva de Vyr
            j.Chapter05Completed = true;
            Assert.IsTrue(j.IsCosmicAct06Pending);
            Assert.IsFalse(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet6SelvaVyrId));
            Assert.AreEqual(PlayerJourneyProgressState.Planet6SelvaVyrId, j.CompleteCosmicActAndRevealNextPlanet(CosmicStoryCampaignCatalog.Act6Id));
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet6SelvaVyrId));
            Assert.AreEqual(string.Empty, j.GetPendingInterleavedCosmicActId());
        }

        [Test]
        public void LegacyPostChapter02Save_KeepsMothershipAndPlanet2Unlocked()
        {
            var j = new PlayerJourneyProgressState
            {
                PrologueCompleted = true,
                Chapter01Completed = true,
                Chapter02Completed = true
            };
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.MotherShipRadarId));
            Assert.IsTrue(j.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsTrue(j.IsStoryPlanetUnlockedByCosmicAct(PlayerJourneyProgressState.Planet2VaelMoraId));
            Assert.IsTrue(j.IsMotherShipExploreQuestCompleted);
        }
    }
}
