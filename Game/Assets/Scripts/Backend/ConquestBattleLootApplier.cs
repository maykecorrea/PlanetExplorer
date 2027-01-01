using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Backend
{
    public sealed class ConquestLootApplySummary
    {
        public bool Applied;
        public int TotalLevelsGained;
        public int TotalXpAwarded;
        public int TotalJpAwarded;
        public int ItemsAdded;
        public int ItemsOverflowed;
        public List<string> LeveledUpUnitNames = new List<string>();
        public List<SquadLootItemEntry> GrantedEntries = new List<SquadLootItemEntry>();
    }

    /// <summary>
    /// Aplica de forma defensiva e deterministica as recompensas de XP/JP e itens de espolio
    /// de batalhas de Conquista Planetaria na sessao do jogador (sem alterar GameSession.cs).
    /// </summary>
    public static class ConquestBattleLootApplier
    {
        private const string FallbackRepeatSupplyItemId = "res_metals";
        private const string RepeatSourceTag = "repeat";
        private const int MaxCappedRepeatSupplyQty = 2;

        /// <summary>
        /// Compara em modo somente-leitura cada equipamento do bundle contra o heroi ativo/lider
        /// da equipe do jogador usando <see cref="ItemHoverComparisonEngine.BuildComparison"/>.
        /// Nunca modifica inventario ou atributos do esquadrao.
        /// </summary>
        public static Dictionary<string, ItemHoverComparisonReport> BuildPreviewComparisons(
            GameSession session,
            SquadMatchLootBundle bundle)
        {
            var result = new Dictionary<string, ItemHoverComparisonReport>(StringComparer.OrdinalIgnoreCase);
            if (session == null || bundle == null || bundle.Items == null || bundle.Items.Count == 0)
                return result;

            CombatUnitState leadHero = ResolveComparisonHero(session.PlayerSquad);
            if (leadHero == null)
                return result;

            for (int i = 0; i < bundle.Items.Count; i++)
            {
                SquadLootItemEntry entry = bundle.Items[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId))
                    continue;

                string rawId = entry.ItemId.Trim();
                if (result.ContainsKey(rawId))
                    continue;

                ItemDefinition def = ResolveItemDefinition(rawId);
                if (def == null
                    || def.Category != ItemCategory.Equipment
                    || def.EquipSlot == EquipmentSlot.None
                    || def.EquipSlot == EquipmentSlot.Backpack
                    || HistoricalItemRules.IsPet(def)
                    || HistoricalItemRules.IsHistorical(def))
                {
                    continue;
                }

                EquipmentSlot effectiveCompareSlot = EquipmentManager.IsOneHandWeapon(def)
                    ? EquipmentManager.ResolveQuickEquipTargetSlot(leadHero, def)
                    : EquipmentSlot.None;

                ItemHoverComparisonReport report = ItemHoverComparisonEngine.BuildComparison(
                    def,
                    leadHero,
                    Math.Max(1, entry.Quantity),
                    effectiveCompareSlot);

                if (report != null && report.IsEquippable)
                {
                    result[rawId] = report;
                }
            }

            return result;
        }

        /// <summary>
        /// Aplica XP, JP e itens elegiveis na mochila (com fallback para Correio de Transbordo).
        /// Bloqueia Draw, Surrender e Defeat suprimido, alem de reforcar anti-farm caso o
        /// chamador sinalize <paramref name="isRepeatSkirmish"/> em um bundle marcado como FirstClear.
        /// </summary>
        public static bool ApplyLootAndProgression(
            GameSession session,
            SquadMatchLootBundle bundle,
            bool isRepeatSkirmish,
            bool defeatSuppressed,
            out ConquestLootApplySummary summary,
            bool notifyStateChanged = false)
        {
            summary = new ConquestLootApplySummary();
            if (session == null || bundle == null)
                return false;

            if (bundle.Outcome == SquadMatchOutcomeKind.Draw
                || bundle.Outcome == SquadMatchOutcomeKind.Surrender)
            {
                return false;
            }

            if (bundle.Outcome == SquadMatchOutcomeKind.Defeat)
            {
                bool hasBundleSuppression = !string.IsNullOrEmpty(bundle.SuppressedReason)
                    && !string.Equals(bundle.SuppressedReason, SquadConquestLootCatalog.SuppressedNone, StringComparison.OrdinalIgnoreCase);
                if (defeatSuppressed || hasBundleSuppression)
                    return false;
            }

            // Protecao defensiva contra race condition: se o chamador confirmar repeticao de conquista
            // mas o bundle ainda vier marcado como primeira vitoria, aplica teto de 0.25x XP/JP e 1 item basico.
            bool applyRepeatRaceCap = bundle.Outcome == SquadMatchOutcomeKind.Victory
                && isRepeatSkirmish
                && bundle.IsFirstClear
                && !bundle.IsRepeatSkirmish
                && !bundle.IsSiegeDefense
                && !bundle.IsSkirmishOnly;

            int leadXp = Math.Max(0, bundle.HeroXpAwarded);
            int leadJp = Math.Max(0, bundle.HeroJpAwarded);
            if (applyRepeatRaceCap)
            {
                leadXp = ScaleRepeatQuarter(leadXp);
                leadJp = ScaleRepeatQuarter(leadJp);
            }

            bool awardedAnyProgression = ApplySquadExperience(session.PlayerSquad, leadXp, leadJp, summary);

            List<ItemGrantPlan> grantPlans = BuildItemGrantPlans(bundle.Items, applyRepeatRaceCap);
            bool processedAnyItem = false;
            if (grantPlans.Count > 0 && session.Inventory != null)
            {
                var candidates = new List<SpaceLootCandidate>(grantPlans.Count);
                for (int i = 0; i < grantPlans.Count; i++)
                {
                    candidates.Add(grantPlans[i].Candidate);
                }

                SpaceLootGrantResult grantResult = session.GrantSpaceLootDirectToBackpack(
                    candidates,
                    notifyStateChanged: false);

                if (grantResult != null)
                {
                    processedAnyItem = grantResult.TotalAddedToBackpack > 0 || grantResult.TotalRoutedToOverflow > 0;
                    summary.ItemsAdded = grantResult.TotalAddedToBackpack;
                    summary.ItemsOverflowed = grantResult.TotalRoutedToOverflow;
                    RecordGrantedItemCounts(grantPlans, grantResult, summary.GrantedEntries);
                }
            }

            summary.Applied = awardedAnyProgression || processedAnyItem;
            if (notifyStateChanged && summary.Applied)
            {
                session.NotifyStateChanged();
            }

            return summary.Applied;
        }

        /// <summary>
        /// Formata um aviso conciso (sem emojis ou glifos proibidos) resumindo XP/JP,
        /// subidas de nivel, itens adicionados a mochila e eventuais transbordos.
        /// </summary>
        public static string FormatLootSummaryToast(ConquestLootApplySummary summary, bool isPortuguese = true)
        {
            if (summary == null || !summary.Applied)
                return string.Empty;

            var parts = new List<string>(4);

            if (summary.TotalXpAwarded > 0 && summary.TotalJpAwarded > 0)
            {
                parts.Add($"+{summary.TotalXpAwarded} XP +{summary.TotalJpAwarded} JP");
            }
            else if (summary.TotalXpAwarded > 0)
            {
                parts.Add($"+{summary.TotalXpAwarded} XP");
            }
            else if (summary.TotalJpAwarded > 0)
            {
                parts.Add($"+{summary.TotalJpAwarded} JP");
            }

            if (summary.TotalLevelsGained > 0)
            {
                string levelPrefix = isPortuguese ? "NÍVEL" : "LEVEL";
                string namesSuffix = FormatLeveledNames(summary.LeveledUpUnitNames);
                parts.Add(string.IsNullOrEmpty(namesSuffix)
                    ? $"{levelPrefix} +{summary.TotalLevelsGained}"
                    : $"{levelPrefix} +{summary.TotalLevelsGained} ({namesSuffix})");
            }

            if (summary.ItemsAdded > 0 && summary.ItemsOverflowed > 0)
            {
                if (isPortuguese)
                {
                    string addedWord = summary.ItemsAdded == 1 ? "item" : "itens";
                    parts.Add($"{summary.ItemsAdded} {addedWord} na mochila, {summary.ItemsOverflowed} no Transbordo");
                }
                else
                {
                    string addedWord = summary.ItemsAdded == 1 ? "item" : "items";
                    parts.Add($"{summary.ItemsAdded} {addedWord} added, {summary.ItemsOverflowed} to Overflow");
                }
            }
            else if (summary.ItemsAdded > 0)
            {
                if (isPortuguese)
                {
                    string addedWord = summary.ItemsAdded == 1 ? "item" : "itens";
                    parts.Add($"{summary.ItemsAdded} {addedWord} na mochila");
                }
                else
                {
                    string addedWord = summary.ItemsAdded == 1 ? "item" : "items";
                    parts.Add($"{summary.ItemsAdded} {addedWord} added");
                }
            }
            else if (summary.ItemsOverflowed > 0)
            {
                if (isPortuguese)
                {
                    string ovWord = summary.ItemsOverflowed == 1 ? "item" : "itens";
                    parts.Add($"{summary.ItemsOverflowed} {ovWord} no Correio de Transbordo");
                }
                else
                {
                    string ovWord = summary.ItemsOverflowed == 1 ? "item" : "items";
                    parts.Add($"{summary.ItemsOverflowed} {ovWord} sent to Overflow Mailbox");
                }
            }

            return parts.Count > 0 ? string.Join(" | ", parts) : string.Empty;
        }

        private sealed class ItemGrantPlan
        {
            public SquadLootItemEntry OriginalEntry;
            public SquadLootItemEntry SummaryEntry;
            public SpaceLootCandidate Candidate;
        }

        private static bool ApplySquadExperience(
            List<CombatUnitState> squad,
            int leadXp,
            int leadJp,
            ConquestLootApplySummary summary)
        {
            if (squad == null || squad.Count == 0 || (leadXp <= 0 && leadJp <= 0))
                return false;

            CombatUnitState leadUnit = ResolveLeadAliveUnit(squad);
            if (leadUnit == null)
                return false;

            // O heroi lider recebe 100% do XP e JP (ExperienceSystem ja distribui spillover de 25% JP).
            // TotalXpAwarded/TotalJpAwarded refletem a recompensa do lider para evitar contagem dupla.
            var leadAward = ExperienceSystem.AwardExperience(leadUnit, leadXp, leadJp, squad);
            summary.TotalXpAwarded = leadAward.xpAwarded;
            summary.TotalJpAwarded = leadAward.jpAwarded;
            summary.TotalLevelsGained += leadAward.levelsGained;
            if (leadAward.levelsGained > 0)
                RecordLeveledUnitName(summary.LeveledUpUnitNames, leadUnit);

            int allyXp = leadXp > 0 ? Math.Max(1, leadXp / 2) : 0;
            if (allyXp > 0)
            {
                for (int i = 0; i < squad.Count; i++)
                {
                    CombatUnitState ally = squad[i];
                    if (ally == null || ReferenceEquals(ally, leadUnit) || !ally.IsAlive || !ally.IsPlayerTeam)
                        continue;
                    if (!string.IsNullOrEmpty(leadUnit.UnitId)
                        && string.Equals(ally.UnitId, leadUnit.UnitId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // 0 JP base nos aliados porque o spillover de AwardExperience do lider ja concedeu 25% JP.
                    var allyAward = ExperienceSystem.AwardExperience(ally, allyXp, 0, squad);
                    summary.TotalLevelsGained += allyAward.levelsGained;
                    if (allyAward.levelsGained > 0)
                        RecordLeveledUnitName(summary.LeveledUpUnitNames, ally);
                }
            }

            return leadAward.xpAwarded > 0 || leadAward.jpAwarded > 0 || summary.TotalLevelsGained > 0;
        }

        private static List<ItemGrantPlan> BuildItemGrantPlans(
            List<SquadLootItemEntry> items,
            bool applyRepeatRaceCap)
        {
            var plans = new List<ItemGrantPlan>();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] == null) continue;
                    items[i].AddedCount = 0;
                    items[i].OverflowedCount = 0;
                }
            }

            if (applyRepeatRaceCap)
            {
                SquadLootItemEntry chosenSource = null;
                ItemDefinition chosenDef = null;

                if (items != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        SquadLootItemEntry entry = items[i];
                        if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId) || entry.Quantity <= 0)
                            continue;

                        ItemDefinition def = ResolveItemDefinition(entry.ItemId.Trim());
                        if (!IsEligibleRewardItem(def) || def.Category == ItemCategory.Equipment)
                            continue;

                        chosenSource = entry;
                        chosenDef = def;
                        break;
                    }
                }

                if (chosenDef == null)
                {
                    ItemDefinition fallbackDef = ResolveItemDefinition(FallbackRepeatSupplyItemId);
                    if (!IsEligibleRewardItem(fallbackDef))
                        return plans;

                    chosenDef = fallbackDef;
                    chosenSource = null;
                }

                int cappedQty = chosenSource != null
                    ? Math.Max(1, Math.Min(MaxCappedRepeatSupplyQty, chosenSource.Quantity))
                    : 1;
                string canonicalId = string.IsNullOrEmpty(chosenDef.Id) ? FallbackRepeatSupplyItemId : chosenDef.Id;
                bool isBp = canonicalId.StartsWith("bp_ship_", StringComparison.OrdinalIgnoreCase);

                var summaryEntry = new SquadLootItemEntry
                {
                    ItemId = canonicalId,
                    Quantity = cappedQty,
                    Quality = chosenSource != null ? chosenSource.Quality : ItemQuality.Normal,
                    Rarity = chosenDef.RarityTier,
                    Category = chosenSource != null && !string.IsNullOrEmpty(chosenSource.Category)
                        ? chosenSource.Category
                        : chosenDef.Category.ToString(),
                    SourceTag = RepeatSourceTag,
                    IsProtected = false
                };

                plans.Add(new ItemGrantPlan
                {
                    OriginalEntry = chosenSource,
                    SummaryEntry = summaryEntry,
                    Candidate = new SpaceLootCandidate(canonicalId, cappedQty, summaryEntry.Quality, isBp, isBossUnique: false)
                });
                return plans;
            }

            if (items == null || items.Count == 0)
                return plans;

            for (int i = 0; i < items.Count; i++)
            {
                SquadLootItemEntry entry = items[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId) || entry.Quantity <= 0)
                    continue;

                ItemDefinition def = ResolveItemDefinition(entry.ItemId.Trim());
                if (!IsEligibleRewardItem(def))
                    continue;

                string canonicalId = !string.IsNullOrEmpty(def.Id) ? def.Id : entry.ItemId.Trim();
                int qty = Math.Max(1, entry.Quantity);
                bool isBp = canonicalId.StartsWith("bp_ship_", StringComparison.OrdinalIgnoreCase);

                var summaryEntry = new SquadLootItemEntry
                {
                    ItemId = canonicalId,
                    Quantity = qty,
                    Quality = entry.Quality,
                    Rarity = entry.Rarity != EquipmentRarityTier.Normal ? entry.Rarity : def.RarityTier,
                    Category = !string.IsNullOrEmpty(entry.Category) ? entry.Category : def.Category.ToString(),
                    SourceTag = entry.SourceTag ?? string.Empty,
                    IsProtected = entry.IsProtected
                };

                plans.Add(new ItemGrantPlan
                {
                    OriginalEntry = entry,
                    SummaryEntry = summaryEntry,
                    Candidate = new SpaceLootCandidate(canonicalId, qty, entry.Quality, isBp, isBossUnique: false)
                });
            }

            return plans;
        }

        private static void RecordGrantedItemCounts(
            List<ItemGrantPlan> plans,
            SpaceLootGrantResult grantResult,
            List<SquadLootItemEntry> grantedEntries)
        {
            if (grantResult.Entries == null || grantResult.Entries.Count == 0)
                return;

            bool[] matched = new bool[grantResult.Entries.Count];

            for (int i = 0; i < plans.Count; i++)
            {
                ItemGrantPlan plan = plans[i];
                int matchIdx = FindMatchingGrantEntryIndex(grantResult.Entries, matched, plan.Candidate, requireExactQty: true);
                if (matchIdx < 0)
                    matchIdx = FindMatchingGrantEntryIndex(grantResult.Entries, matched, plan.Candidate, requireExactQty: false);

                if (matchIdx < 0)
                    continue;

                matched[matchIdx] = true;
                SpaceLootGrantEntry grantEntry = grantResult.Entries[matchIdx];
                if (grantEntry == null)
                    continue;

                plan.SummaryEntry.AddedCount = grantEntry.AddedToBackpack;
                plan.SummaryEntry.OverflowedCount = grantEntry.RoutedToOverflow;

                if (plan.OriginalEntry != null)
                {
                    plan.OriginalEntry.AddedCount = grantEntry.AddedToBackpack;
                    plan.OriginalEntry.OverflowedCount = grantEntry.RoutedToOverflow;
                }

                grantedEntries.Add(plan.SummaryEntry);
            }
        }

        private static int FindMatchingGrantEntryIndex(
            List<SpaceLootGrantEntry> entries,
            bool[] matched,
            SpaceLootCandidate candidate,
            bool requireExactQty)
        {
            for (int j = 0; j < entries.Count; j++)
            {
                if (matched[j]) continue;
                SpaceLootGrantEntry e = entries[j];
                if (e == null) continue;
                if (!string.Equals(e.ItemId, candidate.ItemId, StringComparison.OrdinalIgnoreCase)) continue;
                if (e.Quality != candidate.Quality) continue;
                if (requireExactQty && e.Quantity != candidate.Quantity) continue;
                return j;
            }
            return -1;
        }

        private static bool IsEligibleRewardItem(ItemDefinition def)
        {
            if (def == null)
                return false;
            if (def.EquipSlot == EquipmentSlot.Backpack)
                return false;
            if (BossUniqueItemRules.IsBossExclusive(def))
                return false;
            if (HistoricalItemRules.IsHistorical(def) || HistoricalItemRules.IsPet(def))
                return false;
            if (def.IsStoryBound || def.IsSellProtected)
                return false;
            return true;
        }

        private static ItemDefinition ResolveItemDefinition(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return null;
            return ItemCatalog.Get(itemId) ?? ItemCatalog.Get(itemId.ToLowerInvariant());
        }

        private static CombatUnitState ResolveComparisonHero(List<CombatUnitState> squad)
        {
            if (squad == null || squad.Count == 0)
                return null;

            CombatUnitState aliveLead = ResolveLeadAliveUnit(squad);
            if (aliveLead != null)
                return aliveLead;

            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i] != null)
                    return squad[i];
            }
            return null;
        }

        private static CombatUnitState ResolveLeadAliveUnit(List<CombatUnitState> squad)
        {
            if (squad == null || squad.Count == 0)
                return null;

            if (squad[0] != null && squad[0].IsAlive && squad[0].IsPlayerTeam)
                return squad[0];

            for (int i = 0; i < squad.Count; i++)
            {
                CombatUnitState u = squad[i];
                if (u != null && u.IsAlive && u.IsPlayerTeam)
                    return u;
            }
            return null;
        }

        private static int ScaleRepeatQuarter(int value)
        {
            if (value <= 0)
                return 0;
            return Math.Max(1, (int)Math.Round(value * 0.25m, MidpointRounding.ToEven));
        }

        private static void RecordLeveledUnitName(List<string> target, CombatUnitState unit)
        {
            if (target == null || unit == null)
                return;
            string name = !string.IsNullOrWhiteSpace(unit.Name) ? unit.Name.Trim() : unit.UnitId;
            if (!string.IsNullOrWhiteSpace(name))
                target.Add(name);
        }

        private static string FormatLeveledNames(List<string> names)
        {
            if (names == null || names.Count == 0)
                return string.Empty;
            if (names.Count <= 2)
                return string.Join(", ", names);
            return $"{names[0]}, {names[1]} +{names.Count - 2}";
        }
    }
}
