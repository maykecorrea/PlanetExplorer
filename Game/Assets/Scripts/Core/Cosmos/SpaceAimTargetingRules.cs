using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Origem do alvo ativo selecionado para o combate espacial.
    /// </summary>
    public enum SpaceTargetSource : byte
    {
        None = 0,
        ManualLock = 1,
        CrosshairAim = 2,
        RecentHit = 3,
        MissileLock = 4,
        MissionFallback = 5,
        ProximityFallback = 6
    }

    /// <summary>
    /// Candidato unificado de mira/travamento espacial (Core puro, sem UnityEngine).
    /// </summary>
    public struct SpaceAimCandidate
    {
        public SpaceMissileTargetKind Kind;
        public string Id;
        public int Index;
        public string DisplayName;
        public string RoleTag;
        public CosmicVec3 Position;
        public CosmicVec3 Velocity;
        public float HitRadiusMeters;
        public float Hp;
        public float MaxHp;
        public float Shield;
        public float MaxShield;
        public bool IsAlive;
        public bool IsMissionTarget;
        public bool IsBoss;
        public int Level;
        public float MaxAcquireRangeMeters;
    }

    /// <summary>
    /// Resultado deterministico da resolucao de alvo ativo para mira, HUD e misseis.
    /// </summary>
    public struct SpaceActiveTargetDecision
    {
        public bool HasTarget;
        public int CandidateListIndex;
        public SpaceMissileTargetKind Kind;
        public string Id;
        public int Index;
        public float DistanceMeters;
        public float ForwardDot;
        public bool IsCrosshairAligned;
        public SpaceTargetSource Source;
    }

    /// <summary>
    /// Regras puras (Core, C# 9.0, sem UnityEngine) para alinhamento de mira na reticula,
    /// resolucao unificada do alvo ativo e destino unico dos misseis guiados.
    /// </summary>
    public static class SpaceAimTargetingRules
    {
        public const float DefaultCrosshairMinCos = 0.965f;
        public const float DefaultCrosshairPaddingMeters = 7.5f;
        public const float DefaultMaxAcquireRangeMeters = 850f;
        public const float DefaultStoryMaxRangeMeters = 1450f;
        public const float DefaultRecentHitTtlSec = 4.0f;
        public const float DefaultFallbackRangeMeters = 420f;
        public const float DefaultManualLockMaxRangeMeters = 1450f;

        private const double MinForwardDistanceMeters = 0.1f;
        private const double AngleTieEpsilonRad = 1e-5;
        private const double MinDirSqrMagnitude = 1e-10;

        /// <summary>
        /// Avalia se um candidato esta a frente do raio de mira, dentro do alcance maximo
        /// e alinhado ao cone da reticula ou ao raio efetivo (hitbox + padding).
        /// </summary>
        public static bool EvaluateAimAlignment(
            CosmicVec3 aimOrigin,
            CosmicVec3 aimDir,
            CosmicVec3 candidatePos,
            float hitRadiusMeters,
            float paddingMeters,
            float minConeCos,
            float maxRangeMeters,
            out float distanceMeters,
            out float forwardDot,
            out float perpendicularMeters,
            out bool isAligned)
        {
            distanceMeters = 0f;
            forwardDot = 0f;
            perpendicularMeters = 0f;
            isAligned = false;

            if (!IsFinite(aimOrigin) || !IsFinite(aimDir) || !IsFinite(candidatePos))
            {
                return false;
            }

            if (!IsFinite(maxRangeMeters) || maxRangeMeters <= 0f || !IsFinite(minConeCos))
            {
                return false;
            }

            if (!TryNormalize(aimDir, out double nx, out double ny, out double nz))
            {
                return false;
            }

            double dx = (double)candidatePos.X - aimOrigin.X;
            double dy = (double)candidatePos.Y - aimOrigin.Y;
            double dz = (double)candidatePos.Z - aimOrigin.Z;

            double distSq = dx * dx + dy * dy + dz * dz;
            if (!IsFinite(distSq))
            {
                return false;
            }

            double dist = Math.Sqrt(distSq);
            distanceMeters = (float)dist;

            double forwardDist = dx * nx + dy * ny + dz * nz;
            double px = dx - nx * forwardDist;
            double py = dy - ny * forwardDist;
            double pz = dz - nz * forwardDist;
            double perpDist = Math.Sqrt(px * px + py * py + pz * pz);
            perpendicularMeters = (float)perpDist;

            if (dist > 1e-6)
            {
                double dot = Clamp(forwardDist / dist, -1.0, 1.0);
                forwardDot = (float)dot;
            }

            if (forwardDist <= MinForwardDistanceMeters || dist > maxRangeMeters || distanceMeters > maxRangeMeters)
            {
                return false;
            }

            double safeHitRadius = (IsFinite(hitRadiusMeters) && hitRadiusMeters > 0f) ? hitRadiusMeters : 0.0;
            double safePadding = (IsFinite(paddingMeters) && paddingMeters > 0f) ? paddingMeters : 0.0;
            double effectiveRadius = safeHitRadius + safePadding;

            double clampedMinCos = Clamp(minConeCos, -1.0, 1.0);
            double subtendedCos = forwardDist / Math.Sqrt(forwardDist * forwardDist + effectiveRadius * effectiveRadius);

            isAligned = forwardDot >= Math.Min(clampedMinCos, subtendedCos) || perpDist <= effectiveRadius;
            return true;
        }

        /// <summary>
        /// Seleciona o melhor candidato vivo alinhado a reticula, sem vies por missao ou boss.
        /// Minimiza o angulo ate a borda do raio efetivo; desempata por angulo bruto e distancia.
        /// </summary>
        public static int SelectBestCrosshairTarget(
            IReadOnlyList<SpaceAimCandidate> candidates,
            CosmicVec3 aimOrigin,
            CosmicVec3 aimDir,
            float minConeCos,
            float paddingMeters,
            float maxRangeMeters,
            out float bestDist,
            out float bestDot)
        {
            bestDist = 0f;
            bestDot = 0f;

            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            if (!IsFinite(aimOrigin) || !IsFinite(aimDir) || !IsFinite(minConeCos))
            {
                return -1;
            }

            if (!TryNormalize(aimDir, out double nx, out double ny, out double nz))
            {
                return -1;
            }

            CosmicVec3 normalizedAimDir = new CosmicVec3((float)nx, (float)ny, (float)nz);
            double safePadding = (IsFinite(paddingMeters) && paddingMeters > 0f) ? paddingMeters : 0.0;
            float fallbackMaxRange = (IsFinite(maxRangeMeters) && maxRangeMeters > 0f) ? maxRangeMeters : 0f;

            int bestIndex = -1;
            double bestEdgeAngle = double.MaxValue;
            double bestRawAngle = double.MaxValue;
            float bestCandidateDist = float.MaxValue;
            float bestCandidateDot = 0f;

            for (int i = 0; i < candidates.Count; i++)
            {
                SpaceAimCandidate cand = candidates[i];
                if (!cand.IsAlive || cand.Kind == SpaceMissileTargetKind.None)
                {
                    continue;
                }

                float effectiveRange = (IsFinite(cand.MaxAcquireRangeMeters) && cand.MaxAcquireRangeMeters > 0f)
                    ? cand.MaxAcquireRangeMeters
                    : fallbackMaxRange;

                if (effectiveRange <= 0f)
                {
                    continue;
                }

                if (!EvaluateAimAlignment(
                        aimOrigin,
                        normalizedAimDir,
                        cand.Position,
                        cand.HitRadiusMeters,
                        (float)safePadding,
                        minConeCos,
                        effectiveRange,
                        out float dist,
                        out float dot,
                        out float _,
                        out bool isAligned) ||
                    !isAligned)
                {
                    continue;
                }

                double safeHitRadius = (IsFinite(cand.HitRadiusMeters) && cand.HitRadiusMeters > 0f) ? cand.HitRadiusMeters : 0.0;
                double effectiveRadius = safeHitRadius + safePadding;
                double forwardDist = Math.Max(MinForwardDistanceMeters, CosmicQuat.Dot(cand.Position - aimOrigin, normalizedAimDir));

                double rawAngle = Math.Acos(Clamp(dot, -1.0, 1.0));
                double angularRadius = Math.Atan2(effectiveRadius, forwardDist);
                double edgeAngle = Math.Max(0.0, rawAngle - angularRadius);

                bool isBetter = false;
                if (bestIndex < 0)
                {
                    isBetter = true;
                }
                else if (edgeAngle < bestEdgeAngle - AngleTieEpsilonRad)
                {
                    isBetter = true;
                }
                else if (Math.Abs(edgeAngle - bestEdgeAngle) <= AngleTieEpsilonRad)
                {
                    if (rawAngle < bestRawAngle - AngleTieEpsilonRad)
                    {
                        isBetter = true;
                    }
                    else if (Math.Abs(rawAngle - bestRawAngle) <= AngleTieEpsilonRad && dist < bestCandidateDist)
                    {
                        isBetter = true;
                    }
                }

                if (isBetter)
                {
                    bestIndex = i;
                    bestEdgeAngle = edgeAngle;
                    bestRawAngle = rawAngle;
                    bestCandidateDist = dist;
                    bestCandidateDot = dot;
                }
            }

            if (bestIndex < 0)
            {
                return -1;
            }

            bestDist = bestCandidateDist;
            bestDot = bestCandidateDot;
            return bestIndex;
        }

        /// <summary>
        /// Encontra o indice na lista de candidatos por tipo e identidade estavel (Id + Index,
        /// fallback por Id unico quando o indice mudou, ou por Index >= 0 quando sem Id).
        /// </summary>
        public static int FindCandidateIndex(
            IReadOnlyList<SpaceAimCandidate> candidates,
            SpaceMissileTargetKind kind,
            string id,
            int index)
        {
            if (candidates == null || candidates.Count == 0 || kind == SpaceMissileTargetKind.None)
            {
                return -1;
            }

            bool hasQueryId = !string.IsNullOrEmpty(id);
            if (hasQueryId)
            {
                int uniqueIdIndex = -1;
                int idMatchCount = 0;

                for (int i = 0; i < candidates.Count; i++)
                {
                    SpaceAimCandidate cand = candidates[i];
                    if (cand.Kind != kind || string.IsNullOrEmpty(cand.Id))
                    {
                        continue;
                    }

                    if (!string.Equals(cand.Id, id, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (cand.Index == index)
                    {
                        return i;
                    }

                    idMatchCount++;
                    if (idMatchCount == 1)
                    {
                        uniqueIdIndex = i;
                    }
                }

                return idMatchCount == 1 ? uniqueIdIndex : -1;
            }

            if (index >= 0)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    SpaceAimCandidate cand = candidates[i];
                    if (cand.Kind == kind && cand.Index == index)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        /// <summary>
        /// Resolve o alvo ativo seguindo a prioridade estrita:
        /// 1. CrosshairAim direto
        /// 2. RecentHit ainda valido (<= DefaultStoryMaxRangeMeters)
        /// 3. ManualLock ainda valido (<= DefaultManualLockMaxRangeMeters)
        /// 4. Vivo mais proximo dentro de fallbackRangeMeters
        /// 5. Alvo de missao vivo mais proximo dentro de DefaultStoryMaxRangeMeters
        /// 6. Nenhum alvo
        /// DistanceMeters e sempre medido a partir de shipPos quando valido.
        /// </summary>
        public static SpaceActiveTargetDecision ResolveActiveTarget(
            IReadOnlyList<SpaceAimCandidate> candidates,
            CosmicVec3 aimOrigin,
            CosmicVec3 aimDir,
            CosmicVec3 shipPos,
            bool hasRecentHit,
            SpaceMissileTargetKind recentHitKind,
            string recentHitId,
            int recentHitIndex,
            float recentHitTimeRemaining,
            bool hasManualLock,
            SpaceMissileTargetKind manualKind,
            string manualId,
            int manualIndex,
            float crosshairMinCos = DefaultCrosshairMinCos,
            float crosshairPaddingMeters = DefaultCrosshairPaddingMeters,
            float fallbackRangeMeters = DefaultFallbackRangeMeters)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return CreateEmptyDecision();
            }

            CosmicVec3 normalizedAimDir = CosmicVec3.Zero;
            bool hasNormalizedAimDir = false;
            if (IsFinite(aimOrigin) && IsFinite(aimDir) &&
                TryNormalize(aimDir, out double nx, out double ny, out double nz))
            {
                normalizedAimDir = new CosmicVec3((float)nx, (float)ny, (float)nz);
                hasNormalizedAimDir = true;
            }

            bool hasValidShipPos = IsFinite(shipPos);
            CosmicVec3 distanceOrigin = hasValidShipPos ? shipPos : aimOrigin;

            // 1. Direct CrosshairAim (never biased by mission or boss flags).
            int crosshairIdx = SelectBestCrosshairTarget(
                candidates,
                aimOrigin,
                aimDir,
                crosshairMinCos,
                crosshairPaddingMeters,
                DefaultMaxAcquireRangeMeters,
                out float crosshairDist,
                out float crosshairDot);
            if (crosshairIdx >= 0)
            {
                SpaceAimCandidate cand = candidates[crosshairIdx];
                float shipDist = hasValidShipPos && IsFinite(cand.Position)
                    ? ComputeDistance(shipPos, cand.Position)
                    : crosshairDist;
                return BuildDecision(crosshairIdx, cand, shipDist, crosshairDot, true, SpaceTargetSource.CrosshairAim);
            }

            // 2. RecentHit still alive and within story range.
            if (hasRecentHit && IsFinite(recentHitTimeRemaining) && recentHitTimeRemaining > 0f)
            {
                int recentIdx = FindCandidateIndex(candidates, recentHitKind, recentHitId, recentHitIndex);
                if (IsAliveCandidateAt(candidates, recentIdx))
                {
                    SpaceAimCandidate cand = candidates[recentIdx];
                    if (IsFinite(cand.Position) && IsFinite(distanceOrigin))
                    {
                        float shipDist = ComputeDistance(distanceOrigin, cand.Position);
                        if (IsFinite(shipDist) && shipDist <= DefaultStoryMaxRangeMeters)
                        {
                            float dot = hasNormalizedAimDir ? ComputeForwardDot(aimOrigin, normalizedAimDir, cand.Position) : 0f;
                            return BuildDecision(recentIdx, cand, shipDist, dot, false, SpaceTargetSource.RecentHit);
                        }
                    }
                }
            }

            // 3. ManualLock still alive and within manual lock range.
            if (hasManualLock)
            {
                int manualIdx = FindCandidateIndex(candidates, manualKind, manualId, manualIndex);
                if (IsAliveCandidateAt(candidates, manualIdx))
                {
                    SpaceAimCandidate cand = candidates[manualIdx];
                    if (IsFinite(cand.Position) && IsFinite(distanceOrigin))
                    {
                        float shipDist = ComputeDistance(distanceOrigin, cand.Position);
                        if (IsFinite(shipDist) && shipDist <= DefaultManualLockMaxRangeMeters)
                        {
                            float dot = hasNormalizedAimDir ? ComputeForwardDot(aimOrigin, normalizedAimDir, cand.Position) : 0f;
                            return BuildDecision(manualIdx, cand, shipDist, dot, false, SpaceTargetSource.ManualLock);
                        }
                    }
                }
            }

            // 4. Nearest alive within fallbackRangeMeters.
            if (IsFinite(fallbackRangeMeters) && fallbackRangeMeters > 0f && IsFinite(distanceOrigin))
            {
                int nearestIdx = -1;
                float nearestDist = float.MaxValue;

                for (int i = 0; i < candidates.Count; i++)
                {
                    SpaceAimCandidate cand = candidates[i];
                    if (!cand.IsAlive || cand.Kind == SpaceMissileTargetKind.None || !IsFinite(cand.Position))
                    {
                        continue;
                    }

                    float dist = ComputeDistance(distanceOrigin, cand.Position);
                    if (IsFinite(dist) && dist <= fallbackRangeMeters && dist < nearestDist)
                    {
                        nearestDist = dist;
                        nearestIdx = i;
                    }
                }

                if (nearestIdx >= 0)
                {
                    SpaceAimCandidate cand = candidates[nearestIdx];
                    float dot = hasNormalizedAimDir ? ComputeForwardDot(aimOrigin, normalizedAimDir, cand.Position) : 0f;
                    SpaceTargetSource source = cand.IsMissionTarget
                        ? SpaceTargetSource.MissionFallback
                        : SpaceTargetSource.ProximityFallback;
                    return BuildDecision(nearestIdx, cand, nearestDist, dot, false, source);
                }
            }

            // 5. Nearest alive mission target within DefaultStoryMaxRangeMeters.
            if (IsFinite(distanceOrigin))
            {
                int missionIdx = -1;
                float missionDist = float.MaxValue;

                for (int i = 0; i < candidates.Count; i++)
                {
                    SpaceAimCandidate cand = candidates[i];
                    if (!cand.IsAlive || cand.Kind == SpaceMissileTargetKind.None || !cand.IsMissionTarget || !IsFinite(cand.Position))
                    {
                        continue;
                    }

                    float dist = ComputeDistance(distanceOrigin, cand.Position);
                    if (IsFinite(dist) && dist <= DefaultStoryMaxRangeMeters && dist < missionDist)
                    {
                        missionDist = dist;
                        missionIdx = i;
                    }
                }

                if (missionIdx >= 0)
                {
                    SpaceAimCandidate cand = candidates[missionIdx];
                    float dot = hasNormalizedAimDir ? ComputeForwardDot(aimOrigin, normalizedAimDir, cand.Position) : 0f;
                    return BuildDecision(missionIdx, cand, missionDist, dot, false, SpaceTargetSource.MissionFallback);
                }
            }

            return CreateEmptyDecision();
        }

        /// <summary>
        /// Fonte unica de verdade para o destino de misseis guiados (fluxo estilo caca):
        /// lock confirmado vivo vence sempre; sem lock valido, usa mira direta na reticula e depois alvo ativo vivo.
        /// </summary>
        public static int ResolveMissileDestinationIndex(
            IReadOnlyList<SpaceAimCandidate> candidates,
            bool missileLockConfirmed,
            SpaceMissileTargetKind missileLockKind,
            string missileLockId,
            int missileLockIndex,
            SpaceActiveTargetDecision activeTarget)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            if (missileLockConfirmed)
            {
                int lockIdx = FindCandidateIndex(candidates, missileLockKind, missileLockId, missileLockIndex);
                if (IsAliveCandidateAt(candidates, lockIdx))
                {
                    return lockIdx;
                }
            }

            if (activeTarget.HasTarget &&
                activeTarget.Source == SpaceTargetSource.CrosshairAim &&
                IsAliveCandidateAt(candidates, activeTarget.CandidateListIndex))
            {
                return activeTarget.CandidateListIndex;
            }

            if (activeTarget.HasTarget && IsAliveCandidateAt(candidates, activeTarget.CandidateListIndex))
            {
                return activeTarget.CandidateListIndex;
            }

            return -1;
        }

        /// <summary>
        /// Indica se o seeker de missil deve trocar o travamento atual para o alvo sob a reticula.
        /// </summary>
        public static bool ShouldSwitchMissileLockOnCrosshair(
            bool hasCurrentLock,
            SpaceMissileTargetKind currentKind,
            string currentId,
            int currentIndex,
            bool hasCrosshairTarget,
            SpaceMissileTargetKind crosshairKind,
            string crosshairId,
            int crosshairIndex)
        {
            if (!hasCrosshairTarget || crosshairKind == SpaceMissileTargetKind.None)
            {
                return false;
            }

            if (!hasCurrentLock || currentKind == SpaceMissileTargetKind.None)
            {
                return true;
            }

            if (currentKind != crosshairKind || currentIndex != crosshairIndex)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(currentId) &&
                !string.IsNullOrEmpty(crosshairId) &&
                !string.Equals(currentId, crosshairId, StringComparison.Ordinal))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Calcula o ponto de interceptacao (lead) balistico limitado por maxLeadSeconds.
        /// </summary>
        public static bool TryComputeLeadPoint(
            CosmicVec3 shooterPos,
            CosmicVec3 targetPos,
            CosmicVec3 targetVel,
            float projectileSpeed,
            float maxLeadSeconds,
            out CosmicVec3 leadPos)
        {
            if (!IsFinite(targetPos))
            {
                leadPos = CosmicVec3.Zero;
                return false;
            }

            leadPos = targetPos;

            if (!IsFinite(shooterPos) || !IsFinite(targetVel) || !IsFinite(projectileSpeed) || projectileSpeed <= 0.001f)
            {
                return false;
            }

            double rx = (double)targetPos.X - shooterPos.X;
            double ry = (double)targetPos.Y - shooterPos.Y;
            double rz = (double)targetPos.Z - shooterPos.Z;

            double vx = targetVel.X;
            double vy = targetVel.Y;
            double vz = targetVel.Z;

            double speed = projectileSpeed;
            double a = (vx * vx + vy * vy + vz * vz) - (speed * speed);
            double b = 2.0 * (rx * vx + ry * vy + rz * vz);
            double c = rx * rx + ry * ry + rz * rz;

            if (c <= 1e-6)
            {
                leadPos = targetPos;
                return true;
            }

            double t;
            if (Math.Abs(a) < 1e-6)
            {
                if (b >= -1e-6)
                {
                    return false;
                }

                t = -c / b;
            }
            else
            {
                double discriminant = b * b - 4.0 * a * c;
                if (discriminant < 0.0 || !IsFinite(discriminant))
                {
                    return false;
                }

                double sqrtDisc = Math.Sqrt(discriminant);
                double denom = 2.0 * a;
                double t1 = (-b - sqrtDisc) / denom;
                double t2 = (-b + sqrtDisc) / denom;

                if (t1 > 0.0 && t2 > 0.0)
                {
                    t = Math.Min(t1, t2);
                }
                else if (t1 > 0.0)
                {
                    t = t1;
                }
                else if (t2 > 0.0)
                {
                    t = t2;
                }
                else
                {
                    return false;
                }
            }

            if (!IsFinite(t) || t < 0.0)
            {
                return false;
            }

            if (IsFinite(maxLeadSeconds))
            {
                double cap = maxLeadSeconds > 0f ? maxLeadSeconds : 0.0;
                if (t > cap)
                {
                    t = cap;
                }
            }

            float clampedT = (float)t;
            leadPos = targetPos + targetVel * clampedT;
            return IsFinite(leadPos);
        }

        private static SpaceActiveTargetDecision CreateEmptyDecision()
        {
            return new SpaceActiveTargetDecision
            {
                HasTarget = false,
                CandidateListIndex = -1,
                Kind = SpaceMissileTargetKind.None,
                Id = string.Empty,
                Index = -1,
                DistanceMeters = 0f,
                ForwardDot = 0f,
                IsCrosshairAligned = false,
                Source = SpaceTargetSource.None
            };
        }

        private static SpaceActiveTargetDecision BuildDecision(
            int listIndex,
            SpaceAimCandidate candidate,
            float distanceMeters,
            float forwardDot,
            bool isCrosshairAligned,
            SpaceTargetSource source)
        {
            return new SpaceActiveTargetDecision
            {
                HasTarget = true,
                CandidateListIndex = listIndex,
                Kind = candidate.Kind,
                Id = candidate.Id ?? string.Empty,
                Index = candidate.Index,
                DistanceMeters = IsFinite(distanceMeters) ? distanceMeters : 0f,
                ForwardDot = IsFinite(forwardDot) ? (float)Clamp(forwardDot, -1.0, 1.0) : 0f,
                IsCrosshairAligned = isCrosshairAligned,
                Source = source
            };
        }

        private static bool IsAliveCandidateAt(IReadOnlyList<SpaceAimCandidate> candidates, int listIndex)
        {
            if (listIndex < 0 || listIndex >= candidates.Count)
            {
                return false;
            }

            SpaceAimCandidate cand = candidates[listIndex];
            return cand.IsAlive && cand.Kind != SpaceMissileTargetKind.None;
        }

        private static float ComputeDistance(CosmicVec3 a, CosmicVec3 b)
        {
            double dx = (double)a.X - b.X;
            double dy = (double)a.Y - b.Y;
            double dz = (double)a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static float ComputeForwardDot(CosmicVec3 aimOrigin, CosmicVec3 normalizedAimDir, CosmicVec3 candidatePos)
        {
            if (!IsFinite(aimOrigin) || !IsFinite(normalizedAimDir) || !IsFinite(candidatePos))
            {
                return 0f;
            }

            CosmicVec3 delta = candidatePos - aimOrigin;
            double distSq = (double)delta.X * delta.X + (double)delta.Y * delta.Y + (double)delta.Z * delta.Z;
            if (!IsFinite(distSq) || distSq <= MinDirSqrMagnitude)
            {
                return 0f;
            }

            double dot = CosmicQuat.Dot(delta, normalizedAimDir) / Math.Sqrt(distSq);
            return (float)Clamp(dot, -1.0, 1.0);
        }

        private static bool TryNormalize(CosmicVec3 v, out double nx, out double ny, out double nz)
        {
            nx = 0.0;
            ny = 0.0;
            nz = 0.0;

            double sqr = (double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z;
            if (!IsFinite(sqr) || sqr <= MinDirSqrMagnitude)
            {
                return false;
            }

            double invMag = 1.0 / Math.Sqrt(sqr);
            nx = v.X * invMag;
            ny = v.Y * invMag;
            nz = v.Z * invMag;
            return IsFinite(nx) && IsFinite(ny) && IsFinite(nz);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(CosmicVec3 v)
        {
            return IsFinite(v.X) && IsFinite(v.Y) && IsFinite(v.Z);
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
