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
            if (e == null || e.IsBoss) return;
            float secs = EnemyRespawnRules.RespawnSeconds(e.Rank);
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
            return EnemyRespawnRules.ShouldPostpone(true, e.Home.x, e.Home.z, ht != null, h.x, h.z, partnerValid, p.x, p.z, onScreen);
        }

        /// <summary>Volta ao mundo na casa, HP cheio e com o estado totalmente limpo.</summary>
        private void RespawnEnemy(WorldEnemy e)
        {
            if (e == null || e.T == null || e.IsBoss) return;
            var nav = Nav;
            float x = e.Home.x, z = e.Home.z;
            if (!EnemyRespawnRules.TryResolveSpawnPoint(nav, e.Home.x, e.Home.z, out x, out z)) { x = e.Home.x; z = e.Home.z; }

            e.T.gameObject.SetActive(true);
            if (e.HomeYawSet) e.T.rotation = Quaternion.Euler(0f, e.HomeYaw, 0f);
            SetEnemyGroundPos(e, x, z);

            ClearEnemyMapStatus(e);   // antes de tudo: devolve a velocidade-base se morreu com Slow/Stop
            e.Hp = e.MaxHp;
            e.State = EnemyState.Idle;
            e.AttackCd = 0.8f;
            e.AttackImpactTimer = -1f;
            e.AttackOnPartner = false;
            e.Knockback = Vector3.zero;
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
            if (_target == e) { _target = null; _queuedSlot = -1; _bufferedAttack = false; }
            e.Anim?.ResetAlive(true); // aparece já de pé (sem "levantar" do corpo deitado)
            if (e.SocketLight != null) e.SocketLight.SetActive(true);
        }
    }
}
