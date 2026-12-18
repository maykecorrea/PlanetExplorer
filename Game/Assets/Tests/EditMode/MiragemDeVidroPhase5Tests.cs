using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.MiragemDeVidro;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class MiragemDeVidroPhase5Tests
    {
        [Test]
        public void WalkableFloor_ConnectsAllFourZonesContinuouslyWithoutGaps()
        {
            // Spawn inicial em 05a Ponte de Correntes (Y = 0.0m)
            float ySpawn = MiragemWorldData.SampleWalkableFloorY(
                MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhável.");
            Assert.AreEqual(0f, ySpawn, 0.01f);

            // Eixo Sul -> Norte: 05a -> Ponte Central -> Claustro -> Viaduto de Prisma -> Antecâmara -> Arena do Oráculo
            for (float z = -180f; z <= 186f; z += 4f)
            {
                MiragemWorldData.SampleWalkableFloorY(0f, z, out bool ok);
                Assert.IsTrue(ok, $"Eixo principal Sul->Norte interrompido em (0, {z}).");
            }

            // Claustro -> Oeste até o coração do Pátio do Tabuleiro (05b)
            for (float x = 0f; x >= -170f; x -= 4f)
            {
                MiragemWorldData.SampleWalkableFloorY(x, 4f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Oeste para 05b Pátio do Tabuleiro interrompido em ({x}, 4).");
            }
            for (float z = -50f; z <= 54f; z += 4f)
            {
                MiragemWorldData.SampleWalkableFloorY(-130f, z, out bool ok);
                Assert.IsTrue(ok, $"Pátio Norte-Sul do Tabuleiro interrompido em (-130, {z}).");
            }

            // Claustro -> Leste até a Nave da Cripta Branca (05c)
            for (float x = 0f; x <= 170f; x += 4f)
            {
                MiragemWorldData.SampleWalkableFloorY(x, 4f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Leste para 05c Cripta Branca interrompido em ({x}, 4).");
            }
            for (float z = -50f; z <= 56f; z += 4f)
            {
                MiragemWorldData.SampleWalkableFloorY(144f, z, out bool ok);
                Assert.IsTrue(ok, $"Nave Norte-Sul da Cripta Branca interrompida em (144, {z}).");
            }

            // Classificação canônica das 4 zonas
            Assert.AreEqual(MiragemZoneId.Zone05a_PonteDeCorrentes, MiragemWorldData.ClassifyZone(0f, -162f));
            Assert.AreEqual(MiragemZoneId.Zone05b_PatioDoTabuleiro, MiragemWorldData.ClassifyZone(-130f, 4f));
            Assert.AreEqual(MiragemZoneId.Zone05c_CriptaBranca, MiragemWorldData.ClassifyZone(144f, 8f));
            Assert.AreEqual(MiragemZoneId.Zone05d_LabirintoPsiquico, MiragemWorldData.ClassifyZone(0f, 150f));
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromSouthChainsToNorthOracleArena()
        {
            var spawns = MiragemWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 16);

            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                MiragemWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhável ({s.PosX}, {s.PosZ}).");
                Assert.AreEqual(s.Zone, MiragemWorldData.ClassifyZone(s.PosX, s.PosZ),
                    $"Inimigo {s.SpawnId} fora da zona declarada {s.Zone}.");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            double avg05a = spawns.Where(e => e.Zone == MiragemZoneId.Zone05a_PonteDeCorrentes).Average(e => e.Level);
            double avg05b = spawns.Where(e => e.Zone == MiragemZoneId.Zone05b_PatioDoTabuleiro).Average(e => e.Level);
            double avg05c = spawns.Where(e => e.Zone == MiragemZoneId.Zone05c_CriptaBranca).Average(e => e.Level);
            double avg05d = spawns.Where(e => e.Zone == MiragemZoneId.Zone05d_LabirintoPsiquico).Average(e => e.Level);

            Assert.Less(avg05a, avg05b, "05b deve ter nível médio maior que 05a.");
            Assert.Less(avg05b, avg05c, "05c deve ter nível médio maior que 05b.");
            Assert.Less(avg05c, avg05d, "05d deve ter nível médio maior que 05c.");

            var miniBoss = spawns.Single(e => e.IsMiniBoss);
            Assert.AreEqual(MiragemIds.OracleSphinxMiniBossId, miniBoss.SpeciesId);
            Assert.AreEqual(65, miniBoss.Level);

            var finalBoss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(MiragemIds.PsychicParasiteBossId, finalBoss.SpeciesId);
            Assert.AreEqual(68, finalBoss.Level);
        }

        [Test]
        public void WorldAssetSlots_AllFallbacksExist_AndInteractablesPassVisualGuard()
        {
            var slots = MiragemWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 65);

            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Miragem de Vidro: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.FallbackResourcePath}");
                if (s.IsInteractable)
                {
                    Assert.Less(s.ExpectedSizeX, 24f, $"Interagível excede 24m em X: {s.SlotId}");
                    Assert.Less(s.ExpectedSizeZ, 24f, $"Interagível excede 24m em Z: {s.SlotId}");
                }
            }

            var host = new GameObject("TestMiragemSlotsHost");
            try
            {
                var loader = new MiragemAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 5ª Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

                foreach (var pop in report.Slots)
                {
                    if (!pop.Spec.IsInteractable) continue;
                    var check = InteractableVisualGuard.CheckOwnVisual(pop.RootObject, requireActive: false);
                    Assert.IsTrue(check.Ok,
                        $"Slot interagível {pop.Spec.SlotId} falhou no InteractableVisualGuard: {check.Reason}");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ProgressSerialization_AndThirdWayChessUnlock_WorkDeterministically()
        {
            var p = new MiragemProgress();
            Assert.IsFalse(p.ChessPuzzleSolved);
            Assert.IsFalse(p.CanChooseThirdWay);
            Assert.IsFalse(p.CanOpenLabyrinthSeal);

            p.IntroSeen = true;
            p.LucienRecruited = true;
            p.ChessRookInverted = true;
            p.ChessBishopInverted = true;
            Assert.AreEqual(2, p.ChessPiecesInvertedCount);
            Assert.IsFalse(p.CanChooseThirdWay);

            p.ChessKingInverted = true;
            Assert.AreEqual(3, p.ChessPiecesInvertedCount);
            Assert.IsTrue(p.ChessPuzzleSolved);
            Assert.IsTrue(p.CanChooseThirdWay);
            Assert.IsTrue(p.CanOpenLabyrinthSeal);

            p.DilemmaChoice = MiragemDilemmaChoice.ThirdWaySynapticCut;
            Assert.IsTrue(p.IsElienSaved);
            Assert.AreEqual(1.0f, p.BossHpMultiplier, 0.001f);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.LabyrinthSealOpened = true;
            p.SphinxMiniBossDefeated = true;
            p.ParasiteBossDefeated = true;
            p.OpenedChests.Add(MiragemIds.SuperChest04Labyrinth);
            p.ActivatedCheckpoints.Add(MiragemIds.Checkpoint03Crypt);

            string raw = p.ToSaveString();
            var restored = MiragemProgress.FromSaveString(raw);
            Assert.IsTrue(restored.LucienRecruited);
            Assert.IsTrue(restored.ChessPuzzleSolved);
            Assert.AreEqual(MiragemDilemmaChoice.ThirdWaySynapticCut, restored.DilemmaChoice);
            Assert.IsTrue(restored.SphinxMiniBossDefeated);
            Assert.IsTrue(restored.ParasiteBossDefeated);
            Assert.IsTrue(restored.OpenedChests.Contains(MiragemIds.SuperChest04Labyrinth));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(MiragemIds.Checkpoint03Crypt));
        }

        [Test]
        public void GameSession_CompleteChapter05MiragemDeVidro_IsIdempotent_GrantsCrystalAndRecruitsLucienWithUniqueRapier()
        {
            var session = new GameSession(7742);

            var lucien = session.EnsureLucienVeyInPlayerSquad();
            Assert.IsNotNull(lucien);
            Assert.AreEqual(MiragemIds.LucienUniqueWeaponId, lucien.EquippedWeaponId);
            Assert.IsNotNull(ItemCatalog.Get(MiragemIds.LucienUniqueWeaponId));
            Assert.IsNotNull(ItemCatalog.Get(MiragemIds.BossUniqueItemId));
            Assert.IsTrue(BossUniqueItemRules.IsBossExclusive(MiragemIds.BossUniqueItemId));

            session.CompleteChapter05MiragemDeVidro(out bool firstGrant);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter05Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 6);
            Assert.IsTrue(session.Inventory.GetCount(MiragemIds.DestinyCrystalItemId) >= 1
                       || session.Inventory.GetCount(MiragemIds.DestinyCrystalLegacyOreId) >= 1);

            session.CompleteChapter05MiragemDeVidro(out bool secondGrant);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente e não duplicar Cristal 5/7.");
        }

        [Test]
        public void OrbitalAndAtlasRouting_RecognizeMiragemDeVidroAsPlayableChapterVPlanet()
        {
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMiragemPlanetId("planet_duna"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMiragemPlanetId("planet_miragem_vidro"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_duna"));

            var desc = StarMapAtlasRules.Describe("planet_duna", "Miragem de Vidro", english: false);
            Assert.AreEqual("Miragem de Vidro", desc.DisplayName);
            Assert.AreEqual("CAP. V", desc.ChapterLabel);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_miragem_vidro"),
                "Arte de loading oficial loading_miragem_vidro.jpg deve estar presente.");
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/BGM/bgm_miragem_vidro"),
                "Trilha BGM oficial bgm_miragem_vidro.ogg deve estar presente.");
        }
    }
}
