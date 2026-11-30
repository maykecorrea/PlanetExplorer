using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class CelestialManaCursorTests
    {
        [TearDown]
        public void TearDown()
        {
            CelestialManaCursorOverlay.TearDownForTests();
            GameCursorTheme.ResetUiPointerForTests();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        [Test]
        public void SwordCursor_ResourcesPath_AndHardwareHotspotStayPixelExact()
        {
            Assert.AreEqual("Textures/UI/panels/icon_cursor_sword", GameCursorTheme.SwordCursorPath);
            Assert.IsFalse(GameCursorTheme.SwordCursorPath.EndsWith(".png"));
            Assert.AreEqual(new Vector2(4f, 4f), GameCursorTheme.SwordHotspot);
            Assert.AreEqual(new Vector2(4f, 4f), GameCursorTheme.HotspotPixels(128, 128, GameCursorTheme.SwordTipUv));
            Assert.AreEqual(new Vector2(0f, 0f), GameCursorTheme.HotspotPixels(64, 64, Vector2.zero));
            Assert.AreEqual(new Vector2(63f, 63f), GameCursorTheme.HotspotPixels(64, 64, Vector2.one));
            Assert.AreEqual(new Vector2(0f, 0f), GameCursorTheme.HotspotPixels(64, 64, new Vector2(-1f, -5f)));
        }

        [Test]
        public void OverlayPivot_KeepsSwordTipAtMouse_ForDefaultSizeAndPadding()
        {
            float display = GameCursorTheme.SwordDisplaySize;
            float pad = GameCursorTheme.AuraPadding;
            float size = GameCursorTheme.OverlaySize(display, pad);
            Assert.AreEqual(display + pad * 2f, size, 0.001f);
            Assert.AreEqual(pad / size, GameCursorTheme.OverlayPadUv(display, pad), 0.0001f);

            Vector2 pivot = GameCursorTheme.OverlayPivot(display, pad, GameCursorTheme.SwordTipUv);
            // Ponta no espaço do quad (origem no canto superior esquerdo):
            float tipX = pad + GameCursorTheme.SwordTipUv.x * display;
            float tipYFromTop = pad + GameCursorTheme.SwordTipUv.y * display;
            // Com o pivô no mouse, a ponta deve cair em (mouse). Reconstruindo:
            Assert.AreEqual(tipX / size, pivot.x, 0.0001f);
            Assert.AreEqual(1f - tipYFromTop / size, pivot.y, 0.0001f);

            // Um quad colocado com este pivô em (100, 200) põe a ponta exatamente lá.
            float left = 100f - pivot.x * size;
            float bottom = 200f - pivot.y * size;
            float tipScreenX = left + tipX;
            float tipScreenY = bottom + (size - tipYFromTop);
            Assert.AreEqual(100f, tipScreenX, 0.01f);
            Assert.AreEqual(200f, tipScreenY, 0.01f);
        }

        [Test]
        public void OverlaySorting_IsAboveCutscenesAndPauseMenus()
        {
            Assert.AreEqual(32000, GameCursorTheme.SoftwareCursorSortingOrder);
            Assert.AreEqual(GameCursorTheme.SoftwareCursorSortingOrder, GameCursorTheme.OverlaySortingOrder);
            // Combat nesta branch expõe o mesmo const; no integ o controller antigo pode ainda não tê-lo.
            var combatOrder = typeof(KharDunWorldCombatController).GetField(
                "SoftwareCursorSortingOrder", BindingFlags.Public | BindingFlags.Static);
            if (combatOrder != null && combatOrder.IsLiteral)
                Assert.AreEqual(GameCursorTheme.SoftwareCursorSortingOrder, combatOrder.GetRawConstantValue());
            Assert.Greater(GameCursorTheme.OverlaySortingOrder, 9990);
            Assert.Greater(GameCursorTheme.OverlaySortingOrder, 200);
            Assert.Greater(GameCursorTheme.OverlaySortingOrder, 100);
            Assert.LessOrEqual(GameCursorTheme.OverlaySortingOrder, 32767);
        }

        [Test]
        public void HoverTints_MatchCombatVariants()
        {
            Assert.AreEqual(Color.white, GameCursorTheme.TintFor(CursorHoverKind.Default));
            Assert.AreEqual(new Color(1f, 0.35f, 0.3f, 1f), GameCursorTheme.TintFor(CursorHoverKind.Attack));
            Assert.AreEqual(new Color(1f, 0.85f, 0.35f, 1f), GameCursorTheme.TintFor(CursorHoverKind.Interact));
        }

        [Test]
        public void ManaColors_AreTheRequestedCyanAndViolet()
        {
            Assert.AreEqual(0x4F / 255f, GameCursorTheme.CoreMana.r, 0.002f);
            Assert.AreEqual(0xC3 / 255f, GameCursorTheme.CoreMana.g, 0.002f);
            Assert.AreEqual(0xFF / 255f, GameCursorTheme.CoreMana.b, 0.002f);
            Assert.AreEqual(0x7A / 255f, GameCursorTheme.AccentMana.r, 0.002f);
            Assert.AreEqual(0x5C / 255f, GameCursorTheme.AccentMana.g, 0.002f);
            Assert.AreEqual(0xFF / 255f, GameCursorTheme.AccentMana.b, 0.002f);
        }

        [Test]
        public void AuraShader_ExistsInResources_AndFindsByName()
        {
            string path = Path.Combine(Application.dataPath, "Resources/Shaders/UI/UI_CelestialManaCursor.shader");
            Assert.IsTrue(File.Exists(path), "Shader procedural da aura ausente: " + path);
            var loaded = Resources.Load<Shader>(GameCursorTheme.AuraShaderPath);
            Assert.IsNotNull(loaded, "Resources.Load não achou " + GameCursorTheme.AuraShaderPath);
            var found = Shader.Find(GameCursorTheme.AuraShaderName);
            Assert.IsNotNull(found, "Shader.Find não achou " + GameCursorTheme.AuraShaderName);
        }

        [Test]
        public void CursorManaAuraSetting_DefaultsOn_PersistsAndResets()
        {
            bool orig = GameSettingsManager.CursorManaAuraEnabled;
            try
            {
                GameSettingsManager.ResetToDefaults();
                Assert.IsTrue(GameSettingsManager.CursorManaAuraEnabled, "A aura nasce ligada.");
                GameSettingsManager.SetCursorManaAuraEnabled(false);
                Assert.IsFalse(GameSettingsManager.CursorManaAuraEnabled);
                GameSettingsManager.ResetToDefaults();
                Assert.IsTrue(GameSettingsManager.CursorManaAuraEnabled, "Reset volta a ligar a aura.");
            }
            finally
            {
                GameSettingsManager.SetCursorManaAuraEnabled(orig);
            }
        }

        [Test]
        public void Overlay_TickWithoutPlay_FollowsPreviewPosition_AndHidesWhenUnwanted()
        {
            var overlay = CelestialManaCursorOverlay.Ensure();
            Assert.IsNotNull(overlay);
            Assert.AreEqual(GameCursorTheme.OverlaySortingOrder, overlay.GetComponentInChildren<Canvas>(true).sortingOrder);

            CelestialManaCursorOverlay.PreviewForceVisible = true;
            CelestialManaCursorOverlay.PreviewPosition = new Vector2(400f, 300f);
            CelestialManaCursorOverlay.PreviewTime = 0.5f;
            overlay.Tick(0.016f, 0.5f);
            Assert.IsTrue(overlay.IsShown);
            var sword = overlay.transform.Find("Canvas/Sword") as RectTransform;
            if (sword == null)
            {
                foreach (var rt in overlay.GetComponentsInChildren<RectTransform>(true))
                    if (rt.name == "Sword") { sword = rt; break; }
            }
            Assert.IsNotNull(sword, "Quad da espada deveria existir.");
            Assert.AreEqual(400f, sword.position.x, 0.5f);
            Assert.AreEqual(300f, sword.position.y, 0.5f);

            CelestialManaCursorOverlay.PreviewForceVisible = false;
            CelestialManaCursorOverlay.PreviewPosition = new Vector2(400f, 300f);
            GameCursorTheme.SetSoftwareCursorDesired(false);
            Cursor.visible = false;
            overlay.Tick(0.016f, 0.6f);
            Assert.IsFalse(overlay.IsShown, "Sem pedido de cursor, o overlay some.");
        }

        [Test]
        public void PlaceOnGround_WithoutCollider_KeepsPointAndFacesUp()
        {
            var go = new GameObject("CursorGroundMarker");
            try
            {
                Vector3 near = new Vector3(4f, 2f, 7f);
                Vector3 n = VfxGroundAlign.PlaceOnGround(go.transform, near, Vector3.forward, 0.08f);
                Assert.AreEqual(Vector3.up, n);
                Assert.AreEqual(near + Vector3.up * 0.08f, go.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SettingsModal_ContainsCelestialManaAuraToggle()
        {
            string path = Path.Combine(Application.dataPath, "Scripts/Presentation/UI/SettingsModalPanel.cs");
            string src = File.ReadAllText(path);
            StringAssert.Contains("Aura de mana celestial", src);
            StringAssert.Contains("SetCursorManaAuraEnabled", src);
        }
    }
}
