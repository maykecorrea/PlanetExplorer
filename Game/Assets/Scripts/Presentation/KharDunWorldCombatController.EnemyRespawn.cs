using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Renascimento dos monstros comuns/Generais no mapa de Khar-Dûn (estilo MMORPG de mundo aberto), em arquivo
    /// separado para não conflitar com o combate/movimento do herói. Regras puras em Core: EnemyRespawnRules.
    /// - Tempo fixo desde a morte: comum 60 s, General 300 s (sem sorteio). O Boss NÃO renasce (cérebro próprio).
    /// - Renasce na casa (célula andável; senão a mais próxima), HP cheio, estado limpo (Idle, sem rota/alvo/timers/aggro),
    ///   animação viva, olhando para onde nasceu no mapa. Aparece direto (sem fade/escala: o material é opaco e a
    ///   escala moveria o pé do chão — ficaria feio).
    /// - Adiar enquanto o grupo está perto/à vista existe mas fica DESLIGADO por padrão (EnemyRespawnRules.PostponeNearHeroDefault).
    /// - XP/drops/bestiário: a morte segue o mesmo OnEnemyKilled de sempre. O progresso "1ª derrota" (encontro limpo /
    ///   General derrotado) é gravado só na 1ª vez e NÃO impede o nascimento no carregamento do mapa.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public readonly EnemyRespawnClock Respawn = new EnemyRespawnClock();
            public bool StrategicTrackerArmed;
            public float HomeYaw;
            public bool HomeYawSet;
            public GameObject SocketLight; // luz do socket (desligada na morte, religada ao renascer)
        }

        /// <summary>Adia o renascimento se o herói/parceiro estiver perto/à vista. Desligado por padrão.</summary>
        private bool _respawnPostponeNearHero = EnemyRespawnRules.PostponeNearHeroDefault;
        /// <summary>Liga/desliga em tempo de execução (testes de QA / ajuste).</summary>
        public bool RespawnPostponeNearHero { get => _respawnPostponeNearHero; set => _respawnPostponeNearHero = value; }

        /// <summary>Chamado na morte de um inimigo comum/General: arma o relógio e guarda a luz do socket.</summary>
        private void BeginEnemyRespawn(WorldEnemy e)
        {
            if (e == null || e.IsBoss || e.IsPuzzleWave || e.IsGenesisNode || e.IsJackpotGoblin) return; // onda dos pilares, nódulo e Jackpot não renascem
            float secs = e.IsStrategicMiniBoss
                ? StrategicMiniBossRules.RespawnDelaySeconds
                : EnemyRespawnRules.RespawnSeconds(e.Rank);
            if (secs <= 0f) return;
            if (!e.HomeYawSet && e.T != null) { e.HomeYaw = e.T.eulerAngles.y; e.HomeYawSet = true; }
            if (e.SocketLight == null && !string.IsNullOrEmpty(e.SocketName)) e.SocketLight = GameObject.Find($"Light_{e.SocketName}");
            e.Respawn.Begin(secs);
        }

        /// <summary>
        /// Avança o relógio (também enquanto "Dying"). Retorna true se o inimigo está Dead ou acabou de renascer
        /// (o TickEnemies pula o resto do frame para ele); false = fluxo normal.
        /// </summary>
        private bool TickEnemyRespawn(WorldEnemy e, float dt)
        {
            if (e.IsStrategicMiniBoss && e.State == EnemyState.Dead && e.StrategicTrackerArmed)
            {
                float rem = StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(e.SpeciesId, Time.realtimeSinceStartup);
                if (rem > 0f)
                {
                    e.Respawn.Begin(rem);
                    return true;
                }
                if (!IsRespawnBlockedNearHero(e))
                {
                    RespawnEnemy(e);
                    return true;
                }
                return true;
            }
            if (e.Respawn.Active && e.Respawn.Advance(dt) && e.State == EnemyState.Dead)
            {
                if (e.Respawn.Resolve(IsRespawnBlockedNearHero(e)))
                {
                    RespawnEnemy(e);
                    return true;
                }
            }
            return e.State == EnemyState.Dead;
        }

        private bool IsRespawnBlockedNearHero(WorldEnemy e)
        {
            if (!_respawnPostponeNearHero) return false;
            var ht = _scene.HeroTransform;
            var pt = _scene.PartnerTransform;
            var pu = PartnerUnit;
            bool partnerValid = pt != null && pu != null && !pu.IsDowned;
            Vector3 h = ht != null ? ht.position : Vector3.zero;
            Vector3 p = partnerValid ? pt.position : Vector3.zero;
            bool onScreen = false;
            Camera cam = ActiveCamera;
            if (cam != null)
            {
                Vector3 v = cam.WorldToViewportPoint(e.Home + Vector3.up * 1f);
                onScreen = v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
            }
            if (EnemyRespawnRules.ShouldPostpone(true, e.Home.x, e.Home.z, ht != null, h.x, h.z, partnerValid, p.x, p.z, onScreen))
                return true;
            var ea = _scene.ExtraAllyTransform;
            var eu = _scene.ExtraAllyUnit;
            if (ea != null && ea.gameObject.activeInHierarchy && eu != null && !eu.IsDowned && eu.CurrentHp > 0)
            {
                float dx = ea.position.x - e.Home.x;
                float dz = ea.position.z - e.Home.z;
                float distSq = dx * dx + dz * dz;
                float r = onScreen ? EnemyRespawnRules.PostponeViewRadiusMeters : EnemyRespawnRules.PostponeRadiusMeters;
                if (distSq < r * r) return true;
            }
            return false;
        }

        private bool SpawnSpotOccupied(WorldEnemy self, float x, float z)
        {
            GetEnemyBodyCapsule(self, out float selfR, out _);
            float clearance = EnemyRespawnRules.ClearanceForRadius(selfR);
            float r2 = clearance * clearance;
            var hp = HeroPos;
            if ((hp.x - x) * (hp.x - x) + (hp.z - z) * (hp.z - z) < r2) return true;
            var pt = _scene.PartnerTransform;
            if (pt != null && (pt.position.x - x) * (pt.position.x - x) + (pt.position.z - z) * (pt.position.z - z) < r2) return true;
            var ea = _scene.ExtraAllyTransform;
            if (ea != null && ea.gameObject.activeInHierarchy && (ea.position.x - x) * (ea.position.x - x) + (ea.position.z - z) * (ea.position.z - z) < r2) return true;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var o = _enemies[i];
                if (o == null || o == self || o.T == null || !o.T.gameObject.activeInHierarchy) continue;
                if (o.State == EnemyState.Dead) continue;
                Vector3 p = o.T.position;
                GetEnemyBodyCapsule(o, out float otherR, out _);
                float pairClear = Mathf.Max(clearance, selfR + otherR + 0.25f);
                if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < pairClear * pairClear) return true;
            }
            if (_boss != null && _boss.T != null && _boss.T.gameObject.activeInHierarchy && !_scene.IsColossoAlreadyDefeated)
            {
                Vector3 b = _boss.T.position;
                float br = clearance + 2.2f;
                if ((b.x - x) * (b.x - x) + (b.z - z) * (b.z - z) < br * br) return true;
            }
            return false;
        }

        /// <summary>Se a casa está ocupada (herói, parceiro, outro monstro ou Boss), procura em anéis ao redor uma
        /// posição livre e ANDÁVEL a partir da casa (sem cruzar célula 0/penhasco). Sem achar, fica na casa
        /// (SnapSpawnToGround garante busca ampla e desvio de colisores). Sem alocação: sem lista, 4 anéis × 8 ângulos.</summary>
        private bool IsSpawnBlockedBySolid(WorldEnemy e, float x, float z)
        {
            if (e == null) return false;
            var nav = Nav;
            GetEnemyBodyCapsule(e, out float bodyR, out float bodyH);
            float gridY = nav != null && nav.WorldToCell(x, z, out int rx, out int ry) ? nav.CellWorldY(rx, ry) : e.GroundY;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
            float gy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(x, gridY, z), gridY, e.T, hero, 0.6f);
            return CharacterCollisionSweep.IsBlockedAt(
                new Vector3(x, gy, z), gy, bodyR, bodyH,
                CharacterCollisionSweep.DefaultMaxStepUpMeters, e.T, hero, partner, extraAlly);
        }

        private void FindFreeSpawnSpot(WorldEnemy e, PlanetDiscover.Core.Navigation.WalkGridNavGraph nav, ref float x, ref float z)
        {
            if (!SpawnSpotOccupied(e, x, z) && !IsSpawnBlockedBySolid(e, x, z)) return;
            GetEnemyBodyCapsule(e, out float selfR, out _);
            float baseRad = Mathf.Max(0.9f, selfR * 0.65f);
            float hx = x, hz = z;
            for (int ring = 1; ring <= 4; ring++)
            {
                float rad = baseRad + ring * 0.85f;
                for (int k = 0; k < 8; k++)
                {
                    float a = (k + ring * 0.5f) * (Mathf.PI * 2f / 8f);
                    float cx = hx + Mathf.Cos(a) * rad, cz = hz + Mathf.Sin(a) * rad;
                    if (nav != null && !nav.CanMoveWorld(hx, hz, cx, cz)) continue;
                    if (SpawnSpotOccupied(e, cx, cz)) continue;
                    if (IsSpawnBlockedBySolid(e, cx, cz)) continue;
                    x = cx; z = cz;
                    return;
                }
            }
        }

        /// <summary>Volta ao mundo na casa, HP cheio e com o estado totalmente limpo.</summary>
        private void RespawnEnemy(WorldEnemy e, bool preserveActiveStrategicTimer = false)
        {
            if (e == null || e.T == null || e.IsBoss || e.IsJackpotGoblin || e.IsGenesisNode) return;
            if (preserveActiveStrategicTimer && e.IsStrategicMiniBoss)
            {
                float remRespawn = StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(e.SpeciesId, Time.realtimeSinceStartup);
                float keepSec = remRespawn > 0f ? remRespawn : (e.Respawn.Active ? e.Respawn.Remaining : 0f);
                if (keepSec > 0f)
                {
                    AbortStrategicMiniBossCast(e, clearDefend: true);
                    ClearEnemyMapStatus(e);
                    e.Hp = 0;
                    e.State = EnemyState.Dead;
                    e.DyingTimer = 0f;
                    e.ShowBarTimer = 0f;
                    e.Respawn.Begin(keepSec);
                    e.StrategicTrackerArmed = remRespawn > 0f;
                    e.T.gameObject.SetActive(false);
                    if (_target == e) { _target = null; _queuedSlot = -1; _bufferedAttack = false; }
                    if (_partnerTarget == e) _partnerTarget = null;
                    return;
                }
            }

            var nav = Nav;
            float x = e.Home.x, z = e.Home.z;
            if (!EnemyRespawnRules.TryResolveSpawnPoint(nav, e.Home.x, e.Home.z, out x, out z)) { x = e.Home.x; z = e.Home.z; }
            FindFreeSpawnSpot(e, nav, ref x, ref z);

            e.T.gameObject.SetActive(true);
            if (e.HomeYawSet) e.T.rotation = Quaternion.Euler(0f, e.HomeYaw, 0f);
            GetEnemyBodyCapsule(e, out float bodyR, out float bodyH);
            float gridY = nav != null && nav.WorldToCell(x, z, out int rx, out int ry) ? nav.CellWorldY(rx, ry) : e.GroundY;
            float sampleGy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(x, gridY, z), gridY, e.T, _scene != null ? _scene.HeroTransform : null, 0.6f);
            e.T.position = new Vector3(x, sampleGy + e.FootOffsetY, z);
            SnapSpawnToGround(e, e.T, bodyR, bodyH, updateHome: false);
            x = e.T.position.x;
            z = e.T.position.z;
            SetEnemyGroundPos(e, x, z);

            e.Respawn.Cancel();
            e.StrategicTrackerArmed = false;
            ClearEnemyMapStatus(e);   // antes de tudo: devolve a velocidade-base se morreu com Slow/Stop
            AbortStrategicMiniBossCast(e, clearDefend: true);
            CancelCustomMonsterSkill(e);
            e.Hp = e.MaxHp;
            e.State = EnemyState.Idle;
            e.AttackCd = MonsterAttackRules.FirstAttackDelaySeconds;
            e.AttackImpactTimer = -1f;
            ResetAwareness(e);
            e.AttackOnPartner = false;
            e.AttackTargetKind = EnemyPriorityTargetKind.None;
            e.LastTargetTransform = null;
            e.Knockback = Vector3.zero;
            e.WolfRetreat = RetreatStyle.None;
            e.WolfRetreatTimer = 0f;
            e.DyingTimer = 0f;
            e.ShowBarTimer = 0f;
            e.Path.Clear();
            e.PathIdx = 0;
            e.HasPathGoal = false;
            e.HasSlot = false; e.SlotIdx = -1; e.SlotCount = 0;
            e.WasEngaged = false;
            e.Velocity = Vector3.zero;
            e.LastMoveFrame = -10;
            e.Wandering = false; e.Looking = false;
            e.RepathTimer = 0.25f + (float)(e.Rng != null ? e.Rng.NextDouble() : 0.5) * RepathInterval;
            e.SenseTimer = 0.5f;
            e.IdleTimer = 1.5f + (float)(e.Rng != null ? e.Rng.NextDouble() : 0.5) * 3.5f;
            e.Enmity.ResetEnmity(HeroUnitId);
            e.Enmity.ResetEnmity(PartnerUnitId);
            e.Enmity.ResetEnmity(ExtraAllyThreatId);
            if (_target == e) { _target = null; _queuedSlot = -1; _bufferedAttack = false; }
            if (_partnerTarget == e) _partnerTarget = null;
            e.Anim?.ResetAlive(true); // aparece já de pé (sem "levantar" do corpo deitado)
            e.Crab?.ResetAlive();
            e.Wolf?.ResetAlive();
            e.CustomAnim?.ResetAlive();
            e.LastAttackerKind = EnemyPriorityTargetKind.None;
            e.LastAttackerTimer = 0f;
            e.WolfSpecialSkillCd = 3.2f;
            e.WolfPendingBarrage = false;
            e.CustomSkillCd = e.CustomProfile?.PrimarySkill != null ? e.CustomProfile.PrimarySkill.CooldownSeconds * 0.5f : 4.0f;
            e.CustomSkill2Cd = e.CustomProfile?.SecondarySkill != null ? e.CustomProfile.SecondarySkill.CooldownSeconds * 0.65f : 10.0f;
            if (e.SocketLight != null) e.SocketLight.SetActive(true);
            if (e.IsStrategicMiniBoss)
            {
                OnStrategicMiniBossRespawned(e, silent: preserveActiveStrategicTimer || _suppressEmergence);
            }
            else if (!_suppressEmergence && Application.isPlaying)
            {
                // Nascimento das trevas: sigilo roxo de 7 pontas + sai da terra conforme o corpo (invulnerável e sem IA até sair)
                BeginEmergence(e, false, earthOnly: true); // sai da terra (t410u)
            }
        }
    }
}
