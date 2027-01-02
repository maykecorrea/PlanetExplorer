using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Leitura SOMENTE para o som (SfxEventRouter): fotografa inimigos, Boss, herói e status sem mexer em nenhum
    /// arquivo de combate existente (o VFX edita os outros partials; aqui é arquivo novo, sem conflito).
    /// Nada aqui altera estado.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        /// <summary>Espelho público do EnemyState privado (mesma ordem).</summary>
        public enum SfxEnemyState { Idle = 0, Chase = 1, Attack = 2, Return = 3, Dying = 4, Dead = 5 }

        /// <summary>Foto de um inimigo comum (o Boss vem à parte em SfxBoss).</summary>
        public struct SfxEnemyView
        {
            public object Key;                 // identidade estável do inimigo (mesmo objeto no renascimento)
            public string SpeciesId;
            public int Level;
            public int Hp;
            public int MaxHp;
            public SfxEnemyState State;
            public bool AttackTelegraphing;    // golpe telegrafado em andamento (AttackImpactTimer >= 0)
            public Transform T;
            public HeroAnimationController Anim;
            public float Height;
            public List<ActiveStatusEffect> Statuses; // null = sem status
        }

        /// <summary>Preenche into com os inimigos atuais (limpa antes). Sem alocação por frame além da lista do chamador.</summary>
        public void SfxCollectEnemies(List<SfxEnemyView> into)
        {
            if (into == null) return;
            into.Clear();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.IsBoss) continue;
                into.Add(new SfxEnemyView
                {
                    Key = e,
                    SpeciesId = e.SpeciesId,
                    Level = e.Level,
                    Hp = e.Hp,
                    MaxHp = e.MaxHp,
                    State = (SfxEnemyState)(int)e.State,
                    AttackTelegraphing = e.AttackImpactTimer >= 0f,
                    T = e.T,
                    Anim = e.Anim,
                    Height = e.Height,
                    Statuses = _enemyStatus.TryGetValue(e, out var u) && u != null ? u.Statuses : null
                });
            }
        }

        /// <summary>Controlador do Boss (Cenário C) ou null.</summary>
        public KharDunCrabBossController SfxBoss => _boss != null ? _boss.Boss : null;
        public Transform SfxBossTransform => _boss != null ? _boss.T : null;
        public int SfxBossLevel => _boss != null ? _boss.Level : 0;
        public bool SfxBossEngaged => _bossEngaged;
        public List<ActiveStatusEffect> SfxBossStatuses =>
            _boss != null && _enemyStatus.TryGetValue(_boss, out var u) && u != null ? u.Statuses : null;

        /// <summary>Herói (PlayerSquad[0]) para HP/morte/status/cooldowns.</summary>
        public CombatUnitState SfxHero => Hero;
        public bool SfxHeroDeathSequence => _heroDeathTimer > 0f;
    }
}
