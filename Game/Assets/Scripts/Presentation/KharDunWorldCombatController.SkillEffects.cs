using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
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
    /// - Execução real em tempo real das 8 magias canônicas que quebram as leis da física (PhysicsDefyingSpellRules).
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public bool IsPhysicsLevitated;
            public float PhysicsLevitationOffsetY;
            public float PhysicsTimeScale = 1f;
        }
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
            CleanupAllPhysicsDefyingSpells(restoreGround: true);
            ClearAllTrackedWolfProjectiles();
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
            m *= AetherChroniclesCatalog.ComputePassiveDamageTakenMultiplier(unit);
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

        /// <summary>Gancho do TryUseSlot: Silence/Stop/Petrify/Stun/Sleep/Disable no herói bloqueiam skills (respeita GrantsSilenceImmunity).</summary>
        private bool HeroSkillBlockedByStatus(ClassSkillBarSlotData s)
        {
            var h = Hero;
            if (s == null || s.IsBasicFreeSkill || h == null || MapStatusRules.CanUseSkills(h.Statuses)) return false;
            bool immuneToSilence = _activeHeroPassiveSpec != null && _activeHeroPassiveSpec.GrantsSilenceImmunity;
            if (immuneToSilence && MapStatusRules.CanAct(h.Statuses) && MapStatusRules.Has(h.Statuses, StatusEffectType.Silence))
            {
                bool blockedByOther = false;
                if (h.Statuses != null)
                {
                    for (int i = 0; i < h.Statuses.Count; i++)
                    {
                        var st = h.Statuses[i];
                        if (st != null && st.RemainingSeconds > 0f && st.Type != StatusEffectType.Silence && SkillCastRules.IsHardCcStatus(st.Type))
                        {
                            blockedByOther = true;
                            break;
                        }
                    }
                }
                if (!blockedByOther) return false;
            }
            ToastSkillBlocked(MapStatusRules.Has(h.Statuses, StatusEffectType.Silence) ? "Silenciado: só o ataque básico." : "Sem ação agora.");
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
            if (!s.IsBasicFreeSkill && Hero != null) power *= SkillTreeSystem.GetEffectiveSkillPowerMultiplier(Hero, s.SkillId);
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

        /// <summary>Poder da cura (Nível + Ascensão Lendária + Faith +20% no poder mágico).</summary>
        private float HeroHealPower(ClassSkillBarSlotData s)
            => s.PowerMultiplier
               * (Hero != null ? SkillTreeSystem.GetEffectiveSkillPowerMultiplier(Hero, s.SkillId) : 1f)
               * (Hero != null ? MapStatusRules.MagicPowerMultiplier(Hero.Statuses) : 1f);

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
            if (slot == null || IsSupportSlot(slot) || total <= 0) return total;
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
                _scene.HeroStatusMoveMultiplier = ApplyCastAndPassiveMoveMultiplier(MapStatusRules.MoveSpeedMultiplier(hero.Statuses)); // Status × Passiva × CastMovementMode
                TickPassiveMoveRegen(dt);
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
                if (r.DoomKnockout && !e.IsBoss && !e.IsStrategicMiniBoss && !e.IsJackpotGoblin)
                {
                    StatusPopup(EnemyPos(e), StatusEffectType.Doom, Mathf.Min(e.Height, 3.2f) + 0.9f);
                    if (!TryApplyJackpotEnemyDamage(e, Mathf.Max(1, e.Hp))) e.Hp = 0;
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
            else if (!TryApplyJackpotEnemyDamage(e, amount))
            {
                int dotDmg = amount;
                if (e.IsStrategicMiniBoss)
                    ApplyStrategicMiniBossDamageMitigation(e, ref dotDmg, isCrit: false, isSkill: true);
                e.Hp = Mathf.Max(0, e.Hp - dotDmg);
            }
            int dealt = before - e.Hp;
            RecordChronoEchoDamage(e, dealt, "status_dot");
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
            // DoT no herói/parceiro: vermelho vívido de dano recebido (distinto do veneno/fogo causado aos inimigos); nunca passa de 1 HP.
            if (r.Damage > 0) ApplyPartyDotTicks(u, t, StatusEffectType.Poison, r.Damage, DamagePopupKind.IncomingEnemyDamage);
            if (r.BurnDamage > 0) ApplyPartyDotTicks(u, t, StatusEffectType.Burn, r.BurnDamage, DamagePopupKind.IncomingEnemyDamage);
        }

        private void ApplyPartyDotTicks(CombatUnitState u, Transform t, StatusEffectType type, int ticks, DamagePopupKind kind)
        {
            if (InvulnerabilityGuard.IsInvulnerable) return;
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
                    FloatingDamageNumberSystem.Spawn(t.position + Vector3.up * (1.6f + 0.15f * i), dealt, DamagePopupKind.IncomingEnemyDamage, mergeTicks: true);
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
            if (e.CustomAnim != null) e.CustomAnim.Frozen = freeze;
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
            RestoreEnemyFromPhysicsSpells(e);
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
            if (e.CustomAnim != null) e.CustomAnim.Frozen = false;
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
            if (!MapStatusRules.CanAct(u.Statuses) && !MapStatusRules.CanMove(u.Statuses))
            {
                if (e.MiniBossCastingSkillIndex >= 0 || e.PendingCustomSkill != null)
                    AbortStrategicMiniBossCast(e, clearDefend: false);
                return true; // congelado: fica parado
            }

            if (!_mind.TryGetValue(e, out var mc))
            {
                mc = new MindControl();
                _mind[e] = mc;
                e.AttackImpactTimer = -1f;
                e.Path.Clear();
                AbortStrategicMiniBossCast(e, clearDefend: false);
            }
            else if (charm && (e.MiniBossCastingSkillIndex >= 0 || e.PendingCustomSkill != null))
            {
                AbortStrategicMiniBossCast(e, clearDefend: false);
            }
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
                var extraTf = _scene.ExtraAllyTransform;
                var extraU = _scene.ExtraAllyUnit;
                if (extraTf != null && extraTf.gameObject.activeInHierarchy && extraU != null && !extraU.IsDowned && extraU.CurrentHp > 0)
                    partyD = Mathf.Min(partyD, FlatDist(p, extraTf.position));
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
            Vector3 selfGround = GroundAt(e);
            Vector3 targetGround = GroundAt(mc.Target);
            bool hasLos = Mathf.Abs(selfGround.y - targetGround.y) <= 3.5f
                && HasClearAttackLineOfSightForTarget(selfGround, mc.Target, e.T);
            if (FlatDist(p, tp) > e.AttackRange || !hasLos)
            {
                e.State = EnemyState.Chase;
                Vector3 chaseGoal = tp;
                float stopDist = e.AttackRange * 0.85f;
                if (!hasLos)
                {
                    if (FlatDist(p, tp) <= e.AttackRange + 2.2f)
                    {
                        chaseGoal = ComputeVantageGoalWhenBlocked(e, tp, out float vantageStop);
                        stopDist = vantageStop;
                    }
                    else
                    {
                        stopDist = Mathf.Min(0.75f, e.AttackRange * 0.55f);
                    }
                }
                FollowPath(e, chaseGoal, e.MoveSpeed, stopDist, dt);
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
            if (t.IsBoss && (t.Boss == null || t.Boss.Brain == null || t.Boss.Brain.IsVanishedInSpecial)) return;
            if (FlatDist(e.T.position, EnemyPos(t)) > e.AttackRange + EnemyDodgeExtraMeters) return;
            if (!HasClearAttackLineOfSightForTarget(GroundAt(e), t, e.T)) return;
            if (EnemyStrikeMissedByBlind(e)) return;
            int dmg;
            if (t.IsBoss)
            {
                var brain = t.Boss.Brain;
                int rawBossDmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(e.Level, brain.Level, e.Atk, brain.DefensePower, false, 1f);
                dmg = brain.TakeDamage(rawBossDmg, GroundAt(e).y, _bossGroundY);
                t.Hp = brain.CurrentHp;
                _bossEngaged = true;
            }
            else
            {
                dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(e.Level, t.Level, e.Atk, t.Def, false, 1f);
                if (!TryApplyJackpotEnemyDamage(t, dmg))
                {
                    if (t.IsStrategicMiniBoss)
                        ApplyStrategicMiniBossDamageMitigation(t, ref dmg, isCrit: false, isSkill: false);
                    t.Hp = Mathf.Max(0, t.Hp - dmg);
                }
            }
            t.ShowBarTimer = 4f;
            Vector3 tp = EnemyPos(t);
            FloatingDamageNumberSystem.Spawn(tp + Vector3.up * Mathf.Min(t.Height, 3.2f), dmg, DamagePopupKind.Physical, false);
            VisceralCombatImpactController.PlayStaggeredHitSequence(tp, e.T.position, ElementType.Physical, false, spawnBlood: !t.IsBoss, intensity: 0.8f, bloodArchetype: ResolveEnemyBloodArchetype(t));
            if (t.T != null) TargetHitFlash.Flash(t.T, TargetHitFlash.EnemyHitColor, 0.09f);
            var tu = EnemyStatus(t, false);
            if (tu != null) MapStatusRules.BreakOnPhysicalHit(tu.Statuses);
            if (t.Hp <= 0) { OnEnemyKilled(t); return; }
            if (t.AttackImpactTimer < 0f) t.Anim?.TriggerTimedHitReact(e.T.position);
            t.Crab?.PlayHit();
            t.CustomAnim?.PlayHit();
            if (!t.IsBoss && t.State == EnemyState.Idle) { t.Enmity.AddEnmity(HeroUnitId, 300f, 500f); t.State = EnemyState.Chase; t.RepathTimer = 0f; } // a briga acorda o vizinho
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
        private int ComputeSkillTotalDamage(WorldEnemy e, float power, ElementType element, out bool crit, out RelativeArc arc, bool forceBackCrit = false)
        {
            var hero = Hero;
            if (hero != null)
                power *= AetherChroniclesCatalog.ComputePassiveDamageDealtMultiplier(hero);
            Vector3 hp = HeroPos;
            Vector3 ep = EnemyPos(e);
            float heroY = _scene.CurrentHeroGroundY;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(heroY, eY);
            if (forceBackCrit)
            {
                arc = RelativeArc.Back;
                crit = true;
            }
            else
            {
                arc = TacticalTerrainRules.ComputeArc(hp.x, hp.z, ep.x, ep.z, e.T != null ? e.T.eulerAngles.y : 0f);
                float critChance = Mathf.Clamp01(ResolveHeroCritChance(hero, arc) + ResolvePassiveCritBonus(hero));
                crit = UnityEngine.Random.value < critChance;
            }
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, hero != null ? hero.Dexterity : 0, Session.Rng);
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
            if (e.IsBoss && (e.Boss == null || e.Boss.Brain == null || e.Boss.Brain.IsVanishedInSpecial)) return;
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
                if (!TryApplyJackpotEnemyDamage(e, dealt, crit))
                {
                    if (e.IsStrategicMiniBoss)
                        ApplyStrategicMiniBossDamageMitigation(e, ref dealt, crit, isSkill: true);
                    e.Hp = Mathf.Max(0, e.Hp - dealt);
                    if (e.IsStrategicMiniBoss && e.Hp > 0 && dealt > 0
                        && !_inPassiveCounter
                        && Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0 && _heroDeathTimer <= 0f)
                        TryApplyStrategicMiniBossReflect(e, dealt, attackerIsPartner: false);
                }
                if (e.Hp > 0)
                {
                    if (e.AttackImpactTimer < 0f) e.Anim?.TriggerTimedHitReact(hp);
                    e.Crab?.PlayHit();
                    e.Wolf?.PlayHit();
                    e.CustomAnim?.PlayHit();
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
            FloatingDamageNumberSystem.Spawn(popAt, dealt, FloatingDamageNumberSystem.ResolveKindFromHit(tag, element), crit, attackArc: last ? arc : (RelativeArc?)null);
            var skillBloodArch = ResolveEnemyBloodArchetype(e);
            VisceralCombatImpactController.PlayStaggeredHitSequence(ep, hp, element, crit, spawnBlood: !e.IsBoss, intensity: last ? 1.25f : 0.85f, bloodArchetype: skillBloodArch);
            if (last && e.Hp > 0 && Application.isPlaying)
            {
                EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                    ep, e.Height, e.SpeciesId, e.Name, ep - hp, crit,
                    targetKey: e.T != null ? Unity67IdCompat.LegacyInstanceId(e.T) : 0,
                    groundYSampler: (pt, defY) => SampleFluidFloorY(pt, e.IsBoss ? _bossGroundY : e.GroundY),
                    assetHint: e.T != null ? e.T.name : null);
            }
            if (e.T != null) TargetHitFlash.Flash(e.T, crit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, last ? 0.11f : 0.07f, last ? 1.6f : 1.1f);
            HeroStrikeImpact?.Invoke(tag ?? "skill", ep, crit);
            RecordChronoEchoDamage(e, dealt, tag);
            if (k == 0) OnClonePathEnemyHitEffects(tag, e, dealt);
            if (e.Hp <= 0) OnEnemyKilled(e);
        }

        // ===================== Alvo único com N golpes ("3 cortes", "4 golpes"...) =====================
        private void StartMultiHitSingle(ClassSkillBarSlotData s, WorldEnemy e, int parts, float range)
        {
            Vector3 tp = EnemyPos(e);
            float impact = PlaySkillGesture(s.SkillId, tp, s.Element);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(Hero?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                _scene.HeroWeapon?.TriggerVolumetricFlameSwing(flamePal, impact + parts * MultiHitSpacingSeconds + 0.28f);
            }
            else
            {
                _scene.HeroWeapon?.TriggerWeaponSwingTrail(impact + parts * MultiHitSpacingSeconds + 0.2f, spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1.0f), 1.35f);
            }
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
            bool ownedByVoidChoreography = string.Equals(s.SkillId, ClonePathCatalog.VazChuvaMeteoros, StringComparison.OrdinalIgnoreCase);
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
                        if (!ownedByVoidChoreography)
                        {
                            SkillWorldVfx.SpawnArchetypeImpact(s.SkillId, HeroPos, drop + Vector3.up * 0.3f, center.y, c1, c2,
                                spec != null ? spec.Scale * 0.8f : 0.8f, d.RadiusMeters * 0.45f, 0.8f, s.Element);
                        }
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
            var archSpec = SkillVfxArchetypeCatalog.ResolveSpecForSkill(s.SkillId, s.Element);
            float beamWidth = Mathf.Clamp(Mathf.Max(archSpec.RibbonWidthMeters, d.HalfWidthMeters * 0.85f), 0.16f, 0.42f);
            var beam = SkillWorldVfx.ChannelBeam(o + Vector3.up * 1.1f, end + Vector3.up * 1.1f, c1, beamWidth);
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
                SkillHitRules.ResolveChain(hitIdx, chain, SkillHitRules.ChainJumpRadiusMeters, _skillPos, SkillLineClear, _chainOrder);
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
            scale = Mathf.Clamp(spec != null ? spec.Scale : 1f, 0.65f, 1.55f);
        }

        /// <summary>Impacto diferenciado por arquétipo AAA (12 silhuetas distintas, zero cone/tornadinho) + coreografia 3D sanitizada.</summary>
        private void PlaySkillImpactVfx(string skillId, SkillDeliveryType type, Vector3 pos, float radius, float intensity)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(skillId)) return;
            SkillColors(skillId, out Color c1, out Color c2, out float scale);
            // feixe: impacto no meio sem anel gigante; cone: anel menor que o alcance
            if (type == SkillDeliveryType.LineBeam) radius = 0f;
            else if (type == SkillDeliveryType.Cone) radius *= 0.6f;
            float groundY = pos.y;
            Vector3 at = pos + Vector3.up * (radius > 0f ? 0.3f : 1.0f);
            var el = SkillVfxLayers.ElementOf(skillId);
            SkillWorldVfx.SpawnArchetypeImpact(skillId, HeroPos, at, groundY, c1, c2, scale, radius, intensity, el);
            SkillVfxLayers.PlayResidue(skillId, at, groundY, radius, intensity); // brasas/esporos/pétalas + marca sutil + luz curta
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
                    var artFx = AetherMagicArtEffect3DController.SpawnNow(spec, HeroPos, dest, follow);
                    if (artFx != null)
                        artFx.GetComponent<MagicArtEffectRunner>()?.SanitizeAntiTornadoAndScaleLimits(skillId);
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

        // =================================================================================================
        // ===== 8 Magias Canônicas que Quebram as Leis da Física (M3b2 — PhysicsDefyingSpellRules) =====
        // =================================================================================================

        private const string ChronoEchoDetonationTag = PhysicsDefyingSpellRules.ChronoRewindStrikeId + "_echo";

        private static readonly int PhysPropColor = Shader.PropertyToID("_Color");
        private static readonly int PhysPropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PhysPropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PhysPropInnerTint = Shader.PropertyToID("_InnerTint");
        private static readonly int PhysPropRimEmission = Shader.PropertyToID("_RimEmission");
        private static readonly int PhysPropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int PhysPropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PhysPropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PhysPropNoiseTex = Shader.PropertyToID("_NoiseTex");

        private sealed class TrackedEnemyProjectile
        {
            public LavaWolfFireSpitProjectile Proj;
            public LavaWolfGroundTelegraph Telegraph;
            public bool Captured;
            public float OrbitAngle;
            public float OrbitRadius;
            public float OrbitHeight;
        }

        private sealed class ActivePhysicsSpell
        {
            public string SkillId;
            public ClassSkillBarSlotData Slot;
            public PhysicsDefyingSpellSpec Spec;
            public Vector3 Center;
            public Vector3 Origin;
            public Vector3 Direction;
            public WorldEnemy PrimaryTarget;
            public float Elapsed;
            public float Duration;
            public int Stage;
            public int AbsorbedProjectiles;
            public int PrimaryBaseDamage;
            public readonly List<VfxObjectPoolAndLibrary.PooledVfxNode> VfxNodes = new List<VfxObjectPoolAndLibrary.PooledVfxNode>(12);
            public readonly List<WorldEnemy> LevitatedEnemies = new List<WorldEnemy>(16);
            public readonly Dictionary<WorldEnemy, float> OriginalYaw = new Dictionary<WorldEnemy, float>();
            public readonly HashSet<WorldEnemy> TimeDilatedEnemies = new HashSet<WorldEnemy>();
            public readonly Dictionary<WorldEnemy, int> ChronoRecordedDamage = new Dictionary<WorldEnemy, int>();
            public readonly Dictionary<WorldEnemy, int[]> SplitDamages = new Dictionary<WorldEnemy, int[]>();
            public readonly Dictionary<WorldEnemy, bool> CachedCrits = new Dictionary<WorldEnemy, bool>();
            public readonly Dictionary<WorldEnemy, RelativeArc> CachedArcs = new Dictionary<WorldEnemy, RelativeArc>();
            public readonly List<WorldEnemy> ChainTargets = new List<WorldEnemy>(8);
            public readonly List<TrackedEnemyProjectile> CapturedProjectiles = new List<TrackedEnemyProjectile>(8);
            public Vector3 PortalA;
            public Vector3 PortalB;
            public Vector3[] PrismVertices;
            public float MinX, MaxX, MinZ, MaxZ;
        }

        private readonly List<TrackedEnemyProjectile> _trackedEnemyProjectiles = new List<TrackedEnemyProjectile>(16);
        private readonly List<ActivePhysicsSpell> _activePhysicsSpells = new List<ActivePhysicsSpell>(8);

        public int ActivePhysicsSpellCount => _activePhysicsSpells.Count;

        private TrackedEnemyProjectile RegisterTrackedWolfProjectile(LavaWolfGroundTelegraph telegraph)
        {
            PruneTrackedEnemyProjectiles();
            var tracked = new TrackedEnemyProjectile { Telegraph = telegraph };
            _trackedEnemyProjectiles.Add(tracked);
            return tracked;
        }

        private void PruneTrackedEnemyProjectiles()
        {
            for (int i = _trackedEnemyProjectiles.Count - 1; i >= 0; i--)
            {
                var tr = _trackedEnemyProjectiles[i];
                if (tr == null || tr.Proj == null || (!tr.Captured && tr.Proj.HasImpacted))
                    _trackedEnemyProjectiles.RemoveAt(i);
            }
        }

        private bool IsPhysicallyDisplaceableEnemy(WorldEnemy e)
            => IsAlive(e) && e.T != null && !e.IsBoss && !e.IsGenesisNode && !IsEmerging(e) && !IsCharmedEnemy(e);

        private void ForceRestoreEnemyGround(WorldEnemy e)
        {
            if (e == null) return;
            e.IsPhysicsLevitated = false;
            e.PhysicsLevitationOffsetY = 0f;
            if (e.T != null)
            {
                Vector3 p = e.T.position;
                var nav = Nav;
                float gridY = nav != null && nav.WorldToCell(p.x, p.z, out int gx, out int gy) ? nav.CellWorldY(gx, gy) : e.GroundY;
                float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(p.x, gridY, p.z), gridY, e.T, _scene != null ? _scene.HeroTransform : null, 0.6f);
                float targetX = p.x;
                float targetZ = p.z;
                GetEnemyBodyCapsule(e, out float bodyR, out float bodyH);
                Transform hero = _scene != null ? _scene.HeroTransform : null;
                Transform partner = _scene != null ? _scene.PartnerTransform : null;
                Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
                bool blockedByNav = nav != null && (!nav.WorldToCell(targetX, targetZ, out int scx, out int scy) || !nav.IsWalkable(scx, scy));
                bool blockedBySolid = CharacterCollisionSweep.IsBlockedAt(
                    new Vector3(targetX, groundY, targetZ), groundY, bodyR, bodyH,
                    CharacterCollisionSweep.DefaultMaxStepUpMeters, e.T, hero, partner, extraAlly);
                if (blockedByNav || blockedBySolid)
                {
                    if (TryFindClearSpawnPosition(e.T, targetX, targetZ, groundY, bodyR, bodyH, out float clearX, out float clearZ, out float clearGroundY))
                    {
                        targetX = clearX;
                        targetZ = clearZ;
                        groundY = clearGroundY;
                    }
                    else if (nav == null || (nav.WorldToCell(e.Home.x, e.Home.z, out int hx, out int hy) && nav.IsWalkable(hx, hy)))
                    {
                        float hGridY = nav != null && nav.WorldToCell(e.Home.x, e.Home.z, out int hgx, out int hgy) ? nav.CellWorldY(hgx, hgy) : e.Home.y;
                        float hGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(e.Home.x, hGridY, e.Home.z), hGridY, e.T, hero, 0.6f);
                        if (!CharacterCollisionSweep.IsBlockedAt(
                                new Vector3(e.Home.x, hGroundY, e.Home.z), hGroundY, bodyR, bodyH,
                                CharacterCollisionSweep.DefaultMaxStepUpMeters, e.T, hero, partner, extraAlly))
                        {
                            targetX = e.Home.x;
                            targetZ = e.Home.z;
                            groundY = hGroundY;
                        }
                    }
                }
                e.GroundY = groundY;
                e.T.position = new Vector3(targetX, groundY + e.FootOffsetY, targetZ);
                e.T.rotation = Quaternion.Euler(0f, e.T.eulerAngles.y, 0f);
                SyncSteerAgent(e);
            }
            if (e.Crab != null)
            {
                e.Crab.SuppressLocomotionSampling = false;
                e.Crab.SyncPosition();
            }
        }

        private bool IsEnemyActivelyLevitatedByPhysicsSpell(WorldEnemy e)
        {
            if (e == null) return false;
            for (int i = 0; i < _activePhysicsSpells.Count; i++)
            {
                if (_activePhysicsSpells[i].LevitatedEnemies.Contains(e))
                    return true;
            }
            return false;
        }

        private bool IsEnemyActivelyTimeDilatedByPhysicsSpell(WorldEnemy e)
        {
            if (e == null) return false;
            for (int i = 0; i < _activePhysicsSpells.Count; i++)
            {
                if (_activePhysicsSpells[i].TimeDilatedEnemies.Contains(e))
                    return true;
            }
            return false;
        }

        private void ReapplyActivePhysicsLevitationTransforms()
        {
            for (int i = 0; i < _activePhysicsSpells.Count; i++)
            {
                var sp = _activePhysicsSpells[i];
                for (int j = 0; j < sp.LevitatedEnemies.Count; j++)
                {
                    var e = sp.LevitatedEnemies[j];
                    if (e == null || e.T == null || !e.IsPhysicsLevitated || !IsAlive(e)) continue;
                    Vector3 p = e.T.position;
                    e.T.position = new Vector3(p.x, e.GroundY + e.FootOffsetY + e.PhysicsLevitationOffsetY, p.z);
                }
            }
        }

        private void RestoreEnemyFromPhysicsSpells(WorldEnemy e)
        {
            if (e == null) return;
            for (int i = 0; i < _activePhysicsSpells.Count; i++)
            {
                var sp = _activePhysicsSpells[i];
                sp.LevitatedEnemies.Remove(e);
                sp.OriginalYaw.Remove(e);
                sp.TimeDilatedEnemies.Remove(e);
                sp.ChronoRecordedDamage.Remove(e);
            }
            if (e.IsPhysicsLevitated) ForceRestoreEnemyGround(e);
            e.PhysicsTimeScale = 1f;
        }

        private void CleanupAllPhysicsDefyingSpells(bool restoreGround)
        {
            for (int i = _activePhysicsSpells.Count - 1; i >= 0; i--)
                FinishAndReleasePhysicsSpell(_activePhysicsSpells[i], restoreGround);
            _activePhysicsSpells.Clear();

            if (restoreGround)
            {
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e == null) continue;
                    if (e.IsPhysicsLevitated) ForceRestoreEnemyGround(e);
                    e.PhysicsTimeScale = 1f;
                }
                if (_boss != null) _boss.PhysicsTimeScale = 1f;
            }

            ClearTrackedWolfProjectiles(onlyCaptured: !restoreGround);
        }

        private void ClearAllTrackedWolfProjectiles()
        {
            ClearTrackedWolfProjectiles(onlyCaptured: false);
        }

        private void ClearTrackedWolfProjectiles(bool onlyCaptured)
        {
            for (int i = _trackedEnemyProjectiles.Count - 1; i >= 0; i--)
            {
                var tr = _trackedEnemyProjectiles[i];
                if (tr == null)
                {
                    _trackedEnemyProjectiles.RemoveAt(i);
                    continue;
                }
                if (onlyCaptured && !tr.Captured) continue;

                _trackedEnemyProjectiles.RemoveAt(i);

                var tele = tr.Telegraph;
                tr.Telegraph = null;
                if (tele != null)
                    tele.CompleteAndFadeOut();

                var proj = tr.Proj;
                tr.Proj = null;
                if (proj != null)
                {
                    proj.enabled = false;
                    if (proj.gameObject != null)
                        DestroyProjectileObjectSafe(proj.gameObject);
                }
            }
        }

        private void FinishAndReleasePhysicsSpell(ActivePhysicsSpell sp, bool restoreGround)
        {
            if (sp == null) return;

            for (int i = 0; i < sp.LevitatedEnemies.Count; i++)
            {
                var e = sp.LevitatedEnemies[i];
                if (e != null && restoreGround)
                    ForceRestoreEnemyGround(e);
            }
            sp.LevitatedEnemies.Clear();

            foreach (var e in sp.TimeDilatedEnemies)
            {
                if (e != null) e.PhysicsTimeScale = 1f;
            }
            sp.TimeDilatedEnemies.Clear();

            for (int i = 0; i < sp.CapturedProjectiles.Count; i++)
            {
                var tr = sp.CapturedProjectiles[i];
                if (tr == null) continue;
                var tele = tr.Telegraph;
                tr.Telegraph = null;
                if (tele != null)
                    tele.CompleteAndFadeOut();
                var proj = tr.Proj;
                tr.Proj = null;
                if (proj != null)
                {
                    if (SkillWorldVfx.CanSpawn)
                        VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, proj.transform.position, new Color(1f, 0.55f, 0.25f, 1f), 10, 4.2f, 0.14f);
                    proj.enabled = false;
                    if (proj.gameObject != null)
                        DestroyProjectileObjectSafe(proj.gameObject);
                }
                _trackedEnemyProjectiles.Remove(tr);
            }
            sp.CapturedProjectiles.Clear();

            for (int i = 0; i < sp.VfxNodes.Count; i++)
            {
                if (sp.VfxNodes[i] != null)
                    VfxObjectPoolAndLibrary.ReleaseMeshNode(sp.VfxNodes[i]);
            }
            sp.VfxNodes.Clear();
        }

        private static void DestroyProjectileObjectSafe(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }

        private VfxObjectPoolAndLibrary.PooledVfxNode AcquireSpellVfxNode(
            ActivePhysicsSpell sp,
            VfxMeshKind meshKind,
            VfxShaderKind shaderKind,
            Vector3 pos,
            Quaternion rot,
            Vector3 scale,
            Color primary,
            Color secondary,
            float alpha = 0.65f,
            float emission = 2.4f,
            VfxTextureKind? mainTex = null)
        {
            if (!SkillWorldVfx.CanSpawn) return null;
            var node = VfxObjectPoolAndLibrary.AcquireMeshNode(meshKind, shaderKind, null);
            if (node == null) return null;
            if (node.Tr != null)
            {
                node.Tr.position = pos;
                node.Tr.rotation = rot;
                node.Tr.localScale = scale;
            }
            StyleSpellVfxNode(node, primary, secondary, alpha, emission, mainTex, shaderKind);
            sp.VfxNodes.Add(node);
            return node;
        }

        private static void StyleSpellVfxNode(
            VfxObjectPoolAndLibrary.PooledVfxNode node,
            Color primary,
            Color secondary,
            float alpha,
            float emission,
            VfxTextureKind? mainTex = null,
            VfxShaderKind shaderKind = VfxShaderKind.ErosionSlash)
        {
            if (node == null || node.Mr == null || node.Mpb == null) return;
            float clampedAlpha = Mathf.Clamp(alpha, 0.05f, SkillVfxArchetypeCatalog.MaxSkillMeshAlpha);
            float clampedEmission = Mathf.Clamp(emission, 0.2f, SkillVfxArchetypeCatalog.MaxControlledEmissionPower);
            bool isRealityWave = shaderKind == VfxShaderKind.RealityDistortionWave
                || (node.Mr.sharedMaterial != null && node.Mr.sharedMaterial.shader != null
                    && string.Equals(node.Mr.sharedMaterial.shader.name, "PlanetDiscover/VFX/RealityDistortionWave", StringComparison.Ordinal));
            if (isRealityWave)
            {
                node.Mpb.SetColor(PhysPropRimColor, Color.Lerp(primary, secondary, 0.35f));
                node.Mpb.SetColor(PhysPropInnerTint, new Color(primary.r, primary.g, primary.b, Mathf.Clamp01(clampedAlpha * 0.55f)));
                node.Mpb.SetFloat(PhysPropRimEmission, Mathf.Clamp(clampedEmission, 0.2f, 6.0f));
                node.Mpb.SetFloat(PhysPropAlpha, clampedAlpha);
            }
            else
            {
                node.Mpb.SetColor(PhysPropColor, primary);
                node.Mpb.SetColor(PhysPropAccentColor, secondary);
                node.Mpb.SetColor(PhysPropRimColor, secondary);
                node.Mpb.SetFloat(PhysPropAlpha, clampedAlpha);
                node.Mpb.SetFloat(PhysPropEmissionPower, clampedEmission);
                if (mainTex.HasValue)
                {
                    var tex = VfxObjectPoolAndLibrary.GetTexture(mainTex.Value);
                    if (tex != null) node.Mpb.SetTexture(PhysPropMainTex, tex);
                }
            }
            var noise = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.VoronoiEnergy);
            if (noise != null) node.Mpb.SetTexture(PhysPropNoiseTex, noise);
            node.Mr.SetPropertyBlock(node.Mpb);
        }

        private void ResolveWalkableArenaBounds(out float minX, out float maxX, out float minZ, out float maxZ)
        {
            if (_bossEngaged && _scene != null && _scene.GridC != null)
            {
                _scene.GridC.GetBossArenaWorldAabb(out float bMinX, out float bMinZ, out float bMaxX, out float bMaxZ);
                float inset = BossArenaWallInsetMeters;
                minX = bMinX + inset;
                maxX = bMaxX - inset;
                minZ = bMinZ + inset;
                maxZ = bMaxZ - inset;
                return;
            }
            var nav = Nav;
            if (nav != null && nav.Width > 0 && nav.Height > 0)
            {
                minX = nav.OriginX + nav.TileSize * 0.5f;
                maxX = nav.OriginX + (nav.Width - 0.5f) * nav.TileSize;
                minZ = nav.OriginZ + nav.TileSize * 0.5f;
                maxZ = nav.OriginZ + (nav.Height - 0.5f) * nav.TileSize;
                return;
            }
            Vector3 hp = HeroPos;
            minX = hp.x - 24f;
            maxX = hp.x + 24f;
            minZ = hp.z - 24f;
            maxZ = hp.z + 24f;
        }

        private Vector3 SnapPointToWalkableGround(float x, float z, float fallbackY)
        {
            var nav = Nav;
            float rx = x;
            float rz = z;
            float baseY = fallbackY;
            if (nav != null)
            {
                if (!nav.WorldToCell(rx, rz, out int gx, out int gy) || !nav.IsWalkable(gx, gy))
                {
                    if (EnemyCrowdSteering.FindNearestWalkableWorld(nav, rx, rz, 4, out float sx, out float sz))
                    {
                        rx = sx;
                        rz = sz;
                    }
                }
                if (nav.WorldToCell(rx, rz, out gx, out gy))
                    baseY = nav.CellWorldY(gx, gy);
            }
            float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                new Vector3(rx, baseY, rz), baseY, null, _scene != null ? _scene.HeroTransform : null, 0.8f);
            return new Vector3(rx, groundY, rz);
        }

        private void ApplyExplicitEnemyStatus(WorldEnemy e, StatusEffectType status, string skillId, bool showImmunePopup)
        {
            if (e == null || !IsAlive(e) || status == StatusEffectType.None || !MapStatusRules.IsSupportedOnMap(status)) return;
            var rank = RankOf(e);
            float seconds = MapStatusRules.ResolveDurationFor(skillId, status, rank);
            float popH = Mathf.Min(e.Height, 3.2f) + 0.9f;
            if (seconds <= 0f)
            {
                if (showImmunePopup)
                {
                    StatusPopupText(EnemyPos(e), "Imune", popH);
                    PlanetDiscover.Presentation.Audio.SfxBus.RaiseImmune(EnemyPos(e));
                }
                return;
            }
            var u = EnemyStatus(e, true);
            MapStatusRules.ApplyOrRefresh(u.Statuses, status, seconds);
            AfterEnemyStatus(e, u, status, skillId, popH);
        }

        private void RecordChronoEchoDamage(WorldEnemy e, int dealt, string tag)
        {
            if (e == null || dealt <= 0 || _activePhysicsSpells.Count == 0) return;
            if (string.Equals(tag, ChronoEchoDetonationTag, StringComparison.Ordinal)) return;
            for (int i = 0; i < _activePhysicsSpells.Count; i++)
            {
                var sp = _activePhysicsSpells[i];
                if (!string.Equals(sp.SkillId, PhysicsDefyingSpellRules.ChronoRewindStrikeId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!sp.ChronoRecordedDamage.ContainsKey(e)) continue;
                long sum = (long)sp.ChronoRecordedDamage[e] + dealt;
                sp.ChronoRecordedDamage[e] = sum > int.MaxValue ? int.MaxValue : (int)sum;
                if (SkillWorldVfx.CanSpawn)
                    VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, EnemyPos(e) + Vector3.up * 1.1f, new Color(0.28f, 0.92f, 1f, 1f), 5, 2.8f, 0.09f);
            }
        }

        private bool TryExecutePhysicsDefyingSpell(ClassSkillBarSlotData slot, WorldEnemy target, Vector3 aimPoint)
        {
            if (slot == null || !PhysicsDefyingSpellRules.TryGetSpec(slot.SkillId, out var spec))
                return false;
            if (_heroDeathTimer > 0f || Hero == null) return true;

            RegisterCast(slot);
            _scene?.ClearClickMove();

            Vector3 hp = HeroPos;
            float heroGroundY = _scene != null ? _scene.CurrentHeroGroundY : hp.y;
            Vector3 heroFwd = _scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            heroFwd.y = 0f;
            if (heroFwd.sqrMagnitude < 0.0001f) heroFwd = Vector3.forward;
            heroFwd.Normalize();

            Vector3 resolvedCenter = string.Equals(slot.SkillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase)
                ? new Vector3(hp.x, heroGroundY, hp.z)
                : SnapPointToWalkableGround(aimPoint.x, aimPoint.z, heroGroundY);

            if (!string.Equals(slot.SkillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase))
                _scene?.FaceHeroTowards(resolvedCenter);

            PlaySkillGesture(slot.SkillId, resolvedCenter, slot.Element);
            SkillMultiStageChoreographyDirector.TriggerSkillChoreography(slot.SkillId, hp, resolvedCenter, resolvedCenter.y, Hero != null && Hero.IsSkillTranscended(slot.SkillId));
            SkillCastStart?.Invoke(slot.SkillId, SkillDeliveryType.AreaAtTarget, hp, resolvedCenter);

            Vector3 dir = resolvedCenter - hp;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : heroFwd;

            var sp = new ActivePhysicsSpell
            {
                SkillId = spec.SkillId,
                Slot = slot,
                Spec = spec,
                Origin = new Vector3(hp.x, heroGroundY, hp.z),
                Center = resolvedCenter,
                Direction = dir,
                PrimaryTarget = target,
                Duration = Mathf.Max(0.25f, spec.DurationSeconds)
            };

            if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.GravityInversionId, StringComparison.OrdinalIgnoreCase))
                StartGravityInversionSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.SingularityFoldId, StringComparison.OrdinalIgnoreCase))
                StartSingularityFoldSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.PrismRefractionId, StringComparison.OrdinalIgnoreCase))
                StartPrismRefractionSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.ChronoRewindStrikeId, StringComparison.OrdinalIgnoreCase))
                StartChronoRewindStrikeSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.WormholeAmbushId, StringComparison.OrdinalIgnoreCase))
                StartWormholeAmbushSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.OrbitalRailPrismId, StringComparison.OrdinalIgnoreCase))
                StartOrbitalRailPrismSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.AntimatterCollapseId, StringComparison.OrdinalIgnoreCase))
                StartAntimatterCollapseSpell(sp);
            else if (string.Equals(spec.SkillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase))
                StartZeroGCrystalBloomSpell(sp);

            _activePhysicsSpells.Add(sp);
            return true;
        }

        private void TickPhysicsDefyingSpells(float dt)
        {
            if (_activePhysicsSpells.Count == 0) return;
            PruneTrackedEnemyProjectiles();

            for (int i = _activePhysicsSpells.Count - 1; i >= 0; i--)
            {
                var sp = _activePhysicsSpells[i];
                sp.Elapsed += dt;

                if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.GravityInversionId, StringComparison.OrdinalIgnoreCase))
                    TickGravityInversionSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.SingularityFoldId, StringComparison.OrdinalIgnoreCase))
                    TickSingularityFoldSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.PrismRefractionId, StringComparison.OrdinalIgnoreCase))
                    TickPrismRefractionSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.ChronoRewindStrikeId, StringComparison.OrdinalIgnoreCase))
                    TickChronoRewindStrikeSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.WormholeAmbushId, StringComparison.OrdinalIgnoreCase))
                    TickWormholeAmbushSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.OrbitalRailPrismId, StringComparison.OrdinalIgnoreCase))
                    TickOrbitalRailPrismSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.AntimatterCollapseId, StringComparison.OrdinalIgnoreCase))
                    TickAntimatterCollapseSpell(sp, dt);
                else if (string.Equals(sp.SkillId, PhysicsDefyingSpellRules.ZeroGCrystalBloomId, StringComparison.OrdinalIgnoreCase))
                    TickZeroGCrystalBloomSpell(sp, dt);

                if (sp.Elapsed >= sp.Duration)
                {
                    FinishAndReleasePhysicsSpell(sp, restoreGround: true);
                    _activePhysicsSpells.RemoveAt(i);
                }
            }
        }

        // ===== #1 cro_gravity_inversion: Domo 5.6m, levitação 3.2m Zero-G, impacto sísmico + Stun/Slow =====
        private void StartGravityInversionSpell(ActivePhysicsSpell sp)
        {
            Color c1 = new Color(0.36f, 0.86f, 1.00f, 1f);
            Color c2 = new Color(0.68f, 0.34f, 1.00f, 1f);
            float r = sp.Spec.PrimaryRadiusMeters;

            AcquireSpellVfxNode(sp, VfxMeshKind.DomeHemi, VfxShaderKind.RealityDistortionWave,
                sp.Center, Quaternion.identity, new Vector3(r * 0.85f, 3.2f, r * 0.85f), c2, c1, 0.42f, 2.2f);
            AcquireSpellVfxNode(sp, VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                sp.Center + Vector3.up * 0.35f, Quaternion.identity, new Vector3(r * 0.65f, 1f, r * 0.65f), c1, c2, 0.68f, 2.6f);
            AcquireSpellVfxNode(sp, VfxMeshKind.RuneCastCircle3D, VfxShaderKind.GroundRuneDecal,
                sp.Center + Vector3.up * VfxGroundAlign.DefaultLift, Quaternion.identity, new Vector3(r / 1.2f, 1f, r / 1.2f), c1, c2, 0.65f, 2.1f, VfxTextureKind.QuantumClock);

            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
            for (int i = 0; i < _skillHits.Count; i++)
            {
                var e = _skillCands[_skillHits[i]];
                if (!IsAlive(e)) continue;
                int total = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e), ElementType.Cosmic, out bool crit, out RelativeArc arc);
                total = ApplySkillchain(e, sp.Slot, total, ref crit);
                int liftDmg = Math.Max(1, Mathf.RoundToInt(total * 0.25f));
                int slamDmg = Math.Max(1, total - liftDmg);
                sp.SplitDamages[e] = new[] { liftDmg, slamDmg };
                sp.CachedCrits[e] = crit;
                sp.CachedArcs[e] = arc;

                if (IsPhysicallyDisplaceableEnemy(e))
                {
                    e.IsPhysicsLevitated = true;
                    e.PhysicsLevitationOffsetY = 0.05f;
                    e.AttackImpactTimer = -1f;
                    e.HasPendingArmedAction = false;
                    e.Knockback = Vector3.zero;
                    e.Velocity = Vector3.zero;
                    if (e.Crab != null) e.Crab.SuppressLocomotionSampling = true;
                    sp.LevitatedEnemies.Add(e);
                    sp.OriginalYaw[e] = e.T.eulerAngles.y;
                }

                ApplyHeroDamagePart(e, liftDmg, crit, arc, ElementType.Cosmic, last: false, sp.SkillId, 0);
            }
        }

        private void TickGravityInversionSpell(ActivePhysicsSpell sp, float dt)
        {
            float liftY = PhysicsDefyingSpellRules.ComputeGravityInversionHeight(sp.Elapsed, sp.Duration, sp.Spec.LiftHeightMeters);
            float u = Mathf.Clamp01(sp.Elapsed / Mathf.Max(0.01f, sp.Duration));
            bool inApex = u >= 0.42f && u <= 0.72f;

            if (sp.VfxNodes.Count >= 2 && sp.VfxNodes[1] != null && sp.VfxNodes[1].Tr != null)
            {
                sp.VfxNodes[1].Tr.position = sp.Center + Vector3.up * (0.35f + liftY * 0.92f);
                sp.VfxNodes[1].Tr.Rotate(0f, (inApex ? 28f : 140f) * dt, 0f, Space.World);
            }

            for (int i = sp.LevitatedEnemies.Count - 1; i >= 0; i--)
            {
                var e = sp.LevitatedEnemies[i];
                if (!IsAlive(e) || e.T == null)
                {
                    if (e != null) ForceRestoreEnemyGround(e);
                    sp.LevitatedEnemies.RemoveAt(i);
                    continue;
                }
                e.PhysicsLevitationOffsetY = liftY;
                Vector3 p = e.T.position;
                e.T.position = new Vector3(p.x, e.GroundY + e.FootOffsetY + liftY, p.z);
                float baseYaw = sp.OriginalYaw.TryGetValue(e, out float yw) ? yw : e.T.eulerAngles.y;
                float tilt = inApex ? (14f * Mathf.Sin(sp.Elapsed * 4.5f + i)) : (liftY / Mathf.Max(0.1f, sp.Spec.LiftHeightMeters)) * 10f;
                e.T.rotation = Quaternion.Euler(tilt, baseYaw + (inApex ? sp.Elapsed * 24f : 0f), tilt * 0.6f);
            }

            if (sp.Stage == 0 && sp.Elapsed >= sp.Duration)
            {
                sp.Stage = 1;
                // 1º restaura o solo com segurança ANTES do impacto de cratera
                for (int i = 0; i < sp.LevitatedEnemies.Count; i++)
                    ForceRestoreEnemyGround(sp.LevitatedEnemies[i]);
                sp.LevitatedEnemies.Clear();

                // 2º dano sísmico de cratera (75%) + Stun + Slow em todos no raio (incluindo Bosses!)
                CollectSkillCandidates();
                SkillDeliveryRules.ResolveAreaHits(sp.Center, sp.Spec.PrimaryRadiusMeters, _skillPos, _skillBody, SkillLineClear, _skillHits);
                for (int i = 0; i < _skillHits.Count; i++)
                {
                    var e = _skillCands[_skillHits[i]];
                    if (!IsAlive(e)) continue;
                    int slamDmg;
                    bool crit;
                    RelativeArc arc;
                    if (sp.SplitDamages.TryGetValue(e, out var parts))
                    {
                        slamDmg = parts[1];
                        crit = sp.CachedCrits.TryGetValue(e, out bool c) && c;
                        arc = sp.CachedArcs.TryGetValue(e, out RelativeArc a) ? a : RelativeArc.Front;
                    }
                    else
                    {
                        int tot = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e) * 0.75f, ElementType.Cosmic, out crit, out arc);
                        slamDmg = Math.Max(1, tot);
                    }
                    ApplyHeroDamagePart(e, slamDmg, crit, arc, ElementType.Cosmic, last: true, sp.SkillId, 1);
                    if (IsAlive(e))
                    {
                        ApplyExplicitEnemyStatus(e, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: true);
                        ApplyExplicitEnemyStatus(e, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                    }
                }

                if (SkillWorldVfx.CanSpawn)
                    SkillWorldVfx.GroundShockwave(sp.Center + Vector3.up * 0.08f, sp.Spec.PrimaryRadiusMeters, new Color(0.36f, 0.86f, 1f), new Color(0.68f, 0.34f, 1f), 0.45f);
                HD2DCameraRig.TriggerGlobalMicroShake(0.42f, 0.30f);
                PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, sp.Spec.PrimaryRadiusMeters, 1f);
                SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, sp.Spec.PrimaryRadiusMeters);
            }
        }

        // ===== #2 cav_singularity_fold: Lente gravitacional (curva/absorve projéteis) + puxão clampado + burst cinético =====
        private void StartSingularityFoldSpell(ActivePhysicsSpell sp)
        {
            ResolveWalkableArenaBounds(out sp.MinX, out sp.MaxX, out sp.MinZ, out sp.MaxZ);
            Color c1 = new Color(0.58f, 0.14f, 0.92f, 1f);
            Color c2 = new Color(1.00f, 0.24f, 0.42f, 1f);
            float r = sp.Spec.PrimaryRadiusMeters;

            AcquireSpellVfxNode(sp, VfxMeshKind.VoidSingularityOrb, VfxShaderKind.RefractionOrb,
                sp.Center + Vector3.up * 1.35f, Quaternion.identity, Vector3.one * 1.25f, c1, c2, 0.72f, 2.9f);
            AcquireSpellVfxNode(sp, VfxMeshKind.ShockwaveTorus, VfxShaderKind.RealityDistortionWave,
                sp.Center + Vector3.up * 1.35f, Quaternion.Euler(24f, 0f, 12f), new Vector3(r * 0.45f, 0.9f, r * 0.45f), c2, c1, 0.62f, 2.5f);
            AcquireSpellVfxNode(sp, VfxMeshKind.RuneCastCircle3D, VfxShaderKind.TacticalGroundField,
                sp.Center + Vector3.up * VfxGroundAlign.DefaultLift, Quaternion.identity, new Vector3(r / 1.2f, 1f, r / 1.2f), c1, c2, 0.56f, 2.0f, VfxTextureKind.AnuCircle);
        }

        private void TickSingularityFoldSpell(ActivePhysicsSpell sp, float dt)
        {
            float r = sp.Spec.PrimaryRadiusMeters;
            Vector3 corePos = sp.Center + Vector3.up * 1.35f;

            if (sp.VfxNodes.Count >= 1 && sp.VfxNodes[0] != null && sp.VfxNodes[0].Tr != null)
            {
                sp.VfxNodes[0].Tr.Rotate(0f, 180f * dt, 0f, Space.World);
                float pulse = 1.15f + 0.18f * Mathf.Sin(sp.Elapsed * 10f);
                sp.VfxNodes[0].Tr.localScale = Vector3.one * pulse;
            }
            if (sp.VfxNodes.Count >= 2 && sp.VfxNodes[1] != null && sp.VfxNodes[1].Tr != null)
                sp.VfxNodes[1].Tr.Rotate(0f, -260f * dt, 0f, Space.Self);

            // 1. Lente gravitacional: captura e curva projéteis inimigos (LavaWolfFireSpitProjectile) em órbita espiral (0 dano!)
            for (int i = 0; i < _trackedEnemyProjectiles.Count; i++)
            {
                var tr = _trackedEnemyProjectiles[i];
                if (tr == null || tr.Proj == null) continue;
                if (!tr.Captured)
                {
                    if (tr.Proj.HasImpacted) continue;
                    Vector3 pp = tr.Proj.transform.position;
                    float flatD = FlatDist(pp, sp.Center);
                    if (flatD <= r)
                    {
                        tr.Captured = true;
                        tr.Telegraph?.CompleteAndFadeOut();
                        tr.Telegraph = null;
                        tr.Proj.enabled = false; // interrompe voo linear preservando o visual 3D da bola de fogo em órbita!
                        tr.OrbitAngle = Mathf.Atan2(pp.z - sp.Center.z, pp.x - sp.Center.x);
                        tr.OrbitRadius = Mathf.Clamp(flatD, 0.8f, r);
                        tr.OrbitHeight = Mathf.Max(0.9f, pp.y - sp.Center.y);
                        sp.CapturedProjectiles.Add(tr);
                        sp.AbsorbedProjectiles++;
                        if (Application.isPlaying)
                            FloatingDamageNumberSystem.Spawn(corePos + Vector3.up * 0.9f, 0, DamagePopupKind.Status, false, false, "✦ PROJÉTIL ABSORVIDO!");
                    }
                }
            }

            for (int i = sp.CapturedProjectiles.Count - 1; i >= 0; i--)
            {
                var tr = sp.CapturedProjectiles[i];
                if (tr == null || tr.Proj == null) { sp.CapturedProjectiles.RemoveAt(i); continue; }
                tr.OrbitAngle += 7.5f * dt;
                tr.OrbitRadius = Mathf.MoveTowards(tr.OrbitRadius, 0.45f, 3.8f * dt);
                tr.OrbitHeight = Mathf.MoveTowards(tr.OrbitHeight, 1.35f, 2.4f * dt);
                Vector3 orbitPos = new Vector3(
                    sp.Center.x + Mathf.Cos(tr.OrbitAngle) * tr.OrbitRadius,
                    sp.Center.y + tr.OrbitHeight,
                    sp.Center.z + Mathf.Sin(tr.OrbitAngle) * tr.OrbitRadius);
                Vector3 tangent = new Vector3(-Mathf.Sin(tr.OrbitAngle), 0f, Mathf.Cos(tr.OrbitAngle));
                tr.Proj.transform.position = orbitPos;
                if (tangent.sqrMagnitude > 0.001f)
                    tr.Proj.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            }

            // 2. Puxão gravitacional estritamente clampado aos limites caminháveis da arena (PhysicsDefyingSpellRules.ComputeSingularityClampedPull)
            var nav = Nav;
            float pullStep = 4.6f * dt;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsPhysicallyDisplaceableEnemy(e)) continue;
                Vector3 ep = e.T.position;
                float d = FlatDist(ep, sp.Center);
                if (d > r || d <= 0.75f) continue;

                PhysicsDefyingSpellRules.ComputeSingularityClampedPull(
                    ep.x, ep.z, sp.Center.x, sp.Center.z, Mathf.Min(pullStep, d - 0.72f),
                    sp.MinX, sp.MaxX, sp.MinZ, sp.MaxZ, out float tx, out float tz);

                float nx = tx, nz = tz;
                if (nav != null && !EnemyCrowdSteering.TryMoveOnGrid(nav, ep.x, ep.z, tx - ep.x, tz - ep.z, out nx, out nz))
                    continue;
                ApplyPropCollisionSlide(e, ep.x, ep.z, ref nx, ref nz);
                if (Mathf.Abs(nx - ep.x) > 1e-4f || Mathf.Abs(nz - ep.z) > 1e-4f)
                    SetEnemyGroundPos(e, nx, nz);
            }

            // 3. Pulsos periódicos (t = 0.60s e 1.20s — 20% cada + Slow)
            if ((sp.Stage == 0 && sp.Elapsed >= 0.60f) || (sp.Stage == 1 && sp.Elapsed >= 1.20f))
            {
                int tickIdx = sp.Stage;
                sp.Stage++;
                CollectSkillCandidates();
                SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
                for (int i = 0; i < _skillHits.Count; i++)
                {
                    var e = _skillCands[_skillHits[i]];
                    if (!IsAlive(e)) continue;
                    int tickDmg = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e) * 0.20f, ElementType.Dark, out bool crit, out RelativeArc arc);
                    ApplyHeroDamagePart(e, Math.Max(1, tickDmg), crit, arc, ElementType.Dark, last: false, sp.SkillId, tickIdx);
                    if (IsAlive(e)) ApplyExplicitEnemyStatus(e, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                }
            }

            // 4. Detonação cinética para fora no fim (t >= 1.80s)
            if (sp.Stage < 3 && sp.Elapsed >= sp.Duration)
            {
                sp.Stage = 3;
                float absorbedBonus = 1f + Mathf.Min(0.30f, sp.AbsorbedProjectiles * 0.10f);
                CollectSkillCandidates();
                SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
                for (int i = 0; i < _skillHits.Count; i++)
                {
                    var e = _skillCands[_skillHits[i]];
                    if (!IsAlive(e)) continue;
                    int burstDmg = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e) * 0.60f * absorbedBonus, ElementType.Dark, out bool crit, out RelativeArc arc);
                    burstDmg = ApplySkillchain(e, sp.Slot, burstDmg, ref crit);
                    ApplyHeroDamagePart(e, Math.Max(1, burstDmg), crit, arc, ElementType.Dark, last: true, sp.SkillId, 2);
                    if (IsAlive(e))
                    {
                        ApplyExplicitEnemyStatus(e, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: true);
                        ApplyExplicitEnemyStatus(e, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                        if (IsPhysicallyDisplaceableEnemy(e))
                        {
                            Vector3 away = e.T.position - sp.Center;
                            away.y = 0f;
                            if (away.sqrMagnitude > 0.001f)
                                e.Knockback += away.normalized * 1.35f;
                        }
                    }
                }
                if (SkillWorldVfx.CanSpawn)
                    SkillWorldVfx.GroundShockwave(sp.Center + Vector3.up * 0.08f, r, new Color(1f, 0.24f, 0.42f), new Color(0.58f, 0.14f, 0.92f), 0.42f);
                HD2DCameraRig.TriggerGlobalMicroShake(0.45f, 0.30f);
                PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r, 1f);
                SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r);
            }
        }

        // ===== #3 hol_prism_refraction: 3 Prismas Flutuantes triangulando feixes cromáticos A->B->C->Alvo ×3 =====
        private void StartPrismRefractionSpell(ActivePhysicsSpell sp)
        {
            if (sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget))
                sp.Center = GroundAt(sp.PrimaryTarget);

            float r = sp.Spec.PrimaryRadiusMeters;
            sp.PrismVertices = new Vector3[3];
            Color[] prismCols =
            {
                new Color(1.00f, 0.32f, 0.56f, 1f),
                new Color(0.28f, 0.92f, 1.00f, 1f),
                new Color(1.00f, 0.86f, 0.36f, 1f)
            };

            for (int i = 0; i < 3; i++)
            {
                float rad = (i * 120f) * Mathf.Deg2Rad;
                Vector3 v = sp.Center + new Vector3(Mathf.Cos(rad) * r, 1.65f, Mathf.Sin(rad) * r);
                sp.PrismVertices[i] = v;
                AcquireSpellVfxNode(sp, VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.RefractionOrb,
                    v, Quaternion.Euler(0f, i * 120f, 0f), Vector3.one * 0.95f, prismCols[i], Color.white, 0.70f, 2.7f);
            }

            // Pré-calcula divisão cromática exata (ComputePrismBounceDamageSplit: soma 100% preservada em 3 impactos!)
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(sp.Center, 2.4f, _skillPos, _skillBody, SkillLineClear, _skillHits);
            if (sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget))
                CachePrismSplitForEnemy(sp, sp.PrimaryTarget);
            for (int i = 0; i < _skillHits.Count; i++)
            {
                var e = _skillCands[_skillHits[i]];
                if (IsAlive(e) && !sp.SplitDamages.ContainsKey(e))
                    CachePrismSplitForEnemy(sp, e);
            }
        }

        private void CachePrismSplitForEnemy(ActivePhysicsSpell sp, WorldEnemy e)
        {
            int total = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e), ElementType.Light, out bool crit, out RelativeArc arc);
            total = ApplySkillchain(e, sp.Slot, total, ref crit);
            sp.SplitDamages[e] = PhysicsDefyingSpellRules.ComputePrismBounceDamageSplit(total, Math.Max(1, sp.Spec.MultiHitCount));
            sp.CachedCrits[e] = crit;
            sp.CachedArcs[e] = arc;
        }

        private void TickPrismRefractionSpell(ActivePhysicsSpell sp, float dt)
        {
            if (sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget))
                sp.Center = GroundAt(sp.PrimaryTarget);

            if (sp.PrismVertices != null)
            {
                float r = sp.Spec.PrimaryRadiusMeters;
                for (int i = 0; i < 3 && i < sp.VfxNodes.Count; i++)
                {
                    float ang = (i * 120f + sp.Elapsed * 42f) * Mathf.Deg2Rad;
                    float bob = 1.65f + 0.16f * Mathf.Sin(sp.Elapsed * 5.2f + i * 2.1f);
                    sp.PrismVertices[i] = sp.Center + new Vector3(Mathf.Cos(ang) * r, bob, Mathf.Sin(ang) * r);
                    if (sp.VfxNodes[i] != null && sp.VfxNodes[i].Tr != null)
                    {
                        sp.VfxNodes[i].Tr.position = sp.PrismVertices[i];
                        sp.VfxNodes[i].Tr.Rotate(0f, 110f * dt, 0f, Space.World);
                    }
                }
            }

            float[] fireAt = { 0.18f, 0.56f, 0.94f };
            Color[] beamCols =
            {
                new Color(1.00f, 0.30f, 0.55f, 1f),
                new Color(0.24f, 0.94f, 1.00f, 1f),
                new Color(1.00f, 0.88f, 0.34f, 1f)
            };

            while (sp.Stage < fireAt.Length && sp.Elapsed >= fireAt[sp.Stage])
            {
                int k = sp.Stage++;
                Color bc = beamCols[k % beamCols.Length];
                Vector3 tgtPt = sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget)
                    ? (EnemyPos(sp.PrimaryTarget) + Vector3.up * 1.1f)
                    : (sp.Center + Vector3.up * 1.1f);
                Vector3 pA = sp.PrismVertices[0];
                Vector3 pB = sp.PrismVertices[1];
                Vector3 pC = sp.PrismVertices[2];
                Vector3 heroOrigin = HeroPos + Vector3.up * 1.25f;

                SpawnPrismBeamSegment(sp, heroOrigin, pA, bc);
                SpawnPrismBeamSegment(sp, pA, pB, bc);
                SpawnPrismBeamSegment(sp, pB, pC, bc);
                SpawnPrismBeamSegment(sp, pC, tgtPt, Color.Lerp(bc, Color.white, 0.35f));

                SkillChainJump?.Invoke(sp.SkillId, pA, pB);
                SkillChainJump?.Invoke(sp.SkillId, pB, pC);
                SkillChainJump?.Invoke(sp.SkillId, pC, tgtPt);

                CollectSkillCandidates();
                SkillDeliveryRules.ResolveAreaHits(sp.Center, 2.2f, _skillPos, _skillBody, SkillLineClear, _skillHits);
                var struck = new List<WorldEnemy>(4);
                if (sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget)) struck.Add(sp.PrimaryTarget);
                for (int i = 0; i < _skillHits.Count; i++)
                {
                    var cand = _skillCands[_skillHits[i]];
                    if (IsAlive(cand) && !struck.Contains(cand)) struck.Add(cand);
                }

                for (int i = 0; i < struck.Count; i++)
                {
                    var foe = struck[i];
                    if (!sp.SplitDamages.ContainsKey(foe))
                        CachePrismSplitForEnemy(sp, foe);
                    var parts = sp.SplitDamages[foe];
                    int dmg = k < parts.Length ? parts[k] : parts[parts.Length - 1];
                    bool crit = sp.CachedCrits.TryGetValue(foe, out bool c) && c;
                    RelativeArc arc = sp.CachedArcs.TryGetValue(foe, out RelativeArc a) ? a : RelativeArc.Front;
                    ApplyHeroDamagePart(foe, dmg, crit, arc, ElementType.Light, last: k == 2, sp.SkillId, k);
                    if (IsAlive(foe))
                    {
                        if (k == 0) ApplyExplicitEnemyStatus(foe, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                        if (k == 2) ApplyExplicitEnemyStatus(foe, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: true);
                    }
                }

                if (k == 2)
                {
                    PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, 2.2f, 1f);
                    SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, 2.2f);
                }
            }
        }

        private void SpawnPrismBeamSegment(ActivePhysicsSpell sp, Vector3 a, Vector3 b, Color col)
        {
            Vector3 diff = b - a;
            float dist = diff.magnitude;
            if (dist < 0.05f) return;
            Quaternion rot = Quaternion.LookRotation(diff / dist, Vector3.up);
            AcquireSpellVfxNode(sp, VfxMeshKind.BeamTube, VfxShaderKind.EnergyFresnel,
                a, rot, new Vector3(0.14f, 0.14f, dist), col, Color.white, 0.68f, 2.8f);
            if (SkillWorldVfx.CanSpawn)
                SkillWorldVfx.ChainArc(a, b, col);
        }

        // ===== #4 ora_chrono_rewind_strike: Zona de dilatação local 0.18x (escala local por inimigo) + gravação 2.2s + Eco Temporal =====
        private void StartChronoRewindStrikeSpell(ActivePhysicsSpell sp)
        {
            Color c1 = new Color(0.28f, 0.90f, 1.00f, 1f);
            Color c2 = new Color(1.00f, 0.84f, 0.36f, 1f);
            float r = sp.Spec.PrimaryRadiusMeters;

            AcquireSpellVfxNode(sp, VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                sp.Center + Vector3.up * 0.28f, Quaternion.identity, new Vector3(r * 0.72f, 1f, r * 0.72f), c1, c2, 0.68f, 2.5f);
            AcquireSpellVfxNode(sp, VfxMeshKind.RuneCastCircle3D, VfxShaderKind.GroundRuneDecal,
                sp.Center + Vector3.up * VfxGroundAlign.DefaultLift, Quaternion.identity, new Vector3(r / 1.2f, 1f, r / 1.2f), c2, c1, 0.62f, 2.2f, VfxTextureKind.QuantumClock);
            AcquireSpellVfxNode(sp, VfxMeshKind.DomeHemi, VfxShaderKind.RealityDistortionWave,
                sp.Center, Quaternion.identity, new Vector3(r * 0.82f, 2.6f, r * 0.82f), c1, c2, 0.30f, 1.8f);

            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
            for (int i = 0; i < _skillHits.Count; i++)
            {
                var e = _skillCands[_skillHits[i]];
                if (!IsAlive(e)) continue;
                int markDmg = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e) * 0.40f, ElementType.Cosmic, out bool crit, out RelativeArc arc);
                markDmg = Math.Max(1, markDmg);
                sp.ChronoRecordedDamage[e] = 0; // inicializa chave antes de ApplyHeroDamagePart para registrar o golpe inicial!
                ApplyHeroDamagePart(e, markDmg, crit, arc, ElementType.Cosmic, last: false, sp.SkillId, 0);
                if (IsAlive(e))
                {
                    e.PhysicsTimeScale = sp.Spec.TimeDilationScale;
                    sp.TimeDilatedEnemies.Add(e);
                    ApplyExplicitEnemyStatus(e, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: false);
                }
            }
        }

        private void TickChronoRewindStrikeSpell(ActivePhysicsSpell sp, float dt)
        {
            float r = sp.Spec.PrimaryRadiusMeters;
            if (sp.VfxNodes.Count >= 1 && sp.VfxNodes[0] != null && sp.VfxNodes[0].Tr != null)
            {
                float spinSpeed = sp.Elapsed < sp.Duration - 0.15f ? (18f * sp.Spec.TimeDilationScale) : -720f;
                sp.VfxNodes[0].Tr.Rotate(0f, spinSpeed * dt, 0f, Space.World);
            }

            // Mantém dilatação local 0.18x (sem tocar no relógio global do jogo) para inimigos dentro da zona; restaura ao sair
            CollectSkillCandidates();
            for (int i = 0; i < _skillCands.Count; i++)
            {
                var e = _skillCands[i];
                if (!IsAlive(e)) continue;
                float extraBody = e.IsBoss ? BossBodyExtra : 0f;
                bool inside = FlatDist(sp.Center, GroundAt(e)) <= r + extraBody;
                if (inside)
                {
                    e.PhysicsTimeScale = sp.Spec.TimeDilationScale;
                    sp.TimeDilatedEnemies.Add(e);
                    if (!sp.ChronoRecordedDamage.ContainsKey(e))
                        sp.ChronoRecordedDamage[e] = 0;
                }
                else if (sp.TimeDilatedEnemies.Remove(e))
                {
                    e.PhysicsTimeScale = 1f;
                }
            }

            if (sp.Stage == 0 && sp.Elapsed >= sp.Duration)
            {
                sp.Stage = 1;
                // 1º restaura PhysicsTimeScale = 1f para TODOS
                foreach (var e in sp.TimeDilatedEnemies)
                {
                    if (e != null) e.PhysicsTimeScale = 1f;
                }
                sp.TimeDilatedEnemies.Clear();

                // 2º detonação simultânea de Eco Temporal com PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage
                var targets = new List<WorldEnemy>(sp.ChronoRecordedDamage.Keys);
                for (int i = 0; i < targets.Count; i++)
                {
                    var e = targets[i];
                    if (!IsAlive(e)) continue;
                    int recorded = sp.ChronoRecordedDamage[e];
                    if (recorded <= 0) continue;
                    int echoDmg = PhysicsDefyingSpellRules.ComputeChronoEchoDetonationDamage(recorded, sp.Spec.EchoDamageRatio);
                    if (echoDmg <= 0) continue;
                    if (Application.isPlaying)
                        FloatingDamageNumberSystem.Spawn(EnemyPos(e) + Vector3.up * (Mathf.Min(e.Height, 3.2f) + 0.85f), 0, DamagePopupKind.Status, true, false, "✦ ECO TEMPORAL!");
                    ApplyHeroDamagePart(e, echoDmg, crit: true, RelativeArc.Front, ElementType.Cosmic, last: true, ChronoEchoDetonationTag, 1);
                    if (IsAlive(e))
                        ApplyExplicitEnemyStatus(e, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: true);
                }

                if (SkillWorldVfx.CanSpawn)
                    SkillWorldVfx.GroundShockwave(sp.Center + Vector3.up * 0.08f, r, new Color(1f, 0.84f, 0.36f), new Color(0.28f, 0.90f, 1f), 0.42f);
                HD2DCameraRig.TriggerGlobalMicroShake(0.36f, 0.25f);
                PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r, 1f);
                SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r);
            }
        }

        // ===== #5 esp_wormhole_ambush: Portais Gêmeos A (herói) / B (costas do alvo mais distante) + Crítico Garantido COSTAS =====
        private void StartWormholeAmbushSpell(ActivePhysicsSpell sp)
        {
            Vector3 hp = sp.Origin;
            Vector3 dir = sp.Direction;
            float maxCorridor = Mathf.Max(7.0f, sp.Spec.SecondaryRangeMeters);
            float halfW = sp.Spec.PrimaryRadiusMeters;

            // Encontra o inimigo mais distante no corredor (7m–12m) como âncora do Portal B
            CollectSkillCandidates();
            WorldEnemy furthest = null;
            float furthestDist = -1f;
            for (int i = 0; i < _skillCands.Count; i++)
            {
                var e = _skillCands[i];
                if (!IsAlive(e)) continue;
                Vector3 rel = GroundAt(e) - hp;
                rel.y = 0f;
                float proj = Vector3.Dot(rel, dir);
                if (proj < -0.5f || proj > maxCorridor) continue;
                float perp = Mathf.Abs(rel.x * dir.z - rel.z * dir.x);
                if (perp > halfW + _skillBody[i] + 1.2f) continue;
                if (proj > furthestDist)
                {
                    furthestDist = proj;
                    furthest = e;
                }
            }

            if (furthest == null && sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget))
                furthest = sp.PrimaryTarget;

            sp.PortalA = hp + dir * 1.15f + Vector3.up * 1.15f;

            Vector3 anchorPos;
            Vector3 anchorFwd;
            if (furthest != null && furthest.T != null)
            {
                anchorPos = GroundAt(furthest);
                anchorFwd = furthest.T.forward;
                anchorFwd.y = 0f;
                if (anchorFwd.sqrMagnitude < 0.0001f) anchorFwd = dir;
                anchorFwd.Normalize();
            }
            else
            {
                anchorPos = SnapPointToWalkableGround(hp.x + dir.x * 7.5f, hp.z + dir.z * 7.5f, hp.y);
                anchorFwd = dir;
            }

            PhysicsDefyingSpellRules.ComputeWormholeExitPosition(
                anchorPos.x, anchorPos.z, anchorFwd.x, anchorFwd.z, 1.45f, out float exitX, out float exitZ);
            Vector3 portalBGround = SnapPointToWalkableGround(exitX, exitZ, anchorPos.y);
            sp.PortalB = portalBGround + Vector3.up * 1.15f;

            Color c1 = new Color(1.00f, 0.24f, 0.78f, 1f);
            Color c2 = new Color(0.24f, 0.94f, 1.00f, 1f);
            Vector3 toBack = anchorPos - portalBGround;
            toBack.y = 0f;
            Quaternion rotA = Quaternion.LookRotation(dir, Vector3.up);
            Quaternion rotB = toBack.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toBack.normalized, Vector3.up) : Quaternion.LookRotation(-dir, Vector3.up);

            AcquireSpellVfxNode(sp, VfxMeshKind.WormholePortalRing, VfxShaderKind.RealityDistortionWave,
                sp.PortalA, rotA, Vector3.one * 1.15f, c1, c2, 0.72f, 2.9f);
            AcquireSpellVfxNode(sp, VfxMeshKind.WormholePortalRing, VfxShaderKind.RealityDistortionWave,
                sp.PortalB, rotB, Vector3.one * 1.25f, c2, c1, 0.72f, 2.9f);

            // Seleciona todos os inimigos no corredor A -> B e pré-calcula CRÍTICO GARANTIDO PELAS COSTAS!
            float corridorLen = Mathf.Max(7.0f, FlatDist(hp, anchorPos) + 1.5f);
            SkillDeliveryRules.ResolveLineHits(hp, dir, corridorLen, halfW, _skillPos, _skillBody, SkillLineClear, _skillHits);
            var corridorEnemies = new List<WorldEnemy>(8);
            for (int i = 0; i < _skillHits.Count; i++)
            {
                var foe = _skillCands[_skillHits[i]];
                if (IsAlive(foe) && !corridorEnemies.Contains(foe)) corridorEnemies.Add(foe);
            }
            if (furthest != null && IsAlive(furthest) && !corridorEnemies.Contains(furthest))
                corridorEnemies.Add(furthest);

            for (int i = 0; i < corridorEnemies.Count; i++)
            {
                var foe = corridorEnemies[i];
                int total = ComputeSkillTotalDamage(foe, SkillPowerAgainst(sp.Slot, foe), ElementType.Dark, out bool crit, out RelativeArc arc, forceBackCrit: true);
                total = ApplySkillchain(foe, sp.Slot, total, ref crit);
                sp.SplitDamages[foe] = SkillHitRules.SplitTotal(total, Math.Max(1, sp.Spec.MultiHitCount));
                sp.CachedCrits[foe] = true; // Crítico Garantido pelas Costas!
                sp.CachedArcs[foe] = RelativeArc.Back;
                sp.ChainTargets.Add(foe);
            }
        }

        private void TickWormholeAmbushSpell(ActivePhysicsSpell sp, float dt)
        {
            // Anima rotação sutil dos portais
            for (int i = 0; i < 2 && i < sp.VfxNodes.Count; i++)
            {
                if (sp.VfxNodes[i] != null && sp.VfxNodes[i].Tr != null)
                    sp.VfxNodes[i].Tr.Rotate(0f, 0f, (i == 0 ? 120f : -120f) * dt, Space.Self);
            }

            float[] waveTimes = { 0.14f, 0.36f };
            Color c1 = new Color(1.00f, 0.24f, 0.78f, 1f);
            Color c2 = new Color(0.24f, 0.94f, 1.00f, 1f);

            while (sp.Stage < waveTimes.Length && sp.Elapsed >= waveTimes[sp.Stage])
            {
                int wave = sp.Stage++;
                AcquireSpellVfxNode(sp, VfxMeshKind.CrescentWave3D, VfxShaderKind.ErosionSlash,
                    sp.PortalA, Quaternion.LookRotation(sp.Direction, Vector3.up), Vector3.one * 1.05f, c1, c2, 0.70f, 2.7f);

                for (int i = 0; i < sp.ChainTargets.Count; i++)
                {
                    var foe = sp.ChainTargets[i];
                    if (!IsAlive(foe)) continue;
                    Vector3 ep = EnemyPos(foe) + Vector3.up * 1.1f;
                    Vector3 backDir = ep - sp.PortalB;
                    backDir.y = 0f;
                    Quaternion slashRot = backDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(backDir.normalized, Vector3.up) : Quaternion.identity;
                    AcquireSpellVfxNode(sp, wave == 0 ? VfxMeshKind.CrescentWave3D : VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash,
                        ep, slashRot, Vector3.one * 1.15f, c2, c1, 0.70f, 2.8f);

                    var parts = sp.SplitDamages[foe];
                    int dmg = wave < parts.Length ? parts[wave] : parts[parts.Length - 1];
                    ApplyHeroDamagePart(foe, dmg, crit: true, RelativeArc.Back, ElementType.Dark, last: wave == waveTimes.Length - 1, sp.SkillId, wave);
                    if (wave == 0 && IsAlive(foe))
                        ApplyExplicitEnemyStatus(foe, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: false);
                }

                if (wave == waveTimes.Length - 1)
                {
                    PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.PortalB, sp.Spec.PrimaryRadiusMeters, 1f);
                    SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.PortalB, sp.Spec.PrimaryRadiusMeters);
                }
            }
        }

        // ===== #6 ati_orbital_rail_prism: Coluna orbital vertical + lança hipercinética + 3 ondas + Chain Lightning =====
        private void StartOrbitalRailPrismSpell(ActivePhysicsSpell sp)
        {
            if (sp.PrimaryTarget != null && IsAlive(sp.PrimaryTarget))
                sp.Center = GroundAt(sp.PrimaryTarget);

            Color c1 = new Color(0.24f, 0.91f, 1.00f, 1f);
            Color c2 = new Color(0.90f, 0.98f, 1.00f, 1f);
            float r = sp.Spec.PrimaryRadiusMeters;

            // Stage 1: Coluna orbital vertical usando BeamTube do pool de malhas 3D AAA
            AcquireSpellVfxNode(sp, VfxMeshKind.BeamTube, VfxShaderKind.EnergyFresnel,
                sp.Center + Vector3.up * 18f, Quaternion.LookRotation(Vector3.down, Vector3.forward),
                new Vector3(r, r, 18f), c1, c2, 0.45f, 2.0f);
            AcquireSpellVfxNode(sp, VfxMeshKind.RuneCastCircle3D, VfxShaderKind.TacticalGroundField,
                sp.Center + Vector3.up * VfxGroundAlign.DefaultLift, Quaternion.identity,
                new Vector3(r / 1.2f, 1f, r / 1.2f), c1, c2, 0.65f, 2.2f, VfxTextureKind.QuantumClock);
        }

        private void TickOrbitalRailPrismSpell(ActivePhysicsSpell sp, float dt)
        {
            Color c1 = new Color(0.24f, 0.91f, 1.00f, 1f);
            Color c2 = new Color(0.92f, 0.98f, 1.00f, 1f);
            float r = sp.Spec.PrimaryRadiusMeters;

            // Estágio 1 (0..0.38s): comprime luz ambiente para dentro da coluna de trava orbital
            if (sp.Stage == 0)
            {
                float u = Mathf.Clamp01(sp.Elapsed / 0.38f);
                float curR = Mathf.Lerp(r, 0.42f, u * u);
                if (sp.VfxNodes.Count >= 1 && sp.VfxNodes[0] != null && sp.VfxNodes[0].Tr != null)
                    sp.VfxNodes[0].Tr.localScale = new Vector3(curR, curR, 18f);
                if (sp.VfxNodes.Count >= 2 && sp.VfxNodes[1] != null && sp.VfxNodes[1].Tr != null)
                {
                    float gs = Mathf.Lerp(r / 1.2f, 0.45f, u);
                    sp.VfxNodes[1].Tr.localScale = new Vector3(gs, 1f, gs);
                    sp.VfxNodes[1].Tr.Rotate(0f, 240f * dt, 0f, Space.World);
                }

                if (sp.Elapsed >= 0.38f)
                {
                    sp.Stage = 1;
                    // Estágio 2: Queda da lança cinética hiperveloz
                    AcquireSpellVfxNode(sp, VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash,
                        sp.Center + Vector3.up * 18f, Quaternion.LookRotation(Vector3.down, Vector3.forward),
                        new Vector3(0.85f, 0.85f, 18f), c2, c1, 0.72f, 3.0f);
                    AcquireSpellVfxNode(sp, VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing,
                        sp.Center + Vector3.up * 0.12f, Quaternion.identity, new Vector3(r * 0.85f, 0.8f, r * 0.85f), c1, c2, 0.68f, 2.8f);
                    if (SkillWorldVfx.CanSpawn)
                        SkillWorldVfx.GroundShockwave(sp.Center + Vector3.up * 0.08f, r, c1, c2, 0.36f);
                    HD2DCameraRig.TriggerGlobalMicroShake(0.48f, 0.32f);

                    CollectSkillCandidates();
                    SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
                    WorldEnemy anchor = null;
                    int primaryBaseDmg = 0;
                    for (int i = 0; i < _skillHits.Count; i++)
                    {
                        var e = _skillCands[_skillHits[i]];
                        if (!IsAlive(e)) continue;
                        int dmg = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e), ElementType.Lightning, out bool crit, out RelativeArc arc);
                        dmg = ApplySkillchain(e, sp.Slot, dmg, ref crit);
                        if (anchor == null) { anchor = e; primaryBaseDmg = dmg; }
                        ApplyHeroDamagePart(e, dmg, crit, arc, ElementType.Lightning, last: true, sp.SkillId, 0);
                        if (IsAlive(e))
                        {
                            ApplyExplicitEnemyStatus(e, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: true);
                            ApplyExplicitEnemyStatus(e, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                        }
                    }

                    // Prepara cadeia fractal de relâmpago (até MultiHitCount = 4 alvos)
                    if (anchor != null && primaryBaseDmg > 0)
                    {
                        sp.PrimaryBaseDamage = primaryBaseDmg;
                        sp.ChainTargets.Add(anchor);
                        WorldEnemy prev = anchor;
                        int maxTargets = Math.Max(1, sp.Spec.MultiHitCount);
                        while (sp.ChainTargets.Count < maxTargets)
                        {
                            WorldEnemy next = null;
                            float bestD = 7.5f;
                            Vector3 prevPos = GroundAt(prev);
                            for (int i = 0; i < _skillCands.Count; i++)
                            {
                                var cand = _skillCands[i];
                                if (!IsAlive(cand) || sp.ChainTargets.Contains(cand)) continue;
                                float d = FlatDist(prevPos, GroundAt(cand));
                                if (d < bestD) { bestD = d; next = cand; }
                            }
                            if (next == null) break;
                            sp.ChainTargets.Add(next);
                            prev = next;
                        }
                    }

                    PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r, 1f);
                    SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r);
                }
            }

            // Ondas concêntricas 2 e 3 (0.50s e 0.62s) + saltos de relâmpago fractal (0.46s, 0.56s, 0.66s)
            float[] chainTimes = { 0.46f, 0.56f, 0.66f };
            while (sp.Stage >= 1 && sp.Stage <= chainTimes.Length && sp.Elapsed >= chainTimes[sp.Stage - 1])
            {
                int jumpIdx = sp.Stage; // 1, 2, 3
                sp.Stage++;

                if (SkillWorldVfx.CanSpawn && jumpIdx <= 2)
                    SkillWorldVfx.GroundShockwave(sp.Center + Vector3.up * 0.08f, r * (1f + jumpIdx * 0.25f), c1, c2, 0.30f);

                if (jumpIdx < sp.ChainTargets.Count)
                {
                    var src = sp.ChainTargets[jumpIdx - 1];
                    var dst = sp.ChainTargets[jumpIdx];
                    if (IsAlive(dst))
                    {
                        Vector3 a = (src != null && src.T != null ? EnemyPos(src) : sp.Center) + Vector3.up * 1.1f;
                        Vector3 b = EnemyPos(dst) + Vector3.up * 1.1f;
                        Vector3 diff = b - a;
                        float dist = diff.magnitude;
                        if (dist > 0.05f)
                        {
                            AcquireSpellVfxNode(sp, VfxMeshKind.ChainLightningRibbon, VfxShaderKind.FractalLightningArc,
                                a, Quaternion.LookRotation(diff / dist, Vector3.up), new Vector3(0.32f, 0.32f, dist), c1, c2, 0.72f, 2.9f);
                        }
                        if (SkillWorldVfx.CanSpawn) SkillWorldVfx.ChainArc(a, b, c1);
                        SkillChainJump?.Invoke(sp.SkillId, a, b);

                        int jumpDmg = PhysicsDefyingSpellRules.ComputeOrbitalRailChainFalloff(
                            sp.PrimaryBaseDamage, jumpIdx, sp.Spec.ChainFalloffPerJump, 0.35f);
                        ApplyHeroDamagePart(dst, jumpDmg, crit: false, RelativeArc.Front, ElementType.Lightning, last: jumpIdx == sp.ChainTargets.Count - 1, sp.SkillId, jumpIdx);
                        if (IsAlive(dst))
                            ApplyExplicitEnemyStatus(dst, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                    }
                }
            }
        }

        // ===== #7 arc_antimatter_collapse: Micro-estrela implodindo -> explosão tripla (Burn + Slow + Chain Shock) =====
        private void StartAntimatterCollapseSpell(ActivePhysicsSpell sp)
        {
            Vector3 starPos = sp.Center + Vector3.up * sp.Spec.LiftHeightMeters;
            Color fireC = new Color(1.00f, 0.44f, 0.14f, 1f);
            Color iceC = new Color(0.28f, 0.90f, 1.00f, 1f);
            Color shockC = new Color(0.70f, 0.32f, 1.00f, 1f);

            AcquireSpellVfxNode(sp, VfxMeshKind.VoidSingularityOrb, VfxShaderKind.RefractionOrb,
                starPos, Quaternion.identity, Vector3.one * 2.15f, shockC, fireC, 0.72f, 2.9f);
            AcquireSpellVfxNode(sp, VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                starPos, Quaternion.Euler(25f, 0f, 0f), Vector3.one * 2.4f, fireC, Color.white, 0.62f, 2.5f);
            AcquireSpellVfxNode(sp, VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                starPos, Quaternion.Euler(-25f, 60f, 20f), Vector3.one * 2.4f, iceC, Color.white, 0.62f, 2.5f);
            AcquireSpellVfxNode(sp, VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                starPos, Quaternion.Euler(10f, 120f, -30f), Vector3.one * 2.4f, shockC, Color.white, 0.62f, 2.5f);
        }

        private void TickAntimatterCollapseSpell(ActivePhysicsSpell sp, float dt)
        {
            Vector3 starPos = sp.Center + Vector3.up * sp.Spec.LiftHeightMeters;
            float r = sp.Spec.PrimaryRadiusMeters;

            // Estágio 1 (0..0.65s): compressão da micro-estrela de 2.15 -> 0.28
            if (sp.Elapsed < 0.65f)
            {
                float u = Mathf.Clamp01(sp.Elapsed / 0.65f);
                float coreScale = Mathf.Lerp(2.15f, 0.28f, u * u);
                float haloScale = Mathf.Lerp(2.4f, 0.35f, u);
                if (sp.VfxNodes.Count >= 1 && sp.VfxNodes[0] != null && sp.VfxNodes[0].Tr != null)
                {
                    sp.VfxNodes[0].Tr.localScale = Vector3.one * coreScale;
                    sp.VfxNodes[0].Tr.Rotate(0f, 220f * dt, 0f, Space.World);
                }
                for (int i = 1; i <= 3 && i < sp.VfxNodes.Count; i++)
                {
                    if (sp.VfxNodes[i] != null && sp.VfxNodes[i].Tr != null)
                    {
                        sp.VfxNodes[i].Tr.localScale = Vector3.one * haloScale;
                        sp.VfxNodes[i].Tr.Rotate(90f * dt, (180f + i * 45f) * dt, 0f, Space.Self);
                    }
                }
                return;
            }

            // Estágio 2 (0.65s, 0.90s, 1.15s): Inversão tripla elemental (ComputeAntimatterTripleBurst [30%, 30%, 40%])
            float[] burstTimes = { 0.65f, 0.90f, 1.15f };
            while (sp.Stage < burstTimes.Length && sp.Elapsed >= burstTimes[sp.Stage])
            {
                int b = sp.Stage++;
                if (b == 0)
                {
                    CollectSkillCandidates();
                    SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
                    for (int i = 0; i < _skillHits.Count; i++)
                    {
                        var e = _skillCands[_skillHits[i]];
                        if (!IsAlive(e)) continue;
                        int total = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e), ElementType.Cosmic, out bool crit, out RelativeArc arc);
                        total = ApplySkillchain(e, sp.Slot, total, ref crit);
                        sp.SplitDamages[e] = PhysicsDefyingSpellRules.ComputeAntimatterTripleBurst(total);
                        sp.CachedCrits[e] = crit;
                        sp.CachedArcs[e] = arc;
                        sp.ChainTargets.Add(e);
                    }
                }

                ElementType burstEl = b == 0 ? ElementType.Fire : (b == 1 ? ElementType.Ice : ElementType.Lightning);
                Color bc1 = b == 0 ? new Color(1.00f, 0.42f, 0.14f, 1f) : (b == 1 ? new Color(0.28f, 0.90f, 1.00f, 1f) : new Color(0.72f, 0.34f, 1.00f, 1f));
                Color bc2 = Color.white;

                if (b == 0)
                    AcquireSpellVfxNode(sp, VfxMeshKind.DomeHemi, VfxShaderKind.RealityDistortionWave,
                        sp.Center, Quaternion.identity, new Vector3(r * 0.78f, 3.0f, r * 0.78f), bc1, bc2, 0.48f, 2.6f);
                AcquireSpellVfxNode(sp, VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing,
                    starPos * 0.35f + sp.Center * 0.65f, Quaternion.identity, new Vector3(r * (0.65f + b * 0.18f), 0.9f, r * (0.65f + b * 0.18f)), bc1, bc2, 0.66f, 2.8f);
                if (SkillWorldVfx.CanSpawn)
                    SkillWorldVfx.GroundShockwave(sp.Center + Vector3.up * 0.08f, r * (0.75f + b * 0.15f), bc1, bc2, 0.36f);

                for (int i = 0; i < sp.ChainTargets.Count; i++)
                {
                    var e = sp.ChainTargets[i];
                    if (!IsAlive(e) || !sp.SplitDamages.TryGetValue(e, out var stages)) continue;
                    int dmg = stages[b];
                    bool crit = sp.CachedCrits.TryGetValue(e, out bool c) && c;
                    RelativeArc arc = sp.CachedArcs.TryGetValue(e, out RelativeArc a) ? a : RelativeArc.Front;
                    ApplyHeroDamagePart(e, dmg, crit, arc, burstEl, last: b == 2, sp.SkillId, b);
                    if (IsAlive(e))
                    {
                        if (b == 0) ApplyExplicitEnemyStatus(e, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: false);
                        else if (b == 1) ApplyExplicitEnemyStatus(e, sp.Spec.SecondaryStatus, sp.SkillId, showImmunePopup: false);
                    }
                }

                if (b == 2)
                {
                    // Arcos elétricos conectando inimigos atingidos na explosão final
                    for (int i = 1; i < sp.ChainTargets.Count; i++)
                    {
                        var prev = sp.ChainTargets[i - 1];
                        var curr = sp.ChainTargets[i];
                        if (!IsAlive(prev) || !IsAlive(curr)) continue;
                        Vector3 pa = EnemyPos(prev) + Vector3.up * 1.1f;
                        Vector3 pb = EnemyPos(curr) + Vector3.up * 1.1f;
                        Vector3 diff = pb - pa;
                        float d = diff.magnitude;
                        if (d > 0.05f)
                        {
                            AcquireSpellVfxNode(sp, VfxMeshKind.ChainLightningRibbon, VfxShaderKind.FractalLightningArc,
                                pa, Quaternion.LookRotation(diff / d, Vector3.up), new Vector3(0.28f, 0.28f, d), bc1, bc2, 0.70f, 2.9f);
                        }
                        if (SkillWorldVfx.CanSpawn) SkillWorldVfx.ChainArc(pa, pb, bc1);
                        SkillChainJump?.Invoke(sp.SkillId, pa, pb);
                    }
                    HD2DCameraRig.TriggerGlobalMicroShake(0.55f, 0.36f);
                    PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r, 1f);
                    SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAtTarget, sp.Center, r);
                }
            }
        }

        // ===== #8 ter_zero_g_crystal_bloom: Santuário 5.5m (cura aliados + Regen) + 6 monólitos orbitando + empale aéreo =====
        private void StartZeroGCrystalBloomSpell(ActivePhysicsSpell sp)
        {
            float r = sp.Spec.PrimaryRadiusMeters;
            Color c1 = new Color(0.26f, 0.94f, 0.78f, 1f);
            Color c2 = new Color(0.72f, 0.98f, 1.00f, 1f);

            // Lótus santuário no chão + 6 monólitos cristalinos em gravidade zero (VfxMeshKind 19 & 15)
            AcquireSpellVfxNode(sp, VfxMeshKind.PetalLotusBloom, VfxShaderKind.GroundRuneDecal,
                sp.Center + Vector3.up * VfxGroundAlign.DefaultLift, Quaternion.identity,
                new Vector3(r / 1.1f, 1.0f, r / 1.1f), c1, c2, 0.65f, 2.3f, VfxTextureKind.AnuCircle);

            for (int i = 0; i < 6; i++)
            {
                float rad = (i * 60f) * Mathf.Deg2Rad;
                Vector3 mp = sp.Center + new Vector3(Mathf.Cos(rad) * 4.2f, 0.15f, Mathf.Sin(rad) * 4.2f);
                AcquireSpellVfxNode(sp, VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel,
                    mp, Quaternion.Euler(0f, i * 60f, 0f), new Vector3(0.75f, 0.95f, 0.75f), c2, c1, 0.70f, 2.6f);
            }

            // 1. Cura de Santuário para TODOS os aliados vivos no raio 5.5m (Hero, Partner, ExtraAlly — deduplicados)
            ApplyCrystalBloomSanctuaryHeal(sp);

            // 2. Levita inimigos deslocáveis e pré-calcula 2 empales de cristal (50% + 50%)
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(sp.Center, r, _skillPos, _skillBody, SkillLineClear, _skillHits);
            for (int i = 0; i < _skillHits.Count; i++)
            {
                var e = _skillCands[_skillHits[i]];
                if (!IsAlive(e)) continue;
                int total = ComputeSkillTotalDamage(e, SkillPowerAgainst(sp.Slot, e), ElementType.Ice, out bool crit, out RelativeArc arc);
                total = ApplySkillchain(e, sp.Slot, total, ref crit);
                sp.SplitDamages[e] = SkillHitRules.SplitTotal(total, Math.Max(1, sp.Spec.MultiHitCount));
                sp.CachedCrits[e] = crit;
                sp.CachedArcs[e] = arc;
                sp.ChainTargets.Add(e);

                if (IsPhysicallyDisplaceableEnemy(e))
                {
                    e.IsPhysicsLevitated = true;
                    e.PhysicsLevitationOffsetY = 0.05f;
                    e.AttackImpactTimer = -1f;
                    e.HasPendingArmedAction = false;
                    e.Knockback = Vector3.zero;
                    e.Velocity = Vector3.zero;
                    if (e.Crab != null) e.Crab.SuppressLocomotionSampling = true;
                    sp.LevitatedEnemies.Add(e);
                    sp.OriginalYaw[e] = e.T.eulerAngles.y;
                }
            }
        }

        private void ApplyCrystalBloomSanctuaryHeal(ActivePhysicsSpell sp)
        {
            float r = sp.Spec.PrimaryRadiusMeters;
            float regenSec = MapStatusRules.ResolveDurationSeconds(sp.SkillId, StatusEffectType.Regen);
            var healed = new List<CombatUnitState>(3);

            void TryHealAlly(CombatUnitState u, Transform tr)
            {
                if (u == null || tr == null || u.IsDowned || u.CurrentHp <= 0) return;
                for (int i = 0; i < healed.Count; i++)
                    if (ReferenceEquals(healed[i], u)) return;
                if (FlatDist(sp.Center, tr.position) > r) return;
                healed.Add(u);

                int heal = PhysicsDefyingSpellRules.ComputeCrystalBloomAllyHeal(u.MaxHp, sp.Spec.AllyHealMaxHpFraction);
                HealUnit(u, heal, tr);
                if (u.Statuses != null && regenSec > 0f)
                {
                    MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Regen, regenSec);
                    BindStatusVfx(tr, u);
                    StatusPopup(tr.position, StatusEffectType.Regen, 2.0f);
                }
            }

            TryHealAlly(Hero, _scene != null ? _scene.HeroTransform : null);
            TryHealAlly(PartnerUnit, _scene != null ? _scene.PartnerTransform : null);
            if (_scene != null)
                TryHealAlly(_scene.ExtraAllyUnit, _scene.ExtraAllyTransform);
        }

        private void TickZeroGCrystalBloomSpell(ActivePhysicsSpell sp, float dt)
        {
            float liftY = PhysicsDefyingSpellRules.ComputeGravityInversionHeight(sp.Elapsed, sp.Duration, sp.Spec.LiftHeightMeters);
            float u = Mathf.Clamp01(sp.Elapsed / Mathf.Max(0.01f, sp.Duration));

            // Orbita os 6 monólitos de cristal em gravidade zero
            for (int i = 0; i < 6 && (i + 1) < sp.VfxNodes.Count; i++)
            {
                var node = sp.VfxNodes[i + 1];
                if (node == null || node.Tr == null) continue;
                float ang = (i * 60f + sp.Elapsed * 68f) * Mathf.Deg2Rad;
                float y = sp.Center.y + Mathf.Lerp(0.15f, sp.Spec.LiftHeightMeters, Mathf.Sin(u * Mathf.PI));
                node.Tr.position = new Vector3(sp.Center.x + Mathf.Cos(ang) * 4.2f, y, sp.Center.z + Mathf.Sin(ang) * 4.2f);
                node.Tr.Rotate(0f, 85f * dt, 0f, Space.World);
            }

            for (int i = sp.LevitatedEnemies.Count - 1; i >= 0; i--)
            {
                var e = sp.LevitatedEnemies[i];
                if (!IsAlive(e) || e.T == null)
                {
                    if (e != null) ForceRestoreEnemyGround(e);
                    sp.LevitatedEnemies.RemoveAt(i);
                    continue;
                }
                e.PhysicsLevitationOffsetY = liftY;
                Vector3 p = e.T.position;
                e.T.position = new Vector3(p.x, e.GroundY + e.FootOffsetY + liftY, p.z);
            }

            float[] impaleTimes = { 0.35f, 0.95f };
            Color c1 = new Color(0.26f, 0.94f, 0.78f, 1f);
            Color c2 = new Color(0.76f, 0.98f, 1.00f, 1f);
            while (sp.Stage < impaleTimes.Length && sp.Elapsed >= impaleTimes[sp.Stage])
            {
                int hitIdx = sp.Stage++;
                for (int i = 0; i < sp.ChainTargets.Count; i++)
                {
                    var e = sp.ChainTargets[i];
                    if (!IsAlive(e) || !sp.SplitDamages.TryGetValue(e, out var parts)) continue;
                    Vector3 gAt = GroundAt(e);
                    AcquireSpellVfxNode(sp, VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel,
                        gAt, Quaternion.Euler(0f, hitIdx * 45f + i * 33f, 0f), new Vector3(0.72f, 1.9f, 0.72f), c2, c1, 0.70f, 2.7f);
                    int dmg = hitIdx < parts.Length ? parts[hitIdx] : parts[parts.Length - 1];
                    bool crit = sp.CachedCrits.TryGetValue(e, out bool c) && c;
                    RelativeArc arc = sp.CachedArcs.TryGetValue(e, out RelativeArc a) ? a : RelativeArc.Front;
                    ApplyHeroDamagePart(e, dmg, crit, arc, ElementType.Ice, last: hitIdx == impaleTimes.Length - 1, sp.SkillId, hitIdx);
                    if (hitIdx == 0 && IsAlive(e))
                        ApplyExplicitEnemyStatus(e, sp.Spec.PrimaryStatus, sp.SkillId, showImmunePopup: true);
                }

                if (hitIdx == impaleTimes.Length - 1)
                {
                    PlaySkillImpactVfx(sp.SkillId, SkillDeliveryType.AreaAroundSelf, sp.Center, sp.Spec.PrimaryRadiusMeters, 1f);
                    SkillImpact?.Invoke(sp.SkillId, SkillDeliveryType.AreaAroundSelf, sp.Center, sp.Spec.PrimaryRadiusMeters);
                }
            }
        }
    }
}
