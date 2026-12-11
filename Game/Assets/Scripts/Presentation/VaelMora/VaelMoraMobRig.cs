using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public enum MobRigArchetype { Biped = 0, Quadruped = 1 }
    public enum MobAnimState { Idle = 0, Walk = 1, Attack = 2, Hit = 3, Death = 4 }

    /// <summary>
    /// Rig por script dos mobs do Mayke (scans sem esqueleto → armature + pesos gerados no Blender, ossos com nomes fixos).
    /// Não há clipes: idle/andar/ataque/dano/morte são calculados aqui sobre a pose de repouso, girando cada osso em torno de
    /// eixos do ESPAÇO DO PERSONAGEM (frente +Z, direita +X), o que independe do roll dos ossos exportados.
    /// API: <see cref="SetMove"/> (m/s), <see cref="PlayAttack"/> (preparo = telegrafia do gameplay), <see cref="PlayHit"/>, <see cref="PlayDeath"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaelMoraMobRig : MonoBehaviour
    {
        public MobRigArchetype Archetype;
        [Tooltip("Altura do modelo em metros (escala as amplitudes de translação).")] public float Height = 2f;
        [Tooltip("Comprimento da passada em metros (ciclo de andar = 2 passadas).")] public float Stride = 1.2f;
        public const float StrikeSeconds = 0.22f, RecoverSeconds = 0.38f, HitSeconds = 0.32f, DeathSeconds = 1.5f;

        public MobAnimState State { get; private set; }
        public bool DeathFinished => State == MobAnimState.Death && _stateT >= DeathSeconds;
        public bool Bound => _bones != null && _bones.Count > 0;

        private sealed class Bone { public Transform T; public Quaternion RestLocal, RelRest; public Vector3 RestLocalPos; public Quaternion Acc; }
        private Dictionary<string, Bone> _bones;
        private Transform _space;          // espaço do personagem (este transform)
        private float _speed, _phase, _t, _stateT, _windup = 0.5f, _hitT = -1f, _move01;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private float _seed;

        private void Awake() { Bind(); }

        public bool Bind()
        {
            if (Bound) return true;
            _space = transform;
            _bones = new Dictionary<string, Bone>();
            var inv = Quaternion.Inverse(_space.rotation);
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == _space || _bones.ContainsKey(t.name)) continue;
                if (t.GetComponent<Renderer>() != null) continue;
                _bones[t.name] = new Bone { T = t, RestLocal = t.localRotation, RestLocalPos = t.localPosition, RelRest = inv * t.rotation, Acc = Quaternion.identity };
            }
            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _seed = (GetInstanceID() & 1023) * 0.37f;
            return Bound;
        }

        // ------------------------------------------------------------------ API de gameplay
        public void SetMove(float metersPerSecond) { if (State != MobAnimState.Death) _speed = Mathf.Max(0f, metersPerSecond); }

        public void PlayAttack(float windupSeconds)
        {
            if (State == MobAnimState.Death) return;
            _windup = Mathf.Max(0.15f, windupSeconds); State = MobAnimState.Attack; _stateT = 0f;
        }

        public void PlayHit()
        {
            if (State == MobAnimState.Death) return;
            _hitT = 0f; // aditivo: não cancela o ataque
            if (State != MobAnimState.Attack) { State = MobAnimState.Hit; _stateT = 0f; }
        }

        public void PlayDeath() { if (State == MobAnimState.Death) return; State = MobAnimState.Death; _stateT = 0f; _speed = 0f; }

        public void ResetAlive() { State = MobAnimState.Idle; _stateT = 0f; _hitT = -1f; Flash(0f); }

        /// <summary>Editor/captura: força um estado e avalia a pose no tempo t (s) desse estado.</summary>
        public void Sample(MobAnimState s, float t, float speed = 0f, float windup = 0.5f)
        {
            Bind();
            State = s; _stateT = t; _windup = windup; _speed = speed; _move01 = s == MobAnimState.Walk ? 1f : 0f;
            _phase = s == MobAnimState.Walk ? t * speed / Mathf.Max(0.1f, Stride) * Mathf.PI : 0f;
            _t = t; _hitT = s == MobAnimState.Hit ? t : -1f;
            Evaluate();
        }

        private void LateUpdate()
        {
            if (!Bound) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _t += dt; _stateT += dt;
            if (_hitT >= 0f) { _hitT += dt; if (_hitT > HitSeconds) _hitT = -1f; }
            if (State == MobAnimState.Attack && _stateT > _windup + StrikeSeconds + RecoverSeconds) { State = MobAnimState.Idle; _stateT = 0f; }
            if (State == MobAnimState.Hit && _stateT > HitSeconds) { State = MobAnimState.Idle; _stateT = 0f; }
            if (State == MobAnimState.Idle || State == MobAnimState.Walk) State = _speed > 0.15f ? MobAnimState.Walk : MobAnimState.Idle;
            _move01 = Mathf.MoveTowards(_move01, _speed > 0.15f && State != MobAnimState.Death ? 1f : 0f, dt * 4f);
            _phase += dt * _speed / Mathf.Max(0.1f, Stride) * Mathf.PI;
            Evaluate();
        }

        // ------------------------------------------------------------------ avaliação
        private void Evaluate()
        {
            foreach (var b in _bones.Values) { b.Acc = Quaternion.identity; b.T.localPosition = b.RestLocalPos; }
            Vector3 hipsOffset = Vector3.zero, rootOffset = Vector3.zero;
            float rootPitch = 0f, rootRoll = 0f;
            bool quad = Archetype == MobRigArchetype.Quadruped;

            // idle (sempre por baixo)
            float br = Mathf.Sin(_t * 1.6f + _seed);
            Rot("chest", Vector3.right, -2.5f * br); Rot("spine", Vector3.right, -1.5f * br);
            Rot("head", Vector3.up, 9f * Mathf.Sin(_t * 0.45f + _seed)); Rot("head", Vector3.right, 3f * Mathf.Sin(_t * 0.9f + _seed));
            Rot("tail1", Vector3.up, 10f * Mathf.Sin(_t * 1.1f + _seed)); Rot("tail2", Vector3.up, 14f * Mathf.Sin(_t * 1.1f - 0.8f + _seed));
            if (!quad) { Rot("upperarm.L", Vector3.forward, 2f * br); Rot("upperarm.R", Vector3.forward, -2f * br); }
            else
            {
                float mand = 5f * Mathf.Sin(_t * 2.8f + _seed);
                Rot("mandible.L", Vector3.up, mand); Rot("mandible.R", Vector3.up, -mand);
            }
            hipsOffset.y += 0.008f * Height * br;

            // andar (pesa por _move01)
            float m = _move01;
            if (m > 0.001f)
            {
                float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
                if (!quad)
                {
                    float sw = 26f * m;
                    Rot("thigh.L", Vector3.right, -sw * s); Rot("thigh.R", Vector3.right, sw * s);
                    Rot("shin.L", Vector3.right, 38f * m * Mathf.Max(0f, c)); Rot("shin.R", Vector3.right, 38f * m * Mathf.Max(0f, -c));
                    Rot("foot.L", Vector3.right, -12f * m * s); Rot("foot.R", Vector3.right, 12f * m * s);
                    Rot("upperarm.L", Vector3.right, 22f * m * s); Rot("upperarm.R", Vector3.right, -22f * m * s);
                    Rot("forearm.L", Vector3.right, -14f * m * Mathf.Max(0f, s)); Rot("forearm.R", Vector3.right, -14f * m * Mathf.Max(0f, -s));
                    Rot("hips", Vector3.up, 6f * m * s); Rot("chest", Vector3.up, -8f * m * s);
                    Rot("hips", Vector3.forward, 3f * m * c);
                    Rot("spine", Vector3.right, 4f * m);
                    hipsOffset.y += -0.03f * Height * m * Mathf.Abs(c) + 0.015f * Height * m;
                }
                else
                {
                    float sw = 24f * m;
                    // trote em diagonal / passo tripé aracnídeo (dianteira E + média D + traseira E em fase)
                    Rot("frontleg_up.L", Vector3.right, -sw * s); Rot("backleg_up.R", Vector3.right, -sw * s);
                    Rot("frontleg_up.R", Vector3.right, sw * s); Rot("backleg_up.L", Vector3.right, sw * s);
                    Rot("frontleg_lo.L", Vector3.right, 30f * m * Mathf.Max(0f, c)); Rot("backleg_lo.R", Vector3.right, -30f * m * Mathf.Max(0f, c));
                    Rot("frontleg_lo.R", Vector3.right, 30f * m * Mathf.Max(0f, -c)); Rot("backleg_lo.L", Vector3.right, -30f * m * Mathf.Max(0f, -c));
                    // par médio de patas aracnídeas (em contrafase ao par frontal para corrida natural de aranha)
                    Rot("midleg_up.L", Vector3.up, sw * 0.85f * s); Rot("midleg_up.R", Vector3.up, sw * 0.85f * s);
                    Rot("midleg_up.L", Vector3.forward, 14f * m * Mathf.Max(0f, -c)); Rot("midleg_up.R", Vector3.forward, -14f * m * Mathf.Max(0f, c));
                    Rot("midleg_lo.L", Vector3.forward, -22f * m * Mathf.Max(0f, -c)); Rot("midleg_lo.R", Vector3.forward, 22f * m * Mathf.Max(0f, c));
                    Rot("spine", Vector3.up, 5f * m * s); Rot("chest", Vector3.up, -6f * m * s);
                    Rot("head", Vector3.right, 5f * m * Mathf.Sin(_phase * 2f));
                    Rot("tail1", Vector3.up, 12f * m * s); Rot("tail2", Vector3.up, 18f * m * Mathf.Sin(_phase - 0.9f));
                    hipsOffset.y += -0.025f * Height * m * Mathf.Abs(Mathf.Sin(_phase * 2f));
                }
            }

            // ataque: preparo (telegrafia) → golpe → recuperação
            if (State == MobAnimState.Attack)
            {
                float t = _stateT, wu = Mathf.Clamp01(t / _windup);
                float st = Mathf.Clamp01((t - _windup) / StrikeSeconds), rc = Mathf.Clamp01((t - _windup - StrikeSeconds) / RecoverSeconds);
                float prep = Smooth(wu) * (1f - Smooth(st)), hit = Smooth(st) * (1f - Smooth(rc));
                float shake = t < _windup ? Mathf.Sin(t * 38f) * 1.5f * wu : 0f;
                if (!quad)
                {
                    // braços sobem por trás da cabeça e descem esmagando à frente
                    foreach (var side in Sides)
                    {
                        Rot("upperarm" + side, Vector3.right, -120f * prep + -35f * hit + shake);
                        Rot("forearm" + side, Vector3.right, -35f * prep + -10f * hit);
                    }
                    Rot("chest", Vector3.right, -16f * prep + 24f * hit); Rot("spine", Vector3.right, -8f * prep + 14f * hit);
                    Rot("head", Vector3.right, -10f * prep + 12f * hit);
                    Rot("thigh.L", Vector3.right, 10f * hit); Rot("thigh.R", Vector3.right, 10f * hit);
                    Rot("shin.L", Vector3.right, 20f * hit); Rot("shin.R", Vector3.right, 20f * hit);
                    hipsOffset.y += 0.03f * Height * prep - 0.07f * Height * hit;
                    rootOffset.z += 0.10f * Height * hit;
                }
                else
                {
                    // empina (dianteiras sobem, mandíbulas abrem e estalam no bote)
                    Rot("chest", Vector3.right, -18f * prep + 16f * hit); Rot("spine", Vector3.right, -8f * prep + 6f * hit);
                    Rot("neck", Vector3.right, -12f * prep + 18f * hit); Rot("head", Vector3.right, -16f * prep + 22f * hit + shake);
                    Rot("frontleg_up.L", Vector3.right, -38f * prep + 20f * hit); Rot("frontleg_up.R", Vector3.right, -38f * prep + 20f * hit);
                    Rot("frontleg_lo.L", Vector3.right, 40f * prep); Rot("frontleg_lo.R", Vector3.right, 40f * prep);
                    Rot("midleg_up.L", Vector3.forward, 12f * prep - 8f * hit); Rot("midleg_up.R", Vector3.forward, -12f * prep + 8f * hit);
                    Rot("backleg_up.L", Vector3.right, 10f * prep - 14f * hit); Rot("backleg_up.R", Vector3.right, 10f * prep - 14f * hit);
                    Rot("mandible.L", Vector3.up, 28f * prep - 18f * hit + shake); Rot("mandible.R", Vector3.up, -28f * prep + 18f * hit - shake);
                    Rot("tail1", Vector3.right, -15f * prep); Rot("tail2", Vector3.right, -15f * prep);
                    hipsOffset.y -= 0.05f * Height * prep;
                    rootOffset.z += 0.28f * Height * hit - 0.06f * Height * prep;
                }
            }

            // dano (aditivo): tranco para trás + clarão
            float hk = _hitT >= 0f ? Mathf.Sin(Mathf.Clamp01(_hitT / HitSeconds) * Mathf.PI) : 0f;
            if (hk > 0f)
            {
                Rot("spine", Vector3.right, -10f * hk); Rot("chest", Vector3.right, -8f * hk); Rot("head", Vector3.right, -14f * hk);
                Rot("head", Vector3.forward, 8f * hk * Mathf.Sign(Mathf.Sin(_seed * 13f)));
                rootOffset.z -= 0.06f * Height * hk;
            }
            Flash(_hitT >= 0f ? 1f - Mathf.Clamp01(_hitT / HitSeconds) : 0f);

            // morte: pernas cedem, corpo tomba e afunda no fim
            if (State == MobAnimState.Death)
            {
                float t = _stateT, k1 = Smooth(Mathf.Clamp01(t / 0.45f)), k2 = Smooth(Mathf.Clamp01((t - 0.3f) / 0.65f)), k3 = Smooth(Mathf.Clamp01((t - 1.15f) / 0.35f));
                if (!quad)
                {
                    Rot("thigh.L", Vector3.right, -45f * k1); Rot("thigh.R", Vector3.right, -40f * k1);
                    Rot("shin.L", Vector3.right, 80f * k1); Rot("shin.R", Vector3.right, 75f * k1);
                    Rot("spine", Vector3.right, 20f * k1); Rot("chest", Vector3.right, 15f * k1); Rot("head", Vector3.right, 25f * k2);
                    Rot("upperarm.L", Vector3.forward, 25f * k2); Rot("upperarm.R", Vector3.forward, -25f * k2);
                    rootPitch = 78f * k2; hipsOffset.y -= 0.25f * Height * k1;
                }
                else
                {
                    foreach (var l in UpperLegs) Rot(l, Vector3.right, (l.StartsWith("front") ? -40f : 40f) * k1);
                    foreach (var l in FrontLower) Rot(l, Vector3.right, 70f * k1);
                    foreach (var l in BackLower) Rot(l, Vector3.right, -70f * k1);
                    Rot("midleg_up.L", Vector3.forward, 38f * k1); Rot("midleg_up.R", Vector3.forward, -38f * k1);
                    Rot("midleg_lo.L", Vector3.forward, -65f * k1); Rot("midleg_lo.R", Vector3.forward, 65f * k1);
                    Rot("mandible.L", Vector3.up, -16f * k2); Rot("mandible.R", Vector3.up, 16f * k2);
                    Rot("head", Vector3.right, 30f * k2); Rot("tail1", Vector3.up, 25f * k2);
                    rootRoll = 82f * k2; hipsOffset.y -= 0.2f * Height * k1;
                }
                rootOffset.y -= (quad ? 0.3f : 0.4f) * Height * k3; // afunda no chão no fim (antes de sumir)
            }

            // aplica
            foreach (var b in _bones.Values)
                if (b.Acc != Quaternion.identity) b.T.localRotation = b.RestLocal * Quaternion.Inverse(b.RelRest) * b.Acc * b.RelRest;
                else b.T.localRotation = b.RestLocal;
            if (_bones.TryGetValue("root", out var root))
            {
                var q = Quaternion.AngleAxis(rootPitch, Vector3.right) * Quaternion.AngleAxis(rootRoll, Vector3.forward);
                root.T.localRotation = root.RestLocal * Quaternion.Inverse(root.RelRest) * q * root.RelRest;
                // pivô do tombo no chão à frente (bípede) / no flanco (quadrúpede)
                Vector3 pivot = quad ? new Vector3(0.3f * Height, 0f, 0f) : new Vector3(0f, 0f, 0.25f * Height);
                Vector3 swing = pivot - q * pivot;
                root.T.position = _space.TransformPoint(_space.InverseTransformPoint(root.T.parent.TransformPoint(root.RestLocalPos)) + swing + rootOffset);
            }
            if (_bones.TryGetValue("hips", out var hips))
                hips.T.position += _space.TransformVector(hipsOffset);
        }

        private void Rot(string bone, Vector3 axisChar, float deg)
        {
            if (deg == 0f || !_bones.TryGetValue(bone, out var b)) return;
            b.Acc = Quaternion.AngleAxis(deg, axisChar) * b.Acc;
        }

        /// <summary>Emissão extra (ex.: legibilidade no fundo escuro do labirinto). a=0 desliga.</summary>
        public Color ExtraEmission = new Color(0f, 0f, 0f, 0f);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private bool _blockDirty = true;

        private void Flash(float k)
        {
            if (_renderers == null) return;
            bool flashing = k > 0.001f;
            if (!flashing && !_blockDirty) return;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                if (!flashing && ExtraEmission.a <= 0f) { if (r.HasPropertyBlock()) r.SetPropertyBlock(null); continue; }
                _mpb.Clear();
                float v = 1f + 1.6f * (flashing ? k : 0f);
                _mpb.SetColor(BaseColorId, new Color(v, v * 0.92f, v * 0.85f, 1f));
                if (ExtraEmission.a > 0f) _mpb.SetColor(EmissionId, ExtraEmission);
                r.SetPropertyBlock(_mpb);
            }
            _blockDirty = flashing;
        }

        private static readonly string[] Sides = { ".L", ".R" };
        private static readonly string[] UpperLegs = { "frontleg_up.L", "frontleg_up.R", "backleg_up.L", "backleg_up.R" };
        private static readonly string[] FrontLower = { "frontleg_lo.L", "frontleg_lo.R" };
        private static readonly string[] BackLower = { "backleg_lo.L", "backleg_lo.R" };

        private static float Smooth(float x) => x * x * (3f - 2f * x);
    }
}
