using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Camada procedural de NADO sobre o HeroAnimationController (o repo não tem clip de nado/flutuação):
    /// o controlador toca o idle; depois da avaliação do Animator esta camada sobrescreve braços (braçada crawl),
    /// pernas (batida) e dá ondulação à coluna, no referencial do corpo — que o controlador do Abismo inclina na
    /// horizontal conforme o vetor de nado (SwimStrokeCycle.BodyPitchDegrees). Funciona em qualquer humanoide.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class VaelMoraSwimPoseLayer : MonoBehaviour
    {
        public Animator Animator;
        [Range(0f, 1f)] public float Weight;      // 0 = desligado (superfície), 1 = nado pleno
        public float Intensity;                   // 0 = parado flutuando … 1 = velocidade máxima
        public float Phase { get; private set; }
        public bool Frozen;                       // Pausa Tática
        private HeroAnimationController _anim;
        private Transform _lUA, _lLA, _rUA, _rLA, _lUL, _lLL, _rUL, _rLL, _spine, _chest, _hips;

        public static VaelMoraSwimPoseLayer Attach(Transform hero)
        {
            var anim = hero.GetComponentInChildren<Animator>(true);
            var layer = hero.gameObject.GetComponent<VaelMoraSwimPoseLayer>();
            if (layer == null) layer = hero.gameObject.AddComponent<VaelMoraSwimPoseLayer>();
            layer.Animator = anim;
            layer.Cache();
            return layer;
        }

        public bool IsRigValid => _lUA != null && _rUA != null && _lUL != null && _rUL != null;

        private void Cache()
        {
            if (Animator == null || !Animator.isHuman) return;
            Transform B(HumanBodyBones b) => Animator.GetBoneTransform(b);
            _lUA = B(HumanBodyBones.LeftUpperArm); _lLA = B(HumanBodyBones.LeftLowerArm);
            _rUA = B(HumanBodyBones.RightUpperArm); _rLA = B(HumanBodyBones.RightLowerArm);
            _lUL = B(HumanBodyBones.LeftUpperLeg); _lLL = B(HumanBodyBones.LeftLowerLeg);
            _rUL = B(HumanBodyBones.RightUpperLeg); _rLL = B(HumanBodyBones.RightLowerLeg);
            _spine = B(HumanBodyBones.Spine); _chest = B(HumanBodyBones.Chest); _hips = B(HumanBodyBones.Hips);
        }

        /// <summary>Avança a fase (chamado pelo controlador com o dt do jogo — congela na Pausa Tática).</summary>
        public void Advance(float dt) { if (!Frozen) Phase += dt * SwimStrokeCycle.CyclesPerSecond(Intensity); }

        private void LateUpdate() => ApplyPose();

        /// <summary>Aplica a pose agora (capturas em edit mode, onde LateUpdate não roda).</summary>
        public void ApplyPose()
        {
            if (_anim == null) _anim = GetComponent<HeroAnimationController>();
            if (_anim != null && _anim.IsMountedPoseActive)
            {
                Weight = 0f;
                return;
            }
            if (Weight <= 0.001f || !IsRigValid) return;
            var root = transform;
            Vector3 bx = root.right, by = root.up, bz = root.forward;
            Vector3 W(VmVec3 v) => (bx * v.X + by * v.Y + bz * v.Z).normalized;
            float i = Mathf.Clamp01(Intensity);
            Aim(_lUA, _lLA, W(SwimStrokeCycle.ArmDirection(Phase, -1, i)));
            Aim(_rUA, _rLA, W(SwimStrokeCycle.ArmDirection(Phase, +1, i)));
            // antebraço: leve flexão durante a puxada (cotovelo alto)
            Aim(_lLA, Child(_lLA), W(SwimStrokeCycle.ArmDirection(Phase - 0.06f, -1, i)) + bz * 0.25f);
            Aim(_rLA, Child(_rLA), W(SwimStrokeCycle.ArmDirection(Phase - 0.06f, +1, i)) + bz * 0.25f);
            Aim(_lUL, _lLL, W(SwimStrokeCycle.LegDirection(Phase, -1, i)));
            Aim(_rUL, _rLL, W(SwimStrokeCycle.LegDirection(Phase, +1, i)));
            Aim(_lLL, Child(_lLL), W(SwimStrokeCycle.LegDirection(Phase - 0.08f, -1, i)) - bz * 0.18f);
            Aim(_rLL, Child(_rLL), W(SwimStrokeCycle.LegDirection(Phase - 0.08f, +1, i)) - bz * 0.18f);
            // ondulação da coluna (rolagem leve do crawl)
            float roll = Mathf.Sin(Phase * Mathf.PI * 2f) * 14f * i * Weight;
            if (_chest != null) _chest.rotation = Quaternion.AngleAxis(roll, by) * _chest.rotation;
            else if (_spine != null) _spine.rotation = Quaternion.AngleAxis(roll, by) * _spine.rotation;
        }

        private static Transform Child(Transform t) => t != null && t.childCount > 0 ? t.GetChild(0) : null;

        private void Aim(Transform bone, Transform child, Vector3 desired)
        {
            if (bone == null || child == null || desired.sqrMagnitude < 1e-6f) return;
            var cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            var full = Quaternion.FromToRotation(cur.normalized, desired.normalized) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, full, Weight);
        }

        /// <summary>Direção atual (mundo) do braço — usada pelos testes para provar que o ciclo move os membros.</summary>
        public Vector3 CurrentArmDirection(bool right)
        {
            var ua = right ? _rUA : _lUA; var la = right ? _rLA : _lLA;
            return ua != null && la != null ? (la.position - ua.position).normalized : Vector3.zero;
        }
    }
}
