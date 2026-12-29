using System;

namespace PlanetDiscover.Core.Cosmos
{
    public struct SpaceReticleGaugeInput
    {
        public float LaserChargePercent;
        public bool LaserOverloaded;
        public bool LaserFiring;
        public float LaserFireCadenceRemaining;
        public bool HasCustomLaserStyle;
        public float LaserStyleR;
        public float LaserStyleG;
        public float LaserStyleB;

        public float MissileChargePercent;
        public int MissileReadyShots;
        public int MissileMaxShots;
        public bool MissileOverloaded;
        public float MissileFireCadenceRemaining;
        public bool MissileLockActive;

        public float MineChargePercent;
        public int MineReadyShots;
        public int MineMaxShots;
        public bool MineOverloaded;
        public float MineFireCadenceRemaining;
        public bool MineProximityAlert;
    }

    public struct SpaceReticleGaugeChannelSnapshot
    {
        public float Charge01;
        public float Display01;
        public float Ghost01;
        public float Opacity01;
        public float Kick01;
        public float ReadyFlash01;
        public float Pulse01;
        public int ChargePercentRounded;
        public int ReadyShots;
        public int MaxShots;
        public bool IsFiring;
        public bool IsLow;
        public bool IsOverloaded;
        public bool IsAlert;
        public bool Visible;
        public float ColorR;
        public float ColorG;
        public float ColorB;
        public string PercentText;
    }

    public struct SpaceReticleGaugeSnapshot
    {
        public SpaceReticleGaugeChannelSnapshot Laser;
        public SpaceReticleGaugeChannelSnapshot Missiles;
        public SpaceReticleGaugeChannelSnapshot Mines;
        public bool NeedsRepaint;
        public bool AnyVisible;
    }

    /// <summary>
    /// Pure simulation state for the subtle center-reticle weapon gauges (Laser, Missiles, Cosmic Mines).
    /// Zero Unity dependencies and zero heap allocations per Tick.
    /// </summary>
    public sealed class SpaceReticleWeaponGaugeState
    {
        public const float DefaultLingerSeconds = 0.95f;
        public const float FullThreshold = 0.995f;
        public const float LowThreshold = 0.25f;
        public const float ShotDropThreshold = 0.10f;
        public const float FiringHoldSeconds = 0.28f;
        public const float VisibilityEpsilon = 0.004f;

        private const float MaxDeltaSeconds = 0.1f;
        private const float DisplayDampRate = 16.0f;
        private const float GhostDrainRate = 3.8f;
        private const float FadeInRate = 10.5f;
        private const float FadeOutRate = 2.4f;
        private const float KickDecayRate = 7.5f;
        private const float ReadyFlashDecayRate = 2.6f;
        private const float PulseFrequencyRadPerSec = 10.5f;
        private const float CadenceActiveEpsilon = 0.001f;
        private const float ChangeEpsilon = 0.0005f;
        private const float ColorChangeEpsilon = 0.003f;
        private const float SnapEpsilon = 0.0004f;
        private const float EffectZeroEpsilon = 0.002f;

        private const float DefaultLaserR = 0.22f;
        private const float DefaultLaserG = 0.94f;
        private const float DefaultLaserB = 1.00f;

        private const float DefaultMissileR = 0.30f;
        private const float DefaultMissileG = 0.70f;
        private const float DefaultMissileB = 1.00f;

        private const float DefaultMineR = 1.00f;
        private const float DefaultMineG = 0.64f;
        private const float DefaultMineB = 0.20f;

        private static readonly string[] PercentStrings = BuildPercentStrings();

        private struct ChannelState
        {
            public bool Initialized;
            public float PrevCharge01;
            public int PrevReadyShots;
            public bool PrevOverloaded;
            public bool PrevContinuousFiring;
            public bool PrevCadenceActive;
            public float Display01;
            public float Ghost01;
            public float Opacity01;
            public float Kick01;
            public float ReadyFlash01;
            public float LingerTimer;
            public float FireHoldTimer;
            public int PrevPercentRounded;
            public string CachedPercentText;
            public float PrevOpacity01;
            public float PrevDisplay01;
            public float PrevGhost01;
            public float PrevKick01;
            public float PrevReadyFlash01;
            public float PrevColorR;
            public float PrevColorG;
            public float PrevColorB;
            public bool PrevVisible;
        }

