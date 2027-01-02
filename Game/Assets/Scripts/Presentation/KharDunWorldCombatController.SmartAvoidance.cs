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

        private readonly List<DetourRayProbe> _detourProbeScratch = new List<DetourRayProbe>(13);
        private readonly Transform[] _smartAvoidIgnoreScratch = new Transform[6];
        private static readonly float[] RingEscapeRadii = { 0.7f, 1.3f, 2.0f, 2.8f, 3.6f };
        private static readonly float[] VantageFallbackFractions = { 0.85f, 0.65f, 0.45f, 0.25f };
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
            if (!IsFiniteVector3(fromFeet) || !IsFiniteVector3(toFeet))
                return false;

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

        private bool HasDirectAttackLineOfSight(WorldEnemy e, Vector3 fromFeet, Vector3 toFeet, Transform targetTransform)
        {
            fromFeet = GroundAlignPointForActor(e, fromFeet, targetTransform);
            toFeet = GroundAlignPointForActor(e, toFeet, targetTransform);
            if (!IsFiniteVector3(fromFeet) || !IsFiniteVector3(toFeet))
                return false;

            float bodyH = GetSafeBodyHeight(e);
            return CombatLineOfSightAndDetour.HasDirectAttackLineOfSight(
                fromFeet,
                toFeet,
                bodyH,
                e != null ? e.T : null,
                targetTransform,
                GridLineClear);
        }

        private bool IsClearFullBodyLunge(WorldEnemy e, Vector3 targetPos, Transform targetTransform)
        {
            if (e == null || e.T == null || !IsFiniteVector3(targetPos)) return false;
            Vector3 pos = e.T.position;
            if (!IsFiniteVector3(pos)) return false;
            float groundY = ResolveValidEnemyGroundY(e, pos);
            if (!IsFiniteFloat(groundY)) return false;
            Vector3 fromFeet = new Vector3(pos.x, groundY, pos.z);
            if (!HasFullBodyLineOfSight(e, fromFeet, targetPos, targetTransform))
                return false;

            Vector3 flat = new Vector3(targetPos.x - pos.x, 0f, targetPos.z - pos.z);
            float fullDist = flat.magnitude;
            if (fullDist <= 0.05f) return true;

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            // Keep Core LungeSafeBodyRadiusFactor untouched; enforce ~95% full body width in 3D sweep so corners aren't clipped.
            float lungeR = Mathf.Max(CharacterCollisionSweep.DefaultRadius, bodyR * 0.95f);
            float dist = Mathf.Min(fullDist, MonsterAggressionRules.LungeMaxMeters);
            Vector3 dir = flat / fullDist;
            Vector3 lungeEnd = new Vector3(pos.x + dir.x * dist, groundY, pos.z + dir.z * dist);

            var nav = Nav;
            if (nav != null && !nav.CanMoveWorld(pos.x, pos.z, lungeEnd.x, lungeEnd.z))
                return false;

            float sweepGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, lungeEnd.x, lungeEnd.z);
            Transform[] ignore = FillSmartAvoidIgnore(e.T, targetTransform);
            return !IsSegmentBlockedBySolid(
                fromFeet,
                lungeEnd,
                sweepGy,
                lungeR,
                bodyH,
                CharacterCollisionSweep.DefaultMaxStepUpMeters,
                ignore,
                allowOverlapEscape: false);
        }

        private Vector3 ComputeSmartObstacleAvoidanceVelocity(
            WorldEnemy e,
            Vector3 desiredVel,
            Vector3 goal,
            float speed,
            float dt)
        {
            if (e == null || e.T == null || !IsFiniteVector3(desiredVel) || !IsFiniteFloat(speed))
                return Vector3.zero;
            if (desiredVel.sqrMagnitude <= 0.04f)
                return desiredVel;

            Vector3 flatDes = new Vector3(desiredVel.x, 0f, desiredVel.z);
            float desiredMag = flatDes.magnitude;
            if (desiredMag <= 0.2f)
                return desiredVel;

            Vector3 pos = e.T.position;
            if (!IsFiniteVector3(pos))
                return Vector3.zero;

            Vector3 refDir = flatDes / desiredMag;
            float curGroundY = ResolveValidEnemyGroundY(e, pos);
            if (!IsFiniteFloat(curGroundY))
                return Vector3.zero;
            Vector3 posFeet = new Vector3(pos.x, curGroundY, pos.z);

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            float minLookahead = Mathf.Max(0.75f, bodyR * 1.4f);
            float maxLookahead = Mathf.Max(3.0f, minLookahead + 0.5f);
            float rawLookahead = Mathf.Clamp(speed * 0.42f + bodyR * 0.65f, minLookahead, maxLookahead);
            float distToGoal = IsFiniteVector3(goal) ? FlatDist(pos, goal) : rawLookahead;
            float lookahead = distToGoal > 0.05f
                ? Mathf.Min(rawLookahead, Mathf.Max(0.75f, distToGoal))
                : rawLookahead;

            var nav = Nav;
            Transform[] ignore = FillSmartAvoidIgnore(e.T, null);
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;

            bool currentlyOverlapping = CharacterCollisionSweep.IsBlockedAt(
                posFeet,
                curGroundY,
                bodyR,
                bodyH,
                maxStepUp,
                ignore);

            Vector3 straightEnd = new Vector3(pos.x + refDir.x * lookahead, curGroundY, pos.z + refDir.z * lookahead);
            bool straightNavOk = (nav == null || nav.CanMoveWorld(pos.x, pos.z, straightEnd.x, straightEnd.z))
                && !HasTransientBlockedCellAlongSegment(e, nav, pos.x, pos.z, straightEnd.x, straightEnd.z);
            float straightGy = ResolveEnemySweepGroundY(e, pos.x, pos.z, straightEnd.x, straightEnd.z);
            bool straightPhysOk = !currentlyOverlapping
                && IsFiniteFloat(straightGy)
                && !IsSegmentBlockedBySolid(
                    posFeet,
                    straightEnd,
                    straightGy,
                    bodyR,
                    bodyH,
                    maxStepUp,
                    ignore,
                    allowOverlapEscape: false);

            if (!currentlyOverlapping && straightNavOk && straightPhysOk)
                return desiredVel;

            int side = e.ProgressState.DetourSide == 0 ? 1 : (e.ProgressState.DetourSide < 0 ? -1 : 1);
            Vector3 overlapEscapeDir = Vector3.zero;
            bool hasOverlapEscapeDir = currentlyOverlapping
                && CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                    posFeet, curGroundY, out overlapEscapeDir, bodyR, bodyH, maxStepUp, ignore)
                && IsFiniteVector3(overlapEscapeDir)
                && overlapEscapeDir.sqrMagnitude > 1e-6f;
            if (hasOverlapEscapeDir)
            {
                overlapEscapeDir.y = 0f;
                overlapEscapeDir.Normalize();
            }

            int curGx = -1, curGy = -1;
            bool hasCurCell = nav != null && nav.WorldToCell(pos.x, pos.z, out curGx, out curGy);
            bool startInNav = nav == null || (hasCurCell && nav.IsWalkable(curGx, curGy));

            _detourProbeScratch.Clear();
            float halfDist = lookahead * 0.5f;
            float fullDist = lookahead;
            float shortProbeDist = Mathf.Min(halfDist, Mathf.Max(0.18f, bodyR * 0.55f));

            for (int i = 0; i < SmartDetourAngles.Length; i++)
            {
                float rawAng = SmartDetourAngles[i];
                float signedAng = rawAng * side;
                Vector3 candDir = rawAng == 0f ? refDir : (Quaternion.Euler(0f, signedAng, 0f) * refDir);
                candDir.y = 0f;
                if (candDir.sqrMagnitude < 1e-6f) continue;
                candDir.Normalize();

                AddDetourProbe(
                    e, nav, posFeet, candDir, signedAng, shortProbeDist, halfDist, fullDist,
                    bodyR, bodyH, maxStepUp, ignore, startInNav, hasCurCell, curGx, curGy, currentlyOverlapping);
            }

            if (hasOverlapEscapeDir)
            {
                float escAngleDeg = Vector3.SignedAngle(refDir, overlapEscapeDir, Vector3.up);
                AddDetourProbe(
                    e, nav, posFeet, overlapEscapeDir, escAngleDeg, shortProbeDist, halfDist, fullDist,
                    bodyR, bodyH, maxStepUp, ignore, startInNav, hasCurCell, curGx, curGy, currentlyOverlapping: true);
            }

            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                refDir.x,
                refDir.z,
                side,
                _detourProbeScratch,
                out float bestDx,
                out float bestDz,
                out int newSide,
                out bool foundClear);

            float validateDist = Mathf.Max(Mathf.Min(halfDist, Mathf.Max(0.22f, bodyR * 0.65f)), 0.18f);
            Vector3 rawDetourDir = new Vector3(bestDx, 0f, bestDz);
            Vector3 detourDir = Vector3.zero;
            bool hasValidDetour = false;
            float activeValidateDist = validateDist;

            if (rawDetourDir.sqrMagnitude >= 1e-6f)
            {
                Vector3 candidate = rawDetourDir.normalized;
                if (foundClear
                    && IsDetourDirectionClear(
                        e, nav, posFeet, candidate, validateDist, bodyR, bodyH, maxStepUp, ignore,
                        startInNav, hasCurCell, curGx, curGy, currentlyOverlapping))
                {
                    detourDir = candidate;
                    hasValidDetour = true;
                }
            }

            if (!hasValidDetour)
            {
                Vector3 perpPreferred = new Vector3(-refDir.z * side, 0f, refDir.x * side);
                Vector3 perpOpposite = new Vector3(refDir.z * side, 0f, -refDir.x * side);
                if (perpPreferred.sqrMagnitude >= 1e-6f
                    && IsDetourDirectionClear(
                        e, nav, posFeet, perpPreferred.normalized, validateDist, bodyR, bodyH, maxStepUp, ignore,
                        startInNav, hasCurCell, curGx, curGy, currentlyOverlapping))
                {
                    detourDir = perpPreferred.normalized;
                    newSide = side;
                    hasValidDetour = true;
                }
                else if (perpOpposite.sqrMagnitude >= 1e-6f
                    && IsDetourDirectionClear(
                        e, nav, posFeet, perpOpposite.normalized, validateDist, bodyR, bodyH, maxStepUp, ignore,
                        startInNav, hasCurCell, curGx, curGy, currentlyOverlapping))
                {
                    detourDir = perpOpposite.normalized;
                    newSide = -side;
                    hasValidDetour = true;
                }
                else if (hasOverlapEscapeDir
                    && IsDetourDirectionClear(
                        e, nav, posFeet, overlapEscapeDir, validateDist, bodyR, bodyH, maxStepUp, ignore,
                        startInNav, hasCurCell, curGx, curGy, currentlyOverlapping: true))
                {
                    detourDir = overlapEscapeDir;
                    hasValidDetour = true;
                }
                else if (hasOverlapEscapeDir
                    && IsShortOverlapStepSafe(e, nav, posFeet, overlapEscapeDir, shortProbeDist, bodyR, bodyH, maxStepUp, ignore))
                {
                    detourDir = overlapEscapeDir;
                    activeValidateDist = shortProbeDist;
                    hasValidDetour = true;
                }
                else if (rawDetourDir.sqrMagnitude >= 1e-6f)
                {
                    Vector3 candidate = rawDetourDir.normalized;
                    if (IsDetourDirectionClear(
                        e, nav, posFeet, candidate, shortProbeDist, bodyR, bodyH, maxStepUp, ignore,
                        startInNav, hasCurCell, curGx, curGy, currentlyOverlapping))
                    {
                        detourDir = candidate;
                        activeValidateDist = shortProbeDist;
                        hasValidDetour = true;
                    }
                }
            }

            if (!hasValidDetour)
            {
                e.LastDetourFrame = 0;
                e.LastDetourDir = Vector3.zero;
                return Vector3.zero;
            }

            if (e.LastDetourFrame > 0
                && _moveFrame - e.LastDetourFrame <= 2
                && e.LastDetourDir.sqrMagnitude > 0.5f
                && Vector3.Dot(e.LastDetourDir, detourDir) > 0.15f)
            {
                float blendT = IsFiniteFloat(dt) ? Mathf.Clamp01(dt * 14f) : 1f;
                Vector3 blended = Vector3.Slerp(e.LastDetourDir, detourDir, blendT);
                blended.y = 0f;
                if (blended.sqrMagnitude >= 1e-6f)
                {
                    blended.Normalize();
                    if (IsDetourDirectionClear(
                        e, nav, posFeet, blended, activeValidateDist, bodyR, bodyH, maxStepUp, ignore,
                        startInNav, hasCurCell, curGx, curGy, currentlyOverlapping))
                    {
                        detourDir = blended;
                    }
                }
            }

            e.ProgressState.DetourSide = newSide != 0 ? newSide : side;
            e.LastDetourDir = detourDir;
            e.LastDetourFrame = _moveFrame;

            float outSpeed = Mathf.Min(speed, desiredMag);
            return detourDir * outSpeed;
        }

        private void AddDetourProbe(
            WorldEnemy e,
            WalkGridNavGraph nav,
            Vector3 posFeet,
            Vector3 candDir,
            float signedAng,
            float shortDist,
            float halfDist,
            float fullDist,
            float bodyR,
            float bodyH,
            float maxStepUp,
            Transform[] ignore,
            bool startInNav,
            bool hasCurCell,
            int curGx,
            int curGy,
            bool currentlyOverlapping)
        {
            float curGroundY = posFeet.y;
            Vector3 halfEnd = new Vector3(posFeet.x + candDir.x * halfDist, curGroundY, posFeet.z + candDir.z * halfDist);
            Vector3 fullEnd = new Vector3(posFeet.x + candDir.x * fullDist, curGroundY, posFeet.z + candDir.z * fullDist);

            EvaluateDetourProbeNav(
                e, nav, posFeet.x, posFeet.z, halfEnd.x, halfEnd.z, fullEnd.x, fullEnd.z,
                startInNav, hasCurCell, curGx, curGy, out bool halfNav, out bool fullNav);

            float clearFrac = 0f;
            if (halfNav)
            {
                float sweepGy = ResolveEnemySweepGroundY(e, posFeet.x, posFeet.z, fullEnd.x, fullEnd.z);
                if (!currentlyOverlapping)
                {
                    Vector3 stoppedAt = posFeet;
                    bool sweepOk = IsFiniteFloat(sweepGy) && CharacterCollisionSweep.TrySweep(
                        posFeet,
                        fullEnd,
                        sweepGy,
                        out stoppedAt,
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
                    clearFrac = EvaluateOverlapProbeClearFraction(
                        e, nav, posFeet, candDir, shortDist, halfDist, fullDist, sweepGy,
                        bodyR, bodyH, maxStepUp, ignore, startInNav, hasCurCell, curGx, curGy, fullNav);
                }
            }

            float stepBonus = EvaluateDetourStepBonus(nav, fullNav, halfNav, fullEnd, halfEnd, bodyR);
            _detourProbeScratch.Add(new DetourRayProbe(signedAng, candDir.x, candDir.z, clearFrac, stepBonus));
        }

        private void EvaluateDetourProbeNav(
            WorldEnemy e,
            WalkGridNavGraph nav,
            float startX,
            float startZ,
            float halfX,
            float halfZ,
            float fullX,
            float fullZ,
            bool startInNav,
            bool hasCurCell,
            int curGx,
            int curGy,
            out bool halfNav,
            out bool fullNav)
        {
            if (nav == null)
            {
                halfNav = true;
                fullNav = true;
                return;
            }

            if (startInNav)
            {
                halfNav = nav.CanMoveWorld(startX, startZ, halfX, halfZ)
                    && !HasTransientBlockedCellAlongSegment(e, nav, startX, startZ, halfX, halfZ);
                fullNav = halfNav
                    && nav.CanMoveWorld(startX, startZ, fullX, fullZ)
                    && !HasTransientBlockedCellAlongSegment(e, nav, startX, startZ, fullX, fullZ);
                return;
            }

            halfNav = nav.WorldToCell(halfX, halfZ, out int hgx, out int hgy)
                && nav.IsWalkable(hgx, hgy)
                && (!hasCurCell || Mathf.Abs(nav.Elevation(curGx, curGy) - nav.Elevation(hgx, hgy)) <= nav.MaxStepDelta)
                && !IsTransientBlockedCell(e, hgx, hgy)
                && !HasTransientBlockedCellAlongSegment(e, nav, startX, startZ, halfX, halfZ);
            fullNav = halfNav
                && nav.CanMoveWorld(halfX, halfZ, fullX, fullZ)
                && !HasTransientBlockedCellAlongSegment(e, nav, halfX, halfZ, fullX, fullZ);
        }

        private float EvaluateOverlapProbeClearFraction(
            WorldEnemy e,
            WalkGridNavGraph nav,
            Vector3 posFeet,
            Vector3 candDir,
            float shortDist,
            float halfDist,
            float fullDist,
            float fullSweepGy,
            float bodyR,
            float bodyH,
            float maxStepUp,
            Transform[] ignore,
            bool startInNav,
            bool hasCurCell,
            int curGx,
            int curGy,
            bool fullNav)
        {
            float curGroundY = posFeet.y;
            Vector3 halfEnd = new Vector3(posFeet.x + candDir.x * halfDist, curGroundY, posFeet.z + candDir.z * halfDist);
            Vector3 fullEnd = new Vector3(posFeet.x + candDir.x * fullDist, curGroundY, posFeet.z + candDir.z * fullDist);
            float halfGy = ResolveEnemySweepGroundY(e, posFeet.x, posFeet.z, halfEnd.x, halfEnd.z);

            bool halfBlocked = !IsFiniteFloat(halfGy)
                || CharacterCollisionSweep.IsMoveBlockedBySolid(posFeet, halfEnd, halfGy, bodyR, bodyH, maxStepUp, ignore);
            if (!halfBlocked)
            {
                bool halfStillOverlapping = CharacterCollisionSweep.IsBlockedAt(
                    halfEnd, halfGy, bodyR, bodyH, maxStepUp, ignore);
                if (!halfStillOverlapping)
                {
                    if (!fullNav)
                        return 0.55f;

                    Vector3 stoppedAt = halfEnd;
                    bool sweepOk = IsFiniteFloat(fullSweepGy) && CharacterCollisionSweep.TrySweep(
                        new Vector3(halfEnd.x, halfGy, halfEnd.z),
                        fullEnd,
                        fullSweepGy,
                        out stoppedAt,
                        bodyR,
                        bodyH,
                        maxStepUp,
                        CharacterCollisionSweep.DefaultSkinMeters,
                        ignore);
                    float tailSpan = Mathf.Max(0.05f, fullDist - halfDist);
                    float tailFrac = sweepOk
                        ? 1.0f
                        : Mathf.Clamp01(FlatDist(halfEnd, stoppedAt) / tailSpan);
                    return Mathf.Lerp(0.55f, 1.0f, tailFrac);
                }

                bool fullBlocked = !fullNav
                    || !IsFiniteFloat(fullSweepGy)
                    || CharacterCollisionSweep.IsMoveBlockedBySolid(posFeet, fullEnd, fullSweepGy, bodyR, bodyH, maxStepUp, ignore);
                return fullBlocked ? 0.55f : 0.80f;
            }

            if (shortDist > 0.05f
                && IsDetourDirectionClear(
                    e, nav, posFeet, candDir, shortDist, bodyR, bodyH, maxStepUp, ignore,
                    startInNav, hasCurCell, curGx, curGy, currentlyOverlapping: true))
            {
                return Mathf.Clamp(shortDist / Mathf.Max(0.05f, fullDist), 0.20f, 0.48f);
            }

            return 0f;
        }

        private static float EvaluateDetourStepBonus(
            WalkGridNavGraph nav,
            bool fullNav,
            bool halfNav,
            Vector3 fullEnd,
            Vector3 halfEnd,
            float bodyR)
        {
            if (nav == null)
                return 0.5f;

            if (fullNav && nav.WorldToCell(fullEnd.x, fullEnd.z, out int fgx, out int fgy))
            {
                float pc = nav.GetPropClearance(fgx, fgy);
                return float.IsPositiveInfinity(pc)
                    ? 1.0f
                    : Mathf.Clamp01(pc / Mathf.Max(0.5f, bodyR + 0.4f));
            }

            if (halfNav && nav.WorldToCell(halfEnd.x, halfEnd.z, out int hgx, out int hgy))
            {
                float pc = nav.GetPropClearance(hgx, hgy);
                return (float.IsPositiveInfinity(pc)
                    ? 1.0f
                    : Mathf.Clamp01(pc / Mathf.Max(0.5f, bodyR + 0.4f))) * 0.5f;
            }

            return 0f;
        }

        private bool IsDetourDirectionClear(
            WorldEnemy e,
            WalkGridNavGraph nav,
            Vector3 posFeet,
            Vector3 dir,
            float testDist,
            float bodyR,
            float bodyH,
            float maxStepUp,
            Transform[] ignore,
            bool startInNav,
            bool hasCurCell,
            int curGx,
            int curGy,
            bool currentlyOverlapping)
        {
            if (!IsFiniteVector3(dir) || !IsFiniteFloat(testDist) || testDist <= 1e-4f)
                return false;

            Vector3 endPt = new Vector3(posFeet.x + dir.x * testDist, posFeet.y, posFeet.z + dir.z * testDist);
            if (!IsFiniteVector3(endPt))
                return false;

            if (nav != null)
            {
                if (startInNav)
                {
                    if (!nav.CanMoveWorld(posFeet.x, posFeet.z, endPt.x, endPt.z))
                        return false;
                    if (HasTransientBlockedCellAlongSegment(e, nav, posFeet.x, posFeet.z, endPt.x, endPt.z))
                        return false;
                }
                else
                {
                    if (!nav.WorldToCell(endPt.x, endPt.z, out int egx, out int egy) || !nav.IsWalkable(egx, egy))
                        return false;
                    if (hasCurCell && Mathf.Abs(nav.Elevation(curGx, curGy) - nav.Elevation(egx, egy)) > nav.MaxStepDelta)
                        return false;
                    if (IsTransientBlockedCell(e, egx, egy)
                        || HasTransientBlockedCellAlongSegment(e, nav, posFeet.x, posFeet.z, endPt.x, endPt.z))
                        return false;
                }
            }

            float sweepGy = ResolveEnemySweepGroundY(e, posFeet.x, posFeet.z, endPt.x, endPt.z);
            return !IsSegmentBlockedBySolid(posFeet, endPt, sweepGy, bodyR, bodyH, maxStepUp, ignore, currentlyOverlapping);
        }

        private bool IsShortOverlapStepSafe(
            WorldEnemy e,
            WalkGridNavGraph nav,
            Vector3 posFeet,
            Vector3 dir,
            float stepDist,
            float bodyR,
            float bodyH,
            float maxStepUp,
            Transform[] ignore)
        {
            if (!IsFiniteVector3(dir) || !IsFiniteFloat(stepDist) || stepDist <= 1e-4f)
                return false;

            Vector3 endPt = new Vector3(posFeet.x + dir.x * stepDist, posFeet.y, posFeet.z + dir.z * stepDist);
            if (nav != null)
            {
                if (!nav.WorldToCell(endPt.x, endPt.z, out int egx, out int egy))
                    return false;
                bool sameCell = nav.WorldToCell(posFeet.x, posFeet.z, out int sgx, out int sgy)
                    && sgx == egx && sgy == egy;
                if (!sameCell && (!nav.IsWalkable(egx, egy) || IsTransientBlockedCell(e, egx, egy)))
                    return false;
            }

            float sweepGy = ResolveEnemySweepGroundY(e, posFeet.x, posFeet.z, endPt.x, endPt.z);
            return IsFiniteFloat(sweepGy)
                && !CharacterCollisionSweep.IsMoveBlockedBySolid(posFeet, endPt, sweepGy, bodyR, bodyH, maxStepUp, ignore);
        }

        private bool TryProcessStuckProgressAndRecover(
            WorldEnemy e,
            Vector3 goal,
            float desiredSpeed,
            bool blockedByPhysicsThisTick,
            float dt)
        {
            if (e == null || e.T == null || !IsFiniteFloat(dt) || dt <= 0f) return false;

            Vector3 p = e.T.position;
            if (!IsFiniteVector3(p) || !IsFiniteVector3(goal)) return false;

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
                if (!IsFiniteFloat(curGroundY))
                    return false;

                float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
                float maxSnapVerticalDelta = maxStepUp + 0.05f;
                Transform[] ignore = FillSmartAvoidIgnore(e.T, null);
                Vector3 curFeet = new Vector3(p.x, curGroundY, p.z);
                bool currentlyOverlapping = CharacterCollisionSweep.IsBlockedAt(
                    curFeet, curGroundY, bodyR, bodyH, maxStepUp, ignore);

                bool IsEscapeCandidateValid(float cx, float cz)
                {
                    if (!IsFiniteFloat(cx) || !IsFiniteFloat(cz)) return false;
                    float gy = SampleEnemyGroundY(e, cx, cz);
                    if (!IsFiniteFloat(gy) || Mathf.Abs(gy - curGroundY) > maxSnapVerticalDelta) return false;
                    Vector3 candFeet = new Vector3(cx, gy, cz);
                    if (CharacterCollisionSweep.IsBlockedAt(candFeet, gy, bodyR, bodyH, maxStepUp, ignore))
                        return false;
                    float sweepGy = ResolveEnemySweepGroundY(e, p.x, p.z, cx, cz);
                    return !IsSegmentBlockedBySolid(
                        curFeet, candFeet, sweepGy, bodyR, bodyH, maxStepUp, ignore, currentlyOverlapping);
                }

                bool IsPhysBlockedAt(float cx, float cz) => !IsEscapeCandidateValid(cx, cz);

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

                if (foundEscape && (!IsEscapeCandidateValid(ex, ez)
                    || (nav != null && (!nav.WorldToCell(ex, ez, out int checkGx, out int checkGy) || !nav.IsWalkable(checkGx, checkGy)))))
                {
                    foundEscape = false;
                }

                if (!foundEscape)
                {
                    foundEscape = TryFindRingEscapePoint(e, nav, p, curGroundY, bodyR, bodyH, ignore, out ex, out ez);
                }

                if (foundEscape
                    && IsEscapeCandidateValid(ex, ez)
                    && (nav == null || (nav.WorldToCell(ex, ez, out int destCheckGx, out int destCheckGy) && nav.IsWalkable(destCheckGx, destCheckGy))))
                {
                    float cooldown = Mathf.Max(1.1f, e.ProgressState.RecoveryCooldownSeconds);
                    int keepSide = e.ProgressState.DetourSide != 0 ? e.ProgressState.DetourSide : 1;

                    if (nav != null && nav.WorldToCell(p.x, p.z, out int originGx, out int originGy))
                    {
                        bool sameCell = nav.WorldToCell(ex, ez, out int destGx, out int destGy)
                            && destGx == originGx && destGy == originGy;
                        if (!sameCell)
                            RecordTransientBlockedCell(e, originGx, originGy, 3.2f);
                    }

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

                if (nav != null && nav.WorldToCell(p.x, p.z, out int failGx, out int failGy))
                    RecordTransientBlockedCell(e, failGx, failGy, 3.2f);

                e.ProgressState.RecoveryCooldownSeconds = Mathf.Max(1.1f, e.ProgressState.RecoveryCooldownSeconds);
                e.ProgressState.LastStage = EnemyStuckRecoveryStage.WideDetourRepath;
                e.ProgressState.AnchorX = p.x;
                e.ProgressState.AnchorZ = p.z;
                e.ProgressState.AnchorGoalDist = FlatDist(p, goal);
                e.ProgressState.WindowElapsed = 0f;
                e.HasPathGoal = false;
                e.RepathTimer = Mathf.Max(e.RepathTimer, 0.25f);
                return false;
            }

            return false;
        }

        internal static float ResolveVantageVerticalDelta(float maxStepUp)
            => Mathf.Max(maxStepUp + 0.55f, 1.25f);

        private Vector3 ComputeVantageGoalWhenBlocked(WorldEnemy e, Vector3 targetPos, out float vantageStopDist)
        {
            vantageStopDist = 0.55f;
            if (e == null || e.T == null) return targetPos;

            Vector3 p = e.T.position;
            if (!IsFiniteVector3(p)) return targetPos;
            float curGroundY = ResolveValidEnemyGroundY(e, p);
            if (!IsFiniteFloat(curGroundY)) return p;
            Vector3 pFeet = new Vector3(p.x, curGroundY, p.z);
            if (!IsFiniteVector3(targetPos))
            {
                vantageStopDist = 0.8f;
                return pFeet;
            }

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            float maxVantageVerticalDelta = ResolveVantageVerticalDelta(maxStepUp);
            var nav = Nav;
            Transform[] ignore = FillSmartAvoidIgnore(e.T, null);
            bool currentlyOverlapping = CharacterCollisionSweep.IsBlockedAt(
                pFeet, curGroundY, bodyR, bodyH, maxStepUp, ignore);

            vantageStopDist = Mathf.Clamp(bodyR * 0.45f, 0.45f, 0.85f);

            int baseSide = e.ProgressState.DetourSide != 0
                ? (e.ProgressState.DetourSide < 0 ? -1 : 1)
                : ((e.ListIndex & 1) == 0 ? 1 : -1);
            float baseOffset = Mathf.Clamp(bodyR + 1.35f, 1.75f, 3.4f);

            bool hasFallback = false;
            Vector3 fallbackPos = pFeet;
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

                    if (!IsFiniteFloat(vx) || !IsFiniteFloat(vz))
                        continue;

                    if (nav != null)
                    {
                        if (!nav.WorldToCell(vx, vz, out int vgx, out int vgy) || !nav.IsWalkable(vgx, vgy))
                            continue;
                        if (IsTransientBlockedCell(e, vgx, vgy))
                            continue;
                    }

                    float gy = SampleEnemyGroundY(e, vx, vz);
                    if (!IsFiniteFloat(gy) || Mathf.Abs(gy - curGroundY) > maxVantageVerticalDelta)
                        continue;

                    Vector3 candPos = new Vector3(vx, gy, vz);
                    if (CharacterCollisionSweep.IsBlockedAt(candPos, gy, bodyR, bodyH, maxStepUp, ignore))
                        continue;

                    bool clearFromTarget = HasDirectAttackLineOfSight(e, candPos, targetPos, null);
                    if (clearFromTarget)
                    {
                        e.ProgressState.DetourSide = trySide;
                        return candPos;
                    }

                    if (!hasFallback)
                    {
                        bool segNavOk = nav == null
                            || (nav.CanMoveWorld(p.x, p.z, vx, vz)
                                && !HasTransientBlockedCellAlongSegment(e, nav, p.x, p.z, vx, vz));
                        if (segNavOk)
                        {
                            float sweepGy = ResolveEnemySweepGroundY(e, p.x, p.z, vx, vz);
                            if (!IsSegmentBlockedBySolid(pFeet, candPos, sweepGy, bodyR, bodyH, maxStepUp, ignore, currentlyOverlapping))
                            {
                                hasFallback = true;
                                fallbackPos = candPos;
                                fallbackSide = trySide;
                            }
                        }
                    }
                }
            }

            if (hasFallback)
            {
                e.ProgressState.DetourSide = fallbackSide;
                return fallbackPos;
            }

            vantageStopDist = 0.8f;
            Vector3 alignedTarget = GroundAlignPointForActor(e, targetPos, null);
            bool targetNavOk = nav == null
                || (nav.WorldToCell(targetPos.x, targetPos.z, out int tgx, out int tgy)
                    && nav.IsWalkable(tgx, tgy)
                    && nav.CanMoveWorld(p.x, p.z, targetPos.x, targetPos.z)
                    && !HasTransientBlockedCellAlongSegment(e, nav, p.x, p.z, targetPos.x, targetPos.z));
            if (targetNavOk && IsFiniteVector3(alignedTarget) && Mathf.Abs(alignedTarget.y - curGroundY) <= maxVantageVerticalDelta)
            {
                float targetSweepGy = ResolveEnemySweepGroundY(e, p.x, p.z, targetPos.x, targetPos.z);
                if (!IsSegmentBlockedBySolid(pFeet, alignedTarget, targetSweepGy, bodyR, bodyH, maxStepUp, ignore, currentlyOverlapping))
                    return alignedTarget;
            }

            for (int i = 0; i < VantageFallbackFractions.Length; i++)
            {
                float t = VantageFallbackFractions[i];
                float cx = Mathf.Lerp(p.x, targetPos.x, t);
                float cz = Mathf.Lerp(p.z, targetPos.z, t);
                if (!IsFiniteFloat(cx) || !IsFiniteFloat(cz))
                    continue;

                if (nav != null)
                {
                    if (!nav.WorldToCell(cx, cz, out int cgx, out int cgy) || !nav.IsWalkable(cgx, cgy))
                        continue;
                    if (IsTransientBlockedCell(e, cgx, cgy))
                        continue;
                    if (!nav.CanMoveWorld(p.x, p.z, cx, cz)
                        || HasTransientBlockedCellAlongSegment(e, nav, p.x, p.z, cx, cz))
                        continue;
                }

                float cgyVal = SampleEnemyGroundY(e, cx, cz);
                if (!IsFiniteFloat(cgyVal) || Mathf.Abs(cgyVal - curGroundY) > maxVantageVerticalDelta)
                    continue;

                Vector3 candPos = new Vector3(cx, cgyVal, cz);
                if (CharacterCollisionSweep.IsBlockedAt(candPos, cgyVal, bodyR, bodyH, maxStepUp, ignore))
                    continue;

                float candSweepGy = ResolveEnemySweepGroundY(e, p.x, p.z, cx, cz);
                if (!IsSegmentBlockedBySolid(pFeet, candPos, candSweepGy, bodyR, bodyH, maxStepUp, ignore, currentlyOverlapping))
                    return candPos;
            }

            // Fallback final: nao retornar pFeet (evita deadlock distGoal == 0); devolver targetPos
            // permite que FollowPathSmooth + ComputeSmartObstacleAvoidanceVelocity + TryProcessStuckProgressAndRecover executem.
            vantageStopDist = Mathf.Clamp(bodyR * 0.45f, 0.45f, 0.85f);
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
            if (!IsFiniteVector3(origin) || !IsFiniteFloat(curGroundY))
                return false;

            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            float maxVerticalDelta = maxStepUp + 0.05f;
            Vector3 originFeet = new Vector3(origin.x, curGroundY, origin.z);
            bool currentlyOverlapping = CharacterCollisionSweep.IsBlockedAt(
                originFeet, curGroundY, bodyR, bodyH, maxStepUp, ignore);

            const int angleSteps = 12;

            for (int rIdx = 0; rIdx < RingEscapeRadii.Length; rIdx++)
            {
                float rad = RingEscapeRadii[rIdx];
                for (int a = 0; a < angleSteps; a++)
                {
                    float ang = (a / (float)angleSteps) * Mathf.PI * 2f;
                    float cx = origin.x + Mathf.Cos(ang) * rad;
                    float cz = origin.z + Mathf.Sin(ang) * rad;
                    if (!IsFiniteFloat(cx) || !IsFiniteFloat(cz))
                        continue;

                    if (nav != null)
                    {
                        if (!nav.WorldToCell(cx, cz, out int gx, out int gy) || !nav.IsWalkable(gx, gy))
                            continue;
                        if (IsTransientBlockedCell(e, gx, gy))
                            continue;
                        if (!nav.CanMoveWorld(origin.x, origin.z, cx, cz))
                            continue;
                        if (HasTransientBlockedCellAlongSegment(e, nav, origin.x, origin.z, cx, cz))
                            continue;
                    }

                    float gyCand = SampleEnemyGroundY(e, cx, cz);
                    if (!IsFiniteFloat(gyCand) || Mathf.Abs(gyCand - curGroundY) > maxVerticalDelta)
                        continue;

                    Vector3 candFeet = new Vector3(cx, gyCand, cz);
                    if (CharacterCollisionSweep.IsBlockedAt(candFeet, gyCand, bodyR, bodyH, maxStepUp, ignore))
                        continue;

                    float sweepGy = ResolveEnemySweepGroundY(e, origin.x, origin.z, cx, cz);
                    if (IsSegmentBlockedBySolid(
                            originFeet, candFeet, sweepGy, bodyR, bodyH, maxStepUp, ignore, currentlyOverlapping))
                        continue;

                    outX = cx;
                    outZ = cz;
                    return true;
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
            _smartAvoidIgnoreScratch[5] = _boss != null ? _boss.T : null;
            return _smartAvoidIgnoreScratch;
        }

        private float ResolveValidEnemyGroundY(WorldEnemy e, Vector3 pos)
        {
            float fallbackPosY = IsFiniteFloat(pos.y) ? pos.y : 0f;
            if (e == null) return fallbackPosY;

            float gy = e.GroundY;
            bool gyFinite = IsFiniteFloat(gy);
            var nav = Nav;
            if (gyFinite
                && nav != null
                && IsFiniteFloat(pos.x)
                && IsFiniteFloat(pos.z)
                && nav.WorldToCell(pos.x, pos.z, out int gx, out int gz))
            {
                float navY = nav.CellWorldY(gx, gz);
                if (IsFiniteFloat(navY) && Mathf.Abs(gy - navY) > 1.0f)
                {
                    float resampled = SampleEnemyGroundY(e, pos.x, pos.z);
                    if (IsFiniteFloat(resampled) && Mathf.Abs(resampled - navY) <= 1.0f)
                        return resampled;
                    return navY;
                }
            }

            if (gyFinite)
                return gy;

            float offsetY = IsFiniteFloat(e.FootOffsetY) ? e.FootOffsetY : 0f;
            float derived = fallbackPosY - offsetY;
            return IsFiniteFloat(derived) ? derived : fallbackPosY;
        }

        private Vector3 GroundAlignPointForActor(WorldEnemy e, Vector3 pt, Transform targetTransform)
        {
            if (e != null && e.T != null && IsFiniteVector3(e.T.position)
                && IsFiniteFloat(pt.x) && IsFiniteFloat(pt.z)
                && FlatDist(pt, e.T.position) <= 0.25f)
            {
                float offsetY = IsFiniteFloat(e.FootOffsetY) ? Mathf.Abs(e.FootOffsetY) : 0f;
                if (!IsFiniteFloat(pt.y) || Mathf.Abs(pt.y - e.T.position.y) <= Mathf.Max(0.25f, offsetY + 0.25f))
                {
                    pt.y = ResolveValidEnemyGroundY(e, e.T.position);
                    return pt;
                }
            }

            if (_scene != null && IsFiniteFloat(pt.x) && IsFiniteFloat(pt.z))
            {
                Transform heroTf = _scene.HeroTransform;
                if ((targetTransform == heroTf || targetTransform == null)
                    && heroTf != null
                    && IsFiniteVector3(heroTf.position)
                    && FlatDist(pt, heroTf.position) <= 0.25f
                    && (!IsFiniteFloat(pt.y) || Mathf.Abs(pt.y - heroTf.position.y) <= 1.0f))
                {
                    float heroGy = _scene.CurrentHeroGroundY;
                    pt.y = IsFiniteFloat(heroGy) ? heroGy : heroTf.position.y;
                    return pt;
                }

                Transform partnerTf = _scene.PartnerTransform;
                if ((targetTransform == partnerTf || targetTransform == null)
                    && partnerTf != null
                    && IsFiniteVector3(partnerTf.position)
                    && FlatDist(pt, partnerTf.position) <= 0.25f
                    && (!IsFiniteFloat(pt.y) || Mathf.Abs(pt.y - partnerTf.position.y) <= 1.0f))
                {
                    float partnerOffset = IsFiniteFloat(_scene.PartnerFootOffsetY) ? _scene.PartnerFootOffsetY : 0f;
                    float py = partnerTf.position.y - partnerOffset;
                    pt.y = IsFiniteFloat(py) ? py : partnerTf.position.y;
                    return pt;
                }

                Transform extraTf = _scene.ExtraAllyTransform;
                if ((targetTransform == extraTf || targetTransform == null)
                    && extraTf != null
                    && IsFiniteVector3(extraTf.position)
                    && FlatDist(pt, extraTf.position) <= 0.25f
                    && (!IsFiniteFloat(pt.y) || Mathf.Abs(pt.y - extraTf.position.y) <= 1.0f))
                {
                    float extraOffset = IsFiniteFloat(_scene.ExtraAllyFootOffsetY) ? _scene.ExtraAllyFootOffsetY : 0f;
                    float ey = extraTf.position.y - extraOffset;
                    pt.y = IsFiniteFloat(ey) ? ey : extraTf.position.y;
                    return pt;
                }
            }

            if (!IsFiniteFloat(pt.y))
                pt.y = e != null && e.T != null ? ResolveValidEnemyGroundY(e, e.T.position) : 0f;

            return pt;
        }

        private static bool IsSegmentBlockedBySolid(
            Vector3 fromFeet,
            Vector3 toFeet,
            float sweepGy,
            float bodyR,
            float bodyH,
            float maxStepUp,
            Transform[] ignore,
            bool allowOverlapEscape)
        {
            if (!IsFiniteVector3(fromFeet) || !IsFiniteVector3(toFeet) || !IsFiniteFloat(sweepGy))
                return true;

            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    fromFeet, toFeet, sweepGy, bodyR, bodyH, maxStepUp, ignore))
            {
                return true;
            }

            if (!allowOverlapEscape)
            {
                return !CharacterCollisionSweep.TrySweep(
                    fromFeet, toFeet, sweepGy, out _, bodyR, bodyH, maxStepUp,
                    CharacterCollisionSweep.DefaultSkinMeters, ignore);
            }

            float dx = toFeet.x - fromFeet.x;
            float dz = toFeet.z - fromFeet.z;
            float distXZ = Mathf.Sqrt(dx * dx + dz * dz);
            if (distXZ > 3.0f)
            {
                float maxSubLen = Mathf.Max(0.4f, bodyR * 1.1f);
                int subSteps = Mathf.Clamp(Mathf.CeilToInt(distXZ / maxSubLen), 2, 24);
                Vector3 prev = fromFeet;
                for (int s = 1; s <= subSteps; s++)
                {
                    float t = s / (float)subSteps;
                    Vector3 cur = new Vector3(
                        fromFeet.x + dx * t,
                        Mathf.Lerp(fromFeet.y, toFeet.y, t),
                        fromFeet.z + dz * t);
                    if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                            prev, cur, sweepGy, bodyR, bodyH, maxStepUp, ignore))
                    {
                        return true;
                    }
                    prev = cur;
                }
            }

            return false;
        }

        private static bool IsFiniteFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVector3(Vector3 v) =>
            IsFiniteFloat(v.x) && IsFiniteFloat(v.y) && IsFiniteFloat(v.z);
    }
}
