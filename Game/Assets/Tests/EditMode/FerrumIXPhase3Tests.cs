using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.FerrumIX;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class FerrumIXPhase3Tests
    {
        [Test]
        public void WalkableFloor_ConnectsAllFourZonesContinuouslyWithoutGaps()
        {
            // Spawn inicial em 03a Plataforma Oxidada (Y = 0.0m)
            float ySpawn = FerrumIXWorldData.SampleWalkableFloorY(
                FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhável.");
            Assert.AreEqual(0f, ySpawn, 0.01f);

            // Eixo Sul -> Norte: 03a -> Ponte Central -> Encruzilhada -> Viaduto de Lava -> Antecâmara -> Caldeira de Kargos
            for (float z = -170f; z <= 178f; z += 4f)
            {
                FerrumIXWorldData.SampleWalkableFloorY(0f, z, out bool ok);
                Assert.IsTrue(ok, $"Eixo principal Sul->Norte interrompido em (0, {z}).");
            }

            // Encruzilhada -> Oeste até o coração da Cúpula Sul (03b)
            for (float x = 0f; x >= -160f; x -= 4f)
            {
                FerrumIXWorldData.SampleWalkableFloorY(x, 4f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Oeste para 03b Cúpula Sul interrompido em ({x}, 4).");
            }

            // Encruzilhada -> Leste até a Malha de Pressão (03c) e Manômetros Alfa/Beta/Gama
            for (float x = 0f; x <= 160f; x += 4f)
            {
                FerrumIXWorldData.SampleWalkableFloorY(x, 4f, out bool ok);
                Assert.IsTrue(ok, $"Acesso Leste para 03c Malha de Pressão interrompido em ({x}, 4).");
            }
            for (float z = -46f; z <= 54f; z += 4f)
            {
                FerrumIXWorldData.SampleWalkableFloorY(144f, z, out bool ok);
                Assert.IsTrue(ok, $"Passarela Norte-Sul da Malha de Pressão interrompida em (144, {z}).");
            }

            // Classificação canônica das 4 zonas
            Assert.AreEqual(FerrumIXZoneId.Zone03a_PlataformaOxidada, FerrumIXWorldData.ClassifyZone(0f, -158f));
            Assert.AreEqual(FerrumIXZoneId.Zone03b_CupulasCivis, FerrumIXWorldData.ClassifyZone(-132f, 4f));
            Assert.AreEqual(FerrumIXZoneId.Zone03c_MalhaDePressao, FerrumIXWorldData.ClassifyZone(144f, 4f));
            Assert.AreEqual(FerrumIXZoneId.Zone03d_NucleoDaRefinaria, FerrumIXWorldData.ClassifyZone(0f, 146f));
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromSouthPlatformToNorthFurnaceCore()
        {
            var spawns = FerrumIXWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 16);

            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                FerrumIXWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhável ({s.PosX}, {s.PosZ}).");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            double avg03a = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03a_PlataformaOxidada).Average(e => e.Level);
            double avg03b = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03b_CupulasCivis).Average(e => e.Level);
            double avg03c = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03c_MalhaDePressao).Average(e => e.Level);
            double avg03d = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03d_NucleoDaRefinaria).Average(e => e.Level);

            Assert.Less(avg03a, avg03b, "03b deve ter nível médio maior que 03a.");
            Assert.Less(avg03b, avg03c, "03c deve ter nível médio maior que 03b.");
            Assert.Less(avg03c, avg03d, "03d deve ter nível médio maior que 03c.");

            var miniBoss = spawns.Single(e => e.IsMiniBoss);
            Assert.AreEqual(FerrumIXIds.SiegeWalkerSpeciesId, miniBoss.SpeciesId);
            Assert.AreEqual(32, miniBoss.Level);

            var finalBoss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(FerrumIXIds.IronGeneralBossId, finalBoss.SpeciesId);
            Assert.AreEqual(34, finalBoss.Level);
        }

        [Test]
        public void WorldAssetSlots_AllFallbacksExist_AndInteractablesPassVisualGuard()
        {
            var slots = FerrumIXWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 60);

            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Ferrum-IX: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.FallbackResourcePath}");
                if (s.IsInteractable)
                {
                    Assert.Less(s.ExpectedSizeX, 26f, $"Interagível excede 26m em X: {s.SlotId}");
                    Assert.Less(s.ExpectedSizeZ, 26f, $"Interagível excede 26m em Z: {s.SlotId}");
                }
            }

            var host = new GameObject("TestFerrumIXSlotsHost");
            try
            {
                var loader = new FerrumIXAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 3ª Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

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
        public void ProgressSerialization_AndThirdWayManometerUnlock_WorkDeterministically()
        {
            var p = new FerrumIXProgress();
            Assert.IsFalse(p.PressureGridSolved);
            Assert.IsFalse(p.CanChooseThirdWay);
            Assert.IsFalse(p.CanOpenRefineryGate);

            p.IntroSeen = true;
            p.DanteRecruited = true;
            p.ManometerAlphaEqualized = true;
            p.ManometerBetaEqualized = true;
            Assert.AreEqual(2, p.ManometersEqualizedCount);
            Assert.IsFalse(p.CanChooseThirdWay);

            p.ManometerGammaEqualized = true;
            Assert.AreEqual(3, p.ManometersEqualizedCount);
            Assert.IsTrue(p.PressureGridSolved);
            Assert.IsTrue(p.CanChooseThirdWay);
            Assert.IsTrue(p.CanOpenRefineryGate);

            p.DilemmaChoice = FerrumIXDilemmaChoice.ThirdWayKineticBypass;
            Assert.IsTrue(p.IsSouthDomeSaved);
            Assert.AreEqual(1.0f, p.BossHpMultiplier, 0.001f);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.RefineryGateOpened = true;
            p.SiegeWalkerDefeated = true;
            p.KargosDefeated = true;
            p.OpenedChests.Add(FerrumIXIds.SuperChest04Refinery);
            p.ActivatedCheckpoints.Add(FerrumIXIds.Checkpoint03Refinery);

            string raw = p.ToSaveString();
            var restored = FerrumIXProgress.FromSaveString(raw);
            Assert.IsTrue(restored.DanteRecruited);
            Assert.IsTrue(restored.PressureGridSolved);
            Assert.AreEqual(FerrumIXDilemmaChoice.ThirdWayKineticBypass, restored.DilemmaChoice);
            Assert.AreEqual(true, restored.KargosDefeated);
            Assert.IsTrue(restored.OpenedChests.Contains(FerrumIXIds.SuperChest04Refinery));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(FerrumIXIds.Checkpoint03Refinery));
        }

        [Test]
        public void GameSession_CompleteChapter03FerrumIX_IsIdempotent_GrantsCrystalAndRecruitsDanteWithUniqueRifle()
        {
            var session = new GameSession(7742);

            var dante = session.EnsureDanteFerrosInPlayerSquad();
            Assert.IsNotNull(dante);
            Assert.AreEqual(FerrumIXIds.DanteUniqueWeaponId, dante.EquippedWeaponId);
            Assert.IsNotNull(ItemCatalog.Get(FerrumIXIds.DanteUniqueWeaponId));
            Assert.IsNotNull(ItemCatalog.Get(FerrumIXIds.KargosBossUniqueShieldId));
            Assert.IsTrue(BossUniqueItemRules.IsBossExclusive(FerrumIXIds.KargosBossUniqueShieldId));

            session.CompleteChapter03FerrumIX(out bool firstGrant);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter03Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 4);
            Assert.IsTrue(session.Inventory.GetCount(FerrumIXIds.DestinyCrystalItemId) >= 1
                       || session.Inventory.GetCount(FerrumIXIds.DestinyCrystalLegacyOreId) >= 1);

            session.CompleteChapter03FerrumIX(out bool secondGrant);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente e não duplicar Cristal 3/7.");
        }

        [Test]
        public void OrbitalAndAtlasRouting_RecognizeFerrumIXAsPlayableChapterIIIPlanet()
        {
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFerrumPlanetId("planet_ferrum"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFerrumPlanetId("planet_ferrum_ix"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_ferrum"));

            var desc = StarMapAtlasRules.Describe("planet_ferrum", "Ferrum-IX", english: false);
            Assert.AreEqual("Ferrum-IX", desc.DisplayName);
            Assert.AreEqual("CAP. III", desc.ChapterLabel);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_ferrum_ix"),
                "Arte de loading oficial loading_ferrum_ix.jpg deve estar presente.");
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/BGM/bgm_ferrum_ix"),
                "Trilha BGM oficial bgm_ferrum_ix.ogg deve estar presente.");
        }
    }
}
