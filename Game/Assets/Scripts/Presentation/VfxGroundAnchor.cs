using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Âncora de VFX reutilizável (anel, aura, decal, névoa, marcador): segue o pivô (pé) de um alvo,
    /// fica plano na normal do terreno e só copia o YAW do alvo — nunca pitch/roll de bone, animação ou câmera.
    /// Coloque no root do efeito (não dentro do esqueleto). Sem alvo, ancora onde foi posto.
    ///
    /// Uso: <c>VfxGroundAnchor.Attach(fxRoot, heroTransform, lift: 0.04f)</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxGroundAnchor : MonoBehaviour
    {
        public enum YawMode { Fixed, FollowTarget }

        [Tooltip("Pivô seguido (pé do personagem / objeto). Vazio = fica onde está.")]
        public Transform Target;
        [Tooltip("Folga acima do chão (m) ao longo da normal.")]
        public float Lift = VfxGroundAlign.DefaultLift;
        [Tooltip("Deslocamento no plano do chão, em relação ao yaw do alvo (x = lado, z = frente).")]
        public Vector2 PlanarOffset;
        [Tooltip("Copia a inclinação do terreno (rampa). Desligado = sempre plano no +Y do mundo.")]
        public bool AlignToTerrain = true;
        [Tooltip("Raio do efeito: >0,5 m usa a normal média da área (anel grande numa rampa).")]
        public float AreaRadius;
        public YawMode Yaw = YawMode.FollowTarget;
        [Tooltip("Segundos entre novas amostras do chão (0 = todo frame).")]
        public float ResampleInterval = 0.1f;

        private Vector3 _normal = Vector3.up;
        private Vector3 _groundPoint;
        private float _resampleClock = -1f;
        private Vector3 _lastSamplePos;
        private bool _hasSample;
        private Quaternion _fixedYaw = Quaternion.identity;

        public Vector3 GroundNormal => _normal;

        public static VfxGroundAnchor Attach(GameObject fx, Transform target, float lift = VfxGroundAlign.DefaultLift, float areaRadius = 0f)
        {
            if (fx == null) return null;
            var a = fx.GetComponent<VfxGroundAnchor>();
            if (a == null) a = fx.AddComponent<VfxGroundAnchor>();
            a.Target = target;
            a.Lift = lift;
            a.AreaRadius = areaRadius;
            a.Snap();
            return a;
        }

        private void OnEnable()
        {
            _fixedYaw = VfxGroundAlign.YawOnly(transform.rotation);
            _resampleClock = -1f;
            Snap();
        }

        private void LateUpdate() => Step(Time.deltaTime);

        /// <summary>Reposiciona já (spawn, teleporte, testes).</summary>
        public void Snap()
        {
            _resampleClock = -1f;
            Step(0f);
        }

        public void Step(float dt)
        {
            Vector3 pivot = Target != null ? Target.position : (_hasSample ? _groundPoint : transform.position);
            Quaternion yaw = Yaw == YawMode.FollowTarget && Target != null ? VfxGroundAlign.YawOnly(Target.rotation) : _fixedYaw;
            Vector3 near = pivot + yaw * new Vector3(PlanarOffset.x, 0f, PlanarOffset.y);

            _resampleClock -= dt;
            bool moved = !_hasSample || (near - _lastSamplePos).sqrMagnitude > 0.0025f;
            if (_resampleClock <= 0f || moved)
            {
                _resampleClock = ResampleInterval;
                _lastSamplePos = near;
                _hasSample = true;
                Transform ignore = Target != null ? Target.root : null;
                if (VfxGroundAlign.TrySampleGround(near, out var p, out var n, ignore, transform))
                {
                    _groundPoint = p;
                    _normal = AlignToTerrain
                        ? (AreaRadius > 0.5f ? VfxGroundAlign.SampleAreaNormal(near, AreaRadius, ignore, transform) : n)
                        : Vector3.up;
                }
                else
                {
                    _groundPoint = near;
                    _normal = Vector3.up;
                }
            }
            else
            {
                // entre amostras: acompanha o XZ do pivô e mantém a altura/normal da última amostra
                _groundPoint = new Vector3(near.x, _groundPoint.y, near.z);
            }

            transform.SetPositionAndRotation(_groundPoint + _normal * Lift, VfxGroundAlign.GroundRotation(_normal, yaw * Vector3.forward));
        }
    }
}
