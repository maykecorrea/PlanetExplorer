using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Dream;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class DreamWorldAaaAndDeckFixTests
    {
        private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void SetUp()
        {
            DreamWorldState.ResetForTests();
            KharDunSceneRuntimeController.PendingDreamReturn = default;
            KharDunSceneRuntimeController.SharedPhase1Session = null;
            typeof(DreamWorldDirector).GetProperty("Session", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
        }

        [TearDown]
        public void TearDown()
        {
            DreamWorldState.ResetForTests();
            KharDunSceneRuntimeController.PendingDreamReturn = default;
            KharDunSceneRuntimeController.SharedPhase1Session = null;
            typeof(DreamWorldDirector).GetProperty("Session", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            DreamMaterials.ReleaseAll();
        }

        [Test]
        public void DreamAssets_All20AaaFbxs_LoadCleanlyWithValidMaterialsAndStrictUnder24mBounds()
        {
            Assert.AreEqual(20, DreamWorldBuilder.RequiredDreamAssetNames.Length);
            var host = new GameObject("DreamAssetBoundsTestHost");
            try
            {
                foreach (string assetName in DreamWorldBuilder.RequiredDreamAssetNames)
                {
                    var prefab = DreamWorldBuilder.LoadDreamAssetPrefab(assetName);
                    Assert.IsNotNull(prefab, $"Asset AAA ausente em Resources/DreamAssets/: {assetName}");

                    var inst = UnityEngine.Object.Instantiate(prefab, host.transform, false);
                    var renderers = inst.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Asset sem Renderer: {assetName}");

                    Bounds combined = renderers[0].bounds;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        var r = renderers[i];
                        combined.Encapsulate(r.bounds);
                        Assert.IsNotNull(r.sharedMaterials);
                        Assert.Greater(r.sharedMaterials.Length, 0, $"Asset sem material: {assetName}/{r.name}");
                        for (int m = 0; m < r.sharedMaterials.Length; m++)
                        {
                            Assert.IsNotNull(r.sharedMaterials[m], $"Material nulo em {assetName}/{r.name}[{m}]");
                            Assert.IsFalse(InteractableVisualGuard.IsErrorShader(r.sharedMaterials[m].shader),
                                $"Shader de erro em {assetName}/{r.name}[{m}]");
                        }
                    }

                    float maxExtent = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                    Assert.Less(maxExtent, 24f, $"Asset excede teto estrito de 24m: {assetName} ({maxExtent:F2}m)");
                    UnityEngine.Object.DestroyImmediate(inst);
                }

                // Verifica hierarquia multi-malha dos 3 heróis animados
                var boss = DreamWorldBuilder.LoadDreamAssetPrefab("dream_nightmare_boss");
                Assert.IsNotNull(boss.transform.Find("NightmareBoss_Body"));
                Assert.IsNotNull(boss.transform.Find("NightmareBoss_HalfMask"));
                Assert.IsNotNull(boss.transform.Find("NightmareBoss_EyeL"));
                Assert.IsNotNull(boss.transform.Find("NightmareBoss_EyeR"));

                var chest = DreamWorldBuilder.LoadDreamAssetPrefab("dream_chest");
                Assert.IsNotNull(chest.transform.Find("DreamChest_Base"));
                Assert.IsNotNull(chest.transform.Find("DreamChest_Lid"));

                var portal = DreamWorldBuilder.LoadDreamAssetPrefab("dream_astral_portal");
                Assert.IsNotNull(portal.transform.Find("AstralPortal_Frame"));
                Assert.IsNotNull(portal.transform.Find("AstralPortal_Ring"));
                Assert.IsNotNull(portal.transform.Find("AstralPortal_Membrane"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void DreamNightmare_SpawnsSculptedBossWithoutBareSpheres_AndValidMaterials()
        {
            var root = new GameObject("DreamNightmareBossTestRoot");
            try
            {
                var world = new DreamWorld { Root = root.transform, DynamicRoot = root.transform };
                var nightmare = new DreamNightmare(world, root.transform);
                nightmare.SpawnAt(Vector3.zero);

                Assert.AreEqual(1, nightmare.Alive);
                var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
                Assert.GreaterOrEqual(meshFilters.Length, 4, "Boss do Pesadelo deve ter os 4 componentes esculpidos (Body/HalfMask/EyeL/EyeR).");

                foreach (var mf in meshFilters)
                {
                    Assert.IsNotNull(mf.sharedMesh);
                    Assert.AreNotEqual("Sphere", mf.sharedMesh.name, "Boss do Pesadelo não pode usar primitivo Sphere cru.");
                    var mr = mf.GetComponent<MeshRenderer>();
                    Assert.IsNotNull(mr);
                    foreach (var mat in mr.sharedMaterials)
                    {
                        Assert.IsNotNull(mat);
                        Assert.IsFalse(InteractableVisualGuard.IsErrorShader(mat.shader));
                    }
                }
                nightmare.Clear();
                Assert.AreEqual(0, nightmare.Alive);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DreamWorldController_PassesInteractableVisualGuard_AcrossAll3Tiers_AndWhenLucidLabelsActivate()
        {
            DreamTier[] tiers = { DreamTier.Errante, DreamTier.Lucido, DreamTier.Pesadelo };
            int[] crystals = { 1, 4, 7 };

            for (int t = 0; t < tiers.Length; t++)
            {
                var host = new GameObject("DreamVisualGuard_" + tiers[t]);
                try
                {
                    var ctrl = host.AddComponent<DreamWorldSceneRuntimeController>();
                    ctrl.Initialize(tiers[t], crystals[t], spawnActors: false, withHud: false);

                    Assert.IsTrue(ctrl.Ready);
                    Assert.AreEqual(0, ctrl.LastVisualGuardFailures,
                        $"InteractableVisualGuard.VerifyRuntimeScene falhou no tier {tiers[t]}.");

                    var problems = InteractableVisualGuard.AuditScene(host.scene);
                    Assert.AreEqual(0, problems.Count,
                        $"AuditScene falhou no tier {tiers[t]}: " + string.Join(" | ", problems));

                    var stations = host.GetComponentsInChildren<DreamInteractableStation>(false);
                    Assert.GreaterOrEqual(stations.Length, 300, "Estações IWorldInteractable dos baús/portais/casulo devem estar ativas.");
                    foreach (var st in stations)
                    {
                        var renderers = st.GetComponentsInChildren<Renderer>(false);
                        Assert.Greater(renderers.Length, 0, $"Estação sem visual ativo em {tiers[t]}: {st.StationId}");
                        Bounds b = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                        float horiz = Mathf.Max(b.size.x, b.size.z);
                        Assert.Less(horiz, 24f, $"Estação excede 24m em {tiers[t]}: {st.StationId} ({horiz:F2}m)");
                    }

                    // Prova que ativar os rótulos TextMesh [U] do Anel Lúcido em RandomPortal_i NÃO causa falso-positivo!
                    if (tiers[t] == DreamTier.Lucido && ctrl.World != null)
                    {
                        foreach (var rp in ctrl.World.RandomPortals)
                        {
                            if (rp?.Label != null)
                            {
                                rp.Label.gameObject.SetActive(true);
                                rp.Label.text = "Biblioteca";
                            }
                        }
                        var postLucidProblems = InteractableVisualGuard.AuditScene(host.scene);
                        Assert.AreEqual(0, postLucidProblems.Count,
                            "Ativar TextMesh Label do Anel Lúcido não pode quebrar InteractableVisualGuard: " + string.Join(" | ", postLucidProblems));
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }

        [Test]
        public void TeleportToMotherShipFromDream_ClearsDeck3TicketAndPendingReturn_AndSelectsDeck1Bridge()
        {
            var session = new GameSession();
            session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
            KharDunSceneRuntimeController.SharedPhase1Session = session;

            var deck3Ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 4f, 0f, -9f, 180f);
            DreamWorldState.Begin(deck3Ticket, crystals: 4);
            KharDunSceneRuntimeController.PendingDreamReturn = deck3Ticket;

            var host = new GameObject("DreamBeamToShipTestHost");
            try
            {
                var ctrl = host.AddComponent<DreamWorldSceneRuntimeController>();
                ctrl.TeleportToMotherShipFromDream();

                Assert.IsFalse(DreamWorldState.IsDreaming);
                Assert.IsFalse(DreamWorldState.Ticket.IsValid, "Beam-to-Ship precisa descartar DreamWorldState.Ticket (Deck 3).");
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid, "Beam-to-Ship precisa limpar PendingDreamReturn (Deck 3).");
                Assert.AreEqual(MotherShipDeckLevel.Level1_Cockpit, session.ActiveMotherShipDeck,
                    "Teletransporte do Mundo dos Sonhos para a Nave-Mãe deve desembarcar no Deck 1 (Ponte de Comando).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void GameAudioManager_RegistersDreamWorldTrack_AndLoadsLoopingStereoOggAsset()
        {
            Assert.AreEqual("bgm_dream_world", GameAudioManager.GetBgmFileStem(GameBgmTrack.DreamWorld));
            Assert.AreEqual("Audio/BGM/bgm_dream_world", GameAudioManager.GetBgmResourcePath(GameBgmTrack.DreamWorld));
            Assert.IsFalse(string.IsNullOrWhiteSpace(GameAudioManager.GetTrackTitle(GameBgmTrack.DreamWorld)));
            Assert.IsFalse(string.IsNullOrWhiteSpace(GameAudioManager.GetTrackSubtitle(GameBgmTrack.DreamWorld)));
            Assert.IsTrue(GameAudioManager.HasOfficialAudioAsset(GameBgmTrack.DreamWorld),
                "bgm_dream_world.ogg deve existir em Resources/Audio/BGM/ com .ogg.meta válido.");

            var clip = Resources.Load<AudioClip>("Audio/BGM/bgm_dream_world");
            Assert.IsNotNull(clip, "AudioClip bgm_dream_world não carregou via Resources.Load.");
            Assert.GreaterOrEqual(clip.length, 30f, "Trilha do Mundo dos Sonhos deve ter >= 30s.");
            Assert.AreEqual(2, clip.channels, "Trilha do Mundo dos Sonhos deve ser estéreo.");
            Assert.AreEqual(44100, clip.frequency, "Trilha do Mundo dos Sonhos deve ser 44.1 kHz.");
        }

        [Test]
        public void TeleportToMotherShipFromDream_BlocksSubsequentBeginWake_FromResurrectingDeck3OrOverridingDeck1()
        {
            var session = new GameSession();
            session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
            KharDunSceneRuntimeController.SharedPhase1Session = session;

            var deck3Ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 4f, 0f, -9f, 180f);
            DreamWorldState.Begin(deck3Ticket, crystals: 4);
            KharDunSceneRuntimeController.PendingDreamReturn = deck3Ticket;

            var host = new GameObject("DreamBeamBlocksWakeTestHost");
            try
            {
                var ctrl = host.AddComponent<DreamWorldSceneRuntimeController>();
                ctrl.TeleportToMotherShipFromDream();

                Assert.IsTrue(ctrl.IsBeamingToMotherShip, "Beam-to-Ship deve travar IsBeamingToMotherShip.");
                Assert.IsFalse(DreamWorldState.IsDreaming);
                Assert.IsFalse(DreamWorldState.Ticket.IsValid);
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid);
                Assert.AreEqual(MotherShipDeckLevel.Level1_Cockpit, session.ActiveMotherShipDeck);

                // Mesmo que um evento tardio tente disparar BeginWake com ticket ainda presente, precisa ser bloqueado.
                DreamWorldState.Begin(deck3Ticket, crystals: 4);
                ctrl.BeginWake(DreamWakeReason.Timer);
                ctrl.BeginWake(DreamWakeReason.Button);

                Assert.IsTrue(DreamWorldState.IsDreaming, "BeginWake deve retornar imediatamente quando Beam-to-Ship já assumiu a saída.");
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid,
                    "BeginWake após TeleportToMotherShipFromDream não pode ressuscitar PendingDreamReturn (Deck 3).");
                Assert.AreEqual(MotherShipDeckLevel.Level1_Cockpit, session.ActiveMotherShipDeck,
                    "BeginWake tardio não pode sobrescrever o destino Deck 1 (Ponte de Comando).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BeginWake_BlocksLateTeleportToMotherShipFromDream_PreservingNormalWakeReturnAndDeck()
        {
            var session = new GameSession();
            session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
            KharDunSceneRuntimeController.SharedPhase1Session = session;

            var deck3Ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 4f, 0f, -9f, 180f);
            DreamWorldState.Begin(deck3Ticket, crystals: 4);
            KharDunSceneRuntimeController.PendingDreamReturn = default;

            var host = new GameObject("DreamWakeBlocksBeamTestHost");
            try
            {
                var ctrl = host.AddComponent<DreamWorldSceneRuntimeController>();
                ctrl.BeginWake(DreamWakeReason.Timer);

                Assert.IsFalse(DreamWorldState.IsDreaming);
                Assert.IsTrue(DreamWorldState.Ticket.IsValid, "Despertar normal deve preservar DreamWorldState.Ticket.");
                Assert.IsTrue(KharDunSceneRuntimeController.PendingDreamReturn.IsValid, "Despertar normal deve preencher PendingDreamReturn.");
                Assert.AreEqual("Socket_L3_CaptainCabin", KharDunSceneRuntimeController.PendingDreamReturn.CampSocketName);
                Assert.IsFalse(ctrl.IsBeamingToMotherShip);

                // Callback tardio de Beam-to-Ship não pode corromper o despertar já iniciado.
                ctrl.TeleportToMotherShipFromDream();

                Assert.IsTrue(KharDunSceneRuntimeController.PendingDreamReturn.IsValid,
                    "TeleportToMotherShipFromDream tardio após BeginWake não pode apagar PendingDreamReturn.");
                Assert.AreEqual("Socket_L3_CaptainCabin", KharDunSceneRuntimeController.PendingDreamReturn.CampSocketName);
                Assert.IsTrue(DreamWorldState.Ticket.IsValid,
                    "TeleportToMotherShipFromDream tardio após BeginWake não pode apagar DreamWorldState.Ticket.");
                Assert.AreEqual(MotherShipDeckLevel.Level3_CrewQuarters, session.ActiveMotherShipDeck,
                    "TeleportToMotherShipFromDream tardio após BeginWake não pode corromper ActiveMotherShipDeck.");
                Assert.IsFalse(ctrl.IsBeamingToMotherShip);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void MidBeamCoroutine_BlocksBeginWakeAndPreload_FreezesSleep_AndCompletesCleanlyToDeck1()
        {
            var session = new GameSession();
            session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
            KharDunSceneRuntimeController.SharedPhase1Session = session;

            var deck3Ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 4f, 0f, -9f, 180f);
            DreamWorldState.Begin(deck3Ticket, crystals: 4);
            KharDunSceneRuntimeController.PendingDreamReturn = default;

            var host = new GameObject("DreamMidBeamRaceTestHost");
            try
            {
                var ctrl = host.AddComponent<DreamWorldSceneRuntimeController>();
                var minimapGo = new GameObject("MockDreamMinimap");
                minimapGo.transform.SetParent(host.transform, false);
                var minimap = minimapGo.AddComponent<KharDunHudMinimap>();

                var ctrlType = typeof(DreamWorldSceneRuntimeController);
                ctrlType.GetProperty("World", BindingFlags.Instance | BindingFlags.Public)?.SetValue(ctrl, new DreamWorld());
                ctrlType.GetProperty("Ready", BindingFlags.Instance | BindingFlags.Public)?.SetValue(ctrl, true);
                ctrlType.GetProperty("SleepTotal", BindingFlags.Instance | BindingFlags.Public)?.SetValue(ctrl, 30f);
                ctrlType.GetProperty("SleepRemaining", BindingFlags.Instance | BindingFlags.Public)?.SetValue(ctrl, 1.2f);
                ctrlType.GetField("_dreamMinimap", NonPublicInstance)?.SetValue(ctrl, minimap);

                // Simula o início da corrotina RunStarTrekBeamUpSequence() (~2,36s–2,68s) em PlayMode.
                var beamingField = typeof(KharDunHudMinimap).GetField("_beamingToShip", NonPublicInstance);
                Assert.IsNotNull(beamingField, "Campo _beamingToShip esperado em KharDunHudMinimap.");
                beamingField.SetValue(minimap, true);

                Assert.IsTrue(ctrl.IsBeamingToMotherShip, "IsBeamingToMotherShip deve refletir imediatamente KharDunHudMinimap.IsBeamingToShip.");

                // 1) Antes mesmo do primeiro Update(), BeginWake (Timer/Button/NightmareDeath) e CollectPreloadCandidates devem ser bloqueados.
                ctrl.BeginWake(DreamWakeReason.Timer);
                ctrl.BeginWake(DreamWakeReason.Button);
                ctrl.BeginWake(DreamWakeReason.NightmareDeath);
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid,
                    "BeginWake durante desmaterialização não pode popular PendingDreamReturn com Socket_L3_CaptainCabin.");
                Assert.IsTrue(DreamWorldState.IsDreaming, "BeginWake bloqueado não deve acionar DreamWorldDirector.Wake.");

                var collectPreload = ctrlType.GetMethod("CollectPreloadCandidates", NonPublicInstance);
                Assert.IsNotNull(collectPreload, "CollectPreloadCandidates esperado em DreamWorldSceneRuntimeController.");
                var candidates = new List<PreloadCandidate>();
                object[] preloadArgs = { candidates, false };
                bool preloadActive = (bool)collectPreload.Invoke(ctrl, preloadArgs);
                Assert.IsFalse(preloadActive, "CollectPreloadCandidates deve retornar false durante Beam-to-Ship.");
                Assert.AreEqual(0, candidates.Count, "Nenhum preload de dream_wake deve ser agendado durante Beam-to-Ship.");

                // 2) No primeiro Update(), o controlador congela o sono e invalida proativamente Ticket e PendingDreamReturn.
                var updateMethod = ctrlType.GetMethod("Update", NonPublicInstance);
                Assert.IsNotNull(updateMethod);
                updateMethod.Invoke(ctrl, null);

                Assert.AreEqual(1.2f, ctrl.SleepRemaining, 1e-4f, "Update() durante Beam-to-Ship deve congelar SleepRemaining.");
                Assert.IsFalse(DreamWorldState.IsDreaming, "LockExitForBeamToMotherShip deve encerrar DreamWorldState.");
                Assert.IsFalse(DreamWorldState.Ticket.IsValid, "LockExitForBeamToMotherShip deve limpar o ticket Deck 3 proativamente.");
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid);

                var tickSleep = ctrlType.GetMethod("TickSleep", NonPublicInstance);
                Assert.IsNotNull(tickSleep);
                tickSleep.Invoke(ctrl, new object[] { 5.0f });
                Assert.AreEqual(1.2f, ctrl.SleepRemaining, 1e-4f, "TickSleep deve ignorar avanço durante Beam-to-Ship.");

                // 3) Fim da corrotina em KharDunHudMinimap: _beamingToShip volta para false imediatamente antes de invocar TeleportToMotherShipFromDream().
                beamingField.SetValue(minimap, false);
                Assert.IsTrue(ctrl.IsBeamingToMotherShip,
                    "_beamToMotherShipStarted deve manter a trava ativa entre _beamingToShip=false e TeleportToMotherShipFromDream().");

                ctrl.BeginWake(DreamWakeReason.Timer);
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid);

                ctrl.TeleportToMotherShipFromDream();
                Assert.AreEqual(MotherShipDeckLevel.Level1_Cockpit, session.ActiveMotherShipDeck,
                    "Ao concluir a corrotina de Beam-to-Ship, o desembarque deve ocorrer no Deck 1 (Ponte de Comando).");
                Assert.IsFalse(DreamWorldState.Ticket.IsValid);
                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
