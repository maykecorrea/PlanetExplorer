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
    
        [Test]
        public void VfxUnderlay_DarkTwinDrawnFirst_BoostedAndDiesWithMain()
        {
            var v = TreeVfx.Ensure(null);
            try
            {
                int n0 = TreeVfx.ActiveCount;
                v.UnderlayPrefix = "Textures/VFX/Serpent/"; v.UnderlayDarkness = VaelMoraSceneRuntimeController.SerpentUnderlayDarkness; v.UnderlayBoost = 1.35f; v.UnderlayBillboards = false;
                var fx = v.Spawn("Textures/VFX/Serpent/" + VaelMoraSceneRuntimeController.SerpentVfxSlots[0], Vector3.zero, 4f, Color.white, 1f, TreeVfx.Facing.Ground, 1f);
                Assert.IsNotNull(fx.Shadow); Assert.IsTrue(fx.Shadow.IsShadow);
                Assert.AreEqual(3039, fx.Shadow.R.sharedMaterial.renderQueue);
                Assert.AreEqual(0f, fx.Shadow.R.sharedMaterial.GetFloat("_Additive"));
                Assert.AreEqual(1.35f, fx.Intensity, 1e-4);
                Assert.AreEqual(n0 + 2, TreeVfx.ActiveCount);
                var bb = v.Spawn("Textures/VFX/Serpent/" + VaelMoraSceneRuntimeController.SerpentVfxSlots[0], Vector3.zero, 4f, Color.white, 1f, TreeVfx.Facing.Billboard, 1f);
                Assert.IsNull(bb.Shadow);
                var other = v.Spawn("Textures/VFX/Glob/glob_warning_silhouette", Vector3.zero, 4f, Color.white, 1f, TreeVfx.Facing.Ground, 1f);
                Assert.IsNull(other.Shadow);
                v.Step(0.5f); Assert.Greater(fx.Shadow.T.localScale.x, fx.T.localScale.x);
                v.Step(0.6f); v.Step(0.01f);
                Assert.AreEqual(n0, TreeVfx.ActiveCount);
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }
    
        [Test]
        public void SerpentAltar_StepsClimbable_DecalsSitOnTheStep_CorridorReadable()
        {   // TryMove: subida máx. 0,75 m e cápsula começando 0,55 m acima dos pés → degrau tem de ser < 0,55
            Assert.Less(VaelMoraWorldBuilder.AltarStep, 0.55f);
            var R = VaelMoraWorldBuilder.AltarTierRadius;
            Assert.AreEqual(0f, VaelMoraSceneRuntimeController.SerpentAltarTop(R[0] + 0.1f));
            Assert.AreEqual(VaelMoraWorldBuilder.AltarStep, VaelMoraSceneRuntimeController.SerpentAltarTop(R[0] - 0.1f), 1e-4);
            Assert.AreEqual(3f * VaelMoraWorldBuilder.AltarStep, VaelMoraSceneRuntimeController.SerpentAltarTop(0f), 1e-4);
            Assert.Greater(VaelMoraSceneRuntimeController.SerpentCorridorShadowGrow, 1.25f);
            Assert.Greater(VaelMoraSceneRuntimeController.SerpentCorridorEdgeWidth, 1f);
        }
    }
}
