using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Percepção + CombatIdle + IA agressiva dos monstros comuns/Generais (fix/monster-attack-speed; Mayke t386u/t404u):
    /// - cone de visão (ângulo + distância + raycast de linha de visada olho + cintura) por tipo (MonsterPerceptionRules.ProfileFor);
    /// - visto → ATENTO: gira suave para o alvo, encara sem parar e entra em CombatIdle (guarda); perto/no raio
    ///   de engajar → parte para cima e o bando vem junto (TriggerSocialAggro);
    /// - proximidade 360° (4,5 m) engaja em &lt; 0,2 s e já pode dar o golpe de oportunidade (bote), sem fingir visão direta através de obstáculos sólidos;
    /// - NUNCA desiste (Mayke t417u): sem leash/timeout; sem visão vai à última posição conhecida e segue rastreando.
    /// O Boss caranguejo não passa por aqui.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public MonsterAwareness Awareness;
            public float AlertSeconds;
            public float UnseenSeconds;
            public float LungeCd;
            public float StrikeTraveled;
            public float StrikeMaxTravel;
            public bool IsLunge;
            public float FlankOffset;
            public int FlankSign = 1;
            public bool CombatIdleOn;
            /// <summary>Postura procedural (monstro sem rig humanoide/animador próprio).</summary>
            public MonsterProceduralCombatStance Stance;
            public bool SensesReady;
            public MonsterSenseProfile Senses;
            public float EngagedSenseTimer;
            public Vector3 LastKnownPos;
            public bool HasLastKnown, ReachedLastKnown;
            public MonsterAttackMove CurrentMove;
            public int ComboHitsLeft;
            public int StrikeCounter;
            public EnemyPriorityTargetKind AlertTargetKind;
            public bool LastProbeHadPhysicalLos;
            public Transform LastEngagedProbeTransform;
            public Vector3 LastEngagedProbeTarget;
            public bool HasEngagedProbeTarget;
        }

        private struct IdleProbeCandidate
        {
            public EnemyPriorityTargetKind Kind;
            public Vector3 Pos;
            public float Dist;
            public bool Prox;
            public bool Sees;
            public bool Los;
            public bool Perceived;
            public bool CanReach;
        }

        /// <summary>Guarda dos humanoides (machado em postura de luta: peso deslocado, arma pronta).</summary>
        private const string HumanoidCombatIdleClip = MonsterAttackRules.HumanoidGuardIdleClip; // Enemy_Guard_Idle (t669u)
        private const string HumanoidCombatIdleOldClip = "Pro_Melee_Axe_Pack_standing idle";
        private const string HumanoidCombatIdleFallback = "IdleSOLDADOPARADO";
        private const float CombatIdleMaxSpeed = 0.35f;
        private static readonly RaycastHit[] _losHits = new RaycastHit[32];
        private readonly IdleProbeCandidate[] _idleProbes = new IdleProbeCandidate[3];
        private readonly List<SmartTargetCandidate> _idleCandidates = new List<SmartTargetCandidate>(3);

        private MonsterSenseProfile SensesOf(WorldEnemy e)
        {
            if (!e.SensesReady)
            {
                e.Senses = MonsterPerceptionRules.ProfileFor(e.Rank, e.Crab != null);
                e.SensesReady = true;
            }
            return e.Senses;
        }

        private bool HeroInvisibleToSight()
        {
            var h = Hero;
            return h != null && MapStatusRules.BlocksSightAggro(h.Statuses);
        }

        /// <summary>
        /// Raycast duplo a partir do chão do monstro: olho → peito (1,2 m) e cintura → cintura (0,72 m);
        /// impede que monstros altos olhem por cima de obstáculos de 0,9–1,8 m no meio da sala.
        /// Ignora gatilhos, o próprio bicho, todos os outros monstros, pisos/rampas suaves e o grupo inteiro.
        /// </summary>
        private bool HasLineOfSight(WorldEnemy e, Vector3 target)
        {
            if (e == null || e.T == null) return false;
            Vector3 ep = e.T.position;
            float baseY = e.IsBoss ? _bossGroundY : e.GroundY;
            if (float.IsNaN(baseY) || float.IsInfinity(baseY))
                baseY = ep.y - e.FootOffsetY;

            float enemyHeight = e.Height > 0.1f ? e.Height : 2f;
            MonsterPerceptionRules.ComputeVisionProbeHeights(enemyHeight, out float waistY, out float eyeY);

            Vector3 eyeOrigin = new Vector3(ep.x, baseY + eyeY, ep.z);
            Vector3 chestTarget = new Vector3(target.x, target.y + MonsterPerceptionRules.HeroChestHeightMeters, target.z);
            if (!IsVisionRayClear(e, eyeOrigin, chestTarget))
                return false;

            Vector3 waistOrigin = new Vector3(ep.x, baseY + waistY, ep.z);
            Vector3 waistTarget = new Vector3(target.x, target.y + waistY, target.z);
            return IsVisionRayClear(e, waistOrigin, waistTarget);
        }

        private bool IsVisionRayClear(WorldEnemy e, Vector3 origin, Vector3 dest)
        {
            Vector3 to = dest - origin;
            float dist = to.magnitude;
            if (dist <= 0.12f) return true;
            float rayDist = Mathf.Max(0.05f, dist - 0.15f);
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;

            int n = Physics.RaycastNonAlloc(
                origin,
                to / dist,
                _losHits,
                rayDist,
                CharacterCollisionSweep.ObstacleLayerMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = _losHits[i];
                Collider col = hit.collider;
                if (col == null || col.isTrigger) continue;
                if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) continue;
                if (hit.normal.y > 0.72f) continue;

                Transform t = col.transform;
                if (t == null || t == e.T || t.IsChildOf(e.T)) continue;
                if (_scene != null && _scene.IsHeroOrPartner(t)) continue;
                if (extraAlly != null && (t == extraAlly || t.IsChildOf(extraAlly))) continue;
                if (IsAnyEnemyTransform(t)) continue;
                return false; // parede, rocha, prop sólido
            }
            return true;
        }

        private bool IsAnyEnemyTransform(Transform t)
        {
            if (t == null) return false;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var o = _enemies[i];
                if (o != null && o.T != null && (t == o.T || t.IsChildOf(o.T)))
                    return true;
            }
            if (_boss != null && _boss.T != null && (t == _boss.T || t.IsChildOf(_boss.T)))
                return true;

            for (int k = 0; t != null && k < 8; k++, t = t.parent)
            {
                if (KharDunCrabRules.IsEnemyVisualName(t.name)
                    || KharDunCrabRules.IsBossCrabName(t.name)
                    || t.name.StartsWith("StrategicMiniBoss_", StringComparison.OrdinalIgnoreCase)
                    || t.name.IndexOf("JackpotGoblin", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Monstro Idle: sentidos a cada 0,1 s avaliando Herói, Parceiro e Acompanhante Extra vivos;
        /// prioriza alvo alcançável e visível para não travar em Alert encarando uma parede.
        /// </summary>
        private void TickIdleAwareness(WorldEnemy e, float dt, Vector3 heroPos, bool heroDead)
        {
            if (e == null || e.T == null) return;
            var senses = SensesOf(e);
            Vector3 p = e.T.position;

            bool partyWiped = _heroDeathTimer > 0f;
            bool heroAlive = !heroDead && !partyWiped && Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0;

            var partner = PartnerUnit;
            Transform partnerTf = _scene != null ? _scene.PartnerTransform : null;
            bool partnerAlive = !partyWiped
                                && partner != null
                                && !partner.IsDowned
                                && partner.CurrentHp > 0
                                && partnerTf != null
                                && partnerTf.gameObject.activeInHierarchy
                                && !IsInSafeArea(partnerTf.position);
            Vector3 partnerPos = partnerAlive ? partnerTf.position : heroPos;

            Transform extraTf = _scene != null ? _scene.ExtraAllyTransform : null;
            var extraUnit = _scene != null ? _scene.ExtraAllyUnit : null;
            bool extraAlive = !partyWiped
                              && extraUnit != null
                              && !extraUnit.IsDowned
                              && extraUnit.CurrentHp > 0
                              && extraTf != null
                              && extraTf.gameObject.activeInHierarchy
                              && extraTf != (_scene != null ? _scene.HeroTransform : null)
                              && extraTf != partnerTf
                              && !IsInSafeArea(extraTf.position);
            Vector3 extraPos = extraAlive ? extraTf.position : heroPos;

            if (e.Awareness == MonsterAwareness.Alert)
            {
                e.AlertSeconds += dt;
                e.UnseenSeconds += dt;
                if (TryResolveAlertTargetPos(e, p, heroAlive, heroPos, partnerAlive, partnerPos, extraAlive, extraPos, out Vector3 alertPos))
                    FaceTowards(e, alertPos, dt);
                MoveEnemyWithVelocity(e, Vector3.zero, dt, false); // freia e mantém a guarda (DriveEnemyAnim)
            }
            else TickIdleWander(e, dt);

            e.SenseTimer -= dt;
            if (e.SenseTimer > 0f) return;
            e.SenseTimer = MonsterPerceptionRules.SenseIntervalSeconds;

            int probeCount = 0;
            if (heroAlive)
                _idleProbes[probeCount++] = EvaluateIdleProbe(e, senses, p, EnemyPriorityTargetKind.Hero, heroPos, HeroInvisibleToSight());
            if (partnerAlive)
                _idleProbes[probeCount++] = EvaluateIdleProbe(e, senses, p, EnemyPriorityTargetKind.Partner, partnerPos, false);
            if (extraAlive)
                _idleProbes[probeCount++] = EvaluateIdleProbe(e, senses, p, EnemyPriorityTargetKind.ExtraAlly, extraPos, false);

            if (probeCount == 0)
            {
                e.AlertTargetKind = EnemyPriorityTargetKind.None;
                SetAwareness(e, MonsterAwareness.Unaware);
                return;
            }

            bool anyPerceivedReachable = false;
            bool anyPerceived = false;
            for (int i = 0; i < probeCount; i++)
            {
                if (_idleProbes[i].Perceived)
                {
                    anyPerceived = true;
                    if (_idleProbes[i].CanReach)
                        anyPerceivedReachable = true;
                }
            }

            _idleCandidates.Clear();
            for (int i = 0; i < probeCount; i++)
            {
                IdleProbeCandidate pr = _idleProbes[i];
                bool physLos;
                bool navPath;
                float blockedSec;
                if (anyPerceivedReachable)
                {
                    bool ok = pr.Perceived && pr.CanReach;
                    physLos = ok && pr.Los;
                    navPath = ok;
                    blockedSec = ok ? 0f : 1f;
                }
                else if (anyPerceived)
                {
                    physLos = pr.Perceived && pr.Los;
                    navPath = pr.Perceived;
                    blockedSec = pr.Perceived ? 0f : 1f;
                }
                else if (e.Awareness == MonsterAwareness.Alert)
                {
                    physLos = false;
                    navPath = pr.CanReach;
                    blockedSec = pr.CanReach ? 0.2f : 1f;
                }
                else
                {
                    physLos = false;
                    navPath = false;
                    blockedSec = 1f;
                }

                _idleCandidates.Add(new SmartTargetCandidate(
                    pr.Kind,
                    alive: true,
                    hasPhysicalLos: physLos,
                    hasNavPath: navPath,
                    distance: pr.Dist,
                    blockedSeconds: blockedSec));
            }

            int pickedIdx = MonsterIntelligentAggroAndSteeringRules.SelectIdleAwarenessCandidateIndex(_idleCandidates);
            if (pickedIdx < 0 || pickedIdx >= probeCount)
            {
                e.AlertTargetKind = EnemyPriorityTargetKind.None;
                SetAwareness(e, MonsterAwareness.Unaware);
                return;
            }

            IdleProbeCandidate picked = _idleProbes[pickedIdx];
            e.AlertTargetKind = picked.Kind;
            if (picked.Sees || picked.Prox) e.UnseenSeconds = 0f;

            var next = MonsterPerceptionRules.NextAwareness(e.Awareness, senses, picked.Dist, picked.Prox, picked.Sees, e.AlertSeconds, e.UnseenSeconds);
            if (next == MonsterAwareness.Engaged)
            {
                if (picked.CanReach) EngageEnemy(e, picked.Prox, picked.Kind);
                else SetAwareness(e, MonsterAwareness.Alert); // sem rota agora: fica atento encarando (nunca esquece)
                return;
            }
            SetAwareness(e, next);
        }

        private IdleProbeCandidate EvaluateIdleProbe(
            WorldEnemy e,
            in MonsterSenseProfile senses,
            Vector3 enemyPos,
            EnemyPriorityTargetKind kind,
            Vector3 targetPos,
            bool invisible)
        {
            float d = FlatDist(enemyPos, targetPos);
            bool prox = MonsterPerceptionRules.InProximity(senses, enemyPos.x, enemyPos.z, targetPos.x, targetPos.z);
            bool inCone = MonsterPerceptionRules.InSightCone(senses, enemyPos.x, enemyPos.z, e.T.eulerAngles.y, targetPos.x, targetPos.z);
            bool los = false;
            if (prox || inCone || e.Awareness == MonsterAwareness.Alert)
                los = HasLineOfSight(e, targetPos);
            bool sees = inCone && !invisible && los;
            bool perceived = prox || sees;
            bool canReach = false;
            if (perceived || e.Awareness == MonsterAwareness.Alert)
            {
                if (Mathf.Abs(enemyPos.y - targetPos.y) <= 3.5f)
                {
                    bool rangedDirect = e.IsRangedFireWolf && d <= e.AttackRange && los;
                    canReach = rangedDirect || Nav == null || Nav.FindPathWorld(enemyPos.x, enemyPos.z, targetPos.x, targetPos.z, null);
                }
            }
            return new IdleProbeCandidate
            {
                Kind = kind,
                Pos = targetPos,
                Dist = d,
                Prox = prox,
                Sees = sees,
                Los = los,
                Perceived = perceived,
                CanReach = canReach
            };
        }

        private bool TryResolveAlertTargetPos(
            WorldEnemy e,
            Vector3 enemyPos,
            bool heroAlive,
            Vector3 heroPos,
            bool partnerAlive,
            Vector3 partnerPos,
            bool extraAlive,
            Vector3 extraPos,
            out Vector3 outPos)
        {
            if (e.AlertTargetKind == EnemyPriorityTargetKind.Hero && heroAlive) { outPos = heroPos; return true; }
            if (e.AlertTargetKind == EnemyPriorityTargetKind.Partner && partnerAlive) { outPos = partnerPos; return true; }
            if (e.AlertTargetKind == EnemyPriorityTargetKind.ExtraAlly && extraAlive) { outPos = extraPos; return true; }

            var closest = EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive, heroAlive ? FlatDist(enemyPos, heroPos) : float.MaxValue,
                partnerAlive, partnerAlive ? FlatDist(enemyPos, partnerPos) : float.MaxValue,
                extraAlive, extraAlive ? FlatDist(enemyPos, extraPos) : float.MaxValue);
            if (closest == EnemyPriorityTargetKind.Partner && partnerAlive) { outPos = partnerPos; return true; }
            if (closest == EnemyPriorityTargetKind.ExtraAlly && extraAlive) { outPos = extraPos; return true; }
            if (closest == EnemyPriorityTargetKind.Hero && heroAlive) { outPos = heroPos; return true; }
            outPos = heroPos;
            return false;
        }

        private void SetAwareness(WorldEnemy e, MonsterAwareness a)
        {
            if (e.Awareness == a) return;
            if (a == MonsterAwareness.Alert)
            {
                e.AlertSeconds = 0f; e.UnseenSeconds = 0f;
                e.Wandering = false; e.Looking = false;
                e.ShowBarTimer = Mathf.Max(e.ShowBarTimer, 2f);
                FloatingDamageNumberSystem.Spawn(e.T.position + Vector3.up * (e.Height + 0.3f), 0, DamagePopupKind.Status, false, false, "?");
            }
            else if (a == MonsterAwareness.Unaware)
            {
                e.AlertTargetKind = EnemyPriorityTargetKind.None;
            }
            e.Awareness = a;
            UpdateCombatStanceFlag(e);
        }

        /// <summary>Parte para cima: "!", bando vem junto (WasEngaged → TriggerSocialAggro) e, se colado, golpe na hora.</summary>
        private void EngageEnemy(WorldEnemy e, bool opportunity, EnemyPriorityTargetKind targetKind = EnemyPriorityTargetKind.Hero)
        {
            string unitId = targetKind == EnemyPriorityTargetKind.ExtraAlly
                ? ExtraAllyThreatId
                : (targetKind == EnemyPriorityTargetKind.Partner ? PartnerUnitId : HeroUnitId);
            e.Enmity.AddEnmity(unitId, 300f, 500f);
            e.State = EnemyState.Chase;
            e.RepathTimer = 0f;
            e.ShowBarTimer = 3f;
            e.Awareness = MonsterAwareness.Engaged;
            e.UnseenSeconds = 0f;
            e.EngagedSenseTimer = 0f;
            e.TargetBlockedSeconds = 0f;
            e.LastProbeHadPhysicalLos = false;
            e.HasEngagedProbeTarget = false;
            e.AlertTargetKind = targetKind;
            e.Wandering = false; e.Looking = false;
            if (opportunity) e.AttackCd = 0f; // passou colado: golpe de oportunidade sem esperar
            UpdateCombatStanceFlag(e);
            FloatingDamageNumberSystem.Spawn(e.T.position + Vector3.up * (e.Height + 0.3f), 0, DamagePopupKind.Status, false, false, "!");
        }

        private Transform ResolveTargetTransformNear(Vector3 tp)
        {
            if (_scene == null) return null;
            Transform best = null;
            float bestSq = 0.36f;
            Transform hero = _scene.HeroTransform;
            if (hero != null)
            {
                Vector3 hp = hero.position;
                float sq = (hp.x - tp.x) * (hp.x - tp.x) + (hp.z - tp.z) * (hp.z - tp.z);
                if (sq < bestSq) { bestSq = sq; best = hero; }
            }
            Transform partner = _scene.PartnerTransform;
            if (partner != null && partner.gameObject.activeInHierarchy)
            {
                Vector3 pp = partner.position;
                float sq = (pp.x - tp.x) * (pp.x - tp.x) + (pp.z - tp.z) * (pp.z - tp.z);
                if (sq < bestSq) { bestSq = sq; best = partner; }
            }
            Transform extra = _scene.ExtraAllyTransform;
            if (extra != null && extra.gameObject.activeInHierarchy)
            {
                Vector3 ep = extra.position;
                float sq = (ep.x - tp.x) * (ep.x - tp.x) + (ep.z - tp.z) * (ep.z - tp.z);
                if (sq < bestSq) { bestSq = sq; best = extra; }
            }
            return best;
        }

        /// <summary>
        /// Engajado: atualiza a visão física real (a cada 0,2 s), a última posição conhecida e TargetBlockedSeconds.
        /// Separa detecção de proximidade da visibilidade física direta (nunca finge passagem livre através de prop sólido).
        /// NUNCA tira o aggro (Mayke t417u).
        /// </summary>
        private bool TickEngagedSight(WorldEnemy e, Vector3 tp, float dt)
        {
            if (e == null || e.T == null) return false;

            Transform targetTf = ResolveTargetTransformNear(tp);
            if (targetTf != e.LastEngagedProbeTransform)
            {
                e.LastEngagedProbeTransform = targetTf;
                e.EngagedSenseTimer = 0f;
                e.TargetBlockedSeconds = 0f;
            }
            else if (e.HasEngagedProbeTarget && FlatDist(e.LastEngagedProbeTarget, tp) > 1.25f)
            {
                e.EngagedSenseTimer = 0f;
            }
            e.LastEngagedProbeTarget = tp;
            e.HasEngagedProbeTarget = true;

            var senses = SensesOf(e);
            e.UnseenSeconds += dt;
            e.EngagedSenseTimer -= dt;
            if (e.EngagedSenseTimer <= 0f)
            {
                e.EngagedSenseTimer = 0.2f;
                Vector3 p = e.T.position;
                Vector3 feet = GroundAt(e);
                bool prox = MonsterPerceptionRules.InProximity(senses, p.x, p.z, tp.x, tp.z);
                bool isHeroTarget;
                if (targetTf != null && _scene != null)
                    isHeroTarget = targetTf == _scene.HeroTransform;
                else if (e.AttackTargetKind == EnemyPriorityTargetKind.Partner || e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly || e.AttackOnPartner)
                    isHeroTarget = false;
                else
                    isHeroTarget = true;
                bool invisible = isHeroTarget && HeroInvisibleToSight();
                bool inRange = FlatDist(p, tp) <= senses.SightRange * 1.5f;
                bool physicalLos = HasLineOfSight(e, tp) && HasFullBodyLineOfSight(e, feet, tp, targetTf);
                e.LastProbeHadPhysicalLos = physicalLos;

                bool coneSees = inRange && !invisible && physicalLos;
                bool seen = MonsterPerceptionRules.ResolveDirectChaseVisibility(prox, coneSees, physicalLos);
                if (seen)
                {
                    e.UnseenSeconds = 0f;
                    e.LastKnownPos = tp;
                    e.HasLastKnown = true;
                    e.ReachedLastKnown = false;
                }
                else
                {
                    e.UnseenSeconds = Mathf.Max(e.UnseenSeconds, 0.26f);
                }
            }

            if (!e.LastProbeHadPhysicalLos)
                e.TargetBlockedSeconds += dt;
            else
                e.TargetBlockedSeconds = 0f;

            return e.UnseenSeconds < 0.25f;
        }

        /// <summary>Sem visão física direta: vai até a última posição conhecida; chegando lá (ou se bloqueado), rastreia o alvo pelo grid (A*).</summary>
        private Vector3 HuntGoal(WorldEnemy e, Vector3 tp, bool seen)
        {
            if (seen || !e.HasLastKnown) return tp;
            float reachDist = Mathf.Max(MonsterPerceptionRules.LastKnownReachedMeters, GetSafeBodyRadius(e) + 0.35f);
            if (!e.ReachedLastKnown && (FlatDist(e.T.position, e.LastKnownPos) <= reachDist || e.TargetBlockedSeconds >= 0.6f))
                e.ReachedLastKnown = true;
            return e.ReachedLastKnown ? tp : e.LastKnownPos;
        }

        private Vector3 _teleportProbePos;
        private bool _teleportProbeInit;

        /// <summary>Herói pulou muito num quadro (checkpoint/teleporte): os bichos param (única saída além da morte).</summary>
        private bool DetectHeroTeleport(Vector3 heroPos)
        {
            bool tele = _teleportProbeInit && MonsterPerceptionRules.IsTeleportJump(FlatDist(_teleportProbePos, heroPos));
            _teleportProbePos = heroPos; _teleportProbeInit = true;
            return tele;
        }

        private void FaceTowards(WorldEnemy e, Vector3 target, float dt)
        {
            Vector3 p = e.T.position;
            float cur = e.T.eulerAngles.y;
            float want = MonsterPerceptionRules.YawTo(p.x, p.z, target.x, target.z);
            e.T.rotation = Quaternion.Euler(0f, MonsterPerceptionRules.TurnTowardsYaw(cur, want, dt), 0f);
        }

        private static void UpdateCombatStanceFlag(WorldEnemy e)
        {
            bool alert = e.Awareness != MonsterAwareness.Unaware &&
                         (e.State == EnemyState.Idle || e.State == EnemyState.Chase || e.State == EnemyState.Attack);
            if (e.Crab != null) e.Crab.CombatAlert = alert;
            if (e.Wolf != null) e.Wolf.CombatAlert = alert;
            if (e.CustomAnim != null) e.CustomAnim.CombatAlert = alert;
            if (e.Stance != null) e.Stance.Alert = alert;
            if (!alert) e.CombatIdleOn = false;
        }

        /// <summary>Animação parada de quem está atento/engajado: guarda em loop (humanoide) — sem locomoção, pé não desliza.</summary>
        private static bool TryDriveCombatIdle(WorldEnemy e, Vector3 vel)
        {
            if (e.Anim == null || e.Awareness == MonsterAwareness.Unaware) { e.CombatIdleOn = false; return false; }
            if (e.State != EnemyState.Idle && e.State != EnemyState.Attack && e.State != EnemyState.Chase) { e.CombatIdleOn = false; return false; }
            float spd = new Vector2(vel.x, vel.z).magnitude;
            if (spd > CombatIdleMaxSpeed) { e.CombatIdleOn = false; return false; }
            if (e.Anim.IsTimedActionActive) { e.CombatIdleOn = false; return true; } // golpe/hit tocando: não mexe
            if (!e.CombatIdleOn)
                e.CombatIdleOn = e.Anim.PlayCombatIdleClip(HumanoidCombatIdleClip, 0.25f) || e.Anim.PlayCombatIdleClip(HumanoidCombatIdleOldClip) || e.Anim.PlayCombatIdleClip(HumanoidCombatIdleFallback);
            return e.CombatIdleOn;
        }

        private void ResetAwareness(WorldEnemy e)
        {
            e.Awareness = MonsterAwareness.Unaware;
            e.AlertSeconds = e.UnseenSeconds = 0f;
            e.EngagedSenseTimer = 0f;
            e.LungeCd = 0f; e.IsLunge = false; e.StrikeTraveled = 0f; e.StrikeMaxTravel = 0f;
            e.FlankOffset = 0f;
            e.ComboHitsLeft = 0;
            e.HasLastKnown = false; e.ReachedLastKnown = false;
            e.CombatIdleOn = false;
            e.LastAttackerKind = EnemyPriorityTargetKind.None;
            e.LastAttackerTimer = 0f;
            e.AlertTargetKind = EnemyPriorityTargetKind.None;
            e.LastProbeHadPhysicalLos = false;
            e.LastEngagedProbeTransform = null;
            e.HasEngagedProbeTarget = false;
            e.Enmity.ResetEnmity(ExtraAllyThreatId);
            ResetSmartAvoidance(e);
            if (e.Crab != null) e.Crab.CombatAlert = false;
            if (e.Wolf != null) e.Wolf.CombatAlert = false;
            if (e.CustomAnim != null) e.CustomAnim.CombatAlert = false;
            if (e.Stance != null) e.Stance.Alert = false;
        }
    }
}
