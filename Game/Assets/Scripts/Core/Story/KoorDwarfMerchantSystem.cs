using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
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

        private static readonly float[] AffinityThresholds = MerchantAffinityRules.LevelThresholds;
        private static readonly int[] AffinityDiscountPercents = { 0, 5, 10, 15, 20 };

        public int BaseTradeAffinityLevel
        {
            get
            {
                int lv = 1;
                for (int i = 1; i < AffinityThresholds.Length; i++)
                {
                    if (AffinityXp >= AffinityThresholds[i]) lv = i + 1;
                }
                return lv;
            }
        }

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
            int baseLv = BaseTradeAffinityLevel;
            if (baseLv >= AffinityThresholds.Length) return 1f;
            float curBase = AffinityThresholds[baseLv - 1];
            float nextReq = AffinityThresholds[baseLv];
            float span = Math.Max(0.0001f, nextReq - curBase);
            return Math.Max(0f, Math.Min(1f, (AffinityXp - curBase) / span));
        }

        /// <summary>XP já acumulado dentro do nível-base atual (ex.: 12,4 de 100).</summary>
        public float AffinityXpIntoLevel
        {
            get
            {
                int baseLv = BaseTradeAffinityLevel;
                if (baseLv >= AffinityThresholds.Length) return 0f;
                return Math.Max(0f, AffinityXp - AffinityThresholds[baseLv - 1]);
            }
        }

        /// <summary>XP necessário neste nível-base para chegar ao próximo (0 quando já no máximo).</summary>
        public float AffinityXpSpanForNextLevel
        {
            get
            {
                int baseLv = BaseTradeAffinityLevel;
                if (baseLv >= AffinityThresholds.Length) return 0f;
                return AffinityThresholds[baseLv] - AffinityThresholds[baseLv - 1];
            }
        }

        public void ApplyAffinityLevelPenaltyToHostile(int targetHostileLevel = MinAffinityLevel)
        {
            int clamped = Math.Max(MinAffinityLevel, Math.Min(-1, targetHostileLevel));
            AffinityLevelOffset = clamped - BaseTradeAffinityLevel;
        }

        public void ApplyAffinityLevelDelta(int deltaLevels)
        {
            if (deltaLevels == 0) return;
            int desired = Math.Max(MinAffinityLevel, Math.Min(MaxAffinityLevel, AffinityLevel + deltaLevels));
            AffinityLevelOffset = desired - BaseTradeAffinityLevel;
        }

        public int GetEffectiveBuyUnitPrice(MerchantStockEntry entry)
        {
            if (entry == null) return 0;
            int raw = entry.MerchantUnitPrice;
            int discPct = AffinityDiscountPercent;
            if (discPct == 0) return raw;
            // discPct > 0 => desconto; discPct < 0 => acréscimo (cobra mais caro!)
            return Math.Max(1, (int)Math.Ceiling(raw * (1.0 - discPct / 100.0)));
        }

        /// <summary>COMPRA: fonte principal de afinidade (0,05 XP por Soberano gasto).</summary>
        public void RecordTradeAffinity(int sovereignsVolume)
        {
            AddAffinityXp(MerchantAffinityRules.ComputeBuyXp(sovereignsVolume));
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
            if (units == null || units.Count == 0) return 0f;
            if (dayKey < 0) dayKey = MerchantAffinityRules.CurrentDayKey();
            if (SellXpDayKey != dayKey)
            {
                SellXpDayKey = dayKey;
                SellXpToday = 0f;
            }

            float gain = MerchantAffinityRules.ComputeSellTransactionXp(units);
            float room = Math.Max(0f, MerchantAffinityRules.SellXpDailyCap - SellXpToday);
            if (gain > room) gain = room;
            if (gain <= 0f) return 0f;

            SellXpToday = MerchantAffinityRules.Round(SellXpToday + gain);
            AddAffinityXp(gain);
            return gain;
        }

        public static int ComputeBuybackUnitPrice(int soldUnitSovereigns)
        {
            if (soldUnitSovereigns <= 0) return 1;
            return Math.Max(soldUnitSovereigns + 1, (int)Math.Ceiling(soldUnitSovereigns * BuybackMarkupMultiplier));
        }

        public static int ComputeBuyPrice(int normalBasePrice, float markupMultiplier)
        {
            if (normalBasePrice <= 0) return 1;
            return Math.Max(1, (int)Math.Ceiling(normalBasePrice * Math.Max(0.1f, markupMultiplier)));
        }

        /// <summary>
        /// Regra universal: o vendedor sempre paga 25% do preço normal que o item custa para o jogador comprar (mínimo 1G).
        /// </summary>
        public static int ComputeSellValue(int normalBasePrice)
        {
            if (normalBasePrice <= 0) return 1;
            return Math.Max(1, (int)Math.Floor(normalBasePrice * GlobalSellBackRatio));
        }

        public static int ComputeSellValue(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            return def != null && def.CanSell ? ComputeSellValue(def.BasePrice) : 0;
        }

        public void AddStockEntry(string itemId, int maxStock = -1)
        {
            var def = ItemCatalog.Get(itemId);
            if (def != null && !HistoricalItemRules.CanListInShop(def)) return; // históricos/Pets nunca entram no estoque
            int basePrice = def != null ? Math.Max(1, def.BasePrice) : 40;
            string name = def != null ? def.Name : itemId;
            Stock.Add(new MerchantStockEntry
            {
                ItemId = itemId,
                DisplayName = name,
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
                if (Stock[i] != null && Stock[i].ItemId == itemId)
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
            return discPct == 0 ? raw : Math.Max(1, (int)Math.Ceiling(raw * (1.0 - discPct / 100.0)));
        }

        public bool TryBuyItem(InventorySystem inventory, string itemId, int quantity, out int totalCostGold, out string message)
        {
            totalCostGold = 0;
            var protDef = ItemCatalog.Get(itemId);
            if (protDef != null && !HistoricalItemRules.CanListInShop(protDef))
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
            totalCostGold = unitPrice * quantity;
            if (inventory.Gold < totalCostGold)
            {
                message = $"Soberanos insuficientes ({totalCostGold} Soberanos necessários).";
                return false;
            }

            if (!inventory.TryAddItemWithReason(itemId, quantity, out var rejectReason))
            {
                message = $"Sem espaço/peso no inventário ({rejectReason}).";
                return false;
            }

            inventory.Gold -= totalCostGold;
            if (isLimited)
                entry.RemainingStock -= quantity;
            RecordTradeAffinity(totalCostGold);

            string stockInfo = isLimited ? $" (restam {entry.RemainingStock}/{entry.MaxStock})" : " (estoque ilimitado)";
            message = $"Comprou {quantity}× {entry.DisplayName} de {DisplayName} por {totalCostGold} Soberanos{stockInfo}.";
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
                message = HistoricalItemRules.SellRefusal(def, true);
                return false;
            }

            if (inventory.GetCount(itemId) < quantity)
            {
                message = $"Você não possui {quantity}× {def.Name} para vender.";
                return false;
            }

            if (!inventory.RemoveItem(itemId, quantity))
            {
                message = $"Não foi possível remover {quantity}× {def.Name} do inventário.";
                return false;
            }

            int unitSell = ComputeSellValue(def.BasePrice);
            goldReceived = unitSell * quantity;
            inventory.Gold += goldReceived;
            if (grantAffinity)
                RecordSellAffinity(new List<KeyValuePair<EquipmentRarityTier, int>>
                {
                    new KeyValuePair<EquipmentRarityTier, int>(def.RarityTier, quantity)
                });

            // Registra na 3ª aba BUY BACK (+5% para recomprar enquanto estiver na Nave!)
            if (BuybackItems == null) BuybackItems = new List<MerchantBuybackEntry>();
            int buybackUnit = ComputeBuybackUnitPrice(unitSell);
            var existingBb = BuybackItems.Find(b => b != null && string.Equals(b.ItemId, itemId, StringComparison.OrdinalIgnoreCase) && b.BuybackUnitSovereigns == buybackUnit);
            if (existingBb != null)
            {
                existingBb.Quantity += quantity;
            }
            else
            {
                BuybackItems.Add(new MerchantBuybackEntry
                {
                    ItemId = itemId,
                    DisplayName = def.Name,
                    Quantity = quantity,
                    SoldUnitSovereigns = unitSell,
                    BuybackUnitSovereigns = buybackUnit
                });
            }

            message = $"Vendeu {quantity}× {def.Name} para {DisplayName} por +{goldReceived} Soberanos (25% do valor de compra: {unitSell} Soberanos/un). Disponível em Buy Back (+5%: {buybackUnit} Sob./un).";
            return true;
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
            if (entry == null || entry.Quantity < quantity)
            {
                message = "Quantidade indisponível no Buy Back.";
                return false;
            }

            totalCostSovereigns = entry.BuybackUnitSovereigns * quantity;
            if (inventory.Gold < totalCostSovereigns)
            {
                message = $"Soberanos insuficientes para recompra ({totalCostSovereigns} Soberanos necessários).";
                return false;
            }

            if (!inventory.TryAddItemWithReason(entry.ItemId, quantity, out var rejectReason))
            {
                message = $"Sem espaço/peso no inventário ({rejectReason}).";
                return false;
            }

            inventory.Gold -= totalCostSovereigns;
            entry.Quantity -= quantity;
            if (entry.Quantity <= 0)
                BuybackItems.RemoveAt(buybackIndex);

            message = $"Recomprou {quantity}× {entry.DisplayName} via Buy Back por {totalCostSovereigns} Soberanos (+5% taxa).";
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
    /// Primeiro NPC Comerciante do jogo: "O Anão" na Cidade do Koor (Cenário C de Khar-Dûn).
    /// - Na caverna: compra qualquer item por 25% do valor normal, cobra +50% de juros e limita a 5× Vida / 5× Mana.
    /// - Se for salvo junto com a Cidade do Koor e embarcar na Nave: instala-se na Sala de Máquinas da Nave,
    ///   e por gratidão ao Personagem Principal remove os juros (+50% → 0%) e acaba com o limite de poções (ilimitado!),
    ///   disparando o diálogo especial na primeira conversa na nave.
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
        public const int MaxHealPotionStock = 5;
        public const int MaxManaPotionStock = 5;

        public DwarfMerchantLocation Location = DwarfMerchantLocation.KharDunCavern;
        public bool IsRescuedToShipEngineRoom;
        /// <summary>
        /// True quando o jogador escolheu NÃO salvar a Cidade do Koor: o Anão sobreviveu sozinho pelas
        /// próprias habilidades, caiu para Afinidade Lv. -3 e cobra MAIS CARO em tudo na Sala de Máquinas!
        /// </summary>
        public bool SurvivedAloneWithoutRescue;
        public bool HasPlayedShipGratitudeDialogue;

        /// <summary>True quando o Anão está presente na Sala de Máquinas da Nave (seja salvo ou sobrevivente solo).</summary>
        public bool IsPresentInShipEngineRoom => IsRescuedToShipEngineRoom || SurvivedAloneWithoutRescue || Location == DwarfMerchantLocation.ShipEngineRoom;

        public KoorDwarfMerchantSystem()
        {
            NpcId = MerchantNpcId;
            DisplayName = MerchantDisplayName;
            Location = DwarfMerchantLocation.KharDunCavern;
            BuyMarkupMultiplier = PriceMarkupMultiplier;
            ResetDefaultStock();
        }

        public static int ComputeMarkedUpPrice(int normalBasePrice) =>
            ComputeBuyPrice(normalBasePrice, PriceMarkupMultiplier);

        public void ResetDefaultStock()
        {
            Stock.Clear();
            if (IsPresentInShipEngineRoom)
            {
                BuyMarkupMultiplier = ShipEngineRoomMarkupMultiplier;
                AddStockEntry("pot_heal", maxStock: -1); // Ilimitado na Sala de Máquinas!
                AddStockEntry("pot_mana", maxStock: -1); // Ilimitado na Sala de Máquinas!
                AddStockEntry("pot_oblivion", maxStock: -1); // Poção do Esquecimento (redistribuir atributos salvos)
            }
            else
            {
                BuyMarkupMultiplier = PriceMarkupMultiplier;
                AddStockEntry("pot_heal", MaxHealPotionStock);
                AddStockEntry("pot_mana", MaxManaPotionStock);
                AddStockEntry("pot_oblivion", maxStock: 2);
            }
        }

        /// <summary>
        /// Acionado quando o jogador salva a Cidade do Koor e o Anão embarca para a Sala de Máquinas da Nave:
        /// zera os juros (+50% → 0%) e remove todo limite de estoque de poções!
        /// </summary>
        public void RelocateToShipEngineRoomAfterRescue()
        {
            Location = DwarfMerchantLocation.ShipEngineRoom;
            IsRescuedToShipEngineRoom = true;
            SurvivedAloneWithoutRescue = false;
            DisplayName = ShipEngineRoomDisplayName;
            BuyMarkupMultiplier = ShipEngineRoomMarkupMultiplier;

            if (Stock == null || Stock.Count == 0)
            {
                ResetDefaultStock();
                return;
            }

            for (int i = 0; i < Stock.Count; i++)
            {
                var entry = Stock[i];
                if (entry == null) continue;
                entry.MaxStock = -1;
                entry.RemainingStock = -1;
                entry.MerchantUnitPrice = ComputeBuyPrice(entry.NormalBasePrice, ShipEngineRoomMarkupMultiplier);
            }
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

            if (Stock == null || Stock.Count == 0)
            {
                ResetDefaultStock();
                return;
            }

            for (int i = 0; i < Stock.Count; i++)
            {
                var entry = Stock[i];
                if (entry == null) continue;
                entry.MaxStock = -1;
                entry.RemainingStock = -1;
                entry.MerchantUnitPrice = ComputeBuyPrice(entry.NormalBasePrice, ShipEngineRoomMarkupMultiplier);
            }
        }

        /// <summary>
        /// Sincroniza o estoque de peças &amp; equipamentos 6 Tiers (T1..T5 progressivo) da Oficina/Loja do Anão
        /// na Sala de Máquinas da Nave (preservando sempre Poções de Vida e Mana ilimitadas).
        /// Se foi salvo: 0% juros + desconto de afinidade; se foi abandonado: Afinidade Lv. -3 (+15% mais caro em tudo!).
        /// </summary>
        public int SyncShipBlacksmithEquipmentStock(int heroLevel, int highestChapterUnlocked)
        {
            if (!IsPresentInShipEngineRoom)
                return 0;

            BuyMarkupMultiplier = ShipEngineRoomMarkupMultiplier;
            if (GetEntry("pot_heal") == null) AddStockEntry("pot_heal", maxStock: -1);
            if (GetEntry("pot_mana") == null) AddStockEntry("pot_mana", maxStock: -1);
            if (GetEntry("pot_oblivion") == null) AddStockEntry("pot_oblivion", maxStock: -1);

            var unlockedEquipIds = SixTierLootAndShopCatalog.GetDwarfShipEquipmentIds(heroLevel, highestChapterUnlocked);
            int added = 0;
            for (int i = 0; i < unlockedEquipIds.Count; i++)
            {
                string eqId = unlockedEquipIds[i];
                var existing = GetEntry(eqId);
                if (existing == null)
                {
                    AddStockEntry(eqId, maxStock: -1);
                    added++;
                }
                else
                {
                    existing.MaxStock = -1;
                    existing.RemainingStock = -1;
                    existing.MerchantUnitPrice = ComputeBuyPrice(existing.NormalBasePrice, ShipEngineRoomMarkupMultiplier);
                }
            }
            return added;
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
                    "Mas aqui na nave? Esquece aquele preço salgado. Para quem salvou a minha vida, não existe um único Soberano de juros! Tudo a preço justo normal — e com os destiladores da Sala de Máquinas rodando a todo vapor, acabou o limite de poções. Precisou de dez, vinte ou cinquenta frascos de Vida e de Mana? Pode levar!"),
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
