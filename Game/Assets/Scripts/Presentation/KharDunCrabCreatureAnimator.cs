using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Animação dos caranguejos comuns de Khar-Dûn ("monster_devorador_crosta").
    /// Com o FBX rigado (esqueleto + clipes idle/walk/attack/hit/death), toca os clipes num PlayableGraph
    /// (KharDunCrabClipRig): pernas em marcha de crustáceo, pinças abrindo e fechando, bote com impacto em 0,45 s,
    /// e o corpo gira de lado enquanto anda (caranguejo anda de lado) e volta a encarar o alvo no bote.
    /// Sem Animator ou sem os 5 clipes, cai no movimento por código: o corpo é animado proceduralmente num pivô
    /// filho (passo + balanço, respiração, bote, recuo do hit e morte que vira e afunda).
    /// A raiz (wrapper) continua sendo o Transform que a IA move; o visual original vira filho dela.
    /// </summary>
    public sealed class KharDunCrabCreatureAnimator : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public float Size { get; private set; } = 1f;
        public bool Frozen { get; set; }
        public float CurrentSpeed => _speed;
        /// <summary>Tocando os clipes do rig (falso = movimento por código).</summary>
        public bool UsingClips => _rig != null && _rig.IsValid;
        public KharDunCrabClipRig ClipRig => _rig;
        /// <summary>Giro de lado atual do corpo (graus, Y local do visual).</summary>
        public float SideYawDeg => _sideYaw;
        /// <summary>Quando verdadeiro (ex.: Escaravelho), anda sempre de frente em vez de virar de lado como caranguejo.</summary>
        public bool WalkForward { get; set; }
        /// <summary>Tempo até o corpo ficar parado na morte (clipe ou procedural).</summary>
        public float DeathDurationSeconds => UsingClips ? KharDunCrabClipRules.DeathClipSeconds : KharDunCrabRules.DeathSeconds;
        /// <summary>Disparado quando o bote cruza o impacto (0,45 s), nos dois modos.</summary>
        public event System.Action AttackImpact;

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _lastPos;
        private float _speed;
        private float _moveAngleLocal;
        private float _clock;
        private float _attackT = -1f, _hitT = -1f, _deathT = -1f;
        private float _phase;
        private float _hitClipT = -1f;
        private float _sideYaw;
        private KharDunCrabClipRig _rig;

        /// <summary>
        /// Embrulha o visual do caranguejo/escaravelho num pivô (wrapper) e liga a animação + colisor de seleção/golpe.
        /// Retorna o wrapper (o Transform que a IA deve mover). Idempotente.
        /// </summary>
        public static KharDunCrabCreatureAnimator Attach(Transform visual, string resourcesModelPath = null, bool walkForward = false)
        {
            if (visual == null) return null;
            var existing = visual.GetComponentInParent<KharDunCrabCreatureAnimator>();
            if (existing != null) return existing;

            string prefix = walkForward ? "Scarab_" : "Crab_";
            var wrapper = new GameObject(prefix + visual.name);
            wrapper.transform.SetParent(visual.parent, false);
            wrapper.transform.SetPositionAndRotation(visual.position, Quaternion.Euler(0f, visual.eulerAngles.y, 0f));
            visual.SetParent(wrapper.transform, true);

            var anim = wrapper.AddComponent<KharDunCrabCreatureAnimator>();
            anim.Body = visual;
            anim.WalkForward = walkForward;
            anim._baseLocalPos = visual.localPosition;
            anim._baseLocalRot = visual.localRotation;
            anim._lastPos = wrapper.transform.position;
            anim._phase = Mathf.Abs(visual.GetInstanceID() % 97) * 0.173f;

            // FBX rigado: toca os clipes. Sem rig/clipes: o Animator vazio do import Generic não anima nada; desliga
            // para não brigar com o pivô do movimento por código.
            anim._rig = KharDunCrabClipRig.TryCreate(visual, prefix + visual.name, resourcesModelPath);
            if (anim._rig != null)
            {
                var animGo = anim._rig.Animator.gameObject;
                if (animGo.GetComponent<KharDunCrabAnimEventReceiver>() == null) animGo.AddComponent<KharDunCrabAnimEventReceiver>();
                anim.ApplyClips(0f);
            }
            else
            {
                var stray = visual.GetComponentInChildren<Animator>(true);
                if (stray != null && stray.runtimeAnimatorController == null) stray.enabled = false;
            }

            // Nenhum caranguejo/escaravelho pode ser "estático" (batching estático congelaria a malha no lugar).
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

        /// <summary>Velocidade do bote (1 = clip autorado; o combate usa MonsterAttackRules.CommonCrabAttackRate).</summary>
        public float AttackRate = 1f;
        /// <summary>CombatIdle: o combate liga quando o caranguejo está atento/engajado e parado (pinças erguidas).</summary>
        public bool CombatAlert { get; set; }
        /// <summary>Peso atual (suavizado) do alerta.</summary>
        public float CombatAlertWeight => _alert;
        private float _alert;
        public void PlayAttack() { if (_deathT < 0f) _attackT = 0f; }
        public void PlayHit() { if (_deathT < 0f) { _hitT = 0f; _hitClipT = 0f; } }
        public void PlayDeath() { _deathT = 0f; _attackT = -1f; _hitT = -1f; _hitClipT = -1f; }

        public void ResetAlive()
        {
            _attackT = _hitT = _deathT = _hitClipT = -1f;
            _speed = 0f;
            _sideYaw = 0f;
            _lastPos = transform.position;
            if (UsingClips)
            {
                _rig.Restart(CrabClip.Idle);
                ApplyClips(0f);
            }
            else ApplyPose(default);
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
            // Direção real do passo relativa ao rosto do wrapper (ré/empurrão de separação: o lado certo lidera)
            if (instSpeed > 0.15f)
            {
                Vector3 f = transform.forward; f.y = 0f;
                float ang = f.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(f, d, Vector3.up) : 0f;
                _moveAngleLocal = Mathf.LerpAngle(_moveAngleLocal, ang, Mathf.Clamp01(dt * 10f));
            }
            else _moveAngleLocal = Mathf.LerpAngle(_moveAngleLocal, 0f, Mathf.Clamp01(dt * 4f));

            _clock += dt;
            if (_attackT >= 0f)
            {
                float before = _attackT;
                _attackT += dt * Mathf.Max(0.1f, AttackRate);
                if (KharDunCrabClipRules.CrossesImpact(before, _attackT)) AttackImpact?.Invoke();
                if (_attackT > KharDunCrabRules.AttackTotalSeconds) _attackT = -1f;
            }
            if (_hitT >= 0f) { _hitT += dt; if (_hitT > KharDunCrabRules.HitReactSeconds) _hitT = -1f; }
            if (_hitClipT >= 0f) { _hitClipT += dt; if (_hitClipT > KharDunCrabClipRules.HitClipSeconds) _hitClipT = -1f; }
            if (_deathT >= 0f) _deathT += dt;

            _alert = Mathf.MoveTowards(_alert, CombatAlert && _deathT < 0f ? 1f : 0f, KharDunCrabClipRules.CombatAlertBlendRate * dt);
            var pose = KharDunCrabRules.EvaluatePose(_clock + _phase, _speed, _attackT, _hitT, _deathT, Size);
            if (_alert > 0f && _attackT < 0f && _hitT < 0f && _deathT < 0f)
            {
                // Sem rig: guarda procedural — empina (pinças para cima), abaixa a traseira e balança de leve
                float still = 1f - Mathf.Clamp01(_speed / KharDunCrabClipRules.WalkFullSpeed);
                float flex = Mathf.Sin((_clock + _phase) * 2f * Mathf.PI * KharDunCrabClipRules.CombatIdleFlexHz);
                pose.PitchDeg += (-9f + 1.5f * flex) * _alert * still;
                pose.BobY += 0.03f * Size * _alert * still;
                pose.RollDeg += 1.2f * flex * _alert * still;
            }
            if (UsingClips) ApplyClips(dt);
            else ApplyPose(pose);
            return pose;
        }

        /// <summary>Modo rigado: mistura dos clipes + giro de lado do corpo (caranguejo) ou marcha frontal (escaravelho).</summary>
        private void ApplyClips(float dt)
        {
            if (Body == null || !UsingClips) return;
            float scale = Mathf.Abs(Body.lossyScale.x);
            var mix = KharDunCrabClipRules.EvaluateMixWithAlert(_speed, _attackT, _hitClipT, _deathT, scale, _alert, out bool guard);
            float sideTarget = WalkForward ? 0f : KharDunCrabClipRules.SideYawForMove(mix.SideYawTargetDeg, _moveAngleLocal, _sideYaw);
            _sideYaw = dt > 0f ? KharDunCrabClipRules.SmoothYaw(_sideYaw, sideTarget, dt) : sideTarget;
            Body.localPosition = _baseLocalPos;
            Body.localRotation = Quaternion.Euler(0f, _sideYaw, 0f) * _baseLocalRot;
            // Guarda: o clipe attack fica segurado no quadro de antecipação (sem disparar o evento Impact)
            float atkT = guard ? KharDunCrabClipRules.CombatIdleHoldTime(_clock + _phase) : _attackT;
            _rig.Evaluate(mix, dt, atkT, _hitClipT, _deathT);
        }

        private void OnDestroy()
        {
            _rig?.Dispose();
            _rig = null;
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
