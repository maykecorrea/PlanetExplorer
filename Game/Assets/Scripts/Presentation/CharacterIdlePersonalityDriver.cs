using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Camada procedural do idle único de cada personagem, aplicada DEPOIS do Animator (LateUpdate), só enquanto ele está parado:
    /// 1) postura em músculos Humanoid (ombros baixos, braços junto ao corpo, cotovelos soltos), respiração, troca de peso, olhar;
    /// 2) tronco virado para frente nos clips de guarda gravados de lado (palco do menu), pés assentados no chão ou levitação;
    /// 3) arma segura de verdade: punho fechado, haste atravessando o punho e IK de 2 ossos levando a(s) mão(s) à empunhadura
    ///    (cajado em pé com a base no chão, espada cravada com as mãos no pomo, lâmina no ombro, rifle atravessado...).
    /// Ao sair do idle (andar, golpe, magia) o peso cai a 0 em ~0,18 s e a arma volta exatamente à calibração do combate.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed class CharacterIdlePersonalityDriver : MonoBehaviour
    {
        public IdlePersonality Personality { get; private set; }
        /// <summary>Camada completa (virar o tronco, IK da arma). Palco 3D e Nave-Mãe = true; em jogo = só a camada leve.</summary>
        public bool FullLayer { get; private set; }
        public float Weight { get; private set; }
        public bool UseUnscaledTime;
        public IdleWeaponFamily ActiveWeaponFamily { get; private set; }
        public IdleWeaponCarry ActiveCarry { get; private set; }
        public float LastFacingCorrectionDeg { get; private set; }
        public float LastGroundShiftMeters { get; private set; }
        /// <summary>Altura de bind do osso mais baixo do pé (diagnóstico de captura).</summary>
        public float RestFootHeightMeters => _restFootHeight;

        private Animator _animator;
        private HeroAnimationController _anim;
        private HumanPoseHandler _handler;
        private HumanPose _pose;
        private int[] _postureIdx = Array.Empty<int>();
        private float[] _postureVal = Array.Empty<float>();
        private int _spineLR = -1, _chestLR = -1, _upperChestLR = -1, _headTurn = -1, _neckTurn = -1, _headTilt = -1;
        private int[] _breathIdx = Array.Empty<int>();
        private float[] _breathVal = Array.Empty<float>();
        private int[] _rightFingerIdx = Array.Empty<int>(), _leftFingerIdx = Array.Empty<int>();
        private float _time;
        private float _smoothedYaw;
        private bool _yawInit;
        private float _restFootHeight = float.NaN;

        /// <summary>Permite ativar a camada viva do idle autorado em testes EditMode sem alterar o comportamento determinístico dos testes legados.</summary>
        public static bool ForceLivingMotionInEditModeForTests;

        private Transform _hips, _spine, _chest, _upperChest, _neck, _head, _lShoulder, _rShoulder;
        private Transform _rUpper, _rLower, _rHand, _lUpper, _lLower, _lHand, _lFoot, _rFoot, _lToes, _rToes;
        private int _livingAppliedFrame = -1;
        private Transform _weapon;
        private int _weaponId;
        private Vector3 _weaponDefPos;
        private Quaternion _weaponDefRot;
        private float _weaponMinY, _weaponMaxY;
        private bool _weaponHeadAtNegY;
        private bool _wroteLast;
        private Quaternion _lastHipsRot, _lastRHandRot, _lastLHandRot;
        private Vector3 _lastHipsPos;

        // Respiração (delta no pico da inspiração).
        private static readonly (string m, float v)[] BreathDelta =
        {
            ("Chest Front-Back", -0.045f), ("UpperChest Front-Back", -0.035f), ("Spine Front-Back", -0.015f),
            ("Left Shoulder Down-Up", 0.05f), ("Right Shoulder Down-Up", 0.05f), ("Head Nod Down-Up", -0.02f),
        };

        public void Configure(IdlePersonality personality, bool fullLayer)
        {
            RestoreWeapon();
            _weapon = null;
            _weaponId = 0;
            ActiveWeaponFamily = IdleWeaponFamily.None;
            ActiveCarry = IdleWeaponCarry.None;
            _wroteLast = false;
            LastFacingCorrectionDeg = 0f;
            LastGroundShiftMeters = 0f;
            _smoothedYaw = 0f;
            _yawInit = false;
            _livingAppliedFrame = -1;
            Personality = personality;
            FullLayer = fullLayer;
            if (personality == null)
            {
                Weight = 0f;
                _time = 0f;
            }
            else
            {
                if (float.IsNaN(Weight) || float.IsInfinity(Weight)) Weight = 0f;
                float startNorm = (float.IsNaN(personality.StartNormalized) || float.IsInfinity(personality.StartNormalized))
                    ? 0f : personality.StartNormalized;
                float t0 = startNorm * 7.3f;
                _time = (float.IsNaN(t0) || float.IsInfinity(t0) || Mathf.Abs(t0) > 1e6f) ? 0f : t0;
            }
            EnsureRig();
            BuildIndices();
        }

        private bool EnsureRig()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
            if (_anim == null) _anim = GetComponent<HeroAnimationController>();
            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman || !_animator.avatar.isValid) return false;
            if (_handler == null)
            {
                _handler = new HumanPoseHandler(_animator.avatar, _animator.transform);
                _pose = new HumanPose();
            }
            if (_hips == null)
            {
                _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
                _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
                _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
                _upperChest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
                _neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
                _head = _animator.GetBoneTransform(HumanBodyBones.Head);
                _lShoulder = _animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
                _rShoulder = _animator.GetBoneTransform(HumanBodyBones.RightShoulder);
                _rUpper = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rLower = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                _lUpper = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _lLower = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _lHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                _lFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _lToes = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
                _rToes = _animator.GetBoneTransform(HumanBodyBones.RightToes);
            }
            if (float.IsNaN(_restFootHeight)) _restFootHeight = MeasureBindFootHeight();
            return _hips != null && _rHand != null && _lHand != null;
        }

        private void BuildIndices()
        {
            var names = HumanTrait.MuscleName;
            var pi = new List<int>(); var pv = new List<float>();
            if (Personality != null)
                foreach (var kv in Personality.Posture)
                {
                    int i = Array.IndexOf(names, kv.Key);
                    if (i < 0) { Debug.LogWarning("[IdlePersonality] músculo desconhecido: " + kv.Key); continue; }
                    int at = pi.IndexOf(i);
                    if (at >= 0) pv[at] += kv.Value; else { pi.Add(i); pv.Add(kv.Value); }
                }
            _postureIdx = pi.ToArray(); _postureVal = pv.ToArray();
            var bi = new List<int>(); var bv = new List<float>();
            foreach (var b in BreathDelta) { int i = Array.IndexOf(names, b.m); if (i >= 0) { bi.Add(i); bv.Add(b.v); } }
            _breathIdx = bi.ToArray(); _breathVal = bv.ToArray();
            _spineLR = Array.IndexOf(names, "Spine Left-Right");
            _chestLR = Array.IndexOf(names, "Chest Left-Right");
            _upperChestLR = Array.IndexOf(names, "UpperChest Left-Right");
            _headTurn = Array.IndexOf(names, "Head Turn Left-Right");
            _neckTurn = Array.IndexOf(names, "Neck Turn Left-Right");
            _headTilt = Array.IndexOf(names, "Head Tilt Left-Right");
            var rf = new List<int>(); var lf = new List<int>();
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                if (n.IndexOf("Stretched", StringComparison.Ordinal) < 0) continue;
                if (n.StartsWith("Right", StringComparison.Ordinal)) rf.Add(i);
                else if (n.StartsWith("Left", StringComparison.Ordinal)) lf.Add(i);
            }
            _rightFingerIdx = rf.ToArray(); _leftFingerIdx = lf.ToArray();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            Tick(UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        /// <summary>Aplica a camada agora (edit mode / batch / render manual do palco). Idempotente se o Animator não reavaliou.</summary>
        public void ApplyNow(float dt) => Tick((float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) ? 0f : dt);

        private bool PoseUnchangedSinceLastWrite()
        {
            if (!_wroteLast || _hips == null) return false;
            return _hips.localRotation == _lastHipsRot && _hips.localPosition == _lastHipsPos
                   && _rHand.localRotation == _lastRHandRot && _lHand.localRotation == _lastLHandRot;
        }

        private bool IsIdleNow()
        {
            if (_anim == null) return true;
            if (_anim.IsDead || _anim.IsMountedPoseActive || _anim.IsTimedActionActive || _anim.ActionOverrideRemaining > 0f) return false;
            var st = _anim.CurrentState;
            if (st != HeroMotionState.IdleOrStop && st != HeroMotionState.AfkDanceMale && st != HeroMotionState.AfkDanceFemale) return false;
            if (!FullLayer && _anim.IsInCombatStance) return false;
            return true;
        }

        private void Tick(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) dt = 0f;
            else if (dt > 1e5f) dt = 1e5f;
            if (float.IsNaN(Weight) || float.IsInfinity(Weight)) Weight = 0f;
            else Weight = Mathf.Clamp01(Weight);
            if (float.IsNaN(_time) || float.IsInfinity(_time) || Mathf.Abs(_time) > 1e6f) _time = 0f;
            if (Personality == null || !EnsureRig()) return;
            if (_anim != null && _anim.IsMountedPoseActive)
            {
                if ((Weight > 0f || _wroteLast) && _weapon != null && _weapon.parent == _rHand) RestoreWeapon();
                Weight = 0f;
                _wroteLast = false;
                LastFacingCorrectionDeg = 0f;
                LastGroundShiftMeters = 0f;
                return;
            }
            if (Personality.PureClipIdle)
            {
                TickPureClipIdle(dt);
                return;
            }
            if (Personality.AuthoredPose && _anim != null
                && string.Equals(_anim.ActiveClipResourceName, Personality.ClipName, StringComparison.OrdinalIgnoreCase))
            {
                TickAuthored(dt);
                return;
            }
            if (PoseUnchangedSinceLastWrite())
            {
                // Pose já com a camada (Animator não reavaliou). Só reposiciona se a arma da mão foi trocada.
                Transform w = FullLayer && _rHand != null ? FindChild(_rHand, "EquippedWeapon_R") : null;
                if (w != null && Unity67IdCompat.LegacyInstanceId(w) != _weaponId && Weight > 0f) ApplyWeaponCarry();
                return;
            }
            _wroteLast = false;
            float target = IsIdleNow() ? 1f : 0f;
            float moveStep = dt / 0.18f;
            if (float.IsNaN(moveStep) || float.IsInfinity(moveStep)) moveStep = 1f;
            Weight = Application.isPlaying ? Mathf.MoveTowards(Weight, target, moveStep) : target;
            _time += dt;
            if (float.IsNaN(_time) || float.IsInfinity(_time) || Mathf.Abs(_time) > 1e6f) _time = 0f;
            if (Weight <= 0.0001f) { RestoreWeapon(); return; }

            bool clipMatches = _anim == null || string.Equals(_anim.ActiveClipResourceName, Personality.ClipName, StringComparison.OrdinalIgnoreCase);
            ApplyMuscleLayer(clipMatches);
            if (FullLayer) { ApplyFacing(dt); ApplyStanceWidth(); ApplyVertical(); ApplyGlitch(); ApplyArmClamp(); ApplyFreeHandIntent(); }
            if (FullLayer) ApplyWeaponCarry(); else RestoreWeapon();

            _lastHipsRot = _hips.localRotation; _lastHipsPos = _hips.localPosition;
            _lastRHandRot = _rHand.localRotation; _lastLHandRot = _lHand.localRotation;
            _wroteLast = true;
        }

        /// <summary>
        /// Idle parado oficial por gênero (<c>Idle_Parado_Masculino</c> / <c>Idle_Parado_Feminino</c>):
        /// reproduz o clip Humanoid 100% puro sem sobrescrever músculos, braços, punhos ou IK.
        /// </summary>
        private void TickPureClipIdle(float dt)
        {
            float target = IsIdleNow() ? 1f : 0f;
            float moveStep = dt / 0.18f;
            if (float.IsNaN(moveStep) || float.IsInfinity(moveStep)) moveStep = 1f;
            Weight = Application.isPlaying ? Mathf.MoveTowards(Weight, target, moveStep) : target;
            _time += dt;
            if (float.IsNaN(_time) || float.IsInfinity(_time) || Mathf.Abs(_time) > 1e6f) _time = 0f;
            _wroteLast = false;
            LastFacingCorrectionDeg = 0f;
            LastGroundShiftMeters = 0f;
            RefreshWeapon();
            RestoreWeapon();
        }

        /// <summary>
        /// Pose autorada à mão + camada viva de respiração, troca de peso, olhar expressivo e acompanhamento das mãos/arma em Play Mode.
        /// Mantém a assinatura de postura e empunhadura de cada um dos 34 personagens, removendo o aspecto "estátua congelada".
        /// Fora do idle (andar, golpe, bloqueio) a arma volta ao encaixe padrão.
        /// </summary>
        private void TickAuthored(float dt)
        {
            float target = IsIdleNow() ? 1f : 0f;
            float moveStep = dt / 0.18f;
            if (float.IsNaN(moveStep) || float.IsInfinity(moveStep)) moveStep = 1f;
            Weight = Application.isPlaying ? Mathf.MoveTowards(Weight, target, moveStep) : target;
            _time += dt;
            if (float.IsNaN(_time) || float.IsInfinity(_time) || Mathf.Abs(_time) > 1e6f) _time = 0f;
            _wroteLast = false;
            RefreshWeapon();
            bool on = Weight > 0.5f;
            if (_weapon != null)
            {
                if (on && ActiveWeaponFamily != IdleWeaponFamily.None) ApplyAuthoredGrip();
                else RestoreWeapon();
            }

            bool playbackFrozen = _anim != null && _anim.PlaybackFrozen;
            bool animateLiving = on && !playbackFrozen && (Application.isPlaying || ForceLivingMotionInEditModeForTests);
            Vector3 rHandDelta = Vector3.zero;
            Vector3 lHandDelta = Vector3.zero;
            float bladePitchDeg = 0f;
            float bladeYawDeg = 0f;

            if (animateLiving && (dt > 0f || _livingAppliedFrame != Time.frameCount))
            {
                _livingAppliedFrame = Time.frameCount;
                ApplyLivingAuthoredMotion(out rHandDelta, out lHandDelta, out bladePitchDeg, out bladeYawDeg);
            }

            bool hasEquippedWeapon = _weapon != null && ActiveWeaponFamily != IdleWeaponFamily.None;
            if (on && !playbackFrozen && Personality.AuthoredHandIK && (!Application.isPlaying || hasEquippedWeapon))
                ApplyAuthoredHandIK(rHandDelta, lHandDelta, bladePitchDeg, bladeYawDeg);
        }

        /// <summary>
        /// Animação viva contínua em tempo real sobre a pose autorada:
        /// - Respiração profunda visível (peito expandindo, ombros subindo, micro-contra-movimento da cabeça);
        /// - Troca natural de peso no quadril e balanço orgânico da coluna em S;
        /// - Olhar curioso/alerta ao redor com pausas naturais (multi-harmônico, sem parecer metrônomo);
        /// - Levitação suave para classes místicas (Psiônico, Gêmea Celeste, Espectro, Núcleo Primordial);
        /// - Follow-through das mãos e da arma acompanhando a respiração (nunca "pregado no ar").
        /// </summary>
        private void ApplyLivingAuthoredMotion(out Vector3 rHandLocalDelta, out Vector3 lHandLocalDelta, out float bladePitchDeg, out float bladeYawDeg)
        {
            float rawScale = Personality.LivingMotionScale;
            float safeWeight = (float.IsNaN(Weight) || float.IsInfinity(Weight)) ? 0f : Mathf.Clamp01(Weight);
            if (float.IsNaN(rawScale) || float.IsInfinity(rawScale) || rawScale <= 0.0001f || safeWeight <= 0.0001f)
            {
                rHandLocalDelta = Vector3.zero;
                lHandLocalDelta = Vector3.zero;
                bladePitchDeg = 0f;
                bladeYawDeg = 0f;
                return;
            }

            var src = Personality.Fallback ?? Personality;
            float livingScale = Mathf.Clamp01(rawScale);
            float w = safeWeight * livingScale;
            float t = (float.IsNaN(_time) || float.IsInfinity(_time) || Mathf.Abs(_time) > 1e6f) ? 0f : _time;

            float breathPeriod = Mathf.Clamp(src.BreathPeriod > 0.5f ? src.BreathPeriod : 3.8f, 2.8f, 4.8f);
            float breathScale = Mathf.Clamp(src.BreathAmount > 0.1f ? src.BreathAmount : 1f, 0.85f, 1.55f);
            float swayPeriod = Mathf.Clamp(src.SwayPeriod > 1.0f ? src.SwayPeriod : 5.6f, 4.2f, 7.2f);
            float lookPeriod = Mathf.Clamp(src.HeadLookPeriod > 1.5f ? src.HeadLookPeriod : 7.2f, 5.5f, 9.5f);

            // 1. Curva de respiração orgânica (inspiração um pouco mais viva que a expiração)
            float breathPhase = t * (Mathf.PI * 2f / breathPeriod);
            float breathRaw = 0.5f - 0.5f * Mathf.Cos(breathPhase);
            float breath = (Mathf.Pow(breathRaw, 1.25f) - 0.45f) * 2f * breathScale; // ~[-0.9 .. +1.1]
            // Follow-through atrasado para mãos/arma acompanharem o peito com inércia natural
            float handBreath = (Mathf.Pow(0.5f - 0.5f * Mathf.Cos(breathPhase - 0.45f), 1.25f) - 0.45f) * 2f * breathScale;

            // 2. Troca de peso e balanço multi-harmônico (nunca repetitivo)
            float swayPhase = t * (Mathf.PI * 2f / swayPeriod);
            float sway = Mathf.Sin(swayPhase) * 0.78f + Mathf.Sin(swayPhase * 0.47f + 1.2f) * 0.22f;
            float kneeBob = Mathf.Cos(swayPhase * 2f) * 0.5f;

            // 3. Olhar expressivo ao redor com cadência natural
            float lookPhase = t * (Mathf.PI * 2f / lookPeriod);
            float lookYaw = Mathf.Sin(lookPhase) * 0.72f + Mathf.Sin(lookPhase * 2.15f + 0.9f) * 0.28f;
            float lookTilt = Mathf.Sin(lookPhase * 0.82f + 1.7f);
            float lookNod = Mathf.Sin(lookPhase * 1.45f + 0.4f);

            Transform root = transform;
            Vector3 up = root.up;
            Vector3 right = root.right;
            Vector3 fwd = root.forward;
            float scaleY = Mathf.Max(0.2f, root.lossyScale.y);

            // Quadril: leve troca de peso lateral + micro assentamento vertical (ou levitação para místicos)
            float levitate = src.LevitateMeters > 0.001f
                ? (src.LevitateMeters * 0.55f + Mathf.Sin(t * (Mathf.PI * 2f / Mathf.Max(2.0f, src.LevitatePeriod))) * (src.LevitateMeters * 0.65f))
                : 0f;
            float hipLateral = sway * 0.015f * w;
            float hipVertical = (kneeBob * 0.0065f + breath * 0.0045f + levitate) * w;
            if (_hips != null)
            {
                _hips.position += (right * hipLateral + up * hipVertical) * scaleY;
                _hips.rotation = Quaternion.AngleAxis(sway * 2.4f * w, up)
                               * Quaternion.AngleAxis(sway * -1.1f * w, fwd)
                               * _hips.rotation;
            }

            // Coluna / Peito / Peito Superior: respiração bem perceptível + contra-balanço suave
            if (_spine != null)
            {
                _spine.rotation = Quaternion.AngleAxis(-breath * 1.6f * w, right)
                                * Quaternion.AngleAxis(sway * 2.6f * w, up)
                                * Quaternion.AngleAxis(sway * 1.5f * w, fwd)
                                * _spine.rotation;
            }
            if (_chest != null)
            {
                _chest.rotation = Quaternion.AngleAxis(-breath * 2.6f * w, right)
                                * Quaternion.AngleAxis(sway * 2.2f * w, up)
                                * Quaternion.AngleAxis(sway * 1.2f * w, fwd)
                                * _chest.rotation;
            }
            if (_upperChest != null)
            {
                _upperChest.rotation = Quaternion.AngleAxis(-breath * 1.8f * w, right)
                                     * Quaternion.AngleAxis(-sway * 1.1f * w, fwd)
                                     * _upperChest.rotation;
            }

            // Ombros sobem suavemente na inspiração e relaxam na expiração
            if (_lShoulder != null)
                _lShoulder.rotation = Quaternion.AngleAxis(breath * 2.4f * w, fwd) * _lShoulder.rotation;
            if (_rShoulder != null)
                _rShoulder.rotation = Quaternion.AngleAxis(-breath * 2.4f * w, fwd) * _rShoulder.rotation;

            // Pescoço e Cabeça: olhar vivo ao redor + leve inclinação + estabilização da respiração
            float lookDeg = Mathf.Lerp(9.5f, 15.5f, Mathf.Clamp01(src.HeadLookAmount / 0.10f));
            if (_neck != null)
            {
                _neck.rotation = Quaternion.AngleAxis(lookYaw * lookDeg * 0.36f * w, up)
                               * Quaternion.AngleAxis((breath * 0.9f + lookNod * 1.4f) * w, right)
                               * _neck.rotation;
            }
            if (_head != null)
            {
                _head.rotation = Quaternion.AngleAxis(lookYaw * lookDeg * 0.64f * w, up)
                               * Quaternion.AngleAxis((breath * 1.2f + lookNod * 2.2f) * w, right)
                               * Quaternion.AngleAxis(lookTilt * 4.2f * w, fwd)
                               * _head.rotation;
            }

            // Mãos & Arma: acompanham a respiração e a troca de peso (menores em cajados/espadas fincadas no chão)
            var carry = src.CarryFor(ActiveWeaponFamily);
            bool groundedWeapon = carry == IdleWeaponCarry.PolePlanted || carry == IdleWeaponCarry.PoleLean
                               || carry == IdleWeaponCarry.BladePlanted2H || carry == IdleWeaponCarry.BladeSideRest;
            float rScale = groundedWeapon ? 0.32f : 1.0f;

            rHandLocalDelta = new Vector3(
                sway * 0.014f * rScale,
                (handBreath * 0.017f + kneeBob * 0.005f + levitate) * rScale,
                handBreath * 0.009f * rScale) * w;

            lHandLocalDelta = new Vector3(
                sway * 0.015f,
                handBreath * 0.019f + kneeBob * 0.005f + levitate,
                -handBreath * 0.008f) * w;

            bladePitchDeg = handBreath * (groundedWeapon ? 1.0f : 3.8f) * w;
            bladeYawDeg = sway * (groundedWeapon ? 1.2f : 4.2f) * w;
        }

        /// <summary>IK de mão para os alvos do Blender: posição (2 ossos, cotovelo segue o do clip), up da mão, e giro em torno do up até a lâmina alinhar.</summary>
        private void ApplyAuthoredHandIK(Vector3 rHandLocalDelta = default, Vector3 lHandLocalDelta = default, float bladePitchDeg = 0f, float bladeYawDeg = 0f)
        {
            var p = Personality; Transform root = transform;
            bool hasMotion = rHandLocalDelta.sqrMagnitude > 1e-10f || Mathf.Abs(bladePitchDeg) > 1e-4f || Mathf.Abs(bladeYawDeg) > 1e-4f;
            Quaternion handBreathRot = hasMotion
                ? Quaternion.AngleAxis(bladeYawDeg, root.up) * Quaternion.AngleAxis(bladePitchDeg, root.right)
                : Quaternion.identity;

            if (_rUpper != null && _rLower != null && _rHand != null && p.AuthoredRHandPos != Vector3.zero)
            {
                SolveTwoBone(_rUpper, _rLower, _rHand, root.TransformPoint(p.AuthoredRHandPos + rHandLocalDelta), _rLower.position, 1f);
                bool hasWeapon = _weapon != null && ActiveWeaponFamily != IdleWeaponFamily.None;
                Vector3 rUp = handBreathRot * root.TransformDirection(p.AuthoredRHandUp);
                Vector3 rFwd = handBreathRot * root.TransformDirection(p.AuthoredRHandFwd);
                AlignHandWithForearmTwist(_rLower, _rHand, rUp, rFwd, preserveExactOrientation: hasWeapon);
                if (hasWeapon && p.AuthoredBladeDir != Vector3.zero)
                {
                    Vector3 up = _rHand.up, want = Vector3.ProjectOnPlane(handBreathRot * root.TransformDirection(p.AuthoredBladeDir), up), have = Vector3.ProjectOnPlane(_weapon.up, up);
                    if (want.sqrMagnitude > 1e-6f && have.sqrMagnitude > 1e-6f)
                        _rHand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(have, want, up), up) * _rHand.rotation;
                }
            }
            if (_lUpper != null && _lLower != null && _lHand != null && p.AuthoredLHandPos != Vector3.zero)
            {
                SolveTwoBone(_lUpper, _lLower, _lHand, root.TransformPoint(p.AuthoredLHandPos + lHandLocalDelta), _lLower.position, 1f);
                Quaternion lRot = hasMotion ? Quaternion.AngleAxis(-bladePitchDeg * 0.8f, root.right) : Quaternion.identity;
                AlignHandWithForearmTwist(_lLower, _lHand, lRot * root.TransformDirection(p.AuthoredLHandUp), lRot * root.TransformDirection(p.AuthoredLHandFwd), preserveExactOrientation: false);
            }
        }

        /// <summary>
        /// Alinha a mão ao alvo (up/fwd) dividindo a torção axial (pronação/supinação) no antebraço (72%)
        /// em vez de torcer 100% no punho — elimina distorção "candy-wrapper" no antebraço/mão sem mover a posição da mão.
        /// </summary>
        private static void AlignHandWithForearmTwist(Transform lower, Transform hand, Vector3 up, Vector3 fwd, bool preserveExactOrientation)
        {
            if (up.sqrMagnitude < 1e-6f) return;
            Quaternion wantRot = Quaternion.FromToRotation(hand.up, up.normalized) * hand.rotation;
            Vector3 handUp = wantRot * Vector3.up;
            Vector3 handFwd = wantRot * Vector3.forward;
            Vector3 wantF = Vector3.ProjectOnPlane(fwd, handUp);
            Vector3 haveF = Vector3.ProjectOnPlane(handFwd, handUp);
            if (wantF.sqrMagnitude > 1e-6f && haveF.sqrMagnitude > 1e-6f)
                wantRot = Quaternion.AngleAxis(Vector3.SignedAngle(haveF, wantF, handUp), handUp) * wantRot;

            if (lower == null)
            {
                hand.rotation = wantRot;
                return;
            }

            Vector3 forearmAxisW = hand.position - lower.position;
            if (forearmAxisW.sqrMagnitude < 1e-6f)
            {
                hand.rotation = wantRot;
                return;
            }
            Vector3 localAxis = lower.InverseTransformDirection(forearmAxisW.normalized).normalized;
            Quaternion rel = Quaternion.Inverse(lower.rotation) * wantRot;
            if (rel.w < 0f) rel = new Quaternion(-rel.x, -rel.y, -rel.z, -rel.w);

            Vector3 qv = new Vector3(rel.x, rel.y, rel.z);
            Vector3 proj = Vector3.Project(qv, localAxis);
            Quaternion twist = new Quaternion(proj.x, proj.y, proj.z, rel.w);
            float tLenSq = twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w;
            if (tLenSq > 1e-8f)
            {
                float inv = 1f / Mathf.Sqrt(tLenSq);
                twist = new Quaternion(twist.x * inv, twist.y * inv, twist.z * inv, twist.w * inv);
                if (twist.w < 0f) twist = new Quaternion(-twist.x, -twist.y, -twist.z, -twist.w);
            }
            else
            {
                twist = Quaternion.identity;
            }
            Quaternion swing = Quaternion.Inverse(twist) * rel;
            if (swing.w < 0f) swing = new Quaternion(-swing.x, -swing.y, -swing.z, -swing.w);

            // Transfere 72% da torção axial para o antebraço (mantém hand.position exato pois o eixo passa pela mão)
            Quaternion forearmTwist = Quaternion.Slerp(Quaternion.identity, twist, 0.72f);
            Quaternion wristTwist = Quaternion.Inverse(forearmTwist) * twist;
            lower.rotation = lower.rotation * forearmTwist;

            if (!preserveExactOrientation)
            {
                wristTwist = Quaternion.RotateTowards(Quaternion.identity, wristTwist, 26f);
                swing = Quaternion.RotateTowards(Quaternion.identity, swing, 32f);
            }
            hand.rotation = lower.rotation * wristTwist * swing;
        }

        /// <summary>Encaixe padrão + <see cref="IdlePersonality.AuthoredGripOffsetMeters"/> (convertido para o espaço local do osso da mão, como o encaixe padrão).</summary>
        private void ApplyAuthoredGrip()
        {
            Transform parent = _weapon.parent;
            if (parent == null) return;
            Vector3 ps = parent.lossyScale;
            float rootScale = Mathf.Max(0.1f, transform.lossyScale.y);
            Vector3 d = Personality.AuthoredGripOffsetMeters;
            Vector3 local = new Vector3(
                Mathf.Abs(ps.x) > 0.0001f ? d.x / ps.x : d.x,
                Mathf.Abs(ps.y) > 0.0001f ? d.y / ps.y : d.y,
                Mathf.Abs(ps.z) > 0.0001f ? d.z / ps.z : d.z) * rootScale;
            _weapon.localPosition = _weaponDefPos + local;
            // giro em torno do eixo dos dedos (+Y da mão) antes do encaixe padrão de 52°: devolve a lâmina ao ângulo posado no Blender
            _weapon.localRotation = Personality.AuthoredGripRotation * Quaternion.Euler(0f, Personality.AuthoredGripTwistDegrees, 0f) * _weaponDefRot;
        }

        // ---------------------------------------------------------------- músculos
        private void ApplyMuscleLayer(bool includePosture)
        {
            var p = Personality;
            Vector3 hipsPos = _hips.localPosition; Quaternion hipsRot = _hips.localRotation;
            _handler.GetHumanPose(ref _pose);
            var m = _pose.muscles;
            float w = Weight;
            if (includePosture)
                for (int i = 0; i < _postureIdx.Length; i++) m[_postureIdx[i]] += _postureVal[i] * w;

            float breath = 0.5f - 0.5f * Mathf.Cos(_time * Mathf.PI * 2f / Mathf.Max(0.8f, p.BreathPeriod));
            for (int i = 0; i < _breathIdx.Length; i++) m[_breathIdx[i]] += _breathVal[i] * breath * p.BreathAmount * w;

            float sway = Mathf.Sin(_time * Mathf.PI * 2f / Mathf.Max(0.5f, p.SwayPeriod));
            if (_spineLR >= 0) m[_spineLR] += sway * p.SwayAmount * w;
            if (_chestLR >= 0) m[_chestLR] -= sway * p.SwayAmount * 0.6f * w;
            if (_upperChestLR >= 0) m[_upperChestLR] -= sway * p.SwayAmount * 0.3f * w;

            if (p.HeadLookAmount > 0f)
            {
                float look = Mathf.Sin(_time * Mathf.PI * 2f / Mathf.Max(1f, p.HeadLookPeriod))
                             + 0.35f * Mathf.Sin(_time * Mathf.PI * 2f / Mathf.Max(1f, p.HeadLookPeriod * 0.37f) + 1.3f);
                if (_headTurn >= 0) m[_headTurn] += look * p.HeadLookAmount * w;
                if (_neckTurn >= 0) m[_neckTurn] += look * p.HeadLookAmount * 0.5f * w;
                if (_headTilt >= 0 && !p.AuthoredPose && _weapon == null)
                    m[_headTilt] += Mathf.Sin(_time * Mathf.PI * 2f / Mathf.Max(1.2f, p.HeadLookPeriod * 1.18f) + 0.85f) * (p.HeadLookAmount * 0.24f) * w;
            }
            // Glitch visual: ApplyGlitch (jitter de posição). Nunca em músculos — estalo de membro ficou feio no palco.

            // Punho fechado na(s) mão(s) que seguram arma no idle, ou curvatura anatômica relaxada quando desarmado.
            if (FullLayer && ActiveCarry != IdleWeaponCarry.None && _weapon != null)
            {
                for (int i = 0; i < _rightFingerIdx.Length; i++) m[_rightFingerIdx[i]] = Mathf.Lerp(m[_rightFingerIdx[i]], -0.55f, w);
                if (IsTwoHanded(ActiveCarry))
                    for (int i = 0; i < _leftFingerIdx.Length; i++) m[_leftFingerIdx[i]] = Mathf.Lerp(m[_leftFingerIdx[i]], -0.5f, w);
            }
            else if (FullLayer && Personality.FreeHandHip)
            {
                for (int i = 0; i < _leftFingerIdx.Length; i++) m[_leftFingerIdx[i]] = Mathf.Lerp(m[_leftFingerIdx[i]], -0.45f, w * 0.85f);
            }
            else if (FullLayer && _weapon == null)
            {
                // Dedos naturalmente relaxados em repouso (elimina mãos rígidas de manequim nos 14 avatares)
                for (int i = 0; i < _rightFingerIdx.Length; i++) m[_rightFingerIdx[i]] = Mathf.Lerp(m[_rightFingerIdx[i]], -0.18f, w * 0.72f);
                for (int i = 0; i < _leftFingerIdx.Length; i++) m[_leftFingerIdx[i]] = Mathf.Lerp(m[_leftFingerIdx[i]], -0.18f, w * 0.72f);
            }
            for (int i = 0; i < m.Length; i++) m[i] = Mathf.Clamp(m[i], -1f, 1f);
            _pose.muscles = m;
            _handler.SetHumanPose(ref _pose);
            // SetHumanPose reposiciona a pelve em espaço mundial (dobra com o palco longe da origem): devolve a pelve animada.
            _hips.localPosition = hipsPos; _hips.localRotation = hipsRot;
        }

        private static bool IsTwoHanded(IdleWeaponCarry c) =>
            c == IdleWeaponCarry.BladePlanted2H || c == IdleWeaponCarry.PoleCradle || c == IdleWeaponCarry.RifleLowReady;

        // ---------------------------------------------------------------- tronco para frente
        private void ApplyFacing(float dt)
        {
            var p = Personality;
            Transform root = _animator.transform;
            var lUL = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rUL = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (lUL == null || rUL == null || _lUpper == null || _rUpper == null) return;
            Vector3 up = Vector3.up;
            Vector3 hf = Vector3.Cross(Vector3.ProjectOnPlane(rUL.position - lUL.position, up), up);
            Vector3 cf = Vector3.Cross(Vector3.ProjectOnPlane(_rUpper.position - _lUpper.position, up), up);
            if (hf.sqrMagnitude < 1e-6f || cf.sqrMagnitude < 1e-6f) return;
            Vector3 fwd = Vector3.ProjectOnPlane(root.forward, up);
            float yaw = Vector3.SignedAngle(fwd, (hf.normalized + cf.normalized), up);
            float desired = Mathf.Sign(yaw) * Mathf.Max(0f, Mathf.Abs(yaw) - p.BladedDegrees);
            if (!_yawInit || dt <= 0f) { _smoothedYaw = desired; _yawInit = true; }
            else _smoothedYaw = Mathf.LerpAngle(_smoothedYaw, desired, 1f - Mathf.Exp(-dt / 1.2f));
            float corr = -_smoothedYaw * Mathf.Clamp01(p.FacingFix) * Weight;
            LastFacingCorrectionDeg = corr;
            if (Mathf.Abs(corr) < 0.05f) return;
            _hips.rotation = Quaternion.AngleAxis(corr, up) * _hips.rotation;
        }

        // ---------------------------------------------------------------- base larga (~largura dos ombros), peso confiante
        private void ApplyStanceWidth()
        {
            if (_lUpper == null || _rUpper == null) return;
            var lUL = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rUL = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (lUL == null || rUL == null || _lFoot == null || _rFoot == null) return;
            Vector3 up = Vector3.up;
            Vector3 right = Vector3.ProjectOnPlane(_rUpper.position - _lUpper.position, up);
            if (right.sqrMagnitude < 1e-6f) return;
            right.Normalize();
            float shoulderW = Vector3.Distance(
                Vector3.ProjectOnPlane(_lUpper.position, up) + up * _lUpper.position.y,
                Vector3.ProjectOnPlane(_rUpper.position, up) + up * _rUpper.position.y);
            float footW = Mathf.Abs(Vector3.Dot(_rFoot.position - _lFoot.position, right));
            float target = shoulderW * 1.08f;
            if (footW >= target - 0.01f) return;
            float need = (target - footW) * 0.5f;
            float maxDeg = 11f;
            void Push(Transform upper, float sign)
            {
                Vector3 hip = upper.position;
                Vector3 mid = _animator.GetBoneTransform(sign > 0f ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg) is Transform lo ? lo.position : hip + Vector3.down;
                Vector3 v = mid - hip;
                float len = v.magnitude;
                if (len < 1e-4f) return;
                float lat = Vector3.Dot(v, right) * sign;
                float want = lat + need;
                Vector3 v2 = (v + right * sign * (want - lat)).normalized * len;
                float ang = Vector3.Angle(v, v2);
                if (ang > maxDeg) v2 = Vector3.Slerp(v, v2, maxDeg / ang).normalized * len;
                upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(v, v2) * upper.rotation, Weight);
            }
            Push(lUL, -1f);
            Push(rUL, 1f);
        }

        /// <summary>Tremida de holograma: micro-deslocamento da pelve em picos curtos. Sem músculos, pra não estourar braço/pescoço.</summary>
        private void ApplyGlitch()
        {
            var p = Personality;
            if (p.GlitchAmount <= 0f || Weight <= 0f || _hips == null) return;
            float burst = Mathf.Repeat(_time * 2.35f, 1.15f);
            if (burst >= 0.14f) return;
            float s = Mathf.Sin(burst / 0.14f * Mathf.PI) * p.GlitchAmount * 0.03f * RootScale * Weight;
            float hx = Mathf.Sin(_time * 17.13f + 0.7f);
            float hz = Mathf.Sin(_time * 13.91f + 2.1f);
            float hy = Mathf.Sin(_time * 19.27f + 4.3f);
            Vector3 up = Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(_animator.transform.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            _hips.position += right * hx * s + fwd * hz * s * 0.7f + up * hy * s * 0.35f;
        }

        /// <summary>Mão livre à cintura, punho fechado — intenção, não braço morto.</summary>
        private void ApplyFreeHandIntent()
        {
            if (Personality == null || !Personality.FreeHandHip || Weight <= 0f) return;
            if (_lUpper == null || _lLower == null || _lHand == null || _hips == null) return;
            if (IsTwoHanded(ActiveCarry)) return;
            if (FindChild(_lLower, "EquippedShield_L") != null || FindChild(_lHand, "EquippedShield_L") != null) return;
            if (FindChild(_lHand, "EquippedWeapon_L") != null) return;
            Transform root = _animator.transform;
            Vector3 up = Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(root.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            float height = Mathf.Max(0.8f * RootScale, _head != null ? _head.position.y - root.position.y : 1.5f * RootScale);
            Vector3 hip = _hips.position - right * 0.16f * height + fwd * 0.05f * height - up * 0.02f * height;
            Vector3 hint = _lUpper.position - right * 0.22f * height - fwd * 0.10f * height - up * 0.08f * height;
            SolveTwoBone(_lUpper, _lLower, _lHand, hip, hint, Weight * 0.88f);
            Vector3 fingers = (-fwd * 0.45f - up * 0.55f - right * 0.15f).normalized;
            Vector3 thumb = Vector3.ProjectOnPlane(-right + fwd * 0.2f, fingers).normalized;
            if (thumb.sqrMagnitude > 1e-4f)
            {
                Quaternion want = HandRotation(_lHand, fingers, thumb, true);
                _lHand.rotation = Quaternion.Slerp(_lHand.rotation, want, Weight * 0.88f);
            }
        }

        // ---------------------------------------------------------------- braço livre junto ao corpo
        private void ApplyArmClamp()
        {
            float max = Personality.MaxArmOutDegrees;
            if (max <= 0f || _lUpper == null || _rUpper == null || _lLower == null || _rLower == null) return;
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.ProjectOnPlane(_rUpper.position - _lUpper.position, up);
            if (side.sqrMagnitude < 1e-6f) return;
            side.Normalize();
            bool hasWeapon = _weapon != null && ActiveCarry != IdleWeaponCarry.None;
            bool rightFree = !hasWeapon || ActiveCarry == IdleWeaponCarry.BladeLowReady || ActiveCarry == IdleWeaponCarry.BladeTrail;
            bool leftFree = !(hasWeapon && IsTwoHanded(ActiveCarry)) && FindChild(_lLower, "EquippedShield_L") == null;
            if (rightFree) ClampArm(_rUpper, _rLower, side, max);
            if (leftFree) ClampArm(_lUpper, _lLower, -side, max);
        }

        private void ClampArm(Transform upper, Transform lower, Vector3 outward, float maxDeg)
        {
            Vector3 v = lower.position - upper.position;
            float len = v.magnitude;
            if (len < 1e-4f) return;
            // Ângulo só na abertura lateral (gesto à frente/guarda para cima não entram).
            // Inclui braço erguido (dança): o teste antigo exigia o braço pendente e a Tecelã escapava a 86°.
            float lat = Vector3.Dot(v, outward);
            if (lat <= 0f) return;
            Vector3 rest = v - outward * lat;
            float restLen = rest.magnitude;
            if (restLen < 1e-4f) rest = Vector3.down * len;
            float ang = Mathf.Atan2(lat, restLen) * Mathf.Rad2Deg;
            if (ang <= maxDeg) return;
            float latWanted = restLen * Mathf.Tan(maxDeg * Mathf.Deg2Rad);
            Vector3 v2 = (v + outward * (latWanted - lat)).normalized * len;
            Quaternion q = Quaternion.FromToRotation(v, v2) * upper.rotation;
            upper.rotation = Quaternion.Slerp(upper.rotation, q, Weight);
        }

        // ---------------------------------------------------------------- pés no chão / levitação / quique
        private void ApplyVertical()
        {
            var p = Personality;
            Transform root = _animator.transform;
            float floorY = root.position.y;
            float scale = Mathf.Max(0.01f, root.lossyScale.y);
            float shift = 0f;
            if (!float.IsNaN(_restFootHeight))
            {
                float lowest = LowestFootY() - floorY;
                float rest = _restFootHeight * scale;
                // Só corrige afundar/flutuar dos DOIS pés (um pé erguido de propósito não conta: usa o mais baixo).
                shift = Mathf.Clamp(rest - lowest, -0.08f * scale, 0.08f * scale);
            }
            if (p.LevitateMeters > 0f)
                shift += (p.LevitateMeters + 0.35f * p.LevitateMeters * Mathf.Sin(_time * Mathf.PI * 2f / Mathf.Max(0.5f, p.LevitatePeriod))) * scale;
            if (p.BounceMeters > 0f)
                shift += -p.BounceMeters * scale * (0.5f - 0.5f * Mathf.Cos(_time * Mathf.PI * 2f / Mathf.Max(0.3f, p.BouncePeriod)));
            shift *= Weight;
            LastGroundShiftMeters = shift;
            if (Mathf.Abs(shift) > 1e-5f) _hips.position += Vector3.up * shift;
        }

        private float LowestFootY()
        {
            float y = float.PositiveInfinity;
            if (_lFoot != null) y = Mathf.Min(y, _lFoot.position.y);
            if (_rFoot != null) y = Mathf.Min(y, _rFoot.position.y);
            if (_lToes != null) y = Mathf.Min(y, _lToes.position.y);
            if (_rToes != null) y = Mathf.Min(y, _rToes.position.y);
            return float.IsInfinity(y) ? _animator.transform.position.y : y;
        }

        /// <summary>Altura do osso mais baixo do pé na pose de bind do avatar (pés planos), em espaço local do root.</summary>
        private float MeasureBindFootHeight()
        {
            try
            {
                var skel = _animator.avatar.humanDescription.skeleton;
                if (skel == null || skel.Length == 0) return float.NaN;
                var byName = new Dictionary<string, SkeletonBone>(StringComparer.Ordinal);
                foreach (var b in skel) if (!string.IsNullOrEmpty(b.name) && !byName.ContainsKey(b.name)) byName[b.name] = b;
                float best = float.PositiveInfinity;
                foreach (var t in new[] { _lFoot, _rFoot, _lToes, _rToes })
                {
                    if (t == null) continue;
                    Matrix4x4 mtx = Matrix4x4.identity;
                    var chain = new List<Transform>();
                    for (var c = t; c != null && c != _animator.transform; c = c.parent) chain.Add(c);
                    for (int i = chain.Count - 1; i >= 0; i--)
                    {
                        var c = chain[i];
                        Matrix4x4 local = byName.TryGetValue(c.name, out var sb)
                            ? Matrix4x4.TRS(sb.position, sb.rotation, sb.scale)
                            : Matrix4x4.TRS(c.localPosition, c.localRotation, c.localScale);
                        mtx = mtx * local;
                    }
                    best = Mathf.Min(best, mtx.MultiplyPoint3x4(Vector3.zero).y);
                }
                return float.IsInfinity(best) ? float.NaN : best;
            }
            catch { return float.NaN; }
        }

        // ---------------------------------------------------------------- arma
        private void RefreshWeapon()
        {
            Transform w = _rHand != null ? FindChild(_rHand, "EquippedWeapon_R") : null;
            if (w == null)
            {
                if (_weapon != null) RestoreWeapon();
                _weapon = null; _weaponId = 0; ActiveWeaponFamily = IdleWeaponFamily.None; ActiveCarry = IdleWeaponCarry.None;
                return;
            }
            if (Unity67IdCompat.LegacyInstanceId(w) == _weaponId) return;
            _weapon = w; _weaponId = Unity67IdCompat.LegacyInstanceId(w);
            _weaponDefPos = w.localPosition; _weaponDefRot = w.localRotation;
            MeasureWeaponLocalExtent(w, out _weaponMinY, out _weaponMaxY);
            var wc = GetComponent<CharacterWeaponAttachmentController>();
            string path = wc != null ? wc.ActiveRightModelPath : w.name;
            float len = (_weaponMaxY - _weaponMinY) * Mathf.Abs(w.lossyScale.y);
            ActiveWeaponFamily = CharacterIdlePersonalityCatalog.ClassifyWeapon(path, len);
            _weaponHeadAtNegY = CharacterIdlePersonalityCatalog.PoleHeadAtNegativeY(path);
            ActiveCarry = Personality.CarryFor(ActiveWeaponFamily);
            // Com escudo no antebraço esquerdo a mão esquerda não larga o escudo: estilos de 2 mãos viram 1 mão.
            if (_lLower != null && (FindChild(_lLower, "EquippedShield_L") != null || (_lHand != null && FindChild(_lHand, "EquippedShield_L") != null)))
            {
                if (ActiveCarry == IdleWeaponCarry.BladePlanted2H) ActiveCarry = IdleWeaponCarry.BladeSideRest;
                else if (ActiveCarry == IdleWeaponCarry.PoleLean || ActiveCarry == IdleWeaponCarry.PoleCradle) ActiveCarry = IdleWeaponCarry.PolePlanted;
                else if (ActiveCarry == IdleWeaponCarry.RifleLowReady) ActiveCarry = IdleWeaponCarry.RifleShoulder;
            }
        }

        private static Transform FindChild(Transform t, string name)
        {
            for (int i = 0; i < t.childCount; i++) if (t.GetChild(i).name == name) return t.GetChild(i);
            return null;
        }

        private static void MeasureWeaponLocalExtent(Transform w, out float minY, out float maxY)
        {
            minY = float.PositiveInfinity; maxY = float.NegativeInfinity;
            foreach (var mf in w.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) Encapsulate(w, mf.transform, mf.sharedMesh.bounds, ref minY, ref maxY);
            foreach (var smr in w.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) Encapsulate(w, smr.transform, smr.sharedMesh.bounds, ref minY, ref maxY);
            if (float.IsInfinity(minY)) { minY = 0f; maxY = 1f; }
        }

        private static void Encapsulate(Transform root, Transform mt, Bounds b, ref float minY, ref float maxY)
        {
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                float y = root.InverseTransformPoint(mt.TransformPoint(c)).y;
                minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
        }

        private void RestoreWeapon()
        {
            if (_weapon == null) return;
            _weapon.localPosition = _weaponDefPos;
            _weapon.localRotation = _weaponDefRot;
        }

        private void ApplyWeaponCarry()
        {
            RefreshWeapon();
            if (_weapon == null) return;
            if (ActiveCarry == IdleWeaponCarry.None) { RestoreWeapon(); return; }
            Transform root = _animator.transform;
            Vector3 up = Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(root.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            float floorY = root.position.y;
            float scale = Mathf.Max(0.01f, root.lossyScale.y);
            float height = Mathf.Max(0.8f * scale, _head.position.y - floorY);
            float wScale = Mathf.Abs(_weapon.lossyScale.y);
            bool pole = ActiveCarry == IdleWeaponCarry.PolePlanted || ActiveCarry == IdleWeaponCarry.PoleLean || ActiveCarry == IdleWeaponCarry.PoleCradle;
            // Haste com a cabeça no -Y do modelo: vira o modelo (+Y para baixo) e troca as pontas.
            float headSign = pole && _weaponHeadAtNegY ? -1f : 1f;
            float tipLen = Mathf.Max(0.2f * scale, (headSign > 0f ? _weaponMaxY : -_weaponMinY) * wScale);
            float buttLen = (headSign > 0f ? _weaponMinY : -_weaponMaxY) * wScale; // negativo = haste continua abaixo do pivô
            float len = Mathf.Max(0.2f * scale, (_weaponMaxY - _weaponMinY) * wScale);
            Vector3 rSh = _rUpper.position, lSh = _lUpper.position;
            Vector3 chest = (rSh + lSh) * 0.5f;
            float w = Weight;

            Vector3 axis; Vector3 pivot; Vector3 gripR; Vector3? gripL = null;
            Vector3 fingersR, fingersL = fwd;
            Vector3 rollHint = Vector3.zero; // se não-zero, define o "rosto" da arma (ornamento/lâmina) em vez da palma
            switch (ActiveCarry)
            {
                case IdleWeaponCarry.PolePlanted:
                case IdleWeaponCarry.PoleLean:
                {
                    bool lean = ActiveCarry == IdleWeaponCarry.PoleLean;
                    Vector3 butt = Flat(root.position) + right * (lean ? 0.27f : 0.22f) * height + fwd * (lean ? 0.13f : 0.10f) * height;
                    butt.y = floorY + 0.01f * scale;
                    // em pé: topo levemente para fora; apoiado: topo inclinado para o ombro (o peso do corpo vai na haste)
                    axis = lean ? (up - right * 0.17f - fwd * 0.04f).normalized : (up + right * 0.03f + fwd * 0.015f).normalized;
                    float gripH = (lean ? 0.62f : 0.50f) * height;
                    gripR = butt + axis * (gripH / Mathf.Max(0.3f, axis.y));
                    // pivô da arma: a base (minY) fica na base desejada; se a haste é curta, a mão escorrega e a base sobe.
                    pivot = butt - axis * buttLen;
                    float gripAlong = Vector3.Dot(gripR - pivot, axis);
                    float lo = buttLen + 0.12f * len, hi = tipLen - 0.12f * len;
                    if (gripAlong > hi) pivot += axis * (gripAlong - hi);
                    else if (gripAlong < lo) pivot -= axis * (lo - gripAlong);
                    fingersR = Vector3.ProjectOnPlane(fwd - right * 0.2f, axis).normalized;
                    fingersL = Vector3.ProjectOnPlane(fwd + right * 0.1f - right * 0.6f, axis).normalized;
                    rollHint = fwd; // ornamento (orbe/crescente) de frente no palco, não de lado contra o fundo
                    break;
                }
                case IdleWeaponCarry.PoleCradle:
                {
                    gripR = Flat(root.position) + up * (floorY + 0.50f * height) + right * 0.15f * height + fwd * 0.17f * height;
                    axis = (up * 0.62f - right * 0.62f + fwd * 0.18f).normalized;
                    gripL = gripR + axis * 0.30f * height;
                    pivot = gripR - axis * (buttLen + 0.30f * len);
                    fingersR = Vector3.ProjectOnPlane(fwd, axis).normalized;
                    fingersL = Vector3.ProjectOnPlane(fwd, axis).normalized;
                    break;
                }
                case IdleWeaponCarry.BladePlanted2H:
                {
                    float hp = Mathf.Clamp(tipLen * 0.97f, 0.42f * height, 0.58f * height);
                    gripR = Flat(root.position) + up * (floorY + hp) + fwd * 0.24f * height + right * 0.015f * height;
                    float horiz = Mathf.Sqrt(Mathf.Max(0f, tipLen * tipLen - hp * hp));
                    Vector3 tip = new Vector3(gripR.x, floorY + 0.005f * scale, gripR.z) + fwd * horiz;
                    axis = (tip - gripR).normalized;
                    pivot = gripR;
                    gripL = gripR - axis * 0.075f * height;
                    fingersR = Vector3.ProjectOnPlane(fwd - right * 0.45f, axis).normalized;
                    fingersL = Vector3.ProjectOnPlane(fwd + right * 0.45f, axis).normalized;
                    break;
                }
                case IdleWeaponCarry.BladeSideRest:
                {
                    float hp = Mathf.Clamp(tipLen * 0.97f, 0.36f * height, 0.60f * height);
                    gripR = Flat(root.position) + up * (floorY + hp) + right * 0.20f * height + fwd * 0.10f * height;
                    float horiz = Mathf.Sqrt(Mathf.Max(0f, tipLen * tipLen - hp * hp));
                    Vector3 tip = new Vector3(gripR.x, floorY + 0.005f * scale, gripR.z) + (fwd * 0.9f + right * 0.35f).normalized * horiz;
                    axis = (tip - gripR).normalized;
                    pivot = gripR;
                    fingersR = Vector3.ProjectOnPlane(fwd, axis).normalized;
                    break;
                }
                case IdleWeaponCarry.BladeShoulder:
                {
                    gripR = rSh + fwd * 0.16f * height - up * 0.17f * height - right * 0.02f * height;
                    Vector3 rest = rSh + up * 0.06f * height - fwd * 0.02f * height;
                    axis = (rest - gripR).normalized;
                    axis = (axis + (-fwd) * 0.35f).normalized;
                    pivot = gripR;
                    fingersR = Vector3.ProjectOnPlane(-right * 0.3f - up * 0.2f + fwd * 0.2f, axis).normalized;
                    break;
                }
                case IdleWeaponCarry.BladeUpright:
                {
                    // em pé, bem à direita da coxa; curvas da foice para trás (não atravessam a perna)
                    axis = (up + fwd * 0.02f + right * 0.28f).normalized;
                    float hp = Mathf.Clamp(-buttLen + 0.12f * height, 0.54f * height, 0.66f * height);
                    gripR = Flat(root.position) + up * (floorY + hp) + right * 0.42f * height + fwd * 0.12f * height;
                    pivot = gripR;
                    fingersR = Vector3.ProjectOnPlane(fwd - right * 0.25f, axis).normalized;
                    rollHint = -fwd; // plano das lâminas sagital: crescentes para trás, longe da coxa
                    break;
                }
                case IdleWeaponCarry.RifleShoulder:
                {
                    gripR = rSh + fwd * 0.13f * height - up * 0.15f * height + right * 0.01f * height;
                    axis = (up * 0.92f - fwd * 0.25f + right * 0.05f).normalized;
                    pivot = gripR;
                    fingersR = Vector3.ProjectOnPlane(fwd - right * 0.4f, axis).normalized;
                    break;
                }
                case IdleWeaponCarry.RifleLowReady:
                {
                    // baixo-pronto: atravessado na cintura/peito, cano à frente-baixo, ponta acima dos joelhos
                    gripR = Flat(root.position) + up * (floorY + 0.62f * height) + right * 0.18f * height + fwd * 0.20f * height;
                    axis = (fwd * 0.40f - right * 0.88f - up * 0.12f).normalized;
                    pivot = gripR;
                    float minTipY = floorY + 0.32f * height;
                    Vector3 tip = pivot + axis * tipLen;
                    if (tip.y < minTipY && tipLen > 1e-4f)
                    {
                        tip.y = minTipY;
                        axis = (tip - pivot).normalized;
                    }
                    gripL = gripR + axis * Mathf.Clamp(0.36f * len, 0.16f * height, 0.26f * height);
                    fingersR = Vector3.ProjectOnPlane(fwd + right * 0.3f, axis).normalized;
                    fingersL = Vector3.ProjectOnPlane(-right * 0.4f - up * 0.6f + fwd * 0.3f, axis).normalized;
                    break;
                }
                default: // Animated, BladeLowReady, BladeTrail, BladeGuard: mão do clip, só a lâmina/haste no ângulo certo
                {
                    gripR = PalmPoint(_rHand, _rHand.rotation, false);
                    Vector3 handFingers = HandFingersDir(_rHand);
                    if (ActiveCarry == IdleWeaponCarry.Animated)
                    {
                        // Atravessa o punho: perpendicular aos dedos, saindo pelo lado do polegar (sem cajado pendurado pela ponta).
                        Vector3 thumb = HandThumbDir(_rHand, handFingers, false);
                        axis = Vector3.ProjectOnPlane(thumb, handFingers).normalized;
                    }
                    else
                    {
                        float handH = gripR.y - floorY;
                        Vector3 dir = ActiveCarry == IdleWeaponCarry.BladeGuard ? (fwd * 0.75f + up * 0.55f + right * 0.08f)
                                    : ActiveCarry == IdleWeaponCarry.BladeTrail ? (-fwd * 0.55f + right * 0.25f - up * 0.6f)
                                    : (fwd * 0.72f + right * 0.18f - up * 0.52f);
                        dir.Normalize();
                        // a ponta nunca entra no chão
                        if (dir.y < 0f && tipLen > 0.01f)
                        {
                            float maxDrop = Mathf.Clamp01((handH - 0.08f * height) / tipLen);
                            if (-dir.y > maxDrop)
                            {
                                Vector3 flat = Vector3.ProjectOnPlane(dir, up).normalized;
                                dir = (flat * Mathf.Sqrt(1f - maxDrop * maxDrop) - up * maxDrop).normalized;
                            }
                        }
                        axis = dir;
                    }
                    pivot = gripR;
                    fingersR = Vector3.ProjectOnPlane(handFingers, axis);
                    if (fingersR.sqrMagnitude < 1e-4f) fingersR = Vector3.ProjectOnPlane(-up, axis);
                    fingersR.Normalize();
                    break;
                }
            }

            bool ik = ActiveCarry != IdleWeaponCarry.Animated && ActiveCarry != IdleWeaponCarry.BladeLowReady
                      && ActiveCarry != IdleWeaponCarry.BladeTrail && ActiveCarry != IdleWeaponCarry.BladeGuard;

            // Mão direita: polegar no sentido da ponta da arma (ou o oposto quando a ponta vai para baixo e o polegar fica no pomo).
            bool tipDown = Vector3.Dot(axis, up) < -0.2f && (ActiveCarry == IdleWeaponCarry.BladePlanted2H || ActiveCarry == IdleWeaponCarry.BladeSideRest);
            Vector3 thumbR = tipDown ? -axis : axis;
            Quaternion rRot = HandRotation(_rHand, fingersR, thumbR, false);
            if (ik)
            {
                Vector3 handTarget = gripR - (PalmPoint(_rHand, rRot, false) - _rHand.position);
                Vector3 hint = rSh + right * 0.30f * height - fwd * 0.12f * height - up * 0.25f * height;
                SolveTwoBone(_rUpper, _rLower, _rHand, handTarget, hint, w);
            }
            _rHand.rotation = Quaternion.Slerp(_rHand.rotation, rRot, w);

            if (gripL.HasValue)
            {
                Vector3 thumbL = tipDown ? -axis : axis;
                Quaternion lRot = HandRotation(_lHand, fingersL, thumbL, true);
                Vector3 handTarget = gripL.Value - (PalmPoint(_lHand, lRot, true) - _lHand.position);
                Vector3 hint = lSh - right * 0.30f * height - fwd * 0.12f * height - up * 0.25f * height;
                SolveTwoBone(_lUpper, _lLower, _lHand, handTarget, hint, w);
                _lHand.rotation = Quaternion.Slerp(_lHand.rotation, lRot, w);
            }

            // Arma: +Y no eixo desenhado, +Z no rosto pedido (ou na palma, mesma convenção da calibração de combate).
            Vector3 palmN = _rHand.rotation * Vector3.forward;
            Vector3 wzSrc = rollHint.sqrMagnitude > 1e-6f ? rollHint : palmN;
            Vector3 wz = Vector3.ProjectOnPlane(wzSrc, axis);
            if (wz.sqrMagnitude < 1e-4f) wz = Vector3.ProjectOnPlane(fwd, axis);
            Quaternion wRot = Quaternion.LookRotation(wz.normalized, axis * headSign);
            Vector3 wPos = pivot;
            if (!ik) wPos = PalmPoint(_rHand, _rHand.rotation, false);
            // posição/rotação desejadas em espaço local da mão, misturadas com a calibração de combate pelo peso
            Vector3 localPos = _rHand.InverseTransformPoint(wPos);
            Quaternion localRot = Quaternion.Inverse(_rHand.rotation) * wRot;
            _weapon.localPosition = Vector3.Lerp(_weaponDefPos, localPos, w);
            _weapon.localRotation = Quaternion.Slerp(_weaponDefRot, localRot, w);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private float RootScale => Mathf.Max(0.1f, _animator.transform.lossyScale.y);

        /// <summary>Centro da palma (mesmo ponto da empunhadura calibrada em CharacterWeaponAttachmentController).</summary>
        private Vector3 PalmPoint(Transform hand, Quaternion handRot, bool left)
        {
            Vector3 local = new Vector3(left ? 0.010f : -0.010f, 0.068f, 0.020f) * RootScale;
            return hand.position + handRot * local;
        }

        private Vector3 HandFingersDir(Transform hand)
        {
            var mid = hand == _rHand ? _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : _animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            if (mid != null && (mid.position - hand.position).sqrMagnitude > 1e-6f) return (mid.position - hand.position).normalized;
            return hand.rotation * Vector3.up;
        }

        private Vector3 HandThumbDir(Transform hand, Vector3 fingers, bool left)
        {
            var th = left ? _animator.GetBoneTransform(HumanBodyBones.LeftThumbProximal) : _animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
            if (th != null)
            {
                Vector3 d = Vector3.ProjectOnPlane(th.position - hand.position, fingers);
                if (d.sqrMagnitude > 1e-6f) return d.normalized;
            }
            return hand.rotation * (left ? Vector3.right : Vector3.left);
        }

        /// <summary>Rotação mundial da mão com os dedos em <paramref name="fingers"/> e o polegar em <paramref name="thumb"/>,
        /// medindo os eixos locais reais do rig (dedo médio e polegar) — vale para qualquer Humanoid.</summary>
        private Quaternion HandRotation(Transform hand, Vector3 fingers, Vector3 thumb, bool left)
        {
            Vector3 fW = HandFingersDir(hand);
            Vector3 tW = HandThumbDir(hand, fW, left);
            Quaternion inv = Quaternion.Inverse(hand.rotation);
            Vector3 fL = inv * fW, tL = inv * tW;
            Vector3 t = Vector3.ProjectOnPlane(thumb, fingers);
            if (t.sqrMagnitude < 1e-6f || fingers.sqrMagnitude < 1e-6f) return hand.rotation;
            Quaternion qLocal = Quaternion.LookRotation(fL, tL);
            Quaternion qWorld = Quaternion.LookRotation(fingers.normalized, t.normalized);
            return qWorld * Quaternion.Inverse(qLocal);
        }

        /// <summary>IK analítico de 2 ossos (ombro-cotovelo-mão) com dica de cotovelo, misturado por peso.</summary>
        private static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float weight)
        {
            if (weight <= 0f) return;
            Quaternion aRot0 = a.rotation, bRot0 = b.rotation;
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float la = (pb - pa).magnitude, lb = (pc - pb).magnitude;
            if (la < 1e-4f || lb < 1e-4f) return;
            Vector3 toT = target - pa;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (pc - pa).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(hint - pa, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(pb - pa, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.up);
            bend.Normalize();
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 elbow = pa + dir * (cosA * la) + bend * (sinA * la);
            a.rotation = Quaternion.FromToRotation(pb - pa, elbow - pa) * a.rotation;
            pb = b.position; pc = c.position;
            b.rotation = Quaternion.FromToRotation(pc - pb, (pa + dir * d) - pb) * b.rotation;
            if (weight < 1f)
            {
                a.rotation = Quaternion.Slerp(aRot0, a.rotation, weight);
                b.rotation = Quaternion.Slerp(bRot0, b.rotation, weight);
            }
        }

        private void OnDisable()
        {
            RestoreWeapon();
            _wroteLast = false;
        }

        private void OnDestroy()
        {
            _handler?.Dispose();
            _handler = null;
        }
    }
}