        private double _elapsed;
        private ChannelState _laser;
        private ChannelState _missiles;
        private ChannelState _mines;

        public void Reset()
        {
            _elapsed = 0.0;
            _laser = default;
            _missiles = default;
            _mines = default;
        }

        public SpaceReticleGaugeSnapshot Tick(float dt, in SpaceReticleGaugeInput input)
        {
            float safeDt = Clamp(dt, 0f, MaxDeltaSeconds);
            _elapsed += safeDt;

            float pulse01 = 0.5f + 0.5f * (float)Math.Sin(_elapsed * PulseFrequencyRadPerSec);

            ResolveLaserColor(
                input.HasCustomLaserStyle,
                input.LaserStyleR,
                input.LaserStyleG,
                input.LaserStyleB,
                out float laserBaseR,
                out float laserBaseG,
                out float laserBaseB);

            bool laserActive = input.LaserFiring && !input.LaserOverloaded;

            var laserSnap = TickChannel(
                ref _laser,
                safeDt,
                input.LaserChargePercent,
                readyShots: input.LaserOverloaded ? 0 : (input.LaserChargePercent > 0.15f ? 1 : 0),
                maxShots: 0,
                isOverloaded: input.LaserOverloaded,
                isContinuous: true,
                continuousActive: laserActive,
                fireCadenceRemaining: input.LaserFireCadenceRemaining,
                isAlert: false,
                keepAwakeExtra: false,
                baseR: laserBaseR,
                baseG: laserBaseG,
                baseB: laserBaseB,
                pulse01: pulse01,
                out bool laserRepaint);

            var missileSnap = TickChannel(
                ref _missiles,
                safeDt,
                input.MissileChargePercent,
                readyShots: input.MissileReadyShots,
                maxShots: input.MissileMaxShots,
                isOverloaded: input.MissileOverloaded,
                isContinuous: false,
                continuousActive: false,
                fireCadenceRemaining: input.MissileFireCadenceRemaining,
                isAlert: false,
                keepAwakeExtra: input.MissileLockActive,
                baseR: DefaultMissileR,
                baseG: DefaultMissileG,
                baseB: DefaultMissileB,
                pulse01: pulse01,
                out bool missileRepaint);

            var mineSnap = TickChannel(
                ref _mines,
                safeDt,
                input.MineChargePercent,
                readyShots: input.MineReadyShots,
                maxShots: input.MineMaxShots,
                isOverloaded: input.MineOverloaded,
                isContinuous: false,
                continuousActive: false,
                fireCadenceRemaining: input.MineFireCadenceRemaining,
                isAlert: input.MineProximityAlert,
                keepAwakeExtra: false,
                baseR: DefaultMineR,
                baseG: DefaultMineG,
                baseB: DefaultMineB,
                pulse01: pulse01,
                out bool mineRepaint);

            SpaceReticleGaugeSnapshot snapshot;
            snapshot.Laser = laserSnap;
            snapshot.Missiles = missileSnap;
            snapshot.Mines = mineSnap;
            snapshot.AnyVisible = laserSnap.Visible || missileSnap.Visible || mineSnap.Visible;
            snapshot.NeedsRepaint = laserRepaint || missileRepaint || mineRepaint;
            return snapshot;
        }

        public static string FormatPercentText(float charge01)
        {
            float c = Clamp01(charge01);
            int pct = (int)Math.Round(c * 100f);
            if (pct < 0) pct = 0;
            else if (pct > 100) pct = 100;
            return PercentStrings[pct];
        }

