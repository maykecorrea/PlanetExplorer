using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Presentation.Mounts;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Isolated offscreen 3D studio stage for the Main Menu Mount Showcase screen:
    /// - Transparent viewport-matched ARGB32 RenderTexture (default 1280x960) with MSAA 4->2->1 fallback for compositing over pure obsidian UI.
    /// - Matte obsidian cylindrical pedestal with thin champagne-gold rim ring beneath the mount.
    /// - Shadowless 4-point stage lighting (warm Key, cool-neutral Rim tinted softly by PrimaryColor,
    ///   subtle Fill, and bottom Bounce light driven alongside MountVfxController).
    /// - Uniform bounding-box fitting so compact speeders and huge dragons frame cleanly in GroundHover and Flight.
    /// - Smooth 0.55s vertical float transition with aspect-aware auto-frame adjustment and orbit/zoom/auto-spin controls.
    /// </summary>
    public sealed class MountShowcase3DStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(3500f, -6000f, 500f);
        public const int StageTextureWidth = 1280;
        public const int StageTextureHeight = 960;

        private const int MinTextureWidth = 640;
        private const int MaxTextureWidth = 1920;
        private const int MinTextureHeight = 480;
        private const int MaxTextureHeight = 1200;
        private const int ViewportResizeThresholdPx = 8;

        private const float CameraFov = 34f;
        private const float CameraNear = 0.1f;
        private const float CameraFar = 45f;
        private const float DefaultZoomFactor = 1.00f;
        private const float MinZoomFactor = 0.55f;
        private const float MaxZoomFactor = 1.08f;
        private const float ZoomStepPerWheelUnit = 0.045f;
        private const float DefaultBaseDistanceFallback = 8.80f;
        private const float DefaultYawDegrees = -34f;
        private const float DefaultPitchDegrees = 12f;
        private const float MinPitchDegrees = -4f;
        private const float MaxPitchDegrees = 60f;
        private const float AutoSpinDegPerSec = 13.0f;
        private const float ManualPauseSeconds = 3.2f;

        private const float MinBaseCamDistance = 5.80f;
        private const float MaxGroundBaseCamDistance = 14.50f;
        private const float MaxFlightBaseCamDistance = 15.50f;
        private const float MinFlightDistanceStep = 0.35f;
        private const float TargetPedestalBottomNdc = 0.85f;
        private const float TargetMountTopNdc = 0.85f;
        private const float TargetMountSideNdc = 0.80f;
        private const float TargetPedestalSideNdc = 0.88f;
        private const float MinGroundLookY = 0.65f;
        private const float MinFlightLookY = 1.00f;

        private const float MaxMountExtentMeters = 4.40f;
        private const float GroundHoverY = 0.15f;
        private const float FlightHoverY = 0.95f;
        private const float FlightTransitionSeconds = 0.55f;

        private const float PedestalBottomY = -0.18f;
        private const float PedestalTopRadius = 2.02f;
        private const float PedestalSkirtRadius = 2.18f;
        private const float PedestalRimMajorRadius = 1.97f;
        private const float PedestalRimMinorRadius = 0.017f;
        private const float PedestalAccentMajorRadius = 1.54f;
        private const float PedestalAccentMinorRadius = 0.009f;

        private const float KeyLightIntensity = 2.15f;
        private const float RimLightIntensity = 1.55f;
        private const float FillLightIntensity = 0.85f;
        private const float BounceLightBaseIntensity = 0.85f;
        private const float BounceLightRange = 6.50f;
        private const float StudioReflectionIntensity = 0.72f;

        private static readonly HashSet<string> MissingModelWarnings =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private GameObject _stageRoot;
        private Camera _stageCam;
        private Transform _mountRoot;
        private GameObject _modelInstance;
        private MountVfxController _vfxController;
        private RenderTexture _renderTex;

        private Light _keyLight;
        private Light _rimLight;
        private Light _fillLight;
        private Light _pedestalGlowLight;
        private Material _innerAccentMat;

        private readonly List<Light> _suppressedSceneLights = new List<Light>(8);
        private readonly List<Material> _stageMaterials = new List<Material>(6);
        private readonly List<Mesh> _stageMeshes = new List<Mesh>(6);

        private bool _stageLightsActive;
        private bool _savedFogEnabled;
        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientSky;
        private Color _savedAmbientEquator;
        private Color _savedAmbientGround;
        private float _savedAmbientIntensity;
        private Material _savedSkybox;
        private DefaultReflectionMode _savedReflMode;
        private Texture _savedReflTex;
        private float _savedReflIntensity;
        private bool _stageVisible;

        private string _currentMountId = string.Empty;
        private MountDefinition _activeDef;
        private MountVfxProfile _activeProfile;
        private Color _activePrimaryColor = new Color(0.83f, 0.69f, 0.22f, 1f);

        private Animation _legacyAnim;
        private string _legacyIdleClip = string.Empty;
        private string _legacyMoveClip = string.Empty;
        private string _legacyFlyClip = string.Empty;
        private string _activeLegacyClipName = string.Empty;
        private bool _legacyClipNeedsReplay;

        private int _viewportWidth = StageTextureWidth;
        private int _viewportHeight = StageTextureHeight;

        private float _fittedBoundsHeight = 1.85f;
        private float _fittedDiagRadius = 2.00f;
        private float _groundBaseCamDistance = DefaultBaseDistanceFallback;
        private float _flightBaseCamDistance = DefaultBaseDistanceFallback + 1.15f;

        private bool _flightMode;
        private float _flightBlend;
        private float _previewSpeedNorm;
        private bool _autoSpinEnabled = true;
        private float _manualPauseTimer;

        private float _yawDegrees = DefaultYawDegrees;
        private float _targetYawDegrees = DefaultYawDegrees;
        private float _pitchDegrees = DefaultPitchDegrees;
        private float _targetPitchDegrees = DefaultPitchDegrees;
        private float _zoomFactor = DefaultZoomFactor;
        private float _targetZoomFactor = DefaultZoomFactor;

        public Texture OutputTexture => _renderTex;
        public bool IsAutoSpinning => _autoSpinEnabled;
        public bool IsFlightPreview => _flightMode;
        public float PreviewSpeedNormalized => _previewSpeedNorm;
        public string CurrentMountId => _currentMountId;

        public void Initialize()
        {
            EnsureRenderTexture();
            if (_stageRoot != null)
            {
                return;
            }

            BuildStudioRig();
        }

        public void SetStageVisible(bool visible)
        {
            if (visible)
            {
                Initialize();
                if (_stageVisible
                    && _stageRoot != null
                    && _stageRoot.activeSelf
                    && _stageCam != null
                    && _stageCam.enabled
                    && !_legacyClipNeedsReplay)
                {
                    return;
                }
            }
            else if (!_stageVisible
                && (_stageRoot == null || !_stageRoot.activeSelf)
                && (_stageCam == null || !_stageCam.enabled))
            {
                return;
            }

            bool wasVisible = _stageVisible && _stageRoot != null && _stageRoot.activeSelf;
            _stageVisible = visible;

            if (_stageRoot != null)
            {
                _stageRoot.SetActive(visible);
            }

            if (_stageCam != null)
            {
                _stageCam.enabled = visible;
            }

            if (visible)
            {
                UpdateLegacyAnimation(forceReplay: !wasVisible || _legacyClipNeedsReplay);
                ApplyMountTransform(Application.isPlaying ? Time.unscaledTime : 0f);
                ApplyCameraTransform();
                PushVfxState(0f);
                RenderSingleFrame();
            }
            else if (_legacyAnim != null)
            {
                _legacyClipNeedsReplay = true;
            }
        }

        public void UpdateViewportSize(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            NormalizeViewportSize(width, height, out int targetW, out int targetH);
            _viewportWidth = targetW;
            _viewportHeight = targetH;

            if (_stageCam == null || _renderTex == null)
            {
                return;
            }

            int deltaW = Mathf.Abs(targetW - _renderTex.width);
            int deltaH = Mathf.Abs(targetH - _renderTex.height);
            if (deltaW <= ViewportResizeThresholdPx && deltaH <= ViewportResizeThresholdPx)
            {
                if (_stageCam.targetTexture != _renderTex)
                {
                    _stageCam.targetTexture = _renderTex;
                }

                float existingAspect = _renderTex.height > 0 ? _renderTex.width / (float)_renderTex.height : 1f;
                if (Mathf.Abs(_stageCam.aspect - existingAspect) > 0.001f)
                {
                    _stageCam.aspect = existingAspect;
                    RecomputeAutoFrameDistances();
                    ApplyCameraTransform();
                }

                return;
            }

            RenderTexture oldTex = _renderTex;
            if (_stageCam.targetTexture == oldTex)
            {
                _stageCam.targetTexture = null;
            }

            _renderTex = CreateRenderTexture(targetW, targetH);
            oldTex.Release();
            DestroySmart(oldTex);

            _stageCam.targetTexture = _renderTex;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            _stageCam.aspect = targetW / (float)targetH;

            RecomputeAutoFrameDistances();
            ApplyCameraTransform();
            if (_stageVisible)
            {
                RenderSingleFrame();
            }
        }

        public void SelectMount(string mountId, bool flightMode, float previewSpeedNorm, bool snapCameraAndMode = false)
        {
            Initialize();

            MountDefinition def = MountCatalog.GetOrDefault(mountId);
            MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
            bool mountChanged = !string.Equals(_currentMountId, def.Id, StringComparison.OrdinalIgnoreCase);

            _activeDef = def;
            _activeProfile = profile;
            _flightMode = flightMode;
            _previewSpeedNorm = Mathf.Clamp01(previewSpeedNorm);
            _activePrimaryColor = new Color(profile.PrimaryColor.R, profile.PrimaryColor.G, profile.PrimaryColor.B, 1f);

            if (mountChanged)
            {
                _currentMountId = def.Id;
                _flightBlend = flightMode ? 1f : 0f;
                LoadMountModel(def, profile);
                RecomputeAutoFrameDistances();
                ApplyResetCameraState(snapImmediately: true, pauseSpinSeconds: 0f);
            }
            else if (snapCameraAndMode)
            {
                _flightBlend = flightMode ? 1f : 0f;
                RecomputeAutoFrameDistances();
                ApplyResetCameraState(snapImmediately: true, pauseSpinSeconds: 0f);
            }
            else if (!Application.isPlaying)
            {
                _flightBlend = flightMode ? 1f : 0f;
            }

            UpdateStageAccentVisuals();
            UpdateLegacyAnimation();
            ApplyMountTransform(Application.isPlaying ? Time.unscaledTime : 0f);
            ApplyCameraTransform();
            PushVfxState(0f);

            if (_stageVisible)
            {
                RenderSingleFrame();
            }
        }

        public void SetTravelMode(bool flightMode)
        {
            Initialize();
            _flightMode = flightMode;

            if (!Application.isPlaying)
            {
                _flightBlend = flightMode ? 1f : 0f;
                ApplyMountTransform(0f);
                ApplyCameraTransform();
            }

            UpdateLegacyAnimation();
            PushVfxState(0f);

            if (!Application.isPlaying && _stageVisible)
            {
                RenderSingleFrame();
            }
        }

        public void SetPreviewSpeed(float speed01)
        {
            Initialize();
            _previewSpeedNorm = Mathf.Clamp01(speed01);
            UpdateLegacyAnimation();
            PushVfxState(0f);

            if (!Application.isPlaying && _stageVisible)
            {
                RenderSingleFrame();
            }
        }

        public void ToggleAutoSpin()
        {
            _autoSpinEnabled = !_autoSpinEnabled;
            _manualPauseTimer = 0f;
        }

        public void AddOrbitDelta(float dx, float dy)
        {
            if (float.IsNaN(dx) || float.IsInfinity(dx) || float.IsNaN(dy) || float.IsInfinity(dy))
            {
                return;
            }

            _targetYawDegrees += dx * 0.44f;
            _yawDegrees = _targetYawDegrees;
            _targetPitchDegrees = Mathf.Clamp(_targetPitchDegrees - dy * 0.30f, MinPitchDegrees, MaxPitchDegrees);
            _pitchDegrees = _targetPitchDegrees;
            _manualPauseTimer = ManualPauseSeconds;

            ApplyMountTransform(Application.isPlaying ? Time.unscaledTime : 0f);
            ApplyCameraTransform();

            if (!Application.isPlaying && _stageVisible)
            {
                RenderSingleFrame();
            }
        }

        public void AddZoomDelta(float scrollDeltaY)
        {
            if (float.IsNaN(scrollDeltaY) || float.IsInfinity(scrollDeltaY) || Mathf.Approximately(scrollDeltaY, 0f))
            {
                return;
            }

            float clampedDelta = Mathf.Clamp(scrollDeltaY, -6f, 6f);
            _targetZoomFactor = Mathf.Clamp(_targetZoomFactor + clampedDelta * ZoomStepPerWheelUnit, MinZoomFactor, MaxZoomFactor);

            if (!Application.isPlaying)
            {
                _zoomFactor = _targetZoomFactor;
                ApplyCameraTransform();
                if (_stageVisible)
                {
                    RenderSingleFrame();
                }
            }
        }

        public void ResetCamera(bool snapImmediately = true, float pauseSpinSeconds = 0f)
        {
            ApplyResetCameraState(snapImmediately, pauseSpinSeconds);

            if (snapImmediately || !Application.isPlaying)
            {
                ApplyMountTransform(Application.isPlaying ? Time.unscaledTime : 0f);
                ApplyCameraTransform();
                if (!Application.isPlaying && _stageVisible)
                {
                    RenderSingleFrame();
                }
            }
        }

        private void ApplyResetCameraState(bool snapImmediately, float pauseSpinSeconds)
        {
            float safePause = float.IsNaN(pauseSpinSeconds) || float.IsInfinity(pauseSpinSeconds)
                ? 0f
                : Mathf.Max(0f, pauseSpinSeconds);

            _targetYawDegrees = DefaultYawDegrees;
            _targetPitchDegrees = DefaultPitchDegrees;
            _targetZoomFactor = DefaultZoomFactor;
            _autoSpinEnabled = true;
            _manualPauseTimer = safePause;

            if (snapImmediately || !Application.isPlaying)
            {
                _yawDegrees = _targetYawDegrees;
                _pitchDegrees = _targetPitchDegrees;
                _zoomFactor = _targetZoomFactor;
            }
            else
            {
                // Keep reset rotation on the shortest arc instead of unwinding accumulated spin revolutions.
                _yawDegrees = _targetYawDegrees + Mathf.DeltaAngle(_targetYawDegrees, _yawDegrees);
            }
        }

        public void RenderSingleFrame()
        {
            if (_stageCam == null || _renderTex == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return;
            }

            bool wasEnabled = _stageCam.enabled;
            bool ownedLights = BeginStageLights();
            _stageCam.enabled = true;
            try
            {
                _stageCam.Render();
            }
            finally
            {
                _stageCam.enabled = wasEnabled;
                if (ownedLights)
                {
                    EndStageLights();
                }
            }
        }

        private void Update()
        {
            if (!_stageVisible || _stageRoot == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_manualPauseTimer > 0f)
            {
                _manualPauseTimer = Mathf.Max(0f, _manualPauseTimer - dt);
            }
            else if (_autoSpinEnabled)
            {
                _targetYawDegrees += AutoSpinDegPerSec * dt;
            }

            float lerpRate = Mathf.Clamp01(dt * 8.5f);
            _yawDegrees = Mathf.LerpAngle(_yawDegrees, _targetYawDegrees, lerpRate);
            _pitchDegrees = Mathf.Lerp(_pitchDegrees, _targetPitchDegrees, lerpRate);
            _zoomFactor = Mathf.Lerp(_zoomFactor, _targetZoomFactor, lerpRate);

            float targetFlight = _flightMode ? 1f : 0f;
            float flightStep = FlightTransitionSeconds > 0.01f ? dt / FlightTransitionSeconds : 1f;
            _flightBlend = Mathf.MoveTowards(_flightBlend, targetFlight, flightStep);

            UpdateLegacyAnimation();
            AdvanceLegacyAnimationIfPaused(dt);
            ApplyMountTransform(Time.unscaledTime);
            ApplyCameraTransform();
            PushVfxState(dt);
        }

        private void PushVfxState(float dt)
        {
            if (_vfxController == null)
            {
                return;
            }

            bool windSimulated = _previewSpeedNorm > 0.08f;
            MountTravelMode mode = _flightMode ? MountTravelMode.Flight : MountTravelMode.GroundHover;
            _vfxController.SetShowcaseWindSimulated(windSimulated);
            _vfxController.SetState(true, mode, _flightBlend, _previewSpeedNorm, dt);
        }

        private void ApplyMountTransform(float unscaledTime)
        {
            if (_mountRoot == null)
            {
                return;
            }

            float eased = Mathf.SmoothStep(0f, 1f, _flightBlend);
            if (HoverVehicleMotionRules.IsHoverVehicle(_activeDef))
            {
                float hoverBaseY = Mathf.Lerp(GroundHoverY, FlightHoverY, eased);
                float glideY = HoverVehicleMotionRules.ComputeShowcaseGlideOffsetMeters(unscaledTime, _flightBlend);
                _mountRoot.localPosition = new Vector3(0f, hoverBaseY + glideY, 0f);
                _mountRoot.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
                return;
            }

            bool isGroundedMount = _activeDef != null && _activeDef.GroundHoverHeightMeters <= 0.01f;
            float baseY = Mathf.Lerp(isGroundedMount ? 0f : GroundHoverY, FlightHoverY, eased);
            float idleBreath = _previewSpeedNorm <= 0.08f ? Mathf.Sin(unscaledTime * 1.4f) * 0.02f : 0f;
            if (isGroundedMount)
            {
                idleBreath = _legacyAnim != null ? 0f : Mathf.Max(0f, idleBreath);
            }

            _mountRoot.localPosition = new Vector3(0f, baseY + idleBreath, 0f);
            _mountRoot.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
        }

        private float ResolveGroundBaseY()
        {
            bool isGroundedMount = !HoverVehicleMotionRules.IsHoverVehicle(_activeDef)
                && _activeDef != null
                && _activeDef.GroundHoverHeightMeters <= 0.01f;
            return isGroundedMount ? 0f : GroundHoverY;
        }

        private float GetActiveAspect()
        {
            if (_stageCam != null && _stageCam.aspect > 0.1f && !float.IsNaN(_stageCam.aspect) && !float.IsInfinity(_stageCam.aspect))
            {
                return _stageCam.aspect;
            }

            if (_renderTex != null && _renderTex.height > 0)
            {
                return _renderTex.width / (float)_renderTex.height;
            }

            return _viewportHeight > 0 ? _viewportWidth / (float)_viewportHeight : StageTextureWidth / (float)StageTextureHeight;
        }

        private void ApplyCameraTransform()
        {
            if (_stageCam == null || _stageRoot == null)
            {
                return;
            }

            float eased = Mathf.SmoothStep(0f, 1f, _flightBlend);
            float baseDist = Mathf.Lerp(_groundBaseCamDistance, _flightBaseCamDistance, eased);
            float effectiveDist = Mathf.Max(CameraNear + 0.5f, baseDist * _zoomFactor);
            float groundBaseY = ResolveGroundBaseY();
            float groundLookY = Mathf.Max(MinGroundLookY, (PedestalBottomY + groundBaseY + _fittedBoundsHeight) * 0.50f);
            float flightLookY = Mathf.Max(MinFlightLookY, (PedestalBottomY + FlightHoverY + _fittedBoundsHeight) * 0.50f);
            float lookY = Mathf.Lerp(groundLookY, flightLookY, eased);

            float pitchRad = _pitchDegrees * Mathf.Deg2Rad;
            float camY = lookY + Mathf.Sin(pitchRad) * effectiveDist;
            float camZ = Mathf.Cos(pitchRad) * effectiveDist;

            _stageCam.transform.localPosition = new Vector3(0f, camY, camZ);
            _stageCam.transform.LookAt(_stageRoot.transform.position + new Vector3(0f, lookY, 0f), Vector3.up);
        }

        private static float ComputeTopFitDistance(float rise, float rFront, float cosP, float sinP, float denom)
        {
            float dFront = (rise * cosP - rFront * sinP) / denom + rFront * cosP + rise * sinP;
            float dBack = (rise * cosP + rFront * sinP) / denom - rFront * cosP + rise * sinP;
            return Mathf.Max(dFront, dBack);
        }

        private void RecomputeAutoFrameDistances()
        {
            float halfFovRad = CameraFov * 0.5f * Mathf.Deg2Rad;
            float tanHalfVFov = Mathf.Tan(halfFovRad);
            float aspect = Mathf.Max(0.5f, GetActiveAspect());
            float tanHalfHFov = Mathf.Max(0.05f, tanHalfVFov * aspect);

            float pitchRad = DefaultPitchDegrees * Mathf.Deg2Rad;
            float cosP = Mathf.Cos(pitchRad);
            float sinP = Mathf.Sin(pitchRad);

            float groundBaseY = ResolveGroundBaseY();
            float groundLookY = Mathf.Max(MinGroundLookY, (PedestalBottomY + groundBaseY + _fittedBoundsHeight) * 0.50f);
            float flightLookY = Mathf.Max(MinFlightLookY, (PedestalBottomY + FlightHoverY + _fittedBoundsHeight) * 0.50f);

            // Keep the closest edge of the obsidian pedestal skirt inside NDC -0.85 at default pitch.
            float groundDrop = groundLookY - PedestalBottomY;
            float flightDrop = flightLookY - PedestalBottomY;
            float pedDenom = TargetPedestalBottomNdc * tanHalfVFov;
            float distGroundPed = (groundDrop * cosP + PedestalSkirtRadius * sinP) / pedDenom
                + PedestalSkirtRadius * cosP - groundDrop * sinP;
            float distFlightPed = (flightDrop * cosP + PedestalSkirtRadius * sinP) / pedDenom
                + PedestalSkirtRadius * cosP - flightDrop * sinP;

            // Keep the highest rotated mount corner safely inside +0.85 NDC (checking front and back depth).
            float topDenom = TargetMountTopNdc * tanHalfVFov;
            float distGroundH = ComputeTopFitDistance(groundBaseY + _fittedBoundsHeight - groundLookY, _fittedDiagRadius, cosP, sinP, topDenom);
            float distFlightH = ComputeTopFitDistance(FlightHoverY + _fittedBoundsHeight - flightLookY, _fittedDiagRadius, cosP, sinP, topDenom);

            // Exact tangent-circle horizontal fit for rotated mount corners and pedestal skirt at real camera aspect.
            float invSideMount = 1f / (TargetMountSideNdc * tanHalfHFov);
            float invSidePed = 1f / (TargetPedestalSideNdc * tanHalfHFov);
            float distWidthMount = _fittedDiagRadius * Mathf.Sqrt(invSideMount * invSideMount + cosP * cosP);
            float distWidthPed = PedestalSkirtRadius * Mathf.Sqrt(invSidePed * invSidePed + cosP * cosP);
            float distWidth = Mathf.Max(distWidthMount, distWidthPed);

            _groundBaseCamDistance = Mathf.Clamp(Mathf.Max(Mathf.Max(distGroundH, distGroundPed), distWidth), MinBaseCamDistance, MaxGroundBaseCamDistance);
            _flightBaseCamDistance = Mathf.Clamp(Mathf.Max(Mathf.Max(distFlightH, distFlightPed), distWidth), _groundBaseCamDistance + MinFlightDistanceStep, MaxFlightBaseCamDistance);
        }

        private static void NormalizeViewportSize(int width, int height, out int targetW, out int targetH)
        {
            float scaleUp = Mathf.Max(MinTextureWidth / (float)width, MinTextureHeight / (float)height);
            float scaleDown = Mathf.Min(MaxTextureWidth / (float)width, MaxTextureHeight / (float)height);
            float scale = 1f;
            if (scaleUp > 1f)
            {
                scale = scaleUp;
            }
            else if (scaleDown < 1f)
            {
                scale = scaleDown;
            }

            int evenW = Mathf.RoundToInt(width * scale * 0.5f) * 2;
            int evenH = Mathf.RoundToInt(height * scale * 0.5f) * 2;
            targetW = Mathf.Clamp(evenW, MinTextureWidth, MaxTextureWidth);
            targetH = Mathf.Clamp(evenH, MinTextureHeight, MaxTextureHeight);
        }

        private void EnsureRenderTexture()
        {
            if (_renderTex != null)
            {
                return;
            }

            _renderTex = CreateRenderTexture(_viewportWidth, _viewportHeight);
        }

        private static RenderTexture CreateRenderTexture(int width, int height)
        {
            int safeW = Mathf.Clamp(width, MinTextureWidth, MaxTextureWidth);
            int safeH = Mathf.Clamp(height, MinTextureHeight, MaxTextureHeight);

            int msaa = 1;
            var d4 = new RenderTextureDescriptor(safeW, safeH, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 4
            };
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d4) == 4)
            {
                msaa = 4;
            }
            else
            {
                var d2 = new RenderTextureDescriptor(safeW, safeH, RenderTextureFormat.ARGB32, 24)
                {
                    msaaSamples = 2
                };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d2) == 2)
                {
                    msaa = 2;
                }
            }

            var desc = new RenderTextureDescriptor(safeW, safeH, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = msaa,
                useMipMap = false,
                autoGenerateMips = false
            };

            var rt = new RenderTexture(desc)
            {
                name = "MountShowcase3D_RT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            rt.Create();
            return rt;
        }

        private void BuildStudioRig()
        {
            _stageRoot = new GameObject("MountShowcase3DStageRoot");
            _stageRoot.transform.position = StageOrigin;

            BuildPedestal();

            var mountRootGo = new GameObject("MountShowcaseRootPivot");
            mountRootGo.transform.SetParent(_stageRoot.transform, false);
            mountRootGo.transform.localPosition = new Vector3(0f, GroundHoverY, 0f);
            _mountRoot = mountRootGo.transform;

            _vfxController = mountRootGo.AddComponent<MountVfxController>();

            // 4-point shadowless studio lighting rig (Key, Rim, Fill, and bottom Bounce attached to mount root).
            _keyLight = AddStageLight(_stageRoot.transform, "MountKeyLight", new Vector3(3.8f, 5.4f, 4.6f), new Color(1.00f, 0.94f, 0.86f), KeyLightIntensity, 28f);
            _rimLight = AddStageLight(_stageRoot.transform, "MountRimLight", new Vector3(-4.4f, 2.8f, -3.8f), ResolveSoftRimColor(), RimLightIntensity, 28f);
            _fillLight = AddStageLight(_stageRoot.transform, "MountFillLight", new Vector3(4.2f, 1.8f, -2.4f), new Color(0.88f, 0.84f, 0.78f), FillLightIntensity, 24f);
            _pedestalGlowLight = AddStageLight(_mountRoot, "MountPedestalGlowLight", new Vector3(0.0f, 0.22f, 0.0f), ResolveBounceColor(), BounceLightBaseIntensity, BounceLightRange);

            var camGo = new GameObject("MountShowcase3DStageCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = CameraFov;
            _stageCam.nearClipPlane = CameraNear;
            _stageCam.farClipPlane = CameraFar;
            _stageCam.targetTexture = _renderTex;
            _stageCam.aspect = _renderTex != null && _renderTex.height > 0
                ? _renderTex.width / (float)_renderTex.height
                : _viewportWidth / (float)_viewportHeight;
            _stageCam.allowHDR = false;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;

            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderShadows = false;
            Ui3DStageIsolation.IsolateCamera(_stageCam);
            _stageCam.enabled = false;

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            RecomputeAutoFrameDistances();
            ApplyMountTransform(0f);
            ApplyCameraTransform();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _stageRoot.SetActive(false);
        }

        private void BuildPedestal()
        {
            var pedestalRoot = new GameObject("MountObsidianPedestal");
            pedestalRoot.transform.SetParent(_stageRoot.transform, false);

            // Low beveled matte obsidian cylindrical plinth (top face at local Y = 0.0m).
            Vector2[] profile =
            {
                new Vector2(0.0f, PedestalBottomY),
                new Vector2(PedestalSkirtRadius, PedestalBottomY),
                new Vector2(PedestalSkirtRadius, -0.115f),
                new Vector2(PedestalTopRadius, -0.105f),
                new Vector2(PedestalTopRadius, -0.024f),
                new Vector2(PedestalTopRadius - 0.055f, 0.0f),
                new Vector2(0.0f, 0.0f)
            };

            Mesh plinthMesh = BuildLatheMesh("ObsidianPedestalMesh", profile, 64);
            _stageMeshes.Add(plinthMesh);

            Material obsidianMat = CreateLitMaterial(
                "ObsidianPedestalMat",
                new Color(0.05f, 0.05f, 0.05f, 1f),
                metallic: 0.35f,
                smoothness: 0.34f,
                emissionColor: Color.black);
            _stageMaterials.Add(obsidianMat);
            CreateStageMeshObject("PlinthBody", pedestalRoot.transform, plinthMesh, obsidianMat);

            // Thin champagne-gold rim ring along the upper bevel edge.
            Mesh goldRimMesh = BuildTorusMesh("ObsidianPedestalGoldRimMesh", PedestalRimMajorRadius, PedestalRimMinorRadius, 64, 12);
            _stageMeshes.Add(goldRimMesh);

            Material goldMat = CreateLitMaterial(
                "ObsidianPedestalGoldRimMat",
                new Color(0.831f, 0.686f, 0.216f, 1f),
                metallic: 0.86f,
                smoothness: 0.72f,
                emissionColor: new Color(0.24f, 0.19f, 0.05f, 1f));
            _stageMaterials.Add(goldMat);
            var goldRimGo = CreateStageMeshObject("ChampagneGoldRim", pedestalRoot.transform, goldRimMesh, goldMat);
            goldRimGo.transform.localPosition = new Vector3(0f, -0.006f, 0f);

            // Subtle inner accent ring tinted softly by the active mount's PrimaryColor.
            Mesh innerAccentMesh = BuildTorusMesh("ObsidianPedestalAccentMesh", PedestalAccentMajorRadius, PedestalAccentMinorRadius, 64, 8);
            _stageMeshes.Add(innerAccentMesh);

            _innerAccentMat = CreateLitMaterial(
                "ObsidianPedestalAccentMat",
                new Color(0.18f, 0.18f, 0.18f, 1f),
                metallic: 0.55f,
                smoothness: 0.62f,
                emissionColor: _activePrimaryColor * 0.32f);
            _stageMaterials.Add(_innerAccentMat);
            var innerRingGo = CreateStageMeshObject("InnerAccentRing", pedestalRoot.transform, innerAccentMesh, _innerAccentMat);
            innerRingGo.transform.localPosition = new Vector3(0f, 0.002f, 0f);
        }

        private static GameObject CreateStageMeshObject(string objName, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static Material CreateLitMaterial(string matName, Color albedo, float metallic, float smoothness, Color emissionColor)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Universal Render Pipeline/Unlit");

            var mat = new Material(shader)
            {
                name = matName
            };

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (emissionColor.maxColorComponent > 0.001f && mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionColor);
                mat.EnableKeyword("_EMISSION");
            }

            return mat;
        }

        private static Mesh BuildLatheMesh(string meshName, Vector2[] profile, int radialSegments)
        {
            int segs = Mathf.Max(12, radialSegments);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Build each profile ring segment with dedicated flat/bevel face normals so edges stay crisp.
            for (int p = 0; p < profile.Length - 1; p++)
            {
                Vector2 a = profile[p];
                Vector2 b = profile[p + 1];
                Vector2 edge = b - a;
                if (edge.sqrMagnitude < 1e-8f)
                {
                    continue;
                }

                // Outward normal for clockwise bottom->outer->top profile in (radius, y).
                Vector2 normal2D = new Vector2(edge.y, -edge.x).normalized;
                int baseIndex = vertices.Count;

                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float angle = u * Mathf.PI * 2f;
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);

                    Vector3 n = new Vector3(cos * normal2D.x, normal2D.y, sin * normal2D.x).normalized;

                    vertices.Add(new Vector3(cos * a.x, a.y, sin * a.x));
                    normals.Add(n);
                    uvs.Add(new Vector2(u, p / (float)(profile.Length - 1)));

                    vertices.Add(new Vector3(cos * b.x, b.y, sin * b.x));
                    normals.Add(n);
                    uvs.Add(new Vector2(u, (p + 1) / (float)(profile.Length - 1)));
                }

                for (int i = 0; i < segs; i++)
                {
                    int i0 = baseIndex + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;

                    triangles.Add(i0);
                    triangles.Add(i1);
                    triangles.Add(i2);

                    triangles.Add(i1);
                    triangles.Add(i3);
                    triangles.Add(i2);
                }
            }

            var mesh = new Mesh
            {
                name = meshName
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildTorusMesh(string meshName, float majorRadius, float minorRadius, int majorSegments, int minorSegments)
        {
            int maj = Mathf.Max(16, majorSegments);
            int min = Mathf.Max(6, minorSegments);
            int vertCount = (maj + 1) * (min + 1);

            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var triangles = new int[maj * min * 6];

            int v = 0;
            for (int i = 0; i <= maj; i++)
            {
                float u = i / (float)maj;
                float phi = u * Mathf.PI * 2f;
                float cosPhi = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);
                Vector3 center = new Vector3(cosPhi * majorRadius, 0f, sinPhi * majorRadius);

                for (int j = 0; j <= min; j++)
                {
                    float w = j / (float)min;
                    float theta = w * Mathf.PI * 2f;
                    float cosTheta = Mathf.Cos(theta);
                    float sinTheta = Mathf.Sin(theta);

                    Vector3 n = new Vector3(cosPhi * cosTheta, sinTheta, sinPhi * cosTheta);
                    vertices[v] = center + n * minorRadius;
                    normals[v] = n;
                    uvs[v] = new Vector2(u, w);
                    v++;
                }
            }

            int t = 0;
            int stride = min + 1;
            for (int i = 0; i < maj; i++)
            {
                for (int j = 0; j < min; j++)
                {
                    int i0 = i * stride + j;
                    int i1 = i0 + 1;
                    int i2 = (i + 1) * stride + j;
                    int i3 = i2 + 1;

                    triangles[t++] = i0;
                    triangles[t++] = i1;
                    triangles[t++] = i2;

                    triangles[t++] = i1;
                    triangles[t++] = i3;
                    triangles[t++] = i2;
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                vertices = vertices,
                normals = normals,
                uv = uvs,
                triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Light AddStageLight(Transform parent, string lightName, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            Ui3DStageIsolation.IsolateLight(l);
            return l;
        }

        private Color ResolveSoftRimColor()
        {
            return Color.Lerp(new Color(0.76f, 0.80f, 0.86f, 1f), _activePrimaryColor, 0.38f);
        }

        private Color ResolveBounceColor()
        {
            return Color.Lerp(new Color(0.24f, 0.24f, 0.26f, 1f), _activePrimaryColor, 0.78f);
        }

        private void UpdateStageAccentVisuals()
        {
            if (_rimLight != null)
            {
                _rimLight.color = ResolveSoftRimColor();
                _rimLight.intensity = RimLightIntensity;
            }

            if (_pedestalGlowLight != null)
            {
                _pedestalGlowLight.color = ResolveBounceColor();
                _pedestalGlowLight.intensity = BounceLightBaseIntensity;
            }

            if (_innerAccentMat != null)
            {
                Color baseCol = Color.Lerp(new Color(0.14f, 0.14f, 0.14f, 1f), _activePrimaryColor, 0.55f);
                Color emCol = _activePrimaryColor * 0.35f;
                if (_innerAccentMat.HasProperty("_BaseColor")) _innerAccentMat.SetColor("_BaseColor", baseCol);
                if (_innerAccentMat.HasProperty("_Color")) _innerAccentMat.SetColor("_Color", baseCol);
                if (_innerAccentMat.HasProperty("_EmissionColor"))
                {
                    _innerAccentMat.SetColor("_EmissionColor", emCol);
                    _innerAccentMat.EnableKeyword("_EMISSION");
                }
            }
        }

        private void LoadMountModel(MountDefinition def, MountVfxProfile profile)
        {
            ClearMountModel();

            if (_mountRoot == null || def == null)
            {
                return;
            }

            bool usedFallback = false;
            GameObject prefab = !string.IsNullOrEmpty(def.ModelResourcePath)
                ? Resources.Load<GameObject>(def.ModelResourcePath)
                : null;

            if (prefab == null && !string.IsNullOrEmpty(def.FallbackModelResourcePath))
            {
                prefab = Resources.Load<GameObject>(def.FallbackModelResourcePath);
                usedFallback = prefab != null;
            }

            if (prefab != null)
            {
                _modelInstance = Instantiate(prefab, _mountRoot, false);
                _modelInstance.name = "MountShowcaseModelVisual";
                _modelInstance.transform.localPosition = Vector3.zero;
                _modelInstance.transform.localRotation = Quaternion.identity;

                float baseScale = usedFallback && def.FallbackModelScale > 0.01f ? def.FallbackModelScale : 1f;
                _modelInstance.transform.localScale = Vector3.one * baseScale;

                StripPhysicsComponents(_modelInstance);
                DisableShadowsRecursively(_modelInstance);
                FitAndCenterModel(_modelInstance, _mountRoot);
                CacheLegacyAnimations(_modelInstance);
            }
            else if (MissingModelWarnings.Add(def.Id))
            {
                Debug.LogWarning("[MountShowcase3DStage] No model prefab found for mount '" + def.Id
                    + "' (tried '" + def.ModelResourcePath + "' and '" + def.FallbackModelResourcePath + "').");
            }

            if (_vfxController != null)
            {
                Transform modelTr = _modelInstance != null ? _modelInstance.transform : null;
                _vfxController.Configure(def, profile, _mountRoot, modelTr, _pedestalGlowLight);
            }

            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
        }

        private void FitAndCenterModel(GameObject modelGo, Transform pivot)
        {
            _fittedBoundsHeight = 1.85f;
            _fittedDiagRadius = 2.00f;

            if (!TryMeasureBoundsInPivotSpace(modelGo, pivot, out Bounds bounds))
            {
                return;
            }

            float maxExtent = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (maxExtent > MaxMountExtentMeters && maxExtent > 0.001f)
            {
                float factor = MaxMountExtentMeters / maxExtent;
                modelGo.transform.localScale *= factor;
                if (!TryMeasureBoundsInPivotSpace(modelGo, pivot, out bounds))
                {
                    return;
                }
            }

            // Center horizontally (X/Z) over the pedestal and rest the lowest point at pivot local Y = 0.
            Vector3 offset = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            modelGo.transform.localPosition += offset;

            float halfX = bounds.size.x * 0.5f;
            float halfZ = bounds.size.z * 0.5f;
            _fittedBoundsHeight = Mathf.Clamp(bounds.size.y, 0.80f, MaxMountExtentMeters);
            _fittedDiagRadius = Mathf.Clamp(Mathf.Sqrt(halfX * halfX + halfZ * halfZ), 0.85f, MaxMountExtentMeters * 0.72f);
        }

        private static bool TryMeasureBoundsInPivotSpace(GameObject modelGo, Transform pivot, out Bounds result)
        {
            return PlanetDiscover.Presentation.Mounts.MountBoundsUtility.TryMeasureBoundsInSpace(modelGo, pivot, out result);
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
                DestroySmart(colliders[i]);
            }

            Rigidbody[] bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] == null) continue;
                DestroySmart(bodies[i]);
            }
        }

        private static void DisableShadowsRecursively(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                renderers[i].receiveShadows = false;
            }
        }

        private void CacheLegacyAnimations(GameObject modelGo)
        {
            _legacyAnim = modelGo.GetComponentInChildren<Animation>(true);
            _legacyIdleClip = string.Empty;
            _legacyMoveClip = string.Empty;
            _legacyFlyClip = string.Empty;
            _activeLegacyClipName = string.Empty;
            _legacyClipNeedsReplay = false;

            if (_legacyAnim == null)
            {
                return;
            }

            _legacyAnim.playAutomatically = false;
            _legacyAnim.enabled = true;
            _legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;
            _legacyClipNeedsReplay = true;

            foreach (AnimationState state in _legacyAnim)
            {
                if (state == null || state.clip == null || string.IsNullOrEmpty(state.name)) continue;
                string lower = state.name.ToLowerInvariant();
                state.wrapMode = WrapMode.Loop;
                if (string.IsNullOrEmpty(_legacyIdleClip) && lower.Contains("idle"))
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
                else if (string.IsNullOrEmpty(_legacyIdleClip) && (lower.Contains("stand") || lower.Contains("hover")))
                {
                    _legacyIdleClip = state.name;
                }
            }

            if (string.IsNullOrEmpty(_legacyIdleClip) && _legacyAnim.clip != null)
            {
                _legacyIdleClip = _legacyAnim.clip.name;
            }
        }

        private string ResolveDesiredLegacyClip(bool moving)
        {
            if (_flightMode && !string.IsNullOrEmpty(_legacyFlyClip))
            {
                return _legacyFlyClip;
            }

            if (moving && !string.IsNullOrEmpty(_legacyMoveClip))
            {
                return _legacyMoveClip;
            }

            if (!string.IsNullOrEmpty(_legacyIdleClip))
            {
                return _legacyIdleClip;
            }

            if (!string.IsNullOrEmpty(_legacyMoveClip))
            {
                return _legacyMoveClip;
            }

            if (!string.IsNullOrEmpty(_legacyFlyClip))
            {
                return _legacyFlyClip;
            }

            return string.Empty;
        }

        private void UpdateLegacyAnimation(bool forceReplay = false)
        {
            if (_legacyAnim == null)
            {
                _legacyClipNeedsReplay = false;
                return;
            }

            _legacyAnim.enabled = true;
            _legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;

            bool moving = _previewSpeedNorm > 0.08f;
            string desired = ResolveDesiredLegacyClip(moving);
            if (string.IsNullOrEmpty(desired))
            {
                _legacyClipNeedsReplay = false;
                return;
            }

            float targetSpeed = moving ? Mathf.Lerp(0.9f, 1.35f, _previewSpeedNorm) : 1f;
            AnimationState state = _legacyAnim[desired];
            if (state != null)
            {
                state.wrapMode = WrapMode.Loop;
                state.speed = targetSpeed;
            }

            if (_stageRoot == null || !_stageRoot.activeInHierarchy || !_legacyAnim.gameObject.activeInHierarchy)
            {
                _legacyClipNeedsReplay = true;
                return;
            }

            bool isPlaying = _legacyAnim.IsPlaying(desired) && (state == null || state.enabled);
            bool clipChanged = !string.Equals(_activeLegacyClipName, desired, StringComparison.Ordinal);
            bool pausedTimeScale = Application.isPlaying && Time.timeScale <= 0.0001f;

            if (!forceReplay && !_legacyClipNeedsReplay && !clipChanged && isPlaying)
            {
                if (pausedTimeScale && state != null && state.weight < 0.999f)
                {
                    float savedTime = state.time;
                    _legacyAnim.Play(desired);
                    state.time = savedTime;
                    state.enabled = true;
                    state.wrapMode = WrapMode.Loop;
                    state.weight = 1f;
                    state.speed = targetSpeed;
                    _legacyAnim.Sample();
                }

                return;
            }

            bool wasOtherClipPlaying = clipChanged
                && !string.IsNullOrEmpty(_activeLegacyClipName)
                && _legacyAnim.IsPlaying(_activeLegacyClipName);
            bool shouldCrossFade = Application.isPlaying
                && !pausedTimeScale
                && clipChanged
                && wasOtherClipPlaying
                && !forceReplay
                && !_legacyClipNeedsReplay;

            _legacyClipNeedsReplay = false;
            _activeLegacyClipName = desired;

            if (shouldCrossFade)
            {
                _legacyAnim.CrossFade(desired, 0.2f);
                if (state != null)
                {
                    state.enabled = true;
                    state.wrapMode = WrapMode.Loop;
                    state.speed = targetSpeed;
                }
            }
            else
            {
                _legacyAnim.Play(desired);
                if (state != null)
                {
                    state.enabled = true;
                    state.wrapMode = WrapMode.Loop;
                    state.weight = 1f;
                    state.speed = targetSpeed;
                }

                _legacyAnim.Sample();
            }
        }

        private void AdvanceLegacyAnimationIfPaused(float dt)
        {
            if (Time.timeScale > 0.0001f || dt <= 0f || _legacyAnim == null || string.IsNullOrEmpty(_activeLegacyClipName))
            {
                return;
            }

            if (_stageRoot == null || !_stageRoot.activeInHierarchy || !_legacyAnim.gameObject.activeInHierarchy)
            {
                _legacyClipNeedsReplay = true;
                return;
            }

            AnimationState state = _legacyAnim[_activeLegacyClipName];
            if (state == null)
            {
                return;
            }

            float length = state.length;
            if (length <= 0.0001f)
            {
                return;
            }

            state.enabled = true;
            state.wrapMode = WrapMode.Loop;
            state.weight = 1f;
            state.time = Mathf.Repeat(state.time + dt * state.speed, length);
            _legacyAnim.Sample();
        }

        private bool BeginStageLights()
        {
            if (_stageLightsActive)
            {
                return false;
            }

            _stageLightsActive = true;
            _savedFogEnabled = RenderSettings.fog;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientSky = RenderSettings.ambientSkyColor;
            _savedAmbientEquator = RenderSettings.ambientEquatorColor;
            _savedAmbientGround = RenderSettings.ambientGroundColor;
            _savedAmbientIntensity = RenderSettings.ambientIntensity;
            _savedSkybox = RenderSettings.skybox;
            _savedReflMode = RenderSettings.defaultReflectionMode;
            _savedReflTex = RenderSettings.customReflectionTexture;
            _savedReflIntensity = RenderSettings.reflectionIntensity;

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.175f, 0.165f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.098f, 0.095f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.038f, 0.036f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Vfx.HangarShipStudioEnvironment.GetOrCreateHangarStudioCubemap();
            RenderSettings.reflectionIntensity = StudioReflectionIntensity;
            _suppressedSceneLights.Clear();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);

            var sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light l = sceneLights[i];
                if (l == null || !l.enabled) continue;
                if (_stageRoot != null && l.transform.IsChildOf(_stageRoot.transform)) continue;
                l.enabled = false;
                _suppressedSceneLights.Add(l);
            }

            return true;
        }

        private void EndStageLights()
        {
            if (!_stageLightsActive)
            {
                return;
            }

            _stageLightsActive = false;
            RenderSettings.fog = _savedFogEnabled;
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientSkyColor = _savedAmbientSky;
            RenderSettings.ambientEquatorColor = _savedAmbientEquator;
            RenderSettings.ambientGroundColor = _savedAmbientGround;
            RenderSettings.ambientIntensity = _savedAmbientIntensity;
            RenderSettings.skybox = _savedSkybox;
            RenderSettings.defaultReflectionMode = _savedReflMode;
            RenderSettings.customReflectionTexture = _savedReflTex;
            RenderSettings.reflectionIntensity = _savedReflIntensity;

            for (int i = 0; i < _suppressedSceneLights.Count; i++)
            {
                if (_suppressedSceneLights[i] != null)
                {
                    _suppressedSceneLights[i].enabled = true;
                }
            }

            _suppressedSceneLights.Clear();
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
            {
                BeginStageLights();
            }
            else
            {
                Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera(cam, _stageCam);
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
            {
                EndStageLights();
            }
        }

        private void ClearMountModel()
        {
            if (_vfxController != null)
            {
                _vfxController.Clear();
            }

            _legacyAnim = null;
            _legacyIdleClip = string.Empty;
            _legacyMoveClip = string.Empty;
            _legacyFlyClip = string.Empty;
            _activeLegacyClipName = string.Empty;
            _legacyClipNeedsReplay = false;

            if (_modelInstance != null)
            {
                DestroySmart(_modelInstance);
                _modelInstance = null;
            }
        }

        private void OnDisable()
        {
            EndStageLights();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            EndStageLights();
            ClearMountModel();

            for (int i = 0; i < _stageMaterials.Count; i++)
            {
                if (_stageMaterials[i] != null)
                {
                    DestroySmart(_stageMaterials[i]);
                }
            }
            _stageMaterials.Clear();
            _innerAccentMat = null;

            for (int i = 0; i < _stageMeshes.Count; i++)
            {
                if (_stageMeshes[i] != null)
                {
                    DestroySmart(_stageMeshes[i]);
                }
            }
            _stageMeshes.Clear();

            if (_stageRoot != null)
            {
                DestroySmart(_stageRoot);
                _stageRoot = null;
            }

            if (_renderTex != null)
            {
                _renderTex.Release();
                DestroySmart(_renderTex);
                _renderTex = null;
            }
        }

        private static void DestroySmart(UnityEngine.Object obj)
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
    }
}
