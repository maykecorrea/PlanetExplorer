using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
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
        private const string PartnerSkillId = "leg_orl_solar_cleave"; // Corte Solar Supremo (AetherChroniclesCatalog)
        private const float PartnerSkillDamageMult = 1.8f;
        private readonly List<PartnerTargetCandidate> _partnerCandidates = new List<PartnerTargetCandidate>();
        private readonly List<WorldEnemy> _partnerCandidateEnemies = new List<WorldEnemy>();
        private float _partnerSkillCd;
        private float _partnerPotionCd;
        private WorldEnemy _partnerTarget;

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

        /// <summary>Alvo atual escolhido pela IA do parceiro (null = só acompanhando).</summary>
        private WorldEnemy SelectPartnerTarget(Vector3 partnerPos)
        {
            var s = PartnerAi ?? new PartnerAiSettings();
            if (s.Mode == PartnerAiMode.Follow) return null;
            _partnerCandidates.Clear();
            _partnerCandidateEnemies.Clear();
            Vector3 heroPos = HeroPos;
            var partner = PartnerUnit;
            bool partnerOk = partner != null && !partner.IsDowned && partner.CurrentHp > 0;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || (e.IsBoss && !_bossEngaged)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                string top = engaged ? e.Enmity.GetTopHateUnitId(id => id == HeroUnitId || (id == PartnerUnitId && partnerOk)) : null;
                Vector3 ep = EnemyPos(e);
                _partnerCandidates.Add(new PartnerTargetCandidate
                {
                    Index = _partnerCandidateEnemies.Count,
                    Alive = true,
                    IsBoss = e.IsBoss,
                    IsHeroTarget = e == _target,
                    ThreatensParty = engaged && (top == HeroUnitId || top == PartnerUnitId || e.AttackOnPartner),
                    AttackingPartner = engaged && (top == PartnerUnitId || e.AttackOnPartner),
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
        /// Para o seguir do parceiro (PartyCompanionDirector): se a IA quer lutar, devolve onde ficar (perto do alvo).
        /// Falso = acompanhar o herói.
        /// </summary>
        public bool TryGetPartnerCombatGoal(Vector3 partnerPos, out Vector3 goal, out float stopDistance)
        {
            goal = partnerPos;
            stopDistance = 0f;
            var p = PartnerUnit;
            if (_scene == null || p == null || p.IsDowned || p.CurrentHp <= 0) { _partnerTarget = null; return false; }
            // Gênese: herói preso = corre para cortar as raízes; pinça regenerando = vai ao ponto fraco
            if (TryGetGenesisPartnerGoal(partnerPos, out goal, out stopDistance)) { _partnerTarget = SelectPartnerTarget(partnerPos); return true; }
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
            float ring = (_partnerTarget.IsBoss ? PartnerAiRules.BossMeleeRangeMeters : PartnerAiRules.MeleeRangeMeters) - 1.0f;
            Vector3 flank = (Quaternion.AngleAxis(75f * sign, Vector3.up) * toHero).normalized;
            goal = new Vector3(ep.x + flank.x * ring, ep.y, ep.z + flank.z * ring);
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
        /// limpa casts pendentes antigos, alinha os níveis de curva e inverte a trava visual de alvo dos inimigos engajados.
        /// </summary>
        public void OnPartyLeaderSwapped()
        {
            _queuedSlot = -1;
            _queuedSupport = null;
            _bufferedAttack = false;
            _basicCd = 0f;
            _partnerTarget = null;
            _partnerAttackTimer = Mathf.Min(_partnerAttackTimer, 0.35f);

            if (Hero != null) _appliedCurveLevel = Hero.Level;
            if (PartnerUnit != null) _appliedPartnerCurveLevel = PartnerUnit.Level;

            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (e == null || !IsAlive(e)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                if (engaged)
                    e.AttackOnPartner = !e.AttackOnPartner;
            }
        }

        private static ArcanaSkillEntry _partnerSkillDef;
        private static ArcanaSkillEntry PartnerSkillDef
        {
            get
            {
                if (_partnerSkillDef != null) return _partnerSkillDef;
                var leg = AetherChroniclesCatalog.GetLegendary(PartyCompanionIds.ValeriusLegendaryId);
                if (leg?.UniqueSkills != null)
                    foreach (var sk in leg.UniqueSkills) if (sk.Id == PartnerSkillId) { _partnerSkillDef = sk; break; }
                return _partnerSkillDef;
            }
        }

        /// <summary>Usa a habilidade agora? (consome MP e põe recarga). Golpe sai com dano ×1,8.</summary>
        private bool TryConsumePartnerSkill(CombatUnitState p, WorldEnemy target)
        {
            var s = PartnerAi ?? new PartnerAiSettings();
            var def = PartnerSkillDef;
            int mpCost = def != null ? def.MpCost : 8;
            if (!PartnerAiRules.ShouldUseSkill(s.Skill, target != null && target.IsBoss, _partnerSkillCd, p.CurrentMp, mpCost)) return false;
            p.CurrentMp -= mpCost;
            _partnerSkillCd = Mathf.Max(PartnerAiRules.SkillCooldownSeconds, def != null ? def.CooldownSeconds : 0f);
            return true;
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
