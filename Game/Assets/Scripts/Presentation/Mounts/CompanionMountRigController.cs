using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Mounts;
using UnityEngine;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Lightweight, autonomous mount rig controller for party companions.
    /// Renders an individual mount per companion with no hotkeys, no HUD overlay,
    /// no duplicate AudioSource, and no GameSession dependency.
    /// </summary>
    [DefaultExecutionOrder(62)]
    public sealed class CompanionMountRigController : MonoBehaviour
    {
        private const string MountPivotName = "CompanionMountVisualPivot";
        private const string MountModelName = "CompanionMountModelVisual";
        private const string MountSeatName = "MountSeat";
        private const string RiderOffsetPivotName = "CompanionMountRiderPivot";
        private const string HeroMountPivotName = "MountVisualPivot";
        private const string HeroRiderPivotName = "MountRiderOffsetPivot";
        private const string MountAudioName = "MountAudioSource";
        private const string MountLoopAudioName = "MountLoopAudioSource";
        private const string EquippedMeshesRootName = "EquippedMeshesRoot";

        private const float GroundBobAmplitude = 0.08f;
        private const float FlightBobAmplitude = 0.18f;
        private const float GroundBobFrequency = 2.6f;
        private const float FlightBobFrequency = 1.9f;
        private const float BakedCreatureFlightBobAmplitude = 0.030f;
        private const float BakedCreatureFlightBobFrequency = 0.78f;
        private const float BakedCreatureGroundMaxPitchDeg = 3.5f;
        private const float BakedCreatureFlightMaxPitchDeg = 7.5f;
        private const float BakedCreatureGroundMaxRollDeg = 6.0f;
        private const float BakedCreatureFlightMaxRollDeg = 12.0f;
        private const float BakedCreatureYawRateToRollFactor = 0.10f;
        private const float BakedCreatureRollDampingSpeed = 6.0f;
        private const float BakedCreaturePitchDampingSpeed = 5.5f;
        private const float RunAnimSpeedMin = 0.75f;
        private const float RunAnimSpeedMax = 1.35f;
        private const float MaxBoundsLiftClamp = 10f;
        private const float MinActorScaleAxis = 0.01f;
        private const float MaxSaddleBoneDeltaMeters = 0.85f;
        private const float DefaultRiderHipToSocketMeters = 0.06f;
        private const float DefaultRiderThighLengthMeters = 0.39f;
        private const float MaxRiderHipToSocketMeters = 0.30f;
        private const float MinRiderThighLengthMeters = 0.12f;
        private const float MaxRiderThighLengthMeters = 0.90f;
        private const float TeleportIgnoreDistanceSq = 225f;

        private static readonly HashSet<string> MissingModelWarnings =
            new HashSet<string>(StringComparer.Ordinal);

        public bool IsMounted { get; private set; }
        public string ActiveMountId { get; private set; } = string.Empty;
        public MountTravelMode ActiveMode { get; private set; } = MountTravelMode.GroundHover;
        public float CurrentHoverHeightMeters => IsMounted ? _currentHoverHeight : 0f;

        private MountDefinition _activeDefinition;
        private string _loadedMountId = string.Empty;
        private float _altitudeOffsetY;

        private float _currentHoverHeight;
        private float _hoverHeightVelocity;
        private float _flightBlend;
        private float _bobPhase;
        private float _currentRollDeg;
        private float _currentPitchDeg;
        private float _smoothedYawRateDegPerSec;
        private Vector3 _lastWorldPos;
        private float _lastYawDeg;
        private bool _hasMotionSample;
        private float _measuredPlanarSpeed;

        private Transform _mountVisualPivot;
        private GameObject _mountModelInstance;
        private Transform _mountSeat;
        private MountVfxController _vfxController;
        private HeroAnimationController _riderAnim;

        // Rider offset wrapper (Case A: avoids fighting ModularAvatarEquipmentAssembler._visualRoot.localPosition.y).
        private Transform _riderOffsetPivot;
        private Transform _wrappedVisualChild;
        private int _wrappedOriginalSiblingIndex;
        private Quaternion _wrappedOriginalLocalRot = Quaternion.identity;
        private Vector3 _wrappedOriginalLocalScale = Vector3.one;
        private bool _hasWrappedVisual;

        // Fallback rider offset (Case B: Animator sits directly on companion root).
        private Transform _fallbackHipsBone;
        private bool _hasFallbackHipsSavedPose;
        private Vector3 _fallbackSavedHipsLocalPos;
        private Quaternion _fallbackSavedHipsLocalRot = Quaternion.identity;
        private bool _hasAppliedFallbackHipsRot;
        private Quaternion _fallbackLastWrittenRot = Quaternion.identity;
        private Quaternion _fallbackLastAppliedWorldRotDelta = Quaternion.identity;
        private bool _hasFallbackHipsPos;

        // Cached rider Animator / Hips and measured proportions (world meters).
        private Animator _riderAnimator;
        private Transform _riderHipsBone;
        private Animator _cachedRiderAnimator;
        private float _cachedRiderScaleY = 1f;
        private float _riderHipToSocketMeters = DefaultRiderHipToSocketMeters;
        private float _riderThighLengthMeters = DefaultRiderThighLengthMeters;
        private bool _hasRiderProportions;

        // Live saddle bone tracking captured in rest-pose model space.
        private bool _usedFallbackModel;
        private Transform _saddleTrackBone;
        private Vector3 _saddleRestPosInModel;
        private bool _hasSaddleTrackBone;

        // Optional creature rig animation state.
        private Animation _mountLegacyAnim;
        private string _legacyIdleClip = string.Empty;
        private string _legacyMoveClip = string.Empty;
        private string _legacyFlyClip = string.Empty;
        private string _activeLegacyClipName = string.Empty;
        private Animator _mountAnimator;
        private bool _mountAnimHasSpeed;
        private bool _mountAnimHasMoveSpeed;
        private bool _mountAnimHasIsMoving;
        private bool _mountAnimHasIsFlying;
        private bool _mountAnimHasFly;

        public void SyncState(bool mounted, MountTravelMode mode, string mountId, float altitudeOffsetY = 0f)
        {
            float safeOffset = IsFinite(altitudeOffsetY) ? altitudeOffsetY : 0f;
            _altitudeOffsetY = safeOffset;

            if (!mounted)
            {
                if (IsMounted
                    || _mountModelInstance != null
                    || _hasWrappedVisual
                    || _hasFallbackHipsSavedPose
                    || _hasAppliedFallbackHipsRot
                    || _hasFallbackHipsPos)
                {
                    ForceDismountImmediate();
                }
                else
                {
                    ActiveMode = MountTravelMode.GroundHover;
                    ActiveMountId = string.Empty;
                    _activeDefinition = null;
                }

                return;
            }

            MountDefinition def = MountCatalog.GetOrDefault(mountId);
            bool wasMounted = IsMounted;
            MountTravelMode prevMode = ActiveMode;
            bool mountChanged = !string.Equals(_loadedMountId, def.Id, StringComparison.OrdinalIgnoreCase);

            IsMounted = true;
            ActiveMode = mode;
            ActiveMountId = def.Id;
            _activeDefinition = def;

            EnsureSubObjects();
            CacheRiderAnimator();

            if (mountChanged)
            {
                EnsureMountModelLoaded(def, forceReload: false);
            }

            EnsureRiderVisualWrapped();

            if (!wasMounted)
            {
                float initialTarget = Mathf.Max(0f, MountCatalog.ResolveAltitudeMeters(def, mode) + safeOffset);
                _currentHoverHeight = initialTarget;
                _flightBlend = mode == MountTravelMode.Flight ? 1f : 0f;
                _hoverHeightVelocity = 0f;
                _bobPhase = 0f;
                _currentRollDeg = 0f;
                _currentPitchDeg = 0f;
                _smoothedYawRateDegPerSec = 0f;
                _hasMotionSample = false;
                _measuredPlanarSpeed = 0f;
            }

            if (_mountVisualPivot != null && !_mountVisualPivot.gameObject.activeSelf)
            {
                _mountVisualPivot.gameObject.SetActive(true);
            }

            if (!wasMounted || mountChanged || prevMode != mode)
            {
                UpdateMountTransformImmediate();
                SyncRiderAnimationPose(mountedOverride: true, flightOverride: mode == MountTravelMode.Flight);
                ApplyRiderSeatOffset();
                UpdateCreatureAnimation(0f);

                float targetSpeed = Mathf.Max(1f, MountCatalog.ResolveSpeedMetersPerSec(def, mode));
                float speedNorm = Mathf.Clamp01(_measuredPlanarSpeed / targetSpeed);
                _vfxController?.SetState(true, mode, _flightBlend, speedNorm, 0f);
            }
        }

        public void ForceDismountImmediate()
        {
            _vfxController?.SetState(false, MountTravelMode.GroundHover, 0f, 0f, 0f);
            RestoreRiderVisual();
            SyncRiderAnimationPose(mountedOverride: false, flightOverride: false);

            if (_mountVisualPivot != null && _mountVisualPivot.gameObject.activeSelf)
            {
                _mountVisualPivot.gameObject.SetActive(false);
            }

            ClearMountModel();

            IsMounted = false;
            ActiveMode = MountTravelMode.GroundHover;
            ActiveMountId = string.Empty;
            _activeDefinition = null;
            _altitudeOffsetY = 0f;

            _currentHoverHeight = 0f;
            _hoverHeightVelocity = 0f;
            _flightBlend = 0f;
            _bobPhase = 0f;
            _currentRollDeg = 0f;
            _currentPitchDeg = 0f;
            _smoothedYawRateDegPerSec = 0f;
            _hasMotionSample = false;
            _measuredPlanarSpeed = 0f;
        }

        private void Update()
        {
            if (!IsMounted)
            {
                _hasMotionSample = false;
                _measuredPlanarSpeed = 0f;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateMotionAndHover(dt);
            UpdateCreatureAnimation(dt);
        }

        private void LateUpdate()
        {
            if (!IsMounted)
            {
                return;
            }

            // Re-apply rider offset after Animator and HeroAnimationController.LateUpdate run.
            ApplyRiderSeatOffset();
        }

        private void OnDisable()
        {
            _hasMotionSample = false;
            _measuredPlanarSpeed = 0f;
        }

        private void OnDestroy()
        {
            ForceDismountImmediate();

            if (_mountVisualPivot != null)
            {
                DestroyUnityObject(_mountVisualPivot.gameObject);
                _mountVisualPivot = null;
                _vfxController = null;
            }

            if (_riderOffsetPivot != null)
            {
                DestroyUnityObject(_riderOffsetPivot.gameObject);
                _riderOffsetPivot = null;
            }
        }

        private void UpdateMotionAndHover(float dt)
        {
            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(ActiveMountId);
            Vector3 worldPos = transform.position;
            float yawDeg = transform.eulerAngles.y;

            bool isTeleport = false;
            float yawRateDegPerSec = 0f;
            if (_hasMotionSample)
            {
                Vector3 delta = worldPos - _lastWorldPos;
                delta.y = 0f;
                float sqrDist = delta.sqrMagnitude;
                if (sqrDist <= TeleportIgnoreDistanceSq)
                {
                    float instantSpeed = Mathf.Sqrt(sqrDist) / Mathf.Max(dt, 0.0001f);
                    _measuredPlanarSpeed = Mathf.Lerp(_measuredPlanarSpeed, instantSpeed, 1f - Mathf.Exp(-10f * dt));
                    float yawDelta = Mathf.DeltaAngle(_lastYawDeg, yawDeg);
                    yawRateDegPerSec = yawDelta / Mathf.Max(dt, 0.0001f);
                }
                else
                {
                    isTeleport = true;
                    _measuredPlanarSpeed = 0f;
                    _smoothedYawRateDegPerSec = 0f;
                }
            }

            _lastWorldPos = worldPos;
            _lastYawDeg = yawDeg;
            _hasMotionSample = true;

            float targetFlightBlend = ActiveMode == MountTravelMode.Flight ? 1f : 0f;
            float transitionTime = Mathf.Max(0.12f, def.TransitionSeconds);
            _flightBlend = Mathf.MoveTowards(_flightBlend, targetFlightBlend, dt / transitionTime);

            float targetHeight = Mathf.Max(0f, MountCatalog.ResolveAltitudeMeters(def, ActiveMode) + _altitudeOffsetY);
            float smoothTime = Mathf.Max(0.08f, transitionTime * 0.30f);
            _currentHoverHeight = Mathf.SmoothDamp(
                _currentHoverHeight,
                targetHeight,
                ref _hoverHeightVelocity,
                smoothTime,
                Mathf.Infinity,
                dt);

            float targetSpeed = Mathf.Max(1f, MountCatalog.ResolveSpeedMetersPerSec(def, ActiveMode));
            float speedNorm = Mathf.Clamp01(_measuredPlanarSpeed / targetSpeed);

            bool isHoverVehicle = HoverVehicleMotionRules.IsHoverVehicle(def);
            bool hasBakedAnim = !isHoverVehicle && HasBakedCreatureAnimation();
            if (isHoverVehicle)
            {
                _smoothedYawRateDegPerSec = isTeleport
                    ? 0f
                    : HoverVehicleMotionRules.StepSmoothedYawRate(_smoothedYawRateDegPerSec, yawRateDegPerSec, dt);
                float bobFreq = HoverVehicleMotionRules.ComputeGlideFrequency(_flightBlend);
                _bobPhase += dt * bobFreq;

                float targetRoll = HoverVehicleMotionRules.ComputeTargetBankDeg(
                    _smoothedYawRateDegPerSec,
                    _flightBlend,
                    def.MaxTiltDegrees);
                float targetPitch = HoverVehicleMotionRules.ComputeTargetPitchDeg(
                    speedNorm,
                    _flightBlend,
                    _hoverHeightVelocity);

                _currentRollDeg = HoverVehicleMotionRules.ExpSmooth(
                    _currentRollDeg,
                    targetRoll,
                    HoverVehicleMotionRules.RollDampingSpeed,
                    dt);
                _currentPitchDeg = HoverVehicleMotionRules.ExpSmooth(
                    _currentPitchDeg,
                    targetPitch,
                    HoverVehicleMotionRules.PitchDampingSpeed,
                    dt);
            }
            else if (hasBakedAnim)
            {
                _smoothedYawRateDegPerSec = isTeleport
                    ? 0f
                    : HoverVehicleMotionRules.StepSmoothedYawRate(_smoothedYawRateDegPerSec, yawRateDegPerSec, dt);
                if (_flightBlend > 0.01f)
                {
                    _bobPhase += dt * BakedCreatureFlightBobFrequency;
                }

                float maxRoll = Mathf.Lerp(BakedCreatureGroundMaxRollDeg, BakedCreatureFlightMaxRollDeg, _flightBlend);
                float maxPitch = Mathf.Lerp(BakedCreatureGroundMaxPitchDeg, BakedCreatureFlightMaxPitchDeg, _flightBlend);
                if (def.MaxTiltDegrees > 0f)
                {
                    maxRoll = Mathf.Min(maxRoll, def.MaxTiltDegrees);
                    maxPitch = Mathf.Min(maxPitch, def.MaxTiltDegrees);
                }

                float targetRoll = Mathf.Clamp(-_smoothedYawRateDegPerSec * BakedCreatureYawRateToRollFactor, -maxRoll, maxRoll);
                float targetPitch = speedNorm * maxPitch;

                _currentRollDeg = HoverVehicleMotionRules.ExpSmooth(
                    _currentRollDeg,
                    targetRoll,
                    BakedCreatureRollDampingSpeed,
                    dt);
                _currentPitchDeg = HoverVehicleMotionRules.ExpSmooth(
                    _currentPitchDeg,
                    targetPitch,
                    BakedCreaturePitchDampingSpeed,
                    dt);
            }
            else
            {
                float bobFreq = Mathf.Lerp(GroundBobFrequency, FlightBobFrequency, _flightBlend);
                _bobPhase += dt * bobFreq;

                float targetRoll = Mathf.Clamp(-yawRateDegPerSec * 0.16f, -def.MaxTiltDegrees, def.MaxTiltDegrees);
                float maxPitch = Mathf.Lerp(def.MaxTiltDegrees * 0.55f, def.MaxTiltDegrees * 0.75f, _flightBlend);
                float targetPitch = speedNorm * maxPitch;

                _currentRollDeg = HoverVehicleMotionRules.ExpSmooth(_currentRollDeg, targetRoll, 9f, dt);
                _currentPitchDeg = HoverVehicleMotionRules.ExpSmooth(_currentPitchDeg, targetPitch, 9f, dt);
            }

            UpdateMountTransformImmediate();
            _vfxController?.SetState(IsMounted, ActiveMode, _flightBlend, speedNorm, dt);
        }

        private void UpdateMountTransformImmediate()
        {
            if (_mountVisualPivot == null)
            {
                return;
            }

            Vector3 actorScale = ResolveActorScaleAxes();
            ApplyInvariantMountPivotScale(actorScale);

            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(ActiveMountId);
            float bob;
            if (HoverVehicleMotionRules.IsHoverVehicle(def))
            {
                bob = HoverVehicleMotionRules.ComputeGlideOffsetMeters(_bobPhase, _flightBlend);
            }
            else if (HasBakedCreatureAnimation())
            {
                bob = _flightBlend > 0.01f
                    ? Mathf.Sin(_bobPhase) * BakedCreatureFlightBobAmplitude * _flightBlend
                    : 0f;
            }
            else
            {
                float bobAmp = Mathf.Lerp(GroundBobAmplitude, FlightBobAmplitude, _flightBlend);
                bob = Mathf.Sin(_bobPhase) * bobAmp;
            }

            float pivotY = _currentHoverHeight + bob;
            if (ActiveMode == MountTravelMode.GroundHover && def.GroundHoverHeightMeters <= 0.01f)
            {
                pivotY = Mathf.Max(0f, pivotY);
            }

            _mountVisualPivot.localPosition = new Vector3(0f, pivotY / actorScale.y, 0f);
            _mountVisualPivot.localRotation = Quaternion.Euler(_currentPitchDeg, 0f, _currentRollDeg);
        }

        private bool HasBakedCreatureAnimation()
        {
            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(ActiveMountId);
            if (HoverVehicleMotionRules.IsHoverVehicle(def) || _mountLegacyAnim == null)
            {
                return false;
            }

            return !string.IsNullOrEmpty(_legacyIdleClip)
                || !string.IsNullOrEmpty(_legacyMoveClip)
                || !string.IsNullOrEmpty(_legacyFlyClip);
        }

        private void ApplyRiderSeatOffset()
        {
            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(ActiveMountId);
            MountSeatProfile seatProfile = MountSeatCatalog.GetForMount(def.Id);

            if (_mountVisualPivot != null)
            {
                ApplyInvariantMountPivotScale(ResolveActorScaleAxes());
            }

            if (_riderAnim == null || _riderAnimator == null)
            {
                CacheRiderAnimator();
            }
            else
            {
                CacheRiderProportions(_riderAnimator);
            }

            Vector3 seatWorldPos;
            Vector3 clampedBoneDelta = Vector3.zero;
            if (_mountSeat != null)
            {
                seatWorldPos = _mountSeat.position;
            }
            else if (!_usedFallbackModel && _mountModelInstance != null)
            {
                Vector3 seatLocal = new Vector3(
                    seatProfile.SeatLocalX,
                    seatProfile.SeatLocalY,
                    seatProfile.SeatLocalZ);
                if (_hasSaddleTrackBone && _saddleTrackBone != null)
                {
                    Vector3 curBoneInModel = _mountModelInstance.transform.InverseTransformPoint(_saddleTrackBone.position);
                    Vector3 rawDelta = curBoneInModel - _saddleRestPosInModel;
                    if (IsFiniteVector(rawDelta))
                    {
                        clampedBoneDelta = Vector3.ClampMagnitude(rawDelta, MaxSaddleBoneDeltaMeters);
                    }
                }

                seatWorldPos = _mountModelInstance.transform.TransformPoint(seatLocal + clampedBoneDelta);
            }
            else
            {
                Vector3 fallbackLocal = new Vector3(0f, def.SeatOffsetY, def.SeatOffsetZ);
                seatWorldPos = _mountVisualPivot != null
                    ? _mountVisualPivot.TransformPoint(fallbackLocal)
                    : transform.position + transform.rotation * (Vector3.up * _currentHoverHeight + fallbackLocal);
            }

            float seatHipsAboveSurface = seatProfile.ComputeTargetHipsAboveSeat(
                _riderHipToSocketMeters,
                _riderThighLengthMeters);
            Vector3 pivotUp = _mountVisualPivot != null ? _mountVisualPivot.up : transform.up;
            Vector3 hipsWorldPos = seatWorldPos + pivotUp * seatHipsAboveSurface;

            Quaternion tiltYawLocal = Quaternion.Euler(
                _currentPitchDeg * seatProfile.PitchFollowFactor,
                seatProfile.SeatYawOffsetDegrees,
                _currentRollDeg * seatProfile.RollFollowFactor);
            Quaternion seatWorldRot = transform.rotation * tiltYawLocal;

            if (_hasWrappedVisual && _riderOffsetPivot != null)
            {
                _riderOffsetPivot.localRotation = tiltYawLocal;
                Transform liveHipsBone = ResolveRiderHipsBone();
                if (liveHipsBone != null)
                {
                    Vector3 delta = hipsWorldPos - liveHipsBone.position;
                    if (IsFiniteVector(delta))
                    {
                        _riderOffsetPivot.position += delta;
                    }
                }
                else if (IsFiniteVector(seatWorldPos))
                {
                    _riderOffsetPivot.position = seatWorldPos;
                }
            }
            else
            {
                if (_fallbackHipsBone == null)
                {
                    CacheRiderAnimator();
                }

                if (_fallbackHipsBone != null)
                {
                    if (!_hasFallbackHipsSavedPose)
                    {
                        _fallbackSavedHipsLocalPos = _fallbackHipsBone.localPosition;
                        _fallbackSavedHipsLocalRot = _fallbackHipsBone.localRotation;
                        _hasFallbackHipsSavedPose = true;
                    }

                    Quaternion baseRot;
                    if (_riderAnimator != null && !_riderAnimator.enabled && _fallbackHipsBone.parent != null)
                    {
                        baseRot = _fallbackHipsBone.parent.rotation * _fallbackSavedHipsLocalRot;
                    }
                    else if (_hasAppliedFallbackHipsRot && Quaternion.Angle(_fallbackHipsBone.rotation, _fallbackLastWrittenRot) < 0.01f)
                    {
                        baseRot = Quaternion.Inverse(_fallbackLastAppliedWorldRotDelta) * _fallbackHipsBone.rotation;
                    }
                    else
                    {
                        baseRot = _fallbackHipsBone.rotation;
                    }

                    Quaternion worldTiltYawDelta = seatWorldRot * Quaternion.Inverse(transform.rotation);
                    Quaternion targetRot = worldTiltYawDelta * baseRot;
                    _fallbackHipsBone.rotation = targetRot;
                    _fallbackLastWrittenRot = targetRot;
                    _fallbackLastAppliedWorldRotDelta = worldTiltYawDelta;
                    _hasAppliedFallbackHipsRot = true;

                    if (IsFiniteVector(hipsWorldPos))
                    {
                        _fallbackHipsBone.position = hipsWorldPos;
                        _hasFallbackHipsPos = true;
                    }
                }
            }

            ApplyRiderHandGripIk(seatProfile, clampedBoneDelta);
        }

        private void ApplyRiderHandGripIk(MountSeatProfile seatProfile, Vector3 clampedBoneDelta)
        {
            if (_usedFallbackModel || _mountModelInstance == null || _riderAnim == null || seatProfile == null || !seatProfile.HasHandGripTargets)
            {
                return;
            }

            Vector3 leftGripLocal = new Vector3(-seatProfile.HandGripLocalX, seatProfile.HandGripLocalY, seatProfile.HandGripLocalZ) + clampedBoneDelta;
            Vector3 rightGripLocal = new Vector3(seatProfile.HandGripLocalX, seatProfile.HandGripLocalY, seatProfile.HandGripLocalZ) + clampedBoneDelta;
            Vector3 leftGripWorld = _mountModelInstance.transform.TransformPoint(leftGripLocal);
            Vector3 rightGripWorld = _mountModelInstance.transform.TransformPoint(rightGripLocal);
            _riderAnim.ApplyMountedHandGripIk(leftGripWorld, rightGripWorld);
        }

        private void EnsureRiderVisualWrapped()
        {
            if (_hasWrappedVisual && _wrappedVisualChild != null && _riderOffsetPivot != null)
            {
                return;
            }

            Transform visualChild = FindPrimaryRiderVisualChild();
            if (visualChild == null)
            {
                return;
            }

            if (_riderOffsetPivot == null)
            {
                Transform existing = transform.Find(RiderOffsetPivotName);
                if (existing != null)
                {
                    _riderOffsetPivot = existing;
                }
                else
                {
                    var pivotGo = new GameObject(RiderOffsetPivotName);
                    _riderOffsetPivot = pivotGo.transform;
                    _riderOffsetPivot.SetParent(transform, false);
                    _riderOffsetPivot.localPosition = Vector3.zero;
                    _riderOffsetPivot.localRotation = Quaternion.identity;
                    _riderOffsetPivot.localScale = Vector3.one;
                }
            }

            _wrappedVisualChild = visualChild;
            _wrappedOriginalSiblingIndex = visualChild.GetSiblingIndex();
            _wrappedOriginalLocalRot = visualChild.localRotation;
            _wrappedOriginalLocalScale = visualChild.localScale;

            // Keep visualChild.localPosition untouched so ModularAvatarEquipmentAssembler owns sole thickness Y.
            visualChild.SetParent(_riderOffsetPivot, false);
            _hasWrappedVisual = true;
        }

        private void RestoreRiderVisual()
        {
            if (_hasWrappedVisual)
            {
                if (_riderOffsetPivot != null)
                {
                    _riderOffsetPivot.localPosition = Vector3.zero;
                    _riderOffsetPivot.localRotation = Quaternion.identity;
                }

                if (_wrappedVisualChild != null && transform != null)
                {
                    _wrappedVisualChild.SetParent(transform, false);
                    int clampedIdx = Mathf.Clamp(_wrappedOriginalSiblingIndex, 0, Mathf.Max(0, transform.childCount - 1));
                    _wrappedVisualChild.SetSiblingIndex(clampedIdx);
                    _wrappedVisualChild.localRotation = _wrappedOriginalLocalRot;
                    _wrappedVisualChild.localScale = _wrappedOriginalLocalScale;
                }

                _wrappedVisualChild = null;
                _hasWrappedVisual = false;
            }

            if (_fallbackHipsBone != null && (_hasFallbackHipsSavedPose || _hasAppliedFallbackHipsRot || _hasFallbackHipsPos))
            {
                if (_hasFallbackHipsSavedPose)
                {
                    if (_riderAnimator == null || !_riderAnimator.enabled || _hasFallbackHipsPos)
                    {
                        _fallbackHipsBone.localPosition = _fallbackSavedHipsLocalPos;
                    }

                    if (_riderAnimator == null || !_riderAnimator.enabled)
                    {
                        _fallbackHipsBone.localRotation = _fallbackSavedHipsLocalRot;
                    }
                    else if (_hasAppliedFallbackHipsRot && Quaternion.Angle(_fallbackHipsBone.rotation, _fallbackLastWrittenRot) < 0.01f)
                    {
                        _fallbackHipsBone.rotation = Quaternion.Inverse(_fallbackLastAppliedWorldRotDelta) * _fallbackHipsBone.rotation;
                    }
                }
                else if (_hasAppliedFallbackHipsRot && Quaternion.Angle(_fallbackHipsBone.rotation, _fallbackLastWrittenRot) < 0.01f)
                {
                    _fallbackHipsBone.rotation = Quaternion.Inverse(_fallbackLastAppliedWorldRotDelta) * _fallbackHipsBone.rotation;
                }
            }

            _hasFallbackHipsSavedPose = false;
            _hasAppliedFallbackHipsRot = false;
            _hasFallbackHipsPos = false;
            _fallbackSavedHipsLocalPos = Vector3.zero;
            _fallbackSavedHipsLocalRot = Quaternion.identity;
            _fallbackLastWrittenRot = Quaternion.identity;
            _fallbackLastAppliedWorldRotDelta = Quaternion.identity;
        }

        private Transform FindPrimaryRiderVisualChild()
        {
            Animator rootAnimator = GetComponent<Animator>();
            if (rootAnimator != null)
            {
                return null;
            }

            Transform fallbackSkinned = null;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (IsReservedChildName(child.name))
                {
                    continue;
                }

                if (child.GetComponentInChildren<Animator>(true) != null)
                {
                    return child;
                }

                if (fallbackSkinned == null && child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                {
                    fallbackSkinned = child;
                }
            }

            return fallbackSkinned;
        }

        private static bool IsReservedChildName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return true;
            }

            return string.Equals(name, MountPivotName, StringComparison.Ordinal)
                || string.Equals(name, RiderOffsetPivotName, StringComparison.Ordinal)
                || string.Equals(name, HeroMountPivotName, StringComparison.Ordinal)
                || string.Equals(name, HeroRiderPivotName, StringComparison.Ordinal)
                || string.Equals(name, MountAudioName, StringComparison.Ordinal)
                || string.Equals(name, MountLoopAudioName, StringComparison.Ordinal)
                || string.Equals(name, EquippedMeshesRootName, StringComparison.Ordinal);
        }

        private void EnsureSubObjects()
        {
            if (_mountVisualPivot == null)
            {
                Transform existingPivot = transform.Find(MountPivotName);
                if (existingPivot != null)
                {
                    _mountVisualPivot = existingPivot;
                }
                else
                {
                    var pivotGo = new GameObject(MountPivotName);
                    _mountVisualPivot = pivotGo.transform;
                    _mountVisualPivot.SetParent(transform, false);
                    _mountVisualPivot.localPosition = Vector3.zero;
                    _mountVisualPivot.localRotation = Quaternion.identity;
                    _mountVisualPivot.localScale = Vector3.one;
                    pivotGo.SetActive(false);
                }
            }

            if (_mountVisualPivot != null)
            {
                ApplyInvariantMountPivotScale(ResolveActorScaleAxes());
            }

            if (_vfxController == null && _mountVisualPivot != null)
            {
                _vfxController = _mountVisualPivot.GetComponent<MountVfxController>();
                if (_vfxController == null)
                {
                    _vfxController = _mountVisualPivot.gameObject.AddComponent<MountVfxController>();
                }
            }
        }

        private void EnsureMountModelLoaded(MountDefinition def, bool forceReload)
        {
            if (def == null || _mountVisualPivot == null)
            {
                return;
            }

            if (!forceReload && _mountModelInstance != null && string.Equals(_loadedMountId, def.Id, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ClearMountModel();

            bool usedFallback = false;
            GameObject prefab = !string.IsNullOrEmpty(def.ModelResourcePath)
                ? Resources.Load<GameObject>(def.ModelResourcePath)
                : null;

            if (prefab == null && !string.IsNullOrEmpty(def.FallbackModelResourcePath))
            {
                prefab = Resources.Load<GameObject>(def.FallbackModelResourcePath);
                usedFallback = prefab != null;
            }

            _loadedMountId = def.Id;
            if (prefab == null)
            {
                if (MissingModelWarnings.Add(def.Id))
                {
                    Debug.LogWarning("[CompanionMountRigController] No model prefab found for mount '" + def.Id
                        + "' (tried '" + def.ModelResourcePath + "' and '" + def.FallbackModelResourcePath + "').");
                }
                return;
            }

            _mountModelInstance = Instantiate(prefab, _mountVisualPivot, false);
            _mountModelInstance.name = MountModelName;
            _mountModelInstance.transform.localPosition = Vector3.zero;
            _mountModelInstance.transform.localRotation = Quaternion.identity;

            float modelScale = usedFallback && def.FallbackModelScale > 0.01f ? def.FallbackModelScale : 1f;
            _mountModelInstance.transform.localScale = Vector3.one * modelScale;

            StripPhysicsComponents(_mountModelInstance);
            SetLayerRecursively(_mountModelInstance, gameObject.layer);
            ApplyInvariantMountPivotScale(ResolveActorScaleAxes());
            AlignModelBottomToPivotZero(_mountModelInstance, _mountVisualPivot);

            _usedFallbackModel = usedFallback;
            _mountSeat = FindChildIgnoreCase(_mountModelInstance.transform, MountSeatName);

            _saddleTrackBone = null;
            _saddleRestPosInModel = Vector3.zero;
            _hasSaddleTrackBone = false;
            if (!usedFallback)
            {
                MountSeatProfile seatProfile = MountSeatCatalog.GetForMount(def.Id);
                _saddleTrackBone = FindSaddleTrackBone(_mountModelInstance.transform, seatProfile.SaddleAnchorBoneName);
                if (_saddleTrackBone != null)
                {
                    _saddleRestPosInModel = _mountModelInstance.transform.InverseTransformPoint(_saddleTrackBone.position);
                    _hasSaddleTrackBone = IsFiniteVector(_saddleRestPosInModel);
                }
            }

            CacheMountCreatureAnimations(_mountModelInstance);

            MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
            _vfxController?.Configure(def, profile, _mountVisualPivot, _mountModelInstance.transform, null);
        }

        private void ClearMountModel()
        {
            _vfxController?.Clear();

            if (_mountModelInstance != null)
            {
                DestroyUnityObject(_mountModelInstance);
                _mountModelInstance = null;
            }

            _mountSeat = null;
            _usedFallbackModel = false;
            _saddleTrackBone = null;
            _saddleRestPosInModel = Vector3.zero;
            _hasSaddleTrackBone = false;
            _mountLegacyAnim = null;
            _legacyIdleClip = string.Empty;
            _legacyMoveClip = string.Empty;
            _legacyFlyClip = string.Empty;
            _activeLegacyClipName = string.Empty;
            _mountAnimator = null;
            _mountAnimHasSpeed = false;
            _mountAnimHasMoveSpeed = false;
            _mountAnimHasIsMoving = false;
            _mountAnimHasIsFlying = false;
            _mountAnimHasFly = false;
            _loadedMountId = string.Empty;
        }

        private static void StripPhysicsComponents(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] == null) continue;
                DestroyUnityObject(colliders[i]);
            }

            Rigidbody[] bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] == null) continue;
                DestroyUnityObject(bodies[i]);
            }
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null)
            {
                return;
            }

            go.layer = layer;
            Transform tr = go.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                SetLayerRecursively(tr.GetChild(i).gameObject, layer);
            }
        }

        private static void AlignModelBottomToPivotZero(GameObject modelGo, Transform pivot)
        {
            if (modelGo == null || pivot == null)
            {
                return;
            }

            bool hasBounds = MountBoundsUtility.TryMeasureMinYInSpace(modelGo, pivot, out float minY);
            if (hasBounds && Mathf.Abs(minY) > 0.02f)
            {
                float lift = Mathf.Clamp(-minY, -MaxBoundsLiftClamp, MaxBoundsLiftClamp);
                Vector3 lp = modelGo.transform.localPosition;
                lp.y += lift;
                modelGo.transform.localPosition = lp;
            }
        }

        private void CacheMountCreatureAnimations(GameObject modelGo)
        {
            _mountLegacyAnim = modelGo.GetComponentInChildren<Animation>(true);
            _legacyIdleClip = string.Empty;
            _legacyMoveClip = string.Empty;
            _legacyFlyClip = string.Empty;
            _activeLegacyClipName = string.Empty;

            if (_mountLegacyAnim != null)
            {
                _mountLegacyAnim.enabled = true;
                _mountLegacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;

                foreach (AnimationState state in _mountLegacyAnim)
                {
                    if (state == null || state.clip == null || string.IsNullOrEmpty(state.name)) continue;
                    string lower = state.name.ToLowerInvariant();
                    state.wrapMode = WrapMode.Loop;
                    if (string.IsNullOrEmpty(_legacyIdleClip) && (lower.Contains("idle") || lower.Contains("stand") || lower.Contains("hover")))
                    {
                        _legacyIdleClip = state.name;
                    }
                    else if (string.IsNullOrEmpty(_legacyFlyClip) && (lower.Contains("fly") || lower.Contains("glide") || lower.Contains("wing")))
                    {
                        _legacyFlyClip = state.name;
                    }
                    else if (string.IsNullOrEmpty(_legacyMoveClip) && (lower.Contains("walk") || lower.Contains("run") || lower.Contains("move") || lower.Contains("trot")))
                    {
                        _legacyMoveClip = state.name;
                    }
                }

                if (string.IsNullOrEmpty(_legacyIdleClip) && _mountLegacyAnim.clip != null)
                {
                    _legacyIdleClip = _mountLegacyAnim.clip.name;
                }
            }

            _mountAnimator = modelGo.GetComponentInChildren<Animator>(true);
            _mountAnimHasSpeed = false;
            _mountAnimHasMoveSpeed = false;
            _mountAnimHasIsMoving = false;
            _mountAnimHasIsFlying = false;
            _mountAnimHasFly = false;

            if (_mountAnimator != null && _mountAnimator.runtimeAnimatorController != null)
            {
                AnimatorControllerParameter[] parameters = _mountAnimator.parameters;
                for (int i = 0; i < parameters.Length; i++)
                {
                    AnimatorControllerParameter p = parameters[i];
                    if (p.type == AnimatorControllerParameterType.Float)
                    {
                        if (string.Equals(p.name, "Speed", StringComparison.Ordinal)) _mountAnimHasSpeed = true;
                        else if (string.Equals(p.name, "MoveSpeed", StringComparison.Ordinal)) _mountAnimHasMoveSpeed = true;
                    }
                    else if (p.type == AnimatorControllerParameterType.Bool)
                    {
                        if (string.Equals(p.name, "IsMoving", StringComparison.Ordinal)) _mountAnimHasIsMoving = true;
                        else if (string.Equals(p.name, "IsFlying", StringComparison.Ordinal)) _mountAnimHasIsFlying = true;
                        else if (string.Equals(p.name, "Fly", StringComparison.Ordinal)) _mountAnimHasFly = true;
                    }
                }
            }
        }

        private void UpdateCreatureAnimation(float dt)
        {
            bool moving = _measuredPlanarSpeed > 0.35f;
            bool flying = ActiveMode == MountTravelMode.Flight;
            float targetSpeed = Mathf.Max(1f, MountCatalog.ResolveSpeedMetersPerSec(_activeDefinition, ActiveMode));
            float speedRatio = _measuredPlanarSpeed / targetSpeed;

            if (_mountLegacyAnim != null)
            {
                _mountLegacyAnim.enabled = true;
                _mountLegacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;

                string desired = string.Empty;
                if (flying && !string.IsNullOrEmpty(_legacyFlyClip))
                {
                    desired = _legacyFlyClip;
                }
                else if (moving && !string.IsNullOrEmpty(_legacyMoveClip))
                {
                    desired = _legacyMoveClip;
                }
                else if (!string.IsNullOrEmpty(_legacyIdleClip))
                {
                    desired = _legacyIdleClip;
                }
                else if (!string.IsNullOrEmpty(_legacyMoveClip))
                {
                    desired = _legacyMoveClip;
                }

                if (!string.IsNullOrEmpty(desired))
                {
                    if (!string.Equals(desired, _activeLegacyClipName, StringComparison.Ordinal))
                    {
                        _activeLegacyClipName = desired;
                        if (dt > 0f)
                        {
                            _mountLegacyAnim.CrossFade(desired, 0.2f);
                        }
                        else
                        {
                            _mountLegacyAnim.Play(desired);
                        }
                    }
                    else if (!_mountLegacyAnim.IsPlaying(desired))
                    {
                        _mountLegacyAnim.Play(desired);
                    }

                    AnimationState desiredState = _mountLegacyAnim[desired];
                    if (desiredState != null)
                    {
                        bool isMoveClip = !string.IsNullOrEmpty(_legacyMoveClip)
                            && string.Equals(desired, _legacyMoveClip, StringComparison.Ordinal)
                            && !string.Equals(desired, _legacyIdleClip, StringComparison.Ordinal)
                            && !string.Equals(desired, _legacyFlyClip, StringComparison.Ordinal);
                        desiredState.speed = isMoveClip
                            ? Mathf.Clamp(speedRatio, RunAnimSpeedMin, RunAnimSpeedMax)
                            : 1f;
                    }
                }
            }

            if (_mountAnimator != null && _mountAnimator.runtimeAnimatorController != null)
            {
                float speedNorm = Mathf.Clamp01(speedRatio);
                if (_mountAnimHasSpeed) _mountAnimator.SetFloat("Speed", speedNorm);
                if (_mountAnimHasMoveSpeed) _mountAnimator.SetFloat("MoveSpeed", speedNorm);
                if (_mountAnimHasIsMoving) _mountAnimator.SetBool("IsMoving", moving);
                if (_mountAnimHasIsFlying) _mountAnimator.SetBool("IsFlying", flying);
                if (_mountAnimHasFly) _mountAnimator.SetBool("Fly", flying);
            }
        }

        private void CacheRiderAnimator()
        {
            if (_riderAnim == null)
            {
                _riderAnim = GetComponent<HeroAnimationController>();
                if (_riderAnim == null)
                {
                    for (int i = 0; i < transform.childCount; i++)
                    {
                        Transform child = transform.GetChild(i);
                        if (child == _mountVisualPivot || IsReservedChildName(child.name))
                        {
                            continue;
                        }

                        HeroAnimationController candidate = child.GetComponentInChildren<HeroAnimationController>(true);
                        if (candidate != null)
                        {
                            _riderAnim = candidate;
                            break;
                        }
                    }
                }
            }

            if (_riderAnimator == null)
            {
                _riderAnimator = FindRiderAnimator();
            }

            if (_riderHipsBone == null && _riderAnimator != null && _riderAnimator.isHuman)
            {
                _riderHipsBone = _riderAnimator.GetBoneTransform(HumanBodyBones.Hips);
            }

            if (_fallbackHipsBone == null)
            {
                Animator rootAnim = GetComponent<Animator>();
                if (rootAnim != null && rootAnim.isHuman)
                {
                    _fallbackHipsBone = rootAnim.GetBoneTransform(HumanBodyBones.Hips);
                }
            }

            if (_riderAnimator != null)
            {
                CacheRiderProportions(_riderAnimator);
            }
        }

        private Animator FindRiderAnimator()
        {
            Animator rootAnim = GetComponent<Animator>();
            if (rootAnim != null)
            {
                return rootAnim;
            }

            if (_riderAnim != null)
            {
                Animator animOnCtrl = _riderAnim.GetComponent<Animator>();
                if (animOnCtrl != null && (_mountVisualPivot == null || !animOnCtrl.transform.IsChildOf(_mountVisualPivot)))
                {
                    return animOnCtrl;
                }

                Animator[] nested = _riderAnim.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < nested.Length; i++)
                {
                    if (nested[i] != null && (_mountVisualPivot == null || !nested[i].transform.IsChildOf(_mountVisualPivot)))
                    {
                        return nested[i];
                    }
                }
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == _mountVisualPivot || IsReservedChildName(child.name))
                {
                    continue;
                }

                Animator found = child.GetComponentInChildren<Animator>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private Transform ResolveRiderHipsBone()
        {
            if (_riderHipsBone == null && _riderAnimator != null && _riderAnimator.isHuman)
            {
                _riderHipsBone = _riderAnimator.GetBoneTransform(HumanBodyBones.Hips);
            }

            return _riderHipsBone;
        }

        private void CacheRiderProportions(Animator anim)
        {
            float actorScaleY = ResolveActorScaleAxes().y;
            if (_hasRiderProportions && ReferenceEquals(_cachedRiderAnimator, anim))
            {
                if (Mathf.Abs(_cachedRiderScaleY - actorScaleY) > 0.001f && _cachedRiderScaleY >= MinActorScaleAxis)
                {
                    float ratio = actorScaleY / _cachedRiderScaleY;
                    _riderHipToSocketMeters *= ratio;
                    _riderThighLengthMeters *= ratio;
                    _cachedRiderScaleY = actorScaleY;
                }

                return;
            }

            _cachedRiderAnimator = anim;
            _cachedRiderScaleY = actorScaleY;
            _riderHipToSocketMeters = DefaultRiderHipToSocketMeters * actorScaleY;
            _riderThighLengthMeters = DefaultRiderThighLengthMeters * actorScaleY;
            _hasRiderProportions = true;

            if (anim == null || !anim.isHuman)
            {
                return;
            }

            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            Transform leftUp = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform rightUp = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform leftLow = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rightLow = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);

            if (hips != null && (leftUp != null || rightUp != null))
            {
                Vector3 upLegCenter = leftUp != null && rightUp != null
                    ? (leftUp.position + rightUp.position) * 0.5f
                    : (leftUp != null ? leftUp.position : rightUp.position);
                float rawHipToSocket = Mathf.Abs(Vector3.Dot(hips.position - upLegCenter, transform.up));
                if (IsFinitePositive(rawHipToSocket)
                    && rawHipToSocket >= 0.01f
                    && rawHipToSocket <= MaxRiderHipToSocketMeters * actorScaleY)
                {
                    _riderHipToSocketMeters = rawHipToSocket;
                }
            }

            float thighSum = 0f;
            int thighCount = 0;
            if (leftUp != null && leftLow != null)
            {
                float d = Vector3.Distance(leftUp.position, leftLow.position);
                if (IsFinitePositive(d)
                    && d >= MinRiderThighLengthMeters * actorScaleY
                    && d <= MaxRiderThighLengthMeters * actorScaleY)
                {
                    thighSum += d;
                    thighCount++;
                }
            }

            if (rightUp != null && rightLow != null)
            {
                float d = Vector3.Distance(rightUp.position, rightLow.position);
                if (IsFinitePositive(d)
                    && d >= MinRiderThighLengthMeters * actorScaleY
                    && d <= MaxRiderThighLengthMeters * actorScaleY)
                {
                    thighSum += d;
                    thighCount++;
                }
            }

            if (thighCount > 0)
            {
                _riderThighLengthMeters = thighSum / thighCount;
            }
        }

        private void SyncRiderAnimationPose(bool mountedOverride, bool flightOverride)
        {
            CacheRiderAnimator();
            if (_riderAnim != null)
            {
                MountSeatProfile seatProfile = mountedOverride
                    ? MountSeatCatalog.GetForMount(_activeDefinition != null ? _activeDefinition.Id : ActiveMountId)
                    : null;
                _riderAnim.SetMountedPoseProfile(seatProfile);
                _riderAnim.SetMountedPose(mountedOverride, mountedOverride && flightOverride);
            }
        }

        private Vector3 ResolveActorScaleAxes()
        {
            Vector3 s = transform.localScale;
            return new Vector3(ClampScaleAxis(s.x), ClampScaleAxis(s.y), ClampScaleAxis(s.z));
        }

        private static float ClampScaleAxis(float raw)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw))
            {
                return 1f;
            }

            return Mathf.Max(MinActorScaleAxis, Mathf.Abs(raw));
        }

        private void ApplyInvariantMountPivotScale(Vector3 actorScale)
        {
            if (_mountVisualPivot == null)
            {
                return;
            }

            _mountVisualPivot.localScale = new Vector3(
                1f / actorScale.x,
                1f / actorScale.y,
                1f / actorScale.z);
        }

        private static Transform FindSaddleTrackBone(Transform modelRoot, string preferredBoneName)
        {
            if (modelRoot == null)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(preferredBoneName))
            {
                Transform preferred = FindChildIgnoreCase(modelRoot, preferredBoneName.Trim());
                if (preferred != null)
                {
                    return preferred;
                }
            }

            Transform spineMid = FindChildIgnoreCase(modelRoot, "Spine_Mid");
            if (spineMid != null)
            {
                return spineMid;
            }

            Transform spineRear = FindChildIgnoreCase(modelRoot, "Spine_Rear");
            if (spineRear != null)
            {
                return spineRear;
            }

            return FindChildIgnoreCase(modelRoot, "Body");
        }

        private static Transform FindChildIgnoreCase(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName))
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (string.Equals(child.name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                Transform nested = FindChildIgnoreCase(child, targetName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinitePositive(float value)
        {
            return IsFinite(value) && value > 0f;
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        }
    }
}
