using System;
using System.Globalization;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Pure C# math and visual-state rules for the Space combat wing dock crystal lighting,
    /// octagonal overload cooldown VFX, vertex geometry, and ASCII percent/tag formatting.
    /// Zero UnityEngine dependencies and zero per-frame allocations on percent formatting.
    /// </summary>
    public static class SpaceDockOverloadVfxRules
    {
        public const float CrystalCenterNormX = 0.0789f;
        public const float CrystalCenterNormY = 0.5486f;
        public const float CrystalWidthNorm = 0.0617f;
        public const float CrystalHeightNorm = 0.1419f;
        public const float CrystalApexNormX = 0.0760f;
        public const float CrystalApexNormY = 0.5486f;
        public const float WingDockRefWidth = 546f;
        public const float WingDockRefHeight = 316f;
        public const float OctagonChamferRatio = 0.2929f;
        public const float CoolReadyFlashDecayPerSec = 2.4f;
        public const float OverloadPulseAngularSpeed = 10.5f;

        private const float RecoveringChargeThreshold = 0.995f;
        private const float RecoveringFlashEpsilon = 0.001f;

        private static readonly string[] CachedPercentStrings = BuildPercentStrings();

        public readonly struct Point2D
        {
            public readonly float X;
            public readonly float Y;

            public Point2D(float x, float y)
            {
                X = x;
                Y = y;
            }
        }

        public readonly struct CrystalLightVfxState
        {
            public readonly float Breathing01;
            public readonly float AmethystAuraAlpha;
            public readonly float AmethystAuraScale;
            public readonly float OverloadAuraAlpha;
            public readonly float OverloadAuraScale;
            public readonly float FlareAlpha;
            public readonly float FlareScale;
            public readonly float FlareRotationDeg;
            public readonly float SheathPulse01;
            public readonly float SpecularSweep01;
            public readonly float OverloadBlend01;
            public readonly float ActivityBoost01;

            public CrystalLightVfxState(
                float breathing01,
                float amethystAuraAlpha,
                float amethystAuraScale,
                float overloadAuraAlpha,
                float overloadAuraScale,
                float flareAlpha,
                float flareScale,
                float flareRotationDeg,
                float sheathPulse01,
                float specularSweep01,
                float overloadBlend01,
                float activityBoost01)
            {
                Breathing01 = breathing01;
                AmethystAuraAlpha = amethystAuraAlpha;
                AmethystAuraScale = amethystAuraScale;
                OverloadAuraAlpha = overloadAuraAlpha;
                OverloadAuraScale = overloadAuraScale;
                FlareAlpha = flareAlpha;
                FlareScale = flareScale;
                FlareRotationDeg = flareRotationDeg;
                SheathPulse01 = sheathPulse01;
                SpecularSweep01 = specularSweep01;
                OverloadBlend01 = overloadBlend01;
                ActivityBoost01 = activityBoost01;
            }
        }

        public readonly struct SlotOverloadVfxState
        {
            public readonly bool IsOverloaded;
            public readonly bool IsRecovering;
            public readonly float Charge01;
            public readonly float Remaining01;
            public readonly float OverloadPulse01;
            public readonly float CoronaAlpha;
            public readonly float CoronaScale;
            public readonly float PlasmaAlpha;
            public readonly float PlasmaRotationDeg;
            public readonly float ShroudAlpha;
            public readonly float ArcIntensity01;
            public readonly float CoolReadyFlash01;
            public readonly float RimR;
            public readonly float RimG;
            public readonly float RimB;
            public readonly float RimA;
            public readonly float PctTextR;
            public readonly float PctTextG;
            public readonly float PctTextB;

            public SlotOverloadVfxState(
                bool isOverloaded,
                bool isRecovering,
                float charge01,
                float remaining01,
                float overloadPulse01,
                float coronaAlpha,
                float coronaScale,
                float plasmaAlpha,
                float plasmaRotationDeg,
                float shroudAlpha,
                float arcIntensity01,
                float coolReadyFlash01,
                float rimR,
                float rimG,
                float rimB,
                float rimA,
                float pctTextR,
                float pctTextG,
                float pctTextB)
            {
                IsOverloaded = isOverloaded;
                IsRecovering = isRecovering;
                Charge01 = charge01;
                Remaining01 = remaining01;
                OverloadPulse01 = overloadPulse01;
                CoronaAlpha = coronaAlpha;
                CoronaScale = coronaScale;
                PlasmaAlpha = plasmaAlpha;
                PlasmaRotationDeg = plasmaRotationDeg;
                ShroudAlpha = shroudAlpha;
                ArcIntensity01 = arcIntensity01;
                CoolReadyFlash01 = coolReadyFlash01;
                RimR = rimR;
                RimG = rimG;
                RimB = rimB;
                RimA = rimA;
                PctTextR = pctTextR;
                PctTextG = pctTextG;
                PctTextB = pctTextB;
            }
        }

        public static CrystalLightVfxState EvaluateCrystalLightState(
            float timeSec,
            bool anyOverloaded,
            bool anyFiring,
            bool warpActive,
            float maxOverloadRemaining01)
        {
            double t = SafeNonNegativeTime(timeSec);
            float rem01 = anyOverloaded ? Clamp01(maxOverloadRemaining01) : 0f;

            float primaryBreath = 0.5f + 0.5f * (float)Math.Sin(t * 1.9);
            float harmonicBreath = 0.5f + 0.5f * (float)Math.Sin(t * 3.1 + 1.15);
            float breathing01 = Clamp01(primaryBreath * 0.72f + harmonicBreath * 0.28f);

            float activityBoost01 = 0f;
            if (anyFiring) activityBoost01 += 0.55f;
            if (warpActive) activityBoost01 += 0.45f;
            activityBoost01 = Clamp01(activityBoost01);

            float shimmerWave = 0.5f + 0.5f * (float)Math.Sin(t * 6.4 + 0.7);
            float overloadPulse01 = 0.5f + 0.5f * (float)Math.Sin(t * OverloadPulseAngularSpeed);

            float overloadBlend01 = anyOverloaded
                ? Clamp01(Lerp(0.76f, 1.00f, Clamp01(0.35f + 0.65f * rem01)))
                : 0f;

            float baseAmethystAlpha = Lerp(0.60f, 0.84f, breathing01);
            float activeAmethystBoost = activityBoost01 * Lerp(0.08f, 0.16f, shimmerWave);
            float amethystFade = Lerp(1.00f, 0.34f, overloadBlend01);
            float amethystAuraAlpha = Clamp01((baseAmethystAlpha + activeAmethystBoost) * amethystFade);
            float amethystAuraScale = Lerp(0.96f, 1.06f, breathing01) + activityBoost01 * 0.05f + overloadBlend01 * 0.04f;

            float overloadAuraAlpha = anyOverloaded
                ? Clamp01(Lerp(0.72f, 1.00f, overloadPulse01) * Lerp(0.94f, 1.00f, rem01))
                : 0f;
            float overloadAuraScale = anyOverloaded
                ? Lerp(0.98f, 1.15f, overloadPulse01) + rem01 * 0.04f
                : 0.95f;

            float flareBreath = 0.5f + 0.5f * (float)Math.Sin(t * 2.55 + 0.45);
            float idleFlareAlpha = Lerp(0.50f, 0.78f, breathing01 * 0.65f + flareBreath * 0.35f);
            float flareActivityBoost = activityBoost01 * Lerp(0.10f, 0.20f, shimmerWave);
            float flareOverloadBoost = anyOverloaded
                ? Lerp(0.12f, 0.24f, overloadPulse01) * overloadBlend01
                : 0f;
            float flareAlpha = Clamp01(idleFlareAlpha + flareActivityBoost + flareOverloadBoost);
            float flareScale = Lerp(0.92f, 1.08f, breathing01)
                + activityBoost01 * 0.08f
                + (anyOverloaded ? Lerp(0.06f, 0.16f, overloadPulse01) : 0f);
            float flareRotationDeg = WrapDeg360(t * 8.5 + Math.Sin(t * 1.4) * 6.0);

            double sheathRate = anyOverloaded ? 1.35 : (0.48 + activityBoost01 * 0.22);
            float sheathPulse01 = Clamp01((float)((t * sheathRate) % 1.0));
            float specularSweep01 = Clamp01((float)((t * 0.36) % 1.0));

            return new CrystalLightVfxState(
                breathing01: breathing01,
                amethystAuraAlpha: amethystAuraAlpha,
                amethystAuraScale: amethystAuraScale,
                overloadAuraAlpha: overloadAuraAlpha,
                overloadAuraScale: overloadAuraScale,
                flareAlpha: flareAlpha,
                flareScale: flareScale,
                flareRotationDeg: flareRotationDeg,
                sheathPulse01: sheathPulse01,
                specularSweep01: specularSweep01,
                overloadBlend01: overloadBlend01,
                activityBoost01: activityBoost01);
        }

        public static SlotOverloadVfxState EvaluateSlotOverloadVfxState(
            float timeSec,
            bool isChargeWeapon,
            bool isOverloaded,
            float chargePercent,
            bool isActiveNow,
            bool wasOverloaded,
            float prevCoolReadyFlash01,
            float dt)
        {
            double t = SafeNonNegativeTime(timeSec);
            float safeDt = SafeFinite(dt);
            if (safeDt < 0f) safeDt = 0f;

            float charge01 = float.IsNaN(chargePercent) ? 0f : Clamp01(chargePercent / 100f);
            bool overloaded = isChargeWeapon && isOverloaded;

            float coolReadyFlash01;
            if (overloaded)
            {
                coolReadyFlash01 = 0f;
            }
            else if (wasOverloaded)
            {
                coolReadyFlash01 = 1f;
            }
            else
            {
                coolReadyFlash01 = Clamp01(Clamp01(prevCoolReadyFlash01) - CoolReadyFlashDecayPerSec * safeDt);
            }

            float remaining01 = isChargeWeapon ? Clamp01(1f - charge01) : 0f;
            bool isRecovering = isChargeWeapon
                && !overloaded
                && ((!isActiveNow && charge01 < RecoveringChargeThreshold) || coolReadyFlash01 > RecoveringFlashEpsilon);

            if (overloaded)
            {
                float overloadPulse01 = 0.5f + 0.5f * (float)Math.Sin(t * OverloadPulseAngularSpeed);
                float slowSwell = 0.5f + 0.5f * (float)Math.Sin(t * 3.8 + 0.6);

                float coronaAlpha = Clamp01(Lerp(0.72f, 1.00f, overloadPulse01 * 0.78f + remaining01 * 0.22f));
                float coronaScale = Lerp(0.96f, 1.12f, overloadPulse01) + remaining01 * 0.03f;

                float plasmaAlpha = Clamp01(Lerp(0.48f, 0.82f, slowSwell * 0.55f + overloadPulse01 * 0.45f));
                float plasmaRotationDeg = WrapDeg360(t * 58.0);

                float shroudAlpha = Clamp01(Lerp(0.38f, 0.54f, remaining01 * 0.65f + (1f - overloadPulse01) * 0.35f));
                float arcIntensity01 = Clamp01(Lerp(0.28f, 1.00f, remaining01) * Lerp(0.84f, 1.00f, overloadPulse01));

                float heatBlend = Clamp01(overloadPulse01 * 0.65f + charge01 * 0.35f);
                float rimR = Clamp01(Lerp(0.98f, 1.00f, heatBlend));
                float rimG = Clamp01(Lerp(0.18f, 0.72f, heatBlend));
                float rimB = Clamp01(Lerp(0.10f, 0.24f, heatBlend));
                float rimA = Clamp01(Lerp(0.82f, 1.00f, overloadPulse01));

                float pctBlend = Clamp01(overloadPulse01 * 0.55f + charge01 * 0.45f);
                float pctTextR = 1.00f;
                float pctTextG = Clamp01(Lerp(0.84f, 0.96f, pctBlend));
                float pctTextB = Clamp01(Lerp(0.42f, 0.78f, pctBlend));

                return new SlotOverloadVfxState(
                    isOverloaded: true,
                    isRecovering: false,
                    charge01: charge01,
                    remaining01: remaining01,
                    overloadPulse01: overloadPulse01,
                    coronaAlpha: coronaAlpha,
                    coronaScale: coronaScale,
                    plasmaAlpha: plasmaAlpha,
                    plasmaRotationDeg: plasmaRotationDeg,
                    shroudAlpha: shroudAlpha,
                    arcIntensity01: arcIntensity01,
                    coolReadyFlash01: 0f,
                    rimR: rimR,
                    rimG: rimG,
                    rimB: rimB,
                    rimA: rimA,
                    pctTextR: pctTextR,
                    pctTextG: pctTextG,
                    pctTextB: pctTextB);
            }

            float idleRimR;
            float idleRimG;
            float idleRimB;
            float idleRimA;
            float idlePctR;
            float idlePctG;
            float idlePctB;

            if (coolReadyFlash01 > RecoveringFlashEpsilon)
            {
                idleRimR = Clamp01(Lerp(0.84f, 0.96f, coolReadyFlash01));
                idleRimG = Clamp01(Lerp(0.68f, 0.98f, coolReadyFlash01));
                idleRimB = Clamp01(Lerp(0.34f, 0.88f, coolReadyFlash01));
                idleRimA = Clamp01(Lerp(0.45f, 1.00f, coolReadyFlash01));
                idlePctR = 0.98f;
                idlePctG = 0.96f;
                idlePctB = 0.86f;
            }
            else if (isActiveNow)
            {
                idleRimR = 1.00f;
                idleRimG = 0.86f;
                idleRimB = 0.46f;
                idleRimA = 0.90f;
                idlePctR = 1.00f;
                idlePctG = 0.94f;
                idlePctB = 0.78f;
            }
            else
            {
                idleRimR = 0.84f;
                idleRimG = 0.68f;
                idleRimB = 0.34f;
                idleRimA = 0.45f;
                idlePctR = 0.98f;
                idlePctG = 0.94f;
                idlePctB = 0.82f;
            }

            return new SlotOverloadVfxState(
                isOverloaded: false,
                isRecovering: isRecovering,
                charge01: charge01,
                remaining01: remaining01,
                overloadPulse01: 0f,
                coronaAlpha: 0f,
                coronaScale: 1.00f,
                plasmaAlpha: 0f,
                plasmaRotationDeg: WrapDeg360(t * 18.0),
                shroudAlpha: 0f,
                arcIntensity01: 0f,
                coolReadyFlash01: coolReadyFlash01,
                rimR: idleRimR,
                rimG: idleRimG,
                rimB: idleRimB,
                rimA: idleRimA,
                pctTextR: idlePctR,
                pctTextG: idlePctG,
                pctTextB: idlePctB);
        }

        /// <summary>
        /// Returns 8 clockwise flat-topped octagon vertices in screen coordinates (+X right, +Y down):
        /// top-left chamfer, top-right, right-top, right-bottom, bottom-right, bottom-left, left-bottom, left-top.
        /// Symmetric across both horizontal and vertical axes through (cx, cy).
        /// </summary>
        public static Point2D[] GetOctagonVertices(
            float cx,
            float cy,
            float rx,
            float ry,
            float chamferRatio = OctagonChamferRatio)
        {
            float safeCx = SafeFinite(cx);
            float safeCy = SafeFinite(cy);
            float safeRx = Math.Max(0f, SafeFinite(rx));
            float safeRy = Math.Max(0f, SafeFinite(ry));
            float safeChamfer = Clamp(SafeFinite(chamferRatio, OctagonChamferRatio), 0f, 0.5f);

            float hx = safeRx * (1f - 2f * safeChamfer);
            float hy = safeRy * (1f - 2f * safeChamfer);

            return new Point2D[]
            {
                new Point2D(safeCx - hx, safeCy - safeRy), // 0: top-left chamfer
                new Point2D(safeCx + hx, safeCy - safeRy), // 1: top-right
                new Point2D(safeCx + safeRx, safeCy - hy), // 2: right-top
                new Point2D(safeCx + safeRx, safeCy + hy), // 3: right-bottom
                new Point2D(safeCx + hx, safeCy + safeRy), // 4: bottom-right
                new Point2D(safeCx - hx, safeCy + safeRy), // 5: bottom-left
                new Point2D(safeCx - safeRx, safeCy + hy), // 6: left-bottom
                new Point2D(safeCx - safeRx, safeCy - hy), // 7: left-top
            };
        }

        public static string FormatOverloadPercentText(float chargePercent)
        {
            if (float.IsNaN(chargePercent) || float.IsNegativeInfinity(chargePercent))
            {
                return CachedPercentStrings[0];
            }
            if (float.IsPositiveInfinity(chargePercent))
            {
                return CachedPercentStrings[100];
            }

            float clamped = Clamp(chargePercent, 0f, 100f);
            int rounded = (int)Math.Round(clamped);
            if (rounded < 0) rounded = 0;
            else if (rounded > 100) rounded = 100;
            return CachedPercentStrings[rounded];
        }

        public static string ResolveOverloadShortTag(bool pt)
        {
            return pt ? "SOBRECARGA" : "OVERLOAD";
        }

        public static string ResolveOverloadShortTag(string languageCode)
        {
            if (string.IsNullOrWhiteSpace(languageCode))
            {
                return "OVERLOAD";
            }

            string code = languageCode.Trim().ToUpperInvariant();
            switch (code)
            {
                case "BR":
                case "PT":
                case "PT-BR":
                case "PT-PT":
                    return "SOBRECARGA";
                case "FR":
                case "FR-FR":
                    return "SURCHARGE";
                case "AL":
                case "DE":
                case "DE-DE":
                    return "ÜBERLAST";
                case "AR":
                case "AR-SA":
                    return "حمل زائد";
                case "CH":
                case "ZH":
                case "ZH-CN":
                    return "过载";
                case "EN":
                case "EN-US":
                default:
                    return "OVERLOAD";
            }
        }

        private static string[] BuildPercentStrings()
        {
            var table = new string[101];
            for (int i = 0; i <= 100; i++)
            {
                table[i] = i.ToString(CultureInfo.InvariantCulture) + "%";
            }
            return table;
        }

        private static double SafeNonNegativeTime(float timeSec)
        {
            if (float.IsNaN(timeSec) || float.IsInfinity(timeSec) || timeSec <= 0f)
            {
                return 0.0;
            }
            return (double)timeSec;
        }

        private static float SafeFinite(float value, float fallback = 0f)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }
            return value;
        }

        private static float WrapDeg360(double deg)
        {
            double wrapped = deg % 360.0;
            if (wrapped < 0.0) wrapped += 360.0;
            return (float)wrapped;
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value) || value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
