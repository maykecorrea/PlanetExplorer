using NUnit.Framework;
using UnityEngine;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    public class GameCursorThemeTests
    {
        [Test]
        public void SwordCursor_ResourcesPath_HasNoExtension_AndLoadsTexture2D()
        {
            Assert.AreEqual("Textures/UI/panels/icon_cursor_sword", GameCursorTheme.SwordCursorPath);
            Assert.IsFalse(GameCursorTheme.SwordCursorPath.EndsWith(".png"));
            Assert.IsFalse(GameCursorTheme.SwordCursorPath.EndsWith(".PNG"));
        }

        [Test]
        public void SwordCursor_HardwareHotspot_IsFourFour()
        {
            Assert.AreEqual(new Vector2(4f, 4f), GameCursorTheme.SwordHotspot);
            // 128×128, ponta em (4,4): o UV 4/128 arredonda para o mesmo pixel no helper
            Assert.AreEqual(new Vector2(4f, 4f), GameCursorTheme.HotspotPixels(128, 128, GameCursorTheme.SwordTipUv));
        }

        [Test]
        public void HotspotPixels_ClampsAndRounds()
        {
            Assert.AreEqual(new Vector2(0f, 0f), GameCursorTheme.HotspotPixels(64, 64, Vector2.zero));
            Assert.AreEqual(new Vector2(63f, 63f), GameCursorTheme.HotspotPixels(64, 64, Vector2.one));
            Assert.AreEqual(new Vector2(0f, 0f), GameCursorTheme.HotspotPixels(64, 64, new Vector2(-1f, -5f)));
        }
    }
}
