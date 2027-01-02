using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Movimento dos inimigos comuns/Generais no mapa de Khar-Dûn (arquivo separado só para o movimento, para não
    /// conflitar com o combate/movimento do herói no arquivo principal). Lógica pura em Core: EnemyCrowdSteering.
    /// - Cerco sem empilhar: separação macia + correção dura de sobreposição + slots em anel ao redor do alvo
    ///   (validados no grid: nunca célula 0, nunca do outro lado de penhasco).
    /// - Rota suave: A* + string-pulling no mundo (pula para o waypoint mais distante visível), aceleração e
    ///   desaceleração; a animação recebe a velocidade REAL (deslocamento/dt).
    /// - Bando: quem dá aggro puxa os Idle a até 7 m com caminho andável até o herói (sem cascata).
    /// - Idle vivo: passeio curto em volta de casa (≤ 2,5 m, dentro do leash), pausa e olha em volta.
    /// - Performance: repath escalonado por inimigo, orçamento de A* por frame, reuso da rota e atalho por linha de visada.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public bool MoveInit;
            public int ListIndex = -1;
            public Vector3 Velocity;
            public int LastMoveFrame = -10;
            public float Radius = 0.45f;
            public bool HasPathGoal;
            public float PathGoalX, PathGoalZ;
            public bool HasSlot;
            public int SlotIdx = -1;
            public int SlotCount;
            public float SlotAngle;
            public bool WasEngaged;
            public System.Random Rng;
            public float IdleTimer;
            public bool Wandering;
            public Vector3 WanderTarget;
            public float PatrolAngle;
            public int PatrolDir = 1;
            public int PatrolLegsSincePause;
            public float LookYaw;
            public bool Looking;
            public bool LastSlideWasBlocked;
        }

        // ===== Afinação do movimento (m, s) =====
        private const float EnemyAccel = 20f;            // 0 → 5,4 m/s em ~0,27 s (era 16)
        private const float EnemyDecel = 24f;            // 5,4 → 0 em ~0,22 s (~0,6 m de frenagem)
        private const float EnemySeparationMargin = 0.75f;
        private const float EnemySeparationWeight = 0.6f;
        private const float RepathInterval = 0.5f;
        private const float RepathJitter = 0.15f;
        private const float RepathReuseMeters = 0.8f;
        private const int MaxRepathsPerFrame = 2;
        private const int PathLookahead = 3;
        private const float SlotRingFactor = 0.82f;      // slot a 82% do alcance de ataque (mantém folga natural sem colar no herói)
        private const float SlotStopMeters = 0.3f;
        private const float SlotReassignSeconds = 0.2f;
        private const float ReslotSpeedFactor = 0.75f;   // reposiciona rápido entre golpes (era 0,55)
        private const float SocialAggroMeters = 9f;      // alerta do bando (era 7 m)
        private const int MaxSocialJoiners = 4;
        private const float WanderRadius = 3.8f;         // perímetro padrão de patrulha ao redor de casa
        private const float GeneralPatrolRadius = 4.6f;  // perímetro mais amplo para Generais
        private const float WanderSpeed = 1.35f;         // casa 1,0x com o andar ereto (sem correr/frear na patrulha)
        private const float GeneralPatrolSpeed = 1.25f;
        private const float PartyBodyRadius = 0.55f;
        private const float BossBodyRadius = 2.2f;
        private static readonly float[] PropSlideTangentAnglesDeg = { 35f, -35f, 70f, -70f };

        private int _repathBudget;
        private int _moveFrame;
        private float _slotTimer;
        private bool _lastSlideWasBlocked;
        private bool _lastSlideOverlapEscaped;
        // Âncora do anel por alvo (0 = herói, 1 = parceiro, 2 = acompanhante extra): fixa enquanto o grupo não muda, para o anel não girar
        private readonly float[] _slotBase = new float[3];
        private readonly int[] _slotBaseCount = { -1, -1, -1 };
        private readonly List<SteerAgent> _steerAgents = new List<SteerAgent>(32);
        private float[] _overlapDx = new float[32], _overlapDz = new float[32];
        private readonly List<WorldEnemy> _slotGroup = new List<WorldEnemy>(16);
        private int[] _slotPrev = new int[16], _slotIdxBuf = new int[16];   // sem alocação a cada 0,2 s
        private float[] _slotAngBuf = new float[16];
        private readonly List<float> _slotAx = new List<float>(16), _slotAz = new List<float>(16);
        private readonly List<SocialAggroCandidate> _socialCandidates = new List<SocialAggroCandidate>(32);
        private readonly List<int> _socialJoiners = new List<int>(8);

        // ===== Início/fim do tick dos inimigos =====

        /// <summary>Chamado no começo de TickEnemies: orçamento de A*, inicialização escalonada, agentes e slots.</summary>
        private void BeginEnemyMovementTick(float dt)
        {
            _moveFrame++;
            _repathBudget = MaxRepathsPerFrame;
            int n = _enemies.Count;
            for (int i = 0; i < n; i++)
            {
                var e = _enemies[i];
                e.ListIndex = i;
                if (e.MoveInit) continue;
                e.MoveInit = true;
                if (e.T != null) { e.HomeYaw = e.T.eulerAngles.y; e.HomeYawSet = true; } // direção original no mapa (renascimento)
                bool isScorpion = KharDunCrabRules.IsCrystalScorpionName(e.SpeciesId)
                    || KharDunCrabRules.IsCrystalScorpionName(e.SocketName)
                    || (e.T != null && KharDunCrabRules.IsCrystalScorpionName(e.T.name));
                bool isBrood = KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(e.SpeciesId)
                    || KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(e.SocketName);
                float computedRadius = isScorpion
                    ? 0.72f
                    : (isBrood
                        ? KharDunCrabRules.CrystalBeetleBroodRadiusMeters
                        : (e.Crab != null
                            ? (e.Rank == MonsterCombatRank.General ? 1.10f : 0.78f)
                            : (e.CustomAnim != null
                                ? (e.Rank == MonsterCombatRank.General ? 1.35f : 0.72f)
                                : (e.Rank == MonsterCombatRank.General ? 0.7f : 0.45f))));
                if (e.IsStrategicMiniBoss)
                {
                    if (e.Radius <= 0.05f) e.Radius = Mathf.Max(1.35f, computedRadius);
                }
                else if (isScorpion)
                {
                    float explicitRadius = e.Radius > 0.05f && Mathf.Abs(e.Radius - 0.45f) > 0.001f
                        ? e.Radius
                        : computedRadius;
                    e.Radius = Mathf.Max(0.72f, explicitRadius);
                }
                else if (e.Radius <= 0.05f || Mathf.Abs(e.Radius - 0.45f) <= 0.001f)
                {
                    e.Radius = computedRadius;
                }
                if (isBrood && e.Height <= 0.2f)
                    e.Height = 0.85f;
                int seed = EnemyCrowdSteering.StableHash(e.Id);
                e.Rng = new System.Random(seed);
                // Escalona repath e sentidos: nunca todos no mesmo frame
                e.RepathTimer = EnemyCrowdSteering.StaggerOffset(i, n, RepathInterval);
                e.SenseTimer = EnemyCrowdSteering.StaggerOffset(i, n, 0.2f);
                e.PatrolAngle = (float)(e.Rng.NextDouble() * EnemyCrowdSteering.TwoPi);
                e.PatrolDir = (seed & 1) == 0 ? 1 : -1;
                e.PatrolLegsSincePause = 0;
                e.IdleTimer = 0.25f + (float)e.Rng.NextDouble() * 1.1f; // começa a circular o perímetro logo ao entrar
                e.WasEngaged = IsEngagedState(e);
            }
            RebuildSteerAgents();

            _slotTimer -= dt;
            if (_slotTimer <= 0f)
            {
                _slotTimer = SlotReassignSeconds;
                AssignSlotsForTarget(EnemyPriorityTargetKind.Hero);
                AssignSlotsForTarget(EnemyPriorityTargetKind.Partner);
                AssignSlotsForTarget(EnemyPriorityTargetKind.ExtraAlly);
            }
        }

        /// <summary>Chamado no fim de TickEnemies: bando (aggro social) e correção dura de sobreposição.</summary>
        private void EndEnemyMovementTick(float dt)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                bool engaged = !e.IsJackpotGoblin && IsEngagedState(e) && IsAlive(e);
                if (engaged && !e.WasEngaged)
                {
                    e.WasEngaged = true;
                    e.Wandering = false; e.Looking = false;
                    TriggerSocialAggro(e);
                }
                else e.WasEngaged = engaged;
            }
            ResolveEnemyOverlaps(dt);
        }

        private static bool IsEngagedState(WorldEnemy e) => e.State == EnemyState.Chase || e.State == EnemyState.Attack;

        private static bool IsMovableEnemy(WorldEnemy e) =>
            e != null && e.T != null && !e.IsBoss && !e.IsGenesisNode && !e.IsJackpotGoblin
            && e.State != EnemyState.Dead && e.State != EnemyState.Dying && e.State != EnemyState.Emerging;

        /// <summary>Agentes [0..n) = inimigos (mesma ordem de _enemies); depois herói, parceiro, 3º aliado e Boss (fixos).</summary>
        private void RebuildSteerAgents()
        {
            _steerAgents.Clear();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (IsMovableEnemy(e)) { Vector3 p = e.T.position; _steerAgents.Add(new SteerAgent(p.x, p.z, GetSafeBodyRadius(e), true)); }
                else _steerAgents.Add(new SteerAgent(1e6f + i * 10f, 1e6f, 0f, false)); // fora do mapa: ignorado
            }
            if (_scene != null && _scene.HeroTransform != null && _heroDeathTimer <= 0f)
            {
                Vector3 h = _scene.HeroTransform.position;
                _steerAgents.Add(new SteerAgent(h.x, h.z, PartyBodyRadius, false));
            }
            var pu = PartnerUnit;
            if (pu != null && !pu.IsDowned && _scene != null && _scene.PartnerTransform != null && _scene.PartnerTransform.gameObject.activeInHierarchy)
            {
                Vector3 pp = _scene.PartnerTransform.position;
                _steerAgents.Add(new SteerAgent(pp.x, pp.z, PartyBodyRadius, false));
            }
            var eu = _scene != null ? _scene.ExtraAllyUnit : null;
            if (eu != null && !eu.IsDowned && _scene != null && _scene.ExtraAllyTransform != null && _scene.ExtraAllyTransform.gameObject.activeInHierarchy)
            {
                Vector3 ep = _scene.ExtraAllyTransform.position;
                _steerAgents.Add(new SteerAgent(ep.x, ep.z, PartyBodyRadius, false));
            }
            if (_boss != null && _boss.T != null && IsAlive(_boss) && !(_boss.Boss?.Brain?.IsVanishedInSpecial ?? false))
            {
                Vector3 bp = _boss.T.position;
                _steerAgents.Add(new SteerAgent(bp.x, bp.z, BossBodyRadius, false));
            }
        }

        private void SyncSteerAgent(WorldEnemy e)
        {
            int i = e.ListIndex;
            if (i < 0 || i >= _steerAgents.Count) return;
            Vector3 p = e.T.position;
            var a = _steerAgents[i];
            a.X = p.x; a.Z = p.z;
            _steerAgents[i] = a;
        }

        private bool IsPartyTargetAlive(EnemyPriorityTargetKind kind, out Vector3 pos, out Transform tf, out string unitId)
        {
            pos = HeroPos;
            tf = _scene != null ? _scene.HeroTransform : null;
            unitId = HeroUnitId;

            if (kind == EnemyPriorityTargetKind.Partner)
            {
                var partner = PartnerUnit;
                Transform pt = _scene != null ? _scene.PartnerTransform : null;
                if (partner != null && !partner.IsDowned && partner.CurrentHp > 0 && pt != null && pt.gameObject.activeInHierarchy)
                {
                    pos = pt.position;
                    tf = pt;
                    unitId = PartnerUnitId;
                    return true;
                }
                return false;
            }

            if (kind == EnemyPriorityTargetKind.ExtraAlly)
            {
                var extra = _scene != null ? _scene.ExtraAllyUnit : null;
                Transform et = _scene != null ? _scene.ExtraAllyTransform : null;
                if (extra != null && !extra.IsDowned && extra.CurrentHp > 0
                    && et != null && et.gameObject.activeInHierarchy
                    && (_scene == null || (et != _scene.HeroTransform && et != _scene.PartnerTransform)))
                {
                    pos = et.position;
                    tf = et;
                    unitId = ExtraAllyThreatId;
                    return true;
                }
                return false;
            }

            if (kind == EnemyPriorityTargetKind.Hero)
            {
                if (_heroDeathTimer <= 0f && Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0)
                    return true;
                return false;
            }

            return false;
        }

        /// <summary>Alvo atual do inimigo entre Herói, Parceiro e 3º Aliado (alinhado ao combate e inimizade).</summary>
        private bool ResolveEnemySlotTarget(WorldEnemy e, out EnemyPriorityTargetKind kind, out Vector3 pos, out Transform tf, out string unitId)
        {
            kind = EnemyPriorityTargetKind.None;
            pos = HeroPos;
            tf = _scene != null ? _scene.HeroTransform : null;
            unitId = HeroUnitId;
            if (e == null || e.T == null) return false;

            if (e.AttackTargetKind != EnemyPriorityTargetKind.None
                && IsPartyTargetAlive(e.AttackTargetKind, out pos, out tf, out unitId))
            {
                kind = e.AttackTargetKind;
                return true;
            }

            if (e.LastAttackerTimer > 0f && e.LastAttackerKind != EnemyPriorityTargetKind.None
                && IsPartyTargetAlive(e.LastAttackerKind, out pos, out tf, out unitId))
            {
                kind = e.LastAttackerKind;
                return true;
            }

            bool heroOk = IsPartyTargetAlive(EnemyPriorityTargetKind.Hero, out Vector3 hp, out Transform ht, out _);
            bool partnerOk = IsPartyTargetAlive(EnemyPriorityTargetKind.Partner, out Vector3 pp, out Transform pt, out _);
            bool extraOk = IsPartyTargetAlive(EnemyPriorityTargetKind.ExtraAlly, out Vector3 ep, out Transform et, out _);

            string top = e.Enmity.GetTopHateUnitId(id =>
                (id == HeroUnitId && heroOk)
                || (id == PartnerUnitId && partnerOk)
                || (id == ExtraAllyThreatId && extraOk));
            if (top == ExtraAllyThreatId && extraOk)
            {
                kind = EnemyPriorityTargetKind.ExtraAlly; pos = ep; tf = et; unitId = ExtraAllyThreatId; return true;
            }
            if (top == PartnerUnitId && partnerOk)
            {
                kind = EnemyPriorityTargetKind.Partner; pos = pp; tf = pt; unitId = PartnerUnitId; return true;
            }
            if (top == HeroUnitId && heroOk)
            {
                kind = EnemyPriorityTargetKind.Hero; pos = hp; tf = ht; unitId = HeroUnitId; return true;
            }

            if (e.AlertTargetKind != EnemyPriorityTargetKind.None
                && IsPartyTargetAlive(e.AlertTargetKind, out pos, out tf, out unitId))
            {
                kind = e.AlertTargetKind;
                return true;
            }

            Vector3 cur = e.T.position;
            var closest = EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroOk, heroOk ? FlatDist(cur, hp) : float.MaxValue,
                partnerOk, partnerOk ? FlatDist(cur, pp) : float.MaxValue,
                extraOk, extraOk ? FlatDist(cur, ep) : float.MaxValue);
            if (closest != EnemyPriorityTargetKind.None && IsPartyTargetAlive(closest, out pos, out tf, out unitId))
            {
                kind = closest;
                return true;
            }
            return false;
        }

        // ===== Cerco =====

        private void AssignSlotsForTarget(EnemyPriorityTargetKind targetKind)
        {
            _slotGroup.Clear(); _slotAx.Clear(); _slotAz.Clear();
            Vector3 tp = default;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsMovableEnemy(e) || !IsEngagedState(e)) { if (e != null && !IsEngagedState(e)) e.HasSlot = false; continue; }
                if (!ResolveEnemySlotTarget(e, out EnemyPriorityTargetKind kind, out Vector3 t, out _, out _)) continue;
                if (kind != targetKind) continue;
                tp = t;
                Vector3 p = e.T.position;
                _slotGroup.Add(e); _slotAx.Add(p.x); _slotAz.Add(p.z);
            }
            int count = _slotGroup.Count;
            int g = targetKind == EnemyPriorityTargetKind.ExtraAlly ? 2 : (targetKind == EnemyPriorityTargetKind.Partner ? 1 : 0);
            if (count == 0) { _slotBaseCount[g] = -1; return; }
            if (_slotBaseCount[g] != count)
            {
                _slotBase[g] = EnemyCrowdSteering.ClosestBearing(tp.x, tp.z, _slotAx, _slotAz, count);
                _slotBaseCount[g] = count;
            }
            if (_slotPrev.Length < count) { _slotPrev = new int[count * 2]; _slotIdxBuf = new int[count * 2]; _slotAngBuf = new float[count * 2]; }
            var prev = _slotPrev;
            int prevCount = _slotGroup[0].SlotCount;
            for (int i = 0; i < count; i++)
            {
                prev[i] = _slotGroup[i].HasSlot ? _slotGroup[i].SlotIdx : -1;
                if (_slotGroup[i].SlotCount != prevCount) prevCount = -1; // grupo mudou: sem preferência
            }
            var idx = _slotIdxBuf;
            var ang = _slotAngBuf;
            int n = EnemyCrowdSteering.AssignSurroundSlots(tp.x, tp.z, _slotAx, _slotAz, count, _slotBase[g], prev, prevCount, idx, ang);
            for (int i = 0; i < count; i++)
            {
                var e = _slotGroup[i];
                e.SlotCount = n;
                e.SlotIdx = idx[i];
                e.SlotAngle = ang[i];
                e.HasSlot = idx[i] >= 0 && count > 1; // sozinho não precisa de slot: vai direto no alvo
            }
        }

        /// <summary>Posição viva do slot (anel acompanha o alvo), validada no grid, nos colisores 3D e com LoS corporal. False = vai direto no alvo.</summary>
        private bool TryLiveSlot(WorldEnemy e, Vector3 tp, out Vector3 slot)
        {
            slot = tp;
            var nav = Nav;
            if (e == null || e.T == null || !e.HasSlot || nav == null) return false;

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            float clearance = Mathf.Clamp(bodyR * 0.85f, 0.30f, nav.TileSize * 0.85f);
            float slotCheckRadius = Mathf.Clamp(bodyR * 0.85f, 0.25f, 2.2f);
            float ring = e.AttackRange * SlotRingFactor;

            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
            Transform targetTf = ResolveTargetTransformNear(tp) ?? e.LastTargetTransform;
            Vector3 tpFeet = ResolveTargetFeetPos(e, tp, targetTf);

            bool IsSlotPhysBlocked(float cx, float cz)
            {
                float gy = ResolveSlotSampleGroundY(e, tpFeet.y, cx, cz);
                if (Mathf.Abs(gy - tpFeet.y) > 2.2f) return true;
                return CharacterCollisionSweep.IsBlockedAt(
                    new Vector3(cx, gy, cz),
                    gy,
                    slotCheckRadius,
                    bodyH,
                    CharacterCollisionSweep.DefaultMaxStepUpMeters,
                    e.T,
                    hero,
                    partner,
                    extraAlly);
            }

            // + deslocamento de flanco que muda a cada golpe (o bicho circula/cerca em vez de ficar plantado)
            if (!EnemyCrowdSteering.TryResolveSlot(nav, tp.x, tp.z, e.SlotAngle + e.FlankOffset, ring, clearance, IsSlotPhysBlocked, out float sx, out float sz))
                return false;

            float slotGy = ResolveSlotSampleGroundY(e, tpFeet.y, sx, sz);
            Vector3 slotPos = new Vector3(sx, slotGy, sz);
            if (!HasFullBodyLineOfSight(e, tpFeet, slotPos, targetTf))
                return false;

            slot = slotPos;
            return true;
        }

        /// <summary>Objetivo da perseguição: o slot (se houver e for válido) ou o próprio alvo.</summary>
        private Vector3 ChaseGoal(WorldEnemy e, Vector3 tp, out float stopDist)
        {
            if (TryLiveSlot(e, tp, out Vector3 slot)) { stopDist = SlotStopMeters; return slot; }
            stopDist = e.AttackRange * 0.84f;
            return tp;
        }

        /// <summary>
        /// Já no alcance: entre um golpe e outro, dá a volta pelo anel até o slot (não corta por cima do alvo) olhando
        /// para o alvo; senão freia suave, mantém distância confortável de guarda se colar demais e se ajeita pela
        /// separação. Nunca durante o telegrafado.
        /// </summary>
        private bool AttackShuffleOrBrake(WorldEnemy e, Vector3 tp, float dt)
        {
            Vector3 p = e.T.position;
            EnemySeparation(e, out float sepX, out float sepZ);
            if (e.AttackCd > 0.35f && TryLiveSlot(e, tp, out Vector3 slot))
            {
                float d = FlatDist(p, slot);
                if (d > 0.45f)
                {
                    float ring = e.AttackRange * SlotRingFactor;
                    EnemyCrowdSteering.RingStrafeDirection(tp.x, tp.z, p.x, p.z, slot.x, slot.z, ring, out float dx, out float dz);
                    float spd = e.MoveSpeed * ReslotSpeedFactor;
                    spd = EnemyCrowdSteering.ArrivalSpeed(spd, d, EnemyDecel);
                    Vector3 desired = new Vector3(dx, 0f, dz) * spd + new Vector3(sepX, 0f, sepZ) * (spd * EnemySeparationWeight);
                    // Troca de flanco: anda virado para onde vai (anima a passada sem deslizar) e volta a encarar em guarda
                    MoveEnemyWithVelocity(e, Vector3.ClampMagnitude(desired, e.MoveSpeed * ReslotSpeedFactor), dt, true);
                    return true;
                }
            }

            Vector3 guardVel = new Vector3(sepX, 0f, sepZ) * (e.MoveSpeed * 0.3f);
            if (!e.IsRangedFireWolf)
            {
                float distToTarget = FlatDist(p, tp);
                float minComfort = MonsterAggressionRules.PreferredStrikeStopMeters(e.AttackRange, GetSafeBodyRadius(e), PartyBodyRadius) - 0.12f;
                if (distToTarget < minComfort && distToTarget > 0.001f)
                {
                    Vector3 away = new Vector3(p.x - tp.x, 0f, p.z - tp.z) / distToTarget;
                    float backSpd = EnemyCrowdSteering.ArrivalSpeed(e.MoveSpeed * 0.45f, minComfort - distToTarget, EnemyDecel);
                    guardVel = Vector3.ClampMagnitude(away * backSpd + guardVel, e.MoveSpeed * 0.5f);
                }
            }
            MoveEnemyWithVelocity(e, guardVel, dt, false);
            return false;
        }

        // ===== Bando =====

        private void TriggerSocialAggro(WorldEnemy caller)
        {
            var nav = Nav;
            if (nav == null || caller == null || caller.T == null || caller.IsJackpotGoblin || _heroDeathTimer > 0f) return;
            if (!ResolveEnemySlotTarget(caller, out EnemyPriorityTargetKind targetKind, out Vector3 targetPos, out Transform targetTf, out string targetUnitId))
                return;
            if (targetKind == EnemyPriorityTargetKind.Hero && HeroInvisibleToSight())
                return;

            _socialCandidates.Clear();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                bool idle = IsMovableEnemy(e) && e.State == EnemyState.Idle && IsAlive(e);
                Vector3 p = e != null && e.T != null ? e.T.position : new Vector3(1e6f, 0f, 1e6f);
                _socialCandidates.Add(new SocialAggroCandidate(p.x, p.z, idle));
            }
            int callerIdx = caller.ListIndex;
            if (callerIdx < 0 || callerIdx >= _enemies.Count || _enemies[callerIdx] != caller) callerIdx = _enemies.IndexOf(caller);
            if (callerIdx < 0) return;

            EnemyCrowdSteering.SelectSocialAggroJoiners(callerIdx, _socialCandidates, SocialAggroMeters, idx =>
            {
                Vector3 q = _enemies[idx].T.position;
                if (Mathf.Abs(q.y - targetPos.y) > 3.5f) return false;
                return nav.FindPathWorld(q.x, q.z, targetPos.x, targetPos.z, null); // mesma regra do aggro: mesmo piso + rota andável
            }, _socialJoiners, MaxSocialJoiners);

            for (int k = 0; k < _socialJoiners.Count; k++)
            {
                var j = _enemies[_socialJoiners[k]];
                j.Enmity.AddEnmity(targetUnitId, 300f, 500f);
                j.AttackTargetKind = targetKind;
                j.LastTargetTransform = targetTf;
                j.AttackOnPartner = targetKind == EnemyPriorityTargetKind.Partner;
                j.AlertTargetKind = targetKind;
                j.State = EnemyState.Chase;
                j.Awareness = MonsterAwareness.Engaged;
                j.UnseenSeconds = 0f;
                j.WasEngaged = true; // entrou pelo bando: não puxa outros
                j.Wandering = false; j.Looking = false;
                j.Path.Clear(); j.PathIdx = 0; j.HasPathGoal = false;
                j.LastKnownPos = targetPos;
                j.HasLastKnown = true;
                j.ReachedLastKnown = false;
                ResetSmartAvoidance(j);
                UpdateCombatStanceFlag(j);
                j.RepathTimer = EnemyCrowdSteering.StaggerOffset(k, _socialJoiners.Count, 0.25f);
                j.ShowBarTimer = 3f;
                Vector3 p = j.T.position;
                FloatingDamageNumberSystem.Spawn(p + Vector3.up * (j.Height + 0.3f), 0, DamagePopupKind.Status, false, false, "!");
            }
        }

        // ===== Patrulha contínua em perímetro =====

        /// <summary>
        /// Todo monstro (soldados, batedores, monstros de pedra, caranguejos e Generais) circula continuamente
        /// ao redor de um perímetro centrado em Home, com pausas breves a cada 2–3 trechos para observar o ambiente.
        /// Só no Idle; os sentidos continuam no switch.
        /// </summary>
        private void TickIdleWander(WorldEnemy e, float dt)
        {
            var nav = Nav;
            if (nav == null || e.T == null || e.Rng == null) return;
            if (e.Path.Count > 0) { e.Path.Clear(); e.HasPathGoal = false; } // rota velha (volta p/ casa) não vaza para o próximo aggro

            float patrolSpeed = e.Rank == MonsterCombatRank.General ? GeneralPatrolSpeed : WanderSpeed;
            float patrolRadius = e.Rank == MonsterCombatRank.General ? GeneralPatrolRadius : WanderRadius;

            if (e.Wandering)
            {
                Vector3 p = e.T.position;
                float d = FlatDist(p, e.WanderTarget);
                if (d <= 0.30f || FlatDist(p, e.Home) > LeashMeters * 0.55f)
                {
                    e.Wandering = false;
                    e.PatrolLegsSincePause++;
                    if (e.PatrolLegsSincePause >= 2)
                    {
                        // Pausa curta natural após 2 trechos do perímetro para olhar ao redor e seguir circulando
                        e.PatrolLegsSincePause = 0;
                        e.Looking = true;
                        float turn = (float)(25.0 + e.Rng.NextDouble() * 45.0) * (e.PatrolDir >= 0 ? 1f : -1f);
                        e.LookYaw = e.T.eulerAngles.y + turn;
                        e.IdleTimer = 1.25f + (float)e.Rng.NextDouble() * 1.15f;
                        BrakeEnemy(e, dt);
                    }
                    else
                    {
                        // Segue direto para o próximo vértice do perímetro sem travar
                        e.IdleTimer = 0f;
                        TryBeginNextPerimeterLeg(e, nav, patrolRadius);
                        if (!e.Wandering) BrakeEnemy(e, dt);
                    }
                    return;
                }
                Vector3 dir = new Vector3(e.WanderTarget.x - p.x, 0f, e.WanderTarget.z - p.z) / d;
                float spd = EnemyCrowdSteering.ArrivalSpeed(patrolSpeed, d - 0.1f, EnemyDecel * 0.5f);
                EnemySeparation(e, out float sx, out float sz);
                Vector3 desired = Vector3.ClampMagnitude(dir * spd + new Vector3(sx, 0f, sz) * (patrolSpeed * EnemySeparationWeight * 0.45f), patrolSpeed);
                bool hadPreAvoidIntent = desired.sqrMagnitude > 0.01f;
                desired = ComputeSmartObstacleAvoidanceVelocity(e, desired, e.WanderTarget, patrolSpeed, dt);
                Vector3 moved = MoveEnemyWithVelocity(e, desired, dt, true);
                if ((_lastSlideWasBlocked && moved.sqrMagnitude < desired.sqrMagnitude * dt * dt * 0.06f)
                    || (moved.sqrMagnitude < 1e-8f && (desired.sqrMagnitude > 0.01f || hadPreAvoidIntent) && e.Velocity.sqrMagnitude < 1e-6f))
                {
                    // Bloqueado num trecho: inverte o sentido do perímetro e escolhe novo ponto livre rapidamente
                    e.Wandering = false;
                    e.PatrolDir = e.PatrolDir >= 0 ? -1 : 1;
                    e.IdleTimer = 0.4f + (float)e.Rng.NextDouble() * 0.5f;
                }
                return;
            }

            BrakeEnemy(e, dt);
            if (e.Looking)
            {
                Quaternion want = Quaternion.Euler(0f, e.LookYaw, 0f);
                e.T.rotation = Quaternion.Slerp(e.T.rotation, want, Mathf.Clamp01(dt * 3.0f));
                if (Quaternion.Angle(e.T.rotation, want) < 2f) e.Looking = false;
            }
            e.IdleTimer -= dt;
            if (e.IdleTimer > 0f) return;

            if (!TryBeginNextPerimeterLeg(e, nav, patrolRadius))
                e.IdleTimer = 0.8f + (float)e.Rng.NextDouble() * 0.8f;
        }

        private bool TryBeginNextPerimeterLeg(WorldEnemy e, WalkGridNavGraph nav, float patrolRadius)
        {
            Vector3 cur = e.T.position;
            float clearance = Mathf.Clamp(GetSafeBodyRadius(e) * 0.8f, 0.25f, nav.TileSize * 0.75f);
            int dir = e.PatrolDir == 0 ? 1 : e.PatrolDir;
            if (EnemyCrowdSteering.PickPerimeterPatrolPoint(
                    nav, e.Home.x, e.Home.z, cur.x, cur.z, patrolRadius, LeashMeters,
                    e.PatrolAngle, ref dir, clearance, out float wx, out float wz, out float nextAngle))
            {
                e.PatrolDir = dir;
                e.PatrolAngle = nextAngle;
                e.Wandering = true;
                e.Looking = false;
                e.WanderTarget = new Vector3(wx, cur.y, wz);
                return true;
            }
            // Fallback: se o perímetro circular estiver muito estreito (corredor/ponte), usa ponto andável próximo de Home
            if (EnemyCrowdSteering.PickWanderPoint(nav, e.Home.x, e.Home.z, cur.x, cur.z, patrolRadius, LeashMeters, e.Rng,
                    clearance * 0.5f, out float fx, out float fz)
                || EnemyCrowdSteering.PickWanderPoint(nav, e.Home.x, e.Home.z, cur.x, cur.z, patrolRadius, LeashMeters, e.Rng,
                    0f, out fx, out fz))
            {
                e.Wandering = true;
                e.Looking = false;
                e.WanderTarget = new Vector3(fx, cur.y, fz);
                return true;
            }
            return false;
        }

        // ===== Movimento base =====

        private void EnemySeparation(WorldEnemy e, out float sx, out float sz)
        {
            sx = 0f; sz = 0f;
            if (e == null || e.T == null || e.ListIndex < 0 || e.ListIndex >= _steerAgents.Count) return;
            EnemyCrowdSteering.SeparationPush(e.ListIndex, _steerAgents, EnemySeparationMargin, out sx, out sz);
            float magSq = sx * sx + sz * sz;
            if (magSq < 1e-6f) return;

            float bodyR = GetSafeBodyRadius(e);
            float bodyH = GetSafeBodyHeight(e);
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            Vector3 p = e.T.position;
            float baseGy = !float.IsNaN(e.GroundY) && !float.IsInfinity(e.GroundY) ? e.GroundY : SampleEnemyGroundY(e, p.x, p.z);
            Vector3 from = new Vector3(p.x, baseGy, p.z);

            float mag = Mathf.Sqrt(magSq);
            float probeDist = Mathf.Clamp(bodyR * 0.65f, 0.25f, 0.70f);
            var nav = Nav;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;

            bool IsPushBlocked(float px, float pz)
            {
                if (nav != null)
                {
                    bool startOk = nav.WorldToCell(p.x, p.z, out int sgx, out int sgy) && nav.IsWalkable(sgx, sgy);
                    if (startOk
                        ? !nav.CanMoveWorld(p.x, p.z, px, pz)
                        : !EnemyCrowdSteering.TryMoveOnGrid(nav, p.x, p.z, px - p.x, pz - p.z, out _, out _))
                        return true;
                }
                float gy = ResolveEnemySweepGroundY(e, p.x, p.z, px, pz);
                return CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(p.x, gy, p.z),
                    new Vector3(px, gy, pz),
                    gy,
                    bodyR,
                    bodyH,
                    maxStepUp,
                    e.T,
                    hero,
                    partner,
                    extraAlly);
            }

            float candX = p.x + (sx / mag) * probeDist;
            float candZ = p.z + (sz / mag) * probeDist;
            if (!IsPushBlocked(candX, candZ))
                return;

            // Projeta fora a componente entrando no prop sólido para a multidão nunca esmagar monstros largos contra obstáculos
            float candGy = ResolveEnemySweepGroundY(e, p.x, p.z, candX, candZ);
            Collider hitCol = CharacterCollisionSweep.FindFirstBlockingColliderAt(
                new Vector3(candX, candGy, candZ), candGy, bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly);
            if (hitCol != null)
            {
                bool canClosestPoint = hitCol is BoxCollider || hitCol is SphereCollider || hitCol is CapsuleCollider
                    || (hitCol is MeshCollider mc && mc.convex);
                Vector3 closest = canClosestPoint ? hitCol.ClosestPoint(from) : hitCol.ClosestPointOnBounds(from);
                Vector2 away = new Vector2(from.x - closest.x, from.z - closest.z);
                if (away.sqrMagnitude < 1e-6f)
                {
                    Vector3 c = hitCol.bounds.center;
                    away = new Vector2(from.x - c.x, from.z - c.z);
                }
                if (away.sqrMagnitude >= 1e-6f)
                {
                    away.Normalize();
                    float inward = sx * away.x + sz * away.y;
                    if (inward < 0f)
                    {
                        float projX = sx - away.x * inward;
                        float projZ = sz - away.y * inward;
                        float projMag = Mathf.Sqrt(projX * projX + projZ * projZ);
                        if (projMag > 1e-4f && !IsPushBlocked(p.x + (projX / projMag) * probeDist, p.z + (projZ / projMag) * probeDist))
                        {
                            sx = projX;
                            sz = projZ;
                            return;
                        }
                    }
                }
            }

            bool preferX = Mathf.Abs(sx) >= Mathf.Abs(sz);
            if (preferX && Mathf.Abs(sx) > 1e-4f && !IsPushBlocked(p.x + Mathf.Sign(sx) * probeDist, p.z))
            {
                sz = 0f;
                return;
            }
            if (Mathf.Abs(sz) > 1e-4f && !IsPushBlocked(p.x, p.z + Mathf.Sign(sz) * probeDist))
            {
                sx = 0f;
                return;
            }
            if (!preferX && Mathf.Abs(sx) > 1e-4f && !IsPushBlocked(p.x + Mathf.Sign(sx) * probeDist, p.z))
            {
                sz = 0f;
                return;
            }

            sx = 0f;
            sz = 0f;
        }

        private void BrakeEnemy(WorldEnemy e, float dt) => MoveEnemyWithVelocity(e, Vector3.zero, dt, true);

        private static bool IsFiniteMovementFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>
        /// Acelera/desacelera até `desiredVel` e anda só por chão andável (desliza na parede, nunca célula 0/penhasco).
        /// A animação recebe a velocidade REAL. Retorna o deslocamento feito neste frame.
        /// </summary>
        private Vector3 MoveEnemyWithVelocity(WorldEnemy e, Vector3 desiredVel, float dt, bool faceMove)
        {
            if (e == null || e.T == null) return Vector3.zero;
            if (_moveFrame - e.LastMoveFrame > 1) e.Velocity = Vector3.zero; // ficou parado (telegrafado/knockback): parte do zero
            e.LastMoveFrame = _moveFrame;
            _lastSlideWasBlocked = false;
            _lastSlideOverlapEscaped = false;
            e.LastSlideWasBlocked = false;
            if (!IsFiniteMovementFloat(e.Velocity.x) || !IsFiniteMovementFloat(e.Velocity.z))
                e.Velocity = Vector3.zero;
            if (!IsFiniteMovementFloat(desiredVel.x) || !IsFiniteMovementFloat(desiredVel.z))
                desiredVel = Vector3.zero;
            if (!IsFiniteMovementFloat(dt) || dt <= 0f) { DriveEnemyAnim(e, e.Velocity, 0f, faceMove); return Vector3.zero; }

            Vector3 steerVel = desiredVel;
            bool isSidewaysCrab = e.Crab != null && !e.Crab.WalkForward;
            float turnRate = isSidewaysCrab
                ? (e.State == EnemyState.Idle ? 11f : 14f)
                : (e.State == EnemyState.Idle ? 6.5f : 11f);
            if (faceMove && desiredVel.sqrMagnitude > 0.01f)
            {
                Vector3 desiredDir = desiredVel.normalized;
                float alignDot = Vector3.Dot(e.T.forward, desiredDir);
                // Vira na direção do passo antes de acelerar 100%: evita deslize lateral/traseiro nas curvas da patrulha.
                // Caranguejos andam de lado (não precisam frear a 32% nas curvas — isso derrubava walkW abaixo de 0,9 m/s e chicoteava o SideYaw).
                float minTurnScale = isSidewaysCrab ? 0.78f : 0.32f;
                float turnScale = Mathf.Lerp(minTurnScale, 1.0f, Mathf.Clamp01((alignDot + 0.25f) / 1.05f));
                steerVel *= turnScale;
                e.T.rotation = Quaternion.Slerp(e.T.rotation, Quaternion.LookRotation(desiredDir, Vector3.up), Mathf.Clamp01(dt * turnRate));
            }

            float vx = e.Velocity.x, vz = e.Velocity.z;
            EnemyCrowdSteering.Accelerate(ref vx, ref vz, steerVel.x, steerVel.z, EnemyAccel, EnemyDecel, dt);
            Vector3 p = e.T.position;
            if (!IsFiniteMovementFloat(p.x) || !IsFiniteMovementFloat(p.z))
            {
                e.Velocity = Vector3.zero;
                DriveEnemyAnim(e, e.Velocity, dt, faceMove);
                return Vector3.zero;
            }
            float dx = vx * dt, dz = vz * dt;
            var nav = Nav;
            float nx = p.x, nz = p.z;
            if (dx * dx + dz * dz < 1e-10f)
            {
                // Passo minúsculo (hit-stop / dt pequeno): não anda, mas não perde a velocidade.
                // Se estiver preso/sobreposto a um prop sólido, ainda tenta escape não-alocante.
                if (dt > 1e-4f)
                {
                    if (TryEscapeOverlapWhenStationary(e, p.x, p.z, dt, out float ex, out float ez))
                    {
                        Vector3 escMoved = new Vector3(ex - p.x, 0f, ez - p.z);
                        if (escMoved.sqrMagnitude > 1e-10f)
                        {
                            SetEnemyGroundPos(e, ex, ez, dt);
                            e.Velocity = new Vector3(vx, 0f, vz);
                            DriveEnemyAnim(e, e.Velocity, dt, faceMove);
                            return escMoved;
                        }
                    }
                    else if (nav != null && nav.WorldToCell(p.x, p.z, out int sgx, out int sgz))
                    {
                        float sGridY = nav.CellWorldY(sgx, sgz);
                        float footOff = IsFiniteMovementFloat(e.FootOffsetY) ? e.FootOffsetY : 0f;
                        if (IsFiniteMovementFloat(sGridY)
                            && IsFiniteMovementFloat(p.y)
                            && p.y > sGridY + footOff + CharacterCollisionSweep.DefaultMaxStepUpMeters + 0.05f)
                        {
                            SetEnemyGroundPos(e, p.x, p.z, dt);
                        }
                    }
                }
                e.Velocity = new Vector3(vx, 0f, vz);
                DriveEnemyAnim(e, e.Velocity, dt, faceMove);
                return Vector3.zero;
            }
            bool gridBlockedOrDeflected = false;
            if (nav == null)
            {
                nx = p.x + dx;
                nz = p.z + dz;
            }
            else if (!EnemyCrowdSteering.TryMoveOnGrid(nav, p.x, p.z, dx, dz, out nx, out nz))
            {
                nx = p.x;
                nz = p.z;
                gridBlockedOrDeflected = true;
            }
            else if (Mathf.Abs((nx - p.x) - dx) > 1e-4f || Mathf.Abs((nz - p.z) - dz) > 1e-4f)
            {
                gridBlockedOrDeflected = true;
            }
            // Mesmo sem _nav (ou se o grid bloqueou o passo), aplica colisao/slide com tangentes e escape de props solidos.
            ApplyPropCollisionSlide(e, p.x, p.z, ref nx, ref nz, dt);
            if (gridBlockedOrDeflected)
            {
                _lastSlideWasBlocked = true;
                e.LastSlideWasBlocked = true;
            }

            Vector3 moved = new Vector3(nx - p.x, 0f, nz - p.z);
            e.Velocity = moved / dt; // deslizou/travou: a velocidade segue o movimento real
            if (moved.sqrMagnitude > 1e-10f)
            {
                SetEnemyGroundPos(e, nx, nz, dt);
                if (faceMove && moved.sqrMagnitude > 1e-6f && desiredVel.sqrMagnitude <= 0.01f)
                    e.T.rotation = Quaternion.Slerp(e.T.rotation, Quaternion.LookRotation(moved.normalized, Vector3.up), Mathf.Clamp01(dt * turnRate));
            }
            DriveEnemyAnim(e, e.Velocity, dt, faceMove);
            return moved;
        }


        private void GetEnemyPropCollisionDimensions(WorldEnemy e, out float bodyR, out float bodyH)
        {
            float safeR = GetSafeBodyRadius(e);
            bodyR = Mathf.Clamp(
                IsFiniteMovementFloat(safeR) && safeR > 0.05f ? safeR : CharacterCollisionSweep.DefaultRadius,
                CharacterCollisionSweep.DefaultRadius, 2.2f);
            bool isBrood = KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(e.SpeciesId)
                || KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(e.SocketName);
            float fallbackH = isBrood ? 0.85f : CharacterCollisionSweep.DefaultHeight;
            float rawH = IsFiniteMovementFloat(e.Height) && e.Height > 0.2f
                ? e.Height
                : (isBrood ? fallbackH : GetSafeBodyHeight(e));
            bodyH = Mathf.Clamp(IsFiniteMovementFloat(rawH) ? rawH : fallbackH, 0.8f, 5.5f);
        }

        private float ResolveEnemyFeetGroundY(WorldEnemy e, float x, float z)
        {
            float sampled = SampleEnemyGroundY(e, x, z);
            if (IsFiniteMovementFloat(sampled))
                return sampled;
            if (e != null && IsFiniteMovementFloat(e.GroundY))
                return e.GroundY;
            return 0f;
        }

        private bool TryEscapeOverlapWhenStationary(WorldEnemy e, float fromX, float fromZ, float dt, out float escX, out float escZ)
        {
            escX = fromX;
            escZ = fromZ;
            if (e == null || e.T == null || !IsFiniteMovementFloat(fromX) || !IsFiniteMovementFloat(fromZ))
                return false;

            GetEnemyPropCollisionDimensions(e, out float bodyR, out float bodyH);
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
            float escapeGy = ResolveEnemyFeetGroundY(e, fromX, fromZ);
            if (!CharacterCollisionSweep.IsBlockedAt(
                    new Vector3(fromX, escapeGy, fromZ), escapeGy, bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                return false;

            _lastSlideWasBlocked = true;
            e.LastSlideWasBlocked = true;
            float effDt = IsFiniteMovementFloat(dt) && dt >= 0f ? dt : Time.deltaTime;
            float dtStep = effDt > 1e-4f ? Mathf.Clamp(effDt * 4.5f, 0.04f, 0.25f) : 0.08f;
            if (TryApplyPropOverlapEscape(e, fromX, fromZ, escapeGy, bodyR, bodyH, maxStepUp,
                    hero, partner, extraAlly, dtStep, out escX, out escZ))
            {
                _lastSlideOverlapEscaped = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Desliza no eixo ou em tangentes rotacionadas (±35°, ±70°) se o passo no grid cair dentro de um prop solido,
        /// usando o tamanho real do corpo do monstro e a altura do chao amostrada no candidato XZ. Quando o monstro ja
        /// estiver sobreposto a um prop/coluna e todos os slides falharem, aplica escape curto via
        /// <see cref="CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ"/> (com fallback tangencial ±35°/±70°).
        /// </summary>
        private void ApplyPropCollisionSlide(WorldEnemy e, float fromX, float fromZ, ref float nx, ref float nz, float dt = -1f)
        {
            _lastSlideWasBlocked = false;
            _lastSlideOverlapEscaped = false;
            if (e == null) return;
            e.LastSlideWasBlocked = false;
            if (!IsFiniteMovementFloat(fromX) || !IsFiniteMovementFloat(fromZ))
                return;
            if (!IsFiniteMovementFloat(nx) || !IsFiniteMovementFloat(nz))
            {
                nx = fromX;
                nz = fromZ;
            }

            float effDt = IsFiniteMovementFloat(dt) && dt >= 0f ? dt : Time.deltaTime;
            float ddx = nx - fromX;
            float ddz = nz - fromZ;
            bool hasX = Mathf.Abs(ddx) >= 1e-6f;
            bool hasZ = Mathf.Abs(ddz) >= 1e-6f;
            if (!hasX && !hasZ)
            {
                if (TryEscapeOverlapWhenStationary(e, fromX, fromZ, effDt, out float ex, out float ez))
                {
                    nx = ex;
                    nz = ez;
                }
                return;
            }

            GetEnemyPropCollisionDimensions(e, out float bodyR, out float bodyH);
            float maxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;

            float gy = ResolveEnemySweepGroundY(e, fromX, fromZ, nx, nz);
            if (!CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(fromX, gy, fromZ), new Vector3(nx, gy, nz), gy,
                    bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                return;

            _lastSlideWasBlocked = true;
            e.LastSlideWasBlocked = true;

            var nav = Nav;
            int fgx = 0, fgz = 0;
            bool startInGrid = nav != null && nav.WorldToCell(fromX, fromZ, out fgx, out fgz);
            bool startWalkable = nav == null || (startInGrid && nav.IsWalkable(fgx, fgz));
            bool startTerrainWalkable = nav != null && startInGrid && nav.IsTerrainWalkable(fgx, fgz);
            bool CanStepGridCand(float cx, float cz)
            {
                if (nav == null) return true;
                if (startWalkable) return nav.CanMoveWorld(fromX, fromZ, cx, cz);
                if (!nav.WorldToCell(cx, cz, out int cgx, out int cgz)) return false;
                return nav.IsWalkable(cgx, cgz)
                    || (startTerrainWalkable && nav.CanMoveWorld(fromX, fromZ, cx, cz, true));
            }

            bool preferX = Mathf.Abs(ddx) >= Mathf.Abs(ddz);
            for (int axisPass = 0; axisPass < 2; axisPass++)
            {
                bool tryX = (axisPass == 0) == preferX;
                if (tryX && hasX)
                {
                    if (CanStepGridCand(nx, fromZ))
                    {
                        float gyX = ResolveEnemySweepGroundY(e, fromX, fromZ, nx, fromZ);
                        if (!CharacterCollisionSweep.IsMoveBlockedBySolid(
                                new Vector3(fromX, gyX, fromZ), new Vector3(nx, gyX, fromZ), gyX,
                                bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                        {
                            nz = fromZ;
                            return;
                        }
                    }
                }
                else if (!tryX && hasZ)
                {
                    if (CanStepGridCand(fromX, nz))
                    {
                        float gyZ = ResolveEnemySweepGroundY(e, fromX, fromZ, fromX, nz);
                        if (!CharacterCollisionSweep.IsMoveBlockedBySolid(
                                new Vector3(fromX, gyZ, fromZ), new Vector3(fromX, gyZ, nz), gyZ,
                                bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                        {
                            nx = fromX;
                            return;
                        }
                    }
                }
            }

            // Deslizamento tangencial angulado (±35°, ±70° em stepLen) para paredes arredondadas/inclinadas e cápsulas
            float stepLen = Mathf.Sqrt(ddx * ddx + ddz * ddz);
            if (stepLen >= 1e-5f)
            {
                int side = e.ProgressState.DetourSide < 0 ? -1 : 1;
                for (int i = 0; i < PropSlideTangentAnglesDeg.Length; i++)
                {
                    float rad = (PropSlideTangentAnglesDeg[i] * side) * Mathf.Deg2Rad;
                    float cosA = Mathf.Cos(rad);
                    float sinA = Mathf.Sin(rad);
                    float candX = fromX + (ddx * cosA - ddz * sinA);
                    float candZ = fromZ + (ddx * sinA + ddz * cosA);
                    if (!CanStepGridCand(candX, candZ))
                        continue;
                    float gyRot = ResolveEnemySweepGroundY(e, fromX, fromZ, candX, candZ);
                    if (!CharacterCollisionSweep.IsMoveBlockedBySolid(
                            new Vector3(fromX, gyRot, fromZ), new Vector3(candX, gyRot, candZ), gyRot,
                            bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                    {
                        nx = candX;
                        nz = candZ;
                        return;
                    }
                }
            }

            float preferredStep = stepLen > 0.01f
                ? Mathf.Clamp(stepLen, 0.04f, 0.25f)
                : (effDt > 1e-4f ? Mathf.Clamp(effDt * 4.5f, 0.04f, 0.25f) : 0.08f);
            float curEscapeGy = ResolveEnemyFeetGroundY(e, fromX, fromZ);
            if (TryApplyPropOverlapEscape(e, fromX, fromZ, curEscapeGy, bodyR, bodyH, maxStepUp,
                    hero, partner, extraAlly, preferredStep, out float escX, out float escZ))
            {
                nx = escX;
                nz = escZ;
                _lastSlideOverlapEscaped = true;
                return;
            }

            nx = fromX;
            nz = fromZ;
        }

        private bool TryApplyPropOverlapEscape(
            WorldEnemy e, float fromX, float fromZ, float groundY,
            float bodyR, float bodyH, float maxStepUp,
            Transform hero, Transform partner, Transform extraAlly,
            float preferredStep, out float escX, out float escZ)
        {
            escX = fromX;
            escZ = fromZ;
            if (e == null || !IsFiniteMovementFloat(fromX) || !IsFiniteMovementFloat(fromZ) || !IsFiniteMovementFloat(groundY))
                return false;
            Vector3 cur = new Vector3(fromX, groundY, fromZ);
            if (!CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                    cur, groundY, out Vector3 escDir, bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                return false;
            if (!IsFiniteMovementFloat(escDir.x) || !IsFiniteMovementFloat(escDir.z))
                return false;

            float primary = Mathf.Clamp(IsFiniteMovementFloat(preferredStep) ? preferredStep : 0.08f, 0.04f, 0.25f);
            if (TryAcceptOverlapEscapeStep(e, fromX, fromZ, escDir, primary, bodyR, bodyH, maxStepUp,
                    hero, partner, extraAlly, out escX, out escZ))
                return true;
            if (primary > 0.10f && TryAcceptOverlapEscapeStep(e, fromX, fromZ, escDir, 0.08f, bodyR, bodyH, maxStepUp,
                    hero, partner, extraAlly, out escX, out escZ))
                return true;

            int side = e.ProgressState.DetourSide < 0 ? -1 : 1;
            float tangentStep = Mathf.Min(primary, 0.16f);
            for (int i = 0; i < PropSlideTangentAnglesDeg.Length; i++)
            {
                float rad = (PropSlideTangentAnglesDeg[i] * side) * Mathf.Deg2Rad;
                float cosA = Mathf.Cos(rad);
                float sinA = Mathf.Sin(rad);
                Vector3 rotDir = new Vector3(escDir.x * cosA - escDir.z * sinA, 0f, escDir.x * sinA + escDir.z * cosA);
                if (TryAcceptOverlapEscapeStep(e, fromX, fromZ, rotDir, tangentStep, bodyR, bodyH, maxStepUp,
                        hero, partner, extraAlly, out escX, out escZ))
                    return true;
                if (tangentStep > 0.10f && TryAcceptOverlapEscapeStep(e, fromX, fromZ, rotDir, 0.08f, bodyR, bodyH, maxStepUp,
                        hero, partner, extraAlly, out escX, out escZ))
                    return true;
            }
            return false;
        }

        private bool TryAcceptOverlapEscapeStep(
            WorldEnemy e, float fromX, float fromZ, Vector3 escDir, float stepDist,
            float bodyR, float bodyH, float maxStepUp,
            Transform hero, Transform partner, Transform extraAlly,
            out float escX, out float escZ)
        {
            escX = fromX;
            escZ = fromZ;
            float candX = fromX + escDir.x * stepDist;
            float candZ = fromZ + escDir.z * stepDist;
            if (!IsFiniteMovementFloat(candX) || !IsFiniteMovementFloat(candZ))
                return false;

            var nav = Nav;
            if (nav != null)
            {
                int fgx = 0, fgz = 0;
                bool startInGrid = nav.WorldToCell(fromX, fromZ, out fgx, out fgz);
                bool startWalkable = startInGrid && nav.IsWalkable(fgx, fgz);
                if (startWalkable)
                {
                    if (!nav.CanMoveWorld(fromX, fromZ, candX, candZ))
                        return false;
                }
                else
                {
                    if (!nav.WorldToCell(candX, candZ, out int cgx, out int cgz))
                        return false;
                    bool startTerrainWalkable = startInGrid && nav.IsTerrainWalkable(fgx, fgz);
                    bool gridOk = nav.IsWalkable(cgx, cgz)
                        || (startTerrainWalkable && nav.CanMoveWorld(fromX, fromZ, candX, candZ, true));
                    if (!gridOk)
                        return false;
                }
            }

            float candGroundY = ResolveEnemySweepGroundY(e, fromX, fromZ, candX, candZ);
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(fromX, candGroundY, fromZ),
                    new Vector3(candX, candGroundY, candZ),
                    candGroundY, bodyR, bodyH, maxStepUp, e.T, hero, partner, extraAlly))
                return false;

            escX = candX;
            escZ = candZ;
            return true;
        }

        private float SampleEnemyGroundY(WorldEnemy e, float x, float z)
        {
            var nav = Nav;
            float rawGroundY = e != null ? e.GroundY : 0f;
            bool hasRawGroundY = IsFiniteMovementFloat(rawGroundY);
            float safeFallback = hasRawGroundY ? rawGroundY : 0f;
            if (!IsFiniteMovementFloat(x) || !IsFiniteMovementFloat(z))
                return safeFallback;

            int gx = 0, gz = 0;
            bool onGrid = nav != null && nav.WorldToCell(x, z, out gx, out gz);
            float gridY = onGrid ? nav.CellWorldY(gx, gz) : safeFallback;
            if (!IsFiniteMovementFloat(gridY))
                gridY = safeFallback;
            float fallback = hasRawGroundY ? rawGroundY : gridY;
            float probeY = Mathf.Max(gridY, fallback);
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            float sampled = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                new Vector3(x, probeY, z),
                gridY, e != null ? e.T : null, hero, CharacterCollisionSweep.DefaultMaxStepUpMeters, fallback);
            return IsFiniteMovementFloat(sampled) ? sampled : gridY;
        }

        private float ResolveSlotSampleGroundY(WorldEnemy e, float refY, float x, float z)
        {
            var nav = Nav;
            float safeRef = IsFiniteMovementFloat(refY)
                ? refY
                : (e != null && IsFiniteMovementFloat(e.GroundY) ? e.GroundY : 0f);
            if (!IsFiniteMovementFloat(x) || !IsFiniteMovementFloat(z))
                return safeRef;

            int gx = 0, gz = 0;
            bool onGrid = nav != null && nav.WorldToCell(x, z, out gx, out gz);
            float gridY = onGrid ? nav.CellWorldY(gx, gz) : safeRef;
            if (!IsFiniteMovementFloat(gridY))
                gridY = safeRef;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            float sampled = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                new Vector3(x, Mathf.Max(gridY, safeRef), z),
                gridY, e != null ? e.T : null, hero, CharacterCollisionSweep.DefaultMaxStepUpMeters, gridY);
            return IsFiniteMovementFloat(sampled) ? sampled : gridY;
        }

        private Vector3 ResolveTargetFeetPos(WorldEnemy e, Vector3 pos, Transform targetTf)
        {
            if (_scene != null && targetTf != null)
            {
                if (targetTf == _scene.HeroTransform && FlatDist(pos, targetTf.position) <= 0.35f)
                    return new Vector3(pos.x, _scene.CurrentHeroGroundY, pos.z);
                if (targetTf == _scene.PartnerTransform && FlatDist(pos, targetTf.position) <= 0.35f)
                    return new Vector3(pos.x, targetTf.position.y - _scene.PartnerFootOffsetY, pos.z);
                if (targetTf == _scene.ExtraAllyTransform && FlatDist(pos, targetTf.position) <= 0.35f)
                    return new Vector3(pos.x, targetTf.position.y - _scene.ExtraAllyFootOffsetY, pos.z);
            }
            return new Vector3(pos.x, SampleEnemyGroundY(e, pos.x, pos.z), pos.z);
        }

        private float ResolveEnemySweepGroundY(WorldEnemy e, float fromX, float fromZ, float candX, float candZ)
        {
            float candY = SampleEnemyGroundY(e, candX, candZ);
            float curY = e != null ? e.GroundY : float.NaN;
            bool hasCur = IsFiniteMovementFloat(curY);
            bool hasCand = IsFiniteMovementFloat(candY);
            if (!hasCand) return hasCur ? curY : 0f;
            if (!hasCur) return candY;

            float maxStep = CharacterCollisionSweep.DefaultMaxStepUpMeters;
            var nav = Nav;
            if (nav != null
                && IsFiniteMovementFloat(fromX) && IsFiniteMovementFloat(fromZ)
                && IsFiniteMovementFloat(candX) && IsFiniteMovementFloat(candZ)
                && nav.WorldToCell(fromX, fromZ, out int fgx, out int fgz)
                && nav.WorldToCell(candX, candZ, out int cgx, out int cgz))
            {
                float fromGridY = nav.CellWorldY(fgx, fgz);
                float toGridY = nav.CellWorldY(cgx, cgz);
                if (IsFiniteMovementFloat(fromGridY) && IsFiniteMovementFloat(toGridY))
                {
                    bool curElevatedAboveGrid = curY > fromGridY + maxStep + 0.05f;
                    bool candElevatedAboveGrid = candY > toGridY + maxStep + 0.05f;

                    // Descida real ou recuperação para baixo a partir de altura elevada:
                    // acompanha candY diretamente em vez de travar em Mathf.Max(curY, candY).
                    if (candY < curY - 0.02f)
                    {
                        if (!curElevatedAboveGrid && toGridY < fromGridY - 0.02f)
                        {
                            float drop = fromGridY - toGridY;
                            if (drop <= maxStep + 0.05f)
                                return Mathf.Max(candY, curY - drop);
                        }
                        return candY;
                    }

                    // Já estava elevado acima de fromGridY + maxStep (ex.: topo de prop):
                    // nunca ratcheta mais para cima.
                    if (curElevatedAboveGrid)
                    {
                        if (candElevatedAboveGrid && candY > curY + 0.02f)
                            return Mathf.Min(toGridY, curY);
                        return Mathf.Min(candY, curY);
                    }

                    // Subida acima de um degrau real ou acima de toGridY + maxStep vindo do piso plano:
                    // mantém a varredura em curY para que o obstáculo bloqueie em vez de levantar a cápsula.
                    if (candY > curY + maxStep + 0.02f)
                        return curY;
                    if (candElevatedAboveGrid && curY <= fromGridY + 0.05f)
                        return curY;

                    return Mathf.Min(candY, curY + maxStep);
                }
            }

            if (candY < curY - 0.02f)
                return candY;
            if (candY > curY + maxStep + 0.02f)
                return curY;
            return Mathf.Min(candY, curY + maxStep);
        }

        private const float GroundSmoothRate = 18f, GroundSmoothMaxStep = 0.45f;

        private void SetEnemyGroundPos(WorldEnemy e, float nx, float nz, float dt = -1f)
        {
            if (e == null || e.T == null || !IsFiniteMovementFloat(nx) || !IsFiniteMovementFloat(nz))
                return;

            var nav = Nav;
            int gx = 0, gz = 0;
            bool onGrid = nav != null && nav.WorldToCell(nx, nz, out gx, out gz);
            float gridY = onGrid ? nav.CellWorldY(gx, gz) : float.NaN;
            bool hasGridY = onGrid && IsFiniteMovementFloat(gridY);

            float groundY = SampleEnemyGroundY(e, nx, nz);
            if (!IsFiniteMovementFloat(groundY))
            {
                if (hasGridY) groundY = gridY;
                else if (IsFiniteMovementFloat(e.GroundY)) groundY = e.GroundY;
                else if (IsFiniteMovementFloat(e.T.position.y)) groundY = e.T.position.y;
                else groundY = 0f;
            }
            e.GroundY = groundY;

            float footOffset = IsFiniteMovementFloat(e.FootOffsetY) ? e.FootOffsetY : 0f;
            float targetY = groundY + footOffset;
            float y = targetY;
            // Sem "degrau seco" andando (t410u): pequenas variações do terreno são suavizadas (~55 ms);
            // nunca acima do chão por mais que um frame de descida, e quedas/subidas grandes continuam imediatas.
            if (Application.isPlaying)
            {
                float effDt = IsFiniteMovementFloat(dt) && dt >= 0f ? dt : Time.deltaTime;
                float cur = e.T.position.y;
                if (IsFiniteMovementFloat(cur))
                {
                    bool strandedAboveGrid = hasGridY
                        && cur > gridY + footOffset + CharacterCollisionSweep.DefaultMaxStepUpMeters + 0.05f
                        && targetY < cur - 0.02f;
                    float d = targetY - cur;
                    if (strandedAboveGrid)
                    {
                        // Preso acima do gridY + maxStep (ex.: topo de prop): volta direto ao piso caminhável real.
                        y = targetY;
                    }
                    else if (Mathf.Abs(d) > 0.01f && Mathf.Abs(d) < GroundSmoothMaxStep)
                    {
                        y = cur + d * (1f - Mathf.Exp(-GroundSmoothRate * effDt));
                    }
                }
                if (y > targetY + 0.04f) y = targetY + 0.04f; // nunca flutua
            }
            e.T.position = new Vector3(nx, y, nz);
            SyncSteerAgent(e);
        }

        private void SetDirectPath(WorldEnemy e, Vector3 from, Vector3 goal)
        {
            var nav = Nav;
            e.Path.Clear();
            nav.WorldToCell(from.x, from.z, out int ax, out int ay);
            nav.WorldToCell(goal.x, goal.z, out int bx, out int by);
            e.Path.Add(new NavPoint(from.x, 0f, from.z, ax, ay));
            e.Path.Add(new NavPoint(goal.x, 0f, goal.z, bx, by));
            e.PathIdx = 1;
        }

        /// <summary>
        /// Segue até `goal` (A* consciente de largura + bloqueios transitórios, string-pulling validado fisicamente,
        /// desvio inteligente de obstáculos e recuperação em 3 estágios). Retorna true ao chegar (stopDist).
        /// Mesma semântica do FollowPath antigo: sem rota → Chase vira Return; Return sem rota "chega" a &lt; 3 m de casa.
        /// </summary>
        private bool FollowPathSmooth(WorldEnemy e, Vector3 goal, float speed, float stopDist, float dt)
        {
            var nav = Nav;
            Vector3 p = e.T.position;
            float distGoal = FlatDist(p, goal);
            if (nav == null || distGoal <= stopDist) { BrakeEnemy(e, dt); return true; }

            float bodyR = GetSafeBodyRadius(e);
            float clearance = Mathf.Clamp(bodyR * 0.90f, 0.35f, nav.TileSize * 0.85f);
            Transform targetTf = ResolveTargetTransformNear(goal);
            Vector3 pFeet = GroundAt(e);
            Vector3 goalFeet = ResolveTargetFeetPos(e, goal, targetTf);

            e.RepathTimer -= dt;
            bool noPath = e.Path.Count == 0 || e.PathIdx >= e.Path.Count;
            if (noPath || e.RepathTimer <= 0f)
            {
                bool directStale = !noPath && e.Path.Count <= 2 && !HasFullBodyLineOfSight(e, pFeet, goalFeet, targetTf);
                if (!noPath && !directStale && e.HasPathGoal
                    && EnemyCrowdSteering.CanReusePath(e.PathGoalX, e.PathGoalZ, goal.x, goal.z, RepathReuseMeters))
                {
                    // Alvo mexeu pouco: reaproveita a rota (o último ponto já segue o objetivo vivo)
                    e.RepathTimer = RepathInterval + (float)(e.Rng != null ? e.Rng.NextDouble() : 0.5) * RepathJitter;
                }
                else if (EnemyCrowdSteering.HasWorldLineOfSight(
                             nav, p.x, p.z, goal.x, goal.z, clearance, (gx, gy) => IsTransientBlockedCell(e, gx, gy))
                         && HasFullBodyLineOfSight(e, pFeet, goalFeet, targetTf))
                {
                    // Linha reta andável e fisicamente livre para o corpo todo até o objetivo: sem A*
                    SetDirectPath(e, p, goal);
                    e.HasPathGoal = true; e.PathGoalX = goal.x; e.PathGoalZ = goal.z;
                    e.RepathTimer = RepathInterval + (float)(e.Rng != null ? e.Rng.NextDouble() : 0.5) * RepathJitter;
                }
                else if (_repathBudget > 0)
                {
                    _repathBudget--;
                    e.RepathTimer = RepathInterval + (float)(e.Rng != null ? e.Rng.NextDouble() : 0.5) * RepathJitter;
                    if (!TryFindWideClearPath(e, nav, p, goal, bodyR))
                    {
                        e.Path.Clear();
                        e.PathIdx = 0;
                        e.HasPathGoal = false;
                        BrakeEnemy(e, dt);
                        // Perseguição sem rota agora (herói em cima de pedra etc.): NUNCA desiste, tenta de novo logo
                        if (e.State == EnemyState.Chase) { e.RepathTimer = 0.4f; return false; }
                        return e.State == EnemyState.Return && FlatDist(p, goal) < 3f;
                    }
                    e.PathIdx = e.Path.Count > 1 ? 1 : 0;
                    e.HasPathGoal = true; e.PathGoalX = goal.x; e.PathGoalZ = goal.z;
                }
                else
                {
                    // Orçamento de A* do frame esgotado: tenta no próximo frame (segue a rota antiga, se houver)
                    e.RepathTimer = 0.02f;
                    if (noPath) { BrakeEnemy(e, dt); return false; }
                }
            }
            if (e.PathIdx >= e.Path.Count) { BrakeEnemy(e, dt); return distGoal <= stopDist + 0.8f; }

            // String-pulling: mira no waypoint mais distante visível no grid E fisicamente livre (nunca corta por props 3D).
            if ((_moveFrame + e.ListIndex) % 3 == 0 && e.PathIdx < e.Path.Count - 1)
            {
                int candIdx = EnemyCrowdSteering.FurthestVisibleIndex(
                    nav, p.x, p.z, e.Path, e.PathIdx, PathLookahead, clearance,
                    (gx, gy) => IsTransientBlockedCell(e, gx, gy), true, goal.x, goal.z);
                if (candIdx == e.Path.Count - 1 && !HasFullBodyLineOfSight(e, pFeet, goalFeet, targetTf))
                {
                    int maxIntermediate = e.Path.Count - 2;
                    candIdx = maxIntermediate > e.PathIdx
                        ? EnemyCrowdSteering.FurthestVisibleIndex(
                            nav, p.x, p.z, e.Path, e.PathIdx,
                            Mathf.Min(PathLookahead, maxIntermediate - e.PathIdx),
                            clearance, (gx, gy) => IsTransientBlockedCell(e, gx, gy), false)
                        : e.PathIdx;
                }
                if (candIdx > e.PathIdx)
                {
                    Vector3 candFeet = candIdx == e.Path.Count - 1
                        ? goalFeet
                        : new Vector3(e.Path[candIdx].X, SampleEnemyGroundY(e, e.Path[candIdx].X, e.Path[candIdx].Z), e.Path[candIdx].Z);
                    Transform candIgnore = candIdx == e.Path.Count - 1 ? targetTf : null;
                    if (HasFullBodyLineOfSight(e, pFeet, candFeet, candIgnore))
                        e.PathIdx = candIdx;
                }
            }

            bool last;
            Vector3 to;
            float len;
            while (true)
            {
                last = e.PathIdx == e.Path.Count - 1;
                var wp = e.Path[e.PathIdx];
                Vector3 wpPos = last ? new Vector3(goal.x, 0f, goal.z) : new Vector3(wp.X, 0f, wp.Z);
                to = wpPos - new Vector3(p.x, 0f, p.z);
                len = to.magnitude;
                float wpArrive = last ? Mathf.Min(0.25f, stopDist * 0.8f) : 0.25f;
                if (len >= wpArrive) break;
                e.PathIdx++; // passou do waypoint: segue para o próximo no mesmo frame (sem frear à toa)
                if (last) { BrakeEnemy(e, dt); return false; }
            }

            float spd = speed;
            if (last) spd = EnemyCrowdSteering.ArrivalSpeed(speed, distGoal - stopDist + 0.05f, EnemyDecel * 0.8f);
            EnemySeparation(e, out float sx, out float sz);
            Vector3 desired = to / len * spd + new Vector3(sx, 0f, sz) * (speed * EnemySeparationWeight);
            desired = Vector3.ClampMagnitude(desired, speed);
            float preAvoidSpeed = desired.magnitude;
            desired = ComputeSmartObstacleAvoidanceVelocity(e, desired, goal, speed, dt);
            Vector3 moved = MoveEnemyWithVelocity(e, desired, dt, true);

            float desiredSpeed = new Vector2(desired.x, desired.z).magnitude;
            bool avoidanceBlocked = preAvoidSpeed > 0.35f && desiredSpeed <= 0.01f;
            float intendedDist = desiredSpeed * dt;
            float movedAlongDesired = desiredSpeed > 0.01f
                ? (moved.x * desired.x + moved.z * desired.z) / desiredSpeed
                : 0f;
            bool blockedByPhysics = _lastSlideWasBlocked
                || avoidanceBlocked
                || (desiredSpeed > 0.35f && intendedDist > 1e-4f && movedAlongDesired < intendedDist * 0.25f);
            float progressSpeed = avoidanceBlocked ? preAvoidSpeed : desiredSpeed;
            TryProcessStuckProgressAndRecover(e, goal, progressSpeed, blockedByPhysics, dt);
            return false;
        }

        /// <summary>Correção dura: nenhum inimigo fica dentro de outro (nem do herói/parceiro/Boss), sempre por chão andável.</summary>
        private void ResolveEnemyOverlaps(float dt)
        {
            if (dt <= 0f) return;
            RebuildSteerAgents();
            int n = _steerAgents.Count;
            if (_overlapDx.Length < n) { _overlapDx = new float[n * 2]; _overlapDz = new float[n * 2]; }
            float cap = Mathf.Max(0.05f, 4f * dt);
            EnemyCrowdSteering.ComputeOverlapCorrections(_steerAgents, _overlapDx, _overlapDz, cap);
            var nav = Nav;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
            for (int i = 0; i < _enemies.Count; i++)
            {
                float dx = _overlapDx[i], dz = _overlapDz[i];
                if (dx * dx + dz * dz < 1e-8f) continue;
                var e = _enemies[i];
                if (!IsMovableEnemy(e)) continue;
                Vector3 p = e.T.position;
                float ox, oz;
                bool gridBlocked = false;
                if (nav == null)
                {
                    ox = p.x + dx;
                    oz = p.z + dz;
                }
                else if (!EnemyCrowdSteering.TryMoveOnGrid(nav, p.x, p.z, dx, dz, out ox, out oz))
                {
                    ox = p.x;
                    oz = p.z;
                    gridBlocked = true;
                }
                // Mesmo sem _nav (ou se o grid bloqueou), valida colisao/slide com tangentes e escape contra props solidos.
                ApplyPropCollisionSlide(e, p.x, p.z, ref ox, ref oz, dt);
                float movedSq = (ox - p.x) * (ox - p.x) + (oz - p.z) * (oz - p.z);
                if (movedSq < 1e-8f) continue;
                SetEnemyGroundPos(e, ox, oz, dt);

                if (e.HasProgressInit)
                {
                    float bodyR = GetSafeBodyRadius(e);
                    float bodyH = GetSafeBodyHeight(e);
                    bool stillBlocked = CharacterCollisionSweep.IsBlockedAt(
                        new Vector3(ox, e.GroundY, oz), e.GroundY, bodyR, bodyH,
                        CharacterCollisionSweep.DefaultMaxStepUpMeters, e.T, hero, partner, extraAlly);
                    if (!stillBlocked)
                    {
                        if (_lastSlideOverlapEscaped || (!gridBlocked && !_lastSlideWasBlocked && movedSq >= 0.04f))
                        {
                            e.HasProgressInit = false;
                        }
                        else if (!gridBlocked && !_lastSlideWasBlocked
                            && e.ProgressState.LowProgressSeconds <= 0.01f
                            && e.ProgressState.TotalStuckSeconds <= 0.01f)
                        {
                            e.ProgressState.AnchorX = ox;
                            e.ProgressState.AnchorZ = oz;
                        }
                    }
                }
            }
        }
    }
}
