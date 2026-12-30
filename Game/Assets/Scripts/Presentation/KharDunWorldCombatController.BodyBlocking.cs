using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Monstro tem corpo sólido para o herói e companheiros (pedido do Mayke): ninguém atravessa um inimigo vivo.
    /// Teste em XZ entre o círculo do ator e o círculo do corpo do inimigo (<c>WorldEnemy.Radius</c>, Boss 2,2 m).
    /// Se já estiver encostado/sobreposto (ex.: o inimigo andou para cima dele), só bloqueia o passo que
    /// AFUNDA mais no corpo — andar para longe ou de lado sempre é permitido (ninguém fica preso).
    /// Arquivo separado para não conflitar com o combate/movimento no arquivo principal.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        public const float HeroBodyRadiusForEnemies = CharacterBodyConflictRules.HeroBodyRadius;
        private const float BossBodyBlockRadius = CharacterBodyConflictRules.BossBodyRadius;

        /// <summary>True se mover o herói de <paramref name="from"/> para <paramref name="to"/> entra no corpo de um monstro vivo.</summary>
        public bool IsHeroMoveBlockedByEnemyBody(Vector3 from, Vector3 to, float heroRadius = HeroBodyRadiusForEnemies)
        {
            return IsActorMoveBlockedByEnemyBody(from, to, heroRadius);
        }

        private static bool IsBossVanishedInSpecial(WorldEnemy e)
            => e != null && e.IsBoss && e.Boss != null && e.Boss.Brain != null && e.Boss.Brain.IsVanishedInSpecial;

        /// <summary>True se mover qualquer ator (herói ou companheiro) de <paramref name="from"/> para <paramref name="to"/> entra no corpo de um inimigo vivo.</summary>
        public bool IsActorMoveBlockedByEnemyBody(Vector3 from, Vector3 to, float actorRadius = HeroBodyRadiusForEnemies)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || e.T == null || e.State == EnemyState.Emerging || IsBossVanishedInSpecial(e)) continue;
                float r = e.IsBoss ? BossBodyBlockRadius : Mathf.Max(0.35f, e.Radius);
                if (StepPenetratesBody(from, to, e.T.position, r + actorRadius)) return true;
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsAlive(_boss) && _boss.T != null && !IsBossVanishedInSpecial(_boss) &&
                StepPenetratesBody(from, to, _boss.T.position, BossBodyBlockRadius + actorRadius))
                return true;
            return false;
        }

        /// <summary>Adiciona todos os inimigos vivos e o Boss próximo como corpos sólidos em <paramref name="dst"/> (zero-GC).</summary>
        public void AppendLivingEnemyBodies(List<SolidBodyCircle> dst, Vector3 nearPos, float maxDistMeters = 12f)
        {
            if (dst == null) return;
            float max2 = maxDistMeters * maxDistMeters;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || e.T == null || e.State == EnemyState.Emerging || IsBossVanishedInSpecial(e)) continue;
                Vector3 p = e.T.position;
                float dx = p.x - nearPos.x, dz = p.z - nearPos.z;
                if (dx * dx + dz * dz > max2) continue;
                float r = e.IsBoss ? BossBodyBlockRadius : Mathf.Max(0.35f, e.Radius);
                dst.Add(new SolidBodyCircle(p.x, p.z, r, movable: !e.IsBoss, weight: e.IsBoss ? 0f : 1.15f));
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsAlive(_boss) && _boss.T != null && !IsBossVanishedInSpecial(_boss))
            {
                Vector3 bp = _boss.T.position;
                float dx = bp.x - nearPos.x, dz = bp.z - nearPos.z;
                if (dx * dx + dz * dz <= (maxDistMeters + BossBodyBlockRadius) * (maxDistMeters + BossBodyBlockRadius))
                    dst.Add(new SolidBodyCircle(bp.x, bp.z, BossBodyBlockRadius, movable: false, weight: 0f));
            }
        }

        /// <summary>Adiciona inimigos vivos próximos como <see cref="WorldBodyHandle"/> para o passe de separação mútua.</summary>
        public void AppendLivingEnemyHandles(List<WorldBodyHandle> dst, Vector3 nearPos, float maxDistMeters = 8f)
        {
            if (dst == null) return;
            float max2 = maxDistMeters * maxDistMeters;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || e.T == null || e.State == EnemyState.Emerging || IsBossVanishedInSpecial(e)) continue;
                Vector3 p = e.T.position;
                float dx = p.x - nearPos.x, dz = p.z - nearPos.z;
                if (dx * dx + dz * dz > max2) continue;
                float r = e.IsBoss ? BossBodyBlockRadius : Mathf.Max(0.35f, e.Radius);
                // Inimigos já são separados pelo EnemyCrowdSteering; aqui entram como âncoras sólidas contra herói/parceiros
                dst.Add(new WorldBodyHandle(e.T, r, movable: false, weight: 0f));
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsAlive(_boss) && _boss.T != null && !IsBossVanishedInSpecial(_boss))
            {
                Vector3 bp = _boss.T.position;
                float dx = bp.x - nearPos.x, dz = bp.z - nearPos.z;
                if (dx * dx + dz * dz <= (maxDistMeters + BossBodyBlockRadius) * (maxDistMeters + BossBodyBlockRadius))
                    dst.Add(new WorldBodyHandle(_boss.T, BossBodyBlockRadius, movable: false, weight: 0f));
            }
        }

        /// <summary>Regra pura (EditMode): o passo termina dentro do raio somado e não está se afastando do centro.</summary>
        public static bool StepPenetratesBody(Vector3 from, Vector3 to, Vector3 bodyCenter, float combinedRadius)
        {
            return CharacterBodyConflictRules.StepPenetratesBody(
                from.x, from.z, to.x, to.z, bodyCenter.x, bodyCenter.z, combinedRadius);
        }
    }
}
