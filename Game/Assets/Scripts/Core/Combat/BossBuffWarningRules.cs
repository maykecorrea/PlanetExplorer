using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Estado consolidado de uma categoria de poção/elixir de buff no aviso pré-chefe.
    /// </summary>
    public sealed class BossBuffCategorySlotState
    {
        public PotionBuffCategory Category { get; set; }
        public bool IsActive { get; set; }
        public bool IsOptionalProgression { get; set; }
        public float ActiveRemainingSeconds { get; set; }
        public string ActiveItemId { get; set; }
        public string ActiveItemName { get; set; }
        public string ActiveEffectSummary { get; set; }
        public string BestOwnedItemId { get; set; }
        public int BestOwnedCount { get; set; }
        public string BestOwnedName { get; set; }
        public string BestOwnedEffectSummary { get; set; }
        public string BestOwnedIconPath { get; set; }
        public bool IsBlockedByFullResource { get; set; }

        public bool CanDrinkBestOwned =>
            !IsActive && !IsBlockedByFullResource && !string.IsNullOrEmpty(BestOwnedItemId) && BestOwnedCount > 0;
    }

    /// <summary>
    /// Melhor comida sólida ou bebida de bônus de combate encontrada no inventário para reforçar a luta contra o chefe.
    /// </summary>
    public sealed class BossBuffConsumableBonus
    {
        public string ItemId { get; set; }
        public string DisplayName { get; set; }
        public string EffectSummary { get; set; }
        public string IconPath { get; set; }
        public int Count { get; set; }
        public bool IsDrink { get; set; }
        public bool IsAlreadyActive { get; set; }
        public float ActiveRemainingSeconds { get; set; }
    }

    /// <summary>
    /// Snapshot completo da preparação de buffs (10 categorias de poções + melhor comida/bebida) de uma unidade.
    /// </summary>
    public sealed class BossBuffPreparationSnapshot
    {
        public int ActivePotionBuffCount { get; set; }
        public int TotalCategories { get; set; }
        public int ReadyCombatBuffCount { get; set; }
        public int TotalOwnedBuffPotions { get; set; }
        public List<BossBuffCategorySlotState> Categories { get; set; } = new List<BossBuffCategorySlotState>();
        public List<string> RecommendedBatchDrinkIds { get; set; } = new List<string>();
        public BossBuffConsumableBonus BestSolidFood { get; set; }
        public BossBuffConsumableBonus BestDrink { get; set; }
        public bool HasAnyOwnedBuffPotion { get; set; }
    }

    /// <summary>
    /// Regras puras (zero UnityEngine, zero emojis/glifos proibidos) para avaliação, priorização,
    /// bloqueio de disparo e formatação de cronômetro do modal de preparação com buffs pré-chefe.
    /// </summary>
    public static class BossBuffWarningRules
    {
        /// <summary>Todas as 10 categorias oficiais de buff/regeneração (valores 1..10) em ordem lógica de combate.</summary>
        public static readonly PotionBuffCategory[] AllBuffCategories =
        {
            PotionBuffCategory.CosmicElixir,
            PotionBuffCategory.OffensivePhysical,
            PotionBuffCategory.OffensiveMagical,
            PotionBuffCategory.DefensiveGuard,
            PotionBuffCategory.PrecisionCritical,
            PotionBuffCategory.AgilityHaste,
            PotionBuffCategory.VitalityRegen,
            PotionBuffCategory.ManaRegen,
            PotionBuffCategory.StatusImmunity,
            PotionBuffCategory.ProgressionAndLoot
        };

        public static bool IsOptionalProgressionCategory(PotionBuffCategory category)
        {
            return category == PotionBuffCategory.ProgressionAndLoot;
        }

        /// <summary>
        /// Pontuação de prioridade dentro da mesma categoria para escolher a melhor poção possuída.
        /// Retorna -1 para itens excluídos (`pot_oblivion`, `pot_ct`) ou sem duração de buff/regen.
        /// </summary>
        public static int GetPotionPriorityScore(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return -1;

            string id = itemId.Trim().ToLowerInvariant();
            if (id == "pot_oblivion" || id == "pot_ct")
                return -1;

            switch (id)
            {
                case "pot_supreme_anu": return 1000;

                // VitalityRegen: Soro Fênix > Soro Bio-Regenerativo > Poções de Vida T6..T1
                case "pot_phoenix_serum": return 950;
                case "pot_vital_regen": return 880;
                case "pot_heal_t6": return 760;
                case "pot_heal_t5": return 750;
                case "pot_heal_t4": return 740;
                case "pot_heal_t3": return 730;
                case "pot_heal_high": return 725;
                case "pot_heal_t2": return 720;
                case "pot_heal":
                case "pot_heal_t1": return 710;

                // DefensiveGuard: Aegis Duplo > Espelho de Fase > Pele de Titânio
                case "pot_aegis_t2": return 920;
                case "pot_reflect_veil": return 860;
                case "pot_iron_t1": return 800;

                // OffensivePhysical / OffensiveMagical: T2 > T1
                case "pot_fury_t2": return 900;
                case "pot_fury_t1": return 800;
                case "pot_arcane_t2": return 900;
                case "pot_arcane_t1": return 800;

                // StatusImmunity / PrecisionCritical / AgilityHaste
                case "pot_panacea": return 850;
                case "pot_crit_t1": return 800;
                case "pot_haste_t1": return 800;

                // ManaRegen: Estelar [Rara] > Inicial
                case "pot_mana_rare": return 820;
                case "pot_mana":
                case "pot_mana_t1": return 710;

                // ProgressionAndLoot (opcional no lote automático)
                case "pot_xp_boost": return 620;
                case "pot_crystal_luck": return 610;
            }

            var buffDef = PotionBuffSystem.Get(id);
            if (buffDef != null)
                return 500 + buffDef.Tier * 50;

            var healSpec = CombatEarlyGameBalanceSystem.GetHealingPotionSpec(id);
            if (healSpec != null)
                return 600 + healSpec.Tier * 20;

            var manaSpec = CombatEarlyGameBalanceSystem.GetManaPotionSpec(id);
            if (manaSpec != null)
                return 600 + manaSpec.Tier * 20;

            return -1;
        }

        public static BossBuffPreparationSnapshot BuildSnapshot(
            CombatUnitState unit,
            MedicalBackpackState backpack,
            InventorySystem inventory)
        {
            return BuildSnapshot(unit, backpack, inventory, LocalizationCatalog.ActiveLanguage, requireMedicalBackpackOnly: false);
        }

        public static BossBuffPreparationSnapshot BuildSnapshot(
            CombatUnitState unit,
            MedicalBackpackState backpack,
            InventorySystem inventory,
            GameLanguage lang)
        {
            return BuildSnapshot(unit, backpack, inventory, lang, requireMedicalBackpackOnly: false);
        }

        public static BossBuffPreparationSnapshot BuildSnapshot(
            CombatUnitState unit,
            MedicalBackpackState backpack,
            InventorySystem inventory,
            GameLanguage lang,
            bool requireMedicalBackpackOnly)
        {
            var snapshot = new BossBuffPreparationSnapshot
            {
                TotalCategories = AllBuffCategories.Length
            };

            // 1. Consolidar contagem na Mochila Médica e Inventário (em expedição, itens médicos não-buff só usam Mochila Médica).
            var backpackCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            AccumulateStorageCounts(backpackCounts, backpack != null ? backpack.StoredItems : null);

            var ownedCounts = new Dictionary<string, int>(backpackCounts, StringComparer.OrdinalIgnoreCase);
            AccumulateStorageCounts(ownedCounts, inventory != null ? inventory.Stacks : null);

            // 2. Mapear melhor poção possuída por categoria e total geral de poções de buff/regen.
            var bestByCategory = new Dictionary<PotionBuffCategory, BestPotionCandidate>();
            int totalOwnedPotions = 0;

            foreach (var kv in ownedCounts)
            {
                if (kv.Value <= 0) continue;

                var cat = PotionBuffSystem.ResolvePotionCategory(kv.Key);
                if (cat == PotionBuffCategory.None) continue;

                int score = GetPotionPriorityScore(kv.Key);
                if (score < 0) continue;

                int usableCount = (requireMedicalBackpackOnly && !PotionBuffSystem.IsBuffPotion(kv.Key))
                    ? (backpackCounts.TryGetValue(kv.Key, out int bpCount) ? bpCount : 0)
                    : kv.Value;

                if (usableCount <= 0) continue;

                totalOwnedPotions += usableCount;

                if (!bestByCategory.TryGetValue(cat, out var current)
                    || score > current.Score
                    || (score == current.Score && usableCount > current.Count))
                {
                    bestByCategory[cat] = new BestPotionCandidate
                    {
                        ItemId = kv.Key,
                        Count = usableCount,
                        Score = score
                    };
                }
            }

            snapshot.TotalOwnedBuffPotions = totalOwnedPotions;
            snapshot.HasAnyOwnedBuffPotion = totalOwnedPotions > 0;

            // 3. Montar os 10 slots de categoria respeitando travas ativas reais (VitalityRegen, ManaRegen, etc.).
            int activeCount = 0;
            int readyCombatCount = 0;

            for (int i = 0; i < AllBuffCategories.Length; i++)
            {
                var cat = AllBuffCategories[i];
                bool isOptional = IsOptionalProgressionCategory(cat);
                var activeBuff = FindLongestActiveBuff(unit, cat);

                var slot = new BossBuffCategorySlotState
                {
                    Category = cat,
                    IsOptionalProgression = isOptional,
                    IsActive = activeBuff != null,
                    ActiveRemainingSeconds = activeBuff != null ? activeBuff.RemainingSeconds : 0f,
                    ActiveItemId = activeBuff != null ? activeBuff.PotionId : null,
                    ActiveItemName = activeBuff != null
                        ? ResolveLocalizedItemName(activeBuff.PotionId, activeBuff.Name, lang)
                        : string.Empty,
                    ActiveEffectSummary = activeBuff != null
                        ? BuildPotionEffectSummary(activeBuff.PotionId, lang)
                        : string.Empty
                };

                if (bestByCategory.TryGetValue(cat, out var best))
                {
                    var itemDef = ItemCatalog.Get(best.ItemId);
                    slot.BestOwnedItemId = itemDef != null ? itemDef.Id : best.ItemId;
                    slot.BestOwnedCount = best.Count;
                    slot.BestOwnedName = ResolveLocalizedItemName(slot.BestOwnedItemId, itemDef != null ? itemDef.Name : best.ItemId, lang);
                    slot.BestOwnedEffectSummary = BuildPotionEffectSummary(slot.BestOwnedItemId, lang);
                    slot.BestOwnedIconPath = itemDef != null
                        ? itemDef.GetThumbnailResourcePath()
                        : ("Textures/UI/Items/" + slot.BestOwnedItemId);
                    slot.IsBlockedByFullResource = IsMedicalRegenBlockedByFullResource(unit, slot.BestOwnedItemId);
                }

                if (slot.IsActive)
                    activeCount++;

                if (slot.CanDrinkBestOwned && !isOptional)
                {
                    readyCombatCount++;
                    snapshot.RecommendedBatchDrinkIds.Add(slot.BestOwnedItemId);
                }

                snapshot.Categories.Add(slot);
            }

            snapshot.ActivePotionBuffCount = activeCount;
            snapshot.ReadyCombatBuffCount = readyCombatCount;

            // 4. Selecionar melhor comida sólida e melhor bebida de combate presentes no inventário.
            var invCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            AccumulateStorageCounts(invCounts, inventory != null ? inventory.Stacks : null);
            snapshot.BestSolidFood = PickBestFoodOrDrink(unit, invCounts, isDrink: false, lang);
            snapshot.BestDrink = PickBestFoodOrDrink(unit, invCounts, isDrink: true, lang);

            return snapshot;
        }

        private static bool IsMedicalRegenBlockedByFullResource(CombatUnitState unit, string itemId)
        {
            if (unit == null || string.IsNullOrWhiteSpace(itemId))
                return false;

            if (PotionBuffSystem.IsBuffPotion(itemId))
                return false;

            var healSpec = CombatEarlyGameBalanceSystem.GetHealingPotionSpec(itemId);
            if (healSpec != null)
            {
                if (unit.CanBeRevived)
                    return false;
                bool needHp = unit.CurrentHp < unit.MaxHp;
                bool needMp = healSpec.ManaPercentPerSecond > 0f && unit.CurrentMp < unit.MaxMp;
                return !needHp && !needMp;
            }

            var manaSpec = CombatEarlyGameBalanceSystem.GetManaPotionSpec(itemId);
            if (manaSpec != null)
            {
                return unit.CurrentMp >= unit.MaxMp;
            }

            return false;
        }

        public static bool ShouldShowWarning(
            bool featureEnabled,
            bool hasShownForBoss,
            bool isBossDefeated,
            bool isModalBlocked,
            bool isCutsceneOrTutorialActive)
        {
            return featureEnabled
                && !hasShownForBoss
                && !isBossDefeated
                && !isModalBlocked
                && !isCutsceneOrTutorialActive;
        }

        public static bool ShouldAutoTriggerForTarget(
            bool isFinalBoss,
            bool isMiniBoss,
            bool isDilemmaWave)
        {
            return (isFinalBoss || isMiniBoss) && !isDilemmaWave;
        }

        /// <summary>Formata o tempo restante estritamente como "MM:SS".</summary>
        public static string FormatCountdown(float seconds)
        {
            if (seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds))
                return "00:00";

            int totalSec = Math.Max(0, (int)Math.Ceiling(seconds));
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"{mins:00}:{secs:00}";
        }

        private struct BestPotionCandidate
        {
            public string ItemId;
            public int Count;
            public int Score;
        }

        private static void AccumulateStorageCounts(Dictionary<string, int> target, List<ItemStack> stacks)
        {
            if (target == null || stacks == null) return;
            for (int i = 0; i < stacks.Count; i++)
            {
                var s = stacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId))
                    continue;

                string id = s.ItemId.Trim();
                if (target.TryGetValue(id, out int existing))
                {
                    long sum = (long)existing + s.Quantity;
                    target[id] = sum > int.MaxValue ? int.MaxValue : (int)sum;
                }
                else
                {
                    target[id] = s.Quantity;
                }
            }
        }

        private static ActivePotionBuff FindLongestActiveBuff(CombatUnitState unit, PotionBuffCategory category)
        {
            if (unit == null || unit.ActivePotionBuffs == null) return null;

            ActivePotionBuff best = null;
            for (int i = 0; i < unit.ActivePotionBuffs.Count; i++)
            {
                var b = unit.ActivePotionBuffs[i];
                if (b == null || b.Category != category || b.RemainingSeconds <= 0f)
                    continue;

                if (best == null || b.RemainingSeconds > best.RemainingSeconds)
                    best = b;
            }
            return best;
        }

        private static BossBuffConsumableBonus PickBestFoodOrDrink(
            CombatUnitState unit,
            Dictionary<string, int> invCounts,
            bool isDrink,
            GameLanguage lang)
        {
            if (invCounts == null || invCounts.Count == 0)
                return null;

            ItemDefinition bestDef = null;
            string bestId = null;
            int bestCount = 0;
            float bestScore = float.MinValue;

            foreach (var kv in invCounts)
            {
                if (kv.Value <= 0) continue;

                var def = ItemCatalog.Get(kv.Key);
                if (def == null || def.Category != ItemCategory.Food || def.IsDrink != isDrink)
                    continue;

                bool hasCombatBuff = HasCombatFoodBuff(def);
                bool hasTacticalDrinkPerk = isDrink && def.CtBoost > 0f;
                if (!hasCombatBuff && !hasTacticalDrinkPerk)
                    continue;

                float score = ScoreFoodOrDrink(def, hasCombatBuff);
                if (score > bestScore || (Math.Abs(score - bestScore) < 0.001f && kv.Value > bestCount))
                {
                    bestScore = score;
                    bestDef = def;
                    bestId = def.Id;
                    bestCount = kv.Value;
                }
            }

            if (bestDef == null)
                return null;

            bool isAlreadyActive = false;
            float remainingSeconds = 0f;

            if (unit != null && unit.ActiveFoodBuffs != null)
            {
                string familyId = ItemCatalog.GetBaseFoodFamilyId(bestId);
                for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
                {
                    var active = unit.ActiveFoodBuffs[i];
                    if (active == null || active.RemainingSeconds <= 0f || active.IsDrink != isDrink)
                        continue;

                    bool sameFamily = string.Equals(ItemCatalog.GetBaseFoodFamilyId(active.FoodId), familyId, StringComparison.OrdinalIgnoreCase);
                    bool sameSpecialChannel = bestDef.IsSpecialFood && active.IsSpecialFood;
                    if (!sameFamily && !sameSpecialChannel)
                        continue;

                    bool canUpgradeToSuperior = bestDef.IsSuperiorQuality && !ItemCatalog.IsSuperiorFoodId(active.FoodId);
                    if (!canUpgradeToSuperior)
                    {
                        isAlreadyActive = true;
                        if (active.RemainingSeconds > remainingSeconds)
                            remainingSeconds = active.RemainingSeconds;
                    }
                }
            }

            return new BossBuffConsumableBonus
            {
                ItemId = bestId,
                DisplayName = ResolveLocalizedItemName(bestId, bestDef.Name, lang),
                EffectSummary = BuildFoodEffectSummary(bestDef, lang),
                IconPath = bestDef.GetThumbnailResourcePath(),
                Count = bestCount,
                IsDrink = isDrink,
                IsAlreadyActive = isAlreadyActive,
                ActiveRemainingSeconds = remainingSeconds
            };
        }

        private static bool HasCombatFoodBuff(ItemDefinition def)
        {
            return def.BuffAtk > 0
                || def.BuffMag > 0
                || def.BuffDef > 0
                || def.BuffSpeed > 0
                || def.BuffMaxHp > 0
                || def.BuffMaxMp > 0
                || def.BuffCritChance > 0f
                || def.BuffHitChance > 0f;
        }

        private static float ScoreFoodOrDrink(ItemDefinition def, bool hasCombatBuff)
        {
            float score = 0f;
            if (hasCombatBuff) score += 10000f;
            if (def.IsSuperiorQuality || ItemCatalog.IsSuperiorFoodId(def.Id)) score += 2000f;
            if (def.IsSpecialFood) score += 1000f;

            score += (int)def.RarityTier * 50f;
            score += def.BuffAtk * 12f;
            score += def.BuffMag * 12f;
            score += def.BuffDef * 10f;
            score += def.BuffSpeed * 16f;
            score += def.BuffMaxHp * 1.2f;
            score += def.BuffMaxMp * 1.5f;
            score += def.BuffCritChance * 400f;
            score += def.BuffHitChance * 200f;
            score += def.CtBoost * 6f;
            score += def.HealHp * 0.5f;
            return score;
        }

        private static string ResolveLocalizedItemName(string itemId, string fallbackBrName, GameLanguage lang)
        {
            string baseName = !string.IsNullOrWhiteSpace(fallbackBrName)
                ? fallbackBrName
                : (ItemCatalog.Get(itemId)?.Name ?? itemId ?? string.Empty);

            if (lang == GameLanguage.BR || string.IsNullOrEmpty(baseName))
                return baseName;

            return LocalizationCatalog.TranslateText(baseName, lang);
        }

        private static string Pick(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return br;
            }
        }

        private static string BuildPotionEffectSummary(string itemId, GameLanguage lang)
        {
            const int MaxSummaryParts = 3;
            string atkLbl = Pick(lang, "ATQ", "ATQ", "ATK", "ATQ", "ANG", "攻击", "هجوم");
            string magLbl = Pick(lang, "MAG", "MAG", "MAG", "MAG", "MAG", "魔攻", "سحر");
            string defLbl = Pick(lang, "DEF", "DEF", "DEF", "DÉF", "VERT", "防御", "دفاع");
            string dmgLbl = Pick(lang, "Dano", "Dano", "DMG", "Dég.", "Schaden", "伤", "ضرر");
            string spdLbl = Pick(lang, "VEL", "VEL", "SPD", "VIT", "GES", "速度", "سرعة");
            string critLbl = Pick(lang, "Crít", "Crít", "Crit", "Crit.", "Krit.", "暴击", "حاسم");
            string critDmgLbl = Pick(lang, "Dano Crít", "Dano Crít", "Crit DMG", "Dég. Crit.", "Krit.-Schaden", "暴伤", "ضرر حاسم");
            string hpLbl = Pick(lang, "HP", "HP", "HP", "PV", "LP", "生命", "صحة");
            string mpLbl = Pick(lang, "MP", "MP", "MP", "PM", "MP", "魔力", "طاقة");
            string hpPerSecLbl = Pick(lang, "HP/s", "HP/s", "HP/s", "PV/s", "LP/s", "生命/秒", "صحة/ث");
            string mpPerSecLbl = Pick(lang, "MP/s", "MP/s", "MP/s", "PM/s", "MP/s", "魔力/秒", "طاقة/ث");
            string debuffImmunityLbl = Pick(
                lang,
                "Imune a Debuffs",
                "Imune a Debuffs",
                "Debuff Immunity",
                "Immunité aux malus",
                "Debuff-Immunität",
                "免疫负面状态",
                "مناعة ضد الإضعاف");
            string reviveLbl = Pick(
                lang,
                "Backup Vital / Revive",
                "Reserva Vital / Reviver",
                "Reraise / Revive",
                "Secours vital / Ranim.",
                "Wiederbel. / Schutz",
                "复生 / 应急备份",
                "إحياء / احتياط حيوي");
            string xpJpLbl = Pick(lang, "XP/JP", "XP/JP", "XP/JP", "EXP/JP", "EP/JP", "经验/JP", "خبرة/JP");
            string starDustLbl = Pick(
                lang,
                "Pó de Estrela",
                "Pó de Estrela",
                "Star Dust",
                "Poussière d'Étoile",
                "Sternenstaub",
                "星尘",
                "غبار النجوم");
            string sobLbl = Pick(lang, "SOB", "SOB", "SOB", "SOB", "SOB", "主权币", "سيادي");
            string secSuffix = Pick(lang, "s", "s", "s", "s", "s", "秒", "ث");

            var buffDef = PotionBuffSystem.Get(itemId);
            if (buffDef != null)
            {
                var parts = new List<string>(MaxSummaryParts);

                // Combina ATQ/MAG em um único bloco conciso para elixires supremos (ex.: pot_supreme_anu).
                bool combineAtkMagPct = buffDef.BonusAtkPercent > 0f
                    && buffDef.BonusMagPercent > 0f
                    && Math.Abs(buffDef.BonusAtkPercent - buffDef.BonusMagPercent) < 0.0001f
                    && buffDef.XpMultiplierBonus > 0f;

                if (combineAtkMagPct)
                {
                    parts.Add($"+{buffDef.BonusAtkPercent * 100f:0}% {atkLbl}/{magLbl}");
                    if (buffDef.BonusDefFlat > 0 && parts.Count < MaxSummaryParts)
                        parts.Add($"+{buffDef.BonusDefFlat} {defLbl}");
                    if (buffDef.XpMultiplierBonus > 0f && parts.Count < MaxSummaryParts)
                        parts.Add($"+{buffDef.XpMultiplierBonus * 100f:0}% {xpJpLbl}");
                    return string.Join(" · ", parts);
                }

                if (parts.Count < MaxSummaryParts && (buffDef.BonusAtkFlat > 0 || buffDef.BonusAtkPercent > 0f))
                {
                    parts.Add(buffDef.BonusAtkFlat > 0
                        ? $"+{buffDef.BonusAtkFlat} {atkLbl}{(buffDef.BonusAtkPercent > 0f ? $"/{buffDef.BonusAtkPercent * 100f:0}%" : "")}"
                        : $"+{buffDef.BonusAtkPercent * 100f:0}% {atkLbl}");
                }
                if (parts.Count < MaxSummaryParts && (buffDef.BonusMagFlat > 0 || buffDef.BonusMagPercent > 0f))
                {
                    parts.Add(buffDef.BonusMagFlat > 0
                        ? $"+{buffDef.BonusMagFlat} {magLbl}{(buffDef.BonusMagPercent > 0f ? $"/{buffDef.BonusMagPercent * 100f:0}%" : "")}"
                        : $"+{buffDef.BonusMagPercent * 100f:0}% {magLbl}");
                }
                if (parts.Count < MaxSummaryParts && (buffDef.BonusDefFlat > 0 || buffDef.DamageReductionPct > 0f))
                {
                    parts.Add(buffDef.BonusDefFlat > 0
                        ? $"+{buffDef.BonusDefFlat} {defLbl}{(buffDef.DamageReductionPct > 0f ? $"/-{buffDef.DamageReductionPct * 100f:0}% {dmgLbl}" : "")}"
                        : $"-{buffDef.DamageReductionPct * 100f:0}% {dmgLbl}");
                }
                if (parts.Count < MaxSummaryParts && (buffDef.BonusSpeedFlat > 0 || buffDef.BonusHastePct > 0f))
                {
                    parts.Add(buffDef.BonusSpeedFlat > 0
                        ? $"+{buffDef.BonusSpeedFlat} {spdLbl}{(buffDef.BonusHastePct > 0f ? $"/+{buffDef.BonusHastePct * 100f:0}% CT" : "")}"
                        : $"+{buffDef.BonusHastePct * 100f:0}% CT");
                }
                if (parts.Count < MaxSummaryParts && buffDef.BonusCritChance > 0f)
                    parts.Add($"+{buffDef.BonusCritChance * 100f:0}% {critLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.BonusCritDamage > 0f)
                    parts.Add($"+{buffDef.BonusCritDamage * 100f:0}% {critDmgLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.BonusMaxHp > 0)
                    parts.Add($"+{buffDef.BonusMaxHp} {hpLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.BonusMaxMp > 0)
                    parts.Add($"+{buffDef.BonusMaxMp} {mpLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.RegenHpPerSecond > 0f)
                    parts.Add($"+{buffDef.RegenHpPerSecond:0.#} {hpPerSecLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.GrantsDebuffImmunity)
                    parts.Add(debuffImmunityLbl);
                if (parts.Count < MaxSummaryParts && buffDef.CanReviveDowned)
                    parts.Add(reviveLbl);
                if (parts.Count < MaxSummaryParts && buffDef.XpMultiplierBonus > 0f)
                    parts.Add($"+{buffDef.XpMultiplierBonus * 100f:0}% {xpJpLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.CrystalDustMultiplierBonus > 0f)
                    parts.Add($"+{buffDef.CrystalDustMultiplierBonus * 100f:0}% {starDustLbl}");
                if (parts.Count < MaxSummaryParts && buffDef.GoldMultiplierBonus > 0f)
                    parts.Add($"+{buffDef.GoldMultiplierBonus * 100f:0}% {sobLbl}");

                return string.Join(" · ", parts);
            }

            var healSpec = CombatEarlyGameBalanceSystem.GetHealingPotionSpec(itemId);
            if (healSpec != null)
            {
                var parts = new List<string>(MaxSummaryParts)
                {
                    $"+{healSpec.HealPercentPerSecond * 100f:0.#}% {hpPerSecLbl}",
                    $"{healSpec.DurationSeconds:0}{secSuffix}"
                };
                if (healSpec.ManaPercentPerSecond > 0f && parts.Count < MaxSummaryParts)
                    parts.Add($"+{healSpec.ManaPercentPerSecond * 100f:0.#}% {mpPerSecLbl}");
                return string.Join(" · ", parts);
            }

            var manaSpec = CombatEarlyGameBalanceSystem.GetManaPotionSpec(itemId);
            if (manaSpec != null)
            {
                return $"+{manaSpec.ManaPercentPerSecond * 100f:0.#}% {mpPerSecLbl} · {manaSpec.DurationSeconds:0}{secSuffix}";
            }

            var itemDef = ItemCatalog.Get(itemId);
            if (itemDef == null || string.IsNullOrWhiteSpace(itemDef.Description))
                return string.Empty;

            return lang == GameLanguage.BR
                ? itemDef.Description
                : LocalizationCatalog.TranslateText(itemDef.Description, lang);
        }

        private static string BuildFoodEffectSummary(ItemDefinition def, GameLanguage lang)
        {
            if (def == null) return string.Empty;

            const int MaxFoodParts = 4;
            string atkLbl = Pick(lang, "ATQ", "ATQ", "ATK", "ATQ", "ANG", "攻击", "هجوم");
            string magLbl = Pick(lang, "MAG", "MAG", "MAG", "MAG", "MAG", "魔攻", "سحر");
            string defLbl = Pick(lang, "DEF", "DEF", "DEF", "DÉF", "VERT", "防御", "دفاع");
            string spdLbl = Pick(lang, "VEL", "VEL", "SPD", "VIT", "GES", "速度", "سرعة");
            string hpLbl = Pick(lang, "HP", "HP", "HP", "PV", "LP", "生命", "صحة");
            string mpLbl = Pick(lang, "MP", "MP", "MP", "PM", "MP", "魔力", "طاقة");
            string critLbl = Pick(lang, "Crít", "Crít", "Crit", "Crit.", "Krit.", "暴击", "حاسم");
            string hitLbl = Pick(lang, "Acerto", "Acerto", "Hit", "Préc.", "Treffer", "命中", "دقة");

            var parts = new List<string>(MaxFoodParts);
            if (parts.Count < MaxFoodParts && def.BuffAtk > 0) parts.Add($"+{def.BuffAtk} {atkLbl}");
            if (parts.Count < MaxFoodParts && def.BuffMag > 0) parts.Add($"+{def.BuffMag} {magLbl}");
            if (parts.Count < MaxFoodParts && def.BuffDef > 0) parts.Add($"+{def.BuffDef} {defLbl}");
            if (parts.Count < MaxFoodParts && def.BuffSpeed > 0) parts.Add($"+{def.BuffSpeed} {spdLbl}");
            if (parts.Count < MaxFoodParts && def.BuffMaxHp > 0) parts.Add($"+{def.BuffMaxHp} {hpLbl}");
            if (parts.Count < MaxFoodParts && def.BuffMaxMp > 0) parts.Add($"+{def.BuffMaxMp} {mpLbl}");
            if (parts.Count < MaxFoodParts && def.BuffCritChance > 0f) parts.Add($"+{(int)Math.Round(def.BuffCritChance * 100f)}% {critLbl}");
            if (parts.Count < MaxFoodParts && def.BuffHitChance > 0f) parts.Add($"+{(int)Math.Round(def.BuffHitChance * 100f)}% {hitLbl}");
            if (parts.Count < MaxFoodParts && def.CtBoost > 0f) parts.Add($"+{def.CtBoost:0}% CT");
            return string.Join(" · ", parts);
        }
    }
}
