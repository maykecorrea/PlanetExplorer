using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Regras (números oficiais) da Afinidade do Mercador. Ver docs/MERCHANT_AFFINITY.md.
    /// - COMPRAR é a fonte principal: 0,05 XP por Soberano gasto (50 Sob. = 2,5 XP).
    /// - VENDER dá só uma pitada, proporcional ao TIER do item vendido, com retorno decrescente por
    ///   unidade na mesma transação, teto por transação e teto diário — vender sucata em massa não farma.
    /// - Os níveis agora exigem um grind de verdade: Nv.2 = 100 XP (≈2.000 Sob. em compras).
    /// </summary>
    public static class MerchantAffinityRules
    {
        /// <summary>XP de afinidade por Soberano GASTO em compras.</summary>
        public const float BuyXpPerSovereign = 0.05f;

        /// <summary>XP total acumulado necessário para cada nível 1..5 (índice 0 = Nv.1).</summary>
        public static readonly float[] LevelThresholds = { 0f, 100f, 400f, 1200f, 3000f };

        /// <summary>Cada unidade extra vendida na MESMA transação vale 85% da anterior.</summary>
        public const float SellUnitDecay = 0.85f;

        /// <summary>Teto de XP que uma única transação de venda (inclusive VENDER SUCATA) pode render.</summary>
        public const float SellXpPerTransactionCap = 1.0f;

        /// <summary>Teto de XP de venda por dia (dia real UTC) por mercador.</summary>
        public const float SellXpDailyCap = 4.0f;

        public const float MaxAffinityXp = 1000000f;

        /// <summary>XP de venda por UNIDADE, por tier. Normal=Comum. Únicos não são vendáveis (0).</summary>
        public static float SellXpForRarity(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return 0.15f;
                case EquipmentRarityTier.Epic: return 0.30f;
                case EquipmentRarityTier.Legendary: return 0.60f;
                case EquipmentRarityTier.UltraLegendary: return 1.00f;
                case EquipmentRarityTier.Unique:
                case EquipmentRarityTier.BossUnique: return 0f;
                default: return 0.03f;
            }
        }

        public static float ComputeBuyXp(int sovereignsSpent)
        {
            if (sovereignsSpent <= 0) return 0f;
            return Round(sovereignsSpent * BuyXpPerSovereign);
        }

        /// <summary>
        /// XP de UMA transação de venda. Unidades de maior tier contam primeiro, cada unidade seguinte vale
        /// <see cref="SellUnitDecay"/> da anterior e o total é limitado a <see cref="SellXpPerTransactionCap"/>.
        /// </summary>
        public static float ComputeSellTransactionXp(IList<KeyValuePair<EquipmentRarityTier, int>> lines)
        {
            if (lines == null || lines.Count == 0) return 0f;
            var sorted = new List<KeyValuePair<EquipmentRarityTier, int>>(lines);
            sorted.Sort((a, b) => SellXpForRarity(b.Key).CompareTo(SellXpForRarity(a.Key)));

            double total = 0.0;
            double weight = 1.0;
            for (int i = 0; i < sorted.Count; i++)
            {
                int qty = sorted[i].Value;
                float unit = SellXpForRarity(sorted[i].Key);
                if (qty <= 0 || unit <= 0f) continue;
                double decayPow = Math.Pow(SellUnitDecay, qty);
                total += unit * weight * (1.0 - decayPow) / (1.0 - SellUnitDecay);
                weight *= decayPow;
            }
            if (total > SellXpPerTransactionCap) total = SellXpPerTransactionCap;
            return Round((float)total);
        }

        /// <summary>Dia real (UTC) como inteiro, usado para zerar o teto diário de XP de venda.</summary>
        public static int CurrentDayKey() => (int)(DateTime.UtcNow.Date - new DateTime(2020, 1, 1)).TotalDays;

        public static float Round(float v) => (float)Math.Round(v, 3);

        /// <summary>"12,4" (PT/BR) ou "12.4" (EN): 1 casa decimal, sem depender da cultura do sistema.</summary>
        public static string FormatXp(float xp, bool portuguese)
        {
            if (xp < 0f) xp = 0f;
            long tenths = (long)Math.Floor(xp * 10f + 0.0001f);
            long whole = tenths / 10;
            long dec = tenths % 10;
            string w = ShopLayoutMath.FormatAmount((int)Math.Min(int.MaxValue, whole), portuguese);
            return w + (portuguese ? "," : ".") + dec;
        }
    }
}
