using System;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// IK de pés para humanoides (herói, aliados, NPCs, monstros Mixamo), aplicado DEPOIS do Animator e da camada de idle:
    /// 1) Chão irregular: raio por pé (e no centro); o pé sobe/desce o desnível mantendo a altura animada do passo,
    ///    a bacia desce o necessário para o pé mais baixo alcançar, o pé inclina com a normal (até 25°). Suavizado.
    /// 2) Pés presos parado/girando no lugar (BipedFootPinPlanner): o pé apoiado não escorrega; quando a torção ou o
    ///    afastamento passa do limite, aquele pé dá um passo (arco) — um por vez.
    /// 3) Andando/correndo: trava do pé de apoio (stance lock). Quando o pé animado está no chão e quase parado no
    ///    mundo, a posição dele é gravada e o IK o mantém ali até ele levantar (ou esticar demais a perna). O resto de
    ///    descompasso entre passada do clip e velocidade real vira dobra de joelho em vez de patinação.
    /// IK analítico de 2 ossos (coxa/canela) com o joelho no plano atual (sem flip). Barato: 3 raios por quadro e só
    /// até <see cref="MaxDistanceFromCamera"/> m da câmera e com o corpo visível (fora disso não faz nada).
    /// </summary>
    [DefaultExecutionOrder(1100)] // depois do CharacterIdlePersonalityDriver (1000), que reescreve a pose humana
    [DisallowMultipleComponent]
    public sealed class HumanoidFootPlanting : MonoBehaviour
    {
        public const float MaxDistanceFromCamera = 35f;
        public const float MaxTiltDeg = 25f;
        public const float PinMaxBodySpeed = 0.15f;
        /// <summary>Trava de apoio: pé animado com velocidade no mundo abaixo de k·v_corpo + base (m/s).</summary>
        public const float LockSpeedFrac = 0.75f, LockSpeedBase = 0.10f;
        /// <summary>Solta quando o pé animado sobe isto × altura do quadril acima do mínimo recente.</summary>
        public const float LockLiftHipFrac = 0.07f;
        /// <summary>Solta se o alvo animado se afastar disto × quadril do ponto travado (perna esticaria demais).</summary>
        public const float LockMaxDriftHipFrac = 0.30f;
        public const float LockBlendSeconds = 0.06f, UnlockBlendSeconds = 0.10f;
        /// <summary>Empurrão (stagger): quando a perna travada vai esticar além disto × quadril, o pé dá um passo de
        /// recuperação (arco) até debaixo do corpo em vez de deslizar; um pé por vez.</summary>
        public const float RecoveryStepDriftHipFrac = 0.20f, RecoveryStepSeconds = 0.15f, RecoveryStepLiftHipFrac = 0.10f;
        /// <summary>Se os dois pés precisam e um já está no ar, o outro só desliza além disto (último recurso).</summary>
        public const float RecoveryHardDriftHipFrac = 0.55f;

        /// <summary>Amostrador de chão da cena (x, z) → y ou NaN; nulo = física (colliders).</summary>
        public static Func<float, float, float> GlobalGroundSampler;
        /// <summary>Liga/desliga tudo (diagnóstico / capturas antes-depois).</summary>
        public static bool GloballyEnabled = true;

        public bool GroundAdaptEnabled = true;
        public bool PinEnabled = true;
        public bool StanceLockEnabled = true;

        private HeroAnimationController _anim;
        private Animator _animator;
        private Transform _root, _hips;
        private readonly Transform[] _upper = new Transform[2], _lower = new Transform[2], _foot = new Transform[2], _toes = new Transform[2];
        private BipedFootPinPlanner _planner;
        private readonly GaitVec[] _desired = new GaitVec[2];
        private readonly float[] _desiredYaw = new float[2];
        private readonly float[] _offset = new float[2];
        private readonly Vector3[] _normal = { Vector3.up, Vector3.up };
        private float _pelvis, _pinWeight;
        private readonly bool[] _locked = new bool[2];
        private readonly float[] _lockW = new float[2];
        private readonly Vector3[] _lockPos = new Vector3[2];
        private readonly Vector3[] _prevAnim = new Vector3[2];
        private readonly float[] _minH = { float.MaxValue, float.MaxValue };
        private bool _hasPrevAnim;
        private readonly bool[] _stepping = new bool[2];
        private readonly Quaternion[] _lockRot = { Quaternion.identity, Quaternion.identity };
        private readonly Vector3[] _stepTo = new Vector3[2];
        // apoio travado: ponta do pé e altura do tornozelo no momento da trava (pivô calcanhar -> dedos ao tirar o calcanhar)
        private readonly Vector3[] _lockToe = new Vector3[2];
        private readonly float[] _lockAnkleH = new float[2];
        public const float ToePivotHipFrac = 0.06f;
        public static bool ToePivotEnabled = true;
        /// <summary>Round 6: andando, a trava entra inteira no quadro em que engata (sem rampa de entrada).</summary>
        public static bool InstantMoveLock = true;
        /// <summary>Round 7: pivô calcanhar/ponta pela altura do tornozelo em relação ao pé chato (mínimo recente), nos dois
        /// sentidos e contínuo — cobre o pouso de ponta (andar de costas): a ponta fica e o calcanhar desce até o chão.</summary>
        public static bool ToePivotFlatRef = true;
        /// <summary>Round 7: o pé apoiado não gira em yaw (o blend 2D gira o pé do clip no apoio e a ponta varria o chão).</summary>
        public static bool LockYawEnabled = true;
        private readonly float[] _flatAnkleH = { float.MaxValue, float.MaxValue };
        private readonly float[] _flatToeH = { float.MaxValue, float.MaxValue };
        /// <summary>Round 7: 0 = pivô pela altura do tornozelo sobre o pé chato; 1 = pelo contato (a ponta que subiu MENOS
        /// em relação ao próprio mínimo é o pivô: calcanhar alto = ponta, ponta alta = calcanhar).</summary>
        public static int PivotMode = 0;
        /// <summary>Round 7: pé apontando para baixo além do pé chato (pouso de ponta, andar de costas) = a ponta é o contato.</summary>
        public static bool ToeDownPivot = true;
        public const float ToeDownHipFrac = 0.012f;
        private readonly float[] _flatOffY = { float.NaN, float.NaN };
        /// <summary>Round 7: a trava engata pela velocidade do ponto de contato mais lento (tornozelo OU ponta): no pouso de ponta
        /// o tornozelo do clip ainda gira rápido com a ponta já parada no chão.</summary>
        public static bool LockGateByContact = true;
        private readonly Vector3[] _prevToe = new Vector3[2];
        public const float PivotContactHipFrac = 0.02f;
        public readonly float[] DiagPivot = new float[2], DiagHeelLift = new float[2], DiagOffY = new float[2], DiagYaw = new float[2];
        /// <summary>Peso da trava de yaw: 1 no pouso, cai na fase de ponta (gira em volta da ponta parada) — solta sem estalo.</summary>
        private readonly float[] _yawW = new float[2];
        public const float YawReleaseSeconds = 0.12f;
        private readonly float[] _lockYaw = new float[2];
        private readonly float[] _stepT = new float[2];
        private readonly float[] _stepLift = new float[2];
        private readonly Vector3[] _stepFrom = new Vector3[2];
        public int RecoverySteps { get; private set; }
        public bool IsRecoveryStepping(int i) => _stepping[i];
        public int StanceLocks { get; private set; }
        /// <summary>Diagnóstico (captura do editor): deriva do pé do clip até a trava, velocidade do pé do clip, "baixo", passo.</summary>
        public readonly float[] DiagDrift = new float[2], DiagVAnim = new float[2];
        public readonly bool[] DiagLow = new bool[2], DiagStepping = new bool[2];
        private Vector3 _lastRootPos;
        private bool _hasLast;
        private float _bodySpeed;
        private Renderer[] _renderers;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        private static Camera _cam; private static int _camFrame = -1;

        public float PelvisOffset => _pelvis;
        public float PinWeight => _pinWeight;
        public BipedFootPinPlanner Planner => _planner;
        public bool LastFrameSkippedByCulling { get; private set; }
        public Transform FootBone(int i) => _foot[i];
        public Transform ToeBone(int i) => _toes[i] != null ? _toes[i] : _foot[i];
        public bool IsFootStanceLocked(int i) => _locked[i] && _lockW[i] > 0.99f;
        public float StanceLockWeight(int i) => _lockW[i];
        public bool IsFootPinned(int i) => _planner != null && _planner.Active && !_planner.IsSwinging(i) && _pinWeight > 0.99f;

        public static HumanoidFootPlanting Attach(HeroAnimationController anim, Animator animator)
        {
            if (anim == null || animator == null || !animator.isHuman) return null;
            var fp = animator.GetComponent<HumanoidFootPlanting>();
            if (fp == null) fp = animator.gameObject.AddComponent<HumanoidFootPlanting>();
            fp.Init(anim, animator);
            return fp.IsValid ? fp : null;
        }

        public bool IsValid => _hips != null && _foot[0] != null && _foot[1] != null && _upper[0] != null && _lower[1] != null;

        private void Init(HeroAnimationController anim, Animator animator)
        {
            _anim = anim; _animator = animator; _root = anim.transform;
            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            _upper[0] = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _upper[1] = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _lower[0] = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); _lower[1] = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _foot[0] = animator.GetBoneTransform(HumanBodyBones.LeftFoot); _foot[1] = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _toes[0] = animator.GetBoneTransform(HumanBodyBones.LeftToes); _toes[1] = animator.GetBoneTransform(HumanBodyBones.RightToes);
            _renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _planner = new BipedFootPinPlanner(Mathf.Max(0.3f, anim.CharacterHipsHeightMeters));
            for (int i = 0; i < 2; i++) _flatOffY[i] = _toes[i] != null && _foot[i] != null ? _toes[i].position.y - _foot[i].position.y : float.NaN; // pose de bind (pé chato)
            _hasLast = false;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || _anim == null) return;
            ApplyNow(_anim.UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        public void ResetState()
        {
            _planner?.Release(); _pelvis = 0f; _pinWeight = 0f; _hasLast = false; _offset[0] = _offset[1] = 0f;
            for (int i = 0; i < 2; i++) { _locked[i] = false; _lockW[i] = 0f; _minH[i] = float.MaxValue; _flatAnkleH[i] = float.MaxValue; _flatToeH[i] = float.MaxValue; _stepping[i] = false; _stepLift[i] = 0f; }
            _hasPrevAnim = false;
        }

        public void ApplyNow(float dt)
        {
            if (!GloballyEnabled || !IsValid || dt <= 0f) return;
            if (Culled()) { LastFrameSkippedByCulling = true; ResetState(); return; }
            LastFrameSkippedByCulling = false;
            float hipH = Mathf.Max(0.3f, _anim.CharacterHipsHeightMeters);
            _planner.HipHeight = hipH;

            Vector3 rootPos = _root.position;
            if (_hasLast)
            {
                Vector3 d = rootPos - _lastRootPos; d.y = 0f;
                float v = d.magnitude / dt;
                if (v > 25f) ResetState(); // teleporte
                else _bodySpeed = Mathf.Lerp(_bodySpeed, v, Mathf.Clamp01(dt * 20f));
            }
            _lastRootPos = rootPos; _hasLast = true;

            Vector3 up = Vector3.up;
            // 1) chão: desnível de cada pé em relação ao centro
            float gc = 0f;
            bool ground = GroundAdaptEnabled && TrySampleGround(rootPos, hipH, out gc, out _);
            for (int i = 0; i < 2; i++)
            {
                float target = 0f; Vector3 n = Vector3.up;
                if (ground && TrySampleGround(_foot[i].position, hipH, out float gi, out n))
                    target = Mathf.Clamp(gi - gc, -0.35f * hipH, 0.35f * hipH);
                _offset[i] = Mathf.Lerp(_offset[i], target, Mathf.Clamp01(dt * 14f));
                _normal[i] = Vector3.Slerp(_normal[i], n, Mathf.Clamp01(dt * 12f));
            }
            float pelvisTarget = Mathf.Min(0f, Mathf.Min(_offset[0], _offset[1]));
            _pelvis = Mathf.Lerp(_pelvis, pelvisTarget, Mathf.Clamp01(dt * 10f));

            // 2) pés presos (parado / girando no lugar)
            bool pin = PinEnabled && _anim.FootPinAllowed && _bodySpeed < PinMaxBodySpeed;
            if (_anim.StanceLockIsStagger && _pinWeight > 0f && StanceLockEnabled)
            {
                // golpe com os pés presos: passa o ponto preso direto para a trava de apoio (sem rampa de 0,12 s em que o
                // pé escorregava junto com o empurrão)
                for (int i = 0; i < 2; i++)
                {
                    var o = _planner.Foot(i);
                    Vector3 cur = _foot[i].position;
                    _lockPos[i] = Vector3.Lerp(cur, new Vector3(o.X, cur.y, o.Z), _pinWeight);
                    _lockRot[i] = _foot[i].rotation;
                    _lockToe[i] = ToeBone(i).position + (_lockPos[i] - cur); _lockAnkleH[i] = cur.y - rootPos.y;
                    _locked[i] = true; _lockW[i] = 1f; _stepping[i] = false; _stepLift[i] = 0f;
                }
                _pinWeight = 0f; _planner.Release();
            }
            _pinWeight = Mathf.MoveTowards(_pinWeight, pin ? 1f : 0f, dt / 0.12f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = _foot[i].position;
                _desired[i] = new GaitVec(p.x, p.y, p.z);
                _desiredYaw[i] = FootYaw(i);
            }
            _planner.Step(dt, _desired, _desiredYaw, pin || _pinWeight > 0f);

            // pose animada dos pés antes de mexer na bacia
            var animFoot = new Vector3[2]; var animRot = new Quaternion[2];
            var animToe = new Vector3[2];
            for (int i = 0; i < 2; i++) { animFoot[i] = _foot[i].position; animRot[i] = _foot[i].rotation; animToe[i] = ToeBone(i).position; }

            // 3) trava do pé de apoio andando
            UpdateStanceLocks(dt, hipH, rootPos.y, animFoot, animRot, animToe);

            if (Mathf.Abs(_pelvis) < 1e-4f && _pinWeight <= 0f && _lockW[0] <= 0f && _lockW[1] <= 0f
                && Mathf.Abs(_offset[0]) < 1e-4f && Mathf.Abs(_offset[1]) < 1e-4f)
                return; // nada a corrigir (chão plano, sem apoio travado)
            _hips.position += up * _pelvis;

            for (int i = 0; i < 2; i++)
            {
                var o = _planner.Foot(i);
                Vector3 pinned = new Vector3(o.X, animFoot[i].y, o.Z);
                Vector3 target = Vector3.Lerp(animFoot[i], pinned, _pinWeight);
                float lw = _lockW[i] * (1f - _pinWeight);
                Quaternion yawFix = Quaternion.identity;
                if (lw > 0f)
                {
                    Vector3 lp = _lockPos[i];
                    Vector3 off = animToe[i] - animFoot[i];
                    if (LockYawEnabled && !_stepping[i] && !_anim.StanceLockIsStagger && _toes[i] != null)
                    {
                        Vector3 hz = off; hz.y = 0f;
                        if (hz.sqrMagnitude > 1e-4f)
                        {
                            float dy = Mathf.DeltaAngle(Mathf.Atan2(hz.x, hz.z) * Mathf.Rad2Deg, _lockYaw[i]);
                            DiagYaw[i] = dy;
                            yawFix = Quaternion.AngleAxis(dy * lw * _yawW[i], up);
                            off = yawFix * off;
                        }
                    }
                    if (ToePivotFlatRef && ToePivotEnabled && !_stepping[i] && !_anim.StanceLockIsStagger && _toes[i] != null)
                    {
                        // round 7: pivô pela altura do tornozelo sobre o pé chato. Calcanhar no chão: o tornozelo fica e a ponta
                        // acompanha; calcanhar alto (saída do passo OU pouso de ponta): a ponta fica e o tornozelo é derivado dela.
                        // Os dois pontos guardados se atualizam um pelo outro a cada quadro, então a troca nunca salta.
                        float heelLift = animFoot[i].y - rootPos.y - _flatAnkleH[i];
                        DiagHeelLift[i] = heelLift; DiagOffY[i] = off.y;
                        float w = PivotMode == 1
                            ? (heelLift - (animToe[i].y - rootPos.y - _flatToeH[i])) / (PivotContactHipFrac * hipH)
                            : heelLift / (ToePivotHipFrac * hipH);
                        if (ToeDownPivot && !float.IsNaN(_flatOffY[i]))
                        {
                            // ponta abaixo da altura que teria com o pé chato: pousou de ponta, o calcanhar ainda vai descer
                            float down = (_flatOffY[i] - off.y) / (ToeDownHipFrac * hipH) - 1f;
                            if (down > 0f) w = Mathf.Max(w, down);
                            // apoio estável com o pé chato: acompanha a altura neutra ponta-tornozelo (o clip pode diferir do bind)
                            if (w <= 0f && Mathf.Abs(heelLift) < 0.004f * hipH && DiagVAnim[i] < 0.3f)
                                _flatOffY[i] = Mathf.Lerp(_flatOffY[i], off.y, Mathf.Clamp01(dt * 2f));
                        }
                        DiagPivot[i] = w > 0f ? 1f : 0f;
                        if (w > 0f) _yawW[i] = Mathf.MoveTowards(_yawW[i], 0f, dt / YawReleaseSeconds);
                        if (w <= 0f) _lockToe[i] = lp + off;
                        else { lp = _lockToe[i] - off; _lockPos[i].x = lp.x; _lockPos[i].z = lp.z; }
                    }
                    else if (ToePivotEnabled && !_stepping[i] && !_anim.StanceLockIsStagger && _toes[i] != null)
                    {
                        // calcanhar subindo no clip (saída do passo): o pivô passa para os dedos, que ficam onde travaram;
                        // o tornozelo vai para onde a ponta travada manda (senão os dedos varrem o chão)
                        float w = Mathf.Clamp01((animFoot[i].y - rootPos.y - _lockAnkleH[i]) / (ToePivotHipFrac * hipH));
                        // round 6: congela (não interpola). Com a rampa a ponta travada era puxada para a ponta que gira com o clip
                        // enquanto 0 < w < 1 e os dedos varriam o chão (0,1–0,4 m/s no herói). No quadro da troca as duas
                        // coincidem (a ponta travada É a ponta sobre o calcanhar travado), então a troca não salta.
                        Vector3 heelToe = lp + (animToe[i] - animFoot[i]);
                        if (w <= 0f) _lockToe[i] = heelToe;
                        else lp = _lockToe[i] - (animToe[i] - animFoot[i]);
                    }
                    target.x = Mathf.Lerp(target.x, lp.x, lw); target.z = Mathf.Lerp(target.z, lp.z, lw);
                }
                target.y = animFoot[i].y + _offset[i] + _planner.Lift(i) * _pinWeight + _stepLift[i] * lw;
                Quaternion rot = yawFix * animRot[i];
                if (_anim.StanceLockIsStagger && lw > 0f)
                {
                    // apoio travado no golpe: o pé inteiro (dedos inclusive) fica parado; no passo vai do apoio para o clip
                    float k = _stepping[i] ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stepT[i])) : 1f;
                    rot = Quaternion.Slerp(rot, _lockRot[i], lw * k);
                }
                float yawDelta = BipedFootPinPlanner.DeltaAngle(_desiredYaw[i], _planner.FootYaw(i)) * _pinWeight;
                rot = Quaternion.AngleAxis(yawDelta, up) * rot;
                Quaternion tilt = Quaternion.FromToRotation(up, _normal[i]);
                float ang = Quaternion.Angle(Quaternion.identity, tilt);
                if (ang > MaxTiltDeg) tilt = Quaternion.Slerp(Quaternion.identity, tilt, MaxTiltDeg / ang);
                rot = tilt * rot;
                SolveTwoBone(_upper[i], _lower[i], _foot[i], target);
                _foot[i].rotation = rot;
            }
        }

        private void UpdateStanceLocks(float dt, float hipH, float groundY, Vector3[] animFoot, Quaternion[] animRot, Vector3[] animToe)
        {
            bool stagger = _anim.StanceLockIsStagger;
            bool allowed = StanceLockEnabled && _anim.StanceLockAllowed && (_bodySpeed >= PinMaxBodySpeed || stagger) && _pinWeight <= 0f;
            for (int i = 0; i < 2; i++)
            {
                // altura do pé (o mais baixo entre tornozelo e dedos) relativa à raiz; mínimo recente sobe devagar
                float h = animFoot[i].y - groundY;
                if (_toes[i] != null) h = Mathf.Min(h, _toes[i].position.y - groundY + (animFoot[i].y - _foot[i].position.y));
                _minH[i] = Mathf.Min(h, _minH[i] == float.MaxValue ? h : _minH[i] + 0.05f * hipH * dt);
                float ah = animFoot[i].y - groundY;
                _flatAnkleH[i] = Mathf.Min(ah, _flatAnkleH[i] == float.MaxValue ? ah : _flatAnkleH[i] + 0.02f * hipH * dt);
                float th = animToe[i].y - groundY;
                _flatToeH[i] = Mathf.Min(th, _flatToeH[i] == float.MaxValue ? th : _flatToeH[i] + 0.02f * hipH * dt);
                float vAnim = 0f;
                float vGate = 0f;
                if (_hasPrevAnim)
                {
                    Vector3 d = animFoot[i] - _prevAnim[i]; d.y = 0f; vAnim = d.magnitude / dt; vGate = vAnim;
                    if (LockGateByContact && _toes[i] != null) { Vector3 dt2 = animToe[i] - _prevToe[i]; dt2.y = 0f; vGate = Mathf.Min(vAnim, dt2.magnitude / dt); }
                }
                bool low = h <= _minH[i] + LockLiftHipFrac * hipH;
                if (!allowed || !_hasPrevAnim)
                {
                    _locked[i] = false; _stepping[i] = false; _stepLift[i] = 0f;
                }
                else if (_stepping[i])
                {
                    // passo de recuperação: arco do ponto travado até onde o clip quer o pé (que anda com o corpo)
                    _stepT[i] += dt / RecoveryStepSeconds;
                    float t = Mathf.Clamp01(_stepT[i]);
                    float e = t * t * (3f - 2f * t);
                    // segue o pé do clip (que vai com o corpo) até 70% do passo; depois o ponto de pouso fica fixo para o pé
                    // chegar parado ao chão (pousar arrastando também é deslizar)
                    if (_stepT[i] - dt / RecoveryStepSeconds < 0.7f) _stepTo[i] = animFoot[i];
                    Vector3 to = _stepTo[i];
                    _lockPos[i] = new Vector3(Mathf.Lerp(_stepFrom[i].x, to.x, e), to.y, Mathf.Lerp(_stepFrom[i].z, to.z, e));
                    _stepLift[i] = Mathf.Sin(Mathf.PI * t) * RecoveryStepLiftHipFrac * hipH;
                    if (t >= 1f) { _stepping[i] = false; _stepLift[i] = 0f; _lockPos[i] = to; _lockRot[i] = animRot[i]; _lockToe[i] = animToe[i] + (to - animFoot[i]); _lockAnkleH[i] = animFoot[i].y - groundY; { Vector3 hz = animToe[i] - animFoot[i]; hz.y = 0f; _lockYaw[i] = hz.sqrMagnitude > 1e-6f ? Mathf.Atan2(hz.x, hz.z) * Mathf.Rad2Deg : _root.eulerAngles.y; _yawW[i] = 1f; } } // pousa e trava ali
                }
                else if (_locked[i])
                {
                    Vector3 drift = animFoot[i] - _lockPos[i]; drift.y = 0f;
                    float dm = drift.magnitude;
                    if (stagger)
                    {
                        // empurrão: o pé só sai do lugar com um passo (nunca deslizando); o clip levantar o pé não solta
                        // o outro pé já passou da metade do passo: este pode sair (passinho arrastado, como um tropeço real)
                        bool otherFree = !_stepping[1 - i] || _stepT[1 - i] >= 0.85f;
                        // quem dá o passo é o pé descarregado (o mais alto no clip); o pé de apoio só sai se o outro já pousou e
                        // a perna dele vai esticar demais
                        float hi = animFoot[i].y, ho = animFoot[1 - i].y;
                        bool unloaded = hi >= ho - 0.02f * hipH || !_locked[1 - i];
                        float need = unloaded ? RecoveryStepDriftHipFrac : 0.32f;
                        if (dm > need * hipH && otherFree)
                        { _stepping[i] = true; _stepT[i] = 0f; _stepFrom[i] = _lockPos[i]; RecoverySteps++; }
                        // sem soltar por deriva: esperar o outro pé pousar é melhor do que deslizar
                    }
                    else if (!low || dm > LockMaxDriftHipFrac * hipH) _locked[i] = false;
                }
                else if (low && _lockW[i] <= 0.01f && (stagger || vGate < LockSpeedFrac * _bodySpeed + LockSpeedBase))
                {
                    // só um pé novo por vez se o outro já está travado e animado no ar não importa; trava aqui
                    _locked[i] = true; _lockPos[i] = animFoot[i]; _lockRot[i] = animRot[i]; _lockToe[i] = animToe[i]; _lockAnkleH[i] = animFoot[i].y - groundY; StanceLocks++;
                    { Vector3 hz = animToe[i] - animFoot[i]; hz.y = 0f; _lockYaw[i] = hz.sqrMagnitude > 1e-6f ? Mathf.Atan2(hz.x, hz.z) * Mathf.Rad2Deg : _root.eulerAngles.y; _yawW[i] = 1f; }
                    // round 6: andando, a trava entra inteira no quadro em que engata (a posição travada é a do clip neste
                    // quadro: não salta; com a rampa de 0,06 s o pé ainda escorregava 0,3–0,5 m/s ao pousar)
                    if (!stagger && InstantMoveLock) _lockW[i] = 1f;
                }
                { Vector3 dd = animFoot[i] - _lockPos[i]; dd.y = 0f; DiagDrift[i] = _locked[i] ? dd.magnitude : 0f; DiagVAnim[i] = vAnim; DiagLow[i] = low; DiagStepping[i] = _stepping[i]; }
                float rate = _locked[i] ? dt / LockBlendSeconds : dt / UnlockBlendSeconds;
                _lockW[i] = Mathf.MoveTowards(_lockW[i], _locked[i] ? 1f : 0f, rate);
                _prevAnim[i] = animFoot[i]; _prevToe[i] = animToe[i];
            }
            _hasPrevAnim = true;
        }

        private float FootYaw(int i)
        {
            Vector3 f = _toes[i] != null ? _toes[i].position - _foot[i].position : _root.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-6f) f = _root.forward;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        private bool Culled()
        {
            if (Time.frameCount != _camFrame) { _cam = Camera.main; _camFrame = Time.frameCount; }
            if (!Application.isPlaying || _cam == null) return false;
            if ((_cam.transform.position - _root.position).sqrMagnitude > MaxDistanceFromCamera * MaxDistanceFromCamera) return true;
            if (_renderers != null && _renderers.Length > 0)
            {
                foreach (var r in _renderers) if (r != null && r.isVisible) return false;
                return true;
            }
            return false;
        }

        private bool TrySampleGround(Vector3 p, float hipH, out float y, out Vector3 normal)
        {
            normal = Vector3.up; y = 0f;
            if (GlobalGroundSampler != null)
            {
                float s = GlobalGroundSampler(p.x, p.z);
                if (!float.IsNaN(s)) { y = s; return true; }
            }
            float up = 0.6f * hipH, len = 1.4f * hipH;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + up, p.z), Vector3.down, Hits, up + len, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool found = false;
            for (int k = 0; k < n; k++)
            {
                var h = Hits[k];
                if (h.collider == null || h.collider.transform.IsChildOf(_root)) continue;
                if (h.normal.y < 0.45f) continue; // parede, não piso
                if (h.collider.GetComponentInParent<HeroAnimationController>() != null) continue;
                if (h.distance < best) { best = h.distance; y = h.point.y; normal = h.normal; found = true; }
            }
            return found;
        }

        /// <summary>IK analítico de 2 ossos: mantém o plano do joelho atual e leva o pé ao alvo (alcance limitado).</summary>
        public static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target)
        {
            Vector3 ap = a.position, bp = b.position, cp = c.position;
            float lab = (bp - ap).magnitude, lcb = (cp - bp).magnitude;
            if (lab < 1e-4f || lcb < 1e-4f) return;
            float lat = Mathf.Clamp((target - ap).magnitude, Mathf.Abs(lab - lcb) + 1e-3f, lab + lcb - 1e-3f);
            float ac_ab0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((cp - ap).normalized, (bp - ap).normalized), -1f, 1f));
            float ba_bc0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((ap - bp).normalized, (cp - bp).normalized), -1f, 1f));
            float ac_ab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float ba_bc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
            Vector3 axis = Vector3.Cross(cp - ap, bp - ap);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(cp - ap, a.forward);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.right;
            axis.Normalize();
            a.rotation = Quaternion.AngleAxis((ac_ab1 - ac_ab0) * Mathf.Rad2Deg, axis) * a.rotation;
            b.rotation = Quaternion.AngleAxis((ba_bc1 - ba_bc0) * Mathf.Rad2Deg, axis) * b.rotation;
            Vector3 cNow = c.position - a.position, want = target - a.position;
            if (cNow.sqrMagnitude > 1e-8f && want.sqrMagnitude > 1e-8f)
                a.rotation = Quaternion.FromToRotation(cNow, want) * a.rotation;
        }
    }
}
