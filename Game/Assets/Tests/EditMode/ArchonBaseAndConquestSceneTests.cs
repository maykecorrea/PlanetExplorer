using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.ArchonBase;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class ArchonBaseAndConquestSceneTests
    {
        private const string PendingArchonWarTableStationId = "war_table_imperial";
        private const string PendingArchonWarTablePrimaryPath = "Models/ArchonBase/archon_war_table";
        private const string PendingArchonWarTableFallbackPath = "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk";

        private static readonly string[] ModelExtensions = { ".fbx", ".obj", ".prefab" };

        private static readonly string[] ExpectedConquestArchonAndSecretScenes =
        {
            "Scene_ArchonBase",
            "Scene_PlanetaryConquest",
            "Scene_Secret_SantuarioEter",
            "Scene_Secret_OrbeObsidiana",
            "Scene_Secret_NebulaDraconis",
            "Scene_Secret_TalassaGelada",
            "Scene_Secret_ForjaEter",
            "Scene_Secret_TronoEstrelas"
        };

        private static readonly string[] RequiredArchonBuildingKeys =
        {
            "archon_cathedral_citadel",
            "archon_legion_crypt",
            "archon_generals_altar",
            "archon_war_obelisk",
            "archon_void_pylon",
            "archon_crimson_spire_tower",
            "archon_monster_abyss_pit",
            "archon_starship_dock",
            "archon_dark_extractor"
        };

        private static readonly string[] RequiredGeneralIds =
        {
            "gen_archon_vorath",
            "gen_archon_nyxara",
            "gen_archon_kralox",
            "gen_archon_zephyra",
            "gen_archon_morthael",
            "gen_archon_malakor_avatar"
        };

        private static readonly string[] RequiredArchonExpandedUnitIds =
        {
            "arc_inf_acolyte",
            "arc_inf_marksman",
            "arc_inf_stalker",
            "arc_inf_warlock",
            "arc_inf_bombardier",
            "arc_inf_templar",
            "archon_aa_orbital_flak",
            "archon_cosmic_wraith_fighter",
            "archon_cosmic_harpoon_corvette",
            "archon_air_siphon_frigate"
        };

        private static readonly Regex BuildSettingEntryRegex = new Regex(
            @"-\s*enabled:\s*([01])\s*\r?\n\s*path:\s*([^\r\n]+)\s*\r?\n\s*guid:\s*([0-9a-fA-F]{32})\b",
            RegexOptions.Multiline);

        private static readonly Regex BuildSettingRawEntryRegex = new Regex(
            @"^\s*-\s*enabled:\s*",
            RegexOptions.Multiline);

        private sealed class BuildSettingSceneEntry
        {
            public int Enabled;
            public string Path;
            public string Guid;
        }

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

        private static string ResolveProjectSettingsPath(string assetsRoot, string fileName)
        {
            string gameDir = Directory.GetParent(assetsRoot)?.FullName ?? assetsRoot;
            return Path.Combine(gameDir, "ProjectSettings", fileName);
        }

        private static string ResolveResourceAssetPath(string assetsRoot, string resourcePath, params string[] extensions)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return null;
            string basePath = Path.Combine(assetsRoot, "Resources", resourcePath.Replace('/', Path.DirectorySeparatorChar));
            for (int i = 0; i < extensions.Length; i++)
            {
                string fullPath = basePath + extensions[i];
                if (File.Exists(fullPath) && new FileInfo(fullPath).Length > 0)
                    return fullPath;
            }
            return null;
        }

        private static bool ResourceAssetExists(string assetsRoot, string resourcePath, params string[] extensions)
        {
            return ResolveResourceAssetPath(assetsRoot, resourcePath, extensions) != null;
        }

        private static string ReadMetaGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), $"Arquivo .meta ausente: {metaPath}");
            string text = File.ReadAllText(metaPath);
            var m = Regex.Match(text, @"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            Assert.IsTrue(m.Success, $"GUID 32-hex invalido ou ausente em: {metaPath}");
            return m.Groups[1].Value.ToLowerInvariant();
        }

        private static string AssertResourceAssetWithMetaGuid(string assetsRoot, string resourcePath, string context, params string[] extensions)
        {
            string fullPath = ResolveResourceAssetPath(assetsRoot, resourcePath, extensions);
            Assert.IsNotNull(fullPath, $"Asset ausente ou vazio (>0 bytes) para {context}: {resourcePath}");
            ReadMetaGuid(fullPath + ".meta");
            return fullPath;
        }

        private static List<string> ParseTrackedDriveFbxPaths(string archonControllerPath)
        {
            Assert.IsTrue(File.Exists(archonControllerPath), $"Controlador ausente: {archonControllerPath}");
            string src = File.ReadAllText(archonControllerPath);
            var blockMatch = Regex.Match(
                src,
                @"private\s+static\s+readonly\s+string\[\]\s+AllFiftyDriveFbxPaths\s*=\s*\{([\s\S]*?)\};");
            Assert.IsTrue(blockMatch.Success, "Array AllFiftyDriveFbxPaths nao encontrado em ArchonBaseRuntimeController.cs.");

            var paths = new List<string>();
            string[] lines = blockMatch.Groups[1].Value.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int commentIdx = line.IndexOf("//", StringComparison.Ordinal);
                if (commentIdx >= 0) line = line.Substring(0, commentIdx);
                foreach (Match m in Regex.Matches(line, @"""(Models/[^""]+)"""))
                    paths.Add(m.Groups[1].Value);
            }
            return paths;
        }

        private static List<BuildSettingSceneEntry> ParseBuildSettingEntries(string buildSettingsText)
        {
            var entries = new List<BuildSettingSceneEntry>();
            foreach (Match m in BuildSettingEntryRegex.Matches(buildSettingsText))
            {
                entries.Add(new BuildSettingSceneEntry
                {
                    Enabled = m.Groups[1].Value == "1" ? 1 : 0,
                    Path = m.Groups[2].Value.Trim(),
                    Guid = m.Groups[3].Value.ToLowerInvariant()
                });
            }
            int rawCount = BuildSettingRawEntryRegex.Matches(buildSettingsText).Count;
            Assert.AreEqual(rawCount, entries.Count,
                $"EditorBuildSettings.asset possui entrada malformada (raw={rawCount}, parsed={entries.Count}).");
            return entries;
        }

        private static Dictionary<string, int> ScanGlobalMetaGuidCounts(string assetsRoot)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int scanned = 0;
            foreach (string meta in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                if (!File.Exists(meta)) continue;
                string txt = File.ReadAllText(meta);
                var m = Regex.Match(txt, @"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
                if (!m.Success) continue;
                scanned++;
                string g = m.Groups[1].Value.ToLowerInvariant();
                counts[g] = counts.TryGetValue(g, out int c) ? c + 1 : 1;
            }
            Assert.Greater(scanned, 100, "Varredura global de GUIDs em Game/Assets/**/*.meta retornou poucos arquivos.");
            return counts;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        [Test]
        public void AllNinePlugAndPlayBuildings_MatchSquadConquestCatalog_AndHaveValidFallbacksOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            SquadConquestCatalog.EnsureInitialized();

            var buildings = ArchonBaseWorldData.GetBuildings();
            Assert.AreEqual(9, buildings.Count, "A Fortaleza Arconde deve declarar exatamente os 9 predios de SquadConquestCatalog.");

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenCatalogIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                Assert.IsTrue(seenKeys.Add(b.AssetKey), $"AssetKey duplicado: {b.AssetKey}");
                Assert.IsTrue(seenCatalogIds.Add(b.CatalogBuildingId), $"CatalogBuildingId duplicado: {b.CatalogBuildingId}");
                Assert.AreEqual("Models/ArchonBase/" + b.AssetKey, b.PrimaryModelResourcePath,
                    $"Caminho plug-and-play inesperado para {b.AssetKey}");

                var catDef = SquadCatalog.Building(b.CatalogBuildingId);
                Assert.IsNotNull(catDef, $"Predio {b.CatalogBuildingId} nao encontrado em SquadCatalog/SquadConquestCatalog.");
                Assert.AreEqual(SquadFaction.Void, catDef.Faction, $"Predio {b.CatalogBuildingId} deve pertencer a faccao Void/Archon.");
                Assert.AreEqual(catDef.ModelPath, b.PrimaryModelResourcePath,
                    $"ModelPath divergente de SquadConquestCatalog para {b.CatalogBuildingId}");
                Assert.AreEqual(catDef.FallbackModelPath, b.FallbackModelResourcePath,
                    $"FallbackModelPath divergente de SquadConquestCatalog para {b.CatalogBuildingId}");

                // Todos os 9 predios primarios em Models/ArchonBase/* existem em disco: zero mascara por fallback.
                AssertResourceAssetWithMetaGuid(assetsRoot, b.PrimaryModelResourcePath, $"Building[{b.AssetKey}].Primary", ModelExtensions);
                AssertResourceAssetWithMetaGuid(assetsRoot, b.FallbackModelResourcePath, $"Building[{b.AssetKey}].Fallback", ModelExtensions);
                if (!string.IsNullOrEmpty(b.ArchitecturalFallbackPath))
                {
                    AssertResourceAssetWithMetaGuid(assetsRoot, b.ArchitecturalFallbackPath, $"Building[{b.AssetKey}].ArchitecturalFallback", ModelExtensions);
                }
            }

            foreach (string requiredKey in RequiredArchonBuildingKeys)
                Assert.IsTrue(seenKeys.Contains(requiredKey), $"Predio obrigatorio ausente: {requiredKey}");
        }

        [Test]
        public void AllSixArchonGenerals_MatchCatalog_AndHavePortraitsAndFallbackModelsOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            SquadConquestCatalog.EnsureInitialized();

            var generals = ArchonBaseWorldData.GetGenerals();
            Assert.AreEqual(6, generals.Count, "O Conselho de Guerra deve exibir todos os 6 Generais Arcondes.");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < generals.Count; i++)
            {
                var g = generals[i];
                Assert.IsTrue(seen.Add(g.GeneralId), $"General duplicado: {g.GeneralId}");

                var catGen = SquadConquestCatalog.GetArchonGeneral(g.GeneralId);
                Assert.IsNotNull(catGen, $"General {g.GeneralId} ausente em SquadConquestCatalog.");
                string expectedPrimary = "Models/ArchonBase/Generals/" + g.GeneralId;
                Assert.AreEqual(expectedPrimary, g.PrimaryModelResourcePath);
                Assert.AreEqual(catGen.ModelPath, g.PrimaryModelResourcePath);
                Assert.AreEqual(catGen.FallbackModelPath, g.FallbackModelResourcePath);
                Assert.AreEqual(catGen.PortraitPath, g.PortraitResourcePath);

                // Todos os 6 Generais Arcondes primarios em Models/ArchonBase/Generals/*.fbx existem em disco: zero excecoes pendentes.
                AssertResourceAssetWithMetaGuid(assetsRoot, g.PrimaryModelResourcePath, $"General[{g.GeneralId}].Primary", ".fbx");

                AssertResourceAssetWithMetaGuid(assetsRoot, g.FallbackModelResourcePath, $"General[{g.GeneralId}].Fallback", ModelExtensions);
                AssertResourceAssetWithMetaGuid(assetsRoot, g.PortraitResourcePath, $"General[{g.GeneralId}].Portrait", ".png");
            }

            foreach (string req in RequiredGeneralIds)
                Assert.IsTrue(seen.Contains(req), $"General obrigatorio ausente: {req}");
        }

        [Test]
        public void AssetManifest_Interactables_AndScenicProps_AreCompleteAndExistOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            Assert.AreEqual(15, ArchonBaseAssetManifest.AllEntries.Count, "Manifesto deve listar 9 predios + 6 generais = 15 entradas.");
            Assert.AreEqual(9, ArchonBaseAssetManifest.BuildingEntries.Count);
            Assert.AreEqual(6, ArchonBaseAssetManifest.GeneralEntries.Count);
            Assert.IsTrue(ArchonBaseAssetManifest.TryGetByAssetKey("archon_cathedral_citadel", out _));
            Assert.IsTrue(ArchonBaseAssetManifest.TryGetByAssetKey("gen_archon_malakor_avatar", out _));

            var interactables = ArchonBaseWorldData.GetInteractables();
            var kinds = new HashSet<ArchonBaseInteractKind>();
            var missingInteractablePrimaries = new List<string>();
            bool foundWarTable = false;
            for (int i = 0; i < interactables.Count; i++)
            {
                var st = interactables[i];
                kinds.Add(st.Kind);

                AssertResourceAssetWithMetaGuid(assetsRoot, st.FallbackModelResourcePath, $"Interactable[{st.StationId}].Fallback", ModelExtensions);

                if (string.Equals(st.StationId, PendingArchonWarTableStationId, StringComparison.Ordinal))
                {
                    foundWarTable = true;
                    Assert.AreEqual(PendingArchonWarTablePrimaryPath, st.PrimaryModelResourcePath,
                        "Mesa de Guerra deve manter o slot plug-and-play Models/ArchonBase/archon_war_table.");
                    Assert.AreEqual(PendingArchonWarTableFallbackPath, st.FallbackModelResourcePath,
                        "Mesa de Guerra deve usar o fallback real tech_lyceum_holographic_study_desk.");
                }

                if (ResourceAssetExists(assetsRoot, st.PrimaryModelResourcePath, ModelExtensions))
                {
                    AssertResourceAssetWithMetaGuid(assetsRoot, st.PrimaryModelResourcePath, $"Interactable[{st.StationId}].Primary", ModelExtensions);
                }
                else
                {
                    Assert.AreEqual(PendingArchonWarTableStationId, st.StationId,
                        $"Unico interagivel autorizado sem FBX primario e '{PendingArchonWarTableStationId}', mas '{st.StationId}' esta sem '{st.PrimaryModelResourcePath}'.");
                    Assert.AreEqual(PendingArchonWarTablePrimaryPath, st.PrimaryModelResourcePath,
                        $"Unica excecao primaria de Models/ArchonBase/* permitida em interagiveis e '{PendingArchonWarTablePrimaryPath}', mas encontrou '{st.PrimaryModelResourcePath}'.");
                    Assert.AreEqual(PendingArchonWarTableFallbackPath, st.FallbackModelResourcePath,
                        $"Excecao '{PendingArchonWarTablePrimaryPath}' exige fallback '{PendingArchonWarTableFallbackPath}'.");
                    missingInteractablePrimaries.Add(st.PrimaryModelResourcePath);
                }
            }

            Assert.IsTrue(foundWarTable, $"Estacao obrigatoria '{PendingArchonWarTableStationId}' ausente em ArchonBaseWorldData.GetInteractables().");
            Assert.IsTrue(
                missingInteractablePrimaries.Count == 0
                || (missingInteractablePrimaries.Count == 1 && string.Equals(missingInteractablePrimaries[0], PendingArchonWarTablePrimaryPath, StringComparison.Ordinal)),
                "Excecoes primarias inesperadas em interagiveis da Base Archon: " + string.Join(", ", missingInteractablePrimaries));

            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.WarTable));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.GeneralsAltar));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.StarshipDock));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.DarkExtractor));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.CitadelPortal));

            var props = ArchonBaseWorldData.GetScenicProps();
            Assert.Greater(props.Count, 20, "Fortaleza Arconde deve possuir composicao cenica rica.");
            for (int i = 0; i < props.Count; i++)
            {
                AssertResourceAssetWithMetaGuid(assetsRoot, props[i].ResourcePath, $"ScenicProp[{props[i].SlotId}]", ModelExtensions);
            }
        }

        [Test]
        public void AllFiftyTrackedArchonBaseAndDriveFbxPaths_RequireFortyNineOnDisk_WithExactWarTableException()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string archonCtrlPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "ArchonBase", "ArchonBaseRuntimeController.cs");
            List<string> trackedPaths = ParseTrackedDriveFbxPaths(archonCtrlPath);

            Assert.AreEqual(50, trackedPaths.Count,
                "ArchonBaseRuntimeController.AllFiftyDriveFbxPaths deve listar exatamente 50 caminhos de FBX rastreados.");

            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var presentPaths = new List<string>();
            var missingPaths = new List<string>();
            for (int i = 0; i < trackedPaths.Count; i++)
            {
                string rel = trackedPaths[i];
                Assert.IsTrue(uniquePaths.Add(rel), $"Caminho duplicado em AllFiftyDriveFbxPaths: {rel}");

                string fbxPath = Path.Combine(assetsRoot, "Resources", rel.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                if (File.Exists(fbxPath) && new FileInfo(fbxPath).Length > 0)
                {
                    ReadMetaGuid(fbxPath + ".meta");
                    presentPaths.Add(rel);
                }
                else
                {
                    missingPaths.Add(rel);
                }
            }

            Assert.IsTrue(uniquePaths.Contains(PendingArchonWarTablePrimaryPath),
                $"AllFiftyDriveFbxPaths deve rastrear o slot drop-in '{PendingArchonWarTablePrimaryPath}'.");

            // Exige os 49 FBXs rastreados reais em disco; unica excecao permitida e Models/ArchonBase/archon_war_table.
            Assert.GreaterOrEqual(presentPaths.Count, 49,
                $"Esperados >=49/50 FBXs rastreados em disco (encontrados {presentPaths.Count}). Ausentes: {string.Join(", ", missingPaths)}");
            Assert.IsTrue(
                missingPaths.Count == 0
                || (missingPaths.Count == 1 && string.Equals(missingPaths[0], PendingArchonWarTablePrimaryPath, StringComparison.Ordinal)),
                $"Apenas '{PendingArchonWarTablePrimaryPath}' pode faltar em AllFiftyDriveFbxPaths; ausentes: {string.Join(", ", missingPaths)}");

            // Confirma que o fallback real da Mesa de Guerra existe em disco (>0 bytes + .meta GUID valido) e esta conectado.
            AssertResourceAssetWithMetaGuid(assetsRoot, PendingArchonWarTableFallbackPath, "WarTableFallback", ".fbx");
            ArchonBaseInteractableSpec warTableSpec = null;
            var interactables = ArchonBaseWorldData.GetInteractables();
            for (int i = 0; i < interactables.Count; i++)
            {
                if (string.Equals(interactables[i].StationId, PendingArchonWarTableStationId, StringComparison.Ordinal))
                {
                    warTableSpec = interactables[i];
                    break;
                }
            }
            Assert.IsNotNull(warTableSpec, "Estacao 'war_table_imperial' ausente em ArchonBaseWorldData.GetInteractables().");
            Assert.AreEqual(PendingArchonWarTablePrimaryPath, warTableSpec.PrimaryModelResourcePath);
            Assert.AreEqual(PendingArchonWarTableFallbackPath, warTableSpec.FallbackModelResourcePath);

            // Garante que todos os 6 Generais e 10 unidades expandidas entregues no PR #76 existem em disco (>0 bytes + .fbx.meta GUID valido) e batem com o catalogo.
            SquadConquestCatalog.EnsureInitialized();
            var deliveredPr76ArchonPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < RequiredGeneralIds.Length; i++)
            {
                string generalId = RequiredGeneralIds[i];
                string rel = "Models/ArchonBase/Generals/" + generalId;
                var catGen = SquadConquestCatalog.GetArchonGeneral(generalId);
                Assert.IsNotNull(catGen, $"General obrigatorio ausente em SquadConquestCatalog: {generalId}");
                Assert.AreEqual(rel, catGen.ModelPath, $"ModelPath divergente em SquadConquestCatalog para general {generalId}");
                AssertResourceAssetWithMetaGuid(assetsRoot, rel, $"ArchonGeneral[{generalId}]", ".fbx");
                Assert.IsTrue(deliveredPr76ArchonPaths.Add(rel), $"Caminho duplicado em RequiredGeneralIds: {rel}");
            }
            for (int i = 0; i < RequiredArchonExpandedUnitIds.Length; i++)
            {
                string unitId = RequiredArchonExpandedUnitIds[i];
                string rel = "Models/ArchonBase/Units/" + unitId;
                var catUnit = SquadCatalog.Unit(unitId);
                Assert.IsNotNull(catUnit, $"Unidade expandida Arconde ausente em SquadCatalog: {unitId}");
                Assert.AreEqual(rel, catUnit.ModelPath, $"ModelPath divergente em SquadCatalog para unidade expandida {unitId}");
                AssertResourceAssetWithMetaGuid(assetsRoot, rel, $"ArchonExpandedUnit[{unitId}]", ".fbx");
                Assert.IsTrue(deliveredPr76ArchonPaths.Add(rel), $"Caminho duplicado em RequiredArchonExpandedUnitIds: {rel}");
            }
            Assert.AreEqual(16, deliveredPr76ArchonPaths.Count,
                "Esperados exatamente 16 FBXs adicionais (6 Generals + 10 Units expandidas) sob Models/ArchonBase/.");

            // Garante que as 5 unidades base Void entregues existem em disco (>0 bytes + .fbx.meta GUID valido) e batem com o catalogo.
            string[] deliveredVoidBaseUnitIds =
            {
                "void_saqueador",
                "void_espectro",
                "void_tecela",
                "void_arcanista",
                "void_holografico"
            };
            var deliveredVoidBaseUnitPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < deliveredVoidBaseUnitIds.Length; i++)
            {
                string unitId = deliveredVoidBaseUnitIds[i];
                string rel = "Models/ArchonBase/Units/" + unitId;
                var catUnit = SquadCatalog.Unit(unitId);
                Assert.IsNotNull(catUnit, $"Unidade base Void ausente em SquadCatalog: {unitId}");
                Assert.AreEqual(rel, catUnit.ModelPath, $"ModelPath divergente em SquadCatalog para unidade base Void {unitId}");
                AssertResourceAssetWithMetaGuid(assetsRoot, rel, $"ArchonVoidBaseUnit[{unitId}]", ".fbx");
                Assert.IsTrue(deliveredVoidBaseUnitPaths.Add(rel), $"Caminho duplicado em deliveredVoidBaseUnitIds: {rel}");
            }
            Assert.AreEqual(5, deliveredVoidBaseUnitPaths.Count,
                "Esperados exatamente 5 FBXs de unidades base Void sob Models/ArchonBase/Units/.");

            // Garante que as 2 novas unidades Arconde entregues via Drive existem em disco (>0 bytes + .fbx.meta GUID valido) e batem com o catalogo.
            string[,] deliveredDriveArchonUnits =
            {
                { "arc_sw_volatile", "archon_sw_volatile_spore" },
                { "void_coletor_golem", "archon_harvester_golem" }
            };
            var deliveredDriveArchonUnitPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < deliveredDriveArchonUnits.GetLength(0); i++)
            {
                string unitId = deliveredDriveArchonUnits[i, 0];
                string modelStem = deliveredDriveArchonUnits[i, 1];
                string rel = "Models/ArchonBase/Units/" + modelStem;
                var catUnit = SquadCatalog.Unit(unitId);
                Assert.IsNotNull(catUnit, $"Unidade Arconde Drive ausente em SquadCatalog: {unitId}");
                Assert.AreEqual(rel, catUnit.ModelPath, $"ModelPath divergente em SquadCatalog para unidade Arconde Drive {unitId}");
                AssertResourceAssetWithMetaGuid(assetsRoot, rel, $"ArchonDriveUnit[{unitId}]", ".fbx");
                Assert.IsTrue(deliveredDriveArchonUnitPaths.Add(rel), $"Caminho duplicado em deliveredDriveArchonUnits: {rel}");
            }
            Assert.AreEqual(2, deliveredDriveArchonUnitPaths.Count,
                "Esperados exatamente 2 FBXs de unidades Arconde Drive sob Models/ArchonBase/Units/.");

            // Garante que todos os 49 FBXs fisicos atuais sob Resources/Models/ArchonBase/ (26 em AllFiftyDriveFbxPaths + 6 Generals + 10 Units expandidas + 5 Units base Void + 2 Units Arconde Drive) sao validos e rastreados.
            string archonModelsRoot = Path.Combine(assetsRoot, "Resources", "Models", "ArchonBase");
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            Assert.IsTrue(Directory.Exists(archonModelsRoot), $"Pasta ausente: {archonModelsRoot}");
            string[] diskFbxs = Directory.GetFiles(archonModelsRoot, "*.fbx", SearchOption.AllDirectories);
            Assert.GreaterOrEqual(diskFbxs.Length, 49,
                $"Esperados >=49 FBXs fisicos em Models/ArchonBase/ (26 rastreados em AllFiftyDriveFbxPaths + 6 Generals + 10 Units expandidas + 5 Units base Void + 2 Units Arconde Drive), encontrados {diskFbxs.Length}.");
            for (int i = 0; i < diskFbxs.Length; i++)
            {
                string fbx = diskFbxs[i];
                Assert.Greater(new FileInfo(fbx).Length, 0L, $"FBX vazio em disco: {fbx}");
                ReadMetaGuid(fbx + ".meta");
                string rel = fbx.Substring(resourcesRoot.TrimEnd('/', '\\').Length + 1).Replace('\\', '/');
                if (rel.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    rel = rel.Substring(0, rel.Length - 4);
                Assert.IsTrue(
                    uniquePaths.Contains(rel)
                    || deliveredPr76ArchonPaths.Contains(rel)
                    || deliveredVoidBaseUnitPaths.Contains(rel)
                    || deliveredDriveArchonUnitPaths.Contains(rel),
                    $"FBX fisico em Models/ArchonBase/ nao rastreado em AllFiftyDriveFbxPaths nem no conjunto oficial Generals/Units: {rel}");
            }
        }

        [Test]
        public void FortressTerrain_IsFiniteNormalized_AndWalkableAtCoreLandmarks()
        {
            float spawnY = ArchonBaseWorldData.SampleWalkableFloorY(ArchonBaseWorldData.DefaultSpawnX, ArchonBaseWorldData.DefaultSpawnZ, out bool spawnOk);
            Assert.IsTrue(spawnOk, "Spawn padrao deve ser caminhavel.");
            Assert.IsFalse(float.IsNaN(spawnY) || float.IsInfinity(spawnY));

            Assert.IsTrue(ArchonBaseWorldData.SampleWalkableFloorY(ArchonBaseWorldData.WarTableX, ArchonBaseWorldData.WarTableZ, out bool wtOk) >= 0f && wtOk);
            Assert.IsTrue(ArchonBaseWorldData.SampleWalkableFloorY(ArchonBaseWorldData.AltarCenterX, ArchonBaseWorldData.AltarCenterZ, out bool altarOk) >= 0f && altarOk);
            Assert.IsTrue(ArchonBaseWorldData.SampleWalkableFloorY(ArchonBaseWorldData.CitadelPortalX, ArchonBaseWorldData.CitadelPortalZ, out bool portalOk) >= 0f && portalOk);

            for (int x = -480; x <= 480; x += 120)
            {
                for (int z = -480; z <= 480; z += 120)
                {
                    float y = ArchonBaseWorldData.SampleTerrainVisualY(x, z);
                    Assert.IsFalse(float.IsNaN(y) || float.IsInfinity(y), $"Altura invalida em ({x},{z})");
                    var soil = ArchonBaseWorldData.ComputeSoilWeights(x, z, y, 0.25f);
                    float sum = soil.W0 + soil.W1 + soil.W2 + soil.W3 + soil.W4 + soil.W5;
                    Assert.AreEqual(1.0f, sum, 0.02f, $"Pesos de solo nao normalizados em ({x},{z})");
                }
            }
        }

        [Test]
        public void BothScenes_ExistWithUniqueGuids_ValidYaml_AndCorrectMonoScriptRefs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string archonScene = Path.Combine(assetsRoot, "Scenes", "Scene_ArchonBase.unity");
            string conquestScene = Path.Combine(assetsRoot, "Scenes", "Scene_PlanetaryConquest.unity");
            string archonMeta = archonScene + ".meta";
            string conquestMeta = conquestScene + ".meta";

            Assert.IsTrue(File.Exists(archonScene), "Scene_ArchonBase.unity ausente.");
            Assert.IsTrue(File.Exists(conquestScene), "Scene_PlanetaryConquest.unity ausente.");

            string archonSceneGuid = ReadMetaGuid(archonMeta);
            string conquestSceneGuid = ReadMetaGuid(conquestMeta);
            Assert.AreNotEqual(archonSceneGuid, conquestSceneGuid, "GUIDs das 2 cenas nao podem coincidir.");

            string archonScriptGuid = ReadMetaGuid(Path.Combine(assetsRoot, "Scripts", "Presentation", "ArchonBase", "ArchonBaseRuntimeController.cs.meta"));
            string conquestScriptGuid = ReadMetaGuid(Path.Combine(assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadBattleSceneBootstrap.cs.meta"));

            string archonYaml = File.ReadAllText(archonScene);
            StringAssert.StartsWith("%YAML 1.1", archonYaml);
            StringAssert.Contains("SceneRoots:", archonYaml);
            StringAssert.Contains(archonScriptGuid, archonYaml, "Scene_ArchonBase.unity deve apontar para ArchonBaseRuntimeController.cs.meta.");
            StringAssert.Contains("PlanetDiscover.Presentation.ArchonBase.ArchonBaseRuntimeController", archonYaml);

            string conquestYaml = File.ReadAllText(conquestScene);
            StringAssert.StartsWith("%YAML 1.1", conquestYaml);
            StringAssert.Contains("SceneRoots:", conquestYaml);
            StringAssert.Contains(conquestScriptGuid, conquestYaml, "Scene_PlanetaryConquest.unity deve apontar para SquadBattleSceneBootstrap.cs.meta.");
            StringAssert.Contains("PlanetDiscover.Presentation.SquadBattle.SquadBattleSceneBootstrap", conquestYaml);

            // Verifica unicidade global contra todos os demais .meta em Game/Assets
            var counts = ScanGlobalMetaGuidCounts(assetsRoot);
            Assert.AreEqual(1, counts[archonSceneGuid], "GUID de Scene_ArchonBase.unity.meta duplicado.");
            Assert.AreEqual(1, counts[conquestSceneGuid], "GUID de Scene_PlanetaryConquest.unity.meta duplicado.");
            Assert.AreEqual(1, counts[archonScriptGuid], "GUID de ArchonBaseRuntimeController.cs.meta duplicado.");
            Assert.AreEqual(1, counts[conquestScriptGuid], "GUID de SquadBattleSceneBootstrap.cs.meta duplicado.");
        }

        [Test]
        public void EditorBuildSettings_ContainsAllEightConquestArchonAndSecretScenes_EnabledWithMatchingMetaGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string buildSettingsPath = ResolveProjectSettingsPath(assetsRoot, "EditorBuildSettings.asset");
            Assert.IsTrue(File.Exists(buildSettingsPath), $"EditorBuildSettings.asset ausente: {buildSettingsPath}");

            // Confirma paridade com os 6 planetas secretos oficiais do catalogo (incluindo Scene_Secret_TalassaGelada).
            var secretSpecs = SecretPlanetSceneCatalog.GetAll();
            Assert.AreEqual(6, secretSpecs.Count, "SecretPlanetSceneCatalog deve declarar exatamente 6 cenas secretas.");
            var expectedSet = new HashSet<string>(ExpectedConquestArchonAndSecretScenes, StringComparer.Ordinal);
            bool sawTalassa = false;
            for (int i = 0; i < secretSpecs.Count; i++)
            {
                string secScene = secretSpecs[i].SceneName;
                Assert.IsTrue(expectedSet.Contains(secScene),
                    $"Cena secreta do catalogo nao esta na lista de verificacao do build: {secScene}");
                if (string.Equals(secScene, SecretPlanetSceneCatalog.TalassaGeladaSceneName, StringComparison.Ordinal))
                    sawTalassa = true;
            }
            Assert.IsTrue(sawTalassa, "Scene_Secret_TalassaGelada obrigatoria em SecretPlanetSceneCatalog.");

            string buildSettingsText = File.ReadAllText(buildSettingsPath);
            List<BuildSettingSceneEntry> entries = ParseBuildSettingEntries(buildSettingsText);
            var byPath = new Dictionary<string, BuildSettingSceneEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                Assert.IsFalse(byPath.ContainsKey(entries[i].Path),
                    $"Cena duplicada em EditorBuildSettings.asset: {entries[i].Path}");
                byPath[entries[i].Path] = entries[i];
            }

            Assert.AreEqual(8, ExpectedConquestArchonAndSecretScenes.Length);
            var sceneGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var uniqueGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ExpectedConquestArchonAndSecretScenes.Length; i++)
            {
                string sceneName = ExpectedConquestArchonAndSecretScenes[i];
                string relPath = $"Assets/Scenes/{sceneName}.unity";
                string fullScenePath = Path.Combine(assetsRoot, "Scenes", sceneName + ".unity");
                Assert.IsTrue(File.Exists(fullScenePath) && new FileInfo(fullScenePath).Length > 0,
                    $"Cena obrigatoria ausente ou vazia: {fullScenePath}");

                string yaml = File.ReadAllText(fullScenePath);
                StringAssert.StartsWith("%YAML 1.1", yaml, $"{sceneName}.unity deve ter cabecalho YAML 1.1.");
                StringAssert.Contains("SceneRoots:", yaml, $"{sceneName}.unity deve conter SceneRoots.");

                string metaGuid = ReadMetaGuid(fullScenePath + ".meta");
                Assert.IsTrue(uniqueGuids.Add(metaGuid), $"GUID duplicado entre as 8 cenas obrigatorias: {metaGuid} ({sceneName})");
                sceneGuids[sceneName] = metaGuid;

                Assert.IsTrue(byPath.TryGetValue(relPath, out var entry),
                    $"Cena obrigatoria ausente em EditorBuildSettings.asset: {relPath}");
                Assert.AreEqual(1, entry.Enabled,
                    $"Cena obrigatoria desabilitada (enabled != 1) em EditorBuildSettings.asset: {relPath}");
                Assert.AreEqual(metaGuid, entry.Guid,
                    $"GUID em EditorBuildSettings.asset ({entry.Guid}) diverge de {sceneName}.unity.meta ({metaGuid}).");
            }

            var globalCounts = ScanGlobalMetaGuidCounts(assetsRoot);
            foreach (var kv in sceneGuids)
            {
                Assert.AreEqual(1, globalCounts.TryGetValue(kv.Value, out int c) ? c : 0,
                    $"GUID de {kv.Key}.unity.meta ({kv.Value}) duplicado ou ausente na varredura global.");
            }
        }

        [Test]
        public void NewRuntimeScripts_ContainZeroForbiddenUnicodeIcons_AndWireRequiredContracts()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] scripts =
            {
                Path.Combine(assetsRoot, "Scripts", "Core", "ArchonBase", "ArchonBaseWorldData.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "ArchonBase", "ArchonBaseRuntimeController.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadBattleSceneBootstrap.cs")
            };

            foreach (string file in scripts)
            {
                Assert.IsTrue(File.Exists(file), $"Script ausente: {file}");
                string[] lines = File.ReadAllLines(file);
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;
                    int i = 0;
                    while (i < line.Length)
                    {
                        if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '/') break;
                        if (line[i] == '"')
                        {
                            bool isVerb = (i >= 1 && line[i - 1] == '@') || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                            int j = i + 1;
                            while (j < line.Length)
                            {
                                if (isVerb && j + 1 < line.Length && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (!isVerb && line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                                j++;
                            }
                            string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : "";
                            for (int k = 0; k < body.Length; k++)
                            {
                                int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                    ? char.ConvertToUtf32(body, k++)
                                    : body[k];
                                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                                    $"Emoji/glifo proibido U+{cp:X4} encontrado em {Path.GetFileName(file)}:{lineIdx + 1}");
                            }
                            i = j;
                            continue;
                        }
                        i++;
                    }
                }
            }

            string archonCtrl = File.ReadAllText(scripts[1]);
            StringAssert.Contains("IWorldInteractable", archonCtrl);
            StringAssert.Contains("InteractableVisualGuard.VerifyRuntimeScene", archonCtrl);
            StringAssert.Contains("SquadBattleLauncher.LaunchPlanetaryConquest", archonCtrl);
            StringAssert.Contains("ReturnToMotherShip", archonCtrl);
            StringAssert.Contains("Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel", archonCtrl);

            string bootstrap = File.ReadAllText(scripts[2]);
            StringAssert.Contains("PendingLaunchConfig", bootstrap);
            StringAssert.Contains("InitializeFromPendingOrDefault", bootstrap);
            StringAssert.Contains("InitPlanetaryConquestForPlanet", bootstrap);
        }
    }
}
