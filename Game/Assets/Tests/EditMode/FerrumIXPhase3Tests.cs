using System;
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
using PlanetDiscover.Presentation.FerrumIX;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class FerrumIXPhase3Tests
    {
        private static HashSet<(int, int)> ComputeReachable(float spawnX, float spawnZ, float step = 8f)
        {
            int ToCell(float v) => Mathf.RoundToInt(v / step);
            float ToWorld(int c) => c * step;
            int minC = ToCell(-FerrumIXWorldData.HalfExtentMeters);
            int maxC = ToCell(FerrumIXWorldData.HalfExtentMeters);

            var start = (ToCell(spawnX), ToCell(spawnZ));
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int x, int z)>();
            float sy = FerrumIXWorldData.SampleWalkableFloorY(ToWorld(start.Item1), ToWorld(start.Item2), out bool sok);
            Assert.IsTrue(sok, "Ponto de spawn inicial snapped no BFS deve ser caminhavel.");
            visited.Add(start);
            queue.Enqueue(start);

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float cy = FerrumIXWorldData.SampleWalkableFloorY(ToWorld(cur.x), ToWorld(cur.z), out _);
                for (int i = 0; i < 8; i++)
                {
                    int nx = cur.x + dx[i];
                    int nz = cur.z + dz[i];
                    if (nx < minC || nx > maxC || nz < minC || nz > maxC) continue;
                    var key = (nx, nz);
                    if (visited.Contains(key)) continue;
                    float ny = FerrumIXWorldData.SampleWalkableFloorY(ToWorld(nx), ToWorld(nz), out bool nok);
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
        public void WalkableFloor_1000mSpiralCaldera_ReachesAllHabitatsShrinesCheckpointsAndOpenBorders()
        {
            Assert.AreEqual(1000f, FerrumIXWorldData.HalfExtentMeters, 0.01f);
            Assert.AreEqual(OpenWorldTopologyKind.DescendingVolcanicSpiralCaldera, FerrumIXWorldData.Topology);
            Assert.AreNotEqual(FerrumIXWorldData.Topology, NoZeroWorldData.Topology);
            Assert.AreNotEqual(FerrumIXWorldData.Topology, MiragemWorldData.Topology);
            Assert.AreNotEqual(FerrumIXWorldData.Topology, SelvaVyrWorldData.Topology);

            // Spawn inicial na Plataforma da Fumaca NO (Y = +24.0m) fora de lava/acido
            float ySpawn = FerrumIXWorldData.SampleWalkableFloorY(
                FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn, "Ponto de spawn inicial deve ser caminhavel.");
            Assert.AreEqual(24f, ySpawn, 0.01f);
            Assert.IsFalse(FerrumIXWorldData.IsMoltenLavaChannel(
                FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ), "Spawn nao pode cair na lava.");
            Assert.IsFalse(FerrumIXWorldData.IsAcidTrench(
                FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ), "Spawn nao pode cair em acido.");

            var reached = ComputeReachable(FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ);
            Assert.Greater(reached.Count, 2000, "Malha espiral 2000m x 2000m deve ter ampla area continua alcancavel.");

            // 7 Habitats planetarios alcancaveis via BFS
            var habitats = FerrumIXWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count, "Ferrum-IX deve ter exatamente 7 habitats.");
            foreach (var h in habitats)
                Assert.IsTrue(IsNearReached(reached, h.CenterX, h.CenterZ), $"Habitat {h.Id} inalcancavel via BFS.");

            // 6 Santuarios de Lore alcancaveis e com fallback 3D existente em Resources
            var shrines = FerrumIXWorldData.GetLoreShrines();
            Assert.AreEqual(6, shrines.Count, "Ferrum-IX deve ter exatamente 6 santuarios de lore.");
            foreach (var sh in shrines)
            {
                Assert.IsTrue(IsNearReached(reached, sh.PosX, sh.PosZ), $"Santuario {sh.ShrineId} inalcancavel via BFS.");
                Assert.IsNotNull(Resources.Load<GameObject>(sh.FallbackModelPath),
                    $"Modelo 3D de santuario faltando em Resources para {sh.ShrineId}: {sh.FallbackModelPath}");
            }

            // 5 Checkpoints de Fast-Travel alcancaveis
            var checkpoints = FerrumIXWorldData.GetWorldAssetSlots()
                .Where(s => s.InteractKind == FerrumIXInteractKind.Checkpoint).ToList();
            Assert.AreEqual(5, checkpoints.Count, "Ferrum-IX deve ter exatamente 5 checkpoints.");
            foreach (var cp in checkpoints)
                Assert.IsTrue(IsNearReached(reached, cp.PosX, cp.PosZ), $"Checkpoint {cp.InteractRefId} inalcancavel via BFS.");

            Assert.IsTrue(IsNearReached(reached, FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ),
                "Arena de Kargos SE deve ser alcancavel via BFS.");
            Assert.IsTrue(FerrumIXWorldData.IsCrossingBlastGate(
                FerrumIXWorldData.AntechamberCenterX, FerrumIXWorldData.AntechamberCenterZ,
                FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ));

            // Classificacao canonica das 4 zonas
            Assert.AreEqual(FerrumIXZoneId.Zone03a_PlataformaOxidada, FerrumIXWorldData.ClassifyZone(-360f, 340f));
            Assert.AreEqual(FerrumIXZoneId.Zone03b_CupulasCivis, FerrumIXWorldData.ClassifyZone(-320f, -280f));
            Assert.AreEqual(FerrumIXZoneId.Zone03c_MalhaDePressao, FerrumIXWorldData.ClassifyZone(300f, 260f));
            Assert.AreEqual(FerrumIXZoneId.Zone03d_NucleoDaRefinaria, FerrumIXWorldData.ClassifyZone(290f, -240f));

            // Bordas abertas (< 0f) em (±1015, ±1015)
            float[] corners = { -1015f, 1015f };
            foreach (float cx in corners)
            foreach (float cz in corners)
                Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(cx, cz), 0f, $"Borda ({cx},{cz}) deve ser aberta (< 0m).");
        }

        [Test]
        public void EnemySpawns_ProgressInLevelFromNorthWestPlatformToSouthEastCaldera()
        {
            var spawns = FerrumIXWorldData.GetEnemySpawns();
            Assert.GreaterOrEqual(spawns.Count, 26);

            var reached = ComputeReachable(FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in spawns)
            {
                Assert.IsTrue(ids.Add(s.SpawnId), $"SpawnId duplicado: {s.SpawnId}");
                FerrumIXWorldData.SampleWalkableFloorY(s.PosX, s.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"Inimigo {s.SpawnId} posicionado fora de piso caminhavel ({s.PosX}, {s.PosZ}).");
                Assert.AreEqual(s.Zone, FerrumIXWorldData.ClassifyZone(s.PosX, s.PosZ),
                    $"Inimigo {s.SpawnId} fora da zona declarada {s.Zone}.");
                Assert.IsTrue(IsNearReached(reached, s.PosX, s.PosZ), $"Inimigo {s.SpawnId} inalcancavel via BFS.");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.DropInModelPath) ?? Resources.Load<GameObject>(s.FallbackModelPath),
                    $"Modelo 3D de inimigo faltando em Resources para {s.SpawnId}: {s.FallbackModelPath}");
            }

            // Progressao real por distancia euclidiana da Plataforma da Fumaça (-360, 340): 03a < 03b < 03c < 03d
            double avg03a = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03a_PlataformaOxidada).Average(e => e.Level);
            double avg03b = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03b_CupulasCivis).Average(e => e.Level);
            double avg03c = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03c_MalhaDePressao).Average(e => e.Level);
            double avg03d = spawns.Where(e => e.Zone == FerrumIXZoneId.Zone03d_NucleoDaRefinaria).Average(e => e.Level);

            Assert.Less(avg03a, avg03b, "03b (O/SO) deve ter nivel medio maior que 03a (NO/N).");
            Assert.Less(avg03b, avg03c, "03c (NE) deve ter nivel medio maior que 03b (O/SO).");
            Assert.Less(avg03c, avg03d, "03d (S/SE) deve ter nivel medio maior que 03c (NE).");

            var orderedRegulars = spawns
                .Where(e => !e.IsMiniBoss && !e.IsFinalBoss && !e.IsHordeReinforcement)
                .OrderBy(e => Vector2.Distance(new Vector2(e.PosX, e.PosZ), new Vector2(FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ)))
                .ToList();
            Assert.IsNotEmpty(orderedRegulars);
            for (int i = 1; i < orderedRegulars.Count; i++)
            {
                Assert.GreaterOrEqual(orderedRegulars[i].Level, orderedRegulars[i - 1].Level,
                    $"Inversao de nivel por profundidade em Ferrum-IX: {orderedRegulars[i - 1].SpawnId} (Lv.{orderedRegulars[i - 1].Level}) > {orderedRegulars[i].SpawnId} (Lv.{orderedRegulars[i].Level}).");
            }

            var miniBoss = spawns.Single(e => e.IsMiniBoss);
            Assert.AreEqual(FerrumIXIds.SiegeWalkerSpeciesId, miniBoss.SpeciesId);
            Assert.AreEqual(32, miniBoss.Level);

            var finalBoss = spawns.Single(e => e.IsFinalBoss);
            Assert.AreEqual(FerrumIXIds.IronGeneralBossId, finalBoss.SpeciesId);
            Assert.AreEqual(34, finalBoss.Level);

            Assert.Less(orderedRegulars.Max(e => e.Level), miniBoss.Level, "Mobs regulares devem ficar abaixo do Mini-Boss.");
            Assert.Less(miniBoss.Level, finalBoss.Level, "Mini-Boss deve ficar abaixo do Boss final.");
        }

        [Test]
        public void WorldAssetSlots_AllFallbacksExist_AndInteractablesPassVisualGuard()
        {
            var slots = FerrumIXWorldData.GetWorldAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 60);

            var reached = ComputeReachable(FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ);
            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado em Ferrum-IX: {s.SlotId}");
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

            var host = new GameObject("TestFerrumIXSlotsHost");
            try
            {
                var loader = new FerrumIXAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, slots, addColliders: false);
                Assert.AreEqual(slots.Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProceduralFallbackCount,
                    "Todos os slots da 3a Fase devem carregar modelos 3D reais (drop-in ou fallback curado, zero caixas cinzas).");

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

            Assert.IsTrue(session.CompleteChapter03FerrumIX(out bool firstGrant, devOverride: true).Ok);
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
