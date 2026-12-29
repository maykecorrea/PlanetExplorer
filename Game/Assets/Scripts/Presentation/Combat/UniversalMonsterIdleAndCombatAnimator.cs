using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Controlador universal de animacao Idle + Combate para monstros de Fases 3-10 e SquadBattle:
    /// - Path 1 (Legacy Animation): anexa MonsterAnimationController e chama Initialize(modelId)
    ///   para reproduzir Idle_Authored_&lt;id&gt;, Walk/Run/Fly, Attack, Skill, Hit e Death.
    /// - Path 2 (Generic Animator + clipes embutidos): monta PlayableGraph manual com AnimationMixerPlayable
    ///   para os 7 slots (Idle, Walk, Attack, Skill, Skill2, Hit, Death) e aplica fallback procedural sutil
    ///   somente nos slots ausentes.
    /// - Path 3 (malha estatica/fallback sem rig): anexa MonsterProceduralCombatStance com AmbientIdleEnabled = true
    ///   e feedback procedural sutil de ataque/skill/hit/morte.
    /// </summary>
    public sealed class UniversalMonsterIdleAndCombatAnimator : MonoBehaviour
    {
        private enum AnimPath
        {
            None = 0,
            Legacy = 1,
            GenericPlayable = 2,
            ProceduralFallback = 3
        }

        private static readonly Dictionary<string, AnimationClip[]> ClipCache =
            new Dictionary<string, AnimationClip[]>(StringComparer.OrdinalIgnoreCase);

        private AnimPath _path = AnimPath.None;
        private string _modelId = string.Empty;
        private string _modelResourcePath = string.Empty;
        private float _visualHeight = 2f;

        private MonsterAnimationController _legacy;
        private Animation _legacyAnim;
        private MonsterProceduralCombatStance _stance;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[KharDunCustomMonsterClipRules.ClipCount];
        private readonly bool[] _hasClip = new bool[KharDunCustomMonsterClipRules.ClipCount];
        private readonly float[] _clipDurations = new float[KharDunCustomMonsterClipRules.ClipCount];
        private readonly float[] _weights = new float[KharDunCustomMonsterClipRules.ClipCount];

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;
        private Vector3 _appliedPosOffset;
        private Quaternion _appliedRotOffset = Quaternion.identity;
        private bool _hasAppliedProcedural;

        private float _phase;
        private float _clock;
        private float _idleLoopClock;
        private float _walkLoopClock;
        private bool _isMoving;
        private float _moveSpeed;
        private bool _combatAlert;
        private bool _isDead;
        private bool _hasSquadEntityParent;

        private float _attackT = -1f;
        private float _attackDur = KharDunCustomMonsterClipRules.DefaultAttackDuration;
        private float _skillT = -1f;
        private float _skillDur = KharDunCustomMonsterClipRules.DefaultSkillDuration;
        private float _skillBaseDur = KharDunCustomMonsterClipRules.DefaultSkillDuration;
        private float _skill2T = -1f;
        private float _skill2Dur = KharDunCustomMonsterClipRules.DefaultSkillDuration;
        private float _skill2BaseDur = KharDunCustomMonsterClipRules.DefaultSkillDuration;
        private float _hitT = -1f;
        private float _hitDur = KharDunCustomMonsterClipRules.DefaultHitDuration;
        private float _deathT = -1f;

        public bool HasActiveAnimator =>
            _path == AnimPath.Legacy
                ? (_legacy != null && _legacy.HasLegacyAnimation)
                : (_path == AnimPath.GenericPlayable && _graph.IsValid());

        public bool IsDead => _isDead;
        public bool UseUnscaledTime { get; set; }
        /// <summary>Quando true, suprime a inclinacao procedural de morte (78 deg) para evitar somar com um driver pai (ex.: SquadEntityView).</summary>
        public bool SuppressProceduralDeathTip { get; set; }

        public static void ClearClipCache() => ClipCache.Clear();

        public static UniversalMonsterIdleAndCombatAnimator Attach(
            GameObject visualInst, string modelResourcePath, float visualHeightMeters)
        {
            if (visualInst == null) return null;

            var existing = visualInst.GetComponent<UniversalMonsterIdleAndCombatAnimator>();
            if (existing != null) return existing;

            var comp = visualInst.AddComponent<UniversalMonsterIdleAndCombatAnimator>();
            comp.Setup(visualInst, modelResourcePath, visualHeightMeters);
            return comp;
        }

        private void Setup(GameObject visualInst, string modelResourcePath, float visualHeightMeters)
        {
            _modelResourcePath = modelResourcePath ?? string.Empty;
            _modelId = ExtractModelId(_modelResourcePath, visualInst.name);
            _visualHeight = Mathf.Max(0.4f, visualHeightMeters);
            _hasSquadEntityParent = visualInst.GetComponentInParent<SquadBattle.SquadEntityView>(true) != null;

            _baseLocalPos = transform.localPosition;
            _baseLocalRot = transform.localRotation;
            _baseLocalScale = transform.localScale;
            _phase = ComputePhaseOffset(visualInst);
            _idleLoopClock = _phase;
            _walkLoopClock = _phase * 0.65f;

            // Blindagem contra culling e flag static em toda a hierarquia visual
            var transforms = visualInst.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null)
                    transforms[i].gameObject.isStatic = false;
            }
            var smrs = visualInst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null) continue;
                smrs[i].updateWhenOffscreen = true;
                float b = Mathf.Max(4.8f, _visualHeight * 2.4f);
                smrs[i].localBounds = new Bounds(new Vector3(0f, _visualHeight * 0.5f, 0f), new Vector3(b, b, b));
            }

            InitDefaultDurations();

            // Path 1: Legacy Animation component -> MonsterAnimationController + Idle_Authored_<modelId>
            var legacyAnim = visualInst.GetComponent<Animation>() ?? visualInst.GetComponentInChildren<Animation>(true);
            if (legacyAnim != null)
            {
                _legacyAnim = legacyAnim;
                _legacy = visualInst.GetComponent<MonsterAnimationController>() ?? visualInst.AddComponent<MonsterAnimationController>();
                _legacy.Initialize(_modelId);
                SyncLegacyClipDurations();
                _path = AnimPath.Legacy;
                return;
            }

            // Path 2: Generic Animator + embedded FBX clips via manual PlayableGraph
            var animator = visualInst.GetComponentInChildren<Animator>(true);
            if (animator != null && !string.IsNullOrEmpty(_modelResourcePath) && TryBuildPlayableGraph(animator, _modelResourcePath))
            {
                _path = AnimPath.GenericPlayable;
                return;
            }

            // Path 3: Rigless / fallback mesh -> MonsterProceduralCombatStance com AmbientIdleEnabled
            if (animator != null && animator.runtimeAnimatorController == null)
                animator.enabled = false;

            _stance = MonsterProceduralCombatStance.Attach(visualInst.transform, _visualHeight);
            if (_stance != null)
                _stance.AmbientIdleEnabled = true;

            _path = AnimPath.ProceduralFallback;
        }

        private void InitDefaultDurations()
        {
            for (int i = 0; i < _clipDurations.Length; i++)
            {
                var slot = (CustomMonsterClip)i;
                if (slot == CustomMonsterClip.Death) _clipDurations[i] = KharDunCustomMonsterClipRules.DefaultDeathDuration;
                else if (slot == CustomMonsterClip.Hit) _clipDurations[i] = KharDunCustomMonsterClipRules.DefaultHitDuration;
                else if (slot == CustomMonsterClip.Skill || slot == CustomMonsterClip.Skill2)
                    _clipDurations[i] = KharDunCustomMonsterClipRules.DefaultSkillDuration;
                else _clipDurations[i] = KharDunCustomMonsterClipRules.DefaultAttackDuration;
            }
            _skillBaseDur = KharDunCustomMonsterClipRules.DefaultSkillDuration;
            _skill2BaseDur = KharDunCustomMonsterClipRules.DefaultSkillDuration;
        }

        private void SyncLegacyClipDurations()
        {
            if (_legacyAnim == null)
                return;

            string attackState = FindLegacyClipStateName(_legacyAnim, "Attack");
            AnimationState attackSt = !string.IsNullOrEmpty(attackState) ? _legacyAnim[attackState] : null;
            if (attackSt != null && !float.IsNaN(attackSt.length) && !float.IsInfinity(attackSt.length) && attackSt.length > 0.05f)
            {
                float len = attackSt.length;
                _clipDurations[(int)CustomMonsterClip.Attack] = Mathf.Max(0.20f, len);
                _attackDur = Mathf.Clamp(len, 0.35f, 2.5f);
            }

            bool hasSkill = false;
            string skillState = FindLegacyClipStateName(_legacyAnim, "Skill");
            AnimationState skillSt = !string.IsNullOrEmpty(skillState) ? _legacyAnim[skillState] : null;
            if (skillSt != null && !float.IsNaN(skillSt.length) && !float.IsInfinity(skillSt.length) && skillSt.length > 0.05f)
            {
                float len = skillSt.length;
                _clipDurations[(int)CustomMonsterClip.Skill] = Mathf.Max(0.20f, len);
                _skillDur = Mathf.Clamp(len, 0.45f, 3.0f);
                _skillBaseDur = _skillDur;
                hasSkill = true;
            }

            string skill2State = FindLegacyClipStateName(_legacyAnim, "Skill2");
            AnimationState skill2St = !string.IsNullOrEmpty(skill2State) ? _legacyAnim[skill2State] : null;
            if (skill2St != null && !float.IsNaN(skill2St.length) && !float.IsInfinity(skill2St.length) && skill2St.length > 0.05f)
            {
                float len = skill2St.length;
                _clipDurations[(int)CustomMonsterClip.Skill2] = Mathf.Max(0.20f, len);
                _skill2Dur = Mathf.Clamp(len, 0.45f, 3.0f);
                _skill2BaseDur = _skill2Dur;
            }
            else if (hasSkill)
            {
                _skill2Dur = _skillDur;
                _skill2BaseDur = _skill2Dur;
            }

            string hitState = FindLegacyClipStateName(_legacyAnim, "Hit");
            AnimationState hitSt = !string.IsNullOrEmpty(hitState) ? _legacyAnim[hitState] : null;
            if (hitSt != null && !float.IsNaN(hitSt.length) && !float.IsInfinity(hitSt.length) && hitSt.length > 0.05f)
            {
                float len = hitSt.length;
                _clipDurations[(int)CustomMonsterClip.Hit] = Mathf.Max(0.20f, len);
                _hitDur = Mathf.Clamp(len, 0.22f, 1.0f);
            }

            string deathState = FindLegacyClipStateName(_legacyAnim, "Death");
            AnimationState deathSt = !string.IsNullOrEmpty(deathState) ? _legacyAnim[deathState] : null;
            if (deathSt != null && !float.IsNaN(deathSt.length) && !float.IsInfinity(deathSt.length) && deathSt.length > 0.05f)
            {
                _clipDurations[(int)CustomMonsterClip.Death] = Mathf.Max(0.20f, deathSt.length);
            }
        }

        private static AnimationClip[] LoadIndexedClips(string modelResourcePath)
        {
            if (string.IsNullOrEmpty(modelResourcePath)) return null;
            if (ClipCache.TryGetValue(modelResourcePath, out var cached)) return cached;

            var bySlot = new AnimationClip[KharDunCustomMonsterClipRules.ClipCount];
            try
            {
                var raw = Resources.LoadAll<AnimationClip>(modelResourcePath);
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        var c = raw[i];
                        if (c == null || c.legacy) continue;
                        if (KharDunCustomMonsterClipRules.TryParseClipName(c.name, out var slot))
                        {
                            if (bySlot[(int)slot] == null)
                                bySlot[(int)slot] = c;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UniversalMonsterIdleAndCombatAnimator] Falha ao carregar clipes de " + modelResourcePath + ": " + ex.Message);
            }

            ClipCache[modelResourcePath] = bySlot;
            return bySlot;
        }

        private bool TryBuildPlayableGraph(Animator animator, string modelResourcePath)
        {
            var clips = LoadIndexedClips(modelResourcePath);
            if (clips == null) return false;

            int validCount = 0;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) validCount++;

            if (validCount == 0) return false;

            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;

            _graph = PlayableGraph.Create("UniversalMonster_" + _modelId);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Monster", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, KharDunCustomMonsterClipRules.ClipCount);
            output.SetSourcePlayable(_mixer);

            int defaultSlot = clips[(int)CustomMonsterClip.Idle] != null
                ? (int)CustomMonsterClip.Idle
                : FindFirstValidClipSlot(clips);

            for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
            {
                var c = clips[i];
                if (c == null) continue;
                var p = AnimationClipPlayable.Create(_graph, c);
                p.SetApplyFootIK(false);
                p.SetTime(i == (int)CustomMonsterClip.Idle ? (_idleLoopClock % Mathf.Max(0.1f, c.length)) : 0.0);
                _graph.Connect(p, 0, _mixer, i);
                _mixer.SetInputWeight(i, i == defaultSlot ? 1f : 0f);
                _playables[i] = p;
                _hasClip[i] = true;
                _clipDurations[i] = Mathf.Max(0.20f, c.length);
            }

            _attackDur = _hasClip[(int)CustomMonsterClip.Attack]
                ? Mathf.Clamp(_clipDurations[(int)CustomMonsterClip.Attack], 0.35f, 1.35f)
                : KharDunCustomMonsterClipRules.DefaultAttackDuration;
            _skillDur = _hasClip[(int)CustomMonsterClip.Skill]
                ? Mathf.Clamp(_clipDurations[(int)CustomMonsterClip.Skill], 0.45f, 1.85f)
                : KharDunCustomMonsterClipRules.DefaultSkillDuration;
            _skillBaseDur = _skillDur;
            _skill2Dur = _hasClip[(int)CustomMonsterClip.Skill2]
                ? Mathf.Clamp(_clipDurations[(int)CustomMonsterClip.Skill2], 0.45f, 1.85f)
                : _skillDur;
            _skill2BaseDur = _skill2Dur;
            _hitDur = _hasClip[(int)CustomMonsterClip.Hit]
                ? Mathf.Clamp(_clipDurations[(int)CustomMonsterClip.Hit], 0.22f, 0.70f)
                : KharDunCustomMonsterClipRules.DefaultHitDuration;

            _graph.Play();
            _graph.Evaluate(0f);
            return true;
        }

        private static int FindFirstValidClipSlot(AnimationClip[] clips)
        {
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) return i;
            return 0;
        }

        private int FindFirstValidLoadedSlot()
        {
            for (int i = 0; i < _hasClip.Length; i++)
                if (_hasClip[i]) return i;
            return -1;
        }

        public void SetMoving(bool isMoving, float speedMps = 0f)
        {
            if (_isDead) return;
            _isMoving = isMoving;
            _moveSpeed = isMoving ? Mathf.Max(0.5f, speedMps > 0.01f ? speedMps : 4.2f) : 0f;

            if (_path == AnimPath.Legacy && _legacy != null)
            {
                if (isMoving && speedMps > 0.01f)
                    _legacy.SetLocomotion(transform.forward * speedMps, transform.forward);
                else
                    _legacy.SetMoving(isMoving);
            }
        }

        public void SetCombatAlert(bool alert)
        {
            _combatAlert = alert && !_isDead;
            if (_stance != null)
                _stance.Alert = _combatAlert;
        }

        public void PlayAttack()
        {
            if (_isDead) return;
            if (_skillT >= 0f || _skill2T >= 0f) return;

            _attackT = 0f;
            if (_path == AnimPath.Legacy && _legacy != null)
            {
                string attackStateName = FindLegacyClipStateName(_legacyAnim, "Attack");
                if (!string.IsNullOrEmpty(attackStateName) && _legacyAnim != null && _legacyAnim[attackStateName] != null)
                    _legacyAnim[attackStateName].speed = 1f;
                _legacy.TriggerAction("Attack", _attackDur);
                return;
            }
            if (_path == AnimPath.GenericPlayable)
                ResetPlayableTime(CustomMonsterClip.Attack);
        }

        public void PlaySkill(bool isSecondSkill = false)
        {
            PlaySkill(isSecondSkill, 0f);
        }

        public void PlaySkill(bool isSecondSkill, float telegraphDurationSec)
        {
            if (_isDead) return;

            bool explicitTelegraph = !float.IsNaN(telegraphDurationSec)
                && !float.IsInfinity(telegraphDurationSec)
                && telegraphDurationSec > 0.05f;
            float baseDur = isSecondSkill ? _skill2BaseDur : _skillBaseDur;
            float effectiveDur = explicitTelegraph
                ? Mathf.Clamp(telegraphDurationSec, 0.25f, 4.0f)
                : baseDur;

            _attackT = -1f;
            if (isSecondSkill)
            {
                _skillT = -1f;
                _skill2T = 0f;
                _skill2Dur = effectiveDur;
            }
            else
            {
                _skill2T = -1f;
                _skillT = 0f;
                _skillDur = effectiveDur;
            }

            if (_path == AnimPath.Legacy && _legacy != null)
            {
                string chosen = ResolveLegacySkillActionName(isSecondSkill, out string matchedStateName);
                bool hasSpeedOverride = false;
                if (!string.IsNullOrEmpty(matchedStateName) && _legacyAnim != null)
                {
                    AnimationState st = _legacyAnim[matchedStateName];
                    if (st != null)
                    {
                        hasSpeedOverride = explicitTelegraph && st.length > 0.05f;
                        st.speed = hasSpeedOverride
                            ? Mathf.Clamp(st.length / effectiveDur, 0.35f, 3.0f)
                            : 1f;
                    }
                }
                _legacy.TriggerAction(chosen, effectiveDur, preserveSpeed: hasSpeedOverride);
                return;
            }
            if (_path == AnimPath.GenericPlayable)
                ResetPlayableTime(ResolveEffectiveSkillSlot(isSecondSkill));
        }

        private CustomMonsterClip ResolveEffectiveSkillSlot(bool isSecondSkill)
        {
            if (isSecondSkill && _hasClip[(int)CustomMonsterClip.Skill2])
                return CustomMonsterClip.Skill2;
            if (_hasClip[(int)CustomMonsterClip.Skill])
                return CustomMonsterClip.Skill;
            if (_hasClip[(int)CustomMonsterClip.Attack])
                return CustomMonsterClip.Attack;
            return isSecondSkill ? CustomMonsterClip.Skill2 : CustomMonsterClip.Skill;
        }

        private string ResolveLegacySkillActionName(bool isSecondSkill, out string matchedStateName)
        {
            matchedStateName = null;
            if (_legacyAnim == null)
                return isSecondSkill ? "Skill2" : "Skill";

            if (isSecondSkill)
            {
                matchedStateName = FindLegacyClipStateName(_legacyAnim, "Skill2");
                if (!string.IsNullOrEmpty(matchedStateName))
                    return matchedStateName;
            }

            matchedStateName = FindLegacyClipStateName(_legacyAnim, "Skill");
            if (!string.IsNullOrEmpty(matchedStateName))
                return matchedStateName;

            matchedStateName = FindLegacyClipStateName(_legacyAnim, "Attack");
            if (!string.IsNullOrEmpty(matchedStateName))
                return matchedStateName;

            return "Skill";
        }

        private static string FindLegacyClipStateName(Animation anim, string desired)
        {
            if (anim == null || string.IsNullOrEmpty(desired))
                return null;

            if (anim[desired] != null)
                return desired;

            foreach (AnimationState st in anim)
            {
                if (st == null || string.IsNullOrEmpty(st.name))
                    continue;
                if (KharDunCustomMonsterClipRules.TryParseClipName(st.name, out CustomMonsterClip parsed))
                {
                    if ((string.Equals(desired, "Skill2", StringComparison.OrdinalIgnoreCase) && parsed == CustomMonsterClip.Skill2)
                        || (string.Equals(desired, "Skill", StringComparison.OrdinalIgnoreCase) && parsed == CustomMonsterClip.Skill)
                        || (string.Equals(desired, "Attack", StringComparison.OrdinalIgnoreCase) && parsed == CustomMonsterClip.Attack)
                        || (string.Equals(desired, "Hit", StringComparison.OrdinalIgnoreCase) && parsed == CustomMonsterClip.Hit)
                        || (string.Equals(desired, "Death", StringComparison.OrdinalIgnoreCase) && parsed == CustomMonsterClip.Death))
                        return st.name;
                }
            }

            return null;
        }

        public void PlayHit()
        {
            if (_isDead) return;
            _hitT = 0f;

            if (_path == AnimPath.Legacy && _legacy != null)
            {
                _legacy.TriggerAction("Hit", _hitDur);
                return;
            }
            if (_path == AnimPath.GenericPlayable)
                ResetPlayableTime(CustomMonsterClip.Hit);
        }

        public void PlayDeath()
        {
            if (_isDead) return;
            _isDead = true;
            _isMoving = false;
            _moveSpeed = 0f;
            _combatAlert = false;
            _attackT = -1f;
            _skillT = -1f;
            _skill2T = -1f;
            _hitT = -1f;
            _deathT = 0f;

            if (_stance != null)
            {
                _stance.Alert = false;
                _stance.AmbientIdleEnabled = false;
            }

            if (_path == AnimPath.Legacy && _legacy != null)
            {
                _legacy.TriggerAction("Death", _clipDurations[(int)CustomMonsterClip.Death]);
                return;
            }
            if (_path == AnimPath.GenericPlayable)
                ResetPlayableTime(CustomMonsterClip.Death);
        }

        public void ResetAlive()
        {
            UndoProceduralOffset();

            _isDead = false;
            _isMoving = false;
            _moveSpeed = 0f;
            _combatAlert = false;
            _attackT = -1f;
            _skillT = -1f;
            _skill2T = -1f;
            _skillDur = _skillBaseDur;
            _skill2Dur = _skill2BaseDur;
            _hitT = -1f;
            _deathT = -1f;
            _idleLoopClock = _phase;
            _walkLoopClock = _phase * 0.65f;

            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot;
            transform.localScale = _baseLocalScale;

            if (_path == AnimPath.Legacy)
            {
                if (_legacy != null && _legacy.IsDead)
                {
                    Destroy(_legacy);
                    _legacy = null;
                }
                if (_legacy == null)
                    _legacy = gameObject.AddComponent<MonsterAnimationController>();
                _legacy.Initialize(_modelId);
                _legacyAnim = GetComponent<Animation>() ?? GetComponentInChildren<Animation>(true);
                SyncLegacyClipDurations();
            }
            else if (_path == AnimPath.GenericPlayable && _graph.IsValid())
            {
                int defaultSlot = _hasClip[(int)CustomMonsterClip.Idle]
                    ? (int)CustomMonsterClip.Idle
                    : FindFirstValidLoadedSlot();
                for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
                {
                    if (!_hasClip[i]) continue;
                    _playables[i].SetTime(i == defaultSlot ? (_idleLoopClock % _clipDurations[i]) : 0.0);
                    _mixer.SetInputWeight(i, i == defaultSlot ? 1f : 0f);
                }
                _graph.Evaluate(0f);
            }
            else if (_stance != null)
            {
                _stance.Alert = false;
                _stance.AmbientIdleEnabled = true;
            }
        }

        private void ResetPlayableTime(CustomMonsterClip slot)
        {
            int idx = (int)slot;
            if (_graph.IsValid() && idx >= 0 && idx < _hasClip.Length && _hasClip[idx])
                _playables[idx].SetTime(0.0);
        }

        private void LateUpdate()
        {
            float dt = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt <= 0f) return;
            _clock += dt;

            AdvanceOneShotTimers(dt);

            if (_path == AnimPath.GenericPlayable && _graph.IsValid())
            {
                TickGenericPlayable(dt);
            }
            else if (_path == AnimPath.ProceduralFallback)
            {
                TickProceduralFallback();
            }
        }

        private void AdvanceOneShotTimers(float dt)
        {
            if (_deathT >= 0f)
            {
                _deathT += dt;
                return;
            }

            if (_attackT >= 0f)
            {
                _attackT += dt;
                if (_attackT >= _attackDur) _attackT = -1f;
            }
            if (_skillT >= 0f)
            {
                _skillT += dt;
                if (_skillT >= _skillDur) _skillT = -1f;
            }
            if (_skill2T >= 0f)
            {
                _skill2T += dt;
                if (_skill2T >= _skill2Dur) _skill2T = -1f;
            }
            if (_hitT >= 0f)
            {
                _hitT += dt;
                if (_hitT >= _hitDur) _hitT = -1f;
            }
        }

        private void TickGenericPlayable(float dt)
        {
            UndoProceduralOffset();

            float speed = _isDead ? 0f : (_isMoving ? _moveSpeed : 0f);
            var mix = KharDunCustomMonsterClipRules.EvaluateMix(
                speed,
                _attackT,
                _skillT,
                _skill2T,
                _hitT,
                _deathT,
                _attackDur,
                _skillDur,
                _skill2Dur,
                _hitDur,
                nominalSpeed: 4.5f);

            // Avanca relogio de cada clipe conectado
            _idleLoopClock += dt;
            _walkLoopClock += dt * mix.WalkRate;

            _weights[(int)CustomMonsterClip.Idle] = mix.Idle;
            _weights[(int)CustomMonsterClip.Walk] = mix.Walk;
            _weights[(int)CustomMonsterClip.Attack] = mix.Attack;
            _weights[(int)CustomMonsterClip.Skill] = mix.Skill;
            _weights[(int)CustomMonsterClip.Skill2] = mix.Skill2;
            _weights[(int)CustomMonsterClip.Hit] = mix.Hit;
            _weights[(int)CustomMonsterClip.Death] = mix.Death;

            // Redireciona pesos de slots ausentes para o melhor slot existente (sem nunca cair em bind/T-pose)
            if (!_hasClip[(int)CustomMonsterClip.Skill2])
            {
                _weights[(int)CustomMonsterClip.Skill] += _weights[(int)CustomMonsterClip.Skill2];
                _weights[(int)CustomMonsterClip.Skill2] = 0f;
            }
            if (!_hasClip[(int)CustomMonsterClip.Skill])
            {
                _weights[(int)CustomMonsterClip.Attack] += _weights[(int)CustomMonsterClip.Skill];
                _weights[(int)CustomMonsterClip.Skill] = 0f;
            }
            if (!_hasClip[(int)CustomMonsterClip.Attack])
            {
                _weights[(int)CustomMonsterClip.Idle] += _weights[(int)CustomMonsterClip.Attack];
                _weights[(int)CustomMonsterClip.Attack] = 0f;
            }
            if (!_hasClip[(int)CustomMonsterClip.Hit])
            {
                _weights[(int)CustomMonsterClip.Idle] += _weights[(int)CustomMonsterClip.Hit];
                _weights[(int)CustomMonsterClip.Hit] = 0f;
            }
            if (!_hasClip[(int)CustomMonsterClip.Walk])
            {
                _weights[(int)CustomMonsterClip.Idle] += _weights[(int)CustomMonsterClip.Walk];
                _weights[(int)CustomMonsterClip.Walk] = 0f;
            }
            if (!_hasClip[(int)CustomMonsterClip.Death])
            {
                _weights[(int)CustomMonsterClip.Idle] += _weights[(int)CustomMonsterClip.Death];
                _weights[(int)CustomMonsterClip.Death] = 0f;
            }

            float total = 0f;
            for (int i = 0; i < _weights.Length; i++)
                if (_hasClip[i]) total += _weights[i];

            if (total <= 1e-4f)
            {
                int fallbackSlot = _hasClip[(int)CustomMonsterClip.Idle]
                    ? (int)CustomMonsterClip.Idle
                    : FindFirstValidLoadedSlot();
                if (fallbackSlot >= 0) { _weights[fallbackSlot] = 1f; total = 1f; }
            }

            float invTotal = total > 1e-4f ? 1f / total : 1f;
            bool redirectSkill2ToSkill = _skill2T >= 0f && !_hasClip[(int)CustomMonsterClip.Skill2] && _hasClip[(int)CustomMonsterClip.Skill];
            bool redirectSkillToAttack = _skillT >= 0f && !_hasClip[(int)CustomMonsterClip.Skill] && _hasClip[(int)CustomMonsterClip.Attack];
            bool redirectSkill2ToAttack = _skill2T >= 0f && !_hasClip[(int)CustomMonsterClip.Skill2] && !_hasClip[(int)CustomMonsterClip.Skill] && _hasClip[(int)CustomMonsterClip.Attack];

            for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
            {
                if (!_hasClip[i]) continue;
                var slot = (CustomMonsterClip)i;
                float dur = _clipDurations[i];
                float maxTime = Mathf.Max(0.01f, dur - 0.01f);
                switch (slot)
                {
                    case CustomMonsterClip.Idle:
                        _playables[i].SetTime(_idleLoopClock % dur);
                        break;
                    case CustomMonsterClip.Walk:
                        _playables[i].SetTime(_walkLoopClock % dur);
                        break;
                    case CustomMonsterClip.Attack:
                        if (_attackT >= 0f)
                            _playables[i].SetTime(Mathf.Clamp01(_attackT / Mathf.Max(0.10f, _attackDur)) * maxTime);
                        else if (redirectSkillToAttack)
                            _playables[i].SetTime(Mathf.Clamp01(_skillT / Mathf.Max(0.10f, _skillDur)) * maxTime);
                        else if (redirectSkill2ToAttack)
                            _playables[i].SetTime(Mathf.Clamp01(_skill2T / Mathf.Max(0.10f, _skill2Dur)) * maxTime);
                        break;
                    case CustomMonsterClip.Skill:
                        if (_skillT >= 0f)
                            _playables[i].SetTime(Mathf.Clamp01(_skillT / Mathf.Max(0.10f, _skillDur)) * maxTime);
                        else if (redirectSkill2ToSkill)
                            _playables[i].SetTime(Mathf.Clamp01(_skill2T / Mathf.Max(0.10f, _skill2Dur)) * maxTime);
                        break;
                    case CustomMonsterClip.Skill2:
                        if (_skill2T >= 0f)
                            _playables[i].SetTime(Mathf.Clamp01(_skill2T / Mathf.Max(0.10f, _skill2Dur)) * maxTime);
                        break;
                    case CustomMonsterClip.Hit:
                        if (_hitT >= 0f)
                            _playables[i].SetTime(Mathf.Clamp01(_hitT / Mathf.Max(0.10f, _hitDur)) * maxTime);
                        break;
                    case CustomMonsterClip.Death:
                        // Mantem o ultimo frame no cadaver!
                        if (_deathT >= 0f)
                            _playables[i].SetTime(Mathf.Min(_deathT, maxTime));
                        break;
                }

                _mixer.SetInputWeight(i, _weights[i] * invTotal);
            }

            _graph.Evaluate(0f);

            // Fallback procedural sutil SOMENTE se nenhum clipe (incluindo redirecionados) atender ao estado
            bool hasAnySkillClip = _hasClip[(int)CustomMonsterClip.Skill] || _hasClip[(int)CustomMonsterClip.Attack];
            ApplyProceduralOffsets(
                applyIdle: false,
                applyWalk: _isMoving && !_hasClip[(int)CustomMonsterClip.Walk],
                applyAttack: _attackT >= 0f && !_hasClip[(int)CustomMonsterClip.Attack],
                applySkill: (_skillT >= 0f && !hasAnySkillClip)
                            || (_skill2T >= 0f && !_hasClip[(int)CustomMonsterClip.Skill2] && !hasAnySkillClip),
                applyHit: _hitT >= 0f && !_hasClip[(int)CustomMonsterClip.Hit],
                applyDeath: _deathT >= 0f && !_hasClip[(int)CustomMonsterClip.Death]);
        }

        private void TickProceduralFallback()
        {
            UndoProceduralOffset();

            // Se nao houver filhos, tambem garante respiracao sutil na raiz sem afundar/flutuar
            bool selfAmbient = transform.childCount == 0 && !_isDead && !_combatAlert && !_isMoving;
            ApplyProceduralOffsets(
                applyIdle: selfAmbient,
                applyWalk: _isMoving && !_isDead,
                applyAttack: _attackT >= 0f && !_isDead,
                applySkill: (_skillT >= 0f || _skill2T >= 0f) && !_isDead,
                applyHit: _hitT >= 0f && !_isDead,
                applyDeath: _deathT >= 0f);
        }

        private void ApplyProceduralOffsets(
            bool applyIdle,
            bool applyWalk,
            bool applyAttack,
            bool applySkill,
            bool applyHit,
            bool applyDeath)
        {
            Vector3 posOff = Vector3.zero;
            float pitchDeg = 0f;
            float rollDeg = 0f;

            if (applyDeath && _deathT >= 0f)
            {
                bool skipDeathTip = SuppressProceduralDeathTip || (!HasActiveAnimator && _hasSquadEntityParent);
                if (!skipDeathTip)
                {
                    float t01 = Mathf.Clamp01(_deathT / 0.55f);
                    float ease = t01 * t01 * (3f - 2f * t01);
                    pitchDeg = Mathf.Lerp(0f, 78f, ease);
                    posOff.y = -Mathf.Lerp(0f, _visualHeight * 0.16f, ease);
                }
            }
            else
            {
                if (applyIdle)
                {
                    MonsterProceduralCombatStance.EvaluateAmbientIdle(_clock + _phase, out float ip, out float isw);
                    pitchDeg += ip;
                    rollDeg += isw;
                }
                if (applyWalk)
                {
                    float w = Mathf.Sin((_clock + _phase) * 7.2f);
                    pitchDeg += 5.5f;
                    rollDeg += w * 3.2f;
                }
                if (applyAttack && _attackT >= 0f)
                {
                    float t01 = Mathf.Clamp01(_attackT / Mathf.Max(0.15f, _attackDur));
                    float lunge = Mathf.Sin(t01 * Mathf.PI);
                    posOff.z += lunge * 0.34f;
                    pitchDeg += lunge * 11f;
                }
                if (applySkill)
                {
                    float activeT = _skill2T >= 0f ? _skill2T : _skillT;
                    float activeDur = _skill2T >= 0f ? _skill2Dur : _skillDur;
                    if (activeT >= 0f)
                    {
                        float t01 = Mathf.Clamp01(activeT / Mathf.Max(0.2f, activeDur));
                        float pulse = Mathf.Sin(t01 * Mathf.PI);
                        posOff.z += pulse * 0.42f;
                        pitchDeg += (t01 < 0.45f ? -12f : 16f) * pulse;
                    }
                }
                if (applyHit && _hitT >= 0f)
                {
                    float t01 = Mathf.Clamp01(_hitT / Mathf.Max(0.12f, _hitDur));
                    float recoil = Mathf.Sin(t01 * Mathf.PI);
                    posOff.z -= recoil * 0.18f;
                    pitchDeg -= recoil * 9f;
                }
            }

            if (posOff.sqrMagnitude > 1e-8f || Mathf.Abs(pitchDeg) > 0.001f || Mathf.Abs(rollDeg) > 0.001f)
            {
                _appliedPosOffset = posOff;
                _appliedRotOffset = Quaternion.Euler(pitchDeg, 0f, rollDeg);
                transform.localPosition = _baseLocalPos + _appliedPosOffset;
                transform.localRotation = _baseLocalRot * _appliedRotOffset;
                _hasAppliedProcedural = true;
            }
        }

        private void UndoProceduralOffset()
        {
            if (!_hasAppliedProcedural) return;
            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot;
            _appliedPosOffset = Vector3.zero;
            _appliedRotOffset = Quaternion.identity;
            _hasAppliedProcedural = false;
        }

        private static string ExtractModelId(string resourcePath, string fallbackName)
        {
            string s = string.IsNullOrEmpty(resourcePath) ? (fallbackName ?? string.Empty) : resourcePath;
            s = s.Replace('\\', '/').Trim();
            int slash = s.LastIndexOf('/');
            if (slash >= 0) s = s.Substring(slash + 1);
            if (s.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 4);
            return s.Replace("(Clone)", string.Empty).Trim();
        }

        private static float ComputePhaseOffset(UnityEngine.Object obj)
        {
            if (obj == null) return 0f;
            try
            {
                int id = obj.LegacyInstanceId();
                return Mathf.Abs(id % 113) * 0.273f;
            }
            catch
            {
                return Mathf.Abs(obj.GetHashCode() % 113) * 0.273f;
            }
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
                _graph.Destroy();
        }
    }
}
