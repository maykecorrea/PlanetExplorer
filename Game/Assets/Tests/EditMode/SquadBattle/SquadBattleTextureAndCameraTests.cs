using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Pure-C# EditMode guard tests covering the SquadBattle 3/4 RTS camera framing,
    /// fog veil height reduction, extracted PBR model texture pack (.png + .meta integrity),
    /// and runtime/postprocessor wiring of SquadBattleModelVisuals and ground tiling.
    /// </summary>
    public sealed class SquadBattleTextureAndCameraTests
    {
        private const float HalfDefaultFovDeg = 19f;
        private const float MinSafeFrustumAngleDeg = 12f;
        private const int MinExpectedAlbedoCount = 67;

        private static readonly string[] RequiredAlbedoStems =
        {
            "anu_citadel",
            "exp_coletor",
            "anu_barracks",
            "anu_forge",
            "anu_astral_lyceum",
            "anu_monster_sanctuary",
            "archon_cathedral_citadel",
            "archon_legion_crypt",
            "gen_archon_vorath",
            "gen_archon_malakor_avatar",
        };

        private static readonly Regex FileFormatVersion2Regex =
            new Regex(@"^fileFormatVersion:\s*2\s*$", RegexOptions.Multiline);
        private static readonly Regex GuidRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex FolderAssetYesRegex =
            new Regex(@"^folderAsset:\s*yes\s*$", RegexOptions.Multiline);
        private static readonly Regex TextureType1Regex =
            new Regex(@"^\s*textureType:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex SrgbTexture0Regex =
            new Regex(@"^\s*sRGBTexture:\s*0\s*$", RegexOptions.Multiline);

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

        private static float ParseFloatConst(string source, string constName, string fileLabel)
        {
            // Matches either "const float Name = 12.5f;" or comma-separated "const float A = 1f, Name = 2f;".
            string pattern = @"\bconst\s+float\s+(?:[^;]*?,\s*)?" + Regex.Escape(constName) + @"\s*=\s*(-?\d+(?:\.\d+)?)f?\b";
            Match m = Regex.Match(source, pattern);
            Assert.IsTrue(m.Success, "Could not find float constant '" + constName + "' in " + fileLabel + ".");

            float value;
            bool parsed = float.TryParse(
                m.Groups[1].Value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
            Assert.IsTrue(parsed, "Could not parse float value '" + m.Groups[1].Value + "' for '" + constName + "' in " + fileLabel + ".");
            return value;
        }

        [Test]
        public void SquadRtsCamera_UsesAngledSlightlyLateralThreeQuarterView()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string cameraPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadRtsCamera.cs");
            Assert.IsTrue(File.Exists(cameraPath), "SquadRtsCamera.cs missing: " + cameraPath);
            string cameraSrc = File.ReadAllText(cameraPath);

            float defaultYaw = ParseFloatConst(cameraSrc, "DefaultYaw", "SquadRtsCamera.cs");
            float minDist = ParseFloatConst(cameraSrc, "MinDist", "SquadRtsCamera.cs");
            float minPitch = ParseFloatConst(cameraSrc, "MinPitch", "SquadRtsCamera.cs");
            float maxPitch = ParseFloatConst(cameraSrc, "MaxPitch", "SquadRtsCamera.cs");
            float minCameraHeight = ParseFloatConst(cameraSrc, "MinCameraHeight", "SquadRtsCamera.cs");

            Assert.That(minPitch, Is.InRange(28f, 38f),
                "SquadRtsCamera.MinPitch must stay in [28, 38] for angled 3/4 view.");
            Assert.That(maxPitch, Is.InRange(42f, 50f),
                "SquadRtsCamera.MaxPitch must stay in [42, 50] for angled 3/4 view.");
            Assert.Less(minPitch, maxPitch,
                "SquadRtsCamera.MinPitch must be strictly less than MaxPitch.");
            Assert.GreaterOrEqual(minPitch - HalfDefaultFovDeg, MinSafeFrustumAngleDeg,
                "SquadRtsCamera.MinPitch - 19 deg must remain >= 12 deg so frustum ground clamp stays finite.");

            float minZoomHeight = minDist * (float)Math.Sin(minPitch * (Math.PI / 180.0));
            Assert.GreaterOrEqual(minZoomHeight, minCameraHeight,
                "MinDist * sin(MinPitch) (" + minZoomHeight.ToString("F3", CultureInfo.InvariantCulture)
                + ") must be >= MinCameraHeight (" + minCameraHeight.ToString("F3", CultureInfo.InvariantCulture)
                + ") so zoom-in is not artificially blocked.");

            Assert.AreNotEqual(0f, defaultYaw, "DefaultYaw must not be cardinal 0 deg.");
            Assert.AreNotEqual(45f, defaultYaw, "DefaultYaw must not be pure diagonal 45 deg.");
            Assert.AreNotEqual(90f, defaultYaw, "DefaultYaw must not be cardinal 90 deg.");
            bool isSlightlyLateral =
                (defaultYaw >= 15f && defaultYaw <= 40f) ||
                (defaultYaw >= 50f && defaultYaw <= 75f);
            Assert.IsTrue(isSlightlyLateral,
                "DefaultYaw (" + defaultYaw.ToString("F1", CultureInfo.InvariantCulture)
                + ") must be slightly lateral in [15, 40] or [50, 75].");

            string fogPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadFogAndMinimap.cs");
            Assert.IsTrue(File.Exists(fogPath), "SquadFogAndMinimap.cs missing: " + fogPath);
            string fogSrc = File.ReadAllText(fogPath);

            float defaultVeilOffset = ParseFloatConst(fogSrc, "DefaultVeilOffset", "SquadFogAndMinimap.cs");
            Assert.LessOrEqual(defaultVeilOffset, 2.0f,
                "SquadFogAndMinimap.DefaultVeilOffset must be <= 2.0f to minimize parallax at lower 3/4 pitch.");
        }

        [Test]
        public void SquadBattlePbrTextures_CoverAllExpectedPackedModels_WithValidUniqueMetas()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string squadTexturesDir = Path.Combine(assetsRoot, "Resources", "Textures", "SquadBattle");
            string modelsDir = Path.Combine(squadTexturesDir, "Models");
            string modelsFolderMeta = Path.Combine(squadTexturesDir, "Models.meta");

            Assert.IsTrue(Directory.Exists(modelsDir),
                "Missing extracted SquadBattle model textures folder: " + modelsDir);
            Assert.IsTrue(File.Exists(modelsFolderMeta),
                "Missing folder meta for Models directory: " + modelsFolderMeta);

            var failures = new List<string>();
            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);

            string folderMetaText = File.ReadAllText(modelsFolderMeta);
            if (!FileFormatVersion2Regex.IsMatch(folderMetaText))
                failures.Add("Models.meta: missing fileFormatVersion: 2");
            if (!FolderAssetYesRegex.IsMatch(folderMetaText))
                failures.Add("Models.meta: missing folderAsset: yes");

            Match folderGuidMatch = GuidRegex.Match(folderMetaText);
            if (!folderGuidMatch.Success)
            {
                failures.Add("Models.meta: missing valid 32-hex lowercase guid");
            }
            else
            {
                seenGuids[folderGuidMatch.Groups[1].Value] = "Models.meta";
            }

            string[] albedoFiles = Directory.GetFiles(modelsDir, "*_albedo.png", SearchOption.TopDirectoryOnly);
            if (albedoFiles.Length < MinExpectedAlbedoCount)
            {
                failures.Add("Models/: expected >= " + MinExpectedAlbedoCount
                    + " *_albedo.png files, found " + albedoFiles.Length);
            }

            for (int i = 0; i < RequiredAlbedoStems.Length; i++)
            {
                string stem = RequiredAlbedoStems[i];
                string expectedPath = Path.Combine(modelsDir, stem + "_albedo.png");
                if (!File.Exists(expectedPath))
                    failures.Add("Models/: missing required albedo texture '" + stem + "_albedo.png'");
            }

            string[] pngFiles = Directory.GetFiles(modelsDir, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(pngFiles, StringComparer.Ordinal);

            for (int i = 0; i < pngFiles.Length; i++)
            {
                string pngPath = pngFiles[i];
                string fileName = Path.GetFileName(pngPath);
                string metaPath = pngPath + ".meta";

                if (!File.Exists(metaPath))
                {
                    failures.Add("Models/" + fileName + ": missing matching .png.meta");
                    continue;
                }

                string metaText = File.ReadAllText(metaPath);
                if (!FileFormatVersion2Regex.IsMatch(metaText))
                    failures.Add("Models/" + fileName + ".meta: missing fileFormatVersion: 2");

                Match guidMatch = GuidRegex.Match(metaText);
                if (!guidMatch.Success)
                {
                    failures.Add("Models/" + fileName + ".meta: missing valid 32-hex lowercase guid");
                }
                else
                {
                    string guid = guidMatch.Groups[1].Value;
                    string existingOwner;
                    if (seenGuids.TryGetValue(guid, out existingOwner))
                    {
                        failures.Add("Duplicate GUID '" + guid + "' between "
                            + existingOwner + " and Models/" + fileName + ".meta");
                    }
                    else
                    {
                        seenGuids[guid] = "Models/" + fileName + ".meta";
                    }
                }

                if (fileName.EndsWith("_normal.png", StringComparison.Ordinal))
                {
                    if (!TextureType1Regex.IsMatch(metaText))
                        failures.Add("Models/" + fileName + ".meta: normal map must have textureType: 1");
                    if (!SrgbTexture0Regex.IsMatch(metaText))
                        failures.Add("Models/" + fileName + ".meta: normal map must have sRGBTexture: 0");
                }
                else if (fileName.EndsWith("_metallic_smoothness.png", StringComparison.Ordinal))
                {
                    if (!SrgbTexture0Regex.IsMatch(metaText))
                        failures.Add("Models/" + fileName + ".meta: metallic/smoothness map must have sRGBTexture: 0");
                }
            }

            // Ensure no GUID collision between Models (including Models.meta) and sibling SquadBattle textures.
            string[] siblingMetas = Directory.GetFiles(squadTexturesDir, "*.meta", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < siblingMetas.Length; i++)
            {
                string siblingPath = siblingMetas[i];
                if (string.Equals(Path.GetFullPath(siblingPath), Path.GetFullPath(modelsFolderMeta), StringComparison.Ordinal))
                    continue;
                Match m = GuidRegex.Match(File.ReadAllText(siblingPath));
                if (!m.Success) continue;
                string existingOwner;
                if (seenGuids.TryGetValue(m.Groups[1].Value, out existingOwner))
                {
                    failures.Add("Duplicate GUID '" + m.Groups[1].Value + "' between "
                        + existingOwner + " and " + Path.GetFileName(siblingPath));
                }
            }

            Assert.IsEmpty(failures,
                "SquadBattle PBR texture pack validation failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void SquadBattleModelVisuals_IsWiredIntoAllPresentationSpawners_AndGroundTilingEnabled()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string modelVisualsPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadBattleModelVisuals.cs");
            Assert.IsTrue(File.Exists(modelVisualsPath), "SquadBattleModelVisuals.cs missing: " + modelVisualsPath);
            string modelVisualsSrc = File.ReadAllText(modelVisualsPath);
            StringAssert.Contains("ApplyTexturesIfUntextured", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must define ApplyTexturesIfUntextured.");
            StringAssert.Contains("ClearStaticCaches", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must define ClearStaticCaches.");

            string squadVisualKitPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadVisualKit.cs");
            Assert.IsTrue(File.Exists(squadVisualKitPath), "SquadVisualKit.cs missing: " + squadVisualKitPath);
            string squadVisualKitSrc = File.ReadAllText(squadVisualKitPath);
            StringAssert.Contains("SquadBattleModelVisuals.ApplyTexturesIfUntextured", squadVisualKitSrc,
                "SquadVisualKit.cs must call SquadBattleModelVisuals.ApplyTexturesIfUntextured.");
            StringAssert.Contains("SquadBattleModelVisuals.ClearStaticCaches", squadVisualKitSrc,
                "SquadVisualKit.cs must call SquadBattleModelVisuals.ClearStaticCaches.");
            StringAssert.Contains("HasAuthoredGroundTexture", squadVisualKitSrc,
                "SquadVisualKit.cs must define HasAuthoredGroundTexture.");
            StringAssert.Contains("source.wrapMode", squadVisualKitSrc,
                "SquadVisualKit.cs must preserve source.wrapMode when cloning ground textures.");

            string squadEntityViewPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadEntityView.cs");
            Assert.IsTrue(File.Exists(squadEntityViewPath), "SquadEntityView.cs missing: " + squadEntityViewPath);
            string squadEntityViewSrc = File.ReadAllText(squadEntityViewPath);
            StringAssert.Contains("SquadBattleModelVisuals.ApplyTexturesIfUntextured", squadEntityViewSrc,
                "SquadEntityView.cs must call SquadBattleModelVisuals.ApplyTexturesIfUntextured.");

            string squadControllerPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadBattleController.cs");
            Assert.IsTrue(File.Exists(squadControllerPath), "SquadBattleController.cs missing: " + squadControllerPath);
            string squadControllerSrc = File.ReadAllText(squadControllerPath);
            StringAssert.Contains("SquadBattleModelVisuals.ApplyTexturesIfUntextured", squadControllerSrc,
                "SquadBattleController.cs must call SquadBattleModelVisuals.ApplyTexturesIfUntextured.");
            StringAssert.Contains("SquadBattleModelVisuals.ClearStaticCaches", squadControllerSrc,
                "SquadBattleController.cs must call SquadBattleModelVisuals.ClearStaticCaches.");
            StringAssert.Contains("SetTextureScale(\"_BaseMap\"", squadControllerSrc,
                "SquadBattleController.cs must call SetTextureScale(\"_BaseMap\", ...) for authored ground tiling.");

            string archonBasePath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "ArchonBase", "ArchonBaseRuntimeController.cs");
            Assert.IsTrue(File.Exists(archonBasePath), "ArchonBaseRuntimeController.cs missing: " + archonBasePath);
            string archonBaseSrc = File.ReadAllText(archonBasePath);
            StringAssert.Contains("SquadBattleModelVisuals.ApplyTexturesIfUntextured", archonBaseSrc,
                "ArchonBaseRuntimeController.cs must call SquadBattleModelVisuals.ApplyTexturesIfUntextured.");

            string postprocessorPath = Path.Combine(
                assetsRoot, "Scripts", "Editor", "AAAPbrTextureImportPostprocessor.cs");
            Assert.IsTrue(File.Exists(postprocessorPath), "AAAPbrTextureImportPostprocessor.cs missing: " + postprocessorPath);
            string postprocessorSrc = File.ReadAllText(postprocessorPath);
            StringAssert.Contains("Resources/Textures/SquadBattle/Models/", postprocessorSrc,
                "AAAPbrTextureImportPostprocessor.cs must handle Resources/Textures/SquadBattle/Models/.");
        }
    }
}
