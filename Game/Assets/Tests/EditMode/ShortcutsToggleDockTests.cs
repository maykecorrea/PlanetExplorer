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
        public void DockAfter_ToggleSitsAtEndOfSkillBar_WithSlotHeight_PanelAboveDock()
        {
            _canvas = new GameObject("HudCanvas", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_canvas.transform;
            root.sizeDelta = new Vector2(1920f, 1080f);

            var dock = Child(root, "SkillBarDock", new Vector2(0f, 10f), new Vector2(760f, 168f));
            RectTransform lastSlot = null;
            for (int i = 0; i < 8; i++)
            {
                float x = i < 4 ? (-244f + i * 56f) : (76f + (i - 4) * 56f);
                lastSlot = Child(dock, "MainSkill_" + i, new Vector2(x, 0f), new Vector2(52f, 50f));
            }
            var end = Child(dock, "RightSideOrb", new Vector2(306f, 4f), new Vector2(54f, 54f));
            Child(dock, "HeroMpWingFrame", new Vector2(38f, 91f), new Vector2(300f, 60f));

            var menu = HudShortcutsMenu.Install(root, null);
            Assert.IsNotNull(menu);
            menu.DockAfter(end, lastSlot, 12f);

            var t = menu.ToggleRect;
            Assert.GreaterOrEqual(t.anchoredPosition.x, 333f + 8f, "depois do fim da barra, com folga — sem sobrepor");
            Assert.LessOrEqual(t.anchoredPosition.x, 333f + 24f, "colado ao fim da barra");
            Assert.AreEqual(50f, t.sizeDelta.y, 0.01f, "altura dos slots de skill");
            Assert.AreEqual(10f, t.anchoredPosition.y, 0.01f, "base alinhada aos slots");

            menu.SetOpen(true);
            menu.CompleteAnimation();
            var p = menu.PanelRect;
            Assert.AreEqual(t.anchoredPosition.x + HudShortcutsMenu.ToggleWidth, p.anchoredPosition.x, 0.01f, "painel ancorado no canto direito");
            Assert.GreaterOrEqual(p.anchoredPosition.y, 10f + 168f, "painel acima da doca (HP/MP livres)");
        }

        [Test]
        public void TerraNova_GameHUDController_MountsStandardUnifiedHud_AndRemovesLegacyInterface()
        {
            var host = new GameObject("TerraNovaHudTestHost");
            try
            {
                var hud = host.AddComponent<GameHUDController>();
                hud.Initialize(null);

                Assert.IsNotNull(hud.CompactHud, "Terra Nova deve montar o CompactSceneVitalsAndClassBarHud padrão.");
                Assert.IsNotNull(hud.UnifiedMinimap, "Terra Nova deve montar o KharDunHudMinimap holográfico padrão.");
                Assert.IsNotNull(hud.QuestTrackerCard, "Terra Nova deve montar o Rastreador AAA de Missões abaixo do minimapa.");
                Assert.IsNotNull(hud.SideItemsDock, "Terra Nova deve montar o HudSideItemsDock padrão.");
                Assert.IsNotNull(hud.PartyFrame, "Terra Nova deve montar o HudPartyFrame padrão.");
                Assert.IsNotNull(hud.PartnerAiPanel, "Terra Nova deve montar o PartnerAiControlPanel padrão.");

                Transform root = hud.HudCanvasRoot;
                Assert.IsNotNull(root);
                Assert.IsNull(root.Find("EventBanner"), "EventBanner legado deve estar removido.");
                Assert.IsNull(root.Find("InteractPromptF"), "InteractPromptF fixo no rodapé deve estar removido.");
                Assert.IsNull(root.Find("AionBottomCenterDock"), "AionBottomCenterDock legado deve estar removido.");
                Assert.IsNull(root.Find("AAA_MinimapRoot"), "Minimapa quadrado legado deve estar removido.");
                Assert.IsNull(root.Find("TileInspector"), "TileInspector legado deve estar removido.");
                Assert.IsNull(root.Find("EventLog"), "EventLog legado deve estar removido.");
                Assert.IsNull(root.Find("CombatBar"), "CombatBar UGUI legado deve estar removido.");
                Assert.IsNull(root.Find("FreeRoamArenaFFXIBar"), "FreeRoamArenaFFXIBar UGUI legado deve estar removido.");
                Assert.IsNull(root.Find("CharacterSheetModal"), "CharacterSheetModal UGUI legado deve estar removido.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
