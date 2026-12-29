using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Percepção + CombatIdle + IA agressiva dos monstros comuns/Generais (fix/monster-attack-speed; Mayke t386u/t404u):
    /// - cone de visão (ângulo + distância + raycast de linha de visada) por tipo (MonsterPerceptionRules.ProfileFor);
    /// - visto → ATENTO: gira suave para o herói, encara sem parar e entra em CombatIdle (guarda); perto/no raio
    ///   de engajar → parte para cima e o bando vem junto (TriggerSocialAggro);
    /// - proximidade 360° (4,5 m) engaja em &lt; 0,2 s e já pode dar o golpe de oportunidade (bote);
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
        }

        /// <summary>Guarda dos humanoides (machado em postura de luta: peso deslocado, arma pronta).</summary>
        private const string HumanoidCombatIdleClip = MonsterAttackRules.HumanoidGuardIdleClip; // Enemy_Guard_Idle (t669u)
        private const string HumanoidCombatIdleOldClip = "Pro_Melee_Axe_Pack_standing idle";
        private const string HumanoidCombatIdleFallback = "IdleSOLDADOPARADO";
        private const float CombatIdleMaxSpeed = 0.35f;
        private static readonly RaycastHit[] _losHits = new RaycastHit[16];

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

        /// <summary>Raycast olho → peito do alvo; ignora gatilhos, o próprio bicho, outros monstros e o grupo.</summary>
        private bool HasLineOfSight(WorldEnemy e, Vector3 target)
        {
            if (e.T == null) return false;
            Vector3 eye = e.T.position + Vector3.up * Mathf.Max(0.5f, e.Height * MonsterPerceptionRules.EyeHeightFraction);
            Vector3 to = new Vector3(target.x, target.y + MonsterPerceptionRules.HeroChestHeightMeters, target.z) - eye;
            float dist = to.magnitude;
            if (dist < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(eye, to / dist, _losHits, dist - 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = _losHits[i].collider != null ? _losHits[i].collider.transform : null;
                if (t == null || t == e.T || t.IsChildOf(e.T)) continue;
                if (_scene.IsHeroOrPartner(t)) continue;
                if (IsAnyEnemyTransform(t)) continue;
                return false; // parede, rocha, terreno
            }
            return true;
        }

        private static bool IsAnyEnemyTransform(Transform t)
        {
            for (int k = 0; t != null && k < 8; k++, t = t.parent)
                if (KharDunCrabRules.IsEnemyVisualName(t.name) || KharDunCrabRules.IsBossCrabName(t.name)) return true;
            return false;
        }

        /// <summary>Monstro Idle: sentidos a cada 0,1 s avaliando Herói E Aliado (quem estiver mais próximo!); engaja e avança em quem colar perto.</summary>
        private void TickIdleAwareness(WorldEnemy e, float dt, Vector3 heroPos, bool heroDead)
        {
            var senses = SensesOf(e);
            Vector3 p = e.T.position;

            var partner = PartnerUnit;
            bool partnerAlive = partner != null && !partner.IsDowned && partner.CurrentHp > 0 && _scene.PartnerTransform != null;
            bool heroAlive = !heroDead && Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0;
            Vector3 partnerPos = partnerAlive ? _scene.PartnerTransform.position : heroPos;
            float heroDist = heroAlive ? FlatDist(p, heroPos) : float.MaxValue;
            float partnerDist = partnerAlive ? FlatDist(p, partnerPos) : float.MaxValue;

            // 2ª Prioridade universal: escolhe quem chegou mais próximo (seja Herói ou Aliado!)
            var closestKind = EnemyAggroPriorityRules.SelectClosestLivingTarget(heroAlive, heroDist, partnerAlive, partnerDist);
            Vector3 probePos = closestKind == EnemyPriorityTargetKind.Partner ? partnerPos : heroPos;

            if (e.Awareness == MonsterAwareness.Alert)
            {
                e.AlertSeconds += dt;
                e.UnseenSeconds += dt;
                FaceTowards(e, probePos, dt);
                MoveEnemyWithVelocity(e, Vector3.zero, dt, false); // freia e mantém a guarda (DriveEnemyAnim)
            }
            else TickIdleWander(e, dt);

            e.SenseTimer -= dt;
            if (e.SenseTimer > 0f) return;
            e.SenseTimer = MonsterPerceptionRules.SenseIntervalSeconds;
            if (closestKind == EnemyPriorityTargetKind.None) { SetAwareness(e, MonsterAwareness.Unaware); return; }

            float d = FlatDist(p, probePos);
            bool prox = MonsterPerceptionRules.InProximity(senses, p.x, p.z, probePos.x, probePos.z);
            bool inCone = MonsterPerceptionRules.InSightCone(senses, p.x, p.z, e.T.eulerAngles.y, probePos.x, probePos.z);
            bool invisible = closestKind == EnemyPriorityTargetKind.Hero && HeroInvisibleToSight();
            bool sees = inCone && !invisible && HasLineOfSight(e, probePos);
            if (sees || prox) e.UnseenSeconds = 0f;
            var next = MonsterPerceptionRules.NextAwareness(e.Awareness, senses, d, prox, sees, e.AlertSeconds, e.UnseenSeconds);
            if (next == MonsterAwareness.Engaged)
            {
                // Só persegue no mesmo piso/altura e com rota andável (ou se for lobo ranged com linha de visada direta!)
                bool canReach = Mathf.Abs(p.y - probePos.y) <= 3.5f
                             && ((e.IsRangedFireWolf && d <= e.AttackRange && HasLineOfSight(e, probePos))
                                 || Nav == null
                                 || Nav.FindPathWorld(p.x, p.z, probePos.x, probePos.z, null));
                if (canReach) EngageEnemy(e, prox, closestKind);
                else SetAwareness(e, MonsterAwareness.Alert); // sem rota agora: fica atento encarando (nunca esquece)
                return;
            }
            SetAwareness(e, next);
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
            e.Awareness = a;
            UpdateCombatStanceFlag(e);
        }

        /// <summary>Parte para cima: "!", bando vem junto (WasEngaged → TriggerSocialAggro) e, se colado, golpe na hora.</summary>
        private void EngageEnemy(WorldEnemy e, bool opportunity, EnemyPriorityTargetKind targetKind = EnemyPriorityTargetKind.Hero)
        {
            string unitId = targetKind == EnemyPriorityTargetKind.Partner ? PartnerUnitId : HeroUnitId;
            e.Enmity.AddEnmity(unitId, 300f, 500f);
            e.State = EnemyState.Chase;
            e.RepathTimer = 0f;
            e.ShowBarTimer = 3f;
            e.Awareness = MonsterAwareness.Engaged;
            e.UnseenSeconds = 0f;
            e.Wandering = false; e.Looking = false;
            if (opportunity) e.AttackCd = 0f; // passou colado: golpe de oportunidade sem esperar
            UpdateCombatStanceFlag(e);
            FloatingDamageNumberSystem.Spawn(e.T.position + Vector3.up * (e.Height + 0.3f), 0, DamagePopupKind.Status, false, false, "!");
        }

        /// <summary>Engajado: atualiza a visão (a cada 0,2 s) e a última posição conhecida. Retorna se vê/sente o alvo.
        /// NUNCA tira o aggro (Mayke t417u).</summary>
        private bool TickEngagedSight(WorldEnemy e, Vector3 tp, float dt)
        {
            var senses = SensesOf(e);
            e.UnseenSeconds += dt;
            e.EngagedSenseTimer -= dt;
            if (e.EngagedSenseTimer <= 0f)
            {
                e.EngagedSenseTimer = 0.2f;
                Vector3 p = e.T.position;
                // Engajado olha para o alvo: basta distância de visão + linha de visada (ou proximidade)
                bool prox = MonsterPerceptionRules.InProximity(senses, p.x, p.z, tp.x, tp.z);
                bool seen = prox || (FlatDist(p, tp) <= senses.SightRange * 1.5f && !HeroInvisibleToSight() && HasLineOfSight(e, tp));
                if (seen) { e.UnseenSeconds = 0f; e.LastKnownPos = tp; e.HasLastKnown = true; e.ReachedLastKnown = false; }
            }
            return e.UnseenSeconds < 0.25f;
        }

        /// <summary>Sem visão: vai até a última posição conhecida; chegando lá, rastreia o herói pelo grid (A*).</summary>
        private Vector3 HuntGoal(WorldEnemy e, Vector3 tp, bool seen)
        {
            if (seen || !e.HasLastKnown) return tp;
            if (!e.ReachedLastKnown && FlatDist(e.T.position, e.LastKnownPos) <= MonsterPerceptionRules.LastKnownReachedMeters) e.ReachedLastKnown = true;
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
            e.LungeCd = 0f; e.IsLunge = false; e.StrikeTraveled = 0f; e.StrikeMaxTravel = 0f;
            e.FlankOffset = 0f;
            e.ComboHitsLeft = 0;
            e.HasLastKnown = false; e.ReachedLastKnown = false;
            e.CombatIdleOn = false;
            e.LastAttackerKind = EnemyPriorityTargetKind.None;
            e.LastAttackerTimer = 0f;
            if (e.Crab != null) e.Crab.CombatAlert = false;
            if (e.Wolf != null) e.Wolf.CombatAlert = false;
            if (e.CustomAnim != null) e.CustomAnim.CombatAlert = false;
            if (e.Stance != null) e.Stance.Alert = false;
        }
    }
}
