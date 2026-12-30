using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.SelvaVyr;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SelvaVyrPhase6Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-SelvaVyrWorldData.HalfExtentMeters);
            int maxC = ToCell(SelvaVyrWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            SelvaVyrWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = SelvaVyrWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = SelvaVyrWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
                    if (!nok || Mathf.Abs(ny - cy) > 4.5f) continue;
                    visited.Add(key);
                    queue.Enqueue(key);
                }
            }
            return visited;
        }

        private static bool IsNearReached(HashSet<(int, int)> reached, float x, float z, float step = 8f, int tol = 3)
        {
            int cx = Mathf.RoundToInt(x / step);
            int cz = Mathf.RoundToInt(z / step);
            for (int ix = -tol; ix <= tol; ix++)
            for (int iz = -tol; iz <= tol; iz++)
                if (reached.Contains((cx + ix, cz + iz))) return true;
            return false;
        }

        [Test]
        public void WalkableFloor_1000mTwoTierDeltaAndCanopy_ReachesAllHabitatsShrinesCheckpointsAndOpenBorders()
        {
            Assert.AreEqual(1000f, SelvaVyrWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.TwoTierWetlandDeltaAndCanopy, SelvaVyrWorldData.Topology);
            Assert.AreNotEqual(SelvaVyrWorldData.Topology, FerrumIXWorldData.Topology);
            Assert.AreNotEqual(SelvaVyrWorldData.Topology, NoZeroWorldData.Topology);
            Assert.AreNotEqual(SelvaVyrWorldData.Topology, MiragemWorldData.Topology);

            // Spawn inicial no Delta dos Esporos Turquesa SO (Y = 0.0m) fora de pocas de veneno
            float ySpawn = SelvaVyrWorldData.SampleWalkableFloorY(
                SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhavel.");
            Assert.AreEqual(0f, ySpawn, 0.01f);
            Assert.IsFalse(SelvaVyrWorldData.IsSurfaceAcidVenomPool(
                SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ),
                "Spawn inicial nunca deve cair dentro de uma poca de veneno acido.");

            var reached = ComputeReachable(SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 2000, "Selva de Vyr 2000m x 2000m (2 niveis) deve ter ampla area continua alcancavel.");

            // 7 Habitats planetarios alcancaveis via BFS
            var habitats = SelvaVyrWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count, "Selva de Vyr deve ter exatamente 7 habitats.");
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            // 6 Santuarios de Lore alcancaveis e com fallback 3D existente em Resources
            var shrines = SelvaVyrWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count, "Selva de Vyr deve ter exatamente 6 santuarios de lore.");
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D de santuario faltando em Resources para {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            // 5 Checkpoints de Fast-Travel alcancaveis
            var checkpoints = SelvaVyrWorldData.GetWorldAssetSlots()
                .Where(s => s.InteractKind == SelvaVyrInteractKind.Checkpoint).ToList();
            Assert.AreEqual(5, checkpoints.Count, "Selva de Vyr deve ter exatamente 5 checkpoints.");
            foreach (var cp in checkpoints)
                Assert.IsTrue(IsNearReached(reached, cp.PosX, cp.PosZ), $"Checkpoint {cp.InteractRefId} inalcancavel via BFS.");

            Assert.IsTrue(IsNearReached(reached, SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ),
                "Arena da Draga Alquimica deve ser alcancavel via BFS.");

            // Classificacao canonica das 4 zonas
            Assert.AreEqual(SelvaVyrZoneId.Zone06a_PantanoDeEsporos, SelvaVyrWorldData.ClassifyZone(SelvaVyrWorldData.DeltaCenterX, SelvaVyrWorldData.DeltaCenterZ));
            Assert.AreEqual(SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, SelvaVyrWorldData.ClassifyZone(SelvaVyrWorldData.CanopyCenterX, SelvaVyrWorldData.CanopyCenterZ));
            Assert.AreEqual(SelvaVyrZoneId.Zone06c_BercarioDraconico, SelvaVyrWorldData.ClassifyZone(SelvaVyrWorldData.NurseryCenterX, SelvaVyrWorldData.NurseryCenterZ));
            Assert.AreEqual(SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, SelvaVyrWorldData.ClassifyZone(SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ));

            // Nivel 2 (Copa-Mae) esta elevado a +18m acima da lagoa
            float yCanopy = SelvaVyrWorldData.SampleWalkableFloorY(0f, 0f, out bool okCanopy);
            Assert.IsTrue(okCanopy);
            Assert.AreEqual(SelvaVyrWorldData.CanopyElevationY, yCanopy, 0.01f);

            // Pocas de veneno acido existem fora do spawn e protegem quem fica fora delas
            Assert.IsTrue(SelvaVyrWorldData.IsSurfaceAcidVenomPool(260f, -252f));
            Assert.IsFalse(SelvaVyrWorldData.IsSurfaceAcidVenomPool(0f, 0f));

            // Bordas abertas (< 0f) em (±1015, ±1015)
            float[] corners = { -1015f, 1015f };
            foreach (float cx in corners)
            foreach (float cz in corners)
                Assert.Less(SelvaVyrWorldData.SampleTerrainVisualY(cx, cz), 0f, $"Borda ({cx},{cz}) deve descer aberta (< 0m).");
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromSporeDeltaToDredgeSanctuary()
        {
            var spawns = SelvaVyrWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 28);

            var reached = ComputeReachable(SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                SelvaVyrWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhavel ({s.PosX}, {s.PosZ}).");
                Assert.AreEqual(s.Zone, SelvaVyrWorldData.ClassifyZone(s.PosX, s.PosZ),
                    $"Inimigo {s.SpawnId} fora da zona declarada {s.Zone}.");
                Assert.IsTrue(IsNearReached(reached, s.PosX, s.PosZ), $"Inimigo {s.SpawnId} inalcancavel via BFS.");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            double avg06a = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06a_PantanoDeEsporos).Average(e => e.Level);
            double avg06b = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06b_RaizesDaCopaMae).Average(e => e.Level);
            double avg06c = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06c_BercarioDraconico).Average(e => e.Level);
            double avg06d = spawns.Where(e => e.Zone == SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica).Average(e => e.Level);

            Assert.Less(avg06a, avg06b, "06b deve ter nivel medio maior que 06a.");
            Assert.Less(avg06b, avg06c, "06c deve ter nivel medio maior que 06b.");
            Assert.Less(avg06c, avg06d, "06d deve ter nivel medio maior que 06c.");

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
            Assert.GreaterOrEqual(slots.Count, 80);

            var reached = ComputeReachable(SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Selva de Vyr: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.FallbackResourcePath}");
                if (s.IsInteractable)
                {
                    Assert.Less(s.ExpectedSizeX, 24f, $"Interagivel excede 24m em X: {s.SlotId}");
                    Assert.Less(s.ExpectedSizeZ, 24f, $"Interagivel excede 24m em Z: {s.SlotId}");
                    Assert.IsTrue(IsNearReached(reached, s.PosX, s.PosZ), $"Interagivel {s.SlotId} inalcancavel via BFS.");
                }
            }

            var host = new GameObject("TestSelvaVyrSlotsHost");
            try
            {
                var loader = new SelvaVyrAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 6a Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

                foreach (var pop in report.Slots)
                {
                    if (!pop.Spec.IsInteractable) continue;
                    var check = InteractableVisualGuard.CheckOwnVisual(pop.RootObject, requireActive: false);
                    Assert.IsTrue(check.Ok,
                        $"Slot interagivel {pop.Spec.SlotId} falhou no InteractableVisualGuard: {check.Reason}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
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

            Assert.IsTrue(session.CompleteChapter06SelvaVyr(out bool firstGrant, devOverride: true).Ok);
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
