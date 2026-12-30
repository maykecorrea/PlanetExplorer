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
using PlanetDiscover.Presentation.NoZero;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class NoZeroPhase4Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-NoZeroWorldData.HalfExtentMeters);
            int maxC = ToCell(NoZeroWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            NoZeroWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = NoZeroWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = NoZeroWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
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
        public void WalkableFloor_1000mGyroscopeRings_ReachAllHabitatsShrinesCheckpointsAndOpenBorders()
        {
            Assert.AreEqual(1000f, NoZeroWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.ConcentricOrbitalGyroscopeRings, NoZeroWorldData.Topology);
            Assert.AreNotEqual(NoZeroWorldData.Topology, FerrumIXWorldData.Topology);
            Assert.AreNotEqual(NoZeroWorldData.Topology, MiragemWorldData.Topology);
            Assert.AreNotEqual(NoZeroWorldData.Topology, SelvaVyrWorldData.Topology);

            // Spawn inicial na Doca de Memoria SO (Anel Externo, Y = 0.0m)
            float ySpawn = NoZeroWorldData.SampleWalkableFloorY(
                NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhavel.");
            Assert.AreEqual(0f, ySpawn, 0.01f);
            Assert.IsFalse(NoZeroWorldData.IsTemporalRiftVoid(
                NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ), "Spawn nao pode cair no abismo temporal.");

            var reached = ComputeReachable(NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 2000, "Os 3 aneis giroscopicos devem ter ampla area continua alcancavel.");

            // 7 Habitats planetarios alcancaveis via BFS
            var habitats = NoZeroWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count, "No-Zero deve ter exatamente 7 habitats.");
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            // 6 Santuarios de Lore alcancaveis e com fallback 3D existente em Resources
            var shrines = NoZeroWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count, "No-Zero deve ter exatamente 6 santuarios de lore.");
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D de santuario faltando em Resources para {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            // 5 Checkpoints de Fast-Travel alcancaveis
            var checkpoints = NoZeroWorldData.GetWorldAssetSlots()
                .Where(s => s.InteractKind == NoZeroInteractKind.Checkpoint).ToList();
            Assert.AreEqual(5, checkpoints.Count, "No-Zero deve ter exatamente 5 checkpoints.");
            foreach (var cp in checkpoints)
                Assert.IsTrue(IsNearReached(reached, cp.PosX, cp.PosZ), $"Checkpoint {cp.InteractRefId} inalcancavel via BFS.");

            Assert.IsTrue(IsNearReached(reached, NoZeroWorldData.ArenaCenterX, NoZeroWorldData.ArenaCenterZ),
                "Disco Central do Santuario deve ser alcancavel via BFS.");

            // Classificacao canonica radial das 4 zonas nos 3 aneis
            Assert.AreEqual(NoZeroZoneId.Zone04a_PracaOnzeMinutos, NoZeroWorldData.ClassifyZone(-300f, -295f));
            Assert.AreEqual(NoZeroZoneId.Zone04c_BastilhaServidores, NoZeroWorldData.ClassifyZone(300f, 295f));
            Assert.AreEqual(NoZeroZoneId.Zone04b_AvenidaDosReflexos, NoZeroWorldData.ClassifyZone(-240f, 0f));
            Assert.AreEqual(NoZeroZoneId.Zone04d_TorreMetronomo, NoZeroWorldData.ClassifyZone(0f, 0f));

            // Bordas abertas (< -3f) em (±1015, ±1015)
            float[] corners = { -1015f, 1015f };
            foreach (float cx in corners)
            foreach (float cz in corners)
                Assert.Less(NoZeroWorldData.SampleTerrainVisualY(cx, cz), -3f, $"Borda ({cx},{cz}) deve abrir no abismo (< -3m).");
        }

        [Test]
        public void EnemySpawns_ProgressInLevelRadiallyFromOuterRingsToCentralDisc()
        {
            var spawns = NoZeroWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 26);

            var reached = ComputeReachable(NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                NoZeroWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhavel ({s.PosX}, {s.PosZ}).");
                Assert.AreEqual(s.Zone, NoZeroWorldData.ClassifyZone(s.PosX, s.PosZ),
                    $"Inimigo {s.SpawnId} fora da zona declarada {s.Zone}.");
                Assert.IsTrue(IsNearReached(reached, s.PosX, s.PosZ), $"Inimigo {s.SpawnId} inalcancavel via BFS.");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            // Progressao radial real dos aneis giroscopicos: Anel Externo Oeste (04a) -> Anel Externo Leste (04c) -> Anel Medio (04b) -> Disco Central (04d)
            double avg04a = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04a_PracaOnzeMinutos).Average(e => e.Level);
            double avg04c = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04c_BastilhaServidores).Average(e => e.Level);
            double avg04b = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04b_AvenidaDosReflexos).Average(e => e.Level);
            double avg04d = spawns.Where(e => e.Zone == NoZeroZoneId.Zone04d_TorreMetronomo).Average(e => e.Level);

            Assert.Less(avg04a, avg04c, "Anel Externo Leste (04c) deve ter nivel medio maior que Anel Externo Oeste (04a).");
            Assert.Less(avg04c, avg04b, "Anel Medio (04b) deve ter nivel medio maior que Anel Externo Leste (04c).");
            Assert.Less(avg04b, avg04d, "Disco Central (04d) deve ter nivel medio maior que Anel Medio (04b).");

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

            var reached = ComputeReachable(NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em No-Zero: {s.SlotId}");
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

            var host = new GameObject("TestNoZeroSlotsHost");
            try
            {
                var loader = new NoZeroAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 4a Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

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

            Assert.IsTrue(session.CompleteChapter04NoZero(out bool firstGrant, devOverride: true).Ok);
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
