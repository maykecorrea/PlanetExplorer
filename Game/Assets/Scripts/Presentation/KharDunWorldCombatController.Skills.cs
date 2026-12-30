using System;
using System.Collections.Generic;
using System.Reflection;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Habilidades por tipo (área no alvo, área em volta, projétil, investida, cone, feixe em linha, mira no chão),
    /// telegraph no chão, feedback do spec (CameraPunch/Scale/cores), gestos de suporte e esquiva com i-frames.
    /// O tipo vem do registro da skill (SkillDeliveryRules.ForSlot). Cada alvo atingido passa pelo PerformHeroStrike
    /// (mesma fórmula documentada, altura, arco, crítico, empurrão só em chão andável, hit-stop).
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        // ===== Ganchos de VFX =====
        /// <summary>Início do gesto da skill: (id, tipo, origem, ponto mirado).</summary>
        public event Action<string, SkillDeliveryType, Vector3, Vector3> SkillCastStart;
        /// <summary>Impacto da skill: (id, tipo, posição, raio em m; 0 = alvo único).</summary>
        public event Action<string, SkillDeliveryType, Vector3, float> SkillImpact;
        /// <summary>Projétil saiu: (id, posição, direção, velocidade m/s).</summary>
        public event Action<string, Vector3, Vector3, float> ProjectileSpawn;
        /// <summary>Projétil terminou: (id, posição, acertou inimigo).</summary>
        public event Action<string, Vector3, bool> ProjectileHit;
        /// <summary>Esquiva: (de, para).</summary>
        public event Action<Vector3, Vector3> HeroDodge;

        private sealed class SkillProjectile
        {
            public ClassSkillBarSlotData Slot;
            public SkillDeliverySpec Spec;
            public Vector3 Pos;
            public Vector3 Dir;
            public float Left;
            public LineRenderer Lr;
            public GameObject Vfx;        // camadas visuais (núcleo, halo, rastro, brasas, luz)
            public CastLedger Ledger;     // rajada: parte do total de cada alvo
            public int Part = -1;
        }

        private sealed class HeroDrive
        {
            public Vector3 From, To, Look;
            public float Elapsed, Duration;
        }

        private sealed class Telegraph
        {
            public LineRenderer Lr;
            public float Left;
        }

        private readonly List<SkillProjectile> _projectiles = new List<SkillProjectile>();
        private readonly List<Telegraph> _telegraphs = new List<Telegraph>();
        private readonly Stack<LineRenderer> _linePool = new Stack<LineRenderer>();
        private readonly DodgeRollState _dodge = new DodgeRollState();
        private readonly CombatInputBuffer _fluidBuffer = new CombatInputBuffer();
        private readonly CombatFlowTracker _combatFlow = new CombatFlowTracker();
        private HeroDrive _heroDrive;
        private bool _dodgeBuffered;
        private bool _perfectDodgeTriggeredThisRoll;
        private ClassSkillBarSlotData _queuedFreeCast;
        private bool _suppressSkillFeedback;

        private readonly List<WorldEnemy> _skillCands = new List<WorldEnemy>();
        private readonly List<Vector3> _skillPos = new List<Vector3>();
        private readonly List<float> _skillBody = new List<float>();
        private readonly List<int> _skillHits = new List<int>();

        // ===== Estado da Máquina de Casting Time (M3b2 — SkillCastRules + PlayerCastBarHud + SfxBus + SkillVfxLayers) =====
        private ActiveCastState _activeCast;
        private ClassSkillBarSlotData _activeCastSlot;
        private CombatUnitState _castOwnerUnit;
        private WorldEnemy _activeCastTarget;
        private Vector3 _activeCastAimPoint;
        private float _activeCastRange;
        private bool _activeCastIsSupport;
        private bool _activeCastIsFreeCast;
        private bool _activeCastWasRecoveryCancel;
        private bool _activeCastMoveHeldAtStart;
        private bool _heroTookHitDuringCast;
        private bool _bossStunHardCcInterrupt;

        // ===== Passivas Funcionais de Classe Arcana (AetherChroniclesCatalog — cache 0-alloc) =====
        private CombatUnitState _passiveHeroRef;
        private string _passiveHeroClassId = "";
        private int _passiveHeroLevel = -1;
        private ArcanaClassPassiveSpec _activeHeroPassiveSpec;
        private CombatUnitState _passivePartnerRef;
        private string _passivePartnerClassId = "";
        private int _passivePartnerLevel = -1;
        private ArcanaClassPassiveSpec _activePartnerPassiveSpec;
        private float _heroAutoHealPassiveCd;
        private float _partnerAutoHealPassiveCd;
        private float _heroMoveRegenHpAccum;
        private float _heroMoveRegenMpAccum;
        private bool _inPassiveCounter;

        /// <summary>i-frames da esquiva ativos: o herói não recebe dano.</summary>
        public bool IsHeroInvulnerable => _dodge.IsInvulnerable;
        public bool IsHeroCastingActive => _activeCast != null && _activeCast.IsActive;
        public ActiveCastState ActiveHeroCast => _activeCast;
        public CombatFlowTracker CombatFlow => _combatFlow;
        public CombatInputBuffer FluidInputBuffer => _fluidBuffer;

        private static bool IsPureHealSlot(ClassSkillBarSlotData s)
        {
            if (s == null || !s.IsHeal) return false;
            if (ClonePathCatalog.TryGetSkill(s.SkillId, out var csk))
                return csk.IsPureSupport && csk.IsSupportHeal;
            var node = SkillTreeSystem.GetNode(s.SkillId);
            if (node != null && node.DamageType.DealsDamage())
                return false;
            if (SkillDeliveryRules.IsOffensiveDespiteBuffFlag(isHeal: false, isBuff: true, s.Description, s.SkillId))
                return false;
            string desc = (s.Description ?? "").ToLowerInvariant();
            if (desc.Contains("ferindo") || desc.Contains("empala") || desc.Contains("castiga")
                || desc.Contains("impale") || desc.Contains("damaging"))
                return false;
            var dmgType = SkillDamageTypeRules.Classify(
                s.SkillId, s.Element, isPassive: false, isHeal: s.IsHeal, isBuff: s.IsSelfOrPartyBuff,
                catalogIsMagical: null, titlePt: s.DisplayName, descriptionPt: s.Description);
            return !dmgType.DealsDamage();
        }

        private bool IsSupportSlot(ClassSkillBarSlotData s)
        {
            if (s == null || PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(s.SkillId))
                return false;
            if (ClonePathCatalog.TryGetSkill(s.SkillId, out var csk))
                return csk.IsPureSupport;
            if (VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId))
                return true;
            if (IsPureHealSlot(s))
                return true;
            return s.IsSelfOrPartyBuff
                   && !SkillDeliveryRules.IsOffensiveDespiteBuffFlag(false, s.IsSelfOrPartyBuff, s.Description, s.SkillId);
        }

        private static bool IsSelfOrGroundPhysicsSpell(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return false;
            return string.Equals(skillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, PhysicsDefyingSpellRules.GravityInversionId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, PhysicsDefyingSpellRules.SingularityFoldId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, PhysicsDefyingSpellRules.ChronoRewindStrikeId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, PhysicsDefyingSpellRules.AntimatterCollapseId, StringComparison.OrdinalIgnoreCase);
        }

        private bool GridLineClear(Vector3 a, Vector3 b)
        {
            var nav = Nav;
            return nav == null || nav.CanMoveWorld(a.x, a.z, b.x, b.z, terrainOnly: true);
        }

        private bool GridCanMove(float fx, float fz, float tx, float tz)
        {
            var nav = Nav;
            return nav == null || nav.CanMoveWorld(fx, fz, tx, tz);
        }

        /// <summary>
        /// Trava definitiva contra ataque pelas paredes: exige linha livre TANTO na malha lógica (paredes da caverna/cidade)
        /// QUANTO nos colisores físicos 3D (pilares, arcos, fontes, rochas e muros).
        /// </summary>
        private bool HasClearAttackLineOfSight(Vector3 fromPos, Vector3 toPos, Transform ignoreA = null, Transform ignoreB = null)
        {
            return CombatLineOfSightAndDetour.HasCombatLineOfSightWithGrid(fromPos, toPos, GridLineClear, ignoreA, ignoreB);
        }

        /// <summary>
        /// Variante consciente do raio corporal do alvo (Boss, Mini-Boss Estratégico e monstros grandes com Radius >= 1.1 m):
        /// testa o centro no solo e, se apenas a quina de um degrau/prop bloquear o segmento até o centro,
        /// valida 3 pontos visíveis da borda frontal virada para o atacante.
        /// Paredes sólidas e o portão selado continuam bloqueando 100% dos raios.
        /// </summary>
        private bool HasClearAttackLineOfSightForTarget(Vector3 fromPos, WorldEnemy e, Transform ignoreA = null)
        {
            if (e == null) return false;
            Vector3 ep = GroundAt(e);
            if (HasClearAttackLineOfSight(fromPos, ep, ignoreA, e.T))
                return true;
            if (!e.IsBoss && !e.IsStrategicMiniBoss && e.Radius < 1.1f) return false;

            // Tenta também a posição visual real do Boss (caso difira durante transição de animação) e a borda frontal do corpo grande.
            if (e.IsBoss && e.T != null)
            {
                Vector3 center = new Vector3(e.T.position.x, _bossGroundY, e.T.position.z);
                if ((center - ep).sqrMagnitude > 0.04f && HasClearAttackLineOfSight(fromPos, center, ignoreA, e.T))
                    return true;
            }

            Vector3 toFrom = fromPos - ep;
            toFrom.y = 0f;
            float dist = toFrom.magnitude;
            if (dist <= 0.15f) return true;
            Vector3 dir = toFrom / dist;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            float baseRadius = e.IsBoss
                ? AutoCombatRules.BossBodyRadiusMeters * 0.85f
                : Mathf.Max(e.Radius, e.IsStrategicMiniBoss && e.MiniBossSpecies != null ? e.MiniBossSpecies.HitRadiusMeters : 0f) * 0.82f;
            float bodyR = Mathf.Min(dist - 0.1f, baseRadius);
            if (bodyR <= 0.15f) return true;

            Vector3 front = ep + dir * bodyR;
            if (HasClearAttackLineOfSight(fromPos, front, ignoreA, e.T)) return true;
            Vector3 flankL = ep + dir * (bodyR * 0.55f) + side * (bodyR * 0.65f);
            if (HasClearAttackLineOfSight(fromPos, flankL, ignoreA, e.T)) return true;
            Vector3 flankR = ep + dir * (bodyR * 0.55f) - side * (bodyR * 0.65f);
            if (HasClearAttackLineOfSight(fromPos, flankR, ignoreA, e.T)) return true;
            return false;
        }

        private bool SkillLineClear(Vector3 a, Vector3 b)
        {
            return HasClearAttackLineOfSight(a, b, _scene != null ? _scene.HeroTransform : null, null);
        }

        private Vector3 ClampPointToClearLine(Vector3 originPos, Vector3 desiredPos)
        {
            Vector3 dir = desiredPos - originPos;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.05f) return desiredPos;
            Vector3 gridClamped = SkillDeliveryRules.ResolveLineEnd(
                new Vector3(originPos.x, desiredPos.y, originPos.z),
                dir / dist,
                dist,
                SkillDeliveryRules.GridProbeStepMeters,
                GridCanMove);
            gridClamped.y = desiredPos.y;
            return CombatLineOfSightAndDetour.ClampPointBeforeWall(
                originPos,
                gridClamped,
                _scene != null ? _scene.HeroTransform : null);
        }

        // ===== Ponte Zero-Alloc de Animação de Conjuração (M3b2 <-> Wave 3 M2 HeroAnimationController) =====
        private static class HeroCastAnimBridge
        {
            private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            private static readonly Type[] CastSig3 = { typeof(string), typeof(string), typeof(bool) };
            private static readonly object BoxedTrue = true;
            private static readonly object BoxedFalse = false;
            private static readonly object[] Args3 = new object[3];
            private static readonly object[] Args0 = Array.Empty<object>();

            private static bool _initialized;
            private static MethodInfo _miChannelLoop;
            private static MethodInfo _miRelease;
            private static MethodInfo _miCancel;
            private static Action<HeroAnimationController, string, string, bool> _delChannelLoop;
            private static Action<HeroAnimationController, string, string, bool> _delRelease;
            private static Action<HeroAnimationController> _delCancel;

            private static void EnsureInitialized()
            {
                if (_initialized) return;
                _initialized = true;
                var t = typeof(HeroAnimationController);
                _miChannelLoop = t.GetMethod("PlayCastChannelLoop", Flags, null, CastSig3, null);
                _miRelease = t.GetMethod("PlayCastRelease", Flags, null, CastSig3, null);
                _miCancel = t.GetMethod("CancelCastAnimation", Flags, null, Type.EmptyTypes, null);

                _delChannelLoop = TryBind3(_miChannelLoop);
                _delRelease = TryBind3(_miRelease);
                _delCancel = TryBind0(_miCancel);
            }

            private static Action<HeroAnimationController, string, string, bool> TryBind3(MethodInfo mi)
            {
                if (mi == null || mi.ReturnType != typeof(void)) return null;
                try { return (Action<HeroAnimationController, string, string, bool>)Delegate.CreateDelegate(typeof(Action<HeroAnimationController, string, string, bool>), null, mi, false); }
                catch { return null; }
            }

            private static Action<HeroAnimationController> TryBind0(MethodInfo mi)
            {
                if (mi == null || mi.ReturnType != typeof(void)) return null;
                try { return (Action<HeroAnimationController>)Delegate.CreateDelegate(typeof(Action<HeroAnimationController>), null, mi, false); }
                catch { return null; }
            }

            public static bool HasDedicatedChannelLoop
            {
                get { EnsureInitialized(); return _delChannelLoop != null || _miChannelLoop != null; }
            }

            public static bool PlayChannelLoop(HeroAnimationController ha, string skillId, string castSchool, bool isFemale, float durationSeconds)
            {
                if (ha == null || ha.IsDead) return false;
                EnsureInitialized();
                string sid = skillId ?? "";
                string sch = castSchool ?? "";
                if (_delChannelLoop != null) { _delChannelLoop(ha, sid, sch, isFemale); return true; }
                if (_miChannelLoop != null)
                {
                    Args3[0] = sid; Args3[1] = sch; Args3[2] = isFemale ? BoxedTrue : BoxedFalse;
                    try { _miChannelLoop.Invoke(ha, Args3); return true; }
                    finally { Args3[0] = null; Args3[1] = null; Args3[2] = null; }
                }
                // Fallback seguro: TriggerActionAnimation mantém _timedActive == false para não congelar SlowWalk35/Full!
                ha.TriggerActionAnimation(HeroMotionState.MagicCast1, Mathf.Max(0.35f, durationSeconds + 0.15f));
                return false;
            }

            public static void ExtendFallbackChannelIfNeeded(HeroAnimationController ha, float remainingSeconds)
            {
                if (ha == null || ha.IsDead || HasDedicatedChannelLoop) return;
                if (ha.ActionOverrideRemaining < remainingSeconds + 0.05f)
                    ha.TriggerActionAnimation(HeroMotionState.MagicCast1, Mathf.Max(0.25f, remainingSeconds + 0.15f));
            }

            public static bool PlayRelease(HeroAnimationController ha, string skillId, string castSchool, bool isFemale)
            {
                if (ha == null || ha.IsDead) return false;
                EnsureInitialized();
                string sid = skillId ?? "";
                string sch = castSchool ?? "";
                if (_delRelease != null) { _delRelease(ha, sid, sch, isFemale); return true; }
                if (_miRelease != null)
                {
                    Args3[0] = sid; Args3[1] = sch; Args3[2] = isFemale ? BoxedTrue : BoxedFalse;
                    try { _miRelease.Invoke(ha, Args3); return true; }
                    finally { Args3[0] = null; Args3[1] = null; Args3[2] = null; }
                }
                return false;
            }

            public static void CancelCast(HeroAnimationController ha)
            {
                if (ha == null || ha.IsDead) return;
                EnsureInitialized();
                if (_delCancel != null) { _delCancel(ha); return; }
                if (_miCancel != null) { _miCancel.Invoke(ha, Args0); return; }
                // Fallback seguro: limpa tanto _timedActive quanto _actionOverrideTimer (evita pose travada por 2s)!
                if (ha.IsTimedActionActive)
                {
                    ha.CancelTimedAction(blendToIdle: true);
                    return;
                }
                if (ha.ActionOverrideRemaining > 0.001f)
                {
                    var stanceClip = ha.ResolveArcanaCombatStanceClip();
                    string clipName = stanceClip != null ? HeroAnimationController.GetResourceNameOfClip(stanceClip) : null;
                    if (string.IsNullOrEmpty(clipName) || !ha.PlayCombatIdleClip(clipName, 0.12f))
                        ha.TriggerAmbientIdleState(HeroMotionState.IdleOrStop, 0f);
                }
            }
        }

        // ===== Passivas Funcionais de Classe Arcana (Ortogonais à curva M3a ApplyCurveTo) =====
        private void SyncArcanaClassPassives(bool force)
        {
            var hero = Hero;
            if (hero != null)
            {
                string cls = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(hero);
                if (force || !ReferenceEquals(_passiveHeroRef, hero)
                    || !string.Equals(_passiveHeroClassId, cls, StringComparison.OrdinalIgnoreCase)
                    || _passiveHeroLevel != hero.Level)
                {
                    // Usa ledger serializado em CombatUnitState (sb-core-skills-2 #4039) — zero re-stack em save/reload.
                    _activeHeroPassiveSpec = AetherChroniclesCatalog.ApplyArcanaClassPassives(hero, cls, hero.Level);
                    _passiveHeroRef = hero;
                    _passiveHeroClassId = cls ?? "";
                    _passiveHeroLevel = hero.Level;
                    ApplyCombatStartPassiveBuffs(hero, _scene != null ? _scene.HeroTransform : null, _activeHeroPassiveSpec);
                }
            }
            else
            {
                _passiveHeroRef = null;
                _passiveHeroClassId = "";
                _passiveHeroLevel = -1;
                _activeHeroPassiveSpec = null;
            }

            var partner = PartnerUnit;
            if (partner != null)
            {
                string pCls = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(partner);
                if (force || !ReferenceEquals(_passivePartnerRef, partner)
                    || !string.Equals(_passivePartnerClassId, pCls, StringComparison.OrdinalIgnoreCase)
                    || _passivePartnerLevel != partner.Level)
                {
                    _activePartnerPassiveSpec = AetherChroniclesCatalog.ApplyArcanaClassPassives(partner, pCls, partner.Level);
                    _passivePartnerRef = partner;
                    _passivePartnerClassId = pCls ?? "";
                    _passivePartnerLevel = partner.Level;
                    ApplyCombatStartPassiveBuffs(partner, _scene != null ? _scene.PartnerTransform : null, _activePartnerPassiveSpec);
                }
            }
            else
            {
                _passivePartnerRef = null;
                _passivePartnerClassId = "";
                _passivePartnerLevel = -1;
                _activePartnerPassiveSpec = null;
            }
        }

        private static void ApplyCombatStartPassiveBuffs(CombatUnitState u, Transform t, ArcanaClassPassiveSpec spec)
        {
            if (u == null || spec == null || u.Statuses == null || u.IsDowned || u.CurrentHp <= 0) return;
            const float passiveBuffDuration = 18f;
            if (spec.GrantsAutoProtectAtStart && !MapStatusRules.Has(u.Statuses, StatusEffectType.Protect))
            {
                MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Protect, passiveBuffDuration);
                BindStatusVfx(t, u);
            }
            if (spec.GrantsAutoShellAtStart && !MapStatusRules.Has(u.Statuses, StatusEffectType.Shell))
            {
                MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Shell, passiveBuffDuration);
                BindStatusVfx(t, u);
            }
            if (spec.GrantsFloatAtCombatStart && !MapStatusRules.Has(u.Statuses, StatusEffectType.Float))
            {
                MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Float, passiveBuffDuration);
                BindStatusVfx(t, u);
            }
        }

        private int EffectiveSkillMpCost(ClassSkillBarSlotData s)
            => s == null ? 0 : AetherChroniclesCatalog.ComputePassiveEffectiveMpCost(Hero, s.MpCost);

        private float ResolvePassiveCritBonus(CombatUnitState unit)
        {
            if (unit == null) return 0f;
            if (ReferenceEquals(unit, _passiveHeroRef) && _activeHeroPassiveSpec != null)
                return Mathf.Max(0f, _activeHeroPassiveSpec.CritChanceBonus);
            if (ReferenceEquals(unit, _passivePartnerRef) && _activePartnerPassiveSpec != null)
                return Mathf.Max(0f, _activePartnerPassiveSpec.CritChanceBonus);
            return 0f;
        }

        private PassiveReactionResult EvaluateAndStagePassiveReaction(CombatUnitState unit, int incomingDamage)
        {
            if (unit == null || incomingDamage <= 0 || _inPassiveCounter) return null;
            float roll01 = Session?.Rng != null ? (float)Session.Rng.NextDouble() : UnityEngine.Random.value;
            return AetherChroniclesCatalog.EvaluatePassiveReactionOnHit(unit, incomingDamage, roll01);
        }

        private void ApplyStagedPassiveReaction(CombatUnitState unit, bool isPartner, PassiveReactionResult reaction, WorldEnemy monsterHit)
        {
            if (unit == null || reaction == null || unit.CurrentHp <= 0) return;
            Transform t = isPartner ? (_scene != null ? _scene.PartnerTransform : null) : (_scene != null ? _scene.HeroTransform : null);

            if (reaction.RestoredMp > 0 && unit.MaxMp > 0)
            {
                int prevMp = unit.CurrentMp;
                unit.CurrentMp = Math.Min(unit.MaxMp, unit.CurrentMp + reaction.RestoredMp);
                int gained = unit.CurrentMp - prevMp;
                if (gained > 0 && t != null && Application.isPlaying)
                    FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * 2.1f, 0, DamagePopupKind.Status, false, false, "+" + gained + " MP");
            }

            if (reaction.AutoHealedHp > 0)
            {
                ref float cd = ref (isPartner ? ref _partnerAutoHealPassiveCd : ref _heroAutoHealPassiveCd);
                if (cd <= 0f)
                {
                    cd = 10.0f;
                    HealUnit(unit, reaction.AutoHealedHp, t);
                }
            }

            if (reaction.TriggeredCounter && reaction.CounterDamage > 0 && monsterHit != null && IsAlive(monsterHit) && !_inPassiveCounter)
            {
                _inPassiveCounter = true;
                try
                {
                    int cDmg = reaction.CounterDamage;
                    Vector3 ep = EnemyPos(monsterHit);
                    if (monsterHit.IsBoss)
                    {
                        var brain = monsterHit.Boss != null ? monsterHit.Boss.Brain : null;
                        if (brain == null || brain.IsVanishedInSpecial) return;
                        cDmg = brain.TakeDamage(cDmg, 0f, 0f, ResolveHeroBossZone());
                        monsterHit.Hp = brain.CurrentHp;
                    }
                    else if (!TryApplyJackpotEnemyDamage(monsterHit, cDmg, true))
                    {
                        if (monsterHit.IsStrategicMiniBoss)
                            ApplyStrategicMiniBossDamageMitigation(monsterHit, ref cDmg, isCrit: true, isSkill: false);
                        monsterHit.Hp = Mathf.Max(0, monsterHit.Hp - cDmg);
                    }
                    if (Application.isPlaying)
                    {
                        FloatingDamageNumberSystem.Spawn(ep + Vector3.up * Mathf.Min(monsterHit.Height, 3.2f), cDmg, DamagePopupKind.Physical, true);
                        FloatingDamageNumberSystem.Spawn(ep + Vector3.up * (Mathf.Min(monsterHit.Height, 3.2f) + 0.65f), 0, DamagePopupKind.Status, false, false, "CONTRAGOLPE!");
                    }
                    RecordChronoEchoDamage(monsterHit, cDmg, "passive_counter");
                    if (monsterHit.Hp <= 0) OnEnemyKilled(monsterHit, unit);
                }
                finally
                {
                    _inPassiveCounter = false;
                }
            }
        }

        private float ApplyCastAndPassiveMoveMultiplier(float statusMoveMult)
        {
            float castMult = IsHeroCastingActive && _activeCast != null && _activeCast.Spec != null
                ? SkillCastRules.ResolveMovementSpeedMultiplier(_activeCast.Spec.MovementMode)
                : 1.0f;
            float passiveMult = 1.0f;
            if (statusMoveMult > 0f && castMult > 0f && _activeHeroPassiveSpec != null && _activeHeroPassiveSpec.MoveSpeedBonusPercent > 0f)
                passiveMult = 1.0f + Mathf.Clamp(_activeHeroPassiveSpec.MoveSpeedBonusPercent, 0f, 0.30f);
            return statusMoveMult * passiveMult * castMult;
        }

        private void TickPassiveMoveRegen(float dt)
        {
            if (_heroAutoHealPassiveCd > 0f) _heroAutoHealPassiveCd = Mathf.Max(0f, _heroAutoHealPassiveCd - dt);
            if (_partnerAutoHealPassiveCd > 0f) _partnerAutoHealPassiveCd = Mathf.Max(0f, _partnerAutoHealPassiveCd - dt);

            var hero = Hero;
            var spec = _activeHeroPassiveSpec;
            if (hero == null || spec == null || _scene == null || _heroDeathTimer > 0f || hero.IsDowned || hero.CurrentHp <= 0)
                return;
            if (!spec.GrantsMoveRegenHp && !spec.GrantsMoveRegenMp)
                return;
            if (_scene.LastHeroVelocity.sqrMagnitude <= 0.25f)
                return;

            if (spec.GrantsMoveRegenHp && hero.CurrentHp < hero.MaxHp)
            {
                _heroMoveRegenHpAccum += hero.MaxHp * 0.015f * dt;
                int hpTick = Mathf.FloorToInt(_heroMoveRegenHpAccum);
                if (hpTick >= 1)
                {
                    _heroMoveRegenHpAccum -= hpTick;
                    hero.CurrentHp = Math.Min(hero.MaxHp, hero.CurrentHp + hpTick);
                }
            }
            if (spec.GrantsMoveRegenMp && hero.CurrentMp < hero.MaxMp)
            {
                _heroMoveRegenMpAccum += hero.MaxMp * 0.015f * dt;
                int mpTick = Mathf.FloorToInt(_heroMoveRegenMpAccum);
                if (mpTick >= 1)
                {
                    _heroMoveRegenMpAccum -= mpTick;
                    hero.CurrentMp = Math.Min(hero.MaxMp, hero.CurrentMp + mpTick);
                }
            }
        }

        // ===== Helpers da Máquina de Casting Time =====
        private PlayerCastBarHud ResolveHeroCastBarHud()
        {
            var compact = _scene != null ? _scene.GetComponent<CompactSceneVitalsAndClassBarHud>() : null;
            if (compact != null && compact.CastBarHud != null)
                return compact.CastBarHud;
            return CompactSceneVitalsAndClassBarHud.ActiveInstance != null
                ? CompactSceneVitalsAndClassBarHud.ActiveInstance.CastBarHud
                : null;
        }

        private SkillVfxLayers ResolveHeroVfxLayers()
        {
            return _scene != null && _scene.HeroTransform != null
                ? _scene.HeroTransform.GetComponent<SkillVfxLayers>()
                : null;
        }

        private bool ResolveControlledHeroIsFemale(HeroAnimationController ha)
        {
            if (ha != null) return ha.ResolveEffectiveIsFemale();
            if (Session?.Avatar != null && Session.Avatar.IsConfigured) return Session.Avatar.IsFemale;
            return Session?.Journey != null && Session.Journey.HeroIsFemale;
        }

        private bool HasCastInterruptingHardCc(CombatUnitState u)
        {
            if (u == null || u.Statuses == null) return false;
            bool immuneToSilence = ReferenceEquals(u, Hero)
                && _activeHeroPassiveSpec != null
                && _activeHeroPassiveSpec.GrantsSilenceImmunity;
            if (!immuneToSilence)
                return SkillCastRules.HasHardCcInterruptingCast(u);
            for (int i = 0; i < u.Statuses.Count; i++)
            {
                var st = u.Statuses[i];
                if (st != null && st.RemainingSeconds > 0f && st.Type != StatusEffectType.Silence && SkillCastRules.IsHardCcStatus(st.Type))
                    return true;
            }
            return false;
        }

        private static string ResolveDeliveryKindForSlot(ClassSkillBarSlotData s)
        {
            if (s == null) return "Single";
            return SkillCastRules.InferDeliveryKind(s.SkillId, s.Description, s.RangeMax, s.IsHeal, s.IsSelfOrPartyBuff, s.IsAreaOfEffect);
        }

        private static float ResolveCastCircleRadius(ClassSkillBarSlotData s)
        {
            if (s == null) return 1.55f;
            if (PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(s.SkillId)) return 2.15f;
            return s.IsAreaOfEffect ? 1.85f : 1.55f;
        }

        private Vector3 ResolveCastAimPoint(ClassSkillBarSlotData s, WorldEnemy target, bool isSupport, bool isFreeCast)
        {
            Vector3 hp = HeroPos;
            Vector3 heroGround = new Vector3(hp.x, _scene != null ? _scene.CurrentHeroGroundY : hp.y, hp.z);
            if (isSupport || string.Equals(s.SkillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase))
                return heroGround;

            if (target != null && IsAlive(target))
                return ClampPointToClearLine(hp, GroundAt(target));

            if (PhysicsDefyingSpellRules.TryGetSpec(s.SkillId, out var pSpec))
            {
                float maxRange = Mathf.Max(3.5f, pSpec.SecondaryRangeMeters);
                return ResolveGroundAimPoint(maxRange);
            }

            if (isFreeCast)
            {
                var d = SkillDeliveryRules.ForSlot(s);
                if (d.Type == SkillDeliveryType.GroundTarget)
                    return ResolveGroundAimPoint(d.RangeMeters);
                return heroGround;
            }

            Vector3 fwd = _scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            return ClampPointToClearLine(hp, heroGround + fwd * 4.0f);
        }

        private Vector3 ResolveGroundAimPoint(float maxRangeMeters)
        {
            Vector3 hp = HeroPos;
            Vector3 aim;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Vector3 g = default;
            bool cursorOk = mouse != null && TryGetGroundPoint(mouse.position.ReadValue(), out g);
            bool hasTarget = _target != null && IsTargetable(_target)
                && HasClearAttackLineOfSightForTarget(hp, _target, _scene != null ? _scene.HeroTransform : null);
            switch (SkillDeliveryRules.ResolveGroundTargetAimSource(hasTarget, cursorOk))
            {
                case GroundTargetAimSource.SelectedTarget: aim = GroundAt(_target); break;
                case GroundTargetAimSource.CursorGround: aim = g; break;
                default: aim = hp + (_scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward) * maxRangeMeters; break;
            }
            Vector3 dir = aim - hp; dir.y = 0f;
            float want = Mathf.Min(maxRangeMeters, dir.magnitude);
            Vector3 targetPt = dir.sqrMagnitude > 0.0001f ? new Vector3(hp.x, aim.y, hp.z) + dir.normalized * want : new Vector3(hp.x, aim.y, hp.z);
            return ClampPointToClearLine(hp, targetPt);
        }

        private void TryBeginOrExecuteSkillSlot(ClassSkillBarSlotData s, WorldEnemy target, bool isSupport, bool isFreeCast, bool cancelledRecovery)
        {
            if (s == null || Hero == null || _heroDeathTimer > 0f || IsHeroCastingActive) return;
            int effMp = EffectiveSkillMpCost(s);
            if (!s.IsUnlocked || Hero.GetEffectiveSkillCooldown(s.SkillId) > 0.01f || Hero.CurrentMp < effMp) return;
            if (HeroSkillBlockedByStatus(s) || HasCastInterruptingHardCc(Hero)) return;

            string deliveryKind = ResolveDeliveryKindForSlot(s);
            var spec = SkillCastRules.ResolveSpec(s.SkillId, s.RequiredLevel, s.MpCost, deliveryKind);
            float effectiveCast = SkillCastRules.ComputeEffectiveCastSeconds(Hero, spec.BaseCastSeconds);

            if (spec.BaseCastSeconds <= 0f || effectiveCast <= 0f)
            {
                ExecuteInstantSkillPayload(s, target, ResolveCastAimPoint(s, target, isSupport, isFreeCast), SlotRangeMeters(s), isSupport, isFreeCast, cancelledRecovery);
                return;
            }

            BeginHeroCast(s, spec, target, SlotRangeMeters(s), isSupport, isFreeCast, cancelledRecovery);
        }

        private void TryBeginOrExecuteTargetedSlot(ClassSkillBarSlotData slot, WorldEnemy target, float range, bool cancelledRecovery)
        {
            if (slot == null || Hero == null || _heroDeathTimer > 0f || IsHeroCastingActive) return;
            int effMp = EffectiveSkillMpCost(slot);
            if (!slot.IsUnlocked || Hero.GetEffectiveSkillCooldown(slot.SkillId) > 0.01f || Hero.CurrentMp < effMp) return;
            if (HeroSkillBlockedByStatus(slot) || HasCastInterruptingHardCc(Hero)) return;

            if (target != null && target.IsBoss && target.Boss != null && target.Boss.Brain != null && target.Boss.Brain.IsVanishedInSpecial)
            {
                ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                return;
            }

            // Impossível atacar através de paredes (nem 2D WalkGrid nem 3D Physics)
            if (target != null && IsAlive(target)
                && !HasClearAttackLineOfSightForTarget(HeroPos, target, _scene != null ? _scene.HeroTransform : null))
            {
                ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                return;
            }

            string deliveryKind = ResolveDeliveryKindForSlot(slot);
            var spec = SkillCastRules.ResolveSpec(slot.SkillId, slot.RequiredLevel, slot.MpCost, deliveryKind);
            float effectiveCast = SkillCastRules.ComputeEffectiveCastSeconds(Hero, spec.BaseCastSeconds);

            if (spec.BaseCastSeconds <= 0f || effectiveCast <= 0f)
            {
                Vector3 aimPt = target != null && IsAlive(target) ? ClampPointToClearLine(HeroPos, GroundAt(target)) : ResolveCastAimPoint(slot, target, false, false);
                ExecuteInstantSkillPayload(slot, target, aimPt, range, isSupport: false, isFreeCast: false, cancelledRecovery: cancelledRecovery);
                return;
            }

            BeginHeroCast(slot, spec, target, range, isSupport: false, isFreeCast: false, cancelledRecovery: cancelledRecovery);
        }

        private void ExecuteInstantSkillPayload(ClassSkillBarSlotData s, WorldEnemy target, Vector3 aimPoint, float range, bool isSupport, bool isFreeCast, bool cancelledRecovery)
        {
            if (PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(s.SkillId))
            {
                int effMp = EffectiveSkillMpCost(s);
                Hero.CurrentMp = Math.Max(0, Hero.CurrentMp - effMp);
                if (s.CooldownTotalSeconds > 0.01f) Hero.SetSkillCooldown(s.SkillId, s.CooldownTotalSeconds);
                Hero.TriggerGlobalCooldown();
                _combatFlow.RegisterSkillCast(s.SkillId, s.CooldownTotalSeconds >= 60f, cancelledRecovery);
                if (!s.IsBasicFreeSkill) Session?.NotifyWorldSkillCast(1);
                _basicCd = CombatFluidityRules.ComputePostSkillBasicCooldown(HeroBasicAttackInterval, _combatFlow.Flow01);
                TryExecutePhysicsDefyingSpell(s, target, aimPoint);
                return;
            }

            if (isSupport)
            {
                ExecuteSupportSkill(s, alreadyPaid: false);
                return;
            }

            if (isFreeCast)
            {
                ExecuteFreeCast(s, cancelledRecovery, alreadyPaid: false, precomputedCenter: aimPoint);
                return;
            }

            bool targetAlive = target != null && IsAlive(target);
            bool targetTargetable = targetAlive && IsTargetable(target);
            bool hasLos = targetTargetable && HasClearAttackLineOfSightForTarget(HeroPos, target, _scene != null ? _scene.HeroTransform : null);
            if (!CrabBossCombatFixRules.CanCommitSkillResources(requiresTarget: true, targetAlive, targetTargetable, hasLos))
            {
                if (target != null && target.IsBoss && target.Boss?.Brain != null && target.Boss.Brain.IsVanishedInSpecial)
                    ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                else if (targetTargetable && !hasLos)
                    ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                else
                    ToastSkillBlocked($"Sem alvo para {s.DisplayName}.");
                return;
            }

            int mp = EffectiveSkillMpCost(s);
            Hero.CurrentMp = Math.Max(0, Hero.CurrentMp - mp);
            if (s.CooldownTotalSeconds > 0.01f) Hero.SetSkillCooldown(s.SkillId, s.CooldownTotalSeconds);
            Hero.TriggerGlobalCooldown();
            _combatFlow.RegisterSkillCast(s.SkillId, s.CooldownTotalSeconds >= 60f, cancelledRecovery);
            if (!s.IsBasicFreeSkill) Session?.NotifyWorldSkillCast(1);
            Vector3 tp = target != null && IsAlive(target) ? EnemyPos(target) : aimPoint;
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(s.SkillId, HeroPos, tp, null, Hero != null && Hero.IsSkillTranscended(s.SkillId));
            if (s.IsBasicFreeSkill || !TryStartTypedSkill(s, target, range))
                StartHeroStrike(target, s.IsBasicFreeSkill ? s.PowerMultiplier : SkillPowerAgainst(s, target), !s.IsBasicFreeSkill, s.Element, s.SkillId, range);
            _basicCd = CombatFluidityRules.ComputePostSkillBasicCooldown(HeroBasicAttackInterval, _combatFlow.Flow01);
        }

        private void BeginHeroCast(ClassSkillBarSlotData s, SkillCastSpec spec, WorldEnemy target, float range, bool isSupport, bool isFreeCast, bool cancelledRecovery)
        {
            // Regra absoluta de Casting Time: NUNCA deduzir MP, CD ou GCD no início — somente em CastStatePhase.Completed!
            _activeCast = SkillCastRules.BeginCast(spec, Hero, releaseDurationSeconds: 0f);
            _activeCastSlot = s;
            _castOwnerUnit = Hero;
            _activeCastTarget = target;
            _activeCastAimPoint = ResolveCastAimPoint(s, target, isSupport, isFreeCast);
            _activeCastRange = range;
            _activeCastIsSupport = isSupport;
            _activeCastIsFreeCast = isFreeCast;
            _activeCastWasRecoveryCancel = cancelledRecovery;
            _activeCastMoveHeldAtStart = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.04f;
            _heroTookHitDuringCast = false;
            _bossStunHardCcInterrupt = false;

            _scene?.ClearClickMove();
            if (!isSupport && !string.Equals(s.SkillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase))
                _scene?.FaceHeroTowards(_activeCastAimPoint);

            if (_scene != null && Hero != null)
                _scene.HeroStatusMoveMultiplier = ApplyCastAndPassiveMoveMultiplier(MapStatusRules.MoveSpeedMultiplier(Hero.Statuses));

            SkillVfxLayers.NoteSkillElement(s.SkillId, s.Element);
            SkillVfxLayers.NoteSkillArchetype(s.SkillId, SkillVfxArchetypeCatalog.ResolveForSkill(s.SkillId, s.Element, s.IsHeal, s.IsSelfOrPartyBuff));

            var vfxLayers = ResolveHeroVfxLayers();
            vfxLayers?.StartCastChannelLoop(s.SkillId, spec.CastAnimationSchool, s.Element, _activeCast.TotalCastSeconds, ResolveCastCircleRadius(s));

            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(Hero?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                _scene?.HeroWeapon?.IgniteWeaponFlame(
                    flamePal,
                    SamuraiFlameBladeRules.ComputePreCastIgniteDuration(flamePal, _activeCast.TotalCastSeconds),
                    isPreCastCharge: true);
            }

            var castHud = ResolveHeroCastBarHud();
            castHud?.BeginCastDisplay(_activeCast, s.DisplayName, s.OwnerClassId);

            SfxBus.RaiseCastStart(s.SkillId, spec.CastAnimationSchool, HeroPos, _activeCast.TotalCastSeconds);

            var ha = _scene != null ? _scene.HeroAnimator : null;
            HeroCastAnimBridge.PlayChannelLoop(ha, s.SkillId, spec.CastAnimationSchool, ResolveControlledHeroIsFemale(ha), _activeCast.TotalCastSeconds);
        }

        private void ClearActiveCastState()
        {
            _activeCast = null;
            _activeCastSlot = null;
            _castOwnerUnit = null;
            _activeCastTarget = null;
            _activeCastAimPoint = Vector3.zero;
            _activeCastRange = 0f;
            _activeCastIsSupport = false;
            _activeCastIsFreeCast = false;
            _activeCastWasRecoveryCancel = false;
            _activeCastMoveHeldAtStart = false;
            _heroTookHitDuringCast = false;
            _bossStunHardCcInterrupt = false;
            if (_scene != null && Hero != null)
                _scene.HeroStatusMoveMultiplier = ApplyCastAndPassiveMoveMultiplier(MapStatusRules.MoveSpeedMultiplier(Hero.Statuses));
        }

        private void CancelActiveCastSilently()
        {
            if (_activeCast == null) return;
            if (_activeCast.IsActive)
                SkillCastRules.TryCancelCast(_activeCast, "aborted", out _);
            ResolveHeroCastBarHud()?.Hide();
            ResolveHeroVfxLayers()?.CancelCastChannelLoop();
            _scene?.HeroWeapon?.ExtinguishWeaponFlame(0.20f);
            if (_scene != null)
                HeroCastAnimBridge.CancelCast(_scene.HeroAnimator);
            ClearActiveCastState();
        }

        private void HandleCastInterrupted(string reason)
        {
            string sid = _activeCastSlot != null ? _activeCastSlot.SkillId : (_activeCast != null ? _activeCast.SkillId : "");
            string school = _activeCast != null && _activeCast.Spec != null ? _activeCast.Spec.CastAnimationSchool : "";
            SfxBus.RaiseCastInterrupt(sid, school, HeroPos, reason ?? "");
            ResolveHeroCastBarHud()?.InterruptCastDisplay(reason ?? "");
            ResolveHeroVfxLayers()?.CancelCastChannelLoop();
            _scene?.HeroWeapon?.ExtinguishWeaponFlame(0.20f);
            if (_scene != null)
                HeroCastAnimBridge.CancelCast(_scene.HeroAnimator);
            ClearActiveCastState();
        }

        private void TickActiveCast(float dt)
        {
            if (_activeCast == null || !_activeCast.IsActive) return;

            // 1. Troca de líder [TAB], morte do herói ou perda de cena -> aborto limpo sem gastar MP/CD
            if (Hero == null || !ReferenceEquals(_castOwnerUnit, Hero) || _heroDeathTimer > 0f || Hero.IsDowned || Hero.CurrentHp <= 0)
            {
                CancelActiveCastSilently();
                return;
            }

            // 2. Cancelamento explícito (ESC / Botão B no controle) — 100% reembolso de MP e CD
            var gp = UnityEngine.InputSystem.Gamepad.current;
            bool explicitCancel = GameInputBindings.WasPressed(GameInputAction.Cancel)
                || (gp != null && gp.buttonEast.wasPressedThisFrame);
            if (explicitCancel)
            {
                SkillCastRules.TryCancelCast(_activeCast, "cancel", out _);
                HandleCastInterrupted("cancel");
                return;
            }

            // 3. Esquiva-Cancelamento (LeftShift / RT — permitido mesmo fora de combate enquanto conjura!)
            bool padDodge = PadDodgePressed();
            bool dodgePressed = padDodge || GameInputBindings.WasPressed(GameInputAction.SprintDodge);
            if (dodgePressed && !IsHeroRooted && _dodge.CanStart && _heroDrive == null)
            {
                SkillCastRules.TryCancelCast(_activeCast, "dodge", out _);
                HandleCastInterrupted("dodge");
                _dodgeFromPad = padDodge;
                if (padDodge || GameInputBindings.GetKey(GameInputAction.SprintDodge) == GameInputBindings.GetKey(GameInputAction.Sprint))
                    _scene?.SuppressSprintUntilRelease();
                StartDodge();
                return;
            }

            // 4. Intenção de movimento (NUNCA usar Space, que é ataque primário; usar WASD/Setas/Analógico/Pulo com 0,14s de graça ao soltar!)
            Vector2 moveVec = UIInputBlocker.AreGameplayKeysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool hasMoveInput = moveVec.sqrMagnitude > 0.04f;
            if (!hasMoveInput) _activeCastMoveHeldAtStart = false;
            bool jumpPressed = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.WasJumpPressed();
            bool moved = jumpPressed || (hasMoveInput && (!_activeCastMoveHeldAtStart || _activeCast.ElapsedSeconds >= 0.14f));

            if (_activeCastTarget != null && IsAlive(_activeCastTarget))
            {
                _activeCastAimPoint = GroundAt(_activeCastTarget);
                _scene?.FaceHeroTowards(_activeCastAimPoint);
            }

            // 5. Hard-CC (respeita GrantsSilenceImmunity + Stun do Boss) e Pushback por golpe
            bool hardCc = _bossStunHardCcInterrupt || HasCastInterruptingHardCc(Hero);
            _bossStunHardCcInterrupt = false;
            bool tookHit = _heroTookHitDuringCast;
            _heroTookHitDuringCast = false;

            int prevPushbacks = _activeCast.PushbacksApplied;
            SkillCastRules.TryAdvanceCast(_activeCast, dt, moved, hardCc, tookHit, out CastStatePhase nextPhase);

            if (_activeCast.PushbacksApplied > prevPushbacks)
            {
                float pbSec = _activeCast.Spec != null ? _activeCast.Spec.PushbackPerHitSeconds : SkillCastRules.DefaultPushbackSeconds;
                ResolveHeroCastBarHud()?.NotifyPushback(pbSec, _activeCast.PushbacksApplied);
                HeroCastAnimBridge.ExtendFallbackChannelIfNeeded(_scene != null ? _scene.HeroAnimator : null, _activeCast.RemainingSeconds);
            }

            switch (nextPhase)
            {
                case CastStatePhase.Channeling:
                case CastStatePhase.Releasing:
                    ResolveHeroCastBarHud()?.UpdateCastDisplay(_activeCast);
                    ResolveHeroVfxLayers()?.UpdateCastChannelLoop(_activeCast.Progress01, dt);
                    break;

                case CastStatePhase.Interrupted:
                    HandleCastInterrupted(_activeCast.CancelReason);
                    break;

                case CastStatePhase.Completed:
                    CompleteAndDispatchActiveCast();
                    break;
            }
        }

        private void CompleteAndDispatchActiveCast()
        {
            var slot = _activeCastSlot;
            var cast = _activeCast;
            var target = _activeCastTarget;
            Vector3 aimPoint = _activeCastAimPoint;
            float range = _activeCastRange;
            bool isSupport = _activeCastIsSupport;
            bool isFreeCast = _activeCastIsFreeCast;
            bool wasRecoveryCancel = _activeCastWasRecoveryCancel;

            if (slot == null || cast == null || Hero == null)
            {
                CancelActiveCastSilently();
                return;
            }

            // Alvo perdido, sumido (Bolão de Luz do Boss) ou bloqueado por parede em magia direcionada: tenta realocar perto; senão cancela sem gastar MP/CD!
            bool requiresLivingTarget = !isSupport && !isFreeCast && !IsSelfOrGroundPhysicsSpell(slot.SkillId);
            Transform heroTfCast = _scene != null ? _scene.HeroTransform : null;
            if (requiresLivingTarget && target != null && IsAlive(target))
            {
                if (!IsTargetable(target))
                {
                    HandleCastInterrupted("target_untargetable");
                    ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                    return;
                }
                if (!HasClearAttackLineOfSightForTarget(HeroPos, target, heroTfCast))
                {
                    HandleCastInterrupted("wall_blocked");
                    ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                    return;
                }
            }
            if (requiresLivingTarget && (target == null || !IsAlive(target)))
            {
                float searchRange = Mathf.Max(range, SlotRangeMeters(slot)) + 2.0f;
                target = FindAutoTarget(HeroPos, searchRange, false);
                if (target != null)
                {
                    aimPoint = ClampPointToClearLine(HeroPos, GroundAt(target));
                }
                else if (!PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(slot.SkillId))
                {
                    HandleCastInterrupted("no_target");
                    ToastSkillBlocked("Alvo perdido — conjuração cancelada.");
                    return;
                }
            }
            if (!isSupport)
                aimPoint = ClampPointToClearLine(HeroPos, aimPoint);

            // Deduz MP, Cooldown e GCD ESTRITAMENTE aqui via Core SkillCastRules.TryCommitCastCompletionResources!
            int effMp = EffectiveSkillMpCost(slot);
            bool committedOk = SkillCastRules.TryCommitCastCompletionResources(
                Hero, cast, effMp, slot.CooldownTotalSeconds, triggerGlobalCooldown: true);
            if (!committedOk)
            {
                HandleCastInterrupted("insufficient_mp");
                _scene?.Toast($"MP insuficiente para concluir {slot.DisplayName}!");
                return;
            }

            string school = cast.Spec != null ? cast.Spec.CastAnimationSchool : "";
            SfxBus.RaiseCastRelease(slot.SkillId, school, HeroPos);
            ResolveHeroCastBarHud()?.CompleteCastDisplay();
            ResolveHeroVfxLayers()?.CompleteCastChannelLoop();
            var ha = _scene != null ? _scene.HeroAnimator : null;
            HeroCastAnimBridge.PlayRelease(ha, slot.SkillId, school, ResolveControlledHeroIsFemale(ha));

            // Limpa _activeCast ANTES do disparo (100% seguro contra reentrância!)
            ClearActiveCastState();

            _combatFlow.RegisterSkillCast(slot.SkillId, slot.CooldownTotalSeconds >= 60f, wasRecoveryCancel);
            if (!slot.IsBasicFreeSkill) Session?.NotifyWorldSkillCast(1);
            _basicCd = CombatFluidityRules.ComputePostSkillBasicCooldown(HeroBasicAttackInterval, _combatFlow.Flow01);

            if (PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(slot.SkillId))
            {
                TryExecutePhysicsDefyingSpell(slot, target, aimPoint);
                return;
            }

            if (isSupport)
            {
                ExecuteSupportSkill(slot, alreadyPaid: true);
                return;
            }

            if (isFreeCast)
            {
                ExecuteFreeCast(slot, wasRecoveryCancel, alreadyPaid: true, precomputedCenter: aimPoint);
                return;
            }

            Vector3 tp = target != null && IsAlive(target) ? EnemyPos(target) : aimPoint;
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(slot.SkillId, HeroPos, tp, null, Hero != null && Hero.IsSkillTranscended(slot.SkillId));
            if (slot.IsBasicFreeSkill || !TryStartTypedSkill(slot, target, range))
                StartHeroStrike(target, slot.IsBasicFreeSkill ? slot.PowerMultiplier : SkillPowerAgainst(slot, target), !slot.IsBasicFreeSkill, slot.Element, slot.SkillId, range);
        }

        // ===== Tick (chamado pelo Tick principal antes da entrada de combate) =====
        private void TickSkillRuntime(float dt)
        {
            _dodge.Tick(dt);
            _fluidBuffer.Tick(dt);
            _combatFlow.Tick(dt);
            TickHeroDrive(dt);
            TickProjectiles(dt);
            TickTelegraphs(dt);
            TickPhysicsDefyingSpells(dt);
            TickActiveCast(dt);
            TickMapStatuses(dt);

            var ha = _scene.HeroAnimator;
            bool committed = ha != null && ha.IsActionCommitted;
            bool canCancelBasicRecovery = ha != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                ha.IsTimedActionActive,
                !string.IsNullOrEmpty(ha.CurrentTimedActionTag) && ha.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                ha.TimedActionElapsed,
                ha.CurrentTimedAction.ImpactSeconds);

            if (!IsHeroCastingActive && (_scene == null || _scene.HeroInputLockSeconds <= 0f) && _queuedFreeCast != null && (!committed || canCancelBasicRecovery))
            {
                var q = _queuedFreeCast;
                if (Hero.IsOnGlobalCooldown)
                {
                    // Aguarda o fim do GCD de 1,0s antes de disparar a fila sem perder o comando
                }
                else
                {
                    _queuedFreeCast = null;
                    if (!HeroSkillBlockedByStatus(q) && Hero.GetEffectiveSkillCooldown(q.SkillId) <= 0.01f && Hero.CurrentMp >= EffectiveSkillMpCost(q))
                    {
                        if (committed && canCancelBasicRecovery) ha.CancelTimedAction(blendToIdle: false);
                        WorldEnemy queuedTarget = _hovered ?? _target;
                        if (queuedTarget != null && !IsTargetable(queuedTarget)) queuedTarget = null;
                        TryBeginOrExecuteSkillSlot(q, queuedTarget, isSupport: false, isFreeCast: true, cancelledRecovery: committed && canCancelBasicRecovery);
                        committed = true;
                    }
                }
            }

            HandleDodgeInput(committed);

            // Drena Input Buffer AAA com TTL (Relíquia [X] ou Skill [1-8] pressionada um instante antes do fim do CD/GCD!)
            if (!IsHeroCastingActive && (_scene == null || _scene.HeroInputLockSeconds <= 0f) && (!committed || canCancelBasicRecovery) && _heroDeathTimer <= 0f)
            {
                if (_fluidBuffer.HasBufferedRelic)
                {
                    float gCd = Hero != null ? Hero.GetEffectiveSkillCooldown(GenesisRootsSkill.SkillId) : 99f;
                    if (gCd <= 0.01f && _fluidBuffer.TryConsume(BufferedCombatActionKind.RelicGenesis, out _))
                    {
                        if (committed && canCancelBasicRecovery) ha.CancelTimedAction(blendToIdle: false);
                        TryCastGenesisRoots();
                    }
                }
                else if (_fluidBuffer.BufferedSkillSlot >= 0)
                {
                    int bSlot = _fluidBuffer.BufferedSkillSlot;
                    var slots = Session != null ? Session.GetActiveHeroSkillBarSlots(Hero) : null;
                    if (slots != null && bSlot < slots.Count)
                    {
                        var bs = slots[bSlot];
                        if (bs.HasSkill && bs.IsUnlocked && Hero.GetEffectiveSkillCooldown(bs.SkillId) <= 0.01f && Hero.CurrentMp >= EffectiveSkillMpCost(bs))
                        {
                            _fluidBuffer.TryConsume(BufferedCombatActionKind.SkillSlot, out _);
                            if (committed && canCancelBasicRecovery) ha.CancelTimedAction(blendToIdle: false);
                            TryUseSlot(bSlot);
                        }
                    }
                }
            }
        }

        // ===== Gestos de suporte: cura / buff / invocação (cai no MagicHeal se o perfil não tiver o clip) =====
        private HeroMotionState ResolveSupportGestureState(HeroAnimationController ha, ClassSkillBarSlotData s)
        {
            var g = SkillDeliveryRules.ClassifySupportGesture(s.IsHeal, s.Description, s.SkillId);
            HeroMotionState st = g == SupportGesture.Summon ? HeroMotionState.MagicSummoner
                : g == SupportGesture.Buff ? HeroMotionState.Blessing : HeroMotionState.MagicHeal;
            if (ha == null || ha.GetLoadedClip(st) == null) st = HeroMotionState.MagicHeal;
            return st;
        }

        // ===== Skills sem alvo (área em volta de si, mira no chão): respeitam Casting Time =====
        private bool TryFreeCastSlot(ClassSkillBarSlotData s)
        {
            if (s == null || s.IsBasicFreeSkill || PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(s.SkillId)) return false;
            var d = SkillDeliveryRules.ForSlot(s);
            if (d.Type != SkillDeliveryType.AreaAroundSelf && d.Type != SkillDeliveryType.GroundTarget) return false;
            var ha = _scene.HeroAnimator;
            bool canCancelBasic = ha != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                ha.IsTimedActionActive,
                !string.IsNullOrEmpty(ha.CurrentTimedActionTag) && ha.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                ha.TimedActionElapsed,
                ha.CurrentTimedAction.ImpactSeconds);
            if (ha != null && ha.IsActionCommitted && !canCancelBasic) { _queuedFreeCast = s; return true; }
            if (ha != null && canCancelBasic) ha.CancelTimedAction(blendToIdle: false);
            TryBeginOrExecuteSkillSlot(s, null, isSupport: false, isFreeCast: true, cancelledRecovery: canCancelBasic);
            return true;
        }

        private void ExecuteFreeCast(ClassSkillBarSlotData s, bool cancelledRecovery = false, bool alreadyPaid = false, Vector3? precomputedCenter = null)
        {
            if (_heroDeathTimer > 0f) return;
            var d = SkillDeliveryRules.ForSlot(s);
            Vector3 hp = HeroPos;
            Vector3 center = precomputedCenter.HasValue
                ? precomputedCenter.Value
                : new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            if (!precomputedCenter.HasValue && d.Type == SkillDeliveryType.GroundTarget)
                center = ResolveGroundAimPoint(d.RangeMeters);

            if (!alreadyPaid)
            {
                int effMp = EffectiveSkillMpCost(s);
                Hero.CurrentMp = Math.Max(0, Hero.CurrentMp - effMp);
                if (s.CooldownTotalSeconds > 0.01f) Hero.SetSkillCooldown(s.SkillId, s.CooldownTotalSeconds);
                Hero.TriggerGlobalCooldown();
                // Weaving fluido: permite emendar golpe básico logo após a skill em vez de travar por 2.20s!
                _basicCd = CombatFluidityRules.ComputePostSkillBasicCooldown(HeroBasicAttackInterval, _combatFlow.Flow01);
                _combatFlow.RegisterSkillCast(s.SkillId, s.CooldownTotalSeconds >= 60f, cancelledRecovery);
                if (!s.IsBasicFreeSkill) Session?.NotifyWorldSkillCast(1);
            }
            RegisterCast(s);
            _scene.ClearClickMove();
            if (d.Type == SkillDeliveryType.GroundTarget) _scene.FaceHeroTowards(center);

            float impact = PlaySkillGesture(s.SkillId, d.Type == SkillDeliveryType.GroundTarget ? center : (Vector3?)null, s.Element);
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(s.SkillId, hp, center, center.y, Hero != null && Hero.IsSkillTranscended(s.SkillId));
            SkillCastStart?.Invoke(s.SkillId, d.Type, hp, center);
            ShowRingTelegraph(s.SkillId, center, d.VisualRadiusMeters, impact);
            Vector3 castFwd = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            OnClonePathOffensiveCastStarted(s, d, hp, center, castFwd, impact);
            var slot = s;
            var c = center;
            _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyAreaSkillWaves(slot, d, c) });
        }

        // ===== Skills com alvo: chamado no lugar do StartHeroStrike quando o herói já está no alcance =====
        /// <summary>Retorna false para alvo único/blink (seguem o StartHeroStrike atual).</summary>
        private bool TryStartTypedSkill(ClassSkillBarSlotData s, WorldEnemy e, float range)
        {
            var d = SkillDeliveryRules.ForSlot(s);
            Vector3 hp = HeroPos;
            Vector3 tp = EnemyPos(e);
            if (e != null)
            {
                if (!IsTargetable(e))
                {
                    ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                    return true;
                }
                if (!HasClearAttackLineOfSightForTarget(hp, e, _scene != null ? _scene.HeroTransform : null))
                {
                    ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                    return true; // parede no caminho: impossível lançar skill direcionada através de paredes!
                }
            }
            RegisterCast(s);
            if (d.Type == SkillDeliveryType.Single || d.Type == SkillDeliveryType.BlinkStrike)
            {
                SkillCastStart?.Invoke(s.SkillId, d.Type, hp, tp);
                if (d.Type == SkillDeliveryType.BlinkStrike)
                    OnClonePathOffensiveCastStarted(s, d, hp, tp, (tp - hp).normalized, SkillImpactSeconds);
                if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(s.SkillId))
                {
                    // Meteoro de Luz e Escuridão: cai diretamente do céu sobre o 1 único inimigo marcado!
                    DualLightDarkMeteorVfx.Spawn(GroundAt(e));
                    _scene.Toast("✦ METEORO DE LUZ E ESCURIDÃO INVOCADO!");
                }
                // "3 cortes", "4 golpes"...: N golpes cuja soma = fórmula de um golpe (faixas "3 a 6" ficam no golpe atual)
                int hits = HeroHitCount(s); // faixa "3 a 9": pelo nível da skill
                if (d.Type == SkillDeliveryType.Single && hits > 1) { StartMultiHitSingle(s, e, hits, range); return true; }
                return false;
            }
            if (d.Type == SkillDeliveryType.AreaAroundSelf || d.Type == SkillDeliveryType.GroundTarget)
            {
                ExecuteFreeCastAlreadyPaid(s, d, e);
                return true;
            }

            Vector3 dir = tp - hp; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            dir.y = 0f; dir.Normalize();

            float impact = PlaySkillGesture(s.SkillId, tp, s.Element);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            if (!SamuraiFlameBladeRules.ShouldUseSamuraiFlame(Hero?.ArcanaClassId, s.SkillId))
                _scene.HeroWeapon?.TriggerWeaponSwingTrail(impact + 0.22f, spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1.0f), 1.35f);
            SkillCastStart?.Invoke(s.SkillId, d.Type, hp, tp);
            float groundY = _scene.CurrentHeroGroundY;
            var slot = s;
            var target = e;

            switch (d.Type)
            {
                case SkillDeliveryType.AreaAtTarget:
                {
                    // Cai onde foi mirado no início do gesto, recortado antes de qualquer parede
                    Vector3 center = ClampPointToClearLine(hp, GroundAt(e));
                    ShowRingTelegraph(s.SkillId, center, d.VisualRadiusMeters, impact);
                    OnClonePathOffensiveCastStarted(s, d, hp, center, dir, impact);
                    _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyAreaSkillWaves(slot, d, center) });
                    break;
                }
                case SkillDeliveryType.Cone:
                {
                    ShowConeTelegraph(s.SkillId, new Vector3(hp.x, groundY, hp.z), dir, d.RangeMeters, d.ConeCosHalfAngle, impact);
                    OnClonePathOffensiveCastStarted(s, d, hp, tp, dir, impact);
                    _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyConeSkill(slot, d, dir) });
                    break;
                }
                case SkillDeliveryType.LineBeam:
                {
                    Vector3 o = new Vector3(hp.x, groundY, hp.z);
                    Vector3 end = ClampPointToClearLine(o, o + dir * d.RangeMeters);
                    ShowLineTelegraph(s.SkillId, o, end, d.HalfWidthMeters, impact);
                    OnClonePathOffensiveCastStarted(s, d, hp, end, dir, impact);
                    if (SkillHitRules.IsChanneled(s.Description)) // "feixe contínuo": ticks reais, soma = fórmula
                        _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => StartChannelBeam(slot, d, dir) });
                    else
                        _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyLineSkill(slot, d, dir) });
                    break;
                }
                case SkillDeliveryType.Projectile:
                {
                    Vector3 o = new Vector3(hp.x, groundY, hp.z);
                    Vector3 end = ClampPointToClearLine(o, o + dir * (d.RangeMeters + WhiffExtraMeters));
                    ShowLineTelegraph(s.SkillId, o, end, 0.12f, impact);
                    int shots = HeroHitCount(s); // "4 disparos": rajada, soma = fórmula
                    if (shots > 1)
                    {
                        var ledger = NewLedger(s, shots);
                        for (int k = 0; k < shots; k++)
                        {
                            int kk = k;
                            _pendingHits.Add(new PendingHit { Timer = impact + k * MultiShotSpacingSeconds, Apply = () => SpawnSkillProjectile(slot, d, target, ledger, kk) });
                        }
                    }
                    else
                        _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => SpawnSkillProjectile(slot, d, target) });
                    break;
                }
                case SkillDeliveryType.Dash:
                {
                    float targetBody = EffectiveTargetBodyRadius(e);
                    float stop = Mathf.Max(1.1f, targetBody + 0.65f); // para fora do corpo real (ex.: Dragão 3C = 1,65 m -> 2,30 m)
                    float want = Mathf.Clamp(FlatDist(hp, tp) - stop, 0f, d.RangeMeters);
                    Vector3 end = ClampPointToClearLine(hp, hp + dir * want);
                    ShowLineTelegraph(s.SkillId, new Vector3(hp.x, groundY, hp.z), new Vector3(end.x, groundY, end.z), 0.35f, impact * 0.45f);
                    float startAt = impact * 0.1f, dur = Mathf.Max(0.08f, impact * 0.8f);
                    _scene.HeroInputLockSeconds = Mathf.Max(_scene.HeroInputLockSeconds, startAt + dur);
                    Vector3 dashTargetPt = tp;
                    Color dashC1 = spec != null ? spec.PrimaryColor : new Color(1f, 0.72f, 0.30f);
                    Color dashC2 = spec != null ? spec.SecondaryColor : new Color(0.89f, 0.96f, 1f);
                    float dashScale = Mathf.Clamp(spec != null ? spec.Scale : 1f, 0.7f, 1.45f);
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = startAt,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            Vector3 curPos = HeroPos;
                            // Dispara a coreografia multi-estágio (ou Modo Lendário se Ascendida!) já na arrancada da Investida!
                            bool dashAscended = Hero != null && Hero.IsSkillTranscended(slot.SkillId);
                            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(slot.SkillId, curPos, dashTargetPt, groundY, dashAscended);
                            SkillWorldVfx.CastFlash(curPos + Vector3.up * 0.95f, dashC1, dashScale * 0.68f);
                            SkillWorldVfx.GroundShockwave(new Vector3(curPos.x, groundY + 0.06f, curPos.z), 1.35f * dashScale, dashC1, dashC2, 0.30f);
                            VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, curPos + Vector3.up * 0.85f, dashC1, 14, 5.2f * dashScale, 0.14f);
                            _heroDrive = new HeroDrive { From = curPos, To = end, Look = EnemyPos(target), Duration = dur };
                        }
                    });
                    float reach = 2.4f + targetBody + WhiffExtraMeters;
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = impact,
                        Apply = () =>
                        {
                            if (!IsAlive(target) || _heroDeathTimer > 0f) return;
                            if (FlatDist(HeroPos, EnemyPos(target)) > reach) return; // parou num bloqueio longe do alvo
                            _suppressSkillFeedback = true;
                            float dashPow = slot.PowerMultiplier * (!slot.IsBasicFreeSkill && Hero != null ? SkillTreeSystem.GetEffectiveSkillPowerMultiplier(Hero, slot.SkillId) : 1f);
                            try { PerformHeroStrike(target, dashPow, true, slot.Element, false, slot.SkillId); }
                            finally { _suppressSkillFeedback = false; }
                            OnSkillImpactFeedback(slot.SkillId, SkillDeliveryType.Dash, EnemyPos(target), 0f);
                        }
                    });
                    break;
                }
            }
            return true;
        }

        private const float BossBodyExtra = SkillDeliveryRules.BossBodyRadiusMeters;

        /// <summary>Área em volta/mira no chão vinda da fila com alvo (MP/CD já cobrados pelo TickHeroEngage).</summary>
        private void ExecuteFreeCastAlreadyPaid(ClassSkillBarSlotData s, SkillDeliverySpec d, WorldEnemy e)
        {
            Vector3 hp = HeroPos;
            Vector3 center = d.Type == SkillDeliveryType.GroundTarget && e != null
                ? ClampPointToClearLine(hp, GroundAt(e))
                : new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            float impact = PlaySkillGesture(s.SkillId, center, s.Element);
            SkillCastStart?.Invoke(s.SkillId, d.Type, hp, center);
            ShowRingTelegraph(s.SkillId, center, d.VisualRadiusMeters, impact);
            Vector3 castFwd = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            OnClonePathOffensiveCastStarted(s, d, hp, center, castFwd, impact);
            var slot = s;
            _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyAreaSkillWaves(slot, d, center) });
        }

        /// <summary>Mesmo clip das skills no StartHeroStrike (spec → CastDefaultClip → power up). Retorna o impacto.</summary>
        private float PlaySkillGesture(string skillId, Vector3? face, ElementType element = ElementType.Physical)
        {
            SkillVfxLayers.NoteSkillElement(skillId, element); // antes do WindupStart (a carga na mão usa o elemento)
            SkillVfxLayers.NoteSkillArchetype(skillId, SkillVfxArchetypeCatalog.ResolveForSkill(skillId, element));
            var anim = _scene.HeroAnimator;
            if (anim == null) return 0f;
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            string clip = spec != null && IsUsableStrikeClip(spec.AnimationClip) ? spec.AnimationClip : anim.ActiveProfile?.CastDefaultClip;
            if (!IsUsableStrikeClip(clip)) clip = "Sword_and_Shield_Pack_sword and shield power up";
            var info = anim.PlayTimedAction(clip, HeroMotionState.MagicCast1, SkillImpactSeconds, skillId, face,
                HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
            float impact = info.Valid ? info.ImpactSeconds : 0f;
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(Hero?.ArcanaClassId, skillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(skillId);
                _scene.HeroWeapon?.TriggerVolumetricFlameSwing(flamePal, Mathf.Max(0.42f, impact + 0.30f));
                if (Application.isPlaying)
                {
                    Vector3 fwd = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
                    PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(
                        flamePal, HeroPos, face ?? (HeroPos + fwd * 3.2f), 2.7f);
                }
            }
            return impact;
        }

        // ===== Resolução de acerto =====
        private void CollectSkillCandidates()
        {
            _skillCands.Clear(); _skillPos.Clear(); _skillBody.Clear();
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || IsCharmedEnemy(e)) continue; // charmado luta do nosso lado: área não pega
                if (e.IsBoss && (!_bossEngaged || (e.Boss != null && e.Boss.Brain != null && e.Boss.Brain.IsVanishedInSpecial))) continue;
                _skillCands.Add(e);
                _skillPos.Add(GroundAt(e));
                _skillBody.Add(EffectiveTargetBodyRadius(e));
            }
        }

        private void ApplySkillHits(ClassSkillBarSlotData s)
        {
            if (_skillHits.Count == 0) return;
            var hit = new List<WorldEnemy>(_skillHits.Count);
            foreach (int i in _skillHits) hit.Add(_skillCands[i]);
            _suppressSkillFeedback = true;
            try
            {
                Vector3 hp = HeroPos;
                Transform heroTf = _scene != null ? _scene.HeroTransform : null;
                foreach (var e in hit)
                {
                    if (!IsAlive(e)) continue;
                    if (!HasClearAttackLineOfSightForTarget(hp, e, heroTf)) continue; // impossível acertar através de paredes!
                    if (_partLedger != null) ApplyLedgerPart(_partLedger, e, _partIndex); // onda/tick: só a parte k do total
                    else PerformHeroStrike(e, SkillPowerAgainst(s, e), true, s.Element, false, s.SkillId);
                }
            }
            finally { _suppressSkillFeedback = false; }
        }

        private void ApplyAreaSkill(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 center)
        {
            if (_heroDeathTimer > 0f) return;
            center = ClampPointToClearLine(HeroPos, center);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(center, d.RadiusMeters, _skillPos, _skillBody, SkillLineClear, _skillHits);
            ApplySkillHits(s);
            OnSkillImpactFeedback(s.SkillId, d.Type, center, d.VisualRadiusMeters);
        }

        private void ApplyConeSkill(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 dir)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveConeHits(o, dir, d.RangeMeters, d.ConeCosHalfAngle, _skillPos, _skillBody, SkillLineClear, _skillHits);
            ApplySkillHits(s);
            OnSkillImpactFeedback(s.SkillId, d.Type, o + dir * (d.RangeMeters * 0.5f), d.RangeMeters);
        }

        private void ApplyLineSkill(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 dir)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            // O feixe para na primeira parede 2D (célula 0/penhasco) ou colisor 3D: quem está atrás do bloqueio nunca é atingido
            Vector3 end = ClampPointToClearLine(o, o + dir * d.RangeMeters);
            float len = SkillDeliveryRules.FlatDistance(o, end);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveLineHits(o, dir, len, d.HalfWidthMeters, _skillPos, _skillBody, SkillLineClear, _skillHits);
            ApplySkillHits(s);
            ShowLineTelegraph(s.SkillId, o, end, d.HalfWidthMeters, 0.18f, true);
            OnSkillImpactFeedback(s.SkillId, d.Type, (o + end) * 0.5f, len * 0.5f);
        }

        // ===== Projétil: voo real, acerta o primeiro inimigo no caminho, para em parede 2D ou colisor 3D =====
        private void SpawnSkillProjectile(ClassSkillBarSlotData s, SkillDeliverySpec d, WorldEnemy e, CastLedger ledger = null, int part = -1)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 aim = e != null && IsAlive(e) ? EnemyPos(e) : hp + (_scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward);
            Vector3 dir = aim - hp; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            Vector3 end = ClampPointToClearLine(o, o + dir * (d.RangeMeters + WhiffExtraMeters));
            var p = new SkillProjectile
            {
                Slot = s, Spec = d, Pos = o, Dir = dir,
                Left = SkillDeliveryRules.FlatDistance(o, end),
                Lr = TakeLine(s.SkillId, false, false, 2),
                Ledger = ledger, Part = part,
                Vfx = SpawnProjectileVfx(s.SkillId, o + Vector3.up * 1.1f, dir)
            };
            if (p.Lr != null)
            {
                p.Lr.positionCount = 2; p.Lr.loop = false;
                p.Lr.SetPosition(0, o + Vector3.up * 1.1f);
                p.Lr.SetPosition(1, o + Vector3.up * 1.1f);
            }
            _projectiles.Add(p);
            ProjectileSpawn?.Invoke(s.SkillId, o + Vector3.up * 1.2f, dir, SkillDeliveryRules.ProjectileSpeedMetersPerSecond);
        }

        private void TickProjectiles(float dt)
        {
            Transform heroTf = _scene != null ? _scene.HeroTransform : null;
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                float step = Mathf.Min(p.Left, SkillDeliveryRules.ProjectileSpeedMetersPerSecond * dt);
                Vector3 next = p.Pos + p.Dir * step;
                bool blockedByGrid = !GridLineClear(p.Pos, next);
                Vector3 wallHit = p.Pos;
                if (blockedByGrid
                    || CombatLineOfSightAndDetour.SegmentHitsWorldObstacle(p.Pos + Vector3.up * 0.95f, next + Vector3.up * 0.95f, out wallHit, heroTf, null, 0.04f))
                {
                    EndProjectile(i, p, blockedByGrid ? p.Pos : wallHit, false);
                    continue;
                }
                CollectSkillCandidates();
                int hit = SkillDeliveryRules.FirstHitAlongSegment(p.Pos, next, p.Spec.HalfWidthMeters, _skillPos, _skillBody);
                if (hit >= 0)
                {
                    var e = _skillCands[hit];
                    Vector3 at = _skillPos[hit];
                    EndProjectile(i, p, at, true);
                    if (p.Spec.RadiusMeters > 0f) ApplyProjectileArea(p, at);
                    else ResolveProjectileHitSingle(p, e, hit, at); // ricochete / parte da rajada
                    continue;
                }
                p.Pos = next;
                p.Left -= step;
                if (p.Lr != null)
                {
                    float trail = 0.9f * Mathf.Max(0.5f, SpecScale(p.Slot.SkillId));
                    Vector3 up = Vector3.up * 1.1f;
                    p.Lr.SetPosition(0, p.Pos + up - p.Dir * trail);
                    p.Lr.SetPosition(1, p.Pos + up);
                }
                SkillWorldVfx.MoveProjectile(p.Vfx, p.Pos + Vector3.up * 1.1f, p.Dir);
                if (p.Left <= 0.001f)
                {
                    EndProjectile(i, p, p.Pos, false);
                    if (p.Spec.RadiusMeters > 0f) ApplyProjectileArea(p, p.Pos); // explode no fim do voo
                }
            }
        }

        private void EndProjectile(int index, SkillProjectile p, Vector3 at, bool hitEnemy)
        {
            _projectiles.RemoveAt(index);
            ReturnLine(p.Lr);
            SkillWorldVfx.EndProjectile(p.Vfx);
            p.Vfx = null;
            ProjectileHit?.Invoke(p.Slot.SkillId, at, hitEnemy);
        }

        private void ApplyProjectileArea(SkillProjectile p, Vector3 at)
        {
            if (p.Ledger != null) WithPart(p.Ledger, p.Part, () => ApplyAreaSkill(p.Slot, p.Spec, at));
            else ApplyAreaSkill(p.Slot, p.Spec, at);
        }

        // ===== Feedback do spec no impacto: CameraPunch (shake), Scale e cores (anel de impacto) =====
        /// <summary>Chamado pelo PerformHeroStrike nas skills de alvo único e pelas resoluções de área/cone/linha.</summary>
        private void OnSkillImpactFeedback(string skillId, SkillDeliveryType type, Vector3 pos, float radius)
        {
            if (_suppressSkillFeedback || string.IsNullOrEmpty(skillId)) return;
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            float intensity = IsNonFinalPart ? 0.6f : 1f; // ondas/ticks intermediários: efeito menor e sem tremer a câmera
            if (intensity >= 1f && spec != null && spec.CameraPunch > 0f)
            {
                // tremor no peso do elemento (terra pesa mais, vento menos) + hit-stop leve no golpe final
                float shake = spec.CameraPunch * SkillVfxElementStyle.For(SkillVfxLayers.ElementOf(skillId)).ShakeScale;
                HD2DCameraRig.TriggerGlobalMicroShake(shake);
                HD2DCameraRig.TriggerGlobalHitStop(0.035f);
            }
            float flashR = radius > 0f ? radius : 0.6f * Mathf.Max(0.5f, spec != null ? spec.Scale : 1f);
            var lr = TakeLine(skillId, true, true);
            if (lr != null)
            {
                PlaceRing(lr, pos, flashR);
                _telegraphs.Add(new Telegraph { Lr = lr, Left = 0.18f });
            }
            PlaySkillImpactVfx(skillId, type, pos, radius, intensity);
            SkillImpact?.Invoke(skillId, type, pos, radius);
        }

        private void OnSingleTargetSkillLanded(string skillId, Vector3 pos)
            => OnSkillImpactFeedback(skillId, SkillDeliveryType.Single, pos, 0f);

        private static float SpecScale(string skillId)
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            return spec != null ? spec.Scale : 1f;
        }

        // ===== Telegraph no chão (linhas, sem textura nova) =====
        private LineRenderer TakeLine(string skillId, bool loop, bool secondaryColor = false, int points = 40)
        {
            if (!Application.isPlaying) return null;
            LineRenderer lr = null;
            while (_linePool.Count > 0 && lr == null) lr = _linePool.Pop();
            if (lr == null) lr = MakeRing("SkillTelegraph", Color.white);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            Color c = spec != null ? (secondaryColor ? spec.SecondaryColor : spec.PrimaryColor) : new Color(0.35f, 0.92f, 1f);
            c.a = 0.9f;
            lr.startColor = lr.endColor = c;
            lr.widthMultiplier = 0.07f * Mathf.Clamp(spec != null ? spec.Scale : 1f, 0.6f, 1.6f);
            lr.loop = loop;
            // contagem exata de pontos do uso; todos colapsados num ponto (degenerado = invisivel) para nao
            // reaproveitar geometria velha do uso anterior (fios ciano atravessando a tela). Quem usa preenche tudo.
            lr.positionCount = Mathf.Max(2, points);
            CollapseLine(lr);
            // o pool mistura anel (deitado na normal, TransformZ) e cone/linha (View): volta ao padrão a cada uso
            lr.alignment = LineAlignment.View;
            lr.transform.rotation = Quaternion.identity;
            lr.gameObject.SetActive(true);
            return lr;
        }

        private void ReturnLine(LineRenderer lr)
        {
            if (lr == null) return;
            lr.positionCount = 0; // sem pontos guardados: nada de geometria velha ao reutilizar
            lr.gameObject.SetActive(false);
            _linePool.Push(lr);
        }

        private void CollapseLine(LineRenderer lr)
        {
            Vector3 at = _scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.position : lr.transform.position;
            for (int i = 0, n = lr.positionCount; i < n; i++) lr.SetPosition(i, at);
        }

        private void ShowRingTelegraph(string skillId, Vector3 center, float radius, float seconds)
        {
            var lr = TakeLine(skillId, true);
            if (lr == null) return;
            PlaceRing(lr, center, radius);
            _telegraphs.Add(new Telegraph { Lr = lr, Left = Mathf.Max(0.12f, seconds) });
            PlayGroundTelegraphVfx(skillId, center, radius, seconds); // decal com textura por baixo do contorno
        }

        private void ShowConeTelegraph(string skillId, Vector3 origin, Vector3 dir, float length, float cosHalf, float seconds)
        {
            var lr = TakeLine(skillId, true);
            if (lr == null) return;
            VfxGroundAlign.LayLineFlat(lr, Vector3.up); // contorno deitado no chão, não virado para a câmera
            float half = Mathf.Acos(Mathf.Clamp(cosHalf, -1f, 1f));
            float baseYaw = Mathf.Atan2(dir.x, dir.z);
            int arcPts = lr.positionCount - 1;
            lr.SetPosition(0, origin + Vector3.up * 0.08f);
            for (int i = 0; i < arcPts; i++)
            {
                float a = baseYaw - half + (2f * half) * i / Mathf.Max(1, arcPts - 1);
                lr.SetPosition(i + 1, origin + new Vector3(Mathf.Sin(a) * length, 0.08f, Mathf.Cos(a) * length));
            }
            _telegraphs.Add(new Telegraph { Lr = lr, Left = Mathf.Max(0.12f, seconds) });
        }

        private void ShowLineTelegraph(string skillId, Vector3 from, Vector3 to, float halfWidth, float seconds, bool secondary = false)
        {
            var lr = TakeLine(skillId, true, secondary, 4);
            if (lr == null) return;
            Vector3 d = to - from; d.y = 0f;
            Vector3 side = d.sqrMagnitude > 0.0001f ? new Vector3(-d.z, 0f, d.x).normalized * halfWidth : Vector3.right * halfWidth;
            Vector3 up = Vector3.up * 0.08f;
            VfxGroundAlign.LayLineFlat(lr, Vector3.up);
            lr.positionCount = 4;
            lr.SetPosition(0, from + side + up);
            lr.SetPosition(1, new Vector3(to.x, from.y, to.z) + side + up);
            lr.SetPosition(2, new Vector3(to.x, from.y, to.z) - side + up);
            lr.SetPosition(3, from - side + up);
            _telegraphs.Add(new Telegraph { Lr = lr, Left = Mathf.Max(0.12f, seconds) });
        }

        private void TickTelegraphs(float dt)
        {
            for (int i = _telegraphs.Count - 1; i >= 0; i--)
            {
                var t = _telegraphs[i];
                t.Left -= dt;
                if (t.Left > 0f) continue;
                _telegraphs.RemoveAt(i);
                ReturnLine(t.Lr);
            }
        }

        // ===== Movimento guiado do herói (investida / esquiva), passo a passo validado no grid =====
        private void TickHeroDrive(float dt)
        {
            var dr = _heroDrive;
            if (dr == null) return;
            if (_heroDeathTimer > 0f) { _heroDrive = null; return; }
            dr.Elapsed += dt;
            float k = Mathf.Clamp01(dr.Elapsed / Mathf.Max(0.01f, dr.Duration));
            float eased = 1f - (1f - k) * (1f - k); // sai rápido e freia no fim
            Vector3 p = Vector3.Lerp(dr.From, dr.To, eased);
            Vector3 cur = HeroPos;
            if (!GridCanMove(cur.x, cur.z, p.x, p.z) || !_scene.TryBlinkHeroTo(p, dr.Look)) { _heroDrive = null; return; }
            if (k >= 1f) _heroDrive = null;
        }

        // ===== Esquiva (Alt/RT, mesmo fora de combate): rolamento fluido com Dodge-Cancel, direção WASD-first e Esquiva Perfeita =====
        private void HandleDodgeInput(bool committed)
        {
            // Voo espacial 3D / combate orbital: a esquiva a pé não existe; Shift fica livre para a nave.
            var spaceSession = KharDunSceneRuntimeController.SharedPhase1Session ?? Session;
            if (spaceSession != null && (spaceSession.CurrentMode == PlanetDiscover.Backend.GameModeState.SpaceFlight3D
                                         || spaceSession.CurrentMode == PlanetDiscover.Backend.GameModeState.OrbitalCombat))
            {
                _dodgeBuffered = false;
                return;
            }
            if (_heroDeathTimer > 0f) { _dodgeBuffered = false; _fluidBuffer.Clear(); return; }
            if (IsHeroRooted) { _dodgeBuffered = false; return; } // Enraizado pelas Raízes Sísmicas: sem esquiva
            bool padPressed = PadDodgePressed(); // RT: mesmo botão de correr do controle (glifo SprintOrDodge = Shift / RT)
            bool pressed = padPressed || GameInputBindings.WasPressed(GameInputAction.SprintDodge);
            if (pressed)
            {
                if (_dodge.CanStart)
                {
                    _dodgeBuffered = true;
                    _dodgeFromPad = padPressed;
                    _fluidBuffer.Queue(BufferedCombatActionKind.Dodge, -1, padPressed);
                }
                else
                {
                    _dodgeBuffered = false;
                    _fluidBuffer.TryConsume(BufferedCombatActionKind.Dodge, out _);
                }
                if (padPressed || GameInputBindings.GetKey(GameInputAction.SprintDodge) == GameInputBindings.GetKey(GameInputAction.Sprint))
                    _scene.SuppressSprintUntilRelease(); // evita que esquiva no mesmo botão da corrida vire corrida ao segurar
            }

            bool hasDodgeReq = _dodgeBuffered || _fluidBuffer.HasBufferedDodge;
            if (!hasDodgeReq || _heroDrive != null) return;

            var ha = _scene.HeroAnimator;
            bool isCurrentlyDodge = ha != null && string.Equals(ha.CurrentTimedActionTag, "dodge", StringComparison.Ordinal);
            bool canCancel = !committed || IsHeroCastingActive || (ha != null && CombatFluidityRules.CanDodgeCancelTimedAction(
                ha.IsTimedActionActive, ha.TimedActionElapsed, ha.CurrentTimedAction.ImpactSeconds, isCurrentlyDodge));
            if (!canCancel) return;

            if (!_dodge.CanStart)
            {
                _dodgeBuffered = false;
                _fluidBuffer.TryConsume(BufferedCombatActionKind.Dodge, out _);
                return;
            }

            if (IsHeroCastingActive)
            {
                SkillCastRules.TryCancelCast(_activeCast, "dodge", out _);
                HandleCastInterrupted("dodge");
            }
            else if (committed && ha != null)
            {
                // Cancela somente o golpe básico pendente do windup atual (preserva hit-stops, skills já pagas e golpes de aliados!)
                if (ha.TimedActionElapsed < ha.CurrentTimedAction.ImpactSeconds)
                    CancelPendingBasicWindupHits(
                        ha.CurrentTimedActionTag,
                        Mathf.Max(0f, ha.CurrentTimedAction.ImpactSeconds - ha.TimedActionElapsed));
                ha.CancelTimedAction(blendToIdle: false);
            }

            _dodgeBuffered = false;
            if (_fluidBuffer.TryConsume(BufferedCombatActionKind.Dodge, out var cmd))
                _dodgeFromPad = cmd.FromGamepad;
            StartDodge();
        }

        private struct StartHeroStrikeClosureFields
        {
            public FieldInfo Tag;
            public FieldInfo IsSkill;
        }

        private static readonly Dictionary<Type, StartHeroStrikeClosureFields> StartHeroStrikeClosureCache
            = new Dictionary<Type, StartHeroStrikeClosureFields>();

        private void CancelPendingBasicWindupHits(string actionTag, float remainingWindupSeconds)
        {
            if (string.IsNullOrEmpty(actionTag) || !actionTag.StartsWith("basic_", StringComparison.Ordinal))
                return;
            float maxTimer = Mathf.Max(0.15f, remainingWindupSeconds + 0.15f);
            for (int i = _pendingHits.Count - 1; i >= 0; i--)
            {
                var hit = _pendingHits[i];
                if (hit == null || hit.Apply == null || hit.Timer > maxTimer) continue;
                if (IsUnlandedStartHeroStrikeHitForTag(hit.Apply, actionTag))
                    _pendingHits.RemoveAt(i);
            }
        }

        private static bool IsUnlandedStartHeroStrikeHitForTag(Action apply, string actionTag)
        {
            var method = apply.Method;
            if (method == null || method.Name == null || !method.Name.StartsWith("<StartHeroStrike>", StringComparison.Ordinal))
                return false;
            object target = apply.Target;
            if (target == null) return false;
            var type = target.GetType();
            if (!StartHeroStrikeClosureCache.TryGetValue(type, out var fields))
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                fields = new StartHeroStrikeClosureFields
                {
                    Tag = type.GetField("tag", flags),
                    IsSkill = type.GetField("isSkill", flags)
                };
                StartHeroStrikeClosureCache[type] = fields;
            }
            if (fields.Tag == null || fields.Tag.FieldType != typeof(string)) return false;
            try
            {
                if (fields.IsSkill != null && fields.IsSkill.FieldType == typeof(bool) && (bool)fields.IsSkill.GetValue(target))
                    return false;
                return string.Equals(fields.Tag.GetValue(target) as string, actionTag, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private void StartDodge()
        {
            Vector3 hp = HeroPos;
            Vector3 dir = Vector3.zero;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (_dodgeFromPad)
            {
                if (!TryPadDodgeDirection(out dir)) dir = Vector3.zero;
            }
            else
            {
                // Prioridade AAA: se o jogador está segurando WASD/Setas, esquiva na direção do movimento relativa à câmera!
                Vector2 move = DesktopInputRouter.GetMoveVector();
                if (move.sqrMagnitude > 0.04f)
                {
                    var cam = Camera.main;
                    Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
                    Vector3 r = cam != null ? cam.transform.right : Vector3.right;
                    f.y = 0f; r.y = 0f;
                    if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
                    if (r.sqrMagnitude < 0.0001f) r = Vector3.right;
                    dir = f.normalized * move.y + r.normalized * move.x;
                }
                else if (mouse != null && TryGetGroundPoint(mouse.position.ReadValue(), out Vector3 g))
                {
                    dir = g - hp; dir.y = 0f;
                }
            }
            _dodgeFromPad = false;
            if (dir.sqrMagnitude < 0.04f) dir = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            dir.y = 0f; dir.Normalize();
            if (!_dodge.TryStart()) return;
            _perfectDodgeTriggeredThisRoll = false;
            // Grid + props (a mesma regra do TryBlinkHeroTo que move o herói): antes só valia o grid e um prop à frente travava o passo
            // inteiro, e uma direção bloqueada (mouse atrás de uma parede) virava esquiva parada. Agora tenta outras direções.
            float standY = hp.y;
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(hp, dir, DodgeRollState.DistanceMeters, SkillDeliveryRules.GridProbeStepMeters,
                (fx, fz, tx, tz) => GridCanMove(fx, fz, tx, tz)
                    && _scene.CanHeroStandAt(new Vector3(tx, standY, tz))
                    && CharacterCollisionSweep.CanTraverseForDodge(
                        fx, fz, tx, tz, standY, null,
                        CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                        CharacterCollisionSweep.DefaultMaxStepUpMeters,
                        _scene.HeroTransform, _scene.PartnerTransform),
                out Vector3 usedDir);
            if (usedDir.sqrMagnitude > 0.01f) dir = usedDir;
            _scene.ClearClickMove();
            PlayDodgeGesture(end);
            _scene.HeroInputLockSeconds = Mathf.Max(_scene.HeroInputLockSeconds, DodgeRollState.MoveSeconds * 0.85f);
            CombatCameraFeel.TriggerFovPunch(1.8f, 0.22f);
            if (SkillDeliveryRules.FlatDistance(hp, end) > 0.05f)
                _heroDrive = new HeroDrive { From = hp, To = end, Look = end + dir, Duration = DodgeRollState.MoveSeconds };
            HeroDodge?.Invoke(hp, end);
        }

        /// <summary>
        /// Gesto da esquiva com tempo medido: o salto lateral da "Esquiva Especial" (1,63 s; impacto = fim do impulso)
        /// é tocado de forma que o impulso termine junto do deslocamento (0,30 s) e a recuperação feche em ≤ 0,55 s.
        /// A esquiva 1 do perfil (mergulho no chão de 4,6 s) tocada a 4,8x ficava atropelada — só como fallback.
        /// </summary>
        private const string DodgeTimedClip = "ESQUIVA ESPECIAL - HABILIDADE UNICA DE ARQUEIRO QUE PRECISA SER APRENDIDA";
        private void PlayDodgeGesture(Vector3 lookEnd)
        {
            var ha = _scene.HeroAnimator;
            if (ha == null) return;
            string profileDodge = ha.ActiveProfile?.DodgeClip;
            bool hasAuthoredDodge = !string.IsNullOrWhiteSpace(profileDodge)
                && profileDodge.StartsWith("Dodge_Authored_", StringComparison.OrdinalIgnoreCase);
            string chosenClip = hasAuthoredDodge ? profileDodge : DodgeTimedClip;
            float maxTotal = hasAuthoredDodge ? 0.72f : 0.55f;
            var info = ha.PlayTimedAction(chosenClip, HeroMotionState.ArcherSpecialDodge, DodgeRollState.MoveSeconds, "dodge",
                null, 0.05f, 0.8f, 2.4f, maxTotal);
            if (!info.Valid) ha.TriggerDodge();
        }

        /// <summary>Morte do herói: nada de skill/esquiva guardada vazando para depois do respawn (cobrava MP e
        /// soltava a área no ponto seguro), sem investida/esquiva em andamento e sem projétil voando.</summary>
        private void ResetSkillRuntimeOnHeroDeath()
        {
            CancelActiveCastSilently();
            CleanupAllPhysicsDefyingSpells(restoreGround: true);
            _heroDrive = null;
            _queuedFreeCast = null;
            _dodgeBuffered = false;
            _perfectDodgeTriggeredThisRoll = false;
            _fluidBuffer.Clear();
            _combatFlow.Reset();
            _dodge.Reset();
            for (int i = _projectiles.Count - 1; i >= 0; i--) { ReturnLine(_projectiles[i].Lr); SkillWorldVfx.EndProjectile(_projectiles[i].Vfx); }
            _projectiles.Clear();
            ResetSkillEffectsOnHeroDeath();
        }

        /// <summary>i-frames: chamado no início do ApplyDamageToParty. true = Esquiva Perfeita com micro-dilatação, -2s CD e +10 MP (máx. 1× por rolamento)!</summary>
        private bool TryEvadeWithIFrames(bool isPartner)
        {
            if (isPartner || !_dodge.IsInvulnerable) return false;
            if (_perfectDodgeTriggeredThisRoll) return true;
            _perfectDodgeTriggeredThisRoll = true;
            var res = _combatFlow.RegisterPerfectDodge();
            var hero = Hero;
            if (hero != null)
            {
                hero.CurrentMp = Math.Min(hero.MaxMp, hero.CurrentMp + res.MpRestored);
                if (hero.SkillCooldowns != null)
                {
                    for (int i = hero.SkillCooldowns.Count - 1; i >= 0; i--)
                    {
                        hero.SkillCooldowns[i].RemainingSeconds -= res.SkillCooldownRefundSeconds;
                        if (hero.SkillCooldowns[i].RemainingSeconds <= 0f) hero.SkillCooldowns.RemoveAt(i);
                    }
                }
            }
            var t = _scene.HeroTransform;
            if (t != null)
            {
                FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * 1.75f, 0, DamagePopupKind.Status, true, false, "✦ ESQUIVA PERFEITA!");
                PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerPerfectDodgeTemporalPulse(t.position);
            }
            return true;
        }
    }
}
