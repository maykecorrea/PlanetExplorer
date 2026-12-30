using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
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
        private float _extraAllyPotionCd;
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
            if (body == null || !body.gameObject.activeInHierarchy || u == null || squad == null || squad.Count < 2 || ReferenceEquals(squad[0], u) || !squad.Contains(u)) return;
            // Nunca dirige o corpo controlado pelo jogador nem o do parceiro (referências de corpo trocadas = dois donos movendo o mesmo ator)
            if (body == _scene.HeroTransform || body == _scene.PartnerTransform) return;
            if (!ReferenceEquals(_extraLastUnit, u)) { _extraLastUnit = u; _extraAttackTimer = 0f; _extraAllyPotionCd = 0f; }
            if (u.IsDowned || u.CurrentHp <= 0) return;
            var anim = _scene.ExtraAllyAnimator;
            if (anim != null && anim.IsDead) return;

            TickExtraAllyPotion(dt, u, body);
            if (IsExtraAllyRooted || !MapStatusRules.CanAct(u.Statuses))
            {
                if (!MapStatusRules.CanAct(u.Statuses) && anim != null && anim.IsTimedActionActive)
                    anim.CancelTimedAction(blendToIdle: false);
                if (!MapStatusRules.CanAct(u.Statuses)) return;
            }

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
            Vector3 extraFeet = new Vector3(body.position.x, body.position.y - _scene.ExtraAllyFootOffsetY, body.position.z);
            bool hasLos = HasClearAttackLineOfSightForTarget(extraFeet, e, body);
            if (!IsExtraAllyRooted && !committed && (dist > reach - 0.2f || !hasLos))
                _scene.StepExtraAllyToward(EnemyPos(e), hasLos ? Mathf.Max(1.2f, reach - (ranged ? 1.5f : 0.9f)) : 0.8f, dt);
            dist = FlatDist(body.position, EnemyPos(e));

            _extraAttackTimer += dt;
            if (dist > reach || committed || !hasLos) return;
            if (_extraAttackTimer < PartnerAttackInterval) return;
            _extraAttackTimer = 0f;

            // Skill PRÓPRIA do herói (barra dele), com gesto, VFX e área reais — regra da IA do Grupo + recarga/MP/silêncio da própria skill.
            var skill = TryConsumeCompanionOwnSkill(u, e, s);
            bool special = skill != null;
            float impact = 0f;
            if (special && anim != null)
            {
                impact = PlayCompanionSkillGesture(anim, skill);
            }
            else if (anim != null)
            {
                string clipName;
                HeroMotionState st;
                if (ranged)
                {
                    clipName = ResolveWeaponAwareComboClip(anim, 0, profile, out st, u?.EquippedWeaponId);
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
            var castSpec = special ? CharacterActionProfileCatalog.GetSkillChoreography(skill.SkillId) : null;
            weapon?.TriggerWeaponSwingTrail(impact + (special ? 0.22f : 0.16f), castSpec != null ? castSpec.PrimaryColor : new Color(0.55f, 0.85f, 1f), special ? 1.55f : 1.30f);
            if (special) PlayCompanionSkillVfx(skill, body, e);

            var target = e;
            var attacker = u;
            var attackerBody = body;
            float hitReach = special ? reach + 6f : reach;
            _pendingHits.Add(new PendingHit
            {
                Timer = impact,
                Apply = () => ApplyCompanionHit(attacker, attackerBody, target, skill, profile, hitReach, ExtraAllyThreatId)
            });
        }

        private void TickExtraAllyPotion(float dt, CombatUnitState u, Transform body)
        {
            if (_extraAllyPotionCd > 0f) { _extraAllyPotionCd -= dt; return; }
            var s = PartnerAi;
            if (s == null || Session == null || u == null || ReferenceEquals(u, Hero) || ReferenceEquals(u, PartnerUnit)) return;
            if (!PartnerAiRules.ShouldDrinkPotion(u.CurrentHp, u.MaxHp, s.PotionThresholdPercent, true, _extraAllyPotionCd)) return;
            int before = u.CurrentHp;
            bool ok = PlanetDiscover.Core.Items.ConsumableAndFoodRules.UseMedicalItem("pot_heal", u, Session.MedicalBackpack, Session.Inventory, false, out _);
            _extraAllyPotionCd = ok ? PartnerAiRules.PotionCooldownSeconds : 6f;
            if (ok && body != null && u.CurrentHp > before)
                FloatingDamageNumberSystem.Spawn(body.position + Vector3.up * 2.0f, u.CurrentHp - before, DamagePopupKind.Heal);
            if (ok) _scene?.Toast($"{u.Name} bebeu uma Poção de Vida.");
        }

        private WorldEnemy SelectExtraAllyTarget(Vector3 pos, PartnerAiSettings s)
        {
            if (s.Mode == PartnerAiMode.Follow) return null;
            _partnerCandidates.Clear();
            _partnerCandidateEnemies.Clear();
            Vector3 heroPos = HeroPos;
            var extraUnit = _scene != null ? _scene.ExtraAllyUnit : null;
            bool extraOk = extraUnit != null && !extraUnit.IsDowned && extraUnit.CurrentHp > 0;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsTargetable(e) || (e.IsBoss && !_bossEngaged)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                string top = engaged
                    ? e.Enmity.GetTopHateUnitId(id => id == HeroUnitId || id == PartnerUnitId || (id == ExtraAllyThreatId && extraOk))
                    : null;
                Vector3 ep = EnemyPos(e);
                _partnerCandidates.Add(new PartnerTargetCandidate
                {
                    Index = _partnerCandidateEnemies.Count,
                    Alive = true,
                    IsBoss = e.IsBoss,
                    IsHeroTarget = e == _target,
                    ThreatensParty = engaged && (top == HeroUnitId || top == PartnerUnitId || top == ExtraAllyThreatId || e.AttackOnPartner || e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly),
                    AttackingPartner = engaged && (top == ExtraAllyThreatId || e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly),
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

        /// <summary>Compartilhado: parceiro (squad[1]) e 3º membro usam a skill da PRÓPRIA barra (respeita CDR, MP passivo e Silêncio/CC).</summary>
        private ClassSkillBarSlotData TryConsumeCompanionOwnSkill(CombatUnitState u, WorldEnemy target, PartnerAiSettings s)
        {
            if (Session == null || u == null || !MapStatusRules.CanUseSkills(u.Statuses)) return null;
            bool boss = target != null && target.IsBoss;
            if (!(s.Skill == PartnerSkillPolicy.Auto || boss)) return null;
            var slots = Session.GetActiveHeroSkillBarSlots(u);
            if (slots == null) return null;
            ClassSkillBarSlotData best = null;
            int bestMp = 0;
            foreach (var sl in slots)
            {
                if (sl == null || !sl.HasSkill || !sl.IsUnlocked || sl.IsHeal || sl.IsSelfOrPartyBuff) continue;
                int effMp = AetherChroniclesCatalog.ComputePassiveEffectiveMpCost(u, sl.MpCost);
                if (u.CurrentMp < effMp || u.GetEffectiveSkillCooldown(sl.SkillId) > 0.01f) continue;
                if (best == null || sl.PowerMultiplier > best.PowerMultiplier) { best = sl; bestMp = effMp; }
            }
            if (best == null) return null;
            u.CurrentMp = Mathf.Max(0, u.CurrentMp - bestMp);
            u.SetSkillCooldown(best.SkillId, Mathf.Max(best.CooldownTotalSeconds, 1f));
            return best;
        }

        private float PlayCompanionSkillGesture(HeroAnimationController anim, ClassSkillBarSlotData skill)
        {
            SkillVfxLayers.NoteSkillElement(skill.SkillId, skill.Element);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skill.SkillId);
            string clip = spec != null && IsUsableStrikeClip(spec.AnimationClip) ? spec.AnimationClip : anim.ActiveProfile?.CastDefaultClip;
            if (!IsUsableStrikeClip(clip)) clip = "Sword_and_Shield_Pack_sword and shield power up";
            var info = anim.PlayTimedAction(clip, HeroMotionState.MagicCast1, SkillImpactSeconds, skill.SkillId, null,
                HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
            return info.Valid ? info.ImpactSeconds : 0f;
        }

        private void ApplyCompanionHit(CombatUnitState u, Transform attackerBody, WorldEnemy e, ClassSkillBarSlotData skill, WeaponBasicAttackProfile profile, float reach, string threatId, bool areaSplash = false)
        {
            if (u == null || attackerBody == null || Session?.PlayerSquad == null || !Session.PlayerSquad.Contains(u)) return;
            if (u.IsDowned || u.CurrentHp <= 0 || !MapStatusRules.CanAct(u.Statuses) || !IsTargetable(e)) return;
            bool isExtraAlly = string.Equals(threatId, ExtraAllyThreatId, System.StringComparison.Ordinal);
            bool special = skill != null;
            Vector3 attPos = attackerBody.position;
            float footOff = _scene != null ? (isExtraAlly ? _scene.ExtraAllyFootOffsetY : _scene.PartnerFootOffsetY) : 0f;
            Vector3 attFeet = new Vector3(attPos.x, attPos.y - footOff, attPos.z);
            Vector3 ep = EnemyPos(e);
            if (!areaSplash && FlatDist(attPos, ep) > reach + WhiffExtraMeters) return;
            if (!areaSplash && !HasClearAttackLineOfSightForTarget(attFeet, e, attackerBody)) return;

            ElementType el = special ? skill.Element : (profile != null && profile.IsRanged ? profile.ImpactElement : ElementType.Physical);
            bool magic = special ? el != ElementType.Physical : (profile != null && profile.UsesMagicStat);
            float power = special ? Mathf.Max(1f, skill.PowerMultiplier) : 1f;
            power *= MapStatusRules.OpenerDamageMultiplier(u.Statuses);
            power *= AetherChroniclesCatalog.ComputePassiveDamageDealtMultiplier(u);
            var formProfile = Session != null ? Session.ActivePartyFormationProfile : null;
            if (formProfile != null)
            {
                bool isMagicOrElemental = magic || el != ElementType.Physical;
                power *= isMagicOrElemental ? formProfile.MagicalDamageMult : formProfile.PhysicalDamageMult;
            }
            var arc = TacticalTerrainRules.ComputeArc(attPos.x, attPos.z, ep.x, ep.z, e.T != null ? e.T.eulerAngles.y : 0f);
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, u.Dexterity, Session != null ? Session.Rng : null);
            float critChance = Mathf.Clamp01(ResolveHeroCritChance(u, arc) + ResolvePassiveCritBonus(u) + (formProfile != null ? formProfile.CritChanceBonus : 0f));
            bool crit = UnityEngine.Random.value < critChance;
            int offense = WeaponBasicAttackDynamics.ResolveOffenseStat(u, el, magic);
            float pY = attFeet.y;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            string skillTag = special ? skill.SkillId : null;
            int dmg;
            WetElementalModifierResult wetMod = WetElementalModifierResult.Neutral;
            if (e.IsBoss)
            {
                if (e.Boss.Brain.IsVanishedInSpecial) return;
                var bu = EnemyStatus(e, false);
                bool isMag = magic || el != ElementType.Physical;
                float defMult = bu != null
                    ? (isMag ? MapStatusRules.MagicDefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss)
                             : MapStatusRules.DefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss))
                    : 1f;
                int effDef = Mathf.Max(0, Mathf.RoundToInt(e.Boss.Brain.DefensePower * defMult));
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(u.Level, e.Boss.Brain.Level, offense, effDef, crit, arcMult, power);
                raw = WetEnvironmentElementalRules.ApplyToDamage(raw, el, skillTag, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                dmg = e.Boss.Brain.TakeDamage(raw, pY, eY, ResolveCompanionBossZone(attackerBody));
                e.Hp = e.Boss.Brain.CurrentHp;
            }
            else
            {
                float h = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(pY, eY);
                dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(u.Level, e.Level, offense, e.Def, crit, h * arcMult, power);
                dmg = WetEnvironmentElementalRules.ApplyToDamage(dmg, el, skillTag, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                if (!TryApplyJackpotEnemyDamage(e, dmg, crit))
                {
                    if (TryArmedDefend(e, attPos, ref dmg))
                    {
                        if (special && !areaSplash)
                            ApplyCompanionSkillArea(u, attackerBody, e, skill, profile, threatId);
                        return;
                    }
                    if (e.IsStrategicMiniBoss)
                        ApplyStrategicMiniBossDamageMitigation(e, ref dmg, crit, special);
                    e.Hp = Mathf.Max(0, e.Hp - dmg);
                    if (e.IsStrategicMiniBoss && e.Hp > 0)
                        TryApplyStrategicMiniBossReflect(e, dmg, attackerIsPartner: !isExtraAlly, element: el, attackerIsExtraAlly: isExtraAlly);
                }
            }
            if (!e.IsBoss && e.Hp > 0)
            {
                if (e.AttackImpactTimer < 0f) e.Anim?.TriggerTimedHitReact(attPos);
                e.Crab?.PlayHit();
                e.Wolf?.PlayHit();
                e.CustomAnim?.PlayHit();
            }
            var attackerKind = isExtraAlly ? EnemyPriorityTargetKind.ExtraAlly : EnemyPriorityTargetKind.Partner;
            RegisterEnemyDamageAggro(e, attackerKind, attPos, dmg, threatId);
            if (dmg > 0 && e == _headerShownEnemy && _targetHeader != null)
                _targetHeader.TriggerHitFeedback(dmg, crit);
            Vector3 popAt = ep + Vector3.up * Mathf.Min(e.Height, 3.2f);
            FloatingDamageNumberSystem.Spawn(popAt, dmg,
                FloatingDamageNumberSystem.ResolveKindFromHit(skillTag, el, magic), crit, attackArc: arc);
            if (wetMod.IsModified && !string.IsNullOrEmpty(wetMod.ShortTagPt))
                FloatingDamageNumberSystem.Spawn(popAt + Vector3.up * 1.15f, 0,
                    wetMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                    false, false, wetMod.ShortTagPt);
            if (special && !areaSplash)
            {
                OnSkillImpactFeedback(skill.SkillId, SkillDeliveryType.Single, ep, 0f);
                ApplyCompanionSkillArea(u, attackerBody, e, skill, profile, threatId);
            }
            if (e.Hp <= 0) OnEnemyKilled(e, u);
        }

        private void PlayCompanionSkillVfx(ClassSkillBarSlotData skill, Transform body, WorldEnemy e)
        {
            Vector3 caster = body.position + Vector3.up * 1.0f;
            Vector3 aim = EnemyPos(e) + Vector3.up * Mathf.Clamp(e.Height * 0.55f, 0.85f, 2.4f);
            AetherMagicArtEffect3DController.PlaySkillEffect(skill.SkillId, caster, aim, this);
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(skill.SkillId, body.position, EnemyPos(e), e.IsBoss ? _bossGroundY : e.GroundY);
        }

        private const string PartnerThreatId = "partner";
        private const string ExtraAllyThreatId = "extra_ally";

        /// <summary>Skills de área do parceiro/3º membro: mesmo alcance/raio da skill (SkillDeliveryRules), com checagem de alvo válido e LOS.</summary>
        private void ApplyCompanionSkillArea(CombatUnitState u, Transform body, WorldEnemy primary, ClassSkillBarSlotData skill, WeaponBasicAttackProfile profile, string threatId)
        {
            var d = SkillDeliveryRules.ForSlot(skill);
            bool area = skill.IsAreaOfEffect || (d != null && d.RadiusMeters > 0f && d.Type != SkillDeliveryType.Single && d.Type != SkillDeliveryType.BlinkStrike);
            if (!area) return;
            float radius = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 3f;
            bool selfCentered = d != null && d.Type == SkillDeliveryType.AreaAroundSelf;
            Vector3 c = selfCentered ? body.position : EnemyPos(primary);
            bool isExtraAlly = string.Equals(threatId, ExtraAllyThreatId, System.StringComparison.Ordinal);
            float footOff = _scene != null ? (isExtraAlly ? _scene.ExtraAllyFootOffsetY : _scene.PartnerFootOffsetY) : 0f;
            Vector3 cGround = selfCentered
                ? new Vector3(body.position.x, body.position.y - footOff, body.position.z)
                : GroundAt(primary);
            Transform ignoreSrc = selfCentered ? body : primary.T;
            var hits = new List<WorldEnemy>();
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (e == null || e == primary || !IsTargetable(e) || (e.IsBoss && !_bossEngaged)) continue;
                if (FlatDist(c, EnemyPos(e)) > radius + TargetBodyRadius(e)) continue;
                if (!HasClearAttackLineOfSight(cGround, GroundAt(e), ignoreSrc, e.T)) continue;
                hits.Add(e);
            }
            foreach (var e in hits) ApplyCompanionHit(u, body, e, skill, profile, radius + 2f, threatId, areaSplash: true);
            if (d != null) OnSkillImpactFeedback(skill.SkillId, d.Type, c, d.VisualRadiusMeters);
        }
    }
}
