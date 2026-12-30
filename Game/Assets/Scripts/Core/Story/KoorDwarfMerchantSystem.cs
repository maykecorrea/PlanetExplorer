using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Turno simples de diálogo estruturado (ex.: diálogo do Anão Ferreiro na Sala de Máquinas).
    /// </summary>
    [Serializable]
    public sealed class DialogueTurn
    {
        public string Speaker;
        public string Mood;
        public string Text;

        public DialogueTurn(string speaker, string mood, string text)
        {
            Speaker = speaker;
            Mood = mood;
            Text = text;
        }
    }

    [Serializable]
    public sealed class MerchantStockEntry
    {
        public string ItemId;
        public string DisplayName;
        public int MaxStock;          // <= 0 significa estoque ilimitado
        public int RemainingStock;
        public int NormalBasePrice;
        public int MerchantUnitPrice;
    }

    /// <summary>
    /// Item vendido pelo jogador e retido na 3ª aba BUY BACK enquanto o jogador permanece na Nave:
    /// - Recompra custa +5% acima do valor que o jogador recebeu ao vender.
    /// - Saiu da Nave para qualquer planeta -> ZERA completamente!
    /// </summary>
    [Serializable]
    public sealed class MerchantBuybackEntry
    {
        public string ItemId;
        public string DisplayName;
        public int Quantity;
        public int SoldUnitSovereigns;
        public int BuybackUnitSovereigns; // Math.Ceiling(SoldUnitSovereigns * 1.05)
        public ItemQuality Quality = ItemQuality.Normal;
    }

    /// <summary>
    /// Motor genérico de Loja / Vendedor NPC de Planet Discover (Compra & Venda):
    /// - Qualquer NPC vendedor do jogo sempre compra itens do jogador pagando 25% do preço normal de compra do item (BasePrice).
    /// - Suporta estoque limitado por item (MaxStock > 0) ou ilimitado (MaxStock <= 0) e multiplicador de preço (ex: +50% no subterrâneo).
    /// </summary>
    [Serializable]
    public class NpcMerchantShop
    {
        public const float GlobalSellBackRatio = 0.25f; // Regra oficial do Mayke: vendedor sempre compra por 25% do preço que custa comprar!
        public const float BuybackMarkupMultiplier = 1.05f; // Regra oficial: Buy Back custa +5% acima do valor recebido na venda!
        public const int MinAffinityLevel = -3;
        public const int MaxAffinityLevel = 5;

        public string NpcId = "npc_generic_merchant";
        public string DisplayName = "Comerciante";
        public float BuyMarkupMultiplier = 1.0f;
        /// <summary>XP de afinidade (fracionário: vender rende só frações). Saves antigos com inteiro carregam normalmente.</summary>
        public float AffinityXp = 0f;
        /// <summary>Dia (UTC) e XP de venda já ganho nele — teto diário anti-farm.</summary>
        public int SellXpDayKey = 0;
        public float SellXpToday = 0f;
        /// <summary>
        /// Deslocamento permanente de nível por escolhas/diálogos (ex.: abandonar a Cidade do Koor derruba para Lv. -3).
        /// </summary>
        public int AffinityLevelOffset = 0;
        public List<MerchantStockEntry> Stock = new List<MerchantStockEntry>();
        public List<MerchantBuybackEntry> BuybackItems = new List<MerchantBuybackEntry>();

        private static readonly int[] AffinityDiscountPercents = { 0, 5, 10, 15, 20 };

        public MerchantAffinityProfile AffinityProfile => MerchantAffinityRules.ResolveProfileForNpc(NpcId);

        public int BaseTradeAffinityLevel => MerchantAffinityRules.ComputeLevelForXp(AffinityXp, AffinityProfile);

        public int AffinityLevel => Math.Max(MinAffinityLevel, Math.Min(MaxAffinityLevel, BaseTradeAffinityLevel + AffinityLevelOffset));

        /// <summary>
        /// Desconto positivo em níveis >= 2 (+5%..+20%) ou valor NEGATIVO em níveis hostis (-1 = -5%, -2 = -10%, -3 = -15%),
        /// que na prática COBRA MAIS CARO (+5%, +10%, +15%) em tudo!
        /// </summary>
        public int AffinityDiscountPercent
        {
            get
            {
                int lv = AffinityLevel;
                if (lv < 0) return lv * 5; // -1 => -5 (+5% caro), -2 => -10 (+10% caro), -3 => -15 (+15% caro)
                if (lv <= 1) return 0;
                return AffinityDiscountPercents[Math.Max(0, Math.Min(AffinityDiscountPercents.Length - 1, lv - 1))];
            }
        }

        /// <summary>Acréscimo percentual cobrado quando a afinidade está negativa (ex.: Lv. -3 => +15% mais caro em tudo).</summary>
        public int AffinitySurchargePercent => AffinityDiscountPercent < 0 ? -AffinityDiscountPercent : 0;

        /// <summary>Multiplicador de preço para serviços extras (ex.: Ferreiro/Refinamento) quando o mercador está hostil.</summary>
        public float HostilePriceMultiplier => AffinitySurchargePercent > 0 ? 1.0f + (AffinitySurchargePercent / 100.0f) : 1.0f;

        public int NextAffinityDiscountPercent
        {
            get
            {
                int nextLv = Math.Min(MaxAffinityLevel, AffinityLevel + 1);
                if (nextLv < 0) return nextLv * 5;
                if (nextLv <= 1) return 0;
                return AffinityDiscountPercents[Math.Max(0, Math.Min(AffinityDiscountPercents.Length - 1, nextLv - 1))];
            }
        }

        public float GetAffinityProgress01()
        {
            if (AffinityLevel >= MaxAffinityLevel) return 1f;
            var profile = AffinityProfile;
            float[] thresholds = profile.LevelThresholds;
            int baseLv = MerchantAffinityRules.ComputeLevelForXp(AffinityXp, profile);
            if (baseLv >= thresholds.Length) return 1f;
            float curBase = thresholds[baseLv - 1];
            float nextReq = thresholds[baseLv];
            float span = Math.Max(0.0001f, nextReq - curBase);
            return Math.Max(0f, Math.Min(1f, (AffinityXp - curBase) / span));
        }

        /// <summary>XP já acumulado dentro do nível-base atual (ex.: 12,4 de 100).</summary>
        public float AffinityXpIntoLevel
        {
            get
            {
                var profile = AffinityProfile;
                float[] thresholds = profile.LevelThresholds;
                int baseLv = MerchantAffinityRules.ComputeLevelForXp(AffinityXp, profile);
                if (baseLv >= thresholds.Length) return 0f;
                return Math.Max(0f, AffinityXp - thresholds[baseLv - 1]);
            }
        }

        /// <summary>XP necessário neste nível-base para chegar ao próximo (0 quando já no máximo).</summary>
        public float AffinityXpSpanForNextLevel
        {
            get
            {
                var profile = AffinityProfile;
                float[] thresholds = profile.LevelThresholds;
                int baseLv = MerchantAffinityRules.ComputeLevelForXp(AffinityXp, profile);
                if (baseLv >= thresholds.Length) return 0f;
                return thresholds[baseLv] - thresholds[baseLv - 1];
            }
        }

        public void ApplyAffinityLevelPenaltyToHostile(int targetHostileLevel = MinAffinityLevel)
        {
            if (!AffinityProfile.AllowsHostileOffset) return;
            int clamped = Math.Max(MinAffinityLevel, Math.Min(-1, targetHostileLevel));
            AffinityLevelOffset = clamped - BaseTradeAffinityLevel;
        }

        public void ApplyAffinityLevelDelta(int deltaLevels)
        {
            if (deltaLevels == 0) return;
            int desired = Math.Max(MinAffinityLevel, Math.Min(MaxAffinityLevel, AffinityLevel + deltaLevels));
            AffinityLevelOffset = desired - BaseTradeAffinityLevel;
        }

        private static int ClampCeilingToPositiveInt(double value)
        {
            if (double.IsNaN(value) || value <= 1.0) return 1;
            if (double.IsPositiveInfinity(value) || value >= int.MaxValue) return int.MaxValue;
            double ceiled = Math.Ceiling(value);
            return ceiled >= int.MaxValue ? int.MaxValue : Math.Max(1, (int)ceiled);
        }

        public int GetEffectiveBuyUnitPrice(MerchantStockEntry entry)
        {
            if (entry == null) return 0;
            int raw = entry.MerchantUnitPrice;
            if (raw <= 0) return 0;
            int discPct = AffinityDiscountPercent;
            if (discPct == 0) return raw;
            // discPct > 0 => desconto; discPct < 0 => acréscimo (cobra mais caro!)
            return ClampCeilingToPositiveInt((double)raw * (1.0 - discPct / 100.0));
        }

        /// <summary>COMPRA: fonte principal de afinidade (taxa e bônus de categoria conforme <see cref="AffinityProfile"/>).</summary>
        public void RecordTradeAffinity(int sovereignsVolume)
        {
            RecordTradeAffinity(sovereignsVolume, null);
        }

        /// <summary>COMPRA com categoria opcional para aplicar o multiplicador de especialidade do mercador.</summary>
        public void RecordTradeAffinity(int sovereignsVolume, ItemCategory? category)
        {
            AddAffinityXp(MerchantAffinityRules.ComputeBuyAffinityXp(sovereignsVolume, AffinityProfile, category));
        }

        public void AddAffinityXp(float xp)
        {
            if (xp <= 0f) return;
            AffinityXp = Math.Min(MerchantAffinityRules.MaxAffinityXp, MerchantAffinityRules.Round(AffinityXp + xp));
        }

        /// <summary>
        /// VENDA: só uma pitada de XP por TRANSAÇÃO (por tier, com retorno decrescente, teto por transação e teto diário).
        /// Retorna o XP realmente concedido.
        /// </summary>
        public float RecordSellAffinity(IList<KeyValuePair<EquipmentRarityTier, int>> units, int dayKey = -1)
        {
            return RecordSellAffinity(units, dayKey, null);
        }

        /// <summary>VENDA com categoria opcional para aplicar os tetos e especialidade de <see cref="AffinityProfile"/>.</summary>
        public float RecordSellAffinity(IList<KeyValuePair<EquipmentRarityTier, int>> units, int dayKey, ItemCategory? category)
        {
            if (units == null || units.Count == 0) return 0f;
            if (dayKey < 0) dayKey = MerchantAffinityRules.CurrentDayKey();
            if (SellXpDayKey != dayKey)
            {
                SellXpDayKey = dayKey;
                SellXpToday = 0f;
            }

            var profile = AffinityProfile;
            float gain = MerchantAffinityRules.ComputeSellBatchAffinityXp(units, profile, category);
            float room = Math.Max(0f, profile.SellXpDailyCap - SellXpToday);
            if (gain > room) gain = room;
            if (gain <= 0f) return 0f;

            SellXpToday = MerchantAffinityRules.Round(SellXpToday + gain);
            AddAffinityXp(gain);
            return gain;
        }

        public static int ComputeBuybackUnitPrice(int soldUnitSovereigns)
        {
            if (soldUnitSovereigns <= 0) return 1;
            long minMarkup = (long)soldUnitSovereigns + 1L;
            if (minMarkup >= int.MaxValue) return int.MaxValue;
            int ceiled = ClampCeilingToPositiveInt((double)soldUnitSovereigns * BuybackMarkupMultiplier);
            return ceiled < minMarkup ? (int)minMarkup : ceiled;
        }

        public static int ComputeBuyPrice(int normalBasePrice, float markupMultiplier)
        {
            if (normalBasePrice <= 0) return 1;
            float safeMarkup = float.IsNaN(markupMultiplier) || float.IsInfinity(markupMultiplier)
                ? 1.0f
                : Math.Max(0.1f, markupMultiplier);
            return ClampCeilingToPositiveInt((double)normalBasePrice * safeMarkup);
        }

        /// <summary>
        /// Regra universal: o vendedor sempre paga 25% do preço normal que o item custa para o jogador comprar (mínimo 1G).
        /// </summary>
        public static int ComputeSellValue(int normalBasePrice)
        {
            if (normalBasePrice <= 0) return 1;
            double floored = Math.Floor((double)normalBasePrice * GlobalSellBackRatio);
            if (floored >= int.MaxValue) return int.MaxValue;
            return Math.Max(1, (int)floored);
        }

        public static int ComputeSellValue(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            return def != null && def.CanSell ? ComputeSellValue(def.BasePrice) : 0;
        }

        public void AddStockEntry(string itemId, int maxStock = -1)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return;
            if (!BossUniqueItemRules.CanAppearInShopForSale(itemId)) return; // Únicos de Chefe NUNCA entram no estoque de nenhuma loja
            var def = ItemCatalog.Get(itemId);
            if (def == null) return; // Nunca fabricar entrada stub para item ausente no catálogo
            if (!HistoricalItemRules.CanListInShop(def) || !BossUniqueItemRules.CanAppearInShopForSale(def)) return; // históricos/Pets/BossUnique nunca entram no estoque
            if (Stock == null) Stock = new List<MerchantStockEntry>();
            int basePrice = Math.Max(1, def.BasePrice);
            Stock.Add(new MerchantStockEntry
            {
                ItemId = itemId,
                DisplayName = def.Name,
                MaxStock = maxStock,
                RemainingStock = maxStock,
                NormalBasePrice = basePrice,
                MerchantUnitPrice = ComputeBuyPrice(basePrice, BuyMarkupMultiplier)
            });
        }

        public MerchantStockEntry GetEntry(string itemId)
        {
            if (Stock == null || string.IsNullOrEmpty(itemId)) return null;
            for (int i = 0; i < Stock.Count; i++)
            {
                if (Stock[i] != null && string.Equals(Stock[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return Stock[i];
            }
            return null;
        }

        public int GetRemainingStock(string itemId)
        {
            var entry = GetEntry(itemId);
            return entry != null ? entry.RemainingStock : 0;
        }

        public int GetBuyPrice(string itemId)
        {
            var entry = GetEntry(itemId);
            if (entry != null) return GetEffectiveBuyUnitPrice(entry);
            var def = ItemCatalog.Get(itemId);
            if (def == null) return 0;
            int raw = ComputeBuyPrice(def.BasePrice, BuyMarkupMultiplier);
            int discPct = AffinityDiscountPercent;
            return discPct == 0 ? raw : ClampCeilingToPositiveInt((double)raw * (1.0 - discPct / 100.0));
        }

        public bool TryBuyItem(InventorySystem inventory, string itemId, int quantity, out int totalCostGold, out string message)
        {
            totalCostGold = 0;
            if (string.IsNullOrWhiteSpace(itemId))
            {
                message = "Item inválido.";
                return false;
            }
            var protDef = ItemCatalog.Get(itemId);
            if (!BossUniqueItemRules.CanAppearInShopForSale(itemId) || (protDef != null && !BossUniqueItemRules.CanAppearInShopForSale(protDef)))
            {
                message = BossUniqueItemRules.ShopBuyRefusal(protDef, true);
                return false;
            }
            if (protDef == null)
            {
                message = "Item desconhecido ou não disponível para venda.";
                return false;
            }
            if (!HistoricalItemRules.CanListInShop(protDef))
            {
                message = HistoricalItemRules.IsPet(protDef) ? $"{protDef.Name} é um Pet companheiro e não está à venda." : $"{protDef.Name} é um item histórico e não está à venda.";
                return false;
            }
            if (inventory == null)
            {
                message = "Inventário inválido.";
                return false;
            }
            if (quantity <= 0)
            {
                message = "Quantidade inválida.";
                return false;
            }

            var entry = GetEntry(itemId);
            if (entry == null)
            {
                message = $"{DisplayName} não vende este item.";
                return false;
            }

            bool isLimited = entry.MaxStock > 0;
            if (isLimited && entry.RemainingStock < quantity)
            {
                message = $"Estoque esgotado/insuficiente: {DisplayName} só tem {entry.RemainingStock}/{entry.MaxStock} de {entry.DisplayName}.";
                return false;
            }

            int unitPrice = GetEffectiveBuyUnitPrice(entry);
            if (unitPrice <= 0)
            {
                message = "Preço inválido para este item.";
                return false;
            }
            long totalCostLong = (long)unitPrice * quantity;
            if (totalCostLong <= 0L || totalCostLong > int.MaxValue)
            {
                message = "Valor total da compra inválido ou excede o limite permitido.";
                return false;
            }
            int costGold = (int)totalCostLong;
            if (inventory.Gold < costGold)
            {
                message = $"SOB insuficientes ({costGold} SOB necessários).";
                return false;
            }

            if (!inventory.TryAddItemWithReason(itemId, quantity, out var rejectReason))
            {
                message = $"Sem espaço/peso no inventário ({rejectReason}).";
                return false;
            }

            totalCostGold = costGold;
            inventory.Gold -= costGold;
            if (isLimited)
                entry.RemainingStock -= quantity;
            if (protDef.EquipSlot != EquipmentSlot.Backpack)
                RecordTradeAffinity(costGold, protDef.Category);
            else
                RecordTradeAffinity(Math.Min(costGold, 500), protDef.Category);

            string stockInfo = isLimited ? $" (restam {entry.RemainingStock}/{entry.MaxStock})" : " (estoque ilimitado)";
            message = $"Comprou {quantity}× {entry.DisplayName} de {DisplayName} por {costGold} SOB{stockInfo}.";
            return true;
        }

        public bool TrySellItem(InventorySystem inventory, string itemId, int quantity, out int goldReceived, out string message)
        {
            return TrySellItem(inventory, itemId, quantity, true, out goldReceived, out message);
        }

        /// <summary>
        /// Venda com controle de afinidade: <paramref name="grantAffinity"/> = false é usado pelo VENDER SUCATA,
        /// que soma todas as peças e concede o XP UMA vez só (<see cref="RecordSellAffinity"/>).
        /// </summary>
        public bool TrySellItem(InventorySystem inventory, string itemId, int quantity, bool grantAffinity, out int goldReceived, out string message)
        {
            goldReceived = 0;
            if (inventory == null)
            {
                message = "Inventário inválido.";
                return false;
            }
            if (quantity <= 0)
            {
                message = "Quantidade inválida.";
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null)
            {
                message = "Item desconhecido.";
                return false;
            }
            if (!def.CanSell)
            {
                message = def.EquipSlot == EquipmentSlot.Backpack
                    ? $"{def.Name} é uma Mochila Médica pessoal e não pode ser vendida."
                    : HistoricalItemRules.SellRefusal(def, true);
                return false;
            }

            int unitSell = ComputeSellValue(def.BasePrice);
            if (unitSell <= 0)
            {
                message = "Valor de venda inválido.";
                return false;
            }
            long totalSellLong = (long)unitSell * quantity;
            if (totalSellLong <= 0L || totalSellLong > int.MaxValue)
            {
                message = "Valor total da venda inválido ou excede o limite permitido.";
                return false;
            }
            if ((long)inventory.Gold + totalSellLong > int.MaxValue)
            {
                message = "Limite máximo de SOB atingido na carteira.";
                return false;
            }

            inventory.EnsureGridSynchronized();
            if (inventory.GetCount(itemId) < quantity)
            {
                message = $"Você não possui {quantity}× {def.Name} para vender.";
                return false;
            }

            // Captura as qualidades exatamente na mesma ordem (fim -> início) que InventorySystem.RemoveItem remove:
            // itens da Fazenda saem primeiro de FarmStacks (fim -> início) e, se restar legado não migrado, de Stacks.
            var removedByQuality = new List<KeyValuePair<ItemQuality, int>>();
            int simRemaining = quantity;
            if (InventorySystem.IsFarmItem(def) && inventory.FarmStacks != null)
                AccumulateRemovedQualitiesFromStacks(inventory.FarmStacks, itemId, true, ref simRemaining, removedByQuality);
            if (inventory.Stacks != null && simRemaining > 0)
                AccumulateRemovedQualitiesFromStacks(inventory.Stacks, itemId, false, ref simRemaining, removedByQuality);
            if (simRemaining > 0)
            {
                message = $"Você não possui {quantity}× {def.Name} para vender.";
                return false;
            }

            if (!inventory.RemoveItem(itemId, quantity))
            {
                message = $"Não foi possível remover {quantity}× {def.Name} do inventário.";
                return false;
            }

            goldReceived = (int)totalSellLong;
            inventory.Gold += goldReceived;
            if (grantAffinity)
                RecordSellAffinity(new List<KeyValuePair<EquipmentRarityTier, int>>
                {
                    new KeyValuePair<EquipmentRarityTier, int>(def.RarityTier, quantity)
                }, -1, def.Category);

            // Registra na 3ª aba BUY BACK (+5% para recomprar enquanto estiver na Nave!)
            if (BuybackItems == null) BuybackItems = new List<MerchantBuybackEntry>();
            int buybackUnit = ComputeBuybackUnitPrice(unitSell);
            for (int ri = 0; ri < removedByQuality.Count; ri++)
            {
                var q = removedByQuality[ri].Key;
                int qQty = removedByQuality[ri].Value;
                var existingBb = BuybackItems.Find(b =>
                    b != null
                    && string.Equals(b.ItemId, itemId, StringComparison.OrdinalIgnoreCase)
                    && b.BuybackUnitSovereigns == buybackUnit
                    && b.Quality == q
                    && b.Quantity >= 0
                    && (long)b.Quantity + qQty <= int.MaxValue);
                if (existingBb != null)
                {
                    existingBb.Quantity += qQty;
                }
                else
                {
                    BuybackItems.Add(new MerchantBuybackEntry
                    {
                        ItemId = itemId,
                        DisplayName = def.Name,
                        Quantity = qQty,
                        SoldUnitSovereigns = unitSell,
                        BuybackUnitSovereigns = buybackUnit,
                        Quality = q
                    });
                }
            }

            message = $"Vendeu {quantity}× {def.Name} para {DisplayName} por +{goldReceived} SOB (25% do valor de compra: {unitSell} SOB/un). Disponível em Buy Back (+5%: {buybackUnit} SOB/un).";
            return true;
        }

        private static void AccumulateRemovedQualitiesFromStacks(
            IList<ItemStack> stacks,
            string itemId,
            bool caseInsensitive,
            ref int simRemaining,
            List<KeyValuePair<ItemQuality, int>> removedByQuality)
        {
            if (stacks == null || simRemaining <= 0) return;
            StringComparison comparison = caseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            for (int i = stacks.Count - 1; i >= 0 && simRemaining > 0; i--)
            {
                var s = stacks[i];
                if (s == null || s.Quantity <= 0 || !string.Equals(s.ItemId, itemId, comparison)) continue;
                int take = Math.Min(simRemaining, s.Quantity);
                simRemaining -= take;
                ItemQuality q = Enum.IsDefined(typeof(ItemQuality), s.Quality) ? s.Quality : ItemQuality.Normal;
                bool merged = false;
                for (int ri = 0; ri < removedByQuality.Count; ri++)
                {
                    if (removedByQuality[ri].Key == q)
                    {
                        removedByQuality[ri] = new KeyValuePair<ItemQuality, int>(q, removedByQuality[ri].Value + take);
                        merged = true;
                        break;
                    }
                }
                if (!merged)
                    removedByQuality.Add(new KeyValuePair<ItemQuality, int>(q, take));
            }
        }

        /// <summary>
        /// Recompra item da 3ª aba BUY BACK pagando +5% acima do valor recebido na venda.
        /// </summary>
        public bool TryBuybackItem(InventorySystem inventory, int buybackIndex, int quantity, out int totalCostSovereigns, out string message)
        {
            totalCostSovereigns = 0;
            if (inventory == null || BuybackItems == null || buybackIndex < 0 || buybackIndex >= BuybackItems.Count)
            {
                message = "Item de Buy Back não encontrado.";
                return false;
            }
            if (quantity <= 0)
            {
                message = "Quantidade inválida.";
                return false;
            }

            var entry = BuybackItems[buybackIndex];
            if (entry == null || string.IsNullOrEmpty(entry.ItemId) || entry.Quantity < quantity)
            {
                message = "Quantidade indisponível no Buy Back.";
                return false;
            }
            if (entry.BuybackUnitSovereigns <= 0)
            {
                message = "Preço de recompra inválido.";
                return false;
            }
            var def = ItemCatalog.Get(entry.ItemId);
            if (def == null)
            {
                message = "Item de Buy Back desconhecido.";
                return false;
            }
            if (!HistoricalItemRules.CanListInShop(def))
            {
                message = HistoricalItemRules.IsPet(def)
                    ? $"{def.Name} é um Pet companheiro e não está disponível para recompra."
                    : $"{def.Name} é um item histórico e não está disponível para recompra.";
                return false;
            }

            long totalCostLong = (long)entry.BuybackUnitSovereigns * quantity;
            if (totalCostLong <= 0L || totalCostLong > int.MaxValue)
            {
                message = "Valor total de recompra inválido ou excede o limite permitido.";
                return false;
            }
            int costSovereigns = (int)totalCostLong;
            if (inventory.Gold < costSovereigns)
            {
                message = $"SOB insuficientes para recompra ({costSovereigns} SOB necessários).";
                return false;
            }

            ItemQuality quality = Enum.IsDefined(typeof(ItemQuality), entry.Quality) ? entry.Quality : ItemQuality.Normal;
            if (!inventory.TryAddItemWithReason(entry.ItemId, quantity, out var rejectReason, quality))
            {
                message = $"Sem espaço/peso no inventário ({rejectReason}).";
                return false;
            }

            totalCostSovereigns = costSovereigns;
            inventory.Gold -= costSovereigns;
            entry.Quantity -= quantity;
            if (entry.Quantity <= 0)
                BuybackItems.RemoveAt(buybackIndex);

            message = $"Recomprou {quantity}× {entry.DisplayName} via Buy Back por {costSovereigns} SOB (+5% taxa).";
            return true;
        }

        /// <summary>
        /// Regra oficial: saiu da Nave para qualquer planeta -> ZERA completamente a aba Buy Back!
        /// </summary>
        public void ClearBuybackOnLeaveShip()
        {
            BuybackItems?.Clear();
        }
    }

    public enum DwarfMerchantLocation
    {
        KharDunCavern = 0,  // Caverna (Cidade do Koor): +50% juros e limite 5× Vida / 5× Mana
        ShipEngineRoom = 1  // Sala de Máquinas da Nave (após resgate): 0% juros e estoque ILIMITADO!
    }

    /// <summary>
    /// Primeiro NPC Comerciante do jogo: "O Anão" (Cidade do Koor / Sala de Máquinas da Nave).
    /// Regras oficiais de estoque curado:
    /// - Apresenta apenas poucos itens por vez: 3 a 5 itens de cada tipo (Consumíveis, Equipamentos e Materiais).
    /// - Sempre itens de baixo nível (RequiredLevel <= 15), Comuns e no máximo 1 item Raro por rotação.
    /// - Seleção aleatória que rotaciona automaticamente a cada 24h do Sol Central Cósmico.
    /// - Limite estrito de 1× de compra por item a cada rotação de 24h.
    /// - Na caverna cobra +50% de juros; na Sala de Máquinas cobra 0% de juros (ou +15% se abandonado).
    /// </summary>
    [Serializable]
    public sealed class KoorDwarfMerchantSystem : NpcMerchantShop
    {
        public const string MerchantNpcId = "npc_koor_dwarf_merchant";
        public const string MerchantDisplayName = "O Anão da Cidade do Koor";
        public const string ShipEngineRoomDisplayName = "O Anão (Sala de Máquinas)";
        public const string ShipEngineRoomBitterDisplayName = "O Anão (Sobrevivente · Sala de Máquinas)";
        public const string ShipEngineRoomLocationId = "ship_engine_room";
        public const string ShipGratitudeSceneId = "conv_anao_sala_maquinas_gratidao";
        public const string ShipBitterSurvivorSceneId = "conv_anao_sala_maquinas_ressentido";

        public const float PriceMarkupMultiplier = 1.50f;           // +50% na caverna
        public const float ShipEngineRoomMarkupMultiplier = 1.00f;  // 0% de juros na Sala de Máquinas da Nave (quando salvo!)
        public const float SellBackRatio = GlobalSellBackRatio;     // 25% do preço normal de compra!

        public const int CuratedMinItemsPerType = 3;
        public const int CuratedMaxItemsPerType = 5;
        public const int CuratedMaxRareItemsTotal = 1;
        public const int CuratedBuyLimitPerItem = 1;

        // Mayke (15/12/2026): o Anão sempre vende Poção de Vida e Poção de Mana com estoque ILIMITADO.
        public const string AlwaysHealthPotionId = "pot_heal";
        public const string AlwaysManaPotionId = "pot_mana";
        public const int UnlimitedStock = -1;

        public static bool IsAlwaysUnlimitedPotion(string itemId) =>
            string.Equals(itemId, AlwaysHealthPotionId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(itemId, AlwaysManaPotionId, StringComparison.OrdinalIgnoreCase);

        // Mochilas Médicas de upgrade fixas na loja do Anão (eq_backpack_t1 já vem equipada no início do jogo).
        public const string UpgradeBackpackTier2Id = "eq_backpack_t2";
        public const string UpgradeBackpackTier3Id = "eq_backpack_t3";

        public static bool IsAlwaysUpgradeBackpack(string itemId) =>
            string.Equals(itemId, UpgradeBackpackTier2Id, StringComparison.OrdinalIgnoreCase)
            || string.Equals(itemId, UpgradeBackpackTier3Id, StringComparison.OrdinalIgnoreCase);
        public const int CuratedMaxRequiredLevel = 15;

        public DwarfMerchantLocation Location = DwarfMerchantLocation.KharDunCavern;
        public bool IsRescuedToShipEngineRoom;
        /// <summary>
        /// True quando o jogador escolheu NÃO salvar a Cidade do Koor: o Anão sobreviveu sozinho pelas
        /// próprias habilidades, caiu para Afinidade Lv. -3 e cobra MAIS CARO em tudo na Sala de Máquinas!
        /// </summary>
        public bool SurvivedAloneWithoutRescue;
        public bool HasPlayedShipGratitudeDialogue;

        /// <summary>Dia Cósmico do Sol Central em que a rotação atual de 24h foi gerada.</summary>
        public int LastRotationCosmicDay = -1;
        /// <summary>Sal aleatório extra para garantir rotações variadas entre campanhas e re-rolagens.</summary>
        public int RotationSeedSalt = 0;

        /// <summary>True quando o Anão está presente na Sala de Máquinas da Nave (seja salvo ou sobrevivente solo).</summary>
        public bool IsPresentInShipEngineRoom => IsRescuedToShipEngineRoom || SurvivedAloneWithoutRescue || Location == DwarfMerchantLocation.ShipEngineRoom;

        public KoorDwarfMerchantSystem()
        {
            NpcId = MerchantNpcId;
            DisplayName = MerchantDisplayName;
            Location = DwarfMerchantLocation.KharDunCavern;
            BuyMarkupMultiplier = PriceMarkupMultiplier;
            RotationSeedSalt = 1;
            RotateDailyCuratedStock(cosmicDayNumber: 1, forceReroll: true);
        }

        public static int ComputeMarkedUpPrice(int normalBasePrice) =>
            ComputeBuyPrice(normalBasePrice, PriceMarkupMultiplier);

        /// <summary>Verifica se um item do catálogo pode entrar na vitrine curada low-level do Anão.</summary>
        public static bool IsEligibleForCuratedDwarfShop(ItemDefinition def)
        {
            if (def == null || def.BasePrice <= 0) return false;
            if (def.IsSellProtected || def.IsStoryBound || def.IsExtremelyRare || def.IsSpecialFood) return false;
            if (BossUniqueItemRules.IsBossExclusive(def) || !def.CanBeSoldByShop) return false; // Únicos de Chefe NUNCA à venda!
            if (!string.IsNullOrEmpty(def.OwnerHeroOrClassId)) return false;
            if (def.RequiredLevel > CuratedMaxRequiredLevel) return false;
            if (def.RarityTier != EquipmentRarityTier.Normal && def.RarityTier != EquipmentRarityTier.Rare) return false;
            if (def.Category == ItemCategory.ShipPart || def.Category == ItemCategory.Seed) return false;
            if (def.EquipSlot == EquipmentSlot.Pet
                || def.EquipSlot == EquipmentSlot.ShipWeapon
                || def.EquipSlot == EquipmentSlot.ShipArmor
                || def.EquipSlot == EquipmentSlot.ShipModule
                || def.EquipSlot == EquipmentSlot.ShipRegenAi
                || def.EquipSlot == EquipmentSlot.Backpack)
                return false;
            return true;
        }

        /// <summary>
        /// Verifica se o estoque atual já segue a regra curada (3..5 por tipo, low-lvl, máx. 1 Raro, limite 1× por item).
        /// Usado para migrar saves antigos automaticamente.
        /// </summary>
        public bool IsCurrentStockValidCuratedRotation()
        {
            if (Stock == null)
                return false;
            int alwaysPotions = 0;
            int alwaysBackpacks = 0;
            var seenBackpacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Stock.Count; i++)
            {
                if (Stock[i] == null) continue;
                if (IsAlwaysUnlimitedPotion(Stock[i].ItemId)) alwaysPotions++;
                else if (IsAlwaysUpgradeBackpack(Stock[i].ItemId)) alwaysBackpacks++;
            }
            // As 2 poções fixas podem ter vindo da própria rotação (contam como consumíveis) ou ser extras;
            // as 2 mochilas de upgrade são sempre extras (excluídas do sorteio aleatório).
            int curatedCount = Stock.Count - alwaysPotions - alwaysBackpacks;
            int curatedMin = CuratedMinItemsPerType * 3 - alwaysPotions;
            if (curatedCount < curatedMin || curatedCount > CuratedMaxItemsPerType * 3)
                return false;

            int consumables = 0;
            int equipment = 0;
            int materials = 0;
            int rareCount = 0;

            for (int i = 0; i < Stock.Count; i++)
            {
                var entry = Stock[i];
                if (entry == null)
                    return false;
                if (!BossUniqueItemRules.CanAppearInShopForSale(entry.ItemId))
                    return false;
                if (IsAlwaysUnlimitedPotion(entry.ItemId))
                {
                    // Limitada (save antigo) ou ilimitada: EnsureAlwaysUnlimitedPotions normaliza logo em seguida.
                    consumables++;
                    continue;
                }
                if (IsAlwaysUpgradeBackpack(entry.ItemId))
                {
                    if (entry.MaxStock != CuratedBuyLimitPerItem || !seenBackpacks.Add(entry.ItemId))
                        return false;
                    equipment++;
                    continue;
                }
                if (entry.MaxStock != CuratedBuyLimitPerItem)
                    return false;
                var def = ItemCatalog.Get(entry.ItemId);
                if (!IsEligibleForCuratedDwarfShop(def))
                    return false;
                if (def.RarityTier == EquipmentRarityTier.Rare)
                    rareCount++;

                var cat = UniversalShopLogic.ClassifyCategory(def);
                if (cat == ShopCategoryFilter.Consumables) consumables++;
                else if (cat == ShopCategoryFilter.Equipment) equipment++;
                else if (cat == ShopCategoryFilter.Materials) materials++;
                else return false;
            }

            return rareCount <= CuratedMaxRareItemsTotal
                   && consumables >= CuratedMinItemsPerType && consumables <= CuratedMaxItemsPerType + alwaysPotions
                   && equipment >= CuratedMinItemsPerType && equipment <= CuratedMaxItemsPerType + alwaysBackpacks
                   && materials >= CuratedMinItemsPerType && materials <= CuratedMaxItemsPerType;
        }

        public void ResetDefaultStock()
        {
            BuyMarkupMultiplier = IsPresentInShipEngineRoom
                ? ShipEngineRoomMarkupMultiplier
                : PriceMarkupMultiplier;
            int day = LastRotationCosmicDay > 0 ? LastRotationCosmicDay : 1;
            RotateDailyCuratedStock(day, forceReroll: true);
        }

        /// <summary>
        /// Garante que o estoque do Anão esteja sincronizado com o dia cósmico atual do Sol Central (rotação a cada 24h).
        /// </summary>
        public int EnsureCuratedStockForCosmicDay(int cosmicDayNumber)
        {
            int day = Math.Max(1, cosmicDayNumber);
            BuyMarkupMultiplier = IsPresentInShipEngineRoom
                ? ShipEngineRoomMarkupMultiplier
                : PriceMarkupMultiplier;

            if (LastRotationCosmicDay == day && IsCurrentStockValidCuratedRotation())
            {
                RepriceCurrentStockForLocation();
                EnsureAlwaysUpgradeBackpacks(); // migra saves antigos sem rerrolar a vitrine
                EnsureAlwaysUnlimitedPotions(); // migra saves antigos sem rerrolar a vitrine
                return 0;
            }

            return RotateDailyCuratedStock(day, forceReroll: true);
        }

        /// <summary>
        /// Gera uma nova rotação aleatória de 24h para a Loja do Anão:
        /// - 3 a 5 itens por tipo (Consumíveis, Equipamentos e Materiais)
        /// - Sempre baixo nível (<= Nv. 15), Comum e no máximo 1 item Raro em toda a vitrine
        /// - Garante pelo menos 1 Comida e 1 Bebida low-level em Consumíveis (sobrevivência Fome/Sede)
        /// - Limite estrito de 1× compra por item (MaxStock = 1, RemainingStock = 1)
        /// </summary>
        public int RotateDailyCuratedStock(int cosmicDayNumber, bool forceReroll = false)
        {
            int day = Math.Max(1, cosmicDayNumber);
            if (!forceReroll && LastRotationCosmicDay == day && IsCurrentStockValidCuratedRotation())
            {
                RepriceCurrentStockForLocation();
                return 0;
            }

            if (forceReroll && LastRotationCosmicDay == day)
                RotationSeedSalt++;

            LastRotationCosmicDay = day;
            BuyMarkupMultiplier = IsPresentInShipEngineRoom
                ? ShipEngineRoomMarkupMultiplier
                : PriceMarkupMultiplier;

            int seed = unchecked((day * 7919) ^ ((RotationSeedSalt + 17) * 104729) ^ 0x4B00D1);
            var rng = new Random(seed);

            var commonFoods = new List<ItemDefinition>();
            var commonDrinks = new List<ItemDefinition>();
            var commonPotions = new List<ItemDefinition>();
            var rareConsumables = new List<ItemDefinition>();

            var commonWeapons = new List<ItemDefinition>();
            var commonArmors = new List<ItemDefinition>();
            var rareEquipment = new List<ItemDefinition>();

            var commonMaterials = new List<ItemDefinition>();

            foreach (var def in ItemCatalog.All)
            {
                if (!IsEligibleForCuratedDwarfShop(def)) continue;
                var cat = UniversalShopLogic.ClassifyCategory(def);
                bool isRare = def.RarityTier == EquipmentRarityTier.Rare;

                if (cat == ShopCategoryFilter.Consumables)
                {
                    if (isRare)
                    {
                        rareConsumables.Add(def);
                    }
                    else if (def.Category == ItemCategory.Food && def.IsDrink)
                    {
                        commonDrinks.Add(def);
                    }
                    else if (def.Category == ItemCategory.Food)
                    {
                        commonFoods.Add(def);
                    }
                    else
                    {
                        commonPotions.Add(def);
                    }
                }
                else if (cat == ShopCategoryFilter.Equipment)
                {
                    if (isRare)
                    {
                        rareEquipment.Add(def);
                    }
                    else if (def.EquipSlot == EquipmentSlot.Weapon || def.EquipSlot == EquipmentSlot.Shield)
                    {
                        commonWeapons.Add(def);
                    }
                    else
                    {
                        commonArmors.Add(def);
                    }
                }
                else if (cat == ShopCategoryFilter.Materials)
                {
                    if (!isRare)
                        commonMaterials.Add(def);
                }
            }

            ShuffleInPlace(commonFoods, rng);
            ShuffleInPlace(commonDrinks, rng);
            ShuffleInPlace(commonPotions, rng);
            ShuffleInPlace(rareConsumables, rng);
            ShuffleInPlace(commonWeapons, rng);
            ShuffleInPlace(commonArmors, rng);
            ShuffleInPlace(rareEquipment, rng);
            ShuffleInPlace(commonMaterials, rng);

            int targetConsumables = rng.Next(CuratedMinItemsPerType, CuratedMaxItemsPerType + 1); // 3..5
            int targetEquipment = rng.Next(CuratedMinItemsPerType, CuratedMaxItemsPerType + 1);   // 3..5
            int targetMaterials = rng.Next(CuratedMinItemsPerType, CuratedMaxItemsPerType + 1);   // 3..5

            // No máximo 1 item Raro em toda a rotação (0 ou 1)
            bool includeOneRare = (rareConsumables.Count > 0 || rareEquipment.Count > 0) && rng.NextDouble() < 0.75;
            bool rareGoesToEquipment = includeOneRare && rareEquipment.Count > 0
                && (rareConsumables.Count == 0 || rng.NextDouble() < 0.65);
            bool rareGoesToConsumables = includeOneRare && !rareGoesToEquipment && rareConsumables.Count > 0;

            var chosen = new List<ItemDefinition>(targetConsumables + targetEquipment + targetMaterials);
            var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void TryAddItem(ItemDefinition item, ref int bucketCount, int bucketTarget)
            {
                if (item == null || bucketCount >= bucketTarget) return;
                if (usedIds.Add(item.Id))
                {
                    chosen.Add(item);
                    bucketCount++;
                }
            }

            // 1) CONSUMÍVEIS (3..5): garante ao menos 1 Comida + 1 Bebida + Poções/Consumíveis comuns
            int cCount = 0;
            if (rareGoesToConsumables && rareConsumables.Count > 0)
                TryAddItem(rareConsumables[0], ref cCount, targetConsumables);
            if (commonFoods.Count > 0)
                TryAddItem(commonFoods[0], ref cCount, targetConsumables);
            if (commonDrinks.Count > 0)
                TryAddItem(commonDrinks[0], ref cCount, targetConsumables);
            if (commonPotions.Count > 0)
                TryAddItem(commonPotions[0], ref cCount, targetConsumables);

            var remainingConsumables = new List<ItemDefinition>();
            remainingConsumables.AddRange(commonPotions);
            remainingConsumables.AddRange(commonFoods);
            remainingConsumables.AddRange(commonDrinks);
            ShuffleInPlace(remainingConsumables, rng);
            for (int i = 0; i < remainingConsumables.Count && cCount < targetConsumables; i++)
                TryAddItem(remainingConsumables[i], ref cCount, targetConsumables);

            // 2) EQUIPAMENTOS (3..5): mistura low-lvl de Armas/Escudos e Armaduras/Acessórios
            int eCount = 0;
            if (rareGoesToEquipment && rareEquipment.Count > 0)
                TryAddItem(rareEquipment[0], ref eCount, targetEquipment);
            if (commonWeapons.Count > 0)
                TryAddItem(commonWeapons[0], ref eCount, targetEquipment);
            if (commonArmors.Count > 0)
                TryAddItem(commonArmors[0], ref eCount, targetEquipment);

            var remainingEquipment = new List<ItemDefinition>();
            remainingEquipment.AddRange(commonWeapons);
            remainingEquipment.AddRange(commonArmors);
            ShuffleInPlace(remainingEquipment, rng);
            for (int i = 0; i < remainingEquipment.Count && eCount < targetEquipment; i++)
                TryAddItem(remainingEquipment[i], ref eCount, targetEquipment);

            // 3) MATERIAIS (3..5): recursos e ingredientes básicos low-lvl
            int mCount = 0;
            for (int i = 0; i < commonMaterials.Count && mCount < targetMaterials; i++)
                TryAddItem(commonMaterials[i], ref mCount, targetMaterials);

            Stock.Clear();
            for (int i = 0; i < chosen.Count; i++)
            {
                AddStockEntry(chosen[i].Id, maxStock: CuratedBuyLimitPerItem);
            }
            EnsureAlwaysUpgradeBackpacks();
            EnsureAlwaysUnlimitedPotions();
            return Stock.Count;
        }

        /// <summary>
        /// Garante que as mochilas de upgrade (eq_backpack_t2 e eq_backpack_t3) estejam sempre à venda no Anão
        /// (Cidade do Koor e Sala de Máquinas) com limite 1× e preço atualizado do catálogo, preservando
        /// RemainingStock quando já compradas na mesma rotação de 24h. eq_backpack_t1 (inicial) nunca entra.
        /// Idempotente: pode ser chamada em qualquer sincronização.
        /// </summary>
        public void EnsureAlwaysUpgradeBackpacks()
        {
            if (Stock == null) Stock = new List<MerchantStockEntry>();
            EnsureOneUpgradeBackpack(UpgradeBackpackTier2Id);
            EnsureOneUpgradeBackpack(UpgradeBackpackTier3Id);
        }

        private void EnsureOneUpgradeBackpack(string itemId)
        {
            MerchantStockEntry found = null;
            for (int i = Stock.Count - 1; i >= 0; i--)
            {
                var e = Stock[i];
                if (e == null) { Stock.RemoveAt(i); continue; }
                if (!string.Equals(e.ItemId, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                if (found == null) found = e;
                else Stock.RemoveAt(i); // remove duplicata
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null)
            {
                if (found != null) Stock.Remove(found);
                return;
            }

            if (found == null)
            {
                found = new MerchantStockEntry
                {
                    ItemId = itemId,
                    DisplayName = def.Name,
                    NormalBasePrice = Math.Max(1, def.BasePrice),
                    MaxStock = CuratedBuyLimitPerItem,
                    RemainingStock = CuratedBuyLimitPerItem
                };
            }
            else
            {
                Stock.Remove(found);
                found.MaxStock = CuratedBuyLimitPerItem;
                found.RemainingStock = Math.Max(0, Math.Min(CuratedBuyLimitPerItem, found.RemainingStock));
                found.DisplayName = def.Name;
                found.NormalBasePrice = Math.Max(1, def.BasePrice);
            }

            found.MerchantUnitPrice = ComputeBuyPrice(found.NormalBasePrice, BuyMarkupMultiplier);
            Stock.Add(found);
        }

        /// <summary>
        /// Garante que a Poção de Vida (pot_heal) e a Poção de Mana (pot_mana) estejam sempre na vitrine do Anão
        /// (Cidade do Koor e Sala de Máquinas da Nave-Mãe) com estoque ilimitado, sem duplicatas.
        /// Idempotente: pode ser chamada em qualquer sincronização.
        /// </summary>
        public void EnsureAlwaysUnlimitedPotions()
        {
            if (Stock == null) Stock = new List<MerchantStockEntry>();
            EnsureOneUnlimitedPotion(AlwaysManaPotionId);
            EnsureOneUnlimitedPotion(AlwaysHealthPotionId);
        }

        private void EnsureOneUnlimitedPotion(string itemId)
        {
            MerchantStockEntry found = null;
            for (int i = Stock.Count - 1; i >= 0; i--)
            {
                var e = Stock[i];
                if (e == null) { Stock.RemoveAt(i); continue; }
                if (!string.Equals(e.ItemId, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                if (found == null) found = e;
                else Stock.RemoveAt(i); // remove duplicata
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null)
            {
                if (found != null) Stock.Remove(found);
                return;
            }

            if (found == null)
            {
                found = new MerchantStockEntry
                {
                    ItemId = itemId,
                    DisplayName = def.Name,
                    NormalBasePrice = Math.Max(1, def.BasePrice)
                };
            }
            else
            {
                Stock.Remove(found);
                found.DisplayName = def.Name;
                found.NormalBasePrice = Math.Max(1, def.BasePrice);
            }

            found.MaxStock = UnlimitedStock;
            found.RemainingStock = UnlimitedStock;
            found.MerchantUnitPrice = ComputeBuyPrice(found.NormalBasePrice, BuyMarkupMultiplier);
            Stock.Add(found);
        }

        private void RepriceCurrentStockForLocation()
        {
            if (Stock == null) return;
            for (int i = 0; i < Stock.Count; i++)
            {
                var entry = Stock[i];
                if (entry == null) continue;
                entry.MerchantUnitPrice = ComputeBuyPrice(entry.NormalBasePrice, BuyMarkupMultiplier);
            }
        }

        private static void ShuffleInPlace<T>(IList<T> list, Random rng)
        {
            if (list == null || list.Count <= 1) return;
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        /// <summary>
        /// Acionado quando o jogador salva a Cidade do Koor e o Anão embarca para a Sala de Máquinas da Nave:
        /// zera os juros (+50% → 0%) mantendo a vitrine curada de rotação 24h (limite 1× por item).
        /// </summary>
        public void RelocateToShipEngineRoomAfterRescue()
        {
            Location = DwarfMerchantLocation.ShipEngineRoom;
            IsRescuedToShipEngineRoom = true;
            SurvivedAloneWithoutRescue = false;
            DisplayName = ShipEngineRoomDisplayName;
            BuyMarkupMultiplier = ShipEngineRoomMarkupMultiplier;

            if (!IsCurrentStockValidCuratedRotation())
                RotateDailyCuratedStock(LastRotationCosmicDay > 0 ? LastRotationCosmicDay : 1, forceReroll: true);
            else
                RepriceCurrentStockForLocation();
            EnsureAlwaysUpgradeBackpacks();
            EnsureAlwaysUnlimitedPotions();
        }

        /// <summary>
        /// Acionado quando o jogador escolhe NÃO salvar a Cidade do Koor:
        /// O Anão sobrevive sozinho usando suas habilidades de sobrevivência, cai para Afinidade Lv. -3
        /// e, em vez de dar desconto, COBRA MAIS CARO em tudo na Sala de Máquinas da Nave!
        /// </summary>
        public void RelocateToShipEngineRoomAsBitterSurvivor()
        {
            Location = DwarfMerchantLocation.ShipEngineRoom;
            IsRescuedToShipEngineRoom = false;
            SurvivedAloneWithoutRescue = true;
            DisplayName = ShipEngineRoomBitterDisplayName;
            BuyMarkupMultiplier = ShipEngineRoomMarkupMultiplier;
            ApplyAffinityLevelPenaltyToHostile(MinAffinityLevel); // Lv. -3 => +15% mais caro em tudo!

            if (!IsCurrentStockValidCuratedRotation())
                RotateDailyCuratedStock(LastRotationCosmicDay > 0 ? LastRotationCosmicDay : 1, forceReroll: true);
            else
                RepriceCurrentStockForLocation();
            EnsureAlwaysUpgradeBackpacks();
            EnsureAlwaysUnlimitedPotions();
        }

        /// <summary>
        /// Sincroniza a loja curada do Anão na Sala de Máquinas da Nave com o Dia Cósmico atual (rotação 24h).
        /// </summary>
        public int SyncShipBlacksmithEquipmentStock(int heroLevel, int highestChapterUnlocked)
        {
            return SyncShipBlacksmithEquipmentStock(heroLevel, highestChapterUnlocked, LastRotationCosmicDay > 0 ? LastRotationCosmicDay : 1);
        }

        /// <summary>
        /// Sincroniza a loja curada do Anão na Sala de Máquinas com o dia cósmico informado (3..5 por tipo, low-lvl, máx. 1 Raro, 1× compra).
        /// </summary>
        public int SyncShipBlacksmithEquipmentStock(int heroLevel, int highestChapterUnlocked, int cosmicDayNumber)
        {
            if (!IsPresentInShipEngineRoom)
                return 0;
            return EnsureCuratedStockForCosmicDay(cosmicDayNumber);
        }

        /// <summary>
        /// Diálogo ressentido da 1ª conversa na Sala de Máquinas quando o jogador escolheu NÃO salvar o Anão / Cidade do Koor.
        /// </summary>
        public static List<DialogueTurn> BuildShipEngineRoomAbandonedDialogue(string protagonistName = null)
        {
            string hero = string.IsNullOrWhiteSpace(protagonistName) ? "Portador" : protagonistName.Trim();
            return new List<DialogueTurn>
            {
                new DialogueTurn("O Anão", "encarando com desprezo enquanto ajusta uma chave pesada no reator",
                    $"Olha quem teve a cara de pau de descer na Sala de Máquinas... Que cuzão você foi lá embaixo, {hero}. Me largou pra morrer no meio daquele desabamento sem nem olhar pra trás!"),
                new DialogueTurn(hero, "hesitando diante do olhar furioso do Anão",
                    "Eu... achei que não daria tempo de voltar para a cidade. Como você conseguiu sair vivo daquela caverna?"),
                new DialogueTurn("O Anão", "batendo o martelo na bancada de aço com força",
                    "Graças às minhas próprias habilidades de sobrevivência! Passei décadas cavando túnel em Khar-Dûn — saí dali rasgando pedra na marra, sem um pingo da sua ajuda!"),
                new DialogueTurn("O Anão", "apontando o dedo direto no peito do herói",
                    "E vê se não esquece de uma coisa: foi culpa SUA tudo aquilo ter desabado! Eu e o caranguejo vivíamos de boa lá embaixo há anos até você aparecer, acordar a fera e botar o teto inteiro abaixo!"),
                new DialogueTurn("O Anão", "riscando a tabela antiga e escrevendo preços mais altos com giz vermelho",
                    "Só montei minha oficina aqui porque você destruiu minha casa. Quer comprar poção, equipamento ou forjar arma comigo? Então prepara o bolso: sem ajuda, sem desconto — vou te cobrar MAIS CARO em tudo!")
            };
        }

        /// <summary>
        /// Constrói o diálogo oficial da 1ª conversa com o Anão na Sala de Máquinas da Nave.
        /// </summary>
        public static List<DialogueTurn> BuildShipEngineRoomGratitudeDialogue(string protagonistName = null)
        {
            string hero = string.IsNullOrWhiteSpace(protagonistName) ? "Portador" : protagonistName.Trim();
            return new List<DialogueTurn>
            {
                new DialogueTurn("O Anão", "limpando a graxa das mãos perto dos reatores, com um sorriso largo",
                    $"Ora, ora... olha quem resolveu descer até a Sala de Máquinas! Chega mais, {hero}. Aqui embaixo faz calor de forja e o motor ronca bonito — parece até casa."),
                new DialogueTurn(hero, "olhando as prateleiras cheias de frascos brilhando ao lado dos dutos",
                    "Você já montou a oficina inteira aqui? Achei que fosse descansar depois daquele desabamento em Khar-Dûn."),
                new DialogueTurn("O Anão", "ficando sério por um instante e batendo o punho no peito",
                    "Descansar o quê! Se você e o Korr não tivessem dado meia-volta naquela caverna quando o teto começou a cair, eu e metade da Cidade do Koor estaríamos soterrados lá embaixo agora."),
                new DialogueTurn("O Anão", "abrindo uma caixa repleta de Poções de Vida e de Mana cintilando",
                    "Escuta bem o que eu vou te falar. Lá na caverna eu te cobrei cinquenta por cento mais caro e racionava cinco frascos de cada porque era tudo o que eu tinha para sobreviver no escuro."),
                new DialogueTurn("O Anão", "jogando a tabela antiga de juros de lado, com orgulho",
                    "Mas aqui na nave? Esquece aquele preço salgado. Para quem salvou a minha vida, não existe um único SOB de juros! Tudo a preço justo normal — e com os destiladores da Sala de Máquinas rodando a todo vapor, acabou o limite de poções. Precisou de dez, vinte ou cinquenta frascos de Vida e de Mana? Pode levar!"),
                new DialogueTurn(hero, "sorrindo",
                    "Isso vai salvar a nossa pele lá fora mais vezes do que você imagina."),
                new DialogueTurn("O Anão", "rindo alto enquanto volta a ajustar uma válvula do reator",
                    "Então trata de voltar inteiro pra comprar mais! Sempre que precisar de poções ou quiser vender o que achar nas missões, já sabe onde me encontrar — aqui na Sala de Máquinas.")
            };
        }

        /// <summary>
        /// Dispara o diálogo especial na 1ª vez que o jogador conversa com O Anão na Sala de Máquinas
        /// (gratidão se foi salvo; fúria/ressentimento se foi abandonado na caverna!).
        /// </summary>
        public bool TryTriggerFirstShipEngineRoomDialogue(string protagonistName, out List<DialogueTurn> dialogueLines)
        {
            dialogueLines = null;
            if (!IsPresentInShipEngineRoom)
                return false;
            if (HasPlayedShipGratitudeDialogue)
                return false;

            HasPlayedShipGratitudeDialogue = true;
            dialogueLines = SurvivedAloneWithoutRescue && !IsRescuedToShipEngineRoom
                ? BuildShipEngineRoomAbandonedDialogue(protagonistName)
                : BuildShipEngineRoomGratitudeDialogue(protagonistName);
            return true;
        }
    }
}
