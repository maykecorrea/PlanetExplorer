using System;

namespace PlanetDiscover.Core.Mounts
{
    /// <summary>
    /// Pure-Core luxury anti-gravity hover-bike motion rules for HoverVehicle mounts.
    /// Zero UnityEngine dependencies.
    /// </summary>
    public static class HoverVehicleMotionRules
    {
        public const float GroundGlideAmplitudeMeters = 0.025f;
        public const float FlightGlideAmplitudeMeters = 0.055f;
        public const float GroundGlideFrequencyRadPerSec = 0.95f;
        public const float FlightGlideFrequencyRadPerSec = 0.72f;

        public const float ShowcaseGroundGlideAmplitudeMeters = 0.022f;
        public const float ShowcaseFlightGlideAmplitudeMeters = 0.045f;

        public const float GroundMaxBankDeg = 6.0f;
        public const float FlightMaxBankDeg = 10.0f;
        public const float YawRateToBankFactor = 0.08f;

        public const float GroundCruisePitchDeg = 1.5f;
        public const float FlightCruisePitchDeg = 0.0f;
        public const float TakeoffPitchLimitDeg = -2.5f;
        public const float LandingPitchLimitDeg = 1.5f;
        public const float VerticalVelocityPitchFactor = 0.35f;

        public const float YawRateSmoothSpeed = 7.5f;
        public const float RollDampingSpeed = 5.5f;
        public const float PitchDampingSpeed = 5.0f;

        public const float HaloMaxGimbalWobbleDeg = 1.2f;
        public const float HaloVerticalBobMeters = 0.0f;

        public const float ThrusterFlickerAmplitude = 0.04f;
        public const float LightPulseAmplitude = 0.04f;

        public const float WindRibbonMaxYawDeg = 1.2f;
        public const float WindRibbonMaxPitchDeg = 0.8f;

        public static bool IsHoverVehicle(MountDefinition def)
        {
            return def != null && def.Archetype == MountArchetype.HoverVehicle;
        }

        public static float ComputeGlideFrequency(float flightBlend)
        {
            float blend = Clamp01(flightBlend);
            return Lerp(GroundGlideFrequencyRadPerSec, FlightGlideFrequencyRadPerSec, blend);
        }

        public static float ComputeGlideOffsetMeters(float phaseRad, float flightBlend)
        {
            if (!IsFinite(phaseRad))
            {
                return 0f;
            }

            float blend = Clamp01(flightBlend);
            float amplitude = Lerp(GroundGlideAmplitudeMeters, FlightGlideAmplitudeMeters, blend);
            double raw = Math.Sin(phaseRad) * amplitude;
            return Clamp((float)raw, -amplitude, amplitude);
        }

        public static float ComputeShowcaseGlideOffsetMeters(float timeSeconds, float flightBlend)
        {
            if (!IsFinite(timeSeconds))
            {
                return 0f;
            }

            float blend = Clamp01(flightBlend);
            float frequency = ComputeGlideFrequency(blend);
            float amplitude = Lerp(ShowcaseGroundGlideAmplitudeMeters, ShowcaseFlightGlideAmplitudeMeters, blend);
            double phase = (double)timeSeconds * frequency;
            if (double.IsNaN(phase) || double.IsInfinity(phase))
            {
                return 0f;
            }

            double raw = Math.Sin(phase) * amplitude;
            return Clamp((float)raw, -amplitude, amplitude);
        }

        public static float StepSmoothedYawRate(float current, float rawYawRateDegPerSec, float dt)
        {
            float safeCurrent = SanitizeFinite(current);
            float safeTarget = SanitizeFinite(rawYawRateDegPerSec);
            return ExpSmooth(safeCurrent, safeTarget, YawRateSmoothSpeed, dt);
        }

        public static float ComputeTargetBankDeg(float smoothedYawRateDegPerSec, float flightBlend, float maxTiltDeg)
        {
            float safeYawRate = SanitizeFinite(smoothedYawRateDegPerSec);
            float blend = Clamp01(flightBlend);
            float modeLimit = Lerp(GroundMaxBankDeg, FlightMaxBankDeg, blend);
            float definitionLimit = IsFinite(maxTiltDeg) && maxTiltDeg > 0f ? maxTiltDeg : modeLimit;
            float limit = definitionLimit < modeLimit ? definitionLimit : modeLimit;
            double raw = -(double)safeYawRate * YawRateToBankFactor;
            if (double.IsNaN(raw))
            {
                return 0f;
            }

            return Clamp((float)raw, -limit, limit);
        }

        public static float ComputeTargetPitchDeg(float speedNorm, float flightBlend, float verticalVelocityMps)
        {
            float safeSpeedNorm = Clamp01(speedNorm);
            float blend = Clamp01(flightBlend);
            float safeVerticalVelocity = SanitizeFinite(verticalVelocityMps);

            float cruisePitch = Lerp(GroundCruisePitchDeg, FlightCruisePitchDeg, blend) * safeSpeedNorm;
            double rawVerticalPitch = -(double)safeVerticalVelocity * VerticalVelocityPitchFactor;
            float verticalPitch = double.IsNaN(rawVerticalPitch)
                ? 0f
                : Clamp((float)rawVerticalPitch, TakeoffPitchLimitDeg, LandingPitchLimitDeg);

            return Clamp(cruisePitch + verticalPitch, TakeoffPitchLimitDeg, LandingPitchLimitDeg);
        }

        public static float ExpSmooth(float current, float target, float speed, float dt)
        {
            if (!IsFinite(target))
            {
                return SanitizeFinite(current);
            }

            if (!IsFinite(current))
            {
                return target;
            }

            if (!IsFinite(dt) || dt <= 0f || !IsFinite(speed) || speed <= 0f)
            {
                return current;
            }

            double exponent = -(double)speed * (double)dt;
            double alpha = 1.0 - Math.Exp(exponent);
            if (double.IsNaN(alpha) || alpha <= 0.0)
            {
                return current;
            }

            if (alpha >= 1.0)
            {
                return target;
            }

            double blended = (double)current + ((double)target - (double)current) * alpha;
            if (double.IsNaN(blended) || double.IsInfinity(blended))
            {
                return target;
            }

            float result = (float)blended;
            return IsFinite(result) ? result : target;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float SanitizeFinite(float value)
        {
            return IsFinite(value) ? value : 0f;
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value))
            {
                return (min <= 0f && max >= 0f) ? 0f : min;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }
}
