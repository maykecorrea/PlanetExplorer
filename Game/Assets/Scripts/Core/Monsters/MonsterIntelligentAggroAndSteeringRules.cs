using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Monsters
{
    public enum EnemyStuckRecoveryStage
    {
        None = 0,
        LocalTangentBypass = 1,
        WideDetourRepath = 2,
        PhysicalDeWedgeSnap = 3
    }

    public struct EnemyProgressState
    {
        public float AnchorX, AnchorZ, AnchorGoalDist, WindowElapsed, LowProgressSeconds, TotalStuckSeconds;
        public int DetourSide;
        public float DetourLockSeconds, RecoveryCooldownSeconds;
        public EnemyStuckRecoveryStage LastStage;
        internal float WindowBlockedSeconds;
    }

    public struct DetourRayProbe
    {
        public float AngleDeg;
        public float DirX;
        public float DirZ;
        public float ClearFraction01;
        public float StepClearanceBonus;

        public DetourRayProbe(
            float angleDeg,
            float dirX,
            float dirZ,
            float clearFraction01,
            float stepClearanceBonus = 0f)
        {
            AngleDeg = angleDeg;
            DirX = dirX;
            DirZ = dirZ;
            ClearFraction01 = clearFraction01;
            StepClearanceBonus = stepClearanceBonus;
        }
    }

    public struct SmartTargetCandidate
    {
        public EnemyPriorityTargetKind Kind;
        public bool Alive;
        public bool HasPhysicalLos;
        public bool HasNavPath;
        public float Distance;
        public float BlockedSeconds;

        public SmartTargetCandidate(
            EnemyPriorityTargetKind kind,
            bool alive,
            bool hasPhysicalLos,
            bool hasNavPath,
            float distance,
            float blockedSeconds = 0f)
        {
            Kind = kind;
            Alive = alive;
            HasPhysicalLos = hasPhysicalLos;
            HasNavPath = hasNavPath;
            Distance = distance;
            BlockedSeconds = blockedSeconds;
        }
    }

    /// <summary>
    /// Regras puras (C# 9.0) de deteccao de travamento progressivo,
    /// escolha de desvio direcional/flanqueamento ao redor de obstaculos e selecao
    /// inteligente de alvos em combate e alerta.
    /// </summary>
    public static class MonsterIntelligentAggroAndSteeringRules
    {
        public const float ProgressWindowSeconds = 0.28f;
        public const float Stage1StuckThresholdSeconds = 0.22f;
        public const float Stage2StuckThresholdSeconds = 0.68f;
        public const float Stage3StuckThresholdSeconds = 1.35f;

        private const float DefaultDetourLockSeconds = 0.85f;
        private const float DefaultRecoveryCooldownSeconds = 1.1f;
        private const float GoalProgressResetMarginMeters = 0.12f;
        private const float GoalRetreatMarginMeters = 0.05f;
        private const float GoalCloseBypassMeters = 1.5f;
        private const float MaxStepClearanceBonus = 1.5f;

        public static void ResetProgress(
            ref EnemyProgressState state,
            float curX,
            float curZ,
            float goalX,
            float goalZ)
        {
            float sx = Sanitize(curX);
            float sz = Sanitize(curZ);
            float gx = Sanitize(goalX);
            float gz = Sanitize(goalZ);

            state.AnchorX = sx;
            state.AnchorZ = sz;
            state.AnchorGoalDist = DistanceXZ(sx, sz, gx, gz);
            state.WindowElapsed = 0f;
            state.WindowBlockedSeconds = 0f;
            state.LowProgressSeconds = 0f;
            state.TotalStuckSeconds = 0f;
            state.DetourSide = 1;
            state.DetourLockSeconds = 0f;
            state.RecoveryCooldownSeconds = 0f;
            state.LastStage = EnemyStuckRecoveryStage.None;
        }

        public static EnemyStuckRecoveryStage EvaluateProgress(
            ref EnemyProgressState state,
            float curX,
            float curZ,
            float goalX,
            float goalZ,
            float desiredSpeed,
            bool blockedThisTick,
            float dt,
            out bool stageChanged)
        {
            stageChanged = false;
            if (!IsFinite(dt) || dt <= 0f)
            {
                if (state.DetourSide == 0) state.DetourSide = 1;
                return state.LastStage;
            }

            float sx = Sanitize(curX);
            float sz = Sanitize(curZ);
            float gx = Sanitize(goalX);
            float gz = Sanitize(goalZ);
            float speed = IsFinite(desiredSpeed) ? Math.Max(0f, desiredSpeed) : 0f;

            if (state.DetourSide == 0
                && state.WindowElapsed == 0f
                && state.LowProgressSeconds == 0f
                && state.TotalStuckSeconds == 0f
                && state.AnchorX == 0f
                && state.AnchorZ == 0f
                && state.AnchorGoalDist == 0f
                && state.LastStage == EnemyStuckRecoveryStage.None)
            {
                state.AnchorX = sx;
                state.AnchorZ = sz;
                state.AnchorGoalDist = DistanceXZ(sx, sz, gx, gz);
                state.DetourSide = 1;
                state.WindowBlockedSeconds = 0f;
            }
            else if (state.DetourSide == 0)
            {
                state.DetourSide = 1;
            }

            if (state.WindowElapsed <= 0f || !IsFinite(state.WindowBlockedSeconds) || state.WindowBlockedSeconds < 0f)
                state.WindowBlockedSeconds = 0f;

            if (state.DetourLockSeconds > 0f)
                state.DetourLockSeconds = Math.Max(0f, state.DetourLockSeconds - dt);
            if (state.RecoveryCooldownSeconds > 0f)
                state.RecoveryCooldownSeconds = Math.Max(0f, state.RecoveryCooldownSeconds - dt);

            EnemyStuckRecoveryStage prevStage = state.LastStage;

            if (speed <= 0.35f)
            {
                state.LowProgressSeconds = Math.Max(0f, state.LowProgressSeconds - dt * 0.75f);
                state.TotalStuckSeconds = Math.Max(0f, state.TotalStuckSeconds - dt * 0.25f);
                state.AnchorX = sx;
                state.AnchorZ = sz;
                state.AnchorGoalDist = DistanceXZ(sx, sz, gx, gz);
                state.WindowElapsed = 0f;
                state.WindowBlockedSeconds = 0f;

                float decayedStuck = Math.Max(state.LowProgressSeconds, state.TotalStuckSeconds);
                EnemyStuckRecoveryStage decayedStage;
                // Never arm a new physical de-wedge snap while desired speed is low/stopped.
                if (decayedStuck >= Stage2StuckThresholdSeconds)
                    decayedStage = EnemyStuckRecoveryStage.WideDetourRepath;
                else if (decayedStuck >= Stage1StuckThresholdSeconds)
                    decayedStage = EnemyStuckRecoveryStage.LocalTangentBypass;
                else
                    decayedStage = EnemyStuckRecoveryStage.None;

                stageChanged = decayedStage != prevStage;
                state.LastStage = decayedStage;
                return decayedStage;
            }

            if (blockedThisTick)
            {
                state.LowProgressSeconds += dt * 1.35f;
                state.TotalStuckSeconds += dt;
                state.WindowBlockedSeconds += dt;
            }

            state.WindowElapsed += dt;
            if (state.WindowElapsed >= ProgressWindowSeconds)
            {
                float moved = DistanceXZ(sx, sz, state.AnchorX, state.AnchorZ);
                float goalDist = DistanceXZ(sx, sz, gx, gz);
                float expected = speed * state.WindowElapsed * 0.24f;
                float prevGoalDist = state.AnchorGoalDist;
                float unblockedWindow = Math.Max(0f, state.WindowElapsed - state.WindowBlockedSeconds);
                bool hasValidAnchorGoal = IsFinite(prevGoalDist) && prevGoalDist > 0f;
                bool madeGoalProgress = !hasValidAnchorGoal
                    || goalDist <= GoalCloseBypassMeters
                    || goalDist <= prevGoalDist - GoalProgressResetMarginMeters;
                bool updateAnchorGoalDist = true;

                if (moved < Math.Max(0.14f, expected))
                {
                    state.LowProgressSeconds += unblockedWindow;
                    state.TotalStuckSeconds += unblockedWindow;
                    updateAnchorGoalDist = !hasValidAnchorGoal;
                }
                else if (moved >= Math.Max(0.32f, expected * 1.3f))
                {
                    if (madeGoalProgress)
                    {
                        state.LowProgressSeconds = 0f;
                        state.TotalStuckSeconds = 0f;
                        state.LastStage = EnemyStuckRecoveryStage.None;
                    }
                    else
                    {
                        // Moved >= 0.32m without shrinking AnchorGoalDist (oscillation or detour):
                        // retain stuck timers and AnchorGoalDist so back-and-forth loops escalate
                        // instead of wiping progress back to None.
                        float penaltyFactor = goalDist >= prevGoalDist + GoalRetreatMarginMeters ? 0.5f : 0.35f;
                        state.TotalStuckSeconds += unblockedWindow * penaltyFactor;
                        updateAnchorGoalDist = false;
                    }
                }
                else if (!madeGoalProgress)
                {
                    if (goalDist >= prevGoalDist + GoalRetreatMarginMeters)
                        state.TotalStuckSeconds += unblockedWindow * 0.5f;
                    updateAnchorGoalDist = false;
                }

                state.AnchorX = sx;
                state.AnchorZ = sz;
                if (updateAnchorGoalDist)
                    state.AnchorGoalDist = goalDist;
                state.WindowElapsed = 0f;
                state.WindowBlockedSeconds = 0f;
            }

            float stuckSeconds = Math.Max(state.LowProgressSeconds, state.TotalStuckSeconds);
            EnemyStuckRecoveryStage nextStage;
            if (stuckSeconds >= Stage3StuckThresholdSeconds && state.RecoveryCooldownSeconds <= 0f)
            {
                nextStage = EnemyStuckRecoveryStage.PhysicalDeWedgeSnap;
                state.RecoveryCooldownSeconds = DefaultRecoveryCooldownSeconds;
            }
            else if (stuckSeconds >= Stage2StuckThresholdSeconds)
            {
                nextStage = EnemyStuckRecoveryStage.WideDetourRepath;
                bool cooledDownFromSnap = prevStage == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap
                    && state.RecoveryCooldownSeconds > 0f;
                if (cooledDownFromSnap
                    || (prevStage < EnemyStuckRecoveryStage.WideDetourRepath && state.DetourLockSeconds <= 0f))
                {
                    state.DetourSide = state.DetourSide >= 0 ? -1 : 1;
                    state.DetourLockSeconds = DefaultDetourLockSeconds;
                }
            }
            else if (stuckSeconds >= Stage1StuckThresholdSeconds)
            {
                nextStage = EnemyStuckRecoveryStage.LocalTangentBypass;
                if (state.DetourSide == 0)
                    state.DetourSide = 1;
            }
            else
            {
                nextStage = EnemyStuckRecoveryStage.None;
            }

            stageChanged = nextStage != prevStage;
            state.LastStage = nextStage;
            return nextStage;
        }

        public static void PickBestDetourDirection(
            float goalDirX,
            float goalDirZ,
            int preferredSide,
            IReadOnlyList<DetourRayProbe> probes,
            out float bestDirX,
            out float bestDirZ,
            out int newPreferredSide,
            out bool foundClear)
        {
            int pref = preferredSide < 0 ? -1 : 1;
            bool hasGoalDir = TryNormalizeXZ(goalDirX, goalDirZ, out float gx, out float gz);

            bestDirX = hasGoalDir ? gx : 0f;
            bestDirZ = hasGoalDir ? gz : 1f;
            newPreferredSide = pref;
            foundClear = false;

            if (probes == null || probes.Count == 0)
                return;

            bool hasBest = false;
            float bestScore = float.NegativeInfinity;
            float bestUx = bestDirX;
            float bestUz = bestDirZ;
            float bestAngleDeg = 0f;
            float bestClear = 0f;

            for (int i = 0; i < probes.Count; i++)
            {
                DetourRayProbe p = probes[i];
                if (!IsFinite(p.AngleDeg) || !IsFinite(p.ClearFraction01))
                    continue;
                if (!TryNormalizeXZ(p.DirX, p.DirZ, out float ux, out float uz))
                    continue;

                float clear = Clamp01(p.ClearFraction01);
                float stepBonus = IsFinite(p.StepClearanceBonus) ? Clamp(p.StepClearanceBonus, 0f, MaxStepClearanceBonus) : 0f;
                float dot = hasGoalDir ? (ux * gx + uz * gz) : 1f;
                float absAngle = Math.Min(180f, Math.Abs(p.AngleDeg));
                int angSign = Math.Abs(p.AngleDeg) > 1e-3f ? (p.AngleDeg > 0f ? 1 : -1) : 0;
                float sideCommitmentBonus = (angSign != 0 && angSign == pref) ? 0.55f : 0f;
                float baseScore =
                    dot * 1.35f
                    + sideCommitmentBonus
                    - absAngle * 0.003f
                    + stepBonus * 0.4f;
                if (!IsFinite(baseScore))
                    continue;

                // Smooth ramps inside each clearance tier soften the 0.45 / 0.55 / 0.99 steps
                // while keeping strict tier dominance even across worst-case baseScore deltas (~4.4).
                float tierScore;
                float baseWeight;
                float forwardBonus = 0f;
                if (clear >= 0.99f)
                {
                    tierScore = 100f;
                    baseWeight = 1f;
                    if (angSign == 0)
                        forwardBonus = 0.60f;
                }
                else if (clear >= 0.55f)
                {
                    float s = SmoothStep01((clear - 0.55f) / 0.44f);
                    tierScore = 50f + s * 24f;
                    baseWeight = 1f;
                }
                else if (clear >= 0.45f)
                {
                    float s = SmoothStep01((clear - 0.45f) / 0.10f);
                    tierScore = 20f + s * 16f;
                    baseWeight = 0.65f + s * 0.35f;
                }
                else
                {
                    float t = clear / 0.45f;
                    tierScore = t * 10f;
                    baseWeight = 0.25f + SmoothStep01(t) * 0.40f;
                }

                float score = tierScore + baseScore * baseWeight + forwardBonus;
                if (!IsFinite(score))
                    continue;

                if (!hasBest || score > bestScore)
                {
                    hasBest = true;
                    bestScore = score;
                    bestUx = ux;
                    bestUz = uz;
                    bestAngleDeg = p.AngleDeg;
                    bestClear = clear;
                }
            }

            if (!hasBest)
                return;

            bestDirX = bestUx;
            bestDirZ = bestUz;
            foundClear = bestClear >= 0.55f;
            newPreferredSide = Math.Abs(bestAngleDeg) > 1e-3f ? (bestAngleDeg > 0f ? 1 : -1) : pref;
        }

        public static void ComputeVantageOffset(
            float mx,
            float mz,
            float tx,
            float tz,
            int preferredSide,
            float offsetDist,
            out float vx,
            out float vz)
        {
            float smx = Sanitize(mx);
            float smz = Sanitize(mz);
            float stx = Sanitize(tx);
            float stz = Sanitize(tz);
            float sign = preferredSide < 0 ? -1f : 1f;
            float distOffset = IsFinite(offsetDist) ? Math.Max(0.25f, offsetDist) : 1.5f;

            float dx = stx - smx;
            float dz = stz - smz;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dist < 1e-4f)
            {
                vx = smx;
                vz = smz + sign * distOffset;
                return;
            }

            float ux = dx / dist;
            float uz = dz / dist;
            float perpX = -uz * sign;
            float perpZ = ux * sign;

            float forwardAdvance = Math.Min(dist * 0.42f, Math.Max(1.2f, distOffset * 0.90f));
            vx = smx + ux * forwardAdvance + perpX * distOffset;
            vz = smz + uz * forwardAdvance + perpZ * distOffset;
        }

        public static EnemyPriorityTargetKind SelectSmartCombatTarget(
            EnemyPriorityTargetKind lastAttacker,
            float lastAttackerRemainingSeconds,
            IReadOnlyList<SmartTargetCandidate> candidates)
        {
            if (candidates == null || candidates.Count == 0)
                return EnemyPriorityTargetKind.None;

            bool anyLiving = false;
            bool anyReachableLiving = false;
            bool attackerMatched = false;
            bool attackerReachable = false;

            for (int i = 0; i < candidates.Count; i++)
            {
                SmartTargetCandidate c = candidates[i];
                if (!c.Alive || c.Kind == EnemyPriorityTargetKind.None)
                    continue;

                anyLiving = true;
                bool reachable = c.HasPhysicalLos || c.HasNavPath;
                if (reachable)
                    anyReachableLiving = true;

                if (lastAttacker != EnemyPriorityTargetKind.None && c.Kind == lastAttacker)
                {
                    attackerMatched = true;
                    float blockedSec = IsFinite(c.BlockedSeconds) ? Math.Max(0f, c.BlockedSeconds) : 0f;
                    if (reachable || blockedSec < 0.90f)
                        attackerReachable = true;
                }
            }

            if (!anyLiving)
                return EnemyPriorityTargetKind.None;

            if (lastAttacker != EnemyPriorityTargetKind.None
                && IsFinite(lastAttackerRemainingSeconds)
                && lastAttackerRemainingSeconds > 0f
                && attackerMatched)
            {
                if (attackerReachable || !anyReachableLiving)
                    return lastAttacker;
            }

            EnemyPriorityTargetKind bestKind = EnemyPriorityTargetKind.None;
            int bestTier = -1;
            float bestEffectiveDist = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                SmartTargetCandidate c = candidates[i];
                if (!c.Alive || c.Kind == EnemyPriorityTargetKind.None)
                    continue;

                float dist = IsFinite(c.Distance) ? Math.Max(0f, c.Distance) : 1e6f;
                float blockedSec = IsFinite(c.BlockedSeconds) ? Math.Max(0f, c.BlockedSeconds) : 0f;
                bool reachable = c.HasPhysicalLos || c.HasNavPath;

                int tier = reachable
                    ? (blockedSec < 0.70f ? 2 : 1)
                    : 0;

                float effectiveDist =
                    dist
                    + (c.HasPhysicalLos ? 0f : 3.5f)
                    + (blockedSec >= 0.6f ? 8.0f : 0f);

                if (tier > bestTier || (tier == bestTier && effectiveDist < bestEffectiveDist))
                {
                    bestTier = tier;
                    bestEffectiveDist = effectiveDist;
                    bestKind = c.Kind;
                }
            }

            return bestKind;
        }

        public static int SelectIdleAwarenessCandidateIndex(IReadOnlyList<SmartTargetCandidate> candidates)
        {
            if (candidates == null || candidates.Count == 0)
                return -1;

            int bestIndex = -1;
            bool bestPreferred = false;
            float bestDist = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                SmartTargetCandidate c = candidates[i];
                if (!c.Alive || c.Kind == EnemyPriorityTargetKind.None)
                    continue;

                float dist = IsFinite(c.Distance) ? Math.Max(0f, c.Distance) : 1e6f;
                float blockedSec = IsFinite(c.BlockedSeconds) ? Math.Max(0f, c.BlockedSeconds) : 0f;
                bool preferred = c.HasPhysicalLos || (c.HasNavPath && blockedSec < 0.5f);

                if (bestIndex < 0
                    || (preferred && !bestPreferred)
                    || (preferred == bestPreferred && dist < bestDist))
                {
                    bestIndex = i;
                    bestPreferred = preferred;
                    bestDist = dist;
                }
            }

            return bestIndex;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static float Sanitize(float v) => IsFinite(v) ? v : 0f;

        private static float Clamp(float v, float min, float max) => v <= min ? min : (v >= max ? max : v);

        private static float Clamp01(float v) => Clamp(v, 0f, 1f);

        private static float SmoothStep01(float v)
        {
            float t = Clamp01(v);
            return t * t * (3f - 2f * t);
        }

        private static float DistanceXZ(float ax, float az, float bx, float bz)
        {
            double dx = (double)bx - ax;
            double dz = (double)bz - az;
            double dist = Math.Sqrt(dx * dx + dz * dz);
            float f = (float)dist;
            return IsFinite(f) ? f : float.MaxValue;
        }

        private static bool TryNormalizeXZ(float x, float z, out float nx, out float nz)
        {
            nx = 0f;
            nz = 0f;
            if (!IsFinite(x) || !IsFinite(z))
                return false;
            double lenSq = (double)x * x + (double)z * z;
            if (lenSq < 1e-6 || double.IsNaN(lenSq) || double.IsInfinity(lenSq))
                return false;
            double inv = 1.0 / Math.Sqrt(lenSq);
            float rx = (float)(x * inv);
            float rz = (float)(z * inv);
            if (!IsFinite(rx) || !IsFinite(rz))
                return false;
            nx = rx;
            nz = rz;
            return true;
        }
    }
}
