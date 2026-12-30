using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Integração do Monstro Jackpot (Coletor Dourado) com o sistema de combate de Khar-Dûn:
    /// permite mirar, clicar, acertar com golpes básicos, skills e parceiros, enquanto delega
    /// toda a lógica de portal, fuga inteligente e drops proporcionais/jackpot ao <see cref="JackpotGoblinRuntimeActor"/>.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public bool IsJackpotGoblin;
            public JackpotGoblinRuntimeActor JackpotActor;
        }

        public void RegisterJackpotGoblinActor(JackpotGoblinRuntimeActor actor)
        {
            if (actor == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i].JackpotActor == actor)
                    return;

            var e = new WorldEnemy
            {
                Id = actor.SpawnId,
                SocketName = "Socket_JackpotGoblin",
                SpeciesId = JackpotGoblinRules.SpeciesId,
                Name = actor.DisplayName,
                Rank = MonsterCombatRank.General,
                Level = actor.Level,
                MaxHp = Mathf.Max(1, Mathf.RoundToInt(actor.MaxHp)),
                Hp = Mathf.Max(1, Mathf.RoundToInt(actor.Hp)),
                Atk = 0,
                Def = JackpotGoblinRules.ComputeDefenseForLevel(actor.Level),
                T = actor.transform,
                Home = actor.transform.position,
                GroundY = actor.transform.position.y,
                State = EnemyState.Idle,
                AttackRange = 0f,
                MoveSpeed = JackpotGoblinRules.FleeSpeedMetersPerSecond,
                Height = JackpotGoblinRules.TargetHeightMeters,
                Radius = JackpotGoblinRules.CollisionRadiusMeters,
                IsJackpotGoblin = true,
                JackpotActor = actor
            };
            _enemies.Add(e);
        }

        /// <summary>
        /// Encaminha ao <see cref="JackpotGoblinRuntimeActor"/> um dano que outro caminho (parceiro, aliados, multi-golpe,
        /// DoT, contragolpe, controle mental) aplicaria direto em <c>e.Hp</c>. Sem isso o TickJackpotEnemy restaurava o HP
        /// do ator no quadro seguinte e o golpe se perdia. Retorna false se <paramref name="e"/> não é o Jackpot.
        /// </summary>
        private bool TryApplyJackpotEnemyDamage(WorldEnemy e, int amount, bool crit = false)
        {
            if (e == null || !e.IsJackpotGoblin) return false;
            var actor = e.JackpotActor;
            if (actor != null && actor.IsTargetable && amount > 0)
                actor.ApplyDamage(amount, crit);
            e.Hp = actor != null ? Mathf.Max(0, Mathf.RoundToInt(actor.Hp)) : 0;
            if (e.Hp <= 0 || actor == null || !actor.IsTargetable)
            {
                e.State = EnemyState.Dead; // impede OnEnemyKilled (sem loot/XP/renascimento padrão; o Jackpot dropa o próprio loot)
                if (_target == e) _target = null;
                if (_partnerTarget == e) _partnerTarget = null;
            }
            return true;
        }

        private bool TickJackpotEnemy(WorldEnemy e, float dt)
        {
            if (!e.IsJackpotGoblin) return false;
            var actor = e.JackpotActor;
            if (actor == null || !actor.IsTargetable)
            {
                e.Hp = 0;
                e.State = EnemyState.Dead;
                e.ShowBarTimer = 0f;
                if (_target == e) _target = null;
                if (_partnerTarget == e) _partnerTarget = null;
                return true;
            }

            e.Hp = Mathf.Max(1, Mathf.RoundToInt(actor.Hp));
            e.MaxHp = Mathf.Max(1, Mathf.RoundToInt(actor.MaxHp));
            e.GroundY = actor.transform.position.y;
            e.State = actor.Phase == JackpotGoblinPhase.Fleeing ? EnemyState.Chase : EnemyState.Idle;
            if (e.ShowBarTimer > 0f)
                e.ShowBarTimer = Mathf.Max(0f, e.ShowBarTimer - dt);
            return true;
        }
    }
}
