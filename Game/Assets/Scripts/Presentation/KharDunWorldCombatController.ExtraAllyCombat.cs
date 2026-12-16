using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// 3º membro da party (acompanhante extra): antes só seguia o herói, sem IA de combate de mundo — o Kael/Aelira nunca lutava
    /// com Vespera + Korr no grupo, e depois de trocar de líder o antigo líder virava esse seguidor passivo.
    /// Agora ele luta com a mesma IA do Grupo (modo/alvo/skill) do parceiro, usando o próprio corpo, arma e atributos.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private float _extraAttackTimer;
        private float _extraSkillCd;
        private CombatUnitState _extraLastUnit;

        /// <summary>O acompanhante extra está indo lutar (ou golpeando): o seguir padrão não o puxa de volta.</summary>
        public bool ExtraAllyInCombat { get; private set; }

        private void TickExtraAllyCombat(float dt)
        {
            ExtraAllyInCombat = false;
            if (_scene == null) return;
            var body = _scene.ExtraAllyTransform;
            var u = _scene.ExtraAllyUnit;
            var squad = Session?.PlayerSquad;
            if (body == null || u == null || squad == null || squad.Count < 3 || ReferenceEquals(squad[0], u) || !squad.Contains(u)) return;
            if (!ReferenceEquals(_extraLastUnit, u)) { _extraLastUnit = u; _extraAttackTimer = 0f; }
            if (u.IsDowned || u.CurrentHp <= 0) return;
            var anim = _scene.ExtraAllyAnimator;
            if (anim != null && anim.IsDead) return;

            if (_extraSkillCd > 0f) _extraSkillCd -= dt;
            var s = PartnerAi ?? new PartnerAiSettings();
            var e = SelectExtraAllyTarget(body.position, s);
            if (e == null || IsPartnerSuppressingAttacks) return;

            var weapon = _scene.ExtraAllyWeapon;
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(u, weapon?.ActiveRightModelPath);
            bool ranged = profile != null && profile.IsRanged;
            float reach = ranged ? profile.ReachMeters + TargetBodyRadius(e) : (e.IsBoss ? 5.5f : 3.5f);
            float dist = FlatDist(body.position, EnemyPos(e));

            ExtraAllyInCombat = true;
            bool committed = anim != null && anim.IsTimedActionActive && anim.IsActionCommitted;
            if (!committed && dist > reach - 0.2f)
                _scene.StepExtraAllyToward(EnemyPos(e), Mathf.Max(1.2f, reach - (ranged ? 1.5f : 0.9f)), dt);
            dist = FlatDist(body.position, EnemyPos(e));

            _extraAttackTimer += dt;
            if (dist > reach || committed) return;
            if (_extraAttackTimer < PartnerAttackInterval) return;
            _extraAttackTimer = 0f;

            bool special = TryConsumeExtraAllySkill(u, e, s);
            float impact = 0f;
            if (anim != null)
            {
                string clipName;
                HeroMotionState st;
                if (ranged)
                {
                    clipName = ResolveWeaponAwareComboClip(anim, 0, profile, out st);
                }
                else
                {
                    var c = anim.GetLoadedClip(HeroMotionState.MeleeDownwardAttack);
                    clipName = c != null ? HeroAnimationController.GetResourceNameOfClip(c) : null;
                    st = HeroMotionState.MeleeDownwardAttack;
                }
                var info = !string.IsNullOrEmpty(clipName)
                    ? anim.PlayCycleAction(clipName, st,
                        AttackTimingRules.ImpactSecondsFor(PartnerAttackInterval, BasicAttackInterval,
                            profile != null ? AttackTimingRules.TempoFor(profile.WeaponKind) : AttackTempoClass.Standard, special),
                        PartnerAttackInterval, special ? "extra_ally_skill" : "extra_ally_attack", EnemyPos(e), 0.10f)
                    : default;
                if (info.Valid) impact = info.ImpactSeconds;
            }
            weapon?.TriggerWeaponSwingTrail(impact + (special ? 0.22f : 0.16f), new Color(0.55f, 0.85f, 1f), special ? 1.55f : 1.30f);

            var target = e;
            var attacker = u;
            var attackerBody = body;
            _pendingHits.Add(new PendingHit
            {
                Timer = impact,
                Apply = () => ApplyExtraAllyHit(attacker, attackerBody, target, special, profile, reach)
            });
        }

        private WorldEnemy SelectExtraAllyTarget(Vector3 pos, PartnerAiSettings s)
        {
            if (s.Mode == PartnerAiMode.Follow) return null;
            _partnerCandidates.Clear();
            _partnerCandidateEnemies.Clear();
            Vector3 heroPos = HeroPos;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || (e.IsBoss && !_bossEngaged)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                Vector3 ep = EnemyPos(e);
                _partnerCandidates.Add(new PartnerTargetCandidate
                {
                    Index = _partnerCandidateEnemies.Count,
                    Alive = true,
                    IsBoss = e.IsBoss,
                    IsHeroTarget = e == _target,
                    ThreatensParty = engaged,
                    AttackingPartner = false,
                    DistToPartner = FlatDist(pos, ep),
                    DistToHero = FlatDist(heroPos, ep),
                    Hp = e.Hp,
                    MaxHp = e.MaxHp
                });
                _partnerCandidateEnemies.Add(e);
            }
            int idx = PartnerAiRules.SelectTarget(_partnerCandidates, s);
            return idx >= 0 && idx < _partnerCandidateEnemies.Count ? _partnerCandidateEnemies[idx] : null;
        }

        private bool TryConsumeExtraAllySkill(CombatUnitState u, WorldEnemy target, PartnerAiSettings s)
        {
            const int mpCost = 8;
            if (!PartnerAiRules.ShouldUseSkill(s.Skill, target != null && target.IsBoss, _extraSkillCd, u.CurrentMp, mpCost)) return false;
            u.CurrentMp -= mpCost;
            _extraSkillCd = PartnerAiRules.SkillCooldownSeconds;
            return true;
        }

        private void ApplyExtraAllyHit(CombatUnitState u, Transform attackerBody, WorldEnemy e, bool special, WeaponBasicAttackProfile profile, float reach)
        {
            if (u == null || attackerBody == null || Session?.PlayerSquad == null || !Session.PlayerSquad.Contains(u)) return;
            if (u.IsDowned || u.CurrentHp <= 0 || !IsAlive(e)) return;
            bool ranged = profile != null && profile.IsRanged;
            if (!ranged && FlatDist(attackerBody.position, EnemyPos(e)) > reach + WhiffExtraMeters) return;

            ElementType el = profile != null && ranged ? profile.ImpactElement : ElementType.Physical;
            int offense = WeaponBasicAttackDynamics.ResolveOffenseStat(u, el, profile != null && profile.UsesMagicStat);
            float pY = attackerBody.position.y;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            int dmg;
            if (e.IsBoss)
            {
                if (e.Boss.Brain.IsVanishedInSpecial) return;
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(u.Level, e.Boss.Brain.Level, offense, e.Boss.Brain.DefensePower);
                if (special) raw = Mathf.Max(raw + 1, Mathf.RoundToInt(raw * PartnerSkillDamageMult));
                dmg = e.Boss.Brain.TakeDamage(raw, pY, eY, ResolvePartnerBossZone());
                e.Hp = e.Boss.Brain.CurrentHp;
            }
            else
            {
                float h = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(pY, eY);
                dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(u.Level, e.Level, offense, e.Def, false, h);
                if (special) dmg = Mathf.Max(dmg + 1, Mathf.RoundToInt(dmg * PartnerSkillDamageMult));
                e.Hp = Mathf.Max(0, e.Hp - dmg);
            }
            if (!e.IsBoss && e.Hp > 0)
            {
                if (e.AttackImpactTimer < 0f) e.Anim?.TriggerTimedHitReact(attackerBody.position);
                e.Crab?.PlayHit();
                e.Wolf?.PlayHit();
            }
            RegisterEnemyDamageAggro(e, EnemyPriorityTargetKind.Partner, attackerBody.position, dmg);
            FloatingDamageNumberSystem.Spawn(EnemyPos(e) + Vector3.up * Mathf.Min(e.Height, 3.2f), dmg,
                FloatingDamageNumberSystem.ResolveKindFromHit(null, el, profile != null && profile.UsesMagicStat));
            if (e.Hp <= 0) OnEnemyKilled(e, u);
        }
    }
}
