using NUnit.Framework;
using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Tests.EditMode
{
    public class LeapOfFaithRulesTests
    {
        [Test]
        public void DefaultValeriusLeap_StartsOnPlateauAndLandsOnOpenValley()
        {
            var cfg = LeapOfFaithRules.CreateDefaultValeriusWestEdge(groundLandingY: 0.90f);
            Assert.Greater(cfg.StartY, cfg.EndY + 4.5f, "Drop must be dramatic (~5.4m vertical)");
            Assert.Greater(cfg.StartX - cfg.EndX, 6.0f, "Horizontal jump must clear the steep cliff slope");
            Assert.Greater(cfg.TotalDurationSeconds, 1.8f);
        }

        [Test]
        public void CanShowPrompt_OnlyTriggersOnPlateauEdgeNotFromValleyBelow()
        {
            Assert.IsTrue(LeapOfFaithRules.CanShowPrompt(
                heroX: 208.5f, heroY: 6.30f, heroZ: 54.4f,
                perchX: LeapOfFaithRules.DefaultPerchX,
                perchY: LeapOfFaithRules.DefaultPerchY,
                perchZ: LeapOfFaithRules.DefaultPerchZ));

            Assert.IsFalse(LeapOfFaithRules.CanShowPrompt(
                heroX: 208.0f, heroY: 0.90f, heroZ: 54.4f,
                perchX: LeapOfFaithRules.DefaultPerchX,
                perchY: LeapOfFaithRules.DefaultPerchY,
                perchZ: LeapOfFaithRules.DefaultPerchZ),
                "Prompt must never show from the valley floor below the cliff!");

            Assert.IsFalse(LeapOfFaithRules.CanShowPrompt(
                heroX: 212.8f, heroY: 6.30f, heroZ: 52.8f,
                perchX: LeapOfFaithRules.DefaultPerchX,
                perchY: LeapOfFaithRules.DefaultPerchY,
                perchZ: LeapOfFaithRules.DefaultPerchZ),
                "Valerius Korr standing position must stay clear of the leap perch prompt radius!");
        }

        [Test]
        public void Trajectory_IsFinite_ReachesApex_AndLandsExactAtEnd()
        {
            var cfg = LeapOfFaithRules.CreateDefaultValeriusWestEdge(groundLandingY: 0.90f);
            LeapOfFaithRules.EvaluatePosition(cfg, 0f, out float sx, out float sy, out float sz);
            Assert.AreEqual(cfg.StartX, sx, 0.001f);
            Assert.AreEqual(cfg.StartY, sy, 0.001f);
            Assert.AreEqual(cfg.StartZ, sz, 0.001f);

            float maxY = sy;
            float prevX = sx;
            for (int i = 0; i <= 100; i++)
            {
                float u = i / 100f;
                LeapOfFaithRules.EvaluatePosition(cfg, u, out float x, out float y, out float z);
                Assert.IsFalse(float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z));
                Assert.IsFalse(float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z));
                Assert.LessOrEqual(x, prevX + 0.001f, "Westward jump must progress smoothly west without backtracking");
                Assert.GreaterOrEqual(y, cfg.EndY - 0.001f, "Hero must never dip below the landing floor");
                if (y > maxY) maxY = y;
                prevX = x;

                float ts = LeapOfFaithRules.EvaluateTimeScale(u);
                Assert.That(ts, Is.InRange(0.55f, 1.01f));
                float fov = LeapOfFaithRules.EvaluateFovDelta(u);
                Assert.That(fov, Is.InRange(-0.01f, 15.0f));
                LeapOfFaithRules.EvaluateCameraPose(cfg, u, x, y, z, out float cx, out float cy, out float cz, out float lx, out float ly, out float lz);
                Assert.IsFalse(float.IsNaN(cx) || float.IsNaN(cy) || float.IsNaN(cz) || float.IsNaN(lx) || float.IsNaN(ly) || float.IsNaN(lz));
                Assert.GreaterOrEqual(cy, cfg.EndY + 0.8f, "Camera must stay safely above ground");
            }

            Assert.GreaterOrEqual(maxY, cfg.StartY + cfg.ApexHeightAboveStart - 0.05f, "Must reach heroic soaring apex");

            LeapOfFaithRules.EvaluatePosition(cfg, 1f, out float ex, out float ey, out float ez);
            Assert.AreEqual(cfg.EndX, ex, 0.001f);
            Assert.AreEqual(cfg.EndY, ey, 0.001f);
            Assert.AreEqual(cfg.EndZ, ez, 0.001f);
            Assert.AreEqual(1.0f, LeapOfFaithRules.EvaluateTimeScale(0f), 0.001f);
            Assert.AreEqual(1.0f, LeapOfFaithRules.EvaluateTimeScale(1f), 0.001f);
            Assert.AreEqual(0.0f, LeapOfFaithRules.EvaluateFovDelta(1f), 0.001f);
        }

        [Test]
        public void CameraShake_ZeroBeforeTouchdown_PositiveRightAfter_ZeroAtEnd()
        {
            Assert.AreEqual(0f, LeapOfFaithRules.EvaluateCameraShake(0.4f), 0.0001f);
            Assert.Greater(LeapOfFaithRules.EvaluateCameraShake(0.73f), 0.1f);
            Assert.AreEqual(0f, LeapOfFaithRules.EvaluateCameraShake(1.0f), 0.0001f);
        }

        [Test]
        public void LeapOfFaithController_ParticleMaterials_EnableUrpTransparencyKeywords()
        {
            string[] candidates =
            {
                System.IO.Path.Combine("Game", "Assets", "Scripts", "Presentation", "LeapOfFaithController.cs"),
                System.IO.Path.Combine("Assets", "Scripts", "Presentation", "LeapOfFaithController.cs"),
            };
            string path = null;
            foreach (string c in candidates)
            {
                if (System.IO.File.Exists(c)) { path = c; break; }
            }
            Assert.IsNotNull(path, "LeapOfFaithController.cs not found.");
            string src = System.IO.File.ReadAllText(path);
            StringAssert.Contains("_SURFACE_TYPE_TRANSPARENT", src, "URP Particles/Unlit requires _SURFACE_TYPE_TRANSPARENT or quads render as opaque yellow squares.");
            StringAssert.Contains("DisableKeyword(\"_ALPHATEST_ON\")", src);
            StringAssert.Contains("SetOverrideTag(\"RenderType\", \"Transparent\")", src);
            StringAssert.Contains("VFX/SkillVfxAdditive", src, "Must prefer in-build SkillVfxAdditive template shader to prevent variant stripping.");
            StringAssert.DoesNotContain("Mathf.SmoothStep(", src, "Use GLSL-style SmoothRange(edge0, edge1, x), not Mathf.SmoothStep(from, to, t).");
        }
    }
}