        public static void ResolveLaserColor(
            bool hasCustomStyle,
            float styleR,
            float styleG,
            float styleB,
            out float r,
            out float g,
            out float b)
        {
            if (!hasCustomStyle)
            {
                r = DefaultLaserR;
                g = DefaultLaserG;
                b = DefaultLaserB;
                return;
            }

            float cr = Clamp01(styleR);
            float cg = Clamp01(styleG);
            float cb = Clamp01(styleB);
            float maxComp = Math.Max(cr, Math.Max(cg, cb));
            if (maxComp <= 0.001f)
            {
                r = DefaultLaserR;
                g = DefaultLaserG;
                b = DefaultLaserB;
                return;
            }

            // Gently lift dark laser colors so gauges remain legible over deep space while keeping hue ratios.
            const float minPeak = 0.85f;
            if (maxComp < minPeak)
            {
                float scale = minPeak / maxComp;
                cr = Clamp01(cr * scale);
                cg = Clamp01(cg * scale);
                cb = Clamp01(cb * scale);
            }

            r = cr;
            g = cg;
            b = cb;
        }

        public static void ResolveChannelTint(
            float baseR,
            float baseG,
            float baseB,
            bool isFiring,
            bool isLow,
            bool isOverloaded,
            bool isAlert,
            float pulse01,
            out float r,
            out float g,
            out float b)
        {
            float p = Clamp01(pulse01);
            if (isOverloaded)
            {
                r = Lerp(0.98f, 1.00f, p);
                g = Lerp(0.16f, 0.60f, p);
                b = Lerp(0.14f, 0.20f, p);
                return;
            }

            if (isAlert)
            {
                r = Lerp(1.00f, 1.00f, p);
                g = Lerp(0.24f, 0.54f, p);
                b = Lerp(0.20f, 0.22f, p);
                return;
            }

            if (isLow)
            {
                r = 1.00f;
                g = 0.56f;
                b = 0.14f;
            }
            else
            {
                r = Clamp01(baseR);
                g = Clamp01(baseG);
                b = Clamp01(baseB);
            }

            if (isFiring)
            {
                const float blend = 0.22f;
                r = Lerp(r, 0.96f, blend);
                g = Lerp(g, 1.00f, blend);
                b = Lerp(b, 1.00f, blend);
            }
        }

