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
using PlanetDiscover.Presentation.MiragemDeVidro;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class MiragemDeVidroPhase5Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-MiragemWorldData.HalfExtentMeters);
            int maxC = ToCell(MiragemWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            MiragemWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = MiragemWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = MiragemWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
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
        public void WalkableFloor_1000mMirrorOasis_ReachesAllHabitatsShrinesCheckpointsAndOpenBorders()
        {
            Assert.AreEqual(1000f, MiragemWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.MirroredGlassKaleidoscopeOasis, MiragemWorldData.Topology);
            Assert.AreNotEqual(MiragemWorldData.Topology, FerrumIXWorldData.Topology);
            Assert.AreNotEqual(MiragemWorldData.Topology, NoZeroWorldData.Topology);
            Assert.AreNotEqual(MiragemWorldData.Topology, SelvaVyrWorldData.Topology);

            // Spawn inicial no Atracadouro das Correntes SO (Y = 0.0m) fora do abismo espelhado
            float ySpawn = MiragemWorldData.SampleWalkableFloorY(
                MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhavel.");
            Assert.AreEqual(0f, ySpawn, 0.01f);
            Assert.IsFalse(MiragemWorldData.IsMirrorAbyssChannel(
                MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ), "Spawn nao pode cair no canal espelhado.");

            var reached = ComputeReachable(MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 2000, "Miragem de Vidro 2000m x 2000m deve ter ampla area continua alcancavel.");

            // 7 Habitats planetarios alcancaveis via BFS
            var habitats = MiragemWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count, "Miragem de Vidro deve ter exatamente 7 habitats.");
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            // 6 Santuarios de Lore alcancaveis e com fallback 3D existente em Resources
            var shrines = MiragemWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count, "Miragem de Vidro deve ter exatamente 6 santuarios de lore.");
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D de santuario faltando em Resources para {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            // 5 Checkpoints de Fast-Travel alcancaveis
            var checkpoints = MiragemWorldData.GetWorldAssetSlots()
                .Where(s => s.InteractKind == MiragemInteractKind.Checkpoint).ToList();
            Assert.AreEqual(5, checkpoints.Count, "Miragem de Vidro deve ter exatamente 5 checkpoints.");
            foreach (var cp in checkpoints)
                Assert.IsTrue(IsNearReached(reached, cp.PosX, cp.PosZ), $"Checkpoint {cp.InteractRefId} inalcancavel via BFS.");

            Assert.IsTrue(IsNearReached(reached, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ),
                "Arena do Parasita Psiquico NE deve ser alcancavel via BFS.");
            Assert.IsTrue(MiragemWorldData.IsBlockedByBlindSpotSeal(false, 260f, 260f, 280f, 280f));
            Assert.IsFalse(MiragemWorldData.IsBlockedByBlindSpotSeal(true, 260f, 260f, 280f, 280f));

            // Classificacao canonica das 4 zonas
            Assert.AreEqual(MiragemZoneId.Zone05a_PonteDeCorrentes, MiragemWorldData.ClassifyZone(MiragemWorldData.PierCenterX, MiragemWorldData.PierCenterZ));
            Assert.AreEqual(MiragemZoneId.Zone05b_PatioDoTabuleiro, MiragemWorldData.ClassifyZone(MiragemWorldData.ChessboardCenterX, MiragemWorldData.ChessboardCenterZ));
            Assert.AreEqual(MiragemZoneId.Zone05c_CriptaBranca, MiragemWorldData.ClassifyZone(MiragemWorldData.QuartzNeedlesCenterX, MiragemWorldData.QuartzNeedlesCenterZ));
            Assert.AreEqual(MiragemZoneId.Zone05d_LabirintoPsiquico, MiragemWorldData.ClassifyZone(MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ));

            // Bordas abertas (< -2f) em (±1015, ±1015)
            float[] corners = { -1015f, 1015f };
            foreach (float cx in corners)
            foreach (float cz in corners)
                Assert.Less(MiragemWorldData.SampleTerrainVisualY(cx, cz), -2f, $"Borda ({cx},{cz}) deve descer aberta (< -2m).");
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromSouthWestPierToNorthEastOracleCrypt()
        {
            var spawns = MiragemWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 28);

            var reached = ComputeReachable(MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                MiragemWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhavel ({s.PosX}, {s.PosZ}).");
                Assert.AreEqual(s.Zone, MiragemWorldData.ClassifyZone(s.PosX, s.PosZ),
                    $"Inimigo {s.SpawnId} fora da zona declarada {s.Zone}.");
                Assert.IsTrue(IsNearReached(reached, s.PosX, s.PosZ), $"Inimigo {s.SpawnId} inalcancavel via BFS.");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            double avg05a = spawns.Where(e => e.Zone == MiragemZoneId.Zone05a_PonteDeCorrentes).Average(e => e.Level);
            double avg05b = spawns.Where(e => e.Zone == MiragemZoneId.Zone05b_PatioDoTabuleiro).Average(e => e.Level);
            double avg05c = spawns.Where(e => e.Zone == MiragemZoneId.Zone05c_CriptaBranca).Average(e => e.Level);
            double avg05d = spawns.Where(e => e.Zone == MiragemZoneId.Zone05d_LabirintoPsiquico).Average(e => e.Level);

            Assert.Less(avg05a, avg05b, "05b deve ter nivel medio maior que 05a.");
            Assert.Less(avg05b, avg05c, "05c deve ter nivel medio maior que 05b.");
            Assert.Less(avg05c, avg05d, "05d deve ter nivel medio maior que 05c.");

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
            Assert.GreaterOrEqual(slots.Count, 80);

            var reached = ComputeReachable(MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Miragem de Vidro: {s.SlotId}");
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

            var host = new GameObject("TestMiragemSlotsHost");
            try
            {
                var loader = new MiragemAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 5a Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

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

            Assert.IsTrue(session.CompleteChapter05MiragemDeVidro(out bool firstGrant, devOverride: true).Ok);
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
