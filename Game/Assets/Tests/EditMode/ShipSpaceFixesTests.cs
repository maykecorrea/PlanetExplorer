using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>fix/ship-space: overlay de pouca vida separado (herói x casco da nave), Terra Nova visível no espaço 3D e 4º item (Hangar) do Teletransporte.</summary>
    public class ShipSpaceFixesTests
    {
        [Test]
        public void LowHp_ShipMode_UsesShipHull_NotHeroHp()
        {
            Assert.AreEqual(LowHpBloodOverlayRules.VitalsSource.ShipHull, LowHpBloodOverlayRules.ResolveSource(true));
            Assert.AreEqual(LowHpBloodOverlayRules.VitalsSource.OnFoot, LowHpBloodOverlayRules.ResolveSource(false));
        }

        [Test]
        public void LowHp_FullHull_NeverLatches_EvenIfHeroWasLow()
        {
            float hull = LowHpBloodOverlayRules.HullPercent(260f, 260f);
            Assert.AreEqual(1f, hull, 0.0001f);
            // O herói a pé estava com 5% (latched = true); ao entrar na nave o estado é zerado e o casco cheio não liga o overlay.
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(0.05f, false));
            Assert.IsFalse(LowHpBloodOverlayRules.ShouldLatchActive(hull, false));
        }

        [Test]
        public void LowHp_LowHull_Latches_AndInvalidMaxHullIsTreatedAsFull()
        {
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(LowHpBloodOverlayRules.HullPercent(20f, 260f), false));
            Assert.AreEqual(0f, LowHpBloodOverlayRules.HullPercent(0f, 260f), 0.0001f);
            Assert.AreEqual(1f, LowHpBloodOverlayRules.HullPercent(10f, 0f), 0.0001f);
        }

        [Test]
        public void PlanetVisual_RadiusSanity_RejectsZeroNaNAndHuge()
        {
            Assert.IsTrue(PlanetVisualRules.IsRenderedRadiusSane(588f, 588f));
            Assert.IsFalse(PlanetVisualRules.IsRenderedRadiusSane(0f, 588f));
            Assert.IsFalse(PlanetVisualRules.IsRenderedRadiusSane(float.NaN, 588f));
            Assert.IsFalse(PlanetVisualRules.IsRenderedRadiusSane(0.4f, 588f));
            Assert.IsFalse(PlanetVisualRules.IsRenderedRadiusSane(58800f, 588f));
            Assert.IsFalse(PlanetVisualRules.IsRenderedRadiusSane(10f, 0f));
        }

        [Test]
        public void PlanetVisual_TerraNova_UsesLegacySetAndBrighterNightSide()
        {
            Assert.IsTrue(PlanetVisualRules.UsesLegacyTextureSet(TerraNovaOrbitalEntryRules.TerraNovaPlanetId, false));
            Assert.IsFalse(PlanetVisualRules.UsesLegacyTextureSet(TerraNovaOrbitalEntryRules.TerraNovaPlanetId, true));
            Assert.IsFalse(PlanetVisualRules.UsesLegacyTextureSet("planet_oceania", false));
            Assert.Greater(PlanetVisualRules.AmbientFor(TerraNovaOrbitalEntryRules.TerraNovaPlanetId), PlanetVisualRules.AmbientFor("planet_oceania"));
        }

        [Test]
        public void ElevatorModal_HasHangarAsFourthEntry()
        {
            Assert.AreEqual(4, MotherShipElevatorModalView.DeckEntryCount);
            Assert.AreEqual(4, MotherShipElevatorModalView.HangarDeckIndex);
        }
    }
}
