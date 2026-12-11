using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Valida o fechamento completo da Fase 2 (Vael-Mora): persistência de progresso em save/load,
    /// conclusão do Capítulo II + Fragmento 2/7 (Cristal da Chama Solar), diálogo final Cena7VitoriaVael,
    /// retorno livre via nave/portal de extração (com trava visual 3D INTERACTABLE_VISUAL_GUARD),
    /// ícones reais 2D sem item_mock_white, UVs PBR e silhueta do Rei Glob Titã 12x.
    /// </summary>
    public class VaelMoraPhase2CompletionTests
    {
        [Test]
        public void VaelMoraProgress_FinaleFlags_RoundTripCleanly()
        {
            var pr = new VaelMoraProgress();
            pr.ActivateScanner();
            pr.AureliaRecruited = true;
            pr.ApplyTempleSolved();
            pr.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.ConvencidoEmPaz);
            pr.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            pr.ResolveGuardian(VaelMoraGuardian.SlimeCosmico, GuardianOutcome.VencidoEmCombate);
            pr.TryInsertKey(VaelMoraGuardian.GiganteArvore);
            pr.TryInsertKey(VaelMoraGuardian.SerpenteTresCabecas);
            pr.TryInsertKey(VaelMoraGuardian.SlimeCosmico);
            Assert.IsTrue(pr.TryOpenGate());
            Assert.IsTrue(pr.MarkVaelDefeated(), "primeira derrota de Vael retorna true");
            Assert.IsFalse(pr.MarkVaelDefeated(), "segunda chamada é idempotente");

            string raw = pr.ToSaveString();
            var restored = VaelMoraProgress.FromSaveString(raw);
            Assert.IsTrue(restored.VaelDefeated);
            Assert.IsTrue(restored.Chapter02Completed);
            Assert.IsTrue(restored.DestinyCrystalClaimed);
            Assert.IsTrue(restored.GateOpened);
            Assert.IsTrue(restored.AureliaRecruited);
            Assert.AreEqual(GuardianOutcome.ConvencidoEmPaz, restored.GiganteArvore);
            Assert.AreEqual(GuardianOutcome.ConvencidoEmPaz, restored.Serpente);
            Assert.AreEqual(GuardianOutcome.VencidoEmCombate, restored.Slime);
        }

        [Test]
        public void CoreStateMachines_RestoreCleanlyFromSavedProgress()
        {
            var temple = new TemplePendulumPuzzle();
            temple.RestoreFromProgress(ringAwakened: true, firstShiftSeen: true, solved: true);
            Assert.IsTrue(temple.Time.Awakened);
            Assert.IsTrue(temple.Solved);
            Assert.IsFalse(temple.DefenseActive);

            var tree = new GiantTreeEncounter();
            tree.RestoreFromOutcome(GuardianOutcome.ConvencidoEmPaz);
            Assert.IsTrue(tree.IsResolved);
            Assert.AreEqual(GuardianOutcome.ConvencidoEmPaz, tree.Outcome);

            var serpent = new SerpentBossFight();
            serpent.RestoreFromOutcome(GuardianOutcome.VencidoEmCombate);
            Assert.IsTrue(serpent.IsResolved);
            Assert.AreEqual(GuardianOutcome.VencidoEmCombate, serpent.Outcome);
            Assert.AreEqual(0, serpent.Hp);

            var prisms = new RuinsPrismPuzzle();
            prisms.RestoreSolved();
            Assert.IsTrue(prisms.Solved);
        }

        [Test]
        public void GameSession_CompleteChapter02_PersistsInSaveRepository_AndGrantsCrystal2Idempotently()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_vaelmora_p2_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var session = new GameSession();
                session.ConfigureNewGameHero("Aelira", isFemale: true);
                session.CompletePrologueAndLaunchChapter01();
                session.CompleteChapter01AndBoardMotherShip();

                var progress = new VaelMoraProgress();
                progress.ActivateScanner();
                progress.AureliaRecruited = true;
                progress.ApplyTempleSolved();
                progress.MarkVaelDefeated();
                session.SaveVaelMoraProgress(progress.ToSaveString());

                int goldBefore = session.Inventory.Gold;
                int dustBefore = session.CrystalDust;

                var first = session.CompleteChapter02VaelMora(out bool newlyGranted);
                Assert.IsTrue(first.Ok);
                Assert.IsTrue(newlyGranted, "Fragmento 2/7 (Cristal da Chama Solar) deve ser concedido na 1ª conclusão");
                Assert.IsTrue(session.Journey.Chapter02Completed);
                Assert.AreEqual(1, session.Inventory.GetCount(VaelMoraIds.DestinyCrystalItemId));
                Assert.Greater(session.Inventory.Gold, goldBefore);
                Assert.Greater(session.CrystalDust, dustBefore);

                int goldAfterFirst = session.Inventory.Gold;
                int dustAfterFirst = session.CrystalDust;
                session.CompleteChapter02VaelMora(out bool secondGranted);
                Assert.IsFalse(secondGranted, "Cristal do Destino 2/7 é único e idempotente");
                Assert.AreEqual(1, session.Inventory.GetCount(VaelMoraIds.DestinyCrystalItemId));
                Assert.AreEqual(goldAfterFirst, session.Inventory.Gold, "recompensas de 1ª conclusão não duplicam");
                Assert.AreEqual(dustAfterFirst, session.CrystalDust);

                var repo = new LocalJsonSaveRepository(tempDir);
                Assert.IsTrue(repo.SaveToSlot(session, 1, "Vael-Mora — Arena Cósmica (Concluída)"));

                var loaded = new GameSession();
                Assert.IsTrue(repo.LoadFromSlot(loaded, 1));
                Assert.IsTrue(loaded.Journey.Chapter02Completed, "Chapter02Completed deve persistir no save");
                Assert.IsFalse(string.IsNullOrWhiteSpace(loaded.VaelMoraProgressSerialized));
                Assert.AreEqual(1, loaded.Inventory.GetCount(VaelMoraIds.DestinyCrystalItemId));

                var restoredVm = VaelMoraProgress.FromSaveString(loaded.VaelMoraProgressSerialized);
                Assert.IsTrue(restoredVm.VaelDefeated);
                Assert.IsTrue(restoredVm.Chapter02Completed);
                Assert.IsTrue(restoredVm.TempleSolved);
                Assert.IsTrue(restoredVm.AureliaRecruited);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void DialogueAndItems_Cena7AndRealIcons_NoMockWhitePlaceholders()
        {
            Assert.IsNotNull(VaelMoraDialogueCatalog.Cena7VitoriaVael);
            Assert.GreaterOrEqual(VaelMoraDialogueCatalog.Cena7VitoriaVael.Lines.Count, 3);
            Assert.IsTrue(VaelMoraDialogueCatalog.AllScenes().Contains(VaelMoraDialogueCatalog.Cena7VitoriaVael));

            foreach (var key in new[]
            {
                "vaelmora.ui.board_ship",
                "vaelmora.ui.arena_return_portal",
                "vaelmora.ui.chapter2_complete",
                "vaelmora.obj.vael_defeated"
            })
            {
                Assert.AreNotEqual(key, VaelMoraDialogueCatalog.UiText(key, GameLanguage.BR), key);
                Assert.AreNotEqual(key, VaelMoraDialogueCatalog.UiText(key, GameLanguage.EN), key);
            }

            string resourcesRoot = Path.Combine(Application.dataPath, "Resources");
            var itemIds = new[]
            {
                VaelMoraIds.AnelDimensionalItemId,
                VaelMoraIds.MemoriaIntactaAnuItemId,
                VaelMoraIds.ChaveGiganteArvoreItemId,
                VaelMoraIds.ChaveSerpenteItemId,
                VaelMoraIds.ChaveSlimeItemId,
                VaelMoraIds.NucleoCascaDeVidroItemId,
                VaelMoraIds.EscamaTrifasicaItemId,
                VaelMoraIds.AmostraPlasmaEstelarItemId,
                VaelMoraIds.AmuletoCorrenteAbissalItemId,
                VaelMoraIds.CristalCianoItemId
            };

            foreach (var id in itemIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ThumbnailResourcePath), id);
                StringAssert.DoesNotContain("item_mock_white", def.ThumbnailResourcePath, id);

                string dir = Path.Combine(resourcesRoot, Path.GetDirectoryName(def.ThumbnailResourcePath) ?? "");
                string fileStem = Path.GetFileName(def.ThumbnailResourcePath);
                bool exists = Directory.Exists(dir) && Directory.GetFiles(dir, fileStem + ".*").Any(f => !f.EndsWith(".meta"));
                Assert.IsTrue(exists, $"Ícone 2D real não encontrado para {id}: {def.ThumbnailResourcePath}");
            }

            foreach (var slot in VaelMoraAssetSlots.All)
            {
                if (slot.Kind == AssetSlotKind.Icone2D)
                    StringAssert.DoesNotContain("item_mock_white", slot.Fallback, slot.Id);
            }
        }

        [Test]
        public void WorldBuilder_ReturnInteractablesHave3DVisuals_AndGlobTitanBackdropAndTerrainUvsExist()
        {
            var root = new GameObject("VM_Phase2_Completion_Test");
            try
            {
                var w = VaelMoraWorldBuilder.Build(root.transform);

                // 1) Terreno PBR tem UVs preenchidas
                var ground = w.SurfaceRoot.Find("Ground_Terrain_Greybox");
                Assert.IsNotNull(ground);
                var gMesh = ground.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(gMesh.vertexCount, gMesh.uv.Length, "VM_Ground deve possuir UVs para texturas PBR");

                // 2) Interagível [F] Voltar para a Nave-Mãe possui modelo 3D renderizável (INTERACTABLE_VISUAL_GUARD)
                var interactables = w.GetComponentsInChildren<VaelMoraInteractable>(true);
                var shipReturn = interactables.FirstOrDefault(it => it.Kind == VmInteractKind.BoardLandingShip);
                Assert.IsNotNull(shipReturn, "Nave pousada deve possuir interação BoardLandingShip");
                Assert.IsTrue(shipReturn.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled),
                    "BoardLandingShip deve possuir Renderer 3D visível (INTERACTABLE_VISUAL_GUARD)");

                // 3) Portal de Extração da Arena de Vael existe, começa inativo e possui visual 3D renderizável
                Assert.IsNotNull(w.ArenaVictoryReturnPortal, "ArenaVictoryReturnPortal deve ser construído");
                Assert.IsFalse(w.ArenaVictoryReturnPortal.gameObject.activeSelf, "Portal de vitória só ativa após derrotar Vael");
                var arenaReturn = w.ArenaVictoryReturnPortal.GetComponent<VaelMoraInteractable>();
                Assert.IsNotNull(arenaReturn);
                Assert.AreEqual(VmInteractKind.ArenaVictoryReturn, arenaReturn.Kind);
                Assert.IsTrue(w.ArenaVictoryReturnPortal.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled),
                    "ArenaVictoryReturnPortal deve possuir visual 3D renderizável (INTERACTABLE_VISUAL_GUARD)");

                // 4) Silhueta Titã 12x do Rei Glob existe no plano profundo, começa inativa e não tem colisores
                Assert.IsNotNull(w.GlobTitanBackdrop, "GlobTitanBackdrop deve ser construído");
                Assert.IsFalse(w.GlobTitanBackdrop.activeSelf, "GlobTitanBackdrop só ativa na Forma 2");
                Assert.AreEqual(0, w.GlobTitanBackdrop.GetComponentsInChildren<Collider>(true).Length, "GlobTitanBackdrop não deve ter colisores");
                Assert.Greater(w.GlobTitanBackdrop.transform.localPosition.z, VaelMoraWorldBuilder.GlobMidZ + 5f);
                Assert.Less(w.GlobTitanBackdrop.transform.localPosition.z, VaelMoraWorldBuilder.GlobFarZ);

                // 5) Checkpoint 3D (Monólito Cósmico) instalado dentro da casa hexagonal das Ruínas Afundadas (307, 250)
                Assert.IsNotNull(w.RuinsHouseCheckpoint, "Checkpoint dentro da casa das Ruínas deve ser construído");
                var houseCp = w.RuinsHouseCheckpoint.GetComponent<VaelMoraInteractable>();
                Assert.IsNotNull(houseCp, "Checkpoint da casa das Ruínas deve possuir VaelMoraInteractable");
                Assert.AreEqual(VmInteractKind.Checkpoint, houseCp.Kind);
                Assert.AreEqual(VaelMoraWorldBuilder.RuinsHouseCheckpointId, houseCp.Id);
                Assert.AreEqual(VaelMoraLayout.RuinsHouseCheckpoint.X, w.RuinsHouseCheckpoint.position.x, 0.05f);
                Assert.AreEqual(VaelMoraLayout.RuinsHouseCheckpoint.Z, w.RuinsHouseCheckpoint.position.z, 0.05f);
                float expectedFloorY = VaelMoraWorldBuilder.TerrainHeight(VaelMoraLayout.RuinsHouseCheckpoint.X, VaelMoraLayout.RuinsHouseCheckpoint.Z)
                    + VaelMoraWorldBuilder.RuinsHouseFloorOffsetY;
                Assert.AreEqual(expectedFloorY, w.RuinsHouseCheckpoint.position.y, 0.05f, "Monólito deve assentar rente ao piso interno de pedra da casa");
                Assert.IsTrue(w.RuinsHouseCheckpoint.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled),
                    "Checkpoint dentro da casa deve possuir Renderer 3D visível (INTERACTABLE_VISUAL_GUARD)");
                var floorCollider = w.SurfaceRoot.Find("Zone3_RuinasAfundadas/RuinsHouse_FloorCollider");
                Assert.IsNotNull(floorCollider, "Casa das Ruínas deve possuir colisor de piso caminhável para não afundar o herói");
                Assert.IsNotNull(floorCollider.GetComponent<BoxCollider>());
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
