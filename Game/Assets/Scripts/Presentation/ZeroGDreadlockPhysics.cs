using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Movimento secundário das dreads/cabelo/capa (spring bones verlet, 100% por código: sem Animator Controller,
    /// sem PhysX, sem pacote pago). Descobre sozinho as cadeias de ossos <c>Dread_*</c>, <c>Hair_*</c> e <c>Cape_*</c>.
    ///
    /// Três situações (tudo suave, sem tremedeira):
    /// 1) Andar/correr — as mechas ficam um pouco para trás por inércia e balançam com o passo; a direção-alvo de cada
    ///    segmento mistura cabeça e tronco (<see cref="SupportWeights"/>), porque a mecha comprida apoia nas costas.
    /// 2) Golpe — no evento <c>Impact</c> do <see cref="HeroAnimationController.ActionEvent"/> a mola afrouxa por
    ///    <see cref="AttackEnvelope"/> s e recebe um impulso suave (espalhado em <see cref="KickWindow"/> s) contra o
    ///    movimento da cabeça: o chicote acompanha o swing e volta sozinho.
    /// 3) Dano (tag "hit") — tranco curto na direção oposta ao movimento da cabeça, com amortecimento extra para a
    ///    mecha assentar naturalmente em ~0,5 s.
    /// Anti-clipping: colisores de cabeça, pescoço, tórax, costas, ombros e braços (esferas/cápsulas presas aos ossos);
    /// limite angular macio (tanh) por segmento; passos fixos de 1/60 s com alvo interpolado (independe do FPS).
    /// A mesma matemática foi validada em Blender (prova em PlanetExplorer_CONTEXTO/dreads/).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class ZeroGDreadlockPhysics : MonoBehaviour
    {
        [Header("Mola (por passo de 1/60 s)")]
        public float Stiffness = 0.060f;          // fração da distância ao alvo corrigida por passo (raiz)
        public float StiffnessTipScale = 0.45f;   // ponta = Stiffness * este fator (ponta mais solta)
        public float Damping = 0.16f;             // perda de velocidade por passo (ζ ≈ 0,4–0,55: sem quique)
        public float Inertia = 0.90f;             // fração do deslocamento do personagem aplicada direto (10% vira atraso suave)
        public float Gravity = 1.2f;              // m/s² extra na ponta (o alvo já é a pose pendurada)
        public float MaxAngleRoot = 9f;           // desvio máximo (graus) do 1º segmento em relação à pose animada
        public float MaxAngleTip = 20f;           // desvio máximo do último segmento
        [Tooltip("Quanto cada junta (raiz→ponta) segue o tronco (Spine2) em vez da cabeça: mecha apoiada nas costas.")]
        public Vector4 SupportWeights = new Vector4(0f, 0.55f, 0.85f, 1f);

        [Header("Golpe (evento Impact)")]
        public float AttackLoosen = 0.45f;        // mola até 45% mais solta durante o envelope
        public float AttackMaxAngleBonus = 6f;
        public float AttackKick = 0.35f;          // m/s na ponta, espalhado em KickWindow
        public float AttackEnvelope = 0.55f;

        [Header("Dano (tag \"hit\")")]
        public float HitKick = 0.45f;
        public float HitDampingBoost = 0.10f;
        public float HitStiffBoost = 0.35f;
        public float HitEnvelope = 0.65f;

        [Header("Geral")]
        public float KickWindow = 0.10f;
        public float SubstepHz = 60f;

        private class Joint
        {
            public Transform Bone;
            public Quaternion RestLocalRot;
            public Vector3 P, PP, TPrev, T;
            public float Len;                  // distância até a junta anterior (mundo, recalculada com a escala)
            public float RestLenBind;          // comprimento no bind (unidades da malha)
            public Vector3 RestInSupport;      // posição de repouso no espaço local do Spine2
            public float[] RestColliderDist;   // distância de repouso a cada colisor (unidades do bind)
        }

        private class Chain
        {
            public string Name;
            public readonly List<Joint> Joints = new List<Joint>();
        }

        private struct ColliderDef
        {
            public Transform A, B;             // B == null → esfera
            public Vector3 LocalA, LocalB;     // pontos nos espaços locais de A e B
            public float RadiusRatio;          // raio / comprimento de referência (Spine2→Neck→Head)
        }

        private readonly List<Chain> _chains = new List<Chain>();
        private readonly List<ColliderDef> _colliders = new List<ColliderDef>();
        private Vector3[] _colA, _colB; private float[] _colR; private bool[] _colSphere;
        private Transform _head, _neck, _spine1, _spine2;
        private float _refLenBind = 1f;
        private const float RefLenModelMeters = 0.179f; // Spine2→Neck→Head do Hero_Male_Base (medido no Blender)
        private SkinnedMeshRenderer _smr;
        private HeroAnimationController _anim;
        private bool _subscribed;
        private bool _initialized;
        private bool _simReady;
        private Vector3 _lastRoot;
        private Vector3 _lastHead;
        private Vector3 _headVel;
        private float _attackT = -1f, _hitT = -1f, _kickT = 9f, _kickSpeed;
        private Vector3 _kickDir;
        private bool _pendingAttack, _pendingHit;

        public int ActiveChainCount => _chains.Count;
        public int ActiveJointCount { get { int n = 0; foreach (var c in _chains) n += c.Joints.Count; return n; } }

        private void Start() { InitializeChains(); }

        private void OnDisable()
        {
            if (_subscribed && _anim != null) _anim.ActionEvent -= OnActionEvent;
            _subscribed = false;
            _simReady = false;
        }

        public void InitializeChains()
        {
            if (_initialized) return;
            _initialized = true;
            _chains.Clear();

            var all = GetComponentsInChildren<Transform>(true);
            foreach (var t in all)
            {
                string n = t.name;
                if (_head == null && IsBone(n, "Head")) _head = t;
                if (_neck == null && IsBone(n, "Neck")) _neck = t;
                if (_spine1 == null && IsBone(n, "Spine1")) _spine1 = t;
                if (_spine2 == null && IsBone(n, "Spine2")) _spine2 = t;
            }

            var roots = new List<Transform>();
            foreach (var t in all)
                if (IsDynamicName(t.name) && (t.parent == null || !IsDynamicName(t.parent.name)))
                    roots.Add(t);

            foreach (var root in roots)
            {
                var chain = new Chain { Name = root.name };
                for (var cur = root; cur != null; cur = cur.childCount > 0 ? FirstDynamicChild(cur) : null)
                    chain.Joints.Add(new Joint { Bone = cur, RestLocalRot = cur.localRotation });
                if (chain.Joints.Count >= 2) _chains.Add(chain);
            }

            _smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            BuildBindData(all);
        }

        private static Transform FirstDynamicChild(Transform t)
        {
            for (int i = 0; i < t.childCount; i++)
                if (IsDynamicName(t.GetChild(i).name)) return t.GetChild(i);
            return null;
        }

        private static bool IsDynamicName(string n)
        {
            return n.StartsWith("Dread_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Hair_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Cape_", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsBone(string name, string bone)
        {
            return name == bone || name.EndsWith(":" + bone, StringComparison.Ordinal) || name.EndsWith("_" + bone, StringComparison.Ordinal);
        }

        private Transform FindBone(string bone)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (IsBone(t.name, bone)) return t;
            return null;
        }

        // ---------- dados do bind pose (independem da animação em curso) ----------
        private readonly Dictionary<Transform, Matrix4x4> _bind = new Dictionary<Transform, Matrix4x4>();

        private Matrix4x4 BindOf(Transform t)
        {
            if (t == null) return Matrix4x4.identity;
            if (_bind.TryGetValue(t, out var m)) return m;
            // fora do skin (pontas _4, HeadTop_End…): pai no bind × local atual (ossos não animados = repouso)
            Quaternion localRot = t.localRotation;
            foreach (var c in _chains) foreach (var j in c.Joints) if (j.Bone == t) localRot = j.RestLocalRot;
            m = BindOf(t.parent) * Matrix4x4.TRS(t.localPosition, localRot, t.localScale);
            _bind[t] = m;
            return m;
        }

        private void BuildBindData(Transform[] all)
        {
            _bind.Clear();
            if (_smr != null && _smr.sharedMesh != null)
            {
                var bones = _smr.bones; var bp = _smr.sharedMesh.bindposes;
                for (int i = 0; i < bones.Length && i < bp.Length; i++)
                    if (bones[i] != null) _bind[bones[i]] = bp[i].inverse;
            }
            if (_smr == null || !_bind.ContainsKey(_head ?? transform))
            {
                // sem skin: usa a hierarquia atual relativa à raiz
                var rootInv = transform.worldToLocalMatrix;
                foreach (var t in all) if (!_bind.ContainsKey(t)) _bind[t] = rootInv * t.localToWorldMatrix;
            }

            Vector3 BP(Transform t) => BindOf(t).MultiplyPoint3x4(Vector3.zero);

            _refLenBind = 1f;
            if (_spine2 != null && _neck != null && _head != null)
                _refLenBind = Mathf.Max(1e-5f, Vector3.Distance(BP(_spine2), BP(_neck)) + Vector3.Distance(BP(_neck), BP(_head)));

            // colisores (raios em metros do modelo de referência → razão do comprimento de referência)
            _colliders.Clear();
            Vector3 upBind = Vector3.up;
            var hips = FindBone("Hips");
            if (hips != null && _head != null) upBind = (BP(_head) - BP(hips)).normalized;
            float u = _refLenBind / RefLenModelMeters; // unidades do bind por metro do modelo
            if (_head != null)
            {
                Vector3 headCenterBind = BP(_head) + upBind * (0.13f * u);
                Vector3 neckTopBind = BP(_head) + upBind * (0.05f * u);
                AddSphere(_head, BindOf(_head).inverse.MultiplyPoint3x4(headCenterBind), 0.095f);
                if (_neck != null) AddCapsule(_neck, Vector3.zero, _head, BindOf(_head).inverse.MultiplyPoint3x4(neckTopBind), 0.05f);
            }
            if (_spine2 != null && _neck != null) AddCapsule(_spine2, Vector3.zero, _neck, Vector3.zero, 0.11f);
            if (_spine1 != null && _spine2 != null) AddCapsule(_spine1, Vector3.zero, _spine2, Vector3.zero, 0.105f);
            foreach (var side in new[] { "Left", "Right" })
            {
                var sh = FindBone(side + "Shoulder"); var arm = FindBone(side + "Arm"); var fore = FindBone(side + "ForeArm");
                if (arm != null) AddSphere(arm, Vector3.zero, 0.06f);
                if (sh != null && arm != null) AddCapsule(sh, Vector3.zero, arm, Vector3.zero, 0.055f);
                if (arm != null && fore != null) AddCapsule(arm, Vector3.zero, fore, Vector3.zero, 0.05f);
            }

            int nc = _colliders.Count;
            _colA = new Vector3[nc]; _colB = new Vector3[nc]; _colR = new float[nc]; _colSphere = new bool[nc];

            // repouso de cada junta: comprimento, posição no Spine2 e folga para os colisores (bind)
            foreach (var c in _chains)
            {
                for (int i = 0; i < c.Joints.Count; i++)
                {
                    var j = c.Joints[i];
                    Vector3 pb = BP(j.Bone);
                    j.RestLenBind = i > 0 ? Vector3.Distance(BP(c.Joints[i - 1].Bone), pb) : 0f;
                    j.RestInSupport = _spine2 != null ? BindOf(_spine2).inverse.MultiplyPoint3x4(pb) : Vector3.zero;
                    j.RestColliderDist = new float[nc];
                    for (int k = 0; k < nc; k++)
                    {
                        var d = _colliders[k];
                        Vector3 a = BindOf(d.A).MultiplyPoint3x4(d.LocalA);
                        if (d.B == null) j.RestColliderDist[k] = Vector3.Distance(pb, a);
                        else j.RestColliderDist[k] = Vector3.Distance(pb, ClosestOnSegment(a, BindOf(d.B).MultiplyPoint3x4(d.LocalB), pb));
                    }
                }
            }
        }

        private void AddSphere(Transform a, Vector3 localA, float radiusMeters)
        {
            _colliders.Add(new ColliderDef { A = a, LocalA = localA, RadiusRatio = radiusMeters / RefLenModelMeters });
        }

        private void AddCapsule(Transform a, Vector3 localA, Transform b, Vector3 localB, float radiusMeters)
        {
            _colliders.Add(new ColliderDef { A = a, LocalA = localA, B = b, LocalB = localB, RadiusRatio = radiusMeters / RefLenModelMeters });
        }

        // ---------- eventos de golpe/dano ----------
        private void TrySubscribe()
        {
            if (_subscribed) return;
            _anim = GetComponent<HeroAnimationController>();
            if (_anim == null) return;
            _anim.ActionEvent += OnActionEvent;
            _subscribed = true;
        }

        private void OnActionEvent(HeroAnimationController.ActionEventKind kind, string tag)
        {
            if (kind != HeroAnimationController.ActionEventKind.Impact) return;
            if (string.Equals(tag, "hit", StringComparison.OrdinalIgnoreCase)) NotifyHit();
            else NotifyAttack();
        }

        /// <summary>Chicote do golpe (também pode ser chamado por skills sem evento).</summary>
        public void NotifyAttack() { _pendingAttack = true; }

        /// <summary>Tranco de dano recebido.</summary>
        public void NotifyHit() { _pendingHit = true; }

        // ---------- simulação ----------
        private void LateUpdate()
        {
            if (!_initialized) InitializeChains();
            if (_chains.Count == 0 || _head == null) return;
            TrySubscribe();
            if (_smr != null && !_smr.isVisible) { _simReady = false; return; }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.1f);

            float refLenWorld = RefLenWorld();
            float scale = refLenWorld / RefLenModelMeters;     // metros do mundo por metro do modelo
            float bindToWorld = refLenWorld / _refLenBind;

            // 1) pose animada = repouso local das mechas presas à cabeça + apoio no tronco
            foreach (var c in _chains) foreach (var j in c.Joints) j.Bone.localRotation = j.RestLocalRot;
            foreach (var c in _chains)
            {
                int n = c.Joints.Count;
                Vector3 prevHead = Vector3.zero, prevSup = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    var j = c.Joints[i];
                    Vector3 headDriven = j.Bone.position;
                    Vector3 supDriven = _spine2 != null ? _spine2.TransformPoint(j.RestInSupport) : headDriven;
                    j.Len = j.RestLenBind * bindToWorld;
                    if (i == 0) j.T = headDriven;
                    else
                    {
                        // direção do segmento = mistura (slerp) cabeça↔tronco; comprimento sempre o de repouso
                        float sw = _spine2 == null ? 0f : SupportWeightAt(i, n);
                        Vector3 dh = (headDriven - prevHead).normalized;
                        Vector3 ds = (supDriven - prevSup).normalized;
                        Vector3 dir = sw > 0f ? Vector3.Slerp(dh, ds, sw).normalized : dh;
                        j.T = c.Joints[i - 1].T + dir * j.Len;
                    }
                    prevHead = headDriven; prevSup = supDriven;
                }
            }
            UpdateColliders(scale);

            Vector3 root = transform.position;
            Vector3 headPos = _head.position;
            if (!_simReady || (root - _lastRoot).sqrMagnitude > (1.5f * scale) * (1.5f * scale))
            {
                ResetParticles();
                _lastRoot = root; _lastHead = headPos; _headVel = Vector3.zero; _simReady = true;
                return;
            }
            Vector3 rootDelta = root - _lastRoot; _lastRoot = root;
            _headVel = Vector3.Lerp(_headVel, (headPos - _lastHead) / dt, 0.5f); _lastHead = headPos;

            // 2) eventos → envelopes e impulso suave
            if (_pendingAttack || _pendingHit)
            {
                bool isHit = _pendingHit;
                if (isHit) _hitT = 0f; else _attackT = 0f;
                _kickDir = _headVel.magnitude > 0.25f * scale ? -_headVel.normalized : transform.forward;
                _kickSpeed = (isHit ? HitKick : AttackKick) * scale;
                _kickT = 0f;
                _pendingAttack = _pendingHit = false;
            }
            float ea = _attackT >= 0f ? Envelope(_attackT, AttackEnvelope, 0.06f) : 0f;
            float eh = _hitT >= 0f ? Envelope(_hitT, HitEnvelope, 0.04f) : 0f;

            // 3) passos fixos ~1/60 s com alvo interpolado
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * SubstepHz - 1e-4f), 1, 4);
            float h = dt / steps;
            float h60 = h * 60f;
            Vector3 g = Vector3.down * Gravity * scale;
            foreach (var c in _chains)
            {
                int n = c.Joints.Count;
                for (int i = 1; i < n; i++) { c.Joints[i].P += rootDelta * Inertia; c.Joints[i].PP += rootDelta * Inertia; }
                for (int s = 0; s < steps; s++)
                {
                    float a = (s + 1f) / steps;
                    var j0 = c.Joints[0];
                    j0.P = Vector3.Lerp(j0.TPrev, j0.T, a);
                    for (int i = 1; i < n; i++)
                    {
                        var j = c.Joints[i]; var jp = c.Joints[i - 1];
                        float depth = (float)i / (n - 1);
                        Vector3 tk = Vector3.Lerp(j.TPrev, j.T, a);
                        Vector3 tkParent = Vector3.Lerp(jp.TPrev, jp.T, a);

                        float stiff = Stiffness * (1f - (1f - StiffnessTipScale) * depth);
                        stiff *= (1f - AttackLoosen * ea) * (1f + HitStiffBoost * eh);
                        float damp = Damping + HitDampingBoost * eh;
                        float ks = 1f - Mathf.Pow(1f - Mathf.Clamp01(stiff), h60);
                        float ds = 1f - Mathf.Pow(1f - Mathf.Clamp01(damp), h60);

                        Vector3 v = (j.P - j.PP) * (1f - ds);
                        j.PP = j.P;
                        j.P = j.P + v + (tk - j.P) * ks + g * (h * h * depth);
                        if (_kickT < KickWindow) j.P += _kickDir * (_kickSpeed / KickWindow) * (h * h * depth);

                        // limite angular macio em relação à direção animada
                        Vector3 restDir = (tk - tkParent);
                        Vector3 d = j.P - jp.P;
                        if (restDir.sqrMagnitude > 1e-10f && d.sqrMagnitude > 1e-10f)
                        {
                            float maxA = Mathf.Lerp(MaxAngleRoot, MaxAngleTip, depth) + AttackMaxAngleBonus * ea;
                            float ang = Vector3.Angle(restDir, d);
                            float soft = maxA * 0.55f;
                            if (ang > soft)
                            {
                                float na = soft + (maxA - soft) * Tanh((ang - soft) / (maxA - soft));
                                d = Vector3.Slerp(restDir.normalized, d.normalized, na / ang);
                            }
                        }
                        Vector3 q = jp.P + d.normalized * j.Len;
                        q = PushOut(q, j, scale);
                        j.P = jp.P + (q - jp.P).normalized * j.Len;
                    }
                }
                foreach (var j in c.Joints) j.TPrev = j.T;
            }
            _kickT += dt;
            if (_attackT >= 0f) { _attackT += dt; if (_attackT > AttackEnvelope) _attackT = -1f; }
            if (_hitT >= 0f) { _hitT += dt; if (_hitT > HitEnvelope) _hitT = -1f; }

            // 4) aplica nos ossos (raiz → ponta)
            foreach (var c in _chains)
            {
                for (int i = 0; i < c.Joints.Count - 1; i++)
                {
                    var bone = c.Joints[i].Bone;
                    Vector3 cur = c.Joints[i + 1].Bone.position - bone.position;
                    Vector3 want = c.Joints[i + 1].P - c.Joints[i].P;
                    if (cur.sqrMagnitude < 1e-10f || want.sqrMagnitude < 1e-10f) continue;
                    bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
                }
            }
        }

        private float SupportWeightAt(int i, int n)
        {
            // reamostra os 4 pesos (raiz→ponta) para cadeias de qualquer tamanho
            float x = n > 1 ? (float)i / (n - 1) * 3f : 0f;
            int k = Mathf.Min(2, Mathf.FloorToInt(x));
            float f = x - k;
            return Mathf.Lerp(SupportWeights[k], SupportWeights[k + 1], f);
        }

        private static float Envelope(float t, float dur, float rise)
        {
            if (t < 0f || t > dur) return 0f;
            return SmoothStep01(t / rise) * (1f - SmoothStep01((t - rise) / Mathf.Max(0.01f, dur - rise)));
        }

        private static float SmoothStep01(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }
        private static float Tanh(float x) { float e = Mathf.Exp(2f * x); return (e - 1f) / (e + 1f); }

        private float RefLenWorld()
        {
            if (_spine2 != null && _neck != null)
                return Mathf.Max(1e-4f, Vector3.Distance(_spine2.position, _neck.position) + Vector3.Distance(_neck.position, _head.position));
            return RefLenModelMeters * transform.lossyScale.y;
        }

        private void UpdateColliders(float scale)
        {
            for (int k = 0; k < _colliders.Count; k++)
            {
                var d = _colliders[k];
                _colA[k] = d.A.TransformPoint(d.LocalA);
                _colSphere[k] = d.B == null;
                _colB[k] = d.B != null ? d.B.TransformPoint(d.LocalB) : _colA[k];
                _colR[k] = d.RadiusRatio * RefLenModelMeters * scale;
            }
        }

        private Vector3 PushOut(Vector3 q, Joint j, float scale)
        {
            float bindToWorld = RefLenWorld() / _refLenBind;
            for (int k = 0; k < _colR.Length; k++)
            {
                // folga: se a mecha já encosta no corpo no repouso, o colisor não a empurra (sem tremor)
                float r = Mathf.Min(_colR[k], j.RestColliderDist[k] * bindToWorld - 0.004f * scale);
                if (r <= 0.005f * scale) continue;
                Vector3 c = _colSphere[k] ? _colA[k] : ClosestOnSegment(_colA[k], _colB[k], q);
                Vector3 diff = q - c;
                float dist = diff.magnitude;
                if (dist < r && dist > 1e-6f) q = c + diff * (r / dist);
            }
            return q;
        }

        private static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-10f, ab.sqrMagnitude));
            return a + ab * t;
        }

        private void ResetParticles()
        {
            foreach (var c in _chains)
                foreach (var j in c.Joints) { j.P = j.T; j.PP = j.T; j.TPrev = j.T; }
            _attackT = _hitT = -1f; _kickT = 9f;
        }
    }
}
