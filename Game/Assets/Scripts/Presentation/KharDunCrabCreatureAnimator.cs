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

        /// <summary>Quando verdadeiro (ex.: durante saída da terra), ignora a vibração de posição na medição de caminhada.</summary>
        public bool SuppressLocomotionSampling { get; set; }

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _lastPos;
        private float _lastBodyWorldYaw;
        private bool _hasLastBodyWorldYaw;
        private float _speed;
        private float _turnSpeedDeg;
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
            anim._lastBodyWorldYaw = visual.eulerAngles.y;
            anim._hasLastBodyWorldYaw = true;
            anim._phase = Mathf.Abs(Unity67IdCompat.LegacyInstanceId(visual) % 97) * 0.173f;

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

            // Nenhum caranguejo/escaravelho pode ser "estático" nem congelar as pernas fora do centro do frustum.
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr != null) smr.updateWhenOffscreen = true;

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

        /// <summary>Sincroniza posição/rotação após teleporte, snap inicial no solo ou término da emergência (evita pico falso de velocidade).</summary>
        public void SyncPosition()
        {
            _lastPos = transform.position;
            _speed = 0f;
            _turnSpeedDeg = 0f;
            _moveAngleLocal = 0f;
            if (Body != null)
            {
                _lastBodyWorldYaw = Body.eulerAngles.y;
                _hasLastBodyWorldYaw = true;
            }
            else _hasLastBodyWorldYaw = false;
        }

        public void ResetAlive()
        {
            _attackT = _hitT = _deathT = _hitClipT = -1f;
            _speed = 0f;
            _turnSpeedDeg = 0f;
            _moveAngleLocal = 0f;
            _sideYaw = 0f;
            SuppressLocomotionSampling = false;
            _lastPos = transform.position;
            if (UsingClips)
            {
                _rig.Restart(CrabClip.Idle);
                ApplyClips(0f);
            }
            else ApplyPose(default);
            if (Body != null)
            {
                _lastBodyWorldYaw = Body.eulerAngles.y;
                _hasLastBodyWorldYaw = true;
            }
        }

        /// <summary>Avança a animação manualmente (EditMode/testes). Em jogo roda sozinho no LateUpdate.</summary>
        public CrabGaitPose Step(float dt)
        {
            if (dt <= 0f || Frozen) return default;
            Vector3 p = transform.position;
            Vector3 d = p - _lastPos; d.y = 0f;
            _lastPos = p;

            bool oneShotActive = _deathT >= 0f || _attackT >= 0f || _hitClipT >= 0f;
            float dist = d.magnitude;
            float rawSpeed = dist / dt;
            bool isTeleport = dist > 1.5f || rawSpeed > 12f;
            float speedAlpha = 1f - Mathf.Exp(-12f * dt);

            if (oneShotActive || SuppressLocomotionSampling || isTeleport)
            {
                // Bote (StepStrikeTowards), empurrão de hit (ApplyKnockback), emergência ou snap no terreno
                // não podem contaminar a velocidade/direção de marcha lateral.
                _speed = Mathf.Lerp(_speed, 0f, speedAlpha);
                _moveAngleLocal = Mathf.LerpAngle(_moveAngleLocal, 0f, 1f - Mathf.Exp(-10f * dt));
            }
            else
            {
                float instSpeed = Mathf.Min(rawSpeed, 8f);
                _speed = Mathf.Lerp(_speed, instSpeed, speedAlpha);
                // Direção real do passo relativa ao rosto do wrapper: exige deslocamento sustentado (ignora micro-empurrão de 1 frame).
                if (instSpeed > 0.25f && _speed > 0.20f)
                {
                    Vector3 f = transform.forward; f.y = 0f;
                    float ang = f.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(f, d, Vector3.up) : 0f;
                    _moveAngleLocal = Mathf.LerpAngle(_moveAngleLocal, ang, 1f - Mathf.Exp(-20f * dt));
                }
                else
                {
                    _moveAngleLocal = Mathf.LerpAngle(_moveAngleLocal, 0f, 1f - Mathf.Exp(-8f * dt));
                }
            }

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
            float yawSharpness = Mathf.Abs(mix.SideYawTargetDeg) > 1e-3f ? 14f : 11f;
            _sideYaw = dt > 0f ? KharDunCrabClipRules.SmoothYaw(_sideYaw, sideTarget, dt, yawSharpness) : sideTarget;
            _sideYaw = KharDunCrabClipRules.NormalizeAngle180(_sideYaw);
            Body.localPosition = _baseLocalPos;
            Body.localRotation = Quaternion.Euler(0f, _sideYaw, 0f) * _baseLocalRot;

            // Passos das 8 pernas ao girar no lugar (olhando na patrulha, encarando em alerta ou alinhando ao parar)
            float bodyWorldYaw = Body.eulerAngles.y;
            bool oneShot = _deathT >= 0f
                || (_attackT >= 0f && _attackT < KharDunCrabClipRules.AttackClipSeconds)
                || (_hitClipT >= 0f && _hitClipT < KharDunCrabClipRules.HitClipSeconds);
            if (dt > 0f && _hasLastBodyWorldYaw)
            {
                float deltaYaw = Mathf.Abs(Mathf.DeltaAngle(_lastBodyWorldYaw, bodyWorldYaw));
                // Ignora giros instantâneos (> 60° num único frame, ex.: snap de hit/spawn) para não disparar marcha falsa
                float instTurnDeg = deltaYaw > 60f ? 0f : (deltaYaw / dt);
                float turnAlpha = 1f - Mathf.Exp(-(instTurnDeg < _turnSpeedDeg ? 22f : 14f) * dt);
                _turnSpeedDeg = Mathf.Lerp(_turnSpeedDeg, Mathf.Min(instTurnDeg, 420f), turnAlpha);
            }
            else
            {
                _turnSpeedDeg = 0f;
            }
            _lastBodyWorldYaw = bodyWorldYaw;
            _hasLastBodyWorldYaw = true;

            if (!SuppressLocomotionSampling)
                mix = KharDunCrabClipRules.ApplyTurnInPlaceWalk(mix, _turnSpeedDeg, scale, oneShot);

            // Guarda: o clipe attack fica segurado no quadro de antecipação (sem disparar o evento Impact)
            float atkT = guard ? KharDunCrabClipRules.CombatIdleHoldTime(_clock + _phase) : _attackT;
            _rig.Evaluate(mix, dt, atkT, _hitClipT, _deathT, AttackRate);
        }

        private void OnDestroy()
        {
            _rig?.Dispose();
            _rig = null;
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) Step(Mathf.Min(Time.deltaTime, 0.05f));
        }

        private void ApplyPose(CrabGaitPose pose)
        {
            if (Body == null) return;
            Body.localPosition = _baseLocalPos + new Vector3(pose.SideSway, pose.BobY + pose.SinkY, pose.ForwardOffset);
            Body.localRotation = Quaternion.Euler(pose.PitchDeg, pose.YawWobbleDeg, pose.RollDeg) * _baseLocalRot;
        }
    }
}
