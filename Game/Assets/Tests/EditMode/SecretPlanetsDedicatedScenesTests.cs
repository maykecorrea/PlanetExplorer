using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// - Paridade 1:1 entre as 6 cenas .unity serializadas (m_FogDensity, m_FogColor, m_AmbientSkyColor/Equator/Ground,
    ///   m_BackGroundColor e posição da Main Camera) e SecretPlanetSceneCatalog.GetAll();
    /// - RequiredMinLevel canônico e SupportsPlanetaryConquestRts (false apenas para planet_secret_aether);
    /// - Vínculo exato do MonoScript de SecretPlanetSceneRuntimeController.cs e DefaultPlanetId correto em cada cena;
    /// - SecretPlanetSceneCatalog possui exatamente os 6 planetas secretos e TODAS as referências de modelos/texturas existem em disco;
    /// - Santuário do Éter respeita EXTERIOR = INTERIOR (usa todas as 7 texturas compartilhadas de SecretPlanetBiomeRegistry + planet_secret_aether.fbx);
    /// - Tálassa Gelada usa PlanetBiome.Glacial, SquadBiomeHazardKind.CryoStorm e FBXs Phase8/ice_*;
    /// - Zero emojis ou glifos-ícone Unicode proibidos nos scripts novos.
    /// </summary>
    public sealed class SecretPlanetsDedicatedScenesTests
    {
        private const float BootstrapCameraHeightY = 5.2f;
        private const float BootstrapCameraBackOffsetZ = 11f;
        private const double FogDensityTolerance = 1e-5;
        private const double ColorComponentTolerance = 1e-4;
        private const double CameraPositionTolerance = 1e-3;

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

            var expected = new (string PlanetId, string SceneName, string LoadingMapId, int RequiredMinLevel, bool SupportsRts)[]
            {
                ("planet_secret_aether", "Scene_Secret_SantuarioEter", "secret_santuario_eter", 1, false),
                ("cosmos_planet_14", "Scene_Secret_OrbeObsidiana", "secret_orbe_obsidiana", 45, true),
                ("cosmos_planet_18", "Scene_Secret_TalassaGelada", "secret_talassa_gelada", 48, true),
                ("cosmos_planet_17", "Scene_Secret_NebulaDraconis", "secret_nebula_draconis", 68, true),
                ("cosmos_planet_19", "Scene_Secret_ForjaEter", "secret_forja_eter", 72, true),
                ("cosmos_planet_25", "Scene_Secret_TronoEstrelas", "secret_trono_estrelas", 88, true),
            };

            var expectedIds = new HashSet<string>(expected.Select(e => e.PlanetId), StringComparer.Ordinal);
            var actualIds = new HashSet<string>(all.Select(s => s.PlanetId), StringComparer.Ordinal);
            Assert.AreEqual(expected.Length, actualIds.Count, "PlanetIds do catálogo devem ser únicos.");
            CollectionAssert.AreEquivalent(expectedIds, actualIds, "Conjunto exato dos 6 planetas secretos divergiu.");

            int rtsEnabledCount = 0;
            int rtsDisabledCount = 0;
            foreach (var spec in all)
            {
                Assert.IsNotNull(spec);
                bool isSanctuary = string.Equals(spec.PlanetId, "planet_secret_aether", StringComparison.Ordinal);
                if (isSanctuary)
                {
                    Assert.IsFalse(spec.SupportsPlanetaryConquestRts, "planet_secret_aether não deve suportar conquista RTS.");
                    rtsDisabledCount++;
                }
                else
                {
                    StringAssert.StartsWith("cosmos_planet_", spec.PlanetId, "Os 5 planetas secretos conquistáveis devem usar prefixo cosmos_planet_.");
                    Assert.IsTrue(spec.SupportsPlanetaryConquestRts, $"{spec.PlanetId} deve suportar conquista RTS.");
                    rtsEnabledCount++;
                }
            }
            Assert.AreEqual(1, rtsDisabledCount, "Apenas planet_secret_aether deve ter SupportsPlanetaryConquestRts=false.");
            Assert.AreEqual(5, rtsEnabledCount, "Todos os 5 cosmos_planet_* secretos devem ter SupportsPlanetaryConquestRts=true.");

            foreach (var exp in expected)
            {
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(exp.PlanetId, out var byId), $"Falha em TryGetByPlanetId({exp.PlanetId}).");
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetBySceneName(exp.SceneName, out var byScene), $"Falha em TryGetBySceneName({exp.SceneName}).");
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetBySceneName(exp.SceneName + ".unity", out var byUnityPath));
                Assert.AreSame(byId, byScene);
                Assert.AreSame(byId, byUnityPath);
                Assert.AreEqual(exp.PlanetId, byId.PlanetId);
                Assert.AreEqual(exp.SceneName, byId.SceneName);
                Assert.AreEqual(exp.LoadingMapId, byId.LoadingMapId);
                Assert.AreEqual(exp.RequiredMinLevel, byId.RequiredMinLevel, $"RequiredMinLevel canônico incorreto para {exp.PlanetId}.");
                Assert.AreEqual(exp.SupportsRts, byId.SupportsPlanetaryConquestRts, $"SupportsPlanetaryConquestRts incorreto para {exp.PlanetId}.");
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

        private static readonly Regex YamlDocumentHeaderRegex = new Regex(
            @"(?m)^--- !u!(\d+) &(-?\d+)\r?$",
            RegexOptions.Compiled);

        private sealed class UnityYamlDocument
        {
            public string ClassId;
            public string FileId;
            public string Body;
        }

        private static List<UnityYamlDocument> ParseUnityYamlDocuments(string yaml)
        {
            var docs = new List<UnityYamlDocument>();
            var matches = YamlDocumentHeaderRegex.Matches(yaml);
            for (int i = 0; i < matches.Count; i++)
            {
                int bodyStart = matches[i].Index + matches[i].Length;
                int bodyEnd = i + 1 < matches.Count ? matches[i + 1].Index : yaml.Length;
                docs.Add(new UnityYamlDocument
                {
                    ClassId = matches[i].Groups[1].Value,
                    FileId = matches[i].Groups[2].Value,
                    Body = yaml.Substring(bodyStart, bodyEnd - bodyStart)
                });
            }
            return docs;
        }

        private static float ParseYamlFloat(string yamlBody, string fieldName, string context)
        {
            var m = Regex.Match(
                yamlBody,
                $@"(?m)^\s*{Regex.Escape(fieldName)}:\s*([-+]?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?)\s*$");
            Assert.IsTrue(m.Success, $"Campo '{fieldName}' ausente ou inválido em {context}.");
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static SecretPlanetRgb ParseYamlColor(string yamlBody, string fieldName, string context)
        {
            const string num = @"([-+]?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?)";
            var m = Regex.Match(
                yamlBody,
                $@"(?m)^\s*{Regex.Escape(fieldName)}:\s*\{{\s*r:\s*{num}\s*,\s*g:\s*{num}\s*,\s*b:\s*{num}\s*,\s*a:\s*{num}\s*\}}\s*$");
            Assert.IsTrue(m.Success, $"Cor '{fieldName}' ausente ou inválida em {context}.");
            return new SecretPlanetRgb(
                float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture));
        }

        private static (float X, float Y, float Z) ParseYamlVector3(string yamlBody, string fieldName, string context)
        {
            const string num = @"([-+]?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?)";
            var m = Regex.Match(
                yamlBody,
                $@"(?m)^\s*{Regex.Escape(fieldName)}:\s*\{{\s*x:\s*{num}\s*,\s*y:\s*{num}\s*,\s*z:\s*{num}\s*\}}\s*$");
            Assert.IsTrue(m.Success, $"Vector3 '{fieldName}' ausente ou inválido em {context}.");
            return (
                float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        }

        private static void AssertColorEqual(SecretPlanetRgb expected, SecretPlanetRgb actual, string label)
        {
            Assert.AreEqual(expected.R, actual.R, ColorComponentTolerance, $"{label}.r divergiu.");
            Assert.AreEqual(expected.G, actual.G, ColorComponentTolerance, $"{label}.g divergiu.");
            Assert.AreEqual(expected.B, actual.B, ColorComponentTolerance, $"{label}.b divergiu.");
            Assert.AreEqual(expected.A, actual.A, ColorComponentTolerance, $"{label}.a divergiu.");
        }

        [Test]
        public void AllSixUnityScenes_MatchCatalogFogAmbientBackgroundAndCameraPosition()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var allSpecs = SecretPlanetSceneCatalog.GetAll();
            Assert.AreEqual(6, allSpecs.Count, "SecretPlanetSceneCatalog.GetAll() deve retornar exatamente 6 cenas.");

            int checkedScenes = 0;
            foreach (var spec in allSpecs)
            {
                string sceneFile = spec.SceneName + ".unity";
                string scenePath = Path.Combine(assetsRoot, "Scenes", sceneFile);
                Assert.IsTrue(File.Exists(scenePath), $"Cena .unity ausente: {scenePath}");

                string yaml = File.ReadAllText(scenePath);
                var docs = ParseUnityYamlDocuments(yaml);
                Assert.IsNotEmpty(docs, $"{sceneFile} deve conter documentos YAML válidos.");

                var renderSettings = docs.SingleOrDefault(d => d.ClassId == "104" && d.Body.Contains("RenderSettings:"));
                Assert.IsNotNull(renderSettings, $"{sceneFile}: bloco RenderSettings (!u!104) ausente.");
                Assert.AreEqual(1f, ParseYamlFloat(renderSettings.Body, "m_Fog", sceneFile), FogDensityTolerance, $"{sceneFile}: m_Fog deve estar ativo (1).");
                Assert.AreEqual(3f, ParseYamlFloat(renderSettings.Body, "m_FogMode", sceneFile), FogDensityTolerance, $"{sceneFile}: m_FogMode deve ser ExponentialSquared (3).");
                Assert.AreEqual(1f, ParseYamlFloat(renderSettings.Body, "m_AmbientMode", sceneFile), FogDensityTolerance, $"{sceneFile}: m_AmbientMode deve ser Trilight (1).");

                float actualFogDensity = ParseYamlFloat(renderSettings.Body, "m_FogDensity", sceneFile);
                Assert.AreEqual(spec.FogDensity, actualFogDensity, FogDensityTolerance, $"{sceneFile}: m_FogDensity divergiu do catálogo.");

                SecretPlanetRgb actualFogColor = ParseYamlColor(renderSettings.Body, "m_FogColor", sceneFile);
                AssertColorEqual(spec.FogColor, actualFogColor, $"{sceneFile}: m_FogColor");

                SecretPlanetRgb actualAmbientSky = ParseYamlColor(renderSettings.Body, "m_AmbientSkyColor", sceneFile);
                AssertColorEqual(new SecretPlanetRgb(spec.AmbientSkyColor.R, spec.AmbientSkyColor.G, spec.AmbientSkyColor.B, 1f), actualAmbientSky, $"{sceneFile}: m_AmbientSkyColor");

                SecretPlanetRgb actualAmbientEquator = ParseYamlColor(renderSettings.Body, "m_AmbientEquatorColor", sceneFile);
                AssertColorEqual(new SecretPlanetRgb(spec.AmbientEquatorColor.R, spec.AmbientEquatorColor.G, spec.AmbientEquatorColor.B, 1f), actualAmbientEquator, $"{sceneFile}: m_AmbientEquatorColor");

                SecretPlanetRgb actualAmbientGround = ParseYamlColor(renderSettings.Body, "m_AmbientGroundColor", sceneFile);
                AssertColorEqual(new SecretPlanetRgb(spec.AmbientGroundColor.R, spec.AmbientGroundColor.G, spec.AmbientGroundColor.B, 1f), actualAmbientGround, $"{sceneFile}: m_AmbientGroundColor");

                var mainCamGo = docs.SingleOrDefault(d => d.ClassId == "1" && Regex.IsMatch(d.Body, @"(?m)^\s*m_Name:\s*Main Camera\s*$"));
                Assert.IsNotNull(mainCamGo, $"{sceneFile}: GameObject 'Main Camera' (!u!1) ausente.");
                Assert.IsTrue(Regex.IsMatch(mainCamGo.Body, @"(?m)^\s*m_TagString:\s*MainCamera\s*$"), $"{sceneFile}: Main Camera deve ter tag MainCamera.");

                string camOwnerPattern = $@"(?m)^\s*m_GameObject:\s*\{{\s*fileID:\s*{Regex.Escape(mainCamGo.FileId)}\s*\}}\s*$";
                var camComp = docs.SingleOrDefault(d => d.ClassId == "20" && Regex.IsMatch(d.Body, camOwnerPattern));
                Assert.IsNotNull(camComp, $"{sceneFile}: componente Camera (!u!20) da Main Camera ausente.");
                Assert.AreEqual(2f, ParseYamlFloat(camComp.Body, "m_ClearFlags", sceneFile), FogDensityTolerance, $"{sceneFile}: m_ClearFlags deve ser SolidColor (2).");

                SecretPlanetRgb actualBgColor = ParseYamlColor(camComp.Body, "m_BackGroundColor", sceneFile);
                AssertColorEqual(new SecretPlanetRgb(spec.SkyColor.R, spec.SkyColor.G, spec.SkyColor.B, 1f), actualBgColor, $"{sceneFile}: m_BackGroundColor");

                var camTransform = docs.SingleOrDefault(d => d.ClassId == "4" && Regex.IsMatch(d.Body, camOwnerPattern));
                Assert.IsNotNull(camTransform, $"{sceneFile}: componente Transform (!u!4) da Main Camera ausente.");
                Assert.IsTrue(Regex.IsMatch(mainCamGo.Body, $@"(?m)^\s*-\s*component:\s*\{{\s*fileID:\s*{Regex.Escape(camComp.FileId)}\s*\}}\s*$"), $"{sceneFile}: Main Camera não lista o componente Camera em m_Component.");
                Assert.IsTrue(Regex.IsMatch(mainCamGo.Body, $@"(?m)^\s*-\s*component:\s*\{{\s*fileID:\s*{Regex.Escape(camTransform.FileId)}\s*\}}\s*$"), $"{sceneFile}: Main Camera não lista o componente Transform em m_Component.");

                var actualCamPos = ParseYamlVector3(camTransform.Body, "m_LocalPosition", $"{sceneFile}:MainCamera.Transform");
                float expectedCamX = spec.SpawnX;
                float expectedCamY = BootstrapCameraHeightY;
                float expectedCamZ = spec.SpawnZ - BootstrapCameraBackOffsetZ;
                Assert.AreEqual(expectedCamX, actualCamPos.X, CameraPositionTolerance, $"{sceneFile}: Main Camera m_LocalPosition.x divergiu.");
                Assert.AreEqual(expectedCamY, actualCamPos.Y, CameraPositionTolerance, $"{sceneFile}: Main Camera m_LocalPosition.y divergiu.");
                Assert.AreEqual(expectedCamZ, actualCamPos.Z, CameraPositionTolerance, $"{sceneFile}: Main Camera m_LocalPosition.z divergiu.");

                checkedScenes++;
            }

            Assert.AreEqual(6, checkedScenes, "A verificação de paridade 1:1 deve cobrir todas as 6 cenas secretas.");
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
