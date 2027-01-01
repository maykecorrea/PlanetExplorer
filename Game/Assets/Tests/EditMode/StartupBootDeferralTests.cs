using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.World;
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

        // ------------------------------------------------------------------
        // Minimap cartography caching, WorldGrid3D chunk keys, and HUD deferral
        // ------------------------------------------------------------------

        private static bool SampleMixedWalkable(int x, int y)
        {
            if (x < 2 || x > 29 || y < 2 || y > 29)
                return false;
            // Interior wall with a gap to exercise bevels and concave corners.
            if (x == 14 && y >= 4 && y <= 24 && (y < 12 || y > 15))
                return false;
            // Small blocked pillar near the northeast quadrant.
            if (x >= 22 && x <= 24 && y >= 6 && y <= 8)
                return false;
            // Diagonal rock notch in the southwest quadrant.
            if (x >= 5 && x <= 8 && y >= 21 && y <= 24 && (x + y >= 28))
                return false;
            return true;
        }

        private static int SampleMixedElevation(int x, int y)
        {
            if (x >= 18 && x <= 21 && y >= 14 && y <= 18) return 6;
            if (x >= 17 && x <= 22 && y >= 13 && y <= 19) return 5;
            if (x >= 7 && x <= 11 && y >= 6 && y <= 10) return 4;
            if (x >= 6 && x <= 12 && y >= 5 && y <= 11) return 3;
            if (x >= 16 && x <= 27 && y >= 20 && y <= 26) return 2;
            if (x >= 3 && x <= 5 && y >= 3 && y <= 5) return 0;
            return 1;
        }

        [Test]
        public void KharDunMapCartography_BakeRows_CachesNavQueriesAndMatchesSlicedBitForBit()
        {
            const int size = 32;
            const int pad = 4;
            const int ppc = 6;
            int w = (size + 2 * pad) * ppc;
            int h = (size + 2 * pad) * ppc;

            int fullWalkCalls = 0;
            int fullElevCalls = 0;
            var navFull = new WalkGridNavGraph(
                size,
                size,
                3.2f,
                0.45f,
                (x, y) =>
                {
                    fullWalkCalls++;
                    return SampleMixedWalkable(x, y);
                },
                (x, y) =>
                {
                    fullElevCalls++;
                    return SampleMixedElevation(x, y);
                });

            int slicedWalkCalls = 0;
            int slicedElevCalls = 0;
            var navSliced = new WalkGridNavGraph(
                size,
                size,
                3.2f,
                0.45f,
                (x, y) =>
                {
                    slicedWalkCalls++;
                    return SampleMixedWalkable(x, y);
                },
                (x, y) =>
                {
                    slicedElevCalls++;
                    return SampleMixedElevation(x, y);
                });

            var full = new Color32[w * h];
            var sliced = new Color32[w * h];

            KharDunMapCartography.BakeRows(full, navFull, false, pad: pad, ppc: ppc, 0, h);
            for (int y = 0; y < h; y += 4)
                KharDunMapCartography.BakeRows(sliced, navSliced, false, pad: pad, ppc: ppc, y, y + 4);

            Assert.AreEqual(full.Length, sliced.Length, "Full and sliced buffers must have identical length.");
            for (int i = 0; i < full.Length; i++)
            {
                Color32 a = full[i];
                Color32 b = sliced[i];
                if (a.r != b.r || a.g != b.g || a.b != b.b || a.a != b.a)
                {
                    int px = i % w;
                    int py = i / w;
                    Assert.Fail(
                        $"First pixel mismatch at index {i} ({px},{py}): " +
                        $"full=({a.r},{a.g},{a.b},{a.a}) sliced=({b.r},{b.g},{b.b},{b.a}).");
                }
            }

            Assert.Greater(fullWalkCalls, 0, "Expected full BakeRows to query walkable delegate.");
            Assert.Greater(fullElevCalls, 0, "Expected full BakeRows to query elevation delegate.");
            Assert.LessOrEqual(fullWalkCalls, size * size,
                "Full BakeRows must cache walkable queries (at most one call per cell).");
            Assert.LessOrEqual(fullElevCalls, size * size,
                "Full BakeRows must cache elevation queries (at most one call per cell).");
        }

        [Test]
        public void KharDunMapCartography_BuildOrganicRelief_CachesWalkQueries()
        {
            const int size = 32;
            const int pad = 4;
            int walkCalls = 0;
            var nav = new WalkGridNavGraph(
                size,
                size,
                3.2f,
                0.45f,
                (x, y) =>
                {
                    walkCalls++;
                    return SampleMixedWalkable(x, y);
                },
                SampleMixedElevation);

            Texture2D reliefTex = null;
            Texture2D shadowTex = null;
            try
            {
                KharDunMapCartography.BuildOrganicRelief(
                    nav,
                    pad: pad,
                    KharDunMapThemeCatalog.Get(KharDunMapBiomeId.KharDunCratera),
                    out reliefTex,
                    out shadowTex);

                Assert.IsNotNull(reliefTex, "BuildOrganicRelief must produce reliefTex.");
                Assert.IsNotNull(shadowTex, "BuildOrganicRelief must produce shadowTex.");
                Assert.Greater(walkCalls, 0, "Expected BuildOrganicRelief to query walkable delegate.");
                Assert.LessOrEqual(walkCalls, size * size,
                    "BuildOrganicRelief must cache walkable queries (at most one call per cell).");
            }
            finally
            {
                if (reliefTex != null) Object.DestroyImmediate(reliefTex);
                if (shadowTex != null) Object.DestroyImmediate(shadowTex);
            }
        }

        [Test]
        public void WorldGrid3D_PackedChunkKey_ExportImportRoundTrip()
        {
            const int seed = 12345;
            const int negTx = -17;
            const int negTz = -33;
            const int posTx = 17;
            const int posTz = 33;

            var grid = new WorldGrid3D(seed: seed, biome: PlanetBiome.Temperate);

            var negPrep = grid.GetTile(negTx, negTz);
            negPrep.Ground = GroundType.Grass;
            negPrep.Structure = null;
            negPrep.Height = 3;
            grid.MarkDirty(negTx, negTz, true);

            var posPrep = grid.GetTile(posTx, posTz);
            posPrep.Ground = GroundType.Stone;
            posPrep.Structure = null;
            posPrep.Height = 4;
            grid.MarkDirty(posTx, posTz, true);

            Assert.IsTrue(grid.PlaceStructure("neg_test_beacon", negTx, negTz, 1, 1, solid: true));
            Assert.IsTrue(grid.PlaceStructure("pos_test_beacon", posTx, posTz, 1, 1, solid: true));

            TerrainCell3D negPeek = grid.PeekTile(negTx, negTz);
            TerrainCell3D negGet = grid.GetTile(negTx, negTz);
            Assert.AreEqual(negGet.Ground, negPeek.Ground);
            Assert.AreEqual(negGet.Height, negPeek.Height);
            Assert.AreEqual(negGet.Structure.BuildingId, negPeek.Structure.BuildingId);
            Assert.AreEqual(negGet.Structure.Solid, negPeek.Structure.Solid);

            TerrainCell3D posPeek = grid.PeekTile(posTx, posTz);
            TerrainCell3D posGet = grid.GetTile(posTx, posTz);
            Assert.AreEqual(posGet.Ground, posPeek.Ground);
            Assert.AreEqual(posGet.Height, posPeek.Height);
            Assert.AreEqual(posGet.Structure.BuildingId, posPeek.Structure.BuildingId);
            Assert.AreEqual(posGet.Structure.Solid, posPeek.Structure.Solid);

            WorldMath.TileToChunk(negTx, negTz, out int negCx, out int negCz, out _, out _);
            WorldMath.TileToChunk(posTx, posTz, out int posCx, out int posCz, out _, out _);
            string negKey = negCx + "," + negCz;
            string posKey = posCx + "," + posCz;

            Dictionary<string, TerrainCell3D[]> exported = grid.ExportModifiedChunks();
            Assert.IsTrue(exported.ContainsKey(negKey), "Expected negative chunk key " + negKey);
            Assert.IsTrue(exported.ContainsKey(posKey), "Expected positive chunk key " + posKey);
            Assert.Less(negCx, 0);
            Assert.Less(negCz, 0);
            Assert.Greater(posCx, 0);
            Assert.Greater(posCz, 0);

            int validChunkCount = exported.Count;
            var malformedChunk = new TerrainCell3D[WorldMath.ChunkSize * WorldMath.ChunkSize];
            for (int i = 0; i < malformedChunk.Length; i++)
                malformedChunk[i] = new TerrainCell3D();
            exported["bad"] = malformedChunk;

            var restored = new WorldGrid3D(seed: seed, biome: PlanetBiome.Temperate);
            Assert.DoesNotThrow(() => restored.ImportModifiedChunks(exported));
            Assert.AreEqual(validChunkCount, restored.ModifiedChunkCount,
                "Malformed chunk keys such as 'bad' must be ignored during ImportModifiedChunks.");

            TerrainCell3D restoredNegPeek = restored.PeekTile(negTx, negTz);
            Assert.AreEqual(GroundType.Grass, restoredNegPeek.Ground);
            Assert.AreEqual(3, restoredNegPeek.Height);
            Assert.IsNotNull(restoredNegPeek.Structure);
            Assert.AreEqual("neg_test_beacon", restoredNegPeek.Structure.BuildingId);
            Assert.AreEqual(StructureKind.Anchor, restoredNegPeek.Structure.Kind);
            Assert.IsTrue(restoredNegPeek.Structure.Solid);

            TerrainCell3D restoredPosPeek = restored.PeekTile(posTx, posTz);
            Assert.AreEqual(GroundType.Stone, restoredPosPeek.Ground);
            Assert.AreEqual(4, restoredPosPeek.Height);
            Assert.IsNotNull(restoredPosPeek.Structure);
            Assert.AreEqual("pos_test_beacon", restoredPosPeek.Structure.BuildingId);
            Assert.AreEqual(StructureKind.Anchor, restoredPosPeek.Structure.Kind);
            Assert.IsTrue(restoredPosPeek.Structure.Solid);

            TerrainCell3D restoredNegGet = restored.GetTile(negTx, negTz);
            TerrainCell3D restoredPosGet = restored.GetTile(posTx, posTz);
            Assert.AreEqual("neg_test_beacon", restoredNegGet.Structure?.BuildingId);
            Assert.AreEqual("pos_test_beacon", restoredPosGet.Structure?.BuildingId);
        }

        [Test]
        public void GameHUDController_DeferredInitialize_SkipsCanvasUntilVisible()
        {
            var go = new GameObject("GameHudDeferredTest");
            GameHUDController hud = null;
            try
            {
                hud = go.AddComponent<GameHUDController>();
                hud.Initialize(null, deferBuild: true);

                Assert.IsNull(hud.HudCanvasRoot, "Deferred GameHUDController must not build HudCanvasRoot.");
                Assert.IsFalse(hud.IsGameplayHudVisible, "Deferred GameHUDController must report hidden.");
                Assert.IsNull(hud.UnifiedMinimap, "Deferred GameHUDController must not build UnifiedMinimap.");

                Assert.DoesNotThrow(() => hud.SetGameplayHudVisible(false));
                Assert.DoesNotThrow(() => hud.RefreshAll());
                Assert.IsNull(hud.HudCanvasRoot, "SetGameplayHudVisible(false) and RefreshAll() must stay no-ops.");

                Assert.DoesNotThrow(() => hud.SetGameplayHudVisible(true));
                Assert.IsNotNull(hud.HudCanvasRoot, "SetGameplayHudVisible(true) must build HudCanvasRoot.");
                Assert.IsTrue(hud.IsGameplayHudVisible, "SetGameplayHudVisible(true) must show gameplay HUD.");
                Assert.IsNotNull(hud.UnifiedMinimap, "SetGameplayHudVisible(true) must build UnifiedMinimap.");
            }
            finally
            {
                if (hud != null && hud.HudCanvasRoot != null)
                    Object.DestroyImmediate(hud.HudCanvasRoot.gameObject);
                if (go != null)
                    Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CosmicCombatHudOverlay_DeferredInitialize_SkipsUIDocumentUntilVisible()
        {
            var go = new GameObject("CosmicCombatHudDeferredTest");
            try
            {
                var overlay = go.AddComponent<CosmicCombatHudOverlay>();
                overlay.Initialize(null, null, null, deferBuild: true);

                Assert.IsNull(go.GetComponent<UIDocument>(),
                    "Deferred CosmicCombatHudOverlay must not attach UIDocument during Initialize.");

                Assert.DoesNotThrow(() => overlay.SetVisible(false));
                Assert.IsNull(go.GetComponent<UIDocument>(),
                    "SetVisible(false) must not attach UIDocument while deferred.");

                Assert.DoesNotThrow(() => overlay.SetVisible(true));
                Assert.IsNotNull(go.GetComponent<UIDocument>(),
                    "SetVisible(true) must attach UIDocument and build CosmicCombatHudOverlay.");
            }
            finally
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }
        }
    }
}
