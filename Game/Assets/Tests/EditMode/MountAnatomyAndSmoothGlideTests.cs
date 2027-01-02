using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode contract tests for the 21 anatomical BioCyber creature
    /// mount FBXs, their legacy rig and material meta bindings, calm hover glide
    /// motion in Aurea Nexo and Mothership collector drone controllers, and LF/icon
    /// hygiene across touched C# files and Blender re-rig recipes.
    /// Zero engine references; pure ASCII and pure LF.
    /// </summary>
    [TestFixture]
    public sealed class MountAnatomyAndSmoothGlideTests
    {
        private const int MinFbxBytes = 100 * 1024;
        private const float MaxAureaBobAmplitude = 0.06f;
        private const float MaxAureaRollDeg = 3.0f;
        private const float MaxMothershipHoverAmplitude = 0.04f;
        private const float MaxMothershipRollDeg = 1.5f;
        private const float MaxMothershipPitchDeg = 2.5f;
        private const float MaxMothershipSuspensionDrop = 0.025f;

        private static readonly string[] CreatureMountIds =
        {
            "mount_abyssal_eel_serpent",
            "mount_amethyst_wyvern",
            "mount_anu_draco_seraph",
            "mount_anu_khor_lupine",
            "mount_astral_kraken_glider",
            "mount_astral_siren_leviathan",
            "mount_capy_serafim",
            "mount_celestial_quadwing_dragon",
            "mount_chitin_stalker",
            "mount_chrono_prism_steed",
            "mount_cosmic_macaw",
            "mount_crimson_void_drake",
            "mount_crystal_rhino",
            "mount_eclipse_strider",
            "mount_glacial_aegis_bear",
            "mount_mycelium_stag",
            "mount_nebula_pegasus",
            "mount_obsidian_arachnid",
            "mount_seraphic_sixwing_griffin",
            "mount_solar_comet_steed",
            "mount_spectral_aurora_steed"
        };

        private static readonly string[] LegacyRecipeMountIds =
        {
            "mount_anu_draco_seraph",
            "mount_anu_khor_lupine",
            "mount_astral_siren_leviathan",
            "mount_capy_serafim",
            "mount_chrono_prism_steed",
            "mount_cosmic_macaw",
            "mount_eclipse_strider",
            "mount_mycelium_stag",
            "mount_nebula_pegasus",
            "mount_solar_comet_steed",
            "mount_spectral_aurora_steed"
        };

        private static readonly string[] RequiredClips = { "Idle", "Run", "Fly" };

        private static readonly string[] DracoSeraphThirtySixBones =
        {
            "Root",
            "Spine_Rear", "Spine_Mid", "Chest",
            "Neck_1", "Neck_2",
            "Head",
            "Tail_1", "Tail_2", "Tail_3", "Tail_4", "Tail_5",
            "Leg_FL_1", "Leg_FL_2", "Leg_FL_3", "Leg_FL_4",
            "Leg_FR_1", "Leg_FR_2", "Leg_FR_3", "Leg_FR_4",
            "Leg_BL_1", "Leg_BL_2", "Leg_BL_3", "Leg_BL_4",
            "Leg_BR_1", "Leg_BR_2", "Leg_BR_3", "Leg_BR_4",
            "Wing_L_1", "Wing_L_2", "Wing_L_3", "Wing_L_4",
            "Wing_R_1", "Wing_R_2", "Wing_R_3", "Wing_R_4"
        };

        private static readonly byte[] FbxBinaryHeader =
            Encoding.ASCII.GetBytes("Kaydara FBX Binary");

        private static readonly byte[] FbxModelNodeSuffix =
            { 0x00, 0x01, (byte)'M', (byte)'o', (byte)'d', (byte)'e', (byte)'l' };

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets")))
                {
                    return dir;
                }

                string directScripts = Path.Combine(dir, "Assets", "Scripts");
                DirectoryInfo parent = Directory.GetParent(dir);
                if (Directory.Exists(directScripts) && parent != null &&
                    string.Equals(Path.GetFileName(dir), "Game", StringComparison.OrdinalIgnoreCase))
                {
                    return parent.FullName;
                }

                dir = parent != null ? parent.FullName : null;
            }

            return Directory.GetCurrentDirectory();
        }

        private static string ResolveGameAssetsRoot()
        {
            return Path.Combine(ResolveRepoRoot(), "Game", "Assets");
        }

        private static bool StartsWithBytes(byte[] haystack, byte[] prefix)
        {
            if (haystack.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
            {
                if (haystack[i] != prefix[i]) return false;
            }

            return true;
        }

        private static bool ContainsBytes(byte[] haystack, byte[] needle)
        {
            if (needle.Length == 0) return true;
            int limit = haystack.Length - needle.Length;
            byte first = needle[0];
            for (int i = 0; i <= limit; i++)
            {
                if (haystack[i] != first) continue;
                bool matched = true;
                for (int j = 1; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j])
                    {
                        matched = false;
                        break;
                    }
                }

                if (matched) return true;
            }

            return false;
        }

        private static bool ContainsAscii(byte[] haystack, string token)
        {
            return ContainsBytes(haystack, Encoding.ASCII.GetBytes(token));
        }

        private static byte[] BuildFbxModelNodeToken(string boneName)
        {
            byte[] nameBytes = Encoding.ASCII.GetBytes(boneName);
            byte[] combined = new byte[nameBytes.Length + FbxModelNodeSuffix.Length];
            Buffer.BlockCopy(nameBytes, 0, combined, 0, nameBytes.Length);
            Buffer.BlockCopy(FbxModelNodeSuffix, 0, combined, nameBytes.Length, FbxModelNodeSuffix.Length);
            return combined;
        }

        private static string ExtractMethodBody(string source, string signaturePattern, string label)
        {
            Match match = Regex.Match(source, signaturePattern + @"\s*\{");
            Assert.IsTrue(match.Success, $"Could not locate method '{label}'.");

            int openBrace = match.Index + match.Length - 1;
            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                char ch = source[i];
                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBrace + 1, i - openBrace - 1);
                    }
                }
            }

            Assert.Fail($"Unbalanced braces while reading method '{label}'.");
            return string.Empty;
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
            {
                return true;
            }

            return false;
        }

        private static void AssertFilePureLfAndNoForbiddenIcons(string fullPath, string label)
        {
            Assert.IsTrue(File.Exists(fullPath), $"Missing required file: {label} ({fullPath})");

            byte[] rawBytes = File.ReadAllBytes(fullPath);
            for (int i = 0; i < rawBytes.Length; i++)
            {
                if (rawBytes[i] == (byte)'\r')
                {
                    Assert.Fail($"CR/CRLF byte detected in {label} at byte offset {i}. Expected pure LF.");
                }
            }

            string text = Encoding.UTF8.GetString(rawBytes);
            int line = 1;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\n')
                {
                    line++;
                    continue;
                }

                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : ch;

                if (IsForbiddenIconCodePoint(cp))
                {
                    Assert.Fail($"Forbidden Unicode icon/emoji glyph U+{cp:X4} found in {label}:{line}.");
                }
            }
        }

        private static float ParseInvariantFloat(string value, string label)
        {
            float parsed;
            bool ok = float.TryParse(
                value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out parsed);
            Assert.IsTrue(ok, $"Failed to parse float '{value}' for {label}.");
            return parsed;
        }

        [Test]
        public void AllElevenCreatureMountFbxsExistAndAreValidBinaryWithClips()
        {
            Assert.AreEqual(21, CreatureMountIds.Length);
            string mountsDir = Path.Combine(ResolveGameAssetsRoot(), "Resources", "Models", "Mounts");

            for (int i = 0; i < CreatureMountIds.Length; i++)
            {
                string id = CreatureMountIds[i];
                string fbxPath = Path.Combine(mountsDir, id + ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), $"Missing creature mount FBX: {fbxPath}");

                byte[] data = File.ReadAllBytes(fbxPath);
                Assert.Greater(
                    data.Length,
                    MinFbxBytes,
                    $"{id}.fbx must exceed {MinFbxBytes} bytes, got {data.Length}.");
                Assert.IsTrue(
                    StartsWithBytes(data, FbxBinaryHeader),
                    $"{id}.fbx must start with ASCII 'Kaydara FBX Binary' header.");

                string[] requiredTokens =
                {
                    "Armature",
                    "Idle",
                    "Run",
                    "Fly",
                    "Mat_" + id
                };
                for (int t = 0; t < requiredTokens.Length; t++)
                {
                    string token = requiredTokens[t];
                    Assert.IsTrue(
                        ContainsAscii(data, token),
                        $"{id}.fbx is missing required binary token '{token}'.");
                }
            }
        }

        [Test]
        public void AllElevenCreatureMountMetasPreserveLegacyRigAndMaterialBindings()
        {
            Assert.AreEqual(21, CreatureMountIds.Length);
            string mountsDir = Path.Combine(ResolveGameAssetsRoot(), "Resources", "Models", "Mounts");

            for (int i = 0; i < CreatureMountIds.Length; i++)
            {
                string id = CreatureMountIds[i];
                string metaPath = Path.Combine(mountsDir, id + ".fbx.meta");
                Assert.IsTrue(File.Exists(metaPath), $"Missing creature mount meta: {metaPath}");

                string meta = File.ReadAllText(metaPath);
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*animationType:\s*1\s*$", RegexOptions.Multiline),
                    $"{id}.fbx.meta must preserve Legacy rig (animationType: 1).");
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*importAnimation:\s*1\s*$", RegexOptions.Multiline),
                    $"{id}.fbx.meta must preserve importAnimation: 1.");
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*bakeAxisConversion:\s*0\s*$", RegexOptions.Multiline),
                    $"{id}.fbx.meta must preserve bakeAxisConversion: 0.");

                string matName = "Mat_" + id;
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*name:\s*" + Regex.Escape(matName) + @"\s*$", RegexOptions.Multiline),
                    $"{id}.fbx.meta must preserve material binding '{matName}'.");

                for (int c = 0; c < RequiredClips.Length; c++)
                {
                    string clip = RequiredClips[c];
                    Assert.IsTrue(
                        Regex.IsMatch(meta, @"^\s*name:\s*" + Regex.Escape(clip) + @"\s*$", RegexOptions.Multiline),
                        $"{id}.fbx.meta must preserve clip '{clip}'.");
                }
            }
        }

        [Test]
        public void AureaNexoHoverOrbitVehiclesUseCalmGlideAmplitude()
        {
            string sourcePath = Path.Combine(
                ResolveGameAssetsRoot(),
                "Scripts",
                "Presentation",
                "AureaNexo",
                "AureaNexoAssetSlotLoader.cs");
            Assert.IsTrue(File.Exists(sourcePath), $"Missing file: {sourcePath}");

            string source = File.ReadAllText(sourcePath);
            Match blockMatch = Regex.Match(
                source,
                @"case\s+AureaNexoAmbientMotionKind\.HoverOrbitVehicle\s*:(?<body>.*?)break\s*;",
                RegexOptions.Singleline);
            Assert.IsTrue(
                blockMatch.Success,
                "Could not locate HoverOrbitVehicle switch case in AureaNexoAssetSlotLoader.cs.");

            string body = blockMatch.Groups["body"].Value;

            Match bobMatch = Regex.Match(
                body,
                @"bobY\s*=\s*Mathf\.Sin\s*\([^;]*?\)\s*\*\s*(?<amp>\d+(?:\.\d+)?)f\s*;");
            Assert.IsTrue(
                bobMatch.Success,
                "Could not parse bobY amplitude in HoverOrbitVehicle case.");

            float bobAmp = ParseInvariantFloat(bobMatch.Groups["amp"].Value, "HoverOrbitVehicle.bobY");
            Assert.Greater(bobAmp, 0f, "HoverOrbitVehicle bobY amplitude must be positive.");
            Assert.LessOrEqual(
                bobAmp,
                MaxAureaBobAmplitude,
                $"HoverOrbitVehicle bobY amplitude ({bobAmp}f) must be <= {MaxAureaBobAmplitude}f.");

            Match rollMatch = Regex.Match(
                body,
                @"rollDeg\s*=\s*-?\s*dir\s*\*\s*(?<roll>\d+(?:\.\d+)?)f\s*;");
            Assert.IsTrue(
                rollMatch.Success,
                "Could not parse rollDeg magnitude in HoverOrbitVehicle case.");

            float rollAmp = ParseInvariantFloat(rollMatch.Groups["roll"].Value, "HoverOrbitVehicle.rollDeg");
            Assert.Greater(rollAmp, 0f, "HoverOrbitVehicle rollDeg magnitude must be positive.");
            Assert.LessOrEqual(
                rollAmp,
                MaxAureaRollDeg,
                $"HoverOrbitVehicle rollDeg ({rollAmp}f) must be <= {MaxAureaRollDeg}f.");
        }

        [Test]
        public void MothershipHoverDroneUsesCalmGlideWithoutAbsSinBounce()
        {
            string sourcePath = Path.Combine(
                ResolveGameAssetsRoot(),
                "Scripts",
                "Presentation",
                "MothershipLandingAndGravityCollectorController.cs");
            Assert.IsTrue(File.Exists(sourcePath), $"Missing file: {sourcePath}");

            string source = File.ReadAllText(sourcePath);

            Assert.IsTrue(
                Regex.IsMatch(
                    source,
                    @"collector_concept_02_hover_drone""[\s\S]{0,400}?isHover\s*=\s*true\s*;"),
                "collector_concept_02_hover_drone must remain wired to isHover = true.");
            Assert.IsTrue(
                Regex.IsMatch(source, @"IsHoverDrone\s*=\s*isHoverDrone\s*,"),
                "Spawned collector must pass isHoverDrone into IsHoverDrone.");

            Match verticalMatch = Regex.Match(
                source,
                @"if\s*\(\s*c\.IsHoverDrone\s*\)\s*\{\s*pos\.y\s*\+=\s*(?<base>\d+(?:\.\d+)?)f\s*\+\s*Mathf\.Sin\s*\([^;]*?\)\s*\*\s*(?<amp>\d+(?:\.\d+)?)f\s*;\s*\}");
            Assert.IsTrue(
                verticalMatch.Success,
                "Could not parse hover drone vertical glide formula in MothershipLandingAndGravityCollectorController.cs.");
            Assert.IsFalse(
                Regex.IsMatch(verticalMatch.Value, @"Mathf\.Abs\s*\(\s*Mathf\.Sin\s*\("),
                "Hover drone vertical glide must not use Mathf.Abs(Mathf.Sin(...)) bounce.");

            float hoverAmp = ParseInvariantFloat(verticalMatch.Groups["amp"].Value, "HoverDrone.verticalAmp");
            Assert.Greater(hoverAmp, 0f, "Hover drone vertical glide amplitude must be positive.");
            Assert.LessOrEqual(
                hoverAmp,
                MaxMothershipHoverAmplitude,
                $"Hover drone vertical glide amplitude ({hoverAmp}f) must be <= {MaxMothershipHoverAmplitude}f.");

            Match chassisMatch = Regex.Match(
                source,
                @"if\s*\(\s*c\.IsHoverDrone\s*\)\s*\{(?<body>[^{}]*targetSuspensionY[^{}]*)\}");
            Assert.IsTrue(
                chassisMatch.Success,
                "Could not locate HoverDrone chassis damping branch in MothershipLandingAndGravityCollectorController.cs.");

            string chassisBody = chassisMatch.Groups["body"].Value;
            Assert.IsFalse(
                Regex.IsMatch(chassisBody, @"Mathf\.Abs\s*\(\s*Mathf\.Sin\s*\("),
                "Hover drone chassis branch must not use Mathf.Abs(Mathf.Sin(...)) bounce.");

            Assert.IsTrue(
                Regex.IsMatch(
                    chassisBody,
                    @"chassisBlend\s*=\s*1f\s*-\s*Mathf\.Exp\s*\(\s*-\s*\d+(?:\.\d+)?f\s*\*\s*dt\s*\)\s*;"),
                "Hover drone chassis branch must use exponential damping blend.");

            Match suspMatch = Regex.Match(
                chassisBody,
                @"targetSuspensionY\s*=\s*[^;]*\?\s*-(?<susp>\d+(?:\.\d+)?)f\s*:\s*0f\s*;");
            Assert.IsTrue(suspMatch.Success, "Could not parse hover drone targetSuspensionY offset.");
            float suspDrop = ParseInvariantFloat(suspMatch.Groups["susp"].Value, "HoverDrone.targetSuspensionY");
            Assert.LessOrEqual(
                suspDrop,
                MaxMothershipSuspensionDrop,
                $"Hover drone extraction suspension drop ({suspDrop}f) must be <= {MaxMothershipSuspensionDrop}f.");

            Match pitchMatch = Regex.Match(
                chassisBody,
                @"targetPitchDeg\s*=\s*isMoving\s*\?\s*(?<movePitch>\d+(?:\.\d+)?)f\s*:\s*\([^;]*\?\s*(?<extractPitch>\d+(?:\.\d+)?)f\s*:\s*0f\)\s*;");
            Assert.IsTrue(pitchMatch.Success, "Could not parse hover drone targetPitchDeg values.");
            float movePitch = ParseInvariantFloat(pitchMatch.Groups["movePitch"].Value, "HoverDrone.movePitch");
            float extractPitch = ParseInvariantFloat(pitchMatch.Groups["extractPitch"].Value, "HoverDrone.extractPitch");
            Assert.LessOrEqual(
                movePitch,
                MaxMothershipPitchDeg,
                $"Hover drone moving pitch ({movePitch}f) must be <= {MaxMothershipPitchDeg}f.");
            Assert.LessOrEqual(
                extractPitch,
                MaxMothershipPitchDeg,
                $"Hover drone extraction pitch ({extractPitch}f) must be <= {MaxMothershipPitchDeg}f.");

            Match rollMatch = Regex.Match(
                chassisBody,
                @"targetRollDeg\s*=[^;]*Mathf\.Sin\s*\([^;]*?\)\s*\*\s*(?<roll>\d+(?:\.\d+)?)f[^;]*;");
            Assert.IsTrue(rollMatch.Success, "Could not parse hover drone targetRollDeg amplitude.");
            float rollDeg = ParseInvariantFloat(rollMatch.Groups["roll"].Value, "HoverDrone.rollDeg");
            Assert.Greater(rollDeg, 0f, "Hover drone roll amplitude must be positive.");
            Assert.LessOrEqual(
                rollDeg,
                MaxMothershipRollDeg,
                $"Hover drone roll amplitude ({rollDeg}f) must be <= {MaxMothershipRollDeg}f.");
        }

        [Test]
        public void DracoSeraphFbxContainsThirtySixBoneHierarchyTokens()
        {
            Assert.AreEqual(36, DracoSeraphThirtySixBones.Length);
            string fbxPath = Path.Combine(
                ResolveGameAssetsRoot(),
                "Resources",
                "Models",
                "Mounts",
                "mount_anu_draco_seraph.fbx");
            Assert.IsTrue(File.Exists(fbxPath), $"Missing Draco Seraph FBX: {fbxPath}");

            byte[] data = File.ReadAllBytes(fbxPath);
            Assert.Greater(
                data.Length,
                MinFbxBytes,
                $"mount_anu_draco_seraph.fbx must exceed {MinFbxBytes} bytes, got {data.Length}.");
            Assert.IsTrue(
                StartsWithBytes(data, FbxBinaryHeader),
                "mount_anu_draco_seraph.fbx must start with ASCII 'Kaydara FBX Binary' header.");

            for (int i = 0; i < DracoSeraphThirtySixBones.Length; i++)
            {
                string boneName = DracoSeraphThirtySixBones[i];
                byte[] token = BuildFbxModelNodeToken(boneName);
                Assert.IsTrue(
                    ContainsBytes(data, token),
                    $"mount_anu_draco_seraph.fbx is missing FBX Model bone token '{boneName}'.");
            }
        }

        [Test]
        public void MountRuntimeScriptsFixInactiveCrossFadeStackedBounceAndWingtipBones()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string showcasePath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "MountShowcase3DStage.cs");
            Assert.IsTrue(File.Exists(showcasePath), $"Missing file: {showcasePath}");
            string showcase = File.ReadAllText(showcasePath);

            string[] showcaseTokens =
            {
                "_legacyClipNeedsReplay",
                "AlwaysAnimate",
                "AdvanceLegacyAnimationIfPaused"
            };
            for (int i = 0; i < showcaseTokens.Length; i++)
            {
                string token = showcaseTokens[i];
                Assert.IsTrue(
                    showcase.Contains(token),
                    $"MountShowcase3DStage.cs is missing required token '{token}'.");
            }

            string setStageVisibleBody = ExtractMethodBody(
                showcase,
                @"public\s+void\s+SetStageVisible\s*\(\s*bool\s+visible\s*\)",
                "MountShowcase3DStage.SetStageVisible");
            Assert.IsTrue(
                Regex.IsMatch(
                    setStageVisibleBody,
                    @"if\s*\(\s*_stageVisible[\s\S]*?_stageRoot\.activeSelf[\s\S]*?_stageCam\.enabled[\s\S]*?!\s*_legacyClipNeedsReplay\s*\)\s*\{\s*return\s*;\s*\}"),
                "MountShowcase3DStage.SetStageVisible double-render guard must check !_legacyClipNeedsReplay.");

            string rigPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Mounts", "HeroMountRigController.cs");
            Assert.IsTrue(File.Exists(rigPath), $"Missing file: {rigPath}");
            string rig = File.ReadAllText(rigPath);

            string[] rigTokens =
            {
                "HasBakedCreatureAnimation",
                "BakedCreatureFlightBobAmplitude",
                "AlwaysAnimate",
                "StepSmoothedYawRate"
            };
            for (int i = 0; i < rigTokens.Length; i++)
            {
                string token = rigTokens[i];
                Assert.IsTrue(
                    rig.Contains(token),
                    $"HeroMountRigController.cs is missing required token '{token}'.");
            }

            string vfxPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Mounts", "MountVfxController.cs");
            Assert.IsTrue(File.Exists(vfxPath), $"Missing file: {vfxPath}");
            string vfx = File.ReadAllText(vfxPath);

            string[] vfxTokens =
            {
                "_hasBakedSkeletalAnim",
                "Wing_L_4",
                "Wing_R_4",
                "_wingTipBoneL",
                "_wingTipBoneR"
            };
            for (int i = 0; i < vfxTokens.Length; i++)
            {
                string token = vfxTokens[i];
                Assert.IsTrue(
                    vfx.Contains(token),
                    $"MountVfxController.cs is missing required token '{token}'.");
            }

            string clearBody = ExtractMethodBody(
                vfx,
                @"public\s+void\s+Clear\s*\(\s*\)",
                "MountVfxController.Clear");
            Assert.IsTrue(
                Regex.IsMatch(clearBody, @"_showcaseWindSimulated\s*=\s*false\s*;"),
                "MountVfxController.Clear() must reset _showcaseWindSimulated = false.");
        }

        [Test]
        public void TouchedFilesAndRecipesUsePureLfAndNoForbiddenIcons()
        {
            string repoRoot = ResolveRepoRoot();
            string assetsRoot = Path.Combine(repoRoot, "Game", "Assets");
            string blenderScripts = Path.Combine(repoRoot, "BlenderSource", "Scripts");

            string[] staticTargets =
            {
                Path.Combine(assetsRoot, "Scripts", "Presentation", "AureaNexo", "AureaNexoAssetSlotLoader.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "MothershipLandingAndGravityCollectorController.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "MountShowcase3DStage.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Mounts", "HeroMountRigController.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Mounts", "MountVfxController.cs"),
                Path.Combine(assetsRoot, "Tests", "EditMode", "MountAnatomyAndSmoothGlideTests.cs"),
                Path.Combine(blenderScripts, "re_rig_mounts_anatomical_aaa.py"),
                Path.Combine(blenderScripts, "mount_anat_common.py"),
                Path.Combine(blenderScripts, "build_new_10_mounts_aaa.py")
            };

            for (int i = 0; i < staticTargets.Length; i++)
            {
                string fullPath = staticTargets[i];
                AssertFilePureLfAndNoForbiddenIcons(fullPath, Path.GetFileName(fullPath));
            }

            string recipesDir = Path.Combine(blenderScripts, "mount_recipes");
            for (int i = 0; i < LegacyRecipeMountIds.Length; i++)
            {
                string fileName = LegacyRecipeMountIds[i] + ".py";
                string recipePath = Path.Combine(recipesDir, fileName);
                AssertFilePureLfAndNoForbiddenIcons(recipePath, "mount_recipes/" + fileName);
            }
        }
    }
}
