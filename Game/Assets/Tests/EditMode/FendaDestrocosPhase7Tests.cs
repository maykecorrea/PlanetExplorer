using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.FendaDestrocos;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class FendaDestrocosPhase7Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-FendaDestrocosWorldData.HalfExtentMeters);
            int maxC = ToCell(FendaDestrocosWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            FendaDestrocosWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = FendaDestrocosWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = FendaDestrocosWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
                    if (!nok || Mathf.Abs(ny - cy) > 5.0f) continue;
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
        public void WalkableFloor_1000mDerelictGraveyard_ReachesHabitatsShrinesCheckpointsAndBossArena()
        {
            Assert.AreEqual(1000f, FendaDestrocosWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.CurvedZeroGDerelictGraveyard, FendaDestrocosWorldData.TopologyKind);

            FendaDestrocosWorldData.SampleWalkableFloorY(
                FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Spawn inicial da Fenda dos Destrocos deve ser caminhavel.");

            var reached = ComputeReachable(FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 1200, "Fenda dos Destrocos 2000x2000m deve ter ampla malha caminhavel continua.");

            var habitats = FendaDestrocosWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count);
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            var shrines = FendaDestrocosWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count);
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D faltando em Resources para santuario {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            Assert.AreEqual(5, FendaDestrocosWorldData.FastTravelCheckpoints.Length);
            foreach (var cp in FendaDestrocosWorldData.FastTravelCheckpoints)
                Assert.IsTrue(IsNearReached(reached, cp.x, cp.z), $"Checkpoint {cp.id} inalcancavel via BFS.");

            Assert.IsTrue(IsNearReached(reached, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ),
                "Arena do Cruzador Sombrio deve ser alcancavel via BFS.");
        }

        [Test]
        public void WorldAssetSlots_AndEnemySpawns_HaveUniqueIdsAndVisualGuardCompliance()
        {
            var slots = FendaDestrocosWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 50);

            var slotIds = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(slotIds.Add(s.SlotId), $"SlotId duplicado na Fenda dos Destrocos: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D faltando para slot {s.SlotId}: {s.FallbackResourcePath}");
            }

            var spawns = FendaDestrocosWorldData.GetEnemySpawns();
            var spawnIds = new HashSet<string>();
            foreach (var sp in spawns)
            {
                Assert.IsTrue(spawnIds.Add(sp.SpawnId), $"SpawnId duplicado: {sp.SpawnId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(sp.DropInModelPath) ?? Resources.Load<GameObject>(sp.FallbackModelPath),
                    $"Modelo 3D faltando para inimigo {sp.SpawnId}: {sp.FallbackModelPath}");
            }

            Assert.AreEqual(1, spawns.Count(e => e.IsMiniBoss));
            var miniBoss = spawns.Single(e => e.IsMiniBoss);
            var boss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(FendaDestrocosIds.DarkCruiserCommanderBossId, boss.SpeciesId);
            Assert.AreEqual(82, boss.Level);

            var orderedRegulars = spawns
                .Where(e => !e.IsMiniBoss && !e.IsFinalBoss && !e.IsDilemmaWave && !e.IsHordeReinforcement)
                .OrderBy(e => Vector2.Distance(new Vector2(e.PosX, e.PosZ), new Vector2(FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ)))
                .ToList();
            Assert.IsNotEmpty(orderedRegulars);
            for (int i = 1; i < orderedRegulars.Count; i++)
            {
                Assert.GreaterOrEqual(orderedRegulars[i].Level, orderedRegulars[i - 1].Level,
                    $"Inversao de nivel por profundidade na Fenda dos Destrocos: {orderedRegulars[i - 1].SpawnId} (Lv.{orderedRegulars[i - 1].Level}) > {orderedRegulars[i].SpawnId} (Lv.{orderedRegulars[i].Level}).");
            }
            Assert.LessOrEqual(orderedRegulars.Max(e => e.Level), miniBoss.Level);
            Assert.Less(miniBoss.Level, boss.Level, "Mini-boss deve ficar estritamente abaixo do Boss final.");

            var orderedHabitats = FendaDestrocosWorldData.GetPlanetaryHabitats()
                .OrderBy(h => Vector2.Distance(new Vector2(h.CenterX, h.CenterZ), new Vector2(FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ)))
                .ToList();
            for (int i = 1; i < orderedHabitats.Count; i++)
            {
                Assert.GreaterOrEqual(orderedHabitats[i].MinLevel, orderedHabitats[i - 1].MinLevel,
                    $"Inversao de MinLevel de habitat na Fenda: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
                Assert.GreaterOrEqual(orderedHabitats[i].MaxLevel, orderedHabitats[i - 1].MaxLevel,
                    $"Inversao de MaxLevel de habitat na Fenda: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
            }

            var host = new GameObject("TestFendaDestrocosSlotsHost");
            try
            {
                var loader = new FendaDestrocosAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount, "Zero caixas cinzas permitidas na 7a Fase.");
                foreach (var pop in report.Slots)
                {
                    if (!pop.Spec.IsInteractable) continue;
                    var check = InteractableVisualGuard.CheckOwnVisual(pop.RootObject, requireActive: false);
                    Assert.IsTrue(check.Ok, $"Slot interagivel {pop.Spec.SlotId} falhou no VisualGuard: {check.Reason}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void RealityAnchorEnigma_AndProgressRoundTrip_EnforceThirdWayAndVexFate()
        {
            var enigma = new FendaRealityAnchorEnigma();
            Assert.IsFalse(enigma.IsSolved);
            Assert.IsFalse(enigma.TryAnchorBeacon(1, out _), "Beta exige Plano B.");
            Assert.IsFalse(enigma.TryAnchorBeacon(2, out _), "Gama exige Alfa e Beta antes.");

            Assert.IsTrue(enigma.TryAnchorBeacon(0, out _));
            enigma.TogglePlane();
            Assert.AreEqual(RiftRealityPlane.PlaneB_Echo, enigma.ActivePlane);
            Assert.IsTrue(enigma.TryAnchorBeacon(1, out _));
            enigma.TogglePlane();
            Assert.AreEqual(RiftRealityPlane.PlaneA_Hull, enigma.ActivePlane);
            Assert.IsTrue(enigma.TryAnchorBeacon(2, out _));
            Assert.IsTrue(enigma.IsSolved);

            var p = new FendaDestrocosProgress();
            p.IntroSeen = true;
            p.KieranRecruited = true;
            p.MetVex = true;
            enigma.ApplyToProgress(p);
            Assert.IsTrue(p.RealityAnchorsSolved);
            Assert.IsTrue(p.CanChooseThirdWay);
            Assert.IsTrue(p.CanOpenCruiserAirlock);

            p.DilemmaChoice = FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors;
            Assert.IsTrue(p.IsVexSaved);
            Assert.AreEqual(1.0f, p.BossHpMultiplier, 0.001f);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.CruiserAirlockOpened = true;
            p.RiftBattlesWon = 2;
            p.CommanderBossDefeated = true;
            p.EclipseMapClaimed = true;
            p.Chapter07Completed = true;
            p.OpenedChests.Add(FendaDestrocosIds.SuperChest03CruiserVault);
            p.ActivatedCheckpoints.Add(FendaDestrocosIds.Checkpoint02SplitBridge);

            var restored = FendaDestrocosProgress.FromSaveString(p.ToSaveString());
            Assert.IsTrue(restored.RealityAnchorsSolved);
            Assert.AreEqual(FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors, restored.DilemmaChoice);
            Assert.IsTrue(restored.IsVexSaved);
            Assert.AreEqual(2, restored.RiftBattlesWon);
            Assert.IsTrue(restored.EclipseMapClaimed);
            Assert.IsTrue(restored.Chapter07Completed);
            Assert.IsTrue(restored.OpenedChests.Contains(FendaDestrocosIds.SuperChest03CruiserVault));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(FendaDestrocosIds.Checkpoint02SplitBridge));
        }

        [Test]
        public void GameSession_CompleteChapter07_EnforcesPrerequisites_IsIdempotent_AndRoutesOrbitalAtlas()
        {
            var blockedSession = new GameSession(7770);
            var skipRes = blockedSession.CompleteChapter07FendaDestrocos(out bool skipGrant, devOverride: false);
            Assert.IsFalse(skipRes.Ok, "Cap. VII nao deve pular pre-requisito do Cap. VI sem devOverride.");
            Assert.IsFalse(skipGrant);

            var session = new GameSession(7771);
            var kieran = session.EnsureKieranAshvaleInPlayerSquad();
            Assert.IsNotNull(kieran);
            Assert.AreEqual(FendaDestrocosIds.KieranUniqueWeaponId, kieran.EquippedWeaponId);
            Assert.IsNotNull(ItemCatalog.Get(FendaDestrocosIds.KieranUniqueWeaponId));
            Assert.IsNotNull(ItemCatalog.Get(FendaDestrocosIds.BossUniqueItemId));

            var okRes = session.CompleteChapter07FendaDestrocos(out bool firstGrant, devOverride: true);
            Assert.IsTrue(okRes.Ok, okRes.Message);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter07Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 8);
            Assert.IsTrue(session.Inventory.GetCount(FendaDestrocosIds.EclipseMapRelicId) >= 1);

            session.CompleteChapter07FendaDestrocos(out bool secondGrant, devOverride: true);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente sem duplicar Mapa do Eclipse.");

            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFendaPlanetId("planet_fenda"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFendaPlanetId("planet_fenda_destrocos"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_fenda"));

            var desc = StarMapAtlasRules.Describe("planet_fenda", "Fenda dos Destrocos", english: false);
            Assert.AreEqual("CAP. VII", desc.ChapterLabel);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_fenda_destrocos"));
        }
    }
}
