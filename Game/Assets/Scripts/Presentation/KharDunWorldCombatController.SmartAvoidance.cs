using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Desvio inteligente, linha de visao corporal completa, memoria transitoria de celulas bloqueadas
    /// e recuperacao progressiva de travamento (3 estagios) para inimigos comuns, Generais e Mini-Bosses
    /// em Khar-Dun. Regras puras em <see cref="MonsterIntelligentAggroAndSteeringRules"/>.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public EnemyProgressState ProgressState;
            public bool HasProgressInit;
            public float TargetBlockedSeconds;
            public int LastDetourFrame;
            public Vector3 LastDetourDir;
            public readonly List<(int gx, int gy, float expiresAt)> TransientBlockedCells =
                new List<(int gx, int gy, float expiresAt)>(8);
        }

        private const int MaxTransientBlockedCells = 8;

        private readonly List<DetourRayProbe> _detourProbeScratch = new List<DetourRayProbe>(12);
        private readonly Transform[] _smartAvoidIgnoreScratch = new Transform[5];
        private static readonly float[] SmartDetourAngles =
        {
            0f, 28f, -28f, 56f, -56f, 84f, -84f, 112f, -112f, 140f, -140f, 180f
        };

        private float GetSafeBodyRadius(WorldEnemy e)
        {
            GetEnemyBodyCapsule(e, out float bodyR, out _);
            return Mathf.Clamp(bodyR, CharacterCollisionSweep.DefaultRadius, 2.2f);
        }

        private float GetSafeBodyHeight(WorldEnemy e)
        {
            GetEnemyBodyCapsule(e, out _, out float bodyH);
            return Mathf.Clamp(bodyH, 0.8f, 5.5f);
        }

        private void ResetSmartAvoidance(WorldEnemy e)
        {
            if (e == null) return;
            e.ProgressState = default;
            e.HasProgressInit = false;
            e.TargetBlockedSeconds = 0f;
            e.LastDetourFrame = 0;
            e.LastDetourDir = Vector3.zero;
            e.TransientBlockedCells.Clear();
        }

        private void RecordTransientBlockedCell(WorldEnemy e, int gx, int gy, float ttlSeconds = 3.2f)
        {
            if (e == null) return;
            PruneTransientBlockedCells(e);

            float expiresAt = Time.time + Mathf.Max(0.1f, ttlSeconds);
            var list = e.TransientBlockedCells;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].gx == gx && list[i].gy == gy)
                    list.RemoveAt(i);
            }

            if (list.Count >= MaxTransientBlockedCells)
            {
                int oldestIdx = 0;
                float oldestExpires = list[0].expiresAt;
                for (int i = 1; i < list.Count; i++)
                {
                    if (list[i].expiresAt < oldestExpires)
                    {
                        oldestExpires = list[i].expiresAt;
                        oldestIdx = i;
                    }
                }
                list.RemoveAt(oldestIdx);
            }

            list.Add((gx, gy, expiresAt));
        }

        private void PruneTransientBlockedCells(WorldEnemy e)
        {
            if (e == null || e.TransientBlockedCells.Count == 0) return;
            float now = Time.time;
            var list = e.TransientBlockedCells;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].expiresAt <= now)
                    list.RemoveAt(i);
            }
        }

        private bool IsTransientBlockedCell(WorldEnemy e, int gx, int gy)
        {
            if (e == null || e.TransientBlockedCells.Count == 0) return false;
            float now = Time.time;
            var list = e.TransientBlockedCells;
            for (int i = 0; i < list.Count; i++)
            {
                var entry = list[i];
                if (entry.gx == gx && entry.gy == gy)
                    return entry.expiresAt > now;
            }
            return false;
        }

        private bool TryFindWideClearPath(WorldEnemy e, WalkGridNavGraph nav, Vector3 from, Vector3 to, float bodyR)
        {
            if (e == null || nav == null) return false;
            PruneTransientBlockedCells(e);
            Func<int, int, bool> extraBlocked = e.TransientBlockedCells.Count > 0
                ? (gx, gy) => IsTransientBlockedCell(e, gx, gy)
                : null;
            return nav.FindPathWorldWithClearance(from.x, from.z, to.x, to.z, bodyR, e.Path, extraBlocked);
        }

        private bool HasFullBodyLineOfSight(WorldEnemy e, Vector3 fromFeet, Vector3 toFeet, Transform targetTransform)
        {
            fromFeet = GroundAlignPointForActor(e, fromFeet, targetTransform);
            toFeet = GroundAlignPointForActor(e, toFeet, targetTransform);

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            return CombatLineOfSightAndDetour.HasFullBodyCombatLineOfSight(
                fromFeet,
                toFeet,
                bodyR,
                bodyH,
                e != null ? e.T : null,
                targetTransform,
                GridLineClear);
        }

        private bool IsClearFullBodyLunge(WorldEnemy e, Vector3 targetPos, Transform targetTransform)
        {
            if (e == null || e.T == null) return false;
            Vector3 pos = e.T.position;
            float groundY = ResolveValidEnemyGroundY(e, pos);
            Vector3 fromFeet = new Vector3(pos.x, groundY, pos.z);
            if (!HasFullBodyLineOfSight(e, fromFeet, targetPos, targetTransform))
                return false;

            Vector3 flat = new Vector3(targetPos.x - pos.x, 0f, targetPos.z - pos.z);
            float fullDist = flat.magnitude;
            if (fullDist <= 0.05f) return true;

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            float lungeR = Mathf.Max(
                CharacterCollisionSweep.DefaultRadius * 0.85f,
                bodyR * MonsterAggressionRules.LungeSafeBodyRadiusFactor);
            float dist = Mathf.Min(fullDist, MonsterAggressionRules.LungeMaxMeters);
            Vector3 dir = flat / fullDist;
            Vector3 lungeEnd = new Vector3(pos.x + dir.x * dist, groundY, pos.z + dir.z * dist);

            var nav = Nav;
            if (nav != null && !nav.CanMoveWorld(pos.x, pos.z, lungeEnd.x, lungeEnd.z))
                return false;

            float sweepGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, lungeEnd.x, lungeEnd.z);
            Transform[] ignore = FillSmartAvoidIgnore(e.T, targetTransform);
            return !CharacterCollisionSweep.IsMoveBlockedBySolid(
                fromFeet,
                lungeEnd,
                sweepGy,
                lungeR,
                bodyH,
                CharacterCollisionSweep.DefaultMaxStepUpMeters,
                ignore);
        }

        private Vector3 ComputeSmartObstacleAvoidanceVelocity(
            WorldEnemy e,
            Vector3 desiredVel,
            Vector3 goal,
            float speed,
            float dt)
        {
            if (e == null || e.T == null || desiredVel.sqrMagnitude <= 0.04f)
                return desiredVel;

            Vector3 flatDes = new Vector3(desiredVel.x, 0f, desiredVel.z);
            float desiredMag = flatDes.magnitude;
            if (desiredMag <= 0.2f)
                return desiredVel;

            Vector3 refDir = flatDes / desiredMag;
            Vector3 pos = e.T.position;
            float curGroundY = ResolveValidEnemyGroundY(e, pos);
            Vector3 posFeet = new Vector3(pos.x, curGroundY, pos.z);

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            float rawLookahead = Mathf.Clamp(speed * 0.42f + bodyR * 0.65f, 0.9f, 3.0f);
            float distToGoal = FlatDist(pos, goal);
            float lookahead = distToGoal > 0.05f
                ? Mathf.Min(rawLookahead, Mathf.Max(0.75f, distToGoal))
                : rawLookahead;

            var nav = Nav;
            Transform[] ignore = FillSmartAvoidIgnore(e.T, null);

            Vector3 straightEnd = new Vector3(pos.x + refDir.x * lookahead, curGroundY, pos.z + refDir.z * lookahead);
            bool straightNavOk = (nav == null || nav.CanMoveWorld(pos.x, pos.z, straightEnd.x, straightEnd.z))
                && !HasTransientBlockedCellAlongSegment(e, nav, pos.x, pos.z, straightEnd.x, straightEnd.z);
            float straightGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, straightEnd.x, straightEnd.z);
            bool straightPhysOk = !CharacterCollisionSweep.IsMoveBlockedBySolid(
                posFeet,
                straightEnd,
                straightGy,
                bodyR,
                bodyH,
                CharacterCollisionSweep.DefaultMaxStepUpMeters,
                ignore);

            if (straightNavOk && straightPhysOk)
                return desiredVel;

            int side = e.ProgressState.DetourSide == 0 ? 1 : (e.ProgressState.DetourSide < 0 ? -1 : 1);
            bool currentlyOverlapping = CharacterCollisionSweep.IsBlockedAt(
                posFeet,
                curGroundY,
                bodyR,
                bodyH,
                CharacterCollisionSweep.DefaultMaxStepUpMeters,
                ignore);

            int curGx = -1, curGy = -1;
            bool hasCurCell = nav != null && nav.WorldToCell(pos.x, pos.z, out curGx, out curGy);
            bool startInNav = nav == null || (hasCurCell && nav.IsWalkable(curGx, curGy));

            _detourProbeScratch.Clear();
            float halfDist = lookahead * 0.5f;
            float fullDist = lookahead;
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;

            for (int i = 0; i < SmartDetourAngles.Length; i++)
            {
                float rawAng = SmartDetourAngles[i];
                float signedAng = rawAng * side;
                Vector3 candDir = rawAng == 0f ? refDir : (Quaternion.Euler(0f, signedAng, 0f) * refDir);
                candDir.y = 0f;
                if (candDir.sqrMagnitude < 1e-6f) continue;
                candDir.Normalize();

                Vector3 halfEnd = new Vector3(pos.x + candDir.x * halfDist, curGroundY, pos.z + candDir.z * halfDist);
                Vector3 fullEnd = new Vector3(pos.x + candDir.x * fullDist, curGroundY, pos.z + candDir.z * fullDist);

                bool halfNav;
                bool fullNav;
                if (nav == null)
                {
                    halfNav = true;
                    fullNav = true;
                }
                else if (startInNav)
                {
                    halfNav = nav.CanMoveWorld(pos.x, pos.z, halfEnd.x, halfEnd.z)
                        && !HasTransientBlockedCellAlongSegment(e, nav, pos.x, pos.z, halfEnd.x, halfEnd.z);
                    fullNav = halfNav
                        && nav.CanMoveWorld(pos.x, pos.z, fullEnd.x, fullEnd.z)
                        && !HasTransientBlockedCellAlongSegment(e, nav, pos.x, pos.z, fullEnd.x, fullEnd.z);
                }
                else
                {
                    halfNav = nav.WorldToCell(halfEnd.x, halfEnd.z, out int hgx, out int hgy)
                        && nav.IsWalkable(hgx, hgy)
                        && (!hasCurCell || Mathf.Abs(nav.Elevation(curGx, curGy) - nav.Elevation(hgx, hgy)) <= nav.MaxStepDelta)
                        && !IsTransientBlockedCell(e, hgx, hgy);
                    fullNav = halfNav
                        && nav.CanMoveWorld(halfEnd.x, halfEnd.z, fullEnd.x, fullEnd.z)
                        && !HasTransientBlockedCellAlongSegment(e, nav, halfEnd.x, halfEnd.z, fullEnd.x, fullEnd.z);
                }

                float clearFrac = 0f;
                if (halfNav)
                {
                    float sweepGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, fullEnd.x, fullEnd.z);
                    if (!currentlyOverlapping)
                    {
                        bool sweepOk = CharacterCollisionSweep.TrySweep(
                            posFeet,
                            fullEnd,
                            sweepGy,
                            out Vector3 stoppedAt,
                            bodyR,
                            bodyH,
                            maxStepUp,
                            CharacterCollisionSweep.DefaultSkinMeters,
                            ignore);
                        float physFrac = sweepOk
                            ? 1.0f
                            : Mathf.Clamp01(FlatDist(posFeet, stoppedAt) / Mathf.Max(0.05f, fullDist));
                        clearFrac = fullNav ? physFrac : Mathf.Min(physFrac, 0.55f);
                    }
                    else
                    {
                        float halfGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, halfEnd.x, halfEnd.z);
                        bool halfBlocked = CharacterCollisionSweep.IsMoveBlockedBySolid(
                            posFeet, halfEnd, halfGy, bodyR, bodyH, maxStepUp, ignore);
                        if (!halfBlocked)
                        {
                            bool fullBlocked = !fullNav || CharacterCollisionSweep.IsMoveBlockedBySolid(
                                posFeet, fullEnd, sweepGy, bodyR, bodyH, maxStepUp, ignore);
                            clearFrac = fullBlocked ? 0.60f : 1.0f;
                        }
                        else
                        {
                            Vector3 shortEnd = new Vector3(pos.x + candDir.x * 0.28f, curGroundY, pos.z + candDir.z * 0.28f);
                            float shortGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, shortEnd.x, shortEnd.z);
                            if (!CharacterCollisionSweep.IsMoveBlockedBySolid(
                                    posFeet, shortEnd, shortGy, bodyR, bodyH, maxStepUp, ignore))
                            {
                                clearFrac = 0.35f;
                            }
                        }
                    }
                }

                float stepBonus = 0f;
                if (nav == null)
                {
                    stepBonus = 0.5f;
                }
                else if (fullNav && nav.WorldToCell(fullEnd.x, fullEnd.z, out int fgx, out int fgy))
                {
                    float pc = nav.GetPropClearance(fgx, fgy);
                    stepBonus = float.IsPositiveInfinity(pc)
                        ? 1.0f
                        : Mathf.Clamp01(pc / Mathf.Max(0.5f, bodyR + 0.4f));
                }
                else if (halfNav && nav.WorldToCell(halfEnd.x, halfEnd.z, out int hgx2, out int hgy2))
                {
                    float pc = nav.GetPropClearance(hgx2, hgy2);
                    stepBonus = (float.IsPositiveInfinity(pc)
                        ? 1.0f
                        : Mathf.Clamp01(pc / Mathf.Max(0.5f, bodyR + 0.4f))) * 0.5f;
                }

                _detourProbeScratch.Add(new DetourRayProbe(signedAng, candDir.x, candDir.z, clearFrac, stepBonus));
            }

            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                refDir.x,
                refDir.z,
                side,
                _detourProbeScratch,
                out float bestDx,
                out float bestDz,
                out int newSide,
                out bool _);

            Vector3 detourDir = new Vector3(bestDx, 0f, bestDz);
            if (detourDir.sqrMagnitude < 1e-6f)
                detourDir = new Vector3(-refDir.z * side, 0f, refDir.x * side);
            if (detourDir.sqrMagnitude < 1e-6f)
                detourDir = refDir;
            detourDir.Normalize();

            if (e.LastDetourFrame > 0
                && _moveFrame - e.LastDetourFrame <= 2
                && e.LastDetourDir.sqrMagnitude > 0.5f
                && Vector3.Dot(e.LastDetourDir, detourDir) > 0.15f)
            {
                detourDir = Vector3.Slerp(e.LastDetourDir, detourDir, Mathf.Clamp01(dt * 14f)).normalized;
            }

            e.ProgressState.DetourSide = newSide != 0 ? newSide : side;
            e.LastDetourDir = detourDir;
            e.LastDetourFrame = _moveFrame;

            float outSpeed = Mathf.Min(speed, desiredMag);
            return detourDir * outSpeed;
        }

        private bool TryProcessStuckProgressAndRecover(
            WorldEnemy e,
            Vector3 goal,
            float desiredSpeed,
            bool blockedByPhysicsThisTick,
            float dt)
        {
            if (e == null || e.T == null || dt <= 0f) return false;

            Vector3 p = e.T.position;
            if (!e.HasProgressInit)
            {
                MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref e.ProgressState, p.x, p.z, goal.x, goal.z);
                e.HasProgressInit = true;
                return false;
            }

            EnemyStuckRecoveryStage stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref e.ProgressState,
                p.x,
                p.z,
                goal.x,
                goal.z,
                desiredSpeed,
                blockedByPhysicsThisTick,
                dt,
                out bool stageChanged);

            if (stage == EnemyStuckRecoveryStage.None)
                return false;

            var nav = Nav;
            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);

            if (stage == EnemyStuckRecoveryStage.LocalTangentBypass
                || stage == EnemyStuckRecoveryStage.WideDetourRepath)
            {
                if (stageChanged)
                {
                    if (nav != null)
                    {
                        Vector3 toGoal = new Vector3(goal.x - p.x, 0f, goal.z - p.z);
                        float distGoal = toGoal.magnitude;
                        Vector3 dir = distGoal > 1e-4f
                            ? (toGoal / distGoal)
                            : (e.T.forward.sqrMagnitude > 1e-4f
                                ? new Vector3(e.T.forward.x, 0f, e.T.forward.z).normalized
                                : Vector3.forward);
                        float aheadDist = Mathf.Min(Mathf.Max(0.5f, distGoal), bodyR + 0.9f);
                        Vector3 aheadPt = p + dir * aheadDist;
                        if (nav.WorldToCell(p.x, p.z, out int sgx, out int sgy)
                            && nav.WorldToCell(aheadPt.x, aheadPt.z, out int mgx, out int mgy))
                        {
                            if (mgx == sgx && mgy == sgy && distGoal > nav.TileSize * 0.75f)
                            {
                                Vector3 nextPt = p + dir * Mathf.Min(distGoal, bodyR + 0.9f + nav.TileSize * 0.6f);
                                nav.WorldToCell(nextPt.x, nextPt.z, out mgx, out mgy);
                            }
                            RecordTransientBlockedCell(e, mgx, mgy, 3.2f);
                        }
                    }

                    e.HasPathGoal = false;
                    e.RepathTimer = 0f;
                    if (stage == EnemyStuckRecoveryStage.WideDetourRepath)
                    {
                        e.Path.Clear();
                        e.PathIdx = 0;
                    }
                }
                return stageChanged;
            }

            if (stage == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap)
            {
                float curGroundY = ResolveValidEnemyGroundY(e, p);
                Transform[] ignore = FillSmartAvoidIgnore(e.T, null);

                bool IsPhysBlockedAt(float cx, float cz)
                {
                    float gy = SampleEnemyGroundY(e, cx, cz);
                    if (Mathf.Abs(gy - curGroundY) > 1.8f) return true;
                    return CharacterCollisionSweep.IsBlockedAt(
                        new Vector3(cx, gy, cz),
                        gy,
                        bodyR,
                        bodyH,
                        CharacterCollisionSweep.DefaultMaxStepUpMeters,
                        ignore);
                }

                float ex = p.x;
                float ez = p.z;
                bool foundEscape = nav != null && EnemyCrowdSteering.TryFindBestEscapePointWorld(
                    nav,
                    p.x,
                    p.z,
                    bodyR,
                    IsPhysBlockedAt,
                    goal.x,
                    goal.z,
                    out ex,
                    out ez);

                if (!foundEscape)
                {
                    foundEscape = TryFindRingEscapePoint(e, nav, p, curGroundY, bodyR, bodyH, ignore, out ex, out ez);
                }

                if (foundEscape)
                {
                    float cooldown = Mathf.Max(1.1f, e.ProgressState.RecoveryCooldownSeconds);
                    int keepSide = e.ProgressState.DetourSide != 0 ? e.ProgressState.DetourSide : 1;

                    SetEnemyGroundPos(e, ex, ez);
                    e.Velocity = Vector3.zero;
                    e.Path.Clear();
                    e.PathIdx = 0;
                    e.HasPathGoal = false;
                    e.RepathTimer = 0f;
                    MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref e.ProgressState, ex, ez, goal.x, goal.z);
                    e.ProgressState.RecoveryCooldownSeconds = cooldown;
                    e.ProgressState.DetourSide = keepSide;
                    return true;
                }

                e.HasPathGoal = false;
                e.RepathTimer = 0f;
                return false;
            }

            return false;
        }

        private Vector3 ComputeVantageGoalWhenBlocked(WorldEnemy e, Vector3 targetPos, out float vantageStopDist)
        {
            vantageStopDist = 0.55f;
            if (e == null || e.T == null) return targetPos;

            Vector3 p = e.T.position;
            float curGroundY = ResolveValidEnemyGroundY(e, p);
            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            var nav = Nav;
            Transform[] ignore = FillSmartAvoidIgnore(e.T, null);

            vantageStopDist = Mathf.Clamp(bodyR * 0.45f, 0.45f, 0.85f);

            int baseSide = e.ProgressState.DetourSide != 0
                ? (e.ProgressState.DetourSide < 0 ? -1 : 1)
                : ((e.ListIndex & 1) == 0 ? 1 : -1);
            float baseOffset = Mathf.Clamp(bodyR + 1.35f, 1.75f, 3.4f);

            bool hasFallback = false;
            Vector3 fallbackPos = targetPos;
            int fallbackSide = baseSide;

            for (int scaleIdx = 0; scaleIdx < 3; scaleIdx++)
            {
                float scale = scaleIdx == 0 ? 1.0f : (scaleIdx == 1 ? 1.45f : 0.72f);
                float offsetDist = baseOffset * scale;

                for (int sIdx = 0; sIdx < 2; sIdx++)
                {
                    int trySide = sIdx == 0 ? baseSide : -baseSide;
                    MonsterIntelligentAggroAndSteeringRules.ComputeVantageOffset(
                        p.x, p.z, targetPos.x, targetPos.z, trySide, offsetDist, out float vx, out float vz);

                    if (nav != null)
                    {
                        if (!nav.WorldToCell(vx, vz, out int vgx, out int vgy) || !nav.IsWalkable(vgx, vgy))
                            continue;
                        if (IsTransientBlockedCell(e, vgx, vgy))
                            continue;
                    }

                    float gy = SampleEnemyGroundY(e, vx, vz);
                    if (Mathf.Abs(gy - curGroundY) > 2.0f) continue;

                    Vector3 candPos = new Vector3(vx, gy, vz);
                    if (CharacterCollisionSweep.IsBlockedAt(
                            candPos,
                            gy,
                            bodyR,
                            bodyH,
                            CharacterCollisionSweep.DefaultMaxStepUpMeters,
                            ignore))
                    {
                        continue;
                    }

                    bool clearFromTarget = HasFullBodyLineOfSight(e, candPos, targetPos, null);
                    if (clearFromTarget)
                    {
                        e.ProgressState.DetourSide = trySide;
                        return candPos;
                    }

                    if (!hasFallback && (nav == null || nav.CanMoveWorld(p.x, p.z, vx, vz)))
                    {
                        hasFallback = true;
                        fallbackPos = candPos;
                        fallbackSide = trySide;
                    }
                }
            }

            if (hasFallback)
            {
                e.ProgressState.DetourSide = fallbackSide;
                return fallbackPos;
            }

            vantageStopDist = 0.8f;
            return targetPos;
        }

        private bool TryFindRingEscapePoint(
            WorldEnemy e,
            WalkGridNavGraph nav,
            Vector3 origin,
            float curGroundY,
            float bodyR,
            float bodyH,
            Transform[] ignore,
            out float outX,
            out float outZ)
        {
            outX = origin.x;
            outZ = origin.z;
            float[] radii = { 0.7f, 1.3f, 2.0f, 2.8f, 3.6f };
            const int angleSteps = 12;

            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                float rad = radii[rIdx];
                for (int a = 0; a < angleSteps; a++)
                {
                    float ang = (a / (float)angleSteps) * Mathf.PI * 2f;
                    float cx = origin.x + Mathf.Cos(ang) * rad;
                    float cz = origin.z + Mathf.Sin(ang) * rad;

                    if (nav != null)
                    {
                        if (!nav.WorldToCell(cx, cz, out int gx, out int gy) || !nav.IsWalkable(gx, gy))
                            continue;
                    }

                    float gyCand = SampleEnemyGroundY(e, cx, cz);
                    if (Mathf.Abs(gyCand - curGroundY) > 1.2f) continue;

                    if (!CharacterCollisionSweep.IsBlockedAt(
                            new Vector3(cx, gyCand, cz),
                            gyCand,
                            bodyR,
                            bodyH,
                            CharacterCollisionSweep.DefaultMaxStepUpMeters,
                            ignore))
                    {
                        outX = cx;
                        outZ = cz;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasTransientBlockedCellAlongSegment(
            WorldEnemy e,
            WalkGridNavGraph nav,
            float ax,
            float az,
            float bx,
            float bz)
        {
            if (e == null || nav == null || e.TransientBlockedCells.Count == 0) return false;
            PruneTransientBlockedCells(e);
            if (e.TransientBlockedCells.Count == 0) return false;
            if (!nav.WorldToCell(ax, az, out int startGx, out int startGy)) return false;

            float dx = bx - ax;
            float dz = bz - az;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            float step = Mathf.Max(0.25f, nav.TileSize * 0.45f);
            int n = len < 1e-4f ? 1 : Mathf.Max(1, Mathf.CeilToInt(len / step));
            int prevGx = startGx;
            int prevGy = startGy;

            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                if (!nav.WorldToCell(ax + dx * t, az + dz * t, out int cx, out int cy))
                    continue;
                if (cx == prevGx && cy == prevGy)
                    continue;
                prevGx = cx;
                prevGy = cy;
                if (!(cx == startGx && cy == startGy) && IsTransientBlockedCell(e, cx, cy))
                    return true;
            }
            return false;
        }

        private Transform[] FillSmartAvoidIgnore(Transform enemyRoot, Transform targetTransform)
        {
            _smartAvoidIgnoreScratch[0] = enemyRoot;
            _smartAvoidIgnoreScratch[1] = targetTransform;
            _smartAvoidIgnoreScratch[2] = _scene != null ? _scene.HeroTransform : null;
            _smartAvoidIgnoreScratch[3] = _scene != null ? _scene.PartnerTransform : null;
            _smartAvoidIgnoreScratch[4] = _scene != null ? _scene.ExtraAllyTransform : null;
            return _smartAvoidIgnoreScratch;
        }

        private float ResolveValidEnemyGroundY(WorldEnemy e, Vector3 pos)
        {
            if (e == null) return pos.y;
            float gy = e.GroundY;
            if (!float.IsNaN(gy) && !float.IsInfinity(gy))
                return gy;
            return pos.y - e.FootOffsetY;
        }

        private Vector3 GroundAlignPointForActor(WorldEnemy e, Vector3 pt, Transform targetTransform)
        {
            if (e != null && e.T != null && FlatDist(pt, e.T.position) <= 0.25f
                && Mathf.Abs(pt.y - e.T.position.y) <= 0.25f)
            {
                pt.y = ResolveValidEnemyGroundY(e, e.T.position);
                return pt;
            }

            if (_scene != null)
            {
                Transform heroTf = _scene.HeroTransform;
                if ((targetTransform == heroTf || targetTransform == null)
                    && heroTf != null
                    && FlatDist(pt, heroTf.position) <= 0.25f
                    && Mathf.Abs(pt.y - heroTf.position.y) <= 1.0f)
                {
                    pt.y = _scene.CurrentHeroGroundY;
                    return pt;
                }

                Transform partnerTf = _scene.PartnerTransform;
                if ((targetTransform == partnerTf || targetTransform == null)
                    && partnerTf != null
                    && FlatDist(pt, partnerTf.position) <= 0.25f
                    && Mathf.Abs(pt.y - partnerTf.position.y) <= 1.0f)
                {
                    pt.y = partnerTf.position.y - _scene.PartnerFootOffsetY;
                    return pt;
                }
            }

            return pt;
        }
    }
}
