using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Mounts;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode contract tests for refined HoverVehicle motion rules,
    /// VFX profile damping, catalog tilt caps, and static source hygiene.
    /// Zero external engine dependencies; pure ASCII and pure LF.
    /// </summary>
    public sealed class HoverVehicleSmoothMotionTests
    {
        private static readonly string[] HoverVehicleIds =
        {
            "mount_anu_zephyr_speeder",
            "mount_anu_solaris_skiff",
            "mount_void_prism_drill"
        };

        private const float FloatTolerance = 1e-5f;

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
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

        private static void AssertFilePureLfAndNoForbiddenGlyphs(string fullPath, string label)
        {
            Assert.IsTrue(File.Exists(fullPath), $"Missing required source file: {label} ({fullPath})");

            byte[] rawBytes = File.ReadAllBytes(fullPath);
            for (int i = 0; i < rawBytes.Length; i++)
            {
                if (rawBytes[i] == (byte)'\r')
                {
                    Assert.Fail($"CRLF or CR byte detected in {label} at byte offset {i}. Expected pure LF.");
                }
            }

            string text = File.ReadAllText(fullPath);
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

        [Test]
        public void MotionRules_GlideAmplitudes_AreStrictlySubtle()
        {
            Assert.Greater(HoverVehicleMotionRules.GroundGlideAmplitudeMeters, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.GroundGlideAmplitudeMeters, 0.03f);

            Assert.Greater(HoverVehicleMotionRules.FlightGlideAmplitudeMeters, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.FlightGlideAmplitudeMeters, 0.06f);
            Assert.LessOrEqual(
                HoverVehicleMotionRules.GroundGlideAmplitudeMeters,
                HoverVehicleMotionRules.FlightGlideAmplitudeMeters);

            Assert.Greater(HoverVehicleMotionRules.ShowcaseGroundGlideAmplitudeMeters, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.ShowcaseGroundGlideAmplitudeMeters, 0.03f);

            Assert.Greater(HoverVehicleMotionRules.ShowcaseFlightGlideAmplitudeMeters, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.ShowcaseFlightGlideAmplitudeMeters, 0.06f);
            Assert.LessOrEqual(
                HoverVehicleMotionRules.ShowcaseGroundGlideAmplitudeMeters,
                HoverVehicleMotionRules.ShowcaseFlightGlideAmplitudeMeters);
        }

        [Test]
        public void MotionRules_GlideFrequencies_AreSlowCalmAndInterpolateCleanly()
        {
            Assert.Greater(HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec, 1.2f);

            Assert.Greater(HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec, 1.0f);

            Assert.Less(
                HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec);

            Assert.AreEqual(
                HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(0f),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(1f),
                FloatTolerance);

            float mid = HoverVehicleMotionRules.ComputeGlideFrequency(0.5f);
            float expectedMid = 0.5f * (HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec
                + HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec);
            Assert.AreEqual(expectedMid, mid, FloatTolerance);

            Assert.AreEqual(
                HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(-5f),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(5f),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(float.NaN),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.FlightGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(float.PositiveInfinity),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.GroundGlideFrequencyRadPerSec,
                HoverVehicleMotionRules.ComputeGlideFrequency(float.NegativeInfinity),
                FloatTolerance);
        }

        [Test]
        public void MotionRules_BankCapsAndSecondaryMicroMotionConstants_AreRefined()
        {
            Assert.Greater(HoverVehicleMotionRules.GroundMaxBankDeg, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.GroundMaxBankDeg, 6.5f);

            Assert.Greater(HoverVehicleMotionRules.FlightMaxBankDeg, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.FlightMaxBankDeg, 10.5f);
            Assert.LessOrEqual(HoverVehicleMotionRules.GroundMaxBankDeg, HoverVehicleMotionRules.FlightMaxBankDeg);

            Assert.Greater(HoverVehicleMotionRules.YawRateToBankFactor, 0f);
            Assert.Greater(HoverVehicleMotionRules.YawRateSmoothSpeed, 0f);
            Assert.Greater(HoverVehicleMotionRules.RollDampingSpeed, 0f);
            Assert.Greater(HoverVehicleMotionRules.PitchDampingSpeed, 0f);

            Assert.AreEqual(0f, HoverVehicleMotionRules.HaloVerticalBobMeters, FloatTolerance);
            Assert.GreaterOrEqual(HoverVehicleMotionRules.HaloMaxGimbalWobbleDeg, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.HaloMaxGimbalWobbleDeg, 2.0f);

            Assert.GreaterOrEqual(HoverVehicleMotionRules.ThrusterFlickerAmplitude, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.ThrusterFlickerAmplitude, 0.08f);
            Assert.GreaterOrEqual(HoverVehicleMotionRules.LightPulseAmplitude, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.LightPulseAmplitude, 0.08f);

            Assert.GreaterOrEqual(HoverVehicleMotionRules.WindRibbonMaxYawDeg, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.WindRibbonMaxYawDeg, 2.0f);
            Assert.GreaterOrEqual(HoverVehicleMotionRules.WindRibbonMaxPitchDeg, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.WindRibbonMaxPitchDeg, 2.0f);
        }

        [Test]
        public void MotionRules_ComputeTargetBankDeg_EnforcesSignAndCapsAndSanitizesInputs()
        {
            float groundRight = HoverVehicleMotionRules.ComputeTargetBankDeg(50f, 0f, 10f);
            Assert.Less(groundRight, 0f, "Positive yaw rate should produce negative roll bank.");
            Assert.AreEqual(-50f * HoverVehicleMotionRules.YawRateToBankFactor, groundRight, FloatTolerance);

            float groundSpike = HoverVehicleMotionRules.ComputeTargetBankDeg(1000f, 0f, 10f);
            Assert.AreEqual(-HoverVehicleMotionRules.GroundMaxBankDeg, groundSpike, FloatTolerance);

            float groundSpikeNeg = HoverVehicleMotionRules.ComputeTargetBankDeg(-1000f, 0f, 10f);
            Assert.AreEqual(HoverVehicleMotionRules.GroundMaxBankDeg, groundSpikeNeg, FloatTolerance);

            float flightSpike = HoverVehicleMotionRules.ComputeTargetBankDeg(1000f, 1f, 20f);
            Assert.AreEqual(-HoverVehicleMotionRules.FlightMaxBankDeg, flightSpike, FloatTolerance);

            float cappedByDef = HoverVehicleMotionRules.ComputeTargetBankDeg(1000f, 1f, 4.5f);
            Assert.AreEqual(-4.5f, cappedByDef, FloatTolerance);

            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetBankDeg(float.NaN, 0f, 8f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetBankDeg(float.PositiveInfinity, 1f, 8f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetBankDeg(float.NegativeInfinity, 1f, 8f), FloatTolerance);

            Assert.AreEqual(
                -HoverVehicleMotionRules.GroundMaxBankDeg,
                HoverVehicleMotionRules.ComputeTargetBankDeg(1000f, 0f, 0f),
                FloatTolerance);
            Assert.AreEqual(
                -HoverVehicleMotionRules.FlightMaxBankDeg,
                HoverVehicleMotionRules.ComputeTargetBankDeg(1000f, 1f, -3f),
                FloatTolerance);
            Assert.AreEqual(
                -HoverVehicleMotionRules.FlightMaxBankDeg,
                HoverVehicleMotionRules.ComputeTargetBankDeg(1000f, 1f, float.NaN),
                FloatTolerance);
        }

        [Test]
        public void MotionRules_CruiseAndVerticalPitch_LevelFlightAndClampedSmoothly()
        {
            Assert.AreEqual(0f, HoverVehicleMotionRules.FlightCruisePitchDeg, FloatTolerance);
            Assert.GreaterOrEqual(HoverVehicleMotionRules.GroundCruisePitchDeg, 0f);
            Assert.LessOrEqual(HoverVehicleMotionRules.GroundCruisePitchDeg, 2.0f);
            Assert.Less(HoverVehicleMotionRules.TakeoffPitchLimitDeg, 0f);
            Assert.Greater(HoverVehicleMotionRules.LandingPitchLimitDeg, 0f);
            Assert.Greater(HoverVehicleMotionRules.VerticalVelocityPitchFactor, 0f);

            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(0f, 1f, 0f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(0.5f, 1f, 0f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(1f, 1f, 0f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(2.5f, 1f, 0f), FloatTolerance);

            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(0f, 0f, 0f), FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.GroundCruisePitchDeg,
                HoverVehicleMotionRules.ComputeTargetPitchDeg(1f, 0f, 0f),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.GroundCruisePitchDeg,
                HoverVehicleMotionRules.ComputeTargetPitchDeg(5f, 0f, 0f),
                FloatTolerance);

            float gentleClimb = HoverVehicleMotionRules.ComputeTargetPitchDeg(0f, 1f, 2f);
            Assert.Less(gentleClimb, 0f);
            Assert.GreaterOrEqual(gentleClimb, HoverVehicleMotionRules.TakeoffPitchLimitDeg);

            float gentleDescent = HoverVehicleMotionRules.ComputeTargetPitchDeg(0f, 1f, -2f);
            Assert.Greater(gentleDescent, 0f);
            Assert.LessOrEqual(gentleDescent, HoverVehicleMotionRules.LandingPitchLimitDeg);

            Assert.AreEqual(
                HoverVehicleMotionRules.TakeoffPitchLimitDeg,
                HoverVehicleMotionRules.ComputeTargetPitchDeg(1f, 1f, 100f),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.LandingPitchLimitDeg,
                HoverVehicleMotionRules.ComputeTargetPitchDeg(1f, 1f, -100f),
                FloatTolerance);
            Assert.AreEqual(
                HoverVehicleMotionRules.LandingPitchLimitDeg,
                HoverVehicleMotionRules.ComputeTargetPitchDeg(1f, 0f, -100f),
                FloatTolerance);

            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(float.NaN, 1f, float.NaN), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(0f, float.NaN, float.PositiveInfinity), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeTargetPitchDeg(0f, 1f, float.NegativeInfinity), FloatTolerance);
        }

        [Test]
        public void MotionRules_StepSmoothedYawRate_DampensSpikesWithoutOvershoot()
        {
            const float targetSpike = 360f;
            const float dt = 1f / 60f;

            float singleFrame = HoverVehicleMotionRules.StepSmoothedYawRate(0f, targetSpike, dt);
            Assert.Greater(singleFrame, 0f);
            Assert.Less(singleFrame, targetSpike * 0.25f, "Single-frame spike should be strongly dampened.");

            float prev = 0f;
            for (int step = 0; step < 180; step++)
            {
                float next = HoverVehicleMotionRules.StepSmoothedYawRate(prev, targetSpike, dt);
                Assert.IsTrue(IsFinite(next));
                Assert.GreaterOrEqual(next, prev, "Response must be monotonic with zero overshoot.");
                Assert.LessOrEqual(next, targetSpike, "Response must never overshoot target.");
                prev = next;
            }

            Assert.AreEqual(targetSpike, prev, 0.01f, "Smoothed yaw rate should converge to target.");

            float reversePrev = targetSpike;
            for (int step = 0; step < 180; step++)
            {
                float next = HoverVehicleMotionRules.StepSmoothedYawRate(reversePrev, -targetSpike, dt);
                Assert.IsTrue(IsFinite(next));
                Assert.LessOrEqual(next, reversePrev, "Reverse response must remain monotonic.");
                Assert.GreaterOrEqual(next, -targetSpike, "Reverse response must not overshoot below target.");
                reversePrev = next;
            }

            Assert.AreEqual(-targetSpike, reversePrev, 0.01f);
            Assert.AreEqual(12f, HoverVehicleMotionRules.StepSmoothedYawRate(12f, 200f, 0f), FloatTolerance);
            Assert.AreEqual(12f, HoverVehicleMotionRules.StepSmoothedYawRate(12f, 200f, -0.5f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.StepSmoothedYawRate(float.NaN, float.NaN, dt), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.StepSmoothedYawRate(15f, float.PositiveInfinity, 100f), FloatTolerance);
        }

        [Test]
        public void MotionRules_GlideOffsets_StayBoundedSmoothAndSafeForNonFiniteInputs()
        {
            const int sampleCount = 720;
            float[] blends = { 0f, 0.5f, 1f };

            for (int b = 0; b < blends.Length; b++)
            {
                float blend = blends[b];
                float expectedAmp = HoverVehicleMotionRules.GroundGlideAmplitudeMeters
                    + (HoverVehicleMotionRules.FlightGlideAmplitudeMeters - HoverVehicleMotionRules.GroundGlideAmplitudeMeters) * blend;
                float expectedShowcaseAmp = HoverVehicleMotionRules.ShowcaseGroundGlideAmplitudeMeters
                    + (HoverVehicleMotionRules.ShowcaseFlightGlideAmplitudeMeters - HoverVehicleMotionRules.ShowcaseGroundGlideAmplitudeMeters) * blend;
                float freq = HoverVehicleMotionRules.ComputeGlideFrequency(blend);
                float period = (float)(2.0 * Math.PI / freq);

                float minVal = float.PositiveInfinity;
                float maxVal = float.NegativeInfinity;
                float maxStep = 0f;
                float prev = HoverVehicleMotionRules.ComputeGlideOffsetMeters(0f, blend);
                float dPhase = (float)(2.0 * Math.PI / sampleCount);

                for (int i = 1; i <= sampleCount; i++)
                {
                    float phase = i * dPhase;
                    float val = HoverVehicleMotionRules.ComputeGlideOffsetMeters(phase, blend);
                    Assert.IsTrue(IsFinite(val));
                    Assert.GreaterOrEqual(val, -expectedAmp - FloatTolerance);
                    Assert.LessOrEqual(val, expectedAmp + FloatTolerance);

                    float step = Math.Abs(val - prev);
                    if (step > maxStep) maxStep = step;
                    if (val < minVal) minVal = val;
                    if (val > maxVal) maxVal = val;
                    prev = val;
                }

                Assert.Greater(maxVal, expectedAmp * 0.98f);
                Assert.Less(minVal, -expectedAmp * 0.98f);
                Assert.LessOrEqual(maxStep, expectedAmp * dPhase * 1.05f, "Glide cycle must vary smoothly.");

                float sMin = float.PositiveInfinity;
                float sMax = float.NegativeInfinity;
                float sMaxStep = 0f;
                float sPrev = HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(0f, blend);
                float dt = period / sampleCount;

                for (int i = 1; i <= sampleCount; i++)
                {
                    float t = i * dt;
                    float sVal = HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(t, blend);
                    Assert.IsTrue(IsFinite(sVal));
                    Assert.GreaterOrEqual(sVal, -expectedShowcaseAmp - FloatTolerance);
                    Assert.LessOrEqual(sVal, expectedShowcaseAmp + FloatTolerance);

                    float step = Math.Abs(sVal - sPrev);
                    if (step > sMaxStep) sMaxStep = step;
                    if (sVal < sMin) sMin = sVal;
                    if (sVal > sMax) sMax = sVal;
                    sPrev = sVal;
                }

                Assert.Greater(sMax, expectedShowcaseAmp * 0.98f);
                Assert.Less(sMin, -expectedShowcaseAmp * 0.98f);
                Assert.LessOrEqual(sMaxStep, expectedShowcaseAmp * freq * dt * 1.05f, "Showcase glide must vary smoothly.");
            }

            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeGlideOffsetMeters(float.NaN, 0f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeGlideOffsetMeters(float.PositiveInfinity, 1f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeGlideOffsetMeters(float.NegativeInfinity, 0.5f), FloatTolerance);

            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(float.NaN, 0f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(float.PositiveInfinity, 1f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(float.NegativeInfinity, 0.5f), FloatTolerance);
            float hugeFiniteOffset = HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(1e38f, 1f);
            Assert.IsTrue(IsFinite(hugeFiniteOffset));
            Assert.GreaterOrEqual(hugeFiniteOffset, -HoverVehicleMotionRules.ShowcaseFlightGlideAmplitudeMeters - FloatTolerance);
            Assert.LessOrEqual(hugeFiniteOffset, HoverVehicleMotionRules.ShowcaseFlightGlideAmplitudeMeters + FloatTolerance);

            float nanBlendOffset = HoverVehicleMotionRules.ComputeGlideOffsetMeters((float)(Math.PI * 0.5), float.NaN);
            Assert.AreEqual(HoverVehicleMotionRules.GroundGlideAmplitudeMeters, nanBlendOffset, FloatTolerance);

            float infBlendOffset = HoverVehicleMotionRules.ComputeGlideOffsetMeters((float)(Math.PI * 0.5), float.PositiveInfinity);
            Assert.AreEqual(HoverVehicleMotionRules.FlightGlideAmplitudeMeters, infBlendOffset, FloatTolerance);
        }

        [Test]
        public void MotionRules_ExpSmooth_HandlesEdgeCasesAndConvergesCleanly()
        {
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 6f, 0f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 6f, -1f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 0f, 0.1f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, -4f, 0.1f), FloatTolerance);

            Assert.AreEqual(10f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 6f, 1000f), FloatTolerance);
            Assert.AreEqual(10f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 6f, 1e10f), FloatTolerance);

            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, float.NaN, 6f, 0.1f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, float.PositiveInfinity, 6f, 0.1f), FloatTolerance);
            Assert.AreEqual(0f, HoverVehicleMotionRules.ExpSmooth(float.NaN, float.NaN, 6f, 0.1f), FloatTolerance);
            Assert.AreEqual(10f, HoverVehicleMotionRules.ExpSmooth(float.NaN, 10f, 6f, 0.1f), FloatTolerance);
            Assert.AreEqual(10f, HoverVehicleMotionRules.ExpSmooth(float.NegativeInfinity, 10f, 6f, 0.1f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, float.NaN, 0.1f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, float.PositiveInfinity, 0.1f), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 6f, float.NaN), FloatTolerance);
            Assert.AreEqual(5f, HoverVehicleMotionRules.ExpSmooth(5f, 10f, 6f, float.PositiveInfinity), FloatTolerance);

            float mid = HoverVehicleMotionRules.ExpSmooth(0f, 10f, 5f, 0.1f);
            float expected = (float)(10.0 * (1.0 - Math.Exp(-0.5)));
            Assert.AreEqual(expected, mid, FloatTolerance);
            Assert.Greater(mid, 0f);
            Assert.Less(mid, 10f);
        }

        [Test]
        public void MotionRules_IsHoverVehicle_MatchesCatalogArchetypes()
        {
            Assert.IsFalse(HoverVehicleMotionRules.IsHoverVehicle(null));

            int vehicleCount = 0;
            int creatureCount = 0;
            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                MountDefinition def = MountCatalog.All[i];
                bool isVehicle = HoverVehicleMotionRules.IsHoverVehicle(def);
                if (def.Archetype == MountArchetype.HoverVehicle)
                {
                    vehicleCount++;
                    Assert.IsTrue(isVehicle, $"Expected HoverVehicle=true for {def.Id}");
                }
                else
                {
                    creatureCount++;
                    Assert.IsFalse(isVehicle, $"Expected HoverVehicle=false for {def.Id}");
                }
            }

            Assert.AreEqual(3, vehicleCount);
            Assert.AreEqual(11, creatureCount);
        }

        [Test]
        public void MountVfxProfileCatalog_VehiclesAreDampedAndCreaturesStayExpressive()
        {
            Assert.AreEqual(14, MountVfxProfileCatalog.All.Count);

            var expectedVehicles = new HashSet<string>(HoverVehicleIds, StringComparer.OrdinalIgnoreCase);
            int vehicleProfiles = 0;
            int creatureProfiles = 0;

            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                MountDefinition def = MountCatalog.All[i];
                MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                Assert.IsNotNull(profile, $"Missing VFX profile for {def.Id}");
                Assert.AreEqual(def.Id, profile.Id, $"VFX profile id mismatch for {def.Id}");

                if (def.Archetype == MountArchetype.HoverVehicle)
                {
                    vehicleProfiles++;
                    Assert.IsTrue(expectedVehicles.Contains(def.Id), $"Unexpected HoverVehicle mount: {def.Id}");
                    Assert.IsTrue(profile.IsHoverVehicle, $"{def.Id} profile must set IsHoverVehicle=true.");
                    Assert.AreEqual(0f, profile.LocomotionBobAmplitude, FloatTolerance, $"{def.Id} bob must be 0.");
                    Assert.AreEqual(0f, profile.StridePitchDeg, FloatTolerance, $"{def.Id} stride pitch must be 0.");
                    Assert.AreEqual(0f, profile.WingSwayAmplitudeDeg, FloatTolerance, $"{def.Id} wing sway must be 0.");
                    Assert.Greater(profile.EmissivePulseSpeed, 0f, $"{def.Id} pulse speed must be > 0.");
                    Assert.LessOrEqual(profile.EmissivePulseSpeed, 2.2f, $"{def.Id} pulse speed must be calm (<= 2.2).");
                    Assert.Greater(profile.EmissivePulseMin, 0f);
                    Assert.LessOrEqual(profile.EmissivePulseMin, profile.EmissivePulseMax);
                    Assert.LessOrEqual(profile.EmissivePulseMax, 1.25f);
                }
                else
                {
                    creatureProfiles++;
                    Assert.IsFalse(profile.IsHoverVehicle, $"{def.Id} creature profile must set IsHoverVehicle=false.");
                    Assert.Greater(profile.LocomotionBobAmplitude, 0f, $"{def.Id} creature bob must stay expressive.");
                    Assert.Greater(profile.StridePitchDeg, 0f, $"{def.Id} creature stride pitch must stay expressive.");
                    Assert.Greater(profile.WingSwayAmplitudeDeg, 0f, $"{def.Id} creature wing sway must stay expressive.");
                }
            }

            Assert.AreEqual(3, vehicleProfiles);
            Assert.AreEqual(11, creatureProfiles);
        }

        [Test]
        public void MountCatalog_HoverVehicles_HaveRefinedMaxTiltDegrees()
        {
            Assert.AreEqual(14, MountCatalog.All.Count);

            for (int i = 0; i < HoverVehicleIds.Length; i++)
            {
                string id = HoverVehicleIds[i];
                MountDefinition def = MountCatalog.Get(id);
                Assert.IsNotNull(def, $"Missing HoverVehicle definition: {id}");
                Assert.AreEqual(MountArchetype.HoverVehicle, def.Archetype, $"{id} must be HoverVehicle.");
                Assert.Greater(def.MaxTiltDegrees, 0f, $"{id} MaxTiltDegrees must be positive.");
                Assert.LessOrEqual(def.MaxTiltDegrees, 10.5f, $"{id} MaxTiltDegrees must be <= 10.5 deg.");
            }
        }

        [Test]
        public void MotionAndVfxCatalogSources_ArePureLfWithZeroForbiddenUnicodeGlyphs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string motionRulesPath = Path.Combine(assetsRoot, "Scripts", "Core", "Mounts", "HoverVehicleMotionRules.cs");
            string vfxCatalogPath = Path.Combine(assetsRoot, "Scripts", "Core", "Mounts", "MountVfxProfileCatalog.cs");

            AssertFilePureLfAndNoForbiddenGlyphs(motionRulesPath, "HoverVehicleMotionRules.cs");
            AssertFilePureLfAndNoForbiddenGlyphs(vfxCatalogPath, "MountVfxProfileCatalog.cs");
        }
    }
}
