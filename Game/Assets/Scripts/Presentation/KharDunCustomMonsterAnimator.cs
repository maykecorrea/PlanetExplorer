using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Animador 3D completo (PlayableGraph + Coreografia Anatômica Procedural) para todos os monstros
    /// customizados da Fase 1 em Khar-Dûn (11 modelos Generic com clipes embutidos idle/walk/attack/skill/skill2/hit/death
    /// em Assets/Resources/Models/KharDun/monster_*.fbx) e preparado para os 6 da Fase 2.
    /// - Reproduz os clipes reais embutidos no FBX sem exigir AnimatorController nem alterar .fbx.meta.
    /// - Sobrepõe movimentos de ossos e raiz específicos por espécie em idle, walk, attack, skill e skill2
    ///   (asas, pescoços da hidra, cauda/ferrão do escorpião, anel giratório do olho cósmico, saltos do sapo, etc.),
    ///   sempre desfazendo o delta do quadro anterior (zero deriva / zero T-pose).
    /// </summary>
    public sealed class KharDunCustomMonsterAnimator : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public MonsterCombatProfile Profile { get; private set; }
        public string AnatomyArchetype => Profile != null ? Profile.AnatomyArchetype : string.Empty;
        public bool UsingClips => _graph.IsValid();
        public bool Frozen { get; set; }
        public bool CombatAlert { get; set; }
        public float CurrentSpeed => _speed;
        public bool IsSkillActive => _skillActive;
        public MonsterSkillChoreographyKind ActiveSkillChoreography => _activeSkillKind;
        public bool HasMeasuredBounds { get; private set; }
        public float MeasuredHeight { get; private set; } = 1.6f;
        public float MeasuredFootOffsetY { get; private set; }
        public float DeathDurationSeconds => _clipDurations[(int)CustomMonsterClip.Death] > 0.25f
            ? _clipDurations[(int)CustomMonsterClip.Death]
            : KharDunCustomMonsterClipRules.DefaultDeathDuration;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[KharDunCustomMonsterClipRules.ClipCount];
        private readonly bool[] _hasClip = new bool[KharDunCustomMonsterClipRules.ClipCount];
        private readonly float[] _clipDurations = new float[KharDunCustomMonsterClipRules.ClipCount];
        private readonly float[] _weights = new float[KharDunCustomMonsterClipRules.ClipCount];

        private static readonly string[] CanonicalClipNames =
        {
            "idle", "walk", "attack", "skill", "skill2", "hit", "death"
        };

        private static readonly Dictionary<string, AnimationClip[]> ClipCache =
            new Dictionary<string, AnimationClip[]>(StringComparer.OrdinalIgnoreCase);

        // Estado temporal
        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;
        private Vector3 _lastPos;
        private float _speed;
        private float _clock;
        private float _phase;
        private float _attackT = -1f;
        private float _attackDur = KharDunCustomMonsterClipRules.DefaultAttackDuration;
        private float _hitT = -1f;
        private float _deathT = -1f;
        private float _idleLoopClock;
        private float _walkLoopClock;

        private bool _skillActive;
        private bool _skillIsSecond;
        private float _skillElapsed;
        private float _skillTelegraphDur = 0.8f;
        private float _skillReleaseDur = 0.58f;
        private MonsterSkillChoreographyKind _activeSkillKind;

        private float _ringAngleDeg;

        // Ossos resolvidos para camada procedural expressiva
        private struct BoneSlot
        {
            public Transform T;
            public string Key;
            public Quaternion PreAppliedRot;
            public Quaternion AppliedRot;
            public bool HasApplied;
        }

        private readonly List<BoneSlot> _bones = new List<BoneSlot>(12);

        public static KharDunCustomMonsterAnimator Attach(Transform visual, MonsterCombatProfile profile)
        {
            if (visual == null || profile == null) return null;
            var existing = visual.GetComponentInParent<KharDunCustomMonsterAnimator>();
            if (existing != null) return existing;

            var wrapper = new GameObject("Mob_" + profile.AssetId);
            wrapper.transform.SetParent(visual.parent, false);
            wrapper.transform.SetPositionAndRotation(visual.position, Quaternion.Euler(0f, visual.eulerAngles.y, 0f));
            visual.SetParent(wrapper.transform, true);

            var anim = wrapper.AddComponent<KharDunCustomMonsterAnimator>();
            anim.Body = visual;
            anim.Profile = profile;
            anim._baseLocalPos = visual.localPosition;
            anim._baseLocalRot = visual.localRotation;
            anim._baseLocalScale = visual.localScale;
            anim._lastPos = wrapper.transform.position;
            anim._phase = Mathf.Abs(Unity67IdCompat.LegacyInstanceId(visual) % 101) * 0.217f;
            anim._idleLoopClock = anim._phase;
            anim._walkLoopClock = anim._phase * 0.65f;

            foreach (var tr in visual.GetComponentsInChildren<Transform>(true))
                if (tr != null) tr.gameObject.isStatic = false;

            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(wrapper.transform, out Bounds trueBounds))
            {
                anim.HasMeasuredBounds = true;
                anim.MeasuredHeight = Mathf.Max(0.8f, trueBounds.size.y);
                anim.MeasuredFootOffsetY = wrapper.transform.position.y - trueBounds.min.y;

                var col = wrapper.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                float radius = Mathf.Clamp(Mathf.Min(trueBounds.extents.x, trueBounds.extents.z), 0.35f, 2.0f);
                col.radius = radius;
                col.height = Mathf.Max(radius * 2f, trueBounds.size.y);
                col.center = wrapper.transform.InverseTransformPoint(trueBounds.center);
            }

            foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null) continue;
                smr.updateWhenOffscreen = true;
                smr.localBounds = new Bounds(new Vector3(0f, 1.25f, 0f), new Vector3(6f, 6f, 6f));
            }

            anim.TryBuildPlayableGraph(visual, profile.ModelResourcePath);
            anim.CacheSkeletonBones(visual);

            return anim;
        }

        private static int ScoreClipNameMatch(string rawName, CustomMonsterClip slot)
        {
            if (string.IsNullOrEmpty(rawName)) return 0;
            string canonical = CanonicalClipNames[(int)slot];
            string trimmed = rawName.Trim();
            if (string.Equals(trimmed, canonical, StringComparison.OrdinalIgnoreCase))
                return 3;

            int bar = rawName.LastIndexOf('|');
            string stripped = (bar >= 0 ? rawName.Substring(bar + 1) : rawName).Trim();
            if (stripped.EndsWith(".001", StringComparison.Ordinal))
                stripped = stripped.Substring(0, stripped.Length - 4).Trim();
            if (string.Equals(stripped, canonical, StringComparison.OrdinalIgnoreCase))
                return 2;

            return 1;
        }

        private static AnimationClip[] LoadIndexedClips(string modelResourcePath)
        {
            if (string.IsNullOrEmpty(modelResourcePath)) return null;
            if (ClipCache.TryGetValue(modelResourcePath, out var cached)) return cached;

            var bySlot = new AnimationClip[KharDunCustomMonsterClipRules.ClipCount];
            var bestScore = new int[KharDunCustomMonsterClipRules.ClipCount];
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
                            int sIdx = (int)slot;
                            int score = ScoreClipNameMatch(c.name, slot);
                            if (bySlot[sIdx] == null || score > bestScore[sIdx])
                            {
                                bySlot[sIdx] = c;
                                bestScore[sIdx] = score;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[KharDunCustomMonsterAnimator] clipes indisponíveis para " + modelResourcePath + ": " + ex.Message);
            }

            ClipCache[modelResourcePath] = bySlot;
            return bySlot;
        }

        public static void ClearClipCache() => ClipCache.Clear();

        private int FindFirstValidLoadedSlot()
        {
            for (int i = 0; i < _hasClip.Length; i++)
                if (_hasClip[i]) return i;
            return -1;
        }

        private void TryBuildPlayableGraph(Transform visual, string modelResourcePath)
        {
            for (int i = 0; i < _clipDurations.Length; i++)
                _clipDurations[i] = i == (int)CustomMonsterClip.Death ? KharDunCustomMonsterClipRules.DefaultDeathDuration
                    : (i == (int)CustomMonsterClip.Hit ? KharDunCustomMonsterClipRules.DefaultHitDuration
                    : ((i == (int)CustomMonsterClip.Skill || i == (int)CustomMonsterClip.Skill2)
                        ? KharDunCustomMonsterClipRules.DefaultSkillDuration
                        : KharDunCustomMonsterClipRules.DefaultAttackDuration));

            var animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null) return;

            var clips = LoadIndexedClips(modelResourcePath);
            if (clips == null) return;

            int validCount = 0;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) validCount++;

            if (validCount == 0)
            {
                if (animator.runtimeAnimatorController == null) animator.enabled = false;
                return;
            }

            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;

            _graph = PlayableGraph.Create("Mob_" + (Profile != null ? Profile.AssetId : name));
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Monster", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, KharDunCustomMonsterClipRules.ClipCount);
            output.SetSourcePlayable(_mixer);

            for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
            {
                var c = clips[i];
                if (c == null) continue;
                var p = AnimationClipPlayable.Create(_graph, c);
                p.SetApplyFootIK(false);
                _graph.Connect(p, 0, _mixer, i);
                _mixer.SetInputWeight(i, 0f);
                _playables[i] = p;
                _hasClip[i] = true;
                _clipDurations[i] = Mathf.Max(0.25f, c.length);
            }

            int initSlot = _hasClip[(int)CustomMonsterClip.Idle]
                ? (int)CustomMonsterClip.Idle
                : FindFirstValidLoadedSlot();
            if (initSlot >= 0) _mixer.SetInputWeight(initSlot, 1f);

            _graph.Play();
            _graph.Evaluate(0f);
        }

        private void CacheSkeletonBones(Transform visual)
        {
            _bones.Clear();
            var all = visual.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null || tr == visual) continue;
                string low = tr.name.ToLowerInvariant();
                if (low.Contains("wing_")
                    || low.Contains("neck")
                    || low.Contains("head")
                    || low.Contains("tail")
                    || low.Contains("stinger")
                    || low.Contains("claw_")
                    || low.Contains("arm_")
                    || low.Contains("tendril_")
                    || low.Contains("outerring")
                    || low.Contains("coreeye")
                    || low.Contains("abdomen")
                    || low.Contains("spine"))
                {
                    _bones.Add(new BoneSlot
                    {
                        T = tr,
                        Key = low,
                        PreAppliedRot = Quaternion.identity,
                        AppliedRot = Quaternion.identity,
                        HasApplied = false
                    });
                }
            }
        }

        public void PlayAttack(float impactSeconds = 0.42f)
        {
            if (_deathT >= 0f || _skillActive) return;
            // Evita corte abrupto no meio do golpe (ex.: ComboDuplo), deixando o ataque concluir.
            if (_attackT >= 0.12f && _attackT < _attackDur * 0.70f) return;

            float baseClipLen = _clipDurations[(int)CustomMonsterClip.Attack];
            float safeImpact = Mathf.Max(0.10f, impactSeconds);
            _attackDur = Mathf.Clamp(Mathf.Max(baseClipLen * 0.78f, safeImpact * 1.90f), 0.48f, 1.35f);
            if (_attackT < 0f || _attackT >= 0.12f)
            {
                _attackT = 0f;
                RestartClip(CustomMonsterClip.Attack);
            }
        }

        public void PlaySkill(bool isSecondSkill, float telegraphSeconds, float releaseSeconds = 0.62f)
        {
            if (_deathT >= 0f) return;
            _attackT = -1f;
            _skillActive = true;
            _skillIsSecond = isSecondSkill;
            _skillElapsed = 0f;
            _skillTelegraphDur = Mathf.Max(0.35f, telegraphSeconds);
            _skillReleaseDur = Mathf.Max(0.42f, releaseSeconds);
            _activeSkillKind = KharDunCustomMonsterClipRules.ResolveChoreography(
                Profile != null ? Profile.AssetId : name,
                AnatomyArchetype,
                isSecondSkill);
            RestartClip(isSecondSkill ? CustomMonsterClip.Skill2 : CustomMonsterClip.Skill);
        }

        public void PlayHit()
        {
            if (_deathT >= 0f) return;
            _hitT = 0f;
            RestartClip(CustomMonsterClip.Hit);
        }

        public void PlayDeath()
        {
            if (_deathT >= 0f) return;
            _deathT = 0f;
            _attackT = -1f;
            _hitT = -1f;
            _skillActive = false;
            RestartClip(CustomMonsterClip.Death);
        }

        public void SyncPosition()
        {
            _lastPos = transform.position;
            _speed = 0f;
        }

        public void ResetAlive()
        {
            RestoreBoneDeltas();
            _attackT = -1f;
            _hitT = -1f;
            _deathT = -1f;
            _skillActive = false;
            _skillElapsed = 0f;
            _speed = 0f;
            _ringAngleDeg = 0f;
            _idleLoopClock = _phase;
            _walkLoopClock = _phase * 0.65f;
            _lastPos = transform.position;
            int initSlot = _hasClip[(int)CustomMonsterClip.Idle]
                ? (int)CustomMonsterClip.Idle
                : FindFirstValidLoadedSlot();
            if (initSlot >= 0)
                RestartClip((CustomMonsterClip)initSlot);
            if (_graph.IsValid())
            {
                for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
                {
                    if (!_hasClip[i]) continue;
                    _mixer.SetInputWeight(i, i == initSlot ? 1f : 0f);
                }
            }
            if (Body != null)
            {
                Body.localPosition = _baseLocalPos;
                Body.localRotation = _baseLocalRot;
                Body.localScale = _baseLocalScale;
            }
            if (_graph.IsValid()) _graph.Evaluate(0f);
        }

        private void RestartClip(CustomMonsterClip clip)
        {
            int idx = (int)clip;
            if (!_graph.IsValid() || !_hasClip[idx]) return;
            _playables[idx].SetTime(0d);
            _playables[idx].SetSpeed(0d);
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (dt > 0f) Step(dt);
        }

        public void Step(float dt)
        {
            if (dt <= 0f || Frozen || Body == null) return;

            RestoreBoneDeltas();

            Vector3 p = transform.position;
            Vector3 d = p - _lastPos;
            d.y = 0f;
            _lastPos = p;
            float dist = d.magnitude;
            float rawSpd = dist / dt;
            bool isTeleport = dist > 2.0f || rawSpd > 14f;
            float spdAlpha = 1f - Mathf.Exp(-12f * dt);
            if (_deathT >= 0f || _skillActive || isTeleport)
                _speed = Mathf.Lerp(_speed, 0f, spdAlpha);
            else
                _speed = Mathf.Lerp(_speed, Mathf.Min(rawSpd, 10f), spdAlpha);

            _clock += dt;

            if (_deathT >= 0f) _deathT += dt;
            if (_hitT >= 0f)
            {
                _hitT += dt;
                if (_hitT >= _clipDurations[(int)CustomMonsterClip.Hit]) _hitT = -1f;
            }
            if (_attackT >= 0f)
            {
                _attackT += dt;
                if (_attackT >= _attackDur) _attackT = -1f;
            }

            float tele01 = 0f;
            float rel01 = 0f;
            float skillT1 = -1f;
            float skillT2 = -1f;
            float totalSkillDur = _skillTelegraphDur + _skillReleaseDur;
            if (_skillActive)
            {
                _skillElapsed += dt;
                if (_skillElapsed < _skillTelegraphDur)
                {
                    tele01 = Mathf.Clamp01(_skillElapsed / _skillTelegraphDur);
                }
                else
                {
                    tele01 = 1f;
                    rel01 = Mathf.Clamp01((_skillElapsed - _skillTelegraphDur) / _skillReleaseDur);
                }

                if (_skillIsSecond) skillT2 = _skillElapsed;
                else skillT1 = _skillElapsed;

                if (_skillElapsed >= totalSkillDur)
                {
                    _skillActive = false;
                    skillT1 = -1f;
                    skillT2 = -1f;
                }
            }

            // 1) Atualiza os clipes embutidos do FBX via PlayableGraph
            float nominalSpd = Profile != null ? Profile.MoveSpeed : 4.6f;
            var mix = KharDunCustomMonsterClipRules.EvaluateMix(
                _speed, _attackT, skillT1, skillT2, _hitT, _deathT,
                _attackDur, totalSkillDur, totalSkillDur,
                _clipDurations[(int)CustomMonsterClip.Hit], nominalSpd);

            if (_deathT < 0f)
            {
                _idleLoopClock += dt;
                if (_speed > 0.05f && mix.WalkRate > 0f)
                    _walkLoopClock += dt * mix.WalkRate;
            }

            if (_graph.IsValid())
            {
                int idleSlot = (int)CustomMonsterClip.Idle;
                int walkSlot = (int)CustomMonsterClip.Walk;
                int atkSlot = (int)CustomMonsterClip.Attack;
                int skillSlot = (int)CustomMonsterClip.Skill;
                int skill2Slot = (int)CustomMonsterClip.Skill2;
                int hitSlot = (int)CustomMonsterClip.Hit;
                int deathSlot = (int)CustomMonsterClip.Death;
                int fallbackSlot = _hasClip[idleSlot] ? idleSlot : FindFirstValidLoadedSlot();

                for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
                    _weights[i] = mix.Get((CustomMonsterClip)i);

                // Redireciona pesos de slots ausentes sem alterar _hasClip nem deixar a soma cair abaixo de 1.0 (zero T-pose).
                bool redirectSkill2ToSkill = false;
                bool redirectSkill2ToAttack = false;
                bool redirectSkillToAttack = false;

                if (!_hasClip[skill2Slot])
                {
                    if (_hasClip[skillSlot])
                    {
                        _weights[skillSlot] += _weights[skill2Slot];
                        redirectSkill2ToSkill = skillT2 >= 0f;
                    }
                    else if (_hasClip[atkSlot])
                    {
                        _weights[atkSlot] += _weights[skill2Slot];
                        redirectSkill2ToAttack = skillT2 >= 0f;
                    }
                    else if (fallbackSlot >= 0)
                    {
                        _weights[fallbackSlot] += _weights[skill2Slot];
                    }
                    _weights[skill2Slot] = 0f;
                }
                if (!_hasClip[skillSlot])
                {
                    if (_hasClip[atkSlot])
                    {
                        _weights[atkSlot] += _weights[skillSlot];
                        redirectSkillToAttack = skillT1 >= 0f;
                    }
                    else if (fallbackSlot >= 0)
                    {
                        _weights[fallbackSlot] += _weights[skillSlot];
                    }
                    _weights[skillSlot] = 0f;
                }
                if (!_hasClip[atkSlot])
                {
                    if (fallbackSlot >= 0) _weights[fallbackSlot] += _weights[atkSlot];
                    _weights[atkSlot] = 0f;
                }
                if (!_hasClip[walkSlot])
                {
                    if (fallbackSlot >= 0) _weights[fallbackSlot] += _weights[walkSlot];
                    _weights[walkSlot] = 0f;
                }
                if (!_hasClip[deathSlot])
                {
                    if (fallbackSlot >= 0) _weights[fallbackSlot] += _weights[deathSlot];
                    _weights[deathSlot] = 0f;
                }
                if (!_hasClip[hitSlot])
                {
                    // Descarta Hit ausente para renormalizar diretamente sobre a acao ativa.
                    _weights[hitSlot] = 0f;
                }
                if (!_hasClip[idleSlot])
                {
                    if (fallbackSlot >= 0 && fallbackSlot != idleSlot)
                        _weights[fallbackSlot] += _weights[idleSlot];
                    _weights[idleSlot] = 0f;
                }

                float total = 0f;
                for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
                    if (_hasClip[i]) total += _weights[i];

                if (total <= 1e-4f && fallbackSlot >= 0)
                {
                    _weights[fallbackSlot] = 1f;
                    total = 1f;
                }
                float invTotal = total > 1e-4f ? 1f / total : 1f;

                for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
                {
                    if (!_hasClip[i]) continue;
                    var c = (CustomMonsterClip)i;
                    _mixer.SetInputWeight(i, _weights[i] * invTotal);
                    var pl = _playables[i];
                    float clipLen = _clipDurations[i];
                    if (KharDunCustomMonsterClipRules.IsLooping(c))
                    {
                        float loopT = c == CustomMonsterClip.Walk
                            ? Mathf.Repeat(_walkLoopClock, clipLen)
                            : Mathf.Repeat(_idleLoopClock, clipLen);
                        pl.SetTime(loopT);
                        pl.SetSpeed(0d);
                    }
                    else
                    {
                        float targetTime = c == CustomMonsterClip.Attack
                            ? (_attackT >= 0f ? Mathf.Clamp01(_attackT / _attackDur) * clipLen
                                : redirectSkillToAttack ? Mathf.Clamp01(skillT1 / totalSkillDur) * clipLen
                                : redirectSkill2ToAttack ? Mathf.Clamp01(skillT2 / totalSkillDur) * clipLen
                                : 0f)
                            : c == CustomMonsterClip.Skill
                                ? (skillT1 >= 0f ? Mathf.Clamp01(skillT1 / totalSkillDur) * clipLen
                                    : redirectSkill2ToSkill ? Mathf.Clamp01(skillT2 / totalSkillDur) * clipLen
                                    : 0f)
                                : c == CustomMonsterClip.Skill2
                                    ? (skillT2 >= 0f ? Mathf.Clamp01(skillT2 / totalSkillDur) * clipLen : 0f)
                                    : c == CustomMonsterClip.Hit
                                        ? (_hitT >= 0f ? Mathf.Min(clipLen, _hitT) : 0f)
                                        : (_deathT >= 0f ? Mathf.Min(clipLen, _deathT) : 0f);
                        pl.SetTime(targetTime);
                        pl.SetSpeed(0d);
                    }
                }
                _graph.Evaluate(0f);
            }

            // 2) Camada expressiva de corpo inteiro e ossos (somente quando não há clipe FBX ativo para o estado dominante)
            if (_deathT >= 0f)
            {
                ApplyProceduralDeathVisual();
                return;
            }

            float tNow = _clock + _phase;
            float hitShake = _hitT >= 0f ? Mathf.Sin(_hitT * 42f) * (1f - _hitT / Mathf.Max(0.15f, _clipDurations[(int)CustomMonsterClip.Hit])) : 0f;

            bool hasActiveClip = KharDunCustomMonsterClipRules.HasEffectiveClipForState(
                _skillActive,
                _skillIsSecond,
                _attackT >= 0f,
                _hitT >= 0f,
                _speed,
                _hasClip[(int)CustomMonsterClip.Idle],
                _hasClip[(int)CustomMonsterClip.Walk],
                _hasClip[(int)CustomMonsterClip.Attack],
                _hasClip[(int)CustomMonsterClip.Skill],
                _hasClip[(int)CustomMonsterClip.Skill2],
                _hasClip[(int)CustomMonsterClip.Hit]);

            if (!KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(UsingClips, hasActiveClip))
            {
                float safeOffY = KharDunCustomMonsterClipRules.EvaluateClipSafeBodyOffsetY(AnatomyArchetype, _speed, tNow, CombatAlert);
                float rollHit = _hitT >= 0f ? hitShake * 3.0f : 0f;
                Body.localPosition = _baseLocalPos + new Vector3(0f, safeOffY, 0f);
                Body.localRotation = Quaternion.Euler(0f, 0f, rollHit) * _baseLocalRot;
                Body.localScale = _baseLocalScale;

                if (IsCosmicEyeMonster())
                {
                    float ringMul = CombatAlert ? 1.8f : 1.0f;
                    if (_skillActive) ringMul = Mathf.Max(ringMul, 4.5f);
                    else if (_attackT >= 0f) ringMul = Mathf.Max(ringMul, 2.4f);
                    _ringAngleDeg = Mathf.Repeat(_ringAngleDeg + 78f * ringMul * dt, 360f);
                    ApplyOuterRingChoreography(tNow, _skillActive);
                }
                return;
            }

            MonsterMotionPose basePose = KharDunCustomMonsterClipRules.EvaluateIdleAndWalkMotion(AnatomyArchetype, _speed, tNow, CombatAlert);
            MonsterMotionPose actPose = default;
            if (_skillActive)
                actPose = KharDunCustomMonsterClipRules.EvaluateSkillMotion(_activeSkillKind, tele01, rel01);
            else if (_attackT >= 0f)
                actPose = KharDunCustomMonsterClipRules.EvaluateAttackMotion(AnatomyArchetype, _attackT / _attackDur);

            float offY = basePose.OffsetY + actPose.OffsetY;
            float offZ = actPose.OffsetZ - Mathf.Abs(hitShake) * 0.14f;
            float pitch = basePose.PitchDeg + actPose.PitchDeg - Mathf.Abs(hitShake) * 9f;
            float roll = basePose.RollDeg + actPose.RollDeg + hitShake * 6f;
            float yaw = basePose.YawDeg + actPose.YawDeg;
            float scaleMul = Mathf.Clamp(1f + basePose.ScalePulse + actPose.ScalePulse, 0.85f, 1.22f);

            Body.localPosition = _baseLocalPos + new Vector3(0f, offY, offZ);
            Body.localRotation = Quaternion.Euler(pitch, yaw, roll) * _baseLocalRot;
            Body.localScale = _baseLocalScale * scaleMul;

            float spinMul = Mathf.Max(basePose.RingSpinMultiplier, actPose.RingSpinMultiplier);
            _ringAngleDeg = Mathf.Repeat(_ringAngleDeg + 78f * spinMul * dt, 360f);

            float wingSpread = basePose.WingSpreadDeg + actPose.WingSpreadDeg;
            ApplyBoneChoreography(tNow, wingSpread, _skillActive, tele01, rel01, _attackT >= 0f ? (_attackT / _attackDur) : -1f);
        }

        private bool IsCosmicEyeMonster()
        {
            if (string.Equals(AnatomyArchetype, "eye", StringComparison.OrdinalIgnoreCase))
                return true;
            return Profile != null
                && !string.IsNullOrEmpty(Profile.AssetId)
                && Profile.AssetId.IndexOf("olho_cosmico", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private Quaternion EvaluateOuterRingDelta(float tNow, bool inSkill)
        {
            float wobX = Mathf.Sin(tNow * 1.35f) * (inSkill ? 14f : 8f);
            float wobY = Mathf.Cos(tNow * 1.05f) * (inSkill ? 16f : 10f);
            return Quaternion.Euler(wobX, wobY, _ringAngleDeg);
        }

        private void ApplyOuterRingChoreography(float tNow, bool inSkill)
        {
            if (_bones.Count == 0) return;
            Quaternion ringDelta = EvaluateOuterRingDelta(tNow, inSkill);
            for (int i = 0; i < _bones.Count; i++)
            {
                var b = _bones[i];
                if (b.T == null || !b.Key.Contains("outerring")) continue;
                ApplyBoneDelta(i, ringDelta);
            }
        }

        private void ApplyProceduralDeathVisual()
        {
            if (UsingClips && _hasClip[(int)CustomMonsterClip.Death])
            {
                Body.localPosition = _baseLocalPos;
                Body.localRotation = _baseLocalRot;
                Body.localScale = _baseLocalScale;
                return;
            }

            float dDur = DeathDurationSeconds;
            float k = Mathf.Clamp01(_deathT / Mathf.Max(0.35f, dDur));
            float ease = k * k * (3f - 2f * k);
            // Mesmo sem clipe de morte, o corpo tomba fortemente para o chao e assenta no final.
            float drop = 0.14f * ease;
            float settle = k > 0.68f ? (k - 0.68f) / 0.32f * 0.26f : 0f;
            Body.localPosition = _baseLocalPos + new Vector3(0f, -(drop + settle), 0f);
            Body.localRotation = Quaternion.Euler(82f * ease, 0f, 22f * ease) * _baseLocalRot;
            Body.localScale = _baseLocalScale * Mathf.Lerp(1f, 0.92f, ease);
        }

        private void ApplyBoneChoreography(
            float tNow, float wingSpreadDeg, bool inSkill, float tele01, float rel01, float atk01)
        {
            if (_bones.Count == 0) return;
            bool inRel = inSkill && rel01 > 0.001f;
            float charge = inSkill ? (inRel ? 0f : tele01) : 0f;
            float burst = inRel ? Mathf.Sin(Mathf.Clamp01(rel01 / 0.38f) * Mathf.PI * 0.5f) * (1f - Mathf.Clamp01((rel01 - 0.25f) / 0.75f)) : 0f;
            float atkSwing = atk01 >= 0f ? Mathf.Sin(atk01 * Mathf.PI) : 0f;

            for (int i = 0; i < _bones.Count; i++)
            {
                var b = _bones[i];
                if (b.T == null) continue;
                string k = b.Key;
                Quaternion delta = Quaternion.identity;

                if (k.Contains("wing_l"))
                {
                    delta = Quaternion.Euler(0f, 0f, wingSpreadDeg);
                }
                else if (k.Contains("wing_r"))
                {
                    delta = Quaternion.Euler(0f, 0f, -wingSpreadDeg);
                }
                else if (k.Contains("outerring"))
                {
                    delta = EvaluateOuterRingDelta(tNow, inSkill);
                }
                else if (k.Contains("coreeye"))
                {
                    float twitch = Mathf.Sin(tNow * (inSkill ? 6.5f : 3.2f)) * (inSkill ? 9f : 4.5f);
                    float vert = Mathf.Cos(tNow * (inSkill ? 5.1f : 2.1f)) * (inSkill ? 5f : 2.5f);
                    delta = Quaternion.Euler(vert, twitch, 0f);
                }
                else if (k.Contains("neck_l") || k.Contains("head_l"))
                {
                    float weave = Mathf.Sin(tNow * 2.5f + 1.2f) * 9f;
                    delta = Quaternion.Euler(-16f * charge + 22f * burst, weave - 22f * charge + 10f * burst, 0f);
                }
                else if (k.Contains("neck_r") || k.Contains("head_r"))
                {
                    float weave = Mathf.Sin(tNow * 2.5f + 2.8f) * 9f;
                    delta = Quaternion.Euler(-16f * charge + 22f * burst, weave + 22f * charge - 10f * burst, 0f);
                }
                else if (k.Contains("neck") || k.Contains("head"))
                {
                    float nod = Mathf.Sin(tNow * 2.1f) * 4.5f;
                    float sway = Mathf.Cos(tNow * 1.45f) * 5.0f;
                    delta = Quaternion.Euler(nod - 18f * charge + 24f * burst + 12f * atkSwing, sway, 0f);
                }
                else if (k.Contains("stinger") || k.Contains("tail2"))
                {
                    float arch = Mathf.Sin(tNow * 3.1f) * 7f;
                    float whip = _activeSkillKind == MonsterSkillChoreographyKind.TailWhip
                        ? (-36f * charge + 58f * burst)
                        : (10f * burst);
                    delta = Quaternion.Euler(arch + whip + 18f * atkSwing, 0f, 0f);
                }
                else if (k.Contains("tail"))
                {
                    float sweep = Mathf.Sin(tNow * 2.6f) * (10f + 8f * Mathf.Clamp01(_speed / 3f));
                    float lift = _activeSkillKind == MonsterSkillChoreographyKind.TailWhip
                        ? (-24f * charge + 32f * burst)
                        : 0f;
                    delta = Quaternion.Euler(lift, sweep, 0f);
                }
                else if (k.Contains("arm_l") || k.Contains("claw_l") || k.Contains("tendril_l"))
                {
                    float pump = Mathf.Sin(tNow * 2.8f) * 7f;
                    delta = Quaternion.Euler(pump - 44f * charge + 52f * burst + 26f * atkSwing, 0f, -12f * charge);
                }
                else if (k.Contains("arm_r") || k.Contains("claw_r") || k.Contains("tendril_r"))
                {
                    float pump = Mathf.Sin(tNow * 2.8f + 1.5f) * 7f;
                    delta = Quaternion.Euler(pump - 48f * charge + 58f * burst + 32f * atkSwing, 0f, 12f * charge);
                }
                else if (k.Contains("abdomen"))
                {
                    float pulse = Mathf.Sin(tNow * 7.5f) * 6f;
                    float curl = _activeSkillKind == MonsterSkillChoreographyKind.StingerBarrage
                        ? (-22f * charge + 28f * burst)
                        : 0f;
                    delta = Quaternion.Euler(pulse + curl, 0f, 0f);
                }
                else if (k.Contains("spine"))
                {
                    float breath = Mathf.Sin(tNow * 2.3f) * 3.0f;
                    delta = Quaternion.Euler(breath - 10f * charge + 14f * burst, 0f, 0f);
                }

                ApplyBoneDelta(i, delta);
            }
        }

        private void ApplyBoneDelta(int index, Quaternion delta)
        {
            if (Quaternion.Angle(delta, Quaternion.identity) < 0.05f) return;
            var b = _bones[index];
            b.PreAppliedRot = b.T.localRotation;
            b.T.localRotation = delta * b.PreAppliedRot;
            b.AppliedRot = b.T.localRotation;
            b.HasApplied = true;
            _bones[index] = b;
        }

        private static bool QuaternionsCloseExact(Quaternion a, Quaternion b, float eps)
        {
            float dPos = Mathf.Max(
                Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y)),
                Mathf.Max(Mathf.Abs(a.z - b.z), Mathf.Abs(a.w - b.w)));
            if (dPos <= eps) return true;
            float dNeg = Mathf.Max(
                Mathf.Max(Mathf.Abs(a.x + b.x), Mathf.Abs(a.y + b.y)),
                Mathf.Max(Mathf.Abs(a.z + b.z), Mathf.Abs(a.w + b.w)));
            return dNeg <= eps;
        }

        private void RestoreBoneDeltas()
        {
            for (int i = 0; i < _bones.Count; i++)
            {
                var b = _bones[i];
                if (!b.HasApplied || b.T == null) continue;
                if (QuaternionsCloseExact(b.T.localRotation, b.AppliedRot, 1e-4f))
                    b.T.localRotation = b.PreAppliedRot;
                b.HasApplied = false;
                _bones[i] = b;
            }
        }

        private void OnDisable()
        {
            RestoreBoneDeltas();
        }

        private void OnDestroy()
        {
            RestoreBoneDeltas();
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
