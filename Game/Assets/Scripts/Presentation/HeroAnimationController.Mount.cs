using PlanetDiscover.Core.Mounts;
using UnityEngine;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Camada de pose de montaria/hover-speeder (GroundHover e Flight) para <see cref="HeroAnimationController"/>.
    /// Quando <see cref="IsMountedPoseActive"/> esta ativa:
    /// 1) mantem armas embainhadas para evitar clipping no veiculo/montaria;
    /// 2) suprime o blend de passada humanoide (walk/run/foot-slide) em <see cref="UpdateLocomotion"/>;
    /// 3) aplica pose sentada anatomica pos-Animator em LateUpdate orientada por <see cref="MountSeatProfile"/>
    ///    (independente do bone roll de cada rig Mixamo/custom e segura se algum osso opcional faltar).
    /// </summary>
    public partial class HeroAnimationController
    {
        public const float MountGroundTorsoLeanDeg = 14f;
        public const float MountFlightTorsoLeanDeg = 22f;
        private const float MountFlightBlendSpeed = 6.5f;
        private const float ShinLateralFollowFactor = 0.32f;
        private const float FootToeOutFactor = 0.08f;
        // Rest-pose LeftFoot -> LeftToeBase slope verified across Mixamo heroes (Male, Female, Luminar, CavaleiroVazio):
        // when the boot sole sits flat at 0 deg on the floor/deck, the ankle-to-toe bone slopes -38.7 deg downward.
        private const float MixamoFlatFootToToePitchDeg = -38.7f;

        public bool IsMountedPoseActive { get; private set; }
        public bool IsMountedFlightPose { get; private set; }

        private MountSeatProfile _activeMountSeatProfile;
        private float _mountFlightBlend;
        private bool _mountHasSavedHolsterState;
        private bool _mountSavedWeaponsHolstered;
        private bool _mountHasSavedFootPlantingState;
        private bool _mountSavedFootPlantingEnabled;

        private Animator _mountBoundAnimator;
        private Transform _mountHips;
        private Transform _mountSpine;
        private Transform _mountChest;
        private Transform _mountUpperChest;
        private Transform _mountNeck;
        private Transform _mountHead;
        private Transform _mountLeftUpperLeg;
        private Transform _mountRightUpperLeg;
        private Transform _mountLeftLowerLeg;
        private Transform _mountRightLowerLeg;
        private Transform _mountLeftFoot;
        private Transform _mountRightFoot;
        private Transform _mountLeftToes;
        private Transform _mountRightToes;
        private Transform _mountLeftUpperArm;
        private Transform _mountRightUpperArm;
        private Transform _mountLeftLowerArm;
        private Transform _mountRightLowerArm;
        private Transform _mountLeftHand;
        private Transform _mountRightHand;
        private Transform _mountLeftMiddleProximal;
        private Transform _mountRightMiddleProximal;
        private Transform _mountLeftThumbProximal;
        private Transform _mountRightThumbProximal;

        /// <summary>
        /// Define o perfil anatomico de assento e postura usado enquanto a montaria estiver ativa.
        /// Pode ser chamado logo antes ou logo depois de <see cref="SetMountedPose"/>(true, ...);
        /// ao desmontar (<c>mounted == false</c>), o perfil e limpo automaticamente.
        /// </summary>
        public void SetMountedPoseProfile(MountSeatProfile profile)
        {
            _activeMountSeatProfile = profile;
        }

        /// <summary>
        /// Ativa ou desativa a pose sentada de montaria/hover-speeder (GroundHover ou Flight).
        /// Fora de montaria, todos os comportamentos originais de combate, idle, armas e passada permanecem intactos.
        /// </summary>
        public void SetMountedPose(bool mounted, bool isFlight)
        {
            bool nextFlight = mounted && isFlight;
            bool wasMounted = IsMountedPoseActive;

            IsMountedPoseActive = mounted;
            IsMountedFlightPose = nextFlight;

            if (mounted)
            {
                if (!wasMounted)
                {
                    _mountFlightBlend = nextFlight ? 1f : 0f;

                    var wc = ResolveWeaponControllerForMount();
                    if (wc != null)
                    {
                        _mountSavedWeaponsHolstered = wc.AreWeaponsHolstered;
                        _mountHasSavedHolsterState = true;
                        wc.SetWeaponsHolstered(true);
                    }

                    if (_footPlanting != null)
                    {
                        _mountSavedFootPlantingEnabled = _footPlanting.enabled;
                        _mountHasSavedFootPlantingState = true;
                        SetFootPlantingEnabled(false);
                    }

                    ClearMountedLocomotionState();
                    ResolveMountBonesIfNeeded();
                }
                else
                {
                    ForceHolsterWeaponsForMount();
                    if (!Application.isPlaying)
                        _mountFlightBlend = nextFlight ? 1f : 0f;
                }
            }
            else
            {
                _activeMountSeatProfile = null;
                if (wasMounted)
                {
                    _mountFlightBlend = 0f;

                    if (_mountHasSavedFootPlantingState)
                    {
                        SetFootPlantingEnabled(_mountSavedFootPlantingEnabled);
                        _mountHasSavedFootPlantingState = false;
                    }

                    if (_mountHasSavedHolsterState)
                    {
                        var wc = ResolveWeaponControllerForMount();
                        if (wc != null)
                            wc.SetWeaponsHolstered(_mountSavedWeaponsHolstered);
                        _mountHasSavedHolsterState = false;
                    }
                }
            }
        }

        private CharacterWeaponAttachmentController ResolveWeaponControllerForMount()
        {
            if (_cachedWeaponController == null)
            {
                _cachedWeaponController = GetComponent<CharacterWeaponAttachmentController>()
                    ?? GetComponentInChildren<CharacterWeaponAttachmentController>()
                    ?? GetComponentInParent<CharacterWeaponAttachmentController>();
            }
            return _cachedWeaponController;
        }

        private void ForceHolsterWeaponsForMount()
        {
            var wc = ResolveWeaponControllerForMount();
            if (wc != null)
                wc.SetWeaponsHolstered(true);
        }

        private void HandleMountedUpdateLocomotion()
        {
            _lastLocomotionFrame = Time.frameCount;
            _pendingReturnToIdleAfterOverride = false;
            ClearMountedLocomotionState();
        }

        private void ClearMountedLocomotionState()
        {
            _isPlayingRunStop = false;
            _runStopRemainingSeconds = 0f;
            _runActiveSeconds = 0f;
            IdleElapsedSeconds = 0f;

            if (!IsDead && (IsCyclicGaitState(CurrentState) || CurrentState == HeroMotionState.RunStopTransition))
            {
                var prev = CurrentState;
                CurrentState = HeroMotionState.IdleOrStop;
                if (_graphInitialized && _mixer.IsValid())
                    PlayClipForCurrentState(instant: false, previousState: prev);
                SetActiveLocomotionPlaybackSpeed(1.0f);
            }
        }

        private void ResolveMountBonesIfNeeded()
        {
            var anim = _animator != null ? _animator : GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman)
            {
                _mountBoundAnimator = null;
                return;
            }

            if (_mountBoundAnimator == anim)
                return;

            _mountBoundAnimator = anim;
            _mountHips = anim.GetBoneTransform(HumanBodyBones.Hips);
            _mountSpine = anim.GetBoneTransform(HumanBodyBones.Spine);
            _mountChest = anim.GetBoneTransform(HumanBodyBones.Chest);
            _mountUpperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            _mountNeck = anim.GetBoneTransform(HumanBodyBones.Neck);
            _mountHead = anim.GetBoneTransform(HumanBodyBones.Head);
            _mountLeftUpperLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _mountRightUpperLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _mountLeftLowerLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _mountRightLowerLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _mountLeftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            _mountRightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            _mountLeftToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            _mountRightToes = anim.GetBoneTransform(HumanBodyBones.RightToes);
            _mountLeftUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _mountRightUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _mountLeftLowerArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _mountRightLowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _mountLeftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _mountRightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            _mountLeftMiddleProximal = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal)
                ?? anim.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            _mountRightMiddleProximal = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal)
                ?? anim.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            _mountLeftThumbProximal = anim.GetBoneTransform(HumanBodyBones.LeftThumbProximal);
            _mountRightThumbProximal = anim.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        }

        private void ApplyMountedPoseLateUpdate()
        {
            if (IsDead) return;

            ResolveMountBonesIfNeeded();
            if (_mountBoundAnimator == null || !_mountBoundAnimator.isHuman)
                return;

            float targetFlightBlend = IsMountedFlightPose ? 1f : 0f;
            if (Application.isPlaying && !_playbackFrozen)
            {
                float rawDt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                float dt = IsFinite(rawDt) ? Mathf.Clamp(rawDt, 0f, 0.05f) : 0f;
                float currentBlend = IsFinite(_mountFlightBlend) ? Mathf.Clamp01(_mountFlightBlend) : targetFlightBlend;
                _mountFlightBlend = Mathf.MoveTowards(currentBlend, targetFlightBlend, dt * MountFlightBlendSpeed);
            }
            else
            {
                _mountFlightBlend = targetFlightBlend;
            }

            MountSeatProfile p = _activeMountSeatProfile ?? MountSeatCatalog.CreateDefaultFallback();
            float flight = Mathf.Clamp01(_mountFlightBlend);

            float spineLean = Mathf.Clamp(
                Mathf.Lerp(
                    SafeFinite(p.SpineLeanGroundDeg, MountGroundTorsoLeanDeg),
                    SafeFinite(p.SpineLeanFlightDeg, MountFlightTorsoLeanDeg),
                    flight),
                -20f, 45f);
            float thighFwd = Mathf.Clamp(
                Mathf.Lerp(
                    SafeFinite(p.ThighForwardPitchGroundDeg, 52f),
                    SafeFinite(p.ThighForwardPitchFlightDeg, 58f),
                    flight),
                5f, 89f);
            float kneeBend = Mathf.Clamp(
                Mathf.Lerp(
                    SafeFinite(p.KneeBendGroundDeg, 94f),
                    SafeFinite(p.KneeBendFlightDeg, 102f),
                    flight),
                15f, 135f);
            float anklePitch = Mathf.Clamp(
                Mathf.Lerp(
                    SafeFinite(p.AnklePitchGroundDeg, -16f),
                    SafeFinite(p.AnklePitchFlightDeg, -20f),
                    flight),
                -45f, 30f);
            float thighAbd = Mathf.Clamp(SafeFinite(p.ThighAbductionDeg, 42f), 0f, 75f);
            float armFwd = Mathf.Clamp(SafeFinite(p.ArmForwardPitchDeg, 52f), 5f, 110f);
            float armSpread = Mathf.Clamp(SafeFinite(p.ArmSpreadDeg, 14f), 0f, 60f);
            float elbowBend = Mathf.Clamp(SafeFinite(p.ElbowBendDeg, 32f), 0f, 110f);
            float handGripPitch = Mathf.Clamp(SafeFinite(p.HandGripPitchDeg, -10f), -60f, 45f);

            Transform root = _mountBoundAnimator.transform;
            Vector3 rootRight = SafeNormalize(root.right, Vector3.right);
            Vector3 rootUp = SafeNormalize(root.up, Vector3.up);
            Vector3 rootForward = SafeNormalize(root.forward, Vector3.forward);

            // 1) Keep Hips leveled and yaw-aligned to hero forward (position is anchored by HeroMountRigController at order 60).
            if (_mountHips != null)
            {
                AlignBonePairYawToRootRight(_mountHips, _mountLeftUpperLeg, _mountRightUpperLeg, rootRight, rootUp);
                if (_mountSpine != null)
                {
                    Vector3 hipUp = Vector3.ProjectOnPlane(_mountSpine.position - _mountHips.position, rootForward);
                    if (IsFiniteVector(hipUp) && hipUp.sqrMagnitude > 1e-6f)
                    {
                        float rollErr = Vector3.SignedAngle(rootUp, hipUp.normalized, rootForward);
                        if (IsFinite(rollErr) && Mathf.Abs(rollErr) > 0.05f)
                            TrySetRotation(_mountHips, Quaternion.AngleAxis(-rollErr, rootForward) * _mountHips.rotation);
                    }
                }
            }

            // 2) Distribute spine lean smoothly across Spine / Chest / UpperChest (absolute angle from rootUp).
            bool hasUpperTorso = _mountChest != null || _mountUpperChest != null;

            if (_mountChest == null && _mountSpine != null)
                AlignBonePairYawToRootRight(_mountSpine, _mountLeftUpperArm, _mountRightUpperArm, rootRight, rootUp);

            if (_mountSpine != null)
            {
                Transform spineTarget = _mountChest ?? _mountUpperChest ?? _mountNeck ?? _mountHead;
                float spineFactor = hasUpperTorso ? 0.60f : 1.00f;
                AimBoneToward(_mountSpine, spineTarget, Quaternion.AngleAxis(spineLean * spineFactor, rootRight) * rootUp);
            }

            if (_mountChest != null)
            {
                AlignBonePairYawToRootRight(_mountChest, _mountLeftUpperArm, _mountRightUpperArm, rootRight, rootUp);
                Transform chestTarget = _mountUpperChest ?? _mountNeck ?? _mountHead;
                float chestFactor = _mountUpperChest != null ? 0.90f : 1.00f;
                AimBoneToward(_mountChest, chestTarget, Quaternion.AngleAxis(spineLean * chestFactor, rootRight) * rootUp);
            }

            if (_mountUpperChest != null)
            {
                Transform upperChestTarget = _mountNeck ?? _mountHead;
                AimBoneToward(_mountUpperChest, upperChestTarget, Quaternion.AngleAxis(spineLean, rootRight) * rootUp);
            }

            // 3) Counter-lean neck toward the horizon so the rider gazes ahead rather than down into the deck/console.
            if (_mountNeck != null && _mountHead != null)
            {
                float neckLean = Mathf.Clamp(spineLean * 0.28f, 0f, 7f);
                AimBoneToward(_mountNeck, _mountHead, Quaternion.AngleAxis(neckLean, rootRight) * rootUp);
            }

            // 4) Per-mount thighs, forward-hinging shins, and ankle-oriented boots.
            Vector3 leftThighLocal = ComputeThighLocalDir(-1f, thighFwd, thighAbd);
            Vector3 rightThighLocal = ComputeThighLocalDir(1f, thighFwd, thighAbd);
            Vector3 leftShinLocal = ComputeShinLocalDir(-1f, thighFwd, kneeBend, thighAbd);
            Vector3 rightShinLocal = ComputeShinLocalDir(1f, thighFwd, kneeBend, thighAbd);
            Vector3 leftFootLocal = ComputeFootBoneLocalDir(-1f, anklePitch, thighAbd);
            Vector3 rightFootLocal = ComputeFootBoneLocalDir(1f, anklePitch, thighAbd);

            AimBoneToward(_mountLeftUpperLeg, _mountLeftLowerLeg, root.TransformDirection(leftThighLocal));
            AimBoneToward(_mountRightUpperLeg, _mountRightLowerLeg, root.TransformDirection(rightThighLocal));
            AimBoneToward(_mountLeftLowerLeg, _mountLeftFoot, root.TransformDirection(leftShinLocal));
            AimBoneToward(_mountRightLowerLeg, _mountRightFoot, root.TransformDirection(rightShinLocal));
            AimBoneToward(_mountLeftFoot, _mountLeftToes, root.TransformDirection(leftFootLocal));
            AimBoneToward(_mountRightFoot, _mountRightToes, root.TransformDirection(rightFootLocal));

            // 5) Forward arms, forearms, and palm-down/inward hands gripping controls, handlebars, or reins.
            Vector3 leftUpperArmLocal = ComputeUpperArmLocalDir(-1f, armFwd, armSpread);
            Vector3 rightUpperArmLocal = ComputeUpperArmLocalDir(1f, armFwd, armSpread);
            Vector3 leftForeArmLocal = ComputeForeArmLocalDir(-1f, armFwd, armSpread, elbowBend);
            Vector3 rightForeArmLocal = ComputeForeArmLocalDir(1f, armFwd, armSpread, elbowBend);

            AimBoneToward(_mountLeftUpperArm, _mountLeftLowerArm, root.TransformDirection(leftUpperArmLocal));
            AimBoneToward(_mountRightUpperArm, _mountRightLowerArm, root.TransformDirection(rightUpperArmLocal));
            AimBoneToward(_mountLeftLowerArm, _mountLeftHand, root.TransformDirection(leftForeArmLocal));
            AimBoneToward(_mountRightLowerArm, _mountRightHand, root.TransformDirection(rightForeArmLocal));

            Vector3 leftHandFingers = ComputeHandFingersLocalDir(-1f, handGripPitch);
            Vector3 leftHandThumb = ComputeHandThumbLocalDir(-1f);
            Vector3 rightHandFingers = ComputeHandFingersLocalDir(1f, handGripPitch);
            Vector3 rightHandThumb = ComputeHandThumbLocalDir(1f);

            OrientHandWithAxes(
                _mountLeftHand,
                _mountLeftMiddleProximal,
                _mountLeftThumbProximal,
                root.TransformDirection(leftHandFingers),
                root.TransformDirection(leftHandThumb));
            OrientHandWithAxes(
                _mountRightHand,
                _mountRightMiddleProximal,
                _mountRightThumbProximal,
                root.TransformDirection(rightHandFingers),
                root.TransformDirection(rightHandThumb));
        }

        private static Vector3 ComputeThighLocalDir(float sideSign, float thighFwdDeg, float thighAbdDeg)
        {
            float fRad = thighFwdDeg * Mathf.Deg2Rad;
            float aRad = thighAbdDeg * Mathf.Deg2Rad;
            float cosA = Mathf.Cos(aRad);
            return SafeNormalize(
                new Vector3(
                    sideSign * Mathf.Sin(aRad),
                    -Mathf.Cos(fRad) * cosA,
                    Mathf.Sin(fRad) * cosA),
                new Vector3(sideSign * 0.34f, -0.32f, 0.88f).normalized);
        }

        private static Vector3 ComputeShinLocalDir(float sideSign, float thighFwdDeg, float kneeBendDeg, float thighAbdDeg)
        {
            // Sagittal pitch relative to straight down (-Y); subtracting kneeBendDeg enforces a backward bend
            // (anatomically forward knee hinge, never hyperextended).
            float shinPitchRad = (thighFwdDeg - kneeBendDeg) * Mathf.Deg2Rad;
            float aRad = thighAbdDeg * Mathf.Deg2Rad;
            float latX = Mathf.Clamp(sideSign * Mathf.Sin(aRad) * ShinLateralFollowFactor, -0.45f, 0.45f);
            float yzLen = Mathf.Sqrt(Mathf.Max(0.01f, 1f - latX * latX));
            return SafeNormalize(
                new Vector3(
                    latX,
                    -Mathf.Cos(shinPitchRad) * yzLen,
                    Mathf.Sin(shinPitchRad) * yzLen),
                new Vector3(latX, -0.82f, -0.55f).normalized);
        }

        private static Vector3 ComputeFootBoneLocalDir(float sideSign, float anklePitchDeg, float thighAbdDeg)
        {
            // Add Mixamo rest ankle-to-toe slope so anklePitchDeg = 0 keeps the boot sole flat horizontal.
            float targetBonePitchRad = Mathf.Clamp(MixamoFlatFootToToePitchDeg + anklePitchDeg, -80f, 35f) * Mathf.Deg2Rad;
            float toeOutX = Mathf.Clamp(sideSign * Mathf.Sin(thighAbdDeg * Mathf.Deg2Rad) * FootToeOutFactor, -0.15f, 0.15f);
            float xzScale = Mathf.Sqrt(Mathf.Max(0.01f, 1f - toeOutX * toeOutX));
            return SafeNormalize(
                new Vector3(
                    toeOutX,
                    Mathf.Sin(targetBonePitchRad),
                    Mathf.Cos(targetBonePitchRad) * xzScale),
                new Vector3(0f, -0.625f, 0.780f));
        }

        private static Vector3 ComputeUpperArmLocalDir(float sideSign, float armFwdDeg, float armSpreadDeg)
        {
            float fRad = armFwdDeg * Mathf.Deg2Rad;
            float sRad = armSpreadDeg * Mathf.Deg2Rad;
            float cosS = Mathf.Cos(sRad);
            return SafeNormalize(
                new Vector3(
                    sideSign * Mathf.Sin(sRad),
                    -Mathf.Cos(fRad) * cosS,
                    Mathf.Sin(fRad) * cosS),
                new Vector3(sideSign * 0.24f, -0.58f, 0.78f).normalized);
        }

        private static Vector3 ComputeForeArmLocalDir(float sideSign, float armFwdDeg, float armSpreadDeg, float elbowBendDeg)
        {
            // Adding elbowBendDeg flexes the forearm forward/upward toward handlebars, helm, or reins.
            float forePitchRad = (armFwdDeg + elbowBendDeg) * Mathf.Deg2Rad;
            float sRad = armSpreadDeg * Mathf.Deg2Rad;
            float inwardX = Mathf.Clamp(-sideSign * (0.10f * Mathf.Sin(sRad) + 0.06f), -0.35f, 0.35f);
            float yzLen = Mathf.Sqrt(Mathf.Max(0.01f, 1f - inwardX * inwardX));
            return SafeNormalize(
                new Vector3(
                    inwardX,
                    -Mathf.Cos(forePitchRad) * yzLen,
                    Mathf.Sin(forePitchRad) * yzLen),
                new Vector3(inwardX, -0.06f, 0.99f).normalized);
        }

        private static Vector3 ComputeHandFingersLocalDir(float sideSign, float handGripPitchDeg)
        {
            float hr = handGripPitchDeg * Mathf.Deg2Rad;
            float inwardX = -sideSign * 0.15f;
            float xzScale = Mathf.Sqrt(Mathf.Max(0.01f, 1f - inwardX * inwardX));
            return SafeNormalize(
                new Vector3(
                    inwardX,
                    Mathf.Sin(hr),
                    Mathf.Cos(hr) * xzScale),
                new Vector3(inwardX, -0.17f, 0.97f).normalized);
        }

        private static Vector3 ComputeHandThumbLocalDir(float sideSign)
        {
            return SafeNormalize(new Vector3(-sideSign * 0.92f, 0.36f, 0f), new Vector3(-sideSign, 0.3f, 0f).normalized);
        }

        private static void OrientHandWithAxes(
            Transform hand,
            Transform fingersBone,
            Transform thumbBone,
            Vector3 desiredWorldFingers,
            Vector3 desiredWorldThumb)
        {
            if (hand == null || fingersBone == null)
                return;

            if (!IsFiniteVector(desiredWorldFingers) || desiredWorldFingers.sqrMagnitude < 1e-8f)
                return;

            if (thumbBone == null || !IsFiniteVector(desiredWorldThumb) || desiredWorldThumb.sqrMagnitude < 1e-8f)
            {
                AimBoneToward(hand, fingersBone, desiredWorldFingers);
                return;
            }

            Vector3 curFingers = fingersBone.position - hand.position;
            Vector3 curThumb = thumbBone.position - hand.position;
            if (!IsFiniteVector(curFingers) || !IsFiniteVector(curThumb)
                || curFingers.sqrMagnitude < 1e-8f || curThumb.sqrMagnitude < 1e-8f)
                return;

            Vector3 curFingersN = curFingers.normalized;
            Vector3 curThumbOrtho = Vector3.ProjectOnPlane(curThumb, curFingersN);
            Vector3 desFingersN = desiredWorldFingers.normalized;
            Vector3 desThumbOrtho = Vector3.ProjectOnPlane(desiredWorldThumb, desFingersN);
            if (!IsFiniteVector(curThumbOrtho) || !IsFiniteVector(desThumbOrtho)
                || curThumbOrtho.sqrMagnitude < 1e-8f || desThumbOrtho.sqrMagnitude < 1e-8f)
            {
                AimBoneToward(hand, fingersBone, desiredWorldFingers);
                return;
            }

            Quaternion invHand = Quaternion.Inverse(hand.rotation);
            Vector3 fLocal = invHand * curFingersN;
            Vector3 tLocal = invHand * curThumbOrtho.normalized;
            if (!IsFiniteVector(fLocal) || !IsFiniteVector(tLocal)
                || fLocal.sqrMagnitude < 1e-8f || tLocal.sqrMagnitude < 1e-8f)
                return;

            Quaternion qLocal = Quaternion.LookRotation(fLocal.normalized, tLocal.normalized);
            Quaternion qWorld = Quaternion.LookRotation(desFingersN, desThumbOrtho.normalized);
            TrySetRotation(hand, qWorld * Quaternion.Inverse(qLocal));
        }

        private static void AlignBonePairYawToRootRight(Transform pivotBone, Transform leftBone, Transform rightBone, Vector3 rootRight, Vector3 rootUp)
        {
            if (pivotBone == null || leftBone == null || rightBone == null)
                return;

            Vector3 pairRight = Vector3.ProjectOnPlane(rightBone.position - leftBone.position, rootUp);
            if (!IsFiniteVector(pairRight) || pairRight.sqrMagnitude <= 1e-6f)
                return;

            float yawErr = Vector3.SignedAngle(rootRight, pairRight.normalized, rootUp);
            if (IsFinite(yawErr) && Mathf.Abs(yawErr) > 0.05f)
                TrySetRotation(pivotBone, Quaternion.AngleAxis(-yawErr, rootUp) * pivotBone.rotation);
        }

        private static void AimBoneToward(Transform bone, Transform child, Vector3 desiredWorldDir)
        {
            if (bone == null || child == null)
                return;

            Vector3 cur = child.position - bone.position;
            if (!IsFiniteVector(cur) || !IsFiniteVector(desiredWorldDir)
                || cur.sqrMagnitude < 1e-8f || desiredWorldDir.sqrMagnitude < 1e-8f)
                return;

            Vector3 curN = cur.normalized;
            Vector3 desN = desiredWorldDir.normalized;
            float dot = Mathf.Clamp(Vector3.Dot(curN, desN), -1f, 1f);
            if (dot > 0.9999f)
                return;

            Quaternion delta = dot < -0.9999f
                ? Quaternion.AngleAxis(180f, GetPerpendicularAxis(curN))
                : Quaternion.FromToRotation(curN, desN);
            TrySetRotation(bone, delta * bone.rotation);
        }

        private static void TrySetRotation(Transform bone, Quaternion rot)
        {
            if (bone != null && IsFiniteQuaternion(rot))
                bone.rotation = rot;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float SafeFinite(float value, float fallback)
        {
            return IsFinite(value) ? value : fallback;
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        }

        private static bool IsFiniteQuaternion(Quaternion q)
        {
            if (!IsFinite(q.x) || !IsFinite(q.y) || !IsFinite(q.z) || !IsFinite(q.w))
                return false;

            float normSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            return IsFinite(normSq) && normSq > 1e-8f;
        }

        private static Vector3 SafeNormalize(Vector3 v, Vector3 fallback)
        {
            if (!IsFiniteVector(v))
                return fallback;

            float sqr = v.sqrMagnitude;
            if (!IsFinite(sqr) || sqr < 1e-8f)
                return fallback;

            return v / Mathf.Sqrt(sqr);
        }

        private static Vector3 GetPerpendicularAxis(Vector3 unitDir)
        {
            Vector3 candidate = Mathf.Abs(Vector3.Dot(unitDir, Vector3.right)) < 0.9f
                ? Vector3.right
                : Vector3.up;
            return SafeNormalize(Vector3.Cross(unitDir, candidate), Vector3.forward);
        }
    }
}
