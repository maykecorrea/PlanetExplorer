using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Combate automático do herói (t533u): aproximação, alcance de superfície, retarget e retomada de ataque.
    /// Regras puras em <see cref="AutoCombatRules"/>. Arquivo separado para não conflitar com o arquivo principal.
    /// Causas raiz do "auto target/ataque bugado no Boss":
    ///  1) o Boss (e os Nódulos Vitais) ficam em EnemyState.Idle o tempo todo, então "clique simples em alvo parado = 1 golpe e
    ///     solta o alvo" soltava o Colosso depois de CADA golpe (auto ataque não encadeava);
    ///  2) o herói andava até o CENTRO do Boss com parada medida a partir do fim do caminho: se a célula do centro estava
    ///     bloqueada o destino virava a célula andável mais próxima e a parada (range*0,85) era contada dali, não do Boss
    ///     — o herói parava a ~6 m, fora do alcance (4,6 m centro-a-centro), e ficava repetindo o caminho sem atacar;
    ///  3) durante o Especial (Boss "some" a 24 m) o herói corria atrás do pivô invisível (para dentro do Bolão de Luz) e
    ///     as Raízes Sísmicas soltavam o alvo; nada retomava depois;
    ///  4) ao abater o alvo (ex.: Nódulo) não havia retarget automático no mapa (só segurando Espaço, e por distância ao pivô).
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private const float AutoRepathSeconds = 0.35f;
        private const float AutoStuckCheckSeconds = 0.6f;
        private const float AutoStuckMinProgressMeters = 0.12f;
        private const float AutoTargetMovedRepathMeters = 1.0f;
        public const float AutoHuntChainRadiusMeters = 12.0f;
        public const float AutoAttackTapAcquireRadiusMeters = 10.0f;
        public const float AutoAttackMaxRangedAcquireMeters = 16.0f;

        private bool _autoHuntChainActive;
        private float _autoRetargetSeconds;
        private WorldEnemy _autoTargetRef;
        private bool _autoInReach;
        private float _autoRepathTimer;
        private Vector3 _autoPathTargetPos;
        private float _autoStuckTimer;
        private Vector3 _autoStuckPos;
        private int _autoCandidateSkip;
        private int _autoPathFailures;
        private int _autoIdleMisses;
        private float _autoToastCd;

        /// <summary>Raio do corpo no plano XZ (Colosso 2,2 m; monstros pelo raio do corpo sólido).</summary>
        private float TargetBodyRadius(WorldEnemy e)
        {
            if (e == null) return 0f;
            return e.IsBoss ? AutoCombatRules.BossBodyRadiusMeters : Mathf.Max(0f, e.Radius);
        }

        /// <summary>Vivo e golpeável agora: o Boss "sumido" no Especial não é alvo (vai reaparecer).</summary>
        private bool IsTargetable(WorldEnemy e)
        {
            if (!IsAlive(e)) return false;
            if (e.IsBoss && e.Boss != null && e.Boss.Brain != null && e.Boss.Brain.IsVanishedInSpecial) return false;
            return true;
        }

        private static Vector2 Flat2(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>Alvo morreu / foi removido: abre a janela de retarget automático (e encadeia imediatamente se em auto-caça).</summary>
        private void LoseTargetOnDeath(WorldEnemy e)
        {
            if (_target != e) return;
            _target = null;
            _queuedSlot = -1;
            _bufferedAttack = false;
            _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
        }

        /// <summary>WASD / clique no chão: o jogador quer andar, cancela retarget e auto-caça contínua.</summary>
        private void CancelAutoRetarget()
        {
            _autoRetargetSeconds = 0f;
            _autoHuntChainActive = false;
            ExitEngagedCombat();
        }

        /// <summary>Próximo inimigo vivo, perto de <paramref name="from"/>, medido até a SUPERFÍCIE (o Colosso conta pelo corpo,
        /// não pelo pivô). <paramref name="engagedOnly"/>: só quem já está em combate (Chase/Attack, Boss acordado).</summary>
        private WorldEnemy FindAutoTarget(Vector3 from, float maxSurfaceDist, bool engagedOnly)
        {
            WorldEnemy best = null;
            float bestScore = float.MaxValue;
            Vector2 f = Flat2(from);
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsTargetable(e) || (e.IsBoss && !_bossEngaged)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                if (engagedOnly && !engaged && !e.IsGenesisNode) continue;
                Vector3 ep = EnemyPos(e);
                float surface = AutoCombatRules.SurfaceDistance(f, Flat2(ep), TargetBodyRadius(e));
                if (surface > maxSurfaceDist) continue;
                if (!HasClearAttackLineOfSightForTarget(from, e, _scene != null ? _scene.HeroTransform : null)) continue;
                float score = AutoCombatRules.TargetScore(surface, e.IsBoss, e.IsGenesisNode, engaged);
                if (score < bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        /// <summary>
        /// Depois de abater o alvo:
        /// - Em Auto-Caça (clique direito no monstro): busca QUALQUER inimigo vivo próximo (inclusive Idle/Patrol) até limpar a área.
        /// - Normal (clique esquerdo / skill): engata o próximo inimigo em combate se AutoTargetNextEnemyOnKill estiver ativo.
        /// </summary>
        private void TickAutoRetarget(float dt)
        {
            if (_target != null)
            {
                _autoRetargetSeconds = 0f;
                return;
            }
            if (_heroDeathTimer > 0f || IsHeroInSafeArea)
            {
                _autoHuntChainActive = false;
                _autoRetargetSeconds = 0f;
                return;
            }

            if (_autoHuntChainActive)
            {
                var nextChain = FindAutoTarget(HeroPos, AutoHuntChainRadiusMeters, engagedOnly: false);
                if (nextChain != null)
                {
                    _target = nextChain;
                    _queuedSlot = -1;
                    _autoRetargetSeconds = 0f;
                    return;
                }
                if (_autoRetargetSeconds > 0f) _autoRetargetSeconds -= dt;
                if (_autoRetargetSeconds <= 0f) _autoHuntChainActive = false;
                return;
            }

            if (_engagedCombat) { _autoRetargetSeconds = 0f; return; } // combate engajado escolhe só dentro do raio curto
            if (_autoRetargetSeconds <= 0f) return;
            _autoRetargetSeconds -= dt;
            if (!CombatLogicSettings.Active.AutoTargetNextEnemyOnKill) return;
            var next = FindAutoTarget(HeroPos, AutoCombatRules.RetargetSearchSurfaceMeters, engagedOnly: true);
            if (next == null) return;
            _target = next;
            _queuedSlot = -1;
            _autoRetargetSeconds = 0f;
        }

        private void ResetAutoApproachState(WorldEnemy forTarget)
        {
            _autoTargetRef = forTarget;
            _autoInReach = false;
            _autoRepathTimer = 0f;
            _autoPathTargetPos = new Vector3(float.MaxValue, 0f, float.MaxValue);
            _autoStuckTimer = 0f;
            _autoStuckPos = HeroPos;
            _autoCandidateSkip = 0;
            _autoPathFailures = 0;
            _autoIdleMisses = 0;
        }

        /// <summary>Anda até ficar a poucos metros da SUPERFÍCIE do alvo, num ponto andável do anel ao redor do corpo.
        /// Repath só quando o alvo se mexeu, o caminho acabou ou travou (sem ida-e-volta).</summary>
        private void TickAutoApproach(float dt, WorldEnemy e, Vector3 tp, float radius, float reachSurface)
        {
            _autoRepathTimer -= dt;
            bool moving = _scene.IsClickMoving;
            Vector3 hp = HeroPos;

            _autoStuckTimer += dt;
            if (_autoStuckTimer >= AutoStuckCheckSeconds)
            {
                if (moving && FlatDist(hp, _autoStuckPos) < AutoStuckMinProgressMeters) { _autoCandidateSkip++; _autoRepathTimer = 0f; }
                _autoStuckPos = hp;
                _autoStuckTimer = 0f;
            }
            if (!moving) { if (++_autoIdleMisses >= 3) { _autoCandidateSkip++; _autoIdleMisses = 0; } }
            else _autoIdleMisses = 0;

            bool targetMoved = FlatDist(tp, _autoPathTargetPos) > AutoTargetMovedRepathMeters;
            if (moving && !targetMoved && _autoRepathTimer > 0f) return;
            _autoRepathTimer = AutoRepathSeconds;

            if (TrySetAutoApproach(tp, radius, reachSurface))
            {
                _autoPathFailures = 0;
                _autoPathTargetPos = tp;
                return;
            }

            _autoPathFailures++;
            bool giveUp = !e.IsBoss && (_autoPathFailures >= 3 || _autoCandidateSkip >= 12);
            if (giveUp)
            {
                _scene.Toast("Sem caminho andável até o alvo.");
                _target = null;
                _queuedSlot = -1;
            }
            else if (e.IsBoss && _autoToastCd <= 0f)
            {
                _scene.Toast("Sem caminho andável até o Colosso — contornando.");
                _autoToastCd = 4f;
            }
        }

        private bool TrySetAutoApproach(Vector3 tp, float radius, float reachSurface)
        {
            var nav = Nav;
            Vector2 center = Flat2(tp);
            float standoff = AutoCombatRules.StandoffSurface(reachSurface);
            foreach (var c in AutoCombatRules.ApproachCandidates(center, radius, reachSurface, Flat2(HeroPos), _autoCandidateSkip))
            {
                if (nav != null && (!nav.WorldToCell(c.x, c.y, out int gx, out int gy) || !nav.IsWalkable(gx, gy))) continue;
                if (_scene.SetClickMoveDestination(new Vector3(c.x, tp.y, c.y), 0.3f)) return true;
            }
            // Nenhum ponto de anel andável: vai até a célula andável mais próxima do corpo e para perto dele
            return _scene.SetClickMoveDestination(tp, radius + standoff);
        }

        private void TickAutoToastCooldown(float dt)
        {
            if (_autoToastCd > 0f) _autoToastCd -= dt;
            if (_skillBlockToastCd > 0f) _skillBlockToastCd -= dt;
        }
    }
}
