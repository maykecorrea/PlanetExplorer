using UnityEngine;
using UnityEngine.InputSystem;

using PlanetDiscover.Presentation.Input;
namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Câmera orbital HD-2D estilo Octopath/FFT: inclinação diorama, rotação suave em 45° (Q/E),
    /// zoom com roda do mouse e alternância automática para visão galáctica no Mapa Estelar.
    /// </summary>
    public class HD2DCameraRig : MonoBehaviour
    {
        public Camera TargetCamera;
        public float Distance = 19.5f;
        public float MinDistance = CameraOrbitRules.MinFreeZoomDistance;
        public float MaxDistance = CameraOrbitRules.MaxFreeZoomDistance;
        public float PitchDegrees = 48f;
        public float YawDegrees = 45f;
        public float SmoothSpeed = 10f;

        // Câmera 100% livre por padrão (órbita 360° com botão direito/meio/Ctrl, pitch -12°..85°, zoom 1,6 m..85 m).
        // SetMonsterMapCameraLock(true) permanece disponível apenas quando explicitamente solicitado.
        public bool IsMonsterMapHeightLocked = false;
        public float LockedPitchDegrees = 48f;
        public float LockedMinDistance = CameraOrbitRules.MinFreeZoomDistance;
        public float LockedMaxDistance = CameraOrbitRules.MaxFreeZoomDistance;
        public bool EnableFocusBoundsClamp = false;
        public Vector2 FocusMinXZ = new Vector2(-28f, -28f);
        public Vector2 FocusMaxXZ = new Vector2(28f, 28f);

        private Vector3 _focusPoint = Vector3.zero;
        private float _targetYaw = 45f;
        private float _targetDistance = 19.5f;
        private float _targetStarMapDistance = StarMapRenderer.Phase1CameraDistance;
        private float _targetStarMapPitch = 42f;
        private bool _starMapPitchUserEdited;
        private float _targetPitch = 48f;

        // Game Feel AAA: Micro Camera Shake (trauma decay); hit-stop e Time.timeScale delegados ao CombatCameraFeel.
        private static HD2DCameraRig _activeInstance;
        private float _shakeAmplitude;
        private float _shakeRemaining;
        private float _shakeDuration;
        private Vector3 _lastShakeOffset;
        private Camera _lastShakeCamera;

        /// <summary>True enquanto um hit-stop está congelando o Time.timeScale (os controladores de cena não devem forçar 1×).</summary>
        public static bool IsGlobalHitStopActive => CombatCameraFeel.HitStopActive;

        /// <summary>Encerra o hit-stop na hora, devolvendo o Time.timeScale de antes dele.</summary>
        public static void CancelGlobalHitStop() => CombatCameraFeel.CancelHitStop();

        public bool IsStarMapView { get; set; }
        public float StarMapZoomDistance => _targetStarMapDistance;
        public bool IsShaking => _shakeRemaining > 0.001f;
        public float EffectiveCameraWorldHeight =>
            _focusPoint.y + Mathf.Sin(Mathf.Clamp(IsMonsterMapHeightLocked ? LockedPitchDegrees : PitchDegrees, CameraOrbitRules.MinPitchDegrees, CameraOrbitRules.MaxPitchDegrees) * Mathf.Deg2Rad) * Distance;

        public void SetMonsterMapCameraLock(bool locked, float pitchDeg = 48f, float defaultDist = 19.5f)
        {
            IsMonsterMapHeightLocked = locked;
            LockedPitchDegrees = Mathf.Clamp(pitchDeg, CameraOrbitRules.MinPitchDegrees, CameraOrbitRules.MaxPitchDegrees);
            if (locked)
            {
                _targetPitch = LockedPitchDegrees;
                PitchDegrees = LockedPitchDegrees;
                _targetDistance = Mathf.Clamp(defaultDist, LockedMinDistance, LockedMaxDistance);
                Distance = _targetDistance;
            }
            else
            {
                _targetPitch = Mathf.Clamp(pitchDeg, 10f, 78f);
                _targetDistance = Mathf.Clamp(defaultDist, MinDistance, MaxDistance);
            }
        }

        /// <summary>
        /// Garante modo livre na superfície sem sobrescrever o zoom/pitch escolhidos pelo jogador durante o caminhar.
        /// Só aplica os padrões se a câmera estava travada anteriormente.
        /// </summary>
        public void EnsureSurfaceModeUnlocked(float defaultPitchDeg = 48f, float defaultDist = 19.5f)
        {
            if (IsMonsterMapHeightLocked)
                SetMonsterMapCameraLock(false, defaultPitchDeg, defaultDist);
        }

        public void SetScenarioFocusBounds(Vector2 minXZ, Vector2 maxXZ, bool enabled = true)
        {
            FocusMinXZ = new Vector2(Mathf.Min(minXZ.x, maxXZ.x), Mathf.Min(minXZ.y, maxXZ.y));
            FocusMaxXZ = new Vector2(Mathf.Max(minXZ.x, maxXZ.x), Mathf.Max(minXZ.y, maxXZ.y));
            EnableFocusBoundsClamp = enabled;
        }

        public void ApplyFree360OrbitInput(float deltaYawDegrees, float deltaPitchDegrees = 0f, float deltaZoom = 0f)
        {
            _targetYaw = Mathf.Repeat(_targetYaw + deltaYawDegrees, 360f);
            if (IsStarMapView)
            {
                if (Mathf.Abs(deltaPitchDegrees) > 0.0001f)
                {
                    if (!_starMapPitchUserEdited)
                    {
                        _targetStarMapPitch = Mathf.Lerp(32f, 52f, Mathf.InverseLerp(38f, 420f, _targetStarMapDistance));
                        _starMapPitchUserEdited = true;
                    }
                    _targetStarMapPitch = Mathf.Clamp(_targetStarMapPitch + deltaPitchDegrees, 8f, 80f);
                }
                if (Mathf.Abs(deltaZoom) > 0.001f)
                    _targetStarMapDistance = Mathf.Clamp(_targetStarMapDistance + deltaZoom, 10f, 600f);
                return;
            }

            if (IsMonsterMapHeightLocked)
            {
                // Altura/Pitch travada explicitamente: apenas rotação 360° livre e micro-zoom dentro da faixa anti-clipping
                _targetPitch = LockedPitchDegrees;
                if (Mathf.Abs(deltaZoom) > 0.001f)
                    _targetDistance = Mathf.Clamp(_targetDistance + deltaZoom, LockedMinDistance, LockedMaxDistance);
            }
            else
            {
                _targetPitch = CameraOrbitRules.ClampPitch(_targetPitch + deltaPitchDegrees);
                if (Mathf.Abs(deltaZoom) > 0.001f)
                    _targetDistance = Mathf.Clamp(_targetDistance + deltaZoom, MinDistance, MaxDistance);
            }
        }

        private void OnEnable() => _activeInstance = this;
        private void OnDisable()
        {
            if (_lastShakeCamera != null && _lastShakeOffset.sqrMagnitude > 0f)
                _lastShakeCamera.transform.position -= _lastShakeOffset;
            _lastShakeOffset = Vector3.zero;
            _lastShakeCamera = null;
            if (_activeInstance == this) _activeInstance = null;
        }

        public static void CancelGlobalShake()
        {
            if (_activeInstance != null)
            {
                _activeInstance._shakeAmplitude = 0f;
                _activeInstance._shakeRemaining = 0f;
                _activeInstance._shakeDuration = 0f;
            }
            CombatCameraFeel.CancelShake();
        }

        public static void TriggerGlobalMicroShake(float amplitude = 0.28f, float duration = 0.18f)
        {
            if (!GameSettingsManager.ScreenShakeEnabled) return;
            if (_activeInstance != null)
                _activeInstance.TriggerMicroShake(amplitude, duration);
            else
                CombatCameraFeel.TriggerShake(amplitude, duration); // cenas sem o rig (Khar-Dûn)
        }

        public static void TriggerGlobalHitStop(float seconds = 0.04f)
        {
            CombatCameraFeel.TriggerHitStop(seconds);
        }

        public void TriggerMicroShake(float amplitude = 0.28f, float duration = 0.18f)
        {
            if (!GameSettingsManager.ScreenShakeEnabled) return;
            float clampedAmp = Mathf.Clamp(amplitude, 0.04f, 0.95f);
            float clampedDur = Mathf.Max(0.05f, duration);
            if (_shakeRemaining <= 0.001f)
            {
                _shakeAmplitude = clampedAmp;
                _shakeDuration = clampedDur;
                _shakeRemaining = clampedDur;
            }
            else
            {
                float curDecay = Mathf.Clamp01(_shakeRemaining / Mathf.Max(0.001f, _shakeDuration));
                float curMag = _shakeAmplitude * curDecay * curDecay;
                if (clampedAmp > curMag || (clampedAmp >= curMag && clampedDur > _shakeRemaining))
                {
                    _shakeAmplitude = clampedAmp;
                    _shakeDuration = clampedDur;
                    _shakeRemaining = clampedDur;
                }
                else
                {
                    _shakeDuration = Mathf.Max(_shakeDuration, _shakeRemaining);
                }
            }
        }

        public void TriggerHitStop(float seconds = 0.04f)
        {
            CombatCameraFeel.TriggerHitStop(seconds);
        }

        public void SetStarMapZoomDistance(float dist)
        {
            _targetStarMapDistance = Mathf.Clamp(dist, 10f, 600f);
        }

        public void SetFocus(Vector3 worldPos) => _focusPoint = worldPos;

        public void SnapToFocus(Vector3 worldPos)
        {
            _focusPoint = worldPos;
            UpdateTransform(1f);
        }

        public void RotateStep(float deltaDegrees) => _targetYaw = Mathf.Repeat(_targetYaw + deltaDegrees, 360f);

        public void UpdateTransformNow() => UpdateTransform(1f);

        private Vector3 _lastAutoFocusPoint;
        private bool _hasAutoFocusPoint;
        private float _hd2dAutoFollowGrace;

        private bool _manualOrbitThisFrame;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool menuBlocked = UIInputBlocker.IsModalOpen || UIInputBlocker.AreConfirmKeysBlocked;
            _manualOrbitThisFrame = false;

            if (!menuBlocked)
            {
                if (GameInputBindings.IsHeld(GameInputAction.CameraLeft)) { _targetYaw = Mathf.Repeat(_targetYaw - 115f * dt, 360f); _manualOrbitThisFrame = true; }
                if (GameInputBindings.IsHeld(GameInputAction.CameraRight)) { _targetYaw = Mathf.Repeat(_targetYaw + 115f * dt, 360f); _manualOrbitThisFrame = true; }
                Vector2 rStick = DesktopInputRouter.GetRightStickVector();
                if (Mathf.Abs(rStick.x) > 0.05f) { _targetYaw = Mathf.Repeat(_targetYaw + rStick.x * 125f * dt, 360f); _manualOrbitThisFrame = true; }

                Vector2 orbit = CameraOrbitInput.Poll().OrbitDelta;
                if (orbit.sqrMagnitude > 0f)
                {
                    _manualOrbitThisFrame = true;
                    ApplyFree360OrbitInput(
                        orbit.x * CameraOrbitRules.YawDegreesPerPixel,
                        -orbit.y * CameraOrbitRules.PitchDegreesPerPixel,
                        0f);
                }

                float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
                if (Mathf.Abs(zoomDelta) > 0.001f)
                {
                    if (IsStarMapView)
                    {
                        float factor = zoomDelta > 0f ? 0.84f : 1.19f;
                        _targetStarMapDistance = Mathf.Clamp(_targetStarMapDistance * factor, 10f, 600f);
                    }
                    else
                    {
                        ApplyFree360OrbitInput(0f, 0f, -zoomDelta * CameraOrbitRules.ZoomUnitsPerDelta);
                    }
                }
            }
            else
            {
                CameraOrbitInput.Poll();
            }
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            bool menuBlocked = UIInputBlocker.IsModalOpen || UIInputBlocker.AreConfirmKeysBlocked;
            if (!menuBlocked && !IsStarMapView && dt > 0.0001f)
            {
                Vector3 moveDelta = _hasAutoFocusPoint ? (_focusPoint - _lastAutoFocusPoint) : Vector3.zero;
                moveDelta.y = 0f;
                _lastAutoFocusPoint = _focusPoint;
                _hasAutoFocusPoint = true;
                bool heroMoving = (moveDelta.sqrMagnitude / (dt * dt)) > 0.35f;
                CameraAutoFollowRules.StepFluidFollow(
                    GameSettingsManager.CameraMode,
                    dt,
                    _manualOrbitThisFrame,
                    heroMoving,
                    inCombat: false,
                    heroMoving ? moveDelta.normalized : Vector3.zero,
                    moveDelta,
                    ref _hd2dAutoFollowGrace,
                    ref _targetYaw,
                    ref _targetPitch,
                    CameraAutoFollowRules.IdealPitchDegrees);
                _targetYaw = Mathf.Repeat(_targetYaw, 360f);
            }
            _manualOrbitThisFrame = false;

            UpdateTransform(Mathf.Clamp01(dt * SmoothSpeed));
        }

        private void UpdateTransform(float t)
        {
            if (TargetCamera == null) TargetCamera = Camera.main;
            if (TargetCamera == null) return;

            float minFarClip = IsStarMapView
                ? 2500f
                : PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters;
            if (_baselineFarClipCamera != TargetCamera)
            {
                _baselineFarClipCamera = TargetCamera;
                _appliedBaselineFarClip = 0f;
            }
            else if (_appliedBaselineFarClip > 0f && !Mathf.Approximately(TargetCamera.farClipPlane, _appliedBaselineFarClip))
            {
                _appliedBaselineFarClip = 0f;
            }
            if (TargetCamera.farClipPlane < minFarClip
                || (IsStarMapView && _appliedBaselineFarClip > minFarClip))
            {
                TargetCamera.farClipPlane = minFarClip;
                _appliedBaselineFarClip = minFarClip;
            }
            float desiredDist = IsStarMapView
                ? _targetStarMapDistance
                : (IsMonsterMapHeightLocked
                    ? Mathf.Clamp(_targetDistance, LockedMinDistance, LockedMaxDistance)
                    : Mathf.Clamp(_targetDistance, MinDistance, MaxDistance));
            float desiredPitch = IsStarMapView
                ? (_starMapPitchUserEdited
                    ? _targetStarMapPitch
                    : Mathf.Lerp(32f, 52f, Mathf.InverseLerp(38f, 420f, _targetStarMapDistance)))
                : (IsMonsterMapHeightLocked ? LockedPitchDegrees : _targetPitch);
            Vector3 desiredFocus = IsStarMapView ? Vector3.zero : _focusPoint;

            if (!IsStarMapView && EnableFocusBoundsClamp)
            {
                desiredFocus.x = Mathf.Clamp(desiredFocus.x, FocusMinXZ.x, FocusMaxXZ.x);
                desiredFocus.z = Mathf.Clamp(desiredFocus.z, FocusMinXZ.y, FocusMaxXZ.y);
            }

            YawDegrees = t >= 0.999f ? Mathf.Repeat(_targetYaw, 360f) : Mathf.LerpAngle(YawDegrees, _targetYaw, t);
            Distance = Mathf.Lerp(Distance, desiredDist, t);
            PitchDegrees = Mathf.Lerp(PitchDegrees, desiredPitch, t);

            float effYaw = YawDegrees;
            float effPitch = PitchDegrees;
            float effDist = Distance;
            float floorMinY = desiredFocus.y - 1.0f;
            if (!IsStarMapView)
            {
                float dtCam = Time.unscaledDeltaTime;
                float emergencyFloor = Mathf.Min(Distance, CameraCollisionRules.EmergencyMinDistance);
                CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                    desiredFocus, YawDegrees, PitchDegrees, Distance, MinDistance, emergencyFloor,
                    _smartYawOffsetDeg, null, out float smartYawOffset, out float smartPitch, out float smartDist,
                    floorMinY: floorMinY);
                float targetLift = Mathf.Max(0f, smartPitch - PitchDegrees);
                _smartYawOffsetDeg = t >= 0.999f
                    ? smartYawOffset
                    : CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dtCam);
                _smartPitchLiftDeg = t >= 0.999f
                    ? targetLift
                    : CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, targetLift, dtCam);
                effYaw = YawDegrees + _smartYawOffsetDeg;
                effPitch = Mathf.Clamp(PitchDegrees + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
                Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(desiredFocus, effYaw, effPitch, Distance, floorMinY);
                float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(desiredFocus, effFullPos, emergencyFloor, null);
                float targetDist = Mathf.Min(smartDist, liveBlocked);
                _smartCollisionDist = t >= 0.999f || float.IsNaN(_smartCollisionDist)
                    ? targetDist
                    : CameraCollisionRules.SmoothDistance(_smartCollisionDist, targetDist, dtCam);
                effDist = _smartCollisionDist;
            }
            else
            {
                _smartYawOffsetDeg = 0f;
                _smartPitchLiftDeg = 0f;
                _smartCollisionDist = float.NaN;
            }

            Quaternion rot = Quaternion.Euler(effPitch, effYaw, 0f);
            Vector3 camPos = desiredFocus - (rot * Vector3.forward) * effDist;
            if (!IsStarMapView && camPos.y < desiredFocus.y + 0.30f)
                camPos.y = desiredFocus.y + 0.30f;

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeRemaining > 0f && !IsStarMapView)
            {
                if (!GameSettingsManager.ScreenShakeEnabled)
                {
                    _shakeRemaining = 0f;
                    _shakeAmplitude = 0f;
                    _shakeDuration = 0f;
                }
                else
                {
                    _shakeRemaining = Mathf.Max(0f, _shakeRemaining - Time.unscaledDeltaTime);
                    float decay = Mathf.Clamp01(_shakeRemaining / Mathf.Max(0.001f, _shakeDuration));
                    float mag = _shakeAmplitude * decay * decay;
                    float seed = Time.unscaledTime * 58f;
                    shakeOffset = new Vector3(
                        (Mathf.PerlinNoise(seed, 1.7f) - 0.5f) * 2f * mag,
                        (Mathf.PerlinNoise(3.1f, seed) - 0.5f) * 2f * mag * 0.7f,
                        (Mathf.PerlinNoise(seed, 7.3f) - 0.5f) * 2f * mag);
                    if (_shakeRemaining <= 0f)
                    {
                        _shakeAmplitude = 0f;
                        _shakeDuration = 0f;
                    }
                }
            }

            if (_lastShakeCamera != TargetCamera)
            {
                if (_lastShakeCamera != null && _lastShakeOffset.sqrMagnitude > 0f)
                    _lastShakeCamera.transform.position -= _lastShakeOffset;
                _lastShakeCamera = TargetCamera;
                _lastShakeOffset = Vector3.zero;
            }

            Vector3 basePos = TargetCamera.transform.position - _lastShakeOffset;
            float posLerp = t >= 0.999f ? 1f : Mathf.Min(1f, t * 1.4f);
            TargetCamera.transform.position = Vector3.Lerp(basePos, camPos, posLerp) + shakeOffset;
            _lastShakeOffset = shakeOffset;
            TargetCamera.transform.LookAt(desiredFocus + shakeOffset * 0.35f);
        }

        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private float _smartCollisionDist = float.NaN;
        private Camera _baselineFarClipCamera;
        private float _appliedBaselineFarClip;
    }
}
