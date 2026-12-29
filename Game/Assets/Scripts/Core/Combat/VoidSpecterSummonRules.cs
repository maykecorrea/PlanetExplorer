using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    public struct Vec2XZ
    {
        public float X;
        public float Z;

        public Vec2XZ(float x, float z)
        {
            X = x;
            Z = z;
        }

        public float LengthSquared => X * X + Z * Z;
        public float Length => (float)Math.Sqrt(X * X + Z * Z);

        public static float Distance(Vec2XZ a, Vec2XZ b)
        {
            float dx = b.X - a.X;
            float dz = b.Z - a.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static float Distance(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax;
            float dz = bz - az;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static float DistanceSquared(Vec2XZ a, Vec2XZ b)
        {
            float dx = b.X - a.X;
            float dz = b.Z - a.Z;
            return dx * dx + dz * dz;
        }

        public static Vec2XZ operator +(Vec2XZ a, Vec2XZ b) => new Vec2XZ(a.X + b.X, a.Z + b.Z);
        public static Vec2XZ operator -(Vec2XZ a, Vec2XZ b) => new Vec2XZ(a.X - b.X, a.Z - b.Z);
        public static Vec2XZ operator *(Vec2XZ a, float s) => new Vec2XZ(a.X * s, a.Z * s);
    }

    public struct VoidSpecterTargetCandidate
    {
        public int Id;
        public float X;
        public float Z;
        public float BodyRadius;
        public bool IsBoss;

        public VoidSpecterTargetCandidate(int id, float x, float z, float bodyRadius = 0.5f, bool isBoss = false)
        {
            Id = id;
            X = x;
            Z = z;
            BodyRadius = bodyRadius > 0f ? bodyRadius : 0f;
            IsBoss = isBoss;
        }
    }

    public struct VoidSpecterFireCommand
    {
        public int SpecterId;
        public int TargetId;
        public float OriginX;
        public float OriginZ;
        public float TargetX;
        public float TargetZ;
        public float BoltPowerMultiplier;
        public int ShotNumber;
        public bool IsOvercharge;
        public bool IsAscended;
    }

    public sealed class VoidSpecterSimState
    {
        public int Id;
        public float PosX;
        public float PosZ;
        public float RemainingSeconds;
        public float AttackCooldownSeconds;
        public float EffectivePowerMultiplier;
        public bool IsAscended;
        public int ShotCount;
        public float OrbitPhaseOffsetRad;
        public float LastTargetX;
        public float LastTargetZ;
        public bool HasTarget;
    }

    /// <summary>
    /// Regras puras (Core) para invocacao, duracao, escalonamento de poder,
    /// perseguicao a media distancia e disparos sombrios do Espectro do Vazio
    /// (<see cref="ClonePathCatalog.VazInvocarEspectro"/>).
    /// </summary>
    public static class VoidSpecterSummonRules
    {
        public const float DefaultDurationSeconds = 12.0f;
        public const float AscendedDurationSeconds = 15.0f;
        public const int MaxSimultaneousSpecters = 3;

        public const float InitialAttackDelaySeconds = 0.28f;
        public const float PowerCastIntervalSeconds = 1.15f;

        public const float SearchRadiusMeters = 16.0f;
        public const float PreferredCastRangeMeters = 6.5f;
        public const float MinStandOffRangeMeters = 2.6f;

        public const float ChaseSpeedMetersPerSecond = 8.4f;
        public const float FollowSpeedMetersPerSecond = 6.4f;
        public const float FollowOrbitRadiusMeters = 2.15f;

        public const float BoltProjectileSpeedMetersPerSecond = 26.0f;
        public const float BoltSplashRadiusMeters = 2.1f;

        public const float BaseBoltPowerFactor = 0.58f;
        public const float OverchargeMultiplier = 1.24f;
        public const float AscendedOverchargeMultiplier = 1.32f;
        public const int TacticalTurnDuration = 3;

        public static bool IsVoidSpecterSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return false;
            return string.Equals(skillId.Trim(), ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase);
        }

        public static float ResolveDurationSeconds(bool isAscended, float overrideDuration = -1f)
        {
            if (overrideDuration > 0f)
                return overrideDuration;
            return isAscended ? AscendedDurationSeconds : DefaultDurationSeconds;
        }

        public static float ResolveDurationForUnit(CombatUnitState hero, string skillId = null)
        {
            string effectiveId = string.IsNullOrWhiteSpace(skillId)
                ? ClonePathCatalog.VazInvocarEspectro
                : skillId.Trim();
            bool isAscended = hero != null && hero.IsSkillTranscended(effectiveId);
            return ResolveDurationSeconds(isAscended);
        }

        public static float ComputeEffectivePowerMultiplier(CombatUnitState hero, float slotBasePowerMultiplier, string skillId = null)
        {
            string effectiveId = string.IsNullOrWhiteSpace(skillId)
                ? ClonePathCatalog.VazInvocarEspectro
                : skillId.Trim();
            float slotBase = Math.Max(1.0f, slotBasePowerMultiplier);
            float treeMult = hero != null
                ? Math.Max(1.0f, SkillTreeSystem.GetEffectiveSkillPowerMultiplier(hero, effectiveId))
                : 1.0f;
            return slotBase * treeMult;
        }

        public static bool IsOverchargeShot(int shotNumber)
        {
            return shotNumber > 0 && (shotNumber % 3) == 0;
        }

        public static float ComputeBoltPowerMultiplier(float effectiveSkillPowerMult, int shotNumber, bool isAscended)
        {
            float basePower = Math.Max(0f, effectiveSkillPowerMult) * BaseBoltPowerFactor;
            if (!IsOverchargeShot(shotNumber))
                return basePower;
            return basePower * (isAscended ? AscendedOverchargeMultiplier : OverchargeMultiplier);
        }
    }

    /// <summary>
    /// Simulador deterministico puro do elenco ativo de Espectros do Vazio em tempo real.
    /// Gerencia ate <see cref="VoidSpecterSummonRules.MaxSimultaneousSpecters"/> unidades,
    /// perseguicao a media distancia, orbita ao redor do heroi e comandos de disparo.
    /// </summary>
    public sealed class VoidSpecterRosterSim
    {
        private const float FireRangeBufferMeters = 1.25f;
        private const float IdleOrbitAngularSpeedRadPerSec = 1.45f;
        private const float ExpirationEpsilonSeconds = 1e-4f;

        private readonly List<VoidSpecterSimState> _active =
            new List<VoidSpecterSimState>(VoidSpecterSummonRules.MaxSimultaneousSpecters + 1);
        private int _nextId = 1;

        public int Count => _active.Count;
        public IReadOnlyList<VoidSpecterSimState> ActiveSpecters => _active;

        public float MaxRemainingSeconds
        {
            get
            {
                float max = 0f;
                for (int i = 0; i < _active.Count; i++)
                {
                    if (_active[i].RemainingSeconds > max)
                        max = _active[i].RemainingSeconds;
                }
                return max;
            }
        }

        public void Clear()
        {
            _active.Clear();
        }

        public bool TryGetSpecter(int id, out VoidSpecterSimState state)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Id == id)
                {
                    state = _active[i];
                    return true;
                }
            }
            state = null;
            return false;
        }

        public bool TrySetPosition(int id, float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return false;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Id == id)
                {
                    _active[i].PosX = x;
                    _active[i].PosZ = z;
                    return true;
                }
            }
            return false;
        }

        public int Spawn(float x, float z, float durationSeconds, float effectivePowerMult, bool isAscended)
        {
            return Spawn(x, z, durationSeconds, effectivePowerMult, isAscended, out _);
        }

        public int Spawn(
            float x,
            float z,
            float durationSeconds,
            float effectivePowerMult,
            bool isAscended,
            out int evictedSpecterId)
        {
            evictedSpecterId = 0;
            while (_active.Count >= VoidSpecterSummonRules.MaxSimultaneousSpecters)
            {
                if (evictedSpecterId == 0)
                    evictedSpecterId = _active[0].Id;
                _active.RemoveAt(0);
            }

            int id = _nextId++;
            int slotIndex = (id - 1) % VoidSpecterSummonRules.MaxSimultaneousSpecters;
            float phaseOffset = slotIndex * (2.0f * (float)Math.PI / VoidSpecterSummonRules.MaxSimultaneousSpecters);
            float resolvedDuration = VoidSpecterSummonRules.ResolveDurationSeconds(isAscended, durationSeconds);
            float resolvedPower = effectivePowerMult > 0f && IsFinite(effectivePowerMult)
                ? effectivePowerMult
                : 1.0f;

            var state = new VoidSpecterSimState
            {
                Id = id,
                PosX = IsFinite(x) ? x : 0f,
                PosZ = IsFinite(z) ? z : 0f,
                RemainingSeconds = resolvedDuration,
                AttackCooldownSeconds = VoidSpecterSummonRules.InitialAttackDelaySeconds,
                EffectivePowerMultiplier = resolvedPower,
                IsAscended = isAscended,
                ShotCount = 0,
                OrbitPhaseOffsetRad = phaseOffset,
                LastTargetX = IsFinite(x) ? x : 0f,
                LastTargetZ = IsFinite(z) ? z : 0f,
                HasTarget = false
            };

            _active.Add(state);
            return id;
        }

        public void Step(
            float dt,
            float heroX,
            float heroZ,
            float totalElapsedSeconds,
            IList<VoidSpecterTargetCandidate> targets,
            List<VoidSpecterFireCommand> outFireCommands,
            List<int> outExpiredIds)
        {
            if (outFireCommands != null) outFireCommands.Clear();
            if (outExpiredIds != null) outExpiredIds.Clear();

            if (dt <= 0f || !IsFinite(dt))
                return;

            float safeHeroX = IsFinite(heroX) ? heroX : 0f;
            float safeHeroZ = IsFinite(heroZ) ? heroZ : 0f;
            float safeElapsed = IsFinite(totalElapsedSeconds) ? totalElapsedSeconds : 0f;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var sp = _active[i];
                sp.RemainingSeconds -= dt;
                if (sp.RemainingSeconds <= ExpirationEpsilonSeconds)
                {
                    if (outExpiredIds != null)
                        outExpiredIds.Add(sp.Id);
                    _active.RemoveAt(i);
                }
            }

            if (_active.Count == 0)
                return;

            for (int i = 0; i < _active.Count; i++)
            {
                var sp = _active[i];
                bool found = TryFindBestTarget(sp, safeHeroX, safeHeroZ, targets, out VoidSpecterTargetCandidate bestTarget);

                if (found)
                {
                    float body = bestTarget.BodyRadius > 0f && IsFinite(bestTarget.BodyRadius) ? bestTarget.BodyRadius : 0f;
                    sp.HasTarget = true;
                    sp.LastTargetX = bestTarget.X;
                    sp.LastTargetZ = bestTarget.Z;

                    float dxToTarget = bestTarget.X - sp.PosX;
                    float dzToTarget = bestTarget.Z - sp.PosZ;
                    float distToTarget = (float)Math.Sqrt(dxToTarget * dxToTarget + dzToTarget * dzToTarget);

                    float preferredDist = VoidSpecterSummonRules.PreferredCastRangeMeters + body;
                    float minStandOff = VoidSpecterSummonRules.MinStandOffRangeMeters + body;
                    float fireRange = preferredDist + FireRangeBufferMeters;

                    if (distToTarget > preferredDist)
                    {
                        float step = Math.Min(distToTarget - preferredDist, VoidSpecterSummonRules.ChaseSpeedMetersPerSecond * dt);
                        if (step > 0f && distToTarget > 1e-5f)
                        {
                            float inv = 1f / distToTarget;
                            sp.PosX += dxToTarget * inv * step;
                            sp.PosZ += dzToTarget * inv * step;
                        }
                    }
                    else if (distToTarget < minStandOff)
                    {
                        float backMax = VoidSpecterSummonRules.FollowSpeedMetersPerSecond * 0.75f * dt;
                        float step = Math.Min(minStandOff - distToTarget, backMax);
                        if (step > 0f)
                        {
                            float awayX;
                            float awayZ;
                            if (distToTarget > 1e-5f)
                            {
                                float inv = 1f / distToTarget;
                                awayX = -dxToTarget * inv;
                                awayZ = -dzToTarget * inv;
                            }
                            else
                            {
                                awayX = (float)Math.Cos(sp.OrbitPhaseOffsetRad);
                                awayZ = (float)Math.Sin(sp.OrbitPhaseOffsetRad);
                            }
                            sp.PosX += awayX * step;
                            sp.PosZ += awayZ * step;
                        }
                    }

                    float updatedDist = Vec2XZ.Distance(sp.PosX, sp.PosZ, bestTarget.X, bestTarget.Z);
                    if (updatedDist <= fireRange)
                    {
                        sp.AttackCooldownSeconds -= dt;
                        if (sp.AttackCooldownSeconds <= 0f)
                        {
                            sp.AttackCooldownSeconds = VoidSpecterSummonRules.PowerCastIntervalSeconds;
                            sp.ShotCount += 1;
                            bool isOvercharge = VoidSpecterSummonRules.IsOverchargeShot(sp.ShotCount);
                            float boltPower = VoidSpecterSummonRules.ComputeBoltPowerMultiplier(
                                sp.EffectivePowerMultiplier,
                                sp.ShotCount,
                                sp.IsAscended);

                            if (outFireCommands != null)
                            {
                                outFireCommands.Add(new VoidSpecterFireCommand
                                {
                                    SpecterId = sp.Id,
                                    TargetId = bestTarget.Id,
                                    OriginX = sp.PosX,
                                    OriginZ = sp.PosZ,
                                    TargetX = bestTarget.X,
                                    TargetZ = bestTarget.Z,
                                    BoltPowerMultiplier = boltPower,
                                    ShotNumber = sp.ShotCount,
                                    IsOvercharge = isOvercharge,
                                    IsAscended = sp.IsAscended
                                });
                            }
                        }
                    }
                    else
                    {
                        sp.AttackCooldownSeconds = Math.Max(0f, sp.AttackCooldownSeconds - dt * 0.5f);
                    }
                }
                else
                {
                    sp.HasTarget = false;
                    sp.LastTargetX = safeHeroX;
                    sp.LastTargetZ = safeHeroZ;
                    sp.AttackCooldownSeconds = Math.Max(0f, sp.AttackCooldownSeconds - dt * 0.5f);

                    float orbitAngle = safeElapsed * IdleOrbitAngularSpeedRadPerSec + sp.OrbitPhaseOffsetRad;
                    float desiredX = safeHeroX + (float)Math.Cos(orbitAngle) * VoidSpecterSummonRules.FollowOrbitRadiusMeters;
                    float desiredZ = safeHeroZ + (float)Math.Sin(orbitAngle) * VoidSpecterSummonRules.FollowOrbitRadiusMeters;

                    float dx = desiredX - sp.PosX;
                    float dz = desiredZ - sp.PosZ;
                    float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                    float maxStep = VoidSpecterSummonRules.FollowSpeedMetersPerSecond * dt;
                    if (dist <= maxStep)
                    {
                        sp.PosX = desiredX;
                        sp.PosZ = desiredZ;
                    }
                    else if (dist > 1e-5f)
                    {
                        float inv = maxStep / dist;
                        sp.PosX += dx * inv;
                        sp.PosZ += dz * inv;
                    }
                }
            }
        }

        private static bool TryFindBestTarget(
            VoidSpecterSimState sp,
            float heroX,
            float heroZ,
            IList<VoidSpecterTargetCandidate> targets,
            out VoidSpecterTargetCandidate bestTarget)
        {
            bestTarget = default;
            if (targets == null || targets.Count == 0)
                return false;

            bool found = false;
            float bestEdgeDist = float.MaxValue;
            float bestHeroEdgeDist = float.MaxValue;

            for (int i = 0; i < targets.Count; i++)
            {
                var c = targets[i];
                if (!IsFinite(c.X) || !IsFinite(c.Z))
                    continue;

                float body = c.BodyRadius > 0f && IsFinite(c.BodyRadius) ? c.BodyRadius : 0f;
                float dSpec = Vec2XZ.Distance(sp.PosX, sp.PosZ, c.X, c.Z);
                float dHero = Vec2XZ.Distance(heroX, heroZ, c.X, c.Z);
                float edgeSpec = Math.Max(0f, dSpec - body);
                float edgeHero = Math.Max(0f, dHero - body);

                if (edgeSpec > VoidSpecterSummonRules.SearchRadiusMeters
                    && edgeHero > VoidSpecterSummonRules.SearchRadiusMeters)
                    continue;

                if (!found
                    || edgeSpec < bestEdgeDist - 1e-4f
                    || (Math.Abs(edgeSpec - bestEdgeDist) <= 1e-4f
                        && (edgeHero < bestHeroEdgeDist - 1e-4f
                            || (Math.Abs(edgeHero - bestHeroEdgeDist) <= 1e-4f && c.Id < bestTarget.Id))))
                {
                    found = true;
                    bestEdgeDist = edgeSpec;
                    bestHeroEdgeDist = edgeHero;
                    bestTarget = c;
                }
            }

            return found;
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }
    }
}
