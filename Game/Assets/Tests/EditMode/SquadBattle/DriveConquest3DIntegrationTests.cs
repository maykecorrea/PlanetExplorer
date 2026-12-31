using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Integracao pure-Core do pacote 3D de Conquista Planetaria vindo do Drive:
    /// 18 monstros neutros (cq01..cq18), 2 novas unidades Arconde (esporo volatil e golem coletor),
    /// 7 upgrades de malha (5 generais + 2 unidades ANU), stats do VoidWorkerGolem,
    /// unicidade global de GUIDs .meta, spawn real de 18/18 creep_* nos teatros e
    /// validacao de referencias das 3 torres de alto nivel em SquadVisualKit.cs.
    /// </summary>
    public sealed class DriveConquest3DIntegrationTests
    {
        private const long MinDeliveredFbxBytes = 512000L; // 500 KB

        private static readonly Regex GuidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex MeshCompressionZeroRegex = new Regex(@"^\s*meshCompression:\s*0\s*$", RegexOptions.Multiline);
        private static readonly Regex BakeAxisConversionZeroRegex = new Regex(@"^\s*bakeAxisConversion:\s*0\s*$", RegexOptions.Multiline);

        private sealed class UnitModelSpec
        {
            public readonly string UnitId;
            public readonly string ModelPath;

            public UnitModelSpec(string unitId, string modelPath)
            {
                UnitId = unitId;
                ModelPath = modelPath;
            }
        }

        private static readonly UnitModelSpec[] ConquestMonsterSpecs =
        {
            new UnitModelSpec("creep_sapo", "Models/ConquestMonsters/cq01_lebre_farpa_quartzo"),
            new UnitModelSpec("creep_trilobita", "Models/ConquestMonsters/cq02_acaro_ferreiro"),
            new UnitModelSpec("creep_guaxinim", "Models/ConquestMonsters/cq03_morcego_lodo_fosforico"),
            new UnitModelSpec("creep_calice", "Models/ConquestMonsters/cq04_andarilho_fungico"),
            new UnitModelSpec("creep_cao", "Models/ConquestMonsters/cq05_hiena_escoria"),
            new UnitModelSpec("creep_espreitador", "Models/ConquestMonsters/cq06_camaleao_lamina"),
            new UnitModelSpec("creep_farol", "Models/ConquestMonsters/cq07_vigia_mil_olhos"),
            new UnitModelSpec("creep_pangolim", "Models/ConquestMonsters/cq08_bisao_basalto"),
            new UnitModelSpec("creep_goblin", "Models/ConquestMonsters/cq09_rato_garimpeiro"),
            new UnitModelSpec("creep_wyvern", "Models/ConquestMonsters/cq10_serpe_tempestade_ionica"),
            new UnitModelSpec("creep_hidra_orq", "Models/ConquestMonsters/cq11_colosso_luloide_pantano"),
            new UnitModelSpec("creep_escorp_carm", "Models/ConquestMonsters/cq12_centauro_aranha_obsidiana"),
            new UnitModelSpec("creep_devorador_fauces", "Models/ConquestMonsters/cq13_ogro_ferro_fundido"),
            new UnitModelSpec("creep_dragao_3cab", "Models/ConquestMonsters/cq14_manticora_alada_elemental"),
            new UnitModelSpec("creep_dragao", "Models/ConquestMonsters/cq15_tita_escavador_ancestral"),
            new UnitModelSpec("creep_cosmo_leviata", "Models/ConquestMonsters/cq16_raia_vazio_abissal"),
            new UnitModelSpec("creep_cosmo_hierof", "Models/ConquestMonsters/cq17_arauto_cefalopode_eclipse"),
            new UnitModelSpec("creep_cosmo_dragon", "Models/ConquestMonsters/cq18_serpente_dragao_estelar"),
        };

        private static readonly UnitModelSpec[] NewArchonUnitSpecs =
        {
            new UnitModelSpec("arc_sw_volatile", "Models/ArchonBase/Units/archon_sw_volatile_spore"),
            new UnitModelSpec("void_coletor_golem", "Models/ArchonBase/Units/archon_harvester_golem"),
        };

        private static readonly string[] UpgradedModelPaths =
        {
            "Models/ArchonBase/Generals/gen_archon_vorath",
            "Models/ArchonBase/Generals/gen_archon_nyxara",
            "Models/ArchonBase/Generals/gen_archon_kralox",
            "Models/ArchonBase/Generals/gen_archon_zephyra",
            "Models/ArchonBase/Generals/gen_archon_morthael",
            "Models/SquadBattle/Units/anu_inf_stealth",
            "Models/SquadBattle/Units/anu_det_probe",
        };

        private static readonly string[] HighTierTowerPaths =
        {
            "Models/SquadBattle/Base/anu_spire_tower",
            "Models/ArchonBase/Props/archon_dark_citadel_spire",
            "Models/ArchonBase/Props/archon_defense_turret",
        };

        private static readonly string[] HighTierTowerConstants =
        {
            "AnuSpireTowerPath",
            "ArchonDarkCitadelSpirePath",
            "ArchonDefenseTurretPath",
        };

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ResolveResourcesPath(string resourcesRoot, string relNoExt, string ext)
        {
            return Path.Combine(resourcesRoot, relNoExt.Replace('/', Path.DirectorySeparatorChar) + ext);
        }

        private static bool ExistsNonEmptyModelOnDisk(string resourcesRoot, string relNoExt)
        {
            if (string.IsNullOrWhiteSpace(relNoExt)) return false;
            string fbx = ResolveResourcesPath(resourcesRoot, relNoExt, ".fbx");
            if (File.Exists(fbx) && new FileInfo(fbx).Length > 0L) return true;
            string prefab = ResolveResourcesPath(resourcesRoot, relNoExt, ".prefab");
            return File.Exists(prefab) && new FileInfo(prefab).Length > 0L;
        }

        private static string ValidateFbxAndMeta(string resourcesRoot, string relNoExt, string label)
        {
            string fbxPath = ResolveResourcesPath(resourcesRoot, relNoExt, ".fbx");
            Assert.IsTrue(File.Exists(fbxPath), $"{label}: FBX ausente em disco -> {fbxPath}");
            long length = new FileInfo(fbxPath).Length;
            Assert.GreaterOrEqual(length, MinDeliveredFbxBytes,
                $"{label}: FBX menor que 500 KB ({length} bytes) -> {fbxPath}");

            string metaPath = fbxPath + ".meta";
            Assert.IsTrue(File.Exists(metaPath), $"{label}: arquivo .fbx.meta ausente -> {metaPath}");
            string metaText = File.ReadAllText(metaPath);

            Match guidMatch = GuidRegex.Match(metaText);
            Assert.IsTrue(guidMatch.Success, $"{label}: GUID lowercase 32-hex invalido/ausente em {metaPath}");
            Assert.IsTrue(MeshCompressionZeroRegex.IsMatch(metaText),
                $"{label}: meshCompression: 0 ausente em {metaPath}");
            Assert.IsTrue(BakeAxisConversionZeroRegex.IsMatch(metaText),
                $"{label}: bakeAxisConversion: 0 ausente em {metaPath}");

            return guidMatch.Groups[1].Value;
        }

        [Test]
        public void ConquestMonsters_All18Fbxs_PassHygieneAndCatalogAndFallbackChecks()
        {
            SquadConquestCatalog.EnsureInitialized();
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            Assert.AreEqual(18, ConquestMonsterSpecs.Length, "Esperados exatamente 18 monstros cq01..cq18.");

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ConquestMonsterSpecs.Length; i++)
            {
                UnitModelSpec spec = ConquestMonsterSpecs[i];
                Assert.IsTrue(seenIds.Add(spec.UnitId), $"UnitId duplicado: {spec.UnitId}");
                Assert.IsTrue(seenPaths.Add(spec.ModelPath), $"ModelPath duplicado: {spec.ModelPath}");

                string guid = ValidateFbxAndMeta(resourcesRoot, spec.ModelPath, $"ConquestMonster[{spec.UnitId}]");
                Assert.IsTrue(seenGuids.Add(guid), $"GUID duplicado entre ConquestMonsters: {guid} ({spec.UnitId})");

                SquadUnitDef unit = SquadCatalog.Unit(spec.UnitId);
                Assert.IsNotNull(unit, $"Creep ausente em SquadCatalog: {spec.UnitId}");
                Assert.AreEqual(spec.ModelPath, unit.ModelPath,
                    $"ModelPath divergente em SquadCatalog para {spec.UnitId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(unit.FallbackModelPath),
                    $"FallbackModelPath vazio para {spec.UnitId}");
                Assert.IsTrue(ExistsNonEmptyModelOnDisk(resourcesRoot, unit.FallbackModelPath),
                    $"FallbackModelPath ausente em disco para {spec.UnitId}: {unit.FallbackModelPath}");
            }
        }

        [Test]
        public void NewArchonUnits_BothFbxs_PassHygieneAndCatalogAndFallbackChecks()
        {
            SquadConquestCatalog.EnsureInitialized();
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            Assert.AreEqual(2, NewArchonUnitSpecs.Length, "Esperadas exatamente 2 novas unidades Arconde do Drive.");

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < NewArchonUnitSpecs.Length; i++)
            {
                UnitModelSpec spec = NewArchonUnitSpecs[i];
                string guid = ValidateFbxAndMeta(resourcesRoot, spec.ModelPath, $"NewArchonUnit[{spec.UnitId}]");
                Assert.IsTrue(seenGuids.Add(guid), $"GUID duplicado entre NewArchonUnits: {guid} ({spec.UnitId})");

                SquadUnitDef unit = SquadCatalog.Unit(spec.UnitId);
                Assert.IsNotNull(unit, $"Unidade Arconde ausente em SquadCatalog: {spec.UnitId}");
                Assert.AreEqual(spec.ModelPath, unit.ModelPath,
                    $"ModelPath divergente em SquadCatalog para {spec.UnitId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(unit.FallbackModelPath),
                    $"FallbackModelPath vazio para {spec.UnitId}");
                Assert.IsTrue(ExistsNonEmptyModelOnDisk(resourcesRoot, unit.FallbackModelPath),
                    $"FallbackModelPath ausente em disco para {spec.UnitId}: {unit.FallbackModelPath}");
            }
        }

        [Test]
        public void UpgradedModels_All7Fbxs_PassSizeAndMetaHygieneChecks()
        {
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            Assert.AreEqual(7, UpgradedModelPaths.Length, "Esperados exatamente 7 FBXs atualizados.");

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < UpgradedModelPaths.Length; i++)
            {
                string rel = UpgradedModelPaths[i];
                string guid = ValidateFbxAndMeta(resourcesRoot, rel, $"UpgradedModel[{rel}]");
                Assert.IsTrue(seenGuids.Add(guid), $"GUID duplicado entre UpgradedModels: {guid} ({rel})");
            }
        }

        [Test]
        public void All27DeliveredFbxs_HaveGloballyUniqueMetaGuidsWithinModelTrees()
        {
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            var all27RelPaths = new List<string>(27);
            for (int i = 0; i < ConquestMonsterSpecs.Length; i++)
                all27RelPaths.Add(ConquestMonsterSpecs[i].ModelPath);
            for (int i = 0; i < NewArchonUnitSpecs.Length; i++)
                all27RelPaths.Add(NewArchonUnitSpecs[i].ModelPath);
            for (int i = 0; i < UpgradedModelPaths.Length; i++)
                all27RelPaths.Add(UpgradedModelPaths[i]);
            Assert.AreEqual(27, all27RelPaths.Count, "O pacote Drive deve conter exatamente 27 FBXs.");

            var targetGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < all27RelPaths.Count; i++)
            {
                string rel = all27RelPaths[i];
                string metaPath = ResolveResourcesPath(resourcesRoot, rel, ".fbx.meta");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {metaPath}");
                Match m = GuidRegex.Match(File.ReadAllText(metaPath));
                Assert.IsTrue(m.Success, $"GUID invalido em {metaPath}");
                string guid = m.Groups[1].Value;
                if (targetGuids.TryGetValue(guid, out string existingRel))
                    Assert.Fail($"Colisao de GUID entre os 27 FBXs: {guid} ({existingRel} vs {rel})");
                targetGuids[guid] = rel;
            }

            string[] scanFolders =
            {
                Path.Combine(resourcesRoot, "Models", "ConquestMonsters"),
                Path.Combine(resourcesRoot, "Models", "ArchonBase"),
                Path.Combine(resourcesRoot, "Models", "SquadBattle"),
            };

            var guidOccurrences = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (int f = 0; f < scanFolders.Length; f++)
            {
                string folder = scanFolders[f];
                Assert.IsTrue(Directory.Exists(folder), $"Pasta ausente na varredura de GUIDs: {folder}");
                string[] metas = Directory.GetFiles(folder, "*.meta", SearchOption.AllDirectories);
                for (int i = 0; i < metas.Length; i++)
                {
                    Match m = GuidRegex.Match(File.ReadAllText(metas[i]));
                    if (!m.Success) continue;
                    string guid = m.Groups[1].Value;
                    if (!targetGuids.ContainsKey(guid)) continue;
                    if (!guidOccurrences.TryGetValue(guid, out List<string> list))
                    {
                        list = new List<string>();
                        guidOccurrences[guid] = list;
                    }
                    list.Add(metas[i]);
                }
            }

            var errors = new List<string>();
            foreach (var kv in targetGuids)
            {
                int count = guidOccurrences.TryGetValue(kv.Key, out List<string> list) ? list.Count : 0;
                if (count != 1)
                {
                    string paths = list != null ? string.Join(", ", list) : "nenhum";
                    errors.Add($"{kv.Value} (guid={kv.Key}): ocorrencias={count} [{paths}]");
                }
            }
            Assert.IsEmpty(errors, "Colisoes ou ausencias de GUID nos 27 FBXs:\n" + string.Join("\n", errors));
        }

        [Test]
        public void VoidWorkerGolem_IsRegisteredTrainableInVoidMineExtractor_AndMatchesExpWorkerGolemStats()
        {
            SquadConquestCatalog.EnsureInitialized();

            Assert.AreEqual("void_coletor_golem", SquadConquestCatalog.VoidWorkerGolem);

            SquadUnitDef voidGolem = SquadCatalog.Unit(SquadConquestCatalog.VoidWorkerGolem);
            SquadUnitDef expGolem = SquadCatalog.Unit(SquadConquestCatalog.ExpWorkerGolem);
            Assert.IsNotNull(voidGolem, "void_coletor_golem ausente em SquadCatalog.");
            Assert.IsNotNull(expGolem, "exp_coletor_golem ausente em SquadCatalog.");

            SquadBuildingDef extractor = SquadCatalog.Building(SquadConquestCatalog.VoidMineExtractor);
            Assert.IsNotNull(extractor, "VoidMineExtractor ausente em SquadCatalog.");
            CollectionAssert.Contains(extractor.Trains, SquadConquestCatalog.VoidWorkerGolem,
                "VoidMineExtractor.Trains deve incluir void_coletor_golem.");

            Assert.AreEqual(SquadFaction.Void, voidGolem.Faction);
            Assert.AreEqual(SquadUnitRole.Worker, voidGolem.Role);
            Assert.AreEqual(SquadTroopBranch.Worker, voidGolem.Branch);
            Assert.AreEqual(3, voidGolem.RequiredStructureLevel);
            Assert.AreEqual("Models/ArchonBase/Units/archon_harvester_golem", voidGolem.ModelPath);

            Assert.AreEqual(expGolem.MaxHp, voidGolem.MaxHp);
            Assert.AreEqual(expGolem.Armor, voidGolem.Armor);
            Assert.AreEqual(expGolem.ArmorType, voidGolem.ArmorType);
            Assert.AreEqual(expGolem.Damage, voidGolem.Damage);
            Assert.AreEqual(expGolem.AttackRange, voidGolem.AttackRange, 0.001f);
            Assert.AreEqual(expGolem.AttackCooldown, voidGolem.AttackCooldown, 0.001f);
            Assert.AreEqual(expGolem.MoveSpeed, voidGolem.MoveSpeed, 0.001f);
            Assert.AreEqual(expGolem.SightRange, voidGolem.SightRange, 0.001f);
            Assert.AreEqual(expGolem.Radius, voidGolem.Radius, 0.001f);
            Assert.AreEqual(expGolem.Supply, voidGolem.Supply);
            Assert.AreEqual(expGolem.CostMinerals, voidGolem.CostMinerals);
            Assert.AreEqual(expGolem.CostMetals, voidGolem.CostMetals);
            Assert.AreEqual(expGolem.TrainSeconds, voidGolem.TrainSeconds, 0.001f);
            Assert.AreEqual(expGolem.RequiredStructureLevel, voidGolem.RequiredStructureLevel);
            Assert.AreEqual(expGolem.XpValue, voidGolem.XpValue);
            Assert.AreEqual(expGolem.BountyMinerals, voidGolem.BountyMinerals);
        }

        [Test]
        public void All18ConquestCreeps_SpawnAcrossRealNamedTheaters()
        {
            SquadConquestCatalog.EnsureInitialized();

            var theaters = new List<SquadPlanetTheaterSpec>();
            theaters.AddRange(SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters());
            theaters.AddRange(SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters());
            Assert.GreaterOrEqual(theaters.Count, 25, "Esperados pelo menos 25 teatros RTS mapeados.");

            var spawnedNeutralIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < theaters.Count; i++)
            {
                SquadPlanetTheaterSpec spec = theaters[i];
                if (spec == null || !spec.SupportsRts) continue;

                SquadMapLayout layout = SquadMapCatalog.LayoutForTheater(spec);
                var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, seed: 101 + i);
                sim.FogEnabled = false;
                SquadMapCatalog.BuildForPlanet(sim, spec, Array.Empty<SquadHeroDef>(), voidHero: null, startWithoutPlayerMain: false);

                for (int eIdx = 0; eIdx < sim.Entities.Count; eIdx++)
                {
                    SquadEntity e = sim.Entities[eIdx];
                    if (e.Faction == SquadFaction.Neutral && e.Kind == SquadEntityKind.Unit && !string.IsNullOrEmpty(e.DefId))
                        spawnedNeutralIds.Add(e.DefId);
                }
            }

            var missing = ConquestMonsterSpecs
                .Select(s => s.UnitId)
                .Where(id => !spawnedNeutralIds.Contains(id))
                .ToList();

            Assert.IsEmpty(missing,
                "Creeps que nao spawnaram em nenhum teatro RTS nomeado:\n" + string.Join("\n", missing));
        }

        [Test]
        public void HighTierTowerFbxs_ExistOnDisk_AndAreReferencedInSquadVisualKit()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            for (int i = 0; i < HighTierTowerPaths.Length; i++)
            {
                string rel = HighTierTowerPaths[i];
                string fbxPath = ResolveResourcesPath(resourcesRoot, rel, ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), $"Torre high-tier ausente em disco: {fbxPath}");
                Assert.Greater(new FileInfo(fbxPath).Length, 0L, $"Torre high-tier vazia em disco: {fbxPath}");
                string metaPath = fbxPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente para torre high-tier: {metaPath}");
                Assert.IsTrue(GuidRegex.IsMatch(File.ReadAllText(metaPath)),
                    $"GUID invalido no meta da torre high-tier: {metaPath}");
            }

            string visualKitPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadVisualKit.cs");
            Assert.IsTrue(File.Exists(visualKitPath), $"SquadVisualKit.cs ausente: {visualKitPath}");
            string source = File.ReadAllText(visualKitPath);

            for (int i = 0; i < HighTierTowerPaths.Length; i++)
            {
                StringAssert.Contains(HighTierTowerPaths[i], source,
                    $"Path da torre high-tier nao encontrado em SquadVisualKit.cs: {HighTierTowerPaths[i]}");
            }
            for (int i = 0; i < HighTierTowerConstants.Length; i++)
            {
                StringAssert.Contains(HighTierTowerConstants[i], source,
                    $"Constante da torre high-tier nao encontrada em SquadVisualKit.cs: {HighTierTowerConstants[i]}");
            }
        }
    }
}
