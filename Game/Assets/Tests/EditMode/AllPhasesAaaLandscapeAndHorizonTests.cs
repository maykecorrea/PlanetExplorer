using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests validating the AAA landscape and endless horizon overhaul
    /// across Phases 1-10 and Epilogue Porto Livre de ANU:
    /// - Khar-Dun Phase 1 open frontier clustered PBR landmarks and shrines;
    /// - Seamless 360-degree panoramic horizon texture sets and Unity meta wrap settings;
    /// - Skyline ring clearance outside the 1000m x 1000m frontier and zero legacy untextured
    ///   prop references in Phases 2-6 WorldBuilders, plus wired Phase2 EnvironmentKit materials.
    /// </summary>
    public sealed class AllPhasesAaaLandscapeAndHorizonTests
    {
        private static readonly byte[] PngMagic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static string ResolveResourcesRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources");
        }

        private static string ResolveScriptsRoot()
        {
            string resourcesRoot = ResolveResourcesRoot();
            string assetsRoot = Directory.GetParent(resourcesRoot)?.FullName ?? string.Empty;
            return Path.Combine(assetsRoot, "Scripts");
        }

        private static string ToDiskPath(string resourcesRoot, string resourcePath, string extension)
        {
            string rel = resourcePath.Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(resourcesRoot, rel + extension);
        }

        private static bool TryReadPngDimensions(string pngPath, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (!File.Exists(pngPath)) return false;

            byte[] header = new byte[24];
            using (var fs = File.OpenRead(pngPath))
            {
                if (fs.Read(header, 0, header.Length) < 24) return false;
            }

            for (int i = 0; i < PngMagic.Length; i++)
            {
                if (header[i] != PngMagic[i]) return false;
            }

            width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            return width > 0 && height > 0;
        }

        private static string ExtractMethodBody(string source, string methodSignatureToken)
        {
            int sigIdx = source.IndexOf(methodSignatureToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Method '{methodSignatureToken}' not found.");

            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Opening brace not found for '{methodSignatureToken}'.");

            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }

            Assert.Fail($"Closing brace not found for '{methodSignatureToken}'.");
            return string.Empty;
        }

        [Test]
        public void KharDunOpenFrontier_HasClusteredPbrLandmarks_AndZeroLegacyModels()
        {
            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            var shrines = KharDunOpenFrontierWorldData.GetLoreShrines();
            var landmarks = KharDunOpenFrontierWorldData.GetFrontierLandmarks();

            Assert.IsNotNull(habitats);
            Assert.IsNotNull(shrines);
            Assert.IsNotNull(landmarks);
            Assert.AreEqual(7, habitats.Count, "Expected 7 planetary habitats in Khar-Dun.");
            Assert.AreEqual(6, shrines.Count, "Expected 6 lore shrines in Khar-Dun outer habitats.");
            Assert.GreaterOrEqual(landmarks.Count, 60, $"Expected >= 60 landmarks, found {landmarks.Count}.");

            string resourcesRoot = ResolveResourcesRoot();
            Assert.IsTrue(Directory.Exists(resourcesRoot), $"Resources directory not found: '{resourcesRoot}'.");

            string[] forbiddenPrefixes =
            {
                "Models/KharDun/prop_",
                "Models/KharDun/wreckage_",
                "Models/ScenarioPhase1/",
            };

            const string requiredPrefix = "Models/EnvironmentKit/Phase1/";
            var seenLandmarkIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenShrineIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var countByHabitat = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var h in habitats)
            {
                Assert.IsNotNull(h);
                if (!h.IsSafeSanctuary)
                    countByHabitat[h.Id] = 0;
            }
            Assert.AreEqual(6, countByHabitat.Count, "Expected 6 non-sanctuary outer habitats.");

            foreach (var shrine in shrines)
            {
                Assert.IsNotNull(shrine);
                Assert.IsTrue(seenShrineIds.Add(shrine.ShrineId), $"Duplicate shrine ID: '{shrine.ShrineId}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(shrine.FallbackModelPath), $"Shrine '{shrine.ShrineId}' has empty model path.");

                foreach (string bad in forbiddenPrefixes)
                    Assert.IsFalse(shrine.FallbackModelPath.StartsWith(bad, StringComparison.OrdinalIgnoreCase),
                        $"Shrine '{shrine.ShrineId}' uses legacy model path '{shrine.FallbackModelPath}'.");

                Assert.IsTrue(shrine.FallbackModelPath.StartsWith(requiredPrefix, StringComparison.Ordinal),
                    $"Shrine '{shrine.ShrineId}' must use '{requiredPrefix}', got '{shrine.FallbackModelPath}'.");

                string fbxPath = ToDiskPath(resourcesRoot, shrine.FallbackModelPath, ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), $"Shrine FBX missing on disk: '{fbxPath}'.");
            }

            foreach (var lm in landmarks)
            {
                Assert.IsNotNull(lm);
                Assert.IsTrue(seenLandmarkIds.Add(lm.Id), $"Duplicate landmark ID: '{lm.Id}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(lm.ResourcePath), $"Landmark '{lm.Id}' has empty resource path.");

                foreach (string bad in forbiddenPrefixes)
                    Assert.IsFalse(lm.ResourcePath.StartsWith(bad, StringComparison.OrdinalIgnoreCase),
                        $"Landmark '{lm.Id}' uses legacy model path '{lm.ResourcePath}'.");

                Assert.IsTrue(lm.ResourcePath.StartsWith(requiredPrefix, StringComparison.Ordinal),
                    $"Landmark '{lm.Id}' must use '{requiredPrefix}', got '{lm.ResourcePath}'.");

                string fbxPath = ToDiskPath(resourcesRoot, lm.ResourcePath, ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), $"Landmark FBX missing on disk: '{fbxPath}'.");

                Assert.IsFalse(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(lm.PosX, lm.PosZ, 6f),
                    $"Landmark '{lm.Id}' ({lm.PosX}, {lm.PosZ}) intrudes into Core Cenario A (+6m pad).");

                Assert.GreaterOrEqual(lm.PosX, KharDunOpenFrontierWorldData.MinX, $"Landmark '{lm.Id}' X below MinX.");
                Assert.LessOrEqual(lm.PosX, KharDunOpenFrontierWorldData.MaxX, $"Landmark '{lm.Id}' X above MaxX.");
                Assert.GreaterOrEqual(lm.PosZ, KharDunOpenFrontierWorldData.MinZ, $"Landmark '{lm.Id}' Z below MinZ.");
                Assert.LessOrEqual(lm.PosZ, KharDunOpenFrontierWorldData.MaxZ, $"Landmark '{lm.Id}' Z above MaxZ.");

                Assert.IsTrue(countByHabitat.ContainsKey(lm.HabitatId),
                    $"Landmark '{lm.Id}' references unknown or safe-sanctuary habitat '{lm.HabitatId}'.");
                countByHabitat[lm.HabitatId]++;
            }

            foreach (var kv in countByHabitat)
            {
                Assert.GreaterOrEqual(kv.Value, 10,
                    $"Outer habitat '{kv.Key}' has only {kv.Value} landmarks (expected >= 10).");
            }
        }

        [Test]
        public void EndlessHorizonVistaRules_All11OpenBiomes_HaveValidSeamlessPanoramaTexturesAndMetas()
        {
            var openBiomes = new[]
            {
                EndlessHorizonBiome.Phase1_KharDunSteppe,
                EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley,
                EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
                EndlessHorizonBiome.Phase4_NoZeroChronoHorizon,
                EndlessHorizonBiome.Phase5_MiragemMirrorHorizon,
                EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon,
                EndlessHorizonBiome.Phase7_FendaDestrocosRiftHorizon,
                EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon,
                EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon,
                EndlessHorizonBiome.Phase10_CoracaoAnuFracturedHorizon,
                EndlessHorizonBiome.Epilogue_PortoLivreGoldenHorizon,
            };

            Assert.IsFalse(
                EndlessHorizonVistaRules.TryGetPanoramaSet(EndlessHorizonBiome.DreamWorld_AstralHorizon, out _),
                "DreamWorld_AstralHorizon should return false to keep its procedural astral horizon.");

            string resourcesRoot = ResolveResourcesRoot();
            Assert.IsTrue(Directory.Exists(resourcesRoot), $"Resources directory not found: '{resourcesRoot}'.");

            var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var biome in openBiomes)
            {
                Assert.IsTrue(EndlessHorizonVistaRules.TryGetPanoramaSet(biome, out var set),
                    $"TryGetPanoramaSet returned false for open biome '{biome}'.");

                Assert.GreaterOrEqual(set.TileU, 6f, $"TileU must be >= 6 for biome '{biome}'.");
                Assert.GreaterOrEqual(set.EmberGlow, 0f, $"EmberGlow must be >= 0 for biome '{biome}'.");

                var paths = new[]
                {
                    ("FarPath", set.FarPath),
                    ("MidPath", set.MidPath),
                    ("NearPath", set.NearPath),
                    ("DriftVeilPath", set.DriftVeilPath),
                };

                foreach (var (slot, resPath) in paths)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(resPath), $"{biome}.{slot} is empty.");
                    if (!checkedPaths.Add(resPath)) continue;

                    string pngPath = ToDiskPath(resourcesRoot, resPath, ".png");
                    Assert.IsTrue(File.Exists(pngPath), $"{biome}.{slot} PNG missing on disk: '{pngPath}'.");

                    Assert.IsTrue(TryReadPngDimensions(pngPath, out int width, out int height),
                        $"{biome}.{slot} has invalid PNG header: '{pngPath}'.");
                    Assert.GreaterOrEqual(width, 2048, $"{biome}.{slot} width {width} < 2048: '{pngPath}'.");
                    Assert.GreaterOrEqual(height, 756, $"{biome}.{slot} height {height} < 756: '{pngPath}'.");

                    string metaPath = pngPath + ".meta";
                    Assert.IsTrue(File.Exists(metaPath), $"{biome}.{slot} .png.meta missing: '{metaPath}'.");
                    string metaContent = File.ReadAllText(metaPath);

                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*wrapU:\s*0\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'wrapU: 0' (Repeat): '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*wrapV:\s*1\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'wrapV: 1' (Clamp): '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*maxTextureSize:\s*4096\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'maxTextureSize: 4096': '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*nPOTScale:\s*0\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'nPOTScale: 0': '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*streamingMipmaps:\s*0\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'streamingMipmaps: 0': '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*ignoreMipmapLimit:\s*1\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'ignoreMipmapLimit: 1': '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*filterMode:\s*2\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'filterMode: 2': '{metaPath}'.");
                    Assert.IsTrue(Regex.IsMatch(metaContent, @"(?m)^\s*aniso:\s*16\s*$"),
                        $"{biome}.{slot} .png.meta must specify 'aniso: 16': '{metaPath}'.");
                }
            }

            Assert.GreaterOrEqual(checkedPaths.Count, 34, "Expected at least 34 distinct seamless panorama PNGs (33 biome rings + shared drift veil).");
        }

        [Test]
        public void KharDunSkyline_And_Phases2To6_WorldBuilders_HaveZeroLegacyUntexturedProps()
        {
            string scriptsRoot = ResolveScriptsRoot();
            string resourcesRoot = ResolveResourcesRoot();

            // 1. KharDunPhase1Skyline panorama ring radii must all sit >= 1480m (outside the 1000m x 1000m frontier diagonal)
            string skylinePath = Path.Combine(scriptsRoot, "Presentation", "Environment", "KharDunPhase1Skyline.cs");
            Assert.IsTrue(File.Exists(skylinePath), $"Missing file: '{skylinePath}'.");
            string skylineSource = File.ReadAllText(skylinePath);
            string methodBody = ExtractMethodBody(skylineSource, "private bool TryBuildPanoramicImageLayers(");

            var radiusMatches = Regex.Matches(methodBody, @"\bRadius\s*=\s*([0-9]+(?:\.[0-9]+)?)f");
            Assert.GreaterOrEqual(radiusMatches.Count, 5, $"Expected >= 5 panorama rings in TryBuildPanoramicImageLayers, found {radiusMatches.Count}.");

            foreach (Match m in radiusMatches)
            {
                float radius = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                Assert.GreaterOrEqual(radius, 1480f,
                    $"Panorama ring radius {radius}f < 1480f in KharDunPhase1Skyline.TryBuildPanoramicImageLayers.");
            }

            // 2. Phases 2-6 WorldBuilders must not reference legacy untextured model directories
            var worldBuilders = new[]
            {
                Path.Combine(scriptsRoot, "Presentation", "VaelMora", "VaelMoraWorldBuilder.cs"),
                Path.Combine(scriptsRoot, "Presentation", "FerrumIX", "FerrumIXWorldBuilder.cs"),
                Path.Combine(scriptsRoot, "Presentation", "NoZero", "NoZeroWorldBuilder.cs"),
                Path.Combine(scriptsRoot, "Presentation", "MiragemDeVidro", "MiragemWorldBuilder.cs"),
                Path.Combine(scriptsRoot, "Presentation", "SelvaVyr", "SelvaVyrWorldBuilder.cs"),
            };

            var forbiddenBuilderPaths = new[]
            {
                "Models/Stage01Props/prop_",
                "Models/FerrumIX/Props/",
                "Models/FerrumIX/Machinery/",
                "Models/FerrumIX/Architecture/",
                "Models/NoZero/Props/",
                "Models/NoZero/Architecture/",
                "Models/MiragemDeVidro/Props/",
                "Models/SelvaVyr/Flora/",
            };

            foreach (string wbPath in worldBuilders)
            {
                Assert.IsTrue(File.Exists(wbPath), $"Missing WorldBuilder: '{wbPath}'.");
                string wbSource = File.ReadAllText(wbPath);
                foreach (string forbidden in forbiddenBuilderPaths)
                {
                    Assert.IsFalse(wbSource.IndexOf(forbidden, StringComparison.Ordinal) >= 0,
                        $"WorldBuilder '{Path.GetFileName(wbPath)}' still references legacy path '{forbidden}'.");
                }
            }

            // 3. The 4 fixed Phase2 EnvironmentKit materials must have wired non-zero _BaseMap textures
            var requiredMaterials = new[]
            {
                "vm_willow_tree__leaf.mat",
                "vm_willow_tree__wood.mat",
                "vm_ancient_rotunda__Ornament.mat",
                "vm_ancient_rotunda__Texts.mat",
            };

            string matDir = Path.Combine(resourcesRoot, "Materials", "EnvironmentKit", "Phase2");
            var baseMapPattern = new Regex(
                @"-\s*_BaseMap:\s*\r?\n\s*m_Texture:\s*\{fileID:\s*([1-9][0-9]*),\s*guid:\s*([0-9a-f]{32}),",
                RegexOptions.Multiline);

            foreach (string matFile in requiredMaterials)
            {
                string matPath = Path.Combine(matDir, matFile);
                Assert.IsTrue(File.Exists(matPath), $"Missing Phase2 material: '{matPath}'.");
                string matContent = File.ReadAllText(matPath);
                Match match = baseMapPattern.Match(matContent);
                Assert.IsTrue(match.Success,
                    $"Material '{matFile}' does not have a wired _BaseMap with non-zero fileID and valid 32-hex guid.");
                Assert.AreNotEqual(new string('0', 32), match.Groups[2].Value,
                    $"Material '{matFile}' has an all-zero _BaseMap guid.");
            }
        }

        [Test]
        public void KharDunFrontierCompat_DisablesLegacyCraterWall_And_SandstoneArchHasRestrainedEmission()
        {
            string scriptsRoot = ResolveScriptsRoot();
            string resourcesRoot = ResolveResourcesRoot();

            string skylinePath = Path.Combine(scriptsRoot, "Presentation", "Environment", "KharDunPhase1Skyline.cs");
            Assert.IsTrue(File.Exists(skylinePath), $"Missing file: '{skylinePath}'.");
            string skylineSource = File.ReadAllText(skylinePath);
            string methodBody = ExtractMethodBody(skylineSource, "public void ApplyFrontierCompatibilityMode()");

            bool referencesOuterMountains =
                methodBody.IndexOf("OuterMountainsName", StringComparison.Ordinal) >= 0 ||
                methodBody.IndexOf("ZA_Montanhas_ForaDoGrid", StringComparison.Ordinal) >= 0;
            Assert.IsTrue(referencesOuterMountains,
                "ApplyFrontierCompatibilityMode() must reference OuterMountainsName / ZA_Montanhas_ForaDoGrid.");
            Assert.IsTrue(methodBody.IndexOf("SetActive(false)", StringComparison.Ordinal) >= 0,
                "ApplyFrontierCompatibilityMode() must disable matched legacy crater wall via SetActive(false).");

            string matPath = Path.Combine(
                resourcesRoot,
                "Materials",
                "EnvironmentKit",
                "Phase1",
                "mv_rock_sandstone_arch__Mat_MV_RuTurq.mat");
            Assert.IsTrue(File.Exists(matPath), $"Missing sandstone arch material: '{matPath}'.");
            string matContent = File.ReadAllText(matPath);

            var emissionMatch = Regex.Match(
                matContent,
                @"-\s*_EmissionColor:\s*\{\s*r:\s*([0-9eE.+\-]+),\s*g:\s*([0-9eE.+\-]+),\s*b:\s*([0-9eE.+\-]+),\s*a:\s*([0-9eE.+\-]+)\s*\}");
            Assert.IsTrue(emissionMatch.Success,
                $"Material '{Path.GetFileName(matPath)}' is missing a parseable _EmissionColor property.");

            float r = float.Parse(emissionMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            float g = float.Parse(emissionMatch.Groups[2].Value, CultureInfo.InvariantCulture);
            float b = float.Parse(emissionMatch.Groups[3].Value, CultureInfo.InvariantCulture);
            float a = float.Parse(emissionMatch.Groups[4].Value, CultureInfo.InvariantCulture);

            Assert.IsFalse(
                Math.Abs(r - 1f) < 1e-4f && Math.Abs(g - 1f) < 1e-4f && Math.Abs(b - 1f) < 1e-4f && Math.Abs(a - 1f) < 1e-4f,
                $"Sandstone arch _EmissionColor must not be unrestrained white {{r: 1, g: 1, b: 1, a: 1}}.");
            Assert.Less(r, 0.5f, $"Sandstone arch _EmissionColor.r ({r}) must be < 0.5f.");
            Assert.Less(g, 0.5f, $"Sandstone arch _EmissionColor.g ({g}) must be < 0.5f.");
            Assert.Less(b, 0.5f, $"Sandstone arch _EmissionColor.b ({b}) must be < 0.5f.");
        }
    }
}
