using System;
using System.IO;
using System.Security.Cryptography;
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
            Assert.AreEqual(new Color(1f, 0.38f, 0.10f, 1f), GameCursorTheme.TintFor(CursorHoverKind.Attack));
            Assert.AreEqual(new Color(0.45f, 0.95f, 1f, 1f), GameCursorTheme.TintFor(CursorHoverKind.Interact));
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
            var loaded2 = GameCursorTheme.LoadAuraShader();
            Assert.IsTrue(GameCursorTheme.IsAuraShader(loaded2), "LoadAuraShader deve devolver UI/CelestialManaCursor.");
        }

        [Test]
        public void Overlay_BindsAuraMaterial_AndDoesNotFallBackToStaticRawImage()
        {
            var overlay = CelestialManaCursorOverlay.Ensure();
            Assert.IsNotNull(overlay);
            Assert.IsTrue(overlay.HasAuraMaterial, "O overlay não pode cair no RawImage estático sem o shader da aura.");
            Assert.IsNotNull(overlay.AuraMaterial);
            Assert.AreEqual(GameCursorTheme.AuraShaderName, overlay.AuraMaterial.shader.name);
            var sword = overlay.transform.Find("Canvas/Sword");
            Assert.IsNotNull(sword, "Quad da espada deveria existir.");
            var img = sword.GetComponent<UnityEngine.UI.RawImage>();
            Assert.IsNotNull(img);
            Assert.AreSame(overlay.AuraMaterial, img.material);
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
            Vector2 tipOverlay = overlay.TipScreenPosition();
            Assert.That(Vector2.Distance(tipOverlay, new Vector2(400f, 300f)), Is.LessThanOrEqualTo(2f),
                $"Ponta no Overlay ficou em {tipOverlay}, longe do mouse (400,300).");

            CelestialManaCursorOverlay.PreviewForceVisible = false;
            CelestialManaCursorOverlay.PreviewPosition = new Vector2(400f, 300f);
            GameCursorTheme.SetSoftwareCursorDesired(false);
            Cursor.visible = false;
            overlay.Tick(0.016f, 0.6f);
            Assert.IsFalse(overlay.IsShown, "Sem pedido de cursor, o overlay some.");
        }

        [Test]
        public void Overlay_TipStaysWithinTwoPixelsOfMouse_InOverlayAndScreenSpaceCamera()
        {
            var overlay = CelestialManaCursorOverlay.Ensure();
            Assert.IsTrue(overlay.HasAuraMaterial);
            CelestialManaCursorOverlay.PreviewForceVisible = true;
            var mouse = new Vector2(820f, 520f);
            CelestialManaCursorOverlay.PreviewPosition = mouse;
            CelestialManaCursorOverlay.PreviewTime = 0.4f;

            overlay.SetRenderCamera(null);
            overlay.Tick(0.016f, 0.4f);
            Vector2 tipOv = overlay.TipScreenPosition();
            Assert.That(Vector2.Distance(tipOv, mouse), Is.LessThanOrEqualTo(2f),
                $"Overlay: ponta {tipOv} vs mouse {mouse}.");

            var camGo = new GameObject("CursorTipCam", typeof(Camera));
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            try
            {
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 20f;
                cam.targetTexture = rt;
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                overlay.SetRenderCamera(cam);
                overlay.Tick(0.016f, 0.4f);
                Canvas.ForceUpdateCanvases();
                Vector2 tipCam = overlay.TipScreenPosition();
                Assert.That(Vector2.Distance(tipCam, mouse), Is.LessThanOrEqualTo(2f),
                    $"ScreenSpaceCamera: ponta {tipCam} vs mouse {mouse}.");
            }
            finally
            {
                overlay.SetRenderCamera(null);
                var cam = camGo != null ? camGo.GetComponent<Camera>() : null;
                if (cam != null) cam.targetTexture = null;
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
                if (camGo != null) UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void CaptureFrames_IfPresent_AreNotIdentical()
        {
            string dest = System.Environment.GetEnvironmentVariable("CURSOR_AURA_OUT");
            if (string.IsNullOrEmpty(dest))
                dest = "/workspace/games/PlanetExplorer_CONTEXTO/cursor_aura";
            string depois = Path.Combine(dest, "depois");
            string framesDir = Path.Combine(depois, "frames");
            if (!Directory.Exists(framesDir))
                Assert.Ignore("Captura da aura ainda não rodou nesta máquina.");

            foreach (string scene in new[] { "deserto", "caverna", "ui_hud" })
            {
                var hashes = new System.Collections.Generic.HashSet<string>();
                int found = 0;
                for (int i = 0; i < 12; i++)
                {
                    string path = Path.Combine(framesDir, scene + "_" + i.ToString("00") + ".png");
                    if (!File.Exists(path)) continue;
                    found++;
                    hashes.Add(HashFile(path));
                }
                if (found < 2) continue;
                Assert.Greater(hashes.Count, 1,
                    "Frames de " + scene + " saíram idênticos — a aura/tempo não entrou no quadro.");
            }

            string desert = Path.Combine(depois, "deserto.png");
            if (File.Exists(desert))
            {
                string dHash = HashFile(desert);
                foreach (string name in new[] { "hover_ataque.png", "hover_interagir.png", "rastro.png" })
                {
                    string path = Path.Combine(depois, name);
                    if (!File.Exists(path)) continue;
                    Assert.AreNotEqual(dHash, HashFile(path), name + " não pode ser idêntico ao deserto.");
                }
            }
        }

        private static string HashFile(string path)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            using (var fs = File.OpenRead(path))
                return System.BitConverter.ToString(md5.ComputeHash(fs));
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
                UnityEngine.Object.DestroyImmediate(go);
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

        [Test]
        public void MenuParticleMode_UsesExpandedPadding_AndKeepsTipPixelExact()
        {
            Assert.AreEqual(76f, GameCursorTheme.MenuAuraPadding, 0.001f);
            Assert.IsTrue(GameCursorTheme.IsMenuParticleMode(CursorVisualMode.UiHand));
            Assert.IsTrue(GameCursorTheme.IsMenuParticleMode(CursorVisualMode.UiHandGrab));
            Assert.IsFalse(GameCursorTheme.IsMenuParticleMode(CursorVisualMode.Combat));
            Assert.IsFalse(GameCursorTheme.IsMenuParticleMode(CursorVisualMode.Move));
            Assert.IsFalse(GameCursorTheme.IsMenuParticleMode(CursorVisualMode.Interact));

            Assert.AreEqual(GameCursorTheme.MenuAuraPadding, GameCursorTheme.PaddingForMode(CursorVisualMode.UiHand), 0.001f);
            Assert.AreEqual(GameCursorTheme.MenuAuraPadding, GameCursorTheme.PaddingForMode(CursorVisualMode.UiHandGrab), 0.001f);
            Assert.AreEqual(GameCursorTheme.AuraPadding, GameCursorTheme.PaddingForMode(CursorVisualMode.Combat), 0.001f);
            Assert.AreEqual(GameCursorTheme.AuraPadding, GameCursorTheme.PaddingForMode(CursorVisualMode.Move), 0.001f);
            Assert.AreEqual(GameCursorTheme.AuraPadding, GameCursorTheme.PaddingForMode(CursorVisualMode.Interact), 0.001f);

            float display = GameCursorTheme.HandDisplaySize;
            float pad = GameCursorTheme.MenuAuraPadding;
            float size = GameCursorTheme.OverlaySize(display, pad);
            Assert.AreEqual(display + pad * 2f, size, 0.001f);

            foreach (Vector2 tipUv in new[] { GameCursorTheme.HandTipUv, GameCursorTheme.HandGrabTipUv })
            {
                Vector2 pivot = GameCursorTheme.OverlayPivot(display, pad, tipUv);
                float tipX = pad + tipUv.x * display;
                float tipYFromTop = pad + tipUv.y * display;
                float left = 500f - pivot.x * size;
                float bottom = 300f - pivot.y * size;
                float tipScreenX = left + tipX;
                float tipScreenY = bottom + (size - tipYFromTop);
                Assert.AreEqual(500f, tipScreenX, 0.01f);
                Assert.AreEqual(300f, tipScreenY, 0.01f);
            }
        }

        [Test]
        public void AuraShader_UsesCleanRisingBlueParticles_WithoutJaggedBolts()
        {
            string path = Path.Combine(Application.dataPath, "Resources/Shaders/UI/UI_CelestialManaCursor.shader");
            Assert.IsTrue(File.Exists(path), "Shader procedural da aura ausente: " + path);
            string code = StripCStyleComments(File.ReadAllText(path));

            StringAssert.Contains("_MenuParticles", code);
            StringAssert.Contains("_ClickPulse", code);
            StringAssert.Contains("fmod", code);
            StringAssert.Contains("pow(max(saturate(tightG), 1e-4), 1.3)", code);
            StringAssert.Contains("saturate(_Aura)", code);

            StringAssert.DoesNotContain("_MenuElectric", code);
            StringAssert.DoesNotContain("_ClickSurge", code);
            StringAssert.DoesNotContain("SegDist", code);
            StringAssert.DoesNotContain("eCoronaA", code);
            StringAssert.DoesNotContain("eSheathSum", code);
            StringAssert.DoesNotContain("eCoreSum", code);

            int depth = 0;
            for (int i = 0; i < code.Length; i++)
            {
                char ch = code[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, "Chave '}' sem abertura correspondente no shader.");
                }
            }
            Assert.AreEqual(0, depth, "Chaves '{' e '}' desbalanceadas no shader.");
        }

        [Test]
        public void Overlay_MenuParticleMode_SetsShaderUniformsAndClickPulse()
        {
            var overlay = CelestialManaCursorOverlay.Ensure();
            Assert.IsNotNull(overlay);
            Assert.IsTrue(overlay.HasAuraMaterial, "Overlay precisa do shader da aura.");
            Assert.IsNotNull(overlay.AuraMaterial);

            try
            {
                CelestialManaCursorOverlay.PreviewForceVisible = true;
                CelestialManaCursorOverlay.PreviewVisualMode = CursorVisualMode.UiHand;
                CelestialManaCursorOverlay.PreviewClickPulse = 0.85f;
                CelestialManaCursorOverlay.PreviewPosition = new Vector2(640f, 360f);
                CelestialManaCursorOverlay.PreviewTime = 1.25f;

                overlay.Tick(0.016f, 1.25f);

                Assert.IsTrue(overlay.IsShown);
                Assert.AreEqual(1f, overlay.AuraMaterial.GetFloat("_MenuParticles"), 0.001f);
                Assert.AreEqual(0.85f, overlay.AuraMaterial.GetFloat("_ClickPulse"), 0.001f);

                Vector2 tip = overlay.TipScreenPosition();
                Assert.That(Vector2.Distance(tip, new Vector2(640f, 360f)), Is.LessThanOrEqualTo(2f),
                    $"Ponta em modo menu ficou em {tip}, longe de (640,360).");

                CelestialManaCursorOverlay.PreviewVisualMode = CursorVisualMode.Combat;
                CelestialManaCursorOverlay.PreviewTime = 1.27f;
                overlay.Tick(0.016f, 1.27f);

                Assert.AreEqual(0f, overlay.AuraMaterial.GetFloat("_MenuParticles"), 0.001f);
            }
            finally
            {
                CelestialManaCursorOverlay.PreviewVisualMode = null;
                CelestialManaCursorOverlay.PreviewClickPulse = -1f;
            }
        }

        [Test]
        public void Overlay_SortsAboveLoadingAndDreamOverlays()
        {
            string loadingPath = Path.Combine(Application.dataPath, "Scripts/Presentation/UI/MapTransitionLoadingController.cs");
            Assert.IsTrue(File.Exists(loadingPath), "Arquivo ausente: " + loadingPath);
            string loadingCode = StripCStyleComments(File.ReadAllText(loadingPath));

            var match = System.Text.RegularExpressions.Regex.Match(
                loadingCode,
                @"_globalCanvas\.sortingOrder\s*=\s*(\d+)\s*;");
            Assert.IsTrue(match.Success, "Atribuicao _globalCanvas.sortingOrder nao encontrada em MapTransitionLoadingController.cs.");
            int loadingSortingOrder = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

            Assert.AreEqual(31900, loadingSortingOrder,
                "MapTransitionLoadingController deve usar sortingOrder 31900 para manter o cursor celestial visivel.");
            Assert.Greater(GameCursorTheme.OverlaySortingOrder, loadingSortingOrder,
                "Cursor celestial precisa ficar acima do loading global.");

            Assert.AreEqual(31910, DreamSleepPreludeOverlay.OverlaySortingOrder,
                "DreamSleepPreludeOverlay deve usar sortingOrder 31910 para manter o cursor celestial visivel.");
            Assert.Greater(GameCursorTheme.OverlaySortingOrder, DreamSleepPreludeOverlay.OverlaySortingOrder,
                "Cursor celestial precisa ficar acima do preludio do Mundo dos Sonhos.");
            Assert.Greater(DreamSleepPreludeOverlay.OverlaySortingOrder, loadingSortingOrder,
                "Preludio do Mundo dos Sonhos precisa ficar acima do loading global.");
        }

        [Test]
        public void TabHoverAura_RemovesBleedingConcentricCircles()
        {
            string path = Path.Combine(Application.dataPath, "Scripts/Presentation/UI/SplitCharacterModalPanel.cs");
            Assert.IsTrue(File.Exists(path), "Arquivo ausente: " + path);
            string code = StripCStyleComments(File.ReadAllText(path));

            int sigIdx = code.IndexOf("private static void PaintTabHoverAura(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, "Metodo PaintTabHoverAura nao encontrado.");

            int openIdx = code.IndexOf('{', sigIdx);
            Assert.Greater(openIdx, sigIdx, "Abertura de bloco de PaintTabHoverAura nao encontrada.");

            int depth = 0;
            int closeIdx = -1;
            for (int i = openIdx; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        closeIdx = i;
                        break;
                    }
                }
            }
            Assert.Greater(closeIdx, openIdx, "Fechamento de bloco de PaintTabHoverAura nao encontrado.");

            string body = code.Substring(openIdx, closeIdx - openIdx + 1);
            StringAssert.DoesNotContain("p.Arc(", body,
                "PaintTabHoverAura nao deve desenhar circulos concentricos com p.Arc().");
        }

        private static string StripCStyleComments(string src)
        {
            var sb = new System.Text.StringBuilder(src.Length);
            bool inLine = false;
            bool inBlock = false;
            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';
                if (inLine)
                {
                    if (c == '\n')
                    {
                        inLine = false;
                        sb.Append(c);
                    }
                    continue;
                }
                if (inBlock)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlock = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append(c);
                    }
                    continue;
                }
                if (c == '/' && next == '/')
                {
                    inLine = true;
                    i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    inBlock = true;
                    i++;
                    continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
