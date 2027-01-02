using System;

namespace PlanetDiscover.Core.Mounts
{
    /// <summary>
    /// Minimal immutable 3D vector for pure-Core mount IK math with zero engine dependencies.
    /// </summary>
    public readonly struct MountVec3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public MountVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float SqrMagnitude => X * X + Y * Y + Z * Z;

        public float Magnitude => (float)Math.Sqrt(SqrMagnitude);

        public bool IsFinite => IsFiniteFloat(X) && IsFiniteFloat(Y) && IsFiniteFloat(Z);

        public static MountVec3 operator +(MountVec3 a, MountVec3 b)
        {
            return new MountVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static MountVec3 operator -(MountVec3 a, MountVec3 b)
        {
            return new MountVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static MountVec3 operator *(MountVec3 a, float s)
        {
            return new MountVec3(a.X * s, a.Y * s, a.Z * s);
        }

        public static MountVec3 operator *(float s, MountVec3 a)
        {
            return new MountVec3(a.X * s, a.Y * s, a.Z * s);
        }

        public static float Dot(MountVec3 a, MountVec3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static MountVec3 Cross(MountVec3 a, MountVec3 b)
        {
            return new MountVec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public MountVec3 Normalized(MountVec3 fallback)
        {
            if (!IsFinite)
            {
                return fallback;
            }

            float sqrMag = SqrMagnitude;
            if (!IsFiniteFloat(sqrMag) || sqrMag <= 1e-10f)
            {
                return fallback;
            }

            float invMag = 1f / (float)Math.Sqrt(sqrMag);
            if (!IsFiniteFloat(invMag))
            {
                return fallback;
            }

            return new MountVec3(X * invMag, Y * invMag, Z * invMag);
        }

        private static bool IsFiniteFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }

    /// <summary>
    /// Analytic two-bone arm IK solution output.
    /// </summary>
    public readonly struct TwoBoneArmIkResult
    {
        public readonly bool Solved;
        public readonly MountVec3 ElbowPosition;
        public readonly MountVec3 UpperArmDirection;
        public readonly MountVec3 ForeArmDirection;
        public readonly float ClampedTargetDistance;
        public readonly float ResidualErrorMeters;

        public TwoBoneArmIkResult(
            bool solved,
            MountVec3 elbowPosition,
            MountVec3 upperArmDirection,
            MountVec3 foreArmDirection,
            float clampedTargetDistance,
            float residualErrorMeters)
        {
            Solved = solved;
            ElbowPosition = elbowPosition;
            UpperArmDirection = upperArmDirection;
            ForeArmDirection = foreArmDirection;
            ClampedTargetDistance = clampedTargetDistance;
            ResidualErrorMeters = residualErrorMeters;
        }
    }

    /// <summary>
    /// Pure C# 9.0 analytic solver for mount handlebar wrist targeting, forward lean assist,
    /// and two-bone arm inverse kinematics.
    /// </summary>
    public static class MountHandGripIkSolver
    {
        public static MountVec3 ComputeWristTargetFromPalmGrip(
            MountVec3 palmGripPos,
            MountVec3 handForwardDir,
            float palmOffsetMeters)
        {
            float offset = Clamp(IsFinite(palmOffsetMeters) ? palmOffsetMeters : 0.045f, 0.02f, 0.075f);
            MountVec3 fwd = handForwardDir.Normalized(new MountVec3(0f, 0f, 1f));
            return palmGripPos - fwd * offset;
        }

        public static float ComputeExtraForwardLeanDeg(
            float currentLeanDeg,
            float maxAllowedLeanDeg,
            float hipsToShoulderHeightMeters,
            float shoulderHalfWidthMeters,
            float hipsToWristDeltaY,
            float hipsToWristDeltaZ,
            float wristHalfWidthMeters,
            float maxArmLengthMeters,
            float comfortReachRatio = 0.94f)
        {
            if (!IsFinite(currentLeanDeg) ||
                !IsFinite(maxAllowedLeanDeg) ||
                !IsFinite(hipsToShoulderHeightMeters) ||
                !IsFinite(shoulderHalfWidthMeters) ||
                !IsFinite(hipsToWristDeltaY) ||
                !IsFinite(hipsToWristDeltaZ) ||
                !IsFinite(wristHalfWidthMeters) ||
                !IsFinite(maxArmLengthMeters) ||
                !IsFinite(comfortReachRatio))
            {
                return 0f;
            }

            if (hipsToShoulderHeightMeters <= 0f || maxArmLengthMeters <= 0f || comfortReachRatio <= 0f)
            {
                return 0f;
            }

            if (maxAllowedLeanDeg <= currentLeanDeg)
            {
                return 0f;
            }

            float targetDist = maxArmLengthMeters * Clamp(comfortReachRatio, 0.50f, 0.998f);
            float dx = wristHalfWidthMeters - shoulderHalfWidthMeters;

            for (float lean = currentLeanDeg; lean < maxAllowedLeanDeg; lean += 0.5f)
            {
                double rad = lean * (Math.PI / 180.0);
                float shY = hipsToShoulderHeightMeters * (float)Math.Cos(rad);
                float shZ = hipsToShoulderHeightMeters * (float)Math.Sin(rad);
                float dy = hipsToWristDeltaY - shY;
                float dz = hipsToWristDeltaZ - shZ;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (dist <= targetDist)
                {
                    return Math.Max(0f, lean - currentLeanDeg);
                }
            }

            {
                double rad = maxAllowedLeanDeg * (Math.PI / 180.0);
                float shY = hipsToShoulderHeightMeters * (float)Math.Cos(rad);
                float shZ = hipsToShoulderHeightMeters * (float)Math.Sin(rad);
                float dy = hipsToWristDeltaY - shY;
                float dz = hipsToWristDeltaZ - shZ;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (dist <= targetDist)
                {
                    return Math.Max(0f, maxAllowedLeanDeg - currentLeanDeg);
                }
            }

            return Math.Max(0f, maxAllowedLeanDeg - currentLeanDeg);
        }

        public static TwoBoneArmIkResult SolveTwoBoneArmIk(
            MountVec3 shoulderPos,
            MountVec3 wristTargetPos,
            float upperArmLength,
            float foreArmLength,
            MountVec3 poleHintDir)
        {
            if (!shoulderPos.IsFinite ||
                !wristTargetPos.IsFinite ||
                !IsFinite(upperArmLength) ||
                !IsFinite(foreArmLength) ||
                upperArmLength <= 1e-4f ||
                foreArmLength <= 1e-4f)
            {
                return new TwoBoneArmIkResult(
                    false,
                    new MountVec3(0f, 0f, 0f),
                    new MountVec3(0f, 0f, 0f),
                    new MountVec3(0f, 0f, 0f),
                    0f,
                    0f);
            }

            MountVec3 delta = wristTargetPos - shoulderPos;
            float dRaw = delta.Magnitude;
            if (!IsFinite(dRaw))
            {
                return new TwoBoneArmIkResult(
                    false,
                    new MountVec3(0f, 0f, 0f),
                    new MountVec3(0f, 0f, 0f),
                    new MountVec3(0f, 0f, 0f),
                    0f,
                    0f);
            }

            float minD = Math.Abs(upperArmLength - foreArmLength) + 0.005f;
            float maxD = (upperArmLength + foreArmLength) * 0.998f;
            if (maxD < minD)
            {
                maxD = minD;
            }

            float d = Clamp(dRaw, minD, maxD);
            MountVec3 fallbackDir = new MountVec3(0f, 0f, 1f);
            MountVec3 targetDir = dRaw > 1e-5f ? (delta * (1f / dRaw)) : fallbackDir;

            float cosAlpha = Clamp(
                (upperArmLength * upperArmLength + d * d - foreArmLength * foreArmLength) / (2f * upperArmLength * d),
                -1f,
                1f);
            float sinAlpha = (float)Math.Sqrt(Math.Max(0f, 1f - cosAlpha * cosAlpha));

            MountVec3 safePole = poleHintDir.IsFinite ? poleHintDir : new MountVec3(0f, 0f, 0f);
            MountVec3 bendProj = safePole - targetDir * MountVec3.Dot(safePole, targetDir);
            if (!bendProj.IsFinite || bendProj.SqrMagnitude < 1e-8f)
            {
                MountVec3 refAxis = Math.Abs(targetDir.Y) < 0.9f
                    ? new MountVec3(0f, 1f, 0f)
                    : new MountVec3(1f, 0f, 0f);
                bendProj = MountVec3.Cross(targetDir, refAxis);
            }

            MountVec3 bendDir = bendProj.Normalized(new MountVec3(0f, -1f, 0f));

            MountVec3 elbowPos = shoulderPos + targetDir * (upperArmLength * cosAlpha) + bendDir * (upperArmLength * sinAlpha);
            MountVec3 upperArmDir = (elbowPos - shoulderPos).Normalized(targetDir);
            MountVec3 clampedTarget = shoulderPos + targetDir * d;
            MountVec3 foreArmDir = (clampedTarget - elbowPos).Normalized(targetDir);
            MountVec3 solvedHandPos = shoulderPos + upperArmDir * upperArmLength + foreArmDir * foreArmLength;
            float residual = (wristTargetPos - solvedHandPos).Magnitude;

            return new TwoBoneArmIkResult(true, elbowPos, upperArmDir, foreArmDir, d, residual);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }
    }
}
