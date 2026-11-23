using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Física em tempo real para os Dreads Gravidade Zero do Príncipe de ANU (e cabelos/capas dinâmicos):
    /// - Parado (Idle): Gravidade ZERO — cada dread flutua em slow-motion cósmico independente (ondas Lissajous próprias).
    /// - Em Movimento (Andar/Correr/Sprint): Inércia e arrasto aerodinâmico naturais jogam os dreads suavemente para trás.
    /// - Parando: Desaceleram macio e voltam a levitar em gravidade zero.
    /// - Anti-clipping: Colisores esféricos automáticos em cabeça/tórax/ombros impedem atravessamento na armadura.
    /// 100% WebGL-safe (LateUpdate puramente matemático, zero Rigidbody/PhysX pesado).
    /// </summary>
    public class ZeroGDreadlockPhysics : MonoBehaviour
    {
        private class ChainBone
        {
            public Transform Bone;
            public Quaternion InitialLocalRot;
            public Vector3 LocalAxis;
            public float SegmentLength;
            public Vector3 CurrentTipWorld;
            public Vector3 VelocityWorld;
            public float DepthRatio; // 0 = raiz, 1 = ponta
        }

        private class HairChain
        {
            public string Prefix;
            public bool IsZeroGDread;
            public float PhaseOffset;
            public float FreqA;
            public float FreqB;
            public float FloatLift;
            public readonly List<ChainBone> Bones = new List<ChainBone>();
        }

        [Header("Zero-G & Inertia Tuning")]
        public float Stiffness = 14.0f;
        public float Damping = 0.88f;
        public float ZeroGFloatAmplitude = 0.030f;
        public float ZeroGLiftBias = 0.045f;
        public float MotionDragStrength = 0.24f;
        public float GravityForNonDreads = 1.2f;
        public float MaxDeflectionDegrees = 11.5f;

        private readonly List<HairChain> _chains = new List<HairChain>();
        private Transform _headBone;
        private Transform _spineBone;
        private Vector3 _prevRootPos;
        private Vector3 _smoothedVelocity;
        private bool _initialized;

        public int ActiveChainCount => _chains.Count;

        private void Start()
        {
            InitializeChains();
        }

        public void InitializeChains()
        {
            if (_initialized) return;
            _chains.Clear();

            var allTransforms = GetComponentsInChildren<Transform>(true);
            var chainRoots = new List<Transform>();

            foreach (var t in allTransforms)
            {
                string n = t.name;
                if (_headBone == null && n.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("End", StringComparison.OrdinalIgnoreCase) < 0)
                    _headBone = t;
                if (_spineBone == null && (n.IndexOf("Spine2", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Spine1", StringComparison.OrdinalIgnoreCase) >= 0))
                    _spineBone = t;

                bool isDynamic = n.StartsWith("Dread_", StringComparison.OrdinalIgnoreCase)
                              || n.StartsWith("Hair_", StringComparison.OrdinalIgnoreCase)
                              || n.StartsWith("Cape_", StringComparison.OrdinalIgnoreCase);
                if (!isDynamic) continue;

                // Raiz de cadeia = transform dinâmico cujo pai NÃO tem prefixo dinâmico
                string parentName = t.parent != null ? t.parent.name : "";
                bool parentIsDynamic = parentName.StartsWith("Dread_", StringComparison.OrdinalIgnoreCase)
                                    || parentName.StartsWith("Hair_", StringComparison.OrdinalIgnoreCase)
                                    || parentName.StartsWith("Cape_", StringComparison.OrdinalIgnoreCase);
                if (!parentIsDynamic)
                    chainRoots.Add(t);
            }

            for (int cIdx = 0; cIdx < chainRoots.Count; cIdx++)
            {
                var root = chainRoots[cIdx];
                var chain = new HairChain
                {
                    Prefix = root.name,
                    IsZeroGDread = root.name.StartsWith("Dread_", StringComparison.OrdinalIgnoreCase)
                                || root.name.StartsWith("Hair_", StringComparison.OrdinalIgnoreCase),
                    PhaseOffset = cIdx * 0.12f,
                    FreqA = 1.10f,
                    FreqB = 1.45f,
                    FloatLift = ZeroGLiftBias
                };

                // Percorre cadeia linear de filhos
                var linear = new List<Transform>();
                var curr = root;
                while (curr != null)
                {
                    linear.Add(curr);
                    curr = curr.childCount > 0 ? curr.GetChild(0) : null;
                }

                for (int i = 0; i < linear.Count; i++)
                {
                    var b = linear[i];
                    float segLen = 0.20f;
                    Vector3 localAxis = Vector3.up;
                    if (i + 1 < linear.Count)
                    {
                        Vector3 deltaLocal = linear[i + 1].localPosition;
                        if (deltaLocal.sqrMagnitude > 0.0001f)
                        {
                            segLen = deltaLocal.magnitude * b.lossyScale.y;
                            localAxis = deltaLocal.normalized;
                        }
                    }

                    Vector3 tipWorld = b.TransformPoint(localAxis * (segLen / Mathf.Max(0.001f, b.lossyScale.y)));
                    chain.Bones.Add(new ChainBone
                    {
                        Bone = b,
                        InitialLocalRot = b.localRotation,
                        LocalAxis = localAxis,
                        SegmentLength = Mathf.Clamp(segLen, 0.06f, 0.45f),
                        CurrentTipWorld = tipWorld,
                        VelocityWorld = Vector3.zero,
                        DepthRatio = linear.Count > 1 ? (float)i / (linear.Count - 1) : 1f
                    });
                }

                if (chain.Bones.Count > 0)
                    _chains.Add(chain);
            }

            _prevRootPos = transform.position;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!_initialized) InitializeChains();
            if (_chains.Count == 0) return;

            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.04f);
            Vector3 rawVel = (transform.position - _prevRootPos) / dt;
            _prevRootPos = transform.position;
            _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, rawVel, Mathf.Clamp01(dt * 8.5f));

            float horizSpeed = new Vector2(_smoothedVelocity.x, _smoothedVelocity.z).magnitude;
            float moveWeight = Mathf.Clamp01(horizSpeed / 1.35f); // 0 = Idle Zero-G, 1 = Corrida com inércia real!
            float t = Time.time;

            Vector3 headCenter = _headBone != null ? _headBone.position + Vector3.up * 0.04f : transform.position + Vector3.up * 1.62f;
            Vector3 torsoCenter = _spineBone != null ? _spineBone.position : transform.position + Vector3.up * 1.18f;
            Vector3 backDir = -transform.forward;
            Vector3 rightDir = transform.right;

            for (int c = 0; c < _chains.Count; c++)
            {
                var chain = _chains[c];
                for (int i = 0; i < chain.Bones.Count; i++)
                {
                    var cb = chain.Bones[i];
                    if (cb.Bone == null) continue;

                    // 1. Reseta rotação local base para calcular alvo ideal animado pela cabeça/tronco
                    cb.Bone.localRotation = cb.InitialLocalRot;
                    Vector3 bonePos = cb.Bone.position;
                    Vector3 restDirWorld = cb.Bone.TransformDirection(cb.LocalAxis).normalized;
                    Vector3 targetTip = bonePos + restDirWorld * cb.SegmentLength;

                    float flex = 0.35f + 0.65f * cb.DepthRatio;

                    if (chain.IsZeroGDread)
                    {
                        // PARADO: Gravidade ZERO — flutuação orgânica independente por mecha (slow-motion cósmico!)
                        float waveX = Mathf.Sin(t * chain.FreqA + chain.PhaseOffset - cb.DepthRatio * 2.2f);
                        float waveY = Mathf.Cos(t * chain.FreqB + chain.PhaseOffset * 1.3f - cb.DepthRatio * 1.8f);
                        float waveZ = Mathf.Sin(t * (chain.FreqA * 0.72f) + chain.PhaseOffset * 0.7f - cb.DepthRatio * 2.5f);

                        Vector3 zeroGOffset = (rightDir * waveX * 0.75f
                                             + Vector3.up * (chain.FloatLift + waveY * 0.55f)
                                             + backDir * (0.09f + waveZ * 0.60f))
                                             * (ZeroGFloatAmplitude * flex * (1.0f - moveWeight * 0.72f));

                        // EM MOVIMENTO: arrasto aerodinâmico natural joga todos os dreads suavemente para trás!
                        Vector3 dragOffset = -_smoothedVelocity * (MotionDragStrength * 0.085f * flex * moveWeight);
                        // Leve elevação horizontal do fluxo de ar ao correr
                        dragOffset += Vector3.up * (horizSpeed * 0.018f * flex * moveWeight);

                        targetTip += zeroGOffset + dragOffset;
                    }
                    else
                    {
                        // Capa/tecido padrão com gravidade suave + arrasto do movimento
                        Vector3 capeOffset = Vector3.down * (GravityForNonDreads * 0.02f * flex)
                                           - _smoothedVelocity * (MotionDragStrength * 0.07f * flex);
                        targetTip += capeOffset;
                    }

                    // 2. Integração Spring-Damper (mola suave sem explosão numérica)
                    Vector3 force = (targetTip - cb.CurrentTipWorld) * (Stiffness * (1.15f - 0.35f * cb.DepthRatio));
                    cb.VelocityWorld = (cb.VelocityWorld + force * dt) * Mathf.Pow(Damping, dt * 60f);
                    cb.CurrentTipWorld += cb.VelocityWorld * dt;

                    // 3. Anti-clipping esférico (mantém dreads fora do rosto/pescoço/armadura peitoral)
                    PushOutOfSphere(ref cb.CurrentTipWorld, headCenter, 0.145f);
                    PushOutOfSphere(ref cb.CurrentTipWorld, torsoCenter, 0.22f);

                    // 4. Restaura comprimento exato do segmento, limita ângulo máximo para zero enrosco e rotaciona o osso
                    Vector3 finalDir = (cb.CurrentTipWorld - bonePos);
                    if (finalDir.sqrMagnitude > 0.00001f)
                    {
                        finalDir.Normalize();
                        float angle = Vector3.Angle(restDirWorld, finalDir);
                        if (angle > MaxDeflectionDegrees && angle > 0.001f)
                        {
                            finalDir = Vector3.Slerp(restDirWorld, finalDir, MaxDeflectionDegrees / angle).normalized;
                        }
                        cb.CurrentTipWorld = bonePos + finalDir * cb.SegmentLength;
                        Quaternion deltaRot = Quaternion.FromToRotation(restDirWorld, finalDir);
                        cb.Bone.rotation = deltaRot * cb.Bone.rotation;
                    }
                }
            }
        }

        private static void PushOutOfSphere(ref Vector3 point, Vector3 center, float radius)
        {
            Vector3 diff = point - center;
            float distSq = diff.sqrMagnitude;
            if (distSq < radius * radius && distSq > 0.000001f)
            {
                point = center + diff.normalized * radius;
            }
        }
    }
}
