using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Monsters;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Modo ATAQUE AUTOMÁTICO (botão da espada cósmica, t812u) em Vael-Mora (superfície e arena).
    /// Ligado: sem alvo, trava o mob/boss/Coletor Dourado prioritário mais próximo dentro do raio de agressão,
    /// respeitando desnível vertical e linha de visão 3D; encadeia o próximo ao abater.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        private const int VmAutoJackpotCandidateIndex = -1000;
        private const int VmAutoBossCandidateIndex = -2000;

        private float _vmAutoAttackIdleSeconds = 99f;
        private object _vmAutoAttackLeaderRef;
        private bool _vmAutoAttackWasOn;
        private JackpotGoblinRuntimeActor _vmAutoJackpotTarget;
        private bool _vmAutoJackpotInReach;
        private bool _vmAutoJackpotWroteMoveGoal;
        private readonly List<AutoAttackCandidate> _vmAutoAttackScratch = new List<AutoAttackCandidate>(32);
        private readonly List<SurfaceMob> _vmAutoAttackMobs = new List<SurfaceMob>(32);
        private int _vmAutoRotationCursor;
        private int _vmLastAutoRotationVersion;
        private object _vmAutoRotationTargetRef;

        private void ClearAutoJackpotTarget()
        {
            _vmAutoJackpotTarget = null;
            _vmAutoJackpotInReach = false;
            if (_vmAutoJackpotWroteMoveGoal)
            {
                _clickMoveGoal = null;
                _vmAutoJackpotWroteMoveGoal = false;
            }
        }

        private JackpotGoblinRuntimeActor GetAutoAttackableJackpot()
        {
            var j = FindJackpotInThisScene();
            if (j == null || !j.Alive || !j.IsTargetable || j.transform == null || !j.gameObject.activeInHierarchy)
                return null;
            if (j.Phase != JackpotGoblinPhase.IdleWaiting && j.Phase != JackpotGoblinPhase.Fleeing)
                return null;
            return j;
        }

        private float ResolveVaelAutoHeroBasicReach(out WeaponBasicAttackProfile profile, out bool isRanged)
        {
            profile = ResolveHeroBasicWeaponProfile();
            isRanged = profile != null && profile.IsRanged;
            return Mathf.Max(3.0f, isRanged ? profile.ReachMeters : 3.6f);
        }

        private bool TryTriggerVmAutoAttackRotationSkill(object targetRef, float targetSurfaceDist)
        {
            if (!AutoAttackToggleState.Enabled
                || _heroUnit == null
                || Session == null
                || _heroUnit.IsOnGlobalCooldown
                || IsVmHeroCastingActive
                || _queuedSkillSlot >= 0
                || (_heroAnim != null && _heroAnim.IsActionCommitted))
            {
                return false;
            }

            if (!ReferenceEquals(_vmAutoRotationTargetRef, targetRef) && !Equals(_vmAutoRotationTargetRef, targetRef))
            {
                _vmAutoRotationTargetRef = targetRef;
                _vmAutoRotationCursor = 0;
            }
            if (_vmLastAutoRotationVersion != AutoAttackSkillRotationState.Version)
            {
                _vmLastAutoRotationVersion = AutoAttackSkillRotationState.Version;
                _vmAutoRotationCursor = 0;
            }

            var config = AutoAttackSkillRotationState.GetFor(Session, _heroUnit);
            if (config == null || config.Count == 0)
                return false;

            var slots = GetLiveSkillSlots();
            int slotIdx = AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(
                config,
                slots,
                s => s != null
                    && s.HasSkill
                    && s.IsUnlocked
                    && !ClassSkillBarAndCooldownSystem.IsTacticalOnly(s)
                    && string.IsNullOrEmpty(ClassSkillBarAndCooldownSystem.WorldUseBlockReason(s, Lang))
                    && _heroUnit.GetEffectiveSkillCooldown(s.SkillId) <= 0.05f
                    && _heroUnit.CurrentMp >= s.MpCost
                    && (_heroUnit.Statuses == null || MapStatusRules.CanUseSkills(_heroUnit.Statuses) || s.IsBasicFreeSkill)
                    && CanPayAndCastSlot(s),
                ref _vmAutoRotationCursor);
            if (slotIdx < 0)
                return false;

            var pickedSlot = slots != null && slotIdx < slots.Count ? slots[slotIdx] : null;
            if (pickedSlot != null && IsSupportSlot(pickedSlot))
            {
                if (!TryStartVmSkillCast(slotIdx, pickedSlot, null, VmBossTargetKind.None, -1, isSupport: true, isFreeCast: false, isAbyssLegacy: false))
                    ExecuteSupportSkill(pickedSlot);
                return true;
            }

            _queuedSkillSlot = slotIdx;
            return true;
        }

        private void TickVaelAutoAttackToggle(float dt, Vector3 feet, bool movingWithKeys, bool keysBlocked)
        {
            object leader = Session != null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
            if (_vmAutoAttackLeaderRef != leader)
            {
                if (_vmAutoAttackLeaderRef != null && AutoAttackToggleState.Enabled)
                {
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    ClearAutoJackpotTarget();
                    _autoHuntChainActive = false;
                }
                _vmAutoRotationCursor = 0;
                _vmAutoRotationTargetRef = null;
                _vmAutoAttackLeaderRef = leader;
            }
            if (!AutoAttackToggleState.Enabled)
            {
                if (_vmAutoAttackWasOn)
                {
                    _vmAutoAttackWasOn = false;
                    _autoHuntChainActive = false;
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    ClearAutoJackpotTarget();
                    _queuedSkillSlot = -1;
                    _vmAutoRotationCursor = 0;
                    _vmAutoRotationTargetRef = null;
                }
                return;
            }
            _vmAutoAttackWasOn = true;
            if (Mode != VmMode.Surface && Mode != VmMode.Arena)
            {
                ClearAutoJackpotTarget();
                return;
            }

            bool manual = movingWithKeys && !_clickedEnemyThisFrame;
            bool paused = AutoAttackToggleRules.UpdatePause(manual, dt, ref _vmAutoAttackIdleSeconds);
            if (manual)
            {
                _autoHuntChainActive = false;
                _clickMoveGoal = null;
                _vmAutoJackpotWroteMoveGoal = false;
                if (AutoAttackToggleRules.ShouldDropTargetOnManualMove(true, _explicitClickedTarget))
                {
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    ClearAutoJackpotTarget();
                    _queuedSkillSlot = -1;
                }
                _explicitClickedTarget = false;
                return;
            }

            bool dead = _heroUnit != null && _heroUnit.CurrentHp <= 0;
            bool canAct = AutoAttackToggleRules.CanAct(true, dead || _hero == null, false, paused, keysBlocked);
            if (!canAct)
            {
                if (_vmAutoJackpotWroteMoveGoal)
                {
                    _clickMoveGoal = null;
                    _vmAutoJackpotWroteMoveGoal = false;
                }
                return;
            }

            // Se mob ou boss já estiver travado (ex.: clique ou revide), abandona alvo automático do goblin.
            if (_lockedTarget != null || _lockedBossKind != VmBossTargetKind.None)
                ClearAutoJackpotTarget();

            JackpotGoblinRuntimeActor activeJackpot = GetAutoAttackableJackpot();
            if (_vmAutoJackpotTarget != null && _vmAutoJackpotTarget != activeJackpot)
                ClearAutoJackpotTarget();

            Vector2 f = new Vector2(feet.x, feet.z);
            bool curOk = false;
            bool curReachable = false;
            float curDist = 0f;
            Transform curBossTf = null;
            if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
            {
                curOk = true;
                curReachable = _explicitClickedTarget
                    || (!IsVmMobUnreachable(_lockedTarget)
                        && AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, _lockedTarget.T.position.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, _lockedTarget.T.position, _hero, _lockedTarget.T));
                curDist = AutoCombatRules.SurfaceDistance(f, new Vector2(_lockedTarget.T.position.x, _lockedTarget.T.position.z), Mathf.Max(0.5f, _lockedTarget.Body));
            }
            else if (_lockedBossKind != VmBossTargetKind.None && IsBossTargetValid(_lockedBossKind, _lockedBossIndex)
                && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, feet, out Vector3 bp, out _, out float br, out _, out Transform bt))
            {
                curOk = true;
                curBossTf = bt;
                Transform bossIgnore = (_lockedBossKind == VmBossTargetKind.CosmicSerpent && World != null && World.SerpentRoot != null)
                    ? World.SerpentRoot
                    : bt;
                curReachable = _explicitClickedTarget
                    || (AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, bp.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, bp, _hero, bossIgnore));
                curDist = AutoCombatRules.SurfaceDistance(f, new Vector2(bp.x, bp.z), br);
            }
            else if (_vmAutoJackpotTarget != null)
            {
                Vector3 gp = _vmAutoJackpotTarget.WorldPosition;
                float gBody = Mathf.Max(0.45f, JackpotBodyRadius);
                curOk = true;
                curReachable = AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, gp.y)
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, gp, _hero, _vmAutoJackpotTarget.transform);
                curDist = AutoCombatRules.SurfaceDistance(f, new Vector2(gp.x, gp.z), gBody);
            }

            // Alvo clicado explicitamente pelo jogador (1x ou 2x): NUNCA soltar por causa da coleira do Auto-Ataque!
            if (_explicitClickedTarget && curOk)
            {
                _autoHuntChainActive = true;
                return;
            }
            if (!curOk) _explicitClickedTarget = false;

            _vmAutoAttackScratch.Clear();
            _vmAutoAttackMobs.Clear();
            VmBossTargetKind candBossKind = VmBossTargetKind.None;
            int candBossIndex = -1;

            bool keepingCurrent = AutoAttackToggleRules.KeepCurrentTarget(curOk, curReachable, curDist);
            if (!keepingCurrent)
            {
                float preDist = AutoAttackToggleRules.AggroRadiusMeters + 0.5f;
                for (int i = 0; i < SurfaceMobs.Count; i++)
                {
                    var m = SurfaceMobs[i];
                    bool ok = m != null && m.Alive && m.T != null && m.T.gameObject.activeInHierarchy;
                    bool reachable = false;
                    if (ok && !IsVmMobUnreachable(m))
                    {
                        float sd = AutoCombatRules.SurfaceDistance(f, new Vector2(m.T.position.x, m.T.position.z), Mathf.Max(0.5f, m.Body));
                        if (sd <= preDist && AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, m.T.position.y))
                            reachable = CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, m.T.position, _hero, m.T);
                    }
                    _vmAutoAttackMobs.Add(m);
                    _vmAutoAttackScratch.Add(new AutoAttackCandidate(
                        _vmAutoAttackMobs.Count - 1,
                        ok ? m.T.position.x : 0f,
                        ok ? m.T.position.z : 0f,
                        ok ? Mathf.Max(0.5f, m.Body) : 0f,
                        ok,
                        reachable: reachable,
                        engaged: ok && m.Aggro,
                        passiveNeutral: false,
                        isPriorityTarget: false));
                }

                if (activeJackpot != null)
                {
                    Vector3 gp = activeJackpot.WorldPosition;
                    float gBody = Mathf.Max(0.45f, JackpotBodyRadius);
                    float gDist = AutoCombatRules.SurfaceDistance(f, new Vector2(gp.x, gp.z), gBody);
                    bool gReachable = gDist <= preDist
                        && AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, gp.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, gp, _hero, activeJackpot.transform);
                    _vmAutoAttackScratch.Add(new AutoAttackCandidate(
                        VmAutoJackpotCandidateIndex,
                        gp.x, gp.z, gBody,
                        targetable: true,
                        reachable: gReachable,
                        engaged: false,
                        passiveNeutral: false,
                        isPriorityTarget: true));
                }

                if (FindAutoBossTarget(feet, AutoAttackToggleRules.AggroRadiusMeters, out var bk, out int bi, out _)
                    && TryGetBossTargetInfo(bk, bi, feet, out Vector3 bpos, out _, out float brad, out _, out _))
                {
                    candBossKind = bk;
                    candBossIndex = bi;
                    _vmAutoAttackScratch.Add(new AutoAttackCandidate(
                        VmAutoBossCandidateIndex,
                        bpos.x, bpos.z, brad,
                        targetable: true,
                        reachable: true,
                        engaged: true,
                        passiveNeutral: false,
                        isPriorityTarget: false));
                }
            }

            var decision = AutoAttackToggleRules.Decide(true, curOk, curReachable, curDist, f.x, f.y, _vmAutoAttackScratch, out int pick);
            if (decision == AutoAttackDecision.KeepTarget)
            {
                if (_vmAutoJackpotTarget != null)
                {
                    _autoHuntChainActive = false;
                    TickAutoJackpotEngage(_vmAutoJackpotTarget, feet);
                }
                else
                {
                    _autoHuntChainActive = true;
                    if ((_lockedTarget != null || _lockedBossKind != VmBossTargetKind.None) && curDist <= 8.5f)
                    {
                        object targetRef = _lockedTarget != null
                            ? (object)_lockedTarget
                            : (curBossTf != null ? (object)curBossTf : _lockedBossKind);
                        TryTriggerVmAutoAttackRotationSkill(targetRef, curDist);
                    }
                }
                return;
            }

            if (decision == AutoAttackDecision.Acquire)
            {
                if (pick == VmAutoJackpotCandidateIndex && activeJackpot != null)
                {
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    _vmAutoJackpotTarget = activeJackpot;
                    _vmAutoJackpotInReach = false;
                    _queuedSkillSlot = -1;
                    _autoHuntChainActive = false;
                    _explicitClickedTarget = false;
                    TickAutoJackpotEngage(activeJackpot, feet);
                    return;
                }
                if (pick == VmAutoBossCandidateIndex && candBossKind != VmBossTargetKind.None)
                {
                    _lockedTarget = null;
                    ClearAutoJackpotTarget();
                    _lockedBossKind = candBossKind;
                    _lockedBossIndex = candBossIndex;
                    _queuedSkillSlot = -1;
                    _autoHuntChainActive = true;
                    _explicitClickedTarget = false;
                    _clickMoveGoal = null;
                    return;
                }
                if (pick >= 0 && pick < _vmAutoAttackMobs.Count)
                {
                    _lockedTarget = _vmAutoAttackMobs[pick];
                    ClearLockedBossTarget();
                    ClearAutoJackpotTarget();
                    _queuedSkillSlot = -1;
                    _autoHuntChainActive = true;
                    _explicitClickedTarget = false;
                    _clickMoveGoal = null;
                    return;
                }
            }

            if (_lockedTarget != null || _lockedBossKind != VmBossTargetKind.None || _vmAutoJackpotTarget != null)
            {
                _lockedTarget = null;
                ClearLockedBossTarget();
                ClearAutoJackpotTarget();
                _explicitClickedTarget = false;
                _queuedSkillSlot = -1;
            }
        }

        private void TickAutoJackpotEngage(JackpotGoblinRuntimeActor goblin, Vector3 feet)
        {
            if (goblin == null || _hero == null)
            {
                ClearAutoJackpotTarget();
                return;
            }

            Vector3 gp = goblin.WorldPosition;
            float gBody = Mathf.Max(0.45f, JackpotBodyRadius);
            float strikeReach = ResolveVaelAutoHeroBasicReach(out var profile, out bool isRanged);
            bool inReach = AutoCombatRules.InReach(new Vector2(feet.x, feet.z), new Vector2(gp.x, gp.z), gBody, strikeReach, _vmAutoJackpotInReach);
            bool hasLos = AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, gp.y)
                && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, gp, _hero, goblin.transform);
            if (inReach && !hasLos) inReach = false;
            _vmAutoJackpotInReach = inReach;

            var act = AutoCombatRules.Decide(targetable: true, heroRooted: RootSnared, inReach: inReach);
            if (act == AutoCombatAction.Hold)
            {
                if (_vmAutoJackpotWroteMoveGoal)
                {
                    _clickMoveGoal = null;
                    _vmAutoJackpotWroteMoveGoal = false;
                }
                return;
            }

            if (act == AutoCombatAction.Approach)
            {
                Vector3 dir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                    feet, gp, 2.2f, ref _heroDetourSide,
                    pt => IsHeroInAcid(pt) || VaelMoraLayout.IsChasm(new VmVec2(pt.x, pt.z)),
                    _hero, goblin.transform);
                if (dir.sqrMagnitude > 0.001f)
                {
                    _clickMoveGoal = feet + dir.normalized * 2.2f;
                    _vmAutoJackpotWroteMoveGoal = true;
                }
                return;
            }

            if (_vmAutoJackpotWroteMoveGoal)
            {
                _clickMoveGoal = null;
                _vmAutoJackpotWroteMoveGoal = false;
            }

            Vector3 face = Flat(gp - feet);
            if (face.sqrMagnitude > 0.001f && (_heroAnim == null || !_heroAnim.IsActionCommitted))
                _hero.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);

            if (IsVmHeroCastingActive || (_heroAnim != null && _heroAnim.IsActionCommitted) || _atkCd > 0f)
                return;

            StartAutoJackpotBasicStrike(goblin, profile, isRanged, strikeReach, gBody);
        }

        private void StartAutoJackpotBasicStrike(
            JackpotGoblinRuntimeActor goblin,
            WeaponBasicAttackProfile profile,
            bool isRanged,
            float strikeReach,
            float gBody)
        {
            float basicInterval = HeroBasicAttackInterval;
            _atkCd = basicInterval;
            float safeWin = CombatFluidityRules.ComputeSafeComboWindowSeconds(basicInterval, 1.45f);
            bool chained = _sinceLastBasic <= safeWin && _comboStep >= 0;
            _comboStep = AttackTimingRules.NextComboStep(_comboStep, _sinceLastBasic, basicInterval, AttackTimingRules.BasicAttackChainLength);
            _sinceLastBasic = 0f;
            _comboWindowT = safeWin;
            bool finisher = AttackTimingRules.IsFourHitFinisher(_comboStep);
            string tag = "basic_" + (_comboStep + 1);
            LastCastSkillId = tag;

            Vector3 gp = goblin.WorldPosition;
            var tempo = profile != null ? AttackTimingRules.TempoFor(profile.WeaponKind) : AttackTempoClass.Standard;
            float impact = AttackTimingRules.ImpactSecondsFor(basicInterval, LightCooldown, tempo, finisher);
            if (_heroAnim != null)
            {
                _heroAnim.SyncBasicVisualComboStep(_comboStep - 1, AttackTimingRules.BasicAttackChainLength);
                string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, _comboStep, profile, out var st, _heroUnit?.EquippedWeaponId);
                float blend = chained ? HeroAnimationController.IntraComboBlendSeconds : HeroAnimationController.StrikeBlendSeconds;
                var info = _heroAnim.PlayCycleAction(clip, st, impact, basicInterval, tag, gp, blend);
                if (info.Valid) impact = info.ImpactSeconds;
            }
            if (!isRanged && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId))
            {
                _heroWeapon?.TriggerVolumetricFlameSwing(SamuraiFlameBladeRules.ResolveForBasicStrike(_comboStep), impact + 0.22f);
            }
            else
            {
                Color? trailTint = profile != null && isRanged ? new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB) : (Color?)null;
                _heroWeapon?.TriggerWeaponSwingTrail(impact + 0.16f, trailTint, finisher ? 1.22f : 1.0f);
            }

            float power = AttackTimingRules.FourHitComboPowerMultiplier(_comboStep);
            int capturedStep = _comboStep;
            _vmPendingHits.Add(new VmPendingHit
            {
                Timer = impact,
                Apply = () =>
                {
                    if (Mode == VmMode.Dead || _hero == null || goblin == null || !goblin.Alive || !goblin.IsTargetable)
                        return;

                    if (isRanged && profile != null)
                    {
                        var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                        if (runner != null)
                        {
                            Vector3 liveAim = goblin.WorldPosition + Vector3.up * (goblin.VisualHeightMeters * 0.55f);
                            runner.LaunchWeaponBurst(
                                profile,
                                useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, _heroWeapon, _heroAnim, profile, liveAim, useOffHand),
                                liveAim,
                                () => goblin != null && goblin.Alive && goblin.IsTargetable ? goblin.WorldPosition + Vector3.up * (goblin.VisualHeightMeters * 0.55f) : (Vector3?)null,
                                (shotIdx, totalShots, _) =>
                                {
                                    if (Mode == VmMode.Dead || _hero == null || goblin == null || !goblin.Alive || !goblin.IsTargetable)
                                        return;
                                    Vector3 shotFeet = _hero.position - Vector3.up * _heroFoot;
                                    float shotDist = AutoCombatRules.SurfaceDistance(new Vector2(shotFeet.x, shotFeet.z), new Vector2(goblin.WorldPosition.x, goblin.WorldPosition.z), gBody);
                                    if (shotDist > strikeReach + 4.5f || !AutoAttackToggleRules.HasVerticalDeltaOk(shotFeet.y, goblin.WorldPosition.y))
                                        return;
                                    float shotPower = totalShots > 1 ? power * (1.12f / totalShots) : power;
                                    bool shotHeavy = finisher && shotIdx == totalShots - 1;
                                    if (TryDamageJackpotFromHero(g => g == goblin, shotPower, shotHeavy))
                                        _audio?.Play(_audio.Impact, shotHeavy ? 0.9f : 0.65f, _lastHitWasCrit ? 1.15f : 1.0f);
                                },
                                capturedStep);
                            return;
                        }
                    }

                    Vector3 hitFeet = _hero.position - Vector3.up * _heroFoot;
                    float hitDist = AutoCombatRules.SurfaceDistance(new Vector2(hitFeet.x, hitFeet.z), new Vector2(goblin.WorldPosition.x, goblin.WorldPosition.z), gBody);
                    if (hitDist > strikeReach + AutoCombatRules.ReachHysteresisMeters) return;
                    if (!AutoAttackToggleRules.HasVerticalDeltaOk(hitFeet.y, goblin.WorldPosition.y)) return;
                    if (TryDamageJackpotFromHero(g => g == goblin, power, finisher))
                        _audio?.Play(_audio.Impact, finisher ? 0.9f : 0.65f, _lastHitWasCrit ? 1.15f : 1.0f);
                }
            });
        }
    }
}
