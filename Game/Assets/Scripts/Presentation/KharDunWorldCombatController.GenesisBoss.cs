using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// feat/boss-genese — o 1º Boss (Devorador de Crosta) com o Cristal da Gênese Viva no combate do mapa:
    /// zonas de acerto (pinças/corpo), Pausa Tática [Z], Raízes Sísmicas (Enraizado + corte por aliado [F]/ataque),
    /// Nódulos Vitais (inimigos estáticos que curam/blindam o Boss; ao morrer deixam a Poça Luminosa), núcleo exposto,
    /// Quebra de Postura e a recompensa (relíquia + skill Raízes da Gênese [X]). Regras em <see cref="CrabGenesisMechanics"/>.
    /// Sem leash, sem timeout de aggro; loot/XP do Boss continuam no OnEnemyKilled.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            /// <summary>Nódulo Vital da fase 2: estático, sem IA/loot/renascer; o HP espelha o da Genesis.</summary>
            public bool IsGenesisNode;
            public int GenesisNodeIndex = -1;
        }

        public const string GenesisNodeSpeciesId = "genesis_vital_node";
        private const float ClawFocusReachMeters = 4.6f;   // foco explícito (clique na pinça): alcance do golpe até a pinça
        private const float ClawAutoReachMeters = 2.2f;    // perto da pinça (frente do Boss): o golpe cai nela
        private const float PartnerClawReachMeters = 3.6f;
        private const float PartnerCutSeconds = 0.6f;

        private KharDunGenesisCrystalVisuals _genesisVisuals;
        private KharDunGenesisArenaVfx _genesisVfx;
        private CrabGenesisMechanics _genesisBound;
        private CrabHitZone _bossFocusZone = CrabHitZone.Body;
        private CrabHitZone _hoverBossZone = CrabHitZone.Body;
        private float _heroPoolCarry, _partnerPoolCarry, _extraPoolCarry, _partnerCutTimer;
        private readonly List<WorldEnemy> _genesisNodeEnemies = new List<WorldEnemy>();

        public bool IsTacticalPaused => false;

        // HUD
        private GameObject _postureRoot;
        private Image _postureFill;
        private Text _postureText;
        private Canvas _genesisBannerCanvas;
        private GameObject _genesisBannerRoot;
        private GlobalCosmicChatTheme.UguiChatChrome _genesisBannerChrome;
        private Text _genesisBanner;
        private Color _genesisBannerAccent;

        private bool IsGenesisEnglish =>
            (Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage) == GameLanguage.EN;

        private CrabBossCombatBrain BossBrain => _boss != null && _boss.Boss != null ? _boss.Boss.Brain : null;
        private CrabGenesisMechanics Genesis => BossBrain?.Genesis;

        /// <summary>Herói preso pelas Raízes Sísmicas (não anda nem esquiva; ainda ataca).</summary>
        public bool IsHeroRooted => Genesis != null && IsBossActive && Genesis.IsRooted(HeroUnitId);
        public bool IsPartnerRooted => Genesis != null && IsBossActive && Genesis.IsRooted(PartnerUnitId);
        public bool IsExtraAllyRooted => Genesis != null && IsBossActive && Genesis.IsRooted(ExtraAllyThreatId);
        /// <summary>Parceiro parado no lugar (raízes) — usado pelo PartyCompanionDirector.</summary>
        public bool IsPartnerHeldInPlace => IsPartnerRooted;

        // ===================== Ligação do Boss =====================

        private void EnsureGenesisPresentation(CrabBossCombatBrain brain)
        {
            if (brain == null || _boss == null || _boss.Boss == null) return;
            if (_genesisVisuals == null) _genesisVisuals = KharDunGenesisCrystalVisuals.Attach(_boss.Boss);
            else _genesisVisuals.Init(brain);
            if (_genesisVfx == null)
            {
                var nav = Nav;
                _genesisVfx = KharDunGenesisArenaVfx.Create(brain.Genesis, (x, z) => nav != null && nav.WorldToCell(x, z, out int cx, out int cy) ? nav.CellWorldY(cx, cy) : _bossGroundY);
                _genesisVfx.transform.SetParent(transform, true);
                _genesisVfx.UnitPosition = id =>
                    id == HeroUnitId ? HeroPos
                    : (id == PartnerUnitId && _scene.PartnerTransform != null ? _scene.PartnerTransform.position
                    : (id == ExtraAllyThreatId && _scene.ExtraAllyTransform != null ? _scene.ExtraAllyTransform.position : (Vector3?)null));
                _genesisVfx.BossCorePosition = () => _genesisVisuals != null ? _genesisVisuals.CoreWorldPos : _boss.T.position + Vector3.up * 3.5f;
            }
            if (_genesisBound != brain.Genesis)
            {
                _genesisBound = brain.Genesis;
                _genesisVfx.Bind(brain.Genesis);
                _genesisVfx.ResetState();
            }
            brain.RootTargetsProvider = GenesisRootTargets;
        }

        private IEnumerable<(string id, float x, float z)> GenesisRootTargets()
        {
            Vector3 h = HeroPos;
            yield return (HeroUnitId, h.x, h.z);
            var p = PartnerUnit; var pt = _scene.PartnerTransform;
            if (p != null && pt != null && !p.IsDowned && p.CurrentHp > 0) yield return (PartnerUnitId, pt.position.x, pt.position.z);
            var ea = _scene.ExtraAllyUnit; var et = _scene.ExtraAllyTransform;
            if (ea != null && et != null && et.gameObject.activeInHierarchy && !ReferenceEquals(ea, Hero) && !ReferenceEquals(ea, p) && !ea.IsDowned && ea.CurrentHp > 0)
                yield return (ExtraAllyThreatId, et.position.x, et.position.z);
        }

        /// <summary>Alvo do Boss neste frame: o parceiro quando a investida de punição é nele (preso nas raízes).</summary>
        private bool BossTargetsPartner(CrabBossCombatBrain brain)
        {
            var p = PartnerUnit;
            return brain != null && brain.DesiredTargetUnitId == PartnerUnitId && p != null && !p.IsDowned && p.CurrentHp > 0 && _scene.PartnerTransform != null;
        }

        /// <summary>Resolve golpes da Gênese (raízes / investida no parceiro ou 3º aliado). true = o TickBoss não trata este resultado.</summary>
        private bool HandleGenesisOutcome(CrabBossHitOutcome outcome, CrabBossCombatBrain brain, bool targetedPartner)
        {
            if (outcome == null) return false;
            Vector3 from = new Vector3(brain.PosX, _bossGroundY, brain.PosZ);
            if (outcome.Move == CrabBossMoveKind.SeismicRootSlam)
            {
                foreach (var id in brain.LastRootedUnitIds)
                {
                    bool isExtra = id == ExtraAllyThreatId;
                    bool isPartner = id == PartnerUnitId;
                    var u = isExtra ? _scene?.ExtraAllyUnit : (isPartner ? PartnerUnit : Hero);
                    if (u == null) continue;
                    ApplyDamageToParty(u, isPartner, outcome.DamageDealt, from, hitStop: false);
                    if (!isPartner && !isExtra) _scene.ClearClickMove(); // mantém o alvo: depois das raízes o herói retoma o ataque (antes soltava o Colosso)
                }
                DesktopInputRouter.TriggerRumble(0.55f, 0.75f, 0.3f);
                HD2DCameraRig.TriggerGlobalMicroShake(0.22f, 0.35f);
                return true;
            }
            bool targetedExtra = brain.DesiredTargetUnitId == ExtraAllyThreatId
                && _scene?.ExtraAllyUnit != null && !_scene.ExtraAllyUnit.IsDowned && _scene.ExtraAllyUnit.CurrentHp > 0
                && _scene.ExtraAllyTransform != null && _scene.ExtraAllyTransform.gameObject.activeInHierarchy;
            if ((targetedPartner || targetedExtra) && outcome.DamageDealt > 0)
            {
                bool landed = !BossStrikeMissedByBlind(outcome.IsMassiveSpecialHit);
                if (outcome.Move == CrabBossMoveKind.Charge) _boss.Boss.RaiseChargeImpact(landed);
                if (landed)
                    ApplyDamageToParty(targetedExtra ? _scene.ExtraAllyUnit : PartnerUnit, !targetedExtra, outcome.DamageDealt, from);
                return true;
            }
            return false;
        }

        // ===================== Tick (chamado no TickBoss depois do brain.Tick) =====================

        private void TickGenesis(float dt, CrabBossCombatBrain brain)
        {
            var g = brain.Genesis;
            foreach (var ev in g.DrainEvents()) OnGenesisEvent(ev, brain);
            SyncGenesisNodeEnemies(brain);
            TickGenesisPools(dt, g);
            TickPartnerRootRescue(dt, g);
            if (IsHeroRooted) _scene.ClearClickMove();
            // ataque do herói perto do aliado preso também corta as raízes (mesmo com inimigo em alcance corpo a corpo ≤ 3 m)
            if (DesktopInputRouter.WasPrimaryAttackPressed() && CanCutAllyRootsNow)
                TryCutAllyRoots();
        }

        private void OnGenesisEvent(CrabGenesisEvent ev, CrabBossCombatBrain brain)
        {
            bool en = IsGenesisEnglish;
            string text = en ? ev.TextEn : ev.TextPt;
            switch (ev.Kind)
            {
                case CrabGenesisEventKind.ClawRegenStarted:
                    break;
                case CrabGenesisEventKind.ClawRegenCancelled:
                case CrabGenesisEventKind.PostureBroken:
                    HD2DCameraRig.TriggerGlobalHitStop(0.12f);
                    HD2DCameraRig.TriggerGlobalMicroShake(0.32f, 0.45f);
                    DesktopInputRouter.TriggerRumble(0.9f, 0.6f, 0.4f);
                    if (_boss?.T != null) SkillWorldVfx.Impact(_boss.T.position + Vector3.up * 2.5f, _bossGroundY, GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 2.2f, 4f, 1.2f);
                    break;
                case CrabGenesisEventKind.RootsResolved:
                    _genesisVfx?.EruptStrike(brain.Genesis.RootStrike);
                    break;
                case CrabGenesisEventKind.RootsCut:
                    _genesisVfx?.BreakCage(ev.UnitId);
                    break;
                case CrabGenesisEventKind.NodesSprouted:
                    SpawnGenesisNodeEnemies(brain);
                    break;
                case CrabGenesisEventKind.CoreExposed:
                    HD2DCameraRig.TriggerGlobalMicroShake(0.12f, 0.25f);
                    break;
            }
            if (!string.IsNullOrEmpty(text) && ev.Kind != CrabGenesisEventKind.UnitRooted && ev.Kind != CrabGenesisEventKind.RootsResolved
                && ev.Kind != CrabGenesisEventKind.PoolHealed && ev.Kind != CrabGenesisEventKind.RootsTelegraph)
                _scene.Toast(text);
        }

        // ----- Nódulos Vitais como inimigos clicáveis (estáticos) -----
        private void SpawnGenesisNodeEnemies(CrabBossCombatBrain brain)
        {
            RemoveGenesisNodeEnemies();
            var g = brain.Genesis;
            for (int i = 0; i < g.Nodes.Count; i++)
            {
                var n = g.Nodes[i];
                if (!n.IsAlive) continue;
                var t = _genesisVfx != null ? _genesisVfx.EnsureNodeTransform(n) : new GameObject("GenesisVitalNode_" + i).transform;
                float gy = _genesisVfx != null ? t.position.y : _bossGroundY;
                var e = new WorldEnemy
                {
                    Id = "genesis_node_" + i,
                    SocketName = "",
                    SpeciesId = GenesisNodeSpeciesId,
                    Name = IsGenesisEnglish ? "Vital Node" : "Nódulo Vital",
                    Rank = MonsterCombatRank.Soldier,
                    Level = brain.Level,
                    MaxHp = n.MaxHp,
                    Hp = n.Hp,
                    Atk = 0,
                    Def = 0,
                    T = t,
                    GroundY = gy,
                    Height = 2.2f,
                    Home = t.position,
                    MoveSpeed = 0f,
                    State = EnemyState.Idle,
                    IsGenesisNode = true,
                    GenesisNodeIndex = i,
                    ShowBarTimer = 6f
                };
                _enemies.Add(e);
                _genesisNodeEnemies.Add(e);
            }
        }

        private void SyncGenesisNodeEnemies(CrabBossCombatBrain brain)
        {
            var g = brain.Genesis;
            for (int i = _genesisNodeEnemies.Count - 1; i >= 0; i--)
            {
                var e = _genesisNodeEnemies[i];
                int idx = e.GenesisNodeIndex;
                var n = idx >= 0 && idx < g.Nodes.Count ? g.Nodes[idx] : null;
                if (n == null) { _enemies.Remove(e); _genesisNodeEnemies.RemoveAt(i); continue; }
                e.Knockback = Vector3.zero;
                if (e.State != EnemyState.Dead && e.State != EnemyState.Dying)
                {
                    if (e.Hp < n.Hp)
                    {
                        brain.DamageVitalNode(idx, n.Hp - e.Hp, out _);
                        _genesisVfx?.NodeHit(idx);
                    }
                    e.Hp = n.Hp;
                    if (n.Hp <= 0) OnEnemyKilled(e);
                }
                if (e.State == EnemyState.Dead || e.State == EnemyState.Dying)
                {
                    if (_target == e) _target = null;
                    _enemies.Remove(e);
                    _genesisNodeEnemies.RemoveAt(i);
                }
            }
        }

        /// <summary>Gancho do OnEnemyKilled: Nódulo não dá loot/XP/renascer. true = tratado.</summary>
        private bool TryHandleGenesisNodeKilled(WorldEnemy e)
        {
            if (e == null || !e.IsGenesisNode) return false;
            var brain = BossBrain;
            if (brain != null && e.GenesisNodeIndex >= 0 && e.GenesisNodeIndex < brain.Genesis.Nodes.Count && brain.Genesis.Nodes[e.GenesisNodeIndex].IsAlive)
                brain.DamageVitalNode(e.GenesisNodeIndex, brain.Genesis.Nodes[e.GenesisNodeIndex].Hp, out _);
            e.State = EnemyState.Dead;
            e.Hp = 0;
            if (Application.isPlaying)
            {
                Vector3 np = EnemyPos(e);
                EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosionByArchetype(
                    np, Mathf.Max(1.4f, e.Height), EnemyBloodArchetype.CrystalAndAlien,
                    isBoss: false, isElite: true, hitDirection: np - HeroPos,
                    groundYSampler: (pt, defY) => SampleFluidFloorY(pt, _bossGroundY));
            }
            LoseTargetOnDeath(e);
            return true;
        }

        private void RemoveGenesisNodeEnemies()
        {
            foreach (var e in _genesisNodeEnemies)
            {
                _enemies.Remove(e);
                if (_target == e) _target = null;
                if (_hovered == e) _hovered = null;
            }
            _genesisNodeEnemies.Clear();
        }

        /// <summary>Rewind / morte do Boss: tira nódulos, gaiolas e poças (o novo Brain recomeça a Gênese do zero).</summary>
        private void ResetGenesisPresentation()
        {
            RemoveGenesisNodeEnemies();
            _genesisVfx?.ResetState();
            _bossFocusZone = CrabHitZone.Body;
            _partnerCutTimer = 0f;
        }

        private void TickGenesisPools(float dt, CrabGenesisMechanics g)
        {
            if (g.Pools.Count == 0) return;
            var hero = Hero;
            if (hero != null && hero.CurrentHp > 0)
            {
                Vector3 h = HeroPos;
                int heal = g.PoolHealFor(h.x, h.z, hero.MaxHp, dt, ref _heroPoolCarry);
                if (heal > 0 && hero.CurrentHp < hero.MaxHp) HealUnit(hero, heal, _scene.HeroTransform);
            }
            var p = PartnerUnit; var pt = _scene.PartnerTransform;
            if (p != null && pt != null && !p.IsDowned && p.CurrentHp > 0)
            {
                int heal = g.PoolHealFor(pt.position.x, pt.position.z, p.MaxHp, dt, ref _partnerPoolCarry);
                if (heal > 0 && p.CurrentHp < p.MaxHp) HealUnit(p, heal, pt);
            }
            var ea = _scene.ExtraAllyUnit; var et = _scene.ExtraAllyTransform;
            if (ea != null && et != null && et.gameObject.activeInHierarchy && !ReferenceEquals(ea, hero) && !ReferenceEquals(ea, p) && !ea.IsDowned && ea.CurrentHp > 0)
            {
                int heal = g.PoolHealFor(et.position.x, et.position.z, ea.MaxHp, dt, ref _extraPoolCarry);
                if (heal > 0 && ea.CurrentHp < ea.MaxHp) HealUnit(ea, heal, et);
            }
        }

        /// <summary>IA do parceiro: corre até o herói preso (ou 3º aliado perto) e corta as raízes (0,6 s no alcance).</summary>
        private void TickPartnerRootRescue(float dt, CrabGenesisMechanics g)
        {
            var p = PartnerUnit; var pt = _scene.PartnerTransform;
            if (p == null || pt == null || p.IsDowned || p.CurrentHp <= 0 || g.IsRooted(PartnerUnitId))
            { _partnerCutTimer = 0f; return; }

            string rescueId = null;
            Vector3 rescuePos = Vector3.zero;
            string rescueName = null;
            if (g.IsRooted(HeroUnitId) && FlatDist(pt.position, HeroPos) <= CrabGenesisTuning.RootCutReachMeters)
            {
                rescueId = HeroUnitId;
                rescuePos = HeroPos;
            }
            else if (g.IsRooted(ExtraAllyThreatId) && _scene.ExtraAllyTransform != null && _scene.ExtraAllyUnit != null
                     && FlatDist(pt.position, _scene.ExtraAllyTransform.position) <= CrabGenesisTuning.RootCutReachMeters)
            {
                rescueId = ExtraAllyThreatId;
                rescuePos = _scene.ExtraAllyTransform.position;
                rescueName = _scene.ExtraAllyUnit.Name;
            }

            if (rescueId == null) { _partnerCutTimer = 0f; return; }
            _partnerCutTimer += dt;
            if (_partnerCutTimer < PartnerCutSeconds) return;
            _partnerCutTimer = 0f;
            if (g.TryCutRoots(rescueId, pt.position.x, pt.position.z))
            {
                var pa = _scene.PartnerAnimator;
                var clip = pa != null ? pa.GetLoadedClip(HeroMotionState.MeleeDownwardAttack) : null;
                if (clip != null) pa.PlayTimedAction(HeroAnimationController.GetResourceNameOfClip(clip), HeroMotionState.MeleeDownwardAttack,
                    0.28f, "partner_cut_roots", rescuePos, 0.07f, 0.8f, 2.2f, 0.8f);
                _scene.Toast(rescueId == HeroUnitId
                    ? (IsGenesisEnglish ? $"{p.Name} cut the roots! Dodge the charge!" : $"{p.Name} cortou as raízes! Saia da investida!")
                    : (IsGenesisEnglish ? $"{p.Name} freed {rescueName} from the roots!" : $"{p.Name} libertou {rescueName} das raízes!"));
            }
        }

        /// <summary>[F] (ou ataque) perto do aliado preso: corta as raízes dele. true = consumiu a interação.</summary>
        public bool TryCutAllyRoots()
        {
            var g = Genesis;
            if (g == null || _scene == null) return false;
            Vector3 h = HeroPos;
            var pt = _scene.PartnerTransform;
            if (pt != null && g.IsRooted(PartnerUnitId) && g.TryCutRoots(PartnerUnitId, h.x, h.z))
            {
                _scene.HeroAnimator?.TriggerActionAnimation(HeroMotionState.MeleeDownwardAttack, 0.5f);
                _scene.Toast(IsGenesisEnglish ? "Roots cut! Your ally is free." : "Raízes cortadas! Seu aliado está livre.");
                return true;
            }
            var et = _scene.ExtraAllyTransform;
            if (et != null && et.gameObject.activeInHierarchy && g.IsRooted(ExtraAllyThreatId) && g.TryCutRoots(ExtraAllyThreatId, h.x, h.z))
            {
                _scene.HeroAnimator?.TriggerActionAnimation(HeroMotionState.MeleeDownwardAttack, 0.5f);
                _scene.Toast(IsGenesisEnglish ? "Roots cut! Your ally is free." : "Raízes cortadas! Seu aliado está livre.");
                return true;
            }
            return false;
        }

        /// <summary>Prompt de interação quando há um aliado preso no alcance.</summary>
        public bool CanCutAllyRootsNow =>
            IsBossActive && Genesis != null && _scene != null
            && ((_scene.PartnerTransform != null && Genesis.IsRooted(PartnerUnitId)
                 && FlatDist(HeroPos, _scene.PartnerTransform.position) <= CrabGenesisTuning.RootCutReachMeters)
                || (_scene.ExtraAllyTransform != null && _scene.ExtraAllyTransform.gameObject.activeInHierarchy
                    && Genesis.IsRooted(ExtraAllyThreatId)
                    && FlatDist(HeroPos, _scene.ExtraAllyTransform.position) <= CrabGenesisTuning.RootCutReachMeters));

        // ===================== Zonas de acerto =====================

        private Vector3 ClawPos(int i)
        {
            if (_genesisVisuals != null && _genesisVisuals.HasClaw(i)) return _genesisVisuals.ClawWorldPos(i);
            var t = _boss.T;
            return t.position + t.forward * 2.0f + t.right * (i == 0 ? -1.6f : 1.6f);
        }

        private static CrabHitZone ZoneOfClaw(int i) => i == 0 ? CrabHitZone.LeftClaw : CrabHitZone.RightClaw;

        /// <summary>Onde o golpe do herói cai: pinça focada (clique/Pausa Tática) no alcance, pinça colada no herói, senão o corpo.</summary>
        private CrabHitZone ResolveHeroBossZone()
        {
            var g = Genesis;
            if (g == null || _boss?.T == null) return CrabHitZone.Body;
            Vector3 h = HeroPos;
            if (_bossFocusZone != CrabHitZone.Body)
            {
                int i = _bossFocusZone == CrabHitZone.LeftClaw ? 0 : 1;
                if (g.Claws[i].State != CrabClawState.Severed && FlatDist(h, ClawPos(i)) <= ClawFocusReachMeters) return _bossFocusZone;
            }
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 2; i++)
            {
                if (g.Claws[i].State == CrabClawState.Severed) continue;
                float d = FlatDist(h, ClawPos(i));
                // pinça em regeneração "puxa" os golpes de um pouco mais longe (ponto fraco grande)
                float reach = g.Claws[i].IsWeakPoint ? ClawAutoReachMeters + 0.8f : ClawAutoReachMeters;
                if (d > reach) continue;
                float score = d - (g.Claws[i].IsWeakPoint ? 0.8f : 0f);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best >= 0 ? ZoneOfClaw(best) : CrabHitZone.Body;
        }

        private CrabHitZone ResolvePartnerBossZone()
            => ResolveCompanionBossZone(_scene != null ? _scene.PartnerTransform : null);

        private CrabHitZone ResolveCompanionBossZone(Transform companionTransform)
        {
            var g = Genesis;
            if (g == null || companionTransform == null || _boss?.T == null) return CrabHitZone.Body;
            for (int i = 0; i < 2; i++)
                if (g.Claws[i].IsWeakPoint && FlatDist(companionTransform.position, ClawPos(i)) <= PartnerClawReachMeters) return ZoneOfClaw(i);
            return CrabHitZone.Body;
        }

        /// <summary>Parceiro: com uma pinça regenerando, vai para o lado dela (foca o ponto fraco); herói preso = vai cortar.</summary>
        private bool TryGetGenesisPartnerGoal(Vector3 partnerPos, out Vector3 goal, out float stop)
        {
            goal = partnerPos; stop = 0f;
            var g = Genesis;
            if (g == null || !IsBossActive || !_bossEngaged) return false;
            if (g.IsRooted(HeroUnitId)) { goal = HeroPos; stop = CrabGenesisTuning.RootCutReachMeters * 0.6f; return true; }
            for (int i = 0; i < 2; i++)
            {
                if (!g.Claws[i].IsWeakPoint) continue;
                Vector3 c = ClawPos(i);
                Vector3 outward = c - _boss.T.position; outward.y = 0f;
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : _boss.T.forward;
                goal = new Vector3(c.x + outward.x * 1.4f, c.y, c.z + outward.z * 1.4f);
                stop = 0.5f;
                return true;
            }
            return false;
        }

        /// <summary>Hover: cursor em cima de uma pinça do Boss (raio ~48 px na tela) = foco nela ao clicar.</summary>
        private void UpdateBossZoneHover(Camera cam, Vector2 mp)
        {
            _hoverBossZone = CrabHitZone.Body;
            var g = Genesis;
            if (cam == null || g == null || _hovered == null || _hovered != _boss || _boss.T == null) return;
            float best = 48f * 48f;
            for (int i = 0; i < 2; i++)
            {
                if (g.Claws[i].State == CrabClawState.Severed) continue;
                Vector3 s = cam.WorldToScreenPoint(ClawPos(i));
                if (s.z <= 0f) continue;
                float d = (new Vector2(s.x, s.y) - mp).sqrMagnitude;
                float r = g.Claws[i].IsWeakPoint ? 1.6f : 1f; // ponto fraco é mais fácil de pegar
                if (d <= best * r * r) { best = d; _hoverBossZone = ZoneOfClaw(i); }
            }
        }

        private void OnBossClicked()
        {
            _bossFocusZone = _hoverBossZone;
            if (_bossFocusZone != CrabHitZone.Body)
            {
                bool weak = Genesis != null && Genesis.ClawFor(_bossFocusZone)?.IsWeakPoint == true;
                _scene.Toast(IsGenesisEnglish
                    ? (weak ? "Focus: EMERALD WEAK POINT (regenerating claw)!" : "Focus: armored claw — break the armor!")
                    : (weak ? "Foco: PONTO FRACO esmeralda (pinça em regeneração)!" : "Foco: pinça blindada — quebre a blindagem!"));
            }
        }

        // Pausa Tática removida do combate — stubs no-op mantidos apenas por compatibilidade de assinatura.
        public bool TickTacticalPauseFrame() => false;
        public void ForceExitTacticalPause() { }

        // ===================== Skill Raízes da Gênese [X] (despertada pelo Cristal da Gênese Viva no Cenário B) =====================
        // O Boss Devorador de Crosta não dropa mais o Cristal da Gênese Viva: a relíquia verde é coletada exclusivamente
        // no Altar do Precipício da Caverna dos 4 Pilares (GameSession.RecordCenarioBFloatingCrystalCollected).

        private void TryCastGenesisRoots()
        {
            var hero = Hero;
            if (hero == null || _heroDeathTimer > 0f) return;
            float cd = hero.GetSkillCooldown(GenesisRootsSkill.SkillId);
            if (!GenesisRootsSkill.CanCast(hero, cd, out string why)) { if (GenesisRootsSkill.IsUnlocked(hero) || cd > 0f) _scene.Toast(why); return; }
            var ha = _scene.HeroAnimator;
            bool canCancelBasic = ha != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                ha.IsTimedActionActive,
                !string.IsNullOrEmpty(ha.CurrentTimedActionTag) && ha.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                ha.TimedActionElapsed,
                ha.CurrentTimedAction.ImpactSeconds);
            if (ha != null && ha.IsActionCommitted && !canCancelBasic)
            {
                _fluidBuffer.Queue(BufferedCombatActionKind.RelicGenesis);
                return;
            }
            if (ha != null && canCancelBasic) ha.CancelTimedAction(blendToIdle: false);

            Vector3 hp = HeroPos;
            Vector3 dir;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (_target != null && IsAlive(_target)) dir = EnemyPos(_target) - hp;
            else if (mouse != null && TryGetGroundPoint(mouse.position.ReadValue(), out Vector3 gp)) dir = gp - hp;
            else dir = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();

            if (hero.IsOnGlobalCooldown)
            {
                if (CombatFluidityRules.IsWithinCooldownQueueTolerance(hero.GlobalCooldownRemaining))
                    _fluidBuffer.Queue(BufferedCombatActionKind.RelicGenesis);
                return;
            }
            hero.CurrentMp -= GenesisRootsSkill.MpCost;
            hero.SetSkillCooldown(GenesisRootsSkill.SkillId, GenesisRootsSkill.CooldownSeconds);
            hero.TriggerGlobalCooldown();
            _basicCd = CombatFluidityRules.ComputePostSkillBasicCooldown(HeroBasicAttackInterval, _combatFlow.Flow01);
            _combatFlow.RegisterSkillCast(GenesisRootsSkill.SkillId, isUltimate: false, cancelledRecovery: canCancelBasic);
            _scene.ClearClickMove();
            _scene.FaceHeroTowards(hp + dir * 4f);
            float impact = PlaySkillGesture(GenesisRootsSkill.SkillId, hp + dir * 4f, GenesisRootsSkill.Element);
            impact = Mathf.Max(impact, GenesisRootsSkill.ImpactSeconds);
            Vector3 origin = new Vector3(hp.x, _scene.CurrentHeroGroundY, hp.z);
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(
                GenesisRootsSkill.SkillId, hp, origin + dir * 3.8f, origin.y);
            ShowConeTelegraph(GenesisRootsSkill.SkillId, origin, dir, GenesisRootsSkill.RangeMeters, Mathf.Cos(GenesisRootsSkill.HalfAngleDeg * Mathf.Deg2Rad), impact);
            var o = origin; var d = dir;
            _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyGenesisRootsWave(o, d) });
        }

        private void ApplyGenesisRootsWave(Vector3 origin, Vector3 dir)
        {
            if (_heroDeathTimer > 0f) return;
            EnsureGenesisArenaVfxForSkill();
            _genesisVfx?.SkillWave(origin, dir);
            HD2DCameraRig.TriggerGlobalMicroShake(0.16f, 0.3f);
            var hits = new List<WorldEnemy>();
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || e.T == null) continue;
                if (e.IsBoss && (!_bossEngaged || e.Boss.Brain.IsVanishedInSpecial)) continue;
                Vector3 p = EnemyPos(e);
                float pad = e.IsBoss ? BossBodyExtra : Mathf.Max(0.4f, e.Radius);
                if (!GenesisRootsSkill.IsInWave(origin.x, origin.z, dir.x, dir.z, p.x, p.z, pad)) continue;
                if (!SkillLineClear(origin, GroundAt(e))) continue;
                hits.Add(e);
            }
            foreach (var e in hits)
            {
                if (!IsAlive(e)) continue;
                PerformHeroStrike(e, GenesisRootsSkill.PowerMultiplier, true, GenesisRootsSkill.Element, false, GenesisRootsSkill.SkillId);
                if (!IsAlive(e) || e.IsGenesisNode) continue;
                ApplyGenesisRootsStatus(e);
            }
            if (hits.Count == 0) _scene.Toast(IsGenesisEnglish ? "Roots of Genesis: no target in the cone." : "Raízes da Gênese: nenhum alvo no leque.");
        }

        private void ApplyGenesisRootsStatus(WorldEnemy e)
        {
            var cls = GenesisRootsSkill.Classify(e.IsBoss, e.Rank);
            GenesisRootsSkill.ResolveRootEffect(cls, out var status, out float seconds);
            float popH = Mathf.Min(e.Height, 3.2f) + 0.9f;
            if (e.IsBoss)
            {
                e.Boss.Brain.ApplyExternalSlow(seconds); // chefe: Lento, nunca preso
                StatusPopup(EnemyPos(e), status, popH);
                return;
            }
            var u = EnemyStatus(e, true);
            MapStatusRules.ApplyOrRefresh(u.Statuses, status, seconds);
            AfterEnemyStatus(e, u, status, GenesisRootsSkill.SkillId, popH);
            if (status == StatusEffectType.Immobilize) { e.Path.Clear(); _genesisVfx?.ShowCage(e.Id, seconds, GroundAt(e)); }
        }

        private void EnsureGenesisArenaVfxForSkill()
        {
            if (_genesisVfx != null) return;
            var nav = Nav;
            // fora da arena do Boss (skill depois da vitória): só o kit de VFX, sem mecânica do Boss
            _genesisVfx = KharDunGenesisArenaVfx.Create(new CrabGenesisMechanics(1), (x, z) => nav != null && nav.WorldToCell(x, z, out int cx, out int cy) ? nav.CellWorldY(cx, cy) : _scene.CurrentHeroGroundY);
            _genesisVfx.transform.SetParent(transform, true);
        }

        // ===================== HUD: postura e faixa da Gênese (Raízes da Gênese agora vive nos slots normais 1–8) =====================

        private void EnsureGenesisHud()
        {
            if (_canvas == null || _postureRoot != null) return;
            _postureRoot = MakeRect("BossPosture", _bossBarRoot.transform, new Vector2(EnemyCombatBarRules.EpicBossPostureWidth, EnemyCombatBarRules.EpicBossPostureHeight), new Color(0.03f, 0.03f, 0.05f, 0.86f));
            var prt = (RectTransform)_postureRoot.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f); prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, EnemyCombatBarRules.ComputeEpicBossPostureTopOffsetY());
            _postureFill = MakeRect("Fill", _postureRoot.transform, new Vector2(EnemyCombatBarRules.EpicBossPostureWidth - 4f, EnemyCombatBarRules.EpicBossPostureHeight - 4f), new Color(1f, 0.78f, 0.3f, 0.96f)).GetComponent<Image>();
            SetupFill(_postureFill);
            _postureText = MakeText("PostureLabel", _postureRoot.transform, 11, new Vector2(420f, 18f));
            _postureText.fontStyle = FontStyle.Bold;
            ((RectTransform)_postureText.transform).anchoredPosition = new Vector2(0f, -14f);

            var bannerCanvasGo = new GameObject("GenesisBannerCanvas");
            bannerCanvasGo.transform.SetParent(transform, false);
            _genesisBannerCanvas = bannerCanvasGo.AddComponent<Canvas>();
            _genesisBannerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _genesisBannerCanvas.sortingOrder = 108;
            var bannerScaler = bannerCanvasGo.AddComponent<CanvasScaler>();
            bannerScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bannerScaler.referenceResolution = new Vector2(1920f, 1080f);
            bannerScaler.matchWidthOrHeight = 0.5f;

            _genesisBannerRoot = new GameObject("GenesisBanner", typeof(RectTransform));
            _genesisBannerRoot.transform.SetParent(bannerCanvasGo.transform, false);
            var brt = (RectTransform)_genesisBannerRoot.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, 200f);
            brt.sizeDelta = new Vector2(740f, 54f);
            var bannerBg = _genesisBannerRoot.AddComponent<Image>();
            bannerBg.raycastTarget = false;
            _genesisBannerAccent = GenesisVfxKit.Emerald;
            _genesisBannerChrome = GlobalCosmicChatTheme.ApplyToUguiBox(brt, bannerBg,
                accent: _genesisBannerAccent, frameInset: -7f, framePpuMultiplier: 4.0f, compact: true);

            _genesisBanner = MakeText("GenesisBannerText", _genesisBannerRoot.transform, 18, Vector2.zero);
            var trt = (RectTransform)_genesisBanner.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(26f, 6f); trt.offsetMax = new Vector2(-26f, -6f);
            var titleFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
            if (titleFont != null) _genesisBanner.font = titleFont;
            _genesisBanner.fontStyle = FontStyle.Bold;
            _genesisBanner.alignment = TextAnchor.MiddleCenter;
            _genesisBanner.horizontalOverflow = HorizontalWrapMode.Wrap;
            _genesisBanner.verticalOverflow = VerticalWrapMode.Truncate;
            _genesisBanner.resizeTextForBestFit = true;
            _genesisBanner.resizeTextMinSize = 12;
            _genesisBanner.resizeTextMaxSize = 18;
            GlobalCosmicChatTheme.StyleUguiText(_genesisBanner, colorOverride: new Color(0.98f, 0.96f, 0.90f, 1f));
            var outline = _genesisBanner.GetComponent<Outline>() ?? _genesisBanner.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.04f, 0.96f);
            outline.effectDistance = new Vector2(1.3f, -1.3f);
            var shadow = _genesisBanner.GetComponent<Shadow>();
            if (shadow != null) { shadow.effectColor = new Color(0f, 0f, 0f, 0.9f); shadow.effectDistance = new Vector2(0f, -2f); }

            _genesisBannerRoot.SetActive(false);
            _genesisBannerCanvas.enabled = false;
        }

        private void UpdateGenesisHud()
        {
            if (_canvas == null) return;
            EnsureGenesisHud();
            if (_postureRoot == null) return;
            var brain = BossBrain;
            bool en = IsGenesisEnglish;
            bool suppressForMenu = MenuOpenState.IsAnyFullMenuOpen;
            bool bossOn = brain != null && IsBossActive && _bossEngaged && _bossBarRoot != null && _bossBarRoot.activeSelf;
            if (bossOn)
            {
                var g = brain.Genesis;
                _postureFill.fillAmount = g.IsStaggered ? g.StaggerRemaining / CrabGenesisTuning.StaggerSeconds : g.Posture01;
                _postureFill.color = g.IsStaggered ? new Color(1f, 0.42f, 0.3f, 0.95f) : Color.white; // t806u: degradê dourado vem do sprite
                string phase = g.Phase == CrabGenesisPhase.Phase1 ? (en ? "Phase 1" : "Fase 1")
                    : g.Phase == CrabGenesisPhase.Phase2SporeBloom ? (en ? "Phase 2 · Vital Nodes" : "Fase 2 · Nódulos Vitais")
                    : (en ? "Phase 3 · Shell Molt" : "Fase 3 · Troca de Casca");
                string extra = g.AliveNodeCount > 0 ? $" · {(en ? "Carapace" : "Carapaça")} -{Mathf.RoundToInt(g.NodeDamageReduction * 100f)}%" : "";
                _postureText.text = (g.IsStaggered ? (en ? "POSTURE BROKEN!" : "POSTURA QUEBRADA!") : (en ? "Posture" : "Postura")) + "  ·  " + phase + extra;
            }
            _postureRoot.SetActive(bossOn);

            string banner = null;
            Color accent = GenesisVfxKit.Emerald;
            if (IsHeroRooted)
            {
                banner = (en ? "ROOTED! " : "ENRAIZADO! ") + $"{Genesis.RootRemaining(HeroUnitId):0.0}s — " + (en ? "your ally can cut you free" : "seu aliado pode cortar as raízes");
                accent = new Color(1f, 0.36f, 0.36f, 1f);
            }
            else if (CanCutAllyRootsNow)
            {
                banner = en ? "[F] / attack: CUT your ally's roots!" : "[F] / atacar: CORTE as raízes do aliado!";
                accent = GenesisVfxKit.Emerald;
            }
            else if (bossOn && Genesis.IsCoreExposed)
            {
                banner = (en ? "CORE EXPOSED! " : "NÚCLEO EXPOSTO! ") + $"×{CrabGenesisTuning.CoreExposedDamageMultiplier:0.0} — {Genesis.CoreExposedRemaining:0.0}s";
                accent = GenesisVfxKit.Gold;
            }
            else if (bossOn && (Genesis.Claws[0].IsWeakPoint || Genesis.Claws[1].IsWeakPoint))
            {
                banner = en ? "Claw regenerating: focus the EMERALD weak point!" : "Pinça regenerando: foque o ponto fraco ESMERALDA!";
                accent = GenesisVfxKit.Emerald;
            }

            bool showBanner = banner != null && !suppressForMenu;
            if (_genesisBannerCanvas != null) _genesisBannerCanvas.enabled = showBanner;
            if (_genesisBannerRoot != null) _genesisBannerRoot.SetActive(showBanner);
            if (showBanner && _genesisBanner != null)
            {
                _genesisBanner.text = banner;
                if (_genesisBannerChrome != null)
                {
                    if (_genesisBannerAccent != accent)
                    {
                        _genesisBannerAccent = accent;
                        _genesisBannerChrome.SetAccent(accent);
                    }
                    _genesisBannerChrome.TickPulse(Time.unscaledTime, 1f);
                }
            }
        }
    }
}
