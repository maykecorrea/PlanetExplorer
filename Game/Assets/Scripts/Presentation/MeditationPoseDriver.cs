using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Pose de meditação (lótus) em qualquer personagem Humanoid, sem clipe novo: escreve os músculos do avatar via
    /// HumanPoseHandler no LateUpdate (depois do Animator) e assenta a pelve no chão informado.
    /// - Pernas cruzadas (lótus), mãos sobre os joelhos com as palmas para cima, cabeça levemente inclinada.
    /// - Respiração lenta (~4,8 s): peito/ombros sobem e descem, cabeça acompanha bem pouco.
    /// Valerius Korr usa isto no topo do morro do Cenário A até entrar na party.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MeditationPoseDriver : MonoBehaviour
    {
        /// <summary>Altura do chão (Y mundial) onde ele está sentado.</summary>
        public float GroundY;
        /// <summary>Altura da articulação da pelve acima do chão, em metros por metro de altura do personagem.</summary>
        public float SeatHipHeightPerLeg = 0.2f;
        private float _legLength = 0.9f;
        /// <summary>Comprimento pelve→tornozelo na pose de bind (m mundiais); base do assentamento.</summary>
        public float LegLengthMeters => _legLength;
        public float BreathPeriodSeconds = 4.8f;
        [Range(0f, 2f)] public float BreathAmount = 1f;
        public float PhaseOffsetSeconds;

        // Lótus (valores de músculo Humanoid -1..1, conferidos em captura batch com o rig do Valerius).
        public static readonly (string muscle, float value)[] LotusPose =
        {
            // Valores achados por otimização (descida por coordenadas) contra alvos de pernas cruzadas no rig Mixamo do
            // Valerius: joelhos abertos à altura do quadril, canelas cruzadas à frente, mãos pousadas sobre os joelhos.
            // Convenção medida: Upper Leg Front-Back < 0 = flexão; In-Out > 0 = abre; Lower Leg Stretch < 0 = dobra.
            ("Spine Front-Back", 0.04f), ("Chest Front-Back", 0.03f), ("UpperChest Front-Back", 0.02f),
            ("Neck Nod Down-Up", 0.12f), ("Head Nod Down-Up", 0.22f),

            // Quadril/coxa revistos (captura comparativa pose_p1): menos abertura e menos torção da coxa, mais flexão —
            // tira o "esticão" da virilha (o vão branco entre as coxas) mantendo os joelhos baixos e abertos.
            ("Left Upper Leg Front-Back", -0.66f), ("Right Upper Leg Front-Back", -0.72f),
            ("Left Upper Leg In-Out", 0.62f), ("Right Upper Leg In-Out", 0.58f),
            ("Left Upper Leg Twist In-Out", 0.55f), ("Right Upper Leg Twist In-Out", 0.55f),
            ("Left Lower Leg Stretch", -1f), ("Right Lower Leg Stretch", -1f),
            ("Left Lower Leg Twist In-Out", 0.225f), ("Right Lower Leg Twist In-Out", 1f),
            ("Left Foot Up-Down", 1f), ("Right Foot Up-Down", 1f),
            ("Left Foot Twist In-Out", -0.24f), ("Right Foot Twist In-Out", -0.105f),

            ("Left Shoulder Down-Up", -1f), ("Right Shoulder Down-Up", -0.645f),
            ("Left Shoulder Front-Back", -1f), ("Right Shoulder Front-Back", -1f),
            ("Left Arm Down-Up", -0.27f), ("Right Arm Down-Up", -0.385f),
            ("Left Arm Front-Back", 0.165f), ("Right Arm Front-Back", 0.22f),
            ("Left Arm Twist In-Out", 0.19f), ("Right Arm Twist In-Out", 0.11f),
            ("Left Forearm Stretch", 0.865f), ("Right Forearm Stretch", 0.635f),
            ("Left Forearm Twist In-Out", 0.5f), ("Right Forearm Twist In-Out", 0.5f),
            ("Left Hand Down-Up", 0.1f), ("Right Hand Down-Up", 0.1f),
        };

        // Delta somado no pico da inspiração (seno 0..1).
        public static readonly (string muscle, float value)[] BreathDelta =
        {
            ("Chest Front-Back", -0.05f), ("UpperChest Front-Back", -0.04f), ("Spine Front-Back", -0.02f),
            ("Left Shoulder Down-Up", 0.06f), ("Right Shoulder Down-Up", 0.06f),
            ("Head Nod Down-Up", -0.03f),
        };

        private Animator _animator;
        private HumanPoseHandler _handler;
        private HumanPose _pose;
        private float[] _poseMuscles;
        private int[] _breathIdx;
        private float[] _breathVal;
        private bool _ready;
        private bool _animatorWasEnabled = true;
        private float _rootOffsetY;
        private float _standingHeight = 2f;
        private Transform _hips;
        private Vector3 _hipsLocalPos;
        private Quaternion _hipsLocalRot;

        public bool IsReady => _ready;
        public Animator TargetAnimator => _animator;

        /// <summary>Configura e já aplica a pose (serve em edit mode/batch).</summary>
        public bool Initialize(float groundY, Dictionary<string, float> overrides = null)
        {
            GroundY = groundY;
            _animator = GetComponentInChildren<Animator>(true);
            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman || !_animator.avatar.isValid)
            {
                _ready = false;
                return false;
            }

            _animator.applyRootMotion = false;
            // O HumanPoseHandler escreve direto nos ossos; com o Animator ligado, qualquer avaliação dele
            // (Rebind/Update sem controller) devolve a pose de bind por cima da meditação. Desliga enquanto medita.
            _animatorWasEnabled = _animator.enabled;
            _handler?.Dispose();
            _handler = new HumanPoseHandler(_animator.avatar, _animator.transform);
            _pose = new HumanPose();
            _handler.GetHumanPose(ref _pose);
            _standingHeight = MeasureStandingHeight(_animator);
            _legLength = MeasureLegLength(_animator, _standingHeight);
            // SetHumanPose com o root = transform do Animator aplica o transform mundial duas vezes na pelve quando o
            // personagem não está na origem: os músculos valem, mas a pelve é devolvida ao lugar original a cada frame.
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            if (_hips != null) { _hipsLocalPos = _hips.localPosition; _hipsLocalRot = _hips.localRotation; }

            _poseMuscles = new float[HumanTrait.MuscleCount];
            foreach (var m in LotusPose) SetMuscle(_poseMuscles, m.muscle, m.value);
            if (overrides != null)
                foreach (var kv in overrides) SetMuscle(_poseMuscles, kv.Key, kv.Value);

            var bi = new List<int>();
            var bv = new List<float>();
            foreach (var b in BreathDelta)
            {
                int i = Array.IndexOf(HumanTrait.MuscleName, b.muscle);
                if (i < 0) continue;
                bi.Add(i);
                bv.Add(b.value);
            }
            _breathIdx = bi.ToArray();
            _breathVal = bv.ToArray();
            _ready = true;

            // Assenta: pelve a ~10% da altura acima do chão, sem pé/joelho abaixo dele
            ApplyMuscles(0f);
            _rootOffsetY = 0f;
            SeatOnGround();
            _animator.enabled = false;
            return true;
        }

        /// <summary>Altura em pé (pose de bind) em metros mundiais: topo da cabeça ≈ cabeça + 12%.</summary>
        public float StandingHeightMeters => _standingHeight;

        private static float MeasureStandingHeight(Animator a)
        {
            float smrHeight = 0f;
            foreach (var smr in a.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smrHeight = Mathf.Max(smrHeight, smr.bounds.size.y);
            var head = a.GetBoneTransform(HumanBodyBones.Head);
            var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            if (head == null || lf == null || rf == null) return smrHeight > 0.5f ? smrHeight : 2f;
            float footY = Mathf.Min(lf.position.y, rf.position.y);
            return Mathf.Max(0.5f, Mathf.Max(smrHeight, (head.position.y - footY) * 1.12f));
        }

        private static float MeasureLegLength(Animator a, float fallbackHeight)
        {
            var hips = a.GetBoneTransform(HumanBodyBones.Hips);
            var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || lf == null || rf == null) return 0.45f * fallbackHeight;
            return Mathf.Max(0.2f, 0.5f * (Vector3.Distance(hips.position, lf.position) + Vector3.Distance(hips.position, rf.position)));
        }

        private static void SetMuscle(float[] arr, string name, float v)
        {
            int i = Array.IndexOf(HumanTrait.MuscleName, name);
            if (i >= 0) arr[i] = Mathf.Clamp(v, -1f, 1f);
        }

        private void SeatOnGround()
        {
            var hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;
            float leg = Mathf.Max(0.2f, _legLength);
            float desiredHipsY = GroundY + SeatHipHeightPerLeg * leg;
            float lowest = float.PositiveInfinity;
            foreach (var hb in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftLowerLeg,
                         HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                var t = _animator.GetBoneTransform(hb);
                if (t != null) lowest = Mathf.Min(lowest, t.position.y);
            }
            float delta = desiredHipsY - hips.position.y;
            // Pés/joelhos (articulações) ficam >= 6 cm acima do chão: a malha da bota não afunda na pedra
            float minJoint = GroundY + 0.06f * leg;
            if (!float.IsInfinity(lowest) && lowest + delta < minJoint)
                delta = minJoint - lowest;
            // Malha real (bota, saiote, capa): o 0,5% mais baixo dos vértices encosta no chão — senta na pedra sem afundar
            // e sem flutuar (pontas soltas da capa podem tocar de leve).
            if (TryMeshLowPercentileY(0.005f, out float meshLow))
                delta = GroundY + 0.01f - meshLow;
            float minHips = GroundY + 0.12f * leg;
            if (hips.position.y + delta < minHips) delta = minHips - hips.position.y;
            _rootOffsetY += delta;
            transform.position += Vector3.up * delta;
        }

        private bool TryMeshLowPercentileY(float fraction, out float y)
        {
            y = 0f;
            var ys = new List<float>(40000);
            foreach (var smr in _animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || !smr.enabled) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var vs = baked.vertices;
                var m = smr.transform.localToWorldMatrix;
                for (int i = 0; i < vs.Length; i += 2) ys.Add(m.MultiplyPoint3x4(vs[i]).y);
                if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            }
            if (ys.Count < 50) return false;
            ys.Sort();
            y = ys[Mathf.Clamp((int)(ys.Count * fraction), 0, ys.Count - 1)];
            return true;
        }

        private void ApplyMuscles(float timeSeconds)
        {
            if (!_ready) return;
            float breath = 0.5f - 0.5f * Mathf.Cos((timeSeconds + PhaseOffsetSeconds) * Mathf.PI * 2f / Mathf.Max(0.5f, BreathPeriodSeconds));
            var m = _pose.muscles;
            if (m == null || m.Length != _poseMuscles.Length) m = new float[_poseMuscles.Length];
            Array.Copy(_poseMuscles, m, m.Length);
            for (int i = 0; i < _breathIdx.Length; i++)
                m[_breathIdx[i]] = Mathf.Clamp(m[_breathIdx[i]] + _breathVal[i] * breath * BreathAmount, -1f, 1f);
            _pose.muscles = m;
            _handler.SetHumanPose(ref _pose);
            if (_hips != null) { _hips.localPosition = _hipsLocalPos; _hips.localRotation = _hipsLocalRot; }
        }

        /// <summary>Avalia a pose num instante (batch/captura).</summary>
        public void EvaluateAt(float timeSeconds) => ApplyMuscles(timeSeconds);

        /// <summary>Troca os músculos da pose (lótus + ajustes) sem remedir o rig. Usado por capturas de comparação.</summary>
        public void SetPoseOverrides(Dictionary<string, float> overrides)
        {
            if (!_ready) return;
            _poseMuscles = new float[HumanTrait.MuscleCount];
            foreach (var m in LotusPose) SetMuscle(_poseMuscles, m.muscle, m.value);
            if (overrides != null)
                foreach (var kv in overrides) SetMuscle(_poseMuscles, kv.Key, kv.Value);
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            ApplyMuscles(Time.time);
        }

        /// <summary>Sai da meditação (ex.: entrou na party): devolve a altura original para o Animator voltar a mandar.</summary>
        public void Release()
        {
            if (_ready) transform.position -= Vector3.up * _rootOffsetY;
            _rootOffsetY = 0f;
            if (_animator != null) _animator.enabled = _animatorWasEnabled;
            _ready = false;
            enabled = false;
        }

        private void OnDestroy()
        {
            _handler?.Dispose();
            _handler = null;
        }
    }
}
