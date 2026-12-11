using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trilho direito do HUD de Khar-Dûn: minimapa (topo-direita, N alterna), feed de loot « / »,
    /// dock de itens » / « (canto inferior-direito). Antes nenhum minimapa/dock existia nessas cenas.
    /// </summary>
    public sealed class HudRightRailTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            HudSafeArea.ResetForTests();
            KharDunHudMinimap.ClearFogMemoryForTests();
            PlayerPrefs.DeleteKey(HudSideItemsDock.PrefKeyCollapsed);
        }

        private Transform NewCanvas()
        {
            var go = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _spawned.Add(go);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            return go.transform;
        }

        [Test]
        public void Rail_PaddingScaleAndSizedToContent()
        {
            Assert.AreEqual(8f, HudRightRailStyle.PadS);
            Assert.AreEqual(12f, HudRightRailStyle.PadM);
            Assert.AreEqual(16f, HudRightRailStyle.PadL);
            Assert.AreEqual(16f, HudRightRailStyle.RightMargin);
            Assert.AreEqual(8f + 232f + 8f, HudRightRailStyle.MinimapWidth, "Minimapa +10% mais largo na lateral (224 -> 248).");
            Assert.AreEqual(8f, HudRightRailStyle.MinimapTop, "Minimapa colado no topo da página (sem vão morto de 68 px).");
            Assert.AreEqual(320f, HudRightRailStyle.MinimapTop + HudRightRailStyle.MinimapHeight, "Base do minimapa mantida em 320 px acima do Loot.");
            Assert.AreEqual(8f + 58f + 8f, HudRightRailStyle.DockWidth, "Dock do tamanho de um slot + 8/8.");
            Assert.LessOrEqual(HudRightRailStyle.DockHeight, 360f);
        }

        [TestCase(1920f, 1080f, 0f)]
        [TestCase(1366f, 768f, 0f)]
        [TestCase(1920f, 1080f, 560f)]
        public void Rail_BlocksNeverOverlap_AndMinimapReachesTopOfPage(float w, float h, float inset)
        {
            LootFeedLayout.LogicalSize(w, h, out float lw, out float lh, out _);
            var mini = HudRightRailStyle.MinimapRect(lw, inset);
            var loot = HudRightRailStyle.LootRect(lw, inset, LootFeedLayout.RowsThatFit(lh, LootFeedLayout.Top, LootFeedLayout.DefaultBottomReserve));
            var dock = HudRightRailStyle.DockRect(lw, lh, inset);
            Assert.AreEqual(HudRightRailStyle.PadS, mini.Top, 0.01f, "minimapa encostado no topo da página");
            Assert.IsFalse(mini.Overlaps(loot), "minimapa × loot");
            Assert.IsFalse(loot.Overlaps(dock), "loot × dock");
            Assert.IsFalse(mini.Overlaps(dock), "minimapa × dock");
            Assert.GreaterOrEqual(dock.Top - loot.Bottom, 16f, "folga entre loot e dock");
            Assert.LessOrEqual(dock.Bottom, lh, "dock dentro da tela");
            Assert.Greater(mini.Left, inset > 0f ? 900f : lw * 0.6f, "minimapa na direita, longe do cartão/party à esquerda");
        }

        [Test]
        public void Minimap_CycleOrder_CornerExpandedHiddenCorner()
        {
            Assert.AreEqual(KharDunMinimapMode.Expanded, KharDunHudMinimap.NextMode(KharDunMinimapMode.Corner));
            Assert.AreEqual(KharDunMinimapMode.Hidden, KharDunHudMinimap.NextMode(KharDunMinimapMode.Expanded));
            Assert.AreEqual(KharDunMinimapMode.Corner, KharDunHudMinimap.NextMode(KharDunMinimapMode.Hidden));
        }

        private sealed class FakeSource : IKharDunMinimapSource
        {
            public WalkGridNavGraph Nav { get; set; }
            public string ZoneTitle => "Cratera da Nave";
            public bool IsCave => false;
            public Transform Hero { get; set; }
            public Transform Partner => null;
            public float CameraYawDegrees => 0f;
            public readonly List<KharDunHudMinimap.Marker> Markers = new List<KharDunHudMinimap.Marker>();
            public void CollectMarkers(List<KharDunHudMinimap.Marker> into) => into.AddRange(Markers);
        }

        private static WalkGridNavGraph Room(int w, int h, float tile)
        {
            // borda de 2 células não-andáveis, interior andável; degrau no meio
            return new WalkGridNavGraph(w, h, tile, 0.45f,
                (x, y) => x >= 2 && y >= 2 && x < w - 2 && y < h - 2,
                (x, y) => x > w / 2 ? 2 : 0);
        }

        [Test]
        public void Minimap_BuildsVisibleTopRight_ByDefault_AndNCycles()
        {
            var canvas = NewCanvas();
            var hero = new GameObject("Hero"); _spawned.Add(hero);
            var nav = Room(40, 30, 3.2f);
            hero.transform.position = new Vector3(nav.CellCenterX(10), 0f, nav.CellCenterZ(10));
            var src = new FakeSource { Nav = nav, Hero = hero.transform };
            src.Markers.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Enemy, WorldX = hero.transform.position.x + 6f, WorldZ = hero.transform.position.z });
            var mm = KharDunHudMinimap.Build(canvas, null, src);
            Assert.IsNotNull(mm);
            Assert.AreEqual(KharDunMinimapMode.Corner, mm.Mode, "visível por padrão");
            Assert.IsTrue(mm.IsVisible);
            var rt = mm.Root;
            Assert.AreEqual(new Vector2(1f, 1f), rt.anchorMin, "ancorado no topo-direita");
            Assert.AreEqual(-HudRightRailStyle.MinimapTop, rt.anchoredPosition.y, 0.01f);
            Assert.AreEqual(-HudRightRailStyle.RightMargin, rt.anchoredPosition.x, 0.01f);
            Assert.IsNotNull(mm.BaseTexture);
            Assert.Greater(mm.RevealedFraction, 0f, "névoa revelada ao redor do herói");
            Assert.Less(mm.RevealedFraction, 0.6f, "o resto do mapa segue na névoa");

            mm.CycleMode();
            Assert.AreEqual(KharDunMinimapMode.Expanded, mm.Mode);
            Assert.IsTrue(mm.IsVisible);
            Assert.AreEqual(new Vector2(0.5f, 0.5f), mm.Root.anchorMin, "mapa inteiro no centro");
            mm.CycleMode();
            Assert.IsFalse(mm.IsVisible, "terceiro estado: oculto");
            mm.CycleMode();
            Assert.IsTrue(mm.IsVisible);
            Assert.AreEqual(KharDunMinimapMode.Corner, mm.Mode);

            try
            {
                HudSafeArea.SetRightInset(300f);
                Assert.IsFalse(mm.IsVisible, "com o inventário aberto o minimapa cede o canto (não cobre o modal do baú)");
                HudSafeArea.SetRightInset(0f);
                Assert.IsTrue(mm.IsVisible, "volta ao fechar o inventário");
                Assert.AreEqual(-HudRightRailStyle.RightMargin, mm.Root.anchoredPosition.x, 0.01f);
            }
            finally { HudSafeArea.SetRightInset(0f); }
        }

        [Test]
        public void Minimap_BakeRows_InChunks_MatchesFullBake()
        {
            var nav = Room(20, 16, 1.6f);
            int pad = 2, ppc = 8;
            var full = KharDunHudMinimap.BakeBase(nav, cave: true, pad, ppc);
            int h = (nav.Height + 2 * pad) * ppc;
            var sliced = new Color32[full.Length];
            for (int y = 0; y < h; y += 5) KharDunHudMinimap.BakeRows(sliced, nav, true, pad, ppc, y, y + 5);
            for (int i = 0; i < full.Length; i++)
                if (!full[i].Equals(sliced[i])) Assert.Fail($"pixel {i} difere no bake fatiado");
        }

        [Test]
        public void Minimap_Bake_FloorEdgesAreNeonAndVoidIsDark()
        {
            var nav = Room(20, 16, 1.6f);
            int pad = 2, ppc = 8;
            var px = KharDunHudMinimap.BakeBase(nav, cave: true, pad, ppc);
            int w = (nav.Width + 2 * pad) * ppc;
            Color32 Pick(int gx, int gy, float fx, float fy)
            {
                int cyTex = (nav.Height - 1 - gy) + pad;
                int x = (gx + pad) * ppc + Mathf.Clamp(Mathf.FloorToInt(fx * ppc), 0, ppc - 1);
                int y = cyTex * ppc + Mathf.Clamp(Mathf.FloorToInt(fy * ppc), 0, ppc - 1);
                return px[y * w + x];
            }
            Color32 voidC = Pick(0, 0, 0.5f, 0.5f);
            Color32 floor = Pick(6, 8, 0.5f, 0.5f);
            Color32 edge = Pick(2, 8, 0.02f, 0.5f); // lado oeste da 1ª célula andável
            Assert.Less(voidC.r + voidC.g + voidC.b, 60, "fora do mapa: quase preto azulado");
            Assert.Greater(floor.g + floor.b, voidC.g + voidC.b + 20, "piso mais claro que o vazio");
            Assert.Greater(edge.b, 180, "borda do piso em neon ciano");
            Assert.Greater(edge.g, 160);
        }

        [Test]
        public void Minimap_Bake_GentleWalkableElevation_DoesNotDrawPhantomSquareOutline()
        {
            // Corredor andável com variação suave de 1 degrau (<= MaxStepDelta) no meio + queda real de penhasco (delta = 4) à direita
            var nav = new WalkGridNavGraph(24, 16, 3.2f, 0.45f,
                (x, y) => x >= 2 && x <= 21 && y >= 2 && y <= 13,
                (x, y) =>
                {
                    if (x >= 16 && x <= 19 && y >= 5 && y <= 9) return 5; // penhasco/platô real (delta > MaxStepDelta)
                    if (x >= 7 && x <= 11 && y >= 5 && y <= 9) return 2;  // rampa suave no chão (sem parede/objeto 3D)
                    return 1;
                });
            int pad = 2, ppc = 8;
            var px = KharDunHudMinimap.BakeBase(nav, cave: false, pad, ppc);
            int w = (nav.Width + 2 * pad) * ppc;
            Color32 Pick(int gx, int gy, float fx, float fy)
            {
                int cyTex = (nav.Height - 1 - gy) + pad;
                int x = (gx + pad) * ppc + Mathf.Clamp(Mathf.FloorToInt(fx * ppc), 0, ppc - 1);
                int y = cyTex * ppc + Mathf.Clamp(Mathf.FloorToInt(fy * ppc), 0, ppc - 1);
                return px[y * w + x];
            }

            // Na borda do "retângulo suave" (gx=7 vs gx=6, elev 2 vs 1): NÃO deve haver linha clara de contorno fantasma!
            Color32 gentleBorder = Pick(7, 7, 0.05f, 0.5f);
            Color32 gentleInside = Pick(7, 7, 0.50f, 0.5f);
            Assert.Less(Mathf.Abs(gentleBorder.b - gentleInside.b), 28,
                "Desnível suave de terreno sem elemento 3D não deve desenhar contorno quadrado fantasma no minimapa.");

            // Na borda do penhasco real (gx=16 vs gx=15, elev 5 vs 1, > MaxStepDelta): DEVE manter borda neon ciano!
            Color32 cliffBorder = Pick(16, 7, 0.05f, 0.5f);
            Assert.Greater(cliffBorder.b, 180, "Penhasco/muralha real (> MaxStepDelta) continua delimitado em neon ciano.");

            // E o bake fatiado por linhas continua idêntico ao bake completo
            int h = (nav.Height + 2 * pad) * ppc;
            var sliced = new Color32[px.Length];
            for (int y = 0; y < h; y += 5) KharDunHudMinimap.BakeRows(sliced, nav, false, pad, ppc, y, y + 5);
            for (int i = 0; i < px.Length; i++)
                if (!px[i].Equals(sliced[i])) Assert.Fail($"pixel {i} divergiu entre BakeBase e BakeRows fatiado");
        }

        [Test]
        public void Minimap_RevealAround_IsRadial()
        {
            int texW = 30, texH = 20, pad = 2, navH = 16;
            var cells = new float[texW * texH];
            Assert.IsTrue(KharDunHudMinimap.RevealAround(cells, texW, texH, pad, 8, 8, navH, 4f));
            int cx = 8 + pad, cy = (navH - 1 - 8) + pad;
            Assert.Greater(cells[cy * texW + cx], 0.9f, "centro revelado");
            Assert.AreEqual(0f, cells[cy * texW + Mathf.Min(texW - 1, cx + 9)], 0.001f, "longe continua na névoa");
            Assert.IsFalse(KharDunHudMinimap.RevealAround(cells, texW, texH, pad, 8, 8, navH, 4f), "mesma célula não suja de novo");
        }

        [Test]
        public void Dock_ShowsConsumablesWithCountsAndKeycaps_AndCollapses()
        {
            PlayerPrefs.DeleteKey(HudSideItemsDock.PrefKeyCollapsed);
            var canvas = NewCanvas();
            var session = new GameSession(4242);
            session.Inventory.AddItem("pot_heal", 3);
            session.Inventory.AddItem("pot_mana", 2);
            var dock = HudSideItemsDock.Build(canvas, null, session);
            Assert.IsNotNull(dock);
            Assert.AreEqual("pot_heal", dock.ItemAt(0), "Poção de Vida no R");
            Assert.AreEqual("pot_mana", dock.ItemAt(1));
            Assert.AreEqual(HudConsumableQuickBar.CountOf(session, "pot_heal").ToString(), dock.CountTextAt(0));
            Assert.IsNotEmpty(dock.KeycapAt(0));
            Assert.AreEqual("T", dock.KeycapAt(1));
            Assert.AreEqual("G", dock.KeycapAt(2));
            Assert.AreEqual("V", dock.KeycapAt(3));

            var rt = dock.Root;
            Assert.AreEqual(new Vector2(1f, 0f), rt.anchorMin, "canto inferior-direito");
            Assert.AreEqual(HudRightRailStyle.DockWidth + HudRightRailStyle.DockTabWidth, rt.sizeDelta.x, 0.01f);
            Assert.AreEqual(HudRightRailStyle.DockHeight, rt.sizeDelta.y, 0.01f);
            Assert.IsFalse(dock.IsCollapsed);
            Assert.AreEqual("»", dock.TabGlyph);

            dock.SetCollapsed(true, instant: true);
            Assert.IsTrue(dock.IsCollapsed);
            Assert.AreEqual("«", dock.TabGlyph);
            Assert.Greater(dock.Panel.anchoredPosition.x, HudRightRailStyle.DockWidth, "painel saiu pela borda");
            dock.SetCollapsed(false, instant: true);
            Assert.AreEqual(0f, dock.Panel.anchoredPosition.x, 0.01f);
            try
            {
                Assert.IsTrue(dock.IsShown);
                HudSafeArea.SetRightInset(584f);
                Assert.IsFalse(dock.IsShown, "inventário aberto: dock some (não pisa na skill bar), teclas seguem");
                HudSafeArea.SetRightInset(0f);
                Assert.IsTrue(dock.IsShown);
            }
            finally { HudSafeArea.SetRightInset(0f); }
        }

        [Test]
        public void LootFeed_TabCollapsesAndCountsUnseen()
        {
            PlayerPrefs.DeleteKey(LootFeedOverlay.PrefKeyCollapsed);
            var ov = LootFeedOverlay.Ensure();
            _spawned.Add(ov.gameObject);
            LootFeedOverlay.ResetForTests();
            ov.SetCollapsed(false);
            Assert.AreEqual("»", ov.TabText);
            ov.SetCollapsed(true);
            Assert.AreEqual("«", ov.TabText, "recolhido mostra « na direita");
            LootFeedOverlay.Present(new List<LootFeedEntry> { LootFeedFactory.Experience(10), LootFeedFactory.Sovereigns(5) });
            Assert.AreEqual(2, ov.UnseenCount);
            ov.SetCollapsed(false);
            Assert.AreEqual(0, ov.UnseenCount);
            PlayerPrefs.DeleteKey(LootFeedOverlay.PrefKeyCollapsed);
        }

        [Test]
        public void CenarioB_CrystalClusterCorners_KeepAllFourPillarsUnobstructed()
        {
            var grid = PlanetDiscover.Core.Story.KharDunCenarioBGridData.Build();
            int checkedPillars = 0;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s.Category != PlanetDiscover.Core.Story.KharDunCenarioBSocketCategory.PuzzlePillar) continue;
                Assert.IsTrue(
                    KharDunSceneRuntimeController.TryResolveCenarioBCrystalCornerPosition(s.Name, out Vector3 cornerPos, out _),
                    $"Falta posição de cantinho para o cristal próximo de {s.Name}");
                Vector2 pillarXZ = new Vector2(
                    PlanetDiscover.Core.Story.KharDunCenarioBGridData.GridToWorldX(s.GridX),
                    PlanetDiscover.Core.Story.KharDunCenarioBGridData.GridToWorldZ(s.GridY));
                float dist = Vector2.Distance(pillarXZ, new Vector2(cornerPos.x, cornerPos.z));
                Assert.GreaterOrEqual(dist, 4.2f, $"Cristal de {s.Name} precisa ficar no cantinho longe do pilar (dist={dist:F2}m).");
                checkedPillars++;
            }
            Assert.AreEqual(4, checkedPillars);
        }

        [Test]
        public void ValeriusKorr_EquipValeriusLavaBlade_AttachesControllerIdempotently()
        {
            var go = new GameObject("Preview_Korr_Partner_B");
            _spawned.Add(go);
            var w1 = ValeriusKnightIntroDirector.EquipValeriusLavaBlade(go.transform);
            var w2 = ValeriusKnightIntroDirector.EquipValeriusLavaBlade(go.transform);
            Assert.IsNotNull(w1);
            Assert.AreSame(w1, w2);
        }

        [Test]
        public void Minimap_BeamToShipButton_SitsBesideMinimap_HasStarTrekIcon_AndTriggersShipTeleport()
        {
            var canvas = NewCanvas();
            var hero = new GameObject("Hero"); _spawned.Add(hero);
            var nav = Room(32, 24, 3.2f);
            hero.transform.position = new Vector3(nav.CellCenterX(8), 0f, nav.CellCenterZ(8));
            var src = new FakeSource { Nav = nav, Hero = hero.transform };

            var mm = KharDunHudMinimap.Build(canvas, null, src);
            Assert.IsNotNull(mm);
            Assert.IsFalse(mm.HasBeamToShipHandler);
            Assert.IsFalse(mm.IsBeamButtonVisible, "Sem handler de retorno à Nave, botão fica oculto.");

            int teleportClicks = 0;
            mm.SetTeleportToShipHandler(() => teleportClicks++);
            Assert.IsTrue(mm.HasBeamToShipHandler);
            Assert.IsTrue(mm.IsBeamButtonVisible, "Em modo Corner com handler registrado, botão deve aparecer ao lado do minimapa.");

            var btnRt = mm.BeamButtonRect;
            Assert.IsNotNull(btnRt);
            Assert.AreEqual(new Vector2(0f, 1f), btnRt.anchorMin, "Ancorado à esquerda-topo do minimapa.");
            Assert.AreEqual(new Vector2(1f, 1f), btnRt.pivot, "Pivô direito encosta externamente ao lado esquerdo do minimapa.");
            Assert.AreEqual(-HudRightRailStyle.BeamButtonGap, btnRt.anchoredPosition.x, 0.01f);
            Assert.AreEqual(HudRightRailStyle.BeamButtonSize, btnRt.sizeDelta.x, 0.01f);
            Assert.AreEqual(HudRightRailStyle.BeamButtonSize, btnRt.sizeDelta.y, 0.01f);

            Assert.IsNotNull(HudRightRailStyle.BeamToShipIcon, "Ícone de silhueta desmaterializando estilo Star Trek deve carregar.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudRightRailStyle.BeamToShipIconResource), "Arte Textures/UI/Hud/icon_beam_to_ship.png deve existir em Resources.");

            // Clique dispara teletransporte para a Nave-Mãe
            Assert.IsNotNull(mm.BeamToShipButton);
            mm.BeamToShipButton.onClick.Invoke();
            Assert.AreEqual(1, teleportClicks, "Clicar no botão deve acionar o teletransporte para a Nave-Mãe.");

            // Modos Expanded e Hidden ocultam o botão lateral; voltar para Corner reexibe
            mm.SetMode(KharDunMinimapMode.Expanded);
            Assert.IsFalse(mm.IsBeamButtonVisible, "Mapa expandido não exibe o botão lateral.");
            mm.SetMode(KharDunMinimapMode.Hidden);
            Assert.IsFalse(mm.IsBeamButtonVisible, "Mapa oculto não exibe o botão lateral.");
            mm.SetMode(KharDunMinimapMode.Corner);
            Assert.IsTrue(mm.IsBeamButtonVisible, "Voltar para o canto reexibe o botão de teletransporte.");
        }
    }
}
