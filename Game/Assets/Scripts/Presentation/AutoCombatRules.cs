using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Decisão do combate automático do herói a cada quadro (pura, sem cena).</summary>
    public enum AutoCombatAction
    {
        /// <summary>Alvo no alcance e golpeável: ataca.</summary>
        Strike = 0,
        /// <summary>Fora do alcance e livre para andar: aproxima.</summary>
        Approach = 1,
        /// <summary>Mantém o alvo mas não age agora (Boss sumido no Especial, herói enraizado fora do alcance).</summary>
        Hold = 2
    }

    /// <summary>Decisão pura para cliques do mouse no mundo 3D:
    /// nunca anda ao clicar no chão (movimento exclusivo nas Setas / WASD / Gamepad);
    /// clicar em cima de um inimigo com o botão ESQUERDO ou DIREITO ataca imediatamente.</summary>
    public enum WorldPointerClickIntent
    {
        None = 0,
        AttackEnemy = 1,
        AttackEnemyAutoChain = 2
    }

    /// <summary>
    /// Regras puras do combate automático (clicar com esquerdo ou direito no inimigo, retomar depois de skill/esquiva,
    /// retarget): alcance medido até a SUPERFÍCIE do corpo (o Colosso tem pivô no centro e 2,2 m de raio, então medir
    /// centro-a-centro nunca fecha), ponto de aproximação andável em anel ao redor do corpo (o centro do Boss costuma
    /// estar numa célula bloqueada do grid), histerese de alcance (sem ida-e-volta na borda) e escolha de alvo.
    /// Nenhum número de dano aqui.
    /// </summary>
    public static class AutoCombatRules
    {
        public static WorldPointerClickIntent ResolveWorldClickIntent(bool leftClick, bool rightClick, bool hoveredEnemyTargetable)
        {
            if (!hoveredEnemyTargetable) return WorldPointerClickIntent.None;
            if (rightClick) return WorldPointerClickIntent.AttackEnemyAutoChain;
            if (leftClick) return WorldPointerClickIntent.AttackEnemy;
            return WorldPointerClickIntent.None;
        }

        public const float BossBodyRadiusMeters = 2.2f;
        /// <summary>Depois de entrar no alcance, só "sai" dele além de alcance + isto (anti-jitter na borda).</summary>
        public const float ReachHysteresisMeters = 0.6f;
        /// <summary>Para de andar a esta fração do alcance de superfície (margem para o alvo se mexer sem sair do alcance).</summary>
        public const float StandoffFraction = 0.75f;
        public const float MinStandoffMeters = 0.35f;
        /// <summary>Janela depois de abater o alvo atual em que o herói procura o próximo inimigo engajado.</summary>
        public const float RetargetWindowSeconds = 2.0f;
        public const float RetargetSearchSurfaceMeters = 4.5f;
        /// <summary>Bônus de prioridade (m) para alvos jackpot (ex.: Coletor Dourado / Golden Goblin).</summary>
        public const float JackpotPriorityBonusMeters = 3.0f;

        /// <summary>Distância no plano XZ da posição até a superfície do corpo circular (0 = encostado/dentro).</summary>
        public static float SurfaceDistance(Vector2 from, Vector2 bodyCenter, float bodyRadius)
        {
            return Mathf.Max(0f, Vector2.Distance(from, bodyCenter) - Mathf.Max(0f, bodyRadius));
        }

        /// <summary>No alcance? Com histerese: quem já estava no alcance tolera <see cref="ReachHysteresisMeters"/> a mais.</summary>
        public static bool InReach(Vector2 hero, Vector2 bodyCenter, float bodyRadius, float reachSurfaceMeters, bool wasInReach)
        {
            float limit = reachSurfaceMeters + (wasInReach ? ReachHysteresisMeters : 0f);
            return SurfaceDistance(hero, bodyCenter, bodyRadius) <= limit;
        }

        /// <summary>Distância de superfície em que o herói para ao se aproximar (sempre dentro do alcance).</summary>
        public static float StandoffSurface(float reachSurfaceMeters)
        {
            float s = reachSurfaceMeters * StandoffFraction;
            float max = Mathf.Max(MinStandoffMeters, reachSurfaceMeters - 0.25f);
            return Mathf.Clamp(s, Mathf.Min(MinStandoffMeters, max), max);
        }

        public static AutoCombatAction Decide(bool targetable, bool heroRooted, bool inReach)
        {
            if (!targetable) return AutoCombatAction.Hold;
            if (inReach) return AutoCombatAction.Strike;
            return heroRooted ? AutoCombatAction.Hold : AutoCombatAction.Approach;
        }

        /// <summary>
        /// Depois de iniciar um golpe básico, o alvo é solto só para monstro comum PARADO acertado por um clique simples
        /// (1 golpe, como sempre foi). Boss e Nódulos Vitais ficam Idle no estado do controlador mesmo em luta — antes
        /// isso soltava o alvo depois de CADA golpe e o auto ataque no Boss parava.
        /// </summary>
        public static bool ShouldDropTargetAfterBasic(bool chained, bool targetIsBoss, bool targetIsGenesisNode, bool targetIdle)
        {
            if (chained || targetIsBoss || targetIsGenesisNode) return false;
            return targetIdle;
        }

        /// <summary>Menor = melhor. Distância de superfície com viés: Boss primeiro, engajado antes de parado, Nódulo por último.</summary>
        public static float TargetScore(float surfaceDistance, bool isBoss, bool isGenesisNode, bool engaged)
        {
            return TargetScore(surfaceDistance, isBoss, isGenesisNode, engaged, isJackpotGoblin: false);
        }

        /// <summary>Menor = melhor. Distância de superfície com viés: Coletor Dourado (jackpot), Boss e engajado antes de parado, Nódulo por último.</summary>
        public static float TargetScore(float surfaceDistance, bool isBoss, bool isGenesisNode, bool engaged, bool isJackpotGoblin)
        {
            float s = surfaceDistance;
            if (isBoss) s -= 1.5f;
            if (engaged) s -= 1.0f;
            if (isJackpotGoblin) s -= JackpotPriorityBonusMeters;
            if (isGenesisNode) s += 0.75f;
            return s;
        }

        /// <summary>
        /// Pontos candidatos (XZ) para o herói ficar de pé perto do alvo, do mais conveniente ao menos: dois anéis
        /// (parada confortável e limite do alcance) em ângulos alternados a partir da direção do herói.
        /// <paramref name="rotate"/> pula candidatos (usado quando o caminho para o anterior travou).
        /// </summary>
        public static List<Vector2> ApproachCandidates(Vector2 bodyCenter, float bodyRadius, float reachSurfaceMeters, Vector2 hero, int rotate = 0)
        {
            var list = new List<Vector2>(26);
            Vector2 d = hero - bodyCenter;
            float baseDeg = d.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            float stand = StandoffSurface(reachSurfaceMeters);
            float edge = Mathf.Max(stand, reachSurfaceMeters - 0.15f);
            float[] rings = { bodyRadius + stand, bodyRadius + edge };
            for (int r = 0; r < rings.Length; r++)
            {
                if (r == 1 && Mathf.Abs(rings[1] - rings[0]) < 0.2f) break;
                for (int i = 0; i < 13; i++)
                {
                    float off = i == 0 ? 0f : ((i + 1) / 2) * 30f * (i % 2 == 1 ? 1f : -1f);
                    float a = (baseDeg + off) * Mathf.Deg2Rad;
                    list.Add(bodyCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rings[r]);
                }
            }
            if (rotate > 0 && list.Count > 0)
            {
                int k = rotate % list.Count;
                list.AddRange(list.GetRange(0, k));
                list.RemoveRange(0, k);
            }
            return list;
        }

        /// <summary>Primeiro candidato de aproximação que o chamador considera de pé (andável).</summary>
        public static bool TryPickApproachPoint(Vector2 bodyCenter, float bodyRadius, float reachSurfaceMeters, Vector2 hero,
            Func<Vector2, bool> isStandable, int rotate, out Vector2 point)
        {
            foreach (var c in ApproachCandidates(bodyCenter, bodyRadius, reachSurfaceMeters, hero, rotate))
            {
                if (isStandable == null || isStandable(c)) { point = c; return true; }
            }
            point = default;
            return false;
        }
    }
}
