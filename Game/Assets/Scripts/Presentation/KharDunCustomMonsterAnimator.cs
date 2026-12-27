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
        public float DeathDurationSeconds => _clipDurations[(int)CustomMonsterClip.Death] > 0.25f
            ? _clipDurations[(int)CustomMonsterClip.Death]
            : KharDunCustomMonsterClipRules.DefaultDeathDuration;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[KharDunCustomMonsterClipRules.ClipCount];
        private readonly bool[] _hasClip = new bool[KharDunCustomMonsterClipRules.ClipCount];
        private readonly float[] _clipDurations = new float[KharDunCustomMonsterClipRules.ClipCount];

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
            public Quaternion AppliedRot;
            public Quaternion DeltaRot;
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
            visual.localRotation = Quaternion.identity;

            var anim = wrapper.AddComponent<KharDunCustomMonsterAnimator>();
            anim.Body = visual;
            anim.Profile = profile;
            anim._baseLocalPos = visual.localPosition;
            anim._baseLocalRot = Quaternion.identity;
            anim._baseLocalScale = visual.localScale;
            anim._lastPos = wrapper.transform.position;
            anim._phase = Mathf.Abs(Unity67IdCompat.LegacyInstanceId(visual) % 101) * 0.217f;
            anim._idleLoopClock = anim._phase;
            anim._walkLoopClock = anim._phase * 0.65f;

            foreach (var tr in visual.GetComponentsInChildren<Transform>(true))
                if (tr != null) tr.gameObject.isStatic = false;
            foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null) continue;
                smr.updateWhenOffscreen = true;
                smr.localBounds = new Bounds(new Vector3(0f, 1.25f, 0f), new Vector3(6f, 6f, 6f));
            }

            anim.TryBuildPlayableGraph(visual, profile.ModelResourcePath);
            anim.CacheSkeletonBones(visual);

            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(wrapper.transform, out Bounds b))
            {
                var col = wrapper.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                float radius = Mathf.Max(0.35f, Mathf.Min(b.extents.x, b.extents.z));
                col.radius = radius;
                col.height = Mathf.Max(radius * 2f, b.size.y);
                col.center = wrapper.transform.InverseTransformPoint(b.center);
            }

            return anim;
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
                        if (c == null) continue;
                        if (KharDunCustomMonsterClipRules.TryParseClipName(c.name, out var slot))
                        {
                            if (bySlot[(int)slot] == null) bySlot[(int)slot] = c;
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

            // Fallback inteligente se um modelo não tiver Skill2 (usa Skill) ou Skill (usa Attack)
            if (clips[(int)CustomMonsterClip.Skill] == null)
                clips[(int)CustomMonsterClip.Skill] = clips[(int)CustomMonsterClip.Attack];
            if (clips[(int)CustomMonsterClip.Skill2] == null)
                clips[(int)CustomMonsterClip.Skill2] = clips[(int)CustomMonsterClip.Skill];
            if (clips[(int)CustomMonsterClip.Walk] == null)
                clips[(int)CustomMonsterClip.Walk] = clips[(int)CustomMonsterClip.Idle];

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
                _mixer.SetInputWeight(i, i == (int)CustomMonsterClip.Idle ? 1f : 0f);
                _playables[i] = p;
                _hasClip[i] = true;
                _clipDurations[i] = Mathf.Max(0.25f, c.length);
            }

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
                        AppliedRot = Quaternion.identity,
                        DeltaRot = Quaternion.identity,
                        HasApplied = false
                    });
                }
            }
        }

        public void PlayAttack(float impactSeconds = 0.42f)
        {
            if (_deathT >= 0f || _skillActive) return;
            _attackT = 0f;
            float baseClipLen = _clipDurations[(int)CustomMonsterClip.Attack];
            _attackDur = Mathf.Clamp(Mathf.Max(impactSeconds * 1.95f, baseClipLen * 0.85f), 0.52f, 1.15f);
            RestartClip(CustomMonsterClip.Attack);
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
            RestartClip(CustomMonsterClip.Idle);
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
            Step(Time.deltaTime);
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
                _walkLoopClock += dt * Mathf.Max(0.25f, mix.WalkRate);
            }

            if (_graph.IsValid())
            {
                for (int i = 0; i < KharDunCustomMonsterClipRules.ClipCount; i++)
                {
                    if (!_hasClip[i]) continue;
                    var c = (CustomMonsterClip)i;
                    _mixer.SetInputWeight(i, mix.Get(c));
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
                            ? (_attackT >= 0f ? (_attackT / _attackDur) * clipLen : 0f)
                            : c == CustomMonsterClip.Skill
                                ? (skillT1 >= 0f ? (skillT1 / totalSkillDur) * clipLen : 0f)
                                : c == CustomMonsterClip.Skill2
                                    ? (skillT2 >= 0f ? (skillT2 / totalSkillDur) * clipLen : 0f)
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

            bool hasActiveClip;
            if (_skillActive)
                hasActiveClip = _hasClip[(int)(_skillIsSecond ? CustomMonsterClip.Skill2 : CustomMonsterClip.Skill)];
            else if (_attackT >= 0f)
                hasActiveClip = _hasClip[(int)CustomMonsterClip.Attack];
            else if (_hitT >= 0f)
                hasActiveClip = _hasClip[(int)CustomMonsterClip.Hit];
            else if (_speed > 0.15f)
                hasActiveClip = _hasClip[(int)CustomMonsterClip.Walk];
            else
                hasActiveClip = _hasClip[(int)CustomMonsterClip.Idle];

            if (!KharDunCustomMonsterClipRules.ShouldApplyProceduralOverlay(UsingClips, hasActiveClip))
            {
                float safeOffY = KharDunCustomMonsterClipRules.EvaluateClipSafeBodyOffsetY(AnatomyArchetype, _speed, tNow, CombatAlert);
                float rollHit = _hitT >= 0f ? hitShake * 3.0f : 0f;
                Body.localPosition = _baseLocalPos + new Vector3(0f, safeOffY, 0f);
                Body.localRotation = Quaternion.Euler(0f, 0f, rollHit) * _baseLocalRot;
                Body.localScale = _baseLocalScale;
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
            // Mesmo sem clipe forte de morte, o corpo cai/tomba de forma convincente e afunda levemente no final
            float sink = k > 0.65f ? (k - 0.65f) / 0.35f * 0.35f : 0f;
            float extraTip = UsingClips ? 18f * ease : 78f * ease;
            Body.localPosition = _baseLocalPos + new Vector3(0f, -sink, 0f);
            Body.localRotation = Quaternion.Euler(extraTip, 0f, UsingClips ? 0f : 22f * ease) * _baseLocalRot;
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
                    float wobX = Mathf.Sin(tNow * 1.35f) * (inSkill ? 14f : 8f);
                    float wobY = Mathf.Cos(tNow * 1.05f) * (inSkill ? 16f : 10f);
                    delta = Quaternion.Euler(wobX, wobY, _ringAngleDeg);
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

                if (Quaternion.Angle(delta, Quaternion.identity) < 0.05f) continue;
                b.DeltaRot = delta;
                b.T.localRotation = delta * b.T.localRotation;
                b.AppliedRot = b.T.localRotation;
                b.HasApplied = true;
                _bones[i] = b;
            }
        }

        private void RestoreBoneDeltas()
        {
            for (int i = 0; i < _bones.Count; i++)
            {
                var b = _bones[i];
                if (!b.HasApplied || b.T == null) continue;
                if (Quaternion.Angle(b.T.localRotation, b.AppliedRot) < 0.05f)
                    b.T.localRotation = Quaternion.Inverse(b.DeltaRot) * b.T.localRotation;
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
