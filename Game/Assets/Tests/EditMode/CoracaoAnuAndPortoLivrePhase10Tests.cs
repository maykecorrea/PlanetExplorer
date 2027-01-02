using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.CoracaoAnu;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class CoracaoAnuAndPortoLivrePhase10Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-CoracaoAnuWorldData.HalfExtentMeters);
            int maxC = ToCell(CoracaoAnuWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            CoracaoAnuWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = CoracaoAnuWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = CoracaoAnuWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
                    if (!nok || Mathf.Abs(ny - cy) > 5.5f) continue;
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
        public void WalkableFloor_1000mThreeWingCore_ReachesHabitatsShrinesCheckpoint02AndMalakorArena()
        {
            Assert.AreEqual(1000f, CoracaoAnuWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.ThreeWingCosmicButterflyCore, CoracaoAnuWorldData.Topology);

            CoracaoAnuWorldData.SampleWalkableFloorY(
                CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Spawn inicial do Coracao de ANU deve ser caminhavel.");

            // Checkpoint02 publico alinhado com o slot real
            Assert.AreEqual(-30f, CoracaoAnuWorldData.Checkpoint02X, 0.01f);
            Assert.AreEqual(198f, CoracaoAnuWorldData.Checkpoint02Z, 0.01f);
            var cp02 = CoracaoAnuWorldData.GetWorldAssetSlots()
                .Single(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint && s.InteractRefId == CoracaoAnuIds.Checkpoint02ConvergenceThrone);
            Assert.AreEqual(CoracaoAnuWorldData.Checkpoint02X, cp02.PosX, 0.01f);
            Assert.AreEqual(CoracaoAnuWorldData.Checkpoint02Z, cp02.PosZ, 0.01f);

            var reached = ComputeReachable(CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 1000, "Coracao de ANU 2000x2000m deve possuir ampla area caminhavel continua.");

            var habitats = CoracaoAnuWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count);
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            var shrines = CoracaoAnuWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count);
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D faltando em Resources para santuario {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            Assert.IsTrue(IsNearReached(reached, CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ),
                "Trono da Convergencia de Malakor deve ser alcancavel via BFS.");
        }

        [Test]
        public void WorldAssetSlots_AndEnemySpawns_HaveUniqueIdsAndVisualGuardCompliance()
        {
            var slots = CoracaoAnuWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 40);

            var slotIds = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(slotIds.Add(s.SlotId), $"SlotId duplicado no Coracao de ANU: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D faltando para slot {s.SlotId}: {s.FallbackResourcePath}");
            }

            var spawns = CoracaoAnuWorldData.GetEnemySpawns();
            var spawnIds = new HashSet<string>();
            foreach (var sp in spawns)
            {
                Assert.IsTrue(spawnIds.Add(sp.SpawnId), $"SpawnId duplicado: {sp.SpawnId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(sp.DropInModelPath) ?? Resources.Load<GameObject>(sp.FallbackModelPath),
                    $"Modelo 3D faltando para inimigo {sp.SpawnId}: {sp.FallbackModelPath}");
            }

            Assert.AreEqual(3, spawns.Count(e => e.IsMiniBoss));
            var boss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(CoracaoAnuIds.MalakorBossId, boss.SpeciesId);
            Assert.AreEqual(100, boss.Level);

            var orderedRegulars = spawns
                .Where(e => !e.IsMiniBoss && !e.IsFinalBoss && !e.IsHordeReinforcement)
                .OrderBy(e => Vector2.Distance(new Vector2(e.PosX, e.PosZ), new Vector2(CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ)))
                .ToList();
            Assert.IsNotEmpty(orderedRegulars);
            for (int i = 1; i < orderedRegulars.Count; i++)
            {
                Assert.GreaterOrEqual(orderedRegulars[i].Level, orderedRegulars[i - 1].Level,
                    $"Inversao de nivel por profundidade no Coracao de ANU: {orderedRegulars[i - 1].SpawnId} (Lv.{orderedRegulars[i - 1].Level}) > {orderedRegulars[i].SpawnId} (Lv.{orderedRegulars[i].Level}).");
            }

            var garrisonMini = spawns.Single(e => e.SpawnId == "anu_garrison_03");
            var canyonMini = spawns.Single(e => e.SpawnId == "anu_canyon_03");
            var thresholdMini = spawns.Single(e => e.SpawnId == "anu_threshold_01");
            Assert.AreEqual(97, garrisonMini.Level);
            Assert.AreEqual(97, canyonMini.Level);
            Assert.AreEqual(98, thresholdMini.Level);
            Assert.AreEqual(garrisonMini.Level, canyonMini.Level, "Sub-chefes simetricos da Guarnicao e do Canion devem ter o mesmo nivel.");
            Assert.Less(garrisonMini.Level, thresholdMini.Level, "Sub-chefes das alas iniciais devem ficar abaixo do Tita do Limiar.");
            Assert.LessOrEqual(orderedRegulars.Max(e => e.Level), thresholdMini.Level);
            Assert.Less(thresholdMini.Level, boss.Level, "Sub-chefes devem ficar estritamente abaixo de Malakor.");

            var orderedHabitats = CoracaoAnuWorldData.GetPlanetaryHabitats()
                .OrderBy(h => Vector2.Distance(new Vector2(h.CenterX, h.CenterZ), new Vector2(CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ)))
                .ToList();
            for (int i = 1; i < orderedHabitats.Count; i++)
            {
                Assert.GreaterOrEqual(orderedHabitats[i].MinLevel, orderedHabitats[i - 1].MinLevel,
                    $"Inversao de MinLevel de habitat no Coracao de ANU: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
                Assert.GreaterOrEqual(orderedHabitats[i].MaxLevel, orderedHabitats[i - 1].MaxLevel,
                    $"Inversao de MaxLevel de habitat no Coracao de ANU: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
            }

            var host = new GameObject("TestCoracaoAnuSlotsHost");
            try
            {
                var loader = new CoracaoAnuAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount, "Zero caixas cinzas permitidas na 10a Fase.");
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
        public void ThreeVisionsEnigma_OpenedChestsRoundTrip_AndCanonicalMonumentIds()
        {
            var enigma = new CoracaoAnuThreeVisionsEnigma();
            Assert.IsFalse(enigma.IsSolved);
            Assert.IsFalse(enigma.TryTriggerConvergenceStrike(out _));

            enigma.HarmonizePlane(VisionPlaneId.PastLoops);
            enigma.HarmonizePlane(VisionPlaneId.PresentEternalNight);
            Assert.IsFalse(enigma.TryTriggerConvergenceStrike(out _));
            enigma.HarmonizePlane(VisionPlaneId.FutureFixedSentence);
            Assert.IsTrue(enigma.TryTriggerConvergenceStrike(out _));
            Assert.IsTrue(enigma.IsSolved);

            var p = new CoracaoAnuProgress();
            p.IntroSeen = true;
            p.AllTenHeroesAssembled = true;
            enigma.ApplyToProgress(p);
            Assert.IsTrue(p.ThreeVisionsSolved);
            Assert.IsTrue(p.CanChooseThirdWay);

            p.DilemmaChoice = CoracaoAnuDilemmaChoice.ThirdWayThreeVisions;
            Assert.IsTrue(p.IsFreeWillSaved);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.MalakorDefeated = true;
            p.ButterflyAwakened = true;
            p.EpilogueMonumentId = CoracaoAnuIds.MonumentBridgeCrestId;
            p.Chapter10Completed = true;
            p.EpilogueCompleted = true;
            Assert.IsTrue(p.MarkChestOpened("chest_anu_01_hall"));
            Assert.IsFalse(p.MarkChestOpened("chest_anu_01_hall"), "Marcacao de bau deve ser idempotente.");
            Assert.IsTrue(p.HasOpenedChest("chest_anu_01_hall"));
            p.ActivatedCheckpoints.Add(CoracaoAnuIds.Checkpoint02ConvergenceThrone);

            var restored = CoracaoAnuProgress.FromSaveString(p.ToSaveString());
            Assert.IsTrue(restored.ThreeVisionsSolved);
            Assert.AreEqual(CoracaoAnuIds.MonumentBridgeCrestId, restored.EpilogueMonumentId);
            Assert.IsTrue(restored.HasOpenedChest("chest_anu_01_hall"));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(CoracaoAnuIds.Checkpoint02ConvergenceThrone));
            Assert.IsTrue(restored.Chapter10Completed);
            Assert.IsTrue(restored.EpilogueCompleted);

            // Normalizacao canonica de monumentos (incluindo legado monument_*)
            Assert.AreEqual(CoracaoAnuIds.MonumentBridgeCrestId, MainStoryChroniclesCatalog.NormalizeEpilogueMonumentId("monument_bridge_crest"));
            Assert.AreEqual(CoracaoAnuIds.MonumentCircleOfTenId, MainStoryChroniclesCatalog.NormalizeEpilogueMonumentId("monument_circle_of_ten"));
            Assert.AreEqual(CoracaoAnuIds.MonumentVyrFlowerId, MainStoryChroniclesCatalog.NormalizeEpilogueMonumentId("monument_vyr_flower"));

            var ch10 = MainStoryChroniclesCatalog.GetChapterById(CoracaoAnuIds.Chapter10Id);
            Assert.NotNull(ch10);
            CollectionAssert.AreEquivalent(
                new[] { CoracaoAnuIds.MonumentBridgeCrestId, CoracaoAnuIds.MonumentCircleOfTenId, CoracaoAnuIds.MonumentVyrFlowerId },
                ch10.CosmeticChoices.Select(c => c.OptionId).ToArray());
        }

        [Test]
        public void PortoLivreAnu_WorldData_TenHeroesCheckpointsMonumentsAndResources()
        {
            Assert.AreEqual(500f, PortoLivreAnuWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.RebornCoastalHarborCapital, PortoLivreAnuWorldData.Topology);
            Assert.AreEqual(4, PortoLivreAnuWorldData.GetCheckpoints().Count);
            Assert.AreEqual(7, PortoLivreAnuWorldData.GetPlanetaryHabitats().Count);
            Assert.AreEqual(6, PortoLivreAnuWorldData.GetLoreShrines().Count);

            var heroes = PortoLivreAnuWorldData.GetTenCrewHeroes();
            Assert.AreEqual(10, heroes.Count);
            foreach (var h in heroes)
                Assert.IsNotNull(Resources.Load<GameObject>(h.ModelResourcePath),
                    $"Modelo 3D faltando para heroi do Porto Livre {h.HeroKey}: {h.ModelResourcePath}");

            foreach (var monId in new[]
            {
                CoracaoAnuIds.MonumentBridgeCrestId,
                CoracaoAnuIds.MonumentCircleOfTenId,
                CoracaoAnuIds.MonumentVyrFlowerId
            })
            {
                string modelPath = PortoLivreAnuWorldData.ResolveMonumentFallbackModelPath(monId);
                Assert.IsNotNull(Resources.Load<GameObject>(modelPath),
                    $"Modelo 3D de monumento faltando para {monId}: {modelPath}");
            }
        }

        [Test]
        public void GameSession_CompleteChapter10AndEpilogue_EnforcesPrerequisites_IsIdempotent_AndRoutesAtlas()
        {
            var blocked = new GameSession(7800);
            var skipRes = blocked.CompleteChapter10CoracaoAnu(CoracaoAnuIds.MonumentBridgeCrestId, devOverride: false);
            Assert.IsFalse(skipRes.Ok, "Cap. X nao deve pular pre-requisito do Cap. IX sem devOverride.");

            var session = new GameSession(7801);
            Assert.IsNotNull(ItemCatalog.Get(CoracaoAnuIds.BossUniqueItemId));

            var ok10 = session.CompleteChapter10CoracaoAnu("monument_bridge_crest", devOverride: true);
            Assert.IsTrue(ok10.Ok, ok10.Message);
            Assert.IsTrue(session.Journey.Chapter10Completed);
            Assert.AreEqual(CoracaoAnuIds.MonumentBridgeCrestId, session.MainStory.EpilogueMonumentId);
            Assert.IsTrue(session.SideQuests.IsClassUnlocked(CoracaoAnuIds.NucleoPrimordialClassId));

            var okEpi = session.CompleteEpiloguePortoLivre();
            Assert.IsTrue(okEpi.Ok, okEpi.Message);
            Assert.IsTrue(session.Journey.EpilogueCompleted);
            Assert.IsTrue(session.MainStory.ChroniclesCompleted);

            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsCoracaoAnuPlanetId("planet_anu_core"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPortoLivrePlanetId("planet_porto_livre"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_anu_core"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_porto_livre"));

            var desc10 = StarMapAtlasRules.Describe("planet_anu_core", "Coracao de ANU", english: false);
            Assert.AreEqual("CAP. X", desc10.ChapterLabel);
            Assert.IsTrue(StarMapAtlasRules.TryGetCampaignWaypoint("planet_porto_livre", out _));
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_coracao_anu"));
        }
    }
}
