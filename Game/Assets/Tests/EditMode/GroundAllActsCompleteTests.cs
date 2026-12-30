using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite EditMode independente (Onda 3 / verifier-ground) cobrindo integralmente o Pilar 1:
    /// - Fases 7-10 + Epilogo (Fenda dos Destrocos, Eclipse Perpetuo, Mar de Nevoa, Coracao de ANU, Porto Livre)
    /// - TerraNovaOrbitalEntryRules (Cap. I-X + Epilogo)
    /// - MonsterBestiaryCodex &amp; BossUniqueItemRules (aliases + blindagem anti-loja/sucata/mob comum)
    /// - CrewDialogueAndBanterCatalog &amp; CrewLiveBanterDirector ([Portador], filtro, fallback, anti-repeticao, cooldown)
    /// - GameBgmTrack/GameAudioManager, MapTransitionLoadingController, JackpotGoblinRules e integridade das 5 cenas .unity
    /// </summary>
    public sealed class GroundAllActsCompleteTests
    {
        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Resources")))
                    return dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ResolveResourcesRoot()
        {
            return Path.Combine(ResolveRepoRoot(), "Game", "Assets", "Resources");
        }

        private static bool ResourceExistsOnDisk(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return false;
            string normalized = resourcePath.Trim().Replace('/', Path.DirectorySeparatorChar);
            string full = Path.Combine(ResolveResourcesRoot(), normalized);
            if (File.Exists(full) || Directory.Exists(full)) return true;

            string dir = Path.GetDirectoryName(full);
            string baseName = Path.GetFileName(full);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;

            foreach (string candidate in Directory.GetFiles(dir, baseName + ".*"))
            {
                if (!candidate.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void AssertFinite(float value, string context)
        {
            Assert.IsFalse(float.IsNaN(value), $"Valor NaN detectado em {context}.");
            Assert.IsFalse(float.IsInfinity(value), $"Valor Infinity detectado em {context}.");
        }

        // ==================== 1. WORLD DATA: FASES 7-10 (2000m x 2000m) + EPILOGO (1000m x 1000m) ====================

        private static void AssertOpenEdgesBelowZero(Func<float, float, float> sampleVisualY, string worldName, float edgeCoord = 1015f)
        {
            float[] coords = { -edgeCoord, edgeCoord };
            foreach (float x in coords)
            {
                foreach (float z in coords)
                {
                    float y = sampleVisualY(x, z);
                    AssertFinite(y, $"{worldName} borda ({x},{z})");
                    Assert.Less(y, 0f, $"{worldName} borda aberta em ({x},{z}) deve estar abaixo de 0m (atual: {y:F2}m).");
                }
            }
        }

        private static void AssertHabitatsAndShrinesValid(
            string worldName,
            IReadOnlyList<PlanetaryHabitatDef> habitats,
            IReadOnlyList<HabitatLoreShrineDef> shrines,
            int expectedHabitats,
            int expectedShrines)
        {
            Assert.IsNotNull(habitats, $"{worldName} habitats nao podem ser nulos.");
            Assert.IsNotNull(shrines, $"{worldName} santuarios nao podem ser nulos.");
            Assert.AreEqual(expectedHabitats, habitats.Count, $"{worldName} deve possuir exatamente {expectedHabitats} habitats.");
            Assert.AreEqual(expectedShrines, shrines.Count, $"{worldName} deve possuir exatamente {expectedShrines} santuarios de lore.");

            var habIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var h in habitats)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(h.Id), $"{worldName} habitat sem Id.");
                Assert.IsTrue(habIds.Add(h.Id), $"{worldName} habitat duplicado: {h.Id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(h.NamePt), $"{worldName} habitat '{h.Id}' sem NamePt.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(h.NameEn), $"{worldName} habitat '{h.Id}' sem NameEn.");
                Assert.Greater(h.RadiusX, 0f, $"{worldName} habitat '{h.Id}' RadiusX invalido.");
                Assert.Greater(h.RadiusZ, 0f, $"{worldName} habitat '{h.Id}' RadiusZ invalido.");
            }

            var shrineIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sh in shrines)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(sh.ShrineId), $"{worldName} santuario sem ShrineId.");
                Assert.IsTrue(shrineIds.Add(sh.ShrineId), $"{worldName} santuario duplicado: {sh.ShrineId}");
                Assert.IsTrue(habIds.Contains(sh.HabitatId), $"{worldName} santuario '{sh.ShrineId}' referencia habitat inexistente '{sh.HabitatId}'.");
                Assert.IsTrue(ResourceExistsOnDisk(sh.FallbackModelPath),
                    $"{worldName} santuario '{sh.ShrineId}' FallbackModelPath ausente: '{sh.FallbackModelPath}'");
            }
        }

        [Test]
        public void FendaDestrocosWorldData_ZonesFloorCheckpointsChestsSpawnsAndFallbacksAreValid()
        {
            Assert.AreEqual(1000f, FendaDestrocosWorldData.HalfExtentMeters, "Fenda dos Destrocos deve ser 2000m x 2000m (HalfExtent=1000m).");
            Assert.AreEqual(OpenWorldTopologyKind.CurvedZeroGDerelictGraveyard, FendaDestrocosWorldData.TopologyKind);

            var habitats = FendaDestrocosWorldData.GetPlanetaryHabitats();
            var shrines = FendaDestrocosWorldData.GetLoreShrines();
            AssertHabitatsAndShrinesValid("FendaDestrocos", habitats, shrines, 7, 6);
            AssertOpenEdgesBelowZero(FendaDestrocosWorldData.SampleTerrainVisualY, "FendaDestrocos", 1015f);

            var slots = FendaDestrocosWorldData.GetWorldAssetSlots();
            var spawns = FendaDestrocosWorldData.GetEnemySpawns();
            Assert.IsNotEmpty(slots);
            Assert.IsNotEmpty(spawns);
            Assert.GreaterOrEqual(spawns.Count, 24, "Fenda 2000m deve ter densidade de combate expandida.");

            var zones = new HashSet<FendaDestrocosZoneId>();
            for (float x = -FendaDestrocosWorldData.HalfExtentMeters; x <= FendaDestrocosWorldData.HalfExtentMeters; x += 10f)
            {
                for (float z = -FendaDestrocosWorldData.HalfExtentMeters; z <= FendaDestrocosWorldData.HalfExtentMeters; z += 10f)
                {
                    float y = FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out _);
                    AssertFinite(y, $"FendaDestrocos floor ({x},{z})");
                    zones.Add(FendaDestrocosWorldData.ClassifyZone(x, z));
                }
            }
            Assert.AreEqual(4, zones.Count, "Todas as 4 zonas 07a-07d devem ser alcancaveis.");

            FendaDestrocosWorldData.SampleWalkableFloorY(
                FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ, out bool spawnWalkable);
            Assert.IsTrue(spawnWalkable, "Spawn inicial da Fenda deve ser caminhavel.");

            // 5 Checkpoints (3 canonicos + 2 novos), baus e NPCs canonicos presentes
            Assert.AreEqual(5, FendaDestrocosWorldData.FastTravelCheckpoints.Length, "Fenda deve expor 5 checkpoints para Fast-Travel.");
            Assert.AreEqual(5, slots.Count(s => s.InteractKind == FendaDestrocosInteractKind.Checkpoint), "Fenda deve ter 5 slots de Checkpoint.");
            Assert.IsTrue(slots.Any(s => s.InteractKind == FendaDestrocosInteractKind.Checkpoint && s.InteractRefId == FendaDestrocosIds.Checkpoint01DebrisField));
            Assert.IsTrue(slots.Any(s => s.InteractKind == FendaDestrocosInteractKind.Checkpoint && s.InteractRefId == FendaDestrocosIds.Checkpoint02SplitBridge));
            Assert.IsTrue(slots.Any(s => s.InteractKind == FendaDestrocosInteractKind.Checkpoint && s.InteractRefId == FendaDestrocosIds.Checkpoint03CruiserLock));
            Assert.IsTrue(slots.Any(s => s.InteractKind == FendaDestrocosInteractKind.Checkpoint && s.InteractRefId == FendaDestrocosWorldData.Checkpoint04CargoDriftId));
            Assert.IsTrue(slots.Any(s => s.InteractKind == FendaDestrocosInteractKind.Checkpoint && s.InteractRefId == FendaDestrocosWorldData.Checkpoint05SpineCoreId));
            Assert.IsTrue(slots.Any(s => s.InteractRefId == FendaDestrocosIds.Chest01HullCache));
            Assert.IsTrue(slots.Any(s => s.InteractRefId == FendaDestrocosIds.Chest02TugLocker));
            Assert.IsTrue(slots.Any(s => s.InteractRefId == FendaDestrocosIds.SuperChest03CruiserVault));
            Assert.IsTrue(slots.Any(s => s.Category == FendaDestrocosAssetCategory.Npc && s.InteractRefId == FendaDestrocosIds.KieranHeroKey));
            Assert.IsTrue(slots.Any(s => s.Category == FendaDestrocosAssetCategory.Npc && s.InteractRefId == FendaDestrocosIds.VexNpcId));

            // 100% dos FallbackResourcePath / FallbackModelPath reais e footprints < 24m
            foreach (var s in slots)
            {
                Assert.IsTrue(ResourceExistsOnDisk(s.FallbackResourcePath),
                    $"FendaDestrocos slot '{s.SlotId}' FallbackResourcePath ausente: '{s.FallbackResourcePath}'");
                if (s.IsInteractable)
                {
                    float fp = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ);
                    Assert.Less(fp, 24f, $"FendaDestrocos interagivel '{s.SlotId}' excede 24m: {fp}m");
                }
            }
            Assert.IsTrue(spawns.Any(e => e.IsFinalBoss && e.SpeciesId == FendaDestrocosIds.DarkCruiserCommanderBossId));
            foreach (var sp in spawns)
            {
                Assert.IsTrue(ResourceExistsOnDisk(sp.FallbackModelPath),
                    $"FendaDestrocos spawn '{sp.SpawnId}' FallbackModelPath ausente: '{sp.FallbackModelPath}'");
                AssertFinite(FendaDestrocosWorldData.SampleWalkableFloorY(sp.PosX, sp.PosZ, out _), $"Fenda spawn {sp.SpawnId}");
            }
        }

        [Test]
        public void EclipsePerpetuoWorldData_ZonesFloorCheckpointsChestsSpawnsAndFallbacksAreValid()
        {
            Assert.AreEqual(1000f, EclipsePerpetuoWorldData.HalfExtentMeters, "Eclipse Perpetuo deve ser 2000m x 2000m (HalfExtent=1000m).");
            Assert.AreEqual(OpenWorldTopologyKind.YinYangEclipseHemispheres, EclipsePerpetuoWorldData.TopologyKind);

            var habitats = EclipsePerpetuoWorldData.GetPlanetaryHabitats();
            var shrines = EclipsePerpetuoWorldData.GetLoreShrines();
            AssertHabitatsAndShrinesValid("EclipsePerpetuo", habitats, shrines, 7, 6);
            AssertOpenEdgesBelowZero(EclipsePerpetuoWorldData.SampleTerrainVisualY, "EclipsePerpetuo", 1015f);

            var slots = EclipsePerpetuoWorldData.GetWorldAssetSlots();
            var spawns = EclipsePerpetuoWorldData.GetEnemySpawns();
            Assert.IsNotEmpty(slots);
            Assert.IsNotEmpty(spawns);
            Assert.GreaterOrEqual(spawns.Count, 24, "Eclipse 2000m deve ter densidade de combate expandida.");

            var zones = new HashSet<EclipsePerpetuoZoneId>();
            for (float x = -EclipsePerpetuoWorldData.HalfExtentMeters; x <= EclipsePerpetuoWorldData.HalfExtentMeters; x += 10f)
            {
                for (float z = -EclipsePerpetuoWorldData.HalfExtentMeters; z <= EclipsePerpetuoWorldData.HalfExtentMeters; z += 10f)
                {
                    float y = EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out _);
                    AssertFinite(y, $"EclipsePerpetuo floor ({x},{z})");
                    zones.Add(EclipsePerpetuoWorldData.ClassifyZone(x, z));
                }
            }
            Assert.AreEqual(4, zones.Count, "Todas as 4 zonas 08a-08d devem ser alcancaveis.");

            EclipsePerpetuoWorldData.SampleWalkableFloorY(
                EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ, out bool spawnWalkable);
            Assert.IsTrue(spawnWalkable, "Spawn inicial do Eclipse deve ser caminhavel.");

            Assert.AreEqual(5, EclipsePerpetuoWorldData.FastTravelCheckpoints.Length, "Eclipse deve expor 5 checkpoints para Fast-Travel.");
            Assert.AreEqual(5, slots.Count(s => s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint), "Eclipse deve ter 5 slots de Checkpoint.");
            Assert.IsTrue(slots.Any(s => s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint && s.InteractRefId == EclipsePerpetuoIds.Checkpoint01MarbleCourt));
            Assert.IsTrue(slots.Any(s => s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint && s.InteractRefId == EclipsePerpetuoIds.Checkpoint02PenumbraAltar));
            Assert.IsTrue(slots.Any(s => s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint && s.InteractRefId == EclipsePerpetuoIds.Checkpoint03ObsidianGate));
            Assert.IsTrue(slots.Any(s => s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint && s.InteractRefId == EclipsePerpetuoWorldData.Checkpoint04PenumbraRidgeId));
            Assert.IsTrue(slots.Any(s => s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint && s.InteractRefId == EclipsePerpetuoWorldData.Checkpoint05NightGroveId));
            Assert.IsTrue(slots.Any(s => s.InteractRefId == EclipsePerpetuoIds.SuperChest01PolarVault));
            Assert.IsTrue(slots.Any(s => s.Category == EclipsePerpetuoAssetCategory.Npc && s.InteractRefId == EclipsePerpetuoIds.IrmaOrlaNpcId));
            Assert.IsTrue(slots.Any(s => s.Category == EclipsePerpetuoAssetCategory.Npc && s.InteractRefId == EclipsePerpetuoIds.SeleneHeroKey));
            Assert.IsTrue(slots.Any(s => s.Category == EclipsePerpetuoAssetCategory.Npc && s.InteractRefId == EclipsePerpetuoIds.NoxianHeroKey));

            foreach (var s in slots)
            {
                Assert.IsTrue(ResourceExistsOnDisk(s.FallbackResourcePath),
                    $"EclipsePerpetuo slot '{s.SlotId}' FallbackResourcePath ausente: '{s.FallbackResourcePath}'");
                if (s.IsInteractable)
                {
                    float fp = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ);
                    Assert.Less(fp, 24f, $"EclipsePerpetuo interagivel '{s.SlotId}' excede 24m: {fp}m");
                }
            }
            Assert.IsTrue(spawns.Any(e => e.IsFinalBoss && e.SpeciesId == EclipsePerpetuoIds.BicephalousVanguardBossId));
            foreach (var sp in spawns)
            {
                Assert.IsTrue(ResourceExistsOnDisk(sp.FallbackModelPath),
                    $"EclipsePerpetuo spawn '{sp.SpawnId}' FallbackModelPath ausente: '{sp.FallbackModelPath}'");
            }
        }

        [Test]
        public void MarDeNevoaWorldData_ZonesFloorStormZonesCheckpointsChestsSpawnsAndFallbacksAreValid()
        {
            Assert.AreEqual(1000f, MarDeNevoaWorldData.HalfExtentMeters, "Mar de Nevoa deve ser 2000m x 2000m (HalfExtent=1000m).");
            Assert.AreEqual(OpenWorldTopologyKind.ParallelArmadaConvoyReefs, MarDeNevoaWorldData.Topology);

            var habitats = MarDeNevoaWorldData.GetPlanetaryHabitats();
            var shrines = MarDeNevoaWorldData.GetLoreShrines();
            AssertHabitatsAndShrinesValid("MarDeNevoa", habitats, shrines, 7, 6);
            AssertOpenEdgesBelowZero(MarDeNevoaWorldData.SampleTerrainVisualY, "MarDeNevoa", 1015f);

            var slots = MarDeNevoaWorldData.GetWorldAssetSlots();
            var spawns = MarDeNevoaWorldData.GetEnemySpawns();
            var stormZones = MarDeNevoaWorldData.GetIonicStormZones();
            Assert.IsNotEmpty(slots);
            Assert.IsNotEmpty(spawns);
            Assert.AreEqual(9, stormZones.Count, "Mar de Nevoa 2000m deve possuir exatamente 9 zonas de tempestade ionica.");
            Assert.GreaterOrEqual(spawns.Count, 24, "Mar de Nevoa 2000m deve ter densidade de combate expandida.");

            var zones = new HashSet<MarDeNevoaZoneId>();
            for (float x = -MarDeNevoaWorldData.HalfExtentMeters; x <= MarDeNevoaWorldData.HalfExtentMeters; x += 10f)
            {
                for (float z = -MarDeNevoaWorldData.HalfExtentMeters; z <= MarDeNevoaWorldData.HalfExtentMeters; z += 10f)
                {
                    float y = MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out _);
                    AssertFinite(y, $"MarDeNevoa floor ({x},{z})");
                    zones.Add(MarDeNevoaWorldData.ClassifyZone(x, z));
                }
            }
            Assert.AreEqual(4, zones.Count, "Todas as 4 zonas 09a-09d devem ser alcancaveis.");

            MarDeNevoaWorldData.SampleWalkableFloorY(
                MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ, out bool spawnWalkable);
            Assert.IsTrue(spawnWalkable, "Spawn inicial do Mar de Nevoa deve ser caminhavel.");

            Assert.AreEqual(5, slots.Count(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint), "Mar de Nevoa deve ter 5 checkpoints.");
            Assert.IsTrue(slots.Any(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint && s.InteractRefId == MarDeNevoaIds.Checkpoint01DeckProa));
            Assert.IsTrue(slots.Any(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint && s.InteractRefId == MarDeNevoaIds.Checkpoint02StormEye));
            Assert.IsTrue(slots.Any(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint && s.InteractRefId == MarDeNevoaWorldData.Checkpoint03Freighters));
            Assert.IsTrue(slots.Any(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint && s.InteractRefId == MarDeNevoaWorldData.Checkpoint04SaltReefs));
            Assert.IsTrue(slots.Any(s => s.InteractKind == MarDeNevoaInteractKind.Checkpoint && s.InteractRefId == MarDeNevoaWorldData.Checkpoint05Turbines));
            Assert.IsTrue(slots.Any(s => s.InteractRefId == MarDeNevoaIds.SuperChest01CorsairHold));
            Assert.IsTrue(slots.Any(s => s.Category == MarDeNevoaAssetCategory.Npc && s.InteractRefId == MarDeNevoaIds.DarianHeroKey));
            Assert.IsTrue(slots.Any(s => s.Category == MarDeNevoaAssetCategory.Npc && s.InteractRefId == MarDeNevoaIds.ConvoyNpcId));

            foreach (var s in slots)
            {
                Assert.IsTrue(ResourceExistsOnDisk(s.FallbackResourcePath),
                    $"MarDeNevoa slot '{s.SlotId}' FallbackResourcePath ausente: '{s.FallbackResourcePath}'");
                if (s.IsInteractable)
                {
                    float fp = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ);
                    Assert.Less(fp, 24f, $"MarDeNevoa interagivel '{s.SlotId}' excede 24m: {fp}m");
                }
            }
            Assert.IsTrue(spawns.Any(e => e.IsFinalBoss && e.SpeciesId == MarDeNevoaIds.DreadnoughtCaptainBossId));
            foreach (var sp in spawns)
            {
                Assert.IsTrue(ResourceExistsOnDisk(sp.FallbackModelPath),
                    $"MarDeNevoa spawn '{sp.SpawnId}' FallbackModelPath ausente: '{sp.FallbackModelPath}'");
            }
        }

        [Test]
        public void CoracaoAnuAndPortoLivreWorldData_ZonesFloorCheckpointsNpcsMonumentsAndFallbacksAreValid()
        {
            Assert.AreEqual(1000f, CoracaoAnuWorldData.HalfExtentMeters, "Coracao de ANU deve ser 2000m x 2000m (HalfExtent=1000m).");
            Assert.AreEqual(OpenWorldTopologyKind.ThreeWingCosmicButterflyCore, CoracaoAnuWorldData.Topology);
            AssertHabitatsAndShrinesValid("CoracaoAnu", CoracaoAnuWorldData.GetPlanetaryHabitats(), CoracaoAnuWorldData.GetLoreShrines(), 7, 6);
            AssertOpenEdgesBelowZero(CoracaoAnuWorldData.SampleTerrainVisualY, "CoracaoAnu", 1015f);

            var slots = CoracaoAnuWorldData.GetWorldAssetSlots();
            var spawns = CoracaoAnuWorldData.GetEnemySpawns();
            Assert.IsNotEmpty(slots);
            Assert.IsNotEmpty(spawns);
            Assert.GreaterOrEqual(spawns.Count, 24, "Coracao de ANU 2000m deve ter densidade de combate expandida.");

            var zones = new HashSet<CoracaoAnuZoneId>();
            for (float x = -CoracaoAnuWorldData.HalfExtentMeters; x <= CoracaoAnuWorldData.HalfExtentMeters; x += 10f)
            {
                for (float z = -CoracaoAnuWorldData.HalfExtentMeters; z <= CoracaoAnuWorldData.HalfExtentMeters; z += 10f)
                {
                    float y = CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out _);
                    AssertFinite(y, $"CoracaoAnu floor ({x},{z})");
                    zones.Add(CoracaoAnuWorldData.ClassifyZone(x, z));
                }
            }
            Assert.AreEqual(4, zones.Count, "Todas as 4 zonas 10a-10d devem ser alcancaveis.");

            CoracaoAnuWorldData.SampleWalkableFloorY(
                CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ, out bool caSpawnOk);
            Assert.IsTrue(caSpawnOk, "Spawn inicial do Coracao de ANU deve ser caminhavel.");

            Assert.AreEqual(5, slots.Count(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint), "Coracao de ANU deve ter 5 checkpoints.");
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint && s.InteractRefId == CoracaoAnuIds.Checkpoint01FracturedHall));
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint && s.InteractRefId == CoracaoAnuIds.Checkpoint02ConvergenceThrone));
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint && s.InteractRefId == CoracaoAnuWorldData.Checkpoint04Garrison));
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint && s.InteractRefId == CoracaoAnuWorldData.Checkpoint05Canyon));
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.Checkpoint && s.InteractRefId == CoracaoAnuWorldData.Checkpoint06PastWing));
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.SuperChest));
            Assert.IsTrue(slots.Any(s => s.InteractKind == CoracaoAnuInteractKind.TreasureChest));
            Assert.IsTrue(slots.Any(s => s.Category == CoracaoAnuAssetCategory.Npc && s.InteractRefId == CoracaoAnuIds.FreeWillAnchorNpcId));

            foreach (var s in slots)
            {
                Assert.IsTrue(ResourceExistsOnDisk(s.FallbackResourcePath),
                    $"CoracaoAnu slot '{s.SlotId}' FallbackResourcePath ausente: '{s.FallbackResourcePath}'");
                if (s.IsInteractable)
                {
                    float fp = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ);
                    Assert.Less(fp, 24f, $"CoracaoAnu interagivel '{s.SlotId}' excede 24m: {fp}m");
                }
            }
            Assert.IsTrue(spawns.Any(e => e.IsFinalBoss && e.SpeciesId == CoracaoAnuIds.MalakorBossId));
            foreach (var sp in spawns)
            {
                Assert.IsTrue(ResourceExistsOnDisk(sp.FallbackModelPath),
                    $"CoracaoAnu spawn '{sp.SpawnId}' FallbackModelPath ausente: '{sp.FallbackModelPath}'");
            }

            // Epilogo: Porto Livre de ANU (1000m x 1000m)
            Assert.AreEqual(500f, PortoLivreAnuWorldData.HalfExtentMeters, "Porto Livre deve ser 1000m x 1000m (HalfExtent=500m).");
            Assert.AreEqual(OpenWorldTopologyKind.RebornCoastalHarborCapital, PortoLivreAnuWorldData.Topology);
            AssertHabitatsAndShrinesValid("PortoLivreAnu", PortoLivreAnuWorldData.GetPlanetaryHabitats(), PortoLivreAnuWorldData.GetLoreShrines(), 7, 6);
            AssertOpenEdgesBelowZero(PortoLivreAnuWorldData.SampleTerrainVisualY, "PortoLivreAnu", 515f);

            var plCheckpoints = PortoLivreAnuWorldData.GetCheckpoints();
            Assert.AreEqual(5, plCheckpoints.Count, "Porto Livre deve ter 5 checkpoints para Fast-Travel.");
            Assert.IsTrue(plCheckpoints.Any(c => c.CheckpointId == CoracaoAnuIds.Checkpoint03PortoLivre));

            for (float x = -PortoLivreAnuWorldData.HalfExtentMeters; x <= PortoLivreAnuWorldData.HalfExtentMeters; x += 10f)
            {
                for (float z = -PortoLivreAnuWorldData.HalfExtentMeters; z <= PortoLivreAnuWorldData.HalfExtentMeters; z += 10f)
                {
                    float y = PortoLivreAnuWorldData.SampleWalkableFloorY(x, z, out _);
                    AssertFinite(y, $"PortoLivre floor ({x},{z})");
                }
            }
            PortoLivreAnuWorldData.SampleWalkableFloorY(
                PortoLivreAnuWorldData.DefaultSpawnX, PortoLivreAnuWorldData.DefaultSpawnZ, out bool plSpawnOk);
            Assert.IsTrue(plSpawnOk, "Spawn inicial do Porto Livre deve ser caminhavel.");

            string[] monuments =
            {
                CoracaoAnuIds.MonumentBridgeCrestId,
                CoracaoAnuIds.MonumentCircleOfTenId,
                CoracaoAnuIds.MonumentVyrFlowerId
            };
            foreach (string monId in monuments)
            {
                string path = PortoLivreAnuWorldData.ResolveMonumentFallbackModelPath(monId);
                Assert.IsTrue(ResourceExistsOnDisk(path), $"Monumento '{monId}' fallback ausente: '{path}'");
            }

            var crew = PortoLivreAnuWorldData.GetTenCrewHeroes();
            var anchors = PortoLivreAnuWorldData.GetAnchorVisualCatalog();
            var props = PortoLivreAnuWorldData.GetScenicProps();
            Assert.AreEqual(10, crew.Count, "Epilogo deve ter os 10 Herois da tripulacao.");
            Assert.AreEqual(11, anchors.Count, "Epilogo deve ter catalogo para os 11 NPCs Ancora.");
            Assert.IsNotEmpty(props);

            foreach (var h in crew)
                Assert.IsTrue(ResourceExistsOnDisk(h.ModelResourcePath), $"Heroi '{h.HeroKey}' modelo ausente: '{h.ModelResourcePath}'");
            foreach (var a in anchors)
                Assert.IsTrue(ResourceExistsOnDisk(a.ModelResourcePath), $"Ancora '{a.AnchorNpcId}' modelo ausente: '{a.ModelResourcePath}'");
            foreach (var p in props)
                Assert.IsTrue(ResourceExistsOnDisk(p.FallbackResourcePath), $"Prop '{p.SlotId}' fallback ausente: '{p.FallbackResourcePath}'");
        }

        // ==================== 2. TERRA NOVA ORBITAL ENTRY RULES ====================

        [Test]
        public void TerraNovaOrbitalEntryRules_CoversAllChaptersOneThroughTenAndEpilogue()
        {
            Assert.AreEqual("planet_fenda", TerraNovaOrbitalEntryRules.FendaSpacePlanetId);
            Assert.AreEqual("planet_eclipse", TerraNovaOrbitalEntryRules.EclipseSpacePlanetId);
            Assert.AreEqual("planet_mar_nevoa", TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId);
            Assert.AreEqual("planet_anu_core", TerraNovaOrbitalEntryRules.CoracaoAnuSpacePlanetId);
            Assert.AreEqual("planet_porto_livre", TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId);

            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFendaPlanetId("planet_fenda"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFendaPlanetId("planet_fenda_destrocos"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsEclipsePlanetId("planet_eclipse"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsEclipsePlanetId("planet_eclipse_perpetuo"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsEclipsePlanetId("planet_santuario_eclipse"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMarDeNevoaPlanetId("planet_mar_nevoa"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMarDeNevoaPlanetId("mar_nevoa_omega"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMarDeNevoaPlanetId("planet_mar_nevoa_omega"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsCoracaoAnuPlanetId("planet_anu_core"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsCoracaoAnuPlanetId("planet_coracao_anu"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPortoLivrePlanetId("planet_porto_livre"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPortoLivrePlanetId("porto_livre_anu"));

            string[] allPlayablePlanetIds =
            {
                PlanetConquestManager.Chapter01OriginPlanetId, // Cap. I Khar-Dun
                TerraNovaOrbitalEntryRules.VaelMoraSpacePlanetId, // Cap. II Vael-Mora
                TerraNovaOrbitalEntryRules.FerrumSpacePlanetId, // Cap. III Ferrum-IX
                TerraNovaOrbitalEntryRules.NoZeroSpacePlanetId, // Cap. IV No-Zero
                TerraNovaOrbitalEntryRules.MiragemSpacePlanetId, // Cap. V Miragem de Vidro
                TerraNovaOrbitalEntryRules.SelvaVyrSpacePlanetId, // Cap. VI Selva de Vyr
                TerraNovaOrbitalEntryRules.FendaSpacePlanetId, // Cap. VII Fenda dos Destrocos
                TerraNovaOrbitalEntryRules.EclipseSpacePlanetId, // Cap. VIII Eclipse Perpetuo
                TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId, // Cap. IX Mar de Nevoa
                TerraNovaOrbitalEntryRules.CoracaoAnuSpacePlanetId, // Cap. X Coracao de ANU
                TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId, // Epilogo Porto Livre
                TerraNovaOrbitalEntryRules.TerraNovaPlanetId // Terra Nova
            };
            foreach (string id in allPlayablePlanetIds)
            {
                Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId(id),
                    $"Planeta jogavel '{id}' deve retornar true em IsPlayableSurfacePlanetId.");
            }
            Assert.IsFalse(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_inexistente_xyz"));
            Assert.IsFalse(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId(""));
            Assert.IsFalse(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId(null));
        }

        // ==================== 3. BESTIARIO & BOSS UNIQUE ITEM RULES ====================

        [Test]
        public void MonsterBestiaryAndBossUniqueItemRules_PreserveAliasesAndAntiLeakGuards()
        {
            // Aliases canonicos sem duplicar AllMonsters (11 Chefes planetarios preservados)
            Assert.AreEqual("rift_corsair_raider", MonsterBestiaryCodex.ResolveCanonicalSpeciesId("fenda_rift_hunter"));
            Assert.AreEqual("rift_chrono_golem", MonsterBestiaryCodex.ResolveCanonicalSpeciesId("fenda_hull_raider"));
            Assert.AreEqual("rift_void_dreadnought", MonsterBestiaryCodex.ResolveCanonicalSpeciesId("fenda_dark_cruiser_commander"));
            Assert.AreEqual("eclipse_umbral_warden", MonsterBestiaryCodex.ResolveCanonicalSpeciesId("eclipse_bicephalous_vanguard"));
            Assert.AreEqual("eclipse_umbral_warden", MonsterBestiaryCodex.ResolveCanonicalSpeciesId("nevoa_imperial_dreadnought_captain"));
            Assert.AreEqual("malakor_sovereign_eclipse", MonsterBestiaryCodex.ResolveCanonicalSpeciesId("boss_arquiteto_malakor"));

            var hunter = MonsterBestiaryCodex.GetMonster("fenda_rift_hunter");
            var raider = MonsterBestiaryCodex.GetMonster("fenda_hull_raider");
            var fendaBoss = MonsterBestiaryCodex.GetMonster("fenda_dark_cruiser_commander");
            var eclipseBoss = MonsterBestiaryCodex.GetMonster("eclipse_bicephalous_vanguard");
            var nevoaBoss = MonsterBestiaryCodex.GetMonster("nevoa_imperial_dreadnought_captain");
            var malakorBoss = MonsterBestiaryCodex.GetMonster("boss_arquiteto_malakor");

            Assert.IsNotNull(hunter);
            Assert.IsNotNull(raider);
            Assert.IsNotNull(fendaBoss);
            Assert.IsNotNull(eclipseBoss);
            Assert.IsNotNull(nevoaBoss);
            Assert.IsNotNull(malakorBoss);

            Assert.AreEqual(MonsterCombatRank.Soldier, hunter.Rank);
            Assert.AreEqual(MonsterCombatRank.Soldier, raider.Rank);
            Assert.AreEqual(MonsterCombatRank.UniqueBoss, fendaBoss.Rank);
            Assert.AreEqual(MonsterCombatRank.UniqueBoss, eclipseBoss.Rank);
            Assert.AreEqual(MonsterCombatRank.UniqueBoss, nevoaBoss.Rank);
            Assert.AreEqual(MonsterCombatRank.UniqueBoss, malakorBoss.Rank);

            // Contagem de chefes unicos no catalogo principal nao duplicada por aliases
            int uniqueBossCount = MonsterBestiaryCodex.AllMonsters.Count(m => m.IsBoss || m.Rank == MonsterCombatRank.UniqueBoss);
            Assert.GreaterOrEqual(uniqueBossCount, 11);
            Assert.AreEqual(
                MonsterBestiaryCodex.AllMonsters.Count,
                MonsterBestiaryCodex.AllMonsters.Select(m => m.SpeciesId).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                "Aliases nao devem criar entradas duplicadas em AllMonsters.");

            // Mapeamento BossUniqueItemRules para aliases de Chefes Fases 7-10
            Assert.IsTrue(BossUniqueItemRules.IsBossSourceSpeciesForItem(BossUniqueItemRules.AnelSingularidadeFendaId, "fenda_dark_cruiser_commander"));
            Assert.IsTrue(BossUniqueItemRules.IsBossSourceSpeciesForItem(BossUniqueItemRules.BaluarteEclipseEternoId, "eclipse_bicephalous_vanguard"));
            Assert.IsTrue(BossUniqueItemRules.IsBossSourceSpeciesForItem(BossUniqueItemRules.BaluarteEclipseEternoId, "nevoa_imperial_dreadnought_captain"));
            Assert.IsTrue(BossUniqueItemRules.IsBossSourceSpeciesForItem(BossUniqueItemRules.MedalhaoEterMalakorId, "boss_arquiteto_malakor"));

            Assert.AreEqual(BossUniqueItemRules.AnelSingularidadeFendaId, BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies("fenda_dark_cruiser_commander"));
            Assert.AreEqual(BossUniqueItemRules.BaluarteEclipseEternoId, BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies("eclipse_bicephalous_vanguard"));
            Assert.AreEqual(BossUniqueItemRules.BaluarteEclipseEternoId, BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies("nevoa_imperial_dreadnought_captain"));
            Assert.AreEqual(BossUniqueItemRules.MedalhaoEterMalakorId, BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies("boss_arquiteto_malakor"));
            Assert.IsNull(BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies("fenda_rift_hunter"));
            Assert.IsNull(BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies("fenda_hull_raider"));

            // Blindagem anti-loja, anti-sucata, anti-bau comum e anti-mob comum preservada
            foreach (string bossItemId in BossUniqueItemRules.AllBossExclusiveIds)
            {
                Assert.IsTrue(BossUniqueItemRules.IsBossExclusive(bossItemId));
                Assert.IsFalse(BossUniqueItemRules.CanAppearInShopForSale(bossItemId), $"BossUnique '{bossItemId}' jamais pode ser vendido em loja.");
                Assert.IsFalse(BossUniqueItemRules.CanDropInRegularChest(bossItemId), $"BossUnique '{bossItemId}' jamais pode cair em bau comum.");
                var def = ItemCatalog.Get(bossItemId);
                if (def != null)
                {
                    Assert.IsFalse(BossUniqueItemRules.CanAppearInShopForSale(def));
                    Assert.IsFalse(BossUniqueItemRules.CanBeQuickSoldAsJunk(def), $"BossUnique '{bossItemId}' jamais pode entrar em vender sucata.");
                }
                Assert.IsFalse(BossUniqueItemRules.CanItemDropFromMonster(bossItemId, hunter), $"Soldado comum jamais pode dropar '{bossItemId}'.");
                Assert.IsFalse(BossUniqueItemRules.CanItemDropFromMonster(bossItemId, raider, MonsterCombatRank.General), $"General jamais pode dropar '{bossItemId}'.");
                Assert.IsTrue(BossUniqueItemRules.CanItemDropFromMonster(bossItemId, malakorBoss), $"UniqueBoss deve poder dropar '{bossItemId}'.");
            }
        }

        // ==================== 4. CREW BANTER CATALOG & DIRECTOR ====================

        [Test]
        public void CrewLiveBanterDirector_ReplacesBearerFiltersHeroesFallsBackAndRespectsCooldowns()
        {
            // Substituicao de [Portador] / [Nome]
            string formatted = CrewDialogueAndBanterCatalog.FormatLineForBearer("[Portador] e [Nome] ergueram a espada.", "Angelica");
            Assert.AreEqual("Angelica e Angelica ergueram a espada.", formatted);
            StringAssert.DoesNotContain("[Portador]", formatted);
            StringAssert.DoesNotContain("[Nome]", formatted);

            // Filtro por herois recrutados + fallback seguro para protagonista
            var session = new GameSession();
            var director = new CrewLiveBanterDirector();
            director.Reset();
            director.GlobalMinGapSeconds = 5f;
            director.SetCategoryCooldown(CrewLiveBanterEvent.CombatStart, 20f);

            var emptyRecruited = new HashSet<string>();
            var fallback = CrewLiveBanterDirector.BuildProtagonistFallback(CrewLiveBanterEvent.CombatStart);
            Assert.IsNotNull(fallback);
            Assert.AreEqual(1, fallback.Lines.Count);
            var fallbackDisplay = CrewLiveBanterDirector.BuildDisplayLine(fallback, "Lyra");
            Assert.IsTrue(fallbackDisplay.UsedProtagonistFallback);
            StringAssert.Contains("Lyra", fallbackDisplay.FormattedLine);
            StringAssert.DoesNotContain("[Portador]", fallbackDisplay.FormattedLine);

            // Sem herois recrutados, qualquer banter selecionado nao deve exigir heroi ausente
            var pickedEmpty = CrewLiveBanterDirector.SelectBanter(CrewLiveBanterEvent.CombatStart, emptyRecruited, seed: 1);
            Assert.IsNotNull(pickedEmpty);
            Assert.IsTrue(pickedEmpty.RequiredLegendaryIds == null || pickedEmpty.RequiredLegendaryIds.Length == 0,
                "Com zero lendarios recrutados, nenhum banter de heroi bloqueado pode ser selecionado.");

            // Cooldown por categoria e gap global
            var first = director.TryTrigger(CrewLiveBanterEvent.CombatStart, session, null, nowSecondsOverride: 100f, seedOverride: 1);
            Assert.IsNotNull(first);
            Assert.IsFalse(director.CanTrigger(CrewLiveBanterEvent.CombatStart, 102f), "Gap global de 5s deve bloquear trigger imediato.");
            Assert.IsFalse(director.CanTrigger(CrewLiveBanterEvent.CritHit, 103f), "Gap global de 5s deve bloquear outra categoria.");
            Assert.IsFalse(director.CanTrigger(CrewLiveBanterEvent.CombatStart, 112f), "Cooldown de 20s da categoria deve bloquear repeticao.");
            Assert.IsTrue(director.CanTrigger(CrewLiveBanterEvent.CritHit, 106f), "Outra categoria deve liberar apos gap global.");
            Assert.IsTrue(director.CanTrigger(CrewLiveBanterEvent.CombatStart, 121f), "Categoria deve liberar apos cooldown.");

            // Anti-repeticao evita repetir o mesmo BanterId imediatamente quando ha opcoes suficientes
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { first.BanterId };
            var second = director.TryTrigger(CrewLiveBanterEvent.CombatStart, session, null, nowSecondsOverride: 130f, seedOverride: 1);
            Assert.IsNotNull(second);
            if (CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.CombatStart && (b.RequiredLegendaryIds == null || b.RequiredLegendaryIds.Length == 0)) > 1)
            {
                Assert.IsFalse(seen.Contains(second.BanterId), "Anti-repeticao deve evitar devolver o mesmo BanterId consecutivamente.");
            }
            StringAssert.DoesNotContain("[Portador]", second.FormattedLine);
        }

        // ==================== 5. BGM, LOADING, JACKPOT & CENAS .UNITY ====================

        [Test]
        public void AudioLoadingJackpotAndSceneBuildSettings_AreIntegratedWithMatchingGuids()
        {
            // BGM enum e metadados
            GameBgmTrack[] newTracks =
            {
                GameBgmTrack.SelvaVyr,
                GameBgmTrack.FendaDestrocos,
                GameBgmTrack.EclipsePerpetuo,
                GameBgmTrack.MarDeNevoa,
                GameBgmTrack.CoracaoAnu,
                GameBgmTrack.PortoLivreAnu
            };
            foreach (var track in newTracks)
            {
                string stem = GameAudioManager.GetBgmFileStem(track);
                Assert.IsFalse(string.IsNullOrWhiteSpace(stem), $"Stem vazio para {track}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(GameAudioManager.GetTrackTitle(track)), $"Titulo vazio para {track}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(GameAudioManager.GetTrackSubtitle(track)), $"Subtitulo vazio para {track}");
                Assert.IsTrue(ResourceExistsOnDisk("Audio/BGM/" + stem), $"Arquivo BGM ausente para {track}: Audio/BGM/{stem}.ogg");
            }

            // Loading map IDs
            Assert.AreEqual("planet_fenda_destrocos", MapTransitionLoadingController.ResolveDefaultMapIdForScene(FendaDestrocosIds.SceneName));
            Assert.AreEqual("planet_santuario_eclipse", MapTransitionLoadingController.ResolveDefaultMapIdForScene(EclipsePerpetuoIds.SceneName));
            Assert.AreEqual("planet_mar_nevoa_omega", MapTransitionLoadingController.ResolveDefaultMapIdForScene(MarDeNevoaIds.SceneName));
            Assert.AreEqual("planet_coracao_anu", MapTransitionLoadingController.ResolveDefaultMapIdForScene(CoracaoAnuIds.SceneName));
            Assert.AreEqual("planet_porto_livre", MapTransitionLoadingController.ResolveDefaultMapIdForScene(CoracaoAnuIds.EpilogueSceneName));

            // Jackpot Goblin permitido em Fases 7-10 e bloqueado no Epilogo pacifico
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed(FendaDestrocosIds.SceneName, false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed(EclipsePerpetuoIds.SceneName, false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed(MarDeNevoaIds.SceneName, false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed(CoracaoAnuIds.SceneName, false, false, false));
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed(CoracaoAnuIds.EpilogueSceneName, false, false, false));

            // Integridade das 5 cenas .unity, m_Script GUID, EditorBuildSettings e PlanetDiscoverDesktopBuilder
            string repoRoot = ResolveRepoRoot();
            string ebsText = File.ReadAllText(Path.Combine(repoRoot, "Game", "ProjectSettings", "EditorBuildSettings.asset"));
            string builderText = File.ReadAllText(Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Editor", "PlanetDiscoverDesktopBuilder.cs"));

            var scenes = new[]
            {
                (Scene: "Assets/Scenes/Scene_FendaDestrocos.unity", Controller: "Game/Assets/Scripts/Presentation/FendaDestrocos/FendaDestrocosRuntimeController.cs"),
                (Scene: "Assets/Scenes/Scene_EclipsePerpetuo.unity", Controller: "Game/Assets/Scripts/Presentation/EclipsePerpetuo/EclipsePerpetuoRuntimeController.cs"),
                (Scene: "Assets/Scenes/Scene_MarDeNevoa.unity", Controller: "Game/Assets/Scripts/Presentation/MarDeNevoa/MarDeNevoaRuntimeController.cs"),
                (Scene: "Assets/Scenes/Scene_CoracaoAnu.unity", Controller: "Game/Assets/Scripts/Presentation/CoracaoAnu/CoracaoAnuRuntimeController.cs"),
                (Scene: "Assets/Scenes/Scene_PortoLivreAnu.unity", Controller: "Game/Assets/Scripts/Presentation/CoracaoAnu/PortoLivreAnuRuntimeController.cs")
            };

            foreach (var entry in scenes)
            {
                string scenePath = Path.Combine(repoRoot, "Game", entry.Scene);
                string sceneMetaPath = scenePath + ".meta";
                string ctrlMetaPath = Path.Combine(repoRoot, entry.Controller) + ".meta";

                Assert.IsTrue(File.Exists(scenePath), $"Cena ausente: {entry.Scene}");
                Assert.IsTrue(File.Exists(sceneMetaPath), $"Meta de cena ausente: {entry.Scene}.meta");
                Assert.IsTrue(File.Exists(ctrlMetaPath), $"Meta de controller ausente: {entry.Controller}.meta");

                string yaml = File.ReadAllText(scenePath);
                StringAssert.StartsWith("%YAML 1.1", yaml, $"Cabecalho YAML invalido em {entry.Scene}");
                StringAssert.Contains("%TAG !u! tag:unity3d.com,2011:", yaml, $"TAG Unity YAML ausente em {entry.Scene}");

                var docIds = Regex.Matches(yaml, @"^--- !u!\d+ &(-?\d+)", RegexOptions.Multiline)
                    .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                Assert.GreaterOrEqual(docIds.Count, 10, $"Poucos documentos YAML em {entry.Scene}");
                Assert.AreEqual(docIds.Count, docIds.Distinct().Count(), $"fileIDs duplicados em {entry.Scene}");

                string sceneGuid = Regex.Match(File.ReadAllText(sceneMetaPath), @"guid:\s*([0-9a-f]{32})").Groups[1].Value;
                string ctrlGuid = Regex.Match(File.ReadAllText(ctrlMetaPath), @"guid:\s*([0-9a-f]{32})").Groups[1].Value;
                Assert.AreEqual(32, sceneGuid.Length);
                Assert.AreEqual(32, ctrlGuid.Length);

                StringAssert.Contains($"guid: {ctrlGuid}", yaml, $"m_Script GUID em {entry.Scene} nao bate com {entry.Controller}.meta");

                var ebsMatch = Regex.Match(ebsText, @"enabled:\s*1\s*\r?\n\s*path:\s*" + Regex.Escape(entry.Scene) + @"\s*\r?\n\s*guid:\s*([0-9a-f]{32})");
                Assert.IsTrue(ebsMatch.Success, $"Cena '{entry.Scene}' ausente ou desabilitada em EditorBuildSettings.asset");
                Assert.AreEqual(sceneGuid, ebsMatch.Groups[1].Value, $"GUID em EditorBuildSettings.asset nao bate com {entry.Scene}.meta");

                StringAssert.Contains($"\"{entry.Scene}\"", builderText, $"Cena '{entry.Scene}' ausente em PlanetDiscoverDesktopBuilder.cs");
            }
        }
    }
}
