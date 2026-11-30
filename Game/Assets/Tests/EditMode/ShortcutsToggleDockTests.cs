using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class ShortcutsToggleDockTests
    {
        GameObject _canvas;

        [TearDown]
        public void TearDown()
        {
            if (_canvas != null) Object.DestroyImmediate(_canvas);
        }

        static RectTransform Child(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        [Test]
        public void ChildRectInCanvas_MatchesAionDockGeometry()
        {
            var bc = new Vector2(0.5f, 0f);
            var orb = HudShortcutsMenu.ChildRectInCanvas(bc, new Vector2(0f, 10f), bc, new Vector2(760f, 168f),
                bc, new Vector2(306f, 4f), bc, new Vector2(54f, 54f), new Vector2(1920f, 1080f));
            Assert.AreEqual(279f, orb.xMin, 0.01f);
            Assert.AreEqual(333f, orb.xMax, 0.01f);
            Assert.AreEqual(14f, orb.yMin, 0.01f);
        }

        [Test]
        public void OpenWorld_ToggleSitsAtEndOfSkillBar_WithSlotHeight_PanelAboveDock()
        {
            _canvas = new GameObject("HudCanvas", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_canvas.transform;
            root.sizeDelta = new Vector2(1920f, 1080f);

            // mesma geometria do AionStyleGameHudOverlay (doca 760×168 em y=10; slots 52×50; orbe [C] 54 em x=306)
            var dock = Child(root, "AionBottomCenterDock", new Vector2(0f, 10f), new Vector2(760f, 168f));
            for (int i = 0; i < 8; i++)
            {
                float x = i < 4 ? (-244f + i * 56f) : (76f + (i - 4) * 56f);
                Child(dock, "MainSkill_" + i, new Vector2(x, 0f), new Vector2(52f, 50f));
            }
            Child(dock, "RightSideOrb", new Vector2(306f, 4f), new Vector2(54f, 54f));
            Child(dock, "HeroMpWingFrame", new Vector2(38f, 91f), new Vector2(300f, 60f));

            var menu = HudShortcutsMenu.Install(root, null);
            Assert.IsNotNull(menu);
            GameHUDController.DockShortcutsToggleOnSkillBar(root, menu);

            var t = menu.ToggleRect;
            Assert.GreaterOrEqual(t.anchoredPosition.x, 333f + 8f, "depois do orbe [C], com folga — sem sobrepor");
            Assert.LessOrEqual(t.anchoredPosition.x, 333f + 24f, "colado ao fim da barra");
            Assert.AreEqual(50f, t.sizeDelta.y, 0.01f, "altura dos slots de skill");
            Assert.AreEqual(10f, t.anchoredPosition.y, 0.01f, "base alinhada aos slots");

            menu.SetOpen(true);
            menu.CompleteAnimation();
            var p = menu.PanelRect;
            Assert.AreEqual(t.anchoredPosition.x + HudShortcutsMenu.ToggleWidth, p.anchoredPosition.x, 0.01f, "painel ancorado no canto direito");
            Assert.GreaterOrEqual(p.anchoredPosition.y, 10f + 168f, "painel acima da doca (HP/MP livres)");
        }
    }
}
