using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Items
{
    /// <summary>Resultado tipado de uma operação de engaste (a UI formata no idioma do jogador).</summary>
    public enum GemSocketResultCode
    {
        Socketed = 0,
        Replaced = 1,
        Removed = 2,
        InvalidHero = 10,
        NoInventory = 11,
        NotAGem = 12,
        UnknownGem = 13,
        NoItemEquipped = 14,
        NoSockets = 15,
        SocketOutOfRange = 16,
        SocketLocked = 17,
        GemNotOwned = 18,
        SameGemAlreadySocketed = 19,
        SocketAlreadyEmpty = 20,
        BagFull = 21,
        // Cristais do Destino (encaixes dedicados da Espada do Destino, índices 100..106)
        DestinySocketRequiresSword = 30,
        DestinySocketOnlyForCrystal = 31,
        WrongDestinyCrystal = 32,
        CrystalNeedsDestinySocket = 33
    }

    public struct GemSocketResult
    {
        public GemSocketResultCode Code;
        public EquipmentSlot Slot;
        public int SocketIndex;
        public string GemItemId;
        public string PreviousGemItemId;
        public string HostItemId;
        public int RequiredLevel;
        public int HeroLevel;
        public int UnlockedSockets;
        /// <summary>Cristal exigido pelo encaixe do destino (preenchido em WrongDestinyCrystal).</summary>
        public string RequiredGemItemId;
        /// <summary>Verdadeiro quando o rollback falhou por bolsa cheia/pesada e a gema foi preservada na caixa de transbordo.</summary>
        public bool SavedToOverflow;

        public bool Success => Code == GemSocketResultCode.Socketed
                               || Code == GemSocketResultCode.Replaced
                               || Code == GemSocketResultCode.Removed;
    }

    /// <summary>Estado visual de um encaixe de um item equipado.</summary>
    public sealed class GemSocketView
    {
        public int Index;
        public bool Unlocked;
        public int UnlockLevel;   // > 0 somente para encaixes bloqueados de Arma Única
        public string GemItemId;  // null = vazio
        public bool IsEmpty => string.IsNullOrEmpty(GemItemId);
        /// <summary>Encaixe do destino da Espada do Destino (aceita só o seu cristal).</summary>
        public bool IsDestiny;
        /// <summary>Cristal que este encaixe do destino aceita (id do item).</summary>
        public string DestinyCrystalId;
        public int DestinyFragmentNumber;
        /// <summary>Encaixe do destino: o jogador já obteve o cristal (bolsa ou engastado). Falso = silhueta bloqueada.</summary>
        public bool DestinyObtained;
        /// <summary>Número exibido ao jogador (1..N para encaixes comuns, 1..7 para os do destino).</summary>
        public int DisplayNumber => IsDestiny ? Index - DestinyCrystalGems.DestinySocketBase + 1 : Index + 1;
    }

    /// <summary>Linha de prévia de atributo (atual → projetado), igual ao comparador de equipamento.</summary>
    public sealed class GemStatPreviewLine
    {
        public string Key;
        public string Label;
        public float Current;
        public float Projected;
        public bool IsPercent;
        public float Delta => Projected - Current;
        public bool HasChange => Math.Abs(Delta) > (IsPercent ? 0.05f : 0.5f);
    }

    /// <summary>Soma bruta dos bônus das gemas ATIVAS de um herói (mesma regra usada pelo servidor).</summary>
    public sealed class GemBonusTotals
    {
        public int Count;
        public int Atk, Mag, Def, MDef, Str, Int, Dex, Sta, Speed, MaxHp, MaxMp;
        public float Crit, Hit, AttackSpeed, ElementalResist, DebuffResist;
    }

    public sealed class GemSanitizeReport
    {
        public int Adopted;        // entradas antigas sem HostItemId vinculadas ao item equipado
        public int Returned;       // gemas devolvidas à bolsa (item trocado/ausente, encaixe inválido ou duplicado)
        public int DroppedInvalid; // ids que não são gemas (descartados: não existem no catálogo)
        public int KeptPending;    // gemas órfãs mantidas porque a bolsa estava cheia (não contam atributos)
        public bool Changed => Adopted + Returned + DroppedInvalid > 0;
    }

    // ---------------------------------------------------------------------------------------------
    // Manifesto de engastes enviado junto do save para a VPS validar (o save em si vai cifrado).
    // ---------------------------------------------------------------------------------------------
    [Serializable] public sealed class GemManifestEquipped { public string slot; public string itemId; }
    [Serializable] public sealed class GemManifestSocket { public string slot; public int index; public string gem; public string host; }
    [Serializable] public sealed class GemManifestBagEntry { public string id; public int qty; }

    [Serializable]
    public sealed class GemManifestHero
    {
        public string heroId;
        public int level;
        public List<GemManifestEquipped> equipped = new List<GemManifestEquipped>();
        public List<GemManifestSocket> sockets = new List<GemManifestSocket>();
    }

    [Serializable]
    public sealed class GemLoadoutManifest
    {
        public int v = 1;
        public List<GemManifestHero> heroes = new List<GemManifestHero>();
        public List<GemManifestBagEntry> bag = new List<GemManifestBagEntry>();
    }

    /// <summary>
    /// Regras oficiais do Engaste de Gemas (fonte única para UI, Forja, save/load e o espelho do servidor
    /// em Server/gem_sockets.mjs):
    /// 1. Só ids gem_{familia}_t{1..6} cabem num encaixe; qualquer família encaixa em qualquer equipamento.
    /// 2. Encaixes por item = ItemDefinition.GemSlots (0..5). Arma Única T6 tem 5 encaixes que despertam
    ///    pelo nível do herói (Nv.15/30/50/70/85).
    /// 3. Uma gema por encaixe. Engastar consome 1 gema da bolsa e vincula a gema ao item equipado (HostItemId).
    /// 4. Remover: a gema volta INTACTA à bolsa, sem custo. Trocar: a nova entra e a antiga volta à bolsa.
    /// 5. Desequipar ou substituir o item devolve TODAS as gemas dele à bolsa (gemas não ficam presas a itens
    ///    na bolsa, pois o inventário empilha itens por id, sem instância).
    /// 6. Se a bolsa não comportar a devolução (peso/espaço), a operação inteira é recusada (nada se perde).
    /// 7. Só gemas ativas (item ainda equipado, mesmo HostItemId, encaixe desperto) somam atributos.
    /// </summary>
    public static class GemSocketRules
    {
        public const int MaxSocketsPerItem = GemSocketManager.MaxSocketsPerItem;

        /// <summary>Slots que podem hospedar gemas (todos os 14 espaços equipáveis de herói).</summary>
        public static readonly EquipmentSlot[] SocketableSlots =
        {
            EquipmentSlot.Weapon, EquipmentSlot.Shield, EquipmentSlot.Armor,
            EquipmentSlot.Forearm, EquipmentSlot.Arm, EquipmentSlot.LegShinKnee, EquipmentSlot.Feet,
            EquipmentSlot.Headpiece, EquipmentSlot.Necklace, EquipmentSlot.Ring, EquipmentSlot.Ring2,
            EquipmentSlot.Gloves, EquipmentSlot.HiddenWeapon, EquipmentSlot.Pet
        };

        /// <summary>Gema comum (gem_*) ou Cristal do Destino — tudo que pode ocupar um encaixe.</summary>
        public static bool IsSocketableId(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            string clean = itemId.Trim();
            return GemSocketManager.IsGem(clean)
                || DestinyCrystalGems.IsDestinyCrystal(clean)
                || DestinyCrystalCatalog.GetById(clean) != null;
        }

        public static bool IsEntryActive(CombatUnitState unit, EquippedGemSocketEntry entry)
        {
            if (unit == null || entry == null || string.IsNullOrEmpty(entry.GemItemId)) return false;
            if (!IsSocketableId(entry.GemItemId)) return false;
            string equippedId = EquipmentManager.GetEquippedItemId(unit, entry.Slot);
            if (string.IsNullOrEmpty(equippedId)) return false;
            if (!string.IsNullOrEmpty(entry.HostItemId) && !string.Equals(entry.HostItemId, equippedId, StringComparison.OrdinalIgnoreCase))
                return false;
            return IsPlacementValid(entry.Slot, equippedId, entry.SocketIndex, entry.GemItemId, GemSocketManager.GetUnlockedSlotCount(unit, entry.Slot));
        }

        /// <summary>Regra estrutural de encaixe (sem posse/bolsa): índice, tipo de gema e host compatíveis.</summary>
        public static bool IsPlacementValid(EquipmentSlot slot, string hostItemId, int socketIndex, string gemItemId, int unlockedNormalSockets)
        {
            bool crystal = DestinyCrystalGems.IsDestinyCrystal(gemItemId);
            if (DestinyCrystalGems.IsDestinySocketIndex(socketIndex))
            {
                if (!crystal || slot != EquipmentSlot.Weapon || !DestinyCrystalGems.IsSwordOfDestiny(hostItemId)) return false;
                var exp = DestinyCrystalGems.ExpectedCrystalForSocket(socketIndex);
                return exp != null && string.Equals(exp.CrystalId, gemItemId, StringComparison.OrdinalIgnoreCase);
            }
            if (crystal || !GemSocketManager.IsGem(gemItemId)) return false;
            return socketIndex >= 0 && socketIndex < unlockedNormalSockets;
        }

        private static bool HostMatches(CombatUnitState unit, EquippedGemSocketEntry entry)
        {
            if (entry == null) return false;
            string equippedId = EquipmentManager.GetEquippedItemId(unit, entry.Slot);
            if (string.IsNullOrEmpty(equippedId)) return false;
            return string.IsNullOrEmpty(entry.HostItemId) || string.Equals(entry.HostItemId, equippedId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Gema ativa em (slot, encaixe) — ignora gemas de um item anterior.</summary>
        public static string GetActiveGemId(CombatUnitState unit, EquipmentSlot slot, int socketIndex)
        {
            if (unit?.SocketedGems == null || socketIndex < 0) return null;
            for (int i = 0; i < unit.SocketedGems.Count; i++)
            {
                var e = unit.SocketedGems[i];
                if (e != null && e.Slot == slot && e.SocketIndex == socketIndex && !string.IsNullOrEmpty(e.GemItemId) && HostMatches(unit, e))
                    return e.GemItemId;
            }
            return null;
        }

        public static List<GemSocketView> GetSocketViews(CombatUnitState unit, EquipmentSlot slot)
        {
            var list = new List<GemSocketView>(MaxSocketsPerItem);
            if (unit == null) return list;
            int max = GemSocketManager.GetMaxPossibleSlotCount(unit, slot);
            int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, slot);
            string equippedId = EquipmentManager.GetEquippedItemId(unit, slot);
            bool unique = UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(ItemCatalog.Get(equippedId));
            for (int i = 0; i < max; i++)
            {
                bool open = i < unlocked;
                list.Add(new GemSocketView
                {
                    Index = i,
                    Unlocked = open,
                    UnlockLevel = !open && unique ? GemSocketManager.GetNextUnlockLevelForUniqueWeaponSocket(i) : 0,
                    GemItemId = open ? GetActiveGemId(unit, slot, i) : null
                });
            }
            return list;
        }

        /// <summary>
        /// Os 7 encaixes do destino da Espada do Destino equipada (vazio se o herói não empunha a espada).
        /// DestinyObtained usa a posse real do cristal (bolsa + encaixes do grupo).
        /// </summary>
        public static List<GemSocketView> GetDestinySocketViews(CombatUnitState unit, InventorySystem inv, IEnumerable<CombatUnitState> party)
        {
            var list = new List<GemSocketView>(DestinyCrystalGems.SocketCount);
            if (unit == null || !DestinyCrystalGems.IsSwordOfDestiny(EquipmentManager.GetEquippedItemId(unit, EquipmentSlot.Weapon))) return list;
            var units = new List<CombatUnitState>();
            if (party != null) foreach (var u in party) if (u != null && !units.Contains(u)) units.Add(u);
            if (!units.Contains(unit)) units.Add(unit);
            foreach (var d in DestinyCrystalGems.OrderedBySocket())
            {
                int idx = DestinyCrystalGems.SocketIndexFor(d);
                list.Add(new GemSocketView
                {
                    Index = idx,
                    Unlocked = true,
                    UnlockLevel = 0,
                    GemItemId = GetActiveGemId(unit, EquipmentSlot.Weapon, idx),
                    IsDestiny = true,
                    DestinyCrystalId = d.CrystalId,
                    DestinyFragmentNumber = d.FragmentNumber,
                    DestinyObtained = DestinyCrystalGems.IsObtained(d.CrystalId, inv, units)
                });
            }
            return list;
        }

        public static int CountEmptyOpenSockets(CombatUnitState unit, EquipmentSlot slot)
        {
            int n = 0;
            foreach (var v in GetSocketViews(unit, slot))
                if (v.Unlocked && v.IsEmpty) n++;
            return n;
        }

        // -----------------------------------------------------------------------------------------
        // ENGASTAR / TROCAR
        // -----------------------------------------------------------------------------------------
        public static GemSocketResult TrySocket(CombatUnitState unit, EquipmentSlot slot, int socketIndex, string gemItemId, InventorySystem inv)
        {
            var r = new GemSocketResult { Slot = slot, SocketIndex = socketIndex, GemItemId = gemItemId, HeroLevel = unit?.Level ?? 0 };
            if (unit == null) return Fail(ref r, GemSocketResultCode.InvalidHero);
            if (inv == null) return Fail(ref r, GemSocketResultCode.NoInventory);
            bool isCrystal = DestinyCrystalGems.IsDestinyCrystal(gemItemId);
            if (!GemSocketManager.IsGem(gemItemId) && !isCrystal) return Fail(ref r, GemSocketResultCode.NotAGem);
            if (ItemCatalog.Get(gemItemId) == null) return Fail(ref r, GemSocketResultCode.UnknownGem);

            string equippedId = EquipmentManager.GetEquippedItemId(unit, slot);
            r.HostItemId = equippedId;
            if (string.IsNullOrEmpty(equippedId)) return Fail(ref r, GemSocketResultCode.NoItemEquipped);

            if (DestinyCrystalGems.IsDestinySocketIndex(socketIndex))
            {
                // Encaixe do destino: só na Espada do Destino e só o cristal correspondente.
                r.UnlockedSockets = DestinyCrystalGems.SocketCount;
                if (slot != EquipmentSlot.Weapon || !DestinyCrystalGems.IsSwordOfDestiny(equippedId))
                    return Fail(ref r, GemSocketResultCode.DestinySocketRequiresSword);
                if (!isCrystal) return Fail(ref r, GemSocketResultCode.DestinySocketOnlyForCrystal);
                var expected = DestinyCrystalGems.ExpectedCrystalForSocket(socketIndex);
                if (expected == null || !string.Equals(expected.CrystalId, gemItemId, StringComparison.OrdinalIgnoreCase))
                {
                    r.RequiredGemItemId = expected?.CrystalId;
                    return Fail(ref r, GemSocketResultCode.WrongDestinyCrystal);
                }
            }
            else
            {
            if (isCrystal) return Fail(ref r, GemSocketResultCode.CrystalNeedsDestinySocket);
            int max = GemSocketManager.GetMaxPossibleSlotCount(unit, slot);
            int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, slot);
            r.UnlockedSockets = unlocked;
            if (max <= 0) return Fail(ref r, GemSocketResultCode.NoSockets);
            if (socketIndex < 0 || socketIndex >= max) return Fail(ref r, GemSocketResultCode.SocketOutOfRange);
            if (socketIndex >= unlocked)
            {
                r.RequiredLevel = GemSocketManager.GetNextUnlockLevelForUniqueWeaponSocket(socketIndex);
                return Fail(ref r, GemSocketResultCode.SocketLocked);
            }
            }
            if (inv.GetCount(gemItemId) <= 0) return Fail(ref r, GemSocketResultCode.GemNotOwned);

            if (unit.SocketedGems == null) unit.SocketedGems = new List<EquippedGemSocketEntry>();
            var existing = unit.SocketedGems.Find(e => e != null && e.Slot == slot && e.SocketIndex == socketIndex);
            string previous = existing != null && !string.IsNullOrEmpty(existing.GemItemId) ? existing.GemItemId : null;
            bool previousIsGem = previous != null && IsSocketableId(previous);
            if (previous != null && HostMatches(unit, existing) && string.Equals(previous, gemItemId, StringComparison.OrdinalIgnoreCase))
                return Fail(ref r, GemSocketResultCode.SameGemAlreadySocketed);

            if (previousIsGem)
            {
                if (ItemCatalog.Get(previous) == null)
                    return Fail(ref r, GemSocketResultCode.UnknownGem);
                if (!CanFitItemsAfterRemoval(inv, gemItemId, 1, previous, 1))
                    return Fail(ref r, GemSocketResultCode.BagFull);
            }

            var removedParts = SnapshotRemovedStacks(inv, gemItemId, 1);
            if (!inv.RemoveItem(gemItemId, 1)) return Fail(ref r, GemSocketResultCode.GemNotOwned);
            if (previousIsGem && !inv.AddItem(previous, 1))
            {
                r.SavedToOverflow = RollbackRemovedStacks(inv, gemItemId, removedParts);
                return Fail(ref r, GemSocketResultCode.BagFull);
            }

            if (existing != null)
            {
                existing.GemItemId = gemItemId;
                existing.HostItemId = equippedId;
            }
            else
            {
                unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = slot, SocketIndex = socketIndex, GemItemId = gemItemId, HostItemId = equippedId });
            }
            ClampVitals(unit);
            r.PreviousGemItemId = previousIsGem ? previous : null;
            r.Code = previousIsGem ? GemSocketResultCode.Replaced : GemSocketResultCode.Socketed;
            return r;
        }

        // -----------------------------------------------------------------------------------------
        // REMOVER (devolve intacta à bolsa)
        // -----------------------------------------------------------------------------------------
        public static GemSocketResult TryUnsocket(CombatUnitState unit, EquipmentSlot slot, int socketIndex, InventorySystem inv)
        {
            var r = new GemSocketResult { Slot = slot, SocketIndex = socketIndex, HeroLevel = unit?.Level ?? 0 };
            if (unit == null) return Fail(ref r, GemSocketResultCode.InvalidHero);
            if (inv == null) return Fail(ref r, GemSocketResultCode.NoInventory);
            r.HostItemId = EquipmentManager.GetEquippedItemId(unit, slot);
            if (unit.SocketedGems == null) return Fail(ref r, GemSocketResultCode.SocketAlreadyEmpty);
            int idx = unit.SocketedGems.FindIndex(e => e != null && e.Slot == slot && e.SocketIndex == socketIndex && !string.IsNullOrEmpty(e.GemItemId));
            if (idx < 0) return Fail(ref r, GemSocketResultCode.SocketAlreadyEmpty);

            string gemId = unit.SocketedGems[idx].GemItemId;
            r.GemItemId = gemId;
            if (IsSocketableId(gemId) && !inv.AddItem(gemId, 1)) return Fail(ref r, GemSocketResultCode.BagFull);
            unit.SocketedGems.RemoveAt(idx);
            ClampVitals(unit);
            r.Code = GemSocketResultCode.Removed;
            return r;
        }

        /// <summary>
        /// Devolve TODAS as gemas dos slots informados à bolsa de forma transacional.
        /// Se qualquer gema não couber, desfaz tudo e retorna false (entradas intactas).
        /// </summary>
        public static bool TryReturnAllGemsFromSlots(CombatUnitState unit, InventorySystem inv, IList<EquipmentSlot> slots, out List<EquippedGemSocketEntry> returned)
        {
            returned = new List<EquippedGemSocketEntry>();
            if (unit?.SocketedGems == null || slots == null || slots.Count == 0) return true;
            var targets = new List<EquippedGemSocketEntry>();
            for (int i = 0; i < unit.SocketedGems.Count; i++)
            {
                var e = unit.SocketedGems[i];
                if (e != null && slots.Contains(e.Slot)) targets.Add(e);
            }
            if (targets.Count == 0) return true;
            if (inv == null) return false;

            var toReturnIds = new List<string>();
            foreach (var e in targets)
            {
                if (string.IsNullOrWhiteSpace(e.GemItemId)) continue;
                string clean = e.GemItemId.Trim();
                if (IsSocketableId(clean))
                    toReturnIds.Add(clean);
            }
            if (toReturnIds.Count > 0 && !CanFitMultipleItems(inv, toReturnIds))
                return false;

            var added = new List<string>();
            foreach (var e in targets)
            {
                if (string.IsNullOrWhiteSpace(e.GemItemId)) continue;
                string clean = e.GemItemId.Trim();
                if (!IsSocketableId(clean)) continue;
                if (!inv.AddItem(clean, 1))
                {
                    foreach (var a in added)
                    {
                        if (!inv.RemoveItem(a, 1))
                            TryRemoveOneFromOverflow(inv, a);
                    }
                    return false;
                }
                added.Add(clean);
            }
            foreach (var e in targets)
            {
                unit.SocketedGems.Remove(e);
                if (!string.IsNullOrWhiteSpace(e.GemItemId) && IsSocketableId(e.GemItemId.Trim())) returned.Add(e);
            }
            ClampVitals(unit);
            return true;
        }

        /// <summary>Desfaz <see cref="TryReturnAllGemsFromSlots"/> (usado quando a troca de item falha depois).</summary>
        public static void RestoreReturnedGems(CombatUnitState unit, InventorySystem inv, List<EquippedGemSocketEntry> returned)
        {
            if (unit == null || inv == null || returned == null || returned.Count == 0) return;
            if (unit.SocketedGems == null) unit.SocketedGems = new List<EquippedGemSocketEntry>();
            bool restoredAny = false;
            foreach (var e in returned)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.GemItemId)) continue;
                string clean = e.GemItemId.Trim();
                bool removed = inv.RemoveItem(clean, 1) || TryRemoveOneFromOverflow(inv, clean);
                if (!removed) continue; // evita duplicar gema caso não esteja mais na bolsa/transbordo
                unit.SocketedGems.Add(e);
                restoredAny = true;
            }
            if (restoredAny) ClampVitals(unit);
        }

        // -----------------------------------------------------------------------------------------
        // PRÉ-CHECAGEM ATÔMICA DE CAPACIDADE E ROLLBACK SEGURO (sem perda nem duplicação)
        // -----------------------------------------------------------------------------------------
        internal static bool CanFitItemsAfterRemoval(InventorySystem inv, string removeItemId, int removeQty, string addItemId, int addQty)
        {
            if (string.IsNullOrEmpty(addItemId) || addQty <= 0) return false;
            return CanFitBatchAfterRemoval(inv, removeItemId, removeQty, new[] { (addItemId, addQty) });
        }

        internal static bool CanFitMultipleItems(InventorySystem inv, IList<string> addItemIds)
        {
            if (addItemIds == null || addItemIds.Count == 0) return true;
            var batch = new List<(string itemId, int qty)>(addItemIds.Count);
            for (int i = 0; i < addItemIds.Count; i++)
                batch.Add((addItemIds[i], 1));
            return CanFitBatchAfterRemoval(inv, null, 0, batch);
        }

        public static bool CanFitItemsInInventory(InventorySystem inv, IList<string> addItemIds) =>
            CanFitMultipleItems(inv, addItemIds);

        private static ItemDefinition ResolveItemDef(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            return ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
        }

        private static bool IsZeroSpaceCompartmentDef(ItemDefinition def)
        {
            return def != null && (HistoricalItemRules.IsHistorical(def)
                || HistoricalItemRules.IsPet(def)
                || InventorySystem.IsFarmItem(def));
        }

        private static bool CanFitBatchAfterRemoval(
            InventorySystem inv,
            string removeItemId,
            int removeQty,
            IList<(string itemId, int qty)> addItems)
        {
            if (inv == null || addItems == null || addItems.Count == 0) return false;
            var stacks = inv.Stacks;
            int stackCount = stacks != null ? stacks.Count : 0;
            int[] origQty = new int[stackCount];
            int[] simQty = new int[stackCount];
            for (int i = 0; i < stackCount; i++)
            {
                int q = (stacks[i] != null && stacks[i].Quantity > 0) ? stacks[i].Quantity : 0;
                origQty[i] = q;
                simQty[i] = q;
            }

            int toRemove = Math.Max(0, removeQty);
            if (toRemove > 0)
            {
                if (string.IsNullOrEmpty(removeItemId)) return false;
                if (HistoricalItemRules.IsHistorical(ResolveItemDef(removeItemId)) && inv.HistoricalStacks != null)
                {
                    for (int i = inv.HistoricalStacks.Count - 1; i >= 0 && toRemove > 0; i--)
                    {
                        var hs = inv.HistoricalStacks[i];
                        if (hs == null || hs.Quantity <= 0 || !string.Equals(hs.ItemId, removeItemId, StringComparison.OrdinalIgnoreCase)) continue;
                        int take = Math.Min(toRemove, hs.Quantity);
                        toRemove -= take;
                    }
                }
                for (int i = stackCount - 1; i >= 0 && toRemove > 0; i--)
                {
                    var s = stacks[i];
                    if (s == null || simQty[i] <= 0 || s.ItemId != removeItemId) continue;
                    int take = Math.Min(toRemove, simQty[i]);
                    simQty[i] -= take;
                    toRemove -= take;
                }
                if (toRemove > 0) return false;
            }

            for (int i = 0; i < addItems.Count; i++)
            {
                if (addItems[i].qty <= 0 || string.IsNullOrEmpty(addItems[i].itemId) || ResolveItemDef(addItems[i].itemId) == null)
                    return false;
            }

            if (inv.InfiniteBackpack) return true;

            bool hasOverflowPending = inv.GetOverflowQuantity() > 0;
            int[] gridQty = hasOverflowPending ? origQty : simQty;
            int[] weightQty = hasOverflowPending ? origQty : simQty;

            double baseWeight = 0d;
            for (int i = 0; i < stackCount; i++)
            {
                if (weightQty[i] <= 0) continue;
                var def = ResolveItemDef(stacks[i]?.ItemId);
                if (IsZeroSpaceCompartmentDef(def)) continue;
                float unitW = def != null ? Math.Max(0f, def.Weight) : 0.25f;
                baseWeight += (double)unitW * weightQty[i];
            }
            double totalWeight = Math.Round(baseWeight, 2);
            bool anyBagItemToAdd = false;
            for (int i = 0; i < addItems.Count; i++)
            {
                var addDef = ResolveItemDef(addItems[i].itemId);
                if (IsZeroSpaceCompartmentDef(addDef)) continue;
                anyBagItemToAdd = true;
                totalWeight += (double)Math.Max(0f, addDef.Weight) * (long)addItems[i].qty;
            }
            if (!anyBagItemToAdd)
                return true;
            if (totalWeight > (double)inv.MaxWeight + 0.0001d)
                return false;

            int liveStacks = 0;
            for (int i = 0; i < stackCount; i++)
            {
                if (gridQty[i] <= 0) continue;
                var def = ResolveItemDef(stacks[i]?.ItemId);
                if (IsZeroSpaceCompartmentDef(def)) continue;
                liveStacks++;
            }

            bool syncedPlacements = inv.GridPlacements != null && inv.GridPlacements.Count == stackCount;
            int rows = Math.Max(InventorySystem.GridRows, inv.EffectiveGridRows);
            bool[,] occupied = new bool[InventorySystem.GridColumns, rows];
            if (inv.GridPlacements != null)
            {
                int pCount = inv.GridPlacements.Count;
                for (int i = 0; i < pCount; i++)
                {
                    if (syncedPlacements && gridQty[i] <= 0) continue;
                    var p = inv.GridPlacements[i];
                    if (p == null || p.Quantity <= 0) continue;
                    if (IsZeroSpaceCompartmentDef(ResolveItemDef(p.ItemId))) continue;
                    MarkOccupied(occupied, p.GridX, p.GridY, Math.Max(1, p.Width), Math.Max(1, p.Height));
                }
            }

            var simAdded = new List<(string itemId, int qty, int maxStack)>();
            for (int a = 0; a < addItems.Count; a++)
            {
                string addId = addItems[a].itemId;
                var addDef = ResolveItemDef(addId);
                if (IsZeroSpaceCompartmentDef(addDef)) continue;
                addId = !string.IsNullOrEmpty(addDef.Id) ? addDef.Id : addId;
                int maxStack = Math.Max(1, addDef.MaxStack);
                int itemW = Math.Max(1, addDef.GridWidth);
                int itemH = Math.Max(1, addDef.GridHeight);
                long remaining = addItems[a].qty;

                for (int i = 0; i < stackCount && remaining > 0; i++)
                {
                    var s = stacks[i];
                    if (s == null || simQty[i] <= 0) continue;
                    if (s.ItemId == addId && s.Quality == ItemQuality.Normal && simQty[i] < maxStack)
                    {
                        int add = (int)Math.Min(remaining, (long)maxStack - simQty[i]);
                        simQty[i] += add;
                        remaining -= add;
                    }
                }

                for (int i = 0; i < simAdded.Count && remaining > 0; i++)
                {
                    if (simAdded[i].itemId == addId && simAdded[i].qty < simAdded[i].maxStack)
                    {
                        int add = (int)Math.Min(remaining, (long)simAdded[i].maxStack - simAdded[i].qty);
                        simAdded[i] = (simAdded[i].itemId, simAdded[i].qty + add, simAdded[i].maxStack);
                        remaining -= add;
                    }
                }

                while (remaining > 0)
                {
                    if (liveStacks + 1 > inv.MaxSlots) return false;
                    if (!TryFindOpenCell(occupied, itemW, itemH, out int gx, out int gy)) return false;
                    MarkOccupied(occupied, gx, gy, itemW, itemH);
                    int chunk = (int)Math.Min(remaining, (long)maxStack);
                    simAdded.Add((addId, chunk, maxStack));
                    liveStacks++;
                    remaining -= chunk;
                }
            }
            return true;
        }

        internal static List<(ItemQuality quality, int qty)> SnapshotRemovedStacks(InventorySystem inv, string itemId, int quantity)
        {
            var snapshot = new List<(ItemQuality quality, int qty)>();
            if (inv == null || string.IsNullOrEmpty(itemId) || quantity <= 0) return snapshot;
            int remaining = quantity;
            if (HistoricalItemRules.IsHistorical(ResolveItemDef(itemId)) && inv.HistoricalStacks != null)
            {
                for (int i = inv.HistoricalStacks.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    var hs = inv.HistoricalStacks[i];
                    if (hs == null || hs.Quantity <= 0 || !string.Equals(hs.ItemId, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                    int take = Math.Min(remaining, hs.Quantity);
                    snapshot.Add((hs.Quality, take));
                    remaining -= take;
                }
            }
            if (inv.Stacks != null)
            {
                for (int i = inv.Stacks.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    var s = inv.Stacks[i];
                    if (s == null || s.Quantity <= 0 || s.ItemId != itemId) continue;
                    int take = Math.Min(remaining, s.Quantity);
                    snapshot.Add((s.Quality, take));
                    remaining -= take;
                }
            }
            return snapshot;
        }

        /// <summary>
        /// Tenta devolver ao inventário os itens removidos previamente. Se algum falhar (ex.: mochila cheia/pesada),
        /// preserva em <see cref="InventorySystem.OverflowMailbox"/> e retorna true (indicando uso do transbordo).
        /// </summary>
        internal static bool RollbackRemovedStacks(InventorySystem inv, string itemId, List<(ItemQuality quality, int qty)> removedParts)
        {
            if (inv == null || string.IsNullOrEmpty(itemId) || removedParts == null || removedParts.Count == 0) return false;
            bool overflowed = false;
            for (int i = 0; i < removedParts.Count; i++)
            {
                var part = removedParts[i];
                if (part.qty <= 0) continue;
                if (!inv.AddItem(itemId, part.qty, part.quality))
                {
                    if (inv.OverflowMailbox == null) inv.OverflowMailbox = new List<ItemStack>();
                    inv.OverflowMailbox.Add(new ItemStack { ItemId = itemId, Quality = part.quality, Quantity = part.qty });
                    overflowed = true;
                }
            }
            return overflowed;
        }

        private static bool TryRemoveOneFromOverflow(InventorySystem inv, string itemId)
        {
            if (inv?.OverflowMailbox == null || string.IsNullOrWhiteSpace(itemId)) return false;
            string cleanId = itemId.Trim();
            for (int i = inv.OverflowMailbox.Count - 1; i >= 0; i--)
            {
                var st = inv.OverflowMailbox[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrWhiteSpace(st.ItemId)) continue;
                if (!string.Equals(st.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                st.Quantity--;
                if (st.Quantity <= 0) inv.OverflowMailbox.RemoveAt(i);
                return true;
            }
            return false;
        }

        private static bool TryFindOpenCell(bool[,] matrix, int w, int h, out int x, out int y)
        {
            int cols = matrix.GetLength(0);
            int rows = matrix.GetLength(1);
            for (int gy = 0; gy <= rows - h; gy++)
            {
                for (int gx = 0; gx <= cols - w; gx++)
                {
                    bool free = true;
                    for (int dy = 0; dy < h && free; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                        {
                            if (matrix[gx + dx, gy + dy]) { free = false; break; }
                        }
                    }
                    if (free) { x = gx; y = gy; return true; }
                }
            }
            x = -1;
            y = -1;
            return false;
        }

        private static void MarkOccupied(bool[,] matrix, int gx, int gy, int w, int h)
        {
            int cols = matrix.GetLength(0);
            int rows = matrix.GetLength(1);
            for (int dy = 0; dy < h; dy++)
            {
                int py = gy + dy;
                if (py < 0 || py >= rows) continue;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = gx + dx;
                    if (px < 0 || px >= cols) continue;
                    matrix[px, py] = true;
                }
            }
        }

        // -----------------------------------------------------------------------------------------
        // SANITIZAÇÃO (save antigo / adulterado / offline) — idempotente
        // -----------------------------------------------------------------------------------------
        public static GemSanitizeReport SanitizeUnit(CombatUnitState unit, InventorySystem inv)
        {
            var rep = new GemSanitizeReport();
            if (unit?.SocketedGems == null) return rep;
            var seen = new HashSet<long>();
            for (int i = 0; i < unit.SocketedGems.Count; i++)
            {
                var e = unit.SocketedGems[i];
                if (e == null || string.IsNullOrEmpty(e.GemItemId))
                {
                    unit.SocketedGems.RemoveAt(i--);
                    continue;
                }
                if (!IsSocketableId(e.GemItemId) || ItemCatalog.Get(e.GemItemId) == null)
                {
                    unit.SocketedGems.RemoveAt(i--);
                    rep.DroppedInvalid++;
                    continue;
                }

                string equippedId = EquipmentManager.GetEquippedItemId(unit, e.Slot);
                bool hostOk = !string.IsNullOrEmpty(equippedId)
                              && (string.IsNullOrEmpty(e.HostItemId) || string.Equals(e.HostItemId, equippedId, StringComparison.OrdinalIgnoreCase));
                int unlocked = hostOk ? GemSocketManager.GetUnlockedSlotCount(unit, e.Slot) : 0;
                bool indexOk = hostOk && IsPlacementValid(e.Slot, equippedId, e.SocketIndex, e.GemItemId, unlocked);
                long key = ((long)e.Slot << 8) | (uint)Math.Max(0, Math.Min(255, e.SocketIndex));
                bool structurallyOk = hostOk && indexOk;
                bool unique = !structurallyOk || seen.Add(key);

                if (structurallyOk && unique)
                {
                    if (string.IsNullOrEmpty(e.HostItemId))
                    {
                        e.HostItemId = equippedId;
                        rep.Adopted++;
                    }
                    continue;
                }

                if (inv != null && inv.AddItem(e.GemItemId, 1))
                {
                    unit.SocketedGems.RemoveAt(i--);
                    rep.Returned++;
                }
                else
                {
                    rep.KeptPending++; // inativa (não soma atributos) até haver espaço; nunca destruída
                }
            }
            if (rep.Changed) ClampVitals(unit);
            return rep;
        }

        public static GemSanitizeReport SanitizeParty(IEnumerable<CombatUnitState> units, InventorySystem inv)
        {
            var total = new GemSanitizeReport();
            if (units == null) return total;
            var unitList = new List<CombatUnitState>();
            foreach (var u in units) if (u != null && !unitList.Contains(u)) unitList.Add(u);
            foreach (var u in unitList)
            {
                var r = SanitizeUnit(u, inv);
                total.Adopted += r.Adopted;
                total.Returned += r.Returned;
                total.DroppedInvalid += r.DroppedInvalid;
                total.KeptPending += r.KeptPending;
            }
            // Cristais do Destino são únicos: cópias engastadas em mais de um herói (save adulterado) são descartadas.
            var crystalSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in unitList)
            {
                if (u.SocketedGems == null) continue;
                for (int i = 0; i < u.SocketedGems.Count; i++)
                {
                    var e = u.SocketedGems[i];
                    if (e == null || !DestinyCrystalGems.IsDestinyCrystal(e.GemItemId)) continue;
                    if (crystalSeen.Add(e.GemItemId)) continue;
                    u.SocketedGems.RemoveAt(i--);
                    total.DroppedInvalid++;
                }
            }
            return total;
        }

        // -----------------------------------------------------------------------------------------
        // MATEMÁTICA DE ATRIBUTOS
        // -----------------------------------------------------------------------------------------
        public static GemBonusTotals AggregateActiveGemBonuses(CombatUnitState unit)
        {
            var t = new GemBonusTotals();
            if (unit?.SocketedGems == null) return t;
            foreach (var e in unit.SocketedGems)
            {
                if (!IsEntryActive(unit, e)) continue;
                var d = ItemCatalog.Get(e.GemItemId);
                if (d == null) continue;
                t.Count++;
                t.Atk += d.BonusAtk; t.Mag += d.BonusMag; t.Def += d.BonusDef; t.MDef += d.BonusMDef;
                t.Str += d.BonusStr; t.Int += d.BonusInt; t.Dex += d.BonusDex; t.Sta += d.BonusSta;
                t.Speed += d.BonusSpeed; t.MaxHp += d.BonusMaxHp; t.MaxMp += d.BonusMaxMp;
                t.Crit += d.BonusCritChance; t.Hit += d.BonusHitChance; t.AttackSpeed += d.BonusAttackSpeedPercent;
                t.ElementalResist += d.BonusElementalResistPercent; t.DebuffResist += d.BonusDebuffResistPercent;
            }
            return t;
        }

        /// <summary>
        /// Prévia EXATA: aplica a mudança numa cópia da lista de engastes, lê os atributos reais do herói
        /// (mesmas fórmulas do combate) e restaura. newGemItemId = null simula a remoção.
        /// </summary>
        public static List<GemStatPreviewLine> PreviewChange(CombatUnitState unit, EquipmentSlot slot, int socketIndex, string newGemItemId)
        {
            var lines = new List<GemStatPreviewLine>(9);
            if (unit == null) return lines;
            var before = ReadStats(unit);
            var original = unit.SocketedGems;
            var temp = new List<EquippedGemSocketEntry>();
            if (original != null)
            {
                foreach (var e in original)
                {
                    if (e == null) continue;
                    if (e.Slot == slot && e.SocketIndex == socketIndex) continue;
                    temp.Add(new EquippedGemSocketEntry { Slot = e.Slot, SocketIndex = e.SocketIndex, GemItemId = e.GemItemId, HostItemId = e.HostItemId });
                }
            }
            if (!string.IsNullOrEmpty(newGemItemId))
                temp.Add(new EquippedGemSocketEntry { Slot = slot, SocketIndex = socketIndex, GemItemId = newGemItemId, HostItemId = EquipmentManager.GetEquippedItemId(unit, slot) });

            float[] after;
            try
            {
                unit.SocketedGems = temp;
                after = ReadStats(unit);
            }
            finally
            {
                unit.SocketedGems = original;
            }

            for (int i = 0; i < StatKeys.Length; i++)
            {
                lines.Add(new GemStatPreviewLine
                {
                    Key = StatKeys[i],
                    Label = StatLabels[i],
                    Current = before[i],
                    Projected = after[i],
                    IsPercent = i >= 6
                });
            }
            return lines;
        }

        public static readonly string[] StatKeys = { "hp", "mp", "atk", "mag", "def", "spd", "crit", "aspd", "eres" };
        public static readonly string[] StatLabels = { "HP", "MP", "ATQ", "MAG", "DEF", "VEL", "CRÍT", "VEL. ATQ", "RES. ELEM" };

        private static float[] ReadStats(CombatUnitState u)
        {
            return new float[]
            {
                u.MaxHp, u.MaxMp, u.EffectiveAtk, u.EffectiveMag, u.EffectiveDef, u.EffectiveSpeed,
                (float)Math.Round(u.BonusCritChance * 100f, 1),
                (float)Math.Round(u.EquippedAttackSpeedBonusPercent * 100f, 1),
                (float)Math.Round(u.EquippedAllElementalResistBonusPercent * 100f, 1)
            };
        }

        // -----------------------------------------------------------------------------------------
        // MANIFESTO PARA A VPS
        // -----------------------------------------------------------------------------------------
        public static GemLoadoutManifest BuildManifest(IEnumerable<CombatUnitState> units, InventorySystem inv)
        {
            var m = new GemLoadoutManifest();
            var bag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (inv?.Stacks != null)
            {
                foreach (var st in inv.Stacks)
                {
                    if (st == null || st.Quantity <= 0 || !IsSocketableId(st.ItemId)) continue;
                    bag.TryGetValue(st.ItemId, out int q);
                    bag[st.ItemId] = q + st.Quantity;
                }
            }
            if (inv?.HistoricalStacks != null)
            {
                foreach (var st in inv.HistoricalStacks)
                {
                    if (st == null || st.Quantity <= 0 || !IsSocketableId(st.ItemId)) continue;
                    bag.TryGetValue(st.ItemId, out int q);
                    bag[st.ItemId] = q + st.Quantity;
                }
            }
            if (units != null)
            {
                var seenHeroes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var u in units)
                {
                    if (u == null) continue;
                    string heroId = string.IsNullOrEmpty(u.UnitId) ? (u.Name ?? "hero") : u.UnitId;
                    if (!seenHeroes.Add(heroId)) continue;
                    var h = new GemManifestHero { heroId = heroId, level = u.Level };
                    foreach (var s in SocketableSlots)
                    {
                        string id = EquipmentManager.GetEquippedItemId(u, s);
                        if (!string.IsNullOrEmpty(id)) h.equipped.Add(new GemManifestEquipped { slot = s.ToString(), itemId = id });
                    }
                    if (u.SocketedGems != null)
                    {
                        foreach (var e in u.SocketedGems)
                        {
                            if (e == null || string.IsNullOrEmpty(e.GemItemId)) continue;
                            if (IsEntryActive(u, e))
                            {
                                h.sockets.Add(new GemManifestSocket
                                {
                                    slot = e.Slot.ToString(), index = e.SocketIndex, gem = e.GemItemId,
                                    host = string.IsNullOrEmpty(e.HostItemId) ? EquipmentManager.GetEquippedItemId(u, e.Slot) : e.HostItemId
                                });
                            }
                            else if (IsSocketableId(e.GemItemId))
                            {
                                // gema órfã aguardando espaço na bolsa: conta como posse, não como engaste
                                bag.TryGetValue(e.GemItemId, out int q);
                                bag[e.GemItemId] = q + 1;
                            }
                        }
                    }
                    m.heroes.Add(h);
                }
            }
            foreach (var kv in bag) m.bag.Add(new GemManifestBagEntry { id = kv.Key, qty = kv.Value });
            return m;
        }

        // -----------------------------------------------------------------------------------------
        // TEXTOS (PT-BR / EN) — nunca mistura idiomas
        // -----------------------------------------------------------------------------------------
        public static string FormatResult(GemSocketResult r, GameLanguage lang)
        {
            bool pt = LocalizationCatalog.IsPortuguese(lang);
            string gem = GemName(r.GemItemId, pt);
            string prev = GemName(r.PreviousGemItemId, pt);
            string host = ItemCatalog.Get(r.HostItemId)?.Name ?? r.HostItemId ?? "";
            if (!pt && !string.IsNullOrEmpty(host)) host = EnglishTextCatalog.Translate(host);
            bool destiny = DestinyCrystalGems.IsDestinySocketIndex(r.SocketIndex);
            int n = destiny ? r.SocketIndex - DestinyCrystalGems.DestinySocketBase + 1 : r.SocketIndex + 1;
            if (destiny)
            {
                switch (r.Code)
                {
                    case GemSocketResultCode.Socketed: return pt ? $"✦ {gem} engastado no encaixe do destino {n}/7 da {host}." : $"✦ {gem} socketed into Destiny socket {n}/7 of the {host}.";
                    case GemSocketResultCode.Replaced: return pt ? $"✦ {gem} engastado no encaixe do destino {n}/7. {prev} voltou para a bolsa." : $"✦ {gem} socketed into Destiny socket {n}/7. {prev} returned to your bag.";
                    case GemSocketResultCode.Removed: return pt ? $"{gem} removido do encaixe do destino {n}/7 e devolvido à bolsa." : $"{gem} removed from Destiny socket {n}/7 and returned to your bag.";
                    case GemSocketResultCode.SocketAlreadyEmpty: return pt ? $"O encaixe do destino {n}/7 já está vazio." : $"Destiny socket {n}/7 is already empty.";
                    case GemSocketResultCode.SameGemAlreadySocketed: return pt ? $"{gem} já está neste encaixe do destino." : $"{gem} is already in this Destiny socket.";
                    case GemSocketResultCode.GemNotOwned: return pt ? $"Você ainda não possui o {gem}." : $"You don't have the {gem} yet.";
                }
            }
            switch (r.Code)
            {
                case GemSocketResultCode.DestinySocketRequiresSword:
                    return pt ? "Os encaixes do destino existem só na Espada do Destino equipada." : "Destiny sockets only exist on the equipped Sword of Destiny.";
                case GemSocketResultCode.DestinySocketOnlyForCrystal:
                    return pt ? $"O encaixe do destino {n}/7 aceita apenas o seu Cristal do Destino, não {gem}." : $"Destiny socket {n}/7 only accepts its own Destiny Crystal, not {gem}.";
                case GemSocketResultCode.WrongDestinyCrystal:
                    return pt ? $"O encaixe do destino {n}/7 aceita apenas o {GemName(r.RequiredGemItemId, true)}." : $"Destiny socket {n}/7 only accepts the {GemName(r.RequiredGemItemId, false)}.";
                case GemSocketResultCode.CrystalNeedsDestinySocket:
                    return pt ? $"{gem} é um Cristal do Destino: engaste-o nos encaixes do destino da Espada do Destino." : $"{gem} is a Destiny Crystal: socket it into the Destiny sockets of the Sword of Destiny.";
                case GemSocketResultCode.Socketed: return pt ? $"✦ {gem} engastada em {host} (encaixe {n})." : $"✦ {gem} socketed into {host} (socket {n}).";
                case GemSocketResultCode.Replaced: return pt ? $"✦ {gem} substituiu {prev} no encaixe {n}. {prev} voltou para a bolsa." : $"✦ {gem} replaced {prev} in socket {n}. {prev} returned to your bag.";
                case GemSocketResultCode.Removed: return pt ? $"{gem} removida do encaixe {n} e devolvida à bolsa." : $"{gem} removed from socket {n} and returned to your bag.";
                case GemSocketResultCode.InvalidHero: return pt ? "Herói inválido." : "Invalid hero.";
                case GemSocketResultCode.NoInventory: return pt ? "Inventário indisponível." : "Inventory unavailable.";
                case GemSocketResultCode.NotAGem: return pt ? "O item selecionado não é uma gema engastável." : "The selected item is not a socketable gem.";
                case GemSocketResultCode.UnknownGem: return pt ? "Gema não encontrada no catálogo." : "Gem not found in the catalog.";
                case GemSocketResultCode.NoItemEquipped: return pt ? "Equipe um item neste espaço para engastar gemas." : "Equip an item in this slot to socket gems.";
                case GemSocketResultCode.NoSockets: return pt ? "Este equipamento não possui encaixes de gema." : "This item has no gem sockets.";
                case GemSocketResultCode.SocketOutOfRange: return pt ? $"Encaixe {n} não existe neste item." : $"Socket {n} does not exist on this item.";
                case GemSocketResultCode.SocketLocked:
                    return pt
                        ? $"Encaixe {n} da Arma Única desperta no Nível {r.RequiredLevel} (atual: Nv.{r.HeroLevel})."
                        : $"Unique Weapon socket {n} awakens at Level {r.RequiredLevel} (current: Lv.{r.HeroLevel}).";
                case GemSocketResultCode.GemNotOwned: return pt ? $"Você não possui {gem} na bolsa." : $"You don't have {gem} in your bag.";
                case GemSocketResultCode.SameGemAlreadySocketed: return pt ? $"{gem} já está neste encaixe." : $"{gem} is already in this socket.";
                case GemSocketResultCode.SocketAlreadyEmpty: return pt ? $"Encaixe {n} já está vazio." : $"Socket {n} is already empty.";
                case GemSocketResultCode.BagFull:
                    if (r.SavedToOverflow)
                        return pt
                            ? "Bolsa cheia/pesada: a troca foi cancelada e a gema foi preservada na caixa de transbordo."
                            : "Bag full/too heavy: swap canceled and your gem was preserved in the overflow mailbox.";
                    return pt ? "Bolsa cheia/pesada: libere espaço para devolver a gema." : "Bag full/too heavy: free some space to return the gem.";
                default: return r.Code.ToString();
            }
        }

        public static string GemName(string gemId, bool portuguese)
        {
            if (string.IsNullOrEmpty(gemId)) return "";
            if (DestinyCrystalGems.IsDestinyCrystal(gemId)) return DestinyCrystalGems.NameOf(gemId, portuguese);
            if (!GemSocketManager.TryParseGemId(gemId, out var fam, out int tier))
                return ItemCatalog.Get(gemId)?.Name ?? gemId;
            if (portuguese) return ItemCatalog.Get(gemId)?.Name ?? gemId;
            string famEn;
            switch (fam)
            {
                case GemFamily.Rubi: famEn = "Ruby"; break;
                case GemFamily.Safira: famEn = "Sapphire"; break;
                case GemFamily.Esmeralda: famEn = "Emerald"; break;
                case GemFamily.Diamante: famEn = "Diamond"; break;
                case GemFamily.Ametista: famEn = "Amethyst"; break;
                default: famEn = "Opal"; break;
            }
            string[] tierEn = { "Rough", "Cut", "Radiant", "Solar", "Stellar", "Cosmic of ANU" };
            return $"{tierEn[Math.Max(0, Math.Min(5, tier - 1))]} {famEn} Gem (T{tier})";
        }

        private static GemSocketResult Fail(ref GemSocketResult r, GemSocketResultCode code)
        {
            r.Code = code;
            return r;
        }

        private static void ClampVitals(CombatUnitState unit)
        {
            if (unit == null) return;
            if (unit.CurrentHp > unit.MaxHp) unit.CurrentHp = unit.MaxHp;
            if (unit.CurrentMp > unit.MaxMp) unit.CurrentMp = unit.MaxMp;
        }
    }
}
