using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.SelvaVyr;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SelvaVyrPhase6Tests
    {
        [Test]
        public void WalkableFloor_ConnectsAllFourZonesContinuouslyWithoutGaps()
        {
            // Spawn inicial em 06a Pântano de Esporos (Y = 0.0m)
            float ySpawn = SelvaVyrWorldData.SampleWalkableFloorY(
                SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhável.");
            Assert.AreEqual(0f, ySpawn, 0.01f);
            Assert.IsFalse(SelvaVyrWorldData.IsSurfaceAcidVenomPool(
                SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ),
                "Spawn inicial nunca deve cair dentro de uma poça de veneno ácido.");

            // Eixo Sul -> Norte: 06a -> Ponte Central de Raízes -> Clareira Central -> Viaduto -> Antecâmara -> Arena da Draga
            for (float z = -180f; z <= 184f; z += 4f)
            {
                SelvaVyrWorldData.SampleWalkableFloorY(0f, z, out bool ok);
                Assert.IsTrue(ok, $"Eixo principal Sul->Norte interrompido em (0, {z}).");
            }

            // Clareira Central -> Oeste até 06b Raízes da Copa-Mãe
            for (float x = 0f; x >= -168f; x -= 4f)
            {
                SelvaVyrWorldData.SampleWalkableFloorY(x, 4f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Oeste para 06b Raízes da Copa-Mãe interrompido em ({x}, 4).");
            }
            for (float z = -50f; z <= 56f; z += 4f)
            {
                SelvaVyrWorldData.SampleWalkableFloorY(-134f, z, out bool ok);
                Assert.IsTrue(ok, $"Eixo Norte-Sul de 06b Raízes da Copa-Mãe interrompido em (-134, {z}).");
            }

            // Clareira Central -> Leste até 06c Berçário Dracônico
            for (float x = 0f; x <= 168f; x += 4f)
            {
                SelvaVyrWorldData.SampleWalkableFloorY(x, 6f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Leste para 06c Berçário Dracônico interrompido em ({x}, 6).");
            }
            for (float z = -48f; z <= 54f; z += 4f)
            {
                SelvaVyrWorldData.SampleWalkableFloorY(134f, z, out bool ok);
                Assert.IsTrue(ok, $"Eixo Norte-Sul de 06c Berçário Dracônico interrompido em (134, {z}).");
            }

            // Classificação canônica das 4 zonas
            Assert.AreEqual(SelvaVyrZoneId.Zone06a_PantanoDeEsporos, SelvaVyrWorldData.ClassifyZone(0f, -162f));
            Assert.AreEqual(SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, SelvaVyrWorldData.ClassifyZone(-134f, 4f));
            Assert.AreEqual(SelvaVyrZoneId.Zone06c_BercarioDraconico, SelvaVyrWorldData.ClassifyZone(134f, 6f));
            Assert.AreEqual(SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, SelvaVyrWorldData.ClassifyZone(0f, 148f));

            // Poças de veneno ácido existem na superfície do pântano e protegem quem fica fora delas
            Assert.IsTrue(SelvaVyrWorldData.IsSurfaceAcidVenomPool(-28f, -134f));
            Assert.IsFalse(SelvaVyrWorldData.IsSurfaceAcidVenomPool(-134f, 4f));
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromSporeSwampToDredgeSanctuary()
        {
            var spawns = SelvaVyrWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 16);

            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                SelvaVyrWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhável ({s.PosX}, {s.PosZ}).");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            double avg06a = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06a_PantanoDeEsporos).Average(e => e.Level);
            double avg06b = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06b_RaizesDaCopaMae).Average(e => e.Level);
            double avg06c = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06c_BercarioDraconico).Average(e => e.Level);
            double avg06d = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica).Average(e => e.Level);

            Assert.Less(avg06a, avg06b, "06b deve ter nível médio maior que 06a.");
            Assert.Less(avg06b, avg06c, "06c deve ter nível médio maior que 06b.");
            Assert.Less(avg06c, avg06d, "06d deve ter nível médio maior que 06c.");

            var miniBoss = spawns.Single(e => e.IsMiniBoss);
            Assert.AreEqual(SelvaVyrIds.BioSovereignMiniBossId, miniBoss.SpeciesId);
            Assert.AreEqual(75, miniBoss.Level);

            var finalBoss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(SelvaVyrIds.CorruptedAlchemistBossId, finalBoss.SpeciesId);
            Assert.AreEqual(78, finalBoss.Level);
        }

        [Test]
        public void WorldAssetSlots_AllFallbacksExist_AndInteractablesPassVisualGuard()
        {
            var slots = SelvaVyrWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 65);

            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Selva de Vyr: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.FallbackResourcePath}");
                if (s.IsInteractable)
                {
                    Assert.Less(s.ExpectedSizeX, 24f, $"Interagível excede 24m em X: {s.SlotId}");
                    Assert.Less(s.ExpectedSizeZ, 24f, $"Interagível excede 24m em Z: {s.SlotId}");
                }
            }

            var host = new GameObject("TestSelvaVyrSlotsHost");
            try
            {
                var loader = new SelvaVyrAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 6ª Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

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
        public void ProgressSerialization_AndThirdWayCanopyBreathUnlock_WorkDeterministically()
        {
            var p = new SelvaVyrProgress();
            Assert.IsFalse(p.CanopyBreathSolved);
            Assert.IsFalse(p.CanChooseThirdWay);
            Assert.IsFalse(p.CanOpenDredgeBarrier);

            p.IntroSeen = true;
            p.NyraRecruited = true;
            p.MotherFlowerAlphaPollinated = true;
            p.MotherFlowerBetaPollinated = true;
            Assert.AreEqual(2, p.MotherFlowersPollinatedCount);
            Assert.IsFalse(p.CanChooseThirdWay);

            p.MotherFlowerGammaPollinated = true;
            Assert.AreEqual(3, p.MotherFlowersPollinatedCount);
            Assert.IsTrue(p.CanopyBreathSolved);
            Assert.IsTrue(p.CanChooseThirdWay);
            Assert.IsTrue(p.CanOpenDredgeBarrier);

            p.DilemmaChoice = SelvaVyrDilemmaChoice.ThirdWayContainmentSpores;
            Assert.IsTrue(p.IsCriaAlbinaSaved);
            Assert.AreEqual(1.0f, p.BossHpMultiplier, 0.001f);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.DredgeBarrierOpened = true;
            p.SovereignMiniBossDefeated = true;
            p.AlchemistBossDefeated = true;
            p.CrystalClaimed = true;
            p.OpenedChests.Add(SelvaVyrIds.SuperChest04Dredge);
            p.ActivatedCheckpoints.Add(SelvaVyrIds.Checkpoint03Nursery);

            string raw = p.ToSaveString();
            var restored = SelvaVyrProgress.FromSaveString(raw);
            Assert.IsTrue(restored.IntroSeen);
            Assert.IsTrue(restored.NyraRecruited);
            Assert.IsTrue(restored.CanopyBreathSolved);
            Assert.AreEqual(SelvaVyrDilemmaChoice.ThirdWayContainmentSpores, restored.DilemmaChoice);
            Assert.IsTrue(restored.IsCriaAlbinaSaved);
            Assert.IsTrue(restored.DredgeBarrierOpened);
            Assert.IsTrue(restored.SovereignMiniBossDefeated);
            Assert.IsTrue(restored.AlchemistBossDefeated);
            Assert.IsTrue(restored.CrystalClaimed);
            Assert.IsTrue(restored.OpenedChests.Contains(SelvaVyrIds.SuperChest04Dredge));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(SelvaVyrIds.Checkpoint03Nursery));
        }

        [Test]
        public void GameSession_CompleteChapter06SelvaVyr_IsIdempotent_GrantsCrystalAndRecruitsNyraWithUniqueWeapon()
        {
            var session = new GameSession(7760);

            var nyra = session.EnsureNyraAstriaInPlayerSquad();
            Assert.IsNotNull(nyra);
            Assert.AreEqual(SelvaVyrIds.NyraUniqueWeaponId, nyra.EquippedWeaponId);
            Assert.IsNotNull(ItemCatalog.Get(SelvaVyrIds.NyraUniqueWeaponId));
            Assert.IsNotNull(ItemCatalog.Get(SelvaVyrIds.BossUniqueItemId));
            Assert.IsTrue(BossUniqueItemRules.IsBossExclusive(SelvaVyrIds.BossUniqueItemId));

            session.CompleteChapter06SelvaVyr(out bool firstGrant);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter06Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 7);
            Assert.IsTrue(session.Inventory.GetCount(SelvaVyrIds.DestinyCrystalItemId) >= 1
                       || session.Inventory.GetCount(SelvaVyrIds.DestinyCrystalLegacyOreId) >= 1);

            session.CompleteChapter06SelvaVyr(out bool secondGrant);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente e não duplicar Cristal 6/7.");
        }

        [Test]
        public void OrbitalAndAtlasRouting_RecognizeSelvaVyrAsPlayableChapterVIPlanet()
        {
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsSelvaVyrPlanetId("planet_vyr"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsSelvaVyrPlanetId("planet_selva_vyr"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_vyr"));

            var desc = StarMapAtlasRules.Describe("planet_vyr", "Selva de Vyr", english: false);
            Assert.AreEqual("Selva de Vyr", desc.DisplayName);
            Assert.AreEqual("CAP. VI", desc.ChapterLabel);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_selva_vyr"),
                "Arte de loading oficial loading_selva_vyr.jpg deve estar presente.");
            Assert.IsNotNull(
                Resources.Load<AudioClip>("Audio/BGM/bgm_selva_vyr") ?? Resources.Load<AudioClip>("Audio/BGM/bgm_vaelmora"),
                "Trilha BGM bgm_selva_vyr ou fallback oficial bgm_vaelmora.ogg deve estar presente.");
        }
    }
}
