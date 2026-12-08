using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes da correção da Entrada da Caverna (Cenário A → B) e do Norte de Missão em destaque no minimapa.
    /// </summary>
    public sealed class CaveEntranceAndMissionMinimapTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            HudSafeArea.ResetForTests();
            KharDunHudMinimap.ClearFogMemoryForTests();
        }

        private Transform NewCanvas()
        {
            var go = new GameObject("TestCanvas_MissionMinimap", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _spawned.Add(go);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            return go.transform;
        }

        private sealed class FakeMissionMinimapSource : IKharDunMinimapSource
        {
            public WalkGridNavGraph Nav { get; set; }
            public string ZoneTitle => "Cratera da Nave";
            public bool IsCave => false;
            public Transform Hero { get; set; }
            public Transform Partner => null;
            public float CameraYawDegrees { get; set; }
            public readonly List<KharDunHudMinimap.Marker> Markers = new List<KharDunHudMinimap.Marker>();
            public void CollectMarkers(List<KharDunHudMinimap.Marker> into) => into.AddRange(Markers);
        }

        private static WalkGridNavGraph OpenMap(int w, int h, float tile) =>
            new WalkGridNavGraph(w, h, tile, 0.45f,
                (x, y) => x >= 1 && y >= 1 && x < w - 1 && y < h - 1,
                (x, y) => 0);

        [Test]
        public void CaveEntrance_PassagesUseExpandedInteractRadius_WhileRegularSocketsKeepDefault()
        {
            Assert.AreEqual(KharDunSceneRuntimeController.PassageInteractRadiusMeters,
                KharDunSceneRuntimeController.ResolveInteractRadiusForSocket("Socket_CaveEntrance_Arch"),
                "Arco da caverna (~13,8m) precisa de raio expandido para o [F] aparecer na boca da caverna.");
            Assert.AreEqual(KharDunSceneRuntimeController.PassageInteractRadiusMeters,
                KharDunSceneRuntimeController.ResolveInteractRadiusForSocket("Trigger_ToCenarioB"));
            Assert.AreEqual(KharDunSceneRuntimeController.PassageInteractRadiusMeters,
                KharDunSceneRuntimeController.ResolveInteractRadiusForSocket("Socket_HiddenPortal_West"));
            Assert.AreEqual(KharDunSceneRuntimeController.DefaultInteractRadiusMeters,
                KharDunSceneRuntimeController.ResolveInteractRadiusForSocket("Socket_Chest_Mid"));
            Assert.AreEqual(KharDunSceneRuntimeController.DefaultInteractRadiusMeters,
                KharDunSceneRuntimeController.ResolveInteractRadiusForSocket("Socket_Checkpoint_C1"));
        }

        [Test]
        public void CaveEntrance_EnterCenarioB_BlocksBeforeValerius_AndAutoUnlocksWhenRecruitedOrInParty()
        {
            var fresh = new Chapter01TrilogyProgressState();
            Assert.IsFalse(fresh.EnterCenarioB(), "Antes de recrutar Valerius a caverna deve permanecer travada.");

            var recruitedFlagOnly = new Chapter01TrilogyProgressState
            {
                ValeriusKorrRecruited = true,
                CenarioBCaveUnlocked = false
            };
            Assert.IsTrue(recruitedFlagOnly.EnterCenarioB(), "Com Valerius recrutado deve auto-liberar a entrada da caverna.");
            Assert.IsTrue(recruitedFlagOnly.CenarioBCaveUnlocked);
            Assert.AreEqual(Chapter01MapId.Map2_KharDunCavern, recruitedFlagOnly.ActiveMap);

            var partyOnly = new Chapter01TrilogyProgressState { CenarioBCaveUnlocked = false };
            partyOnly.PartyMemberIds.Add(PartyCompanionIds.ValeriusKorr);
            Assert.IsTrue(partyOnly.EnterCenarioB(), "Com Valerius na party deve auto-liberar a entrada da caverna.");
            Assert.IsTrue(partyOnly.CenarioBCaveUnlocked);
        }

        [Test]
        public void MissionTargetResolver_CoversEveryStageAcrossCenariosA_B_And_C()
        {
            // Cenário A: antes e depois de recrutar Valerius
            var progA = new Chapter01TrilogyProgressState();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioA_CrateraDaNave, progA, null, out string p, out _, out string lbl));
            Assert.AreEqual("Socket_Personagem_Leste", p);
            Assert.AreEqual("VALERIUS KORR", lbl);

            progA.RecruitValeriusKorrAtEastGate();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioA_CrateraDaNave, progA, null, out p, out string fb, out lbl));
            Assert.AreEqual("Socket_CaveEntrance_Arch", p);
            Assert.AreEqual("Trigger_ToCenarioB", fb);
            Assert.AreEqual("ENTRADA DA CAVERNA", lbl);

            // Cenário B: Placa → 4 Pilares → Cristal → Portal Oculto
            var progB = new Chapter01TrilogyProgressState();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_FloorInscriptionTablet", p);
            Assert.AreEqual("PLACA DOS PILARES", lbl);

            progB.InspectCenarioBTablet();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_Pillar_NE", p);
            Assert.AreEqual("4 PILARES", lbl);

            progB.CenarioBCrystalBridgeMaterialized = true;
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_FloatingCrystal_Pedestal", p);
            Assert.AreEqual("CRISTAL FLUTUANTE", lbl);

            progB.CollectCenarioBFloatingCrystal();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_HiddenPortal_West", p);
            Assert.AreEqual("PORTAL OCULTO", lbl);

            // Cenário C: Falar com o Anão (Tutorial do Shopping) → Boss → Retorno obrigatório → Saída direta
            var dilemma = new KharDunCenarioCBossDilemmaState();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioC_CidadeDoKoorEColosso, progB, dilemma, out p, out _, out lbl));
            Assert.AreEqual("Socket_NPC_DwarfMerchant", p);
            Assert.AreEqual("FALAR COM O ANÃO", lbl);

            Assert.IsTrue(progB.CompleteKoorDwarfShopTutorial());
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioC_CidadeDoKoorEColosso, progB, dilemma, out p, out _, out lbl));
            Assert.AreEqual("Socket_Boss_ColossoSubterraneo", p);
            Assert.AreEqual("BOSS COLOSSO", lbl);

            dilemma.Phase = CenarioCBossSequencePhase.DecisionResolved;
            dilemma.MustBacktrackThroughEntry = true;
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioC_CidadeDoKoorEColosso, progB, dilemma, out p, out _, out lbl));
            Assert.AreEqual("Socket_EntryPortal_FromCenarioB", p);
            Assert.AreEqual("PORTAL DE RETORNO", lbl);

            dilemma.MustBacktrackThroughEntry = false;
            dilemma.DirectExitSealed = false;
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioC_CidadeDoKoorEColosso, progB, dilemma, out p, out _, out lbl));
            Assert.AreEqual("Socket_CollapsingGallery_Korr", p);
            Assert.AreEqual("SAÍDA P/ NAVE", lbl);
        }

        [Test]
        public void Minimap_MissionNorth_PiercesFog_ClampsPointerToRimWhenFar_AndShowsBanner()
        {
            var heroGo = new GameObject("Hero");
            _spawned.Add(heroGo);
            heroGo.transform.position = new Vector3(20f, 0f, 20f);

            var src = new FakeMissionMinimapSource
            {
                Nav = OpenMap(100, 100, 2f),
                Hero = heroGo.transform,
                CameraYawDegrees = 0f
            };
            // Objetivo bem longe (130m a Leste), totalmente coberto pela névoa de guerra!
            src.Markers.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Mission,
                WorldX = 150f,
                WorldZ = 20f,
                Label = "ENTRADA DA CAVERNA"
            });

            var mm = KharDunHudMinimap.Build(NewCanvas(), null, src);
            Assert.IsNotNull(mm);
            mm.Tick(0f, forceMarkers: true);

            Assert.IsTrue(mm.HasActiveMissionBeacon, "Objetivo de missão deve atravessar a névoa de guerra.");
            Assert.IsTrue(mm.IsMissionClampedToEdge, "Objetivo a 130m deve fixar a seta dourada na borda do minimapa.");
            Assert.IsNotNull(mm.MissionPointerRect);
            Assert.IsTrue(mm.MissionPointerRect.gameObject.activeSelf, "Seta do Norte de Missão deve estar ativa.");
            Assert.IsFalse(mm.MissionBeaconRect.gameObject.activeSelf, "Farol interno não deve duplicar enquanto está na borda.");
            Assert.Greater(mm.MissionPointerRect.anchoredPosition.x, 40f, "Objetivo a Leste deve posicionar a seta na borda direita.");
            StringAssert.Contains("★ ENTRADA DA CAVERNA", mm.DisplayedMissionBanner);
            StringAssert.Contains("130m", mm.DisplayedMissionBanner);
            StringAssert.Contains("→", mm.DisplayedMissionBanner);
        }

        [Test]
        public void Minimap_MissionNorth_SwitchesToInMapBeacon_WhenTargetInsideWindow()
        {
            var heroGo = new GameObject("Hero");
            _spawned.Add(heroGo);
            heroGo.transform.position = new Vector3(40f, 0f, 40f);

            var src = new FakeMissionMinimapSource
            {
                Nav = OpenMap(60, 60, 2f),
                Hero = heroGo.transform,
                CameraYawDegrees = 0f
            };
            src.Markers.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Mission,
                WorldX = 50f,
                WorldZ = 50f,
                Label = "VALERIUS KORR"
            });

            var mm = KharDunHudMinimap.Build(NewCanvas(), null, src);
            mm.Tick(0f, forceMarkers: true);

            Assert.IsTrue(mm.HasActiveMissionBeacon);
            Assert.IsFalse(mm.IsMissionClampedToEdge, "Objetivo a ~14m deve aparecer dentro do minimapa.");
            Assert.IsTrue(mm.MissionBeaconRect.gameObject.activeSelf, "Farol dourado interno deve estar ativo.");
            Assert.IsFalse(mm.MissionPointerRect.gameObject.activeSelf, "Seta de borda deve ocultar quando já está visível no mapa.");
            StringAssert.Contains("VALERIUS KORR", mm.DisplayedMissionBanner);
            StringAssert.Contains("↗", mm.DisplayedMissionBanner);
        }

        [Test]
        public void Minimap_MissionNorth_CompassArrows_AndProceduralSpritesWork()
        {
            Assert.AreEqual("↑", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(0f, 10f), 20f));
            Assert.AreEqual("↗", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(10f, 10f), 20f));
            Assert.AreEqual("→", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(10f, 0f), 20f));
            Assert.AreEqual("↘", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(10f, -10f), 20f));
            Assert.AreEqual("↓", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(0f, -10f), 20f));
            Assert.AreEqual("↙", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(-10f, -10f), 20f));
            Assert.AreEqual("←", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(-10f, 0f), 20f));
            Assert.AreEqual("↖", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(-10f, 10f), 20f));
            Assert.AreEqual("◎", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(10f, 0f), 2f));

            Assert.IsNotNull(HudRightRailStyle.MissionArrow);
            Assert.IsNotNull(HudRightRailStyle.GlowRing);
            Assert.IsNotNull(HudRightRailStyle.GlowDot);
            Assert.IsNotNull(HudRightRailStyle.GlowDiamond);
            Assert.IsNotNull(HudRightRailStyle.MissionPill);
            Assert.AreEqual(64, HudRightRailStyle.GlowRing.texture.width, "GlowRing deve ter margem radial 64x64 para nunca cortar quadrado.");
        }

        [Test]
        public void CaveEntrance_NeonPurpleRedGlow_SpawnsStrongLightsBeamsParticles_WithZeroColliders()
        {
            var legacyCyan = new GameObject("Light_CaveEntrance_Cyan");
            _spawned.Add(legacyCyan);

            var socket = new GameObject("Socket_CaveEntrance_Arch");
            _spawned.Add(socket);

            var ctrl = CaveEntranceNeonGlowController.EnsureOnCaveSocket(socket.transform, unlockedBoost: false);
            Assert.IsNotNull(ctrl);
            Assert.IsTrue(ctrl.IsBuilt);
            Assert.IsFalse(legacyCyan.activeSelf, "Luz ciano antiga deve ser desligada para não lavar o neon roxo/vermelho.");

            Assert.IsNotNull(ctrl.PurplePointLight);
            Assert.IsNotNull(ctrl.RedPointLight);
            Assert.IsNotNull(ctrl.PurpleSpillSpotLight);
            Assert.IsNotNull(ctrl.RedSpillSpotLight);
            Assert.AreEqual(LightType.Point, ctrl.PurplePointLight.type);
            Assert.AreEqual(LightType.Point, ctrl.RedPointLight.type);
            Assert.AreEqual(LightType.Spot, ctrl.PurpleSpillSpotLight.type);
            Assert.AreEqual(LightType.Spot, ctrl.RedSpillSpotLight.type);

            Assert.GreaterOrEqual(ctrl.PurplePointLight.intensity, 25f, "Luz roxa interna deve ser forte.");
            Assert.GreaterOrEqual(ctrl.RedPointLight.intensity, 22f, "Luz vermelha interna deve ser forte.");
            Assert.GreaterOrEqual(ctrl.PurpleSpillSpotLight.intensity, 35f, "Facho roxo saindo da caverna deve ser forte.");
            Assert.GreaterOrEqual(ctrl.RedSpillSpotLight.intensity, 30f, "Facho vermelho saindo da caverna deve ser forte.");

            // Confirma paletas roxo (B > G) e vermelho (R > G e R > B)
            Assert.Greater(ctrl.PurplePointLight.color.b, ctrl.PurplePointLight.color.g + 0.5f);
            Assert.Greater(ctrl.RedPointLight.color.r, ctrl.RedPointLight.color.b + 0.5f);

            // Nenhum quad volumétrico pode deixar MeshCollider bloqueando o herói
            Assert.AreEqual(0, ctrl.GetComponentsInChildren<Collider>(true).Length,
                "VFX neon da caverna não pode criar colliders.");
            Assert.IsNotNull(ctrl.GetComponentInChildren<ParticleSystem>(true),
                "Partículas neon saindo da caverna devem existir.");

            // Idempotência + boost pós-desbloqueio + 3 camadas de partículas leves (menos sólido)
            var allPs = ctrl.GetComponentsInChildren<ParticleSystem>(true);
            Assert.GreaterOrEqual(allPs.Length, 3, "Aura da caverna deve ter 3 camadas de partículas (névoa + motes + faíscas).");
            Assert.LessOrEqual(ctrl.VeilAlphaScale, 0.20f, "Véu volumétrico de fundo deve ser translúcido e não sólido.");

            float basePurple = ctrl.PurpleSpillSpotLight.intensity;
            var same = CaveEntranceNeonGlowController.EnsureOnCaveSocket(socket.transform, unlockedBoost: true);
            Assert.AreSame(ctrl, same, "Chamada repetida não deve duplicar o efeito.");
            Assert.Greater(ctrl.PurpleSpillSpotLight.intensity, basePurple * 1.15f,
                "Desbloquear a caverna deve intensificar o brilho neon.");
        }

        [Test]
        public void CaveDoor_EnsureOnCaveDoor_OrientsOutward_AndCenarioBCrystalVideoExists()
        {
            var portalSocket = new GameObject("Socket_HiddenPortal_West");
            _spawned.Add(portalSocket);

            var ctrl = CaveEntranceNeonGlowController.EnsureOnCaveDoor(portalSocket.transform, unlockedBoost: true, outwardWorldDir: Vector3.right);
            Assert.IsNotNull(ctrl);
            Assert.IsTrue(ctrl.IsBuilt);
            Assert.IsTrue(ctrl.IsUnlockedBoost);
            Assert.Greater(Vector3.Dot(ctrl.transform.forward, Vector3.right), 0.99f,
                "Aura da porta aberta deve apontar para fora da caverna (+X).");
            Assert.GreaterOrEqual(ctrl.GetComponentsInChildren<ParticleSystem>(true).Length, 3);
            Assert.AreEqual(0, ctrl.GetComponentsInChildren<Collider>(true).Length);

            string videoPath = System.IO.Path.Combine(Application.streamingAssetsPath,
                CutsceneVideoOverlayController.Chapter01CenarioBCrystalVideoRelativePath);
            Assert.IsTrue(System.IO.File.Exists(videoPath),
                $"Vídeo mudo do cristal verde deve existir em StreamingAssets: {videoPath}");
        }
    }
}
