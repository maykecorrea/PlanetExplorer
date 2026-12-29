using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Animador vivo do Lobo Vulcânico / Besta da Crosta ("monster_besta_crosta") em Khar-Dûn:
    /// - Desativa static batching em toda a hierarquia para nunca ficar congelado;
    /// - Aplica movimento procedural de quadrúpede (respiração viva, galope ao perseguir, postura de caça,
    ///   empino + cuspe de fogo para frente, recuo ao tomar dano e queda na morte);
    /// - Fornece a posição exata da boca (MuzzleWorldPosition) para lançar bolas de fogo 3D!
    /// </summary>
    public sealed class KharDunLavaWolfAnimator : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public float Size { get; private set; } = 1.2f;
        public bool Frozen { get; set; }
        public bool CombatAlert { get; set; }
        public float CurrentSpeed => _speed;
        /// <summary>Pernas procedurais (auto-rig + trote diagonal com pé travado). Null se a malha não permitir.</summary>
        public ProceduralQuadrupedRig Legs => _rig;
        public Vector3 CurrentVelocity => _velocity;
        public float DeathDurationSeconds => KharDunLavaWolfRules.DeathSeconds;

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;
        private Vector3 _lastPos;
        private float _speed;
        private Vector3 _velocity;
        private ProceduralQuadrupedRig _rig;
        private float _clock;
        private float _spitT = -1f;
        private float _hitT = -1f;
        private float _deathT = -1f;
        private float _phase;
        private Light _mouthGlowLight;
        private float _mouthGlowTimer;
        private LavaWolfMuzzleChargeVfx _activeMuzzleCharge;

        /// <summary>Posição aproximada da boca do lobo no mundo para disparar o cuspe de fogo.</summary>
        public Vector3 MuzzleWorldPosition =>
            transform.position + Vector3.up * (Size * 0.56f) + transform.forward * (Size * 0.82f);

        /// <summary>Só para capturas antes/depois e diagnóstico: false = comportamento antigo (corpo inteiro, sem pernas).</summary>
        public static bool ProceduralLegsEnabled = true;

        public static KharDunLavaWolfAnimator Attach(Transform visual)
        {
            if (visual == null) return null;
            var existing = visual.GetComponentInParent<KharDunLavaWolfAnimator>();
            if (existing != null) return existing;

            var wrapper = new GameObject("Wolf_" + visual.name);
            wrapper.transform.SetParent(visual.parent, false);
            wrapper.transform.SetPositionAndRotation(visual.position, Quaternion.Euler(0f, visual.eulerAngles.y, 0f));
            visual.SetParent(wrapper.transform, true);

            var anim = wrapper.AddComponent<KharDunLavaWolfAnimator>();
            anim.Body = visual;
            anim._baseLocalPos = visual.localPosition;
            anim._baseLocalRot = visual.localRotation;
            anim._baseLocalScale = visual.localScale;
            anim._lastPos = wrapper.transform.position;
            anim._phase = Mathf.Abs(Unity67IdCompat.LegacyInstanceId(visual) % 89) * 0.197f;

            // Desliga Animator sem controller para não brigar com o movimento procedural
            var stray = visual.GetComponentInChildren<Animator>(true);
            if (stray != null && stray.runtimeAnimatorController == null)
                stray.enabled = false;

            // Garante que nenhuma parte da malha fique presa em static batching
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = false;

            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(wrapper.transform, out Bounds b))
            {
                anim.Size = Mathf.Max(0.6f, b.size.y);
                var col = wrapper.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                float radius = Mathf.Max(0.4f, Mathf.Min(b.extents.x, b.extents.z));
                col.radius = radius;
                col.height = Mathf.Max(radius * 2f, b.size.y);
                col.center = wrapper.transform.InverseTransformPoint(b.center);
            }

            // Luz sutil de brasa na boca que intensifica ao carregar o cuspe/rajada de fogo
            var lightGo = new GameObject("WolfMouthFireGlow");
            lightGo.transform.SetParent(wrapper.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, anim.Size * 0.62f, anim.Size * 0.75f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.42f, 0.08f);
            l.range = 4.5f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            anim._mouthGlowLight = l;

            // Mayke pt499u: "ele nem mexe as pata, ele desliza no chão" — o FBX não tem esqueleto:
            // cria pernas procedurais (ossos + pesos em tempo de execução) e pisadas com o pé travado no chão.
            if (ProceduralLegsEnabled)
                anim._rig = ProceduralQuadrupedRig.TryBuild(wrapper.transform, visual, "Models/KharDun/" + KharDunLavaWolfRules.WolfAssetId);

            return anim;
        }

        public void PlayFireSpit(bool isSpecialBarrage = false)
        {
            if (_deathT >= 0f) return;
            _spitT = 0f;
            _mouthGlowTimer = isSpecialBarrage ? 1.05f : 0.65f;
            ClearActiveMuzzleCharge();
            if (Application.isPlaying)
            {
                _activeMuzzleCharge = LavaWolfFireSpitProjectile.SpawnMuzzleCharge(
                    transform,
                    () => this != null ? MuzzleWorldPosition : Vector3.zero,
                    KharDunLavaWolfRules.FireSpitWindupSeconds,
                    isSpecialBarrage);
            }
        }

        public void PlayHit()
        {
            if (_deathT < 0f) _hitT = 0f;
        }

        public void PlayDeath()
        {
            _deathT = 0f;
            _spitT = -1f;
            _hitT = -1f;
            _mouthGlowTimer = 0f;
            ClearActiveMuzzleCharge();
            if (_mouthGlowLight != null) _mouthGlowLight.intensity = 0f;
        }

        public void ResetAlive()
        {
            _spitT = _hitT = _deathT = -1f;
            _clipNow = null;
            _speed = 0f;
            _velocity = Vector3.zero;
            _mouthGlowTimer = 0f;
            ClearActiveMuzzleCharge();
            _lastPos = transform.position;
            if (_mouthGlowLight != null) _mouthGlowLight.intensity = 0f;
            ApplyPose(new LavaWolfGaitPose { ScalePulse = 1f });
            if (_rig != null) _rig.Tick(0f, Vector3.zero, true); // replanta os pés no próximo quadro
        }

        private void ClearActiveMuzzleCharge()
        {
            if (_activeMuzzleCharge != null)
            {
                if (Application.isPlaying) Destroy(_activeMuzzleCharge.gameObject);
                else DestroyImmediate(_activeMuzzleCharge.gameObject);
                _activeMuzzleCharge = null;
            }
        }

        private void OnDestroy()
        {
            ClearActiveMuzzleCharge();
        }

        public LavaWolfGaitPose Step(float dt)
        {
            if (dt <= 0f || Frozen) return default;
            Vector3 p = transform.position;
            Vector3 d = p - _lastPos;
            d.y = 0f;
            _lastPos = p;
            float instSpeed = d.magnitude / dt;
            _speed = Mathf.Lerp(_speed, instSpeed, Mathf.Clamp01(dt * 12f));
            _velocity = d / dt;

            _clock += dt;
            if (_spitT >= 0f)
            {
                _spitT += dt;
                if (_spitT > KharDunLavaWolfRules.FireSpitTotalSeconds) _spitT = -1f;
            }
            if (_hitT >= 0f)
            {
                _hitT += dt;
                if (_hitT > KharDunLavaWolfRules.HitReactSeconds) _hitT = -1f;
            }
            if (_deathT >= 0f)
                _deathT += dt;

            if (_mouthGlowLight != null)
            {
                if (_mouthGlowTimer > 0f && _deathT < 0f)
                {
                    _mouthGlowTimer = Mathf.Max(0f, _mouthGlowTimer - dt);
                    float pulse = 0.72f + 0.28f * Mathf.Sin(_clock * 30f);
                    _mouthGlowLight.intensity = 7.5f * pulse;
                }
                else if (CombatAlert && _deathT < 0f)
                {
                    float ember = 1.15f + 0.35f * Mathf.Sin(_clock * 6.5f + _phase);
                    _mouthGlowLight.intensity = Mathf.MoveTowards(_mouthGlowLight.intensity, ember, dt * 12f);
                }
                else
                {
                    _mouthGlowLight.intensity = Mathf.MoveTowards(_mouthGlowLight.intensity, 0f, dt * 18f);
                }
            }

            bool legs = _rig != null && _rig.Active;
            // Com pernas de verdade a locomoção vem das pisadas: o corpo só respira/reage e sobe/desce com os passos
            // (o "galope" de corpo inteiro sem pernas era o que parecia deslizar).
            var pose = KharDunLavaWolfRules.EvaluatePose(_clock + _phase, legs ? 0f : _speed, _spitT, _hitT, _deathT, Size, CombatAlert);
            if (legs && _deathT < 0f)
            {
                float move = Mathf.Clamp01(_speed / KharDunLavaWolfRules.MoveSpeedMetersPerSecond);
                pose.BobY += _rig.GaitBob * 0.035f * Size * (0.4f + 0.6f * move);
                pose.PitchDeg += KharDunLavaWolfRules.LocomotionLeanDeg(LocalForwardSpeed(), KharDunLavaWolfRules.MoveSpeedMetersPerSecond);
            }
            ApplyPose(pose);
            DriveSkeletalClips(dt);
            if (_rig != null) _rig.Tick(dt, _velocity, _deathT >= 0f);
            return pose;
        }

        private Animation _clips;
        private string _clipNow;

        /// <summary>
        /// Rig do Blender (round 3): Idle/Walk/Run animam coluna, cabeça, cauda e mandíbula; as pernas vêm do IK do
        /// ProceduralQuadrupedRig por cima (pés travados). Cadência do clip acompanha a velocidade real.
        /// Walk/Run foram autorados a 1,0 e 2,6 alturas do corpo por segundo.
        /// </summary>
        private void DriveSkeletalClips(float dt)
        {
            if (_rig == null || !_rig.IsSkeletal) return;
            if (_clips == null) _clips = Body != null ? Body.GetComponentInChildren<Animation>(true) : null;
            if (_clips == null) return;
            if (!_authoredTried) TryAddAuthoredIdle();
            string want; float spd = 1f;
            float walkRef = 1.0f * Size, runRef = 2.6f * Size;
            bool playingDeath = false;
            AnimationState st = null;
            if (_deathT >= 0f)
            {
                st = FindClipState("Death");
                if (st != null)
                {
                    want = "Death";
                    playingDeath = true;
                }
                else
                {
                    want = "Idle";
                }
            }
            else if (_speed < 0.15f) want = "Idle";
            else if (_speed < Mathf.Sqrt(walkRef * runRef)) { want = "Walk"; spd = Mathf.Clamp(_speed / walkRef, 0.5f, 1.9f); }
            else { want = "Run"; spd = Mathf.Clamp(_speed / runRef, 0.6f, 1.8f); }

            if (st == null) st = FindClipState(want);
            // Parado: o idle autorado no Blender (respiração, peso, cabeça, cauda; pés travados) substitui o "Idle" do rig.
            if (!playingDeath && want == "Idle" && _clips[AuthoredIdleClipName] != null) st = _clips[AuthoredIdleClipName];
            if (st == null) return;
            st.wrapMode = playingDeath ? WrapMode.ClampForever : WrapMode.Loop;
            st.speed = playingDeath ? 1f : (_deathT >= 0f ? 0f : spd);
            if (_clipNow != st.name)
            {
                if (playingDeath) st.time = 0f;
                _clips.CrossFade(st.name, 0.25f);
                _clipNow = st.name;
            }
            if (!Application.isPlaying)
            {
                // fora do Play (capturas/testes de editor) o Animation não avança sozinho: avança e amostra o clip aqui
                foreach (AnimationState s in _clips) { bool on = s == st; s.enabled = on; s.weight = on ? 1f : 0f; }
                st.time += dt * st.speed;
                if (playingDeath && st.length > 0f && st.time > st.length) st.time = st.length;
                _clips.Sample();
            }
        }

        private AnimationState FindClipState(string targetName)
        {
            if (_clips == null || string.IsNullOrEmpty(targetName)) return null;
            foreach (AnimationState s in _clips)
            {
                if (s == null || string.IsNullOrEmpty(s.name)) continue;
                if (s.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
                string n = s.name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0) n = n.Substring(bar + 1).Trim();
                if (string.Equals(n, targetName, System.StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        /// <summary>Clip Legacy autorado (Resources/Animations/Monsters/Idle_Authored_monster_besta_crosta), importado pelo
        /// MonsterModelImportPostprocessor com as curvas remapeadas para o esqueleto do modelo.</summary>
        public const string AuthoredIdleClipName = "Idle_Authored";
        public bool HasAuthoredIdle => _clips != null && _clips[AuthoredIdleClipName] != null;
        private bool _authoredTried;

        private void TryAddAuthoredIdle()
        {
            _authoredTried = true;
            var clip = Resources.Load<AnimationClip>("Animations/Monsters/Idle_Authored_" + KharDunLavaWolfRules.WolfAssetId);
            if (clip == null || !clip.legacy || _clips[AuthoredIdleClipName] != null) return;
            _clips.AddClip(clip, AuthoredIdleClipName);
            _clips[AuthoredIdleClipName].wrapMode = WrapMode.Loop;
        }

        private float LocalForwardSpeed()
        {
            Vector3 f = transform.forward; f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? Vector3.Dot(_velocity, f.normalized) : 0f;
        }

        private void ApplyPose(LavaWolfGaitPose pose)
        {
            if (Body == null) return;
            Body.localPosition = _baseLocalPos + new Vector3(0f, pose.BobY + pose.SinkY, pose.ForwardOffset);
            Body.localRotation = Quaternion.Euler(pose.PitchDeg, pose.YawWobbleDeg, pose.RollDeg) * _baseLocalRot;
            float sc = pose.ScalePulse > 0.1f ? pose.ScalePulse : 1f;
            Body.localScale = new Vector3(_baseLocalScale.x * sc, _baseLocalScale.y * sc, _baseLocalScale.z * sc);
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) Step(Time.deltaTime);
        }
    }
}
