using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class HudOrnateFramesTests
    {
        [TearDown]
        public void TearDown()
        {
            HudSafeArea.ResetForTests();
            HudUiKit.ResetTextureCacheForTests();
        }

        [Test]
        public void OrnateUiFrames_SharedConstants_MatchLootFeedContract()
        {
            Assert.AreEqual("input_login_field_bar", OrnateUiFrames.SlimRowArtName);
            Assert.AreEqual("Textures/UI/Login/input_login_field_bar", OrnateUiFrames.SlimRowResourcePath);
            Assert.AreEqual("pd-ornate-row", OrnateUiFrames.SlimRowUssClass);
            Assert.AreEqual("pd-ornate-item-slot", OrnateUiFrames.ItemSlotUssClass);
            Assert.AreEqual("pd-ornate-slot-glow", OrnateUiFrames.ItemSlotGlowUssClass);
            Assert.AreEqual(44f, OrnateUiFrames.SlimRowHeight, 0.01f);
            Assert.AreEqual(OrnateUiFrames.ItemSlotCommonPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Normal));
            Assert.AreEqual(OrnateUiFrames.ItemSlotRarePath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Rare));
            Assert.AreEqual(OrnateUiFrames.ItemSlotEpicPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Epic));
            Assert.AreEqual(OrnateUiFrames.ItemSlotLegendaryPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Legendary));
            Assert.AreEqual("pd-ornate-item-slot--epic", OrnateUiFrames.ItemSlotRarityUssClass(EquipmentRarityTier.Epic));
        }

        [Test]
        public void HudUiKit_ReusesOrnateUiFramesPaths_ForSlotsAndSlimRow()
        {
            Assert.AreEqual(OrnateUiFrames.ItemSlotCommonPath, HudUiKit.TexLootSlotCommon);
            Assert.AreEqual(OrnateUiFrames.SlimRowResourcePath, HudUiKit.TexSlimRow);
            Assert.AreEqual(OrnateUiFrames.ItemSlotIconInset / OrnateUiFrames.ItemSlotSize, HudUiKit.InsetLootSlot.x, 0.0001f);
        }

        [Test]
        public void PadWithNormalizedInsets_AnchorsToInnerWindow()
        {
            var go = new GameObject("InsetHost");
            try
            {
                var rt = go.AddComponent<RectTransform>();
                var inset = new Vector4(0.1f, 0.2f, 0.3f, 0.4f);
                HudUiKit.PadWithNormalizedInsets(rt, inset);
                Assert.AreEqual(0.1f, rt.anchorMin.x, 0.0001f);
                Assert.AreEqual(0.2f, rt.anchorMin.y, 0.0001f);
                Assert.AreEqual(0.7f, rt.anchorMax.x, 0.0001f);
                Assert.AreEqual(0.6f, rt.anchorMax.y, 0.0001f);
                Assert.AreEqual(Vector2.zero, rt.offsetMin);
                Assert.AreEqual(Vector2.zero, rt.offsetMax);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ApplyTopCenterSafeArea_ShrinksAndShifts_WhenInventoryInsetIsOpen()
        {
            var root = new GameObject("SafeAreaCanvas", typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                // Canvas lógico de 1920×1080 (o do HUD com CanvasScaler); em batch a tela pode ter 640 px.
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)root.transform).sizeDelta = new Vector2(1920f, 1080f);
                var panel = new GameObject("Quest", typeof(RectTransform));
                panel.transform.SetParent(root.transform, false);
                var rt = (RectTransform)panel.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);

                HudSafeArea.SetRightInset(0f);
                HudUiKit.ApplyTopCenterSafeArea(rt, 680f, 140f, -6f, identityRight: 464f, minimapWidth: 212f, minimapRightMargin: 12f);
                float widthOpenWorld = rt.sizeDelta.x;
                Assert.AreEqual(680f, widthOpenWorld, 1f);

                HudSafeArea.SetRightInset(584f);
                HudUiKit.ApplyTopCenterSafeArea(rt, 680f, 140f, -6f, identityRight: 464f, minimapWidth: 212f, minimapRightMargin: 12f);
                Assert.LessOrEqual(rt.sizeDelta.x, widthOpenWorld + 0.01f);
                float canvasW = HudUiKit.CanvasWidth(rt);
                float mapLeft = canvasW - 12f - 212f - 584f;
                float right = canvasW * 0.5f + rt.sizeDelta.x * 0.5f + rt.anchoredPosition.x;
                Assert.LessOrEqual(right, mapLeft - 7.5f);
                float left = canvasW * 0.5f - rt.sizeDelta.x * 0.5f + rt.anchoredPosition.x;
                Assert.GreaterOrEqual(left, 464f - 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InventorySidebar_StillClearsFramedSkillBarAndMinimap()
        {
            foreach (var res in new[] { (1280f, 720f), (1920f, 1080f), (2560f, 1080f), (1920f, 1200f), (1680f, 1050f) })
            {
                var geo = InventorySidebarLayout.Compute(res.Item1, res.Item2);
                float skillLeft = res.Item1 * 0.5f - InventorySidebarLayout.SkillBarWidth * 0.5f;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        skillLeft, InventorySidebarLayout.SkillBarBottom,
                        InventorySidebarLayout.SkillBarWidth, InventorySidebarLayout.SkillBarHeight),
                    $"Skill bar sobreposta em {res.Item1}x{res.Item2}");

                float mapLeft = res.Item1 - InventorySidebarLayout.MinimapRightMargin - InventorySidebarLayout.MinimapWidth - geo.RightInset;
                float mapBottom = res.Item2 - InventorySidebarLayout.MinimapTopOffset - InventorySidebarLayout.MinimapHeight;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        mapLeft, mapBottom, InventorySidebarLayout.MinimapWidth, InventorySidebarLayout.MinimapHeight),
                    $"Minimapa sobreposto em {res.Item1}x{res.Item2}");
            }
        }
    }
}
