using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Vfx;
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
            public bool OpenerPending; // lançada com o herói Invisible: só o 1º acerto desta resolução dá dano dobrado (CODEX)
            public readonly Dictionary<WorldEnemy, DamageSplit> Splits = new Dictionary<WorldEnemy, DamageSplit>();
        }

        private CastLedger _partLedger;
        private int _partIndex = -1;
        private readonly Dictionary<string, ClassSkillBarSlotData> _castSlots = new Dictionary<string, ClassSkillBarSlotData>();
        private readonly Dictionary<WorldEnemy, CombatUnitState> _enemyStatus = new Dictionary<WorldEnemy, CombatUnitState>();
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

        /// <summary>
        /// Garante o controlador de ícones/VFX de status no herói/parceiro sempre que houver status ativo.
        /// (Antes só o ApplyPartyStatus ligava o controlador; debuffs vindos de golpes de monstro, poções ou troca de modelo nunca mostravam ícone.)
        /// </summary>
        private static void EnsureStatusVfxBound(Transform t, CombatUnitState u)
        {
            if (t == null || u == null || u.Statuses == null || u.Statuses.Count == 0 || !Application.isPlaying) return;
            var c = t.GetComponent<AetherStatusVfx3DController>();
            if (c == null || !ReferenceEquals(c.BoundUnit, u)) BindStatusVfx(t, u);
        }

        private static void StatusPopup(Vector3 at, StatusEffectType t, float height)
            => FloatingDamageNumberSystem.Spawn(at + Vector3.up * height, 0, FloatingDamageNumberSystem.ResolveKindFromStatus(t), false, false, t.ToString());

        /// <summary>Morte do herói: status do grupo não atravessam o respawn; contexto de partes zerado.</summary>
        private void ResetSkillEffectsOnHeroDeath()
        {
            Hero?.Statuses?.Clear();
            PartnerUnit?.Statuses?.Clear();
            _partLedger = null;
            _partIndex = -1;
            _dodgeFromPad = false;
            ResetClonePathEffectsOnHeroDeath();
        }

        // ===================== Status nos inimigos =====================
        private struct EnemyBaseStats { public float Speed; public int Atk; public int Def; }
        private readonly Dictionary<WorldEnemy, EnemyBaseStats> _enemyBase = new Dictionary<WorldEnemy, EnemyBaseStats>();
        private readonly HashSet<WorldEnemy> _frozenAnim = new HashSet<WorldEnemy>();

        /// <summary>Boss = WorldEnemy.IsBoss; General = MonsterCombatRank.General (mesmos campos que o resto do combate usa).</summary>
        private static StatusTargetRank RankOf(WorldEnemy e)
            => e.IsBoss ? StatusTargetRank.Boss : (e.Rank == MonsterCombatRank.General ? StatusTargetRank.General : StatusTargetRank.Common);

        private CombatUnitState EnemyStatus(WorldEnemy e, bool create)
        {
            if (e == null) return null;
            if (_enemyStatus.TryGetValue(e, out var u)) return u;
            if (!create) return null;
            u = new CombatUnitState { UnitId = e.Id, Name = e.Name };
            _enemyStatus[e] = u;
            if (!_enemyBase.ContainsKey(e)) _enemyBase[e] = new EnemyBaseStats { Speed = e.MoveSpeed, Atk = e.Atk, Def = e.Def };
            BindStatusVfx(e.T, u);
            return u;
        }

        /// <summary>Status negativo do registro da skill no inimigo atingido (uma vez por cast e por alvo), com imunidades/meia duração por patamar.</summary>
        private void ApplyOffensiveStatus(string skillId, WorldEnemy e)
        {
            if (string.IsNullOrEmpty(skillId) || e == null || !IsAlive(e)) return;
            if (!_castSlots.TryGetValue(skillId, out var s)) return;
            var rank = RankOf(e);
            float popH = Mathf.Min(e.Height, 3.2f) + 0.9f;

            // CODEX ora_temporal_collapse: em Stop → +2 turnos (+8 s); senão Stop com a duração base
            if (SkillStatusSpecials.ExtendsStop(skillId))
            {
                float scale = MapStatusRules.RankDurationScale(rank, StatusEffectType.Stop);
                if (scale <= 0f) { StatusPopupText(EnemyPos(e), "Imune", popH); PlanetDiscover.Presentation.Audio.SfxBus.RaiseImmune(EnemyPos(e)); return; }
                var hs = EnemyStatus(e, true);
                MapStatusRules.ExtendOrApplyStop(hs.Statuses, MapStatusRules.ResolveDurationSeconds(skillId, StatusEffectType.Stop) * scale,
                    MapStatusRules.StopExtensionSeconds * scale);
                AfterEnemyStatus(e, hs, StatusEffectType.Stop, skillId, popH);
                return;
            }

            var t = s.InflictsStatus;
            if (t == StatusEffectType.None || MapStatusRules.IsPositive(t) || !MapStatusRules.IsSupportedOnMap(t)) return;
            float seconds = MapStatusRules.ResolveDurationFor(skillId, t, rank);
            var cur = EnemyStatus(e, false);
            // CODEX ora_chrono_dart / ora_time_dilation: quem já estava em Slow vai para Stop
            if (t == StatusEffectType.Slow && cur != null && MapStatusRules.Has(cur.Statuses, StatusEffectType.Slow)
                && SkillStatusSpecials.TryEscalateSlowToStop(skillId, out float stopSec))
            {
                t = StatusEffectType.Stop;
                seconds = stopSec * MapStatusRules.RankDurationScale(rank, StatusEffectType.Stop);
            }
            if (seconds <= 0f) { StatusPopupText(EnemyPos(e), "Imune", popH); PlanetDiscover.Presentation.Audio.SfxBus.RaiseImmune(EnemyPos(e)); return; }
            var u = EnemyStatus(e, true);
            MapStatusRules.ApplyOrRefresh(u.Statuses, t, seconds);
            AfterEnemyStatus(e, u, t, skillId, popH);
        }

        private void AfterEnemyStatus(WorldEnemy e, CombatUnitState u, StatusEffectType t, string skillId, float popH)
        {
            if (!MapStatusRules.CanAct(u.Statuses) || t == StatusEffectType.Charm || t == StatusEffectType.Confuse)
                e.AttackImpactTimer = -1f; // golpe telegrafado é cancelado
            StatusPopup(EnemyPos(e), t, popH);
            SkillStatusApplied?.Invoke(skillId, t, EnemyPos(e));
        }

        private static void StatusPopupText(Vector3 at, string text, float height)
            => FloatingDamageNumberSystem.Spawn(at + Vector3.up * height, 0, DamagePopupKind.Status, false, false, text);

        /// <summary>Dano físico: Sleep acorda e Confuse/Charm passam (Stop/Petrify não quebram).</summary>
        private void WakeOnPhysicalHit(WorldEnemy e, ElementType element)
        {
            if (element != ElementType.Physical) return;
            var u = EnemyStatus(e, false);
            if (u != null) MapStatusRules.BreakOnPhysicalHit(u.Statuses);
        }

        /// <summary>Gancho do PerformHeroStrike (todo acerto do herói).</summary>
        private void OnHeroStrikeLanded(WorldEnemy e, bool isSkill, ElementType element, string tag, Vector3 ep)
        {
            BreakHeroInvisible();
            WakeOnPhysicalHit(e, isSkill ? element : ElementType.Physical);
            if (!isSkill) return;
            ApplyOffensiveStatus(tag, e);
            OnSingleTargetSkillLanded(tag, ep);
        }

        /// <summary>Invisible acaba ao atacar (o 1º acerto já saiu com dano dobrado: PerformHeroStrike / ApplyOpenerToHit no ledger).</summary>
        private void BreakHeroInvisible()
        {
            var h = Hero;
            if (h != null && MapStatusRules.BreakInvisibleOnAttack(h.Statuses))
                FloatingDamageNumberSystem.Spawn(HeroPos + Vector3.up * 2.2f, 0, DamagePopupKind.Status, false, false, "Golpe furtivo ×2");
        }

        /// <summary>Gancho do ApplyDamageToParty: Protect -33% + Sintonia Vital Planetária (-35% ao elemento do planeta atual).</summary>
        private int ModifyIncomingPartyDamage(CombatUnitState unit, int dmg, ElementType incomingElement = ElementType.Physical)
        {
            if (unit == null || dmg <= 0) return dmg;
            bool isPhysical = incomingElement == ElementType.Physical;
            float m = MapStatusRules.IncomingDamageMultiplier(unit.Statuses, isPhysical);
            if (SpecialCosmicMageClassSystem.IsSpecialCosmicMage(unit))
            {
                string pid = Session != null && Session.IsInChapter01KharDun
                    ? "planet_khardun"
                    : (Session?.ActivePlanet != null ? Session.ActivePlanet.PlanetId : "planet_khardun");
                PlanetBiome biome = Session?.ActivePlanet != null ? Session.ActivePlanet.Biome : PlanetBiome.Volcanic;
                // Em mapas ambientais (ex.: Khar-Dûn vulcânico/denso), a força vital do planeta reduz dano ambiental e físico-terrestre
                ElementType effectiveEl = incomingElement == ElementType.Physical ? ElementType.Earth : incomingElement;
                m *= SpecialCosmicMageClassSystem.ComputePlanetaryIncomingDamageMultiplier(unit, effectiveEl, pid, biome);
            }
            if (Session != null)
            {
                var formProfile = Session.ActivePartyFormationProfile;
                if (formProfile != null)
                {
                    m *= isPhysical ? formProfile.PhysicalDamageTakenMult : formProfile.MagicDamageTakenMult;
                    bool isAllyBackline = Session.PlayerSquad != null && Session.PlayerSquad.Count > 1
                        && !ReferenceEquals(unit, Session.PlayerSquad[0]);
                    if (isAllyBackline && formProfile.RearGuardDamageTakenMult < 0.999f)
                        m *= formProfile.RearGuardDamageTakenMult;
                }
            }
            return Mathf.Abs(m - 1f) > 0.001f ? Mathf.Max(1, Mathf.RoundToInt(dmg * m)) : dmg;
        }

        /// <summary>Gancho do ApplyDamageToParty: Reraise revive uma vez com 25% do HP.</summary>
        private void TryReraise(CombatUnitState unit, bool isPartner)
        {
            if (unit == null || unit.CurrentHp > 0) return;
            int hp = unit.CurrentHp;
            if (!MapStatusRules.TryConsumeReraise(unit.Statuses, unit.MaxHp, ref hp)) return;
            unit.CurrentHp = hp;
            Transform t = isPartner ? _scene.PartnerTransform : _scene.HeroTransform;
            if (t != null)
            {
                FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * 1.4f, hp, DamagePopupKind.Heal);
                StatusPopup(t.position, StatusEffectType.Reraise, 2.2f);
                SkillWorldVfx.Impact(t.position + Vector3.up * 1.0f, t.position.y, new Color(1f, 0.96f, 0.85f), new Color(1f, 0.75f, 0.35f), 1.2f, 1.6f, 1f);
            }
        }

        /// <summary>Gancho do TryUseSlot: Silence/Stop/Petrify/Stun/Sleep/Disable no herói bloqueiam skills (o básico segue).</summary>
        private bool HeroSkillBlockedByStatus(ClassSkillBarSlotData s)
        {
            var h = Hero;
            if (s == null || s.IsBasicFreeSkill || h == null || MapStatusRules.CanUseSkills(h.Statuses)) return false;
            _scene.Toast(MapStatusRules.Has(h.Statuses, StatusEffectType.Silence) ? "Silenciado: só o ataque básico." : "Sem ação agora.");
            return true;
        }

        /// <summary>Gancho do sentido dos monstros: Invisible tira a visão (o som continua).</summary>
        private MonsterSenseFlags HeroDetectableSenses()
        {
            var h = Hero;
            return h != null && MapStatusRules.BlocksSightAggro(h.Statuses) ? MonsterSenseFlags.Sound : (MonsterSenseFlags.Sight | MonsterSenseFlags.Sound);
        }

        /// <summary>Gancho do ResolveEnemyAttack: Blind → golpe físico erra 50% (RNG semeado da sessão).</summary>
        private bool EnemyStrikeMissedByBlind(WorldEnemy e)
        {
            var u = EnemyStatus(e, false);
            if (u == null || !MapStatusRules.StrikeMisses(u.Statuses, true, Session.Rng.NextDouble())) return false;
            StatusPopupText(e.T != null ? e.T.position : EnemyPos(e), "Errou", Mathf.Min(e.Height, 3.2f) + 0.6f);
            return true;
        }

        /// <summary>Gancho do TickBoss: Blind no Boss faz o golpe corpo a corpo errar 50% (o especial de área não é golpe físico).</summary>
        private bool BossStrikeMissedByBlind(bool isSpecial) => !isSpecial && _boss != null && EnemyStrikeMissedByBlind(_boss);

        private float SkillPowerAgainst(ClassSkillBarSlotData s, WorldEnemy e)
        {
            float power = s.PowerMultiplier;
            // Nível da skill na árvore (x1,00 / x1,15 / x1,30 ...): o painel da árvore mostra exatamente este valor.
            if (!s.IsBasicFreeSkill && Hero != null) power *= SkillTreeSystem.GetRankPowerMultiplier(Hero.GetSkillRank(s.SkillId));
            if (s.Element != ElementType.Physical && Hero != null) power *= MapStatusRules.MagicPowerMultiplier(Hero.Statuses); // Faith +20%
            var u = EnemyStatus(e, false);
            if (u != null && string.Equals(s.SkillId, SpecialCosmicMageClassSystem.SkillChain2Id, StringComparison.OrdinalIgnoreCase) &&
                MapStatusRules.Has(u.Statuses, StatusEffectType.Pressagio))
            {
                power *= 1.25f; // Cadeia de Entropia Harmônica: +25% em alvos sob Presságio
            }
            if (!SkillHitRules.DoublesVsSlowOrStop(s.Description)) return power;
            if (u != null && (MapStatusRules.Has(u.Statuses, StatusEffectType.Slow) || MapStatusRules.Has(u.Statuses, StatusEffectType.Stop)))
                return power * 2f; // "DOBRA o dano (2.0x) em alvos sob Slow ou Stop"
            return power;
        }

        /// <summary>Poder da cura (Faith +20% no poder mágico).</summary>
        private float HeroHealPower(ClassSkillBarSlotData s)
            => s.PowerMultiplier * (Hero != null ? MapStatusRules.MagicPowerMultiplier(Hero.Statuses) : 1f);

        /// <summary>Acertos da skill pelo nível dela na árvore (faixa "3 a 9" linear; texto exato sem faixa).</summary>
        private int HeroHitCount(ClassSkillBarSlotData s)
            => SkillHitRules.HitCountForRank(s.Description, Hero != null ? Hero.GetSkillRank(s.SkillId) : 1);

        private float _pressagioAuraTimer;

        /// <summary>
        /// Passiva "Presságio" do Arconte do Éter: todos os monstros próximos no mapa (raio 11,5 m)
        /// recebem continuamente o debuff Presságio (-25% DEF Física/Mágica; -15% em Chefes).
        /// </summary>
        private void TickPressagioAura(float dt)
        {
            _pressagioAuraTimer -= dt;
            if (_pressagioAuraTimer > 0f) return;
            _pressagioAuraTimer = 0.35f;

            Vector3? auraOrigin = null;
            if (Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0 && SpecialCosmicMageClassSystem.IsSpecialCosmicMage(Hero))
                auraOrigin = HeroPos;
            else if (PartnerUnit != null && !PartnerUnit.IsDowned && PartnerUnit.CurrentHp > 0 &&
                     SpecialCosmicMageClassSystem.IsSpecialCosmicMage(PartnerUnit) && _scene != null && _scene.PartnerTransform != null)
                auraOrigin = _scene.PartnerTransform.position;
            else if (Session?.PlayerSquad != null)
            {
                for (int i = 0; i < Session.PlayerSquad.Count; i++)
                {
                    var u = Session.PlayerSquad[i];
                    if (u != null && !u.IsDowned && u.CurrentHp > 0 && SpecialCosmicMageClassSystem.IsSpecialCosmicMage(u))
                    {
                        auraOrigin = HeroPos;
                        break;
                    }
                }
            }

            if (!auraOrigin.HasValue) return;
            Vector3 origin = auraOrigin.Value;
            float radius = SpecialCosmicMageClassSystem.PressagioAuraRadiusMeters;

            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || e.T == null) continue;
                float extraBody = e.IsBoss ? SkillDeliveryRules.BossBodyRadiusMeters : 0f;
                if (FlatDist(origin, EnemyPos(e)) > radius + extraBody) continue;

                var eu = EnemyStatus(e, true);
                bool hadBefore = MapStatusRules.Has(eu.Statuses, StatusEffectType.Pressagio);
                MapStatusRules.ApplyOrRefresh(eu.Statuses, StatusEffectType.Pressagio, SpecialCosmicMageClassSystem.PressagioRefreshSeconds);
                if (!hadBefore)
                {
                    StatusPopupText(EnemyPos(e), "Presságio", Mathf.Min(e.Height, 3.2f) + 0.65f);
                    SkillStatusApplied?.Invoke("passiva_pressagio", StatusEffectType.Pressagio, EnemyPos(e));
                }
            }
        }

        /// <summary>Tick dos status (antes do TickEnemies): DoT/regen por tick (4 s = 1 turno), Doom, CC nos inimigos, Haste no herói.</summary>
        // ===================== Skillchain no mapa (DS-15 E) =====================
        private readonly Dictionary<WorldEnemy, ActiveSkillchainState> _chainStates = new Dictionary<WorldEnemy, ActiveSkillchainState>();
        private readonly List<WorldEnemy> _chainKeys = new List<WorldEnemy>();
        /// <summary>Disparado quando um cast fecha uma cadeia (nome pt, nível 1..4, posição) — HUD/áudio podem ouvir.</summary>
        public event Action<string, int, Vector3> SkillchainFormed;

        /// <summary>Cadeia por alvo: propriedades pelo elemento da skill (ClassSkillChainRules); o bônus entra no total do cast
        /// (cai na última parte do split, junto do golpe final) e o fechamento vira golpe "crítico" para hit-stop e impacto.</summary>
        private int ApplySkillchain(WorldEnemy e, ClassSkillBarSlotData slot, int total, ref bool crit)
        {
            if (slot == null || slot.IsHeal || slot.IsSelfOrPartyBuff || total <= 0) return total;
            if (!_chainStates.TryGetValue(e, out var st)) { st = new ActiveSkillchainState(); _chainStates[e] = st; }
            var r = ClassSkillChainRules.ApplyHit(st, slot.Element, slot.IsBasicFreeSkill, total);
            Vector3 at = e.T != null ? e.T.position : EnemyPos(e);
            float h = Mathf.Min(e.Height, 3.2f) + 1.0f;
            if (r.MagicBurst) StatusPopupText(at, "Magic Burst!", h + 0.45f);
            if (r.Chain.Formed)
            {
                string name = ClassSkillChainRules.PropertyNamePt(r.Chain.ResultingSkillchain);
                StatusPopupText(at, "Skillchain: " + name + "!", h);
                crit = true; // hit-stop e impacto de crítico no fechamento
                SkillchainFormed?.Invoke(name, r.Chain.Level, at);
            }
            return r.TotalDamage;
        }

        private void TickSkillchains(float dt)
        {
            _chainKeys.Clear();
            foreach (var kv in _chainStates) _chainKeys.Add(kv.Key);
            foreach (var e in _chainKeys)
            {
                var st = _chainStates[e];
                st.Tick(dt);
                if (!IsAlive(e) || (st.OpenProperty == SkillchainProperty.None && !st.IsMagicBurstOpen)) _chainStates.Remove(e);
            }
        }

        private void TickMapStatuses(float dt)
        {
            TickPressagioAura(dt);
            TickSkillchains(dt);
            TickClonePathEffects(dt);
            var hero = Hero;
            TickPartyStatus(hero, _scene.HeroTransform, dt);
            TickPartyStatus(PartnerUnit, _scene.PartnerTransform, dt);
            EnsureStatusVfxBound(_scene.HeroTransform, hero);
            EnsureStatusVfxBound(_scene.PartnerTransform, PartnerUnit);
            if (hero != null)
            {
                float hm = MapStatusRules.ActionSpeedMultiplier(hero.Statuses);
                if (hm > 1f) _basicCd = Mathf.Max(0f, _basicCd - dt * (hm - 1f)); // Haste: +50% cadência do ataque básico
                else if (hm < 1f && _basicCd > 0.001f) _basicCd += dt * (1f - hm); // Slow: só desacelera recarga ativa (nunca trava _basicCd==0!)
                _scene.HeroStatusMoveMultiplier = MapStatusRules.MoveSpeedMultiplier(hero.Statuses); // Slow 0,5x; Stop/Petrify/Stun/Sleep/Immobilize 0x
            }
            else _scene.HeroStatusMoveMultiplier = 1f;

            _statusKeys.Clear();
            foreach (var kv in _enemyStatus) _statusKeys.Add(kv.Key);
            foreach (var e in _statusKeys)
            {
                var u = _enemyStatus[e];
                if (!IsAlive(e)) { DropEnemyStatus(e, u); continue; }
                var r = MapStatusRules.Tick(u.Statuses, dt, e.MaxHp, RankOf(e)); // Poison/Burn: teto 3% General, 1,5% Boss
                if (r.Damage > 0 && ApplyStatusDamage(e, u, r.Damage, DamagePopupKind.Poison)) continue;
                if (r.BurnDamage > 0 && ApplyStatusDamage(e, u, r.BurnDamage, DamagePopupKind.Fire)) continue;
                if (r.DoomKnockout && !e.IsBoss)
                {
                    StatusPopup(EnemyPos(e), StatusEffectType.Doom, Mathf.Min(e.Height, 3.2f) + 0.9f);
                    e.Hp = 0;
                    DropEnemyStatus(e, u);
                    OnEnemyKilled(e);
                    continue;
                }
                if (!e.IsBoss) ApplyEnemyCrowdControl(e, u, dt);
                if (u.Statuses.Count == 0) DropEnemyStatus(e, u);
            }
        }

        /// <summary>DoT: Boss pelo Brain (parte exata, altura neutra). true = morreu.</summary>
        private bool ApplyStatusDamage(WorldEnemy e, CombatUnitState u, int amount, DamagePopupKind kind)
        {
            if (IsEmerging(e)) return false; // saindo da terra: invulnerável
            int before = e.Hp;
            if (e.IsBoss)
            {
                var brain = e.Boss != null ? e.Boss.Brain : null;
                if (brain == null || brain.IsVanishedInSpecial) return false;
                brain.TakeDamage(amount, 0f, 0f);
                e.Hp = brain.CurrentHp;
            }
            else e.Hp = Mathf.Max(0, e.Hp - amount);
            int dealt = before - e.Hp;
            RegisterEnemyDamageAggro(e, EnemyPriorityTargetKind.Hero, HeroPos, dealt);
            FloatingDamageNumberSystem.Spawn(EnemyPos(e) + Vector3.up * Mathf.Min(e.Height, 3.2f), dealt, kind, false, mergeTicks: true);
            if (e.Hp > 0) return false;
            DropEnemyStatus(e, u);
            OnEnemyKilled(e);
            return true;
        }

        private void DropEnemyStatus(WorldEnemy e, CombatUnitState u)
        {
            u?.Statuses.Clear();
            RestoreEnemyBase(e);
            _enemyStatus.Remove(e);
            if (_mind.Remove(e)) EndMindControl(e);
        }

        private void TickPartyStatus(CombatUnitState u, Transform t, float dt)
        {
            if (u?.Statuses == null || u.Statuses.Count == 0) return;
            if (u.IsDowned || u.CurrentHp <= 0) { u.Statuses.Clear(); return; }
            var r = MapStatusRules.TickParty(u.Statuses, dt, u.MaxHp);
            if (r.Heal > 0 && u.CurrentHp < u.MaxHp) HealUnit(u, r.Heal, t);
            // DoT no herói/parceiro: Poison (verde) e Burn (laranja) por tick de 2 s; nunca passa de 1 HP (só golpe de monstro nocauteia).
            if (r.Damage > 0) ApplyPartyDotTicks(u, t, StatusEffectType.Poison, r.Damage, DamagePopupKind.Poison);
            if (r.BurnDamage > 0) ApplyPartyDotTicks(u, t, StatusEffectType.Burn, r.BurnDamage, DamagePopupKind.Fire);
        }

        private void ApplyPartyDotTicks(CombatUnitState u, Transform t, StatusEffectType type, int ticks, DamagePopupKind kind)
        {
            float res = u.GetEffectiveResistanceForStatus(type);
            int per = MapStatusRules.PartyDotDamage(type, u.MaxHp, res);
            for (int i = 0; i < ticks; i++)
            {
                int hp = u.CurrentHp;
                int dealt = MapStatusRules.ApplyDotKeepingOneHp(ref hp, per);
                u.CurrentHp = hp;
                if (dealt <= 0) continue;
                if (t != null && Application.isPlaying)
                {
                    FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * (1.6f + 0.15f * i), dealt, kind, mergeTicks: true);
                    TargetHitFlash.Flash(t, TargetHitFlash.HeroHurtColor, 0.10f, 1.05f);
                }
            }
        }

        /// <summary>Golpe de monstro do mapa: rola o status da espécie (WorldMonsterStatusRules) no herói/parceiro atingido.</summary>
        private void TryMonsterHitInflictStatus(WorldEnemy e, CombatUnitState unit, bool isPartner)
        {
            if (e == null || e.IsBoss || unit == null) return; // chefe único tem cérebro próprio
            var offer = WorldMonsterStatusRules.Resolve(e.SpeciesId, e.Rank, e.Rng != null ? e.Rng.NextDouble() : 0.5);
            if (offer.IsNone) return;
            InflictOfferOnParty(offer, unit, isPartner, e.Rng ?? Session?.Rng);
        }

        /// <summary>Aplica a oferta (chance → resistência → imunidade/equipamento) e liga o ícone na cabeça. true = status entrou/renovou.</summary>
        private bool InflictOfferOnParty(WorldMonsterStatusRules.Offer offer, CombatUnitState unit, bool isPartner, System.Random rng)
        {
            var outcome = WorldMonsterStatusRules.TryInflict(unit, offer, rng);
            if (outcome != WorldMonsterStatusRules.Outcome.Applied && outcome != WorldMonsterStatusRules.Outcome.Refreshed) return false;
            Transform t = isPartner ? _scene.PartnerTransform : _scene.HeroTransform;
            BindStatusVfx(t, unit); // ícone sobre a cabeça do alvo
            if (t != null && Application.isPlaying && outcome == WorldMonsterStatusRules.Outcome.Applied)
                StatusPopup(t.position, offer.Type, 2.1f);
            return true;
        }

        private void ApplyEnemyCrowdControl(WorldEnemy e, CombatUnitState u, float dt)
        {
            if (!_enemyBase.TryGetValue(e, out var b)) { b = new EnemyBaseStats { Speed = e.MoveSpeed, Atk = e.Atk, Def = e.Def }; _enemyBase[e] = b; }
            e.MoveSpeed = b.Speed * MapStatusRules.MoveSpeedMultiplier(u.Statuses);
            e.Atk = Mathf.Max(1, Mathf.RoundToInt(b.Atk * MapStatusRules.AttackMultiplier(u.Statuses)));   // Berserk +50% PA (CODEX)
            e.Def = Mathf.Max(0, Mathf.RoundToInt(b.Def * MapStatusRules.DefenseMultiplier(u.Statuses)));  // Berserk -25% DEF
            // Stop/Petrify: a pose congela (estátua não respira); volta na velocidade normal ao sair
            bool freeze = MapStatusRules.Has(u.Statuses, StatusEffectType.Stop) || MapStatusRules.Has(u.Statuses, StatusEffectType.Petrify);
            if (e.Crab != null) e.Crab.Frozen = freeze;
            if (e.Wolf != null) e.Wolf.Frozen = freeze;
            if (freeze) { if (e.Anim != null) { e.Anim.SetPlaybackFrozen(true); _frozenAnim.Add(e); } }
            else if (_frozenAnim.Remove(e)) e.Anim?.SetPlaybackFrozen(false);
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

        /// <summary>Respawn: nasce sem status antigo (Slow/Doom/Poison/Charm…) e com velocidade/ATK/DEF-base.</summary>
        private void ClearEnemyMapStatus(WorldEnemy e)
        {
            if (e == null) return;
            if (_enemyStatus.TryGetValue(e, out var u)) DropEnemyStatus(e, u);
            else RestoreEnemyBase(e);
            _mind.Remove(e);
        }

        private void RestoreEnemyBase(WorldEnemy e)
        {
            // Descongela SEMPRE (morte, respawn, fim do status), mesmo sem entrada em _enemyBase
            if (_frozenAnim.Remove(e)) e.Anim?.SetPlaybackFrozen(false);
            if (e.Crab != null) e.Crab.Frozen = false;
            if (e.Wolf != null) e.Wolf.Frozen = false;
            if (!_enemyBase.TryGetValue(e, out var b)) return;
            e.MoveSpeed = b.Speed; e.Atk = b.Atk; e.Def = b.Def;
            _enemyBase.Remove(e);
        }

        // ===================== Confuse / Charm (monstros comuns; Confuse também General) =====================
        private sealed class MindControl
        {
            public WorldEnemy Target;
            public float ImpactTimer = -1f;
            public float Cd = 0.4f;
            public float Retarget;
        }

        private readonly Dictionary<WorldEnemy, MindControl> _mind = new Dictionary<WorldEnemy, MindControl>();
        private const float CharmSearchMeters = 12f;
        private const float CharmFollowStopMeters = 2.6f;

        private bool IsCharmedEnemy(WorldEnemy e)
        {
            var u = e != null ? EnemyStatus(e, false) : null;
            return u != null && MapStatusRules.Has(u.Statuses, StatusEffectType.Charm);
        }

        /// <summary>
        /// Gancho do TickEnemies. Charm: luta do lado do herói (ataca o monstro hostil mais próximo; sem alvo, segue o herói).
        /// Confuse: anda até o inimigo mais próximo e bate, outros monstros incluídos (se o mais próximo for do grupo, segue a IA normal).
        /// true = este monstro foi conduzido aqui neste frame.
        /// </summary>
        private bool TickMindControlledEnemy(WorldEnemy e, float dt)
        {
            if (e == null || e.IsBoss || e.T == null || _heroDeathTimer > 0f) return false;
            if (e.State == EnemyState.Dying || e.State == EnemyState.Dead) return false;
            var u = EnemyStatus(e, false);
            bool charm = u != null && MapStatusRules.Has(u.Statuses, StatusEffectType.Charm);
            bool confuse = !charm && u != null && MapStatusRules.Has(u.Statuses, StatusEffectType.Confuse);
            if (!charm && !confuse) { if (_mind.Remove(e)) EndMindControl(e); return false; }
            if (!MapStatusRules.CanAct(u.Statuses) && !MapStatusRules.CanMove(u.Statuses)) return true; // congelado: fica parado

            if (!_mind.TryGetValue(e, out var mc)) { mc = new MindControl(); _mind[e] = mc; e.AttackImpactTimer = -1f; e.Path.Clear(); }
            if (mc.ImpactTimer >= 0f)
            {
                mc.ImpactTimer -= dt;
                if (mc.ImpactTimer < 0f) ResolveMindControlledStrike(e, mc);
                return true;
            }

            mc.Retarget -= dt;
            if (mc.Target == null || !IsAlive(mc.Target) || mc.Retarget <= 0f)
            {
                mc.Target = NearestOtherMonster(e, charm);
                mc.Retarget = 0.5f;
            }
            Vector3 p = e.T.position;
            if (confuse)
            {
                float monsterD = mc.Target != null ? FlatDist(p, EnemyPos(mc.Target)) : float.MaxValue;
                float partyD = FlatDist(p, HeroPos);
                var pt = _scene.PartnerTransform;
                var partner = PartnerUnit;
                if (pt != null && partner != null && !partner.IsDowned && partner.CurrentHp > 0) partyD = Mathf.Min(partyD, FlatDist(p, pt.position));
                if (partyD <= monsterD) return false; // o mais próximo é do grupo: IA normal ataca
            }
            if (mc.Target == null)
            {
                if (confuse) return false;
                e.State = EnemyState.Chase; // charmado sem alvo: acompanha o herói
                if (FlatDist(p, HeroPos) > CharmFollowStopMeters) FollowPath(e, HeroPos, e.MoveSpeed, CharmFollowStopMeters, dt);
                return true;
            }

            Vector3 tp = EnemyPos(mc.Target);
            if (FlatDist(p, tp) > e.AttackRange)
            {
                e.State = EnemyState.Chase;
                FollowPath(e, tp, e.MoveSpeed, e.AttackRange * 0.85f, dt);
                return true;
            }
            e.State = EnemyState.Attack;
            Vector3 look = new Vector3(tp.x - p.x, 0f, tp.z - p.z);
            if (look.sqrMagnitude > 0.001f)
                e.T.rotation = Quaternion.Slerp(e.T.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), Mathf.Clamp01(dt * 8f));
            if (!MapStatusRules.CanAct(u.Statuses)) return true;
            mc.Cd -= dt * MapStatusRules.ActionSpeedMultiplier(u.Statuses);
            if (mc.Cd > 0f) return true;
            mc.Cd = MonsterAttackRules.AttackIntervalSeconds(e.Rank);
            mc.ImpactTimer = StartEnemyAttackAnimation(e, tp);
            return true;
        }

        /// <summary>Monstro comum/General mais próximo (sem o Boss); charmado só mira hostis (não outro charmado).</summary>
        private WorldEnemy NearestOtherMonster(WorldEnemy self, bool hostileOnly)
        {
            WorldEnemy best = null;
            float bd = CharmSearchMeters;
            Vector3 p = self.T.position;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var o = _enemies[i];
                if (o == self || o.IsBoss || !IsAlive(o)) continue;
                if (hostileOnly && IsCharmedEnemy(o)) continue;
                float d = FlatDist(p, EnemyPos(o));
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        private void ResolveMindControlledStrike(WorldEnemy e, MindControl mc)
        {
            mc.ImpactTimer = -1f;
            var t = mc.Target;
            if (t == null || !IsAlive(t) || e.T == null || !IsAlive(e)) return;
            if (FlatDist(e.T.position, EnemyPos(t)) > e.AttackRange + EnemyDodgeExtraMeters) return;
            if (EnemyStrikeMissedByBlind(e)) return;
            int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(e.Level, t.Level, e.Atk, t.Def, false, 1f);
            t.Hp = Mathf.Max(0, t.Hp - dmg);
            t.ShowBarTimer = 4f;
            Vector3 tp = EnemyPos(t);
            FloatingDamageNumberSystem.Spawn(tp + Vector3.up * Mathf.Min(t.Height, 3.2f), dmg, DamagePopupKind.Physical, false);
            VisceralCombatImpactController.PlayStaggeredHitSequence(tp, e.T.position, ElementType.Physical, false, spawnBlood: true, intensity: 0.8f, bloodArchetype: ResolveEnemyBloodArchetype(t));
            if (t.T != null) TargetHitFlash.Flash(t.T, TargetHitFlash.EnemyHitColor, 0.09f);
            var tu = EnemyStatus(t, false);
            if (tu != null) MapStatusRules.BreakOnPhysicalHit(tu.Statuses);
            if (t.Hp <= 0) { OnEnemyKilled(t); return; }
            if (t.AttackImpactTimer < 0f) t.Anim?.TriggerTimedHitReact(e.T.position);
            t.Crab?.PlayHit();
            if (t.State == EnemyState.Idle) { t.Enmity.AddEnmity(HeroUnitId, 300f, 500f); t.State = EnemyState.Chase; t.RepathTimer = 0f; } // a briga acorda o vizinho
        }

        private void EndMindControl(WorldEnemy e)
        {
            if (e == null || !IsAlive(e)) return;
            e.AttackImpactTimer = -1f;
            e.Path.Clear();
            e.RepathTimer = 0f;
            if (e.State == EnemyState.Attack || e.State == EnemyState.Chase) e.State = EnemyState.Chase; // volta a ser hostil
        }

        // ===================== Dano repartido (multi-golpe / canalização / cometas / multi-disparo) =====================
        private CastLedger NewLedger(ClassSkillBarSlotData s, int parts)
            => new CastLedger { Slot = s, PartCount = Math.Max(1, parts), OpenerPending = Hero != null && MapStatusRules.OpenerDamageMultiplier(Hero.Statuses) > 1f };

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
        private int ComputeSkillTotalDamage(WorldEnemy e, float power, ElementType element, out bool crit, out RelativeArc arc)
        {
            var hero = Hero;
            Vector3 hp = HeroPos;
            Vector3 ep = EnemyPos(e);
            float heroY = _scene.CurrentHeroGroundY;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(heroY, eY);
            arc = TacticalTerrainRules.ComputeArc(hp.x, hp.z, ep.x, ep.z, e.T != null ? e.T.eulerAngles.y : 0f);
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, 0, Session.Rng);
            crit = UnityEngine.Random.value < ResolveHeroCritChance(hero, arc);
            int offense = ResolveHeroOffenseStat(hero, element);
            if (e.IsBoss)
            {
                var brain = e.Boss.Brain;
                var bu = EnemyStatus(e, false);
                bool isMag = element != ElementType.Physical;
                float defMult = bu != null
                    ? (isMag ? MapStatusRules.MagicDefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss)
                             : MapStatusRules.DefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss))
                    : 1f;
                int effDef = Math.Max(0, (int)Math.Round(brain.DefensePower * defMult));
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, brain.Level, offense, effDef, crit, arcMult, power);
                raw = WetEnvironmentElementalRules.ApplyToDamage(raw, element, null, WorldWeatherCombatContext.EffectiveWetness01, out _);
                return Math.Max(1, (int)Math.Round(raw * heightMult)); // mesma conta do Brain.TakeDamage
            }
            int skillDmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, e.Level, offense, e.Def, crit, heightMult * arcMult, power);
            return WetEnvironmentElementalRules.ApplyToDamage(skillDmg, element, null, WorldWeatherCombatContext.EffectiveWetness01, out _);
        }

        private void ApplyLedgerPart(CastLedger L, WorldEnemy e, int k)
        {
            if (L == null || k < 0 || k >= L.PartCount || !IsAlive(e) || _heroDeathTimer > 0f) return;
            if (e.IsBoss && (e.Boss == null || e.Boss.Brain == null || e.Boss.Brain.IsVanishedInSpecial)) return;
            if (!L.Splits.TryGetValue(e, out var sp))
            {
                int total = ComputeSkillTotalDamage(e, SkillPowerAgainst(L.Slot, e), L.Slot.Element, out bool crit, out RelativeArc arc);
                total = ApplySkillchain(e, L.Slot, total, ref crit);
                sp = new DamageSplit { Parts = SkillHitRules.SplitTotal(total, L.PartCount), Crit = crit, Arc = arc };
                L.Splits[e] = sp;
                WakeOnPhysicalHit(e, L.Slot.Element);
                ApplyOffensiveStatus(L.Slot.SkillId, e);
            }
            int amount = MapStatusRules.ApplyOpenerToHit(sp.Parts[k], ref L.OpenerPending); // só o 1º acerto da resolução
            ApplyHeroDamagePart(e, amount, sp.Crit, sp.Arc, L.Slot.Element, k == L.PartCount - 1, L.Slot.SkillId, k);
        }

        /// <summary>Aplica uma parte já calculada (sem novo sorteio). Chefe: TakeDamage(parte, 0, 0) = parte exata.</summary>
        private void ApplyHeroDamagePart(WorldEnemy e, int amount, bool crit, RelativeArc arc, ElementType element, bool last, string tag, int k)
        {
            if (amount <= 0 || !IsAlive(e)) return;
            BreakHeroInvisible();
            Vector3 hp = HeroPos;
            Vector3 ep = EnemyPos(e);
            int dealt;
            if (e.IsBoss)
            {
                var brain = e.Boss.Brain;
                dealt = brain.TakeDamage(amount, 0f, 0f, ResolveHeroBossZone()); // altura já está no total; pinça/corpo (Gênese)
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
                    e.Crab?.PlayHit();
                    e.Wolf?.PlayHit();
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

            RegisterEnemyDamageAggro(e, EnemyPriorityTargetKind.Hero, hp, dealt);

            Vector3 popAt = ep + Vector3.up * (Mathf.Min(e.Height, 3.2f) + 0.18f * (k % 4));
            FloatingDamageNumberSystem.Spawn(popAt, dealt, FloatingDamageNumberSystem.ResolveKindFromHit(tag, element), crit);
            if (last)
            {
                string arcTag = TacticalTerrainRules.ArcLabel(arc);
                if (!string.IsNullOrEmpty(arcTag))
                    FloatingDamageNumberSystem.Spawn(popAt + Vector3.up * 0.6f, 0, DamagePopupKind.Status, false, false, arcTag);
            }
            var skillBloodArch = ResolveEnemyBloodArchetype(e);
            VisceralCombatImpactController.PlayStaggeredHitSequence(ep, hp, element, crit, spawnBlood: !e.IsBoss, intensity: last ? 1.25f : 0.85f, bloodArchetype: skillBloodArch);
            if (last && e.Hp > 0 && Application.isPlaying)
            {
                EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                    ep, e.Height, e.SpeciesId, e.Name, ep - hp, crit,
                    targetKey: e.T != null ? e.T.GetInstanceID() : 0,
                    groundYSampler: (pt, defY) => SampleFluidFloorY(pt, e.IsBoss ? _bossGroundY : e.GroundY),
                    assetHint: e.T != null ? e.T.name : null);
            }
            if (e.T != null) TargetHitFlash.Flash(e.T, crit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, last ? 0.11f : 0.07f, last ? 1.6f : 1.1f);
            HeroStrikeImpact?.Invoke(tag ?? "skill", ep, crit);
            if (k == 0) OnClonePathEnemyHitEffects(tag, e, dealt);
            if (e.Hp <= 0) OnEnemyKilled(e);
        }

        // ===================== Alvo único com N golpes ("3 cortes", "4 golpes"...) =====================
        private void StartMultiHitSingle(ClassSkillBarSlotData s, WorldEnemy e, int parts, float range)
        {
            Vector3 tp = EnemyPos(e);
            float impact = PlaySkillGesture(s.SkillId, tp, s.Element);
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
            int n = HeroHitCount(s);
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
            beam.SetLifetime(ChannelTicks * ChannelTickSeconds + 0.6f); // rede de segurança (morte/fila limpa); ref inerte se o feixe já voltou ao pool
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
                        if (_heroDeathTimer > 0f) { beam.Stop(); return; }
                        WithPart(L, kk, () => ApplyLineSkill(s, d, dir));
                        SkillChannelTick?.Invoke(s.SkillId, o, end);
                        if (last) beam.SetLifetime(beam.Age + 0.12f);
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
            SkillVfxLayers.PlayResidue(skillId, at, groundY, radius, intensity); // brasas + marca no chão + luz curta (DS-11 b)
            if (intensity >= 1f && type != SkillDeliveryType.Projectile)
            {
                var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
                if (spec != null)
                {
                    // O coreógrafo espera PÉS (ele mesmo sobe para o peito: +0,95 m). Antes ia HeroPos+1,2 e pos+0,8:
                    // anéis "de chão" flutuavam a 1,26 m e o arco nascia acima da cabeça, torto em relação ao herói (t418u).
                    bool aura = VfxMeshBasis.IsCasterAnchoredPattern(spec.VfxPattern);
                    Vector3 dest = aura ? HeroPos : new Vector3(pos.x, groundY, pos.z);
                    Transform follow = aura && _scene != null ? _scene.HeroTransform : null;
                    AetherMagicArtEffect3DController.SpawnNow(spec, HeroPos, dest, follow);
                }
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
