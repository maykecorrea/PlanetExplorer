using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// SPEED (t504u) — atributo do personagem que controla 3 ritmos ao mesmo tempo:
    ///   • Fluxo de Movimento ............ +1%   de velocidade de movimento por ponto
    ///   • Sintonia Arcana (Estudo Arcano) +1,5% de velocidade de aprendizado (horas de Academia e JP de magias/habilidades)
    ///   • Ritmo de Colheita &amp; Mineração +2%   de velocidade de mineração e produção da fazenda (plantio e criação)
    ///
    /// Tetos (documentados, aplicados aqui e exibidos no modal):
    ///   • Movimento: +30% (30 pts) — acima disso a passada do clip passaria do limite de playback
    ///     (HeroAnimationController.MaxGaitPlayback 1,75) mesmo com troca para Sprint, e os pés patinariam.
    ///   • Estudo Arcano: +60% (40 pts).
    ///   • Coleta &amp; Fazenda: +80% (40 pts) — mantém a economia HARDCORE da mina/fazenda.
    /// Pontos acima do teto continuam salvos (para respec/futuros itens), mas não somam mais naquele ritmo.
    /// Só usa os pontos investidos ACIMA da base (10), igual aos outros atributos (Darma, Sabedoria...).
    /// </summary>
    public static class SpeedStatRules
    {
        public const float MovementPercentPerPoint = 1.0f;
        public const float ArcaneStudyPercentPerPoint = 1.5f;
        public const float HarvestPercentPerPoint = 2.0f;

        public const float MovementMaxBonusPercent = 30f;
        public const float ArcaneStudyMaxBonusPercent = 60f;
        public const float HarvestMaxBonusPercent = 80f;

        /// <summary>Total de pontos que enche as 3 barras (o maior teto em pontos).</summary>
        public const int PointsToFillAllBars = 40;

        public static float MovementBonusPercent(int investedPoints) =>
            Math.Min(MovementMaxBonusPercent, Math.Max(0, investedPoints) * MovementPercentPerPoint);

        public static float ArcaneStudyBonusPercent(int investedPoints) =>
            Math.Min(ArcaneStudyMaxBonusPercent, Math.Max(0, investedPoints) * ArcaneStudyPercentPerPoint);

        public static float HarvestBonusPercent(int investedPoints) =>
            Math.Min(HarvestMaxBonusPercent, Math.Max(0, investedPoints) * HarvestPercentPerPoint);

        public static float MovementMultiplier(int investedPoints) => 1f + MovementBonusPercent(investedPoints) / 100f;
        public static float ArcaneStudyMultiplier(int investedPoints) => 1f + ArcaneStudyBonusPercent(investedPoints) / 100f;
        public static float HarvestMultiplier(int investedPoints) => 1f + HarvestBonusPercent(investedPoints) / 100f;

        /// <summary>Fração 0..1 de cada barra orgânica do modal (bônus atual / teto).</summary>
        public static float MovementFill(int investedPoints) => MovementBonusPercent(investedPoints) / MovementMaxBonusPercent;
        public static float ArcaneStudyFill(int investedPoints) => ArcaneStudyBonusPercent(investedPoints) / ArcaneStudyMaxBonusPercent;
        public static float HarvestFill(int investedPoints) => HarvestBonusPercent(investedPoints) / HarvestMaxBonusPercent;

        public static bool IsMovementCapped(int investedPoints) => MovementBonusPercent(investedPoints) >= MovementMaxBonusPercent - 0.001f;
        public static bool IsArcaneStudyCapped(int investedPoints) => ArcaneStudyBonusPercent(investedPoints) >= ArcaneStudyMaxBonusPercent - 0.001f;
        public static bool IsHarvestCapped(int investedPoints) => HarvestBonusPercent(investedPoints) >= HarvestMaxBonusPercent - 0.001f;

        /// <summary>JP ganho com o bônus de Estudo Arcano (arredonda para o inteiro mais próximo; nunca reduz).</summary>
        public static int ApplyArcaneStudyToJp(int jp, float arcaneMultiplier)
        {
            if (jp <= 0) return jp;
            float m = Math.Max(1f, arcaneMultiplier);
            return Math.Max(jp, (int)Math.Round(jp * m, MidpointRounding.AwayFromZero));
        }

        /// <summary>Escala uma produção inteira (mina diária, criação) pelo ritmo de Coleta, sem nunca cair abaixo do valor base.</summary>
        public static int ScaleYield(int baseAmount, float harvestMultiplier)
        {
            if (baseAmount <= 0) return baseAmount;
            float m = Math.Max(1f, harvestMultiplier);
            return Math.Max(baseAmount, (int)Math.Round(baseAmount * m, MidpointRounding.AwayFromZero));
        }

        /// <summary>Ritmo do líder (herói = PlayerSquad[0]) — o atributo é do personagem principal.</summary>
        public static float LeaderHarvestMultiplier(System.Collections.Generic.IList<CombatUnitState> squad) =>
            squad != null && squad.Count > 0 && squad[0] != null ? squad[0].SpeedHarvestMultiplier : 1f;

        public static float LeaderMovementMultiplier(System.Collections.Generic.IList<CombatUnitState> squad) =>
            squad != null && squad.Count > 0 && squad[0] != null ? squad[0].SpeedMovementMultiplier : 1f;
    }
}
