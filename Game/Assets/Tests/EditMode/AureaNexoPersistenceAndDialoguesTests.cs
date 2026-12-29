using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoPersistenceAndDialoguesTests
    {
        private string _tempSaveDir;

        [SetUp]
        public void SetUp()
        {
            _tempSaveDir = Path.Combine(Path.GetTempPath(), "pd_m4d_aurea_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveDir);
            PartyUiInputGate.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PartyUiInputGate.ResetForTests();
            KharDunSceneRuntimeController.SharedPhase1Session = null;
            try
            {
                if (!string.IsNullOrEmpty(_tempSaveDir) && Directory.Exists(_tempSaveDir))
                    Directory.Delete(_tempSaveDir, recursive: true);
            }
            catch
            {
                // Ignora cleanup temporário
            }
        }

        [Test]
        public void AureaNexoRuntimeController_HasZeroStaticCompletedContractIdsField()
        {
            var fields = typeof(AureaNexoRuntimeController).GetFields(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var f in fields)
            {
                Assert.AreNotEqual("CompletedContractIds", f.Name,
                    "CompletedContractIds estático causa vazamento entre saves/campanhas e deve permanecer removido.");
                Assert.IsFalse(f.Name.IndexOf("Contract", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Nenhum campo estático de contrato pode existir em AureaNexoRuntimeController: {f.Name}");
            }
        }

        [Test]
        public void AureaNexoContracts_PersistInGameSessionAndSaveRepository_WithCrossSlotIsolationAndRenewal()
        {
            var repo = new LocalJsonSaveRepository(_tempSaveDir);
            var sessionA = new GameSession();
            int initialGold = sessionA.Inventory.Gold;

            var hostA = new GameObject("TestAureaHostA");
            var hostB = new GameObject("TestAureaHostB");
            var hostClean = new GameObject("TestAureaHostClean");
            try
            {
                var ctrlA = hostA.AddComponent<AureaNexoRuntimeController>();
                ctrlA.InitializeHub(sessionA);

                Assert.IsNotNull(ctrlA.ActiveContracts);
                Assert.GreaterOrEqual(ctrlA.ActiveContracts.Count, 6);
                string firstId = ctrlA.ActiveContracts[0].ContractId;
                int expectedReward = ctrlA.ActiveContracts[0].RewardSob;

                // Anti-exploit: nao pode concluir sem aceitar nem sem os requisitos reais (3x ore_crystal)
                Assert.IsFalse(ctrlA.CompleteContract(firstId, out _), "Contrato nao aceito nao pode ser entregue.");
                Assert.AreEqual(initialGold, sessionA.Inventory.Gold);

                Assert.IsTrue(ctrlA.AcceptContract(firstId));
                var missingEval = ctrlA.EvaluateContract(firstId);
                Assert.IsFalse(missingEval.CanComplete);
                Assert.AreEqual(AureaNexoContractValidationStatus.MissingItems, missingEval.Status);
                Assert.IsFalse(ctrlA.CompleteContract(firstId, out _), "Contrato sem itens exigidos nao pode pagar recompensa.");
                Assert.AreEqual(initialGold, sessionA.Inventory.Gold);

                // Fornece os 3 Cristais Aether exigidos e valida deducao + pagamento unico
                Assert.IsTrue(sessionA.Inventory.AddItem("ore_crystal", 3));
                Assert.IsTrue(ctrlA.EvaluateContract(firstId).CanComplete);
                Assert.IsTrue(ctrlA.CompleteContract(firstId, out _));
                Assert.AreEqual(0, sessionA.Inventory.GetCount("ore_crystal"), "Entrega do contrato deve consumir os itens exigidos.");
                Assert.IsTrue(sessionA.IsAureaNexoContractCompleted(firstId));
                Assert.AreEqual(initialGold + expectedReward, sessionA.Inventory.Gold);

                // Segunda entrega do mesmo contrato não pode pagar duas vezes
                Assert.IsFalse(ctrlA.CompleteContract(firstId, out _));
                Assert.AreEqual(initialGold + expectedReward, sessionA.Inventory.Gold);

                // Round-trip JSON v7 via SaveRepository
                string json = repo.SerializeToJson(sessionA);
                StringAssert.Contains(firstId, json);

                var restoredSession = new GameSession();
                repo.DeserializeFromJson(restoredSession, json);
                Assert.IsTrue(restoredSession.IsAureaNexoContractCompleted(firstId));

                var ctrlB = hostB.AddComponent<AureaNexoRuntimeController>();
                ctrlB.InitializeHub(restoredSession);
                Assert.IsTrue(ctrlB.ActiveContracts[0].Completed, "Contrato concluído deve hidratar a partir da GameSession restaurada.");

                // Sessão limpa / Novo Jogo não sofre vazamento de contratos da sessão A
                var freshSession = new GameSession();
                freshSession.ResetCampaignIdentityForNewGame();
                var ctrlClean = hostClean.AddComponent<AureaNexoRuntimeController>();
                ctrlClean.InitializeHub(freshSession);
                Assert.IsFalse(ctrlClean.ActiveContracts[0].Completed, "Nova sessão/slot não pode herdar contratos concluídos de outro save.");

                // Renovação do mural limpa tanto a GameSession quanto os contratos locais e aplica cooldown + teto diário
                long t0 = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
                Assert.IsTrue(ctrlB.TryRenewContractsBoard(t0, out long rem1, out bool cap1));
                Assert.AreEqual(AureaNexoHubRules.ContractBoardRefreshCooldownSeconds, rem1);
                Assert.IsFalse(cap1);
                Assert.IsFalse(restoredSession.IsAureaNexoContractCompleted(firstId));
                Assert.IsFalse(ctrlB.ActiveContracts[0].Completed);

                // Segunda tentativa imediata bloqueada pelo cooldown (impede farm infinito de SOB/XP)
                Assert.IsFalse(ctrlB.TryRenewContractsBoard(t0 + 60, out long remBlocked, out bool capBlocked));
                Assert.AreEqual(AureaNexoHubRules.ContractBoardRefreshCooldownSeconds - 60, remBlocked);
                Assert.IsFalse(capBlocked);

                // 2a e 3a renovacoes apos cooldown passam; 4a no mesmo dia UTC bate no limite diario
                Assert.IsTrue(ctrlB.TryRenewContractsBoard(t0 + 1800, out _, out bool cap2));
                Assert.IsFalse(cap2);
                Assert.IsTrue(ctrlB.TryRenewContractsBoard(t0 + 3600, out _, out bool cap3));
                Assert.IsTrue(cap3);
                Assert.IsFalse(ctrlB.TryRenewContractsBoard(t0 + 7200, out long remCap, out bool cap4));
                Assert.IsTrue(cap4);
                Assert.Greater(remCap, 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostA);
                UnityEngine.Object.DestroyImmediate(hostB);
                UnityEngine.Object.DestroyImmediate(hostClean);
            }
        }

        [Test]
        public void AureaNexoRuntimeController_InitializeHub_PassesInteractableVisualGuard_AndStrict24mBounds()
        {
            var host = new GameObject("TestAureaVisualGuardHost");
            try
            {
                var ctrl = host.AddComponent<AureaNexoRuntimeController>();
                ctrl.InitializeHub(new GameSession());

                Assert.AreEqual(0, ctrl.LastVisualGuardFailures,
                    "InteractableVisualGuard.VerifyRuntimeScene precisa retornar 0 falhas em Áurea-Nexo.");

                var problems = InteractableVisualGuard.AuditScene(host.scene);
                Assert.AreEqual(0, problems.Count,
                    "AuditScene encontrou interagíveis sem visual válido: " + string.Join(" | ", problems));

                var stations = host.GetComponentsInChildren<AureaNexoInteractableStation>(false);
                int expectedExteriorInteractables = AureaNexoWorldData.GetCityAssetSlots().Count(s => s.IsInteractable);
                Assert.AreEqual(31, expectedExteriorInteractables,
                    "AureaNexoWorldData.GetCityAssetSlots() deve expor exatamente 31 estações externas interativas (14 portas + 2 NPCs da praça + 8 waypoints + 7 terminais/monumentos).");
                Assert.AreEqual(expectedExteriorInteractables, stations.Length,
                    "Todas as estações [F] externas de Áurea-Nexo devem implementar IWorldInteractable.");

                foreach (var st in stations)
                {
                    var renderers = st.GetComponentsInChildren<Renderer>(false);
                    Assert.Greater(renderers.Length, 0, $"Estação sem Renderer ativo: {st.SlotId}");
                    Bounds b = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                    float horiz = Mathf.Max(b.size.x, b.size.z);
                    Assert.Less(horiz, 24f, $"Estação interativa excede teto estrito de 24m: {st.SlotId} ({horiz:F2}m)");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AureaNexoNpcDialogues_All14Npcs_HaveRichBilingual3LineDialogues_AndUniqueCutoutPortraits()
        {
            var exteriorNpcSlots = AureaNexoWorldData.GetCityAssetSlots()
                .Where(s => s.Category == AureaNexoAssetCategory.Npc)
                .ToList();
            var interiorNpcSlots = AureaNexoWorldData.GetInteriorHostNpcSpecs();
            Assert.AreEqual(2, exteriorNpcSlots.Count, "Áurea-Nexo deve possuir exatamente 2 NPCs externos na praça.");
            Assert.AreEqual(12, interiorNpcSlots.Count, "Áurea-Nexo deve possuir exatamente 12 NPCs exclusivos de interior.");

            var npcSlots = exteriorNpcSlots.Concat(interiorNpcSlots).ToList();
            Assert.AreEqual(14, npcSlots.Count, "Áurea-Nexo deve possuir exatamente 14 NPCs canônicos (2 externos + 12 internos).");
            Assert.AreEqual(14, npcSlots.Select(s => s.SlotId).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                "Os 14 SlotIds de NPC devem ser únicos entre exterior e interior.");

            var seenPortraits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in npcSlots)
            {
                string portraitId = AureaNexoRuntimeController.ResolveNpcPortraitId(spec.SlotId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(portraitId), $"Retrato vazio para {spec.SlotId}");
                Assert.IsTrue(seenPortraits.Add(portraitId), $"Retrato duplicado entre NPCs de Áurea-Nexo: {portraitId} em {spec.SlotId}");

                var tex = CharacterPortraitView.LoadPreferred(portraitId);
                Assert.IsNotNull(tex, $"Cutout portrait não encontrado em Resources para {spec.SlotId} ({portraitId}).");

                var linesPt = AureaNexoRuntimeController.BuildNpcDialogueLines(spec, "Kael", GameLanguage.BR);
                var linesEn = AureaNexoRuntimeController.BuildNpcDialogueLines(spec, "Kael", GameLanguage.EN);
                Assert.AreEqual(3, linesPt.Count, $"Diálogo PT de {spec.SlotId} deve ter 3 falas.");
                Assert.AreEqual(3, linesEn.Count, $"Diálogo EN de {spec.SlotId} deve ter 3 falas.");

                Assert.AreEqual(PartyDialogueBoxPanel.ValeriusStoryPortraitKey, linesPt[0].PortraitKey);
                Assert.AreEqual("hero", linesPt[1].PortraitKey);
                Assert.AreEqual("Kael", linesPt[1].Speaker);
                Assert.AreEqual(PartyDialogueBoxPanel.ValeriusStoryPortraitKey, linesPt[2].PortraitKey);

                for (int i = 0; i < 3; i++)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(linesPt[i].Text), $"Fala PT {i} vazia em {spec.SlotId}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(linesEn[i].Text), $"Fala EN {i} vazia em {spec.SlotId}");
                    Assert.AreNotEqual(linesPt[i].Text, linesEn[i].Text, $"Fala {i} de {spec.SlotId} não está bilíngue PT vs EN.");
                }
            }
        }

        [Test]
        public void AureaNexoNpcDialoguePanel_OpensAdvancesSkipsAndClearsInputGate()
        {
            var host = new GameObject("TestAureaDialogueHost");
            try
            {
                var ctrl = host.AddComponent<AureaNexoRuntimeController>();
                ctrl.InitializeHub(new GameSession());

                Assert.IsTrue(ctrl.OpenNpcDialogueBySlotId("Npc_Plaza_Guide_E"));
                Assert.IsTrue(ctrl.IsNpcDialogueOpen);
                Assert.IsTrue(PartyUiInputGate.IsBlocking, "PartyUiInputGate deve bloquear movimento enquanto diálogo NPC está aberto.");

                // Avança todas as 3 falas (CompleteTyping + Advance para cada linha)
                for (int step = 0; step < 6 && ctrl.IsNpcDialogueOpen; step++)
                    ctrl.AdvanceNpcDialogue();

                Assert.IsFalse(ctrl.IsNpcDialogueOpen);
                Assert.IsFalse(PartyUiInputGate.IsBlocking, "Fechar diálogo deve liberar PartyUiInputGate.");

                // Almirante Kora + Skip via [ESC] fecha limpo sem descarregar cena nem vazar gate
                Assert.IsTrue(ctrl.OpenNpcDialogueBySlotId("Npc_DockAdmiral_Starport"));
                Assert.IsTrue(ctrl.IsNpcDialogueOpen);
                ctrl.SkipNpcDialogue();
                Assert.IsFalse(ctrl.IsNpcDialogueOpen);
                Assert.IsFalse(PartyUiInputGate.IsBlocking);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void GameAudioManager_RegistersAureaNexoTrack_AndLoadsLoopingStereoOggAsset()
        {
            Assert.AreEqual("bgm_aurea_nexo", GameAudioManager.GetBgmFileStem(GameBgmTrack.AureaNexo));
            Assert.AreEqual("Audio/BGM/bgm_aurea_nexo", GameAudioManager.GetBgmResourcePath(GameBgmTrack.AureaNexo));
            Assert.IsFalse(string.IsNullOrWhiteSpace(GameAudioManager.GetTrackTitle(GameBgmTrack.AureaNexo)));
            Assert.IsFalse(string.IsNullOrWhiteSpace(GameAudioManager.GetTrackSubtitle(GameBgmTrack.AureaNexo)));
            Assert.IsTrue(GameAudioManager.HasOfficialAudioAsset(GameBgmTrack.AureaNexo),
                "bgm_aurea_nexo.ogg deve existir em Resources/Audio/BGM/ com .ogg.meta válido.");

            var clip = Resources.Load<AudioClip>("Audio/BGM/bgm_aurea_nexo");
            Assert.IsNotNull(clip, "AudioClip bgm_aurea_nexo não carregou via Resources.Load.");
            Assert.GreaterOrEqual(clip.length, 30f, "Trilha de Áurea-Nexo deve ter >= 30s.");
            Assert.AreEqual(2, clip.channels, "Trilha de Áurea-Nexo deve ser estéreo.");
            Assert.AreEqual(44100, clip.frequency, "Trilha de Áurea-Nexo deve ser 44.1 kHz.");
        }
    }
}
