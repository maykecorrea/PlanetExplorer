using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// IA do parceiro no combate do mapa, comandada pelo painel "Controle da IA" (PartnerAiSettings no save):
    /// modo (Agressivo/Defensivo/Passivo/Seguir), política de alvo, habilidade especial (Corte Solar Supremo do
    /// catálogo do arquétipo de Valerius) e poção abaixo do limite. As decisões puras ficam em PartnerAiRules.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private readonly List<PartnerTargetCandidate> _partnerCandidates = new List<PartnerTargetCandidate>();
        private readonly List<WorldEnemy> _partnerCandidateEnemies = new List<WorldEnemy>();
        private float _partnerPotionCd;
        private float _partnerDisengageHoldTimer;
        private bool _partnerLatchedBossRetreat;
        private bool _partnerEvadingHazard;
        private WorldEnemy _partnerTarget;

        /// <summary>
        /// True quando o parceiro precisa reagir com urgência: escapando de AoE/investida do Boss
        /// ou acompanhando o recuo/corrida do herói que parou de atacar.
        /// </summary>
        public bool IsPartnerUrgentMoving => _partnerEvadingHazard || _partnerDisengageHoldTimer > 0f;

        /// <summary>True quando o parceiro está em modo de evasão de AoE ou recuando junto com o herói.</summary>
        private bool IsPartnerSuppressingAttacks =>
            _partnerEvadingHazard || (_partnerDisengageHoldTimer > 0f && !IsHeroRooted);

        /// <summary>
        /// Atualiza o estado de recuo acompanhado e evasão de perigos do parceiro:
        /// 1) Se o herói parou de atacar e começou a correr/esquivar para longe, a IA para de atacar e corre junto!
        /// 2) Se há poder em área do Boss (Bolão de Luz, Raízes Sísmicas, Investida ou telegraph elemental)
        ///    sobre o parceiro, cancela o golpe na hora e corre para fora da área.
        /// </summary>
        private void TickPartnerHazardAndDisengage(float dt, Vector3 partnerPos)
        {
            if (_partnerDisengageHoldTimer > 0f)
                _partnerDisengageHoldTimer = Mathf.Max(0f, _partnerDisengageHoldTimer - dt);

            bool heroHasLiveTarget = _target != null && IsAlive(_target);
            if (heroHasLiveTarget)
            {
                _partnerDisengageHoldTimer = 0f;
                _partnerLatchedBossRetreat = false;
            }
            else if (_scene != null && !IsHeroRooted)
            {
                Vector3 heroPos = HeroPos;
                bool bossLive = IsAlive(_boss) && _bossEngaged;
                if (!bossLive)
                    _partnerLatchedBossRetreat = false;
                else if (_partnerLatchedBossRetreat && FlatDist(heroPos, EnemyPos(_boss)) <= 6.0f)
                    _partnerLatchedBossRetreat = false;

                Vector3 heroVel = _scene.LastHeroVelocity;
                float heroSpeed = new Vector2(heroVel.x, heroVel.z).magnitude;
                bool heroManualMove = heroSpeed >= 1.15f
                    || DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.04f
                    || _dodge.IsMoving
                    || _scene.HasActiveClickMove;

                if (heroManualMove)
                {
                    if (heroSpeed < 1.15f && _scene.HeroTransform != null)
                    {
                        Vector3 fwd = _scene.HeroTransform.forward;
                        fwd.y = 0f;
                        if (fwd.sqrMagnitude > 0.001f)
                        {
                            heroVel = fwd.normalized * Mathf.Max(1.8f, _scene.EffectiveHeroMoveSpeed);
                            heroSpeed = heroVel.magnitude;
                        }
                    }

                    float distHeroPartner = FlatDist(heroPos, partnerPos);
                    if (TryFindPrimaryEngagedThreatPos(heroPos, out Vector3 threatPos))
                    {
                        if (_dodge.IsMoving || PartnerAiRules.IsHeroDisengagingFromThreat(
                                heroHasLiveTarget: false,
                                heroSpeed: heroSpeed,
                                heroVelX: heroVel.x,
                                heroVelZ: heroVel.z,
                                heroX: heroPos.x,
                                heroZ: heroPos.z,
                                threatX: threatPos.x,
                                threatZ: threatPos.z,
                                distHeroToPartner: distHeroPartner))
                        {
                            _partnerDisengageHoldTimer = PartnerAiRules.DisengageHoldSeconds;
                            if (bossLive) _partnerLatchedBossRetreat = true;
                        }
                    }
                    else if (distHeroPartner > 5.0f)
                    {
                        _partnerDisengageHoldTimer = PartnerAiRules.DisengageHoldSeconds;
                    }
                }

                // Enquanto o herói recuou para longe do Boss (ex.: curando/esperando AoE acabar) sem atacar,
                // o parceiro permanece recuado com o herói em vez de voltar sozinho para morrer na AoE.
                if (_partnerLatchedBossRetreat && bossLive)
                    _partnerDisengageHoldTimer = Mathf.Max(_partnerDisengageHoldTimer, 0.25f);
            }
            else if (IsHeroRooted)
            {
                _partnerLatchedBossRetreat = false;
            }

            _partnerEvadingHazard = TryComputePartnerHazardEscape(partnerPos, out _);
            if (IsPartnerSuppressingAttacks)
            {
                var pa = _scene?.PartnerAnimator;
                if (pa != null && pa.IsTimedActionActive)
                    pa.CancelTimedAction(blendToIdle: false);
            }
        }

        private bool TryFindPrimaryEngagedThreatPos(Vector3 heroPos, out Vector3 threatPos)
        {
            if (IsAlive(_boss) && _bossEngaged)
            {
                threatPos = EnemyPos(_boss);
                return true;
            }
            float best = float.MaxValue;
            threatPos = Vector3.zero;
            bool found = false;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || (e.State != EnemyState.Chase && e.State != EnemyState.Attack)) continue;
                Vector3 ep = EnemyPos(e);
                float d = FlatDist(heroPos, ep);
                if (d < best) { best = d; threatPos = ep; found = true; }
            }
            return found;
        }

        private bool IsPointInsideActiveHazard(Vector3 pt, float marginMeters)
        {
            return TryComputeHazardEscapeAt(pt, HeroPos, marginMeters, out _);
        }

        private bool TryComputePartnerHazardEscape(Vector3 partnerPos, out Vector3 safeGoal)
        {
            return TryComputeHazardEscapeAt(partnerPos, HeroPos, PartnerAiRules.HazardMarginMeters, out safeGoal);
        }

        private bool TryComputeHazardEscapeAt(Vector3 unitPos, Vector3 preferPos, float marginMeters, out Vector3 escapePos)
        {
            escapePos = unitPos;
            var brain = BossBrain;
            if (brain != null && IsBossActive && _bossEngaged && !brain.IsDead)
            {
                // 1) Bolão de Luz Especial (2s delay -> explosão massiva 7.5m): prioridade máxima!
                if (brain.ActiveLightOrb.IsActive && !brain.ActiveLightOrb.HasDetonated)
                {
                    if (PartnerAiRules.TryComputeCircleHazardEscape(
                            unitPos.x, unitPos.z,
                            brain.ActiveLightOrb.CenterX, brain.ActiveLightOrb.CenterZ,
                            brain.ActiveLightOrb.RadiusMeters,
                            preferPos.x, preferPos.z,
                            marginMeters,
                            out float ex, out float ez))
                    {
                        escapePos = ResolveWalkableEscapePoint(unitPos, new Vector3(ex, unitPos.y, ez), new Vector3(brain.ActiveLightOrb.CenterX, unitPos.y, brain.ActiveLightOrb.CenterZ), preferPos);
                        return true;
                    }
                }

                // 2) Raízes Sísmicas (Linha ou Cone esmeralda no chão): nunca ficar parado dentro das raízes!
                var rs = brain.Genesis?.RootStrike;
                if (rs != null && rs.IsTelegraphing)
                {
                    bool hit = rs.Shape == GenesisRootShape.Line
                        ? PartnerAiRules.TryComputeLaneHazardEscape(
                            unitPos.x, unitPos.z,
                            rs.OriginX, rs.OriginZ, rs.DirX, rs.DirZ,
                            CrabGenesisTuning.RootLineLength, CrabGenesisTuning.RootLineHalfWidth,
                            preferPos.x, preferPos.z, marginMeters,
                            out float ex, out float ez)
                        : PartnerAiRules.TryComputeConeHazardEscape(
                            unitPos.x, unitPos.z,
                            rs.OriginX, rs.OriginZ, rs.DirX, rs.DirZ,
                            CrabGenesisTuning.RootConeRadius, CrabGenesisTuning.RootConeHalfAngleDeg,
                            preferPos.x, preferPos.z, marginMeters,
                            out ex, out ez);
                    if (hit)
                    {
                        escapePos = ResolveWalkableEscapePoint(unitPos, new Vector3(ex, unitPos.y, ez), new Vector3(rs.OriginX, unitPos.y, rs.OriginZ), preferPos);
                        return true;
                    }
                }

                // 3) Investida Furiosa (Charge): sai da faixa da investida (exceto se o herói está enraizado esperando corte)
                if (brain.CurrentMove == CrabBossMoveKind.Charge && brain.MoveStateTimer > 0f && !IsHeroRooted)
                {
                    Vector3 bossPos = new Vector3(brain.PosX, unitPos.y, brain.PosZ);
                    Vector3 chargeTarget = BossTargetsPartner(brain) ? unitPos : preferPos;
                    Vector3 dir = chargeTarget - bossPos; dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f && _boss?.T != null) { dir = _boss.T.forward; dir.y = 0f; }
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        dir.Normalize();
                        if (PartnerAiRules.TryComputeLaneHazardEscape(
                                unitPos.x, unitPos.z,
                                bossPos.x, bossPos.z, dir.x, dir.z,
                                14f, 3.0f,
                                preferPos.x, preferPos.z, marginMeters * 0.75f,
                                out float ex, out float ez))
                        {
                            escapePos = ResolveWalkableEscapePoint(unitPos, new Vector3(ex, unitPos.y, ez), bossPos, preferPos);
                            return true;
                        }
                    }
                }

                // 4) Golpes pesados em área do Boss (Pinça Esmagadora Stun / Varredura das Espadas) enquanto o herói já recuou
                if ((brain.CurrentMove == CrabBossMoveKind.Attack2_PincerStun || brain.CurrentMove == CrabBossMoveKind.Attack3_SwordCleave)
                    && brain.MoveStateTimer > 0.12f
                    && !IsHeroRooted)
                {
                    Vector3 bossPos = new Vector3(brain.PosX, unitPos.y, brain.PosZ);
                    if (FlatDist(preferPos, bossPos) > 6.2f &&
                        PartnerAiRules.TryComputeCircleHazardEscape(
                            unitPos.x, unitPos.z,
                            bossPos.x, bossPos.z, 5.2f,
                            preferPos.x, preferPos.z, 1.2f,
                            out float ex, out float ez))
                    {
                        escapePos = ResolveWalkableEscapePoint(unitPos, new Vector3(ex, unitPos.y, ez), bossPos, preferPos);
                        return true;
                    }
                }
            }

            // 5) Telegraphs circulares elementais de qualquer monstro/mini-boss
            var telegraphs = ElementalMonsterGroundEffectRunner.ActiveTelegraphs;
            for (int i = 0; i < telegraphs.Count; i++)
            {
                var tg = telegraphs[i];
                if (tg == null) continue;
                if (PartnerAiRules.TryComputeCircleHazardEscape(
                        unitPos.x, unitPos.z,
                        tg.WorldCenter.x, tg.WorldCenter.z,
                        tg.RadiusMeters,
                        preferPos.x, preferPos.z,
                        marginMeters * 0.75f,
                        out float ex, out float ez))
                {
                    escapePos = ResolveWalkableEscapePoint(unitPos, new Vector3(ex, unitPos.y, ez), tg.WorldCenter, preferPos);
                    return true;
                }
            }

            return false;
        }

        private Vector3 ResolveWalkableEscapePoint(Vector3 from, Vector3 primary, Vector3 hazardOrigin, Vector3 heroPos)
        {
            var nav = Nav;
            if (nav == null) return primary;
            if (nav.WorldToCell(primary.x, primary.z, out int gx, out int gy) && nav.IsWalkable(gx, gy))
                return primary;

            // Tenta espelhar o escape para o outro lado ou recuar em direção ao herói
            Vector3 mirrored = from - (primary - from);
            if (nav.WorldToCell(mirrored.x, mirrored.z, out gx, out gy) && nav.IsWalkable(gx, gy))
                return mirrored;

            Vector3 away = from - hazardOrigin; away.y = 0f;
            if (away.sqrMagnitude > 0.01f)
            {
                away.Normalize();
                Vector3 back = from + away * 5.0f;
                if (nav.WorldToCell(back.x, back.z, out gx, out gy) && nav.IsWalkable(gx, gy))
                    return back;
            }

            return heroPos;
        }

        private PartnerAiSettings PartnerAi
        {
            get
            {
                var p = Session?.Chapter01Trilogy;
                if (p == null) return null;
                if (p.PartnerAi == null) p.EnsurePartyData();
                return p.PartnerAi;
            }
        }

        /// <summary>Posição do inimigo que a IA do parceiro escolheu (para o corpo encarar o alvo parado em combate).</summary>
        public bool TryGetPartnerCombatTargetPos(out Vector3 targetPos)
        {
            targetPos = Vector3.zero;
            if (_partnerTarget == null || !IsAlive(_partnerTarget)) return false;
            targetPos = EnemyPos(_partnerTarget);
            return true;
        }

        /// <summary>Alvo atual escolhido pela IA do parceiro (null = só acompanhando).</summary>
        private WorldEnemy SelectPartnerTarget(Vector3 partnerPos)
        {
            if (IsPartnerSuppressingAttacks) return null;
            var s = PartnerAi ?? new PartnerAiSettings();
            if (s.Mode == PartnerAiMode.Follow) return null;
            _partnerCandidates.Clear();
            _partnerCandidateEnemies.Clear();
            Vector3 heroPos = HeroPos;
            var partner = PartnerUnit;
            bool partnerOk = partner != null && !partner.IsDowned && partner.CurrentHp > 0;
            var extra = _scene != null ? _scene.ExtraAllyUnit : null;
            bool extraOk = extra != null && !extra.IsDowned && extra.CurrentHp > 0
                && _scene.ExtraAllyTransform != null && _scene.ExtraAllyTransform.gameObject.activeInHierarchy;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsTargetable(e) || (e.IsBoss && !_bossEngaged)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                string top = engaged ? e.Enmity.GetTopHateUnitId(id => id == HeroUnitId || (id == PartnerUnitId && partnerOk) || (id == ExtraAllyThreatId && extraOk)) : null;
                Vector3 ep = EnemyPos(e);
                _partnerCandidates.Add(new PartnerTargetCandidate
                {
                    Index = _partnerCandidateEnemies.Count,
                    Alive = true,
                    IsBoss = e.IsBoss,
                    IsHeroTarget = e == _target,
                    ThreatensParty = engaged && (top == HeroUnitId || top == PartnerUnitId || top == ExtraAllyThreatId || e.AttackOnPartner || e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly),
                    AttackingPartner = engaged && (top == PartnerUnitId || e.AttackOnPartner || e.AttackTargetKind == EnemyPriorityTargetKind.Partner),
                    DistToPartner = FlatDist(partnerPos, ep),
                    DistToHero = FlatDist(heroPos, ep),
                    Hp = e.Hp,
                    MaxHp = e.MaxHp
                });
                _partnerCandidateEnemies.Add(e);
            }
            int idx = PartnerAiRules.SelectTarget(_partnerCandidates, s);
            return idx >= 0 && idx < _partnerCandidateEnemies.Count ? _partnerCandidateEnemies[idx] : null;
        }

        /// <summary>
        /// Para o seguir do parceiro (PartyCompanionDirector): se a IA quer lutar (ou precisa escapar de uma AoE),
        /// devolve onde ir. Falso = acompanhar o herói (incluindo quando o herói parou de atacar e saiu correndo!).
        /// </summary>
        public bool TryGetPartnerCombatGoal(Vector3 partnerPos, out Vector3 goal, out float stopDistance)
        {
            goal = partnerPos;
            stopDistance = 0f;
            var p = PartnerUnit;
            if (_scene == null || p == null || p.IsDowned || p.CurrentHp <= 0) { _partnerTarget = null; _partnerEvadingHazard = false; return false; }

            // 1) PRIORIDADE MÁXIMA: nunca ficar parado embaixo de poder em área do Boss (Bolão de Luz, Raízes Sísmicas, Investida, etc.)
            if (TryComputePartnerHazardEscape(partnerPos, out Vector3 escapeGoal))
            {
                _partnerEvadingHazard = true;
                _partnerTarget = null;
                goal = escapeGoal;
                stopDistance = 0.35f;
                return true;
            }
            _partnerEvadingHazard = false;

            // 2) Herói preso nas raízes da Gênese: corre para cortar as raízes (se fora de perigo imediato de Bolão de Luz)
            if (IsHeroRooted && TryGetGenesisPartnerGoal(partnerPos, out goal, out stopDistance))
            {
                _partnerTarget = SelectPartnerTarget(partnerPos);
                return true;
            }

            // 3) Herói parou de atacar e está correndo para longe: parceiro para de atacar e corre junto!
            if (_partnerDisengageHoldTimer > 0f)
            {
                _partnerTarget = null;
                return false;
            }

            // 4) Pinça regenerando (ponto fraco da Gênese) — mas nunca entra em cima de uma AoE ativa
            if (TryGetGenesisPartnerGoal(partnerPos, out goal, out stopDistance))
            {
                if (!IsPointInsideActiveHazard(goal, PartnerAiRules.HazardMarginMeters * 0.6f))
                {
                    _partnerTarget = SelectPartnerTarget(partnerPos);
                    return true;
                }
            }

            _partnerTarget = SelectPartnerTarget(partnerPos);
            if (_partnerTarget == null) return false;
            // Flanqueia: fica ao lado do inimigo (≈75° do eixo herói→inimigo), nunca empilhado atrás do herói
            Vector3 ep = EnemyPos(_partnerTarget);
            Vector3 toHero = HeroPos - ep; toHero.y = 0f;
            if (toHero.sqrMagnitude < 0.01f) toHero = partnerPos - ep;
            toHero.y = 0f;
            toHero = toHero.sqrMagnitude > 0.0001f ? toHero.normalized : Vector3.back;
            Vector3 side = new Vector3(toHero.z, 0f, -toHero.x);
            float sign = Vector3.Dot(partnerPos - ep, side) >= 0f ? 1f : -1f;
            var partnerWeaponProfile = WeaponBasicAttackDynamics.ResolveForUnit(p, _scene?.PartnerWeapon?.ActiveRightModelPath);
            float ring = partnerWeaponProfile != null && partnerWeaponProfile.IsRanged
                ? Mathf.Clamp(partnerWeaponProfile.ReachMeters * 0.68f, 5.0f, 10.5f)
                : (_partnerTarget.IsBoss ? PartnerAiRules.BossMeleeRangeMeters : PartnerAiRules.MeleeRangeMeters) - 1.0f;
            Vector3 flank = (Quaternion.AngleAxis(75f * sign, Vector3.up) * toHero).normalized;
            goal = new Vector3(ep.x + flank.x * ring, ep.y, ep.z + flank.z * ring);

            // Se o ponto de flanqueio cair dentro de uma AoE telegrafada ativa, tenta o flanco oposto; se ambos forem perigosos, acompanha o herói!
            if (IsPointInsideActiveHazard(goal, PartnerAiRules.HazardMarginMeters * 0.6f))
            {
                Vector3 altFlank = (Quaternion.AngleAxis(-75f * sign, Vector3.up) * toHero).normalized;
                Vector3 altGoal = new Vector3(ep.x + altFlank.x * ring, ep.y, ep.z + altFlank.z * ring);
                if (!IsPointInsideActiveHazard(altGoal, PartnerAiRules.HazardMarginMeters * 0.6f))
                    goal = altGoal;
                else
                    return false;
            }

            stopDistance = 0.5f;
            return true;
        }

        /// <summary>Poção do parceiro pelo limite do painel (consome do mesmo estoque do herói).</summary>
        private void TickPartnerPotion(float dt, CombatUnitState p)
        {
            if (_partnerPotionCd > 0f) { _partnerPotionCd -= dt; return; }
            var s = PartnerAi;
            if (s == null || Session == null) return;
            if (!PartnerAiRules.ShouldDrinkPotion(p.CurrentHp, p.MaxHp, s.PotionThresholdPercent, true, _partnerPotionCd)) return;
            int before = p.CurrentHp;
            bool ok = ConsumableAndFoodRules.UseMedicalItem("pot_heal", p, Session.MedicalBackpack, Session.Inventory, false, out _);
            _partnerPotionCd = ok ? PartnerAiRules.PotionCooldownSeconds : 6f; // sem poção: tenta de novo mais tarde
            if (ok && _scene.PartnerTransform != null && p.CurrentHp > before)
                FloatingDamageNumberSystem.Spawn(_scene.PartnerTransform.position + Vector3.up * 2.0f, p.CurrentHp - before, DamagePopupKind.Heal);
            if (ok) _scene.Toast($"{p.Name} bebeu uma Poção de Vida.");
        }

        /// <summary>
        /// Sincroniza imediatamente o estado de combate quando o jogador aperta [TAB] para assumir outro personagem da Party:
        /// limpa casts e hits pendentes antigos, alinha os níveis de curva e mantém inimizade/alvo coerentes.
        /// </summary>
        public void OnPartyLeaderSwapped() => OnPartyLeaderSwapped(prevLeaderBecamePartner: true, prevPartnerBecameLeader: true);

        public void OnPartyLeaderSwapped(bool prevLeaderBecamePartner, bool prevPartnerBecameLeader)
        {
            _queuedSlot = -1;
            _queuedSupport = null;
            _bufferedAttack = false;
            // Skill/ataque guardado ou golpe em trânsito do herói anterior não pode sair pelo novo líder.
            _queuedFreeCast = null;
            _pendingHits.Clear();
            _fluidBuffer.Clear();
            _basicCd = 0f;
            _partnerTarget = null;
            _partnerDisengageHoldTimer = 0f;
            _partnerLatchedBossRetreat = false;
            _partnerEvadingHazard = false;
            _partnerAttackTimer = Mathf.Min(_partnerAttackTimer, 0.35f);
            _extraAttackTimer = Mathf.Min(_extraAttackTimer, 0.35f);
            _extraLastUnit = _scene != null ? _scene.ExtraAllyUnit : null;
            // t804u: Coroa/Sobrecarga e invocacoes/efeitos da Raiz do Clone nao atravessam a troca de heroi
            ResetClonePathEffectsOnHeroDeath();

            if (Hero != null) _appliedCurveLevel = Hero.Level;
            var partner = PartnerUnit;
            if (partner != null) _appliedPartnerCurveLevel = partner.Level;
            bool partnerAlive = partner != null && !partner.IsDowned && partner.CurrentHp > 0;
            var extra = _scene != null ? _scene.ExtraAllyUnit : null;
            bool extraAlive = extra != null && !extra.IsDowned && extra.CurrentHp > 0 && !ReferenceEquals(extra, Hero) && !ReferenceEquals(extra, partner);
            bool swapPair = PartyBodySwapRules.ShouldSwapHeroAndPartnerEnmity(prevLeaderBecamePartner, prevPartnerBecameLeader, partnerAlive);

            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (e == null || !IsAlive(e)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                if (!engaged) continue;

                if (!extraAlive)
                    e.Enmity.TransferEnmity(ExtraAllyThreatId, HeroUnitId, 1f);

                if (swapPair)
                {
                    e.Enmity.SwapUnitIds(HeroUnitId, PartnerUnitId);
                    e.AttackOnPartner = !e.AttackOnPartner;
                    if (e.AttackTargetKind == EnemyPriorityTargetKind.Hero)
                        e.AttackTargetKind = EnemyPriorityTargetKind.Partner;
                    else if (e.AttackTargetKind == EnemyPriorityTargetKind.Partner)
                        e.AttackTargetKind = EnemyPriorityTargetKind.Hero;
                }
                else if (!partnerAlive)
                {
                    e.Enmity.TransferEnmity(PartnerUnitId, HeroUnitId, 1f);
                    e.AttackOnPartner = false;
                    if (e.AttackTargetKind == EnemyPriorityTargetKind.Partner)
                        e.AttackTargetKind = EnemyPriorityTargetKind.Hero;
                }
                else
                {
                    e.Enmity.HalveEnmity(PartnerUnitId);
                    string top = e.Enmity.GetTopHateUnitId(id => id == HeroUnitId || id == PartnerUnitId || (id == ExtraAllyThreatId && extraAlive));
                    e.AttackOnPartner = string.Equals(top, PartnerUnitId, StringComparison.Ordinal);
                    if (string.Equals(top, ExtraAllyThreatId, StringComparison.Ordinal))
                        e.AttackTargetKind = EnemyPriorityTargetKind.ExtraAlly;
                    else if (e.AttackOnPartner)
                        e.AttackTargetKind = EnemyPriorityTargetKind.Partner;
                    else
                        e.AttackTargetKind = EnemyPriorityTargetKind.Hero;
                }
            }

            RebuildMiniBossDebuffsForUnit(Hero);
        }

        // ===== QA / capturas em EditMode (sem Update): engaja um inimigo e roda o golpe do parceiro =====
        /// <summary>Marca o inimigo vivo mais perto do herói como alvo do herói (em perseguição). Devolve a posição dele.</summary>
        public bool QaEngageNearestEnemy(float maxMeters, out Vector3 enemyPos, out string enemyName)
        {
            enemyPos = Vector3.zero; enemyName = null;
            var e = FindNearestAlive(HeroPos, maxMeters);
            if (e == null) return false;
            e.State = EnemyState.Chase;
            e.Enmity.AddEnmity(HeroUnitId, 5f, 5f);
            _target = e;
            enemyPos = EnemyPos(e);
            enemyName = e.Name;
            return true;
        }

        /// <summary>Um passo do combate do parceiro (IA + golpes pendentes). Devolve o HP do alvo do herói.</summary>
        public int QaTickPartnerCombat(float dt)
        {
            TickPartner(dt);
            for (int i = _pendingHits.Count - 1; i >= 0; i--)
            {
                var h = _pendingHits[i];
                h.Timer -= dt;
                if (h.Timer > 0f) continue;
                _pendingHits.RemoveAt(i);
                h.Apply?.Invoke();
            }
            return _target != null ? _target.Hp : -1;
        }

        public Vector3 QaHeroTargetPos => _target != null ? EnemyPos(_target) : Vector3.zero;
    }
}
