using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Cosmos
{
    [Serializable]
    public struct SpaceMonsterKeepOutZone
    {
        public CosmicVec3 Center;
        public float Radius;

        public SpaceMonsterKeepOutZone(CosmicVec3 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    [Serializable]
    public struct SpaceMonsterSpawnResult
    {
        public string SpeciesId;
        public int InstanceIndex;
        public CosmicVec3 Position;
        public CosmicVec3 InitialForward;
        public CosmicVec3 WanderAnchor;
        public int Level;
    }

    [Serializable]
    public struct SpaceMonsterLocomotionState
    {
        public CosmicVec3 Position;
        public CosmicVec3 Velocity;
        public CosmicVec3 Forward;
        public CosmicVec3 WanderTarget;
        public float WanderTimer;
        public float BobPhase;
        public float SeparationRadius;
        public float MaxSpeed;
        public float TurnRateRad;
        public float MinZoneRadius;
        public float MaxZoneRadius;
        public bool InCombat;
        public CosmicVec3 CombatTargetPos;
        public float PreferredCombatRange;
        public CosmicVec3 HomePosition;
        public float MaxLeashRadius;
        public bool IsReturningHome;
    }

    /// <summary>
    /// Regras puras de distribuicao 3D estratificada, anti-amontoamento, locomocao e selecao de skills dos Monstros Espaciais.
    /// Zero dependencia de UnityEngine.
    /// </summary>
    public static class SpaceMonsterMovementRules
    {
        public const float UniverseMinSpawnRadius = 2900f;
        public const float UniverseMaxSpawnRadius = 13600f;
        public const float MaxVerticalOffsetMeters = 750f;
        public const float KeepOutClearanceMargin = 180f;
        public const float InitialPlayerClearanceMeters = 420f;
        public const float RespawnPlayerClearanceMeters = 480f;
        public const float MinPairwiseSpawnDistanceFloor = 520f;
        public const float PairwiseSpawnRadiusMultiplier = 2.1f;

        public const float DefaultHomeLeashFactor = 1.85f;
        public const float MinHomeLeashRadiusMeters = 900f;
        public const float MaxHomeLeashRadiusMeters = 1950f;
        public const float ReturnToHomeSpeedMultiplier = 1.15f;
        public const float ReturnArriveRadiusMinMeters = 140f;
        public const float ReturnArriveRadiusFactor = 0.25f;
        public const float CombatDisengageRangeFactor = 1.65f;
        public const float MaxHomingAgeSec = 2.4f;
        public const float MaxHomingRangeFactor = 1.10f;
        public const float MaxTravelRangeFactor = 1.15f;
        public const float HomingBreakDotThreshold = -0.15f;
        public const float HomingBreakMinAgeSec = 0.45f;
        public const float DisengageReaggroCooldownSec = 4.0f;

        private const float GoldenAngleRad = 2.39996323f;
        private const float TwoPi = 6.2831853f;

        public static float ComputeHomeLeashRadius(float aggroRangeMeters)
        {
            return ClampFloat(
                aggroRangeMeters * DefaultHomeLeashFactor,
                MinHomeLeashRadiusMeters,
                MaxHomeLeashRadiusMeters);
        }

        public static bool ShouldDisengageByLeash(
            CosmicVec3 currentPos,
            CosmicVec3 homePos,
            float maxLeashRadius,
            CosmicVec3 targetPos,
            float aggroRangeMeters)
        {
            if (maxLeashRadius > 0f)
            {
                float homeDistSq = (currentPos - homePos).SqrMagnitude;
                if (homeDistSq > maxLeashRadius * maxLeashRadius)
                    return true;
            }

            if (aggroRangeMeters > 0f)
            {
                float disengageRange = aggroRangeMeters * CombatDisengageRangeFactor;
                float targetDistSq = (currentPos - targetPos).SqrMagnitude;
                if (targetDistSq > disengageRange * disengageRange)
                    return true;
            }

            return false;
        }

        public static bool HasArrivedHome(CosmicVec3 currentPos, CosmicVec3 homePos, float maxLeashRadius)
        {
            float arriveR = Math.Max(ReturnArriveRadiusMinMeters, maxLeashRadius * ReturnArriveRadiusFactor);
            float distSq = (currentPos - homePos).SqrMagnitude;
            return distSq <= arriveR * arriveR;
        }

        public static List<SpaceMonsterSpawnResult> GenerateInitialUniverseSpawns(
            int seed,
            IReadOnlyList<SpaceMonsterKeepOutZone> keepOutZones,
            CosmicVec3 playerStartPos)
        {
            var speciesList = SpaceMonsterCatalog.AllSpecies;
            var results = new List<SpaceMonsterSpawnResult>(SpaceMonsterCatalog.TotalExpectedSpawnCount);
            var placedPositions = new List<CosmicVec3>(SpaceMonsterCatalog.TotalExpectedSpawnCount);
            var placedSepRadii = new List<float>(SpaceMonsterCatalog.TotalExpectedSpawnCount);

            uint rng = (uint)(seed ^ unchecked((int)0x9E3779B9));
            if (rng == 0u) rng = 0x6D2B79F5u;

            int globalIndex = 0;
            int totalExpected = SpaceMonsterCatalog.TotalExpectedSpawnCount;

            for (int s = 0; s < speciesList.Count; s++)
            {
                var def = speciesList[s];
                int count = SpaceMonsterCatalog.GetSpawnCountForSpecies(def);
                float minR = ClampFloat(def.MinZoneRadius, UniverseMinSpawnRadius, UniverseMaxSpawnRadius);
                float maxR = ClampFloat(def.MaxZoneRadius, minR + 100f, UniverseMaxSpawnRadius);

                for (int inst = 0; inst < count; inst++)
                {
                    // Setor angular estratificado para garantir boa distribuicao ao redor do sistema
                    float sectorBaseAngle = ((globalIndex + 0.5f) / Math.Max(1, totalExpected)) * TwoPi;
                    float sectorSpread = TwoPi / Math.Max(4f, count * 2f);
                    bool placed = false;
                    CosmicVec3 chosen = CosmicVec3.Zero;

                    // 1) Poisson-Disc 3D estratificado
                    for (int attempt = 0; attempt < 96; attempt++)
                    {
                        float angle = sectorBaseAngle + (NextSigned01(ref rng) * 0.5f * sectorSpread);
                        if (attempt >= 32)
                            angle = Next01(ref rng) * TwoPi;

                        float tR = (float)Math.Sqrt(Next01(ref rng));
                        float r = minR + (maxR - minR) * tR;
                        float y = NextSigned01(ref rng) * MaxVerticalOffsetMeters;
                        CosmicVec3 cand = new CosmicVec3((float)Math.Cos(angle) * r, y, (float)Math.Sin(angle) * r);

                        if (IsCandidateValid(cand, def.SeparationRadiusMeters, keepOutZones,
                            placedPositions, placedSepRadii, playerStartPos, InitialPlayerClearanceMeters,
                            enforceFullSpacing: true))
                        {
                            chosen = cand;
                            placed = true;
                            break;
                        }
                    }

                    // 2) Fallback deterministico em espiral aurea (passagem estrita -> passagem relaxada mantendo keep-out e player)
                    if (!placed)
                    {
                        for (int pass = 0; pass < 3 && !placed; pass++)
                        {
                            bool strictSpacing = pass == 0;
                            bool checkPairwise = pass <= 1;
                            float keepMargin = pass == 2 ? KeepOutClearanceMargin * 0.5f : KeepOutClearanceMargin;

                            for (int k = 0; k < 240; k++)
                            {
                                int idx = globalIndex * 17 + k;
                                float frac = (k + 0.5f) / 240f;
                                float angle = idx * GoldenAngleRad;
                                float r = minR + (maxR - minR) * frac;
                                float y = (float)Math.Sin(idx * 1.618034f) * MaxVerticalOffsetMeters;
                                CosmicVec3 cand = new CosmicVec3((float)Math.Cos(angle) * r, y, (float)Math.Sin(angle) * r);

                                if (IsInsideKeepOut(cand, keepOutZones, keepMargin)) continue;
                                if (CosmicVec3.Distance(cand, playerStartPos) < InitialPlayerClearanceMeters) continue;

                                if (checkPairwise)
                                {
                                    bool ok = true;
                                    for (int j = 0; j < placedPositions.Count; j++)
                                    {
                                        float reqDist = strictSpacing
                                            ? Math.Max(MinPairwiseSpawnDistanceFloor, (def.SeparationRadiusMeters + placedSepRadii[j]) * PairwiseSpawnRadiusMultiplier)
                                            : (def.SeparationRadiusMeters + placedSepRadii[j]);
                                        if (CosmicVec3.Distance(cand, placedPositions[j]) < reqDist)
                                        {
                                            ok = false;
                                            break;
                                        }
                                    }
                                    if (!ok) continue;
                                }

                                chosen = cand;
                                placed = true;
                                break;
                            }
                        }
                    }

                    // Garantia absoluta de convergencia mesmo sob cenarios extremos de keep-out
                    if (!placed)
                    {
                        float fallbackAngle = globalIndex * GoldenAngleRad;
                        float fallbackR = (minR + maxR) * 0.5f;
                        chosen = new CosmicVec3(
                            (float)Math.Cos(fallbackAngle) * fallbackR,
                            (float)Math.Sin(globalIndex * 2.13f) * (MaxVerticalOffsetMeters * 0.65f),
                            (float)Math.Sin(fallbackAngle) * fallbackR);
                    }

                    CosmicVec3 radialDir = new CosmicVec3(chosen.X, 0f, chosen.Z).Normalized;
                    CosmicVec3 forward = CosmicQuat.Cross(new CosmicVec3(0f, 1f, 0f), radialDir).Normalized;
                    if (forward.SqrMagnitude < 0.0001f) forward = CosmicVec3.Forward;
                    if ((globalIndex & 1) == 1) forward = forward * -1f;

                    float rHoriz = (float)Math.Sqrt(chosen.X * chosen.X + chosen.Z * chosen.Z);
                    int level = MapDepthLevelRules.ComputeLinearDepthLevel(rHoriz, minR, maxR, def.MinLevel, def.MaxLevel);

                    placedPositions.Add(chosen);
                    placedSepRadii.Add(def.SeparationRadiusMeters);

                    results.Add(new SpaceMonsterSpawnResult
                    {
                        SpeciesId = def.SpeciesId,
                        InstanceIndex = inst,
                        Position = chosen,
                        InitialForward = forward,
                        WanderAnchor = chosen,
                        Level = level
                    });

                    globalIndex++;
                }
            }

            return results;
        }

        public static bool TryPickRespawnPosition(
            int seed,
            SpaceMonsterSpeciesDef species,
            IReadOnlyList<SpaceMonsterKeepOutZone> keepOutZones,
            IReadOnlyList<CosmicVec3> existingMonsterPositions,
            IReadOnlyList<float> existingSepRadii,
            CosmicVec3 playerPos,
            out CosmicVec3 pos)
        {
            if (species == null)
            {
                pos = CosmicVec3.Zero;
                return false;
            }

            uint rng = (uint)(seed ^ unchecked((int)0x85EBCA6B));
            if (rng == 0u) rng = 0x27D4EB2Fu;

            float minR = ClampFloat(species.MinZoneRadius, UniverseMinSpawnRadius, UniverseMaxSpawnRadius);
            float maxR = ClampFloat(species.MaxZoneRadius, minR + 100f, UniverseMaxSpawnRadius);

            for (int attempt = 0; attempt < 96; attempt++)
            {
                float angle = Next01(ref rng) * TwoPi;
                float r = minR + (maxR - minR) * (float)Math.Sqrt(Next01(ref rng));
                float y = NextSigned01(ref rng) * MaxVerticalOffsetMeters;
                CosmicVec3 cand = new CosmicVec3((float)Math.Cos(angle) * r, y, (float)Math.Sin(angle) * r);

                if (IsCandidateValid(cand, species.SeparationRadiusMeters, keepOutZones,
                    existingMonsterPositions, existingSepRadii, playerPos, RespawnPlayerClearanceMeters,
                    enforceFullSpacing: true))
                {
                    pos = cand;
                    return true;
                }
            }

            // Fallback deterministico em espiral aurea (estrito -> relaxado)
            for (int pass = 0; pass < 2; pass++)
            {
                bool strict = pass == 0;
                for (int k = 0; k < 200; k++)
                {
                    float frac = (k + 0.5f) / 200f;
                    float angle = (seed * 0.37f) + k * GoldenAngleRad;
                    float r = minR + (maxR - minR) * frac;
                    float y = (float)Math.Sin((k + seed) * 1.618034f) * MaxVerticalOffsetMeters;
                    CosmicVec3 cand = new CosmicVec3((float)Math.Cos(angle) * r, y, (float)Math.Sin(angle) * r);

                    if (IsCandidateValid(cand, species.SeparationRadiusMeters, keepOutZones,
                        existingMonsterPositions, existingSepRadii, playerPos, RespawnPlayerClearanceMeters,
                        enforceFullSpacing: strict))
                    {
                        pos = cand;
                        return true;
                    }
                }
            }

            pos = CosmicVec3.Zero;
            return false;
        }

        public static CosmicVec3 ComputeAntiClumpRepulsion(
            int selfIndex,
            IReadOnlyList<CosmicVec3> positions,
            IReadOnlyList<float> sepRadii)
        {
            if (positions == null || sepRadii == null || selfIndex < 0 || selfIndex >= positions.Count)
                return CosmicVec3.Zero;

            CosmicVec3 selfPos = positions[selfIndex];
            float rA = selfIndex < sepRadii.Count ? Math.Max(1f, sepRadii[selfIndex]) : 100f;
            CosmicVec3 up = new CosmicVec3(0f, 1f, 0f);
            CosmicVec3 totalAccel = CosmicVec3.Zero;

            int count = Math.Min(positions.Count, sepRadii.Count);
            for (int j = 0; j < count; j++)
            {
                if (j == selfIndex) continue;

                CosmicVec3 delta = selfPos - positions[j];
                float distSq = delta.SqrMagnitude;
                float rB = Math.Max(1f, sepRadii[j]);
                float hardDist = rA + rB;
                float softDist = hardDist * 1.65f;

                if (distSq >= softDist * softDist) continue;

                CosmicVec3 dir;
                float dist;
                if (distSq < 0.0001f)
                {
                    float a = (selfIndex * 1.7f + j * 2.3f);
                    dir = new CosmicVec3((float)Math.Cos(a), 0.15f, (float)Math.Sin(a)).Normalized;
                    dist = 0.01f;
                }
                else
                {
                    dist = (float)Math.Sqrt(distSq);
                    dir = delta * (1f / dist);
                }

                // Repulsao suave quadratica dentro de 1.65*(rA+rB)
                float softNorm = Clamp01((softDist - dist) / (softDist - hardDist * 0.15f));
                float softStrength = softNorm * softNorm * 58f;
                totalAccel = totalAccel + dir * softStrength;

                // Repulsao dura cubica dentro de (rA+rB)
                if (dist < hardDist)
                {
                    float hardNorm = Clamp01((hardDist - dist) / hardDist);
                    float hardStrength = hardNorm * hardNorm * hardNorm * 260f;
                    totalAccel = totalAccel + dir * hardStrength;
                }

                // Swirl tangencial 3D para evitar travamento frontal e criar curvas organicas
                CosmicVec3 tangent = CosmicQuat.Cross(dir, up);
                if (tangent.SqrMagnitude < 0.0001f)
                    tangent = CosmicQuat.Cross(dir, new CosmicVec3(1f, 0f, 0f));
                tangent = tangent.Normalized;
                float swirlSign = ((selfIndex + j) & 1) == 0 ? 1f : -1f;
                totalAccel = totalAccel + tangent * (softNorm * 28f * swirlSign);
            }

            float mag = totalAccel.Magnitude;
            const float maxAntiClumpAccel = 420f;
            if (mag > maxAntiClumpAccel)
                totalAccel = totalAccel * (maxAntiClumpAccel / mag);

            return totalAccel;
        }

        public static void EnforcePairwiseSeparation(
            IList<CosmicVec3> positions,
            IReadOnlyList<float> sepRadii)
        {
            if (positions == null || sepRadii == null) return;
            int count = Math.Min(positions.Count, sepRadii.Count);
            if (count <= 1) return;

            for (int iter = 0; iter < 6; iter++)
            {
                bool anyOverlap = false;
                for (int i = 0; i < count; i++)
                {
                    float rA = Math.Max(1f, sepRadii[i]);
                    for (int j = i + 1; j < count; j++)
                    {
                        float rB = Math.Max(1f, sepRadii[j]);
                        float minDist = rA + rB;
                        CosmicVec3 delta = positions[i] - positions[j];
                        float distSq = delta.SqrMagnitude;
                        if (distSq >= minDist * minDist) continue;

                        anyOverlap = true;
                        CosmicVec3 dir;
                        float dist;
                        if (distSq < 0.0001f)
                        {
                            float a = (i * 2.399963f + j * 0.7f);
                            dir = new CosmicVec3((float)Math.Cos(a), 0f, (float)Math.Sin(a)).Normalized;
                            dist = 0f;
                        }
                        else
                        {
                            dist = (float)Math.Sqrt(distSq);
                            dir = delta * (1f / dist);
                        }

                        float pushEach = (minDist - dist) * 0.5025f;
                        positions[i] = positions[i] + dir * pushEach;
                        positions[j] = positions[j] - dir * pushEach;
                    }
                }
                if (!anyOverlap) break;
            }
        }

        public static void StepMonsterLocomotion(
            ref SpaceMonsterLocomotionState state,
            float dt,
            CosmicVec3 antiClumpAccel,
            IReadOnlyList<SpaceMonsterKeepOutZone> keepOutZones,
            ref uint rngState)
        {
            if (dt <= 0f) return;
            if (dt > 0.1f) dt = 0.1f;

            if (rngState == 0u) rngState = 0x9E3779B9u;

            float maxSpeed = Math.Max(4f, state.MaxSpeed);
            float minR = ClampFloat(state.MinZoneRadius, 500f, UniverseMaxSpawnRadius);
            float maxR = ClampFloat(state.MaxZoneRadius, minR + 50f, UniverseMaxSpawnRadius + 2000f);
            float turnRate = Math.Max(0.4f, state.TurnRateRad);

            state.BobPhase += dt * 1.15f;
            if (state.BobPhase > TwoPi) state.BobPhase -= TwoPi;

            bool returningHome = state.IsReturningHome;
            bool arrivedHomeThisTick = false;
            if (returningHome && HasArrivedHome(state.Position, state.HomePosition, state.MaxLeashRadius))
            {
                state.IsReturningHome = false;
                state.WanderTarget = state.HomePosition;
                returningHome = false;
                arrivedHomeThisTick = true;
            }

            float effectiveMaxSpeed = returningHome ? (maxSpeed * ReturnToHomeSpeedMultiplier) : maxSpeed;
            CosmicVec3 desiredVel;
            if (returningHome)
            {
                CosmicVec3 toHome = state.HomePosition - state.Position;
                CosmicVec3 homeDir = toHome.Magnitude > 0.001f ? toHome.Normalized : state.Forward.Normalized;
                if (homeDir.SqrMagnitude < 0.0001f) homeDir = CosmicVec3.Forward;
                desiredVel = homeDir * effectiveMaxSpeed;
            }
            else if (state.InCombat && !arrivedHomeThisTick)
            {
                CosmicVec3 toTarget = state.CombatTargetPos - state.Position;
                float dist = toTarget.Magnitude;
                CosmicVec3 toDir = dist > 0.001f ? toTarget * (1f / dist) : CosmicVec3.Forward;
                float pref = Math.Max(80f, state.PreferredCombatRange);

                CosmicVec3 tangent = CosmicQuat.Cross(toDir, new CosmicVec3(0f, 1f, 0f));
                if (tangent.SqrMagnitude < 0.0001f)
                    tangent = new CosmicVec3(1f, 0f, 0f);
                tangent = tangent.Normalized;

                float radialError = dist - pref;
                float radialFactor = ClampFloat(radialError / Math.Max(60f, pref * 0.55f), -1f, 1f);
                float verticalBob = (float)Math.Sin(state.BobPhase) * 0.16f;

                CosmicVec3 steerDir = (toDir * radialFactor + tangent * 0.85f + new CosmicVec3(0f, verticalBob, 0f)).Normalized;
                desiredVel = steerDir * maxSpeed;
            }
            else
            {
                if (!arrivedHomeThisTick)
                {
                    state.WanderTimer -= dt;
                    float distToWander = CosmicVec3.Distance(state.Position, state.WanderTarget);
                    if (state.WanderTimer <= 0f || distToWander < 95f || state.WanderTarget.SqrMagnitude < 1f)
                    {
                        float curAngle = (float)Math.Atan2(state.Position.Z, state.Position.X);
                        float nextAngle = curAngle + NextSigned01(ref rngState) * 1.45f;
                        float nextR = minR + (maxR - minR) * (0.12f + Next01(ref rngState) * 0.76f);
                        float nextY = NextSigned01(ref rngState) * (MaxVerticalOffsetMeters * 0.85f);
                        state.WanderTarget = new CosmicVec3((float)Math.Cos(nextAngle) * nextR, nextY, (float)Math.Sin(nextAngle) * nextR);
                        state.WanderTimer = 6.5f + Next01(ref rngState) * 7.5f;
                    }
                }

                CosmicVec3 toWander = state.WanderTarget - state.Position;
                CosmicVec3 wanderDir = toWander.Magnitude > 0.001f ? toWander.Normalized : state.Forward.Normalized;
                if (wanderDir.SqrMagnitude < 0.0001f) wanderDir = CosmicVec3.Forward;
                desiredVel = wanderDir * (maxSpeed * 0.78f);
            }

            // Leash suave para manter monstros fora de zonas nao permitidas
            float horizR = (float)Math.Sqrt(state.Position.X * state.Position.X + state.Position.Z * state.Position.Z);
            CosmicVec3 zoneAvoidAccel = CosmicVec3.Zero;
            if (!returningHome && horizR > 0.001f)
            {
                CosmicVec3 radialOut = new CosmicVec3(state.Position.X / horizR, 0f, state.Position.Z / horizR);
                if (!state.InCombat)
                {
                    if (horizR < minR)
                        zoneAvoidAccel = zoneAvoidAccel + radialOut * Math.Min(90f, (minR - horizR) * 0.25f);
                    else if (horizR > maxR)
                        zoneAvoidAccel = zoneAvoidAccel - radialOut * Math.Min(90f, (horizR - maxR) * 0.25f);
                }
                else if (state.MaxLeashRadius > 0f)
                {
                    const float combatRingBuffer = 250f;
                    if (horizR < minR - combatRingBuffer)
                        zoneAvoidAccel = zoneAvoidAccel + radialOut * Math.Min(65f, (minR - combatRingBuffer - horizR) * 0.20f);
                    else if (horizR > maxR + combatRingBuffer)
                        zoneAvoidAccel = zoneAvoidAccel - radialOut * Math.Min(65f, (horizR - (maxR + combatRingBuffer)) * 0.20f);
                }
            }

            // Desvio de obstaculos keep-out (planetas, sol, buracos negros)
            if (keepOutZones != null)
            {
                for (int i = 0; i < keepOutZones.Count; i++)
                {
                    var zone = keepOutZones[i];
                    float avoidRadius = zone.Radius + KeepOutClearanceMargin + 140f;
                    float hardRadius = zone.Radius + KeepOutClearanceMargin;
                    CosmicVec3 d = state.Position - zone.Center;
                    float distSq = d.SqrMagnitude;
                    if (distSq >= avoidRadius * avoidRadius) continue;

                    float dist = distSq > 0.0001f ? (float)Math.Sqrt(distSq) : 0.01f;
                    CosmicVec3 n = distSq > 0.0001f ? d * (1f / dist) : new CosmicVec3(0f, 1f, 0f);
                    float pen = Clamp01((avoidRadius - dist) / (avoidRadius - Math.Max(1f, zone.Radius)));
                    float push = dist < hardRadius ? (160f + pen * 240f) : (pen * pen * 110f);
                    zoneAvoidAccel = zoneAvoidAccel + n * push;
                }
            }

            // Retencao suave no teto/piso vertical |Y| <= 750m
            if (state.Position.Y > MaxVerticalOffsetMeters * 0.9f)
                zoneAvoidAccel = zoneAvoidAccel + new CosmicVec3(0f, -45f, 0f);
            else if (state.Position.Y < -MaxVerticalOffsetMeters * 0.9f)
                zoneAvoidAccel = zoneAvoidAccel + new CosmicVec3(0f, 45f, 0f);

            CosmicVec3 steerAccel = (desiredVel - state.Velocity) * 1.9f + antiClumpAccel + zoneAvoidAccel;
            state.Velocity = state.Velocity + steerAccel * dt;

            // Clamp de velocidade maxima
            float speed = state.Velocity.Magnitude;
            if (speed > effectiveMaxSpeed)
                state.Velocity = state.Velocity * (effectiveMaxSpeed / speed);

            state.Position = state.Position + state.Velocity * dt;

            // Clamp rigido vertical
            if (state.Position.Y > MaxVerticalOffsetMeters)
            {
                state.Position.Y = MaxVerticalOffsetMeters;
                if (state.Velocity.Y > 0f) state.Velocity.Y *= -0.25f;
            }
            else if (state.Position.Y < -MaxVerticalOffsetMeters)
            {
                state.Position.Y = -MaxVerticalOffsetMeters;
                if (state.Velocity.Y < 0f) state.Velocity.Y *= -0.25f;
            }

            if (returningHome && HasArrivedHome(state.Position, state.HomePosition, state.MaxLeashRadius))
            {
                state.IsReturningHome = false;
                state.WanderTarget = state.HomePosition;
            }

            // Rotacao suave de orientacao (Forward)
            CosmicVec3 targetFwd = speed > 1.5f ? (state.Velocity * (1f / speed)) : state.Forward.Normalized;
            if (targetFwd.SqrMagnitude < 0.0001f) targetFwd = CosmicVec3.Forward;
            CosmicVec3 currentFwd = state.Forward.Normalized;
            if (currentFwd.SqrMagnitude < 0.0001f) currentFwd = targetFwd;
            float lerpT = Clamp01(turnRate * dt);
            state.Forward = CosmicVec3.Lerp(currentFwd, targetFwd, lerpT).Normalized;
            if (state.Forward.SqrMagnitude < 0.0001f) state.Forward = targetFwd;
        }

        public const float ShieldRegenSporesSkipThreshold01 = 0.90f;

        public static int SelectNextReadySkill(
            SpaceMonsterSpeciesDef species,
            float hpRatio01,
            float distToPlayer,
            float[] cooldownsRemaining,
            bool anotherMonsterIsTelegraphing,
            ref uint rngState,
            float shieldRatio01 = 0f)
        {
            if (species == null || species.Skills == null || species.Skills.Count == 0)
                return -1;
            if (anotherMonsterIsTelegraphing)
                return -1;
            if (rngState == 0u) rngState = 0x9E3779B9u;

            float safeShieldRatio01 = float.IsNaN(shieldRatio01) ? 0f : Clamp01(shieldRatio01);

            bool[] ready = new bool[3];
            int readyCount = 0;
            int ultimateIndex = -1;

            int skillCount = Math.Min(3, species.Skills.Count);
            for (int i = 0; i < skillCount; i++)
            {
                var sk = species.Skills[i];
                if (sk == null) continue;
                float cd = (cooldownsRemaining != null && i < cooldownsRemaining.Length) ? cooldownsRemaining[i] : 0f;
                if (cd > 0.001f) continue;
                if (distToPlayer > sk.RangeMeters) continue;
                if (sk.DeliveryKind == SpaceMonsterSkillDelivery.ShieldRegenSpores
                    && safeShieldRatio01 >= ShieldRegenSporesSkipThreshold01)
                    continue;

                ready[i] = true;
                readyCount++;
                if (sk.IsUltimate || i == 2)
                    ultimateIndex = i;
            }

            if (readyCount == 0) return -1;

            // Prioriza Ultimate (s3) quando HP <= 65%
            if (ultimateIndex >= 0 && ready[ultimateIndex])
            {
                if (hpRatio01 <= 0.35f) return ultimateIndex;
                if (hpRatio01 <= 0.65f)
                {
                    if (readyCount == 1 || Next01(ref rngState) < 0.72f)
                        return ultimateIndex;
                }
                else if (readyCount == 1 || Next01(ref rngState) < 0.18f)
                {
                    return ultimateIndex;
                }
            }

            // Seleciona entre skills taticas/controle prontas (preferindo s2/s1)
            int nonUltCount = 0;
            for (int i = 0; i < skillCount; i++)
                if (ready[i] && i != ultimateIndex) nonUltCount++;

            if (nonUltCount > 0)
            {
                int pick = (int)(Next01(ref rngState) * nonUltCount);
                if (pick >= nonUltCount) pick = nonUltCount - 1;
                int seen = 0;
                for (int i = 0; i < skillCount; i++)
                {
                    if (!ready[i] || i == ultimateIndex) continue;
                    if (seen == pick) return i;
                    seen++;
                }
            }

            for (int i = 0; i < skillCount; i++)
                if (ready[i]) return i;

            return -1;
        }

        private static bool IsCandidateValid(
            CosmicVec3 candidate,
            float selfSepRadius,
            IReadOnlyList<SpaceMonsterKeepOutZone> keepOutZones,
            IReadOnlyList<CosmicVec3> existingPositions,
            IReadOnlyList<float> existingSepRadii,
            CosmicVec3 playerPos,
            float minPlayerDist,
            bool enforceFullSpacing)
        {
            if (IsInsideKeepOut(candidate, keepOutZones, KeepOutClearanceMargin))
                return false;
            if (CosmicVec3.Distance(candidate, playerPos) < minPlayerDist)
                return false;

            if (existingPositions != null && existingSepRadii != null)
            {
                int n = Math.Min(existingPositions.Count, existingSepRadii.Count);
                for (int i = 0; i < n; i++)
                {
                    float req = enforceFullSpacing
                        ? Math.Max(MinPairwiseSpawnDistanceFloor, (selfSepRadius + existingSepRadii[i]) * PairwiseSpawnRadiusMultiplier)
                        : (selfSepRadius + existingSepRadii[i]);
                    if (CosmicVec3.Distance(candidate, existingPositions[i]) < req)
                        return false;
                }
            }

            return true;
        }

        private static bool IsInsideKeepOut(
            CosmicVec3 candidate,
            IReadOnlyList<SpaceMonsterKeepOutZone> keepOutZones,
            float margin)
        {
            if (keepOutZones == null) return false;
            for (int i = 0; i < keepOutZones.Count; i++)
            {
                var z = keepOutZones[i];
                if (CosmicVec3.Distance(candidate, z.Center) < z.Radius + margin)
                    return true;
            }
            return false;
        }

        private static float Next01(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777216f;
        }

        private static float NextSigned01(ref uint state)
        {
            return Next01(ref state) * 2f - 1f;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float ClampFloat(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
