using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    public enum ItemStatComparisonDirection
    {
        Neutral = 0,
        Upgrade = 1,   // Verde (▲ +X)
        Downgrade = 2  // Vermelho (▼ -X)
    }

    public enum ItemComparisonVerdict
    {
        NotEquippable = 0,
        EmptySlotEquip = 1,
        Upgrade = 2,
        Downgrade = 3,
        Sidegrade = 4
    }

    public sealed class ItemStatDiffLine
    {
        public string StatLabel;
        public float CandidateValue;
        public float EquippedValue;
        public float Delta;
        public bool IsPercent;
        public ItemStatComparisonDirection Direction;
        public string FormattedText;
    }

    public sealed class ItemHoverComparisonReport
    {
        public string CandidateItemId;
        public string CandidateName;
        public EquipmentRarityTier CandidateTier;
        public EquipmentSlot TargetSlot;
        public string TargetSlotDisplayName;
        public bool IsEquippable;

        public string EquippedItemId;
        public string EquippedName;
        public EquipmentRarityTier EquippedTier;
        public bool HasEquippedItem;

        public float TotalWeightKg;
        public int SellPriceSovereigns;
        public string PassiveOrEffectNote;
        public float NetScoreDelta;
        public ItemComparisonVerdict Verdict;
        public string VerdictLabel;

        public readonly List<ItemStatDiffLine> StatLines = new List<ItemStatDiffLine>();
        public ArmorSetCandidatePreview SetPreview;
    }

    /// <summary>
    /// Motor puro e determinístico de Comparação de Item no Hover na Grade 10×8 do Inventário:
    /// compara qualquer equipamento sob o cursor contra o item atualmente equipado no slot do herói,
    /// retornando deltas exatos (Upgrade verde ▲ / Downgrade vermelho ▼), passivas e valor de venda em Soberanos.
    /// </summary>
    public static class ItemHoverComparisonEngine
    {
        public static ItemHoverComparisonReport BuildComparison(
            ItemDefinition candidate,
            CombatUnitState unit,
            int stackQuantity = 1,
            EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            if (candidate == null) return null;
            int qty = Math.Max(1, stackQuantity);

            var report = new ItemHoverComparisonReport
            {
                CandidateItemId = candidate.Id,
                CandidateName = string.IsNullOrEmpty(candidate.Name) ? candidate.Id : candidate.Name,
                CandidateTier = candidate.RarityTier,
                TargetSlot = candidate.EquipSlot,
                TargetSlotDisplayName = candidate.EquipSlot != EquipmentSlot.None
                    ? EquipmentManager.GetSlotDisplayName(candidate.EquipSlot)
                    : GetCategoryDisplayNamePtBr(candidate),
                IsEquippable = candidate.EquipSlot != EquipmentSlot.None && candidate.EquipSlot != EquipmentSlot.Backpack,
                TotalWeightKg = (candidate.IsHistorical || HistoricalItemRules.IsPet(candidate)) ? 0f : Math.Max(0f, candidate.Weight) * qty,
                SellPriceSovereigns = candidate.CanSell ? Math.Max(1, (int)Math.Round(candidate.BasePrice * 0.25f)) : 0
            };

            // Nota de efeito / passiva
            if (!string.IsNullOrEmpty(candidate.UniqueArmorAbilityName))
                report.PassiveOrEffectNote = $"✦ Passiva Única: {candidate.UniqueArmorAbilityName}";
            else if (!string.IsNullOrEmpty(candidate.BoostedSkillId) && candidate.BoostedSkillPowerBonusPercent > 0f)
                report.PassiveOrEffectNote = $"✦ Potencializa a habilidade '{candidate.BoostedSkillId}' (+{(int)Math.Round(candidate.BoostedSkillPowerBonusPercent * 100f)}%)";
            else if (!string.IsNullOrEmpty(candidate.Description))
                report.PassiveOrEffectNote = candidate.Description;
            else if (candidate.HealHp > 0 || candidate.RestoreMp > 0)
                report.PassiveOrEffectNote = $"Recupera {(candidate.HealHp > 0 ? $"+{candidate.HealHp} HP " : "")}{(candidate.RestoreMp > 0 ? $"+{candidate.RestoreMp} MP" : "")}".Trim();

            if (!report.IsEquippable)
            {
                report.Verdict = ItemComparisonVerdict.NotEquippable;
                report.VerdictLabel = candidate.IsHistorical
                    ? "ITEM HISTÓRICO · 0 KG · 0 ESPAÇOS"
                    : (candidate.IsMedicalSupply || PotionBuffSystem.IsBuffPotion(candidate.Id)
                        ? "CONSUMÍVEL (CLIQUE DIREITO OU 2× PARA DETALHES)"
                        : "ITEM / RECURSO NA BOLSA");
                return report;
            }

            // Descobre o item atualmente equipado no slot correspondente (respeitando Mão Esquerda quando explícito)
            EquipmentSlot compareSlot = forcedCompareSlot != EquipmentSlot.None
                ? forcedCompareSlot
                : ResolveBestCompareSlot(candidate.EquipSlot, unit);
            report.TargetSlot = compareSlot;
            report.TargetSlotDisplayName = EquipmentManager.GetSlotDisplayName(compareSlot);

            string equippedId = unit != null ? EquipmentManager.GetEquippedItemId(unit, compareSlot) : null;
            ItemDefinition equippedDef = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;
            report.EquippedItemId = equippedId ?? "";
            report.HasEquippedItem = equippedDef != null;
            report.EquippedName = equippedDef != null ? equippedDef.Name : "— Vazio —";
            report.EquippedTier = equippedDef != null ? equippedDef.RarityTier : EquipmentRarityTier.Normal;

            // Compara todos os atributos relevantes
            AddIntStat(report, "ATQ",   candidate.BonusAtk,   equippedDef?.BonusAtk ?? 0,   weight: 2.2f);
            AddIntStat(report, "MAG",   candidate.BonusMag,   equippedDef?.BonusMag ?? 0,   weight: 2.2f);
            AddIntStat(report, "DEF",   candidate.BonusDef,   equippedDef?.BonusDef ?? 0,   weight: 1.8f);
            AddIntStat(report, "DEF.M",  candidate.BonusMDef,  equippedDef?.BonusMDef ?? 0,  weight: 1.6f);
            AddIntStat(report, "HP",    candidate.BonusMaxHp, equippedDef?.BonusMaxHp ?? 0, weight: 0.4f);
            AddIntStat(report, "MP",    candidate.BonusMaxMp, equippedDef?.BonusMaxMp ?? 0, weight: 0.5f);
            AddIntStat(report, "VEL",   candidate.BonusSpeed, equippedDef?.BonusSpeed ?? 0, weight: 2.5f);
            AddIntStat(report, "FOR",   candidate.BonusStr,   equippedDef?.BonusStr ?? 0,   weight: 1.5f);
            AddIntStat(report, "INT",   candidate.BonusInt,   equippedDef?.BonusInt ?? 0,   weight: 1.5f);
            AddIntStat(report, "DES",   candidate.BonusDex,   equippedDef?.BonusDex ?? 0,   weight: 1.5f);
            AddIntStat(report, "VIT",   candidate.BonusSta,   equippedDef?.BonusSta ?? 0,   weight: 1.5f);
            AddPctStat(report, "CRÍT",      candidate.BonusCritChance,             equippedDef?.BonusCritChance ?? 0f,             weight: 1.8f);
            AddPctStat(report, "VEL.ATQ",      candidate.BonusAttackSpeedPercent,     equippedDef?.BonusAttackSpeedPercent ?? 0f,     weight: 1.8f);
            AddPctStat(report, "Res.Elem",  candidate.BonusElementalResistPercent, equippedDef?.BonusElementalResistPercent ?? 0f, weight: 1.4f);
            AddPctStat(report, "Res.Efeitos",candidate.BonusDebuffResistPercent,    equippedDef?.BonusDebuffResistPercent ?? 0f,    weight: 1.2f);
            AddPctStat(report, "Habilidade+",    candidate.BoostedSkillPowerBonusPercent, equippedDef?.BoostedSkillPowerBonusPercent ?? 0f, weight: 1.6f);

            // Preview do Conjunto de Armadura (2p / 3p / 5p) + impacto real no score líquido de comparação
            report.SetPreview = ArmorSetEvaluator.BuildCandidatePreview(unit, candidate);
            if (report.SetPreview != null && unit != null && !report.SetPreview.IsAlreadyEquipped)
            {
                var setDelta = ArmorSetEvaluator.ComputeProjectedBonusDelta(unit, candidate);
                report.NetScoreDelta += setDelta.BonusAtk * 2.2f
                    + setDelta.BonusMag * 2.2f
                    + setDelta.BonusDef * 1.8f
                    + setDelta.BonusMaxHp * 0.4f
                    + setDelta.BonusMaxMp * 0.5f
                    + setDelta.BonusSpeed * 2.5f
                    + setDelta.BonusCritChance * 100f * 1.8f
                    + setDelta.BonusAttackSpeedPercent * 100f * 1.8f
                    + setDelta.BonusElementalResistPercent * 100f * 1.4f
                    + setDelta.BonusDebuffResistPercent * 100f * 1.2f;
            }

            if (!report.HasEquippedItem)
            {
                report.Verdict = ItemComparisonVerdict.EmptySlotEquip;
                report.VerdictLabel = "✦ ESPAÇO VAZIO — PRONTO PARA EQUIPAR";
            }
            else if (report.NetScoreDelta > 0.5f)
            {
                report.Verdict = ItemComparisonVerdict.Upgrade;
                report.VerdictLabel = "▲ MELHORIA EM RELAÇÃO AO EQUIPADO";
            }
            else if (report.NetScoreDelta < -0.5f)
            {
                report.Verdict = ItemComparisonVerdict.Downgrade;
                report.VerdictLabel = "▼ INFERIOR AO EQUIPADO ATUAL";
            }
            else
            {
                report.Verdict = ItemComparisonVerdict.Sidegrade;
                report.VerdictLabel = "◆ EQUIVALENTE / TROCA TÁTICA";
            }

            return report;
        }

        /// <summary>
        /// Direção da seta sutil exibida sobre a miniatura 2D de um equipamento na bolsa/gaveta:
        /// Verde (Upgrade) quando melhora o herói (incluindo espaço vazio com atributos positivos),
        /// Vermelho (Downgrade) quando piora, e Neutral (sem seta) para não-equipáveis ou equivalentes.
        /// Usa exatamente a mesma regra de <see cref="BuildComparison"/> e do hover tooltip.
        /// </summary>
        public static ItemStatComparisonDirection ResolveInventoryArrowDirection(
            ItemDefinition candidate,
            CombatUnitState unit,
            EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            if (candidate == null || unit == null || candidate.Category != ItemCategory.Equipment)
                return ItemStatComparisonDirection.Neutral;
            if (candidate.EquipSlot == EquipmentSlot.None || candidate.EquipSlot == EquipmentSlot.Backpack)
                return ItemStatComparisonDirection.Neutral;

            EquipmentSlot effectiveCompareSlot = forcedCompareSlot;
            if (effectiveCompareSlot == EquipmentSlot.None && EquipmentManager.IsOneHandWeapon(candidate))
                effectiveCompareSlot = EquipmentManager.ResolveQuickEquipTargetSlot(unit, candidate);

            var report = BuildComparison(candidate, unit, 1, effectiveCompareSlot);
            if (report == null || !report.IsEquippable)
                return ItemStatComparisonDirection.Neutral;

            switch (report.Verdict)
            {
                case ItemComparisonVerdict.Upgrade:
                    return ItemStatComparisonDirection.Upgrade;
                case ItemComparisonVerdict.Downgrade:
                    return ItemStatComparisonDirection.Downgrade;
                case ItemComparisonVerdict.EmptySlotEquip:
                    if (report.NetScoreDelta > 0.5f) return ItemStatComparisonDirection.Upgrade;
                    if (report.NetScoreDelta < -0.5f) return ItemStatComparisonDirection.Downgrade;
                    return ItemStatComparisonDirection.Neutral;
                default:
                    return ItemStatComparisonDirection.Neutral;
            }
        }

        public static string GetCategoryDisplayNamePtBr(ItemDefinition def)
        {
            if (def == null) return "Recurso";
            if (string.Equals(def.Id, "item_fertilizer", StringComparison.OrdinalIgnoreCase))
                return "Insumo Agrícola";
            if (string.Equals(def.Id, "item_medkit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(def.Id, "item_animal_feed", StringComparison.OrdinalIgnoreCase))
                return "Insumo Pecuário";
            if (string.Equals(def.Id, "item_warp_fuel", StringComparison.OrdinalIgnoreCase))
                return "Combustível de Nave";
            return GetCategoryDisplayNamePtBr(def.Category);
        }

        private static string GetCategoryDisplayNamePtBr(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Seed:          return "Semente";
                case ItemCategory.Crop:          return "Colheita";
                case ItemCategory.AnimalProduct: return "Produto Animal";
                case ItemCategory.Ore:           return "Minério";
                case ItemCategory.MonsterDrop:   return "Espólio de Monstro";
                case ItemCategory.Consumable:    return "Consumível";
                case ItemCategory.Equipment:     return "Equipamento";
                case ItemCategory.ShipPart:      return "Componente de Nave";
                case ItemCategory.Food:          return "Alimento";
                default:                         return "Recurso";
            }
        }

        private static EquipmentSlot ResolveBestCompareSlot(EquipmentSlot slot, CombatUnitState unit)
        {
            if (unit == null) return slot;
            if (slot == EquipmentSlot.Ring || slot == EquipmentSlot.Ring2)
            {
                string r1 = EquipmentManager.GetEquippedItemId(unit, EquipmentSlot.Ring);
                string r2 = EquipmentManager.GetEquippedItemId(unit, EquipmentSlot.Ring2);
                if (string.IsNullOrEmpty(r1)) return EquipmentSlot.Ring;
                if (string.IsNullOrEmpty(r2)) return EquipmentSlot.Ring2;
                return EquipmentSlot.Ring;
            }
            return slot;
        }

        private static void AddIntStat(ItemHoverComparisonReport report, string label, int cand, int eq, float weight)
        {
            if (cand == 0 && eq == 0) return;
            int delta = cand - eq;
            report.NetScoreDelta += delta * weight;
            var dir = delta > 0 ? ItemStatComparisonDirection.Upgrade
                    : (delta < 0 ? ItemStatComparisonDirection.Downgrade : ItemStatComparisonDirection.Neutral);
            string diffTag = delta > 0 ? $"(▲ +{delta})" : (delta < 0 ? $"(▼ {delta})" : "(=)");
            report.StatLines.Add(new ItemStatDiffLine
            {
                StatLabel = label,
                CandidateValue = cand,
                EquippedValue = eq,
                Delta = delta,
                IsPercent = false,
                Direction = dir,
                FormattedText = $"{label}: {(cand >= 0 ? "+" : "")}{cand}  {diffTag}"
            });
        }

        private static void AddPctStat(ItemHoverComparisonReport report, string label, float candRatio, float eqRatio, float weight)
        {
            int candPct = (int)Math.Round(candRatio * 100f);
            int eqPct = (int)Math.Round(eqRatio * 100f);
            if (candPct == 0 && eqPct == 0) return;
            int delta = candPct - eqPct;
            report.NetScoreDelta += delta * weight;
            var dir = delta > 0 ? ItemStatComparisonDirection.Upgrade
                    : (delta < 0 ? ItemStatComparisonDirection.Downgrade : ItemStatComparisonDirection.Neutral);
            string diffTag = delta > 0 ? $"(▲ +{delta}%)" : (delta < 0 ? $"(▼ {delta}%)" : "(=)");
            report.StatLines.Add(new ItemStatDiffLine
            {
                StatLabel = label,
                CandidateValue = candPct,
                EquippedValue = eqPct,
                Delta = delta,
                IsPercent = true,
                Direction = dir,
                FormattedText = $"{label}: +{candPct}%  {diffTag}"
            });
        }
    }
}
