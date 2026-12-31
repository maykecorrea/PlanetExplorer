using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode (Core puro) das 6 cenas dedicadas de Planetas Secretos:
    /// - Existência dos 6 arquivos .unity e .unity.meta com GUIDs hex 32-chars únicos (sem colisão no repositório);
    /// - Vínculo exato do MonoScript de SecretPlanetSceneRuntimeController.cs e DefaultPlanetId correto em cada cena;
    /// - SecretPlanetSceneCatalog possui exatamente os 6 planetas secretos e TODAS as referências de modelos/texturas existem em disco;
    /// - Santuário do Éter respeita EXTERIOR = INTERIOR (usa todas as 7 texturas compartilhadas de SecretPlanetBiomeRegistry + planet_secret_aether.fbx);
    /// - Tálassa Gelada usa PlanetBiome.Glacial, SquadBiomeHazardKind.CryoStorm e FBXs Phase8/ice_*;
    /// - Zero emojis ou glifos-ícone Unicode proibidos nos scripts novos.
    /// </summary>
    public sealed class SecretPlanetsDedicatedScenesTests
    {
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

        private static string ExtractGuidFromMeta(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), $"Arquivo .meta ausente: {metaPath}");
            string text = File.ReadAllText(metaPath);
            var m = Regex.Match(text, @"guid:\s*([0-9a-fA-F]{32})");
            Assert.IsTrue(m.Success, $"GUID inválido ou ausente em: {metaPath}");
            return m.Groups[1].Value.ToLowerInvariant();
        }

        private static bool ResourceFileExists(string resourcesRoot, string resourcePathNoExt, string[] extensions)
        {
            if (string.IsNullOrWhiteSpace(resourcePathNoExt)) return false;
            string rel = resourcePathNoExt.Replace('/', Path.DirectorySeparatorChar);
            foreach (string ext in extensions)
            {
                string full = Path.Combine(resourcesRoot, rel + ext);
                if (File.Exists(full)) return true;
            }
            return false;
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
        public void Catalog_DefinesExactlySixExpectedSecretPlanets_WithWorkingLookups()
        {
            var all = SecretPlanetSceneCatalog.GetAll();
            Assert.AreEqual(6, SecretPlanetSceneCatalog.SecretPlanetCount, "SecretPlanetSceneCatalog.SecretPlanetCount deve ser 6.");
            Assert.AreEqual(6, all.Count, "SecretPlanetSceneCatalog deve definir exatamente 6 planetas secretos.");

            var expected = new (string PlanetId, string SceneName, string LoadingMapId, bool SupportsRts)[]
            {
                ("planet_secret_aether", "Scene_Secret_SantuarioEter", "secret_santuario_eter", false),
                ("cosmos_planet_14", "Scene_Secret_OrbeObsidiana", "secret_orbe_obsidiana", true),
                ("cosmos_planet_17", "Scene_Secret_NebulaDraconis", "secret_nebula_draconis", true),
                ("cosmos_planet_18", "Scene_Secret_TalassaGelada", "secret_talassa_gelada", true),
                ("cosmos_planet_19", "Scene_Secret_ForjaEter", "secret_forja_eter", true),
                ("cosmos_planet_25", "Scene_Secret_TronoEstrelas", "secret_trono_estrelas", true),
            };

            foreach (var exp in expected)
            {
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(exp.PlanetId, out var byId), $"Falha em TryGetByPlanetId({exp.PlanetId}).");
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetBySceneName(exp.SceneName, out var byScene), $"Falha em TryGetBySceneName({exp.SceneName}).");
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetBySceneName(exp.SceneName + ".unity", out var byUnityPath));
                Assert.AreSame(byId, byScene);
                Assert.AreSame(byId, byUnityPath);
                Assert.AreEqual(exp.SceneName, byId.SceneName);
                Assert.AreEqual(exp.LoadingMapId, byId.LoadingMapId);
                Assert.AreEqual(exp.SupportsRts, byId.SupportsPlanetaryConquestRts);
                Assert.IsTrue(SecretPlanetSceneCatalog.IsSecretPlanetSceneName(exp.SceneName));
                Assert.AreEqual(exp.SceneName, SecretPlanetSceneCatalog.ResolveSceneNameForPlanetId(exp.PlanetId));
                Assert.IsFalse(float.IsNaN(SecretPlanetSceneCatalog.SampleFloorY(byId, byId.SpawnX, byId.SpawnZ)));
                Assert.IsFalse(float.IsNaN(SecretPlanetSceneCatalog.SampleFloorY(byId, byId.AltarX, byId.AltarZ)));
            }

            Assert.IsFalse(SecretPlanetSceneCatalog.TryGetByPlanetId("nao_existe", out _));
            Assert.IsFalse(SecretPlanetSceneCatalog.TryGetBySceneName("Scene_Inexistente", out _));
        }

        [Test]
        public void AllSixUnityScenes_ExistOnDisk_WithUniqueGuids_AndCorrectMonoScriptAndDefaultPlanetId()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string controllerMeta = Path.Combine(assetsRoot, "Scripts", "Presentation", "SecretPlanets", "SecretPlanetSceneRuntimeController.cs.meta");
            string expectedScriptGuid = ExtractGuidFromMeta(controllerMeta);

            var sceneGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in SecretPlanetSceneCatalog.GetAll())
            {
                string scenePath = Path.Combine(assetsRoot, "Scenes", spec.SceneName + ".unity");
                Assert.IsTrue(File.Exists(scenePath), $"Cena .unity ausente: {scenePath}");

                string metaGuid = ExtractGuidFromMeta(scenePath + ".meta");
                Assert.IsTrue(sceneGuids.Add(metaGuid), $"GUID duplicado entre cenas secretas: {metaGuid} ({spec.SceneName})");

                string yaml = File.ReadAllText(scenePath);
                StringAssert.Contains("%YAML 1.1", yaml, $"{spec.SceneName}.unity deve ter cabeçalho YAML 1.1.");
                StringAssert.Contains($"guid: {expectedScriptGuid}", yaml, $"{spec.SceneName}.unity deve referenciar o GUID real de SecretPlanetSceneRuntimeController.");
                StringAssert.Contains($"DefaultPlanetId: {spec.PlanetId}", yaml, $"{spec.SceneName}.unity deve definir DefaultPlanetId={spec.PlanetId}.");
                StringAssert.Contains("SecretPlanetSceneRuntimeController", yaml);
                StringAssert.Contains("Main Camera", yaml);
                StringAssert.Contains("SceneRoots:", yaml);
            }
            Assert.AreEqual(6, sceneGuids.Count, "Devem existir exatamente 6 cenas secretas com GUIDs únicos.");

            // Verifica colisão global dos 6 GUIDs contra todas as outras .meta do projeto
            int checkedMetas = 0;
            foreach (string meta in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                string norm = meta.Replace('\\', '/');
                if (norm.Contains("/Scenes/Scene_Secret_")) continue;
                string txt = File.ReadAllText(meta);
                var m = Regex.Match(txt, @"guid:\s*([0-9a-fA-F]{32})");
                if (m.Success)
                {
                    checkedMetas++;
                    string g = m.Groups[1].Value.ToLowerInvariant();
                    Assert.IsFalse(sceneGuids.Contains(g), $"Colisão de GUID detectada: {g} em {meta}");
                }
            }
            Assert.Greater(checkedMetas, 100, "Varredura global de GUIDs deve inspecionar os .meta do projeto.");
        }

        [Test]
        public void AllCatalogModelAndTextureReferences_ExistInResourcesOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            string[] modelExts = { ".fbx", ".prefab", ".obj" };
            string[] texExts = { ".png", ".jpg", ".jpeg", ".tga" };
            var missing = new List<string>();

            foreach (var spec in SecretPlanetSceneCatalog.GetAll())
            {
                void CheckModel(string label, string path, bool required)
                {
                    if (string.IsNullOrEmpty(path))
                    {
                        if (required) missing.Add($"{spec.SceneName}:{label}=(vazio)");
                        return;
                    }
                    if (!ResourceFileExists(resourcesRoot, path, modelExts))
                        missing.Add($"{spec.SceneName}:{label}={path}");
                }

                void CheckTex(string label, string path)
                {
                    if (string.IsNullOrEmpty(path) || !ResourceFileExists(resourcesRoot, path, texExts))
                        missing.Add($"{spec.SceneName}:{label}={path}");
                }

                CheckModel("ExteriorPlanetModelPath", spec.ExteriorPlanetModelPath, true);
                CheckModel("ExteriorPlanetFallbackModelPath", spec.ExteriorPlanetFallbackModelPath, true);
                CheckModel("AltarModelPath", spec.AltarModelPath, true);
                CheckModel("AltarFallbackModelPath", spec.AltarFallbackModelPath, true);
                CheckModel("GuardianModelPath", spec.GuardianModelPath, true);
                CheckModel("GuardianFallbackModelPath", spec.GuardianFallbackModelPath, true);
                CheckModel("OrbitalPortalModelPath", spec.OrbitalPortalModelPath, true);
                CheckModel("OrbitalPortalFallbackModelPath", spec.OrbitalPortalFallbackModelPath, true);
                CheckModel("ConquestGateModelPath", spec.ConquestGateModelPath, spec.SupportsPlanetaryConquestRts);
                CheckModel("ConquestGateFallbackModelPath", spec.ConquestGateFallbackModelPath, spec.SupportsPlanetaryConquestRts);

                foreach (string t in spec.SharedTexturePaths) CheckTex("SharedTexture", t);
                if (!string.IsNullOrEmpty(spec.ExteriorCavityMaskPath))
                    CheckTex("ExteriorCavityMask", spec.ExteriorCavityMaskPath);
                foreach (string t in spec.TerrainLayerAlbedoPaths) CheckTex("TerrainAlbedo", t);
                foreach (string t in spec.TerrainLayerNormalPaths) CheckTex("TerrainNormal", t);

                foreach (var p in spec.ScenicProps)
                {
                    CheckModel($"Prop[{p.PropId}].Primary", p.PrimaryModelPath, true);
                    CheckModel($"Prop[{p.PropId}].Fallback", p.FallbackModelPath, true);
                }
            }

            Assert.IsEmpty(missing, "Referências de modelos/texturas ausentes em Resources:\n" + string.Join("\n", missing));
        }

        [Test]
        public void SantuarioDoEter_UsesAllSevenSharedTextures_AndUnlocksArconteEter()
        {
            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetBiomeRegistry.SecretPlanetId, out var spec));
            Assert.IsTrue(spec.UsesSharedAetherExteriorInteriorTextures);
            Assert.AreEqual(SecretPlanetBiomeRegistry.ModelResourcePath, spec.ExteriorPlanetModelPath);
            Assert.AreEqual(SpecialCosmicMageClassSystem.ClassId, spec.UnlocksArcanaClassId);
            Assert.AreEqual(7, SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths.Length);

            foreach (string requiredTex in SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths)
            {
                Assert.IsTrue(
                    spec.SharedTexturePaths.Contains(requiredTex, StringComparer.OrdinalIgnoreCase),
                    $"Santuário do Éter deve listar todas as 7 texturas compartilhadas. Faltando: {requiredTex}");
            }

            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            Assert.IsTrue(ResourceFileExists(resourcesRoot, SecretPlanetBiomeRegistry.ModelResourcePath, new[] { ".fbx" }),
                "planet_secret_aether.fbx deve existir em Resources/Models/Planets/.");
            foreach (string requiredTex in SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths)
            {
                Assert.IsTrue(ResourceFileExists(resourcesRoot, requiredTex, new[] { ".png" }),
                    $"Textura compartilhada do Santuário do Éter ausente: {requiredTex}.png");
            }
            Assert.IsTrue(ResourceFileExists(resourcesRoot, SecretPlanetBiomeRegistry.ExteriorCavityMaskPath, new[] { ".png" }));

            // Nebula Draconis precisa usar wyvern/dragon reais
            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId("cosmos_planet_17", out var drac));
            StringAssert.Contains("monster_crystal_wyvern", drac.GuardianModelPath);
            StringAssert.Contains("monster_mechanical_dragon", drac.GuardianFallbackModelPath);
        }

        [Test]
        public void TalassaGelada_UsesGlacialBiomeCryoStormAndPhase8IceAssets()
        {
            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetSceneCatalog.TalassaGeladaPlanetId, out var spec));
            Assert.AreEqual("cosmos_planet_18", spec.PlanetId);
            Assert.AreEqual("Scene_Secret_TalassaGelada", spec.SceneName);
            Assert.AreEqual(SecretPlanetSceneCatalog.TalassaGeladaSceneName, spec.SceneName);
            Assert.AreEqual("secret_talassa_gelada", spec.LoadingMapId);
            Assert.AreEqual(SecretPlanetAtmosphereKind.GlacialSanctum, spec.Atmosphere);
            Assert.AreEqual(PlanetBiome.Glacial, spec.Biome);
            Assert.AreEqual(SquadBiomeHazardKind.CryoStorm, spec.Hazard);
            Assert.IsTrue(spec.SupportsPlanetaryConquestRts);

            string[] requiredIceFbxs =
            {
                "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
                "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin",
                "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern",
            };

            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            var referencedModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                spec.AltarModelPath,
                spec.AltarFallbackModelPath,
                spec.ConquestGateModelPath,
                spec.ConquestGateFallbackModelPath,
            };
            foreach (var p in spec.ScenicProps)
            {
                referencedModels.Add(p.PrimaryModelPath);
                referencedModels.Add(p.FallbackModelPath);
            }

            foreach (string iceModel in requiredIceFbxs)
            {
                Assert.IsTrue(referencedModels.Contains(iceModel),
                    $"Tálassa Gelada deve referenciar {iceModel}.");
                Assert.IsTrue(ResourceFileExists(resourcesRoot, iceModel, new[] { ".fbx" }),
                    $"FBX glacial ausente em Resources: {iceModel}.fbx");
            }
        }

        [Test]
        public void SecretPlanetScripts_ContainZeroForbiddenUnicodeIconsOrEmojis()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] scripts =
            {
                Path.Combine(assetsRoot, "Scripts", "Core", "Cosmos", "SecretPlanetSceneCatalog.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SecretPlanets", "SecretPlanetSceneRuntimeController.cs"),
            };

            var violations = new List<string>();
            foreach (string file in scripts)
            {
                Assert.IsTrue(File.Exists(file), $"Script ausente: {file}");
                string[] lines = File.ReadAllLines(file);
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;
                    for (int k = 0; k < line.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                            ? char.ConvertToUtf32(line, k++)
                            : line[k];
                        if (IsForbiddenIconCodePoint(cp))
                            violations.Add($"{Path.GetFileName(file)}:{lineIdx + 1} U+{cp:X4}");
                    }
                }
            }

            Assert.IsEmpty(violations, "Glifos/emojis proibidos encontrados:\n" + string.Join("\n", violations));
        }

        [Test]
        public void SecretPlanetsSceneBuilder_ExposesBatchMethodAndMenu()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string builderPath = Path.Combine(assetsRoot, "Scripts", "Editor", "SecretPlanetsSceneBuilder.cs");
            Assert.IsTrue(File.Exists(builderPath), "SecretPlanetsSceneBuilder.cs deve existir.");
            string src = File.ReadAllText(builderPath);
            StringAssert.Contains("public static void BuildAllSecretPlanetScenes()", src);
            StringAssert.Contains("[MenuItem(", src);
        }
    }
}
