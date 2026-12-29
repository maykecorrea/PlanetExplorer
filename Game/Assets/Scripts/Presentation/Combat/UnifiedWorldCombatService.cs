using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Serviço unificado e agnóstico de cena para combate em tempo real das Fases 3–6
    /// (Ferrum-IX, Nó-Zero, Miragem de Vidro e Selva Venenosa de Vyr):
    ///  • Paridade completa com Khar-Dûn / Vael-Mora: SkillDeliveryRules (suporte/cura/buff com 0 inimigos!),
    ///    SkillCastRules (Casting Time + PlayerCastBarHud + CastAnim Channel/Release + pushback + cancelamento),
    ///    HeroAnimationController (combo de 3 golpes + skills por classe), SkillWorldVfx (24+ arquétipos),
    ///    AetherMagicArtEffect3DController, MapStatusRules, CombatFluidityEngine, SkillHotbarInput,
    ///    EnemyRespawnRules, LevelGapRewardPolicy, ProgressionBalanceCurve (spillover FFT único + CrystalDust)
    ///    e WorldLootDropManager (drops 3D físicos no chão).
    /// </summary>
    public sealed class UnifiedWorldCombatService
    {
        private readonly IWorldCombatHost _host;
        private readonly CombatFluidityEngine _fluidity = new CombatFluidityEngine();
        private readonly System.Random _rng;
        private readonly List<IWorldCombatTarget> _targetBuffer = new List<IWorldCombatTarget>(32);
        private readonly List<GameObject> _activeTelegraphs = new List<GameObject>(16);

        private ActiveCastState _activeCast;
        private ClassSkillBarSlotData _activeCastSlot;
        private IWorldCombatTarget _activeCastTarget;
        private bool _activeCastMoveHeldAtStart;
        private bool _heroTookHitDuringCast;

        private int _comboStep;
        private float _sinceLastBasic = 99f;
        private float _basicCooldown;
        private float _regenAcc;
        private System.Func<int, bool> _hotbarCallback;

        private bool _combatBanterTriggered;
        private float _combatIdleSeconds;
        private bool _lowHpBanterArmed = true;
        private string _lastHeroUnitId;
        private int _lastHeroHp = -1;
        private int _lastHeroPotionBuffCount;
        private float _lastHeroPotionBuffSumSeconds;
        private float _healSkillSuppressionSeconds;

        private readonly List<IWorldCombatTarget> _specterTargetList = new List<IWorldCombatTarget>(32);
        private readonly List<IWorldCombatTarget> _specterSplashBuffer = new List<IWorldCombatTarget>(32);
        private readonly Dictionary<IWorldCombatTarget, int> _specterTargetIds = new Dictionary<IWorldCombatTarget, int>(32);
        private readonly Dictionary<int, IWorldCombatTarget> _specterTargetsById = new Dictionary<int, IWorldCombatTarget>(32);
        private int _nextSpecterTargetId = 1;
        private VoidSpecterSummonDirector _specterDirector;
        private VoidSpecterHostAdapter _specterAdapter;
        private Vector3 _lastSpecterHeroPos;
        private bool _hasSpecterHeroPos;
        private float _specterIdleSeconds;

        public CombatFluidityEngine Fluidity => _fluidity;
        public bool IsCastingActive => _activeCast != null && _activeCast.IsActive;
        public float BasicAttackCooldown => _basicCooldown;
        public float CurrentCastMoveSpeedMultiplier =>
            IsCastingActive && _activeCast.Spec != null
                ? SkillCastRules.ResolveMovementSpeedMultiplier(_activeCast.Spec.MovementMode)
                : 1f;

        public UnifiedWorldCombatService(IWorldCombatHost host, int rngSeed = 4099)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _rng = new System.Random(rngSeed);
            _hotbarCallback = TryCastHeroSkillSlot;
            SkillHotbarInput.Register(_hotbarCallback);
        }

        public void Dispose()
        {
            CancelActiveCast("dispose", silent: true);
            ClearActiveTelegraphs();
            ClearVoidSpecters(playDismissVfx: false);
            _specterDirector = null;
            _specterAdapter = null;
            if (_hotbarCallback != null)
            {
                SkillHotbarInput.Unregister(_hotbarCallback);
                _hotbarCallback = null;
            }
        }

        public void NotifyHeroDamaged()
        {
            _fluidity.RegisterHeroDamaged();
            if (IsCastingActive) _heroTookHitDuringCast = true;
            NotifyCombatEngagementActive();
            CheckHeroLowHpBanter();
        }

        /// <summary>Notifica o diretor de banter vivo que o jogador consumiu uma poção durante o combate/exploração.</summary>
        public void NotifyPotionUsed()
        {
            if (_host == null || _host.IsDeathRewinding) return;
            CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.PotionUsed, _host);
        }

        /// <summary>Notifica o diretor de banter vivo sobre o início de um confronto (ou horda brutal).</summary>
        public void NotifyCombatStart(bool isBrutalHorde = false)
        {
            if (_host == null || _host.IsDeathRewinding) return;
            _combatBanterTriggered = true;
            _combatIdleSeconds = 0f;
            CrewLiveBanterDirector.NotifyEvent(
                isBrutalHorde ? CrewLiveBanterEvent.BrutalHordeStart : CrewLiveBanterEvent.CombatStart,
                _host);
        }

        public void Tick(float dt, bool allowHotbarInput = true)
        {
            if (dt <= 0f || _host == null) return;

            _fluidity.Tick(dt);
            _sinceLastBasic += dt;
            if (_healSkillSuppressionSeconds > 0f)
                _healSkillSuppressionSeconds = Mathf.Max(0f, _healSkillSuppressionSeconds - dt);

            if (_combatBanterTriggered)
            {
                _combatIdleSeconds += dt;
                if (_combatIdleSeconds >= 12f)
                {
                    _combatBanterTriggered = false;
                    _combatIdleSeconds = 0f;
                }
            }

            if (_basicCooldown > 0f)
            {
                float haste = _host.HeroUnit?.Statuses != null ? MapStatusRules.MoveSpeedMultiplier(_host.HeroUnit.Statuses) : 1f;
                _basicCooldown = CombatFluidityRules.TickBasicCooldownWithHasteMultiplier(_basicCooldown, dt, haste);
            }

            TickSquadCooldownsAndStatuses(dt);
            TickActiveCast(dt);
            MonitorHeroPotionAndLowHpBanter();

            if (_host.IsDeathRewinding)
            {
                ClearVoidSpecters(playDismissVfx: false);
            }
            else if (_specterDirector != null)
            {
                if (_specterDirector.ActiveCount > 0 && _host.HeroTransform != null)
                {
                    _specterIdleSeconds = 0f;
                    Vector3 curHeroPos = _host.HeroTransform.position;
                    if (_hasSpecterHeroPos && (curHeroPos - _lastSpecterHeroPos).sqrMagnitude > 35f * 35f)
                    {
                        ClearVoidSpecters(playDismissVfx: false);
                    }
                    else
                    {
                        _lastSpecterHeroPos = curHeroPos;
                        _hasSpecterHeroPos = true;
                    }
                }
                else
                {
                    _hasSpecterHeroPos = false;
                    if (_specterDirector.ActiveCount == 0 && (_specterTargetIds.Count > 0 || _specterTargetsById.Count > 0))
                    {
                        _specterIdleSeconds += dt;
                        if (_specterIdleSeconds >= 1.5f)
                        {
                            _specterTargetList.Clear();
                            _specterTargetIds.Clear();
                            _specterTargetsById.Clear();
                            _nextSpecterTargetId = 1;
                            _specterIdleSeconds = 0f;
                        }
                    }
                    else
                    {
                        _specterIdleSeconds = 0f;
                    }
                }

                if (!IsSpecterTickPausedOrDead())
                    _specterDirector.Tick(dt, BuildSpecterHostAdapter());
            }

            if (allowHotbarInput && !UIInputBlocker.AreGameplayKeysBlocked && !_host.IsDeathRewinding)
            {
                int slot = SkillHotbarInput.TryReadPressedSlot();
                if (slot >= 0) TryCastHeroSkillSlot(slot);
            }
        }

        private void TickSquadCooldownsAndStatuses(float dt)
        {
            var session = _host.Session;
            var squad = session?.PlayerSquad;
            if (squad == null) return;
            bool paused = _host.IsDeathRewinding;
            float mpDt = paused ? 0f : dt;

            for (int uIdx = 0; uIdx < squad.Count; uIdx++)
            {
                var u = squad[uIdx];
                if (u == null) continue;
                u.TickGlobalCooldown(dt);
                u.TickPassiveManaRegen(mpDt);
                if (u.SkillCooldowns != null)
                {
                    for (int i = u.SkillCooldowns.Count - 1; i >= 0; i--)
                    {
                        u.SkillCooldowns[i].RemainingSeconds -= dt;
                        if (u.SkillCooldowns[i].RemainingSeconds <= 0f)
                            u.SkillCooldowns.RemoveAt(i);
                    }
                }
                if (u.Statuses != null && u.Statuses.Count > 0)
                {
                    bool hasRegen = false;
                    for (int i = u.Statuses.Count - 1; i >= 0; i--)
                    {
                        u.Statuses[i].RemainingSeconds -= dt;
                        if (u.Statuses[i].Type == StatusEffectType.Regen) hasRegen = true;
                        if (u.Statuses[i].RemainingSeconds <= 0f) u.Statuses.RemoveAt(i);
                    }
                    if (hasRegen && !paused)
                    {
                        _regenAcc += dt;
                        if (_regenAcc >= 1.5f)
                        {
                            _regenAcc = 0f;
                            int heal = Mathf.Max(1, Mathf.RoundToInt(u.MaxHp * 0.04f));
                            u.CurrentHp = Mathf.Min(u.MaxHp, u.CurrentHp + heal);
                            if (uIdx == 0 && _host.HeroTransform != null)
                                FloatingDamageNumberSystem.Spawn(_host.HeroTransform.position + Vector3.up * 1.5f, heal, DamagePopupKind.Heal);
                        }
                    }
                }
            }
            PotionBuffSystem.TickPotionBuffs(squad, dt);
        }

        public static bool IsSupportOrSelfSkill(ClassSkillBarSlotData s)
        {
            if (s == null) return false;
            if (VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId)) return true;
            return s.IsHeal || (s.IsSelfOrPartyBuff && !SkillDeliveryRules.IsOffensiveDespiteBuffFlag(s.IsHeal, s.IsSelfOrPartyBuff, s.Description, s.SkillId));
        }

        /// <summary>
        /// Conjura a habilidade do slot [0..7]:
        ///  1) Suporte/Cura/Buff e Áreas em volta de si funcionam com ZERO inimigos presentes (sem early-return de target == null!);
        ///  2) Habilidades com Casting Time entram na máquina <see cref="SkillCastRules"/> (MP/CD cobrados só em Completed);
        ///  3) Habilidades instantâneas executam imediatamente com animação, VFX de 24 arquétipos e status reais.
        /// </summary>
        public bool TryCastHeroSkillSlot(int slotIndex)
        {
            if (_host == null || _host.IsDeathRewinding || IsCastingActive) return false;
            var hero = _host.HeroUnit;
            if (hero == null || hero.IsOnGlobalCooldown) return false;

            var slots = _host.Session?.GetActiveHeroSkillBarSlots(hero);
            if (slots == null || slotIndex < 0 || slotIndex >= slots.Count) return false;
            var s = slots[slotIndex];
            if (s == null || !s.HasSkill || !s.IsUnlocked || string.IsNullOrEmpty(s.SkillId)) return false;

            if (hero.GetEffectiveSkillCooldown(s.SkillId) > 0.05f) return false;
            if (hero.Statuses != null && !MapStatusRules.CanUseSkills(hero.Statuses) && !s.IsBasicFreeSkill)
            {
                _host.ShowCombatToast(_host.IsEnglish ? "Silenced — basic attacks only!" : "Silenciado — apenas ataques básicos!", 1.5f);
                return false;
            }
            if (hero.CurrentMp < s.MpCost)
            {
                _host.ShowCombatToast(_host.IsEnglish ? $"Not enough MP for {s.DisplayName}!" : $"MP insuficiente para {s.DisplayName}!", 1.6f);
                return false;
            }
            if (SkillCastRules.HasHardCcInterruptingCast(hero)) return false;

            bool isSupport = IsSupportOrSelfSkill(s);
            var deliverySpec = SkillDeliveryRules.ForSlot(s);
            bool allowNoTarget = s.IsHeal
                || isSupport
                || deliverySpec.Type == SkillDeliveryType.AreaAroundSelf
                || deliverySpec.Type == SkillDeliveryType.GroundTarget;

            IWorldCombatTarget target = null;
            float range = Mathf.Max(4.5f, deliverySpec.RangeMeters > 0.5f ? deliverySpec.RangeMeters : 14f);
            _host.TryGetCurrentCombatTarget(range, out target);
            target = PreferCloserJackpot(target, range);

            if (!allowNoTarget)
            {
                if (target == null || !target.Alive)
                {
                    _host.ShowCombatToast(_host.IsEnglish ? $"No target in range for {s.DisplayName}." : $"Nenhum alvo ao alcance para {s.DisplayName}.", 1.4f);
                    return false;
                }
                if (_host.HeroTransform != null
                    && !CombatLineOfSightAndDetour.HasCombatLineOfSight(_host.HeroTransform.position, target.WorldPosition, _host.HeroTransform, target.Transform))
                {
                    _host.ShowCombatToast(_host.IsEnglish ? "Target blocked by wall!" : "Alvo bloqueado por parede!", 1.4f);
                    return false;
                }
            }

            string deliveryKind = SkillCastRules.InferDeliveryKind(s.SkillId, s.Description, s.RangeMax, s.IsHeal, s.IsSelfOrPartyBuff, s.IsAreaOfEffect);
            var castSpec = SkillCastRules.ResolveSpec(s.SkillId, s.RequiredLevel, s.MpCost, deliveryKind);
            float effectiveCast = SkillCastRules.ComputeEffectiveCastSeconds(hero, castSpec.BaseCastSeconds);

            if (castSpec.BaseCastSeconds > 0f && effectiveCast > 0f)
            {
                BeginSkillCast(s, castSpec, target);
                return true;
            }

            CommitInstantSkillResources(hero, s);
            DispatchSkillPayload(s, target, isSupport, deliverySpec);
            return true;
        }

        private void BeginSkillCast(ClassSkillBarSlotData s, SkillCastSpec spec, IWorldCombatTarget target)
        {
            var hero = _host.HeroUnit;
            _activeCast = SkillCastRules.BeginCast(spec, hero, releaseDurationSeconds: 0f);
            _activeCastSlot = s;
            _activeCastTarget = target;
            _activeCastMoveHeldAtStart = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.04f;
            _heroTookHitDuringCast = false;

            SkillVfxLayers.NoteSkillElement(s.SkillId, s.Element);
            SkillVfxLayers.NoteSkillArchetype(s.SkillId, SkillVfxArchetypeCatalog.ResolveForSkill(s.SkillId, s.Element, s.IsHeal, s.IsSelfOrPartyBuff));

            var vfxLayers = ResolveHeroVfxLayers();
            float circleR = s.IsAreaOfEffect ? Mathf.Clamp(SkillDeliveryRules.ForSlot(s).VisualRadiusMeters, 1.4f, 4.2f) : 1.5f;
            vfxLayers?.StartCastChannelLoop(s.SkillId, spec.CastAnimationSchool, s.Element, _activeCast.TotalCastSeconds, circleR);
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(hero?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                ResolveHeroWeaponCtrl()?.IgniteWeaponFlame(
                    flamePal,
                    SamuraiFlameBladeRules.ComputePreCastIgniteDuration(flamePal, _activeCast.TotalCastSeconds),
                    isPreCastCharge: true);
            }
            _host.CastBarHud?.BeginCastDisplay(_activeCast, s.DisplayName, s.OwnerClassId);

            Vector3 heroPos = _host.HeroTransform != null ? _host.HeroTransform.position : Vector3.zero;
            SfxBus.RaiseCastStart(s.SkillId, spec.CastAnimationSchool, heroPos, _activeCast.TotalCastSeconds);
            _host.HeroAnimator?.PlayCastChannelLoop(s.SkillId, spec.CastAnimationSchool, ResolveHeroIsFemale());
        }

        private CharacterWeaponAttachmentController ResolveHeroWeaponCtrl()
        {
            var tf = _host != null ? _host.HeroTransform : null;
            return tf != null ? (tf.GetComponent<CharacterWeaponAttachmentController>() ?? tf.GetComponentInChildren<CharacterWeaponAttachmentController>(true)) : null;
        }

        private void TickActiveCast(float dt)
        {
            if (_activeCast == null || !_activeCast.IsActive) return;
            var hero = _host.HeroUnit;
            if (hero == null || _host.IsDeathRewinding || hero.CurrentHp <= 0)
            {
                CancelActiveCast("aborted", silent: true);
                return;
            }

            var gp = Gamepad.current;
            bool explicitCancel = GameInputBindings.WasPressed(GameInputAction.Cancel)
                || (gp != null && gp.buttonEast.wasPressedThisFrame);
            if (explicitCancel)
            {
                CancelActiveCast("cancel", silent: false);
                return;
            }

            Vector2 moveVec = UIInputBlocker.AreGameplayKeysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool hasMoveInput = moveVec.sqrMagnitude > 0.04f;
            if (!hasMoveInput) _activeCastMoveHeldAtStart = false;
            bool jumpPressed = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.WasJumpPressed();
            bool moved = jumpPressed || (hasMoveInput && (!_activeCastMoveHeldAtStart || _activeCast.ElapsedSeconds >= 0.14f));

            bool hardCc = SkillCastRules.HasHardCcInterruptingCast(hero);
            bool tookHit = _heroTookHitDuringCast;
            _heroTookHitDuringCast = false;

            int prevPb = _activeCast.PushbacksApplied;
            SkillCastRules.TryAdvanceCast(_activeCast, dt, moved, hardCc, tookHit, out CastStatePhase nextPhase);

            if (_activeCast.PushbacksApplied > prevPb)
            {
                float pbSec = _activeCast.Spec != null ? _activeCast.Spec.PushbackPerHitSeconds : SkillCastRules.DefaultPushbackSeconds;
                _host.CastBarHud?.NotifyPushback(pbSec, _activeCast.PushbacksApplied);
            }

            switch (nextPhase)
            {
                case CastStatePhase.Channeling:
                case CastStatePhase.Releasing:
                    _host.CastBarHud?.UpdateCastDisplay(_activeCast);
                    ResolveHeroVfxLayers()?.UpdateCastChannelLoop(_activeCast.Progress01, dt);
                    break;
                case CastStatePhase.Interrupted:
                    CancelActiveCast(_activeCast.CancelReason, silent: false);
                    break;
                case CastStatePhase.Completed:
                    CompleteAndDispatchCast();
                    break;
            }
        }

        private void CompleteAndDispatchCast()
        {
            var slot = _activeCastSlot;
            var cast = _activeCast;
            var target = _activeCastTarget;
            var hero = _host.HeroUnit;

            if (slot == null || cast == null || hero == null)
            {
                CancelActiveCast("aborted", silent: true);
                return;
            }

            bool committedOk = SkillCastRules.TryCommitCastCompletionResources(
                hero, cast, slot.MpCost, slot.CooldownTotalSeconds, triggerGlobalCooldown: true);
            if (!committedOk)
            {
                CancelActiveCast("insufficient_mp", silent: false);
                _host.ShowCombatToast(_host.IsEnglish ? $"Not enough MP for {slot.DisplayName}!" : $"MP insuficiente para {slot.DisplayName}!", 1.5f);
                return;
            }

            string school = cast.Spec != null ? cast.Spec.CastAnimationSchool : "";
            Vector3 heroPos = _host.HeroTransform != null ? _host.HeroTransform.position : Vector3.zero;
            SfxBus.RaiseCastRelease(slot.SkillId, school, heroPos);
            _host.CastBarHud?.CompleteCastDisplay();
            ResolveHeroVfxLayers()?.CompleteCastChannelLoop();
            _host.HeroAnimator?.PlayCastRelease(slot.SkillId, school, ResolveHeroIsFemale());

            _activeCast = null;
            _activeCastSlot = null;
            _activeCastTarget = null;
            _activeCastMoveHeldAtStart = false;
            _heroTookHitDuringCast = false;

            bool isSupport = IsSupportOrSelfSkill(slot);
            var deliverySpec = SkillDeliveryRules.ForSlot(slot);
            if (!isSupport && (target == null || !target.Alive))
                _host.TryGetCurrentCombatTarget(Mathf.Max(6f, deliverySpec.RangeMeters), out target);
            if (!isSupport)
                target = PreferCloserJackpot(target, Mathf.Max(6f, deliverySpec.RangeMeters));

            DispatchSkillPayload(slot, target, isSupport, deliverySpec);
        }

        public void CancelActiveCast(string reason, bool silent = false)
        {
            if (_activeCast == null) return;
            string sid = _activeCastSlot != null ? _activeCastSlot.SkillId : _activeCast.SkillId;
            string school = _activeCast.Spec != null ? _activeCast.Spec.CastAnimationSchool : "";
            if (_activeCast.IsActive)
                SkillCastRules.TryCancelCast(_activeCast, reason ?? "cancel", out _);
            if (!silent)
            {
                Vector3 pos = _host.HeroTransform != null ? _host.HeroTransform.position : Vector3.zero;
                SfxBus.RaiseCastInterrupt(sid ?? "", school, pos, reason ?? "");
                _host.CastBarHud?.InterruptCastDisplay(reason ?? "");
            }
            else
            {
                _host.CastBarHud?.Hide();
            }
            ResolveHeroVfxLayers()?.CancelCastChannelLoop();
            ResolveHeroWeaponCtrl()?.ExtinguishWeaponFlame(0.20f);
            _host.HeroAnimator?.CancelCastAnimation();
            _activeCast = null;
            _activeCastSlot = null;
            _activeCastTarget = null;
            _activeCastMoveHeldAtStart = false;
            _heroTookHitDuringCast = false;
        }

        private void CommitInstantSkillResources(CombatUnitState hero, ClassSkillBarSlotData s)
        {
            hero.CurrentMp = Mathf.Max(0, hero.CurrentMp - s.MpCost);
            float cd = Mathf.Max(0.5f, s.CooldownTotalSeconds);
            hero.SetSkillCooldown(s.SkillId, cd);
            hero.TriggerGlobalCooldown();
        }

        private void DispatchSkillPayload(ClassSkillBarSlotData s, IWorldCombatTarget target, bool isSupport, SkillDeliverySpec spec)
        {
            var hero = _host.HeroUnit;
            var heroTf = _host.HeroTransform;
            Vector3 heroPos = heroTf != null ? heroTf.position : Vector3.zero;
            Vector3 aimPos = target != null && target.Alive ? target.WorldPosition : heroPos + (heroTf != null ? heroTf.forward * 3.5f : Vector3.forward * 3.5f);

            _fluidity.RegisterSkillCast(s.SkillId, s.CooldownTotalSeconds >= 60f, cancelledRecovery: false);
            _basicCooldown = CombatFluidityRules.ComputePostSkillBasicCooldown(AttackSpeedRules.IntervalSeconds(hero), _fluidity.Flow01);
            if (!s.IsBasicFreeSkill) _host.Session?.NotifyWorldSkillCast(1);

            if (_host.HeroAnimator != null)
            {
                string spellClip = _host.HeroAnimator.ResolveArcanaSpellClipForSkill(s.SkillId, out _);
                var chor = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
                string clip = !string.IsNullOrEmpty(spellClip) && HeroAnimationController.LoadClipByResourceName(spellClip) != null
                    ? spellClip
                    : (chor != null && !string.IsNullOrEmpty(chor.AnimationClip) ? chor.AnimationClip : _host.HeroAnimator.ActiveProfile?.CastDefaultClip);
                if (!string.IsNullOrEmpty(clip))
                    _host.HeroAnimator.PlayTimedAction(clip, HeroMotionState.MagicCast1, 0.34f, s.SkillId, isSupport ? (Vector3?)null : aimPos, _fluidity.ComputeAnimBlendSeconds(), 0.8f, 2.2f, 1.0f);
            }

            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(hero?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                ResolveHeroWeaponCtrl()?.TriggerVolumetricFlameSwing(flamePal, 0.56f);
                if (Application.isPlaying)
                    PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(
                        flamePal, heroPos, isSupport ? (heroPos + (heroTf != null ? heroTf.forward * 3f : Vector3.forward * 3f)) : aimPos,
                        Mathf.Max(2.5f, spec.VisualRadiusMeters));
            }

            bool isVoidSpecterSummon = VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId);

            if (!isVoidSpecterSummon && Application.isPlaying && _host.CoroutineHost != null)
            {
                bool isAsc = hero != null && hero.IsSkillTranscended(s.SkillId);
                PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(
                    s.SkillId, heroPos, isSupport ? heroPos : aimPos, null, isAsc);
                AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, heroPos + Vector3.up, isSupport ? heroPos + Vector3.up : aimPos + Vector3.up * 0.9f, _host.CoroutineHost, isSupport ? heroTf : null);
                SpawnArchetypeVfx(s, isSupport ? heroPos : aimPos, isSupport ? 2.4f : Mathf.Max(2.2f, spec.VisualRadiusMeters), isAsc ? 1.38f : 1.05f);
            }

            if (!isVoidSpecterSummon && s.InflictsStatus != StatusEffectType.None && MapStatusRules.IsPositive(s.InflictsStatus) && MapStatusRules.IsSupportedOnMap(s.InflictsStatus))
                ApplyPartyPositiveStatus(s.SkillId, s.InflictsStatus);

            if (isSupport)
            {
                if (isVoidSpecterSummon)
                {
                    float dur = VoidSpecterSummonRules.ResolveDurationForUnit(hero, s.SkillId);
                    float effPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(hero, s.PowerMultiplier, s.SkillId);
                    bool isAsc = hero != null && hero.IsSkillTranscended(s.SkillId);
                    Vector3 spawnPos = ResolveWalkableSpecterSpawnPos(heroPos, heroTf);

                    if (Application.isPlaying)
                    {
                        SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonSpawnRefs(s.SkillId), heroPos);
                        PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.Trigger(
                            s.SkillId, heroPos, spawnPos, spawnPos.y, null);
                        _specterDirector = VoidSpecterSummonDirector.EnsureForScene(_host.ActiveScene);
                        _specterDirector?.SpawnSpecter(
                            spawnPos,
                            dur,
                            effPower,
                            isAsc,
                            BuildSpecterHostAdapter(),
                            triggerPortalChoreography: false,
                            playSpawnSfx: false);
                        if (_specterDirector != null && _specterDirector.ActiveCount > 0)
                        {
                            _specterIdleSeconds = 0f;
                            if (_host.HeroTransform != null)
                            {
                                _lastSpecterHeroPos = _host.HeroTransform.position;
                                _hasSpecterHeroPos = true;
                            }
                        }
                    }

                    _host.ShowCombatToast(
                        _host.IsEnglish ? $"Void Specter summoned for {dur:0}s!" : $"Espectro do Vazio invocado por {dur:0}s!",
                        1.8f);
                    _host.RefreshCombatHud();
                    return;
                }

                if (s.IsHeal)
                {
                    _healSkillSuppressionSeconds = 1.0f;
                    float healRankMul = !s.IsBasicFreeSkill && hero != null ? SkillTreeSystem.GetEffectiveSkillPowerMultiplier(hero, s.SkillId) : 1f;
                    int heal = Mathf.Max(1, Mathf.RoundToInt(hero.MaxHp * 0.24f * Mathf.Max(1f, s.PowerMultiplier) * healRankMul));
                    var squad = _host.Session?.PlayerSquad;
                    if (squad != null)
                    {
                        for (int i = 0; i < squad.Count; i++)
                        {
                            var m = squad[i];
                            if (m == null || m.IsDowned) continue;
                            m.CurrentHp = Mathf.Min(m.MaxHp, m.CurrentHp + heal);
                        }
                    }
                    else
                    {
                        hero.CurrentHp = Mathf.Min(hero.MaxHp, hero.CurrentHp + heal);
                    }
                    if (heroTf != null)
                        FloatingDamageNumberSystem.Spawn(heroPos + Vector3.up * 1.55f, heal, DamagePopupKind.Heal);
                    _host.ShowCombatToast($"{s.DisplayName}: +{heal} HP", 1.8f);
                }
                else
                {
                    _host.ShowCombatToast(_host.IsEnglish ? $"{s.DisplayName} activated!" : $"{s.DisplayName} ativado!", 1.8f);
                }
                _host.RefreshCombatHud();
                return;
            }

            // Habilidade ofensiva: área ou alvo único
            float offense = WeaponBasicAttackDynamics.ResolveOffenseStat(hero, s.Element, usesMagicStat: s.Element != ElementType.Physical);
            float statusMult = hero.Statuses != null ? MapStatusRules.AttackMultiplier(hero.Statuses) : 1f;
            float rankAscMult = !s.IsBasicFreeSkill && hero != null ? SkillTreeSystem.GetEffectiveSkillPowerMultiplier(hero, s.SkillId) : 1f;
            float powerMult = Mathf.Max(1.15f, s.PowerMultiplier) * rankAscMult * _fluidity.ComputeFlowWeaveMultiplier(isFinisher: false, consumeCounter: true);

            if (spec.Type == SkillDeliveryType.AreaAroundSelf || spec.Type == SkillDeliveryType.AreaAtTarget || spec.Type == SkillDeliveryType.GroundTarget)
            {
                Vector3 center = spec.Type == SkillDeliveryType.AreaAroundSelf
                    ? heroPos
                    : CombatLineOfSightAndDetour.ClampPointBeforeWall(heroPos, aimPos, heroTf);
                float radius = Mathf.Max(3.2f, spec.RadiusMeters);
                _targetBuffer.Clear();
                _host.CollectAliveCombatTargets(_targetBuffer);
                var jackpotAoe = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(_host.ActiveScene);
                if (jackpotAoe != null && jackpotAoe.IsTargetable && !_targetBuffer.Contains(jackpotAoe))
                    _targetBuffer.Add(jackpotAoe);
                for (int i = 0; i < _targetBuffer.Count; i++)
                {
                    var t = _targetBuffer[i];
                    if (t == null || !t.Alive) continue;
                    Vector3 d = t.WorldPosition - center; d.y = 0f;
                    if (d.magnitude > radius + 1.1f) continue;
                    if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, t.WorldPosition, heroTf, t.Transform)) continue;
                    if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(center, t.WorldPosition, heroTf, t.Transform)) continue;
                    ApplyOffensiveSkillHit(t, offense * statusMult, powerMult, s);
                }

                if (string.Equals(s.SkillId, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase) && Application.isPlaying)
                {
                    SpawnEclipseFlankingSpecters(center, heroTf, hero);
                }
            }
            else if (target != null && target.Alive)
            {
                if (CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, target.WorldPosition, heroTf, target.Transform))
                    ApplyOffensiveSkillHit(target, offense * statusMult, powerMult, s);
            }

            _host.RefreshCombatHud();
        }

        private RelativeArc ComputeHeroAttackArc(IWorldCombatTarget target)
        {
            if (_host == null || _host.HeroTransform == null || target == null)
                return RelativeArc.Front;
            Vector3 hp = _host.HeroTransform.position;
            Vector3 tp = target.WorldPosition;
            float targetYaw = target.Transform != null ? target.Transform.eulerAngles.y : 0f;
            return TacticalTerrainRules.ComputeArc(hp.x, hp.z, tp.x, tp.z, targetYaw);
        }

        private void ApplyOffensiveSkillHit(IWorldCombatTarget target, float offense, float powerMult, ClassSkillBarSlotData s)
        {
            var hero = _host.HeroUnit;
            var arc = ComputeHeroAttackArc(target);
            int dex = hero != null ? hero.Dexterity : 0;
            var posBonus = PositionalAttackTagRules.ResolveCombatBonus(arc, dex);
            float arcMult = PositionalAttackTagRules.RollDirectionalDamageMultiplier(arc, dex, _rng);
            float critChance = Mathf.Clamp(0.22f + (hero != null ? hero.BonusCritChance : 0f) + posBonus.BonusCritChance, 0f, 0.90f);
            bool crit = _rng.NextDouble() < critChance;
            float levelGap = CombatEarlyGameBalanceSystem.ComputeLevelGapDamageMultiplier(hero != null ? hero.Level : target.Level, target.Level);
            float raw = Mathf.Max(25f, (offense * powerMult * arcMult - target.Defense * 0.35f) * Mathf.Max(0.25f, levelGap));
            if (crit) raw *= 1.55f;

            target.ApplyDamageFromService(Mathf.RoundToInt(raw), crit, s.DisplayName, s.Element, arc);
            NotifyCombatEngagementActive();
            if (crit)
                CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.CritHit, _host);

            if (target.Alive && s.InflictsStatus != StatusEffectType.None && !MapStatusRules.IsPositive(s.InflictsStatus) && MapStatusRules.IsSupportedOnMap(s.InflictsStatus))
            {
                var statusRank = target.IsBoss ? StatusTargetRank.Boss : (target.IsMiniBoss ? StatusTargetRank.General : StatusTargetRank.Common);
                float dur = MapStatusRules.ResolveDurationFor(s.SkillId, s.InflictsStatus, statusRank);
                if (dur > 0.05f && target.Statuses != null)
                {
                    MapStatusRules.ApplyOrRefresh(target.Statuses, s.InflictsStatus, dur);
                    FloatingDamageNumberSystem.Spawn(target.WorldPosition + Vector3.up * (target.VisualHeightMeters + 0.95f), 0, DamagePopupKind.Status, false, false, s.InflictsStatus.ToString().ToUpperInvariant());
                }
            }
        }

        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor FindJackpot()
        {
            if (_host == null) return null;
            var j = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(_host.ActiveScene);
            return j != null && j.IsTargetable ? j : null;
        }

        private static float ComputeTargetBodyRadius(IWorldCombatTarget target)
        {
            return target != null ? Mathf.Max(0.45f, target.VisualHeightMeters * 0.25f) : 0.45f;
        }

        private static float ComputeSurfaceDistanceXZ(Vector3 fromPos, IWorldCombatTarget target)
        {
            Vector3 tp = target.WorldPosition;
            return AutoCombatRules.SurfaceDistance(
                new Vector2(fromPos.x, fromPos.z),
                new Vector2(tp.x, tp.z),
                ComputeTargetBodyRadius(target));
        }

        private static bool IsJackpotPhaseAutoEligible(PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor j)
        {
            return j != null && j.IsTargetable
                && (j.Phase == PlanetDiscover.Core.Monsters.JackpotGoblinPhase.IdleWaiting
                    || j.Phase == PlanetDiscover.Core.Monsters.JackpotGoblinPhase.Fleeing);
        }

        private bool IsTargetOnPlanetAutoUnreachableCooldown(IWorldCombatTarget target)
        {
            return target != null
                && !string.IsNullOrEmpty(target.SpawnId)
                && _planetAutoUnreachableUntil.TryGetValue(target.SpawnId, out float until)
                && Time.unscaledTime < until;
        }

        private void ResetPlanetAutoStuckIfTarget(IWorldCombatTarget target)
        {
            if (target != null && ReferenceEquals(_planetAutoStuckTarget, target))
            {
                _planetAutoStuckTimer = 0f;
                _planetAutoStuckTarget = null;
            }
        }

        /// <summary>Coletor Dourado (Jackpot): vira o alvo da skill se estiver elegível, ao alcance, sem bloqueio e mais perto que o alvo atual.</summary>
        private IWorldCombatTarget PreferCloserJackpot(IWorldCombatTarget target, float range)
        {
            var j = FindJackpot();
            var heroTf = _host != null ? _host.HeroTransform : null;
            if (!IsJackpotPhaseAutoEligible(j) || heroTf == null) return target;
            Vector3 hp = heroTf.position;
            Vector3 jp = j.WorldPosition;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, jp.y)) return target;
            float dj = ComputeSurfaceDistanceXZ(hp, j);
            if (dj > range) return target;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(hp, jp, heroTf, j.Transform)) return target;
            if (ReferenceEquals(target, j)) return target;
            if (target == null || !target.Alive || dj < ComputeSurfaceDistanceXZ(hp, target))
                return j;
            return target;
        }

        /// <summary>Raio de aquisição do auto-ataque dos planetas (alinhado ao raio tático curto de 6,5 m).</summary>
        public const float JackpotAutoAcquireRadiusMeters = AutoAttackToggleRules.AggroRadiusMeters;

        /// <summary>Alcance do ataque básico atual do herói (para o planeta decidir se já pode golpear o Jackpot).</summary>
        public float BasicAttackReachForJackpot(float meleeRange = 3.5f)
        {
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_host.HeroUnit, null);
            bool ranged = profile != null && profile.IsRanged;
            return (ranged ? Mathf.Max(meleeRange, profile.ReachMeters) : meleeRange)
                   + PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters;
        }

        private bool _jackpotChaseActive;
        private bool _jackpotChaseCancelRequested;
        private bool _jackpotAutoDriving;
        private Vector3 _jackpotAutoMoveTarget;
        private readonly List<IWorldCombatTarget> _jackpotNearestBuffer = new List<IWorldCombatTarget>(32);

        private float _planetAutoIdleSeconds = 99f;
        private bool _planetAutoDrivingMove;
        private Vector3 _planetAutoMoveTarget;
        private IWorldCombatTarget _planetAutoStuckTarget;
        private Vector3 _planetAutoStuckPos;
        private float _planetAutoStuckTimer;
        private readonly Dictionary<string, float> _planetAutoUnreachableUntil = new Dictionary<string, float>(16);

        /// <summary>
        /// Atualiza pausa por movimento manual (WASD/gamepad) e valida se o Auto-Ataque planetário pode agir.
        /// Quando o jogador anda manualmente, limpa imediatamente qualquer destino de perseguição automática.
        /// </summary>
        public bool CanRunPlanetAutoAttack(float dt, bool autoAttackEnabled, ref Vector3 moveTargetPos, ref bool hasMoveTarget, out bool manualMoving)
        {
            manualMoving = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f;
            if (!autoAttackEnabled || IsCastingActive || _host == null || _host.IsDeathRewinding)
            {
                ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                _planetAutoStuckTimer = 0f;
                return false;
            }
            bool paused = AutoAttackToggleRules.UpdatePause(manualMoving, dt, ref _planetAutoIdleSeconds);
            if (manualMoving)
            {
                ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                _planetAutoStuckTimer = 0f;
                return false;
            }
            if (paused) return false;
            // Se o jogador clicou no chão para andar manualmente, não sobrescreve o destino manual!
            bool hasManualClickGoal = hasMoveTarget && !(_planetAutoDrivingMove && (moveTargetPos - _planetAutoMoveTarget).sqrMagnitude < 0.01f);
            return !hasManualClickGoal;
        }

        /// <summary>Registra que o auto-ataque planetário definiu <paramref name="goal"/> como destino de aproximação.</summary>
        public void SetPlanetAutoMoveGoal(Vector3 goal, ref Vector3 moveTargetPos, ref bool hasMoveTarget)
        {
            moveTargetPos = goal;
            hasMoveTarget = true;
            _planetAutoDrivingMove = true;
            _planetAutoMoveTarget = goal;
        }

        /// <summary>Limpa o destino de movimento somente se ele foi definido pelo próprio Auto-Ataque.</summary>
        public void ClearPlanetAutoMoveIfOwned(ref Vector3 moveTargetPos, ref bool hasMoveTarget)
        {
            if (!_planetAutoDrivingMove) return;
            _planetAutoDrivingMove = false;
            if (hasMoveTarget && (moveTargetPos - _planetAutoMoveTarget).sqrMagnitude < 0.01f)
                hasMoveTarget = false;
        }

        /// <summary>Verifica se um alvo planetário está vivo, fora do cooldown de travamento, ao alcance e com linha de visão livre.</summary>
        public bool IsPlanetTargetValidForAutoAttack(IWorldCombatTarget target, float maxRange)
        {
            if (target == null || !target.Alive || target.Transform == null || _host == null || _host.HeroTransform == null)
                return false;
            if (IsTargetOnPlanetAutoUnreachableCooldown(target))
                return false;

            Vector3 hp = _host.HeroTransform.position;
            Vector3 tp = target.WorldPosition;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, tp.y))
                return false;
            if (ComputeSurfaceDistanceXZ(hp, target) > maxRange)
                return false;
            return CombatLineOfSightAndDetour.HasCombatLineOfSight(hp, tp, _host.HeroTransform, target.Transform);
        }

        /// <summary>Detecta travamento perseguindo alvo atrás de obstáculo; se travar por 1,2 s, coloca em cooldown de 6 s e solta.</summary>
        public bool CheckPlanetAutoChaseStuck(IWorldCombatTarget target, float dt, ref Vector3 moveTargetPos, ref bool hasMoveTarget)
        {
            if (target == null || _host == null || _host.HeroTransform == null)
            {
                _planetAutoStuckTimer = 0f;
                _planetAutoStuckTarget = null;
                return false;
            }
            Vector3 hp = _host.HeroTransform.position;
            if (!ReferenceEquals(_planetAutoStuckTarget, target))
            {
                _planetAutoStuckTarget = target;
                _planetAutoStuckPos = hp;
                _planetAutoStuckTimer = 0f;
                return false;
            }
            _planetAutoStuckTimer += dt;
            if (_planetAutoStuckTimer < 1.2f) return false;
            float movedSq = (hp.x - _planetAutoStuckPos.x) * (hp.x - _planetAutoStuckPos.x)
                          + (hp.z - _planetAutoStuckPos.z) * (hp.z - _planetAutoStuckPos.z);
            _planetAutoStuckPos = hp;
            _planetAutoStuckTimer = 0f;
            if (movedSq < 0.04f)
            {
                if (!string.IsNullOrEmpty(target.SpawnId))
                    _planetAutoUnreachableUntil[target.SpawnId] = Time.unscaledTime + AutoAttackToggleRules.UnreachableCooldownSeconds;
                ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                _planetAutoStuckTarget = null;
                return true;
            }
            return false;
        }

        /// <summary>Clique no chão ou em outro inimigo: deixa de perseguir o Jackpot (clique e auto).</summary>
        public void CancelJackpotChase()
        {
            _jackpotChaseCancelRequested = true;
        }

        /// <summary>Clique no Coletor Dourado (Jackpot): passa a persegui-lo e atacá-lo como um alvo.</summary>
        public void RequestJackpotChase()
        {
            _jackpotChaseActive = true;
            _jackpotChaseCancelRequested = false;
        }

        /// <summary>
        /// Planetas: clique esquerdo sobre o Jackpot (cápsula trigger). Usa RaycastAll (inclui triggers) e só aceita o Jackpot
        /// se nenhum collider sólido (chão, inimigo, cenário) estiver na frente dele. Retorna true se o clique foi nele.
        /// </summary>
        public bool TryHandleJackpotClick(Ray ray)
        {
            var j = FindJackpot();
            if (j == null) return false;
            var hits = Physics.RaycastAll(ray, 220f, ~0, QueryTriggerInteraction.Collide);
            float jackpotDist = float.PositiveInfinity;
            float solidDist = float.PositiveInfinity;
            var heroTf = _host != null ? _host.HeroTransform : null;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                var t = h.transform;
                if (t == null) continue;
                if (t == j.transform || t.IsChildOf(j.transform))
                {
                    jackpotDist = Mathf.Min(jackpotDist, h.distance);
                    continue;
                }
                if (heroTf != null && (t == heroTf || t.IsChildOf(heroTf)))
                    continue;
                bool trigger = h.collider != null && h.collider.isTrigger;
                if (!trigger) solidDist = Mathf.Min(solidDist, h.distance);
            }
            if (float.IsPositiveInfinity(jackpotDist) || jackpotDist > solidDist + 0.05f) return false;
            RequestJackpotChase();
            return true;
        }

        private bool IsJackpotNearestTarget(Vector3 heroPos, float jackpotSurfaceDist)
        {
            var heroTf = _host != null ? _host.HeroTransform : null;
            _jackpotNearestBuffer.Clear();
            _host.CollectAliveCombatTargets(_jackpotNearestBuffer);
            for (int i = 0; i < _jackpotNearestBuffer.Count; i++)
            {
                var t = _jackpotNearestBuffer[i];
                if (t == null || !t.Alive || t.Transform == null || t is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor) continue;
                if (IsTargetOnPlanetAutoUnreachableCooldown(t)) continue;
                Vector3 tp = t.WorldPosition;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, tp.y)) continue;
                if (ComputeSurfaceDistanceXZ(heroPos, t) + 0.25f >= jackpotSurfaceDist) continue;
                if (heroTf != null && !CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, tp, heroTf, t.Transform)) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Planetas: ataque básico contra o Coletor Dourado.
        /// - Clique no próprio Jackpot: persegue e ataca até ele morrer/escapar, travar atrás de obstáculo (cooldown),
        ///   ou até teclas de movimento / clique no chão / outro inimigo.
        /// - Auto-ataque ligado, sem clique: engaja em IdleWaiting ou Fleeing dentro do raio curto (6,5 m),
        ///   com desnível vertical válido, linha de visão livre, fora do cooldown de travamento e sem destino manual de movimento.
        /// Retorna true se assumiu o ataque básico neste quadro.
        /// </summary>
        public bool TickJackpotBasicAttack(bool autoAttackEnabled, IWorldCombatTarget selectedEnemy, float meleeRange, ref Vector3 moveTargetPos, ref bool hasMoveTarget)
        {
            var j = FindJackpot();
            var heroTf = _host != null ? _host.HeroTransform : null;
            if (j == null || heroTf == null || _host.IsDeathRewinding)
            {
                _jackpotChaseActive = false;
                _jackpotChaseCancelRequested = false;
                StopJackpotAutoDrive(ref moveTargetPos, ref hasMoveTarget);
                return false;
            }

            bool keysMoving = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f;
            bool cancelRequested = _jackpotChaseCancelRequested;
            _jackpotChaseCancelRequested = false;
            if (_jackpotChaseActive && (keysMoving || cancelRequested))
                _jackpotChaseActive = false;

            bool clickedChase = _jackpotChaseActive;
            if (!clickedChase)
            {
                if (!autoAttackEnabled || IsCastingActive || keysMoving || cancelRequested
                    || !IsJackpotPhaseAutoEligible(j)
                    || IsTargetOnPlanetAutoUnreachableCooldown(j))
                {
                    ResetPlanetAutoStuckIfTarget(j);
                    StopJackpotAutoDrive(ref moveTargetPos, ref hasMoveTarget);
                    return false;
                }
                // Destino manual (clique no chão) ainda pendente e não definido pelo auto-ataque: não sobrescreve.
                bool ownedByJackpot = _jackpotAutoDriving && (moveTargetPos - _jackpotAutoMoveTarget).sqrMagnitude < 0.01f;
                bool ownedByPlanetAuto = _planetAutoDrivingMove && (moveTargetPos - _planetAutoMoveTarget).sqrMagnitude < 0.01f;
                bool manualMoveTarget = hasMoveTarget && !ownedByJackpot && !ownedByPlanetAuto;
                if (manualMoveTarget)
                {
                    ResetPlanetAutoStuckIfTarget(j);
                    _jackpotAutoDriving = false;
                    return false;
                }
            }
            else if (IsCastingActive)
            {
                ResetPlanetAutoStuckIfTarget(j);
                return false;
            }

            Vector3 hp = heroTf.position;
            Vector3 jp = j.WorldPosition;
            Vector3 toJ = jp - hp;
            toJ.y = 0f;
            float dist = ComputeSurfaceDistanceXZ(hp, j);
            bool hasLos = AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, jp.y)
                && CombatLineOfSightAndDetour.HasCombatLineOfSight(hp, jp, heroTf, j.Transform);

            if (!clickedChase)
            {
                bool selectedCloser = false;
                if (selectedEnemy != null && selectedEnemy.Alive && selectedEnemy.Transform != null
                    && !ReferenceEquals(selectedEnemy, j)
                    && !IsTargetOnPlanetAutoUnreachableCooldown(selectedEnemy))
                {
                    Vector3 sp = selectedEnemy.WorldPosition;
                    if (AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, sp.y)
                        && ComputeSurfaceDistanceXZ(hp, selectedEnemy) + 0.25f < dist
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(hp, sp, heroTf, selectedEnemy.Transform))
                        selectedCloser = true;
                }
                if (dist > JackpotAutoAcquireRadiusMeters || !hasLos || selectedCloser || !IsJackpotNearestTarget(hp, dist))
                {
                    ResetPlanetAutoStuckIfTarget(j);
                    StopJackpotAutoDrive(ref moveTargetPos, ref hasMoveTarget);
                    return false;
                }
            }

            float reach = Mathf.Max(0.1f, BasicAttackReachForJackpot(meleeRange) - PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters);
            if (dist > reach || !hasLos)
            {
                if (CheckPlanetAutoChaseStuck(j, Time.deltaTime, ref moveTargetPos, ref hasMoveTarget))
                {
                    _jackpotChaseActive = false;
                    _jackpotAutoDriving = false;
                    return false;
                }
                SetPlanetAutoMoveGoal(jp, ref moveTargetPos, ref hasMoveTarget);
                _jackpotAutoDriving = true;
                _jackpotAutoMoveTarget = moveTargetPos;
                return true;
            }
            ResetPlanetAutoStuckIfTarget(j);
            StopJackpotAutoDrive(ref moveTargetPos, ref hasMoveTarget);
            if (toJ.sqrMagnitude > 0.01f)
                heroTf.rotation = Quaternion.Slerp(heroTf.rotation, Quaternion.LookRotation(toJ.normalized, Vector3.up), 1f - Mathf.Exp(-14f * Time.deltaTime));
            if (BasicAttackCooldown <= 0f)
                ExecuteBasicAttack(j);
            return true;
        }

        /// <summary>Se esta rotina estava conduzindo o herói até o Jackpot, solta o destino (sem mexer em destino manual).</summary>
        private void StopJackpotAutoDrive(ref Vector3 moveTargetPos, ref bool hasMoveTarget)
        {
            if (!_jackpotAutoDriving) return;
            _jackpotAutoDriving = false;
            ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
        }

        public bool ExecuteBasicAttack(IWorldCombatTarget target)
        {
            if (_host == null || _host.IsDeathRewinding || IsCastingActive || _basicCooldown > 0f) return false;
            if (target == null || !target.Alive) return false;
            var hero = _host.HeroUnit;
            if (hero == null) return false;

            if (_host.HeroTransform != null
                && !CombatLineOfSightAndDetour.HasCombatLineOfSight(_host.HeroTransform.position, target.WorldPosition, _host.HeroTransform, target.Transform))
            {
                _host.ShowCombatToast(_host.IsEnglish ? "Target blocked by wall!" : "Alvo bloqueado por parede!", 1.2f);
                return false;
            }

            float interval = AttackSpeedRules.IntervalSeconds(hero);
            _basicCooldown = interval;
            float safeWin = CombatFluidityRules.ComputeSafeComboWindowSeconds(interval);
            bool chained = _sinceLastBasic <= safeWin && _comboStep >= 0;
            _comboStep = _sinceLastBasic <= safeWin ? (_comboStep + 1) % AttackTimingRules.BasicAttackChainLength : 0;
            _sinceLastBasic = 0f;
            bool finisher = AttackTimingRules.IsFourHitFinisher(_comboStep);

            var profile = WeaponBasicAttackDynamics.ResolveForUnit(hero, null);
            if (_host.HeroAnimator != null)
            {
                _host.HeroAnimator.SyncBasicVisualComboStep(_comboStep - 1, AttackTimingRules.BasicAttackChainLength);
                string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_host.HeroAnimator, _comboStep, profile, out var motionState, hero.EquippedWeaponId);
                float baseBlend = chained ? HeroAnimationController.IntraComboBlendSeconds : _fluidity.ComputeAnimBlendSeconds();
                var info = _host.HeroAnimator.PlayCycleAction(clip, motionState, Mathf.Min(0.32f, interval * 0.38f), interval, "basic_" + (_comboStep + 1), target.WorldPosition, baseBlend);
                if (profile != null && _host.HeroTransform != null)
                {
                    var fw = AttackFootworkRules.ForWeapon(profile.WeaponKind, profile.IsTwoHanded, _comboStep, _host.HeroAnimator.EquippedGunFamily == GunFamily.Pistol);
                    float curY = _host.HeroTransform.position.y;
                    float maxOrbit = profile.IsRanged ? 0f : 3.4f;
                    float minStop = profile.IsRanged ? 3.2f : 1.25f;
                    _host.HeroAnimator.BeginAttackFootwork(
                        fw,
                        target.WorldPosition,
                        info.Valid ? info.DurationSeconds : interval,
                        minStop,
                        maxOrbit,
                        (x0, z0, x1, z1) =>
                        {
                            _host.SampleGroundY(new Vector3(x1, curY + 0.5f, z1), out bool walkable);
                            return walkable
                                && CombatLineOfSightAndDetour.HasCombatLineOfSight(new Vector3(x1, curY, z1), target.WorldPosition, _host.HeroTransform, target.Transform);
                        });
                }
            }
            if ((profile == null || !profile.IsRanged) && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(hero.ArcanaClassId))
                ResolveHeroWeaponCtrl()?.TriggerVolumetricFlameSwing(SamuraiFlameBladeRules.ResolveForBasicStrike(_comboStep), Mathf.Min(0.46f, interval * 0.55f + 0.16f));

            var arc = ComputeHeroAttackArc(target);
            var posBonus = PositionalAttackTagRules.ResolveCombatBonus(arc, hero.Dexterity);
            float arcMult = PositionalAttackTagRules.RollDirectionalDamageMultiplier(arc, hero.Dexterity, _rng);
            float offense = WeaponBasicAttackDynamics.ResolveOffenseStat(hero, profile != null ? profile.ImpactElement : ElementType.Physical, usesMagicStat: profile != null && profile.UsesMagicStat);
            float statusMult = hero.Statuses != null ? MapStatusRules.AttackMultiplier(hero.Statuses) : 1f;
            float critChance = Mathf.Clamp(0.18f + hero.BonusCritChance + posBonus.BonusCritChance, 0f, 0.90f);
            bool crit = _rng.NextDouble() < critChance;
            float fourHitMult = AttackTimingRules.FourHitComboPowerMultiplier(_comboStep) / (finisher ? AttackTimingRules.FinisherDamageMultiplier : 1f);
            float weave = _fluidity.ComputeFlowWeaveMultiplier(finisher, consumeCounter: true) * fourHitMult;
            float levelGap = CombatEarlyGameBalanceSystem.ComputeLevelGapDamageMultiplier(hero.Level, target.Level);
            float raw = Mathf.Max(18f, (offense * 0.92f * weave * statusMult * arcMult - target.Defense * 0.30f) * Mathf.Max(0.25f, levelGap));
            if (crit) raw *= 1.50f;

            _fluidity.RegisterBasicHit(_comboStep, crit);
            NotifyCombatEngagementActive();
            if (crit)
                CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.CritHit, _host);

            ElementType impactEl = profile != null ? profile.ImpactElement : ElementType.Physical;
            if (profile != null && profile.IsRanged && Application.isPlaying && _host.CoroutineHost != null)
            {
                var runner = WeaponBasicProjectileRunner.EnsureFor(_host.CoroutineHost);
                if (runner != null)
                {
                    var heroTf = _host.HeroTransform;
                    var wpnCtrl = heroTf != null ? heroTf.GetComponentInChildren<CharacterWeaponAttachmentController>(true) : null;
                    Vector3 aimPos = target.WorldPosition + Vector3.up * Mathf.Clamp(target.VisualHeightMeters * 0.55f, 0.9f, 2.2f);
                    int totalRaw = Mathf.RoundToInt(raw);
                    runner.LaunchWeaponBurst(
                        profile,
                        useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(heroTf, wpnCtrl, _host.HeroAnimator, profile, aimPos, useOffHand),
                        aimPos,
                        () => target.Alive ? target.WorldPosition + Vector3.up * Mathf.Clamp(target.VisualHeightMeters * 0.55f, 0.9f, 2.2f) : (Vector3?)null,
                        (shotIdx, totalShots, _) =>
                        {
                            if (!target.Alive) return;
                            int shotDmg = totalShots > 1 ? Mathf.Max(1, Mathf.RoundToInt(totalRaw / (float)totalShots)) : totalRaw;
                            target.ApplyDamageFromService(shotDmg, crit, null, impactEl, arc);
                        },
                        _comboStep);
                    return true;
                }
            }

            target.ApplyDamageFromService(Mathf.RoundToInt(raw), crit, null, impactEl, arc);
            return true;
        }

        /// <summary>
        /// Concede recompensas de abate unificadas:
        ///  • Respeita <see cref="LevelGapRewardPolicy"/> (mobs cinzas >=2 níveis abaixo dão 0 XP/loot/SOB/Pó);
        ///  • Usa <see cref="ProgressionBalanceCurve.EvaluateEnemyStatsForLevel"/> para XP, JP escalado (spillover FFT ÚNICO), SOB e CrystalDust;
        ///  • Gera drops físicos 3D via <see cref="WorldLootDropManager"/> e retorna o tempo de respawn de <see cref="EnemyRespawnRules"/>.
        /// </summary>
        public float AwardEnemyDefeatRewards(IWorldCombatTarget enemy, Vector3 deathPos, System.Random lootRng)
        {
            if (_host == null || enemy == null) return -1f;
            var session = _host.Session;
            var hero = _host.HeroUnit;
            var squad = session?.PlayerSquad;

            int playerLevel = LevelGapRewardPolicy.ResolvePlayerLevel(hero ?? (squad != null && squad.Count > 0 ? squad[0] : null));
            bool grantsRewards = LevelGapRewardPolicy.GrantsKillRewards(playerLevel, enemy.Level, enemy.IsBoss, enemy.Rank);

            if (session != null)
            {
                if (grantsRewards)
                {
                    var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(enemy.Level, enemy.Rank);
                    int xp = snap.XpReward;
                    int jp = snap.JobPointsReward;
                    int gold = snap.SovereignsReward;

                    if (squad != null)
                    {
                        bool spilloverApplied = false;
                        for (int i = 0; i < squad.Count; i++)
                        {
                            var u = squad[i];
                            if (u == null || !u.IsAlive) continue;
                            bool grantSpillover = !spilloverApplied && (hero == null || ReferenceEquals(u, hero));
                            if (grantSpillover) spilloverApplied = true;
                            ExperienceSystem.AwardExperience(u, xp, jp, grantSpillover ? squad : null);
                        }
                    }

                    session.AwardCombatKillWeaponMasteryXp(xp);

                    if (enemy.Rank == MonsterCombatRank.General || enemy.Rank == MonsterCombatRank.UniqueBoss)
                    {
                        float dustMult = hero != null ? hero.PotionCrystalDustMultiplier : 1.0f;
                        int crystalDust = Math.Max(1, Mathf.RoundToInt(snap.CrystalDustReward * dustMult));
                        session.CrystalDust += crystalDust;
                        if (Application.isPlaying)
                            FloatingDamageNumberSystem.SpawnDiscreetNotice(deathPos + Vector3.up * (enemy.VisualHeightMeters + 0.6f), $"+{crystalDust} Pó de Estrela");
                    }

                    var drops = KillDropRules.Roll(enemy.SpeciesId, lootRng ?? session.LootRng ?? _rng, hero, hero, enemy.Level, enemy.Rank);
                    var lootMgr = WorldLootDropManager.EnsureForScene(_host.ActiveScene);
                    lootMgr?.SpawnMonsterLootDrops(
                        deathPos,
                        gold,
                        drops,
                        groundYSampler: (pt, defY) =>
                        {
                            float gy = _host.SampleGroundY(pt, out bool ok);
                            return ok ? gy : defY;
                        });
                    LootFeedOverlay.PresentKill(null, xp, 0);
                }
                else if (Application.isPlaying)
                {
                    FloatingDamageNumberSystem.SpawnDiscreetNotice(deathPos + Vector3.up * (enemy.VisualHeightMeters + 0.4f), LevelGapRewardPolicy.NoRewardFloatingText);
                }

                session.Bestiary?.RecordKill(enemy.SpeciesId, 1);
                session.NotifyWorldEnemyDefeated(1, isBoss: enemy.IsBoss || enemy.IsMiniBoss);
            }

            TryTriggerVictoryBanter(enemy);

            return EnemyRespawnRules.CanRespawn(enemy.Rank) ? EnemyRespawnRules.RespawnSeconds(enemy.Rank) : -1f;
        }

        /// <summary>Cria anel de telegrafia shader-driven no chão (malha anelar esculpida — ZERO PrimitiveType.Cylinder!).</summary>
        public GameObject SpawnTelegraphRing(Vector3 worldPos, float radius, Color tint, Transform parent = null)
        {
            var ring = WorldSculptedPrimitiveUtility.CreateTelegraphDisc("EnemyTelegraphVfxRing", parent, worldPos + Vector3.up * 0.08f, radius, tint);
            _activeTelegraphs.Add(ring);
            return ring;
        }

        public void DestroyTelegraphRing(GameObject ring)
        {
            if (ring == null) return;
            _activeTelegraphs.Remove(ring);
            UnityEngine.Object.Destroy(ring);
        }

        public void ClearActiveTelegraphs()
        {
            for (int i = _activeTelegraphs.Count - 1; i >= 0; i--)
            {
                if (_activeTelegraphs[i] != null) UnityEngine.Object.Destroy(_activeTelegraphs[i]);
            }
            _activeTelegraphs.Clear();
        }

        /// <summary>Rewind completo de morte: cancela conjuração, limpa telegraphs ativos e reinicia chefes vivos (HP/Fase/Escudo/Âncora).</summary>
        public void HandleHeroDeathRewind()
        {
            CancelActiveCast("death", silent: true);
            _fluidity.Reset();
            ClearActiveTelegraphs();
            ClearVoidSpecters(playDismissVfx: false);
            _combatBanterTriggered = false;
            _combatIdleSeconds = 0f;
            _lowHpBanterArmed = true;
            _healSkillSuppressionSeconds = 0f;
            _lastHeroHp = -1;
            _lastHeroUnitId = null;
            _lastHeroPotionBuffCount = 0;
            _lastHeroPotionBuffSumSeconds = 0f;
            _host.ResetAliveBossesAndTelegraphs();
        }

        private void NotifyCombatEngagementActive()
        {
            if (_host == null || _host.IsDeathRewinding) return;
            _combatIdleSeconds = 0f;
            if (_combatBanterTriggered) return;

            _combatBanterTriggered = true;
            bool brutalHorde = CountNearbyAliveEnemies(18f) >= 6;
            CrewLiveBanterDirector.NotifyEvent(
                brutalHorde ? CrewLiveBanterEvent.BrutalHordeStart : CrewLiveBanterEvent.CombatStart,
                _host);
        }

        private int CountNearbyAliveEnemies(float radiusMeters)
        {
            if (_host == null) return 0;
            var heroTf = _host.HeroTransform;
            Vector3 heroPos = heroTf != null ? heroTf.position : Vector3.zero;
            float rSq = radiusMeters * radiusMeters;
            _targetBuffer.Clear();
            _host.CollectAliveCombatTargets(_targetBuffer);

            int count = 0;
            for (int i = 0; i < _targetBuffer.Count; i++)
            {
                var t = _targetBuffer[i];
                if (t == null || !t.Alive) continue;
                if (heroTf == null)
                {
                    count++;
                    continue;
                }
                Vector3 d = t.WorldPosition - heroPos;
                d.y = 0f;
                if (d.sqrMagnitude <= rSq) count++;
            }
            return count;
        }

        private void TryTriggerVictoryBanter(IWorldCombatTarget defeatedEnemy)
        {
            if (_host == null || _host.IsDeathRewinding) return;
            bool isMajorDefeat = defeatedEnemy != null && (defeatedEnemy.IsBoss || defeatedEnemy.IsMiniBoss);
            if (!isMajorDefeat && CountNearbyAliveEnemies(22f) > 0) return;

            _combatBanterTriggered = false;
            _combatIdleSeconds = 0f;
            CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.Victory, _host);
        }

        private void CheckHeroLowHpBanter()
        {
            if (_host == null || _host.IsDeathRewinding) return;
            var hero = _host.HeroUnit;
            if (hero == null || hero.MaxHp <= 0) return;

            float ratio = (float)hero.CurrentHp / hero.MaxHp;
            if (ratio >= 0.55f)
            {
                _lowHpBanterArmed = true;
                return;
            }
            if (_lowHpBanterArmed && CrewLiveBanterDirector.IsLowHp(hero.CurrentHp, hero.MaxHp))
            {
                _lowHpBanterArmed = false;
                CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.LowHp, _host);
            }
        }

        private void MonitorHeroPotionAndLowHpBanter()
        {
            var hero = _host != null ? _host.HeroUnit : null;
            if (hero == null || _host.IsDeathRewinding) return;

            int buffCount = 0;
            float buffSum = 0f;
            if (hero.ActivePotionBuffs != null)
            {
                for (int i = 0; i < hero.ActivePotionBuffs.Count; i++)
                {
                    var b = hero.ActivePotionBuffs[i];
                    if (b == null || b.RemainingSeconds <= 0f) continue;
                    buffCount++;
                    buffSum += b.RemainingSeconds;
                }
            }

            if (!string.Equals(_lastHeroUnitId, hero.UnitId, StringComparison.Ordinal))
            {
                _lastHeroUnitId = hero.UnitId;
                _lastHeroHp = hero.CurrentHp;
                _lastHeroPotionBuffCount = buffCount;
                _lastHeroPotionBuffSumSeconds = buffSum;
                _lowHpBanterArmed = !CrewLiveBanterDirector.IsLowHp(hero.CurrentHp, hero.MaxHp);
                return;
            }

            bool potionBuffAdded = buffCount > _lastHeroPotionBuffCount
                || buffSum > _lastHeroPotionBuffSumSeconds + 1.5f;
            int hpGain = hero.CurrentHp - _lastHeroHp;
            int healThreshold = Mathf.Max(25, Mathf.RoundToInt(hero.MaxHp * 0.15f));
            bool instantHealPotion = _lastHeroHp >= 0
                && _healSkillSuppressionSeconds <= 0f
                && hpGain >= healThreshold;

            _lastHeroHp = hero.CurrentHp;
            _lastHeroPotionBuffCount = buffCount;
            _lastHeroPotionBuffSumSeconds = buffSum;

            if (potionBuffAdded || instantHealPotion)
                CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.PotionUsed, _host);

            CheckHeroLowHpBanter();
        }

        private void ApplyPartyPositiveStatus(string skillId, StatusEffectType status)
        {
            float dur = MapStatusRules.ResolveDurationSeconds(skillId, status);
            var squad = _host.Session?.PlayerSquad;
            if (squad != null)
            {
                for (int i = 0; i < squad.Count; i++)
                {
                    var u = squad[i];
                    if (u != null && u.Statuses != null)
                        MapStatusRules.ApplyOrRefresh(u.Statuses, status, dur);
                }
            }
            else if (_host.HeroUnit?.Statuses != null)
            {
                MapStatusRules.ApplyOrRefresh(_host.HeroUnit.Statuses, status, dur);
            }
            if (_host.HeroTransform != null)
                FloatingDamageNumberSystem.Spawn(_host.HeroTransform.position + Vector3.up * 2.0f, 0, DamagePopupKind.Status, false, false, status.ToString().ToUpperInvariant());
        }

        private void SpawnArchetypeVfx(ClassSkillBarSlotData s, Vector3 impactPos, float radius, float intensity)
        {
            if (s == null || !Application.isPlaying) return;
            var archetype = SkillVfxArchetypeCatalog.ResolveForSkill(s.SkillId, s.Element, s.IsHeal, s.IsSelfOrPartyBuff);
            SkillVfxLayers.NoteSkillElement(s.SkillId, s.Element);
            SkillVfxLayers.NoteSkillArchetype(s.SkillId, archetype);
            var chor = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            Color primary = chor != null ? chor.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            Color secondary = chor != null ? chor.SecondaryColor : Color.white;
            float scale = chor != null ? chor.Scale : 1.0f;
            Vector3 heroPos = _host.HeroTransform != null ? _host.HeroTransform.position : impactPos;
            float gy = _host.SampleGroundY(impactPos, out bool ok);
            SkillWorldVfx.SpawnArchetypeImpact(s.SkillId, heroPos, impactPos, ok ? gy : impactPos.y, primary, secondary, scale, radius, intensity, s.Element);
        }

        private SkillVfxLayers ResolveHeroVfxLayers()
        {
            var tf = _host.HeroTransform;
            if (tf == null) return null;
            var layers = tf.GetComponent<SkillVfxLayers>();
            if (layers == null && Application.isPlaying)
                layers = tf.gameObject.AddComponent<SkillVfxLayers>();
            return layers;
        }

        private bool ResolveHeroIsFemale()
        {
            if (_host.HeroAnimator != null) return _host.HeroAnimator.ResolveEffectiveIsFemale();
            var s = _host.Session;
            if (s?.Avatar != null && s.Avatar.IsConfigured) return s.Avatar.IsFemale;
            return s?.Journey != null && s.Journey.HeroIsFemale;
        }

        private bool IsSpecterTickPausedOrDead()
        {
            if (_host == null || _host.IsDeathRewinding || _host.HeroTransform == null)
                return true;
            var hero = _host.HeroUnit;
            if (hero == null || hero.CurrentHp <= 0 || hero.IsDowned)
                return true;
            return MenuOpenState.IsAnyFullMenuOpen;
        }

        private void ClearVoidSpecters(bool playDismissVfx)
        {
            if (_specterDirector != null)
                _specterDirector.ClearAll(playDismissVfx);
            _specterTargetList.Clear();
            _specterTargetIds.Clear();
            _specterTargetsById.Clear();
            _nextSpecterTargetId = 1;
            _hasSpecterHeroPos = false;
            _specterIdleSeconds = 0f;
        }

        private Vector3 ResolveWalkableSpecterSpawnPos(Vector3 heroPos, Transform heroTf)
        {
            Vector3 forward = heroTf != null ? heroTf.forward : Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            return ResolveWalkableOffsetPos(heroPos, heroPos + forward * 1.85f, heroTf);
        }

        private Vector3 ResolveWalkableOffsetPos(Vector3 origin, Vector3 desiredPos, Transform heroTf)
        {
            Vector3 clamped = CombatLineOfSightAndDetour.ClampPointBeforeWall(origin, desiredPos, heroTf);
            float gy = _host.SampleGroundY(clamped, out bool walkable);
            if (walkable)
            {
                clamped.y = gy;
                return clamped;
            }

            Vector3 half = Vector3.Lerp(origin, clamped, 0.5f);
            float halfGy = _host.SampleGroundY(half, out bool halfWalkable);
            if (halfWalkable)
            {
                half.y = halfGy;
                return half;
            }

            float originGy = _host.SampleGroundY(origin, out bool originWalkable);
            origin.y = originWalkable ? originGy : origin.y;
            return origin;
        }

        private void SpawnEclipseFlankingSpecters(Vector3 center, Transform heroTf, CombatUnitState hero)
        {
            _specterDirector = VoidSpecterSummonDirector.EnsureForScene(_host.ActiveScene);
            if (_specterDirector == null) return;

            var adapter = BuildSpecterHostAdapter();
            bool isAsc = hero != null && (hero.IsSkillTranscended(ClonePathCatalog.VazInvocarEspectro) || hero.IsSkillTranscended(ClonePathCatalog.VazColapsoApocalipse));
            float duration = VoidSpecterSummonRules.ResolveDurationSeconds(isAsc);
            float effPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(hero, 1.35f, ClonePathCatalog.VazInvocarEspectro);
            Vector3 flankAxis = heroTf != null ? heroTf.right : Vector3.right;
            flankAxis.y = 0f;
            flankAxis = flankAxis.sqrMagnitude > 0.0001f ? flankAxis.normalized : Vector3.right;

            Vector3 leftSpawn = ResolveWalkableOffsetPos(center, center - flankAxis * 1.9f, heroTf);
            Vector3 rightSpawn = ResolveWalkableOffsetPos(center, center + flankAxis * 1.9f, heroTf);

            _specterDirector.SpawnSpecter(
                leftSpawn,
                duration,
                effPower,
                isAsc,
                adapter,
                triggerPortalChoreography: false,
                playSpawnSfx: false);
            _specterDirector.SpawnSpecter(
                rightSpawn,
                duration,
                effPower,
                isAsc,
                adapter,
                triggerPortalChoreography: false,
                playSpawnSfx: false);

            if (_specterDirector.ActiveCount > 0)
            {
                _specterIdleSeconds = 0f;
                if (_host.HeroTransform != null)
                {
                    _lastSpecterHeroPos = _host.HeroTransform.position;
                    _hasSpecterHeroPos = true;
                }
            }
        }

        private VoidSpecterHostAdapter BuildSpecterHostAdapter()
        {
            if (_specterAdapter != null)
                return _specterAdapter;

            _specterAdapter = new VoidSpecterHostAdapter
            {
                GetHeroFeetPos = () => _host != null && _host.HeroTransform != null ? _host.HeroTransform.position : Vector3.zero,
                GetHeroForward = () => _host != null && _host.HeroTransform != null ? _host.HeroTransform.forward : Vector3.forward,
                SampleGroundY = pos =>
                {
                    if (_host == null) return float.NaN;
                    float gy = _host.SampleGroundY(pos, out bool walkable);
                    return walkable ? gy : float.NaN;
                },
                HasLineClear = (from, to) =>
                {
                    var heroTf = _host != null ? _host.HeroTransform : null;
                    var ignoreTargetTf = ResolveTargetTransformForLos(to);
                    return CombatLineOfSightAndDetour.HasCombatLineOfSight(from, to, heroTf, ignoreTargetTf);
                },
                IsPausedOrDead = IsSpecterTickPausedOrDead,
                GetHeroUnit = () => _host != null ? _host.HeroUnit : null,
                CollectTargets = CollectSpecterTargets,
                ResolveLiveTargetPos = ResolveLiveSpecterTargetPos,
                OnBoltImpact = HandleSpecterBoltImpact
            };
            return _specterAdapter;
        }

        private static float ResolveSpecterTargetBodyRadius(IWorldCombatTarget t)
        {
            if (t == null) return 0.7f;
            if (t.IsFinalBoss) return 1.6f;
            if (t.IsBoss || t.IsMiniBoss) return 1.2f;
            if (t is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor)
                return PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters;
            return 0.7f;
        }

        private void CollectSpecterTargets(List<VoidSpecterTargetProxy> output)
        {
            if (output == null || _host == null) return;

            _specterTargetList.Clear();
            _host.CollectAliveCombatTargets(_specterTargetList);

            var jackpot = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(_host.ActiveScene);
            if (jackpot != null && jackpot.IsTargetable && !_specterTargetList.Contains(jackpot))
                _specterTargetList.Add(jackpot);

            for (int i = 0; i < _specterTargetList.Count; i++)
            {
                var t = _specterTargetList[i];
                if (t == null || !t.Alive || t.Transform == null) continue;
                if (t is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor j && !j.IsTargetable) continue;

                if (!_specterTargetIds.TryGetValue(t, out int id))
                {
                    id = _nextSpecterTargetId++;
                    _specterTargetIds[t] = id;
                }
                _specterTargetsById[id] = t;

                output.Add(new VoidSpecterTargetProxy
                {
                    Id = id,
                    Payload = t,
                    Position = t.WorldPosition,
                    BodyRadius = ResolveSpecterTargetBodyRadius(t),
                    IsBoss = t.IsBoss || t.IsMiniBoss
                });
            }
        }

        private Vector3? ResolveLiveSpecterTargetPos(int targetId)
        {
            if (_specterTargetsById.TryGetValue(targetId, out var t) && t != null && t.Alive && t.Transform != null)
            {
                if (t is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor j && !j.IsTargetable)
                    return null;
                return t.WorldPosition;
            }
            return null;
        }

        private Transform ResolveTargetTransformForLos(Vector3 point)
        {
            Transform best = null;
            float bestDistSq = 1.85f * 1.85f;
            for (int i = 0; i < _specterTargetList.Count; i++)
            {
                var t = _specterTargetList[i];
                if (t == null || !t.Alive || t.Transform == null) continue;
                Vector3 wp = t.WorldPosition;
                float dx = wp.x - point.x;
                float dz = wp.z - point.z;
                float dy = Mathf.Abs(wp.y - point.y);
                if (dy > 2.4f) continue;
                float dSq = dx * dx + dz * dz;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = t.Transform;
                }
            }
            return best;
        }

        private void HandleSpecterBoltImpact(
            VoidSpecterTargetProxy proxy,
            float boltPowerMult,
            bool isOvercharge,
            int shotNumber,
            Vector3 specterPos,
            Vector3 impactPos)
        {
            if (_host == null || _host.IsDeathRewinding) return;

            var target = proxy.Payload as IWorldCombatTarget;
            if (target == null && _specterTargetsById.TryGetValue(proxy.Id, out var fallbackTarget))
                target = fallbackTarget;

            bool primaryAlive = target != null && target.Alive
                && !(target is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor jp && !jp.IsTargetable);
            if (!primaryAlive && !isOvercharge) return;

            var hero = _host.HeroUnit;
            float offense = WeaponBasicAttackDynamics.ResolveOffenseStat(hero, ElementType.Dark, true);
            float statusMult = hero != null && hero.Statuses != null ? MapStatusRules.AttackMultiplier(hero.Statuses) : 1f;
            int dex = hero != null ? hero.Dexterity : 0;
            float safeBoltMult = Mathf.Max(0.20f, boltPowerMult);

            bool anyHit = false;
            if (primaryAlive)
            {
                ApplySingleSpecterBoltHit(
                    target,
                    hero,
                    offense,
                    statusMult,
                    dex,
                    safeBoltMult,
                    damageScale: 1f,
                    originPos: specterPos,
                    showOverchargeTag: isOvercharge);
                anyHit = true;
            }

            if (isOvercharge && !_host.IsDeathRewinding)
            {
                _specterSplashBuffer.Clear();
                _host.CollectAliveCombatTargets(_specterSplashBuffer);
                var jackpot = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(_host.ActiveScene);
                if (jackpot != null && jackpot.IsTargetable && !_specterSplashBuffer.Contains(jackpot))
                    _specterSplashBuffer.Add(jackpot);

                float splashR = VoidSpecterSummonRules.BoltSplashRadiusMeters;
                var heroTf = _host.HeroTransform;
                Transform primaryTf = target != null ? target.Transform : null;

                for (int i = 0; i < _specterSplashBuffer.Count; i++)
                {
                    if (_host == null || _host.IsDeathRewinding) break;
                    var other = _specterSplashBuffer[i];
                    if (other == null || ReferenceEquals(other, target) || !other.Alive || other.Transform == null)
                        continue;
                    if (other is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor otherJackpot && !otherJackpot.IsTargetable)
                        continue;

                    Vector3 otherPos = other.WorldPosition;
                    Vector3 delta = otherPos - impactPos;
                    if (Mathf.Abs(delta.y) > 3.5f)
                        continue;
                    delta.y = 0f;
                    float maxDist = splashR + ResolveSpecterTargetBodyRadius(other);
                    if (delta.sqrMagnitude > maxDist * maxDist)
                        continue;

                    if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(
                        impactPos,
                        otherPos,
                        primaryTf != null ? primaryTf : heroTf,
                        other.Transform))
                        continue;

                    ApplySingleSpecterBoltHit(
                        other,
                        hero,
                        offense,
                        statusMult,
                        dex,
                        safeBoltMult,
                        damageScale: 0.55f,
                        originPos: impactPos,
                        showOverchargeTag: false);
                    anyHit = true;
                }
            }

            if (anyHit && _host != null && !_host.IsDeathRewinding)
                _host.RefreshCombatHud();
        }

        private void ApplySingleSpecterBoltHit(
            IWorldCombatTarget target,
            CombatUnitState hero,
            float offense,
            float statusMult,
            int dex,
            float safeBoltMult,
            float damageScale,
            Vector3 originPos,
            bool showOverchargeTag)
        {
            if (target == null || !target.Alive) return;
            if (target is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor jp && !jp.IsTargetable) return;

            float targetYaw = target.Transform != null ? target.Transform.eulerAngles.y : 0f;
            RelativeArc arc = TacticalTerrainRules.ComputeArc(
                originPos.x, originPos.z,
                target.WorldPosition.x, target.WorldPosition.z,
                targetYaw);

            var posBonus = PositionalAttackTagRules.ResolveCombatBonus(arc, dex);
            float arcMult = PositionalAttackTagRules.RollDirectionalDamageMultiplier(arc, dex, _rng);
            float critChance = Mathf.Clamp(0.22f + (hero != null ? hero.BonusCritChance : 0f) + posBonus.BonusCritChance, 0f, 0.90f);
            bool crit = _rng.NextDouble() < critChance;
            float levelGap = CombatEarlyGameBalanceSystem.ComputeLevelGapDamageMultiplier(hero != null ? hero.Level : target.Level, target.Level);
            float raw = Mathf.Max(20f, (offense * statusMult * safeBoltMult * arcMult - target.Defense * 0.35f) * Mathf.Max(0.25f, levelGap));
            if (crit) raw *= 1.55f;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(raw * damageScale));

            string boltTag = showOverchargeTag ? (_host.IsEnglish ? "VOID OVERCHARGE" : "SOBRECARGA DO VAZIO") : null;
            target.ApplyDamageFromService(dmg, crit, boltTag, ElementType.Dark, arc);
            NotifyCombatEngagementActive();
            if (crit)
                CrewLiveBanterDirector.NotifyEvent(CrewLiveBanterEvent.CritHit, _host);

            if (target.Alive && target.Statuses != null && MapStatusRules.IsSupportedOnMap(StatusEffectType.Poison))
            {
                var statusRank = target.IsBoss ? StatusTargetRank.Boss : (target.IsMiniBoss ? StatusTargetRank.General : StatusTargetRank.Common);
                float poisonDur = MapStatusRules.ResolveDurationFor(ClonePathCatalog.VazInvocarEspectro, StatusEffectType.Poison, statusRank);
                if (poisonDur > 0.05f)
                {
                    MapStatusRules.ApplyOrRefresh(target.Statuses, StatusEffectType.Poison, poisonDur);
                    FloatingDamageNumberSystem.Spawn(
                        target.WorldPosition + Vector3.up * (target.VisualHeightMeters + 0.95f),
                        0,
                        FloatingDamageNumberSystem.ResolveKindFromStatus(StatusEffectType.Poison),
                        false,
                        false,
                        StatusEffectType.Poison.ToString().ToUpperInvariant());
                }
            }
        }
    }
}
