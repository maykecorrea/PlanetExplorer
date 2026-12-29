using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests and static/asset guardrails for the Space Combat wing dock
    /// amethyst crystal light VFX and octagonal weapon overload VFX.
    /// Zero Unity runtime references so run_core_editmode.py executes 100% of this file directly.
    /// </summary>
    public sealed class SpaceDockOverloadAndCrystalVfxTests
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private sealed class VfxAssetSpec
        {
            public readonly string FileName;
            public readonly int ExpectedWidth;
            public readonly int ExpectedHeight;
            public readonly bool ExpectHollowCenter;

            public VfxAssetSpec(string fileName, int expectedWidth, int expectedHeight, bool expectHollowCenter)
            {
                FileName = fileName;
                ExpectedWidth = expectedWidth;
                ExpectedHeight = expectedHeight;
                ExpectHollowCenter = expectHollowCenter;
            }
        }

        private static readonly VfxAssetSpec[] ExpectedVfxAssets =
        {
            new VfxAssetSpec("fx_dock_crystal_aura_amethyst.png", 512, 512, false),
            new VfxAssetSpec("fx_dock_crystal_aura_overload.png", 512, 512, false),
            new VfxAssetSpec("fx_dock_crystal_flare_diamond.png", 256, 256, false),
            new VfxAssetSpec("fx_slot_overload_oct_glow.png", 512, 512, true),
            new VfxAssetSpec("fx_slot_overload_plasma.png", 256, 256, false)
        };

        private static readonly string[] ExpectedVfxResourceNames =
        {
            "fx_dock_crystal_aura_amethyst",
            "fx_dock_crystal_aura_overload",
            "fx_dock_crystal_flare_diamond",
            "fx_slot_overload_oct_glow",
            "fx_slot_overload_plasma"
        };

        private static readonly Regex ArcCallRegex = new Regex(@"(?:\.\s*|\b)Arc\s*\(", RegexOptions.Compiled);
        private static readonly Regex ForbiddenUguiRegex = new Regex(@"\bUnity" + @"Engine\.UI\.", RegexOptions.Compiled);
        private static readonly Regex GuidLineRegex = new Regex(@"(?m)^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Compiled);
        private static readonly Regex AlphaIsTransparencyRegex = new Regex(@"(?m)^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Compiled);
        private static readonly Regex EnableMipMapZeroRegex = new Regex(@"(?m)^\s*enableMipMap:\s*0\s*$", RegexOptions.Compiled);
        private static readonly Regex TextureTypeZeroRegex = new Regex(@"(?m)^\s*textureType:\s*0\s*$", RegexOptions.Compiled);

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

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static void AssertFinite(float v, string name)
        {
            Assert.IsTrue(IsFinite(v), $"Expected finite float for {name}, got {v}.");
        }

        private static void AssertUnitRange(float v, string name)
        {
            AssertFinite(v, name);
            Assert.GreaterOrEqual(v, 0f, $"{name} must be >= 0.");
            Assert.LessOrEqual(v, 1f, $"{name} must be <= 1.");
        }

        private static void AssertCrystalStateFiniteAndClamped(SpaceDockOverloadVfxRules.CrystalLightVfxState s, string ctx)
        {
            AssertUnitRange(s.Breathing01, ctx + ".Breathing01");
            AssertUnitRange(s.AmethystAuraAlpha, ctx + ".AmethystAuraAlpha");
            AssertFinite(s.AmethystAuraScale, ctx + ".AmethystAuraScale");
            AssertUnitRange(s.OverloadAuraAlpha, ctx + ".OverloadAuraAlpha");
            AssertFinite(s.OverloadAuraScale, ctx + ".OverloadAuraScale");
            AssertUnitRange(s.FlareAlpha, ctx + ".FlareAlpha");
            AssertFinite(s.FlareScale, ctx + ".FlareScale");
            AssertFinite(s.FlareRotationDeg, ctx + ".FlareRotationDeg");
            AssertUnitRange(s.SheathPulse01, ctx + ".SheathPulse01");
            AssertUnitRange(s.SpecularSweep01, ctx + ".SpecularSweep01");
            AssertUnitRange(s.OverloadBlend01, ctx + ".OverloadBlend01");
            AssertUnitRange(s.ActivityBoost01, ctx + ".ActivityBoost01");
            Assert.Greater(s.AmethystAuraScale, 0f, ctx + ".AmethystAuraScale must be positive.");
            Assert.Greater(s.OverloadAuraScale, 0f, ctx + ".OverloadAuraScale must be positive.");
            Assert.Greater(s.FlareScale, 0f, ctx + ".FlareScale must be positive.");
        }

        private static void AssertSlotStateFiniteAndClamped(SpaceDockOverloadVfxRules.SlotOverloadVfxState s, string ctx)
        {
            AssertUnitRange(s.Charge01, ctx + ".Charge01");
            AssertUnitRange(s.Remaining01, ctx + ".Remaining01");
            AssertUnitRange(s.OverloadPulse01, ctx + ".OverloadPulse01");
            AssertUnitRange(s.CoronaAlpha, ctx + ".CoronaAlpha");
            AssertFinite(s.CoronaScale, ctx + ".CoronaScale");
            AssertUnitRange(s.PlasmaAlpha, ctx + ".PlasmaAlpha");
            AssertFinite(s.PlasmaRotationDeg, ctx + ".PlasmaRotationDeg");
            AssertUnitRange(s.ShroudAlpha, ctx + ".ShroudAlpha");
            AssertUnitRange(s.ArcIntensity01, ctx + ".ArcIntensity01");
            AssertUnitRange(s.CoolReadyFlash01, ctx + ".CoolReadyFlash01");
            AssertUnitRange(s.RimR, ctx + ".RimR");
            AssertUnitRange(s.RimG, ctx + ".RimG");
            AssertUnitRange(s.RimB, ctx + ".RimB");
            AssertUnitRange(s.RimA, ctx + ".RimA");
            AssertUnitRange(s.PctTextR, ctx + ".PctTextR");
            AssertUnitRange(s.PctTextG, ctx + ".PctTextG");
            AssertUnitRange(s.PctTextB, ctx + ".PctTextB");
            Assert.Greater(s.CoronaScale, 0f, ctx + ".CoronaScale must be positive.");
        }

        [Test]
        public void CrystalLightState_IdleBreathing_ActivityBoost_AndOverloadCrossfade()
        {
            Assert.AreEqual(546f, SpaceDockOverloadVfxRules.WingDockRefWidth, 0.01f);
            Assert.AreEqual(316f, SpaceDockOverloadVfxRules.WingDockRefHeight, 0.01f);
            Assert.Greater(SpaceDockOverloadVfxRules.CrystalCenterNormX, 0.05f);
            Assert.Less(SpaceDockOverloadVfxRules.CrystalCenterNormX, 0.12f);
            Assert.Greater(SpaceDockOverloadVfxRules.CrystalCenterNormY, 0.45f);
            Assert.Less(SpaceDockOverloadVfxRules.CrystalCenterNormY, 0.62f);

            float minIdleAura = 1f;
            float maxIdleAura = 0f;
            float minIdleFlare = 1f;
            float maxIdleFlare = 0f;

            for (int frame = 0; frame < 600; frame++)
            {
                float t = frame * (1f / 60f);
                var idle = SpaceDockOverloadVfxRules.EvaluateCrystalLightState(t, false, false, false, 0f);
                AssertCrystalStateFiniteAndClamped(idle, $"idle@{frame}");

                minIdleAura = Math.Min(minIdleAura, idle.AmethystAuraAlpha);
                maxIdleAura = Math.Max(maxIdleAura, idle.AmethystAuraAlpha);
                minIdleFlare = Math.Min(minIdleFlare, idle.FlareAlpha);
                maxIdleFlare = Math.Max(maxIdleFlare, idle.FlareAlpha);

                Assert.LessOrEqual(idle.OverloadAuraAlpha, 0.05f, $"Idle overload aura should stay suppressed at frame {frame}.");
                Assert.LessOrEqual(idle.OverloadBlend01, 0.05f, $"Idle overload blend should stay suppressed at frame {frame}.");
                Assert.LessOrEqual(idle.ActivityBoost01, 0.05f, $"Idle activity boost should stay zero at frame {frame}.");

                bool simFiring = (frame % 3 != 1);
                bool simWarp = (frame % 3 != 0);
                var boosted = SpaceDockOverloadVfxRules.EvaluateCrystalLightState(t, false, simFiring, simWarp, 0f);
                AssertCrystalStateFiniteAndClamped(boosted, $"boosted@{frame}");
                Assert.Greater(boosted.ActivityBoost01, 0.05f, $"Activity boost expected when firing/warp at frame {frame}.");
                Assert.GreaterOrEqual(boosted.AmethystAuraAlpha + 0.0001f, idle.AmethystAuraAlpha);

                var overload = SpaceDockOverloadVfxRules.EvaluateCrystalLightState(t, true, false, false, 0.85f);
                AssertCrystalStateFiniteAndClamped(overload, $"overload@{frame}");
                Assert.Greater(overload.OverloadAuraAlpha, 0.6f, $"Overload aura alpha must exceed 0.6 at frame {frame}.");
                Assert.Greater(overload.OverloadBlend01, 0.6f, $"Overload blend must exceed 0.6 at frame {frame}.");
            }

            Assert.GreaterOrEqual(minIdleAura, 0.45f, "Idle amethyst aura dipped too dim.");
            Assert.LessOrEqual(maxIdleAura, 0.98f, "Idle amethyst aura exceeded expected bound.");
            Assert.Greater(maxIdleAura - minIdleAura, 0.05f, "Idle amethyst aura must breathe visibly over 600 frames.");
            Assert.GreaterOrEqual(minIdleFlare, 0.35f, "Idle diamond flare dipped too dim.");
            Assert.LessOrEqual(maxIdleFlare, 0.98f, "Idle diamond flare exceeded expected bound.");

            var badInputs = SpaceDockOverloadVfxRules.EvaluateCrystalLightState(float.NaN, true, true, true, -5f);
            AssertCrystalStateFiniteAndClamped(badInputs, "nan-negative");
            var infInputs = SpaceDockOverloadVfxRules.EvaluateCrystalLightState(float.PositiveInfinity, false, false, false, float.PositiveInfinity);
            AssertCrystalStateFiniteAndClamped(infInputs, "infinity");
        }

        [Test]
        public void SlotOverloadState_SweepProgress_ArcFade_AndCoolReadyFlashDecay()
        {
            const float sampleTime = 1.25f;

            var at0 = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(sampleTime, true, true, 0f, false, true, 0f, 1f / 60f);
            var at16 = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(sampleTime, true, true, 16f, false, true, 0f, 1f / 60f);
            var at50 = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(sampleTime, true, true, 50f, false, true, 0f, 1f / 60f);
            var at92 = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(sampleTime, true, true, 92f, false, true, 0f, 1f / 60f);
            var at100 = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(sampleTime, true, true, 100f, false, true, 0f, 1f / 60f);

            AssertSlotStateFiniteAndClamped(at0, "at0");
            AssertSlotStateFiniteAndClamped(at16, "at16");
            AssertSlotStateFiniteAndClamped(at50, "at50");
            AssertSlotStateFiniteAndClamped(at92, "at92");
            AssertSlotStateFiniteAndClamped(at100, "at100");

            Assert.IsTrue(at16.IsOverloaded);
            Assert.AreEqual(0.16f, at16.Charge01, 0.001f);
            Assert.AreEqual(0.84f, at16.Remaining01, 0.001f);
            Assert.AreEqual(1f, at0.Remaining01, 0.001f);
            Assert.AreEqual(0f, at100.Remaining01, 0.001f);

            Assert.Greater(at16.CoronaAlpha, 0.6f, "CoronaAlpha must be strong while overloaded.");
            Assert.Greater(at16.PlasmaAlpha, 0.35f, "PlasmaAlpha must be strong while overloaded.");
            Assert.GreaterOrEqual(at16.ShroudAlpha, 0.25f, "ShroudAlpha must shade the gem during overload.");
            Assert.LessOrEqual(at16.ShroudAlpha, 0.72f, "ShroudAlpha must not completely hide the weapon gem.");

            Assert.Greater(at0.ArcIntensity01, at50.ArcIntensity01, "Plasma arc intensity should fade as cooling progresses (0% > 50%).");
            Assert.Greater(at50.ArcIntensity01, at92.ArcIntensity01, "Plasma arc intensity should fade as cooling progresses (50% > 92%).");
            Assert.Greater(at0.ArcIntensity01, at100.ArcIntensity01, "Plasma arc intensity should fade near 100% cooled.");

            var rotA = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(0.5f, true, true, 25f, false, true, 0f, 1f / 60f);
            var rotB = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(1.1f, true, true, 25f, false, true, 0f, 1f / 60f);
            Assert.AreNotEqual(rotA.PlasmaRotationDeg, rotB.PlasmaRotationDeg, "PlasmaRotationDeg must rotate continuously while overloaded.");

            var recovered = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(2.0f, true, false, 100f, false, true, 0f, 1f / 60f);
            AssertSlotStateFiniteAndClamped(recovered, "recovered");
            Assert.IsFalse(recovered.IsOverloaded);
            Assert.AreEqual(1f, recovered.CoolReadyFlash01, 0.001f, "Transition wasOverloaded && !isOverloaded must trigger CoolReadyFlash01 = 1.");

            const float dt = 0.1f;
            float expectedAfterOne = Math.Max(0f, 1f - SpaceDockOverloadVfxRules.CoolReadyFlashDecayPerSec * dt);
            var decay1 = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(2.1f, true, false, 100f, false, false, recovered.CoolReadyFlash01, dt);
            AssertSlotStateFiniteAndClamped(decay1, "decay1");
            Assert.AreEqual(expectedAfterOne, decay1.CoolReadyFlash01, 0.005f, "CoolReadyFlash01 must decay at CoolReadyFlashDecayPerSec.");

            float prev = decay1.CoolReadyFlash01;
            for (int step = 0; step < 20; step++)
            {
                var next = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(2.2f + step * dt, true, false, 100f, false, false, prev, dt);
                AssertSlotStateFiniteAndClamped(next, $"decayStep{step}");
                Assert.LessOrEqual(next.CoolReadyFlash01, prev + 0.0001f, "CoolReadyFlash01 must decay monotonically.");
                prev = next.CoolReadyFlash01;
            }
            Assert.AreEqual(0f, prev, 0.0001f, "CoolReadyFlash01 must reach 0 after decay window.");

            var idleFull = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(3.0f, true, false, 100f, false, false, 0f, 1f / 60f);
            Assert.LessOrEqual(idleFull.CoronaAlpha, 0.05f);
            Assert.LessOrEqual(idleFull.PlasmaAlpha, 0.05f);
            Assert.LessOrEqual(idleFull.ShroudAlpha, 0.05f);

            var nonFinite = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(
                float.NaN, true, true, float.NegativeInfinity, false, true, float.PositiveInfinity, -10f);
            AssertSlotStateFiniteAndClamped(nonFinite, "nonFinite");
            Assert.AreEqual(0f, nonFinite.Charge01, 0.0001f);
            Assert.AreEqual(1f, nonFinite.Remaining01, 0.0001f);
        }

        [Test]
        public void OctagonVertices_AreEightSymmetricFlatToppedPoints()
        {
            const float cx = 44f;
            const float cy = 45.5f;
            const float rx = 33.5f;
            const float ry = 34.5f;

            var verts = SpaceDockOverloadVfxRules.GetOctagonVertices(cx, cy, rx, ry);
            Assert.IsNotNull(verts);
            Assert.AreEqual(8, verts.Length, "Octagon must have exactly 8 vertices.");

            for (int i = 0; i < 8; i++)
            {
                AssertFinite(verts[i].X, $"verts[{i}].X");
                AssertFinite(verts[i].Y, $"verts[{i}].Y");
            }

            // Clockwise flat-topped order in UI coordinates (Y increases downward):
            // 0: top-left chamfer, 1: top-right chamfer, 2: right-top, 3: right-bottom,
            // 4: bottom-right chamfer, 5: bottom-left chamfer, 6: left-bottom, 7: left-top.
            Assert.AreEqual(verts[0].Y, verts[1].Y, 0.001f, "Top edge must be horizontal.");
            Assert.Less(verts[0].Y, cy, "Top edge must lie above center.");
            Assert.Less(verts[0].X, verts[1].X, "Top edge must run left-to-right.");

            Assert.AreEqual(verts[2].X, verts[3].X, 0.001f, "Right edge must be vertical.");
            Assert.Greater(verts[2].X, cx, "Right edge must lie right of center.");
            Assert.Less(verts[2].Y, verts[3].Y, "Right edge must run top-to-bottom.");

            Assert.AreEqual(verts[4].Y, verts[5].Y, 0.001f, "Bottom edge must be horizontal.");
            Assert.Greater(verts[4].Y, cy, "Bottom edge must lie below center.");
            Assert.Greater(verts[4].X, verts[5].X, "Bottom edge must run right-to-left.");

            Assert.AreEqual(verts[6].X, verts[7].X, 0.001f, "Left edge must be vertical.");
            Assert.Less(verts[6].X, cx, "Left edge must lie left of center.");
            Assert.Greater(verts[6].Y, verts[7].Y, "Left edge must run bottom-to-top.");

            // Mirror symmetry across vertical axis (X = cx).
            Assert.AreEqual(cx - verts[0].X, verts[1].X - cx, 0.001f);
            Assert.AreEqual(cx - verts[7].X, verts[2].X - cx, 0.001f);
            Assert.AreEqual(cx - verts[6].X, verts[3].X - cx, 0.001f);
            Assert.AreEqual(cx - verts[5].X, verts[4].X - cx, 0.001f);

            // Mirror symmetry across horizontal axis (Y = cy).
            Assert.AreEqual(cy - verts[0].Y, verts[5].Y - cy, 0.001f);
            Assert.AreEqual(cy - verts[1].Y, verts[4].Y - cy, 0.001f);
            Assert.AreEqual(cy - verts[7].Y, verts[6].Y - cy, 0.001f);
            Assert.AreEqual(cy - verts[2].Y, verts[3].Y - cy, 0.001f);

            // Confirm outer bounding box hits exact rx/ry extents.
            Assert.AreEqual(cx - rx, verts[6].X, 0.001f);
            Assert.AreEqual(cx + rx, verts[2].X, 0.001f);
            Assert.AreEqual(cy - ry, verts[0].Y, 0.001f);
            Assert.AreEqual(cy + ry, verts[4].Y, 0.001f);
        }

        [Test]
        public void FormatOverloadPercentText_CachedPureAsciiClamped()
        {
            Assert.AreEqual("0%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(0f));
            Assert.AreEqual("16%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(16f));
            Assert.AreEqual("100%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(100f));
            Assert.AreEqual("0%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(-12f));
            Assert.AreEqual("100%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(155f));
            Assert.AreEqual("0%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(float.NaN));
            Assert.AreEqual("0%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(float.NegativeInfinity));
            Assert.AreEqual("100%", SpaceDockOverloadVfxRules.FormatOverloadPercentText(float.PositiveInfinity));

            for (int p = 0; p <= 100; p++)
            {
                string first = SpaceDockOverloadVfxRules.FormatOverloadPercentText(p);
                string second = SpaceDockOverloadVfxRules.FormatOverloadPercentText(p);
                Assert.AreEqual(p + "%", first);
                Assert.AreSame(first, second, $"Expected cached reference-equal string for {p}%.");
                for (int c = 0; c < first.Length; c++)
                {
                    Assert.LessOrEqual(first[c], (char)127, $"Non-ASCII character in '{first}'.");
                }
            }

            Assert.AreEqual("SOBRECARGA", SpaceDockOverloadVfxRules.ResolveOverloadShortTag(true));
            Assert.AreEqual("OVERLOAD", SpaceDockOverloadVfxRules.ResolveOverloadShortTag(false));
        }

        [Test]
        public void NewVfxAssets_ExistRgbaTransparentCornersValidMetaUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string spaceCombatDir = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "SpaceCombat");
            Assert.IsTrue(Directory.Exists(spaceCombatDir), $"Directory missing: {spaceCombatDir}");

            var targetGuids = new Dictionary<string, string>(StringComparer.Ordinal);

            for (int i = 0; i < ExpectedVfxAssets.Length; i++)
            {
                VfxAssetSpec spec = ExpectedVfxAssets[i];
                string pngPath = Path.Combine(spaceCombatDir, spec.FileName);
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), $"Missing VFX PNG: {pngPath}");
                Assert.IsTrue(File.Exists(metaPath), $"Missing VFX .meta: {metaPath}");

                byte[] rgba = DecodePngRgba8(pngPath, out int width, out int height);
                Assert.AreEqual(spec.ExpectedWidth, width, $"Unexpected width for {spec.FileName}.");
                Assert.AreEqual(spec.ExpectedHeight, height, $"Unexpected height for {spec.FileName}.");

                // Verify all 4 corners have pure zero alpha (no hard square clipping).
                Assert.AreEqual(0, GetAlpha(rgba, width, 0, 0), $"{spec.FileName} top-left corner must be transparent.");
                Assert.AreEqual(0, GetAlpha(rgba, width, width - 1, 0), $"{spec.FileName} top-right corner must be transparent.");
                Assert.AreEqual(0, GetAlpha(rgba, width, 0, height - 1), $"{spec.FileName} bottom-left corner must be transparent.");
                Assert.AreEqual(0, GetAlpha(rgba, width, width - 1, height - 1), $"{spec.FileName} bottom-right corner must be transparent.");

                int visiblePixels = 0;
                int maxAlpha = 0;
                int brightPixels = 0;
                int totalPixels = width * height;
                for (int px = 0; px < totalPixels; px++)
                {
                    int off = px * 4;
                    int r = rgba[off];
                    int g = rgba[off + 1];
                    int b = rgba[off + 2];
                    int a = rgba[off + 3];
                    if (a > 0) visiblePixels++;
                    if (a > maxAlpha) maxAlpha = a;
                    if (a >= 120 && Math.Max(r, Math.Max(g, b)) >= 140) brightPixels++;
                }

                Assert.Greater(visiblePixels, 100, $"{spec.FileName} appears empty (visiblePixels={visiblePixels}).");
                Assert.GreaterOrEqual(maxAlpha, 180, $"{spec.FileName} max alpha too low ({maxAlpha}).");
                Assert.Greater(brightPixels, 25, $"{spec.FileName} has too few bright glowing pixels ({brightPixels}).");

                if (spec.ExpectHollowCenter)
                {
                    int centerAlpha = GetAlpha(rgba, width, width / 2, height / 2);
                    Assert.AreEqual(0, centerAlpha, $"{spec.FileName} center must be hollow (alpha=0) so gem icon stays crisp.");
                }

                string metaText = File.ReadAllText(metaPath);
                Assert.IsTrue(AlphaIsTransparencyRegex.IsMatch(metaText), $"{spec.FileName}.meta missing alphaIsTransparency: 1.");
                Assert.IsTrue(EnableMipMapZeroRegex.IsMatch(metaText), $"{spec.FileName}.meta missing enableMipMap: 0.");
                Assert.IsTrue(TextureTypeZeroRegex.IsMatch(metaText), $"{spec.FileName}.meta missing textureType: 0.");

                Match gm = GuidLineRegex.Match(metaText);
                Assert.IsTrue(gm.Success, $"{spec.FileName}.meta must have a valid lowercase 32-hex guid.");
                string guid = gm.Groups[1].Value;
                Assert.IsFalse(targetGuids.ContainsKey(guid), $"Duplicate GUID {guid} between VFX assets ({spec.FileName}).");
                targetGuids[guid] = spec.FileName;
            }

            // Confirm none of the 5 VFX GUIDs collide with any other .meta anywhere under Game/Assets.
            var guidCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string guid in targetGuids.Keys) guidCounts[guid] = 0;

            foreach (string metaFile in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                string head;
                using (var sr = new StreamReader(metaFile, Encoding.UTF8))
                {
                    char[] buf = new char[512];
                    int read = sr.Read(buf, 0, buf.Length);
                    head = new string(buf, 0, read);
                }

                Match gm = GuidLineRegex.Match(head);
                if (gm.Success)
                {
                    string g = gm.Groups[1].Value;
                    if (guidCounts.TryGetValue(g, out int count))
                    {
                        guidCounts[g] = count + 1;
                    }
                }
            }

            foreach (var kv in targetGuids)
            {
                Assert.AreEqual(1, guidCounts[kv.Key],
                    $"GUID {kv.Key} for {kv.Value} must appear exactly once under Game/Assets, found {guidCounts[kv.Key]}.");
            }
        }

        [Test]
        public void HudWiring_FixesOverloadWrapDuplicateDeadWrite_AndAttachesCrystalAndOctagonVfx()
        {
            string hudRaw = ReadRepoAssetFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs");
            string dockVfxRaw = ReadRepoAssetFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.DockVfx.cs");
            string rulesRaw = ReadRepoAssetFile("Scripts", "Core", "Cosmos", "SpaceDockOverloadVfxRules.cs");
            string testRaw = ReadRepoAssetFile("Tests", "EditMode", "SpaceDockOverloadAndCrystalVfxTests.cs");

            string hudNoComments = StripCSharpComments(hudRaw);
            string dockVfxNoComments = StripCSharpComments(dockVfxRaw);
            string combinedNoComments = hudNoComments + "\n" + dockVfxNoComments;

            string[] requiredSymbols =
            {
                "AttachDockCrystalLightVfx",
                "UpdateDockCrystalLightVfx",
                "AttachSlotOverloadVfx",
                "UpdateSlotOverloadVfx",
                "NeutralizeDockButtonGlobalTransition",
                "ApplySlotNamePillState",
                "FormatOverloadPercentText"
            };

            for (int i = 0; i < requiredSymbols.Length; i++)
            {
                string sym = requiredSymbols[i];
                StringAssert.Contains(sym, combinedNoComments, $"Missing required symbol '{sym}' across HUD + DockVfx.");
                StringAssert.Contains(sym, hudNoComments, $"SpaceFlightHudOverlay.cs must wire/call '{sym}'.");
            }

            // Confirm all 5 VFX texture resources are loaded by DockVfx.
            for (int i = 0; i < ExpectedVfxResourceNames.Length; i++)
            {
                StringAssert.Contains(ExpectedVfxResourceNames[i], dockVfxNoComments,
                    $"DockVfx.cs must load VFX resource '{ExpectedVfxResourceNames[i]}'.");
            }

            // Dead-write fix: while overloaded, CostOrCdLbl must be cleared to string.Empty without writing RECARGA/RELOAD % text.
            Match costOverloadMatch = Regex.Match(
                hudNoComments,
                @"if\s*\(\s*isChargeWeapon\s*&&\s*isOverloaded\s*\)\s*\{[^}]*CostOrCdLbl\.text\s*=\s*string\.Empty\s*;[^}]*\}",
                RegexOptions.Singleline);
            Assert.IsTrue(costOverloadMatch.Success,
                "SpaceFlightHudOverlay.cs must clear CostOrCdLbl.text = string.Empty inside the `if (isChargeWeapon && isOverloaded)` block.");
            StringAssert.DoesNotContain("RECARGA ", costOverloadMatch.Value,
                "Hidden CostOrCdLbl must not receive a dead RECARGA % write while overloaded.");
            StringAssert.DoesNotContain("RELOAD ", costOverloadMatch.Value,
                "Hidden CostOrCdLbl must not receive a dead RELOAD % write while overloaded.");

            // Overflow Visible on right wing dock so crystal bloom escapes gold bezel cleanly.
            Assert.IsTrue(
                Regex.IsMatch(hudNoComments, @"_skillsRightDock\.style\.overflow\s*=\s*Overflow\.Visible\s*;"),
                "_skillsRightDock.style.overflow must be set to Overflow.Visible.");

            // Rebuild reset prevents stale reference to old crystal VFX element.
            Assert.IsTrue(
                Regex.IsMatch(hudNoComments, @"_dockCrystalVfx\s*=\s*null\s*;"),
                "SpaceFlightHudOverlay.cs must reset _dockCrystalVfx = null during rebuild.");

            // DockVfx.cs pure UI Toolkit Painter2D invariants.
            StringAssert.DoesNotContain("Shader.Find", dockVfxNoComments,
                "SpaceFlightHudOverlay.DockVfx.cs must not call Shader.Find.");
            Match uguiMatch = ForbiddenUguiRegex.Match(dockVfxNoComments);
            Assert.IsFalse(uguiMatch.Success,
                $"SpaceFlightHudOverlay.DockVfx.cs must not reference uGUI types; found '{uguiMatch.Value}'.");
            StringAssert.Contains("PickingMode.Ignore", dockVfxNoComments,
                "SpaceFlightHudOverlay.DockVfx.cs overlays must set PickingMode.Ignore so clicks pass through.");

            MatchCollection arcCalls = ArcCallRegex.Matches(dockVfxNoComments);
            foreach (Match m in arcCalls)
            {
                int openParen = m.Index + m.Length - 1;
                string args = ExtractBalancedParens(dockVfxNoComments, openParen);
                List<string> argList = SplitTopLevelArgs(args.Substring(1, args.Length - 2));
                string callName = m.Value.Substring(0, m.Value.Length - 1);
                Assert.AreEqual(5, argList.Count,
                    $"Every Painter2D Arc call in DockVfx.cs must pass explicit 5th ArcDirection arg; found: {callName}{args}");
                string dirArg = argList[4].Trim();
                bool isExplicitEnum = dirArg == "ArcDirection.Clockwise" || dirArg == "ArcDirection.CounterClockwise";
                bool isTypedParam = Regex.IsMatch(dirArg, @"^[A-Za-z_][A-Za-z0-9_]*$")
                    && Regex.IsMatch(dockVfxNoComments, @"\bArcDirection\s+" + Regex.Escape(dirArg) + @"\b");
                Assert.IsTrue(isExplicitEnum || isTypedParam,
                    $"Every Painter2D Arc call in DockVfx.cs must pass explicit ArcDirection; found: {callName}{args}");
            }

            // Zero forbidden Unicode emojis/glyphs across the 3 new .cs files + SpaceFlightHudOverlay.cs string literals.
            var unicodeViolations = new List<string>();
            CollectForbiddenIconsInStringLiterals("SpaceDockOverloadVfxRules.cs", rulesRaw, unicodeViolations);
            CollectForbiddenIconsInStringLiterals("SpaceFlightHudOverlay.DockVfx.cs", dockVfxRaw, unicodeViolations);
            CollectForbiddenIconsInStringLiterals("SpaceDockOverloadAndCrystalVfxTests.cs", testRaw, unicodeViolations);
            CollectForbiddenIconsInStringLiterals("SpaceFlightHudOverlay.cs", hudRaw, unicodeViolations);
            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode emoji/icon glyph(s) found:\n" + string.Join("\n", unicodeViolations));
        }

        private static int GetAlpha(byte[] rgba, int width, int x, int y)
        {
            return rgba[(y * width + x) * 4 + 3];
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

        private static string ReadRepoAssetFile(params string[] relativeParts)
        {
            string path = ResolveGameAssetsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
                path = Path.Combine(path, relativeParts[i]);
            Assert.IsTrue(File.Exists(path), $"Required file not found: {path}");
            return File.ReadAllText(path, Encoding.UTF8);
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                | (data[offset + 1] << 16)
                | (data[offset + 2] << 8)
                | data[offset + 3];
        }

        private static byte PaethPredictor(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return (byte)a;
            if (pb <= pc) return (byte)b;
            return (byte)c;
        }

        private static byte[] DecodePngRgba8(string pngPath, out int width, out int height)
        {
            byte[] file = File.ReadAllBytes(pngPath);
            Assert.GreaterOrEqual(file.Length, 33, $"Truncated PNG (<33 bytes): {pngPath}");
            for (int i = 0; i < PngSignature.Length; i++)
            {
                Assert.AreEqual(PngSignature[i], file[i], $"Invalid PNG signature byte {i}: {pngPath}");
            }

            width = 0;
            height = 0;
            bool sawIhdr = false;
            bool sawIend = false;
            var idat = new MemoryStream();

            int pos = 8;
            while (pos + 12 <= file.Length)
            {
                int chunkLen = ReadBigEndianInt32(file, pos);
                Assert.GreaterOrEqual(chunkLen, 0, $"Negative chunk length in {pngPath}");
                string chunkType = Encoding.ASCII.GetString(file, pos + 4, 4);
                int dataStart = pos + 8;
                Assert.LessOrEqual(dataStart + chunkLen + 4, file.Length, $"Truncated chunk {chunkType} in {pngPath}");

                if (chunkType == "IHDR")
                {
                    Assert.AreEqual(13, chunkLen, $"Invalid IHDR length in {pngPath}");
                    width = ReadBigEndianInt32(file, dataStart);
                    height = ReadBigEndianInt32(file, dataStart + 4);
                    byte bitDepth = file[dataStart + 8];
                    byte colorType = file[dataStart + 9];
                    byte compression = file[dataStart + 10];
                    byte filter = file[dataStart + 11];
                    byte interlace = file[dataStart + 12];
                    Assert.AreEqual((byte)8, bitDepth, $"Expected 8-bit PNG in {pngPath}");
                    Assert.AreEqual((byte)6, colorType, $"Expected RGBA (colorType 6) PNG in {pngPath}");
                    Assert.AreEqual((byte)0, compression, $"Unsupported compression in {pngPath}");
                    Assert.AreEqual((byte)0, filter, $"Unsupported filter method in {pngPath}");
                    Assert.AreEqual((byte)0, interlace, $"Expected non-interlaced PNG in {pngPath}");
                    sawIhdr = true;
                }
                else if (chunkType == "IDAT")
                {
                    idat.Write(file, dataStart, chunkLen);
                }
                else if (chunkType == "IEND")
                {
                    sawIend = true;
                    break;
                }

                pos = dataStart + chunkLen + 4;
            }

            Assert.IsTrue(sawIhdr, $"Missing IHDR chunk in {pngPath}");
            Assert.IsTrue(sawIend, $"Missing IEND chunk in {pngPath}");
            Assert.Greater(width, 0, $"Invalid width in {pngPath}");
            Assert.Greater(height, 0, $"Invalid height in {pngPath}");

            byte[] zlibBytes = idat.ToArray();
            Assert.Greater(zlibBytes.Length, 6, $"IDAT too small in {pngPath}");
            int deflateOffset = (zlibBytes[1] & 0x20) != 0 ? 6 : 2;
            int deflateLength = zlibBytes.Length - deflateOffset - 4;
            Assert.Greater(deflateLength, 0, $"Invalid zlib stream length in {pngPath}");

            const int bpp = 4;
            int stride = width * bpp;
            byte[] raw = new byte[height * (1 + stride)];

            using (var ms = new MemoryStream(zlibBytes, deflateOffset, deflateLength))
            using (var deflate = new DeflateStream(ms, CompressionMode.Decompress))
            {
                int totalRead = 0;
                while (totalRead < raw.Length)
                {
                    int n = deflate.Read(raw, totalRead, raw.Length - totalRead);
                    if (n <= 0) break;
                    totalRead += n;
                }
                Assert.AreEqual(raw.Length, totalRead, $"Unexpected decompressed PNG byte count in {pngPath}");
            }

            byte[] rgba = new byte[height * stride];
            for (int y = 0; y < height; y++)
            {
                int srcRow = y * (1 + stride);
                byte filterType = raw[srcRow];
                int dstRow = y * stride;
                int prevRow = dstRow - stride;

                for (int x = 0; x < stride; x++)
                {
                    byte cur = raw[srcRow + 1 + x];
                    int left = x >= bpp ? rgba[dstRow + x - bpp] : 0;
                    int up = y > 0 ? rgba[prevRow + x] : 0;
                    int upLeft = (y > 0 && x >= bpp) ? rgba[prevRow + x - bpp] : 0;

                    int recon;
                    switch (filterType)
                    {
                        case 0: recon = cur; break;
                        case 1: recon = cur + left; break;
                        case 2: recon = cur + up; break;
                        case 3: recon = cur + ((left + up) >> 1); break;
                        case 4: recon = cur + PaethPredictor(left, up, upLeft); break;
                        default:
                            Assert.Fail($"Unsupported PNG scanline filter type {filterType} at row {y} in {pngPath}");
                            recon = 0;
                            break;
                    }
                    rgba[dstRow + x] = (byte)(recon & 0xFF);
                }
            }

            return rgba;
        }

        private static string StripCSharpComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            int n = src.Length;
            while (i < n)
            {
                char c = src[i];
                if (c == '/' && i + 1 < n && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < n && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '\\' && i + 1 < n)
                        {
                            i++;
                            sb.Append(src[i]);
                            i++;
                            continue;
                        }
                        if (src[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && src[i - 2] == '@' && src[i - 1] == '$');
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = src[i];
                        sb.Append(sc);
                        if (isVerbatim)
                        {
                            if (sc == '"' && i + 1 < n && src[i + 1] == '"')
                            {
                                sb.Append('"');
                                i += 2;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (sc == '\\' && i + 1 < n)
                            {
                                i++;
                                sb.Append(src[i]);
                                i++;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        i++;
                    }
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string ExtractBalancedParens(string src, int openIdx)
        {
            int depth = 0;
            bool inStr = false;
            bool verbatim = false;
            for (int i = openIdx; i < src.Length; i++)
            {
                char c = src[i];
                if (inStr)
                {
                    if (verbatim)
                    {
                        if (c == '"' && i + 1 < src.Length && src[i + 1] == '"') { i++; continue; }
                        if (c == '"') inStr = false;
                    }
                    else
                    {
                        if (c == '\\' && i + 1 < src.Length) { i++; continue; }
                        if (c == '"') inStr = false;
                    }
                    continue;
                }
                if (c == '"')
                {
                    inStr = true;
                    verbatim = (i >= 1 && src[i - 1] == '@') || (i >= 2 && src[i - 2] == '@' && src[i - 1] == '$');
                    continue;
                }
                if (c == '(') depth++;
                else if (c == ')')
                {
                    depth--;
                    if (depth == 0) return src.Substring(openIdx, i - openIdx + 1);
                }
            }
            Assert.Fail($"Unbalanced parenthesis starting at index {openIdx}.");
            return string.Empty;
        }

        private static List<string> SplitTopLevelArgs(string argBody)
        {
            var args = new List<string>();
            int paren = 0;
            int bracket = 0;
            int brace = 0;
            bool inStr = false;
            bool verbatim = false;
            int start = 0;
            for (int i = 0; i < argBody.Length; i++)
            {
                char c = argBody[i];
                if (inStr)
                {
                    if (verbatim)
                    {
                        if (c == '"' && i + 1 < argBody.Length && argBody[i + 1] == '"') { i++; continue; }
                        if (c == '"') inStr = false;
                    }
                    else
                    {
                        if (c == '\\' && i + 1 < argBody.Length) { i++; continue; }
                        if (c == '"') inStr = false;
                    }
                    continue;
                }
                if (c == '"')
                {
                    inStr = true;
                    verbatim = (i >= 1 && argBody[i - 1] == '@') || (i >= 2 && argBody[i - 2] == '@' && argBody[i - 1] == '$');
                    continue;
                }
                if (c == '(') paren++;
                else if (c == ')') paren--;
                else if (c == '[') bracket++;
                else if (c == ']') bracket--;
                else if (c == '{') brace++;
                else if (c == '}') brace--;
                else if (c == ',' && paren == 0 && bracket == 0 && brace == 0)
                {
                    args.Add(argBody.Substring(start, i - start));
                    start = i + 1;
                }
            }
            string last = argBody.Substring(start).Trim();
            if (last.Length > 0 || args.Count > 0) args.Add(last);
            return args;
        }

        private static void CollectForbiddenIconsInStringLiterals(string fileName, string rawSrc, List<string> violations)
        {
            string[] lines = rawSrc.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool verbatim = (i >= 1 && line[i - 1] == '@') || (i >= 2 && line[i - 2] == '@' && line[i - 1] == '$');
                        i++;
                        while (i < len)
                        {
                            if (verbatim)
                            {
                                if (line[i] == '"' && i + 1 < len && line[i + 1] == '"') { i += 2; continue; }
                                if (line[i] == '"') { i++; break; }
                            }
                            else
                            {
                                if (line[i] == '\\' && i + 1 < len) { i += 2; continue; }
                                if (line[i] == '"') { i++; break; }
                            }

                            int cp;
                            if (char.IsHighSurrogate(line[i]) && i + 1 < len && char.IsLowSurrogate(line[i + 1]))
                            {
                                cp = char.ConvertToUtf32(line[i], line[i + 1]);
                                i += 2;
                            }
                            else
                            {
                                cp = line[i];
                                i++;
                            }

                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                            }
                        }
                        continue;
                    }
                    i++;
                }
            }
        }
    }
}
