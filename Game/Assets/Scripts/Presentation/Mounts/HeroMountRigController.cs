using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Controlador de cena da montaria Dual-Mode ANU anexado ao GameObject do heroi.
    /// Gerencia atalhos [F7]/[F8], carga plug-and-play de modelos 3D (com fallback real),
    /// animacao de hover/voo/inclinacao, assento sem conflito com ModularAvatarEquipmentAssembler,
    /// luz antigravidade sutil, audio seguro e ciclo de vida do MountHudOverlay.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class HeroMountRigController : MonoBehaviour
    {
        private const string MountPivotName = "MountVisualPivot";
        private const string MountModelName = "MountModelVisual";
        private const string MountSeatName = "MountSeat";
        private const string MountLightName = "MountAntiGravLight";
        private const string MountAudioName = "MountAudioSource";
        private const string MountLoopAudioName = "MountLoopAudioSource";
        private const string RiderOffsetPivotName = "MountRiderOffsetPivot";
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
        private const float AntiGravLightBaseIntensity = 1.4f;
        private const float AntiGravLightRange = 4.2f;
        private const float MaxBoundsLiftClamp = 1.5f;
        private const float TeleportIgnoreDistanceSq = 225f;

        private const float MinMoveSpeedForLocomotionSfx = 0.35f;
        private const float SignatureCooldownSeconds = 1.25f;
        private const float SignatureSummonVolumeScale = 0.42f;
        private const float SignatureEquipVolumeScale = 0.38f;
        private const float DashBoostCooldownSeconds = 2.4f;
        private const float DashBoostAccelThreshold = 14.0f;
        private const float DashBoostSpeedNormThreshold = 0.75f;
        private const float LoopBaseVolumeGround = 0.08f;
        private const float LoopSpeedBonusGround = 0.14f;
        private const float LoopBaseVolumeFlight = 0.18f;
        private const float LoopSpeedBonusFlight = 0.20f;
        private const float LoopVolumeLerpSpeed = 6.0f;
        private const float LoopFadeOutSpeed = 2.5f;

        private const string WarningIconResourcePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_warning";
        private const string LockIconResourcePath = "Textures/UI/AureaNexo/icon_aurea_lock";

        private static readonly Color AntiGravSapphireColor = new Color(0.24f, 0.72f, 1.0f, 1.0f);
        private static readonly Dictionary<string, AudioClip> SfxCache =
            new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Texture2D> ToastIconCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly HashSet<string> MissingModelWarnings =
            new HashSet<string>(StringComparer.Ordinal);

        private GameSession _session;
        private GameSession _subscribedSession;
        private CombatFloatingFeedbackController _feedbackController;
        private string _sceneName = string.Empty;
        private bool _isMounted;
        private MountTravelMode _activeMode = MountTravelMode.GroundHover;
        private string _fallbackEquippedMountId = MountCatalog.DefaultStarterMountId;
        private string _loadedMountId = string.Empty;
        private MountDefinition _activeDefinition = MountCatalog.GetOrDefault(MountCatalog.DefaultStarterMountId);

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
        private float _nextSignatureSfxTime = -10f;
        private float _locomotionStepTimer;
        private float _dashBoostCooldown;

        private Transform _mountVisualPivot;
        private GameObject _mountModelInstance;
        private Transform _mountSeat;
        private Light _antiGravLight;
        private MountVfxController _vfxController;
        private AudioSource _audioSource;
        private AudioSource _loopAudioSource;
        private MountHudOverlay _hudOverlay;
        private HeroAnimationController _heroAnim;

        // Rider offset wrapper (Case A: avoids fighting ModularAvatarEquipmentAssembler._visualRoot.localPosition.y).
        private Transform _riderOffsetPivot;
        private Transform _wrappedVisualChild;
        private int _wrappedOriginalSiblingIndex;
        private Quaternion _wrappedOriginalLocalRot = Quaternion.identity;
        private Vector3 _wrappedOriginalLocalScale = Vector3.one;
        private bool _hasWrappedVisual;

        // Fallback rider offset (Case B: Animator sits directly on hero root).
        private Transform _fallbackHipsBone;
        private Vector3 _fallbackLastWrittenLocalPos;
        private Vector3 _fallbackLastAppliedLocalDelta;
        private bool _hasFallbackHipsDelta;

        // Optional creature rig animation state.
        private Animation _mountLegacyAnim;
        private string _legacyIdleClip = string.Empty;
        private string _legacyMoveClip = string.Empty;
        private string _legacyFlyClip = string.Empty;
        private Animator _mountAnimator;
        private bool _mountAnimHasSpeed;
        private bool _mountAnimHasMoveSpeed;
        private bool _mountAnimHasIsMoving;
        private bool _mountAnimHasIsFlying;
        private bool _mountAnimHasFly;
        private string _activeLegacyClipName = string.Empty;

        public bool IsMounted => _isMounted;
        public MountTravelMode ActiveMode => _activeMode;
        public float CurrentSpeedMetersPerSec =>
            _isMounted ? MountCatalog.ResolveSpeedMetersPerSec(_activeDefinition, _activeMode) : 0f;
        public float CurrentHoverHeightMeters => _isMounted ? _currentHoverHeight : 0f;
        public float MeasuredPlanarSpeedMetersPerSec => _measuredPlanarSpeed;
        public MountDefinition ActiveDefinition => _activeDefinition;
        public string SceneName => _sceneName;
        public GameSession Session => _session;

        public static HeroMountRigController AttachOrGet(GameObject heroGo, GameSession session, string sceneName)
        {
            if (heroGo == null)
            {
                return null;
            }

            var controller = heroGo.GetComponent<HeroMountRigController>();
            if (controller == null)
            {
                controller = heroGo.AddComponent<HeroMountRigController>();
            }

            controller.Configure(session, sceneName);
            return controller;
        }

        public bool ToggleMount()
        {
            string activeScene = ResolveSceneName();
            if (!_isMounted && !MountCatalog.IsMountAllowedInScene(activeScene))
            {
                PlaySfx(MountAudioCatalog.Blocked, null, 0.55f);
                return false;
            }

            bool targetMounted = !_isMounted;
            if (_session != null)
            {
                if (!_session.SetMounted(targetMounted, activeScene))
                {
                    // OnMountActionBlocked already triggers HandleMountActionBlocked (SFX, toast, HUD refresh).
                    return false;
                }

                ApplyMountVisualState(_session.IsMounted, _session.ActiveMountMode, _session.EquippedMountId, playSfx: true);
            }
            else
            {
                MountTravelMode nextMode = targetMounted ? MountTravelMode.GroundHover : MountTravelMode.GroundHover;
                ApplyMountVisualState(targetMounted, nextMode, GetEquippedMountId(), playSfx: true);
            }

            return true;
        }

        public bool ToggleTravelMode()
        {
            if (!_isMounted)
            {
                return false;
            }

            MountTravelMode nextMode;
            if (_session != null)
            {
                if (!_session.ToggleMountTravelMode())
                {
                    return false;
                }

                nextMode = _session.ActiveMountMode;
            }
            else
            {
                nextMode = _activeMode == MountTravelMode.GroundHover
                    ? MountTravelMode.Flight
                    : MountTravelMode.GroundHover;
            }

            ApplyMountVisualState(true, nextMode, GetEquippedMountId(), playSfx: true);
            return true;
        }

        public bool EquipAndRefresh(string mountId)
        {
            MountDefinition def = MountCatalog.Get(mountId);
            if (def == null)
            {
                return false;
            }

            if (_session != null)
            {
                if (!_session.EquipMount(def.Id))
                {
                    return false;
                }
            }
            else
            {
                _fallbackEquippedMountId = def.Id;
            }

            _activeDefinition = def;
            if (_isMounted)
            {
                EnsureMountModelLoaded(def, forceReload: true);
                _hoverHeightVelocity = 0f;
                UpdateMountTransformImmediate();
                ApplyRiderSeatOffset();
                SyncHeroAnimationPose();
                UpdateCreatureAnimation(0f);
            }

            PlaySfx(MountAudioCatalog.Equip, null, 0.70f);
            TryPlayFamilySignature(def.Id, SignatureEquipVolumeScale);
            RefreshHud();
            return true;
        }

        public void ForceDismount()
        {
            if (_session != null && _session.IsMounted)
            {
                _session.SetMounted(false, ResolveSceneName());
            }

            ApplyMountVisualState(false, MountTravelMode.GroundHover, GetEquippedMountId(), playSfx: false);
        }

        private void Awake()
        {
            EnsureSubObjects();
            CacheHeroAnimator();
        }

        private void Start()
        {
            if (string.IsNullOrEmpty(_sceneName))
            {
                _sceneName = ResolveSceneName();
            }

            SyncFromSession(playSfxOnChange: false);
            EnsureHudAttached();
            RefreshHud();
        }

        private void Update()
        {
            _session?.StepMountCombatLock(Time.deltaTime);
            SyncFromSession(playSfxOnChange: false);

            var kb = Keyboard.current;
            if (kb != null && !IsHotkeyBlocked())
            {
                if (kb.f7Key.wasPressedThisFrame)
                {
                    ToggleMount();
                }
                else if (kb.f8Key.wasPressedThisFrame && _isMounted)
                {
                    ToggleTravelMode();
                }
            }

            if (!_isMounted)
            {
                _hasMotionSample = false;
                _measuredPlanarSpeed = 0f;
                FadeOutAndStopLoopAudio(Time.unscaledDeltaTime);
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
            if (!_isMounted)
            {
                return;
            }

            // Re-apply rider offset after Animator and HeroAnimationController.LateUpdate run.
            ApplyRiderSeatOffset();
        }

        private void OnEnable()
        {
            BindSessionEvents(_session);
        }

        private void OnDisable()
        {
            UnsubscribeSessionEvents();
            StopLoopAudioImmediate();
        }

        private void OnDestroy()
        {
            UnsubscribeSessionEvents();
            StopLoopAudioImmediate();

            if (_isMounted)
            {
                RestoreRiderVisual();
                SyncHeroAnimationPose(mountedOverride: false, flightOverride: false);
                if (_session != null && _session.IsMounted)
                {
                    _session.SetMounted(false, _sceneName);
                }
            }

            ClearMountModel();
            _vfxController?.Clear();
            if (_antiGravLight != null)
            {
                _antiGravLight.enabled = false;
            }
        }

        private void Configure(GameSession session, string sceneName)
        {
            _session = session;
            BindSessionEvents(_session);
            _sceneName = string.IsNullOrWhiteSpace(sceneName)
                ? ResolveSceneName()
                : sceneName.Trim();

            EnsureSubObjects();
            CacheHeroAnimator();
            _activeDefinition = MountCatalog.GetOrDefault(GetEquippedMountId());

            if (!MountCatalog.IsMountAllowedInScene(_sceneName))
            {
                ForceDismount();
            }
            else
            {
                SyncFromSession(playSfxOnChange: false);
            }

            EnsureHudAttached();
            RefreshHud();
        }

        private void BindSessionEvents(GameSession session)
        {
            if (ReferenceEquals(_subscribedSession, session))
            {
                return;
            }

            UnsubscribeSessionEvents();
            if (session == null)
            {
                return;
            }

            session.OnKnockedOffMount += HandleKnockedOffMount;
            session.OnMountActionBlocked += HandleMountActionBlocked;
            _subscribedSession = session;
        }

        private void UnsubscribeSessionEvents()
        {
            if (_subscribedSession == null)
            {
                return;
            }

            _subscribedSession.OnKnockedOffMount -= HandleKnockedOffMount;
            _subscribedSession.OnMountActionBlocked -= HandleMountActionBlocked;
            _subscribedSession = null;
        }

        private void HandleKnockedOffMount(int damage, int maxHp, float chance01)
        {
            ApplyMountVisualState(false, MountTravelMode.GroundHover, GetEquippedMountId(), playSfx: false);
            PlaySfx(MountAudioCatalog.Dismiss, null, 0.75f);
            PlaySfx(MountAudioCatalog.Blocked, null, 0.55f);

            CacheHeroAnimator();
            if (_heroAnim != null)
            {
                _heroAnim.TriggerTimedHitReact(transform.position + transform.forward, 0.42f);
            }

            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            int chancePct = MountCombatRules.ToWholePercent(chance01);
            string toastMessage = MountLocalization.FormatLang(
                lang,
                "mount.msg.knocked_off",
                "Derrubado da montaria! ({0}% de chance pelo dano recebido)",
                "Knocked off your mount! ({0}% chance from damage taken)",
                chancePct);
            ShowMountToast(toastMessage, CombatFeedbackStyle.AchievementToast, 3.0f, LoadToastIconCached(WarningIconResourcePath));
            RefreshHud();
        }

        private void HandleMountActionBlocked(MountBlockReason reason, float remainingSec)
        {
            PlaySfx(MountAudioCatalog.Blocked, null, 0.65f);

            if (reason == MountBlockReason.InCombat)
            {
                GameLanguage lang = LocalizationCatalog.ActiveLanguage;
                string toastMessage = remainingSec > 0.05f
                    ? MountLocalization.FormatLang(
                        lang,
                        "mount.msg.blocked_combat",
                        "Em combate: não é possível montar ({0}s)",
                        "In combat: cannot mount ({0}s)",
                        Mathf.CeilToInt(remainingSec))
                    : MountLocalization.Get(
                        lang,
                        "mount.msg.blocked_combat_now",
                        "Em combate: não é possível montar agora",
                        "In combat: cannot mount right now");
                ShowMountToast(toastMessage, CombatFeedbackStyle.AchievementToast, 2.4f, LoadToastIconCached(LockIconResourcePath));
            }

            RefreshHud();
        }

        private void ShowMountToast(string message, CombatFeedbackStyle style, float duration, Texture2D icon)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            if (_feedbackController == null)
            {
                _feedbackController = FindFirstObjectByType<CombatFloatingFeedbackController>();
            }

            if (_feedbackController != null)
            {
                _feedbackController.ShowToast(message, style, duration, icon);
            }
        }

        private static Texture2D LoadToastIconCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            Texture2D cached;
            if (ToastIconCache.TryGetValue(resourcePath, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D loaded = Resources.Load<Texture2D>(resourcePath);
            ToastIconCache[resourcePath] = loaded;
            return loaded;
        }

        private void SyncFromSession(bool playSfxOnChange)
        {
            if (_session == null)
            {
                return;
            }

            if (_session.IsMounted && !MountCatalog.IsMountAllowedInScene(ResolveSceneName()))
            {
                ForceDismount();
                return;
            }

            string equipped = _session.EquippedMountId;
            bool sessionMounted = _session.IsMounted;
            MountTravelMode sessionMode = _session.ActiveMountMode;

            if (sessionMounted != _isMounted
                || sessionMode != _activeMode
                || !string.Equals(equipped, _activeDefinition != null ? _activeDefinition.Id : string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                ApplyMountVisualState(sessionMounted, sessionMode, equipped, playSfxOnChange);
            }
        }

        private void ApplyMountVisualState(bool mounted, MountTravelMode mode, string mountId, bool playSfx)
        {
            bool wasMounted = _isMounted;
            MountTravelMode prevMode = _activeMode;
            MountDefinition def = MountCatalog.GetOrDefault(mountId);

            _isMounted = mounted;
            _activeMode = mounted ? mode : MountTravelMode.GroundHover;
            _activeDefinition = def;

            EnsureSubObjects();
            CacheHeroAnimator();

            if (mounted)
            {
                EnsureMountModelLoaded(def, forceReload: false);
                EnsureRiderVisualWrapped();

                if (!wasMounted)
                {
                    _currentHoverHeight = Mathf.Max(0f, def.GroundHoverHeightMeters);
                    _flightBlend = _activeMode == MountTravelMode.Flight ? 1f : 0f;
                    _hoverHeightVelocity = 0f;
                    _bobPhase = 0f;
                    _currentRollDeg = 0f;
                    _currentPitchDeg = 0f;
                    _smoothedYawRateDegPerSec = 0f;
                    _hasMotionSample = false;
                    _measuredPlanarSpeed = 0f;
                    _locomotionStepTimer = 0.28f;
                    _dashBoostCooldown = 0.60f;
                    if (_activeMode == MountTravelMode.Flight)
                    {
                        _currentHoverHeight = Mathf.Max(0f, def.FlightAltitudeMeters);
                    }
                }

                if (_mountVisualPivot != null)
                {
                    _mountVisualPivot.gameObject.SetActive(true);
                }

                if (_antiGravLight != null)
                {
                    MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                    _antiGravLight.color = ResolveMountLightColor(profile);
                    _antiGravLight.enabled = true;
                }

                UpdateMountTransformImmediate();
                ApplyRiderSeatOffset();
                SyncHeroAnimationPose(mountedOverride: true, flightOverride: _activeMode == MountTravelMode.Flight);
                UpdateCreatureAnimation(0f);

                float targetSpeed = Mathf.Max(1f, MountCatalog.ResolveSpeedMetersPerSec(def, _activeMode));
                float speedNorm = Mathf.Clamp01(_measuredPlanarSpeed / targetSpeed);
                _vfxController?.SetState(true, _activeMode, _flightBlend, speedNorm, 0f);
                UpdateMountLoopAudio(0f, speedNorm);

                if (playSfx)
                {
                    if (!wasMounted)
                    {
                        PlaySfx(MountAudioCatalog.Summon, null, 0.80f);
                        TryPlayFamilySignature(def.Id, SignatureSummonVolumeScale);
                    }
                    else if (prevMode != _activeMode)
                    {
                        if (_activeMode == MountTravelMode.Flight)
                        {
                            PlaySfx(MountAudioCatalog.ModeToAir, null, 0.72f);
                        }
                        else
                        {
                            PlaySfx(MountAudioCatalog.ModeToGround, null, 0.75f);
                        }
                    }
                }
            }
            else
            {
                _vfxController?.SetState(false, _activeMode, 0f, 0f, 0f);
                RestoreRiderVisual();
                SyncHeroAnimationPose(mountedOverride: false, flightOverride: false);

                if (_mountVisualPivot != null)
                {
                    _mountVisualPivot.gameObject.SetActive(false);
                }

                if (_antiGravLight != null)
                {
                    _antiGravLight.enabled = false;
                }

                _currentHoverHeight = 0f;
                _hoverHeightVelocity = 0f;
                _flightBlend = 0f;
                _currentRollDeg = 0f;
                _currentPitchDeg = 0f;
                _smoothedYawRateDegPerSec = 0f;
                _hasMotionSample = false;
                _measuredPlanarSpeed = 0f;
                _locomotionStepTimer = 0f;
                _dashBoostCooldown = 0f;

                if (!Application.isPlaying)
                {
                    StopLoopAudioImmediate();
                }

                if (playSfx && wasMounted)
                {
                    PlaySfx(MountAudioCatalog.Dismiss, null, 0.75f);
                }
            }

            RefreshHud();
        }

        private void UpdateMotionAndHover(float dt)
        {
            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(GetEquippedMountId());
            Vector3 worldPos = transform.position;
            float yawDeg = transform.eulerAngles.y;

            float prevMeasuredSpeed = _measuredPlanarSpeed;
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
                    prevMeasuredSpeed = 0f;
                    _smoothedYawRateDegPerSec = 0f;
                }
            }

            _lastWorldPos = worldPos;
            _lastYawDeg = yawDeg;
            _hasMotionSample = true;

            float targetFlightBlend = _activeMode == MountTravelMode.Flight ? 1f : 0f;
            float transitionTime = Mathf.Max(0.12f, def.TransitionSeconds);
            _flightBlend = Mathf.MoveTowards(_flightBlend, targetFlightBlend, dt / transitionTime);

            float targetHeight = MountCatalog.ResolveAltitudeMeters(def, _activeMode);
            float smoothTime = Mathf.Max(0.08f, transitionTime * 0.30f);
            _currentHoverHeight = Mathf.SmoothDamp(_currentHoverHeight, targetHeight, ref _hoverHeightVelocity, smoothTime, Mathf.Infinity, dt);

            float targetSpeed = Mathf.Max(1f, MountCatalog.ResolveSpeedMetersPerSec(def, _activeMode));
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

                float tiltLerp = 1f - Mathf.Exp(-9f * dt);
                _currentRollDeg = Mathf.Lerp(_currentRollDeg, targetRoll, tiltLerp);
                _currentPitchDeg = Mathf.Lerp(_currentPitchDeg, targetPitch, tiltLerp);
            }

            UpdateMountTransformImmediate();

            if (_antiGravLight != null)
            {
                float pulse = isHoverVehicle
                    ? Mathf.Sin(_bobPhase * 1.1f) * HoverVehicleMotionRules.LightPulseAmplitude
                    : Mathf.Sin(_bobPhase * 1.4f) * 0.10f;
                _antiGravLight.intensity = Mathf.Max(0.8f, AntiGravLightBaseIntensity + pulse + _flightBlend * 0.12f);
            }

            _vfxController?.SetState(_isMounted, _activeMode, _flightBlend, speedNorm, dt);
            UpdateMountLoopAudio(dt, speedNorm);
            UpdateMountLocomotionAndBoostSfx(dt, def, speedNorm, prevMeasuredSpeed, isTeleport);
        }

        private void UpdateMountTransformImmediate()
        {
            if (_mountVisualPivot == null)
            {
                return;
            }

            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(GetEquippedMountId());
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
            if (_activeMode == MountTravelMode.GroundHover && def.GroundHoverHeightMeters <= 0.01f)
            {
                // Keep creature ground contact clean without sinking hooves below the floor.
                pivotY = Mathf.Max(0f, pivotY);
            }

            _mountVisualPivot.localPosition = new Vector3(0f, pivotY, 0f);
            _mountVisualPivot.localRotation = Quaternion.Euler(_currentPitchDeg, 0f, _currentRollDeg);
        }

        private bool HasBakedCreatureAnimation()
        {
            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(GetEquippedMountId());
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
            MountDefinition def = _activeDefinition ?? MountCatalog.GetOrDefault(GetEquippedMountId());
            Vector3 desiredLocalPos;
            if (_mountSeat != null)
            {
                desiredLocalPos = transform.InverseTransformPoint(_mountSeat.position);
            }
            else
            {
                Vector3 pivotPos = _mountVisualPivot != null ? _mountVisualPivot.localPosition : Vector3.up * _currentHoverHeight;
                Quaternion pivotRot = _mountVisualPivot != null ? _mountVisualPivot.localRotation : Quaternion.identity;
                desiredLocalPos = pivotPos + pivotRot * new Vector3(0f, def.SeatOffsetY, def.SeatOffsetZ);
            }

            Quaternion desiredLocalRot = Quaternion.Euler(_currentPitchDeg * 0.65f, def.SeatYawOffsetDegrees, _currentRollDeg * 0.85f);

            if (_hasWrappedVisual && _riderOffsetPivot != null)
            {
                _riderOffsetPivot.localPosition = desiredLocalPos;
                _riderOffsetPivot.localRotation = desiredLocalRot;
                return;
            }

            if (_fallbackHipsBone == null)
            {
                CacheHeroAnimator();
            }

            if (_fallbackHipsBone != null && _fallbackHipsBone.parent != null)
            {
                Vector3 currentLocal = _fallbackHipsBone.localPosition;
                if (_hasFallbackHipsDelta && (currentLocal - _fallbackLastWrittenLocalPos).sqrMagnitude < 0.000001f)
                {
                    currentLocal -= _fallbackLastAppliedLocalDelta;
                }

                Vector3 worldDelta = transform.TransformVector(desiredLocalPos);
                Vector3 parentLocalDelta = _fallbackHipsBone.parent.InverseTransformVector(worldDelta);
                Vector3 nextLocal = currentLocal + parentLocalDelta;

                _fallbackHipsBone.localPosition = nextLocal;
                _fallbackLastWrittenLocalPos = nextLocal;
                _fallbackLastAppliedLocalDelta = parentLocalDelta;
                _hasFallbackHipsDelta = true;
            }
        }

        private void EnsureRiderVisualWrapped()
        {
            if (_hasWrappedVisual && _wrappedVisualChild != null && _riderOffsetPivot != null)
            {
                return;
            }

            Transform visualChild = FindPrimaryHeroVisualChild();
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

                if (_wrappedVisualChild != null)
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

            if (_hasFallbackHipsDelta && _fallbackHipsBone != null)
            {
                if ((_fallbackHipsBone.localPosition - _fallbackLastWrittenLocalPos).sqrMagnitude < 0.000001f)
                {
                    _fallbackHipsBone.localPosition -= _fallbackLastAppliedLocalDelta;
                }

                _fallbackLastAppliedLocalDelta = Vector3.zero;
                _hasFallbackHipsDelta = false;
            }
        }

        private Transform FindPrimaryHeroVisualChild()
        {
            // Only wrap a direct child holding Animator (or primary SkinnedMeshRenderer) to avoid moving probes/UI.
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
                || string.Equals(name, MountAudioName, StringComparison.Ordinal)
                || string.Equals(name, MountLoopAudioName, StringComparison.Ordinal)
                || string.Equals(name, RiderOffsetPivotName, StringComparison.Ordinal)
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

            if (_antiGravLight == null && _mountVisualPivot != null)
            {
                Transform existingLight = _mountVisualPivot.Find(MountLightName);
                GameObject lightGo;
                if (existingLight != null)
                {
                    lightGo = existingLight.gameObject;
                }
                else
                {
                    lightGo = new GameObject(MountLightName);
                    lightGo.transform.SetParent(_mountVisualPivot, false);
                    lightGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                }

                _antiGravLight = lightGo.GetComponent<Light>();
                if (_antiGravLight == null)
                {
                    _antiGravLight = lightGo.AddComponent<Light>();
                }

                _antiGravLight.type = LightType.Point;
                _antiGravLight.color = AntiGravSapphireColor;
                _antiGravLight.intensity = AntiGravLightBaseIntensity;
                _antiGravLight.range = AntiGravLightRange;
                _antiGravLight.shadows = LightShadows.None;
                _antiGravLight.renderMode = LightRenderMode.Auto;
                _antiGravLight.enabled = _isMounted;
            }

            if (_vfxController == null && _mountVisualPivot != null)
            {
                _vfxController = _mountVisualPivot.GetComponent<MountVfxController>();
                if (_vfxController == null)
                {
                    _vfxController = _mountVisualPivot.gameObject.AddComponent<MountVfxController>();
                }
            }

            if (_audioSource == null)
            {
                Transform existingAudio = transform.Find(MountAudioName);
                GameObject audioGo;
                if (existingAudio != null)
                {
                    audioGo = existingAudio.gameObject;
                }
                else
                {
                    audioGo = new GameObject(MountAudioName);
                    audioGo.transform.SetParent(transform, false);
                    audioGo.transform.localPosition = Vector3.zero;
                }

                _audioSource = audioGo.GetComponent<AudioSource>();
                if (_audioSource == null)
                {
                    _audioSource = audioGo.AddComponent<AudioSource>();
                }

                _audioSource.playOnAwake = false;
                _audioSource.loop = false;
                _audioSource.spatialBlend = 0f;
            }

            if (_loopAudioSource == null)
            {
                Transform existingLoop = transform.Find(MountLoopAudioName);
                GameObject loopGo;
                if (existingLoop != null)
                {
                    loopGo = existingLoop.gameObject;
                }
                else
                {
                    loopGo = new GameObject(MountLoopAudioName);
                    loopGo.transform.SetParent(transform, false);
                    loopGo.transform.localPosition = Vector3.zero;
                }

                _loopAudioSource = loopGo.GetComponent<AudioSource>();
                if (_loopAudioSource == null)
                {
                    _loopAudioSource = loopGo.AddComponent<AudioSource>();
                }

                _loopAudioSource.playOnAwake = false;
                _loopAudioSource.loop = true;
                _loopAudioSource.spatialBlend = 0f;
                _loopAudioSource.volume = 0f;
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
                    Debug.LogWarning("[HeroMountRigController] No model prefab found for mount '" + def.Id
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
            AlignModelBottomToPivotZero(_mountModelInstance, _mountVisualPivot);

            _mountSeat = FindChildIgnoreCase(_mountModelInstance.transform, MountSeatName);
            CacheMountCreatureAnimations(_mountModelInstance);

            MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
            if (_antiGravLight != null)
            {
                _antiGravLight.color = ResolveMountLightColor(profile);
            }
            _vfxController?.Configure(def, profile, _mountVisualPivot, _mountModelInstance.transform, _antiGravLight);
        }

        private void ClearMountModel()
        {
            _vfxController?.Clear();

            if (_mountModelInstance != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_mountModelInstance);
                }
                else
                {
                    DestroyImmediate(_mountModelInstance);
                }

                _mountModelInstance = null;
            }

            _mountSeat = null;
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

        private static Color ResolveMountLightColor(MountVfxProfile profile)
        {
            if (profile == null)
            {
                return AntiGravSapphireColor;
            }

            MountRgbColor c = profile.PrimaryColor;
            return new Color(c.R, c.G, c.B, 1f);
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
                if (Application.isPlaying)
                {
                    Destroy(colliders[i]);
                }
                else
                {
                    DestroyImmediate(colliders[i]);
                }
            }

            Rigidbody[] bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] == null) continue;
                if (Application.isPlaying)
                {
                    Destroy(bodies[i]);
                }
                else
                {
                    DestroyImmediate(bodies[i]);
                }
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
            bool flying = _activeMode == MountTravelMode.Flight;
            float targetSpeed = Mathf.Max(1f, MountCatalog.ResolveSpeedMetersPerSec(_activeDefinition, _activeMode));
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

        private void CacheHeroAnimator()
        {
            if (_heroAnim == null)
            {
                _heroAnim = GetComponent<HeroAnimationController>();
                if (_heroAnim == null)
                {
                    _heroAnim = GetComponentInChildren<HeroAnimationController>(true);
                }
            }

            if (_fallbackHipsBone == null)
            {
                Animator anim = GetComponent<Animator>();
                if (anim != null && anim.isHuman)
                {
                    _fallbackHipsBone = anim.GetBoneTransform(HumanBodyBones.Hips);
                }
            }
        }

        private void SyncHeroAnimationPose()
        {
            SyncHeroAnimationPose(_isMounted, _isMounted && _activeMode == MountTravelMode.Flight);
        }

        private void SyncHeroAnimationPose(bool mountedOverride, bool flightOverride)
        {
            CacheHeroAnimator();
            if (_heroAnim != null)
            {
                _heroAnim.SetMountedPose(mountedOverride, mountedOverride && flightOverride);
            }
        }

        private void EnsureHudAttached()
        {
            if (_hudOverlay == null)
            {
                _hudOverlay = MountHudOverlay.EnsureOn(this, _session, ResolveSceneName());
            }
        }

        private void RefreshHud()
        {
            if (_hudOverlay != null)
            {
                _hudOverlay.RefreshVisuals();
            }
        }

        private string GetEquippedMountId()
        {
            if (_session != null)
            {
                return _session.EquippedMountId;
            }

            return _fallbackEquippedMountId;
        }

        private string ResolveSceneName()
        {
            if (!string.IsNullOrWhiteSpace(_sceneName))
            {
                return _sceneName;
            }

            Scene active = SceneManager.GetActiveScene();
            return active.IsValid() ? active.name : string.Empty;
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

        private static bool IsHotkeyBlocked()
        {
            if (MenuOpenState.IsAnyFullMenuOpen || UIInputBlocker.IsSoftMenuOpen)
            {
                return true;
            }

            if (GameInputBindings.IsTextInputFocused() || GameInputBindings.IsListening)
            {
                return true;
            }

            if (UIInputBlocker.AreGameplayKeysBlocked)
            {
                return true;
            }

            EventSystem es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null)
            {
                GameObject go = es.currentSelectedGameObject;
                if (go.activeInHierarchy)
                {
                    var legacyInput = go.GetComponent<UnityEngine.UI.InputField>();
                    if (legacyInput != null && legacyInput.isActiveAndEnabled && legacyInput.interactable && !legacyInput.readOnly)
                    {
                        return true;
                    }

                    var tmp = go.GetComponent("TMPro.TMP_InputField") as Behaviour;
                    if (tmp != null && tmp.isActiveAndEnabled)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void TryPlayFamilySignature(string mountId, float clipScale)
        {
            float now = Time.unscaledTime;
            if (now < _nextSignatureSfxTime)
            {
                return;
            }

            string signaturePath = MountAudioCatalog.GetSignaturePath(mountId);
            if (PlaySfx(signaturePath, null, clipScale))
            {
                _nextSignatureSfxTime = now + SignatureCooldownSeconds;
            }
        }

        private void UpdateMountLoopAudio(float dt, float speedNorm)
        {
            if (_loopAudioSource == null)
            {
                return;
            }

            GameSettingsManager.EnsureLoaded();
            float groundTarget = LoopBaseVolumeGround + speedNorm * LoopSpeedBonusGround;
            float flightTarget = LoopBaseVolumeFlight + speedNorm * LoopSpeedBonusFlight;
            float targetVolume = Mathf.Lerp(groundTarget, flightTarget, _flightBlend) * Mathf.Clamp01(GameSettingsManager.SfxVolume);

            if (targetVolume <= 0.001f)
            {
                if (dt > 0f)
                {
                    FadeOutAndStopLoopAudio(dt);
                }
                else
                {
                    StopLoopAudioImmediate();
                }

                return;
            }

            AudioClip loopClip = LoadSfxCached(MountAudioCatalog.HoverMysticLoop);
            if (loopClip == null)
            {
                return;
            }

            if (_loopAudioSource.clip != loopClip)
            {
                _loopAudioSource.clip = loopClip;
            }

            _loopAudioSource.loop = true;
            _loopAudioSource.spatialBlend = 0f;

            if (!_loopAudioSource.isPlaying)
            {
                _loopAudioSource.volume = 0f;
                _loopAudioSource.Play();
            }

            float intensity = Mathf.Clamp01(speedNorm * 0.65f + _flightBlend * 0.35f);
            _loopAudioSource.pitch = Mathf.Lerp(0.94f, 1.08f, intensity);

            if (dt > 0f)
            {
                float blend = 1f - Mathf.Exp(-LoopVolumeLerpSpeed * dt);
                _loopAudioSource.volume = Mathf.Lerp(_loopAudioSource.volume, targetVolume, blend);
            }
        }

        private void FadeOutAndStopLoopAudio(float dt)
        {
            if (_loopAudioSource == null)
            {
                return;
            }

            if (!_loopAudioSource.isPlaying)
            {
                _loopAudioSource.volume = 0f;
                return;
            }

            if (dt <= 0f)
            {
                return;
            }

            _loopAudioSource.volume = Mathf.MoveTowards(_loopAudioSource.volume, 0f, LoopFadeOutSpeed * dt);
            if (_loopAudioSource.volume <= 0.001f)
            {
                StopLoopAudioImmediate();
            }
        }

        private void StopLoopAudioImmediate()
        {
            if (_loopAudioSource == null)
            {
                return;
            }

            _loopAudioSource.volume = 0f;
            if (_loopAudioSource.isPlaying)
            {
                _loopAudioSource.Stop();
            }
        }

        private void UpdateMountLocomotionAndBoostSfx(
            float dt,
            MountDefinition def,
            float speedNorm,
            float prevMeasuredSpeed,
            bool isTeleport)
        {
            if (_locomotionStepTimer > 0f)
            {
                _locomotionStepTimer = Mathf.Max(0f, _locomotionStepTimer - dt);
            }

            if (_dashBoostCooldown > 0f)
            {
                _dashBoostCooldown = Mathf.Max(0f, _dashBoostCooldown - dt);
            }

            if (isTeleport)
            {
                _locomotionStepTimer = Mathf.Max(_locomotionStepTimer, 0.30f);
                return;
            }

            if (_measuredPlanarSpeed <= MinMoveSpeedForLocomotionSfx)
            {
                return;
            }

            float accel = dt > 0.0001f ? (_measuredPlanarSpeed - prevMeasuredSpeed) / dt : 0f;
            if (_dashBoostCooldown <= 0f && accel >= DashBoostAccelThreshold && speedNorm >= DashBoostSpeedNormThreshold)
            {
                if (PlaySfx(MountAudioCatalog.DashBoost, null, 0.42f))
                {
                    _dashBoostCooldown = DashBoostCooldownSeconds;
                }
            }

            if (_locomotionStepTimer > 0f)
            {
                return;
            }

            string mountId = def != null ? def.Id : GetEquippedMountId();
            MountAudioProfile audioProfile = MountAudioCatalog.GetForMount(mountId);
            bool isFlying = _activeMode == MountTravelMode.Flight && _flightBlend >= 0.35f;
            string stepPath = MountAudioCatalog.GetLocomotionOneShotPath(mountId, isFlying);
            if (string.IsNullOrEmpty(stepPath))
            {
                return;
            }

            float stepScale = isFlying
                ? Mathf.Lerp(0.24f, 0.38f, speedNorm)
                : Mathf.Lerp(0.16f, 0.30f, speedNorm);
            float interval = isFlying
                ? Mathf.Max(0.55f, Mathf.Lerp(audioProfile.WingbeatIntervalSeconds * 1.25f, audioProfile.WingbeatIntervalSeconds * 0.85f, speedNorm))
                : Mathf.Max(0.26f, Mathf.Lerp(audioProfile.StepIntervalSeconds * 1.35f, audioProfile.StepIntervalSeconds * 0.72f, speedNorm));

            _locomotionStepTimer = PlaySfx(stepPath, null, stepScale) ? interval : 0.25f;
        }

        private bool PlaySfx(string primaryPath, string fallbackPath, float clipScale)
        {
            if (_audioSource == null)
            {
                return false;
            }

            GameSettingsManager.EnsureLoaded();
            float volume = Mathf.Clamp01(GameSettingsManager.SfxVolume) * clipScale;
            if (volume <= 0.001f)
            {
                return false;
            }

            AudioClip clip = LoadSfxCached(primaryPath);
            if (clip == null && !string.IsNullOrEmpty(fallbackPath))
            {
                clip = LoadSfxCached(fallbackPath);
            }

            if (clip != null)
            {
                _audioSource.PlayOneShot(clip, volume);
                return true;
            }

            return false;
        }

        private static AudioClip LoadSfxCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            AudioClip cached;
            if (SfxCache.TryGetValue(resourcePath, out cached))
            {
                return cached;
            }

            AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
            SfxCache[resourcePath] = loaded;
            return loaded;
        }
    }
}
