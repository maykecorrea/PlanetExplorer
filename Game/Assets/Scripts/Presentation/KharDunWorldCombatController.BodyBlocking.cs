using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Monstro tem corpo sólido para o herói e companheiros (pedido do Mayke): ninguém atravessa um inimigo vivo ou emergindo.
    /// Teste em XZ entre o círculo do ator e a cápsula/raio do inimigo (<see cref="GetEnemyBodyCapsule"/>; Boss 2,2 m;
    /// Mini-Boss estratégico usa <c>HitRadiusMeters</c>), com filtro de faixa vertical Y para evitar bloqueio entre andares.
    /// Se já estiver encostado/sobreposto (ex.: o inimigo andou para cima dele), só bloqueia o passo que
    /// AFUNDA mais no corpo — andar para longe ou de lado sempre é permitido (ninguém fica preso).
    /// Arquivo separado para não conflitar com o combate/movimento no arquivo principal.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        public const float HeroBodyRadiusForEnemies = CharacterBodyConflictRules.HeroBodyRadius;
        private const float BossBodyBlockRadius = CharacterBodyConflictRules.BossBodyRadius;
        private const float DefaultBodyBlockVerticalBandMeters = 2.2f;
        private const float StrategicMiniBossMinBodyBlockRadius = 1.05f;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsBossVanishedInSpecial(WorldEnemy e)
            => e != null && e.IsBoss && e.Boss != null && e.Boss.Brain != null && e.Boss.Brain.IsVanishedInSpecial;

        private static bool IsSolidEnemyForBodyBlocking(WorldEnemy e)
        {
            // Diferente de IsAlive (que exclui Emerging por invulnerabilidade), Emerging continua sólido
            // para impedir que o jogador/companheiros fiquem parados dentro do ponto de nascimento.
            // Inimigos desativados (ex.: onda escalonada ainda oculta) e Boss sumido no Especial não bloqueiam.
            if (e == null || e.T == null || !e.T.gameObject.activeInHierarchy || e.Hp <= 0) return false;
            if (e.State == EnemyState.Dead || e.State == EnemyState.Dying) return false;
            if (IsBossVanishedInSpecial(e)) return false;
            return true;
        }

        private float ResolveEnemyBodyBlockRadius(WorldEnemy e)
        {
            if (e == null) return 0f;
            if (e.IsBoss) return BossBodyBlockRadius;

            GetEnemyBodyCapsule(e, out float capR, out _);
            float r = IsFinite(capR) ? capR : CharacterBodyConflictRules.DefaultEnemyBodyRadius;
            if (e.IsStrategicMiniBoss)
            {
                float speciesR = e.MiniBossSpecies != null ? e.MiniBossSpecies.HitRadiusMeters : 0f;
                if (IsFinite(speciesR) && speciesR > r) r = speciesR;
                if (r < StrategicMiniBossMinBodyBlockRadius) r = StrategicMiniBossMinBodyBlockRadius;
            }
            return Mathf.Max(CharacterCollisionSweep.DefaultRadius, r);
        }

        private Vector3 GetEnemyBodyAnchor(WorldEnemy e)
        {
            if (e.State == EnemyState.Emerging && IsFinite(e.EmergeGround.x) && IsFinite(e.EmergeGround.z))
            {
                float emergeY = IsFinite(e.GroundY) ? e.GroundY : e.EmergeGround.y;
                return new Vector3(e.EmergeGround.x, emergeY, e.EmergeGround.z);
            }

            Vector3 pos = e.T.position;
            float feetY;
            if (e.IsBoss && IsFinite(_bossGroundY))
            {
                feetY = _bossGroundY;
            }
            else
            {
                float rawFeetY = IsFinite(e.FootOffsetY) ? (pos.y - e.FootOffsetY) : pos.y;
                feetY = IsFinite(rawFeetY) ? rawFeetY : (IsFinite(e.GroundY) ? e.GroundY : pos.y);
            }
            return new Vector3(pos.x, feetY, pos.z);
        }

        private static bool IsWithinVerticalBand(float refY, float enemyY, float maxVerticalDeltaMeters)
        {
            // Sem limite positivo finito ou sem referência Y finita -> não descarta (conservador).
            if (!IsFinite(maxVerticalDeltaMeters) || maxVerticalDeltaMeters <= 0f) return true;
            if (!IsFinite(refY) || !IsFinite(enemyY)) return true;
            return Mathf.Abs(enemyY - refY) <= maxVerticalDeltaMeters;
        }

        /// <summary>True se mover o herói de <paramref name="from"/> para <paramref name="to"/> entra no corpo de um monstro vivo.</summary>
        public bool IsHeroMoveBlockedByEnemyBody(Vector3 from, Vector3 to, float heroRadius = HeroBodyRadiusForEnemies)
        {
            return IsActorMoveBlockedByEnemyBody(from, to, heroRadius);
        }

        /// <summary>True se mover qualquer ator (herói ou companheiro) de <paramref name="from"/> para <paramref name="to"/> entra no corpo de um inimigo vivo ou emergindo na mesma faixa vertical.</summary>
        public bool IsActorMoveBlockedByEnemyBody(Vector3 from, Vector3 to, float actorRadius = HeroBodyRadiusForEnemies)
        {
            if (!IsFinite(from.x) || !IsFinite(from.z) || !IsFinite(to.x) || !IsFinite(to.z) || !IsFinite(actorRadius))
                return false;

            float safeActorR = Mathf.Max(0f, actorRadius);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsSolidEnemyForBodyBlocking(e)) continue;
                Vector3 anchor = GetEnemyBodyAnchor(e);
                if (!IsFinite(anchor.x) || !IsFinite(anchor.z)) continue;
                if (!IsWithinVerticalBand(from.y, anchor.y, DefaultBodyBlockVerticalBandMeters)
                    && !IsWithinVerticalBand(to.y, anchor.y, DefaultBodyBlockVerticalBandMeters))
                    continue;
                float r = ResolveEnemyBodyBlockRadius(e);
                if (StepPenetratesBody(from, to, anchor, r + safeActorR)) return true;
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsSolidEnemyForBodyBlocking(_boss))
            {
                Vector3 bossAnchor = GetEnemyBodyAnchor(_boss);
                if (IsFinite(bossAnchor.x) && IsFinite(bossAnchor.z)
                    && (IsWithinVerticalBand(from.y, bossAnchor.y, DefaultBodyBlockVerticalBandMeters)
                        || IsWithinVerticalBand(to.y, bossAnchor.y, DefaultBodyBlockVerticalBandMeters))
                    && StepPenetratesBody(from, to, bossAnchor, BossBodyBlockRadius + safeActorR))
                    return true;
            }
            return false;
        }

        /// <summary>Adiciona todos os inimigos vivos/emergindo e o Boss próximo como corpos sólidos em <paramref name="dst"/> (zero-GC, faixa vertical padrão).</summary>
        public void AppendLivingEnemyBodies(List<SolidBodyCircle> dst, Vector3 nearPos, float maxDistMeters = 12f)
        {
            AppendLivingEnemyBodies(dst, nearPos, maxDistMeters, DefaultBodyBlockVerticalBandMeters);
        }

        /// <summary>
        /// Adiciona inimigos vivos/emergindo e o Boss próximo como corpos sólidos em <paramref name="dst"/> (zero-GC),
        /// filtrando por faixa vertical contra <c>nearPos.y</c> quando <paramref name="maxVerticalDeltaMeters"/> é positivo e finito.
        /// </summary>
        public void AppendLivingEnemyBodies(List<SolidBodyCircle> dst, Vector3 nearPos, float maxDistMeters, float maxVerticalDeltaMeters)
        {
            if (dst == null || !IsFinite(nearPos.x) || !IsFinite(nearPos.z) || !IsFinite(maxDistMeters) || maxDistMeters < 0f)
                return;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsSolidEnemyForBodyBlocking(e)) continue;
                Vector3 anchor = GetEnemyBodyAnchor(e);
                if (!IsFinite(anchor.x) || !IsFinite(anchor.z)) continue;
                if (!IsWithinVerticalBand(nearPos.y, anchor.y, maxVerticalDeltaMeters)) continue;

                float r = ResolveEnemyBodyBlockRadius(e);
                float maxRange = maxDistMeters + r;
                float dx = anchor.x - nearPos.x, dz = anchor.z - nearPos.z;
                if (dx * dx + dz * dz > maxRange * maxRange) continue;

                // Âncoras sólidas (consistente com AppendLivingEnemyHandles): o EnemyCrowdSteering separa inimigos
                // entre si validando props; aqui evitamos que o resolvedor empurre inimigos para dentro de obstáculos.
                dst.Add(new SolidBodyCircle(anchor.x, anchor.z, r, movable: false, weight: 0f));
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsSolidEnemyForBodyBlocking(_boss))
            {
                Vector3 bossAnchor = GetEnemyBodyAnchor(_boss);
                if (IsFinite(bossAnchor.x) && IsFinite(bossAnchor.z)
                    && IsWithinVerticalBand(nearPos.y, bossAnchor.y, maxVerticalDeltaMeters))
                {
                    float dx = bossAnchor.x - nearPos.x, dz = bossAnchor.z - nearPos.z;
                    float maxRange = maxDistMeters + BossBodyBlockRadius;
                    if (dx * dx + dz * dz <= maxRange * maxRange)
                        dst.Add(new SolidBodyCircle(bossAnchor.x, bossAnchor.z, BossBodyBlockRadius, movable: false, weight: 0f));
                }
            }
        }

        /// <summary>Adiciona inimigos vivos/emergindo próximos como <see cref="WorldBodyHandle"/> para o passe de separação mútua (faixa vertical padrão).</summary>
        public void AppendLivingEnemyHandles(List<WorldBodyHandle> dst, Vector3 nearPos, float maxDistMeters = 8f)
        {
            AppendLivingEnemyHandles(dst, nearPos, maxDistMeters, DefaultBodyBlockVerticalBandMeters);
        }

        /// <summary>
        /// Adiciona inimigos vivos/emergindo próximos como <see cref="WorldBodyHandle"/> para o passe de separação mútua,
        /// filtrando por faixa vertical contra <c>nearPos.y</c> quando <paramref name="maxVerticalDeltaMeters"/> é positivo e finito.
        /// </summary>
        public void AppendLivingEnemyHandles(List<WorldBodyHandle> dst, Vector3 nearPos, float maxDistMeters, float maxVerticalDeltaMeters)
        {
            if (dst == null || !IsFinite(nearPos.x) || !IsFinite(nearPos.z) || !IsFinite(maxDistMeters) || maxDistMeters < 0f)
                return;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsSolidEnemyForBodyBlocking(e)) continue;
                Vector3 anchor = GetEnemyBodyAnchor(e);
                if (!IsFinite(anchor.x) || !IsFinite(anchor.z)) continue;
                if (!IsWithinVerticalBand(nearPos.y, anchor.y, maxVerticalDeltaMeters)) continue;

                float r = ResolveEnemyBodyBlockRadius(e);
                float maxRange = maxDistMeters + r;
                float dx = anchor.x - nearPos.x, dz = anchor.z - nearPos.z;
                if (dx * dx + dz * dz > maxRange * maxRange) continue;

                // Inimigos já são separados pelo EnemyCrowdSteering; aqui entram como âncoras sólidas contra herói/parceiros.
                // Durante Emerging, e.T.position.y pode estar abaixo do solo; AppendLivingEnemyBodies e
                // IsActorMoveBlockedByEnemyBody usam anchor (EmergeGround/GroundY) para reservar a pegada no chão.
                dst.Add(new WorldBodyHandle(e.T, r, movable: false, weight: 0f));
            }
            if (_boss != null && !_enemies.Contains(_boss) && IsSolidEnemyForBodyBlocking(_boss))
            {
                Vector3 bossAnchor = GetEnemyBodyAnchor(_boss);
                if (IsFinite(bossAnchor.x) && IsFinite(bossAnchor.z)
                    && IsWithinVerticalBand(nearPos.y, bossAnchor.y, maxVerticalDeltaMeters))
                {
                    float dx = bossAnchor.x - nearPos.x, dz = bossAnchor.z - nearPos.z;
                    float maxRange = maxDistMeters + BossBodyBlockRadius;
                    if (dx * dx + dz * dz <= maxRange * maxRange)
                        dst.Add(new WorldBodyHandle(_boss.T, BossBodyBlockRadius, movable: false, weight: 0f));
                }
            }
        }

        /// <summary>Regra pura (EditMode): o passo XZ termina dentro do raio somado e não está se afastando do centro (ignora entradas XZ/raio não finitos).</summary>
        public static bool StepPenetratesBody(Vector3 from, Vector3 to, Vector3 bodyCenter, float combinedRadius)
        {
            if (!IsFinite(from.x) || !IsFinite(from.z)
                || !IsFinite(to.x) || !IsFinite(to.z)
                || !IsFinite(bodyCenter.x) || !IsFinite(bodyCenter.z)
                || !IsFinite(combinedRadius) || combinedRadius <= 0f)
                return false;

            return CharacterBodyConflictRules.StepPenetratesBody(
                from.x, from.z, to.x, to.z, bodyCenter.x, bodyCenter.z, combinedRadius);
        }
    }
}
