using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Perfil individual de progressão de afinidade de um mercador NPC.
    /// Todos compartilham o teto máximo de desconto (-20% no Nv. 5) para impedir arbitragem.
    /// </summary>
    public sealed class MerchantAffinityProfile
    {
        public readonly string ProfileId;
        public readonly float BuyXpPerSovereign;
        public readonly float[] LevelThresholds;
        public readonly float SellXpPerTransactionCap;
        public readonly float SellXpDailyCap;
        public readonly float FavoriteCategoryXpMultiplier;
        public readonly Func<ItemCategory, bool> FavoriteCategoryMatch;
        public readonly bool AllowsHostileOffset;
        public readonly string SpecialtyLabelPt;
        public readonly string SpecialtyLabelEn;

        public MerchantAffinityProfile(
            string profileId,
            float buyXpPerSovereign,
            float[] levelThresholds,
            float sellXpPerTransactionCap,
            float sellXpDailyCap,
            float favoriteCategoryXpMultiplier,
            Func<ItemCategory, bool> favoriteCategoryMatch,
            bool allowsHostileOffset,
            string specialtyLabelPt,
            string specialtyLabelEn)
        {
            ProfileId = string.IsNullOrEmpty(profileId) ? "merchant_default" : profileId;
            BuyXpPerSovereign = buyXpPerSovereign > 0f ? buyXpPerSovereign : MerchantAffinityRules.BuyXpPerSovereign;
            LevelThresholds = (levelThresholds != null && levelThresholds.Length >= 5)
                ? (float[])levelThresholds.Clone()
                : (float[])MerchantAffinityRules.LevelThresholds.Clone();
            SellXpPerTransactionCap = sellXpPerTransactionCap > 0f
                ? sellXpPerTransactionCap
                : MerchantAffinityRules.SellXpPerTransactionCap;
            SellXpDailyCap = sellXpDailyCap > 0f
                ? sellXpDailyCap
                : MerchantAffinityRules.SellXpDailyCap;
            FavoriteCategoryXpMultiplier = favoriteCategoryXpMultiplier > 0f ? favoriteCategoryXpMultiplier : 1.0f;
            FavoriteCategoryMatch = favoriteCategoryMatch;
            AllowsHostileOffset = allowsHostileOffset;
            SpecialtyLabelPt = specialtyLabelPt ?? "Comércio Geral";
            SpecialtyLabelEn = specialtyLabelEn ?? "General Trade";
        }

        public bool IsFavoriteCategory(ItemCategory category) =>
            FavoriteCategoryMatch != null && FavoriteCategoryMatch(category);
    }

    /// <summary>
    /// Regras (números oficiais) da Afinidade do Mercador. Ver docs/MERCHANT_AFFINITY.md.
    /// - COMPRAR é a fonte principal: 0,05 XP por Soberano gasto (50 Sob. = 2,5 XP) no perfil padrão.
    /// - VENDER dá só uma pitada, proporcional ao TIER do item vendido, com retorno decrescente por
    ///   unidade na mesma transação, teto por transação e teto diário — vender sucata em massa não farma.
    /// - Cada mercador possui seu próprio perfil independente (limiares, tetos e especialidade).
    /// </summary>
    public static class MerchantAffinityRules
    {
        /// <summary>XP de afinidade por Soberano GASTO em compras (padrão).</summary>
        public const float BuyXpPerSovereign = 0.05f;

        /// <summary>XP total acumulado necessário para cada nível 1..5 (índice 0 = Nv.1, padrão).</summary>
        public static readonly float[] LevelThresholds = { 0f, 100f, 400f, 1200f, 3000f };

        /// <summary>Cada unidade extra vendida na MESMA transação vale 85% da anterior.</summary>
        public const float SellUnitDecay = 0.85f;

        /// <summary>Teto de XP que uma única transação de venda (inclusive VENDER SUCATA) pode render (padrão).</summary>
        public const float SellXpPerTransactionCap = 1.0f;

        /// <summary>Teto de XP de venda por dia (dia real UTC) por mercador (padrão).</summary>
        public const float SellXpDailyCap = 4.0f;

        public const float MaxAffinityXp = 1000000f;

        private static bool IsApothecaryFavoriteCategory(ItemCategory category) =>
            category == ItemCategory.Consumable || category == ItemCategory.Food;

        private static bool IsGearAndMaterialFavoriteCategory(ItemCategory category) =>
            category == ItemCategory.Equipment
            || category == ItemCategory.Ore
            || category == ItemCategory.MonsterDrop
            || category == ItemCategory.AnimalProduct;

        private static readonly MerchantAffinityProfile DefaultProfile = new MerchantAffinityProfile(
            profileId: "merchant_default",
            buyXpPerSovereign: BuyXpPerSovereign,
            levelThresholds: LevelThresholds,
            sellXpPerTransactionCap: SellXpPerTransactionCap,
            sellXpDailyCap: SellXpDailyCap,
            favoriteCategoryXpMultiplier: 1.0f,
            favoriteCategoryMatch: null,
            allowsHostileOffset: false,
            specialtyLabelPt: "Comércio Geral",
            specialtyLabelEn: "General Trade");

        private static readonly MerchantAffinityProfile KoorDwarfProfile = new MerchantAffinityProfile(
            profileId: "npc_koor_dwarf_merchant",
            buyXpPerSovereign: 0.05f,
            levelThresholds: new[] { 0f, 100f, 400f, 1200f, 3000f },
            sellXpPerTransactionCap: 1.0f,
            sellXpDailyCap: 4.0f,
            favoriteCategoryXpMultiplier: 1.0f,
            favoriteCategoryMatch: null,
            allowsHostileOffset: true,
            specialtyLabelPt: "Forja e Expedição",
            specialtyLabelEn: "Forge & Expedition");

        private static readonly MerchantAffinityProfile ApothecaryProfile = new MerchantAffinityProfile(
            profileId: "aurea_cosmic_apothecary",
            buyXpPerSovereign: 0.06f,
            levelThresholds: new[] { 0f, 80f, 300f, 900f, 2200f },
            sellXpPerTransactionCap: 1.25f,
            sellXpDailyCap: 5.0f,
            favoriteCategoryXpMultiplier: 1.50f,
            favoriteCategoryMatch: IsApothecaryFavoriteCategory,
            allowsHostileOffset: false,
            specialtyLabelPt: "Poções e Elixires",
            specialtyLabelEn: "Potions & Elixirs");

        private static readonly MerchantAffinityProfile GrandEmporiumProfile = new MerchantAffinityProfile(
            profileId: "aurea_grand_emporium",
            buyXpPerSovereign: 0.04f,
            levelThresholds: new[] { 0f, 150f, 550f, 1500f, 3600f },
            sellXpPerTransactionCap: 1.0f,
            sellXpDailyCap: 4.0f,
            favoriteCategoryXpMultiplier: 1.25f,
            favoriteCategoryMatch: IsGearAndMaterialFavoriteCategory,
            allowsHostileOffset: false,
            specialtyLabelPt: "Equipamentos e Minérios",
            specialtyLabelEn: "Gear & Ores");

        private static readonly MerchantAffinityProfile AetherForgeProfile = new MerchantAffinityProfile(
            profileId: "aurea_aether_forge",
            buyXpPerSovereign: 0.05f,
            levelThresholds: new[] { 0f, 120f, 450f, 1300f, 3200f },
            sellXpPerTransactionCap: 1.15f,
            sellXpDailyCap: 4.5f,
            favoriteCategoryXpMultiplier: 1.35f,
            favoriteCategoryMatch: IsGearAndMaterialFavoriteCategory,
            allowsHostileOffset: false,
            specialtyLabelPt: "Armas, Gemas e Forja",
            specialtyLabelEn: "Weapons, Gems & Forge");

        /// <summary>Resolve o perfil independente de afinidade para o <paramref name="npcId"/> informado.</summary>
        public static MerchantAffinityProfile ResolveProfileForNpc(string npcId)
        {
            if (string.IsNullOrWhiteSpace(npcId)) return DefaultProfile;
            string key = npcId.Trim();
            if (string.Equals(key, "npc_koor_dwarf_merchant", StringComparison.OrdinalIgnoreCase))
                return KoorDwarfProfile;
            if (string.Equals(key, "aurea_cosmic_apothecary", StringComparison.OrdinalIgnoreCase))
                return ApothecaryProfile;
            if (string.Equals(key, "aurea_grand_emporium", StringComparison.OrdinalIgnoreCase))
                return GrandEmporiumProfile;
            if (string.Equals(key, "aurea_aether_forge", StringComparison.OrdinalIgnoreCase))
                return AetherForgeProfile;
            return DefaultProfile;
        }

        /// <summary>Calcula o nível-base (1..5) para o XP acumulado usando o perfil do mercador.</summary>
        public static int ComputeLevelForXp(float xp, MerchantAffinityProfile profile)
        {
            float[] thresholds = (profile != null && profile.LevelThresholds != null && profile.LevelThresholds.Length > 0)
                ? profile.LevelThresholds
                : LevelThresholds;
            int lv = 1;
            for (int i = 1; i < thresholds.Length; i++)
            {
                if (xp >= thresholds[i]) lv = i + 1;
            }
            return lv;
        }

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

        /// <summary>XP de compra usando o perfil do mercador e bônus de categoria favorita (quando informada).</summary>
        public static float ComputeBuyAffinityXp(int sovereignsSpent, MerchantAffinityProfile profile, ItemCategory? category = null)
        {
            if (sovereignsSpent <= 0) return 0f;
            if (profile == null) return ComputeBuyXp(sovereignsSpent);
            float rate = profile.BuyXpPerSovereign;
            if (category.HasValue && profile.IsFavoriteCategory(category.Value))
                rate *= profile.FavoriteCategoryXpMultiplier;
            return Round(sovereignsSpent * rate);
        }

        /// <summary>
        /// XP de UMA transação de venda. Unidades de maior tier contam primeiro, cada unidade seguinte vale
        /// <see cref="SellUnitDecay"/> da anterior e o total é limitado a <see cref="SellXpPerTransactionCap"/>.
        /// </summary>
        public static float ComputeSellTransactionXp(IList<KeyValuePair<EquipmentRarityTier, int>> lines)
        {
            return ComputeSellBatchAffinityXp(lines, null, null);
        }

        /// <summary>
        /// XP de UMA transação de venda usando o teto e multiplicador de categoria favorita do perfil do mercador.
        /// </summary>
        public static float ComputeSellBatchAffinityXp(
            IList<KeyValuePair<EquipmentRarityTier, int>> lines,
            MerchantAffinityProfile profile,
            ItemCategory? category = null)
        {
            if (lines == null || lines.Count == 0) return 0f;
            float txCap = profile != null ? profile.SellXpPerTransactionCap : SellXpPerTransactionCap;
            float mult = (profile != null && category.HasValue && profile.IsFavoriteCategory(category.Value))
                ? profile.FavoriteCategoryXpMultiplier
                : 1.0f;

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
            total *= mult;
            if (total > txCap) total = txCap;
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
