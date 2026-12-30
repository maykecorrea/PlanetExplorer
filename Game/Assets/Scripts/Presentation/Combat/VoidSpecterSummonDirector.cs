using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Combat
{
    public struct VoidSpecterTargetProxy
    {
        public int Id;
        public object Payload;
        public Vector3 Position;
        public float BodyRadius;
        public bool IsBoss;
    }

    public sealed class VoidSpecterHostAdapter
    {
        public Func<Vector3> GetHeroFeetPos;
        public Func<Vector3> GetHeroForward;
        public Func<Vector3, float> SampleGroundY;
        public Func<Vector3, Vector3, bool> HasLineClear;
        public Func<bool> IsPausedOrDead;
        public Func<CombatUnitState> GetHeroUnit;
        public Action<List<VoidSpecterTargetProxy>> CollectTargets;
        public Func<int, Vector3?> ResolveLiveTargetPos;
        public Action<VoidSpecterTargetProxy, float, bool, int, Vector3, Vector3> OnBoltImpact;
        public Action<Vector3> OnSpecterSpawnedCallback;
        public Action<Vector3> OnSpecterDismissedCallback;
    }

    /// <summary>
    /// Diretor unificado por cena para invocacoes 3D reais do Espectro do Vazio
    /// (<see cref="ClonePathCatalog.VazInvocarEspectro"/> e espectros bonus de
    /// <see cref="ClonePathCatalog.VazColapsoApocalipse"/>).
    /// Gerencia o ciclo de vida completo sem acoplamento a uma cena especifica:
    /// spawn, perseguicao a media distancia via <see cref="VoidSpecterRosterSim"/>,
    /// disparos de projeteis sombrios teleguiados, impacto, audio e badge de HUD.
    /// </summary>
    public sealed class VoidSpecterSummonDirector : MonoBehaviour
    {
        private const float MaxBoltFlightSeconds = 1.2f;
        private const float GroundSmoothRate = 18.0f;
        private const float GroundSnapThresholdMeters = 4.0f;

        private static readonly Color VoidPrimaryViolet = new Color(0.68f, 0.24f, 1.0f, 1.0f);
        private static readonly Color VoidSecondaryCyan = new Color(0.28f, 0.94f, 0.96f, 1.0f);
        private static readonly Color VoidSecondaryEmerald = new Color(0.35f, 0.98f, 0.55f, 1.0f);
        private static readonly Color VoidOverchargeViolet = new Color(0.86f, 0.34f, 1.0f, 1.0f);
        private static readonly Color VoidOverchargeEmerald = new Color(0.32f, 1.0f, 0.64f, 1.0f);

        private sealed class SpecterRuntime
        {
            public int Id;
            public Vector3 Pos;
            public float GroundY;
            public Vector3 LookTarget;
            public bool HasTargetId;
            public int LastTargetId;
            public ClonePathWorldEffectsController.VoidSpecterVisualHandle Visual;
            public bool IsAscended;
        }

        private sealed class InFlightBolt
        {
            public int SpecterId;
            public int TargetId;
            public VoidSpecterTargetProxy TargetProxy;
            public Vector3 SpecterPos;
            public Vector3 CurrentPos;
            public Vector3 LastKnownTargetAimPos;
            public float TargetFeetY;
            public float AimHeightOffset;
            public float BoltPowerMult;
            public int ShotNumber;
            public bool IsOvercharge;
            public float ElapsedSeconds;
            public GameObject Vfx;
        }

        private static readonly Dictionary<int, VoidSpecterSummonDirector> _sceneDirectors =
            new Dictionary<int, VoidSpecterSummonDirector>(8);

        private readonly VoidSpecterRosterSim _roster = new VoidSpecterRosterSim();
        private readonly List<SpecterRuntime> _specters =
            new List<SpecterRuntime>(VoidSpecterSummonRules.MaxSimultaneousSpecters + 1);
        private readonly List<InFlightBolt> _bolts = new List<InFlightBolt>(16);

        private readonly List<VoidSpecterTargetProxy> _proxyBuffer = new List<VoidSpecterTargetProxy>(32);
        private readonly List<VoidSpecterTargetCandidate> _candidateBuffer = new List<VoidSpecterTargetCandidate>(32);
        private readonly Dictionary<int, VoidSpecterTargetProxy> _proxyById = new Dictionary<int, VoidSpecterTargetProxy>(32);
        private readonly List<VoidSpecterFireCommand> _fireCommands = new List<VoidSpecterFireCommand>(8);
        private readonly List<int> _expiredIds = new List<int>(4);
        private readonly Dictionary<int, Vector3> _prevPositions = new Dictionary<int, Vector3>(4);

        private int _registeredSceneHandle;
        private float _elapsedSeconds;
        private int _lastReportedActiveCount;

        public int ActiveCount => _roster.Count;
        public float MaxRemainingSeconds => _roster.MaxRemainingSeconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnDomainReload()
        {
            _sceneDirectors.Clear();
        }

        public static VoidSpecterSummonDirector EnsureForScene(Scene scene)
        {
            Scene targetScene = scene.IsValid() ? scene : SceneManager.GetActiveScene();
            int sceneHandle = targetScene.IsValid() ? Unity67IdCompat.LegacyHandle(targetScene.handle) : 0;

            if (sceneHandle != 0 && _sceneDirectors.TryGetValue(sceneHandle, out var existing))
            {
                if (existing != null && existing.gameObject != null)
                    return existing;
                _sceneDirectors.Remove(sceneHandle);
            }

            var go = new GameObject("VoidSpecterSummonDirector");
            if (targetScene.IsValid() && targetScene.isLoaded && go.scene != targetScene)
                SceneManager.MoveGameObjectToScene(go, targetScene);

            var director = go.AddComponent<VoidSpecterSummonDirector>();
            int resolvedHandle = sceneHandle != 0 ? sceneHandle : Unity67IdCompat.LegacyHandle(go.scene.handle);
            director.BindToSceneHandle(resolvedHandle);
            return director;
        }

        private void Awake()
        {
            if (_registeredSceneHandle == 0 && gameObject.scene.IsValid())
                BindToSceneHandle(Unity67IdCompat.LegacyHandle(gameObject.scene.handle));
        }

        private void BindToSceneHandle(int sceneHandle)
        {
            if (sceneHandle == 0) return;
            _registeredSceneHandle = sceneHandle;
            _sceneDirectors[sceneHandle] = this;
        }

        private void OnDisable()
        {
            ClearAll(false);
        }

        private void OnDestroy()
        {
            ClearAll(false);
            if (_registeredSceneHandle != 0
                && _sceneDirectors.TryGetValue(_registeredSceneHandle, out var current)
                && current == this)
            {
                _sceneDirectors.Remove(_registeredSceneHandle);
            }
            if (gameObject.scene.IsValid())
            {
                int ownHandle = Unity67IdCompat.LegacyHandle(gameObject.scene.handle);
                if (_sceneDirectors.TryGetValue(ownHandle, out var currentOwn) && currentOwn == this)
                    _sceneDirectors.Remove(ownHandle);
            }
            _registeredSceneHandle = 0;
        }

        public void SpawnSpecter(
            Vector3 spawnPos,
            float durationSeconds,
            float effectivePowerMult,
            bool isAscended,
            VoidSpecterHostAdapter adapter,
            bool triggerPortalChoreography = true,
            bool playSpawnSfx = true)
        {
            Vector3 heroFeet = adapter != null && adapter.GetHeroFeetPos != null
                ? SanitizeVec3(adapter.GetHeroFeetPos())
                : SanitizeVec3(spawnPos);
            Vector3 heroForward = ResolveSafeForward(adapter);

            Vector3 resolvedSpawn = SanitizeVec3(spawnPos);
            if (adapter != null && adapter.HasLineClear != null)
                resolvedSpawn = ClampSpawnWithLineClear(heroFeet, resolvedSpawn, adapter.HasLineClear);

            resolvedSpawn.y = ResolveGroundY(resolvedSpawn, adapter, heroFeet.y);

            float resolvedDuration = VoidSpecterSummonRules.ResolveDurationSeconds(isAscended, durationSeconds);
            float resolvedPower = effectivePowerMult;
            if (float.IsNaN(resolvedPower) || float.IsInfinity(resolvedPower) || resolvedPower <= 0f)
            {
                CombatUnitState heroUnit = adapter != null && adapter.GetHeroUnit != null ? adapter.GetHeroUnit() : null;
                resolvedPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(heroUnit, 1.42f);
            }

            int newId = _roster.Spawn(
                resolvedSpawn.x,
                resolvedSpawn.z,
                resolvedDuration,
                resolvedPower,
                isAscended,
                out int evictedId);

            if (evictedId != 0)
                HandleEvictedSpecter(evictedId, adapter);

            Vector3 initialLookAt = resolvedSpawn + heroForward * 3.0f;
            var visual = ClonePathWorldEffectsController.SpawnVoidSpecterVisual(resolvedSpawn);
            if (visual != null && visual.Root != null)
                visual.Root.transform.rotation = Quaternion.LookRotation(heroForward, Vector3.up);

            _specters.Add(new SpecterRuntime
            {
                Id = newId,
                Pos = resolvedSpawn,
                GroundY = resolvedSpawn.y,
                LookTarget = initialLookAt,
                Visual = visual,
                IsAscended = isAscended
            });

            if (triggerPortalChoreography)
            {
                VoidPathSkillsChoreographyController.Trigger(
                    ClonePathCatalog.VazInvocarEspectro,
                    heroFeet,
                    resolvedSpawn,
                    resolvedSpawn.y,
                    null);
            }

            if (playSpawnSfx)
            {
                SfxEventRouter.TryPlayBestRef(
                    SfxSkillResolver.SummonSpawnRefs(ClonePathCatalog.VazInvocarEspectro),
                    resolvedSpawn);
            }

            SkillWorldVfx.Impact(
                resolvedSpawn + Vector3.up * 0.9f,
                resolvedSpawn.y,
                VoidPrimaryViolet,
                VoidSecondaryEmerald,
                isAscended ? 1.28f : 1.15f,
                1.8f,
                0.88f);

            if (adapter != null && adapter.OnSpecterSpawnedCallback != null)
                adapter.OnSpecterSpawnedCallback.Invoke(resolvedSpawn);

            SyncHudBadge();
        }

        public void Tick(float dt, VoidSpecterHostAdapter adapter)
        {
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
                return;

            if (adapter != null && adapter.IsPausedOrDead != null && adapter.IsPausedOrDead())
                return;

            if (_roster.Count == 0 && _bolts.Count == 0)
            {
                if (_lastReportedActiveCount > 0)
                    SyncHudBadge();
                return;
            }

            _elapsedSeconds += dt;

            TickBolts(dt, adapter);

            if (_roster.Count > 0)
            {
                Vector3 heroFeet = adapter != null && adapter.GetHeroFeetPos != null
                    ? SanitizeVec3(adapter.GetHeroFeetPos())
                    : Vector3.zero;
                Vector3 heroForward = ResolveSafeForward(adapter);

                CollectTargetCandidates(heroFeet, adapter);

                _prevPositions.Clear();
                for (int i = 0; i < _specters.Count; i++)
                {
                    var sp = _specters[i];
                    _prevPositions[sp.Id] = sp.Pos;
                }

                _roster.Step(
                    dt,
                    heroFeet.x,
                    heroFeet.z,
                    _elapsedSeconds,
                    _candidateBuffer,
                    _fireCommands,
                    _expiredIds);

                for (int i = 0; i < _expiredIds.Count; i++)
                    HandleExpiredSpecter(_expiredIds[i], adapter);

                for (int i = 0; i < _roster.ActiveSpecters.Count; i++)
                {
                    var sim = _roster.ActiveSpecters[i];
                    var sp = FindSpecterRuntime(sim.Id);
                    if (sp == null) continue;

                    Vector3 prevPos = _prevPositions.TryGetValue(sp.Id, out var storedPrev) ? storedPrev : sp.Pos;
                    Vector3 desiredXz = new Vector3(sim.PosX, sp.GroundY, sim.PosZ);

                    if (adapter != null && adapter.HasLineClear != null)
                    {
                        Vector3 clamped = ClampStepWithLineClear(prevPos, desiredXz, adapter.HasLineClear);
                        float dx = clamped.x - sim.PosX;
                        float dz = clamped.z - sim.PosZ;
                        if (dx * dx + dz * dz > 1e-6f)
                            _roster.TrySetPosition(sp.Id, clamped.x, clamped.z);
                        desiredXz = clamped;
                    }

                    float sampledY = ResolveGroundY(desiredXz, adapter, sp.GroundY);
                    if (Mathf.Abs(sampledY - sp.GroundY) > GroundSnapThresholdMeters)
                        sp.GroundY = sampledY;
                    else
                        sp.GroundY = Mathf.Lerp(sp.GroundY, sampledY, Mathf.Clamp01(dt * GroundSmoothRate));

                    desiredXz.y = sp.GroundY;
                    sp.Pos = desiredXz;

                    Vector3 lookAt;
                    if (sim.HasTarget)
                    {
                        lookAt = new Vector3(sim.LastTargetX, sp.GroundY, sim.LastTargetZ);
                        bool resolvedById = false;
                        if (sp.HasTargetId)
                        {
                            if (_proxyById.TryGetValue(sp.LastTargetId, out var lockedProxy))
                            {
                                float ldx = lockedProxy.Position.x - sim.LastTargetX;
                                float ldz = lockedProxy.Position.z - sim.LastTargetZ;
                                if (ldx * ldx + ldz * ldz <= 1.0f)
                                {
                                    lookAt = lockedProxy.Position;
                                    resolvedById = true;
                                }
                            }
                            else if (adapter != null && adapter.ResolveLiveTargetPos != null)
                            {
                                Vector3? liveTarget = adapter.ResolveLiveTargetPos(sp.LastTargetId);
                                if (liveTarget.HasValue && IsFiniteVec3(liveTarget.Value))
                                {
                                    float ldx = liveTarget.Value.x - sim.LastTargetX;
                                    float ldz = liveTarget.Value.z - sim.LastTargetZ;
                                    if (ldx * ldx + ldz * ldz <= 1.0f)
                                    {
                                        lookAt = liveTarget.Value;
                                        resolvedById = true;
                                    }
                                }
                                else
                                {
                                    sp.HasTargetId = false;
                                }
                            }
                        }

                        if (!resolvedById && _proxyBuffer.Count > 0)
                        {
                            int bestIdx = -1;
                            float bestDistSq = float.MaxValue;
                            for (int pIdx = 0; pIdx < _proxyBuffer.Count; pIdx++)
                            {
                                var candidateProxy = _proxyBuffer[pIdx];
                                float ddx = candidateProxy.Position.x - sim.LastTargetX;
                                float ddz = candidateProxy.Position.z - sim.LastTargetZ;
                                float dSq = ddx * ddx + ddz * ddz;
                                if (dSq < bestDistSq)
                                {
                                    bestDistSq = dSq;
                                    bestIdx = pIdx;
                                }
                            }
                            if (bestIdx >= 0)
                            {
                                var matched = _proxyBuffer[bestIdx];
                                sp.LastTargetId = matched.Id;
                                sp.HasTargetId = true;
                                lookAt = matched.Position;
                            }
                        }
                    }
                    else
                    {
                        sp.HasTargetId = false;
                        float distToHero = Vector2.Distance(new Vector2(sp.Pos.x, sp.Pos.z), new Vector2(heroFeet.x, heroFeet.z));
                        lookAt = distToHero > VoidSpecterSummonRules.FollowOrbitRadiusMeters + 1.5f
                            ? heroFeet
                            : heroFeet + heroForward * 3.0f;
                    }

                    sp.LookTarget = lookAt;
                    sp.Visual?.Update(sp.Pos, lookAt, dt);
                }

                for (int i = 0; i < _fireCommands.Count; i++)
                {
                    var cmd = _fireCommands[i];
                    var spFire = FindSpecterRuntime(cmd.SpecterId);
                    if (spFire != null)
                    {
                        spFire.LastTargetId = cmd.TargetId;
                        spFire.HasTargetId = true;
                    }
                    LaunchSpecterBolt(cmd, heroFeet, heroForward, adapter);
                }
            }

            SyncHudBadge();
        }

        public void ClearAll(bool playDismissVfx = false)
        {
            if (playDismissVfx)
            {
                for (int i = 0; i < _specters.Count; i++)
                    VoidPathSkillsChoreographyController.PlaySpecterDismiss(_specters[i].Pos);
            }

            for (int i = 0; i < _specters.Count; i++)
                _specters[i].Visual?.Destroy();
            _specters.Clear();

            for (int i = 0; i < _bolts.Count; i++)
            {
                if (_bolts[i].Vfx != null)
                    SkillWorldVfx.EndProjectile(_bolts[i].Vfx);
            }
            _bolts.Clear();

            _roster.Clear();
            _proxyBuffer.Clear();
            _candidateBuffer.Clear();
            _proxyById.Clear();
            _fireCommands.Clear();
            _expiredIds.Clear();
            _prevPositions.Clear();

            _lastReportedActiveCount = 0;
            CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(0, 0f);
        }

        private void CollectTargetCandidates(Vector3 heroFeet, VoidSpecterHostAdapter adapter)
        {
            _proxyBuffer.Clear();
            _candidateBuffer.Clear();
            _proxyById.Clear();

            if (adapter == null || adapter.CollectTargets == null)
                return;

            adapter.CollectTargets(_proxyBuffer);

            for (int i = 0; i < _proxyBuffer.Count; i++)
            {
                var proxy = _proxyBuffer[i];
                if (!IsFiniteVec3(proxy.Position))
                    continue;

                if (adapter.HasLineClear != null && !HasAnyLineClearToTarget(heroFeet, proxy, adapter.HasLineClear))
                    continue;

                if (!_proxyById.ContainsKey(proxy.Id))
                    _proxyById[proxy.Id] = proxy;

                _candidateBuffer.Add(new VoidSpecterTargetCandidate(
                    proxy.Id,
                    proxy.Position.x,
                    proxy.Position.z,
                    proxy.BodyRadius,
                    proxy.IsBoss));
            }
        }

        private bool HasAnyLineClearToTarget(
            Vector3 heroFeet,
            in VoidSpecterTargetProxy proxy,
            Func<Vector3, Vector3, bool> hasLineClear)
        {
            if (CheckTargetLineClearFrom(heroFeet, proxy, hasLineClear))
                return true;

            for (int i = 0; i < _specters.Count; i++)
            {
                if (CheckTargetLineClearFrom(_specters[i].Pos, proxy, hasLineClear))
                    return true;
            }

            return false;
        }

        private static bool CheckTargetLineClearFrom(
            Vector3 origin,
            in VoidSpecterTargetProxy proxy,
            Func<Vector3, Vector3, bool> hasLineClear)
        {
            if (hasLineClear(origin, proxy.Position))
                return true;

            if (proxy.BodyRadius > 0.25f)
            {
                Vector3 toTarget = proxy.Position - origin;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;
                if (dist > 0.2f)
                {
                    float trim = Mathf.Min(dist * 0.45f, Mathf.Max(0f, proxy.BodyRadius - 0.15f));
                    if (trim > 0.05f)
                    {
                        Vector3 edgePos = proxy.Position - (toTarget / dist) * trim;
                        if (hasLineClear(origin, edgePos))
                            return true;
                    }
                }
            }

            return false;
        }

        private void LaunchSpecterBolt(
            in VoidSpecterFireCommand cmd,
            Vector3 heroFeet,
            Vector3 heroForward,
            VoidSpecterHostAdapter adapter)
        {
            var sp = FindSpecterRuntime(cmd.SpecterId);

            VoidSpecterTargetProxy targetProxy;
            if (!_proxyById.TryGetValue(cmd.TargetId, out targetProxy))
            {
                float fallbackGround = sp != null ? sp.GroundY : heroFeet.y;
                targetProxy = new VoidSpecterTargetProxy
                {
                    Id = cmd.TargetId,
                    Payload = null,
                    Position = new Vector3(cmd.TargetX, fallbackGround, cmd.TargetZ),
                    BodyRadius = 0.5f,
                    IsBoss = false
                };
            }

            Vector3 targetFeetPos = SanitizeVec3(targetProxy.Position);
            if (adapter != null && adapter.ResolveLiveTargetPos != null)
            {
                Vector3? livePos = adapter.ResolveLiveTargetPos(cmd.TargetId);
                if (livePos.HasValue && IsFiniteVec3(livePos.Value))
                {
                    targetFeetPos = livePos.Value;
                    targetProxy.Position = targetFeetPos;
                }
            }

            float aimHeightOffset = targetProxy.IsBoss ? 1.35f : 0.95f;
            Vector3 targetAimPos = targetFeetPos + Vector3.up * aimHeightOffset;

            if (sp != null && sp.Visual != null)
            {
                sp.LookTarget = targetFeetPos;
                sp.Visual.TriggerPowerCast(targetAimPos);
            }

            Vector3 fromPos = sp != null
                ? sp.Pos
                : new Vector3(cmd.OriginX, heroFeet.y, cmd.OriginZ);

            SfxEventRouter.TryPlayBestRef(
                SfxSkillResolver.SummonBoltCastRefs(),
                fromPos,
                0.88f);

            Vector3 origin = (sp != null && sp.Visual != null && sp.Visual.Root != null)
                ? sp.Visual.GetCastOriginWorldPos()
                : (fromPos + Vector3.up * 1.41f);

            Vector3 dir = targetAimPos - origin;
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = (sp != null && sp.Visual != null && sp.Visual.Root != null)
                    ? sp.Visual.Root.transform.forward
                    : heroForward;
            }
            else
            {
                dir.Normalize();
            }

            Color primaryCol = cmd.IsOvercharge ? VoidOverchargeViolet : VoidPrimaryViolet;
            Color secondaryCol = cmd.IsOvercharge ? VoidOverchargeEmerald : VoidSecondaryCyan;
            float boltScale = cmd.IsOvercharge ? 1.25f : 0.96f;
            GameObject vfx = SkillWorldVfx.SpawnProjectile(origin, dir, primaryCol, secondaryCol, boltScale);

            _bolts.Add(new InFlightBolt
            {
                SpecterId = cmd.SpecterId,
                TargetId = cmd.TargetId,
                TargetProxy = targetProxy,
                SpecterPos = fromPos,
                CurrentPos = origin,
                LastKnownTargetAimPos = targetAimPos,
                TargetFeetY = targetFeetPos.y,
                AimHeightOffset = aimHeightOffset,
                BoltPowerMult = cmd.BoltPowerMultiplier,
                ShotNumber = cmd.ShotNumber,
                IsOvercharge = cmd.IsOvercharge,
                ElapsedSeconds = 0f,
                Vfx = vfx
            });
        }

        private void TickBolts(float dt, VoidSpecterHostAdapter adapter)
        {
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                if (_bolts.Count == 0)
                    break;
                if (i >= _bolts.Count)
                    continue;

                var bolt = _bolts[i];
                bolt.ElapsedSeconds += dt;

                bool targetResolvedLive = true;
                if (adapter != null && adapter.ResolveLiveTargetPos != null)
                {
                    Vector3? livePos = adapter.ResolveLiveTargetPos(bolt.TargetId);
                    if (livePos.HasValue && IsFiniteVec3(livePos.Value))
                    {
                        Vector3 liveFeet = livePos.Value;
                        bolt.TargetFeetY = liveFeet.y;
                        bolt.TargetProxy.Position = liveFeet;
                        bolt.LastKnownTargetAimPos = liveFeet + Vector3.up * bolt.AimHeightOffset;
                    }
                    else
                    {
                        targetResolvedLive = false;
                    }
                }

                Vector3 targetAim = bolt.LastKnownTargetAimPos;
                Vector3 toTarget = targetAim - bolt.CurrentPos;
                float dist = toTarget.magnitude;
                float step = VoidSpecterSummonRules.BoltProjectileSpeedMetersPerSecond * dt;
                Vector3 moveDir = dist > 0.0001f ? (toTarget / dist) : Vector3.forward;

                if (dist > 0.0001f)
                    bolt.CurrentPos += moveDir * Mathf.Min(dist, step);

                if (bolt.Vfx != null)
                    SkillWorldVfx.MoveProjectile(bolt.Vfx, bolt.CurrentPos, moveDir);

                float hitRadius = Mathf.Max(0.45f, bolt.TargetProxy.BodyRadius * 0.75f);
                float remainingDist = (targetAim - bolt.CurrentPos).magnitude;
                bool reachedSpot = remainingDist <= hitRadius;
                bool arrived = reachedSpot || bolt.ElapsedSeconds >= MaxBoltFlightSeconds;
                if (!arrived)
                    continue;

                if (bolt.Vfx != null)
                    SkillWorldVfx.EndProjectile(bolt.Vfx);

                _bolts.RemoveAt(i);

                bool hitLive = reachedSpot && targetResolvedLive;
                bool allowOverchargeSplashAtLastSpot = bolt.IsOvercharge && reachedSpot && !targetResolvedLive;
                if (!hitLive && !allowOverchargeSplashAtLastSpot)
                    continue;

                Vector3 arrivalAimPos = reachedSpot ? targetAim : bolt.CurrentPos;
                float impactGroundY = ResolveGroundY(arrivalAimPos, adapter, bolt.TargetFeetY);
                Vector3 impactFeetPos = new Vector3(arrivalAimPos.x, impactGroundY, arrivalAimPos.z);

                if (hitLive)
                    VoidPathSkillsChoreographyController.PlaySpecterStrike(impactFeetPos);

                if (bolt.IsOvercharge)
                {
                    SkillWorldVfx.Impact(
                        impactFeetPos + Vector3.up * 0.95f,
                        impactGroundY,
                        VoidOverchargeViolet,
                        VoidOverchargeEmerald,
                        1.32f,
                        VoidSpecterSummonRules.BoltSplashRadiusMeters,
                        1.18f);
                }
                else
                {
                    SkillWorldVfx.Impact(
                        impactFeetPos + Vector3.up * 0.9f,
                        impactGroundY,
                        VoidPrimaryViolet,
                        VoidSecondaryEmerald,
                        0.98f,
                        1.35f,
                        0.85f);
                }

                SfxEventRouter.TryPlayBestRef(
                    SfxSkillResolver.SummonBoltImpactRefs(bolt.IsOvercharge),
                    impactFeetPos,
                    0.92f);

                if (adapter != null && adapter.OnBoltImpact != null)
                {
                    adapter.OnBoltImpact.Invoke(
                        bolt.TargetProxy,
                        bolt.BoltPowerMult,
                        bolt.IsOvercharge,
                        bolt.ShotNumber,
                        bolt.SpecterPos,
                        impactFeetPos);
                }
            }
        }

        private void HandleEvictedSpecter(int evictedId, VoidSpecterHostAdapter adapter)
        {
            CleanupBoltsForSpecter(evictedId);
            int idx = FindSpecterIndex(evictedId);
            if (idx < 0) return;

            var old = _specters[idx];
            Vector3 oldPos = old.Pos;
            VoidPathSkillsChoreographyController.PlaySpecterDismiss(oldPos);
            old.Visual?.Destroy();
            _specters.RemoveAt(idx);

            if (adapter != null && adapter.OnSpecterDismissedCallback != null)
                adapter.OnSpecterDismissedCallback.Invoke(oldPos);
        }

        private void HandleExpiredSpecter(int expiredId, VoidSpecterHostAdapter adapter)
        {
            int idx = FindSpecterIndex(expiredId);
            if (idx < 0) return;

            var sp = _specters[idx];
            Vector3 pos = sp.Pos;
            VoidPathSkillsChoreographyController.PlaySpecterDismiss(pos);
            SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonDismissRefs(), pos, 0.8f);
            sp.Visual?.Destroy();
            _specters.RemoveAt(idx);

            if (adapter != null && adapter.OnSpecterDismissedCallback != null)
                adapter.OnSpecterDismissedCallback.Invoke(pos);
        }

        private void CleanupBoltsForSpecter(int specterId)
        {
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                if (_bolts[i].SpecterId != specterId) continue;
                if (_bolts[i].Vfx != null)
                    SkillWorldVfx.EndProjectile(_bolts[i].Vfx);
                _bolts.RemoveAt(i);
            }
        }

        private void SyncHudBadge()
        {
            int count = _roster.Count;
            if (count > 0 || _lastReportedActiveCount > 0)
            {
                _lastReportedActiveCount = count;
                CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(count, _roster.MaxRemainingSeconds);
            }
        }

        private int FindSpecterIndex(int id)
        {
            for (int i = 0; i < _specters.Count; i++)
            {
                if (_specters[i].Id == id)
                    return i;
            }
            return -1;
        }

        private SpecterRuntime FindSpecterRuntime(int id)
        {
            int idx = FindSpecterIndex(id);
            return idx >= 0 ? _specters[idx] : null;
        }

        private static Vector3 ClampSpawnWithLineClear(
            Vector3 heroFeet,
            Vector3 desiredSpawn,
            Func<Vector3, Vector3, bool> hasLineClear)
        {
            if (hasLineClear(heroFeet, desiredSpawn))
                return desiredSpawn;

            float lo = 0f;
            float hi = 1f;
            for (int i = 0; i < 5; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 probe = Vector3.Lerp(heroFeet, desiredSpawn, mid);
                if (hasLineClear(heroFeet, probe))
                    lo = mid;
                else
                    hi = mid;
            }

            float safeT = Mathf.Max(0f, lo - 0.08f);
            return safeT > 0.02f ? Vector3.Lerp(heroFeet, desiredSpawn, safeT) : heroFeet;
        }

        private static Vector3 ClampStepWithLineClear(
            Vector3 from,
            Vector3 to,
            Func<Vector3, Vector3, bool> hasLineClear)
        {
            float dx = to.x - from.x;
            float dz = to.z - from.z;
            if (dx * dx + dz * dz <= 1e-6f)
                return to;

            if (hasLineClear(from, to))
                return to;

            Vector3 slideX = new Vector3(to.x, from.y, from.z);
            if (Mathf.Abs(dx) > 0.005f && hasLineClear(from, slideX))
                return slideX;

            Vector3 slideZ = new Vector3(from.x, from.y, to.z);
            if (Mathf.Abs(dz) > 0.005f && hasLineClear(from, slideZ))
                return slideZ;

            float lo = 0f;
            float hi = 1f;
            for (int i = 0; i < 4; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 probe = Vector3.Lerp(from, to, mid);
                if (hasLineClear(from, probe))
                    lo = mid;
                else
                    hi = mid;
            }

            return lo > 0.02f ? Vector3.Lerp(from, to, lo) : from;
        }

        private static float ResolveGroundY(Vector3 pos, VoidSpecterHostAdapter adapter, float fallbackY)
        {
            if (adapter != null && adapter.SampleGroundY != null)
            {
                float sampled = adapter.SampleGroundY(pos);
                if (!float.IsNaN(sampled) && !float.IsInfinity(sampled))
                    return sampled;
            }
            return (!float.IsNaN(fallbackY) && !float.IsInfinity(fallbackY)) ? fallbackY : 0f;
        }

        private static Vector3 ResolveSafeForward(VoidSpecterHostAdapter adapter)
        {
            Vector3 fwd = adapter != null && adapter.GetHeroForward != null
                ? SanitizeVec3(adapter.GetHeroForward())
                : Vector3.forward;
            fwd.y = 0f;
            return fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
        }

        private static Vector3 SanitizeVec3(Vector3 v)
        {
            return new Vector3(
                (float.IsNaN(v.x) || float.IsInfinity(v.x)) ? 0f : v.x,
                (float.IsNaN(v.y) || float.IsInfinity(v.y)) ? 0f : v.y,
                (float.IsNaN(v.z) || float.IsInfinity(v.z)) ? 0f : v.z);
        }

        private static bool IsFiniteVec3(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }
    }
}
