using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

using PlanetDiscover.Presentation.Input;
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
        private ClassSkillBarSlotData _queuedFreeCast;
        private bool _suppressSkillFeedback;

        private readonly List<WorldEnemy> _skillCands = new List<WorldEnemy>();
        private readonly List<Vector3> _skillPos = new List<Vector3>();
        private readonly List<float> _skillBody = new List<float>();
        private readonly List<int> _skillHits = new List<int>();

        /// <summary>i-frames da esquiva ativos: o herói não recebe dano.</summary>
        public bool IsHeroInvulnerable => _dodge.IsInvulnerable;
        public CombatFlowTracker CombatFlow => _combatFlow;
        public CombatInputBuffer FluidInputBuffer => _fluidBuffer;

        private bool IsSupportSlot(ClassSkillBarSlotData s)
            => s.IsHeal || (s.IsSelfOrPartyBuff && !SkillDeliveryRules.IsOffensiveDespiteBuffFlag(s.IsHeal, s.IsSelfOrPartyBuff, s.Description));

        private bool GridLineClear(Vector3 a, Vector3 b)
        {
            var nav = Nav;
            return nav == null || nav.CanMoveWorld(a.x, a.z, b.x, b.z);
        }

        private bool GridCanMove(float fx, float fz, float tx, float tz)
        {
            var nav = Nav;
            return nav == null || nav.CanMoveWorld(fx, fz, tx, tz);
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
            TickMapStatuses(dt);

            var ha = _scene.HeroAnimator;
            bool committed = ha != null && ha.IsActionCommitted;
            bool canCancelBasicRecovery = ha != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                ha.IsTimedActionActive,
                !string.IsNullOrEmpty(ha.CurrentTimedActionTag) && ha.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                ha.TimedActionElapsed,
                ha.CurrentTimedAction.ImpactSeconds);

            if (_queuedFreeCast != null && (!committed || canCancelBasicRecovery))
            {
                var q = _queuedFreeCast;
                if (Hero.IsOnGlobalCooldown)
                {
                    // Aguarda o fim do GCD de 1,0s antes de disparar a fila sem perder o comando
                }
                else
                {
                    _queuedFreeCast = null;
                    if (Hero.GetEffectiveSkillCooldown(q.SkillId) <= 0.01f && Hero.CurrentMp >= q.MpCost)
                    {
                        if (committed && canCancelBasicRecovery) ha.CancelTimedAction(blendToIdle: false);
                        ExecuteFreeCast(q);
                        committed = true;
                    }
                }
            }

            HandleDodgeInput(committed);

            // Drena Input Buffer AAA com TTL (Relíquia [X] ou Skill [1-8] pressionada um instante antes do fim do CD/GCD!)
            if ((!committed || canCancelBasicRecovery) && _heroDeathTimer <= 0f)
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
                        if (bs.HasSkill && bs.IsUnlocked && Hero.GetEffectiveSkillCooldown(bs.SkillId) <= 0.01f && Hero.CurrentMp >= bs.MpCost)
                        {
                            _fluidBuffer.TryConsume(BufferedCombatActionKind.SkillSlot, out _);
                            if (committed && canCancelBasicRecovery) ha.CancelTimedAction(blendToIdle: false);
                            TryUseSlot(bSlot);
                        }
                    }
                }
            }

            PublishCombatFlowToHud();
        }

        private void PublishCombatFlowToHud()
        {
            if (!Application.isPlaying) return;
            string bufLabel = null;
            if (_fluidBuffer.HasBufferedDodge) bufLabel = "FILA: ESQUIVA [SHIFT]";
            else if (_fluidBuffer.HasBufferedRelic) bufLabel = "FILA: RAÍZES DA GÊNESE";
            else if (_fluidBuffer.BufferedSkillSlot >= 0) bufLabel = $"FILA: SKILL [{_fluidBuffer.BufferedSkillSlot + 1}]";

            bool inFight = (_target != null && IsAlive(_target)) || _combatFlow.ComboChain > 0 || _combatFlow.Flow01 > 0.02f || _dodge.CooldownLeft > 0.05f || bufLabel != null;
            PlanetDiscover.Presentation.UI.SkillStageAndCombatFlowHud.PublishCombatFlow(
                new PlanetDiscover.Presentation.UI.CombatFlowHudSnapshot
                {
                    Visible = inFight,
                    Flow01 = _combatFlow.Flow01,
                    RankLabel = _combatFlow.CurrentRankLabel,
                    ComboChain = _combatFlow.ComboChain,
                    PerfectDodgeCounterActive = _combatFlow.IsPerfectDodgeCounterActive,
                    DodgeCooldownRemaining = _dodge.CooldownLeft,
                    DodgeCooldownTotal = DodgeRollState.CooldownSeconds,
                    DodgeInvulnerable = _dodge.IsInvulnerable,
                    BufferedActionLabel = bufLabel
                },
                Session != null && Session.ActiveLanguage == PlanetDiscover.Core.GameLanguage.EN);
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

        // ===== Skills sem alvo (área em volta de si, mira no chão): saem na hora =====
        private bool TryFreeCastSlot(ClassSkillBarSlotData s)
        {
            if (s.IsBasicFreeSkill) return false;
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
            ExecuteFreeCast(s, canCancelBasic);
            return true;
        }

        private void ExecuteFreeCast(ClassSkillBarSlotData s, bool cancelledRecovery = false)
        {
            if (_heroDeathTimer > 0f) return;
            var d = SkillDeliveryRules.ForSlot(s);
            Vector3 hp = HeroPos;
            Vector3 center = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            if (d.Type == SkillDeliveryType.GroundTarget)
            {
                Vector3 aim;
                var mouse = UnityEngine.InputSystem.Mouse.current;
                Vector3 g = default;
                bool cursorOk = mouse != null && TryGetGroundPoint(mouse.position.ReadValue(), out g);
                bool hasTarget = _target != null && IsTargetable(_target);
                switch (SkillDeliveryRules.ResolveGroundTargetAimSource(hasTarget, cursorOk))
                {
                    case GroundTargetAimSource.SelectedTarget: aim = GroundAt(_target); break;
                    case GroundTargetAimSource.CursorGround: aim = g; break;
                    default: aim = hp + (_scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward) * d.RangeMeters; break;
                }
                Vector3 dir = aim - hp; dir.y = 0f;
                float want = Mathf.Min(d.RangeMeters, dir.magnitude);
                // Centro só em chão andável alcançável em linha reta pelo grid (não atravessa célula 0 nem penhasco)
                center = SkillDeliveryRules.ResolveLineEnd(new Vector3(hp.x, aim.y, hp.z), dir, want, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
                center.y = aim.y;
            }

            Hero.CurrentMp -= s.MpCost;
            if (s.CooldownTotalSeconds > 0.01f) Hero.SetSkillCooldown(s.SkillId, s.CooldownTotalSeconds);
            Hero.TriggerGlobalCooldown();
            // Weaving fluido: permite emendar golpe básico logo após a skill em vez de travar por 2.20s!
            _basicCd = CombatFluidityRules.ComputePostSkillBasicCooldown(HeroBasicAttackInterval, _combatFlow.Flow01);
            _combatFlow.RegisterSkillCast(s.SkillId, s.CooldownTotalSeconds >= 60f, cancelledRecovery);
            RegisterCast(s);
            _scene.ClearClickMove();
            if (d.Type == SkillDeliveryType.GroundTarget) _scene.FaceHeroTowards(center);

            float impact = PlaySkillGesture(s.SkillId, d.Type == SkillDeliveryType.GroundTarget ? center : (Vector3?)null, s.Element);
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(s.SkillId, hp, center, center.y);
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
            _scene.HeroWeapon?.TriggerWeaponSwingTrail(impact + 0.22f, spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1.0f), 1.35f);
            SkillCastStart?.Invoke(s.SkillId, d.Type, hp, tp);
            float groundY = _scene.CurrentHeroGroundY;
            var slot = s;
            var target = e;

            switch (d.Type)
            {
                case SkillDeliveryType.AreaAtTarget:
                {
                    // Cai onde foi mirado no início do gesto: dá para sair da área (Diablo)
                    Vector3 center = GroundAt(e);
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
                    Vector3 end = SkillDeliveryRules.ResolveLineEnd(o, dir, d.RangeMeters, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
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
                    Vector3 end = SkillDeliveryRules.ResolveLineEnd(o, dir, d.RangeMeters + WhiffExtraMeters, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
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
                    float stop = 1.1f + (e.IsBoss ? 1.2f : 0f); // mesma distância de contato do Passo Dimensional
                    float want = Mathf.Clamp(FlatDist(hp, tp) - stop, 0f, d.RangeMeters);
                    Vector3 end = SkillDeliveryRules.ResolveLineEnd(hp, dir, want, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
                    ShowLineTelegraph(s.SkillId, new Vector3(hp.x, groundY, hp.z), new Vector3(end.x, groundY, end.z), 0.35f, impact * 0.45f);
                    float startAt = impact * 0.1f, dur = Mathf.Max(0.08f, impact * 0.8f);
                    _scene.HeroInputLockSeconds = Mathf.Max(_scene.HeroInputLockSeconds, startAt + dur);
                    Vector3 dashTargetPt = tp;
                    Color dashC1 = spec != null ? spec.PrimaryColor : new Color(1f, 0.72f, 0.30f);
                    Color dashC2 = spec != null ? spec.SecondaryColor : new Color(0.89f, 0.96f, 1f);
                    float dashScale = spec != null ? spec.Scale : 1f;
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = startAt,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            Vector3 curPos = HeroPos;
                            // Dispara a coreografia multi-estágio e propulsão cinética já na arrancada da Investida!
                            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(slot.SkillId, curPos, dashTargetPt, groundY);
                            SkillWorldVfx.CastFlash(curPos + Vector3.up * 0.95f, dashC1, dashScale * 0.68f);
                            SkillWorldVfx.GroundShockwave(new Vector3(curPos.x, groundY + 0.06f, curPos.z), 1.35f * dashScale, dashC1, dashC2, 0.30f);
                            VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, curPos + Vector3.up * 0.85f, dashC1, 14, 5.2f * dashScale, 0.14f);
                            _heroDrive = new HeroDrive { From = curPos, To = end, Look = EnemyPos(target), Duration = dur };
                        }
                    });
                    float reach = 2.4f + (e.IsBoss ? BossBodyExtra : 0f) + WhiffExtraMeters;
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = impact,
                        Apply = () =>
                        {
                            if (!IsAlive(target) || _heroDeathTimer > 0f) return;
                            if (FlatDist(HeroPos, EnemyPos(target)) > reach) return; // parou num bloqueio longe do alvo
                            _suppressSkillFeedback = true;
                            try { PerformHeroStrike(target, slot.PowerMultiplier, true, slot.Element, false, slot.SkillId); }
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
            Vector3 center = d.Type == SkillDeliveryType.GroundTarget && e != null ? GroundAt(e) : new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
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
            var anim = _scene.HeroAnimator;
            if (anim == null) return 0f;
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            string clip = spec != null && IsUsableStrikeClip(spec.AnimationClip) ? spec.AnimationClip : anim.ActiveProfile?.CastDefaultClip;
            if (!IsUsableStrikeClip(clip)) clip = "Sword_and_Shield_Pack_sword and shield power up";
            var info = anim.PlayTimedAction(clip, HeroMotionState.MagicCast1, SkillImpactSeconds, skillId, face,
                HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
            return info.Valid ? info.ImpactSeconds : 0f;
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
                _skillBody.Add(e.IsBoss ? BossBodyExtra : 0f);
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
                foreach (var e in hit)
                {
                    if (!IsAlive(e)) continue;
                    if (_partLedger != null) ApplyLedgerPart(_partLedger, e, _partIndex); // onda/tick: só a parte k do total
                    else PerformHeroStrike(e, SkillPowerAgainst(s, e), true, s.Element, false, s.SkillId);
                }
            }
            finally { _suppressSkillFeedback = false; }
        }

        private void ApplyAreaSkill(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 center)
        {
            if (_heroDeathTimer > 0f) return;
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(center, d.RadiusMeters, _skillPos, _skillBody, GridLineClear, _skillHits);
            ApplySkillHits(s);
            OnSkillImpactFeedback(s.SkillId, d.Type, center, d.VisualRadiusMeters);
        }

        private void ApplyConeSkill(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 dir)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveConeHits(o, dir, d.RangeMeters, d.ConeCosHalfAngle, _skillPos, _skillBody, GridLineClear, _skillHits);
            ApplySkillHits(s);
            OnSkillImpactFeedback(s.SkillId, d.Type, o + dir * (d.RangeMeters * 0.5f), d.RangeMeters);
        }

        private void ApplyLineSkill(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 dir)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            // O feixe para na primeira célula 0/penhasco: quem está atrás do bloqueio não é atingido
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(o, dir, d.RangeMeters, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
            float len = SkillDeliveryRules.FlatDistance(o, end);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveLineHits(o, dir, len, d.HalfWidthMeters, _skillPos, _skillBody, GridLineClear, _skillHits);
            ApplySkillHits(s);
            ShowLineTelegraph(s.SkillId, o, end, d.HalfWidthMeters, 0.18f, true);
            OnSkillImpactFeedback(s.SkillId, d.Type, (o + end) * 0.5f, len * 0.5f);
        }

        // ===== Projétil: voo real, acerta o primeiro inimigo no caminho, para em célula 0/penhasco =====
        private void SpawnSkillProjectile(ClassSkillBarSlotData s, SkillDeliverySpec d, WorldEnemy e, CastLedger ledger = null, int part = -1)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 aim = e != null && IsAlive(e) ? EnemyPos(e) : hp + (_scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward);
            Vector3 dir = aim - hp; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(o, dir, d.RangeMeters + WhiffExtraMeters, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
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
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                float step = Mathf.Min(p.Left, SkillDeliveryRules.ProjectileSpeedMetersPerSecond * dt);
                Vector3 next = p.Pos + p.Dir * step;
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

        // ===== Esquiva (Shift em combate): rolamento fluido com Dodge-Cancel, direção WASD-first e Esquiva Perfeita =====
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
            if (pressed && IsInCombatForDodge())
            {
                _dodgeBuffered = true;
                _dodgeFromPad = padPressed;
                _fluidBuffer.Queue(BufferedCombatActionKind.Dodge, -1, padPressed);
                _scene.SuppressSprintUntilRelease(); // fora de combate = correr (como antes)
            }

            bool hasDodgeReq = _dodgeBuffered || _fluidBuffer.HasBufferedDodge;
            if (!hasDodgeReq || _heroDrive != null) return;

            var ha = _scene.HeroAnimator;
            bool isCurrentlyDodge = ha != null && string.Equals(ha.CurrentTimedActionTag, "dodge", StringComparison.Ordinal);
            bool canCancel = !committed || (ha != null && CombatFluidityRules.CanDodgeCancelTimedAction(
                ha.IsTimedActionActive, ha.TimedActionElapsed, ha.CurrentTimedAction.ImpactSeconds, isCurrentlyDodge));
            if (!canCancel) return;

            if (!_dodge.CanStart)
            {
                if (pressed) _dodgeBuffered = false;
                return;
            }

            if (committed && ha != null)
            {
                // Cancela golpes pendentes se abortou durante windup inicial (evita "golpe fantasma" durante a esquiva!)
                if (ha.TimedActionElapsed < ha.CurrentTimedAction.ImpactSeconds)
                    _pendingHits.Clear();
                ha.CancelTimedAction(blendToIdle: false);
            }

            _dodgeBuffered = false;
            if (_fluidBuffer.TryConsume(BufferedCombatActionKind.Dodge, out var cmd))
                _dodgeFromPad = cmd.FromGamepad;
            StartDodge();
        }

        private bool IsInCombatForDodge()
            => (_target != null && IsAlive(_target)) || FindNearestEngaged(HeroPos, LeashMeters) != null;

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
            _heroDrive = null;
            _queuedFreeCast = null;
            _dodgeBuffered = false;
            _fluidBuffer.Clear();
            _combatFlow.Reset();
            _dodge.Reset();
            for (int i = _projectiles.Count - 1; i >= 0; i--) { ReturnLine(_projectiles[i].Lr); SkillWorldVfx.EndProjectile(_projectiles[i].Vfx); }
            _projectiles.Clear();
            ResetSkillEffectsOnHeroDeath();
        }

        /// <summary>i-frames: chamado no início do ApplyDamageToParty. true = Esquiva Perfeita com micro-dilatação, -2s CD e +10 MP!</summary>
        private bool TryEvadeWithIFrames(bool isPartner)
        {
            if (isPartner || !_dodge.IsInvulnerable) return false;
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
