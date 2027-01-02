using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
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
        private const float MaxBoundsLiftClamp = 10f;
        private const float MinHeroScaleAxis = 0.01f;
        private const float MaxSaddleBoneDeltaMeters = 0.85f;
        private const float DefaultHeroHipToSocketMeters = 0.06f;
        private const float DefaultHeroThighLengthMeters = 0.39f;
        private const float MaxRiderHipToSocketMeters = 0.30f;
        private const float MinRiderThighLengthMeters = 0.12f;
        private const float MaxRiderThighLengthMeters = 0.90f;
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
        private bool _hasFallbackHipsSavedPose;
        private Vector3 _fallbackSavedHipsLocalPos;
        private Quaternion _fallbackSavedHipsLocalRot = Quaternion.identity;
        private bool _hasAppliedFallbackHipsRot;
        private Quaternion _fallbackLastWrittenRot = Quaternion.identity;
        private Quaternion _fallbackLastAppliedWorldRotDelta = Quaternion.identity;
        private bool _hasFallbackHipsPos;

        // Cached hero Animator / Hips and measured rider proportions (world meters).
        private Animator _heroAnimator;
        private Transform _heroHipsBone;
        private Transform _heroHeadBone;
        private MountFlightCameraAndVitalsFollower _flightFollower;
        private PartyCompanionMountCoordinator _partyMountCoordinator;
        private Animator _cachedRiderAnimator;
        private float _cachedRiderScaleY = 1f;
        private float _riderHipToSocketMeters = DefaultHeroHipToSocketMeters;
        private float _riderThighLengthMeters = DefaultHeroThighLengthMeters;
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
        public float CurrentFlightBlend => _isMounted ? _flightBlend : 0f;
        public float CurrentCameraLiftMeters =>
            PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                _isMounted,
                _currentHoverHeight,
                _activeDefinition != null ? _activeDefinition.GroundHoverHeightMeters : 0f,
                MountSeatCatalog.GetForMount(_activeDefinition != null ? _activeDefinition.Id : GetEquippedMountId()).SeatLocalY,
                _flightBlend);
        public float MeasuredPlanarSpeedMetersPerSec => _measuredPlanarSpeed;
        public MountDefinition ActiveDefinition => _activeDefinition;
        public string SceneName => _sceneName;
        public GameSession Session => _session;

        public bool TryGetRiderHeadWorldPosition(out Vector3 headWorldPos)
        {
            headWorldPos = Vector3.zero;
            if (!_isMounted)
                return false;
            if (_heroAnimator == null)
                CacheHeroAnimator();
            if (_heroHeadBone == null && _heroAnimator != null && _heroAnimator.isHuman)
                _heroHeadBone = _heroAnimator.GetBoneTransform(HumanBodyBones.Head);
            if (_heroHeadBone != null)
            {
                headWorldPos = _heroHeadBone.position + Vector3.up * 0.24f;
                return true;
            }

            MountSeatProfile seat = MountSeatCatalog.GetForMount(_activeDefinition != null ? _activeDefinition.Id : GetEquippedMountId());
            headWorldPos = transform.position + Vector3.up * (_currentHoverHeight + seat.SeatLocalY + 1.05f);
            return true;
        }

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

                ApplyMountVisualState(_session.IsMounted, _session.ActiveMountMode, GetEquippedMountId(), playSfx: true);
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

                if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                {
                    PartyMountAssignmentRules.AssignMountToUnit(_session.Inventory, _session.PlayerSquad[0].UnitId, def.Id, syncLegacyLeaderField: true);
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
                SyncHeroAnimationPose();
                ApplyRiderSeatOffset();
                UpdateCreatureAnimation(0f);
            }

            PlaySfx(MountAudioCatalog.Equip, null, 0.70f);
            TryPlayFamilySignature(def.Id, SignatureEquipVolumeScale);
            RefreshHud();
            return true;
        }

        public bool EquipForUnit(CombatUnitState targetUnit, string mountId)
        {
            MountDefinition def = MountCatalog.Get(mountId);
            if (def == null)
                return false;

            bool isLeader = targetUnit == null
                || (_session != null && _session.PlayerSquad != null && _session.PlayerSquad.Count > 0
                    && (ReferenceEquals(targetUnit, _session.PlayerSquad[0])
                        || string.Equals(targetUnit.UnitId, _session.PlayerSquad[0]?.UnitId, StringComparison.OrdinalIgnoreCase)));
            if (isLeader)
                return EquipAndRefresh(def.Id);

            if (_session == null || _session.Inventory == null)
                return false;

            _session.EnsureStarterMountsOwned();
            bool assigned = PartyMountAssignmentRules.AssignMountToUnit(_session.Inventory, targetUnit.UnitId, def.Id, syncLegacyLeaderField: false);
            if (!assigned)
                return false;

            PlaySfx(MountAudioCatalog.Equip, null, 0.70f);
            TryPlayFamilySignature(def.Id, SignatureEquipVolumeScale);
            _partyMountCoordinator?.SyncNow();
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

            string equipped = GetEquippedMountId();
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
                SyncHeroAnimationPose(mountedOverride: true, flightOverride: _activeMode == MountTravelMode.Flight);
                ApplyRiderSeatOffset();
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

                ClearMountModel();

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

            _partyMountCoordinator?.SyncNow();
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

            Vector3 heroScale = ResolveHeroScaleAxes();
            ApplyInvariantMountPivotScale(heroScale);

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

            // Divide by hero Y scale so hover height and flight altitude remain invariant in world meters.
            _mountVisualPivot.localPosition = new Vector3(0f, pivotY / heroScale.y, 0f);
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
            MountSeatProfile seatProfile = MountSeatCatalog.GetForMount(def.Id);

            if (_mountVisualPivot != null)
            {
                ApplyInvariantMountPivotScale(ResolveHeroScaleAxes());
            }

            if (_heroAnim == null || _heroAnimator == null)
            {
                CacheHeroAnimator();
            }
            else
            {
                CacheRiderProportions(_heroAnimator);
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
                // Fallback prefabs do not match primary MountSeatCatalog FBX geometry; use MountCatalog offsets in pivot space.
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
                Transform liveHipsBone = ResolveHeroHipsBone();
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
                    CacheHeroAnimator();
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
                    if (_heroAnimator != null && !_heroAnimator.enabled && _fallbackHipsBone.parent != null)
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
            if (_usedFallbackModel || _mountModelInstance == null || _heroAnim == null || seatProfile == null || !seatProfile.HasHandGripTargets)
            {
                return;
            }

            Vector3 leftGripLocal = new Vector3(-seatProfile.HandGripLocalX, seatProfile.HandGripLocalY, seatProfile.HandGripLocalZ) + clampedBoneDelta;
            Vector3 rightGripLocal = new Vector3(seatProfile.HandGripLocalX, seatProfile.HandGripLocalY, seatProfile.HandGripLocalZ) + clampedBoneDelta;
            Vector3 leftGripWorld = _mountModelInstance.transform.TransformPoint(leftGripLocal);
            Vector3 rightGripWorld = _mountModelInstance.transform.TransformPoint(rightGripLocal);
            _heroAnim.ApplyMountedHandGripIk(leftGripWorld, rightGripWorld);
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

            if (_fallbackHipsBone != null && (_hasFallbackHipsSavedPose || _hasAppliedFallbackHipsRot || _hasFallbackHipsPos))
            {
                if (_hasFallbackHipsSavedPose)
                {
                    if (_heroAnimator == null || !_heroAnimator.enabled || _hasFallbackHipsPos)
                    {
                        _fallbackHipsBone.localPosition = _fallbackSavedHipsLocalPos;
                    }

                    if (_heroAnimator == null || !_heroAnimator.enabled)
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
            _fallbackSavedHipsLocalRot = Quaternion.identity;
            _fallbackLastWrittenRot = Quaternion.identity;
            _fallbackLastAppliedWorldRotDelta = Quaternion.identity;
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

            if (_mountVisualPivot != null)
            {
                ApplyInvariantMountPivotScale(ResolveHeroScaleAxes());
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

            if (this != null && gameObject != null)
            {
                if (_flightFollower == null)
                {
                    _flightFollower = GetComponent<MountFlightCameraAndVitalsFollower>() ?? gameObject.AddComponent<MountFlightCameraAndVitalsFollower>();
                }

                if (_partyMountCoordinator == null)
                {
                    _partyMountCoordinator = GetComponent<PartyCompanionMountCoordinator>() ?? gameObject.AddComponent<PartyCompanionMountCoordinator>();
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
            ApplyInvariantMountPivotScale(ResolveHeroScaleAxes());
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
                    for (int i = 0; i < transform.childCount; i++)
                    {
                        Transform child = transform.GetChild(i);
                        if (child == _mountVisualPivot || string.Equals(child.name, MountPivotName, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        HeroAnimationController candidate = child.GetComponentInChildren<HeroAnimationController>(true);
                        if (candidate != null)
                        {
                            _heroAnim = candidate;
                            break;
                        }
                    }
                }
            }

            Animator prevHeroAnimator = _heroAnimator;
            if (_heroAnimator == null)
            {
                _heroAnimator = FindHeroAnimator();
            }

            if (!ReferenceEquals(prevHeroAnimator, _heroAnimator))
            {
                _heroHeadBone = null;
            }

            if (_heroHipsBone == null && _heroAnimator != null && _heroAnimator.isHuman)
            {
                _heroHipsBone = _heroAnimator.GetBoneTransform(HumanBodyBones.Hips);
            }

            if (_fallbackHipsBone == null)
            {
                Animator rootAnim = GetComponent<Animator>();
                if (rootAnim != null && rootAnim.isHuman)
                {
                    _fallbackHipsBone = rootAnim.GetBoneTransform(HumanBodyBones.Hips);
                }
            }

            if (_heroAnimator != null)
            {
                CacheRiderProportions(_heroAnimator);
            }
        }

        private Animator FindHeroAnimator()
        {
            Animator rootAnim = GetComponent<Animator>();
            if (rootAnim != null)
            {
                return rootAnim;
            }

            if (_heroAnim != null)
            {
                Animator animOnCtrl = _heroAnim.GetComponent<Animator>();
                if (animOnCtrl != null && (_mountVisualPivot == null || !animOnCtrl.transform.IsChildOf(_mountVisualPivot)))
                {
                    return animOnCtrl;
                }

                Animator[] nested = _heroAnim.GetComponentsInChildren<Animator>(true);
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
                if (child == _mountVisualPivot
                    || string.Equals(child.name, MountPivotName, StringComparison.Ordinal)
                    || string.Equals(child.name, MountAudioName, StringComparison.Ordinal)
                    || string.Equals(child.name, MountLoopAudioName, StringComparison.Ordinal)
                    || string.Equals(child.name, EquippedMeshesRootName, StringComparison.Ordinal))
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

        private Transform ResolveHeroHipsBone()
        {
            if (_heroHipsBone == null && _heroAnimator != null && _heroAnimator.isHuman)
            {
                _heroHipsBone = _heroAnimator.GetBoneTransform(HumanBodyBones.Hips);
            }

            return _heroHipsBone;
        }

        private void CacheRiderProportions(Animator anim)
        {
            float heroScaleY = ResolveHeroScaleAxes().y;
            if (_hasRiderProportions && ReferenceEquals(_cachedRiderAnimator, anim))
            {
                if (Mathf.Abs(_cachedRiderScaleY - heroScaleY) > 0.001f && _cachedRiderScaleY >= MinHeroScaleAxis)
                {
                    float ratio = heroScaleY / _cachedRiderScaleY;
                    _riderHipToSocketMeters *= ratio;
                    _riderThighLengthMeters *= ratio;
                    _cachedRiderScaleY = heroScaleY;
                }

                return;
            }

            _cachedRiderAnimator = anim;
            _cachedRiderScaleY = heroScaleY;
            _riderHipToSocketMeters = DefaultHeroHipToSocketMeters * heroScaleY;
            _riderThighLengthMeters = DefaultHeroThighLengthMeters * heroScaleY;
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
                    && rawHipToSocket <= MaxRiderHipToSocketMeters * heroScaleY)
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
                    && d >= MinRiderThighLengthMeters * heroScaleY
                    && d <= MaxRiderThighLengthMeters * heroScaleY)
                {
                    thighSum += d;
                    thighCount++;
                }
            }

            if (rightUp != null && rightLow != null)
            {
                float d = Vector3.Distance(rightUp.position, rightLow.position);
                if (IsFinitePositive(d)
                    && d >= MinRiderThighLengthMeters * heroScaleY
                    && d <= MaxRiderThighLengthMeters * heroScaleY)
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

        private Vector3 ResolveHeroScaleAxes()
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

            return Mathf.Max(MinHeroScaleAxis, Mathf.Abs(raw));
        }

        private void ApplyInvariantMountPivotScale(Vector3 heroScale)
        {
            if (_mountVisualPivot == null)
            {
                return;
            }

            _mountVisualPivot.localScale = new Vector3(
                1f / heroScale.x,
                1f / heroScale.y,
                1f / heroScale.z);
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

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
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
                MountSeatProfile seatProfile = mountedOverride
                    ? MountSeatCatalog.GetForMount(_activeDefinition != null ? _activeDefinition.Id : GetEquippedMountId())
                    : null;
                _heroAnim.SetMountedPoseProfile(seatProfile);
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
                string leaderId = (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                    ? _session.PlayerSquad[0].UnitId
                    : null;
                return PartyMountAssignmentRules.ResolveMountIdForUnit(_session.Inventory, leaderId, 0, _session.EquippedMountId);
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
