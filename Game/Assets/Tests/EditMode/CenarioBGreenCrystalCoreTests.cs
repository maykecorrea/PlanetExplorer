using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public class CenarioBGreenCrystalCoreTests
    {
        [Test]
        public void GrantFromCenarioBPedestal_GrantsGreenGenesisRelicAndUnlocksSkill_Idempotently()
        {
            var hero = new CombatUnitState { UnitId = "hero", Name = "Kael", CurrentMp = 40 };
            var inv = new InventorySystem();

            Assert.IsFalse(GenesisRootsSkill.IsUnlocked(hero));
            Assert.IsTrue(GenesisRootsSkill.GrantFromCenarioBPedestal(hero, inv));
            Assert.IsFalse(GenesisRootsSkill.GrantFromCenarioBPedestal(hero, inv), "não deve duplicar o Cristal da Gênese Viva");

            Assert.IsTrue(GenesisRootsSkill.IsUnlocked(hero));
            Assert.AreEqual(1, inv.GetCount(GenesisRootsSkill.RelicItemId));
            Assert.IsTrue(GenesisRootsSkill.RelicDescriptionPt.Contains("Altar do Precipício"));
            Assert.IsTrue(GenesisRootsSkill.RelicDescriptionEn.Contains("Precipice Altar"));
            Assert.IsTrue(GenesisRootsSkill.RelicDescriptionPt.Contains("Vael-Mora"));
        }

        [Test]
        public void SyncWithStory_SuppressMatterCrystalForGenesis_DoesNotGrantCrystal01AndRemovesStrayCopy()
        {
            var story = new MainStoryChroniclesState { SwordFragmentsCollected = 1 };
            var inv = new InventorySystem();
            var squad = new List<CombatUnitState> { new CombatUnitState { UnitId = "hero", Name = "Kael" } };
            string matterId = DestinyCrystalCatalog.GetByNumber(1).CrystalId;

            // Simula um save antigo que já recebeu crystal_01_materia indevidamente na coleta do Cenário B
            inv.AddItem(matterId, 1);
            Assert.AreEqual(1, inv.GetCount(matterId));

            var rep = DestinyCrystalGems.SyncWithStory(story, inv, squad, suppressMatterCrystalForGenesis: true);

            Assert.IsFalse(rep.Granted.Contains(matterId), "Cenário B concede Cristal da Gênese Viva (verde), nunca Cristal da Matéria");
            Assert.AreEqual(0, inv.GetCount(matterId), "cópia solta de crystal_01_materia deve ser limpa na migração");
        }

        [Test]
        public void SyncWithStory_SuppressMatterCrystalForGenesis_StillGrantsSubsequentCrystals()
        {
            var story = new MainStoryChroniclesState { SwordFragmentsCollected = 2 };
            var inv = new InventorySystem();
            var squad = new List<CombatUnitState> { new CombatUnitState { UnitId = "hero", Name = "Kael" } };
            string matterId = DestinyCrystalCatalog.GetByNumber(1).CrystalId;
            string energyId = DestinyCrystalCatalog.GetByNumber(2).CrystalId;

            var rep = DestinyCrystalGems.SyncWithStory(story, inv, squad, suppressMatterCrystalForGenesis: true);

            Assert.AreEqual(0, inv.GetCount(matterId));
            Assert.AreEqual(1, inv.GetCount(energyId));
            Assert.IsTrue(rep.Granted.Contains(energyId));
        }
    }
}
