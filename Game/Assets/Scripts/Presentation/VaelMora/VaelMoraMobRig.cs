using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public enum MobRigArchetype { Biped = 0, Quadruped = 1 }
    public enum MobAnimState { Idle = 0, Walk = 1, Attack = 2, Hit = 3, Death = 4, Cast = 5, Leap = 6 }

    /// <summary>
    /// Rig procedural AAA dos monstros da Fase 2 (Vael-Mora + Grande Caverna da Serpente).
    /// Sincroniza automaticamente as transformações de repouso dos ossos a partir das <c>bindposes</c> do FBX,
    /// aplica biomecânica dedicada por espécie (<see cref="VaelMoraMobGaitProfile"/>: galope rotativo predador,
    /// rastejo de morteiro, pisada colosso, guarda glacial e marcha hexápode), inclinação natural em curva,
    /// estados dedicados de conjuração (<see cref="PlayCast"/>) e salto parabólico (<see cref="PlayLeap"/>)
    /// sem sobrepor o ciclo de caminhada sobre ataques, além de pulso emissivo cristalino via MaterialPropertyBlock.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaelMoraMobRig : MonoBehaviour
    {
        public MobRigArchetype Archetype;
        [Tooltip("Altura do modelo em metros (escala as amplitudes de translação).")] public float Height = 2f;
        [Tooltip("Comprimento da passada em metros (ciclo de andar = 2 passadas).")] public float Stride = 1.2f;
        public const float StrikeSeconds = 0.24f, RecoverSeconds = 0.40f, HitSeconds = 0.32f, DeathSeconds = 1.5f;

        public MobAnimState State { get; private set; }
        public VaelMoraMobGaitProfile GaitProfile { get; private set; }
        public bool DeathFinished => State == MobAnimState.Death && _stateT >= DeathSeconds;
        public bool Bound => _bones != null && _bones.Count > 0;

        private sealed class Bone
        {
            public Transform T;
            public Quaternion RestLocal, RelRest;
            public Vector3 RestLocalPos;
            public Vector3 RestLocalScale;
            public Quaternion Acc;
        }

        private Dictionary<string, Bone> _bones;
        private Transform _space;
        private float _speed, _smoothSpeed, _yawRateDeg, _bankDeg, _phase, _t, _stateT;
        private float _windup = 0.5f, _hitT = -1f, _move01, _recoilT = -1f, _recoilAmp = 1f;
        private float _castDuration = 0.7f, _leapDuration = 0.44f, _leapArcHeight = 1.5f;
        private int _castVariant;
        private Color _castGlowColor = Color.clear;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private Color _baseMatEmission = Color.black;
        private bool _hasBaseMatEmission;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private float _seed;
        private bool _blockDirty = true;

        /// <summary>Emissão extra persistente (ex.: legibilidade no fundo escuro do labirinto). a=0 desliga.</summary>
        public Color ExtraEmission = new Color(0f, 0f, 0f, 0f);

        private void Awake() { Bind(); }

        public bool Bind()
        {
            if (Bound) return true;
            _space = transform;

            // 1. Garante alinhamento exato dos ossos do prefab com as bindposes atuais do FBX (elimina distorção de malha)
            SyncBoneRestTransformsFromBindposes();

            _bones = new Dictionary<string, Bone>();
            var inv = Quaternion.Inverse(_space.rotation);
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == _space || _bones.ContainsKey(t.name)) continue;
                if (t.GetComponent<Renderer>() != null) continue;
                _bones[t.name] = new Bone
                {
                    T = t,
                    RestLocal = t.localRotation,
                    RestLocalPos = t.localPosition,
                    RestLocalScale = t.localScale,
                    RelRest = inv * t.rotation,
                    Acc = Quaternion.identity
                };
            }

            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _seed = (Unity67IdCompat.LegacyInstanceId(this) & 1023) * 0.37f;
            GaitProfile = VaelMoraMobCombatRules.DetectGaitProfile(
                gameObject.name,
                Archetype == MobRigArchetype.Quadruped,
                _bones.ContainsKey("midleg_up.L"));

            CacheBaseEmission();
            return Bound;
        }

        /// <summary>
        /// Reconcilia os Transforms dos ossos de prefabs desempacotados com <c>sharedMesh.bindposes</c> do FBX atualizado,
        /// garantindo pose de repouso 100% fiel ao modelo 3D mesmo sem reexecutar o menu de setup no Editor.
        /// </summary>
        private void SyncBoneRestTransformsFromBindposes()
        {
            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs == null || smrs.Length == 0) return;

            SkinnedMeshRenderer best = null;
            for (int i = 0; i < smrs.Length; i++)
            {
                var r = smrs[i];
                if (r == null || r.sharedMesh == null || r.bones == null || r.bones.Length == 0) continue;
                var bp = r.sharedMesh.bindposes;
                if (bp == null || bp.Length != r.bones.Length) continue;
                if (best == null || r.name.EndsWith("_LOD0")) best = r;
            }
            if (best == null) return;

            var bones = best.bones;
            var bindposes = best.sharedMesh.bindposes;
            var smrL2W = best.transform.localToWorldMatrix;

            // Ordena por profundidade hierárquica (pais antes dos filhos) para conversão limpa de mundo → local
            var entries = new List<(Transform tf, int depth, Matrix4x4 worldMat)>(bones.Length);
            var visited = new HashSet<Transform>();
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (b == null || !b.IsChildOf(_space) || !visited.Add(b)) continue;
                var invBp = bindposes[i].inverse;
                var targetW = smrL2W * invBp;
                int depth = 0;
                for (var p = b.parent; p != null && p != _space; p = p.parent) depth++;
                entries.Add((b, depth, targetW));
            }
            entries.Sort((a, b) => a.depth.CompareTo(b.depth));

            for (int i = 0; i < entries.Count; i++)
            {
                var (tf, _, wm) = entries[i];
                Vector3 pos = wm.GetColumn(3);
                Vector3 colY = wm.GetColumn(1);
                Vector3 colZ = wm.GetColumn(2);
                if (colY.sqrMagnitude < 1e-6f || colZ.sqrMagnitude < 1e-6f) continue;
                Quaternion rot = Quaternion.LookRotation(colZ.normalized, colY.normalized);
                tf.SetPositionAndRotation(pos, rot);
            }
        }

        private void CacheBaseEmission()
        {
            _hasBaseMatEmission = false;
            _baseMatEmission = Color.black;
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                var mat = r.sharedMaterial;
                if (mat != null && mat.HasProperty(EmissionId))
                {
                    _baseMatEmission = mat.GetColor(EmissionId);
                    _hasBaseMatEmission = true;
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ API de gameplay (100% compatível + extensões AAA)
        public void SetMove(float metersPerSecond) => SetMove(metersPerSecond, 0f);

        public void SetMove(float metersPerSecond, float yawRateDegPerSec)
        {
            if (State == MobAnimState.Death) return;
            _speed = Mathf.Max(0f, metersPerSecond);
            _yawRateDeg = Mathf.Clamp(yawRateDegPerSec, -360f, 360f);
        }

        public void PlayAttack(float windupSeconds)
        {
            if (State == MobAnimState.Death) return;
            _windup = Mathf.Max(0.15f, windupSeconds);
            _castVariant = 0;
            State = MobAnimState.Attack;
            _stateT = 0f;
        }

        /// <summary>Animação dedicada de preparação/canalização de habilidade da Fase 2 com pulso cristalino.</summary>
        public void PlayCast(float castSeconds, Color castGlowColor, int variant = 0)
        {
            if (State == MobAnimState.Death) return;
            _castDuration = Mathf.Max(0.2f, castSeconds);
            _windup = _castDuration;
            _castVariant = variant;
            _castGlowColor = castGlowColor;
            State = MobAnimState.Cast;
            _stateT = 0f;
        }

        /// <summary>Animação dedicada de salto aéreo parabólico (Salto Predatório / Salto Ósseo).</summary>
        public void PlayLeap(float leapSeconds, float arcHeightMeters)
        {
            if (State == MobAnimState.Death) return;
            _leapDuration = Mathf.Max(0.18f, leapSeconds);
            _leapArcHeight = Mathf.Max(0.2f, arcHeightMeters);
            State = MobAnimState.Leap;
            _stateT = 0f;
        }

        /// <summary>Recuo aditivo curto ao disparar projéteis (ex.: Morteiro Ácido / Vórtice Corrosivo).</summary>
        public void PlayRecoil(float intensity = 1f)
        {
            if (State == MobAnimState.Death) return;
            _recoilT = 0f;
            _recoilAmp = Mathf.Clamp(intensity, 0.35f, 1.8f);
        }

        public void PlayHit()
        {
            if (State == MobAnimState.Death) return;
            _hitT = 0f; // aditivo: não cancela ataque/cast/salto
            if (State != MobAnimState.Attack && State != MobAnimState.Cast && State != MobAnimState.Leap)
            {
                State = MobAnimState.Hit;
                _stateT = 0f;
            }
        }

        public void PlayDeath()
        {
            if (State == MobAnimState.Death) return;
            State = MobAnimState.Death;
            _stateT = 0f;
            _hitT = -1f;
            _recoilT = -1f;
            _speed = 0f;
            _smoothSpeed = 0f;
            _castGlowColor = Color.clear;
        }

        public void ResetAlive()
        {
            State = MobAnimState.Idle;
            _stateT = 0f;
            _hitT = -1f;
            _recoilT = -1f;
            _speed = 0f;
            _smoothSpeed = 0f;
            _yawRateDeg = 0f;
            _bankDeg = 0f;
            _castGlowColor = Color.clear;
            UpdateMaterialFeedback(0f, 0f);
        }

        /// <summary>Editor/captura/testes: força um estado e avalia a pose no tempo t (s) desse estado.</summary>
        public void Sample(MobAnimState s, float t, float speed = 0f, float windup = 0.5f)
        {
            Bind();
            State = s;
            _stateT = t;
            _windup = Mathf.Max(0.15f, windup);
            _castDuration = _windup;
            _leapDuration = Mathf.Max(0.25f, windup);
            _speed = speed;
            _smoothSpeed = speed;
            _move01 = s == MobAnimState.Walk ? 1f : 0f;
            _phase = s == MobAnimState.Walk
                ? VaelMoraMobCombatRules.ComputeClampedPhaseStep(t, speed, Stride, 2.5f)
                : 0f;
            _t = t;
            _hitT = s == MobAnimState.Hit ? t : -1f;
            _recoilT = -1f;
            Evaluate();
        }

        private void LateUpdate()
        {
            if (!Bound) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _t += dt;
            _stateT += dt;

            if (_hitT >= 0f) { _hitT += dt; if (_hitT > HitSeconds) _hitT = -1f; }
            if (_recoilT >= 0f) { _recoilT += dt; if (_recoilT > 0.34f) _recoilT = -1f; }

            if (State == MobAnimState.Attack && _stateT > _windup + StrikeSeconds + RecoverSeconds)
            {
                State = MobAnimState.Idle;
                _stateT = 0f;
            }
            else if (State == MobAnimState.Cast && _stateT > _castDuration + 0.32f)
            {
                State = MobAnimState.Idle;
                _stateT = 0f;
                _castGlowColor = Color.clear;
            }
            else if (State == MobAnimState.Leap && _stateT > _leapDuration + 0.14f)
            {
                State = MobAnimState.Idle;
                _stateT = 0f;
            }
            else if (State == MobAnimState.Hit && _stateT > HitSeconds)
            {
                State = MobAnimState.Idle;
                _stateT = 0f;
            }

            if (State == MobAnimState.Idle || State == MobAnimState.Walk)
                State = _speed > 0.14f ? MobAnimState.Walk : MobAnimState.Idle;

            // Suavização de velocidade e inclinação natural em curvas
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, _speed, 1f - Mathf.Exp(-10f * dt));
            float targetBank = VaelMoraMobCombatRules.ComputeTurnBankDegrees(_yawRateDeg, _smoothSpeed, 13f);
            _bankDeg = Mathf.Lerp(_bankDeg, targetBank, 1f - Mathf.Exp(-8f * dt));

            // CRÍTICO AAA: nunca sobrepõe ciclo de caminhada durante Ataque, Cast, Salto ou Morte!
            bool suppressWalk = State == MobAnimState.Attack
                             || State == MobAnimState.Cast
                             || State == MobAnimState.Leap
                             || State == MobAnimState.Death;
            float targetMove = (!suppressWalk && _smoothSpeed > 0.12f) ? 1f : 0f;
            _move01 = Mathf.MoveTowards(_move01, targetMove, dt * (suppressWalk ? 11f : 5.5f));

            float maxHz = GaitProfile == VaelMoraMobGaitProfile.PredatorGallop ? 2.65f
                        : (GaitProfile == VaelMoraMobGaitProfile.ArachnidHexapod ? 2.80f : 2.10f);
            _phase += VaelMoraMobCombatRules.ComputeClampedPhaseStep(dt, _smoothSpeed, Stride, maxHz);

            Evaluate();
        }

        // ------------------------------------------------------------------ avaliação biomecânica AAA
        private void Evaluate()
        {
            foreach (var b in _bones.Values)
            {
                b.Acc = Quaternion.identity;
                b.T.localPosition = b.RestLocalPos;
                b.T.localScale = b.RestLocalScale;
            }

            Vector3 hipsOffset = Vector3.zero, rootOffset = Vector3.zero;
            float rootPitch = 0f, rootRoll = 0f, rootFlatten = 1f, rootSpread = 1f;
            bool quad = Archetype == MobRigArchetype.Quadruped;
            float castGlow01 = 0f;

            // 1. Respiração / postura viva (sempre por baixo, atenuada durante morte e transições de locomoção)
            float aliveW = State == MobAnimState.Death ? Mathf.Clamp01(1f - _stateT / 0.35f) : 1f;
            if (aliveW > 0.001f)
            {
                float idleOnly = (1f - _move01) * aliveW;
                float brFreq = GaitProfile == VaelMoraMobGaitProfile.PredatorGallop ? 2.35f
                    : (GaitProfile == VaelMoraMobGaitProfile.ColossusBiped ? 1.25f
                    : (GaitProfile == VaelMoraMobGaitProfile.MortarCrawler ? 1.75f : 1.55f));
                float br = Mathf.Sin(_t * brFreq + _seed);
                float brLag = Mathf.Sin(_t * brFreq - 0.65f + _seed);
                float headScan = Mathf.Sin(_t * 0.55f + _seed);

                Rot("chest", Vector3.right, -2.6f * br * aliveW);
                Rot("spine", Vector3.right, -1.6f * br * aliveW);
                Rot("head", Vector3.up, (8f * headScan * (1f - _move01 * 0.65f)) * aliveW);
                Rot("head", Vector3.right, 2.8f * Mathf.Sin(_t * 1.1f + _seed) * aliveW);
                Rot("tail1", Vector3.up, 9f * Mathf.Sin(_t * 1.25f + _seed) * aliveW);
                Rot("tail2", Vector3.up, 15f * Mathf.Sin(_t * 1.25f - 0.85f + _seed) * aliveW);

                if (GaitProfile == VaelMoraMobGaitProfile.MortarCrawler)
                {
                    // Saco ácido pulsante: onda de garganta/pescoço e base viscosa (sem tocar em backleg!)
                    float sacPulse = 0.5f + 0.5f * Mathf.Sin(_t * 2.2f + _seed);
                    float heave = sacPulse * sacPulse;
                    Rot("hips", Vector3.right, (2.2f * br + 3.2f * heave) * aliveW);
                    Rot("spine", Vector3.right, -3.4f * heave * idleOnly);
                    Rot("chest", Vector3.right, (-4.5f * brLag - 3.0f * heave) * aliveW);
                    Rot("neck", Vector3.right, (-5.2f * brLag + 4.0f * heave) * aliveW);
                    Rot("head", Vector3.right, 4.5f * heave * idleOnly);
                    Rot("frontleg_up.L", Vector3.forward, (3.2f * br) * idleOnly);
                    Rot("frontleg_up.R", Vector3.forward, (-3.2f * br) * idleOnly);
                    Rot("frontleg_lo.L", Vector3.right, 3.8f * heave * idleOnly);
                    Rot("frontleg_lo.R", Vector3.right, 3.8f * heave * idleOnly);
                    Rot("tail1", Vector3.right, -5.5f * brLag * idleOnly);
                    Rot("tail2", Vector3.right, 7.5f * br * idleOnly);
                    hipsOffset.y += (0.014f * br + 0.010f * heave) * Height * aliveW;
                }
                else if (GaitProfile == VaelMoraMobGaitProfile.PredatorGallop)
                {
                    // Tensão predatória baixa: agachamento de emboscada, respiração ofegante e chicote da cauda
                    float flickGate = Mathf.Max(0f, Mathf.Sin(_t * 0.72f + _seed * 1.7f));
                    flickGate = flickGate * flickGate * flickGate;
                    float tailFlick = Mathf.Sin(_t * 9.5f + _seed) * flickGate;
                    Rot("hips", Vector3.right, 5.5f * idleOnly);
                    Rot("spine", Vector3.right, (3.5f - 2.2f * br) * idleOnly);
                    Rot("chest", Vector3.right, -4.5f * br * idleOnly);
                    Rot("neck", Vector3.right, -6.5f * idleOnly + 2.4f * brLag * aliveW);
                    Rot("head", Vector3.right, -4.0f * idleOnly + 2.0f * br * aliveW);
                    Rot("head", Vector3.forward, 4.5f * headScan * idleOnly);
                    Rot("frontleg_up.L", Vector3.right, -6.5f * idleOnly);
                    Rot("frontleg_lo.L", Vector3.right, 11f * idleOnly);
                    Rot("frontleg_up.R", Vector3.right, -6.5f * idleOnly);
                    Rot("frontleg_lo.R", Vector3.right, 11f * idleOnly);
                    Rot("backleg_up.L", Vector3.right, -7.5f * idleOnly);
                    Rot("backleg_lo.L", Vector3.right, 10f * idleOnly);
                    Rot("backleg_up.R", Vector3.right, -7.5f * idleOnly);
                    Rot("backleg_lo.R", Vector3.right, 10f * idleOnly);
                    Rot("tail1", Vector3.right, (-6.5f * br + 12f * tailFlick) * aliveW);
                    Rot("tail1", Vector3.up, 14f * tailFlick * idleOnly);
                    Rot("tail2", Vector3.right, (-9f * brLag + 18f * tailFlick) * aliveW);
                    Rot("tail2", Vector3.up, -18f * tailFlick * idleOnly);
                    hipsOffset.y += (-0.030f * idleOnly + 0.012f * br * aliveW) * Height;
                }
                else if (!quad)
                {
                    // Bípedes (ColossusBiped / KnuckleGuardian): guarda viva com balanço de braços e contrarrotação do tronco
                    bool isGuardian = GaitProfile == VaelMoraMobGaitProfile.KnuckleGuardian;
                    float sway = Mathf.Sin(_t * (isGuardian ? 1.05f : 0.85f) + _seed);
                    float yawAmp = isGuardian ? 6.5f : 5.0f;
                    float armAmp = isGuardian ? 5.2f : 3.8f;

                    Rot("hips", Vector3.up, yawAmp * 0.55f * sway * idleOnly);
                    Rot("spine", Vector3.up, -yawAmp * 0.65f * sway * idleOnly);
                    Rot("chest", Vector3.up, -yawAmp * 0.85f * sway * idleOnly);
                    Rot("hips", Vector3.forward, (isGuardian ? 1.8f : 2.4f) * sway * idleOnly);
                    Rot("chest", Vector3.forward, -(isGuardian ? 1.6f : 2.2f) * sway * idleOnly);
                    if (isGuardian)
                    {
                        Rot("spine", Vector3.right, 4.5f * idleOnly);
                        Rot("head", Vector3.right, -4.0f * idleOnly);
                    }
                    Rot("head", Vector3.up, yawAmp * 0.7f * sway * idleOnly);
                    Rot("upperarm.L", Vector3.forward, (2.4f * br + armAmp * 0.45f) * aliveW);
                    Rot("upperarm.R", Vector3.forward, (-2.4f * br - armAmp * 0.45f) * aliveW);
                    Rot("upperarm.L", Vector3.right, (-armAmp * sway) * idleOnly);
                    Rot("upperarm.R", Vector3.right, (armAmp * sway) * idleOnly);
                    Rot("forearm.L", Vector3.right, (-7f - 4.5f * brLag) * idleOnly);
                    Rot("forearm.R", Vector3.right, (-7f + 4.5f * brLag) * idleOnly);
                    hipsOffset.x += 0.012f * Height * sway * idleOnly;
                    hipsOffset.y += (0.010f * br * aliveW) * Height;
                }
                else
                {
                    // Aracnídeo hexápode: estalo de pedipalpos/mandíbulas + respiração do tórax + transferência sutil de peso com patas plantadas
                    float chatterGate = Mathf.Max(0f, Mathf.Sin(_t * 0.88f + _seed * 2.1f));
                    chatterGate = chatterGate * chatterGate * chatterGate * chatterGate;
                    float mand = (5.5f * Mathf.Sin(_t * 2.8f + _seed) + 9.0f * Mathf.Sin(_t * 14.5f + _seed) * chatterGate) * aliveW;
                    float shift = Mathf.Sin(_t * 0.92f + _seed);
                    float breathKnee = 2.6f * br * idleOnly;

                    Rot("spine", Vector3.up, 3.2f * shift * idleOnly);
                    Rot("chest", Vector3.up, -3.8f * shift * idleOnly);
                    Rot("chest", Vector3.right, -2.2f * brLag * aliveW);
                    Rot("head", Vector3.forward, 4.2f * headScan * idleOnly);
                    Rot("mandible.L", Vector3.up, mand);
                    Rot("mandible.R", Vector3.up, -mand * 0.92f);
                    Rot("mandible.L", Vector3.right, 3.5f * chatterGate * idleOnly);
                    Rot("mandible.R", Vector3.right, 3.0f * chatterGate * idleOnly);

                    // Compensa coxa/canela em oposição para manter as pontas plantadas durante a respiração
                    Rot("frontleg_up.L", Vector3.right, -breathKnee);
                    Rot("frontleg_lo.L", Vector3.right, breathKnee);
                    Rot("frontleg_up.R", Vector3.right, -breathKnee);
                    Rot("frontleg_lo.R", Vector3.right, breathKnee);
                    Rot("midleg_up.L", Vector3.forward, 2.2f * br * idleOnly);
                    Rot("midleg_lo.L", Vector3.forward, -2.2f * br * idleOnly);
                    Rot("midleg_up.R", Vector3.forward, -2.2f * br * idleOnly);
                    Rot("midleg_lo.R", Vector3.forward, 2.2f * br * idleOnly);
                    Rot("tail1", Vector3.right, -4.5f * brLag * aliveW);
                    Rot("tail2", Vector3.right, -6.5f * br * aliveW);

                    hipsOffset.x += 0.011f * Height * shift * idleOnly;
                    hipsOffset.y += 0.009f * Height * br * aliveW;
                }
            }

            // 2. Locomoção dedicada por espécie (apenas quando _move01 > 0 e NÃO em ataque/cast/salto)
            float m = _move01;
            if (m > 0.001f)
            {
                EvaluateSpeciesLocomotion(m, ref hipsOffset, ref rootPitch, ref rootRoll);
            }

            // 3. Conjuração de habilidade dedicada (PlayCast)
            if (State == MobAnimState.Cast)
            {
                castGlow01 = EvaluateCastPose(ref hipsOffset, ref rootOffset, ref rootPitch, ref rootRoll);
            }

            // 4. Salto aéreo parabólico dedicado (PlayLeap)
            if (State == MobAnimState.Leap)
            {
                castGlow01 = EvaluateLeapPose(ref hipsOffset, ref rootOffset, ref rootPitch, ref rootRoll);
            }

            // 5. Ataque clássico / golpe corpo a corpo (PlayAttack)
            if (State == MobAnimState.Attack)
            {
                castGlow01 = Mathf.Max(castGlow01, EvaluateAttackPose(ref hipsOffset, ref rootOffset, ref rootPitch));
            }

            // 6. Recuo aditivo de disparo (Morteiro Ácido / Vórtice Corrosivo / Estilhaços)
            if (_recoilT >= 0f)
            {
                float rt01 = Mathf.Clamp01(_recoilT / 0.34f);
                float kick = Mathf.Sin(rt01 * Mathf.PI) * (1f - rt01 * 0.45f) * _recoilAmp;
                Rot("chest", Vector3.right, -15f * kick);
                Rot("neck", Vector3.right, -10f * kick);
                Rot("head", Vector3.right, -12f * kick);
                rootOffset.z -= 0.10f * Height * kick;
            }

            // 7. Reação de dano (aditiva, sem cancelar ataque/cast)
            float hk = _hitT >= 0f ? Mathf.Sin(Mathf.Clamp01(_hitT / HitSeconds) * Mathf.PI) : 0f;
            if (hk > 0f)
            {
                Rot("spine", Vector3.right, -9f * hk);
                Rot("chest", Vector3.right, -7f * hk);
                Rot("head", Vector3.right, -13f * hk);
                Rot("head", Vector3.forward, 7f * hk * Mathf.Sign(Mathf.Sin(_seed * 13f)));
                rootOffset.z -= 0.055f * Height * hk;
            }

            // 8. Morte animada
            if (State == MobAnimState.Death)
            {
                EvaluateDeathPose(quad, ref hipsOffset, ref rootOffset, ref rootPitch, ref rootRoll, ref rootFlatten, ref rootSpread);
            }

            // 9. Aplica rotações no espaço do personagem com máxima precisão
            foreach (var b in _bones.Values)
            {
                if (b.Acc != Quaternion.identity)
                    b.T.localRotation = b.RestLocal * Quaternion.Inverse(b.RelRest) * b.Acc * b.RelRest;
                else
                    b.T.localRotation = b.RestLocal;
            }

            if (_bones.TryGetValue("root", out var root))
            {
                var q = Quaternion.AngleAxis(rootPitch, Vector3.right) * Quaternion.AngleAxis(rootRoll, Vector3.forward);
                root.T.localRotation = root.RestLocal * Quaternion.Inverse(root.RelRest) * q * root.RelRest;
                if (!Mathf.Approximately(rootFlatten, 1f) || !Mathf.Approximately(rootSpread, 1f))
                {
                    Vector3 localUp = Quaternion.Inverse(root.RelRest) * Vector3.up;
                    Vector3 squashVec = new Vector3(
                        Mathf.Lerp(rootSpread, rootFlatten, localUp.x * localUp.x),
                        Mathf.Lerp(rootSpread, rootFlatten, localUp.y * localUp.y),
                        Mathf.Lerp(rootSpread, rootFlatten, localUp.z * localUp.z));
                    root.T.localScale = Vector3.Scale(root.RestLocalScale, squashVec);
                }
                Vector3 pivot = quad ? new Vector3(0.28f * Height, 0f, 0f) : new Vector3(0f, 0f, 0.25f * Height);
                Vector3 swing = pivot - q * pivot;
                Vector3 restInSpace = _space.InverseTransformPoint(root.T.parent.TransformPoint(root.RestLocalPos));
                root.T.position = _space.TransformPoint(restInSpace + swing + rootOffset);
            }

            if (_bones.TryGetValue("hips", out var hips))
                hips.T.position += _space.TransformVector(hipsOffset);

            // 10. Feedback visual em GPU (flash de dano + supercarga cristalina durante habilidades)
            float hitFlash = _hitT >= 0f ? 1f - Mathf.Clamp01(_hitT / HitSeconds) : 0f;
            UpdateMaterialFeedback(hitFlash, castGlow01);
        }

        private void EvaluateSpeciesLocomotion(float m, ref Vector3 hipsOffset, ref float rootPitch, ref float rootRoll)
        {
            // Inclinação natural em curva + antecipação do olhar
            rootRoll += _bankDeg * m;
            float lookLead = Mathf.Clamp(_yawRateDeg * 0.12f, -20f, 20f) * m;
            Rot("head", Vector3.up, lookLead);
            Rot("neck", Vector3.up, lookLead * 0.45f);

            switch (GaitProfile)
            {
                case VaelMoraMobGaitProfile.PredatorGallop:
                {
                    // Trote diagonal suave em baixa velocidade -> Galope rotativo felino/canino em alta velocidade!
                    float g = VaelMoraMobCombatRules.ComputeGallopBlend(_smoothSpeed, 2.3f, 5.2f);
                    float phFL = _phase;
                    float phFR = Mathf.Lerp(_phase + Mathf.PI, _phase + 0.62f, g);
                    float phBL = Mathf.Lerp(_phase + Mathf.PI, _phase + Mathf.PI + 0.15f, g);
                    float phBR = Mathf.Lerp(_phase, _phase + Mathf.PI + 0.72f, g);

                    float frontAmp = Mathf.Lerp(20f, 30f, g) * m;
                    float backAmp = Mathf.Lerp(22f, 32f, g) * m;
                    float flexAmp = Mathf.Lerp(24f, 36f, g) * m;

                    // Patas dianteiras: balanço limpo + dobra de cotovelo na fase de voo (zero torção plástica!)
                    Rot("frontleg_up.L", Vector3.right, -frontAmp * Mathf.Sin(phFL));
                    Rot("frontleg_lo.L", Vector3.right, flexAmp * Mathf.Max(0f, Mathf.Cos(phFL)) - 8f * g * m * Mathf.Max(0f, Mathf.Sin(phFL)));
                    Rot("frontleg_up.R", Vector3.right, -frontAmp * Mathf.Sin(phFR));
                    Rot("frontleg_lo.R", Vector3.right, flexAmp * Mathf.Max(0f, Mathf.Cos(phFR)) - 8f * g * m * Mathf.Max(0f, Mathf.Sin(phFR)));

                    // Patas traseiras: propulsão forte com extensão de jarrete no empurrão
                    Rot("backleg_up.L", Vector3.right, -backAmp * Mathf.Sin(phBL));
                    Rot("backleg_lo.L", Vector3.right, -flexAmp * 0.85f * Mathf.Max(0f, Mathf.Cos(phBL)));
                    Rot("backleg_up.R", Vector3.right, -backAmp * Mathf.Sin(phBR));
                    Rot("backleg_lo.R", Vector3.right, -flexAmp * 0.85f * Mathf.Max(0f, Mathf.Cos(phBR)));

                    // Coluna viva: flexão lateral no trote + flexão/extensão dorso-ventral elástica no galope!
                    float trotWave = Mathf.Sin(_phase) * (1f - g);
                    float gallopBound = Mathf.Sin(_phase + 0.35f) * g;
                    Rot("hips", Vector3.right, 9f * gallopBound * m);
                    Rot("spine", Vector3.right, -11f * gallopBound * m);
                    Rot("chest", Vector3.right, -8f * gallopBound * m);
                    Rot("spine", Vector3.up, 5.5f * trotWave * m);
                    Rot("chest", Vector3.up, -6.5f * trotWave * m);

                    // Estabilização da cabeça (mantém olhos cravados na presa durante o galope!)
                    Rot("neck", Vector3.right, 10f * gallopBound * m);
                    Rot("head", Vector3.right, 6f * gallopBound * m + 3f * Mathf.Sin(_phase * 2f) * (1f - g) * m);

                    // Cauda em chicote com atraso de fase contrabalançando o salto do galope
                    Rot("tail1", Vector3.right, -11f * Mathf.Sin(_phase - 0.55f) * g * m);
                    Rot("tail2", Vector3.right, -16f * Mathf.Sin(_phase - 1.25f) * g * m);
                    Rot("tail1", Vector3.up, (11f * trotWave - _bankDeg * 0.9f) * m);
                    Rot("tail2", Vector3.up, (16f * Mathf.Sin(_phase - 0.9f) * (1f - g) - _bankDeg * 1.3f) * m);

                    float bob = Mathf.Lerp(0.022f * Mathf.Abs(Mathf.Sin(_phase)), 0.068f * (0.5f + 0.5f * Mathf.Sin(_phase + 0.4f)), g);
                    hipsOffset.y += (bob - 0.018f) * Height * m;
                    rootPitch += (4.5f * gallopBound + 3.5f * g) * m;
                    break;
                }

                case VaelMoraMobGaitProfile.MortarCrawler:
                {
                    // Slime Atirador: puxada alternada dos dois braços com garras + onda peristáltica na base central (ZERO backleg!)
                    float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
                    float armSw = 20f * m;
                    Rot("frontleg_up.L", Vector3.right, -armSw * s);
                    Rot("frontleg_up.R", Vector3.right, armSw * s);
                    Rot("frontleg_lo.L", Vector3.right, 22f * m * Mathf.Max(0f, c));
                    Rot("frontleg_lo.R", Vector3.right, 22f * m * Mathf.Max(0f, -c));
                    Rot("frontleg_up.L", Vector3.forward, -6f * m * Mathf.Max(0f, c));
                    Rot("frontleg_up.R", Vector3.forward, 6f * m * Mathf.Max(0f, -c));

                    // Onda orgânica de lesma/morteiro no tronco e na cauda viscosa
                    float pulse = Mathf.Sin(_phase * 2f);
                    Rot("chest", Vector3.right, -5f * m * pulse + 4f * m);
                    Rot("spine", Vector3.up, 7f * m * s);
                    Rot("chest", Vector3.up, -5f * m * s);
                    Rot("head", Vector3.right, 4f * m * pulse);
                    Rot("hips", Vector3.right, 4.5f * m * pulse);
                    Rot("tail1", Vector3.up, 14f * m * Mathf.Sin(_phase - 0.7f));
                    Rot("tail2", Vector3.up, 20f * m * Mathf.Sin(_phase - 1.4f));

                    hipsOffset.y += -0.024f * Height * m * Mathf.Abs(pulse);
                    hipsOffset.z += 0.028f * Height * m * pulse;
                    break;
                }

                case VaelMoraMobGaitProfile.ColossusBiped:
                case VaelMoraMobGaitProfile.KnuckleGuardian:
                {
                    bool isGuardian = GaitProfile == VaelMoraMobGaitProfile.KnuckleGuardian;
                    float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
                    float strideSw = (isGuardian ? 24f : 22f) * m;
                    float armSw = (isGuardian ? 28f : 19f) * m;

                    Rot("thigh.L", Vector3.right, -strideSw * s);
                    Rot("thigh.R", Vector3.right, strideSw * s);
                    Rot("shin.L", Vector3.right, 34f * m * Mathf.Max(0f, c));
                    Rot("shin.R", Vector3.right, 34f * m * Mathf.Max(0f, -c));
                    Rot("foot.L", Vector3.right, -10f * m * s);
                    Rot("foot.R", Vector3.right, 10f * m * s);

                    Rot("upperarm.L", Vector3.right, armSw * s);
                    Rot("upperarm.R", Vector3.right, -armSw * s);
                    Rot("forearm.L", Vector3.right, -(isGuardian ? 20f : 14f) * m * Mathf.Max(0f, s));
                    Rot("forearm.R", Vector3.right, -(isGuardian ? 20f : 14f) * m * Mathf.Max(0f, -s));

                    // Peso sísmico: rotação de ombros, inclinação lateral pesada e pisada marcante
                    Rot("hips", Vector3.up, 7f * m * s);
                    Rot("chest", Vector3.up, -10f * m * s);
                    Rot("hips", Vector3.forward, (isGuardian ? 3.5f : 5.2f) * m * c);
                    Rot("chest", Vector3.forward, -(isGuardian ? 2.5f : 4.2f) * m * c);
                    Rot("spine", Vector3.right, (isGuardian ? 7.5f : 5.0f) * m);
                    Rot("head", Vector3.right, -(isGuardian ? 5.5f : 3.5f) * m);
                    hipsOffset.y += -(isGuardian ? 0.032f : 0.042f) * Height * m * Mathf.Abs(c) + 0.016f * Height * m;
                    break;
                }

                default: // ArachnidHexapod
                {
                    float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
                    float sw = 24f * m;
                    Rot("frontleg_up.L", Vector3.right, -sw * s); Rot("backleg_up.R", Vector3.right, -sw * s);
                    Rot("frontleg_up.R", Vector3.right, sw * s);  Rot("backleg_up.L", Vector3.right, sw * s);
                    Rot("frontleg_lo.L", Vector3.right, 30f * m * Mathf.Max(0f, c));  Rot("backleg_lo.R", Vector3.right, -30f * m * Mathf.Max(0f, c));
                    Rot("frontleg_lo.R", Vector3.right, 30f * m * Mathf.Max(0f, -c)); Rot("backleg_lo.L", Vector3.right, -30f * m * Mathf.Max(0f, -c));
                    Rot("midleg_up.L", Vector3.up, sw * 0.85f * s); Rot("midleg_up.R", Vector3.up, sw * 0.85f * s);
                    Rot("midleg_up.L", Vector3.forward, 14f * m * Mathf.Max(0f, -c)); Rot("midleg_up.R", Vector3.forward, -14f * m * Mathf.Max(0f, c));
                    Rot("midleg_lo.L", Vector3.forward, -22f * m * Mathf.Max(0f, -c)); Rot("midleg_lo.R", Vector3.forward, 22f * m * Mathf.Max(0f, c));
                    Rot("spine", Vector3.up, 5f * m * s); Rot("chest", Vector3.up, -6f * m * s);
                    Rot("head", Vector3.right, 4f * m * Mathf.Sin(_phase * 2f));
                    Rot("tail1", Vector3.up, 12f * m * s); Rot("tail2", Vector3.up, 18f * m * Mathf.Sin(_phase - 0.9f));
                    hipsOffset.y += -0.024f * Height * m * Mathf.Abs(Mathf.Sin(_phase * 2f));
                    break;
                }
            }
        }

        private float EvaluateCastPose(ref Vector3 hipsOffset, ref Vector3 rootOffset, ref float rootPitch, ref float rootRoll)
        {
            float t = _stateT;
            float wu = Mathf.Clamp01(t / Mathf.Max(0.15f, _castDuration));
            float rel = Mathf.Clamp01((t - _castDuration) / 0.28f);
            float charge = Smooth(wu) * (1f - Smooth(rel));
            float burst = Smooth(Mathf.Clamp01((t - _castDuration) / 0.12f)) * (1f - Smooth(Mathf.Clamp01((t - _castDuration - 0.12f) / 0.20f)));
            float tremor = t < _castDuration ? Mathf.Sin(t * 42f) * 1.8f * wu : 0f;

            switch (GaitProfile)
            {
                case VaelMoraMobGaitProfile.PredatorGallop:
                    if (_castVariant == 0)
                    {
                        // Salto Predatório: agacha-se como pantera comprimida pronta para explodir no ar!
                        Rot("spine", Vector3.right, 12f * charge - 10f * burst);
                        Rot("chest", Vector3.right, 10f * charge - 8f * burst);
                        Rot("neck", Vector3.right, -16f * charge + 6f * burst);
                        Rot("head", Vector3.right, -12f * charge + 8f * burst + tremor);
                        Rot("frontleg_up.L", Vector3.right, -22f * charge - 18f * burst);
                        Rot("frontleg_lo.L", Vector3.right, 38f * charge - 20f * burst);
                        Rot("frontleg_up.R", Vector3.right, -22f * charge - 18f * burst);
                        Rot("frontleg_lo.R", Vector3.right, 38f * charge - 20f * burst);
                        Rot("backleg_up.L", Vector3.right, -24f * charge + 32f * burst);
                        Rot("backleg_lo.L", Vector3.right, 30f * charge - 24f * burst);
                        Rot("backleg_up.R", Vector3.right, -24f * charge + 32f * burst);
                        Rot("backleg_lo.R", Vector3.right, 30f * charge - 24f * burst);
                        Rot("tail1", Vector3.up, Mathf.Sin(t * 16f) * 14f * charge);
                        Rot("tail2", Vector3.up, Mathf.Sin(t * 16f - 0.8f) * 20f * charge);
                        Rot("tail1", Vector3.right, -10f * charge - 14f * burst);
                        Rot("tail2", Vector3.right, -14f * charge - 18f * burst);
                        hipsOffset.y -= 0.12f * Height * charge;
                        rootOffset.z -= 0.12f * Height * charge;
                    }
                    else
                    {
                        // Estilhaços de Cristal: eriça a crista dorsal para trás e chicoteia disparando 5 espinhos!
                        Rot("chest", Vector3.right, -18f * charge + 20f * burst);
                        Rot("spine", Vector3.right, -12f * charge + 14f * burst);
                        Rot("neck", Vector3.right, -10f * charge + 10f * burst);
                        Rot("head", Vector3.right, -14f * charge + 16f * burst + tremor);
                        Rot("frontleg_up.L", Vector3.forward, 14f * charge - 6f * burst);
                        Rot("frontleg_up.R", Vector3.forward, -14f * charge + 6f * burst);
                        Rot("tail1", Vector3.right, -20f * charge + 14f * burst);
                        Rot("tail2", Vector3.right, -16f * charge + 22f * burst);
                        hipsOffset.y += 0.05f * Height * charge - 0.04f * Height * burst;
                    }
                    break;

                case VaelMoraMobGaitProfile.MortarCrawler:
                {
                    // Morteiro Ácido (eleva o canhão a 32°!) vs Vórtice Corrosivo (mira tensa + rajada)
                    float aimPitch = _castVariant == 0 ? -30f : -10f;
                    Rot("chest", Vector3.right, aimPitch * charge + 12f * burst);
                    Rot("neck", Vector3.right, (aimPitch * 0.45f) * charge + 8f * burst + tremor);
                    Rot("head", Vector3.right, (aimPitch * 0.35f) * charge + 10f * burst);
                    Rot("frontleg_up.L", Vector3.forward, 16f * charge);
                    Rot("frontleg_up.R", Vector3.forward, -16f * charge);
                    Rot("frontleg_up.L", Vector3.right, -14f * charge + 8f * burst);
                    Rot("frontleg_up.R", Vector3.right, -14f * charge + 8f * burst);
                    Rot("tail1", Vector3.right, 10f * charge - 12f * burst);
                    Rot("tail2", Vector3.right, 14f * charge - 18f * burst);
                    hipsOffset.y -= 0.06f * Height * charge;
                    rootOffset.z -= 0.08f * Height * charge + 0.12f * Height * burst;
                    break;
                }

                case VaelMoraMobGaitProfile.ColossusBiped:
                    if (_castVariant == 0)
                    {
                        // Esmagamento Sísmico: eleva ambos os braços colossais e esmaga o chão!
                        foreach (var side in Sides)
                        {
                            Rot("upperarm" + side, Vector3.right, -132f * charge - 26f * burst + tremor);
                            Rot("forearm" + side, Vector3.right, -32f * charge - 12f * burst);
                        }
                        Rot("chest", Vector3.right, -18f * charge + 30f * burst);
                        Rot("spine", Vector3.right, -10f * charge + 18f * burst);
                        Rot("neck", Vector3.right, -8f * charge + 10f * burst);
                        Rot("head", Vector3.right, -14f * charge + 14f * burst);
                        Rot("thigh.L", Vector3.right, 14f * burst); Rot("thigh.R", Vector3.right, 14f * burst);
                        Rot("shin.L", Vector3.right, 26f * burst);  Rot("shin.R", Vector3.right, 26f * burst);
                        hipsOffset.y += 0.04f * Height * charge - 0.11f * Height * burst;
                        rootOffset.z += 0.14f * Height * burst;
                    }
                    else
                    {
                        // Pulso Solar Prismático: abre os braços em cruz e ruge ao céu liberando a nova solar!
                        Rot("upperarm.L", Vector3.forward, 64f * charge + 22f * burst);
                        Rot("upperarm.R", Vector3.forward, -64f * charge - 22f * burst);
                        Rot("upperarm.L", Vector3.right, -35f * charge + tremor);
                        Rot("upperarm.R", Vector3.right, -35f * charge - tremor);
                        Rot("forearm.L", Vector3.forward, 18f * charge + 10f * burst);
                        Rot("forearm.R", Vector3.forward, -18f * charge - 10f * burst);
                        Rot("chest", Vector3.right, -22f * charge + 10f * burst);
                        Rot("spine", Vector3.right, -12f * charge + 6f * burst);
                        Rot("head", Vector3.right, -28f * charge + 12f * burst);
                        hipsOffset.y -= 0.05f * Height * charge;
                    }
                    break;

                case VaelMoraMobGaitProfile.KnuckleGuardian:
                    if (_castVariant == 0)
                    {
                        // Corte de Garras Glaciais: torção ampla para o lado direito → varredura horizontal devastadora!
                        float sweep = 42f * charge - 56f * burst;
                        Rot("hips", Vector3.up, sweep * 0.25f);
                        Rot("spine", Vector3.up, sweep * 0.45f);
                        Rot("chest", Vector3.up, sweep * 0.85f);
                        Rot("head", Vector3.up, -sweep * 0.4f);
                        Rot("upperarm.R", Vector3.right, -84f * charge - 28f * burst + tremor);
                        Rot("upperarm.R", Vector3.forward, -42f * charge + 25f * burst);
                        Rot("forearm.R", Vector3.right, -25f * charge - 12f * burst);
                        Rot("upperarm.L", Vector3.right, 24f * charge - 65f * burst);
                        Rot("forearm.L", Vector3.right, -14f * charge - 18f * burst);
                        hipsOffset.y -= 0.05f * Height * charge + 0.04f * Height * burst;
                        rootOffset.z += 0.18f * Height * burst;
                    }
                    else
                    {
                        // Prisão de Cristais Ancestrais: ergue ambas as garras canalizando linhas ley e crava no chão!
                        foreach (var side in Sides)
                        {
                            Rot("upperarm" + side, Vector3.right, -118f * charge + 10f * burst + tremor);
                            Rot("forearm" + side, Vector3.right, -22f * charge - 18f * burst);
                        }
                        Rot("upperarm.L", Vector3.forward, 26f * charge);
                        Rot("upperarm.R", Vector3.forward, -26f * charge);
                        Rot("chest", Vector3.right, -14f * charge + 26f * burst);
                        Rot("neck", Vector3.right, -8f * charge + 8f * burst);
                        Rot("head", Vector3.right, -20f * charge + 16f * burst);
                        hipsOffset.y += 0.03f * Height * charge - 0.12f * Height * burst;
                    }
                    break;

                default: // ArachnidHexapod
                    Rot("chest", Vector3.right, -20f * charge + 18f * burst);
                    Rot("head", Vector3.right, -16f * charge + 22f * burst + tremor);
                    Rot("frontleg_up.L", Vector3.right, -40f * charge + 20f * burst);
                    Rot("frontleg_up.R", Vector3.right, -40f * charge + 20f * burst);
                    Rot("frontleg_lo.L", Vector3.right, 40f * charge - 14f * burst);
                    Rot("frontleg_lo.R", Vector3.right, 40f * charge - 14f * burst);
                    Rot("mandible.L", Vector3.up, 30f * charge - 20f * burst + tremor);
                    Rot("mandible.R", Vector3.up, -30f * charge + 20f * burst - tremor);
                    Rot("tail1", Vector3.right, -16f * charge + 18f * burst);
                    Rot("tail2", Vector3.right, -20f * charge + 24f * burst);
                    hipsOffset.y -= 0.05f * Height * charge;
                    break;
            }

            return Mathf.Clamp01(Mathf.Max(charge * 1.15f, burst * 1.4f));
        }

        private float EvaluateLeapPose(ref Vector3 hipsOffset, ref Vector3 rootOffset, ref float rootPitch, ref float rootRoll)
        {
            float t01 = Mathf.Clamp01(_stateT / Mathf.Max(0.18f, _leapDuration));
            float airMask = Mathf.Sin(t01 * Mathf.PI);
            float landSquash = t01 > 0.84f ? Mathf.Sin(((t01 - 0.84f) / 0.16f) * Mathf.PI) : 0f;

            // Elevação parabólica real no espaço do modelo (compensando localScale.y)
            float scaleY = Mathf.Max(0.25f, _space.localScale.y);
            float arcLocalY = VaelMoraMobCombatRules.ComputeParabolicArcHeight(t01, _leapArcHeight) / scaleY;
            rootOffset.y += arcLocalY - 0.10f * Height * landSquash;
            rootPitch += VaelMoraMobCombatRules.ComputeLeapPitchDegrees(t01, 22f) * airMask;

            // Silhueta predatória em voo: garras dianteiras abertas alcançando a presa, traseiras estendidas atrás!
            Rot("spine", Vector3.right, -10f * airMask + 10f * landSquash);
            Rot("chest", Vector3.right, -8f * airMask + 8f * landSquash);
            Rot("head", Vector3.right, 10f * airMask);
            Rot("frontleg_up.L", Vector3.right, -42f * airMask - 12f * landSquash);
            Rot("frontleg_up.R", Vector3.right, -38f * airMask - 12f * landSquash);
            Rot("frontleg_lo.L", Vector3.right, -12f * airMask + 34f * landSquash);
            Rot("frontleg_lo.R", Vector3.right, -12f * airMask + 34f * landSquash);
            Rot("backleg_up.L", Vector3.right, 38f * airMask - 16f * landSquash);
            Rot("backleg_up.R", Vector3.right, 34f * airMask - 16f * landSquash);
            Rot("backleg_lo.L", Vector3.right, -18f * airMask + 26f * landSquash);
            Rot("backleg_lo.R", Vector3.right, -18f * airMask + 26f * landSquash);
            Rot("tail1", Vector3.right, -14f * airMask);
            Rot("tail2", Vector3.right, -18f * airMask);

            return airMask * 0.9f;
        }

        private float EvaluateAttackPose(ref Vector3 hipsOffset, ref Vector3 rootOffset, ref float rootPitch)
        {
            float t = _stateT, wu = Mathf.Clamp01(t / _windup);
            float st = Mathf.Clamp01((t - _windup) / StrikeSeconds);
            float rc = Mathf.Clamp01((t - _windup - StrikeSeconds) / RecoverSeconds);
            float prep = Smooth(wu) * (1f - Smooth(st)), hit = Smooth(st) * (1f - Smooth(rc));
            float shake = t < _windup ? Mathf.Sin(t * 38f) * 1.5f * wu : 0f;

            if (Archetype != MobRigArchetype.Quadruped)
            {
                foreach (var side in Sides)
                {
                    Rot("upperarm" + side, Vector3.right, -120f * prep - 35f * hit + shake);
                    Rot("forearm" + side, Vector3.right, -35f * prep - 10f * hit);
                }
                Rot("upperarm.L", Vector3.forward, 8f * prep - 6f * hit);
                Rot("upperarm.R", Vector3.forward, -8f * prep + 6f * hit);
                Rot("chest", Vector3.right, -16f * prep + 24f * hit);
                Rot("spine", Vector3.right, -8f * prep + 14f * hit);
                Rot("neck", Vector3.right, -6f * prep + 8f * hit);
                Rot("head", Vector3.right, -10f * prep + 12f * hit);
                Rot("thigh.L", Vector3.right, 10f * hit); Rot("thigh.R", Vector3.right, 10f * hit);
                Rot("shin.L", Vector3.right, 20f * hit);  Rot("shin.R", Vector3.right, 20f * hit);
                hipsOffset.y += 0.03f * Height * prep - 0.07f * Height * hit;
                rootOffset.z += 0.10f * Height * hit;
            }
            else if (GaitProfile == VaelMoraMobGaitProfile.MortarCrawler)
            {
                Rot("chest", Vector3.right, -20f * prep + 14f * hit);
                Rot("neck", Vector3.right, -10f * prep + 12f * hit + shake);
                Rot("head", Vector3.right, -12f * prep + 16f * hit);
                Rot("frontleg_up.L", Vector3.forward, 14f * prep - 6f * hit);
                Rot("frontleg_up.R", Vector3.forward, -14f * prep + 6f * hit);
                Rot("tail1", Vector3.right, 8f * prep - 12f * hit);
                Rot("tail2", Vector3.right, 12f * prep - 18f * hit);
                hipsOffset.y -= 0.04f * Height * prep;
                rootOffset.z -= 0.08f * Height * hit;
            }
            else
            {
                Rot("chest", Vector3.right, -18f * prep + 16f * hit);
                Rot("spine", Vector3.right, -8f * prep + 6f * hit);
                Rot("neck", Vector3.right, -12f * prep + 18f * hit);
                Rot("head", Vector3.right, -16f * prep + 22f * hit + shake);
                Rot("frontleg_up.L", Vector3.right, -36f * prep + 18f * hit);
                Rot("frontleg_up.R", Vector3.right, -36f * prep + 18f * hit);
                Rot("frontleg_lo.L", Vector3.right, 36f * prep - 12f * hit);
                Rot("frontleg_lo.R", Vector3.right, 36f * prep - 12f * hit);
                Rot("midleg_up.L", Vector3.forward, 12f * prep - 8f * hit);
                Rot("midleg_up.R", Vector3.forward, -12f * prep + 8f * hit);
                Rot("backleg_up.L", Vector3.right, 10f * prep - 14f * hit);
                Rot("backleg_up.R", Vector3.right, 10f * prep - 14f * hit);
                Rot("mandible.L", Vector3.up, 28f * prep - 18f * hit + shake);
                Rot("mandible.R", Vector3.up, -28f * prep + 18f * hit - shake);
                Rot("tail1", Vector3.right, -14f * prep + 16f * hit);
                Rot("tail2", Vector3.right, -14f * prep + 22f * hit);
                hipsOffset.y -= 0.05f * Height * prep;
                rootOffset.z += 0.24f * Height * hit - 0.06f * Height * prep;
            }
            return prep * 0.7f;
        }

        private void EvaluateDeathPose(bool quad, ref Vector3 hipsOffset, ref Vector3 rootOffset, ref float rootPitch, ref float rootRoll, ref float rootFlatten, ref float rootSpread)
        {
            float t = _stateT;
            float k1 = Smooth(Mathf.Clamp01(t / 0.45f));
            float k2 = Smooth(Mathf.Clamp01((t - 0.3f) / 0.65f));
            float k3 = Smooth(Mathf.Clamp01((t - 1.15f) / 0.35f));
            // Pequeno quique/acomodação orgânica ao atingir o chão (zera no fim de DeathSeconds)
            float settle = Mathf.Sin(Mathf.Clamp01((t - 0.78f) / 0.36f) * Mathf.PI) * (1f - k3 * 0.35f);

            if (!quad)
            {
                Rot("thigh.L", Vector3.right, -45f * k1); Rot("thigh.R", Vector3.right, -40f * k1);
                Rot("shin.L", Vector3.right, 80f * k1);   Rot("shin.R", Vector3.right, 75f * k1);
                Rot("spine", Vector3.right, 20f * k1 + 4f * settle);
                Rot("chest", Vector3.right, 15f * k1 + 5f * settle);
                Rot("head", Vector3.right, 25f * k2 - 6f * settle);
                Rot("upperarm.L", Vector3.forward, 25f * k2 + 9f * settle);
                Rot("upperarm.R", Vector3.forward, -25f * k2 - 9f * settle);
                Rot("forearm.L", Vector3.right, -18f * k2 + 8f * settle);
                Rot("forearm.R", Vector3.right, -14f * k2 + 6f * settle);
                rootPitch = 78f * k2 - 3.5f * settle;
                hipsOffset.y -= 0.25f * Height * k1;
            }
            else if (GaitProfile == VaelMoraMobGaitProfile.MortarCrawler)
            {
                Rot("frontleg_up.L", Vector3.forward, 42f * k1 + 6f * settle);
                Rot("frontleg_up.R", Vector3.forward, -42f * k1 - 6f * settle);
                Rot("frontleg_lo.L", Vector3.right, 45f * k1);
                Rot("frontleg_lo.R", Vector3.right, 45f * k1);
                Rot("chest", Vector3.right, 28f * k2 + 5f * settle);
                Rot("neck", Vector3.right, 18f * k2 + 6f * settle);
                Rot("head", Vector3.right, 32f * k2 - 5f * settle);
                Rot("tail1", Vector3.up, 20f * k2 + 8f * settle);
                Rot("tail2", Vector3.up, 28f * k2 - 10f * settle);
                rootRoll = 74f * k2 - 3.0f * settle;
                hipsOffset.y -= 0.22f * Height * k1;
            }
            else if (GaitProfile == VaelMoraMobGaitProfile.PredatorGallop)
            {
                // Colapso gelatinoso do predador: patas abrem/dobram, tronco relaxa e o corpo achata no chão (sem ossos aracnídeos).
                float squashT = Mathf.Clamp01(k1 * 0.45f + k2 * 0.55f);
                rootFlatten = Mathf.Clamp(Mathf.Lerp(1f, 0.30f, squashT) - 0.06f * settle, 0.22f, 1f);
                rootSpread = Mathf.Lerp(1f, 1.32f, squashT) + 0.08f * settle;
                Rot("frontleg_up.L", Vector3.right, -38f * k1);
                Rot("frontleg_up.R", Vector3.right, -38f * k1);
                Rot("frontleg_up.L", Vector3.forward, 26f * k2 + 5f * settle);
                Rot("frontleg_up.R", Vector3.forward, -26f * k2 - 5f * settle);
                Rot("frontleg_lo.L", Vector3.right, 58f * k1 + 5f * settle);
                Rot("frontleg_lo.R", Vector3.right, 58f * k1 + 5f * settle);
                Rot("backleg_up.L", Vector3.right, 34f * k1);
                Rot("backleg_up.R", Vector3.right, 34f * k1);
                Rot("backleg_up.L", Vector3.forward, 24f * k2 + 4f * settle);
                Rot("backleg_up.R", Vector3.forward, -24f * k2 - 4f * settle);
                Rot("backleg_lo.L", Vector3.right, -58f * k1 - 5f * settle);
                Rot("backleg_lo.R", Vector3.right, -58f * k1 - 5f * settle);
                Rot("hips", Vector3.right, 6f * k1);
                Rot("spine", Vector3.right, 10f * k2 + 3f * settle);
                Rot("chest", Vector3.right, 14f * k2 + 4f * settle);
                Rot("neck", Vector3.right, 16f * k2 - 3f * settle);
                Rot("head", Vector3.right, 22f * k2 - 4f * settle);
                Rot("tail1", Vector3.right, 14f * k2);
                Rot("tail1", Vector3.up, 18f * k2 + 6f * settle);
                Rot("tail2", Vector3.right, 18f * k2);
                Rot("tail2", Vector3.up, 26f * k2 - 8f * settle);
                rootPitch = 8f * k2;
                hipsOffset.y -= 0.08f * Height * k1;
            }
            else
            {
                foreach (var l in UpperLegs) Rot(l, Vector3.right, (l.StartsWith("front") ? -36f : 36f) * k1);
                foreach (var l in FrontLower) Rot(l, Vector3.right, 64f * k1 + 6f * settle);
                foreach (var l in BackLower) Rot(l, Vector3.right, -64f * k1 - 6f * settle);
                Rot("midleg_up.L", Vector3.forward, 38f * k1 + 5f * settle);  Rot("midleg_up.R", Vector3.forward, -38f * k1 - 5f * settle);
                Rot("midleg_lo.L", Vector3.forward, -65f * k1); Rot("midleg_lo.R", Vector3.forward, 65f * k1);
                Rot("mandible.L", Vector3.up, -16f * k2 - 8f * settle);
                Rot("mandible.R", Vector3.up, 16f * k2 + 8f * settle);
                Rot("head", Vector3.right, 30f * k2 - 5f * settle);
                Rot("tail1", Vector3.up, 25f * k2 + 8f * settle);
                Rot("tail2", Vector3.up, 32f * k2 - 10f * settle);
                rootRoll = 82f * k2 - 3.5f * settle;
                hipsOffset.y -= 0.2f * Height * k1;
            }
            rootOffset.y -= (quad ? 0.3f : 0.4f) * Height * k3;
        }

        private void Rot(string bone, Vector3 axisChar, float deg)
        {
            if (deg == 0f || !_bones.TryGetValue(bone, out var b)) return;
            b.Acc = Quaternion.AngleAxis(deg, axisChar) * b.Acc;
        }

        private void UpdateMaterialFeedback(float hitFlash, float castGlow01)
        {
            if (_renderers == null) return;
            bool hasHit = hitFlash > 0.001f;
            bool hasCastGlow = castGlow01 > 0.02f && _castGlowColor.a > 0.01f;
            bool hasExtra = ExtraEmission.a > 0f;
            bool active = hasHit || hasCastGlow || hasExtra;
            if (!active && !_blockDirty) return;

            foreach (var r in _renderers)
            {
                if (r == null) continue;
                if (!active)
                {
                    if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
                    continue;
                }
                _mpb.Clear();
                if (hasHit)
                {
                    float v = 1f + 1.55f * hitFlash;
                    _mpb.SetColor(BaseColorId, new Color(v, v * 0.92f, v * 0.85f, 1f));
                }
                if (hasCastGlow || hasExtra)
                {
                    Color em = _hasBaseMatEmission ? _baseMatEmission : Color.black;
                    if (hasExtra) em += new Color(ExtraEmission.r, ExtraEmission.g, ExtraEmission.b, 0f);
                    if (hasCastGlow)
                    {
                        float pulse = 0.72f + 0.28f * Mathf.Sin(_t * 18f);
                        float gain = castGlow01 * pulse * 1.45f;
                        em += new Color(_castGlowColor.r * gain, _castGlowColor.g * gain, _castGlowColor.b * gain, 0f);
                    }
                    em.a = 1f;
                    _mpb.SetColor(EmissionId, em);
                }
                r.SetPropertyBlock(_mpb);
            }
            _blockDirty = active;
        }

        private static readonly string[] Sides = { ".L", ".R" };
        private static readonly string[] UpperLegs = { "frontleg_up.L", "frontleg_up.R", "backleg_up.L", "backleg_up.R" };
        private static readonly string[] FrontLower = { "frontleg_lo.L", "frontleg_lo.R" };
        private static readonly string[] BackLower = { "backleg_lo.L", "backleg_lo.R" };

        private static float Smooth(float x) => x * x * (3f - 2f * x);
    }
}
