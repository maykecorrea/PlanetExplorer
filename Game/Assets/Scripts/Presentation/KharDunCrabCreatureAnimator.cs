using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Animação dos caranguejos comuns de Khar-Dûn ("monster_devorador_crosta").
    /// O FBX é malha estática (sem esqueleto/clipes), então o corpo é animado proceduralmente num pivô filho:
    /// andar de lado (passo + balanço), respiração parada, bote do ataque, recuo do hit e morte (vira e afunda).
    /// A raiz (wrapper) continua sendo o Transform que a IA move; o visual original vira filho dela.
    /// </summary>
    public sealed class KharDunCrabCreatureAnimator : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public float Size { get; private set; } = 1f;
        public bool Frozen { get; set; }
        public float CurrentSpeed => _speed;

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _lastPos;
        private float _speed;
        private float _clock;
        private float _attackT = -1f, _hitT = -1f, _deathT = -1f;
        private float _phase;

        /// <summary>
        /// Embrulha o visual do caranguejo num pivô (wrapper) e liga a animação + colisor de seleção/golpe.
        /// Retorna o wrapper (o Transform que a IA deve mover). Idempotente.
        /// </summary>
        public static KharDunCrabCreatureAnimator Attach(Transform visual)
        {
            if (visual == null) return null;
            var existing = visual.GetComponentInParent<KharDunCrabCreatureAnimator>();
            if (existing != null) return existing;

            var wrapper = new GameObject("Crab_" + visual.name);
            wrapper.transform.SetParent(visual.parent, false);
            wrapper.transform.SetPositionAndRotation(visual.position, Quaternion.Euler(0f, visual.eulerAngles.y, 0f));
            visual.SetParent(wrapper.transform, true);

            var anim = wrapper.AddComponent<KharDunCrabCreatureAnimator>();
            anim.Body = visual;
            anim._baseLocalPos = visual.localPosition;
            anim._baseLocalRot = visual.localRotation;
            anim._lastPos = wrapper.transform.position;
            anim._phase = Mathf.Abs(visual.GetInstanceID() % 97) * 0.173f;

            // Malha de malha estática: o Animator vazio do import Generic não anima nada; desliga para não brigar com o pivô.
            var stray = visual.GetComponentInChildren<Animator>(true);
            if (stray != null && stray.runtimeAnimatorController == null) stray.enabled = false;

            // Nenhum caranguejo pode ser "estático" (batching estático congelaria a malha no lugar).
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;

            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(wrapper.transform, out Bounds b))
            {
                anim.Size = Mathf.Max(0.3f, b.size.y);
                var col = wrapper.AddComponent<CapsuleCollider>();
                col.isTrigger = true; // seleção/golpes; não atrapalha o raycast do chão (ignora trigger)
                float radius = Mathf.Max(0.3f, Mathf.Min(b.extents.x, b.extents.z));
                col.radius = radius;
                col.height = Mathf.Max(radius * 2f, b.size.y);
                col.center = wrapper.transform.InverseTransformPoint(b.center);
            }
            return anim;
        }

        public void PlayAttack() { if (_deathT < 0f) _attackT = 0f; }
        public void PlayHit() { if (_deathT < 0f) _hitT = 0f; }
        public void PlayDeath() { _deathT = 0f; _attackT = -1f; _hitT = -1f; }

        public void ResetAlive()
        {
            _attackT = _hitT = _deathT = -1f;
            _speed = 0f;
            _lastPos = transform.position;
            ApplyPose(default);
        }

        /// <summary>Avança a animação manualmente (EditMode/testes). Em jogo roda sozinho no LateUpdate.</summary>
        public CrabGaitPose Step(float dt)
        {
            if (dt <= 0f || Frozen) return default;
            Vector3 p = transform.position;
            Vector3 d = p - _lastPos; d.y = 0f;
            _lastPos = p;
            float instSpeed = d.magnitude / dt;
            _speed = Mathf.Lerp(_speed, instSpeed, Mathf.Clamp01(dt * 12f));

            _clock += dt;
            if (_attackT >= 0f) { _attackT += dt; if (_attackT > KharDunCrabRules.AttackTotalSeconds) _attackT = -1f; }
            if (_hitT >= 0f) { _hitT += dt; if (_hitT > KharDunCrabRules.HitReactSeconds) _hitT = -1f; }
            if (_deathT >= 0f) _deathT += dt;

            var pose = KharDunCrabRules.EvaluatePose(_clock + _phase, _speed, _attackT, _hitT, _deathT, Size);
            ApplyPose(pose);
            return pose;
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) Step(Time.deltaTime);
        }

        private void ApplyPose(CrabGaitPose pose)
        {
            if (Body == null) return;
            Body.localPosition = _baseLocalPos + new Vector3(pose.SideSway, pose.BobY + pose.SinkY, pose.ForwardOffset);
            Body.localRotation = Quaternion.Euler(pose.PitchDeg, pose.YawWobbleDeg, pose.RollDeg) * _baseLocalRot;
        }
    }
}
