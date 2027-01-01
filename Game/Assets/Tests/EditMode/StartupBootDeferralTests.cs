using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// EditMode regression suite covering startup boot deferral, lazy exclusive panel registration,
    /// lazy 3D/HUD initialization, login video deferral, and DX11 TRANSFORM_TEX shader safety.
    /// Pure ASCII only (zero Unicode emojis or icon glyphs).
    /// </summary>
    public sealed class StartupBootDeferralTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                var go = _spawned[i];
                if (go != null)
                    Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        private GameObject TrackNewGameObject(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetText(string relativeToAssets)
        {
            string fullPath = Path.Combine(ResolveGameAssetsRoot(), relativeToAssets.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Expected file not found: " + fullPath);
            return File.ReadAllText(fullPath);
        }

        private static string StripHlslComments(string source)
        {
            var chars = source.ToCharArray();
            int len = chars.Length;
            bool inLineComment = false;
            bool inBlockComment = false;
            for (int i = 0; i < len; i++)
            {
                if (inLineComment)
                {
                    if (chars[i] == '\n')
                        inLineComment = false;
                    else if (chars[i] != '\r')
                        chars[i] = ' ';
                    continue;
                }
                if (inBlockComment)
                {
                    if (chars[i] == '*' && i + 1 < len && chars[i + 1] == '/')
                    {
                        chars[i] = ' ';
                        chars[i + 1] = ' ';
                        i++;
                        inBlockComment = false;
                    }
                    else if (chars[i] != '\n' && chars[i] != '\r')
                    {
                        chars[i] = ' ';
                    }
                    continue;
                }
                if (chars[i] == '/' && i + 1 < len && chars[i + 1] == '/')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inLineComment = true;
                }
                else if (chars[i] == '/' && i + 1 < len && chars[i + 1] == '*')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inBlockComment = true;
                }
            }
            return new string(chars);
        }

        private static string ExtractMethodBody(string source, string marker)
        {
            int start = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "Method marker not found: " + marker);
            int openBrace = source.IndexOf('{', start);
            Assert.GreaterOrEqual(openBrace, 0, "Opening brace not found for: " + marker);
            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }
            Assert.Fail("Unbalanced braces in method: " + marker);
            return string.Empty;
        }

        // ------------------------------------------------------------------
        // Static source guards (safe headless and in Unity EditMode)
        // ------------------------------------------------------------------

        [Test]
        public void HangarJetTurbineShader_AllTransformTexFirstArgs_AreParenthesizedForDx11()
        {
            string raw = ReadAssetText("Resources/Shaders/VFX/VFX_HangarJetTurbineIdle.shader");
            string clean = StripHlslComments(raw);

            const string token = "TRANSFORM_TEX(";
            int searchIndex = 0;
            int callCount = 0;
            var violations = new List<string>();

            while (true)
            {
                int idx = clean.IndexOf(token, searchIndex, StringComparison.Ordinal);
                if (idx < 0) break;

                int argStart = idx + token.Length;
                int depth = 1;
                int commaIdx = -1;
                int closeIdx = -1;
                for (int i = argStart; i < clean.Length; i++)
                {
                    char c = clean[i];
                    if (c == '(') depth++;
                    else if (c == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            closeIdx = i;
                            break;
                        }
                    }
                    else if (c == ',' && depth == 1 && commaIdx < 0)
                    {
                        commaIdx = i;
                    }
                }

                Assert.Greater(closeIdx, argStart, "Unclosed TRANSFORM_TEX call at offset " + idx);
                Assert.Greater(commaIdx, argStart, "TRANSFORM_TEX call missing comma separator at offset " + idx);

                callCount++;
                string firstArg = clean.Substring(argStart, commaIdx - argStart).Trim();
                int argDepth = 0;
                for (int i = 0; i < firstArg.Length; i++)
                {
                    char c = firstArg[i];
                    if (c == '(') argDepth++;
                    else if (c == ')') argDepth--;
                    else if (argDepth == 0 && (c == '+' || c == '-' || c == '*' || c == '/'))
                    {
                        int lineNum = 1;
                        for (int k = 0; k < idx; k++)
                            if (clean[k] == '\n') lineNum++;
                        violations.Add("Line " + lineNum + ": unparenthesized operator '" + c + "' in TRANSFORM_TEX(" + firstArg + ", ...)");
                        break;
                    }
                }

                searchIndex = closeIdx + 1;
            }

            Assert.GreaterOrEqual(callCount, 11, "Expected all TRANSFORM_TEX calls in VFX_HangarJetTurbineIdle.shader to be inspected.");
            Assert.IsEmpty(violations, string.Join("\n", violations));
        }

        [Test]
        public void ExclusiveUISuiteController_AcceptsDeferHeavyBoot_GatesPreload_AndRegistersLazyPanels()
        {
            string src = ReadAssetText("Scripts/Presentation/UI/ExclusiveUISuiteController.cs");

            StringAssert.Contains("bool deferHeavyBoot = false", src);

            int preloadIdx = src.IndexOf("PreloadPartySyncImmediate", StringComparison.Ordinal);
            Assert.Greater(preloadIdx, 0, "Expected PreloadPartySyncImmediate call in ExclusiveUISuiteController.cs.");
            int guardStart = Math.Max(0, preloadIdx - 400);
            string preloadContext = src.Substring(guardStart, preloadIdx - guardStart);
            StringAssert.Contains("!deferHeavyBoot", preloadContext,
                "PreloadPartySyncImmediate must be gated behind !deferHeavyBoot.");

            string[] requiredLazyPanels =
            {
                "ExclusivePanelId.MountShowcase",
                "ExclusivePanelId.GlobalMarket",
                "ExclusivePanelId.BestiaryCodex",
                "ExclusivePanelId.DwarfMerchantAndBlacksmith",
                "ExclusivePanelId.TreasureChestLootModal"
            };

            foreach (string panelId in requiredLazyPanels)
            {
                string expected = "RegisterLazyPanel(" + panelId;
                StringAssert.Contains(expected, src,
                    "Expected ExclusiveUISuiteController.cs to lazily register " + panelId);
            }
        }

        [Test]
        public void GameBootstrapController_ComputesDeferHeavyBoot_PassesFlags_AndLogsBootTimings()
        {
            string src = ReadAssetText("Scripts/Presentation/GameBootstrapController.cs");

            StringAssert.Contains("bool deferHeavyBoot = Application.isPlaying && !resumingFromOtherScene;", src);
            StringAssert.Contains("ExclusiveUI.Initialize(this, deferHeavyBoot: deferHeavyBoot);", src);
            StringAssert.Contains("_spaceFlightWorld.Initialize(Session, _art, deferHeavyAssets: deferHeavyBoot);", src);

            string conquestBlock = SliceFrom(src, "_conquestHud.Initialize(", 900);
            StringAssert.Contains("deferBuild: deferHeavyBoot", conquestBlock,
                "_conquestHud.Initialize must receive deferBuild: deferHeavyBoot.");

            string spaceHudBlock = SliceFrom(src, "_spaceFlightHud.Initialize(", 600);
            StringAssert.Contains("deferBuild: deferHeavyBoot", spaceHudBlock,
                "_spaceFlightHud.Initialize must receive deferBuild: deferHeavyBoot.");

            StringAssert.Contains("[Boot]", src, "GameBootstrapController must log [Boot] phase timings.");
        }

        [Test]
        public void LoginAndMainMenuPanel_SkipsEagerBackgroundVideoWhenNotLoginOrMainMenu()
        {
            string src = ReadAssetText("Scripts/Presentation/UI/LoginAndMainMenuPanel.cs");
            string initBody = ExtractMethodBody(src, "public void Initialize(UIThemeAndPanelManager");

            StringAssert.Contains("ExclusivePanelId.Login", initBody);
            StringAssert.Contains("ExclusivePanelId.MainMenu", initBody);

            int callIdx = initBody.IndexOf("EnsureLoginBackgroundVideoPlayer();", StringComparison.Ordinal);
            Assert.Greater(callIdx, 0, "Expected guarded EnsureLoginBackgroundVideoPlayer() inside Initialize.");
            int prefixStart = Math.Max(0, callIdx - 260);
            string guardPrefix = initBody.Substring(prefixStart, callIdx - prefixStart);
            StringAssert.Contains("if (", guardPrefix,
                "EnsureLoginBackgroundVideoPlayer() must be conditionally skipped when Login/MainMenu is not active.");
        }

        private static string SliceFrom(string src, string marker, int maxLength)
        {
            int idx = src.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, "Marker not found: " + marker);
            int len = Math.Min(maxLength, src.Length - idx);
            return src.Substring(idx, len);
        }

        // ------------------------------------------------------------------
        // Runtime EditMode tests for lazy registration and deferred builds
        // ------------------------------------------------------------------

        [Test]
        public void UIThemeAndPanelManager_RegisterLazyPanel_BuildsOnce_PreventsDoubleInvoke_AndClearsOnRegister()
        {
            var go = TrackNewGameObject("LazyPanelManagerTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();

            int invokeCount = 0;
            theme.RegisterLazyPanel(ExclusivePanelId.GlobalMarket, () =>
            {
                invokeCount++;
                var el = new VisualElement();
                theme.RegisterPanel(ExclusivePanelId.GlobalMarket, el);
            });

            Assert.IsFalse(theme.HasPanel(ExclusivePanelId.GlobalMarket));
            Assert.AreEqual(0, invokeCount);

            theme.OpenExclusive(ExclusivePanelId.GlobalMarket);
            Assert.AreEqual(1, invokeCount);
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.GlobalMarket));
            Assert.AreEqual(ExclusivePanelId.GlobalMarket, theme.ActivePanel);

            theme.CloseAll();
            theme.OpenExclusive(ExclusivePanelId.GlobalMarket);
            Assert.AreEqual(1, invokeCount, "Lazy builder must not run a second time after registration.");

            // Registering a panel directly must clear any pending lazy builder.
            int clearedInvokeCount = 0;
            theme.RegisterLazyPanel(ExclusivePanelId.BestiaryCodex, () => clearedInvokeCount++);
            theme.RegisterPanel(ExclusivePanelId.BestiaryCodex, new VisualElement());
            theme.OpenExclusive(ExclusivePanelId.BestiaryCodex);
            Assert.AreEqual(0, clearedInvokeCount, "RegisterPanel must remove any pending lazy entry for that panel ID.");
        }

        [Test]
        public void CosmicWorld3DPlatformController_DeferBuild3D_KeepsBackendWithoutCreatingRoot()
        {
            var go = TrackNewGameObject("CosmicPlatformLazyTest");
            var ctrl = go.AddComponent<CosmicWorld3DPlatformController>();

            Assert.DoesNotThrow(() => ctrl.Initialize(null, null, deferBuild3D: true));
            Assert.IsNotNull(ctrl.Backend);
            Assert.IsNull(go.transform.Find("CosmicWorld3DPlatformRoot"),
                "deferBuild3D: true must not spawn CosmicWorld3DPlatformRoot during Initialize.");
            Assert.AreEqual(0, ctrl.LoadedPlanetModelCount);

            ctrl.BuildAllFourLayers3D();
            Assert.IsNotNull(go.transform.Find("CosmicWorld3DPlatformRoot"));
            Assert.Greater(ctrl.LoadedPlanetModelCount, 0);
        }

        [Test]
        public void GlobalMarketPanel_DeferBuild_SkipsRegistrationUntilEnsurePanelBuiltOrOpen()
        {
            var go = TrackNewGameObject("GlobalMarketLazyTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();
            var panel = go.AddComponent<GlobalMarketPanel>();

            panel.Initialize(theme, null, deferBuild: true);
            Assert.IsFalse(theme.HasPanel(ExclusivePanelId.GlobalMarket),
                "GlobalMarketPanel with deferBuild: true must not register during Initialize.");

            panel.EnsurePanelBuilt();
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.GlobalMarket),
                "EnsurePanelBuilt must register ExclusivePanelId.GlobalMarket.");

            // Second call must remain idempotent.
            Assert.DoesNotThrow(() => panel.EnsurePanelBuilt());
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.GlobalMarket));
        }

        [Test]
        public void MountShowcasePanel_DeferBuild_SkipsRegistrationUntilEnsurePanelBuilt()
        {
            var go = TrackNewGameObject("MountShowcaseLazyTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();
            var stage = go.AddComponent<MountShowcase3DStage>();
            var panel = go.AddComponent<MountShowcasePanel>();

            panel.Initialize(theme, stage, null, deferBuild: true);
            Assert.IsFalse(theme.HasPanel(ExclusivePanelId.MountShowcase),
                "MountShowcasePanel with deferBuild: true must not register during Initialize.");

            panel.EnsurePanelBuilt();
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.MountShowcase),
                "EnsurePanelBuilt must register ExclusivePanelId.MountShowcase.");

            Assert.DoesNotThrow(() => panel.EnsurePanelBuilt());
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.MountShowcase));
        }

        [Test]
        public void SpaceFlightHudOverlay_DeferBuild_StaysUnbuiltOnHideAndBuildsOnShow()
        {
            var go = TrackNewGameObject("SpaceFlightHudLazyTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();
            var hud = go.AddComponent<SpaceFlightHudOverlay>();

            hud.Initialize(
                session: null,
                flightCtrl: null,
                onReturnToMotherShip: null,
                onOpenShipMenu: null,
                onOpenSettings: null,
                uiTheme: theme,
                deferBuild: true);

            Assert.IsFalse(hud.IsBuilt, "SpaceFlightHudOverlay must remain unbuilt when deferBuild: true.");

            hud.SetVisible(false);
            Assert.IsFalse(hud.IsBuilt, "SetVisible(false) must not trigger lazy build.");

            Assert.DoesNotThrow(() => hud.SetVisible(true));
            Assert.IsTrue(hud.IsBuilt, "SetVisible(true) must build SpaceFlightHudOverlay cleanly.");
        }

        [Test]
        public void PlanetConquestHudOverlay_DeferBuild_StaysUnbuiltOnHideAndBuildsOnShow()
        {
            var go = TrackNewGameObject("PlanetConquestHudLazyTest");
            var hud = go.AddComponent<PlanetConquestHudOverlay>();

            hud.Initialize(
                session: null,
                mothershipProvider: null,
                onOpenBuildMode: null,
                onSummonMothership: null,
                onCancelMothershipHover: null,
                onCollectTributes: null,
                onUpgradeColony: null,
                onReturnToMotherShip: null,
                onLaunchConquestBattle: null,
                onDefendSiege: null,
                onCancelColonyUpgrade: null,
                deferBuild: true);

            Assert.IsNull(go.transform.Find("PlanetConquestHudDocument"),
                "PlanetConquestHudOverlay must not create its UIDocument host when deferBuild: true.");

            hud.SetVisible(false);
            Assert.IsNull(go.transform.Find("PlanetConquestHudDocument"),
                "SetVisible(false) must not trigger lazy build.");

            Assert.DoesNotThrow(() => hud.SetVisible(true));
            Assert.IsNotNull(go.transform.Find("PlanetConquestHudDocument"),
                "SetVisible(true) must build PlanetConquestHudOverlay cleanly.");
        }

        [Test]
        public void BestiaryCodexPanel_DeferBuild_RegistersOnlyOnEnsurePanelBuilt()
        {
            var go = TrackNewGameObject("BestiaryLazyTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();
            var panel = go.AddComponent<BestiaryCodexPanel>();

            panel.Initialize(theme, new BestiaryDiscoveryState(), deferBuild: true);
            Assert.IsFalse(theme.HasPanel(ExclusivePanelId.BestiaryCodex));

            panel.EnsurePanelBuilt();
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.BestiaryCodex));
            Assert.DoesNotThrow(() => panel.EnsurePanelBuilt());
        }

        [Test]
        public void DwarfMerchantAndBlacksmithModal_DeferBuild_RegistersOnlyOnEnsurePanelBuilt()
        {
            var go = TrackNewGameObject("DwarfModalLazyTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();
            var modal = go.AddComponent<DwarfMerchantAndBlacksmithModal>();

            modal.Initialize(theme, null, null, deferBuild: true);
            Assert.IsFalse(theme.HasPanel(ExclusivePanelId.DwarfMerchantAndBlacksmith));
            Assert.IsFalse(modal.IsOpen);
            Assert.IsFalse(modal.IsVisibleOrClosing);

            modal.EnsurePanelBuilt();
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.DwarfMerchantAndBlacksmith));
            Assert.DoesNotThrow(() => modal.EnsurePanelBuilt());
        }

        [Test]
        public void TreasureChestLootModalPanel_DeferBuild_RegistersOnlyOnEnsurePanelBuilt()
        {
            var go = TrackNewGameObject("ChestLootModalLazyTest");
            var theme = go.AddComponent<UIThemeAndPanelManager>();
            theme.EnsureInitialized();
            var modal = go.AddComponent<TreasureChestLootModalPanel>();

            modal.Initialize(theme, deferBuild: true);
            Assert.IsFalse(theme.HasPanel(ExclusivePanelId.TreasureChestLootModal));
            Assert.IsFalse(modal.IsOpen);
            Assert.IsFalse(modal.IsVisibleOrClosing);

            modal.EnsurePanelBuilt();
            Assert.IsTrue(theme.HasPanel(ExclusivePanelId.TreasureChestLootModal));
            Assert.DoesNotThrow(() => modal.EnsurePanelBuilt());
        }
    }
}
