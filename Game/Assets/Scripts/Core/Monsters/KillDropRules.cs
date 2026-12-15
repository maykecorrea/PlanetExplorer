using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regra pura (sem UnityEngine) e ÚNICA de drop por abate: TODO personagem do jogador que mata (herói, parceiro, aliado como
    /// Valerius Korr, companheiros) gera drop. A chance final de cada item é a taxa BASE do monstro (tabela da espécie, patente e
    /// nível) multiplicada pela Sorte de QUEM MATOU (<see cref="CombatUnitState.DropLuckMultiplier"/> = 1 + Darma × 0,1% / 100).
    /// Abates sem autor conhecido (veneno/queimadura, controle mental, chefe por cérebro) caem para o líder do esquadrão.
    /// Todos os pontos de abate em tempo real (Khar-Dûn, Vael-Mora) passam por <see cref="Roll"/>.
    /// </summary>
    public static class KillDropRules
    {
        public const float MinLuckMultiplier = 1f;   // Sorte só soma: nunca reduz a taxa base
        public const float MaxLuckMultiplier = 3f;

        /// <summary>Qualquer unidade do time do jogador que mata gera drop; sem autor (null) vale o líder.</summary>
        public static bool CanGenerateDrops(CombatUnitState killer) => killer == null || killer.IsPlayerTeam;

        /// <summary>Quem recebe o crédito do abate: o autor se for do jogador; senão o líder do esquadrão (pode ser nulo).</summary>
        public static CombatUnitState ResolveCredited(CombatUnitState killer, CombatUnitState leader)
            => killer != null && killer.IsPlayerTeam ? killer : leader;

        /// <summary>Multiplicador de Sorte de quem matou (≥ 1). Sem unidade conhecida = 1.</summary>
        public static float ResolveLuckMultiplier(CombatUnitState killer, CombatUnitState leader)
        {
            var credited = ResolveCredited(killer, leader);
            float luck = credited != null ? credited.DropLuckMultiplier : 1f;
            if (float.IsNaN(luck) || float.IsInfinity(luck)) luck = 1f;
            return Math.Max(MinLuckMultiplier, Math.Min(MaxLuckMultiplier, luck));
        }

        /// <summary>Multiplicador final aplicado à taxa base: Sorte × patente (Soldado 1,0 / General 1,85 / Único 2,5), limitado a 0,25–4.</summary>
        public static float ComputeChanceMultiplier(float luckMultiplier, MonsterCombatRank rank)
            => Math.Max(0.25f, Math.Min(4.0f, luckMultiplier * MonsterBestiaryCodex.GetRankDropChanceMultiplier(rank)));

        /// <summary>Chance efetiva (0..1) de um item: taxa base × (Sorte × patente).</summary>
        public static double EffectiveChance(float baseChance, float luckMultiplier, MonsterCombatRank rank)
            => Math.Min(1.0, Math.Max(0.0, baseChance) * ComputeChanceMultiplier(luckMultiplier, rank));

        /// <summary>Ponto único de rolagem de drop de um abate em tempo real.</summary>
        public static List<RolledDropResult> Roll(
            string speciesId, Random rng, CombatUnitState killer, CombatUnitState leader, int monsterLevel, MonsterCombatRank? rank)
        {
            if (!CanGenerateDrops(killer)) return new List<RolledDropResult>();
            float luck = ResolveLuckMultiplier(killer, leader);
            return MonsterBestiaryCodex.RollMonsterDrops(speciesId, rng, luck, monsterLevel, rank);
        }
    }
}
