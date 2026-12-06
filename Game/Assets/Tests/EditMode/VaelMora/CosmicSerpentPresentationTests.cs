using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Serpente Cósmica — VFX serp_z1..z6 carregam e HUD (moldura prateada, 3 ícones que acendem, meias-luas de borda).</summary>
    public class CosmicSerpentPresentationTests
    {
        [Test]
        public void SerpentVfx_AllSlotsUsedByPresenterLoad()
        {
            Assert.Greater(VaelMoraSceneRuntimeController.SerpentVfxSlots.Length, 15);
            foreach (var s in VaelMoraSceneRuntimeController.SerpentVfxSlots) Assert.IsTrue(TreeVfx.HasSlot("Textures/VFX/Serpent/" + s), s);
        }

        [Test]
        public void SerpentHud_FrameIconsLightAndEdgeWarnings()
        {
            CollectionAssert.AreEqual(new[] { 0.65f, 0.25f }, CosmicSerpentHud.PhaseMarks);
            var hud = CosmicSerpentHud.Create(null);
            try
            {
                hud.Show(true);
                Assert.IsTrue(hud.HasMaykeFrame); Assert.AreEqual(3, hud.MaykeIcons);
                hud.Set(0.4f, (int)SerpentSide.Direita, "SERPENTE CÓSMICA");
                Assert.AreEqual(2, hud.LitHead); Assert.AreEqual(0.4f, hud.Hp01, 1e-4);
                hud.Edges(false, true); Assert.IsTrue(hud.EdgeRight); Assert.IsFalse(hud.EdgeLeft);
                hud.Show(false); Assert.IsFalse(hud.EdgeRight);
            }
            finally { Object.DestroyImmediate(hud.gameObject); }
        }
    }
}
