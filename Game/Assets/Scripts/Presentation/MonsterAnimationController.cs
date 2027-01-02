using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador de Animação 3D &amp; Visibilidade Blindada para Monstros (Idle, Walk, Attack, Skill, Hit, Death):
    /// - Reproduz os clipes Legacy exportados do Blender 3.3.21 com resolução robusta de nomes e CrossFade limpo
    ///   (sem a sequência conflitante CrossFade+Rewind+Play que quebrava a pose).
    /// - Blindagem total contra Frustum Culling ("criaturas sumindo"): força SkinnedMeshRenderer.updateWhenOffscreen = true,
    ///   expande localBounds e define AnimationCullingType.AlwaysAnimate.
    /// - Mantém cadáver visível durante a animação Death antes de dissolver suavemente.
    /// </summary>
    public sealed class MonsterAnimationController : MonoBehaviour
    {
        private Animation _anim;
        private readonly Dictionary<string, string> _resolvedClipNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Transform _lockedVisualChild;
        private Vector3 _initialVisualLocalPos;
        private Vector3 _initialScale = Vector3.one;

        private string _currentState = "Idle";
        private float _oneShotLockTimer;
        private bool _isDead;
        private float _deathElapsed;
        private bool _deathFinished;
        private float _deathClipLength;

        private ProceduralQuadrupedRig _legRig;
        private Vector3 _lastRootPos; private bool _hasLastRoot; private Vector3 _rootVel;
        public ProceduralQuadrupedRig LegRig => _legRig;
        /// <summary>Pernas por IK + trava de pé (round 5): a passada sai do IK (stride warping), o clip só no tempo natural.</summary>
        public bool LegIkActive => _legRig != null && _legRig.Active;
        public string CurrentClipState => _currentState;
        public bool IsDead => _isDead;
        public float DeathElapsedSeconds => _deathElapsed;
        public bool HasLegacyAnimation => _anim != null && _anim.GetClipCount() > 0;
        public int LoadedClipCount => _anim != null ? _anim.GetClipCount() : 0;

        /// <summary>Pasta (Resources) dos idles Legacy autorados no Blender por modelo: Idle_Authored_&lt;modelo&gt;.fbx.</summary>
        public const string AuthoredIdleResourceFolder = "Animations/Monsters/";
        public const string AuthoredIdleClipName = "Idle_Authored";
        private bool _hasAuthoredIdle;
        public bool HasAuthoredIdle => _hasAuthoredIdle;
        public string ModelId { get; private set; }

        private float _cachedNativeBoundsHeight = -1f;
        public float CachedNativeBoundsHeight => _cachedNativeBoundsHeight;

        /// <param name="modelId">nome do FBX do modelo (ex.: monster_mecha_bee); sem ele, tenta o nome do objeto.</param>
        public void Initialize(string modelId)
        {
            ModelId = modelId;
            Initialize();
        }

        public void Initialize()
        {
            _initialScale = transform.localScale;
            if (_anim == null)
                _anim = GetComponent<Animation>() ?? GetComponentInChildren<Animation>(true);

            // Cache do filho visual para impedir que root motion de clipes Legacy desloque o mesh para longe da posição lógica!
            if (transform.childCount > 0)
            {
                _lockedVisualChild = transform.GetChild(0);
                _initialVisualLocalPos = _lockedVisualChild.localPosition;
            }

            if (_cachedNativeBoundsHeight <= 0f && HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(transform, out Bounds preBounds))
                _cachedNativeBoundsHeight = Mathf.Max(0.3f, preBounds.size.y);

            EnforceAlwaysVisible(gameObject);

            // Round 5: rigs do pack 2 com cadeias de perna catalogadas → pés travados por IK (o Walk quase não anda)
            if (_legRig == null)
            {
                var spec = MonsterLegRigCatalog.Find(transform);
                if (spec != null) _legRig = ProceduralQuadrupedRig.TryBuildFromSpec(transform, transform, spec);
            }

            if (_anim != null)
            {
                _anim.playAutomatically = false;
                _anim.cullingType = AnimationCullingType.AlwaysAnimate;
                IndexAvailableClips();
                TryAddAuthoredIdle();
                ConfigureWrapMode("Idle", WrapMode.Loop);
                ConfigureWrapMode("Walk", WrapMode.Loop);
                ConfigureWrapMode("Attack", WrapMode.Once);
                ConfigureWrapMode("Skill", WrapMode.Once);
                ConfigureWrapMode("Hit", WrapMode.Once);
                ConfigureWrapMode("Death", WrapMode.ClampForever);
                CacheDeathClipLength();
                PlayLoop("Idle", instant: true);
            }
        }

        private void CacheDeathClipLength()
        {
            _deathClipLength = 0f;
            if (_anim == null) return;
            string deathClip = ResolveClipName("Death");
            AnimationState deathState = !string.IsNullOrEmpty(deathClip) ? _anim[deathClip] : null;
            if (deathState != null && !float.IsNaN(deathState.length) && !float.IsInfinity(deathState.length) && deathState.length > 0.05f)
                _deathClipLength = deathState.length;
        }

        /// <summary>
        /// Blindagem anti-culling: resolve definitivamente o bug de monstros sumindo quando ossos saem da bind-pose!
        /// </summary>
        public static void EnforceAlwaysVisible(GameObject root)
        {
            if (root == null) return;
            bool forceVisible = CombatLogicSettings.Active == null || CombatLogicSettings.Active.ForceMonstersAlwaysVisible;
            if (!forceVisible) return;

            var animCtrl = root.GetComponent<MonsterAnimationController>() ?? root.GetComponentInParent<MonsterAnimationController>();
            if (animCtrl != null && animCtrl._cachedNativeBoundsHeight <= 0f
                && HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(animCtrl.transform, out Bounds preBounds))
            {
                animCtrl._cachedNativeBoundsHeight = Mathf.Max(0.3f, preBounds.size.y);
            }

            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null) continue;
                smrs[i].updateWhenOffscreen = true;
                smrs[i].localBounds = new Bounds(new Vector3(0f, 1.25f, 0f), new Vector3(4.8f, 4.8f, 4.8f));
            }

            var anims = root.GetComponentsInChildren<Animation>(true);
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] != null)
                    anims[i].cullingType = AnimationCullingType.AlwaysAnimate;
            }

            var animators = root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                    animators[i].cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        private void IndexAvailableClips()
        {
            _resolvedClipNames.Clear();
            if (_anim == null) return;

            string firstClip = null;
            string firstClipShort = null;
            foreach (AnimationState st in _anim)
            {
                if (st == null || string.IsNullOrEmpty(st.name)) continue;

                string raw = st.name;
                _resolvedClipNames[raw] = raw;

                int bar = raw.LastIndexOf('|');
                string shortName = bar >= 0 ? raw.Substring(bar + 1) : raw;
                if (shortName.EndsWith(".001", StringComparison.Ordinal))
                    shortName = shortName.Substring(0, shortName.Length - 4);
                shortName = shortName.Trim();

                if (firstClip == null)
                {
                    firstClip = raw;
                    firstClipShort = shortName;
                }

                if (!string.IsNullOrEmpty(shortName) && !_resolvedClipNames.ContainsKey(shortName))
                    _resolvedClipNames[shortName] = raw;
            }

            if (!string.IsNullOrEmpty(firstClip)
                && !_resolvedClipNames.ContainsKey("Idle")
                && !IsActionOrTerminalClipName(firstClipShort))
            {
                _resolvedClipNames["Idle"] = firstClip;
            }
        }

        private static bool IsActionOrTerminalClipName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            if (name.IndexOf("attack", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("hurt", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("death", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            // Tokeniza por nao-letras e transicoes camelCase para rejeitar HitReact/Die_01 sem bloquear White/Chitin/Soldier.
            int start = -1;
            for (int i = 0; i <= name.Length; i++)
            {
                bool isLetter = i < name.Length && char.IsLetter(name[i]);
                bool splitCamel = isLetter && start >= 0
                    && char.IsUpper(name[i])
                    && (char.IsLower(name[i - 1])
                        || (i + 1 < name.Length && char.IsLower(name[i + 1])));
                if ((!isLetter || splitCamel) && start >= 0)
                {
                    string token = name.Substring(start, i - start);
                    if (string.Equals(token, "hit", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(token, "die", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(token, "dying", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(token, "hitreact", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(token, "gethit", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(token, "takehit", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                    start = isLetter ? i : -1;
                }
                else if (isLetter && start < 0)
                {
                    start = i;
                }
            }
            return false;
        }

        /// <summary>
        /// Idle Legacy autorado no Blender (respiração e peso por espécie, pés presos na pose de base do Idle original):
        /// Resources/Animations/Monsters/Idle_Authored_&lt;modelo&gt;. Se existir, "Idle" passa a tocar ele; o Idle original continua no componente.
        /// </summary>
        private void TryAddAuthoredIdle()
        {
            _hasAuthoredIdle = false;
            string id = ModelId;
            if (string.IsNullOrEmpty(id)) id = _anim.gameObject.name.Replace("(Clone)", "").Trim();
            if (string.IsNullOrEmpty(id)) return;
            int slash = id.LastIndexOf('/');
            if (slash >= 0) id = id.Substring(slash + 1);
            ModelId = id;
            var clip = Resources.Load<AnimationClip>(AuthoredIdleResourceFolder + "Idle_Authored_" + id);
            if (clip == null || !clip.legacy || !(clip.length > 0.05f)) return;
            if (_anim[AuthoredIdleClipName] == null) _anim.AddClip(clip, AuthoredIdleClipName);
            _anim[AuthoredIdleClipName].wrapMode = WrapMode.Loop;
            _resolvedClipNames[AuthoredIdleClipName] = AuthoredIdleClipName;
            _hasAuthoredIdle = true;
        }

        private string ResolveClipName(string desired)
        {
            if (_anim == null || string.IsNullOrEmpty(desired)) return null;
            if (_hasAuthoredIdle && string.Equals(desired, "Idle", StringComparison.OrdinalIgnoreCase) && _anim[AuthoredIdleClipName] != null)
                return AuthoredIdleClipName;
            if (_anim[desired] != null) return desired;
            if (_resolvedClipNames.TryGetValue(desired, out string mapped) && _anim[mapped] != null)
                return mapped;

            if (string.Equals(desired, "Walk", StringComparison.OrdinalIgnoreCase) &&
                _resolvedClipNames.TryGetValue("Run", out string runMapped) && _anim[runMapped] != null)
                return runMapped;
            // voadores rigados no round 3 (serpe): o ciclo de deslocamento chama "Fly"
            if (string.Equals(desired, "Walk", StringComparison.OrdinalIgnoreCase) &&
                _resolvedClipNames.TryGetValue("Fly", out string flyMapped) && _anim[flyMapped] != null)
                return flyMapped;

            return null;
        }

        private void ConfigureWrapMode(string clipName, WrapMode mode)
        {
            string resolved = ResolveClipName(clipName);
            if (_anim == null || string.IsNullOrEmpty(resolved)) return;
            var state = _anim[resolved];
            if (state != null) state.wrapMode = mode;
        }

        public void SetMoving(bool isMoving)
        {
            if (_isDead || _oneShotLockTimer > 0f) return;
            string desired = isMoving ? "Walk" : "Idle";
            if (!string.Equals(_currentState, desired, StringComparison.OrdinalIgnoreCase))
                PlayLoop(desired);
            if (!isMoving) SetLoopSpeed(1f);
        }

        /// <summary>Velocidade (m/s) em que o Walk não patina a 1,0x. ≤0 = estimada pela altura do bicho e duração do clip.</summary>
        public float NativeWalkSpeed { get; set; } = -1f;
        /// <summary>true = NativeWalkSpeed veio da medida do clip (não da estimativa).</summary>
        public bool NativeWalkMeasured { get; private set; }
        public LocalMoveDirection LastLocalMoveDirection { get; private set; }
        public float CurrentLoopSpeed { get; private set; } = 1f;

        /// <summary>
        /// Walk com passada casada à velocidade real e TOCADO AO CONTRÁRIO ao andar de ré (o FBX só tem Walk):
        /// nada de Walk a 1,0x em qualquer velocidade nem andar para frente enquanto recua.
        /// </summary>
        public void SetLocomotion(Vector3 worldVelocity, Vector3 facingForward)
        {
            if (_isDead || _oneShotLockTimer > 0f) return;
            facingForward.y = 0f;
            var dir = LocomotionGaitRules.Classify(worldVelocity.x, worldVelocity.z, facingForward.x, facingForward.z, LastLocalMoveDirection);
            LastLocalMoveDirection = dir;
            if (dir == LocalMoveDirection.Idle) { SetMoving(false); return; }
            if (!string.Equals(_currentState, "Walk", StringComparison.OrdinalIgnoreCase)) PlayLoop("Walk");
            float speed = new Vector2(worldVelocity.x, worldVelocity.z).magnitude;
            float native = NativeWalkSpeed > 0f ? NativeWalkSpeed : EstimateNativeWalkSpeed();
            // stride warping: com IK nas pernas a passada escala no planner; o clip (tronco/braços) fica no tempo natural
            // (sapo: o deslocamento sai dos saltos plantados do ProceduralRiglessGait; o Walk é o pulo no lugar)
            var hop = GetComponent<ProceduralRiglessGait>();
            bool hopFeet = hop != null && hop.KeepFeetPlanted;
            float pb = LegIkActive || hopFeet ? 1f : LocomotionGaitRules.StrideMatchedPlayback(speed, native);
            SetLoopSpeed(dir == LocalMoveDirection.Backward ? -pb : pb);
        }

        /// <summary>Heurística sem medida: uma passada (ciclo do Walk) ≈ 0,8 × altura do bicho.</summary>
        public float EstimateNativeWalkSpeed()
        {
            string resolved = ResolveClipName("Walk");
            var st = (_anim != null && !string.IsNullOrEmpty(resolved)) ? _anim[resolved] : null;
            float len = st != null && st.clip != null ? Mathf.Max(0.2f, st.clip.length) : 1f;
            float h = 1.6f;
            if (_cachedNativeBoundsHeight > 0f)
                h = _cachedNativeBoundsHeight;
            else if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(transform, out Bounds b))
                h = Mathf.Max(0.3f, b.size.y);
            // passada medida do clip (MonsterStrideTable); a heurística 0,8 × altura por ciclo só se não foi medido
            if (st != null && MonsterStrideTable.TryGetNativeSpeed(st.clip, transform, h, out float measured)) { NativeWalkSpeed = measured; NativeWalkMeasured = true; return measured; }
            NativeWalkSpeed = 0.8f * h / len;
            return NativeWalkSpeed;
        }

        private void SetLoopSpeed(float speed)
        {
            CurrentLoopSpeed = speed;
            if (_anim == null) return;
            string resolved = ResolveClipName(_currentState);
            var st = !string.IsNullOrEmpty(resolved) ? _anim[resolved] : null;
            if (st != null) st.speed = speed;
        }

        public void TriggerAction(string clipName, float lockDuration = 0.68f)
        {
            TriggerAction(clipName, lockDuration, preserveSpeed: false);
        }

        public void TriggerAction(string clipName, float lockDuration, bool preserveSpeed)
        {
            if (_isDead)
                return;

            if (string.Equals(clipName, "Death", StringComparison.OrdinalIgnoreCase))
            {
                _isDead = true;
                _deathElapsed = 0f;
                _deathFinished = false;
                _oneShotLockTimer = 999f;
                CacheDeathClipLength();
                PlayClipInternal("Death", 0.14f, isDeath: true, preserveSpeed: false);
                return;
            }

            bool isHit = string.Equals(clipName, "Hit", StringComparison.OrdinalIgnoreCase);

            // Evita interromper um Attack/Skill já em curso apenas por um pequeno Hit react
            if (isHit && _oneShotLockTimer > 0.18f)
                return;

            string resolved = ResolveClipName(clipName);
            AnimationState st = (resolved != null && _anim != null) ? _anim[resolved] : null;
            float maxClipCap = isHit ? 1.0f : 3.5f;
            float clipLen = lockDuration;
            bool stretched = false;
            bool useFullClipLength = false;
            if (st != null)
            {
                bool validOverride = preserveSpeed
                    && !float.IsNaN(st.speed)
                    && !float.IsInfinity(st.speed)
                    && st.speed > 0.01f;
                float effectiveSpeed = validOverride ? st.speed : 1f;
                float rawLen = (!float.IsNaN(st.length) && !float.IsInfinity(st.length)) ? st.length : 0f;
                stretched = validOverride && Mathf.Abs(effectiveSpeed - 1f) > 0.01f;
                useFullClipLength = !preserveSpeed && rawLen > 0.05f;
                if (rawLen > 0.05f)
                {
                    float effectiveLen = rawLen / effectiveSpeed;
                    clipLen = Mathf.Clamp(effectiveLen, isHit ? 0.28f : 0.35f, maxClipCap);
                }
            }

            float targetLock = useFullClipLength
                ? clipLen
                : (stretched ? Mathf.Max(lockDuration, clipLen) : Mathf.Min(lockDuration, clipLen));
            _oneShotLockTimer = Mathf.Max(0.28f, Mathf.Min(targetLock, maxClipCap));
            PlayClipInternal(clipName, 0.10f, isDeath: false, preserveSpeed: preserveSpeed);
        }

        private void PlayLoop(string clipName, bool instant = false)
        {
            _currentState = clipName;
            if (_anim == null) return;

            string resolved = ResolveClipName(clipName) ?? ResolveClipName("Idle");
            if (string.IsNullOrEmpty(resolved)) return;

            var st = _anim[resolved];
            if (st != null)
            {
                if (float.IsNaN(st.speed) || float.IsInfinity(st.speed) || st.speed <= 0.01f)
                    st.speed = 1f;
                st.wrapMode = WrapMode.Loop;
            }
            if (instant)
                _anim.Play(resolved, PlayMode.StopAll);
            else
                _anim.CrossFade(resolved, 0.16f, PlayMode.StopAll);
        }

        private void PlayClipInternal(string clipName, float fadeSec, bool isDeath, bool preserveSpeed = false)
        {
            _currentState = clipName;
            if (_anim == null) return;

            string directResolved = ResolveClipName(clipName);
            string resolved = directResolved
                ?? (isDeath ? ResolveClipName("Hit") : ResolveClipName("Attack"))
                ?? ResolveClipName("Idle");
            if (string.IsNullOrEmpty(resolved)) return;
            bool usedFallback = directResolved == null;

            var st = _anim[resolved];
            if (st != null)
            {
                // Reseta speed para 1f em fallbacks ou quando o chamador nao sobrescreve a velocidade
                // (evita tocar Death/Hit/Attack de tras para frente apos Walk reverso).
                if (!preserveSpeed || usedFallback || float.IsNaN(st.speed) || float.IsInfinity(st.speed) || st.speed <= 0.01f)
                    st.speed = 1f;
                st.wrapMode = isDeath ? WrapMode.ClampForever : WrapMode.Once;
                st.time = 0f;
            }
            // CrossFade limpo sem Rewind+Play conflitante que causava snapping/pose colapsada!
            _anim.CrossFade(resolved, fadeSec, PlayMode.StopAll);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_isDead)
            {
                _deathElapsed += dt;
                float defaultHold = CombatLogicSettings.Active != null ? CombatLogicSettings.Active.DeathAnimationHoldSeconds : 1.25f;
                float hold = Mathf.Clamp(Mathf.Max(defaultHold, _deathClipLength), 0.4f, 3.5f);
                if (!_deathFinished && _deathElapsed > hold)
                {
                    float fadeT = Mathf.Clamp01((_deathElapsed - hold) / 0.45f);
                    float s = Mathf.Lerp(1f, 0.02f, fadeT);
                    transform.localScale = _initialScale * s;
                    if (fadeT >= 1f)
                    {
                        _deathFinished = true;
                        gameObject.SetActive(false);
                    }
                }
                return;
            }

            if (_oneShotLockTimer > 0f)
            {
                _oneShotLockTimer -= dt;
                if (_oneShotLockTimer <= 0f)
                {
                    _oneShotLockTimer = 0f;
                    PlayLoop("Idle");
                }
            }
            else if (_anim != null && !_anim.isPlaying)
            {
                // Segurança: nunca deixar a criatura congelada sem clipe ativo
                PlayLoop(_currentState == "Walk" ? "Walk" : "Idle", instant: false);
            }
        }

        private void LateUpdate()
        {
            if (_lockedVisualChild != null && !_isDead)
            {
                // Impede que root-motion embutido em algum clipe Legacy arraste o mesh para fora do pivô/piso
                _lockedVisualChild.localPosition = _initialVisualLocalPos;
            }
            TickLegs(Time.deltaTime);
        }

        /// <summary>IK das pernas depois da pose do clip (LateUpdate). Público para captura em editor.</summary>
        public void TickLegs(float dt)
        {
            if (_legRig == null || dt <= 0f) return;
            Vector3 p = transform.position;
            if (_hasLastRoot) _rootVel = Vector3.Lerp(_rootVel, (p - _lastRootPos) / dt, Mathf.Clamp01(dt * 15f));
            _lastRootPos = p; _hasLastRoot = true;
            _legRig.Tick(dt, _rootVel, _isDead);
        }
    }
}
