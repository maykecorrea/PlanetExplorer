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
        public const int MaxAffinityLevel = 5;

        public string NpcId = "npc_generic_merchant";
        public string DisplayName = "Comerciante";
        public float BuyMarkupMultiplier = 1.0f;
        public int AffinityXp = 0;
        public List<MerchantStockEntry> Stock = new List<MerchantStockEntry>();
        public List<MerchantBuybackEntry> BuybackItems = new List<MerchantBuybackEntry>();

        private static readonly int[] AffinityThresholds = { 0, 500, 2000, 6000, 15000 };
        private static readonly int[] AffinityDiscountPercents = { 0, 5, 10, 15, 20 };

        public int AffinityLevel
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

        public int AffinityDiscountPercent => AffinityDiscountPercents[Math.Max(0, Math.Min(AffinityDiscountPercents.Length - 1, AffinityLevel - 1))];

        public int NextAffinityDiscountPercent => AffinityLevel < AffinityDiscountPercents.Length
            ? AffinityDiscountPercents[AffinityLevel]
            : AffinityDiscountPercents[AffinityDiscountPercents.Length - 1];

        public float GetAffinityProgress01()
        {
            int lv = AffinityLevel;
            if (lv >= AffinityThresholds.Length) return 1f;
            int curBase = AffinityThresholds[lv - 1];
            int nextReq = AffinityThresholds[lv];
            int span = Math.Max(1, nextReq - curBase);
            return Math.Max(0f, Math.Min(1f, (float)(AffinityXp - curBase) / span));
        }

        public int GetEffectiveBuyUnitPrice(MerchantStockEntry entry)
        {
            if (entry == null) return 0;
            int raw = entry.MerchantUnitPrice;
            int discPct = AffinityDiscountPercent;
            if (discPct <= 0) return raw;
            return Math.Max(1, (int)Math.Ceiling(raw * (1.0 - discPct / 100.0)));
        }

        public void RecordTradeAffinity(int sovereignsVolume)
        {
            if (sovereignsVolume > 0)
                AffinityXp = Math.Min(1000000, AffinityXp + sovereignsVolume);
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
            return def != null ? ComputeSellValue(def.BasePrice) : 0;
        }

        public void AddStockEntry(string itemId, int maxStock = -1)
        {
            var def = ItemCatalog.Get(itemId);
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
            if (entry != null) return entry.MerchantUnitPrice;
            var def = ItemCatalog.Get(itemId);
            return def != null ? ComputeBuyPrice(def.BasePrice, BuyMarkupMultiplier) : 0;
        }

        public bool TryBuyItem(InventorySystem inventory, string itemId, int quantity, out int totalCostGold, out string message)
        {
            totalCostGold = 0;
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
            RecordTradeAffinity(goldReceived);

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
        public const string ShipEngineRoomLocationId = "ship_engine_room";
        public const string ShipGratitudeSceneId = "conv_anao_sala_maquinas_gratidao";

        public const float PriceMarkupMultiplier = 1.50f;           // +50% na caverna
        public const float ShipEngineRoomMarkupMultiplier = 1.00f;  // 0% de juros na Sala de Máquinas da Nave!
        public const float SellBackRatio = GlobalSellBackRatio;     // 25% do preço normal de compra!
        public const int MaxHealPotionStock = 5;
        public const int MaxManaPotionStock = 5;

        public DwarfMerchantLocation Location = DwarfMerchantLocation.KharDunCavern;
        public bool IsRescuedToShipEngineRoom;
        public bool HasPlayedShipGratitudeDialogue;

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
            if (IsRescuedToShipEngineRoom || Location == DwarfMerchantLocation.ShipEngineRoom)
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
        /// Sincroniza o estoque de peças &amp; equipamentos 6 Tiers (T1..T5 progressivo) da Oficina/Loja do Anão
        /// na Sala de Máquinas da Nave (0% juros, preservando sempre Poções de Vida e Mana ilimitadas).
        /// Só atua se o Anão foi realmente salvo na Cidade do Koor e realocado para a Nave!
        /// </summary>
        public int SyncShipBlacksmithEquipmentStock(int heroLevel, int highestChapterUnlocked)
        {
            if (!IsRescuedToShipEngineRoom || Location != DwarfMerchantLocation.ShipEngineRoom)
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
        /// Dispara o diálogo especial de gratidão na 1ª vez que o jogador conversa com o Anão na Sala de Máquinas.
        /// Retorna true somente na 1ª vez (marcando HasPlayedShipGratitudeDialogue = true para o Save).
        /// </summary>
        public bool TryTriggerFirstShipEngineRoomDialogue(string protagonistName, out List<DialogueTurn> dialogueLines)
        {
            dialogueLines = null;
            if (!IsRescuedToShipEngineRoom || Location != DwarfMerchantLocation.ShipEngineRoom)
                return false;
            if (HasPlayedShipGratitudeDialogue)
                return false;

            HasPlayedShipGratitudeDialogue = true;
            dialogueLines = BuildShipEngineRoomGratitudeDialogue(protagonistName);
            return true;
        }
    }
}
