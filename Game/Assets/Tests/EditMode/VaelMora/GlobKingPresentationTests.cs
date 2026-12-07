using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Rei Glob — VFX glob_z1..z6 carregam, arena 2.5D (arte + abrigo atrás dos cascos), HUD 1ª/12x e gancho de vídeo com crossfade.</summary>
    public class GlobKingPresentationTests
    {
        [Test]
        public void GlobVfxAndArenaArt_AllLoad()
        {
            foreach (var s in VaelMoraSceneRuntimeController.GlobVfxSlots) Assert.IsTrue(TreeVfx.HasSlot("Textures/VFX/Glob/" + s), s);
            foreach (var s in new[] { "glob_bg_far", "glob_bg_mid", "glob_fg", "glob_godray" }) Assert.IsNotNull(Resources.Load<Texture2D>("Textures/Env/Glob/" + s), s);
        }

        [Test]
        public void Vortex_ShelterBehindHull_OnlyOnTheFarSideOfTheLedge()
        {
            var l = VaelMoraWorldBuilder.GlobLedges[3];
            Assert.IsTrue(VaelMoraSceneRuntimeController.GlobSheltered(l[0] - 1f, l[2] - 0.2f));
            Assert.IsFalse(VaelMoraSceneRuntimeController.GlobSheltered(l[1] + 1f, l[2] - 0.2f), "do lado da boca não protege");
            Assert.IsFalse(VaelMoraSceneRuntimeController.GlobSheltered(l[0] - 1f, l[2] + 5f));
        }

        [Test]
        public void GlobHud_Form12xCracksFrameTurnsCrimsonAndRetitles_ArrowsDuringVortex()
        {
            var hud = GlobKingHud.Create(null);
            try
            {
                hud.Show(true); Assert.IsTrue(hud.HasMaykeFrames);
                hud.Set(0.8f, false, "O GLOB — O GRANDE COMEDOR"); Assert.IsFalse(hud.Form12x);
                hud.Set(1f, true, "REI GLOB — O FUNDO DO RIO"); Assert.IsTrue(hud.Form12x); Assert.AreEqual("REI GLOB — O FUNDO DO RIO", hud.Title);
                hud.Arrows(true, 1f); Assert.IsTrue(hud.ArrowsOn); hud.Arrows(false, 1f); Assert.IsFalse(hud.ArrowsOn);
                hud.DashEdge(true, 1f); Assert.IsTrue(hud.DashEdgeOn); Assert.AreEqual(1f, hud.DashEdgeSide); Assert.IsFalse(hud.ArrowsOn, "seta do titã é separada das setas da correnteza");
                hud.Show(false); Assert.IsFalse(hud.DashEdgeOn, "some com o HUD");
            }
            finally { Object.DestroyImmediate(hud.gameObject); }
        }

        [Test]
        public void BossVideoHook_VideosPresent_CrossfadeFiresLast0Point4s()
        {
            Assert.IsTrue(BossVideoHook.Exists(BossVideoHook.TreeIntro)); Assert.IsTrue(BossVideoHook.Exists(BossVideoHook.GlobForm12x));
            var h = BossVideoHook.Create();
            try
            {
                bool cross = false, done = false;
                h.Play(BossVideoHook.GlobForm12x, "REI GLOB", () => cross = true, () => done = true);
                Assert.IsTrue(h.IsPlaceholder, "editor sem play → placeholder");
                h.Step(h.Length - 0.45f); Assert.IsFalse(cross);
                h.Step(0.1f); Assert.IsTrue(cross); Assert.IsFalse(done);
                h.Step(0.4f); Assert.IsTrue(done); Assert.IsFalse(h.Playing);
            }
            finally { Object.DestroyImmediate(h.gameObject); }
        }
    
        [Test]
        public void GlobBody_StaysBehindPlayPlane_AttacksReadOnTop()
        {   // VFX do Glob ficam em z −0,3…−1; o corpo da forma 1 (mesmo inflado, z fixo) e o titã 12x ficam atrás
            Assert.Greater(VaelMoraSceneRuntimeController.Glob1BodyZ - VaelMoraSceneRuntimeController.Glob1BodyDepth * 0.5f, -0.3f);
            Assert.Greater(VaelMoraSceneRuntimeController.Glob12xBodyZ - 5f * GlobKingFight.Form2VisualScale * 0.55f * 0.5f, 1.5f);
            Assert.Greater(VaelMoraSceneRuntimeController.GlobUnderlay2, VaelMoraSceneRuntimeController.GlobUnderlay1);
        }
    }
}
