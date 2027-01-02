using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.MarDeNevoa;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class MarDeNevoaPhase9Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-MarDeNevoaWorldData.HalfExtentMeters);
            int maxC = ToCell(MarDeNevoaWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            MarDeNevoaWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = MarDeNevoaWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = MarDeNevoaWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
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
        public void WalkableFloor_1000mArmadaConvoy_ReachesHabitatsShrinesCheckpoint02AndArena()
        {
            Assert.AreEqual(1000f, MarDeNevoaWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.ParallelArmadaConvoyReefs, MarDeNevoaWorldData.Topology);

            MarDeNevoaWorldData.SampleWalkableFloorY(
                MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Spawn inicial do Mar de Nevoa deve ser caminhavel.");

            // Checkpoint02 publico alinhado com o slot real
            Assert.AreEqual(-18f, MarDeNevoaWorldData.Checkpoint02X, 0.01f);
            Assert.AreEqual(-12f, MarDeNevoaWorldData.Checkpoint02Z, 0.01f);
            var cp02 = MarDeNevoaWorldData.GetWorldAssetSlots()
                .Single(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint && s.InteractRefId == MarDeNevoaIds.Checkpoint02StormEye);
            Assert.AreEqual(MarDeNevoaWorldData.Checkpoint02X, cp02.PosX, 0.01f);
            Assert.AreEqual(MarDeNevoaWorldData.Checkpoint02Z, cp02.PosZ, 0.01f);

            var reached = ComputeReachable(MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 800, "Mar de Nevoa 2000x2000m deve possuir malha navegavel extensa.");

            var habitats = MarDeNevoaWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count);
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            var shrines = MarDeNevoaWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count);
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D faltando em Resources para santuario {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            Assert.IsTrue(IsNearReached(reached, MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ),
                "Conves do Encouracado Imperial deve ser alcancavel via BFS.");
        }

        [Test]
        public void WorldAssetSlots_AndEnemySpawns_HaveUniqueIdsAndVisualGuardCompliance()
        {
            var slots = MarDeNevoaWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 40);

            var slotIds = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(slotIds.Add(s.SlotId), $"SlotId duplicado no Mar de Nevoa: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D faltando para slot {s.SlotId}: {s.FallbackResourcePath}");
            }

            var spawns = MarDeNevoaWorldData.GetEnemySpawns();
            var spawnIds = new HashSet<string>();
            foreach (var sp in spawns)
            {
                Assert.IsTrue(spawnIds.Add(sp.SpawnId), $"SpawnId duplicado: {sp.SpawnId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(sp.DropInModelPath) ?? Resources.Load<GameObject>(sp.FallbackModelPath),
                    $"Modelo 3D faltando para inimigo {sp.SpawnId}: {sp.FallbackModelPath}");
            }

            Assert.AreEqual(2, spawns.Count(e => e.IsMiniBoss));
            var boss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(MarDeNevoaIds.DreadnoughtCaptainBossId, boss.SpeciesId);
            Assert.AreEqual(92, boss.Level);

            var orderedRegulars = spawns
                .Where(e => !e.IsMiniBoss && !e.IsFinalBoss && !e.IsHordeReinforcement)
                .OrderBy(e => Vector2.Distance(new Vector2(e.PosX, e.PosZ), new Vector2(MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ)))
                .ToList();
            Assert.IsNotEmpty(orderedRegulars);
            for (int i = 1; i < orderedRegulars.Count; i++)
            {
                Assert.GreaterOrEqual(orderedRegulars[i].Level, orderedRegulars[i - 1].Level,
                    $"Inversao de nivel por profundidade no Mar de Nevoa: {orderedRegulars[i - 1].SpawnId} (Lv.{orderedRegulars[i - 1].Level}) > {orderedRegulars[i].SpawnId} (Lv.{orderedRegulars[i].Level}).");
            }

            var mini23 = spawns.Single(e => e.SpawnId == "nevoa_mob_23");
            var mini19 = spawns.Single(e => e.SpawnId == "nevoa_mob_19");
            Assert.AreEqual(90, mini23.Level);
            Assert.AreEqual(91, mini19.Level);
            Assert.LessOrEqual(orderedRegulars.Max(e => e.Level), mini23.Level);
            Assert.Less(mini23.Level, mini19.Level, "Sub-chefe mais raso (nevoa_mob_23) deve ficar abaixo do mais profundo (nevoa_mob_19).");
            Assert.Less(mini19.Level, boss.Level, "Sub-chefes devem ficar estritamente abaixo do Boss final.");

            var orderedHabitats = MarDeNevoaWorldData.GetPlanetaryHabitats()
                .OrderBy(h => Vector2.Distance(new Vector2(h.CenterX, h.CenterZ), new Vector2(MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ)))
                .ToList();
            for (int i = 1; i < orderedHabitats.Count; i++)
            {
                Assert.GreaterOrEqual(orderedHabitats[i].MinLevel, orderedHabitats[i - 1].MinLevel,
                    $"Inversao de MinLevel de habitat no Mar de Nevoa: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
                Assert.GreaterOrEqual(orderedHabitats[i].MaxLevel, orderedHabitats[i - 1].MaxLevel,
                    $"Inversao de MaxLevel de habitat no Mar de Nevoa: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
            }

            var host = new GameObject("TestMarDeNevoaSlotsHost");
            try
            {
                var loader = new MarDeNevoaAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount, "Zero caixas cinzas permitidas na 9a Fase.");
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
        public void SextantEnigma_AndProgressRoundTrip_EnforceThirdWayAndRefugeeRescue()
        {
            var enigma = new MarDeNevoaSextantEnigma();
            Assert.IsFalse(enigma.IsSolved);
            Assert.IsFalse(enigma.TryActivateEclipseMask(out _), "Mascara exige as 3 correntes alinhadas.");

            enigma.AlignCurrent(0);
            enigma.AlignCurrent(1);
            Assert.IsFalse(enigma.TryActivateEclipseMask(out _));
            enigma.AlignCurrent(2);
            Assert.IsTrue(enigma.TryActivateEclipseMask(out _));
            Assert.IsTrue(enigma.IsSolved);

            var p = new MarDeNevoaProgress();
            p.IntroSeen = true;
            p.DarianRecruited = true;
            p.FreightersContacted = true;
            enigma.ApplyToProgress(p);
            Assert.IsTrue(p.GravitySextantSolved);
            Assert.IsTrue(p.CanChooseThirdWay);

            p.DilemmaChoice = MarDeNevoaDilemmaChoice.ThirdWayGravitySextant;
            Assert.IsTrue(p.AreRefugeesSaved);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.DreadnoughtBossDefeated = true;
            p.LivingSextantClaimed = true;
            p.FreightersEscortedSafe = 3;
            p.Chapter09Completed = true;
            p.OpenedChests.Add(MarDeNevoaIds.SuperChest01CorsairHold);
            p.ActivatedCheckpoints.Add(MarDeNevoaIds.Checkpoint02StormEye);

            var restored = MarDeNevoaProgress.FromSaveString(p.ToSaveString());
            Assert.IsTrue(restored.GravitySextantSolved);
            Assert.AreEqual(MarDeNevoaDilemmaChoice.ThirdWayGravitySextant, restored.DilemmaChoice);
            Assert.IsTrue(restored.AreRefugeesSaved);
            Assert.AreEqual(3, restored.FreightersEscortedSafe);
            Assert.IsTrue(restored.LivingSextantClaimed);
            Assert.IsTrue(restored.Chapter09Completed);
            Assert.IsTrue(restored.OpenedChests.Contains(MarDeNevoaIds.SuperChest01CorsairHold));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(MarDeNevoaIds.Checkpoint02StormEye));
        }

        [Test]
        public void GameSession_CompleteChapter09_EnforcesPrerequisites_IsIdempotent_AndRoutesWaypoint()
        {
            var blocked = new GameSession(7790);
            var skipRes = blocked.CompleteChapter09MarDeNevoa(out bool skipGrant, devOverride: false);
            Assert.IsFalse(skipRes.Ok, "Cap. IX nao deve pular pre-requisito do Cap. VIII sem devOverride.");
            Assert.IsFalse(skipGrant);

            var session = new GameSession(7791);
            var darian = session.EnsureDarianLockeInPlayerSquad();
            Assert.IsNotNull(darian);
            Assert.AreEqual(MarDeNevoaIds.DarianUniqueWeaponId, darian.EquippedWeaponId);
            Assert.IsNotNull(ItemCatalog.Get(MarDeNevoaIds.DarianUniqueWeaponId));

            var okRes = session.CompleteChapter09MarDeNevoa(out bool firstGrant, devOverride: true);
            Assert.IsTrue(okRes.Ok, okRes.Message);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter09Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 10);
            Assert.IsTrue(session.Inventory.GetCount(MarDeNevoaIds.LivingSextantRelicId) >= 1);

            session.CompleteChapter09MarDeNevoa(out bool secondGrant, devOverride: true);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente sem duplicar Sextante Vivo.");

            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMarDeNevoaPlanetId("planet_mar_nevoa"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_mar_nevoa"));
            Assert.IsTrue(StarMapAtlasRules.TryGetCampaignWaypoint("planet_mar_nevoa", out _));
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_mar_nevoa_omega"));
        }
    }
}
