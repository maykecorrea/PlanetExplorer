using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Self-consistent astrophysical profile for a celestial body in the solar system.
    /// Derived quantities (radius, surface gravity, escape velocity, retrograde flag)
    /// are computed from mass and bulk density so all values agree physically.
    /// </summary>
    [Serializable]
    public struct PlanetRealPhysicalProfile
    {
        public string BodyId;
        public float MassEarthUnits;
        public float BulkDensityGPerCm3;
        public float RealRadiusEarthUnits;
        public float RealSurfaceGravityG;
        public float EscapeVelocityKmPerSec;
        public float RotationPeriodHours;
        public float CloudDifferentialMultiplier;
        public float AxialTiltDeg;
        public float LongitudeOfAscendingNodeDeg;
        public float ArgumentOfPeriapsisDeg;
        public bool IsRetrograde;
        public float MagneticDipoleTiltDeg;
        public float MagneticFieldGauss;
        public CelestialGravityClass GravityClass;
    }

    /// <summary>
    /// Single source of truth for astrophysical body profiles, spin/cloud differential rates,
    /// unified Keplerian angular motion, Hill spheres, vis-viva orbital speeds, Kepler's equation
    /// solver, and proper SO(3) 3D perifocal-to-ecliptic orbital evaluation.
    /// Pure Core C# 9.0 with zero UnityEngine dependency.
    /// </summary>
    public static class PlanetOrbitalPhysicsCatalog
    {
        public const float SunMassEarthUnits = 333000f;
        public const float EarthSiderealRotationHours = 23.9345f;
        public const float EarthReferenceVisualSpinDegPerSec = 9.0f;
        public const float EarthEscapeVelocityKmPerSec = 11.186f;
        public const float EarthBulkDensityGPerCm3 = 5.514f;
        public const float UnifiedKeplerSpeedFactor = 0.14f;
        public const float DefaultOrbitalMotionScale = 2.5f;
        public const float ReferenceEarthSemiMajorMeters = 3335.2f;
        public const double EarthMeanOrbitalVelocityKmPerSec = 29.78;
        public const double EarthYearDays = 365.256;
        public const double AuKilometers = 149597870.7;

        private const double TwoPi = Math.PI * 2.0;
        private const double DegToRad = Math.PI / 180.0;
        private const double MaxEccentricity = 0.99;
        private const float MinCloudDifferential = 1.05f;
        private const float MaxVisualSpinDegPerSec = 45f;
        private const float GoldenAngleDeg = 137.507764f;
        private const float ArgumentAngleStepDeg = 149.116882f;

        private static readonly Dictionary<string, PlanetRealPhysicalProfile> ExplicitProfiles = BuildExplicitProfiles();

        private static Dictionary<string, PlanetRealPhysicalProfile> BuildExplicitProfiles()
        {
            var map = new Dictionary<string, PlanetRealPhysicalProfile>(StringComparer.OrdinalIgnoreCase);

            // Central Star
            Add(map, BuildProfile(
                "sun_helios_anu",
                massEarth: 333000f,
                bulkDensityGPerCm3: 1.408f,
                rotationPeriodHours: 609.12f,
                cloudDiffMultiplier: 1.08f,
                axialTiltDeg: 7.25f,
                ascNodeDeg: 0.0f,
                argPeriDeg: 0.0f,
                magDipoleTiltDeg: 7.25f,
                magFieldGauss: 2400f,
                gravityClass: CelestialGravityClass.SolarStar));

            // Campaign Planets (11 canonical worlds; Omega/omega spread via coprime steps)
            Add(map, BuildIndexed("planet_terra_verde",   0,   1.00f, 5.514f,  23.9345f, 1.22f, 23.4f, 11.5f,   0.95f, CelestialGravityClass.Terrestrial));
            Add(map, BuildIndexed("planet_oceania",       1,   1.48f, 4.65f,   20.8f,    1.24f, 19.2f, 14.0f,   1.55f, CelestialGravityClass.Terrestrial));
            Add(map, BuildIndexed("planet_cristal",       2,   2.25f, 5.85f,   18.6f,    1.14f, 14.5f,  9.2f,   2.75f, CelestialGravityClass.Terrestrial));
            Add(map, BuildIndexed("planet_vulcan",        3,   5.40f, 5.24f,  -88.0f,    1.16f,  2.6f, 16.5f,   7.20f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("planet_duna",          4,   0.52f, 3.93f,   38.5f,    1.12f, 25.2f,  6.0f,   0.28f, CelestialGravityClass.LowMassDwarf));
            Add(map, BuildIndexed("planet_khardun",       5,   4.80f, 5.72f,   22.4f,    1.12f, 16.8f, 13.8f,   6.10f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("planet_ferrum",        6,   8.60f, 7.10f,   19.2f,    1.10f, 11.3f, 19.0f,  13.80f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("planet_vyr",           7,   1.72f, 5.12f,   21.6f,    1.22f, 22.1f, 10.4f,   1.88f, CelestialGravityClass.Terrestrial));
            Add(map, BuildIndexed("planet_fenda",         8,   0.38f, 3.52f,   52.0f,    1.10f, 31.4f, 24.0f,   0.18f, CelestialGravityClass.LowMassDwarf));
            Add(map, BuildIndexed("planet_eclipse",       9,  44.00f, 1.58f,   15.8f,    1.28f, 34.0f, 28.0f,  49.50f, CelestialGravityClass.IceGiant));
            Add(map, BuildIndexed("planet_anu_core",     10,  12.40f, 6.20f,   16.5f,    1.18f, 18.2f, 15.2f,  17.50f, CelestialGravityClass.SuperEarth));

            // Extra Cosmos Planets (15 worlds, culminating in Jupiter Tita)
            Add(map, BuildIndexed("cosmos_planet_12",    11,   1.25f, 5.40f,   24.8f,    1.20f, 21.5f,  8.0f,   1.20f, CelestialGravityClass.Terrestrial));
            Add(map, BuildIndexed("cosmos_planet_13",    12,  26.00f, 1.64f,   16.8f,    1.28f, 28.5f, 12.5f,  31.00f, CelestialGravityClass.IceGiant));
            Add(map, BuildIndexed("cosmos_planet_14",    13,   6.80f, 5.95f,   21.2f,    1.12f, 13.4f, 17.0f,   8.90f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("cosmos_planet_15",    14,   5.80f, 5.45f,   22.8f,    1.18f, 19.8f, 21.5f,   7.40f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("cosmos_planet_16",    15,   0.45f, 3.62f,   49.0f,    1.10f, 27.6f, 26.0f,   0.22f, CelestialGravityClass.LowMassDwarf));
            Add(map, BuildIndexed("cosmos_planet_17",    16,  96.00f, 0.69f,   11.8f,    1.38f, 26.7f,  8.0f,  78.00f, CelestialGravityClass.GasGiant));
            Add(map, BuildIndexed("cosmos_planet_18",    17,  18.50f, 1.38f,   17.6f,    1.28f, 32.4f, 12.5f,  22.00f, CelestialGravityClass.IceGiant));
            Add(map, BuildIndexed("cosmos_planet_19",    18,   7.50f, 6.40f,   20.1f,    1.14f, 15.2f, 17.0f,  10.40f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("cosmos_planet_20",    19,   1.90f, 5.08f,   25.4f,    1.22f, 20.6f, 21.5f,   2.10f, CelestialGravityClass.Terrestrial));
            Add(map, BuildIndexed("cosmos_planet_21",    20,   0.68f, 3.95f,   42.5f,    1.12f, 23.9f, 26.0f,   0.42f, CelestialGravityClass.LowMassDwarf));
            Add(map, BuildIndexed("cosmos_planet_22",    21,  32.00f, 1.48f,   16.1f,    1.28f, 36.8f,  8.0f,  38.50f, CelestialGravityClass.IceGiant));
            Add(map, BuildIndexed("cosmos_planet_23",    22,   4.20f, 5.32f,   26.2f,    1.12f, 12.8f, 12.5f,   4.90f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("cosmos_planet_24",    23, 118.00f, 0.88f,   11.2f,    1.38f, 22.3f, 17.0f,  92.00f, CelestialGravityClass.GasGiant));
            Add(map, BuildIndexed("cosmos_planet_25",    24, 154.00f, 0.94f,   10.66f,   1.38f, 17.4f, 21.5f, 118.00f, CelestialGravityClass.GasGiant));
            Add(map, BuildIndexed("cosmos_planet_jupiter", 25, 318.00f, 1.326f, 9.93f,   1.38f,  3.13f, 9.6f, 185.00f, CelestialGravityClass.TitanicGasGiant));

            // Secret Planet & Orbital Hubs
            Add(map, BuildIndexed("planet_secret_aether",     26, 6.40f, 5.65f, 19.5f, 1.20f, 18.5f, 14.5f, 14.50f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("hub_aurea_nexo",           27, 2.85f, 5.25f, 35.0f, 1.22f, 12.0f,  6.5f,  3.40f, CelestialGravityClass.SuperEarth));
            Add(map, BuildIndexed("hub_planetary_mothership", 28, 0.45f, 4.20f, 48.0f, 1.12f,  4.0f,  4.0f,  0.65f, CelestialGravityClass.Terrestrial));

            return map;
        }

        private static void Add(Dictionary<string, PlanetRealPhysicalProfile> map, PlanetRealPhysicalProfile profile)
        {
            map[profile.BodyId] = profile;
        }

        private static PlanetRealPhysicalProfile BuildIndexed(
            string bodyId,
            int spreadIndex,
            float massEarth,
            float bulkDensityGPerCm3,
            float rotationPeriodHours,
            float cloudDiffMultiplier,
            float axialTiltDeg,
            float magDipoleTiltDeg,
            float magFieldGauss,
            CelestialGravityClass gravityClass)
        {
            float ascNodeDeg = WrapDeg(12.0f + spreadIndex * GoldenAngleDeg);
            float argPeriDeg = WrapDeg(102.9f + spreadIndex * ArgumentAngleStepDeg);
            return BuildProfile(
                bodyId,
                massEarth,
                bulkDensityGPerCm3,
                rotationPeriodHours,
                cloudDiffMultiplier,
                axialTiltDeg,
                ascNodeDeg,
                argPeriDeg,
                magDipoleTiltDeg,
                magFieldGauss,
                gravityClass);
        }

        private static PlanetRealPhysicalProfile BuildProfile(
            string bodyId,
            float massEarth,
            float bulkDensityGPerCm3,
            float rotationPeriodHours,
            float cloudDiffMultiplier,
            float axialTiltDeg,
            float ascNodeDeg,
            float argPeriDeg,
            float magDipoleTiltDeg,
            float magFieldGauss,
            CelestialGravityClass gravityClass)
        {
            double safeMass = IsFinite(massEarth) && massEarth > 0.01f ? massEarth : 1.0;
            double safeDensity = IsFinite(bulkDensityGPerCm3) && bulkDensityGPerCm3 > 0.1f ? bulkDensityGPerCm3 : EarthBulkDensityGPerCm3;
            double relDensity = safeDensity / EarthBulkDensityGPerCm3;
            double radiusEarth = Math.Pow(safeMass / relDensity, 1.0 / 3.0);
            if (!IsFinite(radiusEarth) || radiusEarth < 0.05) radiusEarth = 0.05;

            double surfaceG = safeMass / (radiusEarth * radiusEarth);
            if (!IsFinite(surfaceG) || surfaceG < 0.1) surfaceG = 0.1;

            double escapeVel = EarthEscapeVelocityKmPerSec * Math.Sqrt(safeMass / radiusEarth);
            if (!IsFinite(escapeVel) || escapeVel < 0.1) escapeVel = 0.1;

            float safeRot = IsFinite(rotationPeriodHours) ? rotationPeriodHours : EarthSiderealRotationHours;
            float safeCloudMult = IsFinite(cloudDiffMultiplier) ? Math.Max(MinCloudDifferential, cloudDiffMultiplier) : MinCloudDifferential;
            float safeTilt = IsFinite(axialTiltDeg) ? Clamp(axialTiltDeg, 0f, 90f) : 0f;
            float safeDipole = IsFinite(magDipoleTiltDeg) ? Clamp(magDipoleTiltDeg, 0f, 90f) : 0f;
            float safeMag = IsFinite(magFieldGauss) && magFieldGauss >= 0f ? magFieldGauss : 0f;

            return new PlanetRealPhysicalProfile
            {
                BodyId = bodyId ?? string.Empty,
                MassEarthUnits = (float)safeMass,
                BulkDensityGPerCm3 = (float)safeDensity,
                RealRadiusEarthUnits = (float)radiusEarth,
                RealSurfaceGravityG = (float)surfaceG,
                EscapeVelocityKmPerSec = (float)escapeVel,
                RotationPeriodHours = safeRot,
                CloudDifferentialMultiplier = safeCloudMult,
                AxialTiltDeg = safeTilt,
                LongitudeOfAscendingNodeDeg = WrapDeg(ascNodeDeg),
                ArgumentOfPeriapsisDeg = WrapDeg(argPeriDeg),
                IsRetrograde = safeRot < 0f,
                MagneticDipoleTiltDeg = safeDipole,
                MagneticFieldGauss = safeMag,
                GravityClass = gravityClass
            };
        }

        /// <summary>
        /// Looks up the explicit astrophysical profile for a body ID (with alias fallback by ID/name
        /// and deterministic fallback synthesis for unknown procedural bodies).
        /// </summary>
        public static PlanetRealPhysicalProfile GetProfile(
            string bodyId,
            string name = null,
            CelestialGravityClass fallbackClass = CelestialGravityClass.Terrestrial,
            float fallbackMassEarth = 1.0f,
            float fallbackMagGauss = 1.0f,
            int fallbackIndex = 0)
        {
            string id = (bodyId ?? string.Empty).Trim().ToLowerInvariant();
            if (id.Length > 0 && ExplicitProfiles.TryGetValue(id, out var exact))
                return exact;

            string nm = (name ?? string.Empty).Trim().ToLowerInvariant();
            if (TryResolveAliasKey(id, nm, out string aliasKey) && ExplicitProfiles.TryGetValue(aliasKey, out var aliased))
            {
                if (id.Length > 0)
                    aliased.BodyId = id;
                return aliased;
            }

            return BuildFallbackProfile(bodyId, fallbackClass, fallbackMassEarth, fallbackMagGauss, fallbackIndex);
        }

        private static bool TryResolveAliasKey(string id, string nm, out string key)
        {
            string nmNorm = StripDiacritics(nm);
            // Check exact-distinguishing tokens before broad substrings so IDs never cross-match
            // (e.g. planet_secret_aether vs planet_cristal, sun_helios_anu vs planet_anu_core).
            if (id == "sun_helios_anu" || id.Contains("helios")) { key = "sun_helios_anu"; return true; }
            if (id.Contains("secret_aether") || nmNorm.Contains("santuario do eter")) { key = "planet_secret_aether"; return true; }
            if (id.Contains("mothership") || nm.Contains("nave-mae") || nm.Contains("nave mae")) { key = "hub_planetary_mothership"; return true; }
            if (id.Contains("aurea") || nm.Contains("aurea-nexo")) { key = "hub_aurea_nexo"; return true; }
            if (id.Contains("jupiter") || nm.Contains("jupiter")) { key = "cosmos_planet_jupiter"; return true; }
            if (id.Contains("terra") || nm.Contains("terra nova")) { key = "planet_terra_verde"; return true; }
            if (id.Contains("oceania") || nm.Contains("oceania")) { key = "planet_oceania"; return true; }
            if (id.Contains("cristal") || nm.Contains("aetherion")) { key = "planet_cristal"; return true; }
            if (id.Contains("vulcan") || id.Contains("pyros") || nm.Contains("pyros")) { key = "planet_vulcan"; return true; }
            if (id.Contains("khardun") || id.Contains("khar_dun") || nm.Contains("khar-d")) { key = "planet_khardun"; return true; }
            if (id.Contains("duna") || id.Contains("kharak") || nm.Contains("miragem")) { key = "planet_duna"; return true; }
            if (id.Contains("ferrum") || nm.Contains("ferrum")) { key = "planet_ferrum"; return true; }
            if (id.Contains("vyr") || nm.Contains("selva de vyr")) { key = "planet_vyr"; return true; }
            if (id.Contains("fenda") || id.Contains("destro") || nm.Contains("fenda")) { key = "planet_fenda"; return true; }
            if (id.Contains("eclipse") || nm.Contains("eclipse")) { key = "planet_eclipse"; return true; }
            if (id.Contains("anu_core") || id.Contains("vael") || nm.Contains("coracao de anu") || nm.Contains("vael")) { key = "planet_anu_core"; return true; }

            key = null;
            return false;
        }

        private static string StripDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            string decomposed = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char c = decomposed[i];
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static PlanetRealPhysicalProfile BuildFallbackProfile(
            string bodyId,
            CelestialGravityClass fallbackClass,
            float fallbackMassEarth,
            float fallbackMagGauss,
            int fallbackIndex)
        {
            int idx = fallbackIndex < 0 ? 0 : fallbackIndex;
            float mass = IsFinite(fallbackMassEarth) && fallbackMassEarth > 0.05f ? fallbackMassEarth : 1.0f;
            float mag = IsFinite(fallbackMagGauss) && fallbackMagGauss >= 0f ? fallbackMagGauss : 0.42f;

            float density;
            float rotHours;
            float cloudMult;
            float tiltDeg;
            float dipoleDeg;

            switch (fallbackClass)
            {
                case CelestialGravityClass.SolarStar:
                    density = 1.408f;
                    rotHours = 609.12f;
                    cloudMult = 1.08f;
                    tiltDeg = 7.25f;
                    dipoleDeg = 7.25f;
                    break;
                case CelestialGravityClass.TitanicGasGiant:
                    density = 1.326f;
                    rotHours = 10.2f;
                    cloudMult = 1.38f;
                    tiltDeg = 4.5f;
                    dipoleDeg = 9.8f;
                    break;
                case CelestialGravityClass.GasGiant:
                    density = 0.88f;
                    rotHours = 11.4f + (idx % 3) * 0.6f;
                    cloudMult = 1.38f;
                    tiltDeg = 18.0f + (idx % 4) * 3.5f;
                    dipoleDeg = 11.0f + (idx % 4) * 2.5f;
                    break;
                case CelestialGravityClass.IceGiant:
                    density = 1.52f;
                    rotHours = 16.0f + (idx % 3) * 0.9f;
                    cloudMult = 1.28f;
                    tiltDeg = 28.5f + (idx % 4) * 2.8f;
                    dipoleDeg = 28.0f + (idx % 3) * 6.0f;
                    break;
                case CelestialGravityClass.SuperEarth:
                    density = 5.65f;
                    rotHours = 19.2f + (idx % 5) * 1.4f;
                    cloudMult = 1.16f;
                    tiltDeg = 14.0f + (idx % 5) * 2.5f;
                    dipoleDeg = 12.0f + (idx % 5) * 2.0f;
                    break;
                case CelestialGravityClass.LowMassDwarf:
                    density = 3.85f;
                    rotHours = 41.0f + (idx % 5) * 3.2f;
                    cloudMult = 1.10f;
                    tiltDeg = 22.0f + (idx % 4) * 3.0f;
                    dipoleDeg = 8.0f + (idx % 4) * 3.5f;
                    break;
                default:
                    density = 5.25f;
                    rotHours = 23.0f + (idx % 5) * 1.6f;
                    cloudMult = 1.22f;
                    tiltDeg = 18.0f + (idx % 5) * 2.2f;
                    dipoleDeg = 10.5f + (idx % 5) * 1.8f;
                    break;
            }

            float ascNodeDeg = WrapDeg(17.0f + idx * GoldenAngleDeg);
            float argPeriDeg = WrapDeg(73.0f + idx * ArgumentAngleStepDeg);

            return BuildProfile(
                bodyId ?? string.Empty,
                mass,
                density,
                rotHours,
                cloudMult,
                tiltDeg,
                ascNodeDeg,
                argPeriDeg,
                dipoleDeg,
                mag,
                fallbackClass);
        }

        /// <summary>
        /// Converts a signed sidereal rotation period in hours to visual spin speed in deg/s.
        /// Earth (23.9345 h) maps to 9.0 deg/s; negative periods preserve retrograde spin.
        /// Clamped to [-45, 45] deg/s; returns 0 if period is non-finite or |h| &lt; 0.01.
        /// </summary>
        public static float ComputeSpinDegPerSec(float rotationPeriodHours)
        {
            if (!IsFinite(rotationPeriodHours) || Math.Abs(rotationPeriodHours) < 0.01f)
                return 0f;

            double raw = (double)EarthReferenceVisualSpinDegPerSec
                * ((double)EarthSiderealRotationHours / (double)rotationPeriodHours);
            if (raw > MaxVisualSpinDegPerSec) return MaxVisualSpinDegPerSec;
            if (raw < -MaxVisualSpinDegPerSec) return -MaxVisualSpinDegPerSec;
            return (float)raw;
        }

        /// <summary>
        /// Computes atmospheric cloud shell angular velocity from surface spin and differential multiplier.
        /// Always amplifies magnitude by at least 1.05x and preserves retrograde sign.
        /// </summary>
        public static float ComputeCloudSpinDegPerSec(float surfaceSpinDegPerSec, float cloudDiffMultiplier)
        {
            if (!IsFinite(surfaceSpinDegPerSec))
                return 0f;
            float mult = IsFinite(cloudDiffMultiplier) ? Math.Max(MinCloudDifferential, cloudDiffMultiplier) : MinCloudDifferential;
            float result = surfaceSpinDegPerSec * mult;
            return IsFinite(result) ? result : 0f;
        }

        /// <summary>
        /// Two-body mass correction factor sqrt(1 + m / M_sun) for Keplerian motion.
        /// </summary>
        public static float ComputeTwoBodyFactor(float massEarthUnits, float sunMassEarthUnits = SunMassEarthUnits)
        {
            double m = IsFinite(massEarthUnits) && massEarthUnits > 0f ? massEarthUnits : 0.0;
            double ms = IsFinite(sunMassEarthUnits) && sunMassEarthUnits > 1e-6f ? sunMassEarthUnits : SunMassEarthUnits;
            double factor = Math.Sqrt(1.0 + m / ms);
            return IsFinite(factor) ? (float)factor : 1f;
        }

        /// <summary>
        /// Unified Kepler's 3rd Law mean motion (rad/s) with two-body mass correction and visual motion scale.
        /// </summary>
        public static float ComputeUnifiedAngularSpeedRadPerSec(
            float sunMu,
            float semiMajor,
            float massEarthUnits,
            float sunMassEarthUnits,
            float motionScale)
        {
            if (!IsFinite(sunMu) || sunMu <= 0f) return 0f;
            if (!IsFinite(semiMajor) || semiMajor <= 1e-3f) return 0f;

            double scale = IsFinite(motionScale) ? Math.Max(0.0, (double)motionScale) : 0.0;
            double m = IsFinite(massEarthUnits) && massEarthUnits > 0f ? massEarthUnits : 0.0;
            double ms = IsFinite(sunMassEarthUnits) && sunMassEarthUnits > 1e-6f ? sunMassEarthUnits : SunMassEarthUnits;
            double a = semiMajor;
            double n = Math.Sqrt(((double)sunMu / (a * a * a)) * (1.0 + m / ms))
                * (double)UnifiedKeplerSpeedFactor
                * scale;
            return IsFinite(n) ? (float)n : 0f;
        }

        /// <summary>
        /// Computes the gravitational Hill sphere radius in kilometers at periapsis:
        /// r_H = a_km * (1 - e) * (m / (3 * M_sun))^(1/3), calibrated so ReferenceEarthSemiMajorMeters = 1 AU.
        /// </summary>
        public static float ComputeHillSphereRadiusKm(
            float semiMajorMeters,
            float ecc,
            float massEarthUnits,
            float sunMassEarthUnits = SunMassEarthUnits)
        {
            if (!IsFinite(semiMajorMeters) || semiMajorMeters <= 0f) return 0f;
            if (!IsFinite(massEarthUnits) || massEarthUnits <= 0f) return 0f;

            double ms = IsFinite(sunMassEarthUnits) && sunMassEarthUnits > 1e-6f ? sunMassEarthUnits : SunMassEarthUnits;
            double e = ClampEccentricity(ecc);
            double aKm = ((double)semiMajorMeters / ReferenceEarthSemiMajorMeters) * AuKilometers;
            double rHill = aKm * (1.0 - e) * Math.Pow((double)massEarthUnits / (3.0 * ms), 1.0 / 3.0);
            return IsFinite(rHill) && rHill >= 0.0 ? (float)rHill : 0f;
        }

        /// <summary>
        /// Computes real-world sidereal orbital period in Earth days using Kepler's 3rd Law:
        /// T = EarthYearDays * sqrt(a_AU^3 / (1 + m / M_sun)).
        /// </summary>
        public static double ComputeRealOrbitPeriodDays(
            float semiMajorMeters,
            float massEarthUnits,
            float sunMassEarthUnits = SunMassEarthUnits)
        {
            if (!IsFinite(semiMajorMeters) || semiMajorMeters <= 0f) return 0.0;

            double m = IsFinite(massEarthUnits) && massEarthUnits > 0f ? massEarthUnits : 0.0;
            double ms = IsFinite(sunMassEarthUnits) && sunMassEarthUnits > 1e-6f ? sunMassEarthUnits : SunMassEarthUnits;
            double aAu = (double)semiMajorMeters / ReferenceEarthSemiMajorMeters;
            double periodDays = EarthYearDays * Math.Sqrt((aAu * aAu * aAu) / (1.0 + m / ms));
            return IsFinite(periodDays) ? periodDays : 0.0;
        }

        /// <summary>
        /// Computes real-world instantaneous orbital velocity (km/s) via the vis-viva equation:
        /// v = v_Earth * sqrt((1 + m / M_sun) * (2 / r_AU - 1 / a_AU)).
        /// </summary>
        public static double ComputeRealOrbitalVelocityKmPerSec(
            float semiMajorMeters,
            float radiusMeters,
            float massEarthUnits,
            float sunMassEarthUnits = SunMassEarthUnits)
        {
            if (!IsFinite(semiMajorMeters) || semiMajorMeters <= 0f) return 0.0;
            if (!IsFinite(radiusMeters) || radiusMeters <= 0f) return 0.0;

            double m = IsFinite(massEarthUnits) && massEarthUnits > 0f ? massEarthUnits : 0.0;
            double ms = IsFinite(sunMassEarthUnits) && sunMassEarthUnits > 1e-6f ? sunMassEarthUnits : SunMassEarthUnits;
            double aAu = (double)semiMajorMeters / ReferenceEarthSemiMajorMeters;
            double rAu = (double)radiusMeters / ReferenceEarthSemiMajorMeters;
            double visViva = Math.Max(0.0, (2.0 / rAu) - (1.0 / aAu));
            double v = EarthMeanOrbitalVelocityKmPerSec * Math.Sqrt((1.0 + m / ms) * visViva);
            return IsFinite(v) ? v : 0.0;
        }

        /// <summary>
        /// Wraps an angle in radians into [0, 2*pi). Non-finite values return 0.
        /// </summary>
        public static float WrapAngleRad(float angleRad)
        {
            if (!IsFinite(angleRad)) return 0f;
            double wrapped = WrapAngleRadDouble(angleRad);
            float result = (float)wrapped;
            float twoPiF = (float)TwoPi;
            if (result < 0f || result >= twoPiF) return 0f;
            return result;
        }

        /// <summary>
        /// Wraps a double-precision angle in radians into [0, 2*pi). Non-finite values return 0.
        /// </summary>
        public static double WrapAngleRadDouble(double angleRad)
        {
            if (!IsFinite(angleRad)) return 0.0;
            double wrapped = angleRad % TwoPi;
            if (wrapped < 0.0) wrapped += TwoPi;
            if (wrapped >= TwoPi) wrapped = 0.0;
            return wrapped;
        }

        /// <summary>
        /// Solves Kepler's equation M = E - e * sin(E) for eccentric anomaly E in [0, 2*pi)
        /// using Newton-Raphson (tolerance 1e-10, max 10 iterations) for e in [0, 0.99].
        /// </summary>
        public static double SolveEccentricAnomaly(double meanAnomalyRad, double eccentricity)
        {
            if (!IsFinite(meanAnomalyRad)) return 0.0;
            double e = ClampEccentricity(eccentricity);
            double m = WrapAngleRadDouble(meanAnomalyRad);
            if (e < 1e-12) return m;

            double E;
            if (e > 0.8)
            {
                // Avoid slow convergence near periapsis at very high eccentricity.
                if (m < 0.25 || m > TwoPi - 0.25)
                    E = m < Math.PI ? m + 0.85 * e : m - 0.85 * e;
                else
                    E = Math.PI;
            }
            else
            {
                E = m + e * Math.Sin(m);
            }

            for (int iter = 0; iter < 10; iter++)
            {
                double f = E - e * Math.Sin(E) - m;
                double fPrime = 1.0 - e * Math.Cos(E);
                if (fPrime < 1e-12) fPrime = 1e-12;
                double delta = f / fPrime;
                E -= delta;
                if (Math.Abs(delta) < 1e-10)
                    break;
            }

            return WrapAngleRadDouble(E);
        }

        /// <summary>
        /// Converts eccentric anomaly E to true anomaly nu in [0, 2*pi).
        /// </summary>
        public static double EccentricToTrueAnomaly(double eccentricAnomalyRad, double eccentricity)
        {
            if (!IsFinite(eccentricAnomalyRad)) return 0.0;
            double e = ClampEccentricity(eccentricity);
            double cosE = Math.Cos(eccentricAnomalyRad);
            double sinE = Math.Sin(eccentricAnomalyRad);
            double sqrtTerm = Math.Sqrt(Math.Max(0.0, 1.0 - e * e));
            return WrapAngleRadDouble(Math.Atan2(sqrtTerm * sinE, cosE - e));
        }

        /// <summary>
        /// Converts true anomaly nu to eccentric anomaly E in [0, 2*pi).
        /// </summary>
        public static double TrueToEccentricAnomaly(double trueAnomalyRad, double eccentricity)
        {
            if (!IsFinite(trueAnomalyRad)) return 0.0;
            double e = ClampEccentricity(eccentricity);
            double cosNu = Math.Cos(trueAnomalyRad);
            double sinNu = Math.Sin(trueAnomalyRad);
            double sqrtTerm = Math.Sqrt(Math.Max(0.0, 1.0 - e * e));
            return WrapAngleRadDouble(Math.Atan2(sqrtTerm * sinNu, e + cosNu));
        }

        /// <summary>
        /// Converts true anomaly nu to mean anomaly M in [0, 2*pi) via eccentric anomaly.
        /// </summary>
        public static double TrueToMeanAnomaly(double trueAnomalyRad, double eccentricity)
        {
            if (!IsFinite(trueAnomalyRad)) return 0.0;
            double e = ClampEccentricity(eccentricity);
            double E = TrueToEccentricAnomaly(trueAnomalyRad, e);
            return WrapAngleRadDouble(E - e * Math.Sin(E));
        }

        /// <summary>
        /// Proper orthonormal rotation from the perifocal orbital plane (x, 0, z) into ecliptic 3D space.
        /// Order: argument of periapsis (omega) around +Y, inclination (i) around nodal X
        /// (y = oz * sin(i), iz = oz * cos(i)), then longitude of ascending node (Omega) around ecliptic +Y.
        /// </summary>
        public static CosmicVec3 RotatePerifocalToEcliptic3D(
            double x,
            double z,
            double incRad,
            double ascNodeRad,
            double argPeriRad)
        {
            if (!IsFinite(x) || !IsFinite(z) || !IsFinite(incRad) || !IsFinite(ascNodeRad) || !IsFinite(argPeriRad))
                return CosmicVec3.Zero;

            // 1. Rotate by omega around +Y (perifocal plane +X toward +Z)
            double cosW = Math.Cos(argPeriRad);
            double sinW = Math.Sin(argPeriRad);
            double ox = x * cosW - z * sinW;
            double oz = x * sinW + z * cosW;

            // 2. Tilt by inclination i around the nodal X axis
            double cosI = Math.Cos(incRad);
            double sinI = Math.Sin(incRad);
            double iy = oz * sinI;
            double iz = oz * cosI;

            // 3. Rotate by Omega around ecliptic +Y
            double cosO = Math.Cos(ascNodeRad);
            double sinO = Math.Sin(ascNodeRad);
            double ex = ox * cosO - iz * sinO;
            double ez = ox * sinO + iz * cosO;

            return new CosmicVec3((float)ex, (float)iy, (float)ez);
        }

        /// <summary>
        /// Samples a 3D Keplerian ellipse point with exact focus at (0, 0, 0):
        /// px = a * (cos(E) - e), pz = b * sin(E), rotated into ecliptic 3D space.
        /// </summary>
        public static CosmicVec3 SampleKeplerOrbitPoint3D(
            float semiMajorAxis,
            float eccentricity,
            float inclinationDeg,
            float longitudeOfAscendingNodeDeg,
            float argumentOfPeriapsisDeg,
            float eccentricAnomalyRad)
        {
            if (!IsFinite(semiMajorAxis) || semiMajorAxis <= 0f || !IsFinite(eccentricAnomalyRad))
                return CosmicVec3.Zero;

            double a = semiMajorAxis;
            double e = ClampEccentricity(eccentricity);
            double b = a * Math.Sqrt(Math.Max(0.0, 1.0 - e * e));
            double cosE = Math.Cos(eccentricAnomalyRad);
            double sinE = Math.Sin(eccentricAnomalyRad);

            double px = a * (cosE - e);
            double pz = b * sinE;

            double incRad = IsFinite(inclinationDeg) ? inclinationDeg * DegToRad : 0.0;
            double ascRad = IsFinite(longitudeOfAscendingNodeDeg) ? longitudeOfAscendingNodeDeg * DegToRad : 0.0;
            double argRad = IsFinite(argumentOfPeriapsisDeg) ? argumentOfPeriapsisDeg * DegToRad : 0.0;

            return RotatePerifocalToEcliptic3D(px, pz, incRad, ascRad, argRad);
        }

        /// <summary>
        /// Evaluates 3D Keplerian position and exact velocity derivative dP/dt = rotate(dpx, dpz)
        /// from mean anomaly M and mean motion n (dE/dt = n / (1 - e * cos(E))).
        /// </summary>
        public static void EvaluateKeplerOrbit3D(
            float semiMajorAxis,
            float eccentricity,
            float inclinationDeg,
            float longitudeOfAscendingNodeDeg,
            float argumentOfPeriapsisDeg,
            float meanAnomalyRad,
            float meanMotionRadPerSec,
            out CosmicVec3 position,
            out CosmicVec3 velocity,
            out float eccentricAnomalyRad,
            out float trueAnomalyRad,
            out float orbitalRadius)
        {
            if (!IsFinite(semiMajorAxis) || semiMajorAxis <= 0f)
            {
                position = CosmicVec3.Zero;
                velocity = CosmicVec3.Zero;
                eccentricAnomalyRad = 0f;
                trueAnomalyRad = 0f;
                orbitalRadius = 0f;
                return;
            }

            double a = semiMajorAxis;
            double e = ClampEccentricity(eccentricity);
            double b = a * Math.Sqrt(Math.Max(0.0, 1.0 - e * e));

            double E = SolveEccentricAnomaly(meanAnomalyRad, e);
            double cosE = Math.Cos(E);
            double sinE = Math.Sin(E);
            double oneMinusECosE = Math.Max(1e-12, 1.0 - e * cosE);
            double r = a * oneMinusECosE;

            double px = a * (cosE - e);
            double pz = b * sinE;

            double n = IsFinite(meanMotionRadPerSec) ? meanMotionRadPerSec : 0.0;
            double dEdt = n / oneMinusECosE;
            double dpx = -a * sinE * dEdt;
            double dpz = b * cosE * dEdt;

            double incRad = IsFinite(inclinationDeg) ? inclinationDeg * DegToRad : 0.0;
            double ascRad = IsFinite(longitudeOfAscendingNodeDeg) ? longitudeOfAscendingNodeDeg * DegToRad : 0.0;
            double argRad = IsFinite(argumentOfPeriapsisDeg) ? argumentOfPeriapsisDeg * DegToRad : 0.0;

            position = RotatePerifocalToEcliptic3D(px, pz, incRad, ascRad, argRad);
            velocity = RotatePerifocalToEcliptic3D(dpx, dpz, incRad, ascRad, argRad);
            eccentricAnomalyRad = (float)E;
            trueAnomalyRad = (float)EccentricToTrueAnomaly(E, e);
            orbitalRadius = (float)r;
        }

        private static double ClampEccentricity(double eccentricity)
        {
            if (!IsFinite(eccentricity) || eccentricity <= 0.0) return 0.0;
            return eccentricity > MaxEccentricity ? MaxEccentricity : eccentricity;
        }

        private static float WrapDeg(float deg)
        {
            if (!IsFinite(deg)) return 0f;
            double wrapped = deg % 360.0;
            if (wrapped < 0.0) wrapped += 360.0;
            if (wrapped >= 360.0) wrapped = 0.0;
            return (float)wrapped;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
