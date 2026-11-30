using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Pose de chegada de Valerius Korr (igual ao vídeo de introdução): genuflexão de cavaleiro no topo do afloramento —
    /// joelho direito na pedra, pé esquerdo plantado à frente —, tronco ereto e solene, cabeça baixa, segurando na
    /// horizontal, à altura do peito, a espada negra com rachaduras de lava (mão direita no punho, esquerda por baixo
    /// da lâmina, palma para cima).
    /// Sem clipe novo: parte da pose neutra do Humanoid (músculos zerados) e posiciona os ossos por IK analítico
    /// (dois ossos por membro) a cada LateUpdate, depois do Animator — sem os limites de músculo do avatar, que não
    /// deixam o joelho dobrar o bastante para ajoelhar. Respiração lenta no peito/ombros e a lâmina sobe e desce junto.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KneelingBladePoseDriver : MonoBehaviour
    {
        public const string BladeObjectName = "ValeriusLavaBlade_Kneel";
        public const string BladeResourcePath = "Models/Weapons/void_greatsword";

        /// <summary>Altura (Y mundial) da pedra onde os joelhos apoiam.</summary>
        public float GroundY;
        /// <summary>Centro da articulação do joelho de apoio acima do topo da pedra (a joelheira encosta).</summary>
        public float KneeJointAboveStone = 0.06f;
        /// <summary>Joelho de apoio um pouco à frente do quadril (coxa quase vertical).</summary>
        public float KneelKneeForward = 0.07f;
        /// <summary>Tornozelo do pé de trás (dedos dobrados) acima da pedra.</summary>
        public float AnkleTuckHeight = 0.13f;
        /// <summary>Pé da frente: tornozelo acima da pedra e distância à frente do quadril.</summary>
        public float FrontAnkleHeight = 0.09f;
        public float FrontFootForward = 0.44f;
        /// <summary>Punho da espada acima da pelve (≈ altura do peito).</summary>
        public float GripAbovePelvis = 0.40f;
        public float BreathPeriodSeconds = 5.2f;
        [Range(0f, 2f)] public float BreathAmount = 1f;
        public float PhaseOffsetSeconds;
        /// <summary>Comprimento da espada em metros (a do vídeo é enorme: ~1,75 m).</summary>
        public float BladeLengthMeters = 1.72f;

        private Animator _animator;
        private bool _ready;
        private readonly Dictionary<Transform, Quaternion> _baseRot = new Dictionary<Transform, Quaternion>();
        private Vector3 _hipsBaseLocalPos;
        private float _standingHeight = 2f;
        private Transform _hips, _spine, _chest, _upperChest, _neck, _head;
        private Transform _lUpLeg, _lLeg, _lFoot, _lToes, _rUpLeg, _rLeg, _rFoot, _rToes;
        private Transform _lShoulder, _lArm, _lFore, _lHand, _rShoulder, _rArm, _rFore, _rHand;
        private Transform _lMid, _rMid;
        private GameObject _blade;
        private bool _ownsBlade;

        public bool IsReady => _ready;
        public Animator TargetAnimator => _animator;
        public GameObject Blade => _blade;
        public float StandingHeightMeters => _standingHeight;

        /// <summary>Configura, cria a espada nas mãos e já aplica a pose (serve em edit mode/batch).</summary>
        public bool Initialize(float groundY, GameObject bladeOverride = null)
        {
            GroundY = groundY;
            _animator = GetComponentInChildren<Animator>(true);
            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman || !_animator.avatar.isValid)
            {
                _ready = false;
                return false;
            }
            _animator.applyRootMotion = false;

            CacheBones();
            if (_hips == null || _lUpLeg == null || _rUpLeg == null || _lHand == null || _rHand == null) { _ready = false; return false; }

            // Base: pose neutra do Humanoid (todos os músculos em 0), a partir da qual o IK posiciona tudo.
            Vector3 hipsLocal = _hips.localPosition;
            Quaternion hipsLocalRot = _hips.localRotation;
            using (var handler = new HumanPoseHandler(_animator.avatar, _animator.transform))
            {
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                if (pose.muscles != null) Array.Clear(pose.muscles, 0, pose.muscles.Length);
                handler.SetHumanPose(ref pose);
            }
            _hips.localPosition = hipsLocal; // SetHumanPose com root no Animator reposiciona a pelve: devolve
            _hips.localRotation = hipsLocalRot;
            _hipsBaseLocalPos = hipsLocal;

            _baseRot.Clear();
            foreach (var t in _animator.GetComponentsInChildren<Transform>(true)) _baseRot[t] = t.localRotation;
            _standingHeight = MeasureStandingHeight();

            if (bladeOverride != null) { _blade = bladeOverride; _ownsBlade = false; }
            else EnsureBlade();

            _animator.enabled = false;
            _ready = true;
            ApplyPose(0f);
            SeatOnStone();
            ApplyPose(0f);
            return true;
        }

        private void CacheBones()
        {
            Transform B(HumanBodyBones b) => _animator.GetBoneTransform(b);
            _hips = B(HumanBodyBones.Hips); _spine = B(HumanBodyBones.Spine); _chest = B(HumanBodyBones.Chest);
            _upperChest = B(HumanBodyBones.UpperChest); _neck = B(HumanBodyBones.Neck); _head = B(HumanBodyBones.Head);
            _lUpLeg = B(HumanBodyBones.LeftUpperLeg); _lLeg = B(HumanBodyBones.LeftLowerLeg); _lFoot = B(HumanBodyBones.LeftFoot); _lToes = B(HumanBodyBones.LeftToes);
            _rUpLeg = B(HumanBodyBones.RightUpperLeg); _rLeg = B(HumanBodyBones.RightLowerLeg); _rFoot = B(HumanBodyBones.RightFoot); _rToes = B(HumanBodyBones.RightToes);
            _lShoulder = B(HumanBodyBones.LeftShoulder); _lArm = B(HumanBodyBones.LeftUpperArm); _lFore = B(HumanBodyBones.LeftLowerArm); _lHand = B(HumanBodyBones.LeftHand);
            _rShoulder = B(HumanBodyBones.RightShoulder); _rArm = B(HumanBodyBones.RightUpperArm); _rFore = B(HumanBodyBones.RightLowerArm); _rHand = B(HumanBodyBones.RightHand);
            _lMid = B(HumanBodyBones.LeftMiddleProximal); _rMid = B(HumanBodyBones.RightMiddleProximal);
        }

        private float MeasureStandingHeight()
        {
            float smr = 0f;
            foreach (var r in _animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr = Mathf.Max(smr, r.bounds.size.y);
            if (_head == null || _lFoot == null) return smr > 0.5f ? smr : 2f;
            float footY = Mathf.Min(_lFoot.position.y, _rFoot != null ? _rFoot.position.y : _lFoot.position.y);
            return Mathf.Max(0.5f, Mathf.Max(smr, (_head.position.y - footY) * 1.12f));
        }

        private void EnsureBlade()
        {
            var existing = transform.Find(BladeObjectName);
            if (existing != null) { _blade = existing.gameObject; _ownsBlade = true; return; }
            var prefab = Resources.Load<GameObject>(BladeResourcePath);
            if (prefab == null) return;
            _blade = Instantiate(prefab, transform, false);
            _blade.name = BladeObjectName;
            foreach (var c in _blade.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            // Escala para o comprimento da espada do vídeo (o pivô do FBX é a empunhadura; +Y = cabo → ponta)
            _blade.transform.localScale = Vector3.one;
            _blade.transform.rotation = Quaternion.identity;
            float len = MeasureBladeLength(_blade);
            float k = BladeLengthMeters / Mathf.Max(0.1f, len);
            Vector3 ls = transform.lossyScale;
            _blade.transform.localScale = new Vector3(k / Mathf.Max(1e-4f, ls.x), k / Mathf.Max(1e-4f, ls.y), k / Mathf.Max(1e-4f, ls.z));
            LavaBladeLook.Apply(_blade);
            _ownsBlade = true;
        }

        private static float MeasureBladeLength(GameObject go)
        {
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                var m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
            }
            return float.IsInfinity(minY) ? 1.5f : maxY - minY;
        }

        // ------------------------------------------------------------------ pose
        private void ResetToBase()
        {
            foreach (var kv in _baseRot) if (kv.Key != null) kv.Key.localRotation = kv.Value;
            _hips.localPosition = _hipsBaseLocalPos;
        }

        private static void Aim(Transform bone, Vector3 childPos, Vector3 target)
        {
            if (bone == null) return;
            Vector3 from = childPos - bone.position, to = target - bone.position;
            if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
        }

        private static void Bend(Transform bone, Vector3 axis, float degrees)
        {
            if (bone == null) return;
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        /// <summary>IK de dois ossos: põe a ponta (c) em target com o cotovelo/joelho (b) puxado para o lado de pole.</summary>
        private static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            if (a == null || b == null || c == null) return;
            float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
            Vector3 toT = target - a.position;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = toT.normalized;
            float x = (la * la - lb * lb + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, la * la - x * x));
            Vector3 p = pole - Vector3.Dot(pole, dir) * dir;
            if (p.sqrMagnitude < 1e-6f) p = Vector3.Cross(dir, Vector3.right);
            Vector3 mid = a.position + dir * x + p.normalized * h;
            Aim(a, b.position, mid);
            Aim(b, c.position, a.position + dir * d);
        }

        private void ApplyPose(float t)
        {
            if (!_ready) return;
            ResetToBase();
            Vector3 up = Vector3.up;
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(up, fwd).normalized;
            float breath = 0.5f - 0.5f * Mathf.Cos((t + PhaseOffsetSeconds) * Mathf.PI * 2f / Mathf.Max(0.5f, BreathPeriodSeconds));
            float b = breath * BreathAmount;

            // --- Pernas (genuflexão de cavaleiro): joelho DIREITO na pedra (coxa quase vertical, canela deitada para
            // trás, dedos dobrados apoiando a ponta do pé); pé ESQUERDO plantado à frente, joelho esquerdo erguido.
            float thigh = Vector3.Distance(_rUpLeg.position, _rLeg.position);
            float shin = Vector3.Distance(_rLeg.position, _rFoot.position);
            float hipDrop = _hips.position.y - _rUpLeg.position.y;
            Vector3 kneeOff = fwd * KneelKneeForward + right * 0.03f;
            float kneeY = GroundY + KneeJointAboveStone;
            float rHipY = kneeY + Mathf.Sqrt(Mathf.Max(0.01f, thigh * thigh - kneeOff.sqrMagnitude));
            _hips.position = new Vector3(_hips.position.x, rHipY + hipDrop, _hips.position.z);

            // perna de apoio (joelho no chão)
            {
                Vector3 hip = _rUpLeg.position;
                Vector3 knee = new Vector3(hip.x, kneeY, hip.z) + kneeOff;
                knee = hip + (knee - hip).normalized * thigh;
                float dy = AnkleTuckHeight - KneeJointAboveStone;
                Vector3 ankle = knee - fwd * Mathf.Sqrt(Mathf.Max(0.01f, shin * shin - dy * dy)) + up * dy + right * 0.02f;
                Aim(_rUpLeg, _rLeg.position, knee);
                Aim(_rLeg, _rFoot.position, ankle);
                // dedos dobrados: o pé quase vertical, a bola do pé na pedra
                Vector3 toePos = _rToes != null ? _rToes.position : _rFoot.position + fwd * 0.12f;
                Aim(_rFoot, toePos, _rFoot.position - fwd * 0.045f - up * 0.12f);
            }
            // perna da frente (pé plantado, joelho erguido)
            {
                Vector3 hip = _lUpLeg.position;
                Vector3 ankle = new Vector3(hip.x, GroundY + FrontAnkleHeight, hip.z) + fwd * FrontFootForward - right * 0.06f;
                TwoBone(_lUpLeg, _lLeg, _lFoot, ankle, fwd + up * 0.35f - right * 0.1f);
                Vector3 toePos = _lToes != null ? _lToes.position : _lFoot.position + fwd * 0.12f;
                Vector3 toeTarget = _lFoot.position + fwd * 0.14f;
                toeTarget.y = GroundY + 0.035f;
                Aim(_lFoot, toePos, toeTarget);
            }

            // --- Tronco: ereto e solene, leve inclinação para a frente, cabeça baixa (olhar para a lâmina).
            Bend(_spine, right, 4f - 1.2f * b);
            Bend(_chest, right, 2f - 2.2f * b);
            Bend(_upperChest, right, -1.5f * b);
            Bend(_neck, right, 8f);
            Bend(_head, right, 13f + 0.8f * b);

            // --- Espada na horizontal à altura do peito (punho na mão direita, lâmina para a esquerda dele, apoiada na palma esquerda).
            Vector3 pelvis = _hips.position;
            float rise = 0.008f * b;
            Vector3 grip = pelvis + up * (GripAbovePelvis + rise) + fwd * 0.36f + right * 0.27f;
            Vector3 bladeDir = (-right + fwd * 0.03f).normalized;
            Vector3 support = grip + bladeDir * 0.56f - up * 0.03f;

            if (_rShoulder != null) Bend(_rShoulder, fwd, -3f + 2f * b);
            if (_lShoulder != null) Bend(_lShoulder, fwd, 3f - 2f * b);
            Vector3 rPalm = PalmOffset(_rHand, _rMid);
            Vector3 lPalm = PalmOffset(_lHand, _lMid);
            TwoBone(_rArm, _rFore, _rHand, grip - rPalm - up * 0.02f, right * 0.75f - fwd * 0.35f - up * 0.55f);
            TwoBone(_lArm, _lFore, _lHand, support - lPalm - up * 0.045f, -right * 0.75f - fwd * 0.35f - up * 0.55f);
            // mão direita fechada no punho (dedos para a frente/baixo); esquerda espalmada por baixo da lâmina
            if (_rMid != null) Aim(_rHand, _rMid.position, _rHand.position + (fwd * 0.75f - up * 0.45f - right * 0.15f).normalized * 0.1f);
            if (_lMid != null) Aim(_lHand, _lMid.position, _lHand.position + (fwd * 0.8f + right * 0.35f - up * 0.1f).normalized * 0.1f);

            PlaceBlade(up, fwd, right);
        }

        private static Vector3 PalmOffset(Transform hand, Transform mid)
        {
            if (hand == null || mid == null) return Vector3.zero;
            return (mid.position - hand.position) * 0.55f;
        }

        private void PlaceBlade(Vector3 up, Vector3 fwd, Vector3 right)
        {
            if (_blade == null || _rHand == null) return;
            Vector3 palm = _rHand.position + PalmOffset(_rHand, _rMid);
            Vector3 lPalm = _lHand.position + PalmOffset(_lHand, _lMid);
            // direção real entre as mãos (a lâmina repousa na palma esquerda), quase horizontal
            Vector3 dir = lPalm + up * 0.035f - palm;
            dir.y = Mathf.Clamp(dir.y, -0.05f * dir.magnitude, 0.05f * dir.magnitude);
            if (dir.sqrMagnitude < 1e-4f) dir = -right;
            dir.Normalize();
            // +Y da arma = cabo → ponta; lâmina de chapa virada para a frente (o fio para cima, como no vídeo)
            _blade.transform.rotation = Quaternion.LookRotation(fwd, dir);
            _blade.transform.position = palm;
        }

        /// <summary>
        /// Malha real: a joelheira do joelho de apoio encosta na pedra (os vértices mais baixos num raio de ~15 cm do
        /// joelho), sem afundar nem flutuar. Só o joelho manda (o pé da frente e os dedos dobrados podem assentar
        /// na pedra irregular). A pelve vai em Y absoluto: basta ajustar a "pedra" de referência (a raiz não se move).
        /// </summary>
        private void SeatOnStone()
        {
            if (_rLeg == null) return;
            Vector3 knee = _rLeg.position;
            var ys = new List<float>(4000);
            foreach (var smr in _animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || !smr.enabled) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var vs = baked.vertices;
                var m = smr.transform.localToWorldMatrix;
                for (int i = 0; i < vs.Length; i++)
                {
                    Vector3 w = m.MultiplyPoint3x4(vs[i]);
                    if (w.y > knee.y + 0.02f) continue;
                    if (new Vector2(w.x - knee.x, w.z - knee.z).sqrMagnitude > 0.15f * 0.15f) continue;
                    ys.Add(w.y);
                }
                if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            }
            if (ys.Count < 12) return;
            ys.Sort();
            float low = ys[Mathf.Clamp((int)(ys.Count * 0.02f), 0, ys.Count - 1)];
            GroundY += GroundY + 0.008f - low;
        }

        /// <summary>Avalia a pose num instante (batch/captura).</summary>
        public void EvaluateAt(float timeSeconds) => ApplyPose(timeSeconds);

        private void LateUpdate()
        {
            if (!_ready) return;
            ApplyPose(Time.time);
        }

        /// <summary>
        /// Levanta (fim do vídeo): devolve a altura da raiz, religa o Animator e entrega a espada.
        /// Retorna a espada da pose (o chamador decide se destrói; a do encontro em pé vai na mão pelo acoplamento de armas).
        /// </summary>
        public GameObject Release(bool destroyBlade = true)
        {
            var blade = _blade;
            if (_ready) ResetToBase();
            if (_animator != null) _animator.enabled = true; // o Animator volta a mandar (idle armado)
            _ready = false;
            enabled = false;
            if (destroyBlade && blade != null && _ownsBlade)
            {
                if (Application.isPlaying) Destroy(blade); else DestroyImmediate(blade);
                blade = null;
            }
            _blade = null;
            return blade;
        }
    }
}
