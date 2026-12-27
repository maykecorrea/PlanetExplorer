using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.ArchonBase;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class ArchonBaseAndConquestSceneTests
    {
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

        private static bool ResourceAssetExists(string assetsRoot, string resourcePath, params string[] extensions)
        {
            string basePath = Path.Combine(assetsRoot, "Resources", resourcePath.Replace('/', Path.DirectorySeparatorChar));
            for (int i = 0; i < extensions.Length; i++)
            {
                if (File.Exists(basePath + extensions[i])) return true;
            }
            return false;
        }

        private static string ReadMetaGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), $"Arquivo .meta ausente: {metaPath}");
            string text = File.ReadAllText(metaPath);
            var m = Regex.Match(text, @"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, $"GUID 32-hex invalido ou ausente em: {metaPath}");
            return m.Groups[1].Value;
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

                Assert.IsTrue(ResourceAssetExists(assetsRoot, b.FallbackModelResourcePath, ".fbx", ".obj", ".prefab"),
                    $"Fallback 3D ausente no disco para {b.AssetKey}: {b.FallbackModelResourcePath}");
                if (!string.IsNullOrEmpty(b.ArchitecturalFallbackPath))
                {
                    Assert.IsTrue(ResourceAssetExists(assetsRoot, b.ArchitecturalFallbackPath, ".fbx", ".obj", ".prefab"),
                        $"Fallback arquitetonico ausente no disco para {b.AssetKey}: {b.ArchitecturalFallbackPath}");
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
                Assert.AreEqual("Models/ArchonBase/Generals/" + g.GeneralId, g.PrimaryModelResourcePath);
                Assert.AreEqual(catGen.ModelPath, g.PrimaryModelResourcePath);
                Assert.AreEqual(catGen.FallbackModelPath, g.FallbackModelResourcePath);
                Assert.AreEqual(catGen.PortraitPath, g.PortraitResourcePath);

                Assert.IsTrue(ResourceAssetExists(assetsRoot, g.FallbackModelResourcePath, ".fbx", ".obj", ".prefab"),
                    $"Modelo 3D fallback ausente no disco para {g.GeneralId}: {g.FallbackModelResourcePath}");
                Assert.IsTrue(ResourceAssetExists(assetsRoot, g.PortraitResourcePath, ".png"),
                    $"Retrato 2D PNG ausente no disco para {g.GeneralId}: {g.PortraitResourcePath}");
                Assert.IsTrue(File.Exists(Path.Combine(assetsRoot, "Resources", g.PortraitResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".png.meta")),
                    $"Meta do retrato ausente no disco para {g.GeneralId}");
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
            for (int i = 0; i < interactables.Count; i++)
            {
                var st = interactables[i];
                kinds.Add(st.Kind);
                Assert.IsTrue(ResourceAssetExists(assetsRoot, st.FallbackModelResourcePath, ".fbx", ".obj", ".prefab"),
                    $"Fallback 3D ausente para interagivel {st.StationId}: {st.FallbackModelResourcePath}");
            }
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.WarTable));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.GeneralsAltar));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.StarshipDock));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.DarkExtractor));
            Assert.IsTrue(kinds.Contains(ArchonBaseInteractKind.CitadelPortal));

            var props = ArchonBaseWorldData.GetScenicProps();
            Assert.Greater(props.Count, 20, "Fortaleza Arconde deve possuir composicao cenica rica.");
            for (int i = 0; i < props.Count; i++)
            {
                Assert.IsTrue(ResourceAssetExists(assetsRoot, props[i].ResourcePath, ".fbx", ".obj", ".prefab"),
                    $"Modelo cenico ausente no disco: {props[i].SlotId} -> {props[i].ResourcePath}");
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
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string meta in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                string txt = File.ReadAllText(meta);
                var m = Regex.Match(txt, @"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
                if (!m.Success) continue;
                string g = m.Groups[1].Value;
                counts[g] = counts.TryGetValue(g, out int c) ? c + 1 : 1;
            }
            Assert.AreEqual(1, counts[archonSceneGuid], "GUID de Scene_ArchonBase.unity.meta duplicado.");
            Assert.AreEqual(1, counts[conquestSceneGuid], "GUID de Scene_PlanetaryConquest.unity.meta duplicado.");
            Assert.AreEqual(1, counts[archonScriptGuid], "GUID de ArchonBaseRuntimeController.cs.meta duplicado.");
            Assert.AreEqual(1, counts[conquestScriptGuid], "GUID de SquadBattleSceneBootstrap.cs.meta duplicado.");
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
