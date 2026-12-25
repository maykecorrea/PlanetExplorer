using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Semantic asset category for shared planetary DriveKit environment catalogs (Fases 3-10 + Epilogue).
    /// Pure C# 9.0 (no UnityEngine dependency).
    /// </summary>
    public enum PlanetaryDriveAssetCategory
    {
        Landmark,
        BossArena,
        Architecture,
        RockCliff,
        WaterBridge,
        Flora,
        Tree,
        Crystal,
        WreckIndustrial,
        PropClutter,
        CustomHero
    }

    /// <summary>
    /// Immutable specification mapping a planetary environment asset (Drive kit or custom Blender sculpt)
    /// to its full path relative to Unity <c>Resources/</c>, supporting clean cross-phase reuse without duplication.
    /// Pure C# 9.0 (no UnityEngine dependency).
    /// </summary>
    public readonly struct PlanetaryDriveAssetSpec
    {
        public readonly string Id;
        public readonly string ResourcePath;
        public readonly string SourceName;
        public readonly PlanetaryDriveAssetCategory Category;
        public readonly float NominalHeightMeters;
        public readonly bool IsCustomSculpt;
        public readonly bool IsSmallFlora;

        public PlanetaryDriveAssetSpec(
            string id,
            string resourcePath,
            string sourceName,
            PlanetaryDriveAssetCategory category,
            float nominalHeightMeters,
            bool isCustomSculpt = false,
            bool isSmallFlora = false)
        {
            Id = id ?? string.Empty;
            ResourcePath = resourcePath ?? string.Empty;
            SourceName = sourceName ?? string.Empty;
            Category = category;
            NominalHeightMeters = IsFinitePositive(nominalHeightMeters) ? nominalHeightMeters : 1f;
            IsCustomSculpt = isCustomSculpt;
            IsSmallFlora = isSmallFlora;
        }

        public override string ToString()
        {
            return Id
                + " [" + Category + ", "
                + NominalHeightMeters.ToString("0.##") + "m"
                + (IsCustomSculpt ? ", custom" : string.Empty)
                + (IsSmallFlora ? ", smallFlora" : string.Empty)
                + "] -> " + ResourcePath;
        }

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }
    }

    /// <summary>
    /// Normalized 6-layer terrain soil splat sample plus surface wetness and emissive masks.
    /// Pure C# 9.0 (no UnityEngine dependency).
    /// </summary>
    public struct PlanetarySoilSample
    {
        public float W0;
        public float W1;
        public float W2;
        public float W3;
        public float W4;
        public float W5;
        public float Wetness01;
        public float Emissive01;

        public static PlanetarySoilSample CreateNormalized(
            float w0,
            float w1,
            float w2,
            float w3,
            float w4,
            float w5,
            float wetness01 = 0f,
            float emissive01 = 0f)
        {
            float c0 = ClampNonNegativeFinite(w0);
            float c1 = ClampNonNegativeFinite(w1);
            float c2 = ClampNonNegativeFinite(w2);
            float c3 = ClampNonNegativeFinite(w3);
            float c4 = ClampNonNegativeFinite(w4);
            float c5 = ClampNonNegativeFinite(w5);

            float sum = c0 + c1 + c2 + c3 + c4 + c5;
            PlanetarySoilSample sample;
            if (float.IsNaN(sum) || float.IsInfinity(sum) || sum <= 1e-6f)
            {
                sample.W0 = 1f;
                sample.W1 = 0f;
                sample.W2 = 0f;
                sample.W3 = 0f;
                sample.W4 = 0f;
                sample.W5 = 0f;
            }
            else
            {
                float inv = 1f / sum;
                sample.W0 = c0 * inv;
                sample.W1 = c1 * inv;
                sample.W2 = c2 * inv;
                sample.W3 = c3 * inv;
                sample.W4 = c4 * inv;
                sample.W5 = c5 * inv;
            }

            sample.Wetness01 = Clamp01Finite(wetness01);
            sample.Emissive01 = Clamp01Finite(emissive01);
            return sample;
        }

        private static float ClampNonNegativeFinite(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                return 0f;
            return value;
        }

        private static float Clamp01Finite(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                return 0f;
            if (value >= 1f)
                return 1f;
            return value;
        }
    }
}