        private static SpaceReticleGaugeChannelSnapshot TickChannel(
            ref ChannelState st,
            float dt,
            float chargePercent,
            int readyShots,
            int maxShots,
            bool isOverloaded,
            bool isContinuous,
            bool continuousActive,
            float fireCadenceRemaining,
            bool isAlert,
            bool keepAwakeExtra,
            float baseR,
            float baseG,
            float baseB,
            float pulse01,
            out bool needsRepaint)
        {
            float charge01 = Clamp01(chargePercent / 100f);
            int safeMaxShots = maxShots < 0 ? 0 : maxShots;
            int safeReadyShots = readyShots < 0
                ? 0
                : (safeMaxShots > 0 && readyShots > safeMaxShots ? safeMaxShots : readyShots);

            int pctRounded = (int)Math.Round(charge01 * 100f);
            if (pctRounded < 0) pctRounded = 0;
            else if (pctRounded > 100) pctRounded = 100;

            if (!st.Initialized)
            {
                st.Initialized = true;
                st.PrevCharge01 = charge01;
                st.PrevReadyShots = safeReadyShots;
                st.PrevOverloaded = isOverloaded;
                st.PrevContinuousFiring = false;
                st.PrevCadenceActive = false;
                st.Display01 = charge01;
                st.Ghost01 = charge01;
                st.Opacity01 = 0f;
                st.Kick01 = 0f;
                st.ReadyFlash01 = 0f;
                st.LingerTimer = 0f;
                st.FireHoldTimer = 0f;
                st.PrevPercentRounded = pctRounded;
                st.CachedPercentText = PercentStrings[pctRounded];
                st.PrevOpacity01 = 0f;
                st.PrevDisplay01 = charge01;
                st.PrevGhost01 = charge01;
                st.PrevKick01 = 0f;
                st.PrevReadyFlash01 = 0f;
                st.PrevVisible = false;
            }

            if (st.Kick01 > 0f)
            {
                st.Kick01 *= ExpDampFactor(KickDecayRate, dt);
                if (st.Kick01 < EffectZeroEpsilon) st.Kick01 = 0f;
            }

            if (st.ReadyFlash01 > 0f)
            {
                st.ReadyFlash01 *= ExpDampFactor(ReadyFlashDecayRate, dt);
                if (st.ReadyFlash01 < EffectZeroEpsilon) st.ReadyFlash01 = 0f;
            }

            bool cadenceActive = !float.IsNaN(fireCadenceRemaining) && fireCadenceRemaining > CadenceActiveEpsilon;
            bool chargeDropped = (st.PrevCharge01 - charge01) >= ShotDropThreshold;
            bool isFiring;

            if (isContinuous)
            {
                if ((continuousActive && !st.PrevContinuousFiring)
                    || (cadenceActive && !st.PrevCadenceActive)
                    || (chargeDropped && !continuousActive && !st.PrevContinuousFiring))
                {
                    st.Kick01 = 1f;
                }

                st.FireHoldTimer = 0f;
                isFiring = !isOverloaded && (continuousActive || cadenceActive);
            }
            else
            {
                bool shotDropped = chargeDropped || safeReadyShots < st.PrevReadyShots;
                if (!isOverloaded && (cadenceActive || shotDropped))
                {
                    st.FireHoldTimer = FiringHoldSeconds;
                    if (shotDropped || !st.PrevCadenceActive)
                    {
                        st.Kick01 = 1f;
                    }
                }
                else
                {
                    if (shotDropped)
                    {
                        st.Kick01 = 1f;
                    }
                    if (st.FireHoldTimer > 0f)
                    {
                        st.FireHoldTimer = Math.Max(0f, st.FireHoldTimer - dt);
                    }
                }

                isFiring = !isOverloaded && st.FireHoldTimer > 0f;
            }

            bool wasNotFull = st.PrevCharge01 < FullThreshold;
            bool isFull = charge01 >= FullThreshold;

            if ((wasNotFull || st.PrevOverloaded) && isFull && !isOverloaded)
            {
                st.ReadyFlash01 = 1f;
                st.LingerTimer = DefaultLingerSeconds;
            }
            else if (isFiring || isOverloaded || isAlert || keepAwakeExtra || !isFull)
            {
                st.LingerTimer = DefaultLingerSeconds;
            }
            else if (st.LingerTimer > 0f)
            {
                st.LingerTimer = Math.Max(0f, st.LingerTimer - dt);
            }

            bool awake = isFiring
                || isOverloaded
                || isAlert
                || !isFull
                || keepAwakeExtra
                || st.LingerTimer > 0f;

            st.Display01 = Clamp01(Damp(st.Display01, charge01, DisplayDampRate, dt));
            if (Math.Abs(st.Display01 - charge01) < SnapEpsilon)
            {
                st.Display01 = charge01;
            }

            if (st.Display01 >= st.Ghost01)
            {
                st.Ghost01 = st.Display01;
            }
            else
            {
                st.Ghost01 = Clamp01(Damp(st.Ghost01, st.Display01, GhostDrainRate, dt));
                if (st.Ghost01 < st.Display01 || (st.Ghost01 - st.Display01) < SnapEpsilon)
                {
                    st.Ghost01 = st.Display01;
                }
            }

            if (awake)
            {
                st.Opacity01 = Clamp01(Damp(st.Opacity01, 1f, FadeInRate, dt));
                if (1f - st.Opacity01 < EffectZeroEpsilon * 0.5f)
                {
                    st.Opacity01 = 1f;
                }
            }
            else
            {
                st.Opacity01 = Clamp01(Damp(st.Opacity01, 0f, FadeOutRate, dt));
                if (st.Opacity01 < VisibilityEpsilon)
                {
                    st.Opacity01 = 0f;
                }
            }

            bool visible = st.Opacity01 > 0f;
            bool isLow = !isOverloaded && charge01 <= LowThreshold;

            ResolveChannelTint(
                baseR,
                baseG,
                baseB,
                isFiring,
                isLow,
                isOverloaded,
                isAlert,
                pulse01,
                out float colorR,
                out float colorG,
                out float colorB);

            if (pctRounded != st.PrevPercentRounded || st.CachedPercentText == null)
            {
                st.PrevPercentRounded = pctRounded;
                st.CachedPercentText = PercentStrings[pctRounded];
            }

            bool opacityChanged = Math.Abs(st.Opacity01 - st.PrevOpacity01) > ChangeEpsilon
                || visible != st.PrevVisible;
            if (opacityChanged)
            {
                needsRepaint = true;
            }
            else if (!visible)
            {
                needsRepaint = false;
            }
            else
            {
                bool valueChanged = Math.Abs(st.Display01 - st.PrevDisplay01) > ChangeEpsilon
                    || Math.Abs(st.Ghost01 - st.PrevGhost01) > ChangeEpsilon
                    || Math.Abs(st.Kick01 - st.PrevKick01) > ChangeEpsilon
                    || Math.Abs(st.ReadyFlash01 - st.PrevReadyFlash01) > ChangeEpsilon
                    || Math.Abs(colorR - st.PrevColorR) > ColorChangeEpsilon
                    || Math.Abs(colorG - st.PrevColorG) > ColorChangeEpsilon
                    || Math.Abs(colorB - st.PrevColorB) > ColorChangeEpsilon;
                bool animatedActive = isFiring || isOverloaded || isAlert || keepAwakeExtra;
                needsRepaint = valueChanged || animatedActive;
            }

            st.PrevCharge01 = charge01;
            st.PrevReadyShots = safeReadyShots;
            st.PrevOverloaded = isOverloaded;
            st.PrevContinuousFiring = continuousActive;
            st.PrevCadenceActive = cadenceActive;
            st.PrevVisible = visible;
            if (needsRepaint)
            {
                st.PrevOpacity01 = st.Opacity01;
                st.PrevDisplay01 = st.Display01;
                st.PrevGhost01 = st.Ghost01;
                st.PrevKick01 = st.Kick01;
                st.PrevReadyFlash01 = st.ReadyFlash01;
                st.PrevColorR = colorR;
                st.PrevColorG = colorG;
                st.PrevColorB = colorB;
            }

            SpaceReticleGaugeChannelSnapshot snap;
            snap.Charge01 = charge01;
            snap.Display01 = st.Display01;
            snap.Ghost01 = st.Ghost01;
            snap.Opacity01 = st.Opacity01;
            snap.Kick01 = st.Kick01;
            snap.ReadyFlash01 = st.ReadyFlash01;
            snap.Pulse01 = pulse01;
            snap.ChargePercentRounded = pctRounded;
            snap.ReadyShots = safeReadyShots;
            snap.MaxShots = safeMaxShots;
            snap.IsFiring = isFiring;
            snap.IsLow = isLow;
            snap.IsOverloaded = isOverloaded;
            snap.IsAlert = isAlert;
            snap.Visible = visible;
            snap.ColorR = colorR;
            snap.ColorG = colorG;
            snap.ColorB = colorB;
            snap.PercentText = st.CachedPercentText;
            return snap;
        }

        private static string[] BuildPercentStrings()
        {
            var table = new string[101];
            for (int i = 0; i <= 100; i++)
            {
                table[i] = i.ToString() + "%";
            }
            return table;
        }

        private static float Damp(float current, float target, float rate, float dt)
        {
            if (dt <= 0f) return current;
            float t = 1f - (float)Math.Exp(-rate * dt);
            return current + (target - current) * t;
        }

        private static float ExpDampFactor(float rate, float dt)
        {
            if (dt <= 0f) return 1f;
            return (float)Math.Exp(-rate * dt);
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v) || v <= 0f) return 0f;
            if (v >= 1f) return 1f;
            return v;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v) || v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
