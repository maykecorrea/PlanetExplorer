using System;

namespace PlanetDiscover.Core.Mounts
{
    /// <summary>
    /// Reason a mount toggle or mount attempt was rejected.
    /// </summary>
    public enum MountBlockReason
    {
        None = 0,
        SceneDisallowed = 1,
        InCombat = 2
    }

    /// <summary>
    /// Pure-Core combat lock and damage knock-off rules for mounts.
    /// Zero UnityEngine dependencies.
    /// </summary>
    public static class MountCombatRules
    {
        public const float CombatLockSeconds = 6.0f;
        public const float MinKnockOffChance = 0.03f;
        public const float MaxKnockOffChance = 0.95f;
        public const float BaseKnockOffChance = 0.04f;
        public const float DamageRatioScale = 1.55f;
        public const float DamageRatioExponent = 0.90f;
        public const float HoverVehicleFactor = 1.00f;
        public const float BioCyberCreatureFactor = 0.95f;

        /// <summary>
        /// Computes the knock-off probability in [0, 1] for a hit dealt to a mounted hero.
        /// Returns 0f for non-positive damage or maxHp; otherwise clamps into
        /// [MinKnockOffChance, MaxKnockOffChance].
        /// </summary>
        public static float ComputeKnockOffChance01(
            int damage,
            int maxHp,
            MountArchetype archetype = MountArchetype.HoverVehicle,
            MountTravelMode mode = MountTravelMode.GroundHover)
        {
            if (damage <= 0 || maxHp <= 0)
            {
                return 0f;
            }

            double ratio = Clamp01((double)damage / Math.Max(1, maxHp));
            double raw = BaseKnockOffChance + DamageRatioScale * Math.Pow(ratio, DamageRatioExponent);
            double factor = archetype == MountArchetype.BioCyberCreature
                ? BioCyberCreatureFactor
                : HoverVehicleFactor;
            double scaled = raw * factor;
            if (!IsFinite(scaled))
            {
                return 0f;
            }

            return Clamp((float)scaled, MinKnockOffChance, MaxKnockOffChance);
        }

        /// <summary>
        /// Evaluates a roll in [0, 1) against a knock-off probability in [0, 1].
        /// Non-finite inputs never trigger a knock-off.
        /// </summary>
        public static bool ShouldKnockOff(float chance01, double roll01)
        {
            if (!IsFinite(chance01) || !IsFinite(roll01) || chance01 <= 0f)
            {
                return false;
            }

            return Clamp01(roll01) < Clamp01((double)chance01);
        }

        /// <summary>
        /// Computes the knock-off chance for the given hit and evaluates it against roll01.
        /// </summary>
        public static bool RollKnockOff(
            int damage,
            int maxHp,
            double roll01,
            MountArchetype archetype = MountArchetype.HoverVehicle,
            MountTravelMode mode = MountTravelMode.GroundHover)
        {
            float chance01 = ComputeKnockOffChance01(damage, maxHp, archetype, mode);
            return ShouldKnockOff(chance01, roll01);
        }

        /// <summary>
        /// Converts a probability in [0, 1] to a rounded whole percentage in [0, 100].
        /// </summary>
        public static int ToWholePercent(float chance01)
        {
            if (!IsFinite(chance01))
            {
                return 0;
            }

            int percent = (int)Math.Round(Clamp01((double)chance01) * 100.0);
            if (percent < 0)
            {
                return 0;
            }

            return percent > 100 ? 100 : percent;
        }

        /// <summary>
        /// Returns true when scene rules, external combat flags, and the combat lock timer allow mounting.
        /// Treats NaN lock timers as 0f so corrupt state cannot permanently lock mounts.
        /// </summary>
        public static bool CanAttemptMount(bool sceneAllowed, bool externalInCombat, float lockRemainingSeconds)
        {
            float safeLock = float.IsNaN(lockRemainingSeconds) ? 0f : lockRemainingSeconds;
            return sceneAllowed && !externalInCombat && !(safeLock > 0f);
        }

        /// <summary>
        /// Advances the combat lock countdown by deltaSeconds, clamping at 0f and guarding non-finite inputs.
        /// </summary>
        public static float StepCombatLock(float currentRemainingSeconds, float deltaSeconds)
        {
            float current = SanitizeNonNegativeFinite(currentRemainingSeconds);
            if (current <= 0f)
            {
                return 0f;
            }

            float dt = SanitizeNonNegativeFinite(deltaSeconds);
            if (dt <= 0f)
            {
                return current;
            }

            float next = current - dt;
            return !IsFinite(next) || next <= 0f ? 0f : next;
        }

        /// <summary>
        /// Extends the combat lock timer to at least lockSeconds without shortening an active longer lock.
        /// </summary>
        public static float RefreshCombatLock(float currentRemainingSeconds, float lockSeconds = CombatLockSeconds)
        {
            float current = SanitizeNonNegativeFinite(currentRemainingSeconds);
            float requested = SanitizeNonNegativeFinite(lockSeconds);
            return requested > current ? requested : current;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static float SanitizeNonNegativeFinite(float value)
        {
            return IsFinite(value) && value > 0f ? value : 0f;
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value) || value <= 0.0)
            {
                return 0.0;
            }

            return value >= 1.0 ? 1.0 : value;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value))
            {
                return min;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
