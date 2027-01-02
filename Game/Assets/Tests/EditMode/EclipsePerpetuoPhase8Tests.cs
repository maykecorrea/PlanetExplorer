using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.EclipsePerpetuo;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EclipsePerpetuoPhase8Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-EclipsePerpetuoWorldData.HalfExtentMeters);
            int maxC = ToCell(EclipsePerpetuoWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            EclipsePerpetuoWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = EclipsePerpetuoWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = EclipsePerpetuoWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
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
        public void WalkableFloor_1000mYinYangEclipse_ReachesHabitatsShrinesCheckpointsAndBossArena()
        {
            Assert.AreEqual(1000f, EclipsePerpetuoWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.YinYangEclipseHemispheres, EclipsePerpetuoWorldData.TopologyKind);

            EclipsePerpetuoWorldData.SampleWalkableFloorY(
                EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Spawn inicial do Santuario do Eclipse deve ser caminhavel.");

            var reached = ComputeReachable(EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 1200, "Santuario do Eclipse 2000x2000m deve ter ampla malha caminhavel continua.");

            var habitats = EclipsePerpetuoWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count);
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            var shrines = EclipsePerpetuoWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count);
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D faltando em Resources para santuario {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            Assert.AreEqual(5, EclipsePerpetuoWorldData.FastTravelCheckpoints.Length);
            foreach (var cp in EclipsePerpetuoWorldData.FastTravelCheckpoints)
                Assert.IsTrue(IsNearReached(reached, cp.x, cp.z), $"Checkpoint {cp.id} inalcancavel via BFS.");

            Assert.IsTrue(IsNearReached(reached, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ),
                "Arena da Vanguarda Bicefala deve ser alcancavel via BFS.");
        }

        [Test]
        public void WorldAssetSlots_AndEnemySpawns_HaveUniqueIdsAndVisualGuardCompliance()
        {
            var slots = EclipsePerpetuoWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 50);

            var slotIds = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(slotIds.Add(s.SlotId), $"SlotId duplicado no Eclipse Perpetuo: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInResourcePath) ?? Resources.Load<GameObject>(s.FallbackResourcePath),
                    $"Modelo 3D faltando para slot {s.SlotId}: {s.FallbackResourcePath}");
            }

            var spawns = EclipsePerpetuoWorldData.GetEnemySpawns();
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
            Assert.AreEqual(EclipsePerpetuoIds.BicephalousVanguardBossId, boss.SpeciesId);
            Assert.AreEqual(88, boss.Level);

            var orderedRegulars = spawns
                .Where(e => !e.IsMiniBoss && !e.IsFinalBoss && !e.IsDilemmaWave && !e.IsHordeReinforcement)
                .OrderBy(e => Vector2.Distance(new Vector2(e.PosX, e.PosZ), new Vector2(EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ)))
                .ToList();
            Assert.IsNotEmpty(orderedRegulars);
            for (int i = 1; i < orderedRegulars.Count; i++)
            {
                Assert.GreaterOrEqual(orderedRegulars[i].Level, orderedRegulars[i - 1].Level,
                    $"Inversao de nivel por profundidade no Eclipse Perpetuo: {orderedRegulars[i - 1].SpawnId} (Lv.{orderedRegulars[i - 1].Level}) > {orderedRegulars[i].SpawnId} (Lv.{orderedRegulars[i].Level}).");
            }
            Assert.Less(orderedRegulars.Max(e => e.Level), miniBoss.Level, "Mobs regulares devem ficar abaixo do Mini-boss.");
            Assert.Less(miniBoss.Level, boss.Level, "Mini-boss deve ficar estritamente abaixo do Boss final.");

            var orderedHabitats = EclipsePerpetuoWorldData.GetPlanetaryHabitats()
                .OrderBy(h => Vector2.Distance(new Vector2(h.CenterX, h.CenterZ), new Vector2(EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ)))
                .ToList();
            for (int i = 1; i < orderedHabitats.Count; i++)
            {
                Assert.GreaterOrEqual(orderedHabitats[i].MinLevel, orderedHabitats[i - 1].MinLevel,
                    $"Inversao de MinLevel de habitat no Eclipse: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
                Assert.GreaterOrEqual(orderedHabitats[i].MaxLevel, orderedHabitats[i - 1].MaxLevel,
                    $"Inversao de MaxLevel de habitat no Eclipse: {orderedHabitats[i - 1].Id} > {orderedHabitats[i].Id}.");
            }

            var host = new GameObject("TestEclipsePerpetuoSlotsHost");
            try
            {
                var loader = new EclipsePerpetuoAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount, "Zero caixas cinzas permitidas na 8a Fase.");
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
        public void PolarityBalanceEnigma_NeverRegressesProgress_AndRoundTripsFragments7A7B()
        {
            var progress = new EclipsePerpetuoProgress
            {
                SolarReflectorsAligned = true,
                ShadowAnchorsLocked = true
            };
            var freshEnigma = new EclipsePolarityBalanceEnigma();
            freshEnigma.ApplyToProgress(progress);
            Assert.IsTrue(progress.SolarReflectorsAligned, "ApplyToProgress nao deve regredir SolarReflectorsAligned para false.");
            Assert.IsTrue(progress.ShadowAnchorsLocked, "ApplyToProgress nao deve regredir ShadowAnchorsLocked para false.");

            var enigma = new EclipsePolarityBalanceEnigma();
            Assert.IsFalse(enigma.TryLockPenumbra(out _));
            enigma.PulseSolarReflector(50);
            Assert.IsTrue(enigma.IsSolarAligned);
            Assert.IsFalse(enigma.TryLockPenumbra(out _), "Sombra ainda nao travada.");
            enigma.PulseShadowAnchor(50);
            Assert.IsTrue(enigma.IsShadowLocked);
            Assert.IsTrue(enigma.IsStablePenumbra);
            Assert.IsTrue(enigma.TryLockPenumbra(out _));

            var p = new EclipsePerpetuoProgress();
            p.IntroSeen = true;
            p.TwinsRecruited = true;
            p.MetIrmaOrla = true;
            enigma.ApplyToProgress(p);
            Assert.IsTrue(p.BalanceEnigmaSolved);
            Assert.IsTrue(p.CanChooseThirdWay);

            p.DilemmaChoice = EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra;
            Assert.IsTrue(p.IsIrmaOrlaSaved);
            Assert.AreEqual(2, p.ExtraHordeCount);

            p.VanguardBossDefeated = true;
            p.Fragment7ALightClaimed = true;
            p.Fragment7BShadowClaimed = true;
            p.Chapter08Completed = true;
            p.OpenedChests.Add(EclipsePerpetuoIds.SuperChest01PolarVault);
            p.ActivatedCheckpoints.Add(EclipsePerpetuoIds.Checkpoint02PenumbraAltar);

            var restored = EclipsePerpetuoProgress.FromSaveString(p.ToSaveString());
            Assert.IsTrue(restored.BalanceEnigmaSolved);
            Assert.IsTrue(restored.PolarityCrystalClaimed);
            Assert.IsTrue(restored.IsIrmaOrlaSaved);
            Assert.IsTrue(restored.Chapter08Completed);
            Assert.IsTrue(restored.OpenedChests.Contains(EclipsePerpetuoIds.SuperChest01PolarVault));
            Assert.IsTrue(restored.ActivatedCheckpoints.Contains(EclipsePerpetuoIds.Checkpoint02PenumbraAltar));
        }

        [Test]
        public void GameSession_CompleteChapter08_EnforcesPrerequisites_IsIdempotent_AndRoutesOrbitalAtlas()
        {
            var blocked = new GameSession(7780);
            var skipRes = blocked.CompleteChapter08EclipsePerpetuo(out bool skipGrant, devOverride: false);
            Assert.IsFalse(skipRes.Ok, "Cap. VIII nao deve pular pre-requisito do Cap. VII sem devOverride.");
            Assert.IsFalse(skipGrant);

            var session = new GameSession(7781);
            var twinsLead = session.EnsureSeleneAndNoxianInPlayerSquad();
            Assert.IsNotNull(twinsLead);
            Assert.IsNotNull(ItemCatalog.Get(EclipsePerpetuoIds.TwinsUniqueWeaponId));
            Assert.IsNotNull(ItemCatalog.Get(EclipsePerpetuoIds.BossUniqueItemId));

            var okRes = session.CompleteChapter08EclipsePerpetuo(out bool firstGrant, devOverride: true);
            Assert.IsTrue(okRes.Ok, okRes.Message);
            Assert.IsTrue(firstGrant);
            Assert.IsTrue(session.Journey.Chapter08Completed);
            Assert.GreaterOrEqual(session.MainStory.CurrentChapterIndex, 9);
            Assert.AreEqual(7, session.MainStory.SwordFragmentsCollected);
            Assert.IsTrue(session.Inventory.GetCount(EclipsePerpetuoIds.DestinyCrystalItemId) >= 1);

            session.CompleteChapter08EclipsePerpetuo(out bool secondGrant, devOverride: true);
            Assert.IsFalse(secondGrant, "Segunda chamada deve ser idempotente sem duplicar Cristal 7/7.");

            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsEclipsePlanetId("planet_eclipse"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsEclipsePlanetId("planet_eclipse_perpetuo"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_eclipse"));

            var desc = StarMapAtlasRules.Describe("planet_eclipse", "Santuario do Eclipse", english: false);
            Assert.AreEqual("CAP. VIII", desc.ChapterLabel);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Loading/loading_santuario_eclipse"));
        }
    }
}
