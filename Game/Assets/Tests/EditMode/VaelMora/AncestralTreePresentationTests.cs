using NUnit.Framework;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Árvore Ancestral — arte do Mayke nos slots (sem placeholders) e HUD (marcos 60/25, contorno da defesa).</summary>
    public class AncestralTreePresentationTests
    {
        [Test]
        public void TreeVfx_AllMaykeSlotsLoad_NoPlaceholdersLeft()
        {
            Assert.AreEqual(0, TreeVfx.PlaceholderSlots.Length);
            foreach (var s in new[] { TreeVfx.SpearSlot, TreeVfx.SpearWarnSlot, TreeVfx.SpearShatterSlot, "tree_leaf_dust", "tree_leaf_ring", "tree_leaf_decay", "tree_leaf_target", "tree_call_seed", "tree_root_fissure", "tree_esp_shock", "tree_lash_sweep" })
                Assert.IsTrue(TreeVfx.HasSlot(s), s);
            foreach (var s in TreeVfx.TideSplashFrames) Assert.IsTrue(TreeVfx.HasSlot(s), s);
            var spear = Resources.Load<Texture2D>(TreeVfx.TextureFolder + TreeVfx.SpearSlot);
            Assert.Greater(spear.height, spear.width, "lança vertical");
            Assert.LessOrEqual(TreeVfx.Peak, 1.45f);
        }

        [Test]
        public void TreeHud_PhaseMarksAndSoldierDefenseOutline()
        {
            CollectionAssert.AreEqual(new[] { 0.60f, 0.25f }, AncestralTreeHud.PhaseMarks);
            var hud = AncestralTreeHud.Create(null);
            try
            {
                hud.Show(true);
                Assert.IsTrue(hud.HasMaykeFrame, "moldura do Mayke"); Assert.IsTrue(hud.HasMaykeIcon, "ícone do soldado");
                hud.Set(0.5f, 2, true, "ÁRVORE ANCESTRAL");
                Assert.IsTrue(hud.DefenseOutline); Assert.AreEqual(2, hud.SoldierCount); Assert.AreEqual(0.5f, hud.Hp01, 1e-4);
                hud.Set(0.5f, 0, false, null);
                Assert.IsFalse(hud.DefenseOutline);
            }
            finally { Object.DestroyImmediate(hud.gameObject); }
        }
    }
}
