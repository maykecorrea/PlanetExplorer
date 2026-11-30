using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Monstro tem corpo sólido para o herói (pedido do Mayke): o herói não atravessa um inimigo vivo.
    /// Teste em XZ entre o círculo do herói e o círculo do corpo do inimigo (<c>WorldEnemy.Radius</c>, Boss 2,2 m).
    /// Se já estiver encostado/sobreposto (ex.: o inimigo andou para cima dele), só bloqueia o passo que
    /// AFUNDA mais no corpo — andar para longe ou de lado sempre é permitido (o herói nunca fica preso).
    /// Arquivo separado para não conflitar com o combate/movimento no arquivo principal.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        public const float HeroBodyRadiusForEnemies = 0.34f;
        private const float BossBodyBlockRadius = 2.2f;

        /// <summary>True se mover o herói de <paramref name="from"/> para <paramref name="to"/> entra no corpo de um monstro vivo.</summary>
        public bool IsHeroMoveBlockedByEnemyBody(Vector3 from, Vector3 to, float heroRadius = HeroBodyRadiusForEnemies)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || e.T == null) continue;
                float r = e.IsBoss ? BossBodyBlockRadius : Mathf.Max(0.3f, e.Radius);
                if (StepPenetratesBody(from, to, e.T.position, r + heroRadius)) return true;
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsAlive(_boss) && _boss.T != null &&
                StepPenetratesBody(from, to, _boss.T.position, BossBodyBlockRadius + heroRadius))
                return true;
            return false;
        }

        /// <summary>Regra pura (EditMode): o passo termina dentro do raio somado e não está se afastando do centro.</summary>
        public static bool StepPenetratesBody(Vector3 from, Vector3 to, Vector3 bodyCenter, float combinedRadius)
        {
            float tx = to.x - bodyCenter.x, tz = to.z - bodyCenter.z;
            float dTo2 = tx * tx + tz * tz;
            if (dTo2 >= combinedRadius * combinedRadius) return false;
            float fx = from.x - bodyCenter.x, fz = from.z - bodyCenter.z;
            float dFrom2 = fx * fx + fz * fz;
            // Já dentro: só bloqueia se o passo aproxima mais do centro (sair/contornar é livre).
            if (dFrom2 < combinedRadius * combinedRadius) return dTo2 < dFrom2 - 1e-6f;
            return true;
        }
    }
}
