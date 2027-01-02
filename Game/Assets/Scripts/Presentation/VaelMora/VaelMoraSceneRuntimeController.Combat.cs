using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Combate Global Unificado de Vael-Mora — 100% alinhado ao padrão oficial da Fase 1 (Khar-Dûn):
    ///  • Curva real (CombatEarlyGameBalanceSystem + ApplyCurveTo), ofensa física/mágica (ATK/MAG), crítico real (22%/32% costas + bônus),
    ///    arco tático Frente/Flanco/Costas + vantagem de altura (TacticalTerrainRules);
    ///  • Auto-combate contínuo ao clicar/segurar no inimigo ou Espaço (AutoCombatRules), aproximação automática até o alcance da skill,
    ///    fila de habilidade (_queuedSkillSlot) e retarget automático ao abater (CombatLogicSettings.Active.AutoTargetNextEnemyOnKill);
    ///  • Entrega real por tipo de habilidade (SkillDeliveryRules): Projétil com voo e impacto, Área com telegraph no chão, Cone, Feixe,
    ///    Investida (Dash), Passo Dimensional (BlinkBehind), Suporte (cura grupo + buffs reais MapStatusRules + remove debuffs);
    ///  • Casting Time real (SkillCastRules + PlayerCastBarHud + CastAnim Channel/Release) e VFX de 24 arquétipos (SkillWorldVfx.SpawnArchetypeImpact);
    ///  • Impacto visceral completo: VisceralCombatImpactController, TargetHitFlash, Hit-Stop, WeaponSwingTrail, Knockback e números flutuantes;
    ///  • Tick global de PotionBuffSystem, mana passiva e cooldowns/status de toda a party;
    ///  • Mantém 100% da compatibilidade com o Abismo 2.5D e os 4 Bosses de Vael-Mora.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public const int SkillSlotsUsed = ClassSkillBarAndCooldownSystem.MaxBarSlots;

        private sealed class VmPendingHit { public float Timer; public Action Apply; }
        private sealed class VmSkillProjectile
        {
            public ClassSkillBarSlotData Slot;
            public SkillDeliverySpec Spec;
            public Vector3 Pos;
            public Vector3 Dir;
            public float Left;
            public LineRenderer Lr;
            public GameObject Vfx;
        }

        private CombatUnitState _heroUnit;
        private readonly Dictionary<(VaelMoraMobKind kind, int level), CombatUnitState> _mobUnits = new Dictionary<(VaelMoraMobKind kind, int level), CombatUnitState>();
        private List<ClassSkillBarSlotData> _skillSlots;
        private readonly float[] _skillCd = new float[SkillSlotsUsed];
        private readonly List<VmPendingHit> _vmPendingHits = new List<VmPendingHit>();
        private readonly List<VmSkillProjectile> _vmProjectiles = new List<VmSkillProjectile>();

        private float _curPower = 1f, _curReachBonus, _curHalfAngle = 70f;
        private int _comboStep;
        private float _sinceLastBasic = 99f;
        private bool _bufferedAttack;
        private float _skillImpactOverride = -1f;
        private float _comboWindowT;
        private int _queuedSkillSlot = -1;
        private ClassSkillBarSlotData _queuedSupportSlot;
        private const float AutoHuntChainRadiusMeters = AutoAttackToggleRules.AggroRadiusMeters;
        private const float WhiffExtraMeters = 1.0f;            // tolerância de alcance no impacto (paridade Khar-Dûn)
        private const float MinVmMeleeStrikeReachMeters = 2.9f; // piso unificado com ResolveHeroStrikeSurface (Guardians.cs)
        private const float RangedGraceExtraMeters = 8.0f;      // margem generosa para disparo não sumir se o alvo se afastar no windup
        private const float VmStuckCheckSeconds = 1.2f;
        private const float VmStuckMinProgressMeters = 0.15f;
        private readonly Dictionary<SurfaceMob, float> _vmUnreachableMobs = new Dictionary<SurfaceMob, float>(16);
        private readonly List<SurfaceMob> _vmUnreachablePrune = new List<SurfaceMob>(16);
        private SurfaceMob _vmStuckMob;
        private Vector3 _vmStuckPos;
        private float _vmStuckTimer;
        private bool _autoHuntChainActive;
        private float _autoRetargetSeconds;
        private bool _autoInReach;
        private bool _clickedEnemyThisFrame;
        private bool _explicitClickedTarget;
        private float _regenTickAcc;
        private System.Func<int, bool> _vmHotbarCaster;
        private bool _lastHitWasCrit;
        private bool _pendingMouseAttack;

        // Estado da Máquina de Casting Time de Vael-Mora (SkillCastRules + PlayerCastBarHud + SfxBus + SkillVfxLayers)
        private ActiveCastState _activeVmCast;
        private ClassSkillBarSlotData _activeVmCastSlot;
        private int _activeVmCastSlotIndex = -1;
        private SurfaceMob _activeVmCastMob;
        private VmBossTargetKind _activeVmCastBossKind = VmBossTargetKind.None;
        private int _activeVmCastBossIndex = -1;
        private bool _activeVmCastIsSupport;
        private bool _activeVmCastIsFreeCast;
        private bool _activeVmCastIsAbyssLegacy;
        private bool _activeVmCastMoveHeldAtStart;
        private bool _vmHeroTookHitDuringCast;
        public bool IsVmHeroCastingActive => _activeVmCast != null && _activeVmCast.IsActive;

        public string LastCastSkillId { get; private set; } = "";
        public int LastHitDamage { get; private set; }

        public CombatUnitState HeroUnit => _heroUnit;
        public float HeroMaxHp => _heroUnit != null ? _heroUnit.MaxHp : 1000f;
        public int HeroLevel => _heroUnit != null ? _heroUnit.Level : VaelMoraCombatRules.DefaultHeroLevel;
        public IReadOnlyList<ClassSkillBarSlotData> SkillSlots => GetLiveSkillSlots();

        public float SkillCooldownRemaining(int i)
        {
            if (i < 0 || i >= SkillSlotsUsed) return 0f;
            var slots = GetLiveSkillSlots();
            if (_heroUnit != null && slots != null && i < slots.Count && slots[i] != null && !string.IsNullOrEmpty(slots[i].SkillId))
                return Mathf.Max(0f, _heroUnit.GetEffectiveSkillCooldown(slots[i].SkillId));
            return Mathf.Max(0f, _skillCd[i]);
        }

        // ================================================================ Helpers puros de paridade com a Fase 1
        public static int ResolveHeroOffenseStat(CombatUnitState hero, ElementType element)
        {
            if (hero == null) return 116;
            int stat = WeaponBasicAttackDynamics.ResolveOffenseStat(hero, element, usesMagicStat: false);
            float mult = hero.Statuses != null ? MapStatusRules.AttackMultiplier(hero.Statuses) : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(stat * mult));
        }

        public static float ResolveHeroCritChance(CombatUnitState hero, RelativeArc arc)
        {
            float baseCrit = arc == RelativeArc.Back ? 0.32f : 0.22f;
            float bonus = hero != null ? Mathf.Max(0f, hero.BonusCritChance) : 0f;
            return Mathf.Clamp(baseCrit + bonus, 0f, 0.85f);
        }

        public static float SlotRangeMeters(ClassSkillBarSlotData s)
        {
            if (s == null || s.RangeMax <= 2) return 2.4f;
            return s.RangeMax * SkillDeliveryRules.TileMeters;
        }

        private WeaponBasicAttackProfile ResolveHeroBasicWeaponProfile()
            => WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, _heroWeapon?.ActiveRightModelPath);

        private float ResolveHeroSlotRangeMeters(ClassSkillBarSlotData s)
        {
            float baseRange = WeaponBasicAttackDynamics.ResolveBasicOrSlotRangeMeters(s, _heroUnit, _heroWeapon?.ActiveRightModelPath);
            if (s == null || s.IsBasicFreeSkill)
            {
                var profile = ResolveHeroBasicWeaponProfile();
                if (profile == null || !profile.IsRanged)
                    return Mathf.Max(MinVmMeleeStrikeReachMeters, baseRange);
            }
            return baseRange;
        }

        private static float ResolveHeroBasicStrikeReachMeters(WeaponBasicAttackProfile profile)
        {
            if (profile != null && profile.IsRanged)
                return profile.ReachMeters;
            float profileReach = profile != null ? profile.ReachMeters : MinVmMeleeStrikeReachMeters;
            return Mathf.Max(MinVmMeleeStrikeReachMeters, profileReach);
        }

        private bool CanSkillCancelCurrentBasicRecovery()
        {
            return _heroAnim != null
                && _heroAnim.IsTimedActionActive
                && CombatFluidityRules.CanSkillCancelBasicRecovery(
                    _heroAnim.IsTimedActionActive,
                    !string.IsNullOrEmpty(_heroAnim.CurrentTimedActionTag) && _heroAnim.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                    _heroAnim.TimedActionElapsed,
                    _heroAnim.CurrentTimedAction.ImpactSeconds);
        }

        private bool IsQueuedSkillReadyToCancelBasic(ClassSkillBarSlotData slot)
        {
            if (slot == null || !slot.HasSkill || slot.IsBasicFreeSkill || !slot.IsUnlocked) return false;
            if (_heroUnit != null)
            {
                if (_heroUnit.GetEffectiveSkillCooldown(slot.SkillId) > 0.05f) return false;
                if (_heroUnit.CurrentMp < slot.MpCost) return false;
                if (_heroUnit.Statuses != null && !MapStatusRules.CanUseSkills(_heroUnit.Statuses)) return false;
            }
            return true;
        }

        private Transform ResolveBossIgnoreTransform(VmBossTargetKind kind, Transform visualTransform)
        {
            if (kind == VmBossTargetKind.CosmicSerpent && World != null && World.SerpentRoot != null)
                return World.SerpentRoot;
            if (visualTransform != null) return visualTransform;
            if (World == null) return null;
            switch (kind)
            {
                case VmBossTargetKind.AncestralTree: return World.GiantTree;
                case VmBossTargetKind.CosmicSerpent: return World.SerpentRoot;
                case VmBossTargetKind.ArenaBoss: return World.CrystalGuardian;
                default: return null;
            }
        }

        private bool TryResolveVmTargetTransformAtPos(Vector3 toPos, out Transform targetRoot, out float bodyRadius)
        {
            targetRoot = null;
            bodyRadius = 0f;

            for (int i = 0; i < _vmSkillPos.Count; i++)
            {
                if ((_vmSkillPos[i] - toPos).sqrMagnitude <= 0.0004f)
                {
                    if (i < _vmSkillCands.Count && _vmSkillCands[i] != null && _vmSkillCands[i].T != null)
                    {
                        targetRoot = _vmSkillCands[i].T;
                        bodyRadius = i < _vmSkillRadii.Count ? _vmSkillRadii[i] : Mathf.Max(0.45f, _vmSkillCands[i].Body);
                        return true;
                    }
                    break;
                }
            }

            if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && (_lockedTarget.T.position - toPos).sqrMagnitude <= 0.25f)
            {
                targetRoot = _lockedTarget.T;
                bodyRadius = Mathf.Max(0.45f, _lockedTarget.Body);
                return true;
            }

            Vector3 heroFeet = _hero != null ? _hero.position - Vector3.up * _heroFoot : toPos;
            if (_lockedBossKind != VmBossTargetKind.None
                && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, heroFeet, out Vector3 lockedBossPos, out _, out float lockedBossR, out _, out Transform lockedBossT)
                && (lockedBossPos - toPos).sqrMagnitude <= 1.0f)
            {
                targetRoot = ResolveBossIgnoreTransform(_lockedBossKind, lockedBossT);
                bodyRadius = lockedBossR;
                return targetRoot != null;
            }

            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null) continue;
                if ((m.T.position - toPos).sqrMagnitude <= 0.25f)
                {
                    targetRoot = m.T;
                    bodyRadius = Mathf.Max(0.45f, m.Body);
                    return true;
                }
            }

            if (World != null && World.GiantTree != null && !Tree.IsResolved && (World.GiantTree.position - toPos).sqrMagnitude <= 1.5f)
            {
                targetRoot = World.GiantTree;
                bodyRadius = AncestralTreeBodyRadius;
                return true;
            }
            if (World != null && World.SerpentRoot != null && !SerpentFight.IsResolved
                && TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, heroFeet, out Vector3 serpPos, out _, out float serpR, out _, out Transform serpT)
                && (serpPos - toPos).sqrMagnitude <= 2.0f)
            {
                targetRoot = ResolveBossIgnoreTransform(VmBossTargetKind.CosmicSerpent, serpT);
                bodyRadius = serpR;
                return targetRoot != null;
            }
            if (Mode == VmMode.Arena
                && TryGetBossTargetInfo(VmBossTargetKind.ArenaBoss, -1, heroFeet, out Vector3 arenaPos, out _, out float arenaR, out _, out Transform arenaT)
                && (arenaPos - toPos).sqrMagnitude <= 1.5f)
            {
                targetRoot = ResolveBossIgnoreTransform(VmBossTargetKind.ArenaBoss, arenaT);
                bodyRadius = arenaR;
                return targetRoot != null;
            }
            return false;
        }

        private bool HasVmCombatLineOfSightWithBodyFallback(Vector3 fromPos, Vector3 toPos, Transform targetRoot, float bodyRadius)
        {
            if (CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, toPos, _hero, targetRoot))
                return true;

            if (bodyRadius <= 0.45f)
                return false;

            Vector3 flat = Flat(toPos - fromPos);
            float dist = flat.magnitude;
            if (dist <= 0.2f)
                return true;

            Vector3 dir = flat / dist;
            Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
            float sideOffset = Mathf.Min(bodyRadius * 0.65f, dist * 0.45f);
            if (sideOffset >= 0.25f)
            {
                if (CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, toPos + perp * sideOffset, _hero, targetRoot))
                    return true;
                if (CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, toPos - perp * sideOffset, _hero, targetRoot))
                    return true;
            }

            // Ponto frontal na casca do alvo evita auto-bloqueio de chefes largos cujo centro fica atrás do colisor.
            float frontInset = Mathf.Min(bodyRadius * 0.72f, Mathf.Max(0f, dist - 0.35f));
            if (frontInset >= 0.35f)
            {
                Vector3 frontPoint = toPos - dir * frontInset;
                if (CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, frontPoint, _hero, targetRoot))
                    return true;
            }
            return false;
        }

        private static bool IsSupportSlot(ClassSkillBarSlotData s)
            => s != null
               && (VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId)
                   || s.IsHeal
                   || (s.IsSelfOrPartyBuff && !SkillDeliveryRules.IsOffensiveDespiteBuffFlag(s.IsHeal, s.IsSelfOrPartyBuff, s.Description, s.SkillId)));

        private List<ClassSkillBarSlotData> GetLiveSkillSlots()
        {
            if (Session != null && _heroUnit != null)
            {
                _skillSlots = Session.GetActiveHeroSkillBarSlots(_heroUnit);
                return _skillSlots;
            }
            if (_skillSlots == null && _heroUnit != null)
                _skillSlots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(_heroUnit, null, null, null);
            return _skillSlots;
        }

        private void InitCombatBridge()
        {
            var squad = Session != null ? Session.PlayerSquad : null;
            _heroUnit = squad != null && squad.Count > 0 ? squad[0] : null;
            if (_heroUnit == null)
            {
                _heroUnit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(VaelMoraCombatRules.DefaultHeroLevel);
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
            }
            else
            {
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
            }
            if (_heroUnit.CurrentHp <= 0)
            {
                _heroUnit.IsDowned = false;
                _heroUnit.DownedRoundsRemaining = 0;
                _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }
            if (_heroUnit.CurrentMp <= 0) _heroUnit.CurrentMp = _heroUnit.MaxMp;
            _heroHp = Mathf.Clamp(_heroUnit.CurrentHp, 1, Mathf.Max(1, _heroUnit.MaxHp));
            _skillSlots = GetLiveSkillSlots();
            RegisterHotbarCaster();
        }

        private void RegisterHotbarCaster()
        {
            _vmHotbarCaster ??= TryCastHotbarSlotFromHud;
            SkillHotbarInput.Register(_vmHotbarCaster);
        }

        private void UnregisterHotbarCaster()
        {
            if (_vmHotbarCaster != null)
                SkillHotbarInput.Unregister(_vmHotbarCaster);
            ClearVaelMoraVoidSpecters(playDismissVfx: false);
        }

        private bool TryCastHotbarSlotFromHud(int slotIndex)
        {
            if (!Initialized || _treeChoiceOpen || Mode == VmMode.Dead || Mode == VmMode.Dialogue || Mode == VmMode.Tribunal || Mode == VmMode.DiveTransition || BossVideoBlocking)
                return false;
            if (UIInputBlocker.AreGameplayKeysBlocked || IsVaelMoraMenuOpen)
                return false;
            if (Mode == VmMode.Surface || Mode == VmMode.Arena)
                return TryUseSurfaceSkillSlot(slotIndex);
            if (_atkCd > 0f)
                return false;
            return BeginSkill(slotIndex);
        }

        private void TickHeroUnitSkillCooldowns(float dt)
        {
            if (dt <= 0f) return;
            // Regen de MP pausa em menus, vídeos/cutscenes, diálogo e morte (MP passivo roda em ManaRegenRules via CombatUnitState).
            bool mpRegenPaused = IsVaelMoraMenuOpen || BossVideoBlocking || CutsceneVideoOverlayController.AnyPlaying
                                 || Mode == VmMode.Dead || Mode == VmMode.Dialogue || Mode == VmMode.Tribunal;
            float mpDt = mpRegenPaused ? 0f : dt;
            _sinceLastBasic += dt;
            for (int i = 0; i < SkillSlotsUsed; i++)
                if (_skillCd[i] > 0f) _skillCd[i] = Mathf.Max(0f, _skillCd[i] - dt);

            var squad = Session?.PlayerSquad;
            if (squad != null && squad.Count > 0)
            {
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
                    TickUnitStatuses(u, dt, uIdx == 0 ? _hero : (u == ValeriusUnit ? _valerius : (u == AureliaUnit ? _aurelia : null)), uIdx == 0);
                }
                PotionBuffSystem.TickPotionBuffs(squad, dt);
            }
            else if (_heroUnit != null)
            {
                _heroUnit.TickGlobalCooldown(dt);
                _heroUnit.TickPassiveManaRegen(mpDt);
                if (_heroUnit.SkillCooldowns != null)
                {
                    for (int i = _heroUnit.SkillCooldowns.Count - 1; i >= 0; i--)
                    {
                        _heroUnit.SkillCooldowns[i].RemainingSeconds -= dt;
                        if (_heroUnit.SkillCooldowns[i].RemainingSeconds <= 0f)
                            _heroUnit.SkillCooldowns.RemoveAt(i);
                    }
                }
                TickUnitStatuses(_heroUnit, dt, _hero, isHero: true);
            }

            bool canCancelForSupport = _queuedSupportSlot != null && IsQueuedSkillReadyToCancelBasic(_queuedSupportSlot) && CanSkillCancelCurrentBasicRecovery();
            if (_queuedSupportSlot != null && (_heroAnim == null || !_heroAnim.IsActionCommitted || canCancelForSupport))
            {
                if (_heroUnit == null || !_heroUnit.IsOnGlobalCooldown)
                {
                    var q = _queuedSupportSlot;
                    _queuedSupportSlot = null;
                    if (Mode != VmMode.Dead && _heroUnit != null && _heroUnit.GetEffectiveSkillCooldown(q.SkillId) <= 0.05f && _heroUnit.CurrentMp >= q.MpCost)
                    {
                        if (canCancelForSupport) _heroAnim.CancelTimedAction(blendToIdle: false);
                        ExecuteSupportSkill(q);
                    }
                }
            }

            TickVmActiveCast(dt);
            TickVmPendingHits(dt);
            TickVmProjectiles(dt);
            TickVaelMoraVoidSpecters(dt);
        }

        private void TickUnitStatuses(CombatUnitState u, float dt, Transform t, bool isHero)
        {
            if (u?.Statuses == null || u.Statuses.Count == 0) return;
            if (u.IsDowned || u.CurrentHp <= 0) { u.Statuses.Clear(); return; }
            if (t != null && Application.isPlaying)
            {
                var fx = t.GetComponent<AetherStatusVfx3DController>();
                if (fx == null || !ReferenceEquals(fx.BoundUnit, u))
                {
                    if (fx == null) fx = t.gameObject.AddComponent<AetherStatusVfx3DController>();
                    fx.BindUnit(u);
                }
            }
            if (Mode == VmMode.Dead) return;
            var r = MapStatusRules.TickParty(u.Statuses, dt, u.MaxHp);
            if (r.Heal > 0 && u.CurrentHp < u.MaxHp)
                HealUnitWithFeedback(u, r.Heal, t, isHero);
            if (r.Damage > 0)
                ApplyVmPartyDotTicks(u, t, isHero, StatusEffectType.Poison, r.Damage, DamagePopupKind.IncomingEnemyDamage);
            if (r.BurnDamage > 0)
                ApplyVmPartyDotTicks(u, t, isHero, StatusEffectType.Burn, r.BurnDamage, DamagePopupKind.IncomingEnemyDamage);
            if (r.DoomKnockout)
            {
                if (isHero)
                {
                    DamageHero(Mathf.Max(HeroMaxHp, u.CurrentHp), t != null ? t.position : _hero.position);
                }
                else if (!InvulnerabilityGuard.IsInvulnerable)
                {
                    u.CurrentHp = 0;
                    u.IsDowned = true;
                    u.DownedRoundsRemaining = 3;
                    u.Statuses.Clear();
                    if (t == _valerius) SyncVaelMoraAllyLifeState(_valAnim, u, instantToDead: false);
                    else if (t == _aurelia) SyncVaelMoraAllyLifeState(_aurAnim, u, instantToDead: false);
                }
            }
        }

        private void ApplyVmPartyDotTicks(CombatUnitState u, Transform t, bool isHero, StatusEffectType type, int ticks, DamagePopupKind kind)
        {
            if (InvulnerabilityGuard.IsInvulnerable) return;
            if (u == null || u.IsDowned || u.CurrentHp <= 0) return;
            float res = u.GetEffectiveResistanceForStatus(type);
            int per = MapStatusRules.PartyDotDamage(type, u.MaxHp, res);
            for (int i = 0; i < ticks; i++)
            {
                int hp = u.CurrentHp;
                int dealt = MapStatusRules.ApplyDotKeepingOneHp(ref hp, per);
                u.CurrentHp = hp;
                if (isHero)
                {
                    _heroHp = Mathf.Clamp(hp, 1, Mathf.Max(1, HeroMaxHp));
                    _lastSyncedSessionHp = hp;
                }
                if (dealt <= 0) continue;
                if (t != null && Application.isPlaying)
                    FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * (1.5f + 0.15f * i), dealt, DamagePopupKind.IncomingEnemyDamage, mergeTicks: true);
            }
        }

        private void TickVmPendingHits(float dt)
        {
            for (int i = _vmPendingHits.Count - 1; i >= 0; i--)
            {
                var h = _vmPendingHits[i];
                h.Timer -= dt;
                if (h.Timer > 0f) continue;
                _vmPendingHits.RemoveAt(i);
                h.Apply?.Invoke();
            }
        }

        private void ResetVmSkillRuntimeOnDeath()
        {
            CancelVmActiveCast("death", silent: true);
            _queuedSkillSlot = -1;
            _queuedSupportSlot = null;
            _bufferedAttack = false;
            _autoRetargetSeconds = 0f;
            ClearLockedBossTarget();
            _hoveredBossKind = VmBossTargetKind.None;
            _hoveredBossIndex = -1;
            _vmPendingHits.Clear();
            for (int i = _vmProjectiles.Count - 1; i >= 0; i--)
            {
                ReturnVmLine(_vmProjectiles[i].Lr);
                SkillWorldVfx.EndProjectile(_vmProjectiles[i].Vfx);
            }
            _vmProjectiles.Clear();
            GetComponent<WeaponBasicProjectileRunner>()?.ClearAll();
            ClearVaelMoraVoidSpecters(playDismissVfx: false);
        }

        // ================================================================ Espectro do Vazio 3D (VoidSpecterSummonDirector)
        private const int SpecterSurfaceMobIdBase = 100000;
        private const int SpecterJackpotTargetId = 200000;
        private const int SpecterTreeSoldierIdBase = 300000;
        private const int SpecterAncestralTreeId = 400001;
        private const int SpecterCosmicSerpentId = 400002;
        private const int SpecterArenaBossId = 400003;
        private const int SpecterAbyssSlimeIdBase = 500000;
        private const int SpecterGlobBossId = 600001;

        private VoidSpecterSummonDirector _vmSpecterDirector;
        private VoidSpecterHostAdapter _vmSpecterAdapter;
        private VmMode _lastVmSpecterMode = VmMode.Surface;
        private Vector3 _lastVmSpecterHeroPos;
        private bool _hasVmSpecterHeroPos;
        private readonly RaycastHit[] _vmSpecterRayHits = new RaycastHit[16];
        private readonly Dictionary<int, SurfaceMob> _vmSpecterMobById = new Dictionary<int, SurfaceMob>(32);
        private readonly Dictionary<int, int> _vmSpecterAbyssSlimeIdxById = new Dictionary<int, int>(16);

        private VoidSpecterSummonDirector EnsureVaelMoraSpecterDirector()
        {
            if (_vmSpecterDirector == null || _vmSpecterDirector.gameObject == null)
                _vmSpecterDirector = VoidSpecterSummonDirector.EnsureForScene(gameObject.scene);
            return _vmSpecterDirector;
        }

        private VoidSpecterHostAdapter EnsureVaelMoraSpecterAdapter()
        {
            if (_vmSpecterAdapter != null) return _vmSpecterAdapter;
            _vmSpecterAdapter = new VoidSpecterHostAdapter
            {
                GetHeroFeetPos = GetVaelMoraSpecterHeroFeetPos,
                GetHeroForward = GetVaelMoraSpecterHeroForward,
                SampleGroundY = SampleVaelMoraSpecterGroundY,
                HasLineClear = HasVaelMoraSpecterLineClear,
                IsPausedOrDead = IsVaelMoraSpecterPausedOrDead,
                GetHeroUnit = () => _heroUnit,
                CollectTargets = CollectVaelMoraSpecterTargets,
                ResolveLiveTargetPos = ResolveVaelMoraSpecterLiveTargetPos,
                OnBoltImpact = HandleVaelMoraSpecterBoltImpact
            };
            return _vmSpecterAdapter;
        }

        private void ClearVaelMoraVoidSpecters(bool playDismissVfx = false)
        {
            if (_vmSpecterDirector != null)
                _vmSpecterDirector.ClearAll(playDismissVfx);
            _vmSpecterMobById.Clear();
            _vmSpecterAbyssSlimeIdxById.Clear();
            _hasVmSpecterHeroPos = false;
        }

        private void SyncVaelMoraSpecterZoneState(bool checkTeleport)
        {
            if (Mode != _lastVmSpecterMode)
            {
                bool crossedZone = _lastVmSpecterMode == VmMode.Abyss
                    || Mode == VmMode.Abyss
                    || Mode == VmMode.DiveTransition
                    || (_lastVmSpecterMode == VmMode.Surface && Mode == VmMode.Arena)
                    || (_lastVmSpecterMode == VmMode.Arena && Mode == VmMode.Surface);
                _lastVmSpecterMode = Mode;
                if (crossedZone)
                    ClearVaelMoraVoidSpecters(playDismissVfx: false);
            }

            if (_hero != null && _vmSpecterDirector != null && _vmSpecterDirector.ActiveCount > 0)
            {
                Vector3 curPos = GetVaelMoraSpecterHeroFeetPos();
                if (checkTeleport && _hasVmSpecterHeroPos && (curPos - _lastVmSpecterHeroPos).sqrMagnitude > 35f * 35f)
                    ClearVaelMoraVoidSpecters(playDismissVfx: false);
                _lastVmSpecterHeroPos = curPos;
                _hasVmSpecterHeroPos = true;
            }
            else
            {
                _hasVmSpecterHeroPos = false;
            }
        }

        private void TickVaelMoraVoidSpecters(float dt)
        {
            SyncVaelMoraSpecterZoneState(checkTeleport: true);
            if (_vmSpecterDirector != null)
                _vmSpecterDirector.Tick(dt, EnsureVaelMoraSpecterAdapter());
        }

        private bool IsVaelMoraSpecterPausedOrDead()
        {
            return !Initialized
                || Mode == VmMode.Dead
                || Mode == VmMode.Dialogue
                || Mode == VmMode.Tribunal
                || Mode == VmMode.DiveTransition
                || TacticalPaused
                || IsVaelMoraMenuOpen
                || MenuOpenState.IsAnyFullMenuOpen
                || UIInputBlocker.IsModalOpen
                || BossBuffWarningModalOverlay.IsAnyOpen
                || _treeChoiceOpen
                || BossVideoBlocking
                || CutsceneVideoOverlayController.AnyPlaying
                || TimeLoopRewindOverlay.IsPlaying;
        }

        private Vector3 GetVaelMoraSpecterHeroFeetPos()
        {
            if (Mode == VmMode.Abyss)
                return LabToWorld(SwimX, SwimY) - Vector3.up * 0.8f;
            return _hero != null ? (_hero.position - Vector3.up * _heroFoot) : Vector3.zero;
        }

        private Vector3 GetVaelMoraSpecterHeroForward()
        {
            if (Mode == VmMode.Abyss)
                return new Vector3(_swim.FacingSign, 0f, 0f);
            if (_hero == null) return Vector3.forward;
            Vector3 fwd = Flat(_hero.forward);
            return fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
        }

        private float SampleVaelMoraSpecterGroundY(Vector3 worldPos)
        {
            if (Mode == VmMode.Abyss)
                return LabToWorld(SwimX, SwimY).y - 0.8f;
            float refY = _hero != null ? (_hero.position.y - _heroFoot) : worldPos.y;
            float gy = ProbeGround(new Vector3(worldPos.x, Mathf.Max(worldPos.y, refY) + 1.8f, worldPos.z), out bool found);
            if (found && gy >= VaelMoraWorldBuilder.RavineY + 8f)
                return gy;
            if (Mode == VmMode.Arena && World != null)
                return World.GuardianArenaCenter.y;
            return found ? gy : refY;
        }

        private bool HasVaelMoraSpecterLineClear(Vector3 fromPos, Vector3 toPos)
        {
            if (Mode == VmMode.Abyss)
            {
                if (World == null || World.LabyrinthRoot == null) return true;
                Vector3 a = new Vector3(fromPos.x, fromPos.y + 0.6f, World.LabyrinthOrigin.z);
                Vector3 b = new Vector3(toPos.x, toPos.y + 0.6f, World.LabyrinthOrigin.z);
                Vector3 delta = b - a;
                float dist = delta.magnitude;
                if (dist <= 0.05f) return true;
                int n = Physics.RaycastNonAlloc(a, delta / dist, _vmSpecterRayHits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (IsSolidAbyssWallCollider(_vmSpecterRayHits[i].collider)) return false;
                return true;
            }
            TryResolveVmTargetTransformAtPos(toPos, out Transform targetRoot, out float targetBody);
            return HasVmCombatLineOfSightWithBodyFallback(fromPos, toPos, targetRoot, targetBody);
        }

        private Vector3 ResolveSafeVaelMoraSpecterSpawnPos(Vector3 desired, Vector3 anchor)
        {
            Vector3 clamped = CombatLineOfSightAndDetour.ClampPointBeforeWall(anchor, desired, _hero);
            float refY = _hero != null ? (_hero.position.y - _heroFoot) : anchor.y;
            float gy = ProbeGround(new Vector3(clamped.x, Mathf.Max(clamped.y, refY) + 2.0f, clamped.z), out bool found);
            bool validSpot = found
                && gy >= VaelMoraWorldBuilder.RavineY + 8f
                && !VaelMoraLayout.IsChasm(new VmVec2(clamped.x, clamped.z))
                && ((Progress != null && Progress.HasAcidImmunity) || !IsHeroInAcid(new Vector3(clamped.x, gy, clamped.z)));
            if (validSpot)
                return new Vector3(clamped.x, gy, clamped.z);
            return anchor;
        }

        private void SpawnVaelMoraVoidSpecterFromSkill(ClassSkillBarSlotData s, bool triggerPortalChoreography, bool playSpawnSfx)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            SyncVaelMoraSpecterZoneState(checkTeleport: false);
            Vector3 heroFeet = GetVaelMoraSpecterHeroFeetPos();
            Vector3 heroFwd = GetVaelMoraSpecterHeroForward();

            Vector3 spawnPos = Mode == VmMode.Abyss
                ? new Vector3(heroFeet.x + _swim.FacingSign * 1.4f, heroFeet.y, heroFeet.z)
                : ResolveSafeVaelMoraSpecterSpawnPos(heroFeet + heroFwd * 1.8f, heroFeet);

            string skillId = s != null && !string.IsNullOrEmpty(s.SkillId) ? s.SkillId : ClonePathCatalog.VazInvocarEspectro;
            bool isAscended = _heroUnit != null && _heroUnit.IsSkillTranscended(skillId);
            float duration = VoidSpecterSummonRules.ResolveDurationForUnit(_heroUnit, skillId);
            float effPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(_heroUnit, s != null ? s.PowerMultiplier : 1.42f, skillId);

            var director = EnsureVaelMoraSpecterDirector();
            director?.SpawnSpecter(
                spawnPos,
                duration,
                effPower,
                isAscended,
                EnsureVaelMoraSpecterAdapter(),
                triggerPortalChoreography: triggerPortalChoreography,
                playSpawnSfx: playSpawnSfx);
            _lastVmSpecterMode = Mode;
            _lastVmSpecterHeroPos = heroFeet;
            _hasVmSpecterHeroPos = true;

            _hud?.Toast(LocalizationCatalog.T(
                $"Espectro do Vazio invocado por {duration:0}s!",
                $"Void Specter summoned for {duration:0}s!",
                Lang), 2.4f);
        }

        private void SpawnVaelMoraUltimateBonusVoidSpecters(Vector3 center)
        {
            if (Mode == VmMode.Dead || Mode == VmMode.Abyss || _hero == null) return;
            SyncVaelMoraSpecterZoneState(checkTeleport: false);
            var director = EnsureVaelMoraSpecterDirector();
            var adapter = EnsureVaelMoraSpecterAdapter();
            if (director == null || adapter == null) return;

            Vector3 right = Flat(_hero.right);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();

            Vector3 heroFeet = GetVaelMoraSpecterHeroFeetPos();
            Vector3 safeCenter = ResolveSafeVaelMoraSpecterSpawnPos(center, heroFeet);

            bool isAsc = _heroUnit != null
                && (_heroUnit.IsSkillTranscended(ClonePathCatalog.VazInvocarEspectro)
                    || _heroUnit.IsSkillTranscended(ClonePathCatalog.VazColapsoApocalipse));
            float duration = VoidSpecterSummonRules.ResolveDurationSeconds(isAsc);
            float effPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(_heroUnit, 1.35f, ClonePathCatalog.VazInvocarEspectro);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 candidate = ResolveSafeVaelMoraSpecterSpawnPos(safeCenter + right * (side * 1.9f), safeCenter);
                director.SpawnSpecter(
                    candidate,
                    duration,
                    effPower,
                    isAsc,
                    adapter,
                    triggerPortalChoreography: false,
                    playSpawnSfx: false);
            }
            _lastVmSpecterMode = Mode;
            _lastVmSpecterHeroPos = heroFeet;
            _hasVmSpecterHeroPos = true;
        }

        private void CollectVaelMoraSpecterTargets(List<VoidSpecterTargetProxy> dst)
        {
            dst.Clear();
            _vmSpecterMobById.Clear();
            _vmSpecterAbyssSlimeIdxById.Clear();
            if (Mode == VmMode.Dead || _hero == null) return;

            if (Mode == VmMode.Abyss)
            {
                for (int i = 0; i < AbyssSlimes.Count; i++)
                {
                    var s = AbyssSlimes[i];
                    if (s == null || s.Brain == null || s.Brain.State == SlimeAiState.Morto || s.Brain.State == SlimeAiState.Contraindo)
                        continue;
                    int id = SpecterAbyssSlimeIdBase + i;
                    _vmSpecterAbyssSlimeIdxById[id] = i;
                    dst.Add(new VoidSpecterTargetProxy
                    {
                        Id = id,
                        Payload = s,
                        Position = LabToWorld(s.Brain.X, s.Brain.Y) - Vector3.up * 0.8f,
                        BodyRadius = 1.0f,
                        IsBoss = s.Brain.Kind == VaelMoraMobKind.SlimeDivisorMeduso || s.Brain.Kind == VaelMoraMobKind.CriaturaDaFossa
                    });
                }
                if (_inBossChamber && !Slime.IsResolved && Slime.Phase == GuardianPhase.Combate && GlobCombat != null && !GlobCombat.Defeated)
                {
                    float hr = (GlobCombat.CoreExposed ? 5.5f : 4.5f) * GlobCombat.GeoScale;
                    dst.Add(new VoidSpecterTargetProxy
                    {
                        Id = SpecterGlobBossId,
                        Payload = GlobCombat,
                        Position = GW(GlobCombat.BossX, GlobCombat.BossY) - Vector3.up * 0.8f,
                        BodyRadius = hr,
                        IsBoss = true
                    });
                }
                var aj = FindJackpotInThisScene();
                if (aj != null && aj.IsTargetable)
                {
                    dst.Add(new VoidSpecterTargetProxy
                    {
                        Id = SpecterJackpotTargetId,
                        Payload = aj,
                        Position = aj.WorldPosition,
                        BodyRadius = JackpotBodyRadius,
                        IsBoss = false
                    });
                }
                return;
            }

            if (Mode != VmMode.Surface && Mode != VmMode.Arena) return;

            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;

            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                int id = SpecterSurfaceMobIdBase + i;
                _vmSpecterMobById[id] = m;
                dst.Add(new VoidSpecterTargetProxy
                {
                    Id = id,
                    Payload = m,
                    Position = m.T.position,
                    BodyRadius = Mathf.Max(0.45f, m.Body),
                    IsBoss = false
                });
            }

            var jackpot = FindJackpotInThisScene();
            if (jackpot != null && jackpot.IsTargetable)
            {
                dst.Add(new VoidSpecterTargetProxy
                {
                    Id = SpecterJackpotTargetId,
                    Payload = jackpot,
                    Position = jackpot.WorldPosition,
                    BodyRadius = JackpotBodyRadius,
                    IsBoss = false
                });
            }

            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var sol = TreeFight.Soldiers[i];
                    if (sol == null || !sol.Alive) continue;
                    dst.Add(new VoidSpecterTargetProxy
                    {
                        Id = SpecterTreeSoldierIdBase + sol.Id,
                        Payload = sol,
                        Position = GetTreeSoldierWorldPos(sol),
                        BodyRadius = 0.95f * sol.Scale,
                        IsBoss = false
                    });
                }
            }

            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1))
            {
                dst.Add(new VoidSpecterTargetProxy
                {
                    Id = SpecterAncestralTreeId,
                    Payload = Tree,
                    Position = World.GiantTree.position,
                    BodyRadius = AncestralTreeBodyRadius,
                    IsBoss = true
                });
            }

            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1)
                && TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, heroFeet, out Vector3 serpPos, out _, out float serpRadius, out _, out _))
            {
                dst.Add(new VoidSpecterTargetProxy
                {
                    Id = SpecterCosmicSerpentId,
                    Payload = SerpentFight,
                    Position = serpPos,
                    BodyRadius = serpRadius,
                    IsBoss = true
                });
            }

            bool arenaStarted = Vael != null ? (_vaelBegun && !Vael.Defeated) : (ArenaFight != null && ArenaFight.Started && !ArenaFight.Defeated);
            if (arenaStarted && IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1)
                && TryGetBossTargetInfo(VmBossTargetKind.ArenaBoss, -1, heroFeet, out Vector3 arenaPos, out _, out float arenaRadius, out _, out _))
            {
                dst.Add(new VoidSpecterTargetProxy
                {
                    Id = SpecterArenaBossId,
                    Payload = (object)Vael ?? ArenaFight,
                    Position = arenaPos,
                    BodyRadius = arenaRadius,
                    IsBoss = true
                });
            }
        }

        private Vector3? ResolveVaelMoraSpecterLiveTargetPos(int targetId)
        {
            if (targetId == SpecterJackpotTargetId)
            {
                var j = FindJackpotInThisScene();
                return j != null && j.IsTargetable ? j.WorldPosition : (Vector3?)null;
            }
            if (targetId >= SpecterAbyssSlimeIdBase && targetId < SpecterGlobBossId)
            {
                if (_vmSpecterAbyssSlimeIdxById.TryGetValue(targetId, out int idx)
                    && idx >= 0 && idx < AbyssSlimes.Count)
                {
                    var abs = AbyssSlimes[idx];
                    if (abs != null && abs.Brain != null && abs.Brain.State != SlimeAiState.Morto && abs.Brain.State != SlimeAiState.Contraindo)
                        return LabToWorld(abs.Brain.X, abs.Brain.Y) - Vector3.up * 0.8f;
                }
                return null;
            }
            if (targetId == SpecterGlobBossId)
            {
                if (Mode == VmMode.Abyss && _inBossChamber && !Slime.IsResolved && Slime.Phase == GuardianPhase.Combate && GlobCombat != null && !GlobCombat.Defeated)
                    return GW(GlobCombat.BossX, GlobCombat.BossY) - Vector3.up * 0.8f;
                return null;
            }
            if (targetId >= SpecterTreeSoldierIdBase && targetId < 400000)
            {
                int solId = targetId - SpecterTreeSoldierIdBase;
                if (IsBossTargetValid(VmBossTargetKind.TreeSoldier, solId))
                {
                    var sol = FindTreeSoldierById(solId);
                    if (sol != null) return GetTreeSoldierWorldPos(sol);
                }
                return null;
            }
            if (targetId == SpecterAncestralTreeId)
                return IsBossTargetValid(VmBossTargetKind.AncestralTree, -1) ? World.GiantTree.position : (Vector3?)null;
            if (targetId == SpecterCosmicSerpentId)
            {
                if (_hero == null || !IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1)) return null;
                Vector3 feet = _hero.position - Vector3.up * _heroFoot;
                return TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, feet, out Vector3 sp, out _, out _, out _, out _) ? sp : (Vector3?)null;
            }
            if (targetId == SpecterArenaBossId)
            {
                if (_hero == null || !IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1)) return null;
                Vector3 feet = _hero.position - Vector3.up * _heroFoot;
                return TryGetBossTargetInfo(VmBossTargetKind.ArenaBoss, -1, feet, out Vector3 bp, out _, out _, out _, out _) ? bp : (Vector3?)null;
            }
            if (_vmSpecterMobById.TryGetValue(targetId, out var m) && m != null && m.Alive && m.T != null && m.T.gameObject.activeInHierarchy)
                return m.T.position;
            return null;
        }

        private void HandleVaelMoraSpecterBoltImpact(
            VoidSpecterTargetProxy proxy,
            float boltPowerMult,
            bool isOvercharge,
            int shotNumber,
            Vector3 specterPos,
            Vector3 impactPos)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            string prevCastId = LastCastSkillId;
            LastCastSkillId = ClonePathCatalog.VazInvocarEspectro;
            float faithMult = _heroUnit?.Statuses != null ? MapStatusRules.MagicPowerMultiplier(_heroUnit.Statuses) : 1f;
            float effPower = Mathf.Max(0.25f, boltPowerMult) * faithMult;

            try
            {
                if (proxy.Id == SpecterJackpotTargetId)
                {
                    var j = FindJackpotInThisScene();
                    if (j != null && j.IsTargetable)
                    {
                        int dmg = HeroHitOnElement(j.Level, Mathf.RoundToInt(j.Defense), ElementType.Dark, RelativeArc.Front, 1f, effPower);
                        int dealt = j.ApplyDamage(Mathf.Max(1, dmg), _lastHitWasCrit || isOvercharge);
                        if (dealt > 0)
                            FloatingDamageNumberSystem.Spawn(j.WorldPosition + Vector3.up * (j.VisualHeightMeters + 0.35f), dealt,
                                FloatingDamageNumberSystem.ResolveKindFromHit(null, ElementType.Dark), _lastHitWasCrit);
                    }
                    return;
                }

                if (proxy.Id >= SpecterAbyssSlimeIdBase && proxy.Id < SpecterGlobBossId)
                {
                    if (proxy.Payload is AbyssSlime abs && abs.Brain != null && abs.Brain.State != SlimeAiState.Morto && abs.Brain.State != SlimeAiState.Contraindo)
                    {
                        var mu = MobUnitFor(VaelMoraMobCatalog.Get(abs.Brain.Kind), abs.DepthLevelBonus);
                        int dmg = HeroHitOnElement(mu.Level, mu.EffectiveDef, ElementType.Dark, RelativeArc.Front, 1f, effPower);
                        int dealt = abs.Brain.TakeDamage(Mathf.Max(1, dmg));
                        if (dealt > 0)
                        {
                            FloatingDamageNumberSystem.Spawn(LabToWorld(abs.Brain.X, abs.Brain.Y, -0.8f) + Vector3.up * 1.1f, dealt,
                                FloatingDamageNumberSystem.ResolveKindFromHit(null, ElementType.Dark), _lastHitWasCrit);
                            if (abs.Brain.State != SlimeAiState.Morto) abs.Rig?.PlayHit();
                        }
                    }
                    return;
                }

                if (proxy.Id == SpecterGlobBossId)
                {
                    if (Mode == VmMode.Abyss && _inBossChamber && !Slime.IsResolved && Slime.Phase == GuardianPhase.Combate && GlobCombat != null && !GlobCombat.Defeated)
                    {
                        int dmg = HeroHitOnElement(VaelMoraCombatRules.SlimeLevel, VaelMoraCombatRules.SlimeDef, ElementType.Dark, RelativeArc.Front, 1f, effPower);
                        int dealt = GlobCombat.Damage(Mathf.Max(1, dmg));
                        if (dealt > 0)
                        {
                            GlobModel?.PlayHit();
                            Vector3 hitPop = GW(GlobCombat.BossX, GlobCombat.BossY, -1.2f) + Vector3.up * 1.4f;
                            FloatingDamageNumberSystem.Spawn(hitPop, dealt,
                                FloatingDamageNumberSystem.ResolveKindFromHit(null, ElementType.Dark), _lastHitWasCrit || GlobCombat.CoreExposed);
                            if (World != null && World.CosmicSlime != null && Application.isPlaying)
                                TargetHitFlash.Flash(World.CosmicSlime, _lastHitWasCrit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, 0.10f);
                        }
                    }
                    return;
                }

                if (proxy.Id >= SpecterTreeSoldierIdBase && proxy.Id < 400000)
                {
                    int solId = proxy.Id - SpecterTreeSoldierIdBase;
                    if (IsBossTargetValid(VmBossTargetKind.TreeSoldier, solId))
                        ApplyVoidSpecterBossHit(VmBossTargetKind.TreeSoldier, solId, effPower, isOvercharge, specterPos);
                    return;
                }

                if (proxy.Id == SpecterAncestralTreeId)
                {
                    if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1))
                        ApplyVoidSpecterBossHit(VmBossTargetKind.AncestralTree, 0, effPower, isOvercharge, specterPos);
                    return;
                }

                if (proxy.Id == SpecterCosmicSerpentId)
                {
                    if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1))
                        ApplyVoidSpecterBossHit(VmBossTargetKind.CosmicSerpent, -1, effPower, isOvercharge, specterPos);
                    return;
                }

                if (proxy.Id == SpecterArenaBossId)
                {
                    if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
                        ApplyVoidSpecterBossHit(VmBossTargetKind.ArenaBoss, 0, effPower, isOvercharge, specterPos);
                    return;
                }

                SurfaceMob primaryMob = proxy.Payload as SurfaceMob;
                if (primaryMob != null && primaryMob.Alive && primaryMob.T != null && primaryMob.T.gameObject.activeInHierarchy)
                    ApplyVoidSpecterBoltHitOnSurfaceMob(primaryMob, effPower, isOvercharge, specterPos);

                if (isOvercharge)
                {
                    float splashR = VoidSpecterSummonRules.BoltSplashRadiusMeters;
                    for (int i = 0; i < SurfaceMobs.Count; i++)
                    {
                        var other = SurfaceMobs[i];
                        if (other == null || ReferenceEquals(other, primaryMob) || !other.Alive || other.T == null || !other.T.gameObject.activeInHierarchy)
                            continue;
                        if (Vector3.Distance(Flat(other.T.position), Flat(impactPos)) > splashR + Mathf.Max(0.45f, other.Body))
                            continue;
                        if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(impactPos, other.T.position, _hero, other.T))
                            continue;
                        ApplyVoidSpecterBoltHitOnSurfaceMob(other, effPower * 0.55f, heavy: false, specterPos: impactPos);
                    }
                }
            }
            finally
            {
                LastCastSkillId = prevCastId;
            }
        }

        private void ApplyVoidSpecterBossHit(
            VmBossTargetKind kind,
            int index,
            float effPower,
            bool isOvercharge,
            Vector3 specterPos)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;

            switch (kind)
            {
                case VmBossTargetKind.AncestralTree:
                {
                    if (World == null || World.GiantTree == null || Tree.IsResolved || Tree.Phase != GuardianPhase.Combate) return;
                    int raw = HeroHitOnElement(VaelMoraCombatRules.TreeLevel, VaelMoraCombatRules.TreeDef, ElementType.Dark, RelativeArc.Front, 1f, Mathf.Max(0.4f, effPower));
                    int dealt = Tree.ApplyDamageToBody(TreeTrunkDamage(raw));
                    if (dealt > 0)
                    {
                        bool critVisual = _lastHitWasCrit || (TreeFight != null && TreeFight.CoreOpen);
                        Vector3 trunk = World.GiantTree.position;
                        Vector3 toSpecter = Flat(specterPos - trunk);
                        Vector3 hitPos = trunk + (toSpecter.sqrMagnitude > 0.01f ? toSpecter.normalized * Mathf.Min(AncestralTreeBodyRadius * 0.65f, 3.6f) : Vector3.zero) + Vector3.up * 2.3f;
                        SpawnVoidSpecterBossHitFeedback(hitPos, World.GiantTree, dealt, ElementType.Dark, critVisual, isOvercharge, specterPos);
                        TreeModel?.PlayHit();
                        if (Tree.IsResolved)
                        {
                            MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, trunk + Vector3.up * 2.5f, 1.0f);
                            ClearLockedBossTarget();
                            OnTreeResolved();
                        }
                        else
                        {
                            MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, hitPos, 0.72f);
                        }
                    }
                    break;
                }
                case VmBossTargetKind.TreeSoldier:
                {
                    var s = FindTreeSoldierById(index);
                    if (s == null || TreeFight == null) return;
                    int raw = HeroHitOnElement(VaelMoraCombatRules.TreeLevel, VaelMoraCombatRules.TreeDef / 2, ElementType.Dark, RelativeArc.Front, 1f, Mathf.Max(0.4f, effPower));
                    int hpBefore = s.Hp;
                    _bossStrikeTreeEv.Clear();
                    TreeFight.DamageSoldier(s, raw, _bossStrikeTreeEv);
                    int dealt = Mathf.Max(0, hpBefore - Mathf.Max(0, s.Hp));
                    for (int i = 0; i < _bossStrikeTreeEv.Count; i++)
                        if (_treeVfx != null) PresentTreeEvent(_bossStrikeTreeEv[i], feet);
                    _bossStrikeTreeEv.Clear();

                    if (dealt > 0)
                    {
                        Vector3 sp = GetTreeSoldierWorldPos(s);
                        Transform st = _treeSoldierGo.TryGetValue(s.Id, out var sgo) && sgo != null ? sgo.transform : null;
                        SpawnVoidSpecterBossHitFeedback(sp + Vector3.up * (2.2f * s.Scale), st, dealt, ElementType.Dark, _lastHitWasCrit, isOvercharge, specterPos);
                        if (st != null)
                        {
                            var bm = st.GetComponentInChildren<VaelMoraBossModel>(true);
                            if (bm != null && s.Alive) bm.PlayHit();
                        }
                        if (!s.Alive && _lockedBossKind == VmBossTargetKind.TreeSoldier && _lockedBossIndex == s.Id)
                        {
                            ClearLockedBossTarget();
                            _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
                        }
                    }
                    break;
                }
                case VmBossTargetKind.CosmicSerpent:
                {
                    if (World == null || World.SerpentRoot == null || SerpentFight.IsResolved || SerpentFight.Phase != GuardianPhase.Combate) return;
                    if (SerpentCombat == null)
                        BeginSerpentCombat(feet);
                    if (SerpentCombat == null || SerpentCombat.Defeated) return;

                    int hIdx = ResolveBestSerpentHeadIndex(specterPos, index);
                    var side = (SerpentSide)Mathf.Clamp(hIdx, 0, 2);
                    int raw = HeroHitOnElement(VaelMoraCombatRules.SerpentLevel, VaelMoraCombatRules.SerpentHeadDef, ElementType.Dark, RelativeArc.Front, 1f, Mathf.Max(0.4f, effPower));
                    int dealt = SerpentCombat.Damage(side, raw);
                    if (dealt > 0)
                    {
                        var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                        Vector3 hitPos = (rig != null && rig.Heads[hIdx] != null && rig.Heads[hIdx].position.y <= _serpFloorY + 14f)
                            ? rig.Heads[hIdx].position + Vector3.up * 1.2f
                            : SerpentFrontAltarAimPoint() + Vector3.up * 1.4f;
                        Transform flashT = SerpentModel != null && SerpentModel.Model != null ? SerpentModel.Model.transform : World.SerpentRoot;
                        bool critVisual = _lastHitWasCrit || (side == SerpentSide.Meio && SerpentCombat.MidDownIsSpecialWindow);
                        SpawnVoidSpecterBossHitFeedback(hitPos, flashT, dealt, ElementType.Dark, critVisual, isOvercharge, specterPos);
                        SerpentModel?.Model?.PlayHit();
                        if (SerpentCombat.Defeated)
                        {
                            MysticAudioRuntimeService.PlayMonster("boss_serpente_cosmica", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, hitPos, 1.0f);
                            ClearLockedBossTarget();
                            ResolveSerpentCombat();
                        }
                        else
                        {
                            MysticAudioRuntimeService.PlayMonster("boss_serpente_cosmica", PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, hitPos, 0.72f);
                        }
                    }
                    break;
                }
                case VmBossTargetKind.ArenaBoss:
                {
                    if (Mode != VmMode.Arena || ArenaFight == null || _arenaDone) return;
                    int raw = HeroHitOnElement(VaelMoraCombatRules.CrystalGuardianLevel, VaelMoraCombatRules.CrystalGuardianDef, ElementType.Dark, RelativeArc.Front, 1f, Mathf.Max(0.4f, effPower));
                    if (Vael != null)
                    {
                        int hpBefore = Vael.Fight != null ? Vael.Fight.Hp : 0;
                        bool landed = Vael.HeroStrike(raw, isOvercharge, specterPos, 64f, ranged: true);
                        if (!landed) return;
                        int dealt = Mathf.Max(1, hpBefore - (Vael.Fight != null ? Vael.Fight.Hp : 0));
                        Vector3 hitPos = Vael.Fight != null && Vael.Fight.CrystalVulnerable ? Vael.CrystalPosition : (Vael.BossPosition + Vector3.up * 2.4f);
                        SpawnVoidSpecterBossHitFeedback(hitPos, Vael.Model != null ? Vael.Model.transform : null, dealt, ElementType.Dark, _lastHitWasCrit, isOvercharge, specterPos, spawnDamagePopup: false);
                        if (Vael.Defeated)
                        {
                            MysticAudioRuntimeService.PlayMonster("boss_guardiao_cristal", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, hitPos, 1.0f);
                            ClearLockedBossTarget();
                        }
                        else
                        {
                            MysticAudioRuntimeService.PlayMonster("boss_guardiao_cristal", PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, hitPos, 0.72f);
                        }
                        return;
                    }
                    if (World == null || World.CrystalGuardian == null) return;
                    bool wasShield = ArenaFight.ShieldUp;
                    int prevHp = ArenaFight.Hp;
                    float prevShield = ArenaFight.Shield;
                    ArenaFight.ApplyHit(raw, isOvercharge);
                    int dealtCg = Mathf.Max(1, (prevHp - ArenaFight.Hp) + Mathf.RoundToInt(Mathf.Max(0f, prevShield - ArenaFight.Shield)));
                    SpawnVoidSpecterBossHitFeedback(World.CrystalGuardian.position + Vector3.up * 2.6f, World.CrystalGuardian, dealtCg, ElementType.Dark, _lastHitWasCrit, isOvercharge, specterPos);
                    if (wasShield && !ArenaFight.ShieldUp)
                    {
                        _hud?.Toast(Ui("vaelmora.ui.guardian_shield_broken"), 1.8f);
                        _audio?.Play(_audio.DeepImpact, 1f, 1.2f);
                        if (GuardianBoss != null) GuardianBoss.PlayStagger();
                    }
                    else if (GuardianBoss != null)
                    {
                        GuardianBoss.PlayHit();
                    }
                    if (ArenaFight.Defeated)
                    {
                        MysticAudioRuntimeService.PlayMonster("boss_guardiao_cristal", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, World.CrystalGuardian.position, 1.0f);
                        ClearLockedBossTarget();
                        OnArenaGuardianDefeated();
                    }
                    break;
                }
            }
        }

        private void SpawnVoidSpecterBossHitFeedback(
            Vector3 impactPos,
            Transform flashTarget,
            int dealt,
            ElementType element,
            bool isCrit,
            bool heavy,
            Vector3 specterPos,
            bool spawnDamagePopup = true)
        {
            if (spawnDamagePopup && dealt > 0)
            {
                RelativeArc? bossArc = flashTarget != null
                    ? TacticalTerrainRules.ComputeArc(specterPos.x, specterPos.z, flashTarget.position.x, flashTarget.position.z, flashTarget.eulerAngles.y)
                    : (RelativeArc?)null;
                var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(impactPos, dealt, popKind, isCrit, attackArc: bossArc);
                if (_lastWetElementalMod.IsModified && !string.IsNullOrEmpty(_lastWetElementalMod.ShortTagPt))
                    FloatingDamageNumberSystem.Spawn(impactPos + Vector3.up * 0.85f, 0,
                        _lastWetElementalMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                        false, false, _lastWetElementalMod.ShortTagPt);
            }
            if (Application.isPlaying)
            {
                VisceralCombatImpactController.PlayStaggeredHitSequence(
                    impactPos, specterPos, element, isCrit,
                    spawnBlood: false,
                    intensity: heavy ? 1.18f : 1.02f,
                    allowHitStop: false);
                if (flashTarget != null)
                    TargetHitFlash.Flash(flashTarget, isCrit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, isCrit || heavy ? 0.12f : 0.09f);
                SkillWorldVfx.Impact(
                    impactPos, impactPos.y - 1.2f,
                    isCrit ? new Color(1.0f, 0.85f, 0.25f) : new Color(0.62f, 0.30f, 0.96f),
                    Color.white, isCrit ? 1.15f : 0.88f, 1.15f);
            }
            _audio?.Play(_audio.Impact, heavy ? 0.80f : 0.60f, isCrit ? 1.15f : (heavy ? 0.88f : 1.0f));
        }

        private void ApplyVoidSpecterBoltHitOnSurfaceMob(SurfaceMob m, float power, bool heavy, Vector3 specterPos)
        {
            if (m == null || !m.Alive || m.T == null || _hero == null) return;
            Vector3 ep = m.T.position;
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(specterPos.y, ep.y);
            var arc = TacticalTerrainRules.ComputeArc(specterPos.x, specterPos.z, ep.x, ep.z, m.T.eulerAngles.y);
            float arcMult = Session != null && Session.Rng != null
                ? TacticalTerrainRules.RollArcMultiplier(arc, 0, Session.Rng)
                : (arc == RelativeArc.Back ? 1.25f : arc == RelativeArc.Flank ? 1.12f : 1.0f);

            var mu = MobUnitFor(m);
            int dmg = HeroHitOnElement(mu.Level, mu.EffectiveDef, ElementType.Dark, arc, heightMult * arcMult, power);
            if (m.Kind == VaelMoraMobKind.TroncoEscudo)
            {
                var to = Flat(ep - specterPos);
                float ang = to.sqrMagnitude > 0.001f ? Vector3.Angle(m.T.forward, -to.normalized) : 0f;
                dmg = TreeMobRules.ApplyShieldTrunkDamage(dmg, ang, heavy, ref m.HeavyHits, ref m.ShieldBroken);
                if (m.ShieldBroken)
                {
                    foreach (var tr in m.T.GetComponentsInChildren<Transform>(true))
                        if (tr.name == "BranchShield") { tr.gameObject.SetActive(false); break; }
                }
            }

            m.Aggro = true;
            m.HitThisFrame = true;
            m.LastAttackerIsPartner = false;
            m.ShowBarTimer = 6.0f;

            var rank = m.Def != null && m.Def.IsElite ? StatusTargetRank.General : StatusTargetRank.Common;
            float poisonSec = MapStatusRules.ResolveDurationFor(ClonePathCatalog.VazInvocarEspectro, StatusEffectType.Poison, rank);
            if (poisonSec > 0.05f)
            {
                MapStatusRules.ApplyOrRefresh(m.Statuses, StatusEffectType.Poison, poisonSec);
                FloatingDamageNumberSystem.Spawn(ep + Vector3.up * (MobHeight(m.Kind) + 0.5f), 0, DamagePopupKind.Status, false, false, StatusEffectType.Poison.ToString().ToUpperInvariant());
                SfxEventRouter.TryPlayBestRef(
                    SfxSkillResolver.StatusApplyRefs(ClonePathCatalog.VazInvocarEspectro, StatusEffectType.Poison),
                    ep,
                    0.72f);
            }

            if (_lastWetElementalMod.IsModified && !string.IsNullOrEmpty(_lastWetElementalMod.ShortTagPt))
                FloatingDamageNumberSystem.Spawn(ep + Vector3.up * (MobHeight(m.Kind) + 1.15f), 0,
                    _lastWetElementalMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                    false, false, _lastWetElementalMod.ShortTagPt);

            DamageMobDetailed(m, dmg, heavy, isSkill: false, ElementType.Dark, specterPos, _lastHitWasCrit, fromPartner: true, attacker: _heroUnit, attackArc: arc);
        }

        // ================================================================ Casting Time (SkillCastRules) + VFX de 24 Arquétipos
        private PlayerCastBarHud ResolveVmCastBarHud()
        {
            if (_unifiedCompactHud != null && _unifiedCompactHud.CastBarHud != null)
                return _unifiedCompactHud.CastBarHud;
            return CompactSceneVitalsAndClassBarHud.ActiveInstance != null
                ? CompactSceneVitalsAndClassBarHud.ActiveInstance.CastBarHud
                : null;
        }

        private SkillVfxLayers ResolveVmHeroVfxLayers()
        {
            if (_hero == null) return null;
            var layers = _hero.GetComponent<SkillVfxLayers>();
            if (layers == null && Application.isPlaying)
                layers = _hero.gameObject.AddComponent<SkillVfxLayers>();
            return layers;
        }

        private bool ResolveVmHeroIsFemale()
        {
            if (_heroAnim != null) return _heroAnim.ResolveEffectiveIsFemale();
            if (Session?.Avatar != null && Session.Avatar.IsConfigured) return Session.Avatar.IsFemale;
            return Session?.Journey != null && Session.Journey.HeroIsFemale;
        }

        private float ResolveVmCastMoveSpeedMultiplier()
        {
            if (!IsVmHeroCastingActive || _activeVmCast.Spec == null) return 1f;
            return SkillCastRules.ResolveMovementSpeedMultiplier(_activeVmCast.Spec.MovementMode);
        }

        private void NotifyVmHeroHitDuringCast()
        {
            if (IsVmHeroCastingActive) _vmHeroTookHitDuringCast = true;
        }

        private void ClearVmCastState()
        {
            _activeVmCast = null;
            _activeVmCastSlot = null;
            _activeVmCastSlotIndex = -1;
            _activeVmCastMob = null;
            _activeVmCastBossKind = VmBossTargetKind.None;
            _activeVmCastBossIndex = -1;
            _activeVmCastIsSupport = false;
            _activeVmCastIsFreeCast = false;
            _activeVmCastIsAbyssLegacy = false;
            _activeVmCastMoveHeldAtStart = false;
            _vmHeroTookHitDuringCast = false;
        }

        private void CancelVmActiveCast(string reason, bool silent = false)
        {
            if (_activeVmCast == null) return;
            string sid = _activeVmCastSlot != null ? _activeVmCastSlot.SkillId : _activeVmCast.SkillId;
            string school = _activeVmCast.Spec != null ? _activeVmCast.Spec.CastAnimationSchool : "";
            if (_activeVmCast.IsActive)
                SkillCastRules.TryCancelCast(_activeVmCast, reason ?? "cancel", out _);
            if (!silent)
            {
                Vector3 pos = _hero != null ? _hero.position : Vector3.zero;
                SfxBus.RaiseCastInterrupt(sid ?? "", school, pos, reason ?? "");
                ResolveVmCastBarHud()?.InterruptCastDisplay(reason ?? "");
            }
            else
            {
                ResolveVmCastBarHud()?.Hide();
            }
            ResolveVmHeroVfxLayers()?.CancelCastChannelLoop();
            _heroWeapon?.ExtinguishWeaponFlame(0.20f);
            _heroAnim?.CancelCastAnimation();
            ClearVmCastState();
        }

        private bool TryStartVmSkillCast(
            int slotIndex,
            ClassSkillBarSlotData s,
            SurfaceMob targetMob,
            VmBossTargetKind bossKind,
            int bossIndex,
            bool isSupport,
            bool isFreeCast,
            bool isAbyssLegacy)
        {
            if (s == null || _heroUnit == null || IsVmHeroCastingActive) return false;
            if (SkillCastRules.HasHardCcInterruptingCast(_heroUnit)) return false;

            string deliveryKind = SkillCastRules.InferDeliveryKind(s.SkillId, s.Description, s.RangeMax, s.IsHeal, s.IsSelfOrPartyBuff, s.IsAreaOfEffect);
            var spec = SkillCastRules.ResolveSpec(s.SkillId, s.RequiredLevel, s.MpCost, deliveryKind);
            float effectiveCast = SkillCastRules.ComputeEffectiveCastSeconds(_heroUnit, spec.BaseCastSeconds);
            if (spec.BaseCastSeconds <= 0f || effectiveCast <= 0f) return false;

            // Regra absoluta de Casting Time: NUNCA deduzir MP, CD ou GCD no início — somente em CastStatePhase.Completed!
            _activeVmCast = SkillCastRules.BeginCast(spec, _heroUnit, releaseDurationSeconds: 0f);
            _activeVmCastSlot = s;
            _activeVmCastSlotIndex = slotIndex;
            _activeVmCastMob = targetMob;
            _activeVmCastBossKind = bossKind;
            _activeVmCastBossIndex = bossIndex;
            _activeVmCastIsSupport = isSupport;
            _activeVmCastIsFreeCast = isFreeCast;
            _activeVmCastIsAbyssLegacy = isAbyssLegacy;
            _activeVmCastMoveHeldAtStart = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.04f;
            _vmHeroTookHitDuringCast = false;

            _clickMoveGoal = null;
            SkillVfxLayers.NoteSkillElement(s.SkillId, s.Element);
            SkillVfxLayers.NoteSkillArchetype(s.SkillId, SkillVfxArchetypeCatalog.ResolveForSkill(s.SkillId, s.Element, s.IsHeal, s.IsSelfOrPartyBuff));

            float circleRadius = s.IsAreaOfEffect ? Mathf.Clamp(SkillDeliveryRules.ForSlot(s).VisualRadiusMeters, 1.4f, 4.2f) : 1.5f;
            ResolveVmHeroVfxLayers()?.StartCastChannelLoop(s.SkillId, spec.CastAnimationSchool, s.Element, _activeVmCast.TotalCastSeconds, circleRadius);
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                _heroWeapon?.IgniteWeaponFlame(
                    flamePal,
                    SamuraiFlameBladeRules.ComputePreCastIgniteDuration(flamePal, _activeVmCast.TotalCastSeconds),
                    isPreCastCharge: true);
            }
            ResolveVmCastBarHud()?.BeginCastDisplay(_activeVmCast, s.DisplayName, s.OwnerClassId);
            SfxBus.RaiseCastStart(s.SkillId, spec.CastAnimationSchool, _hero != null ? _hero.position : Vector3.zero, _activeVmCast.TotalCastSeconds);
            _heroAnim?.PlayCastChannelLoop(s.SkillId, spec.CastAnimationSchool, ResolveVmHeroIsFemale());
            return true;
        }

        private void TickVmActiveCast(float dt)
        {
            if (_activeVmCast == null || !_activeVmCast.IsActive) return;

            if (_heroUnit == null || _hero == null || Mode == VmMode.Dead || Mode == VmMode.Dialogue || Mode == VmMode.Tribunal || IsVaelMoraMenuOpen || BossVideoBlocking)
            {
                CancelVmActiveCast("aborted", silent: true);
                return;
            }

            var gp = Gamepad.current;
            bool explicitCancel = GameInputBindings.WasPressed(GameInputAction.Cancel)
                || (gp != null && gp.buttonEast.wasPressedThisFrame);
            if (explicitCancel)
            {
                CancelVmActiveCast("cancel", silent: false);
                return;
            }

            Vector2 moveVec = UIInputBlocker.AreGameplayKeysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool hasMoveInput = moveVec.sqrMagnitude > 0.04f;
            if (!hasMoveInput) _activeVmCastMoveHeldAtStart = false;
            bool jumpPressed = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.WasJumpPressed();
            bool moved = jumpPressed || (hasMoveInput && (!_activeVmCastMoveHeldAtStart || _activeVmCast.ElapsedSeconds >= 0.14f));

            if (_activeVmCastMob != null && _activeVmCastMob.Alive && _activeVmCastMob.T != null)
            {
                var to = Flat(_activeVmCastMob.T.position - _hero.position);
                if (to.sqrMagnitude > 0.001f) _hero.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            }

            bool hardCc = SkillCastRules.HasHardCcInterruptingCast(_heroUnit);
            bool tookHit = _vmHeroTookHitDuringCast;
            _vmHeroTookHitDuringCast = false;

            int prevPushbacks = _activeVmCast.PushbacksApplied;
            SkillCastRules.TryAdvanceCast(_activeVmCast, dt, moved, hardCc, tookHit, out CastStatePhase nextPhase);

            if (_activeVmCast.PushbacksApplied > prevPushbacks)
            {
                float pbSec = _activeVmCast.Spec != null ? _activeVmCast.Spec.PushbackPerHitSeconds : SkillCastRules.DefaultPushbackSeconds;
                ResolveVmCastBarHud()?.NotifyPushback(pbSec, _activeVmCast.PushbacksApplied);
            }

            switch (nextPhase)
            {
                case CastStatePhase.Channeling:
                case CastStatePhase.Releasing:
                    ResolveVmCastBarHud()?.UpdateCastDisplay(_activeVmCast);
                    ResolveVmHeroVfxLayers()?.UpdateCastChannelLoop(_activeVmCast.Progress01, dt);
                    break;
                case CastStatePhase.Interrupted:
                    CancelVmActiveCast(_activeVmCast.CancelReason, silent: false);
                    break;
                case CastStatePhase.Completed:
                    CompleteAndDispatchVmActiveCast();
                    break;
            }
        }

        private void CompleteAndDispatchVmActiveCast()
        {
            var slot = _activeVmCastSlot;
            var cast = _activeVmCast;
            int slotIndex = _activeVmCastSlotIndex;
            var mob = _activeVmCastMob;
            var bossKind = _activeVmCastBossKind;
            int bossIndex = _activeVmCastBossIndex;
            bool isSupport = _activeVmCastIsSupport;
            bool isFreeCast = _activeVmCastIsFreeCast;
            bool isAbyssLegacy = _activeVmCastIsAbyssLegacy;

            if (slot == null || cast == null || _heroUnit == null)
            {
                CancelVmActiveCast("aborted", silent: true);
                return;
            }

            bool committedOk = SkillCastRules.TryCommitCastCompletionResources(
                _heroUnit, cast, slot.MpCost, slot.CooldownTotalSeconds, triggerGlobalCooldown: true);
            if (!committedOk)
            {
                CancelVmActiveCast("insufficient_mp", silent: false);
                _hud?.Toast(LocalizationCatalog.T($"MP insuficiente para concluir {slot.DisplayName}!", $"Not enough MP to finish {slot.DisplayName}!", Lang), 1.5f);
                return;
            }

            float cd = Mathf.Max(0.5f, slot.CooldownTotalSeconds);
            if (slotIndex >= 0 && slotIndex < _skillCd.Length) _skillCd[slotIndex] = cd;
            for (int k = 0; k < _skillCd.Length; k++)
                _skillCd[k] = Mathf.Max(_skillCd[k], CombatUnitState.GlobalCooldownSeconds);
            LastCastSkillId = slot.SkillId;
            if (!VoidSpecterSummonRules.IsVoidSpecterSkill(slot.SkillId)
                && slot.InflictsStatus != StatusEffectType.None
                && MapStatusRules.IsPositive(slot.InflictsStatus)
                && MapStatusRules.IsSupportedOnMap(slot.InflictsStatus))
                ApplyPartyPositiveStatus(slot.SkillId, slot.InflictsStatus);

            string school = cast.Spec != null ? cast.Spec.CastAnimationSchool : "";
            SfxBus.RaiseCastRelease(slot.SkillId, school, _hero != null ? _hero.position : Vector3.zero);
            ResolveVmCastBarHud()?.CompleteCastDisplay();
            ResolveVmHeroVfxLayers()?.CompleteCastChannelLoop();
            _heroAnim?.PlayCastRelease(slot.SkillId, school, ResolveVmHeroIsFemale());
            ClearVmCastState();

            if (isAbyssLegacy)
            {
                DispatchLegacySkillPayload(slotIndex, slot, alreadyPaid: true);
                return;
            }
            if (isSupport)
            {
                ExecuteSupportSkill(slot, alreadyPaid: true);
                return;
            }
            if (isFreeCast)
            {
                ExecuteFreeCastSurfaceSkill(slotIndex, slot, SkillDeliveryRules.ForSlot(slot), alreadyPaid: true);
                return;
            }
            if (bossKind != VmBossTargetKind.None && IsBossTargetValid(bossKind, bossIndex))
            {
                ExecuteTypedSurfaceSkillOnBoss(slotIndex, slot, bossKind, bossIndex, alreadyPaid: true);
                return;
            }
            if (mob != null && mob.Alive && mob.T != null)
            {
                ExecuteTypedSurfaceSkill(slotIndex, slot, mob, alreadyPaid: true);
                return;
            }
            ExecuteFreeCastSurfaceSkill(slotIndex, slot, SkillDeliveryRules.ForSlot(slot), alreadyPaid: true);
        }

        private void SpawnVmArchetypeSkillVfx(ClassSkillBarSlotData s, Vector3 impactPos, float radius = 2.6f, float intensity = 1.0f)
        {
            if (s == null || !Application.isPlaying) return;
            var archetype = SkillVfxArchetypeCatalog.ResolveForSkill(s.SkillId, s.Element, s.IsHeal, s.IsSelfOrPartyBuff);
            SkillVfxLayers.NoteSkillElement(s.SkillId, s.Element);
            SkillVfxLayers.NoteSkillArchetype(s.SkillId, archetype);
            var chor = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            Color primary = chor != null ? chor.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            Color secondary = chor != null ? chor.SecondaryColor : Color.white;
            float scale = chor != null ? chor.Scale : 1.0f;
            Vector3 heroPos = _hero != null ? _hero.position : impactPos;
            float gy = ProbeGround(impactPos + Vector3.up * 2.5f, out bool hit);
            float groundY = hit ? gy : impactPos.y;
            SkillWorldVfx.SpawnArchetypeImpact(s.SkillId, heroPos, impactPos, groundY, primary, secondary, scale, radius, intensity, s.Element);
        }

        // ================================================================ Escalamento de monstros (curva oficial + profundidade)
        /// <summary>
        /// Mantém o catálogo canônico (Lv.17–22 + bônus de profundidade 0..+3 = até Lv.25) para jogadores já upados,
        /// e evita parede impossível quando o jogador chega direto da Fase 1 em nível mais baixo, sempre preservando
        /// a progressão crescente quanto mais fundo o jogador avança no mapa ou na Grande Caverna.
        /// </summary>
        public int EffectiveMobLevel(VaelMoraMobDef d) => EffectiveMobLevel(d, 0);

        public int EffectiveMobLevel(SurfaceMob m) => m != null ? EffectiveMobLevel(m.Def, m.DepthLevelBonus) : Mathf.Max(1, HeroLevel);

        public int EffectiveMobLevel(VaelMoraMobDef d, int depthLevelBonus)
        {
            int bonus = Mathf.Max(0, depthLevelBonus);
            if (d == null) return Mathf.Max(1, HeroLevel + bonus);
            int canonicalLv = d.Level + bonus;
            int hl = HeroLevel;
            if (hl >= d.Level - 1) return canonicalLv;
            int speciesOffset = d.IsElite ? 2 : (d.Kind == VaelMoraMobKind.SlimeBruto || d.Kind == VaelMoraMobKind.GuardiaoCristalBosque ? 1 : 0);
            return Mathf.Clamp(hl + speciesOffset + bonus, 1, canonicalLv);
        }

        public CombatUnitState MobUnitFor(VaelMoraMobDef d) => MobUnitFor(d, 0);

        public CombatUnitState MobUnitFor(SurfaceMob m) => MobUnitFor(m?.Def, m != null ? m.DepthLevelBonus : 0);

        public CombatUnitState MobUnitFor(VaelMoraMobDef d, int depthLevelBonus)
        {
            int effLv = EffectiveMobLevel(d, depthLevelBonus);
            var key = (d.Kind, effLv);
            if (!_mobUnits.TryGetValue(key, out var u) || u == null || u.Level != effLv)
            {
                if (effLv == d.Level)
                {
                    u = VaelMoraCombatRules.MobUnit(d);
                }
                else
                {
                    var scaledDef = new VaelMoraMobDef
                    {
                        Kind = d.Kind, NamePt = d.NamePt, NameEn = d.NameEn, BehaviorPt = d.BehaviorPt,
                        Level = effLv, MaxHp = d.MaxHp, Atk = d.Atk, Def = d.Def,
                        MoveSpeed = d.MoveSpeed, IsElite = d.IsElite, IsPriorityTarget = d.IsPriorityTarget, AssetSlotId = d.AssetSlotId
                    };
                    u = VaelMoraCombatRules.MobUnit(scaledDef);
                }
                _mobUnits[key] = u;
            }
            return u;
        }

        public int MobMaxHp(VaelMoraMobDef d) => MobMaxHp(d, 0);

        public int MobMaxHp(SurfaceMob m) => MobMaxHp(m?.Def, m != null ? m.DepthLevelBonus : 0);

        public int MobMaxHp(VaelMoraMobDef d, int depthLevelBonus)
        {
            int effLv = EffectiveMobLevel(d, depthLevelBonus);
            if (effLv == d.Level) return VaelMoraCombatRules.MobMaxHp(d);
            return MobUnitFor(d, depthLevelBonus).MaxHp;
        }

        private bool RollCrit(RelativeArc arc = RelativeArc.Front) => UnityEngine.Random.value < ResolveHeroCritChance(_heroUnit, arc);

        private WetElementalModifierResult _lastWetElementalMod;

        public int HeroHitOn(int targetLevel, int targetDef, float flank = 1f)
            => HeroHitOnElement(targetLevel, targetDef, ElementType.Physical, RelativeArc.Front, flank, _curPower);

        public int HeroHitOnElement(int targetLevel, int targetDef, ElementType element, RelativeArc arc, float envMult, float power)
        {
            int offense = ResolveHeroOffenseStat(_heroUnit, element);
            _lastHitWasCrit = RollCrit(arc);
            int baseHit = VaelMoraCombatRules.HeroHit(HeroLevel, offense, targetLevel, targetDef, power, _lastHitWasCrit, envMult);
            LastHitDamage = WetEnvironmentElementalRules.ApplyToDamage(baseHit, element, LastCastSkillId, WorldWeatherCombatContext.EffectiveWetness01, out _lastWetElementalMod);
            return LastHitDamage;
        }

        public int HeroHitOnMob(VaelMoraMobDef d, int depthLevelBonus = 0) { var u = MobUnitFor(d, depthLevelBonus); return HeroHitOn(u.Level, u.EffectiveDef); }

        public float MobHitOnHero(SurfaceMob m, float mult = 1f) => MobHitOnHero(m?.Def, mult, m != null ? m.DepthLevelBonus : 0);

        public float MobHitOnHero(VaelMoraMobDef d, float mult = 1f, int depthLevelBonus = 0)
        {
            var u = MobUnitFor(d, depthLevelBonus);
            float raw = VaelMoraCombatRules.MobHit(u.Level, u.EffectiveAtk, HeroLevel, _heroUnit != null ? _heroUnit.EffectiveDef : 74, mult);
            if (_heroUnit?.Statuses != null && _heroUnit.Statuses.Count > 0)
                raw *= MapStatusRules.IncomingDamageMultiplier(_heroUnit.Statuses, physical: true);
            return Mathf.Max(1f, raw);
        }

        /// <summary>Mecânica de chefe/armadilha: valor em "por mil" da vida máxima (os números antigos eram sobre 1000 HP).</summary>
        public float Hazard(float perThousand) => VaelMoraCombatRules.HazardDamage(perThousand, HeroMaxHp);

        private float CurrentReach(float baseReach) => baseReach + _curReachBonus;

        // ================================================================ Pointer + Auto-Combate (mesma UX da Fase 1!)
        private void HandleSurfaceCombatPointer(Vector3 feet, bool menuOpen)
        {
            _clickedEnemyThisFrame = false;
            Camera cam = _cam != null ? _cam : Camera.main;
            if (menuOpen || cam == null || _hero == null) return;
            if (VitalCrystalHintOverlay.IsPointerOverInteractive()) return;
            var mouse = Mouse.current;
            if (mouse == null) return;

            bool leftPressed = mouse.leftButton.wasPressedThisFrame;
            bool rightPressed = mouse.rightButton.wasPressedThisFrame;
            if (!leftPressed && !rightPressed) return;
            if (UIInputBlocker.IsWorldPointerBlocked) return;

            // Movimento em Vael-Mora é exclusivo pelas Setas / WASD / Gamepad (zero clique-para-andar no chão).
            // Clicar 1x ou 2x em cima de um monstro ou Boss com botão ESQUERDO ou DIREITO trava, aproxima e auto-ataca continuamente!
            SurfaceMob clickedMob = (_hoveredMob != null && _hoveredMob.Alive) ? _hoveredMob : null;
            VmBossTargetKind clickedBossKind = (_hoveredBossKind != VmBossTargetKind.None && IsBossTargetValid(_hoveredBossKind, _hoveredBossIndex))
                ? _hoveredBossKind
                : VmBossTargetKind.None;
            int clickedBossIdx = _hoveredBossIndex;

            if (clickedMob == null && clickedBossKind == VmBossTargetKind.None)
            {
                Vector2 mp = mouse.position.ReadValue();
                Ray ray = cam.ScreenPointToRay(mp);
                var mob = FindMobUnderCursor(ray);
                if (mob != null && mob.Alive)
                {
                    clickedMob = mob;
                }
                else if (FindBossUnderCursor(ray, out var bossKind, out int bossIdx) && IsBossTargetValid(bossKind, bossIdx))
                {
                    clickedBossKind = bossKind;
                    clickedBossIdx = bossIdx;
                }
                else if (FindBossUnderScreenPoint(mp, cam, out var screenBossKind, out int screenBossIdx) && IsBossTargetValid(screenBossKind, screenBossIdx))
                {
                    clickedBossKind = screenBossKind;
                    clickedBossIdx = screenBossIdx;
                }
            }

            if (clickedMob != null)
            {
                var intent = AutoCombatRules.ResolveWorldClickIntent(leftPressed, rightPressed, true);
                if (intent != WorldPointerClickIntent.None)
                {
                    _lockedTarget = clickedMob;
                    ClearLockedBossTarget();
                    _queuedSkillSlot = -1;
                    _clickMoveGoal = null;
                    _autoRetargetSeconds = 0f;
                    _clickedEnemyThisFrame = true;
                    _explicitClickedTarget = true;
                    _autoHuntChainActive = true;
                    _bufferedAttack = true;
                    _vmAutoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
                    if (intent == WorldPointerClickIntent.AttackEnemyAutoChain)
                        CameraOrbitInput.CancelGesture();
                }
                return;
            }

            if (clickedBossKind != VmBossTargetKind.None)
            {
                var intent = AutoCombatRules.ResolveWorldClickIntent(leftPressed, rightPressed, true);
                if (intent != WorldPointerClickIntent.None)
                {
                    _lockedTarget = null;
                    _lockedBossKind = clickedBossKind;
                    _lockedBossIndex = clickedBossIdx;
                    _queuedSkillSlot = -1;
                    _clickMoveGoal = null;
                    _autoRetargetSeconds = 0f;
                    _clickedEnemyThisFrame = true;
                    _explicitClickedTarget = true;
                    _autoHuntChainActive = true;
                    _bufferedAttack = true;
                    _vmAutoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
                    if (intent == WorldPointerClickIntent.AttackEnemyAutoChain)
                        CameraOrbitInput.CancelGesture();
                }
                return;
            }

            if (leftPressed && !rightPressed && !CameraOrbitInput.IsOrbiting)
            {
                _lockedTarget = null;
                ClearLockedBossTarget();
                _queuedSkillSlot = -1;
                _explicitClickedTarget = false;
                _autoHuntChainActive = false;
                _bufferedAttack = false;
                _autoRetargetSeconds = 0f;
            }
        }

        private bool IsVmMobUnreachable(SurfaceMob m)
        {
            if (m == null || _vmUnreachableMobs.Count == 0) return false;
            if (!_vmUnreachableMobs.TryGetValue(m, out float until)) return false;
            if (Time.unscaledTime < until) return true;
            _vmUnreachableMobs.Remove(m);
            return false;
        }

        private void MarkVmMobUnreachable(SurfaceMob m)
        {
            if (m == null) return;
            float now = Time.unscaledTime;
            if (_vmUnreachableMobs.Count > 0)
            {
                _vmUnreachablePrune.Clear();
                foreach (var kv in _vmUnreachableMobs)
                {
                    if (kv.Key == null || !kv.Key.Alive || kv.Key.T == null || now >= kv.Value)
                        _vmUnreachablePrune.Add(kv.Key);
                }
                for (int i = 0; i < _vmUnreachablePrune.Count; i++)
                    _vmUnreachableMobs.Remove(_vmUnreachablePrune[i]);
                _vmUnreachablePrune.Clear();
            }
            _vmUnreachableMobs[m] = now + AutoAttackToggleRules.UnreachableCooldownSeconds;
        }

        private void ResetVmMobStuckTracker()
        {
            _vmStuckMob = null;
            _vmStuckTimer = 0f;
        }

        private SurfaceMob FindAutoSurfaceMob(Vector3 from, float maxSurfaceDist, bool engagedOnly)
        {
            SurfaceMob best = null;
            float bestScore = float.MaxValue;
            Vector2 f = new Vector2(from.x, from.z);
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                if (engagedOnly && !m.Aggro) continue;
                if (IsVmMobUnreachable(m)) continue;
                Vector3 mp = m.T.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(from.y, mp.y)) continue;
                float radius = Mathf.Max(0.5f, m.Body);
                float surf = AutoCombatRules.SurfaceDistance(f, new Vector2(mp.x, mp.z), radius);
                if (surf > maxSurfaceDist) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(from, mp, _hero, m.T)) continue;
                float score = AutoCombatRules.TargetScore(surf, m.Def != null && m.Def.IsElite, false, m.Aggro);
                if (score < bestScore) { bestScore = score; best = m; }
            }
            return best;
        }

        /// <summary>
        /// Combate automático na superfície e na arena (idêntico a KharDunWorldCombatController.TickHeroEngage):
        /// - Clique ESQUERDO ou DIREITO (1x ou 2x) em cima do monstro ou Boss: aproxima automaticamente e auto-ataca continuamente.
        /// - Movimento livre é exclusivo pelas Setas / WASD / Gamepad (zero clique-para-andar no chão).
        /// - Skills [1–8]: miram automaticamente no Boss/Soldado ou inimigo vivo mais próximo.
        /// </summary>
        private Vector3 TickSurfaceAutoEngage(float dt, Vector3 feet, bool movingWithKeys, bool keysBlocked)
        {
            bool enemyClickedNow = !keysBlocked && _clickedEnemyThisFrame;

            bool manualEscapePressed = !keysBlocked && !IsVmHeroCastingActive && GameInputBindings.WasPressed(GameInputAction.Cancel);
            if (manualEscapePressed)
            {
                _autoRetargetSeconds = 0f;
                ResetVmMobStuckTracker();
                _autoHuntChainActive = false;
                _explicitClickedTarget = false;
                _lockedTarget = null;
                ClearLockedBossTarget();
                _queuedSkillSlot = -1;
                _bufferedAttack = false;
            }
            else if (!IsVmHeroCastingActive && movingWithKeys && !enemyClickedNow)
            {
                // Soft-Lock fluido (paridade Khar-Dûn): WASD/Setas movem livremente sem apagar alvo travado,
                // fila de skill [1-8], ataque em buffer ou cadeia de auto-caça enquanto o alvo estiver vivo no alcance!
                _autoRetargetSeconds = 0f;
                ResetVmMobStuckTracker();
                var softSlots = _queuedSkillSlot >= 0 ? GetLiveSkillSlots() : null;
                ClassSkillBarSlotData softSlot = softSlots != null && _queuedSkillSlot < softSlots.Count ? softSlots[_queuedSkillSlot] : null;
                float activeReach = ResolveHeroSlotRangeMeters(softSlot);
                Vector2 feet2 = new Vector2(feet.x, feet.z);

                if (_lockedTarget != null)
                {
                    bool mobAlive = _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy;
                    float mobSurfDist = mobAlive
                        ? AutoCombatRules.SurfaceDistance(feet2, new Vector2(_lockedTarget.T.position.x, _lockedTarget.T.position.z), Mathf.Max(0.55f, _lockedTarget.Body))
                        : 999f;
                    float mobSoftLockMax = Mathf.Max(CombatFluidityRules.SoftLockMaxBreakDistanceMeters, activeReach + 2.0f);
                    float mobCheckDist = mobSurfDist <= mobSoftLockMax
                        ? Mathf.Min(mobSurfDist, CombatFluidityRules.SoftLockMaxBreakDistanceMeters)
                        : mobSurfDist;
                    if (!CombatFluidityRules.ShouldKeepSoftLockWhileMoving(mobAlive, mobCheckDist, false))
                    {
                        _lockedTarget = null;
                        _explicitClickedTarget = false;
                        _autoHuntChainActive = false;
                        _queuedSkillSlot = -1;
                        _bufferedAttack = false;
                    }
                }

                if (_lockedBossKind != VmBossTargetKind.None)
                {
                    bool bossAlive = TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, feet, out Vector3 bossCheckPos, out _, out float bossCheckR, out _, out _);
                    float bossSurfDist = bossAlive
                        ? AutoCombatRules.SurfaceDistance(feet2, new Vector2(bossCheckPos.x, bossCheckPos.z), bossCheckR)
                        : 999f;
                    float bossSoftLockMax = Mathf.Max(CombatFluidityRules.SoftLockMaxBreakDistanceMeters, activeReach + 2.0f);
                    if (bossAlive && _lockedBossKind == VmBossTargetKind.CosmicSerpent && activeReach >= 6f)
                        bossSoftLockMax = Mathf.Max(bossSoftLockMax, Mathf.Max(34f, activeReach + 18f));
                    else if (bossAlive && _lockedBossKind == VmBossTargetKind.ArenaBoss && Vael != null && Vael.Fight != null && Vael.Fight.CrystalVulnerable && activeReach >= 6f)
                        bossSoftLockMax = Mathf.Max(bossSoftLockMax, activeReach + 30f);

                    float bossCheckDist = bossSurfDist <= bossSoftLockMax
                        ? Mathf.Min(bossSurfDist, CombatFluidityRules.SoftLockMaxBreakDistanceMeters)
                        : bossSurfDist;
                    if (!CombatFluidityRules.ShouldKeepSoftLockWhileMoving(bossAlive, bossCheckDist, false))
                    {
                        ClearLockedBossTarget();
                        _explicitClickedTarget = false;
                        _autoHuntChainActive = false;
                        _queuedSkillSlot = -1;
                        _bufferedAttack = false;
                    }
                }
            }

            if (_lockedTarget != null && (!_lockedTarget.Alive || _lockedTarget.T == null || !_lockedTarget.T.gameObject.activeInHierarchy))
            {
                _lockedTarget = null;
                _explicitClickedTarget = false;
                _queuedSkillSlot = -1;
                ResetVmMobStuckTracker();
                _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
            }
            if (_lockedBossKind != VmBossTargetKind.None && !IsBossTargetValid(_lockedBossKind, _lockedBossIndex))
            {
                ClearLockedBossTarget();
                _explicitClickedTarget = false;
                _queuedSkillSlot = -1;
                _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
            }

            if (!movingWithKeys && _lockedTarget == null && _lockedBossKind == VmBossTargetKind.None && _autoHuntChainActive)
            {
                if (FindAutoBossTarget(feet, AutoHuntChainRadiusMeters, out var nextBoss, out int nextBossIdx, out _))
                {
                    _lockedBossKind = nextBoss;
                    _lockedBossIndex = nextBossIdx;
                    _queuedSkillSlot = -1;
                    _autoRetargetSeconds = 0f;
                }
                else
                {
                    var nextChain = FindAutoSurfaceMob(feet, AutoHuntChainRadiusMeters, engagedOnly: false);
                    if (nextChain != null)
                    {
                        _lockedTarget = nextChain;
                        _queuedSkillSlot = -1;
                        _autoRetargetSeconds = 0f;
                    }
                    else
                    {
                        if (_autoRetargetSeconds > 0f) _autoRetargetSeconds -= dt;
                        if (_autoRetargetSeconds <= 0f) _autoHuntChainActive = false;
                    }
                }
            }
            else if (!movingWithKeys && _autoRetargetSeconds > 0f)
            {
                _autoRetargetSeconds -= dt;
                if (_lockedTarget == null && _lockedBossKind == VmBossTargetKind.None && CombatLogicSettings.Active.AutoTargetNextEnemyOnKill)
                {
                    float retargetR = Mathf.Min(AutoCombatRules.RetargetSearchSurfaceMeters, AutoAttackToggleRules.AggroRadiusMeters);
                    if (FindAutoBossTarget(feet, retargetR, out var nextBoss, out int nextBossIdx, out _))
                    {
                        _lockedBossKind = nextBoss;
                        _lockedBossIndex = nextBossIdx;
                        _queuedSkillSlot = -1;
                        _autoRetargetSeconds = 0f;
                    }
                    else
                    {
                        var next = FindAutoSurfaceMob(feet, retargetR, engagedOnly: true);
                        if (next != null)
                        {
                            _lockedTarget = next;
                            _queuedSkillSlot = -1;
                            _autoRetargetSeconds = 0f;
                        }
                    }
                }
            }

            if (!keysBlocked)
            {
                // Teclas 1–8 (funcionam mesmo andando com Setas/WASD — miram automaticamente no Boss/Soldado ou inimigo mais próximo!)
                int slot = SkillHotbarInput.TryReadPressedSlot();
                if (slot >= 0) TryUseSurfaceSkillSlot(slot);

                // G = golpe pesado (funciona mesmo andando com Setas/WASD; quebra escudo / Tronco Escudo / Boss)
                if (_atkCd <= 0f && GameInputBindings.WasPressed(GameInputAction.WeaponCombo))
                {
                    BeginBasic(true);
                    return Vector3.zero;
                }

                // Auto-Ataque no [Espaço] (ou botão de ataque do controle): trava o alvo mais próximo e encadeia auto-ataque contínuo!
                var mouse = Mouse.current;
                bool attackKeyHeld = DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld();
                bool attackKeyPressed = (DesktopInputRouter.WasPrimaryAttackPressed() || GameInputBindings.WasPressed(GameInputAction.Attack))
                    && (mouse == null || !mouse.leftButton.wasPressedThisFrame);
                bool hasLiveTarget = (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
                    || (_lockedBossKind != VmBossTargetKind.None && IsBossTargetValid(_lockedBossKind, _lockedBossIndex));

                if (!movingWithKeys && hasLiveTarget && attackKeyPressed)
                    _autoHuntChainActive = true;

                if (!movingWithKeys && KharDunWorldCombatController.ShouldAcquireHoldAttackTarget(attackKeyPressed, attackKeyHeld, hasLiveTarget))
                {
                    float weaponReach = ResolveHeroBasicWeaponProfile().ReachMeters;
                    float searchR = Mathf.Min(
                        Mathf.Max(
                            attackKeyHeld ? AutoHuntChainRadiusMeters : KharDunWorldCombatController.AutoAttackTapAcquireRadiusMeters,
                            Mathf.Min(weaponReach + 0.5f, KharDunWorldCombatController.AutoAttackMaxRangedAcquireMeters)),
                        AutoAttackToggleRules.LeashMeters);
                    var acquiredMob = FindAutoSurfaceMob(feet, searchR, engagedOnly: false);
                    bool foundBoss = FindAutoBossTarget(feet, searchR, out var acquiredBoss, out int acquiredBossIdx, out float bossScore);
                    float mobScore = acquiredMob != null
                        ? AutoCombatRules.TargetScore(AutoCombatRules.SurfaceDistance(new Vector2(feet.x, feet.z), new Vector2(acquiredMob.T.position.x, acquiredMob.T.position.z), Mathf.Max(0.5f, acquiredMob.Body)), acquiredMob.Def != null && acquiredMob.Def.IsElite, false, acquiredMob.Aggro)
                        : float.MaxValue;

                    if (foundBoss && bossScore <= mobScore)
                    {
                        _lockedTarget = null;
                        ResetVmMobStuckTracker();
                        _lockedBossKind = acquiredBoss;
                        _lockedBossIndex = acquiredBossIdx;
                        _autoHuntChainActive = true;
                        _clickMoveGoal = null;
                    }
                    else if (acquiredMob != null)
                    {
                        _lockedTarget = acquiredMob;
                        ClearLockedBossTarget();
                        _autoHuntChainActive = true;
                        _clickMoveGoal = null;
                    }
                    else if (attackKeyPressed && _atkCd <= 0f)
                    {
                        // Sem mob/boss travado: desfere o golpe à frente (também quebra trégua se perto da Árvore!)
                        BeginBasic(false);
                        return Vector3.zero;
                    }
                }
            }

            // ---- Fluxo de Auto-Ataque & Skills em Boss / Soldado da Clareira ----
            if (_lockedBossKind != VmBossTargetKind.None)
            {
                ResetVmMobStuckTracker();
                if (!TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, feet, out Vector3 bossPos, out _, out float bossRadius, out _, out Transform bossVisualT))
                {
                    ClearLockedBossTarget();
                    _queuedSkillSlot = -1;
                    _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
                    return Vector3.zero;
                }

                var bSlots = _queuedSkillSlot >= 0 ? GetLiveSkillSlots() : null;
                ClassSkillBarSlotData bQueuedSlot = bSlots != null && _queuedSkillSlot < bSlots.Count ? bSlots[_queuedSkillSlot] : null;
                float bReach = ResolveHeroSlotRangeMeters(bQueuedSlot);
                Transform bossIgnoreT = ResolveBossIgnoreTransform(_lockedBossKind, bossVisualT);

                bool bInReach = IsBossInStrikeReach(_lockedBossKind, _lockedBossIndex, feet, bReach, _autoInReach);
                bool bHasLos = HasVmCombatLineOfSightWithBodyFallback(feet, bossPos, bossIgnoreT, bossRadius);
                if (bInReach && !bHasLos) bInReach = false;
                _autoInReach = bInReach;
                var bAct = AutoCombatRules.Decide(targetable: true, heroRooted: RootSnared, inReach: bInReach);

                if (bAct == AutoCombatAction.Hold)
                    return Vector3.zero;

                if (bAct == AutoCombatAction.Approach)
                {
                    if (movingWithKeys) return Vector3.zero;
                    return CombatLineOfSightAndDetour.ChooseDetourDirection(
                        feet, bossPos, 2.2f, ref _heroDetourSide,
                        pt => IsHeroInAcid(pt) || VaelMoraLayout.IsChasm(new VmVec2(pt.x, pt.z)),
                        _hero, bossIgnoreT);
                }

                // Se o jogador está dirigindo com WASD/Setas sem skill na fila, preserva o soft-lock e cede o controle ao movimento manual.
                if (movingWithKeys && bQueuedSlot == null)
                    return Vector3.zero;

                // No alcance do Boss: para, encara o Boss e executa skill enfileirada ou combo contínuo!
                _clickMoveGoal = null;
                var bFace = Flat(bossPos - feet);
                if (bFace.sqrMagnitude > 0.001f && (_heroAnim == null || !_heroAnim.IsActionCommitted))
                    _hero.rotation = Quaternion.LookRotation(bFace.normalized, Vector3.up);

                var bMouse = Mouse.current;
                bool bRightHeld = !UIInputBlocker.IsWorldPointerBlocked && !CameraOrbitInput.IsOrbiting && bMouse != null && bMouse.rightButton.isPressed;
                bool bAttackHeld = !keysBlocked && (UIInputBlocker.WorldLeftHeld() || bRightHeld || DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld() || _autoHuntChainActive);
                bool bMouseLeftNow = bMouse != null && bMouse.leftButton.wasPressedThisFrame;
                bool bPressedAgain = !keysBlocked && (UIInputBlocker.WorldLeftPressedThisFrame() || _clickedEnemyThisFrame
                    || (!bMouseLeftNow && (DesktopInputRouter.WasPrimaryAttackPressed() || GameInputBindings.WasPressed(GameInputAction.Attack))));

                bool bCanCancelBasic = !IsVmHeroCastingActive
                    && IsQueuedSkillReadyToCancelBasic(bQueuedSlot)
                    && CanSkillCancelCurrentBasicRecovery();
                if (IsVmHeroCastingActive || (_heroAnim != null && _heroAnim.IsActionCommitted && !bCanCancelBasic))
                {
                    if (bPressedAgain || bAttackHeld) _bufferedAttack = true;
                    return Vector3.zero;
                }
                if (bCanCancelBasic)
                {
                    _heroAnim.CancelTimedAction(blendToIdle: false);
                    if (bFace.sqrMagnitude > 0.001f)
                        _hero.rotation = Quaternion.LookRotation(bFace.normalized, Vector3.up);
                }

                if (bQueuedSlot != null)
                {
                    int bSlotIdx = _queuedSkillSlot;
                    _queuedSkillSlot = -1;
                    if (CanPayAndCastSlot(bQueuedSlot))
                    {
                        if (bQueuedSlot.IsBasicFreeSkill)
                            StartSurfaceBasicStrikeOnBoss(_lockedBossKind, _lockedBossIndex);
                        else if (!TryStartVmSkillCast(bSlotIdx, bQueuedSlot, null, _lockedBossKind, _lockedBossIndex, isSupport: false, isFreeCast: false, isAbyssLegacy: false))
                            ExecuteTypedSurfaceSkillOnBoss(bSlotIdx, bQueuedSlot, _lockedBossKind, _lockedBossIndex);
                    }
                    return Vector3.zero;
                }

                if (_atkCd <= 0f)
                {
                    _bufferedAttack = false;
                    StartSurfaceBasicStrikeOnBoss(_lockedBossKind, _lockedBossIndex);
                }
                return Vector3.zero;
            }

            if (_lockedTarget == null) { ResetVmMobStuckTracker(); return Vector3.zero; }
            if (!_lockedTarget.Alive || _lockedTarget.T == null || !_lockedTarget.T.gameObject.activeInHierarchy)
            {
                _lockedTarget = null;
                _queuedSkillSlot = -1;
                ResetVmMobStuckTracker();
                _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
                return Vector3.zero;
            }

            var slots = _queuedSkillSlot >= 0 ? GetLiveSkillSlots() : null;
            ClassSkillBarSlotData queuedSlot = slots != null && _queuedSkillSlot < slots.Count ? slots[_queuedSkillSlot] : null;
            float reachSurface = ResolveHeroSlotRangeMeters(queuedSlot);
            float bodyRadius = Mathf.Max(0.55f, _lockedTarget.Body);
            Vector3 tp = _lockedTarget.T.position;

            bool rawInReach = AutoCombatRules.InReach(new Vector2(feet.x, feet.z), new Vector2(tp.x, tp.z), bodyRadius, reachSurface, _autoInReach);
            bool hasMobLos = HasVmCombatLineOfSightWithBodyFallback(feet, tp, _lockedTarget.T, bodyRadius);
            bool inReach = rawInReach && hasMobLos; // alvo atrás de raiz/parede: obriga contornar antes de atacar!
            _autoInReach = inReach;
            var autoAct = AutoCombatRules.Decide(targetable: true, heroRooted: RootSnared, inReach: inReach);

            if (autoAct == AutoCombatAction.Hold)
            {
                ResetVmMobStuckTracker();
                return Vector3.zero;
            }

            if (autoAct == AutoCombatAction.Approach)
            {
                if (movingWithKeys) { ResetVmMobStuckTracker(); return Vector3.zero; }
                bool animLocked = IsVmHeroCastingActive || (_heroAnim != null && _heroAnim.IsActionCommitted);
                if (_vmStuckMob != _lockedTarget || animLocked)
                {
                    _vmStuckMob = _lockedTarget;
                    _vmStuckPos = feet;
                    _vmStuckTimer = 0f;
                }
                else if (!(_explicitClickedTarget && rawInReach))
                {
                    _vmStuckTimer += dt;
                    if (Flat(feet - _vmStuckPos).magnitude >= VmStuckMinProgressMeters)
                    {
                        _vmStuckPos = feet;
                        _vmStuckTimer = 0f;
                    }
                    else if (_vmStuckTimer >= VmStuckCheckSeconds)
                    {
                        MarkVmMobUnreachable(_lockedTarget);
                        _lockedTarget = null;
                        _explicitClickedTarget = false;
                        _queuedSkillSlot = -1;
                        ResetVmMobStuckTracker();
                        return Vector3.zero;
                    }
                }
                return CombatLineOfSightAndDetour.ChooseDetourDirection(
                    feet, tp, 2.2f, ref _heroDetourSide,
                    pt => IsHeroInAcid(pt) || VaelMoraLayout.IsChasm(new VmVec2(pt.x, pt.z)),
                    _hero, _lockedTarget.T);
            }

            // Se o jogador está dirigindo com WASD/Setas sem skill na fila, preserva o soft-lock e cede o controle ao movimento manual.
            if (movingWithKeys && queuedSlot == null)
            {
                ResetVmMobStuckTracker();
                return Vector3.zero;
            }

            // No alcance: encara o alvo e executa skill enfileirada ou combo contínuo!
            ResetVmMobStuckTracker();
            _clickMoveGoal = null;
            var faceDir = Flat(tp - feet);
            if (faceDir.sqrMagnitude > 0.001f && (_heroAnim == null || !_heroAnim.IsActionCommitted))
                _hero.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);

            var mouseCur = Mouse.current;
            bool rightHeld = !UIInputBlocker.IsWorldPointerBlocked && !CameraOrbitInput.IsOrbiting && mouseCur != null && mouseCur.rightButton.isPressed;
            bool attackHeld = !keysBlocked && (UIInputBlocker.WorldLeftHeld() || rightHeld || DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld() || _autoHuntChainActive);
            bool mouseLeftNow = mouseCur != null && mouseCur.leftButton.wasPressedThisFrame;
            bool pressedAgain = !keysBlocked && (UIInputBlocker.WorldLeftPressedThisFrame() || _clickedEnemyThisFrame
                || (!mouseLeftNow && (DesktopInputRouter.WasPrimaryAttackPressed() || GameInputBindings.WasPressed(GameInputAction.Attack))));

            bool canCancelBasic = !IsVmHeroCastingActive
                && IsQueuedSkillReadyToCancelBasic(queuedSlot)
                && CanSkillCancelCurrentBasicRecovery();
            if (IsVmHeroCastingActive || (_heroAnim != null && _heroAnim.IsActionCommitted && !canCancelBasic))
            {
                if (pressedAgain || attackHeld) _bufferedAttack = true;
                return Vector3.zero;
            }
            if (canCancelBasic)
            {
                _heroAnim.CancelTimedAction(blendToIdle: false);
                if (faceDir.sqrMagnitude > 0.001f)
                    _hero.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            }

            if (queuedSlot != null)
            {
                int slotIdx = _queuedSkillSlot;
                _queuedSkillSlot = -1;
                if (CanPayAndCastSlot(queuedSlot))
                {
                    if (queuedSlot.IsBasicFreeSkill)
                        StartSurfaceBasicStrike(_lockedTarget);
                    else if (!TryStartVmSkillCast(slotIdx, queuedSlot, _lockedTarget, VmBossTargetKind.None, -1, isSupport: false, isFreeCast: false, isAbyssLegacy: false))
                        ExecuteTypedSurfaceSkill(slotIdx, queuedSlot, _lockedTarget);
                }
                return Vector3.zero;
            }

            if (_atkCd <= 0f)
            {
                var tgt = _lockedTarget;
                bool chained = KharDunWorldCombatController.ShouldChainContinuousBasicAttack(
                    _bufferedAttack,
                    _sinceLastBasic <= LightCooldown + 0.70f,
                    attackHeld,
                    tgt.Aggro);
                _bufferedAttack = false;
                StartSurfaceBasicStrike(tgt);
                if (_lockedTarget == tgt && !_autoHuntChainActive && !_explicitClickedTarget && AutoCombatRules.ShouldDropTargetAfterBasic(chained, tgt.Def != null && tgt.Def.IsElite, false, !tgt.Aggro))
                    _lockedTarget = null;
            }
            return Vector3.zero;
        }

        // ================================================================ Validação & Execução de Skills (Padrão Fase 1)
        private bool CanPayAndCastSlot(ClassSkillBarSlotData s)
        {
            if (s == null || !s.HasSkill) return false;
            if (!s.IsUnlocked) { _hud?.Toast(!string.IsNullOrEmpty(s.LockReasonPt) ? s.LockReasonPt : Ui("vaelmora.ui.skill_locked"), 1.6f); return false; }
            string block = ClassSkillBarAndCooldownSystem.WorldUseBlockReason(s, Lang);
            if (!string.IsNullOrEmpty(block)) { _hud?.Toast(block, 1.8f); return false; }
            if (_heroUnit != null && _heroUnit.GetEffectiveSkillCooldown(s.SkillId) > 0.05f) return false;
            if (_heroUnit?.Statuses != null && !MapStatusRules.CanUseSkills(_heroUnit.Statuses) && !s.IsBasicFreeSkill)
            {
                _hud?.Toast(LocalizationCatalog.T("Silenciado — apenas golpe básico!", "Silenced — basic attack only!", Lang), 1.5f);
                return false;
            }
            if (_heroUnit != null && _heroUnit.CurrentMp < s.MpCost)
            {
                _hud?.Toast(LocalizationCatalog.T($"MP insuficiente para {s.DisplayName}!", $"Not enough MP for {s.DisplayName}!", Lang), 1.5f);
                return false;
            }
            return true;
        }

        private void PaySkillCostAndCooldown(int slotIndex, ClassSkillBarSlotData s)
        {
            if (_heroUnit != null)
            {
                _heroUnit.CurrentMp = Mathf.Max(0, _heroUnit.CurrentMp - s.MpCost);
                float cd = Mathf.Max(0.5f, s.CooldownTotalSeconds);
                if (cd > 0.01f) _heroUnit.SetSkillCooldown(s.SkillId, cd);
                _heroUnit.TriggerGlobalCooldown();
                if (slotIndex >= 0 && slotIndex < _skillCd.Length) _skillCd[slotIndex] = cd;
                for (int k = 0; k < _skillCd.Length; k++)
                    _skillCd[k] = Mathf.Max(_skillCd[k], CombatUnitState.GlobalCooldownSeconds);
            }
            else if (slotIndex >= 0 && slotIndex < _skillCd.Length)
            {
                _skillCd[slotIndex] = Mathf.Max(0.5f, s.CooldownTotalSeconds);
                for (int k = 0; k < _skillCd.Length; k++)
                    _skillCd[k] = Mathf.Max(_skillCd[k], CombatUnitState.GlobalCooldownSeconds);
            }
            LastCastSkillId = s.SkillId;

            // Status positivo automático de skills ofensivas (ex.: Haste/Berserk/Protect)
            if (!VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId)
                && s.InflictsStatus != StatusEffectType.None
                && MapStatusRules.IsPositive(s.InflictsStatus)
                && MapStatusRules.IsSupportedOnMap(s.InflictsStatus))
                ApplyPartyPositiveStatus(s.SkillId, s.InflictsStatus);
        }

        private bool TryUseSurfaceSkillSlot(int slotIndex)
        {
            if (IsVmHeroCastingActive) return false;
            var slots = GetLiveSkillSlots();
            if (slots == null || slotIndex < 0 || slotIndex >= slots.Count) return false;
            var s = slots[slotIndex];
            if (!s.HasSkill)
            {
                _hud?.Toast(LocalizationCatalog.T($"Slot {slotIndex + 1} vazio para a classe atual.", $"Slot {slotIndex + 1} is empty for the current class.", Lang), 1.4f);
                return false;
            }
            if (!CanPayAndCastSlot(s)) return false;

            // 1) Suporte (cura/buff): sai na hora (ou cancela recuperação de ataque básico / inicia canalização via SkillCastRules) sem precisar de inimigo
            if (IsSupportSlot(s))
            {
                bool canCancelBasicSupport = CanSkillCancelCurrentBasicRecovery();
                if (_heroAnim != null && _heroAnim.IsActionCommitted && !canCancelBasicSupport) { _queuedSupportSlot = s; return true; }
                if (canCancelBasicSupport) _heroAnim.CancelTimedAction(blendToIdle: false);
                if (!TryStartVmSkillCast(slotIndex, s, null, VmBossTargetKind.None, -1, isSupport: true, isFreeCast: false, isAbyssLegacy: false))
                    ExecuteSupportSkill(s);
                return true;
            }

            // 2) Área em volta de si ou mira no chão: free-cast imediato (ou canalizado via SkillCastRules)
            var spec = SkillDeliveryRules.ForSlot(s);
            if (!s.IsBasicFreeSkill && (spec.Type == SkillDeliveryType.AreaAroundSelf || spec.Type == SkillDeliveryType.GroundTarget))
            {
                if (CanSkillCancelCurrentBasicRecovery()) _heroAnim.CancelTimedAction(blendToIdle: false);
                if (!TryStartVmSkillCast(slotIndex, s, null, VmBossTargetKind.None, -1, isSupport: false, isFreeCast: true, isAbyssLegacy: false))
                    ExecuteFreeCastSurfaceSkill(slotIndex, s, spec);
                return true;
            }

            // 3) Com alvo: mouse (mob → boss) → travado (mob → boss) → melhor candidato próximo (mobs vs Boss/Soldados)!
            Vector3 feet = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
            if (_hoveredMob != null && _hoveredMob.Alive)
            {
                _lockedTarget = _hoveredMob;
                ClearLockedBossTarget();
                _queuedSkillSlot = slotIndex;
                _clickMoveGoal = null;
                return true;
            }
            if (_hoveredBossKind != VmBossTargetKind.None && IsBossTargetValid(_hoveredBossKind, _hoveredBossIndex))
            {
                _lockedTarget = null;
                _lockedBossKind = _hoveredBossKind;
                _lockedBossIndex = _hoveredBossIndex;
                _queuedSkillSlot = slotIndex;
                _clickMoveGoal = null;
                return true;
            }
            if (_lockedTarget != null && _lockedTarget.Alive)
            {
                _queuedSkillSlot = slotIndex;
                _clickMoveGoal = null;
                return true;
            }
            if (_lockedBossKind != VmBossTargetKind.None && IsBossTargetValid(_lockedBossKind, _lockedBossIndex))
            {
                _queuedSkillSlot = slotIndex;
                _clickMoveGoal = null;
                return true;
            }

            float searchR = Mathf.Min(
                Mathf.Max(AutoHuntChainRadiusMeters, Mathf.Min(ResolveHeroSlotRangeMeters(s) + 1.0f, 8.0f)),
                AutoAttackToggleRules.LeashMeters);
            var autoMob = FindAutoSurfaceMob(feet, searchR, engagedOnly: false);
            bool foundBoss = FindAutoBossTarget(feet, searchR, out var autoBoss, out int autoBossIdx, out float bossScore);
            float mobScore = autoMob != null
                ? AutoCombatRules.TargetScore(AutoCombatRules.SurfaceDistance(new Vector2(feet.x, feet.z), new Vector2(autoMob.T.position.x, autoMob.T.position.z), Mathf.Max(0.5f, autoMob.Body)), autoMob.Def != null && autoMob.Def.IsElite, false, autoMob.Aggro)
                : float.MaxValue;

            if (foundBoss && bossScore <= mobScore)
            {
                _lockedTarget = null;
                _lockedBossKind = autoBoss;
                _lockedBossIndex = autoBossIdx;
                _queuedSkillSlot = slotIndex;
                _clickMoveGoal = null;
                return true;
            }
            if (autoMob != null)
            {
                _lockedTarget = autoMob;
                ClearLockedBossTarget();
                _queuedSkillSlot = slotIndex;
                _clickMoveGoal = null;
                return true;
            }

            // Em combate com Guardião (Árvore / Serpente / Vael Arena), permite disparar a skill direto na frente
            if (InGuardianFight() || Mode == VmMode.Arena)
                return BeginSkill(slotIndex);

            _hud?.Toast(LocalizationCatalog.T($"Sem alvo para {s.DisplayName}.", $"No target for {s.DisplayName}.", Lang), 1.4f);
            return false;
        }

        private void ExecuteSupportSkill(ClassSkillBarSlotData s, bool alreadyPaid = false)
        {
            if (!alreadyPaid) PaySkillCostAndCooldown(-1, s);
            _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.35f);
            float impact = 0.25f;
            if (_heroAnim != null)
            {
                var g = SkillDeliveryRules.ClassifySupportGesture(s.IsHeal, s.Description, s.SkillId);
                HeroMotionState st = g == SupportGesture.Summon ? HeroMotionState.MagicSummoner
                    : g == SupportGesture.Buff ? HeroMotionState.Blessing : HeroMotionState.MagicHeal;
                if (_heroAnim.GetLoadedClip(st) == null) st = HeroMotionState.MagicHeal;
                var c = _heroAnim.GetLoadedClip(st);
                var info = c != null ? _heroAnim.PlayTimedAction(HeroAnimationController.GetResourceNameOfClip(c), st, 0.34f, s.SkillId, null, HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f) : default;
                if (info.Valid) impact = info.ImpactSeconds;
            }
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                _heroWeapon?.TriggerVolumetricFlameSwing(flamePal, Mathf.Max(0.42f, impact + 0.30f));
                if (Application.isPlaying && _hero != null)
                    PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(flamePal, _hero.position, _hero.position + _hero.forward * 3.0f, 2.6f);
            }

            _vmPendingHits.Add(new VmPendingHit
            {
                Timer = impact,
                Apply = () =>
                {
                    if (Mode == VmMode.Dead) return;
                    if (VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId))
                    {
                        SpawnVaelMoraVoidSpecterFromSkill(s, triggerPortalChoreography: true, playSpawnSfx: true);
                        return;
                    }
                    if (s.InflictsStatus != StatusEffectType.None && MapStatusRules.IsPositive(s.InflictsStatus) && MapStatusRules.IsSupportedOnMap(s.InflictsStatus))
                        ApplyPartyPositiveStatus(s.SkillId, s.InflictsStatus);

                    string desc = (s.Description ?? "").ToLowerInvariant();
                    if (desc.Contains("remove") && desc.Contains("debuff"))
                    {
                        RemoveNegativeStatuses(_heroUnit);
                        RemoveNegativeStatuses(ValeriusUnit);
                        RemoveNegativeStatuses(AureliaUnit);
                    }

                    if (_hero != null && Application.isPlaying)
                    {
                        var spec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
                        if (spec != null)
                        {
                            var artFx = AetherMagicArtEffect3DController.SpawnNow(spec, _hero.position, _hero.position, _hero);
                            if (artFx != null)
                                artFx.GetComponent<MagicArtEffectRunner>()?.SanitizeAntiTornadoAndScaleLimits(s.SkillId);
                        }
                        else AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, _hero.position + Vector3.up, _hero.position + Vector3.up, this, _hero);
                        SpawnVmArchetypeSkillVfx(s, _hero.position, 2.4f, 0.95f);
                    }
                    _audio?.Play(_audio.Chime, 0.65f, 1.15f);

                    // Efeitos exclusivos da Raiz do Clone em Vael-Mora
                    if (string.Equals(s.SkillId, ClonePathCatalog.EtePulsoAceleracao, StringComparison.OrdinalIgnoreCase) && _heroUnit?.SkillCooldowns != null)
                    {
                        for (int ci = _heroUnit.SkillCooldowns.Count - 1; ci >= 0; ci--)
                        {
                            var cd = _heroUnit.SkillCooldowns[ci];
                            if (cd == null || string.Equals(cd.SkillId, s.SkillId, StringComparison.OrdinalIgnoreCase)) continue;
                            cd.RemainingSeconds -= 4f;
                            if (cd.RemainingSeconds <= 0.01f) _heroUnit.SkillCooldowns.RemoveAt(ci);
                        }
                        _hud?.Toast("✦ Pulso de Aceleração: Haste + -4s nas recargas!", 1.9f);
                        return;
                    }
                    if (string.Equals(s.SkillId, ClonePathCatalog.SolMantoSolar, StringComparison.OrdinalIgnoreCase))
                    {
                        PlanetDiscover.Presentation.Vfx.HeroSignatureSkillVfx.TryPlayPartySolarCrown(
                            _hero,
                            IsValeriusActiveInParty ? _valerius : null,
                            IsAureliaActiveInParty ? _aurelia : null);
                        _hud?.Toast("✦ Manto da Coroa Solar: Coroa de Fogo em toda a Party!", 1.9f);
                        return;
                    }
                    if (string.Equals(s.SkillId, ClonePathCatalog.EteReversaoQuantica, StringComparison.OrdinalIgnoreCase) && _heroUnit != null)
                    {
                        ApplyPartyPositiveStatus(s.SkillId, StatusEffectType.Protect);
                        int restoreMp = Mathf.Max(5, Mathf.RoundToInt(_heroUnit.MaxMp * 0.25f));
                        _heroUnit.CurrentMp = Math.Min(_heroUnit.MaxMp, _heroUnit.CurrentMp + restoreMp);
                    }

                    if (!s.IsHeal)
                    {
                        _hud?.Toast($"{s.DisplayName} ativado.", 1.8f);
                        return;
                    }

                    float healFactor = string.Equals(s.SkillId, ClonePathCatalog.SolBencaoAlvorada, StringComparison.OrdinalIgnoreCase) ? 0.32f
                        : (string.Equals(s.SkillId, ClonePathCatalog.EteReversaoQuantica, StringComparison.OrdinalIgnoreCase) ? 0.35f : 0.24f);
                    int heal = Mathf.Max(1, Mathf.RoundToInt(HeroMaxHp * healFactor * Mathf.Max(1f, s.PowerMultiplier)));
                    HealUnitWithFeedback(_heroUnit, heal, _hero, isHero: true);
                    var val = ValeriusUnit;
                    if (val != null && !val.IsDowned && val.CurrentHp > 0 && _valerius != null && _hero != null && Vector3.Distance(_valerius.position, _hero.position) < 12f)
                        HealUnitWithFeedback(val, heal, _valerius, isHero: false);
                    var aur = AureliaUnit;
                    if (aur != null && !aur.IsDowned && aur.CurrentHp > 0 && _aurelia != null && _hero != null && Vector3.Distance(_aurelia.position, _hero.position) < 12f)
                        HealUnitWithFeedback(aur, heal, _aurelia, isHero: false);
                    _hud?.Toast($"{s.DisplayName}: +{heal} HP", 1.8f);
                }
            });
        }

        private void HealUnitWithFeedback(CombatUnitState u, int amount, Transform t, bool isHero)
        {
            if (u == null || amount <= 0 || u.IsDowned || u.CurrentHp <= 0) return;
            u.CurrentHp = Mathf.Min(u.MaxHp, u.CurrentHp + amount);
            if (isHero)
            {
                _heroHp = Mathf.Min(HeroMaxHp, _heroHp + amount);
                _lastSyncedSessionHp = u.CurrentHp;
            }
            if (t != null)
                FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * 1.45f, amount, DamagePopupKind.Heal);
        }

        private void ApplyPartyPositiveStatus(string skillId, StatusEffectType status)
        {
            float sec = MapStatusRules.ResolveDurationSeconds(skillId, status);
            if (_heroUnit != null && !_heroUnit.IsDowned && _heroUnit.CurrentHp > 0)
            {
                MapStatusRules.ApplyOrRefresh(_heroUnit.Statuses, status, sec);
                if (_hero != null) FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 2.0f, 0, DamagePopupKind.Status, false, false, status.ToString().ToUpperInvariant());
            }
            var val = ValeriusUnit;
            if (val != null && !val.IsDowned && val.CurrentHp > 0 && _valerius != null && _hero != null && Vector3.Distance(_valerius.position, _hero.position) < 12f)
                MapStatusRules.ApplyOrRefresh(val.Statuses, status, sec);
            var aur = AureliaUnit;
            if (aur != null && !aur.IsDowned && aur.CurrentHp > 0 && _aurelia != null && _hero != null && Vector3.Distance(_aurelia.position, _hero.position) < 12f)
                MapStatusRules.ApplyOrRefresh(aur.Statuses, status, sec);
        }

        private static void RemoveNegativeStatuses(CombatUnitState u)
        {
            if (u?.Statuses == null) return;
            for (int i = u.Statuses.Count - 1; i >= 0; i--)
                if (!MapStatusRules.IsPositive(u.Statuses[i].Type)) u.Statuses.RemoveAt(i);
        }

        private float PlayVmSkillGesture(string skillId, Vector3? face, ElementType element)
        {
            SkillVfxLayers.NoteSkillElement(skillId, element);
            if (_heroAnim == null) return 0.25f;
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            string spellClip = _heroAnim.ResolveArcanaSpellClipForSkill(skillId, out _);
            string clip = !string.IsNullOrEmpty(spellClip) && HeroAnimationController.LoadClipByResourceName(spellClip) != null
                ? spellClip
                : (spec != null && KharDunWorldCombatController.IsUsableStrikeClip(spec.AnimationClip)
                    ? spec.AnimationClip
                    : _heroAnim.ActiveProfile?.CastDefaultClip);
            if (!KharDunWorldCombatController.IsUsableStrikeClip(clip))
                clip = "Sword_and_Shield_Pack_sword and shield power up";
            var info = _heroAnim.PlayTimedAction(clip, HeroMotionState.MagicCast1, 0.34f, skillId, face, HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
            float impact = info.Valid ? info.ImpactSeconds : 0.28f;
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId, skillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(skillId);
                _heroWeapon?.TriggerVolumetricFlameSwing(flamePal, impact + 0.30f);
                if (Application.isPlaying && _hero != null)
                    PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(
                        flamePal, _hero.position, face ?? (_hero.position + _hero.forward * 3.2f), 2.7f);
            }
            else
            {
                Color trailCol = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
                _heroWeapon?.TriggerWeaponSwingTrail(impact + 0.22f, trailCol, 1.35f);
            }
            return impact;
        }

        private void ExecuteFreeCastSurfaceSkill(int slotIndex, ClassSkillBarSlotData s, SkillDeliverySpec spec, bool alreadyPaid = false)
        {
            if (!alreadyPaid) PaySkillCostAndCooldown(slotIndex, s);
            _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.35f);
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            Vector3 center = feet;
            if (spec.Type == SkillDeliveryType.GroundTarget)
            {
                var mouse = Mouse.current;
                // Alvo selecionado (mob travado ou boss travado) manda; cursor só sem alvo (t799u, mesma regra do Khar-Dûn)
                bool hasSel = false;
                Vector3 selPos = feet;
                if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null) { hasSel = true; selPos = _lockedTarget.T.position; }
                else if (_lockedBossKind != VmBossTargetKind.None && IsBossTargetValid(_lockedBossKind, _lockedBossIndex)
                         && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, feet, out Vector3 bossPos, out _, out _, out _, out _))
                { hasSel = true; selPos = bossPos; }
                RaycastHit hit = default;
                bool cursorOk = mouse != null && _cam != null && Physics.Raycast(_cam.ScreenPointToRay(mouse.position.ReadValue()), out hit, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var aimSrc = SkillDeliveryRules.ResolveGroundTargetAimSource(hasSel, cursorOk);
                if (aimSrc == GroundTargetAimSource.SelectedTarget)
                {
                    Vector3 delta = Flat(selPos - feet);
                    float d = Mathf.Min(spec.RangeMeters, delta.magnitude);
                    center = feet + (delta.sqrMagnitude > 0.001f ? delta.normalized * d : Vector3.zero);
                    center.y = ProbeGround(new Vector3(center.x, feet.y + 1.8f, center.z), out _);
                }
                else if (aimSrc == GroundTargetAimSource.CursorGround)
                {
                    Vector3 delta = Flat(hit.point - feet);
                    float d = Mathf.Min(spec.RangeMeters, delta.magnitude);
                    center = feet + (delta.sqrMagnitude > 0.001f ? delta.normalized * d : _hero.forward * d);
                    center.y = ProbeGround(center, out _);
                }
                else
                {
                    center = feet + _hero.forward * Mathf.Min(spec.RangeMeters, 6f);
                    center.y = ProbeGround(center, out _);
                }
                var look = Flat(center - feet);
                if (look.sqrMagnitude > 0.001f) _hero.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }

            float impact = PlayVmSkillGesture(s.SkillId, center, s.Element);
            ShowVmRingTelegraph(s.SkillId, center, spec.VisualRadiusMeters, impact);
            if (Application.isPlaying)
                AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, _hero.position + Vector3.up, center + Vector3.up * 0.6f, this);

            var capturedCenter = center;
            _vmPendingHits.Add(new VmPendingHit
            {
                Timer = impact,
                Apply = () => ApplySurfaceAreaSkill(s, spec, capturedCenter)
            });
        }

        private void ExecuteTypedSurfaceSkill(int slotIndex, ClassSkillBarSlotData s, SurfaceMob target, bool alreadyPaid = false)
        {
            if (target == null || !target.Alive || target.T == null) return;
            if (!alreadyPaid) PaySkillCostAndCooldown(slotIndex, s);
            _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.35f);

            var spec = SkillDeliveryRules.ForSlot(s);
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            Vector3 tp = target.T.position;
            Vector3 dir = Flat(tp - feet);
            if (dir.sqrMagnitude < 0.001f) dir = _hero.forward;
            dir.y = 0f; dir.Normalize();

            float impact = PlayVmSkillGesture(s.SkillId, tp, s.Element);
            if (Application.isPlaying)
            {
                AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, _hero.position + Vector3.up, tp + Vector3.up * 0.9f, this);
                SpawnVmArchetypeSkillVfx(s, tp + Vector3.up * 0.6f, Mathf.Max(1.8f, spec.VisualRadiusMeters), 1.0f);
            }

            bool isHeavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;

            // Passo Dimensional / Blink Behind
            if (KharDunWorldCombatController.IsBlinkBehindSkill(s.SkillId))
            {
                _vmPendingHits.Add(new VmPendingHit
                {
                    Timer = Mathf.Max(0f, impact * 0.5f),
                    Apply = () => TryVmBlinkBehind(target)
                });
            }

            if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(s.SkillId) && Application.isPlaying)
                DualLightDarkMeteorVfx.Spawn(tp);

            switch (spec.Type)
            {
                case SkillDeliveryType.AreaAroundSelf:
                {
                    Vector3 c = feet;
                    ShowVmRingTelegraph(s.SkillId, c, spec.VisualRadiusMeters, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceAreaSkill(s, spec, c) });
                    break;
                }
                case SkillDeliveryType.AreaAtTarget:
                case SkillDeliveryType.GroundTarget:
                {
                    Vector3 c = tp;
                    ShowVmRingTelegraph(s.SkillId, c, spec.VisualRadiusMeters, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceAreaSkill(s, spec, c) });
                    break;
                }
                case SkillDeliveryType.Cone:
                {
                    ShowVmConeTelegraph(s.SkillId, feet, dir, spec.RangeMeters, spec.ConeCosHalfAngle, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceConeSkill(s, spec, dir) });
                    break;
                }
                case SkillDeliveryType.LineBeam:
                {
                    Vector3 end = feet + dir * spec.RangeMeters;
                    ShowVmLineTelegraph(s.SkillId, feet, end, spec.HalfWidthMeters, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceLineSkill(s, spec, dir) });
                    break;
                }
                case SkillDeliveryType.Projectile:
                {
                    Vector3 end = feet + dir * (spec.RangeMeters + 1f);
                    ShowVmLineTelegraph(s.SkillId, feet, end, 0.12f, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => SpawnVmProjectile(s, spec, target) });
                    break;
                }
                case SkillDeliveryType.Dash:
                {
                    Vector3 stopPos = tp - dir * Mathf.Max(1.2f, target.Body + 0.55f);
                    ShowVmLineTelegraph(s.SkillId, feet, stopPos, 0.35f, impact * 0.6f);
                    _vmPendingHits.Add(new VmPendingHit
                    {
                        Timer = impact * 0.45f,
                        Apply = () => TryMoveHeroSafelyTo(stopPos, tp)
                    });
                    _vmPendingHits.Add(new VmPendingHit
                    {
                        Timer = impact,
                        Apply = () =>
                        {
                            if (!target.Alive || Mode == VmMode.Dead) return;
                            ApplySurfaceHeroStrikeOnMob(target, Mathf.Max(0.8f, s.PowerMultiplier), true, isHeavy, s.Element, s.SkillId, s.InflictsStatus);
                            TryDamageJackpotSingleTarget(target, Mathf.Max(3.2f, spec.RangeMeters), Mathf.Max(0.8f, s.PowerMultiplier), isHeavy);
                        }
                    });
                    break;
                }
                default: // Single / BlinkStrike (inclui multi-golpe se houver)
                {
                    int hits = Mathf.Clamp(SkillHitRules.ParseExactHitCount(s.Description), 1, 5);
                    float perHitPower = Mathf.Max(0.6f, s.PowerMultiplier) / hits;
                    for (int k = 0; k < hits; k++)
                    {
                        bool lastPart = k == hits - 1;
                        _vmPendingHits.Add(new VmPendingHit
                        {
                            Timer = impact + k * 0.11f,
                            Apply = () =>
                            {
                                if (!target.Alive || Mode == VmMode.Dead) return;
                                ApplySurfaceHeroStrikeOnMob(target, perHitPower, true, isHeavy && lastPart, s.Element, s.SkillId, lastPart ? s.InflictsStatus : StatusEffectType.None);
                                TryDamageJackpotSingleTarget(target, Mathf.Max(3.2f, spec.RangeMeters), perHitPower, isHeavy && lastPart);
                            }
                        });
                    }
                    break;
                }
            }
        }

        private float HeroBasicAttackInterval => _heroUnit != null ? AttackSpeedRules.IntervalSeconds(_heroUnit) : LightCooldown;

        private void StartSurfaceBasicStrike(SurfaceMob target)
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

            var profile = ResolveHeroBasicWeaponProfile();
            bool isRanged = profile != null && profile.IsRanged;
            float strikeReach = ResolveHeroBasicStrikeReachMeters(profile);
            ElementType elem = isRanged ? profile.ImpactElement : ElementType.Physical;

            Vector3 tp = target != null && target.T != null ? target.T.position : ResolveAttackAimPoint(strikeReach);
            var tempo = profile != null ? AttackTimingRules.TempoFor(profile.WeaponKind) : AttackTempoClass.Standard;
            float impact = AttackTimingRules.ImpactSecondsFor(basicInterval, LightCooldown, tempo, finisher);
            if (_heroAnim != null)
            {
                _heroAnim.SyncBasicVisualComboStep(_comboStep - 1, AttackTimingRules.BasicAttackChainLength);
                string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, _comboStep, profile, out var st, _heroUnit?.EquippedWeaponId);
                float blend = chained ? HeroAnimationController.IntraComboBlendSeconds : HeroAnimationController.StrikeBlendSeconds;
                var info = _heroAnim.PlayCycleAction(clip, st, impact, basicInterval, tag, tp, blend);
                if (info.Valid) impact = info.ImpactSeconds;
                if (profile != null)
                {
                    var fw = AttackFootworkRules.ForWeapon(profile.WeaponKind, profile.IsTwoHanded, _comboStep, _heroAnim.EquippedGunFamily == GunFamily.Pistol);
                    _heroAnim.BeginAttackFootwork(
                        fw,
                        tp,
                        info.Valid ? info.DurationSeconds : basicInterval,
                        isRanged ? 3.2f : 1.25f,
                        isRanged ? 0f : Mathf.Max(2.2f, strikeReach * 0.90f),
                        (x0, z0, x1, z1) => IsPetPointWalkableInVaelMora(new Vector3(x1, tp.y, z1)));
                }
            }
            if (!isRanged && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId))
            {
                _heroWeapon?.TriggerVolumetricFlameSwing(SamuraiFlameBladeRules.ResolveForBasicStrike(_comboStep), impact + 0.22f);
            }
            else
            {
                Color? trailTint = isRanged ? new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB) : (Color?)null;
                _heroWeapon?.TriggerWeaponSwingTrail(impact + 0.16f, trailTint, finisher ? 1.22f : 1.0f);
            }

            float power = AttackTimingRules.FourHitComboPowerMultiplier(_comboStep);
            int capturedStep = _comboStep;
            Vector3 capturedFeet = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
            _vmPendingHits.Add(new VmPendingHit
            {
                Timer = impact,
                Apply = () =>
                {
                    if (Mode == VmMode.Dead || _hero == null) return;
                    Vector3 curFeet = _hero.position - Vector3.up * _heroFoot;

                    if (isRanged)
                    {
                        if (target != null && target.Alive && target.T != null)
                        {
                            float bodyR = Mathf.Max(0.45f, target.Body);
                            Vector3 flatDelta = Flat(target.T.position - curFeet);
                            float dist = flatDelta.magnitude;
                            float maxGraceDist = strikeReach + bodyR + RangedGraceExtraMeters;
                            bool withinGrace = dist <= maxGraceDist;

                            Vector3 rawAimPos = target.T.position + Vector3.up * (MobHeight(target.Kind) * 0.55f);
                            Vector3 aimPos = withinGrace
                                ? rawAimPos
                                : new Vector3(
                                    curFeet.x + (dist > 0.001f ? flatDelta.x / dist : _hero.forward.x) * maxGraceDist,
                                    rawAimPos.y,
                                    curFeet.z + (dist > 0.001f ? flatDelta.z / dist : _hero.forward.z) * maxGraceDist);
                            var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                            if (runner == null)
                            {
                                if (withinGrace)
                                {
                                    ApplySurfaceHeroStrikeOnMob(target, power, false, finisher, elem, tag, StatusEffectType.None);
                                    TryDamageJackpotFromTargetedBasic(strikeReach, true, power, finisher);
                                }
                                return;
                            }

                            if (!withinGrace)
                            {
                                // Nunca descarta silenciosamente o disparo: projeta até o alcance máximo na direção atual do alvo.
                                runner.LaunchWeaponBurst(
                                    profile,
                                    useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, _heroWeapon, _heroAnim, profile, aimPos, useOffHand),
                                    aimPos,
                                    null,
                                    null,
                                    capturedStep);
                                return;
                            }

                            runner.LaunchWeaponBurst(
                                profile,
                                useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, _heroWeapon, _heroAnim, profile, aimPos, useOffHand),
                                aimPos,
                                () => target.Alive && target.T != null ? target.T.position + Vector3.up * (MobHeight(target.Kind) * 0.55f) : (Vector3?)null,
                                (shotIdx, totalShots, hitPos) =>
                                {
                                    if (Mode == VmMode.Dead || _hero == null || !target.Alive) return;
                                    float shotPower = totalShots > 1 ? power * (1.12f / totalShots) : power;
                                    ApplySurfaceHeroStrikeOnMob(target, shotPower, false, finisher && shotIdx == totalShots - 1, elem, tag, StatusEffectType.None);
                                    // Jackpot: no impacto do projétil, se estiver na linha de tiro (herói -> ponto de impacto).
                                    Vector3 impactAt = hitPos.sqrMagnitude > 0.0001f ? hitPos : target.T.position;
                                    TryDamageJackpotAlongSegment(capturedFeet, impactAt, 0.9f, shotPower, finisher && shotIdx == totalShots - 1);
                                },
                                capturedStep);
                        }
                        else
                        {
                            ResolveHeroStrikeSurface(curFeet, false);
                        }
                        return;
                    }

                    if (target != null && target.Alive && target.T != null)
                    {
                        float bodyR = Mathf.Max(0.45f, target.Body);
                        float dist = Vector3.Distance(Flat(curFeet), Flat(target.T.position));
                        if (dist <= strikeReach + bodyR + WhiffExtraMeters)
                        {
                            ApplySurfaceHeroStrikeOnMob(target, power, false, finisher, elem, tag, StatusEffectType.None);
                            TryDamageJackpotFromTargetedBasic(strikeReach, false, power, finisher);
                        }
                    }
                    else
                    {
                        ResolveHeroStrikeSurface(curFeet, false);
                    }
                }
            });
        }

        private void TryVmBlinkBehind(SurfaceMob target)
        {
            if (target == null || !target.Alive || target.T == null || _hero == null) return;
            Vector3 ep = target.T.position;
            Vector3 dir = Flat(ep - _hero.position);
            if (dir.sqrMagnitude < 0.001f) dir = _hero.forward;
            dir.Normalize();
            float behind = Mathf.Max(1.2f, target.Body + 0.75f);
            TryMoveHeroSafelyTo(ep + dir * behind, ep);
        }

        private void TryMoveHeroSafelyTo(Vector3 dest, Vector3 lookAtPos)
        {
            if (_hero == null) return;
            Vector3 curFeet = _hero.position - Vector3.up * _heroFoot;
            float gy = ProbeGround(dest + Vector3.up * 2f, out bool found);
            if (!found) return;
            var candidate = new Vector3(dest.x, gy, dest.z);
            if (IsHeroInAcid(candidate) || VaelMoraLayout.IsChasm(new VmVec2(candidate.x, candidate.z))) return;
            if (!CombatLineOfSightAndDetour.HasClearBodyStep(curFeet, candidate, _hero, 0.32f)) return;
            _hero.position = candidate + Vector3.up * _heroFoot;
            var look = Flat(lookAtPos - candidate);
            if (look.sqrMagnitude > 0.001f) _hero.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }

        private bool HasVmSkillLineOfSight(Vector3 fromPos, Vector3 toPos)
        {
            TryResolveVmTargetTransformAtPos(toPos, out Transform targetRoot, out float targetBody);
            return HasVmCombatLineOfSightWithBodyFallback(fromPos, toPos, targetRoot, targetBody);
        }

        private void CollectSurfaceMobCandidates(List<SurfaceMob> mobs, List<Vector3> pos, List<float> radii)
        {
            mobs.Clear(); pos.Clear(); radii.Clear();
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                mobs.Add(m);
                pos.Add(m.T.position);
                radii.Add(Mathf.Max(0.45f, m.Body));
            }
        }

        private readonly List<SurfaceMob> _vmSkillCands = new List<SurfaceMob>();
        private readonly List<Vector3> _vmSkillPos = new List<Vector3>();
        private readonly List<float> _vmSkillRadii = new List<float>();
        private readonly List<int> _vmSkillHits = new List<int>();

        private void ApplySurfaceAreaSkill(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 center)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            center = CombatLineOfSightAndDetour.ClampPointBeforeWall(heroFeet, center, _hero);
            CollectSurfaceMobCandidates(_vmSkillCands, _vmSkillPos, _vmSkillRadii);
            SkillDeliveryRules.ResolveAreaHits(center, spec.RadiusMeters, _vmSkillPos, _vmSkillRadii, HasVmSkillLineOfSight, _vmSkillHits);
            bool heavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            for (int i = 0; i < _vmSkillHits.Count; i++)
            {
                var m = _vmSkillCands[_vmSkillHits[i]];
                if (m.Alive && m.T != null && HasVmCombatLineOfSightWithBodyFallback(heroFeet, m.T.position, m.T, Mathf.Max(0.45f, m.Body)))
                    ApplySurfaceHeroStrikeOnMob(m, Mathf.Max(0.75f, s.PowerMultiplier), true, heavy, s.Element, s.SkillId, s.InflictsStatus);
            }
            TryDamageJackpotInArea(center, spec.RadiusMeters, Mathf.Max(0.75f, s.PowerMultiplier), heavy);
            ApplySurfaceBossAreaDamage(s, spec, center);
            SpawnVmArchetypeSkillVfx(s, center + Vector3.up * 0.25f, Mathf.Max(2.2f, spec.VisualRadiusMeters), 1.05f);
            _audio?.Play(_audio.Impact, 0.85f, 0.85f);
            if (string.Equals(s.SkillId, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase))
                SpawnVaelMoraUltimateBonusVoidSpecters(center);
        }

        private void ApplySurfaceConeSkill(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 dir)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            Vector3 origin = _hero.position - Vector3.up * _heroFoot;
            CollectSurfaceMobCandidates(_vmSkillCands, _vmSkillPos, _vmSkillRadii);
            SkillDeliveryRules.ResolveConeHits(origin, dir, spec.RangeMeters, spec.ConeCosHalfAngle, _vmSkillPos, _vmSkillRadii, HasVmSkillLineOfSight, _vmSkillHits);
            bool heavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            for (int i = 0; i < _vmSkillHits.Count; i++)
            {
                var m = _vmSkillCands[_vmSkillHits[i]];
                if (m.Alive) ApplySurfaceHeroStrikeOnMob(m, Mathf.Max(0.75f, s.PowerMultiplier), true, heavy, s.Element, s.SkillId, s.InflictsStatus);
            }
            TryDamageJackpotInCone(origin, dir, spec.RangeMeters, spec.ConeCosHalfAngle, Mathf.Max(0.75f, s.PowerMultiplier), heavy);
            ApplySurfaceBossConeDamage(s, spec, origin, dir);
            SpawnVmArchetypeSkillVfx(s, origin + dir * Mathf.Min(spec.RangeMeters * 0.65f, 4.5f) + Vector3.up * 0.35f, Mathf.Max(2.2f, spec.RangeMeters * 0.45f), 1.0f);
            _audio?.Play(_audio.Impact, 0.8f, 0.9f);
        }

        private void ApplySurfaceLineSkill(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 dir)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            Vector3 origin = _hero.position - Vector3.up * _heroFoot;
            CollectSurfaceMobCandidates(_vmSkillCands, _vmSkillPos, _vmSkillRadii);
            SkillDeliveryRules.ResolveLineHits(origin, dir, spec.RangeMeters, spec.HalfWidthMeters, _vmSkillPos, _vmSkillRadii, HasVmSkillLineOfSight, _vmSkillHits);
            bool heavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            for (int i = 0; i < _vmSkillHits.Count; i++)
            {
                var m = _vmSkillCands[_vmSkillHits[i]];
                if (m.Alive) ApplySurfaceHeroStrikeOnMob(m, Mathf.Max(0.75f, s.PowerMultiplier), true, heavy, s.Element, s.SkillId, s.InflictsStatus);
            }
            TryDamageJackpotAlongSegment(origin, origin + dir * spec.RangeMeters, spec.HalfWidthMeters, Mathf.Max(0.75f, s.PowerMultiplier), heavy);
            ApplySurfaceBossLineDamage(s, spec, origin, dir);
            ShowVmLineTelegraph(s.SkillId, origin, origin + dir * spec.RangeMeters, spec.HalfWidthMeters, 0.18f, secondary: true);
            SpawnVmArchetypeSkillVfx(s, origin + dir * Mathf.Min(spec.RangeMeters * 0.55f, 5.5f) + Vector3.up * 0.4f, Mathf.Max(2.0f, spec.HalfWidthMeters * 2.2f), 1.0f);
            _audio?.Play(_audio.Impact, 0.8f, 1.0f);
        }

        private void SpawnVmProjectile(ClassSkillBarSlotData s, SkillDeliverySpec spec, SurfaceMob target)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            Vector3 aim = target != null && target.Alive && target.T != null ? target.T.position : feet + _hero.forward * spec.RangeMeters;
            Vector3 dir = Flat(aim - feet);
            if (dir.sqrMagnitude < 0.001f) dir = _hero.forward;
            dir.y = 0f; dir.Normalize();

            var chor = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            Color primary = chor != null ? chor.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            Color secondary = chor != null ? chor.SecondaryColor : Color.white;
            float scale = chor != null ? chor.Scale : 1f;

            var lr = TakeVmLine(s.SkillId, false);
            if (lr != null) { lr.positionCount = 2; lr.loop = false; }

            var p = new VmSkillProjectile
            {
                Slot = s,
                Spec = spec,
                Pos = feet,
                Dir = dir,
                Left = spec.RangeMeters + 1f,
                Lr = lr,
                Vfx = Application.isPlaying ? SkillWorldVfx.SpawnProjectile(feet + Vector3.up * 1.1f, dir, primary, secondary, scale) : null
            };
            _vmProjectiles.Add(p);
        }

        private void TickVmProjectiles(float dt)
        {
            if (_vmProjectiles.Count == 0) return;
            CollectSurfaceMobCandidates(_vmSkillCands, _vmSkillPos, _vmSkillRadii);
            for (int i = _vmProjectiles.Count - 1; i >= 0; i--)
            {
                var p = _vmProjectiles[i];
                float step = Mathf.Min(p.Left, SkillDeliveryRules.ProjectileSpeedMetersPerSecond * dt);
                Vector3 next = p.Pos + p.Dir * step;

                // Colisão física com paredes/raízes/pilares: projétil de skill para no obstáculo em vez de atravessar!
                if (CombatLineOfSightAndDetour.SegmentHitsWorldObstacle(p.Pos + Vector3.up * 1.05f, next + Vector3.up * 1.05f, out Vector3 wallHit, _hero, null))
                {
                    EndVmProjectile(i, p);
                    if (Application.isPlaying)
                        SkillWorldVfx.GroundShockwave(wallHit, 1.0f, new Color(0.75f, 0.92f, 1f), Color.white, 0.20f);
                    continue;
                }

                // Coletor Dourado (Jackpot): projétil de skill colide com ele como com um mob (ou explode em área sobre ele).
                var projJackpot = FindJackpotInThisScene();
                if (projJackpot != null && SegmentDistanceXZ(p.Pos, next, projJackpot.WorldPosition) <= Mathf.Max(0.35f, p.Spec.HalfWidthMeters) + JackpotBodyRadius)
                {
                    Vector3 jat = projJackpot.WorldPosition;
                    EndVmProjectile(i, p);
                    bool jHeavy = VaelMoraCombatRules.IsHeavySkill(p.Slot.PowerMultiplier);
                    if (p.Spec.RadiusMeters > 0f)
                        ApplySurfaceAreaSkill(p.Slot, p.Spec, jat);
                    else
                        TryDamageJackpotInArea(jat, 0.5f, Mathf.Max(0.8f, p.Slot.PowerMultiplier), jHeavy);
                    continue;
                }

                int hitIdx = SkillDeliveryRules.FirstHitAlongSegment(p.Pos, next, p.Spec.HalfWidthMeters, _vmSkillPos, _vmSkillRadii);
                if (hitIdx >= 0)
                {
                    var m = _vmSkillCands[hitIdx];
                    Vector3 at = _vmSkillPos[hitIdx];
                    EndVmProjectile(i, p);
                    if (p.Spec.RadiusMeters > 0f)
                        ApplySurfaceAreaSkill(p.Slot, p.Spec, at);
                    else if (m.Alive)
                    {
                        ApplySurfaceHeroStrikeOnMob(m, Mathf.Max(0.8f, p.Slot.PowerMultiplier), true, VaelMoraCombatRules.IsHeavySkill(p.Slot.PowerMultiplier), p.Slot.Element, p.Slot.SkillId, p.Slot.InflictsStatus);
                        ApplyVmProjectileChain(p, hitIdx);
                    }
                    continue;
                }

                if (TryHitBossAlongProjectileSegment(p.Pos, next, Mathf.Max(0.35f, p.Spec.HalfWidthMeters), out var hitBoss, out int hitBossIdx, out Vector3 hitBossAt))
                {
                    EndVmProjectile(i, p);
                    if (p.Spec.RadiusMeters > 0f)
                        ApplySurfaceAreaSkill(p.Slot, p.Spec, hitBossAt);
                    else
                        ApplyHeroDamageToBoss(hitBoss, hitBossIdx, Mathf.Max(0.8f, p.Slot.PowerMultiplier), true, VaelMoraCombatRules.IsHeavySkill(p.Slot.PowerMultiplier), p.Slot.Element, isRanged: true, reachMeters: Mathf.Max(p.Spec.RangeMeters, 14f));
                    continue;
                }

                p.Pos = next;
                p.Left -= step;
                if (p.Lr != null)
                {
                    Vector3 up = Vector3.up * 1.1f;
                    p.Lr.SetPosition(0, p.Pos + up - p.Dir * 0.9f);
                    p.Lr.SetPosition(1, p.Pos + up);
                }
                SkillWorldVfx.MoveProjectile(p.Vfx, p.Pos + Vector3.up * 1.1f, p.Dir);
                if (p.Left <= 0.001f)
                {
                    Vector3 endPos = p.Pos;
                    EndVmProjectile(i, p);
                    if (p.Spec.RadiusMeters > 0f)
                        ApplySurfaceAreaSkill(p.Slot, p.Spec, endPos);
                }
            }
        }

        /// <summary>"ricocheteia em até N alvos": a partir do 1º acertado, salta para o mais próximo ainda não atingido (mesma regra do Khar-Dûn).</summary>
        private void ApplyVmProjectileChain(VmSkillProjectile p, int firstIdx)
        {
            int chain = SkillHitRules.ParseChainTargets(p.Slot.Description);
            if (chain <= 1) return;
            var order = new List<int>(chain);
            SkillHitRules.ResolveChain(firstIdx, chain, SkillHitRules.ChainJumpRadiusMeters, _vmSkillPos, null, order);
            var mobs = new List<SurfaceMob>(order.Count);
            var from = new List<Vector3>(order.Count);
            for (int j = 1; j < order.Count; j++) { mobs.Add(_vmSkillCands[order[j]]); from.Add(_vmSkillPos[order[j - 1]]); }
            var chor = CharacterActionProfileCatalog.GetSkillChoreography(p.Slot.SkillId);
            Color c1 = chor != null ? chor.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            bool heavy = VaelMoraCombatRules.IsHeavySkill(p.Slot.PowerMultiplier);
            for (int j = 0; j < mobs.Count; j++)
            {
                var m = mobs[j];
                if (m == null || !m.Alive || m.T == null) continue;
                if (Application.isPlaying) SkillWorldVfx.ChainArc(from[j] + Vector3.up * 1.1f, m.T.position + Vector3.up * 1.1f, c1);
                ApplySurfaceHeroStrikeOnMob(m, Mathf.Max(0.8f, p.Slot.PowerMultiplier), true, heavy, p.Slot.Element, p.Slot.SkillId, p.Slot.InflictsStatus);
            }
        }

        private void EndVmProjectile(int idx, VmSkillProjectile p)
        {
            _vmProjectiles.RemoveAt(idx);
            ReturnVmLine(p.Lr);
            SkillWorldVfx.EndProjectile(p.Vfx);
            p.Vfx = null;
        }

        /// <summary>
        /// Aplica golpe completo do herói sobre um SurfaceMob usando exatamente a fórmula e sensação visceral da Fase 1:
        /// altura, arco Frente/Flanco/Costas, crítico real, elemento, VisceralCombatImpactController, TargetHitFlash, hit-stop, knockback e debuff.
        /// </summary>
        private void ApplySurfaceHeroStrikeOnMob(
            SurfaceMob m,
            float power,
            bool isSkill,
            bool heavy,
            ElementType element,
            string skillTag,
            StatusEffectType statusToInflict)
        {
            if (m == null || !m.Alive || m.T == null || _hero == null) return;
            Vector3 hp = _hero.position - Vector3.up * _heroFoot;
            Vector3 ep = m.T.position;
            if (!HasVmCombatLineOfSightWithBodyFallback(hp, ep, m.T, Mathf.Max(0.45f, m.Body))) return;

            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(hp.y, ep.y);
            var arc = TacticalTerrainRules.ComputeArc(hp.x, hp.z, ep.x, ep.z, m.T.eulerAngles.y);
            float arcMult = Session != null && Session.Rng != null
                ? TacticalTerrainRules.RollArcMultiplier(arc, 0, Session.Rng)
                : (arc == RelativeArc.Back ? 1.25f : arc == RelativeArc.Flank ? 1.12f : 1.0f);

            var mu = MobUnitFor(m);
            int dmg = HeroHitOnElement(mu.Level, mu.EffectiveDef, element, arc, heightMult * arcMult, power);
            if (m.Kind == VaelMoraMobKind.TroncoEscudo)
            {
                var to = Flat(ep - hp);
                float ang = to.sqrMagnitude > 0.001f ? Vector3.Angle(m.T.forward, -to.normalized) : 0f;
                dmg = TreeMobRules.ApplyShieldTrunkDamage(dmg, ang, heavy, ref m.HeavyHits, ref m.ShieldBroken);
                if (m.ShieldBroken)
                {
                    foreach (var tr in m.T.GetComponentsInChildren<Transform>(true))
                        if (tr.name == "BranchShield") { tr.gameObject.SetActive(false); break; }
                }
            }

            m.Aggro = true;
            m.HitThisFrame = true;
            m.LastAttackerIsPartner = false;
            m.ShowBarTimer = 6.0f;

            // Aplica debuff real da skill no mob (mostrado nos quadradinhos da CombatTargetHeaderHud!)
            if (statusToInflict != StatusEffectType.None && !MapStatusRules.IsPositive(statusToInflict) && MapStatusRules.IsSupportedOnMap(statusToInflict))
            {
                var rank = m.Def != null && m.Def.IsElite ? StatusTargetRank.General : StatusTargetRank.Common;
                float dur = MapStatusRules.ResolveDurationFor(skillTag, statusToInflict, rank);
                if (dur > 0.05f)
                {
                    MapStatusRules.ApplyOrRefresh(m.Statuses, statusToInflict, dur);
                    FloatingDamageNumberSystem.Spawn(ep + Vector3.up * (MobHeight(m.Kind) + 0.5f), 0, DamagePopupKind.Status, false, false, statusToInflict.ToString().ToUpperInvariant());
                }
            }

            if (_lastWetElementalMod.IsModified && !string.IsNullOrEmpty(_lastWetElementalMod.ShortTagPt))
                FloatingDamageNumberSystem.Spawn(ep + Vector3.up * (MobHeight(m.Kind) + 1.15f), 0,
                    _lastWetElementalMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                    false, false, _lastWetElementalMod.ShortTagPt);

            DamageMobDetailed(m, dmg, heavy, isSkill, element, hp, _lastHitWasCrit, fromPartner: false, attackArc: arc);
            _audio?.Play(_audio.Impact, heavy ? 0.9f : 0.65f, _lastHitWasCrit ? 1.15f : (heavy ? 0.85f : 1.0f));
        }

        // ================================================================ API legada/Abismo/Guardiões preservada
        /// <summary>Lê Espaço (auto-ataque) / Clique / G / 1–8 respeitando UIInputBlocker (usado no Abismo 2.5D).</summary>
        private bool TryBeginHeroAttack(float dt)
        {
            _comboWindowT -= dt;
            RegenMp(dt);
            if (UIInputBlocker.AreGameplayKeysBlocked || IsVaelMoraMenuOpen) return false;
            if (_atkCd > 0f) return false;

            int pressedSlot = SkillHotbarInput.TryReadPressedSlot();
            if (pressedSlot >= 0)
            {
                bool started = BeginSkill(pressedSlot);
                if (started) Session?.NotifyHeroEnteredCombat();
                return started;
            }

            if (GameInputBindings.WasPressed(GameInputAction.WeaponCombo))
            {
                bool started = BeginBasic(true);
                if (started) Session?.NotifyHeroEnteredCombat();
                return started;
            }

            bool attackPressed = GameInputBindings.WasPressed(GameInputAction.Attack)
                              || DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld()
                              || UIInputBlocker.WorldLeftPressedThisFrame()
                              || CameraOrbitInput.WorldRightClickThisFrame();
            if (attackPressed)
            {
                _pendingMouseAttack = false;
                bool started = BeginBasic(false);
                if (started) Session?.NotifyHeroEnteredCombat();
                return started;
            }
            return false;
        }

        private bool BeginBasic(bool heavy)
        {
            FaceNearestCombatTargetForAttack();
            var profile = ResolveHeroBasicWeaponProfile();
            bool isRanged = profile != null && profile.IsRanged;
            _atkHeavy = heavy;
            _curPower = heavy ? VaelMoraCombatRules.HeavyPower : 1f;
            _curReachBonus = 0f; _curHalfAngle = isRanged ? 45f : 75f;
            _atkCd = heavy ? HeavyCooldown : HeroBasicAttackInterval;
            _atkImpactT = heavy ? HeavyImpact : (isRanged ? CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(0.18f)) : LightImpact);
            Vector3 tp = ResolveAttackAimPoint(isRanged ? profile.ReachMeters : 2.6f);
            if (heavy) { _comboStep = 0; _heroAnim?.TriggerWeaponComboAttack(tp, 0.85f * CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier); }
            else
            {
                bool chained = _comboWindowT > 0f;
                _comboStep = chained ? (_comboStep + 1) % AttackTimingRules.BasicAttackChainLength : 0;
                _comboWindowT = CombatFluidityRules.ComputeSafeComboWindowSeconds(_atkCd, 1.45f);
                bool finisher = AttackTimingRules.IsFourHitFinisher(_comboStep);
                if (_heroAnim != null)
                {
                    _heroAnim.SyncBasicVisualComboStep(_comboStep - 1, AttackTimingRules.BasicAttackChainLength);
                    string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, _comboStep, profile, out var st, _heroUnit?.EquippedWeaponId);
                    float blend = chained ? HeroAnimationController.IntraComboBlendSeconds : HeroAnimationController.StrikeBlendSeconds;
                    var info = _heroAnim.PlayCycleAction(clip, st, AttackTimingRules.ImpactSecondsFor(_atkCd, LightCooldown, profile != null ? AttackTimingRules.TempoFor(profile.WeaponKind) : AttackTempoClass.Standard, finisher), _atkCd, "basic_" + (_comboStep + 1), tp, blend);
                    if (info.Valid) _atkImpactT = info.ImpactSeconds;
                    if (profile != null)
                    {
                        var fw = AttackFootworkRules.ForWeapon(profile.WeaponKind, profile.IsTwoHanded, _comboStep, _heroAnim.EquippedGunFamily == GunFamily.Pistol);
                        _heroAnim.BeginAttackFootwork(
                            fw,
                            tp,
                            info.Valid ? info.DurationSeconds : _atkCd,
                            isRanged ? 3.2f : 1.25f,
                            isRanged ? 0f : 3.2f,
                            (x0, z0, x1, z1) => IsPetPointWalkableInVaelMora(new Vector3(x1, tp.y, z1)));
                    }
                }
                _curPower = AttackTimingRules.FourHitComboPowerMultiplier(_comboStep);
            }
            if (!isRanged && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId))
            {
                _heroWeapon?.TriggerVolumetricFlameSwing(SamuraiFlameBladeRules.ResolveForBasicStrike(heavy ? 3 : _comboStep), _atkImpactT + (heavy ? 0.28f : 0.20f));
            }
            else
            {
                Color? tint = isRanged ? new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB) : (Color?)null;
                _heroWeapon?.TriggerWeaponSwingTrail(_atkImpactT + (heavy ? 0.22f : 0.14f), tint, heavy ? 1.25f : 1.0f);
            }
            LastCastSkillId = heavy ? "heavy" : "basic_" + (_comboStep + 1);
            return true;
        }

        private bool BeginSkill(int i)
        {
            if (IsVmHeroCastingActive) return false;
            var slots = GetLiveSkillSlots();
            if (slots == null || i < 0 || i >= slots.Count) return false;
            var s = slots[i];
            if (!CanPayAndCastSlot(s)) return false;

            FaceNearestCombatTargetForAttack();
            if (TryStartVmSkillCast(i, s, null, VmBossTargetKind.None, -1, IsSupportSlot(s), isFreeCast: false, isAbyssLegacy: true))
                return true;

            DispatchLegacySkillPayload(i, s, alreadyPaid: false);
            return true;
        }

        private void DispatchLegacySkillPayload(int i, ClassSkillBarSlotData s, bool alreadyPaid)
        {
            if (s == null) return;
            FaceNearestCombatTargetForAttack();
            if (!alreadyPaid) PaySkillCostAndCooldown(i, s);

            if (VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId))
            {
                if (_heroAnim != null)
                {
                    var st = _heroAnim.GetLoadedClip(HeroMotionState.MagicSummoner) != null
                        ? HeroMotionState.MagicSummoner
                        : HeroMotionState.MagicHeal;
                    var clip = _heroAnim.GetLoadedClip(st);
                    if (clip != null)
                        _heroAnim.PlayTimedAction(HeroAnimationController.GetResourceNameOfClip(clip), st, 0.34f, s.SkillId, null, HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
                }
                SpawnVaelMoraVoidSpecterFromSkill(s, triggerPortalChoreography: true, playSpawnSfx: true);
                _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.35f);
                return;
            }

            Vector3 targetPos = ResolveAttackAimPoint(4.0f);
            float impact = PlayVmSkillGesture(s.SkillId, targetPos, s.Element);
            _skillImpactOverride = impact;

            if (_hero != null && Application.isPlaying)
            {
                AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, _hero.position + Vector3.up * 1.0f, targetPos, this);
                SpawnVmArchetypeSkillVfx(s, targetPos, 2.6f, 1.0f);
            }

            if (IsSupportSlot(s))
            {
                float heal = HeroMaxHp * (s.IsHeal ? 0.24f : 0.08f) * Mathf.Max(1f, s.PowerMultiplier);
                HealUnitWithFeedback(_heroUnit, Mathf.RoundToInt(heal), _hero, isHero: true);
                _audio?.Play(_audio.Chime, 0.6f, 1.2f);
                _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.35f);
                return;
            }
            var spec = SkillDeliveryRules.ForSlot(s);
            _curPower = Mathf.Max(0.5f, s.PowerMultiplier);
            _atkHeavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            switch (spec.Type)
            {
                case SkillDeliveryType.AreaAroundSelf: _curHalfAngle = 180f; _curReachBonus = Mathf.Clamp(spec.RadiusMeters - 2.9f, 0f, 8f); break;
                case SkillDeliveryType.Cone: _curHalfAngle = Mathf.Acos(Mathf.Clamp(spec.ConeCosHalfAngle, -1f, 1f)) * Mathf.Rad2Deg; _curReachBonus = Mathf.Clamp(spec.RangeMeters - 2.9f, 0f, 10f); break;
                case SkillDeliveryType.Single: _curHalfAngle = 75f; _curReachBonus = Mathf.Clamp(ResolveHeroSlotRangeMeters(s) - 2.9f, 0.8f, 18f); break;
                default: _curHalfAngle = 40f; _curReachBonus = Mathf.Clamp(spec.RangeMeters - 2.9f, 0f, 18f); break;
            }
            _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.20f) + 0.12f;
            _atkImpactT = _skillImpactOverride > 0f ? _skillImpactOverride : HeavyImpact;
        }

        private void RegenMp(float dt)
        {
            // Regen de MP agora é única: CombatUnitState.TickPassiveManaRegen (ManaRegenRules) em TickHeroUnitSkillCooldowns.
            // (Antes: +2,5% fixo/s aqui somado à passiva => dobrava a regen no Vael-Mora.)
        }

        // ---------------------------------------------------------------- Amuleto da Corrente Abissal (slot de Colar)
        public bool AmuletEquipped => AbyssAmuletRules.IsEquipped(_heroUnit != null ? _heroUnit.EquippedNecklaceId : null);

        /// <summary>Ao receber o amuleto do baú secreto: equipa no Colar se o slot estiver vazio (pelo EquipmentManager real).</summary>
        private void TryAutoEquipAmulet(string itemId)
        {
            if (itemId != VaelMoraIds.AmuletoCorrenteAbissalItemId || _heroUnit == null) return;
            if (!AbyssAmuletRules.ShouldAutoEquip(_heroUnit.EquippedNecklaceId)) { _hud?.Toast(Ui("vaelmora.ui.amulet_in_bag"), 3f); return; }
            bool ok = false;
            if (Session != null && Session.Inventory != null) ok = EquipmentManager.EquipItem(_heroUnit, itemId, Session.Inventory, out _);
            if (!ok) EquipmentManager.SetEquippedItemId(_heroUnit, EquipmentSlot.Necklace, itemId);
            ApplyAmuletEffects();
            _hud?.Toast(Ui("vaelmora.ui.amulet_equipped"), 3.5f);
        }

        /// <summary>Velocidade de nado e recarga do Anel conforme o colar equipado (chamado todo frame — trocar o colar no menu vale na hora).</summary>
        private void ApplyAmuletEffects()
        {
            bool eq = AmuletEquipped;
            _swim.SpeedMultiplier = AbyssAmuletRules.SwimSpeedMultiplier(eq);
            Temple.Time.CooldownSeconds = AbyssAmuletRules.RingCooldownSeconds(TimeShiftManagerLogic.DefaultCooldown, eq);
            if (ArenaFight != null) ArenaFight.AmuletEquipped = eq;
        }
    }
}
