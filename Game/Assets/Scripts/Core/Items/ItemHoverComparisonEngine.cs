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

    public enum ItemComparisonType
    {
        None = 0,
        Better = 1,
        Worse = 2,
        Equal = 3
    }

    public enum InventoryComparisonFilter
    {
        All = 0,
        Better = 1,
        Equal = 2,
        Worse = 3
    }

    public struct InventoryComparisonCounts
    {
        public int EquipTotal;
        public int Better;
        public int Equal;
        public int Worse;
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
        public ItemComparisonType ComparisonType;
        public bool IsExactStatMatch;

        public readonly List<ItemStatDiffLine> StatLines = new List<ItemStatDiffLine>();
        public ArmorSetCandidatePreview SetPreview;
    }

    /// <summary>
    /// Motor puro e determinístico de Comparação de Item no Hover na Grade 10×8 do Inventário:
    /// compara qualquer equipamento sob o cursor contra o item atualmente equipado no slot do herói,
    /// retornando deltas exatos (Melhor verde ▲ / Pior vermelho ▼ / Igual âmbar =), passivas e valor de venda em Soberanos.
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

            bool isZeroSpaceProtected = candidate.IsHistorical || HistoricalItemRules.IsPet(candidate);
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
                TotalWeightKg = isZeroSpaceProtected ? 0f : Math.Max(0f, candidate.Weight) * qty,
                SellPriceSovereigns = (candidate.CanSell && !isZeroSpaceProtected)
                    ? Math.Max(1, (int)Math.Round(candidate.BasePrice * 0.25f))
                    : 0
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
                report.ComparisonType = ItemComparisonType.None;
                report.IsExactStatMatch = false;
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
            string cleanEquippedId = string.IsNullOrWhiteSpace(equippedId) ? string.Empty : equippedId.Trim();
            ItemDefinition equippedDef = !string.IsNullOrEmpty(cleanEquippedId)
                ? (ItemCatalog.Get(cleanEquippedId) ?? ItemCatalog.Get(cleanEquippedId.ToLowerInvariant()))
                : null;
            report.EquippedItemId = equippedDef != null ? equippedDef.Id : cleanEquippedId;
            report.HasEquippedItem = equippedDef != null;
            report.EquippedName = equippedDef != null ? equippedDef.Name : "— Vazio —";
            report.EquippedTier = equippedDef != null ? equippedDef.RarityTier : EquipmentRarityTier.Normal;

            // Compara todos os atributos relevantes (escalonando Armas Únicas Tier 6 conforme nível do portador)
            int holderLevel = unit != null ? unit.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
            AddIntStat(report, "ATQ",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusAtk, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusAtk ?? 0, holderLevel),    weight: 2.2f);
            AddIntStat(report, "MAG",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusMag, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusMag ?? 0, holderLevel),    weight: 2.2f);
            AddIntStat(report, "DEF",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusDef, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusDef ?? 0, holderLevel),    weight: 1.8f);
            AddIntStat(report, "DEF.M",  UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusMDef, holderLevel),   UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusMDef ?? 0, holderLevel),   weight: 1.6f);
            AddIntStat(report, "HP",     UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusMaxHp, holderLevel),  UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusMaxHp ?? 0, holderLevel),  weight: 0.4f);
            AddIntStat(report, "MP",     UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusMaxMp, holderLevel),  UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusMaxMp ?? 0, holderLevel),  weight: 0.5f);
            AddIntStat(report, "VEL",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusSpeed, holderLevel),  UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusSpeed ?? 0, holderLevel),  weight: 2.5f);
            AddIntStat(report, "FOR",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusStr, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusStr ?? 0, holderLevel),    weight: 1.5f);
            AddIntStat(report, "INT",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusInt, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusInt ?? 0, holderLevel),    weight: 1.5f);
            AddIntStat(report, "DES",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusDex, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusDex ?? 0, holderLevel),    weight: 1.5f);
            AddIntStat(report, "VIT",    UniqueWeaponScalingSystem.ScaleIntBonus(candidate, candidate.BonusSta, holderLevel),    UniqueWeaponScalingSystem.ScaleIntBonus(equippedDef, equippedDef?.BonusSta ?? 0, holderLevel),    weight: 1.5f);
            AddPctStat(report, "CRÍT",        UniqueWeaponScalingSystem.ScaleFloatBonus(candidate, candidate.BonusCritChance, holderLevel),             UniqueWeaponScalingSystem.ScaleFloatBonus(equippedDef, equippedDef?.BonusCritChance ?? 0f, holderLevel),             weight: 1.8f);
            AddPctStat(report, "VEL.ATQ",     UniqueWeaponScalingSystem.ScaleFloatBonus(candidate, candidate.BonusAttackSpeedPercent, holderLevel),     UniqueWeaponScalingSystem.ScaleFloatBonus(equippedDef, equippedDef?.BonusAttackSpeedPercent ?? 0f, holderLevel),     weight: 1.8f);
            AddPctStat(report, "Res.Elem",    UniqueWeaponScalingSystem.ScaleFloatBonus(candidate, candidate.BonusElementalResistPercent, holderLevel), UniqueWeaponScalingSystem.ScaleFloatBonus(equippedDef, equippedDef?.BonusElementalResistPercent ?? 0f, holderLevel), weight: 1.4f);
            AddPctStat(report, "Res.Efeitos", UniqueWeaponScalingSystem.ScaleFloatBonus(candidate, candidate.BonusDebuffResistPercent, holderLevel),    UniqueWeaponScalingSystem.ScaleFloatBonus(equippedDef, equippedDef?.BonusDebuffResistPercent ?? 0f, holderLevel),    weight: 1.2f);
            AddPctStat(report, "Habilidade+", candidate.BoostedSkillPowerBonusPercent, equippedDef?.BoostedSkillPowerBonusPercent ?? 0f, weight: 1.6f);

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
                report.IsExactStatMatch = false;
                report.ComparisonType = report.NetScoreDelta > 0.5f
                    ? ItemComparisonType.Better
                    : (report.NetScoreDelta < -0.5f ? ItemComparisonType.Worse : ItemComparisonType.Equal);
            }
            else if (report.NetScoreDelta > 0.5f)
            {
                report.Verdict = ItemComparisonVerdict.Upgrade;
                report.VerdictLabel = "▲ MELHORIA EM RELAÇÃO AO EQUIPADO";
                report.IsExactStatMatch = false;
                report.ComparisonType = ItemComparisonType.Better;
            }
            else if (report.NetScoreDelta < -0.5f)
            {
                report.Verdict = ItemComparisonVerdict.Downgrade;
                report.VerdictLabel = "▼ INFERIOR AO EQUIPADO ATUAL";
                report.IsExactStatMatch = false;
                report.ComparisonType = ItemComparisonType.Worse;
            }
            else
            {
                report.Verdict = ItemComparisonVerdict.Sidegrade;
                report.IsExactStatMatch = ComputeIsExactStatMatch(report);
                report.VerdictLabel = report.IsExactStatMatch
                    ? "= IGUAL AO EQUIPADO ATUAL"
                    : "= IGUAL / TROCA TÁTICA";
                report.ComparisonType = ItemComparisonType.Equal;
            }

            return report;
        }

        /// <summary>
        /// Classifica um equipamento nos 3 tipos de comparação em relação ao item atualmente equipado
        /// (<see cref="ItemComparisonType.Better"/>, <see cref="ItemComparisonType.Worse"/> ou
        /// <see cref="ItemComparisonType.Equal"/>), ou <see cref="ItemComparisonType.None"/> para não-equipáveis/mochilas.
        /// Usa exatamente a mesma regra de <see cref="BuildComparison"/> e seleção de espaço de equipar rápido 1H.
        /// </summary>
        public static ItemComparisonType ResolveInventoryComparisonType(
            ItemDefinition candidate,
            CombatUnitState unit,
            EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            if (candidate == null || unit == null || candidate.Category != ItemCategory.Equipment)
                return ItemComparisonType.None;
            if (candidate.EquipSlot == EquipmentSlot.None || candidate.EquipSlot == EquipmentSlot.Backpack)
                return ItemComparisonType.None;

            EquipmentSlot effectiveCompareSlot = forcedCompareSlot;
            if (effectiveCompareSlot == EquipmentSlot.None && EquipmentManager.IsOneHandWeapon(candidate))
                effectiveCompareSlot = EquipmentManager.ResolveQuickEquipTargetSlot(unit, candidate);

            var report = BuildComparison(candidate, unit, 1, effectiveCompareSlot);
            if (report == null || !report.IsEquippable)
                return ItemComparisonType.None;

            return report.ComparisonType;
        }

        /// <summary>
        /// Direção da seta sutil exibida sobre a miniatura 2D de um equipamento na bolsa/gaveta:
        /// Verde (Upgrade) quando melhora o herói (incluindo espaço vazio com atributos positivos),
        /// Vermelho (Downgrade) quando piora, e Neutral (sem seta de upgrade/downgrade) para não-equipáveis ou equivalentes.
        /// Usa exatamente a mesma regra de <see cref="ResolveInventoryComparisonType"/>.
        /// </summary>
        public static ItemStatComparisonDirection ResolveInventoryArrowDirection(
            ItemDefinition candidate,
            CombatUnitState unit,
            EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            switch (ResolveInventoryComparisonType(candidate, unit, forcedCompareSlot))
            {
                case ItemComparisonType.Better:
                    return ItemStatComparisonDirection.Upgrade;
                case ItemComparisonType.Worse:
                    return ItemStatComparisonDirection.Downgrade;
                default:
                    return ItemStatComparisonDirection.Neutral;
            }
        }

        /// <summary>
        /// Verifica se um item corresponde ao filtro de comparação ativo na bolsa (<see cref="InventoryComparisonFilter"/>).
        /// </summary>
        public static bool MatchesComparisonFilter(
            ItemDefinition candidate,
            CombatUnitState unit,
            InventoryComparisonFilter filter,
            EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            if (filter == InventoryComparisonFilter.All)
                return true;

            ItemComparisonType type = ResolveInventoryComparisonType(candidate, unit, forcedCompareSlot);
            switch (filter)
            {
                case InventoryComparisonFilter.Better:
                    return type == ItemComparisonType.Better;
                case InventoryComparisonFilter.Equal:
                    return type == ItemComparisonType.Equal;
                case InventoryComparisonFilter.Worse:
                    return type == ItemComparisonType.Worse;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Conta os equipamentos válidos (não-fazenda e não-históricos) na grade da bolsa por tipo de comparação
        /// (<see cref="ItemComparisonType.Better"/>, <see cref="ItemComparisonType.Equal"/> e <see cref="ItemComparisonType.Worse"/>).
        /// </summary>
        public static InventoryComparisonCounts CountBagComparisonTypes(InventorySystem inv, CombatUnitState unit)
        {
            var counts = new InventoryComparisonCounts();
            if (inv == null || unit == null || inv.GridPlacements == null)
                return counts;

            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (p == null || p.Quantity <= 0 || string.IsNullOrWhiteSpace(p.ItemId)) continue;

                string cleanId = p.ItemId.Trim();
                var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
                if (def == null) continue;
                if (InventorySystem.IsFarmItem(def) || InventorySystem.IsHistoricalItem(def) || HistoricalItemRules.IsPet(def)) continue;

                ItemComparisonType type = ResolveInventoryComparisonType(def, unit);
                if (type == ItemComparisonType.None) continue;

                counts.EquipTotal++;
                switch (type)
                {
                    case ItemComparisonType.Better:
                        counts.Better++;
                        break;
                    case ItemComparisonType.Equal:
                        counts.Equal++;
                        break;
                    case ItemComparisonType.Worse:
                        counts.Worse++;
                        break;
                }
            }

            return counts;
        }

        private static bool ComputeIsExactStatMatch(ItemHoverComparisonReport report)
        {
            if (report == null || !report.HasEquippedItem || report.Verdict != ItemComparisonVerdict.Sidegrade)
                return false;
            if (Math.Abs(report.NetScoreDelta) >= 0.01f)
                return false;

            for (int i = 0; i < report.StatLines.Count; i++)
            {
                var line = report.StatLines[i];
                if (line != null && Math.Abs(line.Delta) >= 0.01f)
                    return false;
            }
            return true;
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
