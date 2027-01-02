using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero engine, backend, or TestContext dependencies
    /// so the pure-Core EditMode runner compiles and executes every test directly) guarding:
    /// 1) SmartCameraOccluderMath sightline hit rejection near/behind the hero and zero-distance overlaps.
    /// 2) SmartCameraOccluderMath AABB occlusion checks for props behind, beside, wrapping, or off to
    ///    the side of the hero, thick walls in front of the hero, and camera-inside-overhang cases.
    /// 3) Safe clearance scaling at close zoom and on degenerate/non-finite inputs.
    /// 4) Source guard and pure-LF hygiene for CameraCollisionRules.cs.
    /// </summary>
    [TestFixture]
    public sealed class SmartCameraOccluderProximityTests
    {
        private const float HeroAimX = 0f;
        private const float HeroAimY = 1.4f;
        private const float HeroAimZ = 0f;

        private const float CamX = 0f;
        private const float CamY = 1.4f;
        private const float CamZ = 8.0f;

        private const float DefaultCastMaxDistance = 7.35f;

        private static readonly string[] RequiredCameraCollisionTokens =
        {
            "SmartCameraOccluderMath.IsValidSightlineHit",
            "SmartCameraOccluderMath.DoesBoundsOccludeSightline",
            "SmartCameraOccluderMath.ComputeEffectiveHeroClearance",
            "MinValidHitDistanceMeters",
            "KharDunEdgeOccluderFader.IsRendererManagedByActiveFader",
            "ColliderVisualRootLink"
        };

        [Test]
        public void IsValidSightlineHit_RejectsZeroDistanceOverlapAtHeroOrigin()
        {
            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, 0f,
                    0f, DefaultCastMaxDistance),
                "Zero-distance overlap at hero origin must be rejected.");

            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, 3.0f,
                    0f, DefaultCastMaxDistance),
                "hitDistance == 0f must be rejected even when hit point lies between camera and hero.");

            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, 3.0f,
                    0.0005f, DefaultCastMaxDistance),
                "Sub-threshold hitDistance (0.0005f < MinValidHitDistanceMeters) must be rejected.");

            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, 3.0f,
                    SmartCameraOccluderMath.MinValidHitDistanceMeters, DefaultCastMaxDistance),
                "hitDistance equal to MinValidHitDistanceMeters must be rejected.");
        }

        [Test]
        public void IsValidSightlineHit_RejectsPropBehindHero()
        {
            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, -0.5f,
                    2.0f, DefaultCastMaxDistance),
                "Crystal behind the hero (forwardProj = -0.5f < 0) must be rejected.");

            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0.8f, 1.4f, -1.2f,
                    3.0f, DefaultCastMaxDistance),
                "Prop diagonally behind the hero (forwardProj < 0) must be rejected.");
        }

        [Test]
        public void IsValidSightlineHit_RejectsPropRightBesideHeroShoulder()
        {
            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0.6f, 1.4f, 0.10f,
                    2.0f, DefaultCastMaxDistance),
                "Crystal beside hero shoulder (forwardProj = 0.10f < 0.45f) must be rejected.");

            Assert.IsFalse(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    -0.5f, 1.4f, 0.30f,
                    2.0f, DefaultCastMaxDistance),
                "Crystal beside hero shoulder (forwardProj = 0.30f < 0.45f) must be rejected.");
        }

        [Test]
        public void IsValidSightlineHit_AcceptsPropStrictlyBetweenCameraAndHero()
        {
            Assert.IsTrue(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, 4.0f,
                    4.0f, DefaultCastMaxDistance),
                "Prop midway between camera and hero must be accepted.");

            Assert.IsTrue(
                SmartCameraOccluderMath.IsValidSightlineHit(
                    HeroAimX, HeroAimY, HeroAimZ,
                    CamX, CamY, CamZ,
                    0f, 1.4f, 0.60f,
                    7.0f, DefaultCastMaxDistance),
                "Prop strictly between camera and hero beyond MinForwardProjectionMeters must be accepted.");
        }

        [Test]
        public void DoesBoundsOccludeSightline_PropBehindHero_ReturnsFalse()
        {
            bool occludes = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                -2.0f, 0.0f, -4.0f,
                2.0f, 5.0f, -0.5f,
                SmartCameraOccluderMath.BoundsPadMeters,
                HeroAimX, HeroAimY, HeroAimZ,
                CamX, CamY, CamZ);

            Assert.IsFalse(occludes,
                "Large crystal AABB strictly behind the hero must not occlude the sightline.");
        }

        [Test]
        public void DoesBoundsOccludeSightline_PropBesideHeroWhoseAabbWrapsHeroAim_ReturnsFalse()
        {
            // Unpadded X starts at 0.1m; after BoundsPadMeters (0.24m), minX = -0.14m wraps heroAim.x = 0.
            // Expanded maxZ = 0.35 + 0.24 = 0.59m, strictly below HeroClearanceMeters (0.65m).
            bool occludes = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                0.1f, 0.0f, -1.5f,
                3.5f, 5.0f, 0.35f,
                SmartCameraOccluderMath.BoundsPadMeters,
                HeroAimX, HeroAimY, HeroAimZ,
                CamX, CamY, CamZ);

            Assert.IsFalse(occludes,
                "Wide crystal AABB beside hero wrapping heroAim only within HeroClearanceMeters must not occlude.");
        }

        [Test]
        public void DoesBoundsOccludeSightline_ThickWallInFrontOfHero_ReturnsTrue()
        {
            // Wall spans z = 0.4m..2.0m in front of hero (so heroGuard at z = 0.65m lies inside the wall).
            bool occludes = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                -4.0f, 0.0f, 0.4f,
                4.0f, 5.0f, 2.0f,
                SmartCameraOccluderMath.BoundsPadMeters,
                HeroAimX, HeroAimY, HeroAimZ,
                CamX, CamY, CamZ);

            Assert.IsTrue(occludes,
                "Thick wall spanning 0.4m..2.0m in front of hero must occlude the sightline.");
        }

        [Test]
        public void DoesBoundsOccludeSightline_CameraInsideCliffOverhang_ReturnsTrue()
        {
            // Camera at z = 8.0m is outside unpadded minZ = 8.15m but inside expanded minZ = 7.91m.
            bool insideExpanded = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                -3.0f, 0.0f, 8.15f,
                3.0f, 6.0f, 12.0f,
                SmartCameraOccluderMath.BoundsPadMeters,
                HeroAimX, HeroAimY, HeroAimZ,
                CamX, CamY, CamZ);

            Assert.IsTrue(insideExpanded,
                "Camera inside the expanded cliff overhang AABB must return true.");

            bool insideCore = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                -3.0f, 0.0f, 7.0f,
                3.0f, 6.0f, 11.0f,
                SmartCameraOccluderMath.BoundsPadMeters,
                HeroAimX, HeroAimY, HeroAimZ,
                CamX, CamY, CamZ);

            Assert.IsTrue(insideCore,
                "Camera strictly inside cliff overhang AABB must return true.");
        }

        [Test]
        public void DoesBoundsOccludeSightline_PropOffToSide_ReturnsFalse()
        {
            // Tall crystal centered at x = 2.5m (spanning 2.0m..3.0m), well off the x = 0 sightline.
            bool occludes = SmartCameraOccluderMath.DoesBoundsOccludeSightline(
                2.0f, 0.0f, 3.0f,
                3.0f, 8.0f, 5.0f,
                SmartCameraOccluderMath.BoundsPadMeters,
                HeroAimX, HeroAimY, HeroAimZ,
                CamX, CamY, CamZ);

            Assert.IsFalse(occludes,
                "Tall crystal 2.5m to the side of the sightline must not occlude.");
        }

        [Test]
        public void ComputeEffectiveHeroClearance_ScalesSafelyAtCloseZoom()
        {
            Assert.AreEqual(0.65, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(8.0f), 1e-5,
                "8m camera distance must clamp clearance to HeroClearanceMeters (0.65f).");
            Assert.AreEqual(0.45, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(1.0f), 1e-5,
                "1.0m camera distance must scale clearance to 0.45f.");
            Assert.AreEqual(0.0, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(0f), 1e-6,
                "0m camera distance must return 0f.");
            Assert.AreEqual(0.0, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(-2.0f), 1e-6,
                "Negative camera distance must return 0f.");
            Assert.AreEqual(0.0, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(float.NaN), 1e-6,
                "NaN camera distance must return 0f.");
            Assert.AreEqual(0.0, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(float.PositiveInfinity), 1e-6,
                "PositiveInfinity camera distance must return 0f.");
            Assert.AreEqual(0.0, SmartCameraOccluderMath.ComputeEffectiveHeroClearance(float.NegativeInfinity), 1e-6,
                "NegativeInfinity camera distance must return 0f.");
        }

        [Test]
        public void SourceGuard_CameraCollisionRules_UsesCameraToHeroCastAndSmartCameraOccluderMath()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string relativePath = "Scripts/Presentation/CameraCollisionRules.cs";
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));

            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + fullPath);
            AssertPureLfAndTrailingNewline(fullPath, relativePath);

            string source = File.ReadAllText(fullPath);
            for (int i = 0; i < RequiredCameraCollisionTokens.Length; i++)
            {
                string token = RequiredCameraCollisionTokens[i];
                Assert.IsTrue(source.Contains(token),
                    relativePath + " must contain token: " + token);
            }

            Assert.IsFalse(source.Contains("requireBoundsHit: false"),
                relativePath + " must NOT contain 'requireBoundsHit: false'.");
        }

        private static void AssertPureLfAndTrailingNewline(string fullPath, string label)
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            int crCount = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == (byte)'\r')
                {
                    crCount++;
                }
            }

            Assert.AreEqual(0, crCount, label + " must use pure LF (found " + crCount + " CR bytes).");
            Assert.IsTrue(bytes.Length > 0 && bytes[bytes.Length - 1] == (byte)'\n',
                label + " must end with a trailing LF newline.");
        }

        private static string ResolveGameAssetsRoot()
        {
            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    {
                        return direct;
                    }

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd or base directory.");
            return string.Empty;
        }
    }
}
