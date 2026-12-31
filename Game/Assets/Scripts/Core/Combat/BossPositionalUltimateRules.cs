using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Canonical arena geometry patterns for fair, telegraphed positional boss ultimates.
    /// Pure C# Core (zero engine dependencies).
    /// </summary>
    public enum PositionalUltimatePattern
    {
        SafePocketCircles = 0,
        SweepingStraightLines = 1,
        ClockRays360 = 2,
        ExpandingShockRings = 3,
        MultiBeatSequence = 4
    }

    /// <summary>
    /// Deterministic lifecycle phases for a positional ultimate encounter beat.
    /// </summary>
    public enum BossUltimatePhase
    {
        Idle = 0,
        Telegraph = 1,
        Active = 2,
        Vulnerable = 3,
        Completed = 4
    }

    /// <summary>
    /// Circular safe pocket on the arena XZ plane where players avoid arena-wide damage.
    /// </summary>
    public readonly struct SafePocketZone
    {
        public readonly float CenterX;
        public readonly float CenterZ;
        public readonly float Radius;

        public SafePocketZone(float centerX, float centerZ, float radius)
        {
            CenterX = BossPositionalUltimateRules.IsFinite(centerX) ? centerX : 0f;
            CenterZ = BossPositionalUltimateRules.IsFinite(centerZ) ? centerZ : 0f;
            Radius = BossPositionalUltimateRules.IsFinite(radius) && radius > 0f ? radius : 0f;
        }
    }

    /// <summary>
    /// Oriented straight sweeping line segment (ribbon) on the arena XZ plane.
    /// </summary>
    public readonly struct SweepingLineZone
    {
        public readonly float OriginX;
        public readonly float OriginZ;
        public readonly float DirX;
        public readonly float DirZ;
        public readonly float Length;
        public readonly float HalfWidth;

        public SweepingLineZone(float originX, float originZ, float dirX, float dirZ, float length, float halfWidth)
        {
            OriginX = BossPositionalUltimateRules.IsFinite(originX) ? originX : 0f;
            OriginZ = BossPositionalUltimateRules.IsFinite(originZ) ? originZ : 0f;

            float dx = BossPositionalUltimateRules.IsFinite(dirX) ? dirX : 0f;
            float dz = BossPositionalUltimateRules.IsFinite(dirZ) ? dirZ : 0f;
            double lenSq = (double)dx * dx + (double)dz * dz;
            if (lenSq > 1e-12)
            {
                double inv = 1.0 / Math.Sqrt(lenSq);
                DirX = (float)(dx * inv);
                DirZ = (float)(dz * inv);
            }
            else
            {
                DirX = 0f;
                DirZ = 0f;
            }

            Length = BossPositionalUltimateRules.IsFinite(length) && length > 0f ? length : 0f;
            HalfWidth = BossPositionalUltimateRules.IsFinite(halfWidth) && halfWidth >= 0f ? halfWidth : 0f;
        }
    }

    /// <summary>
    /// Configuration for radial 360-degree rotating clock rays with optional blink gap window.
    /// </summary>
    public readonly struct ClockRayConfig
    {
        public readonly float OriginX;
        public readonly float OriginZ;
        public readonly float OuterRadius;
        public readonly int RayCount;
        public readonly float RayHalfWidthRad;
        public readonly float PhaseRad;
        public readonly bool BlinkGapActive;

        public ClockRayConfig(
            float originX,
            float originZ,
            float outerRadius,
            int rayCount,
            float rayHalfWidthRad,
            float phaseRad,
            bool blinkGapActive = false)
        {
            OriginX = BossPositionalUltimateRules.IsFinite(originX) ? originX : 0f;
            OriginZ = BossPositionalUltimateRules.IsFinite(originZ) ? originZ : 0f;
            OuterRadius = BossPositionalUltimateRules.IsFinite(outerRadius) && outerRadius > 0f ? outerRadius : 0f;
            RayCount = rayCount > 0 ? rayCount : 0;
            RayHalfWidthRad = BossPositionalUltimateRules.IsFinite(rayHalfWidthRad) && rayHalfWidthRad >= 0f
                ? rayHalfWidthRad
                : 0f;
            PhaseRad = BossPositionalUltimateRules.IsFinite(phaseRad) ? phaseRad : 0f;
            BlinkGapActive = blinkGapActive;
        }
    }

    /// <summary>
    /// Expanding concentric annulus (donut) hazard zone on the arena XZ plane.
    /// </summary>
    public readonly struct ShockRingZone
    {
        public readonly float OriginX;
        public readonly float OriginZ;
        public readonly float InnerRadius;
        public readonly float OuterRadius;

        public ShockRingZone(float originX, float originZ, float innerRadius, float outerRadius)
        {
            OriginX = BossPositionalUltimateRules.IsFinite(originX) ? originX : 0f;
            OriginZ = BossPositionalUltimateRules.IsFinite(originZ) ? originZ : 0f;
            InnerRadius = BossPositionalUltimateRules.IsFinite(innerRadius) && innerRadius >= 0f ? innerRadius : 0f;
            OuterRadius = BossPositionalUltimateRules.IsFinite(outerRadius) && outerRadius >= 0f ? outerRadius : 0f;
        }
    }

    /// <summary>
    /// Definition of a single choreography beat inside a boss positional ultimate.
    /// DamageFractionMaxHp is always clamped into [0.75f, 0.95f].
    /// </summary>
    public sealed class BossUltimateBeatDef
    {
        public PositionalUltimatePattern Pattern { get; }
        public float BeatDelaySec { get; }
        public float CastSec { get; }
        public float ActiveSec { get; }
        public float DamageFractionMaxHp { get; }
        public IReadOnlyList<SafePocketZone> SafePockets { get; }
        public int RayCount { get; }
        public float RayHalfWidthRad { get; }
        public float SpinRadPerSec { get; }
        public float BlinkCycleSec { get; }
        public float BlinkGapFraction { get; }
        public float LineWidth { get; }
        public int LineCount { get; }
        public float InnerRadius { get; }
        public float OuterRadius { get; }

        public BossUltimateBeatDef(
            PositionalUltimatePattern pattern,
            float beatDelaySec,
            float castSec,
            float activeSec,
            float damageFractionMaxHp,
            IReadOnlyList<SafePocketZone> safePockets = null,
            int rayCount = 0,
            float lineWidth = 0f,
            float outerRadius = 0f,
            float innerRadius = 0f,
            float rayHalfWidthRad = 0.085f,
            float spinRadPerSec = 0.65f,
            float blinkCycleSec = 0f,
            float blinkGapFraction = 0f,
            int lineCount = 0)
        {
            Pattern = pattern;
            BeatDelaySec = BossPositionalUltimateRules.SanitizeNonNegative(beatDelaySec);
            CastSec = BossPositionalUltimateRules.SanitizeNonNegative(castSec);
            ActiveSec = BossPositionalUltimateRules.SanitizeNonNegative(activeSec);
            DamageFractionMaxHp = BossPositionalUltimateRules.ClampUltimateDamageFraction(damageFractionMaxHp);

            if (safePockets != null && safePockets.Count > 0)
            {
                var copy = new SafePocketZone[safePockets.Count];
                for (int i = 0; i < safePockets.Count; i++)
                    copy[i] = safePockets[i];
                SafePockets = new ReadOnlyCollection<SafePocketZone>(copy);
            }
            else
            {
                SafePockets = Array.Empty<SafePocketZone>();
            }

            RayCount = rayCount > 0 ? rayCount : 0;
            RayHalfWidthRad = BossPositionalUltimateRules.SanitizeNonNegative(rayHalfWidthRad);
            SpinRadPerSec = BossPositionalUltimateRules.IsFinite(spinRadPerSec) ? spinRadPerSec : 0f;
            BlinkCycleSec = BossPositionalUltimateRules.SanitizeNonNegative(blinkCycleSec);
            BlinkGapFraction = BossPositionalUltimateRules.Clamp01(blinkGapFraction);
            LineWidth = BossPositionalUltimateRules.SanitizeNonNegative(lineWidth);
            LineCount = lineCount > 0 ? lineCount : 0;
            InnerRadius = BossPositionalUltimateRules.SanitizeNonNegative(innerRadius);
            OuterRadius = BossPositionalUltimateRules.SanitizeNonNegative(outerRadius);
        }
    }

    /// <summary>
    /// Full definition of a boss or apex positional ultimate skill.
    /// DamageFractionMaxHp is strictly clamped into [0.75f, 0.95f].
    /// </summary>
    public sealed class BossPositionalUltimateDef
    {
        public string SkillId { get; }
        public string OwnerId { get; }
        public PositionalUltimatePattern Pattern { get; }
        public float TotalCastSec { get; }
        public float TotalActiveSec { get; }
        public float DamageFractionMaxHp { get; }
        public float ArenaRadiusMeters { get; }
        public float PostUltVulnerableSec { get; }
        public IReadOnlyList<BossUltimateBeatDef> Beats { get; }

        public BossPositionalUltimateDef(
            string skillId,
            string ownerId,
            PositionalUltimatePattern pattern,
            float totalCastSec,
            float totalActiveSec,
            float damageFractionMaxHp,
            float arenaRadiusMeters,
            IReadOnlyList<BossUltimateBeatDef> beats = null,
            float postUltVulnerableSec = BossPositionalUltimateRules.PostUltVulnerableDurationSec)
        {
            SkillId = skillId != null ? skillId.Trim() : string.Empty;
            OwnerId = ownerId != null ? ownerId.Trim() : string.Empty;
            Pattern = pattern;
            DamageFractionMaxHp = BossPositionalUltimateRules.ClampUltimateDamageFraction(damageFractionMaxHp);
            ArenaRadiusMeters = BossPositionalUltimateRules.IsFinite(arenaRadiusMeters) && arenaRadiusMeters > 0f
                ? arenaRadiusMeters
                : 28f;
            PostUltVulnerableSec = BossPositionalUltimateRules.IsFinite(postUltVulnerableSec) && postUltVulnerableSec > 0f
                ? postUltVulnerableSec
                : BossPositionalUltimateRules.PostUltVulnerableDurationSec;

            if (beats != null && beats.Count > 0)
            {
                var copy = new BossUltimateBeatDef[beats.Count];
                float castSum = 0f;
                float activeSum = 0f;
                for (int i = 0; i < beats.Count; i++)
                {
                    copy[i] = beats[i] ?? throw new ArgumentNullException(nameof(beats), "Beat entry cannot be null.");
                    castSum += copy[i].CastSec;
                    activeSum += copy[i].ActiveSec;
                }
                Beats = new ReadOnlyCollection<BossUltimateBeatDef>(copy);
                TotalCastSec = BossPositionalUltimateRules.IsFinite(totalCastSec) && totalCastSec > 0f
                    ? totalCastSec
                    : castSum;
                TotalActiveSec = BossPositionalUltimateRules.IsFinite(totalActiveSec) && totalActiveSec > 0f
                    ? totalActiveSec
                    : activeSum;
            }
            else
            {
                Beats = Array.Empty<BossUltimateBeatDef>();
                TotalCastSec = BossPositionalUltimateRules.SanitizeNonNegative(totalCastSec);
                TotalActiveSec = BossPositionalUltimateRules.SanitizeNonNegative(totalActiveSec);
            }
        }
    }

    /// <summary>
    /// Mutable runtime state stepped deterministically by <see cref="BossPositionalUltimateRules.StepState"/>.
    /// </summary>
    public sealed class BossPositionalUltimateState
    {
        public bool IsActive { get; set; }
        public PositionalUltimatePattern Pattern { get; set; }
        public int CurrentBeatIndex { get; set; }
        public float ElapsedSec { get; set; }
        public float BeatElapsedSec { get; set; }
        public BossUltimatePhase Phase { get; set; }
        public bool IsVulnerableWindow { get; set; }
        public float VulnerableRemainingSec { get; set; }
        public float ActiveAngleRad { get; set; }
        public bool BlinkGapActive { get; set; }

        public float DamageTakenMultiplier =>
            IsVulnerableWindow ? BossPositionalUltimateRules.PostUltVulnerableDamageTakenMult : 1f;

        public void Reset()
        {
            IsActive = false;
            Pattern = PositionalUltimatePattern.SafePocketCircles;
            CurrentBeatIndex = 0;
            ElapsedSec = 0f;
            BeatElapsedSec = 0f;
            Phase = BossUltimatePhase.Idle;
            IsVulnerableWindow = false;
            VulnerableRemainingSec = 0f;
            ActiveAngleRad = 0f;
            BlinkGapActive = false;
        }
    }

    /// <summary>
    /// Deterministic positional ultimate damage policy, XZ hit geometry evaluators,
    /// phase state machine, and showcase presets for Drive Bosses, Boss Faltando, and Planetary Apex bosses.
    /// </summary>
    public static class BossPositionalUltimateRules
    {
        public const float MinUltimateDamageFraction = 0.75f;
        public const float MaxUltimateDamageFraction = 0.95f;
        public const float DefaultUltimateDamageFraction = 0.85f;
        public const float PostUltVulnerableDurationSec = 3.5f;
        public const float PostUltVulnerableDamageTakenMult = 1.35f;
        public const float GuardMitigationMultiplier = 0.50f;

        private const double TwoPi = Math.PI * 2.0;
        private const float DefaultFallbackSpinRadPerSec = 0.78539816f;
        private const double AngleEpsilon = 1e-5;

        private static readonly IReadOnlyList<BossPositionalUltimateDef> s_allPresets;
        private static readonly Dictionary<string, BossPositionalUltimateDef> s_presetsBySkillId;

        public static IReadOnlyList<BossPositionalUltimateDef> AllPresets => s_allPresets;

        static BossPositionalUltimateRules()
        {
            var list = BuildShowcasePresets();
            s_allPresets = new ReadOnlyCollection<BossPositionalUltimateDef>(list);
            s_presetsBySkillId = new Dictionary<string, BossPositionalUltimateDef>(list.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                BossPositionalUltimateDef def = list[i];
                if (!string.IsNullOrEmpty(def.SkillId))
                    s_presetsBySkillId[def.SkillId] = def;
            }
        }

        /// <summary>
        /// Clamps any raw ultimate damage fraction strictly into [0.75f, 0.95f].
        /// NaN and non-positive values map to 0.85f.
        /// </summary>
        public static float ClampUltimateDamageFraction(float raw)
        {
            if (float.IsNaN(raw) || raw <= 0f)
                return DefaultUltimateDamageFraction;
            if (raw < MinUltimateDamageFraction)
                return MinUltimateDamageFraction;
            if (raw > MaxUltimateDamageFraction)
                return MaxUltimateDamageFraction;
            return raw;
        }

        /// <summary>
        /// Returns true when the player is inside the arena disc and NOT inside any safe pocket circle.
        /// </summary>
        public static bool EvaluateSafePocketHit(
            float playerX,
            float playerZ,
            float originX,
            float originZ,
            float arenaRadius,
            IReadOnlyList<SafePocketZone> pockets)
        {
            if (!IsFinite(playerX) || !IsFinite(playerZ) ||
                !IsFinite(originX) || !IsFinite(originZ) ||
                !IsFinite(arenaRadius) || arenaRadius <= 0f)
            {
                return false;
            }

            double dxArena = (double)playerX - originX;
            double dzArena = (double)playerZ - originZ;
            double arenaSq = (double)arenaRadius * arenaRadius;
            if (dxArena * dxArena + dzArena * dzArena > arenaSq)
                return false;

            if (pockets != null)
            {
                for (int i = 0; i < pockets.Count; i++)
                {
                    SafePocketZone pocket = pockets[i];
                    if (!IsFinite(pocket.CenterX) || !IsFinite(pocket.CenterZ) ||
                        !IsFinite(pocket.Radius) || pocket.Radius <= 0f)
                    {
                        continue;
                    }

                    double dx = (double)playerX - pocket.CenterX;
                    double dz = (double)playerZ - pocket.CenterZ;
                    double rSq = (double)pocket.Radius * pocket.Radius;
                    if (dx * dx + dz * dz <= rSq)
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Returns true when the XZ distance from the player to the sweeping line segment is &lt;= HalfWidth.
        /// </summary>
        public static bool EvaluateSweepingLineHit(float playerX, float playerZ, SweepingLineZone line)
        {
            if (!IsFinite(playerX) || !IsFinite(playerZ) ||
                !IsFinite(line.OriginX) || !IsFinite(line.OriginZ) ||
                !IsFinite(line.DirX) || !IsFinite(line.DirZ) ||
                !IsFinite(line.Length) || !IsFinite(line.HalfWidth) ||
                line.Length <= 0f || line.HalfWidth < 0f)
            {
                return false;
            }

            double dirLenSq = (double)line.DirX * line.DirX + (double)line.DirZ * line.DirZ;
            if (dirLenSq <= 1e-12)
                return false;

            double invDir = 1.0 / Math.Sqrt(dirLenSq);
            double nx = line.DirX * invDir;
            double nz = line.DirZ * invDir;

            double px = (double)playerX - line.OriginX;
            double pz = (double)playerZ - line.OriginZ;
            double proj = px * nx + pz * nz;
            if (proj < 0.0)
                proj = 0.0;
            else if (proj > line.Length)
                proj = line.Length;

            double cx = nx * proj;
            double cz = nz * proj;
            double dx = px - cx;
            double dz = pz - cz;
            double hw = line.HalfWidth;
            return dx * dx + dz * dz <= hw * hw;
        }

        /// <summary>
        /// Returns true when blink gap is inactive, the player is inside OuterRadius,
        /// and the angular distance to the nearest radial ray is &lt;= RayHalfWidthRad.
        /// </summary>
        public static bool EvaluateClockRayHit(float playerX, float playerZ, ClockRayConfig cfg)
        {
            if (cfg.BlinkGapActive)
                return false;

            if (!IsFinite(playerX) || !IsFinite(playerZ) ||
                !IsFinite(cfg.OriginX) || !IsFinite(cfg.OriginZ) ||
                !IsFinite(cfg.OuterRadius) || cfg.OuterRadius <= 0f ||
                cfg.RayCount <= 0 ||
                !IsFinite(cfg.RayHalfWidthRad) || cfg.RayHalfWidthRad < 0f ||
                !IsFinite(cfg.PhaseRad))
            {
                return false;
            }

            double dx = (double)playerX - cfg.OriginX;
            double dz = (double)playerZ - cfg.OriginZ;
            double distSq = dx * dx + dz * dz;
            double outerSq = (double)cfg.OuterRadius * cfg.OuterRadius;
            if (distSq > outerSq)
                return false;

            if (distSq <= 1e-10)
                return true;

            double step = TwoPi / cfg.RayCount;
            double angle = Math.Atan2(dz, dx);
            double delta = PositiveMod(angle - cfg.PhaseRad, step);
            double angDist = Math.Min(delta, step - delta);
            return angDist <= cfg.RayHalfWidthRad + AngleEpsilon;
        }

        /// <summary>
        /// Returns true when the player stands within the expanding shockwave annulus [InnerRadius, OuterRadius].
        /// </summary>
        public static bool EvaluateExpandingRingHit(float playerX, float playerZ, ShockRingZone ring)
        {
            if (!IsFinite(playerX) || !IsFinite(playerZ) ||
                !IsFinite(ring.OriginX) || !IsFinite(ring.OriginZ) ||
                !IsFinite(ring.InnerRadius) || !IsFinite(ring.OuterRadius) ||
                ring.InnerRadius < 0f || ring.OuterRadius <= 0f ||
                ring.OuterRadius < ring.InnerRadius)
            {
                return false;
            }

            double dx = (double)playerX - ring.OriginX;
            double dz = (double)playerZ - ring.OriginZ;
            double distSq = dx * dx + dz * dz;
            double innerSq = (double)ring.InnerRadius * ring.InnerRadius;
            double outerSq = (double)ring.OuterRadius * ring.OuterRadius;
            return distSq >= innerSq && distSq <= outerSq;
        }

        /// <summary>
        /// Computes fair positional-ultimate damage from player MaxHP, strictly clamping the base fraction
        /// into [0.75f, 0.95f], applying optional <see cref="BossTierStats.DamageMultiplier"/> scaling,
        /// and applying active guard mitigation.
        /// </summary>
        public static float ComputeFinalDamage(
            float playerMaxHp,
            float clampedFraction,
            float tierDamageMultiplier = 1f,
            bool playerInGuard = false)
        {
            if (!IsFinite(playerMaxHp) || playerMaxHp <= 0f)
                return 0f;

            float baseFraction = ClampUltimateDamageFraction(clampedFraction);
            float tierMult = IsFinite(tierDamageMultiplier) && tierDamageMultiplier > 0f
                ? tierDamageMultiplier
                : 1f;
            float guardMult = playerInGuard ? GuardMitigationMultiplier : 1f;
            return playerMaxHp * baseFraction * tierMult * guardMult;
        }

        /// <summary>
        /// Initializes a runtime ultimate state to start telegraphing the first beat of <paramref name="def"/>.
        /// </summary>
        public static void BeginState(BossPositionalUltimateState state, BossPositionalUltimateDef def)
        {
            if (state == null || def == null)
                return;

            state.Reset();
            state.IsActive = true;
            state.Phase = BossUltimatePhase.Telegraph;
            state.Pattern = def.Beats.Count > 0 ? def.Beats[0].Pattern : def.Pattern;
        }

        /// <summary>
        /// Deterministically steps a positional ultimate state machine forward by <paramref name="dt"/> seconds.
        /// Rejects NaN, non-positive, and infinite deltas without corrupting state.
        /// Triggers the post-ultimate vulnerability window once all beats complete.
        /// </summary>
        public static bool StepState(BossPositionalUltimateState state, BossPositionalUltimateDef def, float dt)
        {
            if (state == null || def == null || !state.IsActive || !(dt > 0f) || float.IsInfinity(dt))
                return false;

            if (!IsFinite(state.ElapsedSec) || state.ElapsedSec < 0f)
                state.ElapsedSec = 0f;
            if (!IsFinite(state.ActiveAngleRad))
                state.ActiveAngleRad = 0f;
            if (!IsFinite(state.VulnerableRemainingSec) || state.VulnerableRemainingSec < 0f)
                state.VulnerableRemainingSec = 0f;

            if (state.Phase == BossUltimatePhase.Idle)
            {
                state.Phase = BossUltimatePhase.Telegraph;
                state.Pattern = def.Beats.Count > 0 ? def.Beats[0].Pattern : def.Pattern;
            }

            if (state.IsVulnerableWindow || state.Phase == BossUltimatePhase.Vulnerable)
            {
                state.ElapsedSec += dt;
                state.VulnerableRemainingSec -= dt;
                state.BlinkGapActive = false;

                if (state.VulnerableRemainingSec <= 0f)
                {
                    state.VulnerableRemainingSec = 0f;
                    state.IsVulnerableWindow = false;
                    state.IsActive = false;
                    state.Phase = BossUltimatePhase.Completed;
                }
                else
                {
                    state.IsVulnerableWindow = true;
                    state.Phase = BossUltimatePhase.Vulnerable;
                }

                return true;
            }

            if (state.Phase == BossUltimatePhase.Completed)
            {
                state.IsActive = false;
                return false;
            }

            float vulnDuration = def.PostUltVulnerableSec > 0f
                ? def.PostUltVulnerableSec
                : PostUltVulnerableDurationSec;

            state.ElapsedSec += dt;

            if (def.Beats.Count > 0)
            {
                float cursor = 0f;
                for (int i = 0; i < def.Beats.Count; i++)
                {
                    BossUltimateBeatDef beat = def.Beats[i];
                    float beatStart = cursor + beat.BeatDelaySec;
                    float beatCastEnd = beatStart + beat.CastSec;
                    float beatActiveEnd = beatCastEnd + beat.ActiveSec;

                    if (state.ElapsedSec < beatActiveEnd)
                    {
                        state.CurrentBeatIndex = i;
                        state.Pattern = beat.Pattern;
                        state.BeatElapsedSec = Math.Max(0f, state.ElapsedSec - beatStart);

                        if (state.ElapsedSec < beatCastEnd)
                        {
                            state.Phase = BossUltimatePhase.Telegraph;
                            state.BlinkGapActive = false;
                        }
                        else
                        {
                            state.Phase = BossUltimatePhase.Active;
                            float activeElapsed = state.ElapsedSec - beatCastEnd;
                            state.ActiveAngleRad = WrapTwoPi(beat.SpinRadPerSec * activeElapsed);
                            state.BlinkGapActive = EvaluateBlinkGap(beat, activeElapsed);
                        }

                        return true;
                    }

                    cursor = beatActiveEnd;
                }

                EnterVulnerableWindow(state, def.Beats.Count - 1, vulnDuration);
                return true;
            }

            state.CurrentBeatIndex = 0;
            state.Pattern = def.Pattern;
            state.BeatElapsedSec = state.ElapsedSec;

            float castEnd = def.TotalCastSec;
            float activeEnd = castEnd + def.TotalActiveSec;
            if (state.ElapsedSec < castEnd)
            {
                state.Phase = BossUltimatePhase.Telegraph;
                state.BlinkGapActive = false;
            }
            else if (state.ElapsedSec < activeEnd)
            {
                state.Phase = BossUltimatePhase.Active;
                float activeElapsed = state.ElapsedSec - castEnd;
                state.ActiveAngleRad = WrapTwoPi(DefaultFallbackSpinRadPerSec * activeElapsed);
                state.BlinkGapActive = false;
            }
            else
            {
                EnterVulnerableWindow(state, 0, vulnDuration);
            }

            return true;
        }

        /// <summary>
        /// Looks up a showcase positional-ultimate preset by skill ID (case-insensitive).
        /// Covers bf_38_s6, bf_27_s6, bf_32_s6, bf_39_s6, db_110..db_128 slot-5 ultimates,
        /// and the 9 Planetary Apex slot-5 ultimates.
        /// </summary>
        public static BossPositionalUltimateDef TryGetPresetForSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return null;

            s_presetsBySkillId.TryGetValue(skillId.Trim(), out BossPositionalUltimateDef preset);
            return preset;
        }

        /// <summary>
        /// Looks up a showcase positional-ultimate preset by skill ID (case-insensitive).
        /// </summary>
        public static bool TryGetPresetForSkill(string skillId, out BossPositionalUltimateDef preset)
        {
            preset = TryGetPresetForSkill(skillId);
            return preset != null;
        }

        internal static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        internal static float SanitizeNonNegative(float value)
        {
            return IsFinite(value) && value > 0f ? value : 0f;
        }

        internal static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
                return 0f;
            if (value >= 1f)
                return 1f;
            return value;
        }

        private static void EnterVulnerableWindow(BossPositionalUltimateState state, int finalBeatIndex, float durationSec)
        {
            state.CurrentBeatIndex = finalBeatIndex;
            state.Phase = BossUltimatePhase.Vulnerable;
            state.IsVulnerableWindow = true;
            state.VulnerableRemainingSec = durationSec;
            state.BlinkGapActive = false;
        }

        private static bool EvaluateBlinkGap(BossUltimateBeatDef beat, float activeElapsed)
        {
            if (beat.Pattern != PositionalUltimatePattern.ClockRays360)
                return false;
            if (beat.BlinkCycleSec <= 0f || beat.BlinkGapFraction <= 0f)
                return false;

            float cyclePos = activeElapsed % beat.BlinkCycleSec;
            float onDuration = beat.BlinkCycleSec * (1f - beat.BlinkGapFraction);
            return cyclePos >= onDuration;
        }

        private static float WrapTwoPi(float radians)
        {
            if (!IsFinite(radians))
                return 0f;
            return (float)PositiveMod(radians, TwoPi);
        }

        private static double PositiveMod(double value, double modulus)
        {
            double r = value % modulus;
            return r < 0.0 ? r + modulus : r;
        }

        private static SafePocketZone[] BuildRadialPockets(int count, float orbitRadius, float pocketRadius, float startAngleRad = 0f)
        {
            var pockets = new SafePocketZone[count];
            for (int i = 0; i < count; i++)
            {
                double angle = startAngleRad + (TwoPi * i) / count;
                float cx = (float)(Math.Cos(angle) * orbitRadius);
                float cz = (float)(Math.Sin(angle) * orbitRadius);
                pockets[i] = new SafePocketZone(cx, cz, pocketRadius);
            }
            return pockets;
        }

        private static List<BossPositionalUltimateDef> BuildShowcasePresets()
        {
            return new List<BossPositionalUltimateDef>(25)
            {
                // -----------------------------------------------------------------
                // Boss Faltando showcase ultimates (4)
                // -----------------------------------------------------------------
                // bf_38: Imperatriz Mariposa do Eclipse (Stained-Glass Eclipse Storm)
                new BossPositionalUltimateDef(
                    skillId: "bf_38_s6",
                    ownerId: "bf_38",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 2.90f,
                    totalActiveSec: 6.60f,
                    damageFractionMaxHp: 0.90f,
                    arenaRadiusMeters: 38f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 2.90f,
                            activeSec: 6.60f,
                            damageFractionMaxHp: 0.90f,
                            safePockets: BuildRadialPockets(3, 10.5f, 3.2f, 0.35f),
                            rayCount: 8,
                            outerRadius: 38f,
                            rayHalfWidthRad: 0.075f,
                            spinRadPerSec: 0.55f,
                            blinkCycleSec: 0.90f,
                            blinkGapFraction: 0.33f)
                    }),

                // bf_27: Alquimista da Praga (Grand Apothecary Miasma Crucible)
                new BossPositionalUltimateDef(
                    skillId: "bf_27_s6",
                    ownerId: "bf_27",
                    pattern: PositionalUltimatePattern.MultiBeatSequence,
                    totalCastSec: 3.20f,
                    totalActiveSec: 7.00f,
                    damageFractionMaxHp: 0.94f,
                    arenaRadiusMeters: 34f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 1.60f,
                            activeSec: 3.50f,
                            damageFractionMaxHp: 0.94f,
                            safePockets: BuildRadialPockets(3, 11.0f, 3.4f, 0.0f),
                            outerRadius: 34f),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0.20f,
                            castSec: 1.60f,
                            activeSec: 3.50f,
                            damageFractionMaxHp: 0.94f,
                            rayCount: 4,
                            outerRadius: 34f,
                            rayHalfWidthRad: 0.095f,
                            spinRadPerSec: 0.55f,
                            blinkCycleSec: 1.10f,
                            blinkGapFraction: 0.30f)
                    }),

                // bf_32: Rei-Sapo da Coroa Musgosa (Bog-King Resonance Tsunami)
                new BossPositionalUltimateDef(
                    skillId: "bf_32_s6",
                    ownerId: "bf_32",
                    pattern: PositionalUltimatePattern.ExpandingShockRings,
                    totalCastSec: 3.00f,
                    totalActiveSec: 6.80f,
                    damageFractionMaxHp: 0.89f,
                    arenaRadiusMeters: 36f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 3.00f,
                            activeSec: 6.80f,
                            damageFractionMaxHp: 0.89f,
                            safePockets: BuildRadialPockets(2, 11.5f, 3.5f, 0.785f),
                            outerRadius: 36f,
                            innerRadius: 4.0f)
                    }),

                // bf_39: Kraken-Cerebro dos Olhos Aureos (Golden-Eye Omni-Gaze Singularity)
                new BossPositionalUltimateDef(
                    skillId: "bf_39_s6",
                    ownerId: "bf_39",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.20f,
                    totalActiveSec: 7.20f,
                    damageFractionMaxHp: 0.95f,
                    arenaRadiusMeters: 40f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.20f,
                            activeSec: 7.20f,
                            damageFractionMaxHp: 0.95f,
                            rayCount: 9,
                            outerRadius: 40f,
                            rayHalfWidthRad: 0.080f,
                            spinRadPerSec: 0.72f,
                            blinkCycleSec: 0.85f,
                            blinkGapFraction: 0.33f)
                    }),

                // -----------------------------------------------------------------
                // DriveBossPackCatalog slot-5 ultimates (db_110..db_128, 19)
                // -----------------------------------------------------------------
                new BossPositionalUltimateDef(
                    skillId: "db_110_capitao_nevoa_s6",
                    ownerId: "db_110_capitao_nevoa",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.20f,
                    totalActiveSec: 5.80f,
                    damageFractionMaxHp: 0.86f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.20f,
                            activeSec: 5.80f,
                            damageFractionMaxHp: 0.86f,
                            safePockets: BuildRadialPockets(2, 9.5f, 3.2f, 0.0f),
                            rayCount: 4,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.14f,
                            spinRadPerSec: 0.52f,
                            blinkCycleSec: 1.70f,
                            blinkGapFraction: 0.29f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_111_tita_carmesim_s6",
                    ownerId: "db_111_tita_carmesim",
                    pattern: PositionalUltimatePattern.SafePocketCircles,
                    totalCastSec: 3.00f,
                    totalActiveSec: 5.40f,
                    damageFractionMaxHp: 0.75f,
                    arenaRadiusMeters: 24f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 3.00f,
                            activeSec: 5.40f,
                            damageFractionMaxHp: 0.75f,
                            safePockets: BuildRadialPockets(3, 8.5f, 3.2f, 0.52f),
                            lineWidth: 2.6f,
                            outerRadius: 24f,
                            lineCount: 3)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_112_comandante_fenda_s6",
                    ownerId: "db_112_comandante_fenda",
                    pattern: PositionalUltimatePattern.SweepingStraightLines,
                    totalCastSec: 3.10f,
                    totalActiveSec: 4.80f,
                    damageFractionMaxHp: 0.84f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 3.10f,
                            activeSec: 4.80f,
                            damageFractionMaxHp: 0.84f,
                            safePockets: BuildRadialPockets(2, 9.0f, 3.0f, 0.785f),
                            lineWidth: 2.2f,
                            outerRadius: 28f,
                            lineCount: 8)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_113_vanguarda_bicefala_s6",
                    ownerId: "db_113_vanguarda_bicefala",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.40f,
                    totalActiveSec: 5.20f,
                    damageFractionMaxHp: 0.88f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.40f,
                            activeSec: 5.20f,
                            damageFractionMaxHp: 0.88f,
                            safePockets: BuildRadialPockets(2, 10.0f, 3.2f, 0.0f),
                            rayCount: 8,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.085f,
                            spinRadPerSec: 0.60f,
                            blinkCycleSec: 1.30f,
                            blinkGapFraction: 0.35f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_114_arauto_runico_s6",
                    ownerId: "db_114_arauto_runico",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.50f,
                    totalActiveSec: 5.60f,
                    damageFractionMaxHp: 0.88f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.50f,
                            activeSec: 5.60f,
                            damageFractionMaxHp: 0.88f,
                            safePockets: BuildRadialPockets(1, 9.0f, 3.0f, 0.0f),
                            rayCount: 6,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.095f,
                            spinRadPerSec: 0.58f,
                            blinkCycleSec: 1.10f,
                            blinkGapFraction: 0.32f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_115_senhor_draconico_s6",
                    ownerId: "db_115_senhor_draconico",
                    pattern: PositionalUltimatePattern.SweepingStraightLines,
                    totalCastSec: 3.30f,
                    totalActiveSec: 4.90f,
                    damageFractionMaxHp: 0.90f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 3.30f,
                            activeSec: 4.90f,
                            damageFractionMaxHp: 0.90f,
                            safePockets: BuildRadialPockets(2, 10.0f, 3.2f, 1.57f),
                            lineWidth: 3.2f,
                            outerRadius: 28f,
                            lineCount: 3)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_116_lobo_astral_s6",
                    ownerId: "db_116_lobo_astral",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 2.90f,
                    totalActiveSec: 4.80f,
                    damageFractionMaxHp: 0.82f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 2.90f,
                            activeSec: 4.80f,
                            damageFractionMaxHp: 0.82f,
                            safePockets: BuildRadialPockets(2, 9.5f, 3.1f, 0.25f),
                            rayCount: 12,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.065f,
                            spinRadPerSec: 0.78f,
                            blinkCycleSec: 1.00f,
                            blinkGapFraction: 0.35f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_117_colosso_ametista_s6",
                    ownerId: "db_117_colosso_ametista",
                    pattern: PositionalUltimatePattern.ExpandingShockRings,
                    totalCastSec: 3.20f,
                    totalActiveSec: 5.00f,
                    damageFractionMaxHp: 0.80f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 3.20f,
                            activeSec: 5.00f,
                            damageFractionMaxHp: 0.80f,
                            safePockets: BuildRadialPockets(3, 9.5f, 3.0f, 0.0f),
                            outerRadius: 28f,
                            innerRadius: 3.5f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_118_arquiteto_soberano_s6",
                    ownerId: "db_118_arquiteto_soberano",
                    pattern: PositionalUltimatePattern.MultiBeatSequence,
                    totalCastSec: 4.00f,
                    totalActiveSec: 6.40f,
                    damageFractionMaxHp: 0.95f,
                    arenaRadiusMeters: 32f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 1.40f,
                            activeSec: 2.20f,
                            damageFractionMaxHp: 0.92f,
                            rayCount: 10,
                            outerRadius: 32f,
                            rayHalfWidthRad: 0.072f,
                            spinRadPerSec: 0.82f,
                            blinkCycleSec: 0.95f,
                            blinkGapFraction: 0.34f),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0.15f,
                            castSec: 1.25f,
                            activeSec: 2.00f,
                            damageFractionMaxHp: 0.93f,
                            lineWidth: 2.8f,
                            outerRadius: 32f,
                            lineCount: 2),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0.15f,
                            castSec: 1.35f,
                            activeSec: 2.20f,
                            damageFractionMaxHp: 0.95f,
                            safePockets: BuildRadialPockets(1, 0.0f, 3.3f, 0.0f),
                            outerRadius: 32f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_119_tita_fraturado_s6",
                    ownerId: "db_119_tita_fraturado",
                    pattern: PositionalUltimatePattern.ExpandingShockRings,
                    totalCastSec: 3.40f,
                    totalActiveSec: 5.40f,
                    damageFractionMaxHp: 0.92f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 3.40f,
                            activeSec: 5.40f,
                            damageFractionMaxHp: 0.92f,
                            safePockets: BuildRadialPockets(3, 9.5f, 3.1f, 0.52f),
                            outerRadius: 28f,
                            innerRadius: 3.5f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_120_oraculo_opala_s6",
                    ownerId: "db_120_oraculo_opala",
                    pattern: PositionalUltimatePattern.SafePocketCircles,
                    totalCastSec: 3.30f,
                    totalActiveSec: 5.30f,
                    damageFractionMaxHp: 0.82f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 3.30f,
                            activeSec: 5.30f,
                            damageFractionMaxHp: 0.82f,
                            safePockets: BuildRadialPockets(1, 8.5f, 3.2f, 2.09f),
                            rayCount: 8,
                            outerRadius: 28f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "db_121_guardiao_aureo_s6",
                    ownerId: "db_121_guardiao_aureo",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.20f,
                    totalActiveSec: 5.20f,
                    damageFractionMaxHp: 0.78f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.20f,
                            activeSec: 5.20f,
                            damageFractionMaxHp: 0.78f,
                            safePockets: BuildRadialPockets(1, 10.0f, 3.2f, 1.57f),
                            rayCount: 12,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.068f,
                            spinRadPerSec: -0.55f,
                            blinkCycleSec: 1.20f,
                            blinkGapFraction: 0.35f)
                    }),

                // db_122 (FerrumIX Lv 36, #A855F7/#C48A3A): 3 bronze-shielded forge safe pockets
                new BossPositionalUltimateDef(
                    skillId: "db_122_pangolim_forja_s6",
                    ownerId: "db_122_pangolim_forja",
                    pattern: PositionalUltimatePattern.SafePocketCircles,
                    totalCastSec: 3.10f,
                    totalActiveSec: 5.20f,
                    damageFractionMaxHp: 0.78f,
                    arenaRadiusMeters: 26f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 3.10f,
                            activeSec: 5.20f,
                            damageFractionMaxHp: 0.78f,
                            safePockets: BuildRadialPockets(3, 8.8f, 3.3f, 0.35f),
                            lineWidth: 2.5f,
                            outerRadius: 26f,
                            lineCount: 4)
                    }),

                // db_123 (MarDeNevoa Lv 93, #E0B14A/#4B3A6B): 6 golden-obsidian counter-rotating clock rays
                new BossPositionalUltimateDef(
                    skillId: "db_123_sacerdote_abissal_s6",
                    ownerId: "db_123_sacerdote_abissal",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.30f,
                    totalActiveSec: 5.60f,
                    damageFractionMaxHp: 0.88f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.30f,
                            activeSec: 5.60f,
                            damageFractionMaxHp: 0.88f,
                            safePockets: BuildRadialPockets(2, 9.8f, 3.1f, 0.52f),
                            rayCount: 6,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.092f,
                            spinRadPerSec: -0.56f,
                            blinkCycleSec: 1.25f,
                            blinkGapFraction: 0.34f)
                    }),

                // db_124 (FendaDestrocos Lv 84, #38BDF8/#7C3AED): 6-strand gossamer rift web sweeps
                new BossPositionalUltimateDef(
                    skillId: "db_124_rainha_aracnidea_s6",
                    ownerId: "db_124_rainha_aracnidea",
                    pattern: PositionalUltimatePattern.SweepingStraightLines,
                    totalCastSec: 3.00f,
                    totalActiveSec: 5.00f,
                    damageFractionMaxHp: 0.85f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 3.00f,
                            activeSec: 5.00f,
                            damageFractionMaxHp: 0.85f,
                            safePockets: BuildRadialPockets(2, 9.2f, 3.1f, 0.62f),
                            lineWidth: 2.4f,
                            outerRadius: 28f,
                            lineCount: 6)
                    }),

                // db_125 (FerrumIX Lv 38, #FF6B2B/#6E4B3A): molten furnace expanding shock ring
                new BossPositionalUltimateDef(
                    skillId: "db_125_colosso_fornalha_s6",
                    ownerId: "db_125_colosso_fornalha",
                    pattern: PositionalUltimatePattern.ExpandingShockRings,
                    totalCastSec: 3.20f,
                    totalActiveSec: 5.20f,
                    damageFractionMaxHp: 0.80f,
                    arenaRadiusMeters: 26f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 3.20f,
                            activeSec: 5.20f,
                            damageFractionMaxHp: 0.80f,
                            safePockets: BuildRadialPockets(3, 9.0f, 3.2f, 0.785f),
                            outerRadius: 26f,
                            innerRadius: 3.8f)
                    }),

                // db_126 (NoZero Lv 46, #38E8FF/#4E7A42): glacial moss expanding shock ring
                new BossPositionalUltimateDef(
                    skillId: "db_126_beemote_glacial_s6",
                    ownerId: "db_126_beemote_glacial",
                    pattern: PositionalUltimatePattern.ExpandingShockRings,
                    totalCastSec: 3.30f,
                    totalActiveSec: 5.40f,
                    damageFractionMaxHp: 0.81f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 3.30f,
                            activeSec: 5.40f,
                            damageFractionMaxHp: 0.81f,
                            safePockets: BuildRadialPockets(2, 10.2f, 3.4f, 1.05f),
                            outerRadius: 28f,
                            innerRadius: 3.8f)
                    }),

                // db_127 (MarDeNevoa Lv 94, #22D3EE/#FF6B2B): 3-beat tri-elemental sequence (lines -> rays -> ring)
                new BossPositionalUltimateDef(
                    skillId: "db_127_hidra_tri_elemental_s6",
                    ownerId: "db_127_hidra_tri_elemental",
                    pattern: PositionalUltimatePattern.MultiBeatSequence,
                    totalCastSec: 3.90f,
                    totalActiveSec: 6.20f,
                    damageFractionMaxHp: 0.93f,
                    arenaRadiusMeters: 30f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 1.25f,
                            activeSec: 1.90f,
                            damageFractionMaxHp: 0.90f,
                            lineWidth: 2.7f,
                            outerRadius: 30f,
                            lineCount: 3),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0.15f,
                            castSec: 1.30f,
                            activeSec: 2.10f,
                            damageFractionMaxHp: 0.91f,
                            rayCount: 9,
                            outerRadius: 30f,
                            rayHalfWidthRad: 0.075f,
                            spinRadPerSec: 0.72f,
                            blinkCycleSec: 1.00f,
                            blinkGapFraction: 0.34f),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0.15f,
                            castSec: 1.35f,
                            activeSec: 2.20f,
                            damageFractionMaxHp: 0.93f,
                            safePockets: BuildRadialPockets(3, 9.5f, 3.2f, 0.0f),
                            outerRadius: 30f,
                            innerRadius: 3.8f)
                    }),

                // db_128 (MiragemDeVidro Lv 70, #D4AF37/#A855F7): 4 gilded-violet lance sweeps
                new BossPositionalUltimateDef(
                    skillId: "db_128_senhor_draconato_s6",
                    ownerId: "db_128_senhor_draconato",
                    pattern: PositionalUltimatePattern.SweepingStraightLines,
                    totalCastSec: 3.15f,
                    totalActiveSec: 4.90f,
                    damageFractionMaxHp: 0.84f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 3.15f,
                            activeSec: 4.90f,
                            damageFractionMaxHp: 0.84f,
                            safePockets: BuildRadialPockets(2, 9.5f, 3.2f, 1.57f),
                            lineWidth: 2.9f,
                            outerRadius: 28f,
                            lineCount: 4)
                    }),

                // -----------------------------------------------------------------
                // Planetary Apex slot-5 ultimates (9)
                // -----------------------------------------------------------------
                new BossPositionalUltimateDef(
                    skillId: "pm_leviata_areia_s6",
                    ownerId: "pm_leviata_areia",
                    pattern: PositionalUltimatePattern.SafePocketCircles,
                    totalCastSec: 2.80f,
                    totalActiveSec: 4.00f,
                    damageFractionMaxHp: 0.80f,
                    arenaRadiusMeters: 26f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 2.80f,
                            activeSec: 4.00f,
                            damageFractionMaxHp: 0.80f,
                            safePockets: BuildRadialPockets(1, 0.0f, 4.0f, 0.0f),
                            outerRadius: 26f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_tita_exoesqueleto_s6",
                    ownerId: "pm_tita_exoesqueleto",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 2.90f,
                    totalActiveSec: 4.20f,
                    damageFractionMaxHp: 0.84f,
                    arenaRadiusMeters: 26f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 2.90f,
                            activeSec: 4.20f,
                            damageFractionMaxHp: 0.84f,
                            rayCount: 6,
                            outerRadius: 26f,
                            rayHalfWidthRad: 0.088f,
                            spinRadPerSec: 0.62f,
                            blinkCycleSec: 1.00f,
                            blinkGapFraction: 0.30f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_serafim_coral_s6",
                    ownerId: "pm_serafim_coral",
                    pattern: PositionalUltimatePattern.SweepingStraightLines,
                    totalCastSec: 3.00f,
                    totalActiveSec: 4.50f,
                    damageFractionMaxHp: 0.86f,
                    arenaRadiusMeters: 26f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 3.00f,
                            activeSec: 4.50f,
                            damageFractionMaxHp: 0.86f,
                            lineWidth: 2.6f,
                            outerRadius: 26f,
                            lineCount: 3)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_sentinela_plasma_s6",
                    ownerId: "pm_sentinela_plasma",
                    pattern: PositionalUltimatePattern.ExpandingShockRings,
                    totalCastSec: 2.90f,
                    totalActiveSec: 4.40f,
                    damageFractionMaxHp: 0.88f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 1.45f,
                            activeSec: 2.20f,
                            damageFractionMaxHp: 0.88f,
                            outerRadius: 28f,
                            innerRadius: 3.0f),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0.15f,
                            castSec: 1.45f,
                            activeSec: 2.20f,
                            damageFractionMaxHp: 0.88f,
                            outerRadius: 28f,
                            innerRadius: 8.5f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_fole_duna_vidro_sussurrante_s6",
                    ownerId: "pm_fole_duna_vidro_sussurrante",
                    pattern: PositionalUltimatePattern.SafePocketCircles,
                    totalCastSec: 2.80f,
                    totalActiveSec: 4.20f,
                    damageFractionMaxHp: 0.82f,
                    arenaRadiusMeters: 26f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 2.80f,
                            activeSec: 4.20f,
                            damageFractionMaxHp: 0.82f,
                            safePockets: BuildRadialPockets(3, 8.8f, 3.2f, 0.0f),
                            outerRadius: 26f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_altar_corola_bicefalo_s6",
                    ownerId: "pm_altar_corola_bicefalo",
                    pattern: PositionalUltimatePattern.MultiBeatSequence,
                    totalCastSec: 3.00f,
                    totalActiveSec: 4.60f,
                    damageFractionMaxHp: 0.85f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0f,
                            castSec: 1.50f,
                            activeSec: 2.30f,
                            damageFractionMaxHp: 0.85f,
                            safePockets: BuildRadialPockets(2, 9.2f, 3.2f, 0.785f),
                            outerRadius: 28f),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0.15f,
                            castSec: 1.50f,
                            activeSec: 2.30f,
                            damageFractionMaxHp: 0.85f,
                            lineWidth: 2.6f,
                            outerRadius: 28f,
                            lineCount: 2)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_fenda_mandibula_tricefala_s6",
                    ownerId: "pm_fenda_mandibula_tricefala",
                    pattern: PositionalUltimatePattern.SweepingStraightLines,
                    totalCastSec: 3.10f,
                    totalActiveSec: 4.50f,
                    damageFractionMaxHp: 0.90f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SweepingStraightLines,
                            beatDelaySec: 0f,
                            castSec: 3.10f,
                            activeSec: 4.50f,
                            damageFractionMaxHp: 0.90f,
                            lineWidth: 2.8f,
                            outerRadius: 28f,
                            lineCount: 3)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_coluna_cerebro_incandescente_s6",
                    ownerId: "pm_coluna_cerebro_incandescente",
                    pattern: PositionalUltimatePattern.ClockRays360,
                    totalCastSec: 3.10f,
                    totalActiveSec: 4.80f,
                    damageFractionMaxHp: 0.92f,
                    arenaRadiusMeters: 28f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ClockRays360,
                            beatDelaySec: 0f,
                            castSec: 3.10f,
                            activeSec: 4.80f,
                            damageFractionMaxHp: 0.92f,
                            rayCount: 8,
                            outerRadius: 28f,
                            rayHalfWidthRad: 0.080f,
                            spinRadPerSec: 0.68f,
                            blinkCycleSec: 0.95f,
                            blinkGapFraction: 0.32f)
                    }),

                new BossPositionalUltimateDef(
                    skillId: "pm_vela_ossea_tempestade_s6",
                    ownerId: "pm_vela_ossea_tempestade",
                    pattern: PositionalUltimatePattern.MultiBeatSequence,
                    totalCastSec: 3.20f,
                    totalActiveSec: 5.00f,
                    damageFractionMaxHp: 0.94f,
                    arenaRadiusMeters: 30f,
                    beats: new[]
                    {
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.ExpandingShockRings,
                            beatDelaySec: 0f,
                            castSec: 1.60f,
                            activeSec: 2.40f,
                            damageFractionMaxHp: 0.94f,
                            outerRadius: 30f,
                            innerRadius: 4.0f),
                        new BossUltimateBeatDef(
                            pattern: PositionalUltimatePattern.SafePocketCircles,
                            beatDelaySec: 0.20f,
                            castSec: 1.60f,
                            activeSec: 2.60f,
                            damageFractionMaxHp: 0.94f,
                            safePockets: BuildRadialPockets(1, 0.0f, 4.0f, 0.0f),
                            outerRadius: 30f)
                    })
            };
        }
    }
}
