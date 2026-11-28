using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Rodada 2 das skills no mapa:
    /// - Multi-golpe / multi-disparo / cometas / canalização: o dano TOTAL de cada alvo é calculado UMA vez
    ///   (mesma fórmula do PerformHeroStrike: crítico, arco e altura sorteados uma vez) e repartido em partes
    ///   inteiras que somam exatamente esse total (SkillHitRules.SplitTotal). Golpe que erra (alvo saiu) só perde a parte.
    /// - Ricochete: cada alvo da corrente recebe a fórmula inteira (mesma regra dos alvos de uma área).
    /// - Status em tempo real (CODEX §4.3, turno = 4 s): Haste/Regen/Protect/Shell no grupo, Poison/Slow/Stun/Stop/
    ///   Sleep/Immobilize/Disable/Doom nos inimigos comuns (chefe fica de fora até o Mayke decidir).
    /// - Efeitos em camadas (SkillWorldVfx) no impacto, projétil, telegraph, ricochete e feixe canalizado.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        /// <summary>Ricochete: (id, de, para).</summary>
        public event Action<string, Vector3, Vector3> SkillChainJump;
        /// <summary>Tick de canalização: (id, origem, fim do feixe).</summary>
        public event Action<string, Vector3, Vector3> SkillChannelTick;
        /// <summary>Status aplicado: (id da skill, status, posição).</summary>
        public event Action<string, StatusEffectType, Vector3> SkillStatusApplied;

        // Ritmo visual (apresentação; não muda o dano total)
        private const float MultiHitSpacingSeconds = 0.11f;
        private const float MultiShotSpacingSeconds = 0.12f;
        private const float CometSpacingSeconds = 0.16f;
        private const float ChannelTickSeconds = 0.2f;
        private const int ChannelTicks = 5;
        private const float ChainJumpDelaySeconds = 0.08f;
        private const float PartyStatusRadiusMeters = 10f; // mesmo raio da cura do parceiro (ApplySupportSkill)

        private sealed class DamageSplit
        {
            public int[] Parts;
            public bool Crit;
            public RelativeArc Arc;
        }

        private sealed class CastLedger
        {
            public ClassSkillBarSlotData Slot;
            public int PartCount;
            public readonly Dictionary<WorldEnemy, DamageSplit> Splits = new Dictionary<WorldEnemy, DamageSplit>();
        }

        private CastLedger _partLedger;
        private int _partIndex = -1;
        private readonly Dictionary<string, ClassSkillBarSlotData> _castSlots = new Dictionary<string, ClassSkillBarSlotData>();
        private readonly Dictionary<WorldEnemy, CombatUnitState> _enemyStatus = new Dictionary<WorldEnemy, CombatUnitState>();
        private readonly Dictionary<WorldEnemy, float> _enemyBaseSpeed = new Dictionary<WorldEnemy, float>();
        private readonly List<WorldEnemy> _statusKeys = new List<WorldEnemy>();
        private readonly List<int> _chainOrder = new List<int>();
        private bool _dodgeFromPad;

        // ===================== Registro do cast =====================
        /// <summary>Guarda o slot do cast (para o status no acerto) e aplica status positivo de skill ofensiva no grupo.</summary>
        private void RegisterCast(ClassSkillBarSlotData s)
        {
            if (s == null || string.IsNullOrEmpty(s.SkillId)) return;
            _castSlots[s.SkillId] = s;
            var t = s.InflictsStatus;
            if (t != StatusEffectType.None && MapStatusRules.IsPositive(t) && MapStatusRules.IsSupportedOnMap(t))
                ApplyPartyStatus(s.SkillId, t);
        }

        /// <summary>Chamado no ApplySupportSkill: status positivo do registro + "remove debuffs" do texto.</summary>
        private void ApplySupportSkillStatuses(ClassSkillBarSlotData s)
        {
            if (s == null) return;
            var t = s.InflictsStatus;
            if (t != StatusEffectType.None && MapStatusRules.IsPositive(t) && MapStatusRules.IsSupportedOnMap(t))
                ApplyPartyStatus(s.SkillId, t);
            string desc = (s.Description ?? "").ToLowerInvariant();
            if (desc.Contains("remove") && desc.Contains("debuff"))
            {
                RemoveNegativeStatuses(Hero);
                var p = PartnerUnit;
                if (p != null && PartnerInRange()) RemoveNegativeStatuses(p);
            }
        }

        private bool PartnerInRange()
        {
            var p = PartnerUnit;
            return p != null && !p.IsDowned && _scene.PartnerTransform != null
                && Vector3.Distance(_scene.PartnerTransform.position, HeroPos) < PartyStatusRadiusMeters;
        }

        private static void RemoveNegativeStatuses(CombatUnitState u)
        {
            if (u?.Statuses == null) return;
            for (int i = u.Statuses.Count - 1; i >= 0; i--)
                if (!MapStatusRules.IsPositive(u.Statuses[i].Type)) u.Statuses.RemoveAt(i);
        }

        private void ApplyPartyStatus(string skillId, StatusEffectType t)
        {
            float sec = MapStatusRules.ResolveDurationSeconds(skillId, t);
            var hero = Hero;
            if (hero != null)
            {
                MapStatusRules.ApplyOrRefresh(hero.Statuses, t, sec);
                BindStatusVfx(_scene.HeroTransform, hero);
                StatusPopup(_scene.HeroTransform != null ? _scene.HeroTransform.position : HeroPos, t, 2.0f);
                SkillStatusApplied?.Invoke(skillId, t, HeroPos);
            }
            var p = PartnerUnit;
            if (p != null && PartnerInRange())
            {
                MapStatusRules.ApplyOrRefresh(p.Statuses, t, sec);
                BindStatusVfx(_scene.PartnerTransform, p);
                StatusPopup(_scene.PartnerTransform.position, t, 2.0f);
            }
        }

        private static void BindStatusVfx(Transform t, CombatUnitState u)
        {
            if (t == null || u == null || !Application.isPlaying) return;
            var c = t.GetComponent<AetherStatusVfx3DController>();
            if (c == null) c = t.gameObject.AddComponent<AetherStatusVfx3DController>();
            c.BindUnit(u);
        }

        private static void StatusPopup(Vector3 at, StatusEffectType t, float height)
            => FloatingDamageNumberSystem.Spawn(at + Vector3.up * height, 0, DamagePopupKind.Status, false, false, t.ToString());

        /// <summary>Morte do herói: status do grupo não atravessam o respawn; contexto de partes zerado.</summary>
        private void ResetSkillEffectsOnHeroDeath()
        {
            Hero?.Statuses?.Clear();
            PartnerUnit?.Statuses?.Clear();
            _partLedger = null;
            _partIndex = -1;
            _dodgeFromPad = false;
        }

        // ===================== Status nos inimigos =====================
        private CombatUnitState EnemyStatus(WorldEnemy e, bool create)
        {
            if (e == null) return null;
            if (_enemyStatus.TryGetValue(e, out var u)) return u;
            if (!create) return null;
            u = new CombatUnitState { UnitId = e.Id, Name = e.Name };
            _enemyStatus[e] = u;
            if (!_enemyBaseSpeed.ContainsKey(e)) _enemyBaseSpeed[e] = e.MoveSpeed;
            BindStatusVfx(e.T, u);
            return u;
        }

        /// <summary>Status negativo do registro da skill no inimigo atingido (uma vez por cast e por alvo).</summary>
        private void ApplyOffensiveStatus(string skillId, WorldEnemy e)
        {
            if (string.IsNullOrEmpty(skillId) || e == null || e.IsBoss || !IsAlive(e)) return; // chefe: pergunta pendente ao Mayke
            if (!_castSlots.TryGetValue(skillId, out var s)) return;
            var t = s.InflictsStatus;
            if (t == StatusEffectType.None || MapStatusRules.IsPositive(t) || !MapStatusRules.IsSupportedOnMap(t)) return;
            var u = EnemyStatus(e, true);
            MapStatusRules.ApplyOrRefresh(u.Statuses, t, MapStatusRules.ResolveDurationSeconds(skillId, t));
            if (!MapStatusRules.CanAct(u.Statuses)) e.AttackImpactTimer = -1f; // golpe telegrafado é cancelado
            StatusPopup(EnemyPos(e), t, Mathf.Min(e.Height, 3.2f) + 0.9f);
            SkillStatusApplied?.Invoke(skillId, t, EnemyPos(e));
        }

        /// <summary>Sleep acorda com dano físico (CODEX §4.3).</summary>
        private void WakeOnPhysicalHit(WorldEnemy e, ElementType element)
        {
            if (element != ElementType.Physical) return;
            var u = EnemyStatus(e, false);
            if (u != null) MapStatusRules.BreakSleepOnPhysicalHit(u.Statuses);
        }

        /// <summary>Gancho do PerformHeroStrike (todo acerto do herói).</summary>
        private void OnHeroStrikeLanded(WorldEnemy e, bool isSkill, ElementType element, string tag, Vector3 ep)
        {
            WakeOnPhysicalHit(e, isSkill ? element : ElementType.Physical);
            if (!isSkill) return;
            ApplyOffensiveStatus(tag, e);
            OnSingleTargetSkillLanded(tag, ep);
        }

        /// <summary>Gancho do ApplyDamageToParty: Protect -33% (ataques dos monstros do mapa são físicos).</summary>
        private int ModifyIncomingPartyDamage(CombatUnitState unit, int dmg)
        {
            if (unit == null || dmg <= 0) return dmg;
            float m = MapStatusRules.IncomingDamageMultiplier(unit.Statuses, true);
            return m < 0.999f ? Mathf.Max(1, Mathf.RoundToInt(dmg * m)) : dmg;
        }

        private float SkillPowerAgainst(ClassSkillBarSlotData s, WorldEnemy e)
        {
            float power = s.PowerMultiplier;
            if (!SkillHitRules.DoublesVsSlowOrStop(s.Description)) return power;
            var u = EnemyStatus(e, false);
            if (u != null && (MapStatusRules.Has(u.Statuses, StatusEffectType.Slow) || MapStatusRules.Has(u.Statuses, StatusEffectType.Stop)))
                return power * 2f; // "DOBRA o dano (2.0x) em alvos sob Slow ou Stop"
            return power;
        }

        /// <summary>Tick dos status (antes do TickEnemies): DoT/regen por turno, Doom, CC nos inimigos, Haste no herói.</summary>
        private void TickMapStatuses(float dt)
        {
            var hero = Hero;
            TickPartyStatus(hero, _scene.HeroTransform, dt);
            TickPartyStatus(PartnerUnit, _scene.PartnerTransform, dt);
            if (hero != null)
            {
                float hm = MapStatusRules.ActionSpeedMultiplier(hero.Statuses);
                if (hm > 1f) _basicCd = Mathf.Max(0f, _basicCd - dt * (hm - 1f)); // Haste: +50% cadência do ataque básico
            }

            _statusKeys.Clear();
            foreach (var kv in _enemyStatus) _statusKeys.Add(kv.Key);
            foreach (var e in _statusKeys)
            {
                var u = _enemyStatus[e];
                if (!IsAlive(e))
                {
                    u.Statuses.Clear();
                    RestoreEnemySpeed(e);
                    _enemyStatus.Remove(e);
                    continue;
                }
                var r = MapStatusRules.Tick(u.Statuses, dt, e.MaxHp);
                if (r.Damage > 0)
                {
                    int d = Mathf.Min(e.Hp, r.Damage);
                    e.Hp = Mathf.Max(0, e.Hp - r.Damage);
                    e.ShowBarTimer = 4f;
                    e.Enmity.AddEnmity(HeroUnitId, d * 0.45f, d * 1.10f);
                    FloatingDamageNumberSystem.Spawn(EnemyPos(e) + Vector3.up * Mathf.Min(e.Height, 3.2f), r.Damage, DamagePopupKind.Poison, false);
                    if (e.Hp <= 0) { u.Statuses.Clear(); RestoreEnemySpeed(e); _enemyStatus.Remove(e); OnEnemyKilled(e); continue; }
                }
                if (r.DoomKnockout)
                {
                    StatusPopup(EnemyPos(e), StatusEffectType.Doom, Mathf.Min(e.Height, 3.2f) + 0.9f);
                    e.Hp = 0;
                    u.Statuses.Clear(); RestoreEnemySpeed(e); _enemyStatus.Remove(e);
                    OnEnemyKilled(e);
                    continue;
                }
                ApplyEnemyCrowdControl(e, u, dt);
                if (u.Statuses.Count == 0) { RestoreEnemySpeed(e); _enemyStatus.Remove(e); }
            }
        }

        private void TickPartyStatus(CombatUnitState u, Transform t, float dt)
        {
            if (u?.Statuses == null || u.Statuses.Count == 0) return;
            if (u.IsDowned || u.CurrentHp <= 0) { u.Statuses.Clear(); return; }
            var r = MapStatusRules.Tick(u.Statuses, dt, u.MaxHp);
            if (r.Heal > 0 && u.CurrentHp < u.MaxHp) HealUnit(u, r.Heal, t);
        }

        private void ApplyEnemyCrowdControl(WorldEnemy e, CombatUnitState u, float dt)
        {
            if (!_enemyBaseSpeed.TryGetValue(e, out float baseSpeed)) { baseSpeed = e.MoveSpeed; _enemyBaseSpeed[e] = baseSpeed; }
            e.MoveSpeed = baseSpeed * MapStatusRules.MoveSpeedMultiplier(u.Statuses);
            if (!MapStatusRules.CanAct(u.Statuses))
            {
                e.AttackCd = Mathf.Max(e.AttackCd, dt * 2f + 0.01f); // não inicia golpe
                e.AttackImpactTimer = -1f;
                return;
            }
            float am = MapStatusRules.ActionSpeedMultiplier(u.Statuses);
            if (am < 1f && e.State == EnemyState.Attack && e.AttackImpactTimer < 0f)
                e.AttackCd += dt * (1f - am); // Slow: recarga do golpe anda na metade da velocidade
        }

        /// <summary>Respawn: nasce sem status antigo (Slow/Doom/Poison) e com a velocidade-base.</summary>
        private void ClearEnemyMapStatus(WorldEnemy e)
        {
            if (e == null) return;
            if (_enemyStatus.TryGetValue(e, out var u)) { u.Statuses.Clear(); _enemyStatus.Remove(e); }
            RestoreEnemySpeed(e);
        }

        private void RestoreEnemySpeed(WorldEnemy e)
        {
            if (_enemyBaseSpeed.TryGetValue(e, out float s)) { e.MoveSpeed = s; _enemyBaseSpeed.Remove(e); }
        }

        // ===================== Dano repartido (multi-golpe / canalização / cometas / multi-disparo) =====================
        private static CastLedger NewLedger(ClassSkillBarSlotData s, int parts)
            => new CastLedger { Slot = s, PartCount = Math.Max(1, parts) };

        /// <summary>Roda uma resolução (área/cone/linha) aplicando só a parte k do total de cada alvo.</summary>
        private void WithPart(CastLedger ledger, int k, Action resolve)
        {
            var prevL = _partLedger; int prevK = _partIndex;
            _partLedger = ledger; _partIndex = k;
            try { resolve(); }
            finally { _partLedger = prevL; _partIndex = prevK; }
        }

        private bool IsNonFinalPart => _partLedger != null && _partIndex >= 0 && _partIndex < _partLedger.PartCount - 1;

        /// <summary>Total do alvo pela fórmula documentada (igual ao PerformHeroStrike), sorteado uma vez por cast.</summary>
        private int ComputeSkillTotalDamage(WorldEnemy e, float power, out bool crit, out RelativeArc arc)
        {
            var hero = Hero;
            Vector3 hp = HeroPos;
            Vector3 ep = EnemyPos(e);
            float heroY = _scene.CurrentHeroGroundY;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(heroY, eY);
            arc = TacticalTerrainRules.ComputeArc(hp.x, hp.z, ep.x, ep.z, e.T != null ? e.T.eulerAngles.y : 0f);
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, 0, Session.Rng);
            crit = UnityEngine.Random.value < (arc == RelativeArc.Back ? 0.32f : 0.22f);
            if (e.IsBoss)
            {
                var brain = e.Boss.Brain;
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, brain.Level, hero.BaseAtk, brain.DefensePower, crit, arcMult, power);
                return Math.Max(1, (int)Math.Round(raw * heightMult)); // mesma conta do Brain.TakeDamage
            }
            return CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, e.Level, hero.BaseAtk, e.Def, crit, heightMult * arcMult, power);
        }

        private void ApplyLedgerPart(CastLedger L, WorldEnemy e, int k)
        {
            if (L == null || k < 0 || k >= L.PartCount || !IsAlive(e) || _heroDeathTimer > 0f) return;
            if (e.IsBoss && (e.Boss == null || e.Boss.Brain == null || e.Boss.Brain.IsVanishedInSpecial)) return;
            if (!L.Splits.TryGetValue(e, out var sp))
            {
                int total = ComputeSkillTotalDamage(e, SkillPowerAgainst(L.Slot, e), out bool crit, out RelativeArc arc);
                sp = new DamageSplit { Parts = SkillHitRules.SplitTotal(total, L.PartCount), Crit = crit, Arc = arc };
                L.Splits[e] = sp;
                WakeOnPhysicalHit(e, L.Slot.Element);
                ApplyOffensiveStatus(L.Slot.SkillId, e);
            }
            ApplyHeroDamagePart(e, sp.Parts[k], sp.Crit, sp.Arc, L.Slot.Element, k == L.PartCount - 1, L.Slot.SkillId, k);
        }

        /// <summary>Aplica uma parte já calculada (sem novo sorteio). Chefe: TakeDamage(parte, 0, 0) = parte exata.</summary>
        private void ApplyHeroDamagePart(WorldEnemy e, int amount, bool crit, RelativeArc arc, ElementType element, bool last, string tag, int k)
        {
            if (amount <= 0 || !IsAlive(e)) return;
            Vector3 hp = HeroPos;
            Vector3 ep = EnemyPos(e);
            int dealt;
            if (e.IsBoss)
            {
                var brain = e.Boss.Brain;
                dealt = brain.TakeDamage(amount, 0f, 0f); // altura já está no total
                e.Hp = brain.CurrentHp;
                _bossEngaged = true;
            }
            else
            {
                dealt = amount;
                e.Hp = Mathf.Max(0, e.Hp - dealt);
                if (e.Hp > 0)
                {
                    if (e.AttackImpactTimer < 0f) e.Anim?.TriggerTimedHitReact(hp);
                    if (last)
                    {
                        float push = 0.42f + (crit ? 0.15f : 0f);
                        if (e.Rank == MonsterCombatRank.General) push *= 0.5f;
                        Vector3 away = new Vector3(ep.x - hp.x, 0f, ep.z - hp.z);
                        if (away.sqrMagnitude > 0.0001f) e.Knockback += away.normalized * push;
                    }
                }
            }
            float stop = last ? (crit ? HitStopCrit : HitStopFinisher) : HitStopNormal;
            _pendingHits.Add(new PendingHit { Timer = 0.032f, Apply = () => HD2DCameraRig.TriggerGlobalHitStop(stop) });

            e.ShowBarTimer = 4f;
            e.Enmity.AddEnmity(HeroUnitId, dealt * 0.45f, dealt * 1.10f);
            if (!e.IsBoss && e.State == EnemyState.Idle) { e.State = EnemyState.Chase; e.RepathTimer = 0f; }

            Vector3 popAt = ep + Vector3.up * (Mathf.Min(e.Height, 3.2f) + 0.18f * (k % 4));
            FloatingDamageNumberSystem.Spawn(popAt, dealt, ElementToPopup(element), crit);
            if (last)
            {
                string arcTag = TacticalTerrainRules.ArcLabel(arc);
                if (!string.IsNullOrEmpty(arcTag))
                    FloatingDamageNumberSystem.Spawn(popAt + Vector3.up * 0.6f, 0, DamagePopupKind.Status, false, false, arcTag);
            }
            VisceralCombatImpactController.PlayStaggeredHitSequence(ep, hp, element, crit, spawnBlood: !e.IsBoss, intensity: last ? 1.25f : 0.85f);
            HeroStrikeImpact?.Invoke(tag ?? "skill", ep, crit);
            if (e.Hp <= 0) OnEnemyKilled(e);
        }

        // ===================== Alvo único com N golpes ("3 cortes", "4 golpes"...) =====================
        private void StartMultiHitSingle(ClassSkillBarSlotData s, WorldEnemy e, int parts, float range)
        {
            Vector3 tp = EnemyPos(e);
            float impact = PlaySkillGesture(s.SkillId, tp);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            _scene.HeroWeapon?.TriggerWeaponSwingTrail(impact + parts * MultiHitSpacingSeconds + 0.2f, spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1.0f), 1.35f);
            var L = NewLedger(s, parts);
            var target = e;
            var slot = s;
            float reach = range + (e.IsBoss ? BossBodyExtra : 0f) + WhiffExtraMeters;
            for (int k = 0; k < parts; k++)
            {
                int kk = k;
                bool last = k == parts - 1;
                _pendingHits.Add(new PendingHit
                {
                    Timer = impact + k * MultiHitSpacingSeconds,
                    Apply = () =>
                    {
                        if (!IsAlive(target) || _heroDeathTimer > 0f) return;
                        if (FlatDist(HeroPos, EnemyPos(target)) > reach) return; // golpe no ar: só essa parte se perde
                        ApplyLedgerPart(L, target, kk);
                        Vector3 at = EnemyPos(target);
                        if (last) OnSkillImpactFeedback(slot.SkillId, SkillDeliveryType.Single, at, 0f);
                        else PlaySkillImpactVfx(slot.SkillId, SkillDeliveryType.Single, at, 0f, 0.6f);
                    }
                });
            }
        }

        // ===================== Área com N impactos ("6 cometas") =====================
        private void ApplyAreaSkillWaves(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 center)
        {
            int n = SkillHitRules.ParseExactHitCount(s.Description);
            if (n <= 1) { ApplyAreaSkill(s, d, center); return; }
            var L = NewLedger(s, n);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            Color c1 = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            Color c2 = spec != null ? spec.SecondaryColor : Color.white;
            for (int k = 0; k < n; k++)
            {
                int kk = k;
                // pontos de queda espalhados na área (ângulo áureo) — o dano de cada onda vale para toda a área
                float a = kk * 2.39996f, rr = d.RadiusMeters * 0.7f * Mathf.Sqrt((kk + 0.5f) / n);
                Vector3 drop = center + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                _pendingHits.Add(new PendingHit
                {
                    Timer = k * CometSpacingSeconds,
                    Apply = () =>
                    {
                        if (_heroDeathTimer > 0f) return;
                        SkillWorldVfx.Impact(drop + Vector3.up * 0.3f, center.y, c1, c2, spec != null ? spec.Scale * 0.8f : 0.8f, d.RadiusMeters * 0.45f, 0.8f);
                        WithPart(L, kk, () => ApplyAreaSkill(s, d, center));
                    }
                });
            }
        }

        // ===================== Feixe contínuo canalizado =====================
        private void StartChannelBeam(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 dir)
        {
            if (_heroDeathTimer > 0f) return;
            Vector3 hp = HeroPos;
            Vector3 o = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(o, dir, d.RangeMeters, SkillDeliveryRules.GridProbeStepMeters, GridCanMove);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            Color c1 = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            var beam = SkillWorldVfx.ChannelBeam(o + Vector3.up * 1.1f, end + Vector3.up * 1.1f, c1, Mathf.Max(0.25f, d.HalfWidthMeters * 1.2f));
            if (beam != null) beam.Lifetime = ChannelTicks * ChannelTickSeconds + 0.6f; // rede de segurança (morte/fila limpa)
            _scene.HeroInputLockSeconds = Mathf.Max(_scene.HeroInputLockSeconds, ChannelTicks * ChannelTickSeconds);
            var L = NewLedger(s, ChannelTicks);
            for (int k = 0; k < ChannelTicks; k++)
            {
                int kk = k;
                bool last = k == ChannelTicks - 1;
                _pendingHits.Add(new PendingHit
                {
                    Timer = k * ChannelTickSeconds,
                    Apply = () =>
                    {
                        if (_heroDeathTimer > 0f) { if (beam != null) beam.Stop(); return; }
                        WithPart(L, kk, () => ApplyLineSkill(s, d, dir));
                        SkillChannelTick?.Invoke(s.SkillId, o, end);
                        if (last && beam != null) beam.Lifetime = beam.Age + 0.12f;
                    }
                });
            }
        }

        // ===================== Projétil que acertou (ricochete / parte de rajada) =====================
        private void ResolveProjectileHitSingle(SkillProjectile p, WorldEnemy e, int hitIdx, Vector3 at)
        {
            if (_heroDeathTimer > 0f) return;
            if (p.Ledger != null)
            {
                ApplyLedgerPart(p.Ledger, e, p.Part);
                if (p.Part == p.Ledger.PartCount - 1) OnSkillImpactFeedback(p.Slot.SkillId, SkillDeliveryType.Projectile, at, 0f);
                else PlaySkillImpactVfx(p.Slot.SkillId, SkillDeliveryType.Projectile, at, 0f, 0.7f);
                return;
            }
            var slot = p.Slot;
            int chain = SkillHitRules.ParseChainTargets(slot.Description);
            List<WorldEnemy> order = null;
            if (chain > 1)
            {
                SkillHitRules.ResolveChain(hitIdx, chain, SkillHitRules.ChainJumpRadiusMeters, _skillPos, GridLineClear, _chainOrder);
                order = new List<WorldEnemy>(_chainOrder.Count);
                foreach (int i in _chainOrder) order.Add(_skillCands[i]);
            }
            _suppressSkillFeedback = true;
            try { PerformHeroStrike(e, SkillPowerAgainst(slot, e), true, slot.Element, false, slot.SkillId); }
            finally { _suppressSkillFeedback = false; }
            OnSkillImpactFeedback(slot.SkillId, SkillDeliveryType.Projectile, at, 0f);
            if (order == null) return;

            var spec = CharacterActionProfileCatalog.GetSkillChoreography(slot.SkillId);
            Color c1 = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            for (int j = 1; j < order.Count; j++)
            {
                var src = order[j - 1];
                var dst = order[j];
                Vector3 fromFallback = j == 1 ? at : GroundAt(src);
                _pendingHits.Add(new PendingHit
                {
                    Timer = j * ChainJumpDelaySeconds,
                    Apply = () =>
                    {
                        if (_heroDeathTimer > 0f || !IsAlive(dst)) return;
                        Vector3 a = (IsAlive(src) ? EnemyPos(src) : fromFallback) + Vector3.up * 1.1f;
                        Vector3 b = EnemyPos(dst) + Vector3.up * 1.1f;
                        SkillWorldVfx.ChainArc(a, b, c1);
                        SkillChainJump?.Invoke(slot.SkillId, a, b);
                        _suppressSkillFeedback = true;
                        try { PerformHeroStrike(dst, SkillPowerAgainst(slot, dst), true, slot.Element, false, slot.SkillId); }
                        finally { _suppressSkillFeedback = false; }
                    }
                });
            }
        }

        // ===================== Efeitos em camadas =====================
        private static void SkillColors(string skillId, out Color primary, out Color secondary, out float scale)
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            primary = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            secondary = spec != null ? spec.SecondaryColor : Color.white;
            scale = spec != null ? spec.Scale : 1f;
        }

        /// <summary>Impacto: explosão + anel no chão + faíscas (+ distorção nos grandes) e, no golpe final, o efeito próprio da skill (VfxPattern).</summary>
        private void PlaySkillImpactVfx(string skillId, SkillDeliveryType type, Vector3 pos, float radius, float intensity)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(skillId)) return;
            SkillColors(skillId, out Color c1, out Color c2, out float scale);
            // feixe: impacto no meio sem anel gigante; cone: anel menor que o alcance
            if (type == SkillDeliveryType.LineBeam) radius = 0f;
            else if (type == SkillDeliveryType.Cone) radius *= 0.6f;
            float groundY = pos.y;
            Vector3 at = pos + Vector3.up * (radius > 0f ? 0.3f : 1.0f);
            SkillWorldVfx.Impact(at, groundY, c1, c2, scale, radius, intensity);
            if (intensity >= 1f && type != SkillDeliveryType.Projectile)
            {
                var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
                if (spec != null) AetherMagicArtEffect3DController.SpawnNow(spec, HeroPos + Vector3.up * 1.2f, pos + Vector3.up * 0.8f);
            }
        }

        private void PlayGroundTelegraphVfx(string skillId, Vector3 center, float radius, float seconds)
        {
            if (!Application.isPlaying) return;
            SkillColors(skillId, out Color c1, out Color c2, out _);
            SkillWorldVfx.GroundTelegraph(center, radius, c1, c2, seconds);
        }

        private GameObject SpawnProjectileVfx(string skillId, Vector3 pos, Vector3 dir)
        {
            SkillColors(skillId, out Color c1, out Color c2, out float scale);
            return SkillWorldVfx.SpawnProjectile(pos, dir, c1, c2, scale);
        }

        // ===================== Esquiva no controle (RT, mesma regra do Shift) =====================
        /// <summary>RT apertado neste frame (em combate vira esquiva; fora de combate continua sendo correr).</summary>
        private bool PadDodgePressed()
        {
            var gp = UnityEngine.InputSystem.Gamepad.current;
            return gp != null && gp.rightTrigger.wasPressedThisFrame;
        }

        /// <summary>Direção da esquiva pelo analógico esquerdo, relativa à câmera.</summary>
        private bool TryPadDodgeDirection(out Vector3 dir)
        {
            dir = Vector3.zero;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            if (gp == null) return false;
            Vector2 st = gp.leftStick.ReadValue();
            if (st.sqrMagnitude < 0.09f) return false;
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 r = cam != null ? cam.transform.right : Vector3.right;
            f.y = 0f; r.y = 0f;
            if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
            if (r.sqrMagnitude < 0.0001f) r = Vector3.right;
            dir = f.normalized * st.y + r.normalized * st.x;
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f;
        }
    }
}
