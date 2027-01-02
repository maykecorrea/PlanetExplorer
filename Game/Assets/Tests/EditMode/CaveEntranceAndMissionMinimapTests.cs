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
            // Cenário A: Valerius Korr -> Salto da Fé -> Entrada da Caverna
            var progA = new Chapter01TrilogyProgressState();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioA_CrateraDaNave, progA, null, out string p, out _, out string lbl));
            Assert.AreEqual("Socket_Personagem_Leste", p);
            Assert.AreEqual("VALERIUS KORR", lbl);

            progA.RecruitValeriusKorrAtEastGate();
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioA_CrateraDaNave, progA, null, out p, out string fb, out lbl));
            Assert.AreEqual("LeapPerch_ValeriusEdge", p);
            Assert.AreEqual("Socket_Personagem_Leste", fb);
            Assert.AreEqual("SALTO DA FÉ", lbl);

            Assert.IsTrue(progA.CompleteValeriusLeapOfFaith());
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioA_CrateraDaNave, progA, null, out p, out fb, out lbl));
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

            // Ativar cada pilar avança o objetivo e o pino do minimapa para o próximo pilar (SE -> NW -> SW)
            Assert.AreEqual(PillarChoiceOutcome.PillarSet, KharDunPillarPuzzle.Choose(progB, 0, CavernPillarSymbol.ArcC));
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_Pillar_SE", p);
            Assert.AreEqual("PILAR SE (2/4)", lbl);
            StringAssert.Contains("2º Sudeste (SE)", progB.ActiveObjectiveText);

            Assert.AreEqual(PillarChoiceOutcome.PillarSet, KharDunPillarPuzzle.Choose(progB, 1, CavernPillarSymbol.DiamondPrism));
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_Pillar_NW", p);
            Assert.AreEqual("PILAR NW (3/4)", lbl);
            StringAssert.Contains("3º Noroeste (NW)", progB.ActiveObjectiveText);

            Assert.AreEqual(PillarChoiceOutcome.PillarSet, KharDunPillarPuzzle.Choose(progB, 2, CavernPillarSymbol.DestinyArrow));
            Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                KharDunSceneKind.CenarioB_CavernaDos4Pilares, progB, null, out p, out _, out lbl));
            Assert.AreEqual("Socket_Pillar_SW", p);
            Assert.AreEqual("PILAR SW (4/4)", lbl);
            StringAssert.Contains("4º Sudoeste (SW)", progB.ActiveObjectiveText);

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
            Assert.AreEqual("●", KharDunHudMinimap.CompassArrowForLocalDirection(new Vector2(10f, 0f), 2f));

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

        [Test]
        public void CenarioB_HiddenCaveDoorSeal_FitsInsideArch_AndSlidesCleanlyIntoPillars()
        {
            Assert.LessOrEqual(KharDunSceneRuntimeController.HiddenDoorLeafHeight, 3.0f,
                "Porta fechada não pode ultrapassar a altura do vão interno do arco da caverna (~2.7m).");
            Assert.LessOrEqual(KharDunSceneRuntimeController.HiddenDoorLeafWidth * 2f, 2.6f,
                "Largura total das duas folhas fechadas deve ficar encaixada dentro dos pilares do arco.");

            var rootGo = new GameObject("TestCenarioBRuntime");
            _spawned.Add(rootGo);
            var ctrl = rootGo.AddComponent<KharDunSceneRuntimeController>();
            ctrl.SceneKind = KharDunSceneKind.CenarioB_CavernaDos4Pilares;

            var portalSocket = new GameObject("Socket_Portal_ToCenarioC");
            _spawned.Add(portalSocket);
            portalSocket.transform.position = new Vector3(7.2f, 0.9f, 26.4f);

            ctrl.SyncCenarioBHiddenDoorAndAura(isOpen: false, snapIfAlreadyOpen: false);

            var seal = portalSocket.transform.Find("CaveDoorSeal_HiddenPortal");
            Assert.IsNotNull(seal, "Porta selada deve ser montada no socket do portal.");
            var left = seal.Find("DoorLeaf_Left");
            var right = seal.Find("DoorLeaf_Right");
            Assert.IsNotNull(left);
            Assert.IsNotNull(right);
            Assert.IsTrue(left.gameObject.activeSelf, "Folha esquerda deve ficar visível quando fechada.");
            Assert.IsTrue(right.gameObject.activeSelf, "Folha direita deve ficar visível quando fechada.");

            // Verifica que o material principal da pedra não tem emissão roxa chapada
            var slabMr = left.Find("LeafSlab")?.GetComponent<MeshRenderer>();
            Assert.IsNotNull(slabMr, "Folha da porta deve possuir laje de pedra esculpida (LeafSlab).");
            if (slabMr.sharedMaterial != null && slabMr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                Color em = slabMr.sharedMaterial.GetColor("_EmissionColor");
                Assert.LessOrEqual(em.maxColorComponent, 0.05f, "Pedra da porta não pode ter emissão roxa sólida cobrindo toda a face.");
            }

            // Ao abrir, folhas recolhem e somem, e a aura neon roxa/vermelha assume
            ctrl.SyncCenarioBHiddenDoorAndAura(isOpen: true, snapIfAlreadyOpen: true);
            Assert.IsFalse(left.gameObject.activeSelf, "Folha esquerda deve ocultar após abrir completamente.");
            Assert.IsFalse(right.gameObject.activeSelf, "Folha direita deve ocultar após abrir completamente.");
            var neon = portalSocket.GetComponentInChildren<CaveEntranceNeonGlowController>(true);
            Assert.IsNotNull(neon, "Aura neon roxa/vermelha deve aparecer quando a porta abre.");
            Assert.IsTrue(neon.gameObject.activeSelf);
        }

        [Test]
        public void CavernEnclosure_RaisesWallsAboveCamera_Closes360Horizon_AndRegistersWithOccluderFader()
        {
            var rootGo = new GameObject("TestCenarioCEnclosureRuntime");
            _spawned.Add(rootGo);
            var runtime = rootGo.AddComponent<KharDunSceneRuntimeController>();
            runtime.SceneKind = KharDunSceneKind.CenarioC_CidadeDoKoorEColosso;

            var enclosure = KharDunCavernEnclosureController.EnsureInScene(runtime);
            Assert.IsNotNull(enclosure);
            _spawned.Add(enclosure.gameObject);

            Assert.GreaterOrEqual(enclosure.MaxBuiltWallTopY, 22f,
                "Paredões internos e perimetrais devem subir acima da câmera tática para impedir visão das salas seguintes.");
            Assert.Greater(enclosure.BuiltWallChunkCount, 4,
                "Paredes devem ser fatiadas em chunks espaciais para o fader ocultar apenas o paredão entre câmera e herói.");
            Assert.IsTrue(enclosure.HasOuterHorizonRing, "Anel perimetral externo deve fechar 360° o horizonte da caverna.");

            var fader = enclosure.GetComponent<KharDunEdgeOccluderFader>();
            Assert.IsNotNull(fader, "Fader de oclusão deve ser registrado para manter o herói sempre visível.");
            Assert.Greater(fader.EdgeRenderers.Length, 0);
        }

        [Test]
        public void EscaravelhoGeneral_RegisteredInBestiary_ReachableInCenarioC_AndResolvesAsGeneral()
        {
            PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.EnsureInitialized();
            var entry = PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster(
                PlanetDiscover.Core.Monsters.KharDunCrabRules.ScarabGeneralSpeciesId);
            Assert.IsNotNull(entry, "Escaravelho Ósseo da Crosta deve constar no Bestiário.");
            Assert.AreEqual(PlanetDiscover.Core.Monsters.MonsterCombatRank.General, entry.Rank);

            var gridC = PlanetDiscover.Core.Story.KharDunCenarioCGridData.Build();
            var spawn = gridC.FindSocket("Socket_PlayerSpawn_CenarioC");
            var scarab = gridC.FindSocket(PlanetDiscover.Core.Monsters.KharDunCrabRules.ScarabGeneralSocketName);
            Assert.IsNotNull(scarab, "Socket_MiniBoss_C_Scarab deve existir no Cenário C.");
            Assert.IsTrue(gridC.IsReachable(spawn.GridX, spawn.GridY, scarab.GridX, scarab.GridY),
                "General Escaravelho deve ser alcançável a partir do spawn do Cenário C.");

            var rootGo = new GameObject("TestScarabResolveRuntime");
            _spawned.Add(rootGo);
            var runtime = rootGo.AddComponent<KharDunSceneRuntimeController>();
            runtime.SceneKind = KharDunSceneKind.CenarioC_CidadeDoKoorEColosso;
            runtime.ResolveSocketEnemy(
                PlanetDiscover.Core.Monsters.KharDunCrabRules.ScarabGeneralSocketName,
                out string species, out string display, out int level, out var rank);
            Assert.AreEqual(PlanetDiscover.Core.Monsters.KharDunCrabRules.ScarabGeneralSpeciesId, species);
            Assert.AreEqual(PlanetDiscover.Core.Monsters.KharDunCrabRules.ScarabGeneralDisplayName, display);
            Assert.AreEqual(PlanetDiscover.Core.Monsters.MonsterCombatRank.General, rank);
            Assert.GreaterOrEqual(level, 4);
        }

        [Test]
        public void Minimap_JackpotCollector_ShowsPulsingGoldenCrystal_ClampsWhenFar_AndHidesWhenGone()
        {
            Assert.IsNotNull(HudRightRailStyle.GoldenCrystalIcon, "Ícone de cristal dourado do minimapa precisa carregar.");

            var heroGo = new GameObject("Hero_CollectorTest");
            _spawned.Add(heroGo);
            heroGo.transform.position = new Vector3(40f, 0f, 40f);

            var src = new FakeMissionMinimapSource
            {
                Nav = OpenMap(100, 100, 2f),
                Hero = heroGo.transform,
                CameraYawDegrees = 0f
            };
            // Coletor dentro da área visível
            src.Markers.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.JackpotCollector,
                WorldX = 52f,
                WorldZ = 48f,
                AlwaysVisible = true
            });

            var mm = KharDunHudMinimap.Build(NewCanvas(), null, src);
            mm.Tick(0f, forceMarkers: true);

            Assert.IsTrue(mm.HasActiveJackpotCollectorMarker, "Coletor Dourado deve aparecer imediatamente no minimapa.");
            Assert.IsFalse(mm.IsJackpotCollectorClampedToEdge, "Coletor próximo (~14m) deve aparecer dentro do poço do minimapa.");
            Assert.IsNotNull(mm.JackpotCollectorIconRect);
            Assert.IsTrue(mm.JackpotCollectorIconRect.gameObject.activeSelf);
            Assert.IsNotNull(mm.JackpotCollectorPulseRingRect);
            Assert.IsTrue(mm.JackpotCollectorPulseRingRect.gameObject.activeSelf);
            Assert.AreSame(HudRightRailStyle.GoldenCrystalIcon, mm.JackpotCollectorIconImage.sprite);

            // Coletor bem longe e sob névoa de guerra: precisa atravessar a névoa e grudar na borda
            src.Markers.Clear();
            src.Markers.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.JackpotCollector,
                WorldX = 180f,
                WorldZ = 40f,
                AlwaysVisible = true
            });
            mm.Tick(0f, forceMarkers: true);
            Assert.IsTrue(mm.HasActiveJackpotCollectorMarker);
            Assert.IsTrue(mm.IsJackpotCollectorClampedToEdge, "Coletor distante (140m) deve ficar preso na borda do minimapa.");
            Assert.Greater(mm.JackpotCollectorIconRect.anchoredPosition.x, 40f);

            // Coletor derrotado/escapou: some imediatamente do minimapa
            src.Markers.Clear();
            mm.Tick(0f, forceMarkers: true);
            Assert.IsFalse(mm.HasActiveJackpotCollectorMarker);
            Assert.IsFalse(mm.JackpotCollectorIconRect.gameObject.activeSelf);
            Assert.IsFalse(mm.JackpotCollectorPulseRingRect.gameObject.activeSelf);
        }
    }
}
