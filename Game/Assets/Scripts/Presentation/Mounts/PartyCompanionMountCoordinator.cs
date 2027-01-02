using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Presentation.Party;
using UnityEngine;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Coordinates per-companion mount rigs for active party members so companions
    /// mount/dismount alongside the hero using their own assigned mounts and fly
    /// in a smoothed V-formation behind the leader.
    /// </summary>
    [DefaultExecutionOrder(58)]
    public sealed class PartyCompanionMountCoordinator : MonoBehaviour
    {
        private const int MaxCompanions = 4;
        private const float FallbackScanIntervalSeconds = 0.5f;
        private const string RuntimePartnerPrefix = "Runtime_Partner_";
        private const float FlightHorizontalLerpRate = 7f;
        private const float FlightVerticalLerpRate = 6f;
        private const float FlightYawLerpRate = 7f;
        private const float MaxDeltaTime = 0.05f;

        private struct DiscoveredCompanion
        {
            public Transform Actor;
            public CombatUnitState Unit;
        }

        private HeroMountRigController _rig;
        private readonly List<DiscoveredCompanion> _discovered = new List<DiscoveredCompanion>(MaxCompanions);
        private readonly List<Transform> _cachedFallbackActors = new List<Transform>(MaxCompanions);
        private readonly List<Transform> _fallbackCandidates = new List<Transform>(MaxCompanions);
        private readonly List<CompanionMountRigController> _trackedRigs = new List<CompanionMountRigController>(MaxCompanions);
        private readonly List<CompanionMountRigController> _activeRigsThisTick = new List<CompanionMountRigController>(MaxCompanions);
        private readonly HashSet<Transform> _seenActors = new HashSet<Transform>();
        private bool _hasFallbackScan;
        private float _nextFallbackScanTime;

        private void Awake()
        {
            _rig = GetComponent<HeroMountRigController>();
        }

        private void LateUpdate()
        {
            SyncInternal(applyFlightFollow: true);
        }

        private void OnDisable()
        {
            DismountAllTrackedRigs();
        }

        private void OnDestroy()
        {
            DismountAllTrackedRigs();
        }

        public void SyncNow()
        {
            SyncInternal(applyFlightFollow: false);
        }

        private void SyncInternal(bool applyFlightFollow)
        {
            if (_rig == null)
                _rig = GetComponent<HeroMountRigController>();

            GameSession session = _rig != null ? _rig.Session : null;
            DiscoverCompanions(session);

            _activeRigsThisTick.Clear();

            bool heroMounted = _rig != null && _rig.IsMounted;
            MountTravelMode activeMode = heroMounted ? _rig.ActiveMode : MountTravelMode.GroundHover;
            bool isFlight = heroMounted && activeMode == MountTravelMode.Flight;
            float dt = applyFlightFollow ? Mathf.Clamp(Time.unscaledDeltaTime, 0f, MaxDeltaTime) : 0f;
            Vector3 leaderPos = transform.position;
            float leaderYaw = transform.eulerAngles.y;

            for (int companionIdx = 0; companionIdx < _discovered.Count; companionIdx++)
            {
                DiscoveredCompanion entry = _discovered[companionIdx];
                Transform actor = entry.Actor;
                if (actor == null)
                    continue;

                CombatUnitState unit = entry.Unit;
                int squadIndex = companionIdx + 1;
                string mountId = PartyMountAssignmentRules.ResolveMountIdForUnit(
                    session != null ? session.Inventory : null,
                    unit != null ? unit.UnitId : null,
                    squadIndex,
                    session != null ? session.EquippedMountId : null);

                CompanionMountRigController compRig = actor.GetComponent<CompanionMountRigController>();
                if (compRig == null)
                    compRig = actor.gameObject.AddComponent<CompanionMountRigController>();

                _activeRigsThisTick.Add(compRig);
                if (!_trackedRigs.Contains(compRig))
                    _trackedRigs.Add(compRig);

                if (heroMounted)
                {
                    PartyMountAssignmentRules.ComputeCompanionFormationOffset(
                        companionIdx,
                        leaderYaw,
                        isFlight,
                        out float offX,
                        out float offZ,
                        out float altDelta);

                    if (isFlight && dt > 0f)
                    {
                        float horizLerp = 1f - Mathf.Exp(-FlightHorizontalLerpRate * dt);
                        float vertLerp = 1f - Mathf.Exp(-FlightVerticalLerpRate * dt);
                        float yawLerp = 1f - Mathf.Exp(-FlightYawLerpRate * dt);

                        Vector3 actorPos = actor.position;
                        float targetX = leaderPos.x + offX;
                        float targetZ = leaderPos.z + offZ;
                        actor.position = new Vector3(
                            Mathf.Lerp(actorPos.x, targetX, horizLerp),
                            Mathf.Lerp(actorPos.y, leaderPos.y, vertLerp),
                            Mathf.Lerp(actorPos.z, targetZ, horizLerp));

                        Vector3 euler = actor.eulerAngles;
                        float newYaw = Mathf.LerpAngle(euler.y, leaderYaw, yawLerp);
                        actor.rotation = Quaternion.Euler(euler.x, newYaw, euler.z);
                    }

                    compRig.SyncState(true, activeMode, mountId, altDelta);
                }
                else
                {
                    compRig.SyncState(false, MountTravelMode.GroundHover, mountId, 0f);
                }
            }

            for (int i = _trackedRigs.Count - 1; i >= 0; i--)
            {
                CompanionMountRigController tracked = _trackedRigs[i];
                if (tracked == null)
                {
                    _trackedRigs.RemoveAt(i);
                    continue;
                }

                if (!_activeRigsThisTick.Contains(tracked))
                {
                    tracked.ForceDismountImmediate();
                    _trackedRigs.RemoveAt(i);
                }
            }
        }

        private void DiscoverCompanions(GameSession session)
        {
            _discovered.Clear();
            _seenActors.Clear();

            PartyCompanionDirector director = PartyCompanionDirector.Active;
            KharDunSceneRuntimeController scene = director != null ? director.Scene : null;
            if (scene != null)
            {
                TryAddKharDunActor(scene, scene.PartnerTransform, session);
                TryAddKharDunActor(scene, scene.ExtraAllyTransform, session);
                return;
            }

            float now = Time.unscaledTime;
            if (!_hasFallbackScan || now >= _nextFallbackScanTime)
            {
                _hasFallbackScan = true;
                _nextFallbackScanTime = now + FallbackScanIntervalSeconds;
                RefreshFallbackActorsCache();
            }

            bool hasSquad = session != null && session.PlayerSquad != null;
            int pairIndex = 0;
            for (int i = 0; i < _cachedFallbackActors.Count && _discovered.Count < MaxCompanions; i++)
            {
                Transform actor = _cachedFallbackActors[i];
                if (actor == null || actor == transform || !actor.gameObject.activeInHierarchy)
                    continue;
                if (!_seenActors.Add(actor))
                    continue;

                CombatUnitState unit = null;
                if (hasSquad)
                {
                    int squadSlot = 1 + pairIndex;
                    if (squadSlot >= session.PlayerSquad.Count)
                        break;

                    unit = session.PlayerSquad[squadSlot];
                    pairIndex++;
                    if (unit == null || !IsUnitActiveInSquad(session, unit))
                        continue;
                }

                _discovered.Add(new DiscoveredCompanion { Actor = actor, Unit = unit });
            }
        }

        private void TryAddKharDunActor(KharDunSceneRuntimeController scene, Transform actor, GameSession session)
        {
            if (_discovered.Count >= MaxCompanions)
                return;
            if (actor == null || actor == transform || !actor.gameObject.activeInHierarchy)
                return;
            if (!_seenActors.Add(actor))
                return;

            CombatUnitState unit = scene.GetActiveUnitForActor(actor);
            if (session != null && session.PlayerSquad != null && !IsUnitActiveInSquad(session, unit))
                return;

            _discovered.Add(new DiscoveredCompanion { Actor = actor, Unit = unit });
        }

        private void RefreshFallbackActorsCache()
        {
            _cachedFallbackActors.Clear();
            _fallbackCandidates.Clear();
            _seenActors.Clear();

            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform candidate = allTransforms[i];
                if (candidate == null || candidate == transform || !candidate.gameObject.activeInHierarchy)
                    continue;
                if (GetPartnerNamePriority(candidate.name) == int.MaxValue)
                    continue;
                if (!_seenActors.Add(candidate))
                    continue;

                _fallbackCandidates.Add(candidate);
            }

            // Insertion sort by known-name priority then ordinal name for deterministic squad pairing.
            for (int i = 1; i < _fallbackCandidates.Count; i++)
            {
                Transform current = _fallbackCandidates[i];
                int currentPrio = GetPartnerNamePriority(current.name);
                string currentName = current.name;
                int j = i - 1;
                while (j >= 0)
                {
                    Transform prev = _fallbackCandidates[j];
                    int prevPrio = GetPartnerNamePriority(prev.name);
                    int cmp = prevPrio.CompareTo(currentPrio);
                    if (cmp == 0)
                        cmp = string.Compare(prev.name, currentName, StringComparison.Ordinal);
                    if (cmp <= 0)
                        break;

                    _fallbackCandidates[j + 1] = prev;
                    j--;
                }

                _fallbackCandidates[j + 1] = current;
            }

            int count = Mathf.Min(MaxCompanions, _fallbackCandidates.Count);
            for (int i = 0; i < count; i++)
                _cachedFallbackActors.Add(_fallbackCandidates[i]);

            _fallbackCandidates.Clear();
            _seenActors.Clear();
        }

        private static int GetPartnerNamePriority(string actorName)
        {
            if (string.IsNullOrEmpty(actorName))
                return int.MaxValue;

            string[] known = CompanionEscortService.KnownPartnerActorNames;
            if (known != null)
            {
                for (int i = 0; i < known.Length; i++)
                {
                    if (string.Equals(actorName, known[i], StringComparison.Ordinal))
                        return i;
                }
            }

            int baseOffset = known != null ? known.Length : 0;
            if (string.Equals(actorName, HeroRuntimeSpawnAndLocomotion.RuntimeProtagonistPartnerName, StringComparison.Ordinal))
                return baseOffset;
            if (string.Equals(actorName, HeroRuntimeSpawnAndLocomotion.RuntimeAvatarPartnerName, StringComparison.Ordinal))
                return baseOffset + 1;
            if (actorName.StartsWith(RuntimePartnerPrefix, StringComparison.Ordinal))
                return baseOffset + 2;

            return int.MaxValue;
        }

        private static bool IsUnitActiveInSquad(GameSession session, CombatUnitState unit)
        {
            if (unit == null)
                return false;

            List<CombatUnitState> squad = session != null ? session.PlayerSquad : null;
            if (squad == null)
                return true;

            if (!string.IsNullOrWhiteSpace(unit.UnitId) && session.IsUnitActiveInParty(unit.UnitId))
                return true;

            for (int i = 0; i < squad.Count; i++)
            {
                if (ReferenceEquals(squad[i], unit))
                    return true;
            }

            return false;
        }

        private void DismountAllTrackedRigs()
        {
            for (int i = 0; i < _trackedRigs.Count; i++)
            {
                CompanionMountRigController rig = _trackedRigs[i];
                if (rig != null)
                    rig.ForceDismountImmediate();
            }

            _trackedRigs.Clear();
            _activeRigsThisTick.Clear();
        }
    }
}
