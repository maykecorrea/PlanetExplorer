using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.NoZero;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class NoZeroPhase4Tests
    {
        [Test]
        public void WalkableFloor_ConnectsAllFourZonesContinuouslyWithoutGaps()
        {
            // Spawn inicial em 04a Praça dos 11 Minutos (Y = 0.0m)
            float ySpawn = NoZeroWorldData.SampleWalkableFloorY(
                NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhável.");
            Assert.AreEqual(0f, ySpawn, 0.01f);

            // Eixo Sul -> Norte: 04a -> Ponte Central -> Nexus -> Viaduto -> Antecâmara -> Arena do Pêndulo Temporal
            for (float z = -174f; z <= 184f; z += 4f)
            {
                NoZeroWorldData.SampleWalkableFloorY(0f, z, out bool ok);
                Assert.IsTrue(ok, $"Eixo principal Sul->Norte interrompido em (0, {z}).");
            }

            // Nexus -> Oeste até o coração da Avenida dos Reflexos (04b) e Torres Grave/Média
            for (float x = 0f; x >= -164f; x -= 4f)
            {
                NoZeroWorldData.SampleWalkableFloorY(x, 0f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Oeste para 04b Avenida dos Reflexos interrompido em ({x}, 0).");
            }
            for (float z = -48f; z <= 48f; z += 4f)
            {
                NoZeroWorldData.SampleWalkableFloorY(-134f, z, out bool ok);
                Assert.IsTrue(ok, $"Avenida Norte-Sul dos Reflexos interrompida em (-134, {z}).");
            }

            // Nexus -> Leste até a Bastilha dos Servidores (04c) e Torre Aguda / Paladino Abissal
            for (float x = 0f; x <= 164f; x += 4f)
            {
                NoZeroWorldData.SampleWalkableFloorY(x, 0f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Leste para 04c Bastilha dos Servidores interrompido em ({x}, 0).");
            }
            for (float z = -48f; z <= 52f; z += 4f)
            {
                NoZeroWorldData.SampleWalkableFloorY(138f, z, out bool ok);
                Assert.IsTrue(ok, $"Corredor Norte-Sul da Bastilha dos Servidores interrompido em (138, {z}).");
            }

            // Classificação canônica das 4 zonas
            Assert.AreEqual(NoZeroZoneId.Zone04a_PracaOnzeMinutos, NoZeroWorldData.ClassifyZone(0f, -158f));
            Assert.AreEqual(NoZeroZoneId.Zone04b_AvenidaDosReflexos, NoZeroWorldData.ClassifyZone(-140f, 6f));
            Assert.AreEqual(NoZeroZoneId.Zone04c_BastilhaServidores, NoZeroWorldData.ClassifyZone(138f, 0f));
            Assert.AreEqual(NoZeroZoneId.Zone04d_TorreMetronomo, NoZeroWorldData.ClassifyZone(0f, 150f));
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromSouthPlazaToNorthMetronome()
        {
            var spawns = NoZeroWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 18);

            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                NoZeroWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhável ({s.PosX}, {s.PosZ}).");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            double avg04a = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04a_PracaOnzeMinutos).Average(e => e.Level);
            double avg04b = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04b_AvenidaDosReflexos).Average(e => e.Level);
            double avg04c = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04c_BastilhaServidores).Average(e => e.Level);
            double avg04d = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04d_TorreMetronomo).Average(e => e.Level);

            Assert.Less(avg04a, avg04b, "04b deve ter nível médio maior que 04a.");
            Assert.Less(avg04b, avg04c, "04c deve ter nível médio maior que 04b.");
            Assert.Less(avg04c, avg04d, "04d deve ter nível médio maior que 04c.");

            var miniBoss = spawns.Single(e => e.IsMiniBoss);
            Assert.AreEqual(NoZeroIds.AbyssalPaladinSpeciesId, miniBoss.SpeciesId);
            Assert.AreEqual(42, miniBoss.Level);

            var finalBoss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(NoZeroIds.PrismArchitectBossId, finalBoss.SpeciesId);
            Assert.AreEqual(44, finalBoss.Level);
        }

        [Test]
        public void WorldAssetSlots_AllFallbacksExist_AndInteractablesPassVisualGuard()
        {
            var slots = NoZeroWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 65);

            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Nó-Zero: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.FallbackResourcePath}");
                if (s.IsInteractable)
                {
                    Assert.Less(s.ExpectedSizeX, 24f, $"Interagível excede 24m em X: {s.SlotId}");
                    Assert.Less(s.ExpectedSizeZ, 24f, $"Interagível excede 24m em Z: {s.SlotId}");
                }
            }

            var host = new GameObject("TestNoZeroSlotsHost");
            try
            {
                var loader = new NoZeroAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 4ª Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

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
        public void ProgressSerialization_AndThirdWaySymphonyUnlock_WorkDeterministically()
        {
            var p = new NoZeroProgress();
            Assert.IsFalse(p.SymphonySolved);
            Assert.IsFalse(p.CanChooseThirdWay);
            Assert.IsFalse(p.CanOpenMetronomeGate);

            p.IntroSeen = true;
            p.RheaRecruited = true;
            p.FrequencyLowTuned = true;
            p.FrequencyMidTuned = true;
            Assert.AreEqual(2, p.FrequenciesTunedCount);
            Assert.IsFalse(p.CanChooseThirdWay);

            p.FrequencyHighTuned = true;
            Assert.AreEqual(3, p.FrequenciesTunedCount);
            Assert.IsTrue(p.SymphonySolved);
            Assert.IsTrue(p.CanChooseThirdWay);
            Assert.IsTrue(p.CanOpenMetronomeGate);

            p.DilemmaChoice = NoZeroDilemmaChoice.ThirdWaySurgicalDissonance;
            Assert.IsTrue(p.IsSolenneSaved);
            Assert.AreEqual(1.0f, p.BossHpMultiplier, 0.001f);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.MetronomeGateOpened = true;
            p.PaladinMiniBossDefeated = true;
            p.SentinelBossDefeated = true;
            p.CrystalClaimed = true;
            p.OpenedChests.Add(NoZeroIds.SuperChest04Metronome);
            p.ActivatedCheckpoints.Add(NoZeroIds.Checkpoint03Metronome);

            string raw = p.ToSaveString();
            var restored = NoZeroProgress.FromSaveString(raw);
            Assert.IsTrue(restored.RheaRecruited);
            Assert.IsTrue(restored.SymphonySolved);
            Assert.AreEqual(NoZeroDilemmaChoice.ThirdWaySurgicalDissonance, restored.DilemmaChoice);
            Assert.IsTrue(restored.PaladinMiniBossDefeated);
            Assert.IsTrue(restored.SentinelBossDefeated);
            Assert.IsTrue(restored.CrystalClaimed);
            Assert.IsTrue(restored.OpenedChests.Contains(NoZeroIds.SuperChest04Metronome));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(NoZeroIds.Checkpoint03Metronome));
        }

        [Test]
        public void GameSession_CompleteChapter04NoZero_IsIdempotent_GrantsCrystalAndRecruitsRheaWithUniqueWeapon()
        {
            var session = new GameSession(7742);

            var rhea = session.EnsureRheaVossInPlayerSquad();
            Assert.IsNotNull(rhea);
            Assert.AreEqual(NoZeroIds.RheaUniqueWeaponId, rhea.EquippedWeaponId);
            Assert.IsNotNull(ItemCatalog.Get(NoZeroIds.RheaUniqueWeaponId));
            Assert.IsNotNull(ItemCatalog.Get(NoZeroIds.BossUniqueItemId));
            Assert.IsTrue(BossUniqueItemRules.IsBossExclusive(NoZeroIds.BossUniqueItemId));

            session.CompleteChapter04NoZero(out bool firstGrant);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter04Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 5);
            Assert.IsTrue(session.Inventory.GetCount(NoZeroIds.DestinyCrystalItemId) >= 1
                       || session.Inventory.GetCount(NoZeroIds.DestinyCrystalLegacyOreId) >= 1);

            session.CompleteChapter04NoZero(out bool secondGrant);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente e não duplicar Cristal 4/7.");
        }

        [Test]
        public void OrbitalAndAtlasRouting_RecognizeNoZeroAsPlayableChapterIVPlanet()
        {
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsNoZeroPlanetId("planet_cristal"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsNoZeroPlanetId("planet_no_zero"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_cristal"));

            var desc = StarMapAtlasRules.Describe("planet_cristal", "Nó-Zero", english: false);
            Assert.AreEqual("Nó-Zero", desc.DisplayName);
            Assert.AreEqual("CAP. IV", desc.ChapterLabel);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_no_zero"),
                "Arte de loading oficial loading_no_zero.jpg deve estar presente.");
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/BGM/bgm_no_zero"),
                "Trilha BGM oficial bgm_no_zero.ogg deve estar presente.");
        }
    }
}
