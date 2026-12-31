using UnityEngine;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Camada de pose de montaria/hover-speeder (GroundHover e Flight) para <see cref="HeroAnimationController"/>.
    /// Quando <see cref="IsMountedPoseActive"/> esta ativa:
    /// 1) mantem armas embainhadas para evitar clipping no veiculo/montaria;
    /// 2) suprime o blend de passada humanoide (walk/run/foot-slide) em <see cref="UpdateLocomotion"/>;
    /// 3) aplica pose sentada anatomica pos-Animator em LateUpdate via direcoes relativas ao root
    ///    (independente do bone roll de cada rig Mixamo/custom e segura se algum osso opcional faltar).
    /// </summary>
    public partial class HeroAnimationController
    {
        public const float MountGroundTorsoLeanDeg = 14f;
        public const float MountFlightTorsoLeanDeg = 22f;
        private const float MountFlightBlendSpeed = 6.5f;

        private static readonly Vector3 MountGroundLeftThighDir = new Vector3(-0.34f, -0.32f, 0.88f);
        private static readonly Vector3 MountFlightLeftThighDir = new Vector3(-0.36f, -0.22f, 0.91f);
        private static readonly Vector3 MountGroundLeftShinDir = new Vector3(-0.14f, -0.82f, -0.55f);
        private static readonly Vector3 MountFlightLeftShinDir = new Vector3(-0.12f, -0.68f, -0.72f);
        private static readonly Vector3 MountGroundLeftUpperArmDir = new Vector3(-0.24f, -0.58f, 0.78f);
        private static readonly Vector3 MountFlightLeftUpperArmDir = new Vector3(-0.18f, -0.44f, 0.88f);
        private static readonly Vector3 MountGroundLeftForeArmDir = new Vector3(0.10f, -0.06f, 0.99f);
        private static readonly Vector3 MountFlightLeftForeArmDir = new Vector3(0.12f, 0.04f, 0.99f);

        public bool IsMountedPoseActive { get; private set; }
        public bool IsMountedFlightPose { get; private set; }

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
        private Transform _mountLeftUpperArm;
        private Transform _mountRightUpperArm;
        private Transform _mountLeftLowerArm;
        private Transform _mountRightLowerArm;
        private Transform _mountLeftHand;
        private Transform _mountRightHand;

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
            else if (wasMounted)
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
            _mountLeftUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _mountRightUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _mountLeftLowerArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _mountRightLowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _mountLeftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _mountRightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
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
                float dt = (float.IsNaN(rawDt) || float.IsInfinity(rawDt)) ? 0f : Mathf.Clamp(rawDt, 0f, 0.05f);
                _mountFlightBlend = Mathf.MoveTowards(_mountFlightBlend, targetFlightBlend, dt * MountFlightBlendSpeed);
            }
            else
            {
                _mountFlightBlend = targetFlightBlend;
            }

            Transform root = _mountBoundAnimator.transform;
            Vector3 rootRight = root.right;
            Vector3 rootUp = root.up;
            Vector3 rootForward = root.forward;

            // 1) Alinha a pelve frontalmente e sem inclinacao lateral sobre o assento.
            if (_mountHips != null)
            {
                AlignBonePairYawToRootRight(_mountHips, _mountLeftUpperLeg, _mountRightUpperLeg, rootRight, rootUp);
                if (_mountSpine != null)
                {
                    Vector3 hipUp = Vector3.ProjectOnPlane(_mountSpine.position - _mountHips.position, rootForward);
                    if (hipUp.sqrMagnitude > 1e-6f)
                    {
                        float rollErr = Vector3.SignedAngle(rootUp, hipUp.normalized, rootForward);
                        if (Mathf.Abs(rollErr) > 0.05f)
                            _mountHips.rotation = Quaternion.AngleAxis(-rollErr, rootForward) * _mountHips.rotation;
                    }
                }
            }

            // 2) Inclinacao frontal do tronco (~14 graus Ground / ~22 graus Flight).
            float torsoLeanDeg = Mathf.Lerp(MountGroundTorsoLeanDeg, MountFlightTorsoLeanDeg, _mountFlightBlend);
            bool hasUpperTorso = _mountChest != null || _mountUpperChest != null;

            if (_mountChest == null && _mountSpine != null)
                AlignBonePairYawToRootRight(_mountSpine, _mountLeftUpperArm, _mountRightUpperArm, rootRight, rootUp);

            if (_mountSpine != null)
            {
                Transform spineTarget = _mountChest ?? _mountUpperChest ?? _mountNeck ?? _mountHead;
                float spineLean = hasUpperTorso ? torsoLeanDeg * 0.78f : torsoLeanDeg;
                AimBoneToward(_mountSpine, spineTarget, Quaternion.AngleAxis(spineLean, rootRight) * rootUp);
            }

            if (_mountChest != null)
            {
                AlignBonePairYawToRootRight(_mountChest, _mountLeftUpperArm, _mountRightUpperArm, rootRight, rootUp);
                Transform chestTarget = _mountUpperChest ?? _mountNeck ?? _mountHead;
                AimBoneToward(_mountChest, chestTarget, Quaternion.AngleAxis(torsoLeanDeg, rootRight) * rootUp);
            }

            if (_mountUpperChest != null)
            {
                Transform upperChestTarget = _mountNeck ?? _mountHead;
                AimBoneToward(_mountUpperChest, upperChestTarget, Quaternion.AngleAxis(torsoLeanDeg * 1.15f, rootRight) * rootUp);
            }

            // 3) Contra-inclinacao suave do pescoco para olhar o horizonte em vez do painel.
            if (_mountNeck != null && _mountHead != null)
            {
                float neckLean = Mathf.Lerp(4f, 8f, _mountFlightBlend);
                AimBoneToward(_mountNeck, _mountHead, Quaternion.AngleAxis(neckLean, rootRight) * rootUp);
            }

            // 4) Coxas abertas e projetadas a frente no assento; joelhos dobrados para tras nos pedais.
            Vector3 leftThighLocal = Vector3.Lerp(MountGroundLeftThighDir, MountFlightLeftThighDir, _mountFlightBlend);
            Vector3 leftShinLocal = Vector3.Lerp(MountGroundLeftShinDir, MountFlightLeftShinDir, _mountFlightBlend);

            AimBoneToward(_mountLeftUpperLeg, _mountLeftLowerLeg, root.TransformDirection(leftThighLocal));
            AimBoneToward(_mountRightUpperLeg, _mountRightLowerLeg, root.TransformDirection(MirrorX(leftThighLocal)));
            AimBoneToward(_mountLeftLowerLeg, _mountLeftFoot, root.TransformDirection(leftShinLocal));
            AimBoneToward(_mountRightLowerLeg, _mountRightFoot, root.TransformDirection(MirrorX(leftShinLocal)));

            // 5) Bracos e antebracos alcancando os comandos frontais/manetes.
            Vector3 leftUpperArmLocal = Vector3.Lerp(MountGroundLeftUpperArmDir, MountFlightLeftUpperArmDir, _mountFlightBlend);
            Vector3 leftForeArmLocal = Vector3.Lerp(MountGroundLeftForeArmDir, MountFlightLeftForeArmDir, _mountFlightBlend);

            AimBoneToward(_mountLeftUpperArm, _mountLeftLowerArm, root.TransformDirection(leftUpperArmLocal));
            AimBoneToward(_mountRightUpperArm, _mountRightLowerArm, root.TransformDirection(MirrorX(leftUpperArmLocal)));
            AimBoneToward(_mountLeftLowerArm, _mountLeftHand, root.TransformDirection(leftForeArmLocal));
            AimBoneToward(_mountRightLowerArm, _mountRightHand, root.TransformDirection(MirrorX(leftForeArmLocal)));
        }

        private static Vector3 MirrorX(Vector3 v)
        {
            return new Vector3(-v.x, v.y, v.z);
        }

        private static void AlignBonePairYawToRootRight(Transform pivotBone, Transform leftBone, Transform rightBone, Vector3 rootRight, Vector3 rootUp)
        {
            if (pivotBone == null || leftBone == null || rightBone == null)
                return;

            Vector3 pairRight = Vector3.ProjectOnPlane(rightBone.position - leftBone.position, rootUp);
            if (pairRight.sqrMagnitude <= 1e-6f)
                return;

            float yawErr = Vector3.SignedAngle(rootRight, pairRight.normalized, rootUp);
            if (Mathf.Abs(yawErr) > 0.05f)
                pivotBone.rotation = Quaternion.AngleAxis(-yawErr, rootUp) * pivotBone.rotation;
        }

        private static void AimBoneToward(Transform bone, Transform child, Vector3 desiredWorldDir)
        {
            if (bone == null || child == null)
                return;

            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f || desiredWorldDir.sqrMagnitude < 1e-8f)
                return;

            Vector3 curN = cur.normalized;
            Vector3 desN = desiredWorldDir.normalized;
            float dot = Mathf.Clamp(Vector3.Dot(curN, desN), -1f, 1f);
            if (dot > 0.9999f)
                return;

            Quaternion delta = dot < -0.9999f
                ? Quaternion.AngleAxis(180f, GetPerpendicularAxis(curN))
                : Quaternion.FromToRotation(curN, desN);
            bone.rotation = delta * bone.rotation;
        }

        private static Vector3 GetPerpendicularAxis(Vector3 unitDir)
        {
            Vector3 candidate = Mathf.Abs(Vector3.Dot(unitDir, Vector3.right)) < 0.9f
                ? Vector3.right
                : Vector3.up;
            return Vector3.Cross(unitDir, candidate).normalized;
        }
    }
}
