using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class InventorySidebarLayoutTests
    {
        [TearDown]
        public void TearDown()
        {
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        [Test]
        public void Sidebar_Fits16By9_21By9_And16By10_WithoutCoveringCenterOrSkillBar()
        {
            AssertAspect(1920f, 1080f, expectedMaxWidth: 560f); // 16:9
            AssertAspect(2560f, 1080f, expectedMaxWidth: 560f); // 21:9 — largura limitada, centro ainda mais livre
            AssertAspect(1920f, 1200f, expectedMaxWidth: 560f); // 16:10
            AssertAspect(1280f, 720f, expectedMaxWidth: 560f);  // 16:9 compacto

            var ultra = InventorySidebarLayout.Compute(2560f, 1080f);
            var hd = InventorySidebarLayout.Compute(1920f, 1080f);
            Assert.Greater(ultra.Left, hd.Left, "Em 21:9 a barra fica mais à direita e libera o centro.");
            Assert.AreEqual(hd.Width, ultra.Width, 0.01f, "A largura satura no máximo; o extra de 21:9 vai para o mundo.");

            var tall = InventorySidebarLayout.Compute(1920f, 1200f);
            Assert.AreEqual(hd.Width, tall.Width, 0.01f);
            Assert.Greater(tall.Height, hd.Height, "Em 16:10 a barra aproveita a altura extra.");
        }

        [Test]
        public void Sidebar_DoesNotOverlapSkillBarOrMinimap_AfterHudInset()
        {
            foreach (var res in new[] { (1280f, 720f), (1920f, 1080f), (2560f, 1080f), (1920f, 1200f), (1680f, 1050f) })
            {
                var geo = InventorySidebarLayout.Compute(res.Item1, res.Item2);
                float skillLeft = res.Item1 * 0.5f - InventorySidebarLayout.SkillBarWidth * 0.5f;
                float skillBottom = InventorySidebarLayout.SkillBarBottom;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        skillLeft, skillBottom, InventorySidebarLayout.SkillBarWidth, InventorySidebarLayout.SkillBarHeight),
                    $"Skill bar sobreposta em {res.Item1}x{res.Item2}");

                float mapLeft = res.Item1 - InventorySidebarLayout.MinimapRightMargin - InventorySidebarLayout.MinimapWidth - geo.RightInset;
                float mapBottom = res.Item2 - InventorySidebarLayout.MinimapTopOffset - InventorySidebarLayout.MinimapHeight;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        mapLeft, mapBottom, InventorySidebarLayout.MinimapWidth, InventorySidebarLayout.MinimapHeight),
                    $"Minimapa sobreposto em {res.Item1}x{res.Item2} depois do recuo");

                Assert.Greater(geo.RightInset, geo.Width, "O recuo do HUD inclui a barra mais a margem.");
                Assert.GreaterOrEqual(geo.Left + geo.Width, res.Item1 - InventorySidebarLayout.HorizontalMargin - 0.5f);
                Assert.Greater(geo.Left, res.Item1 * 0.5f, "A barra fica na metade direita, sem cobrir o centro.");
            }
        }

        [Test]
        public void SplitCharacterModal_BuildsRightSidebar_WithoutDimmedCenterOverlay()
        {
            var holder = new GameObject("InvSidebarHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
                Assert.IsTrue(modal.IsOpen);

                var overlay = uiMgr.Root.Q("character_sidebar_overlay");
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(overlay, "Overlay da barra lateral deve existir.");
                Assert.IsNotNull(panel, "Painel da barra lateral deve existir.");
                Assert.IsTrue(overlay.ClassListContains("pd-sidebar-overlay"));
                Assert.IsFalse(overlay.ClassListContains("pd-overlay"), "Não deve usar o overlay escurecido central.");
                Assert.AreEqual(PickingMode.Ignore, overlay.pickingMode, "Cliques no centro/herói atravessam o overlay.");
                Assert.IsTrue(panel.ClassListContains("pd-inventory-sidebar"));
                Assert.Greater(HudSafeArea.RightInset, 0f);

                modal.Close();
                Assert.IsFalse(modal.IsOpen);
                Assert.AreEqual(0f, HudSafeArea.RightInset, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void CellStep_ShrinksToFitNarrowSidebar_AndCapsAt40()
        {
            Assert.AreEqual(40f, InventorySidebarLayout.CellStepForWidth(560f), 0.01f);
            Assert.LessOrEqual(InventorySidebarLayout.CellStepForWidth(420f), 40f);
            Assert.GreaterOrEqual(InventorySidebarLayout.CellStepForWidth(420f), 32f);
        }

        static void AssertAspect(float w, float h, float expectedMaxWidth)
        {
            var geo = InventorySidebarLayout.Compute(w, h);
            Assert.GreaterOrEqual(geo.Width, InventorySidebarLayout.MinWidth);
            Assert.LessOrEqual(geo.Width, expectedMaxWidth);
            Assert.Greater(geo.Height, 100f);
            Assert.GreaterOrEqual(geo.BottomMargin, InventorySidebarLayout.HorizontalMargin);
            Assert.AreEqual(w - InventorySidebarLayout.HorizontalMargin - geo.Width, geo.Left, 0.01f);
        }
    }
}
